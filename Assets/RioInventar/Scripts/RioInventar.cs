using System;
using System.Collections.Generic;
using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// Was der Spieler bei sich haben kann. Packung = Pillen; Chick und
    /// Zigarre sind die zwei anderen Drogen. Die Reihenfolge der Werte nicht
    /// aendern (gespeicherte Zahlen haengen daran), neue nur hinten an.
    /// </summary>
    public enum RioGut { Heal, Packung, Brick, Chick, Zigarre }

    /// <summary>
    /// Was der Spieler bei sich hat: Heals, Drogen (Pillen, Chick, Zigarre),
    /// Bricks und Bargeld. Die Spielregel sind feste Limits je Gut
    /// (RioInventarDaten); das Gewicht wird nur angezeigt. Die Waffen
    /// stehen im RioWaffenInventar, dessen Grenze (Waffenrad-Slots) hier
    /// gesetzt wird.
    ///
    /// Taschen und Duffelbag sind getrennt: die Taschen fassen die normalen
    /// Limits, eine Bag ihren eigenen Platz (Limit mit Bag minus Taschen,
    /// z. B. Bricks 10 - 3 = 7). Ihr Inhalt steht in der Bag selbst
    /// (RioDuffelbag) und bleibt dort - beim Tragen, Ablegen und
    /// Wiederaufheben. Getragen zaehlt er zu Anzahl und Max; Dazu fuellt
    /// erst die Taschen, dann die Bag, Weg nimmt erst aus den Taschen.
    ///
    /// Grundregel: Items bewegen sich nur durch eine bewusste Aktion des
    /// Spielers. Oeffnen, Aufheben und Ablegen der Bag buchen nichts um;
    /// Waffen im Waffenrad bleiben dort, bis der Spieler sie selbst in die
    /// Bag legt. Die Bag fasst Waffen nur als Lager (BagWaffenPlatz), das
    /// Waffenrad hat immer gleich viele Slots.
    ///
    /// Aufheben und Ablegen laufen mit Animation (RioKonsum, Ebene Konsum):
    /// die Bag wechselt im Moment des Greifens auf den Ruecken bzw. auf den
    /// Boden. Ohne Figur passiert es sofort.
    ///
    /// Tod: Drogen, Bricks und Bargeld weg, Heals bleiben (auch in der
    /// getragenen Bag). Basic-Waffen weg, Premium-Waffen an die Gang.
    ///
    /// Vorerst ohne Speichern; Startwerte aus RioInventarDaten.
    /// </summary>
    public static class RioInventar
    {
        /// <summary>Alle Gueter in der Reihenfolge fuer Anzeigen (Heal, Drogen, Brick).</summary>
        public static readonly RioGut[] Gueter = { RioGut.Heal, RioGut.Packung, RioGut.Chick, RioGut.Zigarre, RioGut.Brick };

        /// <summary>Gesamt: Taschen und getragene Bag.</summary>
        public static int Heals => Anzahl(RioGut.Heal);
        public static int Packungen => Anzahl(RioGut.Packung);
        public static int Bricks => Anzahl(RioGut.Brick);
        public static int Bargeld { get; private set; }

        /// <summary>Traegt eine Duffelbag.</summary>
        public static bool HatBag => _bag != null;

        /// <summary>Die getragene Bag (auf dem Ruecken), sonst null.</summary>
        public static RioDuffelbag GetrageneBag => _bag;

        /// <summary>Kurzer Text fuer den Spieler (die Hinweise zeigen ihn): Text, true = Warnung (ging nicht).</summary>
        public static event Action<string, bool> Meldung;

        /// <summary>Ein Gut kam zum Spieler (Aufheben, aus Bag oder Lager): Gut, Menge.</summary>
        public static event Action<RioGut, int> Bekommen;

        /// <summary>Ein Gut ging in eine Bag oder ein Lager: Gut, Menge.</summary>
        public static event Action<RioGut, int> Abgegeben;

        /// <summary>Eine Waffe wanderte: Daten, true = in die Bag, false = ins Waffenrad.</summary>
        public static event Action<RioWaffenDaten, bool> WaffeBewegt;

        /// <summary>Bargeld dazu (positiv) oder weg (negativ).</summary>
        public static event Action<int> BargeldGeaendert;

        static bool _gestartet;
        static float _rauschBis = -1f, _rauschDauer = 1f;
        static readonly int[] _tasche = new int[5];   // nur die Taschen, je Gut
        static RioDuffelbag _bag;                      // die getragene Bag
        static readonly List<RioWaffenInventar.Eintrag> _liste = new List<RioWaffenInventar.Eintrag>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _gestartet = false;
            Array.Clear(_tasche, 0, _tasche.Length);
            Bargeld = 0;
            _bag = null;
            _rauschBis = -1f;
            Meldung = null;
            Bekommen = null;
            Abgegeben = null;
            WaffeBewegt = null;
            BargeldGeaendert = null;
        }

        static RioInventarDaten Daten => RioInventarDaten.Da;

        /// <summary>Einmal beim Spielstart: Startwerte.</summary>
        public static void Starten()
        {
            if (_gestartet) return;
            _gestartet = true;
            foreach (var g in Gueter) _tasche[(int)g] = Mathf.Clamp(Daten.Von(g).start, 0, NormalMax(g));
            Bargeld = Mathf.Max(0, Daten.startBargeld);
        }

        // ------------------------------------------------ Namen und Werte

        public static RioInventarDaten.Ware Ware(RioGut g) => Daten.Von(g);
        public static string Name(RioGut g) => Daten.Von(g).mehrzahl;
        public static string Einzahl(RioGut g) => Daten.Von(g).name;
        public static bool IstDroge(RioGut g) => g == RioGut.Packung || g == RioGut.Chick || g == RioGut.Zigarre;
        public static bool Benutzbar(RioGut g) => g != RioGut.Brick;

        // ------------------------------------------------ Limits

        /// <summary>Gesamt: Taschen und getragene Bag.</summary>
        public static int Anzahl(RioGut g) => Tasche(g) + (_bag != null ? _bag.Anzahl(g) : 0);

        /// <summary>Nur die Taschen.</summary>
        public static int Tasche(RioGut g) => _tasche[(int)g];

        /// <summary>Limit jetzt: Taschen plus Platz der getragenen Bag.</summary>
        public static int Max(RioGut g) => NormalMax(g) + (_bag != null ? BagPlatz(g) : 0);

        /// <summary>Was die Taschen fassen.</summary>
        public static int NormalMax(RioGut g) => Mathf.Max(0, Daten.Von(g).tasche);

        /// <summary>Was eine Bag fasst (Limit mit Bag minus Taschen).</summary>
        public static int BagPlatz(RioGut g) => Mathf.Max(0, Daten.Von(g).mitBag - NormalMax(g));

        /// <summary>Waffen, die eine Bag fasst.</summary>
        public static int BagWaffenPlatz => Mathf.Max(0, Daten.bagWaffen);

        /// <summary>Waffenrad-Slots (Waffen ohne Faust); mit und ohne Bag gleich.</summary>
        public static int WaffenSlots => Daten.waffenSlots;

        static void TascheSetzen(RioGut g, int n) => _tasche[(int)g] = Mathf.Max(0, n);

        /// <summary>Dazu, so viel passt (erst Taschen, dann getragene Bag). Gibt zurueck, wie viel genommen wurde.</summary>
        public static int Dazu(RioGut g, int n)
        {
            if (n <= 0) return 0;
            int k = Mathf.Min(n, Mathf.Max(0, NormalMax(g) - Tasche(g)));
            TascheSetzen(g, Tasche(g) + k);
            if (_bag != null && k < n) k += _bag.Dazu(g, n - k, BagPlatz(g));
            return k;
        }

        /// <summary>Etwas aufgehoben (Beute, Lager): dazu und als Hinweis zeigen.</summary>
        public static int Aufnehmen(RioGut g, int n)
        {
            int k = Dazu(g, n);
            if (k > 0) Bekommen?.Invoke(g, k);
            else if (n > 0) Warnen(Name(g) + ": kein Platz mehr");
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

        /// <summary>Etwas abgegeben (Lager): weg und als Hinweis zeigen.</summary>
        public static int Abgeben(RioGut g, int n)
        {
            int k = Weg(g, n);
            if (k > 0) Abgegeben?.Invoke(g, k);
            return k;
        }

        public static void BargeldDazu(int betrag)
        {
            int vorher = Bargeld;
            Bargeld = Mathf.Max(0, Bargeld + betrag);
            if (Bargeld != vorher) BargeldGeaendert?.Invoke(Bargeld - vorher);
        }

        // ------------------------------------------------ Gewicht (nur Anzeige)

        /// <summary>Gewicht einer Waffe nach Klasse (kg).</summary>
        public static float Gewicht(RioWaffenDaten d)
        {
            if (d == null) return 0f;
            switch (d.klasse)
            {
                case RioWaffenKlasse.Nahkampf:
                case RioWaffenKlasse.Wurfwaffe: return Daten.gewichtNahkampf;
                case RioWaffenKlasse.Pistole: return Daten.gewichtPistole;
                case RioWaffenKlasse.SMG:
                case RioWaffenKlasse.Gewehr:
                case RioWaffenKlasse.Schrotflinte: return Daten.gewichtMittel;
                default: return Daten.gewichtSchwer;
            }
        }

        /// <summary>Was der Spieler selbst traegt: Taschen und Waffenrad (kg).</summary>
        public static float GewichtSpieler()
        {
            float kg = 0f;
            foreach (var g in Gueter) kg += Tasche(g) * Daten.Von(g).gewicht;
            var inv = RioWaffenInventar.Spieler;
            if (inv != null)
            {
                _liste.Clear();
                inv.Sammeln(_liste);
                foreach (var e in _liste) kg += Gewicht(e.daten);
                _liste.Clear();
            }
            return kg;
        }

        /// <summary>So viel wie volle Taschen und ein volles Waffenrad mittelschwerer Waffen (kg).</summary>
        public static float GewichtSpielerMax()
        {
            float kg = 0f;
            foreach (var g in Gueter) kg += NormalMax(g) * Daten.Von(g).gewicht;
            return kg + WaffenSlots * Daten.gewichtMittel;
        }

        /// <summary>Inhalt einer Bag (kg).</summary>
        public static float GewichtBag(RioDuffelbag bag)
        {
            if (bag == null) return 0f;
            float kg = 0f;
            foreach (var g in Gueter) kg += bag.Anzahl(g) * Daten.Von(g).gewicht;
            foreach (var w in bag.waffen) kg += Gewicht(w?.daten);
            return kg;
        }

        /// <summary>Eine volle Bag (kg).</summary>
        public static float GewichtBagMax()
        {
            float kg = 0f;
            foreach (var g in Gueter) kg += BagPlatz(g) * Daten.Von(g).gewicht;
            return kg + BagWaffenPlatz * Daten.gewichtMittel;
        }

        // ------------------------------------------------ Benutzen

        /// <summary>Ruhige Hand: Faktor fuers Zielwackeln, waehrend eine Droge wirkt (sonst 1).</summary>
        public static float RuhigeHand => Time.time < _rauschBis ? Daten.ruhigeHand : 1f;

        /// <summary>Wie lange die Droge noch wirkt, 0 bis 1.</summary>
        public static float RauschAnteil =>
            Time.time < _rauschBis ? (_rauschBis - Time.time) / Mathf.Max(0.1f, _rauschDauer) : 0f;

        /// <summary>Heal oder Droge benutzen (Brick nicht).</summary>
        public static bool Benutzen(RioGut g, RioLeben leben)
        {
            if (g == RioGut.Heal) return Heilen(leben);
            if (IstDroge(g)) return Konsumieren(g);
            return false;
        }

        /// <summary>Ein Heal: Lebenspunkte dazu (nicht bei vollem Leben).</summary>
        public static bool Heilen(RioLeben leben)
        {
            if (leben == null || !leben.Lebt) return false;
            if (Heals <= 0)
            {
                Warnen("Keine Heals");
                return false;
            }
            if (leben.Leben >= leben.lebenMax)
            {
                Warnen("Leben ist voll");
                return false;
            }
            // Mit Figur erst die Animation; das Leben kommt, wenn die Nadel drin ist
            var k = RioKonsum.Spieler;
            if (k != null) return k.Benutzen(RioGut.Heal, () => HealWirkt(leben));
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

        /// <summary>Eine Droge konsumieren (Pillen, Chick, Zigarre): ruhige Hand.</summary>
        public static bool Konsumieren(RioGut g = RioGut.Packung)
        {
            if (!IstDroge(g)) return false;
            if (Anzahl(g) <= 0)
            {
                Warnen("Keine " + Name(g));
                return false;
            }
            var k = RioKonsum.Spieler;
            if (k != null) return k.Benutzen(g, () => DrogeWirkt(g));
            DrogeWirkt(g);
            return true;
        }

        /// <summary>Die Wirkung einer Droge (Animation Event KonsumWirkung); erst hier ist sie verbraucht.</summary>
        internal static void DrogeWirkt(RioGut g)
        {
            if (Weg(g, 1) <= 0) return;
            float dauer = Mathf.Max(1f, Daten.Von(g).wirkDauer);
            // Laeuft schon eine, verlaengert sich die Zeit
            float ab = Mathf.Max(Time.time, _rauschBis);
            _rauschBis = ab + dauer;
            _rauschDauer = _rauschBis - Time.time;
            Melden("Ruhige Hand · " + Mathf.RoundToInt(_rauschBis - Time.time) + " s");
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

        /// <summary>
        /// Bag aufheben: kurz buecken, im Moment des Greifens auf den
        /// Ruecken. Ihr Inhalt bleibt in ihr, ihr Platz kommt dazu.
        /// </summary>
        public static bool BagAufheben(RioDuffelbag bag)
        {
            if (bag == null || bag == _bag || bag.Getragen) return false;
            if (_bag != null)
            {
                Warnen("Du trägst schon eine Bag – erst ablegen");
                return false;
            }
            var k = RioKonsum.Spieler;
            if (k != null) return k.Aktion(RioAktion.Aufheben, () => BagNehmen(bag));
            BagNehmen(bag);
            return true;
        }

        /// <summary>Die Bag jetzt auf den Ruecken (im Moment des Greifens).</summary>
        static void BagNehmen(RioDuffelbag bag)
        {
            if (bag == null || _bag != null || bag.Getragen) return;
            _bag = bag;
            bag.Tragen(Ruecken(), true);
            GrenzeSetzen();
            Melden("Duffelbag aufgenommen");
        }

        /// <summary>
        /// Bag ablegen: kurz buecken, im Moment des Greifens vor die Fuesse
        /// auf den Boden. Der Inhalt bleibt in ihr; Waffen bleiben im Rad.
        /// </summary>
        public static bool BagAblegen()
        {
            if (_bag == null) return false;
            var k = RioKonsum.Spieler;
            if (k != null) return k.Aktion(RioAktion.Ablegen, () => BagHinlegen());
            BagHinlegen();
            return true;
        }

        /// <summary>Bag sofort an diesen Ort legen (ohne Animation; Tod, Tests, Dev).</summary>
        public static RioDuffelbag BagAblegen(Vector3 ort, Quaternion drehung)
        {
            var bag = _bag;
            if (bag == null) return null;
            _bag = null;
            GrenzeSetzen();
            bag.Ablegen(ort, drehung);
            Melden("Duffelbag abgelegt");
            return bag;
        }

        /// <summary>Vor die Fuesse des Spielers, auf den Boden darunter.</summary>
        static void BagHinlegen()
        {
            var w = RioKampfStatus.Spieler?.Wurzel;
            if (w == null || _bag == null) return;
            Vector3 vor = w.forward;
            vor.y = 0f;
            if (vor.sqrMagnitude < 0.01f) vor = Vector3.forward;
            vor.Normalize();
            var ort = RioDuffelbag.Boden(w.position + vor * 0.75f, w);
            // Quer vor die Fuesse, die Griffe zum Spieler
            BagAblegen(ort, Quaternion.LookRotation(vor, Vector3.up));
        }

        /// <summary>Der Knochen, an dem die Bag haengt (Brust bzw. Ruecken).</summary>
        static Transform Ruecken()
        {
            var k = RioKonsum.Spieler;
            var anim = k != null ? k.GetComponent<Animator>() : null;
            if (anim == null || !anim.isHuman) return RioKampfStatus.Spieler?.Wurzel;
            return anim.GetBoneTransform(HumanBodyBones.UpperChest)
                ?? anim.GetBoneTransform(HumanBodyBones.Chest)
                ?? anim.GetBoneTransform(HumanBodyBones.Spine);
        }

        // ------------------------------------------------ Bag-Fenster: Nehmen und Reinlegen

        /// <summary>Ob die Bag die getragene ist.</summary>
        public static bool Getragen(RioDuffelbag bag) => bag != null && bag == _bag;

        /// <summary>Wie viel von g gerade aus der Bag zum Spieler passt.</summary>
        public static int PasstAusBag(RioDuffelbag bag, RioGut g)
        {
            if (bag == null) return 0;
            int frei = Getragen(bag) ? NormalMax(g) - Tasche(g) : Max(g) - Anzahl(g);
            return Mathf.Clamp(Mathf.Min(bag.Anzahl(g), frei), 0, int.MaxValue);
        }

        /// <summary>Wie viel von g gerade vom Spieler in die Bag passt.</summary>
        public static int PasstInBag(RioDuffelbag bag, RioGut g)
        {
            if (bag == null) return 0;
            int platz = Mathf.Max(0, BagPlatz(g) - bag.Anzahl(g));
            int da = Getragen(bag) ? Tasche(g) : Anzahl(g);
            return Mathf.Min(platz, da);
        }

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
            if (k <= 0) Warnen(Name(g) + ": kein Platz mehr");
            else Bekommen?.Invoke(g, k);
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
            if (k <= 0) Warnen(platz <= 0 ? "Bag voll (" + Name(g) + ")" : "Keine " + Name(g) + " dabei");
            else Abgegeben?.Invoke(g, k);
            return k;
        }

        /// <summary>Eine Waffe aus dem Waffenrad in die Bag (die Faust nicht).</summary>
        public static bool WaffeInBag(RioDuffelbag bag, RioWaffenInventar.Eintrag e)
        {
            var inv = RioWaffenInventar.Spieler;
            if (bag == null || inv == null || e == null || e == inv.Faust || e.daten == null) return false;
            if (bag.waffen.Count >= BagWaffenPlatz)
            {
                Warnen("Bag voll (Waffen)");
                return false;
            }
            if (!inv.Entfernen(e)) return false;
            bag.waffen.Add(RioDuffelbag.Waffe.Aus(e));
            GrenzeSetzen();
            WaffeBewegt?.Invoke(e.daten, true);
            return true;
        }

        /// <summary>
        /// Die Waffe in der Hand in diese Bag: kurze Geste, im Moment des
        /// Loslassens ist sie drin (Kontext-Knopf "In Tasche legen").
        /// </summary>
        public static bool HandInBag(RioDuffelbag bag)
        {
            var inv = RioWaffenInventar.Spieler;
            var e = inv?.Aktuell;
            if (bag == null || inv == null || e == null || e == inv.Faust) return false;
            if (bag.waffen.Count >= BagWaffenPlatz)
            {
                Warnen("Bag voll (Waffen)");
                return false;
            }
            var k = RioKonsum.Spieler;
            if (k != null) return k.Aktion(RioAktion.Reinlegen, () => WaffeInBag(bag, e));
            return WaffeInBag(bag, e);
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
                Warnen(w.daten.anzeigeName + " ist schon im Waffenrad");
                return false;
            }
            if (anzahl >= WaffenSlots)
            {
                Warnen("Waffenrad voll");
                return false;
            }
            bag.waffen.RemoveAt(index);
            inv.Hinzufuegen(w.daten, w.magazin < 0 ? w.daten.magazin : w.magazin, w.reserve, true);
            GrenzeSetzen();
            WaffeBewegt?.Invoke(w.daten, false);
            return true;
        }

        static void GrenzeSetzen()
        {
            var inv = RioWaffenInventar.Spieler;
            if (inv != null) inv.Grenze = WaffenSlots;
        }

        // ------------------------------------------------ Tod

        /// <summary>
        /// Gestorben: Drogen, Bricks und Bargeld weg, Heals bleiben - auch
        /// in der getragenen Bag. Basic-Waffen weg, Premium-Waffen an die Gang.
        /// </summary>
        public static void Tod()
        {
            foreach (var g in Gueter)
                if (g != RioGut.Heal) TascheSetzen(g, 0);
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
                foreach (var g in Gueter)
                    if (g != RioGut.Heal) _bag.Weg(g, _bag.Anzahl(g));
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

        /// <summary>Hinweis: etwas hat geklappt oder wirkt gerade.</summary>
        internal static void Melden(string text) => Meldung?.Invoke(text, false);

        /// <summary>Warnung: etwas ging nicht (kein Platz, keine mehr, abgebrochen).</summary>
        internal static void Warnen(string text) => Meldung?.Invoke(text, true);
    }
}
