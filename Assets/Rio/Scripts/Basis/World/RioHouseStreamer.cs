using System.Collections.Generic;
using UnityEngine;

namespace Rio.World
{
    /// <summary>
    /// Haelt um den Spieler herum die echten Hausmodelle vor und raeumt sie
    /// hinter ihm wieder weg. Weiter draussen bleiben die groben Kloetze
    /// stehen, damit die Skyline nicht abreisst.
    ///
    /// Zwei Radien statt einem: geladen wird ab <see cref="nearRadius"/>,
    /// entladen erst ab nearRadius + <see cref="hysteresis"/>. Ohne diesen
    /// Abstand wuerde ein Chunk an der Grenze bei jedem Schritt laden und
    /// entladen.
    ///
    /// Pro Frame wird nur eine begrenzte Zahl Haeuser erzeugt, sonst gibt es
    /// beim Betreten eines neuen Chunks einen Ruckler.
    /// </summary>
    public class RioHouseStreamer : MonoBehaviour
    {
        [Header("Daten")]
        public RioHouseWorld world;
        public Transform player;
        [Tooltip("Wurzel der groben Kloetze. Kinder heissen LOD_<cx>_<cz>.")]
        public Transform farLodRoot;

        [Header("Sichtweite")]
        [Tooltip("Ab hier stehen echte Haeuser.")]
        public float nearRadius = 800f;
        [Tooltip("Zusatzabstand fuers Entladen, gegen Flackern an der Grenze.")]
        public float hysteresis = 180f;

        [Header("Budget")]
        [Tooltip("Hoechstens so viele Haeuser pro Frame erzeugen.")]
        public int spawnsPerFrame = 60;
        [Tooltip("So viele verlassene Bereiche bleiben abgeschaltet im Speicher. "
               + "Zurueckgehen ist dann sofort da, statt alles neu zu bauen.")]
        public int cacheChunks = 40;
        [Tooltip("Sekunden zwischen zwei Pruefungen, welche Chunks dran sind.")]
        public float updateInterval = 0.25f;

        [Header("Kollision")]
        public bool addColliders = true;

        [Header("Zusammenfassen")]
        [Tooltip("Faltet die Haeuser eines Bereichs nach dem Bauen zu wenigen "
               + "Meshes zusammen. Jedes Modell hat rund 16 Materialslots - ohne "
               + "das werden aus 13.000 Haeusern ueber 200.000 Renderer, und daran "
               + "erstickt die Grafikkarte, nicht an den Dreiecken.")]
        public bool combineChunks = true;

        readonly Dictionary<int, GameObject> _loaded = new Dictionary<int, GameObject>();

        // Verlassene Bereiche werden nicht geloescht, sondern nur abgeschaltet
        // und hier geparkt. Wer hin und her laeuft, soll nicht jedes Mal
        // zusehen, wie sich das Viertel neu aufbaut.
        readonly Dictionary<int, GameObject> _cache = new Dictionary<int, GameObject>();
        readonly Queue<int> _cacheOrder = new Queue<int>();
        readonly Dictionary<int, Transform> _farLod = new Dictionary<int, Transform>();
        readonly Queue<int> _toLoad = new Queue<int>();
        readonly HashSet<int> _queued = new HashSet<int>();

        float _nextCheck;
        Transform _root;

        public int LoadedChunks => _loaded.Count;
        public int QueuedChunks => _toLoad.Count;
        public int CachedChunks => _cache.Count;

        void Awake()
        {
            _root = new GameObject("StreamedHouses").transform;
            _root.SetParent(transform, false);
            IndexFarLod();

            if (player == null)
            {
                var p = GameObject.Find("Player");
                if (p != null) player = p.transform;
            }
        }

        void IndexFarLod()
        {
            _farLod.Clear();
            if (farLodRoot == null || world == null) return;

            foreach (Transform child in farLodRoot)
            {
                // Name: LOD_<cx>_<cz>
                var parts = child.name.Split('_');
                if (parts.Length != 3) continue;
                if (!int.TryParse(parts[1], out int cx)) continue;
                if (!int.TryParse(parts[2], out int cz)) continue;
                _farLod[world.ChunkIndex(cx, cz)] = child;
            }
        }

