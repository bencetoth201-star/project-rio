using UnityEngine;
using UnityEngine.InputSystem;

namespace Rio.Player
{
    /// <summary>
    /// Kamera hinter der Schulter, wie im Konzept festgelegt.
    /// Maus oder rechter Stick drehen, die Kamera rueckt bei Hindernissen
    /// naeher heran, damit man nicht durch Haeuser schaut.
    /// Escape gibt den Mauszeiger wieder frei.
    ///
    /// Beim Zielen rueckt sie heran und zur rechten Schulter. Das ist
    /// nicht Geschmack, sondern Notwendigkeit: das Fadenkreuz sitzt in
    /// der Bildmitte, und aus der Hueftansicht steht dort der Ruecken der
    /// eigenen Figur. Man zielt auf sich selbst. Mit dem Versatz steht
    /// die Figur links im Bild und die Bildmitte ist frei.
    ///
    /// Der Versatz dreht mit der Blickrichtung mit, nicht mit der Figur.
    /// Sonst wanderte die Schulter beim Drehen durchs Bild.
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        /// <summary>
        /// Maus und rechter Stick drehen die Kamera nicht, solange das
        /// gesetzt ist - etwa beim offenen Waffenrad, wo beide zum Waehlen
        /// gebraucht werden. Wer es setzt, nimmt es auch wieder zurueck.
        /// </summary>
        public static bool BlickGesperrt;

        /// <summary>
        /// Sichtfeld im Anschlag als Anteil des normalen (Zoom). Setzt die
        /// Waffe; 1 heisst kein Zoom, 0,25 ist ein Zielfernrohr.
        /// </summary>
        public static float ZielFovFaktor = 1f;

        /// <summary>
        /// Zielhilfe: Faktor auf die Empfindlichkeit (unter 1 bremst das
        /// Fadenkreuz am Gegner) und ein leichter Zug zum Ziel, Grad je
        /// Sekunde (x gieren, y nicken). Setzt RioZielhilfe.
        /// </summary>
        public static float Verlangsamung = 1f;
        public static Vector2 Zug;

        /// <summary>
        /// Schusswaffe gezogen, aber nicht im Anschlag: die Kamera rueckt
        /// ein Stueck an die Schulter. Sonst liegt das Fadenkreuz in der
        /// Bildmitte genau auf dem Hinterkopf der Figur, und man sieht
        /// nicht, worauf man aus der Huefte schiesst. Setzt die Waffenwahl.
        /// </summary>
        public static bool Bereit;

        // Rueckstoss: Ziel des Rucks und der Ruck selbst, in Grad (x seitlich, y hoch)
        static Vector2 _stossZiel, _stoss;

        // ---- Haltungen und Spielgefuehl (Bence, Dezember). Alles nur
        // dazugekommen; solange niemand diese Felder setzt, verhaelt sich
        // die Kamera wie vorher.

        /// <summary>So weit sinkt die Kamera, in Metern (Hocken, Liegen). Setzt RioFigurHaltung.</summary>
        public static float Senken;

        /// <summary>Schulter im Anschlag: 1 rechts, -1 links. Die Kamera gleitet hinueber.</summary>
        public static float Schulter = 1f;

        /// <summary>
        /// Blick um die Hochachse begrenzen, etwa im Liegen oder am
        /// Zweibein: hoechstens GierGrenze Grad um GierMitte. 180 heisst frei.
        /// </summary>
        public static float GierGrenze = 180f;
        public static float GierMitte;

        /// <summary>Zusaetzliche Blickgrenzen (Grad, positiv nach unten), etwa im Liegen.</summary>
        public static float NickenMin = -90f, NickenMax = 90f;

        /// <summary>
        /// Wackeln des Zielfernrohrs, Grad (x zur Seite, y hoch). Setzt die
        /// Figur in jedem Bild; der Schuss geht dorthin, wohin die Kamera
        /// mit Wackeln schaut.
        /// </summary>
        public static Vector2 Wackeln;

        /// <summary>
        /// Jemand anderes fuehrt die Kamera (Kugel-Kamera). Solange das
        /// gesetzt ist, stellt sich diese hier nicht.
        /// </summary>
        public static bool Uebernommen;

