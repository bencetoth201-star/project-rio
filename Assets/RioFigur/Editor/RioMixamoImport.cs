using System.Collections.Generic;
using System.IO;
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
    /// nachgestellt wird nur bei einem frischen Import.
    /// </summary>
    public class RioMixamoImport : AssetPostprocessor
    {
        public const string Ordner = "Assets/RioFigur/Animationen/Mixamo/";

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
        };

        static bool Zustaendig(string pfad)
        {
            return pfad.Replace('\\', '/').StartsWith(Ordner)
                && pfad.ToLowerInvariant().EndsWith(".fbx");
        }

        void OnPreprocessModel()
        {
            if (!Zustaendig(assetPath)) return;

            var imp = (ModelImporter)assetImporter;
            if (!imp.importSettingsMissing) return;   // schon eingestellt

            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

            // Mixamo liefert "Without Skin", also kein Gitter und keine
            // Materialien. Trotzdem ausschalten: sonst legt Unity fuer
            // jede Datei einen leeren Materialordner an.
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importVisibility = false;
        }

        void OnPreprocessAnimation()
        {
            if (!Zustaendig(assetPath)) return;

            var imp = (ModelImporter)assetImporter;
            imp.animationType = ModelImporterAnimationType.Human;

            if (!imp.importSettingsMissing) return;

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
                clips[i].lockRootPositionXZ = false;
                clips[i].lockRootHeightY = true;
                clips[i].keepOriginalPositionY = true;
            }
            imp.clipAnimations = clips;
        }

        // ------------------------------------------------------- Tempo

        [MenuItem("Tools/Rio/Mixamo-Tempo messen", priority = 44)]
        public static void TempoMessen()
        {
            float gehen = Tempo("Gehen");
            float sprinten = Tempo("Sprinten");
            float ducken = Tempo("DuckenGehen");

            var zeilen = new List<string>();
            zeilen.Add(Zeile("Gehen", gehen));
            zeilen.Add(Zeile("Sprinten", sprinten));
            zeilen.Add(Zeile("DuckenGehen", ducken));

            var steuerung = Object.FindFirstObjectByType<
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
        /// Nicht geschaetzt, sondern aus der Wurzelbewegung gelesen, die
        /// Mixamo mitliefert. Weicht der Schub der Steuerung davon ab,
        /// rutschen die Fuesse ueber den Boden - bei doppeltem Tempo
        /// sieht die Figur aus, als liefe sie auf Eis.
        ///
        /// Die Senkrechte zaehlt nicht mit: beim Gehen wippt die Huefte,
        /// und das ist keine Strecke ueber den Boden.
        /// </summary>
        public static float Tempo(string name)
        {
            string pfad = Ordner + name + ".fbx";
            var clip = Clip(pfad);
            if (clip == null) return -1f;

            var v = clip.averageSpeed;
            v.y = 0f;
            return v.magnitude;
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
