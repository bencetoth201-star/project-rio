using System;
using System.Collections.Generic;
using Rio.Inventar;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Das Wettbuero hinter der Wetten-App: fiktive Fussballspiele mit
    /// Quoten aus der Staerke der Teams (<see cref="RioWettDaten"/>). Bis zum
    /// Anpfiff kann man auf Heimsieg (1), Remis (X) oder Auswaertssieg (2)
    /// setzen; nach der Spieldauer (Spielminuten) wuerfelt es das Ergebnis
    /// nach den Wahrscheinlichkeiten hinter den Quoten. Gewinn = Einsatz ×
    /// Quote aufs Konto (Banco), der Einsatz geht beim Setzen ab.
    ///
    /// Offene Wetten und die letzten Ergebnisse stehen in PlayerPrefs; was
    /// beim Beenden noch offen war, wird beim naechsten Start ausgewertet.
    /// Missionen koennen auf <see cref="Ausgewertet"/> hoeren.
    /// </summary>
    public static class RioWettbuero
    {
        const string Schluessel = "Rio.Wetten";
        const int Verlauf = 12;

        [Serializable]
        public class Spiel
        {
            public int id, heim, gast, anpfiff, abpfiff;
            public float pHeim, pRemis, pGast;
            public float[] quoten = new float[3];
            /// <summary>-1 offen, sonst 0 Heim, 1 Remis, 2 Gast.</summary>
            public int ergebnis = -1;
            public int toreHeim, toreGast;
        }

        [Serializable]
        public class Wette
        {
            public int spiel, tipp, einsatz;
            public float quote, p;
            public string heim, gast;
            /// <summary>0 offen, 1 gewonnen, 2 verloren.</summary>
            public int ausgang;
            public int gewinn;
            public string ergebnis = "";
        }

        [Serializable]
        class Speicher
        {
            public List<Wette> wetten = new List<Wette>();
        }

        /// <summary>Eine Wette ist entschieden.</summary>
        public static event Action<Wette> Ausgewertet;

        /// <summary>Zaehlt jede Aenderung (App baut neu).</summary>
        public static int Stand { get; private set; }

        static RioWettDaten _daten;
        static readonly List<Spiel> _spiele = new List<Spiel>();
        static Speicher _speicher;
        static int _naechsteId = 1;
        static bool _angemeldet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Ausgewertet = null;
            Stand = 0;
            _daten = null;
            _spiele.Clear();
            _speicher = null;
            _naechsteId = 1;
            _angemeldet = false;
        }

        public static RioWettDaten Daten => _daten;
        public static IReadOnlyList<Spiel> Spiele => _spiele;
        public static IReadOnlyList<Wette> Wetten => S.wetten;

        static Speicher S
        {
            get
            {
                if (_speicher != null) return _speicher;
                string json = PlayerPrefs.GetString(Schluessel, "");
                try
                {
                    _speicher = string.IsNullOrEmpty(json) ? new Speicher() : JsonUtility.FromJson<Speicher>(json);
                }
                catch (Exception)
                {
                    _speicher = null;
                }
                if (_speicher == null) _speicher = new Speicher();
                return _speicher;
            }
        }

        /// <summary>Beim Spielstart (Wetten-App, Hintergrund): Daten merken, Alt-Wetten auswerten, Spiele planen.</summary>
        public static void Einrichten(RioWettDaten d)
        {
            if (d == null) return;
            _daten = d;
            if (_angemeldet) return;
            _angemeldet = true;
            // Was beim letzten Mal offen blieb (die Spiele gibt es nicht mehr): jetzt auswerten
            foreach (var w in S.wetten)
                if (w.ausgang == 0) Entscheiden(w, Wuerfeln(w), "Ergebnis vom letzten Mal");
            Speichern();
            Planen();
            RioUhr.ZeitGeaendert += _ => Takt();
        }

        // ------------------------------------------------ Einsatz

        /// <summary>Hoechster Einsatz beim jetzigen Rang.</summary>
        public static int MaxEinsatz
        {
            get
            {
                var m = _daten != null ? _daten.maxEinsatz : null;
                if (m == null || m.Length == 0) return 1000;
                return m[Mathf.Clamp(RioRang.Stufe, 0, m.Length - 1)];
            }
        }

        public static RioWettDaten.Team Team(int i) =>
            _daten != null && i >= 0 && i < _daten.teams.Length ? _daten.teams[i] : null;

        public static Spiel SpielMit(int id)
        {
            foreach (var s in _spiele)
                if (s.id == id) return s;
            return null;
        }

        /// <summary>Die Wette des Spielers auf ein Spiel (null: keine).</summary>
        public static Wette WetteAuf(int spielId)
        {
            foreach (var w in S.wetten)
                if (w.spiel == spielId && w.ausgang == 0) return w;
            return null;
        }

        public enum Grund { Ok, Angepfiffen, SchonGesetzt, UeberMax, ZuWenigGeld, Ungueltig }

        public static Grund Pruefen(Spiel s, int einsatz, RioZahlart art = RioZahlart.Banco)
        {
            if (s == null || einsatz <= 0) return Grund.Ungueltig;
            if (RioUhr.Gesamtminuten >= s.anpfiff) return Grund.Angepfiffen;
            if (WetteAuf(s.id) != null) return Grund.SchonGesetzt;
            if (einsatz > MaxEinsatz) return Grund.UeberMax;
            if (!RioZahlung.Reicht(art, einsatz)) return Grund.ZuWenigGeld;
            return Grund.Ok;
        }

        /// <summary>Setzen: Einsatz geht von der gewaehlten Zahlart ab (Banco oder Bargeld-Einzahlung).</summary>
        public static bool Setzen(Spiel s, int tipp, int einsatz, RioZahlart art = RioZahlart.Banco)
        {
            if (Pruefen(s, einsatz, art) != Grund.Ok || tipp < 0 || tipp > 2) return false;
            var h = Team(s.heim);
            var g = Team(s.gast);
            if (!RioZahlung.Abbuchen(art, einsatz, "Bet: " + h.name + " – " + g.name, out _)) return false;
            S.wetten.Insert(0, new Wette
            {
                spiel = s.id,
                tipp = tipp,
                einsatz = einsatz,
                quote = s.quoten[tipp],
                p = tipp == 0 ? s.pHeim : tipp == 1 ? s.pRemis : s.pGast,
                heim = h.name,
                gast = g.name,
            });
            Kuerzen();
            Speichern();
            return true;
        }

        // ------------------------------------------------ Spielplan

        static void Takt()
        {
            if (_daten == null) return;
            int jetzt = RioUhr.Gesamtminuten;
            bool neu = false;
            foreach (var s in _spiele)
            {
                if (s.ergebnis >= 0 || jetzt < s.abpfiff) continue;
                Ausspielen(s);
                neu = true;
            }
            // Abgelaufene Spiele nach einer Weile aus der Liste
            int vorher = _spiele.Count;
            _spiele.RemoveAll(s => s.ergebnis >= 0 && jetzt > s.abpfiff + 45);
            if (_spiele.Count != vorher) neu = true;
            if (Planen()) neu = true;
            if (neu) Stand++;
        }

        /// <summary>Haelt genug kommende Spiele bereit. true: es kam eins dazu.</summary>
        static bool Planen()
        {
            if (_daten == null || _daten.teams.Length < 2) return false;
            int jetzt = RioUhr.Gesamtminuten;
            int kommend = 0, letzter = jetzt + _daten.vorlauf - _daten.abstand;
            foreach (var s in _spiele)
            {
                if (s.anpfiff > jetzt) kommend++;
                letzter = Mathf.Max(letzter, s.anpfiff);
            }
            bool neu = false;
            int schutz = 0;
            while (kommend < _daten.spieleOffen && schutz++ < 20)
            {
                int anpfiff = Mathf.Max(jetzt + _daten.vorlauf, letzter + _daten.abstand);
                _spiele.Add(Neu(anpfiff));
                letzter = anpfiff;
                kommend++;
                neu = true;
            }
            if (neu) Stand++;
            return neu;
        }

        static Spiel Neu(int anpfiff)
        {
            int n = _daten.teams.Length;
            // Teams, die gerade nicht spielen oder angesetzt sind
            var frei = new List<int>();
            for (int i = 0; i < n; i++)
            {
                bool belegt = false;
                foreach (var s in _spiele)
                    if (s.ergebnis < 0 && (s.heim == i || s.gast == i)) belegt = true;
                if (!belegt) frei.Add(i);
            }
            if (frei.Count < 2)
            {
                frei.Clear();
                for (int i = 0; i < n; i++) frei.Add(i);
            }
            int a = frei[UnityEngine.Random.Range(0, frei.Count)];
            frei.Remove(a);
            int b = frei[UnityEngine.Random.Range(0, frei.Count)];

            var sp = new Spiel { id = _naechsteId++, heim = a, gast = b, anpfiff = anpfiff, abpfiff = anpfiff + _daten.spielDauer };
            float diff = (_daten.teams[a].staerke + _daten.heimVorteil - _daten.teams[b].staerke) / 10f;
            sp.pRemis = Mathf.Clamp(0.29f - 0.035f * Mathf.Abs(diff), 0.12f, 0.3f);
            sp.pHeim = (1f - sp.pRemis) / (1f + Mathf.Exp(-diff * 0.9f));
            sp.pGast = 1f - sp.pRemis - sp.pHeim;
            sp.quoten[0] = Quote(sp.pHeim);
            sp.quoten[1] = Quote(sp.pRemis);
            sp.quoten[2] = Quote(sp.pGast);
            return sp;
        }

        static float Quote(float p) => Mathf.Max(1.05f, Mathf.Round(100f / (p * (1f + _daten.marge))) / 100f);

        /// <summary>Ergebnis wuerfeln (nach den Wahrscheinlichkeiten) und die Wetten darauf auswerten.</summary>
        static void Ausspielen(Spiel s)
        {
            float r = UnityEngine.Random.value;
            s.ergebnis = r < s.pHeim ? 0 : r < s.pHeim + s.pRemis ? 1 : 2;
            if (s.ergebnis == 1)
            {
                s.toreHeim = s.toreGast = UnityEngine.Random.Range(0, 3) + (UnityEngine.Random.value < 0.15f ? 1 : 0);
            }
            else
            {
                int sieger = UnityEngine.Random.Range(1, 5), verlierer = UnityEngine.Random.Range(0, sieger);
                s.toreHeim = s.ergebnis == 0 ? sieger : verlierer;
                s.toreGast = s.ergebnis == 0 ? verlierer : sieger;
            }
            string text = s.toreHeim + ":" + s.toreGast;
            foreach (var w in S.wetten)
                if (w.spiel == s.id && w.ausgang == 0) Entscheiden(w, s.ergebnis, text);
            Speichern();
        }

        /// <summary>Ausgang fuer eine Wette ohne Spiel (alte Sitzung): nach ihrer Wahrscheinlichkeit.</summary>
        static int Wuerfeln(Wette w) => UnityEngine.Random.value < w.p ? w.tipp : (w.tipp + 1) % 3;

        static void Entscheiden(Wette w, int ergebnis, string text)
        {
            bool gewonnen = ergebnis == w.tipp;
            w.ausgang = gewonnen ? 1 : 2;
            w.ergebnis = text;
            w.gewinn = gewonnen ? Mathf.RoundToInt(w.einsatz * w.quote) : 0;
            if (gewonnen)
            {
                RioGeld.Buchen(w.gewinn, "Bet won: " + w.heim + " – " + w.gast);
                RioInventar.Melden("Bet won: " + RioGeld.Text(w.gewinn, true));
            }
            else RioInventar.Melden("Bet lost: " + w.heim + " – " + w.gast + " " + text);
            Stand++;
            Ausgewertet?.Invoke(w);
        }

        static void Kuerzen()
        {
            // Offene bleiben immer, entschiedene nur die letzten
            int entschieden = 0;
            for (int i = 0; i < S.wetten.Count; i++)
            {
                if (S.wetten[i].ausgang == 0) continue;
                if (++entschieden > Verlauf) S.wetten.RemoveAt(i--);
            }
        }

        static void Speichern()
        {
            Kuerzen();
            PlayerPrefs.SetString(Schluessel, JsonUtility.ToJson(S));
            PlayerPrefs.Save();
            Stand++;
        }

        public static string TippName(int tipp) => tipp == 0 ? "1" : tipp == 1 ? "X" : "2";

        /// <summary>"2,10".</summary>
        public static string QuoteText(float q) => q.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        /// <summary>Gespeichertes loeschen (Test).</summary>
        public static void AllesLoeschen()
        {
            PlayerPrefs.DeleteKey(Schluessel);
            _speicher = null;
            Stand++;
        }
    }
}
