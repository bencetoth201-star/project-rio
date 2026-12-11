using System;
using System.Collections.Generic;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rio.Inventar
{
    /// <summary>
    /// Duffelbag: liegt in der Welt oder haengt getragen am Ruecken. Ihr
    /// Inhalt (Heals, Drogen, Bricks, Waffen) steht hier und bleibt hier -
    /// beim Tragen, Ablegen und Wiederaufheben (RioInventar bucht nichts
    /// um). Was sie fasst, sagt RioInventar.BagPlatz / BagWaffenPlatz.
    ///
    /// Liegend: Rigidbody mit Physik (faellt sauber auf den Boden, bleibt
    /// liegen), Collider an. Getragen: kinematisch, Collider aus, als Kind
    /// am Brust- bzw. Rueckenknochen der Figur mit einstellbarem Versatz
    /// (trageOrt, trageDrehung, trageSkala) - so stoesst sie weder die
    /// Figur noch die Kamera, und Schuesse gehen durch. Beim Wechsel
    /// gleitet sie kurz vom Boden auf den Ruecken bzw. zurueck.
    ///
    /// In der Naehe (reichweite) zeigt die Schnellleiste OEFFNEN (E) und
    /// AUFHEBEN (T); das Bag-Fenster (RioBagFenster) zeigt den Inhalt.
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
        [Tooltip("Pillen (Drogenpackungen).")]
        public int packungen;
        public int bricks;
        public int chicks;
        public int zigarren;
        public List<Waffe> waffen = new List<Waffe>();

        [Tooltip("So nah muss der Spieler sein, um sie zu oeffnen oder aufzuheben (m).")]
        public float reichweite = 2.2f;

        [Header("Getragen (am Brust-/Rueckenknochen)")]
        [Tooltip("Lage im Knochen (Meter). Der Ursprung der Bag ist ihre Unterseite.")]
        public Vector3 trageOrt = new Vector3(0f, 0.17f, -0.13f);
        [Tooltip("Drehung im Knochen (Grad). -90 um X: die Unterseite liegt am Ruecken an.")]
        public Vector3 trageDrehung = new Vector3(-90f, 0f, 0f);
        [Tooltip("Groesse am Ruecken (1 = wie am Boden).")]
        public float trageSkala = 0.78f;
        [Tooltip("So lange gleitet sie vom Boden auf den Ruecken bzw. zurueck (Sekunden).")]
        public float gleiten = 0.22f;

        [Header("Physik am Boden")]
        public float masse = 6f;

        /// <summary>Alle Bags, die gerade in der Welt liegen (nicht getragen).</summary>
        public static readonly List<RioDuffelbag> Liegend = new List<RioDuffelbag>();

        /// <summary>Haengt am Ruecken der Figur.</summary>
        public bool Getragen { get; private set; }

        Rigidbody _rb;
        Collider[] _collider;
        // Gleiten: von dieser Lage (im aktuellen Eltern-Raum) zur Ziel-Lage
        Vector3 _vonOrt, _vonSkala, _zielWelt;
        Quaternion _vonDreh, _zielWeltDreh = Quaternion.identity;
        float _gleitAb = -1f;
        bool _gleitet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => Liegend.Clear();

        void Awake()
        {
            if (GetComponentInChildren<Renderer>() == null) AussehenBauen();
            if (GetComponentInChildren<Collider>() == null) ColliderBauen();
            _collider = GetComponentsInChildren<Collider>();
            _rb = GetComponent<Rigidbody>();
            if (_rb == null) _rb = gameObject.AddComponent<Rigidbody>();
            _rb.mass = masse;
            _rb.linearDamping = 0.4f;
            _rb.angularDamping = 1.5f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        void OnEnable()
        {
            if (!Getragen && !Liegend.Contains(this)) Liegend.Add(this);
        }

        void OnDisable() => Liegend.Remove(this);

        // ------------------------------------------------ Inhalt

        public int Anzahl(RioGut g)
        {
            switch (g)
            {
                case RioGut.Heal: return heals;
                case RioGut.Packung: return packungen;
                case RioGut.Brick: return bricks;
                case RioGut.Chick: return chicks;
                default: return zigarren;
            }
        }

        void Setzen(RioGut g, int n)
        {
            n = Mathf.Max(0, n);
            switch (g)
            {
                case RioGut.Heal: heals = n; break;
                case RioGut.Packung: packungen = n; break;
                case RioGut.Brick: bricks = n; break;
                case RioGut.Chick: chicks = n; break;
                default: zigarren = n; break;
            }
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

        public bool Leer
        {
            get
            {
                foreach (var g in RioInventar.Gueter)
                    if (Anzahl(g) > 0) return false;
                return waffen.Count == 0;
            }
        }

        public void Leeren()
        {
            foreach (var g in RioInventar.Gueter) Setzen(g, 0);
            waffen.Clear();
        }

        // ------------------------------------------------ Tragen und Ablegen

        /// <summary>
        /// Auf den Ruecken: Physik aus, Collider aus, als Kind an den
        /// Knochen; gleitet von der jetzigen Lage hin (animiert) oder sitzt sofort.
        /// </summary>
        internal void Tragen(Transform knochen, bool animiert)
        {
            Getragen = true;
            Liegend.Remove(this);
            PhysikAn(false);
            if (knochen == null)
            {
                gameObject.SetActive(false);
                return;
            }
            transform.SetParent(knochen, true);
            if (animiert && gleiten > 0f) GleitenAb();
            else ZielSetzen();
        }

        /// <summary>
        /// Auf den Boden: zurueck in die aktive Szene, gleitet an den Ort und
        /// liegt dann mit Physik (faellt die letzten Zentimeter selbst).
        /// </summary>
        internal void Ablegen(Vector3 ort, Quaternion drehung)
        {
            bool warSichtbar = gameObject.activeSelf;
            Getragen = false;
            transform.SetParent(null, true);
            var szene = SceneManager.GetActiveScene();
            if (szene.IsValid() && gameObject.scene != szene) SceneManager.MoveGameObjectToScene(gameObject, szene);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (!Liegend.Contains(this)) Liegend.Add(this);
            _zielWelt = ort + Vector3.up * 0.02f;
            _zielWeltDreh = drehung;
            if (warSichtbar && gleiten > 0f) GleitenAb();
            else
            {
                ZielSetzen();
                PhysikAn(true);
            }
        }

        void GleitenAb()
        {
            _vonOrt = transform.localPosition;
            _vonDreh = transform.localRotation;
            _vonSkala = transform.localScale;
            _gleitAb = Time.time;
            _gleitet = true;
        }

        void ZielSetzen()
        {
            if (Getragen)
            {
                transform.SetLocalPositionAndRotation(trageOrt, Quaternion.Euler(trageDrehung));
                transform.localScale = Vector3.one * trageSkala;
            }
            else
            {
                transform.SetPositionAndRotation(_zielWelt, _zielWeltDreh);
                transform.localScale = Vector3.one;
            }
        }

        void LateUpdate()
        {
            if (!_gleitet) return;
            float t = Mathf.Clamp01((Time.time - _gleitAb) / Mathf.Max(0.01f, gleiten));
            float s = Mathf.SmoothStep(0f, 1f, t);
            if (Getragen)
            {
                transform.localPosition = Vector3.Lerp(_vonOrt, trageOrt, s);
                transform.localRotation = Quaternion.Slerp(_vonDreh, Quaternion.Euler(trageDrehung), s);
                transform.localScale = Vector3.Lerp(_vonSkala, Vector3.one * trageSkala, s);
            }
            else
            {
                // Ohne Eltern sind die lokalen Werte die Weltwerte
                transform.position = Vector3.Lerp(_vonOrt, _zielWelt, s);
                transform.rotation = Quaternion.Slerp(_vonDreh, _zielWeltDreh, s);
                transform.localScale = Vector3.Lerp(_vonSkala, Vector3.one, s);
            }
            if (t < 1f) return;
            _gleitet = false;
            ZielSetzen();
            if (!Getragen) PhysikAn(true);
        }

        /// <summary>Physik und Collider an (liegend) oder aus (getragen).</summary>
        void PhysikAn(bool an)
        {
            if (_collider != null)
                foreach (var c in _collider)
                    if (c != null) c.enabled = an;
            if (_rb == null) return;
            if (an)
            {
                _rb.isKinematic = false;
                _rb.detectCollisions = true;
                _rb.interpolation = RigidbodyInterpolation.Interpolate;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _rb.WakeUp();
            }
            else
            {
                if (!_rb.isKinematic)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                }
                _rb.isKinematic = true;
                _rb.detectCollisions = false;
                // Am Knochen bewegt die Animation sie, nicht die Physik
                _rb.interpolation = RigidbodyInterpolation.None;
            }
        }

        // ------------------------------------------------ Suche

        /// <summary>Die naechste liegende Bag in Reichweite, oder null.</summary>
        public static RioDuffelbag Naechste(Vector3 p) => Naechste(p, -1f);

        /// <summary>Die naechste liegende Bag innerhalb weite (kleiner 0: ihre eigene Reichweite).</summary>
        public static RioDuffelbag Naechste(Vector3 p, float weite)
        {
            RioDuffelbag beste = null;
            float best = float.MaxValue;
            foreach (var b in Liegend)
            {
                if (b == null || b.Getragen || !b.isActiveAndEnabled) continue;
                float r = weite >= 0f ? weite : b.reichweite;
                float d = (b.transform.position - p).sqrMagnitude;
                if (d <= r * r && d < best)
                {
                    best = d;
                    beste = b;
                }
            }
            return beste;
        }

        /// <summary>
        /// Der Boden unter einem Punkt (sonst der Punkt selbst). Trifft
        /// nichts von ohne (Spieler), keine Bag und keine Trigger.
        /// </summary>
        public static Vector3 Boden(Vector3 ort, Transform ohne)
        {
            var treffer = Physics.RaycastAll(ort + Vector3.up * 1.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 punkt = ort;
            foreach (var h in treffer)
            {
                if (ohne != null && h.transform.IsChildOf(ohne)) continue;
                if (h.collider.GetComponentInParent<RioDuffelbag>() != null) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    punkt = h.point;
                }
            }
            return punkt;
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
