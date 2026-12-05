using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Ein Collider, der zu einem Verwundbaren gehoert und sagt, wo er
    /// sitzt: Kopf (x2), Koerper (x1), Arm oder Bein (x0,7). Die Faktoren
    /// stehen in <see cref="RioKampfRegeln"/>.
    ///
    /// Gehoert an Knochen oder Teile unter dem Verwundbaren. Das Ziel wird
    /// einmal gesucht und gemerkt.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class RioTrefferzone : MonoBehaviour
    {
        public RioZone zone = RioZone.Koerper;

        IVerwundbar _ziel;
        bool _gesucht;

        /// <summary>Das Verwundbare, zu dem diese Zone gehoert.</summary>
        public IVerwundbar Ziel
        {
            get
            {
                if (!_gesucht)
                {
                    _ziel = GetComponentInParent<IVerwundbar>();
                    _gesucht = true;
                }
                return _ziel;
            }
        }
    }
}
