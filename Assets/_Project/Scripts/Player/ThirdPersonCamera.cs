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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            BlickGesperrt = false;
            ZielFovFaktor = 1f;
            Verlangsamung = 1f;
            Zug = Vector2.zero;
            Bereit = false;
            _stossZiel = _stoss = Vector2.zero;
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

        [Header("Hindernisse")]
        public float collisionRadius = 0.3f;
        public float minDistance = 1.3f;

        [Header("Mauszeiger")]
        public bool lockCursor = true;

        float _yaw;
        float _pitch = 14f;
        float _zielBlend;
        float _bereit;
        Rio.Figur.RioFigurWaffe _waffe;
        readonly RaycastHit[] _hits = new RaycastHit[12];

        /// <summary>Wie weit die Kamera im Anschlag ist, 0 bis 1.</summary>
        public float ZielBlend { get { return _zielBlend; } }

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
            if (target == null) return;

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
            Vector3 versatz = Vector3.Lerp(targetOffset, zielVersatz, lage);
            float abstand = Mathf.Lerp(distance, zielAbstand, lage);
            float unten = Mathf.Lerp(minPitch, zielMinPitch, t);
            float oben = Mathf.Lerp(maxPitch, zielMaxPitch, t);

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

            if (!BlickGesperrt)
            {
                _yaw += Zug.x * Time.deltaTime;
                _pitch -= Zug.y * Time.deltaTime;
            }

            _pitch = Mathf.Clamp(_pitch, unten, oben);

            // Rueckstoss: der Ruck folgt seinem Ziel schnell, das Ziel
            // laeuft langsam auf null zurueck. So kommt der Ruck hart und
            // geht weich.
            float dt = Time.deltaTime;
            _stossZiel = Vector2.Lerp(_stossZiel, Vector2.zero, 1f - Mathf.Exp(-stossErholung * dt));
            _stoss = Vector2.Lerp(_stoss, _stossZiel, 1f - Mathf.Exp(-stossTempo * dt));

            // Zoom im Anschlag
            if (_kamera != null && _fovNormal > 0f)
                _kamera.fieldOfView = _fovNormal * Mathf.Lerp(1f, ZielFovFaktor, t);

            Quaternion rotation = Quaternion.Euler(Mathf.Clamp(_pitch - _stoss.y, -80f, 80f),
                                                   _yaw + _stoss.x, 0f);
            // Der Versatz dreht nur um die Hochachse mit. Nimmt man die
            // volle Drehung, wandert die Schulter beim Blick nach oben
            // nach unten aus dem Bild.
            Vector3 focus = target.position + Quaternion.Euler(0f, _yaw, 0f) * versatz;
            Vector3 back = rotation * Vector3.back;

            float allowed = ClampAgainstGeometry(focus, back, abstand);
            transform.SetPositionAndRotation(focus + back * allowed, rotation);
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
