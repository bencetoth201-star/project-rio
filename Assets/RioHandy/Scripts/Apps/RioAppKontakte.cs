using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Kontakte: Liste aller Kontakte aus RioHandyMittel, antippen zeigt
    /// Bild, Nummer und zwei Knoepfe: anrufen (Anruf-Bildschirm mit dem
    /// Dialog des Kontakts) und schreiben (Chat in Nachrichten).
    /// </summary>
    public class RioAppKontakte : RioHandyApp
    {
        public RioHandyListe liste;
        public RectTransform detail;
        public Image detailBild;
        public Text detailName, detailBeschreibung, detailNummer;
        public RioHandyKnopf anrufen, schreiben;

        readonly List<RioHandyKnopf> _zeilen = new List<RioHandyKnopf>();
        RioKontakt _gewaehlt;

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
            d.gameObject.SetActive(false);
            return app;
        }

        protected override void Einrichten()
        {
            anrufen.Gedrueckt += () => Handy.Anrufen(_gewaehlt);
            schreiben.Gedrueckt += () => Handy.ChatOeffnen(_gewaehlt);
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
                info.text = k.beschreibung;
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
            KnoepfeNeu();
            Handy.FokusAuf(anrufen);
        }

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
