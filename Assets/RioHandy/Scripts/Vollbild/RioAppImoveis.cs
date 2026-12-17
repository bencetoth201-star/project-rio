using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Imóveis (Haeuser kaufen und verkaufen): Raster mit Immobilien (Bild,
    /// Viertel, Preis, Vorteile Safehouse/Garage/Speicher), Reiter „Meine
    /// Häuser". Gekaufte Haeuser stehen als Marker auf der Karten-App
    /// (<see cref="RioKartenMarker"/>), ROUTE setzt den Wegpunkt dorthin.
    /// Sale · zum Anteil aus dem Katalog (70 %). Mit Speicher steht an
    /// der Tuer ein Lager fuer Bricks (<see cref="RioShopWelt"/>).
    /// </summary>
    public class RioAppImoveis : RioShopApp
    {
        public override string Titel => "Real Estate";
        public static string MarkerId(RioShopArtikel a) => "haus_" + a.Id;

        float Anteil => katalog != null ? katalog.verkaufAnteil : 0.7f;

        int Verkaufspreis(RioShopArtikel a) => Mathf.RoundToInt(a.preis * Anteil);

        /// <summary>Beim Spielstart: Marker und Lager fuer gekaufte Haeuser.</summary>
        public override void Hintergrund()
        {
            if (katalog == null) return;
            foreach (var a in katalog.artikel)
                if (a is RioImmobilie h && RioKaeufe.Hat(h)) Anmelden(h, true);
        }

        static void Anmelden(RioImmobilie h, bool an)
        {
            if (an) RioKartenMarker.Setzen(MarkerId(h), h.ort, RioMarkerArt.Haus, RioShopText.English(h).name);
            else RioKartenMarker.Loeschen(MarkerId(h));
            if (h.speicher) RioShopWelt.HausLager(h, an);
        }

        protected override string KartenZeile(RioShopArtikel a) =>
            a is RioImmobilie h ? h.viertel + " · " + h.Vorteile.Replace("Speicher", "Storage").Replace("Keine Extras", "No extras") : base.KartenZeile(a);

        protected override void Abzeichen(RioShopArtikel a, out string text, out Color farbe)
        {
            if (Besitzt(a))
            {
                text = "OWNED";
                farbe = RioHandyFarben.Hex(0x3C7A45);
                return;
            }
            base.Abzeichen(a, out text, out farbe);
        }

        protected override string LeerText(int reiter) =>
            IstMeineReiter(reiter) ? "You do not own any homes yet." : base.LeerText(reiter);

        protected override void DetailText(RioShopArtikel a, StringBuilder sb)
        {
            if (a is RioImmobilie h)
            {
                sb.Append("<color=#D8C3A0>").Append(h.viertel).Append("</color>\n");
                Vorteil(sb, h.safehouse, "Safehouse", "Private retreat.");
                Vorteil(sb, h.garage, "Garage", "Space for one car.");
                Vorteil(sb, h.speicher, "Storage", "Storage by the entrance.");
                RangZeile(a, sb);
                if (!string.IsNullOrEmpty(Copy(a))) sb.Append('\n').Append(Copy(a)).Append('\n');
                sb.Append("\n<color=#A89A82>");
                if (Besitzt(a)) sb.Append("Resale value · ").Append(RioGeld.Text(Verkaufspreis(a)))
                                  .Append(" (").Append(Mathf.RoundToInt(Anteil * 100f)).Append("% of purchase price).");
                else sb.Append("Added to your map after purchase.");
                sb.Append("</color>");
                return;
            }
            base.DetailText(a, sb);
        }

        static void Vorteil(StringBuilder sb, bool hat, string name, string text)
        {
            if (!hat) return;
            sb.Append("<color=#8FD37F>+</color> <b>").Append(name).Append("</b>  <color=#D8C3A0>").Append(text).Append("</color>\n");
        }

        protected override void Aktionen(RioShopArtikel a, List<Aktion> l)
        {
            var h = a as RioImmobilie;
            if (h != null && Besitzt(a))
            {
                l.Add(new Aktion("ROUTE", Akzent, () => Route(h)));
                l.Add(new Aktion("SELL · " + RioGeld.Text(Verkaufspreis(a)), RioVollbild.BraunHell, () => VerkaufenFragen(h)));
                return;
            }
            base.Aktionen(a, l);
        }

        void Route(RioImmobilie h)
        {
            RioWegpunkt.Setzen(h.ort);
            Host.Meldung("Waypoint set · " + RioShopText.English(h).name);
        }

        void VerkaufenFragen(RioImmobilie h)
        {
            Host.Frage("SELL?",
                       RioShopText.English(h).name + " for " + RioGeld.Text(Verkaufspreis(h)) + "?\nFunds go to Banco.",
                       "SELL", RioVollbild.BraunHell, () => Verkaufen(h), "CANCEL");
        }

        void Verkaufen(RioImmobilie h)
        {
            if (!RioKaeufe.Hat(h)) return;
            int geld = Verkaufspreis(h);
            if ((long)RioGeld.Kontostand + geld > int.MaxValue) { Host.Meldung("Balance limit reached.",true); return; }
            RioKaeufe.Weg(h);
            Anmelden(h, false);
            RioGeld.Buchen(geld, Titel + ": Sale · " + RioShopText.English(h).name);
            Host.Meldung("Sold · " + RioShopText.English(h).name + " (+" + RioGeld.Text(geld) + ")");
            if (IstMeineReiter(ReiterIndex) && Offen == h) DetailSchliessen(true);
            Auffrischen();
        }

        protected override string KaufText(RioShopArtikel a) =>
            "Buy " + Label(a) + " in " + (a is RioImmobilie h ? h.viertel : "Rio") + " for " + RioGeld.Text(a.preis)
            + "?\nThe property will appear on your map.";

        protected override string GekauftMeldung(RioShopArtikel a) => "Your new home · " + Label(a) + " (on map)";

        protected override void Liefern(RioShopArtikel a)
        {
            base.Liefern(a);
            if (a is RioImmobilie h) Anmelden(h, true);
        }
    }
}
