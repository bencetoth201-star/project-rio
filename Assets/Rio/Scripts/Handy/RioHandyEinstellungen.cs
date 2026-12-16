using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>Was bei einer neuen Nachricht passiert.</summary>
    public enum RioBenachrichtigung
    {
        /// <summary>Banner, Ton und Vibration.</summary>
        An = 0,
        /// <summary>Nur das Banner, ohne Ton und Vibration.</summary>
        Lautlos = 1,
        /// <summary>Nichts; die Nachricht steht nur im Chat (und zaehlt als ungelesen).</summary>
        Aus = 2,
    }

    /// <summary>
    /// Die Einstellungen des Handys - nur das Handy, nicht das Spiel
    /// (Grafik, Steuerung, Lautstaerke des Spiels: <see cref="RioEinstellungen"/>,
    /// dafuer kommt spaeter ein eigenes Menue). Gespeichert in PlayerPrefs.
    ///
    /// | Was | Wirkt auf |
    /// |---|---|
    /// | Hintergrund | Bild des Homescreens und der Glas-Flaechen (RioHandyMittel.hintergruende) |
    /// | Klingelton | eingehende Anrufe (RioHandyMittel.klingeltoene) |
    /// | Helligkeit | nur der Bildschirm des Handys (30 bis 100 %) |
    /// | Benachrichtigungen | Banner, Ton und Vibration bei neuen Nachrichten |
    /// </summary>
    public static class RioHandyEinstellungen
    {
        const string KHintergrund = "Rio.Handy.Hintergrund", KKlingelton = "Rio.Handy.Klingelton";
        const string KHelligkeit = "Rio.Handy.Helligkeit", KMeldung = "Rio.Handy.Benachrichtigungen";
        public const float HelligkeitMin = 0.3f;

        /// <summary>Zaehlt jede Aenderung; Handy und App zeigen neu, wenn er sich aendert.</summary>
        public static int Stand { get; private set; }

        /// <summary>Nach jeder Aenderung.</summary>
        public static event Action Geaendert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Geaendert = null;
            Stand++;
        }

        /// <summary>Nummer des Hintergrunds (RioHandyMittel.Hintergrund).</summary>
        public static int Hintergrund
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(KHintergrund, 0));
            set
            {
                PlayerPrefs.SetInt(KHintergrund, Mathf.Max(0, value));
                Melden();
            }
        }

        /// <summary>Nummer des Klingeltons (RioHandyMittel.Klingelton).</summary>
        public static int Klingelton
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(KKlingelton, 0));
            set
            {
                PlayerPrefs.SetInt(KKlingelton, Mathf.Max(0, value));
                Melden();
            }
        }

        /// <summary>Helligkeit des Handy-Bildschirms, 0,3 bis 1 in Zehnteln.</summary>
        public static float Helligkeit
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(KHelligkeit, 1f), HelligkeitMin, 1f);
            set
            {
                PlayerPrefs.SetFloat(KHelligkeit, Mathf.Clamp(Mathf.Round(value * 10f) / 10f, HelligkeitMin, 1f));
                Melden();
            }
        }

        public static RioBenachrichtigung Benachrichtigungen
        {
            get => (RioBenachrichtigung)Mathf.Clamp(PlayerPrefs.GetInt(KMeldung, 0), 0, 2);
            set
            {
                PlayerPrefs.SetInt(KMeldung, (int)value);
                Melden();
            }
        }

        static void Melden()
        {
            Stand++;
            Geaendert?.Invoke();
        }
    }
}
