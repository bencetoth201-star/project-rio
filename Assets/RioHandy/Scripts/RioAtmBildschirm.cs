using System;
using Rio.Inventar;
using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Rio.Inventar.RioInventarUi;

namespace Rio.Handy
{
    // One reusable set of keys. Only rebuild labels when changing pages.
    public sealed class RioAtmBildschirm : MonoBehaviour
    {
        readonly Image[] tasten = new Image[14];
        readonly TextMeshProUGUI[] texte = new TextMeshProUGUI[14];
        readonly Action[] aktionen = new Action[14];
        readonly AudioClip[] clips = new AudioClip[3];
        static readonly Color Braun = Hex(0x5E4A3C), Gruen = Hex(0x237449), Creme = Hex(0xE9E4DD);
        RioGeldautomat atm;
        CanvasGroup gruppe;
        RectTransform tafel;
        TextMeshProUGUI stand, hinweis, auszug;
        AudioSource ton;
        Rect sicher;
        int n, fokus, spalten, ersterFrame, zahl, konto, bar;
        bool ein, ziffern;
        float druck;

        void Awake()
        {
            var root = Kind("Banco ATM", transform);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            gruppe = root.gameObject.AddComponent<CanvasGroup>();
            tafel = Flaeche("Terminal", root, null, Creme);
            tafel.sizeDelta = new Vector2(940, 600);
            var kopf = Flaeche("Header", tafel, null, Braun);
            Position(kopf, 0, 0, 940, 82);
            Label("BANCO", 25, 0, 200, 82, 36, Color.white);
            stand = Label("", 218, 0, 700, 82, 29, Color.white);
            hinweis = Label("", 24, 87, 890, 76, 33, Braun);
            auszug = Label("", 30, 164, 880, 320, 28, Braun);
            auszug.alignment = TextAlignmentOptions.Left;
            auszug.richText = false;
            for (int i = 0; i < tasten.Length; i++)
            {
                var rt = Flaeche("Key", tafel, null, Braun);
                tasten[i] = rt.GetComponent<Image>();
                var text = Schrift("Label", rt, 32, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                Strecken(text.rectTransform);
                text.enableAutoSizing = true;
                text.fontSizeMin = 18;
                text.fontSizeMax = 32;
                texte[i] = text;
            }
            ton = gameObject.AddComponent<AudioSource>();
            ton.playOnAwake = false;
            ton.volume = .35f;
            gruppe.gameObject.SetActive(false);
        }

        static void Position(RectTransform rt, float x, float y, float w, float h)
        {
            var oben = new Vector2(0, 1);
            Platz(rt, oben, new Vector2(x, -y), new Vector2(w, h), oben);
        }

        TextMeshProUGUI Label(string text, int x, int y, int w, int h, int max, Color farbe)
        {
            var label = Schrift("Text", tafel, max, FontStyle.Bold, TextAnchor.MiddleCenter, farbe);
            Position(label.rectTransform, x, y, w, h);
            label.text = text;
            label.enableAutoSizing = true;
            label.fontSizeMin = 16;
            label.fontSizeMax = max;
            return label;
        }

        internal void Starten(RioGeldautomat geraet)
        {
            atm = geraet;
            gruppe.gameObject.SetActive(true);
            gruppe.alpha = 0;
            ersterFrame = Time.frameCount;
            sicher = default;
            Salden();
            Menue();
        }

        internal void Ende()
        {
            ton.Stop();
            gruppe.gameObject.SetActive(false);
        }

        void Salden()
        {
            konto = RioGeld.Kontostand;
            bar = RioInventar.Bargeld;
            stand.text = "Account  " + RioGeld.Text(konto) + "     Cash  " + RioGeld.Text(bar);
        }

        void Seite(string titel, int breite = 2)
        {
            for (int i = 0; i < n; i++) tasten[i].gameObject.SetActive(false);
            n = fokus = 0;
            spalten = breite;
            ziffern = false;
            hinweis.text = titel;
            auszug.text = "";
            druck = 0;
        }

        void Taste(string text, Action aktion, int x, int y, int w, int h)
        {
            var bild = tasten[n];
            bild.gameObject.SetActive(true);
            bild.rectTransform.localScale = Vector3.one;
            Position(bild.rectTransform, x, y, w, h);
            bild.color = n == fokus ? Gruen : Braun;
            texte[n].text = text;
            aktionen[n++] = aktion;
        }

        void Unten(bool zurueck = true)
        {
            if (zurueck) Taste("Back", () => Menue(), 24, 502, 438, 78);
            Taste("Exit", atm.Schliessen, 478, 502, 438, 78);
        }

        internal void Menue(string text = "Choose a service")
        {
            Seite(text);
            Salden();
            Taste("Withdraw", () => Betraege(false), 24, 178, 438, 140);
            Taste("Deposit", () => Betraege(true), 478, 178, 438, 140);
            Taste("Statement", Verlauf, 24, 336, 892, 136);
            Unten(false);
        }

        void Verlauf()
        {
            Seite("Recent transactions");
            var list = RioGeld.Buchungen;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Mathf.Min(6, list.Count); i++)
            {
                var b = list[i];
                string name = b.text ?? "";
                if (name.Length > 31) name = name.Substring(0, 30) + "…";
                sb.Append(name).Append("    ").AppendLine(RioGeld.Text(b.betrag, true));
            }
            auszug.text = sb.ToString();
            Unten();
        }

