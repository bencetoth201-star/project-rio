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
    }

    public static class RioKampfStatus
    {
        /// <summary>Der Spieler, oder null.</summary>
        public static IRioKampfStatus Spieler;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => Spieler = null;
    }
}
