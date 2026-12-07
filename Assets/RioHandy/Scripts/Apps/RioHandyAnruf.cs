using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Der Anruf-Bildschirm: Bild und Name des Kontakts, Zustand, das
    /// Gespraech als Untertitel (Sprecher und Zeile, aus einem RioDialog).
    ///
    /// Ablauf: eingehend (klingelt, vibriert; annehmen oder ablehnen, nach
    /// 25 s verpasst) oder waehlt (selbst angerufen; nach ein paar Sekunden
    /// geht der Kontakt ran, wenn er einen Dialog hat) → laeuft (Zeile fuer
    /// Zeile, Gespraechsdauer) → beendet (kurz stehen, dann zurueck).
    /// Zurueck heisst hier ablehnen oder auflegen.
    ///
    /// Meldet sich bei RioHandyEreignisse (AngenommenMelden, BeendetMelden),
    /// damit Missionen wissen, ob rangegangen wurde.
    /// </summary>
    public class RioHandyAnruf : RioHandyApp
    {
        public enum Zustand { Frei, Eingehend, Waehlt, Laeuft, Beendet }

        const float KlingelnMax = 25f, Rangehen = 3.2f, EndeStehen = 1.3f, Puls = 1.3f;

        public Image bild, ring;
        public Text kontaktName, status, sprecher, zeile;
        public RectTransform untertitel;
        public RioHandyKnopf annehmen, ablehnen, auflegen;

        public Zustand Lage { get; private set; }

        /// <summary>Klingelt, waehlt oder laeuft.</summary>
        public bool Aktiv => Lage == Zustand.Eingehend || Lage == Zustand.Waehlt || Lage == Zustand.Laeuft;

        public RioKontakt Kontakt => _k;

        RioKontakt _k;
        RioDialog _d;
        int _zeileNr = -1, _sekunde = -1;
        float _seit, _zeileBis, _endeBis, _naechsterPuls;

        public static RioHandyApp Bauen(RioHandyBau b)
        {
            var app = b.AppWurzel<RioHandyAnruf>("Anruf", "Anruf");
            var rt = app.Rt;
            var tint = b.Bild("Grund", rt, null, RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.6f));
            RioHandyBau.Fuellen(tint.rectTransform, 0f, -44f, 0f, -64f);

            app.ring = b.Kreis("Ring", rt, RioHandyFarben.A(RioHandyFarben.Blattgruen, 0.35f), 192f);
            RioHandyBau.Setzen(app.ring.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -126f),
                               new Vector2(192f, 192f));
            app.bild = b.Bild("Bild", rt, null, Color.white);
            app.bild.preserveAspect = true;
            RioHandyBau.Setzen(app.bild.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -126f),
                               new Vector2(164f, 164f));
            app.kontaktName = b.Schrift("Name", rt, 36, FontStyle.Bold, TextAnchor.MiddleCenter, RioHandyFarben.SandHell);
            RioHandyBau.Oben(app.kontaktName.rectTransform, 232f, 46f);
            app.status = b.Schrift("Status", rt, 24, FontStyle.Normal, TextAnchor.MiddleCenter, RioHandyFarben.Sand);
            RioHandyBau.Oben(app.status.rectTransform, 280f, 32f);

            var karte = b.Karte("Untertitel", rt, 0.62f, 20f);
            app.untertitel = karte.rectTransform;
            RioHandyBau.Oben(app.untertitel, 328f, 196f, 16f, 16f);
            app.sprecher = b.Schrift("Sprecher", app.untertitel, 20, FontStyle.Bold, TextAnchor.UpperLeft, RioHandyFarben.Blattgruen);
            RioHandyBau.Oben(app.sprecher.rectTransform, 14f, 26f, 20f, 20f);
            app.zeile = b.Schrift("Zeile", app.untertitel, 24, FontStyle.Normal, TextAnchor.UpperLeft, RioHandyFarben.SandHell, true);
            RioHandyBau.Fuellen(app.zeile.rectTransform, 20f, 46f, 20f, 12f);
            app.untertitel.gameObject.SetActive(false);

            app.ablehnen = b.KreisKnopf("Ablehnen", rt, 96f, RioHandyFarben.Rot, "Auflegen", RioHandyFarben.SandHell, 0.55f);
            RioHandyBau.Setzen(app.ablehnen.Rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-100f, 36f),
                               new Vector2(96f, 96f));
            app.annehmen = b.KreisKnopf("Annehmen", rt, 96f, RioHandyFarben.Blattgruen, "Hoerer", RioHandyFarben.SandHell, 0.55f);
            RioHandyBau.Setzen(app.annehmen.Rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(100f, 36f),
                               new Vector2(96f, 96f));
            app.auflegen = b.KreisKnopf("Auflegen", rt, 96f, RioHandyFarben.Rot, "Auflegen", RioHandyFarben.SandHell, 0.55f);
            RioHandyBau.Setzen(app.auflegen.Rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f),
                               new Vector2(96f, 96f));
            return app;
        }

        protected override void Einrichten()
        {
            annehmen.Gedrueckt += Annehmen;
            ablehnen.Gedrueckt += () => Beenden(true);
            auflegen.Gedrueckt += () => Beenden(Lage == Zustand.Waehlt);
            Knoepfe_(Zustand.Frei);
        }

        public override RioHandyKnopf StartFokus => Lage == Zustand.Eingehend ? annehmen : auflegen;

        // ------------------------------------------------ Ablauf

        /// <summary>Ein Kontakt ruft an.</summary>
        public void Eingehend(RioKontakt k, RioDialog d)
        {
            Anfang(k, d, Zustand.Eingehend, "Ruft an …");
            Handy.Schleife(Handy.Mittel.klingelton);
            _naechsterPuls = 0f;
        }

        /// <summary>Der Spieler ruft an.</summary>
        public void Waehlen(RioKontakt k)
        {
            Anfang(k, k.anrufDialog, Zustand.Waehlt, "Wählt …");
            Handy.Schleife(Handy.Mittel.waehlen);
        }

        void Anfang(RioKontakt k, RioDialog d, Zustand lage, string text)
        {
            _k = k;
            _d = d;
            _seit = 0f;
            _zeileNr = -1;
            _sekunde = -1;
            bild.sprite = k.bild;
            bild.enabled = k.bild != null;
            kontaktName.text = k.anzeigeName;
            status.text = text;
            untertitel.gameObject.SetActive(false);
            Knoepfe_(lage);
        }

        void Annehmen()
        {
            if (Lage != Zustand.Eingehend && Lage != Zustand.Waehlt) return;
            Handy.Schleife(null);
            _seit = 0f;
            _sekunde = -1;
            Knoepfe_(Zustand.Laeuft);
            RioHandyEreignisse.AngenommenMelden(_k);
            NaechsteZeile();
        }

        void NaechsteZeile()
        {
            _zeileNr++;
            if (_d == null || _d.zeilen == null || _zeileNr >= _d.zeilen.Length)
            {
                Handy.Sprechen(null);
                // Nach der letzten Zeile legt der Kontakt auf
                _zeileBis = float.MaxValue;
                _endeBis = _seit + (_d == null || _d.zeilen == null || _d.zeilen.Length == 0 ? 2f : 0.9f);
                return;
            }
            var z = _d.zeilen[_zeileNr];
            untertitel.gameObject.SetActive(true);
            sprecher.text = z.ich ? "Du" : _k.anzeigeName;
            sprecher.color = z.ich ? RioHandyFarben.Sand : RioHandyFarben.Blattgruen;
            zeile.text = z.text;
            Handy.Sprechen(z.ton);
            _zeileBis = _seit + RioDialog.Dauer(z);
            _endeBis = float.MaxValue;
        }

        /// <summary>Ablehnen (klingelt) oder auflegen (laeuft).</summary>
        void Beenden(bool abgelehnt, string text = "Anruf beendet")
        {
            if (!Aktiv) return;
            Handy.Schleife(null);
            Handy.Sprechen(null);
            Handy.Klang(Handy.Mittel.auflegen, 0.8f);
            status.text = text;
            Knoepfe_(Zustand.Beendet);
            _seit = 0f;
            RioHandyEreignisse.BeendetMelden(_k, abgelehnt);
        }

        /// <summary>Sofort vorbei, ohne Endbildschirm (Handy wird zugeklappt).</summary>
        public void Abbrechen()
        {
            if (Aktiv)
            {
                bool abgelehnt = Lage != Zustand.Laeuft;
                Handy.Schleife(null);
                Handy.Sprechen(null);
                Handy.Klang(Handy.Mittel.auflegen, 0.8f);
                RioHandyEreignisse.BeendetMelden(_k, abgelehnt);
            }
            Knoepfe_(Zustand.Frei);
        }

        public override bool Zurueck()
        {
            if (Lage == Zustand.Eingehend) Beenden(true);
            else if (Lage == Zustand.Waehlt) Beenden(true);
            else if (Lage == Zustand.Laeuft) Beenden(false);
            return true;
        }

        void Update()
        {
            if (Lage == Zustand.Frei) return;
            float dt = Time.unscaledDeltaTime;
            _seit += dt;
            switch (Lage)
            {
                case Zustand.Eingehend:
                    if (_seit >= _naechsterPuls)
                    {
                        _naechsterPuls = _seit + Puls;
                        RioHaptik.Stoss(380, 170);
                    }
                    float p = 1f + 0.08f * Mathf.Sin(_seit * 7f);
                    ring.rectTransform.localScale = new Vector3(p, p, 1f);
                    if (_seit >= KlingelnMax) Beenden(true, "Verpasst");
                    break;
                case Zustand.Waehlt:
                    if (_seit >= Rangehen)
                    {
                        if (_d != null && _d.zeilen != null && _d.zeilen.Length > 0) Annehmen();
                        else Beenden(true, "Keine Antwort");
                    }
                    break;
                case Zustand.Laeuft:
                    int s = Mathf.FloorToInt(_seit);
                    if (s != _sekunde)
                    {
                        _sekunde = s;
                        status.text = RioHandyTexte.Dauer(s);
                    }
                    if (_seit >= _zeileBis) NaechsteZeile();
                    if (_seit >= _endeBis) Beenden(false);
                    break;
                case Zustand.Beendet:
                    if (_seit >= EndeStehen)
                    {
                        Knoepfe_(Zustand.Frei);
                        Handy.AnrufVorbei();
                    }
                    break;
            }
        }

        void Knoepfe_(Zustand lage)
        {
            Lage = lage;
            bool eingehend = lage == Zustand.Eingehend;
            bool laeuft = lage == Zustand.Waehlt || lage == Zustand.Laeuft;
            if (annehmen.gameObject.activeSelf != eingehend) annehmen.gameObject.SetActive(eingehend);
            if (ablehnen.gameObject.activeSelf != eingehend) ablehnen.gameObject.SetActive(eingehend);
            if (auflegen.gameObject.activeSelf != laeuft) auflegen.gameObject.SetActive(laeuft);
            ring.color = RioHandyFarben.A(lage == Zustand.Beendet ? RioHandyFarben.Rot : RioHandyFarben.Blattgruen, 0.35f);
            if (!eingehend) ring.rectTransform.localScale = Vector3.one;
            KnoepfeNeu();
            if (Handy != null && Handy.Vorn == this) Handy.FokusAuf(StartFokus);
        }
    }
}
