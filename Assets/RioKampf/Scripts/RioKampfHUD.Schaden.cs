using UnityEngine;
using UnityEngine.UI;

namespace Rio.Kampf
{
    /// <summary>
    /// Schaden sichtbar machen, fuer jeden Schaden am Spieler
    /// (RioLeben.OnDamaged - Schuss, Nahkampf, Atem im Zielfernrohr):
    ///
    /// - Roter Rand (Vignette) ueber den ganzen Schirm: blitzt bei jedem
    ///   Schadens-Tick kurz auf, um so staerker, je weniger Leben bleibt.
    ///   Unter wenigLeben pulsiert er dauerhaft leicht (Herzschlag-Takt).
    /// - Lebensring an der Minimap blinkt rot; im Zielfernrohr, wo die
    ///   Karte sonst aus ist, kommt sie dafuer kurz dazu.
    /// - Atem-Schaden: dezenter Herzschlag je Tick, ab und zu ein Keuchen
    ///   (RioKampfMittel.herzschlag/keuchen, sonst Platzhalter aus RioSynth).
    /// Den Kamera-Wackler im Fernrohr macht RioFigurFernrohr.
    ///
    /// Die Vignette liegt ueber dem Fernrohr-Bild und unter dem HUD und ist
    /// aus (kein Overdraw), solange nichts zu sehen ist.
    /// </summary>
    public partial class RioKampfHUD
    {
        [Header("Schaden")]
        [Tooltip("Roter Rand, blinkender Lebensring und Toene bei Schaden.")]
        public bool zeigeSchaden = true;
        [Tooltip("Unter diesem Anteil Leben pulsiert der Rand dauerhaft.")]
        [Range(0f, 1f)] public float wenigLeben = 0.3f;

        static readonly Color SchadenRot = new Color(0.78f, 0.05f, 0.03f, 1f);
        static readonly Color RingRot = Hex(0xE0453A);

        Image _vignette;
        RioLeben _schadenLeben;       // dessen OnDamaged hier ankommt
        float _blitz, _ringBlitz;     // 1 nach Schaden, klingen ab
        float _schadenZeit = -99f, _atemZeit = -99f, _karteSchadenBis = -99f;
        int _atemTicks;
        AudioClip _herz, _keuchen;
        Sprite _vignetteBild;

        /// <summary>Im Zielfernrohr kurz die Karte zeigen (Lebensring blinkt).</summary>
        bool KarteWegenSchaden => Time.unscaledTime < _karteSchadenBis;

        void SchadenBauen()
        {
            var rt = Flaeche("Schaden", _wurzel, VignetteBild(), SchadenRot);
            Strecken(rt);
            _vignette = rt.GetComponent<Image>();
            _vignette.type = Image.Type.Simple;
            _vignette.color = new Color(SchadenRot.r, SchadenRot.g, SchadenRot.b, 0f);
            rt.gameObject.SetActive(false);
        }

        void SchadenLoesen()
        {
            if (_schadenLeben != null) _schadenLeben.OnDamaged -= Beschaedigt;
            _schadenLeben = null;
            if (_vignetteBild != null)
            {
                Destroy(_vignetteBild.texture);
                Destroy(_vignetteBild);
            }
        }

        // ------------------------------------------------ jedes Bild