        /// <summary>
        /// Wie schnell der Spieler im letzten Bild selbst gedreht hat (Maus,
        /// Finger, Stick), Grad je Sekunde (x gieren, y nicken). Ohne
        /// Zug der Zielhilfe, Rueckstoss und Wackeln; die Bremse
        /// (Verlangsamung) steckt schon drin. Liest die Zielhilfe: sie
        /// zieht nur mit, solange der Spieler selbst zielt oder dreht.
        /// Zusatz von Bence (Zielhilfe), Felix Bescheid.
        /// </summary>
        public static Vector2 EigeneDrehung;

        static float _trauma, _fovStoss;

        /// <summary>Schuetteln, 0 bis 1 dazu. Klingt von selbst ab.</summary>
        public static void Schuetteln(float staerke) => _trauma = Mathf.Min(1f, _trauma + staerke);

        /// <summary>Sichtfeld kurz weiten, in Grad. Klingt schnell ab.</summary>
        public static void FovStoss(float grad) => _fovStoss = Mathf.Min(_fovStoss + grad, 8f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            BlickGesperrt = false;
            ZielFovFaktor = 1f;
            Verlangsamung = 1f;
            Zug = Vector2.zero;
            Bereit = false;
            _stossZiel = _stoss = Vector2.zero;
            Senken = 0f;
            Schulter = 1f;
            GierGrenze = 180f;
            GierMitte = 0f;
            NickenMin = -90f;
            NickenMax = 90f;
            Wackeln = Vector2.zero;
            Uebernommen = false;
            EigeneDrehung = Vector2.zero;
            _trauma = _fovStoss = 0f;
        }

        /// <summary>
        /// Rueckstoss eines Schusses: die Kamera ruckt hoch und zur Seite
        /// und stellt sich weich wieder zurueck. Der Schuss geht dorthin,
        /// wohin die Kamera schaut - im Dauerfeuer klettert man also, wenn
        /// man nicht gegenhaelt.
        /// </summary>
        public static void Rueckstoss(float hoch, float seite)
        {
            _stossZiel.x += seite;
            _stossZiel.y = Mathf.Min(_stossZiel.y + hoch, 9f);
        }

        [Header("Rueckstoss")]
        [Tooltip("Wie schnell der Ruck kommt (je Sekunde).")]
        public float stossTempo = 38f;
        [Tooltip("Wie schnell er sich zurueckstellt (je Sekunde).")]
        public float stossErholung = 7f;

        float _fovNormal = -1f;
        Camera _kamera;

        [Header("Ziel")]
        public Transform target;
        public Vector3 targetOffset = new Vector3(0f, 1.45f, 0f);
        // 6 m war zu weit, 3,6 m immer noch. Bei 2,6 m fuellt die Figur
        // etwa ein Drittel der Bildhoehe - nah genug, um Haltung und
        // Schritte zu sehen, weit genug, um die Strasse vor sich zu
        // ueberblicken. Das ist der Abstand, den die meisten Spiele dieser
        // Art benutzen.
        public float distance = 2.6f;

        [Header("Drehen")]
        public float mouseSensitivity = 0.12f;
        public float stickSensitivity = 150f;
        public float minPitch = -20f;
        public float maxPitch = 65f;

        [Header("Zielen")]
        [Tooltip("Abstand im Anschlag. Naeher als im Gehen, sonst zielt man "
               + "ueber die eigene Schulter hinweg ins Nichts.")]
        public float zielAbstand = 1.45f;

        [Tooltip("Drehpunkt im Anschlag, in Blickrichtung gerechnet. "
               + "X nach rechts schiebt die Figur aus der Bildmitte.")]
        public Vector3 zielVersatz = new Vector3(0.5f, 1.54f, 0f);

        [Tooltip("Empfindlichkeit im Anschlag. Kleiner als im Gehen: beim "
               + "Zielen will man Grad treffen, nicht Richtungen.")]
        public float zielEmpfindlichkeit = 0.06f;

        [Tooltip("Sekunden fuer das Heranrucken und zurueck.")]
        public float zielBlende = 0.16f;

        [Tooltip("Mit gezogener Schusswaffe: so weit (0 bis 1) rueckt die "
               + "Kamera schon ohne Anschlag zur Schulter. Nur Lage und "
               + "Abstand, kein Zoom.")]
        [Range(0f, 1f)] public float bereitAnteil = 0.6f;

        [Tooltip("Sekunden fuer das Ruecken zur Schulter beim Ziehen.")]
        public float bereitBlende = 0.3f;

        [Tooltip("Blickgrenze nach oben im Anschlag. Weiter als im Gehen, "
               + "damit man ueber sich schiessen kann.")]
        public float zielMinPitch = -58f;

