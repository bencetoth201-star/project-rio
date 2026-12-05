using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Lebensanzeige ueber einem <see cref="RioLeben"/>: zwei flache
    /// Vierecke in der Welt, immer zur Kamera gedreht. Keine Leinwand je
    /// Ziel - ein Dutzend Dummys kosten so zwei Draw Calls je Stueck und
    /// keinen Canvas-Neubau.
    /// </summary>
    public class RioLebensleiste : MonoBehaviour
    {
        static readonly Color Grund = new Color(0.12f, 0.23f, 0.17f, 0.85f);
        static readonly Color Voll = new Color(0.85f, 0.76f, 0.63f, 1f);
        static readonly Color Knapp = new Color(0.55f, 0.30f, 0.18f, 1f);

        public float hoehe = 2.1f;
        public float breite = 0.7f;

        RioLeben _leben;
        Transform _leiste, _fuellung;
        MeshRenderer _fuellRenderer;
        MaterialPropertyBlock _block;
        float _gezeigt = -1f;
        bool _knappGezeigt;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Awake()
        {
            _leben = GetComponent<RioLeben>();
            var m = RioKampfMittel.Da;
            _block = new MaterialPropertyBlock();
            _leiste = new GameObject("Lebensleiste").transform;
            _leiste.SetParent(transform, false);
            _leiste.localPosition = Vector3.up * hoehe;
            Viereck("Grund", _leiste, m != null ? m.balken : null, Grund, new Vector3(breite + 0.04f, 0.1f, 1f), 0.001f);
            var f = Viereck("Fuellung", _leiste, m != null ? m.balken : null, Voll, new Vector3(breite, 0.06f, 1f), 0f);
            _fuellung = f.transform;
            _fuellRenderer = f;
        }

        MeshRenderer Viereck(string name, Transform eltern, Material mat, Color farbe, Vector3 groesse, float hinten)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(eltern, false);
            go.transform.localScale = groesse;
            go.transform.localPosition = new Vector3(0f, 0f, hinten);
            var r = go.GetComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _block.SetColor(BaseColor, farbe);
            _block.SetColor(ColorId, farbe);
            r.SetPropertyBlock(_block);
            return r;
        }

        void LateUpdate()
        {
            if (_leben == null) return;
            bool an = _leben.Lebt;
            if (_leiste.gameObject.activeSelf != an) _leiste.gameObject.SetActive(an);
            if (!an) return;

            var k = Camera.main;
            if (k != null) _leiste.rotation = k.transform.rotation;

            float anteil = _leben.Anteil;
            if (!Mathf.Approximately(anteil, _gezeigt))
            {
                _gezeigt = anteil;
                // Von links nach rechts gefuellt: schmaler und nach links geschoben
                _fuellung.localScale = new Vector3(breite * anteil, 0.06f, 1f);
                _fuellung.localPosition = new Vector3(-breite * (1f - anteil) * 0.5f, 0f, 0f);
                bool knapp = anteil < 0.3f;
                if (knapp != _knappGezeigt || _gezeigt == anteil)
                {
                    _knappGezeigt = knapp;
                    var c = knapp ? Knapp : Voll;
                    _block.SetColor(BaseColor, c);
                    _block.SetColor(ColorId, c);
                    _fuellRenderer.SetPropertyBlock(_block);
                }
            }
        }
    }
}
