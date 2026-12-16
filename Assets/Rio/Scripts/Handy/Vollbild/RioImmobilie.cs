using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Haus oder Wohnung fuer die App Imóveis: Viertel, Preis, Vorteile und
    /// der Ort in der Welt (Marker auf der Karte). Verkauft wird zum Anteil
    /// aus dem Katalog (<see cref="RioShopKatalog.verkaufAnteil"/>, 70 %).
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Shop/Immobilie", fileName = "Immobilie")]
    public class RioImmobilie : RioShopArtikel
    {
        [Header("Immobilie")]
        public string viertel = "Centro";

        [Tooltip("Hier kann man sich verstecken (vorerst nur Anzeige).")]
        public bool safehouse = true;

        [Tooltip("Garage fuer ein Auto (vorerst nur Anzeige).")]
        public bool garage;

        [Tooltip("Speicher: an der Tuer steht ein Lager fuer Bricks (RioLager), solange das Haus dir gehoert.")]
        public bool speicher;

        [Tooltip("Ort in der Welt (x, z; die Hoehe kommt vom Boden). Eingetragen vom Werkzeug aus der Mitte des Viertels.")]
        public Vector3 ort;

        public override RioPlatzhalterForm PlatzhalterForm => RioPlatzhalterForm.Haus;

        /// <summary>"Safehouse · Garage · Speicher"</summary>
        public string Vorteile
        {
            get
            {
                string s = "";
                if (safehouse) s += "Safehouse";
                if (garage) s += (s.Length > 0 ? " · " : "") + "Garage";
                if (speicher) s += (s.Length > 0 ? " · " : "") + "Speicher";
                return s.Length > 0 ? s : "Keine Extras";
            }
        }
    }
}
