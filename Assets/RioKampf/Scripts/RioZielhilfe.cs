using UnityEngine;
using UnityEngine.InputSystem;
using Rio.Player;

namespace Rio.Kampf
{
    /// <summary>Wie stark die Zielhilfe hilft. Gespeichert in PlayerPrefs.</summary>
    public enum RioZielhilfeStufe { Aus = 0, Leicht = 1, Normal = 2 }

    /// <summary>
    /// Leichte Zielhilfe (Aim-Assist). Hilft, spielt aber nicht: man soll
    /// sie kaum merken.
    ///
    /// Drei Dinge, alle weich:
    ///
    /// | | Was | Wann |
    /// |---|---|---|
    /// | Bremse | die Kamera dreht langsamer (Pistole bis 45 %) | Fadenkreuz nah am Ziel |
    /// | Mitziehen | die Kamera macht einen Teil der Bewegung des Ziels mit | Spieler zielt oder dreht selbst |
    /// | Einrasten | in 0,15 s sanft auf den Koerper (nie auf den Kopf) | beim Druecken von Zielen |
    ///
    /// Die Bremse wirkt relativ zum Ziel: wer einem laufenden Ziel
    /// nachfuehrt, wird nicht gebremst, nur was schneller als das Ziel oder
    /// gegen es dreht. Das Mitziehen zieht nur hinterher, nie voraus. Ohne
    /// beides war die Hilfe beim laufenden Ziel schlechter als keine
    /// (gemessen, UEBERGABE.md).
    ///
    /// Wie stark, steht je Waffe in RioWaffenDaten (Gruppe Zielhilfe). Davon
    /// nimmt die Stufe (Aus, Leicht, Normal) und das Geraet einen Anteil:
    /// Touch voll, Gamepad schwaecher, Maus gar nicht. Haltungen aendern
    /// nichts - Liegen hilft beim Wackeln, nicht beim Zielen.
    ///
    /// Ziele sind alle <see cref="RioZiel"/> in <see cref="RioZiel.Alle"/>,
    /// die leben, in der Reichweite der Waffe sind und im Kegel um das
    /// Fadenkreuz liegen. Die besten drei (nach Winkel und Entfernung)
    /// bekommen einen Sichtstrahl, das erste sichtbare gewinnt: keine Hilfe
    /// durch Waende. Kein Speicher je Bild.
    ///
    /// Stufe wechseln: F6, das Optionsfeld im HUD, oder <see cref="Stufe"/>.
    /// Im Editor zeigt die Szene-Ansicht Kegel und Ziel als Gizmo; die Werte
    /// unten lassen sich im Play Mode im Inspector aendern (Objekt
    /// RioKampfHUD), die Waffenwerte im Asset der Waffe.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class RioZielhilfe : MonoBehaviour
    {
        const string Schluessel = "RioZielhilfeStufe";
        const string AlterSchluessel = "RioZielhilfe";
        const int Kandidaten = 3;

        // ------------------------------------------------ Stufe

        static int _stufe = -1;

        /// <summary>Die Stufe. Setzen speichert sie.</summary>
        public static RioZielhilfeStufe Stufe
        {
            get
            {
                if (_stufe < 0) _stufe = Laden();
                return (RioZielhilfeStufe)_stufe;
            }
            set
            {
                _stufe = Mathf.Clamp((int)value, 0, 2);
                PlayerPrefs.SetInt(Schluessel, _stufe);
                PlayerPrefs.Save();
                GeschaltetUm = Time.unscaledTime;
            }
        }

        /// <summary>Alt: an oder aus. An ist Normal.</summary>
        public static bool An
        {
            get => Stufe != RioZielhilfeStufe.Aus;
            set => Stufe = value ? RioZielhilfeStufe.Normal : RioZielhilfeStufe.Aus;
        }

        /// <summary>Aus, Leicht, Normal, wieder Aus.</summary>
        public static void StufeWeiter() => Stufe = (RioZielhilfeStufe)(((int)Stufe + 1) % 3);

        /// <summary>Wann die Stufe zuletzt gewechselt wurde (fuer die Meldung im HUD).</summary>
        public static float GeschaltetUm { get; private set; } = -99f;

        static int Laden()
        {
            if (PlayerPrefs.HasKey(Schluessel)) return Mathf.Clamp(PlayerPrefs.GetInt(Schluessel), 0, 2);
            // Der alte Schalter (F6 an/aus): wer ihn aus hatte, behaelt aus
            if (PlayerPrefs.HasKey(AlterSchluessel) && PlayerPrefs.GetInt(AlterSchluessel) == 0) return 0;
            return (int)RioZielhilfeStufe.Normal;
        }

        // ------------------------------------------------ fuer andere

        /// <summary>Das Ziel, bei dem gerade geholfen wird, oder null.</summary>
        public static RioZiel Ziel { get; private set; }

        /// <summary>0 bis 1, weich: das Fadenkreuz liegt auf einem gueltigen Ziel (Farbe im HUD).</summary>
        public static float AufZiel { get; private set; }

        /// <summary>Stufe mal Geraet, 0 bis etwa 1. Auch der Nahkampf richtet sich danach.</summary>
        public static float Staerke { get; private set; }

        /// <summary>Dreht gerade auf ein Ziel ein.</summary>
        public static bool Einrastet => _da != null && _da._rastZiel != null;

        static RioZielhilfe _da;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _stufe = -1;
            GeschaltetUm = -99f;
            Ziel = null;
            AufZiel = 0f;
            Staerke = 0f;
            _da = null;
        }

