using UnityEngine;
using Rio.Player;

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

        // Beim Ducken wurde die Figur hier frueher um 8,5 cm abgesenkt.
        // Das war fuer die Duck-Animation aus Blender gemessen, bei der die
        // Fuesse sonst ueber dem Boden hingen. Seit Ducken von Mixamo kommt
        // und die Fuesse ueber Foot IK auf ihr Ziel gesetzt werden, steht
        // die Figur von selbst richtig - mit der Absenkung stak sie im
        // Spiel 13 cm tief in der Strasse. Gemessen am 04.12.2026 auf der
        // echten Figur mit dem echten Controller: ohne Absenkung im Mittel
        // 0,5 cm unter dem Boden, also auf der Sohle.

        CharacterController _cc;
        BlockCharacterController _steuerung;
        RioFlugmodus _flug;
        float _tempo;
        float _tempoAenderung;
        bool _geduckt;
        Vector2 _richtung;
        Vector2 _richtungAenderung;

        static readonly int ParamTempo = Animator.StringToHash("Tempo");
        static readonly int ParamBoden = Animator.StringToHash("Boden");
        static readonly int ParamGeduckt = Animator.StringToHash("Geduckt");
        static readonly int ParamVorwaerts = Animator.StringToHash("Vorwaerts");
        static readonly int ParamSeitwaerts = Animator.StringToHash("Seitwaerts");

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _steuerung = GetComponent<BlockCharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null)
                Debug.LogWarning("[Rio] Kein Animator an der Figur gefunden.", this);
        }

        void Start()
        {
            // In Start, nicht in Awake: der Flugmodus haengt sich erst im
            // Awake der Laufsteuerung an, und welches Awake zuerst laeuft,
            // ist nicht festgelegt.
            _flug = GetComponent<RioFlugmodus>();
        }

        void Update()
        {
            if (animator == null) return;

            // Im Flug steht die Figur still in der Luft. Der
            // CharacterController ist dann aus und meldet weder Tempo noch
            // Bodenkontakt - ohne diese Ausnahme spielte sie den Sprung und
            // fiel in der Luft endlos.
            bool fliegt = _flug != null && _flug.Aktiv;

            // Nur die waagerechte Geschwindigkeit zaehlt. Die senkrechte
            // gehoert zum Fallen, nicht zum Laufen - sonst wechselt die
            // Figur im Sprung in den Sprint.
            var waagerecht = fliegt ? Vector3.zero : _cc.velocity;
            waagerecht.y = 0f;

            _tempo = Mathf.SmoothDamp(_tempo, waagerecht.magnitude,
                                      ref _tempoAenderung, glaettung);

            // Den Duckzustand fuehrt die Steuerung, nicht die Anzeige.
            // Vorher hatte dieses Bauteil eine eigene Taste: die Figur
            // duckte sich sichtbar, lief aber weiter mit Gehtempo, weil die
            // Steuerung nichts davon wusste.
            if (_steuerung != null) _geduckt = _steuerung.Geduckt;

            Richtung(waagerecht);

            animator.SetFloat(ParamTempo, _tempo);
            animator.SetBool(ParamBoden, fliegt || _cc.isGrounded);
            animator.SetBool(ParamGeduckt, _geduckt);
            animator.SetFloat(ParamSeitwaerts, _richtung.x);
            animator.SetFloat(ParamVorwaerts, _richtung.y);
        }

        /// <summary>
        /// In welche Richtung die Figur laeuft, aus ihrer eigenen Sicht.
        ///
        /// Gebraucht wird das nur im Anschlag. Dort schaut die Figur
        /// dorthin, wo die Kamera schaut, und laeuft seitwaerts und
        /// rueckwaerts dazu - der Oberkoerper muss also wissen, wohin es
        /// geht, nicht nur wie schnell. Ohne das zielte sie beim
        /// Seitwaertslaufen in der Standhaltung weiter.
        ///
        /// Bezugsgroesse ist das Gehtempo, nicht das Sprinttempo: im
        /// Anschlag wird nicht gesprintet, also ist Gehtempo hier volle
        /// Fahrt und der Wert erreicht seine 1.
        ///
        /// Geglaettet wird aus demselben Grund wie beim Tempo: die rohe
        /// Geschwindigkeit des CharacterControllers springt, und ein
        /// springender Mischwert laesst den Oberkoerper zucken.
        /// </summary>
        void Richtung(Vector3 waagerecht)
        {
            float bezug = _steuerung != null ? _steuerung.walkSpeed : 1.7f;
            Vector3 eigen = transform.InverseTransformDirection(waagerecht)
                          / Mathf.Max(bezug, 0.01f);
            var ziel = new Vector2(Mathf.Clamp(eigen.x, -1f, 1f),
                                   Mathf.Clamp(eigen.z, -1f, 1f));
            _richtung = Vector2.SmoothDamp(_richtung, ziel,
                                           ref _richtungAenderung, glaettung);
        }

        public bool Geduckt => _geduckt;
    }
}
