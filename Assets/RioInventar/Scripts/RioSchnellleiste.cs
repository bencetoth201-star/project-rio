using System.Collections.Generic;
using Rio.Handy;
using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Rio.Inventar.RioInventarUi;

namespace Rio.Inventar
{
    /// <summary>
    /// Schnellleiste neben dem Waffenrad (solange es offen ist): feste
    /// Slots mit Anzahl (Taschen und getragene Bag) - Heal (tippen oder H:
    /// heilen), Packung (tippen oder J: konsumieren, kurz mehr Ausdauer),
    /// Bricks (nur Anzeige), und mit Duffelbag die Bag (tippen oder I:
    /// Bag-Fenster; V legt sie direkt ab). Darueber das Bargeld.
    ///
    /// In der Naehe einer liegenden Bag erscheinen unten OEFFNEN (E, das
    /// Bag-Fenster RioBagFenster) und AUFHEBEN (T), sonst bei einem Lager
    /// (RioLager) EINLAGERN / HOLEN (E / T). E ist die Interact-Taste der
    /// Input Actions (F gehoert dem Dev-Fliegen).
    ///
    /// Heal und Packung laufen ueber RioKonsum (Animation, Wirkung im
    /// passenden Moment); die Leiste haengt es an den Animator der Figur.
    /// Dazu im Developer-Feld der Knopf "Duffelbag spawnen".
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
            public Text name, zahl;
            public int n = int.MinValue, max = int.MinValue;
        }

        class Knopf
        {
            public RectTransform rt;
            public Text text;
            public int a = int.MinValue, b = int.MinValue;
        }

        Canvas _canvas;
        CanvasScaler _skaler;
        RectTransform _wurzel, _sicher, _leiste, _geld;
        Text _geldText;
        Feld _heal, _packung, _brick, _bag;
        Knopf _knopfA, _knopfB;
        Text _meldung;
        float _meldungAb = -99f;
        int _geldGezeigt = int.MinValue;
        bool _bagGezeigt, _touchGemerkt;
        Rect _sicherGemerkt;
        Vector2Int _schirmGemerkt;
        RioLeben _leben;
        RioLager _lager;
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
            RioInventar.BagErzeugen(Boden(w.position + vor * 1.5f), Quaternion.LookRotation(-vor, Vector3.up));
            return "Duffelbag gespawnt";
        }

        internal static Vector3 Vorne(Transform w)
        {
            Vector3 vor = w.forward;
            vor.y = 0f;
            if (vor.sqrMagnitude < 0.01f) vor = Vector3.forward;
            return vor.normalized;
        }

        /// <summary>Der Boden unter einem Punkt (sonst der Punkt selbst).</summary>
        internal static Vector3 Boden(Vector3 ort)
        {
            if (Physics.Raycast(ort + Vector3.up * 1.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point;
            return ort;
        }

        void OnEnable() => RioInventar.Meldung += Melden;
        void OnDisable() => RioInventar.Meldung -= Melden;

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
                MeldungZeichnen();
                return;
            }
            LebenHaken(w);
            var inv = RioWaffenInventar.Spieler;
            if (inv != null && inv.Grenze != RioInventar.WaffenSlots) inv.Grenze = RioInventar.WaffenSlots;

            // Bag-Fenster offen (oder gerade zu): es hat die Eingabe
            bool frei = !RioKampfEingabe.Gesperrt && !RioHandy.IstOffen && !RioBagFenster.IstOffen
                        && !RioBagFenster.GeradeZu && _leben != null && _leben.Lebt;
            bool rad = RioWaffenrad.IstOffen && frei;
            Zeigen(_leiste, rad);
            if (rad) LeisteSetzen();

            // In der Naehe: erst eine liegende Bag, sonst ein Lager
            Vector3 p = w.position;
            _bagNah = frei && !rad ? RioDuffelbag.Naechste(p) : null;
            _lager = frei && !rad && _bagNah == null ? RioLager.Naechstes(p) : null;
            KnoepfeSetzen();

            if (frei) Eingabe(rad, w);
            MeldungZeichnen();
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

        void Eingabe(bool rad, Transform w)
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.hKey.wasPressedThisFrame) RioInventar.Heilen(_leben);
                if (kb.jKey.wasPressedThisFrame) RioInventar.Konsumieren();
                if (kb.vKey.wasPressedThisFrame && RioInventar.HatBag) BagAblegen(w);
                if (kb.iKey.wasPressedThisFrame && RioInventar.HatBag) RioBagFenster.Oeffnen(RioInventar.GetrageneBag);
                if (kb.eKey.wasPressedThisFrame && !rad) AktionA();
                if (kb.tKey.wasPressedThisFrame && !rad) AktionB();
            }

            // Tippen: jeder neue Finger, die Maus nur mit freiem Zeiger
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
                    Tippen(touches[i].startPosition.ReadValue(), rad, w);
                }
            }
            var maus = Mouse.current;
            if (maus != null && Cursor.lockState != CursorLockMode.Locked && maus.leftButton.wasPressedThisFrame)
                Tippen(maus.position.ReadValue(), rad, w);
        }

        void Tippen(Vector2 pos, bool rad, Transform w)
        {
            if (rad)
            {
                if (Trifft(_heal.rt, pos)) RioInventar.Heilen(_leben);
                else if (Trifft(_packung.rt, pos)) RioInventar.Konsumieren();
                else if (RioInventar.HatBag && Trifft(_bag.rt, pos)) RioBagFenster.Oeffnen(RioInventar.GetrageneBag);
                return;
            }
            if (Trifft(_knopfA.rt, pos)) AktionA();
            else if (Trifft(_knopfB.rt, pos)) AktionB();
        }

        /// <summary>E: liegende Bag oeffnen, sonst ins Lager.</summary>
        void AktionA()
        {
            if (_bagNah != null) RioBagFenster.Oeffnen(_bagNah);
            else if (_lager != null) _lager.Einlagern();
        }

        /// <summary>T: liegende Bag aufheben, sonst aus dem Lager holen.</summary>
        void AktionB()
        {
            if (_bagNah != null) RioInventar.BagAufheben(_bagNah);
            else if (_lager != null) _lager.Auslagern();
        }

        /// <summary>Bag vor die Fuesse, auf den Boden darunter.</summary>
        void BagAblegen(Transform w)
        {
            var vor = Vorne(w);
            RioInventar.BagAblegen(Boden(w.position + vor * 0.7f), Quaternion.LookRotation(vor, Vector3.up));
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
                _packung.name.text = touch ? "PACKUNG" : "PACKUNG   [J]";
                _bag.name.text = touch ? "BAG ÖFFNEN" : "BAG ÖFFNEN   [I]";
            }

            FeldSetzen(_heal, RioInventar.Heals, RioInventar.Max(RioGut.Heal));
            FeldSetzen(_packung, RioInventar.Packungen, RioInventar.Max(RioGut.Packung));
            FeldSetzen(_brick, RioInventar.Bricks, RioInventar.Max(RioGut.Brick));
            _packung.balken.fillAmount = RioInventar.RauschAnteil;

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
                FeldSetzen(_bag, b.heals + b.packungen + b.bricks + b.waffen.Count, -1);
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

        void KnoepfeSetzen()
        {
            if (_bagNah != null)
            {
                bool touch = Touchscreen.current != null;
                Zeigen(_knopfA.rt, true);
                Zeigen(_knopfB.rt, true);
                _knopfA.rt.anchoredPosition = new Vector2(-145f, 150f);
                _knopfB.rt.anchoredPosition = new Vector2(145f, 150f);
                KnopfText(_knopfA, -1, 0, touch ? "ÖFFNEN" : "ÖFFNEN   [E]");
                KnopfText(_knopfB, -1, 0, touch ? "AUFHEBEN" : "AUFHEBEN   [T]");
                return;
            }
            if (_lager != null)
            {
                bool touch = Touchscreen.current != null;
                Zeigen(_knopfA.rt, true);
                Zeigen(_knopfB.rt, true);
                _knopfA.rt.anchoredPosition = new Vector2(-145f, 150f);
                _knopfB.rt.anchoredPosition = new Vector2(145f, 150f);
                int mit = RioInventar.Bricks, drin = _lager.bricks;
                if (mit != _knopfA.a || _knopfA.b != 1)
                    KnopfText(_knopfA, mit, 1, "EINLAGERN " + mit + (touch ? "" : "   [E]"));
                if (drin != _knopfB.a)
                    KnopfText(_knopfB, drin, 1, "HOLEN " + drin + (touch ? "" : "   [T]"));
                return;
            }
            Zeigen(_knopfA.rt, false);
            Zeigen(_knopfB.rt, false);
            _knopfA.a = _knopfB.a = int.MinValue;
        }

        static void KnopfText(Knopf k, int a, int b, string text)
        {
            if (k.a == a && k.b == b && k.text.text == text) return;
            k.a = a;
            k.b = b;
            k.text.text = text;
        }

        void Melden(string text)
        {
            _meldung.text = text;
            _meldungAb = Time.unscaledTime;
        }

        void MeldungZeichnen()
        {
            float alter = Time.unscaledTime - _meldungAb;
            bool an = alter < 2.6f;
            Zeigen(_meldung, an);
            if (!an) return;
            var c = _meldung.color;
            c.a = alter < 2f ? 1f : 1f - (alter - 2f) / 0.6f;
            _meldung.color = c;
        }

        void Anordnen()
        {
            var schirm = new Vector2Int(Screen.width, Screen.height);
            if (Screen.safeArea == _sicherGemerkt && schirm == _schirmGemerkt) return;
            _sicherGemerkt = Screen.safeArea;
            _schirmGemerkt = schirm;
            var r = Screen.safeArea;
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
            _skaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Shrink;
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

            _meldung = Schrift("Meldung", _sicher, 26, FontStyle.Bold, TextAnchor.MiddleCenter, Sand);
            var mrt = (RectTransform)_meldung.transform;
            mrt.anchorMin = mrt.anchorMax = new Vector2(0.5f, 0f);
            mrt.pivot = new Vector2(0.5f, 0f);
            mrt.sizeDelta = new Vector2(1200f, 40f);
            mrt.anchoredPosition = new Vector2(0f, 250f);
            _meldung.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            _meldung.gameObject.SetActive(false);
        }

        /// <summary>Felder untereinander, die Leiste so hoch wie noetig.</summary>
        void LeisteHoehe()
        {
            var felder = new List<RectTransform> { _geld, _heal.rt, _packung.rt, _brick.rt };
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
            k.rt.sizeDelta = new Vector2(270f, 88f);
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
