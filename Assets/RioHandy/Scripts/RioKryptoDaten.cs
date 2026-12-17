using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Alle Krypto-Werte an einer Stelle: Coins (Startkurs, Schwankung) und die
    /// Chancen der Wochenereignisse. Liegt in Resources/RioKrypto.asset;
    /// angelegt von Tools → Rio → Handy → RioWave und Submundo einrichten.
    /// Kurse und Bestaende speichert <see cref="RioGeld"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Krypto-Daten", fileName = "RioKrypto")]
    public class RioKryptoDaten : ScriptableObject
    {
        public const string Name = "RioKrypto";

        [Serializable]
        public class Coin
        {
            public string name = "Coin";
            public string kuerzel = "CON";
            public Color farbe = Color.white;
            [Tooltip("Kurs in R$ bei einem neuen Spielstand.")]
            public float startKurs = 100f;
            [Tooltip("Normale Wochenschwankung in Prozent (plus oder minus).")]
            [Range(0f, 50f)] public float schwankung = 4f;
        }

        [Tooltip("Teuerster Coin zuerst.")]
        public Coin[] coins =
        {
            new Coin { name = "Piece1Coin", kuerzel = "P1C", farbe = new Color(0.96f, 0.72f, 0.23f), startKurs = 21500f, schwankung = 3f },
            new Coin { name = "Etheon", kuerzel = "ETN", farbe = new Color(0.62f, 0.66f, 0.95f), startKurs = 1380f, schwankung = 5f },
            new Coin { name = "PuppyCoin", kuerzel = "PUP", farbe = new Color(0.95f, 0.55f, 0.35f), startKurs = 4.2f, schwankung = 9f },
            new Coin { name = "Solvex", kuerzel = "SVX", farbe = new Color(0.35f, 0.86f, 0.72f), startKurs = 0.35f, schwankung = 7f },
        };

        [Tooltip("Ingame-Minuten pro Kurswoche (7 Tage = 10080).")]
        public int wocheMinuten = 10080;

        [Tooltip("So viele Wochen merkt sich der Verlauf (Diagramm im Wallet).")]
        public int verlaufPunkte = 16;

        [Header("Seltene Ereignisse (Chance pro Woche, 0..1)")]
        [Range(0f, 1f)] public float pumpChance = 0.08f;
        [Tooltip("Ein Coin steigt um diesen Faktor (zufaellig dazwischen).")]
        public Vector2 pumpFaktor = new Vector2(1.6f, 3.2f);
        [Range(0f, 1f)] public float rugpullChance = 0.03f;
        [Tooltip("Ein Coin faellt auf diesen Anteil (fast null).")]
        public Vector2 rugpullFaktor = new Vector2(0.01f, 0.06f);
        [Range(0f, 1f)] public float crashChance = 0.05f;
        [Tooltip("Alle Coins fallen auf diesen Anteil.")]
        public Vector2 crashFaktor = new Vector2(0.45f, 0.7f);

        [Header("YOU ARE FUCKED WEEKEND")]
        [Range(0f, 1f)] public float yafwChance = 0.015f;
        [Tooltip("Alle Coins fallen extrem auf diesen Anteil; danach halbe Erholung.")]
        public Vector2 yafwFaktor = new Vector2(0.04f, 0.12f);

        static RioKryptoDaten _da;

        /// <summary>Die Daten aus Resources (fehlt die Datei: Standardwerte).</summary>
        public static RioKryptoDaten Da
        {
            get
            {
                if (_da == null) _da = Resources.Load<RioKryptoDaten>(Name);
                if (_da == null)
                {
                    _da = CreateInstance<RioKryptoDaten>();
                    _da.hideFlags = HideFlags.DontSave;
                }
                return _da;
            }
        }
    }
}
