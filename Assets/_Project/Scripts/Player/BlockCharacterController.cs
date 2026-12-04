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
        // Gemessen, nicht gewaehlt. Weicht der Schub vom Tempo der
        // Animation ab, rutschen die Fuesse ueber den Boden - bei
        // doppeltem Tempo sieht die Figur aus, als liefe sie auf Eis.
        //
        // Die Zahlen stammen aus den Mixamo-Clips und loesen die alten
        // 2,17 / 5,94 / 0,81 ab, die noch aus den Blender-Animationen
        // kamen. Beim Ducken war der Unterschied am groessten: wir
        // schoben mit 0,81, der Clip reist mit 1,56, die Figur schlurfte
        // also mit halbem Tempo durch ihre eigene Animation.
        //
        // Neu messen: Tools / Rio / Mixamo-Tempo messen. Der Punkt
        // spielt jeden Clip der Figur einmal vor und sieht nach, wie
        // weit sie dabei kommt; er traegt die Werte in die Szene ein,
        // nicht hierher. Wer eine Animation austauscht, laesst ihn
        // laufen und schreibt die Zahlen hier nach.
        // Gemessen am 01.12.2026, nachdem Gehen.fbx ausgetauscht wurde:
        // drin lag nicht der Gehzyklus, sondern "Walking While Texting".
        //
        // Der neue Clip ("Unarmed Walk Forward") reist mit 1,06 m/s und
        // ist damit ein Schlendern. Deshalb laeuft er im Controller mit
        // RateGehen = 1,60 schneller ab, und das Gehtempo ist genau sein
        // Reisetempo mal dieser Rate. Die beiden Zahlen gehoeren
        // zusammen: wer eine aendert, ohne die andere nachzuziehen,
        // laesst die Fuesse ueber den Boden rutschen.
        public float walkSpeed = 1.70f;     // Gehen,       1,06 m/s x 1,60
        public float sprintSpeed = 4.40f;   // Sprinten,    0,70 s Zyklus
        public float crouchSpeed = 1.43f;   // Hockengang,  1,03 s Zyklus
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
