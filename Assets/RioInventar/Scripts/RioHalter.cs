using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rio.Inventar
{
    /// <summary>
    /// HeldItem-System: haengt gehaltene Props an die Hand der Figur.
    ///
    /// Jedes Prop ist ein Prefab mit <see cref="RioHaltegriff"/> (Hand,
    /// Lage, Drehung, Groesse). Der Halter legt je Prefab einmal eine
    /// Instanz an (Vorbereiten, nicht erst im Animation Event), haengt sie
    /// als Kind an RightHand bzw. LeftHand und blendet sie beim Zeigen ein
    /// und beim Ausblenden wieder aus (Groesse, blende Sekunden). Weil das
    /// Prop am Knochen haengt, folgt es jeder Animation ohne Nachfuehren.
    ///
    /// Benutzt von RioKonsum (Heal, Drogen); das Fenster "Griff einstellen"
    /// zeigt hierueber eine Vorschau und schreibt die Werte ins Prefab.
    /// Props haben keine Collider und werfen keinen Schatten.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioHalter : MonoBehaviour
    {
        /// <summary>Der Halter der Spielfigur, oder null.</summary>
        public static RioHalter Spieler { get; private set; }

        [Tooltip("Sekunden zum Ein- und Ausblenden des Props.")]
        [SerializeField] float blende = 0.12f;

        Animator _anim;
        Transform _rechts, _links;
        readonly Dictionary<GameObject, GameObject> _vorrat = new Dictionary<GameObject, GameObject>();
        GameObject _aktuell;
        RioHaltegriff _griff;
        float _anteil, _ziel;

        /// <summary>Das gerade gehaltene Prop (auch waehrend es ausblendet), oder null.</summary>
        public GameObject Aktuell => _aktuell;

        /// <summary>Der Griff des gehaltenen Props, oder null.</summary>
        public RioHaltegriff Griff => _griff;

        /// <summary>Halter an diesem Animator (einmal anlegen); als Spieler melden.</summary>
        public static RioHalter An(Animator anim, bool spieler)
        {
            if (anim == null) return null;
            var h = anim.GetComponent<RioHalter>();
            if (h == null) h = anim.gameObject.AddComponent<RioHalter>();
            if (spieler) Spieler = h;
            return h;
        }

        void Awake()
        {
            _anim = GetComponent<Animator>();
            if (_anim != null && _anim.isHuman)
            {
                _rechts = _anim.GetBoneTransform(HumanBodyBones.RightHand);
                _links = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
            }
        }

        void OnDestroy()
        {
            if (Spieler == this) Spieler = null;
            foreach (var kv in _vorrat)
                if (kv.Value != null) Destroy(kv.Value);
        }

        /// <summary>Der Hand-Knochen fuer diesen Griff.</summary>
        public Transform Hand(RioHaltegriff.Hand h) => h == RioHaltegriff.Hand.Links ? _links : _rechts;

        /// <summary>Instanz anlegen (versteckt), damit Zeigen spaeter nichts mehr bauen muss.</summary>
        public GameObject Vorbereiten(GameObject prefab)
        {
            if (prefab == null) return null;
            if (_vorrat.TryGetValue(prefab, out var da) && da != null) return da;
            var griff = prefab.GetComponent<RioHaltegriff>();
            var knochen = Hand(griff != null ? griff.hand : RioHaltegriff.Hand.Rechts);
            if (knochen == null) return null;
            var go = Instantiate(prefab, knochen, false);
            go.name = prefab.name;
            // Kein Collider (sonst stoesst die Figur an ihr eigenes Prop), kein Schatten
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
                Destroy(c);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);
            _vorrat[prefab] = go;
            return go;
        }

        /// <summary>Prop in die Hand (blendet ein). null: nichts.</summary>
        public void Zeigen(GameObject prefab)
        {
            var go = Vorbereiten(prefab);
            if (go == null) return;
            if (_aktuell != null && _aktuell != go) _aktuell.SetActive(false);
            if (_aktuell != go) _anteil = 0f;
            _aktuell = go;
            _griff = go.GetComponent<RioHaltegriff>();
            // Am richtigen Knochen? (Griff im Fenster auf die andere Hand gestellt)
            var knochen = Hand(_griff != null ? _griff.hand : RioHaltegriff.Hand.Rechts);
            if (knochen != null && go.transform.parent != knochen) go.transform.SetParent(knochen, false);
            _ziel = 1f;
            Anwenden();
            go.SetActive(true);
        }

        /// <summary>Prop ausblenden (danach versteckt).</summary>
        public void Ausblenden() => _ziel = 0f;

        /// <summary>Sofort weg, ohne Ausblenden.</summary>
        public void Weg()
        {
            if (_aktuell != null) _aktuell.SetActive(false);
            _aktuell = null;
            _griff = null;
            _anteil = _ziel = 0f;
        }

        void LateUpdate()
        {
            if (_aktuell == null) return;
            _anteil = Mathf.MoveTowards(_anteil, _ziel, Time.deltaTime / Mathf.Max(0.01f, blende));
            // Jedes Bild neu: so wirken Aenderungen im Fenster "Griff einstellen" sofort
            Anwenden();
            if (_anteil <= 0f && _ziel <= 0f) Weg();
        }

        void Anwenden()
        {
            float s = Mathf.SmoothStep(0f, 1f, _anteil);
            if (_griff != null) _griff.Anwenden(_aktuell.transform, Mathf.Max(0.001f, s));
            else _aktuell.transform.localScale = Vector3.one * Mathf.Max(0.001f, s);
        }
    }
}
