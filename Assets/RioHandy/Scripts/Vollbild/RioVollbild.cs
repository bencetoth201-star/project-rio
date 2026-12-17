using System;
using System.Collections.Generic;
using Rio.Player;
using Rio.Ui;
using Rio.Waffenrad;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Vollbild fuer Handy-Apps, die mehr Platz brauchen (Shops, Immobilien,
    /// Waffen): wie eine Website im Ingame-Browser ueber den ganzen
    /// Schirm. Tippt man ein solches App-Symbol an, blendet das Handy seinen
    /// Rahmen aus und dieses Vollbild ein (0,2 s); zu geht es mit dem Pfeil
    /// oben links, Escape/Backspace (Android: Zurueck-Taste) oder B am Pad
    /// zurueck zum Homescreen, mit dem X oben rechts ganz zu.
    ///
    /// Oben eine Leiste: Zurueck, Name der App, Kontostand (Banco), X.
    /// Darunter der Inhalt der App (<see cref="RioVollbildApp"/>), dazu fuer
    /// alle Apps eine Meldung unten und eine Rueckfrage (Kaufen? Verkaufen?).
    ///
    /// Solange es offen ist, bleibt die Figur stehen
    /// (BlockCharacterController.AllesGesperrt); das Handy bleibt dabei
    /// offen und haelt seine Sperren (Kampf, Kamera, Zeiger frei).
    ///
    /// Bedienung wie im Handy: Tippen und Ziehen (Finger, Maus, Mausrad),
    /// Pfeile/Steuerkreuz und Enter/A waehlen, Q/E bzw. LB/RB wechseln den
    /// Reiter. Treffer rechnet es selbst (RioHandyKnopf, kein EventSystem),
    /// Listen schieben mit <see cref="RioHandyListe"/>.
    ///
    /// Leinwand: Referenz 1080 x 1920 hochkant bzw. 1920 x 1080 quer (die
    /// kurze Seite hat immer 1080 Einheiten), Safe Area beachtet.
    /// </summary>
    [DefaultExecutionOrder(-96)]
    public class RioVollbild : MonoBehaviour
    {
        public const int Ordnung = 170;
        public const float Dauer = 0.2f;
        public const float LeisteHoehe = 124f;
        const float Ziehschwelle = 14f;
        const int KeinZeiger = int.MinValue, MausZeiger = -1;

        public static RioVollbild Da { get; private set; }

        /// <summary>Ist eine Vollbild-App offen (auch waehrend sie einblendet)?</summary>
        public static bool IstOffen => Da != null && Da._app != null && !Da._schliesst;

        /// <summary>
        /// Gehoert die Eingabe gerade dem Vollbild? Auch im Bild, in dem es
        /// zugeht: sonst schloesse dieselbe Escape-Taste gleich das Handy mit.
        /// </summary>
        public static bool FaengtEingabe => Da != null && ((Da._app != null && !Da._schliesst) || Da._zuBild >= Time.frameCount);

        /// <summary>Wie sichtbar das Handy dahinter noch sein soll (Rahmen blendet gegenlaeufig aus).</summary>
        public float RahmenAlpha => _allesZu ? 0f : 1f - _sicht;

        /// <summary>Die offene App (null: keine).</summary>
        public RioVollbildApp App => _app;

        // ---- Aufbau
        Canvas _canvas;
        CanvasScaler _skala;
        CanvasGroup _gruppe;
        RectTransform _wurzel, _sicher, _inhalt, _fenster, _leiste;
        Image _grund, _akzentLinie, _leisteGrund;
        TextMeshProUGUI _titel, _unter, _konto, _kontoLabel;
        RectTransform _kontoPille;
        RioHandyKnopf _zurueckKnopf, _zuKnopf;
        RectTransform _fokusRahmen;

        // Meldung unten
        RectTransform _meldung;
        CanvasGroup _meldungGruppe;
        Image _meldungGrund, _meldungKante;
        TextMeshProUGUI _meldungText;

        /// <summary>Farben einer App fuer Rueckfragen und Meldungen (z. B. Submundo: schwarz-rot).</summary>
        public sealed class FrageStil
        {
            public Color fenster, kante, abdunkeln, titel, text;
            /// <summary>Ja-Knopf und erste Auswahl; zweit fuer die weiteren Auswahlknoepfe.</summary>
            public Color ja, zweit, nein;
            public Color meldung, warnung;
        }

        Image _frageFensterBild, _frageKante, _frageDunkel;
        FrageStil _stilJetzt;

        /// <summary>Farben der offenen App auf Rueckfrage und Meldung legen (nur wenn sie sich aendern).</summary>
        void StilSetzen()
        {
            var stil = _app != null ? _app.Stil : null;
            if (stil == _stilJetzt && _frageFensterBild != null && _frageFensterBild.color != Color.clear) return;
            _stilJetzt = stil;
            _frageFensterBild.color = stil != null ? stil.fenster : RioHandyFarben.Hex(0x1C3427);
            _frageDunkel.color = stil != null ? stil.abdunkeln : new Color(0.02f, 0.05f, 0.03f, 0.72f);
            if (_frageKante != null) _frageKante.color = stil != null ? stil.kante : new Color(RioUi.T.sand.r, RioUi.T.sand.g, RioUi.T.sand.b, 0.22f);
            if (_meldungKante != null) _meldungKante.color = stil != null ? stil.kante : new Color(RioUi.T.sand.r, RioUi.T.sand.g, RioUi.T.sand.b, 0.22f);
            _frageTitel.color = stil != null ? stil.titel : Text;
            _frageText.color = stil != null ? stil.text : TextLeise;
            _meldungText.color = stil != null ? stil.titel : Text;
            KnopfFarbe(_nein, stil != null ? stil.nein : Braun);
        }
        float _meldungBis = -1f;

        // Rueckfrage
        RectTransform _frage;
        CanvasGroup _frageGruppe;
        RectTransform _frageFenster;
        TextMeshProUGUI _frageTitel, _frageText;
        RioKnopf _ja, _nein;
        Action _jaTun;
        Action<int> _wahlTun;
        readonly List<RioKnopf> _wahl = new List<RioKnopf>();
        bool _frageOffen;

        // ---- Zustand
        RioVollbildApp _app;
        readonly Dictionary<RioVollbildApp, RioVollbildApp> _apps = new Dictionary<RioVollbildApp, RioVollbildApp>();
        float _sicht;
        bool _schliesst, _allesZu;
        int _zuBild = -1, _abBild;
        int _kontoStand = int.MinValue;
        Vector2 _groesse;
        bool _gesperrt;
        Color _akzent;

        // ---- Eingabe
        int _zeiger = KeinZeiger;
        Vector2 _zStart, _zLetzt;
        bool _gezogen;
        RioHandyListe _zListe;
        RioHandyKnopf _fokus;
        bool _fokusSichtbar, _rahmenNeu;
        Vector2Int _richtungVorher;
        float _richtungNaechste;
        readonly List<RioHandyKnopf> _knoepfe = new List<RioHandyKnopf>();
        readonly List<RioHandyListe> _listen = new List<RioHandyListe>();
        static readonly Vector3[] Ecken = new Vector3[4];

        static readonly Dictionary<string, Sprite> _symbole = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Da = null;
            _symbole.Clear();
            _farben = Standard;
        }

        // ------------------------------------------------ Farben (Dunkelgruen, Gruen, Braun)

        /// <summary>
        /// Die Farben der Vollbild-Apps. Im Browser (RioNet) setzt jede
        /// Website ihre eigenen (<see cref="FarbenSetzen"/>); es ist immer nur
        /// eine App sichtbar, ihre Oberflaeche entsteht und faerbt sich, waehrend
        /// sie sichtbar ist. Alle anderen Apps sehen die Standardfarben.
        /// </summary>
        [Serializable]
        public class Farben
        {
            public Color grund = RioHandyFarben.Hex(0x0F1E16);
            public Color flaeche = RioHandyFarben.Hex(0x1A3024);
            public Color karte = RioHandyFarben.Hex(0x22402F);
            public Color karteHell = RioHandyFarben.Hex(0x2B4E39);
            public Color braun = RioHandyFarben.Hex(0x5A3E2B);
            public Color braunHell = RioHandyFarben.Hex(0x7A5639);
            public Color text = RioHandyFarben.SandHell;
            public Color textLeise = RioHandyFarben.A(RioHandyFarben.Sand, 0.78f);
            public Color gruen = RioHandyFarben.Hex(0x6DB35F);
            public Color rot = RioHandyFarben.Hex(0xC8553D);
        }

        static readonly Farben Standard = new Farben();
        static Farben _farben = Standard;

        public static Color Grund => _farben.grund;
        public static Color Flaeche => _farben.flaeche;
        public static Color Karte => _farben.karte;
        public static Color KarteHell => _farben.karteHell;
        public static Color Braun => _farben.braun;
        public static Color BraunHell => _farben.braunHell;
        public static Color Text => _farben.text;
        public static Color TextLeise => _farben.textLeise;
        public static Color Gruen => _farben.gruen;
        public static Color Rot => _farben.rot;

        /// <summary>Gelten gerade Website-Farben (Browser) statt der Standardfarben?</summary>
        public static bool Gestylt => _farben != Standard;

        /// <summary>Farben fuer die sichtbare App (null: Standard).</summary>
        public static void FarbenSetzen(Farben f) => _farben = f ?? Standard;

        // ------------------------------------------------ Anlegen

        /// <summary>Legt das Vollbild an (einmal, vom Handy).</summary>
        public static RioVollbild Anlegen(Transform eltern)
        {
            if (Da != null) return Da;
            var go = new GameObject("RioVollbild", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(eltern, false);
            return go.AddComponent<RioVollbild>();
        }

        void Awake()
        {
            if (Da != null && Da != this)
            {
                Destroy(gameObject);
                return;
            }
            Da = this;
            Bauen();
            gameObject.SetActive(true);
            _wurzel.gameObject.SetActive(false);
            RioGeld.Geaendert += KontoGeaendert;
        }

        void OnDestroy()
        {
            if (Da != this) return;
            RioGeld.Geaendert -= KontoGeaendert;
            Sperre(false);
            Da = null;
        }

        void Bauen()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = Ordnung;
            _canvas.pixelPerfect = false;
            _canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1
                                             | AdditionalCanvasShaderChannels.Normal
                                             | AdditionalCanvasShaderChannels.Tangent;
            _skala = gameObject.AddComponent<CanvasScaler>();
            _skala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _skala.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _skala.referencePixelsPerUnit = 100f;
            SkalaAnpassen();

            _wurzel = RioUi.Kind("Vollbild", transform);
            RioUi.Strecken(_wurzel);
            _gruppe = _wurzel.gameObject.AddComponent<CanvasGroup>();
            _gruppe.blocksRaycasts = false;
            _gruppe.interactable = false;

            // Grund ueber den ganzen Schirm (auch hinter Notch und Gestenleiste)
            _grund = RioUi.Bild("Grund", _wurzel, RioUi.Weiss, Grund);
            RioUi.Strecken(_grund.rectTransform, -8f);
            var schein = RioUi.Bild("Schein", _wurzel, RioUi.Glanz, RioHandyFarben.A(RioHandyFarben.Waldgruen, 0.5f));
            var sr = schein.rectTransform;
            sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 1f);
            sr.sizeDelta = new Vector2(2800f, 1500f);
            sr.anchoredPosition = new Vector2(0f, 120f);

            // Alles Weitere in der Safe Area; _fenster federt beim Ein- und Ausblenden
            _fenster = RioUi.Kind("Fenster", _wurzel);
            RioUi.Strecken(_fenster);
            _sicher = RioUi.Kind("Sicher", _fenster);
            RioUi.Strecken(_sicher);
            _sicher.gameObject.AddComponent<RioSafeArea>();

            LeisteBauen();

            _inhalt = RioUi.Kind("Inhalt", _sicher);
            RioUi.Strecken(_inhalt);
            _inhalt.offsetMax = new Vector2(0f, -LeisteHoehe);

            MeldungBauen();
            FrageBauen();

            var rahmen = RioUi.Bild("Fokus", _wurzel, RioUi.FaseRand, RioHandyFarben.A(Gruen, 0.95f));
            RioUi.Faseln(rahmen, 20f);
            _fokusRahmen = rahmen.rectTransform;
            _fokusRahmen.anchorMin = _fokusRahmen.anchorMax = new Vector2(0.5f, 0.5f);
            _fokusRahmen.gameObject.SetActive(false);
        }

        void LeisteBauen()
        {
            var leiste = _leiste = RioUi.Kind("Leiste", _sicher);
            leiste.anchorMin = new Vector2(0f, 1f);
            leiste.anchorMax = new Vector2(1f, 1f);
            leiste.pivot = new Vector2(0.5f, 1f);
            leiste.sizeDelta = new Vector2(0f, LeisteHoehe);
            leiste.anchoredPosition = Vector2.zero;

            // Grund reicht nach oben ueber die Safe Area hinaus (Notch)
            _leisteGrund = RioUi.Bild("Grund", leiste, RioUi.Weiss, RioHandyFarben.Hex(0x13261C));
            RioUi.Strecken(_leisteGrund.rectTransform);
            _leisteGrund.rectTransform.offsetMin = new Vector2(-600f, 0f);
            _leisteGrund.rectTransform.offsetMax = new Vector2(600f, 400f);
            _akzentLinie = RioUi.Bild("Linie", leiste, RioUi.Weiss, Gruen);
            var lr = _akzentLinie.rectTransform;
            lr.anchorMin = new Vector2(0f, 0f);
            lr.anchorMax = new Vector2(1f, 0f);
            lr.pivot = new Vector2(0.5f, 0f);
            lr.offsetMin = new Vector2(-600f, 0f);
            lr.offsetMax = new Vector2(600f, 4f);

            _zurueckKnopf = RundKnopf("Zurueck", leiste, "Zurueck", new Vector2(0f, 0.5f), new Vector2(14f, 0f));
            _zurueckKnopf.Gedrueckt += Zurueck;

            _zuKnopf = RundKnopf("Zu", leiste, "Kreuz", new Vector2(1f, 0.5f), new Vector2(-14f, 0f));
            _zuKnopf.Gedrueckt += () => Schliessen(true);

            _titel = RioUi.Text("Titel", leiste, 48f, RioSchrift.Titel, Text, TextAlignmentOptions.BottomLeft);
            var tr = _titel.rectTransform;
            tr.anchorMin = new Vector2(0f, 0.5f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.offsetMin = new Vector2(140f, -4f);
            tr.offsetMax = new Vector2(-470f, -8f);
            _titel.overflowMode = TextOverflowModes.Ellipsis;

            _unter = RioUi.Text("Unter", leiste, 24f, RioSchrift.Text, TextLeise, TextAlignmentOptions.TopLeft);
            var ur = _unter.rectTransform;
            ur.anchorMin = new Vector2(0f, 0f);
            ur.anchorMax = new Vector2(1f, 0.5f);
            ur.offsetMin = new Vector2(141f, 8f);
            ur.offsetMax = new Vector2(-470f, -2f);
            _unter.overflowMode = TextOverflowModes.Ellipsis;

            // Kontostand: Pille links vom X
            var pille = RioUi.Panel("Konto", leiste, RioHandyFarben.A(RioHandyFarben.Waldgruen, 0.95f), true, 14f);
            _kontoPille = pille.rectTransform;
            _kontoPille.anchorMin = _kontoPille.anchorMax = new Vector2(1f, 0.5f);
            _kontoPille.pivot = new Vector2(1f, 0.5f);
            _kontoPille.anchoredPosition = new Vector2(-136f, 0f);
            _kontoPille.sizeDelta = new Vector2(300f, 92f);
            var bank = RioUi.Bild("Symbol", _kontoPille, Symbol("App_Bank"), RioHandyFarben.Sand);
            bank.preserveAspect = true;
            RioUi.Platz(bank.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(44f, 44f));
            _kontoLabel = RioUi.Text("Label", _kontoPille, 18f, RioSchrift.Titel, TextLeise, TextAlignmentOptions.BottomLeft);
            var kl = _kontoLabel.rectTransform;
            kl.anchorMin = new Vector2(0f, 0.5f);
            kl.anchorMax = new Vector2(1f, 1f);
            kl.offsetMin = new Vector2(74f, 0f);
            kl.offsetMax = new Vector2(-16f, -10f);
            _kontoLabel.text = "BANCO";
            _konto = RioUi.Text("Betrag", _kontoPille, 36f, RioSchrift.Zahl, Text, TextAlignmentOptions.TopLeft);
            var kr = _konto.rectTransform;
            kr.anchorMin = new Vector2(0f, 0f);
            kr.anchorMax = new Vector2(1f, 0.5f);
            kr.offsetMin = new Vector2(74f, 6f);
            kr.offsetMax = new Vector2(-16f, 4f);
        }

        /// <summary>Runder Knopf mit Symbol (Leiste).</summary>
        RioHandyKnopf RundKnopf(string name, Transform eltern, string symbol, Vector2 anker, Vector2 pos)
        {
            var grund = RioUi.Bild(name, eltern, RioUi.Kreis, RioHandyFarben.A(RioHandyFarben.Waldgruen, 0.9f));
            var rt = grund.rectTransform;
            RioUi.Platz(rt, anker, pos, new Vector2(104f, 104f));
            var icon = RioUi.Bild("Icon", rt, Symbol(symbol), Text);
            icon.preserveAspect = true;
            RioUi.Platz(icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f));
            var k = grund.gameObject.AddComponent<RioHandyKnopf>();
            k.flaeche = grund;
            return k;
        }

        void MeldungBauen()
        {
            _meldungGrund = RioUi.Panel("Meldung", _sicher, RioHandyFarben.A(RioHandyFarben.Hex(0x13261C), 0.97f), true, 16f);
            _meldung = _meldungGrund.rectTransform;
            _meldungKante = _meldung.Find("Kante")?.GetComponent<Image>();
            // Oben unter der Leiste: unten liegen die Knoepfe der Detailseite
            _meldung.anchorMin = _meldung.anchorMax = new Vector2(0.5f, 1f);
            _meldung.pivot = new Vector2(0.5f, 1f);
            _meldung.anchoredPosition = new Vector2(0f, -(LeisteHoehe + 18f));
            _meldung.sizeDelta = new Vector2(760f, 96f);
            _meldungGruppe = _meldung.gameObject.AddComponent<CanvasGroup>();
            _meldungText = RioUi.Text("Text", _meldung, 30f, RioSchrift.Text, Text);
            RioUi.Strecken(_meldungText.rectTransform, 20f);
            _meldungText.textWrappingMode = TextWrappingModes.Normal;
            _meldung.gameObject.SetActive(false);
        }

        void FrageBauen()
        {
            _frage = RioUi.Kind("Frage", _wurzel);
            RioUi.Strecken(_frage);
            _frageGruppe = _frage.gameObject.AddComponent<CanvasGroup>();
            var dunkel = RioUi.Bild("Abdunkeln", _frage, RioUi.Weiss, new Color(0.02f, 0.05f, 0.03f, 0.72f));
            _frageDunkel = dunkel;
            RioUi.Strecken(dunkel.rectTransform, -8f);
            var fenster = RioUi.Panel("Fenster", _frage, RioHandyFarben.Hex(0x1C3427), true, 22f);
            _frageFenster = fenster.rectTransform;
            _frageFensterBild = fenster;
            _frageKante = _frageFenster.Find("Kante")?.GetComponent<Image>();
            RioUi.Platz(_frageFenster, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 440f));

            _frageTitel = RioUi.Text("Titel", _frageFenster, 44f, RioSchrift.Titel, Text, TextAlignmentOptions.Top);
            var tr = _frageTitel.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.sizeDelta = new Vector2(-60f, 60f);
            tr.anchoredPosition = new Vector2(0f, -34f);

            _frageText = RioUi.Text("Text", _frageFenster, 30f, RioSchrift.Text, TextLeise, TextAlignmentOptions.Top);
            var xr = _frageText.rectTransform;
            xr.anchorMin = new Vector2(0f, 0f);
            xr.anchorMax = new Vector2(1f, 1f);
            xr.offsetMin = new Vector2(44f, 160f);
            xr.offsetMax = new Vector2(-44f, -106f);
            _frageText.textWrappingMode = TextWrappingModes.Normal;

            _nein = KnopfMitTreffer("Nein", _frageFenster, Braun, "CANCEL", null, 32f);
            RioUi.Platz(_nein.rt, new Vector2(0f, 0f), new Vector2(36f, 34f), new Vector2(360f, 112f));
            _nein.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => FrageZu(false);
            _ja = KnopfMitTreffer("Ja", _frageFenster, Gruen, "OK", null, 32f);
            RioUi.Platz(_ja.rt, new Vector2(1f, 0f), new Vector2(-36f, 34f), new Vector2(360f, 112f));
            _ja.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => FrageZu(true);
            // Auswahl (z. B. Zahlart): bis zu drei Knoepfe ueber ABBRECHEN
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                // Text nicht leer: sonst baut RioUi.Knopf einen reinen Symbolknopf ohne Beschriftung
                var w = KnopfMitTreffer("Wahl" + i, _frageFenster, Gruen, "OK", null, 32f);
                w.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => WahlZu(n);
                w.rt.gameObject.SetActive(false);
                _wahl.Add(w);
            }

            _frage.gameObject.SetActive(false);
        }

        // ------------------------------------------------ Fuer die Apps

        /// <summary>Der Bereich unter der Leiste, in den die App baut.</summary>
        public RectTransform Inhalt => _inhalt;

        /// <summary>Breite und Hoehe des Inhalts (Einheiten).</summary>
        public Vector2 InhaltGroesse => _inhalt.rect.size;

        /// <summary>Quer (breiter als hoch)? Dann zweispaltig.</summary>
        public bool Quer => _inhalt.rect.width > _inhalt.rect.height * 1.15f;

        /// <summary>Knopf (RioUi) mit Treffer (RioHandyKnopf): klick ueber .Gedrueckt am RioHandyKnopf oder den Rueckgabewert.</summary>
        public static RioKnopf KnopfMitTreffer(string name, Transform eltern, Color farbe, string text, Sprite icon = null,
                                               float textGroesse = 30f, float iconGroesse = 46f)
        {
            var k = RioUi.Knopf(name, eltern, farbe, text, icon, textGroesse, iconGroesse);
            var t = k.rt.gameObject.AddComponent<RioHandyKnopf>();
            t.flaeche = k.bild;
            if (k.text != null)
            {
                k.text.enableAutoSizing = true;
                k.text.fontSizeMax = textGroesse;
                k.text.fontSizeMin = Mathf.Min(18f, textGroesse);
            }
            return k;
        }

        /// <summary>Knopf an oder aus (aus: grau, nicht tippbar, nicht im Fokus).</summary>
        public static void KnopfAn(RioKnopf k, bool an)
        {
            k.An(an);
            var t = k.rt.GetComponent<RioHandyKnopf>();
            if (t != null) t.enabled = an;
        }

        /// <summary>Knopf neu einfaerben (behaelt an/aus).</summary>
        public static void KnopfFarbe(RioKnopf k, Color farbe)
        {
            k.farbe = farbe;
            bool an = k.an;
            k.an = !an;
            k.An(an);
        }

        /// <summary>Ein Fenster, das man schiebt (RioHandyListe mit RectMask2D); Inhalt haengt oben.</summary>
        public static RioHandyListe Liste(string name, Transform eltern)
        {
            var rt = RioUi.Kind(name, eltern);
            RioUi.Strecken(rt);
            rt.gameObject.AddComponent<RectMask2D>();
            var l = rt.gameObject.AddComponent<RioHandyListe>();
            var inhalt = RioUi.Kind("Inhalt", rt);
            inhalt.anchorMin = new Vector2(0f, 1f);
            inhalt.anchorMax = new Vector2(1f, 1f);
            inhalt.pivot = new Vector2(0.5f, 1f);
            inhalt.sizeDelta = Vector2.zero;
            inhalt.anchoredPosition = Vector2.zero;
            l.inhalt = inhalt;
            return l;
        }

        /// <summary>Symbol des Handys (Assets/RioHandy/Bilder/Symbole); fehlt es, wird es gerechnet.</summary>
        public static Sprite Symbol(string name)
        {
            var m = RioHandyMittel.Da;
            var s = m != null ? m.Symbol(name) : null;
            if (s != null) return s;
            if (_symbole.TryGetValue(name, out s) && s != null) return s;
            foreach (var e in RioHandyErzeugen.Symbole)
            {
                if (e.name != name) continue;
                var tex = RioHandyErzeugen.Glyphe(128, e.form);
                tex.name = name;
                s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                s.name = name;
                _symbole[name] = s;
                return s;
            }
            return null;
        }

        /// <summary>Kurze Meldung unten (gut: gruen, warnung: rot), verschwindet nach gut 2 s.</summary>
        public void Meldung(string text, bool warnung = false)
        {
            _meldungText.text = text;
            StilSetzen();
            _meldungGrund.color = _stilJetzt != null ? (warnung ? _stilJetzt.warnung : _stilJetzt.meldung)
                                : warnung ? RioHandyFarben.A(RioHandyFarben.Hex(0x5A2A1E), 0.97f)
                                          : RioHandyFarben.A(RioHandyFarben.Hex(0x1F4A2E), 0.97f);
            float breite = Mathf.Min(_sicher.rect.width - 60f, Mathf.Max(420f, _meldungText.GetPreferredValues(text).x + 80f));
            _meldung.sizeDelta = new Vector2(breite, 96f);
            _meldung.gameObject.SetActive(true);
            _meldung.SetAsLastSibling();
            _meldungGruppe.alpha = 1f;
            _meldungBis = Time.unscaledTime + 2.4f;
            RioUiAnim.Tippen(_meldung);
            if (warnung) RioHaptik.Stoss(40, 120);
        }

        /// <summary>Rueckfrage (Kaufen? Verkaufen?): ja ruft tun, nein schliesst nur.</summary>
        public void Frage(string titel, string text, string ja, Color jaFarbe, Action tun, string nein = "CANCEL")
        {
            StilSetzen();
            _frageTitel.text = titel;
            _frageText.text = text;
            _ja.text.text = ja;
            _nein.text.text = nein;
            KnopfFarbe(_ja, _stilJetzt != null ? _stilJetzt.ja : jaFarbe);
            _jaTun = tun;
            _wahlTun = null;
            _ja.rt.gameObject.SetActive(true);
            foreach (var w in _wahl) w.rt.gameObject.SetActive(false);
            RioUi.Platz(_nein.rt, new Vector2(0f, 0f), new Vector2(36f, 34f), _nein.rt.sizeDelta);
            _frageOffen = true;
            float breite = Mathf.Min(_wurzel.rect.width - 60f, 860f);
            // Hoehe nach dem Text: Titel oben (106), Knoepfe unten (160), dazwischen der Text
            float textH = _frageText.GetPreferredValues(text, breite - 88f, 0f).y;
            float hoehe = Mathf.Clamp(106f + textH + 40f + 160f, 360f, _wurzel.rect.height - 80f);
            _frageFenster.sizeDelta = new Vector2(breite, hoehe);
            float knopf = (breite - 36f * 3f) * 0.5f;
            _ja.rt.sizeDelta = _nein.rt.sizeDelta = new Vector2(knopf, 112f);
            _frage.SetAsLastSibling();
            _fokusRahmen.SetAsLastSibling();
            RioUiAnim.Einblenden(_frageGruppe);
            _fokus = _ja.rt.GetComponent<RioHandyKnopf>();
            ZeigerAbbrechen();
        }

        /// <summary>
        /// Auswahl mit bis zu drei Knoepfen (z. B. Zahlart) und ABBRECHEN.
        /// an[i] = false: Knopf grau und nicht waehlbar. tun bekommt den Index.
        /// </summary>
        public void Wahl(string titel, string text, string[] knoepfe, Color[] farben, bool[] an, Action<int> tun, string nein = "CANCEL")
        {
            int n = Mathf.Clamp(knoepfe != null ? knoepfe.Length : 0, 1, _wahl.Count);
            Frage(titel, text, "", Gruen, null, nein);
            _ja.rt.gameObject.SetActive(false);
            _wahlTun = tun;
            float breite = _frageFenster.sizeDelta.x;
            float hoehe = Mathf.Min(_frageFenster.sizeDelta.y + 132f, _wurzel.rect.height - 40f);
            _frageFenster.sizeDelta = new Vector2(breite, hoehe);
            float w = (breite - 36f * (n + 1)) / n;
            RioHandyKnopf erster = null;
            for (int i = 0; i < _wahl.Count; i++)
            {
                var k = _wahl[i];
                bool zeigen = i < n;
                k.rt.gameObject.SetActive(zeigen);
                if (!zeigen) continue;
                k.text.text = knoepfe[i];
                KnopfFarbe(k, _stilJetzt != null ? (i == 0 ? _stilJetzt.ja : _stilJetzt.zweit)
                              : farben != null && i < farben.Length ? farben[i] : Gruen);
                bool frei = an == null || i >= an.Length || an[i];
                KnopfAn(k, frei);
                RioUi.Platz(k.rt, new Vector2(0f, 0f), new Vector2(36f + i * (w + 36f), 34f + 112f + 20f), new Vector2(w, 112f));
                if (frei && erster == null) erster = k.rt.GetComponent<RioHandyKnopf>();
            }
            _nein.rt.sizeDelta = new Vector2(Mathf.Min(breite - 72f, 420f), 112f);
            RioUi.Platz(_nein.rt, new Vector2(0.5f, 0f), new Vector2(0f, 34f), _nein.rt.sizeDelta);
            _fokus = erster != null ? erster : _nein.rt.GetComponent<RioHandyKnopf>();
        }

        void WahlZu(int i)
        {
            if (!_frageOffen) return;
            _frageOffen = false;
            var tun = _wahlTun;
            _wahlTun = null;
            _jaTun = null;
            RioUiAnim.Ausblenden(_frageGruppe);
            _fokus = null;
            tun?.Invoke(i);
            FokusPruefen();
        }

        void FrageZu(bool ja)
        {
            if (!_frageOffen) return;
            _frageOffen = false;
            var tun = _jaTun;
            _jaTun = null;
            _wahlTun = null;
            RioUiAnim.Ausblenden(_frageGruppe);
            _fokus = null;
            if (ja) tun?.Invoke();
            FokusPruefen();
        }

        public bool FrageOffen => _frageOffen;

        /// <summary>Den Fokus (Pad/Pfeile) auf diesen Knopf setzen.</summary>
        public void FokusAuf(RioHandyKnopf k)
        {
            if (k == null) return;
            _fokus = k;
            var liste = k.GetComponentInParent<RioHandyListe>();
            if (liste != null) liste.Zeigen(k.Rt);
        }

        /// <summary>Klick-Ton des Handys.</summary>
        public void Klick(float laut = 0.7f)
        {
            var h = RioHandy.Da;
            if (h != null) h.Klang(h.Mittel.tippen, laut);
        }

        // ------------------------------------------------ Oeffnen und Schliessen

        /// <summary>Diese App (Prefab aus RioHandyMittel) im Vollbild zeigen; adresse: Ziel in der App (Browser: Website).</summary>
        public void Oeffnen(RioVollbildApp vorlage, string adresse = null)
        {
            if (vorlage == null) return;
            FarbenSetzen(null);
            if (!_apps.TryGetValue(vorlage, out var app) || app == null)
            {
                app = Instantiate(vorlage, _inhalt, false);
                app.name = vorlage.name;
                var rt = (RectTransform)app.transform;
                RioUi.Strecken(rt);
                app.Anmelden(this);
                _apps[vorlage] = app;
            }
            if (_app != null && _app != app)
            {
                _app.Verbergen();
                _app.gameObject.SetActive(false);
            }

            _app = app;
            _schliesst = false;
            _allesZu = false;
            _abBild = Time.frameCount + 1;
            _zeiger = KeinZeiger;
            _fokus = null;
            if (_frageOffen)
            {
                _frageOffen = false;
                _frage.gameObject.SetActive(false);
            }
            _meldung.gameObject.SetActive(false);

            SkalaAnpassen();
            bool eigene = app.EigeneLeiste;
            _leiste.gameObject.SetActive(!eigene);
            _inhalt.offsetMax = new Vector2(0f, eigene ? 0f : -LeisteHoehe);
            _wurzel.gameObject.SetActive(true);
            app.gameObject.SetActive(true);
            app.transform.SetAsFirstSibling();
            Canvas.ForceUpdateCanvases();
            app.Ziel(adresse);
            _groesse = _inhalt.rect.size;
            LeisteSetzen(true);
            _kontoStand = int.MinValue;
            KontoZeigen(false);
            app.Zeigen();
            FokusPruefen();
            Sperre(true);
            RioHaptik.Kurz(12);
        }

        /// <summary>
        /// Zu: alles = false geht zurueck zum Homescreen des Handys, true
        /// schliesst auch das Handy (X).
        /// </summary>
        public void Schliessen(bool alles)
        {
            if (_app == null || _schliesst)
            {
                if (alles) _allesZu = _sicht > 0f;
                return;
            }
            _schliesst = true;
            _allesZu = alles;
            _zuBild = Time.frameCount;
            ZeigerAbbrechen();
            if (_frageOffen)
            {
                _frageOffen = false;
                RioUiAnim.Ausblenden(_frageGruppe);
            }
            _app.Verbergen();
            Sperre(false);
            var h = RioHandy.Da;
            if (alles && h != null && RioHandy.IstOffen) h.Schliessen();
            else Klick(0.5f);
        }

        /// <summary>Zurueck: Rueckfrage zu, sonst die App (Unterseite), sonst zum Handy.</summary>
        public void Zurueck()
        {
            if (_app == null || _schliesst) return;
            if (_frageOffen)
            {
                FrageZu(false);
                return;
            }
            if (_app.Zurueck())
            {
                FokusPruefen();
                return;
            }
            Schliessen(false);
        }

        void Fertig()
        {
            if (_app != null)
            {
                _app.gameObject.SetActive(false);
                _app = null;
            }
            _schliesst = false;
            _wurzel.gameObject.SetActive(false);
            _fokusRahmen.gameObject.SetActive(false);
            FarbenSetzen(null);
        }

        void Sperre(bool an)
        {
            if (_gesperrt == an) return;
            _gesperrt = an;
            BlockCharacterController.AllesGesperrt = an;
        }

        // ------------------------------------------------ Bild fuer Bild

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_app != null && !_schliesst && (RioHandy.Da == null || !RioHandy.IstOffen))
            {
                // Handy von aussen zu (Tod, Anruf beendet, Szene): mit zu
                Schliessen(true);
            }

            float ziel = _app != null && !_schliesst ? 1f : 0f;
            if (_sicht != ziel)
            {
                _sicht = Mathf.MoveTowards(_sicht, ziel, dt / Dauer);
                if (_sicht <= 0f && _schliesst) Fertig();
            }
            // Handy zu (oder schon wieder offen, z. B. schnell neu geoeffnet): Rahmen wieder zeigen
            if (_allesZu && _sicht <= 0f && (RioHandy.Da == null || !RioHandy.Da.UiAktiv || RioHandy.IstOffen)) _allesZu = false;
            if (!_wurzel.gameObject.activeSelf) return;

            float e = Mathf.SmoothStep(0f, 1f, _sicht);
            _gruppe.alpha = e;
            float s = Mathf.Lerp(0.965f, 1f, e);
            _fenster.localScale = new Vector3(s, s, 1f);

            SkalaAnpassen();
            var g = _inhalt.rect.size;
            if ((g - _groesse).sqrMagnitude > 1f)
            {
                _groesse = g;
                if (_app != null) _app.GroesseGeaendert();
            }

            if (_app == null) return;
            LeisteSetzen(false);
            KontoZeigen(true);
            MeldungJedesbild();
            if (!_schliesst)
            {
                _app.Jedesbild();
                if (Time.frameCount >= _abBild) Eingabe();
            }
        }

        void LateUpdate()
        {
            FokusRahmen();
        }

        /// <summary>Referenz nach Lage: hochkant 1080 x 1920 (Breite zaehlt), quer 1920 x 1080 (Hoehe zaehlt).</summary>
        void SkalaAnpassen()
        {
            bool hoch = Screen.height > Screen.width;
            var soll = hoch ? new Vector2(1080f, 1920f) : new Vector2(1920f, 1080f);
            if (_skala.referenceResolution != soll) _skala.referenceResolution = soll;
            float match = hoch ? 0f : 1f;
            if (!Mathf.Approximately(_skala.matchWidthOrHeight, match)) _skala.matchWidthOrHeight = match;
        }

        void LeisteSetzen(bool immer)
        {
            string t = _app.Titel, u = _app.Unterzeile;
            if (immer || _titel.text != t) _titel.text = t;
            if (immer || _unter.text != u) _unter.text = u;
            var a = _app.Akzent;
            if (immer || a != _akzent)
            {
                _akzent = a;
                _akzentLinie.color = a;
                _fokusRahmen.GetComponent<Image>().color = RioHandyFarben.A(Color.Lerp(a, Color.white, 0.25f), 0.95f);
            }
        }

        void KontoGeaendert()
        {
            if (_app != null && _kontoPille != null) RioUiAnim.Tippen(_kontoPille);
        }

        void KontoZeigen(bool weich)
        {
            int k = RioGeld.Kontostand;
            if (k == _kontoStand) return;
            bool mehr = k > _kontoStand && _kontoStand != int.MinValue;
            _kontoStand = k;
            _konto.text = RioGeld.Text(k);
            _konto.color = weich ? (mehr ? Gruen : RioHandyFarben.Hex(0xE7A57E)) : Text;
            float breite = Mathf.Max(_konto.GetPreferredValues(_konto.text).x, 60f) + 74f + 26f;
            _kontoPille.sizeDelta = new Vector2(Mathf.Max(220f, breite), 92f);
            float rechts = 136f + _kontoPille.sizeDelta.x + 16f;
            _titel.rectTransform.offsetMax = new Vector2(-rechts, _titel.rectTransform.offsetMax.y);
            _unter.rectTransform.offsetMax = new Vector2(-rechts, _unter.rectTransform.offsetMax.y);
        }

        void MeldungJedesbild()
        {
            // Farbe des Kontostands gleitet zurueck
            _konto.color = Color.Lerp(_konto.color, Text, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 2.5f));
            if (!_meldung.gameObject.activeSelf) return;
            float rest = _meldungBis - Time.unscaledTime;
            _meldungGruppe.alpha = Mathf.Clamp01(rest / 0.3f);
            if (rest <= 0f) _meldung.gameObject.SetActive(false);
        }

        // ------------------------------------------------ Eingabe

        void Eingabe()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if (!_frageOffen && _app is RioAppBrowser browser && browser.Tastatur(kb))
            {
                Zeiger();
                return;
            }

            bool zurueck = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
                        || (pad != null && pad.buttonEast.wasPressedThisFrame);
            if (zurueck)
            {
                Zurueck();
                if (_app == null || _schliesst) return;
            }

            bool ok = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                   || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (ok)
            {
                if (!_fokusSichtbar)
                {
                    _fokusSichtbar = true;
                    _rahmenNeu = true;
                    FokusPruefen();
                }
                else if (_fokus != null && _fokus.isActiveAndEnabled) Druecken(_fokus);
                if (_app == null || _schliesst) return;
            }

            if (!_frageOffen)
            {
                int reiter = 0;
                if (kb != null && kb.qKey.wasPressedThisFrame) reiter--;
                if (kb != null && kb.eKey.wasPressedThisFrame) reiter++;
                if (pad != null && pad.leftShoulder.wasPressedThisFrame) reiter--;
                if (pad != null && pad.rightShoulder.wasPressedThisFrame) reiter++;
                if (reiter != 0)
                {
                    _app.Reiter(reiter);
                    FokusPruefen();
                }
            }

            Navigieren(kb, pad);
            Zeiger();
        }

        void Navigieren(Keyboard kb, Gamepad pad)
        {
            int x = 0, y = 0;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed) x--;
                if (kb.rightArrowKey.isPressed) x++;
                if (kb.upArrowKey.isPressed) y++;
                if (kb.downArrowKey.isPressed) y--;
            }
            if (pad != null)
            {
                if (pad.dpad.left.isPressed) x--;
                if (pad.dpad.right.isPressed) x++;
                if (pad.dpad.up.isPressed) y++;
                if (pad.dpad.down.isPressed) y--;
                Vector2 stick = pad.leftStick.ReadValue();
                if (stick.sqrMagnitude > 0.36f)
                {
                    if (Mathf.Abs(stick.x) > Mathf.Abs(stick.y)) x += stick.x > 0f ? 1 : -1;
                    else y += stick.y > 0f ? 1 : -1;
                }
                // Rechter Stick schiebt die Liste unter dem Fokus
                float rs = pad.rightStick.ReadValue().y;
                if (Mathf.Abs(rs) > 0.2f)
                {
                    var l = _fokus != null ? _fokus.GetComponentInParent<RioHandyListe>() : ErsteListe();
                    if (l != null) l.Ziehen(-rs * 1400f * Time.unscaledDeltaTime, 0f);
                }
            }
            var r = new Vector2Int(Mathf.Clamp(x, -1, 1), Mathf.Clamp(y, -1, 1));
            if (r.x != 0 && r.y != 0) r.x = 0;

            float jetzt = Time.unscaledTime;
            if (r == Vector2Int.zero)
            {
                _richtungVorher = r;
                return;
            }
            if (r != _richtungVorher)
            {
                _richtungVorher = r;
                _richtungNaechste = jetzt + 0.35f;
                Schritt(r);
            }
            else if (jetzt >= _richtungNaechste)
            {
                _richtungNaechste = jetzt + 0.12f;
                Schritt(r);
            }
        }

        void Schritt(Vector2Int r)
        {
            if (!_fokusSichtbar || _fokus == null || !_fokus.isActiveAndEnabled)
            {
                _fokusSichtbar = true;
                _rahmenNeu = true;
                FokusPruefen();
                return;
            }
            Knoepfe();
            Vector2 von = Mitte(_fokus.Rt);
            var richtung = new Vector2(r.x, r.y);
            RioHandyKnopf bester = null;
            float besterWert = float.MaxValue;
            for (int i = 0; i < _knoepfe.Count; i++)
            {
                var k = _knoepfe[i];
                if (k == null || k == _fokus || !k.fokussierbar || !k.isActiveAndEnabled) continue;
                Vector2 d = Mitte(k.Rt) - von;
                float laengs = Vector2.Dot(d, richtung);
                if (laengs < 4f) continue;
                float quer = Mathf.Abs(d.x * richtung.y - d.y * richtung.x);
                float wert = laengs + 2.5f * quer;
                if (wert < besterWert)
                {
                    besterWert = wert;
                    bester = k;
                }
            }
            if (bester == null) return;
            FokusAuf(bester);
            Klick(0.3f);
        }

        /// <summary>Fokus behalten, wenn er noch gilt; sonst der Startknopf der App, sonst der erste.</summary>
        public void FokusPruefen()
        {
            Knoepfe();
            if (_fokus != null && _fokus.isActiveAndEnabled && _fokus.fokussierbar && _knoepfe.Contains(_fokus)) return;
            _fokus = null;
            if (!_frageOffen && _app != null)
            {
                var start = _app.StartFokus;
                if (start != null && start.isActiveAndEnabled && start.fokussierbar)
                {
                    FokusAuf(start);
                    return;
                }
            }
            for (int i = 0; i < _knoepfe.Count; i++)
            {
                var k = _knoepfe[i];
                if (k == null || !k.fokussierbar || !k.isActiveAndEnabled || k == _zurueckKnopf || k == _zuKnopf) continue;
                _fokus = k;
                return;
            }
        }

        /// <summary>Alle Knoepfe, die gerade zaehlen: in der Rueckfrage nur ihre, sonst Leiste und App.</summary>
        void Knoepfe()
        {
            _knoepfe.Clear();
            if (_frageOffen)
            {
                _frageFenster.GetComponentsInChildren(false, _knoepfe);
                return;
            }
            _sicher.GetComponentsInChildren(false, _knoepfe);
            if (_app == null) return;
            for (int i = _knoepfe.Count - 1; i >= 0; i--)
                if (_knoepfe[i] != null && _knoepfe[i].transform.IsChildOf(_app.transform) && !_app.KnopfErlaubt(_knoepfe[i]))
                    _knoepfe.RemoveAt(i);
        }

        Vector2 Mitte(RectTransform rt)
        {
            Vector3 w = rt.TransformPoint(rt.rect.center);
            return _wurzel.InverseTransformPoint(w);
        }

        void FokusRahmen()
        {
            bool zeigen = _app != null && !_schliesst && _fokusSichtbar && _zeiger == KeinZeiger
                          && _fokus != null && _fokus.isActiveAndEnabled;
            if (_fokusRahmen.gameObject.activeSelf != zeigen)
            {
                _fokusRahmen.gameObject.SetActive(zeigen);
                _rahmenNeu = true;
            }
            if (!zeigen) return;
            _fokus.Rt.GetWorldCorners(Ecken);
            Vector2 a = _wurzel.InverseTransformPoint(Ecken[0]);
            Vector2 b = _wurzel.InverseTransformPoint(Ecken[2]);
            Vector2 mitte = (a + b) * 0.5f - _wurzel.rect.center;
            Vector2 groesse = b - a + new Vector2(14f, 14f);
            float k = _rahmenNeu ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 28f);
            _rahmenNeu = false;
            _fokusRahmen.anchoredPosition = Vector2.Lerp(_fokusRahmen.anchoredPosition, mitte, k);
            _fokusRahmen.sizeDelta = Vector2.Lerp(_fokusRahmen.sizeDelta, groesse, k);
            _fokusRahmen.SetAsLastSibling();
        }

        float Skala => _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;

        void Zeiger()
        {
            if (_zeiger == KeinZeiger)
            {
                if (ZeigerBeginn(out int id, out Vector2 pos))
                {
                    _zeiger = id;
                    _zStart = _zLetzt = pos;
                    _gezogen = false;
                    _fokusSichtbar = false;
                    _zListe = _frageOffen ? null : ListeUnter(pos);
                    if (_zListe != null) _zListe.Anhalten();
                }
                MausRad();
                return;
            }

            ZeigerLesen(_zeiger, out Vector2 p, out bool gedrueckt);
            if (gedrueckt)
            {
                Vector2 schritt = (p - _zLetzt) / Skala;
                Vector2 gesamt = (p - _zStart) / Skala;
                _zLetzt = p;
                if (!_gezogen && gesamt.sqrMagnitude > Ziehschwelle * Ziehschwelle)
                {
                    _gezogen = true;
                    schritt = gesamt;
                }
                if (_gezogen && _zListe != null) _zListe.Ziehen(schritt.y, Time.unscaledDeltaTime);
                return;
            }

            _zeiger = KeinZeiger;
            if (!_gezogen)
            {
                var k = Treffer(p);
                if (k != null) Druecken(k);
                return;
            }
            if (_zListe != null) _zListe.Loslassen();
        }

        void ZeigerAbbrechen()
        {
            if (_zeiger == KeinZeiger) return;
            if (_zListe != null) _zListe.Loslassen();
            _zeiger = KeinZeiger;
        }

        static bool ZeigerBeginn(out int id, out Vector2 pos)
        {
            var schirm = Touchscreen.current;
            if (schirm != null)
            {
                var t = schirm.touches;
                for (int i = 0; i < t.Count; i++)
                {
                    if (!t[i].press.wasPressedThisFrame) continue;
                    id = t[i].touchId.ReadValue();
                    pos = t[i].position.ReadValue();
                    return true;
                }
            }
            var maus = Mouse.current;
            if (maus != null && Cursor.lockState != CursorLockMode.Locked && maus.leftButton.wasPressedThisFrame)
            {
                id = MausZeiger;
                pos = maus.position.ReadValue();
                return true;
            }
            id = KeinZeiger;
            pos = default;
            return false;
        }

        void ZeigerLesen(int id, out Vector2 pos, out bool gedrueckt)
        {
            if (id == MausZeiger)
            {
                var maus = Mouse.current;
                pos = maus != null ? maus.position.ReadValue() : _zLetzt;
                gedrueckt = maus != null && maus.leftButton.isPressed;
                return;
            }
            var schirm = Touchscreen.current;
            if (schirm != null)
            {
                var t = schirm.touches;
                for (int i = 0; i < t.Count; i++)
                {
                    if (t[i].touchId.ReadValue() != id) continue;
                    pos = t[i].position.ReadValue();
                    gedrueckt = t[i].press.isPressed;
                    return;
                }
            }
            pos = _zLetzt;
            gedrueckt = false;
        }

        void MausRad()
        {
            var maus = Mouse.current;
            if (maus == null || Cursor.lockState == CursorLockMode.Locked || _frageOffen) return;
            float rad = maus.scroll.ReadValue().y;
            if (Mathf.Abs(rad) < 0.01f) return;
            if (Mathf.Abs(rad) > 20f) rad /= 120f;   // Windows meldet 120 je Raste
            var liste = ListeUnter(maus.position.ReadValue());
            if (liste == null) return;
            liste.Anhalten();
            liste.Ziehen(-rad * 120f, 0f);
        }

        RioHandyListe ListeUnter(Vector2 pos)
        {
            if (_app == null) return null;
            _app.GetComponentsInChildren(false, _listen);
            for (int i = _listen.Count - 1; i >= 0; i--)
                if (_app.ListeErlaubt(_listen[i]) && RectTransformUtility.RectangleContainsScreenPoint(_listen[i].Rt, pos, null))
                    return _listen[i];
            return null;
        }

        RioHandyListe ErsteListe()
        {
            if (_app == null) return null;
            _app.GetComponentsInChildren(false, _listen);
            return _listen.Count > 0 ? _listen[_listen.Count - 1] : null;
        }

        /// <summary>
        /// Der Knopf unter dem Finger: erst genau getroffen, sonst der
        /// naechste, dessen auf Touch-Mindestgroesse vergroesserte Flaeche
        /// trifft. In Listen zaehlt nur, was im Fenster zu sehen ist.
        /// </summary>
        RioHandyKnopf Treffer(Vector2 pos)
        {
            Knoepfe();
            RioHandyKnopf nah = null;
            float nahAbstand = float.MaxValue;
            for (int i = _knoepfe.Count - 1; i >= 0; i--)
            {
                var k = _knoepfe[i];
                if (k == null || !k.isActiveAndEnabled) continue;
                var liste = k.GetComponentInParent<RioHandyListe>();
                if (liste != null && !RectTransformUtility.RectangleContainsScreenPoint(liste.Rt, pos, null)) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(k.Rt, pos, null)) return k;
                if (!RioUi.Trifft(k.Rt, pos)) continue;
                k.Rt.GetWorldCorners(Ecken);
                float d = (((Vector2)Ecken[0] + (Vector2)Ecken[2]) * 0.5f - pos).sqrMagnitude;
                if (d < nahAbstand)
                {
                    nahAbstand = d;
                    nah = k;
                }
            }
            return nah;
        }

        /// <summary>Wie ein Tippen: kurz kleiner, Klick, Ruck.</summary>
        public void Druecken(RioHandyKnopf k)
        {
            if (k == null) return;
            var glanz = k.transform.Find("Glanz");
            RioUiAnim.Tippen(k.Rt, glanz != null ? glanz.GetComponent<Image>() : null);
            Klick(0.7f);
            RioHaptik.Kurz(10);
            k.Druecken();
        }
    }
}
