using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Ausgeworfene Huelsen: fliegen aus dem Auswurf zur Seite, springen
    /// zwei-, dreimal auf dem Boden, klimpern dabei und bleiben ein paar
    /// Sekunden liegen.
    ///
    /// Keine Physik: die Bahn ist einfach gerechnet, der Boden einmal beim
    /// Auswurf mit einem Strahl gesucht. Ein fester Vorrat von Huelsen
    /// (Hoch 40, Mittel 24, Niedrig keine); die naechste ersetzt die
    /// aelteste. Gezeichnet mit zwei geteilten Materialien (Messing,
    /// rote Schrotpatrone), damit der SRP-Batcher sie zusammenfasst.
    /// </summary>
    public class RioHuelsen : MonoBehaviour
    {
        const int Vorrat = 40;
        const float Liegen = 5f;

        struct Huelse
        {
            public Transform t;
            public MeshRenderer r;
            public bool aktiv, liegt;
            public Vector3 lage, tempo, achse;
            public float dreh, boden, alter;
            public int spruenge;
        }

        static RioHuelsen _da;
        readonly Huelse[] _h = new Huelse[Vorrat];
        int _naechste;
        Material _messing, _rot;
        float _klangAb;
        static readonly RaycastHit[] _treffer = new RaycastHit[8];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        /// <summary>
        /// Eine Huelse auswerfen. laenge in Metern (Pistole 0,02, Gewehr
        /// 0,05); schrot: rote Patrone; ohne: diese Figur ignoriert der Bodentest.
        /// </summary>
        public static void Auswerfen(Vector3 wo, Vector3 tempo, float laenge, bool schrot, Transform ohne)
        {
            var stufe = RioGefuehlWerte.Stufe;
            if (stufe == RioEffektStufe.Niedrig) return;
            if (_da == null)
            {
                var go = new GameObject("RioHuelsen");
                DontDestroyOnLoad(go);
                _da = go.AddComponent<RioHuelsen>();
                _da.Bauen();
            }
            _da.Werfen(wo, tempo, laenge, schrot, ohne, stufe == RioEffektStufe.Hoch ? Vorrat : 24);
        }

        void Bauen()
        {
            var m = RioKampfMittel.Da;
            var basis = m != null && m.flach != null ? m.flach : null;
            _messing = basis != null ? new Material(basis) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _messing.name = "Huelse_Messing";
            Farbe(_messing, new Color(0.80f, 0.62f, 0.27f));
            _rot = new Material(_messing) { name = "Huelse_Schrot" };
            Farbe(_rot, new Color(0.62f, 0.12f, 0.08f));

            for (int i = 0; i < Vorrat; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "Huelse" + i;
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = _messing;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                _h[i].t = go.transform;
                _h[i].r = r;
            }
        }

        static void Farbe(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
        }

        void Werfen(Vector3 wo, Vector3 tempo, float laenge, bool schrot, Transform ohne, int hoechstens)
        {
            int i = _naechste;
            _naechste = (_naechste + 1) % Mathf.Clamp(hoechstens, 1, Vorrat);
            ref var h = ref _h[i];
            h.aktiv = true;
            h.liegt = false;
            h.lage = wo;
            h.tempo = tempo;
            h.achse = Random.onUnitSphere;
            h.dreh = Random.Range(900f, 1800f);
            h.alter = 0f;
            h.spruenge = 0;
            h.boden = Boden(wo, ohne);
            float dicke = schrot ? 0.02f : Mathf.Clamp(laenge * 0.3f, 0.009f, 0.014f);
            // Zylinder: 2 m hoch, 1 m breit
            h.t.localScale = new Vector3(dicke, laenge * 0.5f, dicke);
            h.t.SetPositionAndRotation(wo, Random.rotation);
            h.r.sharedMaterial = schrot ? _rot : _messing;
            h.t.gameObject.SetActive(true);
        }

        static float Boden(Vector3 wo, Transform ohne)
        {
            int n = Physics.RaycastNonAlloc(wo + Vector3.up * 0.1f, Vector3.down, _treffer, 6f, ~0,
                                            QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, y = wo.y - 6f;
            for (int i = 0; i < n; i++)
            {
                if (ohne != null && _treffer[i].collider.transform.IsChildOf(ohne)) continue;
                if (_treffer[i].distance < best)
                {
                    best = _treffer[i].distance;
                    y = _treffer[i].point.y;
                }
            }
            return y;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float g = Physics.gravity.y;
            for (int i = 0; i < Vorrat; i++)
            {
                ref var h = ref _h[i];
                if (!h.aktiv) continue;
                h.alter += dt;
                if (h.alter > Liegen)
                {
                    h.aktiv = false;
                    h.t.gameObject.SetActive(false);
                    continue;
                }
                if (h.liegt) continue;

                h.tempo.y += g * dt;
                h.lage += h.tempo * dt;
                float rand = h.t.localScale.x * 0.5f;
                if (h.lage.y <= h.boden + rand)
                {
                    h.lage.y = h.boden + rand;
                    if (h.spruenge == 0 || h.tempo.y < -0.6f) Klimpern(h.lage, h.spruenge);
                    h.spruenge++;
                    h.tempo.y = -h.tempo.y * 0.32f;
                    h.tempo.x *= 0.45f;
                    h.tempo.z *= 0.45f;
                    h.dreh *= 0.4f;
                    if (h.spruenge >= 3 || h.tempo.y < 0.25f)
                    {
                        // Liegt: quer auf dem Boden
                        h.liegt = true;
                        h.t.SetPositionAndRotation(h.lage, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
                        continue;
                    }
                }
                h.t.SetPositionAndRotation(h.lage, Quaternion.AngleAxis(h.dreh * dt, h.achse) * h.t.rotation);
            }
        }

        void Klimpern(Vector3 wo, int sprung)
        {
            // Hoechstens alle 40 ms ein Klimpern, sonst rauscht es beim MG
            if (Time.time < _klangAb) return;
            _klangAb = Time.time + 0.04f;
            var m = RioKampfMittel.Da;
            if (m == null || m.huelse == null) return;
            RioKlang.Spielen(m.huelse, wo, sprung == 0 ? 0.22f : 0.12f, Random.Range(0.85f, 1.2f));
        }
    }
}
