using UnityEngine;

namespace Rio.Waffenrad
{
    /// <summary>
    /// Eine Waffe als Datei: Name, Bild, Klasse, Munition, Modell, Schusswerte.
    ///
    /// Neue Waffe ohne Code: im Projektfenster Rechtsklick → Create → Rio →
    /// Waffe, Felder ausfuellen, und die Datei in den Startsatz
    /// (Resources/RioWaffenStart) ziehen. Griff, Muendung und Platzhalter-
    /// Bild fuer ein neues Modell rechnet Tools → Rio → Waffenrad → Griff
    /// und Bild fuer Auswahl rechnen.
    ///
    /// Das Waffenrad liest nur Name, Bild, Klasse und Munition. Wie die
    /// Waffe in die Hand kommt und wie sie schiesst, entscheidet die
    /// Seite der Figur (RioFigurWaffenwahl) - das Rad kennt die Figur
    /// nicht.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Waffe", fileName = "Waffe", order = 0)]
    public class RioWaffenDaten : ScriptableObject
    {
        [Header("Anzeige")]
        public string anzeigeName = "Waffe";

        [Tooltip("Bild im Rad. Weiss auf durchsichtig, die Farbe gibt das Rad.")]
        public Sprite icon;

        [Tooltip("Ist das Bild nur ein Platzhalter? Wird im Rad nicht anders "
               + "gezeigt, aber die Liste der offenen Platzhalter liest es.")]
        public bool iconIstPlatzhalter = true;

        public RioWaffenKlasse klasse = RioWaffenKlasse.Pistole;

        [Header("Modell")]
        [Tooltip("Modell, das in die rechte Hand kommt. Leer: nichts in der Hand "
               + "(Faust) oder die Waffe ist schon Teil der Figur (siehe unten).")]
        public GameObject prefab;

        [Tooltip("Statt eines Modells: Name eines Teils, das schon an der Figur "
               + "haengt. Die Pistole ist so eingebaut (Waffe_Pistole).")]
        public string figurTeil;

        [Tooltip("Lage des Modells im System des rechten Handknochens. Von "
               + "Tools → Rio → Waffenrad aus der Pistole der Figur gemessen.")]
        public Vector3 griffPosition;
        public Vector3 griffDrehung;
        public float griffGroesse = 1f;

        [Tooltip("Muendung im System des Modells. Gerechnet: der vorderste Punkt.")]
        public Vector3 muendung;

        [Tooltip("Ob das Modell nur ein Platzhalter ist (z. B. vergroessert "
               + "aus einem anderen).")]
        public bool modellIstPlatzhalter;

        [Header("Munition")]
        [Tooltip("Schuss je Magazin. 0: braucht keine Munition (Faust).")]
        public int magazin = 12;

        [Tooltip("Hoechstens so viel in Reserve.")]
        public int reserveMax = 240;

        [Header("Schuss")]
        [Tooltip("Schaden je Treffer am Koerper. Kopf zaehlt doppelt, Arme und "
               + "Beine 0,7. Bei der Schrotflinte je Kugel.")]
        public float schaden = 25f;

        public RioFeuermodus feuermodus = RioFeuermodus.Einzel;

        [Tooltip("Schuss je Salve (nur Feuermodus Salve).")]
        public int salve = 3;

        public float reichweite = 120f;
        [Tooltip("Kuerzester Abstand zwischen zwei Schuessen, in Sekunden. "
               + "Feuerrate = 60 / Abstand Schuss je Minute.")]
        public float schussabstand = 0.17f;
        [Tooltip("Streuung im Anschlag, in Grad.")]
        public float streuung = 0.6f;
        [Tooltip("Streuung aus der Huefte, als Vielfaches der obigen.")]
        public float streuungHuefte = 5f;
        [Tooltip("So viel Grad kommt je Schuss dazu (Dauerfeuer); baut sich wieder ab.")]
        public float streuungZuwachs = 0.4f;
        [Tooltip("Hoechstens so viel Grad Zuwachs.")]
        public float streuungMax = 3f;
        [Tooltip("So viel Grad kommt im Laufen dazu (bei Gehtempo).")]
        public float streuungLaufen = 1.2f;
        public float nachladedauer = 2.1f;

