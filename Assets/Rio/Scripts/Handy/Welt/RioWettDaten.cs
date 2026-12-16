using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Alles fuer die Wetten-App (Assets/Rio/Daten/Shops/Wetten/Wetten.asset):
    /// die fiktiven Teams mit Staerke, wie oft Spiele laufen, Quoten-Marge
    /// und der hoechste Einsatz je Gang-Rang. Werte frei im Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Wett-Daten", fileName = "Wetten")]
    public class RioWettDaten : ScriptableObject
    {
        [Serializable]
        public class Team
        {
            public string name = "Team";
            [Tooltip("Kurzname fuer enge Zeilen (3-4 Buchstaben).")]
            public string kurz = "TEA";
            [Tooltip("Staerke 40-95: bestimmt Quoten und Ausgang.")]
            [Range(40, 95)] public int staerke = 70;
            public Color farbe = Color.white;
        }

        public Team[] teams = Array.Empty<Team>();

        [Header("Spielplan")]
        [Tooltip("So viele kommende Spiele stehen immer zur Wahl.")]
        public int spieleOffen = 4;
        [Tooltip("Spielminuten von Anpfiff bis Ergebnis (1 Spielminute = 1 echte Sekunde).")]
        public int spielDauer = 45;
        [Tooltip("Spielminuten zwischen zwei Anpfiffen.")]
        public int abstand = 20;
        [Tooltip("Erster Anpfiff so viele Spielminuten nach dem Oeffnen.")]
        public int vorlauf = 25;

        [Header("Quoten")]
        [Tooltip("Marge des Buchmachers (0.07 = 7 %).")]
        [Range(0f, 0.3f)] public float marge = 0.07f;
        [Tooltip("Heimvorteil in Staerke-Punkten.")]
        public float heimVorteil = 4f;

        [Header("Einsatz")]
        [Tooltip("Hoechster Einsatz je Rang (Index = RioRang.Stufe: Olheiro, Vapor, Soldado, Gerente, Frente, Dono).")]
        public int[] maxEinsatz = { 500, 1000, 2500, 5000, 10000, 25000 };
        [Tooltip("Knoepfe zum Waehlen des Einsatzes (R$).")]
        public int[] einsaetze = { 100, 250, 500, 1000, 2500, 5000, 10000, 25000 };
    }
}
