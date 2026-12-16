using System;
using Rio.Handy;
using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>Was RioKonsum abspielen kann (je ein Zustand auf der Ebene Konsum).</summary>
    public enum RioAktion { Heal, Pillen, Chick, Zigarre, Aufheben, Ablegen, Reinlegen }

    /// <summary>
    /// Kurze Oberkoerper-Animationen auf der Ebene "Konsum" (Oberkoerper-
    /// Maske, Override, Gewicht 1; die Beine laufen weiter, man kann dabei
    /// gehen): Heal, Drogen (Pillen, Chick, Zigarre) und die Bag-Aktionen
    /// Aufheben, Ablegen, Reinlegen. Zustaende: Idle (leer, laesst die
    /// Ebenen darunter durch) und je Aktion einer; hinein per Trigger mit
    /// 0,15 s Uebergang, zurueck per Exit Time mit 0,15 s. Gebaut von
    /// RioKonsumWerkzeug.
    ///
    /// Ablauf beim Benutzen: Waffe wegstecken (warten, bis sie weg ist) -
    /// Trigger, Ton - Event KonsumProp: Prop ueber den RioHalter in die
    /// Hand - Event KonsumWirkung: im richtigen Moment (Nadel drin, Pille
    /// geschluckt, Zug genommen) wirkt es, erst dann ist das Item verbraucht
    /// - Event KonsumEnde: Prop aus, Sperre los, Waffe wieder ziehen.
    /// Bag-Aktionen: ohne Wegstecken und ohne Prop; KonsumWirkung ist der
    /// Moment des Greifens bzw. Loslassens.
    ///
    /// Waehrenddessen kein Schiessen, Zielen, Rad, Waffenwechsel
    /// (RioKampfEingabe.Gesperrt), keine Haltung, kein erneutes Ausloesen
    /// (erst wieder, wenn die Ebene ganz in Idle ist). Beim Benutzen brechen
    /// Sprint, Treffer (jeder Schaden), Tod und Handy ab; vor der Wirkung
    /// bleibt das Item erhalten. Events aus einem abgebrochenen Lauf zaehlen
    /// nicht (Phase und Clip werden geprueft); fehlt ein Event, greift es
    /// nach der Event-Zeit plus sicherheit trotzdem.
    ///
    /// Sitzt am Animator der Spielfigur; die Schnellleiste haengt es an.
    /// Ohne Ebene im Controller wirkt alles sofort.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioKonsum : MonoBehaviour
    {
        public static RioKonsum Spieler { get; private set; }

        /// <summary>Laeuft gerade etwas (beim Spieler), Wegstecken eingeschlossen?</summary>
        public static bool Aktiv => Spieler != null && Spieler._phase != Phase.Aus;

        /// <summary>Die laufende Aktion (nur gueltig, solange Aktiv).</summary>
        public static RioAktion Laufend => Spieler != null ? Spieler._aktion : RioAktion.Heal;

        [Header("Abbruch beim Benutzen (vor der Wirkung bleibt das Item erhalten)")]
        [Tooltip("Jeder Schaden bricht ab.")]
        public bool abbruchBeiTreffer = true;
        [Tooltip("Sprinten bricht ab.")]
        public bool abbruchBeiSprint = true;
        [Tooltip("Ab diesem Tempo (m/s) gilt es als Sprint. Gilt fuers Ziel-Tempo der Steuerung "
               + "(sofort beim Druecken) und fuer den Animator-Parameter Tempo.")]
        public float sprintAb = 3.8f;

        [Header("Ablauf")]
        [Tooltip("Waffe vor dem Benutzen wegstecken und danach wieder ziehen.")]
        public bool waffeWeg = true;
        [Tooltip("Hoechstens so lange aufs Wegstecken warten (Sekunden).")]
        public float wegsteckenMax = 1.2f;
        [Tooltip("Uebergang zurueck nach Idle beim Abbrechen (Sekunden).")]
        public float blende = 0.15f;
        [Tooltip("Kommt ein Animation Event nicht (Animator gedrosselt), greift es so viel spaeter (Sekunden).")]
        public float sicherheit = 0.4f;

        [Header("Ton")]
        [Range(0f, 1f)] public float lautstaerke = 0.8f;

        enum Phase { Aus, Wegstecken, Spielt }

        static readonly int ZustandIdle = Animator.StringToHash(RioKonsumNamen.Idle);
        static readonly int ParamTempo = Animator.StringToHash("Speed");

        Animator _anim;
        RioHalter _halter;
        Rio.Player.BlockCharacterController _figur;
        int _ebene = -1;
        bool _hatTempo;
        RioLeben _leben;
        Phase _phase;
        RioAktion _aktion;
        GameObject _prop;
        AudioClip _ton;
        Action _wirkung;
        bool _gewirkt, _sperrt, _benutzen;
        float _phaseAb;
        RioWaffenInventar.Eintrag _waffe;
        AudioSource _quelle;

        // Je Aktion: Trigger, der tatsaechliche Clip im Controller und seine Event-Zeiten
        readonly int[] _trigger = new int[RioKonsumNamen.Anzahl];
        readonly string[] _clip = new string[RioKonsumNamen.Anzahl];
        readonly float[] _wirkZeit = new float[RioKonsumNamen.Anzahl];
        readonly float[] _endZeit = new float[RioKonsumNamen.Anzahl];
        readonly bool[] _hatZustand = new bool[RioKonsumNamen.Anzahl];
        readonly AudioClip[] _platzhalter = new AudioClip[RioKonsumNamen.Anzahl];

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
            _halter = RioHalter.An(_anim, true);
            _ebene = _anim.GetLayerIndex(RioKonsumNamen.Ebene);
            foreach (var p in _anim.parameters)
                if (p.nameHash == ParamTempo) _hatTempo = true;
            _figur = GetComponentInParent<Rio.Player.BlockCharacterController>();
            // Die Ebene bleibt immer an: Idle ist leer und laesst durch
            if (_ebene >= 0) _anim.SetLayerWeight(_ebene, 1f);
            ClipsLesen();

            _quelle = gameObject.AddComponent<AudioSource>();
            _quelle.playOnAwake = false;
            _quelle.spatialBlend = 0.7f;
            _quelle.rolloffMode = AudioRolloffMode.Linear;
            _quelle.minDistance = 3f;
            _quelle.maxDistance = 30f;
            _quelle.dopplerLevel = 0f;
        }

        /// <summary>
        /// Welche Clips der Controller je Aktion spielt (eigener Platzhalter
        /// oder ein eingezogener Mixamo-Clip) und wann deren Events kommen.
        /// </summary>
        void ClipsLesen()
        {
            var clips = _anim.runtimeAnimatorController != null ? _anim.runtimeAnimatorController.animationClips : null;
            for (int i = 0; i < RioKonsumNamen.Anzahl; i++)
            {
                var a = RioKonsumNamen.Von((RioAktion)i);
                _trigger[i] = Animator.StringToHash(a.trigger);
                _clip[i] = a.clip;
                _wirkZeit[i] = a.wirkung;
                _endZeit[i] = a.ende;
                foreach (var p in _anim.parameters)
                    if (p.nameHash == _trigger[i]) _hatZustand[i] = true;
                if (clips == null) continue;
                foreach (var c in clips)
                {
                    if (c == null || (c.name != a.clip && c.name != a.mixamo)) continue;
                    _clip[i] = c.name;
                    foreach (var e in c.events)
                    {
                        if (e.functionName == "KonsumWirkung") _wirkZeit[i] = e.time;
                        else if (e.functionName == "KonsumEnde") _endZeit[i] = e.time;
                    }
                    if (c.name == a.mixamo) break;   // Mixamo-Clip geht vor
                }
            }
        }

        void Start()
        {
            // Props vorab anlegen, nicht erst im Animation Event
            var d = RioInventarDaten.Da;
            foreach (var g in RioInventar.Gueter)
                if (d.Von(g).prop != null) _halter?.Vorbereiten(d.Von(g).prop);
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
        }

        bool HatEbene => _anim != null && _ebene >= 0 && _anim.isActiveAndEnabled;

        /// <summary>Die Ebene ist ganz in Idle (kein Clip blendet mehr aus).</summary>
        bool InIdle => !_anim.IsInTransition(_ebene) && _anim.GetCurrentAnimatorStateInfo(_ebene).shortNameHash == ZustandIdle;

        /// <summary>Gerade frei fuer eine neue Aktion?</summary>
        public bool Frei => _phase == Phase.Aus && (!HatEbene || InIdle);

        // ------------------------------------------------ Ablauf

        /// <summary>
        /// Heal oder Droge benutzen; die Wirkung kommt im passenden Moment
        /// der Animation. false, wenn gerade etwas laeuft (oder noch ausblendet).
        /// </summary>
        public bool Benutzen(RioGut gut, Action wirkung)
        {
            var aktion = gut == RioGut.Heal ? RioAktion.Heal : gut == RioGut.Chick ? RioAktion.Chick
                       : gut == RioGut.Zigarre ? RioAktion.Zigarre : RioAktion.Pillen;
            var ware = RioInventarDaten.Da.Von(gut);
            return Starten(aktion, wirkung, true, ware.prop, ware.ton);
        }

        /// <summary>Bag-Aktion (Aufheben, Ablegen, Reinlegen): wirkung im Moment des Greifens.</summary>
        public bool Aktion(RioAktion aktion, Action wirkung) => Starten(aktion, wirkung, false, null, null);

        bool Starten(RioAktion aktion, Action wirkung, bool benutzen, GameObject prop, AudioClip ton)
        {
            if (_phase != Phase.Aus) return false;
            if (!HatEbene || !_hatZustand[(int)aktion])
            {
                wirkung?.Invoke();
                return true;
            }
            if (!InIdle) return false;
            if (benutzen && RioBagFenster.IstOffen) RioBagFenster.Schliessen();

            _aktion = aktion;
            _benutzen = benutzen;
            _prop = prop;
            _ton = ton != null ? ton : Platzhalter(aktion);
            _wirkung = wirkung;
            _gewirkt = false;
            _phase = Phase.Wegstecken;
            _phaseAb = Time.time;
            RioKampfEingabe.Gesperrt = true;
            _sperrt = true;

            var inv = RioWaffenInventar.Spieler;
            _waffe = null;
            if (benutzen && waffeWeg && inv != null && inv.Aktuell != null && inv.Aktuell != inv.Faust)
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
            for (int i = 0; i < _trigger.Length; i++)
                if (_hatZustand[i]) _anim.ResetTrigger(_trigger[i]);
            _anim.SetTrigger(_trigger[(int)_aktion]);
            if (_ton != null)
            {
                _quelle.clip = _ton;
                _quelle.volume = lautstaerke;
                _quelle.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
                _quelle.Play();
            }
        }

        /// <summary>Animation Event: Prop in die Hand (am Anfang des Clips).</summary>
        public void KonsumProp(AnimationEvent e)
        {
            if (Gilt(e) && _prop != null) _halter?.Zeigen(_prop);
        }

        /// <summary>Animation Event: jetzt wirkt es (Nadel drin, geschluckt, Zug, gegriffen).</summary>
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
            return clip == null || clip.name == _clip[(int)_aktion];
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
            _halter?.Ausblenden();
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
                for (int i = 0; i < _trigger.Length; i++)
                    if (_hatZustand[i]) _anim.ResetTrigger(_trigger[i]);
                if (spielt) _anim.CrossFadeInFixedTime(ZustandIdle, blende, _ebene);
            }
            if (_quelle != null && _quelle.isPlaying) _quelle.Stop();
            _halter?.Ausblenden();
            Freigeben();
            if (vorher && !string.IsNullOrEmpty(meldung)) RioInventar.Warnen(meldung);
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
            if (_phase != Phase.Aus && _benutzen && abbruchBeiTreffer) Abbrechen("Abgebrochen – Treffer");
        }

        void Update()
        {
            if (_phase == Phase.Aus || !HatEbene) return;

            if (_leben != null && !_leben.Lebt) { Abbrechen(null); return; }
            if (RioHandy.IstOffen) { Abbrechen(null); return; }
            if (_benutzen && abbruchBeiSprint && Sprintet())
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
            int i = (int)_aktion;
            if (!_gewirkt && t > _wirkZeit[i] + sicherheit) Wirken();
            if (t > _endZeit[i] + sicherheit) Beenden();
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

        AudioClip Platzhalter(RioAktion a)
        {
            int i = (int)a;
            if (_platzhalter[i] == null) _platzhalter[i] = RioKonsumToene.Fuer(a);
            return _platzhalter[i];
        }
    }

    /// <summary>Namen und Zeiten, die Controller-Werkzeug und Laufzeit teilen.</summary>
    public static class RioKonsumNamen
    {
        public const string Ebene = "Konsum";
        public const string Idle = "Idle";

        /// <summary>Uebergaenge Idle &lt;-&gt; Aktion (Sekunden).</summary>
        public const float Uebergang = 0.15f;

        /// <summary>Ein Zustand der Ebene: Name, Trigger, Clip und Event-Zeiten des Platzhalters.</summary>
        public struct Ablauf
        {
            public string zustand, trigger, clip;
            /// <summary>Clipname eines eingezogenen Mixamo-Clips (Dateiname in Rio/Animationen/Figur/Mixamo), sonst null.</summary>
            public string mixamo;
            public float laenge, prop, wirkung, ende;
        }

        public const int Anzahl = 7;

        static readonly Ablauf[] Ablaeufe =
        {
            // Heal: Spritze in den linken Oberarm
            new Ablauf { zustand = "UseHeal", trigger = "UseHeal", clip = "Konsum_Heal", laenge = 1.65f, prop = 0.06f, wirkung = 0.8f, ende = 1.36f },
            // Pillen: Dose an den Mund, Kopf zurueck, schlucken
            new Ablauf { zustand = "UseDrug", trigger = "UseDrug", clip = "Konsum_Droge", laenge = 1.5f, prop = 0.06f, wirkung = 0.92f, ende = 1.22f },
            // Chick: an den Mund, Zug, ausatmen
            new Ablauf { zustand = "UseChick", trigger = "UseChick", clip = "Konsum_Chick", mixamo = "Chick", laenge = 2.2f, prop = 0.06f, wirkung = 1.05f, ende = 1.9f },
            // Zigarre: an den Mund, langer Zug, ausatmen
            new Ablauf { zustand = "UseZigarre", trigger = "UseZigarre", clip = "Konsum_Zigarre", mixamo = "Zigarre", laenge = 2.6f, prop = 0.06f, wirkung = 1.3f, ende = 2.3f },
            // Bag aufheben: buecken, greifen, hoch (0,6 s)
            new Ablauf { zustand = "Aufheben", trigger = "Aufheben", clip = "Aktion_Aufheben", laenge = 0.6f, prop = 0.02f, wirkung = 0.3f, ende = 0.43f },
            // Bag ablegen: buecken, loslassen, hoch (0,6 s)
            new Ablauf { zustand = "Ablegen", trigger = "Ablegen", clip = "Aktion_Ablegen", laenge = 0.6f, prop = 0.02f, wirkung = 0.32f, ende = 0.43f },
            // Waffe in die Bag: Arm nach unten vorn, loslassen
            new Ablauf { zustand = "Reinlegen", trigger = "Reinlegen", clip = "Aktion_Reinlegen", laenge = 0.55f, prop = 0.02f, wirkung = 0.27f, ende = 0.38f },
        };

        public static Ablauf Von(RioAktion a) => Ablaeufe[(int)a];
    }

    /// <summary>
    /// Platzhalter-Toene im Takt der Clips (zur Laufzeit gerechnet,
    /// RioSynth). Eigene Aufnahmen gehen je Gut in RioInventarDaten (ton).
    /// </summary>
    public static class RioKonsumToene
    {
        public static AudioClip Fuer(RioAktion a)
        {
            switch (a)
            {
                case RioAktion.Heal: return Heal();
                case RioAktion.Pillen: return Droge();
                case RioAktion.Chick: return Rauchen("RioKonsumChick", 0.42f, 1.0f, 0.55f, 1.5f);
                case RioAktion.Zigarre: return Rauchen("RioKonsumZigarre", 0.5f, 1.2f, 0.85f, 1.9f);
                case RioAktion.Reinlegen: return Stoff("RioAktionReinlegen", 0.55f, 0.24f, true);
                default: return Stoff("RioAktion" + a, 0.6f, 0.3f, false);
            }
        }

        static AudioClip Heal()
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

        static AudioClip Droge()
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

        /// <summary>Feuerzeug (Reibrad, Flamme), Zug (Knistern, Einatmen), Ausatmen.</summary>
        static AudioClip Rauchen(string name, float feuer, float zugAb, float zugLang, float ausAb)
        {
            var flamme = new RioSynth.Band(31, 0.02f, 0.12f);
            var knister = new System.Random(17);
            var atem = new RioSynth.Band(37, 0.05f, 0.35f);
            var aus = new RioSynth.Band(41, 0.03f, 0.22f);
            return RioSynth.Machen(name, ausAb + 0.9f, t =>
            {
                // Reibrad: drei schnelle Klicks, dann kurz die Flamme
                float a = RioSynth.Klick(t, feuer - 0.12f, 3400f, 0.003f) * 0.35f
                        + RioSynth.Klick(t, feuer - 0.08f, 3900f, 0.003f) * 0.3f
                        + RioSynth.Klick(t, feuer - 0.04f, 3600f, 0.003f) * 0.3f;
                a += flamme.Naechster() * RioSynth.Glocke(t, feuer + 0.12f, 0.12f) * 0.22f;
                // Zug: leises Einatmen mit Glut-Knistern
                float zug = t < zugAb || t > zugAb + zugLang ? 0f : Mathf.Sin(Mathf.PI * (t - zugAb) / zugLang);
                a += atem.Naechster() * zug * 0.16f;
                if (zug > 0.2f && knister.NextDouble() < 0.0016) a += 0.25f;
                // Ausatmen: weiches Rauschen
                float raus = t < ausAb ? 0f : RioSynth.Huelle(t - ausAb, 0.08f, 0.35f);
                a += aus.Naechster() * raus * 0.3f;
                return a;
            });
        }

        /// <summary>Stoff rascheln, dumpfes Absetzen; mit Reissverschluss (Reinlegen).</summary>
        static AudioClip Stoff(string name, float laenge, float moment, bool zipper)
        {
            var rascheln = new RioSynth.Band(53, 0.15f, 0.6f);
            var z = new System.Random(59);
            return RioSynth.Machen(name, laenge + 0.2f, t =>
            {
                float a = rascheln.Naechster() * RioSynth.Glocke(t, moment - 0.05f, 0.12f) * 0.28f;
                a += RioSynth.Klick(t, moment, 140f, 0.04f) * 0.55f;
                if (zipper && t > moment - 0.2f && t < moment - 0.02f && z.NextDouble() < 0.02) a += 0.18f;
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
