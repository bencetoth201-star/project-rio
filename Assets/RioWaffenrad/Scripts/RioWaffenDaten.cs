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

        [Tooltip("Tier: Basic ist beim Tod weg, Premium landet bei der Gang (Rueckkauf, Rio.Inventar.RioGang).")]
        public RioWaffenStufe stufe = RioWaffenStufe.Basic;

        [Tooltip("buyPrice: Einkaufspreis in R$. Der Rueckkauf bei der Gang kostet einen Teil davon (RioInventarDaten).")]
        public int einkaufspreis;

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

        [Tooltip("Zwischen Auto und Einzel umschaltbar (Taste B, Knopf MODUS). Start: feuermodus.")]
        public bool modusWechsel;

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
        [Tooltip("Schuss oder Schwung (einfacher Ton; mit Klang-Set nur Ersatz).")]
        public AudioClip ton;
        [Tooltip("Schuss in Schichten (Knall, Koerper, Hall, Huelse) mit Varianten. Leer: 'ton'.")]
        public RioWaffenKlang klang;
        [Range(0f, 1f)]
        public float lautstaerke = 0.8f;
        [Tooltip("Ton beim Treffer (Nahkampf).")]
        public AudioClip trefferTon;
        [Tooltip("Eigenes Muendungsfeuer (Prefab). Leer: das eingebaute.")]
        public GameObject muendungsfeuer;
        [Tooltip("Groesse des eingebauten Muendungsfeuers in Metern.")]
        public float blitzGroesse = 0.17f;

        [Header("Gewicht und Zweibein")]
        [Tooltip("Lauftempo mit dieser Waffe in der Hand, als Anteil - auch ohne "
               + "Anschlag. Ein Maschinengewehr traegt sich schwer. Im Liegen ohne Wirkung.")]
        [Range(0.3f, 1f)]
        public float tempoFaktor = 1f;
        [Tooltip("Zweibein am Lauf: klappt im Liegen aus.")]
        public bool zweibein;
        [Tooltip("Mit ausgeklapptem Zweibein: Streuung und Rueckstoss als Anteil, "
               + "zusaetzlich zur Haltung.")]
        [Range(0.05f, 1f)]
        public float zweibeinRuhe = 0.35f;
        [Tooltip("Mit Zweibein darf die Kamera hoechstens so weit zur Seite, Grad.")]
        public float zweibeinGrenze = 28f;

        [Header("Hitze")]
        [Tooltip("Hitze je Schuss, Anteil von 1. 0: wird nicht heiss.")]
        public float hitzeJeSchuss;
        [Tooltip("So viel Hitze geht je Sekunde weg, wenn nicht geschossen wird.")]
        public float hitzeAbbau = 0.25f;
        [Tooltip("Ueberhitzt: so lange geht nichts, Sekunden.")]
        public float ueberhitztPause = 2.5f;

        [Header("Leuchtspur")]
        [Tooltip("Jede wievielte Kugel leuchtet, zufaellig zwischen x und y. 1 und 1: jede.")]
        public Vector2Int leuchtspurAlle = new Vector2Int(1, 1);

        [Header("Zielfernrohr")]
        [Tooltip("Wackeln im Anschlag, stehend, in Grad. Hocken und Liegen "
               + "weniger (RioHaltungsWerte). 0: wackelt nicht.")]
        public float wackeln;
        [Tooltip("Wie schnell es wackelt (je Sekunde).")]
        public float wackelTakt = 0.32f;
        [Tooltip("Atem anhalten: so lange ruhig, Sekunden.")]
        public float atemDauer = 3f;
        [Tooltip("Danach so lange staerker wackeln, Sekunden ...")]
        public float atemNachher = 1.6f;
        [Tooltip("... und um so viel staerker.")]
        public float atemNachherStaerke = 2.2f;
        [Tooltip("Ruhig beim Luftanhalten: Anteil des Wackelns.")]
        [Range(0f, 1f)]
        public float atemRuhe = 0.06f;
        [Tooltip("Weitere Zoomstufen (Anteil des Sichtfelds) nach 'zoom'. Leer: nur eine.")]
        public float[] zoomStufen;

        [Header("Ballistik")]
        [Tooltip("Die Kugel fliegt und faellt, statt im selben Bild zu treffen.")]
        public bool ballistik;
        [Tooltip("Muendungsgeschwindigkeit, m/s.")]
        public float muendungsTempo = 850f;
        [Tooltip("Eingeschossen auf so viele Meter: dort trifft die Kugel die Mitte des Fadenkreuzes.")]
        public float einschiessen = 100f;
        [Tooltip("Schwerkraft als Anteil der echten. Mehr: der Fall ist schon auf kurze Distanz zu sehen.")]
        public float fallFaktor = 1f;
        [Tooltip("Kugel-Kamera bei Kopfschuss oder Kill ab so vielen Metern. 0: nie.")]
        public float kugelKameraAb;

        [Header("Gefuehl")]
        [Tooltip("Kamera-Schuetteln je Schuss, 0 bis 1.")]
        [Range(0f, 1f)]
        public float schuetteln = 0.12f;
        [Tooltip("Sichtfeld weitet sich je Schuss um so viel Grad.")]
        public float fovStoss = 0.5f;
        [Tooltip("Vibration je Schuss, Millisekunden.")]
        public int haptikMs = 14;
        [Tooltip("Vibration je Schuss, Staerke 1 bis 255.")]
        [Range(1, 255)]
        public int haptikStaerke = 120;
        [Tooltip("Huelsen fliegen aus.")]
        public bool huelsen = true;
        [Tooltip("Nachladen: Magazin raus, rein, Verschluss - als Anteil der Nachladedauer.")]
        public Vector3 ladeTakt = new Vector3(0.25f, 0.55f, 0.78f);

        [Header("Zielhilfe (Aim-Assist)")]
        [Tooltip("Erfassungskegel um das Fadenkreuz, Grad (bei normalem Sichtfeld; "
               + "im Zoom schrumpft er mit). Bei Nahkampf: so weit neben dem Blick "
               + "wird ausgerichtet. 0: keine Zielhilfe.")]
        [Range(0f, 90f)]
        public float zielhilfeKegel = 5f;
        [Tooltip("Verlangsamung: so viel langsamer dreht die Kamera genau auf dem Ziel "
               + "(0,4 = 40 %). Zum Rand des Kegels weniger.")]
        [Range(0f, 0.8f)]
        public float zielhilfeBremse = 0.35f;
        [Tooltip("Mitziehen: so viel der Bewegung des Ziels macht die Kamera mit "
               + "(0,4 = 40 %), nur solange der Spieler zielt oder dreht.")]
        [Range(0f, 0.8f)]
        public float zielhilfeZug = 0.3f;
        [Tooltip("Beim Druecken von Zielen sanft auf den Koerper des naechsten Ziels drehen.")]
        public bool zielhilfeEinrasten = true;
        [Tooltip("Ziele bis zu so vielen Metern. 0: Reichweite der Waffe. Nahkampf: "
               + "bis hierhin wird beim Schlag ausgerichtet.")]
        public float zielhilfeReichweite;
        [Tooltip("Nur im Anschlag (Scharfschuetze: nur im Zielfernrohr).")]
        public bool zielhilfeNurImAnschlag;

        /// <summary>Wie weit die Zielhilfe sucht, in Metern.</summary>
        public float ZielhilfeWeite => zielhilfeReichweite > 0f ? zielhilfeReichweite : reichweite;

        [Tooltip("Alt: Feuert, solange der Abzug gehalten wird. Ersetzt durch "
               + "den Feuermodus; wird beim Anlegen umgerechnet.")]
        [HideInInspector]
        public bool automatisch;

        [Header("Ton-Varianten (Nahkampf)")]
        [Tooltip("Schwung-Toene; je Schlag zufaellig einer, nie zweimal derselbe hintereinander. Leer: 'ton'.")]
        public AudioClip[] schwungToene;

        [Tooltip("Treffer-Toene; je Treffer zufaellig einer. Leer: 'trefferTon'.")]
        public AudioClip[] trefferToene;

        [Tooltip("Treffer-Ton des schweren Schlags. Leer: einer aus den Treffer-Toenen, tiefer gespielt.")]
        public AudioClip schwerTrefferTon;

        [Range(0f, 0.3f)]
        [Tooltip("Zufaellige Tonhoehe je Ton, plus/minus (0,08 = 8 Prozent).")]
        public float tonhoeheStreuung = 0.08f;

        [Range(0f, 0.5f)]
        [Tooltip("Zufaellige Lautstaerke je Ton, plus/minus.")]
        public float lautstaerkeStreuung = 0.15f;

        [Header("Haltung (Haende und Anschlag)")]
        [Tooltip("Wie die Figur die Waffe haelt und zielt (Isosceles, Weaver, "
               + "Gewehr an der Schulter ...). Leer: wie bisher, nur die Animation.")]
        public RioWaffenHaltung haltung;

        [Tooltip("Der Punkt der Waffe, der am Anker der Haltung liegt, im System "
               + "der Waffe (x rechts, y oben, z zur Muendung, Ursprung im Griff). "
               + "Langwaffen: Mitte des Schaftendes. Pistolen: 0/0/0 (der Griff).")]
        public Vector3 ankerPunkt;

        [Tooltip("Wo die Stuetzhand greift (Handflaechenmitte), im System der Waffe: "
               + "Handschutz, Pumpe, vorderer Griff oder Pistolengriff. Die rechte "
               + "Hand sitzt am Ursprung (griffPosition, griffDrehung).")]
        public Vector3 griffLinks;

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

        /// <summary>Wie viele Zoomstufen es gibt (mindestens 1).</summary>
        public int ZoomAnzahl => 1 + (zoomStufen != null ? zoomStufen.Length : 0);

        /// <summary>Sichtfeld-Anteil der Zoomstufe i (0 ist 'zoom').</summary>
        public float Zoom(int i) =>
            i <= 0 || zoomStufen == null || zoomStufen.Length == 0
                ? zoom : zoomStufen[Mathf.Min(i - 1, zoomStufen.Length - 1)];

        /// <summary>Feuermodus, mit dem alten Schalter "automatisch" verrechnet.</summary>
        public RioFeuermodus Modus => automatisch && feuermodus == RioFeuermodus.Einzel
                                      ? RioFeuermodus.Auto : feuermodus;
    }

    /// <summary>Tier einer Waffe: was beim Tod mit ihr passiert.</summary>
    public enum RioWaffenStufe { Basic, Premium }

    /// <summary>Einzelfeuer, Dauerfeuer oder Salve.</summary>
    public enum RioFeuermodus { Einzel, Auto, Salve }
}
