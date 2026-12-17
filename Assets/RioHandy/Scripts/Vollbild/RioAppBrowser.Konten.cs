using System;
using System.Collections.Generic;
using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Rio.Handy.RioGeld;
using Motif = Rio.Handy.RioPanorama.Motif;

namespace Rio.Handy
{
    /// <summary>
    /// Banco (RioWave, sauber: Kontostand, Senden, Empfaenger, Verlauf) und
    /// Wallet (Submundo: Gesamtwert, Coins, nur Receive / Send / Buy; Verkauf
    /// gegen Bargeld als Gegenstueck zu Buy).
    /// </summary>
    public partial class RioAppBrowser
    {
        int _coin;
        float _sperre;
        string _empfaenger = "";
        bool _verkaufen;

        // Banco-Farben: Grau/Braun, gruene Akzente
        static Color BancoGrund => C(0xE9E4DD);
        static Color BancoKarte => C(0xF7F4F0);
        static Color BancoBraun => C(0x5E4A3C);
        static Color BancoGruen => C(0x2F8F5B);
        static Color BancoText => C(0x2F241F);
        static Color BancoLeise => C(0x7D6E62);

        /// <summary>Rueckfrage, dann buchen; Ton und Meldung je nach Erfolg.</summary>
        void Bestaetigen(string title, string message, Func<bool> book, string ok = "Done.", string nein = "Declined. Check your balance and the amount.")
        {
            if (Host.FrageOffen || Time.unscaledTime < _sperre) return;
            bool used = false;
            Host.Frage(title, message, "CONFIRM", Privat ? Rot : BancoGruen, () =>
            {
                if (used) return;
                used = true;
                _sperre = Time.unscaledTime + .32f;
                bool erfolg = book();
                var phone = RioHandy.Da;
                if (phone) phone.Klang(erfolg ? phone.Mittel.wegpunkt : phone.Mittel.auflegen, erfolg ? .45f : .3f);
                if (erfolg) Detail("");
                Host.Meldung(erfolg ? ok : nein, !erfolg);
            }, "CANCEL");
        }

        // ------------------------------------------------ Banco: ruhiger Rahmen ohne Werbung

        void SauberBauen(Seite s)
        {
            var th = s.theme;
            RioUi.Strecken(RioUi.Bild("Grund", s.root, RioUi.Weiss, BancoGrund).rectTransform);
            s.kopf = RioUi.Kind("Kopf", s.root);
            Leinwand(s.kopf);
            RioUi.Strecken(RioUi.Bild("Grund", s.kopf, RioUi.Weiss, BancoBraun).rectTransform);
            var linie = RioUi.Bild("Linie", s.kopf, RioUi.Weiss, BancoGruen);
            linie.rectTransform.anchorMin = Vector2.zero;
            linie.rectTransform.anchorMax = new Vector2(1f, 0f);
            linie.rectTransform.pivot = new Vector2(0.5f, 0f);
            linie.rectTransform.sizeDelta = new Vector2(0f, 5f);
            // Marke: gruenes Blatt in weicher Kachel, dazu der Schriftzug
            var kachel = RioUi.Bild("Kachel", s.kopf, RioHandyMittel.Da.rundGross, BancoGruen);
            kachel.type = Image.Type.Sliced;
            RioUi.Platz(kachel.rectTransform, new Vector2(0f, 0.5f), new Vector2(34f, 2f), new Vector2(74f, 74f));
            var blatt = RioUi.Bild("Blatt", kachel.rectTransform, RioNetGrafik.Sprite(RioNetGrafik.Form.Rund), C(0xDDF2E4));
            blatt.type = Image.Type.Sliced;
            RioUi.Platz(blatt.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 50f));
            blatt.rectTransform.localEulerAngles = new Vector3(0f, 0f, -35f);
            s.logo = RioUi.Text("Logo", s.kopf, 52f, RioSchrift.Titel, Color.white, TextAlignmentOptions.MidlineLeft, false);
            RioUi.Platz(s.logo.rectTransform, new Vector2(0f, 0.5f), new Vector2(126f, 2f), new Vector2(520f, 80f));
            s.logo.text = "<b>" + th.logo + "</b>";
            s.slogan = RioUi.Text("Slogan", s.kopf, 26f, RioSchrift.Text, C(0xD9CFC5), TextAlignmentOptions.MidlineRight, false);
            RioUi.Platz(s.slogan.rectTransform, new Vector2(1f, 0.5f), new Vector2(-34f, 2f), new Vector2(700f, 60f));
            s.slogan.text = th.slogan;
            s.inhalt = RioUi.Kind("Inhalt", s.root);
            s.inhaltGrund = s.inhalt;
        }

