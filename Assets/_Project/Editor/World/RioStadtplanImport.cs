using System.Collections.Generic;
using System.Diagnostics;
using Rio.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Rio.WorldGen
{
    /// <summary>
    /// Baut die neue Stadt aus dem Stadtplan (Plan-Seite "Rio Stadtplan neu",
    /// Export rio-stadtplan/3) in die Szene: loescht die alte Stadt, passt das
    /// Gelaende an, legt alle Strassen an, setzt die Teile des Gassen-Baukastens
    /// (Favela-Gassen, Treppen, Ladeiras) und die Haeuser mit Betonsockel.
    /// Die Autobahn (Bruecke_Rio_Niteroi) bleibt unangetastet; das Gelaende
    /// richtet sich nach ihr.
    /// </summary>
    public static class RioStadtplanImport
    {
        public const string PlanPfad = "Assets/_Project/Editor/World/Daten/rio_stadtplan.json";
        const string Ordner = "Assets/_Project/Generated/Stadtplan";
        const string MatOrdner = "Assets/_Project/Materials/World/";
        const float MinX = -4100f, MaxX = 4100f, MinZ = -2800f, MaxZ = 2800f;
        static readonly string[] Behalten = { "Sea", "WorldBounds", "Wahrzeichen" };

        [MenuItem("Tools/Rio/Stadtplan importieren (neue Stadt)")]
        static void Menue()
        {
            if (!EditorUtility.DisplayDialog("Stadtplan importieren",
                    "Die alte Stadt (Gelaende, Haeuser, Strand) wird geloescht und aus dem Stadtplan neu gebaut. Autobahn und Wahrzeichen bleiben.",
                    "Bauen", "Abbrechen")) return;
            Debug.Log(Ausfuehren());
        }

        // Nur laden: GetOrCreateMaterial des alten Bauers wuerde die Farben ueberschreiben
        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(MatOrdner + name + ".mat");

        static Transform Kind(Transform eltern, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(eltern, false);
            return go.transform;
        }

        public static string Ausfuehren()
        {
            try { return Bauen(); }
            finally { EditorUtility.ClearProgressBar(); }
        }

        static string Bauen()
        {
            var uhr = Stopwatch.StartNew();
            var plan = RioStadtplan.Laden(PlanPfad);

            var welt = GameObject.Find("Rio_World");
            if (welt == null || welt.transform.Find("Wahrzeichen/Bruecke_Rio_Niteroi") == null)
            {
                RioWorldBuilder.Build();   // Autobahn und Wahrzeichen kommen aus dem alten Bauer
                welt = GameObject.Find("Rio_World");
            }
            if (welt == null) return "[Rio] Stadtplan: keine Welt gefunden";
            var bruecke = welt.transform.Find("Wahrzeichen/Bruecke_Rio_Niteroi");

            // 1. Alte Stadt weg
            EditorUtility.DisplayProgressBar("Rio", "Alte Stadt entfernen...", 0.02f);
            var weg = new List<GameObject>();
            foreach (Transform c in welt.transform)
                if (System.Array.IndexOf(Behalten, c.name) < 0) weg.Add(c.gameObject);
            foreach (var go in weg) Object.DestroyImmediate(go);

            // 2. Wahrzeichen auf ihre neue Hoehe (die Bruecke nie)
            int wz = 0;
            var wzRoot = welt.transform.Find("Wahrzeichen");
            foreach (var e in plan.Wahrzeichen)
            {
                var t = wzRoot != null ? wzRoot.Find(e.Name) : null;
                if (t == null || t == bruecke) continue;
                var p = t.position;
                p.y = e.Y;
                t.position = p;
                wz++;
            }
            Physics.SyncTransforms();

            // 3. Gelaende und Strassen rechnen
            EditorUtility.DisplayProgressBar("Rio", "Gelaende an Autobahn und Wahrzeichen anpassen...", 0.08f);
            var g = new RioStadtplanGelaende(plan);
            g.AutobahnUndWahrzeichen(bruecke);

            EditorUtility.DisplayProgressBar("Rio", "Strassennetz...", 0.25f);
            var st = new RioStadtplanStrassen(plan, g, Mat("M_Asphalt"));
            st.Stempeln();
            // Favelas und Bloecke bis Subúrbio: zwischen den Haeusern Betonboden statt Wiese (Favela 10 m, sonst 7 m Rand
            // um jedes Grundstueck, so schliessen sich Luecken bis 20 bzw. 14 m, auch Wendeplaetze und freie Ecken)
            foreach (var h in plan.Haeuser)
                if (h.Favela || h.Stufe <= 3) { float rand = h.Favela ? 10f : 7f;
                    g.BetonFlaeche(new Vector2(h.X, h.Z), new Vector2(h.Breite * 0.5f + rand, h.Tiefe * 0.5f + rand), h.Yaw); }
            var favMitten = new List<Vector2>();
            foreach (var h in plan.Haeuser) if (h.Favela) favMitten.Add(new Vector2(h.X, h.Z));
            g.BetonZwischen(favMitten, 26f);
            // Haeuser am Hang: erst der Vorplatz bis zur Gasse auf Tuerhoehe (sonst stuende die Tuer ueber dem Gelaende davor), dann
            // das Gelaende unter dem Haus hoechstens 2,5 m ueber der Tuer (sonst braeuchte sie eine Treppe an der Fassade; das Haus steht
            // hinten bis 3 m im Berg). Die Abgrabung eines tieferen Nachbarn reicht nie unter einen Vorplatz.
            int abgegraben = 0;
            var tueren = new List<(RioStadtplan.Haus h, float top)>();
            foreach (var h in plan.Haeuser)
            {
                if (h.Weg < 0) continue;
                var rot = Quaternion.Euler(0f, h.Yaw, 0f);
                var tuer = new Vector3(h.X, 0f, h.Z) + rot * new Vector3(0f, 0f, h.Tiefe * 0.5f + 0.5f);
                float top = st.BelagHoehe(h.Weg, new Vector2(tuer.x, tuer.z));
                if (float.IsNaN(top)) continue;
                tueren.Add((h, top));
                var vp = new Vector3(h.X, 0f, h.Z) + rot * new Vector3(0f, 0f, h.Tiefe * 0.5f + 2f);
                g.Mindest(new Vector2(vp.x, vp.z), new Vector2(h.Breite * 0.5f, 2f), h.Yaw, top - 0.05f);   // 4 m tief: mindestens eine Reihe im 4-m-Raster
            }
            foreach (var (h, top) in tueren)
                abgegraben += g.Deckel(new Vector2(h.X, h.Z), new Vector2(h.Breite * 0.5f + 3f, h.Tiefe * 0.5f + 3f), h.Yaw, top + 2.5f);
            g.Fertig();

            EditorUtility.DisplayProgressBar("Rio", "Strassen bauen...", 0.35f);
            st.Bauen();
            System.IO.File.WriteAllLines(System.IO.Path.Combine(Application.dataPath, "../Temp/rio_strassen_befund.txt"), st.Befund);   // Pruefliste fuer Auswertungen
            var gassen = new RioStadtplanGassen(plan);
            gassen.Bauen();

            // 4. In die Szene
            EditorUtility.DisplayProgressBar("Rio", "Gelaende, Strassen und Gassen in die Szene...", 0.5f);
            var ablageG = new RioAblage(Ordner + "/Gelaende.asset");
            var ablageS = new RioAblage(Ordner + "/Strassen.asset");
            var ablageGa = new RioAblage(Ordner + "/Gassen.asset");
            var ablageH = new RioAblage(Ordner + "/Sockel.asset");
            st.Ablage(ablageS);
            gassen.Ablage(ablageGa);
            var stoffe = new RioStadtplanGelaende.Stoffe
            {
                Gras = Mat("M_Grass"), Sand = Mat("M_Sand"), Fels = Mat("M_Rock"), Boden = Mat("M_SeaFloor"),
                Beton = st.M("concrete_dk"), Strasse = Mat("M_Asphalt")
            };
            int tris = g.InSzene(Kind(welt.transform, "Gelaende"), ablageG, stoffe, st.BelagFuer);
            gassen.InSzene(Kind(welt.transform, "Gassen"));
            int deko = st.DekoInSzene(Kind(welt.transform, "StrassenDeko"));
            var see = g.Lagoa(Mat("M_Lake"));
            if (see != null)
            {
                ablageG.Ablegen(see);
                RioSzene.Teil(welt.transform, "Lagoa", see, new[] { Mat("M_Lake") }, false);
            }

            // 5. Haeuser
            EditorUtility.DisplayProgressBar("Rio", "Haeuser und Sockel...", 0.75f);
            var pl = Haeuser(plan, g, st, Kind(welt.transform, "Sockel"), ablageH, Mat("M_Sockel"), wzRoot,
                             out int fehlend, out int sockel, out int gesperrt, out int verdraengt);
            var waende = new[] { Mat("M_BuildingWhite"), Mat("M_BuildingCream"), Mat("M_BuildingOchre"), Mat("M_BuildingBlue") };
            var hausWelt = RioHouseBaker.Bake(pl, welt, MinX, MaxX, MinZ, MaxZ, waende, Mat("M_Roof"), Mat("M_Asphalt"), out int lod);

            var streamer = welt.GetComponent<RioHouseStreamer>();
            if (streamer == null) streamer = welt.AddComponent<RioHouseStreamer>();
            streamer.world = hausWelt;
            streamer.farLodRoot = welt.transform.Find("FarLod");
            streamer.nearRadius = 600f;
            streamer.hysteresis = 180f;
            streamer.spawnsPerFrame = 60;
            streamer.cacheChunks = 40;
            streamer.combineChunks = true;
            var spieler = GameObject.Find("Player");
            streamer.player = spieler != null ? spieler.transform : null;
            EditorUtility.SetDirty(streamer);

            // 6. Figur auf die naechste Strasse
            if (spieler != null && st.Startpunkt(spieler.transform.position, out var start))
                Setzen(spieler, start + Vector3.up * 0.1f);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(welt.scene);

            return $"[Rio] Stadtplan importiert in {uhr.Elapsed.TotalSeconds:F0} s: " +
                   $"Gelaende {g.NX}x{g.NZ} Punkte ({tris} Dreiecke nah), Autobahn-Punkte {g.AutobahnPunkte}, " +
                   $"abgetragen {g.Abgetragen}, aufgeschuettet {g.Aufgeschuettet}; " +
                   $"Strassen {st.Kilometer:F0} km in {st.Ketten} Ketten, {st.Kreuzungen} Kreuzungen ({st.LueckenZu} Luecken geschlossen, {st.EndenVerbunden} freie Enden angeschlossen, {st.Wendeplaetze} Wendeplaetze, {st.Endsperren} Endsperren, Autobahn {st.AutobahnAngebunden} von {st.AutobahnAnschluesse} Anschluessen per Rampe, {st.Anschluesse} Seitenstrassen angeschlossen, {st.EckenZu} Ecken verbunden, {st.Beruehrt} Beruehrungen zu Kreuzungen, {st.Inseln} einzelne Stuecke weg), {st.DekoTeile} Deko-Teile in {deko} Kacheln, {st.Ecken} Ecken; " +
                   $"Gassenteile {gassen.Gesetzt} in {gassen.Zellen} Zellen zu {RioStadtplanGassen.Zelle:F0} m, sichtbar bis {RioStadtplanGassen.Sichtweite:F0} m ({gassen.Dreiecke} Dreiecke, {gassen.Gespiegelt} gespiegelt, {gassen.Ungenau} ungenau, {gassen.Fehlend} ohne Modell), {st.GassenWege} Gassenwege gestempelt; " +
                   $"Haeuser {pl.Count} (ohne Modell {fehlend}, auf Autobahn/Wahrzeichen weggelassen {gesperrt}, von Kreuzungen verdraengt {verdraengt}), Sockel {sockel}, Treppen zur Tuer {Treppen}, auf Sockel zur Gasse gehoben {Gehoben}, unter Haeusern abgegraben {abgegraben} Punkte, Fern-LOD {lod}; Wahrzeichen versetzt {wz}";
        }

        static void Setzen(GameObject spieler, Vector3 pos)
        {
            var cc = spieler.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            spieler.transform.position = pos;
            if (cc != null) cc.enabled = true;
            var cam = Camera.main;
            if (cam == null) return;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 3000f);
            var blick = Quaternion.Euler(16f, 0f, 0f);
            cam.transform.SetPositionAndRotation(pos + new Vector3(0f, 1.45f, 0f) + blick * Vector3.back * 7f, blick);
        }

        // ------------------------------------------------------------------
        // Haeuser: Boden = hoechster Punkt unter der Grundflaeche (nichts
        // steckt im Hang), darunter ein Betonsockel bis unter den tiefsten
        // Punkt (nichts schwebt). Liegt der Weg vor der Tuer knapp hoeher,
        // kommt der Boden auf Weghoehe. Haeuser, die in die Autobahn oder in
        // ein Wahrzeichen ragen, fallen weg.
        // ------------------------------------------------------------------

        static int Treppen, Gehoben;

        static List<RioHouseWorld.Placement> Haeuser(RioStadtplan plan, RioStadtplanGelaende g, RioStadtplanStrassen st,
                                                     Transform eltern, RioAblage ablage, Material sockelMat, Transform sperre,
                                                     out int fehlend, out int sockel, out int gesperrt, out int verdraengt)
        {
            fehlend = 0; sockel = 0; gesperrt = 0; verdraengt = 0; Treppen = 0; Gehoben = 0;
            const float Rand = 0.25f;
            var index = new Dictionary<string, int>();
            for (int i = 0; i < RioModelCatalog.HouseCount; i++) index[RioHausDaten.Haeuser[i].slug] = i;
            var flaechen = new Dictionary<int, Rect>();
            var hoehen = new Dictionary<int, float>();
            var liste = new List<RioHouseWorld.Placement>(plan.Haeuser.Length);
            var eimer = new Dictionary<int, RioEimer>();
            Physics.SyncTransforms();

            foreach (var h in plan.Haeuser)
            {
                if (!index.TryGetValue(h.Modell, out int mi)) { fehlend++; continue; }
                if (!flaechen.TryGetValue(mi, out var f))
                {
                    flaechen[mi] = f = Grundflaeche(mi, h.Breite, h.Tiefe, out float hoch);
                    hoehen[mi] = hoch;
                }
                var rot = Quaternion.Euler(0f, h.Yaw, 0f);
                var c = new Vector3(h.X, 0f, h.Z);
                float w = f.width + 2f * Rand, d = f.height + 2f * Rand;
                int nx = Mathf.CeilToInt(w / 1.5f) + 1, nz = Mathf.CeilToInt(d / 1.5f) + 1;
                float hMax = float.MinValue, hMin = float.MaxValue;
                for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                {
                    var p = c + rot * new Vector3(f.xMin - Rand + w * ix / (nx - 1), 0f, f.yMin - Rand + d * iz / (nz - 1));
                    float y = g.Hoehe(p.x, p.z);
                    if (y > hMax) hMax = y;
                    if (y < hMin) hMin = y;
                }
                float boden = hMax + 0.02f;
                var tuer = c + rot * new Vector3(0f, 0f, f.yMax + 0.5f);
                float wegY = g.Hoehe(tuer.x, tuer.z);
                if (h.Weg >= 0)
                {
                    float top = st.BelagHoehe(h.Weg, new Vector2(tuer.x, tuer.z));
                    if (!float.IsNaN(top))
                    {
                        // die gebaute Gasse (Treppe mit Podesten) liegt bis ~1 m neben der Planlinie: deren Hoehe vor der Tuer zaehlt
                        float gebaut = float.NaN;
                        foreach (var hit in Physics.RaycastAll(new Vector3(tuer.x, top + 3f, tuer.z), Vector3.down, 6f))
                            if ((hit.collider.name == "Gassen_Kollision" || hit.collider.name == "Strasse") && Mathf.Abs(hit.point.y - top) < 1.5f
                                && (float.IsNaN(gebaut) || Mathf.Abs(hit.point.y - top) < Mathf.Abs(gebaut - top))) gebaut = hit.point.y;
                        if (!float.IsNaN(gebaut)) top = gebaut;
                        wegY = top;
                    }
                    if (!float.IsNaN(top) && top > boden && top - boden < 4f) { if (top - boden > 1.5f) Gehoben++; boden = top + 0.02f; }   // Weg hoeher: Haus auf Sockel bis zur Tuerhoehe, sonst laege die Tuer unter der Gasse
                }
                if (!float.IsNaN(wegY) && boden - wegY > 0.35f)
                    boden = Mathf.Max(wegY + 0.15f, hMax - 5f);   // Tuer auf Weghoehe: am Hang steht das Haus hinten bis 5 m im Berg (obere Gasse etwa auf Hoehe des 2. Stocks)
                float stufen = float.IsNaN(wegY) ? 0f : boden - 0.02f - wegY;   // Rest: Treppe an der Fassade
                var fm = c + rot * new Vector3(f.center.x, 0f, f.center.y);
                if (sperre != null && Gesperrt(fm, f, rot, hMin - 0.5f, boden + hoehen[mi], sperre))
                {
                    gesperrt++;
                    continue;
                }
                if (AufStrasse(fm, f, rot, boden))
                {
                    verdraengt++;
                    continue;
                }
                liste.Add(new RioHouseWorld.Placement
                {
                    position = new Vector3(h.X, boden, h.Z),
                    yaw = h.Yaw,
                    model = mi,
                    colorSeed = RioHousePlanner.Hash(Mathf.RoundToInt(h.X * 10f), Mathf.RoundToInt(h.Z * 10f))
                });

                float oben = boden - 0.02f, unten = hMin - 0.5f;
                var mitte = c + rot * new Vector3(f.center.x, 0f, f.center.y);
                g.Kachel(mitte, out int cx, out int cz);
                int key = cz * 1000 + cx;
                RioEimer e = null;
                RioEimer Eimer() { if (e == null && !eimer.TryGetValue(key, out e)) eimer[key] = e = new RioEimer(); return e; }
                if (stufen > 0.35f)
                {
                    // Podest vor der Tuer (1,2 m breit, 0,9 m tief), dann Stufen 20 cm hoch, 30 cm tief entlang der Fassade hinunter zum Weg
                    int n = Mathf.CeilToInt(stufen / 0.2f);
                    float fuss = wegY - 0.3f, z = f.yMax + Rand + 0.45f;
                    void Stufe(float x0, float x1, float topY)
                    {
                        var p = c + rot * new Vector3((x0 + x1) * 0.5f, 0f, z);
                        Eimer().Kasten(sockelMat, new Vector3(p.x, (topY + fuss) * 0.5f, p.z), new Vector3(x1 - x0, topY - fuss, 0.9f), rot);
                    }
                    Stufe(-0.6f, 0.6f, oben);
                    for (int k = 1; k < n; k++) Stufe(0.6f + 0.3f * (k - 1), 0.6f + 0.3f * k, wegY + stufen * (n - k) / n);
                    Treppen++;
                }
                if (oben - unten < 0.05f) continue;
                Eimer().Kasten(sockelMat, new Vector3(mitte.x, (oben + unten) * 0.5f, mitte.z), new Vector3(w, oben - unten, d), rot);
                sockel++;
            }

            foreach (var kv in eimer)
            {
                int cx = kv.Key % 1000, cz = kv.Key / 1000;
                var mesh = kv.Value.Bauen($"Sockel_{cx}_{cz}", out var mats);
                ablage.Ablegen(mesh);
                RioSzene.Teil(eltern, $"S_{cx}_{cz}", mesh, mats, true);
            }
            return liste;
        }

        /// <summary>Liegt ein Strassenbelag in der Grundflaeche (z. B. eine Gehweg-Ecke einer Kreuzung)?</summary>
        static bool AufStrasse(Vector3 mitte, Rect f, Quaternion rot, float boden)
        {
            var halb = new Vector3(f.width * 0.5f - 0.15f, 1.1f, f.height * 0.5f - 0.15f);
            if (halb.x <= 0f || halb.z <= 0f) return false;
            foreach (var t in Physics.OverlapBox(new Vector3(mitte.x, boden + 1.4f, mitte.z), halb, rot, ~0, QueryTriggerInteraction.Ignore))
                if (t.name == "Strasse") return true;
            return false;
        }

        /// <summary>Ragt der Hauskoerper (mit Sockel) in einen Kollider unter <paramref name="sperre"/>?</summary>
        static bool Gesperrt(Vector3 mitte, Rect f, Quaternion rot, float y0, float y1, Transform sperre)
        {
            var halb = new Vector3(f.width * 0.5f, (y1 - y0) * 0.5f, f.height * 0.5f);
            var treffer = Physics.OverlapBox(new Vector3(mitte.x, (y0 + y1) * 0.5f, mitte.z), halb, rot, ~0, QueryTriggerInteraction.Ignore);
            foreach (var t in treffer)
                if (t.transform.IsChildOf(sperre)) return true;
            return false;
        }

        /// <summary>Grundflaeche eines Hausmodells im Modellraum (x, z), ohne Hitbox-Gitter; dazu die Hoehe.</summary>
        static Rect Grundflaeche(int modell, float breite, float tiefe, out float hoch)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(RioModelCatalog.Get(modell).path);
            bool da = false;
            float x0 = 0f, x1 = 0f, z0 = 0f, z1 = 0f;
            hoch = 8f;
            float yMax = 0f;
            if (go != null)
            {
                var wurzel = go.transform.worldToLocalMatrix;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    string n = mf.gameObject.name.ToLowerInvariant();
                    if (n.Contains("hitbox") || n.Contains("kollision") || n.Contains("collider")) continue;
                    var m = wurzel * mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var p = m.MultiplyPoint3x4(v);
                        yMax = Mathf.Max(yMax, p.y);
                        if (!da) { x0 = x1 = p.x; z0 = z1 = p.z; da = true; continue; }
                        x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x);
                        z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
                    }
                }
            }
            if (da && yMax > 1f) hoch = yMax;
            if (!da) return new Rect(-breite * 0.5f, -tiefe * 0.5f, breite, tiefe);
            return Rect.MinMaxRect(x0, z0, x1, z1);
        }
    }
}
