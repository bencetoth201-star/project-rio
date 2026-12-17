using System;
using System.Collections.Generic;
using System.Globalization;
using Rio.Inventar;
using UnityEngine;

namespace Rio.Handy
{
    public static partial class RioGeld
    {
        // Getrennter Namensraum für Play-Mode-Tests, auch über Domain Reload hinweg.
#if UNITY_EDITOR
        public static string Profil => UnityEditor.SessionState.GetString("Rio.MVP.Testprofil", "");
#else
        public static string Profil => "";
#endif
        static string DatenKey => Profil + "Rio.Geld.Zusatz.1";

        /// <summary>Kursereignisse der Krypto-Coins (Test-Menue: Tools → Rio → Handy → Krypto testen).</summary>
        public enum Story { Pump, Crash, Rugpull, YAFW, Post }

        // Alles neben dem Kontostand: Ueberweisungs-Empfaenger und Krypto-Wallet.
        // Bargeld liegt in der Welt (RioInventar.Bargeld: Diebstahl, Heists, Tod).
        [Serializable]
        class Nebenwerte
        {
            public int woche, minuten, saat;
            public string id = "RIO-" + Guid.NewGuid().ToString("N").Substring(0, 10).ToUpperInvariant();
            public float[] kurs = new float[0], vorher = new float[0];
            public double[] menge = new double[0];
            public List<Buchung> buchungen = new();
            public List<string> eingang = new(), ausgang = new(), empfaenger = new();
            public List<float> index = new();
            public string nachricht = "";
            public int nachrichtWoche = -1;
            public bool yafw;
        }

        static Nebenwerte _daten;
        static int _letzteMinute = 540;
        static Nebenwerte D { get { Laden(); return _daten; } }

        /// <summary>Bargeld in der Tasche (das aus der Welt: RioInventar).</summary>
        public static int Bar => RioInventar.Bargeld;
        /// <summary>Banco-Empfaenger, neueste zuerst.</summary>
        public static IReadOnlyList<string> Empfaenger => D.empfaenger;
        public static string SpielId => D.id;

        static readonly CultureInfo Brasilien = CultureInfo.GetCultureInfo("pt-BR");
        /// <summary>"R$ 1.234,00" (mit Centavos, wie bei der Banco).</summary>
        public static string Real(long wert) => (wert < 0 ? "− R$ " : "R$ ") + Math.Abs(wert).ToString("N2", Brasilien);
        public static string Real(double wert) => (wert < 0 ? "− R$ " : "R$ ") + Math.Abs(wert).ToString("N2", Brasilien);

        static void Speichern(bool melden)
        {
            D.buchungen = _buchungen;
            PlayerPrefs.SetString(DatenKey, JsonUtility.ToJson(D));
            PlayerPrefs.Save();
            if (melden) Geaendert?.Invoke();
        }

        // ------------------------------------------------ Bargeld

        /// <summary>Bargeld dazu (positiv) oder weg (negativ). False: Minus oder Ueberlauf, nichts gebucht.</summary>
        public static bool BarBuchen(int betrag, string text)
        {
            long neu = (long)Bar + betrag;
            if (betrag == 0 || neu < 0 || neu > int.MaxValue) return false;
            RioInventar.BargeldDazu(betrag);   // meldet BargeldGeaendert → Geaendert (siehe Starten)
            return true;
        }

        /// <summary>Bar bezahlen, wenn genug da ist.</summary>
        public static bool BarBezahlen(int betrag, string text) => betrag > 0 && Bar >= betrag && BarBuchen(-betrag, text);

        /// <summary>Ueberweisung von der Banco (das Geld ist weg, der Empfaenger wird gemerkt).</summary>
        public static bool Senden(int betrag, string an)
        {
            if (string.IsNullOrEmpty(an) || !Bezahlen(betrag, "Transfer · " + an)) return false;
            D.empfaenger.Remove(an);
            D.empfaenger.Insert(0, an);
            if (D.empfaenger.Count > 12) D.empfaenger.RemoveAt(12);
            Speichern(true);
            return true;
        }

        // ------------------------------------------------ Krypto (Wallet in Submundo)

        static RioKryptoDaten K => RioKryptoDaten.Da;

