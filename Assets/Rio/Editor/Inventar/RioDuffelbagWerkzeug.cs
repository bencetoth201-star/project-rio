using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Rio.Inventar
{
    /// <summary>
    /// Baut das Duffelbag-Modell neu: Low-Poly-Mesh (rund 4k Dreiecke) mit
    /// sauberen UVs, zwei Materialien (URP/Lit) und selbst gerechneten
    /// Texturen, und speichert es ins bestehende Prefab (gleiche GUID, die
    /// Verweise bleiben).
    ///
    /// Form: liegende Tasche, 0,72 m lang, flacher Boden, runde Seiten-
    /// kappen mit Paspel, zwei braune Gurte rundherum, die oben in zwei
    /// Tragegriffe mit Leder-Griffmanschette uebergehen, Reissverschluss
    /// oben mit Zipper, D-Ringe an den Kappen, Aufnaeher an der Seite.
    /// Der Stoff ist an den Enden in Falten gezogen und unter den Gurten
    /// leicht eingeschnuert.
    ///
    /// Texturen (alles im Code gerechnet, keine fremden Assets):
    /// - Stoff 1024: dunkelgruenes Cordura (Korbbindung), Naehte mit
    ///   Stichen, Abrieb an Kanten und Boden, etwas Schmutz unten;
    ///   Glaette im Alpha. Normal Map aus Bindung, Naehten und Knittern.
    /// - Gurt-Atlas 512: Gurtband (Erdbraun, gerippt, mit Kasten-Kreuz-
    ///   Naht), Reissverschluss (schwarzes Band, Metallzaehne), Leder,
    ///   Paspel, Metall, Aufnaeher (Sand, Gruen). Normal Map und Maske
    ///   (R Metall, A Glaette).
    /// Import: hoechstens 1024 bzw. 512, komprimiert, Android ASTC.
    ///
    /// Menue Tools/Rio/Duffelbag bauen.
    /// </summary>
    public static class RioDuffelbagWerkzeug
    {
        const string PrefabPfad = "Assets/Rio/Prefabs/Inventar/Duffelbag.prefab";
        const string MatStoff = "Assets/Rio/Materialien/Inventar/Duffelbag_Stoff.mat";
        const string MatGurt = "Assets/Rio/Materialien/Inventar/Duffelbag_Griff.mat";
        const string TexOrdner = "Assets/Rio/Bilder/Inventar";
        const string ModellOrdner = "Assets/Rio/Modelle/Inventar";
        const string MeshPfad = ModellOrdner + "/Duffelbag_Mesh.asset";

        // ---- Masse (Meter)
        const float L = 0.72f;          // Laenge (x)
        const float A = 0.185f;         // halbe Tiefe (z)
        const float Bh = 0.165f;        // halbe Hoehe (y), Boden bei y = 0
        const float GurtX = 0.17f;      // Gurte bei x = +-GurtX
        const float GurtBreite = 0.042f;
        const float GriffHoehe = 0.125f;

        // ---- UV-Bereiche
        const float VK = 0.68f;         // Stoff: Koerper v 0..VK, darueber die Kappen
        static readonly Vector2 KappeA = new Vector2(0.165f, 0.845f), KappeB = new Vector2(0.5f, 0.845f);
        const float KappeK = 0.83f;     // Meter -> UV in den Kappen
        static readonly Vector2[] Kappen = { KappeA, KappeB };

        [MenuItem("Tools/Rio/Duffelbag bauen", priority = 43)]
        public static void Bauen()
        {
            Ordner(TexOrdner);
            Ordner(ModellOrdner);

            // Texturen
            var stoff = StoffMalen(1024);
            var gurt = GurtMalen(512);
            string sF = TexOrdner + "/Duffelbag_Stoff_Farbe.png", sN = TexOrdner + "/Duffelbag_Stoff_Normal.png";
            string gF = TexOrdner + "/Duffelbag_Gurt_Farbe.png", gN = TexOrdner + "/Duffelbag_Gurt_Normal.png";
            string gM = TexOrdner + "/Duffelbag_Gurt_Maske.png";
            Speichern(sF, stoff.farbe, 1024);
            Speichern(sN, stoff.normal, 1024);
            Speichern(gF, gurt.farbe, 512);
            Speichern(gN, gurt.normal, 512);
            Speichern(gM, gurt.maske, 512);
            Importieren(sF, 1024, false, true, TextureWrapMode.Repeat);
            Importieren(sN, 1024, true, false, TextureWrapMode.Repeat);
            Importieren(gF, 512, false, true, TextureWrapMode.Clamp);
            Importieren(gN, 512, true, false, TextureWrapMode.Clamp);
            Importieren(gM, 512, false, false, TextureWrapMode.Clamp);

            // Materialien (bestehende Assets, gleiche GUID)
            var mStoff = Material(MatStoff);
            var mGurt = Material(MatGurt);
            mStoff.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(sF));
            mStoff.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(sF));
            mStoff.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(sN));
            mStoff.SetFloat("_BumpScale", 1f);
            mStoff.SetFloat("_Metallic", 0f);
            mStoff.SetFloat("_Smoothness", 1f);
            mStoff.SetFloat("_SmoothnessTextureChannel", 1f);
            mStoff.SetTexture("_MetallicGlossMap", null);
            mStoff.EnableKeyword("_NORMALMAP");
            mStoff.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            mStoff.DisableKeyword("_METALLICSPECGLOSSMAP");

            mGurt.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(gF));
            mGurt.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(gF));
            mGurt.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(gN));
            mGurt.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(gM));
            mGurt.SetFloat("_BumpScale", 1f);
            mGurt.SetFloat("_Metallic", 1f);
            mGurt.SetFloat("_Smoothness", 1f);
            mGurt.SetFloat("_SmoothnessTextureChannel", 0f);
            mGurt.EnableKeyword("_NORMALMAP");
            mGurt.EnableKeyword("_METALLICSPECGLOSSMAP");
            mGurt.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(mStoff);
            EditorUtility.SetDirty(mGurt);

            // Mesh (bestehendes Asset wird ueberschrieben, gleiche GUID)
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPfad);
            bool neu = mesh == null;
            if (neu) mesh = new Mesh { name = "Duffelbag" };
            MeshBauen(mesh);
            if (neu) AssetDatabase.CreateAsset(mesh, MeshPfad);
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();

            // Prefab: alte Teile raus, Modell und Collider rein
            var wurzel = PrefabUtility.LoadPrefabContents(PrefabPfad);
            try
            {
                var kinder = new List<GameObject>();
                foreach (Transform k in wurzel.transform) kinder.Add(k.gameObject);
                foreach (var k in kinder) Object.DestroyImmediate(k);
                foreach (var c in wurzel.GetComponents<Collider>()) Object.DestroyImmediate(c);

                var modell = new GameObject("Modell");
                modell.transform.SetParent(wurzel.transform, false);
                modell.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = modell.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { mStoff, mGurt };

                // Collider um den Koerper (Griffe ragen etwas heraus)
                var bc = wurzel.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, Bh, 0f);
                bc.size = new Vector3(L + 0.06f, 2f * Bh + 0.02f, 2f * A);
                PrefabUtility.SaveAsPrefabAsset(wurzel, PrefabPfad);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(wurzel);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Rio] Duffelbag gebaut: " + mesh.triangles.Length / 3 + " Dreiecke, " + mesh.vertexCount + " Punkte.");
        }

        // ================================================= Form

        static float[] _theta, _laenge;
        static float _umfang;

        /// <summary>Querschnitt (z, y) beim Winkel th; th = -90 Grad ist die Bodenmitte.</summary>
        static Vector2 ProfilWinkel(float th)
        {
            float c = Mathf.Cos(th), s = Mathf.Sin(th);
            float nz = 2.6f, ny = s < 0f ? 5f : 2.4f;   // unten flacher Boden, oben rund
            float z = A * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / nz);
            float y = Bh + Bh * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2f / ny);
            return new Vector2(z, y);
        }

        static void Tabelle()
        {
            if (_theta != null) return;
            const int n = 4096;
            _theta = new float[n + 1];
            _laenge = new float[n + 1];
            var vor = ProfilWinkel(-Mathf.PI * 0.5f);
            for (int i = 0; i <= n; i++)
            {
                float th = -Mathf.PI * 0.5f + 2f * Mathf.PI * i / n;
                var q = ProfilWinkel(th);
                _theta[i] = th;
                _laenge[i] = i == 0 ? 0f : _laenge[i - 1] + (q - vor).magnitude;
                vor = q;
            }
            _umfang = _laenge[n];
        }

        /// <summary>Querschnitt (z, y) nach Bogenlaenge p (0 bis 1): Boden, +z-Seite, oben (0,5), -z-Seite.</summary>
        static Vector2 Profil(float p)
        {
            Tabelle();
            float ziel = Mathf.Repeat(p, 1f) * _umfang;
            int lo = 0, hi = _laenge.Length - 1;
            while (hi - lo > 1)
            {
                int m = (lo + hi) / 2;
                if (_laenge[m] < ziel) lo = m; else hi = m;
            }
            float t = (ziel - _laenge[lo]) / Mathf.Max(1e-7f, _laenge[hi] - _laenge[lo]);
            return ProfilWinkel(Mathf.Lerp(_theta[lo], _theta[hi], t));
        }

        static Vector2 ProfilNormale(float p)
        {
            var t = Profil(p + 0.001f) - Profil(p - 0.001f);
            return new Vector2(t.y, -t.x).normalized;
        }

        /// <summary>Wo der Boden in die Seite uebergeht (p auf der +z-Seite).</summary>
        static float BodenEcke()
        {
            for (float p = 0f; p < 0.25f; p += 0.001f)
                if (Profil(p).y > 0.03f) return p;
            return 0.1f;
        }

        /// <summary>p auf der oberen +z-Seite, wo z den Wert hat (Griff-Ansatz).</summary>
        static float POben(float z)
        {
            for (float p = 0.25f; p < 0.5f; p += 0.0005f)
                if (Profil(p).x < z) return p;
            return 0.4f;
        }

        /// <summary>Dicke entlang x: Enden in die Kappen gezogen, unter den Gurten eingeschnuert.</summary>
        static float Skala(float x)
        {
            float q = Mathf.Abs(x) / (L * 0.5f);
            float s = 0.86f + 0.14f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(q, 5f)));
            float g = (Mathf.Abs(x) - GurtX) / 0.024f;
            return s * (1f - 0.035f * Mathf.Exp(-g * g));
        }

        /// <summary>Falten: leichtes Knittern ueberall, an den Enden in die Naht gezogen.</summary>
        static float Falte(float x, float p)
        {
            float rausch = (Fbm(x * 9f + 3f, p * 14f, 7, 3) - 0.5f) * 0.007f;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, Mathf.Abs(x) / (L * 0.5f)));
            float zug = 0.0042f * e * Mathf.Sin(p * Mathf.PI * 2f * 9f + rausch * 300f);
            return rausch + zug;
        }

        /// <summary>Punkt auf dem Stoff, abstand nach aussen (fuer Gurte, Reissverschluss).</summary>
        static Vector3 Koerper(float x, float p, float abstand)
        {
            var q = Profil(p);
            var n = ProfilNormale(p);
            float s = Skala(x);
            float d = abstand + Falte(x, p) * Mathf.SmoothStep(0f, 1f, q.y / 0.05f);
            return new Vector3(x, q.y * s + n.y * d, q.x * s + n.x * d);
        }

        // ================================================= Mesh

        sealed class Bau
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int>[] tri = { new List<int>(), new List<int>() };

            /// <summary>
            /// Gitter-Flaeche f(a, b), a und b von 0 bis 1. Normalen aus den
            /// Ableitungen, nach aussen (weg von innen(a, b)); die
            /// Dreiecke werden passend dazu gewickelt.
            /// </summary>
            public void Flaeche(int sub, int na, int nb, Func<float, float, Vector3> f,
                                Func<float, float, Vector2> tex, Func<float, float, Vector3> innen)
            {
                int start = v.Count;
                const float e = 1e-3f;
                for (int j = 0; j <= nb; j++)
                    for (int i = 0; i <= na; i++)
                    {
                        float a = i / (float)na, b = j / (float)nb;
                        var p = f(a, b);
                        // Ableitungen je Parameter-Einheit (nicht je Schritt: sonst
                        // ist das Kreuzprodukt so klein, dass Normalize null liefert)
                        var nn = Vector3.Cross((f(Mathf.Min(1f, a + e), b) - f(Mathf.Max(0f, a - e), b)) / e,
                                               (f(a, Mathf.Min(1f, b + e)) - f(a, Mathf.Max(0f, b - e))) / e);
                        if (nn.sqrMagnitude < 1e-8f)
                        {
                            // Pol (z. B. Kappenmitte): knapp daneben messen
                            float a2 = Mathf.Clamp(a, 0.03f, 0.97f), b2 = Mathf.Clamp(b, 0.03f, 0.97f);
                            nn = Vector3.Cross((f(a2 + e, b2) - f(a2 - e, b2)) / e, (f(a2, b2 + e) - f(a2, b2 - e)) / e);
                        }
                        nn = nn / Mathf.Max(1e-12f, nn.magnitude);
                        if (Vector3.Dot(nn, p - innen(a, b)) < 0f) nn = -nn;
                        v.Add(p);
                        n.Add(nn);
                        uv.Add(tex(a, b));
                    }
                int w = na + 1;
                for (int j = 0; j < nb; j++)
                    for (int i = 0; i < na; i++)
                    {
                        int i0 = start + j * w + i, i1 = i0 + 1, i2 = i0 + w, i3 = i2 + 1;
                        Dreieck(sub, i0, i2, i1);
                        Dreieck(sub, i1, i2, i3);
                    }
            }

            void Dreieck(int sub, int a, int b, int c)
            {
                var g = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (g.sqrMagnitude < 1e-14f) return;
                if (Vector3.Dot(g, n[a] + n[b] + n[c]) < 0f) (b, c) = (c, b);
                tri[sub].Add(a);
                tri[sub].Add(b);
                tri[sub].Add(c);
            }

            /// <summary>Quader mit harten Kanten; alle Seiten auf das UV-Rechteck.</summary>
            public void Kiste(int sub, Vector3 mitte, Vector3 groesse, Quaternion dreh, Rect uvr)
            {
                var h = groesse * 0.5f;
                Vector3[] achsen = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var ax in achsen)
                {
                    var t1 = Mathf.Abs(ax.y) > 0.5f ? Vector3.right : Vector3.up;
                    var t2 = Vector3.Cross(ax, t1);
                    int s = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float su = (k & 1) == 0 ? -1f : 1f, sv = (k & 2) == 0 ? -1f : 1f;
                        var lokal = Vector3.Scale(ax + t1 * su + t2 * sv, h);
                        v.Add(mitte + dreh * lokal);
                        n.Add(dreh * ax);
                        uv.Add(new Vector2(Mathf.Lerp(uvr.xMin, uvr.xMax, (su + 1f) * 0.5f), Mathf.Lerp(uvr.yMin, uvr.yMax, (sv + 1f) * 0.5f)));
                    }
                    Dreieck(sub, s, s + 1, s + 2);
                    Dreieck(sub, s + 1, s + 3, s + 2);
                }
            }
        }

        static void MeshBauen(Mesh mesh)
        {
            Tabelle();
            var bau = new Bau();
            const int Stoff = 0, Gurt = 1;

            // ---- Koerper: a laengs, b rundherum; UV u = rundherum, v = laengs
            bau.Flaeche(Stoff, 14, 40,
                (a, b) => Koerper(-L * 0.5f + a * L, b, 0f),
                (a, b) => new Vector2(b, a * VK),
                (a, b) => new Vector3(-L * 0.5f + a * L, Bh * Skala(-L * 0.5f + a * L), 0f));

            foreach (float seite in new[] { -1f, 1f })
            {
                float xe = seite * L * 0.5f;
                var mitte = new Vector3(xe, Bh * Skala(xe), 0f);
                var kc = seite < 0f ? KappeA : KappeB;

                // ---- Kappe: a vom Mittelpunkt zum Rand, leicht gewoelbt
                bau.Flaeche(Stoff, 4, 40,
                    (a, b) =>
                    {
                        var p = Vector3.Lerp(mitte, Koerper(xe, b, 0f), a);
                        p.x += seite * 0.03f * (1f - a * a);
                        return p;
                    },
                    (a, b) =>
                    {
                        var p = Vector3.Lerp(mitte, Koerper(xe, b, 0f), a);
                        return new Vector2(kc.x + seite * p.z * KappeK, kc.y + (p.y - mitte.y) * KappeK);
                    },
                    (a, b) => mitte - new Vector3(seite * 0.15f, 0f, 0f));

                // ---- Paspel um die Kappe
                bau.Flaeche(Gurt, 5, 40,
                    (a, b) =>
                    {
                        var c = Koerper(xe, b, 0.001f);
                        var t = (Koerper(xe, b + 0.002f, 0.001f) - Koerper(xe, b - 0.002f, 0.001f)).normalized;
                        var x1 = new Vector3(seite, 0f, 0f);
                        x1 = (x1 - t * Vector3.Dot(x1, t)).normalized;
                        var x2 = Vector3.Cross(t, x1).normalized;
                        float ph = a * Mathf.PI * 2f;
                        return c + 0.0085f * (Mathf.Cos(ph) * x1 + Mathf.Sin(ph) * x2);
                    },
                    (a, b) => new Vector2(0.76f + 0.23f * a, 0.52f + 0.46f * b),
                    (a, b) => Koerper(xe, b, 0.001f));

                // ---- D-Ring mit Lasche an der Kappe (oben)
                float yRing = mitte.y + 0.085f;
                float wx = 0.03f * (1f - Mathf.Pow(0.085f / (Bh * Skala(xe)), 2f));
                var halt = new Vector3(xe + seite * (wx + 0.006f), yRing, 0f);
                bau.Kiste(Gurt, halt, new Vector3(0.016f, 0.032f, 0.022f), Quaternion.identity,
                          new Rect(0.02f, 0.86f, 0.2f, 0.1f));
                var ringMitte = halt + new Vector3(seite * 0.024f, -0.004f, 0f);
                var rx = new Vector3(seite, 0f, 0f);
                bau.Flaeche(Gurt, 6, 12,
                    (a, b) =>
                    {
                        float th = b * Mathf.PI * 2f, ph = a * Mathf.PI * 2f;
                        var radial = Mathf.Cos(th) * rx + Mathf.Sin(th) * Vector3.up;
                        return ringMitte + radial * (0.016f + 0.0035f * Mathf.Cos(ph)) + Vector3.forward * 0.0035f * Mathf.Sin(ph);
                    },
                    (a, b) => new Vector2(0.77f + 0.2f * a, 0.02f + 0.2f * b),
                    (a, b) =>
                    {
                        float th = b * Mathf.PI * 2f;
                        return ringMitte + (Mathf.Cos(th) * rx + Mathf.Sin(th) * Vector3.up) * 0.016f;
                    });
            }

            // ---- Gurte rundherum (Oberseite und zwei Kanten)
            const float GurtAuf = 0.0075f, GurtUnter = 0.0025f;
            foreach (float gx in new[] { -GurtX, GurtX })
            {
                bau.Flaeche(Gurt, 2, 40,
                    (a, b) => Koerper(gx + (a - 0.5f) * GurtBreite, b, GurtAuf),
                    (a, b) => new Vector2(0.01f + 0.23f * a, b),
                    (a, b) => new Vector3(gx, Bh * Skala(gx), 0f));
                foreach (float kante in new[] { -0.5f, 0.5f })
                {
                    float kx = gx + kante * GurtBreite;
                    bau.Flaeche(Gurt, 1, 40,
                        (a, b) => Koerper(kx, b, Mathf.Lerp(GurtUnter, GurtAuf, a)),
                        (a, b) => new Vector2(kante < 0f ? 0.012f : 0.238f, b),
                        (a, b) => Koerper(kx, b, 0.005f) + new Vector3(gx - kx, 0f, 0f));
                }
            }

            // ---- Tragegriffe: je einer auf jeder Seite, oben zusammen
            float pAns = POben(0.105f);
            foreach (float seite in new[] { 1f, -1f })
            {
                float pa = seite > 0f ? pAns : 1f - pAns;
                var anfang = Koerper(-GurtX, pa, GurtAuf);
                var ende = Koerper(GurtX, pa, GurtAuf);
                Func<float, Vector3> weg = b =>
                {
                    float hb = Mathf.Max(0f, Mathf.Sin(Mathf.PI * b));   // sin(pi) ist knapp negativ: Pow gaebe NaN
                    return new Vector3(Mathf.Lerp(anfang.x, ende.x, (1f - Mathf.Cos(Mathf.PI * b)) * 0.5f),
                                       Mathf.Lerp(anfang.y, ende.y, b) + GriffHoehe * Mathf.Pow(hb, 0.8f),
                                       Mathf.Lerp(Mathf.Lerp(anfang.z, ende.z, b), 0.021f * seite, Mathf.Pow(hb, 0.6f)));
                };
                float bogenY = anfang.y;
                bau.Flaeche(Gurt, 8, 16,
                    (a, b) =>
                    {
                        var c = weg(b);
                        var t = (weg(Mathf.Min(1f, b + 0.01f)) - weg(Mathf.Max(0f, b - 0.01f))).normalized;
                        var radial = new Vector3(c.x, c.y - bogenY + 0.03f, 0f);
                        radial = (radial - t * Vector3.Dot(radial, t)).normalized;
                        var breite = Vector3.Cross(t, radial).normalized;
                        float ph = a * Mathf.PI * 2f;
                        float cs = Mathf.Cos(ph), sn = Mathf.Sin(ph);
                        return c + breite * (0.016f * Mathf.Sign(cs) * Mathf.Pow(Mathf.Abs(cs), 0.45f))
                                 + radial * (0.0042f * Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 0.45f));
                    },
                    (a, b) => new Vector2(0.01f + 0.23f * (1f - Mathf.Abs(1f - 2f * a)), 0.02f + 0.28f * b),
                    (a, b) => weg(b));
            }

            // ---- Griffmanschette (Leder) um beide Griffe
            float yGriff = Koerper(-GurtX, pAns, GurtAuf).y + GriffHoehe;
            bau.Flaeche(Gurt, 12, 8,
                (a, b) =>
                {
                    float x = (b - 0.5f) * 0.11f;
                    // runde Enden; die Griffe laufen hinein
                    float k = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(2f * b - 1f), 6f)), 0.35f);
                    float ph = a * Mathf.PI * 2f;
                    return new Vector3(x, yGriff + 0.016f * k * Mathf.Sin(ph), 0.046f * k * Mathf.Cos(ph));
                },
                (a, b) => new Vector2(0.51f + 0.23f * b, 0.01f + 0.38f * a),
                (a, b) => new Vector3((b - 0.5f) * 0.11f, yGriff, 0f));

            // ---- Reissverschluss oben, mit Zipper
            const float ZipLang = 0.3f;
            bau.Flaeche(Gurt, 3, 20,
                (a, b) =>
                {
                    float x = (b * 2f - 1f) * ZipLang, zz = (a - 0.5f) * 0.034f;
                    float buckel = 0.0016f * (1f - (2f * a - 1f) * (2f * a - 1f));
                    return Koerper(x, 0.5f - zz / (_umfang * Skala(x)), 0.0035f + buckel);
                },
                (a, b) => new Vector2(0.26f + 0.23f * a, 0.02f + 0.96f * b),
                (a, b) => new Vector3((b * 2f - 1f) * ZipLang, Bh, 0f));
            var metall = new Rect(0.77f, 0.02f, 0.2f, 0.2f);
            var zipOrt = Koerper(0.24f, 0.5f, 0.009f);
            bau.Kiste(Gurt, zipOrt, new Vector3(0.026f, 0.008f, 0.02f), Quaternion.identity, metall);
            var lasche = Koerper(0.27f, 0.5f - 0.008f / _umfang, 0.0075f);
            bau.Kiste(Gurt, lasche, new Vector3(0.036f, 0.003f, 0.011f), Quaternion.Euler(0f, 12f, -6f), metall);

            // ---- Aufnaeher an der +z-Seite
            float pSeite = 0.25f;
            bau.Flaeche(Gurt, 4, 4,
                (a, b) =>
                {
                    float x = -0.05f + (a - 0.5f) * 0.085f;
                    return Koerper(x, pSeite + (b - 0.5f) * 0.075f / (_umfang * Skala(x)), 0.0025f);
                },
                (a, b) => new Vector2(0.76f + 0.23f * (1f - a), 0.26f + 0.23f * b),
                (a, b) => new Vector3(-0.05f, Bh, 0f));

            mesh.Clear();
            mesh.SetVertices(bau.v);
            mesh.SetNormals(bau.n);
            mesh.SetUVs(0, bau.uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(bau.tri[0], 0);
            mesh.SetTriangles(bau.tri[1], 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
        }

        // ================================================= Texturen

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float Wert(float x, float y, int s)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, s), b = Hash(xi + 1, yi, s), c = Hash(xi, yi + 1, s), d = Hash(xi + 1, yi + 1, s);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float x, float y, int s, int okt)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < okt; i++)
            {
                sum += amp * Wert(x, y, s + i * 17);
                norm += amp;
                x *= 2.03f;
                y *= 2.03f;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        static float Glatt(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        /// <summary>Gestrichelte Naht: 1 auf den Stichen (laengs t, Stichlaenge in Pixeln).</summary>
        static float Stich(float quer, float laengs, float breite, float teilung)
        {
            if (Mathf.Abs(quer) > breite) return 0f;
            float m = Mathf.Repeat(laengs, teilung) / teilung;
            return m < 0.65f ? Mathf.Sin(m / 0.65f * Mathf.PI) * (1f - Mathf.Abs(quer) / breite) : 0f;
        }

        /// <summary>Cordura-Korbbindung: Hoehe 0..1 je Pixel.</summary>
        static float Bindung(int x, int y)
        {
            int bx = x / 3, by = y / 3;
            bool quer = ((bx + by) & 1) == 0;
            float t = quer ? (y % 3 + 0.5f) / 3f : (x % 3 + 0.5f) / 3f;
            float l = quer ? (x % 3 + 0.5f) / 3f : (y % 3 + 0.5f) / 3f;
            return Mathf.Sin(t * Mathf.PI) * (0.8f + 0.2f * Mathf.Sin(l * Mathf.PI));
        }

        static (Color32[] farbe, Color32[] normal) StoffMalen(int N)
        {
            Tabelle();
            var h = new float[N * N];
            var farbe = new Color32[N * N];
            float pEcke = BodenEcke();
            float pxProM = N / _umfang;       // Pixel je Meter rundherum

            // Rand der Kappen je Richtung (Meter), fuer die Naht
            var kappenRand = new float[360];
            {
                float s = Skala(L * 0.5f);
                for (int i = 0; i < 2000; i++)
                {
                    var q = Profil(i / 2000f);
                    var d = new Vector2(q.x * s, q.y * s - Bh * s);
                    int w = Mathf.Clamp(Mathf.FloorToInt((Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f) % 360f), 0, 359);
                    kappenRand[w] = Mathf.Max(kappenRand[w], d.magnitude);
                }
                for (int w = 0; w < 360; w++)
                    if (kappenRand[w] <= 0f) kappenRand[w] = kappenRand[(w + 359) % 360];
            }

            var grund = Rgb(29, 47, 36);
            var abrieb = Rgb(78, 88, 76);
            var dreck = Rgb(82, 68, 50);
            var faden = Rgb(66, 92, 70);

            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                    float bind = Bindung(x, y);
                    float hh = bind * 0.25f;
                    float verschleiss = 0f, schmutz = 0f, rille = 0f, stich = 0f;
                    float gross = Fbm(u * 6f, v * 6f, 3, 4);
                    float fein = Fbm(u * 40f, v * 40f, 5, 3);

                    if (v < VK)
                    {
                        // Koerper: u rundherum (p), v laengs
                        float xl = v / VK;
                        float dEnde = Mathf.Min(xl, 1f - xl) * L;              // Meter zur Endnaht
                        float dBoden = Mathf.Min(Mathf.Abs(u - pEcke), Mathf.Abs(u - (1f - pEcke))) * _umfang;
                        bool boden = u < pEcke || u > 1f - pEcke;

                        // Endnaehte: Rille an der Kante, Stichreihe daneben
                        if (dEnde < 0.006f) rille = Mathf.Max(rille, 1f - dEnde / 0.006f);
                        stich = Mathf.Max(stich, Stich((dEnde - 0.013f) * pxProM, u * N, 1.4f, 7f));
                        // Bodennaehte laengs
                        if (dBoden < 0.004f) rille = Mathf.Max(rille, 1f - dBoden / 0.004f);
                        stich = Mathf.Max(stich, Stich((dBoden - 0.009f) * pxProM, v * N, 1.4f, 7f));
                        // Reissverschluss-Naht oben (vom Band verdeckt, Rand bleibt sichtbar)
                        float dOben = Mathf.Abs(u - 0.5f) * _umfang;
                        stich = Mathf.Max(stich, Stich((dOben - 0.024f) * pxProM, v * N, 1.4f, 7f));

                        // Falten zu den Enden und Knittern
                        float e = Glatt(0.62f, 1f, Mathf.Abs(xl * 2f - 1f));
                        hh += e * 2.4f * Mathf.Sin(u * Mathf.PI * 2f * 9f + (gross - 0.5f) * 2.1f);
                        hh += 2.2f * Mathf.Abs(Fbm(u * 14f, v * 9f, 11, 3) - 0.5f);

                        verschleiss = Mathf.Max(Mathf.Exp(-dBoden / 0.025f), Mathf.Exp(-dEnde / 0.02f) * 0.8f);
                        if (boden) schmutz = 0.6f;
                        schmutz = Mathf.Max(schmutz, Mathf.Exp(-dBoden / 0.05f) * 0.5f) * Glatt(0.35f, 0.65f, gross + fein * 0.4f);
                    }
                    else
                    {
                        // Kappen
                        foreach (var kc in Kappen)
                        {
                            var d = new Vector2(u - kc.x, v - kc.y) / KappeK;   // Meter
                            float r = d.magnitude;
                            if (r > 0.2f) continue;
                            int w = Mathf.Clamp(Mathf.FloorToInt((Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f) % 360f), 0, 359);
                            float rand = Mathf.Max(0.05f, kappenRand[w]);
                            float zumRand = rand - r;                    // Meter bis zur Kante
                            if (zumRand < 0.005f) rille = Mathf.Max(rille, 1f - Mathf.Max(0f, zumRand) / 0.005f);
                            stich = Mathf.Max(stich, Stich((zumRand - 0.012f) * pxProM, Mathf.Atan2(d.y, d.x) * rand * pxProM, 1.4f, 7f));
                            verschleiss = Mathf.Max(verschleiss, Mathf.Exp(-Mathf.Max(0f, zumRand) / 0.02f) * 0.8f);
                            if (d.y < -0.06f) schmutz = Mathf.Max(schmutz, Glatt(-0.06f, -0.14f, d.y) * 0.5f * Glatt(0.35f, 0.6f, gross));
                            hh += 1.5f * Mathf.Abs(Fbm(u * 12f, v * 12f, 13, 3) - 0.5f);
                        }
                    }

                    // Kratzer und Scheuerstellen (Abrieb nur, wo die Flecken-Maske sitzt)
                    float flecken = Glatt(0.45f, 0.75f, Fbm(u * 18f, v * 18f, 21, 4));
                    verschleiss = Mathf.Clamp01(verschleiss * (0.45f + 0.75f * flecken) + flecken * 0.1f);

                    hh -= rille * 1.6f;
                    hh += stich * 1.1f;
                    h[y * N + x] = hh;

                    var c = grund * (0.95f + 0.12f * (gross - 0.5f) + 0.06f * (fein - 0.5f));
                    c *= 0.96f + 0.06f * bind;
                    c = Color.Lerp(c, abrieb * (0.95f + 0.05f * bind), verschleiss * 0.55f);
                    c = Color.Lerp(c, dreck, schmutz * 0.45f);
                    c *= 1f - rille * 0.3f;
                    c = Color.Lerp(c, faden, stich * 0.85f);
                    float glanz = 0.15f + 0.05f * bind - 0.06f * verschleiss - 0.06f * schmutz + 0.06f * stich;
                    c.a = Mathf.Clamp01(glanz);
                    farbe[y * N + x] = c;
                }
            return (farbe, Normalen(h, N, 0.9f, true));
        }

        static (Color32[] farbe, Color32[] normal, Color32[] maske) GurtMalen(int N)
        {
            var h = new float[N * N];
            var farbe = new Color32[N * N];
            var maske = new Color32[N * N];
            Tabelle();
            float pAns = POben(0.105f);

            var gurt = Rgb(90, 62, 43);
            var band = Rgb(24, 26, 24);
            var zahn = Rgb(150, 148, 138);
            var leder = Rgb(74, 47, 31);
            var lederFaden = Rgb(196, 178, 140);
            var paspel = Rgb(40, 33, 27);
            var metall = Rgb(92, 94, 98);
            var sand = Rgb(216, 195, 160);
            var waldgruen = Rgb(46, 94, 62);
            var blattgruen = Rgb(109, 179, 95);
            var dunkelgruen = Rgb(31, 58, 43);

            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                    float fein = Fbm(u * 60f, v * 60f, 31, 3);
                    float gross = Fbm(u * 8f, v * 8f, 37, 3);
                    Color c;
                    float hh = 0f, met = 0f, glanz = 0.2f;

                    if (u < 0.25f)
                    {
                        // Gurtband: Rippen laengs, umgeschlagene Kanten, Kasten-Kreuz-Naht am Griffansatz
                        float q = u / 0.25f;                       // quer 0..1
                        float rippe = 0.5f + 0.5f * Mathf.Sin(x * Mathf.PI * 2f / 3f);
                        float kante = Glatt(0.07f, 0.0f, q) + Glatt(0.93f, 1f, q);
                        hh = rippe * 0.3f + kante * 1.2f + (fein - 0.5f) * 0.3f;
                        c = gurt * (0.94f + 0.08f * rippe + 0.1f * (gross - 0.5f));
                        c *= 1f - 0.18f * kante;
                        float naht = 0f;
                        foreach (float pv in new[] { pAns, 1f - pAns })
                        {
                            float dv = (v - pv) * N;                  // Pixel laengs
                            float hoehe = 22f, breiteQ = (0.25f * N) * 0.36f;
                            float dq = (q - 0.5f) * 0.25f * N;
                            if (Mathf.Abs(dv) < hoehe + 2f && Mathf.Abs(dq) < breiteQ + 2f)
                            {
                                naht = Mathf.Max(naht, Stich(Mathf.Abs(dv) - hoehe, dq, 1.3f, 5f));
                                naht = Mathf.Max(naht, Stich(Mathf.Abs(dq) - breiteQ, dv, 1.3f, 5f));
                                float diag1 = dv / hoehe - dq / breiteQ, diag2 = dv / hoehe + dq / breiteQ;
                                naht = Mathf.Max(naht, Stich(diag1 * 8f, dv + dq, 1.3f, 5f));
                                naht = Mathf.Max(naht, Stich(diag2 * 8f, dv - dq, 1.3f, 5f));
                            }
                        }
                        if (v > 0.85f && v < 0.97f) naht = Mathf.Max(naht, Stich((q - 0.5f) * 40f, v * N, 1.3f, 5f));
                        hh += naht * 0.9f;
                        c = Color.Lerp(c, Rgb(150, 118, 84), naht * 0.8f);
                        glanz = 0.18f + 0.06f * rippe + 0.1f * naht;
                    }
                    else if (u < 0.5f)
                    {
                        // Reissverschluss: schwarzes Band, Zaehne in der Mitte (verzahnt)
                        float q = (u - 0.25f) / 0.25f;
                        float mitteQ = Mathf.Abs(q - 0.5f);
                        c = band * (0.9f + 0.25f * Bindung(x, y));
                        hh = Bindung(x, y) * 0.3f;
                        glanz = 0.25f;
                        if (mitteQ < 0.16f)
                        {
                            int reihe = Mathf.FloorToInt(v * N / 3f);
                            bool links = q < 0.5f;
                            bool zahnHier = ((reihe & 1) == 0) == links || mitteQ < 0.04f && (reihe & 1) == 0;
                            float zv = Mathf.Repeat(v * N, 3f) / 3f;
                            if (zahnHier && zv > 0.15f && zv < 0.85f)
                            {
                                float rund = Mathf.Sin(zv * Mathf.PI) * (1f - mitteQ / 0.16f * 0.5f);
                                c = zahn * (0.8f + 0.35f * rund);
                                hh = 1.2f + rund;
                                met = 1f;
                                glanz = 0.55f;
                            }
                        }
                        else if (mitteQ > 0.44f) hh -= 0.4f;
                    }
                    else if (u < 0.75f)
                    {
                        if (v < 0.4f)
                        {
                            // Leder (Griffmanschette): Narbung, helle Naehte an beiden Enden
                            float q = (u - 0.5f) / 0.25f;
                            float narbe = Fbm(u * 70f, v * 70f, 41, 3);
                            hh = narbe * 0.4f + (gross - 0.5f) * 0.6f;
                            c = leder * (0.92f + 0.14f * narbe + 0.12f * (gross - 0.5f));
                            float naht = Mathf.Max(Stich((q - 0.1f) * 128f, v * N, 1.4f, 6f), Stich((q - 0.9f) * 128f, v * N, 1.4f, 6f));
                            float rand = Glatt(0.05f, 0f, q) + Glatt(0.95f, 1f, q);
                            hh += naht * 1.2f - rand * 0.8f;
                            c = Color.Lerp(c, lederFaden, naht * 0.9f);
                            c *= 1f - rand * 0.25f;
                            // Abrieb in der Mitte (dort greift die Hand)
                            float abgegriffen = Glatt(0.6f, 0.95f, gross + fein * 0.3f) * Glatt(0.25f, 0.5f, 0.5f - Mathf.Abs(q - 0.5f));
                            c = Color.Lerp(c, Rgb(104, 76, 55), abgegriffen * 0.5f);
                            glanz = 0.38f + 0.15f * abgegriffen - 0.1f * naht;
                        }
                        else
                        {
                            // Leeres Feld: dunkler Stoff
                            c = dunkelgruen * (0.9f + 0.2f * Bindung(x, y));
                            hh = Bindung(x, y) * 0.4f;
                        }
                    }
                    else if (v < 0.25f)
                    {
                        // Metall (Zipper, D-Ringe): Rotguss-dunkel, feine Kratzer
                        float kratzer = Glatt(0.8f, 0.95f, Fbm(u * 200f, v * 12f, 51, 2));
                        c = metall * (0.85f + 0.25f * gross) + new Color(0.12f, 0.12f, 0.12f) * kratzer;
                        hh = (fein - 0.5f) * 0.2f - kratzer * 0.3f;
                        met = 1f;
                        glanz = 0.5f - 0.15f * kratzer;
                    }
                    else if (v < 0.5f)
                    {
                        // Aufnaeher: Sand, gruener Rand mit Stichen, zwei Streifen
                        float qu = (u - 0.75f) / 0.25f, qv = (v - 0.25f) / 0.25f;
                        float rand = Mathf.Min(Mathf.Min(qu, 1f - qu), Mathf.Min(qv, 1f - qv));
                        c = sand * (0.92f + 0.1f * fein);
                        hh = Bindung(x, y) * 0.25f + 0.6f;
                        if (rand < 0.1f)
                        {
                            c = waldgruen * (0.85f + 0.3f * Mathf.Sin((x + y) * 1.3f));
                            hh = 1.3f + 0.4f * Mathf.Sin((x + y) * 1.3f);
                        }
                        else if (Mathf.Abs(qv - 0.42f) < 0.07f) c = waldgruen;
                        else if (Mathf.Abs(qv - 0.6f) < 0.05f) c = blattgruen;
                        if (rand < 0.025f) hh -= 1f;
                        c = Color.Lerp(c, Rgb(150, 140, 118), Glatt(0.55f, 0.85f, gross) * 0.25f);
                        glanz = 0.15f;
                    }
                    else
                    {
                        // Paspel: geflochten, schraeg
                        float flecht = 0.5f + 0.5f * Mathf.Sin((x * 0.9f + y * 0.6f) * 0.9f);
                        c = paspel * (0.85f + 0.35f * flecht);
                        hh = flecht * 0.8f;
                        glanz = 0.25f;
                    }

                    // Leichter Schmutz ueberall
                    c = Color.Lerp(c, Rgb(70, 58, 44), Glatt(0.62f, 0.9f, gross) * 0.18f * (1f - met));
                    c.a = 1f;
                    h[y * N + x] = hh;
                    farbe[y * N + x] = c;
                    maske[y * N + x] = new Color(met, 0f, 0f, Mathf.Clamp01(glanz));
                }
            return (farbe, Normalen(h, N, 0.8f, false), maske);
        }

        static Color32[] Normalen(float[] h, int N, float staerke, bool rundX)
        {
            var o = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int xl = x > 0 ? x - 1 : (rundX ? N - 1 : 0), xr = x < N - 1 ? x + 1 : (rundX ? 0 : N - 1);
                    int yd = y > 0 ? y - 1 : 0, yu = y < N - 1 ? y + 1 : N - 1;
                    float dx = (h[y * N + xr] - h[y * N + xl]) * 0.5f * staerke;
                    float dy = (h[yu * N + x] - h[yd * N + x]) * 0.5f * staerke;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    o[y * N + x] = new Color32((byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f),
                                               (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f),
                                               (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 255);
                }
            return o;
        }

        // ================================================= Assets

        static void Ordner(string pfad)
        {
            if (AssetDatabase.IsValidFolder(pfad)) return;
            int i = pfad.LastIndexOf('/');
            AssetDatabase.CreateFolder(pfad.Substring(0, i), pfad.Substring(i + 1));
        }

        static void Speichern(string pfad, Color32[] px, int N)
        {
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false, true);
            t.SetPixels32(px);
            t.Apply();
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", pfad), t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        static void Importieren(string pfad, int max, bool normal, bool srgb, TextureWrapMode wrap)
        {
            AssetDatabase.ImportAsset(pfad, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(pfad);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = max;
            ti.mipmapEnabled = true;
            ti.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
            ti.wrapMode = wrap;
            ti.anisoLevel = 2;
            ti.textureCompression = TextureImporterCompression.Compressed;
            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = max;
            android.format = normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
            android.textureCompression = TextureImporterCompression.Compressed;
            ti.SetPlatformTextureSettings(android);
            ti.SaveAndReimport();
        }

        static Material Material(string pfad)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, pfad);
            }
            if (m.shader != sh) m.shader = sh;
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_Color", Color.white);
            m.enableInstancing = true;
            return m;
        }
    }
}
