using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Stimme einer getroffenen Figur: bei Treffern ein kurzer Schmerzlaut,
    /// beim Tod ein Schrei - aus dem Kopf der Figur, im Raum (3D).
    ///
    /// Nach einem Laut ist eine kurze Pause, sonst stoehnt eine Figur unter
    /// einer MG-Salve ohne Unterlass. Jede Figur hat ihre eigene, leicht
    /// verschobene Stimmlage; derselbe Laut kommt nie zweimal hintereinander.
    /// Der Todesschrei bricht einen laufenden Schmerzlaut ab.
    ///
    /// Die Laute stehen in RioKampfMittel (schmerz, tod); ohne sie bleibt
    /// die Figur stumm. Sitzt neben RioLeben (RioDummy legt sie an).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RioLeben))]
    public class RioSchreie : MonoBehaviour
    {
        [Tooltip("Mindestpause nach einem Schmerzlaut (s); dazu kommen bis zu 0,25 s Zufall.")]
        public float pause = 0.5f;
        [Tooltip("Chance, dass ein Treffer nach der Pause einen Laut ausloest.")]
        [Range(0f, 1f)] public float chance = 0.85f;
        [Range(0f, 1f)] public float lautstaerke = 0.9f;
        [Tooltip("Hoehe des Mundes ueber dem Ursprung (m).")]
        public float mundHoehe = 1.6f;
        [Tooltip("So weit hoert man sie voll (m); danach leiser.")]
        public float nah = 3f;
        [Tooltip("Ab hier hoert man sie nicht mehr (m).")]
        public float weit = 45f;

        RioLeben _leben;
        AudioSource _quelle;
        float _stimme = 1f, _ab;
        int _letzterSchmerz = -1, _letzterTod = -1;

        void Awake()
        {
            _leben = GetComponent<RioLeben>();
            _leben.Getroffen += Getroffen;
            _leben.Gestorben += Gestorben;
            _stimme = Random.Range(0.9f, 1.12f);

            var mund = new GameObject("Stimme");
            mund.transform.SetParent(transform, false);
            mund.transform.localPosition = Vector3.up * mundHoehe;
            _quelle = mund.AddComponent<AudioSource>();
            _quelle.playOnAwake = false;
            _quelle.spatialBlend = 1f;
            _quelle.rolloffMode = AudioRolloffMode.Logarithmic;
            _quelle.minDistance = nah;
            _quelle.maxDistance = weit;
            _quelle.dopplerLevel = 0f;
        }

        void OnDestroy()
        {
            if (_leben == null) return;
            _leben.Getroffen -= Getroffen;
            _leben.Gestorben -= Gestorben;
        }

        void Getroffen(RioTreffer t)
        {
            // Der toedliche Treffer schreit in Gestorben
            if (!_leben.Lebt || t.art == RioTrefferArt.Atem) return;
            if (Time.time < _ab || Random.value > chance) return;
            var m = RioKampfMittel.Da;
            if (m == null) return;
            // Kopf und schwere Treffer etwas lauter und hoeher
            bool hart = t.zone == RioZone.Kopf || t.taumeln >= 0.6f;
            if (Spielen(m.schmerz, ref _letzterSchmerz, hart ? 1f : 0.85f, hart ? 1.05f : 1f))
                _ab = Time.time + pause + Random.Range(0f, 0.25f);
        }

        void Gestorben(RioTreffer t)
        {
            var m = RioKampfMittel.Da;
            if (m == null) return;
            _quelle.Stop();
            Spielen(m.tod, ref _letzterTod, 1f, 1f);
        }

        bool Spielen(AudioClip[] laute, ref int letzter, float laut, float hoehe)
        {
            int n = laute != null ? laute.Length : 0;
            if (n == 0) return false;
            int i = Random.Range(0, n);
            if (n > 1 && i == letzter) i = (i + 1 + Random.Range(0, n - 1)) % n;
            letzter = i;
            if (laute[i] == null) return false;
            _quelle.Stop();
            _quelle.clip = laute[i];
            _quelle.pitch = _stimme * hoehe * Random.Range(0.96f, 1.04f);
            _quelle.volume = lautstaerke * laut * Random.Range(0.9f, 1f);
            _quelle.Play();
            return true;
        }
    }
}
