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
        const float TempoGehen = 2.03f;
        const float TempoSprint = 4.81f;
        const float TempoHockengang = 0.79f;

        [MenuItem("Tools/Rio/Figur-Controller bauen", priority = 41)]
        public static void Bauen()
        {
            var clips = ClipsLesen();
            foreach (var n in new[] { "Stehen", "Gehen", "Sprinten", "Springen",
                                      "Ducken", "DuckenGehen" })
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
                    + $"{TempoGehen} und {TempoSprint} m/s.");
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
