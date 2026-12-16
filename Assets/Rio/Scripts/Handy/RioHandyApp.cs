using System.Collections.Generic;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Grundlage jeder App. Eine App ist ein Prefab: die Wurzel fuellt die
    /// Seite zwischen Status- und Navigationsleiste, darunter liegt ihre
    /// Oberflaeche. Das Handy legt sie beim ersten Oeffnen an und behaelt
    /// sie; aktiv ist sie nur, solange sie zu sehen ist.
    ///
    /// Eine neue App:
    ///
    ///     public class RioAppNotizen : RioHandyApp
    ///     {
    ///         protected override void Einrichten() { /* Knoepfe verdrahten */ }
    ///         public override void Zeigen() { /* Inhalt auffrischen */ }
    ///     }
    ///
    /// Prefab bauen (am einfachsten wie die anderen mit einer statischen
    /// Methode Bauen(RioHandyBau) und dem Menue Tools → Rio → Handy → Alles
    /// einrichten) und in Resources/RioHandyMittel unter „Apps" eintragen.
    ///
    /// Bedienung kommt vom Handy: es prueft Finger und Maus gegen die
    /// <see cref="RioHandyKnopf"/>-Knoepfe der App und fuehrt mit Pad und
    /// Pfeiltasten den Fokus. Zurueck (B, Escape, Android-Zurueck, Pfeil
    /// oben links) fragt erst die App (<see cref="Zurueck"/>), etwa um eine
    /// Unterseite zu schliessen; sonst geht es zum Homescreen.
    ///
    /// Pro Bild keine Speicheranforderung: Texte nur neu setzen, wenn sich
    /// etwas geaendert hat.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public abstract class RioHandyApp : MonoBehaviour
    {
        [Tooltip("Name der App (Kopfzeile, Meldungen).")]
        public string titel;

        [Tooltip("Pfeil oben links (RioHandyBau.Kopf); fuehrt zu Zurueck.")]
        public RioHandyKnopf zurueckKnopf;

        [Tooltip("Titel in der Kopfzeile.")]
        public UnityEngine.UI.Text kopfTitel;

        public RioHandy Handy { get; private set; }
        public RectTransform Rt => (RectTransform)transform;
        public CanvasGroup Gruppe { get; private set; }

        /// <summary>Wie weit die App zu sehen ist, 0 bis 1 (setzt das Handy).</summary>
        public float Sichtbar { get; set; }

        /// <summary>Soll gerade zu sehen sein (setzt das Handy).</summary>
        public bool Vorn { get; set; }

        readonly List<RioHandyKnopf> _knoepfe = new List<RioHandyKnopf>();
        bool _knoepfeNeu = true;

        internal void Anmelden(RioHandy handy)
        {
            Handy = handy;
            Gruppe = GetComponent<CanvasGroup>();
            if (Gruppe == null) Gruppe = gameObject.AddComponent<CanvasGroup>();
            if (zurueckKnopf != null) zurueckKnopf.Gedrueckt += () => Handy.Zurueck();
            Einrichten();
        }

        /// <summary>Einmal nach dem Anlegen: Knoepfe verdrahten.</summary>
        protected virtual void Einrichten() { }

        /// <summary>Jedes Mal, wenn die App nach vorn kommt.</summary>
        public virtual void Zeigen() { }

        /// <summary>Wenn sie geht (anderes App, Homescreen, Handy zu).</summary>
        public virtual void Verbergen() { }

        /// <summary>Jedes Bild, solange sie vorn ist.</summary>
        public virtual void Jedesbild() { }

        /// <summary>Zurueck gedrueckt. true: selbst erledigt (Unterseite zu).</summary>
        public virtual bool Zurueck() => false;

        /// <summary>Ein Tippen an dieser Stelle (Bildschirm-Pixel), vor den Knoepfen. true: erledigt.</summary>
        public virtual bool Tippen(Vector2 schirm) => false;

        /// <summary>Rechter Stick mit Fokus auf diesem Knopf. true: die App nimmt ihn (Karte).</summary>
        public virtual bool Stick(RioHandyKnopf fokus, Vector2 wert) => false;

        /// <summary>
        /// Ein Finger (oder die Maus) beginnt hier zu ziehen (Bildschirm-Pixel).
        /// true: die App nimmt das Ziehen (Karte verschieben, Kamera drehen);
        /// sonst schiebt das Handy eine Liste oder wischt sich zu.
        /// </summary>
        public virtual bool ZiehenAn(Vector2 schirm) => false;

        /// <summary>Weg seit dem letzten Bild, in Leinwand-Einheiten (y nach oben).</summary>
        public virtual void Ziehen(Vector2 schritt) { }

        public virtual void ZiehenEnde() { }

        /// <summary>Welcher Knopf den Fokus bekommt, wenn die App vorn ist.</summary>
        public virtual RioHandyKnopf StartFokus => null;

        /// <summary>Alle sichtbaren Knoepfe der App.</summary>
        public List<RioHandyKnopf> Knoepfe
        {
            get
            {
                // Nur mit aktiver Seite zaehlen: sonst waere die Liste leer
                if (_knoepfeNeu && gameObject.activeInHierarchy)
                {
                    GetComponentsInChildren(false, _knoepfe);
                    _knoepfeNeu = false;
                }
                return _knoepfe;
            }
        }

        /// <summary>Nach jedem Umbau rufen (Liste neu, Unterseite auf/zu).</summary>
        protected void KnoepfeNeu()
        {
            _knoepfeNeu = true;
            if (Handy != null) Handy.FokusPruefen();
        }

        /// <summary>
        /// Alle Kinder weg (Liste neu bauen). Erst aus, dann zerstoert: so
        /// zaehlen sie schon in diesem Bild nicht mehr als Knoepfe.
        /// </summary>
        protected static void Leeren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                Destroy(c);
            }
        }
    }
}
