using System;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>Wer Kugeln mit Flugbahn verschiesst: wird nicht selbst getroffen und hoert den Einschlag.</summary>
    public interface IRioSchuetze
    {
        /// <summary>Was die eigene Figur ist - durch sie fliegt die Kugel hindurch.</summary>
        Transform Wurzel { get; }

        /// <summary>Die Kugel ist eingeschlagen; weg ist die geflogene Strecke.</summary>
        void Eingeschlagen(in RaycastHit hit, Vector3 richtung, float weg);
    }

    /// <summary>
    /// Kugeln, die fliegen und fallen - fuer das Scharfschuetzengewehr.
    ///
    /// Bisher traf jeder Schuss im selben Bild (Hitscan). Auf 30 Meter ist
    /// das richtig, auf 500 nicht: eine Kugel mit 820 m/s braucht dafuer
    /// sechs Zehntelsekunden und faellt in der Zeit fast zwei Meter. Hier
    /// fliegt sie: jedes Bild ein Stueck weiter, die Schwerkraft zieht sie
    /// nach unten, und ein Strahl von der alten zur neuen Lage sagt, ob sie
    /// etwas getroffen hat. Kein Luftwiderstand - auf Spielentfernung sieht
    /// man den Unterschied nicht.
    ///
    /// Ein fester Vorrat von <see cref="Vorrat"/> Kugeln, jede mit ihrer
    /// Leuchtspur; ein Schuss legt keinen Speicher an. Laeuft in skalierter
    /// Zeit: in der Zeitlupe fliegen die Kugeln langsam, und die
    /// Kugel-Kamera kann einer folgen.
    /// </summary>
    public class RioGeschosse : MonoBehaviour
    {
        public const int Vorrat = 24;
        const float SpurZeit = 0.012f;   // so lang ist die Leuchtspur, in Sekunden Flug

        struct Kugel
        {
            public bool aktiv;
            public int nummer;
            public Vector3 lage, tempo;
            public float weg, maxWeg, fall;
            public IRioSchuetze von;
            public LineRenderer spur;
        }

        static RioGeschosse _da;
        readonly Kugel[] _k = new Kugel[Vorrat];
        static readonly RaycastHit[] _treffer = new RaycastHit[16];
        int _nummer;
        Material _leuchten;

        /// <summary>Eine Kugel ist eingeschlagen (Nummer, Punkt, Richtung). Fuer die Kugel-Kamera.</summary>
        public static event Action<int, Vector3, Vector3> Eingeschlagen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _da = null;
            Eingeschlagen = null;
        }

        static RioGeschosse Holen()
        {
            if (_da != null) return _da;
            var go = new GameObject("RioGeschosse");
            DontDestroyOnLoad(go);
            _da = go.AddComponent<RioGeschosse>();
            _da.Bauen();
            return _da;
        }

        void Bauen()
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            _leuchten = new Material(sh);
            var farbe = new Color(1f, 0.86f, 0.5f, 1f);
            if (_leuchten.HasProperty("_BaseColor")) _leuchten.SetColor("_BaseColor", farbe);
            _leuchten.color = farbe;
            for (int i = 0; i < Vorrat; i++)
            {
                var go = new GameObject("Kugel" + i);
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<LineRenderer>();
                l.useWorldSpace = true;
                l.positionCount = 2;
                l.startWidth = 0.025f;
                l.endWidth = 0.006f;
                l.sharedMaterial = _leuchten;
                l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.receiveShadows = false;
                l.enabled = false;
                _k[i].spur = l;
            }
        }

        /// <summary>
        /// Eine Kugel losschicken. Gibt ihre Nummer zurueck (fuer die
        /// Kugel-Kamera), 0, wenn der Vorrat erschoepft ist.
        /// </summary>
        public static int Abfeuern(IRioSchuetze von, Vector3 start, Vector3 richtung, float tempo,
                                   float fallFaktor, float maxWeg, bool spur = true)
        {
            var d = Holen();
            int frei = -1;
            for (int i = 0; i < Vorrat; i++)
                if (!d._k[i].aktiv) { frei = i; break; }
            if (frei < 0) return 0;
            ref var k = ref d._k[frei];
            k.aktiv = true;
            k.nummer = ++d._nummer;
            k.lage = start;
            k.tempo = richtung.normalized * tempo;
            k.weg = 0f;
            k.maxWeg = maxWeg;
            k.fall = Physics.gravity.y * fallFaktor;
            k.von = von;
            k.spur.enabled = spur;
            k.spur.SetPosition(0, start);
            k.spur.SetPosition(1, start);
            return k.nummer;
        }

        /// <summary>Wo eine Kugel gerade ist, und wie schnell. False, wenn sie nicht mehr fliegt.</summary>
        public static bool Lage(int nummer, out Vector3 lage, out Vector3 tempo)
        {
            lage = tempo = Vector3.zero;
            if (_da == null || nummer <= 0) return false;
            for (int i = 0; i < Vorrat; i++)
            {
                if (!_da._k[i].aktiv || _da._k[i].nummer != nummer) continue;
                lage = _da._k[i].lage;
                tempo = _da._k[i].tempo;
                return true;
            }
            return false;
        }

        /// <summary>Leuchtspur einer Kugel abschalten (die Kugel-Kamera fliegt mitten hindurch).</summary>
        public static void SpurAus(int nummer)
        {
            if (_da == null || nummer <= 0) return;
            for (int i = 0; i < Vorrat; i++)
                if (_da._k[i].aktiv && _da._k[i].nummer == nummer) _da._k[i].spur.enabled = false;
        }

        /// <summary>
        /// Um wie viel Grad der Lauf nach oben zeigen muss, damit die Kugel
        /// auf <paramref name="abstand"/> Meter wieder auf der Visierlinie
        /// liegt ("eingeschossen").
        /// </summary>
        public static float Einschiessen(float tempo, float fallFaktor, float abstand)
        {
            float g = -Physics.gravity.y * fallFaktor;
            float s = g * abstand / Mathf.Max(tempo * tempo, 1f);
            return s >= 1f ? 45f : 0.5f * Mathf.Asin(s) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Rechnet die Bahn vorab, ohne zu schiessen: was die Kugel treffen
        /// wird und nach welcher Strecke. Fuer die Entscheidung, ob die
        /// Kugel-Kamera mitfliegt. Schritte von 1/60 s.
        /// </summary>
        public static bool Bahn(Vector3 start, Vector3 richtung, float tempo, float fallFaktor,
                                float maxWeg, Transform ohne, out RaycastHit hit, out float weg)
        {
            hit = default;
            weg = 0f;
            Vector3 p = start, v = richtung.normalized * tempo;
            float g = Physics.gravity.y * fallFaktor;
            const float dt = 1f / 60f;
            for (int n = 0; n < 600 && weg < maxWeg; n++)
            {
                Vector3 neu = p + v * dt + new Vector3(0f, 0.5f * g * dt * dt, 0f);
                v.y += g * dt;
                Vector3 schritt = neu - p;
                float lang = schritt.magnitude;
                if (Strahl(p, schritt / Mathf.Max(lang, 1e-5f), lang, ohne, out hit))
                {
                    weg += hit.distance;
                    return true;
                }
                weg += lang;
                p = neu;
            }
            return false;
        }

        static bool Strahl(Vector3 von, Vector3 richtung, float lang, Transform ohne, out RaycastHit naechster)
        {
            naechster = default;
            int n = Physics.RaycastNonAlloc(von, richtung, _treffer, lang, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool da = false;
            for (int i = 0; i < n; i++)
            {
                if (ohne != null && _treffer[i].collider.transform.IsChildOf(ohne)) continue;
                if (_treffer[i].distance < best)
                {
                    best = _treffer[i].distance;
                    naechster = _treffer[i];
                    da = true;
                }
            }
            return da;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            for (int i = 0; i < Vorrat; i++)
            {
                ref var k = ref _k[i];
                if (!k.aktiv) continue;

                Vector3 neu = k.lage + k.tempo * dt + new Vector3(0f, 0.5f * k.fall * dt * dt, 0f);
                Vector3 schritt = neu - k.lage;
                float lang = schritt.magnitude;
                Vector3 richtung = schritt / Mathf.Max(lang, 1e-5f);
                Transform ohne = k.von != null ? k.von.Wurzel : null;

                if (Strahl(k.lage, richtung, lang, ohne, out var hit))
                {
                    k.weg += hit.distance;
                    k.aktiv = false;
                    k.spur.enabled = false;
                    k.von?.Eingeschlagen(in hit, richtung, k.weg);
                    Eingeschlagen?.Invoke(k.nummer, hit.point, richtung);
                    continue;
                }

                k.lage = neu;
                k.tempo.y += k.fall * dt;
                k.weg += lang;
                if (k.weg >= k.maxWeg || k.lage.y < -200f)
                {
                    k.aktiv = false;
                    k.spur.enabled = false;
                    continue;
                }
                if (k.spur.enabled)
                {
                    k.spur.SetPosition(0, k.lage);
                    k.spur.SetPosition(1, k.lage - k.tempo * SpurZeit);
                }
            }
        }
    }
}