        void SauberAnordnen(Seite s, Vector2 g)
        {
            float kh = 112f;
            Oben(s.kopf, kh).anchoredPosition = Vector2.zero;
            s.slogan.gameObject.SetActive(g.x > 1300f);
            Strecke(s.inhalt, 0f, 0f, 0f, kh);
        }

        static string BankLabel(string original) => original switch
        {
            "Saldo anterior" or "Kontostand übernommen" => "Opening balance",
            "Oficina Ilha" or "Lohn Werkstatt Ilha" => "Ilha workshop",
            "Aluguel · Lapa" or "Miete Zimmer Lapa" => "Rent · Lapa",
            "Rio Móvel" or "Handyvertrag Rio Móvel" => "Rio Mobile",
            "Test-Überweisung" => "Test transfer",
            _ => original ?? ""
        };

        static readonly string[] BancoReiter = { "Balance", "Send", "Recipients", "History" };

        void Banco()
        {
            string tab = _detail is "Pay" ? "Send" : _detail.Length == 0 ? "Balance" : _detail;
            for (int i = 0; i < BancoReiter.Length; i++)
            {
                string r = BancoReiter[i];
                var k = Taste(r, () => Detail(r == "Balance" ? "" : r), tab == r ? BancoGruen : C(0xD6CEC4), i / 4f, (i + 1) / 4f, _y, 84, 30);
                if (tab != r) k.text.color = BancoText;
            }
            _y += 108;
            switch (_detail)
            {
                case "Send": BancoSenden(); return;
                case "Pay": BancoBetrag(); return;
                case "Recipients": BancoEmpfaenger(); return;
                case "History": BancoVerlauf(30); return;
            }

            // Kontostand-Karte
            float kh = _hoch ? 300 : 270;
            var mask = Block(_blatt, BancoBraun, 0, 1, _y, kh, true);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            Artwork(Motif.Bank, 0, 1, 0, kh, 0, mask.transform);
            Textfeld("Available balance", 32, C(0xF1E2D6), .04f, .6f, _y + 22, 46);
            Textfeld("CHECKING · 0412-7", 26, C(0xD9C6B8), .6f, .96f, _y + 22, 46, Rechts);
            Textfeld("<b>" + Real(Kontostand) + "</b>", 92, Color.white, .04f, .96f, _y + 70, 120);
            Textfeld("Cash on hand (not in the bank): " + Real((long)Bar), 28, C(0xE9DCCF), .04f, .96f, _y + kh - 70, 50);
            _y += kh + 24;
            Taste("Send money", () => Detail("Send"), BancoGruen, 0, .5f, _y, 96);
            Taste("Full history", () => Detail("History"), BancoBraun, .5f, 1, _y, 96);
            _y += 120;
            Textfeld("Recent activity", 38, BancoText, 0, 1, _y, 60);
            _y += 70;
            BancoVerlauf(4);
        }

        void BancoVerlauf(int max)
        {
            int n = 0;
            foreach (var entry in Buchungen)
            {
                if (n++ >= max) break;
                Block(_blatt, BancoKarte, 0, 1, _y, 88, true);
                bool incoming = entry.betrag >= 0;
                Color ink = incoming ? BancoGruen : BancoBraun;
                var circle = RioUi.Bild("Richtung", _blatt, RioHandyMittel.Da.kreis, incoming ? C(0xD6E9DD) : C(0xEEE3DB));
                circle.preserveAspect = true;
                Platzieren(circle.rectTransform, .008f, .087f, _y + 13, 62);
                Textfeld(incoming ? "+" : "−", 36, ink, .008f, .087f, _y + 13, 62, Center);
                Textfeld(entry.minute < 0 ? "" : RioUhr.Text(entry.minute), 27, BancoLeise, .089f, .195f, _y, 88);
                Textfeld(BankLabel(entry.text), 31, BancoText, .199f, .619f, _y, 88);
                Textfeld((incoming ? "+ " : "− ") + Real(Math.Abs((long)entry.betrag)), 33, ink, .62f, .98f, _y, 88, Rechts);
                _y += 96;
            }
            if (n == 0) Description("No transactions yet.", BancoLeise, 60);
        }

