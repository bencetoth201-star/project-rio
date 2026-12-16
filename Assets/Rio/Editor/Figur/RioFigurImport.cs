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
        const string Modell = "Assets/Rio/Modelle/Figur/figur.fbx";

        /// <summary>
        /// Welche Animationen im Kreis laufen.
        ///
        /// Ein Zyklus ohne diese Angabe laeuft einmal und bleibt stehen -
        /// die Figur geht dann einen Schritt und erstarrt. Sprung,
        /// Nachladen und die Messpose sind bewusst nicht dabei.
        /// </summary>
        static readonly HashSet<string> Zyklen = new HashSet<string>
        {
            "Stehen", "Gehen", "Schlendern", "Rennen", "Sprinten", "Ducken", "DuckenGehen",
            "WaffeHalten", "WaffeZielen",
            "WaffeGehen", "WaffeRueckwaerts", "WaffeLinks", "WaffeRechts",
            "Liegen", "Robben", "Handy",
            "Selfie", "SelfieWinken", "SelfieJubeln", "SelfieLaessig", "SelfieStark",
        };

        /// <summary>
        /// Treffer-Zeitpunkt der Faustschlaege als Anteil der Clipdauer: dort
        /// ist die Faust ganz vorn. Dieselben Zahlen stehen in
        /// Tools/blender/figur_bewegung.py (SCHLAG_TREFFER). Der Import setzt
        /// dort ein Animation Event "NahkampfTreffer" mit der Nummer des
        /// Schlags (0, 1, 2; schwer 3), RioFigurNahkampf prueft dann den
        /// Treffer - im richtigen Bild, auch wenn sich die Dauer aendert.
        /// </summary>
        public static readonly Dictionary<string, (float anteil, int nummer)> SchlagTreffer =
            new Dictionary<string, (float, int)>
            {
                { "Schlag1", (0.36f, 0) },
                { "Schlag2", (0.40f, 1) },
                { "Schlag3", (0.45f, 2) },
                { "SchlagSchwer", (0.52f, 3) },
            };

        /// <summary>
        /// Der Avatar wird bei jedem Import frisch eingemessen.
        ///
        /// Unity merkt sich die Avatar-Beschreibung - Knochenzuordnung
        /// und T-Haltung - in der .meta und behaelt sie bei einem neuen
        /// Import bei. Fuer eine von Hand eingerichtete Figur ist das
        /// richtig. Unsere entsteht aber im Blender-Generator: aendert
        /// sich dort ein Knochen, passt die gemerkte Beschreibung nicht
        /// mehr zur Datei, und Unity rechnet die Animationen weiter auf
        /// das alte Skelett um. Die Warnung dazu lautet "Avatar Rig
        /// Configuration mis-match" und ist leicht zu uebersehen.
        ///
        /// Weil unsere Knochen genau Unitys Humanoid-Namen tragen,
        /// findet die automatische Zuordnung alles von selbst. Es gibt
        /// also nichts von Hand Eingestelltes, das hier verloren gehen
        /// koennte.
        /// </summary>
        void OnPreprocessModel()
        {
            if (assetPath != Modell) return;

            var imp = (ModelImporter)assetImporter;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

            var besch = imp.humanDescription;
            besch.skeleton = new SkeletonBone[0];
            besch.human = new HumanBone[0];
            imp.humanDescription = besch;

            // Das Gitter muss zur Laufzeit lesbar sein.
            //
            // RioFigurSchuss.Messen() sucht die Muendung, indem es die
            // Ecken des Teilgitters Waffe_Pistole durchgeht. Ohne diesen
            // Haken wirft Unity dort "Not allowed to access vertices",
            // die Messung faellt auf das Handgelenk zurueck, und die
            // Schuesse kommen 29 cm zu frueh aus der Faust statt aus dem
            // Lauf. Im Log steht dann "Muendung gefunden: 0,0 cm vom
            // Handgelenk. In Blender gemessen: 28,9."
            //
            // Es kostet eine zweite Kopie des Gitters im Arbeitsspeicher.
            // Bei 3092 Ecken ist das nichts, auch auf dem Telefon.
            imp.isReadable = true;
        }

        void OnPreprocessAnimation()
        {
            if (assetPath != Modell) return;

            var imp = (ModelImporter)assetImporter;
            imp.animationType = ModelImporterAnimationType.Human;

            // Kompression: Schluesselbilder ausduennen, aber eng.
            //
            // Unitys Vorgabe erlaubt 0,5 Grad und 0,5 Prozent Abweichung je
            // Kurve. Die Clips sind Bild fuer Bild gerechnet, 60 je Sekunde;
            // beim Ausduennen wurden aus den Bogen der Fuesse kleine gerade
            // Stuecke, und die Abweichungen summieren sich ueber Huefte,
            // Knie und Knoechel. Am Fuss sieht man das als leises Zittern
            // und Rutschen. 0,1 haelt die Kurven, kostet aber etwas
            // Speicher - bei 25 kurzen Clips ein paar hundert Kilobyte.
            imp.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            imp.animationRotationError = 0.1f;
            imp.animationPositionError = 0.1f;
            imp.animationScaleError = 0.5f;
            imp.resampleCurves = true;

            // Was an einem Clip sonst im Inspektor eingestellt wurde, bleibt
            // stehen. Schleife und Wurzelbewegung dagegen setzt dieser Import
            // jedes Mal selbst: beides ergibt sich aus dem Generator, und eine
            // einmal falsch gesetzte Wurzelbewegung hat die Figur schon einen
            // Meter in den Boden gezogen.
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
                aus_datei[i].loopTime = Zyklen.Contains(
                    KurzerName(aus_datei[i].name));

                // Treffer im richtigen Bild: Event am Aufprall der Faust
                if (SchlagTreffer.TryGetValue(KurzerName(aus_datei[i].name), out var tr))
                {
                    aus_datei[i].events = new[]
                    {
                        new AnimationEvent
                        {
                            time = tr.anteil,
                            functionName = "NahkampfTreffer",
                            intParameter = tr.nummer,
                        },
                    };
                }

                // Die ganze Bewegung bleibt in der Pose.
                //
                // Die Animationen entstehen in figur_bewegung.py an Ort und
                // Stelle: das Becken hebt und senkt sich, schwingt zur Seite
                // und dreht sich, waehrend die Fuesse fest am Boden stehen.
                // Unity zieht all das sonst als Wurzelbewegung heraus, und
                // weil die Figur mit applyRootMotion = false laeuft, waere es
                // verloren: das Becken stuende starr, und die Fuesse, die
                // genau dazu passend gerechnet sind, rutschten oder staken
                // im Boden. Die Hocke hatte genau dieses Problem schon einmal.
                aus_datei[i].lockRootRotation = true;
                aus_datei[i].keepOriginalOrientation = true;
                aus_datei[i].lockRootHeightY = true;
                aus_datei[i].keepOriginalPositionY = true;
                aus_datei[i].lockRootPositionXZ = true;
                aus_datei[i].keepOriginalPositionXZ = true;
            }
            imp.clipAnimations = aus_datei;
        }

        const string Textur = "Assets/Rio/Modelle/Figur/figur_textur.png";
        const string AtlasMaterial = "RioFigurAtlas";

        /// <summary>
        /// Gibt dem einen Material der Figur seinen Atlas.
        ///
        /// Die Figur traegt seit dem Umbau auf das Charakterblatt ein
        /// einziges Material mit einer Textur (Tools/blender/figur_textur.py):
        /// Hemd mit Hibiskusdruck, Shorts mit Streifen und Dreck, Gesicht,
        /// dazu einfarbige Felder fuer Haut, Haare und Flip-Flops. Ein
        /// Material statt zehn heisst ein Zeichenaufruf je Figur statt zehn.
        ///
        /// Die FBX nennt die Textur zwar beim Namen, aber ob Unitys
        /// Materialimport sie findet, haengt von Pfaden ab, die Blender
        /// schreibt. Darauf verlassen wir uns nicht: hier wird sie fest
        /// eingesetzt. Die Grundfarbe muss dazu weiss sein - aus der FBX kaeme
        /// Blenders Grau 0,8, und die ganze Figur waere ein Fuenftel dunkler.
        /// </summary>
        void OnPostprocessMaterial(Material material)
        {
            if (assetPath != Modell) return;
            if (!material.name.StartsWith(AtlasMaterial)) return;

            // Erst die Textur importieren, dann die Figur; und die Figur
            // neu importieren, wenn sich der Atlas aendert.
            context.DependsOnArtifact(Textur);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Textur);
            if (tex == null)
            {
                Debug.LogWarning($"[Rio] Atlas fehlt: {Textur}. Figur bleibt ohne Textur.");
                return;
            }
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", tex);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", tex);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            // Stoff und Haut glaenzen nicht
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.08f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        }

        /// <summary>
        /// Importeinstellungen des Atlas.
        ///
        /// Wiederholung ist hier keine Nebensache: der Hemdbereich ist so
        /// breit wie das Bild und laeuft einmal um den Rumpf. Flaechen an
        /// der Naht haben u-Werte knapp ueber 1 und muessen links im Bild
        /// weiterlesen. Mit Clamp stuende dort ein Streifen in der
        /// Randfarbe.
        /// </summary>
        void OnPreprocessTexture()
        {
            if (assetPath != Textur) return;
            var imp = (TextureImporter)assetImporter;
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaSource = TextureImporterAlphaSource.None;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Bilinear;
            imp.mipmapEnabled = true;
            imp.maxTextureSize = 1024;
        }

        static string KurzerName(string name)
        {
            int trenner = name.LastIndexOf('|');
            return trenner >= 0 ? name.Substring(trenner + 1) : name;
        }
    }
}
