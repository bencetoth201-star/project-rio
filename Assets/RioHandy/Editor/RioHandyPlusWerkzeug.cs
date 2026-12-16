using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Rio.Inventar;
using Rio.WorldGen;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Rio.Handy.EditorTools
{
    /// <summary>
    /// Tools → Rio → Handy → Handy-Erweiterung einrichten: legt alles fuer die
    /// fuenf neuen Apps (Hehler, Radio, Wetter, Wetten, Aktien) und die
    /// Kontakt-Faehigkeiten an:
    ///
    ///  - Resources/RioViertel (aus RioDistricts, fuer Preise je Viertel)
    ///  - Resources/RioWetterDaten und Daten/Regen.mat
    ///  - Daten/Faehigkeit_*.asset, eingetragen bei Dente, Tio Beto, Helena, Saulo
    ///  - Shops/Hehler, Shops/Radio (+ Klaenge/Radio/*.wav), Shops/Wetten, Shops/Aktien
    ///  - Mixer-Gruppe „Radio" in Resources/RioMixer
    ///  - Prefabs/Vollbild/App_*.prefab, eingetragen in RioHandyMittel (vor Einstellungen)
    ///
    /// Vorher laufen „Shop-Apps einrichten" und damit „Alles einrichten"
    /// (Symbole, neue Kontakte). Was es schon gibt, bleibt; „... neu
    /// (überschreibt)" setzt die Werte auf die Tabellen hier zurueck.
    /// Alle Toene und Bilder sind gerechnete Platzhalter.
    /// </summary>
    public static class RioHandyPlusWerkzeug
    {
        const string Wurzel = "Assets/RioHandy";
        const string Shops = Wurzel + "/Shops";
        const string Prefabs = Wurzel + "/Prefabs/Vollbild";
        const string Symbole = Wurzel + "/Bilder/Symbole";
        const string Daten = Wurzel + "/Daten";
        const string Resourcen = Wurzel + "/Resources";
        const string RadioKlaenge = Wurzel + "/Klaenge/Radio";
        const string MixerPfad = "Assets/RioKampf/Resources/RioMixer.mixer";
        const string Fluchtwagen = "Assets/RioFahrzeuge/Modelle/valente_gt.glb";
        const int Rate = 22050;

        [MenuItem("Tools/Rio/Handy/Handy-Erweiterung einrichten")]
        public static void Menue() => Einrichten(false);

        [MenuItem("Tools/Rio/Handy/Handy-Erweiterung neu (überschreibt)")]
        public static void MenueNeu()
        {
            if (EditorUtility.DisplayDialog("Handy-Erweiterung neu",
                    "Hehler, Radio, Wetter, Wetten, Aktien und Fähigkeiten auf die Tabellen im Code zurücksetzen (Radio-Töne neu rechnen)?",
                    "Überschreiben", "Abbrechen"))
                Einrichten(true);
        }

        public static string Einrichten(bool neu)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Rio] Handy-Erweiterung geht nur ausserhalb des Play-Modus.");
                return "Play-Modus";
            }
            // Symbole, neue Kontakte (Helena, Saulo), Shop-Apps
            RioShopWerkzeug.Einrichten(false);
            foreach (var o in new[] { Shops, Prefabs, Daten, Resourcen, RadioKlaenge }) Ordner(o);

            int dateien = 0;
            var bericht = new StringBuilder();
            Viertel(ref dateien);
            Wetter(neu, ref dateien);
            Faehigkeiten(neu, ref dateien, bericht);

            var eintraege = new List<RioHandyMittel.App>
            {
                App("Hehler", "App_Hehler", 0x4A3426, 0xE0B84C, Hehler(neu, ref dateien)),
                App("Aktien", "App_Aktien", 0x7A4E35, 0x9FE08C, Aktien(neu, ref dateien)),
                App("Wetten", "App_Wetten", 0x3C7A45, 0xF4EAD6, Wetten(neu, ref dateien)),
                App("Radio", "App_Radio", 0x1F3A2B, 0x7FCB6E, Radio(neu, ref dateien, bericht)),
                App("Wetter", "App_Wetter", 0x2E5E3E, 0xF4EAD6, Prefab<RioAppWetter>("App_Wetter", null, ref dateien)),
            };
            Eintragen(eintraege, neu, bericht);
            AssetDatabase.SaveAssets();

            string meldung = "[Rio] Handy-Erweiterung eingerichtet: " + dateien + " Dateien neu.\n" + bericht;
            Debug.Log(meldung);
            return meldung;
        }

        // ------------------------------------------------ Eintragen

        static RioHandyMittel.App App(string name, string symbol, int farbe, int zeichen, RioVollbildApp prefab) =>
            new RioHandyMittel.App
            {
                name = name,
                symbol = AssetDatabase.LoadAssetAtPath<Sprite>(Symbole + "/" + symbol + ".png"),
                farbe = RioHandyFarben.Hex(farbe),
                zeichen = RioHandyFarben.Hex(zeichen),
                vollbild = prefab,
            };

        static void Eintragen(List<RioHandyMittel.App> eintraege, bool neu, StringBuilder bericht)
        {
            var m = AssetDatabase.LoadAssetAtPath<RioHandyMittel>(Resourcen + "/" + RioHandyMittel.Name + ".asset");
            if (m == null)
            {
                bericht.Append("  RioHandyMittel fehlt - erst Tools/Rio/Handy/Alles einrichten.\n");
                return;
            }
            var apps = new List<RioHandyMittel.App>(m.apps ?? new RioHandyMittel.App[0]);
            foreach (var e in eintraege)
            {
                if (e.symbol == null) bericht.Append("  Symbol fehlt fuer " + e.name + " (Tools/Rio/Handy/Alles einrichten).\n");
                int i = apps.FindIndex(a => a != null && a.name == e.name);
                if (i >= 0)
                {
                    var a = apps[i];
                    // Lesezeichen des Browsers (RioNet) bleiben Lesezeichen
                    if (string.IsNullOrEmpty(a.adresse)) a.vollbild = e.vollbild;
                    a.prefab = null;
                    if (a.symbol == null || neu) a.symbol = e.symbol;
                    if (neu)
                    {
                        a.farbe = e.farbe;
                        a.zeichen = e.zeichen;
                    }
                    continue;
                }
                int vor = apps.FindIndex(a => a != null && a.name == "Einstellungen");
                apps.Insert(vor < 0 ? apps.Count : vor, e);
            }
            m.apps = apps.ToArray();
            EditorUtility.SetDirty(m);
            bericht.Append("  " + m.apps.Length + " Apps im Handy.\n");
        }

        static T Prefab<T>(string name, Action<T> fuellen, ref int dateien) where T : RioVollbildApp
        {
            string pfad = Prefabs + "/" + name + ".prefab";
            var da = AssetDatabase.LoadAssetAtPath<T>(pfad);
            if (da != null)
            {
                if (fuellen != null)
                {
                    fuellen(da);
                    EditorUtility.SetDirty(da);
                    PrefabUtility.SavePrefabAsset(da.gameObject);
                }
                return da;
            }
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var app = go.AddComponent<T>();
            fuellen?.Invoke(app);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, pfad).GetComponent<T>();
            Object.DestroyImmediate(go);
            dateien++;
            return prefab;
        }

        // ------------------------------------------------ Viertel, Wetter

        /// <summary>RioDistricts (nur im Editor) als Laufzeit-Daten: Resources/RioViertel.</summary>
        static void Viertel(ref int dateien)
        {
            var v = Asset<RioViertel>(Resourcen + "/" + RioViertel.Name + ".asset", ref dateien, out _);
            var liste = new List<RioViertel.Eintrag>();
            foreach (var d in RioDistricts.All)
                liste.Add(new RioViertel.Eintrag
                {
                    name = d.Name,
                    art = (RioViertelArt)(int)d.Type,
                    mitte = d.Center,
                    a = d.A,
                    b = d.B,
                    formDrehung = d.FormDrehung,
                });
            v.viertel = liste.ToArray();
            EditorUtility.SetDirty(v);
        }

        static void Wetter(bool neu, ref int dateien)
        {
            var w = Asset<RioWetterDaten>(Resourcen + "/RioWetterDaten.asset", ref dateien, out bool frisch);
            if (frisch || neu || w.regenMaterial == null)
            {
                w.regenMaterial = RegenMaterial(neu, ref dateien);
                EditorUtility.SetDirty(w);
            }
        }

        static Material RegenMaterial(bool neu, ref int dateien)
        {
            string pfad = Daten + "/Regen.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(pfad);
            if (mat != null && !neu) return mat;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            bool frisch = mat == null;
            if (frisch) mat = new Material(shader);
            else mat.shader = shader;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            var farbe = new Color(0.78f, 0.86f, 1f, 0.42f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", farbe);
            mat.color = farbe;
            if (frisch)
            {
                AssetDatabase.CreateAsset(mat, pfad);
                dateien++;
            }
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------ Kontakt-Faehigkeiten

        static void Faehigkeiten(bool neu, ref int dateien, StringBuilder bericht)
        {
            var wagen = AssetDatabase.LoadAssetAtPath<GameObject>(Fluchtwagen);
            // Kontakt-Datei, Art, Titel, Text, Preis, Abklingzeit (s), Rang, Dauer (s)
            var tabelle = new (string kontakt, RioFaehigkeitArt art, string titel, string text, int preis, float ab, int rang, float dauer)[]
            {
                ("Dente", RioFaehigkeitArt.Hacker, "Kameras aus",
                 "Dente legt Kameras und Alarmanlagen in der Nähe für 90 Sekunden lahm.", 2500, 240f, 2, 90f),
                ("TioBeto", RioFaehigkeitArt.Fahrer, "Fluchtwagen",
                 "Tio Beto stellt dir in 20 Sekunden einen Wagen hin. Marker auf der Karte.", 1500, 300f, 0, 20f),
                ("Helena", RioFaehigkeitArt.Arzt, "Zusammenflicken",
                 "Dra. Helena kommt vorbei und flickt dich zusammen: volle Gesundheit.", 1200, 180f, 0, 0f),
                ("Saulo", RioFaehigkeitArt.Anwalt, "Fahndung senken",
                 "Dr. Saulo spricht mit den richtigen Leuten: ein Fahndungsstern weniger.", 5000, 600f, 3, 0f),
            };
            foreach (var t in tabelle)
            {
                var f = Asset<RioFaehigkeit>(Daten + "/Faehigkeit_" + t.kontakt + ".asset", ref dateien, out bool frisch);
                if (frisch || neu)
                {
                    f.art = t.art;
                    f.titel = t.titel;
                    f.beschreibung = t.text;
                    f.preis = t.preis;
                    f.abklingzeit = t.ab;
                    f.rangNoetig = t.rang;
                    f.dauer = t.dauer;
                    f.fahrzeug = t.art == RioFaehigkeitArt.Fahrer ? wagen : null;
                    EditorUtility.SetDirty(f);
                }
                var k = AssetDatabase.LoadAssetAtPath<RioKontakt>(Daten + "/" + t.kontakt + ".asset");
                if (k == null)
                {
                    bericht.Append("  Kontakt fehlt: " + t.kontakt + "\n");
                    continue;
                }
                if (k.faehigkeit == null || neu)
                {
                    k.faehigkeit = f;
                    EditorUtility.SetDirty(k);
                }
            }
            if (wagen == null) bericht.Append("  Fluchtwagen-Modell fehlt (" + Fluchtwagen + ") - Fahrer stellt nur den Marker.\n");
        }

        // ------------------------------------------------ Hehler

        static RioVollbildApp Hehler(bool neu, ref int dateien)
        {
            Ordner(Shops + "/Hehler");
            var k = Asset<RioHehlerKatalog>(Shops + "/Hehler/Katalog.asset", ref dateien, out bool frisch);
            if (frisch || neu)
            {
                k.titel = "Hehler";
                k.unterzeile = "Ware loswerden · Preise je Viertel und Uhrzeit";
                k.akzent = RioHandyFarben.Hex(0xE0B84C);
                k.kategorien = new[] { "Beute", "Drogen", "Wertsachen" };
                k.meineReiter = "";
                k.verkaufAnteil = 1f;
                // Viertel: Centro, Orla, Bairro, Nobre, Industrie, Favela
                k.faktoren = new[]
                {
                    // Beute: reiche Käufer im Nobre-Viertel, Hafen (Industrie) schmuggelt
                    new RioHehlerKatalog.Faktoren { viertel = new[] { 1f, 0.95f, 0.9f, 1.25f, 1.1f, 0.8f }, tag = 0.85f, abend = 1f, nacht = 1.2f, regen = 1.05f },
                    // Drogen: Strand und Nobre zahlen am meisten, nachts mehr, Regen weniger Kundschaft
                    new RioHehlerKatalog.Faktoren { viertel = new[] { 1.1f, 1.3f, 1f, 1.4f, 0.9f, 0.75f }, tag = 0.8f, abend = 1.1f, nacht = 1.3f, regen = 0.9f },
                    // Wertsachen: Centro (Märkte) und Favela kaufen gern, Nobre nicht
                    new RioHehlerKatalog.Faktoren { viertel = new[] { 1.15f, 1.05f, 1f, 0.85f, 0.95f, 1.1f }, tag = 1f, abend = 1.05f, nacht = 0.9f, regen = 1f },
                };
                k.viertelStreuung = 0.08f;
                k.ohneViertel = 0.9f;
                k.uebergabeBonus = 0.2f;
                k.uebergabeAb = 1500;
                var orte = new List<Vector3>();
                foreach (var (viertel, versatz) in new[]
                         {
                             ("Centro", new Vector2(-70, 45)), ("Tijuca", new Vector2(55, 60)), ("Copacabana", new Vector2(-50, -40)),
                             ("Zona Norte", new Vector2(70, -35)), ("Botafogo", new Vector2(-40, 65)), ("Icarai", new Vector2(45, -55)),
                         })
                    orte.Add(Ort(viertel, versatz));
                k.treffpunkte = orte.ToArray();
                EditorUtility.SetDirty(k);
            }

            // Beute aus den Heists (Art = RioBeute.Art); Grundpreis: Anteil vom Heist-Wert
            var beute = new (string art, string name, float anteil, RioPlatzhalterForm form)[]
            {
                ("Safira", "Saphir", 0.3f, RioPlatzhalterForm.Accessoire), ("Edelstein", "Edelstein", 0.3f, RioPlatzhalterForm.Accessoire),
                ("Krone", "Krone", 0.3f, RioPlatzhalterForm.Accessoire), ("Gold", "Goldbarren", 0.45f, RioPlatzhalterForm.Kiste),
                ("Jademaske", "Jademaske", 0.3f, RioPlatzhalterForm.Accessoire), ("Kunst", "Kunstwerk", 0.25f, RioPlatzhalterForm.Kiste),
                ("Bild", "Gemälde", 0.25f, RioPlatzhalterForm.Kiste), ("Bargeld", "Markiertes Bargeld", 0.6f, RioPlatzhalterForm.Kiste),
                ("Skulptur", "Skulptur", 0.3f, RioPlatzhalterForm.Kiste), ("Schmuck", "Schmuck", 0.35f, RioPlatzhalterForm.Accessoire),
                ("Uhr", "Luxusuhr", 0.35f, RioPlatzhalterForm.Accessoire), ("Tasche", "Designertasche", 0.35f, RioPlatzhalterForm.Accessoire),
                ("Wein", "Weinflaschen", 0.4f, RioPlatzhalterForm.Kiste), ("Kerzenleuchter", "Kerzenleuchter", 0.4f, RioPlatzhalterForm.Kiste),
                ("Laptop", "Laptop", 0.4f, RioPlatzhalterForm.Kiste), ("Champagner", "Champagner", 0.4f, RioPlatzhalterForm.Kiste),
                ("Zigarren", "Zigarrenkiste", 0.4f, RioPlatzhalterForm.Kiste), ("Handy", "Handy", 0.4f, RioPlatzhalterForm.Kiste),
            };
            foreach (var b in beute)
                Artikel<RioHehlerWare>(k, "Hehler", "Beute_" + b.art, neu, ref dateien, a =>
                {
                    a.anzeigeName = b.name;
                    a.kategorie = 0;
                    a.quelle = RioHehlerQuelle.Beutesack;
                    a.beuteArt = b.art;
                    a.startBestand = 0;
                    a.form = b.form;
                    int wert = RioHeist.Werte.TryGetValue(b.art, out int w) ? w : 1000;
                    a.preis = Mathf.Max(10, Mathf.RoundToInt(wert * b.anteil / 10f) * 10);
                    a.farbe = RioHandyFarben.Hex(0xC9A86E);
                    a.beschreibung = "Heist-Beute. Landet von selbst hier, wenn du sie mitnimmst.";
                });

            // Drogen aus dem Inventar
            Artikel<RioHehlerWare>(k, "Hehler", "Drogen_Pillen", neu, ref dateien, a =>
            {
                a.anzeigeName = "Pillen";
                a.kategorie = 1;
                a.quelle = RioHehlerQuelle.Inventar;
                a.gut = RioGut.Packung;
                a.preis = 70;
                a.form = RioPlatzhalterForm.Kiste;
                a.farbe = RioHandyFarben.Hex(0x7FCB6E);
                a.beschreibung = "Packung aus deinem Inventar.";
            });
            Artikel<RioHehlerWare>(k, "Hehler", "Drogen_Brick", neu, ref dateien, a =>
            {
                a.anzeigeName = "Brick";
                a.kategorie = 1;
                a.quelle = RioHehlerQuelle.Inventar;
                a.gut = RioGut.Brick;
                a.preis = 2200;
                a.form = RioPlatzhalterForm.Kiste;
                a.farbe = RioHandyFarben.Hex(0xD8C3A0);
                a.beschreibung = "Gepresster Block aus deinem Inventar.";
            });

            // Wertsachen: Kleinkram von der Strasse (Startbestand zum Ausprobieren) und Zigarren aus dem Inventar
            var wert = new (string datei, string name, int preis, int start, RioPlatzhalterForm form, string text)[]
            {
                ("Goldkette", "Goldkette", 1800, 1, RioPlatzhalterForm.Accessoire, "Abgerissen in der Lapa. Nicht tragen."),
                ("Smartphone", "Smartphone", 450, 2, RioPlatzhalterForm.Kiste, "Gesperrt, aber die Teile sind was wert."),
                ("Sonnenbrille", "Sonnenbrille", 220, 1, RioPlatzhalterForm.Accessoire, "Markenbrille vom Strand."),
                ("Armbanduhr", "Armbanduhr", 2600, 1, RioPlatzhalterForm.Accessoire, "Schwer, golden, vermutlich echt."),
            };
            foreach (var w in wert)
                Artikel<RioHehlerWare>(k, "Hehler", "Wert_" + w.datei, neu, ref dateien, a =>
                {
                    a.anzeigeName = w.name;
                    a.kategorie = 2;
                    a.quelle = RioHehlerQuelle.Beutesack;
                    a.beuteArt = "";
                    a.startBestand = w.start;
                    a.preis = w.preis;
                    a.form = w.form;
                    a.farbe = RioHandyFarben.Hex(0xB4543A);
                    a.beschreibung = w.text;
                });
            Artikel<RioHehlerWare>(k, "Hehler", "Wert_Zigarre", neu, ref dateien, a =>
            {
                a.anzeigeName = "Zigarre";
                a.kategorie = 2;
                a.quelle = RioHehlerQuelle.Inventar;
                a.gut = RioGut.Zigarre;
                a.preis = 100;
                a.form = RioPlatzhalterForm.Kiste;
                a.farbe = RioHandyFarben.Hex(0x8A6242);
                a.beschreibung = "Kubanische aus deinem Inventar.";
            });
            return Prefab<RioAppHehler>("App_Hehler", a => a.katalog = k, ref dateien);
        }

        // ------------------------------------------------ Aktien

        static RioVollbildApp Aktien(bool neu, ref int dateien)
        {
            Ordner(Shops + "/Aktien");
            var k = Asset<RioShopKatalog>(Shops + "/Aktien/Katalog.asset", ref dateien, out bool frisch);
            if (frisch || neu)
            {
                k.titel = "Bolsa Rio";
                k.unterzeile = "Aktien und Krypto · Kurse alle 5 Spielminuten";
                k.akzent = RioHandyFarben.Hex(0x9FE08C);
                k.kategorien = new[] { "Aktien", "Krypto" };
                k.meineReiter = "Depot";
                k.verkaufAnteil = 1f;
                EditorUtility.SetDirty(k);
            }
            // Datei, Name, Kürzel, Reiter, Start, Schwankung, Trend, Heist, Fall, Farbe, Text
            var tabelle = new (string datei, string name, string kuerzel, int reiter, float start, float schw, float trend, string heist,
                               float fall, int farbe, string text)[]
            {
                ("IMPR", "Grupo Império", "IMPR", 0, 84.5f, 1.1f, 0.1f, "casa_imperio", 1.5f, 0xC9A86E,
                 "Holding der Familie Império: Immobilien, Kunsthandel, Sicherheit. Fällt, wenn in der Casa Império etwas passiert."),
                ("SOBR", "Soberana Náutica", "SOBR", 0, 46.2f, 1.3f, 0.05f, "yacht_soberana", 2f, 0x6FA8C8,
                 "Werft und Yachtcharter. Ein Überfall auf die Soberana drückt den Kurs."),
                ("GNBR", "Banco Guanabara", "GNBR", 0, 31.8f, 0.8f, 0.15f, "", 0f, 0x3C7A45,
                 "Solide Bank mit Filialen in Rio und Niterói."),
                ("PATL", "Petro Atlântica", "PATL", 0, 22.4f, 1.6f, 0f, "", 0f, 0x332820,
                 "Ölförderung vor der Küste. Schwankt mit dem Ölpreis."),
                ("MRTL", "Morro Telecom", "MRTL", 0, 12.9f, 1.9f, 0.2f, "", 0f, 0xE07A5F,
                 "Handynetz für die Morros. Wächst schnell, wackelt stark."),
                ("RIOC", "RioCoin", "RIOC", 1, 380f, 3.2f, 0.2f, "", 0f, 0xE0B84C,
                 "Die Krypto-Währung der Stadt. Beliebt bei allen, die nicht gern Fragen beantworten."),
                ("SMBT", "SambaToken", "SMBT", 1, 4.75f, 4.5f, 0f, "", 0f, 0x7FCB6E,
                 "Token aus der Karnevalsszene. Steigt und fällt mit dem Hype."),
                ("CRNV", "Carnaval Cash", "CRNV", 1, 0.92f, 6f, -0.1f, "", 0f, 0xB4543A,
                 "Billig, laut und sehr riskant."),
            };
            foreach (var t in tabelle)
                Artikel<RioBoersenWert>(k, "Aktien", t.datei, neu, ref dateien, a =>
                {
                    a.anzeigeName = t.name;
                    a.kuerzel = t.kuerzel;
                    a.kategorie = t.reiter;
                    a.startKurs = t.start;
                    a.schwankung = t.schw;
                    a.trend = t.trend;
                    a.heist = t.heist;
                    a.heistFall = t.fall;
                    a.preis = Mathf.CeilToInt(t.start);
                    a.farbe = RioHandyFarben.Hex(t.farbe);
                    a.bildIstPlatzhalter = false;
                    a.beschreibung = t.text;
                });
            return Prefab<RioAppBoerse>("App_Aktien", a => a.katalog = k, ref dateien);
        }

        // ------------------------------------------------ Wetten

        static RioVollbildApp Wetten(bool neu, ref int dateien)
        {
            Ordner(Shops + "/Wetten");
            var d = Asset<RioWettDaten>(Shops + "/Wetten/Wetten.asset", ref dateien, out bool frisch);
            if (frisch || neu)
            {
                var teams = new (string name, string kurz, int staerke, int farbe)[]
                {
                    ("Atlético Tijuca", "ATL", 78, 0xC8553D), ("Grêmio Maré", "GRM", 64, 0x3C7A45),
                    ("Sport Copacabana", "SPC", 82, 0xE0B84C), ("União Lapa", "UNL", 70, 0x6FA8C8),
                    ("Esporte Rocinha", "ESR", 60, 0x7FCB6E), ("Real Niterói", "RNI", 86, 0xF4EAD6),
                    ("Estrela Méier", "EMR", 68, 0xB4543A), ("Ilha FC", "IFC", 57, 0x8A6242),
                };
                var liste = new List<RioWettDaten.Team>();
                foreach (var t in teams)
                    liste.Add(new RioWettDaten.Team { name = t.name, kurz = t.kurz, staerke = t.staerke, farbe = RioHandyFarben.Hex(t.farbe) });
                d.teams = liste.ToArray();
                d.spieleOffen = 4;
                d.spielDauer = 45;
                d.abstand = 20;
                d.vorlauf = 25;
                d.marge = 0.07f;
                d.heimVorteil = 4f;
                d.maxEinsatz = new[] { 500, 1000, 2500, 5000, 10000, 25000 };
                d.einsaetze = new[] { 100, 250, 500, 1000, 2500, 5000, 10000, 25000 };
                EditorUtility.SetDirty(d);
            }
            return Prefab<RioAppWetten>("App_Wetten", a => a.daten = d, ref dateien);
        }

        // ------------------------------------------------ Radio

        static RioVollbildApp Radio(bool neu, ref int dateien, StringBuilder bericht)
        {
            Ordner(Shops + "/Radio");
            Mixergruppe("Radio", bericht);
            // Datei, Name, Frequenz, Genre, Farbe, Text, Titel (Datei, Name, Rechner)
            var tabelle = new (string datei, string name, string frequenz, string genre, int farbe, string text,
                               (string datei, string name, Func<int, float[]> rechnen)[] titel)[]
            {
                ("BaileFunk", "Baile 103", "103,1 FM", "Baile Funk", 0xE07A5F, "Tamborzão aus den Morros, rund um die Uhr.",
                 new (string, string, Func<int, float[]>)[] { ("Baile_1", "Tamborzão da Maré", s => BaileFunk(s, 0)), ("Baile_2", "Passinho Noturno", s => BaileFunk(s, 1)) }),
                ("Samba", "Samba Rio", "94,5 FM", "Samba & Pagode", 0xE0B84C, "Roda de samba aus Lapa und Madureira.",
                 new (string, string, Func<int, float[]>)[] { ("Samba_1", "Roda de Botafogo", s => Samba(s, 0)), ("Samba_2", "Pandeiro na Lapa", s => Samba(s, 1)) }),
                ("HipHop", "Morro FM", "99,9 FM", "Hip-Hop", 0x7FCB6E, "Rap aus der Zona Norte.",
                 new (string, string, Func<int, float[]>)[] { ("HipHop_1", "Laje 88", s => HipHop(s, 0)), ("HipHop_2", "Linha Vermelha", s => HipHop(s, 1)) }),
                ("Talk", "Fala Rio", "88,3 FM", "Talk & News", 0x6FA8C8, "Nachrichten, Verkehr und Gerüchte aus der Stadt.",
                 new (string, string, Func<int, float[]>)[] { ("Talk_1", "Bom dia, Rio", s => Talk(s, 0)), ("Talk_2", "Trânsito e tempo", s => Talk(s, 1)) }),
            };
            var sender = new List<RioRadioSender>();
            int nr = 0;
            foreach (var t in tabelle)
            {
                var s = Asset<RioRadioSender>(Shops + "/Radio/" + t.datei + ".asset", ref dateien, out bool frisch);
                var clips = new List<AudioClip>();
                var namen = new List<string>();
                foreach (var ti in t.titel)
                {
                    clips.Add(Wav(RadioKlaenge + "/" + ti.datei + ".wav", () => ti.rechnen(1000 + nr * 17 + clips.Count), neu, ref dateien));
                    namen.Add(ti.name);
                }
                if (frisch || neu || s.titel == null || s.titel.Length == 0 || Array.Exists(s.titel, c => c == null))
                {
                    s.anzeigeName = t.name;
                    s.frequenz = t.frequenz;
                    s.genre = t.genre;
                    s.farbe = RioHandyFarben.Hex(t.farbe);
                    s.beschreibung = t.text;
                    s.titel = clips.ToArray();
                    s.titelNamen = namen.ToArray();
                    s.istPlatzhalter = true;
                    EditorUtility.SetDirty(s);
                }
                sender.Add(s);
                nr++;
            }
            return Prefab<RioAppRadio>("App_Radio", a => a.sender = sender.ToArray(), ref dateien);
        }

        /// <summary>Gruppe im Mixer RioMixer anlegen (wie die Waffen-Gruppe), ueber den Editor-Typ AudioMixerController.</summary>
        static void Mixergruppe(string name, StringBuilder bericht)
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPfad);
            if (mixer == null)
            {
                bericht.Append("  Mixer fehlt (" + MixerPfad + ") - erst Tools/Rio/Waffen-Klaenge bauen.\n");
                return;
            }
            if (mixer.FindMatchingGroups(name).Length > 0) return;
            try
            {
                Type typ = null;
                foreach (var t in TypeCache.GetTypesDerivedFrom<AudioMixer>())
                    if (t.FullName == "UnityEditor.Audio.AudioMixerController") typ = t;
                if (typ == null) throw new Exception("AudioMixerController nicht gefunden");
                const BindingFlags alle = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
                var gruppe = typ.GetMethod("CreateNewGroup", alle).Invoke(mixer, new object[] { name, false });
                var master = typ.GetProperty("masterGroup", alle).GetValue(mixer);
                typ.GetMethod("AddChildToParent", alle).Invoke(mixer, new[] { gruppe, master });
                try { typ.GetMethod("AddGroupToCurrentView", alle)?.Invoke(mixer, new[] { gruppe }); }
                catch (Exception) { }
                EditorUtility.SetDirty(mixer);
                AssetDatabase.SaveAssets();
                bericht.Append("  Mixer-Gruppe „" + name + "\" angelegt.\n");
            }
            catch (Exception e)
            {
                bericht.Append("  Mixer-Gruppe nicht automatisch: " + (e.InnerException ?? e).Message
                               + "\n  Von Hand: Fenster Audio Mixer → RioMixer → Groups + → Name " + name + ".\n");
            }
        }

        // ------------------------------------------------ Platzhalter-Musik (gerechnet)

        const float Laenge = 12f;

        static float[] Puffer() => new float[(int)(Laenge * Rate)];

        static float Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        /// <summary>Bassdrum: Sinus mit fallender Tonhoehe.</summary>
        static void Kick(float[] b, float t0, float laut, float von = 120f, float bis = 45f)
        {
            int s0 = (int)(t0 * Rate), n = (int)(0.35f * Rate);
            float phase = 0f;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float f = bis + (von - bis) * Mathf.Exp(-t * 28f);
                phase += 2f * Mathf.PI * f / Rate;
                b[s0 + i] += Mathf.Sin(phase) * Mathf.Exp(-t * 9f) * laut;
            }
        }

        /// <summary>Rauschen (Snare, Clap, Hi-Hat): hell = Hochpass.</summary>
        static void Rauschen(float[] b, float t0, float laut, float abfall, bool hell, Random r, float ton = 0f)
        {
            int s0 = (int)(t0 * Rate), n = (int)(Mathf.Min(0.5f, abfall * 6f) * Rate);
            float alt = 0f;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float x = (float)(r.NextDouble() * 2.0 - 1.0);
                float y = hell ? x - alt : x;
                alt = x;
                float tonAnteil = ton > 0f ? Mathf.Sin(2f * Mathf.PI * ton * t) * Mathf.Exp(-t * 30f) * 0.6f : 0f;
                b[s0 + i] += (y * (hell ? 0.6f : 1f) + tonAnteil) * Mathf.Exp(-t / abfall) * laut;
            }
        }

        /// <summary>Ton aus Sinus (plus Obertoene), Huellkurve mit Anschlag und Abfall.</summary>
        static void Ton(float[] b, float t0, float dauer, float f, float laut, float obertoene = 0.3f, float anschlag = 0.005f)
        {
            int s0 = (int)(t0 * Rate), n = (int)(dauer * Rate);
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float h = Mathf.Min(1f, t / anschlag) * Mathf.Exp(-t * 3.5f / dauer);
                float w = 2f * Mathf.PI * f * t;
                b[s0 + i] += (Mathf.Sin(w) + obertoene * Mathf.Sin(2f * w) + obertoene * 0.4f * Mathf.Sin(3f * w)) * h * laut;
            }
        }

        /// <summary>Gezupfte Saite (Karplus-Strong): Cavaquinho, Gitarre.</summary>
        static void Zupfen(float[] b, float t0, float f, float laut, float dauer, Random r, float daempfung = 0.996f)
        {
            int s0 = (int)(t0 * Rate), n = (int)(dauer * Rate);
            int p = Mathf.Max(2, Mathf.RoundToInt(Rate / f));
            var ring = new float[p];
            for (int i = 0; i < p; i++) ring[i] = (float)(r.NextDouble() * 2.0 - 1.0);
            int k = 0;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float x = ring[k];
                int naechster = (k + 1) % p;
                ring[k] = (x + ring[naechster]) * 0.5f * daempfung;
                k = naechster;
                b[s0 + i] += x * laut;
            }
        }

        /// <summary>Akkord-Flaeche (Pad): Sinus-Stimmen mit weichem Ein- und Ausblenden.</summary>
        static void Flaeche(float[] b, float t0, float dauer, int[] noten, float laut, float tremolo = 0f)
        {
            int s0 = (int)(t0 * Rate), n = (int)(dauer * Rate);
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float h = Mathf.Min(1f, t / 0.08f) * Mathf.Min(1f, (dauer - t) / 0.15f) * (1f - tremolo * 0.5f * (1f + Mathf.Sin(t * 2f * Mathf.PI * 5f)));
                float s = 0f;
                foreach (int m in noten)
                {
                    float w = 2f * Mathf.PI * Hz(m) * t;
                    s += Mathf.Sin(w) + 0.25f * Mathf.Sin(2f * w);
                }
                b[s0 + i] += s / noten.Length * h * laut;
            }
        }

        static float[] BaileFunk(int saat, int variante)
        {
            var b = Puffer();
            var r = new Random(saat);
            float bpm = variante == 0 ? 130f : 128f, s16 = 60f / bpm / 4f;
            int[] wurzeln = variante == 0 ? new[] { 45, 41, 43, 40 } : new[] { 38, 41, 36, 43 };
            int[] kick = { 0, 3, 6, 10, 14 };
            int[] clap = { 4, 12 };
            int[] tom = { 7, 9, 15 };
            for (int takt = 0; takt * 16 * s16 < Laenge; takt++)
            {
                int wurzel = wurzeln[takt % wurzeln.Length];
                for (int st = 0; st < 16; st++)
                {
                    float t = (takt * 16 + st) * s16;
                    if (t >= Laenge) break;
                    if (Array.IndexOf(kick, st) >= 0)
                    {
                        Kick(b, t, 0.9f);
                        Ton(b, t, s16 * 2.6f, Hz(wurzel - 12), 0.55f, 0.1f);
                    }
                    if (Array.IndexOf(clap, st) >= 0) Rauschen(b, t, 0.5f, 0.06f, false, r, 190f);
                    if (Array.IndexOf(tom, st) >= 0) Kick(b, t, 0.35f, 260f, 150f);
                    if (st % 2 == 1) Rauschen(b, t, 0.12f, 0.015f, true, r);
                    if (st == 2 || st == 10) Flaeche(b, t, s16 * 1.5f, new[] { wurzel + 12, wurzel + 15, wurzel + 19 }, 0.22f);
                }
                // Stimm-Schnipsel (Platzhalter fuer MC-Rufe)
                if (variante == 1 && takt % 2 == 1) Silbe(b, takt * 16 * s16 + 8 * s16, 0.16f, 210f, 1, 0.35f, r);
            }
            return Fertig(b);
        }

        static float[] Samba(int saat, int variante)
        {
            var b = Puffer();
            var r = new Random(saat);
            float bpm = variante == 0 ? 98f : 104f, s16 = 60f / bpm / 4f;
            int[][] akkorde = variante == 0
                ? new[] { new[] { 60, 64, 67, 69 }, new[] { 57, 61, 64, 67 }, new[] { 62, 65, 69, 72 }, new[] { 55, 59, 62, 65 } }
                : new[] { new[] { 57, 60, 64, 67 }, new[] { 62, 66, 69, 72 }, new[] { 55, 59, 62, 65 }, new[] { 60, 64, 67, 71 } };
            bool[] tamborim = { true, false, true, true, false, true, true, false, true, false, true, true, false, true, true, false };
            int[] strum = { 0, 3, 6, 8, 11, 14 };
            for (int takt = 0; takt * 16 * s16 < Laenge; takt++)
            {
                var ak = akkorde[takt % akkorde.Length];
                for (int st = 0; st < 16; st++)
                {
                    float t = (takt * 16 + st) * s16;
                    if (t >= Laenge) break;
                    // Surdo: Schlag auf der Zwei
                    if (st == 4 || st == 12) Kick(b, t, st == 12 ? 0.8f : 0.45f, 95f, 62f);
                    if (tamborim[st]) Rauschen(b, t, 0.16f, 0.012f, true, r, 1900f);
                    Rauschen(b, t, st % 4 == 0 ? 0.09f : 0.05f, 0.02f, true, r);
                    if (Array.IndexOf(strum, st) >= 0)
                        for (int i = 0; i < ak.Length; i++) Zupfen(b, t + i * 0.008f, Hz(ak[i] + 12), 0.12f, s16 * 3f, r, 0.993f);
                    // Bass (7-Saiter): Grundton und Quinte im Wechsel
                    if (st % 4 == 0) Zupfen(b, t, Hz(ak[0] - 24 + (st == 8 ? 7 : 0)), 0.35f, s16 * 4f, r, 0.998f);
                }
            }
            return Fertig(b);
        }

        static float[] HipHop(int saat, int variante)
        {
            var b = Puffer();
            var r = new Random(saat);
            float bpm = variante == 0 ? 88f : 92f, s16 = 60f / bpm / 4f;
            int[][] akkorde = variante == 0
                ? new[] { new[] { 50, 53, 57, 60, 64 }, new[] { 55, 58, 62, 65 }, new[] { 58, 62, 65, 69 }, new[] { 57, 61, 64, 67 } }
                : new[] { new[] { 52, 55, 59, 62 }, new[] { 48, 52, 55, 59 }, new[] { 53, 57, 60, 64 }, new[] { 50, 53, 57, 60 } };
            int[] kick = variante == 0 ? new[] { 0, 7, 10 } : new[] { 0, 3, 8, 11 };
            for (int takt = 0; takt * 16 * s16 < Laenge; takt++)
            {
                var ak = akkorde[takt % akkorde.Length];
                Flaeche(b, takt * 16 * s16, 16 * s16, ak, 0.2f, 0.35f);
                for (int st = 0; st < 16; st++)
                {
                    // Swing: jede zweite Sechzehntel etwas spaeter
                    float t = (takt * 16 + st) * s16 + (st % 2 == 1 ? s16 * 0.18f : 0f);
                    if (t >= Laenge) break;
                    if (Array.IndexOf(kick, st) >= 0)
                    {
                        Kick(b, t, 0.95f, 110f, 48f);
                        Ton(b, t, s16 * 3f, Hz(ak[0] - 24), 0.5f, 0.05f);
                    }
                    if (st == 4 || st == 12) Rauschen(b, t, 0.55f, 0.07f, false, r, 220f);
                    if (st % 2 == 0) Rauschen(b, t, st % 4 == 0 ? 0.14f : 0.08f, 0.018f, true, r);
                }
            }
            return Fertig(b);
        }

        static float[] Talk(int saat, int variante)
        {
            var b = Puffer();
            var r = new Random(saat);
            // Jingle: drei Toene und eine Glocke
            int[] jingle = variante == 0 ? new[] { 72, 76, 79 } : new[] { 74, 79, 83 };
            for (int i = 0; i < 3; i++) Ton(b, 0.05f + i * 0.16f, 0.5f, Hz(jingle[i]), 0.35f, 0.2f);
            Ton(b, 0.55f, 1.2f, Hz(jingle[2] + 12), 0.2f, 0.5f);
            // Leise Musik darunter
            for (float t = 0f; t < Laenge; t += 2.4f) Flaeche(b, t, 2.4f, new[] { 60, 64, 67, 71 }, 0.04f);
            // Zwei Sprecher im Wechsel (Silben mit Formanten, Platzhalter fuer echte Moderation)
            float zeit = 1.6f;
            int sprecher = 0;
            while (zeit < Laenge - 0.5f)
            {
                float satzEnde = Mathf.Min(Laenge - 0.3f, zeit + 1.4f + (float)r.NextDouble() * 1.8f);
                float grund = sprecher == 0 ? 118f : 195f;
                while (zeit < satzEnde)
                {
                    float dauer = 0.11f + (float)r.NextDouble() * 0.12f;
                    // Satzmelodie: faellt zum Satzende
                    float melodie = 1f + 0.12f * Mathf.Sin(zeit * 3.1f) - 0.1f * Mathf.InverseLerp(satzEnde - 1f, satzEnde, zeit);
                    Silbe(b, zeit, dauer, grund * melodie, r.Next(5), 0.5f, r);
                    zeit += dauer + 0.015f + (r.NextDouble() < 0.15 ? 0.12f : 0f);
                }
                zeit += 0.3f + (float)r.NextDouble() * 0.35f;
                sprecher = 1 - sprecher;
            }
            return Fertig(b);
        }

        static readonly float[,] Vokale =
        {
            { 800f, 1200f, 2500f }, // a
            { 400f, 2000f, 2600f }, // e
            { 300f, 2300f, 3000f }, // i
            { 450f, 800f, 2800f },  // o
            { 325f, 700f, 2500f },  // u
        };

        /// <summary>Eine Silbe: Konsonant (Rauschen) und Vokal (Pulsfolge durch drei Formant-Resonatoren).</summary>
        static void Silbe(float[] b, float t0, float dauer, float grund, int vokal, float laut, Random r)
        {
            int s0 = (int)(t0 * Rate), n = (int)(dauer * Rate);
            float phase = 0f;
            var y1 = new float[3];
            var y2 = new float[3];
            float konsonant = r.NextDouble() < 0.6 ? 0.025f : 0f;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                phase += grund * (1f + 0.02f * Mathf.Sin(t * 30f)) / Rate;
                float puls = phase % 1f < 0.5f ? 1f - 4f * (phase % 1f) : 0f; // kurzer Puls je Periode
                float x = t < konsonant ? (float)(r.NextDouble() * 2.0 - 1.0) * 0.4f : puls;
                float s = 0f;
                for (int f = 0; f < 3; f++)
                {
                    float fq = Vokale[vokal, f], bw = 80f + f * 40f;
                    float rr = Mathf.Exp(-Mathf.PI * bw / Rate);
                    float b1 = 2f * rr * Mathf.Cos(2f * Mathf.PI * fq / Rate), b2 = -rr * rr;
                    float y = (1f - rr) * x + b1 * y1[f] + b2 * y2[f];
                    y2[f] = y1[f];
                    y1[f] = y;
                    s += y * (f == 0 ? 1f : f == 1 ? 0.6f : 0.3f);
                }
                float h = Mathf.Min(1f, t / 0.015f) * Mathf.Min(1f, (dauer - t) / 0.03f);
                b[s0 + i] += s * h * laut;
            }
        }

        /// <summary>Auf -1 dB normieren, kurz ein- und ausblenden (nahtlos hintereinander).</summary>
        static float[] Fertig(float[] b)
        {
            float max = 1e-4f;
            foreach (float x in b) max = Mathf.Max(max, Mathf.Abs(x));
            float g = 0.85f / max;
            int rand = Rate / 50;
            for (int i = 0; i < b.Length; i++)
            {
                float h = Mathf.Min(1f, Mathf.Min(i, b.Length - 1 - i) / (float)rand);
                b[i] = Mathf.Clamp(b[i] * g * h, -1f, 1f);
            }
            return b;
        }

        /// <summary>WAV (16 Bit mono) schreiben, falls noch nicht da (oder neu), importieren: mono, Vorbis, komprimiert im Speicher.</summary>
        static AudioClip Wav(string pfad, Func<float[]> rechnen, bool neu, ref int dateien)
        {
            var da = AssetDatabase.LoadAssetAtPath<AudioClip>(pfad);
            if (da != null && !neu) return da;
            var s = rechnen();
            using (var w = new BinaryWriter(File.Create(pfad)))
            {
                int bytes = s.Length * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + bytes);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(Rate);
                w.Write(Rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(bytes);
                foreach (float x in s) w.Write((short)Mathf.RoundToInt(x * 32767f));
            }
            AssetDatabase.ImportAsset(pfad, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(pfad) is AudioImporter imp)
            {
                imp.forceToMono = true;
                imp.loadInBackground = true;
                var e = imp.defaultSampleSettings;
                e.loadType = AudioClipLoadType.CompressedInMemory;
                e.compressionFormat = AudioCompressionFormat.Vorbis;
                e.quality = 0.45f;
                imp.defaultSampleSettings = e;
                imp.SaveAndReimport();
            }
            if (da == null) dateien++;
            return AssetDatabase.LoadAssetAtPath<AudioClip>(pfad);
        }

        // ------------------------------------------------ Hilfen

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

        /// <summary>Artikel anlegen (oder holen); fuellen nur neu oder beim Ueberschreiben. Danach im Katalog.</summary>
        static T Artikel<T>(RioShopKatalog k, string ordner, string datei, bool neu, ref int dateien, Action<T> fuellen)
            where T : RioShopArtikel
        {
            var a = Asset<T>(Shops + "/" + ordner + "/" + datei + ".asset", ref dateien, out bool frisch);
            if (frisch || neu)
            {
                a.id = ordner.ToLowerInvariant() + "_" + datei.ToLowerInvariant();
                a.bild = null;
                a.bildIstPlatzhalter = true;
                fuellen(a);
                EditorUtility.SetDirty(a);
            }
            var liste = new List<RioShopArtikel>(k.artikel ?? new RioShopArtikel[0]);
            if (!liste.Contains(a))
            {
                liste.Add(a);
                k.artikel = liste.ToArray();
                EditorUtility.SetDirty(k);
            }
            return a;
        }

        /// <summary>Weltort in der Mitte eines Viertels plus Versatz (Meter), Hoehe vom Boden, falls die Welt offen ist.</summary>
        static Vector3 Ort(string viertel, Vector2 versatz)
        {
            Vector2 mitte = Vector2.zero;
            bool gefunden = false;
            foreach (var d in RioDistricts.All)
            {
                if (d.Name != viertel) continue;
                mitte = d.Center;
                gefunden = true;
                break;
            }
            if (!gefunden) Debug.LogWarning("[Rio] Handy-Erweiterung: Viertel unbekannt: " + viertel);
            var p = new Vector3(mitte.x + versatz.x, 0f, mitte.y + versatz.y);
            if (Physics.Raycast(new Vector3(p.x, 3000f, p.z), Vector3.down, out var hit, 6000f, ~0, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y;
            return p;
        }

        static void Ordner(string pfad)
        {
            if (AssetDatabase.IsValidFolder(pfad)) return;
            string eltern = Path.GetDirectoryName(pfad)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(eltern) && !AssetDatabase.IsValidFolder(eltern)) Ordner(eltern);
            AssetDatabase.CreateFolder(eltern, Path.GetFileName(pfad));
        }
    }
}
