using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rio.Kampf
{
    /// <summary>
    /// Optionen im Kampf-HUD: Zielhilfe Aus / Leicht / Normal und die
    /// Kugel-Kamera an/aus. Beides wird gespeichert (PlayerPrefs).
    ///
    /// | | Optionen auf/zu | Zielhilfe wechseln |
    /// |---|---|---|
    /// | Touch | Knopf OPTIONEN oben links | im Feld tippen |
    /// | Maus | Escape, dann OPTIONEN anklicken | im Feld klicken, oder F6 |
    /// | Gamepad | Start | Steuerkreuz links/rechts |
    ///
    /// Dazu die Farbe des Fadenkreuzes: weiss, und dezent sandbeige
    /// (#D8C3A0), solange es auf einem gueltigen Ziel liegt
    /// (RioZielhilfe.AufZiel, weich).
    ///
    /// Daneben der Knopf DEV fuer das Developer-Feld (RioKampfHUD.Dev.cs).
    ///
    /// Ein Klick auf einen Knopf haelt den Zeiger frei, bis die Maustaste
    /// los ist: sonst faengt die Kamera ihn ein und der Klick schiesst.
    /// </summary>
    public partial class RioKampfHUD
    {
        static readonly string[] TextZielhilfe =
            { "Zielhilfe: Aus (F6)", "Zielhilfe: Leicht (F6)", "Zielhilfe: Normal (F6)" };
        static readonly Color KreuzWeiss = new Color(1f, 1f, 1f, 0.92f);

        readonly Image[] _kreuzBilder = new Image[5];
        float _kreuzFarbeGezeigt = -1f;
        float _zielhilfeGemerkt = -99f;

        class Feld
        {
            public RectTransform rt;
            public Image flaeche;
            public TextMeshProUGUI text;
        }
        Feld _optKnopf;
        RectTransform _optFeld;
        readonly Feld[] _optStufe = new Feld[3];
        readonly Feld[] _optKugel = new Feld[2];
        bool _optOffen, _zeigerHalten;
        int _optStufeGezeigt = -1, _optKugelGezeigt = -1;
        readonly double[] _optTouchStart = new double[10];

        // ------------------------------------------------ Fadenkreuz

        void KreuzFarbe(float auf)
        {
            if (Mathf.Abs(auf - _kreuzFarbeGezeigt) < 0.01f) return;
            _kreuzFarbeGezeigt = auf;
            var c = Color.Lerp(KreuzWeiss, Sand, auf);
            c.a = Mathf.Lerp(KreuzWeiss.a, 1f, auf);
            for (int i = 0; i < _kreuzBilder.Length; i++)
                if (_kreuzBilder[i] != null) _kreuzBilder[i].color = c;
        }

        // ------------------------------------------------ Aufbau

        void OptionenBauen()
        {
            _optKnopf = FeldBauen("Optionen", _sicher, "OPTIONEN", 17);
            _optKnopf.rt.anchorMin = _optKnopf.rt.anchorMax = new Vector2(0f, 1f);
            _optKnopf.rt.pivot = new Vector2(0f, 1f);
            _optKnopf.rt.sizeDelta = new Vector2(124f, 44f);
            _optKnopf.rt.anchoredPosition = new Vector2(36f, -KnoepfeY);
            _optKnopf.rt.gameObject.SetActive(false);

            var tafel = Dunkelgruen;
            tafel.a = 0.9f;
            _optFeld = Flaeche("OptionenFeld", _sicher, null, tafel);
            Fasen(_optFeld);
            _optFeld.anchorMin = _optFeld.anchorMax = new Vector2(0f, 1f);
            _optFeld.pivot = new Vector2(0f, 1f);
            _optFeld.sizeDelta = new Vector2(470f, 236f);
            _optFeld.anchoredPosition = new Vector2(36f, -KnoepfeY - 54f);

            var titel = Schrift("Titel", _optFeld, 20, FontStyle.Bold, TextAnchor.UpperLeft, Sand);
            titel.text = "OPTIONEN";
            Platz(titel, new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(300f, 26f), new Vector2(0f, 1f));

            var zielWort = Schrift("Zielhilfe", _optFeld, 17, FontStyle.Bold, TextAnchor.MiddleLeft, Sand);
            zielWort.text = "Zielhilfe";
            Platz(zielWort, new Vector2(0f, 1f), new Vector2(18f, -66f), new Vector2(150f, 26f), new Vector2(0f, 0.5f));
            string[] stufen = { "AUS", "LEICHT", "NORMAL" };
            for (int i = 0; i < 3; i++)
            {
                var f = FeldBauen("Stufe", _optFeld, stufen[i], 16);
                f.rt.anchorMin = f.rt.anchorMax = new Vector2(0f, 1f);
                f.rt.pivot = new Vector2(0f, 0.5f);
                f.rt.sizeDelta = new Vector2(96f, 44f);
                f.rt.anchoredPosition = new Vector2(150f + i * 104f, -66f);
                _optStufe[i] = f;
            }

            var kugelWort = Schrift("Kugel", _optFeld, 17, FontStyle.Bold, TextAnchor.MiddleLeft, Sand);
            kugelWort.text = "Kugel-Kamera";
            Platz(kugelWort, new Vector2(0f, 1f), new Vector2(18f, -126f), new Vector2(150f, 26f), new Vector2(0f, 0.5f));
            string[] kugel = { "AN", "AUS" };
            for (int i = 0; i < 2; i++)
            {
                var f = FeldBauen("Kugel", _optFeld, kugel[i], 16);
                f.rt.anchorMin = f.rt.anchorMax = new Vector2(0f, 1f);
                f.rt.pivot = new Vector2(0f, 0.5f);
                f.rt.sizeDelta = new Vector2(96f, 44f);
                f.rt.anchoredPosition = new Vector2(150f + i * 104f, -126f);
                _optKugel[i] = f;
            }

            var hinweis = Schrift("Hinweis", _optFeld, 14, FontStyle.Normal, TextAnchor.LowerLeft, Sand);
            hinweis.text = "F6 Zielhilfe   ·   K Kugel-Kamera   ·   Pad: Start, Steuerkreuz";
            Platz(hinweis, new Vector2(0f, 0f), new Vector2(18f, 14f), new Vector2(440f, 22f), new Vector2(0f, 0f));

            _optFeld.gameObject.SetActive(false);
        }

        Feld FeldBauen(string name, Transform eltern, string text, int schrift)
        {
            var farbe = Dunkelgruen;
            farbe.a = 0.75f;
            var rt = Flaeche(name, eltern, null, farbe);
            // Schmaler Streifen oben
            var rand = Flaeche("Rand", rt, null, Waldgruen);
            rand.anchorMin = new Vector2(0f, 1f);
            rand.anchorMax = Vector2.one;
            rand.offsetMin = new Vector2(0f, -3f);
            rand.offsetMax = Vector2.zero;
            var t = Schrift("Text", rt, schrift, FontStyle.Bold, TextAnchor.MiddleCenter, Sand);
            Strecken((RectTransform)t.transform);
            t.text = text;
            return new Feld { rt = rt, flaeche = rt.GetComponent<Image>(), text = t };
        }

        // ------------------------------------------------ jedes Bild

        void Optionen(bool rad)
        {
            var schirm = Touchscreen.current;
            var maus = Mouse.current;
            var pad = Gamepad.current;

            // Nach einem Klick auf einen Knopf: Zeiger frei halten, bis die
            // Taste los ist. Laeuft vor dem Lesen der Kampf-Eingabe.
            if (_zeigerHalten)
            {
                if (maus == null || !maus.leftButton.isPressed) _zeigerHalten = false;
                else if (Cursor.lockState != CursorLockMode.None)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
            bool zeigerFrei = maus != null && Cursor.lockState != CursorLockMode.Locked;

            // Knopf: mit Touchscreen immer, mit Maus wenn der Zeiger frei ist
            bool knopf = !rad && (schirm != null || zeigerFrei || _optOffen || _devOffen);
            Zeigen(_optKnopf.rt, knopf);
            Dev(rad, knopf);

            if (!rad && pad != null && pad.startButton.wasPressedThisFrame)
            {
                _optOffen = !_optOffen;
                if (_optOffen) _devOffen = false;
            }
            if (rad) _optOffen = false;

            // Tippen
            if (schirm != null)
            {
                var touches = schirm.touches;
                int n = Mathf.Min(touches.Count, _optTouchStart.Length);
                for (int i = 0; i < n; i++)
                {
                    double start = touches[i].startTime.ReadValue();
                    if (start <= 0 || start == _optTouchStart[i]) continue;
                    _optTouchStart[i] = start;
                    Druecken(touches[i].startPosition.ReadValue());
                }
            }
            // Klicken
            if (zeigerFrei && maus.leftButton.wasPressedThisFrame && Druecken(maus.position.ReadValue()))
                _zeigerHalten = true;

            // Gamepad im offenen Feld
            if (_optOffen && pad != null)
            {
                if (pad.dpad.right.wasPressedThisFrame)
                    RioZielhilfe.Stufe = (RioZielhilfeStufe)Mathf.Min(2, (int)RioZielhilfe.Stufe + 1);
                if (pad.dpad.left.wasPressedThisFrame)
                    RioZielhilfe.Stufe = (RioZielhilfeStufe)Mathf.Max(0, (int)RioZielhilfe.Stufe - 1);
            }

            Zeigen(_optFeld, _optOffen);
            if (!_optOffen) return;

            int stufe = (int)RioZielhilfe.Stufe;
            if (stufe != _optStufeGezeigt)
            {
                _optStufeGezeigt = stufe;
                for (int i = 0; i < 3; i++) Waehlen(_optStufe[i], i == stufe);
            }
            int kugel = RioKugelKamera.Eingeschaltet ? 0 : 1;
            if (kugel != _optKugelGezeigt)
            {
                _optKugelGezeigt = kugel;
                for (int i = 0; i < 2; i++) Waehlen(_optKugel[i], i == kugel);
            }
        }

        /// <summary>Tippen oder Klicken; true, wenn ein Knopf getroffen wurde.</summary>
        bool Druecken(Vector2 wo)
        {
            if (_optKnopf.rt.gameObject.activeInHierarchy && Trifft(_optKnopf.rt, wo))
            {
                _optOffen = !_optOffen;
                if (_optOffen) _devOffen = false;
                return true;
            }
            if (DevDruecken(wo)) return true;
            if (!_optOffen) return false;
            bool getroffen = Trifft(_optFeld, wo);
            for (int i = 0; i < 3; i++)
                if (Trifft(_optStufe[i].rt, wo)) RioZielhilfe.Stufe = (RioZielhilfeStufe)i;
            if (Trifft(_optKugel[0].rt, wo) && !RioKugelKamera.Eingeschaltet) RioKugelKamera.Eingeschaltet = true;
            if (Trifft(_optKugel[1].rt, wo) && RioKugelKamera.Eingeschaltet) RioKugelKamera.Eingeschaltet = false;
            return getroffen;
        }

        static bool Trifft(RectTransform rt, Vector2 schirm) =>
            RectTransformUtility.RectangleContainsScreenPoint(rt, schirm, null);

        static void Waehlen(Feld f, bool an)
        {
            var c = an ? Waldgruen : Dunkelgruen;
            c.a = an ? 1f : 0.75f;
            f.flaeche.color = c;
            f.text.color = an ? SandHell : Sand;
            f.text.font = RioUi.Schrift(an ? RioSchrift.Titel : RioSchrift.Text);
            f.text.fontSharedMaterial = RioUi.SchattenMaterial(f.text.font);
        }

        /// <summary>
        /// Mit offenem Feld (Optionen oder Developer) bleibt der Mauszeiger frei: die Kamera faengt
        /// ihn sonst beim Klick wieder ein. Laeuft vor der Kamera.
        /// </summary>
        void LateUpdate()
        {
            if ((_optOffen || _devOffen) && Mouse.current != null && Touchscreen.current == null
                && Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}
