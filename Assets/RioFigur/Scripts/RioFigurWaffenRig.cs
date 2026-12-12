using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace Rio.Figur
{
    /// <summary>
    /// Haelt jede Waffe so, wie ihre Haltung es sagt (RioWaffenHaltung):
    /// Pistole im Isosceles- oder Weaver-Anschlag, Gewehr, MP, Schrot,
    /// Scharfschuetze und MG mit dem Schaft an der Schulter, die Stuetzhand
    /// am Handschutz bzw. an der Pumpe, der Werfer auf der Schulter.
    ///
    /// Animation Rigging, zur Laufzeit gebaut (die Szene bleibt unberuehrt):
    ///
    ///   RioWaffenRig (Rig)
    ///     RechteHand   Two Bone IK  -> ZielRechteHand (an der Brust)
    ///     LinkeHand    Two Bone IK  -> GriffLinks (an der rechten Hand)
    ///     Oberkoerper  Multi-Aim    -> Blickziel (Fadenkreuz)
    ///     Kopf         Multi-Aim    -> Blickziel
    ///
    /// Die Reihenfolge ist Absicht: erst legt die rechte Hand die Waffe an
    /// den Anker, dann greift die linke an die Waffe, wie sie jetzt liegt,
    /// dann dreht der Oberkoerper beide Arme samt Waffe starr zum Ziel.
    /// Den Rest - dass der Lauf genau aufs Fadenkreuz zeigt - schliesst
    /// danach wie bisher RioFigurZielneigung (LateUpdate, geschlossen
    /// gemessen); die Haende bleiben dabei an der Waffe, weil sie mitgedreht
    /// werden.
    ///
    /// Ziele, die an Knochen haengen (ZielRechteHand, Ellbogen, GriffLinks),
    /// rechnet Animation Rigging im Strom der Animation: sie folgen der
    /// Brust bzw. der Hand im selben Bild. Gesetzt werden nur ihre lokalen
    /// Werte, in Update, vor dem Animator.
    ///
    /// Aus (Gewicht 0) beim Nachladen, beim Wechseln, im Liegen, ohne
    /// gezogene Waffe und bei Waffen ohne Haltung - dann gilt die Animation
    /// allein, und die ist fuer diese Faelle gebaut.
    ///
    /// Im Sprint blendet Bereit in die Sprint-Pose der Haltung (falls sie
    /// eine eigene hat), im Takt von RioFigurSprint.Anteil.
    ///
    /// Eine neue Waffe braucht keinen Code: Haltung waehlen, Ankerpunkt und
    /// Griffpunkt an der Waffe eintragen (RioWaffenDaten, Gruppe Haltung).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(60)]
    public class RioFigurWaffenRig : MonoBehaviour
    {
        [Header("Blenden")]
        [Tooltip("Sekunden, bis das Rig ganz an oder aus ist.")]
        public float blende = 0.15f;

        [Header("Stuetzhand")]
        [Tooltip("Handflaechenmitte im System des linken Handknochens (vom "
               + "Handgelenk aus: y zu den Fingern, -z zur Handflaeche). Der "
               + "Griffpunkt der Waffe liegt hier, nicht am Handgelenk.")]
        public Vector3 handflaecheLinks = new Vector3(0f, 0.075f, -0.025f);

        [Header("Blick")]
        [Tooltip("Wie weit vor der Kamera das Blickziel fuer Oberkoerper und Kopf liegt.")]
        public float blickWeite = 25f;

        [Tooltip("Groesster Winkel, den Multi-Aim Brust und Kopf drehen darf.")]
        public float blickGrenze = 60f;

        /// <summary>Wie weit das Rig an ist (0..1), zum Messen.</summary>
        public float Gewicht => _gewicht;

        /// <summary>Anteil Anschlag gegen Bereit (0..1), zum Messen.</summary>
        public float Anschlag => _anschlag;

        /// <summary>Ob das Rig gebaut ist und laeuft.</summary>
        public bool Bereit => _rig != null;

        Animator _animator;
        RigBuilder _builder;
        Rig _rig;
        TwoBoneIKConstraint _rechts, _links;
        MultiAimConstraint _brustBlick, _kopfBlick;
        Transform _zielRechts, _ellbogenRechts, _ellbogenLinks, _griffLinks, _blick;

        RioFigurWaffe _waffe;
        RioFigurWaffenwahl _wahl;
        RioFigurSprint _sprint;
        RioWaffenDaten _daten;
        float _gewicht, _anschlag;

        // ------------------------------------------------ Bauen

        void Awake()
        {
            _animator = GetComponent<Animator>();
            _waffe = GetComponent<RioFigurWaffe>();
            _wahl = GetComponent<RioFigurWaffenwahl>();
            _sprint = GetComponent<RioFigurSprint>();
            if (_animator == null || !_animator.isHuman)
            {
                Debug.LogWarning("[Rio] Waffen-Rig braucht einen Humanoid-Animator.", this);
                enabled = false;
                return;
            }
            Bauen();
        }

        void Bauen()
        {
            var hueften = _animator.GetBoneTransform(HumanBodyBones.Hips);
            // Chest ist im Avatar nicht zugeordnet (siehe RioFigurZielneigung),
            // steht aber im Skelett - deshalb ueber den Namen.
            Transform brust = _animator.GetBoneTransform(HumanBodyBones.Chest)
                           ?? _animator.GetBoneTransform(HumanBodyBones.UpperChest)
                           ?? Suchen(hueften, "Chest")
                           ?? _animator.GetBoneTransform(HumanBodyBones.Spine);
            var kopf = _animator.GetBoneTransform(HumanBodyBones.Head);
            var oR = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var uR = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hR = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            var oL = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var uL = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var hL = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (brust == null || kopf == null || hR == null || hL == null || oR == null || oL == null)
            {
                Debug.LogWarning("[Rio] Waffen-Rig: Knochen fehlen im Avatar.", this);
                enabled = false;
                return;
            }

            // Ziele an den Knochen. Das System der Brust ist in Ruhelage das
            // der Figur (gemessen: Spine, Chest, Neck, Head ohne Drehung).
            _zielRechts = Leer("ZielRechteHand", brust);
            _ellbogenRechts = Leer("EllbogenRechts", brust);
            _ellbogenLinks = Leer("EllbogenLinks", brust);
            _griffLinks = Leer("GriffLinks", hR);
            _blick = new GameObject("RioBlickziel").transform;
            _blick.position = transform.position + transform.forward * blickWeite + Vector3.up * 1.5f;

            var rigGo = new GameObject("RioWaffenRig");
            rigGo.transform.SetParent(transform, false);
            _rig = rigGo.AddComponent<Rig>();
            _rig.weight = 0f;

            _rechts = ZweiGlieder("RechteHand", rigGo.transform, oR, uR, hR, _zielRechts, _ellbogenRechts);
            _links = ZweiGlieder("LinkeHand", rigGo.transform, oL, uL, hL, _griffLinks, _ellbogenLinks);
            _brustBlick = Blick("Oberkoerper", rigGo.transform, brust);
            _kopfBlick = Blick("Kopf", rigGo.transform, kopf);

            _builder = GetComponent<RigBuilder>();
            if (_builder == null) _builder = gameObject.AddComponent<RigBuilder>();
            _builder.layers.Clear();
            _builder.layers.Add(new RigLayer(_rig, true));
            // Neue Kinder an den Knochen: der Animator muss sie kennen,
            // bevor das Rig sie bindet. Passiert einmal, vor dem ersten Bild.
            _animator.Rebind();
            _builder.Build();
        }

        static Transform Suchen(Transform t, string name)
        {
            if (t == null) return null;
            if (t.name == name) return t;
            foreach (Transform k in t)
            {
                var r = Suchen(k, name);
                if (r != null) return r;
            }
            return null;
        }

        static Transform Leer(string name, Transform eltern)
        {
            var t = new GameObject(name).transform;
            t.SetParent(eltern, false);
            return t;
        }

        static TwoBoneIKConstraint ZweiGlieder(string name, Transform rig, Transform oben, Transform unten,
                                               Transform hand, Transform ziel, Transform ellbogen)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rig, false);
            var c = go.AddComponent<TwoBoneIKConstraint>();
            c.data.root = oben;
            c.data.mid = unten;
            c.data.tip = hand;
            c.data.target = ziel;
            c.data.hint = ellbogen;
            c.data.targetPositionWeight = 1f;
            c.data.targetRotationWeight = 1f;
            c.data.hintWeight = 1f;
            c.weight = 0f;
            return c;
        }

        MultiAimConstraint Blick(string name, Transform rig, Transform knochen)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rig, false);
            var c = go.AddComponent<MultiAimConstraint>();
            c.data.constrainedObject = knochen;
            var quellen = new WeightedTransformArray();
            quellen.Add(new WeightedTransform(_blick, 1f));
            c.data.sourceObjects = quellen;
            // Vorn ist +Z, oben +Y - in Ruhelage gemessen
            c.data.aimAxis = MultiAimConstraintData.Axis.Z;
            c.data.upAxis = MultiAimConstraintData.Axis.Y;
            c.data.worldUpType = MultiAimConstraintData.WorldUpType.None;
            c.data.constrainedXAxis = true;
            c.data.constrainedYAxis = true;
            c.data.constrainedZAxis = true;
            c.data.maintainOffset = false;
            c.data.limits = new Vector2(-blickGrenze, blickGrenze);
            c.weight = 0f;
            return c;
        }

        void OnDestroy()
        {
            if (_blick != null) Destroy(_blick.gameObject);
        }

        // ------------------------------------------------ jedes Bild

        void Update()
        {
            if (_rig == null) return;

            var d = _wahl != null ? _wahl.Waffe : null;
            var h = d != null ? d.haltung : null;
            bool liegt = RioFigurHaltung.Spieler != null && RioFigurHaltung.Spieler.Haltung == RioHaltung.Liegen;
            // Im Sprint greift das Rig schon beim Ziehen der neuen Waffe:
            // sonst schwenkt sie einen Moment mit dem Sprintarm herum, bevor
            // sie in die Sprinthaltung kommt.
            if (_sprint == null) _sprint = GetComponent<RioFigurSprint>();
            bool wechselt = _wahl != null && _wahl.Wechselt
                            && !(_wahl.Zieht && _sprint != null && _sprint.Sprintet);
            bool an = h != null && !d.IstNahkampf && _waffe != null && _waffe.Gezogen
                      && _wahl != null && !wechselt && !_wahl.Laedt && !liegt;
            if (an) _daten = d;

            float dt = Time.deltaTime;
            _gewicht = Mathf.MoveTowards(_gewicht, an ? 1f : 0f, dt / Mathf.Max(0.01f, blende));

            // Beim Ausblenden die letzte Waffe weiterhalten, sonst springt sie
            var dd = an ? d : _daten;
            var hh = dd != null ? dd.haltung : null;
            if (_gewicht <= 0.0001f || hh == null)
            {
                _rig.weight = 0f;
                _anschlag = _waffe != null && _waffe.Zielt ? 1f : 0f;
                return;
            }

            bool zielt = _waffe != null && _waffe.Zielt;
            _anschlag = Mathf.MoveTowards(_anschlag, zielt ? 1f : 0f, dt / Mathf.Max(0.01f, hh.wechsel));
            float t = Mathf.SmoothStep(0f, 1f, _anschlag);

            // Bereit oder, im Sprint, die Sprint-Pose
            float s = hh.sprintEigen && _sprint != null ? _sprint.Anteil : 0f;
            var locker = s > 0f ? Mischen(hh.bereit, hh.sprint, Mathf.SmoothStep(0f, 1f, s)) : hh.bereit;

            Setzen(dd, hh, locker, t);
            _rig.weight = _gewicht;

            var kamera = Camera.main;
            if (kamera != null)
                _blick.position = kamera.transform.position + kamera.transform.forward * blickWeite;
        }

        /// <summary>
        /// Zwei Posen gemischt. Lagen nur dort, wo beide Seiten eine haben
        /// (Gewicht ueber 0) - wie in Setzen.
        /// </summary>
        static RioWaffenHaltung.Pose Mischen(RioWaffenHaltung.Pose a, RioWaffenHaltung.Pose b, float t)
        {
            float tr = a.rechteHand <= 0f ? 1f : b.rechteHand <= 0f ? 0f : t;
            float tl = a.linkeHand <= 0f ? 1f : b.linkeHand <= 0f ? 0f : t;
            return new RioWaffenHaltung.Pose
            {
                anker = Vector3.Lerp(a.anker, b.anker, tr),
                drehung = (Quaternion.Slerp(Quaternion.Euler(a.drehung), Quaternion.Euler(b.drehung), tr)).eulerAngles,
                rechteHand = Mathf.Lerp(a.rechteHand, b.rechteHand, t),
                linkeHand = Mathf.Lerp(a.linkeHand, b.linkeHand, t),
                ellbogenRechts = Vector3.Lerp(a.ellbogenRechts, b.ellbogenRechts, tr),
                ellbogenLinks = Vector3.Lerp(a.ellbogenLinks, b.ellbogenLinks, tl),
                oberkoerper = Mathf.Lerp(a.oberkoerper, b.oberkoerper, t),
                kopf = Mathf.Lerp(a.kopf, b.kopf, t),
                kopfNeigung = Vector3.Lerp(a.kopfNeigung, b.kopfNeigung, t),
            };
        }

        void Setzen(RioWaffenDaten d, RioWaffenHaltung h, RioWaffenHaltung.Pose a, float t)
        {
            var b = h.anschlag;

            _rechts.weight = Mathf.Lerp(a.rechteHand, b.rechteHand, t);
            _links.weight = Mathf.Lerp(a.linkeHand, b.linkeHand, t);
            _brustBlick.weight = Mathf.Lerp(a.oberkoerper, b.oberkoerper, t);
            _kopfBlick.weight = Mathf.Lerp(a.kopf, b.kopf, t);
            _kopfBlick.data.offset = Vector3.Lerp(a.kopfNeigung, b.kopfNeigung, t);

            // Lage nur mischen, wo beide Seiten eine haben - eine Seite mit
            // Gewicht 0 hat keine sinnvolle Lage, die Waffe soll nicht
            // durch den Ursprung wandern.
            float tl = a.rechteHand <= 0f ? 1f : b.rechteHand <= 0f ? 0f : t;
            Vector3 anker = Vector3.Lerp(a.anker, b.anker, tl);
            Quaternion waffe = Quaternion.Slerp(Quaternion.Euler(a.drehung), Quaternion.Euler(b.drehung), tl);
            _ellbogenRechts.localPosition = Vector3.Lerp(a.ellbogenRechts, b.ellbogenRechts, tl);
            float tk = a.linkeHand <= 0f ? 1f : b.linkeHand <= 0f ? 0f : t;
            _ellbogenLinks.localPosition = Vector3.Lerp(a.ellbogenLinks, b.ellbogenLinks, tk);

            // Rechte Hand: die Waffe liegt starr in ihr (griffPosition,
            // griffDrehung). Soll die Waffe mit 'waffe' gedreht und mit dem
            // Ankerpunkt am Anker liegen, folgt die Hand daraus.
            float g = Mathf.Max(0.0001f, d.griffGroesse);
            Quaternion griff = Quaternion.Euler(d.griffDrehung);
            Quaternion hand = waffe * Quaternion.Inverse(griff);
            Vector3 ursprung = anker - waffe * (d.ankerPunkt * g);
            _zielRechts.localPosition = ursprung - hand * d.griffPosition;
            _zielRechts.localRotation = hand;

            // Linke Hand: im System der rechten Hand, also an der Waffe,
            // wo immer die rechte Hand sie gerade hinlegt.
            Vector3 finger = h.linkeFinger.sqrMagnitude > 1e-6f ? h.linkeFinger : Vector3.right;
            Vector3 flaeche = h.linkeHandflaeche.sqrMagnitude > 1e-6f ? h.linkeHandflaeche : Vector3.up;
            // Knochen der linken Hand: Finger +Y, Handflaeche -Z (Ruhelage)
            Quaternion links = griff * Quaternion.LookRotation(-flaeche, finger);
            Vector3 griffpunkt = d.griffPosition + griff * (d.griffLinks * g);
            _griffLinks.localPosition = griffpunkt - links * handflaecheLinks;
            _griffLinks.localRotation = links;
        }
    }
}
