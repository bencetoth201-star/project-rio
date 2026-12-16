using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// Tools → Rio → Griff einstellen: Griffposition der Hand-Props
    /// justieren und speichern.
    ///
    /// Im Play Mode: Prop waehlen, "In die Hand" haengt es ueber den
    /// RioHalter an die Figur (bleibt, bis "Aus der Hand"). Hand, Lage,
    /// Drehung und Groesse wirken sofort; die Gizmo-Achsen in der Szene
    /// zeigen den Griffpunkt (rot Daumenseite, gruen Finger, blau Dicke).
    /// "Ins Prefab speichern" schreibt die Werte ins Prop-Prefab - Werte
    /// aus dem Play Mode gehen so nicht verloren. Ausserhalb des Play
    /// Mode bearbeitet das Fenster die Prefabs direkt.
    /// </summary>
    public class RioGriffFenster : EditorWindow
    {
        int _wahl;
        Vector2 _rollen;

        [MenuItem("Tools/Rio/Griff einstellen", priority = 41)]
        static void Oeffnen() => GetWindow<RioGriffFenster>("Griff einstellen").Show();

        static List<(string name, GameObject prefab)> Props()
        {
            var l = new List<(string, GameObject)>();
            var d = Resources.Load<RioInventarDaten>("RioInventarDaten");
            if (d == null) return l;
            foreach (var g in RioInventar.Gueter)
            {
                var w = d.Von(g);
                if (w.prop != null) l.Add((w.name + "  (" + w.prop.name + ")", w.prop));
            }
            return l;
        }

        void OnInspectorUpdate() => Repaint();

        void OnGUI()
        {
            var props = Props();
            if (props.Count == 0)
            {
                EditorGUILayout.HelpBox("Keine Props in RioInventarDaten. Erst Tools → Rio → Props bauen.", MessageType.Info);
                return;
            }
            _rollen = EditorGUILayout.BeginScrollView(_rollen);
            var namen = new string[props.Count];
            for (int i = 0; i < namen.Length; i++) namen[i] = props[i].name;
            _wahl = Mathf.Clamp(EditorGUILayout.Popup("Prop", _wahl, namen), 0, props.Count - 1);
            var prefab = props[_wahl].prefab;
            var prefabGriff = prefab.GetComponent<RioHaltegriff>();

            RioHaltegriff griff = prefabGriff;
            var halter = Application.isPlaying ? RioHalter.Spieler : null;
            if (Application.isPlaying)
            {
                if (halter == null)
                {
                    EditorGUILayout.HelpBox("Keine Spielfigur mit RioHalter (erst ein paar Sekunden spielen).", MessageType.Warning);
                    EditorGUILayout.EndScrollView();
                    return;
                }
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("In die Hand", GUILayout.Height(28)))
                {
                    halter.Zeigen(prefab);
                    if (halter.Aktuell != null) Selection.activeGameObject = halter.Aktuell;
                }
                if (GUILayout.Button("Aus der Hand", GUILayout.Height(28))) halter.Ausblenden();
                EditorGUILayout.EndHorizontal();
                bool haelt = halter.Aktuell != null && halter.Aktuell.name == prefab.name;
                if (haelt) griff = halter.Griff;
                else EditorGUILayout.HelpBox("Vorschau: \"In die Hand\". Die Werte unten gelten dann sofort.", MessageType.None);
            }
            else EditorGUILayout.HelpBox("Ausserhalb des Play Mode: Werte gehen direkt ins Prefab. "
                                         + "Zum Ansehen in der Hand den Play Mode starten.", MessageType.None);

            if (griff == null)
            {
                EditorGUILayout.HelpBox("Dem Prefab fehlt RioHaltegriff.", MessageType.Error);
                EditorGUILayout.EndScrollView();
                return;
            }

            EditorGUILayout.Space(6);
            var so = new SerializedObject(griff);
            EditorGUILayout.PropertyField(so.FindProperty("hand"));
            EditorGUILayout.PropertyField(so.FindProperty("position"), new GUIContent("Position (m)"));
            EditorGUILayout.PropertyField(so.FindProperty("drehung"), new GUIContent("Drehung (Grad)"));
            EditorGUILayout.PropertyField(so.FindProperty("skala"), new GUIContent("Groesse"));
            bool geaendert = so.ApplyModifiedProperties();
            if (geaendert && !Application.isPlaying) AssetDatabase.SaveAssets();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Feinschritte", EditorStyles.boldLabel);
            Schritte(griff);

            if (Application.isPlaying && griff != prefabGriff)
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Ins Prefab speichern", GUILayout.Height(30)))
                {
                    Undo.RecordObject(prefabGriff, "Griff speichern");
                    prefabGriff.hand = griff.hand;
                    prefabGriff.position = griff.position;
                    prefabGriff.drehung = griff.drehung;
                    prefabGriff.skala = griff.skala;
                    EditorUtility.SetDirty(prefabGriff);
                    AssetDatabase.SaveAssets();
                    ShowNotification(new GUIContent("Gespeichert: " + prefab.name));
                }
                if (GUILayout.Button("Wie im Prefab", GUILayout.Height(30)))
                {
                    griff.hand = prefabGriff.hand;
                    griff.position = prefabGriff.position;
                    griff.drehung = prefabGriff.drehung;
                    griff.skala = prefabGriff.skala;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.Space(6);
            EditorGUILayout.HelpBox("Im Hand-Knochen: +Y zu den Fingerspitzen, +X zur Daumenseite, -Z Handflaeche. "
                                    + "Handmitte etwa (0,008; 0,111; -0,019).", MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        /// <summary>Knoepfe fuer kleine Schritte: 5 mm und 5 Grad.</summary>
        static void Schritte(RioHaltegriff g)
        {
            void Zeile(string titel, System.Action<int, float> tun)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(titel, GUILayout.Width(70));
                for (int achse = 0; achse < 3; achse++)
                {
                    string n = achse == 0 ? "X" : achse == 1 ? "Y" : "Z";
                    if (GUILayout.Button(n + "-", GUILayout.Width(34))) tun(achse, -1f);
                    if (GUILayout.Button(n + "+", GUILayout.Width(34))) tun(achse, 1f);
                }
                EditorGUILayout.EndHorizontal();
            }
            Zeile("Lage 5 mm", (a, r) =>
            {
                Undo.RecordObject(g, "Griff");
                var p = g.position;
                p[a] += r * 0.005f;
                g.position = p;
                EditorUtility.SetDirty(g);
            });
            Zeile("Dreh 5°", (a, r) =>
            {
                Undo.RecordObject(g, "Griff");
                var d = g.drehung;
                d[a] += r * 5f;
                g.drehung = d;
                EditorUtility.SetDirty(g);
            });
        }
    }
}
