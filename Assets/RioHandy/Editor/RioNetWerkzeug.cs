using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Rio.Handy.EditorTools
{
    /// <summary>
    /// Tools → Rio → Handy → RioNet einrichten: der Ingame-Browser.
    ///
    ///  - Shops/RioNet/Seite_*.asset (RioSiteTheme): eine je Website, mit
    ///    Farben, Schrift, Kopf, Effekten, Pop-up-Haeufigkeit, Werbung
    ///  - Shops/RioNet/RioNet.asset (RioNetDaten): Suchmaschine, Pop-ups, Schlagzeilen
    ///  - Prefabs/Vollbild/App_RioNet.prefab (RioAppBrowser)
    ///  - Bilder/Symbole/App_RioNet.png (Globus), Resources/RioNetAtlas.png (Formen)
    ///  - RioHandyMittel: neues Symbol „RioNet“ nach der Karte; Clothing, Imóveis,
    ///    Escort, Armas, Hehler, Aktien und Wetten werden Lesezeichen (sie
    ///    oeffnen den Browser auf ihrer Seite, die alte App laeuft darin weiter)
    ///
    /// Vorher muss „Handy-Erweiterung einrichten“ gelaufen sein (die
    /// App-Prefabs der Seiten). Was es schon gibt, bleibt; „... neu
    /// (überschreibt)“ setzt die Seiten auf die Tabellen hier zurueck.
    /// </summary>
    public static class RioNetWerkzeug
    {
        const string Wurzel = "Assets/RioHandy";
        const string Ablage = Wurzel + "/Shops/RioNet";
        const string Prefabs = Wurzel + "/Prefabs/Vollbild";
        const string Symbole = Wurzel + "/Bilder/Symbole";
        const string Resourcen = Wurzel + "/Resources";

        [MenuItem("Tools/Rio/Handy/RioNet einrichten")]
        public static void Menue() => Einrichten(false);

        [MenuItem("Tools/Rio/Handy/RioNet neu (überschreibt)")]
        public static void MenueNeu()
        {
            if (EditorUtility.DisplayDialog("RioNet neu",
                    "Alle Websites, Pop-ups und Schlagzeilen des Browsers auf die Tabellen im Code zurücksetzen?",
                    "Überschreiben", "Abbrechen"))
                Einrichten(true);
        }

        public static string Einrichten(bool neu)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Rio] RioNet geht nur ausserhalb des Play-Modus.");
                return "Play-Modus";
            }
            Ordner(Ablage);
            Ordner(Prefabs);
            Ordner(Symbole);
            Ordner(Resourcen);
            int dateien = 0;

            // Bilder: Globus-Symbol und Formen-Atlas
            dateien += GlobusSchreiben(neu);
            dateien += AtlasSchreiben(neu);

            // Websites
            var s = new Dictionary<string, RioSiteTheme>();
            var frisch = new HashSet<RioSiteTheme>();
            foreach (var (datei, fuellen) in Seiten())
            {
                var a = Asset<RioSiteTheme>(Ablage + "/Seite_" + datei + ".asset", ref dateien, out bool f);
                s[datei] = a;
                if (f || neu)
                {
                    fuellen(a);
                    frisch.Add(a);
                }
            }
            Verknuepfen(s, frisch);
            foreach (var a in s.Values) EditorUtility.SetDirty(a);

            var d = Asset<RioNetDaten>(Ablage + "/RioNet.asset", ref dateien, out bool dFrisch);
            if (dFrisch || neu) DatenFuellen(d, s);
            d.seiten = new[]
            {
                s["Armas"], s["Hehler"], s["Imoveis"], s["Wetten"], s["Kleidung"], s["Escort"], s["Aktien"],
                s["Gewonnen"], s["Kredit"], s["Antivirus"], s["Singles"],
            };
            EditorUtility.SetDirty(d);

            var browser = BrowserPrefab(d, ref dateien);
            string bericht = Eintragen(browser, s);
            AssetDatabase.SaveAssets();

            string meldung = "[Rio] RioNet eingerichtet: " + dateien + " Dateien neu. " + bericht;
            Debug.Log(meldung);
            return meldung;
        }

        // ------------------------------------------------ Handy

        static string Eintragen(RioAppBrowser browser, Dictionary<string, RioSiteTheme> s)
        {
            var m = AssetDatabase.LoadAssetAtPath<RioHandyMittel>(Resourcen + "/" + RioHandyMittel.Name + ".asset");
            if (m == null) return "RioHandyMittel fehlt - erst Tools/Rio/Handy/Alles einrichten.";
            var apps = new List<RioHandyMittel.App>(m.apps ?? new RioHandyMittel.App[0]);

            // Bisherige Website-Apps: Lesezeichen auf ihre Seite (Name, Symbol, Farben bleiben)
            var lesezeichen = new (string name, string seite)[]
            {
                ("Clothing", "Kleidung"), ("Imóveis", "Imoveis"), ("Escort", "Escort"), ("Armas", "Armas"),
                ("Hehler", "Hehler"), ("Aktien", "Aktien"), ("Wetten", "Wetten"),
            };
            int umgestellt = 0;
            var fehlt = new List<string>();
            foreach (var (name, seite) in lesezeichen)
            {
                var a = apps.Find(x => x != null && x.name == name);
                var th = s[seite];
                if (a == null)
                {
                    fehlt.Add(name);
                    continue;
                }
                // Die alte App wandert in die Seite (falls dort noch keine steht)
                if (th.seite == null)
                {
                    th.seite = a.vollbild != null && !(a.vollbild is RioAppBrowser)
                        ? a.vollbild
                        : AssetDatabase.LoadAssetAtPath<RioVollbildApp>(Prefabs + "/App_" + seite + ".prefab");
                    EditorUtility.SetDirty(th);
                }
                a.vollbild = browser;
                a.prefab = null;
                a.adresse = th.adresse;
                umgestellt++;
            }

            // Das Browser-Symbol selbst, nach der Karte
            var rioNet = apps.Find(x => x != null && x.name == "RioNet");
            if (rioNet == null)
            {
                rioNet = new RioHandyMittel.App
                {
                    name = "RioNet",
                    farbe = RioHandyFarben.Hex(0x1F3A5A),
                    zeichen = RioHandyFarben.Hex(0xA9D4FF),
                };
                int karte = apps.FindIndex(x => x != null && x.name == "Karte");
                int vor = apps.FindIndex(x => x != null && x.name == "Einstellungen");
                apps.Insert(karte >= 0 ? karte + 1 : vor >= 0 ? vor : apps.Count, rioNet);
            }
            rioNet.symbol = AssetDatabase.LoadAssetAtPath<Sprite>(Symbole + "/App_RioNet.png");
            rioNet.vollbild = browser;
            rioNet.prefab = null;
            rioNet.adresse = "";

            m.apps = apps.ToArray();
            EditorUtility.SetDirty(m);
            return umgestellt + " Apps sind jetzt Lesezeichen, " + m.apps.Length + " Symbole im Handy"
                   + (fehlt.Count > 0 ? " (fehlen: " + string.Join(", ", fehlt) + " - erst Handy-Erweiterung einrichten)" : "") + ".";
        }

        static RioAppBrowser BrowserPrefab(RioNetDaten d, ref int dateien)
        {
            string pfad = Prefabs + "/App_RioNet.prefab";
            var da = AssetDatabase.LoadAssetAtPath<RioAppBrowser>(pfad);
            if (da != null)
            {
                da.daten = d;
                EditorUtility.SetDirty(da);
                PrefabUtility.SavePrefabAsset(da.gameObject);
                return da;
            }
            var go = new GameObject("App_RioNet", typeof(RectTransform)) { layer = 5 };
            var app = go.AddComponent<RioAppBrowser>();
            app.daten = d;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, pfad).GetComponent<RioAppBrowser>();
            Object.DestroyImmediate(go);
            dateien++;
            return prefab;
        }

        // ------------------------------------------------ Bilder

        static int GlobusSchreiben(bool neu)
        {
            string pfad = Symbole + "/App_RioNet.png";
            int n = 0;
            if (!File.Exists(pfad) || neu)
            {
                foreach (var e in RioHandyErzeugen.Symbole)
                {
                    if (e.name != "App_RioNet") continue;
                    var tex = RioHandyErzeugen.Glyphe(128, e.form);
                    File.WriteAllBytes(pfad, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    n = 1;
                }
                AssetDatabase.ImportAsset(pfad, ImportAssetOptions.ForceUpdate);
            }
            var imp = AssetImporter.GetAtPath(pfad) as TextureImporter;
            if (imp != null && (imp.textureType != TextureImporterType.Sprite || !imp.mipmapEnabled))
            {
                // Wie die anderen Symbole (RioHandyWerkzeug)
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 100f;
                imp.spriteBorder = Vector4.zero;
                imp.mipmapEnabled = true;
                imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                imp.alphaIsTransparency = true;
                imp.sRGBTexture = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Trilinear;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                var st = new TextureImporterSettings();
                imp.ReadTextureSettings(st);
                st.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(st);
                imp.SaveAndReimport();
            }
            return n;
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

        static IEnumerable<(string, Action<RioSiteTheme>)> Seiten()
        {
            yield return ("Armas", t =>
            {
                t.adresse = "www.armas-baratas.rio";
                t.kurzName = "Armas Baratas";
                t.symbol = "App_Armas";
                t.lesezeichen = true;
                t.logo = "ARMAS BARATAS";
                t.slogan = "Qualität aus dem Kofferraum – seit 2004*";
                t.lauftexte = new[]
                {
                    "100% LEGAL*", "*im Rahmen der Möglichkeiten", "Heute: zwei Magazine zum Preis von zwei Magazinen!",
                    "Keine Fragen. Keine Quittung. Kein Problem.", "Unser Wachdienst ist bewaffnet. Rate mal, wo er einkauft.",
                };
                t.sticker = new[] { "100% LEGAL*", "NEU!!!", "TOP DEAL" };
                t.schraeg = -4f;
                t.farben = F(0x23271A, 0x30351F, 0x3C4227, 0x4A5130, 0x5E4A2C, 0x7D643C, 0xF4EED8, 0xCFC8AC, 0x8BC34A, 0xFF4A2A);
                t.akzent = C(0xFF5A1F);
                t.kopf = C(0x56612A);
                t.kopf2 = C(0x1B1F10);
                t.logoFarbe = C(0xFFD400);
                t.logoRand = C(0x000000);
                t.sloganFarbe = C(0xFFFFFF);
                t.lauf = C(0xFFD400);
                t.laufText = C(0x1A1A1A);
                t.musterFarbe = C(0x7D8B4A);
                t.rand = C(0xFFD400);
                t.schrift = RioNetSchrift.Schmal;
                t.grossbuchstaben = true;
                t.kursiv = false;
                t.schatten = true;
                t.form = RioNetForm.Eckig;
                t.muster = RioNetMuster.Tarn;
                t.effekte = RioNetEffekt.Feuer | RioNetEffekt.Blinken;
                t.besucher = 66642;
                t.sterne = 4.9f;
                t.bewertungen = 3;
                t.popupChance = 0.6f;
                t.popupAbstand = new Vector2(8f, 15f);
                t.bannerText = "WAFFEN ZUM HALBEN PREIS*!";
            });
            yield return ("Hehler", t =>
            {
                t.adresse = "www.sem-perguntas.rio";
                t.kurzName = "Sem Perguntas";
                t.symbol = "App_Hehler";
                t.lesezeichen = true;
                t.logo = "> SEM_PERGUNTAS_";
                t.slogan = "Wir kaufen alles. Wir fragen nichts. Wir vergessen schnell.";
                t.lauftexte = new[]
                {
                    "Verbindung verschlüsselt (glauben wir)", "Ankauf rund um die Uhr", "Seriennummern? Nie gehört.",
                    "Diese Seite existiert nicht.", "Wer fragt, zahlt doppelt.",
                };
                t.sticker = new[] { "ANONYM*", "0 FRAGEN" };
                t.schraeg = 0f;
                t.farben = F(0x040704, 0x0A120B, 0x0E1B10, 0x142817, 0x10361A, 0x1A5226, 0x7DFF9E, 0x3FCB66, 0x39FF6A, 0xFF4466);
                t.akzent = C(0x39FF6A);
                t.kopf = C(0x000000, 0.55f);
                t.kopf2 = C(0x001A06, 0.8f);
                t.logoFarbe = C(0x39FF6A);
                t.logoRand = C(0x0F6B24);
                t.sloganFarbe = C(0x9CFFB5);
                t.lauf = C(0x0A120B);
                t.laufText = C(0x39FF6A);
                t.musterFarbe = C(0x39FF6A, 0.1f);
                t.rand = C(0x39FF6A);
                t.schrift = RioNetSchrift.Billig;
                t.grossbuchstaben = false;
                t.kursiv = false;
                t.schatten = false;
                t.form = RioNetForm.Eckig;
                t.muster = RioNetMuster.Keins;
                t.effekte = RioNetEffekt.Matrix | RioNetEffekt.Neon | RioNetEffekt.Blinken;
                t.besucher = 1337;
                t.sterne = 5f;
                t.bewertungen = 0;
                t.popupChance = 0.45f;
                t.popupAbstand = new Vector2(9f, 15f);
                t.bannerText = "VERKAUF DEINE BEUTE. ANONYM.";
            });
            yield return ("Imoveis", t =>
            {
                t.adresse = "imoveis-top10.com.rio";
                t.kurzName = "Imóveis Top 10";
                t.symbol = "App_Imoveis";
                t.lesezeichen = true;
                t.logo = "IMÓVEIS TOP 10";
                t.slogan = "Dein Traumhaus wartet. Der Makler auch. Er grinst schon.";
                t.lauftexte = new[]
                {
                    "Penthouse mit Meerblick* (*bei Ebbe)", "Provision nur 49%!", "Jetzt kaufen, bevor der Hang rutscht!",
                    "Besichtigung nur per Foto", "Deine Nachbarn sind garantiert reich. Frag nicht, wovon.",
                };
                t.sticker = new[] { "TOP 10!", "LUXUS!!!" };
                t.schraeg = -3f;
                t.farben = F(0x0E1F4D, 0x15296A, 0x1C3480, 0x25409A, 0x6A1B6E, 0x8E2A93, 0xFFF6D6, 0xD9CFA8, 0x3DDC84, 0xFF4F6E);
                t.akzent = C(0xE8B400);
                t.kopf = C(0xE81E9A);
                t.kopf2 = C(0x1A3FB8);
                t.logoFarbe = C(0xFFD700);
                t.logoRand = C(0x6A0F4D);
                t.sloganFarbe = C(0xFFFFFF);
                t.lauf = C(0xFFD700);
                t.laufText = C(0x5A0C42);
                t.musterFarbe = C(0xFFD700, 0.35f);
                t.rand = C(0xFFD700);
                t.schrift = RioNetSchrift.Normal;
                t.grossbuchstaben = true;
                t.kursiv = true;
                t.schatten = true;
                t.form = RioNetForm.Rund;
                t.muster = RioNetMuster.Sterne;
                t.effekte = RioNetEffekt.Glitzer | RioNetEffekt.Grinser | RioNetEffekt.Blinken;
                t.besucher = 100000;
                t.sterne = 4.8f;
                t.bewertungen = 7;
                t.popupChance = 0.5f;
                t.popupAbstand = new Vector2(8f, 15f);
                t.bannerText = "TRAUMHAUS! JETZT! SOFORT!";
            });
            yield return ("Wetten", t =>
            {
                t.adresse = "www.aposta-certa.rio";
                t.kurzName = "Aposta Certa";
                t.symbol = "App_Wetten";
                t.lesezeichen = true;
                t.logo = "APOSTA CERTA";
                t.slogan = "Das Haus gewinnt immer. Heute vielleicht du. Nein.";
                t.lauftexte = new[]
                {
                    "DU HAST GEWONNEN!*", "*vielleicht, irgendwann, theoretisch", "Bonus: 100% auf deine erste Niederlage!",
                    "Spiel verantwortungsvoll. Oder wenigstens spannend.", "Quoten so frisch wie Fisch vom Dienstag",
                };
                t.sticker = new[] { "DU HAST GEWONNEN!", "BONUS 500%" };
                t.schraeg = -2f;
                t.farben = F(0x0A0A14, 0x14122A, 0x1E1A3A, 0x29244D, 0x3A1150, 0x5A1A7A, 0xFFFFFF, 0xC8C3E6, 0x00FF9C, 0xFF2D6F);
                t.akzent = C(0xFFE600);
                t.kopf = C(0x000000);
                t.kopf2 = C(0x2A0A40);
                t.logoFarbe = C(0xFF2DF1);
                t.logoRand = C(0x00E5FF);
                t.sloganFarbe = C(0x00E5FF);
                t.lauf = C(0xFF2DF1);
                t.laufText = C(0x1A001F);
                t.musterFarbe = C(0xFF2DF1, 0.14f);
                t.rand = C(0x00E5FF);
                t.schrift = RioNetSchrift.Schmal;
                t.grossbuchstaben = true;
                t.kursiv = true;
                t.schatten = true;
                t.form = RioNetForm.Rund;
                t.muster = RioNetMuster.Punkte;
                t.effekte = RioNetEffekt.Neon | RioNetEffekt.Glitzer | RioNetEffekt.Blinken;
                t.besucher = 777777;
                t.sterne = 4.7f;
                t.bewertungen = 12;
                t.popupChance = 0.6f;
                t.popupAbstand = new Vector2(8f, 14f);
                t.bannerText = "QUOTE 1000:1 – NUR HEUTE!";
            });
            yield return ("Kleidung", t =>
            {
                t.adresse = "www.moda-mega-liquida.rio";
                t.kurzName = "Moda Mega";
                t.symbol = "App_Kleidung";
                t.lesezeichen = true;
                t.logo = "MODA MEGA LIQUIDA";
                t.slogan = "Alles muss raus! Seit 2009.";
                t.lauftexte = new[]
                {
                    "MEGA-RABATT -90%*", "*auf den doppelten Preis", "Nur heute! (Jeden Tag)",
                    "Gratis-Versand ab R$ 999.999", "Passt immer. Umtausch nie.",
                };
                t.sticker = new[] { "-90%!!!", "NUR HEUTE!" };
                t.schraeg = -5f;
                t.farben = F(0xFFE3F1, 0xFFD0E8, 0xFFFFFF, 0xFFF7FB, 0xFFB3D9, 0xFF8FC7, 0x3A0A24, 0x7A3A5C, 0x0FA14B, 0xE0004D);
                t.akzent = C(0xFF1493);
                t.kopf = C(0xFF4FB3);
                t.kopf2 = C(0xFFE600);
                t.logoFarbe = C(0xFFFFFF);
                t.logoRand = C(0xE0007A);
                t.sloganFarbe = C(0x3A0A24);
                t.lauf = C(0xFFE600);
                t.laufText = C(0xC8006C);
                t.musterFarbe = C(0xFF9AD5, 0.5f);
                t.rand = C(0xFF1493);
                t.schrift = RioNetSchrift.Normal;
                t.grossbuchstaben = true;
                t.kursiv = true;
                t.schatten = false;
                t.form = RioNetForm.Rund;
                t.muster = RioNetMuster.Streifen;
                t.effekte = RioNetEffekt.Countdown | RioNetEffekt.Glitzer | RioNetEffekt.Blinken;
                t.besucher = 9999;
                t.sterne = 4.9f;
                t.bewertungen = 2;
                t.popupChance = 0.5f;
                t.popupAbstand = new Vector2(8f, 15f);
                t.bannerText = "-90% AUF ALLES (FAST)";
            });
            yield return ("Escort", t =>
            {
                t.adresse = "www.encontros-vip.rio";
                t.kurzName = "Encontros VIP";
                t.symbol = "App_Escort";
                t.lesezeichen = true;
                t.logo = "Encontros VIP";
                t.slogan = "Begleitung für jeden Anlass. Auch für die Hochzeit deines Cousins.";
                t.lauftexte = new[]
                {
                    "Nur Begleitung. Wirklich nur Begleitung.", "Neu: Tanzkurs-Partner!", "Diskretion garantiert (siehe Lauftext)",
                    "Abendessen, Galas, Familienfeiern", "Dein Date lacht über alle deine Witze*",
                };
                t.sticker = new[] { "VIP!", "DISKRET*" };
                t.schraeg = -3f;
                t.farben = F(0x2A0A1E, 0x3D1030, 0x521640, 0x661C50, 0x7A1E4A, 0x9A2A60, 0xFFE8F3, 0xE3B3CC, 0x5EE08C, 0xFF5C7A);
                t.akzent = C(0xFF4F8B);
                t.kopf = C(0xB0125B);
                t.kopf2 = C(0x3D0A2A);
                t.logoFarbe = C(0xFFD1E6);
                t.logoRand = C(0x7A0034);
                t.sloganFarbe = C(0xFFE8F3);
                t.lauf = C(0xFF4F8B);
                t.laufText = C(0x2A0012);
                t.musterFarbe = C(0xFF4F8B, 0.15f);
                t.rand = C(0xFF4F8B);
                t.schrift = RioNetSchrift.Normal;
                t.grossbuchstaben = false;
                t.kursiv = true;
                t.schatten = true;
                t.form = RioNetForm.Rund;
                t.muster = RioNetMuster.Punkte;
                t.effekte = RioNetEffekt.Herzen | RioNetEffekt.Glitzer;
                t.besucher = 4711;
                t.sterne = 5f;
                t.bewertungen = 1;
                t.popupChance = 0.45f;
                t.popupAbstand = new Vector2(9f, 15f);
                t.bannerText = "DEIN DATE WARTET!";
            });
            yield return ("Aktien", t =>
            {
                t.adresse = "www.bolsa-do-povo.rio";
                t.kurzName = "Bolsa do Povo";
                t.symbol = "App_Aktien";
                t.lesezeichen = true;
                t.logo = "BOLSA DO POVO";
                t.slogan = "Investieren wie die Profis. Verlieren wie die Profis.";
                t.lauftexte = new[] { "ZUM MOND!!!", "Kaufen! Verkaufen! Beides!", "Kein Finanzrat. Nur Gefühl." };
                t.sticker = new[] { "ZUM MOND!!!", "+1000%" };
                t.schraeg = 0f;
                t.farben = F(0x071A12, 0x0C2A1C, 0x103826, 0x164A33, 0x1D3B2A, 0x2A553C, 0xE8FFF1, 0xA9D6BC, 0x2BE07A, 0xFF4D4D);
                t.akzent = C(0x2BE07A);
                t.kopf = C(0x0B6B3A);
                t.kopf2 = C(0x041F12);
                t.logoFarbe = C(0xFFFFFF);
                t.logoRand = C(0x0B3A20);
                t.sloganFarbe = C(0xBFF5D6);
                t.lauf = C(0x000000);
                t.laufText = C(0xFFD400);
                t.musterFarbe = C(0x2BE07A, 0.08f);
                t.rand = C(0x2BE07A);
                t.schrift = RioNetSchrift.Billig;
                t.grossbuchstaben = true;
                t.kursiv = false;
                t.schatten = false;
                t.form = RioNetForm.Eckig;
                t.muster = RioNetMuster.Karo;
                t.effekte = RioNetEffekt.Ticker | RioNetEffekt.Blinken;
                t.besucher = 314159;
                t.sterne = 4.2f;
                t.bewertungen = 2;
                t.popupChance = 0.5f;
                t.popupAbstand = new Vector2(8f, 15f);
                t.bannerText = "AKTIEN-TIPP: ALLES KAUFEN!";
            });

            // Fake-Seiten (ohne App, nur Satire)
            yield return ("Gewonnen", t =>
            {
                t.adresse = "www.voce-ganhou.rio";
                t.kurzName = "Você Ganhou";
                t.symbol = "App_RioNet";
                t.lesezeichen = false;
                t.logo = "VOCÊ GANHOU!!!";
                t.slogan = "Herzlichen Glückwunsch, Besucher Nr. 1.000.000!";
                t.lauftexte = new[] { "GEWINNER! GEWINNER! GEWINNER!", "Jeder gewinnt! (Außer dir)", "Nur noch 1 Klick bis zum Glück" };
                t.sticker = new[] { "GRATIS!", "GEWINNER!" };
                t.schraeg = -6f;
                t.farben = F(0xFFF9D6, 0xFFF0A8, 0xFFFFFF, 0xFFFBE6, 0xFFD25A, 0xFFB000, 0x2A1A00, 0x6A5520, 0x18A43A, 0xD7001B);
                t.akzent = C(0x18C93A);
                t.kopf = C(0xFFE600);
                t.kopf2 = C(0xFF6A00);
                t.logoFarbe = C(0xE3001B);
                t.logoRand = C(0xFFFFFF);
                t.sloganFarbe = C(0x2A1A00);
                t.lauf = C(0xE3001B);
                t.laufText = C(0xFFF200);
                t.musterFarbe = C(0xFFB000, 0.3f);
                t.rand = C(0xE3001B);
                t.schrift = RioNetSchrift.Billig;
                t.grossbuchstaben = true;
                t.kursiv = true;
                t.schatten = false;
                t.form = RioNetForm.Eckig;
                t.muster = RioNetMuster.Sterne;
                t.effekte = RioNetEffekt.Glitzer | RioNetEffekt.Blinken;
                t.besucher = 999999;
                t.sterne = 5f;
                t.bewertungen = 1;
                t.popupChance = 0.7f;
                t.popupAbstand = new Vector2(8f, 12f);
                t.bannerText = "DU HAST GEWONNEN!!!";
                t.fakeTitel = "DU BIST DER 1.000.000. BESUCHER!";
                t.fakeText = "Du hast ein nagelneues MyPhone gewonnen!\nUm deinen Preis abzuholen, musst du nur noch eine kleine Bearbeitungsgebühr bezahlen.\n\nWie klein? Frag lieber nicht.";
                t.fakeKnopf = "GEWINN ABHOLEN";
                t.fakeMeldung = "Gewinn wird bearbeitet. Bearbeitungsgebühr: alles.";
            });
            yield return ("Kredit", t =>
            {
                t.adresse = "www.credito-na-hora.rio";
                t.kurzName = "Crédito na Hora";
                t.symbol = "App_RioNet";
                t.lesezeichen = false;
                t.logo = "CRÉDITO NA HORA";
                t.slogan = "Geld sofort. Zinsen später. Viel später. Für immer.";
                t.lauftexte = new[] { "Ohne Prüfung!", "Ohne Fragen!", "Ohne Ausweg!", "Zinssatz: ja." };
                t.sticker = new[] { "SOFORT!", "0% FRAGEN" };
                t.schraeg = 0f;
                t.farben = F(0xEAF2FF, 0xD9E7FF, 0xFFFFFF, 0xF4F8FF, 0xB9CFF5, 0x8FB2EE, 0x0A1A3A, 0x3D5078, 0x00A86B, 0xD7263D);
                t.akzent = C(0x00A86B);
                t.kopf = C(0x0A4BD6);
                t.kopf2 = C(0x00A86B);
                t.logoFarbe = C(0xFFFFFF);
                t.logoRand = C(0x06307F);
                t.sloganFarbe = C(0xFFFFFF);
                t.lauf = C(0x0A4BD6);
                t.laufText = C(0xFFFFFF);
                t.musterFarbe = C(0x0A4BD6, 0.12f);
                t.rand = C(0x0A4BD6);
                t.schrift = RioNetSchrift.Normal;
                t.grossbuchstaben = true;
                t.kursiv = false;
                t.schatten = false;
                t.form = RioNetForm.Fase;
                t.muster = RioNetMuster.Streifen;
                t.effekte = RioNetEffekt.Countdown | RioNetEffekt.Blinken;
                t.besucher = 250000;
                t.sterne = 4.9f;
                t.bewertungen = 4;
                t.popupChance = 0.55f;
                t.popupAbstand = new Vector2(8f, 14f);
                t.bannerText = "R$ 50.000 IN 5 MINUTEN!";
                t.fakeTitel = "R$ 50.000 IN 5 MINUTEN!";
                t.fakeText = "Ohne Bonitätsprüfung, ohne Fragen, ohne Ausweg.\nZinssatz: ja.\nLaufzeit: bis du alt bist.\n\nUnser Inkasso-Team freut sich schon auf dich.";
                t.fakeKnopf = "JETZT GELD HOLEN";
                t.fakeMeldung = "Antrag abgelehnt. Grund: Du hast gefragt.";
            });
            yield return ("Antivirus", t =>
            {
                t.adresse = "www.antivirus-gratis.rio";
                t.kurzName = "Antivirus Grátis";
                t.symbol = "App_RioNet";
                t.lesezeichen = false;
                t.logo = "ANTIVIRUS GRÁTIS";
                t.slogan = "Dein Handy hat 3 Viren! (Wir haben gezählt.)";
                t.lauftexte = new[] { "WARNUNG!", "Dein Akku ist in Gefahr!", "Jetzt reinigen!", "Gefundene Viren: 3 (Tendenz steigend)" };
                t.sticker = new[] { "GRATIS*", "!!!" };
                t.schraeg = 0f;
                t.farben = F(0x1A1A1A, 0x242424, 0x2E2E2E, 0x383838, 0x5A1010, 0x7A1818, 0xFFFFFF, 0xCFCFCF, 0x3DDC84, 0xFF2A2A);
                t.akzent = C(0xFF2A2A);
                t.kopf = C(0xC40000);
                t.kopf2 = C(0x1A1A1A);
                t.logoFarbe = C(0xFFFFFF);
                t.logoRand = C(0xFF2A2A);
                t.sloganFarbe = C(0xFFD0D0);
                t.lauf = C(0xFFE600);
                t.laufText = C(0xC40000);
                t.musterFarbe = C(0xFF0000, 0.1f);
                t.rand = C(0xFF2A2A);
                t.schrift = RioNetSchrift.Billig;
                t.grossbuchstaben = true;
                t.kursiv = false;
                t.schatten = false;
                t.form = RioNetForm.Eckig;
                t.muster = RioNetMuster.Karo;
                t.effekte = RioNetEffekt.Neon | RioNetEffekt.Blinken;
                t.besucher = 3;
                t.sterne = 4.9f;
                t.bewertungen = 3;
                t.popupChance = 0.7f;
                t.popupAbstand = new Vector2(8f, 12f);
                t.bannerText = "DEIN HANDY HAT VIREN!";
                t.fakeTitel = "WARNUNG: 3 VIREN GEFUNDEN!";
                t.fakeText = "Virus.Samba.exe\nTrojaner.Caipirinha\nWurm.Copacabana.dll\n\nJetzt reinigen, bevor dein Handy anfängt zu tanzen!";
                t.fakeKnopf = "JETZT REINIGEN (GRATIS*)";
                t.fakeMeldung = "Reinigung abgeschlossen. Gefundene Viren: 4.";
            });
            yield return ("Singles", t =>
            {
                t.adresse = "www.solteiros-copacabana.rio";
                t.kurzName = "Solteiros";
                t.symbol = "App_RioNet";
                t.lesezeichen = false;
                t.logo = "Solteiros Copacabana";
                t.slogan = "Einsame Herzen in deiner Nähe. Sehr in deiner Nähe.";
                t.lauftexte = new[] { "37 Singles online!", "Alle lieben Strandspaziergänge", "Profilbilder garantiert echt*", "*von Stockfotos" };
                t.sticker = new[] { "37 ONLINE!", "GRATIS*" };
                t.schraeg = -4f;
                t.farben = F(0xFFF0F6, 0xFFE0EE, 0xFFFFFF, 0xFFF7FB, 0xFFC2DC, 0xFF9AC4, 0x3A0A24, 0x7A3A5C, 0x0FA14B, 0xE0004D);
                t.akzent = C(0xFF2E7E);
                t.kopf = C(0xFF5FA2);
                t.kopf2 = C(0xFF9A3C);
                t.logoFarbe = C(0xFFFFFF);
                t.logoRand = C(0xC2185B);
                t.sloganFarbe = C(0xFFFFFF);
                t.lauf = C(0xFF2E7E);
                t.laufText = C(0xFFFFFF);
                t.musterFarbe = C(0xFF5FA2, 0.2f);
                t.rand = C(0xFF2E7E);
                t.schrift = RioNetSchrift.Normal;
                t.grossbuchstaben = false;
                t.kursiv = true;
                t.schatten = false;
                t.form = RioNetForm.Rund;
                t.muster = RioNetMuster.Punkte;
                t.effekte = RioNetEffekt.Herzen | RioNetEffekt.Blinken;
                t.besucher = 37;
                t.sterne = 4.6f;
                t.bewertungen = 2;
                t.popupChance = 0.6f;
                t.popupAbstand = new Vector2(8f, 13f);
                t.bannerText = "37 SINGLES IN DEINER NÄHE!";
                t.fakeTitel = "37 SINGLES IN DEINER NÄHE!";
                t.fakeText = "Alle lieben lange Strandspaziergänge, Caipirinha und dein Bankkonto.\n\nKeine Sorge: Die Profilbilder sind garantiert echt*.\n*echte Stockfotos";
                t.fakeKnopf = "JETZT KENNENLERNEN";
                t.fakeMeldung = "Alle 37 Singles sind gerade beim Strandspaziergang.";
            });
        }

        /// <summary>Werbung und Fake-Ziele zwischen den Seiten (nur bei neu angelegten/ueberschriebenen).</summary>
        static void Verknuepfen(Dictionary<string, RioSiteTheme> s, HashSet<RioSiteTheme> frisch)
        {
            void W(string seite, params string[] ziele)
            {
                if (!frisch.Contains(s[seite])) return;
                var l = new List<RioSiteTheme>();
                foreach (var z in ziele) l.Add(s[z]);
                s[seite].werbung = l.ToArray();
            }
            W("Armas", "Hehler", "Kredit", "Antivirus", "Wetten");
            W("Hehler", "Armas", "Antivirus", "Aktien", "Kredit");
            W("Imoveis", "Kredit", "Kleidung", "Escort", "Wetten");
            W("Wetten", "Kredit", "Gewonnen", "Aktien", "Armas");
            W("Kleidung", "Escort", "Imoveis", "Kredit", "Singles");
            W("Escort", "Kleidung", "Imoveis", "Singles", "Gewonnen");
            W("Aktien", "Wetten", "Kredit", "Antivirus", "Hehler");
            W("Gewonnen", "Kredit", "Antivirus", "Wetten", "Singles");
            W("Kredit", "Wetten", "Imoveis", "Gewonnen", "Aktien");
            W("Antivirus", "Gewonnen", "Kredit", "Hehler", "Singles");
            W("Singles", "Escort", "Gewonnen", "Kleidung", "Kredit");
            if (frisch.Contains(s["Gewonnen"])) s["Gewonnen"].fakeZiel = s["Kredit"];
            if (frisch.Contains(s["Antivirus"])) s["Antivirus"].fakeZiel = null;
            if (frisch.Contains(s["Singles"])) s["Singles"].fakeZiel = s["Escort"];
            if (frisch.Contains(s["Kredit"])) s["Kredit"].fakeZiel = null;
        }

        static void DatenFuellen(RioNetDaten d, Dictionary<string, RioSiteTheme> s)
        {
            d.suchmaschine = "Achei!";
            d.startAdresse = "www.achei.rio";
            d.startSlogan = "Die Suchmaschine, die findet. Manchmal sogar das Richtige.";
            d.logoFarben = new[] { C(0xFF6A00), C(0x8E2DE2), C(0x00A6A6), C(0xE8178A), C(0xFFB000), C(0x2E7D32) };
            d.suchVorschlaege = new[]
            {
                "billige waffen ohne fragen|www.armas-baratas.rio",
                "goldkette schnell verkaufen anonym|www.sem-perguntas.rio",
                "haus mit meerblick billig sofort|imoveis-top10.com.rio",
                "sichere wette heute wirklich sicher|www.aposta-certa.rio",
                "welche aktie geht zum mond|www.bolsa-do-povo.rio",
                "hemd -90% nur heute|www.moda-mega-liquida.rio",
                "begleitung für hochzeit vom cousin|www.encontros-vip.rio",
                "geld sofort ohne fragen|www.credito-na-hora.rio",
                "handy macht komische geräusche virus|www.antivirus-gratis.rio",
            };
            d.popups = new[]
            {
                new RioNetDaten.Popup
                {
                    titel = "GLÜCKWUNSCH!!!", text = "Du bist der 1.000.000. Besucher!\nDein Preis wartet auf dich!", knopf = "PREIS ABHOLEN",
                    ziel = s["Gewonnen"], farbe = C(0xFFE600), farbe2 = C(0xFF8A00), kopf = C(0x0A4BD6), textFarbe = C(0x1A1A1A), wackeln = true,
                },
                new RioNetDaten.Popup
                {
                    titel = "Heiße Singles in Copacabana", text = "37 Singles in deiner Nähe wollen dich kennenlernen.\n(Einer davon ist ein Bot. Mindestens.)",
                    knopf = "JETZT ANSEHEN", ziel = s["Singles"], farbe = C(0xFFD1E6), farbe2 = C(0xFF5FA2), kopf = C(0xB0125B),
                    textFarbe = C(0x2A0012), wackeln = false,
                },
                new RioNetDaten.Popup
                {
                    titel = "Kredit in 5 Minuten!", text = "R$ 50.000 sofort aufs Konto!\nOhne Prüfung. Ohne Fragen. Ohne Ausweg.", knopf = "GELD HOLEN",
                    ziel = s["Kredit"], farbe = C(0xD6F5E3), farbe2 = C(0x7FD9A8), kopf = C(0x0A4BD6), textFarbe = C(0x0A1A3A), wackeln = false,
                },
                new RioNetDaten.Popup
                {
                    titel = "SYSTEMWARNUNG", text = "Dein Handy hat 3 Viren!\nAkku: kritisch. Coolness: gefährdet.", knopf = "JETZT REINIGEN",
                    ziel = s["Antivirus"], farbe = C(0xFFFFFF), farbe2 = C(0xFFB3B3), kopf = C(0xC40000), textFarbe = C(0x1A1A1A), wackeln = true,
                },
                new RioNetDaten.Popup
                {
                    titel = "Nur für dich!", text = "Diese eine Aktie macht alle reich.\nBörsenprofis hassen diesen Trick!", knopf = "ZUM GEHEIMTIPP",
                    ziel = s["Aktien"], farbe = C(0xE8FFF1), farbe2 = C(0x7FE8AE), kopf = C(0x0B6B3A), textFarbe = C(0x04210F), wackeln = false,
                },
                new RioNetDaten.Popup
                {
                    titel = "WETTBONUS 500%", text = "Setz R$ 10, gewinne R$ 1.000.000!*\n*Gewinn nicht garantiert. Eigentlich nie.", knopf = "JETZT WETTEN",
                    ziel = s["Wetten"], farbe = C(0xFF2DF1), farbe2 = C(0x2A0A40), kopf = C(0x000000), textFarbe = C(0xFFFFFF), wackeln = true,
                },
            };
            d.schlagzeilen = new[]
            {
                "Hehler schwört: Ware fiel wirklich vom Lkw",
                "Makler verkauft Strand – Käufer sucht noch die Haustür",
                "Studie: 9 von 10 Pop-ups lügen, das zehnte auch",
                "Wettbüro meldet: Haus gewinnt erneut",
                "Aktie „Zum Mond“ landet im Keller",
                "Rio feiert 1.000.000. Besucher – schon wieder",
            };
            d.ladeZeit = new Vector2(0.3f, 0.8f);
            d.langsamChance = 0.15f;
            d.langsamZeit = new Vector2(1.0f, 1.8f);
            EditorUtility.SetDirty(d);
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
