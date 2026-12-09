using UnityEngine;
using UnityEngine.UI;

namespace Rio.Inventar
{
    /// <summary>
    /// Gemeinsame Bausteine fuer Schnellleiste und Bag-Fenster: Farben
    /// (Dunkelgruen, Gruen, Braun, Sand), Flaechen, Schrift und die
    /// gerechneten Bilder (abgerundetes Viereck, Icons als Abstandsfeld).
    /// Die Bilder entstehen einmal und werden geteilt.
    /// </summary>
    public static class RioInventarUi
    {
        public static readonly Color Dunkelgruen = Hex(0x1F3A2B);
        public static readonly Color Waldgruen = Hex(0x2E5E3E);
        public static readonly Color Blattgruen = Hex(0x6DB35F);
        public static readonly Color Erdbraun = Hex(0x5A3E2B);
        public static readonly Color Sand = Hex(0xD8C3A0);
        public static readonly Color SandHell = Hex(0xF4EAD6);

        public enum Form { Heal, Packung, Brick, Bag, Waffe, Kreuz, Pfeil }

        static Font _schrift;
        static Sprite _rund, _weiss;
        static readonly Sprite[] _icons = new Sprite[7];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _schrift = null;
            _rund = _weiss = null;
            for (int i = 0; i < _icons.Length; i++) _icons[i] = null;
        }

        public static Font Schriftart
        {
            get
            {
                if (_schrift == null) _schrift = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _schrift;
            }
        }

        // ------------------------------------------------ Bausteine

