using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Apps im Vollbild (Shops, Dezember): Steht in RioHandyMittel bei einer
    /// App „vollbild" statt „prefab", oeffnet das Antippen des Symbols die
    /// App ueber den ganzen Schirm (<see cref="RioVollbild"/>). Das Handy
    /// bleibt dabei offen (seine Sperren gelten weiter), nur der Rahmen
    /// blendet aus, und die Eingabe gehoert dem Vollbild.
    /// </summary>
    public partial class RioHandy
    {
        RioVollbild _vollbild;
        CanvasGroup _halterGruppe;

        /// <summary>Ist die Oberflaeche des Handys gerade aktiv (auch beim Zuklappen)?</summary>
        public bool UiAktiv => _ui != null && _ui.activeSelf;

        void VollbildAnlegen()
        {
            _halterGruppe = _halter.gameObject.GetComponent<CanvasGroup>();
            if (_halterGruppe == null) _halterGruppe = _halter.gameObject.AddComponent<CanvasGroup>();
            _vollbild = RioVollbild.Anlegen(transform);

            // Gespeichertes wiederherstellen (eigene Haeuser, Treffpunkt), auch ohne offene App;
            // je Prefab einmal (alle Lesezeichen teilen sich den Browser, der
            // dasselbe fuer die Apps hinter seinen Websites tut)
            var schon = new System.Collections.Generic.HashSet<RioVollbildApp>();
            foreach (var e in Mittel.apps)
                if (e != null && e.vollbild != null && !(e.vollbild is RioAppBrowser)) HintergrundEinmal(e.vollbild, schon);
            foreach (var e in Mittel.apps)
                if (e != null && e.vollbild is RioAppBrowser b && schon.Add(b))
                    foreach (var seite in b.SeitenApps()) HintergrundEinmal(seite, schon);
        }

        static void HintergrundEinmal(RioVollbildApp vorlage, System.Collections.Generic.HashSet<RioVollbildApp> schon)
        {
            if (vorlage == null || !schon.Add(vorlage)) return;
            try
            {
                vorlage.Hintergrund();
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void VollbildOeffnen(RioVollbildApp vorlage, string adresse = null)
        {
            if (_vollbild == null || vorlage == null) return;
            if (!_offen) Oeffnen();
            ZeigerAbbrechen();
            _vollbild.Oeffnen(vorlage, adresse);
        }

        /// <summary>
        /// Den Ingame-Browser (RioNet) mit dieser Adresse oeffnen, z. B. aus
        /// einer Nachricht oder Mission. Leer: Startseite. false: kein Browser.
        /// </summary>
        public bool WebOeffnen(string adresse)
        {
            if (AnrufLaeuft) return false;
            foreach (var e in Mittel.apps)
            {
                if (e?.vollbild is not RioAppBrowser browser || browser.Privat) continue;
                VollbildOeffnen(e.vollbild, adresse ?? "");
                return true;
            }
            return false;
        }
    }
}
