using System.IO;
using UnityEditor;
using UnityEngine;

namespace Rio.Waffenrad.Editor
{
    /// <summary>
    /// Legt die Haltungen an (Assets/Rio/Daten/Waffenrad/Haltungen) und traegt
    /// an den Waffen Haltung, Ankerpunkt und Griffpunkt ein.
    ///
    /// Tools → Rio → Waffenrad → Haltungen einrichten: legt an, was fehlt,
    /// und setzt nur Waffen ohne Haltung. Feinjustiertes bleibt.
    /// Tools → Rio → Waffenrad → Haltungen aus Vorlagen setzen: ueberschreibt.
    /// Tools → Rio → Waffenrad → Sprinthaltungen setzen: nur die Sprint-Pose,
    /// alles andere bleibt.
    ///
    /// Die Werte sind im Editor an der Figur angesehen und nachgestellt
    /// (siehe UEBERGABE.md, Abschnitt Waffenhaltung). Alle Lagen der
    /// Haltungen im System der Brust (x rechts, y oben, z vorn, Meter), alle
    /// Punkte an der Waffe im System der Waffe (x rechts, y oben, z zur
    /// Muendung, Ursprung im Griff).
    /// </summary>
    public static class RioWaffenHaltungWerkzeug
    {
        const string Ordner = "Assets/Rio/Daten/Waffenrad/Haltungen";
        const string WaffenOrdner = "Assets/Rio/Daten/Waffenrad";

        static RioWaffenHaltung.Pose P(Vector3 anker, Vector3 drehung, float rechts, float links,
                                        Vector3 ellR, Vector3 ellL, float brust, float kopf,
                                        Vector3 neigung = default) =>
            new RioWaffenHaltung.Pose
            {
                anker = anker, drehung = drehung, rechteHand = rechts, linkeHand = links,
                ellbogenRechts = ellR, ellbogenLinks = ellL, oberkoerper = brust, kopf = kopf,
                kopfNeigung = neigung,
            };

        static readonly RioWaffenHaltung.Pose Aus = P(Vector3.zero, Vector3.zero, 0f, 0f,
                                                      Vector3.zero, Vector3.zero, 0f, 0f);

        /// <summary>Die Haltungen. Name = Dateiname.</summary>
        static void HaltungFuellen(string name, RioWaffenHaltung h)
        {
            switch (name)
            {
                case "Pistole_Isosceles":
                    h.beschreibung = "Pistole beidhaendig, Isosceles: beide Arme fast gestreckt, Waffe mittig "
                                   + "vor der Nase. Haende aus dem abgenommenen Zielen-Clip, nur der Blick kommt dazu.";
                    h.anschlag = P(Vector3.zero, Vector3.zero, 0f, 0f, Vector3.zero, Vector3.zero, 0f, 0.45f);
                    h.bereit = Aus;
                    h.linkeFinger = new Vector3(0.55f, -0.8f, 0.15f);
                    h.linkeHandflaeche = new Vector3(0.9f, 0.15f, 0.2f);
                    break;
                case "Pistole_Weaver":
                    h.beschreibung = "Pistole beidhaendig, Weaver: Schussarm fast gestreckt, Waffe vor dem "
                                   + "rechten Auge, Stuetzellbogen gebeugt und nach unten (Druck-Zug).";
                    h.anschlag = P(new Vector3(0.06f, 0.22f, 0.58f), new Vector3(0f, -4f, 0f), 1f, 1f,
                                   new Vector3(0.30f, -0.22f, 0.12f), new Vector3(-0.16f, -0.45f, 0.25f), 0.15f, 0.5f);
                    h.bereit = Aus;
                    h.linkeFinger = new Vector3(0.55f, -0.8f, 0.15f);
                    h.linkeHandflaeche = new Vector3(0.9f, 0.15f, 0.2f);
                    break;
                case "Gewehr_Schulter":
                    h.beschreibung = "Langwaffe an der Schulter (Gewehr, MP, Schrot, Scharfschuetze, MG): Schaft "
                                   + "in der Schultertasche, Wange am Schaft, Schussellbogen etwa 45 Grad, "
                                   + "Stuetzhand unter dem Handschutz bzw. an der Pumpe, Ellbogen darunter.";
                    h.anschlag = P(new Vector3(0.12f, 0.16f, 0.08f), Vector3.zero, 1f, 1f,
                                   new Vector3(0.40f, -0.26f, -0.05f), new Vector3(-0.08f, -0.45f, 0.30f), 0.25f, 0.7f,
                                   new Vector3(10f, 0f, -9f));
                    h.bereit = P(new Vector3(0.15f, 0.04f, 0.07f), new Vector3(24f, -12f, 0f), 1f, 1f,
                                 new Vector3(0.40f, -0.30f, -0.12f), new Vector3(-0.12f, -0.45f, 0.20f), 0f, 0f);
                    h.linkeFinger = new Vector3(1f, 0.25f, 0.3f);
                    h.linkeHandflaeche = new Vector3(0.25f, 1f, 0f);
                    break;
                case "Werfer_Schulter":
                    h.beschreibung = "Rohr auf der rechten Schulter, rechte Hand am hinteren, linke am "
                                   + "vorderen Griff.";
                    h.anschlag = P(new Vector3(0.15f, 0.21f, 0.02f), Vector3.zero, 1f, 1f,
                                   new Vector3(0.40f, -0.26f, -0.02f), new Vector3(-0.12f, -0.42f, 0.25f), 0.2f, 0.5f,
                                   new Vector3(4f, 0f, 0f));
                    h.bereit = P(new Vector3(0.16f, 0.06f, 0.04f), new Vector3(18f, -10f, 0f), 1f, 1f,
                                 new Vector3(0.40f, -0.30f, -0.12f), new Vector3(-0.12f, -0.45f, 0.20f), 0f, 0f);
                    h.linkeFinger = new Vector3(1f, -0.15f, -0.2f);
                    h.linkeHandflaeche = new Vector3(0.45f, 0f, 1f);
                    break;
            }
            SprintFuellen(name, h);
        }

