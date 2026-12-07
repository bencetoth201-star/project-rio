using System;
using System.IO;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Kamera: Vorschau ueber eine eigene kleine Kamera in eine
    /// RenderTexture, nur solange die App vorn ist. Zwei Arten: Selfie
    /// (vor dem Gesicht, schaut zur Figur) und Foto (vom Kopf nach vorn).
    /// Ziehen auf der Vorschau oder der rechte Stick schwenken.
    ///
    /// Der Ausloeser rendert ein Foto (720 breit) und legt es als PNG in
    /// den Galerie-Ordner des Spiels (Application.persistentDataPath/
    /// Galerie) - nicht in die Fotos des Telefons. Das Vorschaubildchen
    /// unten links zeigt das letzte Foto gross.
    ///
    /// Selfie: Die Figur haelt das Handy vor sich hoch (Ebene „Selfie" im
    /// Animator, RioHandyInHand), die Kamera sitzt im Handy. Unten im Bild
    /// vier Posen (<see cref="Posen"/>); noch einmal tippen nimmt sie
    /// zurueck.
    /// </summary>
    [DefaultExecutionOrder(600)]
    public class RioAppKamera : RioHandyApp
    {
        public const string OrdnerName = "Galerie";
        const int FotoBreite = 720;

        // Selfie im Handy: Ziel vom Kopfknochen zur linken Schulter (m) und
        // nach unten (m), senkrechter Bildwinkel in Grad. Gerechnet fuer
        // das Hochformat der Vorschau (etwa 3:4) und die Selfie-Clips.
        const float SelfieSeite = 0.15f, SelfieTiefer = 0.07f, SelfieSicht = 84f;

        /// <summary>Knopftexte; die Clips heissen „Selfie" + Name ohne Umlaut (RioHandyInHand.PosenZustaende).</summary>
        public static readonly string[] Posen = { "Winken", "Jubeln", "Lässig", "Stark" };

        public RectTransform fenster;
        public RawImage vorschau, ansicht;
        public RioHandyKnopf ausloeser, wechseln, galerie;
        public RioHandyKnopf[] posen;
        public RawImage letztes;
        public Text art, anzahl;

        /// <summary>Selfie-Art (sonst Foto nach vorn).</summary>
        public bool IstSelfie => _selfie;

        /// <summary>Gewaehlte Pose, -1: keine.</summary>
        public int Pose => _pose;

        Camera _cam;
        RenderTexture _rt;
        bool _selfie = true;
        int _pose = -1;
        float _gier, _nick;
        Texture2D _letztesBild;
        int _fotos = -1;
        Component _figur;
        Transform _kopf;

        public static string Ordner => Path.Combine(Application.persistentDataPath, OrdnerName);

        public static RioHandyApp Bauen(RioHandyBau b)
        {
            var app = b.AppWurzel<RioAppKamera>("App_Kamera", "Kamera");
            app.kopfTitel = b.Kopf(app.Rt, "Kamera", out app.zurueckKnopf);

            var maske = b.Rund("Fenster", app.Rt, Color.black, 24f);
            maske.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            app.fenster = maske.rectTransform;
            RioHandyBau.Fuellen(app.fenster, 12f, RioHandyBau.KopfHoehe + 2f, 12f, 132f);
            app.vorschau = b.Roh("Vorschau", app.fenster, null, Color.white);
            RioHandyBau.Fuellen(app.vorschau.rectTransform);
            app.ansicht = b.Roh("Ansicht", app.fenster, null, Color.white);
            RioHandyBau.Fuellen(app.ansicht.rectTransform);
            app.ansicht.gameObject.SetActive(false);

            var schild = b.Rund("Art", app.fenster, RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.72f), 19f);
            RioHandyBau.Setzen(schild.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f),
                               new Vector2(132f, 38f));
            app.art = b.Schrift("Text", schild.rectTransform, 19, FontStyle.Bold, TextAnchor.MiddleCenter, RioHandyFarben.SandHell);
            RioHandyBau.Fuellen(app.art.rectTransform);

            // Posen, unten im Bild (nur bei Selfie)
            const float rand = 10f, luecke = 8f, hoehe = 50f;
            float breite = (RioHandyBau.Breite - 24f - 2f * rand - (Posen.Length - 1) * luecke) / Posen.Length;
            app.posen = new RioHandyKnopf[Posen.Length];
            for (int i = 0; i < Posen.Length; i++)
            {
                var k = b.Knopf("Pose_" + i, app.fenster, new Vector2(breite, hoehe), RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.78f),
                                Posen[i], null, RioHandyFarben.SandHell, 19, 25f);
                RioHandyBau.Setzen(k.Rt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(rand + i * (breite + luecke), 12f),
                                   new Vector2(breite, hoehe));
                k.index = i;
                app.posen[i] = k;
            }

            app.ausloeser = b.KreisKnopf("Ausloeser", app.Rt, 96f, RioHandyFarben.A(RioHandyFarben.SandHell, 0.95f), "Ausloeser",
                                         RioHandyFarben.Waldgruen, 0.92f);
            RioHandyBau.Setzen(app.ausloeser.Rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f),
                               new Vector2(96f, 96f));

            var g = b.Rund("Galerie", app.Rt, RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.8f), 16f);
            RioHandyBau.Setzen(g.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 38f), new Vector2(72f, 72f));
            app.galerie = g.gameObject.AddComponent<RioHandyKnopf>();
            app.galerie.flaeche = g;
            app.letztes = b.Roh("Letztes", g.rectTransform, null, Color.white);
            RioHandyBau.Fuellen(app.letztes.rectTransform, 5f, 5f, 5f, 5f);
            app.letztes.gameObject.SetActive(false);
            app.anzahl = b.Schrift("Anzahl", app.Rt, 18, FontStyle.Normal, TextAnchor.UpperCenter, RioHandyFarben.Sand);
            RioHandyBau.Setzen(app.anzahl.rectTransform, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(66f, 36f),
                               new Vector2(120f, 26f));

            app.wechseln = b.KreisKnopf("Wechseln", app.Rt, 72f, RioHandyFarben.A(RioHandyFarben.Waldgruen, 0.9f), "Wechseln",
                                        RioHandyFarben.SandHell, 0.6f);
            RioHandyBau.Setzen(app.wechseln.Rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 38f),
                               new Vector2(72f, 72f));
            return app;
        }

        protected override void Einrichten()
        {
            ausloeser.Gedrueckt += Foto;
            wechseln.Gedrueckt += () =>
            {
                _selfie = !_selfie;
                _gier = _nick = 0f;
                ArtZeigen();
            };
            if (posen != null)
                for (int i = 0; i < posen.Length; i++)
                {
                    int n = i;
                    posen[i].Gedrueckt += () => PoseWaehlen(n);
                }
            galerie.Gedrueckt += () =>
            {
                if (_letztesBild == null) return;
                ansicht.texture = _letztesBild;
                ansicht.gameObject.SetActive(!ansicht.gameObject.activeSelf);
            };
            ArtZeigen();
        }

        void ArtZeigen()
        {
            art.text = _selfie ? "SELFIE" : "FOTO";
            if (posen == null) return;
            for (int i = 0; i < posen.Length; i++)
            {
                if (posen[i].gameObject.activeSelf != _selfie) posen[i].gameObject.SetActive(_selfie);
                if (posen[i].flaeche is Image f)
                    f.color = i == _pose ? RioHandyFarben.Blattgruen : RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.78f);
            }
            KnoepfeNeu();
        }

        /// <summary>Pose an; dieselbe noch einmal: wieder aus.</summary>
        void PoseWaehlen(int i)
        {
            _pose = _pose == i ? -1 : i;
            ArtZeigen();
        }

        public override RioHandyKnopf StartFokus => ausloeser;

        public override void Zeigen()
        {
            KameraBauen();
            if (_fotos < 0) FotosZaehlen();
        }

        public override void Verbergen()
        {
            if (_cam != null) _cam.enabled = false;
            ansicht.gameObject.SetActive(false);
            // Beim naechsten Mal ohne Pose anfangen
            _pose = -1;
            ArtZeigen();
        }

        public override bool Zurueck()
        {
            if (!ansicht.gameObject.activeSelf) return false;
            ansicht.gameObject.SetActive(false);
            return true;
        }

        void OnDestroy()
        {
            if (_cam != null) Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            if (_letztesBild != null) Destroy(_letztesBild);
        }

        void KameraBauen()
        {
            var r = fenster.rect;
            int w = Mathf.Max(64, Mathf.RoundToInt(r.width * 1.5f));
            int h = Mathf.Max(64, Mathf.RoundToInt(r.height * 1.5f));
            if (_rt == null || _rt.width != w || _rt.height != h)
            {
                if (_rt != null) _rt.Release();
                _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "RioHandyKamera" };
                _rt.Create();
                vorschau.texture = _rt;
            }
            if (_cam == null)
            {
                var go = new GameObject("RioHandyKamera");
                go.transform.SetParent(Handy.transform, false);
                _cam = go.AddComponent<Camera>();
                _cam.nearClipPlane = 0.05f;
                _cam.farClipPlane = 1500f;
                var d = _cam.GetUniversalAdditionalCameraData();
                d.renderPostProcessing = false;
                var haupt = Camera.main;
                if (haupt != null)
                {
                    _cam.cullingMask = haupt.cullingMask & ~(1 << 5);
                    _cam.clearFlags = haupt.clearFlags;
                    _cam.backgroundColor = haupt.backgroundColor;
                }
            }
            _cam.targetTexture = _rt;
            _cam.enabled = false;
        }

        public override void Jedesbild()
        {
            if (_cam == null) return;
            bool an = Vorn && Stellen();
            if (_cam.enabled != an) _cam.enabled = an;
        }

        /// <summary>
        /// Nach dem Animator und nach RioHandyInHand (Reihenfolge 600): Erst
        /// dann steht das Handy in der Hand dort, wo es in diesem Bild ist.
        /// </summary>
        void LateUpdate()
        {
            if (_cam != null && _cam.enabled) Stellen();
        }

        /// <summary>Kamera an den Kopf der Figur (Selfie: ins Handy in der Hand). false: keine Figur.</summary>
        bool Stellen()
        {
            var figur = Handy.Spieler;
            if (figur == null) return false;
            if (figur != _figur)
            {
                _figur = figur;
                var anim = figur.GetComponent<Animator>();
                _kopf = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            }
            Vector3 kopf = _kopf != null ? _kopf.position : figur.transform.position + Vector3.up * 1.6f;
            Vector3 vor = figur.transform.forward;
            vor.y = 0f;
            if (vor.sqrMagnitude < 1e-4f) vor = Vector3.forward;
            vor.Normalize();
            Vector3 rechts = Vector3.Cross(Vector3.up, vor);
            var schwenk = Quaternion.AngleAxis(_gier, Vector3.up) * Quaternion.AngleAxis(_nick, rechts);
            var inHand = Handy.InHand;
            if (_selfie && inHand != null && inHand.SelfieBereit)
            {
                // Im Handy. Das Handy ist nur eine Armlaenge weg: die Kamera
                // zielt neben das Kinn zur linken Schulter und sieht weit, so
                // stehen das Gesicht oben und der linke Arm mit der Pose im Bild.
                // Schwenken dreht nur ein wenig.
                var geraet = inHand.Geraet;
                Vector3 ort = geraet.position + geraet.forward * 0.008f;
                Vector3 blick = kopf - rechts * SelfieSeite - Vector3.up * SelfieTiefer - ort;
                _cam.transform.position = ort;
                _cam.transform.rotation = Quaternion.AngleAxis(_gier * 0.5f, Vector3.up)
                                          * Quaternion.AngleAxis(-_nick * 0.5f, Vector3.Cross(Vector3.up, blick).normalized)
                                          * Quaternion.LookRotation(blick, Vector3.up);
                _cam.fieldOfView = SelfieSicht;
            }
            else if (_selfie)
            {
                Vector3 versatz = schwenk * (vor * 0.62f + rechts * 0.12f + Vector3.up * 0.06f);
                _cam.transform.position = kopf + versatz;
                _cam.transform.rotation = Quaternion.LookRotation(kopf + Vector3.up * 0.03f - _cam.transform.position, Vector3.up);
                _cam.fieldOfView = 62f;
            }
            else
            {
                _cam.transform.position = kopf + Vector3.up * 0.06f + vor * 0.25f;
                _cam.transform.rotation = Quaternion.LookRotation(schwenk * vor, Vector3.up);
                _cam.fieldOfView = 55f;
            }
            return true;
        }

        public override bool ZiehenAn(Vector2 schirm) =>
            !ansicht.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(fenster, schirm, null);

        public override void Ziehen(Vector2 schritt) => Schwenken(schritt * 0.25f);

        public override bool Stick(RioHandyKnopf fokus, Vector2 wert)
        {
            Schwenken(wert * (110f * Time.unscaledDeltaTime));
            return true;
        }

        void Schwenken(Vector2 grad)
        {
            float richtung = _selfie ? -1f : 1f;
            _gier = Mathf.Clamp(_gier + grad.x * richtung, _selfie ? -70f : -180f, _selfie ? 70f : 180f);
            _nick = Mathf.Clamp(_nick - grad.y, -35f, 35f);
        }

        void Foto()
        {
            if (_cam == null || !Stellen()) return;
            var r = fenster.rect;
            int h = Mathf.RoundToInt(FotoBreite * r.height / Mathf.Max(1f, r.width));
            var rt = RenderTexture.GetTemporary(FotoBreite, h, 24, RenderTextureFormat.ARGB32);
            var vorher = _cam.targetTexture;
            _cam.targetTexture = rt;
            _cam.Render();
            _cam.targetTexture = vorher;

            var aktiv = RenderTexture.active;
            RenderTexture.active = rt;
            var bild = new Texture2D(FotoBreite, h, TextureFormat.RGB24, false) { name = "RioFoto" };
            bild.ReadPixels(new Rect(0, 0, FotoBreite, h), 0, 0);
            bild.Apply(false, false);
            RenderTexture.active = aktiv;
            RenderTexture.ReleaseTemporary(rt);

            try
            {
                Directory.CreateDirectory(Ordner);
                string datei = Path.Combine(Ordner, "Rio_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                File.WriteAllBytes(datei, bild.EncodeToPNG());
                Debug.Log("[Rio] Foto gespeichert: " + datei);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Rio] Foto nicht gespeichert: " + e.Message);
            }

            if (_letztesBild != null) Destroy(_letztesBild);
            _letztesBild = bild;
            letztes.texture = bild;
            letztes.gameObject.SetActive(true);
            _fotos = Mathf.Max(0, _fotos) + 1;
            AnzahlZeigen();

            Handy.Blitz();
            Handy.Klang(Handy.Mittel.ausloeser, 0.9f);
            RioHaptik.Stoss(35, 200);
        }

        void FotosZaehlen()
        {
            try
            {
                _fotos = Directory.Exists(Ordner) ? Directory.GetFiles(Ordner, "*.png").Length : 0;
            }
            catch (Exception)
            {
                _fotos = 0;
            }
            AnzahlZeigen();
        }

        void AnzahlZeigen() => anzahl.text = _fotos == 1 ? "1 Foto" : RioHandyTexte.Zahl(_fotos) + " Fotos";
    }
}
