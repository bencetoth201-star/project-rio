using System;
using System.Collections.Generic;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rio.Inventar
{
    /// <summary>
    /// Duffelbag: liegt in der Welt oder wird getragen. Ihr Inhalt (Heals,
    /// Drogen, Bricks, Waffen) steht hier und bleibt hier - beim Tragen,
    /// Ablegen und Wiederaufheben (RioInventar bucht nichts um). Was sie
    /// fasst, sagt RioInventar.BagPlatz / BagWaffenPlatz.
    ///
    /// In der Naehe (reichweite) zeigt die Schnellleiste OEFFNEN (E) und
    /// AUFHEBEN (T); das Bag-Fenster (RioBagFenster) zeigt den Inhalt mit
    /// Nehmen und Reinlegen. Getragen ist sie ausgeblendet und haengt an
    /// keiner Szene (DontDestroyOnLoad), abgelegt kommt sie in die aktive
    /// Szene zurueck.
    ///
    /// In der Szene: das Prefab RioInventar/Prefabs/Duffelbag (Modell,
    /// Collider). Ohne eigenes Modell baut sie sich eine schlichte Tasche,
    /// ohne Collider einen passenden BoxCollider.
    /// </summary>
    [AddComponentMenu("Rio/Duffelbag")]
    public class RioDuffelbag : MonoBehaviour
    {
        [Serializable]
        public class Waffe
        {
            public RioWaffenDaten daten;
            [Tooltip("-1: volles Magazin.")]
            public int magazin = -1;
            public int reserve;

            public static Waffe Aus(RioWaffenInventar.Eintrag e) =>
                new Waffe { daten = e.daten, magazin = e.magazin, reserve = e.reserve };
        }

        [Header("Inhalt")]
        public int heals;
        public int packungen;
        public int bricks;
        public List<Waffe> waffen = new List<Waffe>();

        [Tooltip("So nah muss der Spieler sein, um sie zu oeffnen oder aufzuheben (m).")]
        public float reichweite = 2.2f;

        /// <summary>Alle Bags, die gerade in der Welt liegen.</summary>
        public static readonly List<RioDuffelbag> Liegend = new List<RioDuffelbag>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => Liegend.Clear();

        void Awake()
        {
            if (GetComponentInChildren<Renderer>() == null) AussehenBauen();
            if (GetComponentInChildren<Collider>() == null) ColliderBauen();
        }

        void OnEnable()
        {
            if (!Liegend.Contains(this)) Liegend.Add(this);
        }

        void OnDisable() => Liegend.Remove(this);

        // ------------------------------------------------ Inhalt

        public int Anzahl(RioGut g) => g == RioGut.Heal ? heals : g == RioGut.Packung ? packungen : bricks;

        void Setzen(RioGut g, int n)
        {
            n = Mathf.Max(0, n);
            if (g == RioGut.Heal) heals = n;
            else if (g == RioGut.Packung) packungen = n;
            else bricks = n;
        }

        /// <summary>Dazu, hoechstens bis platz. Gibt zurueck, wie viel genommen wurde.</summary>
        public int Dazu(RioGut g, int n, int platz)
        {
            int k = Mathf.Clamp(n, 0, Mathf.Max(0, platz - Anzahl(g)));
            Setzen(g, Anzahl(g) + k);
            return k;
        }

        /// <summary>Weg, so viel da ist. Gibt zurueck, wie viel weg ist.</summary>
        public int Weg(RioGut g, int n)
        {
            int k = Mathf.Clamp(n, 0, Anzahl(g));
            Setzen(g, Anzahl(g) - k);
            return k;
        }

        public bool Leer => heals <= 0 && packungen <= 0 && bricks <= 0 && waffen.Count == 0;

        public void Leeren()
        {
            heals = packungen = bricks = 0;
            waffen.Clear();
        }

        /// <summary>
        /// Tragen: ausblenden und aus der Szene nehmen (ueberlebt einen
        /// Szenenwechsel). Ablegen: zurueck in die aktive Szene und zeigen.
        /// </summary>
        internal void Tragen(bool an)
        {
            if (an)
            {
                transform.SetParent(null, true);
                gameObject.SetActive(false);
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                var szene = SceneManager.GetActiveScene();
                if (szene.IsValid() && gameObject.scene != szene) SceneManager.MoveGameObjectToScene(gameObject, szene);
                gameObject.SetActive(true);
            }
        }

        /// <summary>Die naechste Bag in Reichweite, oder null.</summary>
        public static RioDuffelbag Naechste(Vector3 p)
        {
            RioDuffelbag beste = null;
            float best = float.MaxValue;
            foreach (var b in Liegend)
            {
                if (b == null) continue;
                float d = (b.transform.position - p).sqrMagnitude;
                if (d <= b.reichweite * b.reichweite && d < best)
                {
                    best = d;
                    beste = b;
                }
            }
            return beste;
        }

        // ------------------------------------------------ ohne Prefab

        /// <summary>Schlichte Tasche: dunkelgruener Koerper, brauner Griff.</summary>
        void AussehenBauen()
        {
            Teil(PrimitiveType.Capsule, new Vector3(0f, 0.19f, 0f), Quaternion.Euler(0f, 0f, 90f),
                 new Vector3(0.38f, 0.36f, 0.38f), new Color(0.16f, 0.29f, 0.21f));
            Teil(PrimitiveType.Cube, new Vector3(0f, 0.39f, 0f), Quaternion.identity,
                 new Vector3(0.3f, 0.035f, 0.06f), new Color(0.35f, 0.24f, 0.17f));
        }

        /// <summary>BoxCollider um alle Renderer (Spieler laeuft nicht hindurch, Strahlen treffen).</summary>
        void ColliderBauen()
        {
            var rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            var c = gameObject.AddComponent<BoxCollider>();
            c.center = transform.InverseTransformPoint(b.center);
            var s = transform.lossyScale;
            c.size = new Vector3(b.size.x / Mathf.Max(1e-4f, s.x), b.size.y / Mathf.Max(1e-4f, s.y), b.size.z / Mathf.Max(1e-4f, s.z));
        }

        void Teil(PrimitiveType art, Vector3 pos, Quaternion dreh, Vector3 groesse, Color farbe)
        {
            var go = GameObject.CreatePrimitive(art);
            go.name = "Aussehen";
            var c = go.GetComponent<Collider>();
            if (c != null) DestroyImmediate(c);
            go.transform.SetParent(transform, false);
            go.transform.SetLocalPositionAndRotation(pos, dreh);
            go.transform.localScale = groesse;
            var r = go.GetComponent<Renderer>();
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", farbe);
            mpb.SetColor("_Color", farbe);
            r.SetPropertyBlock(mpb);
        }
    }
}
