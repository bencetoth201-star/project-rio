using System;
using System.Collections.Generic;
using Rio.Inventar;
using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Motif = Rio.Handy.RioPanorama.Motif;

namespace Rio.Handy
{
    /// <summary>
    /// Submundo (privat, .sub): Rahmen mit schmaler Seitenleiste, Krypto-Leiste
    /// oben auf jeder Seite und rotem YAFW-Banner; Startseite mit Suche und
    /// Kategorien; Ansichten Messages, My Account, Settings. Dazu die
    /// Bau-Helfer fuer alle eigenen Seiten (auch RioWave: Banco, Casino, Wetter):
    /// Inhalt wird als Liste gebaut und bei Aenderungen neu gebaut.
    /// </summary>
    public partial class RioAppBrowser
    {
        static Color C(int rgb) => RioHandyFarben.Hex(rgb);
        static Color Rot => C(0xCD163B);
        static Color Nacht => C(0x0C0B0F);
        static Color Grau => C(0x23212A);
        static Color Silber => C(0xB4B0BC);
        static Color Hell => C(0xEEEAF2);
        static Color Blau => C(0x073EAE);
        static Color Braun => C(0x5E4A3C);
        static Color Gruen => C(0x2F8F5B);
        static Color Tinte => C(0x2F241F);
        const TextAlignmentOptions Center = TextAlignmentOptions.Center;
        const TextAlignmentOptions Rechts = TextAlignmentOptions.MidlineRight;
        const float LeisteH = 74f, YafwH = 62f;

        string _detail = "", _suche = "";
        string _startAnsicht;
        bool _tippen, _hoch;
        Keyboard _tasten;
        TMP_Text _feld;
        int _minute, _woche, _stand, _leisteStand;
        string _meldung;
        RectTransform _blatt;
        RioHandyListe _liste;
        float _y;
        CanvasGroup _motion;
        float _entrance;

        static readonly string[] Kategorien = { "Weapons", "Drugs", "Money", "Data", "Misc" };
        static readonly string[] Ansichten = { "", "Categories", "Messages", "Account", "Settings" };
        static readonly string[] AnsichtNamen = { "Home", "Categories", "Messages", "My Account", "Settings" };
        static readonly string[] AnsichtSymbole = { "Home", "App_Galerie", "App_Nachrichten", "App_Kontakte", "App_Einstellungen" };

        static RioVollbild.Farben SubFarben() => new RioVollbild.Farben
        {
            grund = C(0x0C0B0F), flaeche = C(0x16151B), karte = C(0x1F1D25), karteHell = C(0x2A2731),
            braun = C(0x3A1620), braunHell = C(0x5A1E2C), text = C(0xE6E2EA), textLeise = C(0x9C97A6),
            gruen = C(0x3FAE6E), rot = C(0xE0284A),
        };

        // ------------------------------------------------ Leiste (Adresse, Knoepfe) im Submundo-Stil

        void PortalLeiste(Image feld, Image warn)
        {
            _kontoPille.gameObject.SetActive(false);
            _chrome.Find("Grund").GetComponent<Image>().color = Nacht;
            _chrome.Find("Licht").GetComponent<Image>().color = RioUi.A(Color.white, .02f);
            feld.color = Grau;
            warn.sprite = daten.marke;
            warn.color = Rot;
            _adresse.color = Hell;
            _ladeText.color = Silber;
            _ladeSchirm.Find("Grund").GetComponent<Image>().color = Nacht;
            _ladeDreher.GetComponent<Image>().color = _ladeBalken.color = Rot;
            foreach (var k in new[] { _zurueck, _vor, _neu, _stern, _zu })
            {
                RioVollbild.KnopfFarbe(k, k == _zu ? Rot : Grau);
                k.icon.color = Color.white;
            }
        }

        // ------------------------------------------------ Rahmen: Hintergrund, Krypto-Leiste, YAFW, Seitenleiste

