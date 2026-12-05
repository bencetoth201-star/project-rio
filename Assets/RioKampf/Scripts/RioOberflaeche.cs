using System.Collections.Generic;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>Woraus etwas ist, fuer Einschlag-Effekt und -Ton.</summary>
    public enum RioMaterial { Stein, Metall, Holz, Erde, Glas, Fleisch }

    /// <summary>
    /// Sagt, woraus ein Collider ist. Wer es genau will, haengt die
    /// Komponente an (oder an ein Elternobjekt). Sonst wird geraten: aus dem
    /// Namen des Objekts, seines Materials und Physikmaterials (metal,
    /// holz, wood, glas ...), Terrain ist Erde, alles andere Stein - die
    /// Stadt ist zum groessten Teil Beton und Putz.
    ///
    /// Das Ergebnis wird je Collider gemerkt: geraten wird einmal, danach
    /// kostet die Frage nur einen Blick in ein Woerterbuch.
    /// </summary>
    public class RioOberflaeche : MonoBehaviour
    {
        public RioMaterial material = RioMaterial.Stein;

        static readonly Dictionary<EntityId, RioMaterial> _gemerkt = new Dictionary<EntityId, RioMaterial>(512);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _gemerkt.Clear();

        /// <summary>Woraus der Collider ist.</summary>
        public static RioMaterial Von(Collider c)
        {
            if (c == null) return RioMaterial.Stein;
            var id = c.GetEntityId();
            if (_gemerkt.TryGetValue(id, out var m)) return m;
            m = Raten(c);
            if (_gemerkt.Count > 4096) _gemerkt.Clear();
            _gemerkt[id] = m;
            return m;
        }

        static RioMaterial Raten(Collider c)
        {
            var o = c.GetComponentInParent<RioOberflaeche>();
            if (o != null) return o.material;
            if (RioKampfRegeln.Finden(c, out _, out _)) return RioMaterial.Fleisch;
            if (c is TerrainCollider) return RioMaterial.Erde;

            if (Passt(c.name, out var m)) return m;
            if (c.sharedMaterial != null && Passt(c.sharedMaterial.name, out m)) return m;
            var r = c.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null && Passt(r.sharedMaterial.name, out m)) return m;
            if (c.attachedRigidbody != null && Passt(c.attachedRigidbody.name, out m)) return m;
            return RioMaterial.Stein;
        }

        static bool Passt(string name, out RioMaterial m)
        {
            m = RioMaterial.Stein;
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            if (Hat(n, "metal", "metall", "stahl", "steel", "eisen", "iron", "auto", "car", "blech", "zaun", "fence", "laterne"))
                m = RioMaterial.Metall;
            else if (Hat(n, "holz", "wood", "plank", "brett", "kiste", "crate", "palme", "palm", "baum", "tree"))
                m = RioMaterial.Holz;
            else if (Hat(n, "glas", "glass", "fenster", "window"))
                m = RioMaterial.Glas;
            else if (Hat(n, "erde", "dirt", "sand", "gras", "grass", "boden", "ground", "terrain", "strand", "beach", "huegel"))
                m = RioMaterial.Erde;
            else return false;
            return true;
        }

        static bool Hat(string n, params string[] woerter)
        {
            for (int i = 0; i < woerter.Length; i++)
                if (n.Contains(woerter[i])) return true;
            return false;
        }
    }
}
