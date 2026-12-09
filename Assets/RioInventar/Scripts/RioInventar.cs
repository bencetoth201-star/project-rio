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
    /// und Bargeld. Kein Gewicht, nur Limits (RioInventarDaten). Die Waffen
    /// stehen weiter im RioWaffenInventar, dessen Grenze (Waffenrad-Slots)
    /// hier gesetzt wird.
    ///
    /// Taschen und Duffelbag sind getrennt: die Taschen fassen die normalen
    /// Limits, eine Bag dazu ihren eigenen Platz (Bag-Limit minus normales
    /// Limit, z. B. Bricks 10 - 3 = 7; Waffen 6 - 4 = 2). Ihr Inhalt steht in
    /// der Bag selbst (RioDuffelbag) und bleibt dort - beim Tragen, Ablegen
    /// und Wiederaufheben, ohne Umbuchen in die Taschen. Getragen zaehlt er
    /// zu Anzahl und Max (Schnellleiste); Dazu fuellt erst die Taschen, dann
    /// die Bag, Weg nimmt erst aus den Taschen. Waffen in der getragenen Bag
    /// belegen deren Platz; was davon frei ist, gibt es als Waffenrad-Slots
    /// dazu. Beim Ablegen wandern Waffen ueber den normalen Slots in die Bag.
    ///
    /// Tod: Packungen, Bricks und Bargeld weg, Heals bleiben (auch in der
    /// getragenen Bag). Basic-Waffen weg, Premium-Waffen an die Gang.
    ///
    /// Vorerst ohne Speichern; Startwerte aus RioInventarDaten.
    /// </summary>
    public static class RioInventar
    {
        /// <summary>Heals gesamt: Taschen und getragene Bag.</summary>
        public static int Heals => Anzahl(RioGut.Heal);
        /// <summary>Packungen gesamt: Taschen und getragene Bag.</summary>
        public static int Packungen => Anzahl(RioGut.Packung);
        /// <summary>Bricks gesamt: Taschen und getragene Bag.</summary>
        public static int Bricks => Anzahl(RioGut.Brick);
        public static int Bargeld { get; private set; }

        /// <summary>Traegt eine Duffelbag.</summary>
        public static bool HatBag => _bag != null;

        /// <summary>Die getragene Bag (ausgeblendet), sonst null.</summary>
        public static RioDuffelbag GetrageneBag => _bag;

        /// <summary>Kurzer Text fuer den Spieler (Schnellleiste zeigt ihn).</summary>
        public static event Action<string> Meldung;

        static bool _gestartet;
        static float _rauschBis = -1f;
        static int _heals, _packungen, _bricks;   // nur die Taschen
        static RioDuffelbag _bag;                 // die getragene Bag, solange ausgeblendet
        static readonly List<RioWaffenInventar.Eintrag> _liste = new List<RioWaffenInventar.Eintrag>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _gestartet = false;
            _heals = _packungen = _bricks = 0;
            Bargeld = 0;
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
            _heals = Mathf.Clamp(d.startHeals, 0, NormalMax(RioGut.Heal));
            _packungen = Mathf.Clamp(d.startPackungen, 0, NormalMax(RioGut.Packung));
            _bricks = Mathf.Clamp(d.startBricks, 0, NormalMax(RioGut.Brick));
            Bargeld = Mathf.Max(0, d.startBargeld);
        }

        // ------------------------------------------------ Limits

        /// <summary>Gesamt: Taschen und getragene Bag.</summary>
        public static int Anzahl(RioGut g) => Tasche(g) + (_bag != null ? _bag.Anzahl(g) : 0);

        /// <summary>Nur die Taschen.</summary>
        public static int Tasche(RioGut g) => g == RioGut.Heal ? _heals : g == RioGut.Packung ? _packungen : _bricks;

        /// <summary>Limit jetzt: Taschen plus Platz der getragenen Bag.</summary>
        public static int Max(RioGut g) => NormalMax(g) + (_bag != null ? BagPlatz(g) : 0);

        /// <summary>Was die Taschen fassen.</summary>
        public static int NormalMax(RioGut g)
        {
            var d = Daten;
            return g == RioGut.Heal ? d.heals : g == RioGut.Packung ? d.packungen : d.bricks;
        }

        /// <summary>Was eine Bag fasst (Bag-Limit minus normales Limit).</summary>
        public static int BagPlatz(RioGut g)
        {
            var d = Daten;
            int mit = g == RioGut.Heal ? d.bagHeals : g == RioGut.Packung ? d.bagPackungen : d.bagBricks;
            return Mathf.Max(0, mit - NormalMax(g));
        }

        /// <summary>Waffen, die eine Bag fasst.</summary>
        public static int BagWaffenPlatz => Mathf.Max(0, Daten.bagWaffenSlots - Daten.waffenSlots);

        /// <summary>
        /// Waffenrad-Slots (Waffen ohne Faust): normal, mit Bag dazu ihr
        /// Platz, soweit keine Waffen darin liegen.
        /// </summary>
        public static int WaffenSlots => _bag == null ? Daten.waffenSlots
            : Daten.waffenSlots + Mathf.Max(0, BagWaffenPlatz - _bag.waffen.Count);

        static void TascheSetzen(RioGut g, int n)
        {
            n = Mathf.Max(0, n);
            if (g == RioGut.Heal) _heals = n;
            else if (g == RioGut.Packung) _packungen = n;
            else _bricks = n;
        }

        /// <summary>Dazu, so viel passt (erst Taschen, dann getragene Bag). Gibt zurueck, wie viel genommen wurde.</summary>
        public static int Dazu(RioGut g, int n)
        {
            if (n <= 0) return 0;
            int k = Mathf.Min(n, Mathf.Max(0, NormalMax(g) - Tasche(g)));
            TascheSetzen(g, Tasche(g) + k);
            if (_bag != null && k < n) k += _bag.Dazu(g, n - k, BagPlatz(g));
            return k;
        }

        /// <summary>Weg, so viel da ist (erst Taschen, dann getragene Bag). Gibt zurueck, wie viel weg ist.</summary>
        public static int Weg(RioGut g, int n)
        {
            if (n <= 0) return 0;
            int k = Mathf.Min(n, Tasche(g));
            TascheSetzen(g, Tasche(g) - k);
            if (_bag != null && k < n) k += _bag.Weg(g, n - k);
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
            // Mit Figur erst die Animation; das Leben kommt, wenn die Nadel drin ist
            var k = RioKonsum.Spieler;
            if (k != null) return k.Starten(RioGut.Heal, () => HealWirkt(leben));
            HealWirkt(leben);
            return true;
        }

        /// <summary>Die Wirkung eines Heals (Animation Event KonsumWirkung); erst hier ist er verbraucht.</summary>
        internal static void HealWirkt(RioLeben leben)
        {
            if (leben == null || !leben.Lebt || Heals <= 0) return;
            if (Weg(RioGut.Heal, 1) <= 0) return;
            leben.Heilen(Daten.healMenge);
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

        /// <summary>Die Wirkung einer Packung (Animation Event KonsumWirkung, beim Schlucken); erst hier ist sie verbraucht.</summary>
        internal static void PackungWirkt()
        {
            if (Weg(RioGut.Packung, 1) <= 0) return;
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

        // ------------------------------------------------ Duffelbag tragen

        /// <summary>Bag aufheben: ihr Inhalt bleibt in ihr, ihr Platz kommt dazu.</summary>
        public static bool BagAufheben(RioDuffelbag bag)
        {
            if (bag == null || bag == _bag) return false;
            if (_bag != null)
            {
                Melden("Du trägst schon eine Bag – erst ablegen");
                return false;
            }
            _bag = bag;
            bag.Tragen(true);
            GrenzeSetzen();
            Melden("Duffelbag aufgenommen");
            return true;
        }

        /// <summary>
        /// Bag ablegen: sie liegt mit ihrem Inhalt hier. Waffen ueber den
        /// normalen Waffenrad-Slots wandern in sie (die in der Hand zuletzt).
        /// </summary>
        public static RioDuffelbag BagAblegen(Vector3 ort, Quaternion drehung)
        {
            var bag = _bag;
            if (bag == null) return null;

            var inv = RioWaffenInventar.Spieler;
            if (inv != null)
            {
                _liste.Clear();
                inv.Sammeln(_liste);
                // Nur so viele, wie die Bag fasst (der Dev-Startsatz liegt ueber dem Limit)
                int zuviel = Mathf.Min(_liste.Count - Daten.waffenSlots, BagWaffenPlatz - bag.waffen.Count);
                // Erst die anderen (von hinten), die in der Hand nur, wenn es nicht anders geht
                var hand = inv.Aktuell;
                for (int i = _liste.Count - 1; i >= 0 && zuviel > 0; i--)
                {
                    var e = _liste[i];
                    if (e == hand) continue;
                    bag.waffen.Add(RioDuffelbag.Waffe.Aus(e));
                    inv.Entfernen(e);
                    zuviel--;
                }
                if (zuviel > 0 && hand != null && _liste.Contains(hand))
                {
                    bag.waffen.Add(RioDuffelbag.Waffe.Aus(hand));
                    inv.Entfernen(hand);
                }
                _liste.Clear();
            }

            _bag = null;
            GrenzeSetzen();
            bag.Tragen(false);
            bag.transform.SetPositionAndRotation(ort, drehung);
            Melden("Duffelbag abgelegt");
            return bag;
        }

        // ------------------------------------------------ Bag-Fenster: Nehmen und Reinlegen

        /// <summary>Ob die Bag die getragene ist.</summary>
        public static bool Getragen(RioDuffelbag bag) => bag != null && bag == _bag;

        /// <summary>
        /// Aus der Bag zum Spieler. Getragen: in die Taschen. Liegend: in
        /// Taschen und getragene Bag. Gibt zurueck, wie viel kam.
        /// </summary>
        public static int AusBag(RioDuffelbag bag, RioGut g, int n = 1)
        {
            if (bag == null) return 0;
            n = Mathf.Min(n, bag.Anzahl(g));
            if (n <= 0) return 0;
            int k;
            if (Getragen(bag))
            {
                k = Mathf.Min(n, Mathf.Max(0, NormalMax(g) - Tasche(g)));
                bag.Weg(g, k);
                TascheSetzen(g, Tasche(g) + k);
            }
            else
            {
                // Erst abziehen, dann buchen: nie doppelt
                bag.Weg(g, n);
                k = Dazu(g, n);
                if (k < n) bag.Dazu(g, n - k, int.MaxValue);
            }
            if (k <= 0) Melden(Name(g) + ": kein Platz mehr");
            return k;
        }

        /// <summary>
        /// Vom Spieler in die Bag. Getragen: aus den Taschen. Liegend: erst
        /// aus den Taschen, dann aus der getragenen Bag. Gibt zurueck, wie viel kam.
        /// </summary>
        public static int InBag(RioDuffelbag bag, RioGut g, int n = 1)
        {
            if (bag == null || n <= 0) return 0;
            int platz = Mathf.Max(0, BagPlatz(g) - bag.Anzahl(g));
            int k;
            if (Getragen(bag))
            {
                k = Mathf.Min(n, Mathf.Min(platz, Tasche(g)));
                TascheSetzen(g, Tasche(g) - k);
            }
            else k = Weg(g, Mathf.Min(n, platz));
            bag.Dazu(g, k, int.MaxValue);
            if (k <= 0) Melden(platz <= 0 ? "Bag voll (" + Name(g) + ")" : "Keine " + Name(g) + " dabei");
            return k;
        }

        /// <summary>Eine Waffe aus dem Waffenrad in die Bag (die Faust nicht).</summary>
        public static bool WaffeInBag(RioDuffelbag bag, RioWaffenInventar.Eintrag e)
        {
            var inv = RioWaffenInventar.Spieler;
            if (bag == null || inv == null || e == null || e == inv.Faust || e.daten == null) return false;
            if (bag.waffen.Count >= BagWaffenPlatz)
            {
                Melden("Bag voll (Waffen)");
                return false;
            }
            if (!inv.Entfernen(e)) return false;
            bag.waffen.Add(RioDuffelbag.Waffe.Aus(e));
            GrenzeSetzen();
            Melden(e.daten.anzeigeName + " in der Bag");
            return true;
        }

        /// <summary>Eine Waffe aus der Bag ins Waffenrad, wenn ein Slot frei ist und man sie nicht schon hat.</summary>
        public static bool WaffeAusBag(RioDuffelbag bag, int index)
        {
            var inv = RioWaffenInventar.Spieler;
            if (bag == null || inv == null || index < 0 || index >= bag.waffen.Count) return false;
            var w = bag.waffen[index];
            if (w == null || w.daten == null)
            {
                bag.waffen.RemoveAt(index);
                return false;
            }
            _liste.Clear();
            inv.Sammeln(_liste);
            bool schon = false;
            foreach (var e in _liste) if (e.daten == w.daten) schon = true;
            int anzahl = _liste.Count;
            _liste.Clear();
            if (schon)
            {
                Melden(w.daten.anzeigeName + " ist schon im Waffenrad");
                return false;
            }
            // Aus der getragenen Bag: ihr Platz wird dabei frei, die Grenze waechst mit
            int grenze = Getragen(bag) ? WaffenSlots + 1 : WaffenSlots;
            if (anzahl >= grenze)
            {
                Melden("Waffenrad voll");
                return false;
            }
            bag.waffen.RemoveAt(index);
            GrenzeSetzen();
            inv.Hinzufuegen(w.daten, w.magazin < 0 ? w.daten.magazin : w.magazin, w.reserve, true);
            Melden(w.daten.anzeigeName + " ins Waffenrad");
            return true;
        }

        public static string Name(RioGut g) => g == RioGut.Heal ? "Heals" : g == RioGut.Packung ? "Drogen" : "Bricks";

        static void GrenzeSetzen()
        {
            var inv = RioWaffenInventar.Spieler;
            if (inv != null) inv.Grenze = WaffenSlots;
        }

        // ------------------------------------------------ Tod

        /// <summary>
        /// Gestorben: Packungen, Bricks und Bargeld weg, Heals bleiben - auch
        /// in der getragenen Bag. Basic-Waffen weg, Premium-Waffen an die Gang.
        /// </summary>
        public static void Tod()
        {
            _packungen = 0;
            _bricks = 0;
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
            if (_bag != null)
            {
                _bag.packungen = 0;
                _bag.bricks = 0;
                foreach (var w in _bag.waffen)
                    if (w != null && w.daten != null && w.daten.stufe == RioWaffenStufe.Premium)
                    {
                        RioGang.Abgeben(w.daten);
                        gang++;
                    }
                _bag.waffen.Clear();
                GrenzeSetzen();
            }
            Melden(gang > 0
                ? "Tot: Drogen, Bargeld und Waffen weg. " + gang + " Premium-Waffe(n) bei der Gang."
                : "Tot: Drogen, Bargeld und Waffen weg.");
        }

        internal static void Melden(string text) => Meldung?.Invoke(text);
    }
}
