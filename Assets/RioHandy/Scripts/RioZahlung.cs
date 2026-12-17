using System;
using System.Collections.Generic;

namespace Rio.Handy
{
    /// <summary>Wie man bezahlt. Eine Website nimmt eine oder mehrere Arten an.</summary>
    [Flags]
    public enum RioZahlart
    {
        Keine = 0,
        /// <summary>Bargeld aus Diebstahl und Heists (in der Tasche).</summary>
        Bargeld = 1,
        /// <summary>Konto bei der Banco (online, legal).</summary>
        Banco = 2,
        /// <summary>Coins im Submundo-Wallet.</summary>
        Krypto = 4,
    }

    /// <summary>
    /// Die eine Geld-Schnittstelle fuer alle drei Zahlarten: Stand je Art,
    /// Abbuchen mit Erfolg oder Fehlertext, Gutschreiben. Dahinter liegen
    /// RioGeld (Banco, Bargeld) und das Krypto-Wallet.
    /// </summary>
    public static class RioZahlung
    {
        /// <summary>Irgendein Stand hat sich geaendert.</summary>
        public static event Action Geaendert
        {
            add => RioGeld.Geaendert += value;
            remove => RioGeld.Geaendert -= value;
        }

        /// <summary>Verfuegbar in R$ (Krypto: aktueller Wert aller Coins).</summary>
        public static long Stand(RioZahlart art) => art switch
        {
            RioZahlart.Bargeld => RioGeld.Bar,
            RioZahlart.Banco => RioGeld.Kontostand,
            RioZahlart.Krypto => RioGeld.Gesamtwert,
            _ => 0,
        };

        /// <summary>Anzeigename im Spiel (Englisch).</summary>
        public static string Name(RioZahlart art) => art switch
        {
            RioZahlart.Bargeld => "Cash",
            RioZahlart.Banco => "Banco",
            RioZahlart.Krypto => "Crypto",
            _ => "—",
        };

        /// <summary>Die einzelnen Arten in einer Auswahl (Reihenfolge: Bargeld, Banco, Krypto).</summary>
        public static List<RioZahlart> Einzeln(RioZahlart arten)
        {
            var l = new List<RioZahlart>(3);
            foreach (var a in new[] { RioZahlart.Bargeld, RioZahlart.Banco, RioZahlart.Krypto })
                if ((arten & a) != 0) l.Add(a);
            return l;
        }

        /// <summary>"Cash · Crypto" fuer Hinweise auf den Seiten.</summary>
        public static string Liste(RioZahlart arten)
        {
            var l = Einzeln(arten);
            var namen = new string[l.Count];
            for (int i = 0; i < l.Count; i++) namen[i] = Name(l[i]);
            return string.Join(" · ", namen);
        }

        /// <summary>Reicht der Stand?</summary>
        public static bool Reicht(RioZahlart art, int betrag) => betrag > 0 && Stand(art) >= betrag;

        /// <summary>Abbuchen. False: nichts gebucht, fehler sagt warum (Englisch).</summary>
        public static bool Abbuchen(RioZahlart art, int betrag, string text, out string fehler)
        {
            fehler = null;
            if (betrag <= 0)
            {
                fehler = "Invalid amount.";
                return false;
            }
            if (!Reicht(art, betrag))
            {
                fehler = "Not enough " + Name(art).ToLowerInvariant() + ". Short by " + RioGeld.Real(betrag - Stand(art)) + ".";
                return false;
            }
            bool ok = art switch
            {
                RioZahlart.Bargeld => RioGeld.BarBezahlen(betrag, text),
                RioZahlart.Banco => RioGeld.Bezahlen(betrag, text),
                RioZahlart.Krypto => RioGeld.KryptoBezahlen(betrag, text),
                _ => false,
            };
            if (!ok) fehler = "Payment declined.";
            return ok;
        }

        /// <summary>Gutschreiben (Verkauf, Gewinn). False: Ueberlauf oder unbekannte Art.</summary>
        public static bool Gutschreiben(RioZahlart art, int betrag, string text)
        {
            if (betrag <= 0) return false;
            switch (art)
            {
                case RioZahlart.Bargeld: return RioGeld.BarBuchen(betrag, text);
                case RioZahlart.Banco:
                    if ((long)RioGeld.Kontostand + betrag > int.MaxValue) return false;
                    RioGeld.Buchen(betrag, text);
                    return true;
                case RioZahlart.Krypto: return RioGeld.KryptoGutschreiben(betrag, text);
                default: return false;
            }
        }
    }
}
