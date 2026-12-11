using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Stimmen fuer getroffene Figuren (RioSchreie), beide Quellen CC0:
    ///  - "Hurt Sound Effects" (EZduzziteh), hurt_01..06.mp3 -> Aua_n.mp3
    ///    https://opengameart.org/content/hurt-sound-effects
    ///  - "grunts of male death and pain" (thebardofblasphemy),
    ///    "death pain grunts.wav" -> kurze Laute als Schmerz_n.wav, lange
    ///    als Tod_n.wav. https://opengameart.org/comment/3008
    ///
    /// Die Abschnitte der WAV sind per Pegel gefunden (Laut ueber 6 Prozent
    /// der Spitze, 0,24 s Ruhe trennt); ganz leise Stellen fehlen. Je Laut
    /// 30 ms Vorlauf, 120 ms Nachlauf, weich ein- und ausgeblendet, gleich
    /// laut gemacht.
    ///
    /// Tools → Rio → Treffer-Schreie einbauen: Ordner mit den geladenen
    /// Dateien waehlen. Schneidet, setzt den Import (Mono, Vorbis, 3D) und
    /// traegt alles in RioKampfMittel (schmerz, tod) ein.
    /// </summary>
    public static class RioSchreiWerkzeug
    {
        const string Ziel = "Assets/RioKampf/Klaenge/Schreie";
        const string MittelPfad = "Assets/RioKampf/Resources/RioKampfMittel.asset";
        const int Rate = 48000;

        // Sekunden in "death pain grunts.wav"
        static readonly Vector2[] Schmerz =
        {
            new Vector2(6.96f, 7.32f), new Vector2(8.38f, 9.06f), new Vector2(27.60f, 28.42f), new Vector2(29.86f, 30.26f),
            new Vector2(31.54f, 32.46f), new Vector2(40.42f, 40.98f), new Vector2(44.96f, 45.80f),
        };
        static readonly Vector2[] Tod =
        {
            new Vector2(0.52f, 1.78f), new Vector2(3.98f, 6.02f), new Vector2(14.46f, 15.98f), new Vector2(20.42f, 21.54f),
            new Vector2(23.88f, 25.62f), new Vector2(35.98f, 37.14f), new Vector2(47.40f, 48.72f),
        };

        [MenuItem("Tools/Rio/Treffer-Schreie einbauen...", priority = 72)]
        static void Menue()
        {
            string ordner = EditorUtility.OpenFolderPanel("Ordner mit hurt_0n.mp3 und 'death pain grunts.wav' (CC0)", "", "");
            if (string.IsNullOrEmpty(ordner)) return;
            Debug.Log("[Rio] " + Einbauen(ordner));
        }

        /// <summary>Schneiden, kopieren, importieren, eintragen. Mehrfach ausfuehrbar.</summary>
        public static string Einbauen(string quelle)
        {
            var bericht = new StringBuilder("Treffer-Schreie:\n");
            Directory.CreateDirectory(Ziel);
            foreach (var alt in Directory.GetFiles(Ziel))
                if (alt.EndsWith(".wav") || alt.EndsWith(".mp3")) { File.Delete(alt); File.Delete(alt + ".meta"); }

            // Aua: die mp3 so, wie sie sind (hurt_01_0 ist ein Doppel von hurt_01)
            int aua = 0;
            for (int i = 1; i <= 6; i++)
            {
                string q = Path.Combine(quelle, "hurt_0" + i + ".mp3");
                if (!File.Exists(q)) { bericht.Append("  FEHLT: hurt_0" + i + ".mp3\n"); continue; }
                File.Copy(q, Ziel + "/Aua_" + (++aua) + ".mp3", true);
            }

            string wav = Path.Combine(quelle, "death_pain_grunts.wav");
            if (!File.Exists(wav)) wav = Path.Combine(quelle, "death pain grunts.wav");
            int schmerz = 0, tod = 0;
            if (File.Exists(wav))
            {
                var x = RioWaffenKlangWerkzeug.Mono48k(wav);
                foreach (var a in Schmerz) Schreiben(x, a, Ziel + "/Schmerz_" + (++schmerz) + ".wav");
                foreach (var a in Tod) Schreiben(x, a, Ziel + "/Tod_" + (++tod) + ".wav");
            }
            else bericht.Append("  FEHLT: death pain grunts.wav\n");

            File.WriteAllText(Ziel + "/LIZENZ.txt",
                "Treffer-Schreie, beide CC0 (keine Rechte vorbehalten, keine Namensnennung noetig):\n" +
                "Aua_n.mp3: \"Hurt Sound Effects\" von EZduzziteh, https://opengameart.org/content/hurt-sound-effects\n" +
                "Schmerz_n.wav, Tod_n.wav: \"grunts of male death and pain\" von thebardofblasphemy,\n" +
                "  https://opengameart.org/comment/3008 (Datei \"death pain grunts.wav\")\n" +
                "Geschnitten mit Tools/Rio/Treffer-Schreie einbauen (Mono, 48 kHz).\n");
            AssetDatabase.Refresh();

            // Import: Mono, Vorbis, beim Laden entpackt (kurz)
            var alle = new List<string>(Directory.GetFiles(Ziel, "*.wav"));
            alle.AddRange(Directory.GetFiles(Ziel, "*.mp3"));
            foreach (var pfad in alle)
            {
                var imp = AssetImporter.GetAtPath(pfad.Replace('\\', '/')) as AudioImporter;
                if (imp == null) continue;
                imp.forceToMono = true;
                var s = imp.defaultSampleSettings;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }

            var mittel = AssetDatabase.LoadAssetAtPath<RioKampfMittel>(MittelPfad);
            if (mittel == null) return bericht.Append("  FEHLT: " + MittelPfad).ToString();
            var schmerzListe = new List<AudioClip>();
            for (int i = 1; i <= aua; i++) Laden(schmerzListe, Ziel + "/Aua_" + i + ".mp3");
            for (int i = 1; i <= schmerz; i++) Laden(schmerzListe, Ziel + "/Schmerz_" + i + ".wav");
            var todListe = new List<AudioClip>();
            for (int i = 1; i <= tod; i++) Laden(todListe, Ziel + "/Tod_" + i + ".wav");
            mittel.schmerz = schmerzListe.ToArray();
            mittel.tod = todListe.ToArray();
            EditorUtility.SetDirty(mittel);
            AssetDatabase.SaveAssets();
            return bericht.Append("  " + mittel.schmerz.Length + " Schmerzlaute (" + aua + " Aua, " + schmerz + " Stoehnen), "
                                  + mittel.tod.Length + " Todesschreie -> RioKampfMittel").ToString();
        }

        static void Laden(List<AudioClip> liste, string pfad)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(pfad);
            if (c != null) liste.Add(c);
        }

        static void Schreiben(float[] x, Vector2 abschnitt, string pfad)
        {
            int von = Mathf.Max(0, Mathf.RoundToInt((abschnitt.x - 0.03f) * Rate));
            int bis = Mathf.Min(x.Length, Mathf.RoundToInt((abschnitt.y + 0.12f) * Rate));
            var s = new float[Mathf.Max(1, bis - von)];
            float m = 1e-4f;
            for (int i = 0; i < s.Length; i++) { s[i] = x[von + i]; m = Mathf.Max(m, Mathf.Abs(s[i])); }
            int ein = Mathf.Min(s.Length, Mathf.RoundToInt(0.008f * Rate));
            int aus = Mathf.Min(s.Length, Mathf.RoundToInt(0.08f * Rate));
            for (int i = 0; i < s.Length; i++)
            {
                float g = 0.89f / m;
                if (i < ein) g *= i / (float)ein;
                int rest = s.Length - 1 - i;
                if (rest < aus) g *= rest / (float)aus;
                s[i] *= g;
            }
            RioWaffenKlangWerkzeug.WavSchreiben(pfad, s);
        }
    }
}
