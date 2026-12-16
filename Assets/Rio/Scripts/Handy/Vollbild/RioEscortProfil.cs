using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Profil im Escort-Service: Name, Viertel, Preis und Treffpunkt.
    /// Bestellen zahlt ueber RioGeld und setzt den Treffpunkt als Marker
    /// und Wegpunkt. Am Treffpunkt nur ein Schwarzblende und ein kleiner
    /// Effekt (Leben und Ausdauer voll), keine Inhalte (<see cref="RioTreffen"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Shop/Escort-Profil", fileName = "Profil")]
    public class RioEscortProfil : RioShopArtikel
    {
        [Header("Profil")]
        public string viertel = "Copacabana";

        [Tooltip("Treffpunkt in der Welt (x, z; die Hoehe kommt vom Boden). Eingetragen vom Werkzeug aus der Mitte des Viertels.")]
        public Vector3 treffpunkt;

        [Tooltip("So viele Spielminuten vergehen bei der Schwarzblende.")]
        public int minuten = 120;

        public override RioPlatzhalterForm PlatzhalterForm => RioPlatzhalterForm.Person;
    }
}
