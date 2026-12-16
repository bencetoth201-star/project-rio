using System.Collections.Generic;
using System.IO;
using Rio.Waffenrad;
using Rio.WorldGen;
using UnityEditor;
using UnityEngine;

namespace Rio.Handy.EditorTools
{
    /// <summary>
    /// Tools → Rio → Handy → Shop-Apps einrichten: legt die vier
    /// Vollbild-Apps an (Clothing Store, Imóveis, Escort-Service, Armas) -
    /// Kataloge und Artikel als ScriptableObjects unter
    /// Assets/RioHandy/Shops/, die App-Prefabs unter
    /// Assets/RioHandy/Prefabs/Vollbild/ - und traegt sie in RioHandyMittel
    /// ein (vor den Einstellungen). Vorher laeuft „Alles einrichten" (neue
    /// Symbole, Karten-App).
    ///
    /// Was es schon gibt, bleibt (Preise, Texte, Bilder, die jemand
    /// geaendert hat); „... neu (überschreibt)" setzt alles auf die Tabelle
    /// hier zurueck. Orte (Haeuser, Treffpunkte) kommen aus der Mitte der
    /// Viertel (RioDistricts), die Hoehe vom Boden, falls die Welt offen ist.
    /// Alle Bilder sind gerechnete Platzhalter (Feld „bild" leer).
    /// </summary>
    public static class RioShopWerkzeug
    {
        const string Wurzel = "Assets/RioHandy";
        const string Shops = Wurzel + "/Shops";
        const string Prefabs = Wurzel + "/Prefabs/Vollbild";
        const string Symbole = Wurzel + "/Bilder/Symbole";
        const string WaffenDaten = "Assets/RioWaffenrad/Daten";

        [MenuItem("Tools/Rio/Handy/Shop-Apps einrichten")]
        public static void Menue() => Einrichten(false);

        [MenuItem("Tools/Rio/Handy/Shop-Apps neu (überschreibt)")]
        public static void MenueNeu()
        {
            if (EditorUtility.DisplayDialog("Shop-Apps neu", "Alle Kataloge und Artikel auf die Tabelle im Code zurücksetzen?",
                                            "Überschreiben", "Abbrechen"))
                Einrichten(true);
        }

        public static string Einrichten(bool neu)
        {
            // Symbole (App_Kleidung ...) und Karten-App
            RioHandyWerkzeug.Einrichten(false);
            Ordner(Shops);
            Ordner(Prefabs);

            int dateien = 0;
            var eintraege = new List<RioHandyMittel.App>
            {
                App("Clothing", "App_Kleidung", 0x7A4E35, 0xF4EAD6, Kleidung(neu, ref dateien), ref dateien),
                App("Imóveis", "App_Imoveis", 0x1F3A2B, 0x6DB35F, Imoveis(neu, ref dateien), ref dateien),
                App("Escort", "App_Escort", 0x7E4A45, 0xF4EAD6, Escort(neu, ref dateien), ref dateien),
                App("Armas", "App_Armas", 0x332820, 0xC8553D, Armas(neu, ref dateien), ref dateien),
            };

            var m = AssetDatabase.LoadAssetAtPath<RioHandyMittel>(Wurzel + "/Resources/" + RioHandyMittel.Name + ".asset");
            if (m == null)
            {
                Debug.LogError("[Rio] RioHandyMittel fehlt - erst Tools/Rio/Handy/Alles einrichten.");
                return "RioHandyMittel fehlt";
            }
            var apps = new List<RioHandyMittel.App>(m.apps ?? new RioHandyMittel.App[0]);
            foreach (var e in eintraege)
            {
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
            AssetDatabase.SaveAssets();

            string meldung = "[Rio] Shop-Apps eingerichtet: " + dateien + " Dateien neu, " + m.apps.Length + " Apps im Handy.";
            Debug.Log(meldung);
            return meldung;
        }

        // ------------------------------------------------ Apps

        static RioHandyMittel.App App(string name, string symbol, int farbe, int zeichen, RioVollbildApp prefab, ref int dateien) =>
            new RioHandyMittel.App
            {
                name = name,
                symbol = AssetDatabase.LoadAssetAtPath<Sprite>(Symbole + "/" + symbol + ".png"),
                farbe = RioHandyFarben.Hex(farbe),
                zeichen = RioHandyFarben.Hex(zeichen),
                vollbild = prefab,
            };

        static T Prefab<T>(string name, RioShopKatalog katalog, ref int dateien) where T : RioShopApp
        {
            string pfad = Prefabs + "/" + name + ".prefab";
            var da = AssetDatabase.LoadAssetAtPath<T>(pfad);
            if (da != null)
            {
                if (da.katalog != katalog)
                {
                    da.katalog = katalog;
                    EditorUtility.SetDirty(da);
                    PrefabUtility.SavePrefabAsset(da.gameObject);
                }
                return da;
            }
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var app = go.AddComponent<T>();
            app.katalog = katalog;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, pfad).GetComponent<T>();
            Object.DestroyImmediate(go);
            dateien++;
            return prefab;
        }

