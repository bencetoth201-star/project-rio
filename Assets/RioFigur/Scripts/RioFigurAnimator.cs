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

        [Header("Ducken")]
        [Tooltip("Um wie viel die Figur beim Ducken zusaetzlich absinkt.")]
        // Gemessen, nicht geschaetzt: in der Duck-Animation sinkt die
        // Huefte korrekt auf 0,62 m, aber die Fuesse bleiben 8,4 cm ueber
        // dem Boden - die Figur schwebte mit angezogenen Beinen. Genau
        // dieser Rest wird hier ausgeglichen. Ein erster Versuch mit 33 cm
        // (dem vollen Huefthub) drueckte sie 18 cm in die Strasse.
        public float duckTiefe = 0.085f;

        [Tooltip("Sekunden fuer das Absenken. Sollte zur Uebergangszeit im "
               + "Animator passen.")]
        public float duckDauer = 0.18f;

        CharacterController _cc;
        BlockCharacterController _steuerung;
        Transform _figur;
        float _tempo;
        float _tempoAenderung;
        float _absenkung;
        float _absenkAenderung;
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
            else
                _figur = animator.transform;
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

            // Den Duckzustand fuehrt die Steuerung, nicht die Anzeige.
            // Vorher hatte dieses Bauteil eine eigene Taste: die Figur
            // duckte sich sichtbar, lief aber weiter mit Gehtempo, weil die
            // Steuerung nichts davon wusste.
            if (_steuerung != null) _geduckt = _steuerung.Geduckt;

            Richtung(waagerecht);

            animator.SetFloat(ParamTempo, _tempo);
            animator.SetBool(ParamBoden, _cc.isGrounded);
            animator.SetBool(ParamGeduckt, _geduckt);
            animator.SetFloat(ParamSeitwaerts, _richtung.x);
            animator.SetFloat(ParamVorwaerts, _richtung.y);

            Absenken();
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

        /// <summary>
        /// Senkt die Figur beim Ducken sichtbar ab.
        ///
        /// Das muss hier passieren und nicht in der Animation. Unity
        /// behandelt die Hoehe der Hueften als Wurzelbewegung; bei
        /// applyRootMotion = false wird sie verworfen. Die Duck-Animation
        /// beugt also die Beine, der Koerper blieb aber oben - die Figur
        /// schwebte mit angezogenen Beinen ueber der Strasse.
        ///
        /// Die Beinwinkel der Animation sind so gebaut, dass die Fuesse um
        /// duckTiefe ueber dem Boden haengen. Senkt man die Figur um
        /// denselben Betrag, stehen sie wieder darauf.
        /// </summary>
        void Absenken()
        {
            if (_figur == null) return;

            float ziel = _geduckt ? -duckTiefe : 0f;
            _absenkung = Mathf.SmoothDamp(_absenkung, ziel, ref _absenkAenderung,
                                          duckDauer);

            var p = _figur.localPosition;
            if (!Mathf.Approximately(p.y, _absenkung))
                _figur.localPosition = new Vector3(p.x, _absenkung, p.z);
        }

        public bool Geduckt => _geduckt;
    }
}
