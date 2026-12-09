using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// Baut die zwei Konsum-Clips und die Ebene "Konsum" im Figur-Controller.
    ///
    /// Heal (1,65 s): linker Arm abgespreizt, Kopf schaut hin, die rechte
    /// Hand setzt die Spritze mit hohem Ellbogen oben am linken Oberarm
    /// (Deltamuskel) an, sticht, drueckt den Kolben, zieht heraus und senkt
    /// den Arm.
    /// Droge (1,5 s): Pillendose vor die Brust (anschauen, schuetteln), an
    /// den Mund, Kopf weit in den Nacken (schlucken), Arm wieder runter.
    /// Beide Gesten sind gross genug, dass man sie von hinten (Spielkamera)
    /// erkennt: Ellbogen hoch bzw. seitlich, Kopf sichtbar bewegt.
    ///
    /// Die Clips sind Humanoid-Muskelkurven auf der Grundhaltung aus
    /// "Stehen" (figur.fbx). Die Haltungen sind an der Figur gerechnet
    /// (Hand-, Kopf- und Oberarm-Mesh vermessen; Nadelspitze an die
    /// Oberarm-Oberflaeche, Dosenoeffnung an den Mund) und hier als Zahlen
    /// eingetragen. Animation Events (RioKonsum): KonsumProp am Anfang,
    /// KonsumWirkung im richtigen Moment, KonsumEnde vor dem Ausblenden.
    ///
    /// Ebene: Oberkoerper-Maske (Rumpf, Kopf, Arme; die Beine laufen
    /// weiter), Override, Gewicht 1. Zustaende Idle (leer, Standard),
    /// UseHeal, UseDrug. Idle -&gt; Use per Trigger ohne Exit Time, 0,15 s;
    /// Use -&gt; Idle per Exit Time, 0,15 s vor Clipende. Kein AnyState, also
    /// kein Neustart aus sich selbst.
    ///
    /// Menue Tools/Rio/Konsum-Animationen bauen; RioFigurController.Bauen
    /// ruft EbeneEinbauen ebenfalls auf, damit die Ebene einen Neubau
    /// uebersteht.
    /// </summary>
    public static class RioKonsumWerkzeug
    {
        const string Modell = "Assets/RioFigur/Modelle/figur.fbx";
        const string Controller = "Assets/RioFigur/RioFigur.controller";
        const string Ordner = "Assets/RioInventar/Animationen";
        public const string EbeneName = RioKonsumNamen.Ebene;

        // ---- Gerechnete Haltungen (Muskelwerte), alles andere aus "Stehen"

        // Nadel 7 cm vor dem Deltamuskel, rechter Ellbogen oben
        static readonly Dictionary<string, float> HealAnsetzen = new Dictionary<string, float>
        {
            { "Spine Twist Left-Right", -0.12f }, { "Neck Nod Down-Up", -0.1f }, { "Neck Turn Left-Right", -0.22f },
            { "Head Nod Down-Up", -0.293f }, { "Head Tilt Left-Right", -0.12f }, { "Head Turn Left-Right", -0.5f },
            { "Left Arm Down-Up", -0.08f }, { "Left Arm Front-Back", 0.22f }, { "Left Arm Twist In-Out", 0.1f },
            { "Left Forearm Stretch", 0.05f }, { "Left Forearm Twist In-Out", 0.1f }, { "Right Shoulder Down-Up", 0.177f },
            { "Right Shoulder Front-Back", -0.442f }, { "Right Arm Down-Up", 0.048f }, { "Right Arm Front-Back", -0.501f },
            { "Right Arm Twist In-Out", -0.03f }, { "Right Forearm Stretch", 0.074f }, { "Right Forearm Twist In-Out", -0.013f },
            { "Right Hand Down-Up", -0.675f }, { "Right Hand In-Out", -0.774f },
        };

        // Nadel an der Haut
        static readonly Dictionary<string, float> HealStich = new Dictionary<string, float>
        {
            { "Spine Twist Left-Right", -0.12f }, { "Neck Nod Down-Up", -0.1f }, { "Neck Turn Left-Right", -0.22f },
            { "Head Nod Down-Up", -0.293f }, { "Head Tilt Left-Right", -0.12f }, { "Head Turn Left-Right", -0.5f },
            { "Left Arm Down-Up", -0.08f }, { "Left Arm Front-Back", 0.22f }, { "Left Arm Twist In-Out", 0.1f },
            { "Left Forearm Stretch", 0.05f }, { "Left Forearm Twist In-Out", 0.1f }, { "Right Shoulder Down-Up", 0.126f },
            { "Right Shoulder Front-Back", -0.516f }, { "Right Arm Down-Up", -0.027f }, { "Right Arm Front-Back", -0.501f },
            { "Right Arm Twist In-Out", -0.03f }, { "Right Forearm Stretch", 0.074f }, { "Right Forearm Twist In-Out", -0.013f },
            { "Right Hand Down-Up", -0.85f }, { "Right Hand In-Out", -0.812f },
        };

        // Nadel 1,8 cm drin, Kolben gedrueckt
        static readonly Dictionary<string, float> HealDruck = new Dictionary<string, float>
        {
            { "Spine Twist Left-Right", -0.12f }, { "Neck Nod Down-Up", -0.1f }, { "Neck Turn Left-Right", -0.22f },
            { "Head Nod Down-Up", -0.293f }, { "Head Tilt Left-Right", -0.12f }, { "Head Turn Left-Right", -0.5f },
            { "Left Arm Down-Up", -0.08f }, { "Left Arm Front-Back", 0.22f }, { "Left Arm Twist In-Out", 0.1f },
            { "Left Forearm Stretch", 0.05f }, { "Left Forearm Twist In-Out", 0.1f }, { "Right Shoulder Down-Up", 0.149f },
            { "Right Shoulder Front-Back", -0.457f }, { "Right Arm Down-Up", 0.009f }, { "Right Arm Front-Back", -0.537f },
            { "Right Arm Twist In-Out", -0.042f }, { "Right Forearm Stretch", 0.074f }, { "Right Forearm Twist In-Out", 0.011f },
            { "Right Hand Down-Up", -0.863f }, { "Right Hand In-Out", -0.825f },
        };

        // Heraus, Hand zurueck und etwas tiefer
        static readonly Dictionary<string, float> HealZurueck = new Dictionary<string, float>
        {
            { "Spine Twist Left-Right", -0.12f }, { "Neck Nod Down-Up", -0.1f }, { "Neck Turn Left-Right", -0.22f },
            { "Head Nod Down-Up", -0.293f }, { "Head Tilt Left-Right", -0.12f }, { "Head Turn Left-Right", -0.5f },
            { "Left Arm Down-Up", -0.08f }, { "Left Arm Front-Back", 0.22f }, { "Left Arm Twist In-Out", 0.1f },
            { "Left Forearm Stretch", 0.05f }, { "Left Forearm Twist In-Out", 0.1f }, { "Right Shoulder Down-Up", 0.078f },
            { "Right Shoulder Front-Back", -0.282f }, { "Right Arm Down-Up", -0.048f }, { "Right Arm Front-Back", -0.501f },
            { "Right Arm Twist In-Out", -0.055f }, { "Right Forearm Stretch", 0.098f }, { "Right Hand Down-Up", -0.711f },
            { "Right Hand In-Out", -0.524f },
        };

        // Droge: Dose vor der Brust, Blick runter
        static readonly Dictionary<string, float> DrogeHeben = new Dictionary<string, float>
        {
            { "Neck Nod Down-Up", -0.1f }, { "Head Nod Down-Up", -0.243f }, { "Right Shoulder Front-Back", 0.359f },
            { "Right Arm Front-Back", 0.069f }, { "Right Arm Twist In-Out", -0.15f }, { "Right Forearm Stretch", 0.189f },
            { "Right Forearm Twist In-Out", -0.453f }, { "Right Hand Down-Up", 0.776f }, { "Right Hand In-Out", -0.752f },
        };

        // Dosenoeffnung am Mund, Ellbogen nach aussen
        static readonly Dictionary<string, float> DrogeMund = new Dictionary<string, float>
        {
            { "Head Nod Down-Up", 0.057f }, { "Right Shoulder Down-Up", 0.084f }, { "Right Shoulder Front-Back", -0.191f },
            { "Right Arm Down-Up", -0.154f }, { "Right Arm Front-Back", -0.131f }, { "Right Arm Twist In-Out", -0.038f },
            { "Right Forearm Stretch", -0.211f }, { "Right Forearm Twist In-Out", -0.453f }, { "Right Hand Down-Up", 0.751f },
            { "Right Hand In-Out", -0.639f },
        };

        // Kopf weit in den Nacken, Ellbogen aussen und hoch (von hinten gut zu sehen)
        static readonly Dictionary<string, float> DrogeSchlucken = new Dictionary<string, float>
        {
            { "Spine Front-Back", -0.106f }, { "Chest Front-Back", -0.1f }, { "Neck Nod Down-Up", 0.32f },
            { "Head Nod Down-Up", 0.607f }, { "Right Shoulder Down-Up", 0.097f }, { "Right Shoulder Front-Back", -0.431f },
            { "Right Arm Down-Up", 0.222f }, { "Right Arm Front-Back", -0.131f }, { "Right Arm Twist In-Out", 0.126f },
            { "Right Forearm Stretch", -0.334f }, { "Right Forearm Twist In-Out", -0.33f }, { "Right Hand Down-Up", 0.653f },
            { "Right Hand In-Out", -0.526f },
        };

        [MenuItem("Tools/Rio/Konsum-Animationen bauen", priority = 42)]
        public static void Bauen()
        {
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (ac == null)
            {
                Debug.LogError("[Rio] " + Controller + " fehlt.");
                return;
            }
            EbeneEinbauen(ac);
            Debug.Log("[Rio] Konsum-Ebene und Clips gebaut.");
        }

        /// <summary>Clips neu bauen und die Ebene Konsum (wieder) als oberste einsetzen.</summary>
        public static void EbeneEinbauen(AnimatorController ac)
        {
            var clips = ClipsBauen();
            if (clips.heal == null) return;

            // Alte Ebene samt Zustaenden und Maske raus
            var ebenen = ac.layers;
            for (int i = ebenen.Length - 1; i >= 0; i--)
                if (ebenen[i].name == EbeneName) ac.RemoveLayer(i);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(ac)))
                if (o is AvatarMask alt && alt.name == "RioKonsum") Object.DestroyImmediate(alt, true);

            foreach (var p in new[] { RioKonsumNamen.TriggerHeal, RioKonsumNamen.TriggerDroge })
                if (!ac.parameters.Any(x => x.name == p))
                    ac.AddParameter(p, AnimatorControllerParameterType.Trigger);

            var sm = new AnimatorStateMachine { name = EbeneName, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(sm, ac);
            var idle = sm.AddState(RioKonsumNamen.Idle, new Vector3(300f, 0f));
            sm.defaultState = idle;
            float u = RioKonsumNamen.Uebergang;
            foreach (var (name, clip, trigger, y) in new[]
            {
                (RioKonsumNamen.ZustandHeal, clips.heal, RioKonsumNamen.TriggerHeal, -120f),
                (RioKonsumNamen.ZustandDroge, clips.droge, RioKonsumNamen.TriggerDroge, 120f),
            })
            {
                var z = sm.AddState(name, new Vector3(600f, y));
                z.motion = clip;

                var hin = idle.AddTransition(z);
                hin.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                hin.hasExitTime = false;
                hin.hasFixedDuration = true;
                hin.duration = u;
                hin.canTransitionToSelf = false;
                hin.interruptionSource = TransitionInterruptionSource.None;

                var zurueck = z.AddTransition(idle);
                zurueck.hasExitTime = true;
                zurueck.exitTime = (clip.length - u) / clip.length;
                zurueck.hasFixedDuration = true;
                zurueck.duration = u;
                zurueck.interruptionSource = TransitionInterruptionSource.None;
            }

            // Oberkoerper: Rumpf, Kopf, Arme; die Beine laufen weiter
            var maske = new AvatarMask { name = "RioKonsum" };
            foreach (AvatarMaskBodyPart teil in System.Enum.GetValues(typeof(AvatarMaskBodyPart)))
            {
                if (teil == AvatarMaskBodyPart.LastBodyPart) continue;
                maske.SetHumanoidBodyPartActive(teil, teil == AvatarMaskBodyPart.Body
                    || teil == AvatarMaskBodyPart.Head
                    || teil == AvatarMaskBodyPart.LeftArm || teil == AvatarMaskBodyPart.RightArm
                    || teil == AvatarMaskBodyPart.LeftFingers || teil == AvatarMaskBodyPart.RightFingers);
            }
            AssetDatabase.AddObjectToAsset(maske, ac);

            ac.AddLayer(new AnimatorControllerLayer
            {
                name = EbeneName,
                stateMachine = sm,
                avatarMask = maske,
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 1f,
            });
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
        }

        static (AnimationClip heal, AnimationClip droge) ClipsBauen()
        {
            AnimationClip stehen = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Modell))
                if (o is AnimationClip c && !c.name.StartsWith("__")
                    && c.name.Substring(c.name.LastIndexOf('|') + 1) == "Stehen")
                    stehen = c;
            if (stehen == null)
            {
                Debug.LogError("[Rio] Clip 'Stehen' fehlt in " + Modell + ".");
                return (null, null);
            }
            var basis = new Dictionary<string, float>();
            foreach (var b in AnimationUtility.GetCurveBindings(stehen))
                basis[b.propertyName] = AnimationUtility.GetEditorCurve(stehen, b).Evaluate(0f);

            if (!AssetDatabase.IsValidFolder(Ordner)) AssetDatabase.CreateFolder("Assets/RioInventar", "Animationen");

            // Heal: hoch und ansetzen, stechen, Kolben druecken und halten,
            // heraus, zurueck, runter
            var heal = Clip(RioKonsumNamen.ClipHeal, basis, RioKonsumNamen.HealLaenge, new[]
            {
                (0f, (Dictionary<string, float>)null),
                (0.34f, HealAnsetzen),
                (0.52f, HealStich),
                (0.64f, HealDruck),
                (0.94f, HealDruck),
                (1.02f, HealStich),
                (1.16f, HealZurueck),
                (RioKonsumNamen.HealLaenge, null),
            }, new[]
            {
                (RioKonsumNamen.HealProp, "KonsumProp"),
                (RioKonsumNamen.HealWirkung, "KonsumWirkung"),
                (RioKonsumNamen.HealEnde, "KonsumEnde"),
            });

            // Droge: Dose vor die Brust, kurz schuetteln (klappern), an den
            // Mund, Kopf in den Nacken (schlucken), runter
            var schuetteln = new Dictionary<string, float>(DrogeHeben)
            {
                ["Right Hand Down-Up"] = DrogeHeben["Right Hand Down-Up"] - 0.14f,
                ["Right Forearm Stretch"] = DrogeHeben["Right Forearm Stretch"] + 0.04f,
            };
            var droge = Clip(RioKonsumNamen.ClipDroge, basis, RioKonsumNamen.DrogeLaenge, new[]
            {
                (0f, (Dictionary<string, float>)null),
                (0.28f, DrogeHeben),
                (0.36f, schuetteln),
                (0.44f, DrogeHeben),
                (0.66f, DrogeMund),
                (0.86f, DrogeSchlucken),
                (1.04f, DrogeSchlucken),
                (RioKonsumNamen.DrogeLaenge, null),
            }, new[]
            {
                (RioKonsumNamen.DrogeProp, "KonsumProp"),
                (RioKonsumNamen.DrogeWirkung, "KonsumWirkung"),
                (RioKonsumNamen.DrogeEnde, "KonsumEnde"),
            });
            return (heal, droge);
        }

        /// <summary>
        /// Ein Clip: jede Kurve aus der Grundhaltung, die genannten Muskeln
        /// je Schluessel aus der Haltung (null = Grundhaltung).
        /// </summary>
        static AnimationClip Clip(string name, Dictionary<string, float> basis, float laenge,
                                  (float zeit, Dictionary<string, float> haltung)[] schluessel,
                                  (float zeit, string funktion)[] events)
        {
            string pfad = Ordner + "/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(pfad);
            if (clip == null)
            {
                clip = new AnimationClip { name = name };
                AssetDatabase.CreateAsset(clip, pfad);
            }
            clip.ClearCurves();

            var bewegt = new HashSet<string>();
            foreach (var s in schluessel)
                if (s.haltung != null) bewegt.UnionWith(s.haltung.Keys);

            foreach (var kv in basis)
            {
                var kurve = new AnimationCurve();
                if (!bewegt.Contains(kv.Key))
                {
                    kurve.AddKey(0f, kv.Value);
                    kurve.AddKey(laenge, kv.Value);
                }
                else
                {
                    foreach (var s in schluessel)
                    {
                        float v = s.haltung != null && s.haltung.TryGetValue(kv.Key, out var h) ? h : kv.Value;
                        kurve.AddKey(s.zeit, v);
                    }
                    for (int i = 0; i < kurve.length; i++)
                    {
                        AnimationUtility.SetKeyLeftTangentMode(kurve, i, AnimationUtility.TangentMode.ClampedAuto);
                        AnimationUtility.SetKeyRightTangentMode(kurve, i, AnimationUtility.TangentMode.ClampedAuto);
                    }
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), kv.Key), kurve);
            }

            var einstellung = AnimationUtility.GetAnimationClipSettings(clip);
            einstellung.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, einstellung);
            AnimationUtility.SetAnimationEvents(clip, events
                .Select(e => new AnimationEvent { time = e.zeit, functionName = e.funktion })
                .ToArray());
            EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
