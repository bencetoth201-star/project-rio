using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Die Figur haelt das Handy, solange es offen ist: die Ebene „Handy"
    /// im Animator (rechter Arm und Kopf, Clip „Handy" aus
    /// Tools/blender/figur_bewegung.py) blendet in 0,25 s ein, ein kleines
    /// Handy liegt in der rechten Hand, der Bildschirm zum Gesicht. Eine
    /// Waffe in der Hand wird beim Oeffnen weggesteckt und beim Schliessen
    /// wieder gezogen.
    ///
    /// Selfie (Kamera-App vorn, Art Selfie): die Ebene „Selfie" blendet
    /// darueber ein. Der rechte Arm haelt das Handy hoch vors Gesicht, der
    /// linke Arm und der Oberkoerper machen die gewaehlte Pose (Clips
    /// Selfie, SelfieWinken, ...; Wechsel mit 0,3 s Ueberblendung). Die
    /// Beine kommen weiter aus der Grundebene, die Figur kann also gehen.
    ///
    /// Haengt das Handy selbst an die Spielfigur (RioHandy.InHandSuchen),
    /// sobald es sie findet.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class RioHandyInHand : MonoBehaviour
    {
        public const string Ebene = "Handy", SelfieEbene = "Selfie";
        const float Blende = 0.25f, PoseBlende = 0.3f;
        static readonly Vector3 Masse = new Vector3(0.074f, 0.152f, 0.009f);

        /// <summary>Zustaende der Ebene Selfie: ohne Pose, dann je Pose aus RioAppKamera.Posen.</summary>
        public static readonly string[] PosenZustaende = { "Selfie", "SelfieWinken", "SelfieJubeln", "SelfieLaessig", "SelfieStark" };

        static int[] _posenHash;

        /// <summary>Das kleine Handy in der Hand (Bildschirm zeigt entlang forward).</summary>
        public Transform Geraet => _geraet != null ? _geraet.transform : null;

        /// <summary>Selfie-Haltung steht und das Handy ist in der Hand: die Kamera kann hinein.</summary>
        public bool SelfieBereit => _selfie > 0.9f && _geraet != null && _geraet.activeSelf;

        Animator _anim;
        int _ebene = -1, _selfieEbene = -1, _pose = -2;
        float _gewicht, _selfie;
        RioWaffenInventar _inv;
        RioWaffenInventar.Eintrag _vorher;
        Transform _hand, _unterarm, _kopf;
        GameObject _geraet;

        /// <summary>An die Figur haengen, wenn ihr Animator die Ebene „Handy" hat.</summary>
        public static RioHandyInHand Anhaengen(GameObject figur)
        {
            var a = figur.GetComponent<Animator>();
            if (a == null || a.runtimeAnimatorController == null || !a.isHuman || a.GetLayerIndex(Ebene) < 0) return null;
            return figur.AddComponent<RioHandyInHand>();
        }

        void Awake()
        {
            _anim = GetComponent<Animator>();
            _ebene = _anim != null ? _anim.GetLayerIndex(Ebene) : -1;
            _selfieEbene = _anim != null ? _anim.GetLayerIndex(SelfieEbene) : -1;
            if (_posenHash == null)
            {
                _posenHash = new int[PosenZustaende.Length];
                for (int i = 0; i < PosenZustaende.Length; i++) _posenHash[i] = Animator.StringToHash(PosenZustaende[i]);
            }
            _inv = GetComponent<RioWaffenInventar>();
            if (_anim != null && _anim.isHuman)
            {
                _hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
                _unterarm = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _kopf = _anim.GetBoneTransform(HumanBodyBones.Head);
            }
            GeraetBauen();
            RioHandy.OffenGeaendert += Offen;
            if (RioHandy.IstOffen) Offen(true);
        }

        void OnDestroy()
        {
            RioHandy.OffenGeaendert -= Offen;
            if (_geraet != null) Destroy(_geraet);
        }

        void Offen(bool auf)
        {
            if (_inv == null) return;
            if (auf)
            {
                if (_inv.Aktuell != null && _inv.Faust != null && _inv.Aktuell != _inv.Faust)
                {
                    _vorher = _inv.Aktuell;
                    _inv.Waehlen(_inv.Faust);
                }
            }
            else
            {
                if (_vorher != null && _inv.Aktuell == _inv.Faust) _inv.Waehlen(_vorher);
                _vorher = null;
            }
        }

        void Update()
        {
            float ziel = RioHandy.IstOffen ? 1f : 0f;
            if (_gewicht != ziel)
            {
                _gewicht = Mathf.MoveTowards(_gewicht, ziel, Time.deltaTime / Blende);
                if (_ebene >= 0) _anim.SetLayerWeight(_ebene, Weich(_gewicht));
            }

            // Selfie: nur solange die Kamera-App vorn ist und Selfie zeigt
            var kamera = RioHandy.IstOffen && RioHandy.Da != null ? RioHandy.Da.Vorn as RioAppKamera : null;
            bool selfie = kamera != null && kamera.IstSelfie && _selfieEbene >= 0;
            float selfieZiel = selfie ? 1f : 0f;
            if (_selfie != selfieZiel)
            {
                _selfie = Mathf.MoveTowards(_selfie, selfieZiel, Time.deltaTime / Blende);
                if (_selfieEbene >= 0) _anim.SetLayerWeight(_selfieEbene, Weich(_selfie));
            }
            int pose = selfie ? Mathf.Clamp(kamera.Pose + 1, 0, PosenZustaende.Length - 1) : 0;
            if (_selfieEbene >= 0 && pose != _pose)
            {
                // Ohne Gewicht sofort, sonst weich ueberblenden
                if (_selfie <= 0f || _pose < 0) _anim.Play(_posenHash[pose], _selfieEbene, 0f);
                else _anim.CrossFadeInFixedTime(_posenHash[pose], PoseBlende, _selfieEbene);
                _pose = pose;
            }
        }

        static float Weich(float t) => t * t * (3f - 2f * t);

        /// <summary>Nach dem Animator: das Handy in die Hand legen.</summary>
        void LateUpdate()
        {
            if (_geraet == null) return;
            bool zeigen = _gewicht > 0.5f && _hand != null && _unterarm != null && _kopf != null;
            if (_geraet.activeSelf != zeigen) _geraet.SetActive(zeigen);
            if (!zeigen) return;

            Vector3 hand = _hand.position;
            Vector3 laengs = hand - _unterarm.position;
            if (laengs.sqrMagnitude < 1e-6f) return;
            laengs.Normalize();
            // Lesen: Handy laengs zum Unterarm. Selfie: aufrecht, wie man es hochhaelt.
            float s = Weich(_selfie);
            Vector3 oben = s > 0f ? Vector3.Slerp(laengs, Vector3.up, s) : laengs;
            Vector3 normal = _kopf.position - hand;
            normal -= oben * Vector3.Dot(normal, oben);
            if (normal.sqrMagnitude < 1e-6f) return;
            normal.Normalize();
            _geraet.transform.SetPositionAndRotation(hand + oben * Mathf.Lerp(0.07f, 0.06f, s) + normal * Mathf.Lerp(0.022f, 0.03f, s),
                                                     Quaternion.LookRotation(normal, oben));
        }

        void GeraetBauen()
        {
            var m = RioHandyMittel.Da;
            _geraet = new GameObject("HandyInHand");
            _geraet.transform.SetParent(transform, false);
            Quader("Gehaeuse", Vector3.zero, Masse, m.gehaeuse, RioHandyFarben.Gehaeuse, false);
            Quader("Bildschirm", new Vector3(0f, 0.003f, Masse.z * 0.5f + 0.0004f),
                   new Vector3(Masse.x - 0.008f, Masse.y - 0.016f, 0.0008f), m.bildschirm, RioHandyFarben.Waldgruen, true);
            _geraet.SetActive(false);
        }

        void Quader(string name, Vector3 pos, Vector3 groesse, Material mat, Color farbe, bool leuchtet)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_geraet.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = groesse;
            go.GetComponent<MeshFilter>().sharedMesh = Wuerfel();
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                mat = new Material(shader) { name = "Handy_" + name };
                mat.SetColor("_BaseColor", farbe);
                if (leuchtet)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", farbe * 1.4f);
                }
            }
            r.sharedMaterial = mat;
        }

        static Mesh _wuerfel;

        static Mesh Wuerfel()
        {
            if (_wuerfel != null) return _wuerfel;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _wuerfel = tmp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(tmp);
            return _wuerfel;
        }
    }
}
