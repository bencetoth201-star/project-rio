using Rio.Player;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Kugel-Kamera: bei einem Kopfschuss oder Kill auf Distanz fliegt die
    /// Kamera der Kugel hinterher, in Zeitlupe, und bleibt nach dem
    /// Einschlag einen Moment auf dem Ziel.
    ///
    /// Entschieden wird beim Schuss (RioFigurSchuss rechnet die Bahn
    /// vorab mit <see cref="RioGeschosse.Bahn"/>): trifft sie einen Kopf
    /// oder genug Schaden fuer einen Kill, ab RioWaffenDaten.kugelKameraAb
    /// Metern, dann <see cref="Versuchen"/>. Hoechstens einmal in
    /// RioGefuehlWerte.kugelKameraPause Sekunden.
    ///
    /// Abschaltbar: RioGefuehlWerte.kugelKamera fuer alle, Taste K fuer
    /// den Spieler (in PlayerPrefs gemerkt).
    ///
    /// Waehrend sie laeuft, ist ThirdPersonCamera.Uebernommen gesetzt; die
    /// Kamera gehoert dann hier. Die Zeitlupe kommt von RioZeitlupe, so
    /// dass Waffenrad und Hitstop Vorrang behalten.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class RioKugelKamera : MonoBehaviour
    {
        const string Merken = "rio_kugelkamera";
        const float FlugFov = 50f;

        static RioKugelKamera _da;
        static int _ein = -1;
        static float _naechste;

        /// <summary>Wann zuletzt umgeschaltet wurde (fuer die Meldung im HUD).</summary>
        public static float GeschaltetUm { get; private set; } = -99f;

        int _phase;          // 0 aus, 1 Flug, 2 Nachher
        int _nummer;
        float _bis, _notAus, _fov;
        Vector3 _einschlag, _lage;
        bool _eingeschlagen;
        Camera _kamera;
        Transform _kugel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _da = null;
            _ein = -1;
            _naechste = 0f;
            GeschaltetUm = -99f;
        }

        /// <summary>Fliegt die Kamera gerade mit?</summary>
        public static bool Aktiv => _da != null && _da._phase != 0;

        /// <summary>Vom Spieler eingeschaltet (Taste K). Gemerkt.</summary>
        public static bool Eingeschaltet
        {
            get
            {
                if (_ein < 0) _ein = PlayerPrefs.GetInt(Merken, 1);
                return _ein == 1;
            }
            set
            {
                _ein = value ? 1 : 0;
                PlayerPrefs.SetInt(Merken, _ein);
                PlayerPrefs.Save();
                GeschaltetUm = Time.unscaledTime;
                if (!value && Aktiv) _da.Ende();
            }
        }

        public static void Umschalten() => Eingeschaltet = !Eingeschaltet;

        /// <summary>Darf jetzt eine starten? (Ein, keine laeuft, Pause vorbei.)</summary>
        public static bool Moeglich =>
            RioGefuehlWerte.Da.kugelKamera && Eingeschaltet && !Aktiv
            && Time.unscaledTime >= _naechste && !Rio.Waffenrad.RioWaffenrad.IstOffen;

        /// <summary>
        /// Der Kugel mit dieser Nummer folgen. flugzeit: wie lange sie in
        /// echter Zeit bis zum Ziel braucht (fuer die Staerke der Zeitlupe).
        /// </summary>
        public static bool Versuchen(int nummer, float flugzeit)
        {
            if (!Moeglich || nummer <= 0 || Camera.main == null) return false;
            if (_da == null)
            {
                var go = new GameObject("RioKugelKamera");
                DontDestroyOnLoad(go);
                _da = go.AddComponent<RioKugelKamera>();
            }
            _da.Starten(nummer, flugzeit);
            return true;
        }

        void OnEnable() => RioGeschosse.Eingeschlagen += Einschlag;
        void OnDisable()
        {
            RioGeschosse.Eingeschlagen -= Einschlag;
            if (_phase != 0) Ende();
        }

        void Starten(int nummer, float flugzeit)
        {
            var w = RioGefuehlWerte.Da;
            _kamera = Camera.main;
            _fov = _kamera.fieldOfView;
            _nummer = nummer;
            _phase = 1;
            _eingeschlagen = false;
            _notAus = Time.unscaledTime + w.kugelKameraFlug * 3f + w.kugelKameraNachher + 1f;
            RioGeschosse.SpurAus(nummer);
            ThirdPersonCamera.Uebernommen = true;

            // So langsam, dass der Flug etwa kugelKameraFlug Sekunden dauert
            float faktor = Mathf.Clamp(flugzeit / Mathf.Max(0.1f, w.kugelKameraFlug), 0.03f, 0.4f);
            RioZeitlupe.Ausloesen(faktor, 30f, 0.2f);

            if (_kugel == null) KugelBauen();
            Folgen();
        }

        void Einschlag(int nummer, Vector3 punkt, Vector3 richtung)
        {
            if (_phase != 1 || nummer != _nummer) return;
            _einschlag = punkt;
            _eingeschlagen = true;
        }

        void LateUpdate()
        {
            if (_phase == 0) return;
            if (_kamera == null || Time.unscaledTime > _notAus || Rio.Waffenrad.RioWaffenrad.IstOffen)
            {
                Ende();
                return;
            }
            if (_phase == 1)
            {
                if (Folgen()) return;
                // Eingeschlagen (oder verloren): stehen bleiben, aufs Ziel sehen
                _phase = 2;
                _bis = Time.unscaledTime + RioGefuehlWerte.Da.kugelKameraNachher;
                if (_kugel != null) _kugel.gameObject.SetActive(false);
                if (!_eingeschlagen) _einschlag = _lage + _kamera.transform.forward * 3f;
                RioZeitlupe.Faktor(0.18f);
            }
            if (_phase == 2)
            {
                if (Time.unscaledTime >= _bis) { Ende(); return; }
                // Langsam an den Einschlag heran und darauf
                var t = _kamera.transform;
                Vector3 hin = _einschlag - t.position;
                float weit = hin.magnitude;
                if (weit > 2.2f)
                    t.position += hin / weit * Mathf.Min(weit - 2.2f, 1.5f * Time.unscaledDeltaTime);
                if (weit > 0.01f)
                    t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(hin),
                                                  1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
            }
        }

        /// <summary>Kamera hinter die Kugel. False, wenn die Kugel nicht mehr fliegt.</summary>
        bool Folgen()
        {
            if (!RioGeschosse.Lage(_nummer, out var lage, out var tempo) || tempo.sqrMagnitude < 1f)
                return false;
            var w = RioGefuehlWerte.Da;
            Vector3 vorn = tempo.normalized;
            Vector3 seite = Vector3.Cross(Vector3.up, vorn).normalized;
            _lage = lage;
            var t = _kamera.transform;
            t.position = lage - vorn * w.kugelKameraAbstand + Vector3.up * 0.10f + seite * 0.12f;
            t.rotation = Quaternion.LookRotation(lage + vorn * 6f - t.position);
            _kamera.fieldOfView = FlugFov;
            if (_kugel != null)
            {
                _kugel.gameObject.SetActive(true);
                _kugel.SetPositionAndRotation(lage, Quaternion.LookRotation(vorn));
            }
            return true;
        }

        void Ende()
        {
            _phase = 0;
            if (_kugel != null) _kugel.gameObject.SetActive(false);
            if (_kamera != null) _kamera.fieldOfView = _fov;
            ThirdPersonCamera.Uebernommen = false;
            RioZeitlupe.Beenden(0.2f);
            _naechste = Time.unscaledTime + RioGefuehlWerte.Da.kugelKameraPause;
        }

        void KugelBauen()
        {
            // Ein Geschoss zum Ansehen: Messing, spitz genug, dass man die Richtung sieht
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "KugelZumAnsehen";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            var form = new GameObject("Form").transform;
            form.SetParent(transform, false);
            go.transform.SetParent(form, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(0.012f, 0.022f, 0.012f);
            var r = go.GetComponent<MeshRenderer>();
            var m = RioKampfMittel.Da;
            if (m != null && m.flach != null) r.sharedMaterial = m.flach;
            var block = new MaterialPropertyBlock();
            var messing = new Color(0.78f, 0.6f, 0.26f);
            block.SetColor("_BaseColor", messing);
            block.SetColor("_Color", messing);
            r.SetPropertyBlock(block);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _kugel = form;
            _kugel.gameObject.SetActive(false);
        }
    }
}