        /// <summary>Anzahl Coins, teuerster zuerst (aus RioKryptoDaten).</summary>
        public static int Coins => K.coins.Length;
        public static string Coin(int i) => K.coins[i].name;
        public static string Kuerzel(int i) => K.coins[i].kuerzel;
        public static Color CoinFarbe(int i) => K.coins[i].farbe;
        /// <summary>Kurs eines Coins in R$.</summary>
        public static float Kurs(int i) => D.kurs[i];
        /// <summary>Aenderung zur Vorwoche: 0,05 = +5 %.</summary>
        public static float Trend(int i) => D.vorher[i] > 0f ? D.kurs[i] / D.vorher[i] - 1f : 0f;
        /// <summary>Bestand (auch Bruchteile).</summary>
        public static double Menge(int i) => D.menge[i];
        public static long Wert(int i) => (long)Math.Floor(D.menge[i] * D.kurs[i]);
        public static long Gesamtwert
        {
            get
            {
                long wert = 0;
                for (int i = 0; i < Coins; i++) wert += Wert(i);
                return wert;
            }
        }
        /// <summary>Ingame-Woche (zaehlt mit, solange gespielt wird).</summary>
        public static int Woche => D.woche;
        /// <summary>"YOU ARE FUCKED WEEKEND" laeuft gerade.</summary>
        public static bool YAFW => D.yafw;
        /// <summary>Letztes Kursereignis ("PUMP · PuppyCoin +140 %") und seine Woche.</summary>
        public static string Nachricht => D.nachricht;
        public static int NachrichtWoche => D.nachrichtWoche;
        public static IReadOnlyList<float> Index => D.index;
        public static IReadOnlyList<string> Eingang => D.eingang;
        public static IReadOnlyList<string> Ausgang => D.ausgang;

        /// <summary>Eigene Wallet-Adresse, aus der Saat des Spielstands (immer dieselbe).</summary>
        public static string WalletAdresse
        {
            get
            {
                const string zeichen = "qpzry9x8gf2tvdw0s3jn54khce6mua7l";
                var r = new System.Random(D.saat);
                var sb = new System.Text.StringBuilder("sub1q");
                for (int i = 0; i < 34; i++) sb.Append(zeichen[r.Next(zeichen.Length)]);
                return sb.ToString();
            }
        }

        /// <summary>Coin mit Bargeld kaufen (Wert in R$). False: zu wenig Bargeld.</summary>
        public static bool KryptoKaufen(int i, int reais)
        {
            if ((uint)i >= Coins || reais <= 0 || Kurs(i) <= 0f || !BarBezahlen(reais, "Wallet · Buy " + Coin(i))) return false;
            D.menge[i] += reais / (double)Kurs(i);
            Notiz(D.eingang, "Bought " + Menge(reais / (double)Kurs(i)) + " " + Kuerzel(i) + " · " + Real((long)reais));
            Speichern(true);
            return true;
        }

        /// <summary>Coin gegen Bargeld verkaufen (Wert in R$). False: zu wenig vom Coin.</summary>
        public static bool KryptoVerkaufen(int i, int reais)
        {
            if ((uint)i >= Coins || reais <= 0 || Wert(i) < reais) return false;
            if (!BarBuchen(reais, "Wallet · Sell " + Coin(i))) return false;
            D.menge[i] = Math.Max(0d, D.menge[i] - reais / (double)Kurs(i));
            Notiz(D.ausgang, "Sold " + Kuerzel(i) + " · " + Real((long)reais));
            Speichern(true);
            return true;
        }

        /// <summary>Coins an einen Kontakt schicken (Wert in R$).</summary>
        public static bool KryptoSenden(int i, int reais, string an)
        {
            if ((uint)i >= Coins || reais <= 0 || Wert(i) < reais || string.IsNullOrEmpty(an)) return false;
            double m = reais / (double)Kurs(i);
            D.menge[i] = Math.Max(0d, D.menge[i] - m);
            Notiz(D.ausgang, Menge(m) + " " + Kuerzel(i) + "  >  " + an);
            Speichern(true);
            return true;
        }

