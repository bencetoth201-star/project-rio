using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// Baut die Konsum-Clips und die Ebene "Konsum" im Figur-Controller:
    /// Heal, Pillen, Chick, Zigarre, Bag aufheben, ablegen, Waffe reinlegen.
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
    /// (Hand-, Kopf- und Oberarm-Mesh vermessen - ohne die Waffen-Meshes,
    /// die auch an der Hand haengen; Nadelspitze an die Oberarm-Oberflaeche,
    /// Dosenoeffnung bzw. Filter an den Mund) und hier als Zahlen
    /// eingetragen. Sie passen zu den Props aus RioPropWerkzeug. Animation Events (RioKonsum): KonsumProp am Anfang,
    /// KonsumWirkung im richtigen Moment, KonsumEnde vor dem Ausblenden.
    ///
    /// Ebene: Oberkoerper-Maske (Rumpf, Kopf, Arme; die Beine laufen
    /// weiter), Override, Gewicht 1. Zustaende Idle (leer, Standard) und je
    /// Aktion einer (RioKonsumNamen). Idle -&gt; Aktion per Trigger ohne Exit
    /// Time, 0,15 s; zurueck per Exit Time, 0,15 s vor Clipende. Kein
    /// AnyState, also kein Neustart aus sich selbst.
    ///
    /// Chick und Zigarre: liegt Rio/Animationen/Figur/Mixamo/Chick.fbx bzw.
    /// Zigarre.fbx im Projekt, nimmt der Zustand diesen Clip (Events werden
    /// eingetragen), sonst einen Platzhalter (Hand an den Mund, Zug, ausatmen).
    ///
    /// Menue Tools/Rio/Konsum-Animationen bauen; RioFigurController.Bauen
    /// ruft EbeneEinbauen ebenfalls auf, damit die Ebene einen Neubau
    /// uebersteht.
    /// </summary>
    public static class RioKonsumWerkzeug
    {
        const string Modell = "Assets/Rio/Modelle/Figur/figur.fbx";
        const string Controller = "Assets/Rio/Animationen/Figur/RioFigur.controller";
        const string Ordner = "Assets/Rio/Animationen/Inventar";
        public const string EbeneName = RioKonsumNamen.Ebene;

        // ---- Gerechnete Haltungen (Muskelwerte), alles andere aus "Stehen"

        // Nadel 7 cm vor dem Deltamuskel, rechter Ellbogen oben
        static readonly Dictionary<string, float> HealAnsetzen = new Dictionary<string, float>
        {
            { "Spine Twist Left-Right", -0.12f }, { "Neck Nod Down-Up", -0.1f }, { "Neck Turn Left-Right", -0.22f },
            { "Head Nod Down-Up", -0.293f }, { "Head Tilt Left-Right", -0.12f }, { "Head Turn Left-Right", -0.5f },
            { "Left Arm Down-Up", -0.08f }, { "Left Arm Front-Back", 0.22f }, { "Left Arm Twist In-Out", 0.1f },
            { "Left Forearm Stretch", 0.05f }, { "Left Forearm Twist In-Out", 0.1f },
            { "Right Shoulder Down-Up", 0.087f }, { "Right Shoulder Front-Back", -0.479f },
            { "Right Arm Down-Up", -0.228f }, { "Right Arm Front-Back", -0.613f }, { "Right Arm Twist In-Out", 0.021f },
            { "Right Forearm Stretch", 0.198f }, { "Right Forearm Twist In-Out", 0.223f },
            { "Right Hand Down-Up", -0.876f }, { "Right Hand In-Out", -0.486f },
        };

        // Nadel an der Haut
        static readonly Dictionary<string, float> HealStich = new Dictionary<string, float>
        {
            { "Spine Twist Left-Right", -0.12f }, { "Neck Nod Down-Up", -0.1f }, { "Neck Turn Left-Right", -0.22f },
            { "Head Nod Down-Up", -0.293f }, { "Head Tilt Left-Right", -0.12f }, { "Head Turn Left-Right", -0.5f },
            { "Left Arm Down-Up", -0.08f }, { "Left Arm Front-Back", 0.22f }, { "Left Arm Twist In-Out", 0.1f },
            { "Left Forearm Stretch", 0.05f }, { "Left Forearm Twist In-Out", 0.1f }, { "Right Shoulder Down-Up", 0.1f },
            { "Right Shoulder Front-Back", -0.491f }, { "Right Arm Down-Up", -0.203f },
            { "Right Arm Front-Back", -0.613f }, { "Right Arm Twist In-Out", -0.067f },
            { "Right Forearm Stretch", 0.161f }, { "Right Forearm Twist In-Out", 0.274f },
            { "Right Hand Down-Up", -0.888f }, { "Right Hand In-Out", -0.623f },
        };

        // Nadel 1,8 cm drin, Kolben gedrueckt
        static readonly Dictionary<string, float> HealDruck = new Dictionary<string, float>
        {
            { "Spine Twist Left-Right", -0.12f }, { "Neck Nod Down-Up", -0.1f }, { "Neck Turn Left-Right", -0.22f },
            { "Head Nod Down-Up", -0.293f }, { "Head Tilt Left-Right", -0.12f }, { "Head Turn Left-Right", -0.5f },
            { "Left Arm Down-Up", -0.08f }, { "Left Arm Front-Back", 0.22f }, { "Left Arm Twist In-Out", 0.1f },
            { "Left Forearm Stretch", 0.05f }, { "Left Forearm Twist In-Out", 0.1f },
            { "Right Shoulder Down-Up", 0.086f }, { "Right Shoulder Front-Back", -0.442f },
            { "Right Arm Down-Up", -0.19f }, { "Right Arm Front-Back", -0.613f }, { "Right Arm Twist In-Out", -0.091f },
            { "Right Forearm Stretch", 0.111f }, { "Right Forearm Twist In-Out", 0.298f },
            { "Right Hand Down-Up", -0.876f }, { "Right Hand In-Out", -0.561f },
        };

        // Heraus, Hand zurueck und etwas tiefer
        static readonly Dictionary<string, float> HealZurueck = new Dictionary<string, float>
        {
            { "Spine Twist Left-Right", -0.12f }, { "Neck Nod Down-Up", -0.1f }, { "Neck Turn Left-Right", -0.22f },
            { "Head Nod Down-Up", -0.293f }, { "Head Tilt Left-Right", -0.12f }, { "Head Turn Left-Right", -0.5f },
            { "Left Arm Down-Up", -0.08f }, { "Left Arm Front-Back", 0.22f }, { "Left Arm Twist In-Out", 0.1f },
            { "Left Forearm Stretch", 0.05f }, { "Left Forearm Twist In-Out", 0.1f },
            { "Right Shoulder Down-Up", 0.062f }, { "Right Shoulder Front-Back", -0.294f },
            { "Right Arm Down-Up", -0.377f }, { "Right Arm Front-Back", -0.613f }, { "Right Arm Twist In-Out", -0.003f },
            { "Right Forearm Stretch", 0.273f }, { "Right Forearm Twist In-Out", 0.273f },
            { "Right Hand Down-Up", -0.852f }, { "Right Hand In-Out", -0.181f },
        };

        // Droge: Dose vor der Brust, Blick runter
        static readonly Dictionary<string, float> DrogeHeben = new Dictionary<string, float>
        {
            { "Neck Nod Down-Up", -0.1f }, { "Head Nod Down-Up", -0.243f }, { "Right Shoulder Down-Up", -0.053f },
            { "Right Shoulder Front-Back", 0.239f }, { "Right Arm Down-Up", -0.814f },
            { "Right Arm Front-Back", 0.045f }, { "Right Arm Twist In-Out", 0.059f },
            { "Right Forearm Stretch", 0.115f }, { "Right Forearm Twist In-Out", 0.574f },
            { "Right Hand Down-Up", -0.802f }, { "Right Hand In-Out", -0.59f },
        };

        // Dosenoeffnung am Mund, Ellbogen nach aussen
        static readonly Dictionary<string, float> DrogeMund = new Dictionary<string, float>
        {
            { "Head Nod Down-Up", 0.057f }, { "Right Shoulder Down-Up", 0.075f },
            { "Right Shoulder Front-Back", -0.313f }, { "Right Arm Down-Up", -0.064f },
            { "Right Arm Front-Back", -0.155f }, { "Right Arm Twist In-Out", 0.136f },
            { "Right Forearm Stretch", -0.297f }, { "Right Forearm Twist In-Out", 0.697f },
            { "Right Hand Down-Up", -0.726f }, { "Right Hand In-Out", -0.491f },
        };

        // Kopf weit in den Nacken, Ellbogen aussen und hoch (von hinten gut zu sehen)
        static readonly Dictionary<string, float> DrogeSchlucken = new Dictionary<string, float>
        {
            { "Spine Front-Back", -0.106f }, { "Chest Front-Back", -0.1f }, { "Neck Nod Down-Up", 0.32f },
            { "Head Nod Down-Up", 0.607f }, { "Right Shoulder Down-Up", 0.083f },
            { "Right Shoulder Front-Back", -0.341f }, { "Right Arm Down-Up", 0.214f },
            { "Right Arm Front-Back", -0.155f }, { "Right Arm Twist In-Out", 0.239f },
            { "Right Forearm Stretch", -0.519f }, { "Right Forearm Twist In-Out", 0.721f },
            { "Right Hand Down-Up", -0.392f }, { "Right Hand In-Out", -0.617f },
        };

        // Rauchen (Stengel quer zwischen Zeige- und Mittelfinger): Filter an
        // den Lippen, Hand vor dem Mund, Ellbogen tief
        static readonly Dictionary<string, float> RauchZug = new Dictionary<string, float>
        {
            { "Head Nod Down-Up", 0.037f }, { "Right Shoulder Down-Up", 0.089f },
            { "Right Shoulder Front-Back", -0.025f }, { "Right Arm Down-Up", -0.09f },
            { "Right Arm Front-Back", -0.415f }, { "Right Arm Twist In-Out", 0.045f },
            { "Right Forearm Stretch", -0.525f }, { "Right Forearm Twist In-Out", 0.837f },
            { "Right Hand Down-Up", -0.038f }, { "Right Hand In-Out", -0.287f },
        };

        // Hand vor der Brust, Stengel waagrecht (anzuenden, halten)
        static readonly Dictionary<string, float> RauchHalten = new Dictionary<string, float>
        {
            { "Head Nod Down-Up", 0.037f }, { "Right Shoulder Front-Back", 0.105f }, { "Right Arm Down-Up", -0.639f },
            { "Right Arm Front-Back", 0.058f }, { "Right Arm Twist In-Out", 0.157f },
            { "Right Forearm Stretch", -0.511f }, { "Right Forearm Twist In-Out", 0.063f },
            { "Right Hand Down-Up", 0.137f }, { "Right Hand In-Out", -0.629f },
        };

        // Ausatmen: wie halten, Kopf hoch
        static Dictionary<string, float> RauchAus => new Dictionary<string, float>(RauchHalten)
        {
            ["Neck Nod Down-Up"] = 0.12f,
            ["Head Nod Down-Up"] = 0.32f,
        };

        // Buecken: Rumpf weit vor, die linke Hand greift die Bag vorn unten
        // (in ihr haengt sie dann). Front-Back NEGATIV ist bei dieser Figur
        // nach vorn, fuer Rumpf wie Arme (wie in den Rauch-Posen) - mit
        // positiven Werten lehnte sie sich nach hinten. Gebeugt zeigt
        // "nach unten" in der Welt fuer die Schulter nach vorn: der Arm
        // greift darum weit vor.
        static readonly Dictionary<string, float> Buecken = new Dictionary<string, float>
        {
            { "Spine Front-Back", -1f }, { "Chest Front-Back", -1f }, { "UpperChest Front-Back", -0.9f },
            { "Left Shoulder Down-Up", -0.2f }, { "Left Arm Down-Up", -0.4f }, { "Left Arm Front-Back", -0.7f },
            { "Left Forearm Stretch", 1f }, { "Left Hand Down-Up", 0f },
            { "Right Arm Down-Up", -0.5f }, { "Right Arm Front-Back", -0.45f }, { "Right Forearm Stretch", 0.6f },
        };

        // Halb gebueckt: Waffe vorn unten in die Bag legen
        static readonly Dictionary<string, float> Reinlegen = new Dictionary<string, float>
        {
            { "Spine Front-Back", -0.55f }, { "Chest Front-Back", -0.3f },
            { "Right Arm Down-Up", -0.35f }, { "Right Arm Front-Back", -0.75f },
            { "Right Forearm Stretch", 0.75f }, { "Right Hand Down-Up", 0.2f },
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
            if (clips == null) return;

            // Alte Ebene samt Zustaenden und Maske raus
            var ebenen = ac.layers;
            for (int i = ebenen.Length - 1; i >= 0; i--)
                if (ebenen[i].name == EbeneName) ac.RemoveLayer(i);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(ac)))
                if (o is AvatarMask alt && alt.name == "RioKonsum") Object.DestroyImmediate(alt, true);

            var sm = new AnimatorStateMachine { name = EbeneName, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(sm, ac);
            var idle = sm.AddState(RioKonsumNamen.Idle, new Vector3(300f, 0f));
            sm.defaultState = idle;
            float u = RioKonsumNamen.Uebergang;
            for (int i = 0; i < RioKonsumNamen.Anzahl; i++)
            {
                var a = RioKonsumNamen.Von((RioAktion)i);
                var clip = clips[i];
                if (!ac.parameters.Any(x => x.name == a.trigger))
                    ac.AddParameter(a.trigger, AnimatorControllerParameterType.Trigger);

                var z = sm.AddState(a.zustand, new Vector3(600f, -300f + i * 100f));
                z.motion = clip;

                // Hinein sofort per Trigger, kein Neustart aus sich selbst
                var hin = idle.AddTransition(z);
                hin.AddCondition(AnimatorConditionMode.If, 0f, a.trigger);
                hin.hasExitTime = false;
                hin.hasFixedDuration = true;
                hin.duration = u;
                hin.canTransitionToSelf = false;
                hin.interruptionSource = TransitionInterruptionSource.None;

                // Zurueck kurz vor Clipende
                var zurueck = z.AddTransition(idle);
                zurueck.hasExitTime = true;
                zurueck.exitTime = Mathf.Clamp01((clip.length - u) / clip.length);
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

        /// <summary>Je Aktion der Clip (Reihenfolge wie RioAktion); null bei Fehler.</summary>
        static AnimationClip[] ClipsBauen()
        {
            AnimationClip stehen = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Modell))
                if (o is AnimationClip c && !c.name.StartsWith("__")
                    && c.name.Substring(c.name.LastIndexOf('|') + 1) == "Stehen")
                    stehen = c;
            if (stehen == null)
            {
                Debug.LogError("[Rio] Clip 'Stehen' fehlt in " + Modell + ".");
                return null;
            }
            var basis = new Dictionary<string, float>();
            foreach (var b in AnimationUtility.GetCurveBindings(stehen))
                basis[b.propertyName] = AnimationUtility.GetEditorCurve(stehen, b).Evaluate(0f);

            if (!AssetDatabase.IsValidFolder(Ordner)) AssetDatabase.CreateFolder("Assets/Rio/Animationen", "Inventar");
            var clips = new AnimationClip[RioKonsumNamen.Anzahl];

            // Heal: hoch und ansetzen, stechen, Kolben druecken und halten,
            // heraus, zurueck, runter
            var h = RioKonsumNamen.Von(RioAktion.Heal);
            clips[(int)RioAktion.Heal] = Clip(h, basis, new[]
            {
                (0f, (Dictionary<string, float>)null),
                (0.34f, HealAnsetzen),
                (0.52f, HealStich),
                (0.64f, HealDruck),
                (0.94f, HealDruck),
                (1.02f, HealStich),
                (1.16f, HealZurueck),
                (h.laenge, null),
            });

            // Pillen: Dose vor die Brust, kurz schuetteln (klappern), an den
            // Mund, Kopf in den Nacken (schlucken), runter
            var schuetteln = new Dictionary<string, float>(DrogeHeben)
            {
                ["Right Hand Down-Up"] = DrogeHeben["Right Hand Down-Up"] - 0.14f,
                ["Right Forearm Stretch"] = DrogeHeben["Right Forearm Stretch"] + 0.04f,
            };
            var p = RioKonsumNamen.Von(RioAktion.Pillen);
            clips[(int)RioAktion.Pillen] = Clip(p, basis, new[]
            {
                (0f, (Dictionary<string, float>)null),
                (0.28f, DrogeHeben),
                (0.36f, schuetteln),
                (0.44f, DrogeHeben),
                (0.66f, DrogeMund),
                (0.86f, DrogeSchlucken),
                (1.04f, DrogeSchlucken),
                (p.laenge, null),
            });

            // Chick und Zigarre: Mixamo-Clip, wenn er im Projekt liegt
            // (Rio/Animationen/Figur/Mixamo/Chick.fbx bzw. Zigarre.fbx),
            // sonst Platzhalter: vor die Brust (anzuenden), an den Mund,
            // Zug halten, Hand runter und ausatmen, zurueck
            clips[(int)RioAktion.Chick] = Mixamo(RioKonsumNamen.Von(RioAktion.Chick))
                ?? Rauchen(RioKonsumNamen.Von(RioAktion.Chick), basis, 0.3f, 0.55f, 0.85f, 1.5f, 1.72f);
            clips[(int)RioAktion.Zigarre] = Mixamo(RioKonsumNamen.Von(RioAktion.Zigarre))
                ?? Rauchen(RioKonsumNamen.Von(RioAktion.Zigarre), basis, 0.35f, 0.65f, 1.02f, 1.85f, 2.12f);

            // Bag aufheben und ablegen: buecken, greifen bzw. loslassen, hoch
            var auf = RioKonsumNamen.Von(RioAktion.Aufheben);
            clips[(int)RioAktion.Aufheben] = Clip(auf, basis, new[]
            {
                (0f, (Dictionary<string, float>)null),
                (0.24f, Buecken),
                (0.34f, Buecken),
                (auf.laenge, null),
            });
            var ab = RioKonsumNamen.Von(RioAktion.Ablegen);
            clips[(int)RioAktion.Ablegen] = Clip(ab, basis, new[]
            {
                (0f, (Dictionary<string, float>)null),
                (0.26f, Buecken),
                (0.36f, Buecken),
                (ab.laenge, null),
            });
            var rein = RioKonsumNamen.Von(RioAktion.Reinlegen);
            clips[(int)RioAktion.Reinlegen] = Clip(rein, basis, new[]
            {
                (0f, (Dictionary<string, float>)null),
                (0.22f, Reinlegen),
                (0.3f, Reinlegen),
                (rein.laenge, null),
            });
            return clips;
        }

        static AnimationClip Rauchen(RioKonsumNamen.Ablauf a, Dictionary<string, float> basis,
                                     float heben, float mundAb, float mund, float mundBis, float aus)
        {
            return Clip(a, basis, new[]
            {
                (0f, (Dictionary<string, float>)null),
                (heben, RauchHalten),
                (mundAb, RauchHalten),
                (mund, RauchZug),
                (mundBis, RauchZug),
                (aus, RauchAus),
                (a.laenge, null),
            });
        }

        /// <summary>
        /// Eingezogener Mixamo-Clip (z. B. "Smoking" als Chick.fbx): keine
        /// Schleife, Events an die Stellen des Platzhalters (anteilig zur
        /// Laenge). Gibt null zurueck, wenn die Datei fehlt.
        /// "Tools/Rio/Mixamo neu einstellen" setzt die Events zurueck -
        /// danach dieses Werkzeug noch einmal laufen lassen.
        /// </summary>
        static AnimationClip Mixamo(RioKonsumNamen.Ablauf a)
        {
            if (string.IsNullOrEmpty(a.mixamo)) return null;
            string pfad = "Assets/Rio/Animationen/Figur/Mixamo/" + a.mixamo + ".fbx";
            var imp = AssetImporter.GetAtPath(pfad) as ModelImporter;
            if (imp == null) return null;
            var clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
            if (clips.Length == 0) return null;
            float laenge = Mathf.Max(0.01f, (clips[0].lastFrame - clips[0].firstFrame) / Mathf.Max(1f, ClipRate(pfad)));
            clips[0].name = a.mixamo;
            clips[0].loopTime = false;
            clips[0].events = new[]
            {
                new AnimationEvent { functionName = "KonsumProp", time = Mathf.Clamp01(a.prop / a.laenge) },
                new AnimationEvent { functionName = "KonsumWirkung", time = Mathf.Clamp01(a.wirkung / a.laenge) },
                new AnimationEvent { functionName = "KonsumEnde", time = Mathf.Clamp01(a.ende / a.laenge) },
            };
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
            Debug.Log("[Rio] Mixamo-Clip " + a.mixamo + " (" + laenge.ToString("0.0") + " s) fuer " + a.zustand + " eingesetzt.");
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(pfad))
                if (o is AnimationClip c && c.name == a.mixamo) return c;
            return null;
        }

        static float ClipRate(string pfad)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(pfad))
                if (o is AnimationClip c && !c.name.StartsWith("__")) return c.frameRate;
            return 30f;
        }

        static AnimationClip Clip(RioKonsumNamen.Ablauf a, Dictionary<string, float> basis,
                                  (float zeit, Dictionary<string, float> haltung)[] schluessel)
        {
            return Clip(a.clip, basis, a.laenge, schluessel, new[]
            {
                (a.prop, "KonsumProp"),
                (a.wirkung, "KonsumWirkung"),
                (a.ende, "KonsumEnde"),
            });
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
