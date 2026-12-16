using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rio.Handy
{
    public enum RioWetterArt { Sonne, Bewoelkt, Regen }

    /// <summary>
    /// Das Wetter: Sonne, Bewoelkt oder Regen, je Block von sechs
    /// Spielstunden (0-6, 6-12, 12-18, 18-24 Uhr). Die Bloecke kommen aus
    /// einer Kette mit festem Startwert (einmal je Spielstand, PlayerPrefs),
    /// deshalb kennt die Wetter-App die naechsten Tage schon heute.
    ///
    /// Fuer Missionen und Preise:
    ///
    ///     RioWetter.Jetzt                       // aktuelles Wetter
    ///     RioWetter.WetterGeaendert += (alt, neu) => ...;   // WeatherChanged
    ///     RioWetter.Setzen(RioWetterArt.Regen, 120);         // 2 Spielstunden Regen erzwingen
    ///
    /// Licht und Tropfen macht <see cref="RioTageslauf"/>.
    /// </summary>
    public static class RioWetter
    {
        public const int BlockMinuten = 360;
        const string SaatSchluessel = "Rio.Wetter.Saat";

        /// <summary>WeatherChanged: das Wetter hat gewechselt (alt, neu).</summary>
        public static event Action<RioWetterArt, RioWetterArt> WetterGeaendert;

        static readonly List<RioWetterArt> _bloecke = new List<RioWetterArt>();
        static int _saat = int.MinValue;
        static RioWetterArt _gemeldet;
        static bool _gemeldetDa;
        static RioWetterArt _zwang;
        static int _zwangAb, _zwangBis = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            WetterGeaendert = null;
            _bloecke.Clear();
            _saat = int.MinValue;
            _gemeldetDa = false;
            _zwangBis = -1;
        }

        static RioWetterDaten D => RioWetterDaten.Da;

        /// <summary>Das Wetter jetzt (mit erzwungenem Wetter).</summary>
        public static RioWetterArt Jetzt => Bei(RioUhr.Gesamtminuten);

        /// <summary>Wetter zu einer Spielminute (seit Spielbeginn).</summary>
        public static RioWetterArt Bei(int gesamtminute)
        {
            if (gesamtminute >= _zwangAb && gesamtminute < _zwangBis) return _zwang;
            return Block(Mathf.Max(0, gesamtminute) / BlockMinuten);
        }

        /// <summary>Wetter fuer eine Weile erzwingen (Mission, Test). minuten: Spielminuten.</summary>
        public static void Setzen(RioWetterArt art, int minuten = BlockMinuten)
        {
            _zwang = art;
            _zwangAb = RioUhr.Gesamtminuten;
            _zwangBis = _zwangAb + Mathf.Max(1, minuten);
            Pruefen();
        }

        /// <summary>Erzwungenes Wetter aufheben.</summary>
        public static void Freigeben()
        {
            _zwangBis = -1;
            Pruefen();
        }

        /// <summary>Jedes Bild (RioTageslauf): Wechsel melden.</summary>
        public static void Pruefen()
        {
            var jetzt = Jetzt;
            if (!_gemeldetDa)
            {
                _gemeldetDa = true;
                _gemeldet = jetzt;
                return;
            }
            if (jetzt == _gemeldet) return;
            var alt = _gemeldet;
            _gemeldet = jetzt;
            WetterGeaendert?.Invoke(alt, jetzt);
        }

        // ------------------------------------------------ Bloecke und Vorhersage

        /// <summary>Wetter im Block i (Bloecke zu sechs Stunden seit Spielbeginn).</summary>
        public static RioWetterArt Block(int i)
        {
            if (i < 0) i = 0;
            if (_bloecke.Count == 0) _bloecke.Add(RioWetterArt.Sonne);
            while (_bloecke.Count <= i)
            {
                int n = _bloecke.Count;
                var vorher = _bloecke[n - 1];
                var w = vorher == RioWetterArt.Sonne ? D.nachSonne : vorher == RioWetterArt.Bewoelkt ? D.nachBewoelkt : D.nachRegen;
                float summe = Mathf.Max(0.0001f, w.x + w.y + w.z);
                float r = Zufall(n, 1) * summe;
                _bloecke.Add(r < w.x ? RioWetterArt.Sonne : r < w.x + w.y ? RioWetterArt.Bewoelkt : RioWetterArt.Regen);
            }
            return _bloecke[i];
        }

        /// <summary>Vorhersage fuer einen Tag (Tage seit Spielbeginn).</summary>
        public struct Tagesvorhersage
        {
            public int tag;
            public RioWetterArt art;
            public int hoechst, tiefst;
            /// <summary>Regenrisiko in Prozent.</summary>
            public int regen;
        }

        public static Tagesvorhersage Vorhersage(int tag)
        {
            // Zaehlt der Tag (6-24 Uhr): Bloecke 1 bis 3
            int sonne = 0, wolken = 0, regen = 0;
            for (int b = 1; b <= 3; b++)
            {
                var a = Block(tag * 4 + b);
                if (a == RioWetterArt.Sonne) sonne++;
                else if (a == RioWetterArt.Bewoelkt) wolken++;
                else regen++;
            }
            var art = regen >= 2 || (regen == 1 && sonne == 0) ? RioWetterArt.Regen
                    : sonne >= 2 ? RioWetterArt.Sonne : RioWetterArt.Bewoelkt;
            int hoch = Hoechst(tag) - (art == RioWetterArt.Regen ? D.regenKuehler : art == RioWetterArt.Bewoelkt ? D.bewoelktKuehler : 0);
            return new Tagesvorhersage
            {
                tag = tag,
                art = art,
                hoechst = hoch,
                tiefst = hoch - D.nachtKuehler,
                regen = Mathf.Clamp(regen * 30 + wolken * 8 + Mathf.RoundToInt(Zufall(tag, 7) * 9f), 0, 95),
            };
        }

        /// <summary>Temperatur jetzt (°C): Tageskurve, Wetter.</summary>
        public static int Temperatur
        {
            get
            {
                int tag = RioUhr.Tag;
                float h = RioUhr.Tagesanteil * 24f;
                // Kuehlste Zeit um 5 Uhr, waermste um 15 Uhr
                float kurve = 0.5f - 0.5f * Mathf.Cos((h - 5f) / 10f * Mathf.PI);
                if (h > 15f || h < 5f) kurve = 0.5f + 0.5f * Mathf.Cos(Mathf.Repeat(h - 15f, 24f) / 14f * Mathf.PI);
                float t = Hoechst(tag) - D.nachtKuehler * (1f - kurve);
                var a = Jetzt;
                if (a == RioWetterArt.Bewoelkt) t -= D.bewoelktKuehler;
                else if (a == RioWetterArt.Regen) t -= D.regenKuehler;
                return Mathf.RoundToInt(t);
            }
        }

        static int Hoechst(int tag) =>
            Mathf.RoundToInt(Mathf.Lerp(D.tagesHoechstMin, D.tagesHoechstMax, Zufall(tag, 3)));

        public static string Name(RioWetterArt a) =>
            a == RioWetterArt.Sonne ? "Sonnig" : a == RioWetterArt.Bewoelkt ? "Bewölkt" : "Regen";

        /// <summary>Symbol (RioVollbild.Symbol) zum Wetter; nachts Mond statt Sonne.</summary>
        public static string Symbol(RioWetterArt a, bool nacht = false) =>
            a == RioWetterArt.Sonne ? (nacht ? "Mond" : "Sonne") : a == RioWetterArt.Bewoelkt ? "Wolke" : "Regen";

        // ------------------------------------------------ Zufall mit festem Startwert

        static int Saat
        {
            get
            {
                if (_saat != int.MinValue) return _saat;
                if (!PlayerPrefs.HasKey(SaatSchluessel))
                    PlayerPrefs.SetInt(SaatSchluessel, UnityEngine.Random.Range(1, int.MaxValue));
                return _saat = PlayerPrefs.GetInt(SaatSchluessel);
            }
        }

        /// <summary>Fester Zufall 0..1 je (i, kanal) und Spielstand.</summary>
        public static float Zufall(int i, int kanal)
        {
            unchecked
            {
                uint h = (uint)Saat * 747796405u + (uint)i * 2891336453u + (uint)kanal * 1181783497u;
                h ^= h >> 16;
                h *= 2246822519u;
                h ^= h >> 13;
                h *= 3266489917u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
