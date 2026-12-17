using Rio.Ui;
using TMPro;
using UnityEngine;
using Motif = Rio.Handy.RioPanorama.Motif;

namespace Rio.Handy
{
    /// <summary>
    /// RioWave-Wetterseite: sieht aus wie ein echter Wetterdienst, sagt aber
    /// immer dasselbe: "Look outside, you bastard."
    /// </summary>
    public partial class RioAppBrowser
    {
        const string WetterSpruch = "Look outside, you bastard.";
        int _forecast, _weatherDay;
        RioWetterArt _sky;
        TMP_Text _wetter;

        void Wetter()
        {
            _weatherDay = RioUhr.Tag;
            _sky = RioWetter.Jetzt;
            var th = _aktiv.theme;
            Color text = RioUi.Kontrast(th.farben.grund);
            Color akzent = RioUi.Lesbar(th.akzent, th.farben.grund, 3f);
            Textfeld("<b>Rio de Janeiro</b>", 52, text, .005f, .6f, _y, 78);
            Textfeld("Live forecast · 100% accurate*", 28, akzent, .6f, .995f, _y, 78, Rechts);
            _y += 94;
            float h = _hoch ? 330 : 300;
            var mask = Block(_blatt, C(0x0B2147), 0, 1, _y, h, true);
            mask.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = true;
            Artwork(_sky == RioWetterArt.Regen ? Motif.Rain : _sky == RioWetterArt.Bewoelkt ? Motif.Dawn : Motif.Sun, 0, 1, 0, h, 0, mask.transform);
            Block(_blatt, RioUi.A(C(0x082047), .78f), .03f, _hoch ? .97f : .62f, _y + 40, h - 80, true);
            _wetter = Textfeld("", 64, Hell, .055f, _hoch ? .95f : .6f, _y + 52, h - 104);
            _wetter.textWrappingMode = TextWrappingModes.Normal;
            WetterText();
            _y += h + 22;

            string[] tage = { "Today", "Tomorrow", "In two days" };
            for (int i = 0; i < 3; i++)
            {
                int day = i;
                var k = Taste(tage[i] + "\n<size=70%>" + WetterSpruch + "</size>", () => { _forecast = day; Detail(""); },
                    _forecast == day ? th.akzent : C(0xF3F1EC), day / 3f, (day + 1) / 3f, _y, 150, 32);
                k.text.textWrappingMode = TextWrappingModes.Normal;
            }
            _y += 170;
            Textfeld((_forecast == 0 ? "Today" : _forecast == 1 ? "Tomorrow" : "In two days") + ":  <b>" + WetterSpruch + "</b>", 38, text, 0, 1, _y, 70, Center);
            _y += 84;
            for (int i = 0; i < 4; i++)
            {
                float left = i * .25f;
                Block(_blatt, RioUi.A(C(0xFFFFFF), .9f), left + .006f, left + .244f, _y, 96, true);
                var icon = RioUi.Bild("Wetter", _blatt, RioVollbild.Symbol(i % 2 == 0 ? "Sonne" : "Wolke"), C(0x0B3F8F));
                icon.preserveAspect = true;
                Platzieren(icon.rectTransform, left + .012f, left + .07f, _y + 20, 56);
                Textfeld((6 * (i + 1)).ToString("00") + ":00   <b>??°</b>", 28, C(0x0B3F8F), left + .075f, left + .24f, _y, 96);
            }
            _y += 112;
            Textfeld("<i>*Accuracy guaranteed if you actually look outside. Sponsored by Clear Pane Glassworks.</i>", 26, RioUi.A(text, .7f), 0, 1, _y, 56, Center);
            _y += 70;
        }

        void WetterText()
        {
            _minute = RioUhr.Gesamtminuten;
            if (_wetter == null) return;
            if (_weatherDay != RioUhr.Tag || _sky != RioWetter.Jetzt)
            {
                InhaltBauen(_aktiv);
                return;
            }
            _wetter.text = "<size=45%>NOW · " + RioUhr.Text(RioUhr.Minute) + " · " + RioWetter.Temperatur + " °C?</size>\n" + WetterSpruch;
        }
    }
}
