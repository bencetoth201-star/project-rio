using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Rio.Figur.Editor
{
    /// <summary>
    /// Baut den Animator-Controller der Figur aus den Clips der FBX.
    ///
    /// Das muss nach jedem Neu-Import der FBX laufen. Unity legt die
    /// AnimationClips beim Import neu an; ein Controller, der noch auf die
    /// alten zeigt, hat danach Zustaende ohne Bewegung. Die Figur gleitet
    /// dann mit stillstehenden Beinen ueber die Strasse - genau so sah es
    /// aus, und von aussen wirkt es wie ein Fehler in der Animation.
    ///
    /// Menue: Tools / Rio / Figur-Controller bauen
    /// </summary>
    public static class RioFigurController
    {
        const string Modell = "Assets/RioFigur/Modelle/figur.fbx";
        const string Ziel = "Assets/RioFigur/RioFigur.controller";

        // Die Schwellen sind die gemessenen Eigengeschwindigkeiten der
        // Zyklen, nicht geraten. Siehe BlockCharacterController: die
        // Steuerung bewegt die Figur mit genau diesen Werten.
        const float TempoGehen = 2.17f;
        const float TempoSprint = 5.94f;
        const float TempoHockengang = 0.81f;

        [MenuItem("Tools/Rio/Figur-Controller bauen", priority = 41)]
        public static void Bauen()
        {
            var clips = ClipsLesen();
            foreach (var n in new[] { "Stehen", "Gehen", "Sprinten", "Springen",
                                      "Ducken", "DuckenGehen",
                                      "WaffeHalten", "WaffeZielen", "WaffeNachladen",
                                      "WaffeSchiessen", "WaffeSchiessenHueft" })
            {
                if (clips.ContainsKey(n)) continue;
                Debug.LogError($"[Rio] Clip '{n}' fehlt in {Modell}. Erst den "
                             + "Generator laufen lassen.");
                return;
            }

            AssetDatabase.DeleteAsset(Ziel);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(Ziel);
            ac.AddParameter("Tempo", AnimatorControllerParameterType.Float);
            ac.AddParameter("Boden", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Geduckt", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Zielen", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Nachladen", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Schiessen", AnimatorControllerParameterType.Trigger);

            var sm = ac.layers[0].stateMachine;

            var bewegung = sm.AddState("Bewegung");
            bewegung.motion = Baum(ac, "Bewegung",
                (clips["Stehen"], 0f),
                (clips["Gehen"], TempoGehen),
                (clips["Sprinten"], TempoSprint));

            var ducken = sm.AddState("Ducken");
            ducken.motion = Baum(ac, "Ducken",
                (clips["Ducken"], 0f),
                (clips["DuckenGehen"], TempoHockengang));

            var springen = sm.AddState("Springen");
            springen.motion = clips["Springen"];

            sm.defaultState = bewegung;

            Weg(bewegung, springen, "Boden", false, 0.08f);
            Weg(springen, bewegung, "Boden", true, 0.12f);
            Weg(bewegung, ducken, "Geduckt", true, 0.18f);
            Weg(ducken, bewegung, "Geduckt", false, 0.18f);

            WaffenEbene(ac, clips);

            AssetDatabase.SaveAssets();

            // Und gleich an die Figur in der Szene haengen, falls sie da ist
            var spieler = GameObject.Find("Player");
            var figur = spieler == null ? null : spieler.transform.Find("RioFigur");
            if (figur != null)
            {
                var anim = figur.GetComponent<Animator>();
                if (anim != null)
                {
                    anim.runtimeAnimatorController = ac;
                    anim.applyRootMotion = false;
                    // Die Figur soll immer animieren. Mit
                    // CullUpdateTransforms schreibt Unity die Knochen nur,
                    // solange es sie fuer sichtbar haelt - und die Huelle
                    // eines gehaeuteten Netzes stimmt nicht immer.
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    EditorUtility.SetDirty(anim);
                }
            }

            Debug.Log("[Rio] Figur-Controller gebaut: 3 Zustaende, Schwellen "
                    + $"{TempoGehen} und {TempoSprint} m/s. "
                    + "Dazu die Oberkoerper-Ebene 'Waffe' mit Halten, Zielen "
                    + "und Nachladen.");
        }

        /// <summary>
        /// Eine zweite Ebene, die nur den Oberkoerper bewegt.
        ///
        /// Ohne sie muesste es fuer jede Kombination aus Beinarbeit und
        /// Waffenhaltung einen eigenen Clip geben - Gehen mit Pistole,
        /// Sprinten mit Pistole, Ducken mit Pistole, dasselbe im Anschlag.
        /// Mit ihr kommen die Beine weiter aus der Grundebene und der
        /// Oberkoerper aus dieser; drei Clips reichen fuer alles.
        ///
        /// Die Maske entscheidet, welche Knochen die Ebene ueberschreibt.
        /// Beine und Wurzel bleiben aussen vor, sonst bliebe die Figur beim
        /// Zielen stehen. Der Rumpf ist drin: beim Zielen dreht der
        /// Oberkoerper mit, und das soll er auch beim Gehen tun.
        ///
        /// Das Gewicht steht hier auf 0. Es wird zur Laufzeit von
        /// RioFigurWaffe hochgezogen, sobald die Waffe gezogen ist - eine
        /// Ebene mit Gewicht 1 und ohne Waffe in der Hand saehe aus, als
        /// wuerde die Figur eine unsichtbare Pistole halten.
        /// </summary>
        static void WaffenEbene(AnimatorController ac,
                                Dictionary<string, AnimationClip> clips)
        {
            var maske = new AvatarMask { name = "RioOberkoerper" };
            foreach (AvatarMaskBodyPart teil in
                     System.Enum.GetValues(typeof(AvatarMaskBodyPart)))
            {
                if (teil == AvatarMaskBodyPart.LastBodyPart) continue;
                bool an = teil == AvatarMaskBodyPart.Body
                       || teil == AvatarMaskBodyPart.Head
                       || teil == AvatarMaskBodyPart.LeftArm
                       || teil == AvatarMaskBodyPart.RightArm
                       || teil == AvatarMaskBodyPart.LeftFingers
                       || teil == AvatarMaskBodyPart.RightFingers;
                maske.SetHumanoidBodyPartActive(teil, an);
            }
            AssetDatabase.AddObjectToAsset(maske, ac);

            var sm = new AnimatorStateMachine
            {
                name = "Waffe",
                hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(sm, ac);

            var halten = sm.AddState("Halten");
            halten.motion = clips["WaffeHalten"];
            var zielen = sm.AddState("Zielen");
            zielen.motion = clips["WaffeZielen"];
            var laden = sm.AddState("Nachladen");
            laden.motion = clips["WaffeNachladen"];
            sm.defaultState = halten;

            Weg(halten, zielen, "Zielen", true, 0.14f);
            Weg(zielen, halten, "Zielen", false, 0.18f);

            // Nachladen geht aus beiden Haltungen und kommt danach in die
            // lockere zurueck. Kein hasExitTime beim Hineingehen - der
            // Druck auf R soll sofort wirken.
            foreach (var von in new[] { halten, zielen })
            {
                var t = von.AddTransition(laden);
                t.hasExitTime = false;
                t.duration = 0.12f;
                t.AddCondition(AnimatorConditionMode.If, 0f, "Nachladen");
            }
            var zurueck = laden.AddTransition(halten);
            zurueck.hasExitTime = true;
            zurueck.exitTime = 0.92f;
            zurueck.duration = 0.18f;

            // Der Rueckstoss gibt es zweimal: aus dem Anschlag und aus
            // der Huefte. Eine Bewegung fuer beides geht nicht - die
            // Waffe steht dabei an voellig verschiedenen Stellen, und
            // ein Schuss, der die Waffe erst in den Anschlag reisst,
            // sieht aus wie ein Fehler.
            var schuss = sm.AddState("Schiessen");
            schuss.motion = clips["WaffeSchiessen"];
            var hueftschuss = sm.AddState("SchiessenHueft");
            hueftschuss.motion = clips["WaffeSchiessenHueft"];

            Schussweg(zielen, schuss, true);
            Schussweg(halten, hueftschuss, false);
            // Nachschiessen, ohne den Rueckstoss erst auslaufen zu
            // lassen: sonst haengt die Schussfolge an der Animation
            // statt am Abzug.
            Schussweg(schuss, schuss, true);
            Schussweg(hueftschuss, hueftschuss, false);
            Schussweg(hueftschuss, schuss, true);
            Schussweg(schuss, hueftschuss, false);

            Heim(schuss, zielen, "Zielen", true);
            Heim(schuss, halten, "Zielen", false);
            Heim(hueftschuss, halten, "Zielen", false);
            Heim(hueftschuss, zielen, "Zielen", true);

            foreach (var von in new[] { schuss, hueftschuss })
            {
                var t = von.AddTransition(laden);
                t.hasExitTime = false;
                t.duration = 0.10f;
                t.AddCondition(AnimatorConditionMode.If, 0f, "Nachladen");
            }

            ac.AddLayer(new AnimatorControllerLayer
            {
                name = "Waffe",
                stateMachine = sm,
                avatarMask = maske,
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 0f,
            });
        }

        /// <summary>
        /// Die Clips der FBX, nach ihrem kurzen Namen.
        ///
        /// Clips, die mit "__" anfangen, werden uebersprungen: Unity legt
        /// beim Abspielen im Editor temporaere Kopien namens "__preview__..."
        /// an. Ein Controller, der auf die zeigt, animiert zur Laufzeit
        /// nichts - die Kopien gibt es dann nicht mehr.
        /// </summary>
        static Dictionary<string, AnimationClip> ClipsLesen()
        {
            var gefunden = new Dictionary<string, AnimationClip>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Modell))
            {
                if (!(o is AnimationClip c)) continue;
                if (c.name.StartsWith("__")) continue;

                int trenner = c.name.LastIndexOf('|');
                string kurz = trenner >= 0 ? c.name.Substring(trenner + 1) : c.name;
                gefunden[kurz] = c;
            }
            return gefunden;
        }

        static BlendTree Baum(AnimatorController ac, string name,
                              params (AnimationClip clip, float schwelle)[] teile)
        {
            var bt = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Tempo",
                // Ohne das verteilt Unity die Schwellen gleichmaessig auf
                // 0 bis 1 und wirft die gemessenen Werte weg. Dann lief bei
                // 1 m/s schon der Sprint, und Gehen kam nie vor.
                useAutomaticThresholds = false,
            };
            AssetDatabase.AddObjectToAsset(bt, ac);

            foreach (var t in teile) bt.AddChild(t.clip, t.schwelle);

            var kinder = bt.children;
            for (int i = 0; i < kinder.Length; i++) kinder[i].threshold = teile[i].schwelle;
            bt.children = kinder;
            return bt;
        }

        /// <summary>
        /// Der Weg in einen Rueckstoss hinein: auf den Abzug, sofort.
        /// </summary>
        static void Schussweg(AnimatorState von, AnimatorState nach, bool imAnschlag)
        {
            var t = von.AddTransition(nach);
            t.hasExitTime = false;
            t.duration = 0.04f;
            t.canTransitionToSelf = true;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Schiessen");
            t.AddCondition(imAnschlag ? AnimatorConditionMode.If
                                      : AnimatorConditionMode.IfNot, 0f, "Zielen");
        }

        /// <summary>
        /// Der Weg aus dem Rueckstoss zurueck, wenn er durchgelaufen ist.
        /// </summary>
        static void Heim(AnimatorState von, AnimatorState nach, string parameter,
                         bool wert)
        {
            var t = von.AddTransition(nach);
            t.hasExitTime = true;
            t.exitTime = 0.85f;
            t.duration = 0.12f;
            t.AddCondition(wert ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot,
                           0f, parameter);
        }

        static void Weg(AnimatorState von, AnimatorState nach, string parameter,
                        bool wert, float dauer)
        {
            var t = von.AddTransition(nach);
            t.hasExitTime = false;
            t.duration = dauer;
            t.AddCondition(wert ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot,
                           0f, parameter);
        }
    }
}
