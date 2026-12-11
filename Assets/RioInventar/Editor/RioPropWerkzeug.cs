using UnityEditor;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// Baut die Hand-Props als Prefabs (Assets/RioInventar/Props) und
    /// traegt sie in RioInventarDaten ein: Spritze (Heal), Pillendose
    /// (Pillen), Chick, Zigarre.
    ///
    /// Jedes Prefab hat am Wurzelobjekt einen RioHaltegriff. Sein Ursprung
    /// ist der Griffpunkt. Spritze und Dose: die Handmitte der Figur,
    /// gemessen am Mesh (ohne die Waffen-Meshes, die auch am Hand-Knochen
    /// haengen), das Prop laengs der Handachse (Handgelenk -> Handmitte),
    /// es beginnt in der Faust. Chick und Zigarre: quer zwischen Zeige- und
    /// Mittelfinger, der Filter zeigt zur Handflaeche (Hand -Z). So sitzt
    /// alles sichtbar in der Hand statt davor zu schweben. Die Masse passen
    /// zu den gerechneten Konsum-Posen (RioKonsumWerkzeug): Nadelspitze
    /// 0,21 m und Dosenoeffnung 0,165 m vor der Handmitte, Filter 0,05 m
    /// vor dem Fingergriff.
    ///
    /// Vorhandene Prefabs werden ersetzt, ihre Griffwerte bleiben erhalten
    /// (im Fenster "Griff einstellen" gespeicherte Werte gehen nicht verloren).
    /// </summary>
    public static class RioPropWerkzeug
    {
        const string Ordner = "Assets/RioInventar/Props";
        const string MatOrdner = Ordner + "/Materialien";

        /// <summary>Handmitte im Hand-Knochen (gemessen am Mesh der Figur).</summary>
        public static readonly Vector3 Handmitte = new Vector3(0.008f, 0.101f, -0.017f);

        /// <summary>Griff zwischen Zeige- und Mittelfinger (Chick, Zigarre).</summary>
        public static readonly Vector3 Fingergriff = new Vector3(0.012f, 0.14f, -0.017f);

        static bool _neuerGriff;

        [MenuItem("Tools/Rio/Props bauen", priority = 41)]
        public static void Bauen() => Bauen(false);

        /// <summary>Wie das Menue; neuerGriff: gespeicherte Griffwerte durch die gerechneten ersetzen.</summary>
        public static void Bauen(bool neuerGriff)
        {
            _neuerGriff = neuerGriff;
            if (!AssetDatabase.IsValidFolder(Ordner)) AssetDatabase.CreateFolder("Assets/RioInventar", "Props");
            if (!AssetDatabase.IsValidFolder(MatOrdner)) AssetDatabase.CreateFolder(Ordner, "Materialien");

            var weiss = Mat("Prop_Weiss", new Color(0.93f, 0.94f, 0.93f), 0.55f);
            var gruen = Mat("Prop_Fluessig", new Color(0.43f, 0.72f, 0.37f), 0.8f, 0f, new Color(0.08f, 0.16f, 0.06f));
            var braun = Mat("Prop_Braun", new Color(0.35f, 0.24f, 0.17f), 0.3f);
            var metall = Mat("Prop_Metall", new Color(0.8f, 0.82f, 0.85f), 0.85f, 1f);
            var bernstein = Mat("Prop_Bernstein", new Color(0.62f, 0.34f, 0.1f), 0.75f);
            var etikett = Mat("Prop_Etikett", new Color(0.85f, 0.78f, 0.63f), 0.15f);
            var papier = Mat("Prop_Papier", new Color(0.95f, 0.94f, 0.9f), 0.1f);
            var filter = Mat("Prop_Filter", new Color(0.78f, 0.55f, 0.3f), 0.15f);
            var glut = Mat("Prop_Glut", new Color(0.45f, 0.12f, 0.05f), 0.2f, 0f, new Color(1.6f, 0.45f, 0.08f));
            var tabak = Mat("Prop_Zigarre", new Color(0.27f, 0.16f, 0.09f), 0.25f);
            var band = Mat("Prop_Band", new Color(0.72f, 0.12f, 0.1f), 0.5f);
            var gold = Mat("Prop_Gold", new Color(0.86f, 0.68f, 0.3f), 0.8f, 1f);

            var d = Resources.Load<RioInventarDaten>("RioInventarDaten");

            // Spritze: Kolben in der Faust, Zylinder mit gruener Fuellung, Nadel vorne (Spitze 0,21 m)
            d.heal.prop = Prefab("Prop_Spritze", false,
                (-0.004f, 0.008f, 0.024f, braun),        // Daumenplatte
                (0.004f, 0.034f, 0.006f, weiss),          // Kolbenstange
                (0.034f, 0.06f, 0.024f, weiss),           // Zylinder hinten
                (0.06f, 0.125f, 0.0242f, gruen),          // Fuellung (gruen sichtbar)
                (0.125f, 0.14f, 0.024f, weiss),           // Zylinder vorne
                (0.14f, 0.155f, 0.03f, weiss),            // Griffkragen
                (0.172f, 0.184f, 0.008f, metall),         // Konus
                (0.184f, 0.21f, 0.0024f, metall));        // Nadel

            // Pillendose: Bernstein, Etikett, weisser Deckel; Oeffnung 0,165 m vor der Handmitte
            d.pillen.prop = Prefab("Prop_Pillendose", false,
                (0.02f, 0.15f, 0.046f, bernstein),
                (0.055f, 0.115f, 0.0468f, etikett),
                (0.15f, 0.168f, 0.05f, weiss));

            // Chick: quer zwischen den Fingern, Glut hinter der Hand, Filter 5 cm vor dem Griff
            d.chick.prop = Prefab("Prop_Chick", true,
                (-0.042f, -0.037f, 0.0095f, glut),
                (-0.037f, 0.027f, 0.009f, papier),
                (0.027f, 0.05f, 0.0092f, filter));

            // Zigarre: dick, braun, Bauchbinde; Mundende 5 cm vor dem Griff
            d.zigarre.prop = Prefab("Prop_Zigarre", true,
                (-0.075f, -0.068f, 0.019f, glut),
                (-0.068f, 0.05f, 0.018f, tabak),
                (0.018f, 0.032f, 0.0186f, band),
                (0.0295f, 0.0325f, 0.0188f, gold));

            EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssets();
            Debug.Log("[Rio] Props gebaut und in RioInventarDaten eingetragen: Spritze, Pillendose, Chick, Zigarre.");
        }

        /// <summary>
        /// Ein Prop aus Zylindern laengs +Y (von, bis in Metern ab dem
        /// Griffpunkt, Durchmesser). quer: zwischen den Fingern statt laengs
        /// der Handachse. Behaelt den Griff eines vorhandenen Prefabs, ausser
        /// neuGriff (Werte ueberschreiben).
        /// </summary>
        static GameObject Prefab(string name, bool quer, params (float von, float bis, float dicke, Material mat)[] teile)
        {
            string pfad = Ordner + "/" + name + ".prefab";
            var alt = AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
            var altGriff = alt != null ? alt.GetComponent<RioHaltegriff>() : null;

            var wurzel = new GameObject(name);
            var griff = wurzel.AddComponent<RioHaltegriff>();
            if (altGriff != null && !_neuerGriff)
            {
                griff.hand = altGriff.hand;
                griff.position = altGriff.position;
                griff.drehung = altGriff.drehung;
                griff.skala = altGriff.skala;
            }
            else
            {
                griff.hand = RioHaltegriff.Hand.Rechts;
                griff.skala = 1f;
                if (quer)
                {
                    // Quer durch die Finger, +Y (Filter) zur Handflaeche
                    griff.position = Fingergriff;
                    griff.drehung = Quaternion.FromToRotation(Vector3.up, Vector3.back).eulerAngles;
                }
                else
                {
                    // Laengs der Handachse: Handgelenk -> Handmitte
                    griff.position = Handmitte;
                    griff.drehung = Quaternion.FromToRotation(Vector3.up, Handmitte.normalized).eulerAngles;
                }
            }

            int i = 0;
            foreach (var t in teile)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                g.name = name.Replace("Prop_", "") + "_" + (i++);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(wurzel.transform, false);
                // Der Unity-Zylinder ist 2 m hoch und 1 m dick
                g.transform.localPosition = new Vector3(0f, (t.von + t.bis) * 0.5f, 0f);
                g.transform.localScale = new Vector3(t.dicke, (t.bis - t.von) * 0.5f, t.dicke);
                var r = g.GetComponent<MeshRenderer>();
                r.sharedMaterial = t.mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var pf = PrefabUtility.SaveAsPrefabAsset(wurzel, pfad);
            Object.DestroyImmediate(wurzel);
            return pf;
        }

        static Material Mat(string name, Color farbe, float glanz, float metall = 0f, Color? leuchten = null)
        {
            string pfad = MatOrdner + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, pfad);
            }
            m.SetColor("_BaseColor", farbe);
            m.SetFloat("_Smoothness", glanz);
            m.SetFloat("_Metallic", metall);
            if (leuchten.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", leuchten.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
