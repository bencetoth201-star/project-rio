using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Zielscheibe auf einem Pfahl. Der innere Kreis zaehlt wie ein Kopf
    /// (x2), der Rest wie der Koerper. Faellt nach hinten um, wenn die
    /// Lebenspunkte weg sind, und klappt nach zwei Sekunden wieder hoch.
    /// Die Zielhilfe laesst Scheiben in Ruhe. Vorn ist +z: Bauen bekommt
    /// die Drehung, mit der die Scheibe zum Schuetzen schaut.
    /// </summary>
    [RequireComponent(typeof(RioLeben))]
    public class RioZielscheibe : MonoBehaviour
    {
        static readonly Color Sand = new Color(0.85f, 0.76f, 0.63f, 1f);
        static readonly Color Wald = new Color(0.18f, 0.37f, 0.24f, 1f);
        static readonly Color Erde = new Color(0.35f, 0.24f, 0.17f, 1f);

        RioLeben _leben;
        Transform _klappe;
        float _umgeklappt;

        /// <summary>Baut eine Scheibe; Durchmesser in Metern.</summary>
        public static RioZielscheibe Bauen(Transform eltern, Vector3 wo, Quaternion blick, float durchmesser = 0.9f)
        {
            var go = new GameObject("Zielscheibe");
            go.transform.SetParent(eltern, false);
            go.transform.SetPositionAndRotation(wo, blick);
            var leben = go.AddComponent<RioLeben>();
            leben.lebenMax = 150f;
            leben.wiederkommen = 2f;
            leben.zielhilfe = false;

            var m = RioKampfMittel.Da;
            Material mat = m != null ? m.flach : null;

            var pfahl = Teil(PrimitiveType.Cube, go.transform, mat, Erde);
            pfahl.localScale = new Vector3(0.08f, 1.1f, 0.08f);
            pfahl.localPosition = new Vector3(0f, 0.55f, -0.06f);

            var klappe = new GameObject("Klappe").transform;
            klappe.SetParent(go.transform, false);
            klappe.localPosition = new Vector3(0f, 1.1f, 0f);

            float r = durchmesser;
            var scheibe = Teil(PrimitiveType.Cube, klappe, mat, Sand);
            scheibe.localScale = new Vector3(r, r, 0.04f);
            scheibe.localPosition = new Vector3(0f, r * 0.5f, 0f);
            scheibe.gameObject.AddComponent<RioTrefferzone>().zone = RioZone.Koerper;

            var ring = Teil(PrimitiveType.Cube, klappe, mat, Wald);
            ring.localScale = new Vector3(r * 0.6f, r * 0.6f, 0.01f);
            ring.localPosition = new Vector3(0f, r * 0.5f, 0.025f);
            Object.Destroy(ring.GetComponent<Collider>());

            var mitte = Teil(PrimitiveType.Cube, klappe, mat, Erde);
            mitte.localScale = new Vector3(r * 0.24f, r * 0.24f, 0.02f);
            mitte.localPosition = new Vector3(0f, r * 0.5f, 0.035f);
            mitte.gameObject.AddComponent<RioTrefferzone>().zone = RioZone.Kopf;

            var s = go.AddComponent<RioZielscheibe>();
            s._klappe = klappe;
            leben.zielpunkt = mitte;
            var leiste = go.AddComponent<RioLebensleiste>();
            leiste.hoehe = 1.1f + r + 0.25f;
            return s;
        }

        static Transform Teil(PrimitiveType art, Transform eltern, Material mat, Color farbe)
        {
            var go = GameObject.CreatePrimitive(art);
            go.transform.SetParent(eltern, false);
            var r = go.GetComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", farbe);
            block.SetColor("_Color", farbe);
            r.SetPropertyBlock(block);
            return go.transform;
        }

        void Awake() => _leben = GetComponent<RioLeben>();

        void Update()
        {
            float ziel = _leben.Lebt ? 0f : 1f;
            _umgeklappt = Mathf.MoveTowards(_umgeklappt, ziel, Time.deltaTime / 0.3f);
            if (_klappe != null)
                _klappe.localRotation = Quaternion.Euler(-Mathf.SmoothStep(0f, 85f, _umgeklappt), 0f, 0f);
        }
    }
}
