using System;
using System.IO;
using Rio.Waffenrad;
using UnityEditor;
using UnityEngine;

namespace Rio.Kampf.Editor
{
    /// <summary>
    /// Neue Toene fuer Faust und Messer, aus Code gerechnet wie die anderen
    /// Kampf-Toene (keine Downloads), aber wuchtiger und in Varianten:
    ///
    ///   Faust_Schwung_1..3     Luftzug: Rauschen durch einen Bandpass, der
    ///                          mit dem Tempo der Faust hoch- und runterlaeuft
    ///   Faust_Treffer_1..3     Aufprall: harter Knack, fallender Bass-Schlag
    ///                          (180 → 60 Hz), Sub, Klatschen der Haut,
    ///                          leicht gesaettigt
    ///   Faust_Treffer_Schwer   dasselbe tiefer, laenger, mit Knirschen
    ///   Messer_Schwung_1..3    scharfer, hoher Luftzug mit metallischem Klang
    ///   Messer_Treffer_1..3    Stich: kurzer Einstich, dumpfes Tuck, nasses
    ///                          Schmatzen
    ///
    /// Jede Variante hat eigenen Zufall und leicht andere Tonhoehen. Beim
    /// Spielen streut RioFigurNahkampf zusaetzlich Tonhoehe und Lautstaerke
    /// (Felder an der Waffe), damit nichts zweimal gleich klingt.
    ///
    /// Tools → Rio → Kampf → Nahkampf-Toene rechnen: schreibt die WAVs nach
    /// Assets/Rio/Klaenge/Kampf und traegt sie bei Faust und Messer ein. Echte
    /// Aufnahmen: unter demselben Namen ablegen oder in die Felder der
    /// Waffe ziehen.
    /// </summary>
    public static class RioNahkampfKlaenge
    {
        const string Klaenge = "Assets/Rio/Klaenge/Kampf";
        const int Rate = 44100;

        [MenuItem("Tools/Rio/Kampf/Nahkampf-Toene rechnen")]
        public static void Rechnen()
        {
            for (int v = 0; v < 3; v++)
            {
                FaustSchwung(v);
                FaustTreffer("Faust_Treffer_" + (v + 1), v, false);
                MesserSchwung(v);
                MesserTreffer(v);
            }
            FaustTreffer("Faust_Treffer_Schwer", 1, true);
            AssetDatabase.Refresh();

            var faust = AssetDatabase.LoadAssetAtPath<RioWaffenDaten>("Assets/Rio/Daten/Waffenrad/Faust.asset");
            if (faust != null)
            {
                faust.schwungToene = Toene("Faust_Schwung_");
                faust.trefferToene = Toene("Faust_Treffer_");
                faust.schwerTrefferTon = Ton("Faust_Treffer_Schwer");
                faust.tonhoeheStreuung = 0.08f;
                faust.lautstaerkeStreuung = 0.15f;
                EditorUtility.SetDirty(faust);
            }
            var messer = AssetDatabase.LoadAssetAtPath<RioWaffenDaten>("Assets/Rio/Daten/Waffenrad/Messer.asset");
            if (messer != null)
            {
                messer.schwungToene = Toene("Messer_Schwung_");
                messer.trefferToene = Toene("Messer_Treffer_");
                // Auch die einzelnen Felder zeigen auf die neuen Toene
                messer.ton = messer.schwungToene[0];
                messer.trefferTon = messer.trefferToene[0];
                messer.tonhoeheStreuung = 0.07f;
                messer.lautstaerkeStreuung = 0.12f;
                EditorUtility.SetDirty(messer);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Rio] Nahkampf-Toene gerechnet und bei Faust und Messer eingetragen.");
        }

        static AudioClip Ton(string name) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>(Klaenge + "/" + name + ".wav");

        static AudioClip[] Toene(string anfang) =>
            new[] { Ton(anfang + "1"), Ton(anfang + "2"), Ton(anfang + "3") };