        void SubRahmenBauen(Seite s)
        {
            RioUi.Strecken(RioUi.Bild("Grund", s.root, RioUi.Weiss, Nacht).rectTransform);
            // Rio bei Nacht als rot-schwarze Silhouette, ruhig und leise im Hintergrund
            var bg = RioUi.Kind("Silhouette", s.root);
            bg.anchorMin = Vector2.zero;
            bg.anchorMax = new Vector2(1f, 0.6f);
            bg.offsetMin = bg.offsetMax = Vector2.zero;
            bg.gameObject.AddComponent<CanvasGroup>().alpha = 0.42f;
            var bild = RioUi.Kind("Rio", bg).gameObject.AddComponent<RioPanorama>();
            bild.motif = Motif.Night;
            bild.raycastTarget = false;
            RioUi.Strecken(bild.rectTransform);
            var schatten = RioUi.Bild("Nebel", s.root, RioUi.Verlauf, RioUi.A(Nacht, 0.92f));
            RioUi.Strecken(schatten.rectTransform);

            // Inhalt (rechts der Seitenleiste, unter den Leisten)
            s.inhalt = RioUi.Kind("Inhalt", s.root);
            s.inhaltGrund = s.inhalt;

            // Seitenleiste
            s.links = RioUi.Kind("Seitenleiste", s.root);
            Leinwand(s.links);
            RioUi.Strecken(RioUi.Bild("Grund", s.links, RioUi.Weiss, C(0x09080C)).rectTransform);
            var kante = RioUi.Bild("Kante", s.links, RioUi.Weiss, RioUi.A(Rot, 0.55f));
            kante.rectTransform.anchorMin = new Vector2(1f, 0f);
            kante.rectTransform.anchorMax = Vector2.one;
            kante.rectTransform.pivot = new Vector2(1f, 0.5f);
            kante.rectTransform.sizeDelta = new Vector2(2f, 0f);
            for (int i = 0; i < Ansichten.Length; i++)
            {
                int n = i;
                var k = RioVollbild.KnopfMitTreffer("Ansicht" + i, s.links, C(0x09080C), AnsichtNamen[i],
                    i == 0 ? daten.marke : RioVollbild.Symbol(AnsichtSymbole[i]), 22f, 44f);
                k.text.alignment = TextAlignmentOptions.Bottom;
                k.text.rectTransform.offsetMin = new Vector2(4f, 8f);
                k.text.rectTransform.offsetMax = new Vector2(-4f, 0f);
                k.icon.color = Silber;
                k.text.color = Silber;
                // Symbol mittig ueber der Beschriftung (RioUi.Knopf setzt es links daneben)
                var ir = k.icon.rectTransform;
                ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0.5f, 0.62f);
                ir.anchoredPosition = Vector2.zero;
                k.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => AnsichtWaehlen(Ansichten[n]);
                s.seitenKnoepfe.Add(k.rt);
            }

            // Krypto-Leiste oben: alle Coins mit Kurs in R$ und Pfeil
            s.kopf = RioUi.Kind("Krypto", s.root);
            Leinwand(s.kopf);
            RioUi.Strecken(RioUi.Bild("Grund", s.kopf, RioUi.Weiss, C(0x060508)).rectTransform);
            var linie = RioUi.Bild("Linie", s.kopf, RioUi.Weiss, RioUi.A(Rot, 0.7f));
            linie.rectTransform.anchorMin = Vector2.zero;
            linie.rectTransform.anchorMax = new Vector2(1f, 0f);
            linie.rectTransform.pivot = new Vector2(0.5f, 0f);
            linie.rectTransform.sizeDelta = new Vector2(0f, 2f);
            int n2 = RioGeld.Coins;
            s.kurse = new TextMeshProUGUI[n2];
            s.pfeile = new Image[n2];
            for (int i = 0; i < n2; i++)
            {
                var feld = RioUi.Kind("Coin" + i, s.kopf);
                var badge = RioUi.Bild("Muenze", feld, RioUi.Kreis, RioGeld.CoinFarbe(i));
                RioUi.Platz(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(44f, 44f));
                var kz = RioUi.Text("Kuerzel", badge.rectTransform, 17f, RioSchrift.Titel, Nacht, TextAlignmentOptions.Center, false);
                RioUi.Strecken(kz.rectTransform);
                kz.text = "<b>" + RioGeld.Kuerzel(i) + "</b>";
                var t = RioUi.Text("Kurs", feld, 26f, RioSchrift.Zahl, Hell, TextAlignmentOptions.MidlineLeft, false);
                RioUi.Strecken(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(68f, 0f);
                t.rectTransform.offsetMax = new Vector2(-46f, 0f);
                t.enableAutoSizing = true;
                t.fontSizeMin = 16f;
                t.fontSizeMax = 26f;
                s.kurse[i] = t;
                var pf = RioUi.Bild("Pfeil", feld, RioNetGrafik.Sprite(RioNetGrafik.Form.Pfeil), Color.white);
                pf.preserveAspect = true;
                // Sitzt direkt hinter dem Kurs (x wird in KryptoLeisteSetzen nachgezogen)
                RioUi.Platz(pf.rectTransform, new Vector2(0f, 0.5f), new Vector2(240f, -10f), new Vector2(28f, 28f));
                s.pfeile[i] = pf;
            }

            // YOU ARE FUCKED WEEKEND: grosses rotes Banner unter der Leiste
            s.yafw = RioUi.Kind("YAFW", s.root);
            Leinwand(s.yafw);
            var yb = RioUi.Bild("Grund", s.yafw, RioUi.Weiss, C(0xB0001E));
            RioUi.Strecken(yb.rectTransform);
            var yt = RioUi.Text("Text", s.yafw, 34f, RioSchrift.Titel, Color.white, TextAlignmentOptions.Center, false);
            RioUi.Strecken(yt.rectTransform, 6f);
            yt.text = "<b>YOU ARE FUCKED WEEKEND</b>   ·   all coins crashed   ·   hold or cry";
            yt.enableAutoSizing = true;
            yt.fontSizeMin = 18f;
            yt.fontSizeMax = 34f;
            s.effekte.Add(new Effekt { art = Art.Blinken, g = yb, c1 = C(0xB0001E), c2 = C(0x5A000F), tempo = 0.9f });
            KryptoLeisteSetzen(s);
        }

