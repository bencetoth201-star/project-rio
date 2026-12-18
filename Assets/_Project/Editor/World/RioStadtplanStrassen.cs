using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Rio.WorldGen
{
    /// <summary>
    /// Strassen und Wege der neuen Stadt aus dem Stadtplan.
    ///
    /// Jede Art aus dem Plan bekommt Querschnitt und Materialien ihres Teils
    /// aus Bences Baukasten (Assets/RioStrassen): Rua = 01, Avenida = 09,
    /// Avenida Atlantica = 14, Paralelepipedo = 08, Ladeira = 18, Viela und
    /// Beco = 15, Escadaria = 16. Der Querschnitt wird entlang der Planlinien
    /// gezogen, statt Kacheln aneinanderzureihen: so passt jede Kurve und jede
    /// Steigung. Laternen, Palmen, Masten und die Copacabana-Deko werden aus
    /// den Teilen herausgeloest und in festen Abstaenden aufgestellt.
    /// Kreuzungen fuellt ein Faecher aus den Enden der anstossenden Strassen.
    /// Wege, die in einem Teil des Gassen-Baukastens liegen (Favela-Gassen,
    /// Treppen, Ladeiras), baut <see cref="RioStadtplanGassen"/>; hier wird
    /// unter ihnen nur das Gelaende gestempelt.
    /// </summary>
    public sealed class RioStadtplanStrassen
    {
        const string KitOrdner = "Assets/RioStrassen/Modelle";
        const float Schuerze = 0.45f;   // so weit reicht die Seitenwand unter den Belag

        readonly RioStadtplan _plan;
        readonly RioStadtplanGelaende _g;
        readonly Material _ersatz;

        public int Ketten => _ketten.Count;
        public int Kreuzungen { get; private set; }
        public int DekoTeile { get; private set; }
        public float Kilometer { get; private set; }

        public RioStadtplanStrassen(RioStadtplan plan, RioStadtplanGelaende g, Material ersatz)
        {
            _plan = plan;
            _g = g;
            _ersatz = ersatz;
            MaterialienLaden();
            TeileLaden();
            NetzBauen();
        }

        // ======================================================================
        // Materialien und Deko aus dem Baukasten
        // ======================================================================

        readonly Dictionary<string, Material> _mat = new Dictionary<string, Material>();

        void MaterialienLaden()
        {
            string voll = Path.Combine(Directory.GetCurrentDirectory(), KitOrdner);
            if (!Directory.Exists(voll)) { Debug.LogWarning("[Rio] Baukasten fehlt: " + KitOrdner); return; }
            foreach (var datei in Directory.GetFiles(voll, "*.glb"))
            {
                string pfad = KitOrdner + "/" + Path.GetFileName(datei);
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(pfad))
                    if (o is Material m && !_mat.ContainsKey(m.name)) _mat[m.name] = m;
            }
            // Erde der Feldwege: das Braun aus dem Baukasten, sonst Fels
            if (!_mat.ContainsKey("erde"))
                _mat["erde"] = _mat.TryGetValue("c_7a4e2d", out var e) ? e : _mat.TryGetValue("rock", out var r) ? r : _ersatz;
            if (!_mat.ContainsKey("concrete") && _mat.TryGetValue("beco_concrete", out var b)) _mat["concrete"] = b;
        }

        public Material M(string name)
        {
            if (name != null && _mat.TryGetValue(name, out var m) && m != null) return m;
            return _ersatz;
        }

        /// <summary>Ein Stueck Deko aus einem Teil. Anker im Ursprung, steht auf der linken (-x) Seite.</summary>
        sealed class Teil
        {
            public readonly List<Material> Mat = new List<Material>();
            public readonly List<List<Vector3>> V = new List<List<Vector3>>();
            public readonly List<List<Vector3>> N = new List<List<Vector3>>();
            public readonly List<List<int>> T = new List<List<int>>();
            public int Ecken;
        }

        struct Regel { public string Mat; public Rect Bereich; public float YMin; }

        static Regel R(string mat, float x0, float z0, float x1, float z1, float yMin = -99f) =>
            new Regel { Mat = mat, Bereich = Rect.MinMaxRect(x0, z0, x1, z1), YMin = yMin };

        readonly Dictionary<string, Teil> _teile = new Dictionary<string, Teil>();

        void TeileLaden()
        {
            // Rua (01): Laterne links bei z +3, Palme im Pflanzkasten bei z -3,5
            _teile["LampeRua"] = Loesen("01_rua_gerade", new Vector3(-5.45f, 0f, 3f), false,
                R("frame_black", -6f, 2.4f, -3.4f, 3.6f), R("lamp", -6f, 2.4f, -3.4f, 3.6f));
            _teile["PalmeRua"] = Loesen("01_rua_gerade", new Vector3(-4.8f, 0f, -3.5f), false,
                R("palm_trunk", -5.2f, -4f, -4.4f, -3f), R("plant", -6f, -4.6f, -3.5f, -2.4f), R("curb", -5.4f, -4.1f, -4.2f, -2.9f));
            // Avenida (09): Laterne links bei z +6, Kuebel links bei z -6, Palme im Mittelstreifen bei z -6
            _teile["LampeAvenida"] = Loesen("09_avenida_gerade", new Vector3(-10.8f, 0f, 6f), false,
                R("frame_black", -11.2f, 5.4f, -8.9f, 6.6f), R("lamp", -11.2f, 5.4f, -8.9f, 6.6f));
            _teile["PflanzeAvenida"] = Loesen("09_avenida_gerade", new Vector3(-10.5f, 0f, -6f), false,
                R("plant", -12.1f, -7.5f, -9f, -4.5f), R("palm_trunk", -11.2f, -6.8f, -9.8f, -5.2f), R("curb", -11.3f, -7f, -9.5f, -5f));
            _teile["PalmeMitte"] = Loesen("09_avenida_gerade", new Vector3(0f, 0f, -6f), false,
                R("palm_trunk", -1f, -7f, 1f, -5f), R("palm_leaf", -2.6f, -8.5f, 2.6f, -3.5f));
            // Kopfstein (08): alte Laterne links bei z +3
            _teile["LampeAlt"] = Loesen("08_rua_kopfstein", new Vector3(-5.3f, 0f, 3f), false,
                R("frame_black", -5.8f, 2.5f, -4.8f, 3.5f), R("lamp", -5.8f, 2.5f, -4.8f, 3.5f));
            // Hangstrasse (18): Holzmast rechts bei z +2; dort liegt die Fahrbahn auf 1,67 m
            _teile["Holzmast"] = Loesen("18_hangstrasse", new Vector3(5.3f, 1.67f, 2f), true,
                R("wood_dark", 3.8f, 1.7f, 5.6f, 2.3f), R("lamp", 3.8f, 1.7f, 5.6f, 2.3f));
            // Copacabana (14): alles, was auf dem Querschnitt steht, und das Wellenmuster
            var alles = new List<Regel>();
            foreach (var m in new[] { "palm_trunk", "palm_leaf", "hedge", "cloth_green", "plastic_white", "metal", "parasol", "cloth_yellow", "cloth_red", "frame_black", "lamp" })
                alles.Add(R(m, -30f, -30f, 30f, 30f));
            alles.Add(R("paint_white", -30f, -30f, 30f, 30f, 0.5f));   // Kioskdach, nicht die Fahrbahnstriche
            _teile["CopaDeko"] = Loesen("14_copacabana", Vector3.zero, false, alles.ToArray());
            _teile["CopaWelle"] = Loesen("14_copacabana", Vector3.zero, false, R("calcadao_black", -30f, -30f, 30f, 30f));
        }

        Teil Loesen(string slug, Vector3 anker, bool drehen, params Regel[] regeln)
        {
            var t = new Teil();
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{KitOrdner}/{slug}.glb");
            if (go == null) { Debug.LogWarning($"[Rio] Baukasten-Teil fehlt: {slug}"); return t; }
            var wurzel = go.transform.worldToLocalMatrix;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mesh == null || mr == null) continue;
                var mm = wurzel * mf.transform.localToWorldMatrix;
                var vs = mesh.vertices;
                var ns = mesh.normals;
                var mats = mr.sharedMaterials;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var mat = sub < mats.Length ? mats[sub] : null;
                    if (mat == null) continue;
                    var passend = new List<Regel>();
                    foreach (var r in regeln) if (r.Mat == mat.name) passend.Add(r);
                    if (passend.Count == 0) continue;

                    int slot = t.Mat.IndexOf(mat);
                    if (slot < 0)
                    {
                        slot = t.Mat.Count;
                        t.Mat.Add(mat); t.V.Add(new List<Vector3>()); t.N.Add(new List<Vector3>()); t.T.Add(new List<int>());
                    }
                    var V = t.V[slot]; var N = t.N[slot]; var T = t.T[slot];
                    var neu = new Dictionary<int, int>();
                    var tris = mesh.GetTriangles(sub);
                    for (int i = 0; i + 2 < tris.Length; i += 3)
                    {
                        Vector3 a = mm.MultiplyPoint3x4(vs[tris[i]]), b = mm.MultiplyPoint3x4(vs[tris[i + 1]]), c = mm.MultiplyPoint3x4(vs[tris[i + 2]]);
                        Vector3 z = (a + b + c) / 3f;
                        bool drin = false;
                        foreach (var r in passend)
                            if (r.Bereich.Contains(new Vector2(z.x, z.z)) && z.y >= r.YMin) { drin = true; break; }
                        if (!drin) continue;
                        for (int q = 0; q < 3; q++)
                        {
                            int vi = tris[i + q];
                            if (!neu.TryGetValue(vi, out int ni))
                            {
                                Vector3 p = mm.MultiplyPoint3x4(vs[vi]) - anker;
                                Vector3 n = vi < ns.Length ? mm.MultiplyVector(ns[vi]).normalized : Vector3.up;
                                if (drehen) { p = new Vector3(-p.x, p.y, -p.z); n = new Vector3(-n.x, n.y, -n.z); }
                                ni = V.Count;
                                V.Add(p); N.Add(n);
                                neu[vi] = ni;
                            }
                            T.Add(ni);
                        }
                    }
                }
            }
            foreach (var v in t.V) t.Ecken += v.Count;
            if (t.Ecken == 0) Debug.LogWarning($"[Rio] Aus {slug} nichts herausgeloest");
            return t;
        }

        // ======================================================================
        // Querschnitte
        // ======================================================================

        sealed class Flaeche { public float X0, Y0, X1, Y1; public string Mat; public Vector2 Nach; }
        sealed class Linie { public float X0, X1, Y; public string Mat; public float Strich, Luecke, Phase; }
        sealed class Deko { public string Teil; public float Abstand, X, Dy, Phase; public int Seite; public bool Wechsel; }

        sealed class Art
        {
            public string Name;
            public float Breite;
            public bool Fuss, Treppe;
            public float KernL, KernR, AussenL, AussenR;
            public float Tiefer = 0.12f;                 // Gelaende unter dem Bezug
            public float KernY; public string KernMat;   // Belag in der Kreuzung
            public float EckeY; public string EckeMat;   // Gehweg-Ecken an Kreuzungen, null = keine
            public string SchuerzeMat = "concrete";
            public string SchuerzeMatL;                   // eigene Wand links (Strand)
            public float SchuerzeL = Schuerze, SchuerzeR = Schuerze;
            public float Flicken;
            public readonly List<Flaeche> Profil = new List<Flaeche>();
            public readonly List<Linie> Linien = new List<Linie>();
            public readonly List<Linie> Quer = new List<Linie>();
            public readonly List<Deko> Deko = new List<Deko>();

            public float HalbAussen => Mathf.Max(-AussenL, AussenR);
            public float HalbKern => Mathf.Max(-KernL, KernR);

            public void Flach(float x0, float x1, float y, string mat) =>
                Profil.Add(new Flaeche { X0 = x0, X1 = x1, Y0 = y, Y1 = y, Mat = mat, Nach = Vector2.up });

            public void Wand(float x, float y0, float y1, string mat, float nachX) =>
                Profil.Add(new Flaeche { X0 = x, X1 = x, Y0 = y0, Y1 = y1, Mat = mat, Nach = new Vector2(nachX, 0f) });

            public void Strich(float x0, float x1, float y, string mat, float strich = 0f, float luecke = 0f, float phase = 0f) =>
                Linien.Add(new Linie { X0 = x0, X1 = x1, Y = y, Mat = mat, Strich = strich, Luecke = luecke, Phase = phase });

            public void Kern(float h) { KernL = -h; KernR = h; }
            public void Aussen(float h) { AussenL = -h; AussenR = h; }

            /// <summary>Spiegelt alles, was ganz links der Mitte liegt, nach rechts.</summary>
            public void Spiegeln()
            {
                int n = Profil.Count;
                for (int i = 0; i < n; i++)
                {
                    var f = Profil[i];
                    if (f.X1 > 0.001f) continue;
                    Profil.Add(new Flaeche { X0 = -f.X1, X1 = -f.X0, Y0 = f.Y1, Y1 = f.Y0, Mat = f.Mat, Nach = new Vector2(-f.Nach.x, f.Nach.y) });
                }
                n = Linien.Count;
                for (int i = 0; i < n; i++)
                {
                    var l = Linien[i];
                    if (l.X1 > 0.001f) continue;
                    Linien.Add(new Linie { X0 = -l.X1, X1 = -l.X0, Y = l.Y, Mat = l.Mat, Strich = l.Strich, Luecke = l.Luecke, Phase = l.Phase });
                }
            }

            /// <summary>Aeusserste Kante links bzw. rechts: (x, Hoehe).</summary>
            public Vector2 Rand(bool rechts)
            {
                Vector2 best = new Vector2(rechts ? float.MinValue : float.MaxValue, 0f);
                foreach (var f in Profil)
                {
                    if (Mathf.Abs(f.X1 - f.X0) < 0.001f) continue;
                    if (rechts ? f.X1 > best.x : f.X0 < best.x) best = rechts ? new Vector2(f.X1, f.Y1) : new Vector2(f.X0, f.Y0);
                }
                return best;
            }
        }

        readonly Dictionary<string, Art> _arten = new Dictionary<string, Art>();

        Art Hole(string name, float breite)
        {
            string key = name + "|" + breite.ToString("F1", CultureInfo.InvariantCulture);
            if (_arten.TryGetValue(key, out var a)) return a;
            a = new Art { Name = name, Breite = breite };
            float h = breite * 0.5f;
            switch (name)
            {
                case "ru":   // Teil 01
                    a.Flach(-h, -3.72f, 0.15f, "sidewalk");
                    a.Flach(-3.72f, -3.5f, 0.17f, "curb");
                    a.Wand(-3.5f, 0f, 0.17f, "curb", 1f);
                    a.Flach(-3.5f, 3.5f, 0f, "road_asphalt");
                    a.Strich(-3.21f, -3.09f, 0.006f, "paint_white");
                    a.Strich(-0.08f, 0.08f, 0.006f, "paint_yellow", 3f, 3f);
                    a.Spiegeln();
                    a.Kern(3.5f); a.Aussen(h); a.EckeY = 0.15f; a.EckeMat = "sidewalk"; a.KernMat = "road_asphalt";
                    a.Deko.Add(new Deko { Teil = "LampeRua", X = h - 0.55f, Abstand = 25f, Phase = 8f, Wechsel = true });
                    a.Deko.Add(new Deko { Teil = "PalmeRua", X = h - 1.2f, Abstand = 40f, Phase = 20f, Wechsel = true, Seite = 1 });
                    break;

                case "av":   // Teil 09
                    a.Flach(-h, -9.22f, 0.15f, "sidewalk");
                    a.Flach(-9.22f, -9f, 0.17f, "curb");
                    a.Wand(-9f, 0f, 0.17f, "curb", 1f);
                    a.Flach(-9f, -2f, 0f, "road_asphalt");
                    a.Wand(-2f, 0f, 0.18f, "curb", -1f);
                    a.Flach(-2f, -1.75f, 0.18f, "curb");
                    a.Flach(-1.75f, 1.75f, 0.2f, "grass");
                    a.Strich(-8.75f, -8.65f, 0.006f, "paint_white");
                    a.Strich(-2.35f, -2.25f, 0.006f, "paint_white");
                    a.Strich(-5.56f, -5.44f, 0.006f, "paint_white", 3f, 3f);
                    a.Spiegeln();
                    a.Kern(9f); a.Aussen(h); a.EckeY = 0.15f; a.EckeMat = "sidewalk"; a.KernMat = "road_asphalt";
                    a.Deko.Add(new Deko { Teil = "LampeAvenida", X = h - 1.2f, Abstand = 30f, Phase = 6f });
                    a.Deko.Add(new Deko { Teil = "PflanzeAvenida", X = h - 1.5f, Abstand = 30f, Phase = 21f });
                    a.Deko.Add(new Deko { Teil = "PalmeMitte", X = 0f, Abstand = 24f, Phase = 12f, Seite = -1 });
                    break;

                case "cal":  // Teil 14, um 3 m Richtung Meer verschoben; Strand links
                    a.Flach(-21f, -14.4f, -0.45f, "sand");
                    a.Wand(-14.4f, -0.45f, 0.15f, "sea_wall", -1f);
                    a.Flach(-14.4f, -14f, 0.15f, "sea_wall");
                    a.Flach(-14f, -6.22f, 0.15f, "calcadao_white");
                    a.Flach(-6.22f, -6f, 0.17f, "curb");
                    a.Wand(-6f, 0f, 0.17f, "curb", 1f);
                    a.Flach(-6f, 1f, 0f, "road_asphalt");
                    a.Wand(1f, 0f, 0.18f, "curb", -1f);
                    a.Flach(1f, 1.25f, 0.18f, "curb");
                    a.Flach(1.25f, 4.75f, 0.2f, "grass");
                    a.Flach(4.75f, 5f, 0.18f, "curb");
                    a.Wand(5f, 0f, 0.18f, "curb", 1f);
                    a.Flach(5f, 12f, 0f, "road_asphalt");
                    a.Wand(12f, 0f, 0.17f, "curb", -1f);
                    a.Flach(12f, 12.22f, 0.17f, "curb");
                    a.Flach(12.22f, 15f, 0.15f, "sidewalk");
                    a.Strich(-2.56f, -2.44f, 0.006f, "paint_white", 3f, 3f);
                    a.Strich(8.44f, 8.56f, 0.006f, "paint_white", 3f, 3f);
                    a.KernL = -6f; a.KernR = 12f; a.AussenL = -21f; a.AussenR = 15f;
                    a.EckeY = 0.15f; a.EckeMat = "calcadao_white"; a.KernMat = "road_asphalt";
                    a.Tiefer = 0.6f; a.SchuerzeL = 1.3f; a.SchuerzeMatL = "sand";
                    a.Deko.Add(new Deko { Teil = "CopaWelle", X = 3f, Abstand = 24f, Phase = 12f, Seite = -1 });
                    a.Deko.Add(new Deko { Teil = "CopaDeko", X = 3f, Abstand = 48f, Phase = 24f, Seite = -1 });
                    break;

                case "pp":   // Teil 08: Kopfstein mit Bonde-Schienen
                {
                    float k = breite >= 11f ? 3.5f : 3.2f;
                    a.Flach(-h, -k - 0.22f, 0.15f, "calcadao_white");
                    a.Flach(-k - 0.22f, -k, 0.17f, "curb");
                    a.Wand(-k, 0f, 0.17f, "curb", 1f);
                    a.Flach(-k, k, 0f, "cobble");
                    a.Strich(-0.54f, -0.46f, 0.02f, "metal");
                    for (float x = -k + 0.45f; x < -0.7f; x += 0.55f) a.Strich(x - 0.02f, x + 0.02f, 0.004f, "cobble_line");
                    a.Spiegeln();
                    a.Quer.Add(new Linie { X0 = -k, X1 = k, Y = 0.004f, Mat = "cobble_line", Strich = 0.04f, Luecke = 1.1f });
                    a.Kern(k); a.Aussen(h); a.EckeY = 0.15f; a.EckeMat = "calcadao_white"; a.KernMat = "cobble";
                    a.Deko.Add(new Deko { Teil = "LampeAlt", X = h - 0.7f, Abstand = 30f, Phase = 10f, Wechsel = true });
                    break;
                }

                case "rs":   // Vorstadt: schmaler, verblasste Mitte, Flicken, Holzmasten
                    a.Flach(-h, -3.2f, 0.15f, "beco_concrete");
                    a.Flach(-3.2f, -3f, 0.17f, "curb");
                    a.Wand(-3f, 0f, 0.17f, "curb", 1f);
                    a.Flach(-3f, 3f, 0f, "road_asphalt");
                    a.Strich(-0.06f, 0.06f, 0.006f, "paint_yellow", 1.5f, 5f);
                    a.Spiegeln();
                    a.Kern(3f); a.Aussen(h); a.EckeY = 0.15f; a.EckeMat = "beco_concrete"; a.KernMat = "road_asphalt";
                    a.Flicken = 14f;
                    a.Deko.Add(new Deko { Teil = "Holzmast", X = h - 0.6f, Abstand = 34f, Phase = 9f, Seite = -1 });
                    break;

                case "rg":   // abgenutzt: Gehweg nur links, rechts Erde
                {
                    float gw = h - 1.2f, e = h - 0.8f;
                    a.Flach(-h, -gw, 0.12f, "beco_concrete");
                    a.Wand(-gw, 0f, 0.12f, "curb", 1f);
                    a.Flach(-gw, e, 0f, "road_asphalt");
                    a.Flach(e, h, -0.03f, "erde");
                    a.KernL = -gw; a.KernR = e; a.AussenL = -h; a.AussenR = h;
                    a.EckeY = 0.12f; a.EckeMat = "beco_concrete"; a.KernMat = "road_asphalt";
                    a.Flicken = 8f;
                    a.Deko.Add(new Deko { Teil = "Holzmast", X = h - 0.55f, Abstand = 38f, Phase = 14f, Seite = -1 });
                    break;
                }

                case "rt":   // Feldweg
                    a.Flach(-h, -h + 0.8f, 0f, "grass");
                    a.Flach(-h + 0.8f, h - 0.8f, 0.02f, "erde");
                    a.Flach(h - 0.8f, h, 0f, "grass");
                    a.Kern(h - 0.8f); a.Aussen(h); a.KernMat = "erde"; a.KernY = 0.02f;
                    a.SchuerzeMat = "erde";
                    a.Deko.Add(new Deko { Teil = "Holzmast", X = h + 0.4f, Abstand = 60f, Phase = 20f, Seite = -1, Dy = -0.3f });
                    break;

                case "ld":   // Ladeira der Favela: Beton mit Rillen, Rinnen an den Seiten
                    a.Flach(-h, -h + 0.4f, 0f, "gutter");
                    a.Wand(-h + 0.4f, 0f, 0.05f, "beco_concrete", -1f);
                    a.Flach(-h + 0.4f, h - 0.4f, 0.05f, "beco_concrete");
                    a.Spiegeln();
                    a.Quer.Add(new Linie { X0 = -h + 0.4f, X1 = h - 0.4f, Y = 0.054f, Mat = "gutter", Strich = 0.06f, Luecke = 0.5f });
                    a.Kern(h); a.Aussen(h); a.KernMat = "beco_concrete"; a.KernY = 0.05f;
                    a.SchuerzeMat = "beco_concrete";
                    a.Deko.Add(new Deko { Teil = "Holzmast", X = h + 0.55f, Abstand = 40f, Phase = 12f, Seite = -1, Dy = -0.3f });
                    break;

                case "vi":   // Teil 15
                    a.Fuss = true;
                    a.Flach(-h, h, 0.05f, "beco_concrete");
                    a.Strich(-0.12f, 0.12f, 0.06f, "gutter");
                    a.Kern(h); a.Aussen(h); a.KernMat = "beco_concrete"; a.KernY = 0.05f; a.SchuerzeMat = "beco_concrete";
                    break;

                case "bc":   // Teil 15, schmaler
                    a.Fuss = true;
                    a.Flach(-h, h, 0.05f, "beco_concrete");
                    a.Kern(h); a.Aussen(h); a.KernMat = "beco_concrete"; a.KernY = 0.05f; a.SchuerzeMat = "beco_concrete";
                    break;

                case "pa":   // Vila / Passagem
                    a.Fuss = true;
                    a.Flach(-h, h, 0.04f, "concrete");
                    a.Kern(h); a.Aussen(h); a.KernMat = "concrete"; a.KernY = 0.04f;
                    break;

                case "es":   // Teil 16
                    a.Fuss = true; a.Treppe = true;
                    a.Flach(-h, h, 0.05f, "beco_concrete");
                    a.Kern(h); a.Aussen(h); a.KernMat = "beco_concrete"; a.KernY = 0.05f; a.Tiefer = 0.25f;
                    break;

                default:
                    a.Flach(-h, h, 0f, "road_asphalt");
                    a.Kern(h); a.Aussen(h); a.KernMat = "road_asphalt";
                    break;
            }
            _arten[key] = a;
            return a;
        }

        // ======================================================================
        // Netz: Knoten, Kanten, Ketten
        // ======================================================================

        sealed class Knoten { public Vector3 P; public readonly List<int> Kanten = new List<int>(4); }
        sealed class Kante { public int A, B; public Art Art; public bool Benutzt; }
        sealed class Kette { public Art Art; public readonly List<int> K = new List<int>(); public float Trim0, Trim1; public Bahn Bahn; public int Nr; }
        struct Arm { public Kette K; public bool AmAnfang; public Vector3 U; }

        readonly List<Knoten> _knoten = new List<Knoten>();
        readonly List<Kante> _kanten = new List<Kante>();
        readonly List<Kette> _ketten = new List<Kette>();
        readonly Dictionary<long, int> _knotenIndex = new Dictionary<long, int>();
        readonly Dictionary<int, List<Arm>> _arme = new Dictionary<int, List<Arm>>();

        int KnotenBei(Vector3 p)
        {
            long key = ((long)Mathf.RoundToInt(p.x * 10f) << 32) ^ (uint)Mathf.RoundToInt(p.z * 10f);
            if (_knotenIndex.TryGetValue(key, out int i)) return i;
            i = _knoten.Count;
            _knoten.Add(new Knoten { P = p });
            _knotenIndex[key] = i;
            return i;
        }

        /// <summary>Wege in Teilen des Gassen-Baukastens: dort steht das Teil, hier wird nur das Gelaende darunter gestempelt.</summary>
        readonly List<RioStadtplan.Weg> _gassenWege = new List<RioStadtplan.Weg>();
        public int GassenWege => _gassenWege.Count;

        void NetzBauen()
        {
            var doppelt = new HashSet<(int, int, Art)>();
            foreach (var w in _plan.Wege)
            {
                if (w.Bruecke) continue;   // liegt auf den Ueberfuehrungen der Autobahn
                if (w.IstGasse)
                {
                    if (!w.Anschluss) _gassenWege.Add(w);   // Anschluesse liegen auf der Strasse
                    continue;
                }
                var art = Hole(w.Art, w.Breite);
                int a = KnotenBei(w.A), b = KnotenBei(w.B);
                if (a == b) continue;
                if (!doppelt.Add((Mathf.Min(a, b), Mathf.Max(a, b), art))) continue;
                int ei = _kanten.Count;
                _kanten.Add(new Kante { A = a, B = b, Art = art });
                _knoten[a].Kanten.Add(ei);
                _knoten[b].Kanten.Add(ei);
                Kilometer += Vector2.Distance(new Vector2(w.A.x, w.A.z), new Vector2(w.B.x, w.B.z)) / 1000f;
            }
            AutobahnAnbinden();
            LueckenSchliessen();
            KettenBauen(false);
            KettenBauen(true);
            foreach (var k in _ketten) if (k.Art.Name == "cal") StrandLinks(k);
            foreach (var k in _ketten) ArmeEintragen(k);
            Trimmen();
            foreach (var k in _ketten)
            {
                var pts = new List<Vector3>(k.K.Count);
                foreach (int n in k.K) pts.Add(_knoten[n].P);
                var voll = Bahn.Aus(k.Art.Fuss ? pts : Abrunden(pts, k.Art));
                float L = voll.L;
                float rest = Mathf.Max(0f, L - 0.5f);
                if (k.Trim0 + k.Trim1 > rest)
                {
                    float f = rest / Mathf.Max(0.001f, k.Trim0 + k.Trim1);
                    k.Trim0 *= f; k.Trim1 *= f;
                }
                k.Bahn = voll.Schneiden(k.Trim0, k.Trim1);
            }
            WendeplaetzeSuchen();
            Befunden();
        }

        // ----------------------------------------------------------------------
        // Autobahn: an jedem Anschluss (Ende der Rampe, Rua neben dem T-Stueck,
        // Ende einer Ueberfuehrung) eine Rampe mit Steigung hinauf oder hinab zum
        // naechsten passenden Knoten der Stadt. Die Autobahn liegt 20-45 m unter
        // den Haengen der neuen Stadt, darum duerfen diese Rampen steil sein.
        // ----------------------------------------------------------------------

        const string AnschluessePfad = "Assets/_Project/Editor/World/Daten/autobahn_anschluesse.json";
        const float RampeSteigung = 0.15f, AutobahnSteigung = 0.18f, RampeWeit = 360f;
        readonly HashSet<int> _autobahnKnoten = new HashSet<int>();
        public int AutobahnAngebunden { get; private set; }
        public int AutobahnAnschluesse { get; private set; }

        void AutobahnAnbinden()
        {
            if (!File.Exists(AnschluessePfad)) { Debug.LogWarning("[Rio] Autobahn-Anschluesse fehlen: " + AnschluessePfad); return; }
            var inv = CultureInfo.InvariantCulture;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(AnschluessePfad),
                         "\"x\":([-0-9.]+),\"y\":([-0-9.]+),\"z\":([-0-9.]+),\"yaw\":([-0-9.]+),\"avenida\":(true|false)"))
            {
                AutobahnAnschluesse++;
                var p = new Vector3(float.Parse(m.Groups[1].Value, inv), float.Parse(m.Groups[2].Value, inv), float.Parse(m.Groups[3].Value, inv));
                float yaw = float.Parse(m.Groups[4].Value, inv) * Mathf.Deg2Rad;
                var art = m.Groups[5].Value == "true" ? Hole("av", 24f) : Hole("ru", 12f);
                var dir = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
                var vor = p + dir * 12f;   // erst gerade aus dem Anschluss heraus

                // zuerst geradeaus: die erste Fahrbahn, auf die die Rampe trifft, bekommt eine Kreuzung
                int ziel = -1; float bt = RampeWeit;
                int treffer = -1; float ts = 0f;
                for (int ei = 0; ei < _kanten.Count; ei++)
                {
                    var e = _kanten[ei];
                    if (e.Art.Fuss || e.Benutzt || e.A == e.B) continue;
                    Vector3 qa = _knoten[e.A].P, qb = _knoten[e.B].P;
                    if (!Schneiden2D(vor, vor + dir, qa, qb, out float t, out float s) || s < 0f || s > 1f || t < 8f || t >= bt) continue;
                    if (Mathf.Abs(Mathf.Lerp(qa.y, qb.y, s) - vor.y) > t * AutobahnSteigung) continue;
                    bt = t; treffer = ei; ts = s;
                }
                if (treffer >= 0) ziel = Teilen(treffer, ts);

                var kand = new List<(float k, int n)>();
                for (int n = 0; n < _knoten.Count; n++)
                {
                    if (FahrGrad(n) == 0 || _autobahnKnoten.Contains(n)) continue;
                    var q = _knoten[n].P;
                    float d = Vector2.Distance(XZ(vor), XZ(q));
                    if (d < 8f || d > RampeWeit || Mathf.Abs(q.y - vor.y) > d * AutobahnSteigung) continue;
                    if (Vector3.Dot(Waagrecht(q - vor), dir) < 0.25f) continue;   // nicht zurueck ueber die Autobahn
                    kand.Add((d - (EndKante(n) >= 0 ? 40f : 0f), n));             // freie Enden zuerst
                }
                kand.Sort((x, y) => x.k.CompareTo(y.k));
                if (ziel < 0)
                    foreach (var (_, n) in kand)
                    {
                        if (Kreuzt(vor, _knoten[n].P, -1, n)) continue;   // Haeuser im Weg verdraengt die Rampe spaeter wie jede Strasse
                        ziel = n; break;
                    }
                if (ziel < 0) { Befund.Add($"A offen {p.x:F0} {p.z:F0} {p.y:F1}"); continue; }

                int a0 = KnotenBei(p), prev = KnotenBei(vor);
                _autobahnKnoten.Add(a0);
                NeueKante(a0, prev, art);
                var zp = _knoten[ziel].P;
                int schritte = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(XZ(vor), XZ(zp)) / 24f));
                for (int i = 1; i < schritte; i++) { int ni = KnotenBei(Vector3.Lerp(vor, zp, (float)i / schritte)); NeueKante(prev, ni, art); prev = ni; }
                NeueKante(prev, ziel, art);
                AutobahnAngebunden++;
            }
        }

        // ----------------------------------------------------------------------
        // Kurven: an jedem Knick einer Kette ein Bogen statt einer spitzen Gehrung
        // (Radius 1,5 x halbe Breite, mindestens 8 m, so weit die Stuecke reichen)
        // ----------------------------------------------------------------------

        static List<Vector3> Abrunden(List<Vector3> pts, Art art)
        {
            if (pts.Count < 3) return pts;
            float r = Mathf.Max(8f, art.HalbAussen * 1.5f);
            var o = new List<Vector3> { pts[0] };
            for (int i = 1; i + 1 < pts.Count; i++)
            {
                Vector3 a = pts[i - 1], b = pts[i], c = pts[i + 1];
                var d1 = Waagrecht(b - a); var d2 = Waagrecht(c - b);
                float w = Vector3.Angle(d1, d2);
                float l1 = Vector2.Distance(XZ(a), XZ(b)), l2 = Vector2.Distance(XZ(b), XZ(c));
                if (w < 12f || w > 150f || l1 < 1f || l2 < 1f) { o.Add(b); continue; }
                float t = Mathf.Min(r * Mathf.Tan(w * 0.5f * Mathf.Deg2Rad), 0.45f * l1, 0.45f * l2);   // Tangentenlaenge
                var p0 = b - d1 * t; p0.y = Mathf.Lerp(b.y, a.y, t / l1);
                var p1 = b + d2 * t; p1.y = Mathf.Lerp(b.y, c.y, t / l2);
                int n = Mathf.Clamp(Mathf.CeilToInt(w / 8f), 2, 14);
                for (int j = 0; j <= n; j++)
                {
                    float u = (float)j / n;
                    var q = (1f - u) * (1f - u) * p0 + 2f * (1f - u) * u * b + u * u * p1;   // Bezier ~ Kreisbogen
                    q.y = Mathf.Lerp(p0.y, p1.y, u);
                    o.Add(q);
                }
            }
            o.Add(pts[pts.Count - 1]);
            return o;
        }

        // ----------------------------------------------------------------------
        // Wendeplatz: neues Teil fuer jedes freie Fahrstrassen-Ende. Runde
        // Wendeflaeche im Belag der Strasse, Bordstein und Gehweg-Ring aus ihrem
        // Querschnitt, Seitenwand bis ins Gelaende (wie Bences 05_rua_sackgasse,
        // aber passend zu jeder Breite).
        // ----------------------------------------------------------------------

        readonly List<(Vector3 c, float ra, float aussen, Vector3 t, Art a, float g)> _wende = new List<(Vector3, float, float, Vector3, Art, float)>();
        public int Wendeplaetze => _wende.Count;
        readonly List<(Vector3 e, Vector3 t, Vector3 r, Art a)> _sperren = new List<(Vector3, Vector3, Vector3, Art)>();
        public int Endsperren => _sperren.Count;

        void WendeplaetzeSuchen()
        {
            foreach (var k in _ketten)
            {
                if (k.Art.Fuss || k.Art.Name == "cal" || k.Bahn == null || k.Bahn.L < 4f) continue;
                foreach (bool anfang in new[] { true, false })
                {
                    int n = anfang ? k.K[0] : k.K[k.K.Count - 1];
                    if (EndKante(n) < 0 || _autobahnKnoten.Contains(n)) continue;
                    k.Bahn.Stelle(anfang ? 0f : k.Bahn.L, out var e, out _, out var t);
                    if (anfang) t = -t;
                    t = Waagrecht(t);
                    var a = k.Art;
                    float hk = a.HalbKern, ra = Mathf.Max(6.5f, hk * 1.9f), ring = Mathf.Max(0f, a.HalbAussen - hk);
                    var c = e + t * (0.9f * Mathf.Sqrt(ra * ra - hk * hk));
                    bool frei = true;
                    for (int i = 0; i < 12 && frei; i++)
                    {
                        float w = i * Mathf.PI / 6f;
                        if (InHaus(c + new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w)) * (ra + ring * 0.5f))) frei = false;
                    }
                    if (!frei || InHaus(c)) { _sperren.Add((e, t, Vector3.Cross(Vector3.up, t), a)); continue; }   // Strasse endet an einem Haus: Endsperre
                    for (int i = 0; i < 8 && frei; i++)
                    {
                        float w = i * Mathf.PI / 4f; var q = c + new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w)) * (ra + ring);
                        if (Mathf.Abs(_g.Hoehe(q.x, q.z) - e.y) > 2.5f) frei = false;   // hoch ueber dem Hang: kein Platz auf einer Saeule
                    }
                    if (!frei) { _sperren.Add((e, t, Vector3.Cross(Vector3.up, t), a)); continue; }
                    // Steigung der Strasse am Ende: der Platz setzt sie fort, sonst laege er ueber oder unter dem letzten Stueck
                    k.Bahn.Stelle(anfang ? Mathf.Min(6f, k.Bahn.L) : Mathf.Max(0f, k.Bahn.L - 6f), out var hinten, out _, out _);
                    float g = Mathf.Clamp((e.y - hinten.y) / Mathf.Max(0.5f, Vector2.Distance(XZ(e), XZ(hinten))), -RampeSteigung, RampeSteigung);
                    c.y = e.y + g * Vector2.Distance(XZ(e), XZ(c));
                    _wende.Add((c, ra, ra + ring, t, a, g));
                }
            }
        }

        /// <summary>Neues Teil Endsperre: Bordstein quer ueber die Fahrbahn am Ende, dahinter Poller alle 1,5 m (schwarz, weisser Kopf).</summary>
        void EndsperreBauen((Vector3 e, Vector3 t, Vector3 r, Art a) s)
        {
            var b = KachelBei(s.e).Belag;
            var rot = Quaternion.LookRotation(s.t, Vector3.up);
            float hk = s.a.HalbKern;
            b.Kasten(M("curb"), s.e - s.t * 0.15f + Vector3.up * (s.a.KernY + 0.085f), new Vector3(2f * hk + 0.4f, 0.17f, 0.3f), rot);
            for (float x = -hk + 0.5f; x <= hk - 0.5f + 0.01f; x += 1.5f)
            {
                var p = s.e - s.t * 0.6f + s.r * x + Vector3.up * s.a.KernY;
                b.Kasten(M("frame_black"), p + Vector3.up * 0.4f, new Vector3(0.18f, 0.8f, 0.18f), rot);
                b.Kasten(M("paint_white"), p + Vector3.up * 0.86f, new Vector3(0.2f, 0.12f, 0.2f), rot);
            }
        }

        void WendeplatzBauen((Vector3 c, float ra, float aussen, Vector3 t, Art a, float g) w)
        {
            var e = KachelBei(w.c).Belag;
            var a = w.a;
            const int N = 28;
            bool gehweg = a.EckeMat != null && w.aussen > w.ra + 0.3f;
            float yK = a.KernY - 0.004f, yB = 0.17f, yG = gehweg ? a.EckeY : a.KernY;
            Vector3 P(float r, float y, int i)
            {
                float wi = i * 2f * Mathf.PI / N; var o = new Vector3(Mathf.Cos(wi) * r, 0f, Mathf.Sin(wi) * r);
                return w.c + o + Vector3.up * (y + w.g * Vector3.Dot(o, w.t));   // geneigt wie die Strasse
            }
            for (int i = 0; i < N; i++)
            {
                int j = i + 1;
                var mitte = w.c + Vector3.up * yK;
                e.Flaeche(M(a.KernMat), mitte, P(w.ra, yK, i), P(w.ra, yK, j), mitte, Vector3.up);
                if (gehweg)
                {
                    e.Flaeche(M("curb"), P(w.ra, yK, i), P(w.ra, yB, i), P(w.ra, yB, j), P(w.ra, yK, j), w.c - P(w.ra, 0f, i));   // Bordsteinkante nach innen
                    e.Flaeche(M("curb"), P(w.ra, yB, i), P(w.ra + 0.22f, yB, i), P(w.ra + 0.22f, yB, j), P(w.ra, yB, j), Vector3.up);
                    e.Flaeche(M(a.EckeMat), P(w.ra + 0.22f, yG, i), P(w.aussen, yG, i), P(w.aussen, yG, j), P(w.ra + 0.22f, yG, j), Vector3.up);
                }
                else e.Flaeche(M(a.KernMat), P(w.ra, yK, i), P(w.aussen, yK, i), P(w.aussen, yK, j), P(w.ra, yK, j), Vector3.up);
                // Seitenwand aussen bis ins Gelaende
                Vector3 o0 = P(w.aussen, yG, i), o1 = P(w.aussen, yG, j);
                e.Flaeche(M(a.SchuerzeMat), o0, o1, new Vector3(o1.x, Unten(o1, w.c.y, Schuerze), o1.z), new Vector3(o0.x, Unten(o0, w.c.y, Schuerze), o0.z), P(w.aussen, 0f, i) - w.c);
            }
        }

        /// <summary>Pruefliste nach dem Netzbau: freie Enden (E), Knicke ohne Kreuzung (K), steile Stuecke (G). Eine Zeile je Stelle.</summary>
        public readonly List<string> Befund = new List<string>();

        void Befunden()
        {
            for (int n = 0; n < _knoten.Count; n++)
            {
                int en = EndKante(n);
                if (en >= 0) Befund.Add($"E {_kanten[en].Art.Name} {_knoten[n].P.x:F0} {_knoten[n].P.z:F0} {_knoten[n].P.y:F1}");
            }
            foreach (var k in _ketten)
            {
                if (k.Art.Fuss) continue;
                for (int i = 0; i + 1 < k.K.Count; i++)
                {
                    Vector3 a = _knoten[k.K[i]].P, b = _knoten[k.K[i + 1]].P;
                    float l = Vector2.Distance(XZ(a), XZ(b));
                    if (l > 0.5f && Mathf.Abs(b.y - a.y) / l > 0.16f) Befund.Add($"G {k.Art.Name} {a.x:F0} {a.z:F0} {(b.y - a.y) / l * 100f:F0}%");
                    if (i == 0) continue;
                    var c = _knoten[k.K[i - 1]].P;
                    float w = Vector3.Angle(Waagrecht(a - c), Waagrecht(b - a));
                    if (w > 35f) Befund.Add($"K {k.Art.Name} {a.x:F0} {a.z:F0} {w:F0}");
                }
            }
        }

        // ----------------------------------------------------------------------
        // Kreuzungen wiederherstellen. Der Plan teilt die Stadt in Bloecke und
        // behaelt eine Fahrstrasse nur, wo neben ihr ein Block liegt: an jeder
        // Kreuzung endet die Seitenstrasse darum vor der anderen, und an einer
        // Kreuzung mit vier Armen ist auch die durchgehende Strasse unterbrochen.
        // ----------------------------------------------------------------------

        public int LueckenZu { get; private set; }
        public int EndenVerbunden { get; private set; }
        public int Anschluesse { get; private set; }

        int FahrGrad(int n)
        {
            int g = 0;
            foreach (var ei in _knoten[n].Kanten) if (!_kanten[ei].Art.Fuss) g++;
            return g;
        }

        /// <summary>Einzige Fahrkante an einem Fahrstrassen-Ende, sonst -1.</summary>
        int EndKante(int n)
        {
            if (_autobahnKnoten.Contains(n)) return -1;   // Anschluss an die Autobahn: dort geht es weiter
            int k = -1;
            foreach (var ei in _knoten[n].Kanten)
                if (!_kanten[ei].Art.Fuss) { if (k >= 0) return -1; k = ei; }
            return k;
        }

        Vector3 Hinaus(int n, int ei)
        {
            var e = _kanten[ei];
            return Waagrecht(_knoten[n].P - _knoten[e.A == n ? e.B : e.A].P);
        }

        static bool Schneiden2D(Vector3 a, Vector3 b, Vector3 c, Vector3 d, out float t, out float s)
        {
            float rx = b.x - a.x, rz = b.z - a.z, sx = d.x - c.x, sz = d.z - c.z;
            float n = rx * sz - rz * sx;
            t = s = 0f;
            if (Mathf.Abs(n) < 1e-6f) return false;
            float qx = c.x - a.x, qz = c.z - a.z;
            t = (qx * sz - qz * sx) / n;
            s = (qx * rz - qz * rx) / n;
            return true;
        }

        int NeueKante(int a, int b, Art art)
        {
            if (a == b) return -1;
            foreach (var ei in _knoten[a].Kanten)
            {
                var e = _kanten[ei];
                if ((e.A == b || e.B == b) && e.Art == art) return -1;
            }
            int k = _kanten.Count;
            _kanten.Add(new Kante { A = a, B = b, Art = art });
            _knoten[a].Kanten.Add(k);
            _knoten[b].Kanten.Add(k);
            Kilometer += Vector2.Distance(new Vector2(_knoten[a].P.x, _knoten[a].P.z), new Vector2(_knoten[b].P.x, _knoten[b].P.z)) / 1000f;
            return k;
        }

        /// <summary>Teilt eine Kante bei s (0..1). Liegt ein Ende naeher als 2 m, wird es genommen.</summary>
        int Teilen(int ei, float s)
        {
            var e = _kanten[ei];
            Vector3 a = _knoten[e.A].P, b = _knoten[e.B].P;
            var x = Vector3.Lerp(a, b, s);
            float l = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            if (s * l < 2f) return e.A;
            if ((1f - s) * l < 2f) return e.B;
            int m = KnotenBei(x);
            if (m == e.A || m == e.B) return m;
            int altB = e.B;
            _knoten[altB].Kanten.Remove(ei);
            e.B = m;
            _knoten[m].Kanten.Add(ei);
            int k = _kanten.Count;
            _kanten.Add(new Kante { A = m, B = altB, Art = e.Art });
            _knoten[m].Kanten.Add(k);
            _knoten[altB].Kanten.Add(k);
            return m;
        }

        /// <summary>Kreuzt die Strecke a-b eine Fahrkante (ausser <paramref name="ausser"/>), die an keinem der Knoten na, nb haengt?</summary>
        bool Kreuzt(Vector3 a, Vector3 b, int na, int nb, int ausser = -1)
        {
            for (int ei = 0; ei < _kanten.Count; ei++)
            {
                var e = _kanten[ei];
                if (ei == ausser || e.Art.Fuss || e.Benutzt || e.A == na || e.B == na || e.A == nb || e.B == nb) continue;
                if (Schneiden2D(a, b, _knoten[e.A].P, _knoten[e.B].P, out float t, out float s) && t > 0f && t < 1f && s > -0.05f && s < 1.05f) return true;
            }
            return false;
        }

        bool KreuztFahrkante(int na, int nb) => Kreuzt(_knoten[na].P, _knoten[nb].P, na, nb);

        /// <summary>Haengt alle Kanten von <paramref name="von"/> an <paramref name="nach"/> um.</summary>
        void Verschmelzen(int von, int nach)
        {
            foreach (var ei in _knoten[von].Kanten.ToArray())
            {
                var e = _kanten[ei];
                if (e.A == von) e.A = nach;
                if (e.B == von) e.B = nach;
                if (e.A == e.B)
                {
                    // war die Kante zwischen beiden: faellt weg
                    _knoten[nach].Kanten.Remove(ei);
                    e.Benutzt = true;
                    continue;
                }
                if (!_knoten[nach].Kanten.Contains(ei)) _knoten[nach].Kanten.Add(ei);
            }
            _knoten[von].Kanten.Clear();
        }

        /// <summary>Verbindet zwei Knoten. Liegen sie naeher als 1.5 m, werden sie eins (sonst entstuende ein Stummel ohne Richtung).</summary>
        bool Verbinden(int n, int m, Art art)
        {
            if (n == m) return false;
            Vector3 a = _knoten[n].P, b = _knoten[m].P;
            if (Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) < 1.5f) { Verschmelzen(n, m); return true; }
            return NeueKante(n, m, art) >= 0;
        }

        public int EckenZu { get; private set; }
        public int Beruehrt { get; private set; }

        static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);

        static float Projektion(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = XZ(b) - XZ(a);
            return Mathf.Clamp01(Vector2.Dot(XZ(p) - XZ(a), ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
        }

        static float AbstandXZ(Vector3 p, Vector3 a, Vector3 b) => Vector2.Distance(XZ(p), Vector2.Lerp(XZ(a), XZ(b), Projektion(p, a, b)));

        /// <summary>Knoten, die ueber Fahrkanten hoechstens <paramref name="max"/> Meter Weg von n entfernt sind.</summary>
        HashSet<int> Nachbarschaft(int n, float max)
        {
            var dist = new Dictionary<int, float> { [n] = 0f };
            var offen = new List<int> { n };
            var fertig = new HashSet<int>();
            while (offen.Count > 0)
            {
                int bi = 0;
                for (int i = 1; i < offen.Count; i++) if (dist[offen[i]] < dist[offen[bi]]) bi = i;
                int u = offen[bi];
                offen.RemoveAt(bi);
                if (!fertig.Add(u)) continue;
                foreach (int ei in _knoten[u].Kanten)
                {
                    var e = _kanten[ei];
                    if (e.Art.Fuss || e.A == e.B) continue;
                    int v = e.A == u ? e.B : e.A;
                    float d = dist[u] + Vector2.Distance(XZ(_knoten[u].P), XZ(_knoten[v].P));
                    if (d > max || (dist.TryGetValue(v, out float alt) && alt <= d)) continue;
                    dist[v] = d;
                    offen.Add(v);
                }
            }
            return fertig;
        }

        /// <summary>
        /// Wie tief ragt der Belag am Knoten n (der Knoten, die Ecken eines Endes, die
        /// Spitzen einer Gehrung) in eine Fahrbahn, mit der er auf 25 m Weg nicht
        /// verbunden ist? Liefert dazu diese Kante und die Stelle, die dem Knoten am naechsten liegt.
        /// </summary>
        float Ueberlappung(int n, out int beste, out float bs)
        {
            beste = -1; bs = 0f;
            var arme = new List<int>();
            float hw = 0f;
            foreach (int ei in _knoten[n].Kanten)
            {
                var e = _kanten[ei];
                if (e.Art.Fuss || e.A == e.B) continue;
                if (e.Art.Name == "cal") return 0f;
                arme.Add(ei);
                hw = Mathf.Max(hw, e.Art.HalbAussen);
            }
            if (arme.Count == 0) return 0f;
            var p = _knoten[n].P;
            var punkte = new List<Vector3> { p };
            var u1 = Hinaus(n, arme[0]);
            var r1 = new Vector3(u1.z, 0f, -u1.x);
            if (arme.Count == 1) { punkte.Add(p + r1 * hw); punkte.Add(p - r1 * hw); }
            else if (arme.Count == 2)
            {
                var u2 = -Hinaus(n, arme[1]);
                var r2 = new Vector3(u2.z, 0f, -u2.x);
                var m = r1 + r2;
                if (m.sqrMagnitude > 1e-6f)
                {
                    m.Normalize();
                    float c = Mathf.Max(Vector3.Dot(m, r2), 0.4f);   // wie Bahn.Rechnen
                    punkte.Add(p + m / c * hw); punkte.Add(p - m / c * hw);
                }
            }
            HashSet<int> nah = null;
            float tief = 0.5f, reichweite = hw * 2.5f + 1f;
            for (int ei = 0; ei < _kanten.Count; ei++)
            {
                var e = _kanten[ei];
                if (e.Art.Fuss || e.A == e.B || e.A == n || e.B == n || e.Art.Name == "cal") continue;
                Vector3 a = _knoten[e.A].P, b = _knoten[e.B].P;
                if (AbstandXZ(p, a, b) > reichweite + e.Art.HalbAussen) continue;
                foreach (var q in punkte)
                {
                    float d = e.Art.HalbAussen - AbstandXZ(q, a, b);
                    if (d <= tief) continue;
                    if (nah == null) nah = Nachbarschaft(n, 25f);
                    if (nah.Contains(e.A) || nah.Contains(e.B)) break;
                    tief = d; beste = ei;
                }
            }
            if (beste < 0) return 0f;
            var eb = _kanten[beste];
            bs = Projektion(p, _knoten[eb.A].P, _knoten[eb.B].P);
            return tief;
        }

        Dictionary<long, List<int>> _hausFelder;

        static long Feld(float x, float z) => ((long)Mathf.FloorToInt(x / 32f) << 32) ^ (uint)Mathf.FloorToInt(z / 32f);

        /// <summary>Liegt p in der Grundflaeche eines Plan-Hauses?</summary>
        bool InHaus(Vector3 p)
        {
            if (_hausFelder == null)
            {
                _hausFelder = new Dictionary<long, List<int>>();
                for (int i = 0; i < _plan.Haeuser.Length; i++)
                {
                    long k = Feld(_plan.Haeuser[i].X, _plan.Haeuser[i].Z);
                    if (!_hausFelder.TryGetValue(k, out var l)) _hausFelder[k] = l = new List<int>();
                    l.Add(i);
                }
            }
            int fx = Mathf.FloorToInt(p.x / 32f), fz = Mathf.FloorToInt(p.z / 32f);
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (!_hausFelder.TryGetValue(((long)(fx + dx) << 32) ^ (uint)(fz + dz), out var l)) continue;
                foreach (int i in l)
                {
                    var h = _plan.Haeuser[i];
                    var lokal = Quaternion.Inverse(Quaternion.Euler(0f, h.Yaw, 0f)) * new Vector3(p.x - h.X, 0f, p.z - h.Z);
                    if (Mathf.Abs(lokal.x) <= h.Breite * 0.5f && Mathf.Abs(lokal.z) <= h.Tiefe * 0.5f) return true;
                }
            }
            return false;
        }

        /// <summary>Faehrt ein Belag der halben Breite hw von a nach b durch ein Haus?</summary>
        bool DurchHaus(Vector3 a, Vector3 b, float hw)
        {
            var d = Waagrecht(b - a);
            var r = new Vector3(d.z, 0f, -d.x);
            float l = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            int n = Mathf.Max(1, Mathf.CeilToInt(l / 0.75f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                for (int q = -2; q <= 2; q++)
                    if (InHaus(p + r * (hw * q * 0.35f))) return true;   // Fahrbahn bis 70 %, der Gehweg darf ein Haus streifen
            }
            return false;
        }

        void LueckenSchliessen()
        {
            // 1. Unterbrochene Strassen: zwei Enden, die einander gegenueber liegen
            var enden = new List<int>();
            for (int n = 0; n < _knoten.Count; n++) if (EndKante(n) >= 0) enden.Add(n);
            var paare = new List<(float l, int a, int b)>();
            for (int i = 0; i < enden.Count; i++)
            for (int j = i + 1; j < enden.Count; j++)
            {
                int na = enden[i], nb = enden[j];
                Vector3 pa = _knoten[na].P, pb = _knoten[nb].P;
                var d = new Vector3(pb.x - pa.x, 0f, pb.z - pa.z);
                float l = d.magnitude;
                if (l > 30f) continue;
                if (l >= 1.5f)
                {
                    d /= l;
                    if (Vector3.Dot(Hinaus(na, EndKante(na)), d) < 0.97f || Vector3.Dot(Hinaus(nb, EndKante(nb)), -d) < 0.97f) continue;
                }
                paare.Add((l, na, nb));
            }
            paare.Sort((x, y) => x.l.CompareTo(y.l));
            foreach (var (l, na, nb) in paare)
            {
                int ea = EndKante(na), eb = EndKante(nb);
                if (ea < 0 || eb < 0 || KreuztFahrkante(na, nb)) continue;
                Art aa = _kanten[ea].Art, ab = _kanten[eb].Art;
                var breit = ab.HalbAussen > aa.HalbAussen ? ab : aa;
                if (DurchHaus(_knoten[na].P, _knoten[nb].P, breit.HalbAussen)) continue;
                if (Verbinden(na, nb, breit)) LueckenZu++;
            }

            // 2. Seitenstrassen bis zur naechsten Fahrstrasse verlaengern
            for (int n = 0; n < _knoten.Count; n++)
            {
                int en = EndKante(n);
                if (en < 0) continue;
                var p = _knoten[n].P;
                var u = Hinaus(n, en);
                var art = _kanten[en].Art;
                int beste = -1; float bt = float.MaxValue, bs = 0f;
                for (int ei = 0; ei < _kanten.Count; ei++)
                {
                    var e = _kanten[ei];
                    if (e.Art.Fuss || e.Benutzt || e.A == n || e.B == n) continue;
                    Vector3 a = _knoten[e.A].P, b = _knoten[e.B].P;
                    if (!Schneiden2D(p, p + u, a, b, out float t, out float s)) continue;
                    if (s < -0.02f || s > 1.02f) continue;
                    var ed = Waagrecht(b - a);
                    if (Mathf.Abs(u.x * ed.z - u.z * ed.x) < 0.57f) continue;   // flacher als 35 Grad: gaebe einen spitzen Keil
                    // nur nach vorn, sonst gaebe es eine Haarnadel; vor der Strandstrasse laesst der Plan
                    // einen Streifen frei, darum reichen die Seitenstrassen dort weiter
                    if (t < -0.5f || t > e.Art.HalbAussen + (e.Art.Name == "cal" ? 20f : 8f)) continue;
                    if (Mathf.Abs(t) < Mathf.Abs(bt)) { bt = t; bs = s; beste = ei; }
                }
                if (beste < 0) continue;
                {
                    var eb = _kanten[beste];
                    var ziel = Vector3.Lerp(_knoten[eb.A].P, _knoten[eb.B].P, Mathf.Clamp01(bs));
                    if (DurchHaus(p, ziel, art.HalbAussen)) continue;   // die Strasse endet wirklich an einem Haus
                }
                int m = Teilen(beste, Mathf.Clamp01(bs));
                if (Verbinden(n, m, art)) Anschluesse++;
            }

            // 2b. Was dann noch frei endet: bis 30 m schraeg voraus an die naechste Fahrbahn (nicht steiler als eine Rampe)
            for (int n = 0; n < _knoten.Count; n++)
            {
                int en = EndKante(n);
                if (en < 0) continue;
                var p = _knoten[n].P;
                var u = Hinaus(n, en);
                var art = _kanten[en].Art;
                int beste = -1; float bd = 30f, bs = 0f;
                for (int ei = 0; ei < _kanten.Count; ei++)
                {
                    var e = _kanten[ei];
                    if (e.Art.Fuss || e.Benutzt || e.A == e.B || e.A == n || e.B == n || e.Art.Name == "cal") continue;
                    Vector3 a = _knoten[e.A].P, b = _knoten[e.B].P;
                    float s = Projektion(p, a, b);
                    var x = Vector3.Lerp(a, b, s);
                    float d = Vector2.Distance(XZ(p), XZ(x));
                    if (d < 1.5f || d >= bd || Vector3.Dot(Waagrecht(x - p), u) < 0.5f || Mathf.Abs(x.y - p.y) > d * RampeSteigung) continue;
                    bd = d; bs = s; beste = ei;
                }
                if (beste < 0) continue;
                var eb = _kanten[beste];
                var ziel = Vector3.Lerp(_knoten[eb.A].P, _knoten[eb.B].P, bs);
                if (Kreuzt(p, ziel, n, -1, beste) || DurchHaus(p, ziel, art.HalbAussen)) continue;
                int m = Teilen(beste, bs);
                if (m != n && Verbinden(n, m, art)) EndenVerbunden++;
            }

            // 3. Ecken und Versatz: zwei Enden nah beieinander, die nicht genau fluchten
            var rest = new List<int>();
            for (int n = 0; n < _knoten.Count; n++) if (EndKante(n) >= 0) rest.Add(n);
            var kand = new List<(float l, int a, int b, bool ecke, Vector3 x)>();
            for (int i = 0; i < rest.Count; i++)
            for (int j = i + 1; j < rest.Count; j++)
            {
                int na = rest[i], nb = rest[j];
                Vector3 pa = _knoten[na].P, pb = _knoten[nb].P;
                var d = new Vector3(pb.x - pa.x, 0f, pb.z - pa.z);
                float l = d.magnitude;
                if (l > 16f) continue;
                if (l < 1.5f) { kand.Add((l, na, nb, false, default)); continue; }
                d /= l;
                var ua = Hinaus(na, EndKante(na));
                var ub = Hinaus(nb, EndKante(nb));
                if (Vector3.Dot(ua, d) >= 0.6f && Vector3.Dot(ub, -d) >= 0.6f) { kand.Add((l, na, nb, false, default)); continue; }
                if (Mathf.Abs(ua.x * ub.z - ua.z * ub.x) < 0.5f) continue;
                if (!Schneiden2D(pa, pa + ua, pb, pb + ub, out float t, out float s)) continue;
                if (t < 0.5f || s < 0.5f || t > 16f || s > 16f) continue;
                var x = pa + ua * t;
                x.y = (pa.y + pb.y) * 0.5f;
                kand.Add((t + s, na, nb, true, x));
            }
            kand.Sort((p, q) => p.l.CompareTo(q.l));
            foreach (var (l, na, nb, ecke, x) in kand)
            {
                int ea = EndKante(na), eb = EndKante(nb);
                if (ea < 0 || eb < 0) continue;
                Art aa = _kanten[ea].Art, ab = _kanten[eb].Art;
                Vector3 pa = _knoten[na].P, pb = _knoten[nb].P;
                if (!ecke)
                {
                    var breit = ab.HalbAussen > aa.HalbAussen ? ab : aa;
                    if (Kreuzt(pa, pb, na, nb) || DurchHaus(pa, pb, breit.HalbAussen)) continue;
                    if (Verbinden(na, nb, breit)) EckenZu++;
                }
                else
                {
                    if (Kreuzt(pa, x, na, -1) || Kreuzt(x, pb, nb, -1)) continue;
                    if (DurchHaus(pa, x, aa.HalbAussen) || DurchHaus(x, pb, ab.HalbAussen)) continue;
                    int m = KnotenBei(x);
                    if (m == na || m == nb) continue;
                    if (Verbinden(na, m, aa) | Verbinden(nb, m, ab)) EckenZu++;
                }
            }

            // 4. Was dann noch in eine fremde Fahrbahn ragt (ein Ende, die Spitze eines Knicks),
            //    kommt auf deren Mittellinie: eine Kreuzung statt zweier Belaege uebereinander
            var ragt = new List<(float tief, int n)>();
            for (int n = 0; n < _knoten.Count; n++)
            {
                float t = Ueberlappung(n, out _, out _);
                if (t > 0f) ragt.Add((t, n));
            }
            ragt.Sort((p, q) => q.tief.CompareTo(p.tief));
            foreach (var (_, n) in ragt)
            {
                if (Ueberlappung(n, out int ei, out float s) <= 0f) continue;
                var e = _kanten[ei];
                var p = _knoten[n].P;
                var ziel = Vector3.Lerp(_knoten[e.A].P, _knoten[e.B].P, s);
                if (Vector2.Distance(XZ(p), XZ(ziel)) > 12f || Mathf.Abs(p.y - ziel.y) > 1.5f) continue;
                bool frei = true;
                var nachbarn = new HashSet<int>();
                foreach (int ej in _knoten[n].Kanten)
                {
                    var f = _kanten[ej];
                    if (f.A == f.B) continue;
                    int o = f.A == n ? f.B : f.A;
                    nachbarn.Add(o);
                    if (f.Art.Fuss) continue;
                    if (f.Art.HalbAussen > e.Art.HalbAussen + 0.5f) { frei = false; break; }   // keine grosse Strasse auf eine kleine biegen
                    var po = _knoten[o].P;
                    if (DurchHaus(po, ziel, f.Art.HalbAussen) || Kreuzt(po, ziel, o, n, ei)) { frei = false; break; }
                }
                if (!frei) continue;
                int m = Teilen(ei, s);
                if (m == n || nachbarn.Contains(m)) continue;
                bool doppelt = false;
                foreach (int ej in _knoten[m].Kanten) { var f = _kanten[ej]; if (nachbarn.Contains(f.A == m ? f.B : f.A)) doppelt = true; }
                if (doppelt) continue;
                Verschmelzen(n, m);
                Beruehrt++;
            }

            // 5. Kurze Fahrstrassen-Stuecke ganz ohne Anschluss (Reste der Block-Teilung) fallen weg
            var gesehen = new bool[_knoten.Count];
            for (int n = 0; n < _knoten.Count; n++)
            {
                if (gesehen[n] || EndKante(n) < 0) continue;
                var stueck = new List<int> { n };
                var teile = new List<int>();
                int u = n, ei = EndKante(n);
                float lang = 0f;
                bool insel = true;
                while (true)
                {
                    var e = _kanten[ei];
                    teile.Add(ei);
                    int v = e.A == u ? e.B : e.A;
                    lang += Vector2.Distance(XZ(_knoten[u].P), XZ(_knoten[v].P));
                    stueck.Add(v);
                    int fahr = 0, weiter = -1;
                    foreach (int ej in _knoten[v].Kanten)
                    {
                        var f = _kanten[ej];
                        if (f.Art.Fuss || f.A == f.B) continue;
                        fahr++;
                        if (ej != ei) weiter = ej;
                    }
                    if (fahr == 1) break;                         // das andere Ende
                    if (fahr > 2 || lang >= 40f) { insel = false; break; }
                    u = v; ei = weiter;
                }
                foreach (int k in stueck) gesehen[k] = true;
                if (!insel || lang >= 40f) continue;
                bool fuss = false;
                foreach (int k in stueck)
                    foreach (int ej in _knoten[k].Kanten)
                        if (_kanten[ej].Art.Fuss && _kanten[ej].A != _kanten[ej].B) fuss = true;
                if (fuss) continue;
                foreach (int ej in teile)
                {
                    var e = _kanten[ej];
                    _knoten[e.A].Kanten.Remove(ej);
                    _knoten[e.B].Kanten.Remove(ej);
                    Kilometer -= Vector2.Distance(XZ(_knoten[e.A].P), XZ(_knoten[e.B].P)) / 1000f;
                    e.B = e.A;
                    e.Benutzt = true;
                }
                Inseln++;
            }
        }

        public int Inseln { get; private set; }

        void KettenBauen(bool fuss)
        {
            bool Gehoert(Kante e) => e.Art.Fuss == fuss;
            bool Halt(int n)
            {
                int g = 0; Art erste = null; bool anders = false, fahr = false;
                foreach (var ei in _knoten[n].Kanten)
                {
                    var e = _kanten[ei];
                    if (!e.Art.Fuss) fahr = true;
                    if (!Gehoert(e)) continue;
                    g++;
                    if (erste == null) erste = e.Art; else if (e.Art != erste) anders = true;
                }
                if (g != 2 || anders) return true;
                return fuss && fahr;
            }

            for (int n = 0; n < _knoten.Count; n++)
            {
                if (!Halt(n)) continue;
                foreach (var ei in _knoten[n].Kanten.ToArray())
                {
                    var e = _kanten[ei];
                    if (e.Benutzt || !Gehoert(e)) continue;
                    Laufen(n, ei, Halt, Gehoert);
                }
            }
            for (int ei = 0; ei < _kanten.Count; ei++)
            {
                var e = _kanten[ei];
                if (e.Benutzt || !Gehoert(e)) continue;
                Laufen(e.A, ei, Halt, Gehoert);   // Ring ohne Haltepunkt
            }
        }

        void Laufen(int start, int ei, Func<int, bool> halt, Func<Kante, bool> gehoert)
        {
            var k = new Kette { Art = _kanten[ei].Art, Nr = _ketten.Count };
            k.K.Add(start);
            int n = start;
            while (true)
            {
                var e = _kanten[ei];
                e.Benutzt = true;
                n = e.A == n ? e.B : e.A;
                k.K.Add(n);
                if (n == start || halt(n)) break;
                int weiter = -1;
                foreach (var ej in _knoten[n].Kanten)
                {
                    var f = _kanten[ej];
                    if (!f.Benutzt && gehoert(f) && f.Art == k.Art) { weiter = ej; break; }
                }
                if (weiter < 0) break;
                ei = weiter;
            }
            _ketten.Add(k);
        }

        static Vector3 Waagrecht(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.forward; }

        /// <summary>Der Querschnitt der Avenida Atlantica hat den Strand links: Kette so drehen, dass das Meer links liegt.</summary>
        void StrandLinks(Kette k)
        {
            float wert = 0f;
            for (int i = 0; i + 1 < k.K.Count; i++)
            {
                Vector3 a = _knoten[k.K[i]].P, b = _knoten[k.K[i + 1]].P;
                var d = Waagrecht(b - a);
                var r = new Vector3(d.z, 0f, -d.x);
                var m = (a + b) * 0.5f;
                foreach (float w in new[] { 40f, 80f, 140f })
                {
                    Vector3 l = m - r * w, q = m + r * w;
                    wert += (_g.IstMeer(l.x, l.z) ? 1f : 0f) - (_g.IstMeer(q.x, q.z) ? 1f : 0f);
                    wert += Mathf.Clamp(_g.Hoehe(q.x, q.z) - _g.Hoehe(l.x, l.z), -5f, 5f) * 0.05f;
                }
            }
            if (wert < 0f) k.K.Reverse();
        }

        void ArmeEintragen(Kette k)
        {
            int a = k.K[0], b = k.K[k.K.Count - 1];
            if (a == b && k.K.Count > 2 && !IstHalt(a)) return;   // geschlossener Ring
            Eintragen(a, new Arm { K = k, AmAnfang = true, U = Richtung(k, true) });
            Eintragen(b, new Arm { K = k, AmAnfang = false, U = Richtung(k, false) });
        }

        /// <summary>Richtung eines Arms vom Knoten weg, gemessen am ersten Punkt mindestens 4 m entfernt:
        /// angeschlossene Seitenstrassen beginnen oft mit einem 1-m-Verbindungsstueck in beliebiger Richtung,
        /// das sonst wie ein spitzer Winkel aussieht und die Kreuzung auf 40 m aufblaeht.</summary>
        Vector3 Richtung(Kette k, bool amAnfang)
        {
            int n = k.K.Count;
            var p0 = _knoten[k.K[amAnfang ? 0 : n - 1]].P;
            for (int q = 1; q < n; q++)
            {
                var pq = _knoten[k.K[amAnfang ? q : n - 1 - q]].P;
                if (q == n - 1 || new Vector2(pq.x - p0.x, pq.z - p0.z).magnitude >= 4f) return Waagrecht(pq - p0);
            }
            return Vector3.forward;
        }

        bool IstHalt(int n) => _knoten[n].Kanten.Count != 2;

        void Eintragen(int n, Arm a)
        {
            if (!_arme.TryGetValue(n, out var l)) _arme[n] = l = new List<Arm>(4);
            l.Add(a);
        }

        /// <summary>
        /// Wie weit eine Linie vom Knoten in Richtung u (seitlich um versatz verschoben)
        /// ununterbrochen auf den Fahrbahn-Streifen liegt.
        /// </summary>
        static float AufFahrbahn(Vector3 u, float versatz, List<(Vector3 ue, float hv, float lang)> streifen)
        {
            var quer = new Vector3(-u.z, 0f, u.x);
            float t = 0f;
            for (; t < 60f; t += 0.1f)
            {
                var q = u * t + quer * versatz;
                bool drin = false;
                foreach (var (ue, hv, lang) in streifen)
                {
                    float s = q.x * ue.x + q.z * ue.z;
                    float x = q.x * ue.z - q.z * ue.x;
                    if (s >= -0.05f && s <= lang && Mathf.Abs(x) <= hv) { drin = true; break; }
                }
                if (!drin) break;
            }
            return t;
        }

        void Trimmen()
        {
            foreach (var kv in _arme)
            {
                var arme = kv.Value;
                var p = _knoten[kv.Key].P;
                bool fahrDa = false;
                foreach (var ei in _knoten[kv.Key].Kanten) if (!_kanten[ei].Art.Fuss) fahrDa = true;
                for (int i = 0; i < arme.Count; i++)
                {
                    var a = arme[i];
                    float t = 0f;
                    if (a.K.Art.Fuss && fahrDa)
                    {
                        // Fussweg an einer Fahrstrasse: nur so weit kuerzen, wie er
                        // ganz (Mitte und beide Raender) auf der Fahrbahn liegt. Jede
                        // Fahrkante ist ein halber Streifen vom Knoten weg, an einer
                        // Sackgasse liegt dahinter also nichts.
                        var streifen = new List<(Vector3 ue, float hv, float lang)>();
                        foreach (var ei in _knoten[kv.Key].Kanten)
                        {
                            var e = _kanten[ei];
                            if (e.Art.Fuss) continue;
                            var q = _knoten[e.A == kv.Key ? e.B : e.A].P;
                            streifen.Add((Waagrecht(q - p), e.Art.HalbAussen, new Vector2(q.x - p.x, q.z - p.z).magnitude));
                        }
                        float hf = a.K.Art.HalbKern;
                        t = Mathf.Min(AufFahrbahn(a.U, 0f, streifen), Mathf.Min(AufFahrbahn(a.U, hf, streifen), AufFahrbahn(a.U, -hf, streifen)));
                        t = Mathf.Max(0f, t - 0.3f);
                    }
                    else
                    {
                        int gleich = 0;
                        foreach (var b in arme) if (b.K.Art.Fuss == a.K.Art.Fuss) gleich++;
                        if (gleich >= 2)
                        {
                            t = a.K.Art.Fuss ? 0.3f : 1.0f;
                            for (int j = 0; j < arme.Count; j++)
                            {
                                if (j == i) continue;
                                var b = arme[j];
                                if (b.K.Art.Fuss != a.K.Art.Fuss) continue;
                                float th = Mathf.Acos(Mathf.Clamp(Vector3.Dot(a.U, b.U), -1f, 1f));
                                if (th > 160f * Mathf.Deg2Rad) continue;
                                th = Mathf.Max(th, 25f * Mathf.Deg2Rad);
                                float ha = a.K.Art.Fuss ? a.K.Art.HalbKern : a.K.Art.HalbAussen;
                                float hb = b.K.Art.Fuss ? b.K.Art.HalbKern : b.K.Art.HalbAussen;
                                float d = (hb + ha * Mathf.Cos(th)) / Mathf.Sin(th) + (a.K.Art.Fuss ? 0.1f : 0.5f);
                                t = Mathf.Max(t, d);
                            }
                        }
                    }
                    if (a.AmAnfang) a.K.Trim0 = t; else a.K.Trim1 = t;
                }
            }
        }

        // ======================================================================
        // Bahn: Mittellinie mit Bogenlaenge und Gehrung
        // ======================================================================

        sealed class Bahn
        {
            public readonly List<Vector3> P = new List<Vector3>();
            public readonly List<float> S = new List<float>();
            public readonly List<Vector3> R = new List<Vector3>();   // nach rechts, an Knicken verlaengert
            public float L => S.Count > 0 ? S[S.Count - 1] : 0f;

            public static Bahn Aus(IList<Vector3> pts)
            {
                var b = new Bahn();
                foreach (var p in pts)
                {
                    if (b.P.Count > 0)
                    {
                        var q = b.P[b.P.Count - 1];
                        if (new Vector2(p.x - q.x, p.z - q.z).sqrMagnitude < 0.0025f) continue;
                    }
                    b.P.Add(p);
                }
                if (b.P.Count == 1) b.P.Add(b.P[0] + new Vector3(0.05f, 0f, 0f));
                b.Rechnen();
                return b;
            }

            void Rechnen()
            {
                S.Clear(); R.Clear();
                float s = 0f;
                S.Add(0f);
                for (int i = 1; i < P.Count; i++) { s += Vector2.Distance(new Vector2(P[i].x, P[i].z), new Vector2(P[i - 1].x, P[i - 1].z)); S.Add(s); }
                int n = P.Count;
                var seg = new Vector3[n - 1];
                for (int i = 0; i < n - 1; i++) { var d = Waagrecht(P[i + 1] - P[i]); seg[i] = new Vector3(d.z, 0f, -d.x); }
                for (int i = 0; i < n; i++)
                {
                    if (i == 0) { R.Add(seg[0]); continue; }
                    if (i == n - 1) { R.Add(seg[n - 2]); continue; }
                    var m = seg[i - 1] + seg[i];
                    if (m.sqrMagnitude < 1e-6f) { R.Add(seg[i]); continue; }
                    m.Normalize();
                    float c = Mathf.Max(Vector3.Dot(m, seg[i]), 0.4f);
                    R.Add(m / c);
                }
            }

            public Bahn Schneiden(float a, float b)
            {
                float s0 = Mathf.Clamp(a, 0f, L), s1 = Mathf.Clamp(L - b, s0, L);
                var pts = new List<Vector3> { Ort(s0, 0f, 0f) };
                for (int i = 1; i < P.Count - 1; i++) if (S[i] > s0 + 0.05f && S[i] < s1 - 0.05f) pts.Add(P[i]);
                pts.Add(Ort(s1, 0f, 0f));
                var neu = Aus(pts);
                return neu;
            }

            int Abschnitt(float s)
            {
                int lo = 0, hi = S.Count - 2;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) >> 1;
                    if (S[mid] <= s) lo = mid; else hi = mid - 1;
                }
                return Mathf.Clamp(lo, 0, S.Count - 2);
            }

            /// <summary>Punkt der Mittellinie, Gehrungsvektor nach rechts und Laufrichtung bei Bogenlaenge s.</summary>
            public void Stelle(float s, out Vector3 p, out Vector3 r, out Vector3 t)
            {
                int k = Abschnitt(s);
                float len = Mathf.Max(1e-4f, S[k + 1] - S[k]);
                float f = (s - S[k]) / len;
                p = P[k] + (P[k + 1] - P[k]) * f;                 // ueber die Enden hinaus: verlaengert
                r = Vector3.Lerp(R[k], R[k + 1], Mathf.Clamp01(f));
                t = Waagrecht(P[k + 1] - P[k]);
            }

            public Vector3 Ort(float s, float x, float y)
            {
                Stelle(s, out var p, out var r, out _);
                return p + r * x + Vector3.up * y;
            }

            public Vector3 Reihe(int i, float x, float y) => P[i] + R[i] * x + Vector3.up * y;
        }

        // ======================================================================
        // Gelaende anpassen
        // ======================================================================

        /// <summary>Drueckt das Gelaende unter alle Belaege (vor RioStadtplanGelaende.Fertig).</summary>
        public void Stempeln()
        {
            var grad = new int[_knoten.Count];
            foreach (var e in _kanten) if (e.A != e.B) { grad[e.A]++; grad[e.B]++; }
            foreach (var e in _kanten)
            {
                if (e.A == e.B) continue;   // beim Verschmelzen weggefallen
                var a = e.Art;
                Vector3 pa = _knoten[e.A].P, pb = _knoten[e.B].P;
                float hw = a.HalbAussen;
                float fest = hw + (a.Fuss ? 0.6f : 1.0f), band = hw + (a.Fuss ? 3f : 5.7f);
                bool beton = a.Name != "cal";   // neben allen Strassen Beton statt Wiese (ausser am Strand)
                _g.Stempeln(new Vector2(pa.x, pa.z), new Vector2(pb.x, pb.z), pa.y, pb.y, fest, band, hw, a.Tiefer, beton,
                            grad[e.A] == 1, grad[e.B] == 1);
            }

            // Gassen-Baukasten: Gelaende knapp unter die Weghoehe des Teils, auf ganzer Kachelbreite
            foreach (var w in _gassenWege)
            {
                var a = Hole(w.Art, w.Breite);
                float hw = w.Breite * 0.5f;
                if (w.Teil >= 0 && w.Teil < _plan.Gassenteile.Length &&
                    _plan.Baukasten.TryGetValue(_plan.Gassenteile[w.Teil].Teil, out var bt)) hw = bt.Breite * 0.5f;
                // flache Gassen: 2 m Boden auf Weghoehe neben dem Teil, sonst liegt die Gasse am Hang wie ein Damm ueber dem Gelaende
                bool flach = a.Name == "vi" || a.Name == "bc" || a.Name == "pa";
                _g.Stempeln(XZ(w.A), XZ(w.B), w.A.y, w.B.y, hw + (flach ? 2f : a.Fuss ? 0.6f : 1.0f), hw + (flach ? 6f : a.Fuss ? 3f : 5.7f), hw, a.Tiefer, a.Fuss);
            }

            // Abgerundete Kurven liegen neben den geraden Kanten: die Bahn selbst stempeln
            foreach (var k in _ketten)
            {
                var a = k.Art; var b = k.Bahn;
                if (a.Fuss || b == null || b.P.Count <= k.K.Count) continue;
                float hw = a.HalbAussen;
                for (int i = 0; i + 1 < b.P.Count; i++)
                    _g.Stempeln(XZ(b.P[i]), XZ(b.P[i + 1]), b.P[i].y, b.P[i + 1].y, hw + 1f, hw + 5.7f, hw, a.Tiefer, a.Name != "cal", false, false);
            }
            // Wendeplaetze
            foreach (var w in _wende)
            {
                Vector3 a0 = w.c - w.t * w.aussen, a1 = w.c + w.t * w.aussen;
                _g.Stempeln(XZ(a0), XZ(a1), w.c.y - w.g * w.aussen, w.c.y + w.g * w.aussen, w.aussen + 1f, w.aussen + 5.7f, w.aussen, w.a.Tiefer, true, false, false);
            }

            // An Knicken ragt die Gehrung ueber die Abschnitte hinaus: die Spitze extra stempeln
            foreach (var k in _ketten)
            {
                var a = k.Art; var b = k.Bahn;
                bool beton = a.Name != "cal";   // neben allen Strassen Beton statt Wiese (ausser am Strand)
                for (int i = 1; i + 1 < b.P.Count; i++)
                {
                    var r = b.R[i];
                    if (r.magnitude < 1.01f) continue;
                    var d1 = Waagrecht(b.P[i] - b.P[i - 1]); var n1 = new Vector3(d1.z, 0f, -d1.x);
                    var d2 = Waagrecht(b.P[i + 1] - b.P[i]); var n2 = new Vector3(d2.z, 0f, -d2.x);
                    var p = b.P[i];
                    foreach (float x in new[] { a.AussenL, a.AussenR })
                        _g.StempelnFlaeche(new[] { XZ(p), XZ(p + n1 * x), XZ(p + r * x), XZ(p + n2 * x) }, p.y,
                            a.Fuss ? 0.6f : 1.0f, a.Fuss ? 3f : 5.7f, a.Tiefer, beton);
                }
            }
        }

        /// <summary>Oberkante des Weges <paramref name="planWeg"/> beim Punkt p (Gehweg, wo es einen gibt), sonst NaN.</summary>
        public float BelagHoehe(int planWeg, Vector2 p)
        {
            if (planWeg < 0 || planWeg >= _plan.Wege.Length) return float.NaN;
            var w = _plan.Wege[planWeg];
            if (w.Bruecke) return float.NaN;
            var a = Hole(w.Art, w.Breite);
            var pa = new Vector2(w.A.x, w.A.z);
            var ab = new Vector2(w.B.x, w.B.z) - pa;
            float t = Mathf.Clamp01(Vector2.Dot(p - pa, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            float h = Mathf.Lerp(w.A.y, w.B.y, t);
            return h + (a.EckeMat != null ? a.EckeY : a.KernY);
        }

        /// <summary>Naechste Kreuzung von mindestens drei Fahrstrassen zu p, fuer den Startpunkt der Figur.</summary>
        public bool Startpunkt(Vector3 nahe, out Vector3 p)
        {
            p = nahe;
            float best = float.MaxValue;
            foreach (var kv in _arme)
            {
                int fahr = 0;
                foreach (var a in kv.Value) if (!a.K.Art.Fuss && a.K.Art.Name != "cal") fahr++;
                if (fahr < 3) continue;   // keine Sackgasse am Stadtrand
                var q = _knoten[kv.Key].P;
                float d = (new Vector2(q.x - nahe.x, q.z - nahe.z)).sqrMagnitude;
                if (d < best) { best = d; p = q; }
            }
            return best < float.MaxValue;
        }

        // ======================================================================
        // Geometrie
        // ======================================================================

        sealed class Kachel
        {
            public readonly RioEimer Belag = new RioEimer();
            public readonly RioEimer Deko = new RioEimer { N = new List<Vector3>() };
        }

        readonly Dictionary<int, Kachel> _kacheln = new Dictionary<int, Kachel>();

        Kachel KachelBei(Vector3 p)
        {
            _g.Kachel(p, out int cx, out int cz);
            int key = cz * 1000 + cx;
            if (!_kacheln.TryGetValue(key, out var k)) _kacheln[key] = k = new Kachel();
            return k;
        }

        /// <summary>Baut alle Belaege und die Deko (in Kacheln, noch nicht in der Szene).</summary>
        public void Bauen()
        {
            foreach (var k in _ketten) Ziehen(k);
            foreach (var kv in _arme) Fuellen(kv.Key, kv.Value);
            foreach (var w in _wende) WendeplatzBauen(w);
            foreach (var s in _sperren) EndsperreBauen(s);
        }

        void Ziehen(Kette k)
        {
            var a = k.Art;
            var b = k.Bahn;
            int n = b.P.Count;
            if (n < 2 || b.L < 0.05f) return;
            if (a.Treppe) { Treppe(k); return; }

            int i = 0;
            while (i < n - 1)
            {
                var kach = KachelBei((b.P[i] + b.P[i + 1]) * 0.5f);
                int j = i + 1;
                while (j < n - 1 && KachelBei((b.P[j] + b.P[j + 1]) * 0.5f) == kach) j++;
                Lauf(a, b, kach.Belag, i, j);
                i = j;
            }
            Kappe(a, b, true);
            Kappe(a, b, false);

            foreach (var l in a.Linien)
                if (l.Strich > 0f)
                    for (float s = l.Phase; s < b.L - 0.2f; s += l.Strich + l.Luecke)
                        Rechteck(b, s, Mathf.Min(s + l.Strich, b.L), l.X0, l.X1, l.Y, M(l.Mat));

            foreach (var q in a.Quer)
                for (float s = q.Luecke * 0.5f; s < b.L - q.Strich; s += q.Luecke)
                    Rechteck(b, s, s + q.Strich, q.X0, q.X1, q.Y, M(q.Mat));

            if (a.Flicken > 0f) Flicken(k);

            foreach (var d in a.Deko)
            {
                if (!_teile.TryGetValue(d.Teil, out var t) || t.Ecken == 0) continue;
                int nr = 0;
                for (float s = d.Phase; s <= b.L - 4f; s += d.Abstand, nr++)
                {
                    if (s < 4f) continue;
                    if (d.Wechsel)
                    {
                        int erste = d.Seite != 0 ? d.Seite : -1;
                        Setzen(t, b, s, nr % 2 == 0 ? erste : -erste, d.X, d.Dy);
                    }
                    else if (d.Seite != 0) Setzen(t, b, s, d.Seite, d.X, d.Dy);
                    else
                    {
                        Setzen(t, b, s, -1, d.X, d.Dy);
                        float s2 = s + d.Abstand * 0.5f;
                        if (s2 <= b.L - 4f) Setzen(t, b, s2, 1, d.X, d.Dy);
                    }
                }
            }
        }

        /// <summary>Alle Flaechen, Linien und Seitenwaende eines Laufs von Reihe i0 bis i1.</summary>
        void Lauf(Art a, Bahn b, RioEimer e, int i0, int i1)
        {
            foreach (var f in a.Profil) Band(e, b, i0, i1, f.X0, f.Y0, f.X1, f.Y1, M(f.Mat), f.Nach);
            foreach (var l in a.Linien) if (l.Strich <= 0f) Band(e, b, i0, i1, l.X0, l.Y, l.X1, l.Y, M(l.Mat), Vector2.up);
            var rl = a.Rand(false);
            var rr = a.Rand(true);
            Seitenwand(e, b, i0, i1, rl.x, rl.y, a.SchuerzeL, M(a.SchuerzeMatL ?? a.SchuerzeMat), -1f);
            Seitenwand(e, b, i0, i1, rr.x, rr.y, a.SchuerzeR, M(a.SchuerzeMat), 1f);
        }

        /// <summary>Unterkante einer Wand bei p: mindestens <paramref name="tiefe"/> unter dem Bezug, und immer im Gelaende.</summary>
        float Unten(Vector3 p, float bezug, float tiefe) => Mathf.Min(bezug - tiefe, _g.Hoehe(p.x, p.z) - 0.25f);

        /// <summary>
        /// Seitenwand am Rand bei x: reicht bis ins Gelaende, auch wo es abfaellt
        /// (dann wird sie zur Stuetzmauer). Alle 4 m eine Stuetzstelle, damit sie
        /// dem Gelaende-Raster folgt.
        /// </summary>
        void Seitenwand(RioEimer e, Bahn b, int i0, int i1, float x, float yOben, float tiefe, Material m, float seite)
        {
            var schnitte = new List<float>();
            for (int i = i0; i <= i1; i++)
            {
                if (i > i0)
                {
                    float a = b.S[i - 1], z = b.S[i];
                    int n = Mathf.Max(1, Mathf.CeilToInt((z - a) / 4f));
                    for (int q = 1; q < n; q++) schnitte.Add(a + (z - a) * q / n);
                }
                schnitte.Add(b.S[i]);
            }
            int vo = -1, vu = -1;
            foreach (float s in schnitte)
            {
                b.Stelle(s, out var p, out var r, out _);
                var oben = p + r * x + Vector3.up * yOben;
                int io = e.Punkt(oben), iu = e.Punkt(new Vector3(oben.x, Unten(oben, p.y, tiefe), oben.z));
                if (vo >= 0) e.Viereck(m, vo, io, iu, vu, r.normalized * seite);
                vo = io; vu = iu;
            }
        }

        static void Band(RioEimer e, Bahn b, int i0, int i1, float x0, float y0, float x1, float y1, Material m, Vector2 nach)
        {
            int vorA = -1, vorB = -1;
            for (int i = i0; i <= i1; i++)
            {
                int va = e.Punkt(b.Reihe(i, x0, y0)), vb = e.Punkt(b.Reihe(i, x1, y1));
                if (vorA >= 0)
                {
                    var r = b.R[i].normalized;
                    e.Viereck(m, vorA, va, vb, vorB, r * nach.x + Vector3.up * nach.y);
                }
                vorA = va; vorB = vb;
            }
        }

        void Kappe(Art a, Bahn b, bool anfang)
        {
            int r = anfang ? 0 : b.P.Count - 1;
            var e = KachelBei(b.P[r]).Belag;
            b.Stelle(anfang ? 0f : b.L, out _, out _, out var t);
            var nach = anfang ? -t : t;
            foreach (var f in a.Profil)
            {
                if (Mathf.Abs(f.X1 - f.X0) < 0.001f) continue;
                float tiefe = f.X0 < a.AussenL + 0.01f ? a.SchuerzeL : Schuerze;
                Vector3 o0 = b.Reihe(r, f.X0, f.Y0), o1 = b.Reihe(r, f.X1, f.Y1);
                float bezug = b.P[r].y;
                e.Flaeche(M(f.Mat), o0, o1, new Vector3(o1.x, Unten(o1, bezug, tiefe), o1.z), new Vector3(o0.x, Unten(o0, bezug, tiefe), o0.z), nach);
            }
        }

        /// <summary>Rechteck auf der Bahn von s0 bis s1, quer von x0 bis x1, an Knicken geteilt.</summary>
        void Rechteck(Bahn b, float s0, float s1, float x0, float x1, float y, Material m)
        {
            if (s1 <= s0) return;
            var e = KachelBei(b.Ort(s0, 0f, 0f)).Belag;
            var schnitte = new List<float>(4) { s0 };
            for (int i = 1; i < b.P.Count - 1; i++)
                if (b.S[i] > s0 + 1e-3f && b.S[i] < s1 - 1e-3f) schnitte.Add(b.S[i]);
            schnitte.Add(s1);
            for (int i = 0; i + 1 < schnitte.Count; i++)
            {
                float a = schnitte[i], z = schnitte[i + 1];
                e.Flaeche(m, b.Ort(a, x0, y), b.Ort(z, x0, y), b.Ort(z, x1, y), b.Ort(a, x1, y), Vector3.up);
            }
        }

        void Flicken(Kette k)
        {
            var a = k.Art;
            var b = k.Bahn;
            var rnd = new System.Random(k.Nr * 7919 + 13);
            float F() => (float)rnd.NextDouble();
            for (float s = a.Flicken * (0.3f + 0.7f * F()); s < b.L - 2f; s += a.Flicken * (0.6f + 0.8f * F()))
            {
                bool loch = F() < 0.25f;
                float len = loch ? 0.5f + 0.4f * F() : 1.2f + 1.4f * F();
                float wid = loch ? 0.5f + 0.4f * F() : 0.8f + 1.2f * F();
                float lo = a.KernL + wid * 0.5f + 0.2f, hi = a.KernR - wid * 0.5f - 0.2f;
                if (hi <= lo) continue;
                float x = Mathf.Lerp(lo, hi, F());
                Rechteck(b, s, Mathf.Min(s + len, b.L), x - wid * 0.5f, x + wid * 0.5f, loch ? 0.004f : 0.005f, M(loch ? "tunnel_dark" : "road_patch"));
            }
        }

        /// <summary>Stellt ein Deko-Teil an die Bahn: links wie im Teil, rechts um 180 Grad gedreht.</summary>
        void Setzen(Teil t, Bahn b, float s, int seite, float abstand, float dy)
        {
            var e = KachelBei(b.Ort(s, 0f, 0f)).Deko;
            b.Stelle(s, out _, out var r0, out var t0);
            var rh = r0.normalized;
            for (int m = 0; m < t.Mat.Count; m++)
            {
                var V = t.V[m]; var N = t.N[m]; var T = t.T[m];
                int basis = e.V.Count;
                for (int i = 0; i < V.Count; i++)
                {
                    var v = V[i];
                    e.V.Add(b.Ort(s - seite * v.z, seite * (abstand - v.x), v.y + dy));
                    var n = N[i];
                    e.N.Add((rh * (-seite * n.x) + Vector3.up * n.y + t0 * (-seite * n.z)).normalized);
                }
                for (int i = 0; i + 2 < T.Count; i += 3) e.Dreieck(t.Mat[m], basis + T[i], basis + T[i + 1], basis + T[i + 2]);
            }
            DekoTeile++;
        }

        // ----------------------------------------------------------------------
        // Kreuzungen
        // ----------------------------------------------------------------------

        static float Winkel(Vector3 u) => Mathf.Atan2(u.z, u.x);

        void Fuellen(int n, List<Arm> alle)
        {
            var kn = _knoten[n];
            bool fahrDa = false;
            foreach (var ei in kn.Kanten) if (!_kanten[ei].Art.Fuss) fahrDa = true;
            var arme = new List<Arm>();
            foreach (var a in alle) if (a.K.Art.Fuss != fahrDa) arme.Add(a);   // an Fahrstrassen fuellen nur die Fahrstrassen
            if (arme.Count < 2) return;
            arme.Sort((x, y) => Winkel(x.U).CompareTo(Winkel(y.U)));
            int m = arme.Count;

            var haupt = arme[0].K.Art;
            foreach (var a in arme) if (a.K.Art.HalbKern > haupt.HalbKern) haupt = a.K.Art;

            var kr = new Vector3[m]; var kl = new Vector3[m]; var ar = new Vector3[m]; var al = new Vector3[m];
            var ky = new float[m];
            for (int i = 0; i < m; i++)
            {
                var a = arme[i].K.Art; var b = arme[i].K.Bahn;
                if (arme[i].AmAnfang)
                {
                    kr[i] = b.Ort(0f, a.KernR, 0f); kl[i] = b.Ort(0f, a.KernL, 0f);
                    ar[i] = b.Ort(0f, a.AussenR, 0f); al[i] = b.Ort(0f, a.AussenL, 0f);
                }
                else
                {
                    float L = b.L;
                    kr[i] = b.Ort(L, a.KernL, 0f); kl[i] = b.Ort(L, a.KernR, 0f);
                    ar[i] = b.Ort(L, a.AussenL, 0f); al[i] = b.Ort(L, a.AussenR, 0f);
                }
                ky[i] = a.KernY;
            }

            var e = KachelBei(kn.P).Belag;
            var kernMat = M(haupt.KernMat);
            var oben = Vector3.up;
            int mitte = e.Punkt(kn.P + oben * haupt.KernY);

            // Rand des Faechers, gegen den Uhrzeigersinn
            var rand = new List<int>();
            var luecke = new bool[m];
            var mk = new Vector3[m]; var ma = new Vector3[m];
            for (int i = 0; i < m; i++)
            {
                rand.Add(e.Punkt(kr[i] + oben * ky[i]));
                rand.Add(e.Punkt(kl[i] + oben * ky[i]));
                int j = (i + 1) % m;
                float d = Winkel(arme[j].U) - Winkel(arme[i].U);
                if (j == 0 || d <= 0f) d += Mathf.PI * 2f;
                if (m == 1) d = Mathf.PI * 2f;
                if (d > 200f * Mathf.Deg2Rad)
                {
                    luecke[i] = true;
                    float w = Winkel(arme[i].U) + d * 0.5f;
                    var bis = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w));
                    mk[i] = kn.P + bis * haupt.HalbKern;
                    ma[i] = kn.P + bis * Mathf.Max(haupt.HalbAussen, haupt.HalbKern + 0.5f);
                    rand.Add(e.Punkt(mk[i] + oben * haupt.KernY));
                }
            }
            for (int q = 0; q < rand.Count; q++) e.Dreieck(kernMat, mitte, rand[q], rand[(q + 1) % rand.Count], oben);
            Kreuzungen++;

            // Gehweg-Ecken, Bordsteine und Seitenwaende zwischen den Armen
            for (int i = 0; i < m; i++)
            {
                int j = (i + 1) % m;
                var ai = arme[i].K.Art;
                bool ecke = !ai.Fuss && ai.EckeMat != null && arme[j].K.Art.EckeMat != null;
                float ey = ai.EckeY;
                var em = M(ai.EckeMat);
                if (luecke[i])
                {
                    Ecke(e, ecke, kl[i], al[i], ma[i], mk[i], ky[i], haupt.KernY, ey, em, ai, kn.P);
                    Ecke(e, ecke, mk[i], ma[i], ar[j], kr[j], haupt.KernY, ky[j], ey, em, ai, kn.P);
                }
                else Ecke(e, ecke, kl[i], al[i], ar[j], kr[j], ky[i], ky[j], ey, em, ai, kn.P);
            }
        }

        /// <summary>
        /// Ecke zwischen zwei Armen: innen die Kante des Faechers (k1 -> k2), aussen
        /// die Gehwegkanten (a1 -> a2). Mit Gehweg: Flaeche, Bordstein, Aussenwand.
        /// Ohne: nur eine Wand unter dem Faecherrand.
        /// </summary>
        void Ecke(RioEimer e, bool gehweg, Vector3 k1, Vector3 a1, Vector3 a2, Vector3 k2, float ky1, float ky2, float ey, Material em, Art art, Vector3 knoten)
        {
            var oben = Vector3.up;
            var innen = Waagrecht(knoten - (k1 + k2) * 0.5f);
            if (!gehweg)
            {
                e.Flaeche(M(art.SchuerzeMat), k1 + oben * ky1, k2 + oben * ky2, Tief(k2), Tief(k1), -innen);
                return;
            }
            e.Flaeche(em, k1 + oben * ey, a1 + oben * ey, a2 + oben * ey, k2 + oben * ey, oben);
            e.Flaeche(M("curb"), k1 + oben * ky1, k2 + oben * ky2, k2 + oben * ey, k1 + oben * ey, innen);
            var aussen = Waagrecht((a1 + a2) * 0.5f - knoten);
            e.Flaeche(M(art.SchuerzeMat), a1 + oben * ey, a2 + oben * ey, Tief(a2), Tief(a1), aussen);
        }

        /// <summary>Fusspunkt einer Wand unter p: im Gelaende, mindestens Schuerze tief.</summary>
        Vector3 Tief(Vector3 p) => new Vector3(p.x, Unten(p, p.y, Schuerze), p.z);

        // ----------------------------------------------------------------------
        // Treppen (Teil 16)
        // ----------------------------------------------------------------------

        static readonly string[] Stufenfarben = { "cloth_yellow", "plaster_up", "cloth_red", "plaster_blue", "cloth_green", "plaster_pink" };

        void Treppe(Kette k)
        {
            var a = k.Art;
            var b = k.Bahn;
            float hw = a.HalbKern;
            var tritt = M("beco_concrete");
            var wand = M("concrete");
            var metall = M("metal");
            var oben = Vector3.up;
            for (int i = 0; i < b.P.Count - 1; i++)
            {
                Vector3 p0 = b.P[i], p1 = b.P[i + 1];
                float L = b.S[i + 1] - b.S[i];
                if (L < 0.05f) continue;
                var d = Waagrecht(p1 - p0);
                var r = new Vector3(d.z, 0f, -d.x);
                float dh = p1.y - p0.y;
                var e = KachelBei((p0 + p1) * 0.5f).Belag;
                Vector3 Pt(float s, float x, float y) => p0 + d * s + r * x + oben * y;
                float Linie(float s) => p0.y + dh * (s / L);

                // Unterkante der Wangen: im Gelaende, relativ zu p0
                float Fuss(float s, float x) => Unten(Pt(s, x, 0f), Linie(s), Schuerze) - p0.y;

                if (Mathf.Abs(dh) / L < 0.08f)
                {
                    // fast flach: Gasse wie Teil 15, Wangen in Stuecken bis 4 m
                    e.Flaeche(tritt, Pt(0, -hw, 0.05f), Pt(L, -hw, dh + 0.05f), Pt(L, hw, dh + 0.05f), Pt(0, hw, 0.05f), oben);
                    int st = Mathf.Max(1, Mathf.CeilToInt(L / 4f));
                    for (int q = 0; q < st; q++)
                    {
                        float sa = L * q / st, sz = L * (q + 1) / st;
                        float ya = Linie(sa) - p0.y + 0.05f, yz = Linie(sz) - p0.y + 0.05f;
                        e.Flaeche(wand, Pt(sa, -hw, ya), Pt(sz, -hw, yz), Pt(sz, -hw, Fuss(sz, -hw)), Pt(sa, -hw, Fuss(sa, -hw)), -r);
                        e.Flaeche(wand, Pt(sa, hw, ya), Pt(sz, hw, yz), Pt(sz, hw, Fuss(sz, hw)), Pt(sa, hw, Fuss(sa, hw)), r);
                    }
                    continue;
                }

                int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(dh) / 0.18f));
                float t = L / n, ri = dh / n;
                var gegen = ri > 0f ? -d : d;   // Setzstufen schauen bergab
                float vorher = 0.05f;
                for (int s = 0; s < n; s++)
                {
                    float sa = s * t, sz = (s + 1) * t;
                    float y = (s + 0.5f) * ri + 0.05f;
                    e.Flaeche(tritt, Pt(sa, -hw, y), Pt(sz, -hw, y), Pt(sz, hw, y), Pt(sa, hw, y), oben);
                    e.Flaeche(M(Stufenfarben[(k.Nr + s) % Stufenfarben.Length]), Pt(sa, -hw, vorher), Pt(sa, hw, vorher), Pt(sa, hw, y), Pt(sa, -hw, y), gegen);
                    e.Flaeche(wand, Pt(sa, -hw, y), Pt(sz, -hw, y), Pt(sz, -hw, Fuss(sz, -hw)), Pt(sa, -hw, Fuss(sa, -hw)), -r);
                    e.Flaeche(wand, Pt(sa, hw, y), Pt(sz, hw, y), Pt(sz, hw, Fuss(sz, hw)), Pt(sa, hw, Fuss(sa, hw)), r);
                    vorher = y;
                }
                e.Flaeche(M(Stufenfarben[(k.Nr + n) % Stufenfarben.Length]), Pt(L, -hw, vorher), Pt(L, hw, vorher), Pt(L, hw, dh + 0.05f), Pt(L, -hw, dh + 0.05f), gegen);

                // Handlauf rechts mit Pfosten
                float hx = hw - 0.1f;
                Vector3 h0 = Pt(0, hx, 1.0f), h1 = Pt(L, hx, dh + 1.0f);
                Stange(e, metall, h0, h1, 0.03f);
                int pf = Mathf.Max(1, Mathf.RoundToInt(L / 2.4f));
                for (int q = 0; q <= pf; q++)
                {
                    float s = Mathf.Clamp(q * L / pf, 0.15f, L - 0.15f);
                    int stufe = Mathf.Clamp(Mathf.FloorToInt(s / t), 0, n - 1);
                    float y = (stufe + 0.5f) * ri + 0.05f;
                    float top = Linie(s) - p0.y + 1.0f;
                    Stange(e, metall, Pt(s, hx, y), Pt(s, hx, top), 0.025f);
                }
            }
        }

        /// <summary>Duenne Stange mit quadratischem Querschnitt zwischen zwei Punkten.</summary>
        static void Stange(RioEimer e, Material m, Vector3 a, Vector3 b, float h)
        {
            var d = (b - a).normalized;
            var q = Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up;
            var u = Vector3.Cross(d, q).normalized * h;
            var v = Vector3.Cross(d, u).normalized * h;
            e.Flaeche(m, a + u + v, b + u + v, b + u - v, a + u - v, u);
            e.Flaeche(m, a - u + v, b - u + v, b - u - v, a - u - v, -u);
            e.Flaeche(m, a + u + v, b + u + v, b - u + v, a - u + v, v);
            e.Flaeche(m, a + u - v, b + u - v, b - u - v, a - u - v, -v);
        }

        // ======================================================================
        // In die Szene
        // ======================================================================

        RioAblage _ablage;

        public void Ablage(RioAblage ablage) { _ablage = ablage; }

        /// <summary>Belag einer Kachel als Kind von <paramref name="eltern"/> (mit Kollider), oder null.</summary>
        public Renderer BelagFuer(int cx, int cz, Transform eltern)
        {
            if (!_kacheln.TryGetValue(cz * 1000 + cx, out var k) || k.Belag.Leer) return null;
            var mesh = k.Belag.Bauen($"Strasse_{cx}_{cz}", out var mats);
            _ablage?.Ablegen(mesh);
            return RioSzene.Teil(eltern, "Strasse", mesh, mats, true).GetComponent<Renderer>();
        }

        /// <summary>Laternen, Palmen und Masten: eigene Objekte je Kachel, die in der Ferne verschwinden.</summary>
        public int DekoInSzene(Transform eltern)
        {
            int n = 0;
            foreach (var kv in _kacheln)
            {
                var k = kv.Value;
                if (k.Deko.Leer) continue;
                int cx = kv.Key % 1000, cz = kv.Key / 1000;
                var mesh = k.Deko.Bauen($"Deko_{cx}_{cz}", out var mats);
                _ablage?.Ablegen(mesh);
                var go = RioSzene.Teil(eltern, $"D_{cx}_{cz}", mesh, mats, false);
                RioSzene.Ausblenden(go, 0.35f);
                n++;
            }
            return n;
        }

        public int Ecken
        {
            get { int n = 0; foreach (var k in _kacheln.Values) n += k.Belag.Ecken + k.Deko.Ecken; return n; }
        }
    }
}
