using System.Collections.Generic;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Markiert etwas als Ziel fuer die Zielhilfe (Aim-Assist): Gegner,
    /// NPCs, Dummys. Zielscheiben bekommen es nicht - auf die zielt man
    /// selbst.
    ///
    /// Zwei Zielpunkte: der Koerper (Brust), auf den die Zielhilfe
    /// einrastet, und der Kopf, der nur fuer "liegt das Fadenkreuz
    /// drauf" zaehlt. Auf den Kopf rastet nichts ein, Kopftreffer macht
    /// der Spieler selbst.
    ///
    /// Alle aktiven Ziele stehen in <see cref="Alle"/>; die Zielhilfe sucht
    /// dort, nicht in der Szene. Lebt nur, solange das Verwundbare darueber
    /// (RioLeben) lebt.
    ///
    /// Fuer einen NPC: RioLeben, Trefferzonen an den Knochen (wie
    /// RioDummy.ZonenBauen) und dieses Bauteil mit Brust- und Kopfknochen.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioZiel : MonoBehaviour
    {
        [Tooltip("Knochen oder Punkt fuer den Koerper (Brust). Leer: 1,2 m ueber dem Ursprung.")]
        public Transform koerper;
        [Tooltip("Versatz zum Koerperpunkt, in Weltmetern.")]
        public Vector3 koerperVersatz;

        [Tooltip("Knochen oder Punkt fuer den Kopf. Leer: 0,5 m ueber dem Koerper.")]
        public Transform kopf;
        [Tooltip("Versatz zum Kopfpunkt, in Weltmetern (Kopfknochen sitzen oft im Nacken).")]
        public Vector3 kopfVersatz = new Vector3(0f, 0.1f, 0f);

        /// <summary>Alle aktiven Ziele.</summary>
        public static readonly List<RioZiel> Alle = new List<RioZiel>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Leeren() => Alle.Clear();

        IVerwundbar _verwundbar;

        /// <summary>Was Schaden nimmt; zum Vergleich mit dem, was ein Strahl trifft.</summary>
        public IVerwundbar Verwundbar => _verwundbar;

        /// <summary>Lebt und ist da.</summary>
        public bool Lebt => _verwundbar == null || _verwundbar.Lebt;

        public Vector3 Koerper =>
            (koerper != null ? koerper.position : transform.position + Vector3.up * 1.2f) + koerperVersatz;

        public Vector3 Kopf =>
            (kopf != null ? kopf.position : Koerper + Vector3.up * 0.5f) + kopfVersatz;

        void Awake() => _verwundbar = GetComponentInParent<IVerwundbar>();

        void OnEnable()
        {
            if (_verwundbar == null) _verwundbar = GetComponentInParent<IVerwundbar>();
            if (!Alle.Contains(this)) Alle.Add(this);
        }

        void OnDisable()
        {
            // Tauschen statt Verschieben: die Reihenfolge ist egal
            int i = Alle.IndexOf(this);
            if (i < 0) return;
            int letzt = Alle.Count - 1;
            Alle[i] = Alle[letzt];
            Alle.RemoveAt(letzt);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.85f, 0.76f, 0.63f, 1f);
            Gizmos.DrawWireSphere(Koerper, 0.18f);
            Gizmos.color = new Color(0.69f, 0.23f, 0.13f, 1f);
            Gizmos.DrawWireSphere(Kopf, 0.12f);
            Gizmos.DrawLine(Koerper, Kopf);
        }
    }
}
