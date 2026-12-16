using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Rio.Figur
{
    /// <summary>
    /// Schaltet Frisur und Bart der Spielfigur um.
    ///
    /// Die Varianten sind eigene Gitter, die am Kopfknochen haengen - der
    /// Generator in Tools/blender/figur_haare.py baut sie und exportiert sie
    /// als Kindobjekte mit. Umschalten heisst deshalb nur: eines einblenden,
    /// die anderen ausblenden. Kein zweites Modell, kein Nachladen, keine
    /// Pause.
    ///
    /// Spaeter kommt die Figurenerstellung davor und setzt beim Start
    /// einmal <see cref="Frisur"/> und <see cref="Bart"/>. Bis dahin
    /// schaltet man im Spiel mit den Tasten 1 und 2 durch, um die Varianten
    /// zu beurteilen - genau das ist der Zweck von <see cref="tastenTest"/>.
    /// </summary>
    // Auch im Editor ausfuehren. Sonst sind im Szenenfenster alle
    // Varianten gleichzeitig sichtbar - Locs, Fade und beide Baerte
    // uebereinander auf einem Kopf -, und man kann nicht beurteilen, wie
    // die Figur aussieht.
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class RioFigurAussehen : MonoBehaviour
    {
        [Header("Varianten")]
        [Tooltip("Namen der Frisur-Objekte, in der Reihenfolge zum Durchschalten.")]
        public string[] frisuren =
            { "Haar_Wuschel", "Haar_Kurz", "Haar_Fade", "Haar_Locs" };

        [Tooltip("Namen der Bart-Objekte. Ein leerer Eintrag heisst: kein Bart.")]
        public string[] baerte = { "", "Bart_Stoppel", "Bart_Voll" };

        [Header("Auswahl")]
        [SerializeField] int frisur;
        [SerializeField] int bart;

        [Header("Zum Ausprobieren")]
        [Tooltip("Im Spiel mit 1 und 2 durchschalten. Fuer die Entwicklung.")]
        public bool tastenTest = true;

        // Name -> Objekt. Einmal gesucht, danach nur noch nachgeschlagen:
        // Transform.Find ueber die ganze Figur bei jedem Umschalten waere
        // Verschwendung, und bei vielen Passanten faellt das auf.
        readonly Dictionary<string, GameObject> _teile =
            new Dictionary<string, GameObject>();

        bool _gesammelt;

        public int Frisur
        {
            get => frisur;
            set { frisur = Wickeln(value, frisuren.Length); Anwenden(); }
        }

        public int Bart
        {
            get => bart;
            set { bart = Wickeln(value, baerte.Length); Anwenden(); }
        }

        void Awake() => Anwenden();

        void OnEnable() => Anwenden();

        void OnValidate()
        {
            // Damit man die Auswahl auch im Editor sofort sieht
            if (!Application.isPlaying) return;
            frisur = Wickeln(frisur, frisuren.Length);
            bart = Wickeln(bart, baerte.Length);
            Anwenden();
        }

        void Update()
        {
            if (!tastenTest) return;
            if (TasteGedrueckt(1)) Frisur = frisur + 1;
            if (TasteGedrueckt(2)) Bart = bart + 1;
        }

        /// <summary>Blendet genau eine Frisur und einen Bart ein.</summary>
        public void Anwenden()
        {
            Sammeln();

            foreach (var name in frisuren) Zeigen(name, false);
            foreach (var name in baerte) Zeigen(name, false);

            if (frisuren.Length > 0)
                Zeigen(frisuren[Wickeln(frisur, frisuren.Length)], true);
            if (baerte.Length > 0)
                Zeigen(baerte[Wickeln(bart, baerte.Length)], true);
        }

        /// <summary>Zufaellige Kombination - fuer Passanten.</summary>
        public void Wuerfeln(System.Random rng)
        {
            frisur = rng.Next(frisuren.Length);
            bart = rng.Next(baerte.Length);
            Anwenden();
        }

        void Sammeln()
        {
            if (_gesammelt) return;
            _gesammelt = true;

            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (!_teile.ContainsKey(t.name))
                    _teile[t.name] = t.gameObject;

            // Fehlende Varianten einmal melden, nicht stumm ignorieren:
            // ein Tippfehler im Namen faellt sonst erst im Spiel auf, und
            // dann sieht man nur eine kahle Figur.
            foreach (var name in frisuren) Pruefen(name);
            foreach (var name in baerte) Pruefen(name);
        }

        void Pruefen(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (_teile.ContainsKey(name)) return;
            Debug.LogWarning($"[Rio] Variante '{name}' gibt es an {this.name} nicht. " +
                             "Stimmt der Name aus dem Blender-Generator?", this);
        }

        void Zeigen(string name, bool an)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (_teile.TryGetValue(name, out var go) && go != null)
                go.SetActive(an);
        }

        static int Wickeln(int wert, int anzahl)
        {
            if (anzahl <= 0) return 0;
            wert %= anzahl;
            return wert < 0 ? wert + anzahl : wert;
        }

        static bool TasteGedrueckt(int ziffer)
        {
#if ENABLE_INPUT_SYSTEM
            var tastatur = Keyboard.current;
            if (tastatur == null) return false;
            var taste = ziffer == 1 ? tastatur.digit1Key : tastatur.digit2Key;
            return taste.wasPressedThisFrame;
#else
            return Input.GetKeyDown(ziffer == 1 ? KeyCode.Alpha1 : KeyCode.Alpha2);
#endif
        }
    }
}
