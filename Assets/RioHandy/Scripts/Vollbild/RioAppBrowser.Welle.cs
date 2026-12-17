using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Rio.Handy
{
    /// <summary>
    /// RioWave-Startseite: laut, billig, bunt. Riesiges gekipptes Regenbogen-Logo,
    /// Lauftext oben und unten, blinkende Sticker, Besucherzaehler und Fake-Sterne,
    /// Werbung an allen Seiten und zwischen den Lesezeichen-Kacheln. Die Werbung
    /// zeigt auf die Seiten bzw. Pop-ups aus den Daten (nie etwas Echtes).
    /// </summary>
    public partial class RioAppBrowser
    {
        const float WelleOben = 56f;
        const string StartBesuch = "Rio.Net.Besuch.Start";

        static readonly string[] WelleSticker = { "NEW!!!", "100% FREE*", "HOT!!!" };
        static readonly int[] StickerGrund = { 0xFFE600, 0xE3001B, 0x18C93A };
        static readonly int[] StickerSchrift = { 0xD7001B, 0xFFF200, 0xFFFFFF };
        // Blinken zwischen zwei kraeftigen Farben, damit die Schrift immer lesbar bleibt
        static readonly int[] StickerBlink = { 0xFF8A00, 0xFF2E93, 0x0A7A30 };

        void WelleBauen(Seite s)
        {
            s.farben = HellFarben();
            StilSetzen(s.stil, RioNetSchrift.Billig, RioNetForm.Rund, true, true, true, RioHandyFarben.Hex(0x1E1E1E));

            // Grund: Verlauf pink nach violett, Sterne darueber, Glitzer
            Verlauf(s.root, RioHandyFarben.Hex(0x3A0CA3), RioHandyFarben.Hex(0xFF2E93));
            var muster = RioNetGrafik.Muster(RioNetMuster.Sterne);
            if (muster != null)
            {
                var m = RioUi.Bild("Muster", s.root, muster, new Color(1f, 1f, 1f, 0.16f));
                m.type = Image.Type.Tiled;
                m.pixelsPerUnitMultiplier = 1.25f;
                RioUi.Strecken(m.rectTransform);
            }
            var glitzer = RioUi.Kind("Glitzer", s.root);
            RioUi.Strecken(glitzer);
            for (int i = 0; i < 16; i++)
            {
                float g = Random.Range(18f, 44f);
                var f = RioUi.Bild("Funkeln", glitzer, RioNetGrafik.Sprite(RioNetGrafik.Form.Funkeln), i % 3 == 0 ? Gold : Color.white);
                var fr = f.rectTransform;
                fr.anchorMin = fr.anchorMax = new Vector2(Random.value, Random.value);
                fr.sizeDelta = new Vector2(g, g);
                s.effekte.Add(new Effekt { art = Art.Funkeln, rt = fr, feld = glitzer, tempo = Random.Range(0.6f, 1.3f), phase = Random.value });
            }

            // Lauftext oben (gelb auf rot)
            s.kopf = RioUi.Kind("Oben", s.root);
            Leinwand(s.kopf);
            RioUi.Strecken(RioUi.Bild("Grund", s.kopf, RioUi.Weiss, RioHandyFarben.Hex(0xE3001B)).rectTransform);
            var maske = RioUi.Kind("Maske", s.kopf);
            RioUi.Strecken(maske);
            maske.gameObject.AddComponent<RectMask2D>();
            var oben = RioUi.Text("Text", maske, 30f, RioSchrift.Titel, RioHandyFarben.Hex(0xFFF200), TextAlignmentOptions.MidlineLeft, false);
            var or = oben.rectTransform;
            or.anchorMin = Vector2.zero;
            or.anchorMax = new Vector2(0f, 1f);
            or.pivot = new Vector2(0f, 0.5f);
            oben.text = "<b>WELCOME TO RIOWAVE!!!</b>   +++   THE #1 SEARCH ENGINE IN RIO*   +++   *according to us   +++   FREE SPINS EVERY DAY   +++   "
                        + "BEST VIEWED ON A PHONE   +++   NO VIRUSES** (**some viruses)   +++   Obrigado for visiting!   +++   ";
            or.sizeDelta = new Vector2(oben.GetPreferredValues(oben.text).x + 20f, 0f);
            s.effekte.Add(new Effekt { art = Art.Lauf, rt = or, t = oben, feld = maske, tempo = 170f });

            // Werbung am Rand: quer links und rechts, hoch unten
            s.links = RioUi.Kind("Links", s.root);
            s.rechts = RioUi.Kind("Rechts", s.root);
            s.unten = RioUi.Kind("Unten", s.root);
            foreach (var r in new[] { s.links, s.rechts, s.unten }) Leinwand(r);
            var ziele = WelleZiele(4);
            for (int i = 0; i < ziele.Count; i++) s.banner.Add(BannerBauen(s, ziele[i], i));

            // Mitte: Logo, Sticker, Sterne, Zaehler, Suche, Kacheln
            s.mitte = RioUi.Kind("Mitte", s.root);
            var logoHalter = RioUi.Kind("LogoHalter", s.mitte);
            var glanz = RioUi.Bild("Glanz", logoHalter, RioUi.Glanz, new Color(1f, 0.95f, 0.4f, 0.4f));
            RioUi.Strecken(glanz.rectTransform, -40f);
            if (daten != null && daten.marke != null)
            {
                var welle = RioUi.Bild("Marke", logoHalter, daten.marke, Color.white);
                welle.preserveAspect = true;
                welle.rectTransform.anchorMin = new Vector2(0f, 0.1f);
                welle.rectTransform.anchorMax = new Vector2(0f, 0.9f);
                welle.rectTransform.pivot = new Vector2(1f, 0.5f);
                welle.rectTransform.sizeDelta = new Vector2(170f, 0f);
                welle.rectTransform.anchoredPosition = new Vector2(-6f, 0f);
                s.effekte.Add(new Effekt { art = Art.Wackeln, rt = welle.rectTransform, tempo = 1.4f, staerke = 7f });
            }
            string name = daten != null ? daten.suchmaschine : "RioWave";
            s.logo = RioUi.Text("Logo", logoHalter, 190f, RioSchrift.Titel, Color.white, TextAlignmentOptions.Center, false);
            RioUi.Strecken(s.logo.rectTransform);
            _sb.Clear();
            var farben = daten != null && daten.logoFarben != null && daten.logoFarben.Length > 0 ? daten.logoFarben : new[] { LadeBlau };
            for (int i = 0; i < name.Length; i++)
                _sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(farben[i % farben.Length])).Append('>').Append(name[i]).Append("</color>");
            s.logo.text = "<b>" + _sb + "</b>";
            s.logo.fontStyle |= FontStyles.Italic;
            s.logo.enableAutoSizing = true;
            s.logo.fontSizeMin = 70f;
            s.logo.fontSizeMax = 190f;
            s.logo.outlineWidth = 0.2f;
            s.logo.outlineColor = RioHandyFarben.Hex(0x1A0033);
            logoHalter.localEulerAngles = new Vector3(0f, 0f, -5f);
            s.effekte.Add(new Effekt { art = Art.Pulsieren, rt = logoHalter, tempo = 0.9f, staerke = 0.025f });

            for (int i = 0; i < WelleSticker.Length; i++) s.mittelTeile.Add(WelleStickerBauen(s, i));

            // Sterne und Besucherzaehler
            s.sterne = RioUi.Kind("Sterne", s.mitte);
            for (int i = 0; i < 5; i++)
            {
                var st = RioUi.Bild("Stern" + i, s.sterne, RioNetGrafik.Sprite(RioNetGrafik.Form.Stern), Gold);
                RioUi.Platz(st.rectTransform, new Vector2(0f, 0.5f), new Vector2(i * 40f, 0f), new Vector2(38f, 38f));
            }
            s.sterneText = RioUi.Text("Wertung", s.sterne, 26f, RioSchrift.Text, Color.white, TextAlignmentOptions.MidlineLeft, false);
            RioUi.Platz(s.sterneText.rectTransform, new Vector2(0f, 0.5f), new Vector2(208f, 0f), new Vector2(230f, 40f));
            s.sterneText.text = "<b>4.9</b> (3 reviews)";
            s.zaehlerBlock = RioUi.Kind("Besucher", s.mitte);
            var zl = RioUi.Text("Text", s.zaehlerBlock, 24f, RioSchrift.Text, Color.white, TextAlignmentOptions.MidlineLeft, false);
            RioUi.Platz(zl.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 44f));
            zl.text = "Visitor no.";
            var zb = RioUi.Bild("Kasten", s.zaehlerBlock, RioUi.Weiss, RioHandyFarben.Hex(0x0B0B0B));
            RioUi.Platz(zb.rectTransform, new Vector2(0f, 0.5f), new Vector2(140f, 0f), new Vector2(190f, 44f));
            var zr = RioUi.Bild("Rand", zb.rectTransform, RioNetGrafik.Sprite(RioNetGrafik.Form.EckigRand), Gold);
            zr.type = Image.Type.Sliced;
            zr.pixelsPerUnitMultiplier = 2f;
            RioUi.Strecken(zr.rectTransform);
            s.zaehler = RioUi.Text("Zahl", zb.rectTransform, 28f, RioSchrift.Zahl, RioHandyFarben.Hex(0x39FF6A), TextAlignmentOptions.Center, false);
            RioUi.Strecken(s.zaehler.rectTransform);
            string key = ProfilKey + StartBesuch;
            s.besucher = PlayerPrefs.GetInt(key, 133742) + 1;
            PlayerPrefs.SetInt(key, s.besucher);
            ZaehlerText(s);
            s.zaehlerZeit = Time.unscaledTime + Random.Range(2f, 5f);

            s.slogan = RioUi.Text("Slogan", s.mitte, 34f, RioSchrift.Titel, RioHandyFarben.Hex(0xFFF200), TextAlignmentOptions.Center, false);
            s.slogan.text = daten != null ? daten.startSlogan : "";
            s.slogan.fontStyle |= FontStyles.Italic;
            s.slogan.enableAutoSizing = true;
            s.slogan.fontSizeMin = 20f;
            s.slogan.fontSizeMax = 34f;
            s.effekte.Add(new Effekt { art = Art.Blinken, g = s.slogan, c1 = RioHandyFarben.Hex(0xFFF200), c2 = Color.white, tempo = 1.2f });

            // Suche (wie gehabt, nur bunter)
            var box = RioUi.Panel("Suche", s.mitte, Color.white);
            s.suchBox = box.rectTransform;
            var lupe = RioUi.Bild("Lupe", s.suchBox, RioNetGrafik.Sprite(RioNetGrafik.Form.Lupe), RioHandyFarben.Hex(0xFF2E93));
            lupe.preserveAspect = true;
            RioUi.Platz(lupe.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(44f, 44f));
            s.suche = RioUi.Text("Text", s.suchBox, 34f, RioSchrift.Text, RioHandyFarben.Hex(0x202124), TextAlignmentOptions.MidlineLeft);
            RioUi.Strecken(s.suche.rectTransform);
            s.suche.rectTransform.offsetMin = new Vector2(84f, 0f);
            s.suche.rectTransform.offsetMax = new Vector2(-24f, 0f);
            s.suche.overflowMode = TextOverflowModes.Ellipsis;
            var sk = s.suchBox.gameObject.AddComponent<RioHandyKnopf>();
            sk.flaeche = box;
            sk.Gedrueckt += () => VorschlagWeiter(s, true);
            s.vorschlag = Random.Range(0, 100);
            VorschlagWeiter(s, false);

            s.suchKnoepfe = RioUi.Kind("Knoepfe", s.mitte);
            var finden = RioVollbild.KnopfMitTreffer("Finden", s.suchKnoepfe, RioHandyFarben.Hex(0x16A34A), "Search!", null, 34f);
            RioUi.Platz(finden.rt, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300f, 96f));
            finden.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => Gehe(VorschlagZiel(s));
            var gluck = RioVollbild.KnopfMitTreffer("Zufall", s.suchKnoepfe, RioHandyFarben.Hex(0xFFC21A), "Surprise me", null, 34f);
            RioUi.Platz(gluck.rt, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(340f, 96f));
            gluck.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => Gehe(ZufallsSeite());
            s.suchKnoepfe.sizeDelta = new Vector2(660f, 96f);
            s.ersterKnopf = finden.rt.GetComponent<RioHandyKnopf>();
            s.effekte.Add(new Effekt { art = Art.Pulsieren, rt = finden.text.rectTransform, tempo = 1.5f, staerke = 0.06f });

            s.kacheln = RioUi.Kind("Lesezeichen", s.mitte);

            // Schlagzeilen unten
            s.lauf = RioUi.Kind("Lauf", s.root);
            Leinwand(s.lauf);
            RioUi.Strecken(RioUi.Bild("Grund", s.lauf, RioUi.Weiss, RioHandyFarben.Hex(0xFFF200)).rectTransform);
            s.laufMaske = RioUi.Kind("Maske", s.lauf);
            RioUi.Strecken(s.laufMaske);
            s.laufMaske.gameObject.AddComponent<RectMask2D>();
            s.laufText = RioUi.Text("Text", s.laufMaske, 28f, RioSchrift.Titel, RioHandyFarben.Hex(0x3A0CA3), TextAlignmentOptions.MidlineLeft, false);
            var lr = s.laufText.rectTransform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = new Vector2(0f, 1f);
            lr.pivot = new Vector2(0f, 0.5f);
            _sb.Clear();
            _sb.Append("<b>New on RioWave:</b>   ");
            if (daten != null && daten.schlagzeilen != null)
                foreach (var z in daten.schlagzeilen) _sb.Append(z).Append("   •   ");
            s.laufText.text = _sb.ToString();
            lr.sizeDelta = new Vector2(s.laufText.GetPreferredValues(s.laufText.text).x + 20f, 0f);
            s.laufEffekt = new Effekt { art = Art.Lauf, rt = lr, t = s.laufText, feld = s.laufMaske, tempo = 120f };
            s.effekte.Add(s.laufEffekt);
        }

        RectTransform WelleStickerBauen(Seite s, int i)
        {
            var halter = RioUi.Kind("Sticker" + i, s.mitte);
            var b = RioUi.Bild("Stern", halter, RioNetGrafik.Sprite(RioNetGrafik.Form.Sticker), RioHandyFarben.Hex(StickerGrund[i]));
            RioUi.Strecken(b.rectTransform);
            var t = RioUi.Text("Text", halter, 34f, RioSchrift.Titel, RioHandyFarben.Hex(StickerSchrift[i]), TextAlignmentOptions.Center, false);
            RioUi.Strecken(t.rectTransform, 20f);
            t.text = "<b>" + WelleSticker[i] + "</b>";
            t.enableAutoSizing = true;
            t.fontSizeMin = 14f;
            t.fontSizeMax = 36f;
            t.textWrappingMode = TextWrappingModes.Normal;
            halter.localEulerAngles = new Vector3(0f, 0f, i % 2 == 0 ? -14f : 11f);
            s.effekte.Add(new Effekt { art = Art.Pulsieren, rt = halter, tempo = 1.2f + i * 0.35f, staerke = 0.09f, phase = i });
            s.effekte.Add(new Effekt { art = Art.Blinken, g = b, c1 = RioHandyFarben.Hex(StickerGrund[i]), c2 = RioHandyFarben.Hex(StickerBlink[i]), tempo = 1.6f + i * 0.4f, phase = i * 0.3f });
            return halter;
        }

        /// <summary>Ziele fuer die Randwerbung: Seiten aus den Daten, gemischt (Fake-Seiten zuerst).</summary>
        System.Collections.Generic.List<RioSiteTheme> WelleZiele(int n)
        {
            var fake = new System.Collections.Generic.List<RioSiteTheme>();
            var echt = new System.Collections.Generic.List<RioSiteTheme>();
            if (daten != null)
                foreach (var w in daten.seiten)
                    if (w != null && !w.sauber) (w.seite == null && w.eigen == RioNetEigen.Keine ? fake : echt).Add(w);
            void Mischen(System.Collections.Generic.List<RioSiteTheme> l)
            {
                for (int i = l.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (l[i], l[j]) = (l[j], l[i]);
                }
            }
            Mischen(fake);
            Mischen(echt);
            var ziele = new System.Collections.Generic.List<RioSiteTheme>();
            for (int i = 0; i < n; i++)
            {
                var quelle = i % 2 == 0 && fake.Count > 0 ? fake : echt.Count > 0 ? echt : fake;
                if (quelle.Count == 0) break;
                ziele.Add(quelle[(i / 2) % quelle.Count]);
            }
            return ziele;
        }

        /// <summary>Werbekachel zwischen den Lesezeichen: zeigt ein Pop-up aus den Daten an.</summary>
        void WerbeKachel(Seite s, int i)
        {
            if (daten == null || daten.popups == null || daten.popups.Length == 0) return;
            var p = daten.popups[i % daten.popups.Length];
            var halter = RioUi.Kind("Werbung_" + i, s.kacheln);
            halter.sizeDelta = new Vector2(220f, 196f);
            var flaeche = RioUi.Panel("Flaeche", halter, p.kopf);
            RioUi.Platz(flaeche.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(220f, 146f));
            var v = RioUi.Bild("Verlauf", flaeche.rectTransform, RioUi.Verlauf, RioUi.A(p.farbe, 0.55f));
            RioUi.Strecken(v.rectTransform);
            var rand = RioUi.Bild("Rand", flaeche.rectTransform, RioNetGrafik.Sprite(RioNetGrafik.Form.EckigRand), Gold);
            rand.type = Image.Type.Sliced;
            rand.pixelsPerUnitMultiplier = 1.6f;
            RioUi.Strecken(rand.rectTransform);
            s.effekte.Add(new Effekt { art = Art.Blinken, g = rand, c1 = Gold, c2 = RioHandyFarben.Hex(0xE3001B), tempo = 2.2f, phase = i * 0.4f });
            var text = RioUi.Text("Text", flaeche.rectTransform, 26f, RioSchrift.Titel, RioUi.Kontrast(p.kopf), TextAlignmentOptions.Center, false);
            RioUi.Strecken(text.rectTransform, 10f);
            text.text = "<b>" + p.titel + "</b>";
            text.enableAutoSizing = true;
            text.fontSizeMin = 14f;
            text.fontSizeMax = 30f;
            text.textWrappingMode = TextWrappingModes.Normal;
            var ad = RioUi.Text("Anzeige", halter, 22f, RioSchrift.Titel, RioHandyFarben.Hex(0xFFF200), TextAlignmentOptions.Top, false);
            RioUi.Platz(ad.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(220f, 40f));
            ad.text = "AD · CLICK!!!";
            s.effekte.Add(new Effekt { art = Art.Wackeln, rt = flaeche.rectTransform, tempo = 0.8f + i * 0.13f, staerke = 2.5f });
            var k = flaeche.gameObject.AddComponent<RioHandyKnopf>();
            k.flaeche = flaeche;
            k.Gedrueckt += () =>
            {
                if (p.ziel != null) Gehe(p.ziel.adresse);
                else PopupZeigen(p);
            };
        }

        void WelleAnordnen(Seite s, Vector2 g, bool quer)
        {
            Oben(s.kopf, WelleOben).anchoredPosition = Vector2.zero;
            var lr = s.lauf;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = new Vector2(1f, 0f);
            lr.pivot = new Vector2(0.5f, 0f);
            lr.sizeDelta = new Vector2(0f, LaufH);
            lr.anchoredPosition = Vector2.zero;

            float links = Rand, rechts = Rand, unten = LaufH + Rand;
            if (quer)
            {
                Spalten(s.links, Rand, Rand + Spalte, LaufH + Rand, WelleOben + Rand);
                Spalten(s.rechts, g.x - Rand - Spalte, g.x - Rand, LaufH + Rand, WelleOben + Rand);
                s.unten.gameObject.SetActive(false);
                s.links.gameObject.SetActive(true);
                s.rechts.gameObject.SetActive(true);
                for (int i = 0; i < s.banner.Count; i++)
                {
                    var b = s.banner[i].rt;
                    b.SetParent(i < 2 ? s.links : s.rechts, false);
                    b.gameObject.SetActive(true);
                    b.anchorMin = new Vector2(0f, i % 2 == 0 ? 0.5f : 0f);
                    b.anchorMax = new Vector2(1f, i % 2 == 0 ? 1f : 0.5f);
                    b.offsetMin = new Vector2(0f, i % 2 == 0 ? Rand * 0.5f : 0f);
                    b.offsetMax = new Vector2(0f, i % 2 == 0 ? 0f : -Rand * 0.5f);
                }
                links = rechts = Spalte + Rand * 2f;
            }
            else
            {
                s.unten.anchorMin = Vector2.zero;
                s.unten.anchorMax = new Vector2(1f, 0f);
                s.unten.pivot = new Vector2(0.5f, 0f);
                s.unten.offsetMin = new Vector2(Rand, LaufH + Rand);
                s.unten.offsetMax = new Vector2(-Rand, LaufH + Rand + UntenH);
                s.unten.gameObject.SetActive(true);
                s.links.gameObject.SetActive(false);
                s.rechts.gameObject.SetActive(false);
                for (int i = 0; i < s.banner.Count; i++)
                {
                    var b = s.banner[i].rt;
                    b.SetParent(s.unten, false);
                    b.gameObject.SetActive(i < 2);
                    b.anchorMin = new Vector2(i == 0 ? 0f : 0.5f, 0f);
                    b.anchorMax = new Vector2(i == 0 ? 0.5f : 1f, 1f);
                    b.offsetMin = new Vector2(i == 0 ? 0f : Rand * 0.5f, 0f);
                    b.offsetMax = new Vector2(i == 0 ? -Rand * 0.5f : 0f, 0f);
                }
                unten += UntenH + Rand;
            }
            Strecke(s.mitte, links, rechts, unten, WelleOben);
            float w = g.x - links - rechts, h = g.y - WelleOben - unten;

            // Kopfbereich: Logo mit Welle, Sticker links und rechts daneben
            float y = quer ? 14f : 160f;
            float logoH = quer ? 200f : 230f;
            float logoB = Mathf.Min(w - (quer ? 520f : 220f), 1250f);
            // So breit wie der Schriftzug (die Welle sitzt dann direkt davor)
            float pw = s.logo.GetPreferredValues(s.logo.text, 9999f, logoH).x * (logoH * 0.78f / Mathf.Max(1f, s.logo.fontSize));
            logoB = Mathf.Clamp(pw + 90f, 400f, logoB);
            var logo = (RectTransform)s.logo.rectTransform.parent;
            RioUi.Platz(logo, new Vector2(0.5f, 1f), new Vector2(85f, -y), new Vector2(logoB, logoH));
            int n = s.mittelTeile.Count;
            for (int i = 0; i < n; i++)
            {
                var t = s.mittelTeile[i];
                float gr = quer ? 150f : 130f;
                Vector2 pos;
                if (quer) pos = i == 0 ? new Vector2(-w * 0.5f + 110f, -y - 90f) : i == 1 ? new Vector2(w * 0.5f - 110f, -y - 70f) : new Vector2(w * 0.5f - 95f, -y - 262f);
                // Hoch: alle drei ueber dem Logo (darunter stehen Sterne und Slogan)
                else pos = i == 0 ? new Vector2(-w * 0.5f + 100f, -14f) : i == 1 ? new Vector2(-w * 0.12f, -4f) : new Vector2(w * 0.5f - 110f, -12f);
                RioUi.Platz(t, new Vector2(0.5f, 1f), pos, new Vector2(gr, gr));
            }
            y += logoH + (quer ? 6f : 20f);

            // Sterne und Zaehler in einer Reihe
            RioUi.Platz(s.sterne, new Vector2(0.5f, 1f), new Vector2(-185f, -y), new Vector2(440f, 44f));
            RioUi.Platz(s.zaehlerBlock, new Vector2(0.5f, 1f), new Vector2(240f, -y), new Vector2(330f, 44f));
            y += 56f;
            // Quer steht rechts neben dem Slogan ein Sticker: Platz lassen
            RioUi.Platz(s.slogan.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2(Mathf.Min(w - (quer ? 380f : 40f), 1300f), 44f));
            y += quer ? 56f : 70f;
            float boxB = Mathf.Min(980f, w - 60f);
            RioUi.Platz(s.suchBox, new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2(boxB, 92f));
            y += 108f;
            RioUi.Platz(s.suchKnoepfe, new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2(660f, 96f));
            y += quer ? 122f : 150f;

            // Kacheln (Lesezeichen und Werbung): so viele je Reihe wie passen, mittig
            float kb = 220f, kh = 196f, abstand = 26f;
            int k = s.kacheln.childCount;
            float frei = h - y - 10f;
            // Die Zahl je Reihe waehlen, bei der die Kacheln am groessten werden und trotzdem
            // in Breite und Hoehe passen (sonst ragt die letzte Reihe in die Werbung)
            int proReihe = 1;
            float sk = 0f;
            for (int pr = 1; pr <= Mathf.Max(1, k); pr++)
            {
                int rh = Mathf.CeilToInt(k / (float)pr);
                float skB = (w - 40f + abstand) / (pr * (kb + abstand));
                float skH = rh > 0 ? frei / (rh * (kh + abstand)) : 9f;
                float sc = Mathf.Min(Mathf.Min(skB, skH), quer ? 1.15f : 1.3f);
                if (sc > sk + 0.001f)
                {
                    sk = sc;
                    proReihe = pr;
                }
            }
            sk = Mathf.Max(0.5f, sk);
            int reihen = Mathf.CeilToInt(k / (float)proReihe);
            RioUi.Platz(s.kacheln, new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2((kb + abstand) * proReihe, reihen * (kh + abstand)));
            s.kacheln.localScale = new Vector3(sk, sk, 1f);
            for (int i = 0; i < k; i++)
            {
                var t = (RectTransform)s.kacheln.GetChild(i);
                int reihe = i / proReihe, spalte = i % proReihe;
                int inReihe = Mathf.Min(proReihe, k - reihe * proReihe);
                float x = (spalte - (inReihe - 1) * 0.5f) * (kb + abstand);
                t.anchorMin = t.anchorMax = new Vector2(0.5f, 1f);
                t.pivot = new Vector2(0.5f, 1f);
                t.anchoredPosition = new Vector2(x, -reihe * (kh + abstand));
            }
        }
    }
}
