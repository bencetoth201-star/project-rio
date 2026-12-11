using TMPro;
using UnityEngine;

namespace Rio.Ui
{
    /// <summary>
    /// Zentrales UI-Theme fuer alle Menues (Inventar, Duffelbag, Waffenrad,
    /// Hinweise, HUD): Farben, Schriften, Masse, Animationszeiten.
    ///
    /// Liegt als Assets/RioUi/Resources/RioUiThema.asset (angelegt von
    /// Tools → Rio → UI einrichten). Aenderungen dort wirken auf alle
    /// Menues, die ueber RioUi bauen - beim naechsten Start.
    ///
    /// Masse in Referenz-Pixeln der Leinwand (1920 x 1080, Shrink): auf
    /// einem typischen Handy (1080 px hoch, ~400 dpi) ist 1 Einheit etwa
    /// 1 Pixel, 48 dp sind dort rund 120 Einheiten.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/UI-Theme", fileName = "RioUiThema")]
    public class RioUiThema : ScriptableObject
    {
        [Header("Farben (Rio: Dunkelgruen, Gruen, Braun, Sand)")]
        public Color dunkel = Hex(0x1F3A2B);
        public Color wald = Hex(0x2E5E3E);
        public Color blatt = Hex(0x6DB35F);
        public Color erde = Hex(0x5A3E2B);
        public Color sand = Hex(0xD8C3A0);
        public Color sandHell = Hex(0xF4EAD6);
        [Tooltip("Warnungen, Leben knapp, voll.")]
        public Color gefahr = Hex(0xC8553D);
        [Tooltip("Hintergrund der Panels (halbtransparent ueber dem Spiel).")]
        public Color panel = new Color(0.07f, 0.13f, 0.1f, 0.86f);
        [Tooltip("Abdunkeln hinter Fenstern.")]
        public Color abdunkeln = new Color(0.02f, 0.04f, 0.03f, 0.55f);

        [Header("Schriften (TextMeshPro, SDF - scharf in jeder Groesse)")]
        [Tooltip("Ueberschriften, Knoepfe: kraeftig, schmal (Barlow Condensed Bold).")]
        public TMP_FontAsset titel;
        [Tooltip("Fliesstext, Werte: gut lesbar (Barlow SemiBold).")]
        public TMP_FontAsset text;
        [Tooltip("Zahlen und Mengen (Barlow Condensed SemiBold).")]
        public TMP_FontAsset zahl;

        [Header("Masse (Referenz-Pixel)")]
        [Tooltip("Abgeschraegte Ecken der Panels.")]
        public float fase = 16f;
        [Tooltip("Mindesthoehe und -breite fuer alles, was man antippt (48 dp).")]
        public float touchMin = 120f;
        public float abstand = 14f;
        [Tooltip("Innenabstand der Panels.")]
        public float innen = 22f;
        [Range(0f, 0.3f)] [Tooltip("Staerke der Stoff-/Kornstruktur auf Panels.")]
        public float korn = 0.07f;

        [Header("Animation (Sekunden)")]
        public float einblenden = 0.15f;
        public float ausblenden = 0.2f;
        [Tooltip("Knopf beim Tippen: so klein (1 = gar nicht).")]
        public float tippSkala = 0.93f;

        static RioUiThema _da;

        /// <summary>Das Theme aus Resources, sonst die eingebauten Werte (ohne eigene Schrift).</summary>
        public static RioUiThema Da
        {
            get
            {
                if (_da != null) return _da;
                _da = Resources.Load<RioUiThema>("RioUiThema");
                if (_da == null) _da = CreateInstance<RioUiThema>();
                return _da;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }
}
