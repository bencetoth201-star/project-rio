using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Was vom Handy auch zugeklappt zu sehen ist, auf einer eigenen kleinen
    /// Leinwand unter dem Handy:
    /// - der Handy-Knopf oben rechts mit der Zahl ungelesener Nachrichten
    ///   (mit Touchscreen immer, mit Maus, wenn der Zeiger frei ist),
    /// - die Benachrichtigung oben in der Mitte (3,5 s; antippen oeffnet
    ///   den Chat; Steuerkreuz hoch oeffnet in dem Moment ebenfalls ihn),
    /// - Richtung und Entfernung zum Wegpunkt.
    /// </summary>
    public partial class RioHandy
    {
        const float BannerDauer = 3.5f, BannerFahrt = 0.25f, Ankunft = 12f;

        Canvas _hudLeinwand;
        RectTransform _hudSicher;
        RioHandyKnopf _hudKnopf;
        GameObject _hudPunkt;
        Text _hudZahl;
        int _hudStand = -1;

        RectTransform _banner;
        Image _bannerBild;
        Text _bannerName, _bannerText, _bannerZeit;
        RioKontakt _bannerKontakt;
        float _bannerWert, _bannerBis;
        bool _bannerAn;

        RectTransform _wp, _wpPfeil;
        Text _wpText;

        Rect _sicherFlaeche;
        Vector2Int _schirmGroesse;

        void HudBauen()
        {
            var go = new GameObject("RioHandyHUD", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(transform, false);
            _hudLeinwand = go.AddComponent<Canvas>();
            _hudLeinwand.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudLeinwand.sortingOrder = 155;
            // Wie das Kampf-HUD (Expand), damit der Knopf zu dessen Anordnung passt
            Skalieren(go.AddComponent<CanvasScaler>(), CanvasScaler.ScreenMatchMode.Expand, new Vector2(1920f, 1080f));
            _hudSicher = Bau.Kind("SicherBereich", go.transform);
            RioHandyBau.Fuellen(_hudSicher);

            // Handy-Knopf
            var grund = Bau.Kreis("HandyKnopf", _hudSicher, RioHandyFarben.A(RioHandyFarben.Dunkelgruen, 0.82f), 104f);
            RioHandyBau.Setzen(grund.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-122f, -282f),
                               new Vector2(104f, 104f));
            _hudKnopf = grund.gameObject.AddComponent<RioHandyKnopf>();
            _hudKnopf.flaeche = grund;
            var ring = Bau.Bild("Ring", grund.rectTransform, Mittel.rundRand, RioHandyFarben.A(RioHandyFarben.Sand, 0.55f));
            ring.pixelsPerUnitMultiplier = RioHandyVorlagen.RandRadius / 52f;
            RioHandyBau.Fuellen(ring.rectTransform);
            var zeichen = Bau.Symbol("Zeichen", grund.rectTransform, "Handy", RioHandyFarben.SandHell, 54f);
            RioHandyBau.Setzen(zeichen.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                               new Vector2(54f, 54f));
            var punkt = Bau.Kreis("Ungelesen", grund.rectTransform, RioHandyFarben.Rot, 34f);
            RioHandyBau.Setzen(punkt.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-12f, -12f),
                               new Vector2(34f, 34f));
            _hudZahl = Bau.Schrift("Zahl", punkt.rectTransform, 20, FontStyle.Bold, TextAnchor.MiddleCenter, RioHandyFarben.SandHell);
            RioHandyBau.Fuellen(_hudZahl.rectTransform);
            _hudPunkt = punkt.gameObject;
            _hudPunkt.SetActive(false);
            grund.gameObject.SetActive(false);

            // Benachrichtigung
            var banner = Bau.Rund("Benachrichtigung", _hudSicher, RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.93f), 26f);
            _banner = banner.rectTransform;
            RioHandyBau.Setzen(_banner, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 160f), new Vector2(660f, 112f));
            var kante = Bau.Bild("Kante", _banner, Mittel.rundRand, RioHandyFarben.A(RioHandyFarben.Sand, 0.22f));
            kante.pixelsPerUnitMultiplier = RioHandyVorlagen.RandRadius / 26f;
            RioHandyBau.Fuellen(kante.rectTransform);
            _bannerBild = Bau.Bild("Bild", _banner, null, Color.white);
            _bannerBild.preserveAspect = true;
            RioHandyBau.Setzen(_bannerBild.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f),
                               new Vector2(76f, 76f));
            var app = Bau.Symbol("App", _banner, "App_Nachrichten", RioHandyFarben.Blattgruen, 24f);
            RioHandyBau.Setzen(app.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(108f, -18f),
                               new Vector2(24f, 24f));
            _bannerName = Bau.Schrift("Name", _banner, 25, FontStyle.Bold, TextAnchor.UpperLeft, RioHandyFarben.SandHell);
            RioHandyBau.Oben(_bannerName.rectTransform, 14f, 32f, 140f, 110f);
            _bannerZeit = Bau.Schrift("Zeit", _banner, 19, FontStyle.Normal, TextAnchor.UpperRight, RioHandyFarben.Sand);
            RioHandyBau.Oben(_bannerZeit.rectTransform, 18f, 26f, 0f, 24f);
            _bannerText = Bau.Schrift("Text", _banner, 22, FontStyle.Normal, TextAnchor.UpperLeft, RioHandyFarben.Sand, true);
            _bannerText.verticalOverflow = VerticalWrapMode.Truncate;
            RioHandyBau.Oben(_bannerText.rectTransform, 56f, 32f, 108f, 24f);
            _banner.gameObject.SetActive(false);

            // Wegpunkt
            var wp = Bau.Rund("Wegpunkt", _hudSicher, RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.72f), 22f);
            _wp = wp.rectTransform;
            RioHandyBau.Setzen(_wp, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(196f, 54f));
            var pin = Bau.Symbol("Pin", _wp, "Pin", RioHandyFarben.Sand, 28f);
            RioHandyBau.Setzen(pin.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(28f, 0f),
                               new Vector2(28f, 28f));
            var pfeil = Bau.Symbol("Pfeil", _wp, "Pfeil", RioHandyFarben.Blattgruen, 30f);
            _wpPfeil = pfeil.rectTransform;
            RioHandyBau.Setzen(_wpPfeil, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(64f, 0f), new Vector2(30f, 30f));
            _wpText = Bau.Schrift("Entfernung", _wp, 23, FontStyle.Bold, TextAnchor.MiddleRight, RioHandyFarben.SandHell);
            RioHandyBau.Fuellen(_wpText.rectTransform, 82f, 0f, 20f, 0f);
            _wp.gameObject.SetActive(false);
        }

        void SicherBereiche()
        {
            var s = Rio.Ui.RioSafeArea.Pixel;
            var g = new Vector2Int(Screen.width, Screen.height);
            if (s == _sicherFlaeche && g == _schirmGroesse) return;
            _sicherFlaeche = s;
            _schirmGroesse = g;
            if (g.x <= 0 || g.y <= 0) return;
            var min = new Vector2(s.xMin / g.x, s.yMin / g.y);
            var max = new Vector2(s.xMax / g.x, s.yMax / g.y);
            Anheften(_sicher, min, max);
            Anheften(_hudSicher, min, max);
        }

        static void Anheften(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        void HudJedesbild(float dt)
        {
            // Handy-Knopf
            bool knopf = !_offen && _auf <= 0f && Spieler != null && !RioWaffenrad.IstOffen
                         && (Touchscreen.current != null || Cursor.lockState != CursorLockMode.Locked);
            if (_hudKnopf.gameObject.activeSelf != knopf) _hudKnopf.gameObject.SetActive(knopf);
            if (RioHandyEreignisse.Stand != _hudStand)
            {
                _hudStand = RioHandyEreignisse.Stand;
                int n = RioHandyEreignisse.UngelesenGesamt;
                if (_hudPunkt.activeSelf != n > 0) _hudPunkt.SetActive(n > 0);
                if (n > 0) _hudZahl.text = RioHandyTexte.Zahl(n);
            }
            if (_pop == _hudKnopf) Druckwelle(dt);

            // Benachrichtigung
            if (_bannerAn && Time.unscaledTime >= _bannerBis) _bannerAn = false;
            float ziel = _bannerAn ? 1f : 0f;
            if (_bannerWert != ziel)
            {
                _bannerWert = Mathf.MoveTowards(_bannerWert, ziel, dt / BannerFahrt);
                float e = 1f - Mathf.Pow(1f - _bannerWert, 3f);
                _banner.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(160f, -18f, e));
                bool an = _bannerWert > 0f;
                if (_banner.gameObject.activeSelf != an) _banner.gameObject.SetActive(an);
            }

            Wegpunkt();
        }

        void BannerZeigen(RioNachricht n)
        {
            _bannerKontakt = n.kontakt;
            _bannerBild.sprite = n.kontakt.bild;
            _bannerBild.enabled = n.kontakt.bild != null;
            _bannerName.text = n.kontakt.anzeigeName;
            _bannerText.text = n.text;
            _bannerZeit.text = RioUhr.Text(n.minute);
            _bannerBis = Time.unscaledTime + BannerDauer;
            _bannerAn = true;
            _banner.SetAsLastSibling();
        }

        void BannerWeg()
        {
            _bannerAn = false;
            _bannerBis = 0f;
        }

        /// <summary>Tippen auf die Benachrichtigung: zum Chat. true: getroffen.</summary>
        bool BannerTippen(Vector2 pos)
        {
            if (!_bannerAn || _bannerKontakt == null
                || !RectTransformUtility.RectangleContainsScreenPoint(_banner, pos, null)) return false;
            var k = _bannerKontakt;
            BannerWeg();
            _fokusSichtbar = false;
            Klang(Mittel.tippen, 0.7f);
            RioHaptik.Kurz(10);
            ChatOeffnen(k);
            return true;
        }

        /// <summary>Zugeklappt: Handy-Knopf oder Benachrichtigung angetippt?</summary>
        void HudZeiger()
        {
            if (!ZeigerBeginn(out _, out Vector2 pos)) return;
            if (BannerTippen(pos)) return;
            if (!_hudKnopf.gameObject.activeInHierarchy
                || !RectTransformUtility.RectangleContainsScreenPoint(_hudKnopf.Rt, pos, null)) return;
            _fokusSichtbar = false;
            _pop = _hudKnopf;
            _popZeit = 0f;
            Oeffnen();
        }

        /// <summary>Oeffnen per Taste, waehrend die Benachrichtigung steht: gleich zum Chat.</summary>
        bool BannerOeffnen()
        {
            if (!_bannerAn || _bannerKontakt == null) return false;
            var k = _bannerKontakt;
            BannerWeg();
            ChatOeffnen(k);
            return true;
        }

        void Wegpunkt()
        {
            var spieler = Spieler;
            bool zeigen = RioWegpunkt.Gesetzt && spieler != null;
            if (_wp.gameObject.activeSelf != zeigen) _wp.gameObject.SetActive(zeigen);
            if (!zeigen) return;

            Vector3 hier = spieler.transform.position;
            Vector3 weg = RioWegpunkt.Ort - hier;
            weg.y = 0f;
            float meter = weg.magnitude;
            if (meter < Ankunft)
            {
                RioWegpunkt.Loeschen();
                Klang(Mittel.wegpunkt, 0.9f);
                RioHaptik.Stoss(60, 120);
                return;
            }
            var text = RioHandyTexte.Meter(meter);
            if (!ReferenceEquals(_wpText.text, text)) _wpText.text = text;

            var cam = Camera.main;
            Vector3 vor = cam != null ? cam.transform.forward : spieler.transform.forward;
            vor.y = 0f;
            if (vor.sqrMagnitude < 1e-4f) vor = Vector3.forward;
            float winkel = Vector3.SignedAngle(vor, weg, Vector3.up);
            _wpPfeil.localRotation = Quaternion.Euler(0f, 0f, -winkel);
        }
    }
}
