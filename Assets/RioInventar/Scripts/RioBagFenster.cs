using System.Collections.Generic;
using System.Globalization;
using Rio.Handy;
using Rio.Kampf;
using Rio.Player;
using Rio.Ui;
using Rio.Waffenrad;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Rio.Inventar.RioInventarUi;

namespace Rio.Inventar
{
    /// <summary>
    /// Das Bag-Fenster wie eine Truhe: oben das Raster der Duffelbag, unten
    /// das eigene (Taschen und Waffenrad), je mit Gewichtsbalken. Keine Tabs.
    ///
    /// Bedienen:
    /// - Tippen (beim Loslassen) verschiebt ein Stueck in das andere Raster -
    ///   Waren eins, Waffen die ganze Waffe.
    /// - Halten (langDruecken) oder Rechtsklick zeigt Details: Name, Info,
    ///   Gewicht, Wert bzw. Munition; bei Stapeln ein Mengen-Regler mit -,
    ///   + und ALLE, dann VERSCHIEBEN.
    /// - Oben rechts das grosse X, daneben AUFHEBEN bzw. ABLEGEN.
    /// - Zu: X, Escape/Backspace (Android: Zurueck), E, I, Gamepad B beim
    ///   LOSLASSEN (sonst laeuft das gehaltene B in die Haltung weiter);
    ///   von selbst, wenn man sich von der liegenden Bag entfernt, stirbt
    ///   oder das Handy aufmacht.
    ///
    /// Gebucht wird nur ueber RioInventar (erst abziehen, dann dazu) - das
    /// Oeffnen selbst aendert nichts. Was sich bewegt, zeigen die
    /// RioHinweise. Waehrenddessen gesperrt wie beim Handy: kein Schiessen,
    /// kein Rad, nur Gehen, Zeiger frei. Finger, die beim Oeffnen schon
    /// lagen, zaehlen nicht. Eigene Leinwand (Safe Area), Treffer ohne
    /// EventSystem, Look aus dem RioUiThema.
    /// </summary>
    public class RioBagFenster : MonoBehaviour
    {
        /// <summary>Ist das Fenster offen?</summary>
        public static bool IstOffen => _da != null && _da._bag != null;

        /// <summary>In diesem Bild zugegangen (die Taste soll nicht gleich wieder oeffnen).</summary>
        public static bool GeradeZu => _da != null && _da._zuBild == Time.frameCount;

        [Tooltip("So lange halten, bis die Details aufgehen (Sekunden).")]
        [SerializeField] float langDruecken = 0.45f;
        [Tooltip("Weiter bewegt (Referenz-Einheiten), zaehlt der Finger nicht mehr als Tippen.")]
        [SerializeField] float wackelWeg = 30f;

        const float Breite = 1520f, Hoehe = 880f, Rand = 34f, KopfH = 120f, TitelH = 56f;
        const int Spalten = 8, Zeilen = 2, Plaetze = Spalten * Zeilen;
        const float Luecke = 12f, KachelH = 132f;
        static float KachelB => (Breite - 2f * Rand - (Spalten - 1) * Luecke) / Spalten;

        static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
        static RioBagFenster _da;

        /// <summary>Ein Platz im Raster: eine Ware (Stapel) oder eine Waffe.</summary>
        class Slot
        {
            public RectTransform rt;
            public Image grund, icon, glanz;
            public TextMeshProUGUI zahl, name;
            public bool inBag, belegt, waffe, geht;
            public RioGut gut;
            public int index;                          // Bag: Index in bag.waffen
            public RioWaffenInventar.Eintrag eintrag;  // Spieler: Waffe im Rad
            public RioWaffenDaten daten;
            public int anzahl;
        }

        enum Ziel { Nichts, Slot, Knopf, Regler, Aussen }

        // Aufbau
        Canvas _canvas;
        RectTransform _wurzel, _fenster, _detail, _detailPanel, _regler, _griff;
        CanvasGroup _gruppe;
        TextMeshProUGUI _unter, _bagTitel, _duTitel, _bagKg, _duKg, _hinweis;
        Image _bagFuell, _duFuell, _reglerFuell;
        RioKnopf _zu, _haupt, _dZu, _minus, _plus, _alle, _los;
        readonly Slot[] _bagSlots = new Slot[Plaetze], _duSlots = new Slot[Plaetze];
        readonly List<RioWaffenInventar.Eintrag> _rad = new List<RioWaffenInventar.Eintrag>();
        Image _dIcon;
        TextMeshProUGUI _dName, _dInfo, _dWerte, _dMenge;
        RectTransform _mengeZeile;

        // Zustand
        RioDuffelbag _bag;
        Transform _spielerGemerkt;
        RioLeben _leben;
        ThirdPersonCamera _kam;
        bool _gesperrt, _kamLock, _warGefangen, _bWartet;
        int _stand = int.MinValue, _aufBild = -1, _zuBild = -1;

        // Zeiger: ein Finger oder die Maus
        bool _zeiger, _zeigerMaus, _lang;
        int _finger = -1;
        Vector2 _start, _pos;
        float _ab;
        Ziel _ziel;
        Slot _zielSlot;
        RioKnopf _zielKnopf;