        /// <summary>
        /// Sprint-Pose (Bence, 12.12., im Editor an der sprintenden Figur
        /// nachgestellt). Pistolen: gesenkt an der rechten Huefte, Lauf
        /// nach vorn unten, rechte Hand zu 85 % per IK - der Arm pendelt
        /// noch ein wenig mit, der linke frei. Langwaffen: schraeg vor der
        /// Brust (Port Arms), Schaft unten rechts an der Huefte, Lauf zur
        /// linken Schulter, beide Haende an der Waffe. Werfer: quer vor der
        /// Brust wie im Stand - Bereit allein kippte mit dem vorgeneigten
        /// Sprintrumpf nach unten, der Sprengkopf hing am Knie.
        /// </summary>
        static void SprintFuellen(string name, RioWaffenHaltung h)
        {
            switch (name)
            {
                case "Pistole_Isosceles":
                case "Pistole_Weaver":
                    h.sprintEigen = true;
                    h.sprint = P(new Vector3(0.21f, -0.42f, 0.10f), new Vector3(75f, 0f, 0f), 0.85f, 0f,
                                 new Vector3(0.35f, -0.15f, -0.30f), Vector3.zero, 0f, 0f);
                    break;
                case "Gewehr_Schulter":
                    h.sprintEigen = true;
                    h.sprint = P(new Vector3(0.29f, -0.54f, 0.08f), new Vector3(-50f, -60f, 0f), 1f, 1f,
                                 new Vector3(0.35f, -0.35f, -0.05f), new Vector3(-0.30f, -0.40f, 0.10f), 0f, 0f);
                    break;
                case "Werfer_Schulter":
                    h.sprintEigen = true;
                    h.sprint = P(new Vector3(0.16f, 0.06f, 0.06f), new Vector3(-14f, -10f, 0f), 1f, 1f,
                                 new Vector3(0.40f, -0.30f, -0.12f), new Vector3(-0.12f, -0.45f, 0.20f), 0f, 0f);
                    break;
                default:
                    h.sprintEigen = false;
                    h.sprint = Aus;
                    break;
            }
        }

