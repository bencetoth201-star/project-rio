using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Artikel fuer den allgemeinen Katalog-Shop (<see cref="RioAppKatalog"/>):
    /// Autohaus (RioWave), Verstecke und Daten &amp; Bauplaene (Submundo).
    /// Gekauft steht er in <see cref="RioKaeufe"/> (Reiter "Owned"); eine
    /// Folgefunktion in der Welt gibt es noch nicht.
    /// Das Bild zeichnet <see cref="RioPanorama"/> nach <see cref="bildArt"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Shop/Katalog-Artikel", fileName = "Artikel")]
    public class RioKatalogArtikel : RioShopArtikel
    {
        public enum BildArt { Auto, Kombi, Versteck, Waffenlager, Labor, Akte, Bauplan, Paket }

        [Tooltip("Welche Zeichnung als Produktbild (ohne eigenes Bild).")]
        public BildArt bildArt = BildArt.Paket;

        [Tooltip("Kurze Zeile unter dem Namen (Englisch).")]
        public string zeile = "";

        public override RioPlatzhalterForm PlatzhalterForm => RioPlatzhalterForm.Kiste;
    }
}