        // ------------------------------------------------ Werte

        [Header("Stufen: Anteil der Werte aus der Waffe")]
        [Range(0f, 1f)] public float leicht = 0.5f;
        [Range(0f, 1.5f)] public float normal = 1f;

        [Header("Geraete: Anteil")]
        [Range(0f, 1.5f)] public float touch = 1f;
        [Range(0f, 1.5f)] public float gamepad = 0.6f;
        [Range(0f, 1.5f)] public float maus = 0f;

        [Header("Erfassung")]
        [Tooltip("Der Kegel deckt am Ziel hoechstens so viele Meter neben dem Koerper ab. "
               + "Sonst klebt das Kreuz auf 40 m schon 4 m neben dem Gegner.")]
        public float zielBreite = 1.6f;
        [Tooltip("Kleinster Kegel in Grad, auch auf grosse Entfernung.")]
        public float kegelMin = 1.2f;
        [Tooltip("Wie stark die Entfernung bei der Wahl zaehlt (0: nur der Winkel).")]
        public float entfernungGewicht = 0.35f;
        [Tooltip("Fadenkreuz gilt als 'auf dem Ziel' innerhalb dieses Radius um die Linie Huefte-Kopf (m).")]
        public float trefferRadius = 0.35f;

        [Header("Mitziehen und Einrasten")]
        [Tooltip("Ab so viel eigener Drehung (Grad je Sekunde) dreht der Spieler selbst.")]
        public float drehenAb = 3f;
        [Tooltip("Mitziehen hoechstens so schnell, Grad je Sekunde.")]
        public float zugMax = 60f;
        [Tooltip("So lange dauert das Einrasten, Sekunden.")]
        public float einrastDauer = 0.15f;

        [Header("Glaetten")]
        [Tooltip("Bremse und Mitziehen folgen in dieser Zeit (Sekunden), damit nichts springt.")]
        public float glaetten = 0.08f;

        [Header("Anzeige (wird gesetzt, zum Ansehen)")]
        public RioZiel jetztZiel;
        public RioZielhilfeStufe jetztStufe;
        public RioEingabeGeraet jetztGeraet;
        public float jetztStaerke;
        public float jetztWinkel;
        public float jetztKegel;
        public float jetztBremse = 1f;
        public Vector2 jetztZug;
        [Tooltip("Was die Bremse beim Nachfuehren zurueckgibt, Grad/s.")]
        public Vector2 jetztFrei;
        public bool jetztEinrasten;

