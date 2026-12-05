using UnityEngine;
using UnityEngine.InputSystem;

namespace Rio.Kampf
{
    /// <summary>
    /// Leichte Zielhilfe fuers Telefon und Gamepad.
    ///
    /// Zwei Dinge, beide sanft: liegt ein Gegner nah am Fadenkreuz, dreht
    /// die Kamera dort langsamer (das Kreuz "klebt" ein wenig), und im
    /// Anschlag zieht sie leicht zu ihm hin. Mit der Maus bleibt beides
    /// aus - wer mit der Maus zielt, braucht keine Hilfe und spuert sie
    /// nur als Widerstand.
    ///
    /// Abschalten: <see cref="An"/> auf false, oder F6. Die Wahl bleibt
    /// gespeichert (PlayerPrefs "RioZielhilfe").
    ///
    /// Sucht nur in <see cref="RioLeben.Alle"/> und prueft fuer das eine
    /// beste Ziel die Sicht mit einem einzigen Strahl. Kein Speicher je Bild.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class RioZielhilfe : MonoBehaviour
    {
        const string Schluessel = "RioZielhilfe";

        /// <summary>Zielhilfe an oder aus.</summary>
        public static bool An
        {
            get { return PlayerPrefs.GetInt(Schluessel, 1) == 1; }
            set { PlayerPrefs.SetInt(Schluessel, value ? 1 : 0); _an = value; }
        }
        static bool _an = true;

        [Tooltip("Empfindlichkeit genau auf dem Ziel (1 = keine Bremse).")]
        [Range(0.2f, 1f)] public float bremse = 0.5f;

        [Tooltip("Bremse wirkt innerhalb dieses Winkels (Grad), naeher wird sie staerker.")]
        public float bremsWinkel = 5f;

        [Tooltip("Zug zum Ziel, hoechstens so viel Grad je Sekunde (nur im Anschlag).")]
        public float zug = 7f;

        [Tooltip("Zug wirkt innerhalb dieses Winkels (Grad).")]
        public float zugWinkel = 4f;

        [Tooltip("So weit (m) wird gesucht.")]
        public float weite = 70f;

        [Tooltip("Mit der Maus keine Hilfe.")]
        public bool nichtMitMaus = true;

        /// <summary>Das Ziel, an dem gerade gebremst wird (fuer Tests).</summary>
        public static RioLeben Ziel { get; private set; }

        void Start() => _an = An;

        void Update()
        {
            var tasten = Keyboard.current;
            if (tasten != null && tasten.f6Key.wasPressedThisFrame)
            {
                An = !_an;
                Debug.Log("[Rio] Zielhilfe " + (_an ? "an" : "aus"));
            }

            Rio.Player.ThirdPersonCamera.Verlangsamung = 1f;
            Rio.Player.ThirdPersonCamera.Zug = Vector2.zero;
            Ziel = null;

            var st = RioKampfStatus.Spieler;
            var kamera = Camera.main;
            if (!_an || st == null || !st.Schusswaffe || kamera == null) return;
            if (nichtMitMaus && RioKampfEingabe.MitMaus) return;
            if (Rio.Waffenrad.RioWaffenrad.IstOffen) return;

            var k = kamera.transform;
            Vector3 vorn = k.forward;
            RioLeben best = null;
            float bestWinkel = float.MaxValue, bestErlaubt = 0f;
            var alle = RioLeben.Alle;
            for (int i = 0; i < alle.Count; i++)
            {
                var l = alle[i];
                if (l == null || !l.Lebt || !l.zielhilfe) continue;
                Vector3 weg = l.Zielpunkt - k.position;
                float d = weg.magnitude;
                if (d < 1f || d > weite) continue;
                // Fernes wirkt kleiner: der erlaubte Winkel entspricht etwa
                // einem Meter am Ziel, hoechstens bremsWinkel
                float erlaubt = Mathf.Clamp(Mathf.Atan2(1f, d) * Mathf.Rad2Deg, 1.2f, bremsWinkel);
                float winkel = Vector3.Angle(vorn, weg);
                if (winkel > erlaubt || winkel >= bestWinkel) continue;
                best = l;
                bestWinkel = winkel;
                bestErlaubt = erlaubt;
            }
            if (best == null) return;

            // Sicht pruefen: nur durch Waende hindurch hilft niemand
            Vector3 hin = best.Zielpunkt - k.position;
            if (Physics.Raycast(k.position, hin.normalized, out var hit, hin.magnitude - 0.3f, ~0,
                                QueryTriggerInteraction.Ignore))
            {
                bool eigenes = st.Wurzel != null && hit.collider.transform.IsChildOf(st.Wurzel);
                if (!eigenes && (!RioKampfRegeln.Finden(hit.collider, out var z, out _)
                                 || !ReferenceEquals(z, best))) return;
            }

            Ziel = best;
            float nah = 1f - bestWinkel / bestErlaubt;
            Rio.Player.ThirdPersonCamera.Verlangsamung = Mathf.Lerp(1f, bremse, nah);

            if (st.Zielt && bestWinkel < zugWinkel)
            {
                Vector3 lokal = Quaternion.Inverse(k.rotation) * hin;
                float gieren = Mathf.Atan2(lokal.x, lokal.z) * Mathf.Rad2Deg;
                float nicken = Mathf.Atan2(lokal.y, lokal.z) * Mathf.Rad2Deg;
                var fehler = new Vector2(gieren, nicken);
                float staerke = zug * Mathf.Clamp01(1f - bestWinkel / zugWinkel + 0.3f);
                // Nicht ueber das Ziel hinausziehen: hoechstens den Fehler in ~0,25 s
                Rio.Player.ThirdPersonCamera.Zug = Vector2.ClampMagnitude(fehler * 4f, staerke);
            }
        }
    }
}
