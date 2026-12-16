using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Rio.Figur.Editor
{
    /// <summary>
    /// Sprint mit Waffe im Animator (Bence, 12.12.2026), siehe RioFigurSprint.
    ///
    /// Neu im Controller:
    /// * Der Laufparameter heisst Speed (vorher Tempo; gleicher Wert,
    ///   m/s ueber Grund). Einbauen benennt ihn um, samt Laufbaeumen und
    ///   Bedingungen.
    /// * Parameter WeaponType (Int: 0 keine, 1 Pistole, 2 Langwaffe),
    ///   Sprint (Bool) und LaufPhase (Float, Abspielstand des Laufbaums).
    /// * In den Ebenen Waffe und WaffeLinks je ein Zustand Sprinten: der
    ///   abgenommene Sprinten-Clip unveraendert, Motion Time = LaufPhase,
    ///   also im Takt der Beine. Uebergaenge 0,15 s; Zielen und Nachladen
    ///   gehen direkt heraus, aus den Schuessen geht es direkt hinein.
    ///
    /// * Spielfigur: Culling Mode Cull Update Transforms, dazu eine Huelle
    ///   um den ganzen Koerper (RioFigurAnimator.CullingEinstellen; setzt
    ///   es auch zur Laufzeit, hier nur, damit der Inspector stimmt).
    ///
    /// Kein neuer Clip, keine neue Ebene. Die Beine kommen weiter aus der
    /// Grundebene, nur der Oberkoerper wechselt (Masken der Waffenebenen).
    ///
    /// Baut in den vorhandenen Controller ein, statt ihn neu anzulegen:
    /// Figur-Controller bauen loescht die Datei und legt sie neu an (neue
    /// GUID), und Szene und Kampfmittel zeigen auf die alte. Bauen ruft
    /// dieselben Bausteine auf, ein Neubau verliert den Sprint also nicht.
    ///
    /// Menue: Tools / Rio / Figur / Sprint mit Waffe einbauen. Mehrfach
    /// aufrufen schadet nicht.
    /// </summary>
    public static class RioFigurSprintWerkzeug
    {
        const string Controller = "Assets/Rio/Animationen/Figur/RioFigur.controller";
        const string Modell = "Assets/Rio/Modelle/Figur/figur.fbx";

        public const string ParamTyp = "WeaponType";
        public const string ParamSprint = "Sprint";
        public const string ParamPhase = "LaufPhase";
        public const string Zustand = "Sprinten";

        /// <summary>Sekunden fuer die Uebergaenge in den Sprint und heraus.</summary>
        const float Blende = 0.15f;

        [MenuItem("Tools/Rio/Figur/Sprint mit Waffe einbauen", priority = 42)]
        public static void Einbauen()
        {
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (ac == null) { Debug.LogError("[Rio] " + Controller + " fehlt."); return; }
            var clip = SprintClip();
            if (clip == null) { Debug.LogError("[Rio] Clip Sprinten fehlt in " + Modell + "."); return; }

            SpeedUmbenennen(ac);
            ParameterAnlegen(ac);
            int n = 0;
            foreach (var ebene in ac.layers)
                if (ebene.name == "Waffe" || ebene.name == "WaffeLinks")
                {
                    ZustandAnlegen(ebene.stateMachine, clip);
                    n++;
                }
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();

            var spieler = GameObject.Find("Player");
            var figur = spieler == null ? null : spieler.transform.Find("RioFigur");
            var anim = figur == null ? null : figur.GetComponent<Animator>();
            if (anim != null && RioFigurAnimator.CullingEinstellen(anim))
            {
                EditorUtility.SetDirty(anim);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(figur.gameObject.scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(figur.gameObject.scene);
            }
            Debug.Log($"[Rio] Sprint mit Waffe eingebaut: Parameter {ParamTyp}, {ParamSprint}, "
                    + $"{ParamPhase}; Zustand {Zustand} in {n} Waffenebenen.");
        }

        static AnimationClip SprintClip()
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Modell))
            {
                if (!(o is AnimationClip c) || c.name.StartsWith("__")) continue;
                int trenner = c.name.LastIndexOf('|');
                if ((trenner >= 0 ? c.name.Substring(trenner + 1) : c.name) == "Sprinten") return c;
            }
            return null;
        }

        /// <summary>
        /// Der Laufparameter hiess Tempo, verlangt ist Speed. Benennt ihn
        /// samt allen Bezuegen um (Baeume, Bedingungen in allen Ebenen und
        /// Unterautomaten). Ist er schon umbenannt, passiert nichts.
        /// </summary>
        public static int SpeedUmbenennen(AnimatorController ac, string alt = "Tempo", string neu = "Speed")
        {
            var ps = ac.parameters;
            int i = System.Array.FindIndex(ps, p => p.name == alt);
            if (i < 0 || ps.Any(p => p.name == neu)) return 0;
            ps[i].name = neu;
            ac.parameters = ps;

            int n = 1;
            void Bedingungen(AnimatorTransitionBase t)
            {
                var cs = t.conditions;
                bool geaendert = false;
                for (int k = 0; k < cs.Length; k++)
                    if (cs[k].parameter == alt) { cs[k].parameter = neu; geaendert = true; n++; }
                if (geaendert) { t.conditions = cs; EditorUtility.SetDirty(t); }
            }
            void Baum(Motion m)
            {
                if (!(m is BlendTree b)) return;
                if (b.blendParameter == alt) { b.blendParameter = neu; n++; }
                if (b.blendParameterY == alt) { b.blendParameterY = neu; n++; }
                var kinder = b.children;
                for (int k = 0; k < kinder.Length; k++)
                    if (kinder[k].directBlendParameter == alt) { kinder[k].directBlendParameter = neu; n++; }
                b.children = kinder;
                foreach (var k in kinder) Baum(k.motion);
                EditorUtility.SetDirty(b);
            }
            void Automat(AnimatorStateMachine sm)
            {
                foreach (var t in sm.anyStateTransitions) Bedingungen(t);
                foreach (var t in sm.entryTransitions) Bedingungen(t);
                foreach (var s in sm.states)
                {
                    var z = s.state;
                    foreach (var t in z.transitions) Bedingungen(t);
                    Baum(z.motion);
                    if (z.speedParameter == alt) { z.speedParameter = neu; n++; }
                    if (z.timeParameter == alt) { z.timeParameter = neu; n++; }
                    if (z.mirrorParameter == alt) { z.mirrorParameter = neu; n++; }
                    if (z.cycleOffsetParameter == alt) { z.cycleOffsetParameter = neu; n++; }
                }
                foreach (var u in sm.stateMachines)
                {
                    foreach (var t in sm.GetStateMachineTransitions(u.stateMachine)) Bedingungen(t);
                    Automat(u.stateMachine);
                }
            }
            foreach (var ebene in ac.layers) Automat(ebene.stateMachine);
            Debug.Log($"[Rio] Parameter {alt} heisst jetzt {neu} ({n} Stellen).");
            return n;
        }

        /// <summary>Die drei Parameter, nur wenn sie fehlen.</summary>
        public static void ParameterAnlegen(AnimatorController ac)
        {
            if (!ac.parameters.Any(p => p.name == ParamTyp))
                ac.AddParameter(ParamTyp, AnimatorControllerParameterType.Int);
            if (!ac.parameters.Any(p => p.name == ParamSprint))
                ac.AddParameter(ParamSprint, AnimatorControllerParameterType.Bool);
            if (!ac.parameters.Any(p => p.name == ParamPhase))
                ac.AddParameter(ParamPhase, AnimatorControllerParameterType.Float);
        }

        /// <summary>
        /// Zustand Sprinten in einen Waffen-Zustandsautomaten (Halten, Zielen,
        /// Nachladen muessen da sein). Ein alter Zustand gleichen Namens
        /// fliegt vorher raus.
        /// </summary>
        public static AnimatorState ZustandAnlegen(AnimatorStateMachine sm, AnimationClip sprinten)
        {
            AnimatorState Finden(string name) =>
                sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name);

            var alt = Finden(Zustand);
            if (alt != null) sm.RemoveState(alt);

            var halten = Finden("Halten");
            var zielen = Finden("Zielen");
            var laden = Finden("Nachladen");
            if (halten == null || zielen == null || laden == null)
            {
                Debug.LogError($"[Rio] Ebene {sm.name}: Halten, Zielen oder Nachladen fehlt.");
                return null;
            }

            var z = sm.AddState(Zustand, new Vector3(250f, 250f, 0f));
            z.motion = sprinten;
            z.writeDefaultValues = halten.writeDefaultValues;
            // Im Takt der Beine: der Abspielstand kommt von aussen
            // (RioFigurSprint setzt ihn aus dem Laufbaum der Grundebene).
            z.timeParameterActive = true;
            z.timeParameter = ParamPhase;

            // Hinein aus der lockeren Haltung, nur mit Schusswaffe
            var hin = halten.AddTransition(z);
            hin.hasExitTime = false;
            hin.duration = Blende;
            hin.AddCondition(AnimatorConditionMode.If, 0f, ParamSprint);
            hin.AddCondition(AnimatorConditionMode.Greater, 0f, ParamTyp);

            // Zuerst geprueft (Reihenfolge der Uebergaenge zaehlt): Zielen
            // bricht ab, direkt in den Anschlag, nicht erst ueber Halten
            var anschlag = z.AddTransition(zielen);
            anschlag.hasExitTime = false;
            anschlag.duration = 0.12f;
            anschlag.AddCondition(AnimatorConditionMode.If, 0f, "Zielen");

            // Nachladen geht auch im Lauf
            var nach = z.AddTransition(laden);
            nach.hasExitTime = false;
            nach.duration = 0.12f;
            nach.AddCondition(AnimatorConditionMode.If, 0f, "Nachladen");

            // Nach einem Schuss im Lauf gleich wieder in den Sprint, ohne
            // den Rueckstoss erst auslaufen zu lassen (sonst hing der
            // Oberkoerper bis zum Ende des Clips in der Schusshaltung)
            foreach (var name in new[] { "SchiessenHueft", "Schiessen" })
            {
                var von = Finden(name);
                if (von == null) continue;
                var zurueck = von.AddTransition(z);
                zurueck.hasExitTime = false;
                zurueck.duration = Blende;
                zurueck.AddCondition(AnimatorConditionMode.If, 0f, ParamSprint);
                zurueck.AddCondition(AnimatorConditionMode.Greater, 0f, ParamTyp);
            }

            // Heraus, sobald der Sprint endet
            var weg = z.AddTransition(halten);
            weg.hasExitTime = false;
            weg.duration = Blende;
            weg.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamSprint);

            return z;
        }
    }
}
