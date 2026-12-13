using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Kleidungsstueck fuer den Clothing Store. Die Kategorie ist zugleich
    /// der Platz am Koerper (0 Oberteil, 1 Hose, 2 Schuhe, 3 Accessoire):
    /// je Platz traegt man eins. Gekauft landet es im Kleiderschrank
    /// (<see cref="RioKleiderschrank"/>).
    ///
    /// Die Figur selbst aendert sich noch nicht (sie folgt dem
    /// Charakterblatt); getragen wird vorerst nur gespeichert.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Shop/Kleidung", fileName = "Kleidung")]
    public class RioKleidungArtikel : RioShopArtikel
    {
        public static readonly string[] Plaetze = { "Oberteil", "Hose", "Schuhe", "Accessoire" };

        public override RioPlatzhalterForm PlatzhalterForm
        {
            get
            {
                switch (kategorie)
                {
                    case 0: return RioPlatzhalterForm.Oberteil;
                    case 1: return RioPlatzhalterForm.Hose;
                    case 2: return RioPlatzhalterForm.Schuh;
                    default: return RioPlatzhalterForm.Accessoire;
                }
            }
        }
    }
}
