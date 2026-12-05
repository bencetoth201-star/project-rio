using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Was man an der Einschlagstelle sieht: Funken, Staub, Einschussloch.
    ///
    /// Drei Partikelsysteme fuer die ganze Welt, nicht eines je Schuss.
    /// Ein Einschlag schiebt ein paar Partikel hinein (Emit mit festen
    /// Parametern), das legt nichts an. Die Einschussloecher sind ein
    /// Ring aus hoechstens <see cref="Loecher"/> Stueck: das neueste
    /// ersetzt das aelteste, statt dass neue einfach nicht mehr kommen.
    ///
    /// Materialien aus <see cref="RioKampfMittel"/>; fehlen sie, gibt es
    /// keine Effekte, aber auch keinen Fehler.
    /// </summary>
    public static class RioTrefferEffekte
    {
        public const int Loecher = 64;

        static ParticleSystem _funken, _staub, _loch;
        static ParticleSystem.Particle[] _lochTeile;
        static int _lochNaechstes, _lochZahl;
        static bool _gebaut;

        // Rio-Farben
        static readonly Color32 Sand = new Color32(0xD8, 0xC3, 0xA0, 0xFF);
        static readonly Color32 Funke = new Color32(0xFF, 0xD9, 0x8A, 0xFF);
        static readonly Color32 StaubFarbe = new Color32(0x9A, 0x8A, 0x72, 0xB0);
        static readonly Color32 KoerperFarbe = new Color32(0x5A, 0x3E, 0x2B, 0xC8);
        static readonly Color32 LochFarbe = new Color32(0x14, 0x12, 0x10, 0xF0);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _funken = _staub = _loch = null;
            _lochTeile = null;
            _lochNaechstes = _lochZahl = 0;
            _gebaut = false;
        }

        /// <summary>Schuss trifft eine Wand, den Boden, ein Auto.</summary>
        public static void Einschlag(Vector3 punkt, Vector3 normale, bool loch)
        {
            if (!Bereit()) return;
            Staub(punkt, normale, StaubFarbe, 4);
            Funken(punkt, normale, 6);
            if (loch) Loch(punkt, normale);
        }

        /// <summary>Schuss oder Schlag trifft jemanden. Kein Blut, nur ein Ruck Stoff.</summary>
        public static void Koerper(Vector3 punkt, Vector3 normale, float staerke = 1f)
        {
            if (!Bereit()) return;
            Staub(punkt, normale, KoerperFarbe, Mathf.RoundToInt(3 * staerke) + 1);
            Funken(punkt, normale, Mathf.RoundToInt(2 * staerke));
        }

        static bool Bereit()
        {
            if (_gebaut) return _staub != null;
            _gebaut = true;
            var m = RioKampfMittel.Da;
            if (m == null || m.staub == null || m.funken == null || m.loch == null) return false;

            var wurzel = new GameObject("RioTrefferEffekte");
            Object.DontDestroyOnLoad(wurzel);

            _funken = Bauen(wurzel.transform, "Funken", m.funken, 160, true);
            var r = _funken.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 1.5f;
            var main = _funken.main;
            main.gravityModifier = 1.2f;

            _staub = Bauen(wurzel.transform, "Staub", m.staub, 140, true);
            var groesse = _staub.sizeOverLifetime;
            groesse.enabled = true;
            groesse.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.6f));
            var farbe = _staub.colorOverLifetime;
            farbe.enabled = true;
            var verlauf = new Gradient();
            verlauf.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            farbe.color = verlauf;
            var staubMain = _staub.main;
            staubMain.gravityModifier = -0.04f;
            var bremsen = _staub.limitVelocityOverLifetime;
            bremsen.enabled = true;
            bremsen.limit = 0.4f;
            bremsen.dampen = 0.2f;

            _loch = Bauen(wurzel.transform, "Loecher", m.loch, Loecher, false);
            var lochRenderer = _loch.GetComponent<ParticleSystemRenderer>();
            lochRenderer.alignment = ParticleSystemRenderSpace.World;
            lochRenderer.sortingFudge = -10f;
            var lochMain = _loch.main;
            lochMain.startRotation3D = true;
            _lochTeile = new ParticleSystem.Particle[Loecher];
            return true;
        }

        static ParticleSystem Bauen(Transform eltern, string name, Material mat, int hoechstens, bool kurz)
        {
            var go = new GameObject(name);
            go.transform.SetParent(eltern, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;   // laeuft immer, ausgeloest wird nur per Emit
            main.duration = 1f;
            main.maxParticles = hoechstens;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            if (!kurz) main.startLifetime = 1e6f;
            var emission = ps.emission;
            emission.enabled = false;
            var form = ps.shape;
            form.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void Funken(Vector3 punkt, Vector3 normale, int zahl)
        {
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < zahl; i++)
            {
                Vector3 weg = (normale + Random.insideUnitSphere * 0.9f).normalized;
                p.position = punkt + normale * 0.02f;
                p.velocity = weg * Random.Range(2.5f, 6f);
                p.startLifetime = Random.Range(0.08f, 0.2f);
                p.startSize = Random.Range(0.012f, 0.025f);
                p.startColor = Funke;
                _funken.Emit(p, 1);
            }
        }

        static void Staub(Vector3 punkt, Vector3 normale, Color32 farbe, int zahl)
        {
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < zahl; i++)
            {
                Vector3 weg = (normale + Random.insideUnitSphere * 0.6f).normalized;
                p.position = punkt + normale * 0.04f;
                p.velocity = weg * Random.Range(0.4f, 1.3f);
                p.startLifetime = Random.Range(0.35f, 0.6f);
                p.startSize = Random.Range(0.08f, 0.16f);
                p.rotation = Random.Range(0f, 360f);
                p.startColor = farbe;
                _staub.Emit(p, 1);
            }
        }

        static void Loch(Vector3 punkt, Vector3 normale)
        {
            // Ins Feld schreiben und das ganze Feld setzen: so ersetzt das
            // neueste Loch das aelteste. 64 Partikel zu kopieren kostet nichts.
            var t = new ParticleSystem.Particle
            {
                position = punkt + normale * 0.008f,
                rotation3D = Quaternion.LookRotation(-normale).eulerAngles
                             + new Vector3(0f, 0f, Random.Range(0f, 360f)),
                startSize = Random.Range(0.045f, 0.065f),
                startColor = LochFarbe,
                startLifetime = 1e6f,
                remainingLifetime = 1e6f,
                velocity = Vector3.zero,
            };
            _lochTeile[_lochNaechstes] = t;
            _lochNaechstes = (_lochNaechstes + 1) % Loecher;
            if (_lochZahl < Loecher) _lochZahl++;
            _loch.SetParticles(_lochTeile, _lochZahl);
        }

        /// <summary>Alle Einschussloecher weg (z. B. Testbereich abbauen).</summary>
        public static void LoecherWeg()
        {
            if (_loch == null) return;
            _lochZahl = 0;
            _lochNaechstes = 0;
            _loch.Clear();
        }
    }
}
