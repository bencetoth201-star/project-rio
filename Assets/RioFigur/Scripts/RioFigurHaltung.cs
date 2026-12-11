using Rio.Kampf;
using Rio.Player;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Rio.Figur
{
    /// <summary>
    /// Stehen, Hocken, Liegen.
    ///
    /// | | Hocken | Liegen |
    /// |---|---|---|
    /// | Tastatur | C (umschalten) | Z (umschalten), Leertaste steht auf |
    /// | Gamepad | B tippen | B halten, A steht auf |
    /// | Touch | Haltungs-Knopf tippen | Haltungs-Knopf halten |
    ///
    /// Aus dem Liegen: tippen geht in die Hocke, halten in den Stand.
    ///
    /// Haengt am Spieler, neben der Steuerung, und fuehrt dort die Haltung
    /// (BlockCharacterController.HaltungSetzen). Was eine Haltung ausmacht,
    /// steht in <see cref="RioHaltungsWerte"/>: Hoehe des Kolliders, wie
    /// weit die Kamera sinkt, und die Faktoren fuer Streuung, Rueckstoss
    /// und Wackeln, die RioFigurSchuss und RioFigurFernrohr hier abholen.
    /// Die Faktoren gleiten mit der Kamera hinueber, statt zu springen.
    ///
    /// Hinlegen und Aufstehen dauern so lange wie ihre Clips; so lange
    /// steht die Figur still und schiesst nicht. Aufgestanden wird nur,
    /// wenn ueber dem Kopf Platz ist - sonst bleibt sie liegen, das HUD
    /// sagt "Kein Platz", und das Telefon ruckt kurz.
    ///
    /// Im Liegen: Waffenebenen aus (die Liege-Clips halten die Waffe
    /// selbst), Fuss-IK aus, die Zielneigung nur noch ein wenig, und im
    /// Anschlag darf die Kamera nur begrenzt von der Koerperrichtung weg -
    /// wer weiter will, dreht den Koerper langsam mit.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-60)]
    public class RioFigurHaltung : MonoBehaviour
    {
        /// <summary>Die Haltung des Spielers, oder null.</summary>
        public static RioFigurHaltung Spieler { get; private set; }

        [Tooltip("Werte je Haltung. Leer: Resources/RioHaltungsWerte.")]
        public RioHaltungsWerte werte;

        /// <summary>Die Haltung, in der die Figur ist oder in die sie gerade wechselt.</summary>
        public RioHaltung Haltung { get; private set; }

        /// <summary>Hinlegen oder Aufstehen laeuft gerade.</summary>
        public bool Wechselt => Time.time < _wechselBis;

        /// <summary>Wann zuletzt das Aufstehen am fehlenden Platz scheiterte.</summary>
        public float KeinPlatzSeit { get; private set; } = -99f;

        /// <summary>Faktoren der Haltung, weich gemischt. 1 im Stand.</summary>
        public float Streuung => _jetzt.streuung;
        public float Rueckstoss => _jetzt.rueckstoss;
        public float Wackeln => _jetzt.wackeln;
        /// <summary>Wie leicht der Spieler zu treffen ist (fuer NPC-Beschuss), 1 im Stand.</summary>
        public float Treffbar => _jetzt.treffbar;

        public event System.Action<RioHaltung> Geaendert;

        BlockCharacterController _steuerung;
        CharacterController _cc;
        RioFlugmodus _flug;
        RioFigurWaffe _waffe;
        RioFigurFussIK _fussIK;
        RioFigurZielneigung _neigung;
        float _neigungStehen = -1f;

        RioHaltungsWerte.Je _jetzt;
        float _wechselBis = -99f;
        float _ebenen = 1f;
        float _luftSeit = -1f;
        bool _setztGrenze;

        float _padSeit = -1f, _touchSeit = -1f;

        // Waehrend der Sperre gedrueckt: erst nach dem Loslassen wieder gueltig

        bool _padErstLos, _touchErstLos;
        bool _padGehalten, _touchGehalten;
        Keyboard _tastatur;
        KeyControl _zTaste;

        readonly Collider[] _platz = new Collider[12];

        void Awake()
        {
            _steuerung = GetComponent<BlockCharacterController>();
            _cc = GetComponent<CharacterController>();
            if (werte == null) werte = RioHaltungsWerte.Da;
            _jetzt = werte.stehen;
            Spieler = this;
            if (_steuerung != null)
            {
                _steuerung.HaltungExtern = true;
                _steuerung.proneSpeed = werte.robbenTempo;
                _steuerung.proneDrehen = werte.drehTempo;
            }
        }

        void Start()
        {
            _flug = GetComponent<RioFlugmodus>();
            Suchen();
        }

        void Suchen()
        {
            if (_waffe == null) _waffe = GetComponentInChildren<RioFigurWaffe>(true);
            if (_fussIK == null) _fussIK = GetComponentInChildren<RioFigurFussIK>(true);
            if (_neigung == null)
            {
                _neigung = GetComponentInChildren<RioFigurZielneigung>(true);
                if (_neigung != null) _neigungStehen = _neigung.grenze;
            }
        }

        void OnDestroy()
        {
            if (Spieler == this) Spieler = null;
            if (_steuerung != null) _steuerung.HaltungExtern = false;
            ThirdPersonCamera.Senken = 0f;
            if (_setztGrenze) GrenzeLoesen();
        }

        void Update()
        {
            if (_steuerung == null || _cc == null) return;
            if (_waffe == null || _neigung == null) Suchen();
            float dt = Time.deltaTime;

            Eingabe();
            Sonderfaelle();

            // Faktoren und Kamera gleiten in die neue Haltung
            float k = 1f - Mathf.Exp(-dt * 3f / Mathf.Max(werte.kameraBlende, 0.01f));
            _jetzt = RioHaltungsWerte.Je.Mischen(_jetzt, werte.Werte(Haltung), k);
            ThirdPersonCamera.Senken = _jetzt.kameraSenken;

            bool liegt = Haltung == RioHaltung.Liegen;
            bool flach = liegt || Wechselt;
            _steuerung.BewegungGesperrt = Wechselt;

            // Waffenebenen aus, solange die Figur liegt oder sich hinlegt
            _ebenen = Mathf.MoveTowards(_ebenen, flach ? 0f : 1f, dt * 5f);
            if (_waffe != null) _waffe.EbenenFaktor = _ebenen;
            if (_fussIK != null) _fussIK.Aus = flach;
            if (_neigung != null && _neigungStehen >= 0f)
                _neigung.grenze = liegt ? werte.neigungLiegen : _neigungStehen;

            // Im Anschlag liegend: Blick nur begrenzt neben den Koerper
            bool zielt = _waffe != null && _waffe.Zielt;
            if (liegt && zielt)
            {
                ThirdPersonCamera.GierMitte = transform.eulerAngles.y;
                ThirdPersonCamera.GierGrenze = werte.blickGrenze;
                ThirdPersonCamera.NickenMin = -werte.nickenOben;
                ThirdPersonCamera.NickenMax = werte.nickenUnten;
                _setztGrenze = true;
            }
            else if (_setztGrenze)
            {
                GrenzeLoesen();
            }
        }

        void GrenzeLoesen()
        {
            ThirdPersonCamera.GierGrenze = 180f;
            ThirdPersonCamera.NickenMin = -90f;
            ThirdPersonCamera.NickenMax = 90f;
            _setztGrenze = false;
        }

        // ------------------------------------------------ Eingabe

        void Eingabe()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            bool padB = pad != null && pad.buttonEast.isPressed;
            bool touchB = RioKampfEingabe.TouchHaltung;

            // Gesperrt (Handy, Bag-Fenster, Konsum-Animation): B und A gehoeren
            // dem Fenster bzw. der Animation
            if (RioKampfEingabe.Gesperrt)
            {
                // ohne Tippen auszuloesen - und was jetzt gedrueckt ist, zaehlt
                // erst nach dem Loslassen wieder (sonst legt sich die Figur hin,
                // wenn B das Bag-Fenster schliesst und noch gehalten wird)
                _padSeit = _touchSeit = -1f;
                _padErstLos |= padB;
                _touchErstLos |= touchB;
                return;
            }
            if (!padB) _padErstLos = false;
            if (!touchB) _touchErstLos = false;

            // Tippen und Halten, beim Gamepad wie beim Touch-Knopf
            TippHalten(padB && !_padErstLos, ref _padSeit, ref _padGehalten);
            TippHalten(touchB && !_touchErstLos, ref _touchSeit, ref _touchGehalten);

            if (kb != null && !RioWaffenrad.IstOffen)
            {
                if (kb.cKey.wasPressedThisFrame) Tippen();
                var z = ZTaste(kb);
                if (z != null && z.wasPressedThisFrame)
                    Wechseln(Haltung == RioHaltung.Liegen ? RioHaltung.Stehen : RioHaltung.Liegen);
            }

            // Springen heisst im Liegen: aufstehen
            if (Haltung == RioHaltung.Liegen
                && ((kb != null && kb.spaceKey.wasPressedThisFrame)
                    || (pad != null && pad.buttonSouth.wasPressedThisFrame)))
                Wechseln(RioHaltung.Stehen);
        }

        /// <summary>
        /// Die Taste mit dem Z darauf. Das Input-System benennt Tasten nach
        /// ihrer Lage auf einer US-Tastatur; auf einer deutschen liegt dort
        /// das Y. Gesucht wird deshalb nach der Beschriftung.
        /// </summary>
        KeyControl ZTaste(Keyboard kb)
        {
            if (kb != _tastatur)
            {
                _tastatur = kb;
                _zTaste = kb.FindKeyOnCurrentKeyboardLayout("z") ?? kb.zKey;
            }
            return _zTaste;
        }

        void TippHalten(bool unten, ref float seit, ref bool gehalten)
        {
            if (unten)
            {
                if (seit < 0f)
                {
                    seit = Time.unscaledTime;
                    gehalten = false;
                }
                else if (!gehalten && Time.unscaledTime - seit >= werte.haltenAb)
                {
                    gehalten = true;
                    Wechseln(Haltung == RioHaltung.Liegen ? RioHaltung.Stehen : RioHaltung.Liegen);
                }
            }
            else if (seit >= 0f)
            {
                if (!gehalten) Tippen();
                seit = -1f;
            }
        }

        void Tippen()
        {
            Wechseln(Haltung == RioHaltung.Hocken ? RioHaltung.Stehen : RioHaltung.Hocken);
        }

        /// <summary>In der Luft, im Flugmodus: stehen, ohne zu fragen.</summary>
        void Sonderfaelle()
        {
            bool fliegt = _flug != null && _flug.Aktiv;
            if (fliegt && Haltung != RioHaltung.Stehen)
            {
                Setzen(RioHaltung.Stehen, false);
                return;
            }
            if (Haltung == RioHaltung.Liegen && !_cc.isGrounded)
            {
                if (_luftSeit < 0f) _luftSeit = Time.time;
                else if (Time.time - _luftSeit > 0.35f) Setzen(RioHaltung.Stehen, false);
            }
            else _luftSeit = -1f;
        }

        // ------------------------------------------------ Wechseln

        /// <summary>
        /// In eine Haltung wechseln. Ob es geklappt hat: nicht waehrend
        /// eines Wechsels, nicht in der Luft ins Liegen, und nicht hoeher,
        /// wenn kein Platz ist.
        /// </summary>
        public bool Wechseln(RioHaltung neu)
        {
            if (neu == Haltung || Wechselt || _steuerung == null) return false;
            if (_flug != null && _flug.Aktiv) return false;
            if (neu == RioHaltung.Liegen && !_cc.isGrounded) return false;

            float hoehe = Hoehe(neu);
            if (hoehe > _cc.height + 0.01f && !Platz(hoehe))
            {
                KeinPlatzSeit = Time.time;
                RioHaptik.Kurz(25);
                return false;
            }
            Setzen(neu, true);
            return true;
        }

        void Setzen(RioHaltung neu, bool mitClip)
        {
            var alt = Haltung;
            Haltung = neu;
            _steuerung.HaltungSetzen(neu == RioHaltung.Hocken, neu == RioHaltung.Liegen, Hoehe(neu));
            if (mitClip && (alt == RioHaltung.Liegen || neu == RioHaltung.Liegen))
                _wechselBis = Time.time + (neu == RioHaltung.Liegen ? werte.hinlegenDauer : werte.aufstehenDauer);
            else
                _wechselBis = -99f;
            Geaendert?.Invoke(neu);
        }

        float Hoehe(RioHaltung h) => _steuerung.StehHoehe * werte.Werte(h).hoehe;

        /// <summary>
        /// Ob eine Kapsel der neuen Hoehe frei steht. Etwas schmaler als der
        /// Kollider, damit eine Wand neben der Figur nicht zaehlt.
        /// </summary>
        bool Platz(float hoehe)
        {
            float r = _cc.radius * 0.85f;
            Vector3 fuss = transform.position + Vector3.up * (r + 0.08f);
            Vector3 kopf = transform.position + Vector3.up * Mathf.Max(hoehe - r, r + 0.09f);
            int n = Physics.OverlapCapsuleNonAlloc(fuss, kopf, r, _platz, ~0,
                                                   QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (_platz[i].transform.IsChildOf(transform)) continue;
                return false;
            }
            return true;
        }
    }
}
