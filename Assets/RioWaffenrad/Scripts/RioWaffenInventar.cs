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

            if (satz.faust != null) Faust = Hinzufuegen(satz.faust, 0, 0);
            foreach (var p in satz.waffen)
            {
                if (p == null || p.waffe == null || p.waffe == satz.faust) continue;
                Hinzufuegen(p.waffe, p.magazin < 0 ? p.waffe.magazin : p.magazin, p.reserve);
            }
            Aktuell = Faust;
        }

        /// <summary>
        /// Eine Waffe dazu. Hat man sie schon, kommt nur die Munition dazu.
        /// </summary>
        public Eintrag Hinzufuegen(RioWaffenDaten daten, int magazin, int reserve)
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
            var neu = new Eintrag
            {
                daten = daten,
                magazin = Mathf.Clamp(magazin, 0, daten.magazin),
                reserve = Mathf.Clamp(reserve, 0, daten.reserveMax),
            };
            liste.Add(neu);
            return neu;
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
