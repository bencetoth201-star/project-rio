using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Rio.WorldGen
{
    /// <summary>
    /// Baut die Bruecke Rio–Niteroi mit ihren Zufahrten als eigenes Modell.
    ///
    /// Die Strecke ist ein durchgehender Querschnitt, der entlang der Trasse
    /// gezogen wird: 4 Spuren je Richtung, sonst genau Bences Schnellstrasse
    /// (Leitwand, Linien, Standstreifen, Bankett, Leitplanke) und Bences
    /// Bruecke (Kastentraeger, Gesims, Leitwaende mit Gelaender). Laternen,
    /// Palmen und Baeume sind aus Bences Teilen ausgeschnitten, die Pfeiler
    /// sind seine Pfeilerteile. Weil alles durchgezogen ist, gibt es keine
    /// Stossfugen und keine Knicke.
    ///
    /// Am Stadtrand liegen Bences Avenida- und Rua-Kacheln, damit das
    /// Stadtnetz genau andocken kann. Die beiden inneren Spuren je Richtung
    /// werden zur Avenida, die beiden aeusseren schwenken als Auf- bzw.
    /// Abfahrt zu den Ruas aus; dazwischen liegen Gruninseln.
    ///
    /// Koordinaten: Trasse und Modell in Unity-Weltkoordinaten, der Ursprung
    /// ist der Weltnullpunkt. Hoehen kommen aus dem gebauten Gelaende.
    /// Lokal am Stadtrand: u = Abstand vom Stadtrand, q = seitlich, +q links
    /// von +u (stadtauswaerts faehrt man auf q &lt; 0, rechts).
    /// </summary>
    public static class RioBrueckeBauer
    {
        const string Kit = "Assets/RioStrassen/Modelle/";
        const string SchriftPfad = "Assets/_Project/Editor/World/BrueckeSchrift/bruecke_schrift.json";
        const string Koll = "kollision";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ---------------- Trasse ----------------
        static readonly Vector2 RioStart = new Vector2(-1860f, 860f);
        static readonly Vector2 NiteroiZiel = new Vector2(1400f, 1720f);
        const float R1 = 450f, R3 = 380f, W1 = 75f, W2 = 30f, W3 = 75f, L5 = 168f;
        const float Scheitel = 32f;           // Fahrbahn ueber dem Wasser in der Mitte
        const float Pfeilerabstand = 48f;

        // ---------------- Querschnitt Schnellstrasse (|q| ab Mitte, je Richtung) ----------------
        const float QGelb = 2.6f;             // gelbe Linie am linken Fahrbahnrand
        const float QSpur = 3.4f;             // Spurbreite (Linienmitte zu Linienmitte), wie bei Bence
        const float QWeiss = 16.2f;           // weisse Randlinie nach 4 Spuren
        const float QAsphalt = 17.8f;         // Asphaltkante (Standstreifen 1,6 m)
        const float QGras = 18.8f;            // Bankett bis hier
        const float QPfosten = 18.55f;        // Pfosten der Schilderbruecken
        const float QRampeEnde = QGelb + 3 * QSpur;   // 12,8: Mitte der Spuren 3 und 4
        const float LinieB = 0.15f;

        // ---------------- Bruecke je Fahrtrichtung ----------------
        const float DInnen = 0.05f, DAussen = 18.85f, DMitte = 9.45f;
        const float DWandInnen = 0.40f, DWandAussen = 18.50f;

        // ---------------- Stadtanschluss (u ab Stadtrand) ----------------
        const float UKachel = 24f;            // Bences Avenida- und Rua-Kacheln
        const float UGehweg = 40f;            // bis hier Querschnitt wie in der Stadt
        const float UUmbau = 64f;             // ab hier Querschnitt Schnellstrasse
        const float UZusammen = 200f;         // Rampe und Hauptfahrbahn sind eins
        const float QRua = 30f;               // Rua-Mitte am Stadtrand
        const float USchild = 420f;           // Schilderbruecke

        static readonly Vector2[] NJ =
        {
            new Vector2(-0.30f, 0f), new Vector2(-0.30f, 0.08f), new Vector2(-0.21f, 0.19f), new Vector2(-0.12f, 0.30f),
            new Vector2(-0.11f, 0.575f), new Vector2(-0.10f, 0.85f), new Vector2(0.10f, 0.85f), new Vector2(0.11f, 0.575f),
            new Vector2(0.12f, 0.30f), new Vector2(0.21f, 0.19f), new Vector2(0.30f, 0.08f), new Vector2(0.30f, 0f),
        };
        // Bences Kastentraeger, auf die breitere Fahrbahn gestreckt
        static readonly Vector2[] Kasten =
        {
            new Vector2(-5.5f, -0.45f), new Vector2(-4.7f, -1.5f), new Vector2(-3.9f, -2.6f),
            new Vector2(3.9f, -2.6f), new Vector2(4.7f, -1.5f), new Vector2(5.5f, -0.45f),
        };

        static readonly Dictionary<string, Color> Eigenfarben = new Dictionary<string, Color>
        {
            { "sign_white", new Color(0.96f, 0.96f, 0.96f) },
            { "sign_red", new Color(0.80f, 0.12f, 0.12f) },
            { "sign_black", new Color(0.07f, 0.07f, 0.07f) },
        };

        // Zustand eines Laufs
        static Trasse T;
        static float LGes;
        static Func<float, float> H;
        static List<float> SG;
        static readonly Dictionary<string, Material> Materialien = new Dictionary<string, Material>();

        // ------------------------------------------------------------------

        [MenuItem("Tools/Rio/Bruecke Rio-Niteroi erzeugen", priority = 60)]
        static void Menue()
        {
            var ordner = Path.GetFullPath(Path.Combine(Application.dataPath, "../Brueckenbau"));
            Debug.Log("[Rio] " + Erzeugen(ordner, false));
        }

        sealed class Trasse
        {
            readonly List<Vector2> _p = new List<Vector2>();
            readonly List<float> _psi = new List<float>();
            readonly List<float> _s = new List<float>();
            public float Laenge => _s[_s.Count - 1];

            public Trasse(Vector2 p, float psi) { _p.Add(p); _psi.Add(psi); _s.Add(0f); }

            public static Vector2 Vor(float psi) { float r = psi * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(r), Mathf.Cos(r)); }
            public static Vector2 Links(float psi) { float r = psi * Mathf.Deg2Rad; return new Vector2(-Mathf.Cos(r), Mathf.Sin(r)); }

            public void Gerade(float L)
            {
                var a = _p[_p.Count - 1]; float h = _psi[_psi.Count - 1]; float s0 = Laenge; var d = Vor(h);
                int n = Mathf.Max(1, Mathf.CeilToInt(L / 2f));
                for (int i = 1; i <= n; i++) { float t = L * i / n; _p.Add(a + d * t); _psi.Add(h); _s.Add(s0 + t); }
            }

            /// <summary>Kreisbogen; winkel &gt; 0 ist ein Rechtsbogen (Unity-Yaw nimmt zu).</summary>
            public void Bogen(float R, float winkel)
            {
                var a = _p[_p.Count - 1]; float h0 = _psi[_psi.Count - 1]; float s0 = Laenge;
                float sg = Mathf.Sign(winkel);
                var c = a - Links(h0) * (R * sg);
                float L = R * Mathf.Abs(winkel) * Mathf.Deg2Rad;
                int n = Mathf.Max(1, Mathf.CeilToInt(L / 2f));
                for (int i = 1; i <= n; i++)
                {
                    float h = h0 + winkel * i / n;
                    _p.Add(c + Links(h) * (R * sg)); _psi.Add(h); _s.Add(s0 + L * i / n);
                }
            }

            public void Punkt(float s, out Vector2 p, out float psi)
            {
                s = Mathf.Clamp(s, 0f, Laenge);
                int lo = 0, hi = _s.Count - 1;
                while (hi - lo > 1) { int m = (lo + hi) / 2; if (_s[m] <= s) lo = m; else hi = m; }
                float d = _s[hi] - _s[lo];
                float t = d > 1e-6f ? (s - _s[lo]) / d : 0f;
                p = Vector2.Lerp(_p[lo], _p[hi], t);
                psi = Mathf.Lerp(_psi[lo], _psi[hi], t);
            }
        }

        static void Loesen(out float L1, out float Rw)
        {
            float C(float g) => Mathf.Cos(g * Mathf.Deg2Rad);
            float S(float g) => Mathf.Sin(g * Mathf.Deg2Rad);
            float b1 = W1, b2 = W1 + W2, b3 = W1 + W2 + W3;
            float X = NiteroiZiel.x - RioStart.x, Z = NiteroiZiel.y - RioStart.y;
            float dx1 = R1 * (C(0) - C(b1)), dx3 = R3 * (C(b2) - C(b3));
            Rw = (X - dx1 - dx3) / (C(b1) - C(b2));
            float dz1 = R1 * (S(b1) - S(0)), dzw = Rw * (S(b2) - S(b1)), dz3 = R3 * (S(b3) - S(b2));
            L1 = Z - dz1 - dzw - dz3 + L5;
        }

        // ------------------------------------------------------------------
        // Gelaende
        // ------------------------------------------------------------------

        static readonly HashSet<string> Boden = new HashSet<string> { "Grass", "Sand", "Rock", "SeaFloor" };

        /// <summary>Im Weltbau: Hoehen aus dem Hoehenfeld statt aus der fertigen Szene.</summary>
        static Func<float, float, float> BodenFn;

        static float Gelaende(float x, float z)
        {
            if (BodenFn != null) return BodenFn(x, z);
            var hits = Physics.RaycastAll(new Vector3(x, 900f, z), Vector3.down, 2000f);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
                if (Boden.Contains(h.collider.name) && h.point.y > best) best = h.point.y;
            return float.IsNegativeInfinity(best) ? -46f : best;
        }

        // ------------------------------------------------------------------
        // Bences Teile
        // ------------------------------------------------------------------

        sealed class Teil
        {
            public string Name;
            public float Laenge;
            public readonly List<(string mat, Vector3[] v, Vector3[] n, int[] t)> Stuecke = new List<(string, Vector3[], Vector3[], int[])>();
        }

        static Teil Lade(string datei, float laenge)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + datei + ".glb");
            if (go == null) throw new Exception("Baukastenteil fehlt: " + datei);
            var teil = new Teil { Name = datei, Laenge = laenge };
            var wurzel = go.transform.worldToLocalMatrix;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                bool istKoll = mf.name.Contains("__kollision");
                if (!istKoll && (mr == null || mr.sharedMaterial == null)) continue;
                string mat = istKoll ? Koll : mr.sharedMaterial.name;
                if (!istKoll && !Materialien.ContainsKey(mat)) Materialien[mat] = mr.sharedMaterial;
                if (mesh.normals == null || mesh.normals.Length != mesh.vertexCount)
                {
                    mesh = UnityEngine.Object.Instantiate(mesh);
                    mesh.RecalculateNormals();
                }
                var m = wurzel * mf.transform.localToWorldMatrix;
                var v = mesh.vertices; var n = mesh.normals;
                for (int i = 0; i < v.Length; i++) { v[i] = m.MultiplyPoint3x4(v[i]); n[i] = m.MultiplyVector(n[i]).normalized; }
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    teil.Stuecke.Add((mat, v, n, mesh.GetTriangles(sub)));
            }
            if (teil.Stuecke.Count == 0) throw new Exception("Baukastenteil ohne Meshes: " + datei);
            return teil;
        }

        /// <summary>Schneidet aus einem Teil alle Dreiecke der Materialien aus, deren Mitte im Bereich liegt (Laterne, Palme ...).</summary>
        static Teil Ausschnitt(Teil quelle, string[] mats, Bounds bereich, Vector3 ursprung)
        {
            var t = new Teil { Name = quelle.Name + "_ausschnitt" };
            var erlaubt = new HashSet<string>(mats);
            foreach (var (mat, v, n, tris) in quelle.Stuecke)
            {
                if (!erlaubt.Contains(mat)) continue;
                var map = new Dictionary<int, int>();
                var vv = new List<Vector3>(); var nn = new List<Vector3>(); var tt = new List<int>();
                for (int k = 0; k < tris.Length; k += 3)
                {
                    var c = (v[tris[k]] + v[tris[k + 1]] + v[tris[k + 2]]) / 3f;
                    if (!bereich.Contains(c)) continue;
                    for (int j = 0; j < 3; j++)
                    {
                        int idx = tris[k + j];
                        if (!map.TryGetValue(idx, out int m)) { m = vv.Count; map[idx] = m; vv.Add(v[idx] - ursprung); nn.Add(n[idx]); }
                        tt.Add(m);
                    }
                }
                if (tt.Count > 0) t.Stuecke.Add((mat, vv.ToArray(), nn.ToArray(), tt.ToArray()));
            }
            if (t.Stuecke.Count == 0) throw new Exception("Ausschnitt leer: " + quelle.Name);
            return t;
        }

        // ------------------------------------------------------------------
        // Geometrie-Puffer
        // ------------------------------------------------------------------

        sealed class Puffer
        {
            public readonly List<Vector3> P = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<int> I = new List<int>();
        }

        sealed class Gruppe
        {
            public string Name;
            public readonly SortedDictionary<string, Puffer> Mats = new SortedDictionary<string, Puffer>(StringComparer.Ordinal);
            public Puffer Ziel(string mat) { if (!Mats.TryGetValue(mat, out var p)) Mats[mat] = p = new Puffer(); return p; }
        }

        /// <summary>Dreieck mit Umlaufsinn passend zur gewuenschten Normalen (Unity: im Uhrzeigersinn von vorn).</summary>
        static void Dreieck(Puffer z, int a, int b, int c, Vector3 soll)
        {
            var n = Vector3.Cross(z.P[b] - z.P[a], z.P[c] - z.P[a]);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, soll) >= 0f) { z.I.Add(a); z.I.Add(b); z.I.Add(c); }
            else { z.I.Add(a); z.I.Add(c); z.I.Add(b); }
        }

        // ------------------------------------------------------------------
        // Abbildung lokaler Koordinaten (u, q, y) in die Welt
        // ------------------------------------------------------------------

        /// <summary>Rio: s = u, lat = q. Niteroi: s = L - u, lat = -q (180 Grad gedreht, Umlaufsinn bleibt).</summary>
        sealed class Abb { public bool Rio; public static readonly Abb R = new Abb { Rio = true }, N = new Abb { Rio = false }; }

        static Vector3 Welt(Abb a, float u, float q, float y, out Vector3 vorn, out Vector3 links)
        {
            float s = a.Rio ? u : LGes - u, lat = a.Rio ? q : -q;
            T.Punkt(s, out var p, out float psi);
            var li = Trasse.Links(psi); var vo = Trasse.Vor(psi);
            links = a.Rio ? new Vector3(li.x, 0f, li.y) : new Vector3(-li.x, 0f, -li.y);
            vorn = a.Rio ? new Vector3(vo.x, 0f, vo.y) : new Vector3(-vo.x, 0f, -vo.y);
            return new Vector3(p.x + li.x * lat, H(s) + y, p.y + li.y * lat);
        }

        static Vector3 Welt(Abb a, float u, float q, float y) => Welt(a, u, q, y, out _, out _);

        static List<float> Proben(Abb a, float u0, float u1)
        {
            var r = new List<float> { u0 };
            float s0 = a.Rio ? u0 : LGes - u1, s1 = a.Rio ? u1 : LGes - u0;
            int i = SG.BinarySearch(s0); if (i < 0) i = ~i;
            for (; i < SG.Count && SG[i] < s1; i++)
                if (SG[i] > s0) r.Add(a.Rio ? SG[i] : LGes - SG[i]);
            r.Add(u1);
            r.Sort();
            var o = new List<float>(r.Count);
            foreach (var u in r) if (o.Count == 0 || u - o[o.Count - 1] > 0.05f) o.Add(u);
            o[o.Count - 1] = u1;
            return o;
        }

        static Vector2[] R(float q0, float q1, float y0, float y1)
        {
            if (q1 < q0) { var t = q0; q0 = q1; q1 = t; }
            return new[] { new Vector2(q0, y0), new Vector2(q1, y0), new Vector2(q1, y1), new Vector2(q0, y1) };
        }

        static Vector2[] Verschoben(Vector2[] p, float dq)
        {
            var r = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++) r[i] = new Vector2(p[i].x + dq, p[i].y);
            return r;
        }

        /// <summary>
        /// Zieht ein Querprofil (Punkte in (q, y), absolut) entlang u.
        /// geschlossen: konvexes Polygon, Normalen vom Schwerpunkt weg, Enden zu.
        /// offen: Flaeche mit Normale nach oben (Linien).
        /// </summary>
        static void Strang(Gruppe g, string mat, Abb a, float u0, float u1, Func<float, Vector2[]> prof, bool geschlossen, bool kappen = true, bool koll = false)
        {
            if (u1 - u0 < 0.02f) return;
            var us = Proben(a, u0, u1);
            if (us.Count < 2) return;
            var ziele = koll ? new[] { g.Ziel(mat), g.Ziel(Koll) } : new[] { g.Ziel(mat) };
            foreach (var z in ziele)
            {
                int nSeg = -1, basis = z.P.Count;
                Vector2[] erstes = null, letztes = null;
                Vector3 vornA = Vector3.zero, vornE = Vector3.zero;
                for (int k = 0; k < us.Count; k++)
                {
                    var pr = prof(us[k]);
                    int n = pr.Length, segs = geschlossen ? n : n - 1;
                    if (nSeg < 0) nSeg = segs; else if (segs != nSeg) throw new Exception("Profil aendert Punktzahl: " + mat);
                    Vector2 sp = Vector2.zero; foreach (var p in pr) sp += p; sp /= n;
                    Vector3 vorn = Vector3.forward, li = Vector3.left;
                    var w = new Vector3[n];
                    for (int i = 0; i < n; i++) w[i] = Welt(a, us[k], pr[i].x, pr[i].y, out vorn, out li);
                    for (int j = 0; j < segs; j++)
                    {
                        int i0 = j, i1 = (j + 1) % n;
                        var d = pr[i1] - pr[i0];
                        var n2 = new Vector2(d.y, -d.x);
                        if (geschlossen) { if (Vector2.Dot(n2, (pr[i0] + pr[i1]) * 0.5f - sp) < 0f) n2 = -n2; }
                        else if (n2.y < 0f) n2 = -n2;
                        var nw = (li * n2.x + Vector3.up * n2.y).normalized;
                        z.P.Add(w[i0]); z.N.Add(nw); z.P.Add(w[i1]); z.N.Add(nw);
                    }
                    if (k == 0) { erstes = pr; vornA = vorn; }
                    if (k == us.Count - 1) { letztes = pr; vornE = vorn; }
                }
                int reihe = nSeg * 2;
                for (int k = 0; k + 1 < us.Count; k++)
                    for (int j = 0; j < nSeg; j++)
                    {
                        int a0 = basis + k * reihe + j * 2, b0 = a0 + 1, a1 = a0 + reihe, b1 = a1 + 1;
                        var soll = z.N[a0] + z.N[a1];
                        Dreieck(z, a0, b0, b1, soll); Dreieck(z, a0, b1, a1, soll);
                    }
                if (geschlossen && kappen)
                {
                    Kappe(z, a, us[0], erstes, -vornA);
                    Kappe(z, a, us[us.Count - 1], letztes, vornE);
                }
            }
        }

        static void Kappe(Puffer z, Abb a, float u, Vector2[] pr, Vector3 normale)
        {
            int n = pr.Length; if (n < 3) return;
            Vector2 sp = Vector2.zero; foreach (var p in pr) sp += p; sp /= n;
            int c = z.P.Count; z.P.Add(Welt(a, u, sp.x, sp.y)); z.N.Add(normale);
            for (int i = 0; i < n; i++) { z.P.Add(Welt(a, u, pr[i].x, pr[i].y)); z.N.Add(normale); }
            for (int i = 0; i < n; i++) Dreieck(z, c, c + 1 + i, c + 1 + (i + 1) % n, normale);
        }

        static void Linie(Gruppe g, string mat, Abb a, float u0, float u1, Func<float, float> q, Func<float, float> breite)
            => Strang(g, mat, a, u0, u1, u => { float c = q(u), b = breite(u) * 0.5f; return new[] { new Vector2(c - b, 0.012f), new Vector2(c + b, 0.012f) }; }, false);

        /// <summary>Strichlinie wie bei Bence: 4 m Strich, 8 m Luecke. phase = u, an dem ein Strich beginnt.</summary>
        static void Strichlinie(Gruppe g, string mat, Abb a, float u0, float u1, Func<float, float> q, Func<float, float> breite, float phase)
        {
            float start = phase + Mathf.Floor((u0 - phase) / 12f) * 12f;
            for (float d = start; d < u1; d += 12f)
            {
                float e0 = Mathf.Max(d, u0), e1 = Mathf.Min(d + 4f, u1);
                if (e1 - e0 > 0.3f) Linie(g, mat, a, e0, e1, q, breite);
            }
        }

        static void Quader(Gruppe g, string mat, Vector3 c, Vector3 ax, Vector3 ay, Vector3 az, float hx, float hy, float hz, bool koll = false)
        {
            Quader(g.Ziel(mat), c, ax, ay, az, hx, hy, hz);
            if (koll) Quader(g.Ziel(Koll), c, ax, ay, az, hx, hy, hz);
        }

        static void Quader(Puffer z, Vector3 c, Vector3 ax, Vector3 ay, Vector3 az, float hx, float hy, float hz)
        {
            Seite(z, c, ax, ay, az, hx, hy, hz); Seite(z, c, -ax, ay, az, hx, hy, hz);
            Seite(z, c, ay, ax, az, hy, hx, hz); Seite(z, c, -ay, ax, az, hy, hx, hz);
            Seite(z, c, az, ax, ay, hz, hx, hy); Seite(z, c, -az, ax, ay, hz, hx, hy);
        }

        static void Seite(Puffer z, Vector3 c, Vector3 n, Vector3 u, Vector3 v, float hn, float hu, float hv)
        {
            var m = c + n * hn; int b = z.P.Count;
            z.P.Add(m - u * hu - v * hv); z.P.Add(m + u * hu - v * hv); z.P.Add(m + u * hu + v * hv); z.P.Add(m - u * hu + v * hv);
            for (int i = 0; i < 4; i++) z.N.Add(n);
            Dreieck(z, b, b + 1, b + 2, n); Dreieck(z, b, b + 2, b + 3, n);
        }

        /// <summary>Setzt ein ausgeschnittenes Teil starr: lokale x/y/z laufen nach ax/ay/az.</summary>
        static void Setze(Gruppe g, Teil t, Vector3 basis, Vector3 ax, Vector3 ay, Vector3 az)
        {
            foreach (var (mat, v, n, tris) in t.Stuecke)
            {
                var z = g.Ziel(mat); int b0 = z.P.Count;
                for (int i = 0; i < v.Length; i++)
                {
                    var p = v[i]; var nn = n[i];
                    z.P.Add(basis + ax * p.x + ay * p.y + az * p.z);
                    z.N.Add((ax * nn.x + ay * nn.y + az * nn.z).normalized);
                }
                for (int k = 0; k < tris.Length; k += 3)
                    Dreieck(z, b0 + tris[k], b0 + tris[k + 1], b0 + tris[k + 2], z.N[b0 + tris[k]] + z.N[b0 + tris[k + 1]] + z.N[b0 + tris[k + 2]]);
            }
        }

        /// <summary>Kachel aus Bences Baukasten, entlang der Trasse gebogen: lokales -Z laeuft nach +u, lokales +X nach +q.</summary>
        static void Kachel(Gruppe g, Teil t, Abb a, float u0, float q0)
        {
            foreach (var (mat, v, n, tris) in t.Stuecke)
            {
                var z = g.Ziel(mat); int b0 = z.P.Count;
                for (int i = 0; i < v.Length; i++)
                {
                    var p = v[i];
                    var w = Welt(a, u0 + (t.Laenge * 0.5f - p.z), q0 + p.x, p.y, out var vorn, out var li);
                    z.P.Add(w);
                    var nn = n[i];
                    z.N.Add((li * nn.x + Vector3.up * nn.y - vorn * nn.z).normalized);
                }
                foreach (int k in tris) z.I.Add(b0 + k);
            }
        }

        /// <summary>Pfeilerteil starr stellen: lokale x quer zur Trasse, lokale -z in Fahrtrichtung, in y gestreckt.</summary>
        static void Starr(Gruppe g, Teil t, Vector2 pos, float psi, float y0, float sy)
        {
            var li = Trasse.Links(psi); var vo = Trasse.Vor(psi);
            foreach (var (mat, v, n, tris) in t.Stuecke)
            {
                var z = g.Ziel(mat); int basis = z.P.Count;
                for (int i = 0; i < v.Length; i++)
                {
                    var q = v[i]; var nn = n[i];
                    z.P.Add(new Vector3(pos.x + li.x * q.x - vo.x * q.z, y0 + q.y * sy, pos.y + li.y * q.x - vo.y * q.z));
                    z.N.Add(new Vector3(li.x * nn.x - vo.x * nn.z, nn.y, li.y * nn.x - vo.y * nn.z).normalized);
                }
                foreach (int k in tris) z.I.Add(basis + k);
            }
        }

        // ------------------------------------------------------------------
        // Schrift (flache Buchstaben, mit Blender aus Arial Bold erzeugt)
        // ------------------------------------------------------------------

        [Serializable] class SchriftEintrag { public string k; public float[] v; public int[] t; }
        [Serializable] class SchriftDatei { public List<SchriftEintrag> liste; }
        static Dictionary<string, SchriftEintrag> Schrift;
        static float SchriftCap = 0.5f;

        static void LadeSchrift()
        {
            Schrift = new Dictionary<string, SchriftEintrag>();
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(SchriftPfad);
            string json = ta != null ? ta.text : File.ReadAllText(Path.GetFullPath(SchriftPfad));
            foreach (var e in JsonUtility.FromJson<SchriftDatei>(json).liste) Schrift[e.k] = e;
            if (Schrift.TryGetValue("H", out var h)) { float m = 0f; for (int i = 1; i < h.v.Length; i += 2) m = Mathf.Max(m, h.v[i]); SchriftCap = m; }
        }

        static float TextBreite(string k, float cap)
        {
            var e = Schrift[k]; float m = 0f;
            for (int i = 0; i < e.v.Length; i += 2) m = Mathf.Max(m, e.v[i]);
            return m * cap / SchriftCap;
        }

        static void Text(Gruppe g, string mat, string k, float cap, Vector3 o, Vector3 rechts, Vector3 vorne)
        {
            var e = Schrift[k]; float f = cap / SchriftCap; var z = g.Ziel(mat); int b = z.P.Count;
            for (int i = 0; i < e.v.Length; i += 2) { z.P.Add(o + rechts * (e.v[i] * f) + Vector3.up * (e.v[i + 1] * f)); z.N.Add(vorne); }
            for (int i = 0; i < e.t.Length; i += 3) Dreieck(z, b + e.t[i], b + e.t[i + 1], b + e.t[i + 2], vorne);
        }

        static void Flaeche(Gruppe g, string mat, IList<Vector2> poly, Vector3 o, Vector3 rechts, Vector3 vorne)
        {
            var z = g.Ziel(mat); int b = z.P.Count;
            foreach (var p in poly) { z.P.Add(o + rechts * p.x + Vector3.up * p.y); z.N.Add(vorne); }
            for (int i = 1; i + 1 < poly.Count; i++) Dreieck(z, b, b + i, b + i + 1, vorne);
        }

        static void Pfeil(Gruppe g, Vector3 c, Vector3 rechts, Vector3 vorne, float winkel)
        {
            float r = winkel * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            Vector2 D(float x, float y) => new Vector2(x * cs - y * sn, x * sn + y * cs);
            Flaeche(g, "sign_white", new[] { D(-0.11f, -0.55f), D(0.11f, -0.55f), D(0.11f, 0.08f), D(-0.11f, 0.08f) }, c, rechts, vorne);
            Flaeche(g, "sign_white", new[] { D(-0.38f, 0.05f), D(0.38f, 0.05f), D(0f, 0.55f) }, c, rechts, vorne);
        }

        static float TafelBreite((string k, float cap)[] zeilen, int pfeil)
        {
            float w = 0f;
            foreach (var z in zeilen) w = Mathf.Max(w, TextBreite(z.k, z.cap));
            return w + 0.9f + (pfeil != 0 ? 1.0f : 0f);
        }

        /// <summary>Gruene Tafel wie bei Bence (2,4 m hoch), weisser Rand, weisse Schrift, Pfeil links (1) oder schraeg rechts (2).</summary>
        static void Tafel(Gruppe g, Vector3 mitte, Vector3 rechts, Vector3 vorne, float breite, (string k, float cap)[] zeilen, int pfeil)
        {
            const float hoehe = 2.4f, dicke = 0.12f;
            Quader(g, "sign_green", mitte - vorne * (dicke * 0.5f), rechts, Vector3.up, vorne, breite * 0.5f, hoehe * 0.5f, dicke * 0.5f);
            var f = mitte + vorne * 0.006f;
            float bx = breite * 0.5f - 0.09f, by = hoehe * 0.5f - 0.09f, r = 0.07f;
            Flaeche(g, "sign_white", new[] { new Vector2(-bx, by - r), new Vector2(bx, by - r), new Vector2(bx, by), new Vector2(-bx, by) }, f, rechts, vorne);
            Flaeche(g, "sign_white", new[] { new Vector2(-bx, -by), new Vector2(bx, -by), new Vector2(bx, -by + r), new Vector2(-bx, -by + r) }, f, rechts, vorne);
            Flaeche(g, "sign_white", new[] { new Vector2(-bx, -by + r), new Vector2(-bx + r, -by + r), new Vector2(-bx + r, by - r), new Vector2(-bx, by - r) }, f, rechts, vorne);
            Flaeche(g, "sign_white", new[] { new Vector2(bx - r, -by + r), new Vector2(bx, -by + r), new Vector2(bx, by - r), new Vector2(bx - r, by - r) }, f, rechts, vorne);
            float links = -breite * 0.5f + 0.45f, rechtsRand = breite * 0.5f - 0.45f;
            if (pfeil == 1) { Pfeil(g, f + rechts * (-breite * 0.5f + 0.85f), rechts, vorne, 0f); links += 1.0f; }
            if (pfeil == 2) { Pfeil(g, f + rechts * (breite * 0.5f - 0.85f), rechts, vorne, -45f); rechtsRand -= 1.0f; }
            float gesamt = (zeilen.Length - 1) * 0.35f;
            foreach (var zl in zeilen) gesamt += zl.cap;
            float y = gesamt * 0.5f;
            foreach (var zl in zeilen)
            {
                y -= zl.cap;
                float w = TextBreite(zl.k, zl.cap);
                Text(g, "sign_white", zl.k, zl.cap, f + rechts * ((links + rechtsRand) * 0.5f - w * 0.5f) + Vector3.up * y, rechts, vorne);
                y -= 0.35f;
            }
        }

        /// <summary>Schilderbruecke wie Bences (schwarze Pfosten 8,8 m, zwei Riegel) ueber beide Richtungen.</summary>
        static void Schilderbruecke(Gruppe g, Abb a, float u, (float q, bool blickPlusU, (string k, float cap)[] zeilen, int pfeil)[] tafeln)
        {
            var mitte = Welt(a, u, 0f, 0f, out var vorn, out var li);
            foreach (float sg in new[] { -1f, 1f })
                Quader(g, "frame_black", Welt(a, u, sg * QPfosten, 0.03f) + Vector3.up * 4.4f, li, Vector3.up, vorn, 0.175f, 4.4f, 0.175f, true);
            foreach (float yb in new[] { 7.0f, 8.6f })
                Quader(g, "frame_black", mitte + Vector3.up * yb, li, Vector3.up, vorn, QPfosten, 0.15f, 0.15f);
            foreach (var t in tafeln)
            {
                var vorne = t.blickPlusU ? vorn : -vorn;     // Tafel schaut den Fahrern entgegen
                var rechts = t.blickPlusU ? li : -li;        // rechts aus deren Sicht
                Tafel(g, Welt(a, u, t.q, 7.8f) + vorne * 0.28f, rechts, vorne, TafelBreite(t.zeilen, t.pfeil), t.zeilen, t.pfeil);
            }
        }

        static List<Vector2> Kreis(float r, int n)
        {
            var l = new List<Vector2>(n);
            for (int i = 0; i < n; i++) { float w = i * Mathf.PI * 2f / n; l.Add(new Vector2(Mathf.Cos(w) * r, Mathf.Sin(w) * r)); }
            return l;
        }

        /// <summary>Tempo-80-Schild: weisse Scheibe, roter Ring, schwarze Zahl, Rueckseite Metall.</summary>
        static void Tempo80(Gruppe g, Vector3 fuss, Vector3 rechts, Vector3 vorne)
        {
            Quader(g, "metal", fuss + Vector3.up * 1.15f, rechts, Vector3.up, vorne, 0.04f, 1.15f, 0.04f, true);
            var c = fuss + Vector3.up * 2.6f;
            Flaeche(g, "metal", Kreis(0.46f, 24), c - vorne * 0.04f, -rechts, -vorne);
            Flaeche(g, "sign_white", Kreis(0.46f, 24), c, rechts, vorne);
            var aussen = Kreis(0.46f, 24); var innen = Kreis(0.37f, 24);
            for (int i = 0; i < 24; i++)
            {
                int j = (i + 1) % 24;
                Flaeche(g, "sign_red", new[] { aussen[i], aussen[j], innen[j], innen[i] }, c + vorne * 0.004f, rechts, vorne);
            }
            float w = TextBreite("V80", 0.3f);
            Text(g, "sign_black", "V80", 0.3f, c + vorne * 0.006f - rechts * (w * 0.5f) - Vector3.up * 0.15f, rechts, vorne);
        }

        // ------------------------------------------------------------------
        // Querschnitt am Stadtrand (lokal, fuer beide Enden gleich)
        // ------------------------------------------------------------------

        static float T1(float u) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(UGehweg, UUmbau, u));
        static float QRampe(float u) => Mathf.Lerp(QRua, QRampeEnde, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(UGehweg, UZusammen, u)));
        static float LineI(float u) => Mathf.Lerp(2.3f, QGelb, T1(u));               // Avenida 2,3 -> gelbe Linie 2,6
        static float LineD(float u) => Mathf.Lerp(5.5f, QGelb + QSpur, T1(u));       // Strichlinie 5,5 -> 6,0
        static float LineM(float u) => Mathf.Lerp(8.7f, QGelb + 2 * QSpur, T1(u));   // Randlinie 8,7 -> 9,4
        static float LR(float u) => Mathf.Lerp(3.15f, 3.4f, T1(u));                  // Rampe: Randlinien ab Mitte
        static float HI(float u) => Mathf.Lerp(3.5f, 4.0f, T1(u));                   // Rampe: Asphalt innen ab Mitte
        static float HO(float u) => Mathf.Lerp(3.5f, 5.0f, T1(u));                   // Rampe: Asphalt aussen ab Mitte
        static float OM(float u) => Mathf.Lerp(0.3f, 0.6f, T1(u));                   // Hauptfahrbahn: Asphalt hinter der Randlinie
        static float MI(float u) => Mathf.Lerp(2.0f, 0.35f, T1(u));                  // halbe Breite der Mittelinsel
        static float LineR(float u) => QRampe(u) - LR(u);
        static float Insel(float u) => (LineR(u) - LineM(u)) - OM(u) - (HI(u) - LR(u));
        static float EM(float u) => Insel(u) >= 0.4f ? LineM(u) + OM(u) : (LineM(u) + LineR(u)) * 0.5f;
        static float ER(float u) => Insel(u) >= 0.4f ? LineR(u) - (HI(u) - LR(u)) : (LineM(u) + LineR(u)) * 0.5f;

        sealed class Deko { public Teil Avenida, Rua, Palme, Baum, LampeEin, LampeDoppel; }

        static void Stadtanschluss(Abb a, Gruppe g, Gruppe schilder, float uAb, Deko d, string stadt, string ausfahrt, string gegenueber)
        {
            // Bences Kacheln am Stadtrand: hier dockt das Stadtnetz an
            Kachel(g, d.Avenida, a, 0f, 0f);
            foreach (float sg in new[] { 1f, -1f }) { Kachel(g, d.Rua, a, 0f, sg * QRua); Kachel(g, d.Rua, a, 12f, sg * QRua); }

            float uNase = UZusammen, uLinie = UZusammen;
            for (float u = UGehweg; u <= UZusammen; u += 0.25f) if (Insel(u) < 0.4f) { uNase = u; break; }
            for (float u = uNase; u <= UZusammen; u += 0.25f) if (LineR(u) - LineM(u) < 0.16f) { uLinie = u; break; }

            // Hauptfahrbahn (beide Richtungen), Mittelinsel, Leitwand
            Strang(g, "road_asphalt", a, UKachel, uAb, u => R(-EM(u), EM(u), -0.2f, 0f), true, true, true);
            Strang(g, "curb", a, UKachel, UUmbau, u => R(-MI(u), MI(u), -0.05f, 0.18f), true, true, true);
            Strang(g, "grass", a, UKachel, UUmbau - 1f, u => R(-(MI(u) - 0.25f), MI(u) - 0.25f, 0.05f, 0.20f), true);
            Strang(g, "nj_barrier", a, UUmbau - 2f, uAb, u => NJ, true, true, true);

            foreach (float sg in new[] { 1f, -1f })
            {
                float S(float x) => sg * x;
                // Linien der Hauptfahrbahn
                Linie(g, "paint_white", a, UKachel, UUmbau, u => S(LineI(u)), u => Mathf.Lerp(0.10f, LinieB, T1(u)));
                Linie(g, "paint_yellow", a, UUmbau, uAb, u => S(QGelb), u => LinieB);
                Strichlinie(g, "paint_white", a, UKachel, uAb, u => S(LineD(u)), u => Mathf.Lerp(0.12f, LinieB, T1(u)), 2f);
                Linie(g, "paint_white", a, UKachel, UZusammen, u => S(LineM(u)), u => Mathf.Lerp(0.10f, LinieB, T1(u)));
                Strichlinie(g, "paint_white", a, UZusammen, uAb, u => S(LineM(u)), u => LinieB, 2f);
                // Gehweg der Avenida bis UGehweg
                Strang(g, "curb", a, UKachel, UGehweg, u => R(S(9.0f), S(9.22f), -0.1f, 0.17f), true, true, true);
                Strang(g, "sidewalk", a, UKachel, UGehweg, u => R(S(9.22f), S(12.0f), -0.1f, 0.15f), true, true, true);

                // Rampe (wird zu den Spuren 3 und 4)
                Strang(g, "road_asphalt", a, UKachel, uAb, u => R(S(ER(u)), S(QRampe(u) + HO(u)), -0.2f, 0f), true, true, true);
                Strang(g, "curb", a, UKachel, UGehweg, u => R(S(QRua - 3.72f), S(QRua - 3.5f), -0.1f, 0.17f), true, true, true);
                Strang(g, "sidewalk", a, UKachel, UGehweg, u => R(S(QRua - 6.0f), S(QRua - 3.72f), -0.1f, 0.15f), true, true, true);
                Strang(g, "curb", a, UKachel, UGehweg, u => R(S(QRua + 3.5f), S(QRua + 3.72f), -0.1f, 0.17f), true, true, true);
                Strang(g, "sidewalk", a, UKachel, UGehweg, u => R(S(QRua + 3.72f), S(QRua + 6.0f), -0.1f, 0.15f), true, true, true);
                Linie(g, "paint_white", a, UKachel, uLinie, u => S(LineR(u)), u => Mathf.Lerp(0.12f, LinieB, T1(u)));
                Strichlinie(g, "paint_white", a, UKachel, uAb, u => S(QRampe(u)), u => Mathf.Lerp(0.12f, LinieB, T1(u)), 2f);
                Linie(g, "paint_white", a, UKachel, uAb, u => S(QRampe(u) + LR(u)), u => Mathf.Lerp(0.12f, LinieB, T1(u)));
                Strang(g, "grass", a, UGehweg, uAb, u => R(S(QRampe(u) + HO(u)), S(QRampe(u) + HO(u) + 1.0f), -0.1f, 0.03f), true);
                Leitplanke(g, a, UGehweg + 4f, uAb - 0.5f, u => S(QRampe(u) + HO(u) + 0.3f));

                // Gruninsel zwischen Hauptfahrbahn und Rampe
                Strang(g, "curb", a, UGehweg, uNase, u => R(S(EM(u)), S(EM(u) + 0.2f), -0.1f, 0.17f), true, true, true);
                Strang(g, "curb", a, UGehweg, uNase, u => R(S(ER(u) - 0.2f), S(ER(u)), -0.1f, 0.17f), true, true, true);
                Strang(g, "grass", a, UGehweg, uNase - 0.5f, u => R(S(EM(u) + 0.2f), S(Mathf.Max(EM(u) + 0.21f, ER(u) - 0.2f)), -0.1f, 0.20f), true);
                int nr = 0;
                for (float u = UGehweg + 10f; u < uNase - 8f; u += 14f)
                {
                    if (ER(u) - EM(u) < 4f) break;
                    var basis = Welt(a, u, S((EM(u) + ER(u)) * 0.5f), 0.2f, out var vorn, out var li);
                    Setze(g, (nr++ % 2 == 0) ? d.Palme : d.Baum, basis, li, Vector3.up, vorn);
                }
                // Laternen am Rand der Rampe, Arm zur Fahrbahn
                for (float u = UGehweg + 18f; u < UZusammen; u += 28f)
                {
                    var basis = Welt(a, u, S(QRampe(u) + HO(u) + 0.65f), 0.03f, out var vorn, out var li);
                    Setze(g, d.LampeEin, basis, -sg * li, Vector3.up, vorn);
                }
            }
            // Palme auf der Mittelinsel, Doppellaternen auf der Leitwand
            Setze(g, d.Palme, Welt(a, 32f, 0f, 0.2f, out var v0, out var l0), l0, Vector3.up, v0);
            for (float u = UUmbau + 12f; u < uAb - 6f; u += 24f)
                Setze(g, d.LampeDoppel, Welt(a, u, 0f, 0.85f, out var vorn, out var li), li, Vector3.up, vorn);

            // Schilderbruecke: stadteinwaerts (q > 0, Fahrt nach -u) zwei Tafeln, stadtauswaerts eine
            (string, float)[] tA = { ("CENTRO", 0.42f), (stadt, 0.5f) };
            (string, float)[] tB = { ("SAIDA", 0.36f), (ausfahrt, 0.5f) };
            (string, float)[] tC = { ("PONTE", 0.5f), (gegenueber, 0.5f) };
            float wA = TafelBreite(tA, 1), wB = TafelBreite(tB, 2);
            float cA = QGelb + QSpur, cB = QRampeEnde;
            float ueber = (cA + wA * 0.5f + 0.3f) - (cB - wB * 0.5f);
            if (ueber > 0f) { cA -= ueber * 0.5f; cB += ueber * 0.5f; }
            if (USchild < uAb - 20f)
                Schilderbruecke(schilder, a, USchild, new[]
                {
                    (cA, true, tA, 1),
                    (cB, true, tB, 2),
                    (-(QGelb + 2 * QSpur), false, tC, 1),
                });
            // Tempo 80 vor der Bruecke, fuer die Fahrt stadtauswaerts
            var fuss = Welt(a, uAb - 70f, -(QGras + 0.7f), 0.03f, out var vf, out var lf);
            Tempo80(schilder, fuss, -lf, -vf);
        }

        static void Leitplanke(Gruppe g, Abb a, float u0, float u1, Func<float, float> q)
        {
            if (u1 - u0 < 1f) return;
            Strang(g, "guardrail", a, u0, u1, u => R(q(u) - 0.04f, q(u) + 0.04f, 0.45f, 0.78f), true, true, true);
            for (float u = u0 + 0.5f; u <= u1; u += 2f)
            {
                var c = Welt(a, u, q(u), 0.375f, out var vorn, out var li);
                Quader(g, "guardrail", c, li, Vector3.up, vorn, 0.05f, 0.375f, 0.05f);
            }
        }

        // ------------------------------------------------------------------
        // Bruecke (global, s)
        // ------------------------------------------------------------------

        static void Ueberbau(Gruppe g, float s0, float s1, Teil lampe)
        {
            var a = Abb.R;
            foreach (float sg in new[] { 1f, -1f })
            {
                float S(float x) => sg * x;
                Strang(g, "road_asphalt", a, s0, s1, u => R(S(DInnen + 0.15f), S(DAussen - 0.15f), -0.10f, 0f), true, true, true);
                Strang(g, "bridge_white", a, s0, s1, u => R(S(DInnen), S(DAussen), -0.45f, -0.10f), true);
                Strang(g, "bridge_white", a, s0, s1, u => R(S(DInnen), S(DInnen + 0.15f), -0.75f, 0f), true);
                Strang(g, "bridge_white", a, s0, s1, u => R(S(DAussen - 0.15f), S(DAussen), -0.75f, 0f), true);
                Strang(g, "concrete", a, s0, s1, u => Verschoben(Kasten, S(DMitte)), true);
                Strang(g, "nj_barrier", a, s0, s1, u => Verschoben(NJ, S(DWandInnen)), true, true, true);
                Strang(g, "nj_barrier", a, s0, s1, u => Verschoben(NJ, S(DWandAussen)), true, true, true);
                // Gelaender auf der aeusseren Leitwand wie bei Bence
                float qg = DWandAussen + 0.15f;
                Strang(g, "metal", a, s0, s1, u => R(S(qg - 0.03f), S(qg + 0.03f), 1.15f, 1.20f), true);
                Strang(g, "metal", a, s0, s1, u => R(S(qg - 0.04f), S(qg + 0.04f), 1.34f, 1.40f), true);
                for (float u = s0 + 1f; u < s1; u += 2f)
                {
                    var c = Welt(a, u, S(qg), 1.125f, out var vorn, out var li);
                    Quader(g, "metal", c, li, Vector3.up, vorn, 0.03f, 0.275f, 0.03f);
                }
                // Linien
                Linie(g, "paint_yellow", a, s0, s1, u => S(QGelb), u => LinieB);
                for (int k = 1; k <= 3; k++) { float qk = QGelb + k * QSpur; Strichlinie(g, "paint_white", a, s0, s1, u => S(qk), u => LinieB, 2f); }
                Linie(g, "paint_white", a, s0, s1, u => S(QWeiss), u => LinieB);
                // Laternen auf der aeusseren Leitwand, Arm zur Fahrbahn, versetzt je Fahrtrichtung
                for (float u = s0 + (sg > 0f ? 12f : 24f); u < s1 - 6f; u += 24f)
                {
                    var basis = Welt(a, u, S(DWandAussen), 0.85f, out var vorn, out var li);
                    Setze(g, lampe, basis, -sg * li, Vector3.up, vorn);
                }
            }
        }

        /// <summary>Widerlager: Betonwand unter dem Fahrbahnende auf der Landseite. richtung +1: Bruecke geht zu groesserem s.</summary>
        static void Widerlager(Gruppe g, float sAb, int richtung)
        {
            var mitte = Welt(Abb.R, sAb - richtung * 0.75f, 0f, 0f, out var vorn, out var li);
            float boden = float.MaxValue;
            for (float q = -19f; q <= 19.01f; q += 4.75f) { var w = Welt(Abb.R, sAb + richtung * 1.5f, q, 0f); boden = Mathf.Min(boden, Gelaende(w.x, w.z)); }
            float oben = mitte.y - 0.2f, unten = Mathf.Min(boden, oben - 1f) - 1.5f;
            Quader(g, "concrete", new Vector3(mitte.x, (oben + unten) * 0.5f, mitte.z), vorn, Vector3.up, li, 0.75f, (oben - unten) * 0.5f, 19.3f, true);
        }

        struct Anker { public string Name; public Vector3 Pos; public float Yaw; }

        static List<Anker> _letzteAnker = new List<Anker>();
        static float _letztesAbR, _letztesAbN;

        // ------------------------------------------------------------------
        // Im Weltbau
        // ------------------------------------------------------------------

        public const string WeltPfad = "Assets/_Project/Generated/Bruecke/bruecke_rio_niteroi.glb";

        /// <summary>Was der Weltbau von der Bruecke wissen muss.</summary>
        public sealed class Weltbau
        {
            public string Pfad;
            public string Bericht;
            /// <summary>Korridor an Land: gesperrt (keine Haeuser, keine Stadtstrassen) und auf Strassenhoehe eingeebnet.</summary>
            public readonly List<(Vector2 mitte, Vector2 groesse, float yaw, float hoehe, bool sperren)> Flaechen = new List<(Vector2, Vector2, float, float, bool)>();
            /// <summary>Anschluesse fuer das Stadtnetz: Position, Yaw nach aussen, Avenida oder Rua.</summary>
            public readonly List<(Vector3 pos, float yaw, bool avenida)> Enden = new List<(Vector3, float, bool)>();
        }

        /// <summary>
        /// Baut das Modell auf das Hoehenfeld des Weltbaus (vor dem Einebnen),
        /// legt es als GLB unter Generated ab und liefert Korridor und Anschluesse.
        /// </summary>
        public static Weltbau ImWeltbau(RioWorldTerrain t)
        {
            var wb = new Weltbau { Pfad = WeltPfad };
            string ordner = Path.GetFullPath(Path.Combine(Application.dataPath, "_Project/Generated/Bruecke"));
            BodenFn = (x, z) => t.SampleHeight(new Vector2(x, z));
            try { wb.Bericht = Erzeugen(ordner, false, false); }
            finally { BodenFn = null; }

            void Land(Abb a, float uAb)
            {
                for (float u = 0f; u < uAb; u += 12f)
                {
                    float u1 = Mathf.Min(u + 12f, uAb), um = (u + u1) * 0.5f;
                    float halb = um < UZusammen + 20f ? 37f : 19.5f;
                    var m = Welt(a, um, 0f, 0f, out var vorn, out _);
                    float yaw = Mathf.Atan2(vorn.x, vorn.z) * Mathf.Rad2Deg;
                    // Die Kacheln am Stadtrand nicht fuer Strassen sperren: sonst findet
                    // das Stadtnetz keinen Weg an die Anschluesse (12 m Sperrabstand).
                    wb.Flaechen.Add((new Vector2(m.x, m.z), new Vector2(2f * halb, (u1 - u) + 2f), yaw, m.y - 0.15f, u >= UKachel));
                }
            }
            Land(Abb.R, _letztesAbR);
            Land(Abb.N, LGes - _letztesAbN);
            foreach (var a in _letzteAnker) wb.Enden.Add((a.Pos, a.Yaw, a.Name.Contains("Avenida")));
            return wb;
        }

        // ------------------------------------------------------------------
        // Erzeugen
        // ------------------------------------------------------------------

        public static string Erzeugen(string ordner, bool vorschau, bool mitUmgebung = true)
        {
            Directory.CreateDirectory(ordner);
            Materialien.Clear();
            var bericht = new StringBuilder();
            LadeSchrift();

            // --- Trasse ---
            Loesen(out float L1, out float Rw);
            T = new Trasse(RioStart, 0f);
            T.Gerade(L1); T.Bogen(R1, W1); T.Bogen(Rw, W2); T.Bogen(R3, W3); T.Gerade(L5);
            float L = LGes = T.Laenge;
            float sB1 = L1 + R1 * W1 * Mathf.Deg2Rad, sBw = sB1 + Rw * W2 * Mathf.Deg2Rad, sB3 = sBw + R3 * W3 * Mathf.Deg2Rad;

            // Probestellen entlang der Trasse: dicht am Stadtrand und in engen Boegen
            SG = new List<float>();
            for (float s = 0f; s < L;)
            {
                SG.Add(s);
                float uRand = Mathf.Min(s, L - s);
                float step = uRand < 300f ? 2f : s < L1 ? 24f : s < sB1 ? 4f : s < sBw ? 12f : s < sB3 ? 4f : 24f;
                s += step;
            }
            SG.Add(L);

            // --- Gelaende entlang der Trasse, alle 4 m ---
            const float ds = 4f;
            int nS = Mathf.CeilToInt(L / ds) + 1;
            var gT = new float[nS];
            for (int i = 0; i < nS; i++) { T.Punkt(Mathf.Min(i * ds, L), out var p, out _); gT[i] = Gelaende(p.x, p.y); }
            float G(float s) { float f = Mathf.Clamp(s / ds, 0, nS - 1.001f); int i = (int)f; return Mathf.Lerp(gT[i], gT[i + 1], f - i); }

            int uR = -1, uN = -1;
            for (int i = 0; i < nS - 8 && uR < 0; i++)
            {
                bool wasser = true;
                for (int k = 0; k < 8; k++) if (gT[i + k] >= 0.3f) { wasser = false; break; }
                if (wasser) uR = i;
            }
            for (int i = nS - 1; i >= 8 && uN < 0; i--)
            {
                bool wasser = true;
                for (int k = 0; k < 8; k++) if (gT[i - k] >= 0.3f) { wasser = false; break; }
                if (wasser) uN = i;
            }
            if (uR < 0 || uN < 0) throw new Exception("Ufer entlang der Trasse nicht gefunden");
            float ufR = uR * ds, ufN = uN * ds;
            float sC = (ufR + ufN) * 0.5f;

            // --- Landprofil: geglaettetes Gelaende, Enden auf Gelaendehoehe, hoechstens 5 % ---
            var hL = new float[nS];
            for (int i = 0; i < nS; i++)
            {
                float sum = 0; int cnt = 0;
                for (int k = -20; k <= 20; k++) { int j = i + k; if (j < 0 || j >= nS) continue; sum += Mathf.Max(1f, gT[j]); cnt++; }
                hL[i] = sum / cnt;
            }
            {
                float g5 = 0.05f * ds;
                for (int it = 0; it < 60; it++)
                {
                    hL[0] = Mathf.Max(1f, gT[0]); hL[nS - 1] = Mathf.Max(1f, gT[nS - 1]);
                    for (int i = 1; i < nS; i++) hL[i] = Mathf.Clamp(hL[i], hL[i - 1] - g5, hL[i - 1] + g5);
                    for (int i = nS - 2; i >= 0; i--) hL[i] = Mathf.Clamp(hL[i], hL[i + 1] - g5, hL[i + 1] + g5);
                }
            }
            float HL(float s) { float f = Mathf.Clamp(s / ds, 0, nS - 1.001f); int i = (int)f; return Mathf.Lerp(hL[i], hL[i + 1], f - i); }

            // --- Bogen ueber das Wasser: beginnt 150 m vor dem Ufer flach, Scheitel in der Mitte ---
            float sR0 = ufR - 150f, sN0 = ufN + 150f, h0R = HL(sR0), h0N = HL(sN0);
            float Hoehe(float s)
            {
                if (s <= sR0 - 120f) return HL(s);
                if (s < sR0) return Mathf.Lerp(HL(s), h0R, Mathf.SmoothStep(0f, 1f, (s - (sR0 - 120f)) / 120f));
                if (s <= sC) return h0R + (Scheitel - h0R) * (1f - Mathf.Cos(Mathf.PI * (s - sR0) / (sC - sR0))) * 0.5f;
                if (s < sN0) return h0N + (Scheitel - h0N) * (1f - Mathf.Cos(Mathf.PI * (sN0 - s) / (sN0 - sC))) * 0.5f;
                if (s < sN0 + 120f) return Mathf.Lerp(HL(s), h0N, Mathf.SmoothStep(0f, 1f, ((sN0 + 120f) - s) / 120f));
                return HL(s);
            }
            H = Hoehe;

            // --- Widerlager: wo der Kastentraeger 0,6 m ueber dem hoechsten Gelaende unter der Fahrbahn liegt ---
            float Luft(float s)
            {
                float m = float.NegativeInfinity;
                for (float q = -18f; q <= 18.01f; q += 6f) { var w = Welt(Abb.R, s, q, 0f); m = Mathf.Max(m, Gelaende(w.x, w.z)); }
                return Hoehe(s) - m;
            }
            float sAbR = ufR, sAbN = ufN;
            for (float s = sR0; s < ufR; s += 2f) if (Luft(s) >= 3.2f) { sAbR = s; break; }
            for (float s = sN0; s > ufN; s -= 2f) if (Luft(s) >= 3.2f) { sAbN = s; break; }
            float uAbR = sAbR, uAbN = L - sAbN;

            float maxSt = 0f, minLuft = float.MaxValue;
            for (float s = 0f; s < L - 2f; s += 2f) maxSt = Mathf.Max(maxSt, Mathf.Abs(Hoehe(s + 2f) - Hoehe(s)) / 2f);
            for (float s = sAbR + 2f; s < sAbN - 2f; s += 4f) minLuft = Mathf.Min(minLuft, Hoehe(s) - 2.6f - G(s));
            bericht.AppendLine($"Trasse {L:F0} m; Ufer bei s {ufR:F0} / {ufN:F0}; Bruecke von {sAbR:F0} bis {sAbN:F0} ({sAbN - sAbR:F0} m), Fahrbahn dort {Hoehe(sAbR):F1} / {Hoehe(sAbN):F1} m");
            bericht.AppendLine($"Steilste Stelle {maxSt * 100f:F1} %, Kastentraeger mindestens {minLuft:F1} m ueber Grund/Wasser; Landstrecke Rio {uAbR:F0} m, Niteroi {uAbN:F0} m");

            // --- Bences Teile ---
            var seg38 = Lade("38_bruecke_segment", 24f);
            var schnell45 = Lade("45_schnellstrasse_gerade", 24f);
            Lade("48_schnellstrasse_abfahrt", 48f);    // fuer das Gruen der Schilder
            var deko = new Deko
            {
                Avenida = Lade("09_avenida_gerade", 24f),
                Rua = Lade("01_rua_gerade", 12f),
            };
            var fundament = Lade("41_pfeiler_fundament", 1f);
            var schaft = Lade("43_pfeiler_schaft_8m", 8f);
            var pkopf = Lade("44_pfeiler_kopf", 1.4f);
            deko.LampeEin = Ausschnitt(seg38, new[] { "frame_black", "lamp" }, new Bounds(new Vector3(-4.85f, 5.5f, -6f), new Vector3(2.4f, 10f, 1.0f)), new Vector3(-5.7f, 0.85f, -6f));
            deko.LampeDoppel = Ausschnitt(schnell45, new[] { "frame_black", "lamp" }, new Bounds(new Vector3(0f, 6f, 0f), new Vector3(6f, 11f, 1.0f)), new Vector3(0f, 0.85f, 0f));
            deko.Palme = Ausschnitt(deko.Avenida, new[] { "palm_trunk", "palm_leaf" }, new Bounds(new Vector3(0f, 5f, -6f), new Vector3(8f, 12f, 8f)), new Vector3(0f, 0.2f, -6f));
            deko.Baum = Ausschnitt(deko.Avenida, new[] { "palm_trunk", "plant" }, new Bounds(new Vector3(-10.6f, 3f, -6f), new Vector3(4.5f, 7f, 5f)), new Vector3(-10.6f, 0.15f, -6f));

            // --- Bauen ---
            var gB = new Gruppe { Name = "Bruecke" };
            var gP = new Gruppe { Name = "Pfeiler" };
            var gR = new Gruppe { Name = "Rio_Zufahrt" };
            var gN = new Gruppe { Name = "Niteroi_Zufahrt" };
            var gS = new Gruppe { Name = "Schilder" };

            Stadtanschluss(Abb.R, gR, gS, uAbR, deko, "RIO", "AVBRASIL", "NITEROI");
            Stadtanschluss(Abb.N, gN, gS, uAbN, deko, "NITEROI", "SAOGONCALO", "RIO");
            Ueberbau(gB, sAbR, sAbN, deko.LampeEin);
            Widerlager(gB, sAbR, +1);
            Widerlager(gB, sAbN, -1);

            // Pfeiler: Doppelpfeiler unter beiden Kastentraegern
            int nFeld = Mathf.Max(2, Mathf.RoundToInt((sAbN - sAbR) / Pfeilerabstand));
            float feld = (sAbN - sAbR) / nFeld;
            int pfeiler = 0; float hoechster = 0f;
            var pfeilerS = new List<(float s, float grund)>();
            for (int k = 1; k < nFeld; k++)
            {
                float s = sAbR + k * feld;
                T.Punkt(s, out var p, out float psi);
                var li = Trasse.Links(psi);
                float traeger = Hoehe(s) - 2.6f;
                pfeilerS.Add((s, Gelaende(p.x, p.y)));
                foreach (float sg in new[] { -1f, 1f })
                {
                    var q = p + li * (sg * DMitte);
                    float grund = Gelaende(q.x, q.y);
                    float fundUnten = grund;
                    if (grund < 0f) { Starr(gP, schaft, q, psi, grund, -grund / 8f); fundUnten = 0f; }
                    Starr(gP, fundament, q, psi, fundUnten, 1f);
                    float kopfUnten = traeger - 1.4f, schaftH = kopfUnten - (fundUnten + 1f);
                    if (schaftH > 0.05f) Starr(gP, schaft, q, psi, fundUnten + 1f, schaftH / 8f);
                    Starr(gP, pkopf, q, psi, Mathf.Max(kopfUnten, fundUnten + 1f), 1f);
                    hoechster = Mathf.Max(hoechster, Hoehe(s) - grund);
                    pfeiler++;
                }
            }

            // --- Anschluesse fuer das Strassennetz (lokale Z zeigt aus dem Modell hinaus) ---
            var anker = new List<Anker>();
            void SetzeAnker(string name, Abb a, float q)
            {
                var pos = Welt(a, 0f, q, 0f, out var vorn, out _);
                var raus = -vorn;
                anker.Add(new Anker { Name = name, Pos = pos, Yaw = Mathf.Atan2(raus.x, raus.z) * Mathf.Rad2Deg });
            }
            SetzeAnker("Anschluss_Avenida_Rio", Abb.R, 0f);
            SetzeAnker("Anschluss_Rua_Rio_Rechts", Abb.R, -QRua);
            SetzeAnker("Anschluss_Rua_Rio_Links", Abb.R, QRua);
            SetzeAnker("Anschluss_Avenida_Niteroi", Abb.N, 0f);
            SetzeAnker("Anschluss_Rua_Niteroi_Rechts", Abb.N, -QRua);
            SetzeAnker("Anschluss_Rua_Niteroi_Links", Abb.N, QRua);

            // --- Ausgabe Modell ---
            var gruppen = new List<Gruppe> { gB, gP, gR, gN, gS };
            _letzteGruppen = gruppen;
            var glb = Glb("Bruecke_Rio_Niteroi", gruppen, anker);
            string pfadModell = Path.Combine(ordner, "bruecke_rio_niteroi.glb");
            if (mitUmgebung) File.WriteAllBytes(pfadModell, glb.bytes);
            if (mitUmgebung) Gz(pfadModell);
            _letzteAnker = anker; _letztesAbR = sAbR; _letztesAbN = sAbN;
            bericht.AppendLine($"Modell: {glb.dreiecke:N0} Dreiecke, Hitboxen {glb.kollDreiecke:N0}, {glb.bytes.Length / 1048576f:F1} MB, {pfeiler} Pfeiler in {nFeld} Feldern zu {feld:F1} m, hoechster {hoechster:F0} m");

            // --- Trasse als JSON (Weltkoordinaten Unity) ---
            var js = new StringBuilder();
            js.Append("{\"laenge\":").Append(F(L)).Append(",\"sA\":").Append(F(sAbR)).Append(",\"sB\":").Append(F(sAbN))
              .Append(",\"sC\":").Append(F(sC)).Append(",\"scheitel\":").Append(F(Scheitel))
              .Append(",\"segment\":").Append(F(feld)).Append(",\"segmente\":").Append(nFeld)
              .Append(",\"kopfRio\":").Append(F(Hoehe(sAbR))).Append(",\"kopfNiteroi\":").Append(F(Hoehe(sAbN)))
              .Append(",\"spuren\":4,\"breite\":").Append(F(2 * QGras)).Append(",\"uKachel\":").Append(F(UKachel)).Append(",\"uZusammen\":").Append(F(UZusammen))
              .Append(",\"dreiecke\":").Append(glb.dreiecke).Append(",\"hitbox\":").Append(glb.kollDreiecke)
              .Append(",\"hoechsterPfeiler\":").Append(F(hoechster)).Append(",\"steigung\":").Append(F(maxSt * 100f))
              .Append(",\"pfeiler\":[");
            for (int i = 0; i < pfeilerS.Count; i++)
            {
                if (i > 0) js.Append(',');
                js.Append('[').Append(F(pfeilerS[i].s)).Append(',').Append(F(pfeilerS[i].grund)).Append(']');
            }
            js.Append("],\"punkte\":[");
            for (float s = 0f; s <= L + 0.01f; s += 6f)
            {
                T.Punkt(s, out var p, out float psi);
                if (s > 0f) js.Append(',');
                js.Append('[').Append(F(s)).Append(',').Append(F(p.x)).Append(',').Append(F(Hoehe(s))).Append(',').Append(F(p.y)).Append(',').Append(F(psi)).Append(',').Append(F(G(s))).Append(']');
            }
            js.Append("],\"anker\":[");
            for (int i = 0; i < anker.Count; i++)
            {
                if (i > 0) js.Append(',');
                js.Append("{\"name\":\"").Append(anker[i].Name).Append("\",\"pos\":[").Append(F(anker[i].Pos.x)).Append(',').Append(F(anker[i].Pos.y)).Append(',').Append(F(anker[i].Pos.z)).Append("],\"yaw\":").Append(F(anker[i].Yaw)).Append('}');
            }
            js.Append("]}");
            File.WriteAllText(Path.Combine(ordner, "trasse.json"), js.ToString());

            // --- Umgebung fuer den Viewer ---
            if (mitUmgebung) bericht.AppendLine(Umgebung(ordner, sAbR, sAbN));

            if (vorschau) Vorschau(gruppen);
            return bericht.ToString();
        }

        static string F(float v) => v.ToString("0.###", Inv);

        static void Gz(string pfad)
        {
            using (var ein = File.OpenRead(pfad))
            using (var aus = File.Create(pfad + ".gz"))
            using (var gz = new GZipStream(aus, System.IO.Compression.CompressionLevel.Optimal))
                ein.CopyTo(gz);
        }

        // ------------------------------------------------------------------
        // Umgebung: Gelaende (unter den Zufahrten eingeebnet), Stadt, Wahrzeichen
        // ------------------------------------------------------------------

        const float UXmin = -2304f, UXmax = 1956f, UZmin = 300f, UZmax = 2760f, UCell = 12f;

        static string Umgebung(string ordner, float sAbR, float sAbN)
        {
            float L = LGes;
            int nx = Mathf.RoundToInt((UXmax - UXmin) / UCell) + 1;
            int nz = Mathf.RoundToInt((UZmax - UZmin) / UCell) + 1;
            var h = new float[nx * nz];
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                    h[ix * nz + iz] = Gelaende(UXmin + ix * UCell, UZmin + iz * UCell);

            var pts = new List<(Vector2 p, float s)>();
            for (float s = 0f; s <= L; s += 2f) { T.Punkt(s, out var p, out _); pts.Add((p, s)); }
            var raster = new Dictionary<long, List<int>>();
            long Key(int a, int b) => ((long)a << 32) ^ (uint)b;
            for (int i = 0; i < pts.Count; i++)
            {
                long k = Key(Mathf.FloorToInt(pts[i].p.x / 50f), Mathf.FloorToInt(pts[i].p.y / 50f));
                if (!raster.TryGetValue(k, out var l)) raster[k] = l = new List<int>();
                l.Add(i);
            }

            // Einebnen wie spaeter in Unity: Strassenhoehe unter allen Zufahrten, unter der Bruecke bleibt das Gelaende
            const float blend = 30f;
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                {
                    var q = new Vector2(UXmin + ix * UCell, UZmin + iz * UCell);
                    int cx = Mathf.FloorToInt(q.x / 50f), cz = Mathf.FloorToInt(q.y / 50f);
                    float best = float.MaxValue; int bi = -1;
                    for (int dx = -2; dx <= 2; dx++)
                        for (int dz = -2; dz <= 2; dz++)
                        {
                            if (!raster.TryGetValue(Key(cx + dx, cz + dz), out var l)) continue;
                            foreach (int i in l) { float d = (pts[i].p - q).sqrMagnitude; if (d < best) { best = d; bi = i; } }
                        }
                    if (bi < 0) continue;
                    float s = pts[bi].s;
                    if (s > sAbR && s < sAbN) continue;
                    float uRand = Mathf.Min(s, L - s);
                    float halb = uRand < UZusammen + 40f ? 37.5f : 20f;
                    float d0 = Mathf.Sqrt(best);
                    if (d0 > halb + blend) continue;
                    float ziel = H(s) - 0.15f;
                    float w = d0 <= halb ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (d0 - halb) / blend);
                    int idx = ix * nz + iz;
                    h[idx] = Mathf.Lerp(h[idx], ziel, w);
                }

            Vector3 Pkt(int ix, int iz) => new Vector3(UXmin + ix * UCell, h[ix * nz + iz], UZmin + iz * UCell);
            Vector3 Nrm(int ix, int iz)
            {
                int x0 = Mathf.Max(0, ix - 1), x1 = Mathf.Min(nx - 1, ix + 1), z0 = Mathf.Max(0, iz - 1), z1 = Mathf.Min(nz - 1, iz + 1);
                float dx = (h[x1 * nz + iz] - h[x0 * nz + iz]) / ((x1 - x0) * UCell);
                float dz = (h[ix * nz + z1] - h[ix * nz + z0]) / ((z1 - z0) * UCell);
                return new Vector3(-dx, 1f, -dz).normalized;
            }
            var gelaende = new Gruppe { Name = "Gelaende" };
            for (int ix = 0; ix < nx - 1; ix++)
                for (int iz = 0; iz < nz - 1; iz++)
                {
                    float a = h[ix * nz + iz], b = h[(ix + 1) * nz + iz], c = h[(ix + 1) * nz + iz + 1], d = h[ix * nz + iz + 1];
                    float avg = (a + b + c + d) * 0.25f;
                    float span = Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d)) - Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d));
                    string mat = avg < -0.3f ? "M_SeaFloor" : avg < 2.6f ? "M_Sand" : (span / UCell > 0.55f || avg > 125f) ? "M_Rock" : "M_Grass";
                    var z = gelaende.Ziel(mat);
                    int k = z.P.Count;
                    z.P.Add(Pkt(ix, iz)); z.N.Add(Nrm(ix, iz));
                    z.P.Add(Pkt(ix, iz + 1)); z.N.Add(Nrm(ix, iz + 1));
                    z.P.Add(Pkt(ix + 1, iz + 1)); z.N.Add(Nrm(ix + 1, iz + 1));
                    z.P.Add(Pkt(ix + 1, iz)); z.N.Add(Nrm(ix + 1, iz));
                    z.I.Add(k); z.I.Add(k + 1); z.I.Add(k + 2);
                    z.I.Add(k); z.I.Add(k + 2); z.I.Add(k + 3);
                }
            foreach (var mn in new[] { "M_SeaFloor", "M_Sand", "M_Rock", "M_Grass" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/World/" + mn + ".mat");
                if (m != null) Materialien[mn] = m;
            }

            var stadt = new Gruppe { Name = "Stadt" };
            var lod = GameObject.Find("Rio_World/FarLod");
            int stadtTris = 0;
            if (lod != null)
                foreach (var mf in lod.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mf.sharedMesh == null || mr == null) continue;
                    string mat = mr.sharedMaterial != null ? mr.sharedMaterial.name : "stadt";
                    if (mr.sharedMaterial != null && !Materialien.ContainsKey(mat)) Materialien[mat] = mr.sharedMaterial;
                    stadtTris += Ausschnitt(stadt.Ziel(mat), mf);
                }
            var wz = GameObject.Find("Rio_World/Wahrzeichen");
            if (wz != null)
                foreach (var mr in wz.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (!mr.enabled) continue;
                    var b = mr.bounds;
                    if (b.max.x < UXmin || b.min.x > UXmax || b.max.z < UZmin || b.min.z > UZmax) continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || mr.sharedMaterial == null) continue;
                    if (mf.name.Contains("__")) continue;
                    string mat = mr.sharedMaterial.name;
                    if (!Materialien.ContainsKey(mat)) Materialien[mat] = mr.sharedMaterial;
                    stadtTris += Ausschnitt(stadt.Ziel(mat), mf);
                }

            var glb = Glb("Umgebung", new List<Gruppe> { gelaende, stadt }, new List<Anker>());
            string pfad = Path.Combine(ordner, "umgebung.glb");
            File.WriteAllBytes(pfad, glb.bytes);
            Gz(pfad);
            return $"Umgebung: {nx}x{nz} Gelaendepunkte, Stadt {stadtTris:N0} Dreiecke, {glb.bytes.Length / 1048576f:F1} MB";
        }

        static int Ausschnitt(Puffer z, MeshFilter mf)
        {
            if (!mf.sharedMesh.isReadable) return 0;
            var m = mf.transform.localToWorldMatrix;
            var v = mf.sharedMesh.vertices; var n = mf.sharedMesh.normals;
            bool hatN = n != null && n.Length == v.Length;
            int count = 0;
            for (int sub = 0; sub < mf.sharedMesh.subMeshCount; sub++)
            {
                var t = mf.sharedMesh.GetTriangles(sub);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var a = m.MultiplyPoint3x4(v[t[i]]); var b = m.MultiplyPoint3x4(v[t[i + 1]]); var c = m.MultiplyPoint3x4(v[t[i + 2]]);
                    float cx = (a.x + b.x + c.x) / 3f, cz = (a.z + b.z + c.z) / 3f;
                    if (cx < UXmin || cx > UXmax || cz < UZmin || cz > UZmax) continue;
                    var nf = Vector3.Cross(b - a, c - a).normalized;
                    int k = z.P.Count;
                    z.P.Add(a); z.P.Add(b); z.P.Add(c);
                    if (hatN) { z.N.Add(m.MultiplyVector(n[t[i]]).normalized); z.N.Add(m.MultiplyVector(n[t[i + 1]]).normalized); z.N.Add(m.MultiplyVector(n[t[i + 2]]).normalized); }
                    else { z.N.Add(nf); z.N.Add(nf); z.N.Add(nf); }
                    z.I.Add(k); z.I.Add(k + 1); z.I.Add(k + 2);
                    count++;
                }
            }
            return count;
        }

        // ------------------------------------------------------------------
        // GLB schreiben
        // ------------------------------------------------------------------

        /// <summary>
        /// Schreibt die Gruppen als GLB. Unity -&gt; glTF: X gespiegelt, Dreiecke
        /// umgekehrt herum - so wie glTFast beim Import zurueckrechnet. Gleiche
        /// Vertices (Position + Normale) werden zusammengelegt.
        /// </summary>
        static (byte[] bytes, int dreiecke, int kollDreiecke) Glb(string wurzelName, List<Gruppe> gruppen, List<Anker> anker)
        {
            var bin = new MemoryStream();
            var w = new BinaryWriter(bin);
            var views = new StringBuilder(); var accs = new StringBuilder(); var meshes = new StringBuilder();
            int nViews = 0, nAccs = 0, nMeshes = 0, nNodes = 1;
            var matIndex = new Dictionary<string, int>();
            var matJson = new StringBuilder();
            var wurzelKinder = new List<int>();
            var knoten = new List<string>();
            int dreiecke = 0, koll = 0;

            void Pad() { while (bin.Length % 4 != 0) w.Write((byte)0); }
            int View(long off, long len, int target)
            {
                if (nViews > 0) views.Append(',');
                views.Append("{\"buffer\":0,\"byteOffset\":").Append(off).Append(",\"byteLength\":").Append(len);
                if (target != 0) views.Append(",\"target\":").Append(target);
                views.Append('}');
                return nViews++;
            }
            int Acc(int view, int compType, int count, string type, string extra)
            {
                if (nAccs > 0) accs.Append(',');
                accs.Append("{\"bufferView\":").Append(view).Append(",\"componentType\":").Append(compType)
                    .Append(",\"count\":").Append(count).Append(",\"type\":\"").Append(type).Append('"').Append(extra).Append('}');
                return nAccs++;
            }
            int Mat(string name)
            {
                if (matIndex.TryGetValue(name, out int i)) return i;
                i = matIndex.Count; matIndex[name] = i;
                if (i > 0) matJson.Append(',');
                Color col = Color.gray; float metal = 0f, rough = 0.9f; Color em = Color.black;
                if (Materialien.TryGetValue(name, out var m) && m != null)
                {
                    if (m.HasProperty("baseColorFactor")) col = m.GetColor("baseColorFactor");
                    else if (m.HasProperty("_BaseColor")) col = m.GetColor("_BaseColor");
                    else if (m.HasProperty("_Color")) col = m.GetColor("_Color");
                    if (m.HasProperty("metallicFactor")) metal = m.GetFloat("metallicFactor"); else if (m.HasProperty("_Metallic")) metal = m.GetFloat("_Metallic");
                    if (m.HasProperty("roughnessFactor")) rough = m.GetFloat("roughnessFactor"); else if (m.HasProperty("_Smoothness")) rough = 1f - m.GetFloat("_Smoothness");
                    if (m.HasProperty("emissiveFactor")) em = m.GetColor("emissiveFactor");
                }
                else if (Eigenfarben.TryGetValue(name, out var ef)) { col = ef; rough = 0.6f; }
                var lin = col.linear; var eml = em.linear;
                matJson.Append("{\"name\":\"").Append(name).Append("\",\"pbrMetallicRoughness\":{\"baseColorFactor\":[")
                    .Append(F(lin.r)).Append(',').Append(F(lin.g)).Append(',').Append(F(lin.b)).Append(',').Append(F(col.a))
                    .Append("],\"metallicFactor\":").Append(F(metal)).Append(",\"roughnessFactor\":").Append(F(rough)).Append('}');
                if (eml.r + eml.g + eml.b > 0.001f) matJson.Append(",\"emissiveFactor\":[").Append(F(eml.r)).Append(',').Append(F(eml.g)).Append(',').Append(F(eml.b)).Append(']');
                if (col.a < 0.999f) matJson.Append(",\"alphaMode\":\"BLEND\"");
                matJson.Append('}');
                return i;
            }

            foreach (var g in gruppen)
            {
                var kinder = new List<int>();
                foreach (var kv in g.Mats)
                {
                    var p = kv.Value;
                    if (p.I.Count == 0) continue;
                    var map = new Dictionary<(long, long, long, int, int, int), int>();
                    var vp = new List<Vector3>(); var vn = new List<Vector3>();
                    var neu = new int[p.P.Count];
                    for (int i = 0; i < p.P.Count; i++)
                    {
                        var a = p.P[i]; var n = p.N[i];
                        var key = ((long)Mathf.Round(a.x * 1000f), (long)Mathf.Round(a.y * 1000f), (long)Mathf.Round(a.z * 1000f),
                                   Mathf.RoundToInt(n.x * 1000f), Mathf.RoundToInt(n.y * 1000f), Mathf.RoundToInt(n.z * 1000f));
                        if (!map.TryGetValue(key, out int j)) { j = vp.Count; map[key] = j; vp.Add(a); vn.Add(n); }
                        neu[i] = j;
                    }
                    Pad(); long off = bin.Length;
                    Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), mx = -mn;
                    foreach (var a in vp)
                    {
                        float gx = -a.x;
                        w.Write(gx); w.Write(a.y); w.Write(a.z);
                        mn = Vector3.Min(mn, new Vector3(gx, a.y, a.z)); mx = Vector3.Max(mx, new Vector3(gx, a.y, a.z));
                    }
                    int vPos = View(off, bin.Length - off, 34962);
                    int aPos = Acc(vPos, 5126, vp.Count, "VEC3",
                        ",\"min\":[" + F(mn.x) + "," + F(mn.y) + "," + F(mn.z) + "],\"max\":[" + F(mx.x) + "," + F(mx.y) + "," + F(mx.z) + "]");
                    Pad(); off = bin.Length;
                    foreach (var n in vn) { w.Write(-n.x); w.Write(n.y); w.Write(n.z); }
                    int aNrm = Acc(View(off, bin.Length - off, 34962), 5126, vn.Count, "VEC3", "");
                    Pad(); off = bin.Length;
                    bool kurz = vp.Count < 65536;
                    for (int i = 0; i < p.I.Count; i += 3)
                    {
                        int a = neu[p.I[i]], b = neu[p.I[i + 2]], c = neu[p.I[i + 1]];
                        if (kurz) { w.Write((ushort)a); w.Write((ushort)b); w.Write((ushort)c); }
                        else { w.Write((uint)a); w.Write((uint)b); w.Write((uint)c); }
                    }
                    int aIdx = Acc(View(off, bin.Length - off, 34963), kurz ? 5123 : 5125, p.I.Count, "SCALAR", "");

                    bool istKoll = kv.Key == Koll;
                    int mi = Mat(kv.Key);
                    if (nMeshes > 0) meshes.Append(',');
                    meshes.Append("{\"primitives\":[{\"attributes\":{\"POSITION\":").Append(aPos).Append(",\"NORMAL\":").Append(aNrm)
                          .Append("},\"indices\":").Append(aIdx).Append(",\"material\":").Append(mi).Append("}]}");
                    string nodeName = istKoll ? g.Name + "__kollision" : kv.Key;
                    knoten.Add("{\"name\":\"" + nodeName + "\",\"mesh\":" + nMeshes + "}");
                    kinder.Add(nNodes++);
                    nMeshes++;
                    if (istKoll) koll += p.I.Count / 3; else dreiecke += p.I.Count / 3;
                }
                var sbK = new StringBuilder("{\"name\":\"" + g.Name + "\",\"children\":[");
                for (int i = 0; i < kinder.Count; i++) { if (i > 0) sbK.Append(','); sbK.Append(kinder[i]); }
                sbK.Append("]}");
                knoten.Add(sbK.ToString());
                wurzelKinder.Add(nNodes++);
            }
            foreach (var a in anker)
            {
                float half = -a.Yaw * 0.5f * Mathf.Deg2Rad;
                knoten.Add("{\"name\":\"" + a.Name + "\",\"translation\":[" + F(-a.Pos.x) + "," + F(a.Pos.y) + "," + F(a.Pos.z) +
                           "],\"rotation\":[0," + F(Mathf.Sin(half)) + ",0," + F(Mathf.Cos(half)) + "]}");
                wurzelKinder.Add(nNodes++);
            }

            var json = new StringBuilder();
            json.Append("{\"asset\":{\"version\":\"2.0\",\"generator\":\"Rio Brueckenbauer (Bences Strassenbaukasten)\"},\"scene\":0,\"scenes\":[{\"nodes\":[0]}],\"nodes\":[");
            json.Append("{\"name\":\"").Append(wurzelName).Append("\",\"children\":[");
            for (int i = 0; i < wurzelKinder.Count; i++) { if (i > 0) json.Append(','); json.Append(wurzelKinder[i]); }
            json.Append("]}");
            foreach (var k in knoten) json.Append(',').Append(k);
            json.Append("],\"meshes\":[").Append(meshes).Append("],\"materials\":[").Append(matJson)
                .Append("],\"accessors\":[").Append(accs).Append("],\"bufferViews\":[").Append(views)
                .Append("],\"buffers\":[{\"byteLength\":").Append(bin.Length).Append("}]}");

            var jb = Encoding.UTF8.GetBytes(json.ToString());
            int jLen = (jb.Length + 3) & ~3;
            Pad();
            long bLen = bin.Length;
            var outS = new MemoryStream();
            var o = new BinaryWriter(outS);
            o.Write(0x46546C67u); o.Write(2u); o.Write((uint)(12 + 8 + jLen + 8 + bLen));
            o.Write((uint)jLen); o.Write(0x4E4F534Au); o.Write(jb); for (int i = jb.Length; i < jLen; i++) o.Write((byte)0x20);
            o.Write((uint)bLen); o.Write(0x004E4942u); o.Write(bin.ToArray());
            return (outS.ToArray(), dreiecke, koll);
        }

        // ------------------------------------------------------------------
        // Vorschau in der Szene (zum Anschauen, wird nicht gespeichert)
        // ------------------------------------------------------------------

        /// <summary>
        /// Setzt die zuletzt gebaute Bruecke als Meshes in die Szene (Pivot im
        /// Weltnullpunkt). Die Meshes liegen als Assets unter Generated/Bruecke,
        /// Hitboxen kommen ueber die __kollision-Knoten wie bei allen Modellen.
        /// Kein glb-Import: glTFast liefert hier Meshes ohne Bounds, Unity
        /// blendet sie dann aus.
        /// </summary>
        public static GameObject InSzene(Transform parent)
        {
            if (_letzteGruppen == null) return null;
            const string ordner = "Assets/_Project/Generated/Bruecke";
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Generated")) AssetDatabase.CreateFolder("Assets/_Project", "Generated");
            if (!AssetDatabase.IsValidFolder(ordner)) AssetDatabase.CreateFolder("Assets/_Project/Generated", "Bruecke");
            AssetDatabase.DeleteAsset(WeltPfad);     // alte glb-Fassung, wird nicht mehr gebraucht

            Material vorlage = null;
            foreach (var m in Materialien.Values) if (m != null && m.HasProperty("baseColorFactor")) { vorlage = m; break; }

            var wurzel = new GameObject("Bruecke_Rio_Niteroi");
            wurzel.transform.SetParent(parent, false);
            foreach (var g in _letzteGruppen)
            {
                var go = new GameObject(g.Name);
                go.transform.SetParent(wurzel.transform, false);
                foreach (var kv in g.Mats)
                {
                    if (kv.Value.I.Count == 0) continue;
                    bool koll = kv.Key == Koll;
                    var mesh = new Mesh { name = g.Name + "_" + kv.Key, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    mesh.SetVertices(kv.Value.P); mesh.SetNormals(kv.Value.N); mesh.SetTriangles(kv.Value.I, 0);
                    mesh.RecalculateBounds();
                    string pfad = $"{ordner}/{g.Name}_{kv.Key}.asset";
                    AssetDatabase.DeleteAsset(pfad);
                    AssetDatabase.CreateAsset(mesh, pfad);

                    var c = new GameObject(koll ? g.Name + "__kollision" : kv.Key);
                    c.transform.SetParent(go.transform, false);
                    c.AddComponent<MeshFilter>().sharedMesh = mesh;
                    Material mat = null;
                    if (!koll && !Materialien.TryGetValue(kv.Key, out mat) && Eigenfarben.TryGetValue(kv.Key, out var col) && vorlage != null)
                    {
                        string mp = $"{ordner}/{kv.Key}.mat";
                        mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
                        if (mat == null) { mat = new Material(vorlage) { name = kv.Key }; AssetDatabase.CreateAsset(mat, mp); }
                        mat.SetColor("baseColorFactor", col);
                        EditorUtility.SetDirty(mat);
                    }
                    c.AddComponent<MeshRenderer>().sharedMaterial = koll ? vorlage : mat;
                }
            }
            AssetDatabase.SaveAssets();
            RioKollisionEditor.Einrichten(wurzel, true);
            return wurzel;
        }

        static List<Gruppe> _letzteGruppen;

        static void Vorschau(List<Gruppe> gruppen)
        {
            var alt = GameObject.Find("Bruecke_Vorschau");
            if (alt != null) UnityEngine.Object.DestroyImmediate(alt);
            var wurzel = new GameObject("Bruecke_Vorschau") { hideFlags = HideFlags.DontSave };
            Material vorlage = null;
            foreach (var m in Materialien.Values) if (m != null && m.HasProperty("baseColorFactor")) { vorlage = m; break; }
            foreach (var g in gruppen)
            {
                var go = new GameObject(g.Name);
                go.transform.SetParent(wurzel.transform, false);
                foreach (var kv in g.Mats)
                {
                    if (kv.Key == Koll) continue;
                    var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    m.SetVertices(kv.Value.P); m.SetNormals(kv.Value.N); m.SetTriangles(kv.Value.I, 0);
                    m.RecalculateBounds();
                    var c = new GameObject(kv.Key);
                    c.transform.SetParent(go.transform, false);
                    c.AddComponent<MeshFilter>().sharedMesh = m;
                    if (!Materialien.TryGetValue(kv.Key, out var mat) && Eigenfarben.TryGetValue(kv.Key, out var col) && vorlage != null)
                    {
                        mat = new Material(vorlage) { name = kv.Key, hideFlags = HideFlags.DontSave };
                        mat.SetColor("baseColorFactor", col);
                        Materialien[kv.Key] = mat;
                    }
                    c.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }
            }
        }
    }
}
