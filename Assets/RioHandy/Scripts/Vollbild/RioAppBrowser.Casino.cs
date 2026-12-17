using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// RioWave-Casino: Chips mit Bargeld oder Banco einzahlen, Slots und Roulette
    /// spielen (man verliert fast immer), auf die Banco auszahlen. Nur fiktives
    /// Ingame-Geld. Bonus-Spam inklusive.
    /// </summary>
    public partial class RioAppBrowser
    {
        static string ChipsKey => RioGeld.Profil + "Rio.Casino.Chips";
        /// <summary>Chips im Casino (in R$), gespeichert.</summary>
        static int CasinoChips => PlayerPrefs.GetInt(ChipsKey, 0);

        static void ChipsSetzen(int n)
        {
            PlayerPrefs.SetInt(ChipsKey, Mathf.Max(0, n));
            PlayerPrefs.Save();
        }

        // Gewinnchancen (absichtlich mies)
        const float SlotGewinn = 0.12f, SlotJackpot = 0.01f, RouletteFarbe = 0.30f, RouletteGruen = 0.02f;
        static readonly int[] Einsaetze = { 10, 50, 100 };
        static readonly RioNetGrafik.Form[] Symbole =
            { RioNetGrafik.Form.Stern, RioNetGrafik.Form.Herz, RioNetGrafik.Form.Flamme, RioNetGrafik.Form.Funkeln, RioNetGrafik.Form.Kreis };
        static readonly Color[] SymbolFarben =
            { new Color(1f, 0.83f, 0.1f), new Color(1f, 0.25f, 0.45f), new Color(1f, 0.5f, 0.1f), new Color(0.4f, 0.9f, 1f), new Color(0.5f, 1f, 0.4f) };
        static readonly int[] _walzen = { 0, 1, 2 };

        int _einsatz = 10;
        string _ergebnis = "";
        Image[] _walzenBild;
        TMP_Text _rouletteZahl, _bonus;
        RectTransform _rad;
        float _spielStart = -1f, _spielEnde;
        bool _roulette;
        int _wette, _zielZahl;
        int[] _zielWalzen;

        bool CasinoLaeuft => _spielStart >= 0f;

        void CasinoVergessen()
        {
            if (CasinoLaeuft) CasinoFertig();
            _walzenBild = null;
            _rouletteZahl = null;
            _bonus = null;
            _rad = null;
        }

        void Casino()
        {
            var th = _aktiv.theme;
            Color text = RioUi.Kontrast(th.farben.grund);
            Color gold = C(0xFFD21A);
            // Chips und Kasse
            Block(_blatt, C(0x12051F), 0, 1, _y, 120, true);
            Textfeld("CHIPS", 26, C(0xC9A8FF), .02f, .3f, _y + 10, 40);
            Textfeld("<b>" + RioGeld.Real((long)CasinoChips) + "</b>", 54, gold, .02f, .5f, _y + 44, 70);
            Taste("Deposit", () => Detail(_detail == "Deposit" ? "" : "Deposit"), _detail == "Deposit" ? C(0xFF2DF1) : C(0x7A1FD6), .5f, .75f, _y + 12, 96, 30);
            Taste("Cash out", Auszahlen, C(0x16A34A), .75f, 1, _y + 12, 96, 30);
            _y += 136;

            if (_detail == "Deposit")
            {
                Textfeld("Deposit with cash or Banco. Fictional money only. The house thanks you.", 28, text, 0, 1, _y, 52);
                _y += 62;
                int[] betraege = { 100, 500, 1000 };
                foreach (var art in new[] { RioZahlart.Bargeld, RioZahlart.Banco })
                {
                    var a = art;
                    Textfeld(RioZahlung.Name(art) + "  ·  " + RioGeld.Real(RioZahlung.Stand(art)), 28, C(0xC9A8FF), 0, .3f, _y, 96);
                    for (int i = 0; i < betraege.Length; i++)
                    {
                        int w = betraege[i];
                        float x = .3f + i * .7f / 3f;
                        Taste("+ " + RioGeld.Real((long)w), () => Einzahlen(a, w), RioZahlung.Reicht(art, w) ? RioShopApp.ZahlFarbe(art) : C(0x3A3344),
                            x, x + .7f / 3f, _y, 92, 28);
                    }
                    _y += 106;
                }
                _y += 8;
            }

            // Bonus-Spam
            Block(_blatt, C(0xFF2DF1), 0, 1, _y, 76, true);
            _bonus = Textfeld("<b>500% WELCOME BONUS*</b>   ·   FREE SPINS!!!   ·   CATS PLAY TOO!", 34, C(0xFFF200), .01f, .99f, _y, 76, Center);
            _y += 84;
            Textfeld("*Bonus valid on February 30th only. Wagering requirement: forever.", 22, RioUi.A(text, .65f), 0, 1, _y, 36, Center);
            _y += 48;

            // Spiele
            Taste("SLOTS", () => { _roulette = false; Detail(""); }, _roulette ? C(0x3A2350) : C(0xFF2DF1), 0, .5f, _y, 84, 34);
            Taste("ROULETTE", () => { _roulette = true; Detail(""); }, _roulette ? C(0xFF2DF1) : C(0x3A2350), .5f, 1, _y, 84, 34);
            _y += 102;
            if (_roulette) RouletteBauen(text, gold);
            else SlotsBauen(text, gold);

            // Einsatz
            Textfeld("STAKE", 26, C(0xC9A8FF), 0, .2f, _y, 92);
            for (int i = 0; i < Einsaetze.Length; i++)
            {
                int w = Einsaetze[i];
                float x = .2f + i * .8f / 3f;
                Taste(RioGeld.Real((long)w), () => { _einsatz = w; Detail(_detail); }, _einsatz == w ? gold : C(0x3A2350), x, x + .8f / 3f, _y, 88, 30);
            }
            _y += 108;
            if (!string.IsNullOrEmpty(_ergebnis))
            {
                Textfeld(_ergebnis, 36, _ergebnis.StartsWith("WIN") ? C(0x39FF6A) : C(0xFF5A7A), 0, 1, _y, 64, Center);
                _y += 74;
            }
        }

        void SlotsBauen(Color text, Color gold)
        {
            float h = _hoch ? 230 : 250;
            Block(_blatt, C(0x2A0A40), .08f, .92f, _y, h + 40, true);
            _walzenBild = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                float a = .12f + i * .26f;
                Block(_blatt, C(0xFFF8E6), a, a + .24f, _y + 20, h, true);
                var b = RioUi.Bild("Walze" + i, _blatt, RioNetGrafik.Sprite(Symbole[_walzen[i]]), SymbolFarben[_walzen[i]]);
                b.preserveAspect = true;
                Platzieren(b.rectTransform, a + .03f, a + .21f, _y + 40, h - 40);
                _walzenBild[i] = b;
            }
            _y += h + 58;
            Taste("SPIN · " + RioGeld.Real((long)_einsatz), Drehen, gold, .2f, .8f, _y, 110, 40);
            _y += 130;
        }

        void RouletteBauen(Color text, Color gold)
        {
            float h = 250;
            Block(_blatt, C(0x0C3B20), .08f, .92f, _y, h + 30, true);
            var rad = RioUi.Bild("Rad", _blatt, RioUi.Kreis, C(0x1A1A1A));
            rad.preserveAspect = true;
            Platzieren(rad.rectTransform, .3f, .7f, _y + 15, h);
            _rad = rad.rectTransform;
            for (int i = 0; i < 12; i++)
            {
                var seg = RioUi.Bild("Feld" + i, _rad, RioUi.Weiss, i == 0 ? C(0x1FA34A) : i % 2 == 0 ? C(0xD7001B) : C(0x111111));
                RioUi.Platz(seg.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, h * 0.92f));
                seg.rectTransform.localEulerAngles = new Vector3(0f, 0f, i * 15f);
            }
            var mitte = RioUi.Bild("Mitte", _rad, RioUi.Kreis, C(0xFFD21A));
            RioUi.Platz(mitte.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(h * 0.46f, h * 0.46f));
            _rouletteZahl = RioUi.Text("Zahl", mitte.rectTransform, 56f, RioSchrift.Zahl, C(0x1A1A1A), TextAlignmentOptions.Center, false);
            RioUi.Strecken(_rouletteZahl.rectTransform);
            _rouletteZahl.text = _zielZahl.ToString();
            _y += h + 46;
            string[] namen = { "RED", "BLACK", "GREEN x14" };
            Color[] farben = { C(0xD7001B), C(0x222222), C(0x1FA34A) };
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                Taste(namen[i] + " · " + RioGeld.Real((long)_einsatz), () => Setzen(n), farben[i], i / 3f, (i + 1) / 3f, _y, 104, 30);
            }
            _y += 124;
        }

        void Einzahlen(RioZahlart art, int w)
        {
            if (CasinoLaeuft) return;
            if (!RioZahlung.Abbuchen(art, w, "Lucky Lagoon · Chips", out string fehler))
            {
                Host.Meldung(fehler, true);
                return;
            }
            ChipsSetzen(CasinoChips + w);
            Host.Meldung("Chips + " + RioGeld.Real((long)w) + ". Good luck. You will need it.");
            Detail("");
        }

        void Auszahlen()
        {
            if (CasinoLaeuft) return;
            int c = CasinoChips;
            if (c <= 0)
            {
                Host.Meldung("No chips to cash out.", true);
                return;
            }
            Bestaetigen("Cash out", RioGeld.Real((long)c) + " in chips to your Banco account?", () =>
            {
                if (!RioZahlung.Gutschreiben(RioZahlart.Banco, c, "Lucky Lagoon · Cash out")) return false;
                ChipsSetzen(0);
                return true;
            }, "Paid out to Banco. The house is sad.");
        }

        bool Einsatz()
        {
            if (CasinoLaeuft || Host.FrageOffen) return false;
            if (CasinoChips < _einsatz)
            {
                Host.Meldung("Not enough chips. Deposit first!", true);
                Detail("Deposit");
                return false;
            }
            ChipsSetzen(CasinoChips - _einsatz);
            _ergebnis = "";
            return true;
        }

        void Drehen()
        {
            if (_walzenBild == null || !Einsatz()) return;
            float z = Random.value;
            int a = Random.Range(0, Symbole.Length);
            if (z < SlotJackpot) _zielWalzen = new[] { 0, 0, 0 };
            else if (z < SlotGewinn) _zielWalzen = new[] { a, a, (a + 1 + Random.Range(0, Symbole.Length - 1)) % Symbole.Length };
            else
            {
                // Knapp daneben ist das Lieblingsergebnis des Hauses
                int b = (a + 1 + Random.Range(0, Symbole.Length - 1)) % Symbole.Length;
                _zielWalzen = Random.value < 0.5f ? new[] { a, b, a } : new[] { b, a, a };
            }
            _roulette = false;
            _spielStart = Time.unscaledTime;
            _spielEnde = _spielStart + 1.6f;
            Host.Klick(0.8f);
        }

        void Setzen(int wette)
        {
            if (_rad == null || !Einsatz()) return;
            _wette = wette;
            float z = Random.value;
            bool gewinnt = wette == 2 ? z < RouletteGruen : z < RouletteFarbe;
            // Rot: gerade 2..36, Schwarz: ungerade, Gruen: 0
            if (gewinnt) _zielZahl = wette == 2 ? 0 : wette == 0 ? 2 * Random.Range(1, 19) : 2 * Random.Range(0, 18) + 1;
            else _zielZahl = wette == 0 ? (Random.value < 0.1f ? 0 : 2 * Random.Range(0, 18) + 1) : wette == 1 ? (Random.value < 0.1f ? 0 : 2 * Random.Range(1, 19)) : Random.Range(1, 37);
            _roulette = true;
            _spielStart = Time.unscaledTime;
            _spielEnde = _spielStart + 2f;
            Host.Klick(0.8f);
        }

        void CasinoJedesbild()
        {
            float t = Time.unscaledTime;
            if (_bonus != null) _bonus.alpha = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(t * 3f));
            if (!CasinoLaeuft) return;
            if (_roulette && _rad != null)
            {
                float p = Mathf.Clamp01((t - _spielStart) / (_spielEnde - _spielStart));
                _rad.localEulerAngles = new Vector3(0f, 0f, -720f * (1f - (1f - p) * (1f - p)));
                if (p < 1f && _rouletteZahl != null) _rouletteZahl.text = Random.Range(0, 37).ToString();
            }
            else if (_walzenBild != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    bool steht = t > _spielStart + 0.7f + i * 0.4f;
                    int sym = steht ? _zielWalzen[i] : Mathf.FloorToInt(t * 18f + i * 3) % Symbole.Length;
                    _walzen[i] = sym;
                    if (_walzenBild[i] == null) continue;
                    _walzenBild[i].sprite = RioNetGrafik.Sprite(Symbole[sym]);
                    _walzenBild[i].color = SymbolFarben[sym];
                }
            }
            if (t >= _spielEnde) CasinoFertig();
        }

        void CasinoFertig()
        {
            if (!CasinoLaeuft) return;
            _spielStart = -1f;
            int gewinn = 0;
            if (_roulette)
            {
                bool rot = _zielZahl != 0 && _zielZahl % 2 == 0, gruen = _zielZahl == 0;
                bool treffer = _wette == 2 ? gruen : _wette == 0 ? rot : !rot && !gruen;
                if (treffer) gewinn = _einsatz * (_wette == 2 ? 14 : 2);
                if (_rouletteZahl != null) _rouletteZahl.text = _zielZahl.ToString();
                _ergebnis = (treffer ? "WIN! " : "Lost. ") + _zielZahl + (gruen ? " GREEN" : rot ? " RED" : " BLACK");
            }
            else
            {
                bool jackpot = _zielWalzen[0] == _zielWalzen[1] && _zielWalzen[1] == _zielWalzen[2];
                bool paar = _zielWalzen[0] == _zielWalzen[1];
                gewinn = jackpot ? _einsatz * 20 : paar ? _einsatz * 2 : 0;
                _ergebnis = jackpot ? "WIN! JACKPOT!!!" : paar ? "WIN! Pair pays double." : "So close! Try again!!!";
            }
            if (gewinn > 0)
            {
                ChipsSetzen(CasinoChips + gewinn);
                _ergebnis += "  + " + RioGeld.Real((long)gewinn);
            }
            var phone = RioHandy.Da;
            if (phone) phone.Klang(gewinn > 0 ? phone.Mittel.wegpunkt : phone.Mittel.auflegen, 0.4f);
        }
    }
}
