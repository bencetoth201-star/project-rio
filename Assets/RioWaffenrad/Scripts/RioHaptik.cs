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
        public static void Weiter()
        {
            if (_padAusBis < 0f || Time.unscaledTime < _padAusBis) return;
            _padAusBis = -1f;
            var pad = Gamepad.current;
            if (pad != null) pad.SetMotorSpeeds(0f, 0f);
        }
    }
}
