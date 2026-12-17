using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rio.WorldGen
{
    /// <summary>
    /// Setzt die Teile aus Felix' Gassen-Baukasten (Assets/RioGassen, 80 Teile)
    /// dorthin, wo die Plan-Seite sie ausgesucht hat (Export rio-stadtplan/3,
    /// Liste "gassenteile").
    ///
    /// Die Plan-Seite nennt je Teil den Eingangsanker in Weltkoordinaten, die
    /// Laufrichtung, links oder rechts herum, bergauf oder bergab und die
    /// Streckung. Wie das Modell dafuer eingebaut wird, steht in seinen
    /// Anker-Transforms (der glTF-Import spiegelt X, darum nie N/S/E/W lesen):
    /// je Teil wird der Anker als Eingang genommen, bei dem die anderen Anker
    /// am besten auf den Ausgaengen der Plan-Seite liegen. Passt kein Anker
    /// (etwa Treppenkurve links herum bergauf), wird das Modell gespiegelt.
    ///
    /// Alle Teile einer Zelle (64 m) werden zu einem Gitter zusammengefasst,
    /// mit Vertex-Farben und den Kollidern der Teile. Jede Zelle blendet sich
    /// ab etwa <see cref="Sichtweite"/> aus (LODGroup); von weiter weg sieht man
    /// den Betonstreifen, den das Gelaende unter jeder Gasse schon hat. Die
    /// Kollider bleiben immer da.
    /// </summary>
    public sealed class RioStadtplanGassen
    {
        public const string Ordner = "Assets/RioGassen/Modelle";
        /// <summary>Kantenlaenge einer Zelle in Metern.</summary>
        public const float Zelle = 64f;
        /// <summary>Bis zu dieser Entfernung (Zellmitte, Sichtfeld 60 Grad) sind die Gassen zu sehen.</summary>
        public const float Sichtweite = 180f;

        readonly RioStadtplan _plan;

        public int Gesetzt { get; private set; }
        public int Fehlend { get; private set; }
        public int Gespiegelt { get; private set; }
        public int Ungenau { get; private set; }
        public int Dreiecke { get; private set; }

        public RioStadtplanGassen(RioStadtplan plan)
        {
            _plan = plan;
        }

        // ======================================================================
        // Modelle
        // ======================================================================

        sealed class Anker
        {
            public string Name;
            public Vector3 P;      // im Modell
            public Vector3 Raus;   // lokale Z-Achse: zeigt aus dem Teil hinaus
        }

        sealed class Modell
        {
            public string Datei;
            public readonly List<Anker> Anker = new List<Anker>();
            public readonly List<string> Mat = new List<string>();
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<List<int>> T = new List<List<int>>();
            public readonly List<Vector3> KV = new List<Vector3>();
            public readonly List<int> KT = new List<int>();
            public int Dreiecke;
            public bool Da => V.Count > 0;
        }

        readonly Dictionary<string, Modell> _modelle = new Dictionary<string, Modell>();
        readonly Dictionary<string, Material> _mat = new Dictionary<string, Material>();

        Modell Laden(string datei)
        {
            if (_modelle.TryGetValue(datei, out var m)) return m;
            m = new Modell { Datei = datei };
            _modelle[datei] = m;
            string pfad = $"{Ordner}/{datei}.glb";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
            if (go == null) { Debug.LogWarning("[Rio] Gassenteil fehlt: " + pfad); return m; }
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(pfad))
                if (o is Material mat && mat.name != "kollision" && !_mat.ContainsKey(mat.name)) _mat[mat.name] = mat;

            var wurzel = go.transform.worldToLocalMatrix;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Anschluss_", StringComparison.Ordinal)) continue;
                var mm = wurzel * t.localToWorldMatrix;
                m.Anker.Add(new Anker { Name = t.name, P = mm.MultiplyPoint3x4(Vector3.zero), Raus = mm.MultiplyVector(Vector3.forward).normalized });
            }

            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                string n = mf.gameObject.name;
                var mm = wurzel * mf.transform.localToWorldMatrix;
                var vs = mesh.vertices;
                if (n.Contains("kollision"))
                {
                    int k0 = m.KV.Count;
                    foreach (var v in vs) m.KV.Add(mm.MultiplyPoint3x4(v));
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        foreach (int i in mesh.GetTriangles(sub)) m.KT.Add(k0 + i);
                    continue;
                }
                if (n.Contains("_LOD") && !n.EndsWith("_LOD0", StringComparison.Ordinal)) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var ns = mesh.normals;
                var cs = mesh.colors;
                int b0 = m.V.Count;
                for (int i = 0; i < vs.Length; i++)
                {
                    m.V.Add(mm.MultiplyPoint3x4(vs[i]));
                    m.N.Add(i < ns.Length ? mm.MultiplyVector(ns[i]).normalized : Vector3.up);
                    m.C.Add(i < cs.Length ? cs[i] : Color.white);
                }
                var mats = mr.sharedMaterials;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    string name = sub < mats.Length && mats[sub] != null ? mats[sub].name : "Beton";
                    if (name == "kollision") continue;
                    int si = m.Mat.IndexOf(name);
                    if (si < 0) { si = m.Mat.Count; m.Mat.Add(name); m.T.Add(new List<int>()); }
                    var tris = mesh.GetTriangles(sub);
                    foreach (int i in tris) m.T[si].Add(b0 + i);
                    m.Dreiecke += tris.Length / 3;
                }
            }
            if (!m.Da) Debug.LogWarning("[Rio] Gassenteil ohne Gitter: " + pfad);
            if (m.Anker.Count == 0) Debug.LogWarning("[Rio] Gassenteil ohne Anker: " + pfad);
            return m;
        }

        /// <summary>"RIO_Ladeira_Kehre_Links_3m / _Rechts_3m" -> beide Dateinamen.</summary>
        static List<string> Dateien(string datei)
        {
            var teile = datei.Split(new[] { " / " }, StringSplitOptions.None);
            string basis = teile[0].Trim();
            var l = new List<string> { basis };
            for (int i = 1; i < teile.Length; i++)
            {
                string s = teile[i].Trim();
                if (!s.StartsWith("_", StringComparison.Ordinal)) { l.Add(s); continue; }
                string b = basis;
                int n = s.Split('_').Length - 1;
                for (int k = 0; k < n && b.LastIndexOf('_') > 0; k++) b = b.Substring(0, b.LastIndexOf('_'));
                l.Add(b + s);
            }
            return l;
        }

        // ======================================================================
        // Einbau: welcher Anker ist der Eingang?
        // ======================================================================

        sealed class Einbau
        {
            public Modell M;
            public Anker E;
            public bool Spiegel;
            public float Fehler;
        }

        readonly Dictionary<string, Einbau> _einbau = new Dictionary<string, Einbau>();

        /// <summary>Laufrichtung in das Teil hinein und "links" davon, im Modell.</summary>
        static void Rahmen(Anker e, out Vector3 vor, out Vector3 links)
        {
            vor = -e.Raus;
            vor.y = 0f;
            vor = vor.sqrMagnitude > 1e-8f ? vor.normalized : Vector3.forward;
            links = -Vector3.Cross(Vector3.up, vor);   // Unity: Kreuz(oben, vor) = rechts
        }

        Einbau Waehlen(string code, int seite, bool abwaerts)
        {
            string key = code + "|" + seite + "|" + abwaerts;
            if (_einbau.TryGetValue(key, out var best)) return best;
            best = null;
            if (_plan.Baukasten.TryGetValue(code, out var bt))
            {
                float dy = abwaerts ? -1f : 1f;
                foreach (var datei in Dateien(bt.Datei))
                {
                    var m = Laden(datei);
                    if (!m.Da || m.Anker.Count == 0) continue;
                    foreach (var e in m.Anker)
                    for (int sp = 0; sp < 2; sp++)
                    {
                        float f = Fehler(m, e, sp == 1, bt, seite, dy) + sp * 0.05f;
                        if (best == null || f < best.Fehler) best = new Einbau { M = m, E = e, Spiegel = sp == 1, Fehler = f };
                    }
                }
            }
            _einbau[key] = best;
            if (best == null) Debug.LogWarning($"[Rio] Gassenteil {code}: kein Modell");
            else if (best.Fehler > 0.35f)
                Debug.LogWarning($"[Rio] Gassenteil {code} ({(seite > 0 ? "links" : "rechts")}, {(abwaerts ? "bergab" : "bergauf")}): " +
                                 $"{best.M.Datei} ueber {best.E.Name}{(best.Spiegel ? " gespiegelt" : "")} weicht um {best.Fehler:F2} ab");
            return best;
        }

        /// <summary>Wie weit liegen die anderen Anker neben den Ausgaengen der Plan-Seite (Meter, Hoehe, je 45 Grad ein Meter)?</summary>
        static float Fehler(Modell m, Anker e, bool spiegel, RioStadtplan.Bauteil bt, int seite, float dy)
        {
            Rahmen(e, out var vor, out var links);
            float ls = spiegel ? -1f : 1f;
            var frei = new List<Anker>(m.Anker);
            frei.Remove(e);
            float summe = 0f;
            foreach (var a in bt.Ausgaenge)
            {
                float pf = a.x, pl = a.y * seite, py = a.z * dy, pdh = a.w * seite;
                float gut = float.MaxValue;
                Anker nimm = null;
                foreach (var x in frei)
                {
                    var d = x.P - e.P;
                    float f = Vector3.Dot(d, vor), l = Vector3.Dot(d, links) * ls;
                    var r = x.Raus; r.y = 0f;
                    float dh = Mathf.Atan2(Vector3.Dot(r, links) * ls, Vector3.Dot(r, vor)) * Mathf.Rad2Deg;
                    float err = Mathf.Sqrt((f - pf) * (f - pf) + (l - pl) * (l - pl)) + Mathf.Abs(d.y - py) + Mathf.Abs(Mathf.DeltaAngle(dh, pdh)) / 45f;
                    if (err < gut) { gut = err; nimm = x; }
                }
                if (nimm == null) return 99f;
                frei.Remove(nimm);
                summe += gut;
            }
            return summe;
        }

        // ======================================================================
        // Zusammenbauen je Zelle
        // ======================================================================

        sealed class Topf
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly Dictionary<string, List<int>> T = new Dictionary<string, List<int>>();
            public readonly List<string> Reihe = new List<string>();
            public readonly List<Vector3> KV = new List<Vector3>();
            public readonly List<int> KT = new List<int>();
            public int Teile;

            public List<int> Liste(string mat)
            {
                if (!T.TryGetValue(mat, out var l)) { T[mat] = l = new List<int>(); Reihe.Add(mat); }
                return l;
            }
        }

        readonly Dictionary<(int x, int z), Topf> _toepfe = new Dictionary<(int x, int z), Topf>();

        /// <summary>Alle Teile des Plans in die Zellen (noch nicht in der Szene).</summary>
        public void Bauen()
        {
            var plan = _plan.Gassenteile;
            for (int i = 0; i < plan.Length; i++)
            {
                if (i % 2000 == 0) EditorUtility.DisplayProgressBar("Rio", $"Gassenteile setzen ({i}/{plan.Length})...", 0.4f + 0.1f * i / Mathf.Max(1, plan.Length));
                var t = plan[i];
                var e = Waehlen(t.Teil, t.Seite, t.Abwaerts);
                if (e == null) { Fehlend++; continue; }
                if (e.Spiegel) Gespiegelt++;
                if (e.Fehler > 0.35f) Ungenau++;
                var key = (Mathf.FloorToInt(t.X / Zelle), Mathf.FloorToInt(t.Z / Zelle));
                if (!_toepfe.TryGetValue(key, out var topf)) _toepfe[key] = topf = new Topf();
                Setzen(t, e, topf);
                Gesetzt++;
            }
        }

        void Setzen(RioStadtplan.Gassenteil t, Einbau e, Topf topf)
        {
            var m = e.M;
            Rahmen(e.E, out var vor, out var links);
            float ls = e.Spiegel ? -1f : 1f;
            float sk = _plan.Baukasten.TryGetValue(t.Teil, out var bt) && bt.Dehnbar && t.Skala > 0.01f ? t.Skala : 1f;
            float yaw = t.Yaw * Mathf.Deg2Rad;
            var fw = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            var lw = new Vector3(-Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var p = new Vector3(t.X, t.Y, t.Z);
            var e0 = e.E.P;
            float len = bt != null && bt.Laenge > 0.01f ? bt.Laenge * sk : 1f;

            Vector3 Welt(Vector3 v)
            {
                var d = v - e0;
                float vorn = Vector3.Dot(d, vor) * sk;
                return p + fw * vorn + lw * (Vector3.Dot(d, links) * ls) + Vector3.up * (d.y + t.Hub * Mathf.Clamp01(vorn / len));
            }

            int b0 = topf.V.Count;
            for (int i = 0; i < m.V.Count; i++)
            {
                topf.V.Add(Welt(m.V[i]));
                var n = m.N[i];
                topf.N.Add((fw * (Vector3.Dot(n, vor) / sk) + lw * (Vector3.Dot(n, links) * ls) + Vector3.up * n.y).normalized);
                topf.C.Add(m.C[i]);
            }
            for (int s = 0; s < m.Mat.Count; s++)
            {
                // Das T-Stueck der Ladeiras (R02c) ist im Baukasten eine Rua gasta aus Asphalt; in der Favela soll es aussehen wie die Ladeira
                string stoff = m.Mat[s];
                if (t.Teil == "R02c") stoff = stoff == "Asphalt" ? "Beton" : stoff == "Erde" ? "Beton_dreckig" : stoff;
                var ziel = topf.Liste(stoff);
                var src = m.T[s];
                for (int i = 0; i + 2 < src.Count; i += 3)
                {
                    ziel.Add(b0 + src[i]);
                    if (e.Spiegel) { ziel.Add(b0 + src[i + 2]); ziel.Add(b0 + src[i + 1]); }
                    else { ziel.Add(b0 + src[i + 1]); ziel.Add(b0 + src[i + 2]); }
                }
            }
            Dreiecke += m.Dreiecke;

            int k0 = topf.KV.Count;
            foreach (var v in m.KV) topf.KV.Add(Welt(v));
            for (int i = 0; i + 2 < m.KT.Count; i += 3)
            {
                topf.KT.Add(k0 + m.KT[i]);
                if (e.Spiegel) { topf.KT.Add(k0 + m.KT[i + 2]); topf.KT.Add(k0 + m.KT[i + 1]); }
                else { topf.KT.Add(k0 + m.KT[i + 1]); topf.KT.Add(k0 + m.KT[i + 2]); }
            }
            topf.Teile++;
        }

        // ======================================================================
        // In die Szene
        // ======================================================================

        RioAblage _ablage;

        public void Ablage(RioAblage ablage) { _ablage = ablage; }

        public int Zellen => _toepfe.Count;

        Material Stoff(string name)
        {
            if (_mat.TryGetValue(name, out var m) && m != null) return m;
            foreach (var x in _mat.Values) if (x != null) return x;
            return null;
        }

        /// <summary>Alle Zellen als Kinder von <paramref name="eltern"/>.</summary>
        public void InSzene(Transform eltern)
        {
            int i = 0;
            foreach (var kv in _toepfe)
            {
                if (i++ % 100 == 0) EditorUtility.DisplayProgressBar("Rio", $"Gassen in die Szene ({i}/{_toepfe.Count})...", 0.55f);
                if (kv.Value.V.Count > 0) Fuer(kv.Key.x, kv.Key.z, kv.Value, eltern);
            }
        }

        /// <summary>
        /// Eine Zelle: ein Gitter mit allen Teilen, das sich ab der Sichtweite
        /// ausblendet, und darunter ihr Kollider (heisst nicht "Strasse", damit
        /// die Haeuser nicht verdraengt werden).
        /// </summary>
        void Fuer(int cx, int cz, Topf t, Transform eltern)
        {
            var mesh = new Mesh { name = $"Gassen_{cx}_{cz}", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(t.V);
            mesh.SetNormals(t.N);
            mesh.SetColors(t.C);
            mesh.subMeshCount = t.Reihe.Count;
            var mats = new Material[t.Reihe.Count];
            for (int i = 0; i < t.Reihe.Count; i++)
            {
                mesh.SetTriangles(t.T[t.Reihe[i]], i, false);
                mats[i] = Stoff(t.Reihe[i]);
            }
            mesh.RecalculateBounds();
            _ablage?.Ablegen(mesh);
            var go = RioSzene.Teil(eltern, mesh.name, mesh, mats, false);
            var lg = go.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(0.01f, new[] { go.GetComponent<Renderer>() }) });
            lg.RecalculateBounds();
            // Bildschirmhoehe der Zelle in der Sichtweite (Sichtfeld 60 Grad)
            float h = lg.size / (2f * Sichtweite * Mathf.Tan(30f * Mathf.Deg2Rad));
            lg.SetLODs(new[] { new LOD(Mathf.Clamp(h, 0.001f, 0.99f), new[] { go.GetComponent<Renderer>() }) });

            if (t.KV.Count > 0)
            {
                var km = new Mesh { name = $"GassenKollision_{cx}_{cz}", indexFormat = IndexFormat.UInt32 };
                km.SetVertices(t.KV);
                km.SetTriangles(t.KT, 0, false);
                km.RecalculateBounds();
                _ablage?.Ablegen(km);
                var k = new GameObject("Gassen_Kollision");
                k.transform.SetParent(go.transform, false);
                k.AddComponent<MeshCollider>().sharedMesh = km;
            }
        }
    }
}
