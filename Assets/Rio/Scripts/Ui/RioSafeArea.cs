using UnityEngine;

namespace Rio.Ui
{
    /// <summary>
    /// Haelt ein RectTransform in der Safe Area des Schirms (Notch,
    /// abgerundete Ecken, Gestenleiste). Alles, was als Kind darin liegt,
    /// wird nie abgeschnitten. Prueft jedes Bild, ob sich Schirm oder Safe
    /// Area geaendert haben (Drehen, Fenstergroesse).
    ///
    /// Zum Testen im Editor: <see cref="Test"/> setzt eine eigene Safe Area
    /// (Anteile 0..1, z. B. Notch links 0,04), null schaltet zurueck.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class RioSafeArea : MonoBehaviour
    {
        /// <summary>Test-Safe-Area als Anteile des Schirms (xMin, yMin, Breite, Hoehe); null: echte.</summary>
        public static Rect? Test;

        RectTransform _rt;
        Rect _gemerkt;
        Vector2Int _schirm;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => Test = null;

        void Awake() => _rt = (RectTransform)transform;

        void OnEnable() => Anwenden(true);

        void Update() => Anwenden(false);

        /// <summary>
        /// Die Safe Area in Bildpunkten - wie Screen.safeArea, aber mit der
        /// Test-Safe-Area. Alle Menues lesen hier, damit ein Test alle trifft.
        /// </summary>
        public static Rect Pixel
        {
            get
            {
                if (!Test.HasValue) return Screen.safeArea;
                var a = Test.Value;
                float w = Screen.width, h = Screen.height;
                return new Rect(a.x * w, a.y * h, a.width * w, a.height * h);
            }
        }

        /// <summary>Die Safe Area als Anteile 0..1 des Schirms.</summary>
        public static Rect Anteile
        {
            get
            {
                if (Test.HasValue) return Test.Value;
                var s = Screen.safeArea;
                float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
                return new Rect(s.xMin / w, s.yMin / h, s.width / w, s.height / h);
            }
        }

        void Anwenden(bool immer)
        {
            var a = Anteile;
            var schirm = new Vector2Int(Screen.width, Screen.height);
            if (!immer && a == _gemerkt && schirm == _schirm) return;
            _gemerkt = a;
            _schirm = schirm;
            _rt.anchorMin = a.min;
            _rt.anchorMax = a.max;
            _rt.offsetMin = _rt.offsetMax = Vector2.zero;
        }
    }
}
