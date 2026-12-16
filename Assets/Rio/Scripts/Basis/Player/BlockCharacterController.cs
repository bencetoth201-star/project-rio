using UnityEngine;
using UnityEngine.InputSystem;

namespace Rio.Player
{
    /// <summary>
    /// Dritte-Person-Steuerung fuer die Block-Figur.
    /// Bewegung ist kamerarelativ: vorwaerts ist immer dorthin, wo die
    /// Kamera schaut. Laeuft ueber den CharacterController, also ohne
    /// Rigidbody-Physik - gut genug fuers Blockout und berechenbar.
    ///
    /// Tastatur: WASD laufen, Shift rennen, Leertaste springen.
    /// Gamepad: linker Stick laufen, Sued-Taste springen.
    /// Touch kommt spaeter ueber das Input-System-Asset dazu.
    ///
    /// Gangarten (Bence, Movement, Dezember): Der Stick-Ausschlag waehlt das
    /// Tempo - wenig ist Gehen, viel ist Rennen; Sprinten per Taste (Shift,
    /// Stick druecken), halten oder umschalten. WASD ist voller Ausschlag,
    /// also Rennen; mit gehaltener Alt-Taste wird gegangen. Ein Touch-Stick
    /// dockt in ReadMoveInput und SprintHeld an (oder als OnScreenStick auf
    /// &lt;Gamepad&gt;/leftStick, ganz ohne Code).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class BlockCharacterController : MonoBehaviour
    {
        /// <summary>
        /// Lauftempo im Anschlag als Anteil, gesetzt von der Waffe in der
        /// Hand. Unter 1 mischt der Laufbaum Schlendern und Gehen, die
        /// Fuesse bleiben also stehen.
        /// </summary>
        public static float ZielTempoFaktor = 1f;

        /// <summary>
        /// Lauftempo mit der Waffe in der Hand als Anteil, auch ohne
        /// Anschlag - ein Maschinengewehr traegt sich schwer. Gesetzt von
        /// der Waffenwahl (Bence, Haltungen und MG, Dezember).
        /// </summary>
        public static float WaffenTempoFaktor = 1f;

        /// <summary>
        /// Nur gehen: kein Sprint, kein Sprung, und die Pfeiltasten laufen
        /// nicht (sie gehoeren dann einem Menue). WASD und der linke Stick
        /// gehen weiter. Setzt das Ingame-Handy, solange es offen ist (Bence,
        /// Handy, Dezember). Wer es setzt, nimmt es auch zurueck.
        /// </summary>
        public static bool NurGehen;

        /// <summary>
        /// Gar keine Bewegung: WASD, Stick, Sprung und Ducken sind aus, die
        /// Figur bleibt stehen. Setzt eine Vollbild-App des Handys (Shops,
        /// Dezember), solange sie offen ist. Wer es setzt, nimmt es auch zurueck.
        /// </summary>
        public static bool AllesGesperrt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ZielTempoZuruecksetzen()
        {
            ZielTempoFaktor = 1f;
            WaffenTempoFaktor = 1f;
            NurGehen = false;
            AllesGesperrt = false;
        }

        [Header("Tempo")]
        // Abgestimmt, nicht gewaehlt. Weicht der Schub vom Tempo der
        // Animation ab, rutschen die Fuesse ueber den Boden - bei
        // doppeltem Tempo sieht die Figur aus, als liefe sie auf Eis.
        //
        // Die Animationen werden in Tools/blender/figur_bewegung.py fuer
        // genau diese drei Werte gerechnet: dort zieht der Boden unter dem
        // Standfuss mit diesem Tempo nach hinten. Dieselben Zahlen stehen
        // als Schwellen in RioFigurController. Wer eine aendert, aendert
        // alle drei Stellen und baut Figur und Controller neu.
        public float walkSpeed = 1.70f;     // Gehen,       0,84 s Zyklus
        public float runSpeed = 3.00f;      // Rennen,      0,72 s Zyklus (Bence, Dezember)
        public float sprintSpeed = 4.40f;   // Sprinten,    0,66 s Zyklus
        public float crouchSpeed = 1.43f;   // Hockengang,  0,80 s Zyklus
        [Tooltip("Sekunden, die das Drehen in die Laufrichtung braucht.")]
        public float turnSmoothing = 0.08f;

        [Tooltip("Dasselbe beim Sprinten. Laenger: wer rennt, kann nicht auf "
               + "der Stelle umdrehen, und die Figur legt sich in die Kurve.")]
        public float sprintDrehen = 0.15f;

        [Header("Gangarten (Stick-Ausschlag)")]
        [Tooltip("Bis zu diesem Ausschlag (0-1) wird gegangen, darueber gerannt. "
               + "WASD ist voller Ausschlag; die Gehen-Taste haelt ihn hier.")]
        [Range(0.2f, 0.9f)] public float gehAusschlag = 0.55f;
        [Tooltip("Tempo beim kleinsten Ausschlag, m/s. Darunter haelt die Figur "
               + "an. Gehoert zum Clip Schlendern (0,85 m/s): langsamer liefe "
               + "der Laufbaum halb im Stand.")]
        public float langsamTempo = 0.85f;
        [Tooltip("Sprint-Taste umschalten statt halten. Der Sprint endet, wenn "
               + "der Stick losgelassen wird.")]
        public bool sprintUmschalten = false;
        [Tooltip("Gehalten: Tastatur und Stick gehen nur (Ausschlag hoechstens "
               + "gehAusschlag). Zum Testen am PC.")]
        public Key gehenTaste = Key.LeftAlt;

        [Header("Anfahren und Anhalten")]
        // Frueher sprang die Geschwindigkeit in einem Bild von null auf
        // volles Tempo und wieder zurueck. Die Animation braucht aber
        // Zeit, bis sie nachzieht, und in dieser Zeit rutschten die Fuesse
        // ueber die Strasse.
        //
        // beschleunigung ist abgestimmt, nicht gewaehlt: der Clip Anlaufen
        // (figur_bewegung.py, ANLAUF_BESCHLEUNIGUNG) ist fuer genau diesen
        // Wert gerechnet. Bei 6 m/s2 ist Gehtempo nach 0,28 s erreicht,
        // Sprinttempo nach 0,73 s.
        [Tooltip("m/s2 beim Losgehen und Schnellerwerden. Gehoert zum Clip Anlaufen.")]
        public float beschleunigung = 6f;
        [Tooltip("m/s2 beim Langsamerwerden, wenn kein Abbremsen-Clip spielt "
               + "(im Anschlag, geduckt, aus dem Sprint aufs Gehtempo).")]
        public float abbremsen = 8f;
        [Tooltip("m/s2 ueber Gehtempo, ins Rennen und in den Sprint. Sanfter als "
               + "beschleunigung: der Laufbaum mischt dann vom Geh- in den "
               + "Rennschritt, und zu schnell gemischt rutschen die Fuesse.")]
        public float laufBeschleunigung = 3.5f;
        [Tooltip("m/s2 ueber Gehtempo beim Langsamerwerden, aus Rennen und Sprint.")]
        public float laufAbbremsen = 5f;
        [Tooltip("Sekunden, in denen das Tempo seinem Ziel nachzieht (SmoothDamp): "
               + "weich anfahren und auslaufen, ohne Ruck. Beschleunigung und "
               + "Abbremsen oben bleiben die Obergrenze. 0: gleichmaessig wie vorher.")]
        public float tempoGlaettung = 0.10f;
        [Tooltip("So lange darf die Figur nach dem Loslassen hoechstens "
               + "weitergehen, bis ihr Fuss zum Anhalten aufsetzt.")]
        public float nachlauf = 0.45f;

        [Tooltip("Sekunden fuer das Drehen in die Blickrichtung im Anschlag. "
               + "Kuerzer als beim Laufen: wer zielt, will sofort dorthin "
               + "schauen, wo er hinzielt.")]
        public float zielDrehen = 0.05f;

        [Header("Sprung und Schwerkraft")]
        public float jumpHeight = 1.25f;
        public float gravity = -22f;

        [Header("Boden (Treppen und Haenge)")]
        // Stufenhoehe und steilster Hang stehen am CharacterController
        // (Step Offset, Slope Limit). Hier nur, was er nicht selbst kann.
        [Tooltip("Treppab und ueber Kuppen wird die Figur bis zu so viele Meter an "
               + "den Boden gezogen, statt bei jeder Stufe kurz zu fallen. "
               + "Hoeher: echte Kante, sie faellt. 0: aus.")]
        public float bodenFangen = 0.40f;
        [Tooltip("Auf Haengen steiler als das Slope Limit rutscht die Figur mit "
               + "diesem Tempo hinab, m/s. 0: aus.")]
        public float rutschTempo = 4f;

        [Header("Bezug")]
        public Transform cameraTransform;
        [Tooltip("Faellt die Figur tiefer als das, wird sie zum Startpunkt zurueckgesetzt.")]
        public float killHeight = -30f;

        /// <summary>
        /// Geduckt oder nicht. Der Zustand gehoert hierher und nicht in die
        /// Anzeige: wer sich duckt, bewegt sich langsamer, und das ist
        /// Bewegung, keine Grafik. Die Figur liest ihn nur ab.
        /// </summary>
        public bool Geduckt { get; private set; }

        /// <summary>
        /// Wie schnell die Figur nach der Eingabe laufen will, in m/s.
        /// Null, sobald nichts gedrueckt ist. Die Animation braucht das,
        /// um Anlaufen und Abbremsen zu erkennen, bevor sich die
        /// Geschwindigkeit selbst geaendert hat.
        /// </summary>
        public float ZielTempo { get; private set; }

        /// <summary>
        /// Gesetzt von der Animation, solange sie zum Anhalten einen
        /// Schritt braucht. Laesst der Spieler dann los, geht die Figur
        /// mit Gehtempo weiter, bis die Animation <see cref="Anhalten"/>
        /// ruft - hoechstens <see cref="nachlauf"/> Sekunden lang.
        /// </summary>
        public bool SchrittAbwarten { get; set; }

        /// <summary>
        /// Hoechstes Tempo, solange die Animation es verlangt: der Clip
        /// Anlaufen ist fuer das Anfahren bis Gehtempo gerechnet, schneller
        /// rutschten die Fuesse. Gesetzt von RioFigurAnimator, sonst
        /// unbegrenzt (Bence, Movement, Dezember).
        /// </summary>
        public float TempoDeckel { get; set; } = float.PositiveInfinity;

        // ---- Haltungen (Bence, Dezember). Nur dazugekommen, nichts von
        // oben geaendert: ohne RioFigurHaltung laeuft alles wie vorher.

        /// <summary>
        /// Die Haltung fuehrt jemand anderes (RioFigurHaltung): C und die
        /// B-Taste ducken dann nicht mehr hier, sondern dort - mit Hinlegen
        /// und der Pruefung, ob ueber dem Kopf Platz ist.
        /// </summary>
        public bool HaltungExtern { get; set; }

        /// <summary>Bauchlage: robben statt gehen, kein Sprint, kein Sprung.</summary>
        public bool Liegt { get; private set; }

        /// <summary>Solange gesetzt, steht die Figur still (Hinlegen, Aufstehen).</summary>
        public bool BewegungGesperrt { get; set; }

        [Header("Liegen (gesetzt von RioFigurHaltung)")]
        [Tooltip("Robben, m/s. Gehoert zum Clip Robben.")]
        public float proneSpeed = 0.55f;
        [Tooltip("So viele Grad je Sekunde dreht sich die Figur im Liegen hoechstens.")]
        public float proneDrehen = 55f;

        // ---- Sprint mit Waffe (Bence, 12.12.). Nur dazugekommen: ohne
        // Leser und ohne Sperre laeuft alles wie vorher.

        /// <summary>
        /// Ob gerade gesprintet wird: Sprint gehalten bzw. umgeschaltet,
        /// erlaubt (nicht im Anschlag, geduckt, liegend, nur Gehen, nicht
        /// gesperrt) und mit Eingabe. RioFigurSprint stellt danach den
        /// Oberkoerper um.
        /// </summary>
        public bool Sprintet { get; private set; }

        /// <summary>
        /// Bis zu dieser Zeit (Time.time) kein Sprint, wie im Anschlag.
        /// RioFigurSprint setzt es, solange der Abzug gedrueckt wird:
        /// geschossen wird nicht aus dem Sprint, der Abzug beendet ihn.
        /// </summary>
        public float SprintSperreBis { get; set; } = -1f;

        CharacterController _controller;
        BlockCharacterRig _rig;
        Rio.Figur.RioFigurWaffe _waffe;
        float _stehHoehe;
        Vector3 _stehMitte;
        Vector3 _spawnPoint;
        float _verticalSpeed;
        float _turnVelocity;
        float _tempo;              // waagerecht, m/s
        Vector3 _richtung = Vector3.forward;
        float _nachgelaufen;       // s seit dem Loslassen, solange die Animation wartet
        float _anhalteBremsung;    // m/s2, solange der Abbremsen-Clip laeuft
        float _tempoAenderung;     // SmoothDamp, m/s2
        bool _sprintAn;            // umgeschalteter Sprint
        bool _amHang;              // steht auf einem Hang steiler als slopeLimit
        Vector3 _hangNormale = Vector3.up;
        static readonly RaycastHit[] _treffer = new RaycastHit[8];

        void Awake()
        {
            _controller = GetComponent<CharacterController>();
            // Kleinere Schritte als Min Move Distance verschluckt der
            // CharacterController ganz. Bei hoher Bildrate blieb die Figur
            // beim Anfahren so erst stehen und sprang dann auf 0,2 m/s, beim
            // Ausrollen umgekehrt (Bence, Movement, Dezember).
            _controller.minMoveDistance = 0f;
            _rig = GetComponentInChildren<BlockCharacterRig>();
            _waffe = GetComponentInChildren<Rio.Figur.RioFigurWaffe>();
            _spawnPoint = transform.position;

            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Flugmodus zum Testen (Taste F). Er wird hier angehaengt statt
            // in der Szene, damit niemand die Szene dafuer anfassen muss;
            // in einem Release-Build gibt es ihn nicht.
            if (GetComponent<RioFlugmodus>() == null)
                gameObject.AddComponent<RioFlugmodus>();
#endif
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 input = ReadMoveInput();

            // Laufrichtung relativ zur Kamera
            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;
            if (cameraTransform != null)
            {
                forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
            }

            Vector3 move = forward * input.y + right * input.x;
            if (move.sqrMagnitude > 1f) move.Normalize();
            if (gehenTaste != Key.None && Keyboard.current != null
                && Keyboard.current[gehenTaste].isPressed)
                move = Vector3.ClampMagnitude(move, gehAusschlag);

            // Drehen. Im Anschlag schaut die Figur dorthin, wo die
            // Kamera schaut, und laeuft seitwaerts und rueckwaerts dazu.
            // Anders geht es nicht: wer in die Laufrichtung schaut, dreht
            // beim Ausweichen das Fadenkreuz mit und verliert sein Ziel.
            // Ohne Waffe bleibt es beim Drehen in die Laufrichtung.
            bool zielt = _waffe != null && _waffe.Zielt;
            if (Liegt || BewegungGesperrt)
            {
                // Im Liegen dreht der Koerper langsam: im Anschlag zur
                // Kamera, sonst in die Kriechrichtung. Beim Hinlegen und
                // Aufstehen gar nicht.
                float soll = transform.eulerAngles.y;
                if (!BewegungGesperrt)
                {
                    if (zielt && cameraTransform != null)
                        soll = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                    else if (move.sqrMagnitude > 0.0001f)
                        soll = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
                }
                float angle = Mathf.MoveTowardsAngle(transform.eulerAngles.y, soll, proneDrehen * dt);
                transform.rotation = Quaternion.Euler(0f, angle, 0f);
                _turnVelocity = 0f;
            }
            else if (zielt && cameraTransform != null)
            {
                float blick = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, blick,
                                                    ref _turnVelocity, zielDrehen);
                transform.rotation = Quaternion.Euler(0f, angle, 0f);
            }
            else if (move.sqrMagnitude > 0.0001f)
            {
                // Je schneller, desto traeger: im Sprint zieht die Figur
                // einen Bogen, statt auf der Stelle herumzuwirbeln.
                float sprintAnteil = Mathf.InverseLerp(walkSpeed, sprintSpeed, _tempo);
                float drehen = Mathf.Lerp(turnSmoothing, sprintDrehen, sprintAnteil);
                float targetAngle = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
                float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle,
                                                    ref _turnVelocity, drehen);
                transform.rotation = Quaternion.Euler(0f, angle, 0f);
            }

