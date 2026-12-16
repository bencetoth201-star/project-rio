using UnityEngine;
using UnityEngine.InputSystem;

namespace Rio.Kampf
{
    /// <summary>
    /// Testbereich fuer alle Waffen, mitten in der laufenden Welt: F7 baut
    /// ihn vor der Figur auf, noch einmal F7 baut ihn ab. Geht im Editor und
    /// in Entwicklungs-Builds; auch ueber Tools → Rio → Kampf →
    /// Schiessstand aufbauen.
    ///
    /// Aufbau, in Blickrichtung der Figur:
    ///   2 m    zwei Dummys weit links und rechts - fuer Messer und Faust,
    ///          ausserhalb der Schusslinien zu den anderen Zielen
    ///   8 m    Zielscheibe
    ///   12 m   zwei Dummys
    ///   18 m   Zielscheibe, davor ein Dummy, der quer laeuft
    ///   35 m   Zielscheibe und Dummy - Gewehr
    ///   60 m   Zielscheibe und Dummy - Scharfschuetze
    /// Alles steht auf dem Boden, den ein Strahl von oben findet. Verdeckt
    /// ein Haus ein fernes Ziel, rueckt es zur Mitte und dann naeher heran,
    /// bis man es von der Figur aus sieht.
    /// </summary>
    public class RioSchiessstand : MonoBehaviour
    {
        static RioSchiessstand _da;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Waechter()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var go = new GameObject("RioSchiessstandTaste");
            DontDestroyOnLoad(go);
            go.AddComponent<Taste>();
        }

        class Taste : MonoBehaviour
        {
            void Update()
            {
                var t = Keyboard.current;
                if (t != null && t.f7Key.wasPressedThisFrame) Umschalten();
            }
        }

        /// <summary>Ob der Stand gerade steht.</summary>
        public static bool Steht => _da != null;

        /// <summary>Aufbauen oder abbauen.</summary>
        public static void Umschalten()
        {
            if (_da != null) Abbauen();
            else AufbauenVorDerFigur();
        }

        public static void Abbauen()
        {
            if (_da == null) return;
            Destroy(_da.gameObject);
            _da = null;
            RioTrefferEffekte.LoecherWeg();
        }

        /// <summary>Vor der Figur des Spielers aufbauen.</summary>
        public static RioSchiessstand AufbauenVorDerFigur()
        {
            var st = RioKampfStatus.Spieler;
            Transform figur = st != null ? st.Wurzel : null;
            if (figur == null)
            {
                var spieler = GameObject.Find("Player");
                if (spieler != null) figur = spieler.transform;
            }
            if (figur == null)
            {
                Debug.LogWarning("[Rio] Schiessstand: keine Figur gefunden.");
                return null;
            }
            Vector3 vorn = figur.forward;
            vorn.y = 0f;
            if (vorn.sqrMagnitude < 1e-4f) vorn = Vector3.forward;
            return Aufbauen(figur.position, Quaternion.LookRotation(vorn.normalized), figur);
        }

        /// <summary>Aufbauen: Ursprung, Blickrichtung, und was beim Bodentest ignoriert wird.</summary>
        public static RioSchiessstand Aufbauen(Vector3 wo, Quaternion blick, Transform ohne)
        {
            Abbauen();
            var go = new GameObject("RioSchiessstand");
            go.transform.SetPositionAndRotation(wo, blick);
            _da = go.AddComponent<RioSchiessstand>();
            var t = go.transform;
            // Ziele schauen zur Figur zurueck
            Quaternion zurueck = blick * Quaternion.Euler(0f, 180f, 0f);

            RioDummy.Bauen(t, Boden(wo, blick, -2.6f, 2f, ohne), zurueck, false);
            RioDummy.Bauen(t, Boden(wo, blick, 2.6f, 2.2f, ohne), zurueck, false);

            RioZielscheibe.Bauen(t, Boden(wo, blick, -2.5f, 8f, ohne), zurueck);
            RioDummy.Bauen(t, Boden(wo, blick, 1.5f, 12f, ohne), zurueck, false);
            RioDummy.Bauen(t, Boden(wo, blick, 3.5f, 12.5f, ohne), zurueck, false);

            RioZielscheibe.Bauen(t, Boden(wo, blick, 0f, 18f, ohne), zurueck);
            var laeufer = RioDummy.Bauen(t, Boden(wo, blick, 0f, 16f, ohne), zurueck, true);
            laeufer.strecke = 7f;

            RioZielscheibe.Bauen(t, Sichtbar(wo, blick, -4f, 35f, ohne), zurueck, 1.1f);
            RioDummy.Bauen(t, Sichtbar(wo, blick, 3f, 35f, ohne), zurueck, false);

            RioZielscheibe.Bauen(t, Sichtbar(wo, blick, -3f, 60f, ohne), zurueck, 1.3f);
            RioDummy.Bauen(t, Sichtbar(wo, blick, 2f, 60f, ohne), zurueck, false);

            Debug.Log("[Rio] Schiessstand aufgebaut (F7 baut ihn wieder ab).");
            return _da;
        }

        /// <summary>
        /// Wie <see cref="Boden"/>, aber von der Figur aus zu sehen: erst
        /// zur Mitte, dann in 5-m-Schritten naeher, hoechstens bis 20 m.
        /// </summary>
        static Vector3 Sichtbar(Vector3 wo, Quaternion blick, float seite, float voraus, Transform ohne)
        {
            Vector3 auge = wo + Vector3.up * 1.5f;
            for (float v = voraus; v >= 20f; v -= 5f)
            {
                foreach (float s in new[] { seite, seite * 0.4f })
                {
                    var p = Boden(wo, blick, s, v, ohne);
                    if (Frei(auge, p + Vector3.up * 1.3f, ohne)) return p;
                }
            }
            return Boden(wo, blick, seite, voraus, ohne);
        }

        static bool Frei(Vector3 von, Vector3 bis, Transform ohne)
        {
            Vector3 d = bis - von;
            float weit = d.magnitude;
            foreach (var h in Physics.RaycastAll(von, d / weit, weit - 0.3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (ohne != null && h.collider.transform.IsChildOf(ohne)) continue;
                if (h.collider.GetComponentInParent<RioSchiessstand>() != null) continue;
                return false;
            }
            return true;
        }

        /// <summary>Punkt seitlich und voraus, auf den Boden gesetzt.</summary>
        static Vector3 Boden(Vector3 wo, Quaternion blick, float seite, float voraus, Transform ohne)
        {
            Vector3 p = wo + blick * new Vector3(seite, 0f, voraus);
            var oben = p + Vector3.up * 6f;
            var treffer = Physics.RaycastAll(oben, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 boden = p;
            foreach (var h in treffer)
            {
                if (ohne != null && h.collider.transform.IsChildOf(ohne)) continue;
                if (h.collider.GetComponentInParent<RioSchiessstand>() != null) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    boden = h.point;
                }
            }
            return boden;
        }

        void OnDestroy()
        {
            if (_da == this) _da = null;
        }
    }
}
