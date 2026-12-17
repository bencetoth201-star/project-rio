using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Rio.WorldGen
{
    /// <summary>
    /// Der Export der Plan-Seite "Rio Stadtplan neu" (Format rio-stadtplan/3):
    /// Gelaende im 16-m-Raster, Haeuser, Wege, die Teile aus dem
    /// Gassen-Baukasten und die neuen Hoehen der Wahrzeichen. Liest nur,
    /// rechnet nichts. Format 2 (ohne Gassenteile) wird noch gelesen.
    /// </summary>
    public sealed class RioStadtplan
    {
        public const string Format = "rio-stadtplan/3";
        const string FormatAlt = "rio-stadtplan/2";

        public struct Haus
        {
            public string Modell;
            public float X, Z, Y, Yaw, Breite, Tiefe, Gefaelle;
            public int Stufe, Viertel, Weg;
            public bool Favela, Passt;
        }

        public struct Weg
        {
            public string Art;
            public Vector3 A, B;      // x, Hoehe, z
            public float Breite;
            public bool NurFuss, Bruecke;
            public int Stufe;
            public int Teil;          // Index in Gassenteile; -1 Stadtstrasse, -2 Gassenweg ohne Teil
            public bool Anschluss;    // Verbindung Strassenmitte -> Uebergangsteil, nur fuers Wegenetz
            public bool IstGasse => Teil != -1;
        }

        /// <summary>Ein Teil aus dem Gassen-Baukasten: Eingangsanker in Weltkoordinaten.</summary>
        public struct Gassenteil
        {
            public string Teil;       // Kennung, z. B. V01, L06, Ü02
            public float X, Z, Y;     // Eingangsanker (Weghoehe)
            public float Yaw;         // Laufrichtung in das Teil hinein, 0 = +z
            public float Skala;       // Streckung der Laenge (nur dehnbare Teile)
            public int Seite;         // 1 links herum, -1 rechts herum
            public bool Abwaerts;     // Treppe, Rampe oder Steigung geht vom Eingang nach unten
            public int Favela;
            public float Hub;         // zusaetzlicher Anstieg ueber die Laenge (Rest-Hoehe beim Anschluss, als leichte Neigung)
        }

        /// <summary>Ein Teil des Baukastens, wie die Plan-Seite es kennt.</summary>
        public sealed class Bauteil
        {
            public string Gruppe, Name, Datei;
            public float Breite, Laenge, Wegbreite;
            public bool Dehnbar;
            public readonly List<Vector4> Ausgaenge = new List<Vector4>();   // vor, links, Hoehe, Drehung (Grad), links herum notiert
        }

        /// <summary>Gedrehtes Rechteck, wie die Plan-Seite es schreibt.</summary>
        public sealed class Flaeche
        {
            public float X, Z, W, D, Yaw, H;

            public bool Enthaelt(float x, float z, float rand)
            {
                float rad = Yaw * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
                float dx = x - X, dz = z - Z;
                float lx = dx * c - dz * s, lz = dx * s + dz * c;
                return Mathf.Abs(lx) <= W * 0.5f + rand && Mathf.Abs(lz) <= D * 0.5f + rand;
            }

            /// <summary>Achsenparalleler Rahmen um das gedrehte Rechteck.</summary>
            public Rect Rahmen(float rand)
            {
                float rad = Yaw * Mathf.Deg2Rad, c = Mathf.Abs(Mathf.Cos(rad)), s = Mathf.Abs(Mathf.Sin(rad));
                float ex = (W * c + D * s) * 0.5f + rand, ez = (W * s + D * c) * 0.5f + rand;
                return Rect.MinMaxRect(X - ex, Z - ez, X + ex, Z + ez);
            }
        }

        public sealed class Marke
        {
            public string Name, Art;
            public float Y, YAlt;
            public readonly List<Flaeche> Sperre = new List<Flaeche>();
            public readonly List<Flaeche> Ebnen = new List<Flaeche>();
            public readonly List<Flaeche> Loecher = new List<Flaeche>();
            public bool Fest => Art == "fest";
        }

        public int Seed;
        public float X0, Z0, Zelle;
        public int NX, NZ;
        public float[] Hoehen;
        public byte[] Meer;
        public string[] Viertel;
        public Haus[] Haeuser;
        public Weg[] Wege;
        public Gassenteil[] Gassenteile = new Gassenteil[0];
        public readonly Dictionary<string, Bauteil> Baukasten = new Dictionary<string, Bauteil>();
        public readonly List<Marke> Wahrzeichen = new List<Marke>();

        public static RioStadtplan Laden(string pfad)
        {
            if (!File.Exists(pfad)) throw new FileNotFoundException("Stadtplan fehlt", pfad);
            if (!(Json.Lesen(File.ReadAllText(pfad)) is Dictionary<string, object> w))
                throw new Exception("Stadtplan: kein JSON-Objekt in " + pfad);

            string format = w.TryGetValue("format", out var f) ? f as string : null;
            if (format != Format && format != FormatAlt)
                throw new Exception($"Stadtplan: Format {format ?? "?"}, erwartet {Format}. Bitte auf der Plan-Seite neu exportieren.");

            var p = new RioStadtplan { Seed = I(w["seed"]) };

            var g = (Dictionary<string, object>)w["gelaende"];
            p.X0 = F(g["x0"]); p.Z0 = F(g["z0"]); p.Zelle = F(g["zelle"]);
            p.NX = I(g["nx"]); p.NZ = I(g["nz"]);
            var h = (List<object>)g["hoehen"];
            var m = (List<object>)g["meer"];
            if (h.Count != p.NX * p.NZ || m.Count != h.Count)
                throw new Exception($"Stadtplan: Gelaende hat {h.Count} Werte, erwartet {p.NX * p.NZ}");
            p.Hoehen = new float[h.Count];
            p.Meer = new byte[m.Count];
            for (int i = 0; i < h.Count; i++) p.Hoehen[i] = F(h[i]);
            for (int i = 0; i < m.Count; i++) p.Meer[i] = (byte)I(m[i]);

            var vi = (List<object>)w["viertel"];
            p.Viertel = new string[vi.Count];
            for (int i = 0; i < vi.Count; i++) p.Viertel[i] = vi[i] as string ?? "";

            var hs = (List<object>)((Dictionary<string, object>)w["haeuser"])["daten"];
            p.Haeuser = new Haus[hs.Count];
            for (int i = 0; i < hs.Count; i++)
            {
                var r = (List<object>)hs[i];
                p.Haeuser[i] = new Haus
                {
                    Modell = (string)r[0], X = F(r[1]), Z = F(r[2]), Y = F(r[3]), Yaw = F(r[4]),
                    Breite = F(r[5]), Tiefe = F(r[6]), Gefaelle = F(r[7]),
                    Stufe = I(r[8]), Viertel = I(r[9]), Favela = I(r[10]) != 0, Passt = I(r[11]) != 0,
                    Weg = r.Count > 12 && r[12] is double d ? (int)d : -1
                };
            }

            var ws = (List<object>)((Dictionary<string, object>)w["wege"])["daten"];
            p.Wege = new Weg[ws.Count];
            for (int i = 0; i < ws.Count; i++)
            {
                var r = (List<object>)ws[i];
                p.Wege[i] = new Weg
                {
                    Art = (string)r[0],
                    A = new Vector3(F(r[1]), F(r[3]), F(r[2])),
                    B = new Vector3(F(r[4]), F(r[6]), F(r[5])),
                    Breite = F(r[7]), NurFuss = I(r[8]) != 0, Stufe = I(r[9]), Bruecke = I(r[10]) != 0,
                    Teil = r.Count > 11 ? I(r[11]) : -1, Anschluss = r.Count > 12 && I(r[12]) != 0
                };
            }

            if (w.TryGetValue("gassenteile", out var gt) && gt is Dictionary<string, object> gd && gd["daten"] is List<object> gl)
            {
                p.Gassenteile = new Gassenteil[gl.Count];
                for (int i = 0; i < gl.Count; i++)
                {
                    var r = (List<object>)gl[i];
                    p.Gassenteile[i] = new Gassenteil
                    {
                        Teil = (string)r[0], X = F(r[1]), Z = F(r[2]), Y = F(r[3]), Yaw = F(r[4]),
                        Skala = F(r[5]), Seite = I(r[6]) < 0 ? -1 : 1, Abwaerts = I(r[7]) != 0, Favela = I(r[8]), Hub = r.Count > 10 ? F(r[10]) : 0f
                    };
                }
            }
            if (w.TryGetValue("baukasten", out var bk) && bk is Dictionary<string, object> bd)
                foreach (var kv in bd)
                {
                    var d = (Dictionary<string, object>)kv.Value;
                    var kachel = (List<object>)d["kachel"];
                    var t = new Bauteil
                    {
                        Gruppe = d["gruppe"] as string, Name = d["name"] as string, Datei = d["datei"] as string,
                        Breite = F(kachel[0]), Laenge = F(kachel[1]), Wegbreite = F(d["wegbreite"]),
                        Dehnbar = d.TryGetValue("dehnbar", out var dh) && dh is bool b && b
                    };
                    foreach (var o in (List<object>)d["ausgaenge"])
                    {
                        var a = (List<object>)o;
                        t.Ausgaenge.Add(new Vector4(F(a[0]), F(a[1]), F(a[2]), F(a[3])));
                    }
                    p.Baukasten[kv.Key] = t;
                }

            if (w.TryGetValue("wahrzeichenUnity", out var wz) && wz is List<object> liste)
                foreach (var o in liste)
                {
                    var d = (Dictionary<string, object>)o;
                    var e = new Marke
                    {
                        Name = d["name"] as string, Art = d["art"] as string,
                        Y = F(d["y"]), YAlt = F(d["yAlt"])
                    };
                    Flaechen(d, "sperre", e.Sperre);
                    Flaechen(d, "ebnen", e.Ebnen);
                    Flaechen(d, "loecher", e.Loecher);
                    p.Wahrzeichen.Add(e);
                }

            return p;
        }

        static void Flaechen(Dictionary<string, object> d, string key, List<Flaeche> ziel)
        {
            if (!d.TryGetValue(key, out var o) || !(o is List<object> l)) return;
            foreach (var x in l)
            {
                if (!(x is Dictionary<string, object> r)) continue;
                ziel.Add(new Flaeche
                {
                    X = F(r["x"]), Z = F(r["z"]), W = F(r["w"]), D = F(r["d"]),
                    Yaw = r.TryGetValue("yaw", out var y) ? F(y) : 0f,
                    H = r.TryGetValue("h", out var hh) ? F(hh) : 0f
                });
            }
        }

        static float F(object o) => o is double d ? (float)d : 0f;
        static int I(object o) => o is double d ? (int)Math.Round(d) : 0;

        /// <summary>Kleiner JSON-Leser: Objekte, Listen, Zahlen (double), Texte, true/false/null.</summary>
        static class Json
        {
            public static object Lesen(string s)
            {
                int i = 0;
                return Wert(s, ref i);
            }

            static void Leer(string s, ref int i)
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == '\n' || s[i] == '\r' || s[i] == '\t')) i++;
            }

            static object Wert(string s, ref int i)
            {
                Leer(s, ref i);
                char c = s[i];
                if (c == '{')
                {
                    i++;
                    var d = new Dictionary<string, object>();
                    Leer(s, ref i);
                    if (s[i] == '}') { i++; return d; }
                    while (true)
                    {
                        Leer(s, ref i);
                        string k = Text(s, ref i);
                        Leer(s, ref i);
                        i++; // :
                        d[k] = Wert(s, ref i);
                        Leer(s, ref i);
                        if (s[i] == ',') { i++; continue; }
                        i++; // }
                        return d;
                    }
                }
                if (c == '[')
                {
                    i++;
                    var l = new List<object>();
                    Leer(s, ref i);
                    if (s[i] == ']') { i++; return l; }
                    while (true)
                    {
                        l.Add(Wert(s, ref i));
                        Leer(s, ref i);
                        if (s[i] == ',') { i++; continue; }
                        i++; // ]
                        return l;
                    }
                }
                if (c == '"') return Text(s, ref i);
                if (c == 't') { i += 4; return true; }
                if (c == 'f') { i += 5; return false; }
                if (c == 'n') { i += 4; return null; }

                int st = i;
                while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                return double.Parse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            static string Text(string s, ref int i)
            {
                i++; // "
                var sb = new StringBuilder();
                while (s[i] != '"')
                {
                    if (s[i] == '\\')
                    {
                        i++;
                        char e = s[i];
                        if (e == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                        else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'r' ? '\r' : e == 'b' ? '\b' : e == 'f' ? '\f' : e);
                    }
                    else sb.Append(s[i]);
                    i++;
                }
                i++; // "
                return sb.ToString();
            }
        }
    }
}
