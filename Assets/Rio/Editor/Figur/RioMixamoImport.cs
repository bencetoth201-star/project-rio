using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Rio.Figur.Editor
{
    /// <summary>
    /// Stellt Mixamo-Animationen beim Import richtig ein.
    ///
    /// Mixamo liefert je Datei genau eine Animation, und die heisst dort
    /// immer "mixamo.com". Ohne diese Klasse hiesse jeder Clip im Projekt
    /// gleich, und keiner wuerde sich wiederholen - die Figur ginge einen
    /// Schritt und bliebe stehen.
    ///
    /// Deshalb gilt hier: der Dateiname ist der Clipname. Wer
    /// "Gehen.fbx" ablegt, bekommt den Clip "Gehen". Damit ist egal,
    /// welche der Dutzenden Mixamo-Varianten jemand ausgesucht hat, und
    /// der Animator-Controller muss nichts davon wissen.
    ///
    /// Die Knochen von Mixamo heissen anders als unsere. Das macht
    /// nichts, solange beide Seiten Humanoid sind: Unity rechnet die
    /// Bewegung ueber die Humanoid-Zuordnung um, nicht ueber Namen.
    /// Genau darum wird hier auf Humanoid gestellt.
    ///
    /// Was einmal im Inspektor angefasst wurde, bleibt stehen -
    /// nachgestellt wird nur bei einem frischen Import. Wer eine Regel
    /// hier im Code aendert, holt die schon importierten Dateien mit
    /// "Tools / Rio / Mixamo neu einstellen" nach.
    /// </summary>
    public class RioMixamoImport : AssetPostprocessor
    {
        public const string Ordner = "Assets/Rio/Animationen/Figur/Mixamo/";

        /// <summary>
        /// Mixamos eigenes Skelett in T-Haltung, als Bezug fuer alle
        /// anderen Dateien.
        ///
        /// Warum das noetig ist: eine Mixamo-Datei ohne Haut hat keine
        /// Bindelage. Als Ruhelage steht in ihr das erste Bild der
        /// eigenen Animation - bei "Gehen" also ein Schritt mitten im
        /// Gang, bei "WaffeZielen" ein Anschlag. Unity eicht den
        /// Humanoid-Avatar auf die Ruhelage und haelt sie fuer die
        /// Nullhaltung. Jede Pose kam danach um die Differenz zur
        /// wirklichen T-Haltung verdreht heraus: die Arme spreizten weit
        /// vom Koerper ab, die Pistole zeigte quer statt nach vorne.
        /// Gemessen waren es bis zu 103 Grad Abweichung am Oberarm.
        ///
        /// Diese eine Datei ist Mixamos "Standard T-Pose". Ihr erstes
        /// Bild ist die T-Haltung, ihr Avatar stimmt also. Alle anderen
        /// Dateien uebernehmen ihn, statt sich einen eigenen zu bauen.
        /// Das darf man: das Skelett ist in allen Dateien dasselbe, die
        /// Ansatzstellen der Knochen stimmen auf den Millimeter ueberein
        /// - nur die Drehungen unterscheiden sich, und genau die sind
        /// die Animation.
        ///
        /// Sie liegt im Unterordner, damit die Suche nach Clips sie
        /// nicht aufliest: sie ist keine Animation, sie ist das Mass.
        /// </summary>
        public const string RigPfad = Ordner + "Rig/MixamoRig.fbx";

        /// <summary>
        /// Die Figur, auf der gemessen wird. Es muss dieselbe sein, die
        /// im Spiel laeuft: die Schrittlaenge haengt an der Beinlaenge,
        /// und ein Clip reist auf einer grossen Figur weiter als auf
        /// einer kleinen.
        /// </summary>
        public const string FigurPfad = "Assets/Rio/Modelle/Figur/figur.fbx";

        /// <summary>
        /// Welche Animationen im Kreis laufen.
        ///
        /// Alles, was ein Zustand ist, wiederholt sich: Stehen, Gehen,
        /// Zielen. Alles, was ein Ereignis ist, nicht: ein Sprung, ein
        /// Schuss, ein Nachladen laeuft einmal und ist vorbei.
        /// </summary>
        static readonly HashSet<string> Zyklen = new HashSet<string>
        {
            "Stehen", "Gehen", "Sprinten", "Ducken", "DuckenGehen",
            "WaffeHalten", "WaffeZielen", "WaffeGehen", "WaffeRennen",
            "WaffeRueckwaerts", "WaffeLinks", "WaffeRechts",
            "WaffeRennenGesenkt",
        };

        static bool Zustaendig(string pfad)
        {
            return pfad.Replace('\\', '/').StartsWith(Ordner)
                && pfad.ToLowerInvariant().EndsWith(".fbx");
        }

        /// <summary>
        /// Wie eine Mixamo-Datei als Modell einzustellen ist.
        /// </summary>
        static void ModellRegeln(ModelImporter imp)
        {
            imp.animationType = ModelImporterAnimationType.Human;

            string pfad = imp.assetPath.Replace(Path.DirectorySeparatorChar, '/');
            if (pfad == RigPfad)
            {
                // Das Rig selbst steht in T-Haltung und ist damit sein
                // eigener Bezug.
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            else
            {
                var rig = AssetDatabase.LoadAllAssetsAtPath(RigPfad)
                    .OfType<Avatar>().FirstOrDefault();
                if (rig != null)
                {
                    imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    imp.sourceAvatar = rig;
                }
                else
                {
                    // Nur beim allerersten Import, bevor das Rig selbst
                    // eingelesen ist. Danach holt es "Mixamo neu
                    // einstellen" nach - ohne Warnung faende man den
                    // Fehler erst wieder an verdrehten Armen im Spiel.
                    imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    Debug.LogWarning("[Rio] " + RigPfad + " fehlt noch, "
                        + pfad + " baut sich einen eigenen Avatar. "
                        + "Danach \"Tools / Rio / Mixamo neu einstellen\".");
                }
            }

            // Mixamo liefert "Without Skin", also kein Gitter und keine
            // Materialien. Trotzdem ausschalten: sonst legt Unity fuer
            // jede Datei einen leeren Materialordner an.
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importVisibility = false;
        }

        void OnPreprocessModel()
        {
            if (!Zustaendig(assetPath)) return;

            var imp = (ModelImporter)assetImporter;
            if (!imp.importSettingsMissing) return;   // schon eingestellt

            ModellRegeln(imp);
        }

        /// <summary>
        /// Wie die Clips einer Mixamo-Datei einzustellen sind.
        /// </summary>
        static void ClipRegeln(ModelImporter imp, string assetPath)
        {
            var clips = imp.defaultClipAnimations;
            if (clips.Length == 0) return;

            string name = Path.GetFileNameWithoutExtension(assetPath);
            for (int i = 0; i < clips.Length; i++)
            {
                // Mehrere Clips in einer Datei kommen bei Mixamo nicht
                // vor; falls doch, bekommen sie eine Nummer.
                clips[i].name = clips.Length == 1 ? name : name + (i + 1);
                clips[i].loopTime = Zyklen.Contains(name);

                // Die Wurzelbewegung bleibt bewusst im Clip. Abgespielt
                // wird sie nie - die Figur laeuft mit
                // applyRootMotion = false -, aber nur solange sie drin
                // steht, laesst sich aus dem Clip ablesen, wie schnell
                // die Animation reist. Siehe TempoMessen weiter unten.
                // Die Drehung bleibt in der Wurzel, sie wird nicht in
                // die Pose gebacken. Das klingt nach einer Kleinigkeit,
                // ist aber der Unterschied zwischen einer Figur, die
                // geradeaus geht, und einer, die dabei schraeg steht:
                // gebacken wandert die Blickrichtung aus der Wurzel in
                // den Koerper, und bei Gehen sind das 41 Grad. Die
                // Wurzel dreht sich dann nicht mehr - was uns nichts
                // nuetzt, weil die Figur mit applyRootMotion = false
                // laeuft und das Drehen unsere Steuerung macht.
                clips[i].lockRootRotation = false;

                clips[i].lockRootPositionXZ = false;
                clips[i].lockRootHeightY = true;
                clips[i].keepOriginalPositionY = true;
            }
            imp.clipAnimations = clips;
        }

        void OnPreprocessAnimation()
        {
            if (!Zustaendig(assetPath)) return;

            var imp = (ModelImporter)assetImporter;
            imp.animationType = ModelImporterAnimationType.Human;

            if (!imp.importSettingsMissing) return;

            ClipRegeln(imp, assetPath);
        }

        // ------------------------------------------------- Neu einstellen

        /// <summary>
        /// Wendet die Regeln auf alle Dateien im Ordner noch einmal an.
        ///
        /// Noetig, weil die Vorverarbeiter absichtlich nur bei einem
        /// frischen Import zugreifen: was im Inspektor angefasst wurde,
        /// soll stehen bleiben. Aendert sich aber eine Regel hier im
        /// Code - eine Animation kommt in die Zyklen, der Messbezug der
        /// Wurzel wird anders -, dann merken die schon importierten
        /// Dateien davon nichts. Ein neuer Import hilft nicht: die
        /// Einstellungen fehlen ja nicht, sie sind nur alt.
        ///
        /// Dieser Punkt schreibt sie neu. Er ueberschreibt damit auch
        /// Hand-Einstellungen im Inspektor - das ist der Preis, und
        /// deshalb passiert es nur, wenn man es anstoesst.
        /// </summary>
        [MenuItem("Tools/Rio/Mixamo neu einstellen", priority = 43)]
        public static void NeuEinstellen()
        {
            if (!Directory.Exists(Ordner))
            {
                Debug.LogWarning("[Rio] Kein Ordner " + Ordner);
                return;
            }

            var dateien = Directory.GetFiles(Ordner, "*.fbx");
            if (dateien.Length == 0)
            {
                Debug.LogWarning("[Rio] Keine Mixamo-Dateien in " + Ordner);
                return;
            }

            // Das Rig zuerst, und ausserhalb der Sammelbearbeitung.
            // Innerhalb haelt Unity jeden Import zurueck; der Avatar des
            // Rigs waere dann noch nicht da, wenn die uebrigen Dateien
            // ihn sich holen wollen.
            var rigImp = AssetImporter.GetAtPath(RigPfad) as ModelImporter;
            if (rigImp == null)
            {
                Debug.LogError("[Rio] " + RigPfad + " fehlt. Ohne das "
                    + "Referenz-Rig stehen alle Mixamo-Posen schief.");
                return;
            }
            ModellRegeln(rigImp);
            rigImp.SaveAndReimport();

            int getan = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var d in dateien)
                {
                    string pfad = d.Replace('\\', '/');
                    var imp = AssetImporter.GetAtPath(pfad) as ModelImporter;
                    if (imp == null) continue;

                    ModellRegeln(imp);
                    ClipRegeln(imp, pfad);
                    imp.SaveAndReimport();
                    getan++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            Debug.Log("[Rio] " + getan + " Mixamo-Dateien neu eingestellt.");
        }

        // ------------------------------------------------------- Tempo

        [MenuItem("Tools/Rio/Mixamo-Tempo messen", priority = 44)]
        public static void TempoMessen()
        {
            var go = FigurLeihen();
            if (go == null) return;

            float gehen, sprinten, ducken;
            try
            {
                // Der Gehzyklus laeuft im Controller schneller ab,
                // als er aufgenommen wurde. Gemessen wird das rohe
                // Reisetempo des Clips; was die Steuerung schieben
                // muss, ist dieses Tempo mal der Rate. Ohne das
                // traegt dieser Punkt bei jedem Lauf wieder die
                // langsame Zahl ein, und die Fuesse rutschen.
                gehen = Tempo("Gehen", go)
                      * RioFigurController.RateGehen;
                sprinten = Tempo("Sprinten", go);
                ducken = Tempo("DuckenGehen", go);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }

            var zeilen = new List<string>();
            zeilen.Add(Zeile("Gehen", gehen) + "  (Clip x "
                     + RioFigurController.RateGehen.ToString("F2") + ")");
            zeilen.Add(Zeile("Sprinten", sprinten));
            zeilen.Add(Zeile("DuckenGehen", ducken));

            var steuerung = Object.FindAnyObjectByType<
                Rio.Player.BlockCharacterController>();
            string wohin;
            if (steuerung == null)
            {
                wohin = "Keine Figur in der Szene - nichts eingetragen.";
            }
            else
            {
                var so = new SerializedObject(steuerung);
                if (gehen > 0f) so.FindProperty("walkSpeed").floatValue = gehen;
                if (sprinten > 0f) so.FindProperty("sprintSpeed").floatValue = sprinten;
                if (ducken > 0f) so.FindProperty("crouchSpeed").floatValue = ducken;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(steuerung);
                wohin = "In " + steuerung.name + " eingetragen. "
                      + "Dieselben Zahlen gehoeren in die Vorgabewerte in "
                      + "BlockCharacterController.cs, sonst gelten sie nur "
                      + "in dieser Szene.";
            }

            Debug.Log("[Rio] Tempo aus den Mixamo-Clips:\n"
                    + string.Join("\n", zeilen) + "\n" + wohin);
        }

        static string Zeile(string name, float tempo)
        {
            if (tempo <= 0f)
                return "  " + name + ": nicht messbar - fehlt die Datei, "
                     + "oder wurde sie mit 'In Place' geladen?";
            return "  " + name + ": " + tempo.ToString("F2") + " m/s";
        }

        /// <summary>
        /// Wie schnell ein Clip wirklich reist.
        ///
        /// Weicht der Schub der Steuerung davon ab, rutschen die Fuesse
        /// ueber den Boden - bei doppeltem Tempo sieht die Figur aus,
        /// als liefe sie auf Eis.
        ///
        /// Gemessen wird, indem die Figur den Clip einmal vorgespielt
        /// bekommt und nachgesehen wird, wie weit die Wurzel gereist
        /// ist. Der naheliegende Weg - AnimationClip.averageSpeed - taugt
        /// dafuer nicht: Unity rechnet den Wert in einem eigenen Bezug
        /// aus, und bei Gehen meldet er 1,59 m/s, wo die Figur
        /// tatsaechlich 1,75 m/s zurueckliegt. Zwischen beiden Zahlen
        /// liegen zehn Prozent Fussrutschen.
        ///
        /// Die Senkrechte zaehlt nicht mit: beim Gehen wippt die Huefte,
        /// und das ist keine Strecke ueber den Boden.
        /// </summary>
        public static float Tempo(string name)
        {
            var go = FigurLeihen();
            if (go == null) return -1f;
            try { return Tempo(name, go); }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// Stellt die Figur zum Messen in die Szene. Der Aufrufer raeumt
        /// sie wieder weg.
        /// </summary>
        static GameObject FigurLeihen()
        {
            var figur = AssetDatabase.LoadAssetAtPath<GameObject>(FigurPfad);
            if (figur == null)
            {
                Debug.LogWarning("[Rio] " + FigurPfad + " fehlt - ohne Figur "
                               + "laesst sich kein Tempo messen.");
                return null;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(figur);
            var animator = go.GetComponent<Animator>();
            if (animator == null)
            {
                UnityEngine.Object.DestroyImmediate(go);
                Debug.LogWarning("[Rio] " + FigurPfad + " hat keinen Animator.");
                return null;
            }

            // Nur fuers Messen: im Spiel laeuft die Figur mit
            // applyRootMotion = false, sonst schoebe die Animation sie
            // zusaetzlich zur Steuerung.
            animator.applyRootMotion = true;
            return go;
        }

        static float Tempo(string name, GameObject go)
        {
            var clip = Clip(Ordner + name + ".fbx");
            if (clip == null || clip.length <= 0f) return -1f;

            Vector3 start = Wohin(go, clip, 0f);
            Vector3 ende = Wohin(go, clip, clip.length);

            var weg = ende - start;
            weg.y = 0f;
            return weg.magnitude / clip.length;
        }

        /// <summary>
        /// Wo die Wurzel steht, wenn der Clip an dieser Stelle steht.
        ///
        /// Die Figur wird vorher zurueckgesetzt, damit zwei Abfragen
        /// nicht aufeinander aufbauen.
        /// </summary>
        static Vector3 Wohin(GameObject go, AnimationClip clip, float zeit)
        {
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            clip.SampleAnimation(go, zeit);
            return go.transform.position;
        }

        static AnimationClip Clip(string pfad)
        {
            if (!File.Exists(pfad)) return null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(pfad))
            {
                var c = o as AnimationClip;
                // Unity legt neben den echten Clips einen Vorschauclip
                // ab. Der traegt keine Wurzelbewegung und wuerde hier
                // null Meter je Sekunde melden.
                if (c != null && !c.name.StartsWith("__preview__")) return c;
            }
            return null;
        }
    }
}
