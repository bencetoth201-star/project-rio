using System.Collections.Generic;
using Rio.Inventar;
using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Wetten-App: Reiter SPIELE (kommende und laufende Fussballspiele mit
    /// Quoten fuer 1 / X / 2) und MEINE WETTEN (offene und entschiedene).
    /// Oben der Einsatz zum Antippen; was ueber dem Hoechsteinsatz des
    /// Rangs liegt, ist aus. Quote antippen fragt nach und setzt
    /// (<see cref="RioWettbuero"/>).
    /// </summary>
    public class RioAppWetten : RioVollbildApp
    {
        [Tooltip("Teams, Spielplan, Quoten, Hoechsteinsatz (Assets/RioHandy/Shops/Wetten/Wetten.asset).")]
        public RioWettDaten daten;

        const float Rand = 24f, Abstand = 18f, ReiterH = 92f, EinsatzH = 96f, SpielH = 270f, WetteH = 176f;

        readonly List<RioKnopf> _reiter = new List<RioKnopf>();
        readonly List<RioKnopf> _chips = new List<RioKnopf>();
        RectTransform _reiterLeiste, _einsatzLeiste;
        TextMeshProUGUI _einsatzTitel, _summe, _leer;
        RioHandyListe _liste;
        CanvasGroup _listeGruppe;
        readonly List<SpielKarte> _spielKarten = new List<SpielKarte>();
        readonly List<WettKarte> _wettKarten = new List<WettKarte>();
        int _reiterIndex, _stand = int.MinValue;
        static int _einsatz = 500;

        class SpielKarte
        {
            public RectTransform rt;
            public Image grund, heimPunkt, gastPunkt;
            public TextMeshProUGUI status, heim, gast, mitte, tipp;
            public RioKnopf[] quoten = new RioKnopf[3];
            public RioWettbuero.Spiel spiel;
        }

        class WettKarte
        {
            public RectTransform rt;
            public Image grund;
            public TextMeshProUGUI titel, zeile, ausgang, betrag;
        }

        public override string Titel => "GoalGamble";
        public override string Unterzeile => "Max stake " + RioGeld.Text(RioWettbuero.MaxEinsatz) + " · Rank " + (RioRang.Stufe + 1);

        /// <summary>Womit man setzt (setzt der Browser je Website): Banco und/oder Bargeld-Einzahlung.</summary>
        [System.NonSerialized] public RioZahlart zahlarten = RioZahlart.Banco;
        public override Color Akzent => RioHandyFarben.Hex(0xE0B84C);
        public override RioHandyKnopf StartFokus
        {
            get
            {
                foreach (var k in _spielKarten)
                    if (k.rt.gameObject.activeSelf)
                        foreach (var q in k.quoten)
                            if (q.an) return q.rt.GetComponent<RioHandyKnopf>();
                return _reiter.Count > 0 ? _reiter[_reiterIndex].rt.GetComponent<RioHandyKnopf>() : null;
            }
        }

        public override void Hintergrund() => RioWettbuero.Einrichten(daten);

        // ------------------------------------------------ Aufbau

        protected override void Einrichten()
        {
            RioWettbuero.Einrichten(daten);
            _reiterLeiste = RioUi.Kind("Reiter", Rt);
            string[] namen = { "MATCHES", "MY BETS" };
            for (int i = 0; i < namen.Length; i++)
            {
                int n = i;
                var k = RioVollbild.KnopfMitTreffer("Reiter" + i, _reiterLeiste, RioVollbild.Karte, namen[i], null, 30f);
                k.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => ReiterWaehlen(n);
                _reiter.Add(k);
            }

            _einsatzLeiste = RioUi.Kind("Einsatz", Rt);
            _einsatzTitel = RioUi.Text("Titel", _einsatzLeiste, 28f, RioSchrift.Titel, RioVollbild.TextLeise, TextAlignmentOptions.Left);
            _einsatzTitel.text = "STAKE";
            var e = daten != null ? daten.einsaetze : new[] { 100, 500, 1000 };
            for (int i = 0; i < e.Length; i++)
            {
                int betrag = e[i];
                var k = RioVollbild.KnopfMitTreffer("Chip" + betrag, _einsatzLeiste, RioVollbild.Karte, Kurz(betrag), null, 28f);
                k.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () =>
                {
                    _einsatz = betrag;
                    _stand = int.MinValue;
                };
                _chips.Add(k);
            }

            _liste = RioVollbild.Liste("Liste", Rt);
            _listeGruppe = _liste.gameObject.AddComponent<CanvasGroup>();
            _summe = RioUi.Text("Summe", _liste.inhalt, 28f, RioSchrift.Text, RioVollbild.TextLeise, TextAlignmentOptions.TopLeft);
            _leer = RioUi.Text("Leer", _liste.inhalt, 32f, RioSchrift.Text, RioVollbild.TextLeise);
            _leer.textWrappingMode = TextWrappingModes.Normal;
            Anordnen();
        }

        /// <summary>"R$ 2,5 mil" ist zu lang - "2.500".</summary>
        static string Kurz(int betrag) => RioGeld.Text(betrag).Replace("R$ ", "");

        SpielKarte SpielKarteBauen(int i)
        {
            var k = new SpielKarte();
            k.grund = RioUi.Panel("Spiel" + i, _liste.inhalt, RioVollbild.Karte, true, 18f);
            k.rt = k.grund.rectTransform;
            k.status = RioUi.Text("Status", k.rt, 26f, RioSchrift.Titel, RioVollbild.TextLeise, TextAlignmentOptions.TopLeft);
            k.tipp = RioUi.Text("Tipp", k.rt, 26f, RioSchrift.Titel, Akzent, TextAlignmentOptions.TopRight);
            k.heimPunkt = RioUi.Bild("HeimPunkt", k.rt, RioUi.Kreis, Color.white);
            k.gastPunkt = RioUi.Bild("GastPunkt", k.rt, RioUi.Kreis, Color.white);
            k.heim = RioUi.Text("Heim", k.rt, 38f, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.Left);
            k.heim.overflowMode = TextOverflowModes.Ellipsis;
            k.gast = RioUi.Text("Gast", k.rt, 38f, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.Right);
            k.gast.overflowMode = TextOverflowModes.Ellipsis;
            k.mitte = RioUi.Text("Mitte", k.rt, 42f, RioSchrift.Zahl, RioVollbild.Text);
            for (int q = 0; q < 3; q++)
            {
                int tipp = q;
                var knopf = RioVollbild.KnopfMitTreffer("Quote" + q, k.rt, RioVollbild.KarteHell, RioWettbuero.TippName(q), null, 32f);
                knopf.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => Fragen(k.spiel, tipp);
                k.quoten[q] = knopf;
            }
            return k;
        }

        WettKarte WettKarteBauen(int i)
        {
            var k = new WettKarte();
            k.grund = RioUi.Panel("Wette" + i, _liste.inhalt, RioVollbild.Karte, true, 18f);
            k.rt = k.grund.rectTransform;
            k.titel = RioUi.Text("Titel", k.rt, 34f, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.TopLeft);
            k.titel.overflowMode = TextOverflowModes.Ellipsis;
            k.zeile = RioUi.Text("Zeile", k.rt, 26f, RioSchrift.Text, RioVollbild.TextLeise, TextAlignmentOptions.TopLeft);
            k.ausgang = RioUi.Text("Ausgang", k.rt, 26f, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.TopRight);
            k.betrag = RioUi.Text("Betrag", k.rt, 36f, RioSchrift.Zahl, RioVollbild.Text, TextAlignmentOptions.BottomRight);
            return k;
        }

        // ------------------------------------------------ Anordnen

        public override void GroesseGeaendert() => Anordnen();

        void Anordnen()
        {
            if (_reiterLeiste == null) return;
            var r = Rt.rect;
            float w = r.width - 2f * Rand;
            Platz(_reiterLeiste, Rand, 18f, w, ReiterH);
            float rb = Mathf.Min((w - 12f) / 2f, 360f);
            for (int i = 0; i < _reiter.Count; i++) Platz(_reiter[i].rt, i * (rb + 12f), 0f, rb, ReiterH);

            Platz(_einsatzLeiste, Rand, 18f + ReiterH + 14f, w, EinsatzH);
            Platz(_einsatzTitel.rectTransform, 4f, 0f, 150f, EinsatzH);
            float cx = 150f, cb = Mathf.Min(170f, (w - cx - (_chips.Count - 1) * 10f) / Mathf.Max(1, _chips.Count));
            for (int i = 0; i < _chips.Count; i++) Platz(_chips[i].rt, cx + i * (cb + 10f), 6f, cb, EinsatzH - 12f);

            var lr = _liste.Rt;
            lr.offsetMin = new Vector2(Rand, 0f);
            lr.offsetMax = new Vector2(-Rand, -(18f + ReiterH + 14f + EinsatzH + 12f));
            _stand = int.MinValue;
        }

        static void Platz(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------ Zeigen

        public override void Zeigen()
        {
            _stand = int.MinValue;
            _liste.NachOben();
        }

        public override void Reiter(int richtung)
        {
            ReiterWaehlen((_reiterIndex + richtung + _reiter.Count) % _reiter.Count);
            Host.Klick(0.4f);
        }

        void ReiterWaehlen(int i)
        {
            if (i == _reiterIndex) return;
            _reiterIndex = i;
            _stand = int.MinValue;
            _liste.NachOben();
            RioUiAnim.Einblenden(_listeGruppe);
        }

        public override void Jedesbild()
        {
            int stand = RioWettbuero.Stand * 31 + RioUhr.Gesamtminuten * 7 + RioGeld.Kontostand + RioRang.Stufe * 101 + _einsatz;
            if (stand == _stand) return;
            _stand = stand;
            Fuellen();
        }

        void Fuellen()
        {
            for (int i = 0; i < _reiter.Count; i++)
                RioVollbild.KnopfFarbe(_reiter[i], i == _reiterIndex ? Akzent : RioVollbild.Karte);

            // Einsatz: hoechstens der Rang-Hoechstwert
            int max = RioWettbuero.MaxEinsatz;
            if (_einsatz > max) _einsatz = HoechsterChip(max);
            var e = daten != null ? daten.einsaetze : new int[0];
            for (int i = 0; i < _chips.Count && i < e.Length; i++)
            {
                // Erst die Textfarbe, dann Farbe und an/aus (die setzen die Deckkraft: ueber dem Hoechsteinsatz grau)
                _chips[i].text.color = e[i] == _einsatz ? RioVollbild.Grund : RioVollbild.Text;
                RioVollbild.KnopfFarbe(_chips[i], e[i] == _einsatz ? Akzent : RioVollbild.Karte);
                RioVollbild.KnopfAn(_chips[i], e[i] <= max);
            }

            bool spiele = _reiterIndex == 0;
            float y = 14f;
            float w = _liste.Rt.rect.width;
            _summe.gameObject.SetActive(!spiele);
            if (spiele) y = SpieleFuellen(y, w);
            else y = WettenFuellen(y, w);
            _liste.Hoehe(y + 120f);
            Host.FokusPruefen();
        }

        float SpieleFuellen(float y, float w)
        {
            foreach (var k in _wettKarten) k.rt.gameObject.SetActive(false);
            var spiele = RioWettbuero.Spiele;
            while (_spielKarten.Count < spiele.Count) _spielKarten.Add(SpielKarteBauen(_spielKarten.Count));
            int jetzt = RioUhr.Gesamtminuten;
            for (int i = 0; i < _spielKarten.Count; i++)
            {
                var k = _spielKarten[i];
                bool da = i < spiele.Count;
                k.rt.gameObject.SetActive(da);
                if (!da) continue;
                var s = spiele[i];
                k.spiel = s;
                var h = RioWettbuero.Team(s.heim);
                var g = RioWettbuero.Team(s.gast);
                Platz(k.rt, 0f, y, w, SpielH);
                y += SpielH + Abstand;

                bool offen = jetzt < s.anpfiff, laeuft = !offen && s.ergebnis < 0;
                k.status.text = offen ? "KICK-OFF " + RioUhr.Text(s.anpfiff % 1440) + " · IN " + (s.anpfiff - jetzt) + " MIN"
                              : laeuft ? "LIVE · " + Mathf.Clamp((jetzt - s.anpfiff) * 90 / Mathf.Max(1, s.abpfiff - s.anpfiff), 1, 90) + "'"
                              : "FULL TIME";
                k.status.color = laeuft ? RioVollbild.Gruen : RioVollbild.TextLeise;
                k.heim.text = h != null ? h.name : "?";
                k.gast.text = g != null ? g.name : "?";
                k.heimPunkt.color = h != null ? h.farbe : Color.gray;
                k.gastPunkt.color = g != null ? g.farbe : Color.gray;
                k.mitte.text = s.ergebnis >= 0 ? s.toreHeim + " : " + s.toreGast : laeuft ? "– : –" : "vs";
                var wette = RioWettbuero.WetteAuf(s.id);
                var alt = wette == null && s.ergebnis >= 0 ? EntschiedeneWette(s.id) : null;
                k.tipp.text = wette != null ? "YOUR PICK " + RioWettbuero.TippName(wette.tipp) + " · " + RioGeld.Text(wette.einsatz)
                            : alt != null ? (alt.ausgang == 1 ? "WON " + RioGeld.Text(alt.gewinn, true) : "LOST")
                            : "";
                k.tipp.color = alt != null && alt.ausgang == 2 ? RioVollbild.Rot : Akzent;

                float innen = 24f, zeile = 58f;
                Platz(k.status.rectTransform, innen, 20f, w * 0.55f, 34f);
                Platz(k.tipp.rectTransform, w * 0.45f, 20f, w * 0.55f - innen, 34f);
                Platz(k.heimPunkt.rectTransform, innen, zeile + 22f, 22f, 22f);
                Platz(k.heim.rectTransform, innen + 34f, zeile + 8f, w * 0.5f - 120f, 52f);
                Platz(k.mitte.rectTransform, w * 0.5f - 80f, zeile + 6f, 160f, 54f);
                Platz(k.gast.rectTransform, w * 0.5f + 86f, zeile + 8f, w * 0.5f - 120f - innen - 34f + 30f, 52f);
                Platz(k.gastPunkt.rectTransform, w - innen - 22f, zeile + 22f, 22f, 22f);
                float qb = (w - 2f * innen - 2f * 16f) / 3f;
                for (int q = 0; q < 3; q++)
                {
                    var knopf = k.quoten[q];
                    Platz(knopf.rt, innen + q * (qb + 16f), 138f, qb, 108f);
                    string wer = q == 0 ? (h != null ? h.kurz : "1") : q == 2 ? (g != null ? g.kurz : "2") : "DRAW";
                    knopf.text.text = RioWettbuero.TippName(q) + " · " + RioWettbuero.QuoteText(s.quoten[q]) + "\n<size=70%>" + wer + "</size>";
                    bool getippt = wette != null && wette.tipp == q;
                    bool sieger = s.ergebnis == q;
                    knopf.text.color = getippt ? RioVollbild.Grund : RioVollbild.Text;
                    RioVollbild.KnopfFarbe(knopf, getippt ? Akzent : sieger ? RioHandyFarben.Hex(0x3C7A45) : RioVollbild.KarteHell);
                    RioVollbild.KnopfAn(knopf, offen && wette == null || getippt || sieger);
                    var t = knopf.rt.GetComponent<RioHandyKnopf>();
                    if (t != null) t.enabled = offen && wette == null;
                }
            }
            _leer.gameObject.SetActive(spiele.Count == 0);
            if (spiele.Count == 0)
            {
                _leer.text = "No matches right now.";
                Platz(_leer.rectTransform, 0f, 40f, w, 100f);
            }
            return y;
        }

        static RioWettbuero.Wette EntschiedeneWette(int spiel)
        {
            foreach (var w in RioWettbuero.Wetten)
                if (w.spiel == spiel && w.ausgang != 0) return w;
            return null;
        }

        float WettenFuellen(float y, float w)
        {
            foreach (var k in _spielKarten) k.rt.gameObject.SetActive(false);
            var wetten = RioWettbuero.Wetten;
            int offen = 0, bilanz = 0;
            foreach (var x in wetten)
            {
                if (x.ausgang == 0) offen++;
                else bilanz += x.gewinn - x.einsatz;
            }
            _summe.text = "Open: " + offen + " · Balance of recent bets: " + RioGeld.Text(bilanz, true);
            Platz(_summe.rectTransform, 6f, y, w, 40f);
            y += 54f;

            while (_wettKarten.Count < wetten.Count) _wettKarten.Add(WettKarteBauen(_wettKarten.Count));
            for (int i = 0; i < _wettKarten.Count; i++)
            {
                var k = _wettKarten[i];
                bool da = i < wetten.Count;
                k.rt.gameObject.SetActive(da);
                if (!da) continue;
                var x = wetten[i];
                Platz(k.rt, 0f, y, w, WetteH);
                y += WetteH + Abstand;
                k.titel.text = x.heim + " – " + x.gast;
                k.zeile.text = "Pick " + RioWettbuero.TippName(x.tipp) + " · Odds " + RioWettbuero.QuoteText(x.quote) + " · Stake "
                             + RioGeld.Text(x.einsatz) + (string.IsNullOrEmpty(x.ergebnis) ? "" : " · " + x.ergebnis);
                k.ausgang.text = x.ausgang == 0 ? "OPEN" : x.ausgang == 1 ? "WON" : "LOST";
                k.ausgang.color = x.ausgang == 0 ? Akzent : x.ausgang == 1 ? RioVollbild.Gruen : RioVollbild.Rot;
                k.betrag.text = x.ausgang == 0 ? "to win " + RioGeld.Text(Mathf.RoundToInt(x.einsatz * x.quote))
                              : x.ausgang == 1 ? RioGeld.Text(x.gewinn, true) : RioGeld.Text(-x.einsatz, true);
                k.betrag.color = x.ausgang == 2 ? RioHandyFarben.Hex(0xE7A57E) : x.ausgang == 1 ? RioHandyFarben.Hex(0x8FD37F) : RioVollbild.Text;
                k.grund.color = x.ausgang == 0 ? RioVollbild.KarteHell : RioVollbild.Karte;
                Platz(k.titel.rectTransform, 24f, 20f, w * 0.68f, 44f);
                Platz(k.ausgang.rectTransform, w * 0.6f, 22f, w * 0.4f - 24f, 36f);
                Platz(k.zeile.rectTransform, 24f, 72f, w - 48f, 36f);
                Platz(k.betrag.rectTransform, w * 0.4f, WetteH - 66f, w * 0.6f - 24f, 50f);
            }
            _leer.gameObject.SetActive(wetten.Count == 0);
            if (wetten.Count == 0)
            {
                _leer.text = "No bets yet.\nPick a match under MATCHES.";
                Platz(_leer.rectTransform, 0f, y + 20f, w, 120f);
            }
            return y;
        }

        int HoechsterChip(int max)
        {
            int best = 0;
            if (daten != null)
                foreach (var b in daten.einsaetze)
                    if (b <= max && b > best) best = b;
            return best > 0 ? best : max;
        }

        // ------------------------------------------------ Setzen

        void Fragen(RioWettbuero.Spiel s, int tipp)
        {
            if (s == null) return;
            var arten = RioZahlung.Einzeln(zahlarten == RioZahlart.Keine ? RioZahlart.Banco : zahlarten);
            // Geld wird erst beim Bestaetigen geprueft (je Zahlart); hier nur Spiel und Hoechsteinsatz
            var grund = RioWettbuero.Pruefen(s, _einsatz, arten.Count == 1 ? arten[0] : RioZahlart.Banco);
            if (arten.Count > 1 && grund == RioWettbuero.Grund.ZuWenigGeld) grund = RioWettbuero.Grund.Ok;
            switch (grund)
            {
                case RioWettbuero.Grund.Angepfiffen:
                    Host.Meldung("Already kicked off. No more bets.", true);
                    return;
                case RioWettbuero.Grund.SchonGesetzt:
                    Host.Meldung("You already bet on this match.", true);
                    return;
                case RioWettbuero.Grund.UeberMax:
                    Host.Meldung("Max stake at rank " + (RioRang.Stufe + 1) + ": " + RioGeld.Text(RioWettbuero.MaxEinsatz) + ".", true);
                    return;
                case RioWettbuero.Grund.ZuWenigGeld:
                    Host.Meldung("Not enough " + RioZahlung.Name(arten[0]).ToLowerInvariant() + ".", true);
                    return;
                case RioWettbuero.Grund.Ungueltig:
                    return;
            }
            var h = RioWettbuero.Team(s.heim);
            var g = RioWettbuero.Team(s.gast);
            float q = s.quoten[tipp];
            string worauf = tipp == 0 ? h.name + " to win" : tipp == 2 ? g.name + " to win" : "a draw";
            int einsatz = _einsatz;
            string text = RioGeld.Text(einsatz) + " on " + worauf + " (odds " + RioWettbuero.QuoteText(q) + ")?\n"
                          + h.name + " – " + g.name + ", kick-off " + RioUhr.Text(s.anpfiff % 1440) + ".\nPossible win: "
                          + RioGeld.Text(Mathf.RoundToInt(einsatz * q));
            void Setzen(RioZahlart art)
            {
                if (RioWettbuero.Setzen(s, tipp, einsatz, art)) Host.Meldung("Bet placed: " + RioWettbuero.TippName(tipp) + " · " + RioGeld.Text(einsatz) + " · " + RioZahlung.Name(art));
                else Host.Meldung("Bet declined. Not enough " + RioZahlung.Name(art).ToLowerInvariant() + "?", true);
                _stand = int.MinValue;
            }
            if (arten.Count == 1)
            {
                Host.Frage("PLACE BET?", text, "BET · " + RioGeld.Text(einsatz), Akzent, () => Setzen(arten[0]), "CANCEL");
                return;
            }
            var namen = new string[arten.Count];
            var farben = new Color[arten.Count];
            var an = new bool[arten.Count];
            for (int i = 0; i < arten.Count; i++)
            {
                namen[i] = (arten[i] == RioZahlart.Bargeld ? "CASH DEPOSIT" : RioZahlung.Name(arten[i]).ToUpperInvariant())
                           + "\n<size=70%>" + RioGeld.Real(RioZahlung.Stand(arten[i])) + "</size>";
                farben[i] = RioShopApp.ZahlFarbe(arten[i]);
                an[i] = RioZahlung.Reicht(arten[i], einsatz);
            }
            Host.Wahl("PLACE BET?", text + "\nPay the stake with:", namen, farben, an, i => Setzen(arten[i]), "CANCEL");
        }
    }
}
