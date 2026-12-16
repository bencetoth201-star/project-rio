using System.Collections.Generic;
using UnityEngine;

namespace Rio.Waffenrad
{
    /// <summary>
    /// Welche Waffen der Spieler zu Beginn hat, mit wie viel Munition.
    ///
    /// Der Startsatz liegt in Resources/RioWaffenStart, damit ihn die
    /// Figur ohne Verweis in der Szene findet - die Szene liegt nicht im
    /// Repository. Spaeter kommen Waffen ueber Laden, Beute und Missionen
    /// dazu (RioWaffenInventar.Hinzufuegen).
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Waffensatz", fileName = "Waffensatz", order = 1)]
    public class RioWaffenSatz : ScriptableObject
    {
        [System.Serializable]
        public class Posten
        {
            public RioWaffenDaten waffe;
            [Tooltip("Im Magazin. -1: voll.")]
            public int magazin = -1;
            [Tooltip("In Reserve.")]
            public int reserve = 60;
        }

        [Tooltip("Ohne Waffe in der Hand. Steht immer im Rad, auch wenn "
               + "die Liste sie nicht nennt.")]
        public RioWaffenDaten faust;

        public List<Posten> waffen = new List<Posten>();

        [Tooltip("Waffen, die es gibt, die der Spieler aber noch nicht hat. "
               + "Nur zur Uebersicht; das Rad zeigt ihr Feld ausgegraut.")]
        public List<RioWaffenDaten> nochNichtImBesitz = new List<RioWaffenDaten>();
    }
}