        // ------------------------------------------------ Faust

        static void FaustSchwung(int v)
        {
            var z = new System.Random(101 + v * 17);
            float dauer = 0.20f + 0.025f * v;
            // Zwei Bandpaesse hintereinander: ein einzelner laesst zu viel
            // Hoehen durch, dann zischt es statt zu rauschen
            var bp = new Bandpass();
            var bp2 = new Bandpass();
            float tief = 0f;
            Schreiben("Faust_Schwung_" + (v + 1), dauer, t =>
            {
                float u = t / dauer;
                float glocke = Glocke(u, 0.42f + 0.04f * v);
                float n = Rauschen(z);
                float mitte = 260f + 900f * glocke + 80f * v;
                float band = bp2.Schritt(bp.Schritt(n, mitte, 1.1f), mitte, 1.1f);
                tief += 0.03f * (n - tief);
                return (band * 1.0f + tief * 0.8f) * glocke;
            });
        }

        static void FaustTreffer(string name, int v, bool schwer)
        {
            var z = new System.Random(211 + v * 31 + (schwer ? 7 : 0));
            float dauer = schwer ? 0.5f : 0.32f;
            float f0 = schwer ? 150f : 175f + 18f * v;
            float f1 = schwer ? 42f : 62f - 5f * v;
            float abfall = schwer ? 0.15f : 0.085f + 0.01f * v;
            float sub = schwer ? 38f : 50f - 2f * v;
            float phase = 0f, phaseSub = 0f, tp = 0f;
            var klatsch = new Bandpass();
            var knirsch = new Bandpass();
            Schreiben(name, dauer, t =>
            {
                float dt = 1f / Rate;
                float n = Rauschen(z);
                // Knack: Hochpass-Rauschen, 2-3 ms
                tp += 0.25f * (n - tp);
                float knack = (n - tp) * Mathf.Exp(-t / 0.0028f) * 0.9f;
                // Schlag: fallender Sinus
                float f = f1 + (f0 - f1) * Mathf.Exp(-t / 0.026f);
                phase += 2f * Mathf.PI * f * dt;
                float schlag = Mathf.Sin(phase) * Mathf.Exp(-t / abfall) * 1.05f;
                // Sub, weich eingesetzt
                phaseSub += 2f * Mathf.PI * sub * dt;
                float tiefton = Mathf.Sin(phaseSub) * Mathf.Exp(-t / (abfall * 1.4f)) * (1f - Mathf.Exp(-t / 0.004f)) * 0.55f;
                // Klatschen der Haut
                float haut = klatsch.Schritt(n, 850f + 150f * v, 1.6f) * Mathf.Exp(-t / 0.028f) * 0.75f;
                float x = knack + schlag + tiefton + haut;
                if (schwer) x += knirsch.Schritt(n, 2300f, 2.2f) * Mathf.Exp(-(t - 0.01f) * (t - 0.01f) / 0.0006f) * 0.35f;
                return Saettigen(x, 1.8f);
            });
        }

        // ------------------------------------------------ Messer

        static void MesserSchwung(int v)
        {
            var z = new System.Random(307 + v * 13);
            float dauer = 0.17f + 0.02f * v;
            var bp = new Bandpass();
            float[] klang = { 2850f, 4410f, 6230f };
            float s = 1f + 0.035f * (v - 1);
            Schreiben("Messer_Schwung_" + (v + 1), dauer, t =>
            {
                float u = t / dauer;
                float glocke = Glocke(u, 0.38f);
                float band = bp.Schritt(Rauschen(z), 1200f + 3600f * glocke, 2.0f) * glocke;
                // "Sching": leises Klingen der Klinge
                float ring = 0f;
                if (t > 0.025f)
                {
                    float tt = t - 0.025f;
                    for (int i = 0; i < klang.Length; i++)
                        ring += Mathf.Sin(2f * Mathf.PI * klang[i] * s * tt) * Mathf.Exp(-tt / (0.09f - 0.02f * i));
                    ring *= 0.10f * Mathf.Min(1f, tt / 0.004f);
                }
                return band + ring;
            });
        }

