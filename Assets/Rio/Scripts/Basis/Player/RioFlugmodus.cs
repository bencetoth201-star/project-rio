using UnityEngine;
using UnityEngine.InputSystem;

namespace Rio.Player
{
    /// <summary>
    /// Flugmodus zum Testen: frei durch die Stadt fliegen, durch Waende
    /// hindurch, ohne Schwerkraft.
    ///
    /// F schaltet ihn an und aus. Im Flug: W/S fliegen dorthin, wohin die
    /// Kamera schaut, auch nach oben und unten; A/D seitwaerts; Leertaste
    /// steigt, Strg sinkt; Shift ist schnell. Beim Ausschalten faellt die
    /// Figur von dort, wo sie ist, und landet normal.
    ///
    /// Er haengt sich selbst an die Figur (siehe BlockCharacterController),
    /// und zwar nur im Editor und in Entwicklungs-Builds. In einem
    /// Release-Build gibt es ihn nicht. Die Szene muss dafuer nicht
    /// angefasst werden - sie gehoert Felix und liegt nicht im Git.
    ///
    /// Waehrend des Flugs ist die Laufsteuerung aus und der
    /// CharacterController ebenfalls. Der Kollider ist der Grund, warum
    /// das ein eigenes Bauteil ist und kein Schalter in der Laufsteuerung:
    /// fliegen soll man auch durch Gebaeude, um nachzusehen, was dahinter
    /// liegt, und ein CharacterController laesst sich nur bewegen, wenn er
    /// an ist.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioFlugmodus : MonoBehaviour
    {
        [Tooltip("Taste zum An- und Ausschalten.")]
        public Key taste = Key.F;

        [Tooltip("Meter pro Sekunde.")]
        public float tempo = 12f;

        [Tooltip("Meter pro Sekunde mit gedrueckter Shift-Taste.")]
        public float tempoSchnell = 45f;

        [Tooltip("Wie schnell das Tempo nachzieht. Ohne das ruckt die Kamera "
               + "beim Anfahren und Anhalten.")]
        public float glaettung = 0.15f;

        /// <summary>Ob gerade geflogen wird. Die Figur liest das ab.</summary>
        public bool Aktiv { get; private set; }

        CharacterController _cc;
        BlockCharacterController _steuerung;
        Vector3 _tempo;
        Vector3 _tempoAenderung;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _steuerung = GetComponent<BlockCharacterController>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb[taste].wasPressedThisFrame)
                Umschalten(!Aktiv);
            if (!Aktiv) return;

            Transform kamera = _steuerung != null && _steuerung.cameraTransform != null
                ? _steuerung.cameraTransform
                : (Camera.main != null ? Camera.main.transform : null);

            Vector3 vor = kamera != null ? kamera.forward : transform.forward;
            Vector3 rechts = kamera != null ? kamera.right : transform.right;
            rechts.y = 0f;
            rechts.Normalize();

            Vector3 ziel = Vector3.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) ziel += vor;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) ziel -= vor;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) ziel += rechts;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) ziel -= rechts;
                if (kb.spaceKey.isPressed) ziel += Vector3.up;
                if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) ziel -= Vector3.up;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue();
                ziel += vor * stick.y + rechts * stick.x;
                ziel += Vector3.up * (pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue());
            }
            if (ziel.sqrMagnitude > 1f) ziel.Normalize();

            bool schnell = (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))
                        || (pad != null && pad.leftStickButton.isPressed);
            ziel *= schnell ? tempoSchnell : tempo;

            // unscaledDeltaTime: der Flug soll auch gehen, wenn jemand zum
            // Nachsehen die Zeit angehalten hat.
            float dt = Time.unscaledDeltaTime;
            _tempo = Vector3.SmoothDamp(_tempo, ziel, ref _tempoAenderung,
                                        glaettung, Mathf.Infinity, dt);
            transform.position += _tempo * dt;

            // Die Figur schaut in die Flugrichtung der Kamera, waagerecht
            Vector3 blick = vor;
            blick.y = 0f;
            if (blick.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(blick.normalized, Vector3.up);
        }

        public void Umschalten(bool an)
        {
            if (Aktiv == an) return;
            Aktiv = an;
            _tempo = Vector3.zero;
            _tempoAenderung = Vector3.zero;

            if (_steuerung != null)
            {
                if (an) _steuerung.Ducken(false);
                _steuerung.enabled = !an;
            }
            if (_cc != null) _cc.enabled = !an;
            Debug.Log(an ? "[Rio] Flugmodus an (F: aus, Leertaste/Strg: hoch/runter, Shift: schnell)"
                         : "[Rio] Flugmodus aus");
        }

        void OnGUI()
        {
            if (!Aktiv) return;
            const string text = "FLUGMODUS  -  F aus  |  WASD  |  Leertaste hoch  |  Strg runter  |  Shift schnell";
            var stil = new GUIStyle(GUI.skin.box) { fontSize = 14 };
            var groesse = stil.CalcSize(new GUIContent(text));
            GUI.Box(new Rect((Screen.width - groesse.x) * 0.5f, 10f, groesse.x, groesse.y), text, stil);
        }
    }
}
