using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Rio.Figur
{
    /// <summary>
    /// Waffe ziehen, zielen, nachladen.
    ///
    /// Die Waffe haengt als eigenes Gitter am rechten Handknochen - genau
    /// wie Frisur und Bart am Kopf. Sie wird nicht gehaeutet, sie verformt
    /// sich ja nicht. Umschalten heisst deshalb: ein- und ausblenden.
    ///
    /// Die Haltungen laufen auf einer eigenen Animator-Ebene, die nur den
    /// Oberkoerper betrifft. Das ist der Grund, warum man mit gezogener
    /// Waffe gehen und sprinten kann: die Beine kommen weiter aus der
    /// Grundebene, der Oberkoerper aus dieser.
    ///
    /// Tasten: G ziehen und wegstecken, rechte Maustaste zielen.
    /// Abzug und Nachladen stehen in RioFigurSchuss.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioFigurWaffe : MonoBehaviour
    {
        [Header("Teile")]
        [Tooltip("Namensanfang der Waffenobjekte am Handknochen. Das Magazin " +
                 "heisst genauso und einen Zusatz laenger, deshalb reicht der Anfang.")]
        public string waffenName = "Waffe_Pistole";

        [Header("Ebene")]
        [Tooltip("Name der Animator-Ebene fuer den Oberkoerper.")]
        public string ebeneName = "Waffe";

        [Tooltip("Name der Animator-Ebene fuer den linken Arm. Sie liegt "
               + "nur an, wenn beide Haende an der Waffe sind.")]
        public string ebeneLinksName = "WaffeLinks";

        [Tooltip("Wie schnell die Ebene ein- und ausblendet, in Anteilen je Sekunde.")]
        public float ebeneTempo = 7f;

        public Animator animator;

        /// <summary>Ob die Waffe in der Hand ist.</summary>
        public bool Gezogen { get; private set; }

        /// <summary>Ob gerade im Anschlag.</summary>
        public bool Zielt { get; private set; }

        /// <summary>
        /// Zielen von aussen, zusaetzlich zur Maus.
        ///
        /// Das braucht das Spiel auf dem Telefon: dort gibt es keine
        /// rechte Maustaste, sondern einen Knopf auf dem Schirm, der
        /// diesen Schalter umlegt. Am Rechner bleibt die Maus daneben
        /// gueltig - beides wird verodert, damit sich die Eingaben nicht
        /// gegenseitig ausknipsen.
        /// </summary>
        public bool ZielenExtern { get; set; }

        /// <summary>
        /// Kein Anschlag, solange das gesetzt ist - etwa beim offenen
        /// Waffenrad, wo Q zum Blaettern dient und sonst die Waffe hoebe.
        /// Wer es setzt, nimmt es auch wieder zurueck.
        /// </summary>
        public bool ZielenGesperrt { get; set; }

        /// <summary>
        /// Ob mit dem Ziehen die eingebaute Pistole der Figur erscheint.
        ///
        /// Das Waffenrad legt andere Waffen als eigenes Modell in die Hand
        /// (RioFigurWaffenwahl). Haltung und Ebenen bleiben dieselben, nur
        /// die Pistole muss dann unsichtbar bleiben. Ohne Waffenrad steht
        /// das immer auf true, und alles ist wie vorher.
        /// </summary>
        public bool EigeneTeileZeigen
        {
            get { return _eigeneTeile; }
            set { _eigeneTeile = value; Zeigen(Gezogen); }
        }

        /// <summary>Gezogen oder weggesteckt, egal ob per Taste oder von aussen.</summary>
        public event System.Action<bool> GezogenGeaendert;

        /// <summary>
        /// Faktor auf beide Waffenebenen. Im Liegen 0: die Haltungen der
        /// Ebenen sind fuer einen aufrechten Oberkoerper gerechnet, die
        /// Liege-Clips halten die Waffe selbst. Setzt RioFigurHaltung.
        /// </summary>
        public float EbenenFaktor { get; set; } = 1f;

        bool _eigeneTeile = true;

        const string ParamZielen = "Zielen";

        int _ebene = -1;
        int _ebeneLinks = -1;
        float _gewicht;
        float _gewichtLinks;

        static readonly int Halten = Animator.StringToHash("Halten");
        static readonly int Sprinten = Animator.StringToHash("Sprinten");
        readonly System.Collections.Generic.List<GameObject> _teile =
            new System.Collections.Generic.List<GameObject>();

        void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            // Sprint mit Waffe: Oberkoerper im Takt der Beine (RioFigurSprint)
            if (GetComponent<RioFigurSprint>() == null) gameObject.AddComponent<RioFigurSprint>();
            Sammeln();
            Zeigen(false);
        }

        void Sammeln()
        {
            _teile.Clear();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(waffenName))
                {
                    _teile.Add(t.gameObject);
                    var haut = t.GetComponent<SkinnedMeshRenderer>();
                    if (haut != null) HuelleAnDenKnochen(haut);
                }

            if (_teile.Count == 0)
                Debug.LogWarning($"[Rio] Keine Teile mit '{waffenName}' an {name}. " +
                                 "Ist die Waffe im Blender-Generator eingehaengt?", this);

            if (animator != null)
            {
                EbenenSuchen();

                if (_ebene < 0)
                    Debug.LogWarning($"[Rio] Keine Animator-Ebene '{ebeneName}'. " +
                                     "Erst Tools/Rio/Figur-Controller bauen.", this);
            }
        }

        /// <summary>
        /// Sucht die beiden Waffenebenen im Animator.
        ///
        /// Wird nicht nur einmal in Awake gerufen, sondern so lange
        /// wiederholt, bis beide da sind. Der Grund ist unangenehm
        /// konkret: wer den Controller neu baut und gleich danach den
        /// Play Mode startet, erwischt den Animator mit der alten
        /// Ebenenliste. Die erste Ebene wurde dann gefunden, die neue
        /// zweite nicht - und weil die Suche nur einmal lief, blieb der
        /// linke Arm fuer den Rest des Spiels auf Gewicht null haengen.
        /// Eine Handvoll Zeichenkettenvergleiche je Bild, aber nur so
        /// lange etwas fehlt.
        /// </summary>
        void EbenenSuchen()
        {
            if (animator == null) return;

            _ebene = -1;
            _ebeneLinks = -1;
            for (int i = 0; i < animator.layerCount; i++)
            {
                string n = animator.GetLayerName(i);
                if (n == ebeneName) _ebene = i;
                else if (n == ebeneLinksName) _ebeneLinks = i;
            }
        }

        void Update()
        {
            if (_ebene < 0 || _ebeneLinks < 0) EbenenSuchen();

            if (ZiehenGedrueckt()) Ziehen(!Gezogen);

            Zielt = Gezogen && !ZielenGesperrt && (ZielenGehalten() || ZielenExtern);

            // Das Nachladen loest RioFigurSchuss aus, nicht dieses
            // Skript: dort steht, wie viel im Magazin ist, und ein
            // Nachladen ohne Munitionsstand waere nur eine Animation.
            if (animator != null)
                animator.SetBool(ParamZielen, Zielt);

            // Die Ebene wird ein- und ausgeblendet statt hart geschaltet.
            // Hart umgelegt springt der Oberkoerper in einem Bild von der
            // Gehhaltung in die Waffenhaltung, und das sieht aus wie ein
            // Fehler.
            float ziel = Gezogen ? 1f : 0f;
            _gewicht = Mathf.MoveTowards(_gewicht, ziel, ebeneTempo * Time.deltaTime);
            if (_ebene >= 0) animator.SetLayerWeight(_ebene, _gewicht * EbenenFaktor);

            LinkerArm();
        }

        /// <summary>
        /// Entscheidet, ob der linke Arm an der Waffe liegt.
        ///
        /// Wer mit gezogener Waffe laeuft, haelt sie gesenkt in der
        /// rechten Hand, und der linke Arm pendelt ganz normal mit - so
        /// wie bei jedem rennenden Menschen. Lag er mit auf der
        /// Waffenebene, fror er in der Haltepose ein, und die Figur
        /// rannte mit einem toten Arm. Das war der sichtbarste
        /// Unterschied zu dem, wie es aussehen soll.
        ///
        /// Gefragt wird nicht nach einer Liste von Zustaenden, sondern
        /// danach, ob die Waffenebene gerade nur haelt. Alles andere -
        /// zielen, nachladen, schiessen - braucht beide Haende und
        /// bekommt sie damit von selbst, auch wenn spaeter Zustaende
        /// dazukommen.
        /// </summary>
        void LinkerArm()
        {
            if (_ebeneLinks < 0) return;

            // Waehrend eines Uebergangs zaehlt der Zustand noch als
            // Halten, obwohl der Anschlag schon beginnt. Dann lieber
            // beide Haende: der Arm kommt hoch, statt eine Zehntelsekunde
            // zu spaet zu zucken.
            // Sprinten zaehlt wie Halten: der linke Arm pendelt aus der
            // Grundebene mit, auch im Wechsel zwischen beiden.
            int jetzt = animator.GetCurrentAnimatorStateInfo(_ebene).shortNameHash;
            bool nurHalten = jetzt == Halten || jetzt == Sprinten;
            if (nurHalten && animator.IsInTransition(_ebene))
            {
                int naechst = animator.GetNextAnimatorStateInfo(_ebene).shortNameHash;
                nurHalten = naechst == Halten || naechst == Sprinten;
            }

            float ziel = Gezogen && !nurHalten ? 1f : 0f;
            _gewichtLinks = Mathf.MoveTowards(_gewichtLinks, ziel,
                                              ebeneTempo * Time.deltaTime);

            // Nie mehr als die Hauptebene. Beim Wegstecken sollen beide
            // zusammen ausblenden, nicht der linke Arm allein stehen
            // bleiben.
            animator.SetLayerWeight(_ebeneLinks,
                                    Mathf.Min(_gewichtLinks, _gewicht) * EbenenFaktor);
        }

        /// <summary>
        /// Laesst die Suchhuelle der Waffe der Hand folgen.
        ///
        /// Ein gehaeutetes Gitter bekommt von Unity eine Huelle aus der
        /// Bindelage - bei dieser Figur also aus der T-Pose, einen halben
        /// Meter neben der Faust. Die Waffe wird danach anhand eines
        /// Kastens aus dem Bild geworfen, in dem sie gar nicht steckt:
        /// sie verschwindet, sobald die Kamera sich dreht, und bleibt
        /// sichtbar, wenn laengst nichts mehr zu sehen ist.
        ///
        /// Die Waffe haengt mit Gewicht eins an einem einzigen Knochen.
        /// Damit genuegt es, genau diesen Knochen zur Wurzel zu machen
        /// und die Huelle einmal in sein System zu rechnen. Danach folgt
        /// sie von selbst. Der naheliegende Weg - updateWhenOffscreen -
        /// wuerde die Huelle in jedem Bild aus allen Ecken neu bilden,
        /// und das fuer etwas, das sich nie verformt.
        /// </summary>
        static void HuelleAnDenKnochen(SkinnedMeshRenderer haut)
        {
            var gitter = haut.sharedMesh;
            if (gitter == null || gitter.boneWeights.Length == 0) return;

            int knochen = gitter.boneWeights[0].boneIndex0;
            if (knochen < 0 || knochen >= haut.bones.Length) return;
            if (knochen >= gitter.bindposes.Length) return;

            // Von der Ruhelage des Gitters ins System des Knochens
            var hin = gitter.bindposes[knochen];
            var kasten = gitter.bounds;
            var mitte = kasten.center;
            var halb = kasten.extents;

            var erste = hin.MultiplyPoint3x4(mitte + new Vector3(-halb.x, -halb.y, -halb.z));
            var neu = new Bounds(erste, Vector3.zero);
            for (int i = 1; i < 8; i++)
            {
                var ecke = new Vector3(
                    (i & 1) == 0 ? -halb.x : halb.x,
                    (i & 2) == 0 ? -halb.y : halb.y,
                    (i & 4) == 0 ? -halb.z : halb.z);
                neu.Encapsulate(hin.MultiplyPoint3x4(mitte + ecke));
            }

            haut.rootBone = haut.bones[knochen];
            haut.localBounds = neu;
        }

        /// <summary>Waffe in die Hand oder weg.</summary>
        public void Ziehen(bool an)
        {
            bool vorher = Gezogen;
            Gezogen = an;
            Zeigen(an);
            if (!an && animator != null) animator.SetBool(ParamZielen, false);
            if (vorher != an) GezogenGeaendert?.Invoke(an);
        }

        void Zeigen(bool an)
        {
            foreach (var go in _teile)
                if (go != null) go.SetActive(an && _eigeneTeile);
        }

        static bool ZiehenGedrueckt()
        {
            if (Rio.Kampf.RioKampfEingabe.Gesperrt) return false;
#if ENABLE_INPUT_SYSTEM
            var t = Keyboard.current;
            return t != null && t.gKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.G);
#endif
        }

        static bool ZielenGehalten()
        {
            if (Rio.Kampf.RioKampfEingabe.Gesperrt) return false;
#if ENABLE_INPUT_SYSTEM
            var maus = Mouse.current;
            if (maus != null && maus.rightButton.isPressed) return true;
            var t = Keyboard.current;
            return t != null && t.qKey.isPressed;
#else
            return Input.GetMouseButton(1) || Input.GetKey(KeyCode.Q);
#endif
        }
    }
}
