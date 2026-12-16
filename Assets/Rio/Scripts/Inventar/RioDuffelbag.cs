using System;
using System.Collections.Generic;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rio.Inventar
{
    /// <summary>
    /// Duffelbag: liegt in der Welt oder wird getragen. Ihr
    /// Inhalt (Heals, Drogen, Bricks, Waffen) steht hier und bleibt hier -
    /// beim Tragen, Ablegen und Wiederaufheben (RioInventar bucht nichts
    /// um). Was sie fasst, sagt RioInventar.BagPlatz / BagWaffenPlatz.
    ///
    /// Liegend: Rigidbody mit Physik (faellt sauber auf den Boden, bleibt
    /// liegen), Collider an. Getragen: kinematisch, Collider aus - so
    /// stoesst sie weder die Figur noch die Kamera, und Schuesse gehen durch.
    ///
    /// Ohne gezogene Waffe haengt sie an den Griffen in der linken Hand und
    /// pendelt beim Gehen (inDerHand). Mit gezogener Waffe braucht die Figur
    /// beide Haende: dann haengt sie am Brust- bzw. Rueckenknochen
    /// (trageOrt, trageDrehung, trageSkala). Jeder Wechsel - Boden, Hand,
    /// Ruecken - gleitet kurz, statt zu springen.
    ///
    /// In der Naehe (reichweite) zeigt die Schnellleiste OEFFNEN (E) und
    /// AUFHEBEN (T); das Bag-Fenster (RioBagFenster) zeigt den Inhalt.
    ///
    /// In der Szene: das Prefab Rio/Prefabs/Inventar/Duffelbag (Modell,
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

        [Header("Getragen in der Hand (ohne gezogene Waffe)")]
        [Tooltip("Ohne gezogene Waffe in der linken Hand; aus: immer auf dem Ruecken.")]
        public bool inDerHand = true;
        [Tooltip("Groesse in der Hand (1 = wie am Boden).")]
        public float handSkala = 0.85f;
        [Tooltip("Wo die Faust den Griff haelt: so weit hinter dem Handgelenk, als Anteil der Unterarmlaenge (die Figur hat keine Fingerknochen).")]
        public float griffTiefe = 0.38f;
        [Tooltip("So viel Grad haengt sie vom Bein weg nach aussen - der Griff bleibt in der Hand, nur die Tasche steckt nicht im Oberschenkel.")]
        [Range(0f, 30f)] public float abspreizen = 11f;
        [Tooltip("Pendeln beim Gehen: 0 haengt starr senkrecht, 1 schwingt frei.")]
        [Range(0f, 1f)] public float pendeln = 0.8f;
        [Tooltip("Wie schnell das Pendeln abklingt (Anteil je 1/60 s, den der Schwung behaelt).")]
        [Range(0.5f, 0.99f)] public float pendelHalten = 0.9f;

        [Header("Getragen mit gezogener Waffe (am Brust-/Rueckenknochen)")]
        [Tooltip("Lage im Knochen (Meter). Der Ursprung der Bag ist ihre Unterseite.")]
        public Vector3 trageOrt = new Vector3(0f, 0.17f, -0.13f);
        [Tooltip("Drehung im Knochen (Grad). -90 um X: die Unterseite liegt am Ruecken an.")]
        public Vector3 trageDrehung = new Vector3(-90f, 0f, 0f);
        [Tooltip("Groesse am Ruecken (1 = wie am Boden).")]
        public float trageSkala = 0.78f;
        [Tooltip("So lange gleitet sie zwischen Boden, Hand und Ruecken (Sekunden).")]
        public float gleiten = 0.22f;

        [Header("Physik am Boden")]
        public float masse = 6f;

        /// <summary>Alle Bags, die gerade in der Welt liegen (nicht getragen).</summary>
        public static readonly List<RioDuffelbag> Liegend = new List<RioDuffelbag>();

        /// <summary>Wird von der Figur getragen (Hand oder Ruecken).</summary>
        public bool Getragen { get; private set; }

        /// <summary>Haengt gerade in der Hand (sonst am Ruecken).</summary>
        public bool InHand { get; private set; }

        Rigidbody _rb;
        Collider[] _collider;
        // Gleiten: von dieser Lage (Welt) zur Ziel-Lage, die jedes Bild neu gerechnet wird
        Vector3 _vonOrt, _zielWelt;
        Quaternion _vonDreh, _zielWeltDreh = Quaternion.identity;
        float _vonSkala = 1f;
        float _gleitAb = -1f;
        bool _gleitet;
        // Getragen
        Transform _ruecken, _hand, _unterarm, _figur;
        Vector3 _griff, _mitte;      // lokal (ohne Skala): Oberkante der Griffe, Mitte
        Vector3 _pendel, _pendelVor; // Welt: Mitte der Bag, voriges Bild
        bool _pendelDa;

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
            GriffMessen();
        }

        /// <summary>Griff (Oberkante Mitte) und Mitte der Bag aus ihren Renderern, lokal.</summary>
        void GriffMessen()
        {
            var rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
            {
                _griff = new Vector3(0f, 0.4f, 0f);
                _mitte = new Vector3(0f, 0.2f, 0f);
                return;
            }
            var w2l = transform.worldToLocalMatrix;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var r in rs)
            {
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var ecke = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y,
                                           (i & 4) == 0 ? b.min.z : b.max.z);
                    var l = w2l.MultiplyPoint3x4(ecke);
                    min = Vector3.Min(min, l);
                    max = Vector3.Max(max, l);
                }
            }
            var c = (min + max) * 0.5f;
            _griff = new Vector3(c.x, max.y, c.z);
            _mitte = c;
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
        /// Tragen: Physik aus, Collider aus; ohne gezogene Waffe in die Hand,
        /// sonst an den Ruecken. Gleitet von der jetzigen Lage hin (animiert)
        /// oder sitzt sofort.
        /// </summary>
        internal void Tragen(Transform ruecken, Transform hand, Transform unterarm, Transform figur, bool animiert)
        {
            Getragen = true;
            Liegend.Remove(this);
            PhysikAn(false);
            _ruecken = ruecken;
            _hand = hand;
            _unterarm = unterarm;
            _figur = figur;
            if (ruecken == null && hand == null)
            {
                gameObject.SetActive(false);
                return;
            }
            InHand = HandWaehlen();
            transform.SetParent(InHand ? _figur : _ruecken, true);
            _pendelDa = false;
            if (animiert && gleiten > 0f) GleitenAb();
            else Setzen();
        }

        /// <summary>
        /// Auf den Boden: zurueck in die aktive Szene, gleitet an den Ort und
        /// liegt dann mit Physik (faellt die letzten Zentimeter selbst).
        /// </summary>
        internal void Ablegen(Vector3 ort, Quaternion drehung)
        {
            bool warSichtbar = gameObject.activeSelf;
            Getragen = false;
            InHand = false;
            _ruecken = _hand = _unterarm = _figur = null;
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
                Setzen();
                PhysikAn(true);
            }
        }

        /// <summary>In die Hand nur ohne gezogene Waffe (die braucht beide Haende).</summary>
        bool HandWaehlen() => inDerHand && _hand != null && _figur != null && RioInventar.LinkeHandFrei();

        void GleitenAb()
        {
            _vonOrt = transform.position;
            _vonDreh = transform.rotation;
            _vonSkala = transform.lossyScale.x;
            _gleitAb = Time.time;
            _gleitet = true;
        }

        void LateUpdate()
        {
            if (Getragen)
            {
                // Waffe gezogen oder weggesteckt: Hand bzw. Ruecken wechseln
                bool hand = HandWaehlen();
                if (hand != InHand && (hand ? _figur : _ruecken) != null)
                {
                    InHand = hand;
                    transform.SetParent(hand ? _figur : _ruecken, true);
                    _pendelDa = false;
                    if (gleiten > 0f) GleitenAb();
                }
            }
            else if (!_gleitet) return;

            if (!_gleitet)
            {
                Setzen();
                return;
            }
            float t = Mathf.Clamp01((Time.time - _gleitAb) / Mathf.Max(0.01f, gleiten));
            float s = Mathf.SmoothStep(0f, 1f, t);
            Ziel(out var ort, out var dreh, out var skala);
            Anwenden(Vector3.Lerp(_vonOrt, ort, s), Quaternion.Slerp(_vonDreh, dreh, s), Mathf.Lerp(_vonSkala, skala, s));
            if (t < 1f) return;
            _gleitet = false;
            if (!Getragen) PhysikAn(true);
        }

        void Setzen()
        {
            Ziel(out var ort, out var dreh, out var skala);
            Anwenden(ort, dreh, skala);
        }

        void Anwenden(Vector3 ort, Quaternion dreh, float skala)
        {
            transform.SetPositionAndRotation(ort, dreh);
            var p = transform.parent;
            float ps = p != null ? Mathf.Max(1e-4f, p.lossyScale.x) : 1f;
            transform.localScale = Vector3.one * (skala / ps);
        }

        /// <summary>Wo sie jetzt hingehoert (Welt): Boden, Hand oder Ruecken.</summary>
        void Ziel(out Vector3 ort, out Quaternion dreh, out float skala)
        {
            if (!Getragen)
            {
                ort = _zielWelt;
                dreh = _zielWeltDreh;
                skala = 1f;
            }
            else if (InHand && _hand != null && _figur != null)
            {
                InDerHand(out ort, out dreh, out skala);
            }
            else if (_ruecken != null)
            {
                ort = _ruecken.TransformPoint(trageOrt);
                dreh = _ruecken.rotation * Quaternion.Euler(trageDrehung);
                skala = trageSkala * _ruecken.lossyScale.x;
            }
            else
            {
                ort = transform.position;
                dreh = transform.rotation;
                skala = transform.lossyScale.x;
            }
        }

        /// <summary>
        /// An den Griffen in der Hand: der Griff sitzt in der Faust (vom
        /// Handgelenk in Unterarm-Richtung weiter), die Mitte der Bag haengt
        /// als Pendel darunter (Verlet), um abspreizen nach aussen gekippt,
        /// die Laengsachse zeigt in Gehrichtung.
        /// </summary>
        void InDerHand(out Vector3 ort, out Quaternion dreh, out float skala)
        {
            skala = handSkala;
            Vector3 griff = _hand.position;
            if (_unterarm != null) griff += (_hand.position - _unterarm.position) * griffTiefe;
            float laenge = Mathf.Max(0.05f, (_griff.y - _mitte.y) * skala);
            Vector3 senkrecht = griff + Vector3.down * laenge;
            float dt = Time.deltaTime;
            if (!_pendelDa || dt <= 0f)
            {
                if (!_pendelDa) _pendel = _pendelVor = senkrecht;
                _pendelDa = true;
            }
            else
            {
                // Schwung behalten (bildratenfest), Schwerkraft, Laenge halten
                Vector3 neu = _pendel + (_pendel - _pendelVor) * Mathf.Pow(pendelHalten, dt * 60f)
                            + Physics.gravity * (dt * dt);
                Vector3 d = neu - griff;
                if (d.sqrMagnitude < 1e-6f) d = Vector3.down;
                // Hoechstens 35 Grad aus dem Lot
                d = Vector3.RotateTowards(Vector3.down, d.normalized, 35f * Mathf.Deg2Rad, 0f);
                _pendelVor = _pendel;
                _pendel = griff + d * laenge;
            }
            // Pendelrichtung, dann vom Bein weg gekippt (linke Hand: nach links)
            Vector3 richtung = Vector3.Lerp(senkrecht, _pendel, pendeln) - griff;
            if (richtung.sqrMagnitude < 1e-6f) richtung = Vector3.down;
            // (positiv um die Blickachse kippte nach rechts, also negativ)
            var kipp = Quaternion.AngleAxis(-abspreizen, _figur.forward);
            Vector3 mitte = griff + kipp * richtung.normalized * laenge;
            Vector3 oben = (griff - mitte).normalized;
            Vector3 vorn = Vector3.ProjectOnPlane(_figur.forward, oben);
            if (vorn.sqrMagnitude < 1e-6f) vorn = _figur.forward;
            // Lokales X (die Laenge der Bag) in Gehrichtung, lokales Y nach oben
            dreh = Quaternion.LookRotation(Vector3.Cross(vorn.normalized, oben), oben);
            ort = griff - dreh * (_griff * skala);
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