        [MenuItem("Tools/Rio/Waffenrad/Sprinthaltungen setzen")]
        public static void SprintSetzen()
        {
            int n = 0;
            foreach (var name in Haltungen)
            {
                var h = AssetDatabase.LoadAssetAtPath<RioWaffenHaltung>(Ordner + "/" + name + ".asset");
                if (h == null) continue;
                SprintFuellen(name, h);
                EditorUtility.SetDirty(h);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Rio] Sprinthaltungen gesetzt: " + n);
        }

        static readonly string[] Haltungen = { "Pistole_Isosceles", "Pistole_Weaver", "Gewehr_Schulter", "Werfer_Schulter" };

        /// <summary>Je Waffe: Haltung, Ankerpunkt, Griff der Stuetzhand.</summary>
        static readonly (string datei, string haltung, Vector3 anker, Vector3 griffLinks)[] Waffen =
        {
            ("Pistole", "Pistole_Isosceles", Vector3.zero, new Vector3(-0.035f, -0.03f, 0f)),
            ("SchwerePistole", "Pistole_Weaver", Vector3.zero, new Vector3(-0.035f, -0.035f, 0.005f)),
            ("Maschinenpistole", "Gewehr_Schulter", new Vector3(0f, -0.01f, -0.38f), new Vector3(-0.01f, -0.055f, 0.21f)),
            ("Sturmgewehr", "Gewehr_Schulter", new Vector3(0f, -0.02f, -0.37f), new Vector3(-0.01f, -0.04f, 0.27f)),
            ("PumpSchrotflinte", "Gewehr_Schulter", new Vector3(0f, -0.06f, -0.40f), new Vector3(-0.01f, -0.065f, 0.34f)),
            ("Scharfschuetzengewehr", "Gewehr_Schulter", new Vector3(0f, -0.04f, -0.40f), new Vector3(-0.01f, -0.045f, 0.30f)),
            ("Maschinengewehr", "Gewehr_Schulter", new Vector3(0f, -0.03f, -0.40f), new Vector3(-0.01f, -0.05f, 0.33f)),
            ("Raketenwerfer", "Werfer_Schulter", new Vector3(0f, -0.06f, -0.15f), new Vector3(-0.02f, -0.07f, 0.16f)),
        };

        [MenuItem("Tools/Rio/Waffenrad/Haltungen einrichten")]
        public static void Einrichten() => Setzen(false);

        [MenuItem("Tools/Rio/Waffenrad/Haltungen aus Vorlagen setzen")]
        public static void Ueberschreiben()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Haltungen",
                    "Alle Haltungen und die Haltungswerte aller Waffen aus den Vorlagen setzen? "
                  + "Im Inspector Nachgestelltes geht verloren.", "Setzen", "Abbrechen")) return;
            Setzen(true);
        }

        /// <summary>Ohne Rueckfrage, fuer Skripte.</summary>
        public static void Setzen(bool ueberschreiben)
        {
            if (!AssetDatabase.IsValidFolder(Ordner))
                AssetDatabase.CreateFolder(WaffenOrdner, "Haltungen");

            foreach (var name in Haltungen)
            {
                string pfad = Ordner + "/" + name + ".asset";
                var h = AssetDatabase.LoadAssetAtPath<RioWaffenHaltung>(pfad);
                bool neu = h == null;
                if (neu)
                {
                    h = ScriptableObject.CreateInstance<RioWaffenHaltung>();
                    AssetDatabase.CreateAsset(h, pfad);
                }
                if (neu || ueberschreiben)
                {
                    HaltungFuellen(name, h);
                    EditorUtility.SetDirty(h);
                }
            }

            foreach (var w in Waffen)
            {
                var d = AssetDatabase.LoadAssetAtPath<RioWaffenDaten>(WaffenOrdner + "/" + w.datei + ".asset");
                if (d == null) continue;
                if (d.haltung != null && !ueberschreiben) continue;
                d.haltung = AssetDatabase.LoadAssetAtPath<RioWaffenHaltung>(Ordner + "/" + w.haltung + ".asset");
                d.ankerPunkt = w.anker;
                d.griffLinks = w.griffLinks;
                EditorUtility.SetDirty(d);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Rio] Haltungen " + (ueberschreiben ? "aus Vorlagen gesetzt." : "eingerichtet."));
        }
    }
}
