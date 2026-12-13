using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Clothing Store (Online-Klamottenshop): Reiter Oberteile, Hosen,
    /// Schuhe, Accessoires und Kleiderschrank. Kaufen zieht das Geld vom
    /// Konto ab, das Stueck liegt danach im Kleiderschrank
    /// (<see cref="RioKleiderschrank"/>); dort zieht man an und aus (je
    /// Platz eins). Anprobe zeigt das Stueck an einer Platzhalter-Figur.
    ///
    /// Die Spielfigur selbst traegt es noch nicht: sie folgt 1:1 dem
    /// Charakterblatt. Gespeichert wird es trotzdem.
    /// </summary>
    public class RioAppKleidung : RioShopApp
    {
        bool _anprobe;

        static readonly Color Getragen = RioHandyFarben.Hex(0x3C7A45);

        protected override void Abzeichen(RioShopArtikel a, out string text, out Color farbe)
        {
            if (a is RioKleidungArtikel k && RioKleiderschrank.Traegt(k))
            {
                text = "GETRAGEN";
                farbe = Getragen;
                return;
            }
            if (Besitzt(a) && !Gesperrt(a))
            {
                text = "IM SCHRANK";
                farbe = RioVollbild.BraunHell;
                return;
            }
            base.Abzeichen(a, out text, out farbe);
        }

        protected override string KartenZeile(RioShopArtikel a)
        {
            string platz = RioKleidungArtikel.Plaetze[Mathf.Clamp(a.kategorie, 0, RioKleidungArtikel.Plaetze.Length - 1)];
            return string.IsNullOrEmpty(a.beschreibung) ? platz : platz + " · " + a.beschreibung.Split('\n')[0];
        }

        protected override string LeerText(int reiter) =>
            IstMeineReiter(reiter) ? "Dein Kleiderschrank ist leer.\nKauf etwas in den anderen Reitern." : base.LeerText(reiter);

        protected override void DetailGeoeffnet(RioShopArtikel a) => _anprobe = false;

        protected override void DetailBild(RioShopArtikel a, out Sprite bild, out bool platzhalter)
        {
            if (_anprobe)
            {
                bild = RioShopBilder.Anprobe(a.kategorie, a.farbe);
                platzhalter = true;
                return;
            }
            base.DetailBild(a, out bild, out platzhalter);
        }

        protected override void DetailText(RioShopArtikel a, StringBuilder sb)
        {
            base.DetailText(a, sb);
            sb.Append("\n\n<color=#D8C3A0>");
            if (a is RioKleidungArtikel k && RioKleiderschrank.Traegt(k)) sb.Append("Du trägst es gerade.");
            else if (Besitzt(a)) sb.Append("Liegt in deinem Kleiderschrank.");
            else sb.Append("Lieferung direkt in den Kleiderschrank.");
            sb.Append("</color>");
            if (_anprobe) sb.Append("\n<size=80%><color=#A89A82>Anprobe an einer Platzhalter-Figur.</color></size>");
        }

        protected override void Aktionen(RioShopArtikel a, List<Aktion> l)
        {
            var k = a as RioKleidungArtikel;
            if (k != null && Besitzt(a))
            {
                if (RioKleiderschrank.Traegt(k))
                    l.Add(new Aktion("AUSZIEHEN", RioVollbild.BraunHell, () => Ausziehen(k)));
                else
                    l.Add(new Aktion("ANZIEHEN", Akzent, () => Anziehen(k)));
            }
            else base.Aktionen(a, l);
            l.Add(new Aktion(_anprobe ? "PRODUKTBILD" : "ANPROBIEREN", RioVollbild.KarteHell, AnprobeUmschalten));
        }

        void AnprobeUmschalten()
        {
            _anprobe = !_anprobe;
            DetailFuellen();
        }

        void Anziehen(RioKleidungArtikel k)
        {
            RioKleiderschrank.Anziehen(k);
            Host.Meldung("Angezogen: " + k.anzeigeName);
        }

        void Ausziehen(RioKleidungArtikel k)
        {
            RioKleiderschrank.Ausziehen(k.kategorie);
            Host.Meldung("Ausgezogen: " + k.anzeigeName);
        }

        protected override string KaufText(RioShopArtikel a) =>
            a.anzeigeName + " für " + RioGeld.Text(a.preis) + " kaufen?\nEs kommt in deinen Kleiderschrank.";

        protected override string GekauftMeldung(RioShopArtikel a) => "Im Kleiderschrank: " + a.anzeigeName;
    }
}
