using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rio.Waffenrad
{
    /// <summary>
    /// Ein kurzer Ruck in der Hand: Telefon vibriert, Gamepad rumpelt.
    ///
    /// Unitys Handheld.Vibrate kennt nur eine Laenge, etwa eine halbe
    /// Sekunde - fuer ein Rad, das bei jedem Feld tickt, viel zu lang.
    /// Auf Android geht der Aufruf deshalb direkt an den Vibrator des
    /// Systems, mit einer Laenge in Millisekunden. Die Verbindung dorthin
    /// wird einmal aufgebaut; danach kostet ein Ruck keine Speicher-
    /// anforderung, die Argumente liegen in einem festen Feld.
    ///
    /// Handheld.Vibrate steht trotzdem im Code: als Rueckfall, und weil
    /// Unity nur dann die Berechtigung VIBRATE ins Android-Manifest
    /// schreibt.
    /// </summary>
    public static class RioHaptik
    {
        static float _padAusBis = -1f;

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool _versucht;
        static IntPtr _vibrator, _vibrieren;
        static readonly jvalue[] _arg = new jvalue[1];

        // Mit Staerke (Android 8 und neuer): VibrationEffect.createOneShot
        static IntPtr _effektKlasse, _einmal, _vibrierenEffekt;
        static readonly jvalue[] _argEinmal = new jvalue[2];
        static bool _mitStaerke;

        static bool Verbinden()
        {
            if (_versucht) return _vibrator != IntPtr.Zero;
            _versucht = true;
            try
            {
                using (var spieler = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var aktivitaet = spieler.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var dienst = aktivitaet.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                {
                    if (dienst == null) return false;
                    _vibrator = AndroidJNI.NewGlobalRef(dienst.GetRawObject());
                    IntPtr klasse = AndroidJNI.GetObjectClass(_vibrator);
                    _vibrieren = AndroidJNI.GetMethodID(klasse, "vibrate", "(J)V");
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                        _mitStaerke = version.GetStatic<int>("SDK_INT") >= 26;
                    if (_mitStaerke)
                    {
                        IntPtr effekt = AndroidJNI.FindClass("android/os/VibrationEffect");
                        _effektKlasse = AndroidJNI.NewGlobalRef(effekt);
                        AndroidJNI.DeleteLocalRef(effekt);
                        _einmal = AndroidJNI.GetStaticMethodID(_effektKlasse, "createOneShot",
                                                               "(JI)Landroid/os/VibrationEffect;");
                        _vibrierenEffekt = AndroidJNI.GetMethodID(klasse, "vibrate",
                                                                  "(Landroid/os/VibrationEffect;)V");
                        _mitStaerke = _einmal != IntPtr.Zero && _vibrierenEffekt != IntPtr.Zero;
                    }
                    AndroidJNI.DeleteLocalRef(klasse);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Rio] Vibrator nicht erreichbar: " + e.Message);
                _vibrator = IntPtr.Zero;
            }
            return _vibrator != IntPtr.Zero && _vibrieren != IntPtr.Zero;
        }
#endif

        /// <summary>Kurzer Ruck, etwa 12 ms.</summary>
        public static void Kurz(int millisekunden = 12)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Verbinden())
            {
                _arg[0].j = millisekunden;
                AndroidJNI.CallVoidMethod(_vibrator, _vibrieren, _arg);
            }
            else
            {
                Handheld.Vibrate();
            }
#elif UNITY_IOS && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
            var pad = Gamepad.current;
            if (pad != null)
            {
                pad.SetMotorSpeeds(0.12f, 0.22f);
                _padAusBis = Time.unscaledTime + millisekunden * 0.004f;
            }
        }

        /// <summary>Einmal je Bild rufen, damit das Gamepad wieder aufhoert.</summary>
        /// <summary>
        /// Ein Stoss mit Staerke (1 bis 255) - je Waffe abgestimmt: Pistole
        /// kurz, MG schnell pulsierend (ein kurzer Stoss je Schuss),
        /// Scharfschuetze ein starker. Ohne Staerkeregelung (Android unter 8,
        /// manche Geraete) wird daraus ein gewoehnliches Vibrieren der Dauer.
        /// Keine Speicheranforderung.
        /// </summary>
        public static void Stoss(int millisekunden, int staerke)
        {
            staerke = Mathf.Clamp(staerke, 1, 255);
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Verbinden() && _mitStaerke)
            {
                _argEinmal[0].j = millisekunden;
                _argEinmal[1].i = staerke;
                IntPtr effekt = AndroidJNI.CallStaticObjectMethod(_effektKlasse, _einmal, _argEinmal);
                if (effekt != IntPtr.Zero)
                {
                    _arg[0].l = effekt;
                    AndroidJNI.CallVoidMethod(_vibrator, _vibrierenEffekt, _arg);
                    AndroidJNI.DeleteLocalRef(effekt);
                }
            }
            else if (Verbinden())
            {
                _arg[0].j = millisekunden;
                AndroidJNI.CallVoidMethod(_vibrator, _vibrieren, _arg);
            }
            else Handheld.Vibrate();
#elif UNITY_IOS && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
            var pad = Gamepad.current;
            if (pad != null)
            {
                float s = staerke / 255f;
                pad.SetMotorSpeeds(0.25f * s, 0.6f * s);
                _padAusBis = Time.unscaledTime + millisekunden * 0.003f;
            }
        }

        public static void Weiter()
        {
            if (_padAusBis < 0f || Time.unscaledTime < _padAusBis) return;
            _padAusBis = -1f;
            var pad = Gamepad.current;
            if (pad != null) pad.SetMotorSpeeds(0f, 0f);
        }
    }
}