        /// <summary>Wen man bezahlen kann: zuletzt genutzte Empfaenger, dann die Kontakte des Handys.</summary>
        static List<string> Zahlempfaenger()
        {
            var l = new List<string>(Empfaenger);
            var m = RioHandyMittel.Da;
            if (m != null && m.kontakte != null)
                foreach (var k in m.kontakte)
                    if (k != null && !string.IsNullOrEmpty(k.anzeigeName) && !l.Contains(k.anzeigeName)) l.Add(k.anzeigeName);
            foreach (var fest in new[] { "Landlord · Lapa", "Rio Mobile" })
                if (!l.Contains(fest)) l.Add(fest);
            return l;
        }

        void BancoSenden()
        {
            Textfeld("Send money · choose a recipient", 40, BancoText, 0, 1, _y, 64);
            _y += 78;
            EmpfaengerListe(Zahlempfaenger());
        }

        void BancoEmpfaenger()
        {
            Textfeld("Saved recipients", 40, BancoText, 0, 1, _y, 64);
            _y += 78;
            if (Empfaenger.Count == 0) Description("Recipients appear here after your first transfer.", BancoLeise, 60);
            EmpfaengerListe(new List<string>(Empfaenger));
        }

        void EmpfaengerListe(List<string> namen)
        {
            int cols = _hoch ? 1 : 2;
            for (int i = 0; i < namen.Count; i++)
            {
                string name = namen[i];
                float a = (i % cols) / (float)cols;
                var k = Taste(name, () => { _empfaenger = name; Detail("Pay"); }, BancoKarte, a, a + 1f / cols, _y + (i / cols) * 104, 92, 32);
                k.text.color = BancoText;
                k.text.alignment = TextAlignmentOptions.MidlineLeft;
                k.text.rectTransform.offsetMin = new Vector2(104f, 0f);
                var kreis = RioUi.Bild("Kreis", k.rt, RioHandyMittel.Da.kreis, C(0xD6E9DD));
                kreis.preserveAspect = true;
                kreis.raycastTarget = false;
                RioUi.Platz(kreis.rectTransform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(64f, 64f));
                var buch = RioUi.Text("Initiale", kreis.rectTransform, 32f, RioSchrift.Titel, BancoGruen, TextAlignmentOptions.Center, false);
                RioUi.Strecken(buch.rectTransform);
                buch.text = name.Substring(0, 1).ToUpperInvariant();
            }
            _y += ((namen.Count + cols - 1) / cols) * 104 + 10;
        }

        void BancoBetrag()
        {
            Textfeld("Send to <b>" + _empfaenger + "</b>", 42, BancoText, 0, 1, _y, 66);
            _y += 76;
            Textfeld("Available " + Real(Kontostand), 30, BancoLeise, 0, 1, _y, 48);
            _y += 62;
            int[] betraege = { 50, 100, 250, 500, 1000, 2500 };
            int cols = _hoch ? 2 : 3;
            for (int i = 0; i < betraege.Length; i++)
            {
                int wert = betraege[i];
                float a = (i % cols) / (float)cols;
                string an = _empfaenger;
                var k = Taste(Real(wert), () => Bestaetigen("Send money", Real(wert) + " to " + an + "?\nFrom your Banco checking account.",
                    () => Senden(wert, an), "Sent " + Real(wert) + " to " + an + ".", "Not enough money on your Banco account."),
                    Kontostand >= wert ? BancoGruen : C(0xBFB4A8), a, a + 1f / cols, _y + (i / cols) * 112, 98);
            }
            _y += ((betraege.Length + cols - 1) / cols) * 112 + 10;
            Taste("Other recipient", () => Detail("Send"), BancoBraun, 0, 1, _y, 90, 30);
            _y += 106;
        }

        // ------------------------------------------------ Wallet (Submundo)

