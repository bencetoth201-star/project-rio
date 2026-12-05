namespace Rio.Waffenrad
{
    /// <summary>
    /// Die acht Felder des Waffenrads, im Uhrzeigersinn ab oben.
    ///
    /// Die Zahl ist zugleich die Stelle im Rad: Nahkampf steht oben,
    /// Pistole rechts oben und so weiter. Wer die Reihenfolge aendert,
    /// dreht das Rad mit.
    /// </summary>
    public enum RioWaffenKlasse
    {
        Nahkampf = 0,
        Pistole = 1,
        SMG = 2,
        Gewehr = 3,
        Schrotflinte = 4,
        Scharfschuetze = 5,
        Wurfwaffe = 6,
        Spezial = 7,
    }

    public static class RioWaffenKlassen
    {
        public const int Anzahl = 8;

        static readonly string[] Namen =
        {
            "Nahkampf", "Pistole", "SMG", "Gewehr",
            "Schrotflinte", "Scharfschütze", "Wurfwaffe", "Spezial",
        };

        /// <summary>Name fuer die Anzeige, mit Umlaut.</summary>
        public static string Name(RioWaffenKlasse k) => Namen[(int)k];
    }
}
