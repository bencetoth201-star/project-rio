using Rio.Kampf;
using Rio.Player;
using UnityEngine;

namespace Rio.Figur
{
    /// <summary>
    /// Zweibein am Lauf einer schweren Waffe (Maschinengewehr): zwei Beine,
    /// die im Liegen nach unten ausklappen und beim Robben, Aufstehen und
    /// Wegstecken wieder an den Lauf klappen.
    ///
    /// Aus Code gebaut, wie das Messer: das MG-Modell hat keins. Die Beine
    /// richten sich nach der Schwerkraft, nicht nach den Achsen des
    /// Modells - so stehen sie auf dem Boden, egal wie das Modell gedreht
    /// eingehaengt ist.
    ///
    /// Ausgeklappt: Streuung und Rueckstoss sinken auf
    /// RioWaffenDaten.zweibeinRuhe (RioFigurSchuss fragt
    /// <see cref="RioFigurSchuss.ZweibeinAusgeklappt"/>), und im Anschlag
    /// darf die Kamera nur zweibeinGrenze Grad zur Seite - um die Richtung,
    /// in der das Zweibein aufgesetzt wurde.
    ///
    /// Haengt RioFigurWaffenwahl an das Modell, wenn die Waffendatei
    /// "zweibein" hat.
    /// </summary>
    [DefaultExecutionOrder(-55)]
    public class RioFigurZweibein : MonoBehaviour
    {
        [Tooltip("Wo die Beine am Lauf sitzen, Anteil vom Griff zur Muendung.")]
        [Range(0f, 1f)] public float sitz = 0.72f;
        [Tooltip("Beinlaenge in Metern.")]
        public float laenge = 0.30f;
        [Tooltip("Gespreizt um so viel Grad je Bein.")]
        public float spreizen = 20f;
        [Tooltip("Sekunden zum Aus- und Einklappen.")]
        public float dauer = 0.35f;

        /// <summary>0 eingeklappt, 1 ausgeklappt.</summary>
        public float Ausgeklappt => _klapp;

        RioFigurSchuss _schuss;
        RioFigurWaffe _waffe;
        float _grenze = 28f;
        Transform _muendung, _links, _rechts, _halter;
        CharacterController _cc;
        float _klapp;
        bool _haelt;
        float _richtung;

        /// <summary>Baut die Beine an ein Waffenmodell. muendung: Punkt der Muendung im Modell.</summary>
        public static RioFigurZweibein Anbauen(GameObject modell, Transform muendung,
                                               float grenze, RioFigurSchuss schuss)
        {
            var z = modell.GetComponent<RioFigurZweibein>();
            if (z == null) z = modell.AddComponent<RioFigurZweibein>();
            z._muendung = muendung;
            z._schuss = schuss;
            z._grenze = grenze;
            z.Bauen();
            return z;
        }

        void Bauen()
        {
            if (_halter != null) return;
            _halter = new GameObject("Zweibein").transform;
            _halter.SetParent(transform, false);
            _halter.localPosition = _muendung != null ? _muendung.localPosition * sitz : Vector3.zero;
            _links = Bein("BeinLinks");
            _rechts = Bein("BeinRechts");
            _waffe = GetComponentInParent<RioFigurWaffe>();
            _cc = GetComponentInParent<CharacterController>();
        }

        Transform Bein(string name)
        {
            var dreh = new GameObject(name).transform;
            dreh.SetParent(_halter, false);
            var stab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(stab.GetComponent<Collider>());
            stab.name = "Stab";
            stab.layer = gameObject.layer;
            stab.transform.SetParent(dreh, false);
            stab.transform.localScale = new Vector3(0.014f, 0.014f, laenge);
            stab.transform.localPosition = new Vector3(0f, 0f, laenge * 0.5f);
            var fuss = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(fuss.GetComponent<Collider>());
            fuss.layer = gameObject.layer;
            fuss.transform.SetParent(dreh, false);
            fuss.transform.localScale = new Vector3(0.03f, 0.03f, 0.03f);
            fuss.transform.localPosition = new Vector3(0f, 0f, laenge);

            var m = RioKampfMittel.Da;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(0.13f, 0.13f, 0.12f));
            block.SetColor("_Color", new Color(0.13f, 0.13f, 0.12f));
            foreach (var r in dreh.GetComponentsInChildren<MeshRenderer>())
            {
                if (m != null && m.flach != null) r.sharedMaterial = m.flach;
                r.SetPropertyBlock(block);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return dreh;
        }

