using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// InventoryData: Limits und Werte der Schnellleiste. Kein klassisches
    /// Inventar und kein Gewicht - nur feste Slots (Heal, Packungen,
    /// Bricks) und die Waffenrad-Slots. Mit Duffelbag gelten die
    /// Bag-Limits; was ueber dem normalen Limit liegt, steckt in der Bag.
    ///
    /// Das Asset liegt in Resources/RioInventarDaten; fehlt es, gelten
    /// die Werte hier im Code.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/InventoryData (Inventar-Daten)", fileName = "RioInventarDaten")]
    public class RioInventarDaten : ScriptableObject
    {
        [Header("Limits ohne Bag")]
        public int heals = 3;
        public int packungen = 5;
        public int bricks = 3;
        [Tooltip("Waffen ohne Faust.")]
        public int waffenSlots = 4;

        [Header("Limits mit Duffelbag")]
        public int bagHeals = 5;
        public int bagPackungen = 10;
        public int bagBricks = 10;
        public int bagWaffenSlots = 6;

        [Header("Start (vorerst zum Testen)")]
        public int startHeals = 2;
        public int startPackungen = 2;
        public int startBricks = 2;
        public int startBargeld = 500;

        [Header("Wirkung")]
        [Tooltip("Lebenspunkte je Heal.")]
        public float healMenge = 50f;
        [Tooltip("So lange wirkt eine Packung (Sekunden).")]
        public float rauschDauer = 20f;
        [Tooltip("Ausdauer waehrenddessen (Atem im Fernrohr haelt so viel laenger).")]
        public float ausdauerFaktor = 1.5f;

        [Header("Konsum-Toene (optional)")]
        [Tooltip("Ton zur Heal-Animation (Spritze), laeuft ab dem Start des Clips. Leer: eingebauter Platzhalter.")]
        public AudioClip tonHeal;
        [Tooltip("Ton zur Drogen-Animation (Pillendose), laeuft ab dem Start des Clips. Leer: eingebauter Platzhalter.")]
        public AudioClip tonDroge;

        [Header("Tod")]
        [Tooltip("Rueckkauf einer Premium-Waffe bei der Gang: Anteil vom Einkaufspreis.")]
        [Range(0f, 1f)] public float rueckkaufAnteil = 0.3f;
        [Tooltip("Nach so vielen Sekunden steht der Spieler wieder auf.")]
        public float wiederkommen = 4f;

        [Header("Prefabs")]
        [Tooltip("Duffelbag zum Ablegen und fuer den Dev-Knopf (Assets/RioInventar/Prefabs/Duffelbag).")]
        public GameObject duffelbagPrefab;

        static RioInventarDaten _da;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        public static RioInventarDaten Da
        {
            get
            {
                if (_da == null)
                {
                    _da = Resources.Load<RioInventarDaten>("RioInventarDaten");
                    if (_da == null) _da = CreateInstance<RioInventarDaten>();
                }
                return _da;
            }
        }
    }
}
