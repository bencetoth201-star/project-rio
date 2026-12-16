using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Rio.Figur.Editor
{
    /// <summary>
    /// Setzt die Spielfigur an den Spieler und haengt alles ein, was sie
    /// braucht.
    ///
    /// Das von Hand zusammenzuklicken ist die Art Arbeit, die man genau
    /// einmal macht und danach bei jedem frischen Clone wiederholen muss -
    /// und die Szene liegt bewusst nicht im Repo. Also ein Menuebefehl.
    ///
    /// Menue: Tools / Rio / Figur einsetzen
    /// </summary>
    public static class RioFigurEinsetzen
    {
        const string Modell = "Assets/Rio/Modelle/Figur/figur.fbx";
        const string Controller = "Assets/Rio/Animationen/Figur/RioFigur.controller";

        [MenuItem("Tools/Rio/Figur einsetzen", priority = 40)]
        public static void Einsetzen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[Rio] Figur einsetzen geht nur ausserhalb vom Play Mode.");
                return;
            }

            var spieler = GameObject.Find("Player");
            if (spieler == null)
            {
                Debug.LogError("[Rio] Kein Objekt namens 'Player' in der Szene. "
                             + "Erst Tools / Rio / Block-Figur bauen.");
                return;
            }

            var modell = AssetDatabase.LoadAssetAtPath<GameObject>(Modell);
            if (modell == null)
            {
                Debug.LogError($"[Rio] {Modell} fehlt. Erst den Generator laufen lassen: "
                             + "blender --background --python Tools/blender/figur_animationen.py");
                return;
            }

            // Alles Alte unter dem Spieler weg - auch eine aeltere Figur,
            // sonst stehen zwei uebereinander
            int entfernt = 0;
            for (int i = spieler.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(spieler.transform.GetChild(i).gameObject);
                entfernt++;
            }

            var figur = (GameObject)PrefabUtility.InstantiatePrefab(modell);
            figur.name = "RioFigur";
            figur.transform.SetParent(spieler.transform, false);

            // Der CharacterController hat seinen Ursprung an den Fuessen,
            // wenn seine Mitte auf halber Hoehe sitzt. Dann steht die Figur
            // ohne Versatz richtig.
            var cc = spieler.GetComponent<CharacterController>();
            float versatz = cc == null ? 0f : cc.center.y - cc.height * 0.5f;
            figur.transform.localPosition = new Vector3(0f, versatz, 0f);

            var animator = figur.GetComponent<Animator>();
            if (animator == null) animator = figur.AddComponent<Animator>();
            animator.runtimeAnimatorController =
                AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            animator.applyRootMotion = false;

            if (spieler.GetComponent<RioFigurAnimator>() == null)
                spieler.AddComponent<RioFigurAnimator>();
            if (figur.GetComponent<RioFigurAussehen>() == null)
                figur.AddComponent<RioFigurAussehen>();
            if (figur.GetComponent<RioFigurWaffe>() == null)
                figur.AddComponent<RioFigurWaffe>();
            if (figur.GetComponent<RioFigurSchuss>() == null)
                figur.AddComponent<RioFigurSchuss>();
            if (figur.GetComponent<RioFigurZielneigung>() == null)
                figur.AddComponent<RioFigurZielneigung>();
            if (figur.GetComponent<RioFigurVisier>() == null)
                figur.AddComponent<RioFigurVisier>();
            if (figur.GetComponent<RioFigurFussIK>() == null)
                figur.AddComponent<RioFigurFussIK>();
            if (figur.GetComponent<RioFigurFeder>() == null)
                figur.AddComponent<RioFigurFeder>();

            // Die Waffe ist beim Start weggesteckt. Sichtbar wird sie
            // erst, wenn sie gezogen wird - sonst laeuft die Figur von der
            // ersten Sekunde an mit der Pistole in der Hand herum.
            foreach (var t in figur.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Waffe_"))
                    t.gameObject.SetActive(false);

            EditorSceneManager.MarkSceneDirty(spieler.scene);
            Selection.activeGameObject = figur;

            bool human = animator.avatar != null && animator.avatar.isHuman;
            Debug.Log($"[Rio] Figur eingesetzt ({entfernt} alte Teile entfernt). "
                    + $"Avatar human={human}, Controller="
                    + (animator.runtimeAnimatorController != null)
                    + ". Im Spiel: 1 Frisur, 2 Bart, C ducken, G Waffe "
                    + "ziehen, rechte Maustaste zielen, linke schiessen, "
                    + "R nachladen.");

            if (!human)
                Debug.LogWarning("[Rio] Der Avatar ist nicht Humanoid. Im Import der FBX "
                               + "Rig auf Humanoid stellen, sonst greifen die Animationen nicht.");
        }
    }
}
