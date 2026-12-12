using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Uebungspuppe fuer den Schiessstand: das Figurmodell mit Trefferzonen
    /// an den Knochen, Lebensanzeige, Wanken bei Treffern, Taumeln nach
    /// schweren Schlaegen, Umfallen und Wiederaufstehen.
    ///
    /// Trefferzonen: Kopf (Kugel), Rumpf und Becken (Kapseln, Koerper),
    /// Ober- und Unterarme, Ober- und Unterschenkel (Kapseln, Glied). Sie
    /// haengen an den Knochen und folgen der Animation.
    ///
    /// Auf Wunsch laeuft sie hin und her (Ziel zum Mitziehen).
    ///
    /// Treffer-Reaktion: der getroffene Koerperteil zuckt weg vom Schuss
    /// (Kopf nach hinten, Arm oder Bein zur Seite), als Feder ueber der
    /// Animation; dazu wankt die ganze Puppe wie bisher.
    ///
    /// Ragdoll: an den Knochen mit Trefferzone sitzen Rigidbodies mit
    /// Gelenken, solange sie lebt kinematisch (die Animation fuehrt).
    /// Beim Tod uebernimmt die Physik, der Treffer stoesst den getroffenen
    /// Teil an. Beim Wiederbeleben fuehrt wieder die Animation, die Puppe
    /// steht aus dem Liegen auf.
    /// </summary>
    [RequireComponent(typeof(RioLeben))]
    public class RioDummy : MonoBehaviour
    {
        [Tooltip("Laeuft auf einer Strecke hin und her.")]
        public bool laufen;
        public float strecke = 6f;
        public float tempo = 1.4f;

        [Tooltip("Faerbt die Puppe, damit sie nicht wie der Spieler aussieht.")]
        public Color farbe = new Color(0.78f, 0.66f, 0.52f, 1f);

        RioLeben _leben;
        Transform _modell;
        Animator _animator;
        Collider[] _zonen;
        Transform _kopfZone, _koerperZone;
        Vector3 _start, _richtung;
        float _weg;
        int _seite = 1;

        // Wanken: Neigung in Grad und deren Geschwindigkeit (Feder)
        Vector3 _neigeAchse = Vector3.right;
        float _neigung, _neigeTempo;
        float _umfallen;      // 0 steht, 1 liegt
        Vector3 _fallAchse = Vector3.right;
        Vector3 _schub;

        // Ragdoll und Treffer-Reaktion
        Rigidbody[] _koerper;
        bool _ragdoll;
        Transform _reaktionKnochen;
        Vector3 _reaktionAchse = Vector3.right;
        float _reaktionWinkel, _reaktionTempo;

        static readonly int Tempo = Animator.StringToHash("Speed");
        static readonly int Ziel = Animator.StringToHash("Ziel");
        static readonly int Boden = Animator.StringToHash("Boden");
        static readonly int Schritt = Animator.StringToHash("Schritt");

        /// <summary>Baut eine Puppe aus dem Figurmodell.</summary>
        public static RioDummy Bauen(Transform eltern, Vector3 wo, Quaternion blick, bool laeuft)
        {
            var m = RioKampfMittel.Da;
            var go = new GameObject(laeuft ? "Dummy_laeuft" : "Dummy");
            go.transform.SetParent(eltern, false);
            go.transform.SetPositionAndRotation(wo, blick);
            var leben = go.AddComponent<RioLeben>();
            leben.lebenMax = 100f;
            leben.wiederkommen = 3f;
            var d = go.AddComponent<RioDummy>();
            d.laufen = laeuft;

            if (m != null && m.dummyModell != null)
            {
                var modell = Instantiate(m.dummyModell, go.transform, false);
                modell.name = "Modell";
                d._modell = modell.transform;
                d._animator = modell.GetComponentInChildren<Animator>();
                if (d._animator == null) d._animator = modell.AddComponent<Animator>();
                d._animator.runtimeAnimatorController = m.dummyAnimator;
                d._animator.applyRootMotion = false;
                d._animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // Das Figurmodell bringt die Pistole und alle Frisuren und
                // Baerte mit: Waffe weg, genau eine Frisur und ein Bart
                foreach (var kind in modell.GetComponentsInChildren<Transform>(true))
                    if (kind.name.StartsWith("Waffe_")) kind.gameObject.SetActive(false);
                var aussehen = modell.AddComponent<Rio.Figur.RioFigurAussehen>();
                aussehen.tastenTest = false;
                aussehen.Wuerfeln(new System.Random(Mathf.RoundToInt(wo.x * 31f + wo.z * 17f)));
                d.Faerben(modell);
                d.ZonenBauen();
                d.RagdollBauen();
                // Die Figur hat kein Chest im Avatar: dann die Wirbelsaeule
                Transform ziel = null;
                if (d._animator.isHuman)
                    ziel = d._animator.GetBoneTransform(HumanBodyBones.Chest)
                        ?? d._animator.GetBoneTransform(HumanBodyBones.UpperChest)
                        ?? d._animator.GetBoneTransform(HumanBodyBones.Spine);
                leben.zielpunkt = ziel;

                // Ziel fuer die Zielhilfe: Rumpf-Mitte und Kopfkugel, genau
                // dort, wo die Trefferzonen sitzen
                var zielhilfe = go.AddComponent<RioZiel>();
                zielhilfe.koerper = d._koerperZone != null ? d._koerperZone : ziel;
                zielhilfe.kopf = d._kopfZone;
                if (d._kopfZone != null) zielhilfe.kopfVersatz = Vector3.zero;
            }
            else
            {
                // Ohne Modell: eine Kapsel, damit der Stand trotzdem geht
                var kapsel = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                kapsel.transform.SetParent(go.transform, false);
                kapsel.transform.localPosition = Vector3.up;
                kapsel.AddComponent<RioTrefferzone>().zone = RioZone.Koerper;
                d._modell = kapsel.transform;
                d._zonen = new[] { kapsel.GetComponent<Collider>() };
                go.AddComponent<RioZiel>().koerper = kapsel.transform;
            }

            go.AddComponent<RioLebensleiste>();
            return d;
        }

        static readonly Color Erdbraun = new Color(0.35f, 0.24f, 0.17f, 1f);

        /// <summary>
        /// Einfarbig wie eine Schaufensterpuppe, Haare erdbraun. Mit der
        /// Textur der Figur saehe jede Puppe aus wie der Spieler selbst.
        /// </summary>
        void Faerben(GameObject modell)
        {
            var m = RioKampfMittel.Da;
            var block = new MaterialPropertyBlock();
            foreach (var r in modell.GetComponentsInChildren<Renderer>(true))
            {
                if (m != null && m.flach != null)
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = m.flach;
                    r.sharedMaterials = mats;
                }
                bool haar = r.name.StartsWith("Haar_") || r.name.StartsWith("Bart_");
                Color c = haar ? Erdbraun : farbe;
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
        }

        void ZonenBauen()
        {
            var a = _animator;
            if (a == null || !a.isHuman) return;
            var liste = new System.Collections.Generic.List<Collider>();
            Transform B(HumanBodyBones b) => a.GetBoneTransform(b);

            var kopf = B(HumanBodyBones.Head);
            if (kopf != null)
            {
                liste.Add(Kugel(kopf, kopf.position + Vector3.up * 0.09f, 0.13f, RioZone.Kopf));
                _kopfZone = liste[liste.Count - 1].transform;
            }

            var becken = B(HumanBodyBones.Hips);
            var hals = B(HumanBodyBones.Neck) ?? kopf;
            var ruecken = B(HumanBodyBones.Spine) ?? becken;
            if (becken != null && hals != null)
            {
                liste.Add(Kapsel(ruecken, becken.position + Vector3.up * 0.05f, hals.position, 0.17f, RioZone.Koerper));
                _koerperZone = liste[liste.Count - 1].transform;
            }

            Glied(liste, B(HumanBodyBones.LeftUpperArm), B(HumanBodyBones.LeftLowerArm), 0.065f);
            Glied(liste, B(HumanBodyBones.LeftLowerArm), B(HumanBodyBones.LeftHand), 0.055f);
            Glied(liste, B(HumanBodyBones.RightUpperArm), B(HumanBodyBones.RightLowerArm), 0.065f);
            Glied(liste, B(HumanBodyBones.RightLowerArm), B(HumanBodyBones.RightHand), 0.055f);
            Glied(liste, B(HumanBodyBones.LeftUpperLeg), B(HumanBodyBones.LeftLowerLeg), 0.09f);
            Glied(liste, B(HumanBodyBones.LeftLowerLeg), B(HumanBodyBones.LeftFoot), 0.07f);
            Glied(liste, B(HumanBodyBones.RightUpperLeg), B(HumanBodyBones.RightLowerLeg), 0.09f);
            Glied(liste, B(HumanBodyBones.RightLowerLeg), B(HumanBodyBones.RightFoot), 0.07f);
            _zonen = liste.ToArray();
        }

        /// <summary>
        /// Rigidbodies und Gelenke an die Knochen mit Trefferzone, dazu ein
        /// Becken, an dem die Beine haengen. Kinematisch, bis die Puppe stirbt.
        /// </summary>
        void RagdollBauen()
        {
            var a = _animator;
            if (a == null || !a.isHuman || _zonen == null) return;
            var becken = a.GetBoneTransform(HumanBodyBones.Hips);
            var links = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var rechts = a.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var zonen = new System.Collections.Generic.List<Collider>(_zonen);
            if (becken != null && links != null && rechts != null)
                zonen.Add(Kapsel(becken, links.position, rechts.position, 0.13f, RioZone.Koerper));
            _zonen = zonen.ToArray();

            var koerper = new System.Collections.Generic.List<Rigidbody>();
            foreach (var c in _zonen)
            {
                var knochen = c.transform.parent;
                if (knochen == null || knochen.GetComponent<Rigidbody>() != null) continue;
                var rb = knochen.gameObject.AddComponent<Rigidbody>();
                var zone = c.GetComponent<RioTrefferzone>();
                rb.mass = Masse(a, knochen, zone != null ? zone.zone : RioZone.Koerper);
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rb.linearDamping = 0.05f;
                rb.angularDamping = 0.6f;
                koerper.Add(rb);
            }
            foreach (var rb in koerper)
            {
                var p = rb.transform.parent;
                while (p != null && p.GetComponent<Rigidbody>() == null) p = p.parent;
                if (p == null || !p.IsChildOf(transform)) continue;
                var j = rb.gameObject.AddComponent<CharacterJoint>();
                j.connectedBody = p.GetComponent<Rigidbody>();
                j.axis = Vector3.right;
                j.swingAxis = Vector3.forward;
                bool kopf = rb.transform == a.GetBoneTransform(HumanBodyBones.Head);
                j.lowTwistLimit = new SoftJointLimit { limit = kopf ? -25f : -40f };
                j.highTwistLimit = new SoftJointLimit { limit = kopf ? 25f : 60f };
                j.swing1Limit = new SoftJointLimit { limit = kopf ? 30f : 45f };
                j.swing2Limit = new SoftJointLimit { limit = kopf ? 30f : 35f };
                j.enableProjection = true;
                j.projectionDistance = 0.05f;
            }
            _koerper = koerper.ToArray();
        }

        static float Masse(Animator a, Transform k, RioZone zone)
        {
            if (zone == RioZone.Kopf) return 5f;
            if (k == a.GetBoneTransform(HumanBodyBones.Hips)) return 12f;
            if (zone == RioZone.Koerper) return 20f;
            if (k == a.GetBoneTransform(HumanBodyBones.LeftUpperLeg) || k == a.GetBoneTransform(HumanBodyBones.RightUpperLeg)) return 7f;
            if (k == a.GetBoneTransform(HumanBodyBones.LeftLowerLeg) || k == a.GetBoneTransform(HumanBodyBones.RightLowerLeg)) return 4f;
            if (k == a.GetBoneTransform(HumanBodyBones.LeftUpperArm) || k == a.GetBoneTransform(HumanBodyBones.RightUpperArm)) return 2.5f;
            return 1.5f;
        }

        void Glied(System.Collections.Generic.List<Collider> liste, Transform von, Transform bis, float radius)
        {
            if (von == null || bis == null) return;
            liste.Add(Kapsel(von, von.position, bis.position, radius, RioZone.Glied));
        }

        static Transform Zone(Transform knochen, Vector3 mitte, Vector3 achse, RioZone zone)
        {
            var go = new GameObject("Zone_" + zone);
            var t = go.transform;
            t.SetParent(knochen, true);
            t.position = mitte;
            t.rotation = achse.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(achse) : knochen.rotation;
            // Welt-Massstab 1, damit Radien in Metern stimmen
            var s = knochen.lossyScale;
            t.localScale = new Vector3(1f / Mathf.Max(1e-4f, s.x), 1f / Mathf.Max(1e-4f, s.y), 1f / Mathf.Max(1e-4f, s.z));
            return t;
        }

        static Collider Kugel(Transform knochen, Vector3 mitte, float radius, RioZone zone)
        {
            var t = Zone(knochen, mitte, Vector3.zero, zone);
            var c = t.gameObject.AddComponent<SphereCollider>();
            c.radius = radius;
            // Die Zone erst nach dem Collider: RioTrefferzone verlangt einen
            t.gameObject.AddComponent<RioTrefferzone>().zone = zone;
            return c;
        }

        static Collider Kapsel(Transform knochen, Vector3 von, Vector3 bis, float radius, RioZone zone)
        {
            var t = Zone(knochen, (von + bis) * 0.5f, bis - von, zone);
            var c = t.gameObject.AddComponent<CapsuleCollider>();
            c.direction = 2;
            c.radius = radius;
            c.height = Vector3.Distance(von, bis) + radius * 2f;
            t.gameObject.AddComponent<RioTrefferzone>().zone = zone;
            return c;
        }

        void Awake()
        {
            _leben = GetComponent<RioLeben>();
            _leben.Getroffen += Getroffen;
            _leben.Gestorben += Gestorben;
            // Schreit bei Treffern und beim Tod
            if (GetComponent<RioSchreie>() == null) gameObject.AddComponent<RioSchreie>();
            _leben.Wiederbelebt += Aufstehen;
        }

        void Start()
        {
            _start = transform.position;
            _richtung = transform.right;
            if (_animator != null)
            {
                _animator.SetBool(Boden, true);
                _animator.SetFloat(Schritt, 1f);
            }
        }

        void OnDestroy()
        {
            if (_leben == null) return;
            _leben.Getroffen -= Getroffen;
            _leben.Gestorben -= Gestorben;
            _leben.Wiederbelebt -= Aufstehen;
        }

        void Getroffen(RioTreffer t)
        {
            Vector3 r = t.richtung;
            r.y = 0f;
            if (r.sqrMagnitude < 1e-4f) r = -transform.forward;
            r.Normalize();
            // Vom Schuetzen weg neigen
            _neigeAchse = Vector3.Cross(Vector3.up, r);
            // Leichte Schlaege lassen wanken, nur ein schwerer (Taumeln ab
            // 0,6 s) stoesst ein, zwei Schritte zurueck - sonst stuende die
            // Puppe nach dem ersten Faustschlag ausser Reichweite
            bool schwer = t.taumeln >= 0.6f;
            float stoss = schwer ? 260f : (t.art == RioTrefferArt.Nahkampf ? 160f : 90f);
            _neigeTempo += stoss;
            if (schwer) _schub = r * 1.1f;
            Zucken(t, r);
        }

        /// <summary>Der getroffene Teil zuckt vom Schuss weg: Kopf nach hinten, Glied zur Seite.</summary>
        void Zucken(RioTreffer t, Vector3 r)
        {
            if (_animator == null || !_animator.isHuman) return;
            Transform k;
            float stoss;
            if (t.zone == RioZone.Kopf)
            {
                k = _animator.GetBoneTransform(HumanBodyBones.Head);
                stoss = 560f;
            }
            else if (t.zone == RioZone.Glied)
            {
                k = NaechsterKnochen(t.punkt);
                stoss = 480f;
            }
            else
            {
                k = _animator.GetBoneTransform(HumanBodyBones.Chest) ?? _animator.GetBoneTransform(HumanBodyBones.Spine);
                stoss = 300f;
            }
            if (k == null) return;
            if (k != _reaktionKnochen) _reaktionWinkel = 0f;
            _reaktionKnochen = k;
            _reaktionAchse = Vector3.Cross(Vector3.up, r);
            _reaktionTempo += stoss * Mathf.Clamp(t.schaden / 30f, 0.5f, 1.6f);
        }

        static readonly HumanBodyBones[] Glieder =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
        };

        Transform NaechsterKnochen(Vector3 punkt)
        {
            Transform best = null;
            float weit = float.MaxValue;
            for (int i = 0; i < Glieder.Length; i++)
            {
                var k = _animator.GetBoneTransform(Glieder[i]);
                if (k == null) continue;
                float d = (k.position - punkt).sqrMagnitude;
                if (d < weit) { weit = d; best = k; }
            }
            return best;
        }

        void Gestorben(RioTreffer t)
        {
            Vector3 r = t.richtung;
            r.y = 0f;
            if (r.sqrMagnitude < 1e-4f) r = -transform.forward;
            _fallAchse = Vector3.Cross(Vector3.up, r.normalized);
            if (_koerper != null && _koerper.Length > 0)
            {
                RagdollAn(t);
                return;
            }
            if (_zonen != null) foreach (var c in _zonen) if (c != null) c.enabled = false;
        }

        /// <summary>Physik uebernimmt; der Treffer stoesst den getroffenen Teil an.</summary>
        void RagdollAn(RioTreffer t)
        {
            _ragdoll = true;
            _reaktionWinkel = _reaktionTempo = 0f;
            if (_modell != null) _modell.localRotation = Quaternion.identity;
            if (_animator != null) _animator.enabled = false;
            Vector3 r = t.richtung.sqrMagnitude > 1e-4f ? t.richtung.normalized : -transform.forward;
            Rigidbody naechster = null;
            float weit = float.MaxValue;
            foreach (var rb in _koerper)
            {
                rb.isKinematic = false;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                float d = (rb.worldCenterOfMass - t.punkt).sqrMagnitude;
                if (d < weit) { weit = d; naechster = rb; }
            }
            // Die ganze Puppe ein wenig mit, der getroffene Teil kraeftig
            float schub = Mathf.Lerp(0.6f, 2.2f, Mathf.Clamp01(t.schaden / 150f));
            foreach (var rb in _koerper) rb.AddForce(r * schub, ForceMode.VelocityChange);
            if (naechster != null)
            {
                float stoss = Mathf.Min(Mathf.Clamp(t.schaden * 0.9f, 20f, 160f), naechster.mass * 7f);
                naechster.AddForceAtPosition((r + Vector3.up * 0.15f) * stoss, t.punkt, ForceMode.Impulse);
            }
        }

        void Aufstehen()
        {
            if (_ragdoll)
            {
                // Wieder die Animation: aus dem Liegen aufstehen (Kippen von 1 nach 0)
                _ragdoll = false;
                foreach (var rb in _koerper) rb.isKinematic = true;
                if (_animator != null) _animator.enabled = true;
                _umfallen = 1f;
            }
            if (_zonen != null) foreach (var c in _zonen) if (c != null) c.enabled = true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool lebt = _leben.Lebt;

            // Umfallen und Aufstehen
            _umfallen = Mathf.MoveTowards(_umfallen, lebt ? 0f : 1f, dt / (lebt ? 0.45f : 0.4f));

            // Laufen, solange nichts dazwischenkommt
            float v = 0f;
            if (laufen && lebt && !_leben.Taumelt)
            {
                v = tempo;
                _weg += _seite * v * dt;
                if (Mathf.Abs(_weg) > strecke * 0.5f)
                {
                    _weg = Mathf.Clamp(_weg, -strecke * 0.5f, strecke * 0.5f);
                    _seite = -_seite;
                }
                transform.position = _start + _richtung * _weg;
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(_richtung * _seite), 1f - Mathf.Exp(-8f * dt));
            }
            if (_animator != null)
            {
                _animator.SetFloat(Tempo, v);
                _animator.SetFloat(Ziel, v);
            }

            // Zurueckgestossen werden (schwerer Schlag)
            if (_schub.sqrMagnitude > 1e-4f)
            {
                Vector3 schritt = _schub * Mathf.Min(1f, dt * 5f);
                transform.position += schritt;
                if (laufen) _start += schritt;
                _schub -= schritt;
            }

            // Wanken als gedaempfte Feder
            float feder = 120f, daempfung = 14f;
            _neigeTempo += (-feder * _neigung - daempfung * _neigeTempo) * dt;
            _neigung += _neigeTempo * dt;
            _neigung = Mathf.Clamp(_neigung, -25f, 25f);

            // Zucken des getroffenen Teils, haerter gefedert
            _reaktionTempo += (-260f * _reaktionWinkel - 18f * _reaktionTempo) * dt;
            _reaktionWinkel = Mathf.Clamp(_reaktionWinkel + _reaktionTempo * dt, -35f, 35f);
        }

        void LateUpdate()
        {
            if (_modell == null || _ragdoll) return;
            // Nach der Animation: getroffenen Teil wegdrehen
            if (_reaktionKnochen != null && Mathf.Abs(_reaktionWinkel) > 0.05f)
                _reaktionKnochen.rotation = Quaternion.AngleAxis(_reaktionWinkel, _reaktionAchse) * _reaktionKnochen.rotation;
            float fall = Mathf.SmoothStep(0f, 88f, _umfallen);
            _modell.localRotation =
                Quaternion.Inverse(transform.rotation)
                * Quaternion.AngleAxis(fall, _fallAchse)
                * Quaternion.AngleAxis(_neigung, _neigeAchse)
                * transform.rotation;
        }
    }
}