        [Tooltip("Kugeln je Schuss. Mehr als 1: Schrot.")]
        public int pellets = 1;
        [Tooltip("Ab dieser Entfernung (m) nimmt der Schaden ab. 0: kein Abfall.")]
        public float abfallAb;
        [Tooltip("Bei dieser Entfernung (m) bleibt nur noch der Rest.")]
        public float abfallBis;
        [Range(0f, 1f)]
        public float abfallRest = 1f;

        [Tooltip("Rueckstoss in Grad: x zur Seite (zufaellig links oder rechts), y nach oben.")]
        public Vector2 rueckstoss = new Vector2(0.4f, 1.6f);

        [Header("Zielen")]
        [Tooltip("Sichtfeld im Anschlag als Anteil des normalen. 1: kein Zoom.")]
        [Range(0.1f, 1f)]
        public float zoom = 0.8f;
        [Tooltip("Zielfernrohr: Bild mit Fernrohr-Rand, die Figur verschwindet.")]
        public bool zielfernrohr;
        [Tooltip("Lauftempo im Anschlag als Anteil des Gehtempos.")]
        [Range(0.3f, 1f)]
        public float zielTempo = 0.8f;

        [Header("Nahkampf (Klasse Nahkampf)")]
        [Tooltip("Reichweite des Schlags in Metern, vor der Figur.")]
        public float nahReichweite = 1.4f;
        [Tooltip("Schlaege je Combo.")]
        public int combo = 3;
        [Tooltip("Dauer eines Schlags in Sekunden.")]
        public float schlagdauer = 0.36f;
        [Tooltip("Schaden des schweren Schlags (Halten). 0: gibt es nicht.")]
        public float schwererSchaden;
        [Tooltip("So lange taumelt ein Getroffener, in Sekunden.")]
        public float taumeln = 0.2f;

        [Header("Ton und Bild")]
        [Tooltip("Schuss oder Schwung.")]
        public AudioClip ton;
        [Range(0f, 1f)]
        public float lautstaerke = 0.8f;
        [Tooltip("Ton beim Treffer (Nahkampf).")]
        public AudioClip trefferTon;
        [Tooltip("Eigenes Muendungsfeuer (Prefab). Leer: das eingebaute.")]
        public GameObject muendungsfeuer;
        [Tooltip("Groesse des eingebauten Muendungsfeuers in Metern.")]
        public float blitzGroesse = 0.17f;

        [Tooltip("Alt: Feuert, solange der Abzug gehalten wird. Ersetzt durch "
               + "den Feuermodus; wird beim Anlegen umgerechnet.")]
        [HideInInspector]
        public bool automatisch;

        [Header("Hinweis")]
        [TextArea(2, 5)]
        [Tooltip("Was an dieser Waffe noch Platzhalter ist.")]
        public string platzhalter;

        /// <summary>Ob die Waffe Munition braucht.</summary>
        public bool HatMunition => magazin > 0;

        /// <summary>Ob etwas in der Hand liegt.</summary>
        public bool InDerHand => prefab != null || !string.IsNullOrEmpty(figurTeil);

        /// <summary>Messer und Faust.</summary>
        public bool IstNahkampf => klasse == RioWaffenKlasse.Nahkampf;

        /// <summary>Etwas, das schiesst und in der Hand liegt.</summary>
        public bool IstSchusswaffe => InDerHand && !IstNahkampf && HatMunition;

        /// <summary>Feuermodus, mit dem alten Schalter "automatisch" verrechnet.</summary>
        public RioFeuermodus Modus => automatisch && feuermodus == RioFeuermodus.Einzel
                                      ? RioFeuermodus.Auto : feuermodus;
    }

    /// <summary>Einzelfeuer, Dauerfeuer oder Salve.</summary>
    public enum RioFeuermodus { Einzel, Auto, Salve }
}
