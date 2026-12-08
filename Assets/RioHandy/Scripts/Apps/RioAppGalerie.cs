using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Galerie: alle Fotos der Kamera-App (RioAppKamera.Ordner, neuestes
    /// zuerst) als Raster mit drei Spalten. Antippen zeigt das Foto gross,
    /// Zurueck (oder nochmal tippen) schliesst es wieder.
    ///
    /// Die Vorschaubilder sind kleine RenderTextures (quadratisch
    /// zugeschnitten); geladen werden sie nach und nach, zwei je Bild, damit
    /// das Oeffnen nicht ruckelt. Das grosse Foto teilt sich eine Textur.
    /// </summary>
    public class RioAppGalerie : RioHandyApp
    {
        public RioHandyListe liste;
        public Text leer;
        public RectTransform gross;
        public RawImage grossBild;
        public AspectRatioFitter grossFormat;
        public RioHandyKnopf grossKnopf;

        const int Spalten = 3;
        const float Abstand = 8f;
        const int VorschauPx = 192;
        const int MaxFotos = 60;
        const int JeBild = 2;

        string[] _dateien = Array.Empty<string>();
        readonly List<RioHandyKnopf> _kacheln = new List<RioHandyKnopf>();
        readonly List<RawImage> _bilder = new List<RawImage>();
        readonly Dictionary<string, RenderTexture> _vorschau = new Dictionary<string, RenderTexture>();
        int _naechste;
        Texture2D _laden, _grossTex;
        int _offen = -1;

        public static RioHandyApp Bauen(RioHandyBau b)
        {
            var app = b.AppWurzel<RioAppGalerie>("App_Galerie", "Galerie");
            app.kopfTitel = b.Kopf(app.Rt, "Galerie", out app.zurueckKnopf);
            app.liste = b.Liste("Liste", app.Rt);
            RioHandyBau.Fuellen(app.liste.Rt, 0f, RioHandyBau.KopfHoehe, 0f, 0f);
            app.leer = b.Schrift("Leer", app.Rt, 22, FontStyle.Normal, TextAnchor.MiddleCenter, RioHandyFarben.Sand, true);
            app.leer.text = "Noch keine Fotos.\nMach welche mit der Kamera.";
            RioHandyBau.Fuellen(app.leer.rectTransform, 24f, RioHandyBau.KopfHoehe, 24f, 0f);

            // Grosses Foto: dunkler Grund ueber der Liste, Foto passt hinein
            var g = b.Kind("Gross", app.Rt);
            RioHandyBau.Fuellen(g, 0f, RioHandyBau.KopfHoehe, 0f, 0f);
            app.gross = g;
            var grund = b.Bild("Grund", g, null, RioHandyFarben.A(Color.black, 0.92f));
            RioHandyBau.Fuellen(grund.rectTransform);
            var rahmen = b.Rund("Rahmen", g, RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.9f), 20f);
            rahmen.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            RioHandyBau.Fuellen(rahmen.rectTransform, 10f, 10f, 10f, 10f);
            app.grossBild = b.Roh("Foto", rahmen.rectTransform, null, Color.white);
            app.grossFormat = app.grossBild.gameObject.AddComponent<AspectRatioFitter>();
            app.grossFormat.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            app.grossFormat.aspectRatio = 0.75f;
            // Die ganze Flaeche ist ein Knopf: tippen schliesst
            app.grossKnopf = g.gameObject.AddComponent<RioHandyKnopf>();
            app.grossKnopf.flaeche = grund;
            app.grossKnopf.fokussierbar = false;
            g.gameObject.SetActive(false);
            return app;
        }

        protected override void Einrichten()
        {
            grossKnopf.Gedrueckt += () => Zurueck();
        }

        public override void Zeigen()
        {
            var neu = DateienLesen();
            if (!Gleich(neu, _dateien))
            {
                _dateien = neu;
                KachelnBauen();
            }
            leer.gameObject.SetActive(_dateien.Length == 0);
            if (_offen >= 0) GrossSchliessen();
            liste.NachOben();
        }

        public override void Verbergen()
        {
            if (_offen >= 0) GrossSchliessen();
        }

        public override void Jedesbild()
        {
            // Vorschaubilder nach und nach laden
            for (int n = 0; n < JeBild && _naechste < _dateien.Length; _naechste++)
            {
                if (_bilder[_naechste].texture != null) continue;
                var rt = Vorschau(_dateien[_naechste]);
                _bilder[_naechste].texture = rt;
                _bilder[_naechste].color = rt != null ? Color.white : Color.clear;
                n++;
            }
        }

        static string[] DateienLesen()
        {
            string[] d;
            try
            {
                d = Directory.Exists(RioAppKamera.Ordner) ? Directory.GetFiles(RioAppKamera.Ordner, "Rio_*.png") : Array.Empty<string>();
            }
            catch (Exception)
            {
                d = Array.Empty<string>();
            }
            // Der Name ist der Zeitpunkt: rueckwaerts sortiert ist das neueste vorn
            Array.Sort(d, StringComparer.Ordinal);
            Array.Reverse(d);
            if (d.Length > MaxFotos) Array.Resize(ref d, MaxFotos);
            return d;
        }

        static bool Gleich(string[] a, string[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        void KachelnBauen()
        {
            Leeren(liste.inhalt);
            _kacheln.Clear();
            _bilder.Clear();
            _naechste = 0;

            // Vorschaubilder geloeschter Fotos freigeben
            var weg = new List<string>();
            foreach (var kv in _vorschau)
                if (Array.IndexOf(_dateien, kv.Key) < 0) weg.Add(kv.Key);
            for (int i = 0; i < weg.Count; i++)
            {
                _vorschau[weg[i]].Release();
                Destroy(_vorschau[weg[i]]);
                _vorschau.Remove(weg[i]);
            }

            var b = Handy.Bau;
            float k = (RioHandyBau.Breite - 2f * RioHandyBau.Rand - (Spalten - 1) * Abstand) / Spalten;
            for (int i = 0; i < _dateien.Length; i++)
            {
                int sp = i % Spalten, ze = i / Spalten;
                var kachel = b.Rund("Foto_" + i, liste.inhalt, RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.85f), 12f);
                kachel.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                RioHandyBau.Setzen(kachel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                                   new Vector2(RioHandyBau.Rand + sp * (k + Abstand), -(Abstand + ze * (k + Abstand))),
                                   new Vector2(k, k));
                _vorschau.TryGetValue(_dateien[i], out var rt);
                var bild = b.Roh("Bild", kachel.rectTransform, rt, rt != null ? Color.white : Color.clear);
                RioHandyBau.Fuellen(bild.rectTransform);
                var knopf = kachel.gameObject.AddComponent<RioHandyKnopf>();
                knopf.flaeche = kachel;
                knopf.index = i;
                int n = i;
                knopf.Gedrueckt += () => GrossOeffnen(n);
                _kacheln.Add(knopf);
                _bilder.Add(bild);
            }
            int zeilen = (_dateien.Length + Spalten - 1) / Spalten;
            liste.Hoehe(Abstand + zeilen * (k + Abstand) + 8f);
            KnoepfeNeu();
        }

        /// <summary>Kleines, quadratisch zugeschnittenes Bild eines Fotos (einmal je Datei).</summary>
        RenderTexture Vorschau(string datei)
        {
            if (_vorschau.TryGetValue(datei, out var rt) && rt != null) return rt;
            try
            {
                if (_laden == null) _laden = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "RioGalerieLaden" };
                if (!_laden.LoadImage(File.ReadAllBytes(datei))) return null;
                rt = new RenderTexture(VorschauPx, VorschauPx, 0) { name = "RioGalerieVorschau" };
                float w = _laden.width, h = _laden.height;
                // Mitte herausschneiden
                Vector2 s = w < h ? new Vector2(1f, w / h) : new Vector2(h / w, 1f);
                Graphics.Blit(_laden, rt, s, (Vector2.one - s) * 0.5f);
                _vorschau[datei] = rt;
                return rt;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Rio] Vorschau nicht geladen: " + e.Message);
                return null;
            }
        }

        void GrossOeffnen(int i)
        {
            if (i < 0 || i >= _dateien.Length) return;
            try
            {
                if (_grossTex == null) _grossTex = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "RioGalerieGross" };
                if (!_grossTex.LoadImage(File.ReadAllBytes(_dateien[i]))) return;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Rio] Foto nicht geladen: " + e.Message);
                return;
            }
            _offen = i;
            grossBild.texture = _grossTex;
            grossFormat.aspectRatio = (float)_grossTex.width / Mathf.Max(1, _grossTex.height);
            gross.gameObject.SetActive(true);
            liste.gameObject.SetActive(false);
            kopfTitel.text = (i + 1) + " / " + _dateien.Length;
            KnoepfeNeu();
        }

        void GrossSchliessen()
        {
            int war = _offen;
            _offen = -1;
            gross.gameObject.SetActive(false);
            liste.gameObject.SetActive(true);
            kopfTitel.text = titel;
            KnoepfeNeu();
            if (war >= 0 && war < _kacheln.Count)
            {
                liste.Zeigen(_kacheln[war].Rt);
                Handy.FokusAuf(_kacheln[war]);
            }
        }

        public override bool Zurueck()
        {
            if (_offen < 0) return false;
            GrossSchliessen();
            return true;
        }

        public override RioHandyKnopf StartFokus =>
            _offen < 0 && _kacheln.Count > 0 ? _kacheln[0] : null;

        void OnDestroy()
        {
            foreach (var kv in _vorschau)
                if (kv.Value != null)
                {
                    kv.Value.Release();
                    Destroy(kv.Value);
                }
            _vorschau.Clear();
            if (_laden != null) Destroy(_laden);
            if (_grossTex != null) Destroy(_grossTex);
        }
    }
}
