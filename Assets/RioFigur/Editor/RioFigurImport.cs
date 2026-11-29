using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Rio.Figur.Editor
{
    /// <summary>
    /// Stellt die Importeinstellungen der Figur-FBX bei jedem Import her.
    ///
    /// Warum das noetig ist: sobald die Clips der Datei einmal im Inspektor
    /// angefasst werden, merkt Unity sich die Liste. Kommt spaeter eine
    /// Animation dazu, taucht sie nicht auf - die gemerkte Liste gewinnt
    /// gegen die Datei. Genau das ist passiert: die Datei hatte zehn
    /// Animationen, Unity zeigte sieben, und die Waffenhaltungen fehlten
    /// stillschweigend.
    ///
    /// Hier wird die Liste bei jedem Import aus der Datei neu uebernommen
    /// und nur die Wiederholung gesetzt. Damit ist der Blender-Generator
    /// die einzige Stelle, an der Animationen entstehen.
    /// </summary>
    public class RioFigurImport : AssetPostprocessor
    {
        const string Modell = "Assets/RioFigur/Modelle/figur.fbx";

        /// <summary>
        /// Welche Animationen im Kreis laufen.
        ///
        /// Ein Zyklus ohne diese Angabe laeuft einmal und bleibt stehen -
        /// die Figur geht dann einen Schritt und erstarrt. Sprung,
        /// Nachladen und die Messpose sind bewusst nicht dabei.
        /// </summary>
        static readonly HashSet<string> Zyklen = new HashSet<string>
        {
            "Stehen", "Gehen", "Sprinten", "Ducken", "DuckenGehen",
            "WaffeHalten", "WaffeZielen",
        };

        void OnPreprocessAnimation()
        {
            if (assetPath != Modell) return;

            var imp = (ModelImporter)assetImporter;
            imp.animationType = ModelImporterAnimationType.Human;

            // Was an einem Clip schon eingestellt ist, bleibt stehen.
            //
            // Das ist wichtig: die Wurzelbewegung der Hocke sitzt genau
            // dort, und sie einmal falsch zu setzen hat die Figur schon
            // einen Meter in den Boden gezogen. Ergaenzt wird nur, was in
            // der gemerkten Liste fehlt.
            var bekannt = new Dictionary<string, ModelImporterClipAnimation>();
            foreach (var c in imp.clipAnimations) bekannt[c.name] = c;

            var aus_datei = imp.defaultClipAnimations;
            for (int i = 0; i < aus_datei.Length; i++)
            {
                if (bekannt.TryGetValue(aus_datei[i].name, out var alt))
                {
                    // Nur die Laenge mitziehen - die aendert sich, wenn im
                    // Generator Bilder dazukommen.
                    alt.firstFrame = aus_datei[i].firstFrame;
                    alt.lastFrame = aus_datei[i].lastFrame;
                    aus_datei[i] = alt;
                }
                else
                {
                    aus_datei[i].loopTime = Zyklen.Contains(
                        KurzerName(aus_datei[i].name));
                }
            }
            imp.clipAnimations = aus_datei;
        }

        static string KurzerName(string name)
        {
            int trenner = name.LastIndexOf('|');
            return trenner >= 0 ? name.Substring(trenner + 1) : name;
        }
    }
}
