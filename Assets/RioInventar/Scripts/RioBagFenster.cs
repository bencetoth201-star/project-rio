using System;
using System.Collections.Generic;
using Rio.Handy;
using Rio.Kampf;
using Rio.Player;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Rio.Inventar.RioInventarUi;

namespace Rio.Inventar
{
    /// <summary>
    /// Das Bag-Fenster: Inhalt einer Duffelbag mit Nehmen und Reinlegen.
    ///
    /// Auf geht es ueber die Schnellleiste: neben einer liegenden Bag der
    /// Knopf OEFFNEN (E), die getragene Bag ueber ihr Feld in der Leiste
    /// oder I. Zu: X, SCHLIESSEN, Escape, Backspace (Android: Zurueck),
    /// Gamepad B; von selbst, wenn man sich von der liegenden Bag entfernt,
    /// stirbt oder das Handy aufmacht.
    ///
    /// Zeilen Heals, Drogen, Bricks: links was man selbst hat (getragen: nur
    /// die Taschen), rechts die Bag; NEHMEN und REINLEGEN je eins. Waffen:
    /// links das Waffenrad, rechts die Bag - Tippen verschiebt. Unten
    /// AUFHEBEN (T) bzw. ABLEGEN (V). Alles bucht RioInventar paarweise
    /// um (erst abziehen, dann dazu), so geht nichts verloren und nichts
    /// doppelt.
    ///
    /// Waehrenddessen: kein Schiessen, kein Rad (RioKampfEingabe.Gesperrt),
    /// nur Gehen, kein Umsehen, Zeiger frei - wie beim Handy. Eigene
    /// Leinwand ueber der Schnellleiste (1920 x 1080, Safe Area), Knoepfe
    /// mindestens 88 hoch, kein EventSystem.
    /// </summary>
    public class RioBagFenster : MonoBehaviour
    {
        /// <summary>Ist das Fenster offen?</summary>
        public static bool IstOffen => _da != null && _da._bag != null;

        /// <summary>In diesem Bild zugegangen (die Taste soll nicht gleich wieder oeffnen).</summary>
        public static bool GeradeZu => _da != null && _da._zuBild == Time.frameCount;

        const float Breite = 1200f, Hoehe = 820f, Rand = 36f, KopfH = 88f, ZeileH = 100f, KnopfH = 88f;
        const float KachelB = 122f, KachelH = 92f, KachelLuecke = 10f;
        const int Spalten = 4, Kacheln = 8;

        static RioBagFenster _da;

        class Knopf
        {
            public RectTransform rt;
            public Image bild;
            public Text text;
            public Color farbe;
            public Action klick;
        }

        class Zeile
        {
            public RioGut gut;
            public Text du, bag;
            public Knopf nehmen, rein;
        }

        class Kachel
        {
            public Knopf k;
            public Image icon;
            public Text name;
        }

        Canvas _canvas;
        RectTransform _wurzel, _sicher, _fenster, _dunkel;
        Text _unter, _linksTitel, _rechtsTitel, _radTitel, _bagTitel, _hinweis, _leer;
        Knopf _zu, _haupt, _schliessen;
        readonly Zeile[] _zeilen = new Zeile[3];
        readonly Kachel[] _radKacheln = new Kachel[Kacheln], _bagKacheln = new Kachel[Kacheln];
        readonly List<Knopf> _knoepfe = new List<Knopf>();
        readonly List<RioWaffenInventar.Eintrag> _rad = new List<RioWaffenInventar.Eintrag>();
        readonly double[] _touchStart = new double[10];

        RioDuffelbag _bag;
        Transform _spielerGemerkt;
        RioLeben _leben;
        ThirdPersonCamera _kam;
        bool _gesperrt, _kamLock, _warGefangen, _touchGemerkt;
        int _stand = int.MinValue, _aufBild = -1, _zuBild = -1;
        Knopf _gedrueckt;
        float _gedruecktAb = -99f, _hinweisAb = -99f;
        string _meldung = "";
        const string HinweisTouch = "Waffe antippen: ins Rad bzw. in die Bag";
        const string HinweisMaus = "Waffe anklicken: ins Rad bzw. in die Bag";
        Rect _sicherGemerkt;
        Vector2Int _schirmGemerkt;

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

