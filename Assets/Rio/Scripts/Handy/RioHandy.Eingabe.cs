using System.Collections.Generic;
using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rio.Handy
{
    /// <summary>
    /// Bedienung des Handys.
    ///
    /// | | Touch / Maus | Gamepad | Tastatur |
    /// |---|---|---|---|
    /// | Auf | Handy-Knopf im HUD | Steuerkreuz hoch (nicht im Anschlag) | Pfeil hoch, P |
    /// | Zu | Wischen nach unten, Knopf unten rechts | B auf dem Homescreen | P, Escape auf dem Homescreen |
    /// | Waehlen | Tippen | Steuerkreuz, rechter Stick, A | Pfeile, Enter |
    /// | Zurueck | Pfeil oben links, Knopf unten links | B | Escape, Backspace (Android: Zurueck) |
    ///
    /// Der linke Stick und WASD bleiben beim Gehen.
    /// </summary>
    public partial class RioHandy
    {
        const int KeinZeiger = int.MinValue, MausZeiger = -1;
        const float Ziehschwelle = 12f, WischZu = 140f;

        enum ZiehArt { Nichts, App, Liste, Wisch }

        int _zeiger = KeinZeiger;
        Vector2 _zStart, _zLetzt;
        bool _gezogen;
        ZiehArt _ziehArt;
        RioHandyListe _zListe;

        Vector2Int _richtungVorher;
        float _richtungNaechste;
        bool _fokusSichtbar, _rahmenNeu;
        RioHandyKnopf _fokus;

        readonly List<RioHandyListe> _listen = new List<RioHandyListe>();
        static readonly Vector3[] Ecken = new Vector3[4];

        float Skala => _leinwand != null && _leinwand.scaleFactor > 0f ? _leinwand.scaleFactor : 1f;

        void Eingabe()
        {
            // Eine Vollbild-App ist offen (oder ging in diesem Bild zu): sie hat die Eingabe
            if (RioVollbild.FaengtEingabe) return;

            var kb = Keyboard.current;
            var pad = Gamepad.current;

            if (!_offen)
            {
                if (Oeffnenwunsch(kb, pad))
                {
                    _fokusSichtbar = true;
                    if (!BannerOeffnen()) Oeffnen();
                    // Wer die Taste haelt, blaettert nicht gleich los
                    _richtungVorher = new Vector2Int(0, 1);
                    _richtungNaechste = Time.unscaledTime + 0.6f;
                    return;
                }
                HudZeiger();
                return;
            }

            if (kb != null && kb.pKey.wasPressedThisFrame)
            {
                Schliessen();
                return;
            }

            bool zurueck = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
                        || (pad != null && pad.buttonEast.wasPressedThisFrame);
            if (zurueck)
            {
                Zurueck();
                if (!_offen) return;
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
                if (!_offen) return;
            }

            Navigieren(kb, pad);
            Zeiger();
        }

        bool Oeffnenwunsch(Keyboard kb, Gamepad pad)
        {
            if (RioWaffenrad.IstOffen) return false;
            if (kb != null && (kb.pKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)) return true;
            if (pad != null && pad.dpad.up.wasPressedThisFrame)
            {
                // Im Anschlag gehoert das Steuerkreuz dem Zoom
                var s = RioKampfStatus.Spieler;
                return s == null || !s.Zielt;
            }
            return false;
        }

        /// <summary>Tasten, die das Handy bedient: erst wenn sie los sind, gehoeren sie wieder dem Spiel.</summary>
        static bool TastenGehalten()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.escapeKey.isPressed
                               || kb.backspaceKey.isPressed || kb.pKey.isPressed || kb.upArrowKey.isPressed
                               || kb.downArrowKey.isPressed || kb.leftArrowKey.isPressed || kb.rightArrowKey.isPressed))
                return true;
            var pad = Gamepad.current;
            if (pad != null && (pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.dpad.up.isPressed
                                || pad.dpad.down.isPressed || pad.dpad.left.isPressed || pad.dpad.right.isPressed))
                return true;
            var maus = Mouse.current;
            return maus != null && maus.leftButton.isPressed;
        }

        // ------------------------------------------------ Pad und Pfeile

        void Navigieren(Keyboard kb, Gamepad pad)
        {
            Vector2 stick = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
            bool stickWeg = false;
            if (stick.sqrMagnitude > 0.04f && _vorn != null && _vorn.Stick(_fokus, stick))
            {
                stickWeg = true;
                _fokusSichtbar = true;
            }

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
                if (!stickWeg && stick.sqrMagnitude > 0.36f)
                {
                    if (Mathf.Abs(stick.x) > Mathf.Abs(stick.y)) x += stick.x > 0f ? 1 : -1;
                    else y += stick.y > 0f ? 1 : -1;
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
            if (!_fokusSichtbar)
            {
                _fokusSichtbar = true;
                _rahmenNeu = true;
                FokusPruefen();
                return;
            }
            FokusBewegen(new Vector2(r.x, r.y));
        }

        /// <summary>Den naechsten Knopf in dieser Richtung waehlen: nah und moeglichst gerade.</summary>
        void FokusBewegen(Vector2 richtung)
        {
            if (_vorn == null) return;
            if (_fokus == null || !_fokus.isActiveAndEnabled)
            {
                FokusPruefen();
                return;
            }
            Vector2 von = Mitte(_fokus.Rt);
            RioHandyKnopf bester = null;
            float besterWert = float.MaxValue;
            var l = _vorn.Knoepfe;
            for (int i = 0; i < l.Count; i++)
            {
                var k = l[i];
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
            FokusSetzen(bester);
            Klang(Mittel.tippen, 0.3f);
        }

        void FokusSetzen(RioHandyKnopf k)
        {
            _fokus = k;
            var liste = k.GetComponentInParent<RioHandyListe>();
            if (liste != null) liste.Zeigen(k.Rt);
        }

        /// <summary>Fokus behalten, wenn er noch da ist; sonst der Startknopf der Seite.</summary>
        public void FokusPruefen()
        {
            if (_vorn == null)
            {
                _fokus = null;
                return;
            }
            var l = _vorn.Knoepfe;
            if (_fokus != null && _fokus.isActiveAndEnabled && _fokus.fokussierbar && l.Contains(_fokus)) return;
            var start = _vorn.StartFokus;
            if (start != null && start.isActiveAndEnabled && start.fokussierbar)
            {
                _fokus = start;
                return;
            }
            _fokus = null;
            for (int i = 0; i < l.Count; i++)
            {
                if (l[i] == null || !l[i].fokussierbar || !l[i].isActiveAndEnabled) continue;
                _fokus = l[i];
                break;
            }
        }

        /// <summary>Den Fokus auf diesen Knopf setzen (Apps, z.B. nach dem Oeffnen einer Unterseite).</summary>
        public void FokusAuf(RioHandyKnopf k)
        {
            if (k != null) FokusSetzen(k);
        }

        Vector2 Mitte(RectTransform rt)
        {
            Vector3 w = rt.TransformPoint(rt.rect.center);
            return Schirm.InverseTransformPoint(w);
        }

        void FokusRahmen()
        {
            bool zeigen = _offen && _fokusSichtbar && _zeiger == KeinZeiger && _fokus != null && _fokus.isActiveAndEnabled;
            if (_fokusRahmen.gameObject.activeSelf != zeigen)
            {
                _fokusRahmen.gameObject.SetActive(zeigen);
                _rahmenNeu = true;
            }
            if (!zeigen) return;
            _fokus.Rt.GetWorldCorners(Ecken);
            Vector2 a = Schirm.InverseTransformPoint(Ecken[0]);
            Vector2 b = Schirm.InverseTransformPoint(Ecken[2]);
            Vector2 mitte = (a + b) * 0.5f - Schirm.rect.center;
            Vector2 groesse = b - a + new Vector2(10f, 10f);
            float k = _rahmenNeu ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 28f);
            _rahmenNeu = false;
            _fokusRahmen.anchoredPosition = Vector2.Lerp(_fokusRahmen.anchoredPosition, mitte, k);
            _fokusRahmen.sizeDelta = Vector2.Lerp(_fokusRahmen.sizeDelta, groesse, k);
            _fokusRahmen.SetAsLastSibling();
        }

        // ------------------------------------------------ Finger und Maus

        void Zeiger()
        {
            if (_zeiger == KeinZeiger)
            {
                if (ZeigerBeginn(out int id, out Vector2 pos))
                {
                    if (ImHandy(pos))
                    {
                        _zeiger = id;
                        _zStart = _zLetzt = pos;
                        _gezogen = false;
                        _ziehArt = ZiehArt.Nichts;
                        _fokusSichtbar = false;
                        _zListe = ListeUnter(pos);
                        if (_zListe != null) _zListe.Anhalten();
                    }
                    else BannerTippen(pos);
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
                    if (_vorn != null && _vorn.ZiehenAn(_zStart)) _ziehArt = ZiehArt.App;
                    else if (_zListe != null) _ziehArt = ZiehArt.Liste;
                    else _ziehArt = ZiehArt.Wisch;
                    schritt = gesamt;
                }
                if (!_gezogen) return;
                switch (_ziehArt)
                {
                    case ZiehArt.App:
                        if (_vorn != null) _vorn.Ziehen(schritt);
                        break;
                    case ZiehArt.Liste:
                        if (_zListe != null) _zListe.Ziehen(schritt.y, Time.unscaledDeltaTime);
                        break;
                    case ZiehArt.Wisch:
                        _wisch = Mathf.Min(0f, gesamt.y);
                        break;
                }
                return;
            }

            // Losgelassen
            _zeiger = KeinZeiger;
            if (!_gezogen)
            {
                Tippen(p);
                return;
            }
            switch (_ziehArt)
            {
                case ZiehArt.App:
                    if (_vorn != null) _vorn.ZiehenEnde();
                    break;
                case ZiehArt.Liste:
                    if (_zListe != null) _zListe.Loslassen();
                    break;
                case ZiehArt.Wisch:
                    Vector2 g = (p - _zStart) / Skala;
                    if (g.y < -WischZu && Mathf.Abs(g.y) > Mathf.Abs(g.x)) Schliessen();
                    break;
            }
        }

        void ZeigerAbbrechen()
        {
            if (_zeiger == KeinZeiger) return;
            if (_ziehArt == ZiehArt.Liste && _zListe != null) _zListe.Loslassen();
            if (_ziehArt == ZiehArt.App && _vorn != null) _vorn.ZiehenEnde();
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
            // Finger verschwunden: gilt als losgelassen
            pos = _zLetzt;
            gedrueckt = false;
        }

        bool ImHandy(Vector2 pos) => RectTransformUtility.RectangleContainsScreenPoint(_halter, pos, null);

        RioHandyListe ListeUnter(Vector2 pos)
        {
            if (_vorn == null) return null;
            _vorn.GetComponentsInChildren(false, _listen);
            for (int i = _listen.Count - 1; i >= 0; i--)
                if (RectTransformUtility.RectangleContainsScreenPoint(_listen[i].Rt, pos, null)) return _listen[i];
            return null;
        }

        void MausRad()
        {
            var maus = Mouse.current;
            if (maus == null || Cursor.lockState == CursorLockMode.Locked) return;
            float rad = maus.scroll.ReadValue().y;
            if (Mathf.Abs(rad) < 0.01f) return;
            if (Mathf.Abs(rad) > 20f) rad /= 120f;   // Windows meldet 120 je Raste
            var pos = maus.position.ReadValue();
            if (!ImHandy(pos)) return;
            var liste = ListeUnter(pos);
            if (liste != null)
            {
                liste.Anhalten();
                liste.Ziehen(-rad * 70f, 0f);
            }
        }

        void Tippen(Vector2 pos)
        {
            if (_vorn != null && _vorn.gameObject.activeInHierarchy && _vorn.Tippen(pos)) return;
            var k = Treffer(pos);
            if (k != null) Druecken(k);
        }

        RioHandyKnopf Treffer(Vector2 pos)
        {
            for (int i = 0; i < _navi.Length; i++)
                if (Trifft(_navi[i], pos)) return _navi[i];
            if (_vorn == null) return null;
            var l = _vorn.Knoepfe;
            for (int i = l.Count - 1; i >= 0; i--)
            {
                var k = l[i];
                if (k == null || !k.isActiveAndEnabled || !Trifft(k, pos)) continue;
                // In einer Liste nur, was im Fenster zu sehen ist
                var liste = k.GetComponentInParent<RioHandyListe>();
                if (liste != null && !RectTransformUtility.RectangleContainsScreenPoint(liste.Rt, pos, null)) continue;
                return k;
            }
            return null;
        }

        static bool Trifft(RioHandyKnopf k, Vector2 pos) =>
            k != null && k.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(k.Rt, pos, null);

        /// <summary>Wie ein Tippen: kurz kleiner, Klick, ein Ruck in der Hand.</summary>
        public void Druecken(RioHandyKnopf k)
        {
            if (k == null) return;
            if (_pop != null && _pop != k) _pop.transform.localScale = Vector3.one;
            _pop = k;
            _popZeit = 0f;
            Klang(Mittel.tippen, 0.7f);
            RioHaptik.Kurz(10);
            k.Druecken();
        }
    }
}
