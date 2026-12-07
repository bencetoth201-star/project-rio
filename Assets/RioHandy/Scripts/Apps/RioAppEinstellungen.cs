using Rio.Kampf;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Einstellungen: Lautstaerke, Empfindlichkeit, Zielhilfe, Grafik -
    /// verbunden mit den echten Werten (RioEinstellungen), sofort wirksam
    /// und gespeichert.
    /// </summary>
    public class RioAppEinstellungen : RioHandyApp
    {
        const float Balken = 176f;
        static readonly string[] ZielTexte = { "AUS", "LEICHT", "NORMAL" };
        static readonly string[] GrafikTexte = { "NIEDRIG", "MITTEL", "HOCH" };
        static readonly string[] GrafikInfo =
        {
            "70 % Auflösung · ohne Schatten", "85 % Auflösung · Schatten", "100 % Auflösung · Schatten",
        };

        public RioHandyListe liste;
        public Text lautWert, empfWert, grafikInfo;
        public RectTransform lautBalken, empfBalken;
        public RioHandyKnopf lautMinus, lautPlus, empfMinus, empfPlus;
        public RioHandyKnopf[] ziel, grafik;

        int _stand = -1;
        RioZielhilfeStufe _zielVorher = (RioZielhilfeStufe)(-1);

        public static RioHandyApp Bauen(RioHandyBau b)
        {
            var app = b.AppWurzel<RioAppEinstellungen>("App_Einstellungen", "Einstellungen");
            app.kopfTitel = b.Kopf(app.Rt, "Einstellungen", out app.zurueckKnopf);
            app.liste = b.Liste("Liste", app.Rt);
            RioHandyBau.Fuellen(app.liste.Rt, 0f, RioHandyBau.KopfHoehe, 0f, 0f);
            var inhalt = app.liste.inhalt;

            float y = 6f;
            Regler(b, inhalt, "Lautstärke", ref y, out app.lautWert, out app.lautBalken, out app.lautMinus, out app.lautPlus);
            Regler(b, inhalt, "Empfindlichkeit", ref y, out app.empfWert, out app.empfBalken, out app.empfMinus, out app.empfPlus);
            app.ziel = Auswahl(b, inhalt, "Zielhilfe", ZielTexte, ref y, out _);
            app.grafik = Auswahl(b, inhalt, "Grafik", GrafikTexte, ref y, out app.grafikInfo);

            var fuss = b.Schrift("Fuss", inhalt, 18, FontStyle.Normal, TextAnchor.MiddleCenter, RioHandyFarben.A(RioHandyFarben.Sand, 0.6f));
            fuss.text = "Rio OS · Platzhalter";
            RioHandyBau.Oben(fuss.rectTransform, y + 4f, 26f);
            app.liste.Hoehe(y + 40f);
            return app;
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

        static RioHandyKnopf[] Auswahl(RioHandyBau b, RectTransform eltern, string titel, string[] texte, ref float y, out Text info)
        {
            bool mitInfo = titel == "Grafik";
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
            lautMinus.Gedrueckt += () => RioEinstellungen.Lautstaerke -= 0.1f;
            lautPlus.Gedrueckt += () => RioEinstellungen.Lautstaerke += 0.1f;
            empfMinus.Gedrueckt += () => RioEinstellungen.Empfindlichkeit -= 0.1f;
            empfPlus.Gedrueckt += () => RioEinstellungen.Empfindlichkeit += 0.1f;
            for (int i = 0; i < ziel.Length; i++)
            {
                int n = i;
                ziel[i].Gedrueckt += () => RioEinstellungen.Zielhilfe = (RioZielhilfeStufe)n;
            }
            for (int i = 0; i < grafik.Length; i++)
            {
                int n = i;
                grafik[i].Gedrueckt += () => RioEinstellungen.Grafik = (RioEinstellungen.GrafikStufe)n;
            }
        }

        public override RioHandyKnopf StartFokus => lautMinus;

        public override void Zeigen()
        {
            _stand = -1;
            RioEinstellungen.KameraAnwenden();
        }

        public override void Jedesbild()
        {
            // Die Zielhilfe kann auch F6 oder das Optionen-Feld aendern
            var z = RioEinstellungen.Zielhilfe;
            if (RioEinstellungen.Stand == _stand && z == _zielVorher) return;
            _stand = RioEinstellungen.Stand;
            _zielVorher = z;

            float laut = RioEinstellungen.Lautstaerke;
            lautWert.text = RioHandyTexte.Prozent(Mathf.RoundToInt(laut * 100f));
            lautBalken.sizeDelta = new Vector2(Balken * laut, 12f);
            lautBalken.gameObject.SetActive(laut > 0.01f);

            float empf = RioEinstellungen.Empfindlichkeit;
            empfWert.text = RioHandyTexte.Faktor(empf);
            float anteil = Mathf.InverseLerp(RioEinstellungen.EmpfMin, RioEinstellungen.EmpfMax, empf);
            empfBalken.sizeDelta = new Vector2(Mathf.Max(12f, Balken * anteil), 12f);

            for (int i = 0; i < ziel.Length; i++) Markieren(ziel[i], i == (int)z);
            int g = (int)RioEinstellungen.Grafik;
            for (int i = 0; i < grafik.Length; i++) Markieren(grafik[i], i == g);
            grafikInfo.text = GrafikInfo[Mathf.Clamp(g, 0, GrafikInfo.Length - 1)];
        }

        static void Markieren(RioHandyKnopf k, bool an)
        {
            if (k.flaeche != null) k.flaeche.color = an ? RioHandyFarben.Blattgruen : RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.75f);
            var t = k.GetComponentInChildren<Text>();
            if (t != null) t.color = an ? RioHandyFarben.SandHell : RioHandyFarben.Sand;
        }
    }
}
