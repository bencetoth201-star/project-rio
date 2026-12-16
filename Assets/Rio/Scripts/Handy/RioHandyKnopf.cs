using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Etwas zum Antippen im Handy. Das Handy prueft selbst, was getroffen
    /// ist (Finger, Maus), und fuehrt den Fokus mit Pad und Pfeiltasten
    /// von Knopf zu Knopf - es braucht kein EventSystem. Was beim Druecken
    /// passiert, haengt die App in Code an (<see cref="Gedrueckt"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public class RioHandyKnopf : MonoBehaviour
    {
        /// <summary>Getippt, geklickt oder mit A / Enter bestaetigt.</summary>
        public event Action Gedrueckt;

        [Tooltip("Mit Pad und Pfeiltasten anwaehlbar.")]
        public bool fokussierbar = true;

        [Tooltip("Optional: die Flaeche, die beim Druecken kurz aufleuchtet.")]
        public Graphic flaeche;

        [Tooltip("Frei fuer die App, z.B. welcher Eintrag einer Liste.")]
        public int index;

        [Tooltip("Frei fuer die App, z.B. welcher Kontakt.")]
        public UnityEngine.Object ziel;

        public RectTransform Rt => (RectTransform)transform;

        public void Druecken() => Gedrueckt?.Invoke();

        /// <summary>Alle Zuhoerer weg (beim Neubau einer Liste).</summary>
        public void Leeren() => Gedrueckt = null;
    }
}
