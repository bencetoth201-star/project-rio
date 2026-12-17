using Rio.Ui;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Basis fuer Handy-Apps im Vollbild (<see cref="RioVollbild"/>), die
    /// "PhoneApp" der Shops. Prefab: ein leeres RectTransform mit der App
    /// als Komponente; die Oberflaeche baut die App beim ersten Oeffnen im
    /// Code (wie die uebrigen Handy-Apps). Eingetragen in RioHandyMittel →
    /// Apps → vollbild (macht Tools → Rio → Handy → Shop-Apps einrichten).
    ///
    /// Tippbar ist alles mit <see cref="RioHandyKnopf"/> (Gedrueckt), Listen
    /// schieben mit <see cref="RioHandyListe"/> - beides wie im Handy.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public abstract class RioVollbildApp : MonoBehaviour
    {
        /// <summary>Das Vollbild, in dem die App laeuft.</summary>
        protected RioVollbild Host { get; private set; }

        public RectTransform Rt => (RectTransform)transform;

        /// <summary>Name in der Leiste oben.</summary>
        public virtual string Titel => name;

        /// <summary>Zweite Zeile in der Leiste (klein).</summary>
        public virtual string Unterzeile => "";

        /// <summary>Akzentfarbe (Linie unter der Leiste, Fokusrahmen).</summary>
        public virtual Color Akzent => RioUi.T.blatt;

        /// <summary>Eigene Farben fuer Rueckfragen und Meldungen (null: Standard gruen-braun).</summary>
        public virtual RioVollbild.FrageStil Stil => null;

        /// <summary>Wohin der Fokus (Pad, Pfeile) beim Oeffnen springt.</summary>
        public virtual RioHandyKnopf StartFokus => null;

        /// <summary>Einmal, beim ersten Oeffnen: Oberflaeche bauen.</summary>
        public void Anmelden(RioVollbild host)
        {
            Host = host;
            Einrichten();
        }

        /// <summary>Oberflaeche bauen (unter Rt, das den Inhalt des Vollbilds fuellt).</summary>
        protected abstract void Einrichten();

        /// <summary>Bei jedem Oeffnen (Daten frisch zeigen).</summary>
        public virtual void Zeigen() { }

        /// <summary>Beim Schliessen.</summary>
        public virtual void Verbergen() { }

        /// <summary>Jedes Bild, solange offen.</summary>
        public virtual void Jedesbild() { }

        /// <summary>Zurueck: true, wenn die App es selbst erledigt (Unterseite zu); sonst geht das Vollbild zu.</summary>
        public virtual bool Zurueck() => false;

        /// <summary>Reiter wechseln (Q/E, LB/RB): -1 links, +1 rechts.</summary>
        public virtual void Reiter(int richtung) { }

        /// <summary>Schirm gedreht oder Fenstergroesse anders: neu anordnen.</summary>
        public virtual void GroesseGeaendert() { }

        // ------------------------------------------------ Browser (RioNet)

        /// <summary>Eigene Kopfleiste statt der des Vollbilds (Browser): der Inhalt reicht bis oben.</summary>
        public virtual bool EigeneLeiste => false;

        /// <summary>Ziel beim Oeffnen (Lesezeichen im Homescreen: Adresse der Website), vor <see cref="Zeigen"/>.</summary>
        public virtual void Ziel(string adresse) { }

        /// <summary>Zaehlt dieser Knopf der App gerade (Pop-up offen: nur seine)?</summary>
        public virtual bool KnopfErlaubt(RioHandyKnopf k) => true;

        /// <summary>Darf diese Liste gerade geschoben werden?</summary>
        public virtual bool ListeErlaubt(RioHandyListe l) => true;

        /// <summary>Laeuft gerade etwas, das nicht gestoert werden darf (Detailseite, Kauf)? Dann keine Pop-ups.</summary>
        public virtual bool Beschaeftigt => false;

        /// <summary>
        /// Einmal beim Spielstart, am Prefab (nicht an einer Instanz): aus dem
        /// Gespeicherten wiederherstellen, was ohne offene App gilt (Marker
        /// auf der Karte, Treffpunkt). Nur Daten und statische Dinge anfassen.
        /// </summary>
        public virtual void Hintergrund() { }
    }
}
