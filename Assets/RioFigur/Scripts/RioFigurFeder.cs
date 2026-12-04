using UnityEngine;

namespace Rio.Figur
{
    /// <summary>
    /// Laesst das offene Hemd nachschwingen.
    ///
    /// Das Skelett hat dafuer drei Knochen ausserhalb des Humanoids:
    /// HemdLinks und HemdRechts fuer die beiden Vorderteile, HemdHinten
    /// fuer den Ruecken (figur_bauen.py, FEDER_HEMD). Sie haengen am
    /// Becken, und nur der untere Teil des Hemds haengt an ihnen. Kein
    /// Clip bewegt sie; das tut dieses Bauteil, nach der Animation.
    ///
    /// Je Knochen ein Punkt am Saum, der an einer Feder hinter seiner
    /// Ruhelage herlaeuft. Bewegt sich das Becken, bleibt der Saum kurz
    /// zurueck und schwingt nach. Dazu der Fahrtwind: er drueckt den
    /// Stoff nach hinten und blaest die offenen Vorderteile etwas auf.
    ///
    /// Zwei Grenzen halten den Stoff ausserhalb des Koerpers: ein
    /// groesster Ausschlag, und nach innen fast gar keiner. Ein Vorderteil,
    /// das der Wind nach hinten drueckt, legt sich an den Bauch statt
    /// durch ihn hindurch.
    ///
    /// Kosten: drei Punkte mit ein paar Zeilen Rechnung je Bild. Das ist
    /// auch fuer viele Passanten auf einem Telefon nichts. Die Haare
    /// schwingen absichtlich nicht: jede Frisur muesste dafuer ein eigenes
    /// gehaeutetes Netz werden, und das kostet je Passant einen
    /// SkinnedMeshRenderer mehr.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public class RioFigurFeder : MonoBehaviour
    {
        [System.Serializable]
        public class Feder
        {
            public string knochen;
            [Tooltip("Laenge bis zum Saum, in m")]
            public float laenge = 0.28f;
            [Tooltip("Groesster Ausschlag, in Grad")]
            public float grenze = 16f;
        }

        public Feder[] federn =
        {
            new Feder { knochen = "HemdLinks" },
            new Feder { knochen = "HemdRechts" },
            new Feder { knochen = "HemdHinten", grenze = 14f },
        };

        [Tooltip("Wie straff der Stoff zurueck will. Hoeher: schneller, kuerzer.")]
        public float steifheit = 80f;
        [Tooltip("Wie schnell das Schwingen abklingt.")]
        public float daempfung = 8f;
        [Tooltip("Wie stark der Fahrtwind den Saum nach hinten drueckt.")]
        public float fahrtwind = 0.5f;
        [Tooltip("Wie stark er die Vorderteile nach aussen aufblaest.")]
        public float aufblaehen = 0.5f;
        [Tooltip("Flattern im Fahrtwind, Anteil vom Aufblaehen.")]
        public float flattern = 0.35f;

        class Zustand
        {
            public Transform knochen;
            public Quaternion ruhe;
            public Vector3 spitzeLokal;    // Saum in Ruhe, im Bezug des Knochens
            public Vector3 aussenLokal;    // vom Koerper weg, im Bezug des Elternknochens
            public Vector3 spitze, tempo;
            public float laenge, grenze, takt;
        }

        Zustand[] _z;
        CharacterController _cc;

        void Awake()
        {
            _cc = GetComponentInParent<CharacterController>();
            var liste = new System.Collections.Generic.List<Zustand>();
            foreach (var f in federn)
            {
                var k = Suchen(transform, f.knochen);
                if (k == null || k.parent == null) continue;

                // In der Ruhelage zeigt jeder Federknochen senkrecht nach
                // unten zum Saum. Aussen ist waagerecht von der Mitte der
                // Figur zum Saum.
                Vector3 saum = k.position - transform.up * f.laenge;
                Vector3 aussen = Vector3.ProjectOnPlane(saum - transform.position, transform.up);
                liste.Add(new Zustand
                {
                    knochen = k,
                    ruhe = k.localRotation,
                    spitzeLokal = k.InverseTransformPoint(saum),
                    aussenLokal = k.parent.InverseTransformDirection(aussen.normalized),
                    laenge = f.laenge,
                    grenze = f.grenze,
                    takt = liste.Count * 1.7f,
                });
            }
            _z = liste.ToArray();
            if (_z.Length == 0)
                Debug.LogWarning("[Rio] Keine Federknochen gefunden - Figur neu "
                               + "aus Blender exportieren?", this);
        }

        void OnEnable()
        {
            if (_z == null) return;
            foreach (var z in _z) z.tempo = Vector3.zero;
            _zuruecksetzen = true;
        }

        bool _zuruecksetzen = true;

        void LateUpdate()
        {
            if (_z == null || _z.Length == 0) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 fahrt = _cc != null && _cc.enabled ? _cc.velocity : Vector3.zero;
            fahrt.y = 0f;
            float tempo = fahrt.magnitude;

            // Bei wenigen Bildern je Sekunde in zwei Schritten rechnen,
            // sonst schiesst die Feder ueber
            int schritte = dt > 1f / 45f ? 2 : 1;
            float h = Mathf.Min(dt, 1f / 20f) / schritte;

            foreach (var z in _z)
            {
                var k = z.knochen;
                k.localRotation = z.ruhe;
                Vector3 basis = k.position;
                Vector3 ziel = k.TransformPoint(z.spitzeLokal);
                Vector3 aussen = k.parent.TransformDirection(z.aussenLokal);

                if (_zuruecksetzen || (z.spitze - ziel).sqrMagnitude > 0.25f)
                {
                    z.spitze = ziel;
                    z.tempo = Vector3.zero;
                }

                float flatter = Mathf.Sin(Time.time * 41f + z.takt) * flattern;
                Vector3 wind = -fahrt * fahrtwind + aussen * (tempo * aufblaehen * (1f + flatter));

                for (int i = 0; i < schritte; i++)
                {
                    Vector3 kraft = (ziel - z.spitze) * steifheit - z.tempo * daempfung + wind;
                    z.tempo += kraft * h;
                    z.spitze += z.tempo * h;

                    // Nach innen hoechstens einen Zentimeter
                    float innen = Vector3.Dot(z.spitze - ziel, aussen);
                    if (innen < -0.01f)
                    {
                        z.spitze -= aussen * (innen + 0.01f);
                        float v = Vector3.Dot(z.tempo, aussen);
                        if (v < 0f) z.tempo -= aussen * v;
                    }
                }

                Vector3 ruhe = (ziel - basis) / z.laenge;
                Vector3 jetzt = (z.spitze - basis).normalized;
                float winkel = Vector3.Angle(ruhe, jetzt);
                if (winkel > z.grenze)
                    jetzt = Vector3.Slerp(ruhe, jetzt, z.grenze / winkel);
                z.spitze = basis + jetzt * z.laenge;

                k.rotation = Quaternion.FromToRotation(ruhe, jetzt) * k.rotation;
            }
            _zuruecksetzen = false;
        }

        static Transform Suchen(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = Suchen(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
