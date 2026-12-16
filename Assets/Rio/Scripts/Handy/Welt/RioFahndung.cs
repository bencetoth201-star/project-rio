using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// PLATZHALTER: Fahndungsstufe (0-5 Sterne). Es gibt noch kein
    /// Polizei-System; das hier ist nur der Haken, an dem es haengen soll:
    /// Polizei/Missionen setzen die Sterne (<see cref="Erhoehen"/>,
    /// <see cref="Setzen"/>), das HUD und die Polizei-KI hoeren auf
    /// <see cref="Geaendert"/>. Der Anwalt im Handy (Kontakt-Faehigkeit)
    /// senkt um einen Stern. Wird nicht gespeichert.
    /// </summary>
    public static class RioFahndung
    {
        public const int Hoechstens = 5;

        public static int Sterne { get; private set; }

        /// <summary>Neue Sterne (alt, neu).</summary>
        public static event Action<int, int> Geaendert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Sterne = 0;
            Geaendert = null;
        }

        public static void Setzen(int sterne)
        {
            sterne = Mathf.Clamp(sterne, 0, Hoechstens);
            if (sterne == Sterne) return;
            int alt = Sterne;
            Sterne = sterne;
            Geaendert?.Invoke(alt, sterne);
        }

        public static void Erhoehen(int um = 1) => Setzen(Sterne + um);

        public static void Senken(int um = 1) => Setzen(Sterne - um);

        /// <summary>"★★☆☆☆".</summary>
        public static string Text(int sterne)
        {
            var c = new char[Hoechstens];
            for (int i = 0; i < Hoechstens; i++) c[i] = i < sterne ? '★' : '☆';
            return new string(c);
        }
    }

    /// <summary>
    /// PLATZHALTER: Sicherheitstechnik (Kameras, Alarme). Es gibt noch
    /// keine Kameras im Spiel; der Hacker im Handy schaltet hier fuer eine
    /// Weile alles ab. Kameras, Alarmanlagen und Heists fragen
    /// <see cref="Aus"/> ab oder hoeren auf <see cref="Geaendert"/>.
    /// </summary>
    public static class RioSicherheit
    {
        static float _ausBis;
        static bool _warAus;

        /// <summary>true: abgeschaltet (Kameras blind, Alarm stumm).</summary>
        public static event Action<bool> Geaendert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _ausBis = 0f;
            _warAus = false;
            Geaendert = null;
        }

        /// <summary>Sind Kameras und Alarm gerade aus?</summary>
        public static bool Aus => Time.time < _ausBis;

        /// <summary>Noch so viele Sekunden aus.</summary>
        public static float Rest => Mathf.Max(0f, _ausBis - Time.time);

        /// <summary>Fuer sekunden abschalten (verlaengert, kuerzt nie).</summary>
        public static void Abschalten(float sekunden)
        {
            _ausBis = Mathf.Max(_ausBis, Time.time + sekunden);
            Pruefen();
        }

        /// <summary>Jedes Bild (RioKontaktDienste): Ende melden.</summary>
        public static void Pruefen()
        {
            bool aus = Aus;
            if (aus == _warAus) return;
            _warAus = aus;
            Geaendert?.Invoke(aus);
        }
    }
}
