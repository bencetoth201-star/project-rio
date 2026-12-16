using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rio.Waffenrad
{
    /// <summary>
    /// Welche Waffen jemand hat, mit welcher Munition, und welche er hält.
    ///
    /// Reine Buchhaltung: dieses Bauteil zeigt nichts und bewegt nichts.
    /// Wechselt die Waffe, meldet es das ueber <see cref="Gewechselt"/>.
    /// Wer die Waffe in die Hand legt (bei der Spielfigur
    /// RioFigurWaffenwahl), hoert darauf. Das Waffenrad liest von hier
    /// und ruft <see cref="Waehlen"/> - es kennt weder Figur noch
    /// Steuerung.
    ///
    /// Je Klasse kann es mehrere Waffen geben. Jede Klasse merkt sich,
    /// welche davon zuletzt gewaehlt war; das ist die, die im Rad in
    /// ihrem Feld steht.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioWaffenInventar : MonoBehaviour
    {
        /// <summary>Eine Waffe im Besitz, mit ihrem Munitionsstand.</summary>
        public sealed class Eintrag
        {
            public RioWaffenDaten daten;
            public int magazin;
            public int reserve;

            /// <summary>Braucht Munition und hat keine mehr.</summary>
            public bool Leer => daten.HatMunition && magazin + reserve <= 0;
        }

        /// <summary>Das Inventar des Spielers. Das Rad zeigt dieses.</summary>
        public static RioWaffenInventar Spieler { get; private set; }

        /// <summary>
        /// Die Waffe hat gewechselt. Wird auch gerufen, wenn sich nur der
        /// Munitionsstand von aussen geaendert hat (Hinzufuegen).
        /// </summary>
        public event Action<Eintrag> Gewechselt;

        /// <summary>Was gerade in der Hand ist. Nie null, sobald gefuellt.</summary>
        public Eintrag Aktuell { get; private set; }

        /// <summary>Was davor in der Hand war - fuer den schnellen Wechsel.</summary>
        public Eintrag Vorige { get; private set; }

        /// <summary>Ohne Waffe. Steht immer im Nahkampf-Feld.</summary>
        public Eintrag Faust { get; private set; }

        readonly List<Eintrag>[] _jeKlasse = new List<Eintrag>[RioWaffenKlassen.Anzahl];
        readonly int[] _wahl = new int[RioWaffenKlassen.Anzahl];
        bool _fuellt;

        /// <summary>
        /// Hoechstens so viele Waffen ohne Faust (Waffenrad-Slots); 0: frei.
        /// Setzt Rio.Inventar (4, mit Duffelbag 6). Gilt fuer neue Waffen,
        /// nicht fuer den Startsatz aus Fuellen.
        /// </summary>
        public int Grenze { get; set; }

        /// <summary>Wie viele Waffen ohne Faust.</summary>
        public int WaffenAnzahl
        {
            get
            {
                int n = 0;
                foreach (var l in _jeKlasse)
                    if (l != null)
                        foreach (var e in l)
                            if (e != Faust) n++;
                return n;
            }
        }

        /// <summary>
        /// Waffen im Startsatz aus Fuellen (ohne Faust). Die Test-Ausruestung
        /// hat mehr Waffen als die Grenze; dann zaehlt sie als Grenze - sonst
        /// passte eine Waffe, die man aus dem Rad in die Bag legt, nie wieder
        /// zurueck ("Waffenrad voll" bei 8 von 9).
        /// </summary>
        public int StartAnzahl { get; private set; }

        /// <summary>So viele Waffen passen ins Rad: die Grenze, mindestens der Startsatz.</summary>
        public int Plaetze => Grenze <= 0 ? int.MaxValue : Mathf.Max(Grenze, StartAnzahl);

        /// <summary>Kein Platz fuer eine weitere Waffe.</summary>
        public bool Voll => Grenze > 0 && WaffenAnzahl >= Plaetze;

        void Awake()
        {
            for (int i = 0; i < _jeKlasse.Length; i++)
                if (_jeKlasse[i] == null) _jeKlasse[i] = new List<Eintrag>(4);
        }

        void OnDestroy()
        {
            if (Spieler == this) Spieler = null;
        }

        /// <summary>Dieses Inventar ist das des Spielers.</summary>
        public void AlsSpielerMelden() => Spieler = this;

        /// <summary>Leert alles und fuellt nach dem Satz. Danach: Faust in der Hand.</summary>
        public void Fuellen(RioWaffenSatz satz)
        {
            Awake();
            foreach (var l in _jeKlasse) l.Clear();
            Array.Clear(_wahl, 0, _wahl.Length);
            Aktuell = Vorige = Faust = null;
            if (satz == null) return;

            _fuellt = true;
            if (satz.faust != null) Faust = Hinzufuegen(satz.faust, 0, 0);
            foreach (var p in satz.waffen)
            {
                if (p == null || p.waffe == null || p.waffe == satz.faust) continue;
                Hinzufuegen(p.waffe, p.magazin < 0 ? p.waffe.magazin : p.magazin, p.reserve);
            }
            _fuellt = false;
            StartAnzahl = WaffenAnzahl;
            Aktuell = Faust;
        }

        /// <summary>
        /// Eine Waffe dazu. Hat man sie schon, kommt nur die Munition dazu.
        /// Ohne freien Slot (Grenze) null, ausser ohneGrenze (Waffen aus der Duffelbag).
        /// </summary>
        public Eintrag Hinzufuegen(RioWaffenDaten daten, int magazin, int reserve, bool ohneGrenze = false)
        {
            if (daten == null) return null;
            var liste = _jeKlasse[(int)daten.klasse];
            foreach (var e in liste)
            {
                if (e.daten != daten) continue;
                e.reserve = Mathf.Min(e.reserve + magazin + reserve, daten.reserveMax);
                if (e == Aktuell) Gewechselt?.Invoke(e);
                return e;
            }
            // Neue Waffe nur mit freiem Slot (null: kein Platz)
            if (!_fuellt && !ohneGrenze && Voll) return null;
            var neu = new Eintrag
            {
                daten = daten,
                magazin = Mathf.Clamp(magazin, 0, daten.magazin),
                reserve = Mathf.Clamp(reserve, 0, daten.reserveMax),
            };
            liste.Add(neu);
            return neu;
        }

        /// <summary>
        /// Eine Waffe weg (Tod, Duffelbag). War sie in der Hand, kommt die
        /// Faust. Die Faust selbst bleibt immer.
        /// </summary>
        public bool Entfernen(Eintrag e)
        {
            if (e == null || e == Faust) return false;
            int k = (int)e.daten.klasse;
            var liste = _jeKlasse[k];
            int i = liste.IndexOf(e);
            if (i < 0) return false;
            liste.RemoveAt(i);
            if (_wahl[k] >= liste.Count) _wahl[k] = Mathf.Max(0, liste.Count - 1);
            if (Vorige == e) Vorige = null;
            if (Aktuell == e)
            {
                Aktuell = null;
                Waehlen(Faust);
            }
            return true;
        }

        /// <summary>Alle Waffen ohne Faust in die Liste (nach Klasse sortiert).</summary>
        public void Sammeln(List<Eintrag> ziel)
        {
            foreach (var l in _jeKlasse)
                if (l != null)
                    foreach (var e in l)
                        if (e != Faust) ziel.Add(e);
        }

        /// <summary>Wie viele Waffen in dieser Klasse.</summary>
        public int Anzahl(RioWaffenKlasse k) => _jeKlasse[(int)k].Count;

        /// <summary>Die Waffe, die im Feld dieser Klasse steht, oder null.</summary>
        public Eintrag Gewaehlt(RioWaffenKlasse k)
        {
            var l = _jeKlasse[(int)k];
            if (l.Count == 0) return null;
            int i = Mathf.Clamp(_wahl[(int)k], 0, l.Count - 1);
            return l[i];
        }

        /// <summary>Stelle der gewaehlten Waffe in ihrer Klasse, ab 0.</summary>
        public int Stelle(RioWaffenKlasse k)
        {
            int n = _jeKlasse[(int)k].Count;
            return n == 0 ? 0 : Mathf.Clamp(_wahl[(int)k], 0, n - 1);
        }

        /// <summary>
        /// Innerhalb einer Klasse zur naechsten (+1) oder vorigen (-1) Waffe.
        /// Wechselt nicht, was in der Hand ist - das macht erst Waehlen.
        /// </summary>
        public bool Blaettern(RioWaffenKlasse k, int richtung)
        {
            int n = _jeKlasse[(int)k].Count;
            if (n < 2) return false;
            _wahl[(int)k] = ((_wahl[(int)k] + richtung) % n + n) % n;
            return true;
        }

        /// <summary>Diese Waffe in die Hand.</summary>
        public void Waehlen(Eintrag e)
        {
            if (e == null) return;
            var liste = _jeKlasse[(int)e.daten.klasse];
            int i = liste.IndexOf(e);
            if (i < 0) return;
            _wahl[(int)e.daten.klasse] = i;
            if (e == Aktuell) return;

            Vorige = Aktuell;
            Aktuell = e;
            Gewechselt?.Invoke(e);
        }

        /// <summary>Die Waffe, die im Feld dieser Klasse steht, in die Hand.</summary>
        public void Waehlen(RioWaffenKlasse k) => Waehlen(Gewaehlt(k));

        /// <summary>Zurueck zur vorigen Waffe. Kurzes Tippen auf den Waffenknopf.</summary>
        public void ZurVorigen()
        {
            if (Vorige != null) Waehlen(Vorige);
        }

        /// <summary>
        /// Munitionsstand der Waffe in der Hand nachtragen. Ruft die Seite,
        /// die schiesst - sie zaehlt die Schuesse, das Inventar merkt sie sich.
        /// </summary>
        public void MunitionMelden(int magazin, int reserve)
        {
            if (Aktuell == null) return;
            Aktuell.magazin = magazin;
            Aktuell.reserve = reserve;
        }
    }
}
