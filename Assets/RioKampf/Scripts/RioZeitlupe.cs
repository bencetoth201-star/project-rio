using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Zeitlupe fuer ein paar Sekunden: beim letzten Kill und fuer die
    /// Kugel-Kamera. Die Physik laeuft mit (fixedDeltaTime wird mit
    /// verkleinert), sonst ruckt eine fallende Puppe in Zeitlupe.
    ///
    /// Setzt nur zurueck, was sie selbst gesetzt hat: das offene Waffenrad
    /// und der Hitstop haben Vorrang, und wer sonst die Zeit aendert,
    /// gewinnt - dann gibt die Zeitlupe auf.
    /// </summary>
    public class RioZeitlupe : MonoBehaviour
    {
        static RioZeitlupe _da;

        float _faktor = 1f, _bis = -1f, _aus = 0.25f;
        float _vorher = 1f, _fixVorher = 0.02f, _gesetzt = -1f;
        bool _aktiv;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        public static bool Aktiv => _da != null && _da._aktiv;

        /// <summary>
        /// Zeit auf <paramref name="faktor"/> fuer <paramref name="dauer"/>
        /// Sekunden echte Zeit, danach in <paramref name="aus"/> Sekunden
        /// zurueck. Laeuft schon eine, gilt die langsamere und die laengere.
        /// </summary>
        public static void Ausloesen(float faktor, float dauer, float aus = 0.25f)
        {
            if (Rio.Waffenrad.RioWaffenrad.IstOffen || Time.timeScale <= 0f) return;
            if (_da == null)
            {
                var go = new GameObject("RioZeitlupe");
                DontDestroyOnLoad(go);
                _da = go.AddComponent<RioZeitlupe>();
            }
            var z = _da;
            if (!z._aktiv)
            {
                z._vorher = RioHitstop.NormaleZeit;
                z._fixVorher = Time.fixedDeltaTime;
                z._aktiv = true;
                z._faktor = faktor;
            }
            else z._faktor = Mathf.Min(z._faktor, faktor);
            z._bis = Mathf.Max(z._bis, Time.unscaledTime + dauer);
            z._aus = Mathf.Max(0.01f, aus);
            z.Setzen(z._vorher * z._faktor);
        }

        /// <summary>Faktor einer laufenden Zeitlupe aendern (Kugel-Kamera).</summary>
        public static void Faktor(float faktor)
        {
            if (!Aktiv) return;
            _da._faktor = faktor;
        }

        /// <summary>Jetzt zurueck in normale Zeit, mit kurzer Blende.</summary>
        public static void Beenden(float aus = 0.15f)
        {
            if (!Aktiv) return;
            _da._bis = Time.unscaledTime;
            _da._aus = Mathf.Max(0.01f, aus);
        }

        void Setzen(float s)
        {
            Time.timeScale = s;
            Time.fixedDeltaTime = _fixVorher * Mathf.Clamp(s, 0.05f, 1f);
            _gesetzt = s;
        }

        void Update()
        {
            if (!_aktiv) return;
            // Waffenrad und Hitstop haben die Zeit gerade - abwarten
            if (Rio.Waffenrad.RioWaffenrad.IstOffen || RioHitstop.Aktiv) return;
            // Jemand anderes hat die Zeit veraendert: aufgeben
            if (Mathf.Abs(Time.timeScale - _gesetzt) > 0.0001f)
            {
                _aktiv = false;
                Time.fixedDeltaTime = _fixVorher;
                return;
            }
            float rest = _bis - Time.unscaledTime;
            if (rest > 0f)
            {
                Setzen(_vorher * _faktor);
                return;
            }
            float k = Mathf.Clamp01(-rest / _aus);
            if (k >= 1f)
            {
                _aktiv = false;
                Time.timeScale = _vorher;
                Time.fixedDeltaTime = _fixVorher;
                return;
            }
            Setzen(_vorher * Mathf.Lerp(_faktor, 1f, Mathf.SmoothStep(0f, 1f, k)));
        }

        void OnDisable()
        {
            if (!_aktiv) return;
            _aktiv = false;
            if (Mathf.Abs(Time.timeScale - _gesetzt) < 0.0001f) Time.timeScale = _vorher;
            Time.fixedDeltaTime = _fixVorher;
        }
    }
}
