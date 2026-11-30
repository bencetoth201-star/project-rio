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
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class BlockCharacterController : MonoBehaviour
    {
        [Header("Tempo")]
        // Diese Werte sind nicht frei gewaehlt, sondern aus den Animationen
        // gemessen: Schrittlaenge mal zwei, geteilt durch die Zykluszeit.
        // Vorher lief die Figur mit 4 bzw. 7,5 m/s, die Animationen aber mit
        // 1,5 bzw. 3,2 - die Fuesse rutschten mit dem 2,5-fachen Tempo ueber
        // den Boden. Wer sie aendert, muss die Zykluslaengen in
        // Tools/blender/figur_animationen.py mitaendern.
        // Gemessen, nicht gewaehlt: Tools/blender/figur_tempo.py rechnet
        // aus der Schrittweite je Zyklus aus, wie schnell die Animation
        // selbst reist. Weicht der Schub davon ab, rutschen die Fuesse.
        public float walkSpeed = 2.17f;     // Gehen,       0,62 s Zyklus
        public float sprintSpeed = 5.94f;   // Sprinten,    0,42 s Zyklus
        public float crouchSpeed = 0.81f;   // Hockengang,  0,58 s Zyklus
        [Tooltip("Sekunden, die das Drehen in die Laufrichtung braucht.")]
        public float turnSmoothing = 0.08f;

        [Tooltip("Sekunden fuer das Drehen in die Blickrichtung im Anschlag. "
               + "Kuerzer als beim Laufen: wer zielt, will sofort dorthin "
               + "schauen, wo er hinzielt.")]
        public float zielDrehen = 0.05f;

        [Header("Sprung und Schwerkraft")]
        public float jumpHeight = 1.25f;
        public float gravity = -22f;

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

        CharacterController _controller;
        BlockCharacterRig _rig;
        Rio.Figur.RioFigurWaffe _waffe;
        float _stehHoehe;
        Vector3 _stehMitte;
        Vector3 _spawnPoint;
        float _verticalSpeed;
        float _turnVelocity;

        void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _rig = GetComponentInChildren<BlockCharacterRig>();
            _waffe = GetComponentInChildren<Rio.Figur.RioFigurWaffe>();
            _spawnPoint = transform.position;

            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;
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

            // Drehen. Im Anschlag schaut die Figur dorthin, wo die
            // Kamera schaut, und laeuft seitwaerts und rueckwaerts dazu.
            // Anders geht es nicht: wer in die Laufrichtung schaut, dreht
            // beim Ausweichen das Fadenkreuz mit und verliert sein Ziel.
            // Ohne Waffe bleibt es beim Drehen in die Laufrichtung.
            bool zielt = _waffe != null && _waffe.Zielt;
            if (zielt && cameraTransform != null)
            {
                float blick = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, blick,
                                                    ref _turnVelocity, zielDrehen);
                transform.rotation = Quaternion.Euler(0f, angle, 0f);
            }
            else if (move.sqrMagnitude > 0.0001f)
            {
                float targetAngle = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
                float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle,
                                                    ref _turnVelocity, turnSmoothing);
                transform.rotation = Quaternion.Euler(0f, angle, 0f);
            }

            // Schwerkraft und Sprung
            if (_controller.isGrounded && _verticalSpeed < 0f)
                _verticalSpeed = -2f;

            if (JumpPressed() && _controller.isGrounded)
                _verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);

            _verticalSpeed += gravity * dt;

            if (CrouchPressed()) Ducken(!Geduckt);

            // Im Anschlag wird nicht gesprintet. Das ist keine Regel um
            // der Regel willen: die Beine kommen weiter aus der
            // Grundebene, und ein Sprintzyklus unter einer Zielhaltung
            // sieht aus wie zwei verschiedene Leute. Gehtempo passt zu
            // dem Gehzyklus, den die Beine dann spielen.
            float speed = Geduckt ? crouchSpeed
                        : (SprintHeld() && !zielt) ? sprintSpeed : walkSpeed;
            Vector3 velocity = move * speed;
            velocity.y = _verticalSpeed;
            _controller.Move(velocity * dt);

            if (_rig != null)
            {
                Vector3 planar = _controller.velocity;
                planar.y = 0f;
                _rig.Step(planar.magnitude, dt);
            }

            if (transform.position.y < killHeight)
                Respawn();
        }

        public void Respawn()
        {
            _controller.enabled = false;
            transform.position = _spawnPoint;
            _verticalSpeed = 0f;
            _controller.enabled = true;
        }

        // ---- Eingabe. Direkt ueber die Geraete, damit kein Asset verdrahtet sein muss. ----

        static Vector2 ReadMoveInput()
        {
            Vector2 result = Vector2.zero;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) result.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) result.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) result.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) result.x -= 1f;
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

        static bool CrouchPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.cKey.wasPressedThisFrame) return true;

            Gamepad pad = Gamepad.current;
            return pad != null && pad.buttonEast.wasPressedThisFrame;
        }

        static bool JumpPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) return true;

            Gamepad pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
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
