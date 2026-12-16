using UnityEngine;
using UnityEngine.Rendering;

namespace Rio.Handy
{
    /// <summary>
    /// Tag und Nacht und das Wetter in der Welt. Legt sich beim Spielstart
    /// selbst an (unsichtbar, bleibt ueber Szenenwechsel) und tut jedes Bild:
    ///
    /// - Uhr und Wetter pruefen: loest <see cref="RioUhr.ZeitGeaendert"/>
    ///   und <see cref="RioWetter.WetterGeaendert"/> aus.
    /// - Sonne drehen (das gerichtete Licht der Szene): Aufgang, Mittag,
    ///   Untergang mit warmem Licht, nachts schwaches blaues Mondlicht.
    ///   Wolken und Regen dimmen das Licht weich.
    /// - Regen: Tropfen um die Kamera und ein leises Rauschen.
    ///
    /// Was die Szene vorher hatte (Licht, Umgebung, Himmel), merkt es sich
    /// als „Mittag bei Sonne" und stellt es beim Beenden wieder her; der
    /// Himmel wird nur als Kopie veraendert, nie das Asset. Ausschalten:
    /// RioWetterDaten → tageslaufLicht (dann bleiben nur Uhr und Ereignisse).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class RioTageslauf : MonoBehaviour
    {
        public static RioTageslauf Da { get; private set; }

        Light _sonne;
        Quaternion _sonneDrehung;
        float _sonneStaerke, _umgebungStaerke, _himmelBelichtung = -1f;
        Color _sonneFarbe, _umgebungFarbe, _himmelFarbe, _horizontFarbe, _bodenFarbe;
        Material _himmelOriginal, _himmelKopie;
        float _sucheBis;

        // Weicher Wetterwechsel: 0 = Sonne, Wolken- und Regenanteil
        float _wolken, _regen;
        ParticleSystem _tropfen;
        ParticleSystem.EmissionModule _emission;
        AudioSource _rauschen;

        /// <summary>Wie stark es gerade regnet (0..1, weich).</summary>
        public static float Regenstaerke => Da != null ? Da._regen : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Starten()
        {
            if (Da != null) return;
            var go = new GameObject("RioTageslauf");
            DontDestroyOnLoad(go);
            go.AddComponent<RioTageslauf>();
        }

        void Awake()
        {
            if (Da != null && Da != this)
            {
                Destroy(gameObject);
                return;
            }
            Da = this;
            var jetzt = RioWetter.Jetzt;
            _wolken = jetzt != RioWetterArt.Sonne ? 1f : 0f;
            _regen = jetzt == RioWetterArt.Regen ? 1f : 0f;
        }

        void OnDestroy()
        {
            if (Da == this) Da = null;
            Zurueckstellen();
        }

        void Update()
        {
            RioUhr.Pruefen();
            RioWetter.Pruefen();

            var d = RioWetterDaten.Da;
            var art = RioWetter.Jetzt;
            float schritt = Time.deltaTime / Mathf.Max(0.1f, d.wechselDauer);
            _wolken = Mathf.MoveTowards(_wolken, art != RioWetterArt.Sonne ? 1f : 0f, schritt);
            _regen = Mathf.MoveTowards(_regen, art == RioWetterArt.Regen ? 1f : 0f, schritt);

            if (!d.tageslaufLicht)
            {
                Zurueckstellen();
                return;
            }
            if (_sonne == null && Time.unscaledTime >= _sucheBis)
            {
                _sucheBis = Time.unscaledTime + 2f;
                SonneSuchen();
            }
            if (_sonne != null) Licht(d);
            Regen(d);
        }

        // ------------------------------------------------ Licht

        void SonneSuchen()
        {
            var s = RenderSettings.sun;
            if (s == null || s.type != LightType.Directional)
            {
                s = null;
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (s == null || l.intensity > s.intensity)) s = l;
            }
            if (s == null) return;
            _sonne = s;
            _sonneDrehung = s.transform.rotation;
            _sonneStaerke = s.intensity;
            _sonneFarbe = s.color;
            _umgebungStaerke = RenderSettings.ambientIntensity;
            _umgebungFarbe = RenderSettings.ambientLight;
            _himmelFarbe = RenderSettings.ambientSkyColor;
            _horizontFarbe = RenderSettings.ambientEquatorColor;
            _bodenFarbe = RenderSettings.ambientGroundColor;
            _himmelOriginal = RenderSettings.skybox;
            if (_himmelOriginal != null && _himmelOriginal.HasProperty("_Exposure"))
            {
                _himmelKopie = new Material(_himmelOriginal) { name = _himmelOriginal.name + " (Tageslauf)" };
                _himmelBelichtung = _himmelOriginal.GetFloat("_Exposure");
                RenderSettings.skybox = _himmelKopie;
            }
        }

