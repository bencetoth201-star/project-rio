using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>Art eines Viertels (wie RioDistricts.Kind im Welt-Generator).</summary>
    public enum RioViertelArt { Centro, Orla, Bairro, Nobre, Industrie, Favela }

    /// <summary>
    /// Die Viertel der Stadt fuer das Spiel (Resources/RioViertel): Name,
    /// Art und Form (Ellipse). Der Welt-Generator kennt sie nur im Editor
    /// (RioDistricts); das Werkzeug „Neue Apps einrichten" schreibt sie
    /// hierher. <see cref="Bei"/> sagt, in welchem Viertel ein Ort liegt
    /// (Hehler-Preise, Anzeigen).
    /// </summary>
    [CreateAssetMenu(menuName = "Rio/Handy/Viertel", fileName = "RioViertel")]
    public class RioViertel : ScriptableObject
    {
        public const string Name = "RioViertel";

        [Serializable]
        public struct Eintrag
        {
            public string name;
            public RioViertelArt art;
            public Vector2 mitte;
            public float a, b, formDrehung;
        }

        public Eintrag[] viertel = Array.Empty<Eintrag>();

        static RioViertel _da;
        static bool _gesucht;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _da = null;
            _gesucht = false;
        }

        public static RioViertel Da
        {
            get
            {
                if (_da == null && !_gesucht)
                {
                    _gesucht = true;
                    _da = Resources.Load<RioViertel>(Name);
                }
                return _da;
            }
        }

        /// <summary>Das Viertel an einem Weltort (das naechste, wenn der Ort zwischen den Vierteln liegt). false: keine Daten.</summary>
        public static bool Bei(Vector3 ort, out Eintrag viertel)
        {
            viertel = default;
            var d = Da;
            if (d == null || d.viertel.Length == 0) return false;
            var p = new Vector2(ort.x, ort.z);
            float best = float.MaxValue;
            foreach (var v in d.viertel)
            {
                float n = Norm(v, p);
                if (n < best)
                {
                    best = n;
                    viertel = v;
                }
            }
            return true;
        }

        /// <summary>Abstand im Viertelmass (unter 1: innen), wie RioDistricts.Norm.</summary>
        static float Norm(in Eintrag d, Vector2 p)
        {
            Vector2 o = p - d.mitte;
            float frad = d.formDrehung * Mathf.Deg2Rad;
            float fc = Mathf.Cos(frad), fs = Mathf.Sin(frad);
            var lokal = new Vector2(o.x * fc - o.y * fs, o.x * fs + o.y * fc);
            float u = lokal.x / Mathf.Max(1f, d.a), v = lokal.y / Mathf.Max(1f, d.b);
            float r = Mathf.Sqrt(u * u + v * v);
            if (r < 0.55f) return r;
            float winkel = Mathf.Atan2(v, u);
            float n = Mathf.PerlinNoise(Mathf.Cos(winkel) * 1.7f + d.mitte.x * 0.0013f + 11f,
                                        Mathf.Sin(winkel) * 1.7f + d.mitte.y * 0.0013f + 23f);
            return r / (0.82f + n * 0.36f);
        }

        /// <summary>Anzeigename mit Akzenten (Icaraí, Niterói).</summary>
        public static string Anzeige(string name)
        {
            switch (name)
            {
                case "Icarai": return "Icaraí";
                case "Centro Niteroi": return "Centro Niterói";
                case "Niteroi Norte": return "Niterói Norte";
                default: return name;
            }
        }
    }
}