        // ------------------------------------------------ Zustand

        readonly RioZiel[] _kZiel = new RioZiel[Kandidaten];
        readonly float[] _kWert = new float[Kandidaten];
        readonly float[] _kWinkel = new float[Kandidaten];
        readonly float[] _kErlaubt = new float[Kandidaten];
        readonly float[] _kAbstand = new float[Kandidaten];
        int _kAnzahl;
        static readonly RaycastHit[] _treffer = new RaycastHit[16];

        RioZiel _best;
        float _bestWinkel, _bestErlaubt, _bestAbstand;
        bool _koerperSichtbar, _drauf;
        float _kegelBild, _weite;

        float _bremse = 1f;
        Vector2 _zug;
        RioZiel _zugZiel;
        Vector3 _zugVorher;
        Vector2 _zielDreh;

        bool _zieltVorher;
        RioZiel _rastZiel;
        float _rastAb, _rastP;
        Vector3 _rastVersatz;

        Camera _kamera;
        ThirdPersonCamera _blick;

        void OnEnable() => _da = this;
        void OnDisable()
        {
            if (_da == this) _da = null;
            ThirdPersonCamera.Verlangsamung = 1f;
            ThirdPersonCamera.Zug = Vector2.zero;
        }

        // ------------------------------------------------ jedes Bild

        void Update()
        {
            var tasten = Keyboard.current;
            if (tasten != null && tasten.f6Key.wasPressedThisFrame) StufeWeiter();

            var geraet = RioKampfEingabe.Geraet;
            float g = geraet == RioEingabeGeraet.Touch ? touch
                    : geraet == RioEingabeGeraet.Pad ? gamepad : maus;
            var stufe = Stufe;
            float s = stufe == RioZielhilfeStufe.Aus ? 0f : stufe == RioZielhilfeStufe.Leicht ? leicht : normal;
            Staerke = g * s;

            var st = RioKampfStatus.Spieler;
            var w = st != null ? st.Waffe : null;
            Suchen(st, w);
            _drauf = _best != null && _bestWinkel <= Mathf.Atan2(trefferRadius, _bestAbstand) * Mathf.Rad2Deg;
            Wirken(st, w, Time.deltaTime);

            // Fadenkreuz auf dem Ziel: unabhaengig von der Stufe, es ist nur Anzeige
            AufZiel = Mathf.MoveTowards(AufZiel, _drauf ? 1f : 0f, Time.unscaledDeltaTime / 0.12f);
            Ziel = _best;

            jetztZiel = _best;
            jetztStufe = stufe;
            jetztGeraet = geraet;
            jetztStaerke = Staerke;
            jetztWinkel = _best != null ? _bestWinkel : 0f;
            jetztKegel = _kegelBild;
            jetztBremse = _bremse;
            jetztZug = _zug;
            jetztEinrasten = _rastZiel != null;
        }

        // ------------------------------------------------ Ziel suchen