        // Details
        bool _detailAuf, _dInBag, _dWaffe;
        RioGut _dGut;
        int _dIndex, _menge = 1;
        RioWaffenInventar.Eintrag _dEintrag;
        RioWaffenDaten _dDaten;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (_da != null) return;
            _da = FindAnyObjectByType<RioBagFenster>();
            if (_da != null) return;
            var go = new GameObject("RioBagFenster");
            DontDestroyOnLoad(go);
            _da = go.AddComponent<RioBagFenster>();
        }

        /// <summary>Fenster fuer diese Bag oeffnen (liegend oder getragen).</summary>
        public static void Oeffnen(RioDuffelbag bag)
        {
            if (bag == null) return;
            if (_da == null) Anlegen();
            _da.Auf(bag);
        }

        public static void Schliessen()
        {
            if (_da != null) _da.Zu();
        }

        void Awake()
        {
            if (_da == null) _da = this;
            Bauen();
        }

        void OnDestroy()
        {
            if (_bag != null) Zu();
            if (_da == this) _da = null;
        }

        // ------------------------------------------------ Auf und zu

        void Auf(RioDuffelbag bag)
        {
            if (RioKonsum.Aktiv)
            {
                RioInventar.Warnen("Erst fertig konsumieren");
                return;
            }
            if (RioHandy.IstOffen) return;
            _bag = bag;
            _stand = int.MinValue;
            _aufBild = Time.frameCount;
            _zeiger = false;
            _ziel = Ziel.Nichts;
            _bWartet = false;
            DetailZu();
            RioUiAnim.Einblenden(_gruppe);
            SperreAn();
            Anzeigen();
        }

