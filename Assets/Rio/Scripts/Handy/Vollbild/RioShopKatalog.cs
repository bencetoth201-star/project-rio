using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Alles, was eine Vollbild-App zeigt: Titel, Akzentfarbe, Reiter
    /// (Kategorien) und die Artikel. Je App eine Datei unter
    /// Assets/Rio/Daten/Shops/&lt;App&gt;/Katalog.asset; die App (Prefab unter
    /// Assets/Rio/Prefabs/Handy/Vollbild/) zeigt auf sie.
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Shop/Katalog", fileName = "Katalog")]
    public class RioShopKatalog : ScriptableObject
    {
        [Tooltip("Name in der Leiste oben.")]
        public string titel = "Shop";

        [Tooltip("Kurzer Satz unter dem Titel (Werbezeile).")]
        public string unterzeile = "";

        [Tooltip("Akzentfarbe der App (Reiter, Preise, Kaufen-Knopf).")]
        public Color akzent = new Color(0.43f, 0.7f, 0.37f);

        [Tooltip("Reiter oben, in dieser Reihenfolge. Der Index ist RioShopArtikel.kategorie.")]
        public string[] kategorien = Array.Empty<string>();

        [Tooltip("Letzter Reiter mit dem, was man besitzt (z. B. Kleiderschrank). Leer: keiner.")]
        public string meineReiter = "";

        [Tooltip("Verkauf: so viel vom Preis kommt zurueck (Imóveis 70 %).")]
        [Range(0f, 1f)] public float verkaufAnteil = 0.7f;

        public RioShopArtikel[] artikel = Array.Empty<RioShopArtikel>();
    }
}
