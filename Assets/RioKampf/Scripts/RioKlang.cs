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
    }
}
