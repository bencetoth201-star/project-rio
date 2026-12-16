using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>Eine Nachricht im Chat.</summary>
    public struct RioNachricht
    {
        public RioKontakt kontakt;
        public string text;
        /// <summary>Vom Spieler geschrieben (rechts) statt vom Kontakt.</summary>
        public bool ich;
        /// <summary>Spielzeit in Minuten seit Mitternacht (RioUhr).</summary>
        public int minute;
    }

    /// <summary>
    /// Die Schnittstelle des Handys nach aussen: Nachrichten und Anrufe.
    /// Missionen, Skripte, Debug-Tasten rufen nur hier an und kennen das
    /// Handy selbst nicht:
    ///
    ///     RioHandyEreignisse.Nachricht(kontakt, "Komm zum Hafen.");
    ///     RioHandyEreignisse.Anruf(kontakt, dialog);
    ///
    /// Das Handy (RioHandy) hoert auf die Ereignisse: Benachrichtigung
    /// oben im HUD, Ton, Vibration, bei Anrufen faehrt es von selbst hoch.
    /// Wer mitlesen will (Missionen: "hat er angenommen?"), haengt sich an
    /// dieselben Ereignisse.
    ///
    /// Der Chatverlauf liegt hier, nicht in der App: so gehen Nachrichten
    /// auch dann nicht verloren, wenn das Handy zu ist. Er beginnt mit dem
    /// Verlauf aus den Kontakt-Assets und wird (noch) nicht gespeichert.
    /// </summary>
    public static class RioHandyEreignisse
    {
        /// <summary>Ein Kontakt hat dem Spieler geschrieben.</summary>
        public static event Action<RioNachricht> NachrichtEingegangen;

        /// <summary>Der Spieler hat geschrieben.</summary>
        public static event Action<RioNachricht> NachrichtGesendet;

        /// <summary>Ein Kontakt ruft an. Dialog: was gesagt wird, wenn man annimmt.</summary>
        public static event Action<RioKontakt, RioDialog> AnrufEingehend;

        /// <summary>Ein Gespraech hat begonnen (angenommen oder selbst angerufen).</summary>
        public static event Action<RioKontakt> AnrufAngenommen;

        /// <summary>Ein Gespraech ist vorbei; abgelehnt: nicht rangegangen.</summary>
        public static event Action<RioKontakt, bool> AnrufBeendet;

        static readonly Dictionary<RioKontakt, List<RioNachricht>> _verlauf = new Dictionary<RioKontakt, List<RioNachricht>>();
        static readonly Dictionary<RioKontakt, int> _ungelesen = new Dictionary<RioKontakt, int>();
        static readonly List<RioKontakt> _chats = new List<RioKontakt>();
        static bool _geladen;

        /// <summary>Zaehlt jede Aenderung; Apps bauen neu, wenn er sich aendert.</summary>
        public static int Stand { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            NachrichtEingegangen = null;
            NachrichtGesendet = null;
            AnrufEingehend = null;
            AnrufAngenommen = null;
            AnrufBeendet = null;
            _verlauf.Clear();
            _ungelesen.Clear();
            _chats.Clear();
            _geladen = false;
            Stand++;
        }

        // ------------------------------------------------ senden

        /// <summary>Ein Kontakt schreibt dem Spieler. Fuer Missionen.</summary>
        public static void Nachricht(RioKontakt von, string text)
        {
            if (von == null || string.IsNullOrEmpty(text)) return;
            var n = new RioNachricht { kontakt = von, text = text, ich = false, minute = RioUhr.Minute };
            Liste(von).Add(n);
            _ungelesen[von] = Ungelesen(von) + 1;
            NachVorn(von);
            Stand++;
            NachrichtEingegangen?.Invoke(n);
        }

        /// <summary>Der Spieler schreibt einem Kontakt.</summary>
        public static void Senden(RioKontakt an, string text)
        {
            if (an == null || string.IsNullOrEmpty(text)) return;
            var n = new RioNachricht { kontakt = an, text = text, ich = true, minute = RioUhr.Minute };
            Liste(an).Add(n);
            NachVorn(an);
            Stand++;
            NachrichtGesendet?.Invoke(n);
        }

        /// <summary>Ein Kontakt ruft an. Ohne Dialog: sein eingehender Dialog.</summary>
        public static void Anruf(RioKontakt von, RioDialog dialog = null)
        {
            if (von == null) return;
            AnrufEingehend?.Invoke(von, dialog != null ? dialog : von.eingehenderDialog);
        }

        /// <summary>Vom Anruf-Bildschirm: das Gespraech laeuft.</summary>
        public static void AngenommenMelden(RioKontakt k) => AnrufAngenommen?.Invoke(k);

        /// <summary>Vom Anruf-Bildschirm: vorbei.</summary>
        public static void BeendetMelden(RioKontakt k, bool abgelehnt) => AnrufBeendet?.Invoke(k, abgelehnt);

        // ------------------------------------------------ lesen

        /// <summary>Alle Kontakte mit Verlauf, zuletzt geschriebener zuerst.</summary>
        public static IReadOnlyList<RioKontakt> Chats
        {
            get
            {
                Laden();
                return _chats;
            }
        }

        public static IReadOnlyList<RioNachricht> Verlauf(RioKontakt k) => Liste(k);

        public static int Ungelesen(RioKontakt k)
        {
            Laden();
            return k != null && _ungelesen.TryGetValue(k, out int n) ? n : 0;
        }

        public static int UngelesenGesamt
        {
            get
            {
                Laden();
                int s = 0;
                foreach (var kv in _ungelesen) s += kv.Value;
                return s;
            }
        }

        public static void Gelesen(RioKontakt k)
        {
            if (k == null || Ungelesen(k) == 0) return;
            _ungelesen[k] = 0;
            Stand++;
        }

        static List<RioNachricht> Liste(RioKontakt k)
        {
            Laden();
            if (!_verlauf.TryGetValue(k, out var l))
            {
                l = new List<RioNachricht>();
                _verlauf[k] = l;
                if (k.verlauf != null)
                    for (int i = 0; i < k.verlauf.Length; i++)
                        l.Add(new RioNachricht { kontakt = k, text = k.verlauf[i].text, ich = k.verlauf[i].ich, minute = -1 });
            }
            return l;
        }

        static void NachVorn(RioKontakt k)
        {
            _chats.Remove(k);
            _chats.Insert(0, k);
        }

        /// <summary>Beim ersten Zugriff: die Kontakte aus den Handy-Mitteln, mit Verlauf.</summary>
        static void Laden()
        {
            if (_geladen) return;
            _geladen = true;
            var m = RioHandyMittel.Da;
            if (m == null || m.kontakte == null) return;
            foreach (var k in m.kontakte)
            {
                if (k == null) continue;
                Liste(k);
                if (k.verlauf != null && k.verlauf.Length > 0 && !_chats.Contains(k)) _chats.Add(k);
            }
        }
    }
}