        void SubAnordnen(Seite s)
        {
            var g = _flaeche.rect.size;
            bool hoch = g.x < g.y * 1.15f;
            float seite = hoch ? 132f : 176f;
            bool yafw = RioGeld.YAFW;
            float oben = LeisteH + (yafw ? YafwH : 0f);
            Oben(s.kopf, LeisteH).anchoredPosition = Vector2.zero;
            s.yafw.gameObject.SetActive(yafw);
            Oben(s.yafw, YafwH).anchoredPosition = new Vector2(0f, -LeisteH);
            Spalten(s.links, 0f, seite, 0f, oben);
            Strecke(s.inhalt, seite, 0f, 0f, oben);

            // Coins gleichmaessig; im Hochformat zwei Reihen waeren zu hoch: nur Kuerzel und Kurs
            int n = s.kurse.Length;
            for (int i = 0; i < n; i++)
            {
                var f = (RectTransform)s.kurse[i].transform.parent;
                f.anchorMin = new Vector2(i / (float)n, 0f);
                f.anchorMax = new Vector2((i + 1) / (float)n, 1f);
                f.offsetMin = new Vector2(4f, 4f);
                f.offsetMax = new Vector2(-4f, -2f);
            }
            KryptoLeisteSetzen(s);

            float h = Mathf.Min(126f, (g.y - oben - 40f) / s.seitenKnoepfe.Count);
            for (int i = 0; i < s.seitenKnoepfe.Count; i++)
            {
                var k = s.seitenKnoepfe[i];
                k.anchorMin = new Vector2(0f, 1f);
                k.anchorMax = new Vector2(1f, 1f);
                k.pivot = new Vector2(0.5f, 1f);
                k.offsetMin = new Vector2(10f, -20f - (i + 1) * h + 6f);
                k.offsetMax = new Vector2(-12f, -20f - i * h - 6f);
            }
            SeitenleisteMarkieren(s);
        }

        void SeitenleisteMarkieren(Seite s)
        {
            for (int i = 0; i < s.seitenKnoepfe.Count; i++)
            {
                bool an = s.start && _detail == Ansichten[i];
                var b = s.seitenKnoepfe[i].GetComponent<Image>();
                if (b != null) b.color = an ? C(0x2A0C14) : C(0x09080C);
                // Nur Schrift und Symbol: der Glanz bleibt durchsichtig
                foreach (var g in s.seitenKnoepfe[i].GetComponentsInChildren<Graphic>())
                    if (g is TMP_Text || g.name == "Icon") g.color = an ? Rot : Silber;
            }
        }

        void KryptoLeisteSetzen(Seite s)
        {
            if (s.kurse == null) return;
            for (int i = 0; i < s.kurse.Length && i < RioGeld.Coins; i++)
            {
                float tr = RioGeld.Trend(i);
                s.kurse[i].text = "<size=72%><color=#9C97A6>" + RioGeld.Coin(i) + "</color></size>\n" + RioGeld.Real((double)RioGeld.Kurs(i));
                bool rauf = tr >= 0f;
                var t = s.kurse[i];
                float breite = ((RectTransform)t.transform.parent).rect.width - 68f - 46f;
                float pw = t.GetPreferredValues(RioGeld.Real((double)RioGeld.Kurs(i))).x * (t.fontSize / Mathf.Max(1f, t.fontSizeMax));
                s.pfeile[i].rectTransform.anchoredPosition = new Vector2(68f + Mathf.Clamp(pw, 0f, Mathf.Max(0f, breite)) + 26f, -10f);
                s.pfeile[i].color = rauf ? C(0x3FD07A) : C(0xFF3B55);
                s.pfeile[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, rauf ? 90f : -90f);
            }
        }

        void AnsichtWaehlen(string ansicht)
        {
            if (_laedt || _popupOffen || Host.FrageOffen) return;
            Host.Klick();
            if (_aktiv != null && _aktiv.start)
            {
                _suche = "";
                Detail(ansicht);
                return;
            }
            _startAnsicht = ansicht;
            Gehe(StartAdresse);
        }

        // ------------------------------------------------ Suchen (Tastatur)

        string VerlaufKey => ProfilKey + "Verlauf";
        List<string> Verlauf()
        {
            var ziele = new List<string>();
            foreach (var a in PlayerPrefs.GetString(VerlaufKey, "").Split('|'))
                if (daten.Seite(a) && !ziele.Contains(a)) ziele.Add(a);
            return ziele;
        }

        void Merken(Seite s)
        {
            if (!s.theme) return;
            var ziele = Verlauf();
            ziele.Remove(s.adresse);
            ziele.Insert(0, s.adresse);
            PlayerPrefs.SetString(VerlaufKey, string.Join("|", ziele));
            PlayerPrefs.Save();
        }

        void OnDisable() => Schreiben(false);
        void Schreiben(bool an)
        {
            if (!an && !_tippen && _tasten == null) return;
            if (_tasten != null) _tasten.onTextInput -= Zeichen;
            _tasten = an ? Keyboard.current : null;
            if (_tasten != null) _tasten.onTextInput += Zeichen;
            _tippen = an;
            FeldText();
        }

