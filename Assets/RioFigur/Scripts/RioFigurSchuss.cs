using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Figur
{
    /// <summary>
    /// Das Schiessen selbst: Muendung finden, Strahl schicken, zeigen.
    ///
    /// Hitscan, nicht Projektil. Die Kugel fliegt nicht, sie trifft im
    /// selben Bild - ein Strahl sagt, was getroffen ist. Fuer eine
    /// Pistole auf Spielentfernung ist das richtig: eine echte Kugel
    /// braucht fuer dreissig Meter drei Hundertstelsekunden, und in der
    /// Zeit passiert im Spiel nichts.
    ///
    /// Gezielt wird aus der Kamera und nicht aus der Waffe. Das klingt
    /// verkehrt, ist aber genau das, was der Spieler erwartet: er zielt
    /// mit dem Fadenkreuz, und das Fadenkreuz sitzt in der Bildmitte.
    /// Ein Strahl aus der Muendung ginge woanders hin, weil die Waffe
    /// neben der Kamera liegt - man traefe dann nicht, wohin man zielt.
    /// Zu sehen ist der Schuss trotzdem von der Muendung aus.
    ///
    /// Seit dem Kampfsystem: Schaden ueber <see cref="RioKampfRegeln"/>
    /// mit Trefferzonen, Einzel-, Dauer- und Salvenfeuer, Schrot mit
    /// Abfall auf Distanz, Streuung, die im Dauerfeuer und Laufen waechst,
    /// Rueckstoss als Kamera-Ruck, Einschlag-Effekte, Ton und Haptik.
    /// Ein Schuss legt keinen Speicher an: Strahlen in ein festes Feld,
    /// Effekte und Toene aus Vorraeten. Die Werte setzt beim Waffenwechsel
    /// RioFigurWaffenwahl aus der Waffendatei.
    ///
    /// Ausnahme Scharfschuetzengewehr (RioWaffenDaten.ballistik): dort
    /// fliegt die Kugel wirklich, mit Kugelfall und eingeschossen auf
    /// RioWaffenDaten.einschiessen Meter (<see cref="RioGeschosse"/>).
    /// Getroffen wird erst beim Einschlag; trifft die vorab gerechnete
    /// Bahn einen Kopf oder toedlich, fliegt die Kugel-Kamera mit.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioFigurSchuss : MonoBehaviour, IRioSchuetze
    {
        [Header("Waffe")]
        [Tooltip("Reichweite in Metern. Darueber hinaus trifft nichts mehr.")]
        public float reichweite = 120f;

        [Tooltip("Kuerzester Abstand zwischen zwei Schuessen, in Sekunden.")]
        public float schussabstand = 0.17f;

        [Tooltip("Streuung in Grad, im Anschlag.")]
        public float streuung = 0.6f;

        [Tooltip("Streuung aus der Huefte, als Vielfaches der obigen.")]
        public float streuungHuefte = 7f;

        [Header("Munition")]
        public int magazin = 12;

        [Tooltip("Wie lange das Nachladen dauert, in Sekunden.")]
        public float nachladedauer = 2.1f;

        [Header("Zeigen")]
        [Tooltip("Wie lange Muendungsfeuer und Leuchtspur zu sehen sind.")]
        public float blitzdauer = 0.045f;

        public Color feuerfarbe = new Color(1f, 0.82f, 0.35f, 1f);

        [Header("Schaden")]
        [Tooltip("Schaden je Treffer am Koerper (je Kugel bei Schrot).")]
        public float schaden = 25f;

        public RioFeuermodus feuermodus = RioFeuermodus.Einzel;

        [Tooltip("Schuss je Salve.")]
        public int salve = 3;

        [Tooltip("Kugeln je Schuss. Mehr als 1: Schrot.")]
        public int pellets = 1;

        [Tooltip("Ab hier (m) nimmt der Schaden ab. 0: kein Abfall.")]
        public float abfallAb;
        public float abfallBis;
        [Range(0f, 1f)] public float abfallRest = 1f;

        [Header("Streuung im Gebrauch")]
        [Tooltip("Grad je Schuss dazu.")]
        public float streuungZuwachs = 0.4f;
        public float streuungMax = 3f;
        [Tooltip("Grad dazu im Gehen.")]
        public float streuungLaufen = 1.2f;
        [Tooltip("So schnell baut sich der Zuwachs ab, Grad je Sekunde.")]
        public float streuungAbbau = 7f;

        [Header("Rueckstoss und Ton")]
        [Tooltip("x zur Seite (zufaellig), y nach oben, in Grad.")]
        public Vector2 rueckstoss = new Vector2(0.4f, 1.6f);
        public AudioClip ton;
        [Range(0f, 1f)] public float lautstaerke = 0.8f;
        [Tooltip("Groesse des Muendungsfeuers in Metern.")]
        public float blitzGroesse = 0.17f;
        [Tooltip("Eigenes Muendungsfeuer. Leer: das eingebaute Viereck.")]
        public GameObject muendungsfeuer;

        /// <summary>Alter Schalter: Dauerfeuer ja/nein.</summary>
        public bool automatisch
        {
            get { return feuermodus == RioFeuermodus.Auto; }
            set { feuermodus = value ? RioFeuermodus.Auto : RioFeuermodus.Einzel; }
        }

        [Tooltip("Die Waffendatei in der Hand. Daraus kommen Hitze, Leuchtspur, "
               + "Zweibein, Wackeln, Ballistik und Gefuehl; die Werte oben setzt "
               + "die Waffenwahl wie bisher einzeln.")]
        public RioWaffenDaten daten;

        [Tooltip("Muendung eines Modells, das nicht Teil der Figur ist. Leer: "
               + "die eingebaute Pistole, Muendung aus ihrem Gitter.")]
        public Transform muendungExtern;

        /// <summary>Was gerade im Magazin ist.</summary>
        public int Schuesse { get; private set; }

        /// <summary>
        /// Schuss in Reserve. -1 heisst unbegrenzt - so war es vor dem
        /// Waffenrad, und so bleibt es, solange niemand eine Zahl setzt.
        /// Nachladen nimmt aus der Reserve; ist sie leer, geht es nicht.
        /// </summary>
        public int Reserve { get; set; } = -1;

        /// <summary>
        /// Abzug und Nachladetaste sperren, etwa solange das Waffenrad
        /// offen ist - dort ist die Maus zum Waehlen da.
        /// </summary>
        public bool AbzugGesperrt { get; set; }

        /// <summary>Ob gerade nachgeladen wird.</summary>
        public bool Laedt { get { return Time.time < _ladenBis; } }

        /// <summary>Wann zuletzt etwas getroffen wurde - fuers Trefferzeichen.</summary>
        public float LetzterTreffer { get; private set; }

        /// <summary>Wohin der letzte Schuss ging. Nur zum Ansehen.</summary>
        public Vector3 LetztesZiel { get; private set; }

        /// <summary>Wie weit es gerade streut, in Grad - fuers Fadenkreuz.</summary>
        public float AktuelleStreuung
        {
            get
            {
                float basis = _waffe != null && _waffe.Zielt ? streuung : streuung * streuungHuefte;
                return (basis + _bluete + LaufStreuung()) * HaltungsFaktor(true) * ZweibeinFaktor;
            }
        }

        RioFigurHaltung _haltung;
        bool _haltungGesucht;

        /// <summary>
        /// Streuung (true) oder Rueckstoss (false) als Anteil, je nach
        /// Haltung: hocken weniger, liegen am wenigsten. Ohne
        /// RioFigurHaltung 1.
        /// </summary>
        public float HaltungsFaktor(bool streu)
        {
            if (!_haltungGesucht)
            {
                _haltung = GetComponentInParent<RioFigurHaltung>();
                _haltungGesucht = _haltung != null || Time.frameCount > 2;
            }
            if (_haltung == null) return 1f;
            return streu ? _haltung.Streuung : _haltung.Rueckstoss;
        }

        /// <summary>Wie weit das Nachladen ist, 0 bis 1.</summary>
        public float LadeAnteil =>
            Laedt ? 1f - (_ladenBis - Time.time) / Mathf.Max(0.01f, nachladedauer) : 0f;

        /// <summary>Nach jedem Schuss, fuer Anzeige und Figur.</summary>
        public event System.Action Geschossen;

        /// <summary>Hitze des Laufs, 0 bis 1 (nur Waffen mit Hitze).</summary>
        public float Hitze { get; private set; }

        /// <summary>Ueberhitzt: kurze Pause, in der nichts geht.</summary>
        public bool Ueberhitzt => Time.time < _ueberhitztBis;

        /// <summary>Zweibein steht (RioFigurZweibein): weniger Streuung und Rueckstoss.</summary>
        public bool ZweibeinAusgeklappt { get; set; }

        float ZweibeinFaktor => ZweibeinAusgeklappt && daten != null && daten.zweibein ? daten.zweibeinRuhe : 1f;

        RioFigurWaffe _waffe;
        RioFigurSprint _sprint;
        Animator _animator;
        Transform _hand;

        Transform _wurzel;

        // Die Muendung im System des Handknochens. Einmal aus dem
        // Gitter gerechnet, danach gilt sie in jeder Haltung.
        Vector3 _muendungLokal;
        bool _gemessen;

        float _naechsterSchuss;
        float _ladenBis = -99f;
        float _blitzBis = -99f;
        bool _nachgefuellt = true;

        GameObject _blitz;
        LineRenderer _spur;
        GameObject _eigenerBlitz, _eigenerBlitzVon;

        CharacterController _cc;
        float _bluete;
        float _letzterSchuss = -99f;
        int _salveRest;
        float _puffer = -99f;
        float _autoLadenAb = -1f;
        float _ueberhitztBis = -99f;
        int _bisSpur;

        // Gefuehl: Licht am Muendungsfeuer, Rauch nach Dauerfeuer, Nachlade-Takt
        Light _licht;
        int _serie;
        float _rauchBis = -99f, _rauchNaechster, _rauchStaerke;
        int _ladeSchritt = 3;

        // Ein Feld fuer alle Strahlen: RaycastAll legte bei jedem Schuss
        // ein neues an und sortierte mit einem Delegaten.
        readonly RaycastHit[] _treffer = new RaycastHit[24];

        void Awake()
        {
            _waffe = GetComponent<RioFigurWaffe>();
            _animator = GetComponent<Animator>();
            _wurzel = transform.root;
            _cc = GetComponentInParent<CharacterController>();
            Schuesse = magazin;
            LetzterTreffer = -99f;
            if (_animator != null)
                _hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        /// <summary>Wo die Muendung gerade steht und wohin sie zeigt.</summary>
        public bool Muendung(out Vector3 wo, out Vector3 richtung)
        {
            wo = Vector3.zero;
            richtung = Vector3.forward;
            if (muendungExtern != null)
            {
                wo = muendungExtern.position;
                richtung = _wurzel != null ? _wurzel.forward : muendungExtern.forward;
                return true;
            }
            if (_hand == null) return false;
            if (!_gemessen && !Messen()) return false;
            wo = _hand.TransformPoint(_muendungLokal);

            // Die Laufrichtung ist die Blickrichtung der Figur, nicht
            // irgendeine Achse des Gitters.
            //
            // Aus dem Gitter laesst sich die Muendung sauber ablesen -
            // sie ist die weiteste Ecke, ein Punkt, da gibt es nichts zu
            // deuten. Eine RICHTUNG daraus zu gewinnen geht nicht
            // zuverlaessig, und zwar aus einem Grund, den man erst beim
            // Messen sieht:
            //
            //   alle Ecken        Hauptachse 22 Grad verdreht
            //   Mitte -> Muendung       gut 30 Grad zu hoch
            //   vordere 60 %             7,7 Grad daneben
            //   vordere 45 %             0,5 Grad  (sieht gut aus...)
            //   vordere 35 %             9,4 Grad daneben
            //   vordere 25 %           107,1 Grad  (!)
            //
            // Unter einem Viertel bleibt nur noch die Muendungsflaeche
            // uebrig, und deren Hauptachse steht QUER zum Lauf. Der
            // Schaetzer kippt also um neunzig Grad, wenn man die
            // Schwelle ein wenig verschiebt. Die 0,5 Grad bei 45 Prozent
            // waeren auf dieses eine Gitter eingepasst, nicht gerechnet.
            //
            // Gebraucht wird die Richtung ohnehin nur, wenn keine
            // Hauptkamera da ist - sonst schiesst Feuern() den Strahl
            // die Kamera entlang. Und dann ist die Blickrichtung der
            // Figur die richtige Antwort: genau darauf ist die Waffe in
            // Blender eingepasst (figur_waffen.LAUF_RUHE), also zeigt
            // der Lauf in der Zielhaltung dorthin.
            richtung = _wurzel != null ? _wurzel.forward : _hand.forward;
            return true;
        }

        /// <summary>
        /// Sucht die Muendung im Gitter der Waffe.
        ///
        /// Keine eingetragenen Zahlen. Die Waffe haengt mit Gewicht eins
        /// an einem Knochen, also laesst sich aus der Bindelage und den
        /// Ecken ausrechnen, wo die Muendung im System der Hand liegt.
        /// Wer die Waffe austauscht, bekommt die neue Muendung umsonst.
        ///
        /// Die Muendung ist die Ecke, die am weitesten vom Handgelenk
        /// weg liegt. In Blender gemessen sind es 28,9 cm - die Meldung
        /// unten sagt, ob hier dasselbe herauskommt. Steht dort 0,0 cm,
        /// ist das Gitter nicht lesbar: dann fehlt der Haken in
        /// RioFigurImport.OnPreprocessModel.
        ///
        /// Gesucht wird nur die Muendung. Eine Laufrichtung laesst
        /// sich aus dem Gitter nicht zuverlaessig gewinnen - warum
        /// nicht, steht oben bei Muendung().
        /// </summary>
        bool Messen()
        {
            SkinnedMeshRenderer haut = null;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name != _waffe.waffenName) continue;
                haut = t.GetComponent<SkinnedMeshRenderer>();
                break;
            }
            if (haut == null || haut.sharedMesh == null) return false;

            var gitter = haut.sharedMesh;
            var gewichte = gitter.boneWeights;
            if (gewichte.Length == 0) return false;
            int k = gewichte[0].boneIndex0;
            if (k < 0 || k >= gitter.bindposes.Length) return false;

            var hin = gitter.bindposes[k];
            var roh = gitter.vertices;
            if (roh.Length < 8) return false;

            var ecken = new Vector3[roh.Length];
            var weiteste = Vector3.zero;
            float weit = -1f;
            for (int i = 0; i < roh.Length; i++)
            {
                var v = hin.MultiplyPoint3x4(roh[i]);
                ecken[i] = v;
                float d = v.sqrMagnitude;
                if (d > weit) { weit = d; weiteste = v; }
            }
            _muendungLokal = weiteste;

            _gemessen = true;

            Debug.Log("[Rio] Muendung gefunden: "
                    + (_muendungLokal.magnitude * 100f).ToString("F1")
                    + " cm vom Handgelenk. In Blender gemessen: 28,9.", this);
            return true;
        }

        void Update()
        {
            if (_blitz != null && _blitz.activeSelf && Time.time > _blitzBis)
                Verbergen();
            if (_eigenerBlitz != null && _eigenerBlitz.activeSelf && Time.time > _blitzBis)
                _eigenerBlitz.SetActive(false);
            if (_licht != null && _licht.enabled && Time.time > _blitzBis + 0.015f)
                _licht.enabled = false;
            Rauchen();

            // Der Zuwachs baut sich ab, sobald eine Weile nicht geschossen wird
            if (Time.time - _letzterSchuss > 0.12f)
                _bluete = Mathf.MoveTowards(_bluete, 0f, streuungAbbau * Time.deltaTime);

            // Hitze geht weg, sobald nicht geschossen wird
            if (Hitze > 0f && Time.time - _letzterSchuss > 0.15f)
                Hitze = Mathf.MoveTowards(Hitze, 0f,
                    (daten != null ? daten.hitzeAbbau : 0.25f) * Time.deltaTime);

            if (_waffe == null || !_waffe.Gezogen) { _salveRest = 0; return; }

            if (Laedt)
            {
                LadeKlaenge();
                return;
            }
            if (!_nachgefuellt)
            {
                int fehlt = magazin - Schuesse;
                if (Reserve >= 0)
                {
                    fehlt = Mathf.Min(fehlt, Reserve);
                    Reserve -= fehlt;
                }
                Schuesse += Mathf.Max(0, fehlt);
                _nachgefuellt = true;
            }

            if (AbzugGesperrt) { _salveRest = 0; _puffer = -99f; return; }

            // Leer geschossen: kurz danach von selbst nachladen
            if (_autoLadenAb > 0f && Time.time >= _autoLadenAb)
            {
                _autoLadenAb = -1f;
                if (Schuesse <= 0) Nachladen();
            }
            if (RioKampfEingabe.Nachladen) Nachladen();

            // Eine laufende Salve geht zu Ende, egal was der Finger macht
            if (_salveRest > 0)
            {
                if (Time.time >= _naechsterSchuss)
                {
                    if (Schiessen()) _salveRest--;
                    else _salveRest = 0;
                    if (_salveRest == 0)
                        _naechsterSchuss = Time.time + Mathf.Max(schussabstand * 3f, 0.25f);
                }
                return;
            }

            // Nicht aus dem Sprint schiessen (Bence, 12.12.): der Abzug
            // beendet den Sprint (RioFigurSprint), der Schuss kommt, sobald
            // der Oberkoerper aus der Sprinthaltung ist. Ein Druck bis
            // dahin geht nicht verloren.
            if (_sprint == null) _sprint = GetComponent<RioFigurSprint>();
            if (_sprint != null && _sprint.SchussWarten)
            {
                if (RioKampfEingabe.FeuerGedrueckt) _puffer = Time.time + 0.4f;
                return;
            }

            // Ein Druck kurz vor Ende der Pause geht nicht verloren
            if (RioKampfEingabe.FeuerGedrueckt) _puffer = Time.time + 0.15f;
            bool gedrueckt = Time.time <= _puffer;

            switch (feuermodus)
            {
                case RioFeuermodus.Auto:
                    if (RioKampfEingabe.Feuer || gedrueckt)
                        if (Schiessen()) _puffer = -99f;
                    break;
                case RioFeuermodus.Salve:
                    if (gedrueckt && Time.time >= _naechsterSchuss && Schiessen())
                    {
                        _puffer = -99f;
                        _salveRest = Mathf.Max(0, salve - 1);
                    }
                    break;
                default:
                    if (gedrueckt && Time.time >= _naechsterSchuss)
                    {
                        Schiessen();
                        _puffer = -99f;
                    }
                    break;
            }
        }

        float LaufStreuung()
        {
            if (_cc == null) return 0f;
            Vector3 v = _cc.velocity;
            v.y = 0f;
            return streuungLaufen * Mathf.Clamp(v.magnitude / 1.7f, 0f, 1.5f);
        }

        /// <summary>Magazin von aussen setzen, beim Waffenwechsel.</summary>
        public void MagazinSetzen(int schuesse)
        {
            Schuesse = Mathf.Clamp(schuesse, 0, magazin);
        }

        /// <summary>Laufendes Nachladen abbrechen, ohne aufzufuellen.</summary>
        public void NachladenAbbrechen()
        {
            _ladenBis = -99f;
            _nachgefuellt = true;
        }

        /// <summary>
        /// Haelt Muendungsfeuer und Leuchtspur an der Muendung.
        ///
        /// Noetig, weil RioFigurZielneigung den Oberkoerper erst in
        /// LateUpdate dreht. Der Schuss fiel in Update, also an der noch
        /// ungeneigten Hand: beim Zielen nach oben oder unten haengen
        /// Blitz und Spuranfang sonst zwanzig Zentimeter neben dem Lauf.
        /// Nur drei Bilder lang - aber genau in dem Moment, in dem man
        /// hinsieht.
        /// </summary>
        void LateUpdate()
        {
            bool eigen = _eigenerBlitz != null && _eigenerBlitz.activeSelf;
            if ((_blitz == null || !_blitz.activeSelf) && !eigen) return;

            Vector3 wo, egal;
            if (!Muendung(out wo, out egal)) return;

            if (eigen) _eigenerBlitz.transform.position = wo;
            if (_licht != null && _licht.enabled) _licht.transform.position = wo;
            if (_blitz == null || !_blitz.activeSelf) return;
            _blitz.transform.position = wo;
            if (_spur != null && _spur.enabled) _spur.SetPosition(0, wo);
        }

        /// <summary>Einen Schuss, wenn einer drin ist. Ob geschossen wurde.</summary>
        public bool Schiessen()
        {
            if (Time.time < _naechsterSchuss) return false;
            if (Ueberhitzt) return false;
            if (Schuesse <= 0)
            {
                if (Reserve == 0)
                {
                    _naechsterSchuss = Time.time + 0.3f;
                    var mittel = RioKampfMittel.Da;
                    if (mittel != null) RioKlang.Spielen(mittel.leer, transform.position + Vector3.up, 0.6f);
                }
                else Nachladen();
                return false;
            }

            _naechsterSchuss = Time.time + schussabstand;
            Schuesse--;
            if (_animator != null) _animator.SetTrigger("Schiessen");

            var kamera = Camera.main;
            Vector3 von, vorn;
            Quaternion blick;
            if (kamera != null)
            {
                von = kamera.transform.position;
                vorn = kamera.transform.forward;
                blick = kamera.transform.rotation;

                // Der Strahl beginnt auf Hoehe der Figur, nicht an der
                // Kamera. Sonst traefe er, was zwischen Kamera und Figur
                // steht - einen Dummy hinter dem eigenen Ruecken.
                float vor = Vector3.Dot(_wurzel.position + Vector3.up * 1.4f - von, vorn);
                if (vor > 0f) von += vorn * vor;
            }
            else if (Muendung(out von, out vorn))
            {
                blick = Quaternion.LookRotation(vorn);
            }
            else return false;

            float weite = AktuelleStreuung;
            Vector3 ziel = von + vorn * reichweite;
            bool jemand = false;
            int kugeln = Mathf.Max(1, pellets);
            bool fliegt = daten != null && daten.ballistik;
            bool spur = SpurJetzt();
            // Eingeschossen: der Lauf zeigt so viel hoeher, dass die fallende
            // Kugel auf daten.einschiessen Meter wieder die Visierlinie kreuzt
            float hoch = fliegt
                ? RioGeschosse.Einschiessen(daten.muendungsTempo, daten.fallFaktor, daten.einschiessen) : 0f;
            for (int k = 0; k < kugeln; k++)
            {
                // Gleichmaessig im Kreis, nicht im Quadrat
                Vector2 kreis = Random.insideUnitCircle * weite;
                Vector3 richtung = blick * (Quaternion.Euler(-kreis.y - hoch, kreis.x, 0f) * Vector3.forward);

                if (fliegt)
                {
                    // Kein Strahl: die Kugel fliegt, getroffen wird beim Einschlag
                    int nummer = RioGeschosse.Abfeuern(this, von, richtung, daten.muendungsTempo,
                                                       daten.fallFaktor, reichweite, spur);
                    if (k == 0) KugelKamera(nummer, von, richtung);
                    continue;
                }

                Vector3 ende = von + richtung * reichweite;
                if (Strahl(von, richtung, out var hit))
                {
                    ende = hit.point;
                    LetzterTreffer = Time.time;
                    jemand |= Treffen(hit, richtung, hit.distance);
                }
                if (k == 0) ziel = ende;
            }
            LetztesZiel = ziel;

            _bluete = Mathf.Min(_bluete + streuungZuwachs, streuungMax);
            // Serie zaehlen: nach Dauerfeuer raucht der Lauf
            _serie = Time.time - _letzterSchuss < schussabstand * 2.5f + 0.1f ? _serie + 1 : 1;
            _letzterSchuss = Time.time;

            // Hitze: bei 1 ueberhitzt der Lauf und braucht eine Pause
            if (daten != null && daten.hitzeJeSchuss > 0f)
            {
                Hitze = Mathf.Min(1f, Hitze + daten.hitzeJeSchuss);
                if (Hitze >= 1f)
                {
                    _ueberhitztBis = Time.time + daten.ueberhitztPause;
                    _salveRest = 0;
                    var mittel = RioKampfMittel.Da;
                    if (mittel != null) RioKlang.Spielen(mittel.zischen, transform.position + Vector3.up * 1.2f, 0.8f);
                    RioHaptik.Stoss(120, 90);
                }
            }
            if (Schuesse <= 0 && Reserve != 0) _autoLadenAb = Time.time + 0.25f;

            // Rueckstoss: im Anschlag etwas weniger, weil die Waffe an der Schulter liegt;
            // hockend und liegend weniger (RioHaltungsWerte)
            float ruhig = (_waffe != null && _waffe.Zielt ? 0.75f : 1f) * HaltungsFaktor(false) * ZweibeinFaktor;
            Rio.Player.ThirdPersonCamera.Rueckstoss(rueckstoss.y * ruhig,
                                                   Random.Range(-1f, 1f) * rueckstoss.x * ruhig);

            Zeigen(ziel, spur && !fliegt);
            Vector3 mund;
            if (!Muendung(out mund, out _)) mund = transform.position + Vector3.up * 1.4f;
            // Geschichteter Schuss (Knall, Koerper, Hall) aus dem Klang-Set; sonst der einfache Ton
            if (!RioWaffenAudio.Schuss(daten != null ? daten.klang : null, mund, lautstaerke))
                RioKlang.Spielen(ton, mund, lautstaerke);
            HuelseAuswerfen();
            // Schwere Einzelschuesse (Scharfschuetze, Schrot) qualmen kurz
            if (daten != null && daten.schuetteln >= 0.3f)
            {
                _rauchBis = Mathf.Max(_rauchBis, Time.time + 0.45f);
                _rauchStaerke = Mathf.Max(_rauchStaerke, 0.5f);
            }
            if (daten != null)
            {
                // Gefuehl je Waffe: Schuetteln, Sichtfeld-Stoss, Vibration
                Rio.Player.ThirdPersonCamera.Schuetteln(daten.schuetteln * ruhig);
                Rio.Player.ThirdPersonCamera.FovStoss(daten.fovStoss * ruhig);
                RioHaptik.Stoss(daten.haptikMs, daten.haptikStaerke);
            }
            else RioHaptik.Kurz(schaden * kugeln >= 60f ? 22 : 10);
            Geschossen?.Invoke();
            return true;
        }

        /// <summary>Naechster Treffer entlang des Strahls, ohne die eigene Figur.</summary>
        bool Strahl(Vector3 von, Vector3 richtung, out RaycastHit naechster)
        {
            naechster = default;
            int n = Physics.RaycastNonAlloc(von, richtung, _treffer, reichweite, ~0,
                                            QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool da = false;
            for (int i = 0; i < n; i++)
            {
                // Durch die eigene Schulter schiesst niemand.
                if (_treffer[i].collider.transform.IsChildOf(_wurzel)) continue;
                if (_treffer[i].distance < best)
                {
                    best = _treffer[i].distance;
                    naechster = _treffer[i];
                    da = true;
                }
            }
            return da;
        }

        /// <summary>Schadensabfall auf Distanz, als Anteil.</summary>
        float Abfall(float weg) =>
            abfallAb > 0f && abfallBis > abfallAb
                ? Mathf.Lerp(1f, abfallRest, Mathf.InverseLerp(abfallAb, abfallBis, weg)) : 1f;

        /// <summary>
        /// Schaden austeilen und Einschlag zeigen. Ob jemand getroffen wurde.
        /// weg: geflogene Strecke, fuer den Abfall.
        /// </summary>
        bool Treffen(in RaycastHit hit, Vector3 richtung, float weg)
        {
            float faktor = Abfall(weg);

            if (RioKampfRegeln.Finden(hit.collider, out var ziel, out _))
            {
                if (ziel.Lebt)
                {
                    var t = new RioTreffer
                    {
                        schaden = schaden * faktor,
                        art = RioTrefferArt.Schuss,
                        punkt = hit.point,
                        normale = hit.normal,
                        richtung = richtung,
                        taumeln = 0.12f,
                        quelle = _wurzel.gameObject,
                    };
                    RioKampfRegeln.Austeilen(hit.collider, ref t);
                }
                RioTrefferEffekte.Koerper(hit.point, hit.normal, Mathf.Clamp(schaden * faktor / 40f, 0.6f, 1.6f));
                return true;
            }
            // Loecher nur in Festem; was sich bewegt, nimmt sie nicht mit.
            // Effekt je Material (Stein, Metall, Holz, Erde, Glas)
            RioTrefferEffekte.Einschlag(hit.point, hit.normal, hit.rigidbody == null,
                                        RioOberflaeche.Von(hit.collider));
            return false;
        }

        // ------------------------------------------------ fliegende Kugeln

        Transform IRioSchuetze.Wurzel => this != null ? _wurzel : null;

        void IRioSchuetze.Eingeschlagen(in RaycastHit hit, Vector3 richtung, float weg)
        {
            if (this == null) return;   // Figur weg, Kugel war noch unterwegs
            LetzterTreffer = Time.time;
            Treffen(in hit, richtung, weg);
        }

        /// <summary>
        /// Rechnet die Bahn vorab: Kopfschuss oder Kill auf Distanz? Dann
        /// fliegt die Kugel-Kamera mit (wenn sie darf).
        /// </summary>
        void KugelKamera(int nummer, Vector3 von, Vector3 richtung)
        {
            if (nummer <= 0 || daten.kugelKameraAb <= 0f || !RioKugelKamera.Moeglich) return;
            if (!RioGeschosse.Bahn(von, richtung, daten.muendungsTempo, daten.fallFaktor, reichweite,
                                   _wurzel, out var hit, out float weg)) return;
            if (weg < daten.kugelKameraAb) return;
            if (!RioKampfRegeln.Finden(hit.collider, out var ziel, out var zone) || !ziel.Lebt) return;
            bool kopf = zone == RioZone.Kopf;
            bool kill = ziel is RioLeben l && schaden * Abfall(weg) * RioKampfRegeln.Faktor(zone) >= l.Leben;
            if (kopf || kill) RioKugelKamera.Versuchen(nummer, weg / Mathf.Max(1f, daten.muendungsTempo));
        }

        /// <summary>Nachladen anstossen.</summary>
        public void Nachladen()
        {
            if (Laedt || Schuesse >= magazin || Reserve == 0) return;
            _ladenBis = Time.time + nachladedauer;
            _nachgefuellt = false;
            _salveRest = 0;
            _ladeSchritt = 0;
            if (_animator != null) _animator.SetTrigger("Nachladen");
            // Die Klaenge kommen im Takt (LadeKlaenge); fehlen sie, der alte Ton
            var mittel = RioKampfMittel.Da;
            if (mittel != null && mittel.magazinRaus == null)
                RioKlang.Spielen(mittel.nachladen, transform.position + Vector3.up * 1.2f, 0.7f);
        }

        /// <summary>
        /// Magazin raus, Magazin rein, Verschluss - zu den Anteilen der
        /// Nachladezeit aus RioWaffenDaten.ladeTakt, passend zur Animation.
        /// </summary>
        void LadeKlaenge()
        {
            if (_ladeSchritt > 2) return;
            var m = RioKampfMittel.Da;
            if (m == null || m.magazinRaus == null) { _ladeSchritt = 3; return; }
            Vector3 takt = daten != null ? daten.ladeTakt : new Vector3(0.25f, 0.55f, 0.78f);
            if (LadeAnteil < takt[_ladeSchritt]) return;
            var ton = _ladeSchritt == 0 ? m.magazinRaus : _ladeSchritt == 1 ? m.magazinRein : m.verschluss;
            RioKlang.Spielen(ton, transform.position + Vector3.up * 1.2f, 0.6f);
            _ladeSchritt++;
        }

        /// <summary>Rauch an der Muendung: nach einer Serie, beim Ueberhitzen, nach schweren Schuessen.</summary>
        void Rauchen()
        {
            float pause = Mathf.Max(0.15f, schussabstand * 2.5f);
            if (_serie > 0 && Time.time - _letzterSchuss > pause)
            {
                float viel = Mathf.Max(Hitze, _serie / 25f);
                if (_serie >= 6 || Hitze > 0.35f)
                {
                    _rauchBis = Mathf.Max(_rauchBis, Time.time + Mathf.Lerp(0.8f, 2.2f, Mathf.Clamp01(viel)));
                    _rauchStaerke = Mathf.Clamp01(viel);
                }
                _serie = 0;
            }
            if (Ueberhitzt)
            {
                _rauchBis = Mathf.Max(_rauchBis, Time.time + 0.4f);
                _rauchStaerke = 1f;
            }
            if (Time.time >= _rauchBis)
            {
                _rauchStaerke = 0f;
                return;
            }
            if (Time.time < _rauchNaechster) return;
            _rauchNaechster = Time.time + 0.07f;
            if (Muendung(out var wo, out var vorn)) RioTrefferEffekte.Rauch(wo, vorn, _rauchStaerke);
        }

        /// <summary>Huelse aus dem Auswurf, rechts an der Waffe, zur Seite und nach oben.</summary>
        void HuelseAuswerfen()
        {
            if (daten == null || !daten.huelsen) return;
            if (!Muendung(out var mund, out var vorn)) return;
            var k = daten.klasse;
            bool schrot = k == RioWaffenKlasse.Schrotflinte;
            bool lang = k == RioWaffenKlasse.Scharfschuetze || k == RioWaffenKlasse.Schwer || k == RioWaffenKlasse.Gewehr;
            float laenge = schrot ? 0.065f : (lang ? 0.05f : 0.022f);
            float zurueck = k == RioWaffenKlasse.Pistole ? 0.1f : (k == RioWaffenKlasse.SMG ? 0.2f : 0.34f);
            Vector3 rechts = _wurzel.right;
            Vector3 wo = mund - vorn * zurueck + Vector3.up * 0.03f;
            Vector3 tempo = rechts * Random.Range(1.6f, 2.4f) + Vector3.up * Random.Range(1.2f, 2f)
                          - vorn * Random.Range(0.1f, 0.5f);
            if (_cc != null) tempo += _cc.velocity;
            RioHuelsen.Auswerfen(wo, tempo, laenge, schrot, _wurzel);
        }

        // ------------------------------------------------------ zeigen
        /// <summary>Leuchtspur nur jede n-te Kugel (MG: 3 bis 5). Zaehlt mit.</summary>
        bool SpurJetzt()
        {
            if (--_bisSpur > 0) return false;
            var alle = daten != null ? daten.leuchtspurAlle : new Vector2Int(1, 1);
            _bisSpur = Random.Range(Mathf.Max(1, alle.x), Mathf.Max(1, alle.y) + 1);
            return true;
        }

        void Zeigen(Vector3 ziel, bool mitSpur)
        {
            Vector3 wo, egal;
            if (!Muendung(out wo, out egal)) return;

            if (_spur == null) SpurBauen();
            if (mitSpur)
            {
                _spur.SetPosition(0, wo);
                _spur.SetPosition(1, ziel);
                _spur.enabled = true;
            }
            else _spur.enabled = false;

            _blitzBis = Time.time + blitzdauer;
            Aufblitzen(wo);
            if (muendungsfeuer != null)
            {
                // Eigenes Muendungsfeuer der Waffe: einmal anlegen, dann nur zeigen
                if (_eigenerBlitzVon != muendungsfeuer)
                {
                    if (_eigenerBlitz != null) Destroy(_eigenerBlitz);
                    _eigenerBlitz = Instantiate(muendungsfeuer);
                    _eigenerBlitzVon = muendungsfeuer;
                }
                _eigenerBlitz.transform.SetPositionAndRotation(wo, Quaternion.LookRotation(ziel - wo));
                _eigenerBlitz.SetActive(false);
                _eigenerBlitz.SetActive(true);
                return;
            }

            if (_blitz == null) BlitzBauen();
            _blitz.SetActive(true);
            _blitz.transform.position = wo;
            _blitz.transform.localScale = new Vector3(blitzGroesse, blitzGroesse, 1f);

            // Zur Kamera gedreht, nicht in Schussrichtung. Ein Blitz,
            // der entlang des Laufs steht, ist von der Seite ein
            // Strich und von hinten gar nichts - und von hinten sieht
            // man ihn im Spiel die meiste Zeit.
            var kamera = Camera.main;
            if (kamera != null)
            {
                var weg = wo - kamera.transform.position;
                if (weg.sqrMagnitude > 1e-6f)
                    _blitz.transform.rotation =
                        Quaternion.LookRotation(weg)
                        * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            }
            _blitzBis = Time.time + blitzdauer;
        }

        /// <summary>
        /// Licht am Muendungsfeuer: ein Punktlicht, das fuer die Dauer des
        /// Blitzes die Umgebung anstrahlt. Eins je Figur, nicht je Schuss;
        /// auf Effektstufe Niedrig keins.
        /// </summary>
        void Aufblitzen(Vector3 wo)
        {
            if (RioGefuehlWerte.Stufe == RioEffektStufe.Niedrig) return;
            if (_licht == null)
            {
                var go = new GameObject("RioMuendungslicht");
                go.transform.SetParent(transform, false);
                _licht = go.AddComponent<Light>();
                _licht.type = LightType.Point;
                _licht.shadows = LightShadows.None;
                _licht.color = feuerfarbe;
                _licht.enabled = false;
            }
            float gross = Mathf.Clamp(blitzGroesse / 0.17f, 0.7f, 2.2f);
            _licht.range = 5f + 2.5f * gross;
            _licht.intensity = Random.Range(2.2f, 3.2f) * gross;
            _licht.transform.position = wo;
            _licht.enabled = true;
        }

        void Verbergen()
        {
            if (_blitz != null) _blitz.SetActive(false);
            if (_spur != null) _spur.enabled = false;
        }

        Material Leuchtend()
        {
            // URP zuerst, dann was da ist - sonst steht statt des
            // Muendungsfeuers ein magentafarbener Klotz in der Hand.
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", feuerfarbe);
            m.color = feuerfarbe;
            return m;
        }

        void BlitzBauen()
        {
            _blitz = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _blitz.name = "RioMuendungsfeuer";
            Destroy(_blitz.GetComponent<Collider>());
            _blitz.transform.localScale = new Vector3(0.17f, 0.17f, 1f);
            var r = _blitz.GetComponent<MeshRenderer>();
            r.sharedMaterial = Leuchtend();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _blitz.SetActive(false);
        }

        void SpurBauen()
        {
            var go = new GameObject("RioLeuchtspur");
            go.transform.SetParent(transform, false);
            _spur = go.AddComponent<LineRenderer>();
            _spur.useWorldSpace = true;
            _spur.positionCount = 2;
            _spur.startWidth = 0.022f;
            _spur.endWidth = 0.004f;
            _spur.sharedMaterial = Leuchtend();
            _spur.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _spur.receiveShadows = false;
            _spur.enabled = false;
        }

    }
}
