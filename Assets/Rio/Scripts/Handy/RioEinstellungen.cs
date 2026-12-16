using Rio.Kampf;
using Rio.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Rio.Handy
{
    /// <summary>
    /// Die spielweiten Einstellungen - verbunden mit dem echten Spiel,
    /// gespeichert in PlayerPrefs, beim Start angewandt. Die Handy-App
    /// aendert sie nicht mehr (sie hat nur noch Handy-Einstellungen,
    /// RioHandyEinstellungen); dafuer kommt spaeter ein eigenes Menue, das
    /// diese Eigenschaften setzt:
    ///
    /// | Was | Wirkt auf |
    /// |---|---|
    /// | Lautstaerke | AudioListener.volume |
    /// | Empfindlichkeit | Maus, Stick und Anschlag der Kamera (ThirdPersonCamera), als Faktor auf die Werte der Szene |
    /// | Zielhilfe | RioZielhilfe.Stufe (dieselbe wie in den Optionen und F6) |
    /// | Grafik | Niedrig: 70 % Aufloesung, keine Schatten; Mittel: 85 %; Hoch: 100 %. Aufloesung nur auf dem Handy. |
    ///
    /// Die Grafik aendert keine Assets (URP-Asset, QualitySettings): im
    /// Editor wuerde das sonst die Projektdateien umschreiben.
    /// </summary>
    public static class RioEinstellungen
    {
        public enum GrafikStufe { Niedrig = 0, Mittel = 1, Hoch = 2 }

        const string KLaut = "Rio.Lautstaerke", KEmpf = "Rio.Empfindlichkeit", KGrafik = "Rio.Grafik";
        public const float EmpfMin = 0.4f, EmpfMax = 2f;

        static ThirdPersonCamera _kamera;
        static float _maus, _stick, _ziel;
        static Vector2Int _nativ;

        /// <summary>Zaehlt jede Aenderung; die App zeigt neu, wenn er sich aendert.</summary>
        public static int Stand { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _kamera = null;
            Stand++;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anwenden()
        {
            AudioListener.volume = Lautstaerke;
            KameraAnwenden();
            GrafikAnwenden();
        }

        /// <summary>0 bis 1.</summary>
        public static float Lautstaerke
        {
            get => PlayerPrefs.GetFloat(KLaut, 1f);
            set
            {
                value = Mathf.Clamp01(Mathf.Round(value * 10f) / 10f);
                PlayerPrefs.SetFloat(KLaut, value);
                AudioListener.volume = value;
                Stand++;
            }
        }

        /// <summary>Faktor 0,4 bis 2 auf die Kamera-Empfindlichkeit, 1 = wie in der Szene.</summary>
        public static float Empfindlichkeit
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(KEmpf, 1f), EmpfMin, EmpfMax);
            set
            {
                value = Mathf.Clamp(Mathf.Round(value * 10f) / 10f, EmpfMin, EmpfMax);
                PlayerPrefs.SetFloat(KEmpf, value);
                KameraAnwenden();
                Stand++;
            }
        }

        public static RioZielhilfeStufe Zielhilfe
        {
            get => RioZielhilfe.Stufe;
            set
            {
                RioZielhilfe.Stufe = value;
                Stand++;
            }
        }

        public static GrafikStufe Grafik
        {
            get => (GrafikStufe)Mathf.Clamp(PlayerPrefs.GetInt(KGrafik, (int)GrafikStufe.Hoch), 0, 2);
            set
            {
                PlayerPrefs.SetInt(KGrafik, (int)value);
                GrafikAnwenden();
                Stand++;
            }
        }

        /// <summary>Aufloesung als Anteil der vollen (fuer die Anzeige).</summary>
        public static float Aufloesung(GrafikStufe s) => s == GrafikStufe.Niedrig ? 0.7f : s == GrafikStufe.Mittel ? 0.85f : 1f;

        /// <summary>Kamera suchen und Faktor anwenden. Die Werte der Szene bleiben die Basis.</summary>
        public static void KameraAnwenden()
        {
            var k = Object.FindAnyObjectByType<ThirdPersonCamera>();
            if (k == null) return;
            if (k != _kamera)
            {
                _kamera = k;
                _maus = k.mouseSensitivity;
                _stick = k.stickSensitivity;
                _ziel = k.zielEmpfindlichkeit;
            }
            float f = Empfindlichkeit;
            k.mouseSensitivity = _maus * f;
            k.stickSensitivity = _stick * f;
            k.zielEmpfindlichkeit = _ziel * f;
        }

        static void GrafikAnwenden()
        {
            var stufe = Grafik;
            var cam = Camera.main;
            if (cam != null)
            {
                var d = cam.GetUniversalAdditionalCameraData();
                if (d != null) d.renderShadows = stufe != GrafikStufe.Niedrig;
            }
            if (!Application.isMobilePlatform || Application.isEditor) return;
            if (_nativ.x == 0) _nativ = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
            float a = Aufloesung(stufe);
            Screen.SetResolution(Mathf.RoundToInt(_nativ.x * a), Mathf.RoundToInt(_nativ.y * a), FullScreenMode.FullScreenWindow);
        }
    }
}