        void FeldText()
        {
            if (_feld) _feld.text = _suche.Length == 0 && !_tippen ? "Search the private directory" : _suche + (_tippen ? " |" : "");
        }

        void Zeichen(char c)
        {
            if (!_tippen || _suche.Length >= 36 || !(char.IsLetterOrDigit(c) || " .-".Contains(c))) return;
            _suche += c;
            FeldText();
        }

        /// <summary>Tastatur fuer das Suchfeld (hat Vorrang vor den Handy-Tasten).</summary>
        public bool Tastatur(Keyboard kb)
        {
            if (!_tippen || kb == null) return false;
            if (kb.escapeKey.wasPressedThisFrame || Gamepad.current?.buttonEast.wasPressedThisFrame == true) Schreiben(false);
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Suche();
            else if (kb.backspaceKey.wasPressedThisFrame && _suche.Length > 0)
            {
                _suche = _suche.Substring(0, _suche.Length - 1);
                FeldText();
            }
            return true;
        }

        void Suche()
        {
            Schreiben(false);
            Detail(_suche.Trim().Length == 0 ? "" : "Search");
        }

        bool DetailZurueck()
        {
            if (_tippen) { Schreiben(false); return true; }
            if (_detail.Length == 0) return false;
            Detail(_detail switch
            {
                "Pay" => "Send",
                "SendTo" => "Send",
                "SendAmount" => "SendTo",
                "BuyAmount" or "Sell" => "Buy",
                _ => ""
            });
            return true;
        }

        void Detail(string name)
        {
            Schreiben(false);
            _detail = name;
            if (_aktiv == null) return;
            InhaltBauen(_aktiv);
            if (Portal) SeitenleisteMarkieren(_aktiv);
            Host.FokusPruefen();
        }

        // ------------------------------------------------ Eigener Inhalt: bauen und auffrischen

        /// <summary>Schneller Vergleichswert fuer alles Geld (neu bauen, wenn er sich aendert).</summary>
        static int GeldStand() => unchecked(RioGeld.Kontostand * 31 + RioGeld.Bar * 7 + (int)(RioGeld.Gesamtwert % 1000003) * 3 + CasinoChips * 13);

        static int LeistenStand()
        {
            int h = RioGeld.Woche * 2 + (RioGeld.YAFW ? 1 : 0);
            for (int i = 0; i < RioGeld.Coins; i++) h = unchecked(h * 31 + Mathf.RoundToInt((float)(double)RioGeld.Kurs(i) * 100f));
            return h;
        }

        void Aktualisieren()
        {
            if (_aktiv == null) return;
            // Eigener Vergleichswert fuer die Krypto-Leiste: Ereignisse (Pump, YAFW …) aendern die Woche nicht
            if (Portal && _leisteStand != LeistenStand())
            {
                _leisteStand = LeistenStand();
                KryptoLeisteSetzen(_aktiv);
                if (_aktiv.yafw != null && _aktiv.yafw.gameObject.activeSelf != RioGeld.YAFW) SubAnordnen(_aktiv);
            }
            if (_aktiv.eigenFlaeche == null)
            {
                _woche = RioGeld.Woche;
                return;
            }
            AnimatePage();
            CasinoJedesbild();
            if (_aktiv.theme && _aktiv.theme.eigen == RioNetEigen.Wetter && _minute != RioUhr.Gesamtminuten) WetterText();
            if (_stand != GeldStand() || _woche != RioGeld.Woche || _meldung != RioGeld.Nachricht)
                if (!Host.FrageOffen && !_tippen && !CasinoLaeuft) InhaltBauen(_aktiv);
        }

        static void Platzieren(RectTransform rt, float links, float rechts, float y, float hoehe, float rand = 0)
        {
            rt.anchorMin = new Vector2(links, 1);
            rt.anchorMax = new Vector2(rechts, 1);
            rt.pivot = new Vector2(.5f, .5f);
            rt.offsetMin = new Vector2(rand, -y - hoehe);
            rt.offsetMax = new Vector2(-rand, -y);
        }

        static Image Block(Transform eltern, Color farbe, float a, float b, float y, float h, bool rund = false)
        {
            var bild = RioUi.Bild("Flaeche", eltern, rund ? RioHandyMittel.Da.rundGross : RioUi.Weiss, farbe);
            if (rund) bild.type = Image.Type.Sliced;
            Platzieren(bild.rectTransform, a, b, y, h);
            return bild;
        }

        TMP_Text Textfeld(string text, int groesse, Color farbe, float a, float b, float y, float h,
                          TextAlignmentOptions anker = TextAlignmentOptions.MidlineLeft)
        {
            var t = RioUi.Text("Zeile", _blatt, groesse, RioSchrift.Text, farbe, anker, false);
            t.text = text;
            t.enableAutoSizing = true;
            t.fontSizeMin = 18;
            t.fontSizeMax = groesse;
            Platzieren(t.rectTransform, a, b, y, h, 8);
            return t;
        }

