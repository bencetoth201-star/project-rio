using System.Collections.Generic;
using UnityEngine;

namespace Rio.WorldGen
{
    /// <summary>
    /// Gelaende der neuen Stadt im 4-m-Raster.
    ///
    /// Grundlage sind die Hoehen der Plan-Seite (16 m, dort schon an Autobahn
    /// und Wahrzeichen angepasst). Hier wird das feiner nachgezogen:
    /// 1. Autobahn: unter jeder Fahrbahn liegt das Gelaende 0,3 m unter dem
    ///    echten Kollider (aus der Szene abgetastet), unter Bruecken mindestens
    ///    4 m darunter. Daneben hoechstens 0,6 Boeschung, wie auf der Plan-Seite.
    /// 2. Wahrzeichen: ihre Flaechen werden eben, auf der neuen Hoehe.
    /// 3. Strassen und Wege: unter jedem Belag liegt das Gelaende knapp darunter
    ///    (kein Gras auf der Fahrbahn), daneben eine 45-Grad-Boeschung.
    /// Die Autobahn hat am Ende Vorrang: lieber steht eine Stadtstrasse auf
    /// ihrem Betonrand, als dass Gelaende durch die Autobahn sticht.
    /// </summary>
    public sealed class RioStadtplanGelaende
    {
        public const float C = 4f;
        public const float SeeSpiegel = 3.0f;
        const float KHang = 0.6f;     // Boeschung an Autobahn und Wahrzeichen (wie die Plan-Seite)
        const float KStrasse = 1.0f;  // Boeschung neben Strassen
        const int Chunk = 64;         // Zellen je Gelaende-Stueck (256 m)

        public readonly float X0, Z0;
        public readonly int NX, NZ;
        public readonly float[] H;
        public readonly byte[] Art;    // je Punkt: 0 Land, 1 Meer, 2 Lagoa
        public readonly bool[] Beton;  // je Punkt: Betonboden zwischen Favela-Haeusern
        public readonly bool[] Loch;   // je Zelle: offen (Untergeschosse der Casa Imperio)
        readonly float[] _su, _sl;     // Stempel der Strassen
        readonly bool[] _belag;        // je Punkt: liegt unter einem Belag
        float[] _u1, _l1;              // Huelle von Autobahn und Wahrzeichen
        float[] _kueste;               // Abstand zum Meer in m
        readonly RioStadtplan _plan;

        public int AutobahnPunkte { get; private set; }
        public int Abgetragen { get; private set; }
        public int Aufgeschuettet { get; private set; }

        public float MinX => X0;
        public float MaxX => X0 + (NX - 1) * C;
        public float MinZ => Z0;
        public float MaxZ => Z0 + (NZ - 1) * C;

        public RioStadtplanGelaende(RioStadtplan p)
        {
            _plan = p;
            X0 = p.X0; Z0 = p.Z0;
            int f = Mathf.RoundToInt(p.Zelle / C);
            NX = (p.NX - 1) * f + 1;
            NZ = (p.NZ - 1) * f + 1;
            int n = NX * NZ;
            H = new float[n];
            Art = new byte[n];
            Beton = new bool[n];
            Loch = new bool[(NX - 1) * (NZ - 1)];
            _su = Fuellen(n, float.PositiveInfinity);
            _sl = Fuellen(n, float.NegativeInfinity);
            _belag = new bool[n];

            for (int j = 0; j < NZ; j++)
            for (int i = 0; i < NX; i++)
            {
                int pi = Mathf.Min(i / f, p.NX - 2), pj = Mathf.Min(j / f, p.NZ - 2);
                float tx = (i - pi * f) / (float)f, tz = (j - pj * f) / (float)f;
                int k0 = pj * p.NX + pi;
                float h = Bilinear(p.Hoehen, k0, p.NX, tx, tz);
                float meer = Anteil(p.Meer, k0, p.NX, tx, tz, 1);
                float lagoa = Anteil(p.Meer, k0, p.NX, tx, tz, 2);
                int k = j * NX + i;
                H[k] = h;
                Art[k] = (byte)(lagoa >= 0.5f ? 2 : meer >= 0.5f ? 1 : 0);
            }

            // Die Plan-Seite fuehrt die Lagoa als ebene Flaeche auf 2,5 m.
            // Hier bekommt sie ein Becken unter dem Wasserspiegel.
            var inLagoa = new bool[n];
            for (int k = 0; k < n; k++) inLagoa[k] = Art[k] != 2;
            var tiefe = Abstand(inLagoa, 200f);
            for (int k = 0; k < n; k++)
                if (Art[k] == 2) H[k] = Mathf.Min(H[k], 2.5f - Mathf.Min(3.5f, tiefe[k] * 0.05f));
        }

        static float[] Fuellen(int n, float v) { var a = new float[n]; for (int i = 0; i < n; i++) a[i] = v; return a; }

        static float Bilinear(float[] h, int k, int nx, float tx, float tz) =>
            Mathf.Lerp(Mathf.Lerp(h[k], h[k + 1], tx), Mathf.Lerp(h[k + nx], h[k + nx + 1], tx), tz);

        static float Anteil(byte[] m, int k, int nx, float tx, float tz, byte wert)
        {
            float a = m[k] == wert ? 1f : 0f, b = m[k + 1] == wert ? 1f : 0f;
            float c = m[k + nx] == wert ? 1f : 0f, d = m[k + nx + 1] == wert ? 1f : 0f;
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }

        // ------------------------------------------------------------------
        // Abfragen
        // ------------------------------------------------------------------

        public Vector3 Punkt(int i, int j) => new Vector3(X0 + i * C, H[j * NX + i], Z0 + j * C);

        /// <summary>Hoehe genau auf den Dreiecken des Gitters (gleiche Diagonale wie das Mesh).</summary>
        public float Hoehe(float x, float z)
        {
            float fx = Mathf.Clamp((x - X0) / C, 0f, NX - 1.0001f);
            float fz = Mathf.Clamp((z - Z0) / C, 0f, NZ - 1.0001f);
            int i = (int)fx, j = (int)fz;
            float u = fx - i, v = fz - j;
            int k = j * NX + i;
            float ha = H[k], hb = H[k + NX], hc = H[k + NX + 1], hd = H[k + 1];
            return v >= u ? ha + u * (hc - hb) + v * (hb - ha)
                          : ha + u * (hd - ha) + v * (hc - hd);
        }

        public float Hoehe(Vector2 p) => Hoehe(p.x, p.y);

        public bool IstMeer(float x, float z)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt((x - X0) / C), 0, NX - 1);
            int j = Mathf.Clamp(Mathf.RoundToInt((z - Z0) / C), 0, NZ - 1);
            return Art[j * NX + i] == 1 && H[j * NX + i] < 0.3f;
        }

        public float KuestenAbstand(float x, float z)
        {
            if (_kueste == null) return 999f;
            int i = Mathf.Clamp(Mathf.RoundToInt((x - X0) / C), 0, NX - 1);
            int j = Mathf.Clamp(Mathf.RoundToInt((z - Z0) / C), 0, NZ - 1);
            return _kueste[j * NX + i];
        }

        void Bereich(Rect r, out int i0, out int i1, out int j0, out int j1)
        {
            i0 = Mathf.Max(0, Mathf.FloorToInt((r.xMin - X0) / C));
            i1 = Mathf.Min(NX - 1, Mathf.CeilToInt((r.xMax - X0) / C));
            j0 = Mathf.Max(0, Mathf.FloorToInt((r.yMin - Z0) / C));
            j1 = Mathf.Min(NZ - 1, Mathf.CeilToInt((r.yMax - Z0) / C));
        }

        // ------------------------------------------------------------------
        // 1. Autobahn und Wahrzeichen
        // ------------------------------------------------------------------

        /// <summary>
        /// Tastet die Kollider der Autobahn von oben ab: je Rasterpunkt die
        /// tiefste nach oben zeigende Flaeche. Die Bruecke selbst bleibt, wie
        /// sie ist; nur das Gelaende richtet sich nach ihr.
        /// </summary>
        public void AutobahnUndWahrzeichen(Transform bruecke)
        {
            int n = NX * NZ;
            var su = Fuellen(n, float.PositiveInfinity);
            var sl = Fuellen(n, float.NegativeInfinity);
            var ab = Fuellen(n, float.PositiveInfinity);
            var art = new byte[n];

            if (bruecke != null)
            {
                Physics.SyncTransforms();
                foreach (var mc in bruecke.GetComponentsInChildren<Collider>(true))
                {
                    if (!mc.enabled || !mc.gameObject.activeInHierarchy) continue;
                    string gruppe = Gruppe(mc.transform, bruecke);
                    if (gruppe == "Schilder") continue;
                    byte a = gruppe == "Bruecke" ? (byte)1 : gruppe == "Pfeiler" ? (byte)3 : (byte)0;
                    var b = mc.bounds;
                    Bereich(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z), out int i0, out int i1, out int j0, out int j1);
                    for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float x = X0 + i * C, z = Z0 + j * C;
                        float y0 = b.max.y + 1f, tiefste = float.PositiveInfinity;
                        for (int it = 0; it < 16; it++)
                        {
                            var ray = new Ray(new Vector3(x, y0, z), Vector3.down);
                            if (!mc.Raycast(ray, out var hit, y0 - b.min.y + 1f)) break;
                            if (hit.normal.y > 0.5f) tiefste = hit.point.y;
                            y0 = hit.point.y - 0.02f;
                        }
                        int k = j * NX + i;
                        if (tiefste < ab[k]) { ab[k] = tiefste; art[k] = a; }
                    }
                }

                for (int j = 0; j < NZ; j++)
                for (int i = 0; i < NX; i++)
                {
                    int k = j * NX + i;
                    float y = ab[k];
                    if (float.IsInfinity(y)) continue;
                    AutobahnPunkte++;
                    if (art[k] == 1) { su[k] = Mathf.Min(su[k], y - 4f); continue; }
                    if (art[k] == 3)
                    {
                        // Pfeiler: die tiefste Flaeche ist die Oberkante des Fundaments.
                        // An Land steht es auf dem Boden, im Wasser reicht der Schaft hinab.
                        if (Art[k] != 1 || y > 1.5f) { su[k] = Mathf.Min(su[k], y - 0.3f); sl[k] = Mathf.Max(sl[k], y - 1.0f); }
                        else su[k] = Mathf.Min(su[k], y - 4f);
                        continue;
                    }
                    su[k] = Mathf.Min(su[k], y - 0.3f);
                    sl[k] = Mathf.Max(sl[k], y - 0.3f);
                    // Nachbarn: zwischen zwei Rasterpunkten darf die Kante der Fahrbahn nicht im Gras liegen
                    for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int ii = i + di, jj = j + dj;
                        if (ii < 0 || jj < 0 || ii >= NX || jj >= NZ) continue;
                        int q = jj * NX + ii;
                        su[q] = Mathf.Min(su[q], y - 0.3f);
                    }
                }
            }

            // Wahrzeichen wie auf der Plan-Seite: Hafen und Flughafen behalten
            // ihre Hoehe, alle anderen stehen auf der neuen Hoehe y.
            foreach (var e in _plan.Wahrzeichen)
            {
                if (e.Fest)
                {
                    foreach (var r in e.Ebnen) Rechteck(r, 2f, k => { su[k] = Mathf.Min(su[k], r.H); sl[k] = Mathf.Max(sl[k], r.H); });
                }
                else
                {
                    foreach (var r in e.Sperre) Rechteck(r, 4f, k => { su[k] = Mathf.Min(su[k], e.Y); sl[k] = Mathf.Max(sl[k], e.Y); });
                    foreach (var r in e.Ebnen)
                    {
                        float h = r.H + (e.Y - e.YAlt);
                        Rechteck(r, 2f, k => { su[k] = Mathf.Min(su[k], h); sl[k] = Mathf.Max(sl[k], h); });
                    }
                }
                foreach (var r in e.Loecher)
                {
                    Bereich(r.Rahmen(0f), out int i0, out int i1, out int j0, out int j1);
                    for (int j = j0; j < Mathf.Min(j1, NZ - 1); j++)
                    for (int i = i0; i < Mathf.Min(i1, NX - 1); i++)
                        if (r.Enthaelt(X0 + (i + 0.5f) * C, Z0 + (j + 0.5f) * C, 0f)) Loch[j * (NX - 1) + i] = true;
                }
            }

            Huelle(su, sl, KHang);
            _u1 = su; _l1 = sl;
            for (int k = 0; k < n; k++)
            {
                float h = H[k];
                if (_l1[k] > _u1[k]) h = (_l1[k] + _u1[k]) * 0.5f;
                else h = Mathf.Clamp(h, _l1[k], _u1[k]);
                H[k] = h;
            }
        }

        static string Gruppe(Transform t, Transform wurzel)
        {
            while (t != null && t.parent != wurzel) t = t.parent;
            return t != null ? t.name : "";
        }

        void Rechteck(RioStadtplan.Flaeche r, float rand, System.Action<int> f)
        {
            Bereich(r.Rahmen(rand), out int i0, out int i1, out int j0, out int j1);
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
                if (r.Enthaelt(X0 + i * C, Z0 + j * C, rand)) f(j * NX + i);
        }

        // ------------------------------------------------------------------
        // 2. Strassen
        // ------------------------------------------------------------------

        /// <summary>
        /// Stempelt einen geraden Abschnitt: bis <paramref name="fest"/> Meter
        /// neben der Mitte liegt das Gelaende genau unter dem Belag, bis
        /// <paramref name="band"/> hoechstens darunter. Dazu kommen alle Ecken
        /// der Zellen, die der Belag (halbe Breite <paramref name="belag"/>)
        /// beruehrt, unter den Belag: so ragt kein Dreieck durch.
        /// </summary>
        public void Stempeln(Vector2 a, Vector2 b, float ha, float hb, float fest, float band, float belag, float tiefer, bool beton,
                             bool freiA = false, bool freiB = false)
        {
            float rand = Mathf.Max(band, belag + C * 1.5f);
            var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - rand, Mathf.Min(a.y, b.y) - rand, Mathf.Max(a.x, b.x) + rand, Mathf.Max(a.y, b.y) + rand);
            Bereich(r, out int i0, out int i1, out int j0, out int j1);
            Vector2 ab = b - a;
            float l2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                var p = new Vector2(X0 + i * C, Z0 + j * C);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
                float d = Vector2.Distance(p, a + ab * t);
                if (d > band) continue;
                float h = Mathf.Lerp(ha, hb, t) - tiefer;
                int k = j * NX + i;
                if (d <= fest) { _su[k] = Mathf.Min(_su[k], h); _sl[k] = Mathf.Max(_sl[k], h); _belag[k] = true; }
                else
                {
                    // daneben: nie hoeher als der Belag, und hoechstens 1:2 abfallend,
                    // damit die Kante auch zwischen den Rasterpunkten nicht in der Luft haengt
                    _su[k] = Mathf.Min(_su[k], h);
                    _sl[k] = Mathf.Max(_sl[k], h - (d - fest) * 0.5f);
                }
                if (beton && d <= fest + 4.5f) Beton[k] = true;   // 4,5 m: auf dem 4-m-Raster sicher drei Ecken
            }

            // Zellen, die der Belag beruehrt: alle vier Ecken hoechstens auf Belaghoehe
            for (int j = j0; j < j1; j++)
            for (int i = i0; i < i1; i++)
            {
                var zelle = new Rect(X0 + i * C, Z0 + j * C, C, C);
                if (AbstandStreckeRechteck(a, b, zelle) > belag) continue;
                for (int q = 0; q < 4; q++)
                {
                    int ci = i + (q & 1), cj = j + (q >> 1);
                    var p = new Vector2(X0 + ci * C, Z0 + cj * C);
                    float tu = Vector2.Dot(p - a, ab) / l2;
                    float h = Mathf.Lerp(ha, hb, tu);
                    // Hinter einem freien Ende, das bergab laeuft, faellt das Gelaende mit dem Weg
                    // weiter (hoechstens 1 m): sonst hebt die hoehere Ecke der Zelle das Dreieck ueber das Ende
                    if ((tu > 1f && freiB && hb < ha) || (tu < 0f && freiA && ha < hb))
                        h = Mathf.Max(ha + (hb - ha) * tu, h - 1f);
                    int k = cj * NX + ci;
                    _su[k] = Mathf.Min(_su[k], h - tiefer);
                }
            }
        }

        /// <summary>
        /// Stempelt eine flache, konvexe Flaeche auf Hoehe <paramref name="h"/>
        /// (die Spitze einer Gehrung, die ueber die Abschnitte hinausragt):
        /// darin und bis <paramref name="fest"/> daneben liegt das Gelaende genau
        /// unter dem Belag, bis <paramref name="band"/> hoechstens darunter, und
        /// jede Zelle, die die Flaeche beruehrt, mit allen vier Ecken darunter.
        /// </summary>
        public void StempelnFlaeche(Vector2[] ecken, float h, float fest, float band, float tiefer, bool beton)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var e in ecken) { x0 = Mathf.Min(x0, e.x); x1 = Mathf.Max(x1, e.x); z0 = Mathf.Min(z0, e.y); z1 = Mathf.Max(z1, e.y); }
            float rand = Mathf.Max(band, C * 1.5f);
            Bereich(Rect.MinMaxRect(x0 - rand, z0 - rand, x1 + rand, z1 + rand), out int i0, out int i1, out int j0, out int j1);
            h -= tiefer;
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float d = AbstandPunktVieleck(new Vector2(X0 + i * C, Z0 + j * C), ecken);
                if (d > band) continue;
                int k = j * NX + i;
                if (d <= fest) { _su[k] = Mathf.Min(_su[k], h); _sl[k] = Mathf.Max(_sl[k], h); _belag[k] = true; }
                else { _su[k] = Mathf.Min(_su[k], h); _sl[k] = Mathf.Max(_sl[k], h - (d - fest) * 0.5f); }
                if (beton && d <= fest + 4.5f) Beton[k] = true;   // 4,5 m: auf dem 4-m-Raster sicher drei Ecken
            }
            for (int j = j0; j < j1; j++)
            for (int i = i0; i < i1; i++)
            {
                var zelle = new Rect(X0 + i * C, Z0 + j * C, C, C);
                bool trifft = AbstandPunktVieleck(zelle.center, ecken) <= 0f;
                for (int q = 0; q < ecken.Length && !trifft; q++)
                    trifft = AbstandStreckeRechteck(ecken[q], ecken[(q + 1) % ecken.Length], zelle) <= 0.01f;
                if (!trifft) continue;
                for (int q = 0; q < 4; q++)
                {
                    int k = (j + (q >> 1)) * NX + i + (q & 1);
                    _su[k] = Mathf.Min(_su[k], h);
                }
            }
        }

        /// <summary>Abstand zu einem konvexen Vieleck, 0 innen.</summary>
        static float AbstandPunktVieleck(Vector2 p, Vector2[] ecken)
        {
            int n = ecken.Length, plus = 0, minus = 0;
            float m = float.MaxValue;
            for (int q = 0; q < n; q++)
            {
                Vector2 a = ecken[q], b = ecken[(q + 1) % n];
                float kreuz = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                if (kreuz > 0f) plus++; else if (kreuz < 0f) minus++;
                m = Mathf.Min(m, AbstandPunktStrecke(p, a, b));
            }
            return plus == 0 || minus == 0 ? 0f : m;
        }

        static float AbstandPunktStrecke(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Kleinster Abstand zwischen der Strecke a-b und dem Rechteck (0, wenn sie es schneidet).</summary>
        static float AbstandStreckeRechteck(Vector2 a, Vector2 b, Rect r)
        {
            // Schneidet die Strecke das Rechteck? (Liang-Barsky)
            float t0 = 0f, t1 = 1f;
            var d = b - a;
            bool schneidet = true;
            float[] pp = { -d.x, d.x, -d.y, d.y };
            float[] qq = { a.x - r.xMin, r.xMax - a.x, a.y - r.yMin, r.yMax - a.y };
            for (int s = 0; s < 4 && schneidet; s++)
            {
                if (Mathf.Abs(pp[s]) < 1e-9f) { if (qq[s] < 0f) schneidet = false; continue; }
                float t = qq[s] / pp[s];
                if (pp[s] < 0f) { if (t > t1) schneidet = false; else if (t > t0) t0 = t; }
                else { if (t < t0) schneidet = false; else if (t < t1) t1 = t; }
            }
            if (schneidet) return 0f;
            float m = float.MaxValue;
            foreach (var p in new[] { a, b })
            {
                float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax), dz = Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax);
                m = Mathf.Min(m, Mathf.Sqrt(dx * dx + dz * dz));
            }
            m = Mathf.Min(m, AbstandPunktStrecke(new Vector2(r.xMin, r.yMin), a, b));
            m = Mathf.Min(m, AbstandPunktStrecke(new Vector2(r.xMax, r.yMin), a, b));
            m = Mathf.Min(m, AbstandPunktStrecke(new Vector2(r.xMin, r.yMax), a, b));
            m = Mathf.Min(m, AbstandPunktStrecke(new Vector2(r.xMax, r.yMax), a, b));
            return m;
        }

        /// <summary>Betonboden zwischen den Punkten (Hausmitten einer Favela): ein Gitterpunkt wird Beton, wenn in
        /// <paramref name="r"/> Metern auf zwei gegenueberliegenden Seiten ein Haus steht. So schliessen sich auch
        /// grosse Luecken innen, ohne dass der Beton ueber den Rand der Favela hinauswaechst.</summary>
        public int BetonZwischen(List<Vector2> punkte, float r)
        {
            var zellen = new Dictionary<long, List<Vector2>>();
            long Schl(int i, int j) => ((long)i << 32) ^ (uint)j;
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            foreach (var p in punkte)
            {
                var k = Schl(Mathf.FloorToInt(p.x / r), Mathf.FloorToInt(p.y / r));
                if (!zellen.TryGetValue(k, out var l)) zellen[k] = l = new List<Vector2>();
                l.Add(p);
                x0 = Mathf.Min(x0, p.x); z0 = Mathf.Min(z0, p.y); x1 = Mathf.Max(x1, p.x); z1 = Mathf.Max(z1, p.y);
            }
            if (punkte.Count == 0) return 0;
            Bereich(Rect.MinMaxRect(x0, z0, x1, z1), out int i0, out int i1, out int j0, out int j1);
            int n = 0; var nah = new List<Vector2>();
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                int k = j * NX + i; if (Beton[k]) continue;
                var q = new Vector2(X0 + i * C, Z0 + j * C);
                int ci = Mathf.FloorToInt(q.x / r), cj = Mathf.FloorToInt(q.y / r);
                nah.Clear();
                for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++)
                    if (zellen.TryGetValue(Schl(ci + di, cj + dj), out var l)) foreach (var p in l) if ((p - q).sqrMagnitude < r * r) nah.Add((p - q).normalized);
                bool gegen = false;
                for (int a = 0; a < nah.Count && !gegen; a++) for (int b = a + 1; b < nah.Count; b++) if (Vector2.Dot(nah[a], nah[b]) < -0.5f) { gegen = true; break; }
                if (gegen) { Beton[k] = true; n++; }
            }
            return n;
        }

        /// <summary>
        /// Obergrenze fuer das Gelaende in einem gedrehten Rechteck (Haus am Hang: darunter hoechstens <paramref name="hMax"/>).
        /// Wo ein Weg das Gelaende hoeher haelt, bleibt es. Gibt zurueck, wie viele Punkte dadurch tiefer kommen.
        /// </summary>
        public int Deckel(Vector2 mitte, Vector2 halb, float yaw, float hMax)
        {
            float rad = yaw * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            float ex = Mathf.Abs(halb.x * c) + Mathf.Abs(halb.y * s), ez = Mathf.Abs(halb.x * s) + Mathf.Abs(halb.y * c);
            Bereich(Rect.MinMaxRect(mitte.x - ex, mitte.y - ez, mitte.x + ex, mitte.y + ez), out int i0, out int i1, out int j0, out int j1);
            int n = 0;
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float dx = X0 + i * C - mitte.x, dz = Z0 + j * C - mitte.y;
                float lx = dx * c - dz * s, lz = dx * s + dz * c;
                int k = j * NX + i;
                if (Mathf.Abs(lx) > halb.x || Mathf.Abs(lz) > halb.y || _sl[k] > hMax) continue;
                if (H[k] > hMax && _su[k] > hMax) n++;
                _su[k] = Mathf.Min(_su[k], hMax);
            }
            return n;
        }

        /// <summary>Untergrenze fuer das Gelaende in einem gedrehten Rechteck (Vorplatz vor einer Tuer). Wo ein Weg es tiefer haelt, bleibt es.</summary>
        public void Mindest(Vector2 mitte, Vector2 halb, float yaw, float hMin)
        {
            float rad = yaw * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            float ex = Mathf.Abs(halb.x * c) + Mathf.Abs(halb.y * s), ez = Mathf.Abs(halb.x * s) + Mathf.Abs(halb.y * c);
            Bereich(Rect.MinMaxRect(mitte.x - ex, mitte.y - ez, mitte.x + ex, mitte.y + ez), out int i0, out int i1, out int j0, out int j1);
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float dx = X0 + i * C - mitte.x, dz = Z0 + j * C - mitte.y;
                float lx = dx * c - dz * s, lz = dx * s + dz * c;
                int k = j * NX + i;
                if (Mathf.Abs(lx) > halb.x || Mathf.Abs(lz) > halb.y || _su[k] < hMin) continue;
                _sl[k] = Mathf.Max(_sl[k], hMin);
            }
        }

        public void BetonFlaeche(Vector2 mitte, Vector2 halb, float yaw)
        {
            float rad = yaw * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            float ex = Mathf.Abs(halb.x * c) + Mathf.Abs(halb.y * s), ez = Mathf.Abs(halb.x * s) + Mathf.Abs(halb.y * c);
            Bereich(Rect.MinMaxRect(mitte.x - ex, mitte.y - ez, mitte.x + ex, mitte.y + ez), out int i0, out int i1, out int j0, out int j1);
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float dx = X0 + i * C - mitte.x, dz = Z0 + j * C - mitte.y;
                float lx = dx * c - dz * s, lz = dx * s + dz * c;
                if (Mathf.Abs(lx) <= halb.x && Mathf.Abs(lz) <= halb.y) Beton[j * NX + i] = true;
            }
        }

        /// <summary>Strassen einrechnen, danach ist das Gelaende fertig.</summary>
        public void Fertig()
        {
            int n = NX * NZ;
            var u2 = (float[])_su.Clone();
            var l2 = (float[])_sl.Clone();
            Huelle(u2, l2, KStrasse);
            for (int k = 0; k < n; k++)
            {
                float h0 = H[k], h = h0;
                if (l2[k] > u2[k]) h = u2[k];
                else h = Mathf.Clamp(h, l2[k], u2[k]);
                if (_u1 != null)
                {
                    h = Mathf.Min(h, _u1[k]);
                    if (h < _l1[k] && _l1[k] <= u2[k]) h = _l1[k];
                }
                if (h < h0 - 0.01f) Abgetragen++;
                else if (h > h0 + 0.01f) Aufgeschuettet++;
                H[k] = h;
                if (Art[k] == 1 && h > 0.3f) Art[k] = 0;
            }

            var meer = new bool[n];
            for (int k = 0; k < n; k++) meer[k] = Art[k] == 1 && H[k] < 0f;
            _kueste = Abstand(meer, 150f);
        }

        // ------------------------------------------------------------------
        // Rechenhilfen
        // ------------------------------------------------------------------

        /// <summary>
        /// Lipschitz-Huelle in zwei Durchgaengen (Chamfer): U = min(U_q + k·d),
        /// L = max(L_q - k·d). Gleich wie auf der Plan-Seite, nur im 4-m-Raster.
        /// </summary>
        void Huelle(float[] u, float[] l, float k)
        {
            float k1 = k * C, k2 = k * C * 1.41421356f;
            for (int j = 0; j < NZ; j++)
            for (int i = 0; i < NX; i++)
            {
                int q = j * NX + i;
                float uu = u[q], ll = l[q];
                if (i > 0) Nb(u, l, q - 1, k1, ref uu, ref ll);
                if (j > 0)
                {
                    Nb(u, l, q - NX, k1, ref uu, ref ll);
                    if (i > 0) Nb(u, l, q - NX - 1, k2, ref uu, ref ll);
                    if (i < NX - 1) Nb(u, l, q - NX + 1, k2, ref uu, ref ll);
                }
                u[q] = uu; l[q] = ll;
            }
            for (int j = NZ - 1; j >= 0; j--)
            for (int i = NX - 1; i >= 0; i--)
            {
                int q = j * NX + i;
                float uu = u[q], ll = l[q];
                if (i < NX - 1) Nb(u, l, q + 1, k1, ref uu, ref ll);
                if (j < NZ - 1)
                {
                    Nb(u, l, q + NX, k1, ref uu, ref ll);
                    if (i < NX - 1) Nb(u, l, q + NX + 1, k2, ref uu, ref ll);
                    if (i > 0) Nb(u, l, q + NX - 1, k2, ref uu, ref ll);
                }
                u[q] = uu; l[q] = ll;
            }
        }

        static void Nb(float[] u, float[] l, int q, float w, ref float uu, ref float ll)
        {
            if (u[q] + w < uu) uu = u[q] + w;
            if (l[q] - w > ll) ll = l[q] - w;
        }

        /// <summary>Abstand in Metern zum naechsten Quellpunkt, gedeckelt.</summary>
        float[] Abstand(bool[] quelle, float max)
        {
            int n = NX * NZ;
            var d = new float[n];
            for (int k = 0; k < n; k++) d[k] = quelle[k] ? 0f : max;
            float k1 = C, k2 = C * 1.41421356f;
            for (int j = 0; j < NZ; j++)
            for (int i = 0; i < NX; i++)
            {
                int q = j * NX + i;
                float v = d[q];
                if (i > 0) v = Mathf.Min(v, d[q - 1] + k1);
                if (j > 0)
                {
                    v = Mathf.Min(v, d[q - NX] + k1);
                    if (i > 0) v = Mathf.Min(v, d[q - NX - 1] + k2);
                    if (i < NX - 1) v = Mathf.Min(v, d[q - NX + 1] + k2);
                }
                d[q] = v;
            }
            for (int j = NZ - 1; j >= 0; j--)
            for (int i = NX - 1; i >= 0; i--)
            {
                int q = j * NX + i;
                float v = d[q];
                if (i < NX - 1) v = Mathf.Min(v, d[q + 1] + k1);
                if (j < NZ - 1)
                {
                    v = Mathf.Min(v, d[q + NX] + k1);
                    if (i < NX - 1) v = Mathf.Min(v, d[q + NX + 1] + k2);
                    if (i > 0) v = Mathf.Min(v, d[q + NX - 1] + k2);
                }
                d[q] = Mathf.Min(v, max);
            }
            return d;
        }

        // ------------------------------------------------------------------
        // 3. Gitter in die Szene
        // ------------------------------------------------------------------

        public struct Stoffe { public Material Gras, Sand, Fels, Boden, Beton, Strasse; }

        enum Klasse { Gras, Sand, Fels, Boden, Beton, Strasse }

        /// <summary>Liegt der Punkt unter einem Strassenbelag (gestempelt)?</summary>
        public bool UnterBelag(int k) => _belag[k];

        Klasse Einteilen(int a, int b, int c, int d, float zelle, bool grob)
        {
            float ha = H[a], hb = H[b], hc = H[c], hd = H[d];
            float avg = (ha + hb + hc + hd) * 0.25f;
            float span = Mathf.Max(Mathf.Max(ha, hb), Mathf.Max(hc, hd)) - Mathf.Min(Mathf.Min(ha, hb), Mathf.Min(hc, hd));
            int meer = (Art[a] == 1 ? 1 : 0) + (Art[b] == 1 ? 1 : 0) + (Art[c] == 1 ? 1 : 0) + (Art[d] == 1 ? 1 : 0);
            int lagoa = (Art[a] == 2 ? 1 : 0) + (Art[b] == 2 ? 1 : 0) + (Art[c] == 2 ? 1 : 0) + (Art[d] == 2 ? 1 : 0);
            int beton = (Beton[a] ? 1 : 0) + (Beton[b] ? 1 : 0) + (Beton[c] ? 1 : 0) + (Beton[d] ? 1 : 0);
            if (meer == 4 || avg < -0.3f) return Klasse.Boden;
            if (lagoa >= 2 && avg < SeeSpiegel - 0.2f) return Klasse.Boden;
            // In der Ferne fehlen die Strassen (sie haengen an der feinen Stufe):
            // dort traegt das grobe Gitter ihre Farbe, damit die Stadt lesbar bleibt.
            if (grob && (UnterBelag(a) ? 1 : 0) + (UnterBelag(b) ? 1 : 0) + (UnterBelag(c) ? 1 : 0) + (UnterBelag(d) ? 1 : 0) >= 3) return Klasse.Strasse;
            if (beton >= 3) return Klasse.Beton;
            float kueste = Mathf.Min(Mathf.Min(_kueste[a], _kueste[b]), Mathf.Min(_kueste[c], _kueste[d]));
            if (avg < 2.8f && kueste < 70f) return Klasse.Sand;
            if (span / zelle > 0.8f || avg > 160f) return Klasse.Fels;
            return Klasse.Gras;
        }

        static Material Stoff(Klasse k, Stoffe s) =>
            k == Klasse.Sand ? s.Sand : k == Klasse.Fels ? s.Fels : k == Klasse.Boden ? s.Boden :
            k == Klasse.Beton ? s.Beton : k == Klasse.Strasse ? s.Strasse : s.Gras;

        Vector3 Normale(int i, int j)
        {
            int i0 = Mathf.Max(0, i - 1), i1 = Mathf.Min(NX - 1, i + 1), j0 = Mathf.Max(0, j - 1), j1 = Mathf.Min(NZ - 1, j + 1);
            float dx = (H[j * NX + i1] - H[j * NX + i0]) / ((i1 - i0) * C);
            float dz = (H[j1 * NX + i] - H[j0 * NX + i]) / ((j1 - j0) * C);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        /// <summary>Kachel (256 m) eines Punktes, gleiche Einteilung wie die Gelaende-Stuecke.</summary>
        public void Kachel(Vector3 p, out int cx, out int cz)
        {
            cx = Mathf.Clamp(Mathf.FloorToInt((p.x - X0) / (Chunk * C)), 0, (NX - 2) / Chunk);
            cz = Mathf.Clamp(Mathf.FloorToInt((p.z - Z0) / (Chunk * C)), 0, (NZ - 2) / Chunk);
        }

        /// <summary>
        /// Legt die Gelaende-Stuecke an: an Land je 256 m ein feines (4 m) und
        /// ein grobes (16 m) Gitter mit Umschaltung nach Entfernung, im Meer
        /// nur das grobe. <paramref name="strasse"/> haengt den Belag der Kachel
        /// an (gleiche Umschaltung wie das feine Gitter). Liefert die Dreiecke.
        /// </summary>
        public int InSzene(Transform eltern, RioAblage ablage, Stoffe s, System.Func<int, int, Transform, Renderer> strasse)
        {
            int cxN = (NX - 2) / Chunk + 1, czN = (NZ - 2) / Chunk + 1, dreiecke = 0;
            for (int cz = 0; cz < czN; cz++)
            for (int cx = 0; cx < cxN; cx++)
            {
                int i0 = cx * Chunk, i1 = Mathf.Min(i0 + Chunk, NX - 1);
                int j0 = cz * Chunk, j1 = Mathf.Min(j0 + Chunk, NZ - 1);
                bool land = false;
                for (int j = j0; j <= j1 && !land; j++)
                for (int i = i0; i <= i1; i++)
                    if (H[j * NX + i] > -1.5f) { land = true; break; }

                var go = new GameObject($"G_{cx}_{cz}");
                go.transform.SetParent(eltern, false);
                var grob = Gitter(i0, i1, j0, j1, 4, s, out int dg, out var mg);
                grob.name = go.name + "_fern";
                ablage.Ablegen(grob);
                var belag = strasse?.Invoke(cx, cz, go.transform);

                if (land || belag != null)
                {
                    var fein = Gitter(i0, i1, j0, j1, 1, s, out int df, out var mf);
                    fein.name = go.name + "_nah";
                    ablage.Ablegen(fein);
                    var nah = RioSzene.Teil(go.transform, "Nah", fein, mf, true).GetComponent<Renderer>();
                    var fern = RioSzene.Teil(go.transform, "Fern", grob, mg, false).GetComponent<Renderer>();
                    var lg = go.AddComponent<LODGroup>();
                    lg.SetLODs(new[]
                    {
                        new LOD(0.3f, belag != null ? new[] { nah, belag } : new[] { nah }),
                        new LOD(0f, new[] { fern })
                    });
                    lg.RecalculateBounds();
                    dreiecke += df;
                }
                else
                {
                    RioSzene.Teil(go.transform, "Fern", grob, mg, true);
                    dreiecke += dg;
                }
            }
            return dreiecke;
        }

        Mesh Gitter(int i0, int i1, int j0, int j1, int schritt, Stoffe s, out int dreiecke, out Material[] mats)
        {
            var e = new RioEimer { N = new List<Vector3>() };
            int nx = (i1 - i0) / schritt + 1, nz = (j1 - j0) / schritt + 1;
            var idx = new int[nx * nz];
            for (int b = 0; b < nz; b++)
            for (int a = 0; a < nx; a++)
            {
                int i = i0 + a * schritt, j = j0 + b * schritt;
                idx[b * nx + a] = e.Punkt(Punkt(i, j));
                e.N.Add(Normale(i, j));
            }
            for (int b = 0; b < nz - 1; b++)
            for (int a = 0; a < nx - 1; a++)
            {
                int i = i0 + a * schritt, j = j0 + b * schritt;
                if (Offen(i, j, schritt)) continue;
                int ka = j * NX + i, kb = (j + schritt) * NX + i, kc = (j + schritt) * NX + i + schritt, kd = j * NX + i + schritt;
                var m = Stoff(Einteilen(ka, kb, kc, kd, schritt * C, schritt > 1), s);
                e.Viereck(m, idx[b * nx + a], idx[(b + 1) * nx + a], idx[(b + 1) * nx + a + 1], idx[b * nx + a + 1]);
            }

            // Schuerze am Rand: verdeckt Spalten zum Nachbarn, wenn der gerade
            // die andere Stufe zeigt
            float tief = schritt == 1 ? 2f : 4f;
            void Kante(int a0, int b0, int a1, int b1, Vector3 nach)
            {
                int i = i0 + a0 * schritt, j = j0 + b0 * schritt, ii = i0 + a1 * schritt, jj = j0 + b1 * schritt;
                Vector3 p = Punkt(i, j), q = Punkt(ii, jj);
                int ip = e.Punkt(p), iq = e.Punkt(q), iq2 = e.Punkt(q + Vector3.down * tief), ip2 = e.Punkt(p + Vector3.down * tief);
                for (int r = 0; r < 4; r++) e.N.Add(nach);
                float avg = (p.y + q.y) * 0.5f;
                e.Viereck(avg < -0.3f ? s.Boden : s.Fels, ip, iq, iq2, ip2, nach);
            }
            for (int a = 0; a < nx - 1; a++) { Kante(a, 0, a + 1, 0, Vector3.back); Kante(a, nz - 1, a + 1, nz - 1, Vector3.forward); }
            for (int b = 0; b < nz - 1; b++) { Kante(0, b, 0, b + 1, Vector3.left); Kante(nx - 1, b, nx - 1, b + 1, Vector3.right); }

            dreiecke = e.Dreiecke;
            var mesh = e.Bauen("Gelaende", out mats);
            return mesh;
        }

        bool Offen(int i, int j, int schritt)
        {
            for (int b = 0; b < schritt; b++)
            for (int a = 0; a < schritt; a++)
            {
                int ii = i + a, jj = j + b;
                if (ii < NX - 1 && jj < NZ - 1 && Loch[jj * (NX - 1) + ii]) return true;
            }
            return false;
        }

        /// <summary>Wasserflaeche der Lagoa auf dem Seespiegel, aus den Zellen der Plan-Seite.</summary>
        public Mesh Lagoa(Material see)
        {
            var e = new RioEimer { N = new List<Vector3>() };
            var p = _plan;
            var idx = new Dictionary<int, int>();
            int Ecke(int i, int j)
            {
                int k = j * p.NX + i;
                if (!idx.TryGetValue(k, out int v))
                {
                    v = e.Punkt(new Vector3(p.X0 + i * p.Zelle, SeeSpiegel, p.Z0 + j * p.Zelle));
                    e.N.Add(Vector3.up);
                    idx[k] = v;
                }
                return v;
            }
            Material m = see;
            for (int j = 0; j < p.NZ - 1; j++)
            for (int i = 0; i < p.NX - 1; i++)
            {
                int k = j * p.NX + i;
                bool wasser = p.Meer[k] == 2 || p.Meer[k + 1] == 2 || p.Meer[k + p.NX] == 2 || p.Meer[k + p.NX + 1] == 2;
                if (!wasser) continue;
                e.Viereck(m, Ecke(i, j), Ecke(i, j + 1), Ecke(i + 1, j + 1), Ecke(i + 1, j));
            }
            if (e.Leer) return null;
            return e.Bauen("Lagoa", out _);
        }
    }
}