        void Suchen(IRioKampfStatus st, Rio.Waffenrad.RioWaffenDaten w)
        {
            _best = null;
            _kAnzahl = 0;
            _kegelBild = 0f;

            var kamera = Camera.main;
            if (kamera != _kamera)
            {
                _kamera = kamera;
                _blick = kamera != null ? kamera.GetComponent<ThirdPersonCamera>() : null;
            }
            if (st == null || w == null || kamera == null || !st.Schusswaffe || st.Wechselt) return;
            if (Rio.Waffenrad.RioWaffenrad.IstOffen || RioKugelKamera.Aktiv || ThirdPersonCamera.Uebernommen) return;
            if (w.zielhilfeKegel <= 0f) return;
            if (w.zielhilfeNurImAnschlag && !st.Zielt) return;

            // Im Zoom schrumpft der Kegel mit: er ist auf dem Schirm gleich gross
            float blend = _blick != null ? Mathf.SmoothStep(0f, 1f, _blick.ZielBlend) : 0f;
            float fov = Mathf.Lerp(1f, ThirdPersonCamera.ZielFovFaktor, blend);
            _kegelBild = w.zielhilfeKegel * fov;
            _weite = w.ZielhilfeWeite;

            var k = kamera.transform;
            Vector3 auge = k.position;
            Vector3 vorn = k.forward;
            var wurzel = st.Wurzel;
            float unten = Mathf.Min(kegelMin, _kegelBild);

            var alle = RioZiel.Alle;
            for (int i = 0; i < alle.Count; i++)
            {
                var z = alle[i];
                if (z == null || !z.Lebt) continue;
                if (wurzel != null && z.transform.IsChildOf(wurzel)) continue;
                Vector3 koerper = z.Koerper;
                float d = Vector3.Distance(koerper, auge);
                if (d < 0.5f || d > _weite) continue;
                float erlaubt = Mathf.Clamp(Mathf.Atan2(zielBreite, d) * Mathf.Rad2Deg, unten, _kegelBild);
                float winkel = WinkelZurAchse(auge, vorn, koerper, z.Kopf);
                if (winkel > erlaubt) continue;
                Einordnen(z, winkel / erlaubt + entfernungGewicht * d / Mathf.Max(1f, _weite), winkel, erlaubt, d);
            }

            // Sicht nur fuer die besten drei, in ihrer Reihenfolge
            for (int j = 0; j < _kAnzahl; j++)
            {
                var z = _kZiel[j];
                bool koerper = Sicht(auge, z.Koerper, z, wurzel);
                if (!koerper && !Sicht(auge, z.Kopf, z, wurzel)) continue;
                _best = z;
                _bestWinkel = _kWinkel[j];
                _bestErlaubt = _kErlaubt[j];
                _bestAbstand = _kAbstand[j];
                _koerperSichtbar = koerper;
                break;
            }
            for (int j = 0; j < Kandidaten; j++) _kZiel[j] = null;
        }

        /// <summary>
        /// Winkel zwischen Blick und der Achse des Ziels (Huefte bis Kopf):
        /// wer auf Kopf oder Bauch zielt, zielt auch "aufs Ziel".
        /// </summary>
        static float WinkelZurAchse(Vector3 auge, Vector3 vorn, Vector3 koerper, Vector3 kopf) =>
            Vector3.Angle(vorn, AchsPunkt(auge, vorn, koerper, kopf) - auge);

        /// <summary>Der Punkt der Koerperachse (Huefte bis Kopf), der dem Blick am naechsten liegt.</summary>
        static Vector3 AchsPunkt(Vector3 auge, Vector3 vorn, Vector3 koerper, Vector3 kopf)
        {
            Vector3 a = koerper - Vector3.up * 0.35f;
            Vector3 v = kopf - a;
            Vector3 w0 = auge - a;
            float b = Vector3.Dot(vorn, v);
            float c = Vector3.Dot(v, v);
            float d = Vector3.Dot(vorn, w0);
            float e = Vector3.Dot(v, w0);
            float nenner = c - b * b;   // |vorn| = 1
            float t = nenner > 1e-6f ? Mathf.Clamp01((e - b * d) / nenner) : 0f;
            return a + v * t;
        }

        /// <summary>
        /// Mitziehen nur hinterher, nie voraus: liegt das Kreuz in der
        /// Laufrichtung schon vor der Achse, laeuft der Zug bis zum
        /// Koerperrand aus. Sonst schiebt er zusammen mit dem eigenen
        /// Vorhalten des Spielers uebers Ziel hinaus.
        /// </summary>
        static float Nachziehen(float fehler, float dreh, float halb) =>
            1f - Mathf.SmoothStep(0f, Mathf.Max(0.05f, halb), -fehler * Mathf.Sign(dreh));

