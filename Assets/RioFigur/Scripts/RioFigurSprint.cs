using Rio.Kampf;
using Rio.Player;
using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Figur
{
    /// <summary>
    /// Sprinten mit Waffe (Bence, 12.12.2026): stellt den Oberkoerper um,
    /// die Beine bleiben dieselben.
    ///
    /// Die Beine sprinten wie immer auf der Grundebene (Laufbaum ueber
    /// Speed). Ist eine Waffe gezogen, liegt darueber die Waffenebene
    /// (Maske Rumpf, Kopf, rechter Arm). Die hat dafuer den Zustand
    /// Sprinten: derselbe, abgenommene Sprinten-Clip, aber im Takt der
    /// Beine (Parameter LaufPhase als Motion Time) - so laufen Rumpf und
    /// Arme mit, statt steif in der Haltepose ueber den Beinen zu stehen.
    /// Die Waffe selbst legt danach RioFigurWaffenRig hin: Pistole gesenkt
    /// in der rechten Hand, Langwaffen schraeg vor der Brust (Sprint-Pose
    /// der Haltung).
    ///
    /// Animator-Parameter, alle von hier gesetzt:
    /// * WeaponType (Int): 0 keine, 1 Pistole, 2 Langwaffe.
    /// * Sprint (Bool): Waffenebene in den Zustand Sprinten.
    /// * LaufPhase (Float): Abspielstand des Laufbaums, 0..1.
    ///
    /// Regeln: Zielen bricht den Sprint ab (BlockCharacterController, wie
    /// bisher). Geschossen wird nicht aus dem Sprint: der Abzug sperrt den
    /// Sprint kurz, der Schuss kommt, sobald der Oberkoerper aus der
    /// Sprinthaltung ist (RioFigurSchuss fragt SchussWarten).
    ///
    /// Ausdauer: Sprinten zehrt sie auf (volle reicht sprintDauer
    /// Sekunden), danach erholt sie sich. Leer gelaufen, faellt die Figur
    /// aufs Rennen (Joggen) zurueck, bis wieder wiederAb erreicht ist -
    /// ueber dieselbe Sperre wie der Abzug. Keine Anzeige, kein Text;
    /// Ausdauer und Erschoepft sind fuer ein spaeteres HUD lesbar.
    ///
    /// Haengt sich selbst an (RioFigurWaffe). Fehlen die Parameter im
    /// Controller, tut es nichts: erst Tools/Rio/Figur/Sprint mit Waffe
    /// einbauen.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-10)]
    public class RioFigurSprint : MonoBehaviour
    {
        [Tooltip("Ab diesem Tempo (m/s) gilt der Sprint fuer den Oberkoerper. "
               + "Darunter, beim Anlaufen, bleibt die Waffe in der Bereithaltung.")]
        public float abTempo = 2.6f;

        [Tooltip("Sekunden fuer das Ueberblenden in die Sprinthaltung und zurueck.")]
        public float blende = 0.15f;

        [Tooltip("So lange nach dem Abzug kein Sprint (s).")]
        public float sperreNachAbzug = 0.35f;

        [Header("Ausdauer")]
        [Tooltip("Aus: Sprint ohne Grenze, wie vor dem 12.12.")]
        public bool ausdauerAn = true;

        [Tooltip("So viele Sekunden Sprint reicht volle Ausdauer.")]
        public float sprintDauer = 10f;

        [Tooltip("So viele Sekunden braucht leere Ausdauer, bis sie wieder voll ist.")]
        public float erholDauer = 5f;

        [Tooltip("Die Erholung setzt so lange nach dem Sprint ein (s).")]
        public float erholVerzug = 1f;

        [Tooltip("Leer gelaufen: erst ab diesem Stand (0..1) wieder Sprint.")]
        [Range(0f, 1f)] public float wiederAb = 0.3f;

        /// <summary>Ausdauer 0..1 (1 = voll).</summary>
        public float Ausdauer { get; private set; } = 1f;

        /// <summary>Leer gelaufen und noch nicht wieder bei <see cref="wiederAb"/>: kein Sprint.</summary>
        public bool Erschoepft { get; private set; }

        /// <summary>Ausdauer sofort voll (Erholung, z. B. nach dem Treffen aus dem Handy).</summary>
        public void AusdauerVoll()
        {
            Ausdauer = 1f;
            Erschoepft = false;
        }

        /// <summary>0 keine, 1 Pistole, 2 Langwaffe.</summary>
        public int WaffenTyp { get; private set; }

        /// <summary>Ob der Oberkoerper gerade sprintet.</summary>
        public bool Sprintet { get; private set; }

        /// <summary>Wie weit in der Sprinthaltung (0..1), in <see cref="blende"/> Sekunden.</summary>
        public float Anteil { get; private set; }

        /// <summary>
        /// Abzug zurueckhalten: im Sprint oder noch nicht ganz heraus.
        /// RioFigurSchuss schiesst erst danach.
        /// </summary>
        public bool SchussWarten => Sprintet || Anteil > 0.35f;

        static readonly int PWaffenTyp = Animator.StringToHash("WeaponType");
        static readonly int PSprint = Animator.StringToHash("Sprint");
        static readonly int PPhase = Animator.StringToHash("LaufPhase");
        static readonly int PTempo = Animator.StringToHash("Speed");
        static readonly int ZLaufen = Animator.StringToHash("Laufen");

        Animator _animator;
        RioFigurWaffe _waffe;
        RioFigurWaffenwahl _wahl;
        RioFigurSchuss _schuss;
        BlockCharacterController _steuerung;
        bool _hatParameter;
        float _letzterSprint = -10f;
        float _phase;
        float _zyklus = 0.66f;   // Laenge des Sprinten-Clips, s

        void Awake()
        {
            _animator = GetComponent<Animator>();
            _waffe = GetComponent<RioFigurWaffe>();
            _wahl = GetComponent<RioFigurWaffenwahl>();
            _schuss = GetComponent<RioFigurSchuss>();
            _steuerung = GetComponentInParent<BlockCharacterController>();
        }

        void Start()
        {
            if (_animator == null) { enabled = false; return; }
            _hatParameter = Hat(PWaffenTyp) && Hat(PSprint) && Hat(PPhase);
            if (!_hatParameter)
                Debug.LogWarning("[Rio] Sprint mit Waffe: Parameter WeaponType/Sprint/LaufPhase "
                               + "fehlen im Animator. Tools/Rio/Figur/Sprint mit Waffe einbauen.", this);
            var ac = _animator.runtimeAnimatorController;
            if (ac != null)
                foreach (var c in ac.animationClips)
                    if (c != null && c.name == "Sprinten") { _zyklus = Mathf.Max(0.1f, c.length); break; }
        }

        bool Hat(int hash)
        {
            foreach (var p in _animator.parameters)
                if (p.nameHash == hash) return true;
            return false;
        }

        void Update()
        {
            if (_wahl == null) _wahl = GetComponent<RioFigurWaffenwahl>();
            if (_schuss == null) _schuss = GetComponent<RioFigurSchuss>();

            WaffenTyp = Typ();
            AusdauerRechnen(Time.deltaTime);

            // Der Abzug beendet den Sprint. Nicht, solange der Abzug ohnehin
            // gesperrt ist (Waffenrad offen: die Maus waehlt dort).
            bool abzugFrei = _schuss == null || !_schuss.AbzugGesperrt;
            if (_steuerung != null && WaffenTyp > 0 && abzugFrei
                && (RioKampfEingabe.Feuer || RioKampfEingabe.FeuerGedrueckt))
                _steuerung.SprintSperreBis = Time.time + sperreNachAbzug;

            float tempo = _hatParameter ? _animator.GetFloat(PTempo) : 0f;
            bool imLauf = LaufPhaseLesen(Time.deltaTime);
            bool ziel = WaffenTyp > 0 && _steuerung != null && _steuerung.Sprintet
                        && _waffe != null && !_waffe.Zielt && imLauf;
            // Herein erst im Sprinttempo, heraus sofort, wenn der Sprint endet
            Sprintet = ziel && (Sprintet || tempo >= abTempo);

            Anteil = Mathf.MoveTowards(Anteil, Sprintet ? 1f : 0f,
                                       Time.deltaTime / Mathf.Max(0.01f, blende));

            if (!_hatParameter) return;
            _animator.SetInteger(PWaffenTyp, WaffenTyp);
            _animator.SetBool(PSprint, Sprintet);
            _animator.SetFloat(PPhase, _phase);
        }

        /// <summary>
        /// Zehrt im Sprint, erholt sich danach. Leer: Sprint gesperrt, die
        /// Steuerung laeuft im Renntempo (Joggen) weiter. Laeuft vor der
        /// Steuerung (Ausfuehrungsreihenfolge), die Sperre greift also im
        /// selben Bild; Sprintet ist der Stand des letzten Bildes.
        /// </summary>
        void AusdauerRechnen(float dt)
        {
            if (!ausdauerAn || _steuerung == null)
            {
                Ausdauer = 1f;
                Erschoepft = false;
                return;
            }
            if (_steuerung.Sprintet)
            {
                Ausdauer = Mathf.Max(0f, Ausdauer - dt / Mathf.Max(0.1f, sprintDauer));
                _letzterSprint = Time.time;
                if (Ausdauer <= 0f) Erschoepft = true;
            }
            else if (Time.time - _letzterSprint >= erholVerzug)
                Ausdauer = Mathf.Min(1f, Ausdauer + dt / Mathf.Max(0.1f, erholDauer));

            if (Erschoepft && Ausdauer >= wiederAb) Erschoepft = false;
            if (Erschoepft)
                _steuerung.SprintSperreBis = Mathf.Max(_steuerung.SprintSperreBis, Time.time + 0.05f);
        }

        /// <summary>0 keine, 1 Pistole, 2 Langwaffe. Faust, Messer, Granate: 0.</summary>
        int Typ()
        {
            if (_waffe == null || !_waffe.Gezogen) return 0;
            if (_wahl == null) return 1;   // ohne Waffenrad: die eingebaute Pistole
            var d = _wahl.Waffe;
            if (d == null) return 0;
            switch (d.klasse)
            {
                case RioWaffenKlasse.Pistole: return 1;
                case RioWaffenKlasse.Nahkampf:
                case RioWaffenKlasse.Wurfwaffe: return 0;
                default: return 2;
            }
        }

        /// <summary>
        /// Abspielstand des Laufbaums der Grundebene. Laeuft die Grundebene
        /// gerade nicht im Laufbaum (Anlaufen, Abbremsen), zaehlt die Phase
        /// im Sprinttakt weiter, damit der Oberkoerper beim Ausblenden nicht
        /// stehen bleibt. Gibt zurueck, ob die Grundebene im Laufbaum ist.
        /// </summary>
        bool LaufPhaseLesen(float dt)
        {
            var jetzt = _animator.GetCurrentAnimatorStateInfo(0);
            if (jetzt.shortNameHash == ZLaufen)
            {
                _phase = Mathf.Repeat(jetzt.normalizedTime, 1f);
                return true;
            }
            if (_animator.IsInTransition(0))
            {
                var naechst = _animator.GetNextAnimatorStateInfo(0);
                if (naechst.shortNameHash == ZLaufen)
                {
                    _phase = Mathf.Repeat(naechst.normalizedTime, 1f);
                    return true;
                }
            }
            _phase = Mathf.Repeat(_phase + dt / _zyklus, 1f);
            return false;
        }
    }
}
