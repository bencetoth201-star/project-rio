using System;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Kleine Platzhalter-Toene, zur Laufzeit gerechnet: kein Asset, nichts
    /// zuzuweisen, wenige KB. Fuer Herzschlag und Keuchen (Atem-Schaden)
    /// und die Konsum-Toene. Wer echte Aufnahmen hat, traegt sie in die
    /// Felder ein (RioKampfMittel, RioInventarDaten); dann gelten die.
    ///
    /// Ein Ton ist eine Funktion der Zeit (Sekunden), die hier abgetastet,
    /// auf eine feste Spitze gebracht und an den Enden weich ein- und
    /// ausgeblendet wird (kein Knacken).
    /// </summary>
    public static class RioSynth
    {
        public const int Rate = 22050;

        /// <summary>Einen Ton rechnen (mono, 22,05 kHz).</summary>
        public static AudioClip Machen(string name, float dauer, Func<float, float> welle, float spitze = 0.89f)
        {
            int n = Mathf.Max(64, Mathf.CeilToInt(dauer * Rate));
            var werte = new float[n];
            float max = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                float a = welle(i / (float)Rate);
                a *= Mathf.Clamp01(i / 30f) * Mathf.Clamp01((n - i) / 200f);
                werte[i] = a;
                max = Mathf.Max(max, Mathf.Abs(a));
            }
            float f = spitze / max;
            for (int i = 0; i < n; i++) werte[i] *= f;
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(werte, 0);
            return clip;
        }

        // ------------------------------------------------ Bausteine

        public static float Rauschen(System.Random z) => (float)(z.NextDouble() * 2.0 - 1.0);
        public static float Sinus(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t);
        public static float Abfall(float t, float tau) => t < 0f ? 0f : Mathf.Exp(-t / Mathf.Max(1e-4f, tau));

        /// <summary>Huelle: in an Sekunden hoch, dann mit ab abklingend.</summary>
        public static float Huelle(float t, float an, float ab) =>
            t < 0f ? 0f : t < an ? t / an : Abfall(t - an, ab);

        /// <summary>Glocke um mitte (Breite in Sekunden).</summary>
        public static float Glocke(float t, float mitte, float breite)
        {
            float x = (t - mitte) / Mathf.Max(1e-4f, breite);
            return Mathf.Exp(-x * x);
        }

        /// <summary>Kurzer heller Klick ab ab.</summary>
        public static float Klick(float t, float ab, float hz, float tau) =>
            t < ab ? 0f : Sinus(t - ab, hz) * Abfall(t - ab, tau);

        /// <summary>Gefiltertes Rauschen (Bandpass grob ueber zwei Tiefpaesse).</summary>
        public sealed class Band
        {
            readonly System.Random _z;
            readonly float _a, _b;
            float _lp1, _lp2;

            /// <param name="unten">Tiefpass-Faktor fuer den unteren Rand (0..1, klein = tief).</param>
            /// <param name="oben">Tiefpass-Faktor fuer den oberen Rand (0..1, groesser als unten).</param>
            public Band(int samen, float unten, float oben)
            {
                _z = new System.Random(samen);
                _a = unten;
                _b = oben;
            }

            public float Naechster()
            {
                float n = Rauschen(_z);
                _lp1 += _b * (n - _lp1);
                _lp2 += _a * (n - _lp2);
                return _lp1 - _lp2;
            }
        }

        // ------------------------------------------------ fertige Toene

        /// <summary>Herzschlag (lub-dub), dumpf, mit etwas Oberton fuer kleine Lautsprecher.</summary>
        public static AudioClip Herzschlag() => Machen("RioHerzschlag", 0.6f, t =>
            Schlag(t, 0f, 1f) + Schlag(t, 0.17f, 0.72f));

        static float Schlag(float t, float ab, float laut)
        {
            if (t < ab) return 0f;
            float u = t - ab;
            // Tonhoehe faellt schnell von ~80 auf ~46 Hz
            float phase = 2f * Mathf.PI * (46f * u + 34f * 0.03f * (1f - Mathf.Exp(-u / 0.03f)));
            float huelle = (1f - Mathf.Exp(-u / 0.004f)) * Mathf.Exp(-u / 0.075f);
            float a = Mathf.Sin(phase) + 0.38f * Mathf.Sin(phase * 2.4f) + 0.16f * Mathf.Sin(phase * 3.7f);
            return (float)Math.Tanh(a * 1.6f) * huelle * laut;
        }

        /// <summary>Gepresstes Einatmen (Keuchen), gefiltertes Rauschen mit leichtem Zittern.</summary>
        public static AudioClip Keuchen()
        {
            var band = new Band(11, 0.06f, 0.42f);
            return Machen("RioKeuchen", 0.5f, t =>
            {
                float h = Mathf.SmoothStep(0f, 1f, t / 0.07f) * Abfall(t - 0.16f, 0.12f);
                if (t < 0.16f) h = Mathf.SmoothStep(0f, 1f, t / 0.07f);
                float zittern = 0.8f + 0.2f * Sinus(t, 31f);
                return band.Naechster() * h * zittern;
            });
        }
    }
}
