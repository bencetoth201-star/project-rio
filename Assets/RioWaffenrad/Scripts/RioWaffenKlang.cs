using UnityEngine;

namespace Rio.Waffenrad
{
    /// <summary>
    /// Der Schuss einer Waffe in Schichten (gespielt von Rio.Kampf.RioWaffenAudio):
    ///
    /// - knall: der Schuss selbst (Transient und Koerper der Aufnahme), 0 bis
    ///   hallAb + Ueberblendung; mehrere Varianten, nie zweimal dieselbe.
    /// - koerper: tiefer Druck (Tiefpass der Aufnahme) - Gewicht; bei der
    ///   schweren Pistole lauter und tiefer.
    /// - hall: der Nachhall ab hallAb (blendet ein, wo der Knall ausblendet),
    ///   aus einer ANDEREN Variante als der Knall - so klingt kein Schuss
    ///   wie der vorige. Traegt weiter (hallWeite): von fern hoert man
    ///   vor allem ihn.
    /// - huelse: optional, klimpert verzoegert (die Huelsen-Physik spielt
    ///   sonst ihren eigenen Ton).
    ///
    /// Jeder Schuss streut Tonhoehe und Lautstaerke um streuung (5 %).
    /// Gebaut von Tools → Rio → Waffen-Klaenge bauen.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Waffen-Klang", fileName = "Klang")]
    public class RioWaffenKlang : ScriptableObject
    {
        [Header("Schichten (Varianten)")]
        public AudioClip[] knall;
        public AudioClip[] koerper;
        public AudioClip[] hall;
        public AudioClip[] huelse;

        [Header("Mischung")]
        [Range(0f, 1.5f)] public float lautstaerke = 1f;
        [Range(0f, 1.5f)] public float koerperLaut = 0.5f;
        [Range(0f, 1.5f)] public float hallLaut = 0.8f;
        [Range(0f, 1f)] public float huelseLaut = 0.25f;
        [Tooltip("Grund-Tonhoehe: unter 1 tiefer und schwerer (schwere Pistole, MG).")]
        [Range(0.5f, 1.5f)] public float tonhoehe = 1f;
        [Tooltip("Zufall je Schuss fuer Tonhoehe und Lautstaerke (0,05 = +-5 %).")]
        [Range(0f, 0.2f)] public float streuung = 0.05f;

        [Header("Zeit und Raum")]
        [Tooltip("Ab hier (Sekunden nach dem Knall) setzt der Hall ein.")]
        public float hallAb = 0.28f;
        [Tooltip("Bei schneller Folge (MG) hoechstens alle so viele Sekunden ein neuer Hall.")]
        public float hallAbstand = 0.16f;
        [Tooltip("So lange nach dem Schuss klimpert die Huelse.")]
        public float huelseAb = 0.35f;
        [Tooltip("Bis hier hoert man den Knall (Meter).")]
        public float knallWeite = 140f;
        [Tooltip("Bis hier hoert man den Hall (Meter).")]
        public float hallWeite = 320f;
    }
}