        void Betraege(bool einzahlen)
        {
            ein = einzahlen;
            Seite(ein ? "Deposit cash" : "Withdraw cash");
            for (int i = 0; i < Mathf.Min(4, atm.daten.schnell.Length); i++)
            {
                int wert = atm.daten.schnell[i];
                Taste(RioGeld.Text(wert), () => atm.Angebot(wert, ein), 24 + i%2*454, 166 + i/2*110, 438, 98);
            }
            Taste("Other amount", Ziffern, 24, 386, 892, 98);
            Unten();
        }

        void Ziffern()
        {
            Seite(RioGeld.Text(0), 3);
            zahl = 0;
            ziffern = true;
            for (int i = 0; i < 12; i++)
            {
                int k = i;
                Taste(i == 9 ? "Delete" : i == 11 ? "OK" : ((i+1)%11).ToString(),
                    () => Ziffer(k), 24 + i%3*300, 160 + i/3*83, 290, 75);
            }
            Unten();
        }

        void Ziffer(int k)
        {
            if (k == 11) { atm.Angebot(zahl, ein); return; }
            long neu = k == 9 ? zahl / 10 : (long)zahl*10 + (k+1)%11;
            if (neu <= int.MaxValue) zahl = (int)neu;
            hinweis.text = RioGeld.Text(zahl);
        }

        internal void Status(string text, string taste = null, Action weiter = null)
        {
            Seite(text);
            if (weiter != null) Taste(taste, weiter, 24, 205, 892, 152);
            Unten(false);
        }

        void Waehlen(int i)
        {
            tasten[fokus].color = Braun;
            tasten[fokus].rectTransform.localScale = Vector3.one;
            fokus = (i+n)%n;
            tasten[fokus].color = Gruen;
        }

        void Druecken(int i)
        {
            Waehlen(i);
            Ton(0);
            druck = Time.unscaledTime + .095f;
            tasten[i].rectTransform.localScale = Vector3.one * .95f;
            aktionen[i]();
            // The page can change on press. Keep feedback visible on the new page.
            if (druck == 0 && gruppe.gameObject.activeSelf)
            {
                druck = Time.unscaledTime + .095f;
                tasten[fokus].rectTransform.localScale = Vector3.one * .97f;
            }
        }

        internal void Eingabe(float alpha)
        {
            gruppe.alpha = alpha;
            Rect r = RioSafeArea.Pixel;
            if (sicher != r)
            {
                sicher = r;
                float faktor = Mathf.Min(r.width / 980, r.height / 925);
                tafel.localScale = Vector3.one * faktor;
                tafel.position = new Vector3(r.center.x, r.yMax - 320 * faktor);
            }
            if (Time.frameCount == ersterFrame) return;
            if (konto != RioGeld.Kontostand || bar != RioInventar.Bargeld) Salden();
            if (druck > 0 && Time.unscaledTime >= druck)
            {
                tasten[fokus].rectTransform.localScale = Vector3.one;
                druck = 0;
            }
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if (kb?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            { atm.Schliessen(); return; }
            var touch = Touchscreen.current?.primaryTouch;
            var maus = Mouse.current;
            bool tip = touch?.press.wasPressedThisFrame == true;
            if (tip || maus?.leftButton.wasPressedThisFrame == true)
            {
                Vector2 pos = tip ? touch.position.ReadValue() : maus.position.ReadValue();
                for (int i = 0; i < n; i++)
                    if (Trifft(tasten[i].rectTransform, pos)) { Druecken(i); return; }
                return;
            }
            if (ziffern && kb != null)
            {
                for (int i = 0; i <= 9; i++)
                {
                    var key = i == 0 ? Key.Digit0 : Key.Digit1 + (i-1);
                    if (kb[key].wasPressedThisFrame) { Druecken(i == 0 ? 10 : i-1); return; }
                }
                if (kb.backspaceKey.wasPressedThisFrame) { Druecken(9); return; }
                if (kb.enterKey.wasPressedThisFrame) { Druecken(11); return; }
            }
            if (kb?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) Waehlen(fokus-1);
            if (kb?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true) Waehlen(fokus+1);
            if (kb?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true) Waehlen(fokus-spalten);
            if (kb?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true) Waehlen(fokus+spalten);
            if (kb?.enterKey.wasPressedThisFrame == true || kb?.eKey.wasPressedThisFrame == true ||
                pad?.buttonSouth.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true) Druecken(fokus);
        }

        // Synthesized placeholders: key, rollers, shutter. Cached after first use.
        internal void Ton(int typ)
        {
            if (!clips[typ])
            {
                const int hz = 22050;
                float dauer = typ == 1 ? atm.daten.zaehlen : typ == 0 ? .055f : .12f;
                var samples = new float[Mathf.Clamp((int)(hz * dauer), 1, hz * 5)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i/hz;
                    float env = typ == 1 ? Mathf.Repeat(t * 15, 1) : (float)i/samples.Length;
                    float freq = typ == 0 ? 920 : typ == 1 ? 146 : 315;
                    samples[i] = Mathf.Sin(2*Mathf.PI*freq*t) * Mathf.Exp(-5*env);
                }
                clips[typ] = AudioClip.Create("ATM placeholder", samples.Length, 1, hz, false);
                clips[typ].SetData(samples, 0);
            }
            ton.PlayOneShot(clips[typ]);
        }
        void OnDestroy() { foreach (var clip in clips) if (clip) Destroy(clip); }
    }
}