        void OnDisable()
        {
            _klapp = 0f;
            if (_schuss != null) _schuss.ZweibeinAusgeklappt = false;
            if (_haelt) Loesen();
        }

        void Update()
        {
            if (_halter == null) return;
            var haltung = RioFigurHaltung.Spieler;
            bool liegt = haltung != null && haltung.Haltung == RioHaltung.Liegen && !haltung.Wechselt;
            Vector3 v = _cc != null ? _cc.velocity : Vector3.zero;
            v.y = 0f;
            bool robbt = v.sqrMagnitude > 0.01f;
            bool soll = liegt && !robbt;

            float vorher = _klapp;
            _klapp = Mathf.MoveTowards(_klapp, soll ? 1f : 0f, Time.deltaTime / Mathf.Max(dauer, 0.01f));
            if (vorher < 1f && _klapp >= 1f)
            {
                // Aufgesetzt: Richtung merken, um die sich der Blick drehen darf
                _richtung = _cc != null ? _cc.transform.eulerAngles.y : transform.eulerAngles.y;
            }
            bool aus = _klapp >= 0.999f;
            if (_schuss != null) _schuss.ZweibeinAusgeklappt = aus;

            bool zielt = _waffe != null && _waffe.Zielt;
            if (aus && zielt)
            {
                ThirdPersonCamera.GierMitte = _richtung;
                ThirdPersonCamera.GierGrenze = Mathf.Min(ThirdPersonCamera.GierGrenze, _grenze);
                _haelt = true;
            }
            else if (_haelt) Loesen();
        }

        void Loesen()
        {
            // Nichts zurueckzusetzen: die Grenze setzt RioFigurHaltung in
            // jedem Bild neu, solange die Figur liegend zielt, und gibt sie
            // frei, sobald nicht mehr.
            _haelt = false;
        }

        void LateUpdate()
        {
            if (_halter == null || _muendung == null) return;
            // Lauf: vom Griff (Modellursprung) zur Muendung
            Vector3 lauf = (_muendung.position - transform.position).normalized;
            if (lauf.sqrMagnitude < 0.5f) return;
            Vector3 unten = Vector3.ProjectOnPlane(Vector3.down, lauf).normalized;
            if (unten.sqrMagnitude < 0.5f) unten = Vector3.down;
            Vector3 seite = Vector3.Cross(lauf, unten).normalized;
            float k = Mathf.SmoothStep(0f, 1f, _klapp);
            Stellen(_links, lauf, unten, seite, 1f, k);
            Stellen(_rechts, lauf, unten, seite, -1f, k);
        }

        void Stellen(Transform bein, Vector3 lauf, Vector3 unten, Vector3 seite, float s, float k)
        {
            // Eingeklappt: am Lauf entlang nach vorn, dicht beieinander.
            // Ausgeklappt: nach unten, leicht nach vorn und gespreizt.
            Vector3 zu = (lauf + unten * 0.08f + seite * (0.03f * s)).normalized;
            float w = spreizen * Mathf.Deg2Rad;
            Vector3 auf = (unten * Mathf.Cos(w) + seite * (Mathf.Sin(w) * s) + lauf * 0.25f).normalized;
            Vector3 richtung = Vector3.Slerp(zu, auf, k);
            bein.rotation = Quaternion.LookRotation(richtung, -lauf);
        }
    }
}
