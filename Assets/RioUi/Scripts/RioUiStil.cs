using TMPro;
using UnityEngine;

namespace Rio.Ui
{
    /// <summary>
    /// Stil-Umleitung fuer alles, was <see cref="RioUi"/> unter diesem
    /// Objekt baut (Websites im Ingame-Browser): andere Schriften, andere
    /// Panel-Form, Knopftext nach Kontrast. Gilt beim Anlegen (Text, Panel,
    /// Knopf); was ausserhalb liegt (HUD, Handy), bleibt unberuehrt.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioUiStil : MonoBehaviour
    {
        [Tooltip("Schriften (leer: die des Themes).")]
        public TMP_FontAsset titel, text, zahl;

        [Tooltip("Weicher Unterschatten unter der Schrift.")]
        public bool schatten = true;

        [Tooltip("Titelschrift in Grossbuchstaben.")]
        public bool grossTitel;

        [Tooltip("Titelschrift kursiv.")]
        public bool kursivTitel;

        [Tooltip("Zeichenabstand der Titelschrift.")]
        public float titelAbstand = 2f;

        [Tooltip("Statt der gefasten Flaeche (Sliced); leer: Fase.")]
        public Sprite panel;

        [Tooltip("Kante zum Panel (Sliced, gleiche Form); leer: keine.")]
        public Sprite panelRand;

        [Tooltip("pixelsPerUnitMultiplier fuer panel und panelRand.")]
        public float panelPpu = 1f;

        [Tooltip("Farbe der Kante (Alpha 0: keine).")]
        public Color kante = new Color(0f, 0f, 0f, 0f);

        [Tooltip("Knopftext schwarz oder weiss nach der Knopffarbe.")]
        public bool kontrast = true;

        /// <summary>Der Stil, der fuer dieses Objekt gilt (naechster Vorfahr), oder null.</summary>
        public static RioUiStil Von(Transform t) => t != null ? t.GetComponentInParent<RioUiStil>(true) : null;

        public TMP_FontAsset Schrift(RioSchrift art) =>
            art == RioSchrift.Titel ? titel : art == RioSchrift.Zahl ? zahl : text;
    }
}
