using System.Collections.Generic;
using Rio.Handy;
using Rio.Kampf;
using Rio.Waffenrad;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Rio.Inventar.RioInventarUi;

namespace Rio.Inventar
{
    /// <summary>
    /// Schnellleiste neben dem Waffenrad (solange es offen ist): feste
    /// Slots mit Anzahl (Taschen und getragene Bag) - Heal (tippen oder H:
    /// heilen), Pillen (J), Chick (N), Zigarre (M) - die Drogen geben eine
    /// ruhige Hand -, Bricks (nur Anzeige), und mit Duffelbag die Bag
    /// (tippen oder I: Bag-Fenster; V legt sie mit Animation ab).
    /// Darueber das Bargeld. Die Tasten gelten auch ohne offenes Rad.
    ///
    /// In der Naehe einer liegenden Bag erscheinen unten OEFFNEN (E, das
    /// Bag-Fenster RioBagFenster) und AUFHEBEN (T); haelt der Spieler eine
    /// Waffe, dazu IN TASCHE LEGEN (L): die Waffe geht ohne Menue aus der
    /// Hand in die Bag. Sonst bei einem Lager (RioLager) EINLAGERN / HOLEN
    /// (E / T). E ist die Interact-Taste der Input Actions (F gehoert dem
    /// Dev-Fliegen).
    ///
    /// Benutzen und die Bag-Aktionen laufen ueber RioKonsum (Animation,
    /// Wirkung im passenden Moment); die Leiste haengt es an den Animator
    /// der Figur. Dazu im Developer-Feld der Knopf "Duffelbag spawnen".
    ///
    /// Beruehrungen, die begonnen haben, waehrend die Leiste nicht frei war
    /// (Bag-Fenster, Handy, Animation), zaehlen nie - auch nicht nach dem
    /// Schliessen. So geht kein Tippen durch ein Fenster hindurch.
    ///
    /// Haengt sich an das RioLeben des Spielers: beim Tod RioInventar.Tod,
    /// nach RioInventarDaten.wiederkommen steht er wieder auf.
    ///
    /// Eigene Leinwand (1920 x 1080, Safe Area), kein EventSystem: welcher
    /// Finger was trifft, rechnet die Leiste selbst (wie HUD und Rad).
    /// </summary>
    public class RioSchnellleiste : MonoBehaviour
    {
        const float SlotB = 220f, SlotH = 88f, Luecke = 10f, GeldH = 42f;

        class Feld
        {
            public RectTransform rt;
            public Image icon, balken;
            public TextMeshProUGUI name, zahl;
            public int n = int.MinValue, max = int.MinValue;
        }

        class Knopf
        {
            public RectTransform rt;
            public TextMeshProUGUI text;
            public int a = int.MinValue, b = int.MinValue;
        }

        Canvas _canvas;
        CanvasScaler _skaler;
        RectTransform _wurzel, _sicher, _leiste, _geld;
        TextMeshProUGUI _geldText;
        Feld _heal, _packung, _chick, _zigarre, _brick, _bag;
        Knopf _knopfA, _knopfB, _knopfC;
        int _geldGezeigt = int.MinValue;
        bool _bagGezeigt, _touchGemerkt;
        Rect _sicherGemerkt;
        Vector2Int _schirmGemerkt;
        RioLeben _leben;
        RioLager _lager;
        RioGeldautomat _atm;
        RioDuffelbag _bagNah;
        readonly double[] _touchStart = new double[10];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (FindAnyObjectByType<RioSchnellleiste>() != null) return;
            var go = new GameObject("RioSchnellleiste");
            DontDestroyOnLoad(go);
            go.AddComponent<RioSchnellleiste>();
        }

        void Awake()
        {
            RioInventar.Starten();
            Bauen();
            if (RioDev.Erlaubt) RioDev.Knopf("Inventar", "DUFFELBAG\nSPAWNEN", BagSpawnen);
        }

        /// <summary>Dev: Duffelbag 1,5 m vor dem Spieler auf den Boden.</summary>
        static string BagSpawnen()
        {
            var w = RioKampfStatus.Spieler?.Wurzel;
            if (w == null) return "Keine Spielfigur";
            var vor = Vorne(w);
            RioInventar.BagErzeugen(RioDuffelbag.Boden(w.position + vor * 1.5f, w), Quaternion.LookRotation(-vor, Vector3.up));
            return "Duffelbag gespawnt";
        }

