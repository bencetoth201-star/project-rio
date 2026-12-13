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

            // Gespeichertes wiederherstellen (eigene Haeuser, Treffpunkt), auch ohne offene App
            foreach (var e in Mittel.apps)
            {
                if (e == null || e.vollbild == null) continue;
                try
                {
                    e.vollbild.Hintergrund();
                }
                catch (System.Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        void VollbildOeffnen(RioVollbildApp vorlage)
        {
            if (_vollbild == null || vorlage == null) return;
            if (!_offen) Oeffnen();
            ZeigerAbbrechen();
            _vollbild.Oeffnen(vorlage);
        }
    }
}
