using System.Collections.Generic;
using Rio.World;
using UnityEditor;
using UnityEngine;

namespace Rio.WorldGen
{
    /// <summary>
    /// Der Unterbau der Stadt: das Gelaende sauber unter jede Strassenkachel,
    /// und ein Betonsockel unter jedes Haus.
    ///
    /// Das Gelaende ist ein 12-m-Raster aus Dreiecken. Die Stempel legen nur
    /// seine Rasterpunkte auf Strassenhoehe - in gedrehten Vierteln, an Rampen
    /// und an freien Strecken (Boegen, Andock-Ketten) liegt eine Kachel aber
    /// quer zu diesen Dreiecken, und deren Flaeche stach durch die Fahrbahn
    /// (Gras auf der Strasse). Haeuser standen auf der Hoehe ihrer Mitte: am
    /// Hang war die eine Haelfte im Boden, die andere schwebte.
    ///
    /// Jetzt:
    /// - Strassen: die Fahrbahn jeder Kachel wird im 1-m-Raster aus ihrem
    ///   Modell abgetastet. Wo ein Gelaendedreieck darueber liegt, gehen seine
    ///   Ecken herunter; wo es weit darunter liegt, wieder herauf, soweit das
    ///   keine andere Stelle ueber die Fahrbahn hebt.
    /// - Haeuser: stehen auf dem hoechsten Punkt unter ihrer Grundflaeche
    ///   (mindestens auf dem Gehweg daneben), darunter ein Betonsockel bis in
    ///   den Boden. Nichts steckt mehr in der Erde, nichts schwebt.
    /// </summary>
    public static class RioUnterbau
    {
        const float Raster = 1f;          // Abtastung der Fahrbahn
        const float Abstand = 0.05f;      // Gelaende so weit unter der Fahrbahn (wie die Stempel)
        const float Schwebe = 0.35f;      // ab hier sieht man an der Kachelkante eine Luecke
        const float SockelRand = 0.25f;   // Sockel steht so weit ueber die Hauswand vor
        const float SockelTiefe = 0.5f;   // so weit reicht er unter den tiefsten Punkt
        const float SockelAb = 0.08f;     // darunter kein Sockel, das Haus steht buendig
        const string SockelPfad = "Assets/_Project/Generated/World/RioSockel.asset";
        const float Chunk = 300f;


        // ------------------------------------------------------------------
        // Fahrbahn der Kacheln aus den Modellen
        // ------------------------------------------------------------------

        /// <summary>Kacheln, auf denen gefahren wird und die auf dem Boden liegen.</summary>
        static bool Fahrbahn(int model)
        {
            if (model < RioModelCatalog.HouseCount || model >= RioModelCatalog.Count) return false;
            if (!RioModelCatalog.Get(model).isRoad) return false;
            switch (model)
            {
                case RioModelCatalog.Tunnel: case RioModelCatalog.TunnelMitte:
                case RioModelCatalog.Viadukt: case RioModelCatalog.SchnellViadukt:
                case RioModelCatalog.BrueckeSegment: case RioModelCatalog.BrueckeSteigung:
                case RioModelCatalog.Brueckenkopf:
                case RioModelCatalog.PfeilerFundament: case RioModelCatalog.PfeilerSchaft2:
                case RioModelCatalog.PfeilerSchaft8: case RioModelCatalog.PfeilerKopf:
                case RioModelCatalog.Stuetzmauer2: case RioModelCatalog.Stuetzmauer4:
                case RioModelCatalog.Stuetzmauer8: case RioModelCatalog.MauerEckeAussen:
                case RioModelCatalog.MauerEckeInnen: case RioModelCatalog.Boeschung:
                case RioModelCatalog.MauerTreppe:
                case RioModelCatalog.MauerAbschluss4R: case RioModelCatalog.MauerAbschluss4L:
                case RioModelCatalog.MauerAbschluss2R: case RioModelCatalog.MauerAbschluss2L:
                    return false;
            }
            return true;
        }

        static bool Hitbox(GameObject go)
        {
            string n = go.name.ToLowerInvariant();
            return n.Contains("hitbox") || n.Contains("kollision") || n.Contains("collider");
        }

