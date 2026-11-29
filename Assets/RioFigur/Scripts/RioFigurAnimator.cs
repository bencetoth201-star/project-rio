using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Rio.Figur
{
    /// <summary>
    /// Uebersetzt die Bewegung der Figur in Animationsparameter.
    ///
    /// Bewusst ein eigenes Bauteil neben dem Bewegungsskript statt einer
    /// Aenderung darin. Es liest nur, was der CharacterController ohnehin
    /// oeffentlich anbietet - Geschwindigkeit und Bodenkontakt -, und
    /// schreibt in den Animator. Dadurch gibt es keine Stelle, an der sich
    /// zwei Leute im selben Skript in die Quere kommen, und man kann die
    /// Figur gegen eine andere tauschen, ohne die Steuerung anzufassen.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class RioFigurAnimator : MonoBehaviour
    {
        [Tooltip("Der Animator der Figur. Leer: wird in den Kindern gesucht.")]
        public Animator animator;

        [Tooltip("Wie schnell das Tempo im Animator nachzieht. Ohne das "
               + "zuckt der Mischbaum bei jeder Richtungsaenderung.")]
        public float glaettung = 0.12f;

        [Tooltip("Taste zum Ducken. Fuer die Entwicklung; spaeter uebernimmt "
               + "das die Steuerung.")]
        public bool duckenMitTaste = true;

        CharacterController _cc;
        float _tempo;
        float _tempoAenderung;
        bool _geduckt;

        static readonly int ParamTempo = Animator.StringToHash("Tempo");
        static readonly int ParamBoden = Animator.StringToHash("Boden");
        static readonly int ParamGeduckt = Animator.StringToHash("Geduckt");

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null)
                Debug.LogWarning("[Rio] Kein Animator an der Figur gefunden.", this);
        }

        void Update()
        {
            if (animator == null) return;

            // Nur die waagerechte Geschwindigkeit zaehlt. Die senkrechte
            // gehoert zum Fallen, nicht zum Laufen - sonst wechselt die
            // Figur im Sprung in den Sprint.
            var waagerecht = _cc.velocity;
            waagerecht.y = 0f;

            _tempo = Mathf.SmoothDamp(_tempo, waagerecht.magnitude,
                                      ref _tempoAenderung, glaettung);

            if (duckenMitTaste && DuckenGedrueckt()) _geduckt = !_geduckt;

            animator.SetFloat(ParamTempo, _tempo);
            animator.SetBool(ParamBoden, _cc.isGrounded);
            animator.SetBool(ParamGeduckt, _geduckt);
        }

        /// <summary>Von aussen setzbar, wenn die Steuerung das uebernimmt.</summary>
        public bool Geduckt
        {
            get => _geduckt;
            set => _geduckt = value;
        }

        static bool DuckenGedrueckt()
        {
#if ENABLE_INPUT_SYSTEM
            var t = Keyboard.current;
            return t != null && t.cKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.C);
#endif
        }
    }
}
