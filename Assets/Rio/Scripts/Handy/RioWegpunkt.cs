using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Rio.Handy
{
    /// <summary>
    /// Der Wegpunkt, den man in der Karten-App setzt. Das HUD zeigt
    /// Richtung und Entfernung (RioHandy.HUD). Missionen koennen ihn genauso
    /// setzen.
    /// </summary>
    public static class RioWegpunkt
    {
        public static bool Gesetzt { get; private set; }
        public static Vector3 Ort { get; private set; }
        public static event Action Geaendert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Gesetzt = false;
            Geaendert = null;
        }

        public static void Setzen(Vector3 ort)
        {
            Ort = ort;
            Gesetzt = true;
            Geaendert?.Invoke();
        }

        public static void Loeschen()
        {
            if (!Gesetzt) return;
            Gesetzt = false;
            Geaendert?.Invoke();
        }
    }

    /// <summary>
    /// Die Weltkarte fuer das Handy: einmal von oben gerendert, das erste
    /// Mal, wenn die Karten-App aufgeht, und dann behalten. So passt sie
    /// immer zur Welt, die gerade gebaut ist, und es liegt kein Kartenbild
    /// im Repo, das veraltet.
    ///
    /// Der Bereich kommt aus den Weltgrenzen (WorldBounds, vom Weltbau);
    /// ohne sie aus allen Renderern.
    /// </summary>
    public static class RioWeltkarte
    {
        static RenderTexture _bild;
        static Rect _bereich;
        static bool _bereichDa;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _bild = null;
            _bereichDa = false;
        }

        /// <summary>Welt in x (Ost) und z (Nord): x, y = Minimum; Breite, Hoehe.</summary>
        public static Rect Bereich
        {
            get
            {
                if (!_bereichDa) BereichSuchen();
                return _bereich;
            }
        }

        /// <summary>Weltpunkt auf der Karte, 0 bis 1 (links unten 0, 0).</summary>
        public static Vector2 ZuKarte(Vector3 welt)
        {
            var b = Bereich;
            return new Vector2((welt.x - b.xMin) / b.width, (welt.z - b.yMin) / b.height);
        }

        /// <summary>Kartenpunkt in die Welt; die Hoehe vom Boden darunter.</summary>
        public static Vector3 ZuWelt(Vector2 karte)
        {
            var b = Bereich;
            var p = new Vector3(b.xMin + karte.x * b.width, 0f, b.yMin + karte.y * b.height);
            if (Physics.Raycast(new Vector3(p.x, 3000f, p.z), Vector3.down, out var hit, 6000f, ~0, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y;
            return p;
        }

        /// <summary>Das Bild der Karte; beim ersten Mal wird gerendert (ein Bild lang).</summary>
        public static Texture Bild
        {
            get
            {
                if (_bild == null) Rendern();
                return _bild;
            }
        }

        static void BereichSuchen()
        {
            _bereichDa = true;
            var grenzen = GameObject.Find("WorldBounds");
            if (grenzen != null)
            {
                var b = new Bounds();
                bool erst = true;
                foreach (var c in grenzen.GetComponentsInChildren<Collider>())
                {
                    if (erst) b = c.bounds;
                    else b.Encapsulate(c.bounds);
                    erst = false;
                }
                if (!erst)
                {
                    // Die Waende stehen aussen; ihre Dicke gehoert nicht zur Welt
                    b.Expand(new Vector3(-8f, 0f, -8f));
                    _bereich = Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
                    return;
                }
            }
            var alle = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.bounds.size.x < 20000f) alle.Encapsulate(r.bounds);
            if (alle.size.x < 100f) alle = new Bounds(Vector3.zero, new Vector3(8200f, 0f, 5600f));
            _bereich = Rect.MinMaxRect(alle.min.x, alle.min.z, alle.max.x, alle.max.z);
        }

        static void Rendern()
        {
            var b = Bereich;
            int breite = 1024;
            int hoehe = Mathf.Clamp(Mathf.RoundToInt(breite * b.height / b.width), 64, 2048);
            _bild = new RenderTexture(breite, hoehe, 24, RenderTextureFormat.ARGB32)
            {
                name = "RioWeltkarte", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            _bild.Create();

            var go = new GameObject("RioWeltkarteKamera");
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = b.height * 0.5f;
            cam.aspect = b.width / b.height;
            cam.transform.position = new Vector3(b.center.x, 2500f, b.center.y);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 3500f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RioHandyFarben.Hex(0x2B5566);
            cam.targetTexture = _bild;
            var d = cam.GetUniversalAdditionalCameraData();
            d.renderPostProcessing = false;
            d.renderShadows = false;

            bool nebel = RenderSettings.fog;
            RenderSettings.fog = false;
            try { cam.Render(); }
            finally
            {
                RenderSettings.fog = nebel;
                cam.targetTexture = null;
                UnityEngine.Object.Destroy(go);
            }
        }
    }
}