        void Wallet()
        {
            string notiz = string.IsNullOrEmpty(Nachricht) ? "Week " + (Woche + 1) : Nachricht;
            Heading("Wallet", notiz, Hell, YAFW ? Rot : C(0xDBA6B0));
            Block(_blatt, C(0x17121A), 0, 1, _y, 210, true);
            Textfeld("Total value", 30, C(0xDFC9D3), .025f, .52f, _y + 14, 54);
            Textfeld("<b>" + Real(Gesamtwert) + "</b>", 70, Hell, .025f, .53f, _y + 60, 100);
            Textfeld("Cash on hand  " + Real((long)Bar), 26, Silber, .025f, .53f, _y + 156, 42);
            var plot = RioUi.Kind("Trend", _blatt);
            Platzieren(plot, .56f, .97f, _y + 18, 120);
            for (int i = 0; i < 3; i++) Block(plot, C(0x3A2230), 0, 1, 16 + i * 42, 1.5f);
            _chartReveal = plot.gameObject.AddComponent<RectMask2D>();
            var chart = RioLinienChart.Bauen("Index", plot, 5);
            var idx = RioGeld.Index;
            chart.Setzen(idx.Count == 1 ? new[] { idx[0], idx[0] } : idx, Rot);
            Textfeld("Index · " + idx.Count + " weeks", 24, Silber, .56f, .97f, _y + 150, 44, Rechts);
            _y += 230;

            string[] actions = { "Receive", "Send", "Buy" };
            string aktiv = _detail switch
            {
                "SendTo" or "SendAmount" => "Send",
                "BuyAmount" or "Sell" => "Buy",
                _ => _detail
            };
            for (int i = 0; i < 3; i++)
            {
                string action = actions[i];
                Taste(action, () => Detail(aktiv == action ? "" : action), aktiv == action ? Rot : Grau, i / 3f, (i + 1) / 3f, _y, 92);
            }
            _y += 114;

            switch (_detail)
            {
                case "Receive":
                    Textfeld("YOUR ADDRESS", 26, C(0xDBA6B0), 0, 1, _y, 46);
                    _y += 50;
                    Block(_blatt, C(0x141218), 0, 1, _y, 96, true);
                    Textfeld("<mspace=0.56em>" + RioGeld.WalletAdresse + "</mspace>", 34, Hell, .02f, .98f, _y, 96, Center);
                    _y += 112;
                    Description("Share this address with contacts. Their transfers arrive here.", Silber, 60);
                    Textfeld("Incoming", 36, Hell, 0, 1, _y, 60);
                    _y += 66;
                    if (Eingang.Count == 0) Description("No incoming transfers yet.", Silber, 56);
                    foreach (var e in Eingang) LogLine(e);
                    return;
                case "SendTo":
                    Textfeld("Send " + Coin(_coin) + " to", 40, Hell, 0, 1, _y, 70);
                    _y += 80;
                    foreach (var name in Zahlempfaenger())
                    {
                        string n = name;
                        Taste(n, () => { _empfaenger = n; Detail("SendAmount"); }, Grau, 0, 1, _y, 90, 30);
                        _y += 104;
                    }
                    return;
                case "SendAmount":
                    Textfeld("Send " + Coin(_coin) + " to <b>" + _empfaenger + "</b>", 40, Hell, 0, 1, _y, 70);
                    _y += 80;
                    Betraege(w => Bestaetigen("Send crypto", Real((long)w) + " in " + Coin(_coin) + " to " + _empfaenger + "?",
                        () => KryptoSenden(_coin, w, _empfaenger), "Sent.", "Not enough " + Coin(_coin) + "."), Wert(_coin), Rot);
                    return;
                case "Buy":
                case "BuyAmount":
                case "Sell":
                    Taste("Buy with cash", () => { _verkaufen = false; Detail("Buy"); }, _verkaufen ? Grau : Rot, 0, .5f, _y, 84, 30);
                    Taste("Sell for cash", () => { _verkaufen = true; Detail("Buy"); }, _verkaufen ? Rot : Grau, .5f, 1, _y, 84, 30);
                    _y += 104;
                    Textfeld(_verkaufen ? "Choose a coin to sell. Cash goes to your pocket." : "Choose a coin. Paid with cash on hand (" + Real((long)Bar) + ").",
                        28, Silber, 0, 1, _y, 52);
                    _y += 62;
                    break;
            }
            CoinListe();
            _y += 12;
            if (_detail.Length == 0 && Ausgang.Count > 0)
            {
                Textfeld("Outgoing", 34, Hell, 0, 1, _y, 60);
                _y += 66;
                foreach (var e in Ausgang) LogLine(e);
            }
        }