        internal static Vector3 Vorne(Transform w)
        {
            Vector3 vor = w.forward;
            vor.y = 0f;
            if (vor.sqrMagnitude < 0.01f) vor = Vector3.forward;
            return vor.normalized;
        }

        void OnDestroy()
        {
            if (_leben != null) _leben.Gestorben -= Gestorben;
        }

        // ------------------------------------------------ jedes Bild

        void Update()
        {
            Anordnen();
            var st = RioKampfStatus.Spieler;
            var w = st?.Wurzel;
            if (w == null)
            {
                Zeigen(_leiste, false);
                Zeigen(_knopfA.rt, false);
                Zeigen(_knopfB.rt, false);
                Zeigen(_knopfC.rt, false);
                TouchesMerken(false, false, null);
                return;
            }
            LebenHaken(w);
            var inv = RioWaffenInventar.Spieler;
            if (inv != null && inv.Grenze != RioInventar.WaffenSlots) inv.Grenze = RioInventar.WaffenSlots;

            // Bag-Fenster offen (oder gerade zu): es hat die Eingabe
            bool frei = !RioKampfEingabe.Gesperrt && !RioHandy.IstOffen && !RioBagFenster.IstOffen
                        && !RioKonsum.Aktiv && _leben != null && _leben.Lebt;
            bool rad = RioWaffenrad.IstOffen && frei;
            Zeigen(_leiste, rad);
            if (rad) LeisteSetzen();

            // In der Naehe: erst eine liegende Bag, sonst ein Lager
            Vector3 p = w.position;
            _bagNah = frei && !rad ? RioDuffelbag.Naechste(p) : null;
            _lager = frei && !rad && _bagNah == null ? RioLager.Naechstes(p) : null;
            _atm = frei && !rad && _bagNah == null && _lager == null ? RioGeldautomat.Naechster(p) : null;
            KnoepfeSetzen();
            if (_atm != null && Gamepad.current?.buttonWest.wasPressedThisFrame == true) AktionA();

            if (frei) Tasten(w);
            TouchesMerken(frei, rad, w);
        }

        void LebenHaken(Transform w)
        {
            if (_leben != null) return;
            _leben = w.GetComponentInParent<RioLeben>();
            if (_leben == null)
            {
                _leben = w.gameObject.AddComponent<RioLeben>();
                _leben.zielhilfe = false;
            }
            if (_leben.wiederkommen <= 0f) _leben.wiederkommen = RioInventarDaten.Da.wiederkommen;
            _leben.Gestorben += Gestorben;
            RioKonsum.Anhaengen(FigurAnimator(w), _leben);
        }

        /// <summary>Der Animator der Figur, am liebsten der mit der Ebene Konsum.</summary>
        static Animator FigurAnimator(Transform w)
        {
            Animator erster = null;
            foreach (var a in w.GetComponentsInChildren<Animator>())
            {
                if (a.runtimeAnimatorController == null || !a.isHuman) continue;
                if (a.GetLayerIndex(RioKonsumNamen.Ebene) >= 0) return a;
                if (erster == null) erster = a;
            }
            return erster;
        }

        void Gestorben(RioTreffer t) => RioInventar.Tod();