            // Schwerkraft und Sprung
            if (_controller.isGrounded && _verticalSpeed < 0f)
                _verticalSpeed = -2f;

            if (JumpPressed() && _controller.isGrounded && !Liegt && !BewegungGesperrt && !NurGehen)
                _verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);

            _verticalSpeed += gravity * dt;

            if (!HaltungExtern && CrouchPressed()) Ducken(!Geduckt);

            // Im Anschlag wird nicht gesprintet. Das ist keine Regel um
            // der Regel willen: die Beine kommen weiter aus der
            // Grundebene, und ein Sprintzyklus unter einer Zielhaltung
            // sieht aus wie zwei verschiedene Leute. Gehtempo passt zu
            // dem Gehzyklus, den die Beine dann spielen.
            bool sprint = SprintAktiv(move.sqrMagnitude > 0.0001f, zielt);
            Sprintet = sprint && move.sqrMagnitude > 0.0001f && !BewegungGesperrt;
            float speed = Geduckt ? crouchSpeed
                        : sprint ? sprintSpeed : walkSpeed;
            // Im Anschlag langsamer, je nach Waffe (Scharfschuetze am meisten)
            if (zielt) speed *= ZielTempoFaktor;
            // Haltungen: robben nur vorwaerts, im Anschlag liegend gar
            // nicht; schwere Waffen bremsen im Stehen und Hocken.
            if (Liegt) speed = zielt ? 0f : proneSpeed;
            else speed *= WaffenTempoFaktor;
            if (BewegungGesperrt) speed = 0f;
            if (Liegt && move.sqrMagnitude > 0.0001f)
            {
                // Vorwaerts, wohin der Koerper zeigt; erst drehen, dann kriechen
                move = transform.forward * Mathf.Clamp01(Vector3.Dot(transform.forward, move.normalized))
                     * move.magnitude;
            }

            // Die Richtung folgt der Eingabe sofort, das Tempo nicht.
            // Mit einem halb gedrueckten Stick ist das Ziel entsprechend
            // langsamer.
            float ziel = move.magnitude * speed;
            // Aufrecht und ohne Anschlag waehlt der Ausschlag die Gangart:
            // wenig Gehen, viel Rennen (Bence, Movement, Dezember). Geduckt,
            // liegend und im Anschlag bleibt es beim Anteil von oben.
            if (!Geduckt && !Liegt && !zielt && !BewegungGesperrt)
                ziel = Gangtempo(move.magnitude, sprint) * WaffenTempoFaktor;
            ZielTempo = ziel;
            if (move.sqrMagnitude > 0.0001f)
            {
                _richtung = move.normalized;
                _nachgelaufen = 0f;
                _anhalteBremsung = 0f;
            }
            float gedeckelt = Mathf.Min(ziel, TempoDeckel);
            float tempoZiel = TempoZiel(gedeckelt, dt);
            if (_anhalteBremsung > 0f || tempoGlaettung <= 0f)
            {
                // Der Abbremsen-Clip braucht die gleichmaessige Bremsung
                // auf genau seinen Weg; geglaettet stuende der Fuss nicht.
                float vorher = _tempo;
                _tempo = Mathf.MoveTowards(_tempo, tempoZiel, TempoRate(gedeckelt) * dt);
                _tempoAenderung = (_tempo - vorher) / dt;
            }
            else
            {
                _tempo = Mathf.SmoothDamp(_tempo, tempoZiel, ref _tempoAenderung,
                                          tempoGlaettung, TempoRate(gedeckelt), dt);
            }

            bool warAmBoden = _controller.isGrounded;
            Vector3 velocity = _richtung * _tempo;
            if (_amHang && warAmBoden && rutschTempo > 0f && !Liegt)
                velocity += Vector3.ProjectOnPlane(Vector3.down, _hangNormale).normalized * rutschTempo;
            velocity.y += _verticalSpeed;
            Vector3 weg = velocity * dt;
            if (warAmBoden && _verticalSpeed <= 0f)
            {
                // Am Boden bleiben: liegt der Boden nach diesem Schritt
                // etwas tiefer (Stufe, Kuppe, Hang abwaerts), gleich mit
                // hinunter. Ein einziger Move, damit velocity des
                // CharacterControllers das ganze Bild zeigt.
                float spalt = BodenSpalt(transform.position + new Vector3(weg.x, 0f, weg.z));
                if (spalt > -weg.y && spalt <= bodenFangen + _controller.skinWidth)
                    weg.y = -spalt;
            }
            else
            {
                _amHang = false;
            }
            _controller.Move(weg);

            if (_rig != null)
            {
                Vector3 planar = _controller.velocity;
                planar.y = 0f;
                _rig.Step(planar.magnitude, dt);
            }

            if (transform.position.y < killHeight)
                Respawn();
        }

        /// <summary>
        /// Tempo zum Stick-Ausschlag (0-1): bis gehAusschlag von langsamTempo
        /// bis Gehen, darueber bis Rennen; mit Sprint ab gehAusschlag voller
        /// Sprint. Mit offenem Handy (NurGehen) hoechstens Gehen.
        /// </summary>
        public float Gangtempo(float ausschlag, bool sprint)
        {
            if (ausschlag < 0.05f) return 0f;
            float langsam = Mathf.Min(langsamTempo, walkSpeed);
            if (sprint)
                return Mathf.Lerp(langsam, sprintSpeed, Mathf.InverseLerp(0.05f, gehAusschlag, ausschlag));
            if (ausschlag <= gehAusschlag || NurGehen)
                return Mathf.Lerp(langsam, walkSpeed, Mathf.InverseLerp(0.05f, gehAusschlag, ausschlag));
            return Mathf.Lerp(walkSpeed, runSpeed, Mathf.InverseLerp(gehAusschlag, 1f, ausschlag));
        }

        /// <summary>Sprint gehalten oder umgeschaltet; nie im Anschlag, geduckt, liegend.</summary>
        bool SprintAktiv(bool bewegt, bool zielt)
        {
            if (zielt || NurGehen || Geduckt || Liegt || Time.time < SprintSperreBis)
            {
                _sprintAn = false;
                return false;
            }
            if (!sprintUmschalten) return SprintHeld();
            if (SprintPressed()) _sprintAn = !_sprintAn;
            if (!bewegt) _sprintAn = false;
            return _sprintAn;
        }

        /// <summary>
        /// Abstand vom Fusspunkt bei <paramref name="ort"/> zum Boden darunter,
        /// in m; sehr gross, wenn binnen bodenFangen nichts kommt. Merkt sich
        /// nebenbei, ob der Boden steiler ist als das Slope Limit. Ohne
        /// Speicherabfall (NonAlloc).
        /// </summary>
        float BodenSpalt(Vector3 ort)
        {
            float r = _controller.radius * 0.9f;
            Vector3 mitte = ort + _controller.center;
            float bisUnten = _controller.height * 0.5f - r;
            float laenge = bisUnten + bodenFangen + _controller.skinWidth + 0.05f;
            int n = Physics.SphereCastNonAlloc(mitte, r, Vector3.down, _treffer, laenge,
                                               Physics.DefaultRaycastLayers,
                                               QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            RaycastHit treffer = default;
            for (int i = 0; i < n; i++)
            {
                var h = _treffer[i];
                if (h.distance <= 0f || h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance < best) { best = h.distance; treffer = h; }
            }
            _amHang = false;
            if (best == float.MaxValue) return float.MaxValue;

            // Steil? Die Kugel meldet an Stufenkanten schraege Normalen;
            // erst wenn ein Strahl auf die Flaeche dasselbe sagt, ist es ein
            // Hang und keine Kante.
            if (Vector3.Angle(treffer.normal, Vector3.up) > _controller.slopeLimit + 1f
                && Physics.Raycast(treffer.point + Vector3.up * 0.1f, Vector3.down, out var flaeche,
                                   0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && Vector3.Angle(flaeche.normal, Vector3.up) > _controller.slopeLimit + 1f)
            {
                _amHang = true;
                _hangNormale = flaeche.normal;
            }
            return Mathf.Max(0f, best - bisUnten);
        }

        /// <summary>Wohin das Tempo in diesem Bild will.</summary>
        float TempoZiel(float ziel, float dt)
        {
            if (ziel > 0.01f || _anhalteBremsung > 0f) return ziel;

            // Losgelassen. Braucht die Animation zum Anhalten noch einen
            // Schritt, geht die Figur so lange mit Gehtempo weiter: aus
            // dem Sprint bremst sie erst aufs Gehen herunter, dann wartet
            // sie auf den Fuss. Ohne das bliebe sie mitten im Schritt
            // stehen, ein Fuss in der Luft, und der andere rutschte beim
            // Ueberblenden in den Stand.
            if (SchrittAbwarten && _nachgelaufen < nachlauf && _controller.isGrounded)
            {
                if (_tempo <= walkSpeed + 0.05f) _nachgelaufen += dt;
                return Mathf.Min(_tempo, walkSpeed);
            }
            return 0f;
        }

        float TempoRate(float ziel)
        {
            // Ueber Gehtempo sanfter (Bence, Movement, Dezember)
            bool schnell = _tempo > walkSpeed + 0.02f;
            if (ziel > _tempo) return schnell || _tempo > walkSpeed - 0.02f
                                      ? laufBeschleunigung : beschleunigung;
            if (_anhalteBremsung > 0f) return _anhalteBremsung;
            return schnell ? laufAbbremsen : abbremsen;
        }

        /// <summary>
        /// Von der Animation gerufen, wenn der Fuss zum Anhalten aufsetzt:
        /// ab jetzt gleichmaessig bremsen und nach genau <paramref name="weg"/>
        /// Metern stehen. Der Abbremsen-Clip ist fuer genau diese Bremsung
        /// gerechnet; so bleibt der vordere Fuss am Boden stehen.
        /// </summary>
        public void Anhalten(float weg)
        {
            if (weg <= 0.01f || _tempo <= 0.01f) return;
            _anhalteBremsung = _tempo * _tempo / (2f * weg);
            _nachgelaufen = nachlauf;
        }

        public void Respawn()
        {
            _controller.enabled = false;
            transform.position = _spawnPoint;
            _verticalSpeed = 0f;
            _tempo = 0f;
            _tempoAenderung = 0f;
            _sprintAn = false;
            _controller.enabled = true;
        }

        // ---- Eingabe. Direkt ueber die Geraete, damit kein Asset verdrahtet sein muss. ----

        static Vector2 ReadMoveInput()
        {
            Vector2 result = Vector2.zero;
            if (AllesGesperrt) return result;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                bool pfeile = !NurGehen;
                if (kb.wKey.isPressed || (pfeile && kb.upArrowKey.isPressed)) result.y += 1f;
                if (kb.sKey.isPressed || (pfeile && kb.downArrowKey.isPressed)) result.y -= 1f;
                if (kb.dKey.isPressed || (pfeile && kb.rightArrowKey.isPressed)) result.x += 1f;
                if (kb.aKey.isPressed || (pfeile && kb.leftArrowKey.isPressed)) result.x -= 1f;
            }

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue();
                if (stick.sqrMagnitude > result.sqrMagnitude) result = stick;
            }

            return Vector2.ClampMagnitude(result, 1f);
        }

        /// <summary>
        /// Duckt die Figur und passt den Kollider an.
        ///
        /// Ohne die Anpassung bleibt die Figur beim Ducken so hoch wie im
        /// Stand: sie passt unter nichts durch, und weil die Animation die
        /// Hueften senkt, der Kollider aber nicht, sieht es aus, als schwebe
        /// sie ueber dem Boden.
        /// </summary>
        public void Ducken(bool an)
        {
            if (Geduckt == an) return;

            if (_stehHoehe <= 0f)
            {
                _stehHoehe = _controller.height;
                _stehMitte = _controller.center;
            }

            Geduckt = an;
            float h = an ? _stehHoehe * 0.58f : _stehHoehe;
            _controller.height = h;
            // Die Fuesse bleiben auf dem Boden: die Mitte sitzt immer auf
            // halber Hoehe ueber dem Fusspunkt.
            _controller.center = new Vector3(_stehMitte.x, h * 0.5f, _stehMitte.z);
        }

        /// <summary>
        /// Haltung von aussen setzen (RioFigurHaltung): Kollider auf
        /// <paramref name="hoehe"/> Meter, Fuesse bleiben am Boden. Liegend
        /// heisst robben und nicht springen. Prueft keinen Platz - das
        /// macht, wer ruft.
        /// </summary>
        public void HaltungSetzen(bool geduckt, bool liegt, float hoehe)
        {
            if (_stehHoehe <= 0f)
            {
                _stehHoehe = _controller.height;
                _stehMitte = _controller.center;
            }
            Geduckt = geduckt;
            Liegt = liegt;
            // Nie flacher als eine Kugel: sonst ragt die Kapsel unter die
            // Fuesse, und die Figur schwebt.
            float h = Mathf.Max(hoehe, _controller.radius * 2f + 0.02f);
            _controller.height = h;
            _controller.center = new Vector3(_stehMitte.x, h * 0.5f, _stehMitte.z);
        }

        /// <summary>Hoehe des Kolliders im Stand, in Metern.</summary>
        public float StehHoehe => _stehHoehe > 0f ? _stehHoehe : _controller.height;

        static bool CrouchPressed()
        {
            if (AllesGesperrt) return false;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.cKey.wasPressedThisFrame) return true;

            Gamepad pad = Gamepad.current;
            return pad != null && pad.buttonEast.wasPressedThisFrame;
        }

        static bool JumpPressed()
        {
            if (AllesGesperrt) return false;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) return true;

            Gamepad pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        static bool SprintPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.leftShiftKey.wasPressedThisFrame) return true;

            Gamepad pad = Gamepad.current;
            return pad != null && pad.leftStickButton.wasPressedThisFrame;
        }

        static bool SprintHeld()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.leftShiftKey.isPressed) return true;

            Gamepad pad = Gamepad.current;
            return pad != null && pad.leftStickButton.isPressed;
        }
    }
}
