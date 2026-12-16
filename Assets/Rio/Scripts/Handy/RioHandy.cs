using System;
using System.Collections.Generic;
using Rio.Figur;
using Rio.Kampf;
using Rio.Player;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Das Ingame-Handy: faehrt unten rechts ins Bild, das Spiel laeuft
    /// weiter. Mit offenem Handy kann man gehen, aber nicht schiessen,
    /// zielen, sprinten, springen oder die Haltung wechseln.
    ///
    /// Aufbau:
    /// - Dieses Objekt legt sich beim Laden der Szene selbst an und bleibt
    ///   (DontDestroyOnLoad). Es hat zwei Leinwaende: das Handy selbst
    ///   (nur aktiv, solange es offen ist oder faehrt) und ein kleines HUD
    ///   (Handy-Knopf, Benachrichtigung, Wegpunkt), RioHandy.HUD.cs.
    /// - Der Bildschirm zeigt Seiten: den Homescreen (RioHandyHeim), je App
    ///   ein Prefab aus Resources/RioHandyMittel, den Anruf. Eine App wird
    ///   beim ersten Oeffnen angelegt und behalten. Wechsel blenden weich.
    /// - Bedienung (RioHandy.Eingabe.cs): Finger und Maus pruefen selbst,
    ///   welcher RioHandyKnopf getroffen ist; Pad und Pfeiltasten fuehren
    ///   einen Fokus. Kein EventSystem noetig.
    /// - Nachrichten und Anrufe kommen nur ueber RioHandyEreignisse.
    ///
    /// Waehrend es offen ist, setzt es RioKampfEingabe.Gesperrt,
    /// BlockCharacterController.NurGehen und ThirdPersonCamera.BlickGesperrt.
    /// Zurueckgenommen wird erst, wenn es ganz zu ist und die Tasten, mit
    /// denen man es bedient hat, losgelassen sind - sonst springt die Figur
    /// mit dem A, mit dem man gerade die letzte App bestaetigt hat.
    /// </summary>
    [DefaultExecutionOrder(-95)]
    public partial class RioHandy : MonoBehaviour
    {
        public const float OeffnenDauer = 0.25f, SchliessenDauer = 0.2f, SeitenDauer = 0.18f;
        public static readonly Vector2 Groesse = new Vector2(400f, 830f);
        static readonly Vector2 Abstand = new Vector2(40f, 22f);
        const float SchirmRand = 12f, StatusHoehe = 50f, NaviHoehe = 70f;

        /// <summary>Eckradius des Gehaeuses; Blende und Display liegen konzentrisch darin.</summary>
        const float GehaeuseRadius = 56f;

        /// <summary>Wo die dunkelgruene Blende beginnt (vom Aussenrand); sie reicht 1 Einheit ueber das Display.</summary>
        const float BlendeAussen = 6f;

        /// <summary>
        /// Bezug der Handy-Leinwand. Kleiner als 1920 × 1080, damit das Handy
        /// groesser erscheint: bei 1080 Bildpunkten Hoehe gut 1000 hoch, auf
        /// dem Telefon also fast so hoch wie der Bildschirm.
        /// </summary>
        static readonly Vector2 HandyBezug = new Vector2(1600f, 900f);

        // ------------------------------------------------ fuer die anderen

        public static RioHandy Da { get; private set; }

        /// <summary>Offen (oder gerade beim Aufgehen).</summary>
        public static bool IstOffen => Da != null && Da._offen;

        /// <summary>Handy geht auf (true) oder zu (false).</summary>
        public static event Action<bool> OffenGeaendert;

        public RioHandyMittel Mittel { get; private set; }
        public RioHandyBau Bau { get; private set; }

        /// <summary>Der Bildschirm des Handys.</summary>
        public RectTransform Schirm { get; private set; }

        public RioHandyApp Vorn => _vorn;

        /// <summary>Die Figur mit dem Handy in der Hand (null: keine Figur mit Ebene „Handy").</summary>
        public RioHandyInHand InHand => _inHand;
        public RioHandyKnopf Fokus => _fokus;

        /// <summary>Bedient mit Pad oder Tasten: der Fokusrahmen ist zu sehen.</summary>
        public bool FokusSichtbar => _fokusSichtbar;

        // ------------------------------------------------ Zustand

        GameObject _ui;
        Canvas _leinwand;
        RectTransform _sicher, _halter, _seiten;
        CanvasGroup _appGrund;
        RawImage _grund, _grundUnscharf;
        Image _blitz, _dunkel;
        int _einstellungenStand = -1;
        RectTransform _fokusRahmen;
        Text _statusZeit, _statusAkku;
        RioHandyKnopf[] _navi;

        RioHandyHeim _heim;
        RioHandyApp[] _apps;
        RioHandyAnruf _anruf;
        readonly List<RioHandyApp> _seitenListe = new List<RioHandyApp>();
        RioHandyApp _vorn, _vorAnruf, _nachSchliessen;
        bool _rueckwaerts, _durchAnruf;

        bool _offen;
        float _auf, _appGrundWert, _wisch, _blitzWert;
        int _minute = -1;
        RioHandyKnopf _pop;
        float _popZeit = 1f;

        AudioSource _ton, _schleife, _stimme;

        struct Spaeteres
        {
            public float zeit;
            public Action tun;
        }

        readonly List<Spaeteres> _spaeter = new List<Spaeteres>();

        bool _gesperrt, _warGefangen, _kamLock;
        ThirdPersonCamera _kam;

        Component _spieler;
        float _spielerSuche;
        RioHandyInHand _inHand;
        int _testNachricht, _testAnruf;

        // ------------------------------------------------ Anlegen

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Da = null;
            OffenGeaendert = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (Da != null) return;
            var go = new GameObject("RioHandy");
            DontDestroyOnLoad(go);
            go.AddComponent<RioHandy>();
        }

        void Awake()
        {
            if (Da != null && Da != this)
            {
                Destroy(gameObject);
                return;
            }
            Da = this;
            Mittel = RioHandyMittel.Da;
            Bau = new RioHandyBau(Mittel);

            _ton = Quelle(false);
            _schleife = Quelle(true);
            _stimme = Quelle(false);

            OberflaecheBauen();
            HudBauen();
            VollbildAnlegen();

            RioHandyEreignisse.NachrichtEingegangen += BeiNachricht;
            RioHandyEreignisse.AnrufEingehend += BeiAnruf;
            if (RioDev.Erlaubt) DevKnoepfe();
        }

        void OnDestroy()
        {
            if (Da != this) return;
            RioHandyEreignisse.NachrichtEingegangen -= BeiNachricht;
            RioHandyEreignisse.AnrufEingehend -= BeiAnruf;
            SperreAus();
            Da = null;
        }

        AudioSource Quelle(bool schleife)
        {
            var q = gameObject.AddComponent<AudioSource>();
            q.playOnAwake = false;
            q.loop = schleife;
            q.spatialBlend = 0f;
            q.volume = schleife ? 0.8f : 1f;
            return q;
        }

        void OberflaecheBauen()
        {
            var m = Mittel;
            _ui = new GameObject("RioHandyUI", typeof(RectTransform)) { layer = 5 };
            _ui.transform.SetParent(transform, false);
            _leinwand = _ui.AddComponent<Canvas>();
            _leinwand.renderMode = RenderMode.ScreenSpaceOverlay;
            _leinwand.sortingOrder = 160;
            // Expand: die Leinwand ist nie kleiner als HandyBezug, das Handy passt immer ganz hinein
            Skalieren(_ui.AddComponent<CanvasScaler>(), CanvasScaler.ScreenMatchMode.Expand, HandyBezug);

            _sicher = Bau.Kind("SicherBereich", _ui.transform);
            RioHandyBau.Fuellen(_sicher);

            _halter = Bau.Kind("Handy", _sicher);
            RioHandyBau.Setzen(_halter, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-Abstand.x, Abstand.y), Groesse);

            // Rahmen: braunes Gehaeuse mit heller Holzkante aussen, darin eine
            // dunkelgruene Blende, darin das Display. Alle Ecken haben denselben
            // Mittelpunkt (Radius + Abstand zum Rand = GehaeuseRadius), so ist
            // der Rahmen ringsum gleich breit.
            var schatten = Bau.Bild("Schatten", _halter, m.schatten, RioHandyFarben.A(Color.black, 0.6f));
            RioHandyBau.Fuellen(schatten.rectTransform, -34f, -24f, -34f, -44f);
            // Seitentasten, nur Deko (unter dem Gehaeuse, ragen rechts heraus)
            var t1 = Bau.Rund("Taste", _halter, RioHandyFarben.Holz, 3f);
            RioHandyBau.Setzen(t1.rectTransform, new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(-3f, -170f),
                               new Vector2(7f, 74f));
            var t2 = Bau.Rund("Taste", _halter, RioHandyFarben.Holz, 3f);
            RioHandyBau.Setzen(t2.rectTransform, new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(-3f, -262f),
                               new Vector2(7f, 44f));
            var gehaeuse = Bau.Rund("Gehaeuse", _halter, RioHandyFarben.Erdbraun, GehaeuseRadius);
            RioHandyBau.Fuellen(gehaeuse.rectTransform);
            var innen = Bau.Rund("Blendengrund", _halter, RioHandyFarben.Nachtgruen, GehaeuseRadius - BlendeAussen);
            RioHandyBau.Fuellen(innen.rectTransform, BlendeAussen, BlendeAussen, BlendeAussen, BlendeAussen);

            var schirm = Bau.Rund("Schirm", _halter, Color.white, GehaeuseRadius - SchirmRand);
            schirm.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Schirm = schirm.rectTransform;
            RioHandyBau.Fuellen(Schirm, SchirmRand, SchirmRand, SchirmRand, SchirmRand);
            RioHandyGlas.Schirm = Schirm;

            // Ueber dem Display: Blende (deckt den harten, treppigen Rand der
            // Maske mit einer weichen Kante ab) und die Holzkante
            if (m.blende != null)
                Bau.Ring("Blende", _halter, m.blende, RioHandyVorlagen.BlendeRadius, RioHandyFarben.Nachtgruen,
                         GehaeuseRadius - BlendeAussen, BlendeAussen);
            if (m.kante != null)
                Bau.Ring("Kante", _halter, m.kante, RioHandyVorlagen.KanteRadius, RioHandyFarben.A(RioHandyFarben.Holz, 0.95f),
                         GehaeuseRadius, 0f);

            var grund = Bau.Roh("Hintergrund", Schirm, m.Hintergrund(0, false), Color.white);
            RioHandyBau.Fuellen(grund.rectTransform);
            _grund = grund;

            // Hinter den Apps: der Hintergrund weichgezeichnet und abgedunkelt
            var appGrund = Bau.Kind("AppHintergrund", Schirm);
            RioHandyBau.Fuellen(appGrund);
            _appGrund = appGrund.gameObject.AddComponent<CanvasGroup>();
            var unscharf = Bau.Roh("Unscharf", appGrund, m.Hintergrund(0, true), Color.white);
            RioHandyBau.Fuellen(unscharf.rectTransform);
            _grundUnscharf = unscharf;
            var tint = Bau.Bild("Schleier", appGrund, null, RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.55f));
            RioHandyBau.Fuellen(tint.rectTransform);
            _appGrund.alpha = 0f;
            appGrund.gameObject.SetActive(false);

            _seiten = Bau.Kind("Seiten", Schirm);
            RioHandyBau.Fuellen(_seiten, 0f, StatusHoehe, 0f, NaviHoehe);

            StatusleisteBauen();
            NaviBauen();

            // Helligkeit des Handys (Einstellungen): dunkelt nur den Bildschirm ab
            _dunkel = Bau.Bild("Helligkeit", Schirm, null, RioHandyFarben.A(Color.black, 0f));
            RioHandyBau.Fuellen(_dunkel.rectTransform);
            _dunkel.gameObject.SetActive(false);

            _blitz = Bau.Bild("Blitz", Schirm, null, RioHandyFarben.A(Color.white, 0f));
            RioHandyBau.Fuellen(_blitz.rectTransform);
            _blitz.gameObject.SetActive(false);

            var rahmen = Bau.Bild("Fokus", Schirm, m.rundRand, RioHandyFarben.SandHell);
            rahmen.pixelsPerUnitMultiplier = RioHandyVorlagen.RandRadius / 18f;
            _fokusRahmen = rahmen.rectTransform;
            RioHandyBau.Setzen(_fokusRahmen, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
            rahmen.gameObject.SetActive(false);

            _heim = RioHandyHeim.Bauen(Bau, m);
            SeiteAnmelden(_heim);
            _apps = new RioHandyApp[m.apps.Length];
            SeiteZeigen(_heim, true);

            _ui.SetActive(false);
        }

        static void Skalieren(CanvasScaler s, CanvasScaler.ScreenMatchMode art, Vector2 bezug)
        {
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = bezug;
            s.screenMatchMode = art;
            s.referencePixelsPerUnit = 100f;
        }

        void StatusleisteBauen()
        {
            var leiste = Bau.Kind("Status", Schirm);
            RioHandyBau.Oben(leiste, 0f, StatusHoehe);
            _statusZeit = Bau.Schrift("Zeit", leiste, 22, FontStyle.Bold, TextAnchor.MiddleLeft, RioHandyFarben.SandHell);
            RioHandyBau.Fuellen(_statusZeit.rectTransform, 32f, 6f, 0f, 0f);
            var loch = Bau.Kreis("Kamera", leiste, Color.black, 16f);
            RioHandyBau.Setzen(loch.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -26f),
                               new Vector2(16f, 16f));
            var akku = Bau.Symbol("Akku", leiste, "Akku", RioHandyFarben.SandHell, 34f);
            RioHandyBau.Setzen(akku.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, -3f),
                               new Vector2(34f, 34f));
            _statusAkku = Bau.Schrift("Prozent", leiste, 20, FontStyle.Bold, TextAnchor.MiddleRight, RioHandyFarben.SandHell);
            RioHandyBau.Setzen(_statusAkku.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-58f, -3f),
                               new Vector2(64f, 28f));
            var netz = Bau.Symbol("Netz", leiste, "Netz", RioHandyFarben.SandHell, 24f);
            RioHandyBau.Setzen(netz.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-126f, -3f),
                               new Vector2(24f, 24f));
        }

        void NaviBauen()
        {
            var leiste = Bau.Kind("Navi", Schirm);
            RioHandyBau.Unten(leiste, 0f, NaviHoehe);
            string[] symbole = { "Zurueck", "Home", "Zu" };
            Action[] tun = { Zurueck, Heim, Schliessen };
            _navi = new RioHandyKnopf[3];
            for (int i = 0; i < 3; i++)
            {
                var k = Bau.Knopf(symbole[i], leiste, new Vector2(84f, 54f), RioHandyFarben.A(RioHandyFarben.SandHell, 0f), null,
                                  symbole[i], RioHandyFarben.A(RioHandyFarben.SandHell, 0.85f), 22, 27f);
                RioHandyBau.Setzen(k.Rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 120f, 4f),
                                   new Vector2(84f, 54f));
                k.fokussierbar = false;
                var a = tun[i];
                k.Gedrueckt += a;
                _navi[i] = k;
            }
        }

        // ------------------------------------------------ Seiten

        void SeiteAnmelden(RioHandyApp seite)
        {
            seite.transform.SetParent(_seiten, false);
            seite.gameObject.SetActive(true);
            seite.Anmelden(this);
            seite.Sichtbar = 0f;
            seite.Gruppe.alpha = 0f;
            seite.gameObject.SetActive(false);
            _seitenListe.Add(seite);
        }

        void SeiteZeigen(RioHandyApp neu, bool sofort = false)
        {
            if (neu == null || neu == _vorn) return;
            // Neue Seite im Handy (z. B. ein Anruf): eine Vollbild-App macht ihr Platz
            if (RioVollbild.IstOffen && _vollbild != null) _vollbild.Schliessen(false);
            sofort |= _auf <= 0f;
            var alt = _vorn;
            if (alt != null)
            {
                alt.Vorn = false;
                if (_offen) alt.Verbergen();
                if (sofort)
                {
                    alt.Sichtbar = 0f;
                    SeiteSetzen(alt);
                }
            }
            _vorn = neu;
            neu.Vorn = true;
            neu.gameObject.SetActive(true);
            neu.transform.SetAsLastSibling();
            // Gleich aktiv lassen, damit Knoepfe und Fokus schon in diesem Bild stimmen
            neu.Sichtbar = sofort ? 1f : Mathf.Max(neu.Sichtbar, 0.001f);
            SeiteSetzen(neu);
            if (_offen) neu.Zeigen();
            _fokus = null;
            FokusPruefen();
        }

        void SeitenBewegen(float dt)
        {
            for (int i = 0; i < _seitenListe.Count; i++)
            {
                var p = _seitenListe[i];
                float ziel = p.Vorn ? 1f : 0f;
                if (p.Sichtbar == ziel) continue;
                p.Sichtbar = Mathf.MoveTowards(p.Sichtbar, ziel, dt / SeitenDauer);
                SeiteSetzen(p);
            }

            float grund = _vorn != null && _vorn != _heim ? 1f : 0f;
            if (_appGrundWert != grund)
            {
                _appGrundWert = Mathf.MoveTowards(_appGrundWert, grund, dt / SeitenDauer);
                _appGrund.alpha = Weich(_appGrundWert);
                bool an = _appGrundWert > 0f;
                if (_appGrund.gameObject.activeSelf != an) _appGrund.gameObject.SetActive(an);
            }
        }

        void SeiteSetzen(RioHandyApp p)
        {
            float e = Weich(p.Sichtbar);
            p.Gruppe.alpha = e;
            float von = p.Vorn ? (_rueckwaerts ? 1.04f : 0.94f) : (_rueckwaerts ? 0.94f : 1.04f);
            float s = Mathf.LerpUnclamped(von, 1f, e);
            p.Rt.localScale = new Vector3(s, s, 1f);
            bool an = p.Sichtbar > 0f;
            if (p.gameObject.activeSelf != an) p.gameObject.SetActive(an);
        }

        static float Weich(float t) => t * t * (3f - 2f * t);

        RioHandyApp AppHolen(int i)
        {
            if (i < 0 || i >= _apps.Length) return null;
            if (Mittel.apps[i].vollbild != null) return null;
            if (_apps[i] != null) return _apps[i];
            var e = Mittel.apps[i];
            RioHandyApp app = e.prefab != null ? Instantiate(e.prefab) : RioHandyVorlagen.AppBauen(e.name, Bau);
            if (app == null)
            {
                Debug.LogWarning("[Rio] Handy: App \"" + e.name + "\" hat kein Prefab.");
                return null;
            }
            app.name = "App_" + e.name;
            if (string.IsNullOrEmpty(app.titel)) app.titel = e.name;
            SeiteAnmelden(app);
            _apps[i] = app;
            return app;
        }

        /// <summary>Die erste App dieser Art (legt sie bei Bedarf an).</summary>
        public T App<T>() where T : RioHandyApp
        {
            for (int i = 0; i < _apps.Length; i++)
                if (_apps[i] is T t) return t;
            for (int i = 0; i < _apps.Length; i++)
                if (_apps[i] == null && Mittel.apps[i].prefab is T) return AppHolen(i) as T;
            for (int i = 0; i < _apps.Length; i++)
                if (_apps[i] == null && Mittel.apps[i].prefab == null && AppHolen(i) is T t) return t;
            return null;
        }

        RioHandyAnruf AnrufSeite()
        {
            if (_anruf != null) return _anruf;
            var vorlage = Mittel.anruf as RioHandyAnruf;
            _anruf = vorlage != null ? Instantiate(vorlage) : (RioHandyAnruf)RioHandyAnruf.Bauen(Bau);
            _anruf.name = "Anruf";
            SeiteAnmelden(_anruf);
            return _anruf;
        }

        bool AnrufLaeuft => _anruf != null && _anruf.Aktiv;

        // ------------------------------------------------ Oeffnen, Schliessen, Navigation

        public void Oeffnen()
        {
            if (_offen) return;
            _offen = true;
            _ui.SetActive(true);
            SperreAn();
            _wisch = 0f;
            _minute = -1;
            Klang(Mittel.oeffnen, 0.8f);
            RioHaptik.Kurz(12);
            if (_vorn == null) SeiteZeigen(_heim, true);
            else _vorn.Zeigen();
            FokusPruefen();
            OffenGeaendert?.Invoke(true);
        }

        public void Schliessen()
        {
            if (!_offen) return;
            if (_anruf != null && _anruf.Lage != RioHandyAnruf.Zustand.Frei)
            {
                _anruf.Abbrechen();
                _nachSchliessen = _vorAnruf != null ? _vorAnruf : _heim;
                _vorAnruf = null;
                _durchAnruf = false;
            }
            _offen = false;
            ZeigerAbbrechen();
            // Eine Vollbild-App geht mit zu (nach _offen = false: sie ruft dann nicht zurueck)
            if (_vollbild != null) _vollbild.Schliessen(true);
            if (_vorn != null) _vorn.Verbergen();
            Klang(Mittel.schliessen, 0.8f);
            RioHaptik.Kurz(8);
            OffenGeaendert?.Invoke(false);
        }

        public void Umschalten()
        {
            if (_offen) Schliessen();
            else Oeffnen();
        }

        /// <summary>Zurueck: erst die App (Unterseite), dann zum Homescreen, dann zu.</summary>
        public void Zurueck()
        {
            if (_vorn != null && _vorn.Zurueck()) return;
            if (_vorn != null && _vorn != _heim)
            {
                Heim();
                return;
            }
            Schliessen();
        }

        public void Heim()
        {
            if (AnrufLaeuft)
            {
                _anruf.Zurueck();
                return;
            }
            if (_vorn == _heim) return;
            var war = _vorn;
            _rueckwaerts = true;
            SeiteZeigen(_heim);
            // Fokus auf das Symbol der App, aus der man kommt
            for (int i = 0; i < _apps.Length && i < _heim.apps.Length; i++)
                if (_apps[i] == war) FokusAuf(_heim.apps[i]);
        }

        public void AppOeffnen(int i)
        {
            if (AnrufLaeuft) return;
            if (i >= 0 && i < Mittel.apps.Length && Mittel.apps[i].vollbild != null)
            {
                VollbildOeffnen(Mittel.apps[i].vollbild, Mittel.apps[i].adresse);
                return;
            }
            var app = AppHolen(i);
            if (app == null) return;
            if (!_offen) Oeffnen();
            _rueckwaerts = false;
            SeiteZeigen(app);
        }

        /// <summary>Handy auf, Nachrichten, der Chat mit diesem Kontakt.</summary>
        public void ChatOeffnen(RioKontakt k)
        {
            if (AnrufLaeuft) return;
            var app = App<RioAppNachrichten>();
            if (app == null) return;
            if (!_offen) Oeffnen();
            _rueckwaerts = false;
            SeiteZeigen(app);
            app.ChatOeffnen(k);
        }

        // ------------------------------------------------ Anrufe

        /// <summary>Selbst anrufen (Kontakte-App).</summary>
        public void Anrufen(RioKontakt k)
        {
            if (k == null) return;
            var a = AnrufSeite();
            if (a.Aktiv) return;
            if (_vorn != a) _vorAnruf = _vorn;
            _durchAnruf = false;
            if (!_offen) Oeffnen();
            a.Waehlen(k);
            _rueckwaerts = false;
            SeiteZeigen(a);
        }

        void BeiAnruf(RioKontakt k, RioDialog d)
        {
            var a = AnrufSeite();
            if (a.Lage != RioHandyAnruf.Zustand.Frei)
            {
                // Besetzt
                RioHandyEreignisse.BeendetMelden(k, true);
                return;
            }
            if (_vorn != a) _vorAnruf = _vorn;
            _durchAnruf = !_offen;
            if (!_offen)
            {
                _fokusSichtbar = RioKampfEingabe.Geraet == RioEingabeGeraet.Pad;
                Oeffnen();
            }
            a.Eingehend(k, d);
            _rueckwaerts = false;
            SeiteZeigen(a);
        }

        /// <summary>Vom Anruf-Bildschirm, wenn er fertig ist.</summary>
        public void AnrufVorbei()
        {
            var ziel = _vorAnruf != null ? _vorAnruf : _heim;
            _vorAnruf = null;
            if (_durchAnruf && _offen)
            {
                // Hat der Anruf das Handy geoeffnet, macht er es auch zu
                _durchAnruf = false;
                Schliessen();
                _nachSchliessen = ziel;
                return;
            }
            _durchAnruf = false;
            if (_vorn == _anruf)
            {
                _rueckwaerts = true;
                SeiteZeigen(ziel);
            }
        }

        // ------------------------------------------------ Hilfen fuer die Apps

        public void Klang(AudioClip c, float laut = 1f)
        {
            if (c != null && _ton != null) _ton.PlayOneShot(c, laut);
        }

        /// <summary>Ton in Schleife (Klingeln, Waehlen); null: aus.</summary>
        public void Schleife(AudioClip c)
        {
            if (_schleife == null) return;
            if (c == null)
            {
                _schleife.Stop();
                _schleife.clip = null;
                return;
            }
            if (_schleife.clip == c && _schleife.isPlaying) return;
            _schleife.clip = c;
            _schleife.Play();
        }

        /// <summary>Gesprochene Zeile im Anruf; null: Stille.</summary>
        public void Sprechen(AudioClip c)
        {
            if (_stimme == null) return;
            _stimme.Stop();
            if (c == null) return;
            _stimme.clip = c;
            _stimme.Play();
        }

        /// <summary>Weisser Blitz ueber den Bildschirm (Kamera).</summary>
        public void Blitz()
        {
            _blitzWert = 1f;
            _blitz.gameObject.SetActive(true);
        }

        /// <summary>Etwas spaeter tun (Antworten im Chat). Laeuft auch bei zugeklapptem Handy.</summary>
        public void Spaeter(float sekunden, Action tun)
        {
            if (tun != null) _spaeter.Add(new Spaeteres { zeit = Time.unscaledTime + sekunden, tun = tun });
        }

        /// <summary>Die Spielfigur (RioFigurWaffenwahl), sonst der Charakter-Controller.</summary>
        public Component Spieler
        {
            get
            {
                if (_spieler == null && Time.unscaledTime >= _spielerSuche)
                {
                    _spielerSuche = Time.unscaledTime + 1f;
                    _spieler = RioKampfStatus.Spieler as Component;
                    if (_spieler == null) _spieler = FindAnyObjectByType<BlockCharacterController>();
                }
                return _spieler;
            }
        }

        // ------------------------------------------------ Bild fuer Bild

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            SicherBereiche();
            EinstellungenAnwenden();
            DebugTasten();
            Eingabe();

            // Auf- und Zufahren
            float ziel = _offen ? 1f : 0f;
            if (_auf != ziel)
            {
                _auf = Mathf.MoveTowards(_auf, ziel, dt / (_offen ? OeffnenDauer : SchliessenDauer));
                if (_auf <= 0f) Zugeklappt();
            }
            if (_zeiger == KeinZeiger) _wisch = Mathf.Lerp(_wisch, 0f, 1f - Mathf.Exp(-dt * 16f));
            if (_ui.activeSelf)
            {
                Einpassen();
                float e = 1f - Mathf.Pow(1f - _auf, 3f);
                var weg = new Vector2(Groesse.x * 0.55f, -Groesse.y - 70f);
                _halter.anchoredPosition = new Vector2(-Abstand.x, Abstand.y) + Vector2.LerpUnclamped(weg, Vector2.zero, e)
                                         + new Vector2(0f, _wisch * 0.7f);
                _halter.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(-9f, 0f, e));

                // Vollbild-App offen: der Handy-Rahmen blendet aus
                float rahmen = _vollbild != null ? _vollbild.RahmenAlpha : 1f;
                if (_halterGruppe != null && !Mathf.Approximately(_halterGruppe.alpha, rahmen)) _halterGruppe.alpha = rahmen;

                SeitenBewegen(dt);
                Statusleiste();
                if (_vorn != null && _vorn.gameObject.activeInHierarchy) _vorn.Jedesbild();
                Druckwelle(dt);
                if (_blitzWert > 0f)
                {
                    _blitzWert = Mathf.MoveTowards(_blitzWert, 0f, dt / 0.35f);
                    _blitz.color = RioHandyFarben.A(Color.white, _blitzWert * 0.9f);
                    if (_blitzWert <= 0f) _blitz.gameObject.SetActive(false);
                }
            }

            SpaeteresTun();
            SperreLoesen();
            HudJedesbild(dt);
            InHandSuchen();
            RioHaptik.Weiter();
        }

        /// <summary>
        /// Das Handy passt immer ganz in den sicheren Bereich (Aussparungen,
        /// Gestenleiste, sehr breite oder fast quadratische Bildschirme):
        /// fehlt Platz, wird es kleiner, nie groesser.
        /// </summary>
        void Einpassen()
        {
            var r = _sicher.rect;
            if (r.width < 1f || r.height < 1f) return;
            float s = Mathf.Min(1f, (r.height - Abstand.y - 8f) / Groesse.y, (r.width - Abstand.x - 8f) / Groesse.x);
            s = Mathf.Max(0.5f, s);
            if (Mathf.Abs(_halter.localScale.x - s) > 0.001f) _halter.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>Hintergrund und Helligkeit aus den Handy-Einstellungen, nur wenn sie sich geaendert haben.</summary>
        void EinstellungenAnwenden()
        {
            if (RioHandyEinstellungen.Stand == _einstellungenStand) return;
            _einstellungenStand = RioHandyEinstellungen.Stand;
            int h = Mathf.Clamp(RioHandyEinstellungen.Hintergrund, 0, Mittel.HintergrundAnzahl - 1);
            if (_grund != null) _grund.texture = Mittel.Hintergrund(h, false);
            var unscharf = Mittel.Hintergrund(h, true);
            if (_grundUnscharf != null) _grundUnscharf.texture = unscharf;
            RioHandyGlas.Bild = unscharf;
            float dunkel = (1f - RioHandyEinstellungen.Helligkeit) * 0.85f;
            _dunkel.color = RioHandyFarben.A(Color.black, dunkel);
            if (_dunkel.gameObject.activeSelf != dunkel > 0.001f) _dunkel.gameObject.SetActive(dunkel > 0.001f);
        }

        /// <summary>Der gewaehlte Klingelton (Einstellungen).</summary>
        public AudioClip Klingelton => Mittel.Klingelton(RioHandyEinstellungen.Klingelton);

        /// <summary>Einen Ton zur Probe spielen (Einstellungen); null: aus. Teilt sich die Quelle mit der Stimme im Anruf.</summary>
        public void Vorhoeren(AudioClip c) => Sprechen(c);

        void Zugeklappt()
        {
            _ui.SetActive(false);
            if (_nachSchliessen != null)
            {
                SeiteZeigen(_nachSchliessen, true);
                _nachSchliessen = null;
            }
        }

        void Statusleiste()
        {
            int min = RioUhr.Minute;
            if (min == _minute) return;
            _minute = min;
            _statusZeit.text = RioUhr.Text(min);
            // Akku: Deko, sinkt langsam mit der Spielzeit
            int seit = RioUhr.Tag * 1440 + min - 9 * 60;
            _statusAkku.text = RioHandyTexte.Prozent(Mathf.Clamp(87 - seit / 12, 9, 87));
        }

        void Druckwelle(float dt)
        {
            if (_popZeit >= 1f || _pop == null) return;
            _popZeit = Mathf.Min(1f, _popZeit + dt / 0.16f);
            float s = 1f - 0.07f * Mathf.Sin(Mathf.PI * _popZeit);
            _pop.transform.localScale = new Vector3(s, s, 1f);
        }

        void SpaeteresTun()
        {
            if (_spaeter.Count == 0) return;
            float jetzt = Time.unscaledTime;
            for (int i = _spaeter.Count - 1; i >= 0; i--)
            {
                if (_spaeter[i].zeit > jetzt) continue;
                var tun = _spaeter[i].tun;
                _spaeter.RemoveAt(i);
                tun();
            }
        }

        void InHandSuchen()
        {
            if (_inHand != null) return;
            var s = Spieler;
            if (s == null || !(s is RioFigurWaffenwahl)) return;
            _inHand = s.GetComponent<RioHandyInHand>();
            if (_inHand == null) _inHand = RioHandyInHand.Anhaengen(s.gameObject);
        }

        // ------------------------------------------------ Sperre

        void SperreAn()
        {
            if (_gesperrt) return;
            _gesperrt = true;
            RioKampfEingabe.Gesperrt = true;
            BlockCharacterController.NurGehen = true;
            ThirdPersonCamera.BlickGesperrt = true;
            _kam = FindAnyObjectByType<ThirdPersonCamera>();
            if (_kam != null)
            {
                _kamLock = _kam.lockCursor;
                _kam.lockCursor = false;
            }
            _warGefangen = Cursor.lockState == CursorLockMode.Locked;
        }

        void SperreAus()
        {
            if (!_gesperrt) return;
            _gesperrt = false;
            RioKampfEingabe.Gesperrt = false;
            BlockCharacterController.NurGehen = false;
            if (!RioWaffenrad.IstOffen) ThirdPersonCamera.BlickGesperrt = false;
            if (_kam != null) _kam.lockCursor = _kamLock;
            if (_warGefangen && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void SperreLoesen()
        {
            if (!_gesperrt || _offen || _auf > 0f || TastenGehalten()) return;
            SperreAus();
        }

        /// <summary>
        /// Mit offenem Handy und Maus bleibt der Zeiger frei, damit man
        /// tippen kann. Laeuft vor der Kamera (Reihenfolge -95).
        /// </summary>
        void LateUpdate()
        {
            if (_offen && UnityEngine.InputSystem.Mouse.current != null
                && RioKampfEingabe.Geraet != RioEingabeGeraet.Pad && Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            FokusRahmen();
        }

        // ------------------------------------------------ Nachrichten

        void BeiNachricht(RioNachricht n)
        {
            // Benachrichtigungen (Einstellungen): An, Lautlos (ohne Ton), Aus (nur im Chat)
            var art = RioHandyEinstellungen.Benachrichtigungen;
            if (art == RioBenachrichtigung.An)
            {
                Klang(Mittel.nachricht, 0.9f);
                RioHaptik.Stoss(70, 150);
            }
            if (_offen && _vorn is RioAppNachrichten app && app.Offen == n.kontakt)
            {
                RioHandyEreignisse.Gelesen(n.kontakt);
                return;
            }
            if (art != RioBenachrichtigung.Aus) BannerZeigen(n);
        }

        // ------------------------------------------------ Entwickler

        void DevKnoepfe()
        {
            RioDev.Knopf("Handy", "NACHRICHT", () =>
            {
                TestNachricht();
                return "Testnachricht geschickt";
            });
            RioDev.Knopf("Handy", "ANRUF", () =>
            {
                TestAnruf();
                return null;
            });
            RioDev.Knopf("Handy", "GELD +500", () =>
            {
                RioGeld.Buchen(500, "Test-Überweisung");
                return "+500 R$ aufs Konto";
            });
            if (!RioDev.Hinweis.Contains("F2")) RioDev.Hinweis += "   ·   F2 Nachricht, F3 Anruf";
        }

        void DebugTasten()
        {
            if (!RioDev.Erlaubt) return;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.f2Key.wasPressedThisFrame) TestNachricht();
            if (kb.f3Key.wasPressedThisFrame) TestAnruf();
        }

        /// <summary>Eine der Testnachrichten, reihum.</summary>
        public void TestNachricht()
        {
            var k = Mittel.kontakte;
            if (k == null || k.Length == 0) return;
            var t = RioHandyVorlagen.TestNachrichten[_testNachricht++ % RioHandyVorlagen.TestNachrichten.Length];
            RioHandyEreignisse.Nachricht(k[t.kontakt % k.Length], t.text);
        }

        /// <summary>Ein Kontakt ruft an, reihum.</summary>
        public void TestAnruf()
        {
            var k = Mittel.kontakte;
            if (k == null || k.Length == 0) return;
            RioHandyEreignisse.Anruf(k[_testAnruf++ % k.Length]);
        }
    }
}
