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
    /// Verkauf zum Anteil aus dem Katalog (70 %). Mit Speicher steht an
    /// der Tuer ein Lager fuer Bricks (<see cref="RioShopWelt"/>).
    /// </summary>
    public class RioAppImoveis : RioShopApp
    {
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
            if (an) RioKartenMarker.Setzen(MarkerId(h), h.ort, RioMarkerArt.Haus, h.anzeigeName);
            else RioKartenMarker.Loeschen(MarkerId(h));
            if (h.speicher) RioShopWelt.HausLager(h, an);
        }

        protected override string KartenZeile(RioShopArtikel a) =>
            a is RioImmobilie h ? h.viertel + " · " + h.Vorteile : base.KartenZeile(a);

        protected override void Abzeichen(RioShopArtikel a, out string text, out Color farbe)
        {
            if (Besitzt(a))
            {
                text = "DEIN HAUS";
                farbe = RioHandyFarben.Hex(0x3C7A45);
                return;
            }
            base.Abzeichen(a, out text, out farbe);
        }

        protected override string LeerText(int reiter) =>
            IstMeineReiter(reiter) ? "Du besitzt noch kein Haus." : base.LeerText(reiter);

        protected override void DetailText(RioShopArtikel a, StringBuilder sb)
        {
            if (a is RioImmobilie h)
            {
                sb.Append("<color=#D8C3A0>").Append(h.viertel).Append("</color>\n");
                Vorteil(sb, h.safehouse, "Safehouse", "Versteck: hier bist du sicher.");
                Vorteil(sb, h.garage, "Garage", "Platz für ein Auto.");
                Vorteil(sb, h.speicher, "Speicher", "Lager für Bricks an der Tür.");
                RangZeile(a, sb);
                if (!string.IsNullOrEmpty(a.beschreibung)) sb.Append('\n').Append(a.beschreibung).Append('\n');
                sb.Append("\n<color=#A89A82>");
                if (Besitzt(a)) sb.Append("Verkauf bringt ").Append(RioGeld.Text(Verkaufspreis(a)))
                                  .Append(" (").Append(Mathf.RoundToInt(Anteil * 100f)).Append(" % vom Kaufpreis).");
                else sb.Append("Nach dem Kauf auf der Karte markiert.");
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
                l.Add(new Aktion("VERKAUFEN · " + RioGeld.Text(Verkaufspreis(a)), RioVollbild.BraunHell, () => VerkaufenFragen(h)));
                return;
            }
            base.Aktionen(a, l);
        }

        void Route(RioImmobilie h)
        {
            RioWegpunkt.Setzen(h.ort);
            Host.Meldung("Wegpunkt gesetzt: " + h.anzeigeName);
        }

        void VerkaufenFragen(RioImmobilie h)
        {
            Host.Frage("VERKAUFEN?",
                       h.anzeigeName + " für " + RioGeld.Text(Verkaufspreis(h)) + " verkaufen?\nDas Geld kommt aufs Konto (Banco).",
                       "VERKAUFEN", RioVollbild.BraunHell, () => Verkaufen(h));
        }

        void Verkaufen(RioImmobilie h)
        {
            if (!RioKaeufe.Hat(h)) return;
            int geld = Verkaufspreis(h);
            RioKaeufe.Weg(h);
            Anmelden(h, false);
            RioGeld.Buchen(geld, Titel + ": Verkauf " + h.anzeigeName);
            Host.Meldung("Verkauft: " + h.anzeigeName + " (+" + RioGeld.Text(geld) + ")");
            if (IstMeineReiter(ReiterIndex) && Offen == h) DetailSchliessen(true);
            Auffrischen();
        }

        protected override string KaufText(RioShopArtikel a) =>
            a.anzeigeName + " in " + (a is RioImmobilie h ? h.viertel : "Rio") + " für " + RioGeld.Text(a.preis)
            + " kaufen?\nDas Haus erscheint danach auf der Karte.";

        protected override string GekauftMeldung(RioShopArtikel a) => "Dein neues Zuhause: " + a.anzeigeName + " (auf der Karte)";

        protected override void Liefern(RioShopArtikel a)
        {
            base.Liefern(a);
            if (a is RioImmobilie h) Anmelden(h, true);
        }
    }
}