        /// <summary>Knopf (mind. 48 dp hoch) mit weichen Ecken; tut nichts, solange Pop-up/Frage offen.</summary>
        RioKnopf Taste(string text, Action tun, Color farbe, float a, float b, float y, float h = 98, int size = 34)
        {
            var k = RioVollbild.KnopfMitTreffer(text, _blatt, farbe, text, null, size);
            Platzieren(k.rt, a, b, y, Mathf.Max(h, 72f), 7);
            k.bild.sprite = RioHandyMittel.Da.rund;
            k.bild.type = Image.Type.Sliced;
            k.text.color = RioUi.Kontrast(farbe);
            var treffer = k.rt.GetComponent<RioHandyKnopf>();
            treffer.Gedrueckt += () => { if (!_laedt && !_popupOffen && !Host.FrageOffen && treffer.isActiveAndEnabled) tun(); };
            if (!_aktiv.ersterKnopf) _aktiv.ersterKnopf = treffer;
            return k;
        }

        RioPanorama Artwork(Motif motif, float a, float b, float y, float h, int paint = 0, Transform parent = null)
        {
            var art = RioUi.Kind(motif.ToString(), parent ? parent : _blatt).gameObject.AddComponent<RioPanorama>();
            art.motif = motif;
            art.paint = paint;
            art.raycastTarget = false;
            Platzieren(art.rectTransform, a, b, y, h);
            return art;
        }

        TMP_Text Heading(string title, string note, Color farbe, Color leise)
        {
            Textfeld("<b>" + title + "</b>", 54, farbe, .005f, .62f, _y, 82);
            var label = Textfeld(note, 29, leise, .62f, .995f, _y, 82, Rechts);
            _y += 100;
            return label;
        }

        void Description(string copy, Color farbe, float height = 110)
        {
            var t = Textfeld(copy, 34, farbe, .02f, .98f, _y, height);
            t.textWrappingMode = TextWrappingModes.Normal;
            _y += height + 18;
        }

        void InhaltBauen(Seite s)
        {
            var f = s.eigenFlaeche;
            if (f == null) return;
            _chartReveal = null;
            _wetter = null;
            CasinoVergessen();
            _stand = GeldStand();
            _woche = RioGeld.Woche;
            _meldung = RioGeld.Nachricht;
            s.ersterKnopf = null;
            s.gebautBild = Time.frameCount;
            for (int i = f.childCount - 1; i >= 0; i--)
            {
                var kind = f.GetChild(i).gameObject;
                kind.SetActive(false);
                Destroy(kind);
            }
            _hoch = f.rect.width < 1150f;
            _liste = RioVollbild.Liste("Seiteninhalt", f);
            _blatt = _liste.inhalt;
            float breit = Portal ? 1560f : s.theme && s.theme.sauber ? 1500f : 1700f;
            float rand = Mathf.Max(Portal ? 26f : 18f, (f.rect.width - breit) / 2f);
            _liste.Rt.offsetMin = new Vector2(rand, 0f);
            _liste.Rt.offsetMax = new Vector2(-rand, 0f);
            _y = 26;
            if (Portal)
            {
                if (s.start) SubStart();
                else if (s.theme && s.theme.eigen == RioNetEigen.Wallet) Wallet();
                else KeineTreffer();
            }
            else if (s.theme)
            {
                switch (s.theme.eigen)
                {
                    case RioNetEigen.Banco: Banco(); break;
                    case RioNetEigen.Casino: Casino(); break;
                    case RioNetEigen.Wetter: Wetter(); break;
                }
            }
            _liste.Hoehe(_y + 36);
            _motion = _blatt.gameObject.AddComponent<CanvasGroup>();
            _entrance = Time.unscaledTime;
            AnimatePage();
            if (!Host.FrageOffen && !_popupOffen && s.ersterKnopf && _aktiv == s) Host.FokusAuf(s.ersterKnopf);
        }

        RectMask2D _chartReveal;

        void AnimatePage()
        {
            float t = Time.unscaledTime;
            if (_chartReveal)
            {
                float p = Mathf.SmoothStep(0, 1, (t - _entrance) / .58f);
                _chartReveal.padding = new Vector4(0, 0, (1 - p) * _chartReveal.rectTransform.rect.width, 0);
                if (p >= 1) _chartReveal = null;
            }
            // Ruhig einblenden (Submundo: kalt und langsam, RioWave: schnell)
            if (_motion && (_motion.alpha < 1f || t - _entrance < .2f))
            {
                float p = Mathf.Clamp01((t - _entrance) / (Portal ? .42f : .16f));
                _motion.alpha = .2f + .8f * (1 - (1 - p) * (1 - p));
            }
        }

        // ------------------------------------------------ Submundo-Startseite und Ansichten

        static string SiteLabel(RioSiteTheme site) => site ? site.kurzName : "404";

