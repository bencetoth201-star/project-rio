using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>Schrift einer Website (aus den Schriften im Projekt).</summary>
    public enum RioNetSchrift
    {
        /// <summary>Barlow wie das Handy.</summary>
        Normal,
        /// <summary>Barlow Condensed fett, auch fuer Fliesstext (Schablone, Militaer).</summary>
        Schmal,
        /// <summary>Liberation Sans: die billige Standardschrift alter Websites.</summary>
        Billig,
    }

    /// <summary>Form der Flaechen und Knoepfe einer Website.</summary>
    public enum RioNetForm { Fase, Eckig, Rund }

    /// <summary>Muster hinter der Seite.</summary>
    public enum RioNetMuster { Keins, Tarn, Streifen, Punkte, Karo, Sterne }

    /// <summary>Was sich im Kopf der Seite bewegt (mehrere moeglich).</summary>
    [Flags]
    public enum RioNetEffekt
    {
        Keine = 0,
        Feuer = 1,
        Glitzer = 2,
        Grinser = 4,
        Matrix = 8,
        Neon = 16,
        Countdown = 32,
        Herzen = 64,
        Ticker = 128,
        Blinken = 256,
    }

    /// <summary>Seiten mit eigenem Inhalt (ohne Shop-Prefab), gebaut im Browser.</summary>
    public enum RioNetEigen { Keine, Banco, Casino, Wetter, Wallet }

    /// <summary>
    /// Eine Website im Ingame-Browser (RioWave oder Submundo): Adresse, Aussehen und Inhalt.
    /// Jede Seite ist absichtlich billig und anders - grelle Farben, Lauftext,
    /// Sticker, Besucherzaehler, Fake-Sterne. Neue Seite: Asset anlegen
    /// (Rio/Handy/Browser-Seite), in RioNetDaten → seiten eintragen.
    ///
    /// Inhalt: <see cref="seite"/> ist ein Prefab mit einer RioVollbildApp
    /// (Shop, Hehler, Wetten ...) - deren Logik (Kaufen, Banco, Inventar,
    /// Rang) bleibt unveraendert, die Seite gibt ihr nur Farben, Schrift und
    /// Rahmen. Ohne Prefab ist es eine einfache Fake-Seite (fake...).
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Browser-Seite", fileName = "Seite")]
    public class RioSiteTheme : ScriptableObject
    {
        [Header("Adresse")]
        [Tooltip("Ohne http://, z. B. www.armas-baratas.rio")]
        public string adresse = "www.neu.rio";
        [Tooltip("Kurzer Name (Lesezeichen, Tab).")]
        public string kurzName = "Neu";
        [Tooltip("Symbol des Handys fuer das Lesezeichen (Assets/RioHandy/Bilder/Symbole).")]
        public string symbol = "App_RioNet";
        [Tooltip("Inhalt mit Logik: Prefab einer RioVollbildApp. Leer: Fake-Seite.")]
        public RioVollbildApp seite;
        [Tooltip("Steht auf der Startseite unter den Lesezeichen.")]
        public bool lesezeichen = true;

        [Header("Inhalt und Bezahlen")]
        [Tooltip("Eigene Seite des Browsers (Banco, Casino, Wetter, Wallet) statt Shop-Prefab oder Fake.")]
        public RioNetEigen eigen;
        [Tooltip("Welche Zahlarten die Seite annimmt. Beim Kaufen waehlt man daraus.")]
        public RioZahlart zahlarten = RioZahlart.Banco;
        [Tooltip("Sauber: ohne Billig-Rahmen (Kopf, Lauftext, Werbung) - z. B. die Banco.")]
        public bool sauber;
        [Tooltip("Submundo: Kategorie-Kachel (Weapons, Drugs, Money, Data, Misc).")]
        public string kategorie = "";
        [Tooltip("Submundo: Zeile unter dem Namen in Verzeichnis und Suche.")]
        public string beschreibung = "";

        [Header("Kopf")]
        public string logo = "NEU!";
        public string slogan = "";
        [Tooltip("Bild im Kopf (optional, sonst nur Effekte).")]
        public Sprite kopfBild;
        [Tooltip("Lauftext unter dem Kopf (werden aneinandergehaengt).")]
        public string[] lauftexte = Array.Empty<string>();
        [Tooltip("Sticker (Stern mit Text), schraeg im Kopf.")]
        public string[] sticker = Array.Empty<string>();
        [Tooltip("Schraeglage des Logos in Grad.")]
        public float schraeg = -3f;

        [Header("Farben")]
        [Tooltip("Farben fuer den Inhalt (Karten, Text, Knoepfe der App).")]
        public RioVollbild.Farben farben = new RioVollbild.Farben();
        [Tooltip("Knoepfe und Preise (Akzent).")]
        public Color akzent = Color.red;
        [Tooltip("Kopf: Verlauf von kopf nach kopf2.")]
        public Color kopf = Color.black, kopf2 = Color.gray;
        public Color logoFarbe = Color.yellow, logoRand = Color.black;
        public Color sloganFarbe = Color.white;
        [Tooltip("Lauftext-Leiste.")]
        public Color lauf = Color.yellow, laufText = Color.black;
        [Tooltip("Farbe des Musters hinter der Seite.")]
        public Color musterFarbe = new Color(1f, 1f, 1f, 0.1f);
        [Tooltip("Kante um Flaechen und Knoepfe (Alpha 0: keine).")]
        public Color rand = new Color(0f, 0f, 0f, 0f);

        [Header("Schrift und Form")]
        public RioNetSchrift schrift = RioNetSchrift.Normal;
        public bool grossbuchstaben;
        public bool kursiv;
        [Tooltip("Weicher Schatten unter der Schrift (auf hellen Seiten aus).")]
        public bool schatten = true;
        public RioNetForm form = RioNetForm.Fase;

        [Header("Effekte")]
        public RioNetMuster muster = RioNetMuster.Keins;
        public RioNetEffekt effekte = RioNetEffekt.Blinken;

        [Header("Zaehler und Sterne")]
        [Tooltip("Besucher vor dem ersten Besuch.")]
        public int besucher = 1337;
        [Range(0f, 5f)] public float sterne = 4.9f;
        public int bewertungen = 3;

        [Header("Pop-ups")]
        [Range(0f, 1f), Tooltip("Wie oft ein Pop-up kommt (je Fenster von popupAbstand Sekunden).")]
        public float popupChance = 0.5f;
        [Tooltip("Abstand in Sekunden: frühestens x, spaetestens y.")]
        public Vector2 popupAbstand = new Vector2(8f, 15f);

        [Header("Werbung und Links")]
        [Tooltip("Fuer diese Seiten wirbt die Seite (Banner am Rand). Leer: zufaellig.")]
        public RioSiteTheme[] werbung = Array.Empty<RioSiteTheme>();
        [Tooltip("Text auf Bannern dieser Seite (bei anderen Seiten).")]
        public string bannerText = "JETZT KLICKEN!!!";

        [Header("Fake-Seite (ohne Inhalt)")]
        public string fakeTitel;
        [TextArea(3, 8)] public string fakeText;
        public string fakeKnopf;
        [Tooltip("Der Knopf fuehrt hierhin (leer: nur Meldung).")]
        public RioSiteTheme fakeZiel;
        public string fakeMeldung = "Nothing happened. Obviously.";

        public string Url => "http://" + adresse + "/";

        /// <summary>Gleiche Adresse (ohne http, www, Schraegstrich, Gross/klein)?</summary>
        public bool Passt(string a) => Normal(a) == Normal(adresse);

        public static string Normal(string a)
        {
            if (string.IsNullOrEmpty(a)) return "";
            a = a.Trim().ToLowerInvariant();
            if (a.StartsWith("http://")) a = a.Substring(7);
            else if (a.StartsWith("https://")) a = a.Substring(8);
            if (a.StartsWith("www.")) a = a.Substring(4);
            return a.TrimEnd('/');
        }
    }
}
