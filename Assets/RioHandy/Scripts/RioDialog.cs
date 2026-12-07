using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Ein Telefongespraech als Untertitel: Zeile fuer Zeile, je mit
    /// Sprecher und Dauer. Spaeter kann jede Zeile einen Sprachclip
    /// bekommen (Feld ton); dann bestimmt der die Dauer.
    ///
    /// Neu ohne Code: Create → Rio → Handy → Dialog.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Dialog", fileName = "Dialog")]
    public class RioDialog : ScriptableObject
    {
        [Serializable]
        public struct Zeile
        {
            [Tooltip("Spricht der Spieler (statt des Kontakts).")]
            public bool ich;
            [TextArea(1, 3)] public string text;
            [Tooltip("Sekunden. 0: aus der Textlaenge.")]
            public float dauer;
            [Tooltip("Optional: gesprochene Zeile.")]
            public AudioClip ton;
        }

        public Zeile[] zeilen = Array.Empty<Zeile>();

        /// <summary>Wie lange eine Zeile steht.</summary>
        public static float Dauer(Zeile z)
        {
            if (z.ton != null) return z.ton.length + 0.25f;
            if (z.dauer > 0f) return z.dauer;
            return 1.3f + 0.055f * (z.text != null ? z.text.Length : 0);
        }
    }
}