        void Update()
        {
            if (world == null || world.placements == null || player == null) return;

            if (Time.time >= _nextCheck)
            {
                _nextCheck = Time.time + updateInterval;
                Refresh();
            }

            DrainQueue();
        }

        void Refresh()
        {
            Vector3 p = player.position;
            float loadSq = nearRadius * nearRadius;
            float unloadSq = (nearRadius + hysteresis) * (nearRadius + hysteresis);

            int reach = Mathf.CeilToInt((nearRadius + hysteresis) / world.chunkSize) + 1;
            world.WorldToChunk(p, out int pcx, out int pcz);

            // Laden, was nah genug ist
            for (int cx = pcx - reach; cx <= pcx + reach; cx++)
            for (int cz = pcz - reach; cz <= pcz + reach; cz++)
            {
                if (!world.InRange(cx, cz)) continue;
                int idx = world.ChunkIndex(cx, cz);
                if (world.chunkCount[idx] == 0) continue;
                if (_loaded.ContainsKey(idx) || _queued.Contains(idx)) continue;

                if (DistanceSq(p, cx, cz) <= loadSq)
                {
                    _toLoad.Enqueue(idx);
                    _queued.Add(idx);
                }
            }

            // Entladen, was zu weit weg ist
            if (_loaded.Count > 0)
            {
                var drop = new List<int>();
                foreach (var kv in _loaded)
                {
                    int idx = kv.Key;
                    int cx = idx % world.chunksX;
                    int cz = idx / world.chunksX;
                    if (DistanceSq(p, cx, cz) > unloadSq) drop.Add(idx);
                }
                foreach (int idx in drop) Unload(idx);
            }
        }

        /// <summary>Abstand vom Spieler zum naechsten Punkt des Chunk-Rechtecks.</summary>
        float DistanceSq(Vector3 p, int cx, int cz)
        {
            float minX = world.worldMin.x + cx * world.chunkSize;
            float minZ = world.worldMin.y + cz * world.chunkSize;
            float dx = Mathf.Max(minX - p.x, 0f, p.x - (minX + world.chunkSize));
            float dz = Mathf.Max(minZ - p.z, 0f, p.z - (minZ + world.chunkSize));
            return dx * dx + dz * dz;
        }

        void DrainQueue()
        {
            int budget = spawnsPerFrame;

            while (budget > 0 && _toLoad.Count > 0)
            {
                int idx = _toLoad.Peek();
                if (_loaded.ContainsKey(idx)) { _toLoad.Dequeue(); _queued.Remove(idx); continue; }

                budget -= LoadChunk(idx, budget);
                _toLoad.Dequeue();
                _queued.Remove(idx);
            }
        }

