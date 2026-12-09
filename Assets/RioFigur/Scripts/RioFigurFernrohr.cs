using Rio.Kampf;
using Rio.Player;
using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Figur
{
    /// <summary>
    /// Das Zielfernrohr in Betrieb: Wackeln, Atem anhalten, Zoomstufen und
    /// das Fernrohr-Bild (RioNachbearbeitung).
    ///
    /// Wackeln: eine langsame Acht mit etwas Zittern, Staerke aus
    /// RioWaffenDaten.wackeln (Grad) mal Haltung (RioHaltungsWerte.wackeln:
    /// stehend voll, hockend halb, liegend kaum). Gewackelt wird die
    /// Kamera (ThirdPersonCamera.Wackeln) - geschossen wird aus der
    /// Kamera, also wackelt der Schuss mit.
    ///
    /// Atem anhalten (Shift, linker Stick, Atem-Knopf): das Wackeln sinkt
    /// fuer atemDauer Sekunden auf atemRuhe. Danach - oder beim Loslassen -
    /// wackelt es atemNachher Sekunden lang staerker, und die Luft fuellt
    /// sich wieder auf. Erst ab einem Viertel Luft geht es erneut.
    /// Ist die Luft leer und der Spieler haelt weiter an, bleibt es ruhig,
    /// kostet aber atemSchaden Lebenspunkte je Sekunde (RioLeben des
    /// Spielers); Loslassen beendet das, die Luft fuellt sich wieder.
    ///
    /// Zoomstufen: RioWaffenDaten.zoom und zoomStufen, umgeschaltet mit
    /// Mausrad, Steuerkreuz hoch oder Zoom-Knopf. Beim Waffenwechsel
    /// zurueck auf Stufe 1.
    ///
    /// Haengt RioFigurWaffenwahl an, gefragt wird ueber deren Status.
    /// </summary>
    public class RioFigurFernrohr : MonoBehaviour
    {
        const float NochmalAb = 0.25f;

        [Tooltip("Luft leer und weiter angehalten: so viele Lebenspunkte je Sekunde. 0: dann wird von selbst ausgeatmet.")]
        public float atemSchaden = 5f;

        /// <summary>Luft, 1 voll bis 0 leer.</summary>
        public float Luft { get; private set; } = 1f;

        /// <summary>Atem wird gerade angehalten.</summary>
        public bool Haelt { get; private set; }

        /// <summary>Zoomstufe, ab 0.</summary>
        public int Stufe { get; private set; }

        /// <summary>Ob gerade ein Fernrohr mit Wackeln/Atem im Anschlag ist.</summary>
        public bool Aktiv { get; private set; }

        RioWaffenDaten _daten;
        float _nachherBis = -99f, _nachherDauer = 1f, _ruhe = 1f;
        float _zeit, _anteil, _abstand = 100f;
        bool _frei = true;   // Atem-Taste seit dem letzten Ausatmen losgelassen
        Transform _wurzel;
        RioLeben _leben;
        static readonly RaycastHit[] _treffer = new RaycastHit[12];

        void Awake() => _wurzel = transform.root;

        void OnDisable()
        {
            ThirdPersonCamera.Wackeln = Vector2.zero;
            Haelt = false;
        }

        /// <summary>
        /// Jedes Bild von RioFigurWaffenwahl: welche Waffe in der Hand ist
        /// und ob durchs Fernrohr gesehen wird.
        /// </summary>
        public void Takt(RioWaffenDaten daten, bool imFernrohr)
        {
            bool fernrohr = daten != null && daten.zielfernrohr;
            if (daten != _daten)
            {
                _daten = daten;
                Stufe = 0;
                Luft = 1f;
                Haelt = false;
                _nachherBis = -99f;
            }

            // Zoomstufe: nur im Fernrohr, und nur wenn es mehr als eine gibt
            if (fernrohr)
            {
                int n = daten.ZoomAnzahl;
                if (imFernrohr && n > 1 && RioKampfEingabe.ZoomWechsel && !RioKugelKamera.Aktiv)
                {
                    Stufe = (Stufe + 1) % n;
                    var m = RioKampfMittel.Da;
                    if (m != null) RioKlang.Spielen(m.zoomKlick, transform.position + Vector3.up * 1.5f, 0.5f);
                }
                Stufe = Mathf.Clamp(Stufe, 0, n - 1);
                ThirdPersonCamera.ZielFovFaktor = daten.Zoom(Stufe);
            }

            Aktiv = fernrohr && imFernrohr && daten.wackeln > 0f;
            Atmen(daten, Aktiv);
            Wackeln(daten);
            Bild(fernrohr && imFernrohr);
        }

        void Atmen(RioWaffenDaten d, bool aktiv)
        {
            float dt = Time.deltaTime;
            bool will = aktiv && RioKampfEingabe.Atem && !RioKugelKamera.Aktiv;
            bool nachher = Time.time < _nachherBis;
            if (!RioKampfEingabe.Atem) _frei = true;

            if (Haelt)
            {
                // Packung aus der Schnellleiste: kurz mehr Ausdauer, der Atem haelt laenger
                Luft -= dt / Mathf.Max(0.1f, (d != null ? d.atemDauer : 3f) * Rio.Inventar.RioInventar.AusdauerFaktor);
                if (!will) Ausatmen(d);
                else if (Luft <= 0f)
                {
                    // Leer, aber weiter angehalten: ruhig bleiben kostet Leben
                    if (atemSchaden > 0f) Ersticken(atemSchaden * dt);
                    else Ausatmen(d);
                }
            }
            else if (will && _frei && !nachher && Luft >= NochmalAb)
            {
                Haelt = true;
                _frei = false;
                var m = RioKampfMittel.Da;
                if (m != null) RioKlang.Spielen(m.atemEin, transform.position + Vector3.up * 1.5f, 0.45f);
            }
            else if (!nachher)
            {
                // Wieder Luft holen: in etwa der Haltezeit von leer auf voll
                Luft = Mathf.MoveTowards(Luft, 1f, dt / Mathf.Max(0.1f, d != null ? d.atemDauer : 3f));
            }
            Luft = Mathf.Clamp01(Luft);

            // Ruhe-Faktor fuers Wackeln: angehalten fast still, danach staerker
            float soll = 1f;
            if (Haelt) soll = d != null ? d.atemRuhe : 0.06f;
            else if (Time.time < _nachherBis && d != null)
            {
                float rest = (_nachherBis - Time.time) / Mathf.Max(0.05f, _nachherDauer);
                soll = Mathf.Lerp(1f, d.atemNachherStaerke, Mathf.SmoothStep(0f, 1f, rest));
            }
            _ruhe = Mathf.MoveTowards(_ruhe, soll, dt * (Haelt ? 4f : 3f));
        }

        void Ersticken(float menge)
        {
            if (_leben == null)
            {
                // Dasselbe RioLeben wie das HUD (Spieler-Wurzel); fehlt es, eins anlegen
                _leben = _wurzel.GetComponentInChildren<RioLeben>();
                if (_leben == null)
                {
                    _leben = _wurzel.gameObject.AddComponent<RioLeben>();
                    _leben.zielhilfe = false;
                }
            }
            _leben.Treffen(new RioTreffer { schaden = menge });
        }

        void Ausatmen(RioWaffenDaten d)
        {
            Haelt = false;
            // Je laenger gehalten, desto laenger danach das starke Wackeln
            float benutzt = 1f - Luft;
            _nachherDauer = Mathf.Max(0.3f, (d != null ? d.atemNachher : 1.6f) * benutzt);
            _nachherBis = Time.time + _nachherDauer;
            var m = RioKampfMittel.Da;
            if (m != null) RioKlang.Spielen(m.atemAus, transform.position + Vector3.up * 1.5f, 0.5f);
        }

        void Wackeln(RioWaffenDaten d)
        {
            float ziel = 0f;
            if (Aktiv)
            {
                var h = RioFigurHaltung.Spieler;
                ziel = d.wackeln * (h != null ? h.Wackeln : 1f) * _ruhe;
            }
            // Ins Fernrohr hinein blendet das Wackeln ein, statt zu springen
            _anteil = Mathf.MoveTowards(_anteil, ziel, Time.deltaTime * Mathf.Max(0.5f, ziel) * 3f);
            if (_anteil <= 0.0001f)
            {
                ThirdPersonCamera.Wackeln = Vector2.zero;
                return;
            }

            float takt = d != null ? d.wackelTakt : 0.32f;
            _zeit += Time.deltaTime * takt * Mathf.PI * 2f;
            // Langsame Acht (wie beim Atmen) und ein wenig Zittern darueber
            float x = Mathf.Sin(_zeit) + (Mathf.PerlinNoise(_zeit * 0.9f, 3.1f) - 0.5f) * 0.6f;
            float y = Mathf.Sin(_zeit * 2f) * 0.5f + (Mathf.PerlinNoise(7.3f, _zeit * 0.9f) - 0.5f) * 0.6f;
            ThirdPersonCamera.Wackeln = new Vector2(x, y) * _anteil;
        }

        void Bild(bool imFernrohr)
        {
            if (!imFernrohr)
            {
                RioNachbearbeitung.Fernrohr(0f, _abstand);
                return;
            }
            // Entfernung zum Ziel unter dem Fadenkreuz, fuer die Schaerfe
            var kamera = Camera.main;
            if (kamera != null)
            {
                var t = kamera.transform;
                int n = Physics.RaycastNonAlloc(t.position, t.forward, _treffer, 1500f, ~0,
                                                QueryTriggerInteraction.Ignore);
                float best = 1500f;
                for (int i = 0; i < n; i++)
                {
                    if (_treffer[i].collider.transform.IsChildOf(_wurzel)) continue;
                    if (_treffer[i].distance < best) best = _treffer[i].distance;
                }
                _abstand = Mathf.Lerp(_abstand, best, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            }
            RioNachbearbeitung.Fernrohr(1f, _abstand);
        }
    }
}
