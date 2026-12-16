using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Figur
{
    /// <summary>
    /// Messer und Faust.
    ///
    /// Tippen gibt den naechsten Schlag der Combo: Faust links, rechts,
    /// links-rechts im Wechsel; Messer zwei Hiebe und ein Stich. Die Faust
    /// hat dazu einen schweren Schlag: Knopf halten und loslassen (oder
    /// lange halten), mehr Schaden, der Getroffene taumelt laenger.
    ///
    /// Ablauf eines Schlags (Anteile seiner Dauer):
    ///   0    Schwung beginnt, Figur dreht sich aufs naechste Ziel in
    ///        Reichweite, kleiner Schritt nach vorn
    ///   0,42 Treffer-Pruefung: eine Kugel vor der Brust
    ///        (OverlapSphereNonAlloc), jedes Ziel hoechstens einmal
    ///   1    Arm wieder unten; ein Druck in der zweiten Haelfte schliesst
    ///        den naechsten Schlag direkt an
    ///
    /// Sitzt ein Treffer: Treffer-Stopp (Messer 50 ms, Faust weniger),
    /// Ton, kurzer Ruck am Telefon, Taumeln beim Getroffenen.
    ///
    /// Faust: eigene Clips auf der Animator-Ebene "Nahkampf" (Jab links,
    /// Gerade rechts, Haken links; schwer ein rechter Schwinger mit
    /// Ausholen). Jeder Schlag blendet per CrossFade in den naechsten, die
    /// Ebene blendet ein und nach der Kombo weich aus. Der Treffer kommt im
    /// richtigen Bild per Animation Event (NahkampfTreffer) aus dem Clip;
    /// kommt keins (Clip fehlt), prueft die Zeit wie frueher.
    ///
    /// Messer: wie bisher Hand-IK auf der Grundebene und eine Drehung des
    /// Oberkoerpers - nur die Toene sind neu.
    ///
    /// Toene: je Schlag und Treffer einer aus mehreren Varianten mit
    /// gestreuter Tonhoehe und Lautstaerke (Felder an der Waffe, Gruppe
    /// Ton-Varianten).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(60)]
    public class RioFigurNahkampf : MonoBehaviour
    {
        [Header("Schlag")]
        [Tooltip("Schritt nach vorn je Schlag, in Metern.")]
        public float schritt = 0.22f;
        [Tooltip("Schritt beim schweren Schlag.")]
        public float schrittSchwer = 0.4f;
        [Tooltip("So lange halten, dann wird es ein schwerer Schlag (Sekunden).")]
        public float halteSchwelle = 0.28f;
        [Tooltip("So lange nach einem Schlag geht die Combo weiter (Sekunden).")]
        public float comboFenster = 0.35f;
        [Tooltip("Ziele in diesem Winkel vor dem Blick werden angesteuert (Grad).")]
        public float ausrichtWinkel = 75f;
        [Tooltip("Wie weit ueber die Reichweite hinaus ausgerichtet wird (m).")]
        public float ausrichtZugabe = 1.2f;

        [Header("Faust: Animation (Ebene Nahkampf)")]
        [Tooltip("Sekunden, bis die Ebene beim ersten Schlag ganz an ist.")]
        public float einblenden = 0.06f;
        [Tooltip("Sekunden fuer das Ausblenden nach der Kombo.")]
        public float ausblenden = 0.22f;
        [Tooltip("Ueberblenden von Schlag zu Schlag (Sekunden).")]
        public float ueberblenden = 0.07f;
        [Tooltip("Ab diesem Anteil eines Schlags startet ein vorgemerkter naechster "
               + "Schlag schon (die Rueckholphase wird ueberblendet).")]
        [Range(0.4f, 1f)]
        public float kettenAb = 0.62f;

        [Header("Treffer-Stopp (Sekunden)")]
        public float stoppMesser = 0.05f;
        public float stoppFaust = 0.03f;
        public float stoppSchwer = 0.07f;

        /// <summary>Sperrt neue Schlaege (Waffenrad offen, Wechsel).</summary>
        public bool Gesperrt { get; set; }

        /// <summary>Messer oder Faust ist ausgeruestet.</summary>
        public bool Aktiv => _daten != null;

        /// <summary>Gerade mitten im Schlag.</summary>
        public bool Schlaegt => _start >= 0f;

        /// <summary>Welcher Schlag der Combo (0, 1, 2), fuer Tests.</summary>
        public int ComboSchritt => _combo;

        /// <summary>Ob der laufende Schlag der schwere ist.</summary>
        public bool Schwer => _schwer;

        /// <summary>Zaehlt jeden sitzenden Treffer, fuer Tests.</summary>
        public int Treffer { get; private set; }

        /// <summary>Wie viele Pruefungen aus dem Animation Event kamen, fuer Tests.</summary>
        public int PruefungenPerEvent { get; private set; }

        /// <summary>Wie viele Pruefungen die Zeit ausloesen musste (Event kam nicht), fuer Tests.</summary>
        public int PruefungenPerZeit { get; private set; }

        /// <summary>Ob die Faust ueber Clips schlaegt (Ebene Nahkampf vorhanden).</summary>
        public bool Animiert => _ebene >= 0;

        RioWaffenDaten _daten;
        bool _messer;
        Animator _animator;
        CharacterController _cc;
        Transform _wurzel;
        Transform _brust, _schulterR, _schulterL;
        float _armLaenge = 0.55f;

        int _combo = -1;
        float _start = -1f, _dauer, _letztesEnde = -99f, _schrittGemacht;
        bool _schwer, _links, _gepruefet, _puffer, _pufferSchwer;
        float _druck = -1f;
        float _gewicht;
        Vector3 _ausrichtZiel;
        float _ausrichtStaerke;
        bool _hatZiel;

        // Ebene Nahkampf: Zustaende Schlag1..3 und SchlagSchwer
        static readonly int[] Schlaege =
        {
            Animator.StringToHash("Schlag1"), Animator.StringToHash("Schlag2"),
            Animator.StringToHash("Schlag3"), Animator.StringToHash("SchlagSchwer"),
        };
        static readonly string[] SchlagNamen = { "Schlag1", "Schlag2", "Schlag3", "SchlagSchwer" };
        int _ebene = -1;
        readonly float[] _schlagDauer = new float[4];
        readonly float[] _schlagTreffer = { 0.36f, 0.40f, 0.45f, 0.52f };
        float _ebenenGewicht, _gesetztesGewicht = -1f;
        int _nummer;
        float _trefferAnteil = 0.42f;
        int _letzterSchwung = -1, _letzterTreffer = -1;

        readonly Collider[] _nah = new Collider[24];
        readonly IVerwundbar[] _ziele = new IVerwundbar[8];
        readonly Collider[] _zielCollider = new Collider[8];
        readonly float[] _zielAbstand = new float[8];

        void Awake()
        {
            _animator = GetComponent<Animator>();
            _cc = GetComponentInParent<CharacterController>();
            _wurzel = _cc != null ? _cc.transform : transform.root;
            if (_animator != null && _animator.isHuman)
            {
                _brust = _animator.GetBoneTransform(HumanBodyBones.Chest)
                      ?? _animator.GetBoneTransform(HumanBodyBones.Spine);
                _schulterR = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _schulterL = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                var ell = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                var hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (_schulterR != null && ell != null && hand != null)
                    _armLaenge = Vector3.Distance(_schulterR.position, ell.position)
                               + Vector3.Distance(ell.position, hand.position);
            }
            SchlaegeFinden();
        }

        /// <summary>Ebene Nahkampf und die Laengen und Treffer-Zeitpunkte der Clips.</summary>
        void SchlaegeFinden()
        {
            _ebene = -1;
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            int ebene = _animator.GetLayerIndex("Nahkampf");
            if (ebene < 0) return;
            int gefunden = 0;
            foreach (var c in _animator.runtimeAnimatorController.animationClips)
            {
                if (c == null) continue;
                for (int i = 0; i < SchlagNamen.Length; i++)
                {
                    if (c.name != SchlagNamen[i] && !c.name.EndsWith("|" + SchlagNamen[i])) continue;
                    if (_schlagDauer[i] <= 0f) gefunden++;
                    _schlagDauer[i] = c.length;
                    foreach (var e in c.events)
                        if (e.functionName == nameof(NahkampfTreffer) && c.length > 0f)
                            _schlagTreffer[i] = e.time / c.length;
                }
            }
            if (gefunden == SchlagNamen.Length) _ebene = ebene;
        }

        /// <summary>Messer oder Faust in die Hand (das Modell zeigt der Controller).</summary>
        public void Ausruesten(RioWaffenDaten d)
        {
            _daten = d;
            _messer = d != null && d.prefab != null;
            Abbrechen();
        }

        /// <summary>Nahkampf aus (Schusswaffe oder Wechsel).</summary>
        public void Ablegen()
        {
            _daten = null;
            Abbrechen();
        }

        void Abbrechen()
        {
            _start = -1f;
            _druck = -1f;
            _puffer = false;
            _combo = -1;
        }

        // ------------------------------------------------ Eingabe und Ablauf

        void Update()
        {
            if (!Aktiv) { _gewicht = 0f; Ebene(false); return; }

            if (!Gesperrt) Eingabe();
            else _druck = -1f;

            if (_start >= 0f) Schwingen();
            else _gewicht = Mathf.MoveTowards(_gewicht, 0f, Time.deltaTime * 8f);

            // Die Faust-Ebene: an waehrend der Kombo, danach weich aus
            bool faust = !_messer && Animiert;
            Ebene(faust && (_start >= 0f || Time.time - _letztesEnde < comboFenster * 0.5f));
        }

        void Ebene(bool an)
        {
            if (_ebene < 0) return;
            float dauer = an ? einblenden : ausblenden;
            _ebenenGewicht = Mathf.MoveTowards(_ebenenGewicht, an ? 1f : 0f,
                                               Time.deltaTime / Mathf.Max(0.01f, dauer));
            if (!Mathf.Approximately(_ebenenGewicht, _gesetztesGewicht))
            {
                _gesetztesGewicht = _ebenenGewicht;
                _animator.SetLayerWeight(_ebene, _ebenenGewicht);
            }
        }

        void Eingabe()
        {
            bool schwerGeht = _daten.schwererSchaden > 0f;
            if (RioKampfEingabe.FeuerGedrueckt)
            {
                if (schwerGeht) _druck = Time.time;
                else Anfordern(false);
            }
            if (schwerGeht && _druck >= 0f)
            {
                float gehalten = Time.time - _druck;
                if (!RioKampfEingabe.Feuer)
                {
                    Anfordern(gehalten >= halteSchwelle);
                    _druck = -1f;
                }
                else if (gehalten >= halteSchwelle + 0.3f)
                {
                    // Lange gehalten: der schwere Schlag kommt von selbst
                    Anfordern(true);
                    _druck = -1f;
                }
            }
        }

        void Anfordern(bool schwer)
        {
            if (_start < 0f) { Beginnen(schwer); return; }
            // Mitten im Schlag: merken, wenn die zweite Haelfte laeuft. Die Faust
            // mit Clips merkt frueher, damit schnelles Tippen die Kombo traegt.
            float merkenAb = !_messer && Animiert ? 0.15f : 0.35f;
            if ((Time.time - _start) / _dauer > merkenAb)
            {
                _puffer = true;
                _pufferSchwer = schwer;
            }
        }

        void Beginnen(bool schwer)
        {
            int anzahl = Mathf.Max(1, _daten.combo);
            bool weiter = Time.time - _letztesEnde <= comboFenster && _combo >= 0;
            _combo = weiter ? (_combo + 1) % anzahl : 0;
            _schwer = schwer && !_messer;
            _links = !_messer && !_schwer && (_combo % 2 == 1);

            float dauer = Mathf.Max(0.15f, _daten.schlagdauer);
            if (_schwer) dauer *= 1.6f;
            else if (_combo == anzahl - 1 && anzahl > 1) dauer *= 1.15f;
            _trefferAnteil = 0.42f;

            // Faust mit Clips: Dauer und Treffer kommen aus dem Clip
            if (!_messer && Animiert)
            {
                _nummer = _schwer ? 3 : Mathf.Min(_combo, 2);
                dauer = _schlagDauer[_nummer];
                _trefferAnteil = _schlagTreffer[_nummer];
                bool laeuft = _ebenenGewicht > 0.01f;
                _animator.CrossFadeInFixedTime(Schlaege[_nummer], laeuft ? ueberblenden : 0f, _ebene, 0f);
            }
            _dauer = dauer;

            _start = Time.time;
            _gepruefet = false;
            _schrittGemacht = 0f;
            _puffer = false;
            _hatZiel = ZielSuchen(out _ausrichtZiel);

            RioKlang.Variiert(_daten.schwungToene, _daten.ton, ref _letzterSchwung, Brustpunkt(),
                              _schwer ? 0.95f : 0.65f, _schwer ? 0.85f : 1f,
                              _daten.tonhoeheStreuung, _daten.lautstaerkeStreuung);
        }

        /// <summary>
        /// Animation Event aus den Faust-Clips, im Bild, in dem die Faust ganz
        /// vorn ist. nummer: 0..2 Kombo, 3 schwer. Ein Event eines Clips, aus
        /// dem gerade herausgeblendet wird, zaehlt nicht.
        /// </summary>
        public void NahkampfTreffer(int nummer)
        {
            if (_start < 0f || _messer || _gepruefet || !Animiert || nummer != _nummer) return;
            _gepruefet = true;
            PruefungenPerEvent++;
            Pruefen();
        }

        void Schwingen()
        {
            float p = (Time.time - _start) / _dauer;

            // Ausrichten in der ersten Haelfte: aufs Ziel, sonst in Blickrichtung
            if (p < 0.5f)
            {
                Vector3 richtung;
                if (_hatZiel) richtung = _ausrichtZiel - _wurzel.position;
                else richtung = Blickrichtung();
                richtung.y = 0f;
                if (richtung.sqrMagnitude > 0.0001f)
                {
                    // Aufs Ziel so schnell, wie die Zielhilfe-Stufe sagt
                    // (Leicht: langsamer, nur ein Teil des Wegs im Schwung)
                    float tempo = _hatZiel ? 16f * Mathf.Clamp(_ausrichtStaerke, 0.2f, 1f) : 16f;
                    var soll = Quaternion.LookRotation(richtung);
                    _wurzel.rotation = Quaternion.Slerp(_wurzel.rotation, soll,
                                                        1f - Mathf.Exp(-tempo * Time.deltaTime));
                }
            }

            // Kleiner Schritt nach vorn bis zum Treffpunkt - nicht ins Ziel hinein
            float weit = _schwer ? schrittSchwer : schritt;
            if (_hatZiel)
            {
                Vector3 bis = _ausrichtZiel - _wurzel.position;
                bis.y = 0f;
                weit = Mathf.Min(weit, Mathf.Max(0f, bis.magnitude - 0.75f));
            }
            float soweit = weit * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.45f, p));
            if (_cc != null && _cc.enabled && soweit > _schrittGemacht)
            {
                _cc.Move(_wurzel.forward * (soweit - _schrittGemacht));
                _schrittGemacht = soweit;
            }

            // Gewicht der Hand-IK: hoch bis zum Treffpunkt, kurz halten, zurueck
            if (p < 0.42f) _gewicht = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.42f, p));
            else if (p < 0.55f) _gewicht = 1f;
            else _gewicht = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.55f, 1f, p));

            // Treffer: bei der Faust mit Clips per Animation Event; die Zeit
            // prueft nur, falls keins kommt (etwas spaeter, damit das Event Vorrang hat)
            bool perEvent = !_messer && Animiert;
            float pruefAb = perEvent ? _trefferAnteil + 0.15f : 0.42f;
            if (!_gepruefet && p >= pruefAb)
            {
                _gepruefet = true;
                if (perEvent) PruefungenPerZeit++;
                Pruefen();
            }

            // Faust: ein vorgemerkter Schlag startet schon in der Rueckholphase
            if (perEvent && _puffer && !Gesperrt && p >= kettenAb && _gepruefet)
            {
                _start = -1f;
                _letztesEnde = Time.time;
                Beginnen(_pufferSchwer);
                return;
            }

            if (p >= 1f)
            {
                _start = -1f;
                _letztesEnde = Time.time;
                if (_puffer && !Gesperrt) Beginnen(_pufferSchwer);
            }
        }

        // ------------------------------------------------ Treffen

        void Pruefen()
        {
            float reich = Mathf.Max(0.6f, _daten.nahReichweite);
            Vector3 vorn = _wurzel.forward;
            Vector3 mitte = _wurzel.position + Vector3.up * 1.15f + vorn * (reich * 0.55f);
            float radius = reich * 0.55f;

            int n = Physics.OverlapSphereNonAlloc(mitte, radius, _nah, ~0, QueryTriggerInteraction.Ignore);
            int zahl = 0;
            for (int i = 0; i < n; i++)
            {
                var c = _nah[i];
                if (c.transform.IsChildOf(_wurzel)) continue;
                if (!RioKampfRegeln.Finden(c, out var ziel, out _) || !ziel.Lebt) continue;

                // Je Ziel der Collider, der dem Schlag am naechsten liegt -
                // er bestimmt die Zone
                float d = (c.ClosestPoint(mitte) - mitte).sqrMagnitude;
                int j = 0;
                for (; j < zahl; j++) if (ReferenceEquals(_ziele[j], ziel)) break;
                if (j == zahl)
                {
                    if (zahl == _ziele.Length) continue;
                    _ziele[zahl] = ziel;
                    _zielCollider[zahl] = c;
                    _zielAbstand[zahl] = d;
                    zahl++;
                }
                else if (d < _zielAbstand[j])
                {
                    _zielCollider[j] = c;
                    _zielAbstand[j] = d;
                }
            }

            bool getroffen = false;
            for (int j = 0; j < zahl; j++)
            {
                var c = _zielCollider[j];
                Vector3 punkt = c.ClosestPoint(mitte);
                float grund = _schwer ? _daten.schwererSchaden : _daten.schaden;
                if (!_schwer && _combo == Mathf.Max(1, _daten.combo) - 1) grund *= 1.25f; // Abschluss
                var t = new RioTreffer
                {
                    schaden = grund,
                    art = RioTrefferArt.Nahkampf,
                    punkt = punkt,
                    normale = -vorn,
                    richtung = vorn,
                    taumeln = _schwer ? _daten.taumeln * 2.5f : _daten.taumeln,
                    quelle = _wurzel.gameObject,
                };
                if (RioKampfRegeln.Austeilen(c, ref t))
                {
                    getroffen = true;
                    RioTrefferEffekte.Koerper(punkt, -vorn, _messer ? 1f : 0.5f);
                }
                _ziele[j] = null;
                _zielCollider[j] = null;
            }

            if (!getroffen) return;
            Treffer++;
            var ton = _daten.trefferTon;
            if (ton == null && RioKampfMittel.Da != null) ton = RioKampfMittel.Da.treffer;
            if (_schwer && _daten.schwerTrefferTon != null)
                RioKlang.Variiert(null, _daten.schwerTrefferTon, ref _letzterTreffer, mitte, 1f, 1f,
                                  _daten.tonhoeheStreuung * 0.5f, _daten.lautstaerkeStreuung * 0.5f);
            else
                RioKlang.Variiert(_daten.trefferToene, ton, ref _letzterTreffer, mitte,
                                  _messer ? 0.9f : (_schwer ? 1f : 0.75f), _schwer ? 0.8f : 1f,
                                  _daten.tonhoeheStreuung, _daten.lautstaerkeStreuung);
            RioHaptik.Kurz(_schwer ? 30 : (_messer ? 18 : 10));
            RioHitstop.Ausloesen(_schwer ? stoppSchwer : (_messer ? stoppMesser : stoppFaust));
        }

        /// <summary>
        /// Naechstes Ziel in Reichweite und vor dem Blick: die Zielhilfe im
        /// Nahkampf. Reichweite und Winkel aus der Waffe (Gruppe Zielhilfe,
        /// 2 m), wie stark aus RioZielhilfe.Staerke - Stufe Aus oder Maus:
        /// gar nicht, dann schlaegt die Figur in Blickrichtung.
        /// </summary>
        bool ZielSuchen(out Vector3 wo)
        {
            wo = Vector3.zero;
            _ausrichtStaerke = RioZielhilfe.Staerke;
            if (_ausrichtStaerke <= 0f) return false;
            float reich = _daten.zielhilfeReichweite > 0f ? _daten.zielhilfeReichweite
                        : _daten.nahReichweite + ausrichtZugabe;
            float winkelGrenze = _daten.zielhilfeKegel > 0f ? _daten.zielhilfeKegel : ausrichtWinkel;
            Vector3 blick = Blickrichtung();
            float best = float.MaxValue;
            bool da = false;
            var alle = RioZiel.Alle;
            for (int i = 0; i < alle.Count; i++)
            {
                var l = alle[i];
                if (l == null || !l.Lebt) continue;
                Vector3 weg = l.transform.position - _wurzel.position;
                weg.y = 0f;
                float d = weg.magnitude;
                if (d > reich || d < 0.01f) continue;
                float winkel = Vector3.Angle(blick, weg);
                if (winkel > winkelGrenze) continue;
                float wert = d + winkel * 0.02f;
                if (wert < best)
                {
                    best = wert;
                    wo = l.transform.position;
                    da = true;
                }
            }
            return da;
        }

        Vector3 Blickrichtung()
        {
            var k = Camera.main;
            Vector3 v = k != null ? k.transform.forward : _wurzel.forward;
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : _wurzel.forward;
        }

        Vector3 Brustpunkt() => _wurzel.position + Vector3.up * 1.25f;

        // ------------------------------------------------ Bewegung

        /// <summary>Die schlagende Hand zum Ziel des Schlags ziehen.</summary>
        void OnAnimatorIK(int ebene)
        {
            if (ebene != 0 || _animator == null || _gewicht <= 0.001f || _daten == null) return;
            // Die Faust schlaegt mit Clips; Hand-IK nur fuers Messer (oder ohne Clips)
            if (!_messer && Animiert) return;

            var hand = _links ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
            var ellbogen = _links ? AvatarIKHint.LeftElbow : AvatarIKHint.RightElbow;
            var schulter = _links ? _schulterL : _schulterR;
            Vector3 vorn = _wurzel.forward, rechts = _wurzel.right, oben = Vector3.up;
            Vector3 s = schulter != null ? schulter.position : _wurzel.position + oben * 1.42f;
            float seite = _links ? -1f : 1f;
            float l = _armLaenge;
            float p = _start >= 0f ? Mathf.Clamp01((Time.time - _start) / _dauer) : 1f;

            Vector3 ziel;
            if (!_messer)
            {
                // Gerade zur Koerpermitte, der schwere Schlag etwas tiefer und weiter
                ziel = s + vorn * (l * (_schwer ? 1f : 0.95f)) - rechts * (seite * 0.12f)
                     - oben * (_schwer ? 0.12f : 0.04f);
            }
            else if (_combo == 2)
            {
                // Stich: gerade nach vorn, Bauchhoehe
                ziel = s + vorn * l - rechts * 0.1f - oben * 0.2f;
            }
            else
            {
                // Hieb im Bogen vor der Brust, der zweite zurueck
                float q = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.6f, p));
                float von = 65f, bis = -55f;
                if (_combo == 1) { von = -55f; bis = 60f; }
                float winkel = Mathf.Lerp(von, bis, q);
                Vector3 mitte = s - rechts * 0.18f;
                ziel = mitte + Quaternion.AngleAxis(winkel, oben) * vorn * (l * 0.88f)
                     + oben * Mathf.Lerp(0.12f, -0.18f, q);
            }

            _animator.SetIKPositionWeight(hand, _gewicht);
            _animator.SetIKPosition(hand, ziel);
            _animator.SetIKHintPositionWeight(ellbogen, _gewicht * 0.6f);
            _animator.SetIKHintPosition(ellbogen, s + rechts * (seite * 0.35f) - oben * 0.25f - vorn * 0.1f);
        }

        /// <summary>Der Oberkoerper dreht in den Schlag hinein.</summary>
        void LateUpdate()
        {
            if (_brust == null || _gewicht <= 0.001f || _daten == null) return;
            if (!_messer && Animiert) return;
            float dreh;
            if (!_messer) dreh = (_links ? 1f : -1f) * (_schwer ? 26f : 16f);
            else
            {
                float p = _start >= 0f ? Mathf.Clamp01((Time.time - _start) / _dauer) : 1f;
                float q = Mathf.InverseLerp(0.12f, 0.6f, p);
                dreh = _combo == 1 ? Mathf.Lerp(-18f, 20f, q)
                     : _combo == 2 ? -12f
                     : Mathf.Lerp(18f, -22f, q);
            }
            _brust.rotation = Quaternion.AngleAxis(dreh * _gewicht, Vector3.up) * _brust.rotation;
        }
    }
}