        void Einordnen(RioZiel z, float wert, float winkel, float erlaubt, float abstand)
        {
            int stelle = _kAnzahl;
            while (stelle > 0 && _kWert[stelle - 1] > wert) stelle--;
            if (stelle >= Kandidaten) return;
            int bis = Mathf.Min(_kAnzahl, Kandidaten - 1);
            for (int i = bis; i > stelle; i--)
            {
                _kZiel[i] = _kZiel[i - 1];
                _kWert[i] = _kWert[i - 1];
                _kWinkel[i] = _kWinkel[i - 1];
                _kErlaubt[i] = _kErlaubt[i - 1];
                _kAbstand[i] = _kAbstand[i - 1];
            }
            _kZiel[stelle] = z;
            _kWert[stelle] = wert;
            _kWinkel[stelle] = winkel;
            _kErlaubt[stelle] = erlaubt;
            _kAbstand[stelle] = abstand;
            if (_kAnzahl < Kandidaten) _kAnzahl++;
        }

        /// <summary>
        /// Sieht die Kamera diesen Punkt? Das erste, was der Strahl trifft
        /// (ausser der eigenen Figur), muss das Ziel selbst sein - oder
        /// nichts vor dem Punkt.
        /// </summary>
        static bool Sicht(Vector3 auge, Vector3 punkt, RioZiel z, Transform wurzel)
        {
            Vector3 weg = punkt - auge;
            float d = weg.magnitude;
            if (d < 0.01f) return true;
            int n = Physics.RaycastNonAlloc(auge, weg / d, _treffer, d + 0.3f, ~0, QueryTriggerInteraction.Ignore);
            float naechst = float.MaxValue;
            Collider erster = null;
            for (int i = 0; i < n; i++)
            {
                var c = _treffer[i].collider;
                if (wurzel != null && c.transform.IsChildOf(wurzel)) continue;
                if (_treffer[i].distance < naechst)
                {
                    naechst = _treffer[i].distance;
                    erster = c;
                }
            }
            if (erster == null) return true;
            if (RioKampfRegeln.Finden(erster, out var v, out _) && ReferenceEquals(v, z.Verwundbar)) return true;
            return naechst > d - 0.25f;
        }

        // ------------------------------------------------ helfen

