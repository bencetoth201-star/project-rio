using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Was man an der Einschlagstelle sieht: je nach Material Funken,
    /// Staub, Splitter, Erdbrocken, Glas - und Blut, wenn jemand getroffen
    /// wird. Dazu Einschussloecher und Rauch an der Muendung.
    ///
    /// | Material | Effekt |
    /// |---|---|
    /// | Stein (Beton, Putz) | Staubwolke, graue Splitter, ein paar Funken |
    /// | Metall | viele Funken, helles Loch |
    /// | Holz | braune Splitter, wenig Staub |
    /// | Erde | Erdbrocken und brauner Staub |
    /// | Glas | helle Scherben |
    /// | Fleisch | Blutnebel und Tropfen (kein Loch) |
    ///
    /// Woraus etwas ist, sagt <see cref="RioOberflaeche"/>.
    ///
    /// Fuenf Partikelsysteme fuer die ganze Welt, nicht eines je Schuss.
    /// Ein Einschlag schiebt ein paar Partikel hinein (Emit mit festen
    /// Parametern), das legt nichts an. Die Einschussloecher sind ein
    /// Ring aus hoechstens <see cref="Loecher"/> Stueck: das neueste
    /// ersetzt das aelteste. Die Menge richtet sich nach der Effektstufe
    /// (RioGefuehlWerte.Menge).
    ///
    /// Materialien aus <see cref="RioKampfMittel"/>; fehlen sie, gibt es
    /// keine Effekte, aber auch keinen Fehler.
    /// </summary>
    public static class RioTrefferEffekte
    {
        public const int Loecher = 64;

        static ParticleSystem _funken, _staub, _splitter, _rauch, _loch;
        static ParticleSystem.Particle[] _lochTeile;
        static int _lochNaechstes, _lochZahl;
        static bool _gebaut;
        static float _rest;   // Bruchteile beim Herunterrechnen der Menge
        static float _ferne = 1f;   // Vergroesserung fuer weit entfernte Einschlaege

        // Rio-Farben und Materialfarben
        static readonly Color32 Funke = new Color32(0xFF, 0xD9, 0x8A, 0xFF);
        static readonly Color32 StaubFarbe = new Color32(0x9A, 0x8A, 0x72, 0xB0);
        static readonly Color32 SteinSplitter = new Color32(0x8C, 0x86, 0x7C, 0xFF);
        static readonly Color32 HolzSplitter = new Color32(0x7A, 0x55, 0x30, 0xFF);
        static readonly Color32 HolzStaub = new Color32(0xB8, 0x98, 0x6A, 0x90);
        static readonly Color32 ErdBrocken = new Color32(0x4A, 0x36, 0x24, 0xFF);
        static readonly Color32 ErdStaub = new Color32(0x7A, 0x60, 0x44, 0xB8);
        static readonly Color32 Scherbe = new Color32(0xD8, 0xE8, 0xF0, 0xE0);
        static readonly Color32 BlutNebel = new Color32(0x6E, 0x0E, 0x0C, 0xC8);
        static readonly Color32 BlutTropfen = new Color32(0x58, 0x08, 0x06, 0xFF);
        static readonly Color32 RauchFarbe = new Color32(0xB4, 0xB0, 0xA6, 0x5C);
        static readonly Color32 LochFarbe = new Color32(0x14, 0x12, 0x10, 0xF0);
        static readonly Color32 LochMetall = new Color32(0x5A, 0x5A, 0x5C, 0xF0);
        static readonly Color32 LochHolz = new Color32(0x22, 0x16, 0x0C, 0xF0);
        static readonly Color32 LochGlas = new Color32(0xE6, 0xEE, 0xF4, 0xD0);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _funken = _staub = _splitter = _rauch = _loch = null;
            _lochTeile = null;
            _lochNaechstes = _lochZahl = 0;
            _gebaut = false;
            _rest = 0f;
        }

        /// <summary>Schuss trifft eine Wand, den Boden, ein Auto (wie Stein).</summary>
        public static void Einschlag(Vector3 punkt, Vector3 normale, bool loch) =>
            Einschlag(punkt, normale, loch, RioMaterial.Stein);

        /// <summary>Schuss trifft etwas aus diesem Material.</summary>
        public static void Einschlag(Vector3 punkt, Vector3 normale, bool loch, RioMaterial material)
        {
            if (!Bereit()) return;
            Ferne(punkt);
            switch (material)
            {
                case RioMaterial.Metall:
                    Funken(punkt, normale, Zahl(14), 1.4f);
                    Staub(punkt, normale, StaubFarbe, Zahl(1), 0.7f);
                    if (loch) Loch(punkt, normale, LochMetall, 0.8f);
                    break;
                case RioMaterial.Holz:
                    Splitter(punkt, normale, HolzSplitter, Zahl(8), 0.9f, 0.035f);
                    Staub(punkt, normale, HolzStaub, Zahl(3), 0.8f);
                    if (loch) Loch(punkt, normale, LochHolz, 1f);
                    break;
                case RioMaterial.Erde:
                    Splitter(punkt, normale, ErdBrocken, Zahl(7), 1.1f, 0.05f);
                    Staub(punkt, normale, ErdStaub, Zahl(6), 1.3f);
                    if (loch) Loch(punkt, normale, LochHolz, 1.3f);
                    break;
                case RioMaterial.Glas:
                    Splitter(punkt, normale, Scherbe, Zahl(10), 1.2f, 0.03f);
                    Funken(punkt, normale, Zahl(2), 0.6f);
                    if (loch) Loch(punkt, normale, LochGlas, 1.4f);
                    break;
                case RioMaterial.Fleisch:
                    Koerper(punkt, normale, 1f);
                    break;
                default:
                    Staub(punkt, normale, StaubFarbe, Zahl(5), 1f);
                    Splitter(punkt, normale, SteinSplitter, Zahl(5), 0.8f, 0.03f);
                    Funken(punkt, normale, Zahl(3), 0.8f);
                    if (loch) Loch(punkt, normale, LochFarbe, 1f);
                    break;
            }
        }

        /// <summary>
        /// Schuss oder Schlag trifft jemanden: Blutnebel und Tropfen in
        /// Schussrichtung. staerke 1 ein Schuss, darunter Schlaege.
        /// </summary>
        public static void Koerper(Vector3 punkt, Vector3 normale, float staerke = 1f)
        {
            if (!Bereit()) return;
            Ferne(punkt);
            Staub(punkt, normale, BlutNebel, Zahl(3 * staerke + 1), 0.7f);
            Splitter(punkt, normale, BlutTropfen, Zahl(6 * staerke), 0.8f, 0.022f);
        }

        /// <summary>
        /// Rauch, etwa an der Muendung nach Dauerfeuer. Steigt langsam auf.
        /// </summary>
        public static void Rauch(Vector3 punkt, Vector3 richtung, float staerke)
        {
            if (!Bereit() || RioGefuehlWerte.Stufe == RioEffektStufe.Niedrig) return;
            var p = new ParticleSystem.EmitParams();
            p.position = punkt;
            p.velocity = richtung * Random.Range(0.15f, 0.45f) + Vector3.up * Random.Range(0.1f, 0.3f)
                         + Random.insideUnitSphere * 0.08f;
            p.startLifetime = Random.Range(1.1f, 1.9f);
            p.startSize = Random.Range(0.12f, 0.22f) * Mathf.Lerp(0.7f, 1.3f, staerke);
            p.rotation = Random.Range(0f, 360f);
            var c = RauchFarbe;
            c.a = (byte)Mathf.RoundToInt(c.a * Mathf.Clamp01(0.5f + staerke * 0.5f));
            p.startColor = c;
            _rauch.Emit(p, 1);
        }

        /// <summary>
        /// Weit weg waere ein Einschlag nur ein paar Pixel gross - auf dem
        /// Handy unsichtbar. Ab 12 m waechst er mit der Entfernung mit,
        /// hoechstens auf das 3,5-fache (bei 42 m), so liest man Treffer
        /// auch auf Distanz.
        /// </summary>
        static void Ferne(Vector3 punkt)
        {
            var kamera = Camera.main;
            float abstand = kamera != null ? Vector3.Distance(kamera.transform.position, punkt) : 0f;
            _ferne = Mathf.Clamp(abstand / 12f, 1f, 3.5f);
        }

        /// <summary>Wie viele Partikel bei dieser Effektstufe, ohne Bruchteile zu verlieren.</summary>
        static int Zahl(float voll)
        {
            float n = voll * RioGefuehlWerte.Menge + _rest;
            int ganz = Mathf.FloorToInt(n);
            _rest = n - ganz;
            return ganz;
        }

        static bool Bereit()
        {
            if (_gebaut) return _staub != null;
            _gebaut = true;
            var m = RioKampfMittel.Da;
            if (m == null || m.staub == null || m.funken == null || m.loch == null) return false;

            var wurzel = new GameObject("RioTrefferEffekte");
            Object.DontDestroyOnLoad(wurzel);

            _funken = Bauen(wurzel.transform, "Funken", m.funken, 220, true);
            var r = _funken.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 1.5f;
            var main = _funken.main;
            main.gravityModifier = 1.2f;

            _staub = Bauen(wurzel.transform, "Staub", m.staub, 180, true);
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

            // Splitter, Brocken, Scherben, Tropfen: kleine Punkte, die fallen
            _splitter = Bauen(wurzel.transform, "Splitter", m.staub, 240, true);
            var spMain = _splitter.main;
            spMain.gravityModifier = 1.4f;
            var spFarbe = _splitter.colorOverLifetime;
            spFarbe.enabled = true;
            var spVerlauf = new Gradient();
            spVerlauf.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            spFarbe.color = spVerlauf;

            // Rauch: gross, langsam, steigt
            _rauch = Bauen(wurzel.transform, "Rauch", m.staub, 120, true);
            var rGroesse = _rauch.sizeOverLifetime;
            rGroesse.enabled = true;
            rGroesse.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 2.6f));
            var rFarbe = _rauch.colorOverLifetime;
            rFarbe.enabled = true;
            var rVerlauf = new Gradient();
            rVerlauf.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            rFarbe.color = rVerlauf;
            var rMain = _rauch.main;
            rMain.gravityModifier = -0.03f;
            var rDreh = _rauch.rotationOverLifetime;
            rDreh.enabled = true;
            rDreh.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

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

        static void Funken(Vector3 punkt, Vector3 normale, int zahl, float tempo)
        {
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < zahl; i++)
            {
                Vector3 weg = (normale + Random.insideUnitSphere * 0.9f).normalized;
                p.position = punkt + normale * 0.02f;
                p.velocity = weg * Random.Range(2.5f, 6f) * tempo * Mathf.Sqrt(_ferne);
                p.startLifetime = Random.Range(0.08f, 0.22f) * Mathf.Lerp(1f, tempo, 0.5f);
                p.startSize = Random.Range(0.018f, 0.035f) * _ferne;
                p.startColor = Funke;
                _funken.Emit(p, 1);
            }
        }

        static void Staub(Vector3 punkt, Vector3 normale, Color32 farbe, int zahl, float groesse)
        {
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < zahl; i++)
            {
                Vector3 weg = (normale + Random.insideUnitSphere * 0.6f).normalized;
                p.position = punkt + normale * 0.04f;
                p.velocity = weg * Random.Range(0.5f, 1.6f) * Mathf.Sqrt(_ferne);
                p.startLifetime = Random.Range(0.45f, 0.85f);
                p.startSize = Random.Range(0.2f, 0.36f) * groesse * _ferne;
                p.rotation = Random.Range(0f, 360f);
                p.startColor = farbe;
                _staub.Emit(p, 1);
            }
        }

        static void Splitter(Vector3 punkt, Vector3 normale, Color32 farbe, int zahl, float tempo, float groesse)
        {
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < zahl; i++)
            {
                Vector3 weg = (normale + Random.insideUnitSphere * 0.75f).normalized;
                p.position = punkt + normale * 0.03f;
                p.velocity = weg * Random.Range(1.5f, 4f) * tempo * Mathf.Sqrt(_ferne);
                p.startLifetime = Random.Range(0.35f, 0.7f);
                p.startSize = Random.Range(0.9f, 1.8f) * groesse * Mathf.Sqrt(_ferne);
                p.startColor = farbe;
                _splitter.Emit(p, 1);
            }
        }

        static void Loch(Vector3 punkt, Vector3 normale, Color32 farbe, float groesse)
        {
            // Ins Feld schreiben und das ganze Feld setzen: so ersetzt das
            // neueste Loch das aelteste. 64 Partikel zu kopieren kostet nichts.
            var t = new ParticleSystem.Particle
            {
                position = punkt + normale * 0.008f,
                rotation3D = Quaternion.LookRotation(-normale).eulerAngles
                             + new Vector3(0f, 0f, Random.Range(0f, 360f)),
                startSize = Random.Range(0.045f, 0.065f) * groesse,
                startColor = farbe,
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
