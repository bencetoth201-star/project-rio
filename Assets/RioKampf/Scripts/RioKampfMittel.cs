using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Was der Kampf an Dateien braucht: Materialien fuer Effekte, Bilder
    /// fuers HUD, Toene, das Modell fuer die Dummys.
    ///
    /// Liegt in Resources, damit alles mit in den Build kommt - ein
    /// Material, das nur im Code entsteht, hat auf dem Telefon keinen
    /// Shader. Angelegt und gefuellt von Tools → Rio → Kampf → Mittel
    /// anlegen.
    /// </summary>
    public class RioKampfMittel : ScriptableObject
    {
        public const string Name = "RioKampfMittel";

        [Header("Effekte")]
        public Material funken;
        public Material staub;
        public Material loch;
        [Tooltip("Unbeleuchtet, Farbe per MaterialPropertyBlock: Lebensleisten.")]
        public Material balken;
        [Tooltip("Beleuchtet, Farbe per MaterialPropertyBlock: Zielscheiben.")]
        public Material flach;

        [Header("HUD")]
        public Sprite weich;
        public Sprite kreis;
        public Sprite ring;
        public Sprite fernrohr;

        [Header("Toene (Platzhalter)")]
        public AudioClip leer;
        public AudioClip nachladen;
        public AudioClip treffer;
        public AudioClip kopftreffer;
        public AudioClip ziehen;
        [Tooltip("Lauf ueberhitzt (MG).")]
        public AudioClip zischen;
        [Tooltip("Kill-Marker: anders als der Treffer.")]
        public AudioClip kill;
        [Tooltip("Huelse auf dem Boden.")]
        public AudioClip huelse;
        [Tooltip("Nachladen in drei Teilen, im Takt der Animation.")]
        public AudioClip magazinRaus;
        public AudioClip magazinRein;
        public AudioClip verschluss;
        [Tooltip("Atem anhalten und wieder ausatmen (Scharfschuetze).")]
        public AudioClip atemEin;
        public AudioClip atemAus;
        [Tooltip("Zoomstufe im Zielfernrohr.")]
        public AudioClip zoomKlick;
        [Tooltip("Atem-Schaden (HUD): Herzschlag je Tick. Leer: Platzhalter aus RioSynth.")]
        public AudioClip herzschlag;
        [Tooltip("Atem-Schaden (HUD): Keuchen. Leer: Platzhalter aus RioSynth.")]
        public AudioClip keuchen;

        [Header("Stimmen (RioSchreie, Tools → Rio → Treffer-Schreie)")]
        [Tooltip("Kurze Schmerzlaute bei Treffern.")]
        public AudioClip[] schmerz;
        [Tooltip("Todesschreie.")]
        public AudioClip[] tod;

        [Header("Testbereich")]
        public GameObject dummyModell;
        public RuntimeAnimatorController dummyAnimator;

        static RioKampfMittel _da;
        static bool _gesucht;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _da = null;
            _gesucht = false;
        }

        /// <summary>Die Mittel aus Resources, einmal geladen. Kann null sein.</summary>
        public static RioKampfMittel Da
        {
            get
            {
                if (!_gesucht)
                {
                    _da = Resources.Load<RioKampfMittel>(Name);
                    _gesucht = true;
                    if (_da == null)
                        Debug.LogWarning("[Rio] Kampf: Resources/" + Name + " fehlt. "
                                       + "Tools → Rio → Kampf → Mittel anlegen.");
                }
                return _da;
            }
        }
    }
}
