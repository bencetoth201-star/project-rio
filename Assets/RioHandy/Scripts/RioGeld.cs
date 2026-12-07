using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Einfaches Geld-System als Grundlage: ein Konto in Reais, Buchungen
    /// mit Text, gespeichert in PlayerPrefs. Die Bank-App zeigt es an;
    /// Missionen, Laeden und Heists buchen spaeter ueber
    /// <see cref="Buchen"/> und <see cref="Bezahlen"/>.
    ///
    /// Bargeld, Kredite, mehrere Konten: bewusst noch nicht.
    /// </summary>
    public static class RioGeld
    {
        public struct Buchung
        {
            public int betrag;
            public string text;
            /// <summary>Spielzeit in Minuten seit Mitternacht; -1: vor Spielbeginn.</summary>
            public int minute;
        }

        public const int Start = 2500;
        const string Schluessel = "Rio.Geld.Konto";
        const int Hoechstens = 30;

        static readonly List<Buchung> _buchungen = new List<Buchung>();
        static int _konto;
        static bool _geladen;
        static NumberFormatInfo _zahlen;

        /// <summary>Konto hat sich geaendert.</summary>
        public static event Action Geaendert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _buchungen.Clear();
            _geladen = false;
            Geaendert = null;
        }

        public static int Kontostand
        {
            get
            {
                Laden();
                return _konto;
            }
        }

        /// <summary>Neueste zuerst, hoechstens 30.</summary>
        public static IReadOnlyList<Buchung> Buchungen
        {
            get
            {
                Laden();
                return _buchungen;
            }
        }

        /// <summary>Geld aufs Konto (positiv) oder runter (negativ), auch ins Minus.</summary>
        public static void Buchen(int betrag, string text)
        {
            Laden();
            if (betrag == 0) return;
            _konto += betrag;
            _buchungen.Insert(0, new Buchung { betrag = betrag, text = text, minute = RioUhr.Minute });
            if (_buchungen.Count > Hoechstens) _buchungen.RemoveAt(_buchungen.Count - 1);
            PlayerPrefs.SetInt(Schluessel, _konto);
            Geaendert?.Invoke();
        }

        /// <summary>Bezahlen, wenn genug da ist. False: zu wenig, nichts gebucht.</summary>
        public static bool Bezahlen(int betrag, string text)
        {
            if (betrag < 0 || Kontostand < betrag) return false;
            Buchen(-betrag, text);
            return true;
        }

        /// <summary>"R$ 2.500" (mit Vorzeichen: "+ R$ 500", "− R$ 80").</summary>
        public static string Text(int betrag, bool vorzeichen = false)
        {
            if (_zahlen == null)
            {
                _zahlen = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
                _zahlen.NumberGroupSeparator = ".";
                _zahlen.NumberDecimalSeparator = ",";
            }
            string zahl = Math.Abs(betrag).ToString("N0", _zahlen);
            if (!vorzeichen) return (betrag < 0 ? "− R$ " : "R$ ") + zahl;
            return (betrag < 0 ? "− R$ " : "+ R$ ") + zahl;
        }

        static void Laden()
        {
            if (_geladen) return;
            _geladen = true;
            _buchungen.Clear();
            if (PlayerPrefs.HasKey(Schluessel))
            {
                _konto = PlayerPrefs.GetInt(Schluessel);
                _buchungen.Add(new Buchung { betrag = _konto, text = "Kontostand übernommen", minute = -1 });
            }
            else
            {
                _konto = Start;
                _buchungen.Add(new Buchung { betrag = 3200, text = "Lohn Werkstatt Ilha", minute = -1 });
                _buchungen.Insert(0, new Buchung { betrag = -450, text = "Miete Zimmer Lapa", minute = -1 });
                _buchungen.Insert(0, new Buchung { betrag = -250, text = "Handyvertrag Rio Móvel", minute = -1 });
                PlayerPrefs.SetInt(Schluessel, _konto);
            }
        }
    }
}
