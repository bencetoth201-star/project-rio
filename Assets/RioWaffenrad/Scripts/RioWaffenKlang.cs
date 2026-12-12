using UnityEngine;

namespace Rio.Waffenrad
{
    /// <summary>
    /// Der Schuss einer Waffe in Schichten (gespielt von Rio.Kampf.RioWaffenAudio),
    /// aus einer echten Aufnahme je Waffe:
    ///
    /// - knall: der Schuss. Einzelfeuer: die ganze Aufnahme mit ihrem
    ///   Nachhall. Dauerfeuer: nur der Anfang bis hallAb + Ueberblendung.
    ///   Mehrere Varianten, nie zweimal dieselbe hintereinander.
    /// - koerper: optional, tiefer Druck unter dem Knall (derzeit leer).
    /// - hall: nur bei Dauerfeuer - der Ausklang ab hallAb (blendet ein, wo
    ///   der Knall ausblendet), hoechstens alle hallAbstand Sekunden, damit
    ///   er sich in der Salve nicht stapelt. Traegt weiter (hallWeite).
    /// - mechanik: optional, echt aufgenommen, mechanikAb nach dem Schuss -
    ///   Pumpen (Schrot), Kammerverschluss (Sniper).
    ///
    /// Jeder Schuss streut Tonhoehe und Lautstaerke leicht um streuung.
    /// Gebaut von Tools → Rio → Waffen-Klaenge bauen.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Waffen-Klang", fileName = "Klang")]
    public class RioWaffenKlang : ScriptableObject
    {
        [Header("Schichten (Varianten)")]
        public AudioClip[] knall;
        public AudioClip[] koerper;
        public AudioClip[] hall;
        public AudioClip[] mechanik;

        [Header("Mischung")]
        [Range(0f, 1.5f)] public float lautstaerke = 1f;
        [Range(0f, 1.5f)] public float koerperLaut = 0.5f;
        [Range(0f, 1.5f)] public float hallLaut = 0.8f;
        [Range(0f, 1f)] public float mechanikLaut = 0.6f;
        [Tooltip("Grund-Tonhoehe der Aufnahme (1 = wie aufgenommen).")]
        [Range(0.5f, 1.5f)] public float tonhoehe = 1f;
        [Tooltip("Zufall je Schuss fuer Tonhoehe und Lautstaerke (0,03 = +-3 %).")]
        [Range(0f, 0.2f)] public float streuung = 0.05f;

        [Header("Zeit und Raum")]
        [Tooltip("Ab hier (Sekunden nach dem Knall) setzt der Hall ein.")]
        public float hallAb = 0.28f;
        [Tooltip("Bei schneller Folge (MG) hoechstens alle so viele Sekunden ein neuer Hall.")]
        public float hallAbstand = 0.16f;
        [Tooltip("So lange nach dem Schuss kommt die Mechanik (Pumpen, Verschluss).")]
        public float mechanikAb = 0.4f;
        [Tooltip("Bis hier hoert man den Knall (Meter).")]
        public float knallWeite = 140f;
        [Tooltip("Bis hier hoert man den Hall (Meter).")]
        public float hallWeite = 320f;
    }
}
