using System.Collections.Generic;
using System.IO;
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
        //
        // Gemessen an den Mixamo-Clips mit Tools / Rio / Mixamo-Tempo
        // messen. Wer eine Animation austauscht, laesst den Punkt laufen
        // und traegt die Zahlen hier und in BlockCharacterController
        // nach - an beiden Stellen, sonst blendet der Controller bei
        // einem Tempo, das die Steuerung nie fahrt.
        // Der Gehzyklus wird schneller abgespielt als aufgenommen.
        //
        // "Unarmed Walk Forward" reist mit 1,06 m/s - ein Schlendern.
        // Fuer ein Spiel ist das zu langsam, und zwar an beidem: die
        // Figur kriecht, und die Animation wirkt zaeh. Beides haengt
        // zusammen, also wird beides zusammen geaendert: der Clip laeuft
        // mit RateGehen schneller, und das Gehtempo ist genau sein
        // Reisetempo mal dieser Rate. Nur so bleiben die Fuesse am
        // Boden. Wer hier dreht, dreht auch walkSpeed in
        // BlockCharacterController mit.
        public const float RateGehen = 1.60f;
        const float TempoGehen = 1.06f * RateGehen;   // 1,70 m/s
        const float TempoSprint = 4.40f;
        const float TempoHockengang = 1.43f;

        [MenuItem("Tools/Rio/Figur-Controller bauen", priority = 41)]
        public static void Bauen()
        {
            var clips = ClipsLesen();
            foreach (var n in new[] { "Stehen", "Gehen", "Sprinten", "Springen",
                                      "Ducken", "DuckenGehen",
                                      "WaffeHalten", "WaffeZielen", "WaffeNachladen",
                                      "WaffeSchiessen", "WaffeSchiessenHueft",
                                      "WaffeGehen", "WaffeRueckwaerts",
                                      "WaffeLinks", "WaffeRechts" })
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
            // Die Laufrichtung im Bezug der Figur, auf das Gehtempo
            // bezogen: 1 ist volle Fahrt voraus, -1 rueckwaerts, und
            // Seitwaerts entsprechend nach rechts und links. Nur im
            // Anschlag gebraucht - dort laeuft die Figur seit- und
            // rueckwaerts, waehrend sie nach vorne schaut.
            ac.AddParameter("Vorwaerts", AnimatorControllerParameterType.Float);
            ac.AddParameter("Seitwaerts", AnimatorControllerParameterType.Float);
            ac.AddParameter("Nachladen", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Schiessen", AnimatorControllerParameterType.Trigger);

            var sm = ac.layers[0].stateMachine;

            var bewegung = sm.AddState("Bewegung");
            bewegung.motion = Baum(ac, "Bewegung",
                (clips["Stehen"], 0f, 1f),
                (clips["Gehen"], TempoGehen, RateGehen),
                (clips["Sprinten"], TempoSprint, 1f));

            var ducken = sm.AddState("Ducken");
            ducken.motion = Baum(ac, "Ducken",
                (clips["Ducken"], 0f, 1f),
                (clips["DuckenGehen"], TempoHockengang, 1f));

            var springen = sm.AddState("Springen");
            springen.motion = clips["Springen"];

            sm.defaultState = bewegung;

            // Foot IK: die Fuesse dorthin, wo sie im Clip stehen.
            //
            // Die Clips kommen von Mixamos Testfigur, und Unity rechnet sie
            // ueber die Muskelwinkel auf unsere Figur um. Winkel stimmen
            // danach, Fusspositionen nicht: andere Bein- und Fusslaengen,
            // und vor allem keine Zehenknochen. Beim Abrollen kippte
            // deshalb der ganze Fuss samt Flip-Flop um den Knoechel, und
            // die Sohlenspitze stak bis zu 9 cm im Boden; beim Sprinten
            // 11 cm. Foot IK setzt das Fussgelenk auf das Ziel, das der
            // Clip fuer Mixamos Fuss mitbringt, und biegt das Knie passend.
            bewegung.iKOnFeet = true;
            ducken.iKOnFeet = true;
            springen.iKOnFeet = true;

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
                    + "Dazu die Oberkoerper-Ebenen Waffe und WaffeLinks mit Halten, Zielen "
                    + "und Nachladen. Das Zielen mischt jetzt ueber vier Richtungen.");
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

            MixamoDazu(gefunden);
            return gefunden;
        }

        /// <summary>
        /// Legt die Mixamo-Clips ueber die aus der FBX.
        ///
        /// Die Reihenfolge ist Absicht: was aus Mixamo kommt, gewinnt.
        /// Die Animationen in figur.fbx stammen aus unserem eigenen
        /// Blender-Generator und waren immer nur ein Platzhalter - sie
        /// bleiben als Rueckfall stehen, damit der Controller auch dann
        /// baut, wenn eine Mixamo-Datei fehlt. Genau das ist bei
        /// WaffeSchiessenHueft der Fall: einen Hueftschuss fuehrt Mixamo
        /// nicht.
        ///
        /// Der Dateiname ist der Clipname, dafuer sorgt
        /// RioMixamoImport. Ein Clip heisst hier also genauso wie dort.
        /// </summary>
        static void MixamoDazu(Dictionary<string, AnimationClip> gefunden)
        {
            string ordner = RioMixamoImport.Ordner;
            if (!Directory.Exists(ordner)) return;

            foreach (var datei in Directory.GetFiles(ordner, "*.fbx"))
            {
                string pfad = datei.Replace('\\', '/');
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(pfad))
                {
                    if (!(o is AnimationClip c)) continue;
                    if (c.name.StartsWith("__")) continue;
                    gefunden[c.name] = c;
                }
            }
        }

        static BlendTree Baum(AnimatorController ac, string name,
                              params (AnimationClip clip, float schwelle,
                                      float rate)[] teile)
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
