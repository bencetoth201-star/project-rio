using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.Audio;

namespace Rio.Kampf
{
    /// <summary>
    /// Spielt Waffenschuesse in Schichten (<see cref="RioWaffenKlang"/>):
    /// Knall und Koerper sofort, der Hall sample-genau verzoegert
    /// (PlayScheduled), Mechanik (Pumpen, Verschluss) danach.
    /// Knall, Koerper und Hall eines Schusses teilen dieselbe gestreute
    /// Tonhoehe (sonst laufen sie auseinander), die Lautstaerke streut je
    /// Schicht.
    ///
    /// Echte 3D-Quellen mit Abfall: der Knall faellt logarithmisch ab, der
    /// Hall linear und weiter - von fern hoert man vor allem den Hall. Alles
    /// laeuft ueber die Mixer-Gruppe "Waffen" (Resources/RioMixer); fehlt der
    /// Mixer, direkt auf den Ausgang.
    ///
    /// Eigener Vorrat an Quellen (kein Anlegen je Schuss): Knall-Quellen im
    /// Kreis, Hall-Quellen im Kreis; bei MG-Feuer hoechstens alle hallAbstand
    /// Sekunden ein neuer Hall, damit die Stimmen nicht ausgehen. Legt sich
    /// selbst an.
    /// </summary>
    public class RioWaffenAudio : MonoBehaviour
    {
        [SerializeField] int knallQuellen = 16;
        [SerializeField] int hallQuellen = 8;
        [Tooltip("Mixer-Gruppe Waffen; leer: aus Resources/RioMixer.")]
        [SerializeField] AudioMixerGroup gruppe;
        [Tooltip("Bis hier ist der Knall voll laut (Meter): die eigene Waffe in Kameraabstand.")]
        [SerializeField] float knallNah = 5f;
        [SerializeField] float hallNah = 8f;

        static RioWaffenAudio _da;
        AudioSource[] _knall, _hall;
        int _k, _h;
        RioWaffenKlang _letzterKlang;
        float _letzterHall = -99f;
        int _letzterKnall = -1, _letzterHallIndex = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        static RioWaffenAudio Da
        {
            get
            {
                if (_da != null) return _da;
                var go = new GameObject("RioWaffenAudio");
                DontDestroyOnLoad(go);
                return _da = go.AddComponent<RioWaffenAudio>();
            }
        }

        /// <summary>
        /// Einen Schuss spielen. false, wenn die Waffe kein Klang-Set hat
        /// (dann spielt der Aufrufer seinen einfachen Ton).
        /// </summary>
        public static bool Schuss(RioWaffenKlang klang, Vector3 wo, float lautstaerke = 1f)
        {
            if (klang == null || klang.knall == null || klang.knall.Length == 0) return false;
            Da.Spielen(klang, wo, lautstaerke);
            return true;
        }

        void Awake()
        {
            if (gruppe == null)
            {
                var mixer = Resources.Load<AudioMixer>("RioMixer");
                var g = mixer != null ? mixer.FindMatchingGroups("Waffen") : null;
                if (g != null && g.Length > 0) gruppe = g[0];
            }
            _knall = Quellen("Knall", knallQuellen, AudioRolloffMode.Logarithmic, knallNah);
            _hall = Quellen("Hall", hallQuellen, AudioRolloffMode.Linear, hallNah);
        }

        AudioSource[] Quellen(string name, int n, AudioRolloffMode abfall, float nah)
        {
            var q = new AudioSource[Mathf.Max(1, n)];
            for (int i = 0; i < q.Length; i++)
            {
                var go = new GameObject(name + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = abfall;
                s.minDistance = nah;
                s.dopplerLevel = 0f;
                s.spread = 30f;
                s.priority = 40;   // Schuesse vor Umgebung
                s.outputAudioMixerGroup = gruppe;
                q[i] = s;
            }
            return q;
        }

        void Spielen(RioWaffenKlang k, Vector3 wo, float laut)
        {
            float s = k.streuung;
            float hoehe = k.tonhoehe * (1f + Random.Range(-s, s));
            double jetzt = AudioSettings.dspTime;
            if (k != _letzterKlang)
            {
                _letzterKlang = k;
                _letzterKnall = _letzterHallIndex = -1;
            }

            // Knall: andere Variante als zuletzt
            int ki = Waehlen(k.knall.Length, ref _letzterKnall);
            Quelle(_knall, ref _k, k.knall[ki], wo, laut * k.lautstaerke * Streu(s), hoehe, k.knallWeite, 0d);

            // Koerper: tiefer Druck zum Knall
            if (k.koerper != null && k.koerper.Length > 0 && k.koerperLaut > 0f)
            {
                var c = k.koerper[Random.Range(0, k.koerper.Length)];
                Quelle(_knall, ref _k, c, wo, laut * k.koerperLaut * Streu(s), hoehe, k.knallWeite * 0.6f, 0d);
            }

            // Hall: aus einer anderen Variante, sample-genau dort, wo der Knall ausblendet
            if (k.hall != null && k.hall.Length > 0 && k.hallLaut > 0f && Time.time - _letzterHall >= k.hallAbstand)
            {
                _letzterHall = Time.time;
                int hi = Waehlen(k.hall.Length, ref _letzterHallIndex);
                if (k.hall.Length > 1 && hi == ki && k.hall.Length == k.knall.Length) hi = (hi + 1) % k.hall.Length;
                // Mit der Tonhoehe verschiebt sich auch die Zeit
                Quelle(_hall, ref _h, k.hall[hi], wo, laut * k.hallLaut * Streu(s), hoehe, k.hallWeite,
                       jetzt + k.hallAb / Mathf.Max(0.1f, hoehe));
            }

            // Mechanik: Pumpen bzw. Verschluss, nicht mit der Tonhoehe des Schusses
            if (k.mechanik != null && k.mechanik.Length > 0 && k.mechanikLaut > 0f)
            {
                var c = k.mechanik[Random.Range(0, k.mechanik.Length)];
                Quelle(_knall, ref _k, c, wo, laut * k.mechanikLaut * Streu(s), 1f + Random.Range(-0.03f, 0.03f),
                       35f, jetzt + k.mechanikAb);
            }
        }

        static float Streu(float s) => 1f + Random.Range(-s, s);

        static int Waehlen(int n, ref int letzter)
        {
            int i = Random.Range(0, n);
            if (n > 1 && i == letzter) i = (i + 1 + Random.Range(0, n - 1)) % n;
            letzter = i;
            return i;
        }

        static void Quelle(AudioSource[] q, ref int naechste, AudioClip clip, Vector3 wo, float laut, float hoehe,
                           float weite, double ab)
        {
            if (clip == null) return;
            var s = q[naechste];
            naechste = (naechste + 1) % q.Length;
            s.Stop();
            s.transform.position = wo;
            s.clip = clip;
            s.volume = Mathf.Clamp01(laut);
            s.pitch = hoehe;
            s.maxDistance = Mathf.Max(s.minDistance + 1f, weite);
            if (ab > 0d) s.PlayScheduled(ab);
            else s.Play();
        }
    }
}
