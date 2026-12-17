using System.Collections.Generic;
using System.Text;
using Rio.Inventar;
using Rio.Kampf;
using Rio.Ui;
using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Armas (Online-Waffenshop): Reiter Pistolen, SMGs, Gewehre, Munition,
    /// Westen. Bessere Ware ist erst ab einem Gang-Rang frei
    /// (<see cref="RioRang"/>, rangNoetig am Artikel). Geliefert wird
    /// direkt ins Inventar - die einfachste Variante: Waffen ins Waffenrad
    /// (<see cref="RioWaffenInventar"/>, mit Reserve), Munition in die
    /// Reserve aller Waffen der Klasse, Westen in die Ruestung (RioLeben).
    /// </summary>
    public class RioAppArmas : RioShopApp
    {
        protected override bool Einmalig => false;

        public override string Unterzeile =>
            "Your rank: " + RioRang.Name + " · Delivered straight to your inventory";

        /// <summary>
        /// Premium-Ware (Rang 3+) bleibt unsichtbar, bis man hoechstens einen Rang darunter ist;
        /// der naechste Rang erscheint gesperrt als Vorgeschmack.
        /// </summary>
        const int PremiumAb = 3;

        static bool Sichtbar(RioShopArtikel a) => a.rangNoetig < PremiumAb || a.rangNoetig <= RioRang.Stufe + 1;

        protected override void ArtikelIm(int reiter, List<RioShopArtikel> ziel)
        {
            base.ArtikelIm(reiter, ziel);
            ziel.RemoveAll(a => !Sichtbar(a));
        }

        // armas.sub (Submundo): eigene Produktbilder statt der braunen Platzhalter
        protected override Sprite KartenBild(RioShopArtikel a) => null;
        protected override bool Platzhalter(RioShopArtikel a) => false;

        protected override void DetailBild(RioShopArtikel a, out Sprite bild, out bool platzhalter)
        {
            bild = null;
            platzhalter = false;
        }

        protected override Component BildZusatz(RectTransform rahmen, bool gross)
        {
            var bild = RioUi.Kind("Produktbild", rahmen).gameObject.AddComponent<RioPanorama>();
            bild.raycastTarget = false;
            bild.motif = RioPanorama.Motif.Product;
            RioUi.Strecken(bild.rectTransform);
            bild.transform.SetSiblingIndex(1);
            return bild;
        }

        protected override void BildZusatzFuellen(Component zusatz, RioShopArtikel a, bool gross)
        {
            if (zusatz is not RioPanorama bild) return;
            bild.item = a;
            bild.enabled = true;
            bild.SetVerticesDirty();
        }

        protected override string LeerText(int reiter) => "Nothing for your rank yet. Climb higher. Premium gear shows up when you are ready.";

        static RioWaffenInventar Inventar => RioWaffenInventar.Spieler;

        static RioLeben Leben
        {
            get
            {
                var s = RioKampfStatus.Spieler;
                return s != null && s.Wurzel != null ? s.Wurzel.GetComponentInParent<RioLeben>() : null;
            }
        }

        /// <summary>Waffe im Rad? (fuer das Abzeichen)</summary>
        protected override bool Besitzt(RioShopArtikel a)
        {
            if (!(a is RioWaffenArtikel w) || w.art != RioWaffenArtikelArt.Waffe || w.waffe == null) return false;
            return Eintrag(w.waffe) != null;
        }

        static RioWaffenInventar.Eintrag Eintrag(RioWaffenDaten d)
        {
            var inv = Inventar;
            if (inv == null || d == null) return null;
            _liste.Clear();
            inv.Sammeln(_liste);
            foreach (var e in _liste)
                if (e.daten == d) return e;
            return null;
        }

        static readonly List<RioWaffenInventar.Eintrag> _liste = new List<RioWaffenInventar.Eintrag>();

        protected override string KartenZeile(RioShopArtikel a)
        {
            if (!(a is RioWaffenArtikel w)) return base.KartenZeile(a);
            switch (w.art)
            {
                case RioWaffenArtikelArt.Munition: return "+" + w.menge + " rounds · " + KlassenName(w.klasse);
                case RioWaffenArtikelArt.Weste: return "+" + Mathf.RoundToInt(w.ruestung) + " armour";
                default:
                    return w.waffe != null ? "Mag " + w.waffe.magazin + " · +" + w.menge + " spare" : base.KartenZeile(a);
            }
        }

        protected override void Abzeichen(RioShopArtikel a, out string text, out Color farbe)
        {
            if (!Gesperrt(a) && Besitzt(a))
            {
                text = "IN WHEEL";
                farbe = RioHandyFarben.Hex(0x3C7A45);
                return;
            }
            base.Abzeichen(a, out text, out farbe);
        }

        protected override void DetailText(RioShopArtikel a, StringBuilder sb)
        {
            if (!(a is RioWaffenArtikel w))
            {
                base.DetailText(a, sb);
                return;
            }
            RangZeile(a, sb);
            switch (w.art)
            {
                case RioWaffenArtikelArt.Waffe:
                    if (w.waffe != null)
                    {
                        sb.Append("<color=#B4B0BC>Class</color>  ").Append(KlassenName(w.waffe.klasse)).Append('\n');
                        sb.Append("<color=#B4B0BC>Damage</color>  ").Append(Mathf.RoundToInt(w.waffe.schaden)).Append('\n');
                        sb.Append("<color=#B4B0BC>Magazine</color>  ").Append(w.waffe.magazin)
                          .Append("   <color=#B4B0BC>plus</color> ").Append(w.menge).Append(" rounds\n");
                        sb.Append("<color=#B4B0BC>Range</color>  ").Append(Mathf.RoundToInt(w.waffe.reichweite)).Append(" m\n");
                        if (Besitzt(a)) sb.Append("\n<color=#8FD37F>Already in your wheel: buying adds ammo.</color>\n");
                    }
                    break;
                case RioWaffenArtikelArt.Munition:
                    sb.Append("+").Append(w.menge).Append(" rounds for every ").Append(KlassenName(w.klasse)).Append(" in your wheel.\n");
                    if (Inventar == null || Inventar.Anzahl(w.klasse) == 0)
                        sb.Append("<color=#E7896E>You do not own a ").Append(KlassenName(w.klasse)).Append(".</color>\n");
                    break;
                case RioWaffenArtikelArt.Weste:
                    var l = Leben;
                    sb.Append("+").Append(Mathf.RoundToInt(w.ruestung)).Append(" armour");
                    if (l != null) sb.Append("  <color=#B4B0BC>(now ").Append(Mathf.RoundToInt(l.ruestung)).Append(" / ")
                                    .Append(Mathf.RoundToInt(l.ruestungMax)).Append(")</color>");
                    sb.Append('\n');
                    break;
            }
            if (!string.IsNullOrEmpty(Copy(a))) sb.Append('\n').Append(Copy(a)).Append('\n');
            sb.Append("\n<color=#9C97A6>Delivered to your inventory at once. Pay with cash or crypto.</color>");
        }

        protected override bool KannKaufen(RioShopArtikel a, out string grund)
        {
            grund = null;
            if (!(a is RioWaffenArtikel w)) return true;
            switch (w.art)
            {
                case RioWaffenArtikelArt.Waffe:
                    if (Inventar == null || w.waffe == null)
                    {
                        grund = "Cannot deliver: no weapon wheel.";
                        return false;
                    }
                    if (Eintrag(w.waffe) == null && Inventar.Voll)
                    {
                        grund = "Weapon wheel full. Drop a weapon first.";
                        return false;
                    }
                    return true;
                case RioWaffenArtikelArt.Munition:
                    if (Inventar == null || Inventar.Anzahl(w.klasse) == 0)
                    {
                        grund = "You do not own a " + KlassenName(w.klasse) + " for this ammo.";
                        return false;
                    }
                    return true;
                case RioWaffenArtikelArt.Weste:
                    var l = Leben;
                    if (l == null)
                    {
                        grund = "Cannot deliver right now.";
                        return false;
                    }
                    if (l.ruestung >= l.ruestungMax - 0.5f)
                    {
                        grund = "Your armour is already full.";
                        return false;
                    }
                    return true;
            }
            return true;
        }

        protected override void Liefern(RioShopArtikel a)
        {
            if (!(a is RioWaffenArtikel w)) return;
            switch (w.art)
            {
                case RioWaffenArtikelArt.Waffe:
                    Inventar?.Hinzufuegen(w.waffe, w.waffe.magazin, w.menge);
                    break;
                case RioWaffenArtikelArt.Munition:
                    var inv = Inventar;
                    if (inv == null) return;
                    _liste.Clear();
                    inv.Sammeln(_liste);
                    // Ueber Hinzufuegen: hat man die Waffe schon, kommt nur Reserve dazu,
                    // und die Waffe in der Hand erfaehrt es (Gewechselt)
                    foreach (var e in _liste)
                        if (e.daten != null && e.daten.klasse == w.klasse) inv.Hinzufuegen(e.daten, 0, w.menge);
                    break;
                case RioWaffenArtikelArt.Weste:
                    var l = Leben;
                    if (l != null) l.ruestung = Mathf.Min(l.ruestungMax, l.ruestung + w.ruestung);
                    break;
            }
        }

        protected override string KaufText(RioShopArtikel a) =>
            "Buy " + Label(a) + " for " + RioGeld.Text(a.preis) + "?\nDelivered straight to your inventory.";

        protected override string GekauftMeldung(RioShopArtikel a)
        {
            if (a is RioWaffenArtikel w)
            {
                if (w.art == RioWaffenArtikelArt.Waffe) return "In your wheel: " + Label(a);
                if (w.art == RioWaffenArtikelArt.Weste) return "Vest on: armour refilled.";
                return "Ammo loaded: +" + w.menge + " rounds.";
            }
            return base.GekauftMeldung(a);
        }

        public static string KlassenName(RioWaffenKlasse k)
        {
            switch (k)
            {
                case RioWaffenKlasse.Pistole: return "pistol";
                case RioWaffenKlasse.SMG: return "SMG";
                case RioWaffenKlasse.Gewehr: return "rifle";
                case RioWaffenKlasse.Schrotflinte: return "shotgun";
                case RioWaffenKlasse.Scharfschuetze: return "sniper rifle";
                case RioWaffenKlasse.Schwer: return "heavy weapon";
                case RioWaffenKlasse.Wurfwaffe: return "throwable";
                default: return k.ToString();
            }
        }
    }
}