        void Wirken(IRioKampfStatus st, Rio.Waffenrad.RioWaffenDaten w, float dt)
        {
            float sollBremse = 1f;
            Vector2 sollZug = Vector2.zero;
            Vector2 sollZielDreh = Vector2.zero;
            Vector2 rast = Vector2.zero;
            bool zielt = st != null && st.Zielt;

            if (_best != null && Staerke > 0f && st.Wurzel != null)
            {
                float nah = 1f - Mathf.Clamp01(_bestWinkel / Mathf.Max(0.01f, _bestErlaubt));

                // Bremse: zum Rand des Kegels weich auslaufend
                sollBremse = 1f - Mathf.Clamp01(w.zielhilfeBremse * Staerke) * Mathf.SmoothStep(0f, 1f, nah);

                // Winkelbewegung des Ziels, vom Drehpunkt der Kamera aus
                // gesehen (Grad je Sekunde, rechts und hoch)
                Vector3 jetzt = _best.Koerper - (st.Wurzel.position + Vector3.up * 1.5f);
                if (ReferenceEquals(_best, _zugZiel) && dt > 0f)
                {
                    sollZielDreh = new Vector2(Mathf.DeltaAngle(Gier(_zugVorher), Gier(jetzt)),
                                               Nick(jetzt) - Nick(_zugVorher)) / dt;

                    // Mitziehen: so viel davon, wie die Waffe sagt. Nur wenn
                    // der Spieler selbst zielt oder dreht.
                    bool dreht = ThirdPersonCamera.EigeneDrehung.sqrMagnitude > drehenAb * drehenAb;
                    if (w.zielhilfeZug > 0f && (zielt || dreht))
                    {
                        float anteil = w.zielhilfeZug * Staerke * Mathf.Clamp01(nah * 2f);
                        sollZug = Vector2.ClampMagnitude(sollZielDreh * anteil, zugMax);
                        if (_kamera != null)
                        {
                            var k = _kamera.transform;
                            Vector2 fehler = Fehler(k, AchsPunkt(k.position, k.forward, _best.Koerper, _best.Kopf));
                            float halb = Mathf.Atan2(trefferRadius, Mathf.Max(1f, _bestAbstand)) * Mathf.Rad2Deg;
                            sollZug.x *= Nachziehen(fehler.x, sollZielDreh.x, halb);
                            sollZug.y *= Nachziehen(fehler.y, sollZielDreh.y, halb);
                        }
                    }
                }
                _zugZiel = _best;
                _zugVorher = jetzt;
            }
            else _zugZiel = null;

            // Nachfuehren ungebremst: die Bremse soll Ueberschiessen und
            // Zittern daempfen, nicht das Mitgehen mit einem laufenden Ziel -
            // sonst hebt sie das Mitziehen auf und das Ziel laeuft davon. Der
            // Teil der eigenen Drehung, der dem Ziel folgt, bekommt zurueck,
            // was die Bremse genommen hat; gebremst wird nur, was schneller
            // als das Ziel oder gegen es dreht. Ohne eigene Drehung nichts.
            // Die eigene Drehung ist ein Bild alt, mit der Bremse von damals.
            Vector2 frei = Vector2.zero;
            if (_bremse < 0.999f && _zielDreh.sqrMagnitude > 0.01f)
            {
                Vector2 eigen = ThirdPersonCamera.EigeneDrehung / Mathf.Max(0.2f, _bremse);
                frei = new Vector2(Folgt(eigen.x, _zielDreh.x), Folgt(eigen.y, _zielDreh.y)) * (1f - _bremse);
                frei = Vector2.ClampMagnitude(frei, zugMax);
            }

            // Einrasten: beim Druecken von Zielen, nur auf den sichtbaren
            // Koerper - und nicht, wenn das Kreuz schon drauf liegt: wer
            // auf den Kopf zielt, wird nicht auf die Brust gezogen
            bool druck = zielt && !_zieltVorher;
            _zieltVorher = zielt;
            if (druck && _best != null && _koerperSichtbar && !_drauf && w != null && w.zielhilfeEinrasten
                && Staerke > 0f)
            {
                _rastZiel = _best;
                _rastAb = Time.time;
                _rastP = 0f;
                // Bei Leicht oder am Gamepad nur ein Teil des Wegs: das Ziel
                // ist ein Punkt zwischen Kreuz und Koerper, in der Welt
                // festgemacht. So stimmt der Anteil auch, wenn die Kamera
                // beim Zielen zur Schulter rueckt.
                var k = _kamera.transform;
                Vector3 koerper = _best.Koerper;
                float d = Vector3.Distance(k.position, koerper);
                _rastVersatz = (k.position + k.forward * d - koerper) * (1f - Mathf.Clamp01(Staerke));
            }
            if (_rastZiel != null)
            {
                if (!zielt || !_rastZiel.Lebt || _kamera == null || Staerke <= 0f) _rastZiel = null;
                else if (dt > 0f)
                {
                    // Weich an und aus (SmoothStep), und es zieht immer zum
                    // jetzigen Ort des Ziels: je Bild der Anteil des Rests,
                    // der nach der Kurve faellig ist
                    float tau = Mathf.Clamp01((Time.time - _rastAb) / Mathf.Max(0.01f, einrastDauer));
                    float p1 = Mathf.SmoothStep(0f, 1f, tau);
                    float f = (p1 - _rastP) / Mathf.Max(1e-4f, 1f - _rastP);
                    _rastP = p1;
                    rast = Fehler(_kamera.transform, _rastZiel.Koerper + _rastVersatz) * (f / dt);
                    if (tau >= 1f) _rastZiel = null;
                }
            }

            float a = dt > 0f ? 1f - Mathf.Exp(-dt / Mathf.Max(0.001f, glaetten)) : 0f;
            _bremse = Mathf.Lerp(_bremse, sollBremse, a);
            _zug = Vector2.Lerp(_zug, sollZug, a);
            _zielDreh = Vector2.Lerp(_zielDreh, sollZielDreh, a);
            jetztFrei = frei;
            ThirdPersonCamera.Verlangsamung = _bremse;
            ThirdPersonCamera.Zug = _zug + rast + frei;
        }

