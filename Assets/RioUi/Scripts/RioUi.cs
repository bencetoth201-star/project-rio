using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Ui
{
    /// <summary>Welche Schrift aus dem Theme.</summary>
    public enum RioSchrift { Titel, Text, Zahl }

    /// <summary>Ein Knopf aus <see cref="RioUi.Knopf"/>: Flaeche, Glanz, Icon, Text.</summary>
    public class RioKnopf
    {
        public RectTransform rt;
        public Image bild, glanz, icon;
        public TextMeshProUGUI text;
        public Color farbe;
        public bool an = true;
        public System.Action klick;

        /// <summary>Textfarbe nach der Flaeche (schwarz/weiss), gesetzt von <see cref="RioUiStil"/>.</summary>
        public bool kontrast;

        /// <summary>Bedienbar oder ausgegraut (bleibt sichtbar, Tippen tut nichts).</summary>
        public void An(bool wert)
        {
            if (an == wert && bild.color != Color.clear) return;
            an = wert;
            bild.color = wert ? farbe : Color.Lerp(farbe, RioUi.T.dunkel, 0.65f);
            float a = wert ? 1f : 0.4f;
            if (kontrast)
            {
                var k = RioUi.Kontrast(bild.color);
                if (text != null) text.color = k;
                if (icon != null) icon.color = k;
            }
            if (text != null) text.alpha = a;
            if (icon != null) icon.color = RioUi.A(icon.color, a);
        }

        /// <summary>Angetippt: Feder und Glanz.</summary>
        public void Tippen() => RioUiAnim.Tippen(rt, glanz);

        public void Zeigen(bool wert)
        {
            if (rt.gameObject.activeSelf != wert) rt.gameObject.SetActive(wert);
        }
    }

    /// <summary>
    /// Bausteine fuer alle Spiel-Menues, die im Code gebaut werden: Leinwand
    /// mit Safe Area, Texte (TextMeshPro mit SDF-Schrift und weichem
    /// Schatten), Panels mit abgeschraegten Ecken, leichtem Verlauf und
    /// Kante (bewusst ohne Rausch-Struktur: sah aus wie Fernseh-Schnee),
    /// Knoepfe mit Mindest-Trefferflaeche.
    ///
    /// Alle Bilder entstehen einmal zur Laufzeit in hoher Aufloesung mit
    /// Mipmaps und weicher Kante (Abstandsfeld) und werden geteilt - nichts
    /// wird hochskaliert, nichts ist verpixelt. Farben, Schriften und Masse
    /// kommen aus <see cref="RioUiThema"/>.
    ///
    /// Treffer rechnen die Menues selbst (kein EventSystem):
    /// <see cref="Trifft(RectTransform, Vector2, float)"/> vergroessert
    /// kleine Ziele dabei auf die Touch-Mindestgroesse.
    /// </summary>
    public static class RioUi
    {
        public static RioUiThema T => RioUiThema.Da;

        static Sprite _fase, _faseRand, _weiss, _kreis, _kreisRand, _verlauf, _glanz;
        static readonly Dictionary<TMP_FontAsset, Material> _schatten = new Dictionary<TMP_FontAsset, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _fase = _faseRand = _weiss = _kreis = _kreisRand = _verlauf = _glanz = null;
            _schatten.Clear();
        }

        // ------------------------------------------------ Leinwand

        /// <summary>
        /// Leinwand (Overlay, 1920 x 1080, Expand: die Leinwand ist nie kleiner als
        /// 1920 x 1080 - auf 20:9 breiter, auf 4:3 hoeher, nie abgeschnitten;
        /// Shrink wuerde auf 20:9 nach der Breite skalieren, alles 25 % groesser
        /// und nur 864 hoch) mit Kind "Sicher" in der Safe Area. Gibt Sicher zurueck.
        /// </summary>
        public static RectTransform Leinwand(GameObject go, int ordnung, out Canvas canvas)
        {
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = ordnung;
            canvas.pixelPerfect = false;
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1
                                            | AdditionalCanvasShaderChannels.Normal
                                            | AdditionalCanvasShaderChannels.Tangent;
            var sk = go.AddComponent<CanvasScaler>();
            sk.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sk.referenceResolution = new Vector2(1920f, 1080f);
            sk.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            sk.referencePixelsPerUnit = 100f;
            var sicher = Kind("Sicher", go.transform);
            Strecken(sicher);
            sicher.gameObject.AddComponent<RioSafeArea>();
            return sicher;
        }

        public static RectTransform Kind(string name, Transform eltern)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(eltern, false);
            return rt;
        }

        public static void Strecken(RectTransform rt, float rand = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(rand, rand);
            rt.offsetMax = new Vector2(-rand, -rand);
        }

        /// <summary>Anker und Pivot gleich (z. B. (0.5, 0) unten mittig), dann Lage und Groesse.</summary>
        public static void Platz(RectTransform rt, Vector2 anker, Vector2 pos, Vector2 groesse)
        {
            rt.anchorMin = rt.anchorMax = anker;
            rt.pivot = anker;
            rt.anchoredPosition = pos;
            rt.sizeDelta = groesse;
        }

        // ------------------------------------------------ Text

        /// <summary>TextMeshPro-Text mit Theme-Schrift und weichem Schatten.</summary>
        public static TextMeshProUGUI Text(string name, Transform eltern, float groesse, RioSchrift art, Color farbe,
                                           TextAlignmentOptions ausrichtung = TextAlignmentOptions.Center, bool schatten = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(eltern, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            var stil = RioUiStil.Von(eltern);
            var font = stil != null && stil.Schrift(art) != null ? stil.Schrift(art) : Schrift(art);
            if (stil != null && !stil.schatten) schatten = false;
            if (font != null) t.font = font;
            if (schatten && t.font != null) t.fontSharedMaterial = SchattenMaterial(t.font);
            t.fontSize = groesse;
            t.color = farbe;
            t.alignment = ausrichtung;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            // Kein Ellipsis als Standard: das schneidet in TMP auch Zeilen ab,
            // die nur knapp hoeher als das Rechteck sind (Text verschwindet)
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = true;
            if (art == RioSchrift.Titel)
            {
                t.characterSpacing = stil != null ? stil.titelAbstand : 2f;
                if (stil != null && stil.grossTitel) t.fontStyle |= FontStyles.UpperCase;
                if (stil != null && stil.kursivTitel) t.fontStyle |= FontStyles.Italic;
            }
            return t;
        }

        /// <summary>
        /// Im Stil des alten UI.Text (Groesse, Stil, Anker) - fuer den Umbau
        /// bestehender Menues: Fett wird die Titelschrift (Barlow Condensed
        /// Bold), sonst die Textschrift. Die schmalere Condensed etwas groesser,
        /// damit die Woerter gleich breit wirken wie vorher.
        /// </summary>
        public static TextMeshProUGUI Text(string name, Transform eltern, float groesse, FontStyle stil, TextAnchor anker, Color farbe)
        {
            bool fett = stil == FontStyle.Bold || stil == FontStyle.BoldAndItalic;
            var t = Text(name, eltern, groesse * (fett ? 1.12f : 1.04f), fett ? RioSchrift.Titel : RioSchrift.Text, farbe, Ausrichtung(anker));
            if (stil == FontStyle.Italic || stil == FontStyle.BoldAndItalic) t.fontStyle |= FontStyles.Italic;
            return t;
        }

        /// <summary>TextAnchor (altes UI.Text) als TMP-Ausrichtung.</summary>
        public static TextAlignmentOptions Ausrichtung(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Center;
            }
        }

        public static TMP_FontAsset Schrift(RioSchrift art)
        {
            var f = art == RioSchrift.Titel ? T.titel : art == RioSchrift.Zahl ? T.zahl : T.text;
            if (f == null) f = T.text != null ? T.text : TMP_Settings.defaultFontAsset;
            return f;
        }

        /// <summary>Material der Schrift mit weichem Unterschatten (geteilt je Schrift).</summary>
        public static Material SchattenMaterial(TMP_FontAsset font)
        {
            if (font == null) return null;
            if (_schatten.TryGetValue(font, out var m) && m != null) return m;
            m = new Material(font.material) { name = font.name + " Schatten" };
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.55f));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.35f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.45f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.45f);
            _schatten[font] = m;
            return m;
        }

        // ------------------------------------------------ Flaechen

        /// <summary>Einfaches Bild (ohne Treffer).</summary>
        public static Image Bild(string name, Transform eltern, Sprite sprite, Color farbe)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(eltern, false);
            var b = go.GetComponent<Image>();
            b.sprite = sprite;
            b.color = farbe;
            b.raycastTarget = false;
            return b;
        }

        /// <summary>
        /// Panel: abgeschraegte Ecken mit Verlauf und Lichtkante (oben hell,
        /// unten dunkel), optional feine Kante. farbe faerbt die Flaeche
        /// (Alpha: wie durchsichtig).
        /// </summary>
        public static Image Panel(string name, Transform eltern, Color farbe, bool kante = true, float fase = -1f)
        {
            var stil = RioUiStil.Von(eltern);
            if (stil != null && stil.panel != null) return StilPanel(name, eltern, farbe, kante, stil);
            var b = Bild(name, eltern, Fase, farbe);
            Faseln(b, fase);
            if (kante)
            {
                var r = Bild("Kante", b.transform, FaseRand, new Color(T.sand.r, T.sand.g, T.sand.b, 0.22f));
                Faseln(r, fase);
                Strecken(r.rectTransform);
            }
            return b;
        }

        /// <summary>Panel in der Form eines <see cref="RioUiStil"/> (Website im Browser).</summary>
        static Image StilPanel(string name, Transform eltern, Color farbe, bool kante, RioUiStil stil)
        {
            var b = Bild(name, eltern, stil.panel, farbe);
            b.type = Image.Type.Sliced;
            b.fillCenter = true;
            b.pixelsPerUnitMultiplier = stil.panelPpu;
            if (kante && stil.panelRand != null && stil.kante.a > 0.01f)
            {
                var r = Bild("Kante", b.transform, stil.panelRand, stil.kante);
                r.type = Image.Type.Sliced;
                r.pixelsPerUnitMultiplier = stil.panelPpu;
                Strecken(r.rectTransform);
            }
            return b;
        }

        /// <summary>
        /// Knopf: gefaste Flaeche (farbe), Lichtkante, Glanz beim Tippen,
        /// optional Icon links (bzw. mittig ohne Text) und Text in der
        /// Titelschrift. Groesse setzt der Aufrufer; Treffer ueber
        /// <see cref="Trifft(RectTransform, Vector2, float)"/>.
        /// </summary>
        public static RioKnopf Knopf(string name, Transform eltern, Color farbe, string text, Sprite icon = null,
                                     float textGroesse = 30f, float iconGroesse = 46f)
        {
            var stil = RioUiStil.Von(eltern);
            var k = new RioKnopf { farbe = farbe, kontrast = stil != null && stil.kontrast };
            k.bild = Panel(name, eltern, farbe, true, 12f);
            k.rt = k.bild.rectTransform;
            k.glanz = Bild("Glanz", k.rt, Glanz, A(T.sandHell, 0f));
            Strecken(k.glanz.rectTransform, -10f);
            bool nurIcon = string.IsNullOrEmpty(text);
            if (icon != null)
            {
                k.icon = Bild("Icon", k.rt, icon, T.sandHell);
                k.icon.preserveAspect = true;
                var ir = k.icon.rectTransform;
                if (nurIcon) Platz(ir, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconGroesse, iconGroesse));
                else
                {
                    ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f);
                    ir.pivot = new Vector2(0f, 0.5f);
                    ir.anchoredPosition = new Vector2(22f, 0f);
                    ir.sizeDelta = new Vector2(iconGroesse, iconGroesse);
                }
            }
            if (!nurIcon)
            {
                k.text = Text("Text", k.rt, textGroesse, RioSchrift.Titel, T.sandHell);
                Strecken(k.text.rectTransform);
                k.text.rectTransform.offsetMin = new Vector2(icon != null ? iconGroesse + 30f : 16f, 0f);
                k.text.rectTransform.offsetMax = new Vector2(-16f, 0f);
                k.text.text = text;
            }
            if (k.kontrast)
            {
                var kc = Kontrast(farbe);
                if (k.text != null) k.text.color = kc;
                if (k.icon != null) k.icon.color = kc;
            }
            return k;
        }

        /// <summary>Waagrechter Balken (Fortschritt, Mengenregler): Spur und Fuellung.</summary>
        public static Image Balken(string name, Transform eltern, out Image fuellung)
        {
            var spur = Flaeche(name, eltern, new Color(0f, 0f, 0f, 0.4f), 5f);
            fuellung = Flaeche("Fuellung", spur.rectTransform, T.blatt, 5f);
            var fr = fuellung.rectTransform;
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = new Vector2(0.5f, 1f);
            fr.offsetMin = new Vector2(3f, 3f);
            fr.offsetMax = new Vector2(-3f, -3f);
            return spur;
        }

        /// <summary>Balken fuellen (0..1); voll wird er rot.</summary>
        public static void Fuellen(Image fuellung, float anteil)
        {
            anteil = Mathf.Clamp01(anteil);
            var fr = fuellung.rectTransform;
            if (Mathf.Abs(fr.anchorMax.x - anteil) > 0.0005f) fr.anchorMax = new Vector2(anteil, 1f);
            fuellung.color = anteil < 0.85f ? T.blatt : Color.Lerp(T.blatt, T.gefahr, (anteil - 0.85f) / 0.15f);
            // Ganz leer: nichts zeigen (die Fase wuerde sonst einen Strich malen)
            fuellung.enabled = anteil > 0.01f;
        }

        /// <summary>Gefaste Flaeche ohne Struktur (Balken, Markierungen).</summary>
        public static Image Flaeche(string name, Transform eltern, Color farbe, float fase = -1f)
        {
            var stil = RioUiStil.Von(eltern);
            if (stil != null && stil.panel != null) return StilPanel(name, eltern, farbe, false, stil);
            var b = Bild(name, eltern, Fase, farbe);
            Faseln(b, fase);
            return b;
        }

        /// <summary>Sliced-Bild so einstellen, dass die Fase fase Einheiten gross ist.</summary>
        public static void Faseln(Image b, float fase = -1f)
        {
            b.type = Image.Type.Sliced;
            b.fillCenter = true;
            float f = fase < 0f ? T.fase : fase;
            // Die Fase ist im Bild FaseTex Pixel gross
            b.pixelsPerUnitMultiplier = FaseTex / Mathf.Max(1f, f);
        }

        /// <summary>Abdunkeln ueber den ganzen Schirm (hinter Fenstern).</summary>
        public static Image Abdunkeln(Transform eltern)
        {
            var b = Bild("Abdunkeln", eltern, Weiss, T.abdunkeln);
            Strecken(b.rectTransform, -4000f);
            return b;
        }

        // ------------------------------------------------ Kontrast

        /// <summary>Relative Helligkeit (WCAG) einer Farbe.</summary>
        public static float Helligkeit(Color c)
        {
            var l = c.linear;
            return 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b;
        }

        /// <summary>Kontrastverhaeltnis (1..21) zweier Farben.</summary>
        public static float Kontrastwert(Color a, Color b)
        {
            float la = Helligkeit(a) + 0.05f, lb = Helligkeit(b) + 0.05f;
            return la > lb ? la / lb : lb / la;
        }

        /// <summary>Fast schwarz oder fast weiss: was auf grund besser zu lesen ist.</summary>
        public static Color Kontrast(Color grund)
        {
            var dunkel = new Color(0.07f, 0.06f, 0.06f, 1f);
            var hell = new Color(0.99f, 0.98f, 0.95f, 1f);
            return Kontrastwert(dunkel, grund) >= Kontrastwert(hell, grund) ? dunkel : hell;
        }

        /// <summary>
        /// farbe so weit aufhellen oder abdunkeln (Farbton bleibt), dass sie
        /// auf grund mindestens das Kontrastverhaeltnis mindest erreicht.
        /// </summary>
        public static Color Lesbar(Color farbe, Color grund, float mindest = 4.5f)
        {
            if (Kontrastwert(farbe, grund) >= mindest) return farbe;
            var ziel = Kontrast(grund);
            ziel.a = farbe.a;
            for (int i = 1; i <= 10; i++)
            {
                var c = Color.Lerp(farbe, ziel, i * 0.1f);
                if (Kontrastwert(c, grund) >= mindest) return c;
            }
            return ziel;
        }

        static readonly System.Text.RegularExpressions.Regex Farbtag =
            new System.Text.RegularExpressions.Regex("<color=#([0-9A-Fa-f]{6})([0-9A-Fa-f]{2})?>");

        /// <summary>Alle &lt;color=#...&gt; im Rich Text auf grund lesbar machen.</summary>
        public static string FarbenLesbar(string richText, Color grund, float mindest = 4.5f)
        {
            if (string.IsNullOrEmpty(richText) || richText.IndexOf("<color=#", System.StringComparison.Ordinal) < 0) return richText;
            return Farbtag.Replace(richText, m =>
            {
                if (!ColorUtility.TryParseHtmlString("#" + m.Groups[1].Value, out var c)) return m.Value;
                var l = Lesbar(c, grund, mindest);
                return "<color=#" + ColorUtility.ToHtmlStringRGB(l) + m.Groups[2].Value + ">";
            });
        }

        // ------------------------------------------------ Treffer

        /// <summary>
        /// Trifft der Schirmpunkt das Rechteck? Ziele kleiner als die
        /// Touch-Mindestgroesse werden dafuer mittig auf sie vergroessert;
        /// extra vergroessert zusaetzlich (Referenz-Einheiten).
        /// </summary>
        public static bool Trifft(RectTransform rt, Vector2 schirm, float extra = 0f)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return false;
            var canvas = rt.GetComponentInParent<Canvas>();
            float skala = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            var ecken = new Vector3[4];
            rt.GetWorldCorners(ecken);
            // Overlay-Leinwand: Weltpunkte sind Schirmpixel
            var min = (Vector2)ecken[0];
            var max = (Vector2)ecken[2];
            var mitte = (min + max) * 0.5f;
            var halb = (max - min) * 0.5f;
            float mindest = T.touchMin * 0.5f * skala;
            halb.x = Mathf.Max(halb.x, mindest) + extra * skala;
            halb.y = Mathf.Max(halb.y, mindest) + extra * skala;
            return Mathf.Abs(schirm.x - mitte.x) <= halb.x && Mathf.Abs(schirm.y - mitte.y) <= halb.y;
        }

        // ------------------------------------------------ Bilder (einmal gerechnet)

        const int FaseGross = 128;
        /// <summary>Groesse der Fase im Bild (Pixel).</summary>
        const float FaseTex = 34f;

        /// <summary>Weisses Panel mit abgeschraegten Ecken, Verlauf und Lichtkante (Sliced).</summary>
        public static Sprite Fase => _fase != null ? _fase : (_fase = FaseBauen(false));

        /// <summary>Nur die feine Innenkante des Panels (Sliced).</summary>
        public static Sprite FaseRand => _faseRand != null ? _faseRand : (_faseRand = FaseBauen(true));

        public static Sprite Weiss
        {
            get
            {
                if (_weiss != null) return _weiss;
                var tex = Neu("RioUiWeiss", 4, 4, false);
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return _weiss = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(1, 1, 1, 1));
            }
        }

        /// <summary>Weiche Kreisscheibe (256 px).</summary>
        public static Sprite Kreis => _kreis != null ? _kreis : (_kreis = KreisBauen(false));

        /// <summary>Kreisring (256 px).</summary>
        public static Sprite KreisRand => _kreisRand != null ? _kreisRand : (_kreisRand = KreisBauen(true));

        /// <summary>Senkrechter Verlauf, oben deckend, unten durchsichtig.</summary>
        public static Sprite Verlauf
        {
            get
            {
                if (_verlauf != null) return _verlauf;
                const int h = 64;
                var tex = Neu("RioUiVerlauf", 4, h, false);
                var px = new Color32[4 * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < 4; x++)
                        px[y * 4 + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.SmoothStep(0f, 1f, y / (h - 1f))));
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return _verlauf = Sprite.Create(tex, new Rect(0, 0, 4, h), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        /// <summary>Weicher Lichtfleck (Glanz beim Antippen, Auswahl).</summary>
        public static Sprite Glanz
        {
            get
            {
                if (_glanz != null) return _glanz;
                const int n = 128;
                var tex = Neu("RioUiGlanz", n, n, true);
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude;
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Pow(Mathf.Clamp01(1f - d), 2f)));
                    }
                tex.SetPixels32(px);
                tex.Apply(true, true);
                return _glanz = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        static Texture2D Neu(string name, int w, int h, bool mip) =>
            new Texture2D(w, h, TextureFormat.RGBA32, mip)
            {
                name = name, wrapMode = TextureWrapMode.Clamp,
                filterMode = mip ? FilterMode.Trilinear : FilterMode.Bilinear, anisoLevel = 0,
            };

        /// <summary>
        /// Achteck-Abstandsfeld: Rechteck mit um FaseTex abgeschraegten Ecken.
        /// Flaeche: oben etwas heller als unten, 3 px Lichtkante (oben hell,
        /// unten dunkel). Rand: 2 px Linie innen.
        /// </summary>
        static Sprite FaseBauen(bool nurRand)
        {
            const int n = FaseGross;
            var tex = Neu(nurRand ? "RioUiFaseRand" : "RioUiFase", n, n, false);
            var px = new Color32[n * n];
            float halb = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f - halb, y + 0.5f - halb);
                    float d = Achteck(p, halb - 1f, FaseTex);
                    float a, hell = 1f;
                    if (nurRand)
                    {
                        // Linie 2 px, 3 px innen
                        a = Mathf.Clamp01(1f - Mathf.Abs(d + 4f) + 0.5f) * Mathf.Clamp01(0.5f - d);
                    }
                    else
                    {
                        a = Mathf.Clamp01(0.5f - d);
                        // Verlauf (oben heller) und Lichtkante aus der Normalen
                        float v = (y + 0.5f) / n;
                        hell = Mathf.Lerp(0.8f, 1f, v);
                        float kante = Mathf.Clamp01(1f - (-d) / 4f);
                        if (kante > 0f)
                        {
                            float dx = Achteck(p + Vector2.right, halb - 1f, FaseTex) - Achteck(p - Vector2.right, halb - 1f, FaseTex);
                            float dy = Achteck(p + Vector2.up, halb - 1f, FaseTex) - Achteck(p - Vector2.up, halb - 1f, FaseTex);
                            var nrm = new Vector2(dx, dy).normalized;
                            hell += kante * 0.28f * Vector2.Dot(nrm, new Vector2(-0.35f, 0.94f));
                        }
                        hell = Mathf.Clamp01(hell);
                    }
                    byte c = (byte)(hell * 255f);
                    px[y * n + x] = new Color32(c, c, c, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float rand = FaseTex + 6f;
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
                                 SpriteMeshType.FullRect, new Vector4(rand, rand, rand, rand));
        }

        /// <summary>Abstand zu einem Rechteck (halbe Seite h) mit Fase f (innen negativ).</summary>
        static float Achteck(Vector2 p, float h, float f)
        {
            var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
            float box = Mathf.Max(q.x - h, q.y - h);
            // Schraege: x + y <= 2h - f, Abstand senkrecht zur Schraege
            float schraeg = (q.x + q.y - (2f * h - f)) * 0.70710678f;
            return Mathf.Max(box, schraeg);
        }

        static Sprite KreisBauen(bool ring)
        {
            const int n = 256;
            var tex = Neu(ring ? "RioUiKreisRand" : "RioUiKreis", n, n, true);
            var px = new Color32[n * n];
            float r = n * 0.5f - 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude - r;
                    float a = ring ? Mathf.Clamp01(0.5f - (Mathf.Abs(d + 7f) - 6f)) : Mathf.Clamp01(0.5f - d);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Farbe mit anderem Alpha.</summary>
        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
