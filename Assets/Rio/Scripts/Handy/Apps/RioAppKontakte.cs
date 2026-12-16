using System.Collections.Generic;
using Rio.Inventar;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Kontakte: Liste aller Kontakte aus RioHandyMittel, antippen zeigt
    /// Bild, Nummer und zwei Knoepfe: anrufen (Anruf-Bildschirm mit dem
    /// Dialog des Kontakts) und schreiben (Chat in Nachrichten). Hat der
    /// Kontakt eine Faehigkeit (<see cref="RioFaehigkeit"/>), kommt ein
    /// dritter Knopf dazu: Fähigkeit nutzen, mit Preis, Rang und
    /// Abklingzeit darunter (<see cref="RioKontaktDienste"/>).
    /// </summary>
    public class RioAppKontakte : RioHandyApp
    {
        public RioHandyListe liste;
        public RectTransform detail;
        public Image detailBild;
        public Text detailName, detailBeschreibung, detailNummer;
        public RioHandyKnopf anrufen, schreiben;
        public RioHandyKnopf faehigkeitKnopf;
        public Text faehigkeitText, faehigkeitInfo;

        // Knoepfe im Profil: oben, Hoehe, Abstand
        const float KnopfOben = 312f, KnopfHoehe = 66f, KnopfAbstand = 10f;

        readonly List<RioHandyKnopf> _zeilen = new List<RioHandyKnopf>();
        RioKontakt _gewaehlt;
        int _faehigkeitStand = int.MinValue;

        public static RioHandyApp Bauen(RioHandyBau b)
        {
            var app = b.AppWurzel<RioAppKontakte>("App_Kontakte", "Kontakte");
            app.kopfTitel = b.Kopf(app.Rt, "Kontakte", out app.zurueckKnopf);
            app.liste = b.Liste("Liste", app.Rt);
            RioHandyBau.Fuellen(app.liste.Rt, 0f, RioHandyBau.KopfHoehe, 0f, 0f);

            var d = b.Kind("Detail", app.Rt);
            RioHandyBau.Fuellen(d, 0f, RioHandyBau.KopfHoehe, 0f, 0f);
            app.detail = d;
            var ring = b.Kreis("Ring", d, RioHandyFarben.A(RioHandyFarben.Sand, 0.18f), 172f);
            RioHandyBau.Setzen(ring.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f),
                               new Vector2(172f, 172f));
            app.detailBild = b.Bild("Bild", d, null, Color.white);
            app.detailBild.preserveAspect = true;
            RioHandyBau.Setzen(app.detailBild.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -19f),
                               new Vector2(154f, 154f));
            app.detailName = b.Schrift("Name", d, 34, FontStyle.Bold, TextAnchor.MiddleCenter, RioHandyFarben.SandHell);
            RioHandyBau.Oben(app.detailName.rectTransform, 194f, 44f);
            app.detailBeschreibung = b.Schrift("Beschreibung", d, 22, FontStyle.Normal, TextAnchor.MiddleCenter, RioHandyFarben.Sand);
            RioHandyBau.Oben(app.detailBeschreibung.rectTransform, 240f, 30f);
            app.detailNummer = b.Schrift("Nummer", d, 21, FontStyle.Normal, TextAnchor.MiddleCenter,
                                         RioHandyFarben.A(RioHandyFarben.Sand, 0.8f));
            RioHandyBau.Oben(app.detailNummer.rectTransform, 272f, 28f);

            // Zwei breite Knoepfe untereinander: gross genug fuer den Daumen
            app.anrufen = b.Knopf("Anrufen", d, new Vector2(300f, 70f), RioHandyFarben.Blattgruen, "ANRUFEN", "Hoerer",
                                  RioHandyFarben.SandHell, 23, 20f);
            RioHandyBau.Oben(app.anrufen.Rt, 324f, 70f, 24f, 24f);
            app.schreiben = b.Knopf("Schreiben", d, new Vector2(300f, 70f), RioHandyFarben.Holz, "SCHREIBEN", "App_Nachrichten",
                                    RioHandyFarben.SandHell, 23, 20f);
            RioHandyBau.Oben(app.schreiben.Rt, 406f, 70f, 24f, 24f);
            FaehigkeitBauen(b, app);
            d.gameObject.SetActive(false);
            return app;
        }

        /// <summary>Dritter Knopf und Zeile darunter; ordnet alle drei Knoepfe neu (auch fuer aeltere Prefabs).</summary>
        static void FaehigkeitBauen(RioHandyBau b, RioAppKontakte app)
        {
            var d = app.detail;
            if (app.faehigkeitKnopf == null)
            {
                app.faehigkeitKnopf = b.Knopf("Faehigkeit", d, new Vector2(300f, KnopfHoehe), RioHandyFarben.Holz, "FÄHIGKEIT",
                                              null, RioHandyFarben.SandHell, 21, 20f);
                app.faehigkeitText = app.faehigkeitKnopf.GetComponentInChildren<Text>(true);
                app.faehigkeitInfo = b.Schrift("FaehigkeitInfo", d, 18, FontStyle.Normal, TextAnchor.UpperCenter,
                                               RioHandyFarben.A(RioHandyFarben.Sand, 0.85f), true);
            }
            RioHandyBau.Oben(app.anrufen.Rt, KnopfOben, KnopfHoehe, 24f, 24f);
            RioHandyBau.Oben(app.schreiben.Rt, KnopfOben + KnopfHoehe + KnopfAbstand, KnopfHoehe, 24f, 24f);
            RioHandyBau.Oben(app.faehigkeitKnopf.Rt, KnopfOben + 2f * (KnopfHoehe + KnopfAbstand), KnopfHoehe, 24f, 24f);
            RioHandyBau.Oben(app.faehigkeitInfo.rectTransform, KnopfOben + 3f * (KnopfHoehe + KnopfAbstand) - 2f, 48f, 20f, 20f);
            app.faehigkeitKnopf.gameObject.SetActive(false);
            app.faehigkeitInfo.gameObject.SetActive(false);
        }

        protected override void Einrichten()
        {
            // Aeltere Prefabs ohne Faehigkeits-Knopf: hier bauen
            if (faehigkeitKnopf == null || faehigkeitInfo == null) FaehigkeitBauen(Handy.Bau, this);
            anrufen.Gedrueckt += () => Handy.Anrufen(_gewaehlt);
            schreiben.Gedrueckt += () => Handy.ChatOeffnen(_gewaehlt);
            faehigkeitKnopf.Gedrueckt += FaehigkeitNutzen;
            ZeilenBauen();
        }

        void ZeilenBauen()
        {
            Leeren(liste.inhalt);
            _zeilen.Clear();
            var b = Handy.Bau;
            var kontakte = Handy.Mittel.kontakte;
            float y = 8f;
            for (int i = 0; i < kontakte.Length; i++)
            {
                var k = kontakte[i];
                if (k == null) continue;
                var karte = b.Karte("Kontakt_" + k.name, liste.inhalt, 0.5f, 20f);
                RioHandyBau.Oben(karte.rectTransform, y, 96f, RioHandyBau.Rand, RioHandyBau.Rand);
                var knopf = karte.gameObject.AddComponent<RioHandyKnopf>();
                knopf.flaeche = karte;
                knopf.index = i;
                knopf.ziel = k;
                var bild = b.Bild("Bild", karte.rectTransform, k.bild, Color.white);
                bild.preserveAspect = true;
                RioHandyBau.Setzen(bild.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f),
                                   new Vector2(72f, 72f));
                var name = b.Schrift("Name", karte.rectTransform, 26, FontStyle.Bold, TextAnchor.UpperLeft, RioHandyFarben.SandHell);
                name.text = k.anzeigeName;
                RioHandyBau.Oben(name.rectTransform, 16f, 32f, 98f, 44f);
                var info = b.Schrift("Info", karte.rectTransform, 20, FontStyle.Normal, TextAnchor.UpperLeft, RioHandyFarben.Sand);
                info.text = k.faehigkeit != null ? k.beschreibung + " · " + ArtName(k.faehigkeit.art) : k.beschreibung;
                info.horizontalOverflow = HorizontalWrapMode.Wrap;
                info.verticalOverflow = VerticalWrapMode.Truncate;
                RioHandyBau.Oben(info.rectTransform, 52f, 28f, 98f, 44f);
                var pfeil = b.Symbol("Pfeil", karte.rectTransform, "Rechts", RioHandyFarben.A(RioHandyFarben.Sand, 0.6f), 24f);
                RioHandyBau.Setzen(pfeil.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f),
                                   new Vector2(24f, 24f));
                var kontakt = k;
                knopf.Gedrueckt += () => DetailZeigen(kontakt);
                _zeilen.Add(knopf);
                y += 106f;
            }
            liste.Hoehe(y + 8f);
            KnoepfeNeu();
        }

        void DetailZeigen(RioKontakt k)
        {
            _gewaehlt = k;
            detailBild.sprite = k.bild;
            detailName.text = k.anzeigeName;
            detailBeschreibung.text = k.beschreibung;
            detailNummer.text = k.nummer;
            liste.gameObject.SetActive(false);
            detail.gameObject.SetActive(true);
            bool f = k.faehigkeit != null;
            faehigkeitKnopf.gameObject.SetActive(f);
            faehigkeitInfo.gameObject.SetActive(f);
            _faehigkeitStand = int.MinValue;
            FaehigkeitZeigen();
            KnoepfeNeu();
            Handy.FokusAuf(anrufen);
        }

        // ------------------------------------------------ Faehigkeit

        public override void Jedesbild()
        {
            if (_gewaehlt != null && detail.gameObject.activeSelf && _gewaehlt.faehigkeit != null) FaehigkeitZeigen();
        }

        /// <summary>Knopf und Zeile: Preis, Rang, Abklingzeit (nur neu, wenn sich etwas aendert).</summary>
        void FaehigkeitZeigen()
        {
            var k = _gewaehlt;
            var f = k != null ? k.faehigkeit : null;
            if (f == null) return;
            var zustand = RioKontaktDienste.Pruefen(k, out string grund);
            float rest = RioKontaktDienste.Rest(k);
            int stand = (int)zustand * 100003 + Mathf.CeilToInt(rest) * 7 + RioGeld.Kontostand % 9973 + RioRang.Stufe * 31
                        + RioFahndung.Sterne * 3;
            if (stand == _faehigkeitStand) return;
            _faehigkeitStand = stand;

            bool bereit = zustand == RioKontaktDienste.Zustand.Bereit;
            string titel = f.titel.ToUpperInvariant();
            faehigkeitText.text = zustand == RioKontaktDienste.Zustand.Wartet ? titel + " · " + RioKontaktDienste.Dauer(rest)
                                : zustand == RioKontaktDienste.Zustand.Rang ? titel + " · AB " + RangName(f.rangNoetig)
                                : titel + " · " + RioGeld.Text(f.preis);
            var flaeche = (Graphic)faehigkeitKnopf.flaeche;
            flaeche.color = bereit ? RioHandyFarben.Holz : Color.Lerp(RioHandyFarben.Holz, RioHandyFarben.Nachtgruen, 0.6f);
            faehigkeitText.color = RioHandyFarben.A(RioHandyFarben.SandHell, bereit ? 1f : 0.55f);

            string zeile = ArtName(f.art) + ": " + f.beschreibung;
            if (f.art == RioFaehigkeitArt.Anwalt) zeile += "  Fahndung: " + RioFahndung.Text(RioFahndung.Sterne);
            if (!bereit && zustand != RioKontaktDienste.Zustand.Rang) zeile = grund;
            else if (zustand == RioKontaktDienste.Zustand.Rang) zeile = grund + " Du: " + RioRang.Name + ".";
            else zeile += "  Wartezeit danach " + RioKontaktDienste.Dauer(f.abklingzeit) + ".";
            faehigkeitInfo.text = zeile;
        }

        void FaehigkeitNutzen()
        {
            var k = _gewaehlt;
            if (k == null || k.faehigkeit == null) return;
            if (RioKontaktDienste.Nutzen(k, out string meldung))
            {
                RioInventar.Melden(meldung);
                Handy.Klang(Handy.Mittel.waehlen, 0.6f);
            }
            else RioInventar.Warnen(meldung);
            _faehigkeitStand = int.MinValue;
            FaehigkeitZeigen();
        }

        static string ArtName(RioFaehigkeitArt a) =>
            a == RioFaehigkeitArt.Hacker ? "Hacker" : a == RioFaehigkeitArt.Fahrer ? "Fahrer"
            : a == RioFaehigkeitArt.Arzt ? "Arzt" : "Anwalt";

        static string RangName(int stufe) =>
            RioRang.Namen[Mathf.Clamp(stufe, 0, RioRang.Namen.Length - 1)].ToUpperInvariant();

        public override bool Zurueck()
        {
            if (!detail.gameObject.activeSelf) return false;
            detail.gameObject.SetActive(false);
            liste.gameObject.SetActive(true);
            KnoepfeNeu();
            for (int i = 0; i < _zeilen.Count; i++)
                if (_zeilen[i].ziel == _gewaehlt) Handy.FokusAuf(_zeilen[i]);
            return true;
        }

        public override RioHandyKnopf StartFokus =>
            detail.gameObject.activeSelf ? anrufen : _zeilen.Count > 0 ? _zeilen[0] : null;
    }
}
