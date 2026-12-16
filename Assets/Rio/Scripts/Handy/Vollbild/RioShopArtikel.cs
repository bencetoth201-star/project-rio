using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Ein Artikel in einer Vollbild-App (Shop, Immobilie, Profil, Waffe):
    /// Name, Preis, Bild, Kategorie, Rang. Je App gibt es eine Unterklasse
    /// mit ihren eigenen Feldern; alle liegen als Datei unter
    /// Assets/Rio/Daten/Shops/ und stehen im Katalog der App
    /// (<see cref="RioShopKatalog"/>).
    ///
    /// Neuer Artikel ohne Code: im Ordner der App Rechtsklick → Create →
    /// Rio → Shop → ..., Felder ausfuellen, die Datei im Katalog unter
    /// „Artikel" eintragen.
    ///
    /// Ohne Bild zeigt die App ein gerechnetes Platzhalterbild mit dem
    /// Schild PLATZHALTER (<see cref="RioShopBilder"/>).
    /// </summary>
    public abstract class RioShopArtikel : ScriptableObject
    {
        [Header("Anzeige")]
        [Tooltip("Eindeutige Kennung fuers Speichern. Leer: der Dateiname. Nach dem ersten Kauf nicht mehr aendern.")]
        public string id;

        public string anzeigeName = "Artikel";

        [Tooltip("Preis in R$ (zieht RioGeld ab).")]
        public int preis = 100;

        [Tooltip("Bild in Raster und Details. Leer: gerechneter Platzhalter.")]
        public Sprite bild;

        [Tooltip("Ist das Bild nur ein Platzhalter? Dann steht PLATZHALTER darauf.")]
        public bool bildIstPlatzhalter = true;

        [Tooltip("Farbe des Platzhalterbilds (und der Anprobe bei Kleidung).")]
        public Color farbe = new Color(0.37f, 0.61f, 0.38f);

        [Tooltip("Index in den Kategorien des Katalogs (Reiter oben).")]
        public int kategorie;

        [Tooltip("Ab diesem Gang-Rang kaufbar (RioRang.Stufe, 0 = Olheiro). 0: immer.")]
        public int rangNoetig;

        [TextArea(2, 4)] public string beschreibung = "";

        /// <summary>Kennung zum Speichern: id oder der Dateiname.</summary>
        public string Id => string.IsNullOrEmpty(id) ? name : id;

        /// <summary>Welche Form das Platzhalterbild zeigt.</summary>
        public virtual RioPlatzhalterForm PlatzhalterForm => RioPlatzhalterForm.Kiste;

        /// <summary>Bild fuer Raster und Details: das eigene oder der Platzhalter.</summary>
        public Sprite Bild => bild != null ? bild : RioShopBilder.Platzhalter(this);

        /// <summary>Wie <see cref="Bild"/>, der Platzhalter aber in doppelter Aufloesung (Detailseite).</summary>
        public Sprite BildGross => bild != null ? bild : RioShopBilder.Platzhalter(this, true);

        /// <summary>Zeigt die App das Schild PLATZHALTER?</summary>
        public bool ZeigtPlatzhalter => bild == null || bildIstPlatzhalter;
    }

    /// <summary>Formen fuer gerechnete Platzhalterbilder.</summary>
    public enum RioPlatzhalterForm { Kiste, Oberteil, Hose, Schuh, Accessoire, Haus, Person, Waffe, Munition, Weste, Smg, Gewehr }
}
