using System.Collections.Generic;
using System.Text;
using Rio.Inventar;
using Rio.Kampf;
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
            "Dein Rang: " + RioRang.Name + " · Lieferung direkt ins Inventar";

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
                case RioWaffenArtikelArt.Munition: return "+" + w.menge + " Schuss · " + KlassenName(w.klasse);
                case RioWaffenArtikelArt.Weste: return "+" + Mathf.RoundToInt(w.ruestung) + " Rüstung";
                default:
                    return w.waffe != null ? "Magazin " + w.waffe.magazin + " · +" + w.menge + " Reserve" : base.KartenZeile(a);
            }
        }

        protected override void Abzeichen(RioShopArtikel a, out string text, out Color farbe)
        {
            if (!Gesperrt(a) && Besitzt(a))
            {
                text = "IM RAD";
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
                        sb.Append("<color=#D8C3A0>Klasse</color>  ").Append(KlassenName(w.waffe.klasse)).Append('\n');
                        sb.Append("<color=#D8C3A0>Schaden</color>  ").Append(Mathf.RoundToInt(w.waffe.schaden)).Append('\n');
                        sb.Append("<color=#D8C3A0>Magazin</color>  ").Append(w.waffe.magazin)
                          .Append("   <color=#D8C3A0>dazu</color> ").Append(w.menge).Append(" Schuss\n");
                        sb.Append("<color=#D8C3A0>Reichweite</color>  ").Append(Mathf.RoundToInt(w.waffe.reichweite)).Append(" m\n");
                        if (Besitzt(a)) sb.Append("\n<color=#8FD37F>Schon im Waffenrad: der Kauf bringt Munition.</color>\n");
                    }
                    break;
                case RioWaffenArtikelArt.Munition:
                    sb.Append("+").Append(w.menge).Append(" Schuss für jede ").Append(KlassenName(w.klasse)).Append(" im Waffenrad.\n");
                    if (Inventar == null || Inventar.Anzahl(w.klasse) == 0)
                        sb.Append("<color=#E7896E>Du hast keine ").Append(KlassenName(w.klasse)).Append(".</color>\n");
                    break;
                case RioWaffenArtikelArt.Weste:
                    var l = Leben;
                    sb.Append("+").Append(Mathf.RoundToInt(w.ruestung)).Append(" Rüstung");
                    if (l != null) sb.Append("  <color=#D8C3A0>(jetzt ").Append(Mathf.RoundToInt(l.ruestung)).Append(" / ")
                                    .Append(Mathf.RoundToInt(l.ruestungMax)).Append(")</color>");
                    sb.Append('\n');
                    break;
            }
            if (!string.IsNullOrEmpty(a.beschreibung)) sb.Append('\n').Append(a.beschreibung).Append('\n');
            sb.Append("\n<color=#A89A82>Lieferung sofort ins Inventar.</color>");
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
                        grund = "Lieferung nicht möglich: kein Waffenrad.";
                        return false;
                    }
                    if (Eintrag(w.waffe) == null && Inventar.Voll)
                    {
                        grund = "Waffenrad voll. Erst eine Waffe ablegen.";
                        return false;
                    }
                    return true;
                case RioWaffenArtikelArt.Munition:
                    if (Inventar == null || Inventar.Anzahl(w.klasse) == 0)
                    {
                        grund = "Du hast keine " + KlassenName(w.klasse) + " für diese Munition.";
                        return false;
                    }
                    return true;
                case RioWaffenArtikelArt.Weste:
                    var l = Leben;
                    if (l == null)
                    {
                        grund = "Lieferung nicht möglich.";
                        return false;
                    }
                    if (l.ruestung >= l.ruestungMax - 0.5f)
                    {
                        grund = "Deine Rüstung ist schon voll.";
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
            a.anzeigeName + " für " + RioGeld.Text(a.preis) + " kaufen?\nLieferung direkt ins Inventar.";

        protected override string GekauftMeldung(RioShopArtikel a)
        {
            if (a is RioWaffenArtikel w)
            {
                if (w.art == RioWaffenArtikelArt.Waffe) return "Im Waffenrad: " + a.anzeigeName;
                if (w.art == RioWaffenArtikelArt.Weste) return "Weste an: Rüstung aufgefüllt.";
                return "Munition geladen: +" + w.menge + " Schuss.";
            }
            return base.GekauftMeldung(a);
        }

        public static string KlassenName(RioWaffenKlasse k)
        {
            switch (k)
            {
                case RioWaffenKlasse.Pistole: return "Pistole";
                case RioWaffenKlasse.SMG: return "Maschinenpistole";
                case RioWaffenKlasse.Gewehr: return "Gewehr";
                case RioWaffenKlasse.Schrotflinte: return "Schrotflinte";
                case RioWaffenKlasse.Scharfschuetze: return "Scharfschützengewehr";
                case RioWaffenKlasse.Schwer: return "Schwere Waffe";
                case RioWaffenKlasse.Wurfwaffe: return "Wurfwaffe";
                default: return k.ToString();
            }
        }
    }
}
