using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Karte: die Weltkarte (RioWeltkarte, einmal von oben gerendert) mit
    /// der Spielfigur als Pfeil und dem Wegpunkt als Nadel.
    ///
    /// Touch / Maus: ziehen verschiebt, tippen setzt den Wegpunkt.
    /// Pad: rechter Stick verschiebt das Fadenkreuz in der Mitte, A setzt
    /// den Wegpunkt dort. Knoepfe unten: kleiner, groesser, zur Figur,
    /// Wegpunkt loeschen. Das HUD zeigt danach Richtung und Entfernung.
    ///
    /// Marker (<see cref="RioKartenMarker"/>): eigene Haeuser, Treffpunkte
    /// und Lieferungen der Shop-Apps als runde Zeichen; antippen setzt den
    /// Wegpunkt genau darauf.
    /// </summary>
    public class RioAppKarte : RioHandyApp
    {
        /// <summary>Meter quer ueber das Kartenfenster je Zoomstufe.</summary>
        static readonly float[] Stufen = { 2600f, 1100f, 450f };

        public RectTransform fenster;
        public RawImage bild;
        public RectTransform spieler, pin, kreuz;
        public RioHandyKnopf karteKnopf, kleiner, groesser, mitte, loeschen;
        public Text infoLinks, infoRechts;

        int _stufe = 1;
        Vector2 _mitte = new Vector2(0.5f, 0.5f);
        bool _folgen = true, _bildDa;
        float _meter = -1f;
        bool _gesetzt;
        string _wegTitel;
        readonly List<Image> _marker = new List<Image>();

        public static RioHandyApp Bauen(RioHandyBau b)
        {
            var app = b.AppWurzel<RioAppKarte>("App_Karte", "Karte");
            app.kopfTitel = b.Kopf(app.Rt, "Karte", out app.zurueckKnopf);

            var maske = b.Rund("Fenster", app.Rt, RioHandyFarben.Hex(0x2B5566), 22f);
            maske.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            app.fenster = maske.rectTransform;
            RioHandyBau.Fuellen(app.fenster, 12f, RioHandyBau.KopfHoehe + 2f, 12f, 112f);
            app.karteKnopf = maske.gameObject.AddComponent<RioHandyKnopf>();
            app.bild = b.Roh("Bild", app.fenster, null, Color.white);
            RioHandyBau.Fuellen(app.bild.rectTransform);

            var kreuz = b.Symbol("Kreuz", app.fenster, "Plus", RioHandyFarben.A(RioHandyFarben.SandHell, 0.85f), 30f);
            app.kreuz = kreuz.rectTransform;
            RioHandyBau.Setzen(app.kreuz, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));

            var pin = b.Symbol("Pin", app.fenster, "Pin", RioHandyFarben.Rot, 40f);
            app.pin = pin.rectTransform;
            RioHandyBau.Setzen(app.pin, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.12f), Vector2.zero, new Vector2(40f, 40f));
            var pinRand = pin.gameObject.AddComponent<Outline>();
            pinRand.effectColor = RioHandyFarben.A(RioHandyFarben.SandHell, 0.8f);
            pinRand.effectDistance = new Vector2(1.2f, -1.2f);

            var sp = b.Kreis("Spieler", app.fenster, RioHandyFarben.A(RioHandyFarben.SandHell, 0.95f), 34f);
            app.spieler = sp.rectTransform;
            RioHandyBau.Setzen(app.spieler, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));
            var pfeil = b.Symbol("Pfeil", app.spieler, "Pfeil", RioHandyFarben.Waldgruen, 24f);
            RioHandyBau.Setzen(pfeil.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f),
                               new Vector2(24f, 24f));

            app.infoLinks = b.Schrift("InfoLinks", app.Rt, 15, FontStyle.Normal, TextAnchor.MiddleLeft, RioHandyFarben.Sand);
            RioHandyBau.Unten(app.infoLinks.rectTransform, 76f, 26f, 20f, 120f);
            app.infoRechts = b.Schrift("InfoRechts", app.Rt, 17, FontStyle.Bold, TextAnchor.MiddleRight, RioHandyFarben.SandHell);
            RioHandyBau.Unten(app.infoRechts.rectTransform, 76f, 26f, 200f, 20f);

            float x = 12f;
            app.kleiner = KnopfUnten(b, app.Rt, "Kleiner", null, "Minus", 52f, ref x);
            app.groesser = KnopfUnten(b, app.Rt, "Groesser", null, "Plus", 52f, ref x);
            app.mitte = KnopfUnten(b, app.Rt, "Mitte", "MITTE", null, 108f, ref x);
            app.loeschen = KnopfUnten(b, app.Rt, "Loeschen", "LÖSCHEN", null, 108f, ref x);
            return app;
        }

        static RioHandyKnopf KnopfUnten(RioHandyBau b, RectTransform eltern, string name, string text, string symbol, float breite,
                                        ref float x)
        {
            var k = b.Knopf(name, eltern, new Vector2(breite, 50f), RioHandyFarben.A(RioHandyFarben.Waldgruen, 0.9f), text, symbol,
                            RioHandyFarben.SandHell, 15, 16f);
            RioHandyBau.Setzen(k.Rt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(x, 16f), new Vector2(breite, 50f));
            x += breite + 10f;
            return k;
        }

        protected override void Einrichten()
        {
            kleiner.Gedrueckt += () => Zoomen(-1);
            groesser.Gedrueckt += () => Zoomen(1);
            mitte.Gedrueckt += () => _folgen = true;
            loeschen.Gedrueckt += RioWegpunkt.Loeschen;
            karteKnopf.Gedrueckt += () => WegpunktSetzen(_mitte);
        }

        public override RioHandyKnopf StartFokus => karteKnopf;

        public override void Zeigen()
        {
            _folgen = true;
            _meter = -1f;
            _gesetzt = !RioWegpunkt.Gesetzt;
            if (!_bildDa)
            {
                bild.texture = RioWeltkarte.Bild;
                _bildDa = bild.texture != null;
            }
        }

        void Zoomen(int um)
        {
            _stufe = Mathf.Clamp(_stufe + um, 0, Stufen.Length - 1);
        }

        /// <summary>Ausschnitt der Karte, 0 bis 1, so gross wie das Fenster bei dieser Zoomstufe.</summary>
        Vector2 Ausschnitt()
        {
            var b = RioWeltkarte.Bereich;
            var r = fenster.rect;
            float meterJeEinheit = Stufen[_stufe] / Mathf.Max(1f, r.width);
            return new Vector2(Stufen[_stufe] / b.width, r.height * meterJeEinheit / b.height);
        }

        public override void Jedesbild()
        {
            var groesse = Ausschnitt();
            var figur = Handy.Spieler;
            if (_folgen && figur != null) _mitte = RioWeltkarte.ZuKarte(figur.transform.position);
            // Am Rand bleibt die Karte stehen
            _mitte.x = groesse.x >= 1f ? 0.5f : Mathf.Clamp(_mitte.x, groesse.x * 0.5f, 1f - groesse.x * 0.5f);
            _mitte.y = groesse.y >= 1f ? 0.5f : Mathf.Clamp(_mitte.y, groesse.y * 0.5f, 1f - groesse.y * 0.5f);
            bild.uvRect = new Rect(_mitte - groesse * 0.5f, groesse);

            var r = fenster.rect;
            if (figur != null)
            {
                spieler.anchoredPosition = InsFenster(figur.transform.position, groesse, r, 16f);
                spieler.localRotation = Quaternion.Euler(0f, 0f, -figur.transform.eulerAngles.y);
            }
            MarkerZeigen(groesse, r);
            bool gesetzt = RioWegpunkt.Gesetzt;
            if (pin.gameObject.activeSelf != gesetzt) pin.gameObject.SetActive(gesetzt);
            if (gesetzt) pin.anchoredPosition = InsFenster(RioWegpunkt.Ort, groesse, r, 14f);

            bool kreuzAn = Handy.FokusSichtbar && Handy.Fokus == karteKnopf;
            if (kreuz.gameObject.activeSelf != kreuzAn) kreuz.gameObject.SetActive(kreuzAn);

            // Unterzeile: nur neu, wenn sich die Entfernung (in Schritten) aendert
            if (gesetzt != _gesetzt)
            {
                _gesetzt = gesetzt;
                infoLinks.text = gesetzt ? (string.IsNullOrEmpty(_wegTitel) ? "Wegpunkt" : _wegTitel)
                                         : (Handy.FokusSichtbar ? "A setzt Wegpunkt" : "Tippen setzt Wegpunkt");
                if (!gesetzt) infoRechts.text = "";
                _meter = -1f;
            }
            if (gesetzt && figur != null)
            {
                var weg = RioWegpunkt.Ort - figur.transform.position;
                weg.y = 0f;
                var text = RioHandyTexte.Meter(weg.magnitude);
                if (!ReferenceEquals(infoRechts.text, text)) infoRechts.text = text;
            }
        }

        Vector2 InsFenster(Vector3 welt, Vector2 groesse, Rect r, float rand)
        {
            Vector2 uv = RioWeltkarte.ZuKarte(welt);
            Vector2 p = new Vector2((uv.x - _mitte.x) / groesse.x * r.width, (uv.y - _mitte.y) / groesse.y * r.height);
            p.x = Mathf.Clamp(p.x, -r.width * 0.5f + rand, r.width * 0.5f - rand);
            p.y = Mathf.Clamp(p.y, -r.height * 0.5f + rand, r.height * 0.5f - rand);
            return p;
        }

        void WegpunktSetzen(Vector2 uv)
        {
            if (MarkerGetroffen(uv)) return;
            _wegTitel = null;
            // Unterzeile neu (der Wegpunkt ist gleich gesetzt)
            _gesetzt = false;
            RioWegpunkt.Setzen(RioWeltkarte.ZuWelt(uv));
            Handy.Klang(Handy.Mittel.wegpunkt, 0.9f);
            Rio.Waffenrad.RioHaptik.Stoss(40, 140);
        }

        public override bool Tippen(Vector2 schirm)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(fenster, schirm, null)) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(fenster, schirm, null, out var lokal)) return false;
            var r = fenster.rect;
            var groesse = Ausschnitt();
            var uv = _mitte + new Vector2((lokal.x - r.center.x) / r.width * groesse.x, (lokal.y - r.center.y) / r.height * groesse.y);
            WegpunktSetzen(uv);
            return true;
        }

        // ------------------------------------------------ Marker

        static readonly Color MarkerHaus = RioHandyFarben.Hex(0x4F8A57);
        static readonly Color MarkerTreffen = RioHandyFarben.Hex(0x9A5B5B);
        static readonly Color MarkerLieferung = RioHandyFarben.Hex(0x8A6242);

        void MarkerZeigen(Vector2 groesse, Rect r)
        {
            var alle = RioKartenMarker.Alle;
            while (_marker.Count < alle.Count) _marker.Add(MarkerBauen());
            for (int i = 0; i < _marker.Count; i++)
            {
                var m = _marker[i];
                bool da = i < alle.Count;
                if (m.gameObject.activeSelf != da) m.gameObject.SetActive(da);
                if (!da) continue;
                var mk = alle[i];
                m.rectTransform.anchoredPosition = InsFenster(mk.ort, groesse, r, 20f);
                var farbe = mk.art == RioMarkerArt.Haus ? MarkerHaus : mk.art == RioMarkerArt.Treffpunkt ? MarkerTreffen : MarkerLieferung;
                if (m.color != farbe) m.color = farbe;
                var zeichen = m.transform.GetChild(0).GetComponent<Image>();
                var sp = RioVollbild.Symbol(mk.art == RioMarkerArt.Haus ? "App_Imoveis"
                                            : mk.art == RioMarkerArt.Treffpunkt ? "App_Escort" : "App_Armas");
                if (zeichen.sprite != sp) zeichen.sprite = sp;
            }
        }

        Image MarkerBauen()
        {
            var b = Handy.Bau;
            var grund = b.Kreis("Marker", fenster, MarkerHaus, 36f);
            RioHandyBau.Setzen(grund.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                               new Vector2(36f, 36f));
            var rand = grund.gameObject.AddComponent<Outline>();
            rand.effectColor = RioHandyFarben.A(RioHandyFarben.SandHell, 0.85f);
            rand.effectDistance = new Vector2(1.5f, -1.5f);
            var zeichen = b.Bild("Zeichen", grund.rectTransform, null, RioHandyFarben.SandHell);
            zeichen.preserveAspect = true;
            RioHandyBau.Setzen(zeichen.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                               new Vector2(24f, 24f));
            // Unter Nadel und Figur
            grund.transform.SetSiblingIndex(pin.GetSiblingIndex());
            return grund;
        }

        /// <summary>Getippt nahe einem Marker: Wegpunkt genau darauf (mit seinem Namen).</summary>
        bool MarkerGetroffen(Vector2 uv)
        {
            var alle = RioKartenMarker.Alle;
            if (alle.Count == 0) return false;
            var groesse = Ausschnitt();
            var r = fenster.rect;
            float best = 30f * 30f;
            int treffer = -1;
            for (int i = 0; i < alle.Count; i++)
            {
                var m = RioWeltkarte.ZuKarte(alle[i].ort) - uv;
                var p = new Vector2(m.x / groesse.x * r.width, m.y / groesse.y * r.height);
                if (p.sqrMagnitude < best)
                {
                    best = p.sqrMagnitude;
                    treffer = i;
                }
            }
            if (treffer < 0) return false;
            _wegTitel = alle[treffer].titel;
            // Unterzeile neu (der Wegpunkt ist gleich gesetzt)
            _gesetzt = false;
            RioWegpunkt.Setzen(alle[treffer].ort);
            Handy.Klang(Handy.Mittel.wegpunkt, 0.9f);
            Rio.Waffenrad.RioHaptik.Stoss(40, 140);
            return true;
        }

        public override bool ZiehenAn(Vector2 schirm) =>
            RectTransformUtility.RectangleContainsScreenPoint(fenster, schirm, null);

        public override void Ziehen(Vector2 schritt)
        {
            _folgen = false;
            var r = fenster.rect;
            var groesse = Ausschnitt();
            _mitte -= new Vector2(schritt.x / r.width * groesse.x, schritt.y / r.height * groesse.y);
        }

        public override bool Stick(RioHandyKnopf fokus, Vector2 wert)
        {
            if (fokus != karteKnopf) return false;
            _folgen = false;
            _mitte += wert * Ausschnitt() * (0.7f * Time.unscaledDeltaTime);
            return true;
        }
    }
}