        void Zu()
        {
            if (_bag == null && !_gesperrt) return;
            _bag = null;
            _zuBild = Time.frameCount;
            _zeiger = false;
            DetailZu();
            if (_gruppe != null) RioUiAnim.Ausblenden(_gruppe);
            SperreAus();
        }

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
            ZeigerFrei();
        }

        void SperreAus()
        {
            if (!_gesperrt) return;
            _gesperrt = false;
            // Handy oder Konsum halten ihre Sperre selbst
            if (!RioHandy.IstOffen)
            {
                if (!RioKonsum.Aktiv) RioKampfEingabe.Gesperrt = false;
                BlockCharacterController.NurGehen = false;
                if (!RioWaffenrad.IstOffen) ThirdPersonCamera.BlickGesperrt = false;
            }
            if (_kam != null) _kam.lockCursor = _kamLock;
            if (_warGefangen && !RioHandy.IstOffen && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        static void ZeigerFrei()
        {
            if (Mouse.current == null || RioKampfEingabe.Geraet == RioEingabeGeraet.Pad) return;
            if (Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        // ------------------------------------------------ jedes Bild

        void Update()
        {
            if (_bag == null)
            {
                if (_gesperrt) Zu();
                return;
            }

            // Noch gueltig?
            var w = RioKampfStatus.Spieler?.Wurzel;
            if (w != _spielerGemerkt)
            {
                _spielerGemerkt = w;
                _leben = w != null ? w.GetComponentInParent<RioLeben>() : null;
            }
            bool getragen = RioInventar.Getragen(_bag);
            if (w == null || RioHandy.IstOffen || (_leben != null && !_leben.Lebt)
                || (!getragen && (!_bag.gameObject.activeInHierarchy
                                  || (_bag.transform.position - w.position).sqrMagnitude
                                     > Sq(_bag.reichweite + 0.8f))))
            {
                Zu();
                return;
            }

            // Sperre halten (andere loesen sie evtl. zwischendurch)
            RioKampfEingabe.Gesperrt = true;
            BlockCharacterController.NurGehen = true;
            ThirdPersonCamera.BlickGesperrt = true;

            Tasten();
            if (_bag == null) return;
            Zeigen();
            if (_bag == null) return;
            Anzeigen();
            if (_detailAuf) DetailZeigen();
        }

        void LateUpdate()
        {
            // Mit Maus bleibt der Zeiger frei, damit man klicken kann (wie beim Handy)
            if (_bag != null) ZeigerFrei();
        }

        static float Sq(float x) => x * x;

        void Tasten()
        {
            // Das Bild, in dem geoeffnet wurde, zaehlt nicht (E, Klick, Tipp)
            if (Time.frameCount == _aufBild) return;
            bool getragen = RioInventar.Getragen(_bag);

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
                {
                    if (_detailAuf) DetailZu();
                    else Zu();
                    return;
                }
                if (kb.eKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame)
                {
                    Zu();
                    return;
                }
                if (kb.tKey.wasPressedThisFrame && !getragen) Aufheben();
                else if (kb.vKey.wasPressedThisFrame && getragen) Ablegen();
            }

            // B erst beim Loslassen: sonst haelt man es beim Zugehen noch und
            // die Haltung (Tippen = Hocken, Halten = Liegen) liest es weiter.
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.buttonEast.wasPressedThisFrame) _bWartet = true;
                if (_bWartet && pad.buttonEast.wasReleasedThisFrame)
                {
                    _bWartet = false;
                    if (_detailAuf) DetailZu();
                    else Zu();
                }
            }
        }

        // ------------------------------------------------ Zeiger (Finger, Maus)

        /// <summary>
        /// Ein Zeiger zur Zeit. Gezaehlt wird nur ein Finger, der NACH dem
        /// Oeffnen aufgesetzt hat; ausgeloest wird beim Loslassen auf demselben
        /// Ziel. Halten oeffnet die Details, Wegziehen bricht ab.
        /// </summary>
        void Zeigen()
        {
            if (Time.frameCount == _aufBild) return;
            bool runter = false, hoch = false, rechts = false;
            var schirm = Touchscreen.current;
            var maus = Mouse.current;

            if (!_zeiger)
            {
                if (schirm != null)
                {
                    foreach (var t in schirm.touches)
                    {
                        if (!t.press.wasPressedThisFrame) continue;
                        _finger = t.touchId.ReadValue();
                        _pos = t.position.ReadValue();
                        _zeigerMaus = false;
                        runter = true;
                        break;
                    }
                }
                if (!runter && maus != null && Cursor.lockState != CursorLockMode.Locked)
                {
                    rechts = maus.rightButton.wasPressedThisFrame;
                    if (maus.leftButton.wasPressedThisFrame || rechts)
                    {
                        _pos = maus.position.ReadValue();
                        _zeigerMaus = true;
                        runter = true;
                    }
                }
            }
            else if (_zeigerMaus)
            {
                if (maus == null) hoch = true;
                else
                {
                    _pos = maus.position.ReadValue();
                    hoch = !maus.leftButton.isPressed && !maus.rightButton.isPressed;
                }
            }
            else
            {
                hoch = true;
                if (schirm != null)
                    foreach (var t in schirm.touches)
                    {
                        if (t.touchId.ReadValue() != _finger) continue;
                        _pos = t.position.ReadValue();
                        hoch = !t.press.isPressed;
                        break;
                    }
            }

            if (runter)
            {
                _zeiger = true;
                _start = _pos;
                _ab = Time.unscaledTime;
                _lang = false;
                ZielSuchen(_pos);
                if (_ziel == Ziel.Knopf) _zielKnopf.Tippen();
                else if (_ziel == Ziel.Slot) RioUiAnim.Tippen(_zielSlot.rt, _zielSlot.glanz);
                if (_ziel == Ziel.Regler) ReglerZiehen(_pos);
                // Rechtsklick: Details sofort
                if (rechts && _ziel == Ziel.Slot)
                {
                    DetailAuf(_zielSlot);
                    _lang = true;
                }
                return;
            }
            if (!_zeiger) return;

            float skala = _canvas.scaleFactor;
            bool weg = (_pos - _start).sqrMagnitude > Sq(wackelWeg * skala);
            if (_ziel == Ziel.Regler) ReglerZiehen(_pos);
            else if (weg && _ziel != Ziel.Aussen) _ziel = Ziel.Nichts;

            // Halten: Details
            if (!_lang && _ziel == Ziel.Slot && Time.unscaledTime - _ab >= langDruecken)
            {
                _lang = true;
                DetailAuf(_zielSlot);
            }

            if (!hoch) return;
            _zeiger = false;
            var ziel = _ziel;
            _ziel = Ziel.Nichts;
            if (_lang) return;
            switch (ziel)
            {
                case Ziel.Knopf:
                    if (RioUi.Trifft(_zielKnopf.rt, _pos) && _zielKnopf.an) _zielKnopf.klick?.Invoke();
                    break;
                case Ziel.Slot:
                    if (RioUi.Trifft(_zielSlot.rt, _pos, Luecke * 0.5f)) Verschieben(_zielSlot, 1);
                    break;
                case Ziel.Aussen:
                    // Neben das Detail-Fenster getippt: zu
                    if (_detailAuf && !RioUi.Trifft(_detailPanel, _pos)) DetailZu();
                    break;
            }
        }

        void ZielSuchen(Vector2 pos)
        {
            _ziel = Ziel.Nichts;
            _zielSlot = null;
            _zielKnopf = null;
            if (_detailAuf)
            {
                if (RioUi.Trifft(_regler, pos, 24f) && _mengeZeile.gameObject.activeSelf)
                {
                    _ziel = Ziel.Regler;
                    return;
                }
                foreach (var k in new[] { _dZu, _minus, _plus, _alle, _los })
                    if (Knopf(k, pos)) return;
                _ziel = Ziel.Aussen;
                return;
            }
            foreach (var k in new[] { _zu, _haupt })
                if (Knopf(k, pos)) return;
            foreach (var reihe in new[] { _bagSlots, _duSlots })
                foreach (var s in reihe)
                {
                    // Raster: kein Vergroessern (die Kacheln sind schon gross), Luecken teilen
                    if (!s.belegt || !RioUi.Trifft(s.rt, pos, Luecke * 0.5f)) continue;
                    _ziel = Ziel.Slot;
                    _zielSlot = s;
                    return;
                }
        }

        bool Knopf(RioKnopf k, Vector2 pos)
        {
            if (k == null || !k.rt.gameObject.activeInHierarchy || !RioUi.Trifft(k.rt, pos)) return false;
            _ziel = Ziel.Knopf;
            _zielKnopf = k;
            return true;
        }

        // ------------------------------------------------ Verschieben

        /// <summary>Aus der Bag zum Spieler bzw. umgekehrt; Waren n Stueck, Waffen ganz.</summary>
        void Verschieben(Slot s, int n)
        {
            if (s == null || !s.belegt || _bag == null) return;
            if (s.waffe)
            {
                if (s.inBag) RioInventar.WaffeAusBag(_bag, s.index);
                else RioInventar.WaffeInBag(_bag, s.eintrag);
            }
            else if (s.inBag) RioInventar.AusBag(_bag, s.gut, n);
            else RioInventar.InBag(_bag, s.gut, n);
            _stand = int.MinValue;
        }

        void Aufheben()
        {
            if (_bag != null) RioInventar.BagAufheben(_bag);
            _stand = int.MinValue;
        }

        void Ablegen()
        {
            RioInventar.BagAblegen();
            _stand = int.MinValue;
        }

        // ------------------------------------------------ Details

        void DetailAuf(Slot s)
        {
            if (s == null || !s.belegt) return;
            _detailAuf = true;
            _dInBag = s.inBag;
            _dWaffe = s.waffe;
            _dGut = s.gut;
            _dIndex = s.index;
            _dEintrag = s.eintrag;
            _dDaten = s.daten;
            _menge = 1;
            _detail.gameObject.SetActive(true);
            RioUiAnim.Tippen(_detailPanel);
            DetailZeigen();
        }

        void DetailZu()
        {
            _detailAuf = false;
            if (_detail != null) _detail.gameObject.SetActive(false);
        }

        /// <summary>Wie viel von dem Ding im Detail gerade hinueber passt.</summary>
        int DetailMax()
        {
            if (_bag == null) return 0;
            if (_dWaffe)
            {
                if (_dInBag) return _dIndex < _bag.waffen.Count && _bag.waffen[_dIndex]?.daten == _dDaten ? 1 : 0;
                return _dEintrag != null && _rad.Contains(_dEintrag) && _bag.waffen.Count < RioInventar.BagWaffenPlatz ? 1 : 0;
            }
            return _dInBag ? RioInventar.PasstAusBag(_bag, _dGut) : RioInventar.PasstInBag(_bag, _dGut);
        }

        int DetailDa()
        {
            if (_dWaffe) return 1;
            bool getragen = RioInventar.Getragen(_bag);
            return _dInBag ? _bag.Anzahl(_dGut) : getragen ? RioInventar.Tasche(_dGut) : RioInventar.Anzahl(_dGut);
        }

        void DetailZeigen()
        {
            int da = DetailDa();
            if (da <= 0)
            {
                DetailZu();
                return;
            }
            int max = DetailMax();
            _menge = Mathf.Clamp(_menge, 1, Mathf.Max(1, max));
            string ziel = _dInBag ? "NEHMEN" : "IN DIE BAG";

            if (_dWaffe)
            {
                var d = _dDaten;
                _dIcon.sprite = d != null && d.icon != null ? d.icon : Icon(Form.Waffe);
                _dName.text = d != null ? d.anzeigeName : "Waffe";
                _dInfo.text = d != null ? KlasseName(d.klasse) : "";
                string werte = Kg(RioInventar.Gewicht(d));
                if (d != null && d.HatMunition)
                {
                    int mag, res;
                    if (_dInBag)
                    {
                        var w = _dIndex < _bag.waffen.Count ? _bag.waffen[_dIndex] : null;
                        mag = w == null ? 0 : w.magazin < 0 ? d.magazin : w.magazin;
                        res = w?.reserve ?? 0;
                    }
                    else
                    {
                        mag = _dEintrag?.magazin ?? 0;
                        res = _dEintrag?.reserve ?? 0;
                    }
                    werte = "Magazin " + mag + " / " + d.magazin + "   ·   Reserve " + res + "   ·   " + werte;
                }
                _dWerte.text = werte;
                _mengeZeile.gameObject.SetActive(false);
                _los.text.text = ziel;
            }
            else
            {
                var ware = RioInventar.Ware(_dGut);
                _dIcon.sprite = SlotIcon(_dGut);
                _dName.text = da == 1 ? ware.name : da + "× " + ware.mehrzahl;
                _dInfo.text = ware.info;
                _dWerte.text = Kg(ware.gewicht) + " je Stück   ·   Wert " + RioGeld.Text(ware.wert);
                bool stapel = max > 1;
                _mengeZeile.gameObject.SetActive(stapel);
                if (stapel)
                {
                    float t = (_menge - 1f) / (max - 1f);
                    _griff.anchorMin = _griff.anchorMax = new Vector2(t, 0.5f);
                    _reglerFuell.rectTransform.anchorMax = new Vector2(Mathf.Max(0.001f, t), 1f);
                    _dMenge.text = _menge + " / " + max;
                    _minus.An(_menge > 1);
                    _plus.An(_menge < max);
                    _alle.An(_menge < max);
                }
                _los.text.text = ziel + "   " + _menge + "×";
            }
            _los.An(max > 0);
        }

        void ReglerZiehen(Vector2 pos)
        {
            int max = DetailMax();
            if (max <= 1) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_regler, pos, null, out var lokal);
            var r = _regler.rect;
            float t = Mathf.Clamp01((lokal.x - r.xMin) / Mathf.Max(1f, r.width));
            _menge = 1 + Mathf.RoundToInt(t * (max - 1));
        }

        void DetailLos()
        {
            int max = DetailMax();
            if (max <= 0) return;
            if (_dWaffe)
            {
                if (_dInBag) RioInventar.WaffeAusBag(_bag, _dIndex);
                else RioInventar.WaffeInBag(_bag, _dEintrag);
            }
            else if (_dInBag) RioInventar.AusBag(_bag, _dGut, Mathf.Min(_menge, max));
            else RioInventar.InBag(_bag, _dGut, Mathf.Min(_menge, max));
            _stand = int.MinValue;
            DetailZu();
        }

        static string KlasseName(RioWaffenKlasse k)
        {
            switch (k)
            {
                case RioWaffenKlasse.Nahkampf: return "Nahkampf";
                case RioWaffenKlasse.Wurfwaffe: return "Wurfwaffe";
                case RioWaffenKlasse.Pistole: return "Pistole";
                case RioWaffenKlasse.SMG: return "Maschinenpistole";
                case RioWaffenKlasse.Gewehr: return "Gewehr";
                case RioWaffenKlasse.Schrotflinte: return "Schrotflinte";
                default: return k.ToString();
            }
        }

        static string Kg(float kg) => kg.ToString(kg < 0.095f ? "0.00" : kg < 10f ? "0.0" : "0", De) + " kg";

        // ------------------------------------------------ Anzeige

        void Anzeigen()
        {
            bool getragen = RioInventar.Getragen(_bag);
            var inv = RioWaffenInventar.Spieler;
            _rad.Clear();
            if (inv != null) inv.Sammeln(_rad);

            // Nur neu schreiben, wenn sich etwas geaendert hat
            bool touch = Touchscreen.current != null;
            int stand = (getragen ? 1 : 0) * 2 + (RioInventar.HatBag ? 1 : 0);
            stand = stand * 2 + (touch ? 1 : 0);
            foreach (var g in RioInventar.Gueter)
            {
                stand = stand * 31 + RioInventar.Tasche(g);
                stand = stand * 31 + RioInventar.Anzahl(g);
                stand = stand * 31 + _bag.Anzahl(g);
            }
            foreach (var e in _rad) stand = stand * 31 + (e.daten != null ? e.daten.GetHashCode() : 0) + e.magazin;
            foreach (var bw in _bag.waffen) stand = stand * 31 + (bw?.daten != null ? bw.daten.GetHashCode() : 0) + 7;
            if (stand == _stand) return;
            _stand = stand;

            _unter.text = getragen ? "Auf dem Rücken – der Inhalt bleibt beim Ablegen drin" : "Liegt hier am Boden";
            _duTitel.text = getragen ? "DEINE TASCHEN & WAFFENRAD" : "DU";
            _bagTitel.text = "IN DER BAG";

            // Bag: Waren, dann Waffen
            int i = 0;
            foreach (var g in RioInventar.Gueter)
            {
                int n = _bag.Anzahl(g);
                if (n > 0 && i < Plaetze) Ware(_bagSlots[i++], g, n, RioInventar.PasstAusBag(_bag, g) > 0);
            }
            bool radVoll = _rad.Count >= RioInventar.WaffenSlots;
            for (int k = 0; k < _bag.waffen.Count && i < Plaetze; k++)
            {
                var d = _bag.waffen[k]?.daten;
                bool schon = false;
                foreach (var e in _rad) if (e.daten == d) schon = true;
                Waffe(_bagSlots[i++], d, k, null, !radVoll && !schon);
            }
            while (i < Plaetze) Leer(_bagSlots[i++]);

            // Spieler: Waren (getragen: nur die Taschen), dann Waffenrad
            i = 0;
            foreach (var g in RioInventar.Gueter)
            {
                int n = getragen ? RioInventar.Tasche(g) : RioInventar.Anzahl(g);
                if (n > 0 && i < Plaetze) Ware(_duSlots[i++], g, n, RioInventar.PasstInBag(_bag, g) > 0);
            }
            bool bagVoll = _bag.waffen.Count >= RioInventar.BagWaffenPlatz;
            foreach (var e in _rad)
                if (i < Plaetze) Waffe(_duSlots[i++], e.daten, -1, e, !bagVoll);
            while (i < Plaetze) Leer(_duSlots[i++]);

            // Gewicht
            float bagKg = RioInventar.GewichtBag(_bag), bagMax = Mathf.Max(0.1f, RioInventar.GewichtBagMax());
            float duKg = RioInventar.GewichtSpieler(), duMax = Mathf.Max(0.1f, RioInventar.GewichtSpielerMax());
            _bagKg.text = Kg(bagKg) + " / " + Kg(bagMax);
            _duKg.text = Kg(duKg) + " / " + Kg(duMax);
            RioUi.Fuellen(_bagFuell, bagKg / bagMax);
            RioUi.Fuellen(_duFuell, duKg / duMax);

            // Oben: Aufheben bzw. Ablegen
            if (getragen)
            {
                _haupt.text.text = touch ? "ABLEGEN" : "ABLEGEN  [V]";
                _haupt.An(true);
            }
            else
            {
                _haupt.text.text = touch ? "AUFHEBEN" : "AUFHEBEN  [T]";
                _haupt.An(!RioInventar.HatBag);
            }
            _hinweis.text = touch
                ? "Tippen: verschieben   ·   Halten: Details & Menge"
                : "Klick: verschieben   ·   Rechtsklick oder halten: Details & Menge   ·   [Esc] schließen";
        }

        static Sprite SlotIcon(RioGut g)
        {
            var w = RioInventar.Ware(g);
            if (w.icon != null) return w.icon;
            switch (g)
            {
                case RioGut.Heal: return Icon(Form.Heal);
                case RioGut.Packung: return Icon(Form.Packung);
                case RioGut.Chick: return Icon(Form.Chick);
                case RioGut.Zigarre: return Icon(Form.Zigarre);
                default: return Icon(Form.Brick);
            }
        }

        void Ware(Slot s, RioGut g, int n, bool geht)
        {
            s.belegt = true;
            s.waffe = false;
            s.gut = g;
            s.anzahl = n;
            s.eintrag = null;
            s.daten = null;
            s.geht = geht;
            s.icon.sprite = SlotIcon(g);
            s.name.text = n == 1 ? RioInventar.Einzahl(g) : RioInventar.Name(g);
            s.zahl.text = n > 1 ? "×" + n : "";
            Belegt(s);
        }

        void Waffe(Slot s, RioWaffenDaten d, int index, RioWaffenInventar.Eintrag e, bool geht)
        {
            s.belegt = true;
            s.waffe = true;
            s.index = index;
            s.eintrag = e;
            s.daten = d;
            s.anzahl = 1;
            s.geht = geht;
            s.icon.sprite = d != null && d.icon != null ? d.icon : Icon(Form.Waffe);
            s.name.text = d != null ? d.anzeigeName : "?";
            s.zahl.text = "";
            Belegt(s);
        }

        void Belegt(Slot s)
        {
            s.icon.enabled = true;
            s.name.enabled = true;
            s.zahl.enabled = true;
            // Was gerade nicht hinueber passt, bleibt sichtbar, aber gedaempft
            s.grund.color = RioUi.A(s.waffe ? RioUi.T.erde : RioUi.T.wald, s.geht ? 0.95f : 0.55f);
            s.icon.color = RioUi.A(RioUi.T.sandHell, s.geht ? 1f : 0.45f);
            s.name.alpha = s.geht ? 1f : 0.55f;
        }

        void Leer(Slot s)
        {
            s.belegt = false;
            s.icon.enabled = false;
            s.name.enabled = false;
            s.zahl.enabled = false;
            s.grund.color = new Color(0f, 0f, 0f, 0.22f);
        }

        // ------------------------------------------------ Aufbau

        void Bauen()
        {
            var t = RioUi.T;
            var sicher = RioUi.Leinwand(gameObject, 210, out _canvas);   // ueber Schnellleiste (205) und Rad (200)
            // Ganze Leinwand ein- und ausblenden
            _wurzel = RioUi.Kind("Inhalt", transform);
            RioUi.Strecken(_wurzel);
            _wurzel.SetAsFirstSibling();
            sicher.SetParent(_wurzel, false);
            _gruppe = _wurzel.gameObject.AddComponent<CanvasGroup>();
            _gruppe.interactable = _gruppe.blocksRaycasts = false;
            RioUi.Abdunkeln(_wurzel).transform.SetAsFirstSibling();

            _fenster = RioUi.Panel("Fenster", sicher, RioUi.A(t.dunkel, 0.97f), true, true, 22f).rectTransform;
            RioUi.Platz(_fenster, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Breite, Hoehe));

            // Kopf: Bag-Icon, Titel, Unterzeile; rechts Aufheben/Ablegen und das grosse X
            var kopf = RioUi.Flaeche("Kopf", _fenster, RioUi.A(t.wald, 0.9f), 18f).rectTransform;
            Oben(kopf, 8f, -8f, Breite - 16f, KopfH - 8f);
            var bagIcon = RioUi.Bild("Icon", kopf, Icon(Form.Bag), t.sand);
            bagIcon.preserveAspect = true;
            Links(bagIcon.rectTransform, 26f, 0f, 76f, 76f);
            var titel = RioUi.Text("Titel", kopf, 54f, RioSchrift.Titel, t.sandHell, TextAlignmentOptions.BottomLeft);
            Oben(titel.rectTransform, 122f, -6f, 700f, 64f);
            titel.text = "DUFFELBAG";
            _unter = RioUi.Text("Unter", kopf, 26f, RioSchrift.Text, RioUi.A(t.sand, 0.9f), TextAlignmentOptions.TopLeft);
            Oben(_unter.rectTransform, 124f, -68f, 820f, 36f);

            _zu = RioUi.Knopf("Zu", kopf, t.erde, null, Icon(Form.Kreuz), 30f, 52f);
            _zu.rt.anchorMin = _zu.rt.anchorMax = _zu.rt.pivot = new Vector2(1f, 0.5f);
            _zu.rt.anchoredPosition = new Vector2(-8f, 0f);
            _zu.rt.sizeDelta = new Vector2(KopfH - 16f, KopfH - 16f);
            _zu.klick = Zu;
            _haupt = RioUi.Knopf("Haupt", kopf, t.erde, "AUFHEBEN", Icon(Form.Bag), 32f, 50f);
            _haupt.rt.anchorMin = _haupt.rt.anchorMax = _haupt.rt.pivot = new Vector2(1f, 0.5f);
            _haupt.rt.anchoredPosition = new Vector2(-(KopfH + 8f), 0f);
            _haupt.rt.sizeDelta = new Vector2(330f, KopfH - 16f);
            _haupt.klick = () =>
            {
                if (RioInventar.Getragen(_bag)) Ablegen();
                else Aufheben();
            };

            // Zwei Raster mit Titelzeile und Gewicht
            float y = -(KopfH + 8f);
            Abschnitt("Bag", ref y, _bagSlots, true, out _bagTitel, out _bagKg, out _bagFuell);
            var trenner = RioUi.Bild("Trenner", _fenster, RioUi.Weiss, RioUi.A(t.sand, 0.18f));
            Oben(trenner.rectTransform, Rand, y - 6f, Breite - 2f * Rand, 2f);
            y -= 14f;
            Abschnitt("Du", ref y, _duSlots, false, out _duTitel, out _duKg, out _duFuell);

            _hinweis = RioUi.Text("Hinweis", _fenster, 24f, RioSchrift.Text, RioUi.A(t.sand, 0.75f));
            Oben(_hinweis.rectTransform, Rand, y - 6f, Breite - 2f * Rand, 34f);

            DetailBauen();
            _wurzel.gameObject.SetActive(false);
        }

        void Abschnitt(string name, ref float y, Slot[] slots, bool inBag,
                       out TextMeshProUGUI titel, out TextMeshProUGUI kg, out Image fuell)
        {
            var t = RioUi.T;
            titel = RioUi.Text(name + "Titel", _fenster, 30f, RioSchrift.Titel, t.sand, TextAlignmentOptions.MidlineLeft);
            Oben(titel.rectTransform, Rand, y - 4f, 760f, TitelH - 8f);
            var balken = RioUi.Balken(name + "Gewicht", _fenster, out fuell);
            balken.rectTransform.anchorMin = balken.rectTransform.anchorMax = balken.rectTransform.pivot = new Vector2(1f, 1f);
            balken.rectTransform.anchoredPosition = new Vector2(-Rand, y - 18f);
            balken.rectTransform.sizeDelta = new Vector2(300f, 22f);
            kg = RioUi.Text(name + "Kg", _fenster, 26f, RioSchrift.Zahl, t.sandHell, TextAlignmentOptions.MidlineRight);
            kg.rectTransform.anchorMin = kg.rectTransform.anchorMax = kg.rectTransform.pivot = new Vector2(1f, 1f);
            kg.rectTransform.anchoredPosition = new Vector2(-(Rand + 316f), y - 4f);
            kg.rectTransform.sizeDelta = new Vector2(300f, TitelH - 8f);
            y -= TitelH;

            for (int i = 0; i < Plaetze; i++)
            {
                float x = Rand + (i % Spalten) * (KachelB + Luecke);
                float sy = y - (i / Spalten) * (KachelH + Luecke);
                slots[i] = SlotBauen(name + i, x, sy, inBag);
            }
            y -= Zeilen * KachelH + (Zeilen - 1) * Luecke + 10f;
        }

        Slot SlotBauen(string name, float x, float y, bool inBag)
        {
            var t = RioUi.T;
            var s = new Slot { inBag = inBag };
            s.grund = RioUi.Panel(name, _fenster, RioUi.A(t.wald, 0.95f), true, false, 12f);
            s.rt = s.grund.rectTransform;
            Oben(s.rt, x, y, KachelB, KachelH);
            s.glanz = RioUi.Bild("Glanz", s.rt, RioUi.Glanz, RioUi.A(t.sandHell, 0f));
            RioUi.Strecken(s.glanz.rectTransform, -8f);
            s.icon = RioUi.Bild("Icon", s.rt, null, t.sandHell);
            s.icon.preserveAspect = true;
            RioUi.Platz(s.icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(KachelB - 30f, 70f));
            s.name = RioUi.Text("Name", s.rt, 22f, RioSchrift.Text, t.sandHell);
            s.name.overflowMode = TextOverflowModes.Ellipsis;
            RioUi.Platz(s.name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(KachelB - 14f, 34f));
            s.zahl = RioUi.Text("Zahl", s.rt, 30f, RioSchrift.Zahl, t.blatt, TextAlignmentOptions.TopRight);
            RioUi.Platz(s.zahl.rectTransform, new Vector2(1f, 1f), new Vector2(-10f, -6f), new Vector2(80f, 36f));
            Leer(s);
            return s;
        }

        void DetailBauen()
        {
            var t = RioUi.T;
            // Ueber dem ganzen Fenster: abdunkeln, mittig das Detail
            _detail = RioUi.Kind("Detail", _fenster);
            RioUi.Strecken(_detail);
            var dunkel = RioUi.Bild("Dunkel", _detail, RioUi.Weiss, new Color(0f, 0f, 0f, 0.5f));
            RioUi.Strecken(dunkel.rectTransform);
            const float b = 940f, h = 600f;
            _detailPanel = RioUi.Panel("Panel", _detail, RioUi.A(t.dunkel, 0.98f), true, true, 20f).rectTransform;
            RioUi.Platz(_detailPanel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(b, h));

            var iconGrund = RioUi.Flaeche("IconGrund", _detailPanel, RioUi.A(t.wald, 0.9f), 14f);
            Oben(iconGrund.rectTransform, 40f, -40f, 280f, 230f);
            _dIcon = RioUi.Bild("Icon", iconGrund.rectTransform, null, t.sandHell);
            _dIcon.preserveAspect = true;
            RioUi.Strecken(_dIcon.rectTransform, 24f);

            _dName = RioUi.Text("Name", _detailPanel, 48f, RioSchrift.Titel, t.sandHell, TextAlignmentOptions.TopLeft);
            Oben(_dName.rectTransform, 350f, -40f, b - 350f - 150f, 60f);
            _dInfo = RioUi.Text("Info", _detailPanel, 27f, RioSchrift.Text, t.sand, TextAlignmentOptions.TopLeft);
            Oben(_dInfo.rectTransform, 352f, -108f, b - 352f - 40f, 110f);
            _dInfo.textWrappingMode = TextWrappingModes.Normal;
            _dInfo.overflowMode = TextOverflowModes.Ellipsis;
            _dWerte = RioUi.Text("Werte", _detailPanel, 26f, RioSchrift.Zahl, t.blatt, TextAlignmentOptions.TopLeft);
            Oben(_dWerte.rectTransform, 352f, -228f, b - 352f - 40f, 40f);

            _dZu = RioUi.Knopf("Zu", _detailPanel, t.erde, null, Icon(Form.Kreuz), 30f, 44f);
            _dZu.rt.anchorMin = _dZu.rt.anchorMax = _dZu.rt.pivot = new Vector2(1f, 1f);
            _dZu.rt.anchoredPosition = new Vector2(-20f, -20f);
            _dZu.rt.sizeDelta = new Vector2(100f, 100f);
            _dZu.klick = DetailZu;

            // Menge: - [Regler] +  ALLE   3 / 5
            _mengeZeile = RioUi.Kind("Menge", _detailPanel);
            Oben(_mengeZeile, 40f, -300f, b - 80f, 104f);
            _minus = RioUi.Knopf("Minus", _mengeZeile, t.wald, "–", null, 54f);
            Links(_minus.rt, 0f, 0f, 104f, 104f);
            _minus.klick = () => _menge = Mathf.Max(1, _menge - 1);
            var spur = RioUi.Balken("Regler", _mengeZeile, out _reglerFuell);
            _regler = spur.rectTransform;
            Links(_regler, 140f, 0f, 380f, 24f);
            _griff = RioUi.Bild("Griff", _regler, RioUi.Kreis, t.sandHell).rectTransform;
            _griff.pivot = new Vector2(0.5f, 0.5f);
            _griff.sizeDelta = new Vector2(62f, 62f);
            _griff.anchoredPosition = Vector2.zero;
            var griffRand = RioUi.Bild("Rand", _griff, RioUi.KreisRand, t.erde);
            RioUi.Strecken(griffRand.rectTransform);
            _plus = RioUi.Knopf("Plus", _mengeZeile, t.wald, "+", null, 50f);
            Links(_plus.rt, 556f, 0f, 104f, 104f);
            _plus.klick = () => _menge = Mathf.Min(DetailMax(), _menge + 1);
            _alle = RioUi.Knopf("Alle", _mengeZeile, t.wald, "ALLE", null, 30f);
            Links(_alle.rt, 680f, 0f, 180f, 104f);
            _alle.klick = () => _menge = Mathf.Max(1, DetailMax());
            _dMenge = RioUi.Text("Zahl", _mengeZeile, 30f, RioSchrift.Zahl, t.sandHell, TextAlignmentOptions.Center);
            RioUi.Platz(_dMenge.rectTransform, new Vector2(0f, 0f), new Vector2(330f - 100f, -40f), new Vector2(200f, 36f));

            _los = RioUi.Knopf("Los", _detailPanel, t.blatt * 0.75f + new Color(0f, 0f, 0f, 0.25f), "NEHMEN", null, 36f);
            _los.rt.anchorMin = _los.rt.anchorMax = _los.rt.pivot = new Vector2(0.5f, 0f);
            _los.rt.anchoredPosition = new Vector2(0f, 40f);
            _los.rt.sizeDelta = new Vector2(b - 80f, 116f);
            _los.klick = DetailLos;

            _detail.gameObject.SetActive(false);
        }

        /// <summary>Oben links verankert: x nach rechts, y (negativ) nach unten.</summary>
        static void Oben(RectTransform rt, float x, float y, float b, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(b, h);
        }

        /// <summary>Links, senkrecht mittig verankert.</summary>
        static void Links(RectTransform rt, float x, float y, float b, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(b, h);
        }
    }
}
