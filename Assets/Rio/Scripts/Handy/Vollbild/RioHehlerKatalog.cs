using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Katalog der Hehler-App mit den Preis-Faktoren je Reiter (Beute,
    /// Drogen, Wertsachen): nach Art des Viertels, nach Tageszeit, bei Regen.
    /// Einfache Multiplikatoren, frei im Inspector einstellbar.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Shop/Hehler-Katalog", fileName = "Katalog")]
    public class RioHehlerKatalog : RioShopKatalog
    {
        [Serializable]
        public class Faktoren
        {
            [Tooltip("Je Viertel-Art: Centro, Orla, Bairro, Nobre, Industrie, Favela.")]
            public float[] viertel = { 1f, 1f, 1f, 1f, 1f, 1f };
            [Tooltip("06-18 Uhr.")] public float tag = 1f;
            [Tooltip("18-22 Uhr.")] public float abend = 1f;
            [Tooltip("22-06 Uhr.")] public float nacht = 1f;
            [Tooltip("Bei Regen (weniger Polizei auf der Strasse).")] public float regen = 1f;
        }

        [Header("Hehler-Preise")]
        [Tooltip("Je Reiter (gleiche Reihenfolge wie die Kategorien).")]
        public Faktoren[] faktoren = Array.Empty<Faktoren>();

        [Tooltip("Jedes Viertel weicht noch etwas ab (fest je Name), z. B. 0.08 = ±8 %.")]
        [Range(0f, 0.3f)] public float viertelStreuung = 0.08f;

        [Tooltip("Ausserhalb aller Viertel / ohne Viertel-Daten.")]
        public float ohneViertel = 0.9f;

        [Header("Uebergabe am Treffpunkt")]
        [Tooltip("Mehr Geld fuer die Uebergabe, z. B. 0.2 = +20 %.")]
        [Range(0f, 1f)] public float uebergabeBonus = 0.2f;
        [Tooltip("Ab diesem Betrag bietet der Hehler die Uebergabe an (R$).")]
        public int uebergabeAb = 1500;
        [Tooltip("Orte fuer Uebergaben (Welt). Der Hehler nimmt den naechsten, der mind. 80 m weg ist.")]
        public Vector3[] treffpunkte = Array.Empty<Vector3>();
    }
}
