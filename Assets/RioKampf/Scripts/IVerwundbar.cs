using System;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Alles, was Schaden nehmen kann: Passanten, Gegner, Zielscheiben.
    /// (Im Auftrag hiess es IDamageable - im Projekt ist alles deutsch.)
    ///
    /// Wer schiesst oder schlaegt, kennt nur dieses Interface. Er weiss
    /// nicht, ob er einen Dummy, einen Polizisten oder eine Scheibe
    /// trifft. Gefunden wird es ueber den getroffenen Collider: entweder
    /// sitzt dort eine <see cref="RioTrefferzone"/>, die auf ihr Ziel
    /// zeigt, oder das Interface sitzt am Collider selbst bzw. darueber.
    /// </summary>
    public interface IVerwundbar
    {
        /// <summary>Ob es noch Schaden nimmt.</summary>
        bool Lebt { get; }

        /// <summary>
        /// Einen Treffer nehmen. Der Schaden ist schon fertig gerechnet
        /// (Zone, Abfall); hier wird er nur noch abgezogen.
        /// </summary>
        void Treffen(in RioTreffer treffer);

        /// <summary>Wohin Zielhilfe und Nahkampf zielen (Brust).</summary>
        Vector3 Zielpunkt { get; }
    }

    /// <summary>Wo ein Treffer sitzt.</summary>
    public enum RioZone { Koerper, Kopf, Glied }

    /// <summary>Womit getroffen wurde. Atem: Luft im Zielfernrohr zu lange angehalten.</summary>
    public enum RioTrefferArt { Schuss, Nahkampf, Atem }

    /// <summary>Ein Treffer, so wie er beim Ziel ankommt.</summary>
    public struct RioTreffer
    {
        public float schaden;
        public RioZone zone;
        public RioTrefferArt art;
        public Vector3 punkt;
        public Vector3 normale;
        /// <summary>Flugrichtung des Schusses bzw. Schlagrichtung.</summary>
        public Vector3 richtung;
        /// <summary>So lange taumelt das Ziel, in Sekunden. 0: gar nicht.</summary>
        public float taumeln;
        public GameObject quelle;
    }

    /// <summary>
    /// Die Regeln an einer Stelle: Trefferzonen, und wie ein Treffer beim
    /// Ziel ankommt. Meldet jeden Treffer, damit das HUD den Marker zeigt.
    /// </summary>
    public static class RioKampfRegeln
    {
        /// <summary>Faktoren der Trefferzonen.</summary>
        public static float FaktorKopf = 2f, FaktorKoerper = 1f, FaktorGlied = 0.7f;

        /// <summary>
        /// Jeder Treffer an etwas Verwundbarem: Treffer (mit fertigem
        /// Schaden), ob er toedlich war. Ohne Speicheranforderung.
        /// </summary>
        public static event Action<RioTreffer, bool> Getroffen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => Getroffen = null;

        public static float Faktor(RioZone z)
        {
            switch (z)
            {
                case RioZone.Kopf: return FaktorKopf;
                case RioZone.Glied: return FaktorGlied;
                default: return FaktorKoerper;
            }
        }

        /// <summary>
        /// Was hinter einem Collider steckt: das Verwundbare und die Zone.
        /// Kein Ergebnis bei Waenden, Boden, Autos.
        /// </summary>
        public static bool Finden(Collider c, out IVerwundbar ziel, out RioZone zone)
        {
            ziel = null;
            zone = RioZone.Koerper;
            if (c == null) return false;
            if (c.TryGetComponent(out RioTrefferzone z))
            {
                ziel = z.Ziel;
                zone = z.zone;
                return ziel != null;
            }
            ziel = c.GetComponentInParent<IVerwundbar>();
            return ziel != null;
        }

        /// <summary>
        /// Schaden austeilen. <paramref name="t"/> kommt mit Grundschaden
        /// und geht mit fertigem Schaden und Zone zurueck.
        /// </summary>
        /// <returns>Ob etwas Lebendiges getroffen wurde.</returns>
        public static bool Austeilen(Collider c, ref RioTreffer t)
        {
            if (!Finden(c, out var ziel, out var zone) || !ziel.Lebt) return false;
            t.zone = zone;
            t.schaden *= Faktor(zone);
            ziel.Treffen(in t);
            Getroffen?.Invoke(t, !ziel.Lebt);
            return true;
        }
    }
}