        void CoinListe()
        {
            bool waehlen = _detail is "Buy" or "BuyAmount" or "Sell" or "Send";
            Textfeld("COIN", 24, Silber, .01f, .3f, _y, 44);
            Textfeld("PRICE", 24, Silber, .3f, .5f, _y, 44, Rechts);
            Textfeld("WEEK", 24, Silber, .5f, .6f, _y, 44, Rechts);
            Textfeld(waehlen ? "" : "HOLDING", 24, Silber, .6f, .98f, _y, 44, Rechts);
            _y += 50;
            for (int i = 0; i < Coins; i++)
            {
                int id = i;
                Block(_blatt, C(0x141218), 0, 1, _y, 100, true);
                Badge(i, .008f, .085f, _y + 14, 72);
                Textfeld(Coin(i), 34, CoinFarbe(i), .09f, .3f, _y, 100);
                Textfeld(Real((double)Kurs(i)), 31, Hell, .3f, .5f, _y, 100, Rechts);
                float tr = Trend(i);
                Textfeld((tr >= 0 ? "<color=#3FD07A>▲ " : "<color=#FF3B55>▼ ") + Mathf.Abs(tr * 100f).ToString("0.0") + "%</color>", 26, Hell, .5f, .6f, _y, 100, Rechts);
                if (_detail is "Buy" or "BuyAmount" or "Sell")
                {
                    if (_verkaufen)
                        Taste("Sell", () => { _coin = id; Detail("Sell"); }, Wert(id) > 0 ? Rot : Grau, .7f, .99f, _y + 6, 88, 28);
                    else Taste("Buy", () => { _coin = id; Detail("BuyAmount"); }, Rot, .7f, .99f, _y + 6, 88, 28);
                }
                else if (_detail == "Send")
                    Taste("Send", () => { _coin = id; Detail("SendTo"); }, Wert(id) > 0 ? Rot : Grau, .7f, .99f, _y + 6, 88, 28);
                else
                    Textfeld(Menge(i).ToString(Menge(i) >= 100 ? "N2" : "0.####", System.Globalization.CultureInfo.InvariantCulture) + " " + Kuerzel(i)
                             + "\n<size=80%><color=#9C97A6>" + Real(Wert(i)) + "</color></size>", 28, Hell, .6f, .98f, _y, 100, Rechts);
                _y += 110;
            }
            if (_detail is "BuyAmount" or "Sell")
            {
                bool kauf = _detail == "BuyAmount";
                Textfeld((kauf ? "Buy " : "Sell ") + Coin(_coin) + (kauf ? " with cash" : " for cash"), 40, Hell, 0, 1, _y, 70);
                _y += 80;
                if (kauf)
                    Betraege(w => Bestaetigen("Buy " + Coin(_coin), Real((long)w) + " cash for " + Coin(_coin) + " at " + Real((double)Kurs(_coin)) + "?",
                        () => KryptoKaufen(_coin, w), "Bought " + Coin(_coin) + ".", "Not enough cash on hand."), Bar, Rot);
                else
                    Betraege(w => Bestaetigen("Sell " + Coin(_coin), Real((long)w) + " of " + Coin(_coin) + " for cash?",
                        () => KryptoVerkaufen(_coin, w), "Sold. Cash is in your pocket.", "You do not hold that much."), Wert(_coin), Rot);
            }
        }

        /// <summary>Betragsknoepfe (R$ 50 … alles); grau, wenn mehr als verfuegbar.</summary>
        void Betraege(Action<int> tun, long verfuegbar, Color farbe)
        {
            var werte = new List<int> { 50, 200, 1000, 5000 };
            int alles = (int)Math.Min(int.MaxValue, verfuegbar);
            if (alles > 0 && !werte.Contains(alles)) werte.Add(alles);
            int cols = _hoch ? 2 : werte.Count;
            for (int i = 0; i < werte.Count; i++)
            {
                int w = werte[i];
                float a = (i % cols) / (float)cols;
                Taste(i == werte.Count - 1 && w == alles ? "All · " + Real((long)w) : Real((long)w), () => tun(w),
                    verfuegbar >= w ? farbe : Grau, a, a + 1f / cols, _y + (i / cols) * 106, 92, 28);
            }
            _y += ((werte.Count + cols - 1) / cols) * 106 + 10;
        }

        void Badge(int i, float left, float right, float y, float height)
        {
            var b = RioUi.Bild("Muenze", _blatt, RioUi.Kreis, CoinFarbe(i));
            b.preserveAspect = true;
            Platzieren(b.rectTransform, left, right, y, height);
            var innen = RioUi.Bild("Ring", b.rectTransform, RioNetGrafik.Sprite(RioNetGrafik.Form.Kreis), RioUi.A(Nacht, .35f));
            RioUi.Strecken(innen.rectTransform, 6f);
            var t = RioUi.Text("Kuerzel", b.rectTransform, 22f, RioSchrift.Titel, Nacht, Center, false);
            RioUi.Strecken(t.rectTransform);
            t.text = "<b>" + Kuerzel(i) + "</b>";
        }

        void LogLine(string entry)
        {
            Textfeld(entry, 30, Hell, 0, 1, _y, 70);
            _y += 74;
        }
    }
}
