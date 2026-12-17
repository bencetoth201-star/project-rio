using System.Text;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Allgemeiner Katalog-Shop ohne eigene Logik: Raster, Detail, Kaufen mit
    /// Zahlart-Wahl, Reiter "Owned". Genutzt fuer Autohaus (RioWave),
    /// Verstecke und Daten &amp; Bauplaene (Submundo). Inhalt: ein
    /// <see cref="RioShopKatalog"/> mit <see cref="RioKatalogArtikel"/>.
    /// </summary>
    public class RioAppKatalog : RioShopApp
    {
        protected override string KartenZeile(RioShopArtikel a) =>
            a is RioKatalogArtikel k && !string.IsNullOrEmpty(k.zeile) ? k.zeile : base.KartenZeile(a);

        protected override void DetailText(RioShopArtikel a, StringBuilder sb)
        {
            base.DetailText(a, sb);
            sb.Append("\n\n<color=#9A948C>Accepted: ").Append(RioZahlung.Liste(zahlarten)).Append("</color>");
        }

        protected override string KaufText(RioShopArtikel a) =>
            "Buy " + Label(a) + " for " + RioGeld.Text(a.preis) + "?";

        protected override string LeerText(int reiter) =>
            IstMeineReiter(reiter) ? "Nothing here yet. Buy something first." : "Sold out. Come back later.";
    }
}
