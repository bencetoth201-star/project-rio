using System;
using Rio.Handy;
using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rio.Inventar
{
    /// <summary>
    /// Heal und Droge mit Animation auf der Ebene "Konsum" (Oberkoerper-
    /// Maske, Override, Gewicht 1; die Beine laufen weiter, man kann dabei
    /// gehen). Zustaende Idle (leer, laesst die Ebenen darunter durch),
    /// UseHeal und UseDrug: hinein per Trigger mit 0,15 s Uebergang, zurueck
    /// per Exit Time mit 0,15 s. Gebaut von RioKonsumWerkzeug.
    ///
    /// Ablauf: Waffe wegstecken (warten, bis sie weg ist) - Trigger setzen,
    /// Ton - Event KonsumProp: Prop (Spritze, Pillendose) in der rechten
    /// Hand einblenden - Event KonsumWirkung: im richtigen Moment (Nadel
    /// drin, Pille geschluckt) wirkt es, erst dann ist das Item verbraucht -
    /// Event KonsumEnde: Prop aus, Sperre los, Waffe wieder ziehen.
    ///
    /// Waehrenddessen kein Schiessen, Zielen, Rad, Waffenwechsel
    /// (RioKampfEingabe.Gesperrt) und kein erneutes Ausloesen (erst wieder,
    /// wenn die Ebene ganz in Idle ist). Sprint, Treffer (jeder Schaden),
    /// Tod und Handy brechen ab; vor der Wirkung bleibt das Item erhalten.
    /// Events aus einem abgebrochenen Lauf zaehlen nicht (Phase und Clip
    /// werden geprueft); fehlt ein Event, greift es nach Cliplaenge plus
    /// sicherheit trotzdem.
    ///
    /// Sitzt am Animator der Spielfigur; die Schnellleiste haengt es an.
    /// Ohne Ebene im Controller wirkt alles sofort.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioKonsum : MonoBehaviour
    {
        public static RioKonsum Spieler { get; private set; }

        /// <summary>Laeuft gerade ein Konsum (beim Spieler), Wegstecken eingeschlossen?</summary>
        public static bool Aktiv => Spieler != null && Spieler._phase != Phase.Aus;

        [Header("Abbruch (vor der Wirkung bleibt das Item erhalten)")]
        [Tooltip("Jeder Schaden bricht ab.")]
        public bool abbruchBeiTreffer = true;
        [Tooltip("Sprinten bricht ab.")]
        public bool abbruchBeiSprint = true;
        [Tooltip("Ab diesem Tempo (m/s) gilt es als Sprint. Gilt fuers Ziel-Tempo der Steuerung "
               + "(sofort beim Druecken) und fuer den Animator-Parameter Tempo.")]
        public float sprintAb = 3.8f;

        [Header("Ablauf")]
        [Tooltip("Waffe vorher wegstecken und danach wieder ziehen.")]
        public bool waffeWeg = true;
        [Tooltip("Hoechstens so lange aufs Wegstecken warten (Sekunden).")]
        public float wegsteckenMax = 1.2f;
        [Tooltip("Uebergang zurueck nach Idle beim Abbrechen (Sekunden).")]
        public float blende = 0.15f;
        [Tooltip("Kommt ein Animation Event nicht (Animator gedrosselt), greift es so viel spaeter (Sekunden).")]
        public float sicherheit = 0.4f;

        [Header("Ton")]
        [Range(0f, 1f)] public float lautstaerke = 0.8f;

        [Header("Prop in der rechten Hand")]
        [Tooltip("Handmitte im Hand-Knochen (Meter), gemessen am Mesh der Figur. Das Prop liegt laengs der Hand.")]
        public Vector3 griff = new Vector3(0.075f, 0.147f, 0.015f);
        [Tooltip("Sekunden zum Ein- und Ausblenden des Props.")]
        public float propBlende = 0.12f;

        enum Phase { Aus, Wegstecken, Spielt }

        static readonly int TrigHeal = Animator.StringToHash(RioKonsumNamen.TriggerHeal);
        static readonly int TrigDrug = Animator.StringToHash(RioKonsumNamen.TriggerDroge);
        static readonly int ZustandIdle = Animator.StringToHash(RioKonsumNamen.Idle);
        static readonly int ParamTempo = Animator.StringToHash("Tempo");

        Animator _anim;
        Rio.Player.BlockCharacterController _figur;
        int _ebene = -1;
        bool _hatTempo;
        RioLeben _leben;
        Phase _phase;
        RioGut _gut;
        Action _wirkung;
        bool _gewirkt, _sperrt;
        float _phaseAb;
        RioWaffenInventar.Eintrag _waffe;
        Transform _hand;
        AudioSource _quelle;
        AudioClip _tonHeal, _tonDroge;

        // Props: an den Hand-Knochen gehaengt, Groesse blendet ein und aus
        GameObject _spritze, _doese, _prop;
        Vector3 _propGroesse;
        float _propAnteil, _propZiel;

        /// <summary>An den Animator der Figur haengen (einmal).</summary>
        public static RioKonsum Anhaengen(Animator anim, RioLeben leben)
        {
            if (anim == null) return null;
            var k = anim.GetComponent<RioKonsum>();
            if (k == null) k = anim.gameObject.AddComponent<RioKonsum>();
            k.LebenSetzen(leben);
            Spieler = k;
            return k;
        }

        void Awake()
        {
            _anim = GetComponent<Animator>();
            if (_anim == null) return;
            _ebene = _anim.GetLayerIndex(RioKonsumNamen.Ebene);
            foreach (var p in _anim.parameters)
                if (p.nameHash == ParamTempo) _hatTempo = true;
            if (_anim.isHuman) _hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
            _figur = GetComponentInParent<Rio.Player.BlockCharacterController>();
            // Die Ebene bleibt immer an: Idle ist leer und laesst durch
            if (_ebene >= 0) _anim.SetLayerWeight(_ebene, 1f);

            _quelle = gameObject.AddComponent<AudioSource>();
            _quelle.playOnAwake = false;
            _quelle.spatialBlend = 0.7f;
            _quelle.rolloffMode = AudioRolloffMode.Linear;
            _quelle.minDistance = 3f;
            _quelle.maxDistance = 30f;
            _quelle.dopplerLevel = 0f;
        }

        void Start()
        {
            // Props vorab bauen, nicht erst im Animation Event
            if (_hand != null)
            {
                Spritze();
                Doese();
            }
        }

        void LebenSetzen(RioLeben leben)
        {
            if (_leben == leben) return;
            if (_leben != null) _leben.OnDamaged -= Beschaedigt;
            _leben = leben;
            if (_leben != null) _leben.OnDamaged += Beschaedigt;
        }

        void OnDisable()
        {
            if (_phase != Phase.Aus) Abbrechen(null);
        }

        void OnDestroy()
        {
            if (_leben != null) _leben.OnDamaged -= Beschaedigt;
            if (Spieler == this) Spieler = null;
            if (_spritze != null) Destroy(_spritze);
            if (_doese != null) Destroy(_doese);
        }

        bool HatEbene => _anim != null && _ebene >= 0 && _anim.isActiveAndEnabled;

        /// <summary>Die Ebene ist ganz in Idle (kein Clip blendet mehr aus).</summary>
        bool InIdle => !_anim.IsInTransition(_ebene) && _anim.GetCurrentAnimatorStateInfo(_ebene).shortNameHash == ZustandIdle;

        // ------------------------------------------------ Ablauf

        /// <summary>
        /// Konsum starten; die Wirkung kommt im passenden Moment der
        /// Animation. false, wenn gerade einer laeuft (oder noch ausblendet).
        /// </summary>
        public bool Starten(RioGut gut, Action wirkung)
        {
            if (_phase != Phase.Aus) return false;
            if (!HatEbene)
            {
                wirkung?.Invoke();
                return true;
            }
            if (!InIdle) return false;

            _gut = gut;
            _wirkung = wirkung;
            _gewirkt = false;
            _phase = Phase.Wegstecken;
            _phaseAb = Time.time;
            RioKampfEingabe.Gesperrt = true;
            _sperrt = true;

            var inv = RioWaffenInventar.Spieler;
            _waffe = null;
            if (waffeWeg && inv != null && inv.Aktuell != null && inv.Aktuell != inv.Faust)
            {
                _waffe = inv.Aktuell;
                inv.Waehlen(inv.Faust);
            }
            else Abspielen();
            return true;
        }

        /// <summary>Waffe ist weg (Faust, kein Wechsel mehr im Gang).</summary>
        bool Weggesteckt()
        {
            var st = RioKampfStatus.Spieler;
            var inv = RioWaffenInventar.Spieler;
            if (st == null || inv == null) return true;
            return !st.Wechselt && (st.Waffe == null || (inv.Faust != null && st.Waffe == inv.Faust.daten));
        }

        void Abspielen()
        {
            _phase = Phase.Spielt;
            _phaseAb = Time.time;
            _anim.ResetTrigger(TrigHeal);
            _anim.ResetTrigger(TrigDrug);
            _anim.SetTrigger(_gut == RioGut.Heal ? TrigHeal : TrigDrug);
            var ton = _gut == RioGut.Heal ? TonHeal() : TonDroge();
            if (ton != null)
            {
                _quelle.clip = ton;
                _quelle.volume = lautstaerke;
                _quelle.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
                _quelle.Play();
            }
        }

        /// <summary>Animation Event: Prop in die Hand (am Anfang des Clips).</summary>
        public void KonsumProp(AnimationEvent e)
        {
            if (Gilt(e)) PropZeigen(_gut == RioGut.Heal ? Spritze() : Doese());
        }

        /// <summary>Animation Event: jetzt wirkt es (Nadel drin, Pille geschluckt).</summary>
        public void KonsumWirkung(AnimationEvent e)
        {
            if (Gilt(e)) Wirken();
        }

        /// <summary>Animation Event: fertig - Prop weg, Waffe wieder ziehen.</summary>
        public void KonsumEnde(AnimationEvent e)
        {
            if (Gilt(e)) Beenden();
        }

        /// <summary>Nur Events des laufenden Clips zaehlen, nicht die eines abgebrochenen.</summary>
        bool Gilt(AnimationEvent e)
        {
            if (_phase != Phase.Spielt) return false;
            var clip = e.animatorClipInfo.clip;
            string soll = _gut == RioGut.Heal ? RioKonsumNamen.ClipHeal : RioKonsumNamen.ClipDroge;
            return clip == null || clip.name == soll;
        }

        void Wirken()
        {
            if (_gewirkt) return;
            _gewirkt = true;
            var w = _wirkung;
            _wirkung = null;
            w?.Invoke();
        }

        void Beenden()
        {
            if (_phase == Phase.Aus) return;
            if (!_gewirkt) Wirken();
            _phase = Phase.Aus;
            PropZeigen(null);
            Freigeben();
        }

        /// <summary>Abbrechen: vor der Wirkung bleibt das Item erhalten.</summary>
        public void Abbrechen(string meldung)
        {
            if (_phase == Phase.Aus) return;
            bool vorher = !_gewirkt;
            bool spielt = _phase == Phase.Spielt;
            _phase = Phase.Aus;
            _wirkung = null;
            if (HatEbene)
            {
                _anim.ResetTrigger(TrigHeal);
                _anim.ResetTrigger(TrigDrug);
                if (spielt) _anim.CrossFadeInFixedTime(ZustandIdle, blende, _ebene);
            }
            if (_quelle != null && _quelle.isPlaying) _quelle.Stop();
            PropZeigen(null);
            Freigeben();
            if (vorher && !string.IsNullOrEmpty(meldung)) RioInventar.Melden(meldung);
        }

        void Freigeben()
        {
            if (_sperrt)
            {
                _sperrt = false;
                if (!RioHandy.IstOffen && !RioBagFenster.IstOffen) RioKampfEingabe.Gesperrt = false;
            }
            var inv = RioWaffenInventar.Spieler;
            if (_waffe != null && inv != null && inv.Aktuell == inv.Faust) inv.Waehlen(_waffe);
            _waffe = null;
        }

        void Beschaedigt(RioTreffer t)
        {
            if (_phase != Phase.Aus && abbruchBeiTreffer) Abbrechen("Abgebrochen – Treffer");
        }

        void Update()
        {
            if (_phase == Phase.Aus || !HatEbene) return;

            if (_leben != null && !_leben.Lebt) { Abbrechen(null); return; }
            if (RioHandy.IstOffen) { Abbrechen(null); return; }
            if (abbruchBeiSprint && Sprintet())
            {
                Abbrechen("Abgebrochen – Sprint");
                return;
            }
            RioKampfEingabe.Gesperrt = true;

            float t = Time.time - _phaseAb;
            if (_phase == Phase.Wegstecken)
            {
                if (Weggesteckt() || t > wegsteckenMax) Abspielen();
                return;
            }

            // Event verpasst (Animator gedrosselt o. ae.): trotzdem wirken und enden
            bool heal = _gut == RioGut.Heal;
            if (!_gewirkt && t > (heal ? RioKonsumNamen.HealWirkung : RioKonsumNamen.DrogeWirkung) + sicherheit) Wirken();
            if (t > (heal ? RioKonsumNamen.HealEnde : RioKonsumNamen.DrogeEnde) + sicherheit) Beenden();
        }

        /// <summary>
        /// Sprint: das Ziel-Tempo der Steuerung springt beim Druecken sofort
        /// hoch, das echte Tempo erst nach einer Sekunde Anlauf.
        /// </summary>
        bool Sprintet()
        {
            if (_figur != null && _figur.isActiveAndEnabled && _figur.ZielTempo > sprintAb) return true;
            return _hatTempo && _anim.GetFloat(ParamTempo) > sprintAb;
        }

        void LateUpdate()
        {
            // Prop ein- und ausblenden (Groesse)
            if (_prop == null) return;
            _propAnteil = Mathf.MoveTowards(_propAnteil, _propZiel, Time.deltaTime / Mathf.Max(0.01f, propBlende));
            float s = Mathf.SmoothStep(0f, 1f, _propAnteil);
            _prop.transform.localScale = _propGroesse * s;
            if (_propAnteil <= 0f && _propZiel <= 0f)
            {
                _prop.SetActive(false);
                _prop = null;
            }
        }

        // ------------------------------------------------ Props

        void PropZeigen(GameObject p)
        {
            if (p == null)
            {
                _propZiel = 0f;
                return;
            }
            if (_prop != null && _prop != p) _prop.SetActive(false);
            if (_prop != p) _propAnteil = 0f;
            _prop = p;
            _propZiel = 1f;
            _propGroesse = p == _spritze ? _spritzeGroesse : _doeseGroesse;
            _prop.transform.localScale = _propGroesse * 0.001f;
            _prop.SetActive(true);
        }

        Vector3 _spritzeGroesse, _doeseGroesse;

        /// <summary>Spritze laengs der Hand: Kolben in der Faust, Nadel vorne hinaus.</summary>
        GameObject Spritze()
        {
            if (_spritze != null) return _spritze;
            var weiss = new Color(0.92f, 0.93f, 0.92f);
            _spritze = PropBauen("Prop_Spritze", out _spritzeGroesse,
                (PrimitiveType.Cylinder, new Vector3(0f, 0.0975f, 0f), new Vector3(0.034f, 0.0225f, 0.034f), weiss, 0.6f),
                (PrimitiveType.Cylinder, new Vector3(0f, 0.1475f, 0f), new Vector3(0.034f, 0.0275f, 0.034f), new Color(0.43f, 0.70f, 0.37f), 0.7f),
                (PrimitiveType.Cylinder, new Vector3(0f, 0.178f, 0f), new Vector3(0.016f, 0.004f, 0.016f), new Color(0.35f, 0.24f, 0.17f), 0.3f),
                (PrimitiveType.Cylinder, new Vector3(0f, 0.196f, 0f), new Vector3(0.005f, 0.014f, 0.005f), new Color(0.78f, 0.8f, 0.83f), 0.9f));
            return _spritze;
        }

        /// <summary>Braune Pillendose mit weissem Deckel und Etikett.</summary>
        GameObject Doese()
        {
            if (_doese != null) return _doese;
            _doese = PropBauen("Prop_Pillendose", out _doeseGroesse,
                (PrimitiveType.Cylinder, new Vector3(0f, 0.11f, 0f), new Vector3(0.048f, 0.04f, 0.048f), new Color(0.55f, 0.32f, 0.12f), 0.65f),
                (PrimitiveType.Cylinder, new Vector3(0f, 0.105f, 0f), new Vector3(0.0486f, 0.018f, 0.0486f), new Color(0.86f, 0.8f, 0.68f), 0.2f),
                (PrimitiveType.Cylinder, new Vector3(0f, 0.157f, 0f), new Vector3(0.052f, 0.008f, 0.052f), new Color(0.95f, 0.95f, 0.93f), 0.4f));
            return _doese;
        }

        /// <summary>
        /// Prop aus einfachen Teilen (y laengs der Hand, Ursprung in der
        /// Handmitte), an den Hand-Knochen gehaengt.
        /// </summary>
        GameObject PropBauen(string name, out Vector3 groesse,
                             params (PrimitiveType art, Vector3 pos, Vector3 skala, Color farbe, float glanz)[] teile)
        {
            var go = new GameObject(name);
            foreach (var t in teile)
            {
                var g = GameObject.CreatePrimitive(t.art);
                // Kein Collider (sonst stoesst die Figur an ihr eigenes Prop);
                // Destroy statt DestroyImmediate, das geht auch im Event
                var c = g.GetComponent<Collider>();
                if (c != null)
                {
                    c.enabled = false;
                    Destroy(c);
                }
                g.transform.SetParent(go.transform, false);
                g.transform.localPosition = t.pos;
                g.transform.localScale = t.skala;
                var r = g.GetComponent<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", t.farbe);
                mpb.SetColor("_Color", t.farbe);
                mpb.SetFloat("_Smoothness", t.glanz);
                r.SetPropertyBlock(mpb);
            }
            if (_hand != null)
            {
                go.transform.SetPositionAndRotation(_hand.position + _hand.rotation * griff,
                                                    _hand.rotation * Quaternion.FromToRotation(Vector3.up, griff.normalized));
                go.transform.SetParent(_hand, true);
            }
            groesse = go.transform.localScale;
            go.SetActive(false);
            return go;
        }

        // ------------------------------------------------ Toene

        AudioClip TonHeal()
        {
            var d = RioInventarDaten.Da;
            if (d.tonHeal != null) return d.tonHeal;
            if (_tonHeal == null) _tonHeal = RioKonsumToene.Heal();
            return _tonHeal;
        }

        AudioClip TonDroge()
        {
            var d = RioInventarDaten.Da;
            if (d.tonDroge != null) return d.tonDroge;
            if (_tonDroge == null) _tonDroge = RioKonsumToene.Droge();
            return _tonDroge;
        }
    }

    /// <summary>Namen und Zeiten, die Controller-Werkzeug und Laufzeit teilen.</summary>
    public static class RioKonsumNamen
    {
        public const string Ebene = "Konsum";
        public const string Idle = "Idle", ZustandHeal = "UseHeal", ZustandDroge = "UseDrug";
        public const string TriggerHeal = "UseHeal", TriggerDroge = "UseDrug";
        public const string ClipHeal = "Konsum_Heal", ClipDroge = "Konsum_Droge";

        /// <summary>Heal: Spritze in den linken Oberarm.</summary>
        public const float HealLaenge = 1.65f, HealProp = 0.06f, HealWirkung = 0.8f, HealEnde = 1.36f;

        /// <summary>Droge: Pillendose an den Mund, Kopf zurueck, schlucken.</summary>
        public const float DrogeLaenge = 1.5f, DrogeProp = 0.06f, DrogeWirkung = 0.92f, DrogeEnde = 1.22f;

        /// <summary>Uebergaenge Idle &lt;-&gt; Use (Sekunden).</summary>
        public const float Uebergang = 0.15f;
    }

    /// <summary>
    /// Platzhalter-Toene im Takt der Clips (zur Laufzeit gerechnet,
    /// RioSynth). Heal: Kappe ab, Nadel, Klick und Zischen des Injektors.
    /// Droge: Deckel, Pillen klappern, Schlucken.
    /// </summary>
    public static class RioKonsumToene
    {
        public static AudioClip Heal()
        {
            var zisch = new RioSynth.Band(21, 0.35f, 0.92f);
            return RioSynth.Machen("RioKonsumHeal", 1.3f, t =>
            {
                float a = RioSynth.Klick(t, 0.08f, 2300f, 0.006f) * 0.6f + RioSynth.Klick(t, 0.08f, 190f, 0.02f) * 0.5f;
                a += RioSynth.Klick(t, 0.5f, 4300f, 0.003f) * 0.35f;
                a += RioSynth.Klick(t, 0.64f, 3100f, 0.008f) * 0.9f + RioSynth.Klick(t, 0.64f, 260f, 0.025f) * 0.6f;
                float h = t < 0.64f ? 0f : RioSynth.Huelle(t - 0.64f, 0.03f, 0.16f);
                a += zisch.Naechster() * h * 0.5f;
                a += RioSynth.Klick(t, 1.12f, 2600f, 0.004f) * 0.25f;
                return a;
            });
        }

        public static AudioClip Droge()
        {
            var z = new System.Random(5);
            var klapper = new float[7];
            for (int i = 0; i < klapper.Length; i++) klapper[i] = 0.3f + (float)z.NextDouble() * 0.18f;
            var luft = new RioSynth.Band(9, 0.05f, 0.3f);
            return RioSynth.Machen("RioKonsumDroge", 1.35f, t =>
            {
                float a = RioSynth.Klick(t, 0.06f, 1800f, 0.006f) * 0.5f + RioSynth.Klick(t, 0.07f, 900f, 0.01f) * 0.3f;
                for (int i = 0; i < klapper.Length; i++)
                    a += RioSynth.Klick(t, klapper[i], 2600f + i * 230f, 0.004f) * (0.35f + 0.08f * (i % 3));
                a += Schluck(t, 0.88f, 1f) + Schluck(t, 1.02f, 0.55f);
                a += luft.Naechster() * RioSynth.Glocke(t, 0.9f, 0.05f) * 0.12f;
                return a;
            });
        }

        /// <summary>Gluck: kurzer fallender Ton.</summary>
        static float Schluck(float t, float ab, float laut)
        {
            if (t < ab) return 0f;
            float u = t - ab;
            float phase = 2f * Mathf.PI * (170f * u + 220f * 0.03f * (1f - Mathf.Exp(-u / 0.03f)));
            return Mathf.Sin(phase) * RioSynth.Huelle(u, 0.008f, 0.045f) * 0.8f * laut;
        }
    }
}