        void Schaden()
        {
            // Auf das RioLeben des Spielers hoeren (Karte sucht bzw. legt es an)
            var leben = _spielerLeben;
            if (leben != _schadenLeben)
            {
                if (_schadenLeben != null) _schadenLeben.OnDamaged -= Beschaedigt;
                _schadenLeben = leben;
                if (_schadenLeben != null) _schadenLeben.OnDamaged += Beschaedigt;
            }

            float dt = Time.unscaledDeltaTime;
            _blitz = Mathf.MoveTowards(_blitz, 0f, dt / 0.55f);
            _ringBlitz = Mathf.MoveTowards(_ringBlitz, 0f, dt / 1.3f);
            if (Time.unscaledTime - _atemZeit > 1.5f) _atemTicks = 0;

            bool lebt = leben != null && leben.Lebt;
            float anteil = leben != null ? Mathf.Clamp01(leben.Anteil) : 1f;
            float rest = 1f - anteil;
            bool wenig = zeigeSchaden && lebt && anteil < wenigLeben;
            float puls = wenig ? Puls(Mathf.Lerp(72f, 118f, 1f - anteil / Mathf.Max(0.01f, wenigLeben))) : 0f;

            // Rand: Blitz je Tick (staerker bei wenig Leben), darunter das Pulsieren
            float a = 0f;
            if (zeigeSchaden)
            {
                float b = _blitz * _blitz * (3f - 2f * _blitz);
                a = b * Mathf.Lerp(0.5f, 0.78f, rest);
                if (wenig)
                {
                    float tief = 1f - anteil / Mathf.Max(0.01f, wenigLeben);
                    a = Mathf.Max(a, Mathf.Lerp(0.32f, 0.58f, tief) * (0.6f + 0.4f * puls));
                }
            }
            bool an = a > 0.004f;
            Zeigen(_vignette, an);
            if (an)
            {
                var c = SchadenRot;
                c.a = a;
                _vignette.color = c;
            }

            // Lebensring: rot blinken nach Schaden, bei wenig Leben rot pulsieren
            if (_lebenRing != null)
            {
                float k = 0f;
                if (zeigeSchaden && _ringBlitz > 0f)
                {
                    float seit = Time.unscaledTime - _schadenZeit;
                    k = _ringBlitz * (0.6f + 0.4f * Mathf.Cos(seit * Mathf.PI * 2f * 4.5f));
                }
                if (wenig) k = Mathf.Max(k, 0.3f + 0.35f * puls);
                _lebenRing.color = Color.Lerp(LebenFarbe, RingRot, Mathf.Clamp01(k));
            }
        }

        /// <summary>Herzschlag-Kurve 0..1 (lub-dub) im Takt bpm.</summary>
        static float Puls(float bpm)
        {
            float ph = Time.unscaledTime * bpm / 60f;
            ph -= Mathf.Floor(ph);
            float lub = Mathf.Exp(-Sq((ph - 0.06f) / 0.07f));
            float dub = 0.6f * Mathf.Exp(-Sq((ph - 0.3f) / 0.07f));
            return Mathf.Clamp01(lub + dub);
        }

        static float Sq(float x) => x * x;

        void Beschaedigt(RioTreffer t)
        {
            if (this == null || !zeigeSchaden) return;
            _blitz = 1f;
            _ringBlitz = 1f;
            _schadenZeit = Time.unscaledTime;

            var st = RioKampfStatus.Spieler;
            if (st != null && st.ImFernrohr) _karteSchadenBis = Time.unscaledTime + 1.6f;

            if (t.art == RioTrefferArt.Atem)
            {
                _atemZeit = Time.unscaledTime;
                _atemTicks++;
                var kamera = Camera.main;
                var wo = kamera != null ? kamera.transform.position : (st?.Wurzel != null ? st.Wurzel.position : Vector3.zero);
                RioKlang.Spielen(Herz(), wo, 0.55f);
                // Keuchen beim ersten Tick, dann jeden vierten
                if (_atemTicks % 4 == 1) RioKlang.Spielen(Keuchen(), wo, 0.32f);
            }
        }

        AudioClip Herz()
        {
            if (_mittel != null && _mittel.herzschlag != null) return _mittel.herzschlag;
            if (_herz == null) _herz = RioSynth.Herzschlag();
            return _herz;
        }

        AudioClip Keuchen()
        {
            if (_mittel != null && _mittel.keuchen != null) return _mittel.keuchen;
            if (_keuchen == null) _keuchen = RioSynth.Keuchen();
            return _keuchen;
        }

        // ------------------------------------------------ Bild (einmal erzeugt)

        /// <summary>Weisser Rand mit weichem Verlauf zur Mitte, Mitte durchsichtig.</summary>
        Sprite VignetteBild()
        {
            const int px = 128;
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false)
            {
                name = "RioSchadenRand", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var farben = new Color32[px * px];
            for (int y = 0; y < px; y++)
                for (int x = 0; x < px; x++)
                {
                    float u = (x + 0.5f) / px * 2f - 1f, v = (y + 0.5f) / px * 2f - 1f;
                    // Etwas eckiger als ein Kreis, damit die Raender gleichmaessig rot werden
                    float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 3f) + Mathf.Pow(Mathf.Abs(v), 3f), 1f / 3f);
                    float a = Mathf.Clamp01((r - 0.5f) / 0.55f);
                    a = a * a * (3f - 2f * a);
                    farben[y * px + x] = new Color32(255, 255, 255, (byte)(Mathf.Pow(a, 1.6f) * 255f));
                }
            tex.SetPixels32(farben);
            tex.Apply(false, true);
            _vignetteBild = Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100f);
            return _vignetteBild;
        }
    }
}
