using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Treffer-Stopp: die Welt haelt fuer einen Wimpernschlag an, wenn ein
    /// Schlag sitzt. 50 ms reichen, damit sich ein Treffer schwer anfuehlt;
    /// laenger wirkt es wie ein Ruckler.
    ///
    /// Setzt Time.timeScale und stellt ihn zurueck, aber nur, wenn ihn
    /// inzwischen niemand anders veraendert hat (Waffenrad).
    /// </summary>
    public class RioHitstop : MonoBehaviour
    {
        const float Stand = 0.03f;

        static RioHitstop _da;
        float _bis = -1f;
        float _vorher = 1f;
        bool _aktiv;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        /// <summary>Ob gerade angehalten ist.</summary>
        public static bool Aktiv => _da != null && _da._aktiv;

        /// <summary>Die Zeit ohne Treffer-Stopp - fuer alle, die selbst Zeitlupe setzen.</summary>
        public static float NormaleZeit => Aktiv ? _da._vorher : Time.timeScale;

        /// <summary>Anhalten fuer so viele echte Sekunden.</summary>
        public static void Ausloesen(float sekunden = 0.05f)
        {
            if (sekunden <= 0f || Time.timeScale <= 0f) return;
            // Beim offenen Waffenrad gehoert die Zeit dem Rad
            if (Rio.Waffenrad.RioWaffenrad.IstOffen) return;
            if (_da == null)
            {
                var go = new GameObject("RioHitstop");
                DontDestroyOnLoad(go);
                _da = go.AddComponent<RioHitstop>();
            }
            var h = _da;
            if (!h._aktiv)
            {
                h._vorher = Time.timeScale;
                h._aktiv = true;
                Time.timeScale = h._vorher * Stand;
            }
            h._bis = Mathf.Max(h._bis, Time.unscaledTime + sekunden);
        }

        void Update()
        {
            if (!_aktiv || Time.unscaledTime < _bis) return;
            _aktiv = false;
            // Nur zuruecksetzen, was wir selbst gesetzt haben
            if (Mathf.Abs(Time.timeScale - _vorher * Stand) < 0.0001f) Time.timeScale = _vorher;
        }

        void OnDisable()
        {
            if (_aktiv && Mathf.Abs(Time.timeScale - _vorher * Stand) < 0.0001f) Time.timeScale = _vorher;
            _aktiv = false;
        }
    }
}
