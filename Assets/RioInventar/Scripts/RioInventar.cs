using System;
using System.Collections.Generic;
using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>Was in den festen Slots der Schnellleiste liegt.</summary>
    public enum RioGut { Heal, Packung, Brick }

    /// <summary>
    /// Was der Spieler bei sich hat: Heals, kleine Drogenpackungen, Bricks
    /// und Bargeld. Kein Gewicht, nur Limits (RioInventarDaten); mit
    /// Duffelbag die hoeheren. Die Waffen stehen weiter im
    /// RioWaffenInventar, dessen Grenze (Waffenrad-Slots) hier gesetzt wird.
    ///
    /// Tod: Packungen, Bricks und Bargeld weg, Heals bleiben. Basic-Waffen
    /// weg, Premium-Waffen gehen an die Gang (RioGang, Rueckkauf).
    ///
    /// Vorerst ohne Speichern; Startwerte aus RioInventarDaten.
    /// </summary>
    public static class RioInventar
    {
        public static int Heals { get; private set; }
        public static int Packungen { get; private set; }
        public static int Bricks { get; private set; }
        public static int Bargeld { get; private set; }

        /// <summary>Traegt eine Duffelbag (hoehere Limits).</summary>
        public static bool HatBag { get; private set; }

        /// <summary>Kurzer Text fuer den Spieler (Schnellleiste zeigt ihn).</summary>
        public static event Action<string> Meldung;

        static bool _gestartet;
        static float _rauschBis = -1f;
        static RioDuffelbag _bag;   // die getragene Bag, solange ausgeblendet
        static readonly List<RioWaffenInventar.Eintrag> _liste = new List<RioWaffenInventar.Eintrag>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _gestartet = false;
            Heals = Packungen = Bricks = Bargeld = 0;
            HatBag = false;
            _bag = null;
            _rauschBis = -1f;
            Meldung = null;
        }

        static RioInventarDaten Daten => RioInventarDaten.Da;

        /// <summary>Einmal beim Spielstart: Startwerte.</summary>
        public static void Starten()
        {
            if (_gestartet) return;
            _gestartet = true;
            var d = Daten;
            Heals = Mathf.Clamp(d.startHeals, 0, Max(RioGut.Heal));
            Packungen = Mathf.Clamp(d.startPackungen, 0, Max(RioGut.Packung));
            Bricks = Mathf.Clamp(d.startBricks, 0, Max(RioGut.Brick));
            Bargeld = Mathf.Max(0, d.startBargeld);
        }

        // ------------------------------------------------ Limits

        public static int Anzahl(RioGut g) => g == RioGut.Heal ? Heals : g == RioGut.Packung ? Packungen : Bricks;

        /// <summary>Limit jetzt (mit Bag das hoehere).</summary>
        public static int Max(RioGut g) => HatBag ? BagMax(g) : NormalMax(g);

        public static int NormalMax(RioGut g)
        {
            var d = Daten;
            return g == RioGut.Heal ? d.heals : g == RioGut.Packung ? d.packungen : d.bricks;
        }

        static int BagMax(RioGut g)
        {
            var d = Daten;
            return g == RioGut.Heal ? d.bagHeals : g == RioGut.Packung ? d.bagPackungen : d.bagBricks;
        }

        /// <summary>Waffenrad-Slots (Waffen ohne Faust).</summary>
        public static int WaffenSlots => HatBag ? Daten.bagWaffenSlots : Daten.waffenSlots;

        static void Setzen(RioGut g, int n)
        {
            n = Mathf.Max(0, n);
            if (g == RioGut.Heal) Heals = n;
            else if (g == RioGut.Packung) Packungen = n;
            else Bricks = n;
        }

        /// <summary>Dazu, so viel passt. Gibt zurueck, wie viel genommen wurde.</summary>
        public static int Dazu(RioGut g, int n)
        {
            int platz = Mathf.Max(0, Max(g) - Anzahl(g));
            int k = Mathf.Clamp(n, 0, platz);
            Setzen(g, Anzahl(g) + k);
            return k;
        }

        /// <summary>Weg, so viel da ist. Gibt zurueck, wie viel weg ist.</summary>
        public static int Weg(RioGut g, int n)
        {
            int k = Mathf.Clamp(n, 0, Anzahl(g));
            Setzen(g, Anzahl(g) - k);
            return k;
        }

        public static void BargeldDazu(int betrag) => Bargeld = Mathf.Max(0, Bargeld + betrag);

        // ------------------------------------------------ Benutzen

        /// <summary>Ausdauer-Faktor: nach einer Packung kurz hoeher, sonst 1.</summary>
        public static float AusdauerFaktor => Time.time < _rauschBis ? Daten.ausdauerFaktor : 1f;

        /// <summary>Wie lange die Packung noch wirkt, 0 bis 1.</summary>
        public static float RauschAnteil =>
            Time.time < _rauschBis ? (_rauschBis - Time.time) / Mathf.Max(0.1f, Daten.rauschDauer) : 0f;

        /// <summary>Ein Heal: Lebenspunkte dazu (nicht bei vollem Leben).</summary>
        public static bool Heilen(RioLeben leben)
        {
            if (leben == null || !leben.Lebt) return false;
            if (Heals <= 0)
            {
                Melden("Keine Heals");
                return false;
            }
            if (leben.Leben >= leben.lebenMax)
            {
                Melden("Leben ist voll");
                return false;
            }
            // Mit Figur erst die Animation; das Leben kommt an ihrem Ende
            var k = RioKonsum.Spieler;
            if (k != null) return k.Starten(RioGut.Heal, () => HealWirkt(leben));
            HealWirkt(leben);
            return true;
        }

        /// <summary>Die Wirkung eines Heals (am Ende der Animation).</summary>
        internal static void HealWirkt(RioLeben leben)
        {
            if (leben == null || !leben.Lebt || Heals <= 0) return;
            leben.Heilen(Daten.healMenge);
            Heals--;
            Melden("+" + Mathf.RoundToInt(Daten.healMenge) + " Leben");
        }

        /// <summary>Eine Packung konsumieren: kurz mehr Ausdauer.</summary>
        public static bool Konsumieren()
        {
            if (Packungen <= 0)
            {
                Melden("Keine Packungen");
                return false;
            }
            var k = RioKonsum.Spieler;
            if (k != null) return k.Starten(RioGut.Packung, PackungWirkt);
            PackungWirkt();
            return true;
        }

        /// <summary>Die Wirkung einer Packung (am Ende der Animation).</summary>
        internal static void PackungWirkt()
        {
            if (Packungen <= 0) return;
            Packungen--;
            _rauschBis = Time.time + Daten.rauschDauer;
            Melden("Mehr Ausdauer für " + Mathf.RoundToInt(Daten.rauschDauer) + " s");
        }

        /// <summary>Eine Duffelbag in die Welt (Prefab aus den Daten, sonst Platzhalter).</summary>
        public static RioDuffelbag BagErzeugen(Vector3 ort, Quaternion drehung)
        {
            var pf = Daten.duffelbagPrefab;
            var go = pf != null ? UnityEngine.Object.Instantiate(pf, ort, drehung) : new GameObject("Duffelbag");
            go.name = "Duffelbag";
            go.transform.SetPositionAndRotation(ort, drehung);
            var bag = go.GetComponent<RioDuffelbag>();
            if (bag == null) bag = go.AddComponent<RioDuffelbag>();
            return bag;
        }

        // ------------------------------------------------ Duffelbag

        /// <summary>Bag aufheben: hoehere Limits, ihr Inhalt kommt dazu.</summary>
        public static bool BagAufheben(RioDuffelbag bag)
        {
            if (bag == null) return false;
            if (HatBag)
            {
                Melden("Du trägst schon eine Bag");
                return false;
            }
            HatBag = true;
            GrenzeSetzen();
            Dazu(RioGut.Heal, bag.heals);
            Dazu(RioGut.Packung, bag.packungen);
            Dazu(RioGut.Brick, bag.bricks);
            var inv = RioWaffenInventar.Spieler;
            if (inv != null)
                foreach (var w in bag.waffen)
                    if (w != null && w.daten != null)
                        inv.Hinzufuegen(w.daten, w.magazin < 0 ? w.daten.magazin : w.magazin, w.reserve, true);
            bag.Leeren();
            bag.gameObject.SetActive(false);
            _bag = bag;
            Melden("Duffelbag aufgenommen");
            return true;
        }

        /// <summary>
        /// Bag ablegen: was ueber dem normalen Limit liegt (auch Waffen ueber
        /// den normalen Slots), bleibt mit der Bag hier liegen.
        /// </summary>
        public static RioDuffelbag BagAblegen(Vector3 ort, Quaternion drehung)
        {
            if (!HatBag) return null;
            var bag = _bag;
            if (bag == null) bag = BagErzeugen(ort, drehung);
            bag.Leeren();
            bag.heals = Mathf.Max(0, Heals - NormalMax(RioGut.Heal));
            bag.packungen = Mathf.Max(0, Packungen - NormalMax(RioGut.Packung));
            bag.bricks = Mathf.Max(0, Bricks - NormalMax(RioGut.Brick));
            Weg(RioGut.Heal, bag.heals);
            Weg(RioGut.Packung, bag.packungen);
            Weg(RioGut.Brick, bag.bricks);

            // Waffen ueber den normalen Slots in die Bag; die in der Hand bleibt
            var inv = RioWaffenInventar.Spieler;
            if (inv != null)
            {
                _liste.Clear();
                inv.Sammeln(_liste);
                var hand = inv.Aktuell;
                int frei = Daten.waffenSlots - (hand != null && hand != inv.Faust && _liste.Contains(hand) ? 1 : 0);
                foreach (var e in _liste)
                {
                    if (e == hand) continue;
                    if (frei > 0)
                    {
                        frei--;
                        continue;
                    }
                    bag.waffen.Add(new RioDuffelbag.Waffe { daten = e.daten, magazin = e.magazin, reserve = e.reserve });
                    inv.Entfernen(e);
                }
                _liste.Clear();
            }

            HatBag = false;
            _bag = null;
            GrenzeSetzen();
            bag.transform.SetPositionAndRotation(ort, drehung);
            bag.gameObject.SetActive(true);
            Melden("Duffelbag abgelegt");
            return bag;
        }

        static void GrenzeSetzen()
        {
            var inv = RioWaffenInventar.Spieler;
            if (inv != null) inv.Grenze = WaffenSlots;
        }

        // ------------------------------------------------ Tod

        /// <summary>
        /// Gestorben: Packungen, Bricks und Bargeld weg, Heals bleiben.
        /// Basic-Waffen weg, Premium-Waffen an die Gang.
        /// </summary>
        public static void Tod()
        {
            Packungen = 0;
            Bricks = 0;
            Bargeld = 0;
            _rauschBis = -1f;
            int gang = 0;
            var inv = RioWaffenInventar.Spieler;
            if (inv != null)
            {
                _liste.Clear();
                inv.Sammeln(_liste);
                foreach (var e in _liste)
                {
                    if (e.daten.stufe == RioWaffenStufe.Premium)
                    {
                        RioGang.Abgeben(e.daten);
                        gang++;
                    }
                    inv.Entfernen(e);
                }
                _liste.Clear();
            }
            Melden(gang > 0
                ? "Tot: Drogen, Bargeld und Waffen weg. " + gang + " Premium-Waffe(n) bei der Gang."
                : "Tot: Drogen, Bargeld und Waffen weg.");
        }

        internal static void Melden(string text) => Meldung?.Invoke(text);
    }
}