        void SubStart()
        {
            switch (_detail)
            {
                case "Messages": Nachrichten(); return;
                case "Account": Konto(); return;
                case "Settings": Einstellungen(); return;
            }
            float h = _hoch ? 300 : 250;
            // Grosses Logo: rotes S, scharf, dazu der Schriftzug
            float y = _y + 6;
            var logo = RioUi.Bild("Marke", _blatt, daten.marke, Rot);
            logo.preserveAspect = true;
            Platzieren(logo.rectTransform, _hoch ? .02f : .16f, _hoch ? .2f : .27f, y, 150);
            var title = Textfeld("<b>SUB<color=#CD163B>MUNDO</color></b>", 128, Hell, _hoch ? .2f : .275f, .98f, y - 6, 160);
            title.characterSpacing = 6f;
            Textfeld("P R I V A T E   D I R E C T O R Y    ·    .sub only", 24, Silber, _hoch ? .2f : .28f, .98f, y + 150, 40);
            _y += h - 40;
            float m = _hoch ? 0f : .1f;
            Block(_blatt, C(0x15131A), m, 1 - m, _y - 6, 110, true);
            var field = Taste("Search field", () => Schreiben(true), C(0x1E1B23), m, .74f, _y, 98, 34);
            _feld = field.text;
            _feld.alignment = TextAlignmentOptions.MidlineLeft;
            _feld.fontStyle = FontStyles.Normal;
            _feld.color = Silber;
            FeldText();
            Taste("Search", Suche, Rot, .74f, 1 - m, _y, 98, 32);
            _y += 130;

            if (_detail == "Search" || _detail.StartsWith("Cat:", StringComparison.Ordinal))
            {
                var results = new List<RioSiteTheme>();
                string kat = _detail.StartsWith("Cat:", StringComparison.Ordinal) ? _detail.Substring(4) : null;
                foreach (var site in daten.seiten)
                    if (site && (kat != null ? site.kategorie == kat : Enthaelt(site.kurzName + " " + site.adresse + " " + site.beschreibung + " " + site.kategorie)))
                        results.Add(site);
                Textfeld(kat != null ? kat : "Results for “" + _suche.Trim() + "”", 40, Hell, .005f, .96f, _y, 70);
                _y += 84;
                if (results.Count == 0) KeineTreffer();
                else Verzeichnis(results);
                return;
            }

            // Kategorien
            Textfeld("CATEGORIES", 26, C(0xF5BAC7), .005f, .6f, _y, 50);
            _y += 58;
            int cols = _hoch ? 3 : 5;
            float kh = _hoch ? 190 : 210;
            for (int i = 0; i < Kategorien.Length; i++)
            {
                string kat = Kategorien[i];
                float a = (i % cols) / (float)cols, b = a + 1f / cols;
                float ky = _y + (i / cols) * kh;
                var k = Taste(kat, () => KategorieOeffnen(kat), C(0x17151C), a, b, ky, kh - 16, 34);
                k.text.alignment = TextAlignmentOptions.Bottom;
                k.text.rectTransform.offsetMin = new Vector2(8f, 14f);
                KategorieSymbol(k.rt, i, kh - 16);
            }
            _y += ((Kategorien.Length + cols - 1) / cols) * kh + 14;

            if (_detail == "Categories")
            {
                foreach (var kat in Kategorien)
                {
                    var l = new List<RioSiteTheme>();
                    foreach (var site in daten.seiten) if (site && site.kategorie == kat) l.Add(site);
                    if (l.Count == 0) continue;
                    Textfeld(kat.ToUpperInvariant(), 28, C(0xF5BAC7), .005f, .6f, _y, 50);
                    _y += 56;
                    Verzeichnis(l);
                }
                return;
            }

            Textfeld("DIRECTORY", 26, C(0xF5BAC7), .005f, .54f, _y, 50);
            Textfeld("no ads · no logs · no refunds", 24, C(0x6F6A78), .5f, .995f, _y, 50, Rechts);
            _y += 58;
            Verzeichnis(daten.seiten);
        }

        void KategorieOeffnen(string kat)
        {
            RioSiteTheme einzig = null;
            int n = 0;
            foreach (var site in daten.seiten)
                if (site && site.kategorie == kat) { einzig = site; n++; }
            if (n == 1) Gehe(einzig.adresse);
            else Detail("Cat:" + kat);
        }

