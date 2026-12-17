using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>Was ein Pop-up Gemeines tut. Nie Spielstand oder Geld, X und Zurueck schliessen immer.</summary>
    public enum RioNetTrick { Keiner, XFlieht, ZweitesPopup, Beben, NeuLaden, Download }

    /// <summary>
    /// Ein Ingame-Internet: RioWave (oeffentlich, billig, Werbung) oder
    /// Submundo (privat, .sub, ruhig). Suchmaschine der Startseite, alle
    /// Websites, Pop-ups, Schlagzeilen. Haengt am Browser-Prefab
    /// (App_RioWave / App_Submundo); eingerichtet von
    /// Tools → Rio → Handy → RioWave und Submundo einrichten.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Browser-Daten", fileName = "RioWave")]
    public class RioNetDaten : ScriptableObject
    {
        [Serializable]
        public class Popup
        {
            public string titel = "GEWONNEN!!!";
            [TextArea(2, 5)] public string text = "";
            public string knopf = "JETZT ABHOLEN";
            [Tooltip("Der Knopf oeffnet diese Seite (leer: nur Meldung).")]
            public RioSiteTheme ziel;
            public Color farbe = Color.yellow, farbe2 = Color.red, kopf = Color.blue, textFarbe = Color.black;
            [Tooltip("Wackelt das Fenster?")]
            public bool wackeln;
            [Tooltip("Gemeiner Trick (nie Spielstand oder Geld): X flieht, zweites Pop-up, Bildschirm bebt, Seite laedt neu, Download haengt.")]
            public RioNetTrick trick;
        }

        /// <summary>Bestand: alter RioNet-Stand (wird wie RioWave gezeigt).</summary>
        public enum Profil { Bestand, RioWave, Submundo }
        public Profil profil;
        public Sprite marke;

        [Header("Startseite (Suchmaschine)")]
        public string suchmaschine = "Achei!";
        public string startAdresse = "www.achei.rio";
        public string startSlogan = "The search engine that finds stuff. Sometimes.";
        [Tooltip("Buchstaben-Farben des Logos (wiederholt).")]
        public Color[] logoFarben = { Color.blue, Color.red, Color.yellow, Color.green };
        public string[] suchVorschlaege = Array.Empty<string>();

        [Header("Seiten")]
        public RioSiteTheme[] seiten = Array.Empty<RioSiteTheme>();

        [Header("Pop-ups und Nachrichten")]
        public Popup[] popups = Array.Empty<Popup>();
        [Tooltip("Lauftext auf der Startseite.")]
        public string[] schlagzeilen = Array.Empty<string>();

        [Header("Laden")]
        [Tooltip("Ladezeit in Sekunden (zufaellig dazwischen).")]
        public Vector2 ladeZeit = new Vector2(0.3f, 0.8f);
        [Range(0f, 1f), Tooltip("Wie oft eine Seite langsam laedt.")]
        public float langsamChance = 0.15f;
        [Tooltip("Zusaetzliche Zeit, wenn langsam.")]
        public Vector2 langsamZeit = new Vector2(1.0f, 1.8f);

        public RioSiteTheme Seite(string adresse)
        {
            if (seiten == null) return null;
            foreach (var s in seiten)
                if (s != null && s.Passt(adresse)) return s;
            return null;
        }

        public bool IstStart(string adresse) =>
            string.IsNullOrEmpty(RioSiteTheme.Normal(adresse)) || RioSiteTheme.Normal(adresse) == RioSiteTheme.Normal(startAdresse);
    }
}
