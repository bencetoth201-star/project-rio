using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Rio.Waffenrad.Editor
{
    /// <summary>
    /// Legt die Waffen des Waffenrads als Dateien an und rechnet, was sich
    /// rechnen laesst: Griff, Muendung, Platzhalter-Bilder.
    ///
    /// Tools → Rio → Waffenrad → Waffen anlegen
    ///   Legt fehlende Waffen und den Startsatz an. Bestehende Dateien
    ///   bleiben, wie sie sind - nur Griff, Muendung und Platzhalter-Bild
    ///   werden neu gerechnet. Wer im Inspektor Munition oder Name
    ///   aendert, verliert das also nicht.
    ///
    /// Tools → Rio → Waffenrad → Griff und Bild fuer Auswahl rechnen
    ///   Fuer eigene, neue Waffen: im Projektfenster markieren, Menue
    ///   rufen.
    ///
    /// Der Griff: die Pistole der Figur ist dasselbe Modell wie
    /// Rio/Modelle/Online/waffen/pistole.glb, in Blender an die Hand
    /// gesetzt (Tools/blender/figur_waffen.py). Hier wird gemessen, wie
    /// das Modell im System des Handknochens liegt - beide Punktwolken
    /// werden aufeinandergelegt (Hauptachsen als Start, dann naechste
    /// Nachbarn). Alle Waffen aus RioOnline sind gleich aufgebaut: Lauf
    /// nach +Z, oben nach +Y, Ursprung am Abzug. Deshalb gilt dieselbe
    /// Lage fuer alle, und jede liegt so in der Hand wie die Pistole.
    /// </summary>
    public static class RioWaffenradWerkzeug
    {
        const string Wurzel = "Assets/Rio";
        const string DatenOrdner = "Assets/Rio/Daten/Waffenrad";
        const string IconOrdner = "Assets/Rio/Bilder/Waffenrad";
        const string StartPfad = "Assets/Rio/Resources/RioWaffenStart.asset";
        const string Figur = "Assets/Rio/Modelle/Figur/figur.fbx";
        const string Modelle = "Assets/Rio/Modelle/Online/waffen/";
        const string FigurPistole = "Waffe_Pistole";

        const string Haltung = "Wird mit der Pistolenhaltung in einer Hand gehalten; eigene Haltung fehlt.";

        class Vorlage
        {
            public string datei, name, modell, figurTeil, hinweis;
            public RioWaffenKlasse klasse;
            public int magazin, reserveMax, startMag, startRes;
            public float reichweite = 120f, abstand = 0.17f, streuung = 0.6f, laden = 2.1f, groesse = 1f;
            public bool auto, besitz = true, modellPlatzhalter;

            // Kampfwerte (Tools → Rio → Kampf)
            public float schaden = 25f;
            public RioFeuermodus modus = RioFeuermodus.Einzel;
            public bool wechsel;
            public int salve = 3, pellets = 1;
            public float abfallAb, abfallBis, abfallRest = 1f;
            public float huefte = 5f, zuwachs = 0.4f, zuwachsMax = 3f, laufen = 1.2f;
            public Vector2 rueck = new Vector2(0.4f, 1.6f);
            public float zoom = 0.8f, zielTempo = 0.8f;
            public bool fernrohr;
            public float nahReich = 1.4f, schlag = 0.36f, schwer, taumeln = 0.2f;
            public int combo = 3;
            public string ton, trefferTon;
            public float blitz = 0.17f;
            // Modell ausserhalb von RioOnline (Prefab-Pfad) und eigenes Modell fuers Bild
            public string modellPfad, bildPfad;

            // Haltungen, MG, Scharfschuetze, Spielgefuehl (Dezember)
            public float tempo = 1f, zweibeinRuhe = 0.35f, zweibeinGrenze = 28f;
            public bool zweibein, ballistik, huelsen = true;
            public float hitze, hitzeAbbau = 0.25f, hitzePause = 2.5f;
            public Vector2Int spur = new Vector2Int(1, 1);
            public float wackeln;
            public float[] zoomStufen;
            public float mTempo = 850f, einschiessen = 100f, kugelKamera;
            public float schuetteln = 0.12f, fovStoss = 0.5f;
            public int haptikMs = 14, haptikStaerke = 120;
        }

        const string Klaenge = "Assets/Rio/Klaenge/Kampf/";

        static readonly Vorlage[] Vorlagen =
        {
            new Vorlage { datei = "Faust", name = "Faust", klasse = RioWaffenKlasse.Nahkampf,
                schaden = 8f, schwer = 22f, combo = 3, schlag = 0.3f, taumeln = 0.35f, nahReich = 1.25f,
                ton = "Schwung", trefferTon = "Schlag", huelsen = false,
                hinweis = "Schlaege ueber Hand-IK statt eigener Animation; keine Deckung. Bild von Hand gezeichnet." },
            new Vorlage { datei = "Messer", name = "Messer", klasse = RioWaffenKlasse.Nahkampf,
                modellPfad = "Assets/Rio/Modelle/Kampf/Messer.prefab", bildPfad = "Assets/Rio/Modelle/Kampf/Messer_Bild.prefab",
                modellPlatzhalter = true,
                schaden = 34f, combo = 3, schlag = 0.34f, taumeln = 0.15f, nahReich = 1.45f,
                ton = "Messer_Schwung", trefferTon = "Messer_Treffer", huelsen = false,
                hinweis = "Modell aus Code gebaut. Hiebe und Stich ueber Hand-IK statt eigener Animation." },
            new Vorlage { datei = "Pistole", name = "Pistole", klasse = RioWaffenKlasse.Pistole,
                figurTeil = FigurPistole, modell = "pistole", magazin = 12, reserveMax = 240, startMag = 12, startRes = 48,
                schaden = 24f, huefte = 2.5f, zuwachs = 0.5f, zuwachsMax = 3f, rueck = new Vector2(0.4f, 1.8f),
                abfallAb = 30f, abfallBis = 80f, abfallRest = 0.6f, ton = "Pistole",
                schuetteln = 0.10f, fovStoss = 0.4f, haptikMs = 12, haptikStaerke = 110,
                hinweis = "Bild aus dem Modell gerechnet." },
            new Vorlage { datei = "SchwerePistole", name = "Schwere Pistole", klasse = RioWaffenKlasse.Pistole,
                modell = "pistole", groesse = 1.15f, modellPlatzhalter = true,
                magazin = 7, reserveMax = 70, startMag = 7, startRes = 21, abstand = 0.4f, streuung = 0.5f, laden = 2.3f,
                schaden = 45f, huefte = 3.5f, zuwachs = 1.2f, zuwachsMax = 4f, rueck = new Vector2(0.8f, 3.5f),
                abfallAb = 30f, abfallBis = 80f, abfallRest = 0.6f, ton = "SchwerePistole", blitz = 0.22f,
                schuetteln = 0.24f, fovStoss = 1.1f, haptikMs = 24, haptikStaerke = 210,
                hinweis = "Modell ist die Pistole, 15 % groesser." },
            new Vorlage { datei = "Maschinenpistole", name = "Maschinenpistole", klasse = RioWaffenKlasse.SMG,
                modell = "maschinenpistole", magazin = 30, reserveMax = 300, startMag = 30, startRes = 90,
                reichweite = 80f, abstand = 0.075f, streuung = 1.2f, laden = 2f, auto = true,
                schaden = 14f, modus = RioFeuermodus.Auto, huefte = 2f, zuwachs = 0.22f, zuwachsMax = 4f, laufen = 1.5f,
                rueck = new Vector2(0.5f, 0.7f), abfallAb = 15f, abfallBis = 50f, abfallRest = 0.5f,
                zoom = 0.85f, zielTempo = 0.85f, ton = "MP", blitz = 0.15f, hinweis = Haltung,
                spur = new Vector2Int(2, 3), schuetteln = 0.06f, fovStoss = 0.25f, haptikMs = 9, haptikStaerke = 90 },
            new Vorlage { datei = "Sturmgewehr", name = "Sturmgewehr", klasse = RioWaffenKlasse.Gewehr,
                modell = "sturmgewehr", magazin = 30, reserveMax = 300, startMag = 30, startRes = 90,
                reichweite = 150f, abstand = 0.085f, streuung = 0.7f, laden = 2.4f, auto = true,
                schaden = 22f, modus = RioFeuermodus.Auto, wechsel = true, huefte = 3f, zuwachs = 0.35f, zuwachsMax = 3.5f,
                rueck = new Vector2(0.4f, 1.1f), abfallAb = 40f, abfallBis = 120f, abfallRest = 0.6f,
                zoom = 0.7f, zielTempo = 0.75f, ton = "Sturmgewehr", blitz = 0.2f, hinweis = Haltung,
                spur = new Vector2Int(2, 3), schuetteln = 0.10f, fovStoss = 0.4f, haptikMs = 12, haptikStaerke = 140 },
            new Vorlage { datei = "PumpSchrotflinte", name = "Pump-Schrotflinte", klasse = RioWaffenKlasse.Schrotflinte,
                modell = "pump_shotgun", magazin = 8, reserveMax = 64, startMag = 8, startRes = 24,
                reichweite = 40f, abstand = 0.8f, streuung = 3.5f, laden = 3f,
                schaden = 11f, pellets = 8, huefte = 1.4f, zuwachs = 0f, zuwachsMax = 0f, laufen = 0.8f,
                rueck = new Vector2(1f, 5f), abfallAb = 8f, abfallBis = 25f, abfallRest = 0.15f,
                zoom = 0.85f, zielTempo = 0.8f, ton = "Schrot", blitz = 0.3f,
                schuetteln = 0.38f, fovStoss = 1.8f, haptikMs = 38, haptikStaerke = 235,
                hinweis = Haltung + " Nachladen fuellt das ganze Magazin auf einmal." },
            new Vorlage { datei = "Scharfschuetzengewehr", name = "Scharfschützengewehr", klasse = RioWaffenKlasse.Scharfschuetze,
                modell = "scharfschuetzengewehr", magazin = 5, reserveMax = 40, startMag = 5, startRes = 15,
                reichweite = 900f, abstand = 1.2f, streuung = 0.05f, laden = 3.2f,
                schaden = 95f, huefte = 60f, zuwachs = 1.5f, zuwachsMax = 2f, laufen = 3f, rueck = new Vector2(0.5f, 6f),
                zoom = 0.22f, zoomStufen = new[] { 0.09f }, fernrohr = true, zielTempo = 0.55f, ton = "Scharf", blitz = 0.25f,
                wackeln = 0.8f, ballistik = true, mTempo = 820f, einschiessen = 100f, kugelKamera = 80f,
                schuetteln = 0.30f, fovStoss = 1.2f, haptikMs = 70, haptikStaerke = 255,
                hinweis = Haltung + " Zielfernrohr als Bild-Overlay." },
            new Vorlage { datei = "Granate", name = "Granate", klasse = RioWaffenKlasse.Wurfwaffe, besitz = false,
                magazin = 1, reserveMax = 10,
                hinweis = "Kein Modell, kein Wurf. Bild von Hand gezeichnet. Nicht im Startsatz, das Feld bleibt grau." },
            new Vorlage { datei = "Maschinengewehr", name = "Maschinengewehr", klasse = RioWaffenKlasse.Schwer,
                modell = "maschinengewehr", magazin = 100, reserveMax = 500, startMag = 100, startRes = 200,
                reichweite = 160f, abstand = 0.075f, streuung = 1.5f, laden = 5.5f, auto = true,
                schaden = 18f, modus = RioFeuermodus.Auto, huefte = 2.2f, zuwachs = 0.18f, zuwachsMax = 5f, laufen = 2.5f,
                rueck = new Vector2(0.8f, 1.2f), abfallAb = 50f, abfallBis = 140f, abfallRest = 0.6f,
                zoom = 0.8f, zielTempo = 0.6f, ton = "MG", blitz = 0.22f,
                tempo = 0.72f, zweibein = true, zweibeinRuhe = 0.3f, zweibeinGrenze = 28f,
                hitze = 0.0125f, hitzeAbbau = 0.22f, hitzePause = 2.5f, spur = new Vector2Int(3, 5),
                schuetteln = 0.09f, fovStoss = 0.3f, haptikMs = 10, haptikStaerke = 170,
                hinweis = Haltung + " Zweibein aus Code am Modell." },
            new Vorlage { datei = "Raketenwerfer", name = "Raketenwerfer", klasse = RioWaffenKlasse.Spezial,
                modell = "raketenwerfer", magazin = 1, reserveMax = 10, startMag = 1, startRes = 4,
                reichweite = 200f, abstand = 1.5f, streuung = 0.3f, laden = 3.5f,
                schaden = 150f, huefte = 3f, zuwachs = 0f, zuwachsMax = 0f, rueck = new Vector2(1f, 8f),
                zoom = 0.75f, zielTempo = 0.6f, ton = "Rakete", blitz = 0.4f, huelsen = false,
                schuetteln = 0.55f, fovStoss = 2.5f, haptikMs = 60, haptikStaerke = 255,
                hinweis = Haltung + " Schiesst einen Strahl statt einer Rakete, keine Explosion." },
        };

        // ------------------------------------------------ Menue

        [MenuItem("Tools/Rio/Waffenrad/Waffen anlegen")]
        public static void WaffenAnlegen()
        {
            Ordner(Wurzel); Ordner(DatenOrdner); Ordner(IconOrdner); Ordner("Assets/Rio/Resources");

            if (!GriffMessen(out Vector3 griffPos, out Quaternion griffDreh, out string bericht))
            {
                Debug.LogError("[Rio] Waffenrad: Griff nicht messbar. " + bericht);
                return;
            }
            Debug.Log("[Rio] Waffenrad: " + bericht);

            var alle = new Dictionary<string, RioWaffenDaten>();
            foreach (var v in Vorlagen)
            {
                string pfad = DatenOrdner + "/" + v.datei + ".asset";
                var d = AssetDatabase.LoadAssetAtPath<RioWaffenDaten>(pfad);
                bool neu = d == null;
                if (neu)
                {
                    d = ScriptableObject.CreateInstance<RioWaffenDaten>();
                    d.anzeigeName = v.name;
                    d.klasse = v.klasse;
                    d.figurTeil = v.figurTeil;
                    d.magazin = v.magazin;
                    d.reserveMax = v.reserveMax;
                    d.reichweite = v.reichweite;
                    d.schussabstand = v.abstand;
                    d.streuung = v.streuung;
                    d.nachladedauer = v.laden;
                    d.automatisch = v.auto;
                    d.griffGroesse = v.groesse;
                    d.modellIstPlatzhalter = v.modellPlatzhalter;
                    d.platzhalter = v.hinweis;
                    if (v.modellPfad != null)
                        d.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(v.modellPfad);
                    else if (v.modell != null && string.IsNullOrEmpty(v.figurTeil))
                        d.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Modelle + v.modell + ".glb");
                    KampfwerteSetzen(d, v);
                    AssetDatabase.CreateAsset(d, pfad);
                }

                // Gerechnetes immer neu
                if (d.prefab != null)
                {
                    d.griffPosition = griffPos;
                    d.griffDrehung = griffDreh.eulerAngles;
                    d.muendung = MuendungMessen(d.prefab);
                }
                if (d.icon == null || d.iconIstPlatzhalter)
                {
                    GameObject bildModell = v.bildPfad != null ? AssetDatabase.LoadAssetAtPath<GameObject>(v.bildPfad)
                        : d.prefab != null ? d.prefab
                        : v.modell != null ? AssetDatabase.LoadAssetAtPath<GameObject>(Modelle + v.modell + ".glb") : null;
                    d.icon = IconSchreiben(v.datei, bildModell, v.klasse);
                    d.iconIstPlatzhalter = true;
                }
                EditorUtility.SetDirty(d);
                alle[v.datei] = d;
            }

            var satz = AssetDatabase.LoadAssetAtPath<RioWaffenSatz>(StartPfad);
            if (satz == null)
            {
                satz = ScriptableObject.CreateInstance<RioWaffenSatz>();
                satz.faust = alle["Faust"];
                foreach (var v in Vorlagen)
                {
                    if (v.datei == "Faust") continue;
                    if (!v.besitz) { satz.nochNichtImBesitz.Add(alle[v.datei]); continue; }
                    satz.waffen.Add(new RioWaffenSatz.Posten { waffe = alle[v.datei], magazin = v.startMag, reserve = v.startRes });
                }
                AssetDatabase.CreateAsset(satz, StartPfad);
            }
            else
            {
                // Neue Waffen kommen in einen bestehenden Startsatz dazu
                foreach (var v in Vorlagen)
                {
                    if (v.datei == "Faust") continue;
                    var d = alle[v.datei];
                    bool drin = satz.nochNichtImBesitz.Contains(d) || satz.waffen.Exists(p => p.waffe == d);
                    if (drin) continue;
                    if (!v.besitz) satz.nochNichtImBesitz.Add(d);
                    else satz.waffen.Add(new RioWaffenSatz.Posten { waffe = d, magazin = v.startMag, reserve = v.startRes });
                    Debug.Log("[Rio] Waffenrad: " + v.name + " in den Startsatz aufgenommen.");
                }
                EditorUtility.SetDirty(satz);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Rio] Waffenrad: {alle.Count} Waffen in {DatenOrdner}, Startsatz in {StartPfad}.");
        }

        /// <summary>
        /// Schreibt die Kampfwerte aus den Vorlagen in alle Waffen-Dateien
        /// (Schaden, Feuermodus, Streuung, Rueckstoss, Zoom, Toene ...).
        /// Ueberschreibt, was im Inspektor daran geaendert wurde.
        /// </summary>
        [MenuItem("Tools/Rio/Kampf/Kampfwerte aus Vorlagen setzen")]
        public static void KampfwerteAlleSetzen()
        {
            int n = 0;
            foreach (var v in Vorlagen)
            {
                var d = AssetDatabase.LoadAssetAtPath<RioWaffenDaten>(DatenOrdner + "/" + v.datei + ".asset");
                if (d == null) continue;
                KampfwerteSetzen(d, v);
                EditorUtility.SetDirty(d);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Rio] Kampf: Werte fuer {n} Waffen gesetzt.");
        }

        static void KampfwerteSetzen(RioWaffenDaten d, Vorlage v)
        {
            d.schaden = v.schaden;
            d.feuermodus = v.modus;
            d.modusWechsel = v.wechsel;
            d.automatisch = false;
            d.salve = v.salve;
            d.pellets = v.pellets;
            d.abfallAb = v.abfallAb;
            d.abfallBis = v.abfallBis;
            d.abfallRest = v.abfallRest;
            d.streuungHuefte = v.huefte;
            d.streuungZuwachs = v.zuwachs;
            d.streuungMax = v.zuwachsMax;
            d.streuungLaufen = v.laufen;
            d.rueckstoss = v.rueck;
            d.zoom = v.zoom;
            d.zielTempo = v.zielTempo;
            d.zielfernrohr = v.fernrohr;
            d.nahReichweite = v.nahReich;
            d.combo = v.combo;
            d.schlagdauer = v.schlag;
            d.schwererSchaden = v.schwer;
            d.taumeln = v.taumeln;
            d.blitzGroesse = v.blitz;
            d.lautstaerke = 0.8f;
            d.ton = v.ton != null ? AssetDatabase.LoadAssetAtPath<AudioClip>(Klaenge + v.ton + ".wav") : null;
            d.trefferTon = v.trefferTon != null ? AssetDatabase.LoadAssetAtPath<AudioClip>(Klaenge + v.trefferTon + ".wav") : null;
            if (v.modellPfad != null && d.prefab == null)
                d.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(v.modellPfad);
            d.modellIstPlatzhalter = v.modellPlatzhalter;
            d.platzhalter = v.hinweis;

            // Klasse aus der Vorlage: das MG ist im Dezember von Spezial nach
            // Schwer gewandert, und die Datei soll das mitbekommen.
            d.klasse = v.klasse;
            d.reichweite = v.reichweite;
            d.schussabstand = v.abstand;
            d.streuung = v.streuung;
            d.nachladedauer = v.laden;
            d.tempoFaktor = v.tempo;
            d.zweibein = v.zweibein;
            d.zweibeinRuhe = v.zweibeinRuhe;
            d.zweibeinGrenze = v.zweibeinGrenze;
            d.hitzeJeSchuss = v.hitze;
            d.hitzeAbbau = v.hitzeAbbau;
            d.ueberhitztPause = v.hitzePause;
            d.leuchtspurAlle = v.spur;
            d.wackeln = v.wackeln;
            d.zoomStufen = v.zoomStufen;
            d.ballistik = v.ballistik;
            d.muendungsTempo = v.mTempo;
            d.einschiessen = v.einschiessen;
            d.kugelKameraAb = v.kugelKamera;
            d.schuetteln = v.schuetteln;
            d.fovStoss = v.fovStoss;
            d.haptikMs = v.haptikMs;
            d.haptikStaerke = v.haptikStaerke;
            d.huelsen = v.huelsen;
            ZielhilfeSetzen(d);
        }

        /// <summary>
        /// Zielhilfe je Klasse: Pistole und MP am staerksten, Gewehr und MG
        /// mittel, Schrot leicht, Scharfschuetze nur eine schwache Bremse im
        /// Zielfernrohr, Nahkampf richtet beim Schlag auf Gegner in 2 m aus.
        /// Die Zahlen gelten fuer die Stufe Normal mit Touch; Leicht und das
        /// Gamepad nehmen davon einen Anteil (RioZielhilfe).
        /// </summary>
        static void ZielhilfeSetzen(RioWaffenDaten d)
        {
            switch (d.klasse)
            {
                //                                  Kegel  Bremse Zug   Einrasten Weite  nur Anschlag
                case RioWaffenKlasse.Pistole:        Z(d, 6f,   0.45f, 0.42f, true,  50f,  false); break;
                case RioWaffenKlasse.SMG:            Z(d, 6f,   0.45f, 0.42f, true,  45f,  false); break;
                case RioWaffenKlasse.Gewehr:         Z(d, 4.5f, 0.35f, 0.30f, true,  90f,  false); break;
                case RioWaffenKlasse.Schwer:         Z(d, 4.5f, 0.32f, 0.28f, true,  90f,  false); break;
                case RioWaffenKlasse.Schrotflinte:   Z(d, 5f,   0.22f, 0.15f, false, 25f,  false); break;
                case RioWaffenKlasse.Scharfschuetze: Z(d, 2.5f, 0.20f, 0f,    false, 500f, true);  break;
                case RioWaffenKlasse.Spezial:        Z(d, 3f,   0.15f, 0f,    false, 150f, false); break;
                case RioWaffenKlasse.Nahkampf:       Z(d, 70f,  0f,    0f,    false, 2f,   false); break;
                default:                             Z(d, 0f,   0f,    0f,    false, 0f,   false); break;
            }
        }

        static void Z(RioWaffenDaten d, float kegel, float bremse, float zug, bool einrasten, float weite, bool nurAnschlag)
        {
            d.zielhilfeKegel = kegel;
            d.zielhilfeBremse = bremse;
            d.zielhilfeZug = zug;
            d.zielhilfeEinrasten = einrasten;
            d.zielhilfeReichweite = weite;
            d.zielhilfeNurImAnschlag = nurAnschlag;
        }

        [MenuItem("Tools/Rio/Waffenrad/Griff und Bild fuer Auswahl rechnen")]
        public static void AuswahlRechnen()
        {
            if (!GriffMessen(out Vector3 griffPos, out Quaternion griffDreh, out string bericht))
            {
                Debug.LogError("[Rio] Waffenrad: Griff nicht messbar. " + bericht);
                return;
            }
            Ordner(IconOrdner);
            int n = 0;
            foreach (var o in Selection.objects)
            {
                if (!(o is RioWaffenDaten d)) continue;
                if (d.prefab != null)
                {
                    d.griffPosition = griffPos;
                    d.griffDrehung = griffDreh.eulerAngles;
                    d.muendung = MuendungMessen(d.prefab);
                }
                if (d.icon == null || d.iconIstPlatzhalter)
                {
                    d.icon = IconSchreiben(d.name, d.prefab, d.klasse);
                    d.iconIstPlatzhalter = true;
                }
                EditorUtility.SetDirty(d);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Rio] Waffenrad: {n} Waffen gerechnet.");
        }

        [MenuItem("Tools/Rio/Waffenrad/Platzhalter auflisten")]
        public static void PlatzhalterAuflisten()
        {
            var sb = new System.Text.StringBuilder("[Rio] Waffenrad - Platzhalter:\n");
            foreach (var guid in AssetDatabase.FindAssets("t:RioWaffenDaten"))
            {
                var d = AssetDatabase.LoadAssetAtPath<RioWaffenDaten>(AssetDatabase.GUIDToAssetPath(guid));
                if (d == null) continue;
                sb.Append($"• {d.anzeigeName} ({RioWaffenKlassen.Name(d.klasse)}):");
                if (d.iconIstPlatzhalter) sb.Append(" Bild ist Platzhalter.");
                if (d.modellIstPlatzhalter) sb.Append(" Modell ist Platzhalter.");
                if (!string.IsNullOrEmpty(d.platzhalter)) sb.Append(" " + d.platzhalter);
                sb.Append('\n');
            }
            Debug.Log(sb.ToString());
        }

        // ------------------------------------------------ Griff

        /// <summary>
        /// Wie pistole.glb im System des rechten Handknochens liegt.
        /// </summary>
        public static bool GriffMessen(out Vector3 pos, out Quaternion dreh, out string bericht)
        {
            pos = Vector3.zero;
            dreh = Quaternion.identity;

            var figur = AssetDatabase.LoadAssetAtPath<GameObject>(Figur);
            var glb = AssetDatabase.LoadAssetAtPath<GameObject>(Modelle + "pistole.glb");
            if (figur == null || glb == null) { bericht = "Figur oder pistole.glb fehlt."; return false; }

            var hand = new List<Vector3>();
            foreach (var smr in figur.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.name.StartsWith(FigurPistole)) continue;
                var m = smr.sharedMesh;
                if (m == null || m.boneWeights.Length == 0) continue;
                int k = m.boneWeights[0].boneIndex0;
                if (smr.bones[k].name != "RightHand") { bericht = "Pistole haengt nicht an RightHand."; return false; }
                var hin = m.bindposes[k];
                foreach (var v in m.vertices) hand.Add(hin.MultiplyPoint3x4(v));
            }
            var modell = Punkte(glb);
            hand = Einmalig(hand);
            modell = Einmalig(modell);
            if (hand.Count < 10 || modell.Count < 10) { bericht = "Zu wenige Punkte."; return false; }

            // Hauptachsen beider Wolken. Dieselbe Form, also dieselben
            // Achsen bis auf die Vorzeichen: vier Moeglichkeiten probieren.
            Achsen(modell, out Vector3 cm, out Vector3[] am);
            Achsen(hand, out Vector3 ch, out Vector3[] ah);

            double besterFehler = double.MaxValue;
            for (int s = 0; s < 4; s++)
            {
                float s0 = (s & 1) == 0 ? 1 : -1, s1 = (s & 2) == 0 ? 1 : -1;
                var x = ah[0] * s0;
                var y = ah[1] * s1;
                // Je ein Achsenkreuz als Drehung: X = erste, Y = zweite
                // Hauptachse, Z senkrecht dazu. q bringt das eine aufs andere.
                var von = Quaternion.LookRotation(Vector3.Cross(am[0], am[1]), am[1]);
                var nach = Quaternion.LookRotation(Vector3.Cross(x, y), y);
                Quaternion q = nach * Quaternion.Inverse(von);
                Vector3 t = ch - q * cm;
                double f = Icp(modell, hand, ref q, ref t, 40);
                if (f < besterFehler) { besterFehler = f; dreh = q; pos = t; }
            }

            bericht = $"Griff gemessen: {modell.Count} Punkte, Restfehler {besterFehler * 1000:F2} mm, "
                    + $"Lage {pos.ToString("F4")}, Drehung {dreh.eulerAngles.ToString("F1")}";
            return besterFehler < 0.002;
        }

        static List<Vector3> Punkte(GameObject wurzel)
        {
            var l = new List<Vector3>();
            foreach (var mf in wurzel.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mat = wurzel.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices) l.Add(mat.MultiplyPoint3x4(v));
            }
            return l;
        }

        static List<Vector3> Einmalig(List<Vector3> l)
        {
            var h = new Dictionary<Vector3Int, Vector3>();
            foreach (var p in l) h[Vector3Int.RoundToInt(p * 10000f)] = p;
            return new List<Vector3>(h.Values);
        }

        static void Achsen(List<Vector3> p, out Vector3 mitte, out Vector3[] achsen)
        {
            mitte = Vector3.zero;
            foreach (var v in p) mitte += v;
            mitte /= p.Count;
            var c = new double[3, 3];
            foreach (var v in p)
            {
                var d = v - mitte;
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                        c[i, j] += d[i] * d[j];
            }
            Jacobi(c, 3, out double[] w, out double[,] e);
            // nach Groesse sortieren, groesste zuerst
            var idx = new[] { 0, 1, 2 };
            Array.Sort(idx, (a, b) => w[b].CompareTo(w[a]));
            achsen = new Vector3[3];
            for (int k = 0; k < 3; k++)
                achsen[k] = new Vector3((float)e[0, idx[k]], (float)e[1, idx[k]], (float)e[2, idx[k]]).normalized;
        }

        /// <summary>Naechste Nachbarn und Horns Quaternion, bis es steht. Gibt den mittleren Abstand zurueck.</summary>
        static double Icp(List<Vector3> von, List<Vector3> nach, ref Quaternion q, ref Vector3 t, int runden)
        {
            double fehler = double.MaxValue;
            var paar = new Vector3[von.Count];
            for (int r = 0; r < runden; r++)
            {
                fehler = 0;
                for (int i = 0; i < von.Count; i++)
                {
                    var p = q * von[i] + t;
                    float best = float.MaxValue;
                    Vector3 b = Vector3.zero;
                    foreach (var h in nach)
                    {
                        float d = (h - p).sqrMagnitude;
                        if (d < best) { best = d; b = h; }
                    }
                    paar[i] = b;
                    fehler += Math.Sqrt(best);
                }
                fehler /= von.Count;
                if (fehler < 1e-6) break;

                Vector3 ca = Vector3.zero, cb = Vector3.zero;
                for (int i = 0; i < von.Count; i++) { ca += von[i]; cb += paar[i]; }
                ca /= von.Count;
                cb /= von.Count;
                var S = new double[3, 3];
                for (int i = 0; i < von.Count; i++)
                {
                    var a = von[i] - ca;
                    var b = paar[i] - cb;
                    for (int x = 0; x < 3; x++)
                        for (int y = 0; y < 3; y++)
                            S[x, y] += a[x] * b[y];
                }
                q = Horn(S);
                t = cb - q * ca;
            }
            return fehler;
        }

        static Quaternion Horn(double[,] S)
        {
            double xx = S[0, 0], xy = S[0, 1], xz = S[0, 2];
            double yx = S[1, 0], yy = S[1, 1], yz = S[1, 2];
            double zx = S[2, 0], zy = S[2, 1], zz = S[2, 2];
            var N = new double[4, 4]
            {
                { xx + yy + zz, yz - zy, zx - xz, xy - yx },
                { yz - zy, xx - yy - zz, xy + yx, zx + xz },
                { zx - xz, xy + yx, -xx + yy - zz, yz + zy },
                { xy - yx, zx + xz, yz + zy, -xx - yy + zz },
            };
            Jacobi(N, 4, out double[] w, out double[,] e);
            int g = 0;
            for (int i = 1; i < 4; i++) if (w[i] > w[g]) g = i;
            var q = new Quaternion((float)e[1, g], (float)e[2, g], (float)e[3, g], (float)e[0, g]);
            return Quaternion.Normalize(q);
        }

        static void Jacobi(double[,] a0, int n, out double[] w, out double[,] v)
        {
            var a = (double[,])a0.Clone();
            v = new double[n, n];
            for (int i = 0; i < n; i++) v[i, i] = 1;
            for (int runde = 0; runde < 60; runde++)
            {
                double aus = 0;
                for (int p = 0; p < n; p++)
                    for (int q = p + 1; q < n; q++) aus += a[p, q] * a[p, q];
                if (aus < 1e-24) break;
                for (int p = 0; p < n; p++)
                    for (int q = p + 1; q < n; q++)
                    {
                        if (Math.Abs(a[p, q]) < 1e-30) continue;
                        double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                        double t = (theta >= 0 ? 1 : -1) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                        double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                        for (int k = 0; k < n; k++)
                        {
                            double akp = a[k, p], akq = a[k, q];
                            a[k, p] = c * akp - s * akq;
                            a[k, q] = s * akp + c * akq;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            double apk = a[p, k], aqk = a[q, k];
                            a[p, k] = c * apk - s * aqk;
                            a[q, k] = s * apk + c * aqk;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            double vkp = v[k, p], vkq = v[k, q];
                            v[k, p] = c * vkp - s * vkq;
                            v[k, q] = s * vkp + c * vkq;
                        }
                    }
            }
            w = new double[n];
            for (int i = 0; i < n; i++) w[i] = a[i, i];
        }

        /// <summary>Der vorderste Punkt des Laufs, im System des Modells.</summary>
        public static Vector3 MuendungMessen(GameObject modell)
        {
            var p = Punkte(modell);
            if (p.Count == 0) return Vector3.zero;
            float vorn = float.MinValue;
            foreach (var v in p) vorn = Mathf.Max(vorn, v.z);
            Vector3 summe = Vector3.zero;
            int n = 0;
            foreach (var v in p)
                if (v.z > vorn - 0.01f) { summe += v; n++; }
            var m = summe / n;
            return new Vector3(m.x, m.y, vorn);
        }

        // ------------------------------------------------ Bilder

        const int IconB = 256, IconH = 128;

        /// <summary>
        /// Platzhalter-Bild: der Umriss des Modells, weiss auf durchsichtig,
        /// von rechts gesehen, Lauf nach rechts. Ohne Modell eine einfache
        /// gezeichnete Form.
        /// </summary>
        internal static Sprite IconSchreiben(string datei, GameObject modell, RioWaffenKlasse klasse)
        {
            var px = modell != null ? Umriss(modell) : Gezeichnet(klasse);
            var tex = new Texture2D(IconB, IconH, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            string pfad = IconOrdner + "/" + datei + ".png";
            File.WriteAllBytes(pfad, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(pfad, ImportAssetOptions.ForceUpdate);

            var imp = (TextureImporter)AssetImporter.GetAtPath(pfad);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 256;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(pfad);
        }

        static Color32[] Umriss(GameObject modell)
        {
            var pr = new PreviewRenderUtility();
            try
            {
                var cam = pr.camera;
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 20f;
                var inst = pr.InstantiatePrefabInScene(modell);
                inst.transform.position = Vector3.zero;

                // Huelle im System des Modells
                var p = Punkte(modell);
                var b = new Bounds(p[0], Vector3.zero);
                foreach (var v in p) b.Encapsulate(v);

                // Von +X gesehen: Bild-rechts ist +Z, also der Lauf
                cam.transform.position = new Vector3(5f, b.center.y, b.center.z);
                cam.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
                float seite = (float)IconB / IconH;
                cam.orthographicSize = Mathf.Max(b.size.y * 0.5f, b.size.z * 0.5f / seite) * 1.08f;

                var schwarz = Rendern(pr, Color.black);
                var weiss = Rendern(pr, Color.white);
                UnityEngine.Object.DestroyImmediate(inst);

                var px = new Color32[IconB * IconH];
                for (int i = 0; i < px.Length; i++)
                {
                    // Vor Schwarz und vor Weiss gleich: deckend. Unterschied = durchsichtig.
                    float d = ((weiss[i].r - schwarz[i].r) + (weiss[i].g - schwarz[i].g) + (weiss[i].b - schwarz[i].b)) / 3f;
                    float a = Mathf.Clamp01(1f - d);
                    px[i] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                return px;
            }
            finally
            {
                pr.Cleanup();
            }
        }

        static Color[] Rendern(PreviewRenderUtility pr, Color grund)
        {
            pr.camera.backgroundColor = grund;
            pr.BeginStaticPreview(new Rect(0, 0, IconB, IconH));
            pr.Render(true);
            var tex = pr.EndStaticPreview();
            var px = tex.GetPixels();
            if (tex.width != IconB || tex.height != IconH)
            {
                // Vorschau kann in anderer Groesse kommen (hohe Pixeldichte): abtasten
                var neu = new Color[IconB * IconH];
                for (int y = 0; y < IconH; y++)
                    for (int x = 0; x < IconB; x++)
                        neu[y * IconB + x] = tex.GetPixelBilinear((x + 0.5f) / IconB, (y + 0.5f) / IconH);
                px = neu;
            }
            UnityEngine.Object.DestroyImmediate(tex);
            return px;
        }

        /// <summary>Einfache Formen fuer Waffen ohne Modell: Faust und Granate.</summary>
        static Color32[] Gezeichnet(RioWaffenKlasse klasse)
        {
            var px = new Color32[IconB * IconH];
            for (int y = 0; y < IconH; y++)
                for (int x = 0; x < IconB; x++)
                {
                    float u = x + 0.5f - IconB * 0.5f, v = y + 0.5f - IconH * 0.5f;
                    float d = klasse == RioWaffenKlasse.Wurfwaffe ? GranateForm(u, v) : FaustForm(u, v);
                    float a = Mathf.Clamp01(0.5f - d);
                    px[y * IconB + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            return px;
        }

        static float Kasten(float u, float v, float cx, float cy, float hb, float hh, float r)
        {
            float qx = Mathf.Abs(u - cx) - hb + r, qy = Mathf.Abs(v - cy) - hh + r;
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        static float Kreis(float u, float v, float cx, float cy, float r) =>
            new Vector2(u - cx, v - cy).magnitude - r;

        static float FaustForm(float u, float v)
        {
            // Faust von vorn: Block, vier Knoechel oben, Handgelenk unten,
            // Daumen quer davor. Fugen werden als schmale Rillen ausgespart.
            float d = Kasten(u, v, 0, -6, 36, 26, 12);
            for (int i = 0; i < 4; i++) d = Mathf.Min(d, Kreis(u, v, -27 + i * 18, 18, 10));
            d = Mathf.Min(d, Kasten(u, v, 0, -40, 22, 12, 4));

            // Fugen zwischen den Fingern, nur oberhalb des Daumens
            if (v > 2f)
                for (int i = 0; i < 3; i++)
                    d = Mathf.Max(d, 1.4f - Mathf.Abs(u - (-18 + i * 18)));

            // Daumen: Rille um seinen Umriss
            float daumen = Kasten(u, v, -4, -10, 28, 8, 8);
            d = Mathf.Max(d, 1.6f - Mathf.Abs(daumen));
            // Handgelenk vom Block absetzen
            if (Mathf.Abs(u) < 22f) d = Mathf.Max(d, 1.4f - Mathf.Abs(v + 31f));
            return d;
        }

        static float GranateForm(float u, float v)
        {
            // Koerper als Ellipse mit Rillen, Kappe, Hebel, Ring
            float ex = u / 28f, ey = (v + 12) / 36f;
            float koerper = (Mathf.Sqrt(ex * ex + ey * ey) - 1f) * 28f;
            float d = koerper;
            if (koerper < -3f)
            {
                for (int i = -1; i <= 1; i++) d = Mathf.Max(d, 1.5f - Mathf.Abs(v - (-12 + i * 14)));
                d = Mathf.Max(d, 1.5f - Mathf.Abs(u));
            }
            d = Mathf.Min(d, Kasten(u, v, 0, 28, 11, 7, 3));
            d = Mathf.Min(d, Kasten(u, v, 17, 14, 4, 20, 3));
            d = Mathf.Min(d, Mathf.Abs(Kreis(u, v, -17, 40, 8)) - 2.5f);
            return d;
        }

        // ------------------------------------------------ Hilfen

        static void Ordner(string pfad)
        {
            if (AssetDatabase.IsValidFolder(pfad)) return;
            string eltern = Path.GetDirectoryName(pfad).Replace('\\', '/');
            Ordner(eltern);
            AssetDatabase.CreateFolder(eltern, Path.GetFileName(pfad));
        }
    }
}
