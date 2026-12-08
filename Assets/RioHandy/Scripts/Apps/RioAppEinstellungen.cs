using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Einstellungen des Handys - nur das Handy: Hintergrund, Klingelton,
    /// Helligkeit des Bildschirms, Benachrichtigungen (RioHandyEinstellungen),
    /// sofort wirksam und gespeichert.
    ///
    /// Spielweite Einstellungen (Grafik, Steuerung, Lautstaerke des Spiels,
    /// Zielhilfe) gehoeren nicht hierher; dafuer kommt spaeter ein eigenes
    /// Menue. Ihre gespeicherten Werte gelten weiter (RioEinstellungen).
    /// </summary>
    public class RioAppEinstellungen : RioHandyApp
    {
        const float Balken = 176f;
        static readonly string[] MeldungTexte = { "AN", "LAUTLOS", "AUS" };
        static readonly string[] MeldungInfo =
        {
            "Banner, Ton und Vibration", "Nur das Banner, ohne Ton", "Nichts – Nachrichten nur im Chat",
        };

        public RioHandyListe liste;
        public RioHandyKnopf[] hintergrund, klingelton, meldung;
        public Text hellWert, meldungInfo;
        public RectTransform hellBalken;
        public RioHandyKnopf hellMinus, hellPlus;

        int _stand = -1;

        public static RioHandyApp Bauen(RioHandyBau b)
        {
            var app = b.AppWurzel<RioAppEinstellungen>("App_Einstellungen", "Einstellungen");
            app.kopfTitel = b.Kopf(app.Rt, "Einstellungen", out app.zurueckKnopf);
            app.liste = b.Liste("Liste", app.Rt);
            RioHandyBau.Fuellen(app.liste.Rt, 0f, RioHandyBau.KopfHoehe, 0f, 0f);
            var inhalt = app.liste.inhalt;

            float y = 6f;
            app.hintergrund = Bilder(b, inhalt, "Hintergrund", ref y);
            var toene = new string[RioHandyVorlagen.Klingeltoene.Length];
            for (int i = 0; i < toene.Length; i++) toene[i] = RioHandyVorlagen.Klingeltoene[i].name.ToUpperInvariant();
            app.klingelton = Auswahl(b, inhalt, "Klingelton", toene, false, ref y, out _);
            Regler(b, inhalt, "Helligkeit", ref y, out app.hellWert, out app.hellBalken, out app.hellMinus, out app.hellPlus);
            app.meldung = Auswahl(b, inhalt, "Benachrichtigungen", MeldungTexte, true, ref y, out app.meldungInfo);

            var fuss = b.Schrift("Fuss", inhalt, 18, FontStyle.Normal, TextAnchor.MiddleCenter, RioHandyFarben.A(RioHandyFarben.Sand, 0.6f));
            fuss.text = "Rio OS · Einstellungen des Handys";
            RioHandyBau.Oben(fuss.rectTransform, y + 4f, 26f);
            app.liste.Hoehe(y + 40f);
            return app;
        }

        /// <summary>Karte mit den Hintergruenden als kleine Bilder zum Antippen.</summary>
        static RioHandyKnopf[] Bilder(RioHandyBau b, RectTransform eltern, string titel, ref float y)
        {
            int n = Mathf.Max(1, b.m.HintergrundAnzahl);
            const float hoch = 128f, luecke = 8f;
            float hoehe = 14f + 30f + 10f + hoch + 16f;
            var karte = b.Karte(titel, eltern, 0.5f, 20f);
            RioHandyBau.Oben(karte.rectTransform, y, hoehe, RioHandyBau.Rand, RioHandyBau.Rand);
            var rt = karte.rectTransform;
            var t = b.Schrift("Titel", rt, 23, FontStyle.Bold, TextAnchor.UpperLeft, RioHandyFarben.SandHell);
            t.text = titel;
            RioHandyBau.Oben(t.rectTransform, 14f, 30f, 18f, 18f);

            var knoepfe = new RioHandyKnopf[n];
            float breite = (RioHandyBau.Breite - 2f * RioHandyBau.Rand - 24f - (n - 1) * luecke) / n;
            for (int i = 0; i < n; i++)
            {
                // Der Knopf ist der Rahmen (gruen, wenn gewaehlt), darin das Bild
                var k = b.Knopf("Hintergrund_" + i, rt, new Vector2(breite, hoch), RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.75f),
                                null, null, null, 18, 14f);
                RioHandyBau.Setzen(k.Rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f + i * (breite + luecke), -54f),
                                   new Vector2(breite, hoch));
                k.index = i;
                var maske = b.Rund("Maske", k.Rt, Color.white, 10f);
                maske.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                RioHandyBau.Fuellen(maske.rectTransform, 4f, 4f, 4f, 4f);
                var bild = b.Roh("Bild", maske.rectTransform, b.m.Hintergrund(i, false), Color.white);
                RioHandyBau.Fuellen(bild.rectTransform);
                knoepfe[i] = k;
            }
            y += hoehe + 10f;
            return knoepfe;
        }

        static void Regler(RioHandyBau b, RectTransform eltern, string titel, ref float y, out Text wert, out RectTransform balken,
                           out RioHandyKnopf minus, out RioHandyKnopf plus)
        {
            var karte = b.Karte(titel, eltern, 0.5f, 20f);
            RioHandyBau.Oben(karte.rectTransform, y, 128f, RioHandyBau.Rand, RioHandyBau.Rand);
            var rt = karte.rectTransform;
            var t = b.Schrift("Titel", rt, 23, FontStyle.Bold, TextAnchor.UpperLeft, RioHandyFarben.SandHell);
            t.text = titel;
            RioHandyBau.Oben(t.rectTransform, 14f, 30f, 18f, 110f);
            wert = b.Schrift("Wert", rt, 23, FontStyle.Bold, TextAnchor.UpperRight, RioHandyFarben.Sand);
            RioHandyBau.Oben(wert.rectTransform, 14f, 30f, 200f, 18f);

            minus = b.Knopf("Minus", rt, new Vector2(68f, 54f), RioHandyFarben.Waldgruen, null, "Minus", RioHandyFarben.SandHell, 22, 16f);
            RioHandyBau.Setzen(minus.Rt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(14f, 14f), new Vector2(68f, 54f));
            plus = b.Knopf("Plus", rt, new Vector2(68f, 54f), RioHandyFarben.Waldgruen, null, "Plus", RioHandyFarben.SandHell, 22, 16f);
            RioHandyBau.Setzen(plus.Rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 14f), new Vector2(68f, 54f));

            var spur = b.Rund("Spur", rt, RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.8f), 6f);
            RioHandyBau.Setzen(spur.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 41f),
                               new Vector2(Balken, 12f));
            var voll = b.Rund("Voll", spur.rectTransform, RioHandyFarben.Blattgruen, 6f);
            balken = voll.rectTransform;
            RioHandyBau.Setzen(balken, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Balken, 12f));
            y += 138f;
        }

        static RioHandyKnopf[] Auswahl(RioHandyBau b, RectTransform eltern, string titel, string[] texte, bool mitInfo, ref float y,
                                       out Text info)
        {
            float hoehe = mitInfo ? 154f : 124f;
            var karte = b.Karte(titel, eltern, 0.5f, 20f);
            RioHandyBau.Oben(karte.rectTransform, y, hoehe, RioHandyBau.Rand, RioHandyBau.Rand);
            var rt = karte.rectTransform;
            var t = b.Schrift("Titel", rt, 23, FontStyle.Bold, TextAnchor.UpperLeft, RioHandyFarben.SandHell);
            t.text = titel;
            RioHandyBau.Oben(t.rectTransform, 14f, 30f, 18f, 18f);
            var knoepfe = new RioHandyKnopf[texte.Length];
            float breite = (RioHandyBau.Breite - 2f * RioHandyBau.Rand - 24f - (texte.Length - 1) * 8f) / texte.Length;
            for (int i = 0; i < texte.Length; i++)
            {
                var k = b.Knopf(texte[i], rt, new Vector2(breite, 54f), RioHandyFarben.Waldgruen, texte[i], null, null, 18, 16f);
                RioHandyBau.Setzen(k.Rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f + i * (breite + 8f), -54f),
                                   new Vector2(breite, 54f));
                k.index = i;
                knoepfe[i] = k;
            }
            info = null;
            if (mitInfo)
            {
                info = b.Schrift("Info", rt, 18, FontStyle.Normal, TextAnchor.UpperLeft, RioHandyFarben.Sand);
                RioHandyBau.Oben(info.rectTransform, 118f, 26f, 18f, 18f);
            }
            y += hoehe + 10f;
            return knoepfe;
        }

        protected override void Einrichten()
        {
            for (int i = 0; i < hintergrund.Length; i++)
            {
                int n = i;
                hintergrund[i].Gedrueckt += () => RioHandyEinstellungen.Hintergrund = n;
            }
            for (int i = 0; i < klingelton.Length; i++)
            {
                int n = i;
                klingelton[i].Gedrueckt += () =>
                {
                    RioHandyEinstellungen.Klingelton = n;
                    Handy.Vorhoeren(Handy.Klingelton);
                };
            }
            hellMinus.Gedrueckt += () => RioHandyEinstellungen.Helligkeit -= 0.1f;
            hellPlus.Gedrueckt += () => RioHandyEinstellungen.Helligkeit += 0.1f;
            for (int i = 0; i < meldung.Length; i++)
            {
                int n = i;
                meldung[i].Gedrueckt += () => RioHandyEinstellungen.Benachrichtigungen = (RioBenachrichtigung)n;
            }
        }

        public override RioHandyKnopf StartFokus => hintergrund != null && hintergrund.Length > 0 ? hintergrund[0] : null;

        public override void Zeigen() => _stand = -1;

        public override void Verbergen() => Handy.Vorhoeren(null);

        public override void Jedesbild()
        {
            if (RioHandyEinstellungen.Stand == _stand) return;
            _stand = RioHandyEinstellungen.Stand;

            int h = Mathf.Clamp(RioHandyEinstellungen.Hintergrund, 0, hintergrund.Length - 1);
            for (int i = 0; i < hintergrund.Length; i++)
                if (hintergrund[i].flaeche != null)
                    hintergrund[i].flaeche.color = i == h ? RioHandyFarben.Blattgruen : RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.75f);

            int k = Mathf.Clamp(RioHandyEinstellungen.Klingelton, 0, klingelton.Length - 1);
            for (int i = 0; i < klingelton.Length; i++) Markieren(klingelton[i], i == k);

            float hell = RioHandyEinstellungen.Helligkeit;
            hellWert.text = RioHandyTexte.Prozent(Mathf.RoundToInt(hell * 100f));
            hellBalken.sizeDelta = new Vector2(Balken * hell, 12f);

            int m = (int)RioHandyEinstellungen.Benachrichtigungen;
            for (int i = 0; i < meldung.Length; i++) Markieren(meldung[i], i == m);
            meldungInfo.text = MeldungInfo[Mathf.Clamp(m, 0, MeldungInfo.Length - 1)];
        }

        static void Markieren(RioHandyKnopf k, bool an)
        {
            if (k.flaeche != null) k.flaeche.color = an ? RioHandyFarben.Blattgruen : RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.75f);
            var t = k.GetComponentInChildren<Text>();
            if (t != null) t.color = an ? RioHandyFarben.SandHell : RioHandyFarben.Sand;
        }
    }
}
