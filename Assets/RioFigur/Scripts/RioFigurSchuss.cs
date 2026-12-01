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

        /// <summary>Was gerade im Magazin ist.</summary>
        public int Schuesse { get; private set; }

        /// <summary>Ob gerade nachgeladen wird.</summary>
        public bool Laedt { get { return Time.time < _ladenBis; } }

        /// <summary>Wann zuletzt etwas getroffen wurde - fuers Trefferzeichen.</summary>
        public float LetzterTreffer { get; private set; }

        /// <summary>Wohin der letzte Schuss ging. Nur zum Ansehen.</summary>
        public Vector3 LetztesZiel { get; private set; }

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

        void Awake()
        {
            _waffe = GetComponent<RioFigurWaffe>();
            _animator = GetComponent<Animator>();
            _wurzel = transform.root;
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

            if (_waffe == null || !_waffe.Gezogen) return;

            if (Laedt) return;
            if (!_nachgefuellt) { Schuesse = magazin; _nachgefuellt = true; }

            if (NachladenGedrueckt()) Nachladen();
            if (AbzugGedrueckt()) Schiessen();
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
            if (_blitz == null || !_blitz.activeSelf) return;

            Vector3 wo, egal;
            if (!Muendung(out wo, out egal)) return;

            _blitz.transform.position = wo;
            if (_spur != null && _spur.enabled) _spur.SetPosition(0, wo);
        }

        /// <summary>Einen Schuss, wenn einer drin ist.</summary>
        public void Schiessen()
        {
            if (Time.time < _naechsterSchuss) return;
            if (Schuesse <= 0) { Nachladen(); return; }

            _naechsterSchuss = Time.time + schussabstand;
            Schuesse--;
            if (_animator != null) _animator.SetTrigger("Schiessen");

            var kamera = Camera.main;
            Vector3 von, richtung;
            if (kamera != null)
            {
                von = kamera.transform.position;
                richtung = kamera.transform.forward;
            }
            else if (!Muendung(out von, out richtung))
            {
                return;
            }

            float weite = _waffe.Zielt ? streuung : streuung * streuungHuefte;
            richtung = Quaternion.Euler(Random.Range(-weite, weite),
                                        Random.Range(-weite, weite), 0f) * richtung;

            Vector3 ziel = von + richtung * reichweite;
            var treffer = Physics.RaycastAll(von, richtung, reichweite, ~0,
                                             QueryTriggerInteraction.Ignore);
            System.Array.Sort(treffer,
                              delegate (RaycastHit a, RaycastHit b)
                              { return a.distance.CompareTo(b.distance); });
            for (int i = 0; i < treffer.Length; i++)
            {
                // Durch die eigene Schulter schiesst niemand.
                if (treffer[i].collider.transform.IsChildOf(_wurzel)) continue;
                ziel = treffer[i].point;
                LetzterTreffer = Time.time;
                break;
            }
            LetztesZiel = ziel;

            Zeigen(ziel);
        }

        /// <summary>Nachladen anstossen.</summary>
        public void Nachladen()
        {
            if (Laedt || Schuesse >= magazin) return;
            _ladenBis = Time.time + nachladedauer;
            _nachgefuellt = false;
            if (_animator != null) _animator.SetTrigger("Nachladen");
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

            if (_blitz == null) BlitzBauen();
            _blitz.SetActive(true);
            _blitz.transform.position = wo;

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

        // ------------------------------------------------------ Tasten
        static bool AbzugGedrueckt()
        {
            // Nicht schiessen, solange der Zeiger frei ist: der erste
            // Klick ins Fenster faengt ihn wieder ein und soll nicht
            // zugleich einen Schuss ausloesen.
            if (Cursor.lockState != CursorLockMode.Locked) return false;
#if ENABLE_INPUT_SYSTEM
            var maus = UnityEngine.InputSystem.Mouse.current;
            return maus != null && maus.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        static bool NachladenGedrueckt()
        {
#if ENABLE_INPUT_SYSTEM
            var t = UnityEngine.InputSystem.Keyboard.current;
            return t != null && t.rKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }
    }
}
