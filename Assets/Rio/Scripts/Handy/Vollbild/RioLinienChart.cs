using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Einfacher Linien-Chart fuer uGUI (ein Mesh, kein Bild): Linie mit
    /// Flaeche darunter, die nach unten ausblendet, gestrichelte Startlinie
    /// und ein Punkt am letzten Wert. Werte mit <see cref="Setzen"/>.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class RioLinienChart : MaskableGraphic
    {
        public float dicke = 4f;
        public float rand = 8f;
        [Range(0f, 1f)] public float flaeche = 0.28f;
        public bool startLinie = true;
        public bool punkt = true;

        readonly List<float> _werte = new List<float>();

        public static RioLinienChart Bauen(string name, RectTransform eltern, float dicke)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RioLinienChart));
            go.layer = eltern.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(eltern, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var c = go.GetComponent<RioLinienChart>();
            c.dicke = dicke;
            c.raycastTarget = false;
            return c;
        }

        public void Setzen(IReadOnlyList<float> werte, Color farbe)
        {
            _werte.Clear();
            if (werte != null)
                for (int i = 0; i < werte.Count; i++) _werte.Add(werte[i]);
            color = farbe;
            SetVerticesDirty();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            int n = _werte.Count;
            if (n < 2) return;
            var r = GetPixelAdjustedRect();
            float x0 = r.xMin + rand, x1 = r.xMax - rand, y0 = r.yMin + rand, y1 = r.yMax - rand;
            if (x1 <= x0 || y1 <= y0) return;

            float min = float.MaxValue, max = float.MinValue;
            foreach (var w in _werte)
            {
                min = Mathf.Min(min, w);
                max = Mathf.Max(max, w);
            }
            float spanne = Mathf.Max(max - min, Mathf.Abs(max) * 0.01f + 1e-4f);
            min -= spanne * 0.08f;
            max += spanne * 0.08f;

            var p = new Vector2[n];
            for (int i = 0; i < n; i++)
                p[i] = new Vector2(Mathf.Lerp(x0, x1, i / (float)(n - 1)), Mathf.Lerp(y0, y1, Mathf.InverseLerp(min, max, _werte[i])));

            Color32 unten = new Color(color.r, color.g, color.b, 0f);
            Color32 linie = color;

            // Flaeche unter der Linie: Deckkraft waechst mit der Hoehe (linear in y,
            // so bleibt der Verlauf ueber alle Dreiecke glatt)
            if (flaeche > 0f)
                for (int i = 0; i < n - 1; i++)
                    Viereck(vh, new Vector2(p[i].x, y0), p[i], p[i + 1], new Vector2(p[i + 1].x, y0),
                            unten, Hoehenfarbe(p[i].y, y0, y1), Hoehenfarbe(p[i + 1].y, y0, y1), unten);

            // Startlinie (gestrichelt)
            if (startLinie)
            {
                Color32 leise = new Color(color.r, color.g, color.b, color.a * 0.35f);
                float y = p[0].y, s = Mathf.Max(6f, dicke * 2.5f);
                for (float x = x0; x < x1; x += s * 2f)
                {
                    float xe = Mathf.Min(x + s, x1);
                    Viereck(vh, new Vector2(x, y - 1f), new Vector2(x, y + 1f), new Vector2(xe, y + 1f), new Vector2(xe, y - 1f), leise, leise, leise, leise);
                }
            }

            // Linie: je Abschnitt ein Viereck, an den Punkten kleine Quadrate gegen Luecken
            float h = dicke * 0.5f;
            for (int i = 0; i < n - 1; i++)
            {
                var d = (p[i + 1] - p[i]).normalized;
                var q = new Vector2(-d.y, d.x) * h;
                Viereck(vh, p[i] - q, p[i] + q, p[i + 1] + q, p[i + 1] - q, linie, linie, linie, linie);
                if (i > 0) Punkt(vh, p[i], h * 0.95f, linie);
            }

            if (punkt)
            {
                Punkt(vh, p[n - 1], dicke * 2.2f, new Color(color.r, color.g, color.b, color.a * 0.3f));
                Punkt(vh, p[n - 1], dicke * 1.3f, linie);
            }
        }

        Color32 Hoehenfarbe(float y, float y0, float y1) =>
            new Color(color.r, color.g, color.b, color.a * flaeche * Mathf.Clamp01((y - y0) / Mathf.Max(1f, y1 - y0)));

        static void Viereck(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, ca, Vector4.zero);
            vh.AddVert(b, cb, Vector4.zero);
            vh.AddVert(c, cc, Vector4.zero);
            vh.AddVert(d, cd, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        /// <summary>Runder Punkt als Achteck.</summary>
        static void Punkt(VertexHelper vh, Vector2 m, float r, Color32 c)
        {
            int i = vh.currentVertCount;
            vh.AddVert(m, c, Vector4.zero);
            for (int k = 0; k < 8; k++)
            {
                float w = k * Mathf.PI / 4f;
                vh.AddVert(m + new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * r, c, Vector4.zero);
            }
            for (int k = 0; k < 8; k++) vh.AddTriangle(i, i + 1 + k, i + 1 + (k + 1) % 8);
        }
    }
}
