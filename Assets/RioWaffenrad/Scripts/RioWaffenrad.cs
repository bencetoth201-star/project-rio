using System;
using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Rio.Waffenrad
{
    /// <summary>
    /// Das Waffenrad: acht Felder im Kreis, eins je Waffenklasse.
    ///
    /// Oeffnen durch Halten: Tab auf der Tastatur, linke Schultertaste am
    /// Gamepad, der Waffenknopf auf dem Touchscreen. Gewaehlt wird mit der
    /// Richtung - Maus bewegen, rechten Stick neigen, Finger wischen -,
    /// Loslassen nimmt die Waffe. Wer nur kurz tippt, bekommt die zuletzt
    /// benutzte Waffe zurueck, ohne dass das Rad aufgeht. Mehrere Waffen
    /// einer Klasse blaettert man mit Q/E oder dem Mausrad, am Gamepad
    /// mit dem Steuerkreuz links/rechts, auf dem Touchscreen mit einem
    /// zweiten Finger auf den Pfeilen in der Mitte.
    ///
    /// Solange das Rad offen ist, laeuft die Zeit auf 0,3, und die Welt
    /// dahinter wird dunkler und unscharf.
    ///
    /// Das Rad kennt die Figur nicht. Es liest das Inventar des Spielers
    /// (<see cref="RioWaffenInventar.Spieler"/>) und ruft dort Waehlen.
    /// Wer wissen will, ob es offen ist - etwa die Kamera, die dann nicht
    /// mitdrehen soll -, hoert auf <see cref="OffenGeaendert"/>.
    ///
    /// Die ganze Oberflaeche wird hier im Code gebaut, ohne Prefab: die
    /// Felder sind eine einmal gerechnete Textur, die achtmal gedreht
    /// wird. Das Rad legt sich beim Spielstart selbst an. Kein
    /// EventSystem; welcher Finger was trifft, rechnet das Rad selbst.
    /// Nach dem Aufbau fordert es je Bild keinen Speicher mehr an - Texte
    /// werden nur neu gesetzt, wenn sich ihr Inhalt aendert.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    [DisallowMultipleComponent]
    public class RioWaffenrad : MonoBehaviour
    {
        // ------------------------------------------------ fuer die anderen

        /// <summary>Ob das Rad gerade offen ist.</summary>
        public static bool IstOffen { get; private set; }

        /// <summary>Rad geht auf (true) oder zu (false).</summary>
        public static event Action<bool> OffenGeaendert;

        /// <summary>Radius des Rads in Oberflaechenmass (1080 hoch); die Schnellleiste steht daneben.</summary>
        public static float Radius { get; private set; }

        // ------------------------------------------------ Einstellungen

        [Header("Bedienung")]
        [Tooltip("So lange halten, bis das Rad aufgeht. Wer vorher loslaesst, "
               + "hat getippt und bekommt die vorige Waffe.")]
        public float oeffnenNach = 0.18f;

        [Tooltip("Mausweg in Bildpunkten bis zum Rand des Rads.")]
        public float mausWeg = 160f;

        [Tooltip("Wischweg des Fingers, ab dem ein Feld gewaehlt ist, in Oberflaechenmass.")]
        public float fingerTotzone = 38f;

        [Tooltip("Ab dieser Neigung waehlt der Stick ein Feld.")]
        public float stickTotzone = 0.5f;

        [Header("Gefuehl")]
        [Tooltip("Auf- und Zuklappen, in Sekunden.")]
        public float klappdauer = 0.15f;

        [Tooltip("Zeit, waehrend das Rad offen ist.")]
        [Range(0.05f, 1f)] public float zeitlupe = 0.3f;

        [Tooltip("Wie weit sich das gewaehlte Feld hebt, Anteil vom Radius.")]
        public float anheben = 0.06f;

        [Tooltip("Wie dunkel die Welt dahinter wird.")]
        [Range(0f, 1f)] public float abdunkeln = 0.32f;

        [Tooltip("Unschaerfe dahinter, ueber eine Post-Processing-Ebene.")]
        public bool unschaerfe = true;

        [Header("Groesse")]
        [Tooltip("Anteil der kleineren Bildseite (im sicheren Bereich).")]
        public float radAnteil = 0.84f;

        [Tooltip("Hoechstens so gross, in Oberflaechenmass (1080 = Bildhoehe).")]
        public float radHoechstens = 900f;

        // Farbwelt Rio
        static readonly Color Dunkelgruen = Hex(0x1F3A2B);
        static readonly Color Waldgruen = Hex(0x2E5E3E);
        static readonly Color Erdbraun = Hex(0x5A3E2B);
        static readonly Color Sand = Hex(0xD8C3A0);
        static readonly Color Grau = new Color(0.62f, 0.62f, 0.6f);

        const float Bezug = 1080f;          // Oberflaeche ist fuer diese Bildhoehe gemessen
        const float InnenAnteil = 0.44f;     // Innenradius der Felder / Aussenradius
        // Winkel eines Feldes: 40 Grad bei neun Klassen (vor dem MG 45 bei acht)
        static float Feldwinkel => 360f / RioWaffenKlassen.Anzahl;
        const int TexRadius = 360;           // Aussenradius der Feldtextur in Bildpunkten
        const float TexLuecke = 9f;          // Luecke zwischen zwei Feldern, Bildpunkte der Textur
        const float TexRand = 12f;           // Platz fuer das Leuchten

        // ------------------------------------------------ Aufbau

        class Feld
        {
            public RioWaffenKlasse klasse;
            public RectTransform halter, inhalt;
            public Image flaeche, kante, icon;
            public TextMeshProUGUI name, zahl;
            public float hub;              // 0..1, wie weit gehoben
            public RioWaffenInventar.Eintrag gezeigt;
            public int gezeigtAnzahl = -1;
            public bool leer;
        }

        readonly Feld[] _felder = new Feld[RioWaffenKlassen.Anzahl];

        Canvas _canvas;
        RectTransform _wurzel, _sicher, _rad;
        CanvasGroup _radGruppe;
        Image _abdunkler;

        RectTransform _mitte, _mitteIcon, _pfeilL, _pfeilR;
        Image _mitteIconBild;
        TextMeshProUGUI _mitteName, _mitteMunition, _mitteKlasse, _pfeilLText, _pfeilRText;

        RectTransform _knopf;
        Image _knopfIcon;
        Sprite _knopfIconGezeigt;
        bool _knopfSichtbar;

        Volume _volume;
        VolumeProfile _profil;

        Sprite _sektor, _kante, _kreis, _ring;
        Vector2 _sektorPivot, _sektorGroesse;

        float _radius, _innen;              // in Oberflaechenmass
        Rect _sicherheit;
        Vector2Int _schirmGroesse;
        float _skalaGemerkt;

        // ------------------------------------------------ Zustand

        enum Quelle { Keine, Tastatur, Pad, Finger }

        Quelle _quelle;
        float _gedruecktSeit;
        bool _offen;
        int _markiert = -1;
        Vector2 _maus;

        // Finger
        double[] _beginn;
        Touchscreen _schirm;
        int _fingerPlatz = -1;
        double _fingerBeginn;
        Vector2 _fingerStart;

        // Aufklappen
        float _auf;                  // 0..1, linear
        bool _gehtAuf;
        float _zeitVorher = 1f, _fixVorher = 0.02f;
        bool _zeitGesetzt;

        // Mitte: was zuletzt gezeigt wurde
        RioWaffenInventar.Eintrag _mitteEintrag;
        int _mitteKlasseIdx = -1, _mitteMag = int.MinValue, _mitteRes = int.MinValue, _mitteStelle = -1, _mitteAnzahl = -1;

        // ------------------------------------------------ Start

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            // Fuer Play Mode ohne Domain Reload: statischer Rest vom letzten Lauf weg
            IstOffen = false;
            OffenGeaendert = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (FindAnyObjectByType<RioWaffenrad>() != null) return;
            var go = new GameObject("RioWaffenrad");
            DontDestroyOnLoad(go);
            go.AddComponent<RioWaffenrad>();
        }

        void Awake()
        {
            SpritesRechnen();
            Bauen();
            UnschaerfeBauen();
            _rad.gameObject.SetActive(false);
            _abdunkler.gameObject.SetActive(false);
            _knopf.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            if (_quelle != Quelle.Keine || _auf > 0f) Abbrechen();
        }

        void OnDestroy()
        {
            ZeitZurueck();
            if (_canvas != null) Destroy(_canvas.gameObject);
            if (_profil != null) Destroy(_profil);
        }

        // ------------------------------------------------ je Bild

        void Update()
        {
            RioHaptik.Weiter();

            var inv = RioWaffenInventar.Spieler;
            if (inv == null || inv.Aktuell == null)
            {
                if (_quelle != Quelle.Keine || _auf > 0f) Abbrechen();
                KnopfZeigen(false, null);
                return;
            }

            // Gesperrt (Handy offen): kein Rad und kein Knopf
            if (Rio.Kampf.RioKampfEingabe.Gesperrt)
            {
                if (_quelle != Quelle.Keine || _auf > 0f) Abbrechen();
                KnopfZeigen(false, null);
                return;
            }

            // Neu anordnen, wenn sich Bildschirm oder Massstab aendern. Der
            // Massstab gehoert dazu: der CanvasScaler setzt ihn erst nach
            // Awake, und mit dem vorlaeufigen 1 waere das Rad nur halb so gross.
            if (Rio.Ui.RioSafeArea.Pixel != _sicherheit || Screen.width != _schirmGroesse.x
                || Screen.height != _schirmGroesse.y || Skala() != _skalaGemerkt)
                Anordnen();

            var schirm = Touchscreen.current;
            bool finger = schirm != null && schirm.added;
            KnopfZeigen(finger, inv);

            Eingabe(inv, finger ? schirm : null);
            Animieren();
        }

        // ------------------------------------------------ Eingabe

        void Eingabe(RioWaffenInventar inv, Touchscreen schirm)
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            if (schirm != null) Finger(inv, schirm);

            if (_quelle == Quelle.Keine)
            {
                if (kb != null && kb.tabKey.wasPressedThisFrame) Beginnen(Quelle.Tastatur);
                else if (pad != null && pad.leftShoulder.wasPressedThisFrame) Beginnen(Quelle.Pad);
                return;
            }

            bool gehalten;
            switch (_quelle)
            {
                case Quelle.Tastatur: gehalten = kb != null && kb.tabKey.isPressed; break;
                case Quelle.Pad: gehalten = pad != null && pad.leftShoulder.isPressed; break;
                default: gehalten = FingerUnten(schirm); break;
            }

            if (!gehalten)
            {
                if (_offen) Bestaetigen(inv);
                else Tippen(inv);
                _quelle = Quelle.Keine;
                _fingerPlatz = -1;
                Zuklappen();
                return;
            }

            if (!_offen && Time.unscaledTime - _gedruecktSeit >= oeffnenNach)
                Aufklappen(inv);
            if (!_offen) return;

            // Richtung lesen
            Vector2 richtung = Vector2.zero;
            float noetig = 1f;
            switch (_quelle)
            {
                case Quelle.Tastatur:
                    var maus = Mouse.current;
                    if (maus != null)
                    {
                        _maus += maus.delta.ReadValue();
                        _maus = Vector2.ClampMagnitude(_maus, mausWeg);
                    }
                    richtung = _maus;
                    noetig = mausWeg * 0.3f;
                    break;
                case Quelle.Pad:
                    if (pad != null) richtung = pad.rightStick.ReadValue();
                    noetig = stickTotzone;
                    break;
                case Quelle.Finger:
                    if (schirm != null && _fingerPlatz >= 0)
                        richtung = (schirm.touches[_fingerPlatz].position.ReadValue() - _fingerStart) / Skala();
                    noetig = fingerTotzone;
                    break;
            }
            if (richtung.sqrMagnitude >= noetig * noetig)
                Markieren(inv, FeldAusRichtung(richtung), true);

            // Blaettern in der Klasse
            int blatt = 0;
            if (_quelle == Quelle.Tastatur && kb != null)
            {
                if (kb.eKey.wasPressedThisFrame) blatt = 1;
                else if (kb.qKey.wasPressedThisFrame) blatt = -1;
                var maus = Mouse.current;
                if (maus != null)
                {
                    float rad = maus.scroll.ReadValue().y;
                    if (rad < 0f) blatt = 1;
                    else if (rad > 0f) blatt = -1;
                }
            }
            else if (_quelle == Quelle.Pad && pad != null)
            {
                if (pad.dpad.right.wasPressedThisFrame) blatt = 1;
                else if (pad.dpad.left.wasPressedThisFrame) blatt = -1;
            }
            if (blatt != 0) Blaettern(inv, blatt);

            MitteZeigen(inv, false);
        }

        void Beginnen(Quelle q)
        {
            _quelle = q;
            _gedruecktSeit = Time.unscaledTime;
            _maus = Vector2.zero;
        }

        /// <summary>Kurz getippt: zur vorigen Waffe, das Rad bleibt zu.</summary>
        void Tippen(RioWaffenInventar inv)
        {
            var vorher = inv.Aktuell;
            inv.ZurVorigen();
            if (inv.Aktuell != vorher) RioHaptik.Kurz();
        }

        void Bestaetigen(RioWaffenInventar inv)
        {
            if (_markiert < 0) return;
            var e = inv.Gewaehlt((RioWaffenKlasse)_markiert);
            if (e == null) return;                      // ausgegrautes Feld: nichts aendern
            if (e != inv.Aktuell) RioHaptik.Kurz(18);
            inv.Waehlen(e);
        }

        void Blaettern(RioWaffenInventar inv, int richtung)
        {
            if (_markiert < 0) return;
            var k = (RioWaffenKlasse)_markiert;
            if (!inv.Blaettern(k, richtung)) return;
            RioHaptik.Kurz();
            FeldFuellen(_felder[_markiert], inv);
            MitteZeigen(inv, true);
        }

        void Markieren(RioWaffenInventar inv, int feld, bool ruck)
        {
            if (feld == _markiert) return;
            _markiert = feld;
            if (ruck) RioHaptik.Kurz(10);
            MitteZeigen(inv, true);
        }

        static int FeldAusRichtung(Vector2 v)
        {
            // Winkel im Uhrzeigersinn ab oben; Feld 0 liegt oben
            float grad = Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;
            int n = RioWaffenKlassen.Anzahl;
            int f = Mathf.RoundToInt(grad / (360f / n));
            return ((f % n) + n) % n;
        }

        // ------------------------------------------------ Finger

        /// <summary>
        /// Geht die Finger durch und sucht neue.
        ///
        /// Neu heisst: die Startzeit auf einem Platz hat sich seit dem
        /// letzten Bild geaendert. Das erkennt auch einen Tipp, der
        /// zwischen zwei Bildern auf- und schon wieder abgesetzt hat -
        /// ein reines Abfragen, ob der Finger unten ist, verpasst ihn.
        /// Die Startzeit, nicht die Nummer des Fingers: Android vergibt
        /// die Nummern neu, der erste Finger heisst jedes Mal 1.
        /// </summary>
        void Finger(RioWaffenInventar inv, Touchscreen schirm)
        {
            var touches = schirm.touches;
            if (schirm != _schirm || _beginn == null || _beginn.Length != touches.Count)
            {
                _schirm = schirm;
                _beginn = new double[touches.Count];
                for (int i = 0; i < touches.Count; i++) _beginn[i] = touches[i].startTime.ReadValue();
                _fingerPlatz = -1;
            }

            for (int i = 0; i < touches.Count; i++)
            {
                TouchControl t = touches[i];
                double beginn = t.startTime.ReadValue();
                if (beginn == _beginn[i]) continue;
                _beginn[i] = beginn;
                if (t.touchId.ReadValue() == 0) continue;

                Vector2 start = t.startPosition.ReadValue();
                bool unten = t.press.isPressed;

                if (_quelle == Quelle.Keine)
                {
                    if (!_knopfSichtbar || !Trifft(_knopf, 1.2f, start)) continue;
                    if (unten)
                    {
                        Beginnen(Quelle.Finger);
                        _fingerPlatz = i;
                        _fingerBeginn = beginn;
                        _fingerStart = start;
                    }
                    else
                    {
                        // Auf und ab zwischen zwei Bildern: getippt
                        Tippen(inv);
                    }
                }
                else if (_quelle == Quelle.Finger && _offen && i != _fingerPlatz)
                {
                    // Zweiter Finger auf einem Pfeil: in der Klasse blaettern
                    if (_pfeilL.gameObject.activeSelf && Trifft(_pfeilL, 1.4f, start)) Blaettern(inv, -1);
                    else if (_pfeilR.gameObject.activeSelf && Trifft(_pfeilR, 1.4f, start)) Blaettern(inv, 1);
                }
            }
        }

        bool FingerUnten(Touchscreen schirm)
        {
            if (schirm == null || _fingerPlatz < 0 || _fingerPlatz >= schirm.touches.Count) return false;
            var t = schirm.touches[_fingerPlatz];
            return t.startTime.ReadValue() == _fingerBeginn && t.press.isPressed;
        }

        bool Trifft(RectTransform rt, float zugabe, Vector2 bildpunkt)
        {
            Vector2 mitte = rt.position;
            float r = rt.rect.width * 0.5f * rt.lossyScale.x * zugabe;
            return (bildpunkt - mitte).sqrMagnitude <= r * r;
        }

        float Skala() => _canvas != null ? Mathf.Max(0.0001f, _canvas.scaleFactor) : 1f;

        // ------------------------------------------------ Auf und zu

        void Aufklappen(RioWaffenInventar inv)
        {
            _offen = true;
            _gehtAuf = true;
            _rad.gameObject.SetActive(true);
            _abdunkler.gameObject.SetActive(true);

            if (!_zeitGesetzt && Time.timeScale > 0f)
            {
                // Laeuft gerade ein Treffer-Stopp, gilt die Zeit davor
                _zeitVorher = Rio.Kampf.RioHitstop.NormaleZeit;
                _fixVorher = Time.fixedDeltaTime;
                _zeitGesetzt = true;
            }

            for (int i = 0; i < _felder.Length; i++)
            {
                _felder[i].hub = 0f;
                FeldFuellen(_felder[i], inv);
            }

            // Anfangs steht die Markierung auf der Waffe in der Hand
            _markiert = -1;
            Markieren(inv, (int)inv.Aktuell.daten.klasse, false);
            MitteZeigen(inv, true);
            RioHaptik.Kurz(8);

            IstOffen = true;
            OffenGeaendert?.Invoke(true);
        }

        void Zuklappen()
        {
            bool warOffen = _offen;
            _offen = false;
            _gehtAuf = false;
            if (warOffen)
            {
                IstOffen = false;
                OffenGeaendert?.Invoke(false);
            }
        }

        /// <summary>Sofort zu, ohne Wahl. Etwa wenn das Inventar verschwindet.</summary>
        void Abbrechen()
        {
            _quelle = Quelle.Keine;
            _fingerPlatz = -1;
            Zuklappen();
            _auf = 0f;
            if (_rad != null) _rad.gameObject.SetActive(false);
            if (_abdunkler != null) _abdunkler.gameObject.SetActive(false);
            if (_volume != null) { _volume.weight = 0f; _volume.enabled = false; }
            ZeitZurueck();
        }

        void Animieren()
        {
            if (!_gehtAuf && _auf <= 0f) return;

            float schritt = Time.unscaledDeltaTime / Mathf.Max(0.01f, klappdauer);
            _auf = Mathf.Clamp01(_auf + (_gehtAuf ? schritt : -schritt));

            // Ease-Out in beide Richtungen: schnell los, weich an
            float v = _gehtAuf ? 1f - Cube(1f - _auf) : Cube(_auf);

            _radGruppe.alpha = v;
            _rad.localScale = Vector3.one * (0.86f + 0.14f * v);
            var c = Dunkelgruen;
            c.a = abdunkeln * v;
            _abdunkler.color = c;

            if (_volume != null)
            {
                _volume.enabled = v > 0.001f;
                _volume.weight = v;
            }

            if (_zeitGesetzt)
            {
                float z = Mathf.Lerp(_zeitVorher, _zeitVorher * zeitlupe, v);
                Time.timeScale = z;
                Time.fixedDeltaTime = _fixVorher * (z / _zeitVorher);
            }

            // Gewaehltes Feld hebt sich, die anderen sinken zurueck
            float hubSchritt = Time.unscaledDeltaTime / 0.08f;
            for (int i = 0; i < _felder.Length; i++)
            {
                var f = _felder[i];
                float ziel = i != _markiert ? 0f : f.gezeigt == null ? 0.35f : 1f;
                float neu = Mathf.MoveTowards(f.hub, ziel, hubSchritt);
                if (neu == f.hub) continue;
                f.hub = neu;
                FeldFaerben(f);
            }

            if (_auf <= 0f && !_gehtAuf)
            {
                _rad.gameObject.SetActive(false);
                _abdunkler.gameObject.SetActive(false);
                if (_volume != null) _volume.enabled = false;
                ZeitZurueck();
            }
        }

        void ZeitZurueck()
        {
            if (!_zeitGesetzt) return;
            Time.timeScale = _zeitVorher;
            Time.fixedDeltaTime = _fixVorher;
            _zeitGesetzt = false;
        }

        static float Cube(float x) => x * x * x;

        // ------------------------------------------------ Anzeige

        void FeldFuellen(Feld f, RioWaffenInventar inv)
        {
            var e = inv.Gewaehlt(f.klasse);
            int n = inv.Anzahl(f.klasse);
            f.leer = e == null || e.Leer;
            if (e != f.gezeigt || n != f.gezeigtAnzahl)
            {
                f.gezeigt = e;
                f.gezeigtAnzahl = n;
                f.icon.sprite = e != null ? e.daten.icon : null;
                f.icon.enabled = f.icon.sprite != null;
                f.zahl.text = n > 1 ? (inv.Stelle(f.klasse) + 1) + "/" + n : "";
            }
            else if (n > 1)
            {
                f.zahl.text = (inv.Stelle(f.klasse) + 1) + "/" + n;
            }
            FeldFaerben(f);
        }

        void FeldFaerben(Feld f)
        {
            float h = f.hub;
            bool fehlt = f.gezeigt == null;
            Color flaeche, inhalt;
            if (fehlt)
            {
                flaeche = Dunkelgruen; flaeche.a = 0.38f;
                inhalt = Grau; inhalt.a = 0.35f;
            }
            else if (f.leer)
            {
                // Da, aber ohne Munition: ausgegraut, waehlbar
                flaeche = Color.Lerp(Dunkelgruen, Erdbraun, 0.35f); flaeche.a = 0.55f;
                inhalt = Grau; inhalt.a = 0.55f;
            }
            else
            {
                flaeche = Color.Lerp(Dunkelgruen, Waldgruen, h);
                flaeche.a = Mathf.Lerp(0.86f, 0.95f, h);
                inhalt = Color.Lerp(Sand, Color.white, h * 0.35f);
                inhalt.a = Mathf.Lerp(0.82f, 1f, h);
            }
            f.flaeche.color = flaeche;
            var k = Sand;
            k.a = h * (f.leer ? 0.35f : 0.9f);
            f.kante.color = k;
            f.kante.enabled = h > 0.01f;
            f.icon.color = inhalt;
            var t = inhalt;
            t.a *= 0.8f;
            f.name.color = t;
            f.zahl.color = t;
            f.halter.localScale = Vector3.one * (1f + anheben * h);
        }

        void MitteZeigen(RioWaffenInventar inv, bool erzwingen)
        {
            if (_markiert < 0) return;
            var k = (RioWaffenKlasse)_markiert;
            var e = inv.Gewaehlt(k);
            int mag = e != null ? e.magazin : 0;
            int res = e != null ? e.reserve : 0;
            int stelle = inv.Stelle(k), anzahl = inv.Anzahl(k);
            if (!erzwingen && e == _mitteEintrag && _markiert == _mitteKlasseIdx && mag == _mitteMag
                && res == _mitteRes && stelle == _mitteStelle && anzahl == _mitteAnzahl)
                return;
            _mitteEintrag = e;
            _mitteKlasseIdx = _markiert;
            _mitteMag = mag;
            _mitteRes = res;
            _mitteStelle = stelle;
            _mitteAnzahl = anzahl;

            string klasse = RioWaffenKlassen.Name(k);
            if (e == null)
            {
                _mitteIconBild.enabled = false;
                _mitteName.text = klasse;
                _mitteName.color = Grau;
                _mitteMunition.text = "nicht im Besitz";
                _mitteMunition.color = new Color(Grau.r, Grau.g, Grau.b, 0.8f);
                _mitteKlasse.text = "";
            }
            else
            {
                _mitteIconBild.sprite = e.daten.icon;
                _mitteIconBild.enabled = e.daten.icon != null;
                _mitteIconBild.color = e.Leer ? new Color(Grau.r, Grau.g, Grau.b, 0.6f) : Sand;
                _mitteName.text = e.daten.anzeigeName;
                _mitteName.color = Sand;
                if (!e.daten.HatMunition) _mitteMunition.text = "—";
                else if (e.Leer) _mitteMunition.text = "keine Munition";
                else _mitteMunition.text = mag + " / " + res;
                _mitteMunition.color = e.Leer ? new Color(1f, 0.55f, 0.45f, 0.95f) : new Color(1f, 1f, 1f, 0.92f);
                _mitteKlasse.text = anzahl > 1 ? klasse + "  " + (stelle + 1) + "/" + anzahl : klasse;
            }
            bool pfeile = anzahl > 1;
            _pfeilL.gameObject.SetActive(pfeile);
            _pfeilR.gameObject.SetActive(pfeile);
        }

        void KnopfZeigen(bool an, RioWaffenInventar inv)
        {
            if (an != _knopfSichtbar)
            {
                _knopfSichtbar = an;
                _knopf.gameObject.SetActive(an);
            }
            if (!an || inv == null) return;

            var icon = inv.Aktuell.daten.icon;
            if (icon != _knopfIconGezeigt)
            {
                _knopfIconGezeigt = icon;
                _knopfIcon.sprite = icon;
                _knopfIcon.enabled = icon != null;
            }
            float druck = _quelle == Quelle.Finger ? 0.92f : 1f;
            if (_knopf.localScale.x != druck) _knopf.localScale = Vector3.one * druck;
        }

        // ------------------------------------------------ Bauen

        void Bauen()
        {
            var go = new GameObject("RioWaffenradOberflaeche", typeof(RectTransform));
            go.layer = 5;
            DontDestroyOnLoad(go);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 200;
            var skal = go.AddComponent<CanvasScaler>();
            skal.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            skal.referenceResolution = new Vector2(Bezug * 16f / 9f, Bezug);
            skal.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _wurzel = (RectTransform)go.transform;

            // Abdunkeln ueber den ganzen Schirm, auch ausserhalb des sicheren Bereichs
            _abdunkler = Bild("Abdunkeln", _wurzel, null, Dunkelgruen);
            Strecken(_abdunkler.rectTransform);

            _sicher = Kind("Sicher", _wurzel);
            Strecken(_sicher);

            _rad = Kind("Rad", _sicher);
            _rad.anchorMin = _rad.anchorMax = new Vector2(0.5f, 0.5f);
            _radGruppe = _rad.gameObject.AddComponent<CanvasGroup>();
            _radGruppe.blocksRaycasts = false;
            _radGruppe.interactable = false;

            for (int i = 0; i < _felder.Length; i++) _felder[i] = FeldBauen(i);
            MitteBauen();
            KnopfBauen();
            Anordnen();
        }

        Feld FeldBauen(int i)
        {
            var f = new Feld { klasse = (RioWaffenKlasse)i };
            f.halter = Kind("Feld_" + RioWaffenKlassen.Name(f.klasse), _rad);
            f.halter.anchorMin = f.halter.anchorMax = new Vector2(0.5f, 0.5f);
            f.halter.pivot = _sektorPivot;
            f.halter.localRotation = Quaternion.Euler(0f, 0f, -Feldwinkel * i);

            f.kante = Bild("Leuchten", f.halter, _kante, Sand);
            Strecken(f.kante.rectTransform);
            f.flaeche = Bild("Flaeche", f.halter, _sektor, Dunkelgruen);
            Strecken(f.flaeche.rectTransform);

            // Inhalt steht aufrecht, egal wie das Feld gedreht ist
            f.inhalt = Kind("Inhalt", f.halter);
            f.inhalt.anchorMin = f.inhalt.anchorMax = _sektorPivot;
            f.inhalt.localRotation = Quaternion.Euler(0f, 0f, Feldwinkel * i);

            f.icon = Bild("Icon", f.inhalt, null, Sand);
            f.icon.preserveAspect = true;
            f.name = Schrift("Name", f.inhalt, RioWaffenKlassen.Name(f.klasse), FontStyle.Bold);
            f.zahl = Schrift("Zahl", f.inhalt, "", FontStyle.Normal);
            return f;
        }

        void MitteBauen()
        {
            _mitte = Kind("Mitte", _rad);
            _mitte.anchorMin = _mitte.anchorMax = new Vector2(0.5f, 0.5f);
            var grund = Bild("Grund", _mitte, _kreis, new Color(Dunkelgruen.r, Dunkelgruen.g, Dunkelgruen.b, 0.9f));
            Strecken(grund.rectTransform);
            var rand = Bild("Rand", _mitte, _ring, new Color(Erdbraun.r * 1.3f, Erdbraun.g * 1.3f, Erdbraun.b * 1.3f, 0.95f));
            Strecken(rand.rectTransform);

            _mitteIconBild = Bild("Icon", _mitte, null, Sand);
            _mitteIconBild.preserveAspect = true;
            _mitteIcon = _mitteIconBild.rectTransform;
            _mitteName = Schrift("Name", _mitte, "", FontStyle.Bold);
            _mitteMunition = Schrift("Munition", _mitte, "", FontStyle.Bold);
            _mitteKlasse = Schrift("Klasse", _mitte, "", FontStyle.Normal);

            _pfeilL = Kind("PfeilLinks", _mitte);
            _pfeilLText = Schrift("Zeichen", _pfeilL, "‹", FontStyle.Bold);
            Strecken(_pfeilLText.rectTransform);
            _pfeilR = Kind("PfeilRechts", _mitte);
            _pfeilRText = Schrift("Zeichen", _pfeilR, "›", FontStyle.Bold);
            Strecken(_pfeilRText.rectTransform);
        }

        void KnopfBauen()
        {
            _knopf = Kind("Waffenknopf", _sicher);
            _knopf.anchorMin = _knopf.anchorMax = new Vector2(1f, 1f);
            var grund = Bild("Grund", _knopf, _kreis, new Color(Dunkelgruen.r, Dunkelgruen.g, Dunkelgruen.b, 0.8f));
            Strecken(grund.rectTransform);
            var rand = Bild("Rand", _knopf, _ring, new Color(Sand.r, Sand.g, Sand.b, 0.65f));
            Strecken(rand.rectTransform);
            _knopfIcon = Bild("Icon", _knopf, null, Sand);
            _knopfIcon.preserveAspect = true;
            var rt = _knopfIcon.rectTransform;
            rt.anchorMin = new Vector2(0.16f, 0.16f);
            rt.anchorMax = new Vector2(0.84f, 0.84f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Groessen aus dem sicheren Bereich: das Rad passt in jeden
        /// Bildschirm, ausserhalb von Kerbe und Rundung.
        /// </summary>
        void Anordnen()
        {
            _sicherheit = Rio.Ui.RioSafeArea.Pixel;
            _schirmGroesse = new Vector2Int(Screen.width, Screen.height);
            _skalaGemerkt = Skala();
            float b = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height);
            _sicher.anchorMin = new Vector2(_sicherheit.xMin / b, _sicherheit.yMin / h);
            _sicher.anchorMax = new Vector2(_sicherheit.xMax / b, _sicherheit.yMax / h);

            float s = Skala();
            float kleiner = Mathf.Min(_sicherheit.width, _sicherheit.height) / s;
            float durchmesser = Mathf.Min(kleiner * radAnteil, radHoechstens);
            _radius = durchmesser * 0.5f;
            Radius = _radius;
            _innen = _radius * InnenAnteil;
            _rad.sizeDelta = new Vector2(durchmesser, durchmesser);
            _rad.anchoredPosition = Vector2.zero;

            float k = _radius / TexRadius;
            float dicke = _radius - _innen;
            float mittel = (_radius + _innen) * 0.5f;
            foreach (var f in _felder)
            {
                f.halter.sizeDelta = _sektorGroesse * k;
                f.halter.anchoredPosition = Vector2.zero;
                f.inhalt.anchoredPosition = new Vector2(0f, mittel);
                f.inhalt.sizeDelta = new Vector2(dicke, dicke);
                var ic = f.icon.rectTransform;
                ic.anchorMin = ic.anchorMax = new Vector2(0.5f, 0.5f);
                ic.sizeDelta = new Vector2(dicke * 0.62f, dicke * 0.5f);
                ic.anchoredPosition = new Vector2(0f, dicke * 0.06f);
                Setzen(f.name, new Vector2(0f, -dicke * 0.3f), new Vector2(dicke * 1.1f, dicke * 0.2f),
                       Mathf.RoundToInt(dicke * 0.115f));
                Setzen(f.zahl, new Vector2(dicke * 0.33f, dicke * 0.28f), new Vector2(dicke * 0.5f, dicke * 0.18f),
                       Mathf.RoundToInt(dicke * 0.1f));
            }

            float m = _innen * 0.93f;
            _mitte.sizeDelta = new Vector2(m * 2f, m * 2f);
            _mitte.anchoredPosition = Vector2.zero;
            _mitteIcon.anchorMin = _mitteIcon.anchorMax = new Vector2(0.5f, 0.5f);
            _mitteIcon.sizeDelta = new Vector2(m * 1.15f, m * 0.62f);
            _mitteIcon.anchoredPosition = new Vector2(0f, m * 0.36f);
            Setzen(_mitteName, new Vector2(0f, -m * 0.08f), new Vector2(m * 1.7f, m * 0.26f), Mathf.RoundToInt(m * 0.17f));
            Setzen(_mitteMunition, new Vector2(0f, -m * 0.36f), new Vector2(m * 1.6f, m * 0.24f), Mathf.RoundToInt(m * 0.15f));
            Setzen(_mitteKlasse, new Vector2(0f, -m * 0.6f), new Vector2(m * 1.4f, m * 0.2f), Mathf.RoundToInt(m * 0.1f));
            foreach (var p in new[] { _pfeilL, _pfeilR })
            {
                p.anchorMin = p.anchorMax = new Vector2(0.5f, 0.5f);
                p.sizeDelta = new Vector2(m * 0.42f, m * 0.42f);
            }
            _pfeilL.anchoredPosition = new Vector2(-m * 0.74f, m * 0.1f);
            _pfeilR.anchoredPosition = new Vector2(m * 0.74f, m * 0.1f);
            _pfeilLText.fontSize = _pfeilRText.fontSize = Mathf.RoundToInt(m * 0.34f);
            _pfeilLText.color = _pfeilRText.color = Sand;

            // Waffenknopf: oben rechts, gross genug fuer den Daumen
            _knopf.sizeDelta = new Vector2(132f, 132f);
            _knopf.anchoredPosition = new Vector2(-122f, -122f);
        }

        static void Setzen(TMP_Text t, Vector2 wo, Vector2 groesse, int schrift)
        {
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = wo;
            rt.sizeDelta = groesse;
            // Barlow Condensed ist schmaler als die alte Schrift: etwas groesser
            t.fontSize = Mathf.Max(8, schrift) * 1.1f;
        }

        void UnschaerfeBauen()
        {
            if (!unschaerfe) return;
            var go = new GameObject("RioWaffenradUnschaerfe");
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 50f;
            _volume.weight = 0f;
            _profil = ScriptableObject.CreateInstance<VolumeProfile>();
            _profil.name = "RioWaffenradUnschaerfe";

            // Gauss: die billige Unschaerfe, fuer Mobilgeraete gedacht.
            // Ab einem halben Meter ist alles weich - die Figur auch.
            var dof = _profil.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(0f);
            dof.gaussianEnd.Override(0.5f);
            dof.gaussianMaxRadius.Override(1f);
            dof.highQualitySampling.Override(false);

            var farbe = _profil.Add<ColorAdjustments>(true);
            farbe.saturation.Override(-30f);
            farbe.postExposure.Override(-0.25f);

            _volume.sharedProfile = _profil;
            _volume.enabled = false;
        }

        // ------------------------------------------------ Hilfen

        RectTransform Kind(string name, Transform eltern)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(eltern, false);
            return rt;
        }

        static void Strecken(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        Image Bild(string name, Transform eltern, Sprite sprite, Color farbe)
        {
            var rt = Kind(name, eltern);
            var bild = rt.gameObject.AddComponent<Image>();
            bild.sprite = sprite;
            bild.color = farbe;
            bild.raycastTarget = false;
            return bild;
        }

        /// <summary>Text: TextMeshPro mit Theme-Schrift und weichem Schatten (vorher UI.Text, unscharf).</summary>
        TextMeshProUGUI Schrift(string name, Transform eltern, string inhalt, FontStyle stil)
        {
            var t = RioUi.Text(name, eltern, 20, stil, TextAnchor.MiddleCenter, Sand);
            t.gameObject.layer = 5;
            t.text = inhalt;
            return t;
        }

        static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        // ------------------------------------------------ Texturen

        /// <summary>
        /// Rechnet die Formen einmal als Textur: ein Feld (Ringstueck von
        /// 45 Grad mit Luecke), sein Leuchtrand, ein Kreis und ein Ring.
        ///
        /// Das Feld zeigt nach oben. Die Mitte des Rads liegt unterhalb
        /// der Textur; dorthin kommt der Drehpunkt, damit die acht Felder
        /// nur gedreht werden muessen. Die Textur umfasst nur das Feld
        /// selbst, nicht das ganze Rad: acht Bilder in Radgroesse lagen
        /// sonst achtmal uebereinander, und das kostet auf dem Telefon
        /// Fuellrate fuer nichts.
        /// </summary>
        void SpritesRechnen()
        {
            float R = TexRadius, r = TexRadius * InnenAnteil;
            float halb = Mathf.PI / RioWaffenKlassen.Anzahl;
            float breite = R * Mathf.Sin(halb) + TexRand;
            float unten = r * Mathf.Cos(halb) - TexRand;
            float oben = R + TexRand;
            int w = Mathf.CeilToInt(breite * 2f), h = Mathf.CeilToInt(oben - unten);
            float cx = w * 0.5f, cy = -unten;

            var flaeche = new Color32[w * h];
            var kante = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f - cx, py = y + 0.5f - cy;
                    float d = SektorAbstand(px, py, R, r, halb);
                    float a = Mathf.Clamp01(0.5f - d);
                    flaeche[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));

                    float g;
                    if (d <= 0f) g = Mathf.Clamp01(1f - (-d - 3f) / 2f);
                    else { float aussen = Mathf.Clamp01(1f - d / (TexRand - 1f)); g = aussen * aussen * 0.75f; }
                    kante[y * w + x] = new Color32(255, 255, 255, (byte)(g * 255f));
                }

            _sektorGroesse = new Vector2(w, h);
            _sektorPivot = new Vector2(cx / w, cy / h);
            _sektor = Sprite.Create(Textur(w, h, flaeche), new Rect(0, 0, w, h), _sektorPivot, 100f);
            _kante = Sprite.Create(Textur(w, h, kante), new Rect(0, 0, w, h), _sektorPivot, 100f);
            _kreis = Rund(false);
            _ring = Rund(true);
        }

        /// <summary>
        /// Abstand zum Rand des Feldes, innen negativ. Die Luecke hat
        /// ueberall dieselbe Breite, nicht denselben Winkel - sonst
        /// waere sie innen schmaler als aussen.
        /// </summary>
        static float SektorAbstand(float x, float y, float R, float r, float halb)
        {
            float lang = Mathf.Sqrt(x * x + y * y);
            float winkel = Mathf.Abs(Mathf.Atan2(x, y));
            float seite = winkel > Mathf.PI * 0.5f
                ? lang + TexLuecke * 0.5f
                : lang * Mathf.Sin(winkel - halb) + TexLuecke * 0.5f;
            return Mathf.Max(r - lang, Mathf.Max(lang - R, seite));
        }

        static Texture2D Textur(int w, int h, Color32[] px)
        {
            // Mit Mipmaps: verkleinert (kleine Handys, Animation) ohne Flimmern
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static Sprite Rund(bool nurRand)
        {
            // 512 px: auch als grosse Mitte des Rads scharf (vorher 128, hochskaliert)
            const int n = 512;
            const float ring = 4f * n / 128f;
            var px = new Color32[n * n];
            float r = n * 0.5f - 1f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    if (nurRand) a *= Mathf.Clamp01(d - (r - ring) + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            return Sprite.Create(Textur(n, n, px), new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
