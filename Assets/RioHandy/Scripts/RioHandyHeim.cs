using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Der Homescreen: grosse Uhr mit Datum (Spielzeit), darunter eine
    /// Glaskarte mit der neuesten ungelesenen Nachricht (sonst dem
    /// Kontostand) und das Raster der Apps, drei je Reihe, so viele wie in
    /// RioHandyMittel eingetragen sind. Ab sieben Apps vier je Reihe und
    /// etwas kleiner, damit drei Reihen auf die Seite passen (Shops im
    /// Vollbild, Dezember). Baut das Handy selbst, kein Prefab.
    /// </summary>
    public class RioHandyHeim : RioHandyApp
    {
        public const int ProReihe = 3;
        const float RasterOben = 304f, ReiheHoehe = 162f, SpalteBreite = 120f, Symbol = 100f, Zeichen = 62f;
        // Eng: vier je Reihe (ab sieben Apps)
        const int ProReiheEng = 4;
        const float ReiheHoeheEng = 124f, SpalteBreiteEng = 88f, SymbolEng = 76f, ZeichenEng = 46f;
        // Sehr eng: ab 13 Apps vier Reihen zu vier, Uhr und Hinweis ruecken zusammen
        const float RasterObenSehrEng = 268f, ReiheHoeheSehrEng = 102f, SymbolSehrEng = 68f, ZeichenSehrEng = 40f;
        // Ab 17 Apps (Browser-Lesezeichen): fuenf je Reihe, sonst wie sehr eng
        const int ProReiheFuenf = 5;
        const float SpalteBreiteFuenf = 74f, SymbolFuenf = 62f, ZeichenFuenf = 36f;

        public Text uhr, datum, hinweisTitel, hinweisText;
        public Image hinweisSymbol;
        public RioHandyKnopf hinweis;
        public RioHandyKnopf[] apps;
        public GameObject[] punkte;
        public Text[] punktZahlen;

        int _minute = -1, _tag = -1, _stand = -1;
        bool _geld = true;
        RioKontakt _hinweisKontakt;
        int _nachrichtenApp = -1, _bankApp = -1;

        public static RioHandyHeim Bauen(RioHandyBau b, RioHandyMittel m)
        {
            var app = b.AppWurzel<RioHandyHeim>("Homescreen", "Start");
            var rt = app.Rt;
            bool sehrEng = m.apps.Length > 3 * ProReiheEng;

            app.uhr = b.Schrift("Uhr", rt, sehrEng ? 86 : 100, FontStyle.Bold, TextAnchor.MiddleCenter, RioHandyFarben.SandHell);
            RioHandyBau.Oben(app.uhr.rectTransform, sehrEng ? 8f : 14f, sehrEng ? 98f : 112f);
            var schatten = app.uhr.gameObject.AddComponent<Shadow>();
            schatten.effectColor = RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.55f);
            schatten.effectDistance = new Vector2(0f, -3f);
            app.datum = b.Schrift("Datum", rt, 25, FontStyle.Normal, TextAnchor.MiddleCenter, RioHandyFarben.Sand);
            RioHandyBau.Oben(app.datum.rectTransform, sehrEng ? 104f : 126f, 34f);

            // Glaskarte: neueste Nachricht oder Kontostand
            var glas = b.Glas("Hinweis", rt, 24f, 0.3f);
            RioHandyBau.Oben(glas, sehrEng ? 150f : 176f, sehrEng ? 98f : 104f, 16f, 16f);
            app.hinweis = glas.gameObject.AddComponent<RioHandyKnopf>();
            var kreis = b.Kreis("SymbolGrund", glas, RioHandyFarben.Blattgruen, 64f);
            RioHandyBau.Setzen(kreis.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f),
                               new Vector2(64f, 64f));
            app.hinweis.flaeche = kreis;
            app.hinweisSymbol = b.Symbol("Symbol", kreis.rectTransform, "App_Nachrichten", RioHandyFarben.SandHell, 38f);
            RioHandyBau.Setzen(app.hinweisSymbol.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                               Vector2.zero, new Vector2(38f, 38f));
            app.hinweisTitel = b.Schrift("Titel", glas, 24, FontStyle.Bold, TextAnchor.UpperLeft, RioHandyFarben.SandHell);
            RioHandyBau.Oben(app.hinweisTitel.rectTransform, 14f, 30f, 96f, 16f);
            app.hinweisText = b.Schrift("Text", glas, 21, FontStyle.Normal, TextAnchor.UpperLeft, RioHandyFarben.Sand, true);
            app.hinweisText.verticalOverflow = VerticalWrapMode.Truncate;
            app.hinweisText.lineSpacing = 0.95f;
            RioHandyBau.Oben(app.hinweisText.rectTransform, 46f, 50f, 96f, 16f);

            // App-Raster
            int n = m.apps.Length;
            bool eng = n > 2 * ProReihe;
            bool fuenf = n > 4 * ProReiheEng;
            int proReihe = fuenf ? ProReiheFuenf : eng ? ProReiheEng : ProReihe;
            float reiheHoehe = eng ? ReiheHoeheEng : ReiheHoehe, spalteBreite = eng ? SpalteBreiteEng : SpalteBreite;
            float symbol = eng ? SymbolEng : Symbol, zeichenGroesse = eng ? ZeichenEng : Zeichen, rundung = eng ? 24f : 30f;
            float rasterOben = RasterOben;
            if (sehrEng)
            {
                rasterOben = RasterObenSehrEng;
                reiheHoehe = ReiheHoeheSehrEng;
                symbol = SymbolSehrEng;
                zeichenGroesse = ZeichenSehrEng;
                rundung = 21f;
            }
            if (fuenf)
            {
                spalteBreite = SpalteBreiteFuenf;
                symbol = SymbolFuenf;
                zeichenGroesse = ZeichenFuenf;
                rundung = 19f;
            }
            app.apps = new RioHandyKnopf[n];
            app.punkte = new GameObject[n];
            app.punktZahlen = new Text[n];
            for (int i = 0; i < n; i++)
            {
                var e = m.apps[i];
                int reihe = i / proReihe, spalte = i % proReihe;
                int inReihe = Mathf.Min(proReihe, n - reihe * proReihe);
                float x = (spalte - (inReihe - 1) * 0.5f) * spalteBreite;
                var feld = b.Kind("App_" + e.name, rt);
                RioHandyBau.Setzen(feld, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                                   new Vector2(x, -rasterOben - reihe * reiheHoehe), new Vector2(spalteBreite, symbol + (sehrEng ? 36f : 50f)));
                var k = feld.gameObject.AddComponent<RioHandyKnopf>();
                k.index = i;

                var schatt = b.Bild("Schatten", feld, m.schatten, RioHandyFarben.A(Color.black, 0.45f));
                schatt.pixelsPerUnitMultiplier = 2.4f;
                RioHandyBau.Setzen(schatt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                                   new Vector2(0f, 10f - 6f), new Vector2(symbol + 40f, symbol + 40f));
                var grund = b.Rund("Symbol", feld, e.farbe, rundung);
                RioHandyBau.Setzen(grund.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                                   new Vector2(0f, -6f), new Vector2(symbol, symbol));
                k.flaeche = grund;
                var licht = b.Rund("Licht", grund.rectTransform, RioHandyFarben.A(Color.white, 0.07f), rundung);
                RioHandyBau.Fuellen(licht.rectTransform, 0f, 0f, 0f, symbol * 0.5f);
                var zeichen = b.Bild("Zeichen", grund.rectTransform, e.symbol, e.zeichen);
                zeichen.preserveAspect = true;
                RioHandyBau.Setzen(zeichen.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                                   new Vector2(zeichenGroesse, zeichenGroesse));
                var name = b.Schrift("Name", feld, fuenf ? 16 : sehrEng ? 17 : 19, FontStyle.Bold, TextAnchor.UpperCenter, RioHandyFarben.SandHell);
                name.text = RioHandyTexte.App(e.name);
                // Lange Namen werden etwas kleiner statt abgeschnitten
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = fuenf ? 10 : sehrEng ? 11 : 12;
                name.resizeTextMaxSize = fuenf ? 16 : sehrEng ? 17 : 19;
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                // Nur eine Zeile: sonst bricht ein langer Name um, statt kleiner zu werden
                name.verticalOverflow = VerticalWrapMode.Truncate;
                RioHandyBau.Setzen(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                                   new Vector2(0f, -symbol - (sehrEng ? 9f : 10f)), new Vector2(spalteBreite + 6f, 26f));
                var sch = name.gameObject.AddComponent<Shadow>();
                sch.effectColor = RioHandyFarben.A(Color.black, 0.5f);
                sch.effectDistance = new Vector2(0f, -1.5f);

                var punkt = b.Kreis("Ungelesen", grund.rectTransform, RioHandyFarben.Rot, 34f);
                RioHandyBau.Setzen(punkt.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-4f, -4f),
                                   new Vector2(34f, 34f));
                var zahl = b.Schrift("Zahl", punkt.rectTransform, 20, FontStyle.Bold, TextAnchor.MiddleCenter,
                                     RioHandyFarben.SandHell);
                RioHandyBau.Fuellen(zahl.rectTransform);
                punkt.gameObject.SetActive(false);

                app.apps[i] = k;
                app.punkte[i] = punkt.gameObject;
                app.punktZahlen[i] = zahl;
            }
            return app;
        }

        protected override void Einrichten()
        {
            var m = Handy.Mittel;
            for (int i = 0; i < apps.Length; i++)
            {
                int n = i;
                apps[i].Gedrueckt += () => Handy.AppOeffnen(n);
                if (i < m.apps.Length)
                {
                    if (m.apps[i].prefab is RioAppNachrichten || m.apps[i].name == "Nachrichten") _nachrichtenApp = i;
                    if (m.apps[i].prefab is RioAppBank || m.apps[i].name == "Bank") _bankApp = i;
                }
            }
            hinweis.Gedrueckt += HinweisGedrueckt;
            RioGeld.Geaendert += GeldGeaendert;
        }

        void OnDestroy() => RioGeld.Geaendert -= GeldGeaendert;

        void GeldGeaendert() => _geld = true;

        void HinweisGedrueckt()
        {
            if (_hinweisKontakt != null) Handy.ChatOeffnen(_hinweisKontakt);
            else if (_bankApp >= 0) Handy.AppOeffnen(_bankApp);
        }

        public override RioHandyKnopf StartFokus => apps != null && apps.Length > 0 ? apps[0] : null;

        public override void Zeigen()
        {
            _minute = -1;
            _stand = -1;
            Jedesbild();
        }

        public override void Jedesbild()
        {
            int min = RioUhr.Minute;
            if (min != _minute)
            {
                _minute = min;
                uhr.text = RioUhr.Text(min);
                int tag = RioUhr.Tag;
                if (tag != _tag)
                {
                    _tag = tag;
                    datum.text = RioUhr.Datum;
                }
            }
            if (RioHandyEreignisse.Stand != _stand || _geld)
            {
                _stand = RioHandyEreignisse.Stand;
                _geld = false;
                HinweisSetzen();
            }
        }

        /// <summary>Nur wenn sich etwas geaendert hat.</summary>
        void HinweisSetzen()
        {
            _hinweisKontakt = null;
            var chats = RioHandyEreignisse.Chats;
            for (int i = 0; i < chats.Count; i++)
            {
                if (RioHandyEreignisse.Ungelesen(chats[i]) <= 0) continue;
                _hinweisKontakt = chats[i];
                break;
            }
            if (_hinweisKontakt != null)
            {
                var verlauf = RioHandyEreignisse.Verlauf(_hinweisKontakt);
                hinweisTitel.text = _hinweisKontakt.anzeigeName;
                hinweisText.text = verlauf.Count > 0 ? verlauf[verlauf.Count - 1].text : "";
                hinweisSymbol.sprite = Handy.Mittel.Symbol("App_Nachrichten");
                ((Image)hinweis.flaeche).color = RioHandyFarben.Blattgruen;
            }
            else
            {
                hinweisTitel.text = "Balance";
                hinweisText.text = RioGeld.Text(RioGeld.Kontostand);
                hinweisSymbol.sprite = Handy.Mittel.Symbol("App_Bank");
                ((Image)hinweis.flaeche).color = RioHandyFarben.Holz;
            }

            int gesamt = RioHandyEreignisse.UngelesenGesamt;
            for (int i = 0; i < punkte.Length; i++)
            {
                bool an = i == _nachrichtenApp && gesamt > 0;
                if (punkte[i].activeSelf != an) punkte[i].SetActive(an);
                if (an) punktZahlen[i].text = RioHandyTexte.Zahl(gesamt);
            }
        }
    }
}
