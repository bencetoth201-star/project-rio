using UnityEngine;
using UnityEngine.InputSystem;

namespace Rio.Kampf
{
    /// <summary>
    /// Feuern, Zielen, Nachladen - von Maus und Tastatur, Gamepad und den
    /// Touch-Knoepfen des HUD, an einer Stelle zusammengefasst. Wer
    /// schiesst oder schlaegt, fragt nur hier und weiss nicht, woher die
    /// Eingabe kam.
    ///
    /// | | Feuern / Schlag | Zielen | Nachladen |
    /// |---|---|---|---|
    /// | Maus/Tastatur | linke Maustaste | rechte Maustaste oder Q | R |
    /// | Gamepad | RT | LT | X (West) |
    /// | Touch | Feuer-Knopf | Zielen-Knopf (umschalten) | Nachladen-Knopf |
    ///
    /// Wird je Bild einmal gelesen, beim ersten Zugriff. Keine Speicher-
    /// anforderung.
    /// </summary>
    public static class RioKampfEingabe
    {
        /// <summary>Feuer-Knopf auf dem Schirm gehalten (setzt das HUD).</summary>
        public static bool TouchFeuer;

        /// <summary>Zielen-Knopf auf dem Schirm eingeschaltet (setzt das HUD).</summary>
        public static bool TouchZielen;

        static bool _touchNachladen, _touchTipp;
        static int _bild = -1;
        static bool _feuer, _feuerVorher, _nachladen, _zielen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            TouchFeuer = TouchZielen = _touchNachladen = _touchTipp = false;
            _bild = -1;
            _feuer = _feuerVorher = _nachladen = _zielen = false;
        }

        /// <summary>
        /// Feuer-Knopf getippt. Fuer Tipper, die schneller wieder loslassen,
        /// als ein Bild dauert: zaehlt fuer ein Bild als gedrueckt.
        /// </summary>
        public static void TouchFeuerTippen() => _touchTipp = true;

        /// <summary>Nachladen-Knopf auf dem Schirm getippt.</summary>
        public static void TouchNachladenDruecken() => _touchNachladen = true;

        /// <summary>Abzug bzw. Schlag gehalten.</summary>
        public static bool Feuer { get { Lesen(); return _feuer; } }

        /// <summary>In diesem Bild gedrueckt.</summary>
        public static bool FeuerGedrueckt { get { Lesen(); return _feuer && !_feuerVorher; } }

        /// <summary>In diesem Bild losgelassen.</summary>
        public static bool FeuerLos { get { Lesen(); return !_feuer && _feuerVorher; } }

        /// <summary>Nachladen in diesem Bild verlangt.</summary>
        public static bool Nachladen { get { Lesen(); return _nachladen; } }

        /// <summary>
        /// Zielen von Gamepad oder Touch. Maus und Q liest RioFigurWaffe
        /// selbst, wie vorher.
        /// </summary>
        public static bool ZielenExtern { get { Lesen(); return _zielen; } }

        /// <summary>Ob zuletzt mit der Maus geschaut wurde (fuer die Zielhilfe).</summary>
        public static bool MitMaus { get; private set; }

        static float _mausZuletzt = -99f;

        static void Lesen()
        {
            if (_bild == Time.frameCount) return;
            _bild = Time.frameCount;
            _feuerVorher = _feuer;

            var maus = Mouse.current;
            var tasten = Keyboard.current;
            var pad = Gamepad.current;

            bool feuer = TouchFeuer || _touchTipp;
            _touchTipp = false;
            // Nicht schiessen, solange der Zeiger frei ist: der erste Klick
            // ins Fenster faengt ihn wieder ein und soll keinen Schuss geben.
            if (maus != null && Cursor.lockState == CursorLockMode.Locked && maus.leftButton.isPressed)
                feuer = true;
            if (pad != null && pad.rightTrigger.ReadValue() > 0.5f) feuer = true;
            _feuer = feuer;

            bool laden = _touchNachladen;
            _touchNachladen = false;
            if (tasten != null && tasten.rKey.wasPressedThisFrame) laden = true;
            if (pad != null && pad.buttonWest.wasPressedThisFrame) laden = true;
            _nachladen = laden;

            bool zielen = TouchZielen;
            if (pad != null && pad.leftTrigger.ReadValue() > 0.5f) zielen = true;
            _zielen = zielen;

            if (maus != null && maus.delta.ReadValue().sqrMagnitude > 0.5f) _mausZuletzt = Time.unscaledTime;
            MitMaus = Time.unscaledTime - _mausZuletzt < 1.5f;
        }
    }
}
