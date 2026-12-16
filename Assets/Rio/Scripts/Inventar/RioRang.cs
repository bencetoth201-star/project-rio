using System;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// Gang-Rang des Spielers, vorerst nur eine Stufe in einer festen
    /// Reihe. Das HUD zeigt ihn unter der Minimap. Sinkt um 1, wenn eine
    /// Premium-Waffe bei der Gang zurueckgekauft wird (RioGang).
    /// </summary>
    public static class RioRang
    {
        public static readonly string[] Namen = { "Olheiro", "Vapor", "Soldado", "Gerente", "Frente", "Dono" };
        const int StartStufe = 2;

        public static int Stufe { get; private set; } = StartStufe;
        public static string Name => Namen[Mathf.Clamp(Stufe, 0, Namen.Length - 1)];
        public static event Action Geaendert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Stufe = StartStufe;
            Geaendert = null;
        }

        public static void Setzen(int stufe)
        {
            stufe = Mathf.Clamp(stufe, 0, Namen.Length - 1);
            if (stufe == Stufe) return;
            Stufe = stufe;
            Geaendert?.Invoke();
        }

        public static void Absteigen() => Setzen(Stufe - 1);
        public static void Aufsteigen() => Setzen(Stufe + 1);
    }
}
