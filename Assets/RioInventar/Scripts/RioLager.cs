using System.Collections.Generic;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// StashStorage: Lager fuer Bricks an Auto und Haus, unbegrenzt.
    /// In der Naehe zeigt die Schnellleiste zwei Knoepfe: EINLAGERN (alle
    /// Bricks, Taste F) und HOLEN (so viele, wie ins Limit passen, Taste T).
    ///
    /// An das Auto-Prefab haengen; am Haus am besten an ein leeres Objekt
    /// an der Tuer (die Reichweite zaehlt ab diesem Punkt).
    /// </summary>
    [AddComponentMenu("Rio/StashStorage (Lager)")]
    public class RioLager : MonoBehaviour
    {
        [Tooltip("Name im Knopf, z. B. Auto oder Haus.")]
        public string anzeigeName = "Lager";

        [Tooltip("Bricks im Lager.")]
        public int bricks;

        [Tooltip("So nah muss der Spieler sein (m).")]
        public float reichweite = 3.5f;

        public static readonly List<RioLager> Alle = new List<RioLager>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => Alle.Clear();

        void OnEnable()
        {
            if (!Alle.Contains(this)) Alle.Add(this);
        }

        void OnDisable() => Alle.Remove(this);

        /// <summary>Das naechste Lager in Reichweite, oder null.</summary>
        public static RioLager Naechstes(Vector3 p)
        {
            RioLager bestes = null;
            float best = float.MaxValue;
            foreach (var l in Alle)
            {
                if (l == null) continue;
                float d = (l.transform.position - p).sqrMagnitude;
                if (d <= l.reichweite * l.reichweite && d < best)
                {
                    best = d;
                    bestes = l;
                }
            }
            return bestes;
        }

        /// <summary>Alle Bricks des Spielers hierher.</summary>
        public int Einlagern()
        {
            // Abgeben meldet die Menge (Hinweis unten), hier nur der Fehlfall
            int n = RioInventar.Abgeben(RioGut.Brick, RioInventar.Bricks);
            bricks += n;
            if (n == 0) RioInventar.Warnen("Keine Bricks dabei");
            return n;
        }

        /// <summary>Bricks zum Spieler, so viele ins Limit passen.</summary>
        public int Auslagern()
        {
            // Aufnehmen meldet die Menge (Hinweis unten), hier nur der Fehlfall
            int n = RioInventar.Aufnehmen(RioGut.Brick, bricks);
            bricks -= n;
            if (n == 0) RioInventar.Warnen(bricks > 0 ? "Kein Platz für Bricks" : "Lager ist leer");
            return n;
        }
    }
}