        /// <summary>Mit Krypto bezahlen: nimmt zuerst vom Coin mit dem hoechsten Wert.</summary>
        public static bool KryptoBezahlen(int reais, string text)
        {
            if (reais <= 0 || Gesamtwert < reais) return false;
            double rest = reais;
            while (rest > 0.0001)
            {
                int beste = -1;
                for (int i = 0; i < Coins; i++)
                    if (D.menge[i] * D.kurs[i] > 0.0001 && (beste < 0 || D.menge[i] * D.kurs[i] > D.menge[beste] * D.kurs[beste])) beste = i;
                if (beste < 0) break;
                double nimm = Math.Min(rest, D.menge[beste] * D.kurs[beste]);
                D.menge[beste] = Math.Max(0d, D.menge[beste] - nimm / D.kurs[beste]);
                rest -= nimm;
            }
            Notiz(D.ausgang, "Paid " + Real((long)reais) + " · " + text);
            Speichern(true);
            return true;
        }

        /// <summary>R$-Wert als Krypto gutschreiben (auf den Coin, von dem man am meisten hat).</summary>
        public static bool KryptoGutschreiben(int reais, string text)
        {
            if (reais <= 0 || Coins == 0) return false;
            int ziel = 0;
            for (int i = 1; i < Coins; i++) if (Wert(i) > Wert(ziel)) ziel = i;
            D.menge[ziel] += reais / (double)Math.Max(0.01f, Kurs(ziel));
            Notiz(D.eingang, "+" + Real((long)reais) + " in " + Kuerzel(ziel) + " · " + text);
            Speichern(true);
            return true;
        }

        static string Menge(double m) => m.ToString(m >= 100 ? "N2" : "0.####", CultureInfo.InvariantCulture);

        static void Notiz(List<string> l, string text)
        {
            l.Insert(0, "W" + (Woche + 1) + "  ·  " + text);
            if (l.Count > 20) l.RemoveAt(20);
        }

        // Fehlende oder alte Werte an die Coin-Liste anpassen.
        static void KryptoPruefen()
        {
            int n = Coins;
            if (_daten.saat == 0) _daten.saat = Guid.NewGuid().GetHashCode() & 0x7FFFFFFF | 1;
            if (_daten.kurs == null || _daten.kurs.Length != n)
            {
                _daten.kurs = new float[n];
                for (int i = 0; i < n; i++) _daten.kurs[i] = K.coins[i].startKurs;
            }
            if (_daten.vorher == null || _daten.vorher.Length != n) _daten.vorher = (float[])_daten.kurs.Clone();
            if (_daten.menge == null || _daten.menge.Length != n) Array.Resize(ref _daten.menge, n);
            if (_daten.index == null || _daten.index.Count == 0) _daten.index = new List<float> { IndexWert() };
            _daten.empfaenger ??= new List<string>();
        }