        // Gezeichnete Kategorie-Symbole: Waffen (Fadenkreuz), Drogen (Pille), Geld (Muenze), Daten (Akte), Sonstiges (Schluessel)
        void KategorieSymbol(RectTransform k, int i, float h)
        {
            var feld = RioUi.Kind("Symbol", k);
            feld.anchorMin = new Vector2(0.5f, 1f);
            feld.anchorMax = new Vector2(0.5f, 1f);
            feld.pivot = new Vector2(0.5f, 1f);
            feld.sizeDelta = new Vector2(96f, 96f);
            feld.anchoredPosition = new Vector2(0f, -18f);
            Image Teil(Sprite sp, Color c, Vector2 pos, Vector2 g, float dreh = 0f)
            {
                var b = RioUi.Bild("Teil", feld, sp, c);
                RioUi.Platz(b.rectTransform, new Vector2(0.5f, 0.5f), pos, g);
                b.rectTransform.localEulerAngles = new Vector3(0f, 0f, dreh);
                b.raycastTarget = false;
                return b;
            }
            var rund = RioNetGrafik.Sprite(RioNetGrafik.Form.Rund);
            switch (i)
            {
                case 0:
                    Teil(RioNetGrafik.Sprite(RioNetGrafik.Form.Kreis), Rot, Vector2.zero, new Vector2(84f, 84f));
                    Teil(RioUi.Weiss, Rot, Vector2.zero, new Vector2(6f, 96f));
                    Teil(RioUi.Weiss, Rot, Vector2.zero, new Vector2(96f, 6f));
                    Teil(RioUi.Kreis, Hell, Vector2.zero, new Vector2(14f, 14f));
                    break;
                case 1:
                    var p1 = Teil(rund, Rot, new Vector2(-16f, 0f), new Vector2(52f, 40f), 35f);
                    p1.type = Image.Type.Sliced;
                    var p2 = Teil(rund, Silber, new Vector2(16f, 0f), new Vector2(52f, 40f), 35f);
                    p2.type = Image.Type.Sliced;
                    Teil(RioUi.Kreis, C(0xE6E2EA), new Vector2(30f, -30f), new Vector2(26f, 26f));
                    break;
                case 2:
                    Teil(RioUi.Kreis, C(0xF5B83A), Vector2.zero, new Vector2(86f, 86f));
                    Teil(RioUi.Kreis, C(0xC98A1E), Vector2.zero, new Vector2(64f, 64f));
                    var zeichen = RioUi.Text("Zeichen", feld, 34f, RioSchrift.Titel, C(0xFFE7A6), TextAlignmentOptions.Center, false);
                    RioUi.Strecken(zeichen.rectTransform);
                    zeichen.text = "<b>R$</b>";
                    break;
                case 3:
                    Teil(RioUi.Weiss, C(0xC9A66B), new Vector2(0f, -4f), new Vector2(76f, 84f));
                    Teil(RioUi.Weiss, C(0xF4EFE6), new Vector2(4f, -8f), new Vector2(60f, 70f));
                    for (int j = 0; j < 4; j++) Teil(RioUi.Weiss, C(0x6F6A78), new Vector2(4f, 12f - j * 14f), new Vector2(44f, 4f));
                    Teil(RioUi.Weiss, Rot, new Vector2(10f, -30f), new Vector2(40f, 12f), -8f);
                    break;
                default:
                    Teil(RioNetGrafik.Sprite(RioNetGrafik.Form.Kreis), Silber, new Vector2(-18f, 14f), new Vector2(48f, 48f));
                    Teil(RioUi.Weiss, Silber, new Vector2(16f, -10f), new Vector2(64f, 10f), -40f);
                    Teil(RioUi.Weiss, Silber, new Vector2(30f, -34f), new Vector2(10f, 20f), -40f);
                    Teil(RioUi.Weiss, Silber, new Vector2(42f, -22f), new Vector2(10f, 16f), -40f);
                    break;
            }
        }

        bool Enthaelt(string text) => System.Globalization.CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            text, _suche.Trim(), System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;

        /// <summary>Verzeichnis der Submundo-Seiten: Symbol, Name, Zeile, Zahlarten.</summary>
        void Verzeichnis(IList<RioSiteTheme> sites)
        {
            int cols = _hoch ? 1 : 2;
            float h = 150;
            int n = 0;
            for (int i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                if (!site) continue;
                float a = (n % cols) / (float)cols, b = a + 1f / cols;
                float y = _y + (n / cols) * (h + 14);
                string adr = site.adresse;
                var k = Taste(site.kurzName, () => Gehe(adr), C(0x141218), a, b, y, h, 40);
                k.text.alignment = TextAlignmentOptions.TopLeft;
                k.text.rectTransform.offsetMin = new Vector2(150f, 16f);
                k.text.rectTransform.offsetMax = new Vector2(-16f, -20f);
                k.text.color = Hell;
                var icon = RioUi.Bild("Icon", k.rt, RioVollbild.Symbol(site.symbol), Rot);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                RioUi.Platz(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(90f, 90f));
                var zeile = RioUi.Text("Zeile", k.rt, 26f, RioSchrift.Text, Silber, TextAlignmentOptions.BottomLeft, false);
                RioUi.Strecken(zeile.rectTransform);
                zeile.rectTransform.offsetMin = new Vector2(150f, 18f);
                zeile.rectTransform.offsetMax = new Vector2(-16f, -20f);
                zeile.text = site.beschreibung + "\n<color=#CD163B>" + RioSiteTheme.Normal(site.adresse) + "</color>   <color=#6F6A78>· " + RioZahlung.Liste(site.zahlarten) + "</color>";
                zeile.enableAutoSizing = true;
                zeile.fontSizeMin = 16f;
                zeile.fontSizeMax = 26f;
                n++;
            }
            _y += ((n + cols - 1) / cols) * (h + 14) + 8;
        }

