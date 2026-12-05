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
    /// </summary>
    [DisallowMultipleComponent]
    public class RioFigurSchuss : MonoBehaviour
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
                return basis + _bluete + LaufStreuung();
            }
        }

        /// <summary>Wie weit das Nachladen ist, 0 bis 1.</summary>
        public float LadeAnteil =>
            Laedt ? 1f - (_ladenBis - Time.time) / Mathf.Max(0.01f, nachladedauer) : 0f;

        /// <summary>Nach jedem Schuss, fuer Anzeige und Figur.</summary>
        public event System.Action Geschossen;

        RioFigurWaffe _waffe;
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

            // Der Zuwachs baut sich ab, sobald eine Weile nicht geschossen wird
            if (Time.time - _letzterSchuss > 0.12f)
                _bluete = Mathf.MoveTowards(_bluete, 0f, streuungAbbau * Time.deltaTime);

            if (_waffe == null || !_waffe.Gezogen) { _salveRest = 0; return; }

            if (Laedt) return;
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
            if (_blitz == null || !_blitz.activeSelf) return;
            _blitz.transform.position = wo;
            if (_spur != null && _spur.enabled) _spur.SetPosition(0, wo);
        }

        /// <summary>Einen Schuss, wenn einer drin ist. Ob geschossen wurde.</summary>
        public bool Schiessen()
        {
            if (Time.time < _naechsterSchuss) return false;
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
            for (int k = 0; k < kugeln; k++)
            {
                // Gleichmaessig im Kreis, nicht im Quadrat
                Vector2 kreis = Random.insideUnitCircle * weite;
                Vector3 richtung = blick * (Quaternion.Euler(-kreis.y, kreis.x, 0f) * Vector3.forward);

                Vector3 ende = von + richtung * reichweite;
                if (Strahl(von, richtung, out var hit))
                {
                    ende = hit.point;
                    LetzterTreffer = Time.time;
                    jemand |= Treffen(hit, richtung);
                }
                if (k == 0) ziel = ende;
            }
            LetztesZiel = ziel;

            _bluete = Mathf.Min(_bluete + streuungZuwachs, streuungMax);
            _letzterSchuss = Time.time;
            if (Schuesse <= 0 && Reserve != 0) _autoLadenAb = Time.time + 0.25f;

            // Rueckstoss: im Anschlag etwas weniger, weil die Waffe an der Schulter liegt
            float ruhig = _waffe != null && _waffe.Zielt ? 0.75f : 1f;
            Rio.Player.ThirdPersonCamera.Rueckstoss(rueckstoss.y * ruhig,
                                                   Random.Range(-1f, 1f) * rueckstoss.x * ruhig);

            Zeigen(ziel);
            Vector3 mund;
            if (!Muendung(out mund, out _)) mund = transform.position + Vector3.up * 1.4f;
            RioKlang.Spielen(ton, mund, lautstaerke);
            RioHaptik.Kurz(schaden * kugeln >= 60f ? 22 : 10);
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

        /// <summary>Schaden austeilen und Einschlag zeigen. Ob jemand getroffen wurde.</summary>
        bool Treffen(in RaycastHit hit, Vector3 richtung)
        {
            float faktor = 1f;
            if (abfallAb > 0f && abfallBis > abfallAb)
                faktor = Mathf.Lerp(1f, abfallRest, Mathf.InverseLerp(abfallAb, abfallBis, hit.distance));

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
                RioTrefferEffekte.Koerper(hit.point, hit.normal, 0.8f);
                return true;
            }
            // Loecher nur in Festem; was sich bewegt, nimmt sie nicht mit
            RioTrefferEffekte.Einschlag(hit.point, hit.normal, hit.rigidbody == null);
            return false;
        }

        /// <summary>Nachladen anstossen.</summary>
        public void Nachladen()
        {
            if (Laedt || Schuesse >= magazin || Reserve == 0) return;
            _ladenBis = Time.time + nachladedauer;
            _nachgefuellt = false;
            _salveRest = 0;
            if (_animator != null) _animator.SetTrigger("Nachladen");
            var mittel = RioKampfMittel.Da;
            if (mittel != null) RioKlang.Spielen(mittel.nachladen, transform.position + Vector3.up * 1.2f, 0.7f);
        }

        // ------------------------------------------------------ zeigen
        void Zeigen(Vector3 ziel)
        {
            Vector3 wo, egal;
            if (!Muendung(out wo, out egal)) return;

            if (_spur == null) SpurBauen();
            _spur.SetPosition(0, wo);
            _spur.SetPosition(1, ziel);
            _spur.enabled = true;

            _blitzBis = Time.time + blitzdauer;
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
