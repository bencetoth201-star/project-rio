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
    ///
    /// Dazu kommt, was die Bewegung weicher macht und nicht in einen Clip
    /// passt: wie schnell die Schritte laufen, wann zum Anhalten der Fuss
    /// aufsetzt, wie tief eine Landung federt, die Neigung in Kurven und
    /// die Pausen im Stehen. Umgesetzt werden Neigung und Federn von
    /// RioFigurFussIK; hier wird nur gerechnet.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class RioFigurAnimator : MonoBehaviour
    {
        [Tooltip("Der Animator der Figur. Leer: wird in den Kindern gesucht.")]
        public Animator animator;

        [Tooltip("Wie schnell das Tempo im Animator nachzieht (dampTime von "
               + "SetFloat). Seit die Steuerung selbst weich beschleunigt, "
               + "reicht wenig: es soll nur das Zittern des CharacterControllers "
               + "an Kanten schlucken.")]
        public float tempoGlaettung = 0.05f;

        [Tooltip("Wie schnell die Laufrichtung im Anschlag nachzieht. Ohne "
               + "das zuckt der Oberkoerper bei jeder Richtungsaenderung.")]
        public float richtungGlaettung = 0.12f;

        [Header("Kurvenneigung")]
        [Tooltip("Anteil der Neigung, die ein Laeufer bei dieser Kurve wirklich "
               + "haette. Ganz waere es bei der schnellen Drehung zu viel.")]
        public float neigungAnteil = 0.35f;
        [Tooltip("Grad, hoechstens, bei Sprinttempo. Beim Gehen anteilig weniger.")]
        public float neigungSprint = 10f;
        public float neigungGlaettung = 0.15f;

        [Header("Landen")]
        [Tooltip("So tief federt das Becken bei der haertesten Landung, in m. "
               + "Gilt nur, wenn die Figur in Fahrt landet - im Stand spielt "
               + "der Clip Landen.")]
        public float federTief = 0.11f;

        [Header("Pausen im Stehen")]
        [Tooltip("Nach so vielen Sekunden Stehen (zufaellig dazwischen) macht "
               + "die Figur etwas: umschauen, Gewicht verlagern, strecken.")]
        public Vector2 pausenAbstand = new Vector2(8f, 15f);

        // Die Tempi, fuer die die Gangarten gerechnet sind
        // (figur_bewegung.py: schlendern, gehen, rennen, sprinten), zugleich
        // die Schwellen im Laufbaum (RioFigurController). Die Steuerung darf
        // anders schnell laufen: die Schrittrate rechnet von diesen Zahlen
        // aus, also bleiben die Fuesse auch dann stehen.
        public const float TempoSchlendern = 0.85f;
        public const float TempoGehen = 1.70f;
        public const float TempoRennen = 3.00f;
        public const float TempoSprint = 4.40f;

        // So weit faehrt die Figur im Clip Abbremsen, nachdem der vordere
        // Fuss aufgesetzt hat. Gerechnet in figur_bewegung.py (Abbremsen),
        // der Generator gibt die Zahl beim Bauen aus.
        public const float Bremsweg = 0.322f;

        /// <summary>Seitliche Neigung in Grad, positiv nach rechts.</summary>
        public float Kurvenneigung { get; private set; }

        /// <summary>Wie weit das Becken gerade federt, in m.</summary>
        public float Absenkung { get; private set; }

        public bool Fliegt { get; private set; }

        public bool Geduckt => _geduckt;

        CharacterController _cc;
        BlockCharacterController _steuerung;
        RioFlugmodus _flug;
        RioFigurWaffe _waffe;
        float _tempo;
        float _tempoRoh;
        bool _geduckt;
        Vector2 _richtung;
        Vector2 _richtungAenderung;

        // Zykluslaengen der Gangarten, aus den Clips gelesen
        float _dauerSchlendern = 1.10f, _dauerGehen = 0.84f, _dauerRennen = 0.72f, _dauerSprint = 0.66f;

        float _letztePhase;
        float _blockiertSeit;
        bool _blockiert;
        float _luft, _fallTempo, _federStart = -10f, _federTiefe;
        float _stehZeit, _naechstePause;
        int _letztePause;
        float _letzteGier, _neigungAenderung;

        static readonly int ParamTempo = Animator.StringToHash("Speed");
        static readonly int ParamZiel = Animator.StringToHash("Ziel");
        static readonly int ParamBoden = Animator.StringToHash("Boden");
        static readonly int ParamGeduckt = Animator.StringToHash("Geduckt");
        static readonly int ParamLiegt = Animator.StringToHash("Liegt");
        static readonly int ParamSchrittRobben = Animator.StringToHash("SchrittRobben");
        static readonly int ParamVorwaerts = Animator.StringToHash("Vorwaerts");
        static readonly int ParamSeitwaerts = Animator.StringToHash("Seitwaerts");
        static readonly int ParamSchritt = Animator.StringToHash("Schritt");
        static readonly int ParamSchrittDucken = Animator.StringToHash("SchrittDucken");
        static readonly int ParamAnlauf = Animator.StringToHash("Anlauf");
        static readonly int ParamStoppen = Animator.StringToHash("Stoppen");
        static readonly int ParamSpiegeln = Animator.StringToHash("Spiegeln");
        static readonly int ParamBremsRate = Animator.StringToHash("BremsRate");
        static readonly int ParamAufprall = Animator.StringToHash("Aufprall");
        static readonly int ParamPause = Animator.StringToHash("Pause");
        static readonly int ParamPauseNr = Animator.StringToHash("PauseNr");

        static readonly int ZustandStehen = Animator.StringToHash("Stehen");
        static readonly int ZustandLaufen = Animator.StringToHash("Laufen");
        static readonly int ZustandAnlaufen = Animator.StringToHash("Anlaufen");

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _steuerung = GetComponent<BlockCharacterController>();
            _waffe = GetComponentInChildren<RioFigurWaffe>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null)
                Debug.LogWarning("[Rio] Kein Animator an der Figur gefunden.", this);
            else
                CullingEinstellen(animator);
        }

        /// <summary>
        /// Culling Mode Cull Update Transforms (12.12.2026, vorher Always
        /// Animate): ist die Figur nicht im Bild, schreibt der Animator
        /// keine Knochen. Damit sie im Bild nie einfriert, bekommt das
        /// Koerpernetz eine Huelle um alles, was die Figur je ausstreckt -
        /// die aus der Bindelage (T-Pose) war vorn und hinten nur 38 cm
        /// tief, Arme und Waffe im Anschlag lagen davor. Die Huelle liegt im
        /// System der Huefte (Wurzelknochen) und dreht sich mit, auch im
        /// Liegen. Hier zur Laufzeit, weil die Szene nicht im Repo ist (jeder
        /// baut sie selbst). Gibt zurueck, ob sich etwas geaendert hat.
        /// </summary>
        public static bool CullingEinstellen(Animator anim)
        {
            bool geaendert = anim.cullingMode != AnimatorCullingMode.CullUpdateTransforms;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var huelle = new Bounds(new Vector3(0f, -0.02f, 0.15f), new Vector3(1.9f, 2.0f, 1.3f));
            foreach (var haut in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // Die Waffen haben ihre eigene Huelle am Handknochen
                // (RioFigurWaffe), nur das Koerpernetz haengt an der Huefte.
                if (haut.rootBone == null || haut.rootBone.name != "Hips") continue;
                if (haut.localBounds.center == huelle.center && haut.localBounds.size == huelle.size) continue;
                haut.localBounds = huelle;
                geaendert = true;
            }
            return geaendert;
        }

        void Start()
        {
            // In Start, nicht in Awake: der Flugmodus haengt sich erst im
            // Awake der Laufsteuerung an, und welches Awake zuerst laeuft,
            // ist nicht festgelegt.
            _flug = GetComponent<RioFlugmodus>();
            _letzteGier = transform.eulerAngles.y;
            _naechstePause = Random.Range(pausenAbstand.x, pausenAbstand.y);
            ClipLaengenLesen();
        }

        void OnDisable()
        {
            // Ohne dieses Bauteil spielt kein Anlauf, also auch kein Deckel
            if (_steuerung != null) _steuerung.TempoDeckel = float.PositiveInfinity;
        }

        void Update()
        {
            if (animator == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Im Flug steht die Figur still in der Luft. Der
            // CharacterController ist dann aus und meldet weder Tempo noch
            // Bodenkontakt - ohne diese Ausnahme spielte sie den Sprung und
            // fiel in der Luft endlos.
            Fliegt = _flug != null && _flug.Aktiv;

            // Nur die waagerechte Geschwindigkeit zaehlt. Die senkrechte
            // gehoert zum Fallen, nicht zum Laufen - sonst wechselt die
            // Figur im Sprung in den Sprint.
            var waagerecht = Fliegt ? Vector3.zero : _cc.velocity;
            waagerecht.y = 0f;
            _tempoRoh = waagerecht.magnitude;
            // Gedaempft im Animator selbst; was dort ankommt, gilt auch
            // fuer die Schrittrate.
            animator.SetFloat(ParamTempo, _tempoRoh, tempoGlaettung, dt);
            _tempo = animator.GetFloat(ParamTempo);

            bool boden = Fliegt || _cc.isGrounded;
            float ziel = (Fliegt || _steuerung == null || !_steuerung.enabled)
                       ? 0f : _steuerung.ZielTempo;
            bool zielt = _waffe != null && _waffe.Zielt;

            // Den Duckzustand fuehrt die Steuerung, nicht die Anzeige.
            // Vorher hatte dieses Bauteil eine eigene Taste: die Figur
            // duckte sich sichtbar, lief aber weiter mit Gehtempo, weil die
            // Steuerung nichts davon wusste.
            if (_steuerung != null) _geduckt = _steuerung.Geduckt;

            Richtung(waagerecht);

            animator.SetFloat(ParamZiel, ziel);
            animator.SetBool(ParamBoden, boden);
            animator.SetBool(ParamGeduckt, _geduckt);
            animator.SetFloat(ParamSeitwaerts, _richtung.x);
            animator.SetFloat(ParamVorwaerts, _richtung.y);
            // Der gedaempfte Wert haengt beim Beschleunigen etwas nach; die
            // Rate gleicht das aus, damit die Schritte zum echten Tempo
            // passen (hoechstens 25 Prozent, damit Ruckler an Kanten nicht
            // durchschlagen).
            float nachzug = _tempo > TempoSchlendern
                          ? Mathf.Clamp(_tempoRoh / _tempo, 0.8f, 1.25f) : 1f;
            animator.SetFloat(ParamSchritt, SchrittRate(_tempo) * nachzug);
            animator.SetFloat(ParamSchrittDucken, SchrittRateDucken(_tempo));
            // Bauchlage (RioFigurHaltung ueber die Steuerung). Robben
            // laeuft so schnell, wie die Figur kriecht.
            bool liegt = _steuerung != null && _steuerung.Liegt;
            animator.SetBool(ParamLiegt, liegt);
            float robben = _steuerung != null ? _steuerung.proneSpeed : 0.55f;
            animator.SetFloat(ParamSchrittRobben,
                Mathf.Lerp(1f, Mathf.Clamp(_tempo / Mathf.Max(robben, 0.05f), 0.4f, 1.3f),
                           Mathf.SmoothStep(0f, 1f, _tempo / 0.15f)));

            var info = animator.GetCurrentAnimatorStateInfo(0);
            bool wechselt = animator.IsInTransition(0);

            // Der Clip Anlaufen faehrt bis Gehtempo an. Will der Spieler
            // rennen, wartet die Steuerung damit, bis der Clip in den
            // Laufbaum uebergeht - sonst rutschten die Fuesse im Anlauf.
            if (_steuerung != null)
            {
                // Auch waehrend des Ueberblendens hinaus: solange der Clip
                // noch mitspielt, gehoeren seine Fuesse zum Gehtempo.
                bool imAnlauf = info.shortNameHash == ZustandAnlaufen
                                || (wechselt && animator.GetNextAnimatorStateInfo(0).shortNameHash == ZustandAnlaufen);
                _steuerung.TempoDeckel = imAnlauf ? TempoGehen : float.PositiveInfinity;
            }

            Anlaufen(ziel, zielt, boden, dt);
            AnhaltenAufSchritt(info, wechselt, ziel, zielt, boden);
            Landen(boden, dt, info);
            Pausen(info, wechselt, boden, dt);
            Neigen(boden, zielt, dt);
        }

        // ------------------------------------------------------------ Tempo

        /// <summary>
        /// Wie schnell die Schritte laufen muessen, damit die Fuesse beim
        /// echten Tempo am Boden stehen bleiben.
        ///
        /// Der Mischbaum Laufen kennt Stand, Schlendern, Gehen, Rennen und
        /// Sprinten, jede Gangart fuer genau ein Tempo gerechnet. Dazwischen
        /// mischt Unity zwei Clips und spielt sie mit einer gemittelten
        /// Zykluslaenge; ihr Schritt ist dann so lang wie das Mittel der
        /// beiden Schritte. Daraus faellt ein Tempo, mit dem die Fuesse von
        /// selbst nach hinten wandern, und das passt fast nie genau zum
        /// echten. Die Rate gleicht den Rest aus. Unter dem Schlendern
        /// mischt der Baum den Stand hinein, die Schritte werden kuerzer
        /// statt langsamer: Rate 1. Ueber dem Sprint laeuft er schneller.
        /// </summary>
        float SchrittRate(float v)
        {
            if (v <= TempoSchlendern) return 1f;
            if (v <= TempoGehen)
                return v / Eigentempo(TempoSchlendern, _dauerSchlendern, TempoGehen, _dauerGehen,
                                      (v - TempoSchlendern) / (TempoGehen - TempoSchlendern));
            if (v <= TempoRennen)
                return v / Eigentempo(TempoGehen, _dauerGehen, TempoRennen, _dauerRennen,
                                      (v - TempoGehen) / (TempoRennen - TempoGehen));
            if (v <= TempoSprint)
                return v / Eigentempo(TempoRennen, _dauerRennen, TempoSprint, _dauerSprint,
                                      (v - TempoRennen) / (TempoSprint - TempoRennen));
            return v / TempoSprint;
        }

        static float Eigentempo(float v0, float t0, float v1, float t1, float w)
        {
            float schritt = Mathf.Lerp(v0 * t0, v1 * t1, w);
            float dauer = Mathf.Lerp(t0, t1, w);
            return schritt / Mathf.Max(dauer, 0.01f);
        }

        /// <summary>
        /// Dasselbe geduckt. Dort mischt der Baum zwischen Hocke und
        /// Hockengang schon bis 0,5 m/s ganz in den Gang, und darunter
        /// laeuft der Gang langsamer statt in Zeitlupe gemischt.
        /// </summary>
        float SchrittRateDucken(float v)
        {
            float tempo = _steuerung != null ? _steuerung.crouchSpeed : 1.43f;
            float gang = Mathf.Clamp(v / tempo, 0.35f, 1.1f);
            return Mathf.Lerp(1f, gang, Mathf.SmoothStep(0f, 1f, v / 0.5f));
        }

        void ClipLaengenLesen()
        {
            var ac = animator != null ? animator.runtimeAnimatorController : null;
            if (ac == null) return;
            foreach (var c in ac.animationClips)
            {
                if (c == null) continue;
                string n = c.name;
                int trenner = n.LastIndexOf('|');
                if (trenner >= 0) n = n.Substring(trenner + 1);
                if (n == "Schlendern") _dauerSchlendern = c.length;
                else if (n == "Gehen") _dauerGehen = c.length;
                else if (n == "Rennen") _dauerRennen = c.length;
                else if (n == "Sprinten") _dauerSprint = c.length;
            }
        }

        // ------------------------------------------------------------ Anlaufen

        /// <summary>
        /// Ob der Clip Anlaufen spielen darf.
        ///
        /// Nicht im Anschlag (dort laeuft die Figur seitwaerts und
        /// rueckwaerts, der Anlauf geht immer nach vorn), nicht geduckt,
        /// und nicht, wenn der Weg versperrt ist. Gegen eine Wand fing die
        /// Figur sonst immer wieder an loszulaufen: Anlaufen, kein Tempo,
        /// zurueck in den Stand, und von vorn.
        /// </summary>
        void Anlaufen(float ziel, bool zielt, bool boden, float dt)
        {
            if (ziel < 0.1f)
            {
                _blockiert = false;
                _blockiertSeit = 0f;
            }
            else if (boden && _tempoRoh < 0.15f)
            {
                _blockiertSeit += dt;
                if (_blockiertSeit > 0.35f) _blockiert = true;
            }
            else
            {
                _blockiertSeit = 0f;
            }

            bool anlauf = ziel > 1.2f && !zielt && !_geduckt && !_blockiert;
            animator.SetBool(ParamAnlauf, anlauf);
        }

        // ------------------------------------------------------------ Anhalten

        /// <summary>
        /// Anhalten auf den naechsten Schritt.
        ///
        /// Der Clip Abbremsen faengt an, wenn eine Ferse vorn aufsetzt - in
        /// der Gangphase 0 die linke, in 0,5 die rechte, dann gespiegelt.
        /// Laesst der Spieler mitten im Schritt los, laeuft der Gang bis
        /// dahin weiter; die Steuerung wartet so lange mit Gehtempo
        /// (SchrittAbwarten) und bremst erst, wenn hier Anhalten gerufen
        /// wird. Dann bremsen Clip und Steuerung auf demselben Weg, und der
        /// vordere Fuss steht still, bis die Figur steht.
        ///
        /// Langsamer als Gehen kommt die Figur an, spielt der Clip langsamer
        /// (BremsRate); die Bremsung ist gleichmaessig verzoegert und sieht
        /// dann genauso aus, nur gedehnt. Unter 1,4 m/s und im Anschlag
        /// gibt es den Clip nicht - da bremst die Steuerung allein, und die
        /// Animation blendet in den Stand.
        /// </summary>
        void AnhaltenAufSchritt(AnimatorStateInfo info, bool wechselt, float ziel,
                                bool zielt, bool boden)
        {
            float phase = info.normalizedTime - Mathf.Floor(info.normalizedTime);
            bool laeuft = info.shortNameHash == ZustandLaufen && !wechselt;
            bool kann = laeuft && !zielt && !_geduckt && boden && _tempoRoh >= 1.4f;
            if (_steuerung != null) _steuerung.SchrittAbwarten = kann;

            if (!laeuft)
            {
                animator.ResetTrigger(ParamStoppen);
                _letztePhase = phase;
                return;
            }

            float gehen = _steuerung != null ? _steuerung.walkSpeed : 1.70f;
            if (kann && ziel < 0.05f && _tempoRoh <= gehen * 1.1f)
            {
                bool links = _letztePhase > 0.75f && phase < 0.25f;
                bool rechts = _letztePhase < 0.5f && phase >= 0.5f;
                if (links || rechts)
                {
                    animator.SetBool(ParamSpiegeln, rechts);
                    animator.SetFloat(ParamBremsRate, Mathf.Clamp(_tempoRoh / gehen, 0.6f, 1.15f));
                    animator.SetTrigger(ParamStoppen);
                    if (_steuerung != null) _steuerung.Anhalten(Bremsweg);
                }
            }
            _letztePhase = phase;
        }

        // ------------------------------------------------------------ Landen

        /// <summary>
        /// Wie hart die Figur aufkommt, gemessen an der Fallgeschwindigkeit.
        ///
        /// Ein normaler Sprung landet mit gut 7 m/s, das ist Aufprall 0,25
        /// - leicht. Aus drei Metern sind es 11,5 m/s und 0,7, aus fuenf
        /// Metern das volle Durchfedern. Im Stand mischt der Clip Landen
        /// danach zwischen leicht und schwer; in Fahrt federt nur das
        /// Becken, damit die Beine weiterlaufen koennen.
        /// </summary>
        void Landen(bool boden, float dt, AnimatorStateInfo info)
        {
            if (!boden && !Fliegt)
            {
                _luft += dt;
                _fallTempo = Mathf.Max(_fallTempo, -_cc.velocity.y);
            }
            else
            {
                // Ein Bild in der Luft an einer Bordsteinkante ist keine Landung
                if (_luft > 0.2f)
                {
                    float aufprall = Mathf.Clamp01((_fallTempo - 5f) / 9f);
                    animator.SetFloat(ParamAufprall, aufprall);
                    _federStart = Time.time;
                    _federTiefe = Mathf.Lerp(0.03f, federTief, aufprall);
                }
                _luft = 0f;
                _fallTempo = 0f;
            }

            // Ein Stoss, der nach 90 ms am tiefsten ist und dann abklingt
            float x = (Time.time - _federStart) / 0.09f;
            Absenkung = x >= 0f && x < 8f ? _federTiefe * x * Mathf.Exp(1f - x) : 0f;
            if (info.IsTag("Landen") || animator.GetNextAnimatorStateInfo(0).IsTag("Landen"))
                Absenkung = 0f;
        }

        // ------------------------------------------------------------ Pausen

        /// <summary>
        /// Wer lange steht, tut irgendwann etwas. Nur ohne gezogene Waffe:
        /// mit ihr steht die Figur in Bereitschaft, und die Waffenebene
        /// ueberdeckt den Oberkoerper ohnehin.
        /// </summary>
        void Pausen(AnimatorStateInfo info, bool wechselt, bool boden, float dt)
        {
            bool steht = info.shortNameHash == ZustandStehen && !wechselt && boden
                         && !(_waffe != null && _waffe.Gezogen);
            if (!steht)
            {
                _stehZeit = 0f;
                return;
            }

            _stehZeit += dt;
            if (_stehZeit < _naechstePause) return;

            int nr = Random.Range(1, 4);
            if (nr == _letztePause) nr = nr % 3 + 1;
            _letztePause = nr;
            animator.SetInteger(ParamPauseNr, nr);
            animator.SetTrigger(ParamPause);
            _stehZeit = 0f;
            _naechstePause = Random.Range(pausenAbstand.x, pausenAbstand.y);
        }

        // ------------------------------------------------------------ Kurven

        /// <summary>
        /// In die Kurve legen.
        ///
        /// Ein Laeufer, der eine Kurve zieht, kippt nach innen - sonst
        /// truege ihn die Fliehkraft hinaus. Wie weit, folgt aus Tempo und
        /// Drehrate. Davon wird nur ein Teil genommen und nach oben
        /// begrenzt; die Steuerung dreht schneller als ein Mensch, und
        /// ganz waeren es bei einem Haken schnell 30 Grad.
        /// </summary>
        void Neigen(bool boden, bool zielt, float dt)
        {
            float gier = transform.eulerAngles.y;
            float drehrate = Mathf.DeltaAngle(_letzteGier, gier) / dt;
            _letzteGier = gier;

            float ziel = 0f;
            if (boden && !zielt && !Fliegt && !(_steuerung != null && _steuerung.Liegt))
            {
                float quer = _tempoRoh * drehrate * Mathf.Deg2Rad;
                float grad = Mathf.Atan2(quer, 9.81f) * Mathf.Rad2Deg * neigungAnteil;
                float sprint = _steuerung != null ? _steuerung.sprintSpeed : 4.40f;
                float grenze = neigungSprint * Mathf.Clamp01(_tempoRoh / sprint);
                ziel = Mathf.Clamp(grad, -grenze, grenze);
            }
            Kurvenneigung = Mathf.SmoothDamp(Kurvenneigung, ziel, ref _neigungAenderung,
                                             neigungGlaettung);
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
        /// </summary>
        void Richtung(Vector3 waagerecht)
        {
            float bezug = _steuerung != null ? _steuerung.walkSpeed : 1.7f;
            Vector3 eigen = transform.InverseTransformDirection(waagerecht)
                          / Mathf.Max(bezug, 0.01f);
            var ziel = new Vector2(Mathf.Clamp(eigen.x, -1f, 1f),
                                   Mathf.Clamp(eigen.z, -1f, 1f));
            _richtung = Vector2.SmoothDamp(_richtung, ziel,
                                           ref _richtungAenderung, richtungGlaettung);
        }
    }
}
