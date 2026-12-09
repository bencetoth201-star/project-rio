using UnityEngine;
using UnityEngine.InputSystem;

namespace Rio.Kampf
{
    /// <summary>Womit gespielt wird.</summary>
    public enum RioEingabeGeraet { Unbekannt = -1, Touch = 0, Pad = 1, Maus = 2 }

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
    /// Dazu seit den Haltungen:
    ///
    /// | | Atem anhalten | Zoomstufe | Schulter |
    /// |---|---|---|---|
    /// | Maus/Tastatur | Shift (im Anschlag) | Mausrad (im Anschlag) | X |
    /// | Gamepad | linker Stick druecken (im Anschlag) | Steuerkreuz hoch | rechter Stick druecken |
    /// | Touch | Atem-Knopf halten | Zoom-Knopf | Schulter-Knopf |
    ///
    /// Kugel-Kamera an/aus: K (gemerkt). Die Haltung (C, Z, B,
    /// Haltungs-Knopf) liest RioFigurHaltung selbst,
    /// den Knopf aus <see cref="TouchHaltung"/>.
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

        /// <summary>Haltungs-Knopf auf dem Schirm gehalten (setzt das HUD).</summary>
        public static bool TouchHaltung;

        /// <summary>Atem-Knopf auf dem Schirm gehalten (setzt das HUD).</summary>
        public static bool TouchAtem;

        /// <summary>
        /// Alles aus: kein Feuer, kein Zielen, kein Nachladen, keine Haltung,
        /// kein Waffenrad, kein Ziehen mit G. Setzt das Ingame-Handy, solange
        /// es offen ist. Wer es setzt, nimmt es auch zurueck. Das Geraet wird
        /// weiter bestimmt.
        /// </summary>
        public static bool Gesperrt;

        static bool _touchNachladen, _touchTipp, _touchZoom, _touchSchulter, _touchModus;
        static bool _atem, _zoom, _schulter, _kugelKamera, _modus;
        static int _bild = -1;
        static bool _feuer, _feuerVorher, _nachladen, _zielen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            TouchFeuer = TouchZielen = _touchNachladen = _touchTipp = false;
            TouchHaltung = TouchAtem = _touchZoom = _touchSchulter = _touchModus = false;
            _atem = _zoom = _schulter = _kugelKamera = _modus = false;
            Gesperrt = false;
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

        /// <summary>Zoom-Knopf auf dem Schirm getippt.</summary>
        public static void TouchZoomDruecken() => _touchZoom = true;

        /// <summary>Schulter-Knopf auf dem Schirm getippt.</summary>
        public static void TouchSchulterDruecken() => _touchSchulter = true;

        /// <summary>Feuermodus-Knopf auf dem Schirm getippt.</summary>
        public static void TouchModusDruecken() => _touchModus = true;

        /// <summary>Feuermodus Auto/Einzel umschalten (B, Knopf MODUS).</summary>
        public static bool FeuermodusWechsel { get { Lesen(); return _modus; } }

        /// <summary>Atem anhalten gehalten (nur im Anschlag sinnvoll).</summary>
        public static bool Atem { get { Lesen(); return _atem; } }

        /// <summary>Naechste Zoomstufe in diesem Bild verlangt.</summary>
        public static bool ZoomWechsel { get { Lesen(); return _zoom; } }

        /// <summary>Schulterwechsel in diesem Bild verlangt.</summary>
        public static bool SchulterWechsel { get { Lesen(); return _schulter; } }

        /// <summary>Kugel-Kamera an- oder abschalten, in diesem Bild verlangt.</summary>
        public static bool KugelKameraSchalter { get { Lesen(); return _kugelKamera; } }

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
        public static bool MitMaus { get { Lesen(); return _geraet == RioEingabeGeraet.Maus; } }

        /// <summary>
        /// Womit zuletzt gespielt wurde: Finger, Gamepad oder Maus. Die
        /// Zielhilfe richtet ihre Staerke danach. Ohne Eingabe: Touch auf
        /// dem Telefon, sonst Gamepad, wenn eines steckt, sonst Maus.
        /// </summary>
        public static RioEingabeGeraet Geraet { get { Lesen(); return _geraet; } }

