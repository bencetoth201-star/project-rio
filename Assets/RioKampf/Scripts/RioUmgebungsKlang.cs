using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Hall je nach Umgebung: in einer engen Gasse knallt ein Schuss
    /// zwischen den Waenden hin und her, auf offenem Feld verpufft er.
    ///
    /// Eine AudioReverbZone folgt dem Hoerer (der Kamera). Alle
    /// RioGefuehlWerte.hallTakt Sekunden misst sie mit acht Strahlen zur
    /// Seite und einem nach oben, wie eng es ist, und blendet ihre Werte
    /// weich zwischen "offen" (Ebene) und "eng" (Gasse) - kein Springen
    /// zwischen fertigen Voreinstellungen. Kostet einen Hall fuer das ganze
    /// Spiel; auf Effektstufe Niedrig aus.
    /// </summary>
    public class RioUmgebungsKlang : MonoBehaviour
    {
        const float Reichweite = 30f;

        static RioUmgebungsKlang _da;

        /// <summary>Wie eng es gerade ist, 0 offen bis 1 Gasse (zum Ansehen).</summary>
        public static float Enge => _da != null ? _da._enge : 0f;

        AudioReverbZone _zone;
        float _enge, _soll, _messen;
        static readonly RaycastHit[] _treffer = new RaycastHit[8];

        // Werte (FMOD-Einheiten) fuer offen und eng, aus den Voreinstellungen
        // "Plain" und "Alley", etwas lauter, damit man den Unterschied hoert
        struct Hall
        {
            public float raum, raumHoch, abklingen, hochVerhaeltnis, reflexe, reflexVerzug, hall, hallVerzug, dichte;
        }
        static readonly Hall Offen = new Hall
        {
            raum = -1200f, raumHoch = -2000f, abklingen = 1.2f, hochVerhaeltnis = 0.5f,
            reflexe = -2466f, reflexVerzug = 0.12f, hall = -3000f, hallVerzug = 0.1f, dichte = 60f,
        };
        static readonly Hall Eng = new Hall
        {
            raum = -600f, raumHoch = -270f, abklingen = 1.6f, hochVerhaeltnis = 0.86f,
            reflexe = -900f, reflexVerzug = 0.007f, hall = -300f, hallVerzug = 0.011f, dichte = 100f,
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (_da != null) return;
            var go = new GameObject("RioUmgebungsKlang");
            DontDestroyOnLoad(go);
            _da = go.AddComponent<RioUmgebungsKlang>();
        }

        void Awake()
        {
            _zone = gameObject.AddComponent<AudioReverbZone>();
            _zone.reverbPreset = AudioReverbPreset.User;
            _zone.minDistance = 500f;
            _zone.maxDistance = 600f;
            Setzen(0f);
        }

        void Update()
        {
            var kamera = Camera.main;
            if (kamera == null) return;
            transform.position = kamera.transform.position;

            bool an = RioGefuehlWerte.Stufe != RioEffektStufe.Niedrig;
            if (_zone.enabled != an) _zone.enabled = an;
            if (!an) return;

            if (Time.unscaledTime >= _messen)
            {
                _messen = Time.unscaledTime + Mathf.Max(0.05f, RioGefuehlWerte.Da.hallTakt);
                _soll = Messen(kamera.transform.position);
            }
            float vorher = _enge;
            _enge = Mathf.MoveTowards(_enge, _soll, Time.unscaledDeltaTime * 1.5f);
            if (Mathf.Abs(_enge - vorher) > 0.002f) Setzen(_enge);
        }

        /// <summary>Anteil der Richtungen mit einer Wand in der Naehe, naeher zaehlt mehr; Decke dazu.</summary>
        float Messen(Vector3 wo)
        {
            var figur = RioKampfStatus.Spieler != null ? RioKampfStatus.Spieler.Wurzel : null;
            float summe = 0f;
            for (int i = 0; i < 8; i++)
            {
                float w = i * Mathf.PI * 0.25f;
                var richtung = new Vector3(Mathf.Cos(w), 0.08f, Mathf.Sin(w));
                summe += Naehe(wo, richtung, figur);
            }
            float seiten = summe / 8f;
            float oben = Naehe(wo, Vector3.up, figur);
            return Mathf.Clamp01(seiten * 1.25f + oben * 0.3f);
        }

        static float Naehe(Vector3 wo, Vector3 richtung, Transform ohne)
        {
            int n = Physics.RaycastNonAlloc(wo, richtung.normalized, _treffer, Reichweite, ~0,
                                            QueryTriggerInteraction.Ignore);
            float best = Reichweite;
            for (int i = 0; i < n; i++)
            {
                if (ohne != null && _treffer[i].collider.transform.IsChildOf(ohne)) continue;
                if (_treffer[i].distance < best) best = _treffer[i].distance;
            }
            // 4 m: voll eng, 30 m: offen
            return 1f - Mathf.InverseLerp(4f, Reichweite, best);
        }

        void Setzen(float e)
        {
            _zone.room = Mathf.RoundToInt(Mathf.Lerp(Offen.raum, Eng.raum, e));
            _zone.roomHF = Mathf.RoundToInt(Mathf.Lerp(Offen.raumHoch, Eng.raumHoch, e));
            _zone.decayTime = Mathf.Lerp(Offen.abklingen, Eng.abklingen, e);
            _zone.decayHFRatio = Mathf.Lerp(Offen.hochVerhaeltnis, Eng.hochVerhaeltnis, e);
            _zone.reflections = Mathf.RoundToInt(Mathf.Lerp(Offen.reflexe, Eng.reflexe, e));
            _zone.reflectionsDelay = Mathf.Lerp(Offen.reflexVerzug, Eng.reflexVerzug, e);
            _zone.reverb = Mathf.RoundToInt(Mathf.Lerp(Offen.hall, Eng.hall, e));
            _zone.reverbDelay = Mathf.Lerp(Offen.hallVerzug, Eng.hallVerzug, e);
            _zone.density = Mathf.Lerp(Offen.dichte, Eng.dichte, e);
        }
    }
}