        int LoadChunk(int idx, int budget)
        {
            int start = world.chunkStart[idx];
            int count = world.chunkCount[idx];
            if (count == 0) return 0;

            // Schon mal gebaut? Dann nur wieder anschalten.
            if (_cache.TryGetValue(idx, out var parked) && parked != null)
            {
                _cache.Remove(idx);
                parked.SetActive(true);
                _loaded[idx] = parked;
                SetFarLod(idx, false);
                return 0;
            }

            var holder = new GameObject($"Chunk_{idx}");
            holder.transform.SetParent(_root, false);

            for (int i = 0; i < count; i++)
            {
                var pl = world.placements[start + i];
                var prefab = world.models[pl.model];
                if (prefab == null) continue;

                var go = Instantiate(prefab, pl.position, Quaternion.Euler(0f, pl.yaw, 0f), holder.transform);
                go.name = prefab.name;

                var farben = go.GetComponent<RioHausFarben>();
                if (farben == null) farben = go.AddComponent<RioHausFarben>();
                farben.seed = pl.colorSeed;

                int hitboxen = HitboxenEinrichten(go, addColliders);

                bool isRoad = world.modelIsRoad != null && world.modelIsRoad[pl.model];
                var lot = world.modelLot[pl.model];

                if (addColliders && hitboxen == 0 && !isRoad)
                {
                    // Nur wenn das Modell keine eigene Hitbox mitbringt: ein
                    // Quader um das ganze Haus. Billig und fuers Anstossen
                    // ausreichend.
                    float h = world.modelHeight[pl.model];
                    var box = go.AddComponent<BoxCollider>();
                    box.size = new Vector3(lot.x, h, lot.y);
                    box.center = new Vector3(0f, h * 0.5f, 0f);
                }
                else if (addColliders && hitboxen == 0)
                {
                    // Dasselbe fuer Strassen ohne Hitbox: eine flache Platte
                    // knapp unter der Oberflaeche, damit man nicht
                    // hindurchfaellt.
                    var box = go.AddComponent<BoxCollider>();
                    box.size = new Vector3(lot.x, 0.30f, lot.y);
                    box.center = new Vector3(0f, -0.15f, 0f);
                }
            }

            if (combineChunks)
            {
                // Erst faerben lassen, dann zusammenfassen: RioHausFarben
                // erzeugt beim Aktivieren geteilte Materialvarianten, und nur
                // nach gleichem Material laesst sich etwas zusammenlegen.
                StaticBatchingUtility.Combine(holder);
            }

            _loaded[idx] = holder;
            SetFarLod(idx, false);
            return count;
        }

        void Unload(int idx)
        {
            if (_loaded.TryGetValue(idx, out var go) && go != null)
            {
                go.SetActive(false);
                _cache[idx] = go;
                _cacheOrder.Enqueue(idx);
                Trim();
            }
            _loaded.Remove(idx);
            SetFarLod(idx, true);
        }

        /// <summary>Haelt den Parkplatz auf cacheChunks begrenzt, aelteste zuerst.</summary>
        void Trim()
        {
            while (_cacheOrder.Count > 0 && _cache.Count > cacheChunks)
            {
                int old = _cacheOrder.Dequeue();
                if (_cache.TryGetValue(old, out var go))
                {
                    _cache.Remove(old);
                    if (go != null) Destroy(go);
                }
            }
        }

        void SetFarLod(int idx, bool visible)
        {
            if (_farLod.TryGetValue(idx, out var t) && t != null)
                t.gameObject.SetActive(visible);
        }

        void OnDisable()
        {
            foreach (var kv in _farLod)
                if (kv.Value != null) kv.Value.gameObject.SetActive(true);
        }

        /// <summary>
        /// Macht aus den mitgelieferten Hitbox-Gittern Collider und schaltet
        /// sie unsichtbar. Liefert, wie viele gefunden wurden.
        ///
        /// Die Modelle enthalten Knoten "...__kollision" und
        /// "...__trigger_n": vereinfachte Formen, die in Blender magenta
        /// eingefaerbt sind, damit man sie dort sieht. Im Spiel sind sie
        /// Geometrie, keine Grafik.
        ///
        /// Vorher benutzte der Streamer sie nicht und legte stattdessen
        /// einen Quader um jedes Modell. Fuer ein Haus geht das, fuer eine
        /// Strassenkachel nicht: die hat einen erhoehten Gehweg, einen
        /// Bordstein, Laternenmasten und Baeume. Mit einem flachen Quader
        /// stand die Figur mit den Fuessen im Gehweg und lief durch Masten
        /// und Baeume hindurch.
        ///
        /// Die Hitboxen sind klein - eine gerade Strassenkachel hat 154
        /// Ecken -, ein MeshCollider darauf ist also bezahlbar.
        /// </summary>
        static int HitboxenEinrichten(GameObject go, bool mitCollider)
        {
            int n = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                string name = mf.gameObject.name;
                bool kollision = name.Contains(RioKollision.KollisionTag);
                bool trigger = name.Contains(RioKollision.TriggerTag);
                if (!kollision && !trigger) continue;

                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;

                n++;
                if (!mitCollider || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0)
                    continue;

                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                if (trigger)
                {
                    mc.convex = true;
                    mc.isTrigger = true;
                }
            }
            return n;
        }

    }
}