        /// <summary>
        /// Zum Testen: dieses Geraet gilt, egal was benutzt wird.
        /// Unbekannt: selbst bestimmen.
        /// </summary>
        public static RioEingabeGeraet GeraetFest = RioEingabeGeraet.Unbekannt;

        static RioEingabeGeraet _geraet = RioEingabeGeraet.Unbekannt;
        static float _mausZuletzt = -99f, _padZuletzt = -99f, _touchZuletzt = -99f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void GeraetZuruecksetzen()
        {
            _geraet = GeraetFest = RioEingabeGeraet.Unbekannt;
            _mausZuletzt = _padZuletzt = _touchZuletzt = -99f;
        }

        static bool PadBenutzt(Gamepad pad)
        {
            if (pad == null) return false;
            return pad.leftStick.ReadValue().sqrMagnitude > 0.06f
                || pad.rightStick.ReadValue().sqrMagnitude > 0.06f
                || pad.leftTrigger.ReadValue() > 0.3f || pad.rightTrigger.ReadValue() > 0.3f
                || pad.buttonSouth.isPressed || pad.buttonEast.isPressed
                || pad.buttonWest.isPressed || pad.buttonNorth.isPressed
                || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed
                || pad.dpad.ReadValue().sqrMagnitude > 0.25f || pad.startButton.isPressed;
        }

        static void GeraetBestimmen(Mouse maus, Gamepad pad)
        {
            float jetzt = Time.unscaledTime;
            if (maus != null && (maus.delta.ReadValue().sqrMagnitude > 0.5f || maus.leftButton.isPressed
                                 || maus.rightButton.isPressed)) _mausZuletzt = jetzt;
            if (PadBenutzt(pad)) _padZuletzt = jetzt;
            var schirm = Touchscreen.current;
            if (schirm != null && schirm.press.isPressed) _touchZuletzt = jetzt;

            if (GeraetFest != RioEingabeGeraet.Unbekannt)
            {
                _geraet = GeraetFest;
                return;
            }
            float best = Mathf.Max(_mausZuletzt, Mathf.Max(_padZuletzt, _touchZuletzt));
            if (best < 0f)
            {
                // Noch nichts benutzt
                _geraet = Application.isMobilePlatform || schirm != null ? RioEingabeGeraet.Touch
                        : pad != null ? RioEingabeGeraet.Pad : RioEingabeGeraet.Maus;
                return;
            }
            _geraet = best == _touchZuletzt ? RioEingabeGeraet.Touch
                    : best == _padZuletzt ? RioEingabeGeraet.Pad : RioEingabeGeraet.Maus;
        }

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

            bool atem = TouchAtem;
            if (tasten != null && tasten.leftShiftKey.isPressed) atem = true;
            if (pad != null && pad.leftStickButton.isPressed) atem = true;
            _atem = atem;

            bool zoom = _touchZoom;
            _touchZoom = false;
            if (maus != null && Cursor.lockState == CursorLockMode.Locked
                && Mathf.Abs(maus.scroll.ReadValue().y) > 0.01f) zoom = true;
            if (pad != null && pad.dpad.up.wasPressedThisFrame) zoom = true;
            _zoom = zoom;

            bool schulter = _touchSchulter;
            _touchSchulter = false;
            if (tasten != null && tasten.xKey.wasPressedThisFrame) schulter = true;
            if (pad != null && pad.rightStickButton.wasPressedThisFrame) schulter = true;
            _schulter = schulter;

            _kugelKamera = tasten != null && tasten.kKey.wasPressedThisFrame;

            bool modus = _touchModus;
            _touchModus = false;
            if (tasten != null && tasten.bKey.wasPressedThisFrame) modus = true;
            _modus = modus;

            bool zielen = TouchZielen;
            if (pad != null && pad.leftTrigger.ReadValue() > 0.5f) zielen = true;
            _zielen = zielen;

            if (Gesperrt)
                _feuer = _nachladen = _atem = _zoom = _schulter = _kugelKamera = _zielen = _modus = false;

            GeraetBestimmen(maus, pad);
        }
    }
}
