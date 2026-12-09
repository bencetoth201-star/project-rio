using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// Baut die zwei Konsum-Clips (Heal: Spritze rechts in den Hals,
    /// Droge: Hand mit Tuetchen an die Nase, je 1,5 s) und die Ebene
    /// "Konsum" im Figur-Controller: Oberkoerper-Maske, Trigger UseHeal und
    /// UseDrug, am Ende per Animation Event "KonsumFertig" die Wirkung
    /// (RioKonsum).
    ///
    /// Die Clips sind Humanoid-Muskelkurven auf der Grundhaltung aus
    /// "Stehen" (figur.fbx). Die Armhaltungen sind an der Figur gerechnet
    /// (Hand-, Hals- und Kopf-Mesh vermessen, Spritzenspitze an die
    /// Halsseite, Fingerspitzen an die Nase) und hier als Zahlen
    /// eingetragen. Beide heben den rechten Ellbogen, damit man es auch
    /// von hinten (Spielkamera) sieht.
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
        public const string EbeneName = "Konsum";
        public const float Laenge = 1.5f, EventZeit = 1.2f;

        // Gerechnete Haltungen (Muskelwerte), alles andere aus "Stehen"
        static readonly Dictionary<string, float> Heal = new Dictionary<string, float>
        {
            { "Right Shoulder Down-Up", 0.985f }, { "Right Shoulder Front-Back", 1f },
            { "Right Arm Down-Up", 0.545f }, { "Right Arm Front-Back", 0.435f },
            { "Right Arm Twist In-Out", -0.34f }, { "Right Forearm Stretch", -0.823f },
            { "Right Forearm Twist In-Out", -0.31f }, { "Right Hand Down-Up", 0.76f },
            { "Right Hand In-Out", -1f },
            { "Head Tilt Left-Right", -0.35f }, { "Neck Tilt Left-Right", -0.25f },
            { "Head Turn Left-Right", -0.1f },
        };

        static readonly Dictionary<string, float> Droge = new Dictionary<string, float>
        {
            { "Right Shoulder Down-Up", -0.47f }, { "Right Shoulder Front-Back", 0.405f },
            { "Right Arm Down-Up", 0.12f }, { "Right Arm Front-Back", -0.565f },
            { "Right Arm Twist In-Out", -0.095f }, { "Right Forearm Stretch", -0.078f },
            { "Right Forearm Twist In-Out", -0.25f }, { "Right Hand Down-Up", 0.835f },
            { "Right Hand In-Out", -0.76f },
            { "Head Nod Down-Up", -0.073f },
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

            // Alte Ebene und Maske raus
            var ebenen = ac.layers;
            for (int i = ebenen.Length - 1; i >= 0; i--)
                if (ebenen[i].name == EbeneName) ac.RemoveLayer(i);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(ac)))
                if (o is AvatarMask alt && alt.name == "RioKonsum") Object.DestroyImmediate(alt, true);

            foreach (var p in new[] { "UseHeal", "UseDrug" })
                if (!ac.parameters.Any(x => x.name == p))
                    ac.AddParameter(p, AnimatorControllerParameterType.Trigger);

            var sm = new AnimatorStateMachine { name = EbeneName, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(sm, ac);
            var leer = sm.AddState("Leer");
            sm.defaultState = leer;
            foreach (var (name, clip, trigger) in new[] { ("Heal", clips.heal, "UseHeal"), ("Droge", clips.droge, "UseDrug") })
            {
                var z = sm.AddState(name);
                z.motion = clip;
                // Von ueberall, auch neu aus sich selbst; das Ein- und
                // Ausblenden macht RioKonsum ueber das Ebenengewicht
                var hin = sm.AddAnyStateTransition(z);
                hin.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                hin.hasExitTime = false;
                hin.duration = 0f;
                hin.canTransitionToSelf = true;
                var zurueck = z.AddTransition(leer);
                zurueck.hasExitTime = true;
                zurueck.exitTime = 1f;
                zurueck.duration = 0f;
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
                defaultWeight = 0f,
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

            // Heal: hin, Kolben druecken, halten, zurueck
            var healDruck = new Dictionary<string, float>(Heal) { ["Right Forearm Stretch"] = Heal["Right Forearm Stretch"] + 0.06f };
            var heal = Clip("Konsum_Heal", basis, new[]
            {
                (0f, (Dictionary<string, float>)null), (0.4f, Heal), (0.62f, healDruck),
                (0.95f, Heal), (1.15f, Heal), (Laenge, null),
            });

            // Droge: Hand an die Nase, Kopf kurz zurueck (ziehen), zurueck
            var ziehen = new Dictionary<string, float>(Droge)
            {
                ["Head Nod Down-Up"] = Wert(basis, "Head Nod Down-Up") + 0.14f,
                ["Neck Nod Down-Up"] = Wert(basis, "Neck Nod Down-Up") + 0.06f,
                ["Right Arm Down-Up"] = Droge["Right Arm Down-Up"] + 0.03f,
            };
            var droge = Clip("Konsum_Droge", basis, new[]
            {
                (0f, (Dictionary<string, float>)null), (0.42f, Droge), (0.62f, ziehen),
                (0.85f, Droge), (1.12f, Droge), (Laenge, null),
            });
            return (heal, droge);
        }

        static float Wert(Dictionary<string, float> basis, string muskel) =>
            basis.TryGetValue(muskel, out var v) ? v : 0f;

        /// <summary>Ein Clip: jede Kurve aus der Grundhaltung, die genannten Muskeln je Schluessel aus der Haltung (null = Grundhaltung).</summary>
        static AnimationClip Clip(string name, Dictionary<string, float> basis,
                                  (float zeit, Dictionary<string, float> haltung)[] schluessel)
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
                    kurve.AddKey(Laenge, kv.Value);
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
            AnimationUtility.SetAnimationEvents(clip, new[]
            {
                new AnimationEvent { time = EventZeit, functionName = "KonsumFertig" },
            });
            EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
