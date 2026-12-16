using UnityEngine;

namespace Rio.Figur
{
    /// <summary>
    /// Setzt die Fuesse auf den echten Boden und bewegt das Becken.
    ///
    /// Die Clips stellen die Fuesse auf eine flache Ebene in Hoehe der
    /// Figur. Auf Felix' Strassen stimmt das nicht ueberall: an einem
    /// Bordstein, auf einer Treppe oder einem Hang hing ein Fuss in der
    /// Luft oder stak im Stein. Hier misst je Fuss ein Strahl, wo der
    /// Boden wirklich ist, und schiebt das Fussziel um den Unterschied
    /// hoch oder runter. Steht ein Fuss tiefer als die Figur, sinkt das
    /// Becken mit, damit das Bein hinreicht.
    ///
    /// Dazu kommt, was RioFigurAnimator rechnet: das Federn nach einer
    /// Landung in Fahrt und die Neigung in Kurven. Beides geht ueber das
    /// Becken, waehrend die Fuesse auf ihren Zielen bleiben - die Beine
    /// beugen sich, statt dass die ganze Figur in den Boden sinkt oder
    /// sich um die Fuesse dreht.
    ///
    /// Kosten: zwei Strahlen je Bild. Fuer Passanten, die weit weg sind,
    /// laesst sich das Bauteil abschalten; dann stehen sie auf ihrer
    /// Ebene wie vorher.
    ///
    /// Muss am selben Objekt haengen wie der Animator, und die Grundebene
    /// des Controllers braucht den IK-Durchgang (RioFigurController setzt
    /// ihn).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [DisallowMultipleComponent]
    public class RioFigurFussIK : MonoBehaviour
    {
        [Tooltip("Woran die Fuesse Halt finden.")]
        public LayerMask boden = ~0;

        [Tooltip("So hoch ueber der Figur beginnt der Strahl, in m. Hoeher als "
               + "eine Treppenstufe, sonst faengt er unter ihr an.")]
        public float strahlOben = 0.5f;

        [Tooltip("So weit unter der Figur sucht er noch, in m.")]
        public float strahlUnten = 0.45f;

        [Tooltip("Groesster Hoehenunterschied, den ein Fuss ausgleicht, in m.")]
        public float hoechstens = 0.35f;

        [Tooltip("Sekunden, bis ein Fuss einer neuen Bodenhoehe folgt. Ohne "
               + "das springt er an jeder Kante.")]
        public float glaettung = 0.06f;

        Animator _animator;
        CharacterController _cc;
        RioFigurAnimator _figur;
        Transform _spieler;
        float _gewicht = 1f;
        float _links, _linksV, _rechts, _rechtsV, _becken, _beckenV;
        readonly RaycastHit[] _treffer = new RaycastHit[6];

        /// <summary>
        /// Aus, etwa im Liegen: dort liegen die Fuesse nicht auf, sondern
        /// mit den Zehen hinten. Setzt RioFigurHaltung.
        /// </summary>
        public bool Aus { get; set; }

        void Awake()
        {
            _animator = GetComponent<Animator>();
            _cc = GetComponentInParent<CharacterController>();
            _figur = GetComponentInParent<RioFigurAnimator>();
            _spieler = _cc != null ? _cc.transform : transform;
        }

        void OnAnimatorIK(int ebene)
        {
            if (ebene != 0 || !_animator.isHuman) return;
            float dt = Time.deltaTime;
            if (Aus)
            {
                _gewicht = 0f;
                _links = _rechts = _becken = 0f;
                _animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
                _animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
                _animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
                _animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
                return;
            }

            // In der Luft gibt es keinen Boden, auf den die Fuesse sollen
            bool fliegt = _figur != null && _figur.Fliegt;
            bool amBoden = _cc == null || _cc.isGrounded;
            _gewicht = Mathf.MoveTowards(_gewicht, amBoden && !fliegt ? 1f : 0f, dt * 6f);

            Vector3 wurzel = transform.position;
            Fuss(AvatarIKGoal.LeftFoot, wurzel, ref _links, ref _linksV, dt);
            Fuss(AvatarIKGoal.RightFoot, wurzel, ref _rechts, ref _rechtsV, dt);

            // Das Becken sinkt mit dem tieferen Fuss. Hoeher geht es nicht:
            // steht ein Fuss auf einer Stufe, beugt sich nur dieses Knie.
            float tiefer = Mathf.Min(_links, _rechts, 0f);
            _becken = Mathf.SmoothDamp(_becken, tiefer, ref _beckenV, glaettung);

            Vector3 koerper = _animator.bodyPosition;
            Quaternion lage = _animator.bodyRotation;

            float neigung = _figur != null ? _figur.Kurvenneigung : 0f;
            if (Mathf.Abs(neigung) > 0.01f)
            {
                // Um die Fuesse kippen: das Becken ruckt zur Innenseite, und
                // der Koerper legt sich um denselben Winkel schraeg.
                float hoehe = koerper.y - wurzel.y;
                koerper += transform.right * (Mathf.Sin(neigung * Mathf.Deg2Rad) * hoehe);
                lage = Quaternion.AngleAxis(-neigung, transform.forward) * lage;
            }

            float feder = _figur != null ? _figur.Absenkung : 0f;
            koerper.y += _becken - feder;

            _animator.bodyPosition = koerper;
            _animator.bodyRotation = lage;
        }

        void Fuss(AvatarIKGoal ziel, Vector3 wurzel, ref float versatz, ref float aenderung,
                  float dt)
        {
            Vector3 p = _animator.GetIKPosition(ziel);
            Quaternion r = _animator.GetIKRotation(ziel);

            float soll = 0f;
            Vector3 normale = Vector3.up;
            if (_gewicht > 0f && Boden(new Vector3(p.x, wurzel.y + strahlOben, p.z),
                                        out float hoehe, out normale))
                soll = Mathf.Clamp(hoehe - wurzel.y, -hoechstens, hoechstens) * _gewicht;
            versatz = Mathf.SmoothDamp(versatz, soll, ref aenderung, glaettung);

            p.y += versatz;

            // An eine Schraege legt sich nur ein Fuss an, der aufsteht. Wer
            // den Fuss gerade hebt, kippt ihn nicht mit dem Hang.
            float ueber = p.y - versatz - wurzel.y;
            float auf = 1f - Mathf.Clamp01((ueber - 0.09f) / 0.10f);
            Quaternion hang = Quaternion.FromToRotation(Vector3.up, normale);
            r = Quaternion.Slerp(Quaternion.identity, hang, auf * _gewicht) * r;

            _animator.SetIKPosition(ziel, p);
            _animator.SetIKPositionWeight(ziel, 1f);
            _animator.SetIKRotation(ziel, r);
            _animator.SetIKRotationWeight(ziel, 1f);
        }

        /// <summary>
        /// Der naechste Boden unter einem Punkt, ohne die Figur selbst und
        /// ohne Ausloeser.
        /// </summary>
        bool Boden(Vector3 start, out float hoehe, out Vector3 normale)
        {
            hoehe = 0f;
            normale = Vector3.up;
            int n = Physics.RaycastNonAlloc(start, Vector3.down, _treffer,
                                            strahlOben + strahlUnten, boden,
                                            QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool gefunden = false;
            for (int i = 0; i < n; i++)
            {
                var t = _treffer[i];
                if (t.collider.transform.IsChildOf(_spieler)) continue;
                if (t.distance >= best) continue;
                best = t.distance;
                hoehe = t.point.y;
                normale = t.normal;
                gefunden = true;
            }
            return gefunden;
        }
    }
}
