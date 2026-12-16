using System.Collections.Generic;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Gerechnete Platzhalterbilder fuer die Vollbild-Apps: Verlauf in der
    /// Farbe des Artikels, feine Schraegstreifen (sieht man sofort: kein
    /// echtes Foto) und eine helle Form je Art (Shirt, Hose, Schuh, Kappe,
    /// Haus, Person, Waffe, Munition, Weste). Dazu die Anprobe-Figur fuer
    /// Kleidung. Die Apps legen zusaetzlich das Schild PLATZHALTER darueber.
    ///
    /// Einmal je Form und Farbe gerechnet (mit Mipmaps, also scharf beim
    /// Verkleinern) und geteilt. Fuer die Karten reicht 320x240; die
    /// Detailseite zeigt das Bild gross und bekommt die doppelte Aufloesung
    /// (davon nur die letzten paar im Speicher). Echte Bilder kommen ins Feld
    /// „bild" des Artikels.
    /// </summary>
    public static class RioShopBilder
    {
        const int Breite = 320, Hoehe = 240;
        // Anprobe im selben 4:3 wie die Produktbilder (Rahmen der Detailseite), Figur mittig
        const int FigurBreite = 320, FigurHoehe = 240;
        const int GrossMax = 6;

        static readonly Dictionary<long, Sprite> _bilder = new Dictionary<long, Sprite>();
        static readonly Dictionary<long, Sprite> _gross = new Dictionary<long, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _bilder.Clear();
            _gross.Clear();
        }

        static readonly Color Zeichen = new Color(0.957f, 0.918f, 0.839f, 1f);

        /// <summary>Platzhalter fuer diesen Artikel (Form und Farbe aus dem Artikel).</summary>
        public static Sprite Platzhalter(RioShopArtikel a, bool gross = false) =>
            a == null ? Platzhalter(RioPlatzhalterForm.Kiste, Color.gray, gross) : Platzhalter(a.PlatzhalterForm, a.farbe, gross);

        public static Sprite Platzhalter(RioPlatzhalterForm form, Color farbe, bool gross = false)
        {
            long schluessel = ((long)(int)form << 32) | (uint)Packen(farbe);
            var ablage = gross ? _gross : _bilder;
            if (ablage.TryGetValue(schluessel, out var s) && s != null) return s;

            int skala = gross ? 2 : 1;
            // Sehr dunkle Farben (schwarze Lederjacke) aufhellen, sonst sieht man die Form nicht
            float hell = Mathf.Max(farbe.r, Mathf.Max(farbe.g, farbe.b));
            if (hell < 0.3f) farbe = Color.Lerp(farbe, new Color(0.45f, 0.42f, 0.38f), 0.6f);
            int Breite = RioShopBilder.Breite * skala, Hoehe = RioShopBilder.Hoehe * skala;
            var tex = Neu("Platzhalter_" + form, Breite, Hoehe);
            var px = new Color32[Breite * Hoehe];
            float einheit = 128f / Hoehe;
            Color unten = Dunkler(farbe, 0.38f), oben = Dunkler(farbe, 0.78f), streifen = Dunkler(farbe, 0.22f);
            for (int y = 0; y < Hoehe; y++)
                for (int x = 0; x < Breite; x++)
                {
                    var p = new Vector2((x + 0.5f - Breite * 0.5f) * einheit, (y + 0.5f - Hoehe * 0.5f) * einheit);
                    var c = Color.Lerp(unten, oben, y / (Hoehe - 1f));
                    // Weiche Schraegstreifen: ein Platzhalter soll nie wie ein fertiges Bild aussehen
                    float welle = Mathf.SmoothStep(0f, 1f, 0.5f + 0.5f * Mathf.Sin((x + y) * Mathf.PI / (16f * skala)));
                    c = Color.Lerp(c, streifen, 0.16f * welle);
                    float d = Form(form, p);
                    // Schatten der Form, leicht nach rechts unten
                    float sd = Form(form, p - new Vector2(1.6f, -2.2f));
                    c = Color.Lerp(c, Color.black, 0.28f * Mathf.Clamp01(0.5f - sd / (einheit * 3f)));
                    c = Color.Lerp(c, Zeichen, 0.94f * Mathf.Clamp01(0.5f - d / einheit));
                    c.a = 1f;
                    px[y * Breite + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            s = Sprite.Create(tex, new Rect(0, 0, Breite, Hoehe), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = tex.name;
            if (gross) GrossAblegen(schluessel, s);
            else _bilder[schluessel] = s;
            return s;
        }

        /// <summary>Grosse Bilder: nur die letzten paar behalten (Speicher auf dem Handy).</summary>
        static void GrossAblegen(long schluessel, Sprite s)
        {
            if (_gross.Count >= GrossMax)
            {
                foreach (var alt in _gross.Values)
                    if (alt != null)
                    {
                        Object.Destroy(alt.texture);
                        Object.Destroy(alt);
                    }
                _gross.Clear();
            }
            _gross[schluessel] = s;
        }

        /// <summary>
        /// Anprobe-Platzhalter: eine schlichte Figur, der Platz (0 Oberteil,
        /// 1 Hose, 2 Schuhe, 3 Accessoire) in der Farbe des Stuecks.
        /// </summary>
        public static Sprite Anprobe(int platz, Color farbe)
        {
            long schluessel = (1L << 40) | ((long)platz << 33) | (uint)Packen(farbe);
            if (_gross.TryGetValue(schluessel, out var s) && s != null) return s;

            // Nur auf der Detailseite (gross): doppelte Aufloesung
            int FigurBreite = RioShopBilder.FigurBreite * 2, FigurHoehe = RioShopBilder.FigurHoehe * 2;
            var tex = Neu("Anprobe_" + platz, FigurBreite, FigurHoehe);
            var px = new Color32[FigurBreite * FigurHoehe];
            float einheit = 128f / FigurHoehe;
            var grundOben = new Color(0.16f, 0.29f, 0.21f);
            var grundUnten = new Color(0.07f, 0.13f, 0.1f);
            var koerper = new Color(0.62f, 0.58f, 0.52f);
            var stoff = farbe;
            stoff.a = 1f;
            for (int y = 0; y < FigurHoehe; y++)
                for (int x = 0; x < FigurBreite; x++)
                {
                    var p = new Vector2((x + 0.5f - FigurBreite * 0.5f) * einheit, (y + 0.5f - FigurHoehe * 0.5f) * einheit);
                    var c = Color.Lerp(grundUnten, grundOben, y / (FigurHoehe - 1f));
                    // Boden-Schatten
                    float boden = new Vector2(p.x / 26f, (p.y + 55f) / 4f).magnitude;
                    c = Color.Lerp(c, Color.black, 0.35f * Mathf.Clamp01(1f - boden));
                    for (int i = 0; i < Reihenfolge.Length; i++)
                    {
                        int teil = Reihenfolge[i];
                        // Die Kappe gibt es nur, wenn ein Accessoire anprobiert wird
                        if (teil == 3 && platz != 3) continue;
                        float d = FigurTeil(teil, p);
                        float a = Mathf.Clamp01(0.5f - d / einheit);
                        if (a <= 0f) continue;
                        bool angezogen = teil == platz || (teil == 4 && platz == 0);
                        c = Color.Lerp(c, angezogen ? stoff : koerper, a);
                    }
                    c.a = 1f;
                    px[y * FigurBreite + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            s = Sprite.Create(tex, new Rect(0, 0, FigurBreite, FigurHoehe), new Vector2(0.5f, 0.5f), 100f, 0,
                              SpriteMeshType.FullRect);
            s.name = tex.name;
            GrossAblegen(schluessel, s);
            return s;
        }

        // ------------------------------------------------ Formen (Abstandsfelder, innen negativ)

        static float Form(RioPlatzhalterForm form, Vector2 p)
        {
            switch (form)
            {
                case RioPlatzhalterForm.Oberteil:
                {
                    float rumpf = Box(p, V(0, -12), V(25, 34), 5f);
                    float schultern = Box(p, V(0, 17), V(27, 9), 7f);
                    float aermel = Mathf.Min(Kapsel(p, V(-20, 18), V(-44, 0), 9f), Kapsel(p, V(20, 18), V(44, 0), 9f));
                    return Ohne(Mathf.Min(Mathf.Min(rumpf, schultern), aermel), Kreis(p, V(0, 28), 10f));
                }
                case RioPlatzhalterForm.Hose:
                {
                    float bund = Box(p, V(0, 38), V(25, 6), 2f);
                    float huefte = Box(p, V(0, 24), V(25, 12), 3f);
                    float beine = Mathf.Min(Box(p, V(-13, -6), V(12, 40), 3f), Box(p, V(13, -6), V(12, 40), 3f));
                    return Mathf.Min(Mathf.Min(bund, huefte), beine);
                }
                case RioPlatzhalterForm.Schuh:
                {
                    float sohle = Box(p, V(6, -22), V(46, 6), 5f);
                    float schaft = Box(p, V(-16, -4), V(24, 16), 9f);
                    float spitze = Box(p, V(22, -12), V(24, 9), 9f);
                    return Ohne(Mathf.Min(sohle, Mathf.Min(schaft, spitze)), Kreis(p, V(-14, 13), 7f));
                }
                case RioPlatzhalterForm.Accessoire:
                {
                    float kuppel = Mathf.Max(Kreis(p, V(-6, -8), 32f), -8f - p.y);
                    float schirm = Kapsel(p, V(12, -10), V(50, -14), 6f);
                    return Mathf.Min(Mathf.Min(kuppel, schirm), Kreis(p, V(-6, 26), 4.5f));
                }
                case RioPlatzhalterForm.Haus:
                {
                    float koerper = Box(p, V(0, -18), V(34, 26), 2f);
                    float dach = Dreieck(p, V(-46, 6), V(46, 6), V(0, 44));
                    float kamin = Box(p, V(22, 32), V(5, 10), 1f);
                    float tuer = Box(p, V(0, -32), V(8, 13), 2f);
                    float fenster = Mathf.Min(Box(p, V(-19, -10), V(7, 7), 1.5f), Box(p, V(19, -10), V(7, 7), 1.5f));
                    return Ohne(Mathf.Min(Mathf.Min(koerper, dach), kamin), Mathf.Min(tuer, fenster));
                }
                case RioPlatzhalterForm.Person:
                {
                    float kopf = Kreis(p, V(0, 20), 18f);
                    float oberkoerper = Box(p, V(0, -38), V(36, 24), 20f);
                    return Mathf.Min(kopf, oberkoerper);
                }
                case RioPlatzhalterForm.Waffe:
                {
                    float schlitten = Box(p, V(6, 14), V(40, 9), 2f);
                    float griff = Box(Drehen(p - V(-22, -14), -16f), Vector2.zero, V(10, 22), 3f);
                    float buegel = Ohne(Box(p, V(2, -2), V(12, 9), 6f), Box(p, V(2, -2), V(7, 5), 3f));
                    return Mathf.Min(Mathf.Min(schlitten, griff), buegel);
                }
                case RioPlatzhalterForm.Smg:
                {
                    float koerper = Box(p, V(2, 12), V(38, 10), 2.5f);
                    float lauf = Box(p, V(46, 15), V(9, 3), 1f);
                    float griff = Box(Drehen(p - V(-16, -12), -12f), Vector2.zero, V(8, 16), 3f);
                    float magazin = Box(Drehen(p - V(12, -18), 6f), Vector2.zero, V(6, 20), 2f);
                    float schaft = Box(p, V(-44, 14), V(10, 4), 1.5f);
                    return Mathf.Min(Mathf.Min(Mathf.Min(koerper, lauf), Mathf.Min(griff, magazin)), schaft);
                }
                case RioPlatzhalterForm.Gewehr:
                {
                    float koerper = Box(p, V(-2, 6), V(30, 9), 2.5f);
                    float lauf = Box(p, V(46, 9), V(22, 2.6f), 1f);
                    float schaft = Ohne(Box(Drehen(p - V(-50, 0), 8f), Vector2.zero, V(20, 10), 3f),
                                        Box(Drehen(p - V(-50, 0), 8f), V(4, 0), V(9, 3), 1.5f));
                    float griff = Box(Drehen(p - V(-12, -14), -14f), Vector2.zero, V(6, 12), 2.5f);
                    float magazin = Box(Drehen(p - V(10, -16), 12f), Vector2.zero, V(6, 14), 2f);
                    float visier = Box(p, V(6, 18), V(12, 3), 1f);
                    return Mathf.Min(Mathf.Min(Mathf.Min(koerper, lauf), Mathf.Min(schaft, griff)), Mathf.Min(magazin, visier));
                }
                case RioPlatzhalterForm.Munition:
                {
                    float d = 1e5f;
                    for (int i = -1; i <= 1; i++)
                    {
                        float x = i * 22f;
                        d = Mathf.Min(d, Box(p, V(x, -14), V(8, 20), 1.5f));
                        d = Mathf.Min(d, Mathf.Min(Kreis(p, V(x, 12), 8f), Box(p, V(x, 8), V(8, 4), 0f)));
                    }
                    return d;
                }
                case RioPlatzhalterForm.Weste:
                {
                    float rumpf = Box(p, V(0, -6), V(30, 38), 8f);
                    float loecher = Mathf.Min(Kreis(p, V(-36, 20), 15f), Kreis(p, V(36, 20), 15f));
                    float hals = Dreieck(p, V(-13, 34), V(13, 34), V(0, 12));
                    float naht = Box(p, V(0, -12), V(1.5f, 26), 0f);
                    return Ohne(rumpf, Mathf.Min(Mathf.Min(loecher, hals), naht));
                }
                default:
                    return Ohne(Box(p, Vector2.zero, V(34, 30), 4f), Box(p, V(0, 10), V(34, 2), 0f));
            }
        }

        /// <summary>Zeichenreihenfolge der Figur: Kopf, Rumpf, Arme, Beine, Fuesse, Kappe (ueber dem Kopf).</summary>
        static readonly int[] Reihenfolge = { 5, 0, 4, 1, 2, 3 };

        /// <summary>Teile der Anprobe-Figur: 0 Rumpf, 1 Beine, 2 Fuesse, 3 Kappe, 4 Arme (zum Oberteil), 5 Kopf.</summary>
        static float FigurTeil(int teil, Vector2 p)
        {
            switch (teil)
            {
                case 0: return Box(p, V(0, 12), V(15, 21), 6f);
                case 1: return Mathf.Min(Box(p, V(0, -12), V(14, 6), 3f),
                                         Mathf.Min(Box(p, V(-7, -32), V(6, 20), 3f), Box(p, V(7, -32), V(6, 20), 3f)));
                case 2: return Mathf.Min(Box(p, V(-9, -54), V(8, 4), 3f), Box(p, V(9, -54), V(8, 4), 3f));
                case 3: return Mathf.Min(Mathf.Max(Kreis(p, V(0, 47), 12.5f), 45f - p.y), Kapsel(p, V(4, 45), V(19, 44), 2.5f));
                case 4: return Mathf.Min(Kapsel(p, V(-17, 28), V(-23, -6), 5f), Kapsel(p, V(17, 28), V(23, -6), 5f));
                default: return Mathf.Min(Kreis(p, V(0, 44), 11f), Box(p, V(0, 34), V(4, 4), 1f));
            }
        }

        // ------------------------------------------------ Abstandsfelder

        static float Kreis(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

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

        static Vector2 Drehen(Vector2 p, float grad)
        {
            float r = grad * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
        }

        static float Ohne(float a, float b) => Mathf.Max(a, -b);

        static Vector2 V(float x, float y) => new Vector2(x, y);

        // ------------------------------------------------ Hilfen

        static Texture2D Neu(string name, int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2,
            };

        static Color Dunkler(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, 1f);

        static int Packen(Color c)
        {
            Color32 k = c;
            return (k.r << 24) | (k.g << 16) | (k.b << 8) | k.a;
        }
    }
}
