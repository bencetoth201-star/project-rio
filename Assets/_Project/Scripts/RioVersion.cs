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
        public const string Nummer = "0.01";

        RectTransform _sicher;
        Rect _gemerkt;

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
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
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
            rt.anchoredPosition = new Vector2(8f, 4f);
            rt.sizeDelta = new Vector2(200f, 20f);
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 13;
            t.alignment = TextAnchor.LowerLeft;
            t.color = new Color(0.96f, 0.92f, 0.84f, 0.55f);
            t.raycastTarget = false;
            t.text = "v" + Nummer;
            Anordnen();
        }

        void Update() => Anordnen();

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