        static void MesserTreffer(int v)
        {
            var z = new System.Random(401 + v * 19);
            float dauer = 0.28f;
            var nass = new Bandpass();
            var schnitt = new Bandpass();
            float phase = 0f, tp = 0f;
            Schreiben("Messer_Treffer_" + (v + 1), dauer, t =>
            {
                float dt = 1f / Rate;
                float n = Rauschen(z);
                tp += 0.3f * (n - tp);
                float stich = (n - tp) * Mathf.Exp(-t / 0.004f) * 0.6f;
                float f = 110f + (260f + 20f * v - 110f) * Mathf.Exp(-t / 0.03f);
                phase += 2f * Mathf.PI * f * dt;
                float tuck = Mathf.Sin(phase) * Mathf.Exp(-t / 0.05f) * 0.85f;
                float fc = 650f + 320f * Mathf.Sin(2f * Mathf.PI * (21f + 3f * v) * t);
                float schmatz = nass.Schritt(n, fc, 3f) * Mathf.Exp(-t / 0.07f) * 0.7f;
                float klinge = schnitt.Schritt(n, 3400f, 2.5f) * Mathf.Exp(-t / 0.02f) * 0.35f;
                return Saettigen(stich + tuck + schmatz + klinge, 1.4f);
            });
        }

        // ------------------------------------------------ Werkzeug

        /// <summary>Zustandsvariablen-Filter (Chamberlin), Bandpass mit wandernder Mitte.</summary>
        sealed class Bandpass
        {
            float _tief, _band;

            public float Schritt(float ein, float mitte, float guete)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(mitte, Rate / 7f) / Rate);
                float q = 1f / Mathf.Max(0.5f, guete);
                _tief += f * _band;
                float hoch = ein - _tief - q * _band;
                _band += f * hoch;
                return _band;
            }
        }

        static float Rauschen(System.Random z) => (float)(z.NextDouble() * 2.0 - 1.0);

        /// <summary>0 am Anfang und Ende, 1 bei 'spitze' (Anteil), schnell an, weich ab.</summary>
        static float Glocke(float u, float spitze)
        {
            if (u <= 0f || u >= 1f) return 0f;
            return u < spitze ? Mathf.Pow(u / spitze, 1.6f)
                              : Mathf.Pow(1f - (u - spitze) / (1f - spitze), 2.2f);
        }

        static float Saettigen(float x, float k) => (float)(Math.Tanh(k * x) / Math.Tanh(k));

        static void Schreiben(string name, float dauer, Func<float, float> welle)
        {
            int n = Mathf.CeilToInt(dauer * Rate);
            var werte = new float[n];
            float spitze = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                float a = welle(i / (float)Rate);
                // Ein- und Ausblenden gegen Knacken
                a *= Mathf.Clamp01(i / 20f) * Mathf.Clamp01((n - i) / 300f);
                werte[i] = a;
                spitze = Mathf.Max(spitze, Mathf.Abs(a));
            }
            float faktor = 0.89f / spitze;
            string pfad = Klaenge + "/" + name + ".wav";
            using (var f = new BinaryWriter(File.Create(pfad)))
            {
                f.Write(new[] { 'R', 'I', 'F', 'F' });
                f.Write(36 + n * 2);
                f.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                f.Write(16);
                f.Write((short)1);
                f.Write((short)1);
                f.Write(Rate);
                f.Write(Rate * 2);
                f.Write((short)2);
                f.Write((short)16);
                f.Write(new[] { 'd', 'a', 't', 'a' });
                f.Write(n * 2);
                for (int i = 0; i < n; i++)
                    f.Write((short)Mathf.Clamp(Mathf.RoundToInt(werte[i] * faktor * 32767f), -32768, 32767));
            }
        }
    }
}
