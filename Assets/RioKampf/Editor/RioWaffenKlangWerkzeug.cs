using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Rio.Waffenrad;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace Rio.Kampf
{
    /// <summary>
    /// Waffen-Klaenge aus echten Aufnahmen - je Waffe eine eigene Aufnahme
    /// (eigene Waffe, eigener Ort), keine Synthetik, kein Verbiegen der
    /// Tonhoehe. Quelle: Pixabay (Pixabay Content License, siehe
    /// Assets/RioKampf/Klaenge/Waffen/LIZENZ.txt mit allen Adressen).
    ///
    /// Tools → Rio → Waffen-Klaenge schneiden...: Ordner mit den Aufnahmen
    /// waehlen - die mp3 von Pixabay als WAV (Mono oder Stereo, 48 kHz),
    /// Dateinamen wie in den Plaenen. Je Schuss wird das Stueck von bis
    /// ausgeschnitten, auf Mono gebracht, gleich laut gemacht und
    /// ausgeblendet:
    /// - Einzelfeuer (Pistolen, Sniper, Schrot): Knall = der ganze Schuss
    ///   mit seinem Nachhall, so wie aufgenommen.
    /// - Dauerfeuer (MP, Sturmgewehr, MG): Knall = die ersten SalveHall +
    ///   SalveUeber Sekunden, Hall = der Rest (blendet dort ein, wo der
    ///   Knall ausblendet); zusammen wieder der Schuss. In der Salve kommt
    ///   der Hall hoechstens alle hallAbstand Sekunden - sonst stapelt er
    ///   sich. Schuesse aus einer Salve (bis vor dem naechsten Schuss)
    ///   geben nur einen Knall.
    /// - Mechanik: Pumpen (Schrot) und Kammerverschluss (Sniper), echt
    ///   aufgenommen, kommt mechanikAb nach dem Schuss.
    /// Ergebnis: Assets/RioKampf/Klaenge/Waffen/&lt;Waffe&gt;/Knall_n.wav usw.
    ///
    /// Tools → Rio → Waffen-Klaenge bauen: Mixer Resources/RioMixer mit Gruppe
    /// "Waffen", je Waffe ein RioWaffenKlang (Klang.asset) mit allen Varianten
    /// und der Mischung aus dem Plan (der Plan gilt: Werte im Inspector
    /// werden beim Bauen ueberschrieben), Import (Mono, Knall ADPCM
    /// entpackt, Hall Vorbis), und traegt das Set in die Waffendaten ein.
    /// Mehrfach ausfuehrbar.
    /// </summary>
    public static class RioWaffenKlangWerkzeug
    {
        const string Ziel = "Assets/RioKampf/Klaenge/Waffen";
        const string Daten = "Assets/RioWaffenrad/Daten";
        const string MixerPfad = "Assets/RioKampf/Resources/RioMixer.mixer";
        const int Rate = 48000;
        const float SalveHall = 0.07f;  // Dauerfeuer: hier setzt der Hall ein (s)
        const float SalveUeber = 0.035f; // Ueberblendung Knall -> Hall (s)
        const int MaxVarianten = 6;

        /// <summary>Ein Stueck einer Aufnahme (Sekunden).</summary>
        class Schnitt
        {
            public string datei;
            public float von, bis;
        }

        static Schnitt S(string datei, float von, float bis) => new Schnitt { datei = datei, von = von, bis = bis };

        class Plan
        {
            public string waffe, herkunft;
            public Schnitt[] schuesse;
            public bool salve;               // Dauerfeuer: kurzer Knall plus Hall
            public float laut = 0.8f, hallAbstand = 0.16f, streuung = 0.03f;
            public Schnitt[] mechanik;
            public float mechanikAb = 0.3f, mechanikLaut = 0.5f;
        }

        // laut bleibt unter 1 (die Quelle schneidet bei 1 ab): so ist die
        // Rangfolge MP < Pistole < Sturmgewehr < schwere Pistole/MG < Schrot < Sniper
        static readonly Plan[] Plaene =
        {
            // 9 mm: heller, trockener Knall
            new Plan { waffe = "Pistole", laut = 0.6f,
                       herkunft = "Pistol Shot, Gunshot (Universfield), 9mm pistol shot (freesound_community)",
                       schuesse = new[] { S("pistol-shot-278821.wav", 0.141f, 1.45f),
                                          S("gunshot-352466.wav", 0.085f, 0.75f),
                                          S("9mm-pistol-shot-6349.wav", 0.145f, 1.62f) } },
            // Grosses Kaliber: tiefer Wumms mit langem Nachhall
            new Plan { waffe = "SchwerePistole", laut = 0.82f,
                       herkunft = "Single Gunshot 5.4 / 6.2 HP, Single Pistol Gunshot 3.3 (freesound_community)",
                       schuesse = new[] { S("single-gunshot-54-40780.wav", 0.043f, 1.8f),
                                          S("single-gunshot-62-hp-37188.wav", 0.043f, 2.4f),
                                          S("single-pistol-gunshot-33-37187.wav", 0.043f, 2.0f) } },
            // UZI: kurz und trocken
            new Plan { waffe = "Maschinenpistole", laut = 0.55f, salve = true, hallAbstand = 0.15f,
                       herkunft = "Fully Automatic Pistol (UZI) 080978 / 080996 / 080935 (freesound_community)",
                       schuesse = new[] { S("080978-fully-automatic-pistol-uzi-39778.wav", 0.064f, 1.3f),
                                          S("080996-fully-automatic-pistol-uzi-39774.wav", 0.057f, 0.8f),
                                          S("080935-fully-automatic-pistol-uzi-39775.wav", 0.067f, 1.0f) } },
            // M16: drei Einzelschuesse aus einer Aufnahme
            new Plan { waffe = "Sturmgewehr", laut = 0.7f, salve = true, hallAbstand = 0.17f,
                       herkunft = "M16 Rifle Shots (freesound_community)",
                       schuesse = new[] { S("m16-rifle-shots-105797.wav", 0.069f, 1.79f),
                                          S("m16-rifle-shots-105797.wav", 1.792f, 3.27f),
                                          S("m16-rifle-shots-105797.wav", 3.272f, 5.12f) } },
            // .50: schwerer Einzelschuss, dazu Schuesse aus einer Salve
            // (nur Knall) und deren Ausklang
            new Plan { waffe = "Maschinengewehr", laut = 0.8f, salve = true, hallAbstand = 0.2f,
                       herkunft = "Heavy Machine Gun (.50 Caliber) 072807 / 066496 (freesound_community)",
                       schuesse = new[] { S("072807-heavy-machine-gun-50-caliber-39765.wav", 0.045f, 2.75f),
                                          S("066496-heavy-machine-gun-50-caliber-28243.wav", 0.045f, 0.15f),
                                          S("066496-heavy-machine-gun-50-caliber-28243.wav", 0.148f, 0.275f),
                                          S("066496-heavy-machine-gun-50-caliber-28243.wav", 1.103f, 1.218f),
                                          S("066496-heavy-machine-gun-50-caliber-28243.wav", 1.787f, 3.5f) } },
            // Lauter Knall, langes Grollen, danach der Kammerverschluss der M24
            new Plan { waffe = "Scharfschuetzengewehr", laut = 1f,
                       herkunft = "Sniper Rifle, Sniper Rifle Firing Shot (1), Sniper Rifle M24 071817 (freesound_community)",
                       schuesse = new[] { S("sniper-rifle-5989.wav", 0.069f, 2.55f),
                                          S("sniper-rifle-firing-shot-1-39789.wav", 0.043f, 3.6f),
                                          S("071817-sniper-rifle-m24-sfxmp3-81969.wav", 2.033f, 3.95f) },
                       mechanik = new[] { S("071817-sniper-rifle-m24-sfxmp3-81969.wav", 0.45f, 1.7f) },
                       mechanikAb = 0.3f, mechanikLaut = 0.4f },
            // Fetter Schlag mit Raum, danach Pumpen
            new Plan { waffe = "PumpSchrotflinte", laut = 0.95f,
                       herkunft = "Shotgun Blast (Universfield), Shotgun Firing (3), Shotgun 080902, Pump Action Shotgun (freesound_community)",
                       schuesse = new[] { S("shotgun-blast-352038.wav", 0.326f, 2.9f),
                                          S("shotgun-firing-3-14483.wav", 0.049f, 1.95f),
                                          S("080902-shotgun-39753.wav", 0.043f, 1.88f) },
                       mechanik = new[] { S("pump-action-shotgun-101896.wav", 0.06f, 0.7f),
                                          S("pump-action-shotgun-101896.wav", 1.45f, 2.0f),
                                          S("pump-action-shotgun-101896.wav", 2.86f, 3.55f) },
                       mechanikAb = 0.25f, mechanikLaut = 0.45f },
        };

        // ------------------------------------------------ Schneiden

        [MenuItem("Tools/Rio/Waffen-Klaenge schneiden...", priority = 70)]
        static void SchneidenMenue()
        {
            string pfad = EditorUtility.OpenFolderPanel("Ordner mit den Waffen-Aufnahmen (WAV, 48 kHz, Namen wie im Plan)", "", "");
            if (string.IsNullOrEmpty(pfad)) return;
            Debug.Log("[Rio] " + Schneiden(pfad));
        }

        /// <summary>Alle Waffen aus den Aufnahmen schneiden, dann bauen.</summary>
        public static string Schneiden(string quelle)
        {
            var bericht = new StringBuilder("Waffen-Klaenge geschnitten:\n");
            var gelesen = new Dictionary<string, float[]>();
            var lizenz = new StringBuilder();
            foreach (var p in Plaene)
            {
                string ordner = Ziel + "/" + p.waffe;
                Directory.CreateDirectory(ordner);
                var neu = new HashSet<string>();
                int nk = 0, nh = 0, nm = 0;
                bool fehlt = false;
                foreach (var s in p.schuesse)
                {
                    var voll = Ausschneiden(quelle, s, gelesen, bericht);
                    if (voll == null) { fehlt = true; continue; }
                    if (!p.salve)
                    {
                        Ausblenden(voll, Mathf.Min(voll.Length / 3, Sek(0.4f)), false);
                        Schreiben(ordner, "Knall_", ++nk, voll, neu);
                        continue;
                    }
                    int ende = Sek(SalveHall + SalveUeber);
                    var knall = Stueck(voll, 0, ende);
                    Ausblenden(knall, Sek(SalveUeber), true);
                    Schreiben(ordner, "Knall_", ++nk, knall, neu);
                    // Nur wo danach kein Schuss mehr kommt, ist der Rest ein Ausklang
                    if (voll.Length < ende + Sek(0.3f)) continue;
                    var hall = Stueck(voll, Sek(SalveHall), voll.Length);
                    Einblenden(hall, Sek(SalveUeber), true);
                    Ausblenden(hall, Mathf.Min(hall.Length / 3, Sek(0.4f)), false);
                    Schreiben(ordner, "Hall_", ++nh, hall, neu);
                }
                if (p.mechanik != null)
                    foreach (var s in p.mechanik)
                    {
                        var m = Ausschneiden(quelle, s, gelesen, bericht);
                        if (m == null) { fehlt = true; continue; }
                        Ausblenden(m, Sek(0.05f), false);
                        Schreiben(ordner, "Mechanik_", ++nm, m, neu);
                    }
                if (fehlt) { bericht.Append("  " + p.waffe + ": Aufnahmen fehlen, alte Klaenge bleiben\n"); continue; }
                // Was nicht mehr entsteht (alte Varianten, Koerper), weg
                foreach (var alt in Directory.GetFiles(ordner, "*.wav"))
                {
                    if (neu.Contains(Path.GetFileName(alt))) continue;
                    File.Delete(alt);
                    if (File.Exists(alt + ".meta")) File.Delete(alt + ".meta");
                }
                lizenz.Append("  " + p.waffe + ": " + p.herkunft + "\n");
                bericht.Append("  " + p.waffe + ": " + nk + " Knall, " + nh + " Hall, " + nm + " Mechanik\n");
            }
            File.WriteAllText(Ziel + "/LIZENZ.txt",
                "Waffen-Klaenge: echte Aufnahmen von Pixabay (https://pixabay.com/sound-effects/)\n" +
                "Lizenz: Pixabay Content License (https://pixabay.com/service/license-summary/)\n" +
                "- kostenlos, auch kommerziell, ohne Namensnennung, Bearbeiten erlaubt\n" +
                "- nicht erlaubt: die Klaenge fuer sich allein (als Sound-Paket) weitergeben oder verkaufen\n\n" +
                "Je Waffe:\n" + lizenz +
                "\nSeiten der Aufnahmen (Dateiname im Plan = Ende der Adresse):\n" +
                Seiten() +
                "\nGeschnitten mit Tools/Rio/Waffen-Klaenge schneiden (Mono, 48 kHz, keine Effekte).\n");
            AssetDatabase.Refresh();
            bericht.Append(Bauen());
            return bericht.ToString();
        }

        static string Seiten()
        {
            var alle = new SortedSet<string>();
            foreach (var p in Plaene)
            {
                foreach (var s in p.schuesse) alle.Add(s.datei);
                if (p.mechanik != null) foreach (var s in p.mechanik) alle.Add(s.datei);
            }
            var b = new StringBuilder();
            foreach (var d in alle)
                b.Append("  https://pixabay.com/sound-effects/film-special-effects-" + Path.GetFileNameWithoutExtension(d) + "/\n");
            return b.ToString();
        }

        /// <summary>Stueck von bis, auf Spitze 0,89, 1 ms eingeblendet; null, wenn die Datei fehlt.</summary>
        static float[] Ausschneiden(string quelle, Schnitt s, Dictionary<string, float[]> gelesen, StringBuilder bericht)
        {
            if (!gelesen.TryGetValue(s.datei, out var x))
            {
                string datei = Path.Combine(quelle, s.datei);
                if (!File.Exists(datei)) { bericht.Append("  FEHLT: " + s.datei + "\n"); return null; }
                gelesen[s.datei] = x = Mono48k(datei);
            }
            var stueck = Stueck(x, Sek(s.von), Sek(s.bis));
            Normalisieren(stueck, 0.89f);
            Einblenden(stueck, Sek(0.001f), false);
            return stueck;
        }

        static void Schreiben(string ordner, string anfang, int n, float[] s, HashSet<string> neu)
        {
            string name = anfang + n + ".wav";
            WavSchreiben(ordner + "/" + name, s);
            neu.Add(name);
        }

        static int Sek(float s) => Mathf.RoundToInt(s * Rate);

        static float[] Stueck(float[] x, int von, int bis)
        {
            bis = Mathf.Min(bis, x.Length);
            var s = new float[Mathf.Max(1, bis - von)];
            for (int i = 0; i < s.Length && von + i < x.Length; i++) s[i] = x[von + i];
            return s;
        }

        /// <summary>energie: Sinus/Cosinus (gleich-energetische Ueberblendung), sonst quadratisch.</summary>
        static void Einblenden(float[] s, int n, bool energie)
        {
            n = Mathf.Min(n, s.Length);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                s[i] *= energie ? Mathf.Sin(t * Mathf.PI * 0.5f) : t * t;
            }
        }

        static void Ausblenden(float[] s, int n, bool energie)
        {
            n = Mathf.Min(n, s.Length);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                s[s.Length - n + i] *= energie ? Mathf.Cos(t * Mathf.PI * 0.5f) : (1f - t) * (1f - t);
            }
        }

        static void Normalisieren(float[] s, float ziel)
        {
            float m = 0f;
            foreach (var v in s) m = Mathf.Max(m, Mathf.Abs(v));
            if (m <= 1e-5f) return;
            for (int i = 0; i < s.Length; i++) s[i] *= ziel / m;
        }

        // ------------------------------------------------ WAV lesen und schreiben

        /// <summary>PCM-WAV (16/24/32 Bit, beliebig viele Kanaele) als Mono 48 kHz.</summary>
        internal static float[] Mono48k(string pfad)
        {
            var b = File.ReadAllBytes(pfad);
            if (b.Length < 44 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF" || Encoding.ASCII.GetString(b, 8, 4) != "WAVE")
                throw new Exception("Kein WAV: " + pfad);
            int kanaele = 0, rate = 0, bits = 0, daten = -1, laenge = 0;
            for (int p = 12; p + 8 <= b.Length;)
            {
                string id = Encoding.ASCII.GetString(b, p, 4);
                int groesse = BitConverter.ToInt32(b, p + 4);
                if (id == "fmt ")
                {
                    kanaele = BitConverter.ToInt16(b, p + 10);
                    rate = BitConverter.ToInt32(b, p + 12);
                    bits = BitConverter.ToInt16(b, p + 22);
                }
                else if (id == "data")
                {
                    daten = p + 8;
                    laenge = Mathf.Min(groesse, b.Length - daten);
                    break;
                }
                p += 8 + groesse + (groesse & 1);
            }
            if (daten < 0 || kanaele <= 0 || (bits != 16 && bits != 24 && bits != 32)) throw new Exception("WAV-Format nicht lesbar: " + pfad);
            int bpS = bits / 8, rahmen = laenge / (bpS * kanaele);
            var mono = new float[rahmen];
            for (int i = 0; i < rahmen; i++)
            {
                float summe = 0f;
                for (int k = 0; k < kanaele; k++)
                {
                    int o = daten + (i * kanaele + k) * bpS;
                    float v = bits == 16 ? BitConverter.ToInt16(b, o) / 32768f
                            : bits == 24 ? ((b[o] | (b[o + 1] << 8) | ((sbyte)b[o + 2] << 16)) / 8388608f)
                            : BitConverter.ToInt32(b, o) / 2147483648f;
                    summe += v;
                }
                mono[i] = summe / kanaele;
            }
            if (rate == Rate) return mono;
            // Erst unter die neue Nyquist-Grenze filtern (zweimal Biquad), dann linear umrechnen
            if (rate > Rate) { Biquad(mono, rate, Rate * 0.45f); Biquad(mono, rate, Rate * 0.45f); }
            int n = (int)((long)mono.Length * Rate / rate);
            var aus = new float[n];
            double schritt = rate / (double)Rate;
            for (int i = 0; i < n; i++)
            {
                double q = i * schritt;
                int a = (int)q;
                float t = (float)(q - a);
                aus[i] = a + 1 < mono.Length ? Mathf.Lerp(mono[a], mono[a + 1], t) : mono[Mathf.Min(a, mono.Length - 1)];
            }
            return aus;
        }

        /// <summary>Tiefpass zweiter Ordnung (Butterworth).</summary>
        static void Biquad(float[] s, int rate, float hz)
        {
            double w = 2 * Math.PI * hz / rate, c = Math.Cos(w), al = Math.Sin(w) / (2 * 0.7071);
            double b0 = (1 - c) / 2, b1 = 1 - c, b2 = (1 - c) / 2, a0 = 1 + al, a1 = -2 * c, a2 = 1 - al;
            b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double x0 = s[i], y0 = b0 * x0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x0; y2 = y1; y1 = y0;
                s[i] = (float)y0;
            }
        }

        internal static void WavSchreiben(string pfad, float[] s)
        {
            using (var f = new BinaryWriter(File.Create(pfad)))
            {
                f.Write(Encoding.ASCII.GetBytes("RIFF"));
                f.Write(36 + s.Length * 2);
                f.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                f.Write(16);
                f.Write((short)1);
                f.Write((short)1);
                f.Write(Rate);
                f.Write(Rate * 2);
                f.Write((short)2);
                f.Write((short)16);
                f.Write(Encoding.ASCII.GetBytes("data"));
                f.Write(s.Length * 2);
                foreach (var v in s) f.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
            }
        }

        // ------------------------------------------------ Bauen

        [MenuItem("Tools/Rio/Waffen-Klaenge bauen", priority = 71)]
        static void BauenMenue() => Debug.Log("[Rio] " + Bauen());

        public static string Bauen()
        {
            var bericht = new StringBuilder();
            var mixer = Mixer(bericht);
            foreach (var p in Plaene)
            {
                string ordner = Ziel + "/" + p.waffe;
                if (!AssetDatabase.IsValidFolder(ordner)) continue;
                var knall = Clips(ordner, "Knall_", false);
                if (knall.Length == 0) continue;
                var klangPfad = ordner + "/Klang.asset";
                var k = AssetDatabase.LoadAssetAtPath<RioWaffenKlang>(klangPfad);
                if (k == null)
                {
                    k = ScriptableObject.CreateInstance<RioWaffenKlang>();
                    AssetDatabase.CreateAsset(k, klangPfad);
                }
                // Der Plan gilt bei jedem Bauen (frueher nur beim Anlegen -
                // so kamen geaenderte Werte nie im Spiel an)
                k.tonhoehe = 1f;
                k.streuung = p.streuung;
                k.lautstaerke = p.laut;
                k.knall = knall;
                k.koerper = Clips(ordner, "Koerper_", false);
                k.koerperLaut = k.koerper.Length > 0 ? 0.5f : 0f;
                k.hall = Clips(ordner, "Hall_", true);
                // Knall und Hall sind zusammen der Schuss: gleich laut
                k.hallLaut = p.laut;
                k.hallAb = SalveHall;
                k.hallAbstand = p.hallAbstand;
                k.mechanik = Clips(ordner, "Mechanik_", false);
                k.mechanikAb = p.mechanikAb;
                k.mechanikLaut = p.mechanikLaut;
                EditorUtility.SetDirty(k);

                var d = AssetDatabase.LoadAssetAtPath<RioWaffenDaten>(Daten + "/" + p.waffe + ".asset");
                if (d != null)
                {
                    d.klang = k;
                    EditorUtility.SetDirty(d);
                }
                bericht.Append("  " + p.waffe + ": " + k.knall.Length + " Knall, " + k.hall.Length + " Hall, "
                               + k.mechanik.Length + " Mechanik, laut " + k.lautstaerke + (d != null ? " -> " + d.name : " (Waffendaten fehlen)") + "\n");
            }
            AssetDatabase.SaveAssets();
            return "Waffen-Klaenge gebaut (Mixer " + (mixer != null ? "ok" : "FEHLT") + "):\n" + bericht;
        }

        static AudioClip[] Clips(string ordner, string anfang, bool lang)
        {
            var liste = new List<AudioClip>();
            for (int i = 1; i <= MaxVarianten; i++)
            {
                string pfad = ordner + "/" + anfang + i + ".wav";
                if (!File.Exists(pfad)) continue;
                Import(pfad, lang);
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(pfad);
                if (c != null) liste.Add(c);
            }
            return liste.ToArray();
        }

        /// <summary>Mono; kurze Schichten entpackt (ADPCM, kein Dekodieren beim Schuss), Hall komprimiert.</summary>
        static void Import(string pfad, bool lang)
        {
            var imp = AssetImporter.GetAtPath(pfad) as AudioImporter;
            if (imp == null) return;
            var s = imp.defaultSampleSettings;
            var soll = s;
            soll.loadType = lang ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            soll.compressionFormat = lang ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            soll.quality = 0.6f;
            soll.preloadAudioData = true;
            if (imp.forceToMono && s.loadType == soll.loadType && s.compressionFormat == soll.compressionFormat) return;
            imp.forceToMono = true;
            imp.loadInBackground = false;
            imp.defaultSampleSettings = soll;
            imp.SaveAndReimport();
        }

        /// <summary>
        /// Resources/RioMixer mit Gruppe "Waffen" unter Master. Unity hat dafuer
        /// keine oeffentliche API; es ist dieselbe interne Funktion wie im
        /// Menue Create → Audio Mixer und "+" bei Groups. Klappt das nicht,
        /// steht im Bericht, was von Hand zu tun ist.
        /// </summary>
        static AudioMixer Mixer(StringBuilder bericht)
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPfad);
            try
            {
                // Der Editor-Typ hinter jedem Mixer-Asset (abgeleitet von AudioMixer)
                Type typ = null;
                foreach (var t in TypeCache.GetTypesDerivedFrom<AudioMixer>())
                    if (t.FullName == "UnityEditor.Audio.AudioMixerController") typ = t;
                if (typ == null) throw new Exception("AudioMixerController nicht gefunden");
                const BindingFlags alle = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
                if (mixer == null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(MixerPfad));
                    typ.GetMethod("CreateMixerControllerAtPath", alle).Invoke(null, new object[] { MixerPfad });
                    AssetDatabase.SaveAssets();
                    AssetDatabase.ImportAsset(MixerPfad);
                    mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPfad);
                }
                if (mixer.FindMatchingGroups("Waffen").Length == 0)
                {
                    var gruppe = typ.GetMethod("CreateNewGroup", alle).Invoke(mixer, new object[] { "Waffen", false });
                    var master = typ.GetProperty("masterGroup", alle).GetValue(mixer);
                    typ.GetMethod("AddChildToParent", alle).Invoke(mixer, new[] { gruppe, master });
                    EditorUtility.SetDirty(mixer);
                    AssetDatabase.SaveAssets();
                    // Nur fuer das Mixer-Fenster (Ansicht); ein frischer Mixer hat noch keine - egal
                    try { typ.GetMethod("AddGroupToCurrentView", alle)?.Invoke(mixer, new[] { gruppe }); }
                    catch (Exception) { }
                }
            }
            catch (Exception e)
            {
                bericht.Append("  Mixer nicht automatisch: " + (e.InnerException ?? e).Message + "\n  Von Hand: Rechtsklick in Assets/RioKampf/Resources → Create → Audio Mixer, Name RioMixer; im Fenster Audio Mixer bei Groups auf + → Name Waffen.\n");
            }
            return mixer;
        }
    }
}
