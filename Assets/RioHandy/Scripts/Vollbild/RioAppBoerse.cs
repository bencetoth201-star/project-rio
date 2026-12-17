using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Aktien-App (Bolsa): Reiter AKTIEN, KRYPTO und DEPOT. Jede Karte zeigt
    /// den Kurs mit Linien-Chart der letzten 5 Spielstunden, die Detailseite
    /// den grossen Chart, Hoch/Tief, das eigene Depot (Stück, Einstand,
    /// Gewinn/Verlust) und die letzten Meldungen. Kaufen und Verkaufen
    /// gehen über das Konto (<see cref="RioBoerse"/>).
    /// </summary>
    public class RioAppBoerse : RioShopApp
    {
        string _unter = "";
        int _unterStand = -1;

        public override void Hintergrund() => RioBoerse.Einrichten(katalog);

        protected override void Bauen() => RioBoerse.Einrichten(katalog);

        public override string Unterzeile
        {
            get
            {
                int s = RioBoerse.Stand;
                if (s == _unterStand) return _unter;
                _unterStand = s;
                float depot = RioBoerse.DepotWert;
                _unter = depot > 0f
                    ? "Depot " + RioBoerse.KursText(depot) + " · " + GuvText(RioBoerse.DepotGuV)
                    : "Prices every 5 game minutes · Paid via Banco";
                return _unter;
            }
        }

        protected override int StandExtra => RioBoerse.Stand;

        protected override bool Einmalig => false;

        protected override bool Gesperrt(RioShopArtikel a) => false;

        protected override bool Besitzt(RioShopArtikel a) => RioBoerse.Anzahl(a as RioBoersenWert) > 0;

        protected override string LeerText(int reiter) =>
            IstMeineReiter(reiter) ? "Your portfolio is empty.\nBuy stocks in the other tab." : "No listings.";

        /// <summary>Nur Aktien als Reiter: Krypto gibt es auf Submundo.</summary>
        protected override int KategorienZahl => 1;

        protected override Sprite KartenBild(RioShopArtikel a) => null;

        protected override bool Platzhalter(RioShopArtikel a) => false;

        protected override void DetailBild(RioShopArtikel a, out Sprite bild, out bool platzhalter)
        {
            bild = null;
            platzhalter = false;
        }

        protected override Component BildZusatz(RectTransform rahmen, bool gross)
        {
            var c = RioLinienChart.Bauen("Chart", rahmen, gross ? 6f : 4f);
            c.rand = gross ? 22f : 12f;
            return c;
        }

        protected override void BildZusatzFuellen(Component zusatz, RioShopArtikel a, bool gross)
        {
            var w = (RioBoersenWert)a;
            ((RioLinienChart)zusatz).Setzen(RioBoerse.Verlauf(w), Farbe(RioBoerse.Aenderung(w)));
        }

        static Color Farbe(float aenderung) =>
            aenderung >= 0f ? RioHandyFarben.Hex(0x7FCB6E) : RioHandyFarben.Hex(0xE07A5F);

        static string GuvText(float guv) => (guv >= 0f ? "+ " : "− ") + RioBoerse.KursText(Mathf.Abs(guv));

        protected override string KartenZeile(RioShopArtikel a)
        {
            var w = (RioBoersenWert)a;
            int n = RioBoerse.Anzahl(w);
            return w.kuerzel + (n > 0 ? " · " + n + " pcs · " + GuvText(RioBoerse.GuV(w)) : " · " + (w.kategorie == 1 ? "Crypto" : "Stock"));
        }

        protected override string PreisText(RioShopArtikel a) => RioBoerse.KursText(RioBoerse.Kurs((RioBoersenWert)a));

        protected override Color PreisFarbe(RioShopArtikel a) => RioVollbild.Text;

        protected override void Abzeichen(RioShopArtikel a, out string text, out Color farbe)
        {
            float p = RioBoerse.Aenderung((RioBoersenWert)a);
            text = RioBoerse.ProzentText(p);
            farbe = p >= 0f ? RioHandyFarben.Hex(0x3C7A45) : RioHandyFarben.Hex(0x7E3B2C);
        }

        protected override void DetailText(RioShopArtikel a, StringBuilder sb)
        {
            var w = (RioBoersenWert)a;
            var v = RioBoerse.Verlauf(w);
            float hoch = float.MinValue, tief = float.MaxValue;
            foreach (var k in v)
            {
                hoch = Mathf.Max(hoch, k);
                tief = Mathf.Min(tief, k);
            }
            float p = RioBoerse.Aenderung(w);
            sb.Append("<b>").Append(w.kuerzel).Append("</b> · ").Append(w.kategorie == 1 ? "Crypto" : "Stock")
              .Append(" · <color=#").Append(p >= 0f ? "8FD37F" : "E7A57E").Append('>').Append(RioBoerse.ProzentText(p)).Append("</color> in 5 h\n");
            if (v.Count > 0)
                sb.Append("<color=#D8C3A0>High ").Append(RioBoerse.KursText(hoch)).Append(" · Low ").Append(RioBoerse.KursText(tief)).Append("</color>\n");

            int n = RioBoerse.Anzahl(w);
            sb.Append('\n');
            if (n > 0)
            {
                float einstand = RioBoerse.Einstand(w), guv = RioBoerse.GuV(w);
                sb.Append("In portfolio: <b>").Append(n).Append(" pcs</b> · Value ").Append(RioBoerse.KursText(RioBoerse.Wertjetzt(w))).Append('\n');
                sb.Append("<color=#D8C3A0>Cost ").Append(RioBoerse.KursText(einstand / n)).Append(" each</color> · ")
                  .Append("<color=#").Append(guv >= 0f ? "8FD37F" : "E7A57E").Append('>').Append(GuvText(guv));
                if (einstand > 0f) sb.Append(" (").Append(RioBoerse.ProzentText(guv / einstand * 100f)).Append(')');
                sb.Append("</color>\n");
            }
            else sb.Append("<color=#D8C3A0>Not in portfolio. Your Banco balance buys ").Append(RioBoerse.Leistbar(w)).Append(" pcs.</color>\n");

            bool kopf = false;
            foreach (var m in RioBoerse.Meldungen)
            {
                if (m.kuerzel != w.kuerzel) continue;
                if (!kopf)
                {
                    sb.Append("\n<b>News</b>\n");
                    kopf = true;
                }
                sb.Append("<color=#").Append(m.prozent >= 0f ? "8FD37F" : "E7A57E").Append('>').Append(RioBoerse.ProzentText(m.prozent))
                  .Append("</color> ").Append(m.grund).Append(" <color=#D8C3A0>· ").Append(RioUhr.Text(m.minute % 1440)).Append("</color>\n");
            }
            if (!string.IsNullOrEmpty(w.beschreibung)) sb.Append('\n').Append(w.beschreibung);
        }

        protected override void Aktionen(RioShopArtikel a, List<Aktion> l)
        {
            var w = (RioBoersenWert)a;
            int n = RioBoerse.Anzahl(w), leistbar = RioBoerse.Leistbar(w);
            int paket = w.kategorie == 1 ? 5 : 10;
            l.Add(new Aktion("BUY 1 · " + RioGeld.Text(RioBoerse.Preis(w, 1)), Akzent, () => Kaufen(w, 1), leistbar >= 1));
            if (n == 0 || leistbar >= paket)
                l.Add(new Aktion("BUY " + paket + " · " + RioGeld.Text(RioBoerse.Preis(w, paket)), RioHandyFarben.Hex(0x3C7A45),
                                 () => Kaufen(w, paket), leistbar >= paket));
            if (n > 0)
                l.Add(new Aktion((n == 1 ? "SELL 1 · " : "SELL ALL " + n + " · ") + RioGeld.Text(RioBoerse.Erloes(w, n)),
                                 RioVollbild.BraunHell, () => Verkaufen(w, n)));
        }

        void Kaufen(RioBoersenWert w, int n)
        {
            int preis = RioBoerse.Preis(w, n);
            Host.Frage("BUY?", n + "× " + w.anzeigeName + " (" + w.kuerzel + ") at " + RioBoerse.KursText(RioBoerse.Kurs(w)) + "?\nTotal "
                       + RioGeld.Text(preis) + " from Banco.", "BUY · " + RioGeld.Text(preis), Akzent, () =>
                       {
                           if (RioBoerse.Kaufen(w, n)) Host.Meldung("Bought: " + n + "× " + w.kuerzel);
                           else Host.Meldung("Not enough on your Banco account.", true);
                           Auffrischen();
                       });
        }

        void Verkaufen(RioBoersenWert w, int n)
        {
            int erloes = RioBoerse.Erloes(w, n);
            float guv = erloes - RioBoerse.Einstand(w);
            Host.Frage("SELL?", "Sell " + n + "× " + w.kuerzel + " for " + RioGeld.Text(erloes) + "?\nProfit/loss: " + GuvText(guv),
                       "SELL · " + RioGeld.Text(erloes), RioVollbild.BraunHell, () =>
                       {
                           int b = RioBoerse.Verkaufen(w, n);
                           Host.Meldung(b > 0 ? "Sold: " + n + "× " + w.kuerzel + " · " + RioGeld.Text(b, true) : "Sale failed.", b <= 0);
                           Auffrischen();
                           if (IstMeineReiter(ReiterIndex) && Offen == w && RioBoerse.Anzahl(w) == 0) DetailSchliessen(true);
                       });
        }
    }
}