        void Nachrichten()
        {
            Heading("Messages", "Week " + (RioGeld.Woche + 1), Hell, Silber);
            var zeilen = new List<(string, Color)>();
            if (!string.IsNullOrEmpty(RioGeld.Nachricht))
                zeilen.Add(("W" + (RioGeld.NachrichtWoche + 1) + "  ·  <b>MARKET</b>  ·  " + RioGeld.Nachricht, RioGeld.YAFW ? Rot : C(0xF5BAC7)));
            foreach (var e in RioGeld.Eingang) zeilen.Add(("IN   ·  " + e, C(0x7FE0A8)));
            foreach (var e in RioGeld.Ausgang) zeilen.Add(("OUT  ·  " + e, Silber));
            zeilen.Add(("<b>admin</b>  ·  Welcome. Speak little. Pay in cash or crypto. Banco does not exist down here.", Silber));
            zeilen.Add(("<b>admin</b>  ·  Premium stock is shown to trusted members only. Raise your rank.", Silber));
            foreach (var (text, farbe) in zeilen)
            {
                Block(_blatt, C(0x141218), 0, 1, _y, 82, true);
                Textfeld(text, 30, farbe, .015f, .985f, _y, 82);
                _y += 92;
            }
        }

        void Konto()
        {
            Heading("My Account", "member since week 1", Hell, Silber);
            bool aus = PlayerPrefs.GetInt(AusblendenKey, 0) == 1;
            string Wert(long w) => aus ? "R$ •••••" : RioGeld.Real(w);
            Block(_blatt, C(0x141218), 0, 1, _y, 250, true);
            Textfeld("RANK", 24, Silber, .03f, .3f, _y + 16, 40);
            Textfeld("<b>" + (RioRang.Stufe + 1) + "</b>  <size=60%>" + RioRang.Name + "</size>", 64, Hell, .03f, .3f, _y + 56, 90);
            Textfeld("CASH ON HAND", 24, Silber, .34f, .65f, _y + 16, 40);
            Textfeld(Wert(RioGeld.Bar), 46, Hell, .34f, .65f, _y + 56, 90);
            Textfeld("CRYPTO", 24, Silber, .68f, .97f, _y + 16, 40);
            Textfeld(Wert(RioGeld.Gesamtwert), 46, Hell, .68f, .97f, _y + 56, 90);
            Textfeld("WALLET   <color=#CD163B>" + RioGeld.WalletAdresse + "</color>", 24, Silber, .03f, .97f, _y + 170, 50);
            _y += 270;
            Textfeld("PURCHASES", 26, C(0xF5BAC7), .005f, .6f, _y, 50);
            _y += 58;
            int n = 0;
            foreach (var site in daten.seiten)
            {
                if (!site || !site.seite || !(site.seite is RioShopApp shop) || shop.katalog == null) continue;
                foreach (var a in shop.katalog.artikel)
                {
                    if (a == null || !RioKaeufe.Hat(a)) continue;
                    Block(_blatt, C(0x141218), 0, 1, _y, 76, true);
                    Textfeld(RioShopText.English(a).name, 30, Hell, .02f, .7f, _y, 76);
                    Textfeld(site.kurzName, 26, Silber, .7f, .98f, _y, 76, Rechts);
                    _y += 84;
                    n++;
                }
            }
            if (n == 0) Description("Nothing bought down here yet.", Silber, 70);
            Taste("Open wallet", () => Gehe(WalletAdresse()), Rot, 0, 1, _y + 6, 96);
            _y += 116;
        }

        string WalletAdresse()
        {
            foreach (var site in daten.seiten)
                if (site && site.eigen == RioNetEigen.Wallet) return site.adresse;
            return StartAdresse;
        }

        string AusblendenKey => ProfilKey + "Ausblenden";

        void Einstellungen()
        {
            Heading("Settings", "local session", Hell, Silber);
            bool aus = PlayerPrefs.GetInt(AusblendenKey, 0) == 1;
            Taste(aus ? "Show balances in the account view" : "Hide balances in the account view", () =>
            {
                PlayerPrefs.SetInt(AusblendenKey, aus ? 0 : 1);
                PlayerPrefs.Save();
                Detail("Settings");
            }, Grau, 0, 1, _y, 96, 30);
            _y += 112;
            Taste("Clear history", () =>
            {
                PlayerPrefs.DeleteKey(VerlaufKey);
                PlayerPrefs.Save();
                Host.Meldung("History cleared. Nothing happened here.");
            }, Grau, 0, 1, _y, 96, 30);
            _y += 112;
            Taste("Panic button: close the browser", () => Host.Schliessen(true), Rot, 0, 1, _y, 96, 30);
            _y += 120;
            Description("Relays: 3 · Encryption: probably · Logs: we said no.", Silber, 70);
        }

        void KeineTreffer()
        {
            string msg = _detail == "Search" || _detail.StartsWith("Cat:", StringComparison.Ordinal)
                ? "Nothing found. Try another word."
                : "404 · This hidden service is gone.";
            Textfeld(msg, 38, Portal ? Hell : Blau, 0, 1, _y, 100, Center);
            _y += 116;
            Taste("Back home", () => { _suche = ""; if (_aktiv.start) Detail(""); else Gehe(StartAdresse); }, Portal ? Rot : Blau, 0, 1, _y);
            _y += 114;
        }
    }
}
