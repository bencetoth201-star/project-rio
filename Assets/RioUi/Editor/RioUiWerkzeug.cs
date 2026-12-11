using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Rio.Ui
{
    /// <summary>
    /// Tools → Rio → UI einrichten:
    ///
    /// 1. Schriften: aus den TTFs in Assets/RioUi/Schriften (Barlow, Barlow
    ///    Condensed - Google Fonts, SIL Open Font License, siehe
    ///    OFL-Barlow.txt) je ein TextMeshPro-SDF-Font-Asset (dynamisch,
    ///    Deutsch und Sonderzeichen vorbelegt).
    /// 2. Theme: Assets/RioUi/Resources/RioUiThema.asset anlegen bzw. die
    ///    Schriften eintragen (Farben und Masse bleiben, wie sie sind).
    /// 3. Icons: UI-Bilder mit harter Alpha-Kante (Treppen, "verpixelt")
    ///    werden ueber ein Abstandsfeld in doppelter Aufloesung mit weicher
    ///    Kante neu gerechnet - gleiche Datei, gleiche GUID, alle Verweise
    ///    bleiben. Bilder mit schon weicher Kante (z. B. die Faust) bleiben.
    /// 4. Import aller UI-Bilder: Sprite, Mipmaps, Trilinear, Kompression
    ///    hohe Qualitaet, Max-Groesse passend.
    ///
    /// Mehrfach ausfuehrbar; schon geschaerfte Icons erkennt es an der
    /// weichen Kante und laesst sie in Ruhe.
    /// </summary>
    public static class RioUiWerkzeug
    {
        const string Schriften = "Assets/RioUi/Schriften";
        const string ThemaPfad = "Assets/RioUi/Resources/RioUiThema.asset";

        /// <summary>Ordner mit UI-Bildern (Icons, Knoepfe, HUD).</summary>
        static readonly string[] UiOrdner =
        {
            "Assets/RioWaffenrad/Icons", "Assets/RioKampf/Bilder", "Assets/RioHandy/Bilder/Symbole",
            "Assets/RioHandy/Bilder/Formen",
        };

        const string Zeichen =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~"
            + "ÄÖÜäöüßÀÁÂÃÇÉÊÍÓÔÕÚàáâãçéêíóôõú°·–—…→←↑↓×€£«»„“”‘’•½";

        [MenuItem("Tools/Rio/UI einrichten", priority = 60)]
        public static void Einrichten()
        {
            var bericht = new List<string>();
            var titel = Schrift("BarlowCondensed-Bold", bericht);
            var text = Schrift("Barlow-SemiBold", bericht);
            var zahl = Schrift("BarlowCondensed-SemiBold", bericht);
            Schrift("Barlow-Medium", bericht);

            var thema = AssetDatabase.LoadAssetAtPath<RioUiThema>(ThemaPfad);
            if (thema == null)
            {
                thema = ScriptableObject.CreateInstance<RioUiThema>();
                AssetDatabase.CreateAsset(thema, ThemaPfad);
                bericht.Add("Theme angelegt: " + ThemaPfad);
            }
            if (thema.titel == null) thema.titel = titel;
            if (thema.text == null) thema.text = text;
            if (thema.zahl == null) thema.zahl = zahl;
            EditorUtility.SetDirty(thema);

            int geschaerft = 0, eingestellt = 0;
            foreach (var ordner in UiOrdner)
            {
                if (!AssetDatabase.IsValidFolder(ordner)) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ordner }))
                {
                    string pfad = AssetDatabase.GUIDToAssetPath(guid);
                    if (!pfad.EndsWith(".png")) continue;
                    if (Schaerfen(pfad, bericht)) geschaerft++;
                    if (Importieren(pfad)) eingestellt++;
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            bericht.Add("Icons geschaerft: " + geschaerft + ", Import eingestellt: " + eingestellt);
            Debug.Log("[Rio] UI eingerichtet:\n" + string.Join("\n", bericht));
        }

        // ------------------------------------------------ Schriften

        static TMP_FontAsset Schrift(string name, List<string> bericht)
        {
            string ziel = Schriften + "/" + name + " SDF.asset";
            var da = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ziel);
            if (da != null) return da;
            var font = AssetDatabase.LoadAssetAtPath<Font>(Schriften + "/" + name + ".ttf");
            if (font == null)
            {
                bericht.Add("FEHLT: " + Schriften + "/" + name + ".ttf");
                return null;
            }
            // 90 pt, 9 px Rand: scharf von 14 bis 120 pt; dynamisch fuer seltene Zeichen
            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                                                   AtlasPopulationMode.Dynamic, true);
            fa.name = name + " SDF";
            AssetDatabase.CreateAsset(fa, ziel);
            fa.atlasTextures[0].name = name + " SDF Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = name + " SDF Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.TryAddCharacters(Zeichen, out string fehlt);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            bericht.Add("Schrift angelegt: " + ziel + (string.IsNullOrEmpty(fehlt) ? "" : " (ohne: " + fehlt + ")"));
            return fa;
        }

        // ------------------------------------------------ Icons

        /// <summary>
        /// Harte Kante (fast kein halbdurchsichtiges Pixel am Rand) und
        /// kleiner als 512 px: in doppelter Groesse mit weicher Kante neu.
        /// </summary>
        static bool Schaerfen(string pfad, List<string> bericht)
        {
            var quelle = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!quelle.LoadImage(File.ReadAllBytes(pfad))) return false;
            int w = quelle.width, h = quelle.height;
            if (Mathf.Max(w, h) >= 512) return false;
            var px = quelle.GetPixels32();
            int voll = 0, halb = 0;
            foreach (var p in px)
            {
                if (p.a > 245) voll++;
                else if (p.a > 10) halb++;
            }
            // Weiche Bilder (Verlaeufe, Schatten) und schon glatte Kanten nicht anfassen
            if (voll == 0 || halb > voll * 0.05f) return false;

            // Kontur glaetten: Maske leicht weichzeichnen, dann in doppelter
            // Aufloesung an der 0,5-Linie mit 1 px weicher Kante schneiden. Die
            // Steigung des weichen Feldes macht daraus einen Abstand - Treppen
            // werden zu glatten Linien, Ecken bleiben fast scharf.
            const int f = 2;
            var maske = new float[w * h];
            for (int i = 0; i < maske.Length; i++) maske[i] = px[i].a > 127 ? 1f : 0f;
            var weich = Weichzeichnen(maske, w, h);
            Abstandsfeld(px, w, h, out var farbeVon);
            var neu = new Color32[w * f * h * f];
            for (int y = 0; y < h * f; y++)
                for (int x = 0; x < w * f; x++)
                {
                    float u = (x + 0.5f) / f - 0.5f, v = (y + 0.5f) / f - 0.5f;
                    float s0 = Bilinear(weich, w, h, u, v);
                    float gx = Bilinear(weich, w, h, u + 0.5f, v) - Bilinear(weich, w, h, u - 0.5f, v);
                    float gy = Bilinear(weich, w, h, u, v + 0.5f) - Bilinear(weich, w, h, u, v - 0.5f);
                    float steig = Mathf.Max(0.05f, Mathf.Sqrt(gx * gx + gy * gy));
                    float d = (0.5f - s0) / steig * f;   // Abstand zur Kontur in Ziel-Pixeln
                    float a = Mathf.Clamp01(0.5f - d);
                    var c = Farbe(px, farbeVon, w, h, u, v);
                    neu[y * w * f + x] = new Color32(c.r, c.g, c.b, (byte)(a * 255f));
                }
            var tex = new Texture2D(w * f, h * f, TextureFormat.RGBA32, false);
            tex.SetPixels32(neu);
            tex.Apply();
            File.WriteAllBytes(pfad, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(quelle);
            AssetDatabase.ImportAsset(pfad);
            // 9-Slice-Raender und Pixel je Einheit mitwachsen lassen: gleiche Groesse im UI
            if (AssetImporter.GetAtPath(pfad) is TextureImporter imp)
            {
                if (imp.spriteBorder != Vector4.zero) imp.spriteBorder *= f;
                imp.spritePixelsPerUnit *= f;
                imp.SaveAndReimport();
            }
            bericht.Add("geschaerft: " + pfad + " " + w + "x" + h + " -> " + (w * f) + "x" + (h * f));
            return true;
        }

        /// <summary>
        /// Vorzeichenbehaftetes Abstandsfeld (Pixel, innen negativ) aus der
        /// Alpha-Maske, zwei Durchlaeufe (8SSEDT). farbeVon: je Pixel das
        /// naechste deckende Pixel (fuer die Farbe der weichen Kante).
        /// </summary>
        static float[] Abstandsfeld(Color32[] px, int w, int h, out int[] farbeVon)
        {
            var innen = new bool[w * h];
            for (int i = 0; i < innen.Length; i++) innen[i] = px[i].a > 127;
            var zuAussen = Naechste(innen, w, h, false);   // je Pixel: naechstes aeusseres
            var zuInnen = Naechste(innen, w, h, true);     // je Pixel: naechstes inneres
            var feld = new float[w * h];
            farbeVon = new int[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (innen[i])
                    {
                        int j = zuAussen[i];
                        float d = j < 0 ? 999f : Vector2.Distance(new Vector2(x, y), new Vector2(j % w, j / w));
                        feld[i] = -(d - 0.5f);
                        farbeVon[i] = i;
                    }
                    else
                    {
                        int j = zuInnen[i];
                        float d = j < 0 ? 999f : Vector2.Distance(new Vector2(x, y), new Vector2(j % w, j / w));
                        feld[i] = d - 0.5f;
                        farbeVon[i] = j < 0 ? i : j;
                    }
                }
            return feld;
        }

        /// <summary>Je Pixel der Index des naechsten Pixels mit innen == ziel (Dead Reckoning).</summary>
        static int[] Naechste(bool[] innen, int w, int h, bool ziel)
        {
            var naechst = new int[w * h];
            var dist = new float[w * h];
            for (int i = 0; i < naechst.Length; i++)
            {
                naechst[i] = innen[i] == ziel ? i : -1;
                dist[i] = innen[i] == ziel ? 0f : float.MaxValue;
            }
            void Pruefe(int x, int y, int dx, int dy)
            {
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) return;
                int n = naechst[ny * w + nx];
                if (n < 0) return;
                float ddx = n % w - x, ddy = n / w - y;
                float d = ddx * ddx + ddy * ddy;
                int i = y * w + x;
                if (d < dist[i])
                {
                    dist[i] = d;
                    naechst[i] = n;
                }
            }
            for (int runde = 0; runde < 2; runde++)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Pruefe(x, y, -1, 0); Pruefe(x, y, 0, -1); Pruefe(x, y, -1, -1); Pruefe(x, y, 1, -1);
                    }
                for (int y = h - 1; y >= 0; y--)
                    for (int x = w - 1; x >= 0; x--)
                    {
                        Pruefe(x, y, 1, 0); Pruefe(x, y, 0, 1); Pruefe(x, y, 1, 1); Pruefe(x, y, -1, 1);
                    }
            }
            return naechst;
        }

        /// <summary>Gauss 5 x 5 (Sigma 0,85 px): rundet Treppenstufen, laesst Formen stehen.</summary>
        static float[] Weichzeichnen(float[] m, int w, int h)
        {
            var k = new float[5];
            float summe = 0f;
            for (int i = 0; i < 5; i++) { k[i] = Mathf.Exp(-(i - 2) * (i - 2) / (2f * 0.85f * 0.85f)); summe += k[i]; }
            for (int i = 0; i < 5; i++) k[i] /= summe;
            var a = new float[w * h];
            var b = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = 0f;
                    for (int i = -2; i <= 2; i++) v += k[i + 2] * m[y * w + Mathf.Clamp(x + i, 0, w - 1)];
                    a[y * w + x] = v;
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = 0f;
                    for (int i = -2; i <= 2; i++) v += k[i + 2] * a[Mathf.Clamp(y + i, 0, h - 1) * w + x];
                    b[y * w + x] = v;
                }
            return b;
        }

        /// <summary>Farbe: bilinear aus den deckenden Nachbarn, am Rand die des naechsten deckenden Pixels.</summary>
        static Color32 Farbe(Color32[] px, int[] farbeVon, int w, int h, float u, float v)
        {
            u = Mathf.Clamp(u, 0f, w - 1f);
            v = Mathf.Clamp(v, 0f, h - 1f);
            int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
            int x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
            float tx = u - x0, ty = v - y0;
            Vector4 summe = Vector4.zero;
            float gewicht = 0f;
            void Dazu(int x, int y, float g)
            {
                var c = px[y * w + x];
                if (c.a < 128 || g <= 0f) return;
                summe += new Vector4(c.r, c.g, c.b, 0f) * g;
                gewicht += g;
            }
            Dazu(x0, y0, (1f - tx) * (1f - ty));
            Dazu(x1, y0, tx * (1f - ty));
            Dazu(x0, y1, (1f - tx) * ty);
            Dazu(x1, y1, tx * ty);
            if (gewicht <= 0f) return px[farbeVon[Mathf.RoundToInt(v) * w + Mathf.RoundToInt(u)]];
            summe /= gewicht;
            return new Color32((byte)summe.x, (byte)summe.y, (byte)summe.z, 255);
        }

        static float Bilinear(float[] f, int w, int h, float u, float v)
        {
            u = Mathf.Clamp(u, 0f, w - 1f);
            v = Mathf.Clamp(v, 0f, h - 1f);
            int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
            int x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
            float tx = u - x0, ty = v - y0;
            float a = Mathf.Lerp(f[y0 * w + x0], f[y0 * w + x1], tx);
            float b = Mathf.Lerp(f[y1 * w + x0], f[y1 * w + x1], tx);
            return Mathf.Lerp(a, b, ty);
        }

        /// <summary>Sprite, Mipmaps, Trilinear, hohe Qualitaet. true, wenn etwas geaendert wurde.</summary>
        static bool Importieren(string pfad)
        {
            var imp = AssetImporter.GetAtPath(pfad) as TextureImporter;
            if (imp == null) return false;
            bool vorher = imp.textureType == TextureImporterType.Sprite && imp.mipmapEnabled
                          && imp.filterMode == FilterMode.Trilinear
                          && imp.textureCompression == TextureImporterCompression.CompressedHQ
                          && imp.alphaIsTransparency;
            if (vorher) return false;
            imp.textureType = TextureImporterType.Sprite;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.alphaIsTransparency = true;
            imp.maxTextureSize = Mathf.Max(imp.maxTextureSize, 1024);
            imp.SaveAndReimport();
            return true;
        }
    }
}
