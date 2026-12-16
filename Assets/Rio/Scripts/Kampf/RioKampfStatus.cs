using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Was das HUD ueber die Waffe in der Hand wissen muss. Die Figur
    /// meldet sich damit an (RioFigurWaffenwahl); das HUD kennt die Figur
    /// nicht.
    /// </summary>
    public interface IRioKampfStatus
    {
        /// <summary>Die Wurzel der Figur - Treffer mit dieser Quelle sind die eigenen.</summary>
        Transform Wurzel { get; }
        RioWaffenDaten Waffe { get; }
        RioFeuermodus Feuermodus { get; }
        bool Schusswaffe { get; }
        bool Nahkampf { get; }
        bool Zielt { get; }
        bool ImFernrohr { get; }
        bool Wechselt { get; }
        int Magazin { get; }
        int MagazinGroesse { get; }
        int Reserve { get; }
        bool Laedt { get; }
        float LadeAnteil { get; }
        /// <summary>Streuung in Grad, fuer die Luecke im Fadenkreuz.</summary>
        float Streuung { get; }

        // ---- Haltungen, MG, Scharfschuetze

        RioHaltung Haltung { get; }
        /// <summary>Wie leicht die Figur zu treffen ist, 1 im Stand - fuer spaeteren NPC-Beschuss.</summary>
        float Treffbar { get; }
        /// <summary>Wann das Aufstehen zuletzt am fehlenden Platz scheiterte (Time.time).</summary>
        float KeinPlatzSeit { get; }
        /// <summary>Hitze des Laufs, 0 bis 1. Nur Waffen mit Hitze, sonst 0.</summary>
        float Hitze { get; }
        bool HatHitze { get; }
        bool Ueberhitzt { get; }
        /// <summary>Luft zum Anhalten, 0 bis 1. Nur Waffen, die wackeln.</summary>
        float Atem { get; }
        bool HatAtem { get; }
        bool AtemAn { get; }
        /// <summary>Zoomstufe im Zielfernrohr, ab 0, und wie viele es gibt.</summary>
        int ZoomStufe { get; }
        int ZoomStufen { get; }
    }

    public static class RioKampfStatus
    {
        /// <summary>Der Spieler, oder null.</summary>
        public static IRioKampfStatus Spieler;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => Spieler = null;
    }
}