        static float IndexWert()
        {
            float s = 0f;
            for (int i = 0; i < Coins; i++) s += D.kurs[i];
            return s;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Starten()
        {
            Laden();
            Speichern(false);
            RioUhr.ZeitGeaendert -= Tick;
            RioUhr.ZeitGeaendert += Tick;
            RioInventar.BargeldGeaendert -= BarGeaendert;
            RioInventar.BargeldGeaendert += BarGeaendert;
        }

        static void BarGeaendert(int _) => Geaendert?.Invoke();

        static void Tick(int minute) => Fortschritt(RioUhr.Gesamtminuten);

        // Die Uhr beginnt in jeder Sitzung erneut um 09:00. Nur neue Minuten zaehlen.
        static void Fortschritt(int jetzt)
        {
            if (jetzt <= _letzteMinute) return;
            long rest = (long)D.minuten + jetzt - _letzteMinute;
            _letzteMinute = jetzt;
            int vorher = Woche;
            int lang = Mathf.Max(60, K.wocheMinuten);
            while (rest >= lang)
            {
                rest -= lang;
                WocheRechnen();
            }
            D.minuten = (int)rest;
            // PlayerPrefs puffert den Minutenstand bis Pause/Ende. Wochen sofort sichern.
            if (vorher != Woche) Speichern(true);
            else PlayerPrefs.SetString(DatenKey, JsonUtility.ToJson(D));
        }

        /// <summary>Test: sofort eine Ingame-Woche weiter (Kurse und Ereignisse wie im Spiel).</summary>
        public static void WocheWeiter()
        {
            WocheRechnen();
            Speichern(true);
        }

        // Eine Woche: jeder Coin schwankt leicht, selten passiert etwas Grosses.
        static void WocheRechnen()
        {
            var r = new System.Random(D.saat + (D.woche + 1) * 7919);
            float Zufall(Vector2 v) => Mathf.Lerp(v.x, v.y, (float)r.NextDouble());
            bool warYafw = D.yafw;
            D.woche++;
            D.yafw = false;
            for (int i = 0; i < Coins; i++)
            {
                D.vorher[i] = D.kurs[i];
                float s = K.coins[i].schwankung / 100f;
                KursMal(i, 1f + ((float)r.NextDouble() * 2f - 1f) * s);
            }
            // Nach dem YAFW-Wochenende: halbe Erholung
            if (warYafw)
                for (int i = 0; i < Coins; i++) KursMal(i, 1f / Mathf.Max(0.05f, K.yafwFaktor.y) * Zufall(new Vector2(0.45f, 0.75f)));
            double w = r.NextDouble();
            int coin = r.Next(Coins);
            if ((w -= K.yafwChance) < 0) EreignisRechnen(Story.YAFW, coin, Zufall(K.yafwFaktor));
            else if ((w -= K.crashChance) < 0) EreignisRechnen(Story.Crash, coin, Zufall(K.crashFaktor));
            else if ((w -= K.rugpullChance) < 0) EreignisRechnen(Story.Rugpull, coin, Zufall(K.rugpullFaktor));
            else if ((w -= K.pumpChance) < 0) EreignisRechnen(Story.Pump, coin, Zufall(K.pumpFaktor));
            Punkt();
        }

        static void KursMal(int i, float f) => D.kurs[i] = Mathf.Clamp(D.kurs[i] * f, 0.01f, 1e9f);

        static void Punkt()
        {
            D.index.Add(IndexWert());
            int max = Mathf.Max(4, K.verlaufPunkte);
            while (D.index.Count > max) D.index.RemoveAt(0);
        }

        static void EreignisRechnen(Story art, int coin, float faktor)
        {
            switch (art)
            {
                case Story.Pump:
                    KursMal(coin, faktor);
                    D.nachricht = "PUMP · " + Coin(coin) + " +" + Mathf.RoundToInt((faktor - 1f) * 100f) + "%";
                    break;
                case Story.Rugpull:
                    KursMal(coin, faktor);
                    D.nachricht = "RUGPULL · " + Coin(coin) + " −" + Mathf.RoundToInt((1f - faktor) * 100f) + "%";
                    break;
                case Story.Crash:
                    for (int i = 0; i < Coins; i++) KursMal(i, faktor);
                    D.nachricht = "CRASH · all coins −" + Mathf.RoundToInt((1f - faktor) * 100f) + "%";
                    break;
                case Story.YAFW:
                    for (int i = 0; i < Coins; i++) KursMal(i, faktor);
                    D.yafw = true;
                    D.nachricht = "YOU ARE FUCKED WEEKEND · all coins −" + Mathf.RoundToInt((1f - faktor) * 100f) + "%";
                    break;
            }
            D.nachrichtWoche = D.woche;
        }

        /// <summary>Test-Menue: ein Ereignis sofort ausloesen (veraendert den Spielstand).</summary>
        public static bool Ereignis(Story art)
        {
            if (Coins == 0) return false;
            int coin = UnityEngine.Random.Range(0, Coins);
            switch (art)
            {
                case Story.Pump: EreignisRechnen(art, coin, Mathf.Lerp(K.pumpFaktor.x, K.pumpFaktor.y, 0.5f)); break;
                case Story.Crash: EreignisRechnen(art, coin, Mathf.Lerp(K.crashFaktor.x, K.crashFaktor.y, 0.5f)); break;
                case Story.Rugpull: EreignisRechnen(art, coin, Mathf.Lerp(K.rugpullFaktor.x, K.rugpullFaktor.y, 0.5f)); break;
                case Story.YAFW: EreignisRechnen(art, coin, Mathf.Lerp(K.yafwFaktor.x, K.yafwFaktor.y, 0.5f)); break;
                case Story.Post:
                    D.menge[Coins - 1] += 1d;
                    Notiz(D.eingang, "+1 " + Kuerzel(Coins - 1) + " from Lia");
                    D.nachricht = "Transfer received";
                    D.nachrichtWoche = D.woche;
                    break;
            }
            if (art != Story.Post) Punkt();
            Speichern(true);
            return true;
        }
    }
}
