using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Rio.Kampf
{
    /// <summary>
    /// Oben links: runde Minimap mit zwei Ringen und dem Gang-Rang darunter.
    ///
    /// Die Karte ist eine RenderTexture einer Kamera, die senkrecht von oben
    /// auf den Spieler schaut und sich mit der Spielkamera dreht (oben ist,
    /// wohin man blickt). Sie rendert nur ein paar Mal je Sekunde
    /// (<see cref="karteTakt"/>), ohne Schatten, Nebel und Nachbearbeitung.
    /// Der Pfeil in der Mitte zeigt, wohin die Figur schaut.
    ///
    /// Ringe (Image, Filled Radial 360): innen Leben, aussen Ruestung, beide
    /// aus dem <see cref="RioLeben"/> am Spieler. Hat der Spieler noch keins,
    /// legt das HUD eins an (ohne Zielhilfe; die eigenen Strahlen und Schlaege
    /// treffen die eigene Figur nicht).
    ///
    /// OPTIONEN und DEV liegen darunter (<see cref="KnoepfeY"/>).
    /// </summary>
    public partial class RioKampfHUD
    {
        [Header("Minimap oben links")]
        public bool zeigeKarte = true;
        [Tooltip("Wie weit die Karte reicht, in Metern vom Spieler bis zum Rand.")]
        public float karteWeite = 55f;
        [Tooltip("Bilder je Sekunde fuer die Karte. Wenig spart Akku.")]
        public float karteTakt = 12f;
        [Tooltip("Ruestung, mit der das HUD das RioLeben des Spielers anlegt (vorerst zum Testen).")]
        public float startRuestung = 50f;

        static readonly Color LebenFarbe = Hex(0x6DB35F);
        static readonly Color RuestungFarbe = Hex(0x7E98A6);

        // Groessen in Leinwand-Einheiten (1920 x 1080)
        const float KarteGroesse = 236f;
        const float RingDicke = 10f, RingLuecke = 3f;
        const float RangHoehe = 34f;
        const float KnoepfeY = 32f + KarteGroesse + 8f + RangHoehe + 14f;
        const int KartePx = 256;

        RectTransform _karte, _pfeil;
        RawImage _karteBild;
        Image _lebenRing, _ruestungRing;
        Text _rangText;
        string _rangGemerkt;
        Camera _karteCam;
        RenderTexture _karteRt;
        float _karteAb, _karteGier;
        Transform _spielerGemerkt;
        RioLeben _spielerLeben;
        readonly System.Collections.Generic.List<Object> _karteMuell = new System.Collections.Generic.List<Object>();

        void KarteBauen()
        {
            float d = KarteGroesse;
            float innen = d - 2f * (RingDicke + RingLuecke);
            float karte = innen - 2f * (RingDicke + RingLuecke);

            _karte = Flaeche("Karte", _sicher, null, Color.clear);
            _karte.anchorMin = _karte.anchorMax = new Vector2(0f, 1f);
            _karte.pivot = new Vector2(0f, 1f);
            _karte.sizeDelta = new Vector2(d, d + 8f + RangHoehe);
            _karte.anchoredPosition = new Vector2(36f, -32f);

            // Dunkelgruene Scheibe unter allem
            var grund = Dunkelgruen;
            grund.a = 0.88f;
            Rund("Grund", Scheibe(d), d, grund);

            // Ringe: Spur in Braun, darueber die Fuellung
            var spur = Erdbraun;
            spur.a = 0.9f;
            Rund("RuestungSpur", RingBild(d, RingDicke), d, spur);
            _ruestungRing = Rund("Ruestung", RingBild(d, RingDicke), d, RuestungFarbe).GetComponent<Image>();
            Fuellung(_ruestungRing);
            Rund("LebenSpur", RingBild(innen, RingDicke), innen, spur);
            _lebenRing = Rund("Leben", RingBild(innen, RingDicke), innen, LebenFarbe).GetComponent<Image>();
            Fuellung(_lebenRing);

            // Karte in einer runden Maske, der Rand deckt die Stufen der Maske ab
            var maske = Rund("Maske", Scheibe(karte), karte, Dunkelgruen);
            maske.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var bild = new GameObject("Bild", typeof(RectTransform), typeof(RawImage));
            var brt = (RectTransform)bild.transform;
            brt.SetParent(maske, false);
            Strecken(brt);
            _karteBild = bild.GetComponent<RawImage>();
            _karteBild.raycastTarget = false;
            _karteBild.color = Color.clear;
            float rand = karte + 2f * RingLuecke;
            Rund("Rand", RingBild(rand, RingLuecke + 2f), rand, Dunkelgruen);

            // Pfeil: dunkler Schatten, heller Pfeil
            var pfeilBild = Pfeil();
            _pfeil = Rund("Pfeil", null, 0f, Color.clear);
            _pfeil.sizeDelta = new Vector2(34f, 34f);
            var schatten = Flaeche("Schatten", _pfeil, pfeilBild, Dunkelgruen);
            Strecken(schatten);
            var vorn = Flaeche("Vorn", _pfeil, pfeilBild, SandHell);
            Strecken(vorn);
            vorn.offsetMin = new Vector2(4f, 5f);
            vorn.offsetMax = new Vector2(-4f, -3f);

            // Rang auf einem braunen Schild unter der Karte
            var schildFarbe = Erdbraun;
            schildFarbe.a = 0.88f;
            var schild = Flaeche("Rang", _karte, null, schildFarbe);
            schild.anchorMin = schild.anchorMax = new Vector2(0.5f, 0f);
            schild.pivot = new Vector2(0.5f, 0f);
            schild.sizeDelta = new Vector2(d, RangHoehe);
            schild.anchoredPosition = Vector2.zero;
            var leiste = Flaeche("Leiste", schild, null, Waldgruen);
            leiste.anchorMin = new Vector2(0f, 0f);
            leiste.anchorMax = new Vector2(0f, 1f);
            leiste.pivot = new Vector2(0f, 0.5f);
            leiste.sizeDelta = new Vector2(5f, 0f);
            leiste.anchoredPosition = Vector2.zero;
            _rangText = Schrift("Text", schild, 20, FontStyle.Bold, TextAnchor.MiddleCenter, Sand);
            Strecken((RectTransform)_rangText.transform);
            _rangText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.6f);
            _karte.gameObject.SetActive(false);
        }

        /// <summary>Ein Bild mittig in der Karte, so gross wie angegeben.</summary>
        RectTransform Rund(string name, Sprite bild, float groesse, Color farbe)
        {
            var rt = Flaeche(name, _karte, bild, farbe);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(groesse, groesse);
            rt.anchoredPosition = new Vector2(0f, -KarteGroesse * 0.5f);
            if (bild == null) rt.GetComponent<Image>().enabled = false;
            return rt;
        }

        static void Fuellung(Image img)
        {
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.fillAmount = 1f;
        }

        // ------------------------------------------------ jedes Bild

        void Karte(IRioKampfStatus st, bool rad, bool kugel)
        {
            var w = st?.Wurzel;

            // Leben und Ruestung aus dem RioLeben des Spielers (auch bei
            // ausgeblendeter Karte: der Schadens-Rand hoert darauf)
            if (w != null && (w != _spielerGemerkt || _spielerLeben == null))
            {
                _spielerGemerkt = w;
                _spielerLeben = w.GetComponentInParent<RioLeben>();
                if (_spielerLeben == null)
                {
                    _spielerLeben = w.gameObject.AddComponent<RioLeben>();
                    _spielerLeben.zielhilfe = false;
                    _spielerLeben.ruestung = startRuestung;
                }
            }

            // Im Fernrohr aus - ausser kurz nach Schaden (Lebensring blinkt)
            bool an = zeigeKarte && w != null && !rad && !kugel && (!st.ImFernrohr || KarteWegenSchaden);
            Zeigen(_karte, an);
            if (!an) return;
            _lebenRing.fillAmount = _spielerLeben.Anteil;
            _ruestungRing.fillAmount = _spielerLeben.RuestungAnteil;

            // Gang-Rang (Rio.Inventar.RioRang; sinkt beim Rueckkauf bei der Gang)
            string rang = Rio.Inventar.RioRang.Name;
            if (!ReferenceEquals(_rangGemerkt, rang))
            {
                _rangGemerkt = rang;
                _rangText.text = "Rang: " + rang;
            }

            if (Time.unscaledTime >= _karteAb)
            {
                _karteAb = Time.unscaledTime + 1f / Mathf.Max(1f, karteTakt);
                KarteRendern(w);
            }
            // Pfeil: Blick der Figur gegen die Drehung der Karte
            _pfeil.localEulerAngles = new Vector3(0f, 0f, _karteGier - w.eulerAngles.y);
        }

        void KarteRendern(Transform w)
        {
            if (_karteCam == null) KarteKamera();
            var haupt = Camera.main;
            _karteGier = haupt != null ? haupt.transform.eulerAngles.y : w.eulerAngles.y;
            var p = w.position;
            _karteCam.orthographicSize = karteWeite;
            _karteCam.transform.SetPositionAndRotation(new Vector3(p.x, p.y + 150f, p.z), Quaternion.Euler(90f, _karteGier, 0f));
            bool nebel = RenderSettings.fog;
            RenderSettings.fog = false;
            try { _karteCam.Render(); }
            finally { RenderSettings.fog = nebel; }
            _karteBild.color = Color.white;
        }

        void KarteKamera()
        {
            _karteRt = new RenderTexture(KartePx, KartePx, 16, RenderTextureFormat.ARGB32)
            {
                name = "RioMinimap", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            _karteRt.Create();
            var go = new GameObject("RioMinimapKamera");
            DontDestroyOnLoad(go);
            _karteCam = go.AddComponent<Camera>();
            _karteCam.enabled = false;
            _karteCam.orthographic = true;
            _karteCam.aspect = 1f;
            _karteCam.nearClipPlane = 1f;
            _karteCam.farClipPlane = 600f;
            _karteCam.clearFlags = CameraClearFlags.SolidColor;
            _karteCam.backgroundColor = Hex(0x2B4A3A);
            _karteCam.cullingMask = ~(1 << 5);   // ohne UI
            _karteCam.targetTexture = _karteRt;
            var d = _karteCam.GetUniversalAdditionalCameraData();
            d.renderPostProcessing = false;
            d.renderShadows = false;
            d.antialiasing = AntialiasingMode.None;
            _karteBild.texture = _karteRt;
        }

        void OnDestroy()
        {
            SchadenLoesen();
            if (_karteCam != null) Destroy(_karteCam.gameObject);
            if (_karteRt != null)
            {
                _karteRt.Release();
                Destroy(_karteRt);
            }
            for (int i = 0; i < _karteMuell.Count; i++)
                if (_karteMuell[i] != null) Destroy(_karteMuell[i]);
        }

        // ------------------------------------------------ Bilder (einmal erzeugt)

        /// <summary>Volle Scheibe fuer ein Bild von groesse Einheiten.</summary>
        Sprite Scheibe(float groesse) => RingBild(groesse, groesse);

        /// <summary>Ring mit weichem Rand: aussen bis zum Bildrand, dicke nach innen.</summary>
        Sprite RingBild(float groesse, float dicke)
        {
            int px = Mathf.Clamp(Mathf.CeilToInt(groesse * 1.5f), 64, 512);
            float halb = px * 0.5f;
            float aussen = halb - 1f;
            float innen = aussen - dicke / groesse * px;
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false)
            {
                name = "RioKarteRing", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var farben = new Color32[px * px];
            for (int y = 0; y < px; y++)
                for (int x = 0; x < px; x++)
                {
                    float r = new Vector2(x + 0.5f - halb, y + 0.5f - halb).magnitude;
                    float a = Mathf.Clamp01(aussen - r + 0.5f) * Mathf.Clamp01(r - innen + 0.5f);
                    farben[y * px + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(farben);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100f);
            _karteMuell.Add(tex);
            _karteMuell.Add(s);
            return s;
        }

        /// <summary>Pfeilspitze nach oben, mit Kerbe hinten (vierfach abgetastet).</summary>
        Sprite Pfeil()
        {
            const int px = 64;
            Vector2[] ecken = { new Vector2(0f, 0.92f), new Vector2(0.72f, -0.8f), new Vector2(0f, -0.42f), new Vector2(-0.72f, -0.8f) };
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false)
            {
                name = "RioKartePfeil", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var farben = new Color32[px * px];
            for (int y = 0; y < px; y++)
                for (int x = 0; x < px; x++)
                {
                    int drin = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                        {
                            var p = new Vector2((x + (sx + 0.5f) / 4f) / px * 2f - 1f, (y + (sy + 0.5f) / 4f) / px * 2f - 1f);
                            if (Innen(p, ecken)) drin++;
                        }
                    farben[y * px + x] = new Color32(255, 255, 255, (byte)(drin * 255 / 16));
                }
            tex.SetPixels32(farben);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100f);
            _karteMuell.Add(tex);
            _karteMuell.Add(s);
            return s;
        }

        static bool Innen(Vector2 p, Vector2[] ecken)
        {
            bool drin = false;
            for (int i = 0, j = ecken.Length - 1; i < ecken.Length; j = i++)
            {
                var a = ecken[i];
                var b = ecken[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) drin = !drin;
            }
            return drin;
        }
    }
}
