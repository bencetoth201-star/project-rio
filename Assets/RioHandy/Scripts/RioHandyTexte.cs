using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Zahlen als Text aus Tabellen: Prozent, Zaehler, Entfernungen,
    /// Gespraechsdauer. Jede Tabelle entsteht beim ersten Gebrauch einmal;
    /// danach kostet keine Anzeige mehr eine Speicheranforderung.
    /// </summary>
    public static class RioHandyTexte
    {
        static string[] _prozent, _zahl, _meter, _km, _dauer;

        /// <summary>"87 %", 0 bis 100.</summary>
        public static string Prozent(int p)
        {
            if (_prozent == null)
            {
                _prozent = new string[101];
                for (int i = 0; i <= 100; i++) _prozent[i] = i + " %";
            }
            return _prozent[Mathf.Clamp(p, 0, 100)];
        }

        /// <summary>"7", ab 100 "99+".</summary>
        public static string Zahl(int n)
        {
            if (_zahl == null)
            {
                _zahl = new string[101];
                for (int i = 0; i < 100; i++) _zahl[i] = i.ToString();
                _zahl[100] = "99+";
            }
            return _zahl[Mathf.Clamp(n, 0, 100)];
        }

        /// <summary>"340 m" in Schritten von 10 m, ab 1 km "1,2 km".</summary>
        public static string Meter(float m)
        {
            if (m < 995f)
            {
                if (_meter == null)
                {
                    _meter = new string[100];
                    for (int i = 0; i < 100; i++) _meter[i] = (i * 10) + " m";
                }
                return _meter[Mathf.Clamp(Mathf.RoundToInt(m / 10f), 0, 99)];
            }
            if (_km == null)
            {
                _km = new string[1000];
                for (int i = 0; i < 1000; i++) _km[i] = (i / 10) + "," + (i % 10) + " km";
            }
            return _km[Mathf.Clamp(Mathf.RoundToInt(m / 100f), 10, 999)];
        }

        /// <summary>Gespraechsdauer "0:07", bis 59:59.</summary>
        public static string Dauer(int sekunden)
        {
            if (_dauer == null)
            {
                _dauer = new string[3600];
                for (int i = 0; i < 3600; i++) _dauer[i] = (i / 60) + ":" + (i % 60).ToString("00");
            }
            return _dauer[Mathf.Clamp(sekunden, 0, 3599)];
        }

        /// <summary>Faktor "1,2×" fuer die Empfindlichkeit, 0,1 bis 3,0.</summary>
        public static string Faktor(float f)
        {
            int z = Mathf.Clamp(Mathf.RoundToInt(f * 10f), 1, 30);
            if (_faktor == null)
            {
                _faktor = new string[31];
                for (int i = 0; i <= 30; i++) _faktor[i] = (i / 10) + "," + (i % 10) + "×";
            }
            return _faktor[z];
        }

        static string[] _faktor;

        /// <summary>
        /// Anzeigename einer Handy-App. Die Namen im Asset bleiben deutsch, weil
        /// Werkzeuge und Prefab-Pfade sie als Schluessel nutzen; im Spiel steht Englisch.
        /// </summary>
        public static string App(string name) => name switch
        {
            "Nachrichten" => "Messages",
            "Kontakte" => "Contacts",
            "Karte" => "Map",
            "Kamera" => "Camera",
            "Galerie" => "Gallery",
            "Einstellungen" => "Settings",
            _ => name
        };
    }
}
