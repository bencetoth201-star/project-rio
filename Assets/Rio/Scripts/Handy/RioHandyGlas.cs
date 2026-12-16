using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Milchglas ohne eigenen Shader: zeigt genau den Ausschnitt des
    /// weichgezeichneten Hintergrundbilds, der hinter der Flaeche liegt.
    /// Weil der Hintergrund still steht, ist das so gut wie echte
    /// Unschaerfe und kostet nichts. Die Flaeche selbst rundet eine Maske
    /// ab (RioHandyBau.Glas).
    ///
    /// Gerechnet wird nur, wenn die Flaeche erscheint oder ihre Groesse
    /// aendert.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class RioHandyGlas : MonoBehaviour
    {
        /// <summary>Der Bildschirm des Handys; ueber ihm liegt der Hintergrund (setzt RioHandy).</summary>
        public static RectTransform Schirm;

        /// <summary>Das weichgezeichnete Bild des gewaehlten Hintergrunds (setzt RioHandy, Einstellungen).</summary>
        public static Texture Bild;

        RawImage _bild;
        int _noch;
        static readonly Vector3[] Ecken = new Vector3[4];

        void OnEnable()
        {
            _bild = GetComponent<RawImage>();
            _noch = 2;
        }

        void OnRectTransformDimensionsChange() => _noch = 2;

        void LateUpdate()
        {
            if (Bild != null && _bild.texture != Bild) _bild.texture = Bild;
            if (_noch <= 0 || Schirm == null) return;
            _noch--;
            var r = Schirm.rect;
            if (r.width < 1f || r.height < 1f) return;
            ((RectTransform)transform).GetWorldCorners(Ecken);
            Vector3 a = Schirm.InverseTransformPoint(Ecken[0]);
            Vector3 b = Schirm.InverseTransformPoint(Ecken[2]);
            _bild.uvRect = new Rect((a.x - r.xMin) / r.width, (a.y - r.yMin) / r.height,
                                    (b.x - a.x) / r.width, (b.y - a.y) / r.height);
        }
    }
}
