using System.Collections.Generic;
using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Radio-App: oben der laufende Sender (Frequenz, Name, Titel, Balken
    /// nach dem echten Klang), darunter Sender zurueck / Play-Pause / Sender
    /// vor und die Lautstaerke, unten (quer: rechts) die Liste der Sender.
    /// Das Radio selbst (<see cref="RioRadio"/>) laeuft weiter, wenn die App
    /// zu ist. Q/E bzw. LB/RB wechseln den Sender.
    /// </summary>
    public class RioAppRadio : RioVollbildApp
    {
        [Tooltip("Die Sender (Assets/RioHandy/Shops/Radio).")]
        public RioRadioSender[] sender = new RioRadioSender[0];

        const float Rand = 24f, Abstand = 22f, KnopfH = 150f, LautH = 112f, ZeileH = 150f;
        const int Balken = 24;

        RectTransform _jetzt, _logoRt, _balkenRt;
        Image _logo, _jetztGrund;
        TextMeshProUGUI _frequenz, _name, _genre, _titel, _status, _lautText;
        GameObject _schild;
        RioKnopf _zurueck, _play, _vor, _leiser, _lauter;
        Image _lautFuellung;
        RectTransform _lautSpur;
        readonly Image[] _balken = new Image[Balken];
        readonly float[] _hoehe = new float[Balken];
        readonly float[] _spektrum = new float[256];
        RioHandyListe _liste;
        readonly List<Zeile> _zeilen = new List<Zeile>();
        bool _neu = true;

        class Zeile
        {
            public RectTransform rt;
            public Image grund, kreis;
            public TextMeshProUGUI frequenz, name, genre, laeuft;
            public RioHandyKnopf knopf;
        }

        public override string Titel => "Radio";
        public override string Unterzeile => RioRadio.An && RioRadio.Aktuell != null
            ? "Playing: " + RioRadio.Aktuell.anzeigeName + " · " + RioRadio.Aktuell.frequenz
            : "Off · keeps playing when the app is closed";
        public override Color Akzent => RioRadio.Aktuell != null ? Color.Lerp(RioRadio.Aktuell.farbe, Color.white, 0.15f) : base.Akzent;
        public override RioHandyKnopf StartFokus => _play?.rt.GetComponent<RioHandyKnopf>();

        public override void Hintergrund() => RioRadio.Einrichten(sender);

        void OnDestroy() => RioRadio.Geaendert -= Neu;

        void Neu() => _neu = true;

        // ------------------------------------------------ Aufbau

        protected override void Einrichten()
        {
            RioRadio.Einrichten(sender);
            RioRadio.Geaendert += Neu;

            _jetztGrund = RioUi.Panel("Jetzt", Rt, RioVollbild.Karte, true, 22f);
            _jetzt = _jetztGrund.rectTransform;
            _logo = RioUi.Bild("Logo", _jetzt, RioUi.Kreis, Color.white);
            _logoRt = _logo.rectTransform;
            _frequenz = RioUi.Text("Frequenz", _logoRt, 46f, RioSchrift.Zahl, RioVollbild.Text);
            RioUi.Strecken(_frequenz.rectTransform, 10f);
            _frequenz.textWrappingMode = TextWrappingModes.Normal;
            _frequenz.lineSpacing = -12f;
            _name = RioUi.Text("Name", _jetzt, 64f, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.TopLeft);
            _name.overflowMode = TextOverflowModes.Ellipsis;
            _genre = RioUi.Text("Genre", _jetzt, 32f, RioSchrift.Text, RioVollbild.TextLeise, TextAlignmentOptions.TopLeft);
            _titel = RioUi.Text("Titel", _jetzt, 34f, RioSchrift.Text, RioVollbild.Text, TextAlignmentOptions.TopLeft);
            _titel.overflowMode = TextOverflowModes.Ellipsis;
            _status = RioUi.Text("Status", _jetzt, 26f, RioSchrift.Titel, RioVollbild.Gruen, TextAlignmentOptions.TopLeft);
            _schild = SchildBauen(_jetzt);
            _balkenRt = RioUi.Kind("Balken", _jetzt);
            for (int i = 0; i < Balken; i++)
            {
                _balken[i] = RioUi.Flaeche("B" + i, _balkenRt, RioVollbild.Gruen, 4f);
                var r = _balken[i].rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0f);
            }

            _zurueck = RioVollbild.KnopfMitTreffer("SenderZurueck", Rt, RioVollbild.Braun, null, RioVollbild.Symbol("Links"), 30f, 56f);
            _play = RioVollbild.KnopfMitTreffer("Play", Rt, RioVollbild.Gruen, null, RioVollbild.Symbol("Play"), 30f, 70f);
            _vor = RioVollbild.KnopfMitTreffer("SenderVor", Rt, RioVollbild.Braun, null, RioVollbild.Symbol("Rechts"), 30f, 56f);
            _zurueck.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => RioRadio.Wechseln(-1);
            _vor.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => RioRadio.Wechseln(1);
            _play.rt.GetComponent<RioHandyKnopf>().Gedrueckt += RioRadio.Umschalten;

            _leiser = RioVollbild.KnopfMitTreffer("Leiser", Rt, RioVollbild.Karte, null, RioVollbild.Symbol("Minus"), 30f, 44f);
            _lauter = RioVollbild.KnopfMitTreffer("Lauter", Rt, RioVollbild.Karte, null, RioVollbild.Symbol("Plus"), 30f, 44f);
            _leiser.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => RioRadio.LautstaerkeSetzen(Stufe(RioRadio.Lautstaerke - 0.1f));
            _lauter.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => RioRadio.LautstaerkeSetzen(Stufe(RioRadio.Lautstaerke + 0.1f));
            _lautSpur = RioUi.Balken("Lautstaerke", Rt, out _lautFuellung).rectTransform;
            _lautText = RioUi.Text("Prozent", Rt, 34f, RioSchrift.Zahl, RioVollbild.Text, TextAlignmentOptions.Right);

            _liste = RioVollbild.Liste("Sender", Rt);
            for (int i = 0; i < sender.Length; i++) _zeilen.Add(ZeileBauen(i));

            Anordnen();
        }

        static float Stufe(float v) => Mathf.Round(Mathf.Clamp01(v) * 10f) / 10f;

        static GameObject SchildBauen(RectTransform eltern)
        {
            var schild = RioUi.Flaeche("Platzhalter", eltern, new Color(0.04f, 0.07f, 0.05f, 0.78f), 8f);
            var rt = schild.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-18f, -18f);
            rt.sizeDelta = new Vector2(300f, 40f);
            var t = RioUi.Text("Text", rt, 22f, RioSchrift.Titel, RioHandyFarben.Hex(0xF2C14E));
            RioUi.Strecken(t.rectTransform);
            t.text = "PLACEHOLDER TRACK";
            return schild.gameObject;
        }

        Zeile ZeileBauen(int i)
        {
            var z = new Zeile();
            z.grund = RioUi.Panel("Sender" + i, _liste.inhalt, RioVollbild.Karte, true, 18f);
            z.rt = z.grund.rectTransform;
            z.rt.anchorMin = new Vector2(0f, 1f);
            z.rt.anchorMax = new Vector2(1f, 1f);
            z.rt.pivot = new Vector2(0.5f, 1f);
            z.knopf = z.grund.gameObject.AddComponent<RioHandyKnopf>();
            z.knopf.flaeche = z.grund;
            int n = i;
            z.knopf.Gedrueckt += () => RioRadio.Waehlen(n);
            z.kreis = RioUi.Bild("Kreis", z.rt, RioUi.Kreis, Color.white);
            RioUi.Platz(z.kreis.rectTransform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(110f, 110f));
            z.frequenz = RioUi.Text("Frequenz", z.kreis.rectTransform, 26f, RioSchrift.Zahl, RioVollbild.Text);
            RioUi.Strecken(z.frequenz.rectTransform, 6f);
            z.frequenz.textWrappingMode = TextWrappingModes.Normal;
            z.frequenz.lineSpacing = -14f;
            z.name = RioUi.Text("Name", z.rt, 40f, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.TopLeft);
            z.name.overflowMode = TextOverflowModes.Ellipsis;
            RioUi.Platz(z.name.rectTransform, new Vector2(0f, 1f), new Vector2(156f, -26f), new Vector2(560f, 50f));
            z.genre = RioUi.Text("Genre", z.rt, 28f, RioSchrift.Text, RioVollbild.TextLeise, TextAlignmentOptions.TopLeft);
            z.genre.overflowMode = TextOverflowModes.Ellipsis;
            RioUi.Platz(z.genre.rectTransform, new Vector2(0f, 1f), new Vector2(156f, -80f), new Vector2(560f, 40f));
            z.laeuft = RioUi.Text("Laeuft", z.rt, 26f, RioSchrift.Titel, RioVollbild.Gruen, TextAlignmentOptions.Right);
            RioUi.Platz(z.laeuft.rectTransform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(180f, 40f));
            return z;
        }

        // ------------------------------------------------ Anordnen

        public override void GroesseGeaendert() => Anordnen();

        void Anordnen()
        {
            if (_jetzt == null) return;
            var r = Rt.rect;
            bool quer = r.width > r.height * 1.15f;
            float links = Rand, breite = quer ? r.width * 0.5f - Rand - Abstand * 0.5f : r.width - 2f * Rand;
            float jetztH = quer ? r.height - 2f * Rand - KnopfH - LautH - 2f * Abstand : 470f;

            Oben(_jetzt, links, Rand, breite, jetztH);
            float y = Rand + jetztH + Abstand;
            float kb = (breite - 2f * Abstand) / 3f;
            Oben(_zurueck.rt, links, y, kb, KnopfH);
            Oben(_play.rt, links + kb + Abstand, y, kb, KnopfH);
            Oben(_vor.rt, links + 2f * (kb + Abstand), y, kb, KnopfH);
            y += KnopfH + Abstand;
            Oben(_leiser.rt, links, y, LautH, LautH);
            Oben(_lauter.rt, links + breite - LautH, y, LautH, LautH);
            float spurB = breite - 2f * LautH - 2f * Abstand - 120f;
            Oben(_lautSpur, links + LautH + Abstand, y + LautH * 0.5f - 14f, spurB, 28f);
            Oben(_lautText.rectTransform, links + LautH + Abstand + spurB, y, 110f, LautH);

            // Liste: hochkant unten, quer rechts
            var lr = _liste.Rt;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            if (quer)
            {
                lr.offsetMin = new Vector2(r.width * 0.5f + Abstand * 0.5f, 0f);
                lr.offsetMax = new Vector2(-Rand, -Rand + 14f);
            }
            else
            {
                lr.offsetMin = new Vector2(Rand, 0f);
                lr.offsetMax = new Vector2(-Rand, -(y + LautH + Abstand - 14f));
            }
            float zy = 14f;
            foreach (var z in _zeilen)
            {
                z.rt.offsetMin = new Vector2(0f, 0f);
                z.rt.offsetMax = new Vector2(0f, 0f);
                z.rt.sizeDelta = new Vector2(0f, ZeileH);
                z.rt.anchoredPosition = new Vector2(0f, -zy);
                zy += ZeileH + 16f;
            }
            _liste.Hoehe(zy + 120f);

            // Im Jetzt-Feld: Logo links, Texte rechts, Balken unten
            float logo = Mathf.Min(jetztH - 150f, 260f);
            RioUi.Platz(_logoRt, new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(logo, logo));
            float tx = 30f + logo + 34f, tb = breite - tx - 30f;
            RioUi.Platz(_name.rectTransform, new Vector2(0f, 1f), new Vector2(tx, -34f), new Vector2(tb, 76f));
            RioUi.Platz(_genre.rectTransform, new Vector2(0f, 1f), new Vector2(tx, -112f), new Vector2(tb, 44f));
            RioUi.Platz(_titel.rectTransform, new Vector2(0f, 1f), new Vector2(tx, -164f), new Vector2(tb, 46f));
            RioUi.Platz(_status.rectTransform, new Vector2(0f, 1f), new Vector2(tx, -218f), new Vector2(tb, 40f));
            _balkenRt.anchorMin = new Vector2(0f, 0f);
            _balkenRt.anchorMax = new Vector2(1f, 0f);
            _balkenRt.pivot = new Vector2(0.5f, 0f);
            _balkenRt.offsetMin = new Vector2(30f, 26f);
            _balkenRt.offsetMax = new Vector2(-30f, 26f + 100f);
            _balkenRt.sizeDelta = new Vector2(-60f, 100f);
            float bw = (breite - 60f) / Balken;
            for (int i = 0; i < Balken; i++)
            {
                var b = _balken[i].rectTransform;
                b.anchoredPosition = new Vector2(i * bw + 3f, 0f);
                b.sizeDelta = new Vector2(bw - 6f, 8f);
            }
            _neu = true;
        }

        static void Oben(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------ Zeigen

        public override void Zeigen()
        {
            _neu = true;
            _liste.NachOben();
        }

        public override void Reiter(int richtung)
        {
            RioRadio.Wechseln(richtung);
            Host.Klick(0.4f);
        }

        public override void Jedesbild()
        {
            if (_neu) Fuellen();
            Balkenzeigen();
        }

        void Fuellen()
        {
            _neu = false;
            var s = RioRadio.Aktuell;
            bool an = RioRadio.An;
            var farbe = s != null ? s.farbe : RioVollbild.Gruen;
            _logo.color = farbe;
            _frequenz.text = s != null ? s.frequenz.Replace(" ", "\n") : "--";
            _name.text = s != null ? s.anzeigeName : "No station";
            _genre.text = s != null ? s.genre : "";
            _titel.text = an ? "♪ " + RioRadio.TitelJetzt : "Radio is off";
            _status.text = an ? (RioRadio.ImAuto ? "PLAYING · IN CAR" : "PLAYING") : "OFF";
            _status.color = an ? RioVollbild.Gruen : RioVollbild.TextLeise;
            _schild.SetActive(s != null && s.istPlatzhalter);
            _play.icon.sprite = RioVollbild.Symbol(an ? "Pause" : "Play");
            RioVollbild.KnopfFarbe(_play, an ? RioVollbild.Braun : RioVollbild.Gruen);
            foreach (var b in _balken) b.color = RioHandyFarben.A(Color.Lerp(farbe, Color.white, 0.25f), 0.9f);

            float laut = RioRadio.Lautstaerke;
            RioUi.Fuellen(_lautFuellung, laut);
            _lautFuellung.color = Color.Lerp(farbe, Color.white, 0.2f);
            _lautText.text = Mathf.RoundToInt(laut * 100f) + " %";
            RioVollbild.KnopfAn(_leiser, laut > 0.001f);
            RioVollbild.KnopfAn(_lauter, laut < 0.999f);

            for (int i = 0; i < _zeilen.Count; i++)
            {
                var z = _zeilen[i];
                var e = i < sender.Length ? sender[i] : null;
                if (e == null)
                {
                    z.rt.gameObject.SetActive(false);
                    continue;
                }
                bool aktiv = i == RioRadio.Index;
                z.kreis.color = e.farbe;
                z.frequenz.text = e.frequenz.Replace(" ", "\n");
                z.name.text = e.anzeigeName;
                z.genre.text = e.genre;
                z.laeuft.text = aktiv ? (an ? "PLAYING" : "SELECTED") : "";
                z.grund.color = aktiv ? RioVollbild.KarteHell : RioVollbild.Karte;
            }
            Host.FokusPruefen();
        }

        void Balkenzeigen()
        {
            bool da = RioRadio.An && RioRadio.Spektrum(_spektrum);
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < Balken; i++)
            {
                float ziel = 0f;
                if (da)
                {
                    // Logarithmisch: tiefe Baender schmal, hohe breit
                    int von = Mathf.FloorToInt(Mathf.Pow(2f, i * 6f / Balken)) - 1;
                    int bis = Mathf.Min(_spektrum.Length, Mathf.FloorToInt(Mathf.Pow(2f, (i + 1) * 6f / Balken)));
                    float s = 0f;
                    for (int k = von; k < Mathf.Max(von + 1, bis); k++) s = Mathf.Max(s, _spektrum[k]);
                    ziel = Mathf.Clamp01(Mathf.Sqrt(s) * (1.6f + i * 0.08f));
                }
                _hoehe[i] = ziel > _hoehe[i] ? Mathf.Lerp(_hoehe[i], ziel, dt * 22f) : Mathf.MoveTowards(_hoehe[i], ziel, dt * 1.6f);
                var b = _balken[i].rectTransform;
                b.sizeDelta = new Vector2(b.sizeDelta.x, 8f + _hoehe[i] * 92f);
            }
        }
    }
}