        /// <summary>Wie viel der eigenen Drehung dem Ziel folgt: gleiche Richtung, hoechstens so schnell wie das Ziel.</summary>
        static float Folgt(float eigen, float ziel) =>
            eigen * ziel <= 0f ? 0f : Mathf.Sign(ziel) * Mathf.Min(Mathf.Abs(eigen), Mathf.Abs(ziel));

        static float Gier(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        static float Nick(Vector3 v) =>
            Mathf.Atan2(v.y, Mathf.Sqrt(v.x * v.x + v.z * v.z)) * Mathf.Rad2Deg;

        /// <summary>Wie weit der Punkt neben dem Blick liegt: Grad nach rechts und nach oben.</summary>
        static Vector2 Fehler(Transform k, Vector3 punkt)
        {
            Vector3 lokal = Quaternion.Inverse(k.rotation) * (punkt - k.position);
            return new Vector2(Mathf.Atan2(lokal.x, lokal.z) * Mathf.Rad2Deg,
                               Mathf.Atan2(lokal.y, Mathf.Sqrt(lokal.x * lokal.x + lokal.z * lokal.z)) * Mathf.Rad2Deg);
        }

        // ------------------------------------------------ Debug-Ansicht

        void OnDrawGizmos()
        {
            if (!Application.isPlaying || _kamera == null || _kegelBild <= 0f) return;
            var k = _kamera.transform;
            Vector3 auge = k.position;

            // Kegel: Ringe bei 5 m, 15 m und am Ende der Reichweite
            Gizmos.color = new Color(0.85f, 0.76f, 0.63f, 0.8f);
            float[] abstaende = { 5f, 15f, Mathf.Min(_weite, 60f) };
            foreach (float d in abstaende)
            {
                float erlaubt = Mathf.Clamp(Mathf.Atan2(zielBreite, d) * Mathf.Rad2Deg,
                                            Mathf.Min(kegelMin, _kegelBild), _kegelBild);
                Ring(auge + k.forward * d, k.right, k.up, Mathf.Tan(erlaubt * Mathf.Deg2Rad) * d);
                Ring(auge + k.forward * d, k.right, k.up, Mathf.Tan(_kegelBild * Mathf.Deg2Rad) * d);
            }
            Gizmos.DrawLine(auge, auge + k.forward * Mathf.Min(_weite, 60f));

            if (_best != null)
            {
                Gizmos.color = _rastZiel != null ? Color.cyan : new Color(0.18f, 0.37f, 0.24f, 1f);
                Gizmos.DrawLine(auge, _best.Koerper);
                Gizmos.DrawWireSphere(_best.Koerper, 0.2f);
                Gizmos.color = new Color(0.69f, 0.23f, 0.13f, 1f);
                Gizmos.DrawWireSphere(_best.Kopf, 0.13f);
            }
        }

        static void Ring(Vector3 mitte, Vector3 rechts, Vector3 oben, float radius)
        {
            const int teile = 32;
            Vector3 vorher = mitte + rechts * radius;
            for (int i = 1; i <= teile; i++)
            {
                float w = i * Mathf.PI * 2f / teile;
                Vector3 p = mitte + (rechts * Mathf.Cos(w) + oben * Mathf.Sin(w)) * radius;
                Gizmos.DrawLine(vorher, p);
                vorher = p;
            }
        }
    }
}
