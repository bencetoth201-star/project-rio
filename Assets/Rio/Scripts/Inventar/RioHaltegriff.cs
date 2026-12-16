using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// Griff eines Props (Spritze, Pillendose, Chick, Zigarre ...): wo und
    /// wie es in der Hand sitzt. Liegt am Wurzelobjekt des Prop-Prefabs;
    /// der Ursprung des Prefabs ist der Griffpunkt (dort, wo die Hand
    /// zufasst).
    ///
    /// position und drehung gelten im Hand-Knochen der Figur (RightHand
    /// bzw. LeftHand). Bei dieser Figur zeigt im Hand-Knochen +Y zu den
    /// Fingerspitzen (Handblock y 0,02 bis 0,17 m), +X zur Daumenseite,
    /// Z ist die Dicke (Handflaeche bei -Z); die Handmitte liegt bei
    /// etwa (0,01; 0,10; -0,02).
    ///
    /// Einstellen im Play Mode: Tools → Rio → Griff einstellen (Fenster
    /// mit Vorschau in der Hand, Werte live, Speichern ins Prefab). Die
    /// Gizmo-Achsen zeigen den Griffpunkt in der Szene.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Rio/Haltegriff (Prop in der Hand)")]
    public class RioHaltegriff : MonoBehaviour
    {
        public enum Hand { Rechts, Links }

        [Tooltip("An welcher Hand das Prop haengt.")]
        public Hand hand = Hand.Rechts;
        [Tooltip("Griffpunkt im Hand-Knochen (Meter).")]
        public Vector3 position = new Vector3(0.01f, 0.1f, -0.02f);
        [Tooltip("Drehung im Hand-Knochen (Grad).")]
        public Vector3 drehung;
        [Tooltip("Groesse in der Hand (1 = wie modelliert).")]
        public float skala = 1f;

        public Quaternion Drehung => Quaternion.Euler(drehung);

        /// <summary>Griff auf ein Objekt anwenden, das schon am Hand-Knochen haengt.</summary>
        public void Anwenden(Transform t, float anteil = 1f)
        {
            t.SetLocalPositionAndRotation(position, Drehung);
            t.localScale = Vector3.one * (skala * anteil);
        }

        void OnDrawGizmos()
        {
            // Griffpunkt mit Achsen: rot X (Daumenseite), gruen Y (Finger), blau Z
            var p = transform.position;
            float l = 0.06f * Mathf.Max(0.2f, transform.lossyScale.x);
            Gizmos.color = new Color(0.43f, 0.7f, 0.37f, 0.9f);
            Gizmos.DrawWireSphere(p, l * 0.18f);
            Gizmos.color = Color.red;
            Gizmos.DrawLine(p, p + transform.right * l);
            Gizmos.color = Color.green;
            Gizmos.DrawLine(p, p + transform.up * l);
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(p, p + transform.forward * l);
        }
    }
}
