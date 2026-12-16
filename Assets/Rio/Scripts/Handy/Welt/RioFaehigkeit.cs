using UnityEngine;

namespace Rio.Handy
{
    public enum RioFaehigkeitArt { Hacker, Fahrer, Arzt, Anwalt }

    /// <summary>
    /// Was ein Kontakt fuer den Spieler tun kann (Kontakte-App, Knopf
    /// „Fähigkeit nutzen"): Hacker schaltet Kameras und Alarm ab, Fahrer
    /// bringt einen Fluchtwagen, Arzt heilt voll, Anwalt senkt die Fahndung.
    /// Preis geht vom Konto (Banco), danach wartet der Kontakt die
    /// Abklingzeit (echte Zeit, bleibt ueber Neustarts).
    ///
    /// Neue Faehigkeit ohne Code: Create → Rio → Handy → Fähigkeit,
    /// ausfuellen, beim Kontakt unter „Faehigkeit" eintragen.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Fähigkeit", fileName = "Faehigkeit")]
    public class RioFaehigkeit : ScriptableObject
    {
        public RioFaehigkeitArt art;

        [Tooltip("Name auf dem Knopf, z. B. Kameras aus.")]
        public string titel = "Fähigkeit";

        [TextArea(1, 3)] public string beschreibung = "";

        [Tooltip("Preis in R$ (Banco).")]
        public int preis = 1000;

        [Tooltip("Abklingzeit in echten Sekunden.")]
        public float abklingzeit = 300f;

        [Tooltip("Ab diesem Gang-Rang (RioRang.Stufe, 0 = Olheiro).")]
        public int rangNoetig;

        [Tooltip("Hacker: so viele Sekunden sind Kameras und Alarm aus. Fahrer: so viele Sekunden bis der Wagen da ist.")]
        public float dauer = 60f;

        [Tooltip("Fahrer: Platzhalter-Modell des Fluchtwagens (nicht fahrbar). Leer: nur Marker auf der Karte.")]
        public GameObject fahrzeug;
    }
}
