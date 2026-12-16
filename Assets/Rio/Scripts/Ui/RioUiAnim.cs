using System.Collections.Generic;
using UnityEngine;

namespace Rio.Ui
{
    /// <summary>
    /// Kleine UI-Animationen ohne Tween-Bibliothek, unabhaengig von der
    /// Spielzeit (laufen auch bei Zeitlupe/Pause):
    /// Tippen (kurz kleiner, federt zurueck, optional Glanz), Einblenden
    /// und Ausblenden von Fenstern (CanvasGroup-Alpha plus leichte
    /// Skalierung). Ein einziges Objekt fuehrt alle aus.
    /// </summary>
    public class RioUiAnim : MonoBehaviour
    {
        class Lauf
        {
            public RectTransform rt;
            public CanvasGroup gruppe;
            public UnityEngine.UI.Image glanz;
            public float ab, dauer, von, bis, skalaVon, skalaBis;
            public bool tippen, deaktivieren;
        }

        static RioUiAnim _da;
        readonly List<Lauf> _laeufe = new List<Lauf>();

        static RioUiAnim Da
        {
            get
            {
                if (_da != null) return _da;
                var go = new GameObject("RioUiAnim");
                DontDestroyOnLoad(go);
                return _da = go.AddComponent<RioUiAnim>();
            }
        }

        /// <summary>Knopf angetippt: kurz auf tippSkala, federt zurueck; glanz blitzt auf.</summary>
        public static void Tippen(RectTransform rt, UnityEngine.UI.Image glanz = null)
        {
            if (rt == null) return;
            Da.Weg(rt);
            Da._laeufe.Add(new Lauf
            {
                rt = rt, glanz = glanz, ab = Time.unscaledTime, dauer = 0.22f, tippen = true,
                skalaVon = RioUi.T.tippSkala, skalaBis = 1f,
            });
            rt.localScale = Vector3.one * RioUi.T.tippSkala;
        }

        /// <summary>Fenster einblenden: Alpha 0 -> 1, Groesse 0,96 -> 1.</summary>
        public static void Einblenden(CanvasGroup g)
        {
            if (g == null) return;
            g.gameObject.SetActive(true);
            var rt = (RectTransform)g.transform;
            Da.Weg(rt);
            Da._laeufe.Add(new Lauf
            {
                rt = rt, gruppe = g, ab = Time.unscaledTime, dauer = RioUi.T.einblenden,
                von = 0f, bis = 1f, skalaVon = 0.96f, skalaBis = 1f,
            });
            g.alpha = 0f;
            rt.localScale = Vector3.one * 0.96f;
        }

        /// <summary>Fenster ausblenden, danach deaktivieren.</summary>
        public static void Ausblenden(CanvasGroup g)
        {
            if (g == null || !g.gameObject.activeSelf) return;
            var rt = (RectTransform)g.transform;
            Da.Weg(rt);
            Da._laeufe.Add(new Lauf
            {
                rt = rt, gruppe = g, ab = Time.unscaledTime, dauer = RioUi.T.ausblenden,
                von = g.alpha, bis = 0f, skalaVon = rt.localScale.x, skalaBis = 0.97f, deaktivieren = true,
            });
        }

        void Weg(RectTransform rt)
        {
            for (int i = _laeufe.Count - 1; i >= 0; i--)
                if (_laeufe[i].rt == rt) _laeufe.RemoveAt(i);
        }

        void Update()
        {
            float jetzt = Time.unscaledTime;
            for (int i = _laeufe.Count - 1; i >= 0; i--)
            {
                var l = _laeufe[i];
                if (l.rt == null) { _laeufe.RemoveAt(i); continue; }
                float t = Mathf.Clamp01((jetzt - l.ab) / Mathf.Max(0.01f, l.dauer));
                // Tippen: ueberschwingend zurueck; Fenster: weich
                float s = l.tippen ? 1f - Mathf.Pow(1f - t, 3f) * Mathf.Cos(t * 7f) : Mathf.SmoothStep(0f, 1f, t);
                l.rt.localScale = Vector3.one * Mathf.LerpUnclamped(l.skalaVon, l.skalaBis, s);
                if (l.gruppe != null) l.gruppe.alpha = Mathf.Lerp(l.von, l.bis, s);
                if (l.glanz != null)
                {
                    var c = l.glanz.color;
                    c.a = 0.55f * (1f - t);
                    l.glanz.color = c;
                }
                if (t < 1f) continue;
                l.rt.localScale = Vector3.one * l.skalaBis;
                if (l.deaktivieren) l.rt.gameObject.SetActive(false);
                _laeufe.RemoveAt(i);
            }
        }
    }
}
