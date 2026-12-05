using System;
using System.Collections.Generic;
using System.IO;
using Rio.Waffenrad.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rio.Kampf.Editor
{
    /// <summary>
    /// Legt alles an, was der Kampf an Dateien braucht - aus Code, ohne
    /// eine einzige heruntergeladene Datei:
    ///
    /// * Bilder fuers HUD und die Effekte (weicher Punkt, Kreis, Ring,
    ///   Fernrohr-Maske, Einschussloch)
    /// * Materialien fuer Funken, Staub, Loecher, Leisten, Zielscheiben
    /// * Toene als WAV, synthetisch gerechnet (Platzhalter!)
    /// * das Messer als Modell (Platzhalter)
    /// * Resources/RioKampfMittel, das alles zusammenhaelt
    ///
    /// Tools → Rio → Kampf → Alles einrichten macht das und danach
    /// Waffen anlegen und Kampfwerte setzen.
    /// </summary>
    public static class RioKampfWerkzeug
    {
        const string Wurzel = "Assets/RioKampf";
        const string Bilder = Wurzel + "/Bilder";
        const string MatOrdner = Wurzel + "/Material";
        const string Klaenge = Wurzel + "/Klaenge";
        const string Modelle = Wurzel + "/Modelle";
        const string MittelPfad = Wurzel + "/Resources/" + RioKampfMittel.Name + ".asset";

        const int Rate = 22050;

        [MenuItem("Tools/Rio/Kampf/Alles einrichten")]
        public static void AllesEinrichten()
        {
            MittelAnlegen();
            RioWaffenradWerkzeug.WaffenAnlegen();
            RioWaffenradWerkzeug.KampfwerteAlleSetzen();
            Debug.Log("[Rio] Kampf eingerichtet. Im Play Mode: F7 baut den Schiessstand auf.");
        }

        [MenuItem("Tools/Rio/Kampf/Mittel anlegen (Bilder, Toene, Messer)")]
        public static void MittelAnlegen()
        {
            foreach (var o in new[] { Wurzel, Bilder, MatOrdner, Klaenge, Modelle, Wurzel + "/Resources" }) Ordner(o);

            var weich = Bild("Weich", 64, (u, v) => { float r = R(u, v); return Mathf.Pow(Mathf.Clamp01(1f - r * 2f), 1.6f); });
            var kreis = Bild("Kreis", 128, (u, v) => Kante(0.5f - R(u, v), 128));
            var ring = Bild("Ring", 128, (u, v) => { float r = R(u, v); return Kante(0.5f - r, 128) * Kante(r - 0.43f, 128); });
            var fernrohr = Bild("Fernrohr", 512, (u, v) =>
            {
                // Innen durchsichtig, Rand weich dunkel werdend, aussen voll
                float r = R(u, v);
                return Mathf.Clamp01((r - 0.43f) / 0.06f);
            });
            var loch = Bild("Loch", 64, (u, v) =>
            {
                float r = R(u, v);
                float zacken = 0.04f * Mathf.Sin(Mathf.Atan2(v - 0.5f, u - 0.5f) * 7f);
                return Mathf.Clamp01(1f - Mathf.InverseLerp(0.18f, 0.48f, r + zacken)) * 0.95f;
            });

            var mittel = AssetDatabase.LoadAssetAtPath<RioKampfMittel>(MittelPfad);
            if (mittel == null)
            {
                mittel = ScriptableObject.CreateInstance<RioKampfMittel>();
                AssetDatabase.CreateAsset(mittel, MittelPfad);
            }

            mittel.weich = weich;
            mittel.kreis = kreis;
            mittel.ring = ring;
            mittel.fernrohr = fernrohr;

            mittel.funken = Partikel("Funken", weich.texture, true);
            mittel.staub = Partikel("Staub", weich.texture, false);
            mittel.loch = Partikel("Loch", loch.texture, false);
            mittel.balken = Einfarbig("Balken", false);
            mittel.flach = Einfarbig("Flach", true);

            ToeneSchreiben();
            mittel.leer = Ton("Leer");
            mittel.nachladen = Ton("Nachladen");
            mittel.treffer = Ton("Treffer");
            mittel.kopftreffer = Ton("Kopftreffer");
            mittel.ziehen = Ton("Ziehen");
            mittel.zischen = Ton("Zischen");
            mittel.kill = Ton("Kill");
            mittel.huelse = Ton("Huelse");
            mittel.magazinRaus = Ton("MagazinRaus");
            mittel.magazinRein = Ton("MagazinRein");
            mittel.verschluss = Ton("Verschluss");
            mittel.atemEin = Ton("AtemEin");
            mittel.atemAus = Ton("AtemAus");
            mittel.zoomKlick = Ton("ZoomKlick");

            MesserBauen();

            mittel.dummyModell = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RioFigur/Modelle/figur.fbx");
            mittel.dummyAnimator = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/RioFigur/RioFigur.controller");

            EditorUtility.SetDirty(mittel);
            WerteAnlegen<RioHaltungsWerte>("RioHaltungsWerte");
            WerteAnlegen<RioGefuehlWerte>(RioGefuehlWerte.Name);
            AssetDatabase.SaveAssets();
            Debug.Log("[Rio] Kampf: Mittel in " + MittelPfad + " (Toene und Messer sind Platzhalter).");
        }

        /// <summary>
        /// Werte-Datei in Resources anlegen, falls sie fehlt. Steht sie schon
        /// da, bleibt sie, wie sie ist - dort wird von Hand getunt.
        /// </summary>
        static void WerteAnlegen<T>(string name) where T : ScriptableObject
        {
            string pfad = Wurzel + "/Resources/" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<T>(pfad) != null) return;
            var w = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(w, pfad);
            Debug.Log("[Rio] Angelegt: " + pfad);
        }

        // ------------------------------------------------ Bilder

        static float R(float u, float v) => Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));

        /// <summary>Weiche Kante ueber etwa einen Bildpunkt.</summary>
        static float Kante(float abstand, int groesse) => Mathf.Clamp01(abstand * groesse + 0.5f);

        static Sprite Bild(string name, int groesse, Func<float, float, float> alpha)
        {
            var tex = new Texture2D(groesse, groesse, TextureFormat.RGBA32, false);
            var px = new Color32[groesse * groesse];
            for (int y = 0; y < groesse; y++)
                for (int x = 0; x < groesse; x++)
                {
                    float a = alpha((x + 0.5f) / groesse, (y + 0.5f) / groesse);
                    px[y * groesse + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            string pfad = Bilder + "/" + name + ".png";
            File.WriteAllBytes(pfad, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(pfad, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(pfad);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(pfad);
        }

        // ------------------------------------------------ Materialien

        static Material Partikel(string name, Texture tex, bool additiv)
        {
            string pfad = MatOrdner + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, pfad);
            }
            m.shader = sh;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additiv ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additiv ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)(additiv ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Einfarbig(string name, bool beleuchtet)
        {
            string pfad = MatOrdner + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
            var sh = Shader.Find(beleuchtet ? "Universal Render Pipeline/Simple Lit" : "Universal Render Pipeline/Unlit");
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, pfad);
            }
            m.shader = sh;
            m.SetColor("_BaseColor", Color.white);
            if (beleuchtet && m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------ Toene (Platzhalter)

        static AudioClip Ton(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(Klaenge + "/" + name + ".wav");

        /// <summary>
        /// Rechnet alle Toene. Ein Schuss ist ein Knall (heller Rauschstoss,
        /// sehr kurz), ein Koerper (gefiltertes Rauschen, etwas laenger), ein
        /// tiefer Schlag (fallender Sinus) und seit Dezember ein Bass-Stoss
        /// darunter, alles weich uebersteuert (tanh) - das macht ihn wuchtig
        /// und lauter, ohne dass die Spitze waechst. Den Raum (Gasse, offen)
        /// macht im Spiel RioUmgebungsKlang. Klingt nach Spiel, nicht nach
        /// Waffe - Platzhalter, bis es echte Aufnahmen gibt.
        /// </summary>
        static void ToeneSchreiben()
        {
            var z = new System.Random(7);
            Schuss("Pistole", z, 0.35f, 0.012f, 0.06f, 150f, 0.05f, 0.35f, 0.25f);
            Schuss("SchwerePistole", z, 0.5f, 0.014f, 0.09f, 105f, 0.08f, 0.3f, 0.5f);
            Schuss("MP", z, 0.22f, 0.008f, 0.04f, 180f, 0.03f, 0.45f, 0.2f);
            Schuss("Sturmgewehr", z, 0.42f, 0.01f, 0.07f, 125f, 0.06f, 0.35f, 0.35f);
            Schuss("Schrot", z, 0.65f, 0.016f, 0.13f, 80f, 0.11f, 0.2f, 0.7f);
            Schuss("Scharf", z, 1.0f, 0.009f, 0.22f, 95f, 0.09f, 0.3f, 0.6f);
            Schuss("MG", z, 0.32f, 0.01f, 0.06f, 110f, 0.06f, 0.3f, 0.45f);
            Schuss("Rakete", z, 1.1f, 0.03f, 0.35f, 60f, 0.25f, 0.1f, 0.9f);

            Schreiben("Leer", 0.08f, t =>
                Klick(t, 0.0f, 3400f, 0.004f) * 0.6f + Klick(t, 0.035f, 2600f, 0.005f) * 0.4f);
            Schreiben("Nachladen", 0.55f, t =>
                Klack(t, 0.04f, z) * 0.8f + Klack(t, 0.36f, z) * 0.9f);
            Schreiben("Ziehen", 0.22f, t => Rauschen(z) * Huelle(t, 0.02f, 0.06f) * 0.25f
                                         + Klack(t, 0.15f, z) * 0.35f);
            Schreiben("Treffer", 0.1f, t => Sinus(t, 620f) * Abfall(t, 0.025f) * 0.7f + Klick(t, 0f, 2000f, 0.004f) * 0.4f);
            Schreiben("Kopftreffer", 0.16f, t => Sinus(t, 1250f) * Abfall(t, 0.05f) * 0.6f
                                              + Sinus(t, 1870f) * Abfall(t, 0.04f) * 0.35f
                                              + Klick(t, 0f, 3000f, 0.004f) * 0.4f);

            float tief = 0f;
            Schreiben("Schlag", 0.2f, t =>
            {
                tief += 0.15f * (Rauschen(z) - tief);
                return Sinus(t, 85f * (1f + 1.5f * Abfall(t, 0.02f))) * Abfall(t, 0.06f) * 0.9f + tief * Abfall(t, 0.03f) * 1.2f;
            });
            Wusch("Schwung", z, 0.26f, 0.12f, 0.35f);
            Wusch("Messer_Schwung", z, 0.22f, 0.35f, 0.4f);
            float hell = 0f;
            Schreiben("Messer_Treffer", 0.16f, t =>
            {
                float n = Rauschen(z);
                hell = n - hell * 0.2f;
                return hell * Abfall(t, 0.025f) * 0.5f + Sinus(t, 140f) * Abfall(t, 0.05f) * 0.6f;
            });

            // --- Haltungen und Spielgefuehl (Dezember)
            float zLp = 0f;
            Schreiben("Zischen", 1.3f, t =>
            {
                float n = Rauschen(z);
                zLp += 0.3f * (n - zLp);
                float hoch = n - zLp;   // Hochpass: Zischen
                return hoch * Huelle(t, 0.04f, 0.5f) * 0.8f + Klack(t, 0.0f, z) * 0.3f;
            });
            Schreiben("Kill", 0.34f, t =>
                Sinus(t, 92f * (1f + 0.6f * Abfall(t, 0.02f))) * Abfall(t, 0.09f) * 0.9f
                + Klick(t, 0.035f, 1560f, 0.07f) * 0.55f + Klick(t, 0.035f, 2340f, 0.05f) * 0.3f
                + Klick(t, 0f, 2600f, 0.004f) * 0.3f);
            Schreiben("Huelse", 0.3f, t =>
            {
                float a = Klick(t, 0f, 3150f, 0.05f) * 0.5f + Klick(t, 0f, 4870f, 0.035f) * 0.35f
                        + Klick(t, 0f, 6230f, 0.02f) * 0.25f;
                float b = Klick(t, 0.11f, 3300f, 0.04f) * 0.3f + Klick(t, 0.11f, 5100f, 0.025f) * 0.2f;
                return a + b;
            });
            float mLp = 0f;
            Schreiben("MagazinRaus", 0.3f, t =>
            {
                float n = Rauschen(z);
                mLp += 0.12f * (n - mLp);
                return Klack(t, 0.01f, z) * 0.8f + mLp * Huelle(Mathf.Max(0f, t - 0.03f), 0.05f, 0.08f) * 1.2f;
            });
            Schreiben("MagazinRein", 0.22f, t =>
                Klack(t, 0.0f, z) * 1.0f + Sinus(t, 180f) * Abfall(t, 0.03f) * 0.6f
                + Klick(t, 0.004f, 1900f, 0.012f) * 0.5f);
            Schreiben("Verschluss", 0.32f, t =>
                Klack(t, 0.0f, z) * 0.8f + Klick(t, 0f, 2900f, 0.02f) * 0.3f
                + Klack(t, 0.12f, z) * 1.0f + Klick(t, 0.12f, 3400f, 0.03f) * 0.4f);
            float aLp = 0f, aBp = 0f;
            Schreiben("AtemEin", 0.55f, t =>
            {
                float n = Rauschen(z);
                aLp += 0.18f * (n - aLp);
                aBp = aLp - aBp * 0.4f;
                float h = t < 0.4f ? Mathf.SmoothStep(0f, 1f, t / 0.4f) : Abfall(t - 0.4f, 0.04f);
                return aBp * h * 0.5f;
            });
            Schreiben("AtemAus", 0.7f, t =>
            {
                float n = Rauschen(z);
                aLp += 0.12f * (n - aLp);
                aBp = aLp - aBp * 0.3f;
                return aBp * Huelle(t, 0.05f, 0.25f) * 0.6f;
            });
            Schreiben("ZoomKlick", 0.06f, t => Klick(t, 0f, 2400f, 0.003f) * 0.6f + Klick(t, 0.014f, 1800f, 0.004f) * 0.5f);
            AssetDatabase.Refresh();
        }

        static void Schuss(string name, System.Random z, float dauer, float knall, float koerper,
                           float tiefHz, float tiefDauer, float hellFilter, float hall)
        {
            float lp = 0f, lp2 = 0f;
            // Etwas laenger, damit der Bass-Stoss ausklingen kann
            Schreiben(name, dauer * 1.15f, t =>
            {
                float n = Rauschen(z);
                lp += hellFilter * (n - lp);
                lp2 += 0.05f * (n - lp2);
                float a = n * Abfall(t, knall) * 1.1f
                        + lp * Abfall(t, koerper) * 1.5f
                        + lp2 * Abfall(t, koerper * 3f) * hall * 2.5f
                        + Sinus(t, tiefHz * (1f + 0.8f * Abfall(t, 0.015f))) * Abfall(t, tiefDauer) * 1.1f
                        // Bass-Stoss: halbe Tonhoehe, faellt schnell, klingt laenger
                        + Sinus(t, tiefHz * 0.5f * (1f + 1.2f * Abfall(t, 0.01f))) * Abfall(t, tiefDauer * 1.6f) * 0.9f;
                // Weich uebersteuern: mehr Lautheit bei gleicher Spitze
                return (float)Math.Tanh(a * 1.9f);
            });
        }

        static void Wusch(string name, System.Random z, float dauer, float hellAnteil, float laut)
        {
            float lp = 0f, bp = 0f;
            Schreiben(name, dauer, t =>
            {
                float n = Rauschen(z);
                float f = Mathf.Lerp(0.03f, 0.25f + hellAnteil, Mathf.Sin(Mathf.PI * t / dauer));
                lp += f * (n - lp);
                bp = lp - bp * 0.5f;
                return bp * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / dauer)) * laut * 2f;
            });
        }

        static float Rauschen(System.Random z) => (float)(z.NextDouble() * 2.0 - 1.0);
        static float Sinus(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Abfall(float t, float tau) => Mathf.Exp(-t / Mathf.Max(1e-4f, tau));
        static float Huelle(float t, float an, float ab) => t < an ? t / an : Abfall(t - an, ab);
        static float Klick(float t, float ab, float hz, float tau) => t < ab ? 0f : Sinus(t - ab, hz) * Abfall(t - ab, tau);
        static float Klack(float t, float ab, System.Random z) =>
            t < ab ? 0f : (Sinus(t - ab, 2300f) * 0.6f + Rauschen(z) * 0.5f) * Abfall(t - ab, 0.012f);

        static void Schreiben(string name, float dauer, Func<float, float> welle)
        {
            int n = Mathf.CeilToInt(dauer * Rate);
            var werte = new float[n];
            float spitze = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float a = welle(t);
                // Ein- und Ausblenden gegen Knacken
                a *= Mathf.Clamp01(i / 30f) * Mathf.Clamp01((n - i) / 200f);
                werte[i] = a;
                spitze = Mathf.Max(spitze, Mathf.Abs(a));
            }
            float faktor = 0.89f / spitze;
            string pfad = Klaenge + "/" + name + ".wav";
            using (var f = new BinaryWriter(File.Create(pfad)))
            {
                f.Write(new[] { 'R', 'I', 'F', 'F' });
                f.Write(36 + n * 2);
                f.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                f.Write(16);
                f.Write((short)1);
                f.Write((short)1);
                f.Write(Rate);
                f.Write(Rate * 2);
                f.Write((short)2);
                f.Write((short)16);
                f.Write(new[] { 'd', 'a', 't', 'a' });
                f.Write(n * 2);
                for (int i = 0; i < n; i++)
                    f.Write((short)Mathf.Clamp(Mathf.RoundToInt(werte[i] * faktor * 32767f), -32768, 32767));
            }
        }

        // ------------------------------------------------ Messer (Platzhalter)

        /// <summary>
        /// Ein Messer aus wenigen flachen Flaechen: Griff, Parierstange,
        /// Klinge. Der Ursprung des Prefabs liegt wie bei allen Waffen aus
        /// RioOnline (Lauf nach +Z, oben +Y, Ursprung am Abzug), damit derselbe
        /// gemessene Griff passt. Innen ist das Messer so gedreht, dass sein
        /// Griff dort liegt, wo der Pistolengriff liegt - also in der Faust -
        /// und die Klinge oben aus der Faust schaut, Schneide nach vorn.
        /// Ein zweites Prefab ohne Drehung dient nur fuer das Bild im Rad.
        /// </summary>
        static void MesserBauen()
        {
            var netz = MesserNetz();
            string netzPfad = Modelle + "/Messer_Netz.asset";
            var alt = AssetDatabase.LoadAssetAtPath<Mesh>(netzPfad);
            if (alt != null) { alt.Clear(); EditorUtility.CopySerialized(netz, alt); netz = alt; }
            else AssetDatabase.CreateAsset(netz, netzPfad);

            var griff = Farbe("Messer_Griff", new Color(0.23f, 0.16f, 0.11f));
            var klinge = Farbe("Messer_Klinge", new Color(0.72f, 0.74f, 0.76f), 0.6f, 0.5f);
            var mats = new[] { griff, klinge };

            // In der Hand: Griff entlang des Pistolengriffs (18 Grad nach hinten
            // geneigt, Mitte bei (0, -0,063, -0,046) im Pistolensystem)
            var wurzel = new GameObject("Messer");
            var teil = new GameObject("Teil");
            teil.transform.SetParent(wurzel.transform, false);
            teil.transform.localPosition = new Vector3(0f, -0.06f, -0.045f);
            teil.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            teil.AddComponent<MeshFilter>().sharedMesh = netz;
            teil.AddComponent<MeshRenderer>().sharedMaterials = mats;
            PrefabUtility.SaveAsPrefabAsset(wurzel, Modelle + "/Messer.prefab");
            UnityEngine.Object.DestroyImmediate(wurzel);

            // Fuers Bild: Klinge nach +Z, so wie der Lauf der anderen Waffen
            var bild = new GameObject("Messer_Bild");
            var bildTeil = new GameObject("Teil");
            bildTeil.transform.SetParent(bild.transform, false);
            bildTeil.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bildTeil.AddComponent<MeshFilter>().sharedMesh = netz;
            bildTeil.AddComponent<MeshRenderer>().sharedMaterials = mats;
            PrefabUtility.SaveAsPrefabAsset(bild, Modelle + "/Messer_Bild.prefab");
            UnityEngine.Object.DestroyImmediate(bild);
        }

        static Material Farbe(string name, Color farbe, float glanz = 0.15f, float metall = 0f)
        {
            string pfad = MatOrdner + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, pfad);
            }
            m.SetColor("_BaseColor", farbe);
            m.SetFloat("_Smoothness", glanz);
            m.SetFloat("_Metallic", metall);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Griff -5..+5 cm, Klinge bis 25 cm entlang +Y, Schneide nach +Z.</summary>
        static Mesh MesserNetz()
        {
            var ecken = new List<Vector3>();
            var griff = new List<int>();
            var klinge = new List<int>();

            Kasten(ecken, griff, new Vector3(0f, 0f, 0f), new Vector3(0.024f, 0.105f, 0.03f));
            Kasten(ecken, griff, new Vector3(0f, -0.056f, 0f), new Vector3(0.027f, 0.01f, 0.034f));
            Kasten(ecken, klinge, new Vector3(0f, 0.058f, 0.002f), new Vector3(0.03f, 0.012f, 0.052f));

            // Klinge: Ruecken bei z = -0,011, Schneide bei z = +0,015, Spitze vorn oben
            float y0 = 0.064f, y1 = 0.25f;
            var r0 = new Vector3(0.0032f, y0, -0.011f);
            var r1 = new Vector3(-0.0032f, y0, -0.011f);
            var s0 = new Vector3(0f, y0, 0.015f);
            var rOben0 = new Vector3(0.0026f, y1 - 0.03f, -0.009f);
            var rOben1 = new Vector3(-0.0026f, y1 - 0.03f, -0.009f);
            var spitze = new Vector3(0f, y1, 0.004f);
            // rechte Flanke
            Dreieck(ecken, klinge, r0, rOben0, s0);
            Dreieck(ecken, klinge, s0, rOben0, spitze);
            // linke Flanke
            Dreieck(ecken, klinge, r1, s0, rOben1);
            Dreieck(ecken, klinge, s0, spitze, rOben1);
            // Ruecken
            Dreieck(ecken, klinge, r0, r1, rOben1);
            Dreieck(ecken, klinge, r0, rOben1, rOben0);
            Dreieck(ecken, klinge, rOben0, rOben1, spitze);

            var m = new Mesh { name = "Messer" };
            m.SetVertices(ecken);
            m.subMeshCount = 2;
            m.SetTriangles(griff, 0);
            m.SetTriangles(klinge, 1);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static void Dreieck(List<Vector3> e, List<int> d, Vector3 a, Vector3 b, Vector3 c)
        {
            // Eigene Ecken je Dreieck: flach schattiert wie der Rest des Spiels
            int i = e.Count;
            e.Add(a); e.Add(b); e.Add(c);
            d.Add(i); d.Add(i + 1); d.Add(i + 2);
        }

        static void Kasten(List<Vector3> e, List<int> d, Vector3 mitte, Vector3 groesse)
        {
            var h = groesse * 0.5f;
            Vector3 P(float x, float y, float z) => mitte + new Vector3(x * h.x, y * h.y, z * h.z);
            void Flaeche(Vector3 a, Vector3 b, Vector3 c, Vector3 dd)
            {
                Dreieck(e, d, a, b, c);
                Dreieck(e, d, a, c, dd);
            }
            Flaeche(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1)); // hinten
            Flaeche(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));     // vorn
            Flaeche(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1)); // links
            Flaeche(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));     // rechts
            Flaeche(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));     // oben
            Flaeche(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1)); // unten
        }

        // ------------------------------------------------ Testbereich

        [MenuItem("Tools/Rio/Kampf/Schiessstand aufbauen (Play Mode)")]
        static void Schiessstand()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Rio] Schiessstand nur im Play Mode (dort auch mit F7).");
                return;
            }
            RioSchiessstand.Umschalten();
        }

        static void Ordner(string pfad)
        {
            if (AssetDatabase.IsValidFolder(pfad)) return;
            string eltern = Path.GetDirectoryName(pfad).Replace('\\', '/');
            Ordner(eltern);
            AssetDatabase.CreateFolder(eltern, Path.GetFileName(pfad));
        }
    }
}
