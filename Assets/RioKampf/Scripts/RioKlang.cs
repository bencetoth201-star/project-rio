using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Toene im Raum aus einem festen Vorrat an Quellen. Ein Schuss nimmt
    /// die naechste Quelle im Kreis, statt ein Objekt anzulegen - zehn
    /// Schuss je Sekunde aus dem MG kosten so keinen Speicher.
    /// </summary>
    public static class RioKlang
    {
        // 20: MG-Feuer, Huelsen-Klimpern und Nachladen gleichzeitig, ohne dass
        // ein Schuss vor seinem Hall abgeschnitten wird
        const int Anzahl = 20;
        static AudioSource[] _quellen;
        static int _naechste;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _quellen = null;
            _naechste = 0;
        }

        static void Bauen()
        {
            var go = new GameObject("RioKlang");
            Object.DontDestroyOnLoad(go);
            _quellen = new AudioSource[Anzahl];
            for (int i = 0; i < Anzahl; i++)
            {
                var kind = new GameObject("Quelle" + i);
                kind.transform.SetParent(go.transform, false);
                var q = kind.AddComponent<AudioSource>();
                q.playOnAwake = false;
                q.spatialBlend = 0.75f;
                q.rolloffMode = AudioRolloffMode.Linear;
                q.minDistance = 4f;
                q.maxDistance = 90f;
                q.dopplerLevel = 0f;
                _quellen[i] = q;
            }
        }

        /// <summary>Einen Ton an einer Stelle, leicht in der Hoehe gestreut.</summary>
        public static void Spielen(AudioClip ton, Vector3 wo, float lautstaerke = 1f, float hoehe = 1f)
        {
            if (ton == null) return;
            if (_quellen == null || _quellen[0] == null) Bauen();
            var q = _quellen[_naechste];
            _naechste = (_naechste + 1) % Anzahl;
            q.transform.position = wo;
            q.pitch = hoehe * Random.Range(0.94f, 1.06f);
            q.volume = lautstaerke;
            q.clip = ton;
            q.Play();
        }

        /// <summary>
        /// Einer aus mehreren Toenen, zufaellig, aber nie derselbe wie beim
        /// letzten Mal (letzter merkt sich das je Aufrufer), dazu gestreute
        /// Tonhoehe und Lautstaerke - damit eine Kombo nicht nach Maschine
        /// klingt. Ohne Varianten spielt ersatz.
        /// </summary>
        public static void Variiert(AudioClip[] toene, AudioClip ersatz, ref int letzter, Vector3 wo,
                                    float lautstaerke, float hoehe, float hoeheStreuung, float lautStreuung)
        {
            AudioClip ton = ersatz;
            int n = toene != null ? toene.Length : 0;
            if (n > 0)
            {
                int i = Random.Range(0, n);
                if (n > 1 && i == letzter) i = (i + 1 + Random.Range(0, n - 1)) % n;
                letzter = i;
                if (toene[i] != null) ton = toene[i];
            }
            if (ton == null) return;
            float h = hoehe * (1f + Random.Range(-hoeheStreuung, hoeheStreuung));
            float l = lautstaerke * (1f + Random.Range(-lautStreuung, lautStreuung));
            // Spielen streut die Hoehe noch einmal leicht (6 Prozent); das ist gewollt
            Spielen(ton, wo, Mathf.Clamp01(l), h);
        }
    }
}
