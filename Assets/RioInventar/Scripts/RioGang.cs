using System;
using System.Collections.Generic;
using Rio.Handy;
using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// Die Gang nimmt beim Tod die Premium-Waffen an sich. Zurueck gibt es
    /// sie fuer einen Teil des Einkaufspreises (RioInventarDaten,
    /// vorerst 30 %) vom Konto (RioGeld), und der Rang sinkt um 1.
    /// Vorerst nur Liste und Methode; die Oberflaeche kommt spaeter.
    /// </summary>
    public static class RioGang
    {
        public sealed class Pfand
        {
            public RioWaffenDaten daten;
            public int preis;
        }

        /// <summary>Was die Gang gerade vom Spieler hat.</summary>
        public static readonly List<Pfand> Beschlagnahmt = new List<Pfand>();
        public static event Action Geaendert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Beschlagnahmt.Clear();
            Geaendert = null;
        }

        /// <summary>Eine Premium-Waffe geht an die Gang.</summary>
        public static void Abgeben(RioWaffenDaten d)
        {
            if (d == null) return;
            int preis = Mathf.RoundToInt(Mathf.Max(0, d.einkaufspreis) * RioInventarDaten.Da.rueckkaufAnteil);
            Beschlagnahmt.Add(new Pfand { daten = d, preis = preis });
            Geaendert?.Invoke();
        }

        /// <summary>
        /// Waffe i zurueckkaufen: zahlt vom Konto, legt sie ins Waffenrad,
        /// Rang -1. False: kein Platz oder zu wenig Geld (nichts passiert).
        /// </summary>
        public static bool Zurueckkaufen(int i)
        {
            if (i < 0 || i >= Beschlagnahmt.Count) return false;
            var p = Beschlagnahmt[i];
            var inv = RioWaffenInventar.Spieler;
            if (inv == null) return false;
            if (inv.Voll)
            {
                RioInventar.Melden("Kein Platz im Waffenrad");
                return false;
            }
            if (!RioGeld.Bezahlen(p.preis, "Rückkauf " + p.daten.anzeigeName))
            {
                RioInventar.Melden("Zu wenig Geld für den Rückkauf");
                return false;
            }
            inv.Hinzufuegen(p.daten, p.daten.magazin, 0);
            Beschlagnahmt.RemoveAt(i);
            RioRang.Absteigen();
            RioInventar.Melden(p.daten.anzeigeName + " zurück, Rang: " + RioRang.Name);
            Geaendert?.Invoke();
            return true;
        }
    }
}
