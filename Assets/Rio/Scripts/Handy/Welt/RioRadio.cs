using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Rio.Handy
{
    /// <summary>
    /// Das Radio: spielt einen Sender ueber die Mixer-Gruppe „Radio"
    /// (Resources/RioMixer) und laeuft weiter, wenn die App zu ist. Die
    /// Sender laufen „live": wer einschaltet, landet mitten im Programm.
    /// Bei einem Telefonat wird es leiser. Sender, Lautstaerke und an/aus
    /// bleiben gespeichert (PlayerPrefs).
    ///
    /// Schnittstelle fuers Auto (vorbereitet, noch kein Fahrzeug-System):
    ///
    ///     RioRadio.InsAuto(autoTransform);   // Ton kommt aus dem Wagen (3D)
    ///     RioRadio.Wechseln(+1);              // Sender am Lenkrad
    ///     RioRadio.AusDemAuto();              // wieder Handy (2D)
    ///
    /// Die Radio-App (<see cref="RioAppRadio"/>) und das Auto benutzen
    /// dieselben Aufrufe; <see cref="Geaendert"/> meldet jede Aenderung.
    /// </summary>
    public static class RioRadio
    {
        const string Vorsilbe = "Rio.Radio.";

        /// <summary>Sender, an/aus, Lautstaerke oder Titel hat sich geaendert.</summary>
        public static event Action Geaendert;

        static RioRadioSender[] _sender = Array.Empty<RioRadioSender>();
        static Spieler _spieler;
        static int _index;
        static float _laut = 0.7f;
        static bool _an, _geladen;
        static Transform _auto;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Geaendert = null;
            _sender = Array.Empty<RioRadioSender>();
            _spieler = null;
            _index = 0;
            _laut = 0.7f;
            _an = false;
            _geladen = false;
            _auto = null;
        }

        /// <summary>Beim Spielstart (Radio-App, Hintergrund): Sender bekannt machen, Gespeichertes laden.</summary>
        public static void Einrichten(RioRadioSender[] sender)
        {
            _sender = sender ?? Array.Empty<RioRadioSender>();
            if (!_geladen)
            {
                _geladen = true;
                _index = Mathf.Clamp(PlayerPrefs.GetInt(Vorsilbe + "Sender", 0), 0, Mathf.Max(0, _sender.Length - 1));
                _laut = Mathf.Clamp01(PlayerPrefs.GetFloat(Vorsilbe + "Lautstaerke", 0.7f));
                _an = PlayerPrefs.GetInt(Vorsilbe + "An", 0) == 1;
            }
            if (_an) Da.Einschalten();
        }

        public static RioRadioSender[] Sender => _sender;
        public static int Index => _index;
        public static RioRadioSender Aktuell => _index >= 0 && _index < _sender.Length ? _sender[_index] : null;
        public static bool An => _an;
        public static float Lautstaerke => _laut;

        /// <summary>Titel, der gerade laeuft (Anzeige).</summary>
        public static string TitelJetzt => _spieler != null ? _spieler.TitelName : "";

        /// <summary>Im Auto? Dann kommt der Ton aus dem Wagen.</summary>
        public static bool ImAuto => _auto != null;

        public static void Einschalten(bool an)
        {
            if (_an == an) return;
            _an = an;
            PlayerPrefs.SetInt(Vorsilbe + "An", an ? 1 : 0);
            if (an) Da.Einschalten();
            else if (_spieler != null) _spieler.Ausschalten();
            Geaendert?.Invoke();
        }

        public static void Umschalten() => Einschalten(!_an);

        /// <summary>Sender waehlen (schaltet ein).</summary>
        public static void Waehlen(int i)
        {
            if (_sender.Length == 0) return;
            i = (i % _sender.Length + _sender.Length) % _sender.Length;
            bool neu = i != _index;
            _index = i;
            PlayerPrefs.SetInt(Vorsilbe + "Sender", i);
            if (!_an)
            {
                Einschalten(true);
                return;
            }
            if (neu) Da.Einschalten();
            Geaendert?.Invoke();
        }

        /// <summary>Naechster (+1) oder vorheriger (-1) Sender.</summary>
        public static void Wechseln(int richtung) => Waehlen(_index + (richtung >= 0 ? 1 : -1));

        public static void LautstaerkeSetzen(float wert)
        {
            wert = Mathf.Clamp01(wert);
            if (Mathf.Approximately(wert, _laut)) return;
            _laut = wert;
            PlayerPrefs.SetFloat(Vorsilbe + "Lautstaerke", wert);
            Geaendert?.Invoke();
        }

        /// <summary>Auto (vorbereitet): Ton kommt aus dem Wagen, raeumlich.</summary>
        public static void InsAuto(Transform auto)
        {
            _auto = auto;
            if (_spieler != null) _spieler.Ausgabe();
            Geaendert?.Invoke();
        }

        /// <summary>Auto verlassen: wieder Handy-Ton (ueberall gleich laut).</summary>
        public static void AusDemAuto()
        {
            _auto = null;
            if (_spieler != null) _spieler.Ausgabe();
            Geaendert?.Invoke();
        }

        /// <summary>Spektrum fuer die Balken in der App (64 Werte); false: aus.</summary>
        public static bool Spektrum(float[] ziel) => _spieler != null && _spieler.Spektrum(ziel);

        internal static void Melden() => Geaendert?.Invoke();

        static Spieler Da
        {
            get
            {
                if (_spieler != null) return _spieler;
                var go = new GameObject("RioRadio");
                UnityEngine.Object.DontDestroyOnLoad(go);
                return _spieler = go.AddComponent<Spieler>();
            }
        }

        // ------------------------------------------------ Spieler

        class Spieler : MonoBehaviour
        {
            AudioSource _quelle;
            int _titel = -1;
            float _telefon = 1f;
            bool _imGespraech;
            public string TitelName { get; private set; } = "";

            void Awake()
            {
                _quelle = gameObject.AddComponent<AudioSource>();
                _quelle.playOnAwake = false;
                _quelle.loop = false;
                _quelle.priority = 64;
                _quelle.dopplerLevel = 0f;
                _quelle.ignoreListenerPause = true;
                var mixer = Resources.Load<AudioMixer>("RioMixer");
                var g = mixer != null ? mixer.FindMatchingGroups("Radio") : null;
                if (g != null && g.Length > 0) _quelle.outputAudioMixerGroup = g[0];
                RioHandyEreignisse.AnrufAngenommen += _ => _imGespraech = true;
                RioHandyEreignisse.AnrufBeendet += (_, __) => _imGespraech = false;
                Ausgabe();
            }

            public void Ausgabe()
            {
                if (_quelle == null) return;
                // Im Auto raeumlich aus dem Wagen (folgt ihm in LateUpdate), sonst ueberall gleich laut
                _quelle.spatialBlend = _auto != null ? 0.85f : 0f;
                _quelle.minDistance = 3f;
                _quelle.maxDistance = 30f;
                LateUpdate();
            }

            void LateUpdate()
            {
                if (_auto != null) transform.position = _auto.TransformPoint(new Vector3(0f, 0.8f, 0.4f));
                else if (_quelle != null && _quelle.spatialBlend > 0f) Ausgabe(); // Auto ist weg: zurueck aufs Handy
            }

            /// <summary>Sender (neu) einschalten, mitten ins laufende Programm.</summary>
            public void Einschalten()
            {
                var s = Aktuell;
                if (s == null || s.titel == null || s.titel.Length == 0)
                {
                    Ausschalten();
                    return;
                }
                // "Live": Position im Programm aus der Echtzeit, je Sender versetzt
                float gesamt = Mathf.Max(1f, s.Gesamtlaenge);
                float pos = Mathf.Repeat(Time.unscaledTime + _index * 37.3f, gesamt);
                for (int i = 0; i < s.titel.Length; i++)
                {
                    var c = s.titel[i];
                    if (c == null) continue;
                    if (pos < c.length || i == s.titel.Length - 1)
                    {
                        Spielen(i, Mathf.Min(pos, c.length - 0.05f));
                        return;
                    }
                    pos -= c.length;
                }
            }

            void Spielen(int i, float ab)
            {
                var s = Aktuell;
                _titel = i;
                _quelle.clip = s.titel[i];
                _quelle.time = Mathf.Max(0f, ab);
                _quelle.Play();
                TitelName = s.TitelName(i);
                Melden();
            }

            public void Ausschalten()
            {
                if (_quelle != null) _quelle.Stop();
                _titel = -1;
                TitelName = "";
            }

            public bool Spektrum(float[] ziel)
            {
                if (_quelle == null || !_quelle.isPlaying) return false;
                _quelle.GetSpectrumData(ziel, 0, FFTWindow.BlackmanHarris);
                return true;
            }

            void Update()
            {
                if (!_an || _quelle == null) return;
                _telefon = Mathf.MoveTowards(_telefon, _imGespraech ? 0.2f : 1f, Time.unscaledDeltaTime * 2f);
                _quelle.volume = _laut * _telefon;
                // Titel zu Ende: naechster
                if (!_quelle.isPlaying && _titel >= 0)
                {
                    var s = Aktuell;
                    if (s == null || s.titel.Length == 0) return;
                    int n = (_titel + 1) % s.titel.Length;
                    if (s.titel[n] != null) Spielen(n, 0f);
                }
            }
        }
    }
}
