using System.Collections.Generic;
using System.Linq;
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
        const string Modell = "Assets/Rio/Modelle/Figur/figur.fbx";
        const string Ziel = "Assets/Rio/Animationen/Figur/RioFigur.controller";

        // Die Schwellen sind die Geschwindigkeiten, fuer die die Zyklen
        // gerechnet sind - in Tools/blender/figur_bewegung.py steht bei
        // jedem Gang sein Tempo, und genau damit zieht dort der Boden unter
        // den Fuessen nach hinten. Die Steuerung (BlockCharacterController)
        // bewegt die Figur mit denselben Werten. Wer eines davon aendert,
        // aendert alle drei Stellen, sonst rutschen die Fuesse.
        //
        // RateGehen ist 1: der Gehzyklus laeuft so schnell, wie er
        // gerechnet ist. Mit Mixamos "Unarmed Walk Forward" (1,06 m/s)
        // musste er noch 1,6-mal schneller laufen, damit die Figur nicht
        // schlendert.
        public const float RateGehen = 1.00f;
        const float TempoSchlendern = RioFigurAnimator.TempoSchlendern;
        const float TempoGehen = RioFigurAnimator.TempoGehen;
        // Rennen (Joggen): der voll gedrueckte Stick. Gehoert zu rennen() in
        // figur_bewegung.py und zu runSpeed in der Steuerung.
        public const float TempoRennen = RioFigurAnimator.TempoRennen;
        const float TempoSprint = RioFigurAnimator.TempoSprint;
        const float TempoHockengang = 1.43f;
        // Robben: gehoert zu ROBBEN_TEMPO in figur_bewegung.py und zu
        // proneSpeed in der Steuerung.
        public const float TempoRobben = 0.55f;

        static readonly string[] Pausen = { "StehenUmschauen", "StehenGewicht", "StehenStrecken" };

        [MenuItem("Tools/Rio/Figur-Controller bauen", priority = 41)]
        public static void Bauen()
        {
            var clips = ClipsLesen();
            foreach (var n in new[] { "Stehen", "Gehen", "Schlendern", "Rennen", "Sprinten",
                                      "Anlaufen", "Abbremsen", "Springen",
                                      "LandenLeicht", "LandenSchwer",
                                      "Ducken", "DuckenGehen",
                                      "StehenUmschauen", "StehenGewicht", "StehenStrecken",
                                      "WaffeHalten", "WaffeZielen", "WaffeNachladen",
                                      "WaffeSchiessen", "WaffeSchiessenHueft",
                                      "WaffeGehen", "WaffeRueckwaerts",
                                      "WaffeLinks", "WaffeRechts",
                                      "Liegen", "Robben", "Hinlegen", "Aufstehen", "Handy",
                                      "Selfie", "SelfieWinken", "SelfieJubeln", "SelfieLaessig", "SelfieStark",
                                      "Schlag1", "Schlag2", "Schlag3", "SchlagSchwer" })
            {
                if (clips.ContainsKey(n)) continue;
                Debug.LogError($"[Rio] Clip '{n}' fehlt in {Modell}. Erst den "
                             + "Generator laufen lassen.");
                return;
            }

            AssetDatabase.DeleteAsset(Ziel);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(Ziel);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            // Wie schnell die Figur nach der Eingabe laufen will - schon
            // bevor sie es tut. Daran erkennen Anlaufen und Abbremsen, was
            // kommt.
            ac.AddParameter("Ziel", AnimatorControllerParameterType.Float);
            ac.AddParameter("Boden", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Geduckt", AnimatorControllerParameterType.Bool);
            // Bauchlage: Hinlegen, Liegen/Robben, Aufstehen. Gesetzt von
            // RioFigurHaltung ueber die Steuerung.
            ac.AddParameter("Liegt", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Zielen", AnimatorControllerParameterType.Bool);
            // Die Laufrichtung im Bezug der Figur, auf das Gehtempo
            // bezogen: 1 ist volle Fahrt voraus, -1 rueckwaerts, und
            // Seitwaerts entsprechend nach rechts und links. Nur im
            // Anschlag gebraucht - dort laeuft die Figur seit- und
            // rueckwaerts, waehrend sie nach vorne schaut.
            ac.AddParameter("Vorwaerts", AnimatorControllerParameterType.Float);
            ac.AddParameter("Seitwaerts", AnimatorControllerParameterType.Float);
            ac.AddParameter("Nachladen", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Schiessen", AnimatorControllerParameterType.Trigger);
            // Abspielraten, damit die Fuesse beim echten Tempo stehen bleiben
            AddFloat(ac, "Schritt", 1f);
            AddFloat(ac, "SchrittDucken", 1f);
            AddFloat(ac, "SchrittRobben", 1f);
            AddFloat(ac, "BremsRate", 1f);
            ac.AddParameter("Anlauf", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Stoppen", AnimatorControllerParameterType.Trigger);
            // Spiegelt Anhalten, Stand und Anlaufen: wer mit dem rechten Fuss
            // vorn anhaelt, steht danach rechts vorn und laeuft links los.
            ac.AddParameter("Spiegeln", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Aufprall", AnimatorControllerParameterType.Float);
            ac.AddParameter("Pause", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("PauseNr", AnimatorControllerParameterType.Int);

            // Der IK-Durchgang der Grundebene: ohne ihn ruft Unity
            // OnAnimatorIK nicht, und RioFigurFussIK kann weder die Fuesse
            // auf den Boden setzen noch das Becken federn lassen.
            var ebenen = ac.layers;
            ebenen[0].iKPass = true;
            ac.layers = ebenen;

            var sm = ac.layers[0].stateMachine;

            // ---- Zustaende
            //
            // Foot IK ueberall am Boden: die Fuesse dorthin, wo sie im Clip
            // stehen. Seit die Clips fuer diese Figur gerechnet sind, aendert
            // das kaum noch etwas, aber RioFigurFussIK setzt darauf auf.
            var stehen = Zustand(sm, "Stehen", clips["Stehen"], spiegeln: true);
            var pausen = new AnimatorState[Pausen.Length];
            for (int i = 0; i < Pausen.Length; i++)
                pausen[i] = Zustand(sm, Pausen[i], clips[Pausen[i]], spiegeln: true);

            var anlaufen = Zustand(sm, "Anlaufen", clips["Anlaufen"], spiegeln: true);

            // Der Laufbaum: Stand, Schlendern, Gehen, Rennen, Sprinten ueber
            // Tempo. Der Stand steht bei 0 mit drin, damit Anfahren und
            // Ausrollen ohne Anlauf- oder Bremsclip weich in den Stand
            // mischen. Unity gleicht die Zyklen der Kinder an; der Stand
            // (4 s) laeuft darum im Baum so schnell, dass sein Zyklus so lang
            // ist wie das Schlendern - sonst zoege er beim Mischen den Gang in
            // die Zeitlupe, und die Fuesse rutschten. Weil er nur beim
            // Anfahren und Ausrollen mitspielt, sieht man das nicht.
            var laufen = Zustand(sm, "Laufen", Baum(ac, "Laufen", "Speed",
                (clips["Stehen"], 0f, clips["Stehen"].length / clips["Schlendern"].length),
                (clips["Schlendern"], TempoSchlendern, 1f),
                (clips["Gehen"], TempoGehen, RateGehen),
                (clips["Rennen"], TempoRennen, 1f),
                (clips["Sprinten"], TempoSprint, 1f)));
            laufen.speedParameterActive = true;
            laufen.speedParameter = "Schritt";

            var bremsen = Zustand(sm, "Abbremsen", clips["Abbremsen"], spiegeln: true);
            bremsen.speedParameterActive = true;
            bremsen.speedParameter = "BremsRate";

            var springen = Zustand(sm, "Springen", clips["Springen"]);

            var landen = Zustand(sm, "Landen", Baum(ac, "Landen", "Aufprall",
                (clips["LandenLeicht"], 0f, 1f),
                (clips["LandenSchwer"], 1f, 1f)), spiegeln: true);
            landen.tag = "Landen";

            // Geduckt mischt der Baum schon bis 0,5 m/s ganz in den Gang;
            // darunter laeuft der Gang langsamer (SchrittDucken). Mit der
            // Schwelle bei 1,43 lief er zwischen null und vollem Tempo halb
            // gemischt in Zeitlupe, weil die Hocke 3 s lang ist und der
            // Hockengang 0,8 s.
            var ducken = Zustand(sm, "Ducken", Baum(ac, "Ducken", "Speed",
                (clips["Ducken"], 0f, 1f),
                (clips["DuckenGehen"], 0.5f, 1f)));
            ducken.speedParameterActive = true;
            ducken.speedParameter = "SchrittDucken";

            // Bauchlage. Hinlegen und Aufstehen sind eigene Clips, kein
            // Ueberblenden: ein Koerper, der in einer halben Sekunde von
            // senkrecht nach waagerecht gemischt wird, kippt wie ein Brett.
            // Liegen mischt bis 0,15 m/s ganz ins Robben, darunter laeuft
            // das Robben langsamer (SchrittRobben).
            var hinlegen = Zustand(sm, "Hinlegen", clips["Hinlegen"]);
            var liegen = Zustand(sm, "Liegen", Baum(ac, "Liegen", "Speed",
                (clips["Liegen"], 0f, 1f),
                (clips["Robben"], 0.15f, 1f)));
            liegen.speedParameterActive = true;
            liegen.speedParameter = "SchrittRobben";
            var aufstehen = Zustand(sm, "Aufstehen", clips["Aufstehen"]);

            sm.defaultState = stehen;

            // ---- Wege
            //
            // Die Reihenfolge zaehlt: Unity nimmt den ersten Weg, dessen
            // Bedingungen stimmen. Springen und Ducken gehen deshalb vor.
            //
            // Dauern: in den Sprung schnell (0,08 s), sonst geht der
            // Absprung verloren; Anhalten fast gar nicht (0,05 s), weil
            // Gang und Abbremsen an der Stelle dasselbe zeigen; zwischen
            // Stand und Bewegung 0,2 bis 0,25 s.
            var amBoden = new List<AnimatorState> { stehen, anlaufen, laufen, bremsen, landen };
            amBoden.AddRange(pausen);
            foreach (var z in amBoden)
            {
                Weg(z, hinlegen, 0.20f, Wenn("Liegt", true));
                Weg(z, springen, 0.08f, Wenn("Boden", false));
                Weg(z, ducken, 0.22f, Wenn("Geduckt", true));
            }

            foreach (var z in new[] { stehen }.Concat(pausen))
            {
                Weg(z, anlaufen, 0.08f, Wenn("Anlauf", true));
                Weg(z, laufen, 0.20f, Groesser("Speed", 0.15f));
            }
            for (int i = 0; i < pausen.Length; i++)
            {
                var t = stehen.AddTransition(pausen[i]);
                t.hasExitTime = false;
                t.duration = 0.35f;
                t.AddCondition(AnimatorConditionMode.If, 0f, "Pause");
                t.AddCondition(AnimatorConditionMode.Equals, i + 1, "PauseNr");
                Ende(pausen[i], stehen, 0.30f);
            }

            // Anlaufen: zurueck, wenn losgelassen; sonst am Ende in den Gang,
            // genau in der Phase, in der der Clip aufhoert. Gespiegelt setzt
            // die linke Ferse auf statt der rechten - Phase 0 statt 0,5.
            Weg(anlaufen, stehen, 0.25f, Kleiner("Ziel", 0.1f));
            float anlaufEnde = AnlaufUeberblenden(clips["Anlaufen"]);
            foreach (var gespiegelt in new[] { false, true })
            {
                var t = anlaufen.AddTransition(laufen);
                t.hasExitTime = true;
                t.exitTime = anlaufEnde;
                t.duration = 0.10f;
                t.offset = gespiegelt ? 0f : 0.5f;
                t.AddCondition(gespiegelt ? AnimatorConditionMode.If
                                          : AnimatorConditionMode.IfNot, 0f, "Spiegeln");
            }

            Weg(laufen, bremsen, 0.05f, Ausloeser("Stoppen"));
            Weg(laufen, stehen, 0.25f, Kleiner("Speed", 0.10f));

            Weg(bremsen, laufen, 0.20f, Groesser("Ziel", 0.5f));
            Ende(bremsen, stehen, 0.25f);

            // Landen im Stand, sonst gleich weiterlaufen; das Federn macht
            // dann RioFigurFussIK am Becken.
            {
                var t = springen.AddTransition(landen);
                t.hasExitTime = false;
                t.duration = 0.06f;
                t.AddCondition(AnimatorConditionMode.If, 0f, "Boden");
                t.AddCondition(AnimatorConditionMode.Less, 1.0f, "Speed");
            }
            Weg(springen, laufen, 0.15f, Wenn("Boden", true));
            Weg(landen, laufen, 0.25f, Groesser("Ziel", 0.5f));
            Ende(landen, stehen, 0.25f);

            // Liegen: hinein ueber Hinlegen, heraus ueber Aufstehen; der
            // Clip endet in der Hocke, von dort in den Stand oder geduckt
            // bleiben.
            Weg(ducken, hinlegen, 0.15f, Wenn("Liegt", true));
            Ende(hinlegen, liegen, 0.10f);
            Weg(liegen, aufstehen, 0.10f, Wenn("Liegt", false));
            {
                var t = aufstehen.AddTransition(ducken);
                t.hasExitTime = true;
                t.exitTime = 0.92f;
                t.duration = 0.12f;
                t.AddCondition(AnimatorConditionMode.If, 0f, "Geduckt");
            }
            Ende(aufstehen, stehen, 0.22f);

            Weg(ducken, springen, 0.08f, Wenn("Boden", false));
            {
                var t = ducken.AddTransition(stehen);
                t.hasExitTime = false;
                t.duration = 0.22f;
                t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Geduckt");
                t.AddCondition(AnimatorConditionMode.Less, 0.3f, "Speed");
            }
            Weg(ducken, laufen, 0.22f, Wenn("Geduckt", false));

            WaffenEbene(ac, clips);
            HandyEbene(ac, clips);
            SelfieEbene(ac, clips);
            NahkampfEbene(ac, clips);
            // Ebene Konsum (Heal/Droge, Rio.Inventar) als oberste; ueberlebt so den Neubau
            Rio.Inventar.RioKonsumWerkzeug.EbeneEinbauen(ac);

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
                    // Cull Update Transforms, mit einer Huelle um den
                    // ganzen Koerper, damit die Figur im Bild nie einfriert
                    // (vorher Always Animate, weil die Huelle aus der
                    // T-Pose nicht stimmte).
                    RioFigurAnimator.CullingEinstellen(anim);
                    if (figur.GetComponent<RioFigurFussIK>() == null)
                        figur.gameObject.AddComponent<RioFigurFussIK>();
                    if (figur.GetComponent<RioFigurFeder>() == null)
                        figur.gameObject.AddComponent<RioFigurFeder>();
                }
            }

            Debug.Log("[Rio] Figur-Controller gebaut: Stehen mit drei Pausen, Anlaufen "
                    + $"(Ueberblenden ab {anlaufEnde:F3}), Laufen ({TempoSchlendern}/"
                    + $"{TempoGehen}/{TempoRennen}/{TempoSprint} m/s), Abbremsen, Springen, Landen, Ducken, "
                    + $"Hinlegen, Liegen/Robben ({TempoRobben} m/s), Aufstehen. "
                    + "Dazu die Oberkoerper-Ebenen Waffe und WaffeLinks, Handy, Selfie und Nahkampf.");
        }

        /// <summary>
        /// Die Ebene Nahkampf: Faustschlaege fuer Oberkoerper, Kopf und Arme.
        ///
        /// Ohne Uebergaenge im Automaten: RioFigurNahkampf blendet per
        /// CrossFadeInFixedTime in den naechsten Schlag, so laeuft eine Kombo
        /// nahtlos von Schlag zu Schlag, und das Gewicht der Ebene steuert es
        /// auch selbst (ein, und nach der Kombo weich aus). Leer ist der
        /// Ruhezustand ohne Clip. Die Beine kommen aus der Grundebene - man
        /// kann im Schlagen gehen. Der Treffer kommt per Animation Event
        /// "NahkampfTreffer" aus dem Clip (RioFigurImport.SchlagTreffer).
        /// </summary>
        static void NahkampfEbene(AnimatorController ac,
                                  Dictionary<string, AnimationClip> clips)
        {
            var sm = new AnimatorStateMachine
            {
                name = "Nahkampf",
                hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(sm, ac);
            sm.defaultState = sm.AddState("Leer");
            foreach (var n in new[] { "Schlag1", "Schlag2", "Schlag3", "SchlagSchwer" })
            {
                var z = sm.AddState(n);
                z.motion = clips[n];
            }

            var maske = new AvatarMask { name = "RioNahkampf" };
            foreach (AvatarMaskBodyPart teil in
                     System.Enum.GetValues(typeof(AvatarMaskBodyPart)))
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
                name = "Nahkampf",
                stateMachine = sm,
                avatarMask = maske,
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 0f,
            });
        }

        /// <summary>
        /// Zwei Ebenen, die den Oberkoerper bewegen.
        ///
        /// Ohne sie muesste es fuer jede Kombination aus Beinarbeit und
        /// Waffenhaltung einen eigenen Clip geben - Gehen mit Pistole,
        /// Sprinten mit Pistole, Ducken mit Pistole, dasselbe im Anschlag.
        /// Mit ihnen kommen die Beine weiter aus der Grundebene und der
        /// Oberkoerper aus diesen; drei Clips reichen fuer alles.
        ///
        /// Warum zwei und nicht eine: eine Ebene hat genau eine Maske,
        /// und der linke Arm gehoert nicht immer dazu. Wer mit gezogener
        /// Waffe laeuft, haelt sie gesenkt in der rechten Hand, und der
        /// linke Arm pendelt ganz normal mit - so wie bei jedem
        /// rennenden Menschen. Lag er mit auf der Waffenebene, fror er
        /// in der Haltepose ein und die Figur rannte mit einem toten
        /// Arm. Beide Haende kommen erst an die Waffe, wenn gezielt,
        /// nachgeladen oder geschossen wird.
        ///
        /// Deshalb nimmt die Ebene Waffe den Rumpf, den Kopf und den
        /// rechten Arm, und die Ebene WaffeLinks nur den linken. Die
        /// zweite laeuft mit demselben Zustandsautomaten und denselben
        /// Parametern, haengt also von selbst synchron; nur ihr Gewicht
        /// steuert RioFigurWaffe getrennt.
        ///
        /// Beine und Wurzel bleiben bei beiden aussen vor, sonst bliebe
        /// die Figur beim Zielen stehen.
        ///
        /// Die Gewichte stehen hier auf 0. Hochgezogen wird zur
        /// Laufzeit, sobald die Waffe gezogen ist - eine Ebene mit
        /// Gewicht 1 und ohne Waffe in der Hand saehe aus, als wuerde
        /// die Figur eine unsichtbare Pistole halten.
        /// </summary>
        static void WaffenEbene(AnimatorController ac,
                                Dictionary<string, AnimationClip> clips)
        {
            RioFigurSprintWerkzeug.ParameterAnlegen(ac);
            ac.AddLayer(new AnimatorControllerLayer
            {
                name = "Waffe",
                stateMachine = Zustaende(ac, clips, "Waffe"),
                avatarMask = Maske(ac, "RioWaffenarm", false),
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 0f,
            });

            ac.AddLayer(new AnimatorControllerLayer
            {
                name = "WaffeLinks",
                stateMachine = Zustaende(ac, clips, "WaffeLinks"),
                avatarMask = Maske(ac, "RioLinkerArm", true),
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 0f,
            });
        }

        /// <summary>
        /// Ebene Handy (Bence, Ingame-Handy): rechter Arm und Kopf halten das
        /// Handy vor die Brust, alles andere - Rumpf, linker Arm, Beine -
        /// kommt weiter aus der Grundebene. Die Figur kann damit gehen.
        /// Liegt zuoberst, damit sie eine gezogene Waffe ueberdeckt (die
        /// steckt RioHandyInHand ohnehin weg). Gewicht 0; hochgezogen wird
        /// zur Laufzeit von Rio.Handy.RioHandyInHand.
        /// </summary>
        static void HandyEbene(AnimatorController ac,
                               Dictionary<string, AnimationClip> clips)
        {
            var sm = new AnimatorStateMachine
            {
                name = "Handy",
                hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(sm, ac);
            var halten = sm.AddState("Handy");
            halten.motion = clips["Handy"];
            sm.defaultState = halten;

            var maske = new AvatarMask { name = "RioHandyArm" };
            foreach (AvatarMaskBodyPart teil in
                     System.Enum.GetValues(typeof(AvatarMaskBodyPart)))
            {
                if (teil == AvatarMaskBodyPart.LastBodyPart) continue;
                maske.SetHumanoidBodyPartActive(teil, teil == AvatarMaskBodyPart.Head
                    || teil == AvatarMaskBodyPart.RightArm
                    || teil == AvatarMaskBodyPart.RightFingers);
            }
            AssetDatabase.AddObjectToAsset(maske, ac);

            ac.AddLayer(new AnimatorControllerLayer
            {
                name = "Handy",
                stateMachine = sm,
                avatarMask = maske,
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 0f,
            });
        }

        /// <summary>
        /// Ebene Selfie (Bence, Kamera-App im Handy): rechter Arm haelt das
        /// Handy vors Gesicht, linker Arm, Rumpf und Kopf machen die Pose.
        /// Die Beine kommen aus der Grundebene, die Figur kann also gehen.
        /// Ueber der Ebene Handy. Je Pose ein Zustand (Selfie ohne Pose,
        /// SelfieWinken, ...); RioHandyInHand blendet zwischen ihnen ueber und
        /// zieht das Gewicht hoch, solange die Kamera-App Selfie zeigt.
        /// </summary>
        static void SelfieEbene(AnimatorController ac,
                                Dictionary<string, AnimationClip> clips)
        {
            var sm = new AnimatorStateMachine
            {
                name = "Selfie",
                hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(sm, ac);
            AnimatorState start = null;
            foreach (var n in new[] { "Selfie", "SelfieWinken", "SelfieJubeln", "SelfieLaessig", "SelfieStark" })
            {
                var z = sm.AddState(n);
                z.motion = clips[n];
                if (start == null) start = z;
            }
            sm.defaultState = start;

            var maske = new AvatarMask { name = "RioSelfie" };
            foreach (AvatarMaskBodyPart teil in
                     System.Enum.GetValues(typeof(AvatarMaskBodyPart)))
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
                name = "Selfie",
                stateMachine = sm,
                avatarMask = maske,
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 0f,
            });
        }

        /// <summary>
        /// Die Maske entscheidet, welche Knochen eine Ebene
        /// ueberschreibt. Mit links kommt die Maske fuer den linken Arm
        /// allein, sonst die fuer Rumpf, Kopf und rechten Arm.
        /// </summary>
        static AvatarMask Maske(AnimatorController ac, string name, bool links)
        {
            var maske = new AvatarMask { name = name };
            foreach (AvatarMaskBodyPart teil in
                     System.Enum.GetValues(typeof(AvatarMaskBodyPart)))
            {
                if (teil == AvatarMaskBodyPart.LastBodyPart) continue;
                bool an = links
                    ? teil == AvatarMaskBodyPart.LeftArm
                      || teil == AvatarMaskBodyPart.LeftFingers
                    : teil == AvatarMaskBodyPart.Body
                      || teil == AvatarMaskBodyPart.Head
                      || teil == AvatarMaskBodyPart.RightArm
                      || teil == AvatarMaskBodyPart.RightFingers;
                maske.SetHumanoidBodyPartActive(teil, an);
            }
            AssetDatabase.AddObjectToAsset(maske, ac);
            return maske;
        }

        /// <summary>
        /// Der Zustandsautomat der Waffe: Halten, Zielen, Nachladen und
        /// zwei Rueckstoesse. Wird zweimal gebaut, einmal je Ebene -
        /// zwei Ebenen koennen sich keinen teilen, weil jede ihren
        /// eigenen Abspielstand braucht.
        /// </summary>
        static AnimatorStateMachine Zustaende(
            AnimatorController ac,
            Dictionary<string, AnimationClip> clips,
            string name)
        {
            var sm = new AnimatorStateMachine
            {
                name = name,
                hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(sm, ac);

            var zielbaum = Zielbaum(ac, clips, name + "Zielen");

            var halten = sm.AddState("Halten");
            halten.motion = clips["WaffeHalten"];
            var zielen = sm.AddState("Zielen");
            zielen.motion = zielbaum;
            var laden = sm.AddState("Nachladen");
            laden.motion = clips["WaffeNachladen"];
            sm.defaultState = halten;

            Weg(halten, zielen, 0.14f, Wenn("Zielen", true));
            Weg(zielen, halten, 0.18f, Wenn("Zielen", false));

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

            // Den Rueckstoss gibt es zweimal: aus dem Anschlag und aus
            // der Huefte. Eine Bewegung fuer beides geht nicht - die
            // Waffe steht dabei an voellig verschiedenen Stellen, und
            // ein Schuss, der die Waffe erst in den Anschlag reisst,
            // sieht aus wie ein Fehler.
            // Der Schuss haelt die Zielhaltung und bekommt seinen
            // Rueckstoss aus RioFigurZielneigung, nicht aus einem Clip.
            //
            // WaffeSchiessen.fbx taugt nicht dafuer. Nachgemessen ist
            // die Datei 5,3 Sekunden lang, die Hand bleibt die ganze
            // Zeit auf 0,88 m - Huefthoehe - und der Lauf zeigt 68 Grad
            // nach unten. Die Waffe wird darin nie gehoben, geschweige
            // denn abgefeuert. Im Spiel sah das so aus, als liesse die
            // Figur beim Abdruecken die Pistole sinken.
            //
            // Die Zustaende bleiben trotzdem stehen: an ihnen haengen
            // der Abzug, die Schussfolge und der Weg ins Nachladen. Nur
            // ihre Haltung kommt jetzt aus Zielen beziehungsweise
            // Halten, damit sich beim Schuss nichts verstellt. Den
            // sichtbaren Ruck macht die Zielneigung - ein kurzer
            // Schlag nach oben, der in zwei Zehnteln abklingt. Fuer
            // eine Pistole ist das ohnehin das Richtige; ein Clip
            // waere dafuer zu traege.
            //
            // Der Schuss aus dem Anschlag nimmt denselben Mischbaum wie
            // das Zielen. Mit dem einzelnen Standclip sprang die Figur
            // beim Abdruecken in den Stand zurueck, auch wenn sie gerade
            // seitwaerts lief.
            var schuss = sm.AddState("Schiessen");
            schuss.motion = zielbaum;
            var hueftschuss = sm.AddState("SchiessenHueft");
            hueftschuss.motion = clips["WaffeHalten"];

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

            // Sprint mit Waffe: Oberkoerper im Takt der Beine (Bence, 12.12.)
            RioFigurSprintWerkzeug.ZustandAnlegen(sm, clips["Sprinten"]);

            foreach (var von in new[] { schuss, hueftschuss })
            {
                var t = von.AddTransition(laden);
                t.hasExitTime = false;
                t.duration = 0.10f;
                t.AddCondition(AnimatorConditionMode.If, 0f, "Nachladen");
            }

            return sm;
        }

        /// <summary>
        /// Der Oberkoerper im Anschlag, nach Laufrichtung gemischt.
        ///
        /// Vorher stand hier ein einziger Clip: die Figur zielte immer
        /// so, als stuende sie still. Lief sie seitwaerts, schoben die
        /// Beine sie zur Seite, waehrend der Oberkoerper in der
        /// Standhaltung verharrte - von aussen sah es aus, als gleite
        /// eine Statue ueber die Strasse.
        ///
        /// Fuenf Clips, vier Richtungen und die Mitte. Gemischt wird
        /// ueber Vorwaerts und Seitwaerts, beide auf das Gehtempo
        /// bezogen. Bei Tempo null steht beides auf 0, und uebrig bleibt
        /// genau der alte Standclip.
        ///
        /// FreeformDirectional2D und nicht Simple: Simple verlangt
        /// hoechstens einen Clip je Richtung und verteilt alles
        /// gleichmaessig im Kreis. Freeform nimmt die Mitte als eigenen
        /// Punkt, und genau die brauchen wir - zwischen Stehen und
        /// Gehen soll weich geblendet werden, nicht umgeschaltet.
        ///
        /// Die Abspielraten sind gerechnet, nicht gewaehlt: jeder Clip
        /// laeuft so, dass sein Zyklus genauso lange dauert wie der
        /// Gehzyklus der Grundebene bei Gehtempo. Das muss sein, weil
        /// die Beine aus der Grundebene kommen und der Oberkoerper von
        /// hier. Dauern die Zyklen verschieden lang, wandert der
        /// Oberkoerper gegen die Schritte - die Figur wippt gegen ihre
        /// eigenen Beine. Wer einen Clip austauscht, braucht nichts
        /// nachzutragen; die Rate faellt aus seiner Laenge.
        ///
        /// Was dabei nicht stimmt und auch nicht zu beheben ist, solange
        /// die Beine aus einer Ebene kommen, die von der Richtung nichts
        /// weiss: die Beine laufen immer vorwaerts. Wer seitwaerts
        /// zielt, bewegt den Oberkoerper seitwaerts und die Beine
        /// geradeaus. Dafuer braeuchte auch die Grundebene einen
        /// Richtungsbaum - das ist ein eigener Umbau.
        /// </summary>
        static BlendTree Zielbaum(AnimatorController ac,
                                  Dictionary<string, AnimationClip> clips,
                                  string name)
        {
            var bt = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "Seitwaerts",
                blendParameterY = "Vorwaerts",
            };
            AssetDatabase.AddObjectToAsset(bt, ac);

            // So lange dauert ein Gehzyklus der Grundebene, wenn die
            // Figur im Anschlag laeuft.
            float zyklus = clips["Gehen"].length / RateGehen;

            var teile = new (string clip, Vector2 wo)[]
            {
                ("WaffeZielen",      new Vector2( 0f,  0f)),
                ("WaffeGehen",       new Vector2( 0f,  1f)),
                ("WaffeRueckwaerts", new Vector2( 0f, -1f)),
                ("WaffeRechts",      new Vector2( 1f,  0f)),
                ("WaffeLinks",       new Vector2(-1f,  0f)),
            };
            foreach (var t in teile) bt.AddChild(clips[t.clip], t.wo);

            var kinder = bt.children;
            for (int i = 0; i < kinder.Length; i++)
            {
                kinder[i].position = teile[i].wo;
                // Der Standclip behaelt sein Tempo: er hat keinen
                // Schritt, den man treffen koennte.
                kinder[i].timeScale = teile[i].wo == Vector2.zero
                    ? 1f
                    : clips[teile[i].clip].length / zyklus;
            }
            bt.children = kinder;
            return bt;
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

        // Die Mixamo-Clips (Animationen/Mixamo) werden nicht mehr benutzt.
        // Sie lagen eine Weile ueber den Clips aus figur.fbx; seit die
        // Animationen in figur_bewegung.py fuer genau diese Figur gerechnet
        // werden, sind die eigenen besser - Fuesse am Boden, Zehen, kein
        // Umrechnen von einer fremden Figur. Die Dateien bleiben liegen.

        static BlendTree Baum(AnimatorController ac, string name, string parameter,
                              params (AnimationClip clip, float schwelle,
                                      float rate)[] teile)
        {
            var bt = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.Simple1D,
                blendParameter = parameter,
                // Ohne das verteilt Unity die Schwellen gleichmaessig auf
                // 0 bis 1 und wirft die gemessenen Werte weg. Dann lief bei
                // 1 m/s schon der Sprint, und Gehen kam nie vor.
                useAutomaticThresholds = false,
            };
            AssetDatabase.AddObjectToAsset(bt, ac);

            foreach (var t in teile) bt.AddChild(t.clip, t.schwelle);

            var kinder = bt.children;
            for (int i = 0; i < kinder.Length; i++)
            {
                kinder[i].threshold = teile[i].schwelle;
                // Die Abspielrate gehoert an das einzelne Kind, nicht an
                // den Zustand: sonst liefe auch Stehen und Sprinten
                // schneller, und die sind richtig, wie sie sind.
                kinder[i].timeScale = teile[i].rate;
            }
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

        // ---- Bausteine fuer die Grundebene

        static void AddFloat(AnimatorController ac, string name, float wert)
        {
            ac.AddParameter(new AnimatorControllerParameter
            {
                name = name,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = wert,
            });
        }

        static AnimatorState Zustand(AnimatorStateMachine sm, string name, Motion motion,
                                     bool spiegeln = false)
        {
            var z = sm.AddState(name);
            z.motion = motion;
            z.iKOnFeet = true;
            if (spiegeln)
            {
                z.mirrorParameterActive = true;
                z.mirrorParameter = "Spiegeln";
            }
            return z;
        }

        struct Bedingung
        {
            public AnimatorConditionMode art;
            public float wert;
            public string parameter;
        }

        static Bedingung Wenn(string p, bool w) => new Bedingung
        { art = w ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, parameter = p };
        static Bedingung Ausloeser(string p) => new Bedingung
        { art = AnimatorConditionMode.If, parameter = p };
        static Bedingung Groesser(string p, float w) => new Bedingung
        { art = AnimatorConditionMode.Greater, wert = w, parameter = p };
        static Bedingung Kleiner(string p, float w) => new Bedingung
        { art = AnimatorConditionMode.Less, wert = w, parameter = p };

        static void Weg(AnimatorState von, AnimatorState nach, float dauer,
                        params Bedingung[] bedingungen)
        {
            var t = von.AddTransition(nach);
            t.hasExitTime = false;
            t.duration = dauer;
            foreach (var b in bedingungen) t.AddCondition(b.art, b.wert, b.parameter);
        }

        /// <summary>
        /// Ein einmaliger Clip laeuft aus und geht in den Stand. Das
        /// Ueberblenden beginnt so, dass es mit dem Clip endet, und der
        /// Stand faengt vorn an - genau dort, wo Pausen, Landen und
        /// Abbremsen aufhoeren.
        /// </summary>
        static void Ende(AnimatorState von, AnimatorState nach, float dauer)
        {
            var t = von.AddTransition(nach);
            t.hasExitTime = true;
            float laenge = von.motion is AnimationClip c ? c.length
                         : von.motion is BlendTree b ? LaengsterClip(b) : 1f;
            t.exitTime = Mathf.Clamp01((laenge - dauer) / Mathf.Max(laenge, 0.01f));
            t.duration = dauer;
            t.offset = 0f;
        }

        static float LaengsterClip(BlendTree b)
        {
            float l = 0f;
            foreach (var k in b.children)
                if (k.motion is AnimationClip c) l = Mathf.Max(l, c.length);
            return l;
        }

        /// <summary>
        /// Wann das Anlaufen in den Gang ueberblendet: dort, wo im Clip die
        /// Ferse aufsetzt. Danach laeuft der Clip noch 0,1 s als Gang weiter,
        /// genau so lange, wie das Ueberblenden dauert.
        /// </summary>
        static float AnlaufUeberblenden(AnimationClip anlauf)
        {
            const float nach = 0.10f;
            return Mathf.Clamp01((anlauf.length - nach) / anlauf.length);
        }
    }
}
