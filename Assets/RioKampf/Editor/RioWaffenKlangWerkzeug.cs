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
    /// Waffen-Klaenge aus echten Aufnahmen.
    ///
    /// Quelle: "The Free Firearm Sound Library" (Ben Jaszczak, Brian Nelson,
    /// Kevin Heras, Matthew Nanney), CC0 - ohne Rechte, ohne Namensnennung
    /// nutzbar. https://opengameart.org/content/the-free-firearm-sound-library
    /// (Archiv "Prepared SFX Library.7z", 96 kHz / 24 Bit / Stereo, je Datei
    /// mehrere Einzelschuesse).
    ///
    /// Tools → Rio → Waffen-Klaenge aus Bibliothek schneiden...: Ordner der
    /// entpackten Bibliothek waehlen. Je Waffe werden Einzelschuesse gefunden
    /// (Einsatz ueber der Schwelle, danach genug Ruhe fuer den Hall), auf
    /// Mono 48 kHz gebracht, je Waffe eigen gefaerbt (Filter, Saettigung,
    /// Abklingen - die Aufnahmen klangen sonst zu aehnlich), gleich laut
    /// gemacht und in Schichten geteilt:
    /// Knall (0 bis Ueberblendung), Hall (ab hallAb, blendet gleich-energetisch
    /// ein), Koerper (Tiefpass der ersten 0,35 s). Ergebnis:
    /// Assets/RioKampf/Klaenge/Waffen/&lt;Waffe&gt;/Knall_n.wav usw.
    ///
    /// Tools → Rio → Waffen-Klaenge bauen: Mixer Resources/RioMixer mit Gruppe
    /// "Waffen", je Waffe ein RioWaffenKlang (Klang.asset) mit allen Varianten
    /// und Mischung, Import (Mono, Knall ADPCM entpackt, Hall Vorbis), und
    /// traegt das Set in die Waffendaten ein. Mehrfach ausfuehrbar.
    /// </summary>
    public static class RioWaffenKlangWerkzeug
    {
        const string Ziel = "Assets/RioKampf/Klaenge/Waffen";
        const string Daten = "Assets/RioWaffenrad/Daten";
        const string MixerPfad = "Assets/RioKampf/Resources/RioMixer.mixer";
        const int Rate = 48000;
        const float Ueber = 0.14f;      // Ueberblendung Knall -> Hall (s)
        const float HallAb = 0.28f;     // Hall setzt hier ein (s)
        const int MaxVarianten = 6;

        class Plan
        {
            public string waffe;
            public string[] quellen;
            public float tonhoehe = 1f, koerper = 0.5f, hall = 0.8f, laut = 1f, schwanz = 1.8f, hallAbstand = 0.16f;
            // Charakter (0 = aus): Hoch-/Tiefpass in Hz, Tiefen/Hoehen/Mitte in dB
            // (Kuhschwanz 130 Hz bzw. 4,5 kHz, Glocke bei mitteHz), Saettigung,
            // Abklingen des Knalls (s), eigener Filter fuer den Hall
            public float hochpass, tiefpass, tiefen, hoehen, mitte, mitteHz = 1500f, treiben, abfall,
                         hallTiefpass, hallHochpass;
        }

        static readonly Plan[] Plaene =
        {
            // Hell und knapp: "Plopp" mit kurzem Raum
            new Plan { waffe = "Pistole", quellen = new[] { "Walther PPQ/X_39P.wav", "Walther PPQ/X_31P.wav" },
                       tonhoehe = 1.12f, koerper = 0.3f, hall = 0.5f, schwanz = 1.1f, laut = 0.85f,
                       hochpass = 220f, hoehen = 3f, mitte = 3f, mitteHz = 2500f, abfall = 0.06f, hallHochpass = 400f },
            // .45er: tiefer Wumms mit Druck, weich in den Hoehen
            new Plan { waffe = "SchwerePistole", quellen = new[] { "1911/A_42P.wav", "1911/A_34P.wav" },
                       tonhoehe = 0.82f, koerper = 0.9f, hall = 0.85f, schwanz = 1.6f, laut = 1.05f,
                       tiefen = 8f, tiefpass = 6500f, treiben = 2f, abfall = 0.12f },
            // Duenn und blechern, sehr kurz - rattert in der Salve
            new Plan { waffe = "Maschinenpistole", quellen = new[] { "Carl Gustav M45/G_31P.wav", "Carl Gustav M45/G_20P.wav",
                                                                     "PPSh/P_30P.wav", "PPSh/P_16P.wav" },
                       tonhoehe = 1.2f, koerper = 0.2f, hall = 0.4f, schwanz = 0.9f, hallAbstand = 0.12f, laut = 0.8f,
                       hochpass = 350f, mitte = 6f, mitteHz = 2000f, tiefpass = 9000f, abfall = 0.045f, hallHochpass = 600f },
            // Scharfer Peitschenknall, mittlerer Raum
            new Plan { waffe = "Sturmgewehr", quellen = new[] { "AR-15/D_32P.wav", "AR-15/D_24P.wav" },
                       tonhoehe = 1f, koerper = 0.45f, hall = 0.75f, schwanz = 1.8f,
                       hoehen = 6f, mitte = 3f, mitteHz = 900f, abfall = 0.09f },
            // Schwer und brustig, angezerrt
            new Plan { waffe = "Maschinengewehr", quellen = new[] { "AK-47/C_28P.wav", "AK-47/C_31P.wav" },
                       tonhoehe = 0.8f, koerper = 0.85f, hall = 0.7f, schwanz = 1.8f, hallAbstand = 0.2f, laut = 1.05f,
                       tiefen = 7f, mitte = -4f, mitteHz = 2500f, treiben = 2.5f, abfall = 0.1f },
            // Harter Knall und langes Donnergrollen
            new Plan { waffe = "Scharfschuetzengewehr", quellen = new[] { "Tikka/W_29P.wav", "Tikka/W_24P.wav" },
                       tonhoehe = 0.9f, koerper = 0.7f, hall = 1.15f, schwanz = 2.6f, laut = 1.15f,
                       hoehen = 5f, tiefen = 5f, abfall = 0.16f, hallTiefpass = 1800f },
            // Fett und dumpf, viel Bass, viel Raum
            new Plan { waffe = "PumpSchrotflinte", quellen = new[] { "Nova/O_21P.wav", "Nova/O_17P.wav",
                                                                     "Mossberg/N_30P.wav", "Mossberg/N_26P.wav" },
                       tonhoehe = 0.9f, koerper = 0.9f, hall = 0.95f, schwanz = 2f, laut = 1.1f,
                       tiefen = 9f, tiefpass = 4500f, treiben = 3f, abfall = 0.13f },
        };

        // ------------------------------------------------ Schneiden

        [MenuItem("Tools/Rio/Waffen-Klaenge aus Bibliothek schneiden...", priority = 70)]
        static void SchneidenMenue()
        {
            string pfad = EditorUtility.OpenFolderPanel("Ordner 'Prepared SFX Library' (Free Firearm Sound Library, CC0)", "", "");
            if (string.IsNullOrEmpty(pfad)) return;
            Debug.Log("[Rio] " + Schneiden(pfad));
        }

        /// <summary>Alle Waffen aus der entpackten Bibliothek schneiden, dann bauen.</summary>
        public static string Schneiden(string bibliothek)
        {
            var bericht = new StringBuilder("Waffen-Klaenge geschnitten:\n");
            foreach (var p in Plaene)
            {
                string ordner = Ziel + "/" + p.waffe;
                Directory.CreateDirectory(ordner);
                foreach (var alt in Directory.GetFiles(ordner, "*.wav")) { File.Delete(alt); File.Delete(alt + ".meta"); }

                // Je Quelle die kraeftigsten Einzelschuesse, zusammen hoechstens MaxVarianten
                var schuesse = new List<(float[] x, int start, int ende, float spitze)>();
                int jeQuelle = Mathf.CeilToInt(MaxVarianten / (float)p.quellen.Length);
                foreach (var q in p.quellen)
                {
                    string datei = Path.Combine(bibliothek, q);
                    if (!File.Exists(datei)) { bericht.Append("  FEHLT: " + q + "\n"); continue; }
                    var x = Mono48k(datei);
                    var gefunden = Einsaetze(x, p.schwanz);
                    gefunden.Sort((a, b) => b.spitze.CompareTo(a.spitze));
                    for (int i = 0; i < gefunden.Count && i < jeQuelle; i++) schuesse.Add((x, gefunden[i].start, gefunden[i].ende, gefunden[i].spitze));
                }
                // Abwechselnd aus den Quellen (Reihenfolge der Varianten mischen)
                int n = Mathf.Min(MaxVarianten, schuesse.Count);
                for (int i = 0; i < n; i++)
                {
                    var s = schuesse[i];
                    // Ganzer Schuss gefaerbt, dann geteilt: Knall und Hall passen zusammen
                    var voll = Stueck(s.x, s.start, s.ende, 1f / Mathf.Max(1e-4f, s.spitze));
                    Faerben(voll, p);
                    int knallEnde = Mathf.Min(voll.Length, Sek(HallAb + Ueber));
                    float g = 0.89f / Mathf.Max(1e-4f, Spitze(voll, 0, knallEnde));
                    var knall = Stueck(voll, 0, knallEnde, g);
                    Abklingen(knall, p.abfall);
                    Einblenden(knall, Sek(0.001f), false);
                    Ausblenden(knall, Sek(Ueber), true);
                    var hall = Stueck(voll, Sek(HallAb), voll.Length, g);
                    if (p.hallTiefpass > 0f) { Rbj(hall, Filter.Tiefpass, p.hallTiefpass, 0.7071f, 0f); Rbj(hall, Filter.Tiefpass, p.hallTiefpass, 0.7071f, 0f); }
                    if (p.hallHochpass > 0f) Rbj(hall, Filter.Hochpass, p.hallHochpass, 0.7071f, 0f);
                    Einblenden(hall, Sek(Ueber), true);
                    Ausblenden(hall, Mathf.Min(hall.Length / 2, Sek(0.35f)), false);
                    WavSchreiben(ordner + "/Knall_" + (i + 1) + ".wav", knall);
                    WavSchreiben(ordner + "/Hall_" + (i + 1) + ".wav", hall);
                    if (i < 3)
                    {
                        var koerper = Stueck(voll, 0, Sek(0.35f), g);
                        for (int k = 0; k < 3; k++) Tiefpass(koerper, 160f);
                        Normalisieren(koerper, 0.8f);
                        Einblenden(koerper, Sek(0.002f), false);
                        Ausblenden(koerper, Sek(0.2f), false);
                        WavSchreiben(ordner + "/Koerper_" + (i + 1) + ".wav", koerper);
                    }
                }
                bericht.Append("  " + p.waffe + ": " + n + " Varianten\n");
            }
            File.WriteAllText(Ziel + "/LIZENZ.txt",
                "Waffen-Schuesse: \"The Free Firearm Sound Library\" (Prepared SFX Library)\n" +
                "Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney\n" +
                "Lizenz: CC0 (keine Rechte vorbehalten, keine Namensnennung noetig)\n" +
                "https://opengameart.org/content/the-free-firearm-sound-library\n" +
                "Geschnitten mit Tools/Rio/Waffen-Klaenge aus Bibliothek schneiden (Mono, 48 kHz, Schichten).\n");
            AssetDatabase.Refresh();
            bericht.Append(Bauen());
            return bericht.ToString();
        }

        static int Sek(float s) => Mathf.RoundToInt(s * Rate);

        /// <summary>
        /// Einzelschuesse: Pegel ueber 30 % der Spitze, danach mindestens
        /// Knall plus 0,5 s Ruhe bis zum naechsten Schuss. ende: bis der Hall
        /// verklungen ist (-50 dB), hoechstens schwanz Sekunden.
        /// </summary>
        static List<(int start, int ende, float spitze)> Einsaetze(float[] x, float schwanz)
        {
            float spitze = 0f;
            foreach (var v in x) spitze = Mathf.Max(spitze, Mathf.Abs(v));
            var einsaetze = new List<int>();
            for (int i = 0; i < x.Length; i++)
            {
                if (Mathf.Abs(x[i]) < 0.3f * spitze) continue;
                einsaetze.Add(i);
                i += Sek(0.25f);
            }
            var aus = new List<(int, int, float)>();
            for (int k = 0; k < einsaetze.Count; k++)
            {
                int start = Mathf.Max(0, einsaetze[k] - Sek(0.001f));
                int naechster = k + 1 < einsaetze.Count ? einsaetze[k + 1] - Sek(0.01f) : x.Length;
                if (naechster - start < Sek(HallAb + Ueber + 0.5f)) continue;
                float lokal = 0f;
                for (int i = start; i < Mathf.Min(x.Length, start + Sek(HallAb + Ueber)); i++) lokal = Mathf.Max(lokal, Mathf.Abs(x[i]));
                if (lokal < 0.4f * spitze) continue;
                // Ende: letzte Stelle ueber -50 dB des Schusses
                int ende = Mathf.Min(naechster, start + Sek(schwanz));
                float grenze = lokal * 0.00316f;
                int letzte = start;
                for (int i = start; i < ende; i++) if (Mathf.Abs(x[i]) > grenze) letzte = i;
                // Nah aufgenommen klingt der Hall schnell ab: dann eben ein kurzer, leiser Hall
                ende = Mathf.Min(ende, Mathf.Max(letzte + Sek(0.05f), start + Sek(HallAb + Ueber + 0.3f)));
                aus.Add((start, ende, lokal));
            }
            return aus;
        }

        static float[] Stueck(float[] x, int von, int bis, float g)
        {
            bis = Mathf.Min(bis, x.Length);
            var s = new float[Mathf.Max(1, bis - von)];
            for (int i = 0; i < s.Length && von + i < x.Length; i++) s[i] = x[von + i] * g;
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

        static float Spitze(float[] s, int von, int bis)
        {
            float m = 0f;
            for (int i = von; i < Mathf.Min(bis, s.Length); i++) m = Mathf.Max(m, Mathf.Abs(s[i]));
            return m;
        }

        /// <summary>Charakter der Waffe: Filter, Kuhschwaenze, Glocke, Saettigung.</summary>
        static void Faerben(float[] s, Plan p)
        {
            if (p.hochpass > 0f) Rbj(s, Filter.Hochpass, p.hochpass, 0.7071f, 0f);
            if (p.tiefen != 0f) Rbj(s, Filter.TiefenKuh, 130f, 0.7071f, p.tiefen);
            if (p.mitte != 0f) Rbj(s, Filter.Glocke, p.mitteHz, 1f, p.mitte);
            if (p.hoehen != 0f) Rbj(s, Filter.HoehenKuh, 4500f, 0.7071f, p.hoehen);
            if (p.tiefpass > 0f) Rbj(s, Filter.Tiefpass, p.tiefpass, 0.7071f, 0f);
            if (p.treiben > 0f)
            {
                // Weiche Saettigung (tanh) auf den auf 1 gebrachten Schuss
                float m = Mathf.Max(1e-4f, Spitze(s, 0, s.Length));
                float t = (float)Math.Tanh(p.treiben);
                for (int i = 0; i < s.Length; i++) s[i] = (float)Math.Tanh(p.treiben * s[i] / m) / t * m;
            }
        }

        /// <summary>
        /// Knall nach den ersten 15 ms exponentiell abklingen lassen (kuerzer,
        /// knackiger), aber hoechstens auf ein Viertel: sonst risse der Ton
        /// bis zum Hall ab und der Hall kaeme wie ein Echo hinterher.
        /// </summary>
        static void Abklingen(float[] s, float zeit)
        {
            if (zeit <= 0f) return;
            int ab = Sek(0.015f);
            for (int i = ab; i < s.Length; i++) s[i] *= Mathf.Max(0.25f, Mathf.Exp(-(i - ab) / (zeit * Rate)));
        }

        enum Filter { Tiefpass, Hochpass, Glocke, TiefenKuh, HoehenKuh }

        /// <summary>Biquad nach dem Audio-EQ-Kochbuch (R. Bristow-Johnson).</summary>
        static void Rbj(float[] s, Filter typ, float hz, float q, float db)
        {
            double A = Math.Pow(10, db / 40), w = 2 * Math.PI * hz / Rate, c = Math.Cos(w), sn = Math.Sin(w);
            double al = sn / (2 * q), b0, b1, b2, a0, a1, a2;
            switch (typ)
            {
                case Filter.Tiefpass: b0 = (1 - c) / 2; b1 = 1 - c; b2 = b0; a0 = 1 + al; a1 = -2 * c; a2 = 1 - al; break;
                case Filter.Hochpass: b0 = (1 + c) / 2; b1 = -(1 + c); b2 = b0; a0 = 1 + al; a1 = -2 * c; a2 = 1 - al; break;
                case Filter.Glocke: b0 = 1 + al * A; b1 = -2 * c; b2 = 1 - al * A; a0 = 1 + al / A; a1 = -2 * c; a2 = 1 - al / A; break;
                default:
                {
                    double sq = 2 * Math.Sqrt(A) * al, u = typ == Filter.TiefenKuh ? 1 : -1;
                    // Tiefen- (u = 1) und Hoehen-Kuhschwanz (u = -1)
                    b0 = A * ((A + 1) - u * (A - 1) * c + sq);
                    b1 = u * 2 * A * ((A - 1) - u * (A + 1) * c);
                    b2 = A * ((A + 1) - u * (A - 1) * c - sq);
                    a0 = (A + 1) + u * (A - 1) * c + sq;
                    a1 = -u * 2 * ((A - 1) + u * (A + 1) * c);
                    a2 = (A + 1) + u * (A - 1) * c - sq;
                    break;
                }
            }
            b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double x0 = s[i], y0 = b0 * x0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x0; y2 = y1; y1 = y0;
                s[i] = (float)y0;
            }
        }

        static void Tiefpass(float[] s, float hz)
        {
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * hz / Rate);
            float y = 0f;
            for (int i = 0; i < s.Length; i++) s[i] = y += a * (s[i] - y);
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
                    k.tonhoehe = p.tonhoehe;
                    k.koerperLaut = p.koerper;
                    k.hallLaut = p.hall;
                    k.lautstaerke = p.laut;
                    k.hallAbstand = p.hallAbstand;
                    AssetDatabase.CreateAsset(k, klangPfad);
                }
                k.knall = knall;
                k.koerper = Clips(ordner, "Koerper_", false);
                k.hall = Clips(ordner, "Hall_", true);
                k.hallAb = HallAb;
                EditorUtility.SetDirty(k);

                var d = AssetDatabase.LoadAssetAtPath<RioWaffenDaten>(Daten + "/" + p.waffe + ".asset");
                if (d != null)
                {
                    d.klang = k;
                    EditorUtility.SetDirty(d);
                }
                bericht.Append("  " + p.waffe + ": " + k.knall.Length + " Knall, " + k.koerper.Length + " Koerper, "
                               + k.hall.Length + " Hall" + (d != null ? " -> " + d.name : " (Waffendaten fehlen)") + "\n");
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
