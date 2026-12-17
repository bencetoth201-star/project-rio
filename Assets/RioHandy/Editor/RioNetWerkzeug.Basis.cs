using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rio.Handy.EditorTools
{
    public static partial class RioNetWerkzeug
    {
        /// <summary>
        /// Tools → Rio → Handy → Basis-Apps neu bauen: die Prefabs von Nachrichten,
        /// Kontakte, Karte, Kamera, Galerie, Einstellungen und Anruf aus dem Code,
        /// z. B. nach geaenderten Texten. Anders als „Formen und App-Prefabs neu
        /// bauen“ bleiben Reihenfolge, Farben und Symbole im Homescreen; nur die
        /// Verweise auf die neuen Prefabs werden eingetragen.
        /// </summary>
        [MenuItem("Tools/Rio/Handy/Basis-Apps neu bauen (Homescreen bleibt)")]
        public static void BasisMenue() => Debug.Log("[Rio] " + BasisAppsBauen());

        public static string BasisAppsBauen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Geht nur ausserhalb des Play-Modus.";
            var m = AssetDatabase.LoadAssetAtPath<RioHandyMittel>(Resourcen + "/" + RioHandyMittel.Name + ".asset");
            if (m == null) return "RioHandyMittel fehlt: erst „Alles einrichten“.";
            const string ordner = Wurzel + "/Prefabs";
            var aktiv = SceneManager.GetActiveScene();
            Scene werkbank = default;
            int n = 0;
            try
            {
                // Leere Zusatzszene, damit nichts in der offenen Szene landet
                werkbank = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(werkbank);
                var bau = new RioHandyBau(m);
                foreach (var v in RioHandyVorlagen.Apps)
                {
                    string pfad = ordner + "/App_" + v.name + ".prefab";
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(pfad) == null) continue;
                    var app = v.bauen(bau);
                    var prefab = PrefabUtility.SaveAsPrefabAsset(app.gameObject, pfad).GetComponent<RioHandyApp>();
                    Object.DestroyImmediate(app.gameObject);
                    n++;
                    if (m.apps == null) continue;
                    foreach (var e in m.apps)
                        if (e != null && e.name == v.name) e.prefab = prefab;
                }
                var anruf = RioHandyAnruf.Bauen(bau);
                m.anruf = PrefabUtility.SaveAsPrefabAsset(anruf.gameObject, ordner + "/Anruf.prefab").GetComponent<RioHandyApp>();
                Object.DestroyImmediate(anruf.gameObject);
                n++;
            }
            finally
            {
                if (werkbank.IsValid())
                {
                    if (aktiv.IsValid()) SceneManager.SetActiveScene(aktiv);
                    EditorSceneManager.CloseScene(werkbank, true);
                }
            }
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return n + " Prefabs neu gebaut, Homescreen unveraendert.";
        }
    }
}