        void Tasten(Transform w)
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            bool rad = RioWaffenrad.IstOffen;
            if (kb.hKey.wasPressedThisFrame) RioInventar.Heilen(_leben);
            if (kb.jKey.wasPressedThisFrame) RioInventar.Konsumieren(RioGut.Packung);
            if (kb.nKey.wasPressedThisFrame) RioInventar.Konsumieren(RioGut.Chick);
            if (kb.mKey.wasPressedThisFrame) RioInventar.Konsumieren(RioGut.Zigarre);
            if (kb.vKey.wasPressedThisFrame && RioInventar.HatBag) RioInventar.BagAblegen();
            if (kb.iKey.wasPressedThisFrame && RioInventar.HatBag) RioBagFenster.Oeffnen(RioInventar.GetrageneBag);
            if (kb.eKey.wasPressedThisFrame && !rad) AktionA();
            if (kb.tKey.wasPressedThisFrame && !rad) AktionB();
            if (kb.lKey.wasPressedThisFrame && !rad) AktionC();
        }

        /// <summary>
        /// Tippen: jeder neue Finger (am Startpunkt), die Maus nur mit
        /// freiem Zeiger. Jede Beruehrung wird gemerkt, auch wenn die Leiste
        /// nicht frei ist - wer im Bag-Fenster tippt, loest hier nach dem
        /// Schliessen nichts aus.
        /// </summary>
        void TouchesMerken(bool frei, bool rad, Transform w)
        {
            var schirm = Touchscreen.current;
            if (schirm != null)
            {
                var touches = schirm.touches;
                int n = Mathf.Min(touches.Count, _touchStart.Length);
                for (int i = 0; i < n; i++)
                {
                    double start = touches[i].startTime.ReadValue();
                    if (start <= 0 || start == _touchStart[i]) continue;
                    _touchStart[i] = start;
                    if (frei) Tippen(touches[i].startPosition.ReadValue(), rad, w);
                }
            }
            var maus = Mouse.current;
            if (frei && maus != null && Cursor.lockState != CursorLockMode.Locked && maus.leftButton.wasPressedThisFrame)
                Tippen(maus.position.ReadValue(), rad, w);
        }

        void Tippen(Vector2 pos, bool rad, Transform w)
        {
            if (rad)
            {
                if (Trifft(_heal.rt, pos)) RioInventar.Heilen(_leben);
                else if (Trifft(_packung.rt, pos)) RioInventar.Konsumieren(RioGut.Packung);
                else if (Trifft(_chick.rt, pos)) RioInventar.Konsumieren(RioGut.Chick);
                else if (Trifft(_zigarre.rt, pos)) RioInventar.Konsumieren(RioGut.Zigarre);
                else if (RioInventar.HatBag && Trifft(_bag.rt, pos)) RioBagFenster.Oeffnen(RioInventar.GetrageneBag);
                return;
            }
            if (Trifft(_knopfA.rt, pos)) AktionA();
            else if (Trifft(_knopfB.rt, pos)) AktionB();
            else if (Trifft(_knopfC.rt, pos)) AktionC();
        }

        /// <summary>E: liegende Bag oeffnen, sonst ins Lager.</summary>
        void AktionA()
        {
            if (_bagNah != null) RioBagFenster.Oeffnen(_bagNah);
            else if (_lager != null) _lager.Einlagern();
            else if (_atm != null) _atm.Oeffnen(_leben);
        }

        /// <summary>T: liegende Bag aufheben, sonst aus dem Lager holen.</summary>
        void AktionB()
        {
            if (_bagNah != null) RioInventar.BagAufheben(_bagNah);
            else if (_lager != null) _lager.Auslagern();
        }

        /// <summary>L: die Waffe in der Hand direkt in die liegende Bag (ohne Menue).</summary>
        void AktionC()
        {
            if (_bagNah != null && HaeltWaffe) RioInventar.HandInBag(_bagNah);
        }

        /// <summary>Haelt eine echte Waffe (nicht die Faust) in der Hand.</summary>
        static bool HaeltWaffe
        {
            get
            {
                var inv = RioWaffenInventar.Spieler;
                return inv != null && inv.Aktuell != null && inv.Aktuell != inv.Faust;
            }
        }

        // ------------------------------------------------ Anzeige

        void LeisteSetzen()
        {
            // Rechts neben dem Rad
            float r = RioWaffenrad.Radius > 1f ? RioWaffenrad.Radius : 380f;
            _leiste.anchoredPosition = new Vector2(r + 36f, 0f);

            bool touch = Touchscreen.current != null;
            if (touch != _touchGemerkt)
            {
                _touchGemerkt = touch;
                _heal.name.text = touch ? "HEAL" : "HEAL   [H]";
                _packung.name.text = touch ? "PILLEN" : "PILLEN   [J]";
                _chick.name.text = touch ? "CHICK" : "CHICK   [N]";
                _zigarre.name.text = touch ? "ZIGARRE" : "ZIGARRE   [M]";
                _bag.name.text = touch ? "BAG ÖFFNEN" : "BAG ÖFFNEN   [I]";
            }

            FeldSetzen(_heal, RioInventar.Heals, RioInventar.Max(RioGut.Heal));
            FeldSetzen(_packung, RioInventar.Packungen, RioInventar.Max(RioGut.Packung));
            FeldSetzen(_chick, RioInventar.Anzahl(RioGut.Chick), RioInventar.Max(RioGut.Chick));
            FeldSetzen(_zigarre, RioInventar.Anzahl(RioGut.Zigarre), RioInventar.Max(RioGut.Zigarre));
            FeldSetzen(_brick, RioInventar.Bricks, RioInventar.Max(RioGut.Brick));
            // Wirkdauer der ruhigen Hand: unter allen drei Drogen
            float rausch = RioInventar.RauschAnteil;
            _packung.balken.fillAmount = rausch;
            _chick.balken.fillAmount = rausch;
            _zigarre.balken.fillAmount = rausch;

            bool bag = RioInventar.HatBag;
            if (bag != _bagGezeigt)
            {
                _bagGezeigt = bag;
                _bag.rt.gameObject.SetActive(bag);
                LeisteHoehe();
            }
            if (bag)
            {
                var b = RioInventar.GetrageneBag;
                int drin = b.waffen.Count;
                foreach (var g in RioInventar.Gueter) drin += b.Anzahl(g);
                FeldSetzen(_bag, drin, -1);
            }

            int geld = RioInventar.Bargeld;
            if (geld != _geldGezeigt)
            {
                _geldGezeigt = geld;
                _geldText.text = "Bargeld  " + RioGeld.Text(geld);
            }
        }

        static void FeldSetzen(Feld f, int n, int max)
        {
            if (n == f.n && max == f.max) return;
            f.n = n;
            f.max = max;
            // Bag-Feld: was drin ist statt Anzahl / Limit
            f.zahl.text = max < 0 ? (n == 0 ? "leer" : n + " drin") : n + " / " + max;
            f.zahl.fontSize = max < 0 ? 24 : 30;
            var c = f.icon.color;
            c.a = n > 0 || max < 0 ? 1f : 0.35f;
            f.icon.color = c;
        }

        const float KnopfB = 300f, KnopfY = 124f;

        void KnoepfeSetzen()
        {
            if (_bagNah != null)
            {
                bool touch = Touchscreen.current != null;
                bool hand = HaeltWaffe;
                Zeigen(_knopfA.rt, true);
                Zeigen(_knopfB.rt, true);
                Zeigen(_knopfC.rt, hand);
                // Mit Waffe in der Hand drei Knoepfe nebeneinander
                float x = hand ? KnopfB + 16f : (KnopfB + 16f) * 0.5f;
                _knopfA.rt.anchoredPosition = new Vector2(-x, KnopfY);
                _knopfB.rt.anchoredPosition = new Vector2(hand ? 0f : x, KnopfY);
                _knopfC.rt.anchoredPosition = new Vector2(x, KnopfY);
                KnopfText(_knopfA, -1, 0, touch ? "ÖFFNEN" : "ÖFFNEN   [E]");
                KnopfText(_knopfB, -1, 0, touch ? "AUFHEBEN" : "AUFHEBEN   [T]");
                if (hand) KnopfText(_knopfC, -1, 0, touch ? "IN TASCHE LEGEN" : "IN TASCHE   [L]");
                return;
            }
            Zeigen(_knopfC.rt, false);
            if (_lager != null)
            {
                bool touch = Touchscreen.current != null;
                Zeigen(_knopfA.rt, true);
                Zeigen(_knopfB.rt, true);
                _knopfA.rt.anchoredPosition = new Vector2(-(KnopfB + 16f) * 0.5f, KnopfY);
                _knopfB.rt.anchoredPosition = new Vector2((KnopfB + 16f) * 0.5f, KnopfY);
                int mit = RioInventar.Bricks, drin = _lager.bricks;
                if (mit != _knopfA.a || _knopfA.b != 1)
                    KnopfText(_knopfA, mit, 1, "EINLAGERN " + mit + (touch ? "" : "   [E]"));
                if (drin != _knopfB.a)
                    KnopfText(_knopfB, drin, 1, "HOLEN " + drin + (touch ? "" : "   [T]"));
                return;
            }
            Zeigen(_knopfA.rt, _atm != null);
            Zeigen(_knopfB.rt, false);
            if (_atm != null)
            {
                _knopfA.rt.anchoredPosition = new Vector2(0, KnopfY);
                KnopfText(_knopfA, -2, 0, Touchscreen.current != null ? "Use ATM" :
                    Gamepad.current != null ? "Use ATM   [X]" : "Use ATM   [E]");
                return;
            }
            _knopfA.a = _knopfB.a = int.MinValue;
        }

        static void KnopfText(Knopf k, int a, int b, string text)
        {
            if (k.a == a && k.b == b && k.text.text == text) return;
            k.a = a;
            k.b = b;
            k.text.text = text;
        }

        void Anordnen()
        {
            var schirm = new Vector2Int(Screen.width, Screen.height);
            if (Rio.Ui.RioSafeArea.Pixel == _sicherGemerkt && schirm == _schirmGemerkt) return;
            _sicherGemerkt = Rio.Ui.RioSafeArea.Pixel;
            _schirmGemerkt = schirm;
            var r = Rio.Ui.RioSafeArea.Pixel;
            _sicher.anchorMin = new Vector2(r.xMin / Mathf.Max(1, schirm.x), r.yMin / Mathf.Max(1, schirm.y));
            _sicher.anchorMax = new Vector2(r.xMax / Mathf.Max(1, schirm.x), r.yMax / Mathf.Max(1, schirm.y));
        }

        // ------------------------------------------------ Aufbau

        void Bauen()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 205;   // ueber dem Waffenrad (200)
            _skaler = gameObject.AddComponent<CanvasScaler>();
            _skaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _skaler.referenceResolution = new Vector2(1920f, 1080f);
            _skaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _wurzel = (RectTransform)transform;

            _sicher = new GameObject("Sicher", typeof(RectTransform)).GetComponent<RectTransform>();
            _sicher.SetParent(_wurzel, false);
            _sicher.anchorMin = Vector2.zero;
            _sicher.anchorMax = Vector2.one;
            _sicher.offsetMin = _sicher.offsetMax = Vector2.zero;

            var rund = Rund();

            // Leiste: Spalte rechts neben dem Rad, mittig
            _leiste = Kind("Leiste", _sicher);
            _leiste.anchorMin = _leiste.anchorMax = new Vector2(0.5f, 0.5f);
            _leiste.pivot = new Vector2(0f, 0.5f);

            _geld = Flaeche("Bargeld", _leiste, rund, A(Erdbraun, 0.92f));
            _geldText = Schrift("Text", _geld, 20, FontStyle.Bold, TextAnchor.MiddleCenter, SandHell);
            Strecken((RectTransform)_geldText.transform);

            _heal = FeldBauen("Heal", rund, Icon(Form.Heal));
            _packung = FeldBauen("Packung", rund, Icon(Form.Packung));
            _chick = FeldBauen("Chick", rund, Icon(Form.Chick));
            _zigarre = FeldBauen("Zigarre", rund, Icon(Form.Zigarre));
            _brick = FeldBauen("Bricks", rund, Icon(Form.Brick));
            _brick.name.text = "BRICKS";
            _bag = FeldBauen("Bag", rund, Icon(Form.Bag));
            _bag.rt.gameObject.SetActive(false);
            _touchGemerkt = !(Touchscreen.current != null);   // erzwingt die Namen beim ersten Mal
            LeisteHoehe();
            _leiste.gameObject.SetActive(false);

            // Knoepfe unten in der Mitte (Lager, Bag)
            _knopfA = KnopfBauen("AktionA", rund);
            _knopfB = KnopfBauen("AktionB", rund);
            _knopfC = KnopfBauen("AktionC", rund);
        }

        /// <summary>Felder untereinander, die Leiste so hoch wie noetig.</summary>
        void LeisteHoehe()
        {
            var felder = new List<RectTransform> { _geld, _heal.rt, _packung.rt, _chick.rt, _zigarre.rt, _brick.rt };
            if (RioInventar.HatBag) felder.Add(_bag.rt);
            float h = 0f;
            foreach (var f in felder) h += (f == _geld ? GeldH : SlotH) + Luecke;
            h -= Luecke;
            _leiste.sizeDelta = new Vector2(SlotB, h);
            float y = 0f;
            foreach (var f in felder)
            {
                float fh = f == _geld ? GeldH : SlotH;
                f.anchorMin = f.anchorMax = new Vector2(0f, 1f);
                f.pivot = new Vector2(0f, 1f);
                f.sizeDelta = new Vector2(SlotB, fh);
                f.anchoredPosition = new Vector2(0f, -y);
                y += fh + Luecke;
            }
        }

        Feld FeldBauen(string name, Sprite rund, Sprite icon)
        {
            var f = new Feld();
            f.rt = Flaeche(name, _leiste, rund, A(Dunkelgruen, 0.92f));
            var leiste = Flaeche("Leiste", f.rt, null, Waldgruen);
            leiste.anchorMin = new Vector2(0f, 0f);
            leiste.anchorMax = new Vector2(0f, 1f);
            leiste.pivot = new Vector2(0f, 0.5f);
            leiste.sizeDelta = new Vector2(6f, -16f);
            leiste.anchoredPosition = new Vector2(4f, 0f);
            var bild = Flaeche("Icon", f.rt, icon, Sand);
            bild.anchorMin = bild.anchorMax = new Vector2(0f, 0.5f);
            bild.pivot = new Vector2(0f, 0.5f);
            bild.sizeDelta = new Vector2(58f, 58f);
            bild.anchoredPosition = new Vector2(18f, 0f);
            f.icon = bild.GetComponent<Image>();
            f.icon.preserveAspect = true;
            f.name = Schrift("Name", f.rt, 15, FontStyle.Bold, TextAnchor.UpperLeft, A(Sand, 0.8f));
            Platz((RectTransform)f.name.transform, new Vector2(0f, 1f), new Vector2(90f, -12f), new Vector2(124f, 22f), new Vector2(0f, 1f));
            f.zahl = Schrift("Zahl", f.rt, 30, FontStyle.Bold, TextAnchor.LowerLeft, SandHell);
            Platz((RectTransform)f.zahl.transform, new Vector2(0f, 0f), new Vector2(90f, 10f), new Vector2(124f, 40f), new Vector2(0f, 0f));
            // Wirkdauer (nur Packung): duenner Balken unten
            var spur = Flaeche("Balken", f.rt, null, Blattgruen);
            spur.anchorMin = new Vector2(0f, 0f);
            spur.anchorMax = new Vector2(1f, 0f);
            spur.pivot = new Vector2(0.5f, 0f);
            spur.sizeDelta = new Vector2(-24f, 4f);
            spur.anchoredPosition = new Vector2(3f, 4f);
            f.balken = spur.GetComponent<Image>();
            f.balken.sprite = Weiss();
            f.balken.type = Image.Type.Filled;
            f.balken.fillMethod = Image.FillMethod.Horizontal;
            f.balken.fillAmount = 0f;
            return f;
        }

        Knopf KnopfBauen(string name, Sprite rund)
        {
            var k = new Knopf();
            k.rt = Flaeche(name, _sicher, rund, A(Erdbraun, 0.94f));
            k.rt.anchorMin = k.rt.anchorMax = new Vector2(0.5f, 0f);
            k.rt.pivot = new Vector2(0.5f, 0f);
            // 120 hoch: Touch-Mindestgroesse (48 dp auf dem Handy)
            k.rt.sizeDelta = new Vector2(KnopfB, 120f);
            var leiste = Flaeche("Leiste", k.rt, null, Waldgruen);
            leiste.anchorMin = new Vector2(0f, 0f);
            leiste.anchorMax = new Vector2(0f, 1f);
            leiste.pivot = new Vector2(0f, 0.5f);
            leiste.sizeDelta = new Vector2(6f, -16f);
            leiste.anchoredPosition = new Vector2(4f, 0f);
            k.text = Schrift("Text", k.rt, 22, FontStyle.Bold, TextAnchor.MiddleCenter, SandHell);
            Strecken((RectTransform)k.text.transform);
            k.rt.gameObject.SetActive(false);
            return k;
        }
    }
}
