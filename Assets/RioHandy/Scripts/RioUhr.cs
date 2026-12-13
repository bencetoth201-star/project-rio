using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Die Spielzeit: eine Spielminute je echter Sekunde (ein Tag = 24
    /// Minuten), Start 09:00 am 6. Dezember. Den Tag-Nacht-Wechsel (Sonne,
    /// Licht) macht <see cref="RioTageslauf"/> nach dieser Uhr; er ruft auch
    /// jedes Bild <see cref="Pruefen"/> auf, das die Ereignisse
    /// <see cref="ZeitGeaendert"/> (jede Spielminute), <see cref="StundeGeaendert"/>
    /// und <see cref="TagGeaendert"/> ausloest - fuer Missionen, Hehler-Preise,
    /// Wetten, Kurse.
    ///
    /// Die Texte "HH:MM" kommen aus einer Tabelle; im Spiel entsteht keine
    /// Zeichenkette.
    /// </summary>
    public static class RioUhr
    {
        /// <summary>Spielminuten je echter Sekunde. Aendern laesst die Uhr ab jetzt schneller/langsamer laufen (kein Sprung).</summary>
        public static float Tempo
        {
            get => _tempo;
            set
            {
                if (Mathf.Approximately(value, _tempo)) return;
                _start = Gesamt;
                _basis = Time.time;
                _tempo = Mathf.Max(0f, value);
            }
        }

        static float _tempo = 1f;

        /// <summary>TimeChanged: jede neue Spielminute (Minute des Tages, 0-1439).</summary>
        public static event Action<int> ZeitGeaendert;

        /// <summary>Jede neue volle Stunde (0-23).</summary>
        public static event Action<int> StundeGeaendert;

        /// <summary>Ein neuer Tag (Tage seit Spielbeginn).</summary>
        public static event Action<int> TagGeaendert;

        static float _start = 9 * 60, _basis;
        static string[] _texte;
        static readonly DateTime Anfang = new DateTime(2026, 12, 6);
        static readonly string[] Wochentage = { "Sonntag", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag" };
        static readonly string[] Monate = { "Januar", "Februar", "März", "April", "Mai", "Juni", "Juli",
                                            "August", "September", "Oktober", "November", "Dezember" };
        static int _datumTag = -1;
        static string _datum;
        static int _gemeldet = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _tempo = 1f;
            _start = 9 * 60;
            _basis = 0f;
            _datumTag = -1;
            _gemeldet = -1;
            ZeitGeaendert = null;
            StundeGeaendert = null;
            TagGeaendert = null;
        }

        static float Gesamt => _start + (Time.time - _basis) * _tempo;

        /// <summary>Spielminuten seit Spielbeginn (Tag 0, 00:00).</summary>
        public static int Gesamtminuten => Mathf.FloorToInt(Gesamt);

        /// <summary>Minute des Tages, 0 bis 1439.</summary>
        public static int Minute => Mathf.FloorToInt(Gesamt) % 1440;

        /// <summary>Stunde des Tages, 0 bis 23.</summary>
        public static int Stunde => Minute / 60;

        /// <summary>Tage seit Spielbeginn.</summary>
        public static int Tag => Mathf.FloorToInt(Gesamt / 1440f);

        /// <summary>Tageszeit als Anteil, 0 = Mitternacht, 0.5 = Mittag (mit Bruchteilen der Minute).</summary>
        public static float Tagesanteil => Mathf.Repeat(Gesamt, 1440f) / 1440f;

        public static void Stellen(int stunde, int minute)
        {
            _start = Tag * 1440 + stunde * 60 + minute;
            _basis = Time.time;
        }

        /// <summary>
        /// Jedes Bild (RioTageslauf): ist eine neue Minute angebrochen, die
        /// Ereignisse ausloesen. Sprung (Stellen, Treffen) zaehlt als eine
        /// Aenderung, nicht als viele.
        /// </summary>
        public static void Pruefen()
        {
            int jetzt = Gesamtminuten;
            if (jetzt == _gemeldet) return;
            int vorher = _gemeldet;
            _gemeldet = jetzt;
            if (vorher < 0) return;
            ZeitGeaendert?.Invoke(jetzt % 1440);
            if (jetzt / 60 != vorher / 60) StundeGeaendert?.Invoke((jetzt % 1440) / 60);
            if (jetzt / 1440 != vorher / 1440) TagGeaendert?.Invoke(jetzt / 1440);
        }

        /// <summary>"09:05".</summary>
        public static string Text(int minute)
        {
            if (_texte == null)
            {
                _texte = new string[1440];
                for (int i = 0; i < 1440; i++) _texte[i] = (i / 60).ToString("00") + ":" + (i % 60).ToString("00");
            }
            return minute >= 0 ? _texte[minute % 1440] : "";
        }

        /// <summary>Wochentag eines Spieltags (Tage seit Spielbeginn), z. B. "Sonntag".</summary>
        public static string Wochentag(int tag) => Wochentage[(int)Anfang.AddDays(tag).DayOfWeek];

        /// <summary>"7. Dezember" fuer einen Spieltag.</summary>
        public static string Tagesdatum(int tag)
        {
            var d = Anfang.AddDays(tag);
            return d.Day + ". " + Monate[d.Month - 1];
        }

        /// <summary>"Samstag, 6. Dezember" - nur neu, wenn der Tag wechselt.</summary>
        public static string Datum
        {
            get
            {
                int tag = Tag;
                if (tag != _datumTag)
                {
                    _datumTag = tag;
                    var d = Anfang.AddDays(tag);
                    _datum = Wochentage[(int)d.DayOfWeek] + ", " + d.Day + ". " + Monate[d.Month - 1];
                }
                return _datum;
            }
        }
    }
}
