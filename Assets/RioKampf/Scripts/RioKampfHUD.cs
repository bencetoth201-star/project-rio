using Rio.Waffenrad;
using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rio.Kampf
{
    /// <summary>
    /// Das Kampf-HUD auf einer Leinwand: Fadenkreuz, Treffermarker,
    /// Munition, Nachladen, Zielfernrohr und - nur mit Touchscreen - die
    /// Knoepfe Feuer, Zielen, Nachladen.
    ///
    /// Ersetzt das alte OnGUI-Fadenkreuz (RioFigurVisier), das auf dem
    /// Telefon zu teuer war. Das Fadenkreuz steht, sobald eine Schusswaffe
    /// gezogen ist: aus der Huefte weit offen, im Anschlag eng, und es
    /// waechst mit der Streuung, die RioFigurSchuss tatsaechlich rechnet.
    ///
    /// Treffermarker: ein Kreuz aus vier schraegen Strichen. Kopftreffer
    /// groesser, heller und mit Ring; Kill: ein grosses X mit Erdbraun-Rand,
    /// laenger zu sehen und mit eigenem Ton.
    ///
    /// Haltung, Hitze, Atem, Zoom, Meldungen und die Knoepfe dazu stehen in
    /// RioKampfHUD.Gefuehl.cs.
    ///
    /// Farben Rio: Dunkelgruen, Waldgruen, Erdbraun, Sandbeige. Texte
    /// werden nur neu gesetzt, wenn sich eine Zahl aendert, und die Zahlen
    /// kommen aus einer festen Tabelle - im Spiel entsteht keine Zeichenkette.
    ///
    /// Legt sich beim Spielstart selbst an.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public partial class RioKampfHUD : MonoBehaviour
    {
        static readonly Color Dunkelgruen = Hex(0x1F3A2B);
        static readonly Color Waldgruen = Hex(0x2E5E3E);
        static readonly Color Erdbraun = Hex(0x5A3E2B);
        static readonly Color Sand = Hex(0xD8C3A0);
        static readonly Color SandHell = Hex(0xF4EAD6);

        [Header("Fadenkreuz")]
        public float strich = 15f;
        public float dicke = 3f;
        public float lueckeMin = 4f;
        public float lueckeMax = 150f;

        const float TafelHoch = 128f, TafelFlach = 72f;

        [Header("Treffermarker")]
        public float markerDauer = 0.28f;

        [Header("Anzeigen")]
        [Tooltip("Tafel oben rechts: Waffe (Bild und Name), darunter Magazin / Reserve; bei Nahkampf und Messer ohne Zahlen. Aus: Munition, Nachladen und Hitze laufen weiter, nur die Tafel fehlt.")]
        public bool zeigeMunition = true;
        [Tooltip("Haltungs-Icon oben links (Stehen, Hocken, Liegen). Aus: die Haltungen gehen weiter.")]
        public bool zeigeHaltung = false;

        static string[] _zahlen;

        Canvas _canvas;
        RectTransform _wurzel, _sicher;
        Rect _sicherGemerkt;
        Vector2Int _schirmGemerkt;
        float _skalaGemerkt;
        bool _touchGemerkt, _munitionGemerkt;
        RioKampfMittel _mittel;

        RectTransform _kreuz;
        readonly RectTransform[] _striche = new RectTransform[4];
        readonly RectTransform[] _rand = new RectTransform[4];

        RectTransform _marker;
        readonly Image[] _markerStriche = new Image[4];
        readonly Image[] _markerRand = new Image[4];
        Image _markerRing;
        float _markerAb = -99f;
        bool _markerKopf, _markerTod, _markerTodGezeigt;

        RectTransform _munition;
        Image _waffenBild;
        TextMeshProUGUI _magText, _resText, _strichText, _nameText, _hinweis, _modusText;
        RectTransform _ladeFuellung;
        GameObject _ladeBalken;

        RectTransform _fernrohr;

        class Knopf
        {
            public RectTransform rt;
            public Image flaeche;
            public TextMeshProUGUI text;
            public bool gedrueckt;
        }
        Knopf _feuer, _zielen, _laden;
        bool _knoepfeAn;
        readonly double[] _touchStart = new double[10];
        // Beruehrung begann, waehrend die Knoepfe aus waren (Fenster, Handy):
        // zaehlt bis zum Loslassen nicht - kein Tippen geht durch ein Fenster
        readonly bool[] _touchFremd = new bool[10];

        int _gezeigtMag = int.MinValue, _gezeigtRes = int.MinValue, _gezeigtGroesse = int.MinValue;
        RioWaffenDaten _gezeigtWaffe;
        string _gezeigtFeuerText;

        // ------------------------------------------------ selbst anlegen

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (FindAnyObjectByType<RioKampfHUD>() != null) return;
            var go = new GameObject("RioKampfHUD");
            DontDestroyOnLoad(go);
            go.AddComponent<RioKampfHUD>();
            go.AddComponent<RioZielhilfe>();
        }

        void Awake()
        {
            if (_zahlen == null)
            {
                _zahlen = new string[1000];
                for (int i = 0; i < _zahlen.Length; i++) _zahlen[i] = i.ToString();
            }
            _mittel = RioKampfMittel.Da;
            Bauen();
        }

        void OnEnable() => RioKampfRegeln.Getroffen += Getroffen;
        void OnDisable() => RioKampfRegeln.Getroffen -= Getroffen;

        static string ModusText(RioFeuermodus m) => m == RioFeuermodus.Auto ? "AUTO" : "EINZEL";

        static string Zahl(int n) => n >= 0 && n < 1000 ? _zahlen[n] : (n < 0 ? "∞" : "999+");

        // ------------------------------------------------ jedes Bild

        void Update()
        {
            Anordnen();
            var st = RioKampfStatus.Spieler;
            bool rad = RioWaffenrad.IstOffen;

            Touch(st, rad);
            // Eine Vollbild-App (Handy) deckt das HUD zu: Knoepfe dann wie beim Rad aus
            Optionen(rad || Rio.Handy.RioVollbild.FaengtEingabe);
            Karte(st, rad, RioKugelKamera.Aktiv);
            Schaden();

            if (st == null)
            {
                Zeigen(_kreuz, false);
                Zeigen(_munition, false);
                Zeigen(_fernrohr, false);
                Zeigen(_marker, false);
                Gefuehl(null, rad);
                return;
            }

            // Fadenkreuz
            bool kugel = RioKugelKamera.Aktiv;
            bool kreuz = st.Schusswaffe && !st.ImFernrohr && !st.Wechselt && !rad && !kugel;
            Zeigen(_kreuz, kreuz);
            if (kreuz)
            {
                Kreuz(st.Streuung);
                KreuzFarbe(RioZielhilfe.AufZiel);
            }

            Marker();

            // Zielfernrohr
            Zeigen(_fernrohr, st.ImFernrohr && !rad && !kugel);

            // Munition (Tafel nur, wenn eingeschaltet; die Logik laeuft immer)
            var w = st.Waffe;
            bool tafel = zeigeMunition && w != null && !rad && !kugel;
            Zeigen(_munition, tafel);
            if (tafel) Munition(st, w);

            Gefuehl(st, rad);
        }

        void Kreuz(float streuung)
        {
            var kamera = Camera.main;
            float fov = kamera != null ? kamera.fieldOfView : 60f;
            float px = Mathf.Tan(streuung * Mathf.Deg2Rad) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)
                     * (Screen.height * 0.5f);
            float luecke = Mathf.Clamp(px / Mathf.Max(0.01f, _canvas.scaleFactor), lueckeMin, lueckeMax);
            float mitte = luecke + strich * 0.5f;
            Setzen(0, new Vector2(mitte, 0f));
            Setzen(1, new Vector2(-mitte, 0f));
            Setzen(2, new Vector2(0f, mitte));
            Setzen(3, new Vector2(0f, -mitte));
        }

        void Setzen(int i, Vector2 wo)
        {
            _striche[i].anchoredPosition = wo;
            _rand[i].anchoredPosition = wo;
        }

        void Getroffen(RioTreffer t, bool toedlich)
        {
            var st = RioKampfStatus.Spieler;
            if (st == null || t.quelle == null || st.Wurzel == null) return;
            if (t.quelle.transform != st.Wurzel) return;
            // Bei Schrot zaehlt der staerkste Treffer des Schusses
            bool frisch = Time.unscaledTime - _markerAb > 0.05f;
            _markerKopf = (frisch ? false : _markerKopf) || t.zone == RioZone.Kopf;
            _markerTod = (frisch ? false : _markerTod) || toedlich;
            _markerAb = Time.unscaledTime;
            // Kein Piep-Ton mehr (klang nach Alien): getroffene Gegner
            // schreien selbst (RioSchreie)
        }

        void Marker()
        {
            float alter = (Time.unscaledTime - _markerAb) / (markerDauer * (_markerTod ? 1.8f : 1f));
            bool an = alter < 1f;
            Zeigen(_marker, an);
            if (!an) return;

            // Kill: lange Striche, ein grosses X - nur umstellen, wenn es sich aendert
            if (_markerTod != _markerTodGezeigt)
            {
                _markerTodGezeigt = _markerTod;
                for (int i = 0; i < 4; i++)
                {
                    ((RectTransform)_markerStriche[i].transform).sizeDelta = _markerTod ? new Vector2(22f, 4f) : new Vector2(12f, 3f);
                    ((RectTransform)_markerRand[i].transform).sizeDelta = _markerTod ? new Vector2(25f, 7f) : new Vector2(14f, 5f);
                    var richtung = ((RectTransform)_markerStriche[i].transform).anchoredPosition.normalized;
                    float weit = _markerTod ? 19f : 16f;
                    ((RectTransform)_markerStriche[i].transform).anchoredPosition = richtung * weit;
                    ((RectTransform)_markerRand[i].transform).anchoredPosition = richtung * weit;
                }
            }

            float a = 1f - alter * alter;
            float gross = _markerTod ? 1.5f : (_markerKopf ? 1.35f : 1f);
            float pop = Mathf.Lerp(1.3f, 1f, Mathf.Clamp01(alter * 4f));
            _marker.localScale = Vector3.one * gross * pop;

            Color vorn = _markerKopf ? SandHell : Sand;
            Color rand = _markerTod ? Erdbraun : Dunkelgruen;
            vorn.a = a;
            rand.a = a * 0.85f;
            for (int i = 0; i < 4; i++)
            {
                _markerStriche[i].color = vorn;
                _markerRand[i].color = rand;
            }
            _markerRing.enabled = _markerKopf;
            vorn.a = a * 0.8f;
            _markerRing.color = vorn;
        }

        void Munition(IRioKampfStatus st, RioWaffenDaten w)
        {
            if (w != _gezeigtWaffe)
            {
                _gezeigtWaffe = w;
                _waffenBild.sprite = w.icon;
                _waffenBild.enabled = w.icon != null;
                _nameText.text = w.anzeigeName;
                ((RectTransform)_nameText.transform).anchoredPosition = new Vector2(w.icon != null ? 134f : 18f, -36f);
                _gezeigtMag = _gezeigtRes = _gezeigtGroesse = int.MinValue;
            }

            bool zahlen = w.HatMunition && !st.Nahkampf;
            // Ohne Zahlen (Faust, Messer) nur die obere Zeile
            float hoch = zahlen ? TafelHoch : TafelFlach;
            if (!Mathf.Approximately(_munition.sizeDelta.y, hoch))
            {
                _munition.sizeDelta = new Vector2(_munition.sizeDelta.x, hoch);
                HitzeAnordnen(_touchGemerkt);
            }
            if (!zahlen)
            {
                if (_gezeigtMag != -2)
                {
                    _modusText.text = "";
                    _magText.text = "";
                    _resText.text = "";
                    _strichText.enabled = false;
                    _gezeigtMag = -2;
                }
                _ladeBalken.SetActive(false);
                _hinweis.enabled = false;
                return;
            }

            // Feuermodus nur bei umschaltbaren Waffen (Sturmgewehr: B)
            string modusWort = w.modusWechsel ? ModusText(st.Feuermodus) : "";
            if (!ReferenceEquals(modusWort, _modusText.text)) _modusText.text = modusWort;

            int mag = st.Magazin, res = st.Reserve, gr = st.MagazinGroesse;
            _strichText.enabled = true;
            if (mag != _gezeigtMag)
            {
                _gezeigtMag = mag;
                _magText.text = Zahl(mag);
            }
            if (res != _gezeigtRes || gr != _gezeigtGroesse)
            {
                _gezeigtRes = res;
                _gezeigtGroesse = gr;
                _resText.text = Zahl(res);
            }

            // Wenig im Magazin: die Zahl pulsiert, leer steht ein Hinweis
            bool knapp = gr > 0 && mag <= Mathf.Max(1, gr / 4);
            float puls = knapp ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) : 1f;
            var c = Sand;
            c.a = puls;
            _magText.color = c;

            bool laedt = st.Laedt;
            _ladeBalken.SetActive(laedt);
            if (laedt) _ladeFuellung.anchorMax = new Vector2(Mathf.Clamp01(st.LadeAnteil), 1f);

            bool leer = mag == 0 && !laedt;
            _hinweis.enabled = leer;
            if (leer) _hinweis.text = res == 0 ? "Keine Munition" : "Nachladen";
        }

        // ------------------------------------------------ Touch

        void Touch(IRioKampfStatus st, bool rad)
        {
            var schirm = Touchscreen.current;
            bool an = schirm != null && st != null && !rad && st.Waffe != null && !RioKampfEingabe.Gesperrt;
            if (an != _knoepfeAn)
            {
                _knoepfeAn = an;
                _feuer.rt.gameObject.SetActive(an);
                _zielen.rt.gameObject.SetActive(an);
                _laden.rt.gameObject.SetActive(an);
                _kHaltung.rt.gameObject.SetActive(an);
                if (!an)
                {
                    RioKampfEingabe.TouchFeuer = false;
                    RioKampfEingabe.TouchZielen = false;
                    RioKampfEingabe.TouchHaltung = false;
                    RioKampfEingabe.TouchAtem = false;
                    Zeigen(_kSchulter.rt, false);
                    Zeigen(_kAtem.rt, false);
                    Zeigen(_kZoom.rt, false);
                    Zeigen(_kModus.rt, false);
                }
            }
            if (!an)
            {
                FremdeMerken(schirm);
                return;
            }

            bool schuss = st.Schusswaffe || (st.Waffe != null && st.Waffe.IstSchusswaffe);
            _zielen.rt.gameObject.SetActive(schuss);
            _laden.rt.gameObject.SetActive(schuss);
            if (!schuss) RioKampfEingabe.TouchZielen = false;
            Zeigen(_kSchulter.rt, schuss);
            Zeigen(_kAtem.rt, st.HatAtem && st.ImFernrohr);
            Zeigen(_kZoom.rt, st.ImFernrohr && st.ZoomStufen > 1);
            bool modus = schuss && st.Waffe != null && st.Waffe.modusWechsel;
            Zeigen(_kModus.rt, modus);
            if (modus)
            {
                string modusText = ModusText(st.Feuermodus);
                if (!ReferenceEquals(modusText, _kModus.text.text)) _kModus.text.text = modusText;
            }

            string feuerText = st.Nahkampf ? "SCHLAG" : "FEUER";
            if (!ReferenceEquals(feuerText, _gezeigtFeuerText))
            {
                _gezeigtFeuerText = feuerText;
                _feuer.text.text = feuerText;
            }

            bool feuer = false, laden = false, haltung = false, atem = false;
            var touches = schirm.touches;
            int n = Mathf.Min(touches.Count, _touchStart.Length);
            for (int i = 0; i < n; i++)
            {
                var t = touches[i];
                // Neue Beruehrung: die Startzeit wechselt, auch wenn Druck
                // und Loslassen in dasselbe Bild fielen (kurzes Tippen)
                double start = t.startTime.ReadValue();
                bool neu = start > 0 && start != _touchStart[i];
                if (neu)
                {
                    _touchStart[i] = start;
                    _touchFremd[i] = false;
                    Vector2 an0 = t.startPosition.ReadValue();
                    if (Trifft(_feuer, an0)) RioKampfEingabe.TouchFeuerTippen();
                    if (schuss && Trifft(_zielen, an0)) RioKampfEingabe.TouchZielen = !RioKampfEingabe.TouchZielen;
                    if (schuss && Trifft(_laden, an0)) { RioKampfEingabe.TouchNachladenDruecken(); laden = true; }
                    if (Trifft(_kZoom, an0)) RioKampfEingabe.TouchZoomDruecken();
                    if (Trifft(_kSchulter, an0)) RioKampfEingabe.TouchSchulterDruecken();
                    if (modus && Trifft(_kModus, an0)) RioKampfEingabe.TouchModusDruecken();
                }
                if (!t.press.isPressed || _touchFremd[i]) continue;
                Vector2 wo = t.position.ReadValue();
                if (Trifft(_feuer, wo)) feuer = true;
                if (schuss && Trifft(_laden, wo)) laden = true;
                // Haltung: RioFigurHaltung unterscheidet Tippen und Halten selbst
                if (Trifft(_kHaltung, wo)) haltung = true;
                if (Trifft(_kAtem, wo)) atem = true;
            }
            RioKampfEingabe.TouchFeuer = feuer;
            RioKampfEingabe.TouchHaltung = haltung;
            RioKampfEingabe.TouchAtem = atem;
            Druck(_kHaltung, haltung);
            Druck(_kAtem, atem);

            Druck(_feuer, feuer);
            Druck(_zielen, RioKampfEingabe.TouchZielen);
            Druck(_laden, laden);
        }

        /// <summary>
        /// Knoepfe aus: jede neue Beruehrung als fremd merken. Sie loest
        /// weder jetzt noch nach dem Einblenden etwas aus (auch nicht als
        /// Halten auf HALTUNG), erst die naechste Beruehrung zaehlt.
        /// </summary>
        void FremdeMerken(Touchscreen schirm)
        {
            if (schirm == null) return;
            var touches = schirm.touches;
            int n = Mathf.Min(touches.Count, _touchStart.Length);
            for (int i = 0; i < n; i++)
            {
                double start = touches[i].startTime.ReadValue();
                if (start <= 0 || start == _touchStart[i]) continue;
                _touchStart[i] = start;
                _touchFremd[i] = true;
            }
        }

        /// <summary>Getroffen? Kleine Knoepfe zaehlen mindestens so gross wie die Touch-Mindestgroesse (48 dp).</summary>
        static bool Trifft(Knopf k, Vector2 schirm) => RioUi.Trifft(k.rt, schirm);

        static void Druck(Knopf k, bool an)
        {
            if (k.gedrueckt == an) return;
            k.gedrueckt = an;
            var c = an ? Waldgruen : Dunkelgruen;
            c.a = an ? 0.88f : 0.62f;
            k.flaeche.color = c;
            k.rt.localScale = Vector3.one * (an ? 0.93f : 1f);
        }

        // ------------------------------------------------ Aufbau

        void Anordnen()
        {
            var schirm = new Vector2Int(Screen.width, Screen.height);
            // Auch neu anordnen, wenn ein Touchscreen dazukommt oder geht
            bool touch = Touchscreen.current != null;
            if (Rio.Ui.RioSafeArea.Pixel == _sicherGemerkt && schirm == _schirmGemerkt
                && Mathf.Approximately(_canvas.scaleFactor, _skalaGemerkt) && touch == _touchGemerkt
                && zeigeMunition == _munitionGemerkt) return;
            _touchGemerkt = touch;
            _munitionGemerkt = zeigeMunition;
            _sicherGemerkt = Rio.Ui.RioSafeArea.Pixel;
            _schirmGemerkt = schirm;
            _skalaGemerkt = _canvas.scaleFactor;

            var r = Rio.Ui.RioSafeArea.Pixel;
            _sicher.anchorMin = new Vector2(r.xMin / Mathf.Max(1, schirm.x), r.yMin / Mathf.Max(1, schirm.y));
            _sicher.anchorMax = new Vector2(r.xMax / Mathf.Max(1, schirm.x), r.yMax / Mathf.Max(1, schirm.y));

            // Munition oben rechts; mit Touch links neben dem Waffenknopf des Rads
            _munition.anchoredPosition = new Vector2(touch ? -230f : -36f, -32f);
            HitzeAnordnen(touch);

            // Fernrohr: Kreis so hoch wie der Schirm, links und rechts dunkel
            float hoehe = _wurzel.rect.height;
            var kreis = (RectTransform)_fernrohr.GetChild(0);
            kreis.sizeDelta = new Vector2(hoehe, hoehe);
            var links = (RectTransform)_fernrohr.GetChild(1);
            var rechts = (RectTransform)_fernrohr.GetChild(2);
            links.offsetMax = new Vector2(-hoehe * 0.5f + 1f, 0f);
            rechts.offsetMin = new Vector2(hoehe * 0.5f - 1f, 0f);
        }

        void Bauen()
        {
            var go = gameObject;
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 150;
            var skal = go.AddComponent<CanvasScaler>();
            skal.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            skal.referenceResolution = new Vector2(1920f, 1080f);
            skal.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _wurzel = (RectTransform)go.transform;

            // Zielfernrohr zuunterst: es deckt die Welt ab, nicht das HUD
            _fernrohr = Flaeche("Fernrohr", _wurzel, null, Color.clear);
            Strecken(_fernrohr);
            var dunkel = new Color(0.03f, 0.06f, 0.045f, 1f);
            var kreis = Flaeche("Kreis", _fernrohr, _mittel != null ? _mittel.fernrohr : null, dunkel);
            var links = Flaeche("Links", _fernrohr, null, dunkel);
            links.anchorMin = new Vector2(0f, 0f);
            links.anchorMax = new Vector2(0.5f, 1f);
            links.pivot = new Vector2(0f, 0.5f);
            links.offsetMin = Vector2.zero;
            links.offsetMax = new Vector2(-540f, 0f);
            var rechts = Flaeche("Rechts", _fernrohr, null, dunkel);
            rechts.anchorMin = new Vector2(0.5f, 0f);
            rechts.anchorMax = new Vector2(1f, 1f);
            rechts.offsetMin = new Vector2(540f, 0f);
            rechts.offsetMax = Vector2.zero;
            Absehen(kreis);
            _fernrohr.gameObject.SetActive(false);

            // Roter Schadens-Rand: ueber dem Fernrohr, unter dem HUD
            SchadenBauen();

            _sicher = new GameObject("Sicher", typeof(RectTransform)).GetComponent<RectTransform>();
            _sicher.SetParent(_wurzel, false);
            _sicher.offsetMin = _sicher.offsetMax = Vector2.zero;

            // Fadenkreuz
            _kreuz = Flaeche("Fadenkreuz", _sicher, null, Color.clear);
            _kreuz.sizeDelta = Vector2.zero;
            var randFarbe = Dunkelgruen;
            randFarbe.a = 0.75f;
            var strichFarbe = Sand;
            strichFarbe.a = 0.95f;
            for (int i = 0; i < 4; i++)
            {
                bool waagrecht = i < 2;
                var groesse = waagrecht ? new Vector2(strich, dicke) : new Vector2(dicke, strich);
                _rand[i] = Flaeche("Rand", _kreuz, null, randFarbe);
                _rand[i].sizeDelta = groesse + new Vector2(2f, 2f);
            }
            for (int i = 0; i < 4; i++)
            {
                bool waagrecht = i < 2;
                _striche[i] = Flaeche("Strich", _kreuz, null, strichFarbe);
                _striche[i].sizeDelta = waagrecht ? new Vector2(strich, dicke) : new Vector2(dicke, strich);
                _kreuzBilder[i] = _striche[i].GetComponent<Image>();
            }
            var punktRand = Flaeche("PunktRand", _kreuz, null, randFarbe);
            punktRand.sizeDelta = new Vector2(dicke + 2f, dicke + 2f);
            var punkt = Flaeche("Punkt", _kreuz, null, strichFarbe);
            punkt.sizeDelta = new Vector2(dicke, dicke);
            _kreuzBilder[4] = punkt.GetComponent<Image>();
            KreuzFarbe(0f);
            _kreuz.gameObject.SetActive(false);

            // Treffermarker
            _marker = Flaeche("Treffer", _sicher, null, Color.clear);
            _marker.sizeDelta = Vector2.zero;
            _markerRing = Flaeche("Ring", _marker, _mittel != null ? _mittel.ring : null, Sand).GetComponent<Image>();
            ((RectTransform)_markerRing.transform).sizeDelta = new Vector2(46f, 46f);
            for (int i = 0; i < 4; i++)
            {
                float winkel = 45f + 90f * i;
                var richtung = new Vector2(Mathf.Cos(winkel * Mathf.Deg2Rad), Mathf.Sin(winkel * Mathf.Deg2Rad));
                var r = Flaeche("Rand", _marker, null, Dunkelgruen);
                r.sizeDelta = new Vector2(14f, 5f);
                r.anchoredPosition = richtung * 16f;
                r.localRotation = Quaternion.Euler(0f, 0f, winkel);
                _markerRand[i] = r.GetComponent<Image>();
            }
            for (int i = 0; i < 4; i++)
            {
                float winkel = 45f + 90f * i;
                var richtung = new Vector2(Mathf.Cos(winkel * Mathf.Deg2Rad), Mathf.Sin(winkel * Mathf.Deg2Rad));
                var s = Flaeche("Strich", _marker, null, Sand);
                s.sizeDelta = new Vector2(12f, 3f);
                s.anchoredPosition = richtung * 16f;
                s.localRotation = Quaternion.Euler(0f, 0f, winkel);
                _markerStriche[i] = s.GetComponent<Image>();
            }
            _marker.gameObject.SetActive(false);

            // Munition
            var tafel = Dunkelgruen;
            tafel.a = 0.8f;
            _munition = Flaeche("Munition", _sicher, null, tafel);
            Fasen(_munition);
            _munition.anchorMin = _munition.anchorMax = new Vector2(1f, 1f);
            _munition.pivot = new Vector2(1f, 1f);
            _munition.sizeDelta = new Vector2(330f, TafelHoch);
            var leiste = Flaeche("Leiste", _munition, null, Waldgruen);
            leiste.anchorMin = new Vector2(0f, 0f);
            leiste.anchorMax = new Vector2(0f, 1f);
            leiste.pivot = new Vector2(0f, 0.5f);
            // Streifen innerhalb der gefasten Ecken
            leiste.sizeDelta = new Vector2(6f, -26f);
            leiste.anchoredPosition = new Vector2(5f, 0f);

            var bild = Flaeche("Bild", _munition, null, Sand);
            // Oben Bild und Name der Waffe, darunter Magazin / Reserve
            bild.anchorMin = bild.anchorMax = new Vector2(0f, 1f);
            bild.pivot = new Vector2(0f, 0.5f);
            bild.sizeDelta = new Vector2(104f, 48f);
            bild.anchoredPosition = new Vector2(18f, -36f);
            _waffenBild = bild.GetComponent<Image>();
            _waffenBild.preserveAspect = true;

            _nameText = Schrift("Name", _munition, 22, FontStyle.Bold, TextAnchor.MiddleLeft, Sand);
            Platz(_nameText, new Vector2(0f, 1f), new Vector2(134f, -36f), new Vector2(190f, 30f), new Vector2(0f, 0.5f));
            var linieFarbe = Erdbraun;
            linieFarbe.a = 0.8f;
            var trenner = Flaeche("Linie", _munition, null, linieFarbe);
            trenner.anchorMin = new Vector2(0f, 1f);
            trenner.anchorMax = new Vector2(1f, 1f);
            trenner.pivot = new Vector2(0.5f, 0.5f);
            trenner.sizeDelta = new Vector2(-32f, 2f);
            trenner.anchoredPosition = new Vector2(3f, -70f);
            var modusFarbe = Sand;
            modusFarbe.a = 0.8f;
            _modusText = Schrift("Modus", _munition, 18, FontStyle.Bold, TextAnchor.LowerLeft, modusFarbe);
            Platz(_modusText, new Vector2(0f, 0f), new Vector2(20f, 14f), new Vector2(120f, 26f), new Vector2(0f, 0f));
            _magText = Schrift("Magazin", _munition, 46, FontStyle.Bold, TextAnchor.LowerRight, Sand);
            Platz(_magText, new Vector2(1f, 0f), new Vector2(-96f, 4f), new Vector2(110f, 56f), new Vector2(1f, 0f));
            var resFarbe = Sand;
            resFarbe.a = 0.65f;
            _resText = Schrift("Reserve", _munition, 28, FontStyle.Normal, TextAnchor.LowerLeft, resFarbe);
            Platz(_resText, new Vector2(1f, 0f), new Vector2(-88f, 12f), new Vector2(80f, 36f), new Vector2(0f, 0f));
            _strichText = Schrift("Strich", _munition, 28, FontStyle.Normal, TextAnchor.LowerLeft, resFarbe);
            _strichText.text = "/";
            Platz(_strichText, new Vector2(1f, 0f), new Vector2(-100f, 12f), new Vector2(16f, 36f), new Vector2(0f, 0f));

            var spur = Erdbraun;
            spur.a = 0.9f;
            var balken = Flaeche("Nachladen", _munition, null, spur);
            balken.anchorMin = new Vector2(0f, 0f);
            balken.anchorMax = new Vector2(1f, 0f);
            balken.pivot = new Vector2(0.5f, 1f);
            balken.sizeDelta = new Vector2(0f, 6f);
            balken.anchoredPosition = new Vector2(0f, -4f);
            _ladeFuellung = Flaeche("Fuellung", balken, null, Sand);
            _ladeFuellung.anchorMin = Vector2.zero;
            _ladeFuellung.anchorMax = new Vector2(0f, 1f);
            _ladeFuellung.offsetMin = _ladeFuellung.offsetMax = Vector2.zero;
            _ladeBalken = balken.gameObject;
            _ladeBalken.SetActive(false);

            _hinweis = Schrift("Hinweis", _munition, 22, FontStyle.Bold, TextAnchor.UpperRight, Sand);
            Platz(_hinweis, new Vector2(1f, 0f), new Vector2(-12f, -14f), new Vector2(300f, 30f), new Vector2(1f, 1f));
            _hinweis.enabled = false;
            _munition.gameObject.SetActive(false);

            // Touch-Knoepfe, unten rechts im Daumenbereich
            _feuer = KnopfBauen("Feuer", "FEUER", new Vector2(-170f, 190f), 200f, 30);
            _zielen = KnopfBauen("Zielen", "ZIELEN", new Vector2(-400f, 130f), 140f, 22);
            _laden = KnopfBauen("Nachladen", "LADEN", new Vector2(-150f, 420f), 112f, 20);

            GefuehlBauen();
            OptionenBauen();
            DevBauen();
            KarteBauen();
        }

        Knopf KnopfBauen(string name, string text, Vector2 wo, float groesse, int schrift)
        {
            var flaecheFarbe = Dunkelgruen;
            flaecheFarbe.a = 0.62f;
            var rt = Flaeche(name, _sicher, _mittel != null ? _mittel.kreis : null, flaecheFarbe);
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(groesse, groesse);
            rt.anchoredPosition = wo;
            var ring = Flaeche("Ring", rt, _mittel != null ? _mittel.ring : null, Sand);
            Strecken(ring);
            var t = Schrift("Text", rt, schrift, FontStyle.Bold, TextAnchor.MiddleCenter, Sand);
            Strecken((RectTransform)t.transform);
            t.text = text;
            rt.gameObject.SetActive(false);
            return new Knopf { rt = rt, flaeche = rt.GetComponent<Image>(), text = t };
        }

        /// <summary>Tafel im Look des UI-Themes: gefaste Ecken, Verlauf, Lichtkante (statt flachem Rechteck).</summary>
        static void Fasen(RectTransform rt, float fase = 12f)
        {
            var img = rt.GetComponent<Image>();
            img.sprite = RioUi.Fase;
            RioUi.Faseln(img, fase);
        }

        /// <summary>
        /// Absehen im Fernrohr (Duplex): dicke schwarze Balken vom Rand her,
        /// duenne Linien in der Mitte, roter Punkt im Ziel. Alles mit hellem
        /// Saum - so bleibt es vor Himmel, weissen Waenden und im Schatten
        /// sichtbar (die alten haarfeinen Sand-Linien verschwanden vor Hellem).
        /// </summary>
        void Absehen(RectTransform kreis)
        {
            var schwarz = new Color(0.02f, 0.02f, 0.02f, 0.95f);
            var saum = new Color(1f, 0.96f, 0.86f, 0.4f);
            // Duenne Linien in der Mitte (0.3 bis 0.7 des Kreises)
            Strich(kreis, "Waagrecht", true, 0.3f, 0.7f, 2f, schwarz, saum);
            Strich(kreis, "Senkrecht", false, 0.3f, 0.7f, 2f, schwarz, saum);
            // Dicke Balken vom Rand bis kurz vor die Mitte
            Strich(kreis, "BalkenL", true, 0.03f, 0.3f, 9f, schwarz, saum);
            Strich(kreis, "BalkenR", true, 0.7f, 0.97f, 9f, schwarz, saum);
            Strich(kreis, "BalkenO", false, 0.7f, 0.97f, 9f, schwarz, saum);
            Strich(kreis, "BalkenU", false, 0.03f, 0.3f, 9f, schwarz, saum);
            // Zielpunkt
            var punktSaum = Flaeche("PunktSaum", kreis, null, saum);
            punktSaum.anchorMin = punktSaum.anchorMax = new Vector2(0.5f, 0.5f);
            punktSaum.sizeDelta = new Vector2(9f, 9f);
            var punkt = Flaeche("Punkt", kreis, null, new Color(0.9f, 0.12f, 0.08f, 1f));
            punkt.anchorMin = punkt.anchorMax = new Vector2(0.5f, 0.5f);
            punkt.sizeDelta = new Vector2(5f, 5f);
        }

        void Strich(RectTransform eltern, string name, bool waagrecht, float von, float bis, float dicke, Color farbe, Color saum)
        {
            var s = Flaeche(name + "Saum", eltern, null, saum);
            var l = Flaeche(name, eltern, null, farbe);
            foreach (var rt in new[] { s, l })
            {
                rt.anchorMin = waagrecht ? new Vector2(von, 0.5f) : new Vector2(0.5f, von);
                rt.anchorMax = waagrecht ? new Vector2(bis, 0.5f) : new Vector2(0.5f, bis);
            }
            l.sizeDelta = waagrecht ? new Vector2(0f, dicke) : new Vector2(dicke, 0f);
            s.sizeDelta = waagrecht ? new Vector2(3f, dicke + 3f) : new Vector2(dicke + 3f, 3f);
        }

        RectTransform Flaeche(string name, Transform eltern, Sprite bild, Color farbe)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(eltern, false);
            var img = go.GetComponent<Image>();
            img.sprite = bild;
            img.color = farbe;
            img.raycastTarget = false;
            return rt;
        }

        /// <summary>Text: TextMeshPro mit Theme-Schrift und weichem Schatten (vorher UI.Text, unscharf).</summary>
        TextMeshProUGUI Schrift(string name, Transform eltern, int groesse, FontStyle stil, TextAnchor ausrichtung, Color farbe) =>
            RioUi.Text(name, eltern, groesse, stil, ausrichtung, farbe);

        static void Platz(TMP_Text t, Vector2 anker, Vector2 wo, Vector2 groesse, Vector2 pivot)
        {
            var rt = (RectTransform)t.transform;
            rt.anchorMin = rt.anchorMax = anker;
            rt.pivot = pivot;
            rt.sizeDelta = groesse;
            rt.anchoredPosition = wo;
        }

        static void Strecken(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Zeigen(Component c, bool an)
        {
            if (c != null && c.gameObject.activeSelf != an) c.gameObject.SetActive(an);
        }

        static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
