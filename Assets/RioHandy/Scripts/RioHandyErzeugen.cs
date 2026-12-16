using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Rechnet die Platzhalter des Handys: Formen fuer die Oberflaeche,
    /// App-Symbole, Hintergrundbild (scharf und unscharf), Kontaktbilder
    /// und Toene. Laeuft im Editor (Tools → Rio → Handy → Alles
    /// einrichten speichert das Ergebnis als PNG und WAV) und zur Not auch
    /// im Spiel, falls die Dateien fehlen.
    ///
    /// Symbole sind Abstandsfelder in einem Raster von 128 Einheiten um die
    /// Mitte, y nach oben; jede Form ist innen negativ. Echte Grafiken
    /// koennen die PNGs unter demselben Namen ersetzen.
    /// </summary>
    public static class RioHandyErzeugen
    {
        public delegate float Form(Vector2 p);

        // ------------------------------------------------ Abstandsfelder

        static float Kreis(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float Ring(Vector2 p, Vector2 c, float r, float dicke) => Mathf.Abs((p - c).magnitude - r) - dicke * 0.5f;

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

        // ------------------------------------------------ Bilder

        /// <summary>Weisses Bild mit Alpha aus einer Form (fuer Image.color).</summary>
        public static Texture2D Glyphe(int groesse, Form form)
        {
            var tex = Neu(groesse, groesse);
            var px = new Color32[groesse * groesse];
            float einheit = 128f / groesse;
            for (int y = 0; y < groesse; y++)
                for (int x = 0; x < groesse; x++)
                {
                    var p = new Vector2((x + 0.5f - groesse * 0.5f) * einheit, (y + 0.5f - groesse * 0.5f) * einheit);
                    float a = Mathf.Clamp01(0.5f - form(p) / einheit);
                    px[y * groesse + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Abgerundetes Rechteck zum Strecken (9-Slice), Rand = radius + 2.</summary>
        public static Texture2D Rund(int groesse, float radius)
        {
            float h = groesse * 0.5f;
            var tex = Neu(groesse, groesse);
            var px = new Color32[groesse * groesse];
            for (int y = 0; y < groesse; y++)
                for (int x = 0; x < groesse; x++)
                {
                    float d = Box(new Vector2(x + 0.5f - h, y + 0.5f - h), Vector2.zero, new Vector2(h, h), radius);
                    float a = Mathf.Clamp01(0.5f - d);
                    px[y * groesse + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Nur der Rand eines abgerundeten Rechtecks (Fokusrahmen).</summary>
        public static Texture2D RundRand(int groesse, float radius, float dicke)
        {
            float h = groesse * 0.5f;
            var tex = Neu(groesse, groesse);
            var px = new Color32[groesse * groesse];
            for (int y = 0; y < groesse; y++)
                for (int x = 0; x < groesse; x++)
                {
                    float d = Box(new Vector2(x + 0.5f - h, y + 0.5f - h), Vector2.zero, new Vector2(h - 1f, h - 1f), radius);
                    d = Mathf.Abs(d + dicke * 0.5f) - dicke * 0.5f;
                    float a = Mathf.Clamp01(0.5f - d);
                    px[y * groesse + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Weicher Schatten: abgerundetes Rechteck, nach aussen ausgeblendet.</summary>
        public static Texture2D Schatten(int groesse, float radius, float weich)
        {
            float h = groesse * 0.5f;
            var tex = Neu(groesse, groesse);
            var px = new Color32[groesse * groesse];
            for (int y = 0; y < groesse; y++)
                for (int x = 0; x < groesse; x++)
                {
                    float d = Box(new Vector2(x + 0.5f - h, y + 0.5f - h), Vector2.zero,
                                  new Vector2(h - weich, h - weich), radius);
                    float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d + weich * 0.2f) / weich));
                    px[y * groesse + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Farben eines Hintergrunds: Himmel oben, Mitte, unten, Sonne, zwei Bergreihen, Strand, Sonnenstaerke.</summary>
        struct Palette
        {
            public int oben, mitte, unten, sonne, berg1, berg2, strand;
            public float schein;
        }

        /// <summary>Die Hintergruende (Namen: RioHandyVorlagen.Hintergruende), alle in Gruen und Braun.</summary>
        static readonly Palette[] Paletten =
        {
            // Abend: Nachtgruen nach Braun, tiefe Sonne
            new Palette { oben = 0x10221A, mitte = 0x2E5E3E, unten = 0x6B4A33, sonne = 0xD8C3A0, berg1 = 0x24493A, berg2 = 0x16301F, strand = 0x8C6A4A, schein = 1f },
            // Nacht: fast schwarzgruen, blasser Mond
            new Palette { oben = 0x081410, mitte = 0x16301F, unten = 0x2B2A1E, sonne = 0xC9C2A6, berg1 = 0x13271C, berg2 = 0x0B1A12, strand = 0x4A3A2A, schein = 0.45f },
            // Wald: hell und gruen, Sonne hoch im Dunst
            new Palette { oben = 0x1F3A2B, mitte = 0x5E9C62, unten = 0x9CB37A, sonne = 0xF4EAD6, berg1 = 0x3F7A4C, berg2 = 0x2E5E3E, strand = 0x7A5A40, schein = 0.8f },
            // Erde: Braun und Holz, gruene Berge
            new Palette { oben = 0x24180F, mitte = 0x5A3E2B, unten = 0x8A6242, sonne = 0xF0D9A8, berg1 = 0x2E5E3E, berg2 = 0x1F3A2B, strand = 0xB08A60, schein = 1f },
        };

        /// <summary>Hintergrund 0 (Abend).</summary>
        public static Texture2D Hintergrund(int w, int h) => Hintergrund(w, h, 0);

        /// <summary>
        /// Hintergrund: Himmel mit Verlauf, eine tief stehende Sonne, zwei
        /// Reihen Morros, unten der Strand - je nach art in anderen Farben
        /// (<see cref="Paletten"/>). Eigener Entwurf, kein Foto, keine Vorlage.
        /// </summary>
        public static Texture2D Hintergrund(int w, int h, int art)
        {
            var pal = Paletten[Mathf.Clamp(art, 0, Paletten.Length - 1)];
            var tex = Neu(w, h);
            var px = new Color32[w * h];
            var z = new System.Random(7);
            Color oben = RioHandyFarben.Hex(pal.oben), mitte = RioHandyFarben.Hex(pal.mitte);
            Color unten = RioHandyFarben.Hex(pal.unten), sonne = RioHandyFarben.Hex(pal.sonne);
            Color berg1 = RioHandyFarben.Hex(pal.berg1), berg2 = RioHandyFarben.Hex(pal.berg2);
            Color strand = RioHandyFarben.Hex(pal.strand);
            float schein = pal.schein;
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                Color himmel = v > 0.55f ? Color.Lerp(mitte, oben, Mathf.SmoothStep(0f, 1f, (v - 0.55f) / 0.45f))
                                         : Color.Lerp(unten, mitte, Mathf.SmoothStep(0f, 1f, v / 0.55f));
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    Color c = himmel;
                    // Sonne mit Schein
                    float du = (u - 0.68f) * w / h, dv = v - 0.47f;
                    float r = Mathf.Sqrt(du * du + dv * dv);
                    c = Color.Lerp(c, sonne, 0.35f * schein * Mathf.Exp(-r * r / 0.012f));
                    c = Color.Lerp(c, sonne, Mathf.Clamp01((0.045f - r) * h * 0.5f));
                    // Hintere Morros: ein runder Kegel rechts, sanfte Huegel links
                    float b1 = 0.30f + 0.05f * Mathf.Sin(u * 9f + 1f)
                             + 0.20f * Mathf.Exp(-Mathf.Pow((u - 0.80f) / 0.09f, 2f))
                             + 0.07f * Mathf.Exp(-Mathf.Pow((u - 0.25f) / 0.14f, 2f));
                    if (v < b1) c = Color.Lerp(berg1, c, Mathf.Clamp01((v - b1) * h + 0.5f));
                    // Vordere Reihe, dunkler
                    float b2 = 0.22f + 0.035f * Mathf.Sin(u * 13f + 2f)
                             + 0.09f * Mathf.Exp(-Mathf.Pow((u - 0.12f) / 0.12f, 2f))
                             + 0.05f * Mathf.Exp(-Mathf.Pow((u - 0.55f) / 0.10f, 2f));
                    if (v < b2) c = Color.Lerp(berg2, c, Mathf.Clamp01((v - b2) * h + 0.5f));
                    // Strand
                    float s = 0.085f + 0.012f * Mathf.Sin(u * 6f);
                    if (v < s) c = Color.Lerp(Color.Lerp(strand, RioHandyFarben.Sand, 0.25f * (1f - v / s)), c,
                                              Mathf.Clamp01((v - s) * h + 0.5f));
                    // Koernung gegen Streifen im Verlauf
                    float k = ((float)z.NextDouble() - 0.5f) * (2.2f / 255f);
                    c.r += k; c.g += k; c.b += k;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Verkleinert und weichgezeichnet, etwas dunkler: der Glas-Effekt.</summary>
        public static Texture2D Unscharf(Texture2D quelle, int teiler, int radius, int durchgaenge, float dunkler)
        {
            int w = quelle.width / teiler, h = quelle.height / teiler;
            var q = quelle.GetPixels32();
            var a = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color s = Color.clear;
                    for (int j = 0; j < teiler; j++)
                        for (int i = 0; i < teiler; i++)
                            s += (Color)q[(y * teiler + j) * quelle.width + x * teiler + i];
                    a[y * w + x] = s / (teiler * teiler);
                }
            var b = new Color[w * h];
            for (int d = 0; d < durchgaenge; d++)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Color s = Color.clear;
                        for (int i = -radius; i <= radius; i++) s += a[y * w + Mathf.Clamp(x + i, 0, w - 1)];
                        b[y * w + x] = s / (2 * radius + 1);
                    }
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Color s = Color.clear;
                        for (int i = -radius; i <= radius; i++) s += b[Mathf.Clamp(y + i, 0, h - 1) * w + x];
                        a[y * w + x] = s / (2 * radius + 1);
                    }
            }
            var tex = Neu(w, h);
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++)
            {
                var c = a[i] * dunkler;
                c.a = 1f;
                px[i] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        /// <summary>
        /// Kontaktbild: Kopf und Schultern auf farbigem Kreis.
        /// art: 0 kurze Haare, 1 Locken, 2 Muetze.
        /// </summary>
        public static Texture2D Portraet(int groesse, int art, Color hinten, Color haut, Color haar, Color hemd)
        {
            var tex = Neu(groesse, groesse);
            var px = new Color32[groesse * groesse];
            float einheit = 128f / groesse;
            for (int y = 0; y < groesse; y++)
                for (int x = 0; x < groesse; x++)
                {
                    var p = new Vector2((x + 0.5f - groesse * 0.5f) * einheit, (y + 0.5f - groesse * 0.5f) * einheit);
                    float aussen = Kreis(p, Vector2.zero, 63f);
                    Color c = hinten;
                    Schicht(ref c, hemd, Kreis(p, V(0, -78), 50f), einheit);
                    Schicht(ref c, Color.Lerp(haut, Color.black, 0.12f), Box(p, V(0, -14), V(9, 14), 4f), einheit);
                    if (art == 1)
                    {
                        float locken = Mathf.Min(Kreis(p, V(0, 18), 30f),
                                       Mathf.Min(Kreis(p, V(-22, 8), 14f), Kreis(p, V(22, 8), 14f)));
                        Schicht(ref c, haar, locken, einheit);
                    }
                    Schicht(ref c, haut, Kreis(p, V(0, 12), 24f), einheit);
                    if (art == 0)
                        Schicht(ref c, haar, Mathf.Max(Kreis(p, V(0, 15), 26f), 22f - p.y), einheit);
                    else if (art == 1)
                        Schicht(ref c, haar, Mathf.Max(Kreis(p, V(0, 18), 27f), 26f - p.y), einheit);
                    else
                    {
                        Schicht(ref c, haar, Mathf.Max(Kreis(p, V(0, 16), 27f), 20f - p.y), einheit);
                        Schicht(ref c, haar, Box(p, V(10, 21), V(26, 4), 3f), einheit);
                    }
                    var auge = Color.Lerp(haut, Color.black, 0.7f);
                    Schicht(ref c, auge, Mathf.Min(Kreis(p, V(-9, 10), 3f), Kreis(p, V(9, 10), 3f)), einheit);
                    c.a = Mathf.Clamp01(0.5f - aussen / einheit);
                    px[y * groesse + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        static void Schicht(ref Color c, Color farbe, float d, float einheit)
        {
            float a = Mathf.Clamp01(0.5f - d / einheit);
            c = Color.Lerp(c, farbe, a);
        }

        static Texture2D Neu(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        // ------------------------------------------------ Symbole

        /// <summary>Alle Symbole: Name und Form.</summary>
        public static readonly (string name, Form form)[] Symbole =
        {
            ("App_Kontakte", p => Mathf.Min(Kreis(p, V(0, 16), 17f),
                                  Mathf.Max(Mathf.Max(Kreis(p, V(0, -40), 34f), p.y + 10f), -40f - p.y))),
            ("App_Nachrichten", p => Ohne(Mathf.Min(Box(p, V(0, 8), V(42, 29), 15f),
                                                    Dreieck(p, V(-26, -12), V(-34, -40), V(-6, -18))),
                                          Mathf.Min(Kreis(p, V(-16, 8), 5.5f), Mathf.Min(Kreis(p, V(0, 8), 5.5f), Kreis(p, V(16, 8), 5.5f))))),
            ("App_Karte", p => Ohne(Mathf.Min(Kreis(p, V(0, 14), 26f), Dreieck(p, V(-22, 0), V(22, 0), V(0, -44))),
                                    Kreis(p, V(0, 14), 10f))),
            ("App_Kamera", p => Mathf.Min(Ohne(Mathf.Min(Box(p, V(0, -6), V(44, 28), 10f), Box(p, V(-16, 24), V(14, 8), 4f)),
                                               Kreis(p, V(4, -6), 19f)), Kreis(p, V(4, -6), 12f))),
            ("App_Einstellungen", p => Ohne(Zahnrad(p), Kreis(p, Vector2.zero, 11f))),
            // Bilderrahmen mit zwei Bergen und Sonne
            ("App_Galerie", p => Mathf.Min(Mathf.Abs(Box(p, Vector2.zero, V(42, 34), 8f)) - 4f,
                                 Mathf.Min(Mathf.Min(Dreieck(p, V(-32, -24), V(8, -24), V(-12, 6)),
                                                     Dreieck(p, V(-6, -24), V(32, -24), V(14, -2))),
                                           Kreis(p, V(18, 16), 7f)))),
            ("App_Bank", p => Mathf.Min(Mathf.Min(Dreieck(p, V(-44, 17), V(44, 17), V(0, 42)), Box(p, V(0, -32), V(44, 5), 1.5f)),
                              Mathf.Min(Mathf.Min(Box(p, V(-27, -7), V(5, 18), 1f), Box(p, V(-9, -7), V(5, 18), 1f)),
                                        Mathf.Min(Box(p, V(9, -7), V(5, 18), 1f), Box(p, V(27, -7), V(5, 18), 1f))))),
            ("Zurueck", p => Mathf.Min(Kapsel(p, V(10, 26), V(-12, 0), 6f), Kapsel(p, V(-12, 0), V(10, -26), 6f))),
            ("Home", p => Ring(p, Vector2.zero, 20f, 7f)),
            ("Zu", p => Mathf.Min(Kapsel(p, V(-26, 10), V(0, -12), 6f), Kapsel(p, V(0, -12), V(26, 10), 6f))),
            ("Handy", p => Mathf.Min(Mathf.Min(Mathf.Abs(Box(p, Vector2.zero, V(24, 42), 9f)) - 3.5f,
                                               Kapsel(p, V(-7, 32), V(7, 32), 2.5f)), Kreis(p, V(0, -32), 4f))),
            ("Akku", p => Mathf.Min(Mathf.Min(Mathf.Abs(Box(p, V(-4, 0), V(26, 14), 4f)) - 2.5f, Box(p, V(26, 0), V(3, 6), 1.5f)),
                                    Box(p, V(-11, 0), V(15, 8), 1.5f))),
            ("Netz", p => Mathf.Min(Mathf.Min(Box(p, V(-24, -14), V(5, 8), 1.5f), Box(p, V(-8, -8), V(5, 14), 1.5f)),
                                    Mathf.Min(Box(p, V(8, -2), V(5, 20), 1.5f), Box(p, V(24, 4), V(5, 26), 1.5f)))),
            ("Pfeil", p => Mathf.Min(Dreieck(p, V(0, 36), V(26, -28), V(0, -12)), Dreieck(p, V(0, 36), V(0, -12), V(-26, -28)))),
            ("Pin", p => Ohne(Mathf.Min(Kreis(p, V(0, 16), 28f), Dreieck(p, V(-24, 2), V(24, 2), V(0, -48))),
                              Kreis(p, V(0, 16), 11f))),
            ("Ausloeser", p => Mathf.Min(Ring(p, Vector2.zero, 54f, 8f), Kreis(p, Vector2.zero, 42f))),
            ("Wechseln", p => Mathf.Min(Ohne(Ring(p, Vector2.zero, 28f, 8f), Box(p, Vector2.zero, V(8, 40), 0f)),
                                        Mathf.Min(Dreieck(p, V(2, 38), V(2, 18), V(16, 28)), Dreieck(p, V(-2, -38), V(-2, -18), V(-16, -28))))),
            ("Hoerer", p => Hoerer(Drehen(p, 0f))),
            ("Auflegen", p => Hoerer(Drehen(p, 135f))),
            ("Senden", p => Ohne(Dreieck(p, V(-34, -30), V(38, 0), V(-34, 30)), Dreieck(p, V(-40, -14), V(-14, 0), V(-40, 14)))),
            ("Plus", p => Mathf.Min(Kapsel(p, V(-28, 0), V(28, 0), 6f), Kapsel(p, V(0, -28), V(0, 28), 6f))),
            ("Minus", p => Kapsel(p, V(-28, 0), V(28, 0), 6f)),
            ("Haken", p => Mathf.Min(Kapsel(p, V(-26, 2), V(-8, -18), 7f), Kapsel(p, V(-8, -18), V(28, 20), 7f))),
            ("Links", p => Mathf.Min(Kapsel(p, V(8, 24), V(-12, 0), 6f), Kapsel(p, V(-12, 0), V(8, -24), 6f))),
            ("Rechts", p => Mathf.Min(Kapsel(p, V(-8, 24), V(12, 0), 6f), Kapsel(p, V(12, 0), V(-8, -24), 6f))),
            ("Kreuz", p => Mathf.Min(Kapsel(p, V(-22, -22), V(22, 22), 6f), Kapsel(p, V(-22, 22), V(22, -22), 6f))),
            // Vollbild-Apps (Shops, Dezember): Shirt, Haus, Herz, Fadenkreuz, Schloss
            ("App_Kleidung", p => Ohne(Mathf.Min(Mathf.Min(Box(p, V(0, -10), V(24, 32), 4f), Box(p, V(0, 16), V(26, 10), 6f)),
                                                 Mathf.Min(Kapsel(p, V(-20, 18), V(-42, 2), 8f), Kapsel(p, V(20, 18), V(42, 2), 8f))),
                                       Kreis(p, V(0, 28), 9f))),
            ("App_Imoveis", p => Ohne(Mathf.Min(Box(p, V(0, -18), V(30, 24), 2f), Dreieck(p, V(-42, 4), V(42, 4), V(0, 40))),
                                      Box(p, V(0, -30), V(8, 12), 2f))),
            ("App_Escort", p => Mathf.Min(Mathf.Min(Kreis(p, V(-15, 8), 21f), Kreis(p, V(15, 8), 21f)),
                                          Dreieck(p, V(-34.5f, -1), V(34.5f, -1), V(0, -40)))),
            ("App_Armas", p => Mathf.Min(Mathf.Min(Ring(p, Vector2.zero, 28f, 7f), Kreis(p, Vector2.zero, 5f)),
                                         Mathf.Min(Mathf.Min(Kapsel(p, V(0, 16), V(0, 44), 4f), Kapsel(p, V(0, -16), V(0, -44), 4f)),
                                                   Mathf.Min(Kapsel(p, V(16, 0), V(44, 0), 4f), Kapsel(p, V(-16, 0), V(-44, 0), 4f))))),
            ("Schloss", p => Mathf.Min(Ohne(Box(p, V(0, -12), V(26, 22), 5f), Mathf.Min(Kreis(p, V(0, -6), 6f), Box(p, V(0, -18), V(2.5f, 8), 1f))),
                                       Ohne(Ring(p, V(0, 12), 16f, 7f), Box(p, V(0, -10), V(40, 22), 0f)))),
            // Handy-Erweiterung (Dezember): Hehler (Edelstein), Radio, Wetter, Wetten (Ball), Aktien (Kurve)
            ("App_Hehler", p => Mathf.Min(Mathf.Min(Dreieck(p, V(-40, 8), V(40, 8), V(0, -40)), Box(p, V(0, 19), V(22, 11), 1f)),
                                          Mathf.Min(Dreieck(p, V(-40, 8), V(-22, 8), V(-22, 30)), Dreieck(p, V(40, 8), V(22, 30), V(22, 8))))),
            ("App_Radio", p => Mathf.Min(Mathf.Min(Ohne(Box(p, V(0, -10), V(40, 26), 8f),
                                                        Mathf.Min(Kreis(p, V(-14, -10), 14f),
                                                                  Mathf.Min(Box(p, V(20, -3), V(10, 3), 1.5f), Box(p, V(20, -17), V(10, 3), 1.5f)))),
                                                   Kreis(p, V(-14, -10), 6f)),
                                         Kapsel(p, V(-22, 16), V(24, 40), 3.5f))),
            ("App_Wetter", p => Mathf.Min(Ohne(Kreis(p, V(-14, 16), 17f), Wolke(p - V(6, -10), 1f) - 6f), Wolke(p - V(6, -10), 1f))),
            ("App_Wetten", p => Ball(p)),
            // Browser RioNet (Dezember): Globus mit Laengen- und Breitenkreisen
            ("App_RioNet", p => Mathf.Min(Mathf.Min(Ring(p, Vector2.zero, 40f, 7f),
                                                    Mathf.Abs(new Vector2(p.x / 0.45f, p.y).magnitude - 40f) * 0.45f - 3f),
                                          Mathf.Min(Mathf.Max(Mathf.Abs(p.y) - 3f, Mathf.Abs(p.x) - 40f),
                                                    Mathf.Min(Mathf.Max(Mathf.Abs(p.y - 20f) - 3f, Mathf.Abs(p.x) - 34f),
                                                              Mathf.Max(Mathf.Abs(p.y + 20f) - 3f, Mathf.Abs(p.x) - 34f))))),
            ("App_Aktien", p => Mathf.Min(Mathf.Min(Mathf.Min(Kapsel(p, V(-38, -22), V(-12, 4), 5f), Kapsel(p, V(-12, 4), V(4, -8), 5f)),
                                                    Mathf.Min(Kapsel(p, V(4, -8), V(28, 18), 5f), Dreieck(p, V(40, 32), V(16, 26), V(36, 6)))),
                                          Kapsel(p, V(-40, -38), V(40, -38), 3f))),
            ("Play", p => Dreieck(p, V(-24, -36), V(-24, 36), V(38, 0))),
            ("Pause", p => Mathf.Min(Box(p, V(-16, 0), V(9, 34), 3f), Box(p, V(16, 0), V(9, 34), 3f))),
            ("Sonne", p => Sonne(p)),
            ("Mond", p => Ohne(Kreis(p, V(-4, 0), 32f), Kreis(p, V(14, 12), 27f))),
            ("Wolke", p => Wolke(p, 1.15f)),
            ("Regen", p => Mathf.Min(Wolke(p - V(0, 14), 0.9f),
                                     Mathf.Min(Mathf.Min(Kapsel(p, V(-16, -18), V(-22, -36), 4f), Kapsel(p, V(2, -18), V(-4, -36), 4f)),
                                               Kapsel(p, V(20, -18), V(14, -36), 4f)))),
        };

        /// <summary>Wolke aus drei Kreisen und flachem Boden (skala: Groesse).</summary>
        static float Wolke(Vector2 p, float skala)
        {
            p /= skala;
            float d = Mathf.Min(Mathf.Min(Kreis(p, V(-16, -2), 16f), Kreis(p, V(4, 8), 21f)),
                                Mathf.Min(Kreis(p, V(22, -4), 14f), Box(p, V(3, -10), V(33, 8), 7f)));
            return d * skala;
        }

        static float Sonne(Vector2 p)
        {
            float d = Kreis(p, Vector2.zero, 17f);
            for (int i = 0; i < 8; i++)
            {
                var q = Drehen(p, i * 45f);
                d = Mathf.Min(d, Kapsel(q, V(0, 26), V(0, 38), 4.5f));
            }
            return d;
        }

        /// <summary>Fussball: Ring, Fuenfeck in der Mitte (Kreis) und fuenf Naehte.</summary>
        static float Ball(Vector2 p)
        {
            float d = Mathf.Min(Ring(p, Vector2.zero, 36f, 6f), Kreis(p, Vector2.zero, 12f));
            for (int i = 0; i < 5; i++)
            {
                var q = Drehen(p, i * 72f);
                d = Mathf.Min(d, Kapsel(q, V(0, 12), V(0, 32), 3.5f));
            }
            return d;
        }

        static float Zahnrad(Vector2 p)
        {
            float d = Kreis(p, Vector2.zero, 30f);
            for (int i = 0; i < 8; i++)
            {
                var q = Drehen(p, -i * 45f);
                d = Mathf.Min(d, Box(q, V(0, 34), V(8, 10), 2.5f));
            }
            return d;
        }

        /// <summary>Telefonhoerer: Bogen mit zwei Muscheln, schraeg.</summary>
        static float Hoerer(Vector2 p)
        {
            p = Drehen(p, -40f);
            float r = 34f;
            float winkel = Mathf.Atan2(p.y + 8f, p.x) * Mathf.Rad2Deg;
            float bogen = Mathf.Abs((p - V(0, -8)).magnitude - r) - 7f;
            if (winkel > -20f || winkel < -160f) bogen = 1e5f;
            var a = V(0, -8) + new Vector2(Mathf.Cos(-25f * Mathf.Deg2Rad), Mathf.Sin(-25f * Mathf.Deg2Rad)) * r;
            var b = V(0, -8) + new Vector2(Mathf.Cos(-155f * Mathf.Deg2Rad), Mathf.Sin(-155f * Mathf.Deg2Rad)) * r;
            float muscheln = Mathf.Min(Box(Drehen(p - a, 65f), Vector2.zero, V(9, 15), 6f),
                                       Box(Drehen(p - b, -65f), Vector2.zero, V(9, 15), 6f));
            return Mathf.Min(bogen, muscheln);
        }

        // ------------------------------------------------ Toene

        public const int Rate = 44100;

        /// <summary>Alle Toene: Name und Laenge in Sekunden.</summary>
        public static readonly (string name, float dauer)[] Toene =
        {
            ("Oeffnen", 0.24f), ("Schliessen", 0.22f), ("Tippen", 0.05f), ("Nachricht", 0.7f),
            ("Klingelton", 2.8f), ("Waehlen", 3.0f), ("Ausloeser", 0.18f), ("Auflegen", 0.62f),
            ("Wegpunkt", 0.16f), ("Klingelton_Glocken", 2.8f), ("Klingelton_Agogo", 2.4f),
        };

        /// <summary>Die Abtastwerte eines Tons, Spitze 0,89.</summary>
        public static float[] Werte(string name)
        {
            float dauer = 0.2f;
            foreach (var t in Toene) if (t.name == name) dauer = t.dauer;
            var z = new System.Random(name.GetHashCode());
            Func<float, float> welle;
            switch (name)
            {
                case "Oeffnen": welle = t => Note(t, 0f, 784f, 0.05f) * 0.8f + Note(t, 0.07f, 1047f, 0.07f); break;
                case "Schliessen": welle = t => Note(t, 0f, 1047f, 0.05f) * 0.8f + Note(t, 0.07f, 784f, 0.07f); break;
                case "Tippen": welle = t => Sin(t, 1900f) * Mathf.Exp(-t / 0.007f) * 0.6f; break;
                case "Nachricht":
                    welle = t => Marimba(t, 0f, 1047f) + Marimba(t, 0.11f, 1568f) + Marimba(t, 0.22f, 2093f) * 0.6f; break;
                case "Klingelton":
                    {
                        float[] noten = { 659f, 784f, 988f, 784f, 1175f, 988f };
                        welle = t =>
                        {
                            float s = 0f;
                            for (int r = 0; r < 2; r++)
                                for (int i = 0; i < noten.Length; i++)
                                    s += Marimba(t, r * 1.05f + i * 0.15f, noten[i]);
                            return s;
                        };
                        break;
                    }
                case "Klingelton_Glocken":
                    {
                        // Eigene Folge, zweimal: Glocken mit unharmonischen Obertoenen
                        float[] noten = { 880f, 740f, 988f, 659f };
                        welle = t =>
                        {
                            float s = 0f;
                            for (int r = 0; r < 2; r++)
                                for (int i = 0; i < noten.Length; i++)
                                    s += Glocke(t, r * 1.4f + i * 0.3f, noten[i]);
                            return s;
                        };
                        break;
                    }
                case "Klingelton_Agogo":
                    {
                        // Samba-Rhythmus: zwei Glocken (hoch, tief) und eine Rassel dazwischen
                        float[] schlag = { 0f, 0.2f, 0.3f, 0.5f, 0.7f, 0.8f, 1.0f, 1.2f, 1.3f, 1.5f, 1.7f, 1.8f };
                        bool[] hoch = { true, false, true, false, true, true, true, false, true, false, true, true };
                        welle = t =>
                        {
                            float s = 0f;
                            for (int i = 0; i < schlag.Length; i++)
                            {
                                float a = t - schlag[i];
                                if (a < 0f || a > 0.25f) continue;
                                float f = hoch[i] ? 1180f : 885f;
                                s += (Sin(a, f) + 0.45f * Sin(a, f * 2.61f)) * Mathf.Exp(-a / 0.06f) * Mathf.Clamp01(a / 0.002f);
                            }
                            float viertel = t % 0.1f;
                            float n = (float)(z.NextDouble() * 2.0 - 1.0);
                            s += n * 0.18f * Mathf.Exp(-viertel / 0.018f) * (t < 2.0f ? 1f : 0f);
                            return s;
                        };
                        break;
                    }
                case "Waehlen":
                    welle = t => t < 1.0f ? (Sin(t, 425f) + 0.2f * Sin(t, 850f)) * Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((1f - t) / 0.03f) * 0.5f : 0f;
                    break;
                case "Ausloeser":
                    welle = t =>
                    {
                        float n = (float)(z.NextDouble() * 2.0 - 1.0);
                        return n * Mathf.Exp(-t / 0.012f) * 0.8f + (t > 0.07f ? n * Mathf.Exp(-(t - 0.07f) / 0.01f) * 0.6f : 0f)
                             + Sin(t, 2600f) * Mathf.Exp(-t / 0.004f) * 0.4f;
                    };
                    break;
                case "Auflegen":
                    welle = t =>
                    {
                        float s = 0f;
                        for (int i = 0; i < 3; i++)
                        {
                            float a = t - i * 0.2f;
                            if (a >= 0f && a < 0.12f) s += Sin(a, 480f) * Mathf.Clamp01(a / 0.01f) * Mathf.Clamp01((0.12f - a) / 0.02f);
                        }
                        return s * 0.5f;
                    };
                    break;
                case "Wegpunkt":
                    welle = t => Sin(t, Mathf.Lerp(600f, 950f, t / 0.16f)) * Mathf.Exp(-t / 0.05f) * Mathf.Clamp01(t / 0.004f);
                    break;
                default: welle = t => 0f; break;
            }

            int n = Mathf.CeilToInt(dauer * Rate);
            var werte = new float[n];
            float spitze = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float a = welle(t) * Mathf.Clamp01(i / 30f) * Mathf.Clamp01((n - i) / 200f);
                werte[i] = a;
                spitze = Mathf.Max(spitze, Mathf.Abs(a));
            }
            float f = 0.89f / spitze;
            if (name == "Tippen") f *= 0.5f;
            for (int i = 0; i < n; i++) werte[i] *= f;
            return werte;
        }

        public static AudioClip Klang(string name)
        {
            var w = Werte(name);
            var clip = AudioClip.Create(name, w.Length, 1, Rate, false);
            clip.SetData(w, 0);
            return clip;
        }

        static float Sin(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t);

        static float Note(float t, float ab, float hz, float tau)
        {
            float a = t - ab;
            if (a < 0f) return 0f;
            return (Sin(a, hz) + 0.25f * Sin(a, hz * 2f)) * Mathf.Exp(-a / tau) * Mathf.Clamp01(a / 0.004f);
        }

        static float Marimba(float t, float ab, float hz)
        {
            float a = t - ab;
            if (a < 0f) return 0f;
            return (Sin(a, hz) * Mathf.Exp(-a / 0.22f) + 0.35f * Sin(a, hz * 4f) * Mathf.Exp(-a / 0.03f))
                   * Mathf.Clamp01(a / 0.003f);
        }

        /// <summary>Glockenschlag: Grundton mit unharmonischen Obertoenen, langer Nachklang.</summary>
        static float Glocke(float t, float ab, float hz)
        {
            float a = t - ab;
            if (a < 0f) return 0f;
            return (Sin(a, hz) * Mathf.Exp(-a / 0.55f) + 0.5f * Sin(a, hz * 2.76f) * Mathf.Exp(-a / 0.25f)
                    + 0.25f * Sin(a, hz * 5.4f) * Mathf.Exp(-a / 0.08f))
                   * Mathf.Clamp01(a / 0.002f);
        }
    }
}
