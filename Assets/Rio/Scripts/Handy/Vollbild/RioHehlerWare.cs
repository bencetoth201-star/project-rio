using Rio.Inventar;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>Woher der Hehler die Ware nimmt.</summary>
    public enum RioHehlerQuelle
    {
        /// <summary>Aus dem Inventar (Drogen, Bricks: RioInventar).</summary>
        Inventar,
        /// <summary>Aus dem Beutesack (Heist-Beute, Wertsachen: RioHehler).</summary>
        Beutesack,
    }

    /// <summary>
    /// Etwas, das der Hehler ankauft. preis ist der Grundpreis je Stueck;
    /// was er gerade zahlt, haengt von Viertel, Tageszeit und Wetter ab
    /// (<see cref="RioHehler.Preis"/>). Kategorie: 0 Beute, 1 Drogen,
    /// 2 Wertsachen (Reiter im <see cref="RioHehlerKatalog"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Shop/Hehler-Ware", fileName = "Ware")]
    public class RioHehlerWare : RioShopArtikel
    {
        [Header("Hehler")]
        public RioHehlerQuelle quelle = RioHehlerQuelle.Beutesack;

        [Tooltip("Quelle Inventar: welches Gut.")]
        public RioGut gut = RioGut.Packung;

        [Tooltip("Quelle Beutesack: Beute aus Heists mit dieser Art (RioBeute.Art, z. B. Uhr) landet hier. Leer: keine.")]
        public string beuteArt = "";

        [Tooltip("Quelle Beutesack: so viele hat der Spieler beim ersten Start (zum Testen).")]
        public int startBestand;

        public RioPlatzhalterForm form = RioPlatzhalterForm.Kiste;

        public override RioPlatzhalterForm PlatzhalterForm => form;
    }
}