        /// <summary>Alle Dreiecke eines Modells im Modellraum, ohne Hitbox-Gitter.</summary>
        static List<Vector3> Dreiecke(int model)
        {
            var liste = new List<Vector3>();
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(RioModelCatalog.Get(model).path);
            if (go == null) return liste;
            var wurzel = go.transform.worldToLocalMatrix;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || Hitbox(mf.gameObject)) continue;
                var m = wurzel * mf.transform.localToWorldMatrix;
                var v = mf.sharedMesh.vertices;
                var t = mf.sharedMesh.triangles;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    liste.Add(m.MultiplyPoint3x4(v[t[i]]));
                    liste.Add(m.MultiplyPoint3x4(v[t[i + 1]]));
                    liste.Add(m.MultiplyPoint3x4(v[t[i + 2]]));
                }
            }
            return liste;
        }

        struct FPunkt { public Vector3 pos; public bool kante; public Vector2 aussen; }

        static readonly Dictionary<int, FPunkt[]> _fahrbahn = new Dictionary<int, FPunkt[]>();

        /// <summary>
        /// Die Fahrbahn einer Kachel im 1-m-Raster, im Modellraum: je Punkt die
        /// tiefste nach oben zeigende Flaeche - Asphalt und Gehweg, nicht das
        /// Dach einer Haltestelle oder die Krone einer Palme darueber. Punkte
        /// am Rand der Kachel wissen, wohin es nach draussen geht.
        /// </summary>
        static FPunkt[] FahrbahnPunkte(int model)
        {
            if (_fahrbahn.TryGetValue(model, out var fertig)) return fertig;
            var d = Dreiecke(model);
            var tief = new Dictionary<long, float>();
            for (int i = 0; i + 2 < d.Count; i += 3)
            {
                Vector3 a = d[i], b = d[i + 1], c = d[i + 2];
                var n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) continue;
                n.Normalize();
                if (n.y < 0.6f) continue;      // nur Flaechen nach oben

                int x0 = Mathf.CeilToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / Raster);
                int x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / Raster);
                int z0 = Mathf.CeilToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / Raster);
                int z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / Raster);
                float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(det) < 1e-8f) continue;
                for (int gx = x0; gx <= x1; gx++)
                for (int gz = z0; gz <= z1; gz++)
                {
                    float px = gx * Raster, pz = gz * Raster;
                    float l0 = ((b.z - c.z) * (px - c.x) + (c.x - b.x) * (pz - c.z)) / det;
                    float l1 = ((c.z - a.z) * (px - c.x) + (a.x - c.x) * (pz - c.z)) / det;
                    float l2 = 1f - l0 - l1;
                    if (l0 < -1e-4f || l1 < -1e-4f || l2 < -1e-4f) continue;
                    float y = l0 * a.y + l1 * b.y + l2 * c.y;
                    long k = ((long)gx << 32) ^ (uint)gz;
                    if (!tief.TryGetValue(k, out float alt) || y < alt) tief[k] = y;
                }
            }
            // Kante: ein Nachbar fehlt. "aussen" zeigt auf die fehlenden Nachbarn -
            // nur an solchen Punkten kann man unter die Fahrbahn sehen.
            var punkte = new FPunkt[tief.Count];
            int j = 0;
            foreach (var kv in tief)
            {
                int gx = (int)(kv.Key >> 32), gz = (int)(uint)kv.Key;
                var aussen = Vector2.zero;
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if ((dx != 0 || dz != 0) && !tief.ContainsKey(((long)(gx + dx) << 32) ^ (uint)(gz + dz)))
                        aussen += new Vector2(dx, dz).normalized;
                bool kante = aussen.sqrMagnitude > 1e-4f;
                punkte[j++] = new FPunkt
                {
                    pos = new Vector3(gx * Raster, kv.Value, gz * Raster),
                    kante = kante,
                    aussen = kante ? aussen.normalized : Vector2.zero
                };
            }
            _fahrbahn[model] = punkte;
            return punkte;
        }

        // Strassenhoehen in der Welt, 2-m-Raster: fuer die Haeuser am Gehweg
        static readonly Dictionary<long, float> _strasse = new Dictionary<long, float>();
        const float StrRaster = 2f;
        static long StrKey(float x, float z) =>
            ((long)Mathf.FloorToInt(x / StrRaster) << 32) ^ (uint)Mathf.FloorToInt(z / StrRaster);

        // ------------------------------------------------------------------
        // Strassen
        // ------------------------------------------------------------------

        struct Probe
        {
            public Vector2 p; public float y; public bool kante, sichtbar; public int model, kachel;
            public Vector2 aussen;
            public int i0, i1, i2; public float w0, w1, w2;
        }

        struct Mauer { public Vector3 a, b; public float unten; }   // Oberkante a -> b, Vorderseite nach aussen
        static readonly List<Mauer> _mauern = new List<Mauer>();
        // Bences Kacheln reichen 10 cm unter den Asphalt, mit Bordstein deckt die
        // Kante gut 25 cm - erst darunter sieht man Luft und braucht eine Mauer
        const float MauerAb = 0.25f;

        /// <summary>
        /// Legt das Gelaende unter alle Strassenkacheln: nirgends ueber der
        /// Fahrbahn, und so wenig Luft darunter wie moeglich. Liefert den Bericht.
        ///
        /// Jede Fahrbahnstelle verlangt: das Gelaendedreieck darunter liegt
        /// mindestens 5 cm unter ihr. An sichtbaren Kanten soll es zudem nah
        /// heran (12 cm). Abwechselnd werden nur die Ecken gesenkt, die zu hoch
        /// sind, und nur die gehoben, die zu tief sind. Zum Schluss ein reiner
        /// Senk-Durchgang: danach liegt sicher nirgends Gras auf der Fahrbahn.
        ///
        /// Was das 12-m-Gelaende nicht schafft - eine Strasse direkt neben einer
        /// tieferen, eine Kante am Hang - bekommt eine Stuetzmauer aus Beton
        /// von der Kachelkante bis in den Boden.
        /// </summary>
        public static string StrassenUnterfangen(RioWorldTerrain t, List<RioHouseWorld.Placement> pl)
        {
            _strasse.Clear();
            _mauern.Clear();
            var proben = new List<Probe>(1 << 21);
            int kacheln = 0;
            foreach (var p in pl)
            {
                if (!Fahrbahn(p.model)) continue;
                kacheln++;
                var rot = Quaternion.Euler(0f, p.yaw, 0f);
                foreach (var l in FahrbahnPunkte(p.model))
                {
                    var w = p.position + rot * l.pos;
                    var a3 = rot * new Vector3(l.aussen.x, 0f, l.aussen.y);
                    var pr = new Probe
                    {
                        p = new Vector2(w.x, w.z), y = w.y, kante = l.kante, model = p.model, kachel = kacheln,
                        aussen = new Vector2(a3.x, a3.z)
                    };
                    if (!t.Dreieck(pr.p, out pr.i0, out pr.i1, out pr.i2, out pr.w0, out pr.w1, out pr.w2)) continue;
                    proben.Add(pr);
                    long k = StrKey(w.x, w.z);
                    if (!_strasse.TryGetValue(k, out float alt) || w.y > alt) _strasse[k] = w.y;
                }
            }

            // Sichtbar ist eine Kante, hinter der keine Strasse auf gleicher Hoehe
            // weitergeht. Nur dort wird gehoben - unter der Mitte einer Kachel
            // darf das Gelaende ruhig tiefer liegen, das sieht niemand.
            for (int i = 0; i < proben.Count; i++)
            {
                var pr = proben[i];
                if (!pr.kante) continue;
                var vor = pr.p + pr.aussen * 1.5f;
                pr.sichtbar = !_strasse.TryGetValue(StrKey(vor.x, vor.y), out float yn) || yn < pr.y - 0.3f;
                proben[i] = pr;
            }

            var vorher = Zaehlen(t, proben);

            for (int runde = 0; runde < 10; runde++)
            {
                for (int i = 0; i < proben.Count; i++) Senken(t, proben[i]);
                for (int i = 0; i < proben.Count; i++) if (proben[i].sichtbar) Heben(t, proben[i]);
            }
            for (int i = 0; i < proben.Count; i++) Senken(t, proben[i]);

            var nachher = Zaehlen(t, proben);

            // Stuetzmauern unter sichtbaren Kanten, die noch Luft haben. Je Kachel
            // und Seite werden die Kantenpunkte zu durchgehenden Mauern
            // zusammengefasst: ein Viereck je Abschnitt, Oberkante knapp unter der
            // Kachelkante, Unterkante unter dem tiefsten Gelaendepunkt.
            float mauerMax = 0f;
            int stellen = 0;
            var kandidaten = new List<(Vector2 c, float y, float boden)>();
            int von = 0;
            while (von < proben.Count)
            {
                int bis = von;
                while (bis < proben.Count && proben[bis].kachel == proben[von].kachel) bis++;
                // je Seite (Richtung nach aussen in 15-Grad-Faechern)
                var seiten = new Dictionary<int, List<int>>();
                for (int i = von; i < bis; i++)
                {
                    var pr = proben[i];
                    if (!pr.sichtbar) continue;
                    var c = pr.p + pr.aussen * 0.4f;
                    float boden = t.NetzHoehe(c);
                    if (pr.y - boden < MauerAb) continue;
                    int fach = Mathf.RoundToInt(Mathf.Atan2(pr.aussen.y, pr.aussen.x) * Mathf.Rad2Deg / 15f);
                    if (fach == -12) fach = 12;
                    if (!seiten.TryGetValue(fach, out var l)) seiten[fach] = l = new List<int>();
                    l.Add(i);
                }
                foreach (var kv in seiten)
                {
                    float ang = kv.Key * 15f * Mathf.Deg2Rad;
                    var n = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    var tan = new Vector2(-n.y, n.x);
                    kandidaten.Clear();
                    foreach (int i in kv.Value)
                    {
                        var pr = proben[i];
                        var c = pr.p + pr.aussen * 0.4f;
                        kandidaten.Add((c, pr.y, t.NetzHoehe(c)));
                    }
                    kandidaten.Sort((x, y) => Vector2.Dot(x.c, tan).CompareTo(Vector2.Dot(y.c, tan)));
                    int s0 = 0;
                    while (s0 < kandidaten.Count)
                    {
                        // Abschnitt verlaengern, solange die Punkte auf einer Linie liegen
                        // und die Oberkante gerade bleibt
                        int s1 = s0;
                        float tief = kandidaten[s0].boden;
                        while (s1 + 1 < kandidaten.Count)
                        {
                            var a = kandidaten[s0]; var b = kandidaten[s1 + 1]; var vor = kandidaten[s1];
                            float schritt = Vector2.Dot(b.c - vor.c, tan);
                            float quer = Mathf.Abs(Vector2.Dot(b.c - a.c, n));
                            float lang = Vector2.Dot(b.c - a.c, tan);
                            if (schritt > 1.6f || quer > 0.8f || lang > 24f) break;
                            bool gerade = true;
                            for (int m = s0 + 1; m <= s1 && gerade; m++)
                            {
                                float f = Vector2.Dot(kandidaten[m].c - a.c, tan) / Mathf.Max(lang, 1e-3f);
                                if (Mathf.Abs(Mathf.Lerp(a.y, b.y, f) - kandidaten[m].y) > 0.06f) gerade = false;
                            }
                            if (!gerade) break;
                            s1++;
                            tief = Mathf.Min(tief, kandidaten[s1].boden);
                        }
                        var k0 = kandidaten[s0]; var k1 = kandidaten[s1];
                        // halbe Rasterweite ueber beide Enden hinaus, damit Abschnitte lueckenlos anschliessen
                        var e0 = k0.c - tan * 0.55f; var e1 = k1.c + tan * 0.55f;
                        float unten = Mathf.Min(tief, Mathf.Min(t.NetzHoehe(e0), t.NetzHoehe(e1))) - 0.3f;
                        _mauern.Add(new Mauer
                        {
                            a = new Vector3(e0.x, k0.y - 0.06f, e0.y),
                            b = new Vector3(e1.x, k1.y - 0.06f, e1.y),
                            unten = unten
                        });
                        mauerMax = Mathf.Max(mauerMax, Mathf.Max(k0.y, k1.y) - unten - 0.3f);
                        stellen += s1 - s0 + 1;
                        s0 = s1 + 1;
                    }
                }
                von = bis;
            }

            return $"Strassen: {kacheln:N0} Kacheln, {proben.Count:N0} Fahrbahnpunkte; " +
                   $"Gras auf der Fahrbahn vorher {vorher.ueber:N0} Punkte (max {vorher.maxUeber:F2} m), nachher {nachher.ueber:N0} (max {nachher.maxUeber:F2} m); " +
                   $"Luft unter sichtbaren Kachelkanten (> {Schwebe:F2} m, dort steht jetzt eine Stuetzmauer) vorher {vorher.luecke:N0} (max {vorher.maxLuecke:F1} m), " +
                   $"nachher {nachher.luecke:N0} (max {nachher.maxLuecke:F1} m{nachher.wo}), davon ueber 1 m {nachher.ueber1m:N0}; " +
                   $"Stuetzmauern an {stellen:N0} Kantenmetern in {_mauern.Count:N0} Abschnitten (hoechste {mauerMax:F1} m); "
                 + "Kacheln mit Luft: " + JeModell(nachher.jeModell);
        }

        static string JeModell(Dictionary<int, int> d)
        {
            var l = new List<KeyValuePair<int, int>>(d);
            l.Sort((a, b) => b.Value.CompareTo(a.Value));
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < l.Count && i < 8; i++)
                sb.Append(System.IO.Path.GetFileNameWithoutExtension(RioModelCatalog.Get(l[i].Key).path))
                  .Append(' ').Append(l[i].Value).Append(", ");
            return sb.ToString();
        }

        static float H(RioWorldTerrain t, in Probe pr) =>
            pr.w0 * t.Hoehe(pr.i0) + pr.w1 * t.Hoehe(pr.i1) + pr.w2 * t.Hoehe(pr.i2);

        /// <summary>Senkt nur die Ecken, die ueber der Fahrbahn liegen, und nie tiefer als bis zu ihr.</summary>
        static void Senken(RioWorldTerrain t, in Probe pr)
        {
            float ziel = pr.y - Abstand;
            for (int schritt = 0; schritt < 4; schritt++)
            {
                float zuviel = H(t, pr) - ziel;
                if (zuviel <= 1e-4f) return;
                float s = 0f;
                if (t.Hoehe(pr.i0) > ziel) s += pr.w0 * pr.w0;
                if (t.Hoehe(pr.i1) > ziel) s += pr.w1 * pr.w1;
                if (t.Hoehe(pr.i2) > ziel) s += pr.w2 * pr.w2;
                if (s < 1e-6f)
                {
                    // Gewichte fast null: dann eben die Ecken selbst auf die Fahrbahn
                    Deckeln(t, pr.i0, ziel); Deckeln(t, pr.i1, ziel); Deckeln(t, pr.i2, ziel);
                    return;
                }
                float d = zuviel / s;
                if (t.Hoehe(pr.i0) > ziel) t.HoeheSetzen(pr.i0, Mathf.Max(ziel, t.Hoehe(pr.i0) - d * pr.w0));
                if (t.Hoehe(pr.i1) > ziel) t.HoeheSetzen(pr.i1, Mathf.Max(ziel, t.Hoehe(pr.i1) - d * pr.w1));
                if (t.Hoehe(pr.i2) > ziel) t.HoeheSetzen(pr.i2, Mathf.Max(ziel, t.Hoehe(pr.i2) - d * pr.w2));
            }
            // was nach vier Schritten noch fehlt: alle zu hohen Ecken auf die Fahrbahn
            if (H(t, pr) > ziel + 1e-4f) { Deckeln(t, pr.i0, ziel); Deckeln(t, pr.i1, ziel); Deckeln(t, pr.i2, ziel); }
        }

        static void Deckeln(RioWorldTerrain t, int i, float h)
        {
            if (t.Hoehe(i) > h) t.HoeheSetzen(i, h);
        }

        /// <summary>Hebt nur die Ecken, die zu tief liegen, und nie ueber die Fahrbahn.</summary>
        static void Heben(RioWorldTerrain t, in Probe pr)
        {
            float soll = pr.y - 0.12f, oben = pr.y - Abstand;
            float fehlt = soll - H(t, pr);
            if (fehlt <= 0f) return;
            float s = 0f;
            if (t.Hoehe(pr.i0) < soll) s += pr.w0 * pr.w0;
            if (t.Hoehe(pr.i1) < soll) s += pr.w1 * pr.w1;
            if (t.Hoehe(pr.i2) < soll) s += pr.w2 * pr.w2;
            if (s < 1e-6f) return;
            float d = fehlt / s;
            if (t.Hoehe(pr.i0) < soll) t.HoeheSetzen(pr.i0, Mathf.Min(oben, t.Hoehe(pr.i0) + d * pr.w0));
            if (t.Hoehe(pr.i1) < soll) t.HoeheSetzen(pr.i1, Mathf.Min(oben, t.Hoehe(pr.i1) + d * pr.w1));
            if (t.Hoehe(pr.i2) < soll) t.HoeheSetzen(pr.i2, Mathf.Min(oben, t.Hoehe(pr.i2) + d * pr.w2));
        }

        struct Zaehlung { public int ueber, luecke, ueber1m, ueber3m; public float maxUeber, maxLuecke; public string wo; public Dictionary<int, int> jeModell; }

        /// <summary>
        /// Gras auf der Fahrbahn an jeder Stelle; Luecken nur an Kachelkanten,
        /// hinter denen keine andere Strasse weitergeht - nur dort sieht man sie.
        /// </summary>
        static Zaehlung Zaehlen(RioWorldTerrain t, List<Probe> proben)
        {
            var z = new Zaehlung { wo = "", jeModell = new Dictionary<int, int>() };
            Vector2 schlimmst = default;
            foreach (var pr in proben)
            {
                float h = H(t, pr);
                float d = h - (pr.y - Abstand);
                if (d > 0.02f) { z.ueber++; z.maxUeber = Mathf.Max(z.maxUeber, d); }
                if (!pr.sichtbar) continue;
                float luft = pr.y - h;
                if (luft <= Schwebe) continue;
                z.luecke++; if (luft > 1f) z.ueber1m++; if (luft > 3f) z.ueber3m++;
                z.jeModell.TryGetValue(pr.model, out int zm); z.jeModell[pr.model] = zm + 1;
                if (luft > z.maxLuecke) { z.maxLuecke = luft; schlimmst = pr.p; }
            }
            if (z.luecke > 0) z.wo = $" bei ({schlimmst.x:F0},{schlimmst.y:F0})";
            return z;
        }

        // ------------------------------------------------------------------
        // Haeuser
        // ------------------------------------------------------------------

        static readonly Dictionary<int, Rect> _grund = new Dictionary<int, Rect>();

        /// <summary>Grundflaeche eines Hauses im Modellraum, aus seinen Gittern.</summary>
        static Rect Grundflaeche(int model)
        {
            if (_grund.TryGetValue(model, out var r)) return r;
            var d = Dreiecke(model);
            if (d.Count == 0)
            {
                var lot = RioModelCatalog.Get(model).lot;
                r = new Rect(-lot.x * 0.5f, -lot.y * 0.5f, lot.x, lot.y);
            }
            else
            {
                float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                foreach (var v in d)
                {
                    x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x);
                    z0 = Mathf.Min(z0, v.z); z1 = Mathf.Max(z1, v.z);
                }
                r = Rect.MinMaxRect(x0, z0, x1, z1);
            }
            _grund[model] = r;
            return r;
        }

        struct Sockel { public Vector3 mitte; public Vector3 groesse; public float yaw; }
        static readonly List<Sockel> _sockel = new List<Sockel>();

        /// <summary>
        /// Stellt jedes Haus auf den hoechsten Punkt unter seiner Grundflaeche
        /// (mindestens auf die Strasse direkt daneben) und merkt sich den
        /// Betonsockel darunter. Erst aufrufen, wenn das Gelaende fertig ist.
        /// </summary>
        public static string HaeuserSockeln(RioWorldTerrain t, List<RioHouseWorld.Placement> pl)
        {
            _sockel.Clear();
            int haeuser = 0, mitSockel = 0, ueber1 = 0, ueber3 = 0;
            float maxSockel = 0f, summe = 0f;
            for (int n = 0; n < pl.Count; n++)
            {
                var p = pl[n];
                if (p.model >= RioModelCatalog.HouseCount) continue;
                haeuser++;

                var r = Grundflaeche(p.model);
                r = Rect.MinMaxRect(r.xMin - SockelRand, r.yMin - SockelRand, r.xMax + SockelRand, r.yMax + SockelRand);
                var rot = Quaternion.Euler(0f, p.yaw, 0f);
                Vector2 W(float lx, float lz)
                {
                    var w = p.position + rot * new Vector3(lx, 0f, lz);
                    return new Vector2(w.x, w.z);
                }

                float hMax = float.MinValue, hMin = float.MaxValue, strasse = float.MinValue;
                void Nimm(Vector2 w)
                {
                    float h = t.NetzHoehe(w);
                    if (h > hMax) hMax = h;
                    if (h < hMin) hMin = h;
                }

                // Rand dicht abtasten (dort schneiden die Dreieckskanten), innen grob,
                // dazu jeder Rasterpunkt des Gelaendes, der unter dem Haus liegt
                int nx = Mathf.Max(2, Mathf.CeilToInt(r.width / 0.5f));
                int nz = Mathf.Max(2, Mathf.CeilToInt(r.height / 0.5f));
                for (int i = 0; i <= nx; i++)
                {
                    float lx = Mathf.Lerp(r.xMin, r.xMax, i / (float)nx);
                    Nimm(W(lx, r.yMin)); Nimm(W(lx, r.yMax));
                }
                for (int i = 0; i <= nz; i++)
                {
                    float lz = Mathf.Lerp(r.yMin, r.yMax, i / (float)nz);
                    Nimm(W(r.xMin, lz)); Nimm(W(r.xMax, lz));
                }
                int gx = Mathf.Max(1, Mathf.CeilToInt(r.width / 3f)), gz = Mathf.Max(1, Mathf.CeilToInt(r.height / 3f));
                for (int i = 1; i < gx; i++)
                for (int k = 1; k < gz; k++)
                    Nimm(W(Mathf.Lerp(r.xMin, r.xMax, i / (float)gx), Mathf.Lerp(r.yMin, r.yMax, k / (float)gz)));

                var c0 = W(r.xMin, r.yMin); var c1 = W(r.xMax, r.yMax);
                var c2 = W(r.xMin, r.yMax); var c3 = W(r.xMax, r.yMin);
                float ax0 = Mathf.Min(Mathf.Min(c0.x, c1.x), Mathf.Min(c2.x, c3.x));
                float ax1 = Mathf.Max(Mathf.Max(c0.x, c1.x), Mathf.Max(c2.x, c3.x));
                float az0 = Mathf.Min(Mathf.Min(c0.y, c1.y), Mathf.Min(c2.y, c3.y));
                float az1 = Mathf.Max(Mathf.Max(c0.y, c1.y), Mathf.Max(c2.y, c3.y));
                var inv = Quaternion.Inverse(rot);
                for (float x = Mathf.Ceil((ax0 - t.MinX) / t.Cell) * t.Cell + t.MinX; x <= ax1; x += t.Cell)
                for (float z = Mathf.Ceil((az0 - t.MinZ) / t.Cell) * t.Cell + t.MinZ; z <= az1; z += t.Cell)
                {
                    var l = inv * new Vector3(x - p.position.x, 0f, z - p.position.z);
                    if (l.x >= r.xMin && l.x <= r.xMax && l.z >= r.yMin && l.z <= r.yMax) Nimm(new Vector2(x, z));
                }

                // Strasse direkt am Haus (Gehweg): das Haus steht nicht tiefer
                for (int i = 0; i <= nx; i += 2)
                for (int k = 0; k <= nz; k += 2)
                {
                    if (i != 0 && i < nx - 1 && k != 0 && k < nz - 1) continue;   // nur der Rand
                    float lx = Mathf.Lerp(r.xMin - 1f, r.xMax + 1f, i / (float)nx);
                    float lz = Mathf.Lerp(r.yMin - 1f, r.yMax + 1f, k / (float)nz);
                    var w = W(lx, lz);
                    if (_strasse.TryGetValue(StrKey(w.x, w.y), out float sy) && sy > strasse) strasse = sy;
                }

                float boden = hMax;
                if (strasse > boden && strasse - boden < 1.5f) boden = strasse;
                boden += 0.02f;
                p.position.y = boden;
                pl[n] = p;

                float hoehe = boden - hMin;
                if (hoehe < SockelAb) continue;
                mitSockel++;
                summe += hoehe;
                maxSockel = Mathf.Max(maxSockel, hoehe);
                if (hoehe > 1f) ueber1++;
                if (hoehe > 3f) ueber3++;

                float unten = hMin - SockelTiefe;
                var mitteLokal = new Vector3(r.center.x, 0f, r.center.y);
                var m = p.position + rot * mitteLokal;
                _sockel.Add(new Sockel
                {
                    mitte = new Vector3(m.x, (boden + unten) * 0.5f, m.z),
                    groesse = new Vector3(r.width, boden - unten, r.height),
                    yaw = p.yaw
                });
            }
            return $"Haeuser: {haeuser:N0}, davon {mitSockel:N0} mit Betonsockel (im Mittel {(mitSockel > 0 ? summe / mitSockel : 0f):F2} m, " +
                   $"{ueber1:N0} ueber 1 m, {ueber3:N0} ueber 3 m, hoechster {maxSockel:F1} m)";
        }

        /// <summary>
        /// Haussockel und Stuetzmauern unter den Strassenkanten als Gitter in die
        /// Szene, je 300-m-Chunk ein Objekt mit Kollider. Liefert die Dreiecke.
        /// </summary>
        public static int SockelInSzene(GameObject root, Material mat)
        {
            if (root == null || (_sockel.Count == 0 && _mauern.Count == 0)) return 0;
            var alt = root.transform.Find("Sockel");
            if (alt != null) Object.DestroyImmediate(alt.gameObject);
            var halter = new GameObject("Sockel");
            halter.transform.SetParent(root.transform, false);

            var chunks = new Dictionary<long, MeshBucket>();
            MeshBucket Eimer(Vector3 p)
            {
                long k = ((long)Mathf.FloorToInt(p.x / Chunk) << 32) ^ (uint)Mathf.FloorToInt(p.z / Chunk);
                if (!chunks.TryGetValue(k, out var b)) chunks[k] = b = new MeshBucket("Sockel", Color.gray);
                return b;
            }
            foreach (var s in _sockel) Kasten(Eimer(s.mitte), s.mitte, s.groesse, s.yaw);
            foreach (var m in _mauern)
            {
                // a -> b laeuft entlang tan = (-n.z, n.x): damit zeigt die Normale
                // (b-a) x (c-a) der MeshBucket-Dreiecke nach aussen
                Eimer((m.a + m.b) * 0.5f).AddQuad(m.a, m.b, new Vector3(m.b.x, m.unten, m.b.z), new Vector3(m.a.x, m.unten, m.a.z));
            }

            AssetDatabase.DeleteAsset(SockelPfad);
            Mesh haupt = null;
            int dreiecke = 0;
            foreach (var kv in chunks)
            {
                int cx = (int)(kv.Key >> 32), cz = (int)(uint)kv.Key;
                var mesh = kv.Value.BuildMesh();
                mesh.name = $"Sockel_{cx}_{cz}";
                if (haupt == null) { haupt = mesh; AssetDatabase.CreateAsset(mesh, SockelPfad); }
                else AssetDatabase.AddObjectToAsset(mesh, haupt);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(halter.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                dreiecke += kv.Value.TriangleCount;
            }
            AssetDatabase.SaveAssets();
            return dreiecke;
        }

        /// <summary>Quader ohne Boden (den sieht nie jemand).</summary>
        static void Kasten(MeshBucket b, Vector3 mitte, Vector3 groesse, float yaw)
        {
            Vector3 h = groesse * 0.5f;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 P(int sx, int sy, int sz) => mitte + rot * new Vector3(sx * h.x, sy * h.y, sz * h.z);
            b.AddQuad(P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), P(1, -1, -1));
            b.AddQuad(P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), P(-1, -1, 1));
            b.AddQuad(P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1));
            b.AddQuad(P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), P(1, -1, 1));
            b.AddQuad(P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), P(-1, -1, -1));
        }
    }
}
