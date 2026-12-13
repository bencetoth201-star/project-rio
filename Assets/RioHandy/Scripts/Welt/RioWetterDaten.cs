using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Alle Werte fuer Wetter und Tag-Nacht-Wechsel an einer Stelle
    /// (Resources/RioWetterDaten; fehlt das Asset, gelten die Werte hier).
    /// Das Wetter wechselt alle sechs Spielstunden nach den Uebergaengen
    /// unten, gewuerfelt aus einem festen Startwert je Spielstand - so
    /// stimmt die Vorhersage der Wetter-App mit dem, was kommt.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Wetter-Daten", fileName = "RioWetterDaten")]
    public class RioWetterDaten : ScriptableObject
    {
        public const string Name = "RioWetterDaten";

        [Header("Wetter (Wahrscheinlichkeit fuer den naechsten Block: Sonne, Bewoelkt, Regen)")]
        public Vector3 nachSonne = new Vector3(0.62f, 0.28f, 0.10f);
        public Vector3 nachBewoelkt = new Vector3(0.35f, 0.40f, 0.25f);
        public Vector3 nachRegen = new Vector3(0.22f, 0.43f, 0.35f);

        [Header("Temperatur (°C, Dezember in Rio)")]
        public int tagesHoechstMin = 29;
        public int tagesHoechstMax = 35;
        [Tooltip("So viel kuehler ist es nachts als am Nachmittag.")]
        public int nachtKuehler = 7;
        public int bewoelktKuehler = 2;
        public int regenKuehler = 5;

        [Header("Tag und Nacht")]
        [Tooltip("Sonne und Licht nach der Uhr drehen. Aus: nur Uhr und Ereignisse, das Licht der Szene bleibt.")]
        public bool tageslaufLicht = true;
        [Range(3f, 9f)] public float sonnenaufgang = 5.5f;
        [Range(16f, 22f)] public float sonnenuntergang = 19f;
        [Tooltip("Hoechster Sonnenstand mittags (Grad).")]
        [Range(30f, 89f)] public float sonneHoechstens = 72f;
        [Tooltip("Licht nachts (Mond) als Anteil des Sonnenlichts der Szene.")]
        [Range(0f, 1f)] public float nachtLicht = 0.14f;
        [Tooltip("Umgebungslicht nachts als Anteil.")]
        [Range(0f, 1f)] public float nachtUmgebung = 0.4f;
        public Color abendFarbe = new Color(1f, 0.62f, 0.38f);
        public Color mondFarbe = new Color(0.55f, 0.66f, 1f);

        [Header("Wolken und Regen")]
        [Tooltip("Sonnenlicht bei Bewoelkt als Anteil.")]
        [Range(0f, 1f)] public float bewoelktLicht = 0.62f;
        [Range(0f, 1f)] public float regenLicht = 0.38f;
        [Tooltip("So lange blendet ein Wetterwechsel (echte Sekunden).")]
        public float wechselDauer = 6f;
        [Tooltip("Tropfen je Sekunde bei vollem Regen.")]
        public int regenTropfen = 1800;
        [Tooltip("Material der Tropfen (URP Particles/Unlit). Leer: wird gerechnet.")]
        public Material regenMaterial;
        [Range(0f, 1f)] public float regenLautstaerke = 0.35f;

        static RioWetterDaten _da;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        public static RioWetterDaten Da
        {
            get
            {
                if (_da == null)
                {
                    _da = Resources.Load<RioWetterDaten>(Name);
                    if (_da == null) _da = CreateInstance<RioWetterDaten>();
                }
                return _da;
            }
        }
    }
}
