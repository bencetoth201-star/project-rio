using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Bank: Kontostand und die letzten Buchungen aus RioGeld. Baut nur
    /// neu, wenn sich das Konto aendert.
    /// </summary>
    public class RioAppBank : RioHandyApp
    {
        public Text stand;
        public RioHandyListe liste;

        bool _neu = true;

        public static RioHandyApp Bauen(RioHandyBau b)
        {
            var app = b.AppWurzel<RioAppBank>("App_Bank", "Bank");
            app.kopfTitel = b.Kopf(app.Rt, "Bank", out app.zurueckKnopf);

            var karte = b.Glas("Konto", app.Rt, 26f, 0.25f);
            RioHandyBau.Oben(karte, RioHandyBau.KopfHoehe + 4f, 172f, RioHandyBau.Rand, RioHandyBau.Rand);
            var zeichen = b.Symbol("Zeichen", karte, "App_Bank", RioHandyFarben.A(RioHandyFarben.Sand, 0.12f), 136f);
            RioHandyBau.Setzen(zeichen.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f),
                               new Vector2(136f, 136f));
            var titel = b.Schrift("Titel", karte, 21, FontStyle.Normal, TextAnchor.UpperLeft, RioHandyFarben.Sand);
            titel.text = "Kontostand";
            RioHandyBau.Oben(titel.rectTransform, 18f, 28f, 22f, 22f);
            app.stand = b.Schrift("Stand", karte, 50, FontStyle.Bold, TextAnchor.UpperLeft, RioHandyFarben.SandHell);
            RioHandyBau.Oben(app.stand.rectTransform, 50f, 62f, 22f, 22f);
            var bank = b.Schrift("Bank", karte, 18, FontStyle.Normal, TextAnchor.UpperLeft, RioHandyFarben.A(RioHandyFarben.Sand, 0.8f));
            bank.text = "Banco Carioca · 0412-7";
            RioHandyBau.Oben(bank.rectTransform, 126f, 26f, 22f, 22f);
            var chip = b.Rund("Chip", karte, RioHandyFarben.A(RioHandyFarben.Holz, 0.9f), 7f);
            RioHandyBau.Setzen(chip.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -20f),
                               new Vector2(50f, 36f));

            var ueber = b.Schrift("Buchungen", app.Rt, 23, FontStyle.Bold, TextAnchor.MiddleLeft, RioHandyFarben.SandHell);
            ueber.text = "Letzte Buchungen";
            RioHandyBau.Oben(ueber.rectTransform, RioHandyBau.KopfHoehe + 188f, 34f, 22f, 22f);

            app.liste = b.Liste("Liste", app.Rt);
            RioHandyBau.Fuellen(app.liste.Rt, 0f, RioHandyBau.KopfHoehe + 228f, 0f, 0f);
            return app;
        }

        protected override void Einrichten() => RioGeld.Geaendert += Markieren;

        void OnDestroy() => RioGeld.Geaendert -= Markieren;

        void Markieren() => _neu = true;

        public override void Zeigen() => _neu = true;

        public override void Jedesbild()
        {
            if (!_neu) return;
            _neu = false;
            stand.text = RioGeld.Text(RioGeld.Kontostand);
            stand.color = RioGeld.Kontostand < 0 ? RioHandyFarben.Rot : RioHandyFarben.SandHell;
            ListeBauen();
        }

        /// <summary>Ohne Knoepfe: der rechte Stick schiebt die Liste.</summary>
        public override bool Stick(RioHandyKnopf fokus, Vector2 wert)
        {
            if (Mathf.Abs(wert.y) < 0.2f) return false;
            liste.Ziehen(-wert.y * 700f * Time.unscaledDeltaTime, 0f);
            return true;
        }

        void ListeBauen()
        {
            Leeren(liste.inhalt);
            var b = Handy.Bau;
            var buchungen = RioGeld.Buchungen;
            float y = 4f;
            for (int i = 0; i < buchungen.Count; i++)
            {
                var e = buchungen[i];
                var zeile = b.Karte("Buchung", liste.inhalt, 0.42f, 18f);
                RioHandyBau.Oben(zeile.rectTransform, y, 80f, RioHandyBau.Rand, RioHandyBau.Rand);
                var rt = zeile.rectTransform;
                var text = b.Schrift("Text", rt, 21, FontStyle.Normal, TextAnchor.UpperLeft, RioHandyFarben.SandHell);
                text.text = e.text;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                RioHandyBau.Oben(text.rectTransform, 12f, 28f, 18f, 132f);
                var zeit = b.Schrift("Zeit", rt, 18, FontStyle.Normal, TextAnchor.UpperLeft, RioHandyFarben.A(RioHandyFarben.Sand, 0.8f));
                zeit.text = e.minute >= 0 ? "Heute, " + RioUhr.Text(e.minute) : "Früher";
                RioHandyBau.Oben(zeit.rectTransform, 44f, 24f, 18f, 132f);
                var betrag = b.Schrift("Betrag", rt, 22, FontStyle.Bold, TextAnchor.MiddleRight,
                                       e.betrag >= 0 ? RioHandyFarben.Blattgruen : RioHandyFarben.Sand);
                betrag.text = RioGeld.Text(e.betrag, true);
                RioHandyBau.Fuellen(betrag.rectTransform, 190f, 0f, 18f, 0f);
                y += 90f;
            }
            liste.Hoehe(y + 8f);
            KnoepfeNeu();
        }
    }
}
