using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Die Spielzeit. Es gibt noch keinen Tag-Nacht-Wechsel; bis dahin
    /// laeuft hier eine Uhr fuer Handy und Nachrichten: eine Spielminute je
    /// echter Sekunde (ein Tag = 24 Minuten), Start 09:00 am
    /// 6. Dezember. Kommt ein Tageslauf, stellt er diese Uhr
    /// (<see cref="Stellen"/>, <see cref="Tempo"/>) oder ersetzt sie.
    ///
    /// Die Texte "HH:MM" kommen aus einer Tabelle; im Spiel entsteht keine
    /// Zeichenkette.
    /// </summary>
    public static class RioUhr
    {
        /// <summary>Spielminuten je echter Sekunde.</summary>
        public static float Tempo = 1f;

        static float _start = 9 * 60, _basis;
        static string[] _texte;
        static readonly DateTime Anfang = new DateTime(2026, 12, 6);
        static readonly string[] Wochentage = { "Sonntag", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag" };
        static readonly string[] Monate = { "Januar", "Februar", "März", "April", "Mai", "Juni", "Juli",
                                            "August", "September", "Oktober", "November", "Dezember" };
        static int _datumTag = -1;
        static string _datum;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Tempo = 1f;
            _start = 9 * 60;
            _basis = 0f;
            _datumTag = -1;
        }

        static float Gesamt => _start + (Time.time - _basis) * Tempo;

        /// <summary>Minute des Tages, 0 bis 1439.</summary>
        public static int Minute => Mathf.FloorToInt(Gesamt) % 1440;

        /// <summary>Tage seit Spielbeginn.</summary>
        public static int Tag => Mathf.FloorToInt(Gesamt / 1440f);

        public static void Stellen(int stunde, int minute)
        {
            _start = Tag * 1440 + stunde * 60 + minute;
            _basis = Time.time;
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
