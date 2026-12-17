using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Rio.Handy.EditorTools
{
    /// <summary>
    /// Tools → Rio → Handy → Browser einrichten (RioWave + Submundo): die beiden
    /// Browser des Handys. Alles auf Englisch, nur erfundene Marken.
    ///
    ///  - Shops/RioNet/Seite_*.asset (RioSiteTheme): eine je Website
    ///  - Shops/RioNet/RioWave.asset, SUBMUNDO.asset (RioNetDaten)
    ///  - Prefabs/Vollbild/App_RioWave.prefab, App_SUBMUNDO.prefab (RioAppBrowser)
    ///  - Kataloge Autos (RioWave), Verstecke und Daten (Submundo) mit Prefabs
    ///  - Resources/RioKrypto.asset (Coins, Wochenkurse, Ereignisse)
    ///  - Symbole App_RioWave (bunte Welle) und App_SUBMUNDO (rotes S)
    ///  - Homescreen: Nachrichten, Kontakte, Karte, Kamera, Galerie, RioWave,
    ///    Submundo, Radio, Einstellungen. Die alten Website-Apps (Clothing,
    ///    Imóveis, Armas, Hehler, Aktien, Wetten, Wetter, Banco) leben als
    ///    Websites weiter.
    ///
    /// Vorher muessen „Alles einrichten“ und „Handy-Erweiterung einrichten“
    /// gelaufen sein (Symbole und App-Prefabs der Seiten). Die Seiten werden
    /// bei jedem Lauf auf die Tabellen hier gesetzt.
    /// </summary>
    public static partial class RioNetWerkzeug
    {
        const string Wurzel = "Assets/RioHandy";
        const string Ablage = Wurzel + "/Shops/RioNet";
        const string Shops = Wurzel + "/Shops";
        const string Prefabs = Wurzel + "/Prefabs/Vollbild";
        const string Symbole = Wurzel + "/Bilder/Symbole";
        const string Resourcen = Wurzel + "/Resources";

        const RioZahlart Banco = RioZahlart.Banco;
        const RioZahlart BancoBar = RioZahlart.Banco | RioZahlart.Bargeld;
        const RioZahlart BarKrypto = RioZahlart.Bargeld | RioZahlart.Krypto;

        [MenuItem("Tools/Rio/Handy/Browser einrichten (RioWave + Submundo)")]
        public static void Menue() => Einrichten();

        public static string Einrichten()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Rio] Browser einrichten geht nur ausserhalb des Play-Modus.");
                return "Play-Modus";
            }
            foreach (var o in new[] { Ablage, Prefabs, Symbole, Resourcen }) Ordner(o);
            int dateien = 0;
            dateien += GlobusSchreiben(false);
            dateien += AtlasSchreiben(false);
            Krypto(ref dateien);

            // Kataloge der neuen Seiten
            var autos = KatalogPrefab("App_Autos", Autos(ref dateien), ref dateien);
            var verstecke = KatalogPrefab("App_Verstecke", Verstecke(ref dateien), ref dateien);
            var akten = KatalogPrefab("App_Daten", Daten(ref dateien), ref dateien);

            // Websites
            var s = new Dictionary<string, RioSiteTheme>();
            foreach (var (datei, fuellen) in Seiten())
            {
                var a = Asset<RioSiteTheme>(Ablage + "/Seite_" + datei + ".asset", ref dateien, out _);
                Leeren(a);
                fuellen(a);
                s[datei] = a;
            }
            RioVollbildApp App(string name) => AssetDatabase.LoadAssetAtPath<RioVollbildApp>(Prefabs + "/" + name + ".prefab");
            s["Kleidung"].seite = App("App_Kleidung");
            s["Imoveis"].seite = App("App_Imoveis");
            s["Wetten"].seite = App("App_Wetten");
            s["Aktien"].seite = App("App_Aktien");
            s["autos"].seite = autos;
            s["Armas"].seite = App("App_Armas");
            s["Hehler"].seite = App("App_Hehler");
            s["refugios"].seite = verstecke;
            s["arquivo"].seite = akten;
            var fehlt = new List<string>();
            foreach (var paar in s)
            {
                if (paar.Value.seite == null && paar.Value.eigen == RioNetEigen.Keine && paar.Value.fakeTitel == null) fehlt.Add(paar.Key);
                EditorUtility.SetDirty(paar.Value);
            }
            Verknuepfen(s);

            // Browser-Daten
            var wave = Asset<RioNetDaten>(Ablage + "/RioWave.asset", ref dateien, out _);
            WaveFuellen(wave, s);
            wave.marke = Marke("App_RioWave", false);
            var sub = Asset<RioNetDaten>(Ablage + "/SUBMUNDO.asset", ref dateien, out _);
            SubFuellen(sub, s);
            sub.marke = Marke("App_SUBMUNDO", true);
            EditorUtility.SetDirty(wave);
            EditorUtility.SetDirty(sub);
            var waveApp = BrowserPrefab("App_RioWave", wave, ref dateien);
            var subApp = BrowserPrefab("App_SUBMUNDO", sub, ref dateien);

            string bericht = Homescreen(waveApp, subApp);
            AssetDatabase.SaveAssets();

            string meldung = "[Rio] Browser eingerichtet: " + dateien + " Dateien neu. " + bericht
                             + (fehlt.Count > 0 ? " Ohne App (erst Handy-Erweiterung einrichten): " + string.Join(", ", fehlt) : "");
            Debug.Log(meldung);
            return meldung;
        }

        // ------------------------------------------------ Handy

        static string Homescreen(RioAppBrowser wave, RioAppBrowser sub)
        {
            var m = AssetDatabase.LoadAssetAtPath<RioHandyMittel>(Resourcen + "/" + RioHandyMittel.Name + ".asset");
            if (m == null) return "RioHandyMittel fehlt - erst Tools/Rio/Handy/Alles einrichten.";
            var alt = new List<RioHandyMittel.App>(m.apps ?? new RioHandyMittel.App[0]);
            RioHandyMittel.App Hol(string name) => alt.Find(a => a != null && a.name == name);

            // Diese Apps bleiben (Reihenfolge wie im Prompt), die Browser kommen nach der Karte
            var neu = new List<RioHandyMittel.App>();
            foreach (var name in new[] { "Nachrichten", "Kontakte", "Karte" })
                if (Hol(name) is { } a) neu.Add(a);
            neu.Add(Browser(Hol("RioWave") ?? Hol("RioNet"), "RioWave", wave, Marke("App_RioWave", false), 0x3A0CA3, 0xFFFFFF));
            neu.Add(Browser(Hol("SUBMUNDO") ?? Hol("Submundo"), "Submundo", sub, Marke("App_SUBMUNDO", true), 0x0C0B0F, 0xE0183C));
            foreach (var name in new[] { "Kamera", "Galerie", "Radio", "Einstellungen" })
                if (Hol(name) is { } a) neu.Add(a);
            // Unbekannte eigene Apps (keine Website) bleiben vor den Einstellungen
            var weg = new List<string>();
            foreach (var a in alt)
            {
                if (a == null || neu.Contains(a)) continue;
                bool website = a.vollbild is RioAppBrowser || a.vollbild is RioShopApp || a.vollbild is RioAppWetten
                               || a.vollbild is RioAppWetter || a.prefab is RioAppBank
                               || a.name is "Banco" or "Clothing" or "Imóveis" or "Escort" or "Armas" or "Hehler" or "Aktien"
                                   or "Wetten" or "Wetter" or "RioNet" or "SUBMUNDO";
                if (website) weg.Add(a.name);
                else neu.Insert(Mathf.Max(0, neu.Count - 1), a);
            }
            m.apps = neu.ToArray();
            EditorUtility.SetDirty(m);
            return m.apps.Length + " Symbole im Handy" + (weg.Count > 0 ? ", entfernt: " + string.Join(", ", weg) : "") + ".";
        }

        static RioHandyMittel.App Browser(RioHandyMittel.App a, string name, RioAppBrowser browser, Sprite symbol, int farbe, int zeichen)
        {
            a ??= new RioHandyMittel.App();
            a.name = name;
            a.symbol = symbol;
            a.farbe = RioHandyFarben.Hex(farbe);
            a.zeichen = RioHandyFarben.Hex(zeichen);
            a.vollbild = browser;
            a.prefab = null;
            a.adresse = "";
            return a;
        }

        static RioAppBrowser BrowserPrefab(string name, RioNetDaten d, ref int dateien)
        {
            string pfad = Prefabs + "/" + name + ".prefab";
            var da = AssetDatabase.LoadAssetAtPath<RioAppBrowser>(pfad);
            if (da != null)
            {
                da.daten = d;
                EditorUtility.SetDirty(da);
                PrefabUtility.SavePrefabAsset(da.gameObject);
                return da;
            }
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            try
            {
                go.AddComponent<RioAppBrowser>().daten = d;
                dateien++;
                return PrefabUtility.SaveAsPrefabAsset(go, pfad).GetComponent<RioAppBrowser>();
            }
            finally { Object.DestroyImmediate(go); }
        }

        static RioAppKatalog KatalogPrefab(string name, RioShopKatalog k, ref int dateien)
        {
            string pfad = Prefabs + "/" + name + ".prefab";
            var da = AssetDatabase.LoadAssetAtPath<RioAppKatalog>(pfad);
            if (da != null)
            {
                if (da.katalog != k)
                {
                    da.katalog = k;
                    EditorUtility.SetDirty(da);
                    PrefabUtility.SavePrefabAsset(da.gameObject);
                }
                return da;
            }
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            try
            {
                go.AddComponent<RioAppKatalog>().katalog = k;
                dateien++;
                return PrefabUtility.SaveAsPrefabAsset(go, pfad).GetComponent<RioAppKatalog>();
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------ Krypto

        static void Krypto(ref int dateien)
        {
            string pfad = Resourcen + "/" + RioKryptoDaten.Name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<RioKryptoDaten>(pfad) != null) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<RioKryptoDaten>(), pfad);
            dateien++;
        }

        // ------------------------------------------------ Kataloge

        static RioShopKatalog Katalog(string ordner, string titel, string unterzeile, int akzent, string[] kategorien, ref int dateien)
        {
            Ordner(Shops + "/" + ordner);
            var k = Asset<RioShopKatalog>(Shops + "/" + ordner + "/Katalog.asset", ref dateien, out _);
            k.titel = titel;
            k.unterzeile = unterzeile;
            k.akzent = RioHandyFarben.Hex(akzent);
            k.kategorien = kategorien;
            k.meineReiter = "Owned";
            k.verkaufAnteil = 0f;
            k.artikel = Array.Empty<RioShopArtikel>();
            EditorUtility.SetDirty(k);
            return k;
        }

        static void Artikel(RioShopKatalog k, string ordner, string datei, string name, string zeile, string text, int preis, int kategorie,
                            int rang, int farbe, RioKatalogArtikel.BildArt bild, ref int dateien)
        {
            var a = Asset<RioKatalogArtikel>(Shops + "/" + ordner + "/" + datei + ".asset", ref dateien, out _);
            a.id = ordner.ToLowerInvariant() + "_" + datei.ToLowerInvariant();
            a.anzeigeName = name;
            a.zeile = zeile;
            a.beschreibung = text;
            a.preis = preis;
            a.kategorie = kategorie;
            a.rangNoetig = rang;
            a.farbe = RioHandyFarben.Hex(farbe);
            a.bildArt = bild;
            a.bild = null;
            a.bildIstPlatzhalter = true;
            EditorUtility.SetDirty(a);
            var l = new List<RioShopArtikel>(k.artikel) { a };
            k.artikel = l.ToArray();
        }

        static RioShopKatalog Autos(ref int dateien)
        {
            const string o = "Autos";
            var k = Katalog(o, "Turbo Tony's Cars", "Every car a bargain. Every bargain final.", 0xCC2222, new[] { "Cars", "Bargains" }, ref dateien);
            var auto = RioKatalogArtikel.BildArt.Auto;
            var kombi = RioKatalogArtikel.BildArt.Kombi;
            Artikel(k, o, "vento", "Vento Hatch", "Compact · 3 doors · 1 previous owner*", "Zippy, cheap, red. *The owner is still inside, kidding.", 38900, 0, 0, 0xD7263D, auto, ref dateien);
            Artikel(k, o, "lagoa", "Lagoa Cabrio", "Soft top · sea breeze included", "Roof down, music up. Sand in the seats is a feature.", 92500, 0, 1, 0x1E88E5, auto, ref dateien);
            Artikel(k, o, "morro", "Morro Pickup", "Climbs any hill · carries anything", "Built for steep streets and questionable cargo.", 61000, 0, 0, 0x6D8B3A, kombi, ref dateien);
            Artikel(k, o, "copa_gt", "Copa GT Turbo", "Sports · 0-100 in 3.9 s", "Loud, fast and very, very orange.", 245000, 0, 3, 0xFF8A00, auto, ref dateien);
            Artikel(k, o, "familia", "Família Wagon 2000", "Station wagon · 7 seats · 1 working", "Room for the whole family, the dog and the neighbour's dog.", 18990, 1, 0, 0x8D6E63, kombi, ref dateien);
            Artikel(k, o, "misterio", "Mystery Deal", "Engine not included", "Tony swears it is a car. It has at least one wheel.", 49, 1, 0, 0x9E9E9E, auto, ref dateien);
            return k;
        }

        static RioShopKatalog Verstecke(ref int dateien)
        {
            const string o = "Verstecke";
            var k = Katalog(o, "Safehouses", "Private property. No questions. No neighbours.", 0xCD163B,
                            new[] { "Hideouts", "Weapon caches", "Drug labs" }, ref dateien);
            var v = RioKatalogArtikel.BildArt.Versteck;
            var w = RioKatalogArtikel.BildArt.Waffenlager;
            var l = RioKatalogArtikel.BildArt.Labor;
            Artikel(k, o, "container", "Container Bay 7", "Hideout · Port", "A shipping container that never ships. Bed, lamp, lock.", 45000, 0, 0, 0x5E6A75, v, ref dateien);
            Artikel(k, o, "vidigal", "Rooftop Shack · Vidigal", "Hideout · Hillside", "See everyone coming up the stairs. Nobody sees you.", 70000, 0, 1, 0x8A6242, v, ref dateien);
            Artikel(k, o, "tunel", "Tunnel Room · Centro", "Hideout · Underground", "Old service tunnel behind a bakery wall. Smells like bread.", 120000, 0, 2, 0x4A4A55, v, ref dateien);
            Artikel(k, o, "porao", "Crate Cellar", "Weapon cache · Zona Norte", "A cellar full of empty crates. Fill them yourself.", 30000, 1, 0, 0x6B5B3E, w, ref dateien);
            Artikel(k, o, "barco", "Boat Locker · Niterói", "Weapon cache · Marina", "A locker under a fishing boat. The fish do not talk.", 85000, 1, 2, 0x2E5E7E, w, ref dateien);
            Artikel(k, o, "cozinha", "Kitchen Lab", "Drug lab · Small", "Two burners, one window, zero inspections.", 60000, 2, 1, 0x3C7A45, l, ref dateien);
            Artikel(k, o, "galpao", "Warehouse Lab", "Drug lab · Large", "Industrial ventilation and a very loud fan as cover.", 180000, 2, 3, 0x2F8F5B, l, ref dateien);
            return k;
        }

        static RioShopKatalog Daten(ref int dateien)
        {
            const string o = "Daten";
            var k = Katalog(o, "Data & Blueprints", "Fresh leaks. Old plans. Delivered as files.", 0xCD163B,
                            new[] { "Data", "Blueprints" }, ref dateien);
            var akte = RioKatalogArtikel.BildArt.Akte;
            var plan = RioKatalogArtikel.BildArt.Bauplan;
            Artikel(k, o, "guardas", "Guard Rota · Central Bank", "Data · shift times", "Who stands where, and when they take their coffee break.", 12000, 0, 0, 0x7A6E5A, akte, ref dateien);
            Artikel(k, o, "manifesto", "Customs Manifest · Port", "Data · container list", "Which container holds what. Some of it is even true.", 8500, 0, 0, 0x5A6E7A, akte, ref dateien);
            Artikel(k, o, "patrulha", "Police Patrol Times", "Data · weekly", "Patrol routes for the south zone. Expires on Sunday.", 6000, 0, 0, 0x3A4E7A, akte, ref dateien);
            Artikel(k, o, "joalheria", "Vault Blueprint · Jewellery Store", "Blueprint · 2 floors", "Vault door, alarm panel and the back stairs.", 25000, 1, 1, 0x1E5AA8, plan, ref dateien);
            Artikel(k, o, "museu", "Museum Floor Plan", "Blueprint · 3 floors", "Every room, every camera, every very old vase.", 40000, 1, 2, 0x1E5AA8, plan, ref dateien);
            Artikel(k, o, "cassino", "Casino Back Office Plan", "Blueprint · basement", "Counting room, cash lift and the manager's secret door.", 65000, 1, 3, 0x1E5AA8, plan, ref dateien);
            return k;
        }

        // ------------------------------------------------ Symbole

        static float Box(Vector2 p, Vector2 c, Vector2 h)
        {
            var d = new Vector2(Mathf.Abs(p.x - c.x) - h.x, Mathf.Abs(p.y - c.y) - h.y);
            return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
        }

        /// <summary>Bunte Welle (RioWave) bzw. scharfes rotes S (Submundo, weiss: das Handy faerbt es rot).</summary>
        static Sprite Marke(string name, bool privat)
        {
            const string Kennung = "Browser-Symbol v4";
            string pfad = Symbole + "/" + name + ".png";
            if (!File.Exists(pfad) || AssetImporter.GetAtPath(pfad) is not TextureImporter alt || alt.userData != Kennung)
            {
                const int n = 256;
                float einheit = 128f / n;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color32[n * n];
                Color[] wellen = { RioHandyFarben.Hex(0xFF2E93), RioHandyFarben.Hex(0xFFE600), RioHandyFarben.Hex(0x00E5FF) };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        var p = new Vector2((x + 0.5f - n * 0.5f) * einheit, (y + 0.5f - n * 0.5f) * einheit);
                        Color c = Color.white;
                        float d;
                        if (!privat)
                        {
                            // Drei Wellen untereinander, jede in ihrer Farbe
                            d = 999f;
                            for (int i = 0; i < 3; i++)
                            {
                                float mitte = 26f - i * 26f;
                                float welle = mitte + 9f * Mathf.Sin(p.x * 0.085f + i * 0.9f);
                                float di = Mathf.Max(Mathf.Abs(p.y - welle) - 7.5f, Mathf.Abs(p.x) - 52f);
                                if (di < d)
                                {
                                    d = di;
                                    c = wellen[i];
                                }
                            }
                        }
                        else
                        {
                            // Kantiges S, schraeg: drei Balken, zwei Stuetzen, Enden spitz abgeschnitten
                            var q = new Vector2(p.x - p.y * 0.22f, p.y);
                            d = Mathf.Min(Mathf.Min(Box(q, new Vector2(2f, 38f), new Vector2(32f, 8f)), Box(q, new Vector2(0f, 0f), new Vector2(32f, 8f))),
                                          Mathf.Min(Box(q, new Vector2(-2f, -38f), new Vector2(32f, 8f)),
                                                    Mathf.Min(Box(q, new Vector2(-24f, 19f), new Vector2(8f, 19f)), Box(q, new Vector2(24f, -19f), new Vector2(8f, 19f)))));
                            // Haken oben rechts und unten links (sonst liest man eine 5), schraeg angeschnitten
                            d = Mathf.Min(d, Mathf.Max(Box(q, new Vector2(26f, 26f), new Vector2(8f, 12f)), (q.y - q.x) - 4f));
                            d = Mathf.Min(d, Mathf.Max(Box(q, new Vector2(-26f, -26f), new Vector2(8f, 12f)), (q.x - q.y) - 4f));
                            // Aussenecken oben links und unten rechts scharf abschraegen
                            d = Mathf.Max(d, (-q.x + q.y - 62f) * 0.7071f);
                            d = Mathf.Max(d, (q.x - q.y - 62f) * 0.7071f);
                        }
                        float a = Mathf.Clamp01(0.5f - d / einheit);
                        px[y * n + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)Mathf.RoundToInt(a * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, false);
                File.WriteAllBytes(pfad, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(pfad, ImportAssetOptions.ForceUpdate);
                var imp = (TextureImporter)AssetImporter.GetAtPath(pfad);
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = true;
                imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Trilinear;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.userData = Kennung;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(pfad);
        }

        static int GlobusSchreiben(bool neu)
        {
            string pfad = Symbole + "/App_RioNet.png";
            if (File.Exists(pfad) && !neu) return 0;
            foreach (var e in RioHandyErzeugen.Symbole)
            {
                if (e.name != "App_RioNet") continue;
                var tex = RioHandyErzeugen.Glyphe(128, e.form);
                File.WriteAllBytes(pfad, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            AssetDatabase.ImportAsset(pfad, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(pfad) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = true;
                imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return 1;
        }

        static int AtlasSchreiben(bool neu)
        {
            string pfad = Resourcen + "/" + RioNetGrafik.AtlasName + ".png";
            int n = 0;
            if (!File.Exists(pfad) || neu)
            {
                var tex = RioNetGrafik.AtlasRechnen();
                File.WriteAllBytes(pfad, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(pfad, ImportAssetOptions.ForceUpdate);
                n = 1;
            }
            var imp = AssetImporter.GetAtPath(pfad) as TextureImporter;
            if (imp != null && (imp.textureType != TextureImporterType.Default || !imp.mipmapEnabled || imp.npotScale != TextureImporterNPOTScale.None
                                || imp.filterMode != FilterMode.Trilinear))
            {
                imp.textureType = TextureImporterType.Default;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.mipmapEnabled = true;
                imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                imp.alphaIsTransparency = true;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.sRGBTexture = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Trilinear;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            return n;
        }

        // ------------------------------------------------ Websites

        static Color C(int rgb, float a = 1f)
        {
            var c = RioHandyFarben.Hex(rgb);
            c.a = a;
            return c;
        }

        static RioVollbild.Farben F(int grund, int flaeche, int karte, int karteHell, int braun, int braunHell,
                                    int text, int textLeise, int gruen, int rot) => new RioVollbild.Farben
        {
            grund = C(grund), flaeche = C(flaeche), karte = C(karte), karteHell = C(karteHell),
            braun = C(braun), braunHell = C(braunHell), text = C(text), textLeise = C(textLeise),
            gruen = C(gruen), rot = C(rot),
        };

        /// <summary>Alles zuruecksetzen, was eine Tabelle nicht setzt (sonst bliebe Altes stehen).</summary>
        static void Leeren(RioSiteTheme t)
        {
            t.seite = null;
            t.eigen = RioNetEigen.Keine;
            t.zahlarten = Banco;
            t.sauber = false;
            t.kategorie = "";
            t.beschreibung = "";
            t.kopfBild = null;
            t.werbung = Array.Empty<RioSiteTheme>();
            t.fakeTitel = null;
            t.fakeText = null;
            t.fakeKnopf = null;
            t.fakeZiel = null;
            t.fakeMeldung = "Nothing happened. Obviously.";
            t.sticker = Array.Empty<string>();
            t.lauftexte = Array.Empty<string>();
        }

        static void Kopf(RioSiteTheme t, string adresse, string kurz, string symbol, bool lesezeichen, string logo, string slogan,
                         float schraeg, string banner, string[] lauf, params string[] sticker)
        {
            t.adresse = adresse;
            t.kurzName = kurz;
            t.symbol = symbol;
            t.lesezeichen = lesezeichen;
            t.logo = logo;
            t.slogan = slogan;
            t.schraeg = schraeg;
            t.bannerText = banner;
            t.lauftexte = lauf;
            t.sticker = sticker;
        }

        static void Farben(RioSiteTheme t, RioVollbild.Farben f, int akzent, int kopf, int kopf2, int logo, int logoRand, int slogan,
                           int lauf, int laufText, Color muster, Color rand)
        {
            t.farben = f;
            t.akzent = C(akzent);
            t.kopf = C(kopf);
            t.kopf2 = C(kopf2);
            t.logoFarbe = C(logo);
            t.logoRand = C(logoRand);
            t.sloganFarbe = C(slogan);
            t.lauf = C(lauf);
            t.laufText = C(laufText);
            t.musterFarbe = muster;
            t.rand = rand;
        }

        static void Stil(RioSiteTheme t, RioNetSchrift schrift, bool gross, bool kursiv, bool schatten, RioNetForm form, RioNetMuster muster,
                         RioNetEffekt effekte, int besucher, float sterne, int bewertungen, float popupChance)
        {
            t.schrift = schrift;
            t.grossbuchstaben = gross;
            t.kursiv = kursiv;
            t.schatten = schatten;
            t.form = form;
            t.muster = muster;
            t.effekte = effekte;
            t.besucher = besucher;
            t.sterne = sterne;
            t.bewertungen = bewertungen;
            t.popupChance = popupChance;
            t.popupAbstand = new Vector2(8f, 15f);
        }

        static void Fake(RioSiteTheme t, string titel, string text, string knopf, string meldung)
        {
            t.fakeTitel = titel;
            t.fakeText = text;
            t.fakeKnopf = knopf;
            t.fakeMeldung = meldung;
        }

        /// <summary>Submundo-Seite: dunkel, rot, ruhig. Bezahlt wird bar oder mit Krypto, nie Banco.</summary>
        static void Unterwelt(RioSiteTheme t, string adresse, string kurz, string symbol, string kategorie, string beschreibung, RioZahlart zahlarten)
        {
            t.adresse = adresse;
            t.kurzName = kurz;
            t.symbol = symbol;
            t.lesezeichen = true;
            t.kategorie = kategorie;
            t.beschreibung = beschreibung;
            t.zahlarten = zahlarten;
            t.logo = kurz.ToUpperInvariant();
            t.slogan = beschreibung;
            t.schraeg = 0f;
            t.bannerText = "";
            Farben(t, F(0x0C0B0F, 0x15131A, 0x1D1B23, 0x26232D, 0x3A1520, 0x56202F, 0xEEEAF2, 0xB4B0BC, 0x2F8F5B, 0xCD163B),
                   0xCD163B, 0x15131A, 0x0C0B0F, 0xEEEAF2, 0xCD163B, 0xB4B0BC, 0x15131A, 0xB4B0BC, C(0xCD163B, 0.06f), C(0x000000, 0f));
            Stil(t, RioNetSchrift.Normal, false, false, false, RioNetForm.Fase, RioNetMuster.Keins, RioNetEffekt.Keine, 0, 0f, 0, 0f);
        }

        static IEnumerable<(string, Action<RioSiteTheme>)> Seiten()
        {
            // ---------------- RioWave: Shops
            yield return ("Kleidung", t =>
            {
                Kopf(t, "www.megasale-wear.rio", "Mega Sale Wear", "App_Kleidung", true, "MEGA SALE WEAR",
                     "Everything must go! Since 2009.", -5f, "-90% ON EVERYTHING (ALMOST)",
                     new[] { "MEGA DISCOUNT -90%*", "*on double the price", "Today only! (Every day)", "Free shipping from R$ 999.999", "Always fits. Never returns." },
                     "-90%!!!", "TODAY ONLY!");
                Farben(t, F(0xFFE3F1, 0xFFD0E8, 0xFFFFFF, 0xFFF7FB, 0xFFB3D9, 0xFF8FC7, 0x3A0A24, 0x7A3A5C, 0x0FA14B, 0xE0004D),
                       0xFF1493, 0xFF4FB3, 0xFFE600, 0xFFFFFF, 0xE0007A, 0x3A0A24, 0xFFE600, 0xC8006C, C(0xFF9AD5, 0.5f), C(0xFF1493));
                Stil(t, RioNetSchrift.Normal, true, true, false, RioNetForm.Rund, RioNetMuster.Streifen,
                     RioNetEffekt.Countdown | RioNetEffekt.Glitzer | RioNetEffekt.Blinken, 9999, 4.9f, 2, 0.5f);
            });
            yield return ("Imoveis", t =>
            {
                Kopf(t, "www.dreamhomes-top10.rio", "Dream Homes Top 10", "App_Imoveis", true, "DREAM HOMES TOP 10",
                     "Your dream home is waiting. So is the agent. He is already grinning.", -3f, "DREAM HOME! NOW! RIGHT NOW!",
                     new[] { "Penthouse with sea view* (*at low tide)", "Commission only 49%!", "Buy now, before the hill slides!", "Viewings by photo only", "Your neighbours are guaranteed rich. Don't ask how." },
                     "TOP 10!", "LUXURY!!!");
                Farben(t, F(0x0E1F4D, 0x15296A, 0x1C3480, 0x25409A, 0x6A1B6E, 0x8E2A93, 0xFFF6D6, 0xD9CFA8, 0x3DDC84, 0xFF4F6E),
                       0xE8B400, 0xE81E9A, 0x1A3FB8, 0xFFD700, 0x6A0F4D, 0xFFFFFF, 0xFFD700, 0x5A0C42, C(0xFFD700, 0.35f), C(0xFFD700));
                Stil(t, RioNetSchrift.Normal, true, true, true, RioNetForm.Rund, RioNetMuster.Sterne,
                     RioNetEffekt.Glitzer | RioNetEffekt.Grinser | RioNetEffekt.Blinken, 100000, 4.8f, 7, 0.5f);
            });
            yield return ("Wetten", t =>
            {
                Kopf(t, "www.goalgamble.rio", "GoalGamble", "App_Wetten", true, "GOALGAMBLE",
                     "The house always wins. Today maybe you. No.", -2f, "ODDS 1000:1 – TODAY ONLY!",
                     new[] { "YOU WON!*", "*maybe, someday, in theory", "Bonus: 100% on your first loss!", "Play responsibly. Or at least loudly.", "Odds as fresh as Tuesday's fish" },
                     "YOU WON!", "BONUS 500%");
                Farben(t, F(0x0A0A14, 0x14122A, 0x1E1A3A, 0x29244D, 0x3A1150, 0x5A1A7A, 0xFFFFFF, 0xC8C3E6, 0x00FF9C, 0xFF2D6F),
                       0xFFE600, 0x000000, 0x2A0A40, 0xFF2DF1, 0x00E5FF, 0x00E5FF, 0xFF2DF1, 0x1A001F, C(0xFF2DF1, 0.14f), C(0x00E5FF));
                Stil(t, RioNetSchrift.Schmal, true, true, true, RioNetForm.Rund, RioNetMuster.Punkte,
                     RioNetEffekt.Neon | RioNetEffekt.Glitzer | RioNetEffekt.Blinken, 777777, 4.7f, 12, 0.6f);
                t.zahlarten = BancoBar;
            });
            yield return ("Aktien", t =>
            {
                Kopf(t, "www.peoples-exchange.rio", "People's Exchange", "App_Aktien", true, "PEOPLE'S EXCHANGE",
                     "Invest like the pros. Lose like the pros.", 0f, "STOCK TIP: BUY EVERYTHING!",
                     new[] { "TO THE MOON!!!", "Buy! Sell! Both!", "Not financial advice. Just vibes." },
                     "TO THE MOON!!!", "+1000%");
                Farben(t, F(0x071A12, 0x0C2A1C, 0x103826, 0x164A33, 0x1D3B2A, 0x2A553C, 0xE8FFF1, 0xA9D6BC, 0x2BE07A, 0xFF4D4D),
                       0x2BE07A, 0x0B6B3A, 0x041F12, 0xFFFFFF, 0x0B3A20, 0xBFF5D6, 0x000000, 0xFFD400, C(0x2BE07A, 0.08f), C(0x2BE07A));
                Stil(t, RioNetSchrift.Billig, true, false, false, RioNetForm.Eckig, RioNetMuster.Karo,
                     RioNetEffekt.Ticker | RioNetEffekt.Blinken, 314159, 4.2f, 2, 0.5f);
            });
            yield return ("autos", t =>
            {
                Kopf(t, "www.turbo-tonys.rio", "Turbo Tony's Cars", "App_Karte", true, "TURBO TONY'S CARS",
                     "If it rolls, Tony sells it. If it doesn't, Tony sells it cheaper.", -6f, "NEW CAR FOR R$ 49,99!!!",
                     new[] { "NO MONEY DOWN!*", "*money down", "Test drives in the car park only", "Every car comes with at least one wheel", "Tony's word is his warranty" },
                     "NO MONEY DOWN!", "SALE!!!", "TONY!!!");
                Farben(t, F(0xFFF4E0, 0xFFE8C2, 0xFFFFFF, 0xFFF9EE, 0xFFC977, 0xFFB347, 0x2A1400, 0x6A4A20, 0x1E8E3E, 0xD7001B),
                       0xD7001B, 0xD7001B, 0x1A1A1A, 0xFFE600, 0x1A1A1A, 0xFFFFFF, 0x1A1A1A, 0xFFE600, C(0xD7001B, 0.12f), C(0xD7001B));
                Stil(t, RioNetSchrift.Schmal, true, true, true, RioNetForm.Eckig, RioNetMuster.Karo,
                     RioNetEffekt.Grinser | RioNetEffekt.Countdown | RioNetEffekt.Blinken, 42424, 4.9f, 4, 0.55f);
            });

            // ---------------- RioWave: eigene Seiten
            yield return ("banco", t =>
            {
                Kopf(t, "www.banco.rio", "Banco", "App_Bank", true, "Banco",
                     "Your money. Safe with us. Mostly.", 0f, "BANCO · YOUR MONEY, SAFE*", Array.Empty<string>());
                Farben(t, F(0xE9E4DD, 0xF1ECE6, 0xF7F4F0, 0xFFFFFF, 0x5E4A3C, 0x7D6553, 0x2F241F, 0x7D6E62, 0x2F8F5B, 0xB23A2E),
                       0x2F8F5B, 0x5E4A3C, 0x3E3029, 0xFFFFFF, 0x000000, 0xD9CFC5, 0x5E4A3C, 0xFFFFFF, C(0x000000, 0f), C(0x000000, 0f));
                Stil(t, RioNetSchrift.Normal, false, false, false, RioNetForm.Rund, RioNetMuster.Keins, RioNetEffekt.Keine, 0, 4.1f, 120, 0f);
                t.eigen = RioNetEigen.Banco;
                t.sauber = true;
            });
            yield return ("casino", t =>
            {
                Kopf(t, "www.lucky-lagoon.rio", "Lucky Lagoon", "App_Wetten", true, "LUCKY LAGOON CASINO",
                     "Spin to win! Win to spin! Lose to... keep spinning!", -4f, "FREE SPINS!!! CATS PLAY TOO!",
                     new[] { "JACKPOT!!! (somewhere)", "500% WELCOME BONUS*", "*bonus valid on February 30th", "Cats play too!", "The house thanks you for your donation" },
                     "JACKPOT!", "FREE SPINS", "777");
                Farben(t, F(0x12051F, 0x1D0A33, 0x2A1047, 0x37165C, 0x4A1A70, 0x6A2A9A, 0xFFF6FF, 0xD9C3F0, 0x39FF6A, 0xFF2D6F),
                       0xFF2DF1, 0x7A1FD6, 0x12051F, 0xFFD21A, 0x7A1FD6, 0xFFF200, 0xFFD21A, 0x2A0040, C(0xFFD21A, 0.12f), C(0xFFD21A));
                Stil(t, RioNetSchrift.Billig, true, true, true, RioNetForm.Rund, RioNetMuster.Sterne,
                     RioNetEffekt.Neon | RioNetEffekt.Glitzer | RioNetEffekt.Blinken, 777777, 5f, 1, 0.6f);
                t.eigen = RioNetEigen.Casino;
                t.zahlarten = BancoBar;
            });
            yield return ("tempo", t =>
            {
                Kopf(t, "www.weathernow.rio", "WeatherNow", "App_Wetter", true, "WEATHERNOW",
                     "The most honest forecast in Rio.", -2f, "100% ACCURATE FORECAST*",
                     new[] { "Today: look outside", "Tomorrow: look outside again", "Weekend: you know the drill" },
                     "100% ACCURATE*", "LIVE!");
                Farben(t, F(0xE6F2FF, 0xD2E7FF, 0xFFFFFF, 0xF3F9FF, 0x9CC8F5, 0x6AAAE8, 0x0B2147, 0x3D5A80, 0x1E8E3E, 0xD7263D),
                       0x006FAD, 0x0B3F8F, 0x00A6E0, 0xFFE600, 0x0B2147, 0xFFFFFF, 0x0B3F8F, 0xFFFFFF, C(0x006FAD, 0.1f), C(0x006FAD));
                Stil(t, RioNetSchrift.Normal, true, true, true, RioNetForm.Rund, RioNetMuster.Punkte,
                     RioNetEffekt.Glitzer | RioNetEffekt.Blinken, 1013, 4.4f, 9, 0.45f);
                t.eigen = RioNetEigen.Wetter;
            });

            // ---------------- RioWave: Fake-Seiten (nur Satire, keine Ware)
            yield return ("Gewonnen", t =>
            {
                Kopf(t, "www.you-won.rio", "You Won!", "App_RioNet", false, "YOU WON!!!",
                     "Congratulations, visitor no. 1,000,000!", -6f, "YOU WON A FREE PHONE!!!",
                     new[] { "WINNER! WINNER! WINNER!", "Everybody wins! (Except you)", "Only 1 click to happiness" },
                     "FREE!", "WINNER!");
                Farben(t, F(0xFFF9D6, 0xFFF0A8, 0xFFFFFF, 0xFFFBE6, 0xFFD25A, 0xFFB000, 0x2A1A00, 0x6A5520, 0x18A43A, 0xD7001B),
                       0x18C93A, 0xFFE600, 0xFF6A00, 0xE3001B, 0xFFFFFF, 0x2A1A00, 0xE3001B, 0xFFF200, C(0xFFB000, 0.3f), C(0xE3001B));
                Stil(t, RioNetSchrift.Billig, true, true, false, RioNetForm.Eckig, RioNetMuster.Sterne,
                     RioNetEffekt.Glitzer | RioNetEffekt.Blinken, 999999, 5f, 1, 0.7f);
                Fake(t, "YOU ARE THE 1,000,000TH VISITOR!",
                     "You won a brand new phone!\nTo claim your prize, just pay a tiny processing fee.\n\nHow tiny? Better not ask.",
                     "CLAIM PRIZE", "Prize is being processed. Processing fee: everything.");
            });
            yield return ("Kredit", t =>
            {
                Kopf(t, "www.cash-in-a-flash.rio", "Cash in a Flash", "App_RioNet", false, "CASH IN A FLASH",
                     "Money now. Interest later. Much later. Forever.", 0f, "R$ 50.000 IN 5 MINUTES!",
                     new[] { "No checks!", "No questions!", "No way out!", "Interest rate: yes." },
                     "INSTANT!", "0% QUESTIONS");
                Farben(t, F(0xEAF2FF, 0xD9E7FF, 0xFFFFFF, 0xF4F8FF, 0xB9CFF5, 0x8FB2EE, 0x0A1A3A, 0x3D5078, 0x00A86B, 0xD7263D),
                       0x00A86B, 0x0A4BD6, 0x00A86B, 0xFFFFFF, 0x06307F, 0xFFFFFF, 0x0A4BD6, 0xFFFFFF, C(0x0A4BD6, 0.12f), C(0x0A4BD6));
                Stil(t, RioNetSchrift.Normal, true, false, false, RioNetForm.Fase, RioNetMuster.Streifen,
                     RioNetEffekt.Countdown | RioNetEffekt.Blinken, 250000, 4.9f, 4, 0.55f);
                Fake(t, "R$ 50.000 IN 5 MINUTES!",
                     "No credit check, no questions, no way out.\nInterest rate: yes.\nTerm: until you are old.\n\nOur collection team is already looking forward to meeting you.",
                     "GET MONEY NOW", "Application declined. Reason: you asked.");
            });
            yield return ("Antivirus", t =>
            {
                Kopf(t, "www.free-antivirus.rio", "Free Antivirus", "App_RioNet", false, "FREE ANTIVIRUS",
                     "Your phone has 3 viruses! (We counted.)", 0f, "YOUR PHONE HAS 3 VIRUSES!",
                     new[] { "WARNING!", "Your battery is in danger!", "Clean now!", "Viruses found: 3 (and rising)" },
                     "FREE*", "!!!");
                Farben(t, F(0x1A1A1A, 0x242424, 0x2E2E2E, 0x383838, 0x5A1010, 0x7A1818, 0xFFFFFF, 0xCFCFCF, 0x3DDC84, 0xFF2A2A),
                       0xFF2A2A, 0xC40000, 0x1A1A1A, 0xFFFFFF, 0xFF2A2A, 0xFFD0D0, 0xFFE600, 0xC40000, C(0xFF0000, 0.1f), C(0xFF2A2A));
                Stil(t, RioNetSchrift.Billig, true, false, false, RioNetForm.Eckig, RioNetMuster.Karo,
                     RioNetEffekt.Neon | RioNetEffekt.Blinken, 3, 4.9f, 3, 0.7f);
                Fake(t, "WARNING: 3 VIRUSES FOUND!",
                     "Virus.Samba.exe\nTrojan.Caipirinha\nWorm.Copacabana.dll\n\nClean now, before your phone starts dancing!",
                     "CLEAN NOW (FREE*)", "Cleaning complete. Viruses found: 4.");
            });
            yield return ("Singles", t =>
            {
                Kopf(t, "www.lonely-hearts.rio", "Lonely Hearts Rio", "App_RioNet", false, "Lonely Hearts Rio",
                     "Lonely hearts near you. Very near you.", -4f, "HOT SINGLES IN YOUR AREA!",
                     new[] { "37 singles online!", "Everyone loves long beach walks", "Profile pictures guaranteed real*", "*real stock photos" },
                     "37 ONLINE!", "FREE*");
                Farben(t, F(0xFFF0F6, 0xFFE0EE, 0xFFFFFF, 0xFFF7FB, 0xFFC2DC, 0xFF9AC4, 0x3A0A24, 0x7A3A5C, 0x0FA14B, 0xE0004D),
                       0xFF2E7E, 0xFF5FA2, 0xFF9A3C, 0xFFFFFF, 0xC2185B, 0xFFFFFF, 0xFF2E7E, 0xFFFFFF, C(0xFF5FA2, 0.2f), C(0xFF2E7E));
                Stil(t, RioNetSchrift.Normal, false, true, false, RioNetForm.Rund, RioNetMuster.Punkte,
                     RioNetEffekt.Herzen | RioNetEffekt.Blinken, 37, 4.6f, 2, 0.6f);
                Fake(t, "HOT SINGLES IN YOUR AREA WANT TO MEET YOU!",
                     "They all love long beach walks, caipirinhas and your bank account.\n\nDon't worry: the profile pictures are guaranteed real*.\n*real stock photos",
                     "MEET THEM NOW", "All 37 singles are currently on a beach walk.");
            });

            // ---------------- Submundo
            yield return ("Armas", t => Unterwelt(t, "armas.sub", "Armas", "App_Armas", "Weapons",
                "Everything your heart desires. Premium stock for proven ranks.", BarKrypto));
            yield return ("Hehler", t => Unterwelt(t, "sem-perguntas.sub", "Sem Perguntas", "App_Hehler", "Drugs",
                "Sell loot and product. No questions. Paid in cash or crypto.", BarKrypto));
            yield return ("refugios", t => Unterwelt(t, "safehouses.sub", "Safehouses", "App_Imoveis", "Misc",
                "Hideouts, weapon caches and drug labs. Private listings only.", BarKrypto));
            yield return ("arquivo", t => Unterwelt(t, "data-vault.sub", "Data & Blueprints", "App_Galerie", "Data",
                "Leaked rotas, manifests and floor plans. Delivered as files.", BarKrypto));
            yield return ("wallet", t =>
            {
                Unterwelt(t, "wallet.sub", "Wallet", "App_Bank", "Money",
                    "Your crypto. Receive, send, buy with cash.", RioZahlart.Bargeld);
                t.eigen = RioNetEigen.Wallet;
            });
        }

        /// <summary>Werbung und Fake-Ziele zwischen den RioWave-Seiten.</summary>
        static void Verknuepfen(Dictionary<string, RioSiteTheme> s)
        {
            void W(string seite, params string[] ziele)
            {
                var l = new List<RioSiteTheme>();
                foreach (var z in ziele) l.Add(s[z]);
                s[seite].werbung = l.ToArray();
            }
            W("Kleidung", "Singles", "Imoveis", "Kredit", "casino");
            W("Imoveis", "Kredit", "Kleidung", "autos", "Wetten");
            W("Wetten", "Kredit", "Gewonnen", "casino", "Aktien");
            W("Aktien", "Wetten", "Kredit", "Antivirus", "casino");
            W("autos", "Kredit", "Gewonnen", "Imoveis", "Antivirus");
            W("casino", "Kredit", "Wetten", "Gewonnen", "Singles");
            W("tempo", "Antivirus", "Gewonnen", "casino", "Kleidung");
            W("Gewonnen", "Kredit", "Antivirus", "casino", "Singles");
            W("Kredit", "Wetten", "casino", "Gewonnen", "autos");
            W("Antivirus", "Gewonnen", "Kredit", "Singles", "casino");
            W("Singles", "Gewonnen", "Kleidung", "Kredit", "casino");
            s["Gewonnen"].fakeZiel = s["Kredit"];
            s["Singles"].fakeZiel = s["Gewonnen"];
        }

        static void WaveFuellen(RioNetDaten d, Dictionary<string, RioSiteTheme> s)
        {
            d.profil = RioNetDaten.Profil.RioWave;
            d.suchmaschine = "RioWave";
            d.startAdresse = "www.riowave.rio";
            d.startSlogan = "The search engine that finds stuff. Sometimes even the right stuff.";
            // Kein Pink/Violett: der Grund der Startseite ist selbst pink-violett
            d.logoFarben = new[] { C(0xFFE600), C(0x00E5FF), C(0x39FF6A), C(0xFF8A00), C(0xFFFFFF) };
            d.suchVorschlaege = new[]
            {
                "cheap clothes -90% only today|www.megasale-wear.rio",
                "house with sea view cheap right now|www.dreamhomes-top10.rio",
                "safe bet today really really safe|www.goalgamble.rio",
                "which stock goes to the moon|www.peoples-exchange.rio",
                "check my bank balance|www.banco.rio",
                "free spins no deposit cats|www.lucky-lagoon.rio",
                "is it raining in rio right now|www.weathernow.rio",
                "real car for R$ 49,99 not a scam|www.turbo-tonys.rio",
                "money now no questions|www.cash-in-a-flash.rio",
                "phone makes weird noises virus|www.free-antivirus.rio",
            };
            d.seiten = new[]
            {
                s["Kleidung"], s["Imoveis"], s["Wetten"], s["Aktien"], s["banco"], s["casino"], s["tempo"], s["autos"],
                s["Gewonnen"], s["Kredit"], s["Antivirus"], s["Singles"],
            };
            d.popups = new[]
            {
                new RioNetDaten.Popup
                {
                    titel = "SYSTEM WARNING", text = "YOUR PHONE HAS 3 VIRUSES!\nClean now, before it starts to samba.", knopf = "CLEAN NOW",
                    ziel = s["Antivirus"], farbe = C(0xFFFFFF), farbe2 = C(0xFFB3B3), kopf = C(0xC40000), textFarbe = C(0x1A1A1A),
                    wackeln = true, trick = RioNetTrick.Beben,
                },
                new RioNetDaten.Popup
                {
                    titel = "CONGRATULATIONS!!!", text = "You won a free phone!\nYou are visitor no. 1,000,000!", knopf = "CLAIM PRIZE",
                    ziel = s["Gewonnen"], farbe = C(0xFFE600), farbe2 = C(0xFF8A00), kopf = C(0x0A4BD6), textFarbe = C(0x1A1A1A),
                    wackeln = true, trick = RioNetTrick.XFlieht,
                },
                new RioNetDaten.Popup
                {
                    titel = "Downloading...", text = "Download complete 72%\nPlease do not turn off your phone. Ever.", knopf = "OPEN FILE",
                    ziel = null, farbe = C(0xF0F0F0), farbe2 = C(0xC8C8C8), kopf = C(0x1E1E1E), textFarbe = C(0x1A1A1A),
                    wackeln = false, trick = RioNetTrick.Download,
                },
                new RioNetDaten.Popup
                {
                    titel = "Lonely Hearts Rio", text = "Hot singles in your area want to meet you.\n(At least one of them is a bot.)", knopf = "MEET THEM",
                    ziel = s["Singles"], farbe = C(0xFFD1E6), farbe2 = C(0xFF5FA2), kopf = C(0xB0125B), textFarbe = C(0x2A0012),
                    wackeln = false, trick = RioNetTrick.ZweitesPopup,
                },
                new RioNetDaten.Popup
                {
                    titel = "LUCKY LAGOON CASINO", text = "Cats play too!\n500% welcome bonus. Paws welcome.", knopf = "PLAY NOW",
                    ziel = s["casino"], farbe = C(0xFF2DF1), farbe2 = C(0x2A0A40), kopf = C(0x000000), textFarbe = C(0xFFFFFF),
                    wackeln = true, trick = RioNetTrick.Keiner,
                },
                new RioNetDaten.Popup
                {
                    titel = "TURBO TONY'S CARS", text = "BRAND NEW CAR for only R$ 49,99!\nEngine sold separately.", knopf = "BUY NOW",
                    ziel = s["autos"], farbe = C(0xFFE600), farbe2 = C(0xD7001B), kopf = C(0x1A1A1A), textFarbe = C(0x1A1A1A),
                    wackeln = false, trick = RioNetTrick.NeuLaden,
                },
                new RioNetDaten.Popup
                {
                    titel = "Cash in a Flash", text = "R$ 50.000 instantly!\nNo checks. No questions. No way out.", knopf = "GET MONEY",
                    ziel = s["Kredit"], farbe = C(0xD6F5E3), farbe2 = C(0x7FD9A8), kopf = C(0x0A4BD6), textFarbe = C(0x0A1A3A),
                    wackeln = false, trick = RioNetTrick.XFlieht,
                },
            };
            d.schlagzeilen = new[]
            {
                "Man buys beach, still looking for the front door",
                "Study: 9 out of 10 pop-ups lie, the tenth one too",
                "Bookie reports: house wins again",
                "Stock \"To The Moon\" lands in the basement",
                "RioWave celebrates its 1,000,000th visitor – again",
                "Weather service refuses to forecast: \"Just look outside\"",
                "Local cat wins jackpot, refuses interview",
            };
            d.ladeZeit = new Vector2(0.3f, 0.8f);
            d.langsamChance = 0.15f;
            d.langsamZeit = new Vector2(1.0f, 1.8f);
        }

        static void SubFuellen(RioNetDaten d, Dictionary<string, RioSiteTheme> s)
        {
            d.profil = RioNetDaten.Profil.Submundo;
            d.suchmaschine = "Submundo";
            d.startAdresse = "submundo.sub";
            d.startSlogan = "Quiet. Private. Paid in cash or crypto.";
            d.logoFarben = new[] { C(0xCD163B) };
            d.suchVorschlaege = Array.Empty<string>();
            d.seiten = new[] { s["Armas"], s["Hehler"], s["refugios"], s["arquivo"], s["wallet"] };
            d.popups = Array.Empty<RioNetDaten.Popup>();
            d.schlagzeilen = new[]
            {
                "Relay maintenance on Sunday. Expect delays.",
                "New vendor verified: Safehouses.",
                "Reminder: never use your real name. Obrigado.",
            };
            d.ladeZeit = new Vector2(0.35f, 0.7f);
            d.langsamChance = 0f;
            d.langsamZeit = new Vector2(1f, 1f);
        }

        // ------------------------------------------------ Helfer

        static T Asset<T>(string pfad, ref int dateien, out bool frisch) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(pfad);
            frisch = a == null;
            if (frisch)
            {
                a = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(a, pfad);
                dateien++;
            }
            return a;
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
