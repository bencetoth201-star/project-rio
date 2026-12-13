using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Hehler-App: zeigt, was der Spieler verkaufen kann (Reiter Beute,
    /// Drogen, Wertsachen) mit dem Preis, den der Hehler gerade zahlt -
    /// der schwankt mit Viertel, Tageszeit und Regen (<see cref="RioHehler"/>).
    /// Verkaufen: eins oder alle sofort (Geld aufs Konto) oder als Uebergabe
    /// am Treffpunkt mit Aufschlag (Marker auf der Karte).
    /// </summary>
    public class RioAppHehler : RioShopApp
    {
        string _unter = "";
        int _unterMinute = -1;

        RioHehlerKatalog Hk => katalog as RioHehlerKatalog;

        public override void Hintergrund() => RioHehler.Einrichten(Hk);

        protected override void Bauen() => RioHehler.Einrichten(Hk);

        public override string Unterzeile
        {
            get
            {
                // Nur jede Spielminute neu (Viertel, Tageszeit, Regen)
                int m = RioUhr.Gesamtminuten;
                if (m == _unterMinute) return _unter;
                _unterMinute = m;
                var l = RioHehler.LageFuer(1);
                _unter = "Preise jetzt: " + l.viertel + " · " + l.zeit + (l.regen ? " · Regen" : "")
                       + (RioHehler.UebergabeLaeuft ? " · Übergabe offen" : "");
                return _unter;
            }
        }

        protected override int StandExtra
        {
            get
            {
                // Bestand (auch Inventar), Uhr (Preise je Stunde), Wetter, Viertel
                int s = RioHehler.Stand * 7 + RioUhr.Stunde * 13 + (int)RioWetter.Jetzt * 17;
                if (katalog != null)
                    foreach (var a in katalog.artikel)
                        if (a is RioHehlerWare w) s = s * 31 + RioHehler.Bestand(w);
                var l = RioHehler.LageFuer(1);
                return s + (l.viertel != null ? l.viertel.GetHashCode() : 0);
            }
        }

        protected override bool Einmalig => false;

        /// <summary>Inventar-Ware (Drogen, Zigarren): das Icon aus dem Inventar statt Platzhalter.</summary>
        static Sprite InventarIcon(RioShopArtikel a)
        {
            if (!(a is RioHehlerWare w) || w.quelle != RioHehlerQuelle.Inventar || w.bild != null) return null;
            switch (w.gut)
            {
                case Rio.Inventar.RioGut.Packung: return Rio.Inventar.RioInventarUi.Icon(Rio.Inventar.RioInventarUi.Form.Packung);
                case Rio.Inventar.RioGut.Brick: return Rio.Inventar.RioInventarUi.Icon(Rio.Inventar.RioInventarUi.Form.Brick);
                case Rio.Inventar.RioGut.Chick: return Rio.Inventar.RioInventarUi.Icon(Rio.Inventar.RioInventarUi.Form.Chick);
                case Rio.Inventar.RioGut.Zigarre: return Rio.Inventar.RioInventarUi.Icon(Rio.Inventar.RioInventarUi.Form.Zigarre);
                case Rio.Inventar.RioGut.Heal: return Rio.Inventar.RioInventarUi.Icon(Rio.Inventar.RioInventarUi.Form.Heal);
                default: return null;
            }
        }

        // Inventar-Waren: kein Platzhalterbild, sondern das Inventar-Icon klein und eingefaerbt (BildZusatz)
        protected override Sprite KartenBild(RioShopArtikel a) => InventarIcon(a) != null ? null : a.Bild;

        protected override bool Platzhalter(RioShopArtikel a) => InventarIcon(a) == null && a.ZeigtPlatzhalter;

        protected override void DetailBild(RioShopArtikel a, out Sprite bild, out bool platzhalter)
        {
            bild = InventarIcon(a) != null ? null : a.BildGross;
            platzhalter = Platzhalter(a);
        }

        protected override Component BildZusatz(RectTransform rahmen, bool gross)
        {
            var bild = Rio.Ui.RioUi.Bild("Icon", rahmen, null, Color.white);
            bild.preserveAspect = true;
            bild.raycastTarget = false;
            var rt = bild.rectTransform;
            rt.anchorMin = new Vector2(0.25f, 0.2f);
            rt.anchorMax = new Vector2(0.75f, 0.8f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return bild;
        }

        protected override void BildZusatzFuellen(Component zusatz, RioShopArtikel a, bool gross)
        {
            var bild = (UnityEngine.UI.Image)zusatz;
            var icon = InventarIcon(a);
            bild.enabled = icon != null;
            bild.sprite = icon;
            bild.color = Color.Lerp(a.farbe, Color.white, 0.3f);
        }

        protected override bool Gesperrt(RioShopArtikel a) => false;

        protected override void ArtikelIm(int reiter, List<RioShopArtikel> ziel)
        {
            if (katalog == null) return;
            foreach (var a in katalog.artikel)
            {
                if (!(a is RioHehlerWare w) || w.kategorie != reiter) continue;
                if (RioHehler.Bestand(w) > 0 || (RioHehler.UebergabeWare == w)) ziel.Add(w);
            }
        }

        protected override string LeerText(int reiter)
        {
            switch (reiter)
            {
                case 0: return "Keine Beute dabei.\nWas du bei Heists mitnimmst, landet hier.";
                case 1: return "Keine Drogen dabei.";
                default: return "Keine Wertsachen dabei.";
            }
        }

        protected override string KartenZeile(RioShopArtikel a)
        {
            var w = (RioHehlerWare)a;
            int n = RioHehler.Bestand(w);
            return n > 0 ? "Du hast " + n + (w.quelle == RioHehlerQuelle.Inventar ? " im Inventar" : "") : "Bei der Übergabe";
        }

        protected override string PreisText(RioShopArtikel a) => RioGeld.Text(RioHehler.Preis((RioHehlerWare)a));

        protected override Color PreisFarbe(RioShopArtikel a)
        {
            float f = RioHehler.LageFuer(a.kategorie).Gesamt;
            return f >= 1.04f ? RioHandyFarben.Hex(0x8FD37F) : f <= 0.96f ? RioHandyFarben.Hex(0xE7A57E) : RioVollbild.Text;
        }

        protected override void Abzeichen(RioShopArtikel a, out string text, out Color farbe)
        {
            if (RioHehler.UebergabeWare == a)
            {
                text = "ÜBERGABE";
                farbe = RioVollbild.BraunHell;
                return;
            }
            float f = RioHehler.LageFuer(a.kategorie).Gesamt;
            text = RioHehler.FaktorText(f);
            farbe = f >= 1.04f ? RioHandyFarben.Hex(0x3C7A45) : f <= 0.96f ? RioHandyFarben.Hex(0x7E3B2C) : RioVollbild.Braun;
        }

        protected override void DetailText(RioShopArtikel a, StringBuilder sb)
        {
            var w = (RioHehlerWare)a;
            var l = RioHehler.LageFuer(w.kategorie);
            int n = RioHehler.Bestand(w), preis = RioHehler.Preis(w);
            sb.Append("<color=#D8C3A0>Du hast ").Append(n).Append(" · Grundpreis ").Append(RioGeld.Text(w.preis)).Append("</color>\n");
            sb.Append("Der Hehler zahlt gerade <b>").Append(RioGeld.Text(preis)).Append("</b> je Stück");
            if (n > 1) sb.Append(", alle zusammen ").Append(RioGeld.Text(preis * n));
            sb.Append(".\n\n");
            sb.Append("<color=#D8C3A0>Viertel ").Append(l.viertel).Append(' ').Append(RioHehler.FaktorText(l.viertelFaktor))
              .Append(" · ").Append(l.zeit).Append(' ').Append(RioHehler.FaktorText(l.zeitFaktor));
            if (l.regen) sb.Append(" · Regen ").Append(RioHehler.FaktorText(l.regenFaktor));
            sb.Append("</color>\n");
            if (RioHehler.UebergabeWare == w)
                sb.Append("\n<color=#8FD37F>Übergabe offen: ").Append(RioHehler.UebergabeMenge).Append(" Stück für ")
                  .Append(RioGeld.Text(RioHehler.UebergabeBetrag)).Append(". Geh zum Marker auf der Karte.</color>\n");
            else if (RioHehler.UebergabeLaeuft)
                sb.Append("\n<color=#D8C3A0>Eine andere Übergabe ist noch offen.</color>\n");
            if (!string.IsNullOrEmpty(w.beschreibung)) sb.Append('\n').Append(w.beschreibung);
        }

        protected override void Aktionen(RioShopArtikel a, List<Aktion> l)
        {
            var w = (RioHehlerWare)a;
            int n = RioHehler.Bestand(w), preis = RioHehler.Preis(w);
            if (n >= 1) l.Add(new Aktion("VERKAUFEN 1 · " + RioGeld.Text(preis), Akzent, () => Fragen(w, 1)));
            if (n >= 2) l.Add(new Aktion("ALLE " + n + " · " + RioGeld.Text(preis * n), RioVollbild.BraunHell, () => Fragen(w, n)));
            if (RioHehler.UebergabeWare == w)
                l.Add(new Aktion("ÜBERGABE ABBRECHEN", RioVollbild.Braun, Abbrechen));
            else if (n >= 1)
            {
                int betrag = Mathf.RoundToInt(preis * n * (1f + RioHehler.UebergabeBonus));
                if (RioHehler.UebergabeMoeglich(betrag))
                    l.Add(new Aktion("TREFFPUNKT · " + RioGeld.Text(betrag), RioHandyFarben.Hex(0x3C7A45), () => UebergabeFragen(w, n, betrag)));
            }
            if (l.Count == 0) l.Add(new Aktion("NICHTS MEHR DA", RioVollbild.Braun, null, false));
        }

        void Fragen(RioHehlerWare w, int n)
        {
            int betrag = RioHehler.Preis(w) * n;
            Host.Frage("VERKAUFEN?", n + "× " + w.anzeigeName + " für " + RioGeld.Text(betrag) + " an den Hehler?\nDas Geld kommt aufs Konto (Banco).",
                       "VERKAUFEN · " + RioGeld.Text(betrag), Akzent, () => Verkaufen(w, n));
        }

        void Verkaufen(RioHehlerWare w, int n)
        {
            int betrag = RioHehler.Verkaufen(w, n);
            if (betrag <= 0)
            {
                Host.Meldung("Nichts mehr da.", true);
                return;
            }
            Host.Meldung("Verkauft: " + n + "× " + w.anzeigeName + " · " + RioGeld.Text(betrag, true));
            NachVerkauf(w);
        }

        void UebergabeFragen(RioHehlerWare w, int n, int betrag)
        {
            Host.Frage("ÜBERGABE?", "Alle " + n + "× " + w.anzeigeName + " am Treffpunkt übergeben: " + RioGeld.Text(betrag)
                       + " statt " + RioGeld.Text(RioHehler.Preis(w) * n) + ".\nDie Ware gibst du jetzt ab, das Geld gibt es am Marker.",
                       "ÜBERGABE · " + RioGeld.Text(betrag), RioHandyFarben.Hex(0x3C7A45), () =>
                       {
                           if (RioHehler.UebergabeStarten(w, n))
                           {
                               Host.Meldung("Treffpunkt gesetzt: Marker auf der Karte");
                               Auffrischen();
                           }
                           else Host.Meldung("Übergabe geht gerade nicht.", true);
                       });
        }

        void Abbrechen()
        {
            Host.Frage("ABBRECHEN?", "Die Übergabe absagen? Die Ware kommt zurück.", "ABSAGEN", RioVollbild.Braun, () =>
            {
                RioHehler.UebergabeAbbrechen();
                Host.Meldung("Übergabe abgesagt");
                NachVerkauf(Offen as RioHehlerWare);
            });
        }

        void NachVerkauf(RioHehlerWare w)
        {
            Auffrischen();
            if (w != null && Offen == w && RioHehler.Bestand(w) <= 0 && RioHehler.UebergabeWare != w) DetailSchliessen(true);
            Host.FokusPruefen();
        }
    }
}
