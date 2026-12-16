using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Escort-Service (Begleitservice bestellen): Profile mit Name,
    /// Viertel, Preis. Bestellen zahlt ueber Banco und setzt den Treffpunkt
    /// als Marker auf der Karte und als Wegpunkt. Am Treffpunkt nur eine
    /// Schwarzblende mit kleinem Effekt (Leben und Ausdauer voll, die Uhr
    /// laeuft weiter) - keine Inhalte, keine Animationen (<see cref="RioShopWelt"/>).
    ///
    /// Immer nur eine Buchung; Stornieren gibt die Haelfte zurueck.
    /// </summary>
    public class RioAppEscort : RioShopApp
    {
        public const string BuchungSchluessel = "Escort.Buchung";
        public const string MarkerId = "escort_treffpunkt";

        protected override bool Einmalig => false;

        /// <summary>Kennung des gebuchten Profils ("" = keins).</summary>
        static string Buchung => RioKaeufe.Wert(BuchungSchluessel);

        protected override bool Besitzt(RioShopArtikel a) => a != null && Buchung == a.Id;

        /// <summary>Beim Spielstart: offene Buchung wieder auf die Karte.</summary>
        public override void Hintergrund()
        {
            var p = Gebucht();
            if (p != null) Anmelden(p);
            else if (Buchung.Length > 0) RioKaeufe.WertSetzen(BuchungSchluessel, "");
        }

        RioEscortProfil Gebucht()
        {
            string id = Buchung;
            if (id.Length == 0 || katalog == null) return null;
            foreach (var a in katalog.artikel)
                if (a is RioEscortProfil p && p.Id == id) return p;
            return null;
        }

        static void Anmelden(RioEscortProfil p)
        {
            RioKartenMarker.Setzen(MarkerId, p.treffpunkt, RioMarkerArt.Treffpunkt, "Treffen: " + p.anzeigeName);
            RioShopWelt.Treffen(p);
        }

        /// <summary>Buchung erledigt oder storniert: Marker, Wegpunkt und Treffen weg.</summary>
        public static void Beenden()
        {
            RioKaeufe.WertSetzen(BuchungSchluessel, "");
            RioKartenMarker.Loeschen(MarkerId);
            RioShopWelt.Treffen(null);
        }

        protected override string KartenZeile(RioShopArtikel a) =>
            a is RioEscortProfil p ? p.viertel + " · Begleitung für den Abend" : base.KartenZeile(a);

        protected override void Abzeichen(RioShopArtikel a, out string text, out Color farbe)
        {
            if (Besitzt(a))
            {
                text = "GEBUCHT";
                farbe = RioHandyFarben.Hex(0x3C7A45);
                return;
            }
            base.Abzeichen(a, out text, out farbe);
        }

        protected override void DetailText(RioShopArtikel a, StringBuilder sb)
        {
            if (a is RioEscortProfil p)
            {
                sb.Append("<color=#D8C3A0>Treffpunkt in ").Append(p.viertel).Append("</color>\n");
                RangZeile(a, sb);
                if (!string.IsNullOrEmpty(a.beschreibung)) sb.Append('\n').Append(a.beschreibung).Append('\n');
                sb.Append("\n<color=#A89A82>");
                if (Besitzt(a)) sb.Append("Gebucht. Der Treffpunkt ist auf der Karte markiert. Stornieren gibt die Hälfte zurück.");
                else sb.Append("Nach der Buchung erscheint der Treffpunkt auf der Karte. Danach bist du erholt: Leben und Ausdauer voll.");
                sb.Append("</color>");
                return;
            }
            base.DetailText(a, sb);
        }

        protected override void Aktionen(RioShopArtikel a, List<Aktion> l)
        {
            var p = a as RioEscortProfil;
            if (p != null && Besitzt(a))
            {
                l.Add(new Aktion("ROUTE", Akzent, () => Route(p)));
                l.Add(new Aktion("STORNIEREN", RioVollbild.BraunHell, () => StornierenFragen(p)));
                return;
            }
            if (Gesperrt(a))
            {
                base.Aktionen(a, l);
                return;
            }
            l.Add(new Aktion("BESTELLEN · " + RioGeld.Text(a.preis), Akzent, () => KaufenFragen(a)));
        }

        protected override bool KannKaufen(RioShopArtikel a, out string grund)
        {
            var g = Gebucht();
            if (g != null && g != a)
            {
                grund = "Du hast schon ein Treffen mit " + g.anzeigeName + ". Erst hingehen oder stornieren.";
                return false;
            }
            if (g == a)
            {
                grund = "Schon gebucht.";
                return false;
            }
            grund = null;
            return true;
        }

        void Route(RioEscortProfil p)
        {
            RioWegpunkt.Setzen(p.treffpunkt);
            Host.Meldung("Wegpunkt gesetzt: Treffpunkt in " + p.viertel);
        }

        void StornierenFragen(RioEscortProfil p)
        {
            int zurueck = p.preis / 2;
            Host.Frage("STORNIEREN?", "Das Treffen mit " + p.anzeigeName + " absagen?\n" + RioGeld.Text(zurueck) + " kommen zurück.",
                       "STORNIEREN", RioVollbild.BraunHell, () => Stornieren(p));
        }

        void Stornieren(RioEscortProfil p)
        {
            if (!Besitzt(p)) return;
            int zurueck = p.preis / 2;
            if (RioWegpunkt.Gesetzt && (RioWegpunkt.Ort - p.treffpunkt).sqrMagnitude < 1f) RioWegpunkt.Loeschen();
            Beenden();
            RioGeld.Buchen(zurueck, Titel + ": Storno " + p.anzeigeName);
            Host.Meldung("Storniert. " + RioGeld.Text(zurueck) + " zurück.");
            Auffrischen();
        }

        protected override string FrageTitel(RioShopArtikel a) => "BESTELLEN?";

        protected override string KaufText(RioShopArtikel a) =>
            "Ein Treffen mit " + a.anzeigeName + " für " + RioGeld.Text(a.preis) + " buchen?\nDer Treffpunkt erscheint auf der Karte.";

        protected override string GekauftMeldung(RioShopArtikel a) =>
            "Gebucht. Treffpunkt in " + (a is RioEscortProfil p ? p.viertel : "der Stadt") + " ist auf der Karte.";

        protected override void Liefern(RioShopArtikel a)
        {
            if (!(a is RioEscortProfil p)) return;
            RioKaeufe.WertSetzen(BuchungSchluessel, p.Id);
            Anmelden(p);
            RioWegpunkt.Setzen(p.treffpunkt);
        }
    }
}
