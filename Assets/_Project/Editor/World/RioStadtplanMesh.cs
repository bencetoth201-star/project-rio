using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rio.WorldGen
{
    /// <summary>
    /// Sammelt Geometrie fuer ein Gitter mit mehreren Materialien (ein
    /// Untergitter je Material). Anders als <see cref="MeshBucket"/> teilen
    /// sich Dreiecke ihre Ecken: Gelaende und Fahrbahnstreifen werden dadurch
    /// glatt und brauchen ein Drittel der Ecken.
    /// </summary>
    public sealed class RioEimer
    {
        public readonly List<Vector3> V = new List<Vector3>(1024);
        public List<Vector3> N;   // optional: eigene Normalen statt RecalculateNormals
        readonly Dictionary<Material, List<int>> _idx = new Dictionary<Material, List<int>>();
        readonly List<Material> _reihe = new List<Material>();

        public bool Leer => V.Count == 0;
        public int Ecken => V.Count;

        public int Punkt(Vector3 p) { V.Add(p); return V.Count - 1; }

        List<int> Liste(Material m)
        {
            if (!_idx.TryGetValue(m, out var l)) { _idx[m] = l = new List<int>(); _reihe.Add(m); }
            return l;
        }

        public void Dreieck(Material m, int a, int b, int c)
        {
            var l = Liste(m);
            l.Add(a); l.Add(b); l.Add(c);
        }

        /// <summary>Viereck a-b-c-d; Vorderseite nach Unity-Regel: Normale = (b-a) x (c-a).</summary>
        public void Viereck(Material m, int a, int b, int c, int d)
        {
            Dreieck(m, a, b, c);
            Dreieck(m, a, c, d);
        }

        /// <summary>Viereck, das sicher in Richtung <paramref name="nach"/> schaut.</summary>
        public void Viereck(Material m, int a, int b, int c, int d, Vector3 nach)
        {
            Vector3 n = Vector3.Cross(V[b] - V[a], V[c] - V[a]) + Vector3.Cross(V[c] - V[a], V[d] - V[a]);
            if (Vector3.Dot(n, nach) < 0f) Viereck(m, a, d, c, b);
            else Viereck(m, a, b, c, d);
        }

        public void Dreieck(Material m, int a, int b, int c, Vector3 nach)
        {
            Vector3 n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
            if (Vector3.Dot(n, nach) < 0f) Dreieck(m, a, c, b);
            else Dreieck(m, a, b, c);
        }

        /// <summary>Viereck aus vier neuen Ecken.</summary>
        public void Flaeche(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nach)
        {
            int i = V.Count;
            V.Add(a); V.Add(b); V.Add(c); V.Add(d);
            Viereck(m, i, i + 1, i + 2, i + 3, nach);
        }

        /// <summary>Quader, um yaw gedreht; ohne Boden.</summary>
        public void Kasten(Material m, Vector3 mitte, Vector3 groesse, Quaternion rot)
        {
            Vector3 h = groesse * 0.5f;
            Vector3 P(int sx, int sy, int sz) => mitte + rot * new Vector3(sx * h.x, sy * h.y, sz * h.z);
            Vector3 r = rot * Vector3.right, f = rot * Vector3.forward;
            Flaeche(m, P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), P(1, -1, -1), r);
            Flaeche(m, P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), P(-1, -1, 1), -r);
            Flaeche(m, P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1), Vector3.up);
            Flaeche(m, P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), P(1, -1, 1), f);
            Flaeche(m, P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), P(-1, -1, -1), -f);
        }

        public int Dreiecke
        {
            get { int n = 0; foreach (var l in _idx.Values) n += l.Count / 3; return n; }
        }

        public Mesh Bauen(string name, out Material[] mats)
        {
            var mesh = new Mesh { name = name };
            if (V.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(V);
            mesh.subMeshCount = _reihe.Count;
            for (int i = 0; i < _reihe.Count; i++) mesh.SetTriangles(_idx[_reihe[i]], i, false);
            if (N != null && N.Count == V.Count) mesh.SetNormals(N);
            else mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mats = _reihe.ToArray();
            return mesh;
        }
    }

    /// <summary>Schreibt viele Gitter als Unter-Assets in eine Datei.</summary>
    public sealed class RioAblage
    {
        readonly string _pfad;
        Object _haupt;
        public int Anzahl { get; private set; }

        public RioAblage(string pfad)
        {
            _pfad = pfad;
            string dir = Path.GetDirectoryName(pfad).Replace('\\', '/');
            string full = Path.Combine(Directory.GetCurrentDirectory(), dir);
            if (!Directory.Exists(full)) { Directory.CreateDirectory(full); AssetDatabase.Refresh(); }
            AssetDatabase.DeleteAsset(pfad);
        }

        public void Ablegen(Object o)
        {
            if (_haupt == null) { _haupt = o; AssetDatabase.CreateAsset(o, _pfad); }
            else AssetDatabase.AddObjectToAsset(o, _haupt);
            Anzahl++;
        }
    }

    /// <summary>Kleine Hilfen fuer die Szene.</summary>
    public static class RioSzene
    {
        public static GameObject Teil(Transform eltern, string name, Mesh mesh, Material[] mats, bool kollider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(eltern, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            if (kollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>Haengt eine LOD-Gruppe an: unterhalb von <paramref name="ab"/> Bildhoehe verschwindet das Objekt.</summary>
        public static void Ausblenden(GameObject go, float ab)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            var lg = go.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(ab, new[] { r }) });
            lg.RecalculateBounds();
        }

        public static void Stufen(GameObject eltern, Renderer nah, Renderer fern, float wechsel)
        {
            var lg = eltern.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(wechsel, new[] { nah }), new LOD(0f, new[] { fern }) });
            lg.RecalculateBounds();
        }
    }
}
