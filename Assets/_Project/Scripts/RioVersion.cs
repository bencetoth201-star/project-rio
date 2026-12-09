using UnityEngine;
using UnityEngine.UI;

namespace Rio
{
    /// <summary>
    /// Versionsnummer ganz klein unten links, damit jeder sieht, ob er den
    /// neuesten Stand hat. Bei JEDEM Update (Commit/Push) um 0.01 erhoehen:
    /// 0.01, 0.02, 0.03 ... - Bence und Felix gleichermassen.
    ///
    /// Legt sich beim Spielstart selbst an (eigene Leinwand ganz oben,
    /// Safe Area beachtet), nichts im Editor zuzuweisen.
    /// </summary>
    public class RioVersion : MonoBehaviour
    {
        /// <summary>Hier erhoehen.</summary>
        public const string Nummer = "0.04";

        RectTransform _sicher;
        Rect _gemerkt;
        Canvas _canvas;
        Text _text;
        float _skalaGemerkt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (FindAnyObjectByType<RioVersion>() != null) return;
            var go = new GameObject("RioVersion");
            DontDestroyOnLoad(go);
            go.AddComponent<RioVersion>();
        }

        void Awake()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 400;
            var skal = gameObject.AddComponent<CanvasScaler>();
            skal.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            skal.referenceResolution = new Vector2(1920f, 1080f);
            skal.screenMatchMode = CanvasScaler.ScreenMatchMode.Shrink;

            _sicher = new GameObject("Sicher", typeof(RectTransform)).GetComponent<RectTransform>();
            _sicher.SetParent(transform, false);

            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_sicher, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(10f, 6f);
            rt.sizeDelta = new Vector2(300f, 60f);
            _text = go.GetComponent<Text>();
            _text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _text.fontSize = 16;
            _text.fontStyle = FontStyle.Bold;
            _text.alignment = TextAnchor.LowerLeft;
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _text.color = new Color(0.96f, 0.92f, 0.84f, 0.85f);
            _text.raycastTarget = false;
            _text.text = "v" + Nummer;
            // Schatten: auch vor hellen Waenden und Himmel lesbar
            var schatten = go.AddComponent<Shadow>();
            schatten.effectColor = new Color(0f, 0f, 0f, 0.8f);
            schatten.effectDistance = new Vector2(1.5f, -1.5f);
            Anordnen();
        }

        void Update()
        {
            Anordnen();
            // Klein, aber nie unter 13 Bildpunkte auf dem Schirm (kleines Game-Fenster)
            float s = _canvas.scaleFactor;
            if (Mathf.Approximately(s, _skalaGemerkt)) return;
            _skalaGemerkt = s;
            _text.fontSize = Mathf.Max(16, Mathf.CeilToInt(13f / Mathf.Max(0.05f, s)));
        }

        void Anordnen()
        {
            var r = Screen.safeArea;
            if (r == _gemerkt) return;
            _gemerkt = r;
            float b = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            _sicher.anchorMin = new Vector2(r.xMin / b, r.yMin / h);
            _sicher.anchorMax = new Vector2(r.xMax / b, r.yMax / h);
            _sicher.offsetMin = _sicher.offsetMax = Vector2.zero;
        }
    }
}
