using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Ein Radiosender: Name, Frequenz, Genre, Farbe und seine Titel (laufen
    /// der Reihe nach im Kreis). Die Titel sind vorerst gerechnete
    /// Platzhalter (Assets/Rio/Klaenge/Handy/Radio); echte Musik einfach im
    /// Feld „Titel" austauschen und „Titel Namen" anpassen.
    ///
    /// Neuer Sender ohne Code: Create → Rio → Handy → Radiosender, in der
    /// Radio-App (Prefab App_Radio) unter „Sender" eintragen.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Radiosender", fileName = "Sender")]
    public class RioRadioSender : ScriptableObject
    {
        public string anzeigeName = "Rádio";
        [Tooltip("z. B. 98,7 FM")]
        public string frequenz = "98,7 FM";
        public string genre = "Musik";
        [TextArea(1, 3)] public string beschreibung = "";
        public Color farbe = new Color(0.37f, 0.61f, 0.38f);

        public AudioClip[] titel = Array.Empty<AudioClip>();
        [Tooltip("Anzeigename je Titel (gleiche Reihenfolge). Leer: Dateiname.")]
        public string[] titelNamen = Array.Empty<string>();

        [Tooltip("Sind die Titel nur Platzhalter? Dann steht PLATZHALTER in der App.")]
        public bool istPlatzhalter = true;

        public string TitelName(int i)
        {
            if (i < 0 || titel == null || i >= titel.Length) return "";
            if (titelNamen != null && i < titelNamen.Length && !string.IsNullOrEmpty(titelNamen[i])) return titelNamen[i];
            return titel[i] != null ? titel[i].name : "";
        }

        /// <summary>Laenge aller Titel zusammen (Sekunden).</summary>
        public float Gesamtlaenge
        {
            get
            {
                float s = 0f;
                if (titel != null)
                    foreach (var t in titel)
                        if (t != null) s += t.length;
                return s;
            }
        }
    }
}
