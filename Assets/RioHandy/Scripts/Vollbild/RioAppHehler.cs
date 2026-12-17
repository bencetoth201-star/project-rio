using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Hehler-App: zeigt, was der Spieler verkaufen kann (Reiter Beute,
    /// Drogen, Wertsachen) mit dem Preis, den der Hehler gerade zahlt -
    /// der schwankt mit Viertel, Tageszeit und Regen (<see cref="RioHehler"/>).
    /// Verkaufen: eins oder alle sofort oder als Uebergabe am Treffpunkt mit
    /// Aufschlag (Marker auf der Karte). Bezahlt wird bar oder in Krypto
    /// (Submundo nimmt nie Banco); der Spieler waehlt beim Verkaufen.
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
                _unter = "Prices now: " + l.viertel + " · " + l.zeit + (l.regen ? " · Rain" : "")
                       + (RioHehler.UebergabeLaeuft ? " · Handover open" : "");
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
                case 0: return "No loot on you.\nWhatever you take on heists lands here.";
                case 1: return "No drugs on you.";
                default: return "No valuables on you.";
            }
        }

        protected override string KartenZeile(RioShopArtikel a)
        {
            var w = (RioHehlerWare)a;
            int n = RioHehler.Bestand(w);
            return n > 0 ? "You have " + n + (w.quelle == RioHehlerQuelle.Inventar ? " in your inventory" : "") : "At the handover";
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
                text = "HANDOVER";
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
            sb.Append("<color=#B4B0BC>You have ").Append(n).Append(" · Base price ").Append(RioGeld.Text(w.preis)).Append("</color>\n");
            sb.Append("The fence pays <b>").Append(RioGeld.Text(preis)).Append("</b> each right now");
            if (n > 1) sb.Append(", all together ").Append(RioGeld.Text(preis * n));
            sb.Append(".\nPaid in cash or crypto. Never Banco.\n\n");
            sb.Append("<color=#B4B0BC>District ").Append(l.viertel).Append(' ').Append(RioHehler.FaktorText(l.viertelFaktor))
              .Append(" · ").Append(l.zeit).Append(' ').Append(RioHehler.FaktorText(l.zeitFaktor));
            if (l.regen) sb.Append(" · Rain ").Append(RioHehler.FaktorText(l.regenFaktor));
            sb.Append("</color>\n");
            if (RioHehler.UebergabeWare == w)
                sb.Append("\n<color=#8FD37F>Handover open: ").Append(RioHehler.UebergabeMenge).Append(" pcs for ")
                  .Append(RioGeld.Text(RioHehler.UebergabeBetrag)).Append(". Go to the marker on the map.</color>\n");
            else if (RioHehler.UebergabeLaeuft)
                sb.Append("\n<color=#B4B0BC>Another handover is still open.</color>\n");
            if (!string.IsNullOrEmpty(Copy(w))) sb.Append('\n').Append(Copy(w));
        }

        protected override void Aktionen(RioShopArtikel a, List<Aktion> l)
        {
            var w = (RioHehlerWare)a;
            int n = RioHehler.Bestand(w), preis = RioHehler.Preis(w);
            if (n >= 1) l.Add(new Aktion("SELL 1 · " + RioGeld.Text(preis), Akzent, () => Fragen(w, 1)));
            if (n >= 2) l.Add(new Aktion("ALL " + n + " · " + RioGeld.Text(preis * n), RioVollbild.BraunHell, () => Fragen(w, n)));
            if (RioHehler.UebergabeWare == w)
                l.Add(new Aktion("CANCEL HANDOVER", RioVollbild.Braun, Abbrechen));
            else if (n >= 1)
            {
                int betrag = Mathf.RoundToInt(preis * n * (1f + RioHehler.UebergabeBonus));
                if (RioHehler.UebergabeMoeglich(betrag))
                    l.Add(new Aktion("MEETING POINT · " + RioGeld.Text(betrag), RioHandyFarben.Hex(0x3C7A45), () => UebergabeFragen(w, n, betrag)));
            }
            if (l.Count == 0) l.Add(new Aktion("NOTHING LEFT", RioVollbild.Braun, null, false));
        }

        /// <summary>Auszahlungsart waehlen (Bargeld oder Krypto), dann tun.</summary>
        void AuszahlungWaehlen(string titel, string text, int betrag, System.Action tun)
        {
            var arten = new List<RioZahlart>();
            foreach (var art in RioZahlung.Einzeln(zahlarten))
                if (art != RioZahlart.Banco) arten.Add(art);
            if (arten.Count == 0) arten.Add(RioZahlart.Bargeld);
            if (arten.Count == 1)
            {
                Host.Frage(titel, text + "\nPaid in " + RioZahlung.Name(arten[0]).ToLowerInvariant() + ".", "SELL · " + RioGeld.Text(betrag), Akzent, () =>
                {
                    RioHehler.Auszahlung = arten[0];
                    tun();
                }, "CANCEL");
                return;
            }
            var namen = new string[arten.Count];
            var farben = new Color[arten.Count];
            var an = new bool[arten.Count];
            for (int i = 0; i < arten.Count; i++)
            {
                namen[i] = (arten[i] == RioZahlart.Bargeld ? "CASH" : "CRYPTO") + "\n<size=70%>" + RioGeld.Text(betrag) + "</size>";
                farben[i] = ZahlFarbe(arten[i]);
                an[i] = true;
            }
            Host.Wahl(titel, text + "\nHow do you want to be paid?", namen, farben, an, i =>
            {
                RioHehler.Auszahlung = arten[i];
                tun();
            }, "CANCEL");
        }

        void Fragen(RioHehlerWare w, int n)
        {
            int betrag = RioHehler.Preis(w) * n;
            AuszahlungWaehlen("SELL?", n + "× " + Label(w) + " to the fence for " + RioGeld.Text(betrag) + "?", betrag, () => Verkaufen(w, n));
        }

        void Verkaufen(RioHehlerWare w, int n)
        {
            int betrag = RioHehler.Verkaufen(w, n);
            if (betrag <= 0)
            {
                Host.Meldung("Nothing left.", true);
                return;
            }
            Host.Meldung("Sold: " + n + "× " + Label(w) + " · " + RioGeld.Text(betrag, true) + " · " + RioZahlung.Name(RioHehler.Auszahlung) + ". Obrigado!");
            NachVerkauf(w);
        }

        void UebergabeFragen(RioHehlerWare w, int n, int betrag)
        {
            AuszahlungWaehlen("HANDOVER?", "Hand over all " + n + "× " + Label(w) + " at the meeting point: " + RioGeld.Text(betrag)
                       + " instead of " + RioGeld.Text(RioHehler.Preis(w) * n) + ".\nYou give up the goods now, the money comes at the marker.", betrag, () =>
                       {
                           if (RioHehler.UebergabeStarten(w, n))
                           {
                               Host.Meldung("Meeting point set: marker on the map");
                               Auffrischen();
                           }
                           else Host.Meldung("Handover not possible right now.", true);
                       });
        }

        void Abbrechen()
        {
            Host.Frage("CANCEL?", "Call off the handover? You get the goods back.", "CALL OFF", RioVollbild.Braun, () =>
            {
                RioHehler.UebergabeAbbrechen();
                Host.Meldung("Handover called off");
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
