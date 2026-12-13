using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Wetter-App: Uhrzeit, Datum und das Wetter jetzt (gross, mit
    /// Temperatur), darunter der heutige Tag in vier Bloecken (Nacht,
    /// Morgen, Mittag, Abend) und die Vorschau fuer die naechsten drei Tage
    /// (<see cref="RioWetter.Vorhersage"/>). Quer: links jetzt, rechts der Rest.
    /// Alles Anzeige, nichts zum Tippen.
    /// </summary>
    public class RioAppWetter : RioVollbildApp
    {
        const float Rand = 24f, Abstand = 22f;
        static readonly string[] BlockNamen = { "NACHT", "MORGEN", "MITTAG", "ABEND" };
        static readonly string[] BlockZeiten = { "0–6 Uhr", "6–12 Uhr", "12–18 Uhr", "18–24 Uhr" };

        RectTransform _jetzt, _heute, _tage;
        Image _jetztSymbol, _jetztGrund;
        TextMeshProUGUI _uhr, _datum, _temp, _zustand, _sonne, _hinweis, _heuteTitel, _tageTitel;
        readonly Block[] _bloecke = new Block[4];
        readonly Block[] _vorschau = new Block[3];
        int _minute = -1;
        RioWetterArt _art;

        class Block
        {
            public RectTransform rt;
            public Image grund, symbol;
            public TextMeshProUGUI titel, zeile, temp;
        }

        public override string Titel => "Wetter";
        public override string Unterzeile => _unter;
        string _unter = "";
        public override Color Akzent => RioHandyFarben.Hex(0x6FA8C8);

        protected override void Einrichten()
        {
            _jetztGrund = RioUi.Panel("Jetzt", Rt, RioVollbild.Karte, true, 22f);
            _jetzt = _jetztGrund.rectTransform;
            _uhr = RioUi.Text("Uhr", _jetzt, 120f, RioSchrift.Zahl, RioVollbild.Text, TextAlignmentOptions.TopLeft);
            _datum = RioUi.Text("Datum", _jetzt, 34f, RioSchrift.Text, RioVollbild.TextLeise, TextAlignmentOptions.TopLeft);
            _jetztSymbol = RioUi.Bild("Symbol", _jetzt, null, RioVollbild.Text);
            _jetztSymbol.preserveAspect = true;
            _temp = RioUi.Text("Temperatur", _jetzt, 110f, RioSchrift.Zahl, RioVollbild.Text, TextAlignmentOptions.TopRight);
            _zustand = RioUi.Text("Zustand", _jetzt, 40f, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.TopRight);
            _sonne = RioUi.Text("Sonne", _jetzt, 28f, RioSchrift.Text, RioVollbild.TextLeise, TextAlignmentOptions.BottomLeft);
            _hinweis = RioUi.Text("Hinweis", _jetzt, 28f, RioSchrift.Text, RioVollbild.TextLeise, TextAlignmentOptions.BottomRight);

            _heute = RioUi.Kind("Heute", Rt);
            _heuteTitel = RioUi.Text("Titel", _heute, 30f, RioSchrift.Titel, RioVollbild.TextLeise, TextAlignmentOptions.TopLeft);
            for (int i = 0; i < 4; i++) _bloecke[i] = BlockBauen("Block" + i, _heute, false);
            _tage = RioUi.Kind("Tage", Rt);
            _tageTitel = RioUi.Text("Titel", _tage, 30f, RioSchrift.Titel, RioVollbild.TextLeise, TextAlignmentOptions.TopLeft);
            for (int i = 0; i < 3; i++) _vorschau[i] = BlockBauen("Tag" + i, _tage, true);
            _heuteTitel.text = "HEUTE";
            _tageTitel.text = "NÄCHSTE TAGE";
            Anordnen();
        }

        Block BlockBauen(string name, RectTransform eltern, bool gross)
        {
            var b = new Block();
            b.grund = RioUi.Panel(name, eltern, RioVollbild.Karte, true, 18f);
            b.rt = b.grund.rectTransform;
            b.rt.anchorMin = b.rt.anchorMax = b.rt.pivot = new Vector2(0f, 1f);
            b.titel = RioUi.Text("Titel", b.rt, gross ? 34f : 26f, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.Top);
            b.symbol = RioUi.Bild("Symbol", b.rt, null, RioVollbild.Text);
            b.symbol.preserveAspect = true;
            b.zeile = RioUi.Text("Zeile", b.rt, gross ? 28f : 24f, RioSchrift.Text, RioVollbild.TextLeise, TextAlignmentOptions.Top);
            b.temp = RioUi.Text("Temp", b.rt, gross ? 40f : 30f, RioSchrift.Zahl, RioVollbild.Text, TextAlignmentOptions.Bottom);
            return b;
        }

        public override void GroesseGeaendert() => Anordnen();

        void Anordnen()
        {
            if (_jetzt == null) return;
            var r = Rt.rect;
            bool quer = r.width > r.height * 1.15f;
            float w = quer ? r.width * 0.42f : r.width - 2f * Rand;
            float jetztH = quer ? r.height - 2f * Rand : 520f;
            Platz(_jetzt, Rand, Rand, w, jetztH);

            float rx = quer ? Rand + w + Abstand : Rand;
            float rw = quer ? r.width - rx - Rand : w;
            float y = quer ? Rand : Rand + jetztH + Abstand;
            float heuteH = quer ? (r.height - 2f * Rand - Abstand) * 0.42f : 300f;
            Platz(_heute, rx, y, rw, heuteH);
            y += heuteH + Abstand;
            float tageH = quer ? r.height - y - Rand : Mathf.Min(460f, r.height - y - Rand);
            Platz(_tage, rx, y, rw, tageH);

            // Jetzt: Uhr und Datum oben, darunter Symbol links und Temperatur/Zustand rechts, unten Sonne und Regenrisiko
            Platz(_uhr.rectTransform, 34f, 26f, w - 68f, 130f);
            Platz(_datum.rectTransform, 38f, 158f, w - 76f, 44f);
            float mitteOben = 220f, mitteH = Mathf.Max(120f, jetztH - mitteOben - 96f);
            float sym = Mathf.Min(mitteH, w * 0.42f, 240f);
            float mitte = mitteOben + mitteH * 0.5f;
            Platz(_jetztSymbol.rectTransform, 34f, mitte - sym * 0.5f, sym, sym);
            Platz(_temp.rectTransform, 34f + sym, mitte - 92f, w - 68f - sym, 120f);
            Platz(_zustand.rectTransform, 34f + sym, mitte + 30f, w - 68f - sym, 50f);
            Platz(_sonne.rectTransform, 38f, jetztH - 74f, w * 0.55f, 44f);
            Platz(_hinweis.rectTransform, w * 0.45f, jetztH - 74f, w * 0.55f - 38f, 44f);

            Reihe(_heute, _heuteTitel, _bloecke, rw, heuteH);
            Reihe(_tage, _tageTitel, _vorschau, rw, tageH);
            _minute = -1;
        }

        static void Reihe(RectTransform eltern, TextMeshProUGUI titel, Block[] bloecke, float breite, float hoehe)
        {
            Platz(titel.rectTransform, 6f, 0f, breite, 40f);
            int n = bloecke.Length;
            float bw = (breite - (n - 1) * 18f) / n, bh = hoehe - 52f;
            bool gross = n == 3;
            for (int i = 0; i < n; i++)
            {
                var b = bloecke[i];
                Platz(b.rt, i * (bw + 18f), 52f, bw, bh);
                float sym = Mathf.Min(bw * 0.5f, bh * (gross ? 0.36f : 0.4f));
                Platz(b.titel.rectTransform, 8f, 16f, bw - 16f, 44f);
                Platz(b.zeile.rectTransform, 8f, gross ? 58f : 50f, bw - 16f, 36f);
                Platz(b.symbol.rectTransform, (bw - sym) * 0.5f, gross ? 104f : 88f, sym, sym);
                Platz(b.temp.rectTransform, 8f, bh - 66f, bw - 16f, 54f);
            }
        }

        static void Platz(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------ Fuellen

        public override void Zeigen() => _minute = -1;

        public override void Jedesbild()
        {
            int m = RioUhr.Gesamtminuten;
            var art = RioWetter.Jetzt;
            if (m == _minute && art == _art) return;
            _minute = m;
            _art = art;
            Fuellen();
        }

        void Fuellen()
        {
            var d = RioWetterDaten.Da;
            int tag = RioUhr.Tag, minute = RioUhr.Minute;
            float stunde = minute / 60f;
            bool nacht = stunde < d.sonnenaufgang || stunde >= d.sonnenuntergang;
            var jetzt = RioWetter.Jetzt;

            _unter = "Rio de Janeiro · " + RioWetter.Name(jetzt) + " · " + RioWetter.Temperatur + " °C";
            _uhr.text = RioUhr.Text(minute);
            _datum.text = RioUhr.Datum;
            _jetztSymbol.sprite = RioVollbild.Symbol(RioWetter.Symbol(jetzt, nacht));
            _jetztSymbol.color = Farbe(jetzt, nacht);
            _temp.text = RioWetter.Temperatur + "°";
            _zustand.text = (jetzt == RioWetterArt.Sonne && nacht ? "Klar" : RioWetter.Name(jetzt)).ToUpperInvariant();
            _sonne.text = "Aufgang " + Uhrzeit(d.sonnenaufgang) + " · Untergang " + Uhrzeit(d.sonnenuntergang);
            var heute = RioWetter.Vorhersage(tag);
            _hinweis.text = "Regenrisiko heute " + heute.regen + " %";
            _jetztGrund.color = Color.Lerp(RioVollbild.Karte, Farbe(jetzt, nacht), 0.08f);

            int jetztBlock = minute / RioWetter.BlockMinuten;
            for (int i = 0; i < 4; i++)
            {
                var b = _bloecke[i];
                var a = RioWetter.Bei(tag * 1440 + i * RioWetter.BlockMinuten + RioWetter.BlockMinuten / 2);
                if (i == jetztBlock) a = jetzt;
                bool n = i == 0;
                b.titel.text = BlockNamen[i];
                b.zeile.text = BlockZeiten[i];
                b.symbol.sprite = RioVollbild.Symbol(RioWetter.Symbol(a, n));
                b.symbol.color = Farbe(a, n);
                b.temp.text = i == jetztBlock ? "JETZT" : RioWetter.Name(a);
                b.temp.fontSize = 26f;
                b.grund.color = i == jetztBlock ? RioVollbild.KarteHell : i < jetztBlock ? RioUi.A(RioVollbild.Karte, 0.6f) : RioVollbild.Karte;
            }
            for (int i = 0; i < 3; i++)
            {
                var b = _vorschau[i];
                var v = RioWetter.Vorhersage(tag + 1 + i);
                b.titel.text = i == 0 ? "MORGEN" : RioUhr.Wochentag(tag + 1 + i).ToUpperInvariant();
                b.zeile.text = RioUhr.Tagesdatum(tag + 1 + i) + " · Regen " + v.regen + " %";
                b.symbol.sprite = RioVollbild.Symbol(RioWetter.Symbol(v.art));
                b.symbol.color = Farbe(v.art, false);
                b.temp.text = v.hoechst + "° <color=#D8C3A0><size=80%>" + v.tiefst + "°</size></color>";
            }
        }

        static Color Farbe(RioWetterArt a, bool nacht) =>
            a == RioWetterArt.Sonne ? (nacht ? RioHandyFarben.Hex(0xC9D6F2) : RioHandyFarben.Hex(0xF2C14E))
            : a == RioWetterArt.Bewoelkt ? RioHandyFarben.Hex(0xD9DED6) : RioHandyFarben.Hex(0x8CC0E0);

        static string Uhrzeit(float stunde) => RioUhr.Text(Mathf.RoundToInt(stunde * 60f));
    }
}
