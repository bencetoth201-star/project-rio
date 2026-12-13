using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rio.Handy
{
    /// <summary>
    /// Tools → Rio → Handy:
    /// - „Alles einrichten" legt an, was fehlt: Bilder (PNG), Toene (WAV),
    ///   Kontakte und Dialoge (ScriptableObjects), Materialien, je App ein
    ///   Prefab, den Anruf-Bildschirm und Resources/RioHandyMittel. Was
    ///   schon da ist, bleibt - echte Grafiken, Toene und eigene Kontakte
    ///   kann man also einfach unter demselben Namen ablegen.
    /// - „Alles neu rechnen" ueberschreibt alles mit den Platzhaltern.
    /// - „Formen und App-Prefabs neu bauen" rechnet nur die Rahmen-Formen
    ///   neu und baut alle App-Prefabs aus dem Code; Kontakte, Toene und
    ///   Hintergruende bleiben (nach Aenderungen an Bauen() einer App).
    ///
    /// Gebaut wird in einer leeren Zusatzszene, damit die offene Szene
    /// (die Karte) nicht veraendert wird.
    /// </summary>
    public static class RioHandyWerkzeug
    {
        const string Wurzel = "Assets/RioHandy";
        const string Bilder = Wurzel + "/Bilder", Formen = Bilder + "/Formen", Symbole = Bilder + "/Symbole";
        const string Portraets = Bilder + "/Kontakte", Klaenge = Wurzel + "/Klaenge", Daten = Wurzel + "/Daten";
        const string Prefabs = Wurzel + "/Prefabs", Resourcen = Wurzel + "/Resources";

        [MenuItem("Tools/Rio/Handy/Alles einrichten")]
        public static void AllesEinrichten() => Einrichten(false);

        [MenuItem("Tools/Rio/Handy/Alles neu rechnen (überschreibt)")]
        public static void AllesNeu()
        {
            if (!EditorUtility.DisplayDialog("Handy neu rechnen",
                    "Bilder, Töne, Kontakte, Dialoge und App-Prefabs des Handys werden mit den Platzhaltern überschrieben.",
                    "Überschreiben", "Abbrechen")) return;
            Einrichten(true);
        }

        [MenuItem("Tools/Rio/Handy/Formen und App-Prefabs neu bauen")]
        public static void FormenUndApps() => Einrichten(false, true);

        public static string Einrichten(bool neu) => Einrichten(neu, false);

        /// <summary>neu: alles ueberschreiben. bauten: Formen und App-Prefabs neu (der Rest bleibt).</summary>
        public static string Einrichten(bool neu, bool bauten)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Rio] Handy einrichten geht nur ausserhalb des Play-Modus.");
                return "Play-Modus";
            }
            foreach (var o in new[] { Bilder, Formen, Symbole, Portraets, Klaenge, Daten, Prefabs, Resourcen }) Ordner(o);

            int geschrieben = 0;
            // ---- Bilder
            bool formen = neu || bauten;
            geschrieben += Png(Formen + "/Rund.png", () => RioHandyErzeugen.Rund(RioHandyVorlagen.RundPx, RioHandyVorlagen.RundRadius), formen);
            geschrieben += Png(Formen + "/RundKlein.png", () => RioHandyErzeugen.Rund(RioHandyVorlagen.KleinPx, RioHandyVorlagen.KleinRadius), formen);
            geschrieben += Png(Formen + "/RundGross.png", () => RioHandyErzeugen.Rund(RioHandyVorlagen.GrossPx, RioHandyVorlagen.GrossRadius), formen);
            geschrieben += Png(Formen + "/RundRand.png",
                               () => RioHandyErzeugen.RundRand(RioHandyVorlagen.RandPx, RioHandyVorlagen.RandRadius, RioHandyVorlagen.RandDicke), formen);
            geschrieben += Png(Formen + "/Kante.png",
                               () => RioHandyErzeugen.RundRand(RioHandyVorlagen.KantePx, RioHandyVorlagen.KanteRadius, RioHandyVorlagen.KanteDicke), formen);
            geschrieben += Png(Formen + "/Blende.png",
                               () => RioHandyErzeugen.RundRand(RioHandyVorlagen.BlendePx, RioHandyVorlagen.BlendeRadius, RioHandyVorlagen.BlendeDicke), formen);
            geschrieben += Png(Formen + "/Kreis.png", () => RioHandyErzeugen.Glyphe(128, p => p.magnitude - 63f), neu);
            geschrieben += Png(Formen + "/Schatten.png",
                               () => RioHandyErzeugen.Schatten(RioHandyVorlagen.SchattenPx, RioHandyVorlagen.SchattenRadius,
                                                               RioHandyVorlagen.SchattenWeich), neu);
            foreach (var s in RioHandyErzeugen.Symbole)
            {
                var form = s.form;
                geschrieben += Png(Symbole + "/" + s.name + ".png", () => RioHandyErzeugen.Glyphe(128, form), neu);
            }
            Texture2D scharf = null;
            geschrieben += Png(Bilder + "/Hintergrund.png", () => scharf = RioHandyErzeugen.Hintergrund(512, 1024), neu);
            geschrieben += Png(Bilder + "/HintergrundUnscharf.png", () =>
            {
                if (scharf == null) scharf = RioHandyErzeugen.Hintergrund(512, 1024);
                return RioHandyErzeugen.Unscharf(scharf, 4, 4, 3, 0.82f);
            }, neu);
            // Weitere Hintergruende zur Wahl (Einstellungen), je scharf und weichgezeichnet
            for (int i = 1; i < RioHandyVorlagen.Hintergruende.Length; i++)
            {
                int art = i;
                Texture2D bild = null;
                geschrieben += Png(HintergrundPfad(i, false), () => bild = RioHandyErzeugen.Hintergrund(512, 1024, art), neu);
                geschrieben += Png(HintergrundPfad(i, true), () =>
                {
                    if (bild == null) bild = RioHandyErzeugen.Hintergrund(512, 1024, art);
                    return RioHandyErzeugen.Unscharf(bild, 4, 4, 3, 0.82f);
                }, neu);
            }
            foreach (var v in RioHandyVorlagen.Kontakte)
            {
                var vorlage = v;
                geschrieben += Png(Portraets + "/" + v.datei + ".png", () => RioHandyVorlagen.PortraetRechnen(vorlage), neu);
            }
            AssetDatabase.Refresh();

            AlsSprite(Formen + "/Rund.png", RioHandyVorlagen.RundRadius + 2);
            AlsSprite(Formen + "/RundKlein.png", RioHandyVorlagen.KleinRadius + 2);
            AlsSprite(Formen + "/RundGross.png", RioHandyVorlagen.GrossRadius + 2);
            AlsSprite(Formen + "/RundRand.png", RioHandyVorlagen.RandRadius + 4);
            AlsSprite(Formen + "/Kante.png", RioHandyVorlagen.KanteRadius + 4);
            AlsSprite(Formen + "/Blende.png", RioHandyVorlagen.BlendeRadius + 4);
            AlsSprite(Formen + "/Kreis.png", 0);
            AlsSprite(Formen + "/Schatten.png", RioHandyVorlagen.SchattenRadius + RioHandyVorlagen.SchattenWeich);
            foreach (var s in RioHandyErzeugen.Symbole) AlsSprite(Symbole + "/" + s.name + ".png", 0);
            foreach (var v in RioHandyVorlagen.Kontakte) AlsSprite(Portraets + "/" + v.datei + ".png", 0);
            AlsBild(Bilder + "/Hintergrund.png");
            AlsBild(Bilder + "/HintergrundUnscharf.png");
            for (int i = 1; i < RioHandyVorlagen.Hintergruende.Length; i++)
            {
                AlsBild(HintergrundPfad(i, false));
                AlsBild(HintergrundPfad(i, true));
            }

            // ---- Toene
            foreach (var t in RioHandyErzeugen.Toene)
            {
                string pfad = Klaenge + "/" + t.name + ".wav";
                if (File.Exists(pfad) && !neu) continue;
                Wav(pfad, RioHandyErzeugen.Werte(t.name), RioHandyErzeugen.Rate);
                geschrieben++;
            }
            AssetDatabase.Refresh();

            // ---- Mittel
            string mittelPfad = Resourcen + "/" + RioHandyMittel.Name + ".asset";
            var m = AssetDatabase.LoadAssetAtPath<RioHandyMittel>(mittelPfad);
            if (m == null)
            {
                m = ScriptableObject.CreateInstance<RioHandyMittel>();
                AssetDatabase.CreateAsset(m, mittelPfad);
            }
            m.rund = Lade<Sprite>(Formen + "/Rund.png");
            m.rundKlein = Lade<Sprite>(Formen + "/RundKlein.png");
            m.rundGross = Lade<Sprite>(Formen + "/RundGross.png");
            m.rundRand = Lade<Sprite>(Formen + "/RundRand.png");
            m.kante = Lade<Sprite>(Formen + "/Kante.png");
            m.blende = Lade<Sprite>(Formen + "/Blende.png");
            m.kreis = Lade<Sprite>(Formen + "/Kreis.png");
            m.schatten = Lade<Sprite>(Formen + "/Schatten.png");
            m.hintergrund = Lade<Texture2D>(Bilder + "/Hintergrund.png");
            m.hintergrundUnscharf = Lade<Texture2D>(Bilder + "/HintergrundUnscharf.png");
            int nh = RioHandyVorlagen.Hintergruende.Length;
            m.hintergruende = new Texture2D[nh];
            m.hintergruendeUnscharf = new Texture2D[nh];
            m.hintergruende[0] = m.hintergrund;
            m.hintergruendeUnscharf[0] = m.hintergrundUnscharf;
            for (int i = 1; i < nh; i++)
            {
                m.hintergruende[i] = Lade<Texture2D>(HintergrundPfad(i, false));
                m.hintergruendeUnscharf[i] = Lade<Texture2D>(HintergrundPfad(i, true));
            }
            var symbole = new List<Sprite>();
            foreach (var s in RioHandyErzeugen.Symbole)
            {
                var sp = Lade<Sprite>(Symbole + "/" + s.name + ".png");
                if (sp != null) symbole.Add(sp);
            }
            m.symbole = symbole.ToArray();
            m.oeffnen = Lade<AudioClip>(Klaenge + "/Oeffnen.wav");
            m.schliessen = Lade<AudioClip>(Klaenge + "/Schliessen.wav");
            m.tippen = Lade<AudioClip>(Klaenge + "/Tippen.wav");
            m.nachricht = Lade<AudioClip>(Klaenge + "/Nachricht.wav");
            m.klingelton = Lade<AudioClip>(Klaenge + "/Klingelton.wav");
            m.klingeltoene = new AudioClip[RioHandyVorlagen.Klingeltoene.Length];
            for (int i = 0; i < m.klingeltoene.Length; i++)
                m.klingeltoene[i] = Lade<AudioClip>(Klaenge + "/" + RioHandyVorlagen.Klingeltoene[i].datei + ".wav");
            m.waehlen = Lade<AudioClip>(Klaenge + "/Waehlen.wav");
            m.ausloeser = Lade<AudioClip>(Klaenge + "/Ausloeser.wav");
            m.auflegen = Lade<AudioClip>(Klaenge + "/Auflegen.wav");
            m.wegpunkt = Lade<AudioClip>(Klaenge + "/Wegpunkt.wav");
            m.gehaeuse = MaterialAnlegen(Daten + "/Handy_Gehaeuse.mat", RioHandyFarben.Gehaeuse, false, neu);
            m.bildschirm = MaterialAnlegen(Daten + "/Handy_Bildschirm.mat", RioHandyFarben.Waldgruen, true, neu);

            // ---- Kontakte und Dialoge
            var kontakte = new List<RioKontakt>();
            foreach (var v in RioHandyVorlagen.Kontakte)
            {
                string pfad = Daten + "/" + v.datei + ".asset";
                var k = AssetDatabase.LoadAssetAtPath<RioKontakt>(pfad);
                if (k == null || neu)
                {
                    var bild = Lade<Sprite>(Portraets + "/" + v.datei + ".png");
                    var frisch = RioHandyVorlagen.KontaktBauen(v, bild, out var anruf, out var eingehend);
                    frisch.anrufDialog = Speichern(anruf, Daten + "/" + v.datei + "_Anruf.asset");
                    frisch.eingehenderDialog = Speichern(eingehend, Daten + "/" + v.datei + "_Eingehend.asset");
                    k = Speichern(frisch, pfad);
                }
                kontakte.Add(k);
            }
            // Eigene Kontakte, die schon eingetragen waren, bleiben dahinter
            if (m.kontakte != null)
                foreach (var k in m.kontakte)
                    if (k != null && !kontakte.Contains(k)) kontakte.Add(k);
            m.kontakte = kontakte.ToArray();
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            // ---- Prefabs (in einer leeren Zusatzszene gebaut)
            var apps = new List<RioHandyMittel.App>();
            var aktiv = SceneManager.GetActiveScene();
            Scene werkbank = default;
            try
            {
                werkbank = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(werkbank);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Rio] Keine Zusatzszene moeglich (" + e.Message + "), baue in der offenen Szene.");
            }
            try
            {
                var bau = new RioHandyBau(m);
                foreach (var v in RioHandyVorlagen.Apps)
                {
                    string pfad = Prefabs + "/App_" + v.name + ".prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<RioHandyApp>(pfad);
                    if (prefab == null || neu || bauten)
                    {
                        var app = v.bauen(bau);
                        prefab = PrefabUtility.SaveAsPrefabAsset(app.gameObject, pfad).GetComponent<RioHandyApp>();
                        Object.DestroyImmediate(app.gameObject);
                        geschrieben++;
                    }
                    // Farben und Symbole, die jemand im Asset geaendert hat, bleiben
                    var alt = Suchen(m.apps, v.name);
                    apps.Add(new RioHandyMittel.App
                    {
                        name = v.name,
                        symbol = alt != null && alt.symbol != null && !neu ? alt.symbol : Lade<Sprite>(Symbole + "/" + v.symbol + ".png"),
                        farbe = alt != null && !neu ? alt.farbe : v.farbe,
                        zeichen = alt != null && !neu ? alt.zeichen : v.zeichen,
                        prefab = prefab,
                    });
                }
                string anrufPfad = Prefabs + "/Anruf.prefab";
                var anrufPrefab = AssetDatabase.LoadAssetAtPath<RioHandyApp>(anrufPfad);
                if (anrufPrefab == null || neu || bauten)
                {
                    var anruf = RioHandyAnruf.Bauen(bau);
                    anrufPrefab = PrefabUtility.SaveAsPrefabAsset(anruf.gameObject, anrufPfad).GetComponent<RioHandyApp>();
                    Object.DestroyImmediate(anruf.gameObject);
                    geschrieben++;
                }
                m.anruf = anrufPrefab;
            }
            finally
            {
                if (werkbank.IsValid())
                {
                    if (aktiv.IsValid()) SceneManager.SetActiveScene(aktiv);
                    EditorSceneManager.CloseScene(werkbank, true);
                }
            }
            // Eigene Apps (auch Vollbild-Apps wie die Shops), die schon eingetragen
            // waren, bleiben - vor den Einstellungen, ausser den weggelassenen
            int vorEinstellungen = apps.FindIndex(a => a.name == "Einstellungen");
            if (vorEinstellungen < 0) vorEinstellungen = apps.Count;
            if (m.apps != null)
                foreach (var a in m.apps)
                    if (a != null && (a.prefab != null || a.vollbild != null) && Suchen(apps.ToArray(), a.name) == null
                        && System.Array.IndexOf(RioHandyVorlagen.Weggelassen, a.name) < 0) apps.Insert(vorEinstellungen++, a);
            foreach (var weg in RioHandyVorlagen.Weggelassen)
            {
                string pfad = Prefabs + "/App_" + weg + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(pfad) != null && AssetDatabase.DeleteAsset(pfad))
                    Debug.Log("[Rio] Weggelassen: " + pfad);
            }
            m.apps = apps.ToArray();
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            string meldung = "[Rio] Handy eingerichtet: " + geschrieben + " Dateien neu, " + m.apps.Length + " Apps, "
                           + m.kontakte.Length + " Kontakte.";
            Debug.Log(meldung);
            return meldung;
        }

        // ------------------------------------------------ Hilfen

        static string HintergrundPfad(int i, bool unscharf) =>
            Bilder + "/Hintergrund_" + RioHandyVorlagen.Hintergruende[i] + (unscharf ? "_Unscharf" : "") + ".png";

        static RioHandyMittel.App Suchen(RioHandyMittel.App[] apps, string name)
        {
            if (apps == null) return null;
            foreach (var a in apps)
                if (a != null && a.name == name) return a;
            return null;
        }

        static void Ordner(string pfad)
        {
            if (AssetDatabase.IsValidFolder(pfad)) return;
            string eltern = Path.GetDirectoryName(pfad).Replace('\\', '/');
            Ordner(eltern);
            AssetDatabase.CreateFolder(eltern, Path.GetFileName(pfad));
        }

        static int Png(string pfad, System.Func<Texture2D> rechnen, bool neu)
        {
            if (File.Exists(pfad) && !neu) return 0;
            var tex = rechnen();
            File.WriteAllBytes(pfad, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return 1;
        }

        static void AlsSprite(string pfad, int rand)
        {
            var imp = AssetImporter.GetAtPath(pfad) as TextureImporter;
            if (imp == null) return;
            var rahmen = new Vector4(rand, rand, rand, rand);
            if (imp.textureType == TextureImporterType.Sprite && imp.spriteBorder == rahmen && imp.mipmapEnabled
                && imp.filterMode == FilterMode.Trilinear && imp.spritePixelsPerUnit == 100f) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 100f;
            imp.spriteBorder = rahmen;
            // Mipmaps: Symbole und Ecken werden stark verkleinert gezeigt - ohne pixeln sie
            imp.mipmapEnabled = true;
            imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            imp.alphaIsTransparency = true;
            imp.sRGBTexture = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Trilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            var s = new TextureImporterSettings();
            imp.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(s);
            imp.SaveAndReimport();
        }

        static void AlsBild(string pfad)
        {
            var imp = AssetImporter.GetAtPath(pfad) as TextureImporter;
            if (imp == null) return;
            if (imp.textureType == TextureImporterType.Default && !imp.mipmapEnabled && imp.wrapMode == TextureWrapMode.Clamp) return;
            imp.textureType = TextureImporterType.Default;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.sRGBTexture = true;
            imp.maxTextureSize = 1024;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }

        static void Wav(string pfad, float[] werte, int rate)
        {
            using (var f = new FileStream(pfad, FileMode.Create))
            using (var w = new BinaryWriter(f))
            {
                int bytes = werte.Length * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + bytes);
                w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(rate);
                w.Write(rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(bytes);
                for (int i = 0; i < werte.Length; i++)
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(werte[i] * 32767f), -32768, 32767));
            }
        }

        static Material MaterialAnlegen(string pfad, Color farbe, bool leuchtet, bool neu)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(pfad);
            if (mat != null && !neu) return mat;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, pfad);
            }
            else mat.shader = shader;
            mat.SetColor("_BaseColor", farbe);
            mat.SetFloat("_Smoothness", leuchtet ? 0.85f : 0.55f);
            if (leuchtet)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", farbe * 1.4f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Speichern; gibt es die Datei schon, wird sie ueberschrieben (die GUID bleibt).</summary>
        static T Speichern<T>(T obj, string pfad) where T : ScriptableObject
        {
            var alt = AssetDatabase.LoadAssetAtPath<T>(pfad);
            if (alt == null)
            {
                obj.name = Path.GetFileNameWithoutExtension(pfad);
                AssetDatabase.CreateAsset(obj, pfad);
                return obj;
            }
            EditorUtility.CopySerialized(obj, alt);
            alt.name = Path.GetFileNameWithoutExtension(pfad);
            EditorUtility.SetDirty(alt);
            Object.DestroyImmediate(obj);
            return alt;
        }

        static T Lade<T>(string pfad) where T : Object => AssetDatabase.LoadAssetAtPath<T>(pfad);
    }
}