        public static RectTransform Kind(string name, Transform eltern)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(eltern, false);
            return rt;
        }

        public static RectTransform Flaeche(string name, Transform eltern, Sprite bild, Color farbe)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(eltern, false);
            var img = go.GetComponent<Image>();
            img.sprite = bild;
            img.color = farbe;
            img.raycastTarget = false;
            if (bild != null && bild.border != Vector4.zero) img.type = Image.Type.Sliced;
            return rt;
        }

        public static Text Schrift(string name, Transform eltern, int groesse, FontStyle stil, TextAnchor anker, Color farbe)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(eltern, false);
            var t = go.GetComponent<Text>();
            t.font = Schriftart;
            t.fontSize = groesse;
            t.fontStyle = stil;
            t.alignment = anker;
            t.color = farbe;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static void Platz(RectTransform rt, Vector2 anker, Vector2 wo, Vector2 groesse, Vector2 pivot)
        {
            rt.anchorMin = rt.anchorMax = anker;
            rt.pivot = pivot;
            rt.sizeDelta = groesse;
            rt.anchoredPosition = wo;
        }

        public static void Strecken(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static void Zeigen(Component c, bool an)
        {
            if (c != null && c.gameObject.activeSelf != an) c.gameObject.SetActive(an);
        }

        public static bool Trifft(RectTransform rt, Vector2 pos) =>
            rt != null && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, pos, null);

        public static Color A(Color c, float a)
        {
            c.a = a;
            return c;
        }

        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        // ------------------------------------------------ Bilder (einmal erzeugt)

        public static Sprite Weiss()
        {
            if (_weiss != null) return _weiss;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "RioInventarWeiss" };
            var f = new Color32[16];
            for (int i = 0; i < f.Length; i++) f[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(f);
            tex.Apply(false, true);
            _weiss = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            return _weiss;
        }

        /// <summary>Abgerundetes Viereck zum Strecken (9-Slice).</summary>
        public static Sprite Rund()
        {
            if (_rund != null) return _rund;
            const int px = 48, r = 12;
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false)
            {
                name = "RioInventarRund", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var farben = new Color32[px * px];
            for (int y = 0; y < px; y++)
                for (int x = 0; x < px; x++)
                {
                    var q = new Vector2(Mathf.Abs(x + 0.5f - px * 0.5f), Mathf.Abs(y + 0.5f - px * 0.5f))
                            - new Vector2(px * 0.5f - r, px * 0.5f - r);
                    float d = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude
                              + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
                    farben[y * px + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                }
            tex.SetPixels32(farben);
            tex.Apply(false, true);
            _rund = Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100f, 0,
                                  SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
            return _rund;
        }

        /// <summary>Icon aus einer Form (Abstandsfeld, -1 bis 1), weiss mit weichem Rand.</summary>
        public static Sprite Icon(Form form)
        {
            int k = (int)form;
            if (_icons[k] != null) return _icons[k];
            const int px = 96;
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false)
            {
                name = "RioInventarIcon" + form, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var farben = new Color32[px * px];
            for (int y = 0; y < px; y++)
                for (int x = 0; x < px; x++)
                {
                    var p = new Vector2((x + 0.5f) / px * 2f - 1f, (y + 0.5f) / px * 2f - 1f);
                    float d = Abstand(form, p) * px * 0.5f;
                    farben[y * px + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                }
            tex.SetPixels32(farben);
            tex.Apply(false, true);
            _icons[k] = Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100f);
            return _icons[k];
        }

        static float Abstand(Form form, Vector2 p)
        {
            switch (form)
            {
                case Form.Heal:
                    // Kreuz
                    return Mathf.Min(Box(p, Vector2.zero, new Vector2(0.24f, 0.78f), 0.08f),
                                     Box(p, Vector2.zero, new Vector2(0.78f, 0.24f), 0.08f));
                case Form.Packung:
                    // Kleiner Beutel mit Verschluss oben
                    float beutel = Box(p, new Vector2(0f, -0.12f), new Vector2(0.56f, 0.7f), 0.16f);
                    return Mathf.Max(beutel, -Box(p, new Vector2(0f, 0.36f), new Vector2(0.7f, 0.05f), 0f));
                case Form.Brick:
                    // Block mit zwei Klebebaendern
                    float block = Box(p, Vector2.zero, new Vector2(0.86f, 0.5f), 0.08f);
                    float band = Mathf.Min(Box(p, new Vector2(-0.32f, 0f), new Vector2(0.05f, 0.6f), 0f),
                                           Box(p, new Vector2(0.32f, 0f), new Vector2(0.05f, 0.6f), 0f));
                    return Mathf.Max(block, -band);
                case Form.Waffe:
                    // Pistole von der Seite: Lauf, Griff, Abzugsbuegel
                    float lauf = Box(p, new Vector2(0.08f, 0.28f), new Vector2(0.8f, 0.17f), 0.05f);
                    float griff = Box(Drehen(p - new Vector2(-0.42f, -0.22f), -0.28f), Vector2.zero, new Vector2(0.17f, 0.42f), 0.06f);
                    float buegel = Mathf.Abs((p - new Vector2(-0.08f, 0.02f)).magnitude - 0.17f) - 0.05f;
                    buegel = Mathf.Max(buegel, p.y - 0.12f);
                    return Mathf.Min(Mathf.Min(lauf, griff), buegel);
                case Form.Kreuz:
                    // X zum Schliessen
                    float a = Box(Drehen(p, 0.785f), Vector2.zero, new Vector2(0.1f, 0.72f), 0.1f);
                    float b = Box(Drehen(p, -0.785f), Vector2.zero, new Vector2(0.1f, 0.72f), 0.1f);
                    return Mathf.Min(a, b);
                case Form.Pfeil:
                    // Pfeil nach rechts
                    float schaft = Box(p, new Vector2(-0.2f, 0f), new Vector2(0.5f, 0.13f), 0.05f);
                    float spitzeA = Box(Drehen(p - new Vector2(0.38f, 0.22f), 0.785f), Vector2.zero, new Vector2(0.36f, 0.12f), 0.08f);
                    float spitzeB = Box(Drehen(p - new Vector2(0.38f, -0.22f), -0.785f), Vector2.zero, new Vector2(0.36f, 0.12f), 0.08f);
                    return Mathf.Min(schaft, Mathf.Min(spitzeA, spitzeB));
                default:
                    // Tasche mit Griff
                    float koerper = Kapsel(p, new Vector2(-0.48f, -0.2f), new Vector2(0.48f, -0.2f), 0.4f);
                    float henkel = Mathf.Max(Mathf.Abs((p - new Vector2(0f, 0.2f)).magnitude - 0.34f) - 0.08f, 0.2f - p.y);
                    return Mathf.Min(koerper, henkel);
            }
        }

        static Vector2 Drehen(Vector2 p, float w)
        {
            float c = Mathf.Cos(w), s = Mathf.Sin(w);
            return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
        }

        static float Box(Vector2 p, Vector2 c, Vector2 halb, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - halb + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        static float Kapsel(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }
    }
}