        static RioShopKatalog Katalog(string ordner, string titel, string unterzeile, int akzent, string[] kategorien,
                                      string meine, bool neu, ref int dateien)
        {
            Ordner(Shops + "/" + ordner);
            string pfad = Shops + "/" + ordner + "/Katalog.asset";
            var k = AssetDatabase.LoadAssetAtPath<RioShopKatalog>(pfad);
            bool frisch = k == null;
            if (frisch)
            {
                k = ScriptableObject.CreateInstance<RioShopKatalog>();
                AssetDatabase.CreateAsset(k, pfad);
                dateien++;
            }
            if (frisch || neu)
            {
                k.titel = titel;
                k.unterzeile = unterzeile;
                k.akzent = RioHandyFarben.Hex(akzent);
                k.kategorien = kategorien;
                k.meineReiter = meine;
                k.verkaufAnteil = 0.7f;
                EditorUtility.SetDirty(k);
            }
            return k;
        }

        /// <summary>Artikel anlegen (oder holen); fuellen nur neu oder beim Ueberschreiben. Danach im Katalog.</summary>
        static T Artikel<T>(RioShopKatalog k, string ordner, string datei, bool neu, ref int dateien, System.Action<T> fuellen)
            where T : RioShopArtikel
        {
            string pfad = Shops + "/" + ordner + "/" + datei + ".asset";
            var a = AssetDatabase.LoadAssetAtPath<T>(pfad);
            bool frisch = a == null;
            if (frisch)
            {
                a = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(a, pfad);
                dateien++;
            }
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

        // ------------------------------------------------ Clothing Store

        static RioVollbildApp Kleidung(bool neu, ref int dateien)
        {
            var k = Katalog("Kleidung", "Clothing Store", "Online-Klamottenshop · Lieferung in den Kleiderschrank", 0xB98A5E,
                            new[] { "Oberteile", "Hosen", "Schuhe", "Accessoires" }, "Kleiderschrank", neu, ref dateien);
            // Datei, Name, Platz, Preis, Rang, Farbe, Text
            var tabelle = new (string datei, string name, int platz, int preis, int rang, int farbe, string text)[]
            {
                ("Regata_Verde", "Regata Verde", 0, 120, 0, 0x4F8A57, "Leichtes Tanktop für heiße Tage."),
                ("Camisa_Floral", "Camisa Floral", 0, 260, 0, 0xC98B5B, "Kurzarmhemd mit Blättermuster."),
                ("Moletom_Morro", "Moletom Morro", 0, 340, 0, 0x5A3E2B, "Kapuzenpulli, weit geschnitten."),
                ("Jaqueta_Couro", "Jaqueta de Couro", 0, 890, 3, 0x2A211B, "Lederjacke. Nur für Leute mit Namen."),
                ("Bermuda_Praia", "Bermuda Praia", 1, 140, 0, 0x6E8FA0, "Badeshorts, trocknet schnell."),
                ("Jeans_Escura", "Jeans Escura", 1, 280, 0, 0x2F3B4C, "Dunkle Jeans, gerader Schnitt."),
                ("Calca_Cargo", "Calça Cargo", 1, 320, 0, 0x5C6B3E, "Viele Taschen, robuster Stoff."),
                ("Calca_Social", "Calça Social", 1, 520, 2, 0x3A3A3A, "Stoffhose für den Abend."),
                ("Chinelo", "Chinelo", 2, 60, 0, 0x3E6B48, "Flip-Flops. Der Klassiker."),
                ("Tenis_Branco", "Tênis Branco", 2, 390, 0, 0xE8E2D4, "Weiße Sneaker."),
                ("Tenis_Corrida", "Tênis Corrida", 2, 450, 0, 0xC8553D, "Laufschuhe mit guter Sohle."),
                ("Bota_Couro", "Bota de Couro", 2, 640, 2, 0x6B4A33, "Lederstiefel."),
                ("Bone_Verde", "Boné Verde", 3, 90, 0, 0x2E5E3E, "Kappe in Waldgrün."),
                ("Oculos_Escuros", "Óculos Escuros", 3, 210, 0, 0x1C1C1C, "Sonnenbrille."),
                ("Corrente_Dourada", "Corrente Dourada", 3, 1200, 3, 0xC9A86E, "Goldkette. Fällt auf."),
                ("Relogio", "Relógio Prata", 3, 1800, 4, 0x9AA3A8, "Silberne Uhr."),
            };
            foreach (var t in tabelle)
                Artikel<RioKleidungArtikel>(k, "Kleidung", t.datei, neu, ref dateien, a =>
                {
                    a.anzeigeName = t.name;
                    a.kategorie = t.platz;
                    a.preis = t.preis;
                    a.rangNoetig = t.rang;
                    a.farbe = RioHandyFarben.Hex(t.farbe);
                    a.beschreibung = t.text;
                });
            return Prefab<RioAppKleidung>("App_Kleidung", k, ref dateien);
        }

        // ------------------------------------------------ Imóveis

        static RioVollbildApp Imoveis(bool neu, ref int dateien)
        {
            var k = Katalog("Imoveis", "Imóveis", "Häuser kaufen und verkaufen · Verkauf zu 70 %", 0x6DB35F,
                            new[] { "Apartamentos", "Casas", "Luxo" }, "Meine Häuser", neu, ref dateien);
            // Datei, Name, Viertel (RioDistricts), Reiter, Preis, Rang, Safehouse/Garage/Speicher, Versatz, Farbe, Text
            var tabelle = new (string datei, string name, string viertel, int reiter, int preis, int rang, bool s, bool g, bool sp,
                               Vector2 versatz, int farbe, string text)[]
            {
                ("Kitnet_Centro", "Kitnet Centro", "Centro", 0, 15000, 0, true, false, false, new Vector2(-30, 20), 0x8A6242,
                 "Ein Zimmer, Kochnische, Blick auf die Hinterhöfe. Billig und unauffällig."),
                ("Apartamento_Tijuca", "Apartamento Tijuca", "Tijuca", 0, 42000, 0, true, false, true, new Vector2(25, -15), 0x5E9C62,
                 "Zwei Zimmer im dritten Stock, Abstellraum im Keller."),
                ("Apartamento_Copacabana", "Apartamento Copacabana", "Copacabana", 0, 95000, 2, true, true, false, new Vector2(10, 25),
                 0x6E8FA0, "Strandnah, mit Tiefgarage. Laut, aber mitten im Leben."),
                ("Casa_Zona_Norte", "Casa Zona Norte", "Zona Norte", 1, 38000, 0, true, true, true, new Vector2(-20, -25), 0xC98B5B,
                 "Kleines Haus mit Hof und Garage. Viel Platz für wenig Geld."),
                ("Sobrado_Botafogo", "Sobrado Botafogo", "Botafogo", 1, 120000, 2, true, true, false, new Vector2(30, 10), 0xB4543A,
                 "Zweistöckiges Reihenhaus in einer ruhigen Seitenstraße."),
                ("Casa_Icarai", "Casa Icaraí", "Icarai", 1, 85000, 2, false, true, true, new Vector2(-15, 30), 0x3E6B48,
                 "Haus auf der Niterói-Seite, mit Werkstatt und Lager."),
                ("Cobertura_Ipanema", "Cobertura Ipanema", "Ipanema", 2, 450000, 3, true, true, true, new Vector2(0, -20), 0xD8C3A0,
                 "Penthouse mit Dachterrasse über dem Strand."),
                ("Villa_Lagoa", "Villa Lagoa", "Lagoa", 2, 780000, 4, true, true, true, new Vector2(20, 0), 0x2E5E3E,
                 "Villa am See, Mauer rundherum, eigene Einfahrt."),
            };
            foreach (var t in tabelle)
                Artikel<RioImmobilie>(k, "Imoveis", t.datei, neu, ref dateien, a =>
                {
                    a.anzeigeName = t.name;
                    a.viertel = Anzeige(t.viertel);
                    a.kategorie = t.reiter;
                    a.preis = t.preis;
                    a.rangNoetig = t.rang;
                    a.safehouse = t.s;
                    a.garage = t.g;
                    a.speicher = t.sp;
                    a.farbe = RioHandyFarben.Hex(t.farbe);
                    a.beschreibung = t.text;
                    a.ort = Ort(t.viertel, t.versatz);
                });
            return Prefab<RioAppImoveis>("App_Imoveis", k, ref dateien);
        }

        // ------------------------------------------------ Escort-Service

        static RioVollbildApp Escort(bool neu, ref int dateien)
        {
            var k = Katalog("Escort", "Escort-Service", "Begleitservice · diskret, Zahlung über Banco", 0xC2876F,
                            new string[0], "", neu, ref dateien);
            // Neutrale Profile: Begleitung fuer den Abend (Essen, Musik, Gespraeche), nichts Explizites
            var tabelle = new (string datei, string name, string viertel, int preis, int rang, int farbe, Vector2 versatz, string text)[]
            {
                ("Isabela", "Isabela", "Copacabana", 800, 0, 0xC98B5B, new Vector2(-25, -10),
                 "Kennt jede Strandbar an der Orla. Gute Laune, gute Geschichten."),
                ("Rafael", "Rafael", "Centro", 700, 0, 0x5E9C62, new Vector2(20, -20),
                 "Samba in der Lapa, danach noch ein Pastel. Weiß, wo was los ist."),
                ("Camila", "Camila", "Botafogo", 950, 0, 0xB4543A, new Vector2(-10, 20),
                 "Dinner mit Aussicht auf den Zuckerhut. Spricht vier Sprachen."),
                ("Bianca", "Bianca", "Ipanema", 1200, 2, 0x6E8FA0, new Vector2(15, 15),
                 "Kunstgalerien am Tag, Livemusik am Abend."),
                ("Thiago", "Thiago", "Zona Oeste", 1500, 3, 0x8A6242, new Vector2(0, 30),
                 "Bootsausflug und Sonnenuntergang. Nur auf Empfehlung."),
                ("Valentina", "Valentina", "Lagoa", 2500, 4, 0x2E5E3E, new Vector2(-30, 0),
                 "Gala, Oper, Empfang - die perfekte Begleitung für große Abende."),
            };
            foreach (var t in tabelle)
                Artikel<RioEscortProfil>(k, "Escort", t.datei, neu, ref dateien, a =>
                {
                    a.anzeigeName = t.name;
                    a.viertel = Anzeige(t.viertel);
                    a.kategorie = 0;
                    a.preis = t.preis;
                    a.rangNoetig = t.rang;
                    a.farbe = RioHandyFarben.Hex(t.farbe);
                    a.beschreibung = t.text;
                    a.treffpunkt = Ort(t.viertel, t.versatz);
                    a.minuten = 120;
                });
            return Prefab<RioAppEscort>("App_Escort", k, ref dateien);
        }

        // ------------------------------------------------ Armas

        static RioVollbildApp Armas(bool neu, ref int dateien)
        {
            var k = Katalog("Armas", "Armas", "", 0xA3A04A,
                            new[] { "Pistolen", "SMGs", "Gewehre", "Munition", "Westen" }, "", neu, ref dateien);
            // Waffen: Datei der Waffendaten, Reiter, Preis, Rang (0 Olheiro ... 5 Dono; Start ist 2 Soldado), Reserve dazu
            var waffen = new (string datei, int reiter, int preis, int rang, int reserve, int farbe, string text)[]
            {
                ("Pistole", 0, 1500, 0, 36, 0x5A3E2B, "Zuverlässige Neunmillimeter."),
                ("SchwerePistole", 0, 3200, 2, 28, 0x3A2A20, "Großes Kaliber, wenig Schuss."),
                ("Maschinenpistole", 1, 6500, 2, 90, 0x2E5E3E, "Kompakt, schnell, laut."),
                ("PumpSchrotflinte", 2, 8000, 2, 16, 0x6B4A33, "Für kurze Distanzen."),
                ("Sturmgewehr", 2, 15000, 3, 90, 0x3E6B48, "Vollautomatisch, präzise."),
                ("Scharfschuetzengewehr", 2, 22000, 4, 10, 0x2A211B, "Mit Zielfernrohr."),
                ("Maschinengewehr", 2, 35000, 5, 150, 0x1F3A2B, "Nur für den Chef."),
            };
            foreach (var t in waffen)
            {
                var daten = AssetDatabase.LoadAssetAtPath<RioWaffenDaten>(WaffenDaten + "/" + t.datei + ".asset");
                if (daten == null)
                {
                    Debug.LogWarning("[Rio] Armas: Waffendatei fehlt: " + t.datei);
                    continue;
                }
                Artikel<RioWaffenArtikel>(k, "Armas", t.datei, neu, ref dateien, a =>
                {
                    a.anzeigeName = daten.anzeigeName;
                    a.art = RioWaffenArtikelArt.Waffe;
                    a.waffe = daten;
                    a.menge = t.reserve;
                    a.klasse = daten.klasse;
                    a.kategorie = t.reiter;
                    a.preis = t.preis;
                    a.rangNoetig = t.rang;
                    a.farbe = RioHandyFarben.Hex(t.farbe);
                    a.beschreibung = t.text;
                });
            }
            var munition = new (string datei, string name, RioWaffenKlasse klasse, int menge, int preis, int rang)[]
            {
                ("Munition_Pistole", "Pistolenmunition", RioWaffenKlasse.Pistole, 36, 150, 0),
                ("Munition_SMG", "SMG-Munition", RioWaffenKlasse.SMG, 90, 300, 0),
                ("Munition_Schrot", "Schrotpatronen", RioWaffenKlasse.Schrotflinte, 16, 250, 0),
                ("Munition_Gewehr", "Gewehrmunition", RioWaffenKlasse.Gewehr, 60, 450, 3),
                ("Munition_Scharf", "Scharfschützenmunition", RioWaffenKlasse.Scharfschuetze, 10, 500, 4),
            };
            foreach (var t in munition)
                Artikel<RioWaffenArtikel>(k, "Armas", t.datei, neu, ref dateien, a =>
                {
                    a.anzeigeName = t.name;
                    a.art = RioWaffenArtikelArt.Munition;
                    a.waffe = null;
                    a.klasse = t.klasse;
                    a.menge = t.menge;
                    a.kategorie = 3;
                    a.preis = t.preis;
                    a.rangNoetig = t.rang;
                    a.farbe = RioHandyFarben.Hex(0x8A6242);
                    a.beschreibung = "";
                });
            var westen = new (string datei, string name, float ruestung, int preis, int rang, int farbe, string text)[]
            {
                ("Weste_Leicht", "Leichte Weste", 50f, 900, 0, 0x5C6B3E, "Hält Pistolenkugeln auf. Meistens."),
                ("Weste_Schwer", "Schwere Weste", 100f, 2000, 3, 0x2F3B2A, "Volle Rüstung, schwer, aber sicher."),
            };
            foreach (var t in westen)
                Artikel<RioWaffenArtikel>(k, "Armas", t.datei, neu, ref dateien, a =>
                {
                    a.anzeigeName = t.name;
                    a.art = RioWaffenArtikelArt.Weste;
                    a.waffe = null;
                    a.ruestung = t.ruestung;
                    a.kategorie = 4;
                    a.preis = t.preis;
                    a.rangNoetig = t.rang;
                    a.farbe = RioHandyFarben.Hex(t.farbe);
                    a.beschreibung = t.text;
                });
            return Prefab<RioAppArmas>("App_Armas", k, ref dateien);
        }

        // ------------------------------------------------ Hilfen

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
            if (!gefunden) Debug.LogWarning("[Rio] Shop-Apps: Viertel unbekannt: " + viertel);
            var p = new Vector3(mitte.x + versatz.x, 0f, mitte.y + versatz.y);
            if (Physics.Raycast(new Vector3(p.x, 3000f, p.z), Vector3.down, out var hit, 6000f, ~0, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y;
            return p;
        }

        /// <summary>Anzeigename eines Viertels (mit Akzenten).</summary>
        static string Anzeige(string viertel)
        {
            switch (viertel)
            {
                case "Icarai": return "Icaraí";
                case "Centro Niteroi": return "Centro Niterói";
                case "Niteroi Norte": return "Niterói Norte";
                default: return viertel;
            }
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
