using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>Was ein Artikel in Armas ist.</summary>
    public enum RioWaffenArtikelArt { Waffe, Munition, Weste }

    /// <summary>
    /// Artikel im Waffenshop Armas: eine Waffe (die vorhandene Waffendatei
    /// aus dem Waffenrad), Munition fuer eine Waffenklasse oder eine Weste.
    /// Geliefert wird direkt ins Inventar (Waffenrad, Reserve, Ruestung).
    /// Bessere Ware ist erst ab einem Gang-Rang frei (<see cref="RioShopArtikel.rangNoetig"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Shop/Waffen-Artikel", fileName = "WaffenArtikel")]
    public class RioWaffenArtikel : RioShopArtikel
    {
        [Header("Armas")]
        public RioWaffenArtikelArt art = RioWaffenArtikelArt.Waffe;

        [Tooltip("Art Waffe: die Waffendatei (Assets/Rio/Daten/Waffenrad).")]
        public RioWaffenDaten waffe;

        [Tooltip("Art Waffe: Schuss Reserve dazu. Art Munition: so viele Schuss.")]
        public int menge = 30;

        [Tooltip("Art Munition: fuer alle Waffen dieser Klasse im Waffenrad.")]
        public RioWaffenKlasse klasse = RioWaffenKlasse.Pistole;

        [Tooltip("Art Weste: so viel Ruestung (RioLeben.ruestung, hoechstens ruestungMax).")]
        public float ruestung = 50f;

        public override RioPlatzhalterForm PlatzhalterForm =>
            art == RioWaffenArtikelArt.Weste ? RioPlatzhalterForm.Weste
            : art == RioWaffenArtikelArt.Munition ? RioPlatzhalterForm.Munition
            : waffe == null || waffe.klasse == RioWaffenKlasse.Pistole ? RioPlatzhalterForm.Waffe
            : waffe.klasse == RioWaffenKlasse.SMG ? RioPlatzhalterForm.Smg
            : RioPlatzhalterForm.Gewehr;
    }
}