        void OnEnable() => RioInventar.Meldung += Hinweis;
        void OnDisable() => RioInventar.Meldung -= Hinweis;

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
                RioInventar.Melden("Erst fertig konsumieren");
                return;
            }
            if (RioHandy.IstOffen) return;
            _bag = bag;
            _stand = int.MinValue;
            _aufBild = Time.frameCount;
            _meldung = "";
            _hinweisAb = -99f;
            // Finger, die schon liegen (der Tipp, der geoeffnet hat), zaehlen nicht
            var schirm = Touchscreen.current;
            if (schirm != null)
            {
                var touches = schirm.touches;
                for (int i = 0; i < Mathf.Min(touches.Count, _touchStart.Length); i++)
                    _touchStart[i] = touches[i].startTime.ReadValue();
            }
            _wurzel.gameObject.SetActive(true);
            SperreAn();
            Anzeigen();
        }

        void Zu()
        {
            if (_bag == null && !_gesperrt) return;
            _bag = null;
            _zuBild = Time.frameCount;
            _gedrueckt = null;
            if (_wurzel != null) _wurzel.gameObject.SetActive(false);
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
            Anordnen();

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

            Eingabe(w);
            if (_bag == null) return;
            Anzeigen();
            Druckbild();
        }

        void LateUpdate()
        {
            // Mit Maus bleibt der Zeiger frei, damit man klicken kann (wie beim Handy)
            if (_bag != null) ZeigerFrei();
        }

        static float Sq(float x) => x * x;

        void Eingabe(Transform w)
        {
            // Das Bild, in dem geoeffnet wurde, zaehlt nicht (E, Klick, Tipp)
            if (Time.frameCount == _aufBild) return;
            bool getragen = RioInventar.Getragen(_bag);

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame
                    || kb.eKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame)
                {
                    Zu();
                    return;
                }
                if (kb.tKey.wasPressedThisFrame && !getragen) Aufheben();
                else if (kb.vKey.wasPressedThisFrame && getragen) Ablegen(w);
            }
            var pad = Gamepad.current;
            if (pad != null && pad.buttonEast.wasPressedThisFrame)
            {
                Zu();
                return;
            }

            // Tippen: jeder neue Finger; Maus mit freiem Zeiger
            var schirm = Touchscreen.current;
            if (schirm != null)
            {
                var touches = schirm.touches;
                int n = Mathf.Min(touches.Count, _touchStart.Length);
                for (int i = 0; i < n && _bag != null; i++)
                {
                    double start = touches[i].startTime.ReadValue();
                    if (start <= 0 || start == _touchStart[i]) continue;
                    _touchStart[i] = start;
                    Tippen(touches[i].startPosition.ReadValue());
                }
            }
            var maus = Mouse.current;
            if (_bag != null && maus != null && Cursor.lockState != CursorLockMode.Locked && maus.leftButton.wasPressedThisFrame)
                Tippen(maus.position.ReadValue());
        }

        void Tippen(Vector2 pos)
        {
            foreach (var k in _knoepfe)
            {
                if (k.klick == null || !Trifft(k.rt, pos)) continue;
                _gedrueckt = k;
                _gedruecktAb = Time.unscaledTime;
                _stand = int.MinValue;
                k.klick();
                return;
            }
        }

        void Aufheben()
        {
            if (_bag != null) RioInventar.BagAufheben(_bag);
            _stand = int.MinValue;
        }

        void Ablegen(Transform w)
        {
            if (w == null) return;
            var vor = RioSchnellleiste.Vorne(w);
            RioInventar.BagAblegen(RioSchnellleiste.Boden(w.position + vor * 0.7f), Quaternion.LookRotation(vor, Vector3.up));
            _stand = int.MinValue;
        }

        void Hinweis(string text)
        {
            if (_bag == null) return;
            _meldung = text ?? "";
            _hinweisAb = Time.unscaledTime;
        }

        // ------------------------------------------------ Anzeige

        /// <summary>Kurz kleiner, wenn gedrueckt.</summary>
        void Druckbild()
        {
            float alter = Time.unscaledTime - _gedruecktAb;
            foreach (var k in _knoepfe)
            {
                float s = k == _gedrueckt && alter < 0.12f ? 0.94f : 1f;
                if (k.rt.localScale.x != s) k.rt.localScale = new Vector3(s, s, 1f);
            }

            // Meldung eine Weile, sonst der Hinweis zum Bedienen (blasser)
            bool meldung = Time.unscaledTime - _hinweisAb < 2.6f;
            string soll = meldung ? _meldung : (_touchGemerkt ? HinweisTouch : HinweisMaus);
            if (!ReferenceEquals(_hinweis.text, soll)) _hinweis.text = soll;
            var c = _hinweis.color;
            c.a = meldung ? 1f : 0.6f;
            _hinweis.color = c;
        }

        void Anzeigen()
        {
            bool getragen = RioInventar.Getragen(_bag);
            var inv = RioWaffenInventar.Spieler;
            _rad.Clear();
            if (inv != null) inv.Sammeln(_rad);

            // Nur neu schreiben, wenn sich etwas geaendert hat
            int stand = getragen ? 1 : 0;
            stand = stand * 31 + (RioInventar.HatBag ? 1 : 0);
            for (int i = 0; i < 3; i++)
            {
                var g = (RioGut)i;
                stand = stand * 31 + RioInventar.Tasche(g);
                stand = stand * 31 + RioInventar.Anzahl(g);
                stand = stand * 31 + _bag.Anzahl(g);
            }
            foreach (var e in _rad) stand = stand * 31 + (e.daten != null ? e.daten.GetHashCode() : 0);
            foreach (var bw in _bag.waffen) stand = stand * 31 + (bw?.daten != null ? bw.daten.GetHashCode() : 0) + 7;
            bool touch = Touchscreen.current != null;
            stand = stand * 31 + (touch ? 1 : 0);
            if (stand == _stand) return;
            _stand = stand;

            _unter.text = getragen ? "Getragen – der Inhalt bleibt beim Ablegen in der Bag" : "Liegt hier am Boden";
            _linksTitel.text = getragen ? "TASCHEN" : "DU";

            foreach (var z in _zeilen)
            {
                var g = z.gut;
                int du = getragen ? RioInventar.Tasche(g) : RioInventar.Anzahl(g);
                int duMax = getragen ? RioInventar.NormalMax(g) : RioInventar.Max(g);
                int drin = _bag.Anzahl(g), platz = RioInventar.BagPlatz(g);
                z.du.text = du + " / " + duMax;
                z.bag.text = drin + " / " + platz;
                KnopfAn(z.nehmen, drin > 0 && du < duMax);
                KnopfAn(z.rein, du > 0 && drin < platz);
            }

            // Waffen
            int slots = RioInventar.WaffenSlots;
            _radTitel.text = "WAFFENRAD   " + _rad.Count + " / " + slots + (_rad.Count > Kacheln ? "   (" + Kacheln + " gezeigt)" : "");
            _bagTitel.text = "IN DER BAG   " + _bag.waffen.Count + " / " + RioInventar.BagWaffenPlatz;
            for (int i = 0; i < _radKacheln.Length; i++)
            {
                var k = _radKacheln[i];
                bool da = i < _rad.Count;
                Zeigen(k.k.rt, da);
                if (!da) continue;
                var e = _rad[i];
                KachelSetzen(k, e.daten);
                k.k.klick = () => RioInventar.WaffeInBag(_bag, e);
                KnopfAn(k.k, _bag.waffen.Count < RioInventar.BagWaffenPlatz);
            }
            for (int i = 0; i < _bagKacheln.Length; i++)
            {
                var k = _bagKacheln[i];
                bool da = i < _bag.waffen.Count;
                Zeigen(k.k.rt, da);
                if (!da) continue;
                int index = i;
                KachelSetzen(k, _bag.waffen[i]?.daten);
                k.k.klick = () => RioInventar.WaffeAusBag(_bag, index);
                KnopfAn(k.k, true);
            }
            Zeigen(_leer, _bag.waffen.Count == 0);

            // Unten: Aufheben bzw. Ablegen
            if (getragen)
            {
                _haupt.text.text = touch ? "ABLEGEN" : "ABLEGEN   [V]";
                KnopfAn(_haupt, true);
            }
            else
            {
                _haupt.text.text = touch ? "AUFHEBEN" : "AUFHEBEN   [T]";
                KnopfAn(_haupt, !RioInventar.HatBag);
            }
            _schliessen.text.text = touch ? "SCHLIESSEN" : "SCHLIESSEN   [Esc]";
            _touchGemerkt = touch;
        }

        static void KnopfAn(Knopf k, bool an)
        {
            var c = k.farbe;
            if (!an) c = Color.Lerp(c, Dunkelgruen, 0.6f);
            k.bild.color = c;
            if (k.text != null)
            {
                var t = k.text.color;
                t.a = an ? 1f : 0.45f;
                k.text.color = t;
            }
        }

        static void KachelSetzen(Kachel k, RioWaffenDaten d)
        {
            string name = d != null ? d.anzeigeName : "?";
            k.name.text = name;
            k.name.fontSize = name.Length > 11 ? 13 : 15;
            var icon = d != null && d.icon != null ? d.icon : Icon(Form.Waffe);
            if (k.icon.sprite != icon) k.icon.sprite = icon;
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
            _canvas.sortingOrder = 210;   // ueber Schnellleiste (205) und Rad (200)
            var skaler = gameObject.AddComponent<CanvasScaler>();
            skaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            skaler.referenceResolution = new Vector2(1920f, 1080f);
            skaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Shrink;

            _wurzel = Kind("Inhalt", transform);
            Strecken(_wurzel);
            _dunkel = Flaeche("Dunkel", _wurzel, null, new Color(0.02f, 0.04f, 0.03f, 0.55f));
            Strecken(_dunkel);
            _sicher = Kind("Sicher", _wurzel);
            Strecken(_sicher);

            var rund = Rund();
            _fenster = Flaeche("Fenster", _sicher, rund, A(Dunkelgruen, 0.97f));
            Platz(_fenster, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Breite, Hoehe), new Vector2(0.5f, 0.5f));

            // Kopf: Waldgruen, Bag-Icon, Titel, Unterzeile, X
            var kopf = Flaeche("Kopf", _fenster, rund, Waldgruen);
            Platz(kopf, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Breite, KopfH), new Vector2(0.5f, 1f));
            var bagIcon = Flaeche("Icon", kopf, Icon(Form.Bag), Sand);
            Platz(bagIcon, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(62f, 62f), new Vector2(0f, 0.5f));
            var titel = Schrift("Titel", kopf, 34, FontStyle.Bold, TextAnchor.UpperLeft, SandHell);
            Platz((RectTransform)titel.transform, new Vector2(0f, 1f), new Vector2(106f, -10f), new Vector2(600f, 40f), new Vector2(0f, 1f));
            titel.text = "DUFFELBAG";
            _unter = Schrift("Unter", kopf, 19, FontStyle.Normal, TextAnchor.UpperLeft, A(Sand, 0.85f));
            Platz((RectTransform)_unter.transform, new Vector2(0f, 1f), new Vector2(108f, -52f), new Vector2(800f, 26f), new Vector2(0f, 1f));

            _zu = KnopfBauen("Zu", kopf, Erdbraun, null, Icon(Form.Kreuz), 0f, 40f);
            Platz(_zu.rt, new Vector2(1f, 1f), Vector2.zero, new Vector2(KopfH, KopfH), new Vector2(1f, 1f));
            _zu.klick = Zu;

            // Spaltenkoepfe
            const float duX = 292f, duB = 170f, nehmenX = 480f, reinX = 728f, knopfB = 230f, bagX = 976f;
            float y = -(KopfH + 12f);
            _linksTitel = Schrift("Links", _fenster, 18, FontStyle.Bold, TextAnchor.MiddleCenter, A(Sand, 0.8f));
            Platz((RectTransform)_linksTitel.transform, new Vector2(0f, 1f), new Vector2(duX, y), new Vector2(duB, 34f), new Vector2(0f, 1f));
            _rechtsTitel = Schrift("Rechts", _fenster, 18, FontStyle.Bold, TextAnchor.MiddleCenter, A(Sand, 0.8f));
            Platz((RectTransform)_rechtsTitel.transform, new Vector2(0f, 1f), new Vector2(bagX, y), new Vector2(duB, 34f), new Vector2(0f, 1f));
            _rechtsTitel.text = "BAG";

            // Zeilen
            y -= 34f;
            var formen = new[] { Form.Heal, Form.Packung, Form.Brick };
            var namen = new[] { "HEALS", "DROGEN", "BRICKS" };
            for (int i = 0; i < 3; i++)
            {
                float zy = y - i * ZeileH;
                var g = (RioGut)i;
                var z = new Zeile { gut = g };
                var streifen = Flaeche("Zeile" + i, _fenster, rund, A(Color.black, i % 2 == 0 ? 0.12f : 0.05f));
                Platz(streifen, new Vector2(0.5f, 1f), new Vector2(0f, zy), new Vector2(Breite - 2f * Rand + 16f, ZeileH - 6f), new Vector2(0.5f, 1f));
                float mitte = zy - ZeileH * 0.5f + 3f;
                var ic = Flaeche("Icon", _fenster, Icon(formen[i]), Sand);
                Platz(ic, new Vector2(0f, 1f), new Vector2(Rand + 4f, mitte), new Vector2(60f, 60f), new Vector2(0f, 0.5f));
                var nm = Schrift("Name", _fenster, 22, FontStyle.Bold, TextAnchor.MiddleLeft, Sand);
                Platz((RectTransform)nm.transform, new Vector2(0f, 1f), new Vector2(112f, mitte), new Vector2(170f, 40f), new Vector2(0f, 0.5f));
                nm.text = namen[i];
                z.du = ZahlFeld("Du", duX, mitte, duB);
                z.bag = ZahlFeld("Bag", bagX, mitte, duB);
                z.nehmen = KnopfBauen("Nehmen", _fenster, Erdbraun, "NEHMEN", Icon(Form.Pfeil), 180f, 30f);
                Platz(z.nehmen.rt, new Vector2(0f, 1f), new Vector2(nehmenX, mitte), new Vector2(knopfB, KnopfH), new Vector2(0f, 0.5f));
                z.nehmen.klick = () => RioInventar.AusBag(_bag, g);
                z.rein = KnopfBauen("Rein", _fenster, Erdbraun, "REINLEGEN", Icon(Form.Pfeil), 0f, 30f, true);
                Platz(z.rein.rt, new Vector2(0f, 1f), new Vector2(reinX, mitte), new Vector2(knopfB, KnopfH), new Vector2(0f, 0.5f));
                z.rein.klick = () => RioInventar.InBag(_bag, g);
                _zeilen[i] = z;
            }

            // Waffen
            y -= 3f * ZeileH + 14f;
            float rechts = Breite * 0.5f + 44f;
            _radTitel = Schrift("Rad", _fenster, 19, FontStyle.Bold, TextAnchor.MiddleLeft, A(Sand, 0.85f));
            Platz((RectTransform)_radTitel.transform, new Vector2(0f, 1f), new Vector2(Rand, y), new Vector2(500f, 38f), new Vector2(0f, 1f));
            _bagTitel = Schrift("BagWaffen", _fenster, 19, FontStyle.Bold, TextAnchor.MiddleLeft, A(Sand, 0.85f));
            Platz((RectTransform)_bagTitel.transform, new Vector2(0f, 1f), new Vector2(rechts, y), new Vector2(500f, 38f), new Vector2(0f, 1f));
            var trenner = Flaeche("Trenner", _fenster, null, A(Waldgruen, 0.8f));
            Platz(trenner, new Vector2(0f, 1f), new Vector2(Breite * 0.5f, y - 44f), new Vector2(3f, 2f * KachelH + 10f), new Vector2(0.5f, 1f));
            y -= 42f;
            for (int i = 0; i < Kacheln; i++)
            {
                float kx = (i % Spalten) * (KachelB + KachelLuecke), ky = y - (i / Spalten) * (KachelH + 10f);
                _radKacheln[i] = KachelBauen("Rad" + i, Rand + kx, ky);
                _bagKacheln[i] = KachelBauen("Bag" + i, rechts + kx, ky);
            }
            _leer = Schrift("Leer", _fenster, 18, FontStyle.Italic, TextAnchor.MiddleLeft, A(Sand, 0.55f));
            Platz((RectTransform)_leer.transform, new Vector2(0f, 1f), new Vector2(rechts + 6f, y - 30f), new Vector2(480f, 32f), new Vector2(0f, 1f));
            _leer.text = "keine Waffen";

            // Unten
            y -= 2f * KachelH + 10f + 22f;
            _haupt = KnopfBauen("Haupt", _fenster, Erdbraun, "AUFHEBEN", Icon(Form.Bag), 0f, 34f);
            Platz(_haupt.rt, new Vector2(0f, 1f), new Vector2(Rand, y), new Vector2(360f, KnopfH), new Vector2(0f, 1f));
            _haupt.klick = () =>
            {
                if (RioInventar.Getragen(_bag)) Ablegen(RioKampfStatus.Spieler?.Wurzel);
                else Aufheben();
            };
            _schliessen = KnopfBauen("Schliessen", _fenster, Waldgruen, "SCHLIESSEN", null, 0f, 0f);
            Platz(_schliessen.rt, new Vector2(1f, 1f), new Vector2(-Rand, y), new Vector2(300f, KnopfH), new Vector2(1f, 1f));
            _schliessen.klick = Zu;
            _hinweis = Schrift("Hinweis", _fenster, 19, FontStyle.Bold, TextAnchor.MiddleCenter, Sand);
            Platz((RectTransform)_hinweis.transform, new Vector2(0.5f, 1f), new Vector2(-14f, y - KnopfH * 0.5f), new Vector2(440f, 60f), new Vector2(0.5f, 0.5f));
            _hinweis.horizontalOverflow = HorizontalWrapMode.Wrap;

            _wurzel.gameObject.SetActive(false);
        }

        Text ZahlFeld(string name, float x, float mitte, float breite)
        {
            var feld = Flaeche(name, _fenster, Rund(), A(Color.black, 0.25f));
            Platz(feld, new Vector2(0f, 1f), new Vector2(x, mitte), new Vector2(breite, 70f), new Vector2(0f, 0.5f));
            var t = Schrift("Zahl", feld, 30, FontStyle.Bold, TextAnchor.MiddleCenter, SandHell);
            Strecken((RectTransform)t.transform);
            return t;
        }

        /// <summary>Knopf mit Text und optionalem Icon (links; pfeilRechts: Icon rechts, nicht gedreht).</summary>
        Knopf KnopfBauen(string name, Transform eltern, Color farbe, string text, Sprite icon, float drehung, float iconGroesse, bool iconRechts = false)
        {
            var k = new Knopf { farbe = A(farbe, 0.96f) };
            k.rt = Flaeche(name, eltern, Rund(), k.farbe);
            k.bild = k.rt.GetComponent<Image>();
            bool nurIcon = string.IsNullOrEmpty(text);
            if (icon != null)
            {
                var ic = Flaeche("Icon", k.rt, icon, SandHell);
                ic.localRotation = Quaternion.Euler(0f, 0f, drehung);
                if (nurIcon) Platz(ic, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconGroesse, iconGroesse), new Vector2(0.5f, 0.5f));
                else if (iconRechts) Platz(ic, new Vector2(1f, 0.5f), new Vector2(-22f - iconGroesse * 0.5f, 0f), new Vector2(iconGroesse, iconGroesse), new Vector2(0.5f, 0.5f));
                else Platz(ic, new Vector2(0f, 0.5f), new Vector2(22f + iconGroesse * 0.5f, 0f), new Vector2(iconGroesse, iconGroesse), new Vector2(0.5f, 0.5f));
            }
            if (!nurIcon)
            {
                k.text = Schrift("Text", k.rt, 22, FontStyle.Bold, TextAnchor.MiddleCenter, SandHell);
                var trt = (RectTransform)k.text.transform;
                Strecken(trt);
                if (icon != null)
                {
                    if (iconRechts) trt.offsetMax = new Vector2(-(iconGroesse + 22f), 0f);
                    else trt.offsetMin = new Vector2(iconGroesse + 22f, 0f);
                }
                k.text.text = text;
            }
            _knoepfe.Add(k);
            return k;
        }

        Kachel KachelBauen(string name, float x, float y)
        {
            var k = new Kachel();
            k.k = KnopfBauen(name, _fenster, Waldgruen, null, null, 0f, 0f);
            Platz(k.k.rt, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(KachelB, KachelH), new Vector2(0f, 1f));
            var ic = Flaeche("Icon", k.k.rt, Icon(Form.Waffe), SandHell);
            Platz(ic, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(KachelB - 22f, 44f), new Vector2(0.5f, 1f));
            k.icon = ic.GetComponent<Image>();
            k.icon.preserveAspect = true;
            k.name = Schrift("Name", k.k.rt, 14, FontStyle.Bold, TextAnchor.LowerCenter, SandHell);
            Platz((RectTransform)k.name.transform, new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(KachelB - 8f, 36f), new Vector2(0.5f, 0f));
            k.name.horizontalOverflow = HorizontalWrapMode.Wrap;
            k.name.lineSpacing = 0.9f;
            k.k.text = k.name;
            k.k.rt.gameObject.SetActive(false);
            return k;
        }
    }
}
