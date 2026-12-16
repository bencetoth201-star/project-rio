using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>Stehen, Hocken, Liegen.</summary>
    public enum RioHaltung { Stehen, Hocken, Liegen }

    /// <summary>
    /// Alles, was eine Haltung ausmacht, als Datei: Hoehe des Kolliders,
    /// wie weit die Kamera sinkt, und wie stark Streuung, Rueckstoss und
    /// das Wackeln des Zielfernrohrs in ihr sind. Dazu das Robben und die
    /// Grenzen im Liegen.
    ///
    /// Liegt in Resources (RioHaltungsWerte), angelegt von Tools → Rio →
    /// Kampf → Mittel anlegen. Fehlt die Datei, gelten die Werte unten.
    /// Tunen im Inspektor, auch waehrend des Spiels.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Haltungswerte", fileName = Name, order = 2)]
    public class RioHaltungsWerte : ScriptableObject
    {
        public const string Name = "RioHaltungsWerte";

        [System.Serializable]
        public struct Je
        {
            [Tooltip("Hoehe des Kolliders als Anteil der Stehhoehe.")]
            [Range(0.2f, 1f)] public float hoehe;
            [Tooltip("So weit sinkt die Kamera, in Metern.")]
            public float kameraSenken;
            [Tooltip("Streuung als Anteil der stehenden.")]
            [Range(0f, 1.5f)] public float streuung;
            [Tooltip("Rueckstoss als Anteil des stehenden.")]
            [Range(0f, 1.5f)] public float rueckstoss;
            [Tooltip("Wackeln des Zielfernrohrs als Anteil des stehenden.")]
            [Range(0f, 1.5f)] public float wackeln;
            [Tooltip("Wie leicht der Spieler zu treffen ist, als Anteil. Fuer "
                   + "spaeteren Beschuss durch NPCs und Polizei: sie streuen "
                   + "um 1 / treffbar mehr.")]
            [Range(0.1f, 1f)] public float treffbar;

            public static Je Mischen(in Je a, in Je b, float t) => new Je
            {
                hoehe = Mathf.Lerp(a.hoehe, b.hoehe, t),
                kameraSenken = Mathf.Lerp(a.kameraSenken, b.kameraSenken, t),
                streuung = Mathf.Lerp(a.streuung, b.streuung, t),
                rueckstoss = Mathf.Lerp(a.rueckstoss, b.rueckstoss, t),
                wackeln = Mathf.Lerp(a.wackeln, b.wackeln, t),
                treffbar = Mathf.Lerp(a.treffbar, b.treffbar, t),
            };
        }

        public Je stehen = new Je
        {
            hoehe = 1f, kameraSenken = 0f, streuung = 1f, rueckstoss = 1f, wackeln = 1f, treffbar = 1f,
        };
        public Je hocken = new Je
        {
            hoehe = 0.58f, kameraSenken = 0.42f, streuung = 0.7f, rueckstoss = 0.75f, wackeln = 0.5f, treffbar = 0.75f,
        };
        public Je liegen = new Je
        {
            hoehe = 0.34f, kameraSenken = 1.0f, streuung = 0.4f, rueckstoss = 0.45f, wackeln = 0.1f, treffbar = 0.45f,
        };

        [Header("Liegen")]
        [Tooltip("Robben, m/s. Gehoert zum Clip Robben (figur_bewegung.py, "
               + "ROBBEN_TEMPO) - wer es aendert, rechnet den Clip neu.")]
        public float robbenTempo = 0.55f;
        [Tooltip("So viele Grad je Sekunde dreht sich die Figur im Liegen hoechstens.")]
        public float drehTempo = 55f;
        [Tooltip("Im Anschlag darf die Kamera so weit von der Koerperrichtung "
               + "weg schauen, Grad. Wer weiter will, zieht den Koerper mit.")]
        public float blickGrenze = 38f;
        [Tooltip("Blickgrenze nach unten im Liegen (Grad). Steiler geht es mit "
               + "dem Kopf am Boden nicht.")]
        public float nickenUnten = 18f;
        [Tooltip("Blickgrenze nach oben im Liegen (Grad).")]
        public float nickenOben = 30f;
        [Tooltip("Sekunden fuers Hinlegen (Clip 0,9 s).")]
        public float hinlegenDauer = 0.9f;
        [Tooltip("Sekunden fuers Aufstehen (Clip 0,8 s).")]
        public float aufstehenDauer = 0.8f;
        [Tooltip("Im Liegen darf die Zielneigung den Oberkoerper hoechstens so weit drehen, Grad.")]
        public float neigungLiegen = 20f;

        [Header("Kamera und Eingabe")]
        [Tooltip("Sekunden, in denen die Kamera der Haltung folgt.")]
        public float kameraBlende = 0.35f;
        [Tooltip("Knopf (Touch, Gamepad B) so lange halten = hinlegen, Sekunden.")]
        public float haltenAb = 0.32f;

        public ref readonly Je Werte(RioHaltung h)
        {
            switch (h)
            {
                case RioHaltung.Hocken: return ref hocken;
                case RioHaltung.Liegen: return ref liegen;
                default: return ref stehen;
            }
        }

        static RioHaltungsWerte _da;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        /// <summary>Die Werte aus Resources, oder eingebaute, wenn die Datei fehlt.</summary>
        public static RioHaltungsWerte Da
        {
            get
            {
                if (_da == null)
                {
                    _da = Resources.Load<RioHaltungsWerte>(Name);
                    if (_da == null)
                    {
                        _da = CreateInstance<RioHaltungsWerte>();
                        _da.name = Name + " (eingebaut)";
                    }
                }
                return _da;
            }
        }
    }
}
