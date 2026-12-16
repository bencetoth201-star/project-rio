using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Ein Kontakt im Handy: Name, Bild, Nummer, der Anruf, der laeuft,
    /// wenn man ihn anruft, und der Chatverlauf zu Spielbeginn.
    ///
    /// Neuer Kontakt ohne Code: Projektfenster → Create → Rio → Handy →
    /// Kontakt, ausfuellen, in Resources/RioHandyMittel unter „Kontakte"
    /// eintragen. Missionen schicken Nachrichten und rufen an ueber
    /// <see cref="RioHandyEreignisse"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Kontakt", fileName = "Kontakt")]
    public class RioKontakt : ScriptableObject
    {
        [Serializable]
        public struct Zeile
        {
            [Tooltip("Von mir (rechts) statt vom Kontakt (links).")]
            public bool ich;
            [TextArea(1, 3)] public string text;
        }

        public string anzeigeName = "Kontakt";
        [Tooltip("Eine Zeile unter dem Namen, z.B. Cousin, Werkstatt.")]
        public string beschreibung;
        public string nummer = "+55 21 9 0000-0000";
        public Sprite bild;
        public Color farbe = new Color(0.18f, 0.37f, 0.24f);

        [Tooltip("Laeuft, wenn man diesen Kontakt anruft. Leer: niemand geht ran.")]
        public RioDialog anrufDialog;

        [Tooltip("Wenn ER anruft (Testanruf, Missionen ohne eigenen Dialog).")]
        public RioDialog eingehenderDialog;

        [Tooltip("Chatverlauf zu Spielbeginn, aelteste Nachricht zuerst.")]
        public Zeile[] verlauf = Array.Empty<Zeile>();

        [Tooltip("Was der Kontakt fuer den Spieler tun kann (Hacker, Fahrer, Arzt, Anwalt). Leer: nichts.")]
        public RioFaehigkeit faehigkeit;

        [Tooltip("Platzhalter: Bild und Texte aus Code. Aus, sobald echte da sind.")]
        public bool istPlatzhalter = true;
    }
}
