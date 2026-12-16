using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rio.Kampf
{
    /// <summary>
    /// Das Bild im Zielfernrohr: Vignette und leichte Tiefenunschaerfe -
    /// scharf, wo das Fadenkreuz hinzeigt, davor und dahinter weich.
    ///
    /// Ein eigenes globales Volume mit hoeherer Prioritaet als das der
    /// Szene, aus Code angelegt; sein Gewicht blendet mit dem Fernrohr
    /// ein und aus. Die Szene und ihr Profil bleiben unangetastet.
    ///
    /// Nach Effektstufe (RioGefuehlWerte.Stufe): Hoch Bokeh-Unschaerfe auf
    /// die Zielentfernung, Mittel die billigere Gauss-Unschaerfe nur
    /// dahinter, Niedrig nur die Vignette.
    /// </summary>
    public class RioNachbearbeitung : MonoBehaviour
    {
        static RioNachbearbeitung _da;

        Volume _volume;
        Vignette _vignette;
        DepthOfField _tiefe;
        float _soll, _abstand = 100f, _gemeldet = -1f;
        RioEffektStufe _stufe = (RioEffektStufe)(-2);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => _da = null;

        /// <summary>
        /// Jedes Bild vom Zielfernrohr: wie weit es im Anschlag ist (0 bis 1)
        /// und wie weit das Ziel weg ist, in Metern.
        /// </summary>
        public static void Fernrohr(float anteil, float abstand)
        {
            if (_da == null)
            {
                if (anteil <= 0f) return;
                var go = new GameObject("RioNachbearbeitung");
                DontDestroyOnLoad(go);
                _da = go.AddComponent<RioNachbearbeitung>();
                _da.Bauen();
            }
            _da._soll = anteil;
            _da._abstand = abstand;
            _da._gemeldet = Time.unscaledTime;
        }

        void Bauen()
        {
            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 50f;
            _volume.weight = 0f;
            var profil = ScriptableObject.CreateInstance<VolumeProfile>();
            profil.name = "RioFernrohr";
            _volume.sharedProfile = profil;

            _vignette = profil.Add<Vignette>(true);
            _vignette.color.Override(Color.black);
            _vignette.center.Override(new Vector2(0.5f, 0.5f));
            _vignette.smoothness.Override(0.55f);
            _vignette.rounded.Override(true);

            _tiefe = profil.Add<DepthOfField>(true);
            _tiefe.active = false;
        }

        void StufeSetzen()
        {
            var w = RioGefuehlWerte.Da;
            var s = RioGefuehlWerte.Stufe;
            _vignette.intensity.Override(w.fernrohrVignette);
            if (s == _stufe) return;
            _stufe = s;
            bool tiefe = w.fernrohrTiefe && s != RioEffektStufe.Niedrig;
            _tiefe.active = tiefe;
            if (!tiefe) return;
            if (s == RioEffektStufe.Hoch)
            {
                _tiefe.mode.Override(DepthOfFieldMode.Bokeh);
                _tiefe.focalLength.Override(120f);
                _tiefe.aperture.Override(4f);
                _tiefe.bladeCount.Override(6);
            }
            else
            {
                _tiefe.mode.Override(DepthOfFieldMode.Gaussian);
                _tiefe.gaussianMaxRadius.Override(0.8f);
                _tiefe.highQualitySampling.Override(false);
            }
        }

        void LateUpdate()
        {
            // Meldet das Fernrohr sich nicht mehr, ist es weg
            if (Time.unscaledTime - _gemeldet > 0.1f) _soll = 0f;
            float soll = RioKugelKamera.Aktiv ? 0f : _soll;
            _volume.weight = Mathf.MoveTowards(_volume.weight, soll, Time.unscaledDeltaTime / 0.15f);
            _volume.enabled = _volume.weight > 0.001f;
            if (!_volume.enabled) return;

            StufeSetzen();
            if (!_tiefe.active) return;
            float d = Mathf.Max(2f, _abstand);
            if (_stufe == RioEffektStufe.Hoch)
            {
                _tiefe.focusDistance.Override(d);
            }
            else
            {
                _tiefe.gaussianStart.Override(d * 1.3f + 10f);
                _tiefe.gaussianEnd.Override(d * 3f + 60f);
            }
        }
    }
}
