using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>Wie viel Effekt das Geraet vertraegt.</summary>
    public enum RioEffektStufe { Automatisch = -1, Niedrig = 0, Mittel = 1, Hoch = 2 }

    /// <summary>
    /// Werte fuers Spielgefuehl, die keiner einzelnen Waffe gehoeren:
    /// Kugel-Kamera, Zeitlupe beim letzten Kill, Effektstufe, Hall,
    /// Zielfernrohr-Bild. Was je Waffe gilt (Schuetteln, Sichtfeld-Stoss,
    /// Vibration, Wackeln, Ballistik), steht in der Waffendatei.
    ///
    /// Liegt in Resources (RioGefuehlWerte), angelegt von Tools → Rio →
    /// Kampf → Mittel anlegen. Fehlt die Datei, gelten die Werte unten.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Gefuehlswerte", fileName = Name, order = 3)]
    public class RioGefuehlWerte : ScriptableObject
    {
        public const string Name = "RioGefuehlWerte";

        [Header("Effekte")]
        [Tooltip("Automatisch: nach der Qualitaetsstufe von Unity (Mobile = Mittel, PC = Hoch).")]
        public RioEffektStufe stufe = RioEffektStufe.Automatisch;

        [Header("Kugel-Kamera")]
        [Tooltip("Ein, solange der Spieler sie nicht abschaltet (Taste K, gemerkt).")]
        public bool kugelKamera = true;
        [Tooltip("Hoechstens einmal in so vielen Sekunden.")]
        public float kugelKameraPause = 6f;
        [Tooltip("So lange soll der Flug im Bild dauern, Sekunden echte Zeit.")]
        public float kugelKameraFlug = 1.1f;
        [Tooltip("Nach dem Einschlag so lange draufbleiben, Sekunden echte Zeit.")]
        public float kugelKameraNachher = 0.7f;
        [Tooltip("Abstand hinter der Kugel, Meter.")]
        public float kugelKameraAbstand = 0.9f;

        [Header("Zeitlupe beim letzten Kill")]
        public bool letzterKillZeitlupe = true;
        [Tooltip("Zeit laeuft so schnell (Anteil).")]
        [Range(0.05f, 1f)] public float letzterKillFaktor = 0.3f;
        [Tooltip("So lange, Sekunden echte Zeit.")]
        public float letzterKillDauer = 0.7f;
        [Tooltip("Gegner in diesem Umkreis zaehlen: ist keiner mehr am Leben, war es der letzte Kill.")]
        public float letzterKillUmkreis = 80f;

        [Header("Zielfernrohr")]
        [Tooltip("Vignette im Zielfernrohr.")]
        [Range(0f, 1f)] public float fernrohrVignette = 0.5f;
        [Tooltip("Unschaerfe vor und hinter dem Ziel (nur Stufe Hoch).")]
        public bool fernrohrTiefe = true;

        [Header("Hall")]
        [Tooltip("Hall nach Umgebung: eng (Gasse) oder offen. Wird alle so viele Sekunden neu gemessen.")]
        public float hallTakt = 0.3f;

        static RioGefuehlWerte _da;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _da = null;
            _stufeFuer = int.MinValue;
        }

        public static RioGefuehlWerte Da
        {
            get
            {
                if (_da == null)
                {
                    _da = Resources.Load<RioGefuehlWerte>(Name);
                    if (_da == null)
                    {
                        _da = CreateInstance<RioGefuehlWerte>();
                        _da.name = Name + " (eingebaut)";
                    }
                }
                return _da;
            }
        }

        static int _stufeFuer = int.MinValue;
        static RioEffektStufe _stufeAuto;

        /// <summary>
        /// Die Effektstufe, die gerade gilt. Gemerkt je Qualitaetsstufe:
        /// QualitySettings.names legt bei jedem Aufruf ein neues Feld an.
        /// </summary>
        public static RioEffektStufe Stufe
        {
            get
            {
                var s = Da.stufe;
                if (s != RioEffektStufe.Automatisch) return s;
                int q = QualitySettings.GetQualityLevel();
                if (q != _stufeFuer)
                {
                    _stufeFuer = q;
                    var namen = QualitySettings.names;
                    bool pc = q >= 0 && q < namen.Length && namen[q].IndexOf("PC", System.StringComparison.Ordinal) >= 0;
                    _stufeAuto = pc ? RioEffektStufe.Hoch : RioEffektStufe.Mittel;
                }
                return _stufeAuto;
            }
        }

        /// <summary>Anteil an Partikeln, Huelsen usw. fuer die Effektstufe: 0,4 / 0,7 / 1.</summary>
        public static float Menge
        {
            get
            {
                switch (Stufe)
                {
                    case RioEffektStufe.Niedrig: return 0.4f;
                    case RioEffektStufe.Mittel: return 0.7f;
                    default: return 1f;
                }
            }
        }
    }
}