        [Tooltip("Blickgrenze nach unten im Anschlag.")]
        public float zielMaxPitch = 72f;

        [Header("Schuetteln und Schulter")]
        [Tooltip("Groesster Ausschlag beim Schuetteln, Grad.")]
        public float schuettelGrad = 2.4f;
        [Tooltip("Wie schnell es zittert, je Sekunde.")]
        public float schuettelTakt = 24f;
        [Tooltip("Wie schnell es abklingt, Anteil je Sekunde.")]
        public float schuettelAbbau = 2.8f;
        [Tooltip("Wie schnell der FOV-Stoss abklingt, je Sekunde.")]
        public float fovErholung = 9f;
        [Tooltip("Sekunden fuer den Schulterwechsel.")]
        public float schulterBlende = 0.22f;

        [Header("Hindernisse")]
        public float collisionRadius = 0.3f;
        public float minDistance = 1.3f;

        // ---- Nachziehen (Bence, Dezember, Bewegungsgefuehl). Nur
        // dazugekommen: mit 0 bei beiden Werten folgt die Kamera starr wie vorher.
        [Header("Nachziehen")]
        [Tooltip("Sekunden, in denen die Kamera einer Stufe in der Hoehe nachzieht. "
               + "Der CharacterController steigt eine Stufe in einem Bild hoch "
               + "(Step Offset bis 0,35 m); starr folgend sprang das Bild auf "
               + "Treppen bei jeder Stufe. 0: starr.")]
        public float hoeheGlaettung = 0.08f;
        [Tooltip("Weiter als so viele Meter bleibt die Hoehe nie zurueck "
               + "(Fallen, Springen, Versetzen).")]
        public float hoeheHoechstens = 0.35f;
        [Tooltip("Sekunden, in denen die Kamera nach einem Hindernis wieder auf "
               + "Abstand geht. Heran geht sie sofort (sonst steckt sie in der "
               + "Wand), zurueck sanft: vorher sprang sie heraus, sobald eine "
               + "Saeule aus dem Blick war. 0: sofort.")]
        public float abstandRueckkehr = 0.25f;

        [Header("Mauszeiger")]
        public bool lockCursor = true;

        float _yaw;
        float _pitch = 14f;
        float _zielBlend;
        float _bereit;
        float _schulter = 1f;
        float _senken;
        Rio.Figur.RioFigurWaffe _waffe;
        readonly RaycastHit[] _hits = new RaycastHit[12];
        float _fokusHoehe, _fokusTempo;     // nachgezogene Hoehe der Figur
        bool _fokusDa;
        float _kuerzung, _kuerzungTempo;    // so viel naeher als gewollt (Hindernis), m

        /// <summary>Wie weit die Kamera im Anschlag ist, 0 bis 1.</summary>
        public float ZielBlend { get { return _zielBlend; } }

        /// <summary>
        /// Blick setzen, Gieren und Nicken in Grad - etwa nachdem die Figur
        /// versetzt wurde (Testgelaende, F9). Zusatz von Bence, Felix Bescheid.
        /// </summary>
        public void BlickSetzen(float gieren, float nicken)
        {
            _yaw = gieren;
            _pitch = nicken;
        }

        void Start()
        {
            _kamera = GetComponent<Camera>();
            if (_kamera != null) _fovNormal = _kamera.fieldOfView;
            _yaw = transform.eulerAngles.y;
            if (lockCursor) SetCursor(true);
        }

