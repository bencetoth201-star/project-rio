using System;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// InventoryData: alle Werte von Inventar und Duffelbag an einer Stelle.
    ///
    /// Je Gut (Heal, Pillen, Brick, Chick, Zigarre) ein Eintrag
    /// <see cref="Ware"/>: Name, Icon, Gewicht, Wert, Limits ohne und mit
    /// Bag, Startmenge, Prop in der Hand und Ton beim Benutzen. Die Limits
    /// sind die Spielregel (feste Anzahl je Gut); das Gewicht zeigt das
    /// Bag-Fenster als Balken an.
    ///
    /// Das Asset liegt in Resources/RioInventarDaten; fehlt es, gelten
    /// die Werte hier im Code.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/InventoryData (Inventar-Daten)", fileName = "RioInventarDaten")]
    public class RioInventarDaten : ScriptableObject
    {
        /// <summary>Alles, was zu einem Gut gehoert.</summary>
        [Serializable]
        public class Ware
        {
            [Tooltip("Name fuer ein Stueck, z. B. Heal.")]
            public string name = "";
            [Tooltip("Name fuer mehrere, z. B. Heals.")]
            public string mehrzahl = "";
            [Tooltip("Icon fuer Bag-Fenster, Schnellleiste und Hinweise. Leer: eingebautes Icon.")]
            public Sprite icon;
            [Tooltip("Gewicht je Stueck (kg).")]
            public float gewicht = 0.1f;
            [Tooltip("Wert je Stueck (R$).")]
            public int wert = 100;
            [Tooltip("Kurzer Text in den Details (gedrueckt halten im Bag-Fenster).")]
            [TextArea(1, 3)] public string info = "";
            [Tooltip("So viele passen in die Taschen.")]
            public int tasche = 3;
            [Tooltip("So viele mit Duffelbag (Taschen plus Bag).")]
            public int mitBag = 5;
            [Tooltip("So viele hat man beim Spielstart (zum Testen).")]
            public int start;
            [Tooltip("Drogen: so lange wirkt ein Stueck (Sekunden). 0 = keine Wirkung.")]
            public float wirkDauer;
            [Tooltip("Prop in der Hand beim Benutzen (Prefab mit RioHaltegriff). Leer: keins.")]
            public GameObject prop;
            [Tooltip("Ton zur Benutzen-Animation, laeuft ab dem Start des Clips. Leer: eingebauter Platzhalter.")]
            public AudioClip ton;
        }

        [Header("Gueter")]
        public Ware heal = new Ware
        {
            name = "Heal", mehrzahl = "Heals", gewicht = 0.2f, wert = 150, tasche = 3, mitBag = 5, start = 2,
            info = "Spritze in den Oberarm: +50 Leben. Bleibt beim Tod erhalten.",
        };
        public Ware pillen = new Ware
        {
            name = "Pillen", mehrzahl = "Pillen", gewicht = 0.1f, wert = 80, tasche = 5, mitBag = 10, start = 2,
            wirkDauer = 20f, info = "Kleine Drogenpackung. Ruhige Hand beim Zielen.",
        };
        public Ware brick = new Ware
        {
            name = "Brick", mehrzahl = "Bricks", gewicht = 1f, wert = 2500, tasche = 3, mitBag = 10, start = 2,
            info = "Ein Kilo Ware. Nur zum Verkaufen und Einlagern.",
        };
        public Ware chick = new Ware
        {
            name = "Chick", mehrzahl = "Chicks", gewicht = 0.02f, wert = 40, tasche = 4, mitBag = 10, start = 2,
            wirkDauer = 30f, info = "Selbstgedrehter. Ruhige Hand beim Zielen.",
        };
        public Ware zigarre = new Ware
        {
            name = "Zigarre", mehrzahl = "Zigarren", gewicht = 0.05f, wert = 120, tasche = 2, mitBag = 6, start = 1,
            wirkDauer = 45f, info = "Dicke Zigarre. Ruhige Hand beim Zielen, am laengsten.",
        };

        [Header("Waffen")]
        [Tooltip("Waffenrad-Slots (Waffen ohne Faust).")]
        public int waffenSlots = 4;
        [Tooltip("Waffen, die eine Duffelbag fasst.")]
        public int bagWaffen = 2;
        [Tooltip("Gewicht je Waffe nach Klasse (kg); fuer die Gewichtsbalken im Bag-Fenster.")]
        public float gewichtPistole = 1.1f, gewichtMittel = 3f, gewichtSchwer = 7f, gewichtNahkampf = 0.4f;

        [Header("Start (vorerst zum Testen)")]
        public int startBargeld = 500;

        [Header("Wirkung")]
        [Tooltip("Lebenspunkte je Heal.")]
        public float healMenge = 50f;
        [Tooltip("Ruhige Hand: so stark wackelt das Zielen waehrend einer Droge noch (1 = wie sonst).")]
        [Range(0.2f, 1f)] public float ruhigeHand = 0.55f;

        [Header("Tod")]
        [Tooltip("Rueckkauf einer Premium-Waffe bei der Gang: Anteil vom Einkaufspreis.")]
        [Range(0f, 1f)] public float rueckkaufAnteil = 0.3f;
        [Tooltip("Nach so vielen Sekunden steht der Spieler wieder auf.")]
        public float wiederkommen = 4f;

        [Header("Prefabs")]
        [Tooltip("Duffelbag zum Ablegen und fuer den Dev-Knopf (Assets/RioInventar/Prefabs/Duffelbag).")]
        public GameObject duffelbagPrefab;

        /// <summary>Der Eintrag zu einem Gut.</summary>
        public Ware Von(RioGut g)
        {
            switch (g)
            {
                case RioGut.Heal: return heal;
                case RioGut.Packung: return pillen;
                case RioGut.Brick: return brick;
                case RioGut.Chick: return chick;
                default: return zigarre;
            }
        }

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
