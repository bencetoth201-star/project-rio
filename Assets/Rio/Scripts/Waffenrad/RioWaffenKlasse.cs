namespace Rio.Waffenrad
{
    /// <summary>
    /// Die Felder des Waffenrads, im Uhrzeigersinn ab oben.
    ///
    /// Die Zahl ist zugleich die Stelle im Rad: Nahkampf steht oben,
    /// Pistole rechts daneben und so weiter. Wer die Reihenfolge aendert,
    /// dreht das Rad mit - und die Waffendateien, denn sie speichern die
    /// Zahl. Neue Klassen deshalb nur hinten anhaengen: Schwer (das
    /// Maschinengewehr) kam im Dezember als neuntes Feld dazu und steht
    /// links neben Nahkampf.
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
        Schwer = 8,
    }

    public static class RioWaffenKlassen
    {
        public const int Anzahl = 9;

        static readonly string[] Namen =
        {
            "Nahkampf", "Pistole", "SMG", "Gewehr",
            "Schrotflinte", "Scharfschütze", "Wurfwaffe", "Spezial", "Schwer",
        };

        /// <summary>Name fuer die Anzeige, mit Umlaut.</summary>
        public static string Name(RioWaffenKlasse k) => Namen[(int)k];
    }
}
