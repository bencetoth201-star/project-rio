using System.Collections.Generic;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Bilder des Ingame-Browsers, einmal zur Laufzeit gerechnet: Formen
    /// (Stern, Sticker, Funkeln, Herz, Flamme, Knopf-Symbole, Flaechen zum
    /// Strecken) in einem Atlas (1024², ein Draw Call fuer alle), Muster
    /// (Tarn, Streifen ...) als kachelbare Einzelbilder. Weiche Kanten aus
    /// Abstandsfeldern, Mipmaps - nichts verpixelt, keine GIFs.
    /// </summary>
    public static class RioNetGrafik
    {
        public enum Form
        {
            Stern, Sticker, Funkeln, Herz, Flamme, NeuLaden, Lupe, Warnung,
            Eckig, EckigRand, Rund, RundRand, Pfeil, Kreuz, SternRand, Kreis,
        }

        const int Atlas = 1024, Zelle = 256, Pad = 6;
        /// <summary>Ecke der Flaechen Eckig/Rund im Bild (Pixel) - fuer pixelsPerUnitMultiplier.</summary>
        public const float EckigEcke = 12f, RundEcke = 40f;

        static Texture2D _atlas;
        static readonly Dictionary<Form, Sprite> _formen = new Dictionary<Form, Sprite>();
        static readonly Dictionary<RioNetMuster, Sprite> _muster = new Dictionary<RioNetMuster, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _atlas = null;
            _formen.Clear();
            _muster.Clear();
        }

        // ------------------------------------------------ Formen

        public static Sprite Sprite(Form f)
        {
            if (_formen.TryGetValue(f, out var s) && s != null) return s;
            if (_atlas == null) AtlasBauen();
            return _formen.TryGetValue(f, out s) ? s : null;
        }

        /// <summary>Name in Resources: vom Werkzeug (Browser einrichten) gebacken, spart das Rechnen beim ersten Oeffnen.</summary>
        public const string AtlasName = "RioNetAtlas";

        /// <summary>Alle Formen in eine neue Textur rechnen (lesbar; fuers Werkzeug).</summary>
        public static Texture2D AtlasRechnen()
        {
            var tex = new Texture2D(Atlas, Atlas, TextureFormat.RGBA32, true)
            {
                name = AtlasName,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0,
            };
            var px = new Color32[Atlas * Atlas];
            var formen = (Form[])System.Enum.GetValues(typeof(Form));
            for (int i = 0; i < formen.Length; i++)
            {
                int cx = (i % 4) * Zelle, cy = (i / 4) * Zelle;
                Zeichnen(px, cx, cy, Feld(formen[i]));
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        static void AtlasBauen()
        {
            var gebacken = Resources.Load<Texture2D>(AtlasName);
            if (gebacken != null && gebacken.width == Atlas && gebacken.height == Atlas) _atlas = gebacken;
            else
            {
                _atlas = AtlasRechnen();
                _atlas.hideFlags = HideFlags.DontSave;
                _atlas.Apply(false, true);
            }
            var formen = (Form[])System.Enum.GetValues(typeof(Form));

            for (int i = 0; i < formen.Length; i++)
            {
                var f = formen[i];
                int cx = (i % 4) * Zelle, cy = (i / 4) * Zelle;
                var rect = new Rect(cx + Pad, cy + Pad, Zelle - 2 * Pad, Zelle - 2 * Pad);
                var rand = Vector4.zero;
                if (f == Form.Eckig || f == Form.EckigRand) rand = Vector4.one * (EckigEcke + 4f);
                if (f == Form.Rund || f == Form.RundRand) rand = Vector4.one * (RundEcke + 4f);
                var s = UnityEngine.Sprite.Create(_atlas, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, rand);
                s.name = "RioNet_" + f;
                s.hideFlags = HideFlags.DontSave;
                _formen[f] = s;
            }
        }

        delegate float Abstand(Vector2 p);

        /// <summary>Abstandsfeld einer Form; p in Einheiten -122..122 (Zelle ohne Rand).</summary>
        static Abstand Feld(Form f)
        {
            switch (f)
            {
                case Form.Stern: return p => SternFeld(p, 5, 118f, 50f);
                case Form.Sticker: return p => SternFeld(p, 16, 120f, 96f);
                case Form.Funkeln: return p => SternFeld(p, 4, 120f, 22f);
                case Form.Herz: return HerzFeld;
                case Form.Flamme: return FlammeFeld;
                case Form.NeuLaden: return NeuLadenFeld;
                case Form.Lupe: return p => Mathf.Min(Ring(p, V(-18, 18), 60f, 20f), Kapsel(p, V(26, -26), V(86, -86), 16f));
                case Form.Warnung:
                    return p => Ohne(Dreieck(p, V(0, 104), V(-112, -92), V(112, -92)) - 6f,
                                     Mathf.Min(Kapsel(p, V(0, 46), V(0, -18), 12f), Kreis(p, V(0, -52), 14f)));
                case Form.Eckig: return p => Box(p, Vector2.zero, V(122, 122), 0f);
                case Form.EckigRand: return p => Ohne(Box(p, Vector2.zero, V(122, 122), 0f), Box(p, Vector2.zero, V(116, 116), 0f));
                case Form.Rund: return p => Box(p, Vector2.zero, V(122, 122), RundEcke);
                case Form.RundRand: return p => Ohne(Box(p, Vector2.zero, V(122, 122), RundEcke), Box(p, Vector2.zero, V(115, 115), RundEcke - 7f));
                case Form.Pfeil: return p => Mathf.Min(Kapsel(p, V(-34, 70), V(36, 0), 17f), Kapsel(p, V(36, 0), V(-34, -70), 17f));
                case Form.Kreuz: return p => Mathf.Min(Kapsel(p, V(-74, 74), V(74, -74), 20f), Kapsel(p, V(-74, -74), V(74, 74), 20f));
                case Form.SternRand: return p => Mathf.Abs(SternFeld(p, 5, 112f, 47f)) - 9f;
                default: return p => Kreis(p, Vector2.zero, 120f);
            }
        }

        static void Zeichnen(Color32[] px, int cx, int cy, Abstand feld)
        {
            float halb = Zelle * 0.5f;
            for (int y = 0; y < Zelle; y++)
                for (int x = 0; x < Zelle; x++)
                {
                    var p = new Vector2(x + 0.5f - halb, y + 0.5f - halb);
                    float a = Mathf.Clamp01(0.5f - feld(p));
                    // Am Rand der Zelle nichts (Mipmaps bluten sonst in die Nachbarn)
                    if (x < 2 || y < 2 || x >= Zelle - 2 || y >= Zelle - 2) a = 0f;
                    px[(cy + y) * Atlas + cx + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
        }

        // ------------------------------------------------ Muster (kachelbar)

        /// <summary>Kachelbares Muster (weiss/grau, wird eingefaerbt); Keins: null.</summary>
        public static Sprite Muster(RioNetMuster m)
        {
            if (m == RioNetMuster.Keins) return null;
            if (_muster.TryGetValue(m, out var s) && s != null) return s;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = "RioNetMuster_" + m,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float hell, a;
                    MusterPunkt(m, u, v, n, out hell, out a);
                    byte h = (byte)Mathf.RoundToInt(Mathf.Clamp01(hell) * 255f);
                    px[y * n + x] = new Color32(h, h, h, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = tex.name;
            s.hideFlags = HideFlags.DontSave;
            _muster[m] = s;
            return s;
        }

        static void MusterPunkt(RioNetMuster m, float u, float v, int n, out float hell, out float a)
        {
            const float Tau = Mathf.PI * 2f;
            float px = 1f / n;
            switch (m)
            {
                case RioNetMuster.Tarn:
                {
                    // Drei Toene aus ganzzahligen Wellen (kachelbar), weich getrennt
                    float w = Mathf.Sin(Tau * (2 * u + v)) + 0.8f * Mathf.Sin(Tau * (3 * v - u) + 1.3f)
                              + 0.6f * Mathf.Sin(Tau * (4 * u + 3 * v) + 2.1f) + 0.45f * Mathf.Sin(Tau * (5 * v + 2 * u) + 0.4f);
                    float w2 = Mathf.Sin(Tau * (3 * u - 2 * v) + 0.7f) + 0.7f * Mathf.Sin(Tau * (u + 4 * v) + 2.6f)
                               + 0.5f * Mathf.Sin(Tau * (5 * u - v) + 1.9f);
                    float k = 0.06f;
                    float t1 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-k, k, w - 0.2f));
                    float t2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-k, k, w2 - 0.55f));
                    hell = Mathf.Lerp(Mathf.Lerp(1f, 0.66f, t1), 0.38f, t2);
                    a = 1f;
                    return;
                }
                case RioNetMuster.Streifen:
                {
                    float s = Mathf.Repeat((u + v) * 8f, 1f);
                    float d = Mathf.Abs(s - 0.5f) - 0.25f;
                    a = Mathf.Clamp01(0.5f - d / (px * 8f * 1.4142f));
                    hell = 1f;
                    return;
                }
                case RioNetMuster.Punkte:
                {
                    float d1 = new Vector2(Mathf.Repeat(u * 4f, 1f) - 0.5f, Mathf.Repeat(v * 4f, 1f) - 0.5f).magnitude - 0.2f;
                    float d2 = new Vector2(Mathf.Repeat(u * 4f + 0.5f, 1f) - 0.5f, Mathf.Repeat(v * 4f + 0.5f, 1f) - 0.5f).magnitude - 0.11f;
                    float d = Mathf.Min(d1, d2);
                    a = Mathf.Clamp01(0.5f - d / (px * 4f));
                    hell = 1f;
                    return;
                }
                case RioNetMuster.Karo:
                {
                    float fx = Mathf.Repeat(u * 4f, 1f), fy = Mathf.Repeat(v * 4f, 1f);
                    float dx = (Mathf.Abs(fx - 0.5f) - 0.25f) / (px * 4f), dy = (Mathf.Abs(fy - 0.5f) - 0.25f) / (px * 4f);
                    float ax = Mathf.Clamp01(0.5f + dx), ay = Mathf.Clamp01(0.5f + dy);
                    a = Mathf.Abs(ax - ay);
                    hell = 1f;
                    return;
                }
                default:
                {
                    // Sterne: verstreute kleine Funken (feste Lagen, kachelbar)
                    a = 0f;
                    hell = 1f;
                    for (int i = 0; i < 9; i++)
                    {
                        float sx = Mathf.Repeat(i * 0.618f + 0.13f, 1f), sy = Mathf.Repeat(i * 0.383f + 0.71f, 1f);
                        var d = new Vector2(Wrap(u - sx), Wrap(v - sy)) * n;
                        float r = 5f + (i % 3) * 3f;
                        if (d.sqrMagnitude > (r * 2f + 3f) * (r * 2f + 3f)) continue;
                        float f = SternFeld(d * (120f / r / 2f), 4, 120f, 26f) * (r * 2f / 120f);
                        a = Mathf.Max(a, Mathf.Clamp01(0.5f - f));
                    }
                    return;
                }
            }
        }

        static float Wrap(float d) => d - Mathf.Round(d);

        // ------------------------------------------------ Abstandsfelder

        static Vector2 V(float x, float y) => new Vector2(x, y);

        static float Kreis(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float Ring(Vector2 p, Vector2 c, float r, float dicke) => Mathf.Abs((p - c).magnitude - r) - dicke * 0.5f;

        static float Ohne(float a, float b) => Mathf.Max(a, -b);

        static float Box(Vector2 p, Vector2 c, Vector2 halb, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - halb + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        static float Kapsel(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - r;
        }

        static float Dreieck(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(Vector2.Min(
                    new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        /// <summary>
        /// Stern mit n Zacken (Spitze oben), exakter Abstand: auf eine halbe
        /// Zacke falten, dann nur die Kante Spitze-Kerbe pruefen.
        /// </summary>
        static float SternFeld(Vector2 p, int n, float aussen, float innen)
        {
            float an = Mathf.PI / n;
            float w = Mathf.Repeat(Mathf.Atan2(p.x, p.y) + an, 2f * an) - an;
            float len = p.magnitude;
            var q = new Vector2(Mathf.Cos(w), Mathf.Abs(Mathf.Sin(w))) * len;
            var a = new Vector2(aussen, 0f);
            var ba = new Vector2(innen * Mathf.Cos(an), innen * Mathf.Sin(an)) - a;
            var qa = q - a;
            float h = Mathf.Clamp01(Vector2.Dot(qa, ba) / Vector2.Dot(ba, ba));
            float d = (qa - ba * h).magnitude;
            return ba.x * qa.y - ba.y * qa.x > 0f ? -d : d;
        }

        static float HerzFeld(Vector2 p)
        {
            p = new Vector2(Mathf.Abs(p.x), p.y + 10f);
            float a = Kreis(p, V(46, 36), 58f);
            float b = Dreieck(p, V(0, -104), V(0, 52), V(98, 6));
            return Mathf.Min(a, b);
        }

        static float FlammeFeld(Vector2 p)
        {
            // Tropfen: Kreis unten, Spitze oben, leicht geschwungen
            float kreis = Kreis(p, V(0, -46), 70f);
            var q = new Vector2(p.x + 12f * Mathf.Sin(p.y * 0.025f), p.y);
            float spitze = Dreieck(q, V(0, 118), V(-66, -30), V(66, -30));
            float d = Mathf.Min(kreis, spitze);
            // Zwei Zungen seitlich
            d = Mathf.Min(d, Dreieck(p, V(-70, 46), V(-64, -40), V(-20, -20)));
            d = Mathf.Min(d, Dreieck(p, V(78, 30), V(22, -20), V(66, -44)));
            return d;
        }

        static float NeuLadenFeld(Vector2 p)
        {
            float ring = Ring(p, Vector2.zero, 78f, 24f);
            float w = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
            // Luecke oben rechts
            if (w > 20f && w < 70f) ring = Mathf.Max(ring, 8f);
            float spitze = Dreieck(p, V(40, 92), V(98, 34), V(108, 104));
            return Mathf.Min(ring, spitze - 4f);
        }
    }
}
