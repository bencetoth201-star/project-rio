using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Alles, was das Handy an Dateien braucht, an einer Stelle:
    /// Formen, Hintergrund, Symbole, die Apps (je ein Prefab), die
    /// Kontakte, die Toene und die Materialien fuer das Handy in der Hand.
    /// Liegt als <c>Resources/RioHandyMittel</c>; angelegt und gefuellt von
    /// Tools → Rio → Handy → Alles einrichten.
    ///
    /// Neue App: Klasse von <see cref="RioHandyApp"/> ableiten, Prefab
    /// bauen, hier unter „Apps" eintragen (Name, Symbol, Farbe, Prefab).
    /// Das Raster zeigt so viele, wie eingetragen sind, drei je Reihe.
    ///
    /// Fehlt das Asset, rechnet das Handy alles im Spiel selbst
    /// (<see cref="RioHandyVorlagen.Notfall"/>) - dann ohne Prefabs.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Mittel", fileName = Name)]
    public class RioHandyMittel : ScriptableObject
    {
        public const string Name = "RioHandyMittel";

        [Serializable]
        public class App
        {
            public string name;
            public Sprite symbol;
            [Tooltip("Hintergrund des Symbols auf dem Homescreen.")]
            public Color farbe = new Color(0.18f, 0.37f, 0.24f);
            [Tooltip("Farbe des Zeichens darauf.")]
            public Color zeichen = new Color(0.96f, 0.92f, 0.84f);
            public RioHandyApp prefab;
        }

        [Header("Formen")]
        [Tooltip("Abgerundet, zum Strecken (9-Slice).")]
        public Sprite rund;
        public Sprite rundKlein;
        public Sprite rundGross;
        public Sprite rundRand;
        public Sprite kreis;
        public Sprite schatten;

        [Header("Hintergrund")]
        public Texture2D hintergrund;
        [Tooltip("Dasselbe Bild weichgezeichnet: der Glas-Effekt.")]
        public Texture2D hintergrundUnscharf;

        [Header("Symbole (nach Name)")]
        public Sprite[] symbole = Array.Empty<Sprite>();

        [Header("Apps, in dieser Reihenfolge im Raster")]
        public App[] apps = Array.Empty<App>();
        [Tooltip("Der Anruf-Bildschirm (kein Symbol im Raster).")]
        public RioHandyApp anruf;

        [Header("Kontakte")]
        public RioKontakt[] kontakte = Array.Empty<RioKontakt>();

        [Header("Toene (Platzhalter)")]
        public AudioClip oeffnen;
        public AudioClip schliessen;
        public AudioClip tippen;
        public AudioClip nachricht;
        public AudioClip klingelton;
        public AudioClip waehlen;
        public AudioClip ausloeser;
        public AudioClip auflegen;
        public AudioClip wegpunkt;

        [Header("Handy in der Hand")]
        public Material gehaeuse;
        public Material bildschirm;

        public Sprite Symbol(string name)
        {
            if (symbole == null) return null;
            for (int i = 0; i < symbole.Length; i++)
                if (symbole[i] != null && symbole[i].name == name) return symbole[i];
            return null;
        }

        static RioHandyMittel _da;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        /// <summary>Aus Resources; fehlt es, im Spiel gerechnet.</summary>
        public static RioHandyMittel Da
        {
            get
            {
                if (_da == null) _da = Resources.Load<RioHandyMittel>(Name);
                if (_da == null)
                {
                    Debug.LogWarning("[Rio] Resources/RioHandyMittel fehlt - Handy rechnet seine Bilder selbst. "
                                   + "Tools → Rio → Handy → Alles einrichten legt es an.");
                    _da = RioHandyVorlagen.Notfall();
                }
                return _da;
            }
        }
    }
}
