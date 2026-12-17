using System;
using System.Globalization;
using Rio.Inventar;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Der Hehler (Logik der Hehler-App): was der Spieler verkaufen kann,
    /// was der Hehler gerade zahlt, Verkauf gegen Geld aufs Konto (Banco).
    ///
    /// Bestand: Drogen und Bricks aus dem Inventar (<see cref="RioInventar"/>),
    /// Beute und Wertsachen aus dem Beutesack hier (PlayerPrefs). Heist-Beute
    /// (<see cref="RioBeute.Gestohlen"/>) mit passender Art landet von selbst
    /// im Beutesack.
    ///
    /// Preis = Grundpreis × Viertel (wo die Figur steht) × Tageszeit × Regen,
    /// Faktoren im <see cref="RioHehlerKatalog"/>. Missionen koennen auf
    /// <see cref="Verkauft"/> hoeren.
    ///
    /// Grosse Verkaeufe gehen auch als Uebergabe am Treffpunkt (mehr Geld):
    /// Ware ist sofort weg, Marker und Wegpunkt auf der Karte, das Geld kommt,
    /// wenn die Figur am Treffpunkt ist.
    /// </summary>
    public static class RioHehler
    {
        const string Vorsilbe = "Rio.Hehler.";
        const string UebergabeSchluessel = "Uebergabe";
        public const string Marker = "Hehler";
        const float TreffAbstand = 6f;

        /// <summary>Verkauft: Ware, Menge, Betrag.</summary>
        public static event Action<RioHehlerWare, int, int> Verkauft;

        /// <summary>Zaehlt jede Aenderung am Beutesack (Apps bauen neu).</summary>
        public static int Stand { get; private set; }

        static RioHehlerKatalog _katalog;
        static bool _angemeldet;

        // Laufende Uebergabe
        static RioHehlerWare _uWare;
        static int _uMenge, _uBetrag;
        static Vector3 _uOrt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Verkauft = null;
            Stand = 0;
            _katalog = null;
            _angemeldet = false;
            _uWare = null;
        }

        public static RioHehlerKatalog Katalog => _katalog;

        /// <summary>Beim Spielstart (App-Prefab, Hintergrund): Katalog merken, Beute-Haken, Uebergabe wiederherstellen.</summary>
        public static void Einrichten(RioHehlerKatalog k)
        {
            _katalog = k;
            if (_angemeldet) return;
            _angemeldet = true;
            RioBeute.Gestohlen += BeuteGestohlen;
            RioUhr.ZeitGeaendert += _ => UebergabePruefen();
            UebergabeLaden();
        }

        static void BeuteGestohlen(RioBeute b)
        {
            if (b == null || b.Ausruestung || _katalog == null || string.IsNullOrEmpty(b.Art)) return;
            foreach (var a in _katalog.artikel)
                if (a is RioHehlerWare w && w.quelle == RioHehlerQuelle.Beutesack && w.beuteArt == b.Art)
                {
                    Dazu(w, 1);
                    return;
                }
        }

        // ------------------------------------------------ Bestand

        static string BestandSchluessel(RioHehlerWare w) => Vorsilbe + "Bestand." + w.Id;

        /// <summary>Wie viele der Spieler davon hat.</summary>
        public static int Bestand(RioHehlerWare w)
        {
            if (w == null) return 0;
            if (w.quelle == RioHehlerQuelle.Inventar) return RioInventar.Anzahl(w.gut);
            return PlayerPrefs.GetInt(BestandSchluessel(w), Mathf.Max(0, w.startBestand));
        }

        /// <summary>In den Beutesack (Inventar-Ware: ins Inventar, so viel passt).</summary>
        public static void Dazu(RioHehlerWare w, int n)
        {
            if (w == null || n == 0) return;
            if (w.quelle == RioHehlerQuelle.Inventar)
            {
                if (n > 0) RioInventar.Dazu(w.gut, n);
                else RioInventar.Weg(w.gut, -n);
            }
            else PlayerPrefs.SetInt(BestandSchluessel(w), Mathf.Max(0, Bestand(w) + n));
            Stand++;
        }

        // ------------------------------------------------ Preis

        /// <summary>Wovon der Preis gerade abhaengt.</summary>
        public struct Lage
        {
            public string viertel, zeit;
            public float viertelFaktor, zeitFaktor, regenFaktor;
            public bool regen;
            public float Gesamt => viertelFaktor * zeitFaktor * regenFaktor;
        }

        /// <summary>Lage fuer einen Reiter (0 Beute, 1 Drogen, 2 Wertsachen) am Ort der Figur, jetzt.</summary>
        public static Lage LageFuer(int kategorie)
        {
            var l = new Lage { viertelFaktor = 1f, zeitFaktor = 1f, regenFaktor = 1f, viertel = "On the road" };
            var k = _katalog;
            var f = k != null && k.faktoren != null && kategorie >= 0 && kategorie < k.faktoren.Length ? k.faktoren[kategorie] : null;

            var figur = RioShopWelt.Figur();
            if (figur != null && RioViertel.Bei(figur.position, out var v))
            {
                l.viertel = RioViertel.Anzeige(v.name);
                float art = f != null && f.viertel != null && (int)v.art < f.viertel.Length ? f.viertel[(int)v.art] : 1f;
                float streuung = k != null ? k.viertelStreuung : 0f;
                l.viertelFaktor = art * (1f + streuung * (Hash(v.name) * 2f - 1f));
            }
            else if (k != null) l.viertelFaktor = k.ohneViertel;

            int h = RioUhr.Stunde;
            if (h >= 6 && h < 18)
            {
                l.zeit = "Day";
                l.zeitFaktor = f != null ? f.tag : 1f;
            }
            else if (h >= 18 && h < 22)
            {
                l.zeit = "Evening";
                l.zeitFaktor = f != null ? f.abend : 1f;
            }
            else
            {
                l.zeit = "Night";
                l.zeitFaktor = f != null ? f.nacht : 1f;
            }
            l.regen = RioWetter.Jetzt == RioWetterArt.Regen;
            l.regenFaktor = l.regen && f != null ? f.regen : 1f;
            return l;
        }

        /// <summary>Was der Hehler jetzt fuer ein Stueck zahlt.</summary>
        public static int Preis(RioHehlerWare w) =>
            w == null ? 0 : Mathf.Max(1, Mathf.RoundToInt(w.preis * LageFuer(w.kategorie).Gesamt));

        /// <summary>"×1,24".</summary>
        public static string FaktorText(float f) => "×" + f.ToString("0.00", Komma);

        static readonly NumberFormatInfo Komma = new NumberFormatInfo { NumberDecimalSeparator = "," };

        static float Hash(string s)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in s) h = (h ^ c) * 16777619u;
                return (h & 0xFFFF) / 65535f;
            }
        }

        // ------------------------------------------------ Verkaufen

        /// <summary>
        /// Wie der Hehler zahlt (Submundo: Bargeld oder Krypto, nie Banco). Gilt fuer
        /// Sofortverkauf und Uebergabe; die App setzt es vor dem Verkauf.
        /// </summary>
        public static RioZahlart Auszahlung = RioZahlart.Bargeld;

        static void Auszahlen(int betrag, string text)
        {
            if (!RioZahlung.Gutschreiben(Auszahlung, betrag, text)) RioZahlung.Gutschreiben(RioZahlart.Bargeld, betrag, text);
        }

        /// <summary>Sofort verkaufen: Ware weg, Geld bar oder als Krypto (<see cref="Auszahlung"/>). Gibt den Betrag zurueck (0: nichts).</summary>
        public static int Verkaufen(RioHehlerWare w, int menge)
        {
            menge = Mathf.Min(menge, Bestand(w));
            if (w == null || menge <= 0) return 0;
            int betrag = Preis(w) * menge;
            Dazu(w, -menge);
            Auszahlen(betrag, "Fence: " + menge + "× " + RioShopText.English(w).name);
            Verkauft?.Invoke(w, menge, betrag);
            return betrag;
        }

        // ------------------------------------------------ Uebergabe am Treffpunkt

        public static bool UebergabeLaeuft => _uWare != null;
        public static RioHehlerWare UebergabeWare => _uWare;
        public static int UebergabeMenge => _uMenge;
        public static int UebergabeBetrag => _uBetrag;
        public static Vector3 UebergabeOrt => _uOrt;

        /// <summary>Lohnt eine Uebergabe (Betrag gross genug, Treffpunkte da, keine laeuft)?</summary>
        public static bool UebergabeMoeglich(int betrag) =>
            _katalog != null && !UebergabeLaeuft && _katalog.treffpunkte != null && _katalog.treffpunkte.Length > 0
            && betrag >= _katalog.uebergabeAb;

        /// <summary>Bonus fuer die Uebergabe (z. B. 0.2 = +20 %).</summary>
        public static float UebergabeBonus => _katalog != null ? _katalog.uebergabeBonus : 0f;

        /// <summary>Ware abgeben, Treffpunkt setzen; das Geld kommt am Treffpunkt.</summary>
        public static bool UebergabeStarten(RioHehlerWare w, int menge)
        {
            menge = Mathf.Min(menge, Bestand(w));
            if (w == null || menge <= 0 || UebergabeLaeuft) return false;
            int betrag = Mathf.RoundToInt(Preis(w) * menge * (1f + UebergabeBonus));
            if (!UebergabeMoeglich(betrag)) return false;
            Dazu(w, -menge);
            _uWare = w;
            _uMenge = menge;
            _uBetrag = betrag;
            _uOrt = Treffpunkt();
            UebergabeSpeichern();
            RioKartenMarker.Setzen(Marker, _uOrt, RioMarkerArt.Treffpunkt, "Fence: handover");
            RioWegpunkt.Setzen(_uOrt);
            Stand++;
            return true;
        }

        /// <summary>Abbrechen: Ware kommt zurueck.</summary>
        public static void UebergabeAbbrechen()
        {
            if (!UebergabeLaeuft) return;
            var w = _uWare;
            int n = _uMenge;
            UebergabeEnde();
            Dazu(w, n);
        }

        static void UebergabeEnde()
        {
            if (RioWegpunkt.Gesetzt && (RioWegpunkt.Ort - _uOrt).sqrMagnitude < 1f) RioWegpunkt.Loeschen();
            RioKartenMarker.Loeschen(Marker);
            _uWare = null;
            PlayerPrefs.DeleteKey(Vorsilbe + UebergabeSchluessel);
            Stand++;
        }

        /// <summary>Jede Spielminute: ist die Figur am Treffpunkt?</summary>
        static void UebergabePruefen()
        {
            if (!UebergabeLaeuft) return;
            var figur = RioShopWelt.Figur();
            if (figur == null) return;
            var d = figur.position - _uOrt;
            d.y = 0f;
            if (d.sqrMagnitude > TreffAbstand * TreffAbstand) return;
            var w = _uWare;
            int n = _uMenge, betrag = _uBetrag;
            UebergabeEnde();
            Auszahlen(betrag, "Fence (handover): " + n + "× " + RioShopText.English(w).name);
            Verkauft?.Invoke(w, n, betrag);
            RioInventar.Melden("Handover done: " + RioGeld.Text(betrag, true) + " · " + RioZahlung.Name(Auszahlung));
        }

        /// <summary>Treffpunkt: der naechste, der mindestens 80 m weg ist (sonst der naechste).</summary>
        static Vector3 Treffpunkt()
        {
            var t = _katalog.treffpunkte;
            var figur = RioShopWelt.Figur();
            var hier = figur != null ? figur.position : Vector3.zero;
            int best = 0, nah = 0;
            float bestD = float.MaxValue, nahD = float.MaxValue;
            for (int i = 0; i < t.Length; i++)
            {
                float d = (t[i] - hier).sqrMagnitude;
                if (d < nahD)
                {
                    nahD = d;
                    nah = i;
                }
                if (d >= 80f * 80f && d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            return bestD < float.MaxValue ? t[best] : t[nah];
        }

        static void UebergabeSpeichern()
        {
            var c = CultureInfo.InvariantCulture;
            PlayerPrefs.SetString(Vorsilbe + UebergabeSchluessel,
                                  _uWare.Id + "|" + _uMenge.ToString(c) + "|" + _uBetrag.ToString(c) + "|" + _uOrt.x.ToString(c) + "|"
                                  + _uOrt.y.ToString(c) + "|" + _uOrt.z.ToString(c));
            PlayerPrefs.Save();
        }

        static void UebergabeLaden()
        {
            string s = PlayerPrefs.GetString(Vorsilbe + UebergabeSchluessel, "");
            if (string.IsNullOrEmpty(s) || _katalog == null) return;
            var t = s.Split('|');
            if (t.Length < 6) return;
            var c = CultureInfo.InvariantCulture;
            foreach (var a in _katalog.artikel)
                if (a is RioHehlerWare w && w.Id == t[0]) _uWare = w;
            if (_uWare == null) return;
            int.TryParse(t[1], NumberStyles.Integer, c, out _uMenge);
            int.TryParse(t[2], NumberStyles.Integer, c, out _uBetrag);
            float.TryParse(t[3], NumberStyles.Float, c, out _uOrt.x);
            float.TryParse(t[4], NumberStyles.Float, c, out _uOrt.y);
            float.TryParse(t[5], NumberStyles.Float, c, out _uOrt.z);
            RioKartenMarker.Setzen(Marker, _uOrt, RioMarkerArt.Treffpunkt, "Fence: handover");
        }

        /// <summary>Gespeichertes loeschen (Test, neuer Spielstand).</summary>
        public static void AllesLoeschen()
        {
            if (_katalog != null)
                foreach (var a in _katalog.artikel)
                    if (a is RioHehlerWare w) PlayerPrefs.DeleteKey(BestandSchluessel(w));
            PlayerPrefs.DeleteKey(Vorsilbe + UebergabeSchluessel);
            Stand++;
        }
    }
}
