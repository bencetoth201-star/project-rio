using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Baut die Oberflaeche des Handys aus Code: Flaechen, Schrift, Knoepfe,
    /// Glas, Listen, der Kopf einer App. Dieselben Teile benutzt der
    /// Editor, um die App-Prefabs zu bauen, und das Handy im Spiel fuer
    /// alles, was erst dann feststeht (Listeneintraege, Chatblasen).
    ///
    /// Masse in Einheiten der Handy-Leinwand (Bezug 1600 × 900, siehe
    /// RioHandy.HandyBezug). Der Bildschirm des Handys ist
    /// <see cref="Breite"/> breit; eine App bekommt die Flaeche zwischen
    /// Status- und Navigationsleiste, <see cref="SeiteHoehe"/> hoch.
    ///
    /// Schrift: Das Handy ist auf dem Telefon nur ein paar Zentimeter
    /// hoch. Deshalb nichts unter 18, Fliesstext 21 bis 24, Titel 30.
    /// </summary>
    public class RioHandyBau
    {
        public const float Breite = 376f;
        public const float SeiteHoehe = 686f;
        public const float KopfHoehe = 72f;
        public const float Rand = 16f;

        public readonly RioHandyMittel m;
        public readonly Font schrift;

        public RioHandyBau(RioHandyMittel mittel)
        {
            m = mittel;
            schrift = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ------------------------------------------------ Grundteile

        public RectTransform Kind(string name, Transform eltern)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            rt.SetParent(eltern, false);
            return rt;
        }

        public Image Bild(string name, Transform eltern, Sprite s, Color c)
        {
            var rt = Kind(name, eltern);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s;
            img.color = c;
            img.raycastTarget = false;
            if (s != null && s.border != Vector4.zero) img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>
        /// Abgerundete Flaeche mit Eckradius in Leinwand-Einheiten (9-Slice).
        /// Grosse Radien (Gehaeuse) kommen aus dem grossen Bild, damit die
        /// Ecke nicht hochgezogen und weich wird.
        /// </summary>
        public Image Rund(string name, Transform eltern, Color c, float radius = 16f)
        {
            bool gross = radius > RioHandyVorlagen.RundRadius && m.rundGross != null;
            var img = Bild(name, eltern, gross ? m.rundGross : m.rund, c);
            img.pixelsPerUnitMultiplier = (gross ? RioHandyVorlagen.GrossRadius : RioHandyVorlagen.RundRadius) / Mathf.Max(1f, radius);
            return img;
        }

        /// <summary>
        /// Ring (Bild aus RioHandyErzeugen.RundRand mit quellRadius Pixeln
        /// Eckradius) so gesetzt, dass seine Aussenkante genau den Eckradius
        /// radius hat und ringsum einsatz Einheiten innerhalb des Elternteils liegt.
        /// </summary>
        public Image Ring(string name, Transform eltern, Sprite s, int quellRadius, Color c, float radius, float einsatz)
        {
            var img = Bild(name, eltern, s, c);
            float faktor = quellRadius / Mathf.Max(1f, radius);
            img.pixelsPerUnitMultiplier = faktor;
            // Das Bild hat 1 Pixel Rand ausserhalb des Rings
            float rand = 1f / faktor;
            Fuellen(img.rectTransform, einsatz - rand, einsatz - rand, einsatz - rand, einsatz - rand);
            return img;
        }

        public Image Kreis(string name, Transform eltern, Color c, float durchmesser)
        {
            var img = Bild(name, eltern, m.kreis, c);
            img.rectTransform.sizeDelta = new Vector2(durchmesser, durchmesser);
            return img;
        }

        public Image Symbol(string name, Transform eltern, string symbol, Color c, float groesse)
        {
            var img = Bild(name, eltern, m.Symbol(symbol), c);
            img.preserveAspect = true;
            img.rectTransform.sizeDelta = new Vector2(groesse, groesse);
            return img;
        }

        public RawImage Roh(string name, Transform eltern, Texture t, Color c)
        {
            var rt = Kind(name, eltern);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = t;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        public Text Schrift(string name, Transform eltern, int groesse, FontStyle stil, TextAnchor anker, Color farbe,
                            bool umbrechen = false)
        {
            var rt = Kind(name, eltern);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = schrift;
            t.fontSize = groesse;
            t.fontStyle = stil;
            t.alignment = anker;
            t.color = farbe;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.horizontalOverflow = umbrechen ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.05f;
            return t;
        }

        // ------------------------------------------------ Knoepfe

        /// <summary>Abgerundeter Knopf mit Text, Symbol oder beidem (Symbol links).</summary>
        public RioHandyKnopf Knopf(string name, Transform eltern, Vector2 groesse, Color farbe, string text,
                                   string symbol = null, Color? zeichen = null, int schrift = 22, float radius = 16f)
        {
            var flaeche = Rund(name, eltern, farbe, radius);
            var rt = flaeche.rectTransform;
            rt.sizeDelta = groesse;
            var k = rt.gameObject.AddComponent<RioHandyKnopf>();
            k.flaeche = flaeche;
            Color z = zeichen ?? RioHandyFarben.SandHell;
            float links = 0f;
            if (!string.IsNullOrEmpty(symbol))
            {
                float s = Mathf.Min(groesse.y * 0.62f, 36f);
                var sym = Symbol("Symbol", rt, symbol, z, s);
                if (string.IsNullOrEmpty(text))
                    Setzen(sym.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(s, s));
                else
                {
                    Setzen(sym.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(s, s));
                    links = s + 14f;
                }
            }
            if (!string.IsNullOrEmpty(text))
            {
                var t = Schrift("Text", rt, schrift, FontStyle.Bold, TextAnchor.MiddleCenter, z);
                t.text = text;
                Fuellen(t.rectTransform, links, 0f, 0f, 0f);
            }
            return k;
        }

        /// <summary>Runder Knopf mit Symbol (Ausloeser, Annehmen, Auflegen).</summary>
        public RioHandyKnopf KreisKnopf(string name, Transform eltern, float durchmesser, Color farbe, string symbol,
                                        Color zeichen, float symbolAnteil = 0.5f)
        {
            var flaeche = Kreis(name, eltern, farbe, durchmesser);
            var k = flaeche.gameObject.AddComponent<RioHandyKnopf>();
            k.flaeche = flaeche;
            if (!string.IsNullOrEmpty(symbol))
            {
                var s = Symbol("Symbol", flaeche.rectTransform, symbol, zeichen, durchmesser * symbolAnteil);
                Setzen(s.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                       new Vector2(durchmesser * symbolAnteil, durchmesser * symbolAnteil));
            }
            return k;
        }

        // ------------------------------------------------ Glas, Liste, Kopf

        /// <summary>
        /// Milchglas-Flaeche mit runden Ecken: Maske, darin der
        /// weichgezeichnete Hintergrund (RioHandyGlas) und ein Schleier.
        /// Inhalt kommt an das zurueckgegebene Objekt.
        /// </summary>
        public RectTransform Glas(string name, Transform eltern, float radius = 22f, float schleier = 0.28f)
        {
            var maske = Rund(name, eltern, Color.white, radius);
            maske.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var rt = maske.rectTransform;
            var bild = Roh("Unscharf", rt, m.hintergrundUnscharf, Color.white);
            Fuellen(bild.rectTransform);
            bild.gameObject.AddComponent<RioHandyGlas>();
            var tint = Rund("Schleier", rt, RioHandyFarben.A(RioHandyFarben.Dunkelgruen, schleier), radius);
            Fuellen(tint.rectTransform);
            var licht = Bild("Licht", rt, null, RioHandyFarben.A(RioHandyFarben.SandHell, 0.16f));
            Oben(licht.rectTransform, 0f, 1.5f, radius * 0.6f, radius * 0.6f);
            return rt;
        }

        /// <summary>Halbdurchsichtige Karte (ohne Maske, billiger als Glas).</summary>
        public Image Karte(string name, Transform eltern, float alpha = 0.55f, float radius = 18f) =>
            Rund(name, eltern, RioHandyFarben.A(RioHandyFarben.Dunkelgruen, alpha), radius);

        public RioHandyListe Liste(string name, Transform eltern)
        {
            var rt = Kind(name, eltern);
            rt.gameObject.AddComponent<RectMask2D>();
            var liste = rt.gameObject.AddComponent<RioHandyListe>();
            var inhalt = Kind("Inhalt", rt);
            inhalt.anchorMin = new Vector2(0f, 1f);
            inhalt.anchorMax = new Vector2(1f, 1f);
            inhalt.pivot = new Vector2(0.5f, 1f);
            inhalt.sizeDelta = Vector2.zero;
            inhalt.anchoredPosition = Vector2.zero;
            liste.inhalt = inhalt;
            return liste;
        }

        /// <summary>Kopf einer App: Pfeil zurueck und Titel. Gibt den Titel zurueck.</summary>
        public Text Kopf(RectTransform app, string titel, out RioHandyKnopf zurueck)
        {
            var kopf = Kind("Kopf", app);
            Oben(kopf, 0f, KopfHoehe);
            zurueck = Knopf("Zurueck", kopf, new Vector2(58f, 58f), RioHandyFarben.A(RioHandyFarben.Dunkelgruen, 0.0f),
                            null, "Zurueck", RioHandyFarben.Sand, 22, 29f);
            zurueck.fokussierbar = false;
            Setzen(zurueck.Rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(58f, 58f));
            var t = Schrift("Titel", kopf, 31, FontStyle.Bold, TextAnchor.MiddleLeft, RioHandyFarben.SandHell);
            t.text = titel;
            Fuellen(t.rectTransform, 70f, 0f, 16f, 0f);
            return t;
        }

        /// <summary>Wurzel einer App: fuellt die Seite, mit CanvasGroup zum Ueberblenden.</summary>
        public T AppWurzel<T>(string name, string titel) where T : RioHandyApp
        {
            var rt = Kind(name, null);
            Fuellen(rt);
            rt.gameObject.AddComponent<CanvasGroup>();
            var app = rt.gameObject.AddComponent<T>();
            app.titel = titel;
            return app;
        }

        // ------------------------------------------------ Lage

        /// <summary>Oben angeheftet, ueber die ganze Breite (mit Raendern).</summary>
        public static void Oben(RectTransform rt, float y, float h, float links = 0f, float rechts = 0f)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(links, -y - h);
            rt.offsetMax = new Vector2(-rechts, -y);
        }

        /// <summary>Unten angeheftet, ueber die ganze Breite (mit Raendern).</summary>
        public static void Unten(RectTransform rt, float y, float h, float links = 0f, float rechts = 0f)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(links, y);
            rt.offsetMax = new Vector2(-rechts, y + h);
        }

        public static void Fuellen(RectTransform rt, float links = 0f, float oben = 0f, float rechts = 0f, float unten = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(links, unten);
            rt.offsetMax = new Vector2(-rechts, -oben);
        }

        public static void Setzen(RectTransform rt, Vector2 anker, Vector2 pivot, Vector2 pos, Vector2 groesse)
        {
            rt.anchorMin = rt.anchorMax = anker;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = groesse;
        }
    }
}
