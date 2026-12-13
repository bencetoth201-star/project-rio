using System;
using System.Collections.Generic;
using System.Globalization;
using Rio.Inventar;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Die Börse hinter der Aktien-App: Kurse aller <see cref="RioBoersenWert"/>e
    /// laufen alle 5 Spielminuten einen Zufallsschritt (Schwankung, Trend,
    /// leichter Zug zurueck zum Startkurs) und merken sich die letzten 60
    /// Punkte fuer den Chart. Ereignisse lassen Kurse springen:
    ///
    ///  - Casa Império abgeriegelt (RioAbriegelung) → IMPR faellt.
    ///  - Beute aus einem Heist gestohlen (RioBeute) → der Wert mit dem
    ///    passenden „heist" faellt je Teil.
    ///  - Missionen (Schnittstelle):
    ///
    ///        RioBoerse.Ereignis("IMPR", -12f, "Chef verhaftet");
    ///        RioBoerse.Kurs("RIOC");                 // fuer Bedingungen
    ///        RioBoerse.EreignisGemeldet += m => ...;  // auf Spruenge hoeren
    ///
    /// Portfolio (Stueck und Einstand) und Kurse stehen in PlayerPrefs.
    /// </summary>
    public static class RioBoerse
    {
        const string Vorsilbe = "Rio.Boerse.";
        public const int Punkte = 60, SchrittMinuten = 5;

        public struct Meldung
        {
            public string kuerzel, grund;
            public float prozent;
            public int minute;
        }

        /// <summary>Ein Kurs ist gesprungen (Ereignis, Heist, Mission).</summary>
        public static event Action<Meldung> EreignisGemeldet;

        /// <summary>Zaehlt jede Aenderung (Kursschritt, Kauf, Verkauf).</summary>
        public static int Stand { get; private set; }

        static readonly List<RioBoersenWert> _werte = new List<RioBoersenWert>();
        static readonly Dictionary<RioBoersenWert, List<float>> _verlauf = new Dictionary<RioBoersenWert, List<float>>();
        static readonly List<Meldung> _meldungen = new List<Meldung>();
        static readonly Dictionary<string, float> _heistFall = new Dictionary<string, float>();
        static bool _angemeldet;
        static int _letzterSchritt = -1;
        static NumberFormatInfo _zahlen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            EreignisGemeldet = null;
            Stand = 0;
            _werte.Clear();
            _verlauf.Clear();
            _meldungen.Clear();
            _heistFall.Clear();
            _angemeldet = false;
            _letzterSchritt = -1;
        }

        /// <summary>Beim Spielstart (Aktien-App, Hintergrund): Werte laden, Verlauf anlegen, Ereignisse abonnieren.</summary>
        public static void Einrichten(RioShopKatalog katalog)
        {
            if (katalog == null || _angemeldet) return;
            _angemeldet = true;
            foreach (var a in katalog.artikel)
            {
                if (!(a is RioBoersenWert w) || _verlauf.ContainsKey(w)) continue;
                _werte.Add(w);
                float kurs = PlayerPrefs.GetFloat(Vorsilbe + "Kurs." + w.Id, w.startKurs);
                _verlauf[w] = Rueckblick(w, kurs);
            }
            _letzterSchritt = RioUhr.Gesamtminuten / SchrittMinuten;
            RioUhr.ZeitGeaendert += _ => Takt();
            RioAbriegelung.Geaendert += (_, zu) =>
            {
                if (zu) Ereignis("IMPR", -9f, "Casa Império abgeriegelt");
            };
            RioBeute.Gestohlen += Gestohlen;
            Stand++;
        }

        public static IReadOnlyList<RioBoersenWert> Werte => _werte;
        public static IReadOnlyList<Meldung> Meldungen => _meldungen;

        public static RioBoersenWert Wert(string kuerzel)
        {
            foreach (var w in _werte)
                if (string.Equals(w.kuerzel, kuerzel, StringComparison.OrdinalIgnoreCase)) return w;
            return null;
        }

        public static IReadOnlyList<float> Verlauf(RioBoersenWert w) =>
            w != null && _verlauf.TryGetValue(w, out var v) ? v : (IReadOnlyList<float>)Array.Empty<float>();

        public static float Kurs(RioBoersenWert w)
        {
            var v = Verlauf(w);
            return v.Count > 0 ? v[v.Count - 1] : w != null ? w.startKurs : 0f;
        }

        public static float Kurs(string kuerzel) => Kurs(Wert(kuerzel));

        /// <summary>Aenderung in Prozent ueber den ganzen Chart (5 Spielstunden).</summary>
        public static float Aenderung(RioBoersenWert w)
        {
            var v = Verlauf(w);
            if (v.Count < 2 || v[0] <= 0f) return 0f;
            return (v[v.Count - 1] / v[0] - 1f) * 100f;
        }

        // ------------------------------------------------ Kurse

        /// <summary>Gerechneter Verlauf, der beim jetzigen Kurs endet (damit der Chart nie leer ist).</summary>
        static List<float> Rueckblick(RioBoersenWert w, float ende)
        {
            var r = new System.Random(w.Id.GetHashCode() ^ RioUhr.Tag);
            var v = new List<float>(Punkte + 1);
            float k = ende;
            for (int i = 0; i < Punkte; i++)
            {
                v.Add(k);
                k /= Mathf.Exp(Schritt(w, k, Gauss(r)));
            }
            v.Reverse();
            return v;
        }

        static float Gauss(System.Random r)
        {
            double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2));
        }

        /// <summary>Log-Rendite eines Kursschritts.</summary>
        static float Schritt(RioBoersenWert w, float kurs, float zufall)
        {
            float trend = w.trend / 100f * SchrittMinuten / 60f;
            float zurueck = -0.02f * Mathf.Log(Mathf.Max(0.01f, kurs) / Mathf.Max(0.01f, w.startKurs));
            return trend + zurueck + zufall * w.schwankung / 100f;
        }

        static readonly System.Random _zufall = new System.Random();

        static void Takt()
        {
            int schritt = RioUhr.Gesamtminuten / SchrittMinuten;
            if (schritt == _letzterSchritt) return;
            // Nach langer Pause hoechstens einen Chart voll nachholen
            int n = Mathf.Clamp(schritt - _letzterSchritt, 1, Punkte);
            _letzterSchritt = schritt;
            for (int i = 0; i < n; i++)
                foreach (var w in _werte)
                {
                    float k = Kurs(w);
                    Neu(w, k * Mathf.Exp(Schritt(w, k, Gauss(_zufall))));
                }
            _heistFall.Clear();
            Stand++;
        }

        static void Neu(RioBoersenWert w, float kurs)
        {
            kurs = Mathf.Max(0.01f, kurs);
            var v = _verlauf[w];
            v.Add(kurs);
            while (v.Count > Punkte) v.RemoveAt(0);
            PlayerPrefs.SetFloat(Vorsilbe + "Kurs." + w.Id, kurs);
        }

        /// <summary>
        /// Kurssprung (Mission, Ereignis): prozent z. B. -12 = faellt um 12 %.
        /// Gibt es das Kuerzel nicht, passiert nichts (false).
        /// </summary>
        public static bool Ereignis(string kuerzel, float prozent, string grund)
        {
            var w = Wert(kuerzel);
            if (w == null) return false;
            Neu(w, Kurs(w) * (1f + prozent / 100f));
            var m = new Meldung { kuerzel = w.kuerzel, grund = grund, prozent = prozent, minute = RioUhr.Gesamtminuten };
            _meldungen.Insert(0, m);
            while (_meldungen.Count > 8) _meldungen.RemoveAt(_meldungen.Count - 1);
            if (Anzahl(w) > 0 || Mathf.Abs(prozent) >= 8f)
                RioInventar.Melden("Börse: " + w.kuerzel + " " + ProzentText(prozent) + " · " + grund);
            Stand++;
            EreignisGemeldet?.Invoke(m);
            return true;
        }

        static void Gestohlen(RioBeute b)
        {
            if (b == null || b.Ausruestung || b.Wert <= 0) return;
            // Alle Namen bis zur Wurzel (das Heist-Modell kann unter einer Welt-Gruppe haengen)
            var ort = new System.Text.StringBuilder();
            for (var t = b.transform; t != null; t = t.parent) ort.Append(t.name.ToLowerInvariant()).Append('/');
            string pfad = ort.ToString();
            foreach (var w in _werte)
            {
                if (string.IsNullOrEmpty(w.heist) || !pfad.Contains(w.heist.ToLowerInvariant())) continue;
                // Je Heist hoechstens 25 % je Kursschritt
                _heistFall.TryGetValue(w.kuerzel, out float schon);
                float fall = Mathf.Min(w.heistFall, 25f - schon);
                if (fall <= 0.01f) continue;
                _heistFall[w.kuerzel] = schon + fall;
                Ereignis(w.kuerzel, -fall, "Überfall: " + b.Art + " gestohlen");
            }
        }

        // ------------------------------------------------ Portfolio

        public static int Anzahl(RioBoersenWert w) => w != null ? PlayerPrefs.GetInt(Vorsilbe + "Anzahl." + w.Id, 0) : 0;

        /// <summary>Was die Stuecke zusammen gekostet haben (R$).</summary>
        public static float Einstand(RioBoersenWert w) => w != null ? PlayerPrefs.GetFloat(Vorsilbe + "Einstand." + w.Id, 0f) : 0f;

        public static float Wertjetzt(RioBoersenWert w) => Anzahl(w) * Kurs(w);

        /// <summary>Gewinn/Verlust der gehaltenen Stuecke (R$).</summary>
        public static float GuV(RioBoersenWert w) => Wertjetzt(w) - Einstand(w);

        public static float Realisiert => PlayerPrefs.GetFloat(Vorsilbe + "Realisiert", 0f);

        public static float DepotWert
        {
            get
            {
                float s = 0f;
                foreach (var w in _werte) s += Wertjetzt(w);
                return s;
            }
        }

        public static float DepotGuV
        {
            get
            {
                float s = 0f;
                foreach (var w in _werte) s += GuV(w);
                return s;
            }
        }

        /// <summary>Preis fuer n Stueck (ganze R$, aufgerundet).</summary>
        public static int Preis(RioBoersenWert w, int n) => Mathf.CeilToInt(Kurs(w) * n);

        /// <summary>Erloes fuer n Stueck (ganze R$, abgerundet).</summary>
        public static int Erloes(RioBoersenWert w, int n) => Mathf.FloorToInt(Kurs(w) * n);

        /// <summary>So viele Stueck kann man mit dem Kontostand kaufen.</summary>
        public static int Leistbar(RioBoersenWert w)
        {
            float k = Kurs(w);
            return k > 0f ? Mathf.FloorToInt(RioGeld.Kontostand / k) : 0;
        }

        public static bool Kaufen(RioBoersenWert w, int n)
        {
            if (w == null || n <= 0) return false;
            int preis = Preis(w, n);
            if (!RioGeld.Bezahlen(preis, "Börse: " + n + "× " + w.kuerzel)) return false;
            PlayerPrefs.SetInt(Vorsilbe + "Anzahl." + w.Id, Anzahl(w) + n);
            PlayerPrefs.SetFloat(Vorsilbe + "Einstand." + w.Id, Einstand(w) + preis);
            PlayerPrefs.Save();
            Stand++;
            return true;
        }

        public static int Verkaufen(RioBoersenWert w, int n)
        {
            int da = Anzahl(w);
            if (w == null || n <= 0 || da < n) return 0;
            int erloes = Erloes(w, n);
            float einstandAnteil = Einstand(w) * n / da;
            PlayerPrefs.SetInt(Vorsilbe + "Anzahl." + w.Id, da - n);
            PlayerPrefs.SetFloat(Vorsilbe + "Einstand." + w.Id, Mathf.Max(0f, Einstand(w) - einstandAnteil));
            PlayerPrefs.SetFloat(Vorsilbe + "Realisiert", Realisiert + erloes - einstandAnteil);
            PlayerPrefs.Save();
            RioGeld.Buchen(erloes, "Börse: " + n + "× " + w.kuerzel + " verkauft");
            Stand++;
            return erloes;
        }

        // ------------------------------------------------ Text

        /// <summary>"R$ 48,37" (unter 1000 mit Centavos), "R$ 1.234".</summary>
        public static string KursText(float kurs)
        {
            if (_zahlen == null)
            {
                _zahlen = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
                _zahlen.NumberGroupSeparator = ".";
                _zahlen.NumberDecimalSeparator = ",";
            }
            return "R$ " + kurs.ToString(kurs >= 1000f ? "N0" : "N2", _zahlen);
        }

        /// <summary>"+2,4 %" / "−1,8 %".</summary>
        public static string ProzentText(float p) =>
            (p >= 0f ? "+" : "−") + Mathf.Abs(p).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " %";

        /// <summary>Gespeichertes loeschen (Test).</summary>
        public static void AllesLoeschen()
        {
            foreach (var w in _werte)
            {
                PlayerPrefs.DeleteKey(Vorsilbe + "Kurs." + w.Id);
                PlayerPrefs.DeleteKey(Vorsilbe + "Anzahl." + w.Id);
                PlayerPrefs.DeleteKey(Vorsilbe + "Einstand." + w.Id);
            }
            PlayerPrefs.DeleteKey(Vorsilbe + "Realisiert");
            Stand++;
        }
    }
}
