using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Was der Spieler in den Vollbild-Apps gekauft hat (Kleidung, Haeuser)
    /// und ein paar Werte dazu (getragene Kleidung, Escort-Buchung),
    /// gespeichert in PlayerPrefs wie RioGeld. Waffen, Munition und Westen
    /// gehen direkt ins Inventar und stehen hier nicht.
    ///
    /// Schluessel: "Rio.Kaeufe.Besitz" (Kennungen mit | getrennt) und
    /// "Rio.Kaeufe.&lt;Name&gt;" fuer die Werte.
    /// </summary>
    public static class RioKaeufe
    {
        const string BesitzSchluessel = "Rio.Kaeufe.Besitz";
        const string Vorsilbe = "Rio.Kaeufe.";

        static readonly HashSet<string> _besitz = new HashSet<string>();
        static bool _geladen;

        /// <summary>Zaehlt bei jeder Aenderung hoch (Apps frischen danach auf).</summary>
        public static int Stand { get; private set; }

        public static event Action Geaendert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _besitz.Clear();
            _geladen = false;
            Geaendert = null;
            Stand = 0;
        }

        public static bool Hat(string id)
        {
            Laden();
            return !string.IsNullOrEmpty(id) && _besitz.Contains(id);
        }

        public static bool Hat(RioShopArtikel a) => a != null && Hat(a.Id);

        public static void Dazu(RioShopArtikel a)
        {
            if (a == null) return;
            Laden();
            if (_besitz.Add(a.Id)) Speichern();
        }

        public static void Weg(RioShopArtikel a)
        {
            if (a == null) return;
            Laden();
            if (_besitz.Remove(a.Id)) Speichern();
        }

        /// <summary>Ein gespeicherter Wert ("" wenn keiner).</summary>
        public static string Wert(string schluessel) => PlayerPrefs.GetString(Vorsilbe + schluessel, "");

        /// <summary>Wert speichern; leer loescht ihn.</summary>
        public static void WertSetzen(string schluessel, string wert)
        {
            if (Wert(schluessel) == (wert ?? "")) return;
            if (string.IsNullOrEmpty(wert)) PlayerPrefs.DeleteKey(Vorsilbe + schluessel);
            else PlayerPrefs.SetString(Vorsilbe + schluessel, wert);
            PlayerPrefs.Save();
            Stand++;
            Geaendert?.Invoke();
        }

        /// <summary>Alles vergessen (Entwickler-Knopf, Tests). Geld bleibt.</summary>
        public static void AllesLoeschen(IEnumerable<string> werte)
        {
            Laden();
            _besitz.Clear();
            PlayerPrefs.DeleteKey(BesitzSchluessel);
            if (werte != null)
                foreach (var w in werte) PlayerPrefs.DeleteKey(Vorsilbe + w);
            PlayerPrefs.Save();
            Stand++;
            Geaendert?.Invoke();
        }

        static void Speichern()
        {
            PlayerPrefs.SetString(BesitzSchluessel, string.Join("|", _besitz));
            // Auch RioGeld schreibt nur in PlayerPrefs: so ist der Kauf samt Bezahlung auf der Platte
            PlayerPrefs.Save();
            Stand++;
            Geaendert?.Invoke();
        }

        static void Laden()
        {
            if (_geladen) return;
            _geladen = true;
            _besitz.Clear();
            foreach (var t in PlayerPrefs.GetString(BesitzSchluessel, "").Split('|'))
                if (t.Length > 0) _besitz.Add(t);
        }
    }

    /// <summary>
    /// Kleiderschrank: gekaufte Kleidung (RioKaeufe) und je Platz am Koerper
    /// das getragene Stueck. Die Figur zeigt es noch nicht (sie folgt dem
    /// Charakterblatt); gespeichert wird es schon.
    /// </summary>
    public static class RioKleiderschrank
    {
        static string Schluessel(int platz) => "Getragen." + platz;

        /// <summary>Kennung des getragenen Stuecks an diesem Platz ("" = nichts).</summary>
        public static string Getragen(int platz) => RioKaeufe.Wert(Schluessel(platz));

        public static bool Traegt(RioKleidungArtikel a) => a != null && Getragen(a.kategorie) == a.Id;

        public static void Anziehen(RioKleidungArtikel a)
        {
            if (a != null && RioKaeufe.Hat(a)) RioKaeufe.WertSetzen(Schluessel(a.kategorie), a.Id);
        }

        public static void Ausziehen(int platz) => RioKaeufe.WertSetzen(Schluessel(platz), "");

        /// <summary>Alle Schluessel fuer RioKaeufe.AllesLoeschen.</summary>
        public static IEnumerable<string> Schluessel()
        {
            for (int i = 0; i < RioKleidungArtikel.Plaetze.Length; i++) yield return Schluessel(i);
        }
    }
}