        void Licht(RioWetterDaten d)
        {
            float h = RioUhr.Tagesanteil * 24f;
            float auf = d.sonnenaufgang, unter = d.sonnenuntergang;
            float tag = Mathf.Clamp01((h - auf) / (unter - auf));
            bool istTag = h >= auf && h <= unter;
            // Sonnenhoehe 0..1 (sin ueber den Tag), unter dem Horizont negativ
            float hoehe = istTag ? Mathf.Sin(tag * Mathf.PI) : -Mathf.Sin(Mathf.Repeat(h - unter, 24f) / (24f - (unter - auf)) * Mathf.PI);
            // Weicher Uebergang um den Horizont (Daemmerung)
            float hell = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.06f, 0.12f, hoehe));

            var basis = _sonneDrehung.eulerAngles;
            float gier = basis.y + Mathf.Lerp(-80f, 80f, istTag ? tag : 0.5f);
            float nick = istTag ? Mathf.Max(4f, hoehe * d.sonneHoechstens) : 38f;
            _sonne.transform.rotation = Quaternion.Euler(nick, gier, 0f);

            float wetter = Mathf.Lerp(1f, d.bewoelktLicht, _wolken);
            wetter = Mathf.Lerp(wetter, d.regenLicht, _regen);
            float abend = istTag ? Mathf.Clamp01(1f - hoehe * 2.2f) : 0f;
            var tagFarbe = Color.Lerp(_sonneFarbe, d.abendFarbe, abend * 0.85f);
            tagFarbe = Color.Lerp(tagFarbe, Color.Lerp(tagFarbe, new Color(0.75f, 0.8f, 0.86f), 0.6f), _wolken);
            _sonne.color = Color.Lerp(d.mondFarbe, tagFarbe, hell);
            float tagStaerke = _sonneStaerke * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(hoehe * 1.6f)) * wetter;
            _sonne.intensity = Mathf.Lerp(_sonneStaerke * d.nachtLicht, tagStaerke, hell);
            _sonne.shadowStrength = Mathf.Lerp(0.35f, 1f, hell * (1f - 0.5f * _wolken));

            float umgebung = Mathf.Lerp(d.nachtUmgebung, 1f, hell) * Mathf.Lerp(1f, 0.82f, _wolken);
            RenderSettings.ambientIntensity = _umgebungStaerke * umgebung;
            var nachtTon = new Color(0.62f, 0.7f, 1f);
            var ton = Color.Lerp(nachtTon, Color.white, hell);
            RenderSettings.ambientLight = _umgebungFarbe * umgebung * ton;
            RenderSettings.ambientSkyColor = _himmelFarbe * umgebung * ton;
            RenderSettings.ambientEquatorColor = _horizontFarbe * umgebung * ton;
            RenderSettings.ambientGroundColor = _bodenFarbe * umgebung * ton;
            if (_himmelKopie != null)
                _himmelKopie.SetFloat("_Exposure", _himmelBelichtung * Mathf.Lerp(0.18f, 1f, hell) * Mathf.Lerp(1f, 0.7f, _wolken));
        }

        void Zurueckstellen()
        {
            if (_sonne != null)
            {
                _sonne.transform.rotation = _sonneDrehung;
                _sonne.intensity = _sonneStaerke;
                _sonne.color = _sonneFarbe;
                _sonne.shadowStrength = 1f;
                RenderSettings.ambientIntensity = _umgebungStaerke;
                RenderSettings.ambientLight = _umgebungFarbe;
                RenderSettings.ambientSkyColor = _himmelFarbe;
                RenderSettings.ambientEquatorColor = _horizontFarbe;
                RenderSettings.ambientGroundColor = _bodenFarbe;
                _sonne = null;
            }
            if (_himmelKopie != null)
            {
                if (RenderSettings.skybox == _himmelKopie) RenderSettings.skybox = _himmelOriginal;
                Destroy(_himmelKopie);
                _himmelKopie = null;
            }
            if (_tropfen != null) _tropfen.gameObject.SetActive(false);
            if (_rauschen != null) _rauschen.Stop();
        }

        // ------------------------------------------------ Regen

        void Regen(RioWetterDaten d)
        {
            var kamera = Camera.main;
            if (_regen <= 0.001f || kamera == null)
            {
                if (_tropfen != null && _tropfen.gameObject.activeSelf)
                {
                    _emission.rateOverTime = 0f;
                    if (_tropfen.particleCount == 0) _tropfen.gameObject.SetActive(false);
                }
                if (_rauschen != null && _rauschen.isPlaying) _rauschen.Stop();
                return;
            }
            if (_tropfen == null) TropfenBauen(d);
            if (!_tropfen.gameObject.activeSelf) _tropfen.gameObject.SetActive(true);
            var k = kamera.transform;
            _tropfen.transform.position = k.position + Vector3.up * 14f + Vector3.ProjectOnPlane(k.forward, Vector3.up).normalized * 6f;
            _emission.rateOverTime = d.regenTropfen * _regen;

            if (_rauschen == null) RauschenBauen();
            if (!_rauschen.isPlaying) _rauschen.Play();
            _rauschen.volume = d.regenLautstaerke * _regen;
        }

        void TropfenBauen(RioWetterDaten d)
        {
            var go = new GameObject("Regen");
            go.transform.SetParent(transform, false);
            _tropfen = go.AddComponent<ParticleSystem>();
            _tropfen.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _tropfen.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = 1.1f;
            main.startSpeed = 26f;
            main.startSize = 0.035f;
            main.startColor = new Color(0.78f, 0.86f, 0.95f, 0.38f);
            main.gravityModifier = 0.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;
            _emission = _tropfen.emission;
            _emission.rateOverTime = 0f;
            var form = _tropfen.shape;
            form.shapeType = ParticleSystemShapeType.Box;
            form.scale = new Vector3(36f, 0.5f, 36f);
            form.rotation = new Vector3(90f, 0f, 0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 2.2f;
            r.velocityScale = 0.035f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var mat = d.regenMaterial;
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                mat = new Material(shader) { name = "Regen (gerechnet)" };
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            r.sharedMaterial = mat;
            _tropfen.Play();
        }

        void RauschenBauen()
        {
            // Zwei Sekunden weiches Rauschen (gefiltert), nahtlos geloopt
            const int rate = 22050, n = rate * 2;
            var daten = new float[n];
            var zufall = new System.Random(4711);
            float tief = 0f, sehrTief = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)(zufall.NextDouble() * 2.0 - 1.0);
                tief += (w - tief) * 0.18f;
                sehrTief += (w - sehrTief) * 0.03f;
                // Einzelne Tropfen: kurze Klicks
                float klick = zufall.NextDouble() < 0.0015 ? (float)(zufall.NextDouble() * 0.6) : 0f;
                daten[i] = tief * 0.55f + sehrTief * 0.9f + klick;
            }
            // Ende auf den Anfang blenden
            const int blende = 2000;
            for (int i = 0; i < blende; i++)
            {
                float t = i / (float)blende;
                daten[n - blende + i] = Mathf.Lerp(daten[n - blende + i], daten[i], t);
            }
            var clip = AudioClip.Create("Regen", n, 1, rate, false);
            clip.SetData(daten, 0);
            _rauschen = gameObject.AddComponent<AudioSource>();
            _rauschen.clip = clip;
            _rauschen.loop = true;
            _rauschen.spatialBlend = 0f;
            _rauschen.playOnAwake = false;
            _rauschen.priority = 200;
        }
    }
}