        void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) SetCursor(false);

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && lockCursor) SetCursor(true);
        }

        void LateUpdate()
        {
            if (target == null || Uebernommen)
            {
                // Nach einer Uebernahme (Zwischensequenz) wieder vom Fleck weg
                _fokusDa = false;
                return;
            }

            // Die Figur wird erst beim Einsetzen unter den Spieler
            // gehaengt, die Kamera steht schon vorher in der Szene. Darum
            // nachtraeglich suchen, solange nichts da ist.
            if (_waffe == null)
                _waffe = target.GetComponentInChildren<Rio.Figur.RioFigurWaffe>();

            bool zielt = _waffe != null && _waffe.Zielt;
            float schritt = Time.deltaTime / Mathf.Max(zielBlende, 0.0001f);
            _zielBlend = Mathf.MoveTowards(_zielBlend, zielt ? 1f : 0f, schritt);

            // Weich, nicht linear: der Ruck an die Schulter soll am Anfang
            // und am Ende langsamer sein als in der Mitte.
            float t = Mathf.SmoothStep(0f, 1f, _zielBlend);

            // Lage an der Schulter: im Anschlag ganz, mit gezogener Waffe
            // zum Teil. Empfindlichkeit, Zoom und Blickgrenzen bleiben bei t.
            _bereit = Mathf.MoveTowards(_bereit, Bereit ? 1f : 0f,
                                        Time.deltaTime / Mathf.Max(bereitBlende, 0.0001f));
            float lage = Mathf.Max(t, Mathf.SmoothStep(0f, 1f, _bereit) * bereitAnteil);

            float empfindlich = Mathf.Lerp(mouseSensitivity, zielEmpfindlichkeit, t);
            // Im Zielfernrohr dreht derselbe Mausweg weniger, sonst ist
            // bei vierfachem Zoom kein Ziel zu halten.
            empfindlich *= Mathf.Lerp(1f, Mathf.Max(0.2f, ZielFovFaktor), t) * Verlangsamung;
            // Schulter: gleitet hinueber, statt zu springen
            _schulter = Mathf.MoveTowards(_schulter, Schulter >= 0f ? 1f : -1f,
                                          2f * Time.deltaTime / Mathf.Max(schulterBlende, 0.0001f));
            Vector3 zielV = zielVersatz;
            zielV.x *= Mathf.SmoothStep(-1f, 1f, _schulter * 0.5f + 0.5f);
            Vector3 versatz = Vector3.Lerp(targetOffset, zielV, lage);
            _senken = Senken;
            versatz.y -= _senken;
            float abstand = Mathf.Lerp(distance, zielAbstand, lage);
            float unten = Mathf.Lerp(minPitch, zielMinPitch, t);
            float oben = Mathf.Lerp(maxPitch, zielMaxPitch, t);

            float eigenGieren = _yaw, eigenNicken = _pitch;
            Mouse mouse = Mouse.current;
            if (!BlickGesperrt && mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * empfindlich;
                _pitch -= delta.y * empfindlich;
            }

            Gamepad pad = Gamepad.current;
            if (!BlickGesperrt && pad != null)
            {
                // Am Stick wirkt der Anschlag im selben Verhaeltnis wie an
                // der Maus, sonst zielt es sich mit dem Pad anders.
                float anteil = mouseSensitivity <= 0.0001f
                             ? 1f : empfindlich / mouseSensitivity;
                Vector2 stick = pad.rightStick.ReadValue();
                _yaw += stick.x * stickSensitivity * anteil * Time.deltaTime;
                _pitch -= stick.y * stickSensitivity * anteil * Time.deltaTime;
            }

            if (Time.deltaTime > 0f)
                EigeneDrehung = new Vector2(_yaw - eigenGieren, eigenNicken - _pitch) / Time.deltaTime;

            if (!BlickGesperrt)
            {
                _yaw += Zug.x * Time.deltaTime;
                _pitch -= Zug.y * Time.deltaTime;
            }

            _pitch = Mathf.Clamp(_pitch, unten, oben);
            _pitch = Mathf.Clamp(_pitch, NickenMin, NickenMax);
            if (GierGrenze < 179f)
            {
                float weg = Mathf.DeltaAngle(GierMitte, _yaw);
                if (Mathf.Abs(weg) > GierGrenze)
                    _yaw = GierMitte + Mathf.Sign(weg) * GierGrenze;
            }

            // Rueckstoss: der Ruck folgt seinem Ziel schnell, das Ziel
            // laeuft langsam auf null zurueck. So kommt der Ruck hart und
            // geht weich.
            float dt = Time.deltaTime;
            _stossZiel = Vector2.Lerp(_stossZiel, Vector2.zero, 1f - Mathf.Exp(-stossErholung * dt));
            _stoss = Vector2.Lerp(_stoss, _stossZiel, 1f - Mathf.Exp(-stossTempo * dt));

            // Schuetteln: Rauschen, das mit dem Quadrat des Traumas waechst
            _trauma = Mathf.MoveTowards(_trauma, 0f, schuettelAbbau * dt);
            _fovStoss = Mathf.Lerp(_fovStoss, 0f, 1f - Mathf.Exp(-fovErholung * dt));
            float wucht = _trauma * _trauma * schuettelGrad;
            float zeit = Time.time * schuettelTakt;
            Vector2 zittern = wucht <= 0.0001f ? Vector2.zero : new Vector2(
                (Mathf.PerlinNoise(zeit, 0.3f) - 0.5f) * 2f * wucht,
                (Mathf.PerlinNoise(0.7f, zeit) - 0.5f) * 2f * wucht);

            // Zoom im Anschlag
            if (_kamera != null && _fovNormal > 0f)
                _kamera.fieldOfView = _fovNormal * Mathf.Lerp(1f, ZielFovFaktor, t) + _fovStoss;

            Quaternion rotation = Quaternion.Euler(
                Mathf.Clamp(_pitch - _stoss.y - Wackeln.y + zittern.y, -80f, 80f),
                _yaw + _stoss.x + Wackeln.x + zittern.x,
                zittern.x * 0.6f);
            // Der Versatz dreht nur um die Hochachse mit. Nimmt man die
            // volle Drehung, wandert die Schulter beim Blick nach oben
            // nach unten aus dem Bild.
            Vector3 focus = NachgezogenePosition() + Quaternion.Euler(0f, _yaw, 0f) * versatz;
            Vector3 back = rotation * Vector3.back;

            float allowed = Zurueckweichen(ClampAgainstGeometry(focus, back, abstand), abstand);
            transform.SetPositionAndRotation(focus + back * allowed, rotation);
        }

        /// <summary>
        /// Position der Figur, die Hoehe weich nachgezogen (Treppenstufen),
        /// hoechstens hoeheHoechstens zurueck. Waagerecht starr: dort
        /// glaettet schon das Tempo der Figur, und das Fadenkreuz soll
        /// nicht hinter der Figur herschwimmen.
        /// </summary>
        Vector3 NachgezogenePosition()
        {
            Vector3 p = target.position;
            if (hoeheGlaettung <= 0f || !_fokusDa)
            {
                _fokusHoehe = p.y;
                _fokusTempo = 0f;
                _fokusDa = true;
                return p;
            }
            _fokusHoehe = Mathf.SmoothDamp(_fokusHoehe, p.y, ref _fokusTempo, hoeheGlaettung,
                                           Mathf.Infinity, Time.deltaTime);
            _fokusHoehe = Mathf.Clamp(_fokusHoehe, p.y - hoeheHoechstens, p.y + hoeheHoechstens);
            p.y = _fokusHoehe;
            return p;
        }

        /// <summary>
        /// Abstand nach einem Hindernis: naeher sofort, weiter weg weich.
        /// Geglaettet wird nur die Kuerzung durch das Hindernis, nicht der
        /// Abstand selbst - das Heranrucken beim Zielen bleibt so schnell
        /// wie vorher.
        /// </summary>
        float Zurueckweichen(float erlaubt, float gewollt)
        {
            float kuerzung = Mathf.Max(0f, gewollt - erlaubt);
            if (abstandRueckkehr <= 0f || kuerzung >= _kuerzung)
            {
                _kuerzung = kuerzung;
                _kuerzungTempo = 0f;
            }
            else
            {
                _kuerzung = Mathf.SmoothDamp(_kuerzung, kuerzung, ref _kuerzungTempo, abstandRueckkehr,
                                             Mathf.Infinity, Time.deltaTime);
            }
            return Mathf.Max(gewollt - _kuerzung, Mathf.Min(minDistance, gewollt));
        }

        /// <summary>
        /// Sucht das naechste Hindernis zwischen Zielpunkt und Kamera.
        /// Treffer an der Figur selbst werden uebersprungen, sonst klebt
        /// die Kamera an deren eigenem Collider fest.
        /// </summary>
        float ClampAgainstGeometry(Vector3 focus, Vector3 direction, float desired)
        {
            int count = Physics.SphereCastNonAlloc(focus, collisionRadius, direction, _hits,
                                                   desired, ~0, QueryTriggerInteraction.Ignore);
            float nearest = desired;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                if (hit.distance <= 0.0001f) continue;                 // Start steckt im Collider
                if (target != null && hit.transform.IsChildOf(target)) continue;
                if (hit.distance < nearest) nearest = hit.distance;
            }

            // Im Anschlag darf sie naeher heran als im Gehen. Die
            // Mindestentfernung von 1,3 m waere hier genau das, was den
            // Ruck an die Schulter wieder aufheben wuerde.
            float mindest = Mathf.Min(minDistance, desired);
            return Mathf.Max(nearest - 0.15f, mindest);
        }

        static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
