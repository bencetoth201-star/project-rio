using UnityEngine;

namespace Rio.Waffenrad
{
    /// <summary>
    /// Wie die Figur eine Art von Waffe haelt: eine Haltung als Datei.
    ///
    /// Mehrere Waffen teilen sich eine Haltung (Sturmgewehr, MP, Schrot,
    /// Scharfschuetze und MG liegen alle an der Schulter). Was je Waffe
    /// verschieden ist - wo der Schaft endet, wo die Stuetzhand greift -,
    /// steht an der Waffe selbst (RioWaffenDaten, Gruppe "Haltung").
    ///
    /// Umgesetzt wird das mit Animation Rigging (RioFigurWaffenRig):
    /// * Two Bone IK fuer die rechte Hand: legt die Waffe an den Ankerpunkt
    ///   (Schultertasche, vor dem Gesicht ...).
    /// * Two Bone IK fuer die Stuetzhand: an den Griffpunkt der Waffe
    ///   (Handschutz, Pumpe, Pistolengriff).
    /// * Multi-Aim fuer Oberkoerper und Kopf: zum Fadenkreuz.
    ///
    /// Alle Lagen im System der Brust: x rechts, y oben, z vorn, in Metern,
    /// vom Brustknochen aus (er sitzt 1,33 m ueber dem Boden; die rechte
    /// Schulter bei 0,19 / 0,13 / 0, das rechte Auge etwa bei 0,03 / 0,33 / 0,09).
    ///
    /// Gewicht 0 heisst: die Animation allein. So bleibt der abgenommene
    /// Pistolen-Anschlag genau, wie er ist.
    ///
    /// Drei Posen: Anschlag (Zielen), Bereit (gezogen) und Sprint. Sprint
    /// gilt nur mit sprintEigen; sonst bleibt es im Sprint bei Bereit.
    ///
    /// Woher die Haltungen kommen (Recherche, siehe UEBERGABE.md):
    /// * Isosceles: beide Arme fast gestreckt, Waffe mittig vor der Nase,
    ///   Stuetzhand zieht gegen die Schusshand.
    /// * Weaver: Schussarm fast gestreckt, Stuetzellbogen gebeugt und nach
    ///   unten, Waffe vor dem rechten Auge, Druck-Zug.
    /// * Gewehr: Schaft in der Schultertasche innen am Schultergelenk, Wange
    ///   am Schaft, Schussellbogen etwa 45 Grad, Stuetzellbogen unter der
    ///   Waffe, Stuetzhand am Handschutz bzw. an der Pumpe.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Waffenhaltung", fileName = "Haltung", order = 1)]
    public class RioWaffenHaltung : ScriptableObject
    {
        [System.Serializable]
        public struct Pose
        {
            [Tooltip("Wo der Ankerpunkt der Waffe liegt (Schaftende in der "
                   + "Schultertasche, Griff vor dem Gesicht ...). System der Brust.")]
            public Vector3 anker;

            [Tooltip("Drehung der Waffe im System der Brust, Euler-Grad. "
                   + "0/0/0 = Lauf geradeaus, Waffe aufrecht. x positiv senkt "
                   + "den Lauf, y positiv dreht ihn nach rechts, z kantet.")]
            public Vector3 drehung;

            [Range(0f, 1f)]
            [Tooltip("Rechte Hand per IK an den Anker. 0 = wie die Animation.")]
            public float rechteHand;

            [Range(0f, 1f)]
            [Tooltip("Stuetzhand per IK an den Griffpunkt der Waffe. 0 = wie die Animation.")]
            public float linkeHand;

            [Tooltip("Wohin der rechte Ellbogen zeigt (Hinweis fuer das IK), System der Brust.")]
            public Vector3 ellbogenRechts;

            [Tooltip("Wohin der linke Ellbogen zeigt, System der Brust.")]
            public Vector3 ellbogenLinks;

            [Range(0f, 1f)]
            [Tooltip("Multi-Aim: wie stark sich der Oberkoerper zum Ziel dreht.")]
            public float oberkoerper;

            [Range(0f, 1f)]
            [Tooltip("Multi-Aim: wie stark der Kopf zum Ziel schaut.")]
            public float kopf;

            [Tooltip("Kopf zusaetzlich geneigt, Grad: x nickt nach unten, z negativ "
                   + "kippt zur rechten Schulter (Wange an den Schaft).")]
            public Vector3 kopfNeigung;
        }

        [TextArea(2, 4)]
        [Tooltip("Wofuer die Haltung ist, in einem Satz.")]
        public string beschreibung;

        [Header("Im Anschlag (Zielen)")]
        public Pose anschlag;

        [Header("Bereit (gezogen, nicht gezielt)")]
        [Tooltip("Gewichte 0: die Halten-Animation allein (Pistole). Bei "
               + "Langwaffen haelt die Figur die Waffe so mit beiden Haenden "
               + "tief vor dem Koerper.")]
        public Pose bereit;

        [Header("Sprint (gezogen, im Sprint)")]
        [Tooltip("Eigene Haltung im Sprint. Aus: im Sprint gilt Bereit weiter.")]
        public bool sprintEigen;

        [Tooltip("Haltung im Sprint, blendet in etwa 0,15 s von Bereit herueber. "
               + "Gewichte 0: die Animation allein - der Oberkoerper sprintet, "
               + "die Waffe pendelt in der rechten Hand mit (Pistole). "
               + "Langwaffen: schraeg vor der Brust, Lauf nach links oben.")]
        public Pose sprint;

        [Header("Stuetzhand am Griff")]
        [Tooltip("Wohin die Finger der Stuetzhand zeigen, im System der Waffe "
               + "(x rechts, y oben, z zur Muendung).")]
        public Vector3 linkeFinger = new Vector3(1f, 0.2f, 0.3f);

        [Tooltip("Wohin die Handflaeche der Stuetzhand zeigt, im System der Waffe.")]
        public Vector3 linkeHandflaeche = new Vector3(0.2f, 1f, 0f);

        [Header("Blenden")]
        [Tooltip("Sekunden zwischen Bereit und Anschlag.")]
        public float wechsel = 0.14f;
    }
}
