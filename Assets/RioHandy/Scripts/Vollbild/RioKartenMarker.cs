using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>Was ein Marker auf der Karte zeigt.</summary>
    public enum RioMarkerArt { Haus, Treffpunkt, Lieferung }

    /// <summary>
    /// Feste Orte auf der Karten-App: eigene Haeuser (Imóveis), der
    /// Treffpunkt (Hehler-Uebergabe), spaeter Lieferungen. Die Karte zeichnet sie,
    /// antippen setzt den Wegpunkt genau darauf. Missionen koennen hier
    /// genauso eintragen.
    ///
    ///     RioKartenMarker.Setzen("haus_tijuca", ort, RioMarkerArt.Haus, "Apartamento Tijuca");
    ///     RioKartenMarker.Loeschen("haus_tijuca");
    /// </summary>
    public static class RioKartenMarker
    {
        public struct Marker
        {
            public string id, titel;
            public Vector3 ort;
            public RioMarkerArt art;
        }

        static readonly List<Marker> _alle = new List<Marker>();

        public static IReadOnlyList<Marker> Alle => _alle;

        /// <summary>Zaehlt bei jeder Aenderung hoch.</summary>
        public static int Stand { get; private set; }

        public static event Action Geaendert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _alle.Clear();
            Geaendert = null;
            Stand = 0;
        }

        /// <summary>Marker setzen; gibt es die Kennung schon, wird er verschoben.</summary>
        public static void Setzen(string id, Vector3 ort, RioMarkerArt art, string titel)
        {
            var m = new Marker { id = id, ort = ort, art = art, titel = titel };
            int i = Index(id);
            if (i >= 0) _alle[i] = m;
            else _alle.Add(m);
            Stand++;
            Geaendert?.Invoke();
        }

        public static void Loeschen(string id)
        {
            int i = Index(id);
            if (i < 0) return;
            _alle.RemoveAt(i);
            Stand++;
            Geaendert?.Invoke();
        }

        public static bool Gibt(string id) => Index(id) >= 0;

        static int Index(string id)
        {
            for (int i = 0; i < _alle.Count; i++)
                if (_alle[i].id == id) return i;
            return -1;
        }
    }
}
