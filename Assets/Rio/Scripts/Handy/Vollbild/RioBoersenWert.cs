using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Ein Wert an der Börse (Aktie oder Krypto) fuer die Aktien-App.
    /// kategorie 0 = Aktie, 1 = Krypto. „preis" ist unbenutzt - der Kurs
    /// kommt aus <see cref="RioBoerse"/> (Start: startKurs).
    ///
    /// Neuer Wert ohne Code: Create → Rio → Shop → Börsenwert, im Katalog
    /// (Assets/Rio/Daten/Shops/Aktien) unter „Artikel" eintragen.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Shop/Börsenwert", fileName = "Wert")]
    public class RioBoersenWert : RioShopArtikel
    {
        [Header("Börse")]
        [Tooltip("Kürzel, z. B. IMPR. Missionen sprechen den Wert damit an (RioBoerse.Ereignis).")]
        public string kuerzel = "WERT";

        [Tooltip("Kurs beim ersten Start (R$).")]
        public float startKurs = 50f;

        [Tooltip("Schwankung je Kursschritt (alle 5 Spielminuten) in Prozent. Aktien ~1, Krypto ~3.")]
        [Range(0.1f, 10f)] public float schwankung = 1f;

        [Tooltip("Langfristiger Trend je Spielstunde in Prozent (+ steigt, - faellt).")]
        [Range(-3f, 3f)] public float trend = 0.1f;

        [Tooltip("Faellt der Kurs, wenn hier ein Heist laeuft? Teil des Heist-Namens (z. B. casa_imperio). Leer: kein Heist.")]
        public string heist = "";

        [Tooltip("So viel Prozent faellt der Kurs je gestohlenem Teil (bis hoechstens 25 % je Heist).")]
        public float heistFall = 2f;

        public override RioPlatzhalterForm PlatzhalterForm => RioPlatzhalterForm.Kiste;
    }
}
