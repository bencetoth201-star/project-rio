using System;
using Rio.Handy;
using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rio.Inventar
{
    /// <summary>
    /// Heal und Packung mit Animation: Trigger UseHeal / UseDrug auf der
    /// Ebene "Konsum" (Oberkoerper, die Beine gehen weiter). Die Wirkung
    /// kommt erst am Ende per Animation Event "KonsumFertig".
    ///
    /// Waehrenddessen: Waffe weggesteckt (danach wieder in der Hand), kein
    /// Schiessen, kein Waffenrad, kein Waffenwechsel (RioKampfEingabe.Gesperrt),
    /// nicht erneut ausloesbar. Treffer oder Sprint brechen ab, wenn
    /// eingeschaltet; das Item bleibt dann erhalten. Ein kleines Prop
    /// (Spritze, Tuetchen) liegt in der rechten Hand.
    ///
    /// Sitzt am Animator der Spielfigur; die Schnellleiste haengt es an.
    /// Ohne Ebene im Controller wirkt alles sofort (wie vorher).
    /// </summary>
    [DisallowMultipleComponent]
    public class RioKonsum : MonoBehaviour
    {
        public static RioKonsum Spieler { get; private set; }

        /// <summary>Laeuft gerade eine Konsum-Animation (beim Spieler)?</summary>
        public static bool Aktiv => Spieler != null && Spieler._laeuft;

        [Header("Abbruch")]
        [Tooltip("Ein Treffer bricht ab; das Item bleibt erhalten.")]
        public bool abbruchBeiTreffer = true;
        [Tooltip("Sprinten bricht ab; das Item bleibt erhalten.")]
        public bool abbruchBeiSprint = true;
        [Tooltip("Ab diesem Tempo (m/s, Animator-Parameter Tempo) gilt es als Sprint.")]
        public float sprintAb = 3.8f;

        [Header("Ablauf")]
        [Tooltip("Sekunden zum Ein- und Ausblenden der Ebene Konsum.")]
        public float blende = 0.15f;
        [Tooltip("Kommt das Animation Event nicht, wirkt es nach Cliplaenge plus so viel.")]
        public float sicherheit = 0.4f;
        [Tooltip("Waffe waehrenddessen wegstecken und danach wieder nehmen.")]
        public bool waffeWeg = true;

        [Header("Prop in der rechten Hand (Meter, Hand-Knochen)")]
        [Tooltip("Handmitte, gemessen am Mesh der Figur.")]
        public Vector3 griff = new Vector3(0.075f, 0.147f, 0.015f);

        static readonly int TrigHeal = Animator.StringToHash("UseHeal");
        static readonly int TrigDrug = Animator.StringToHash("UseDrug");
        static readonly int ParamTempo = Animator.StringToHash("Tempo");
        const float ClipLaenge = 1.5f;

        Animator _anim;
        int _ebene = -1;
        bool _hatTempo;
        RioLeben _leben;
        Action _wirkung;
        bool _laeuft, _sperrt;
        float _start, _gewicht;
        RioWaffenInventar.Eintrag _waffe;
        Transform _hand;
        GameObject _spritze, _tuete, _prop;

        /// <summary>An den Animator der Figur haengen (einmal).</summary>
        public static RioKonsum Anhaengen(Animator anim, RioLeben leben)
        {
            if (anim == null) return null;
            var k = anim.GetComponent<RioKonsum>();
            if (k == null) k = anim.gameObject.AddComponent<RioKonsum>();
            k.LebenSetzen(leben);
            Spieler = k;
            return k;
        }

        void Awake()
        {
            _anim = GetComponent<Animator>();
            if (_anim == null) return;
            _ebene = _anim.GetLayerIndex(RioKonsumNamen.Ebene);
            foreach (var p in _anim.parameters)
                if (p.nameHash == ParamTempo) _hatTempo = true;
            if (_anim.isHuman) _hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
        }

        void LebenSetzen(RioLeben leben)
        {
            if (_leben == leben) return;
            if (_leben != null) _leben.Getroffen -= Getroffen;
            _leben = leben;
            if (_leben != null) _leben.Getroffen += Getroffen;
        }

        void OnDisable()
        {
            if (_laeuft) Abbrechen(null);
        }

        void OnDestroy()
        {
            if (_leben != null) _leben.Getroffen -= Getroffen;
            if (Spieler == this) Spieler = null;
            if (_spritze != null) Destroy(_spritze);
            if (_tuete != null) Destroy(_tuete);
        }

        // ------------------------------------------------ Ablauf

        /// <summary>
        /// Animation starten; die Wirkung kommt am Ende. false, wenn gerade
        /// schon eine laeuft.
        /// </summary>
        public bool Starten(RioGut gut, Action wirkung)
        {
            if (_laeuft) return false;
            if (_anim == null || _ebene < 0 || !_anim.isActiveAndEnabled)
            {
                wirkung?.Invoke();
                return true;
            }
            _laeuft = true;
            _wirkung = wirkung;
            _start = Time.time;

            var inv = RioWaffenInventar.Spieler;
            _waffe = null;
            if (waffeWeg && inv != null && inv.Aktuell != null && inv.Aktuell != inv.Faust)
            {
                _waffe = inv.Aktuell;
                inv.Waehlen(inv.Faust);
            }
            RioKampfEingabe.Gesperrt = true;
            _sperrt = true;

            _anim.ResetTrigger(TrigHeal);
            _anim.ResetTrigger(TrigDrug);
            _anim.SetTrigger(gut == RioGut.Heal ? TrigHeal : TrigDrug);
            PropZeigen(gut == RioGut.Heal ? Spritze() : Tuete());
            return true;
        }

        /// <summary>Animation Event am Ende der Clips Konsum_Heal und Konsum_Droge.</summary>
        public void KonsumFertig()
        {
            if (!_laeuft) return;
            var w = _wirkung;
            _wirkung = null;
            Beenden();
            w?.Invoke();
        }

        /// <summary>Abbrechen ohne Wirkung; das Item bleibt.</summary>
        public void Abbrechen(string meldung)
        {
            if (!_laeuft) return;
            _wirkung = null;
            Beenden();
            if (!string.IsNullOrEmpty(meldung)) RioInventar.Melden(meldung);
        }

        void Beenden()
        {
            _laeuft = false;
            PropZeigen(null);
            if (_sperrt)
            {
                _sperrt = false;
                if (!RioHandy.IstOffen) RioKampfEingabe.Gesperrt = false;
            }
            var inv = RioWaffenInventar.Spieler;
            if (_waffe != null && inv != null && inv.Aktuell == inv.Faust) inv.Waehlen(_waffe);
            _waffe = null;
        }

        void Getroffen(RioTreffer t)
        {
            if (_laeuft && abbruchBeiTreffer) Abbrechen("Abgebrochen – Treffer");
        }

        void Update()
        {
            if (_anim == null || _ebene < 0) return;

            // Ebene ein- und ausblenden; aus ist sie nur mit Gewicht 0
            float ziel = _laeuft ? 1f : 0f;
            if (_gewicht != ziel)
            {
                _gewicht = Mathf.MoveTowards(_gewicht, ziel, Time.deltaTime / Mathf.Max(0.01f, blende));
                _anim.SetLayerWeight(_ebene, _gewicht);
            }
            if (!_laeuft) return;

            if (_leben != null && !_leben.Lebt) { Abbrechen(null); return; }
            if (RioHandy.IstOffen) { Abbrechen(null); return; }
            if (abbruchBeiSprint && _hatTempo && _anim.GetFloat(ParamTempo) > sprintAb)
            {
                Abbrechen("Abgebrochen – Sprint");
                return;
            }
            // Event verpasst (Animator gedrosselt o. ae.): trotzdem am Ende wirken
            if (Time.time - _start > ClipLaenge + sicherheit)
            {
                KonsumFertig();
                return;
            }
            RioKampfEingabe.Gesperrt = true;
        }

        void LateUpdate()
        {
            // Prop nach der Animation an die Hand
            if (_prop == null || _hand == null) return;
            _prop.transform.SetPositionAndRotation(_hand.position + _hand.rotation * griff,
                                                   _hand.rotation * Quaternion.FromToRotation(Vector3.up, griff.normalized));
        }

        // ------------------------------------------------ Props

        void PropZeigen(GameObject p)
        {
            if (_prop != null && _prop != p) _prop.SetActive(false);
            _prop = p;
            if (_prop == null) return;
            LateUpdate();
            _prop.SetActive(true);
        }

        /// <summary>Spritze, laengs der Hand: Kolben hinten, Nadel ueber die Fingerspitzen hinaus.</summary>
        GameObject Spritze()
        {
            if (_spritze != null) return _spritze;
            _spritze = new GameObject("Prop_Spritze");
            // y ist die Handachse (zu den Fingern)
            Teil(_spritze, PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0.03f), new Vector3(0.024f, 0.05f, 0.024f), new Color(0.92f, 0.94f, 0.95f));
            Teil(_spritze, PrimitiveType.Cylinder, new Vector3(0f, 0.065f, 0.03f), new Vector3(0.017f, 0.035f, 0.017f), new Color(0.43f, 0.70f, 0.37f));
            Teil(_spritze, PrimitiveType.Cylinder, new Vector3(0f, -0.005f, 0.03f), new Vector3(0.01f, 0.018f, 0.01f), new Color(0.35f, 0.24f, 0.17f));
            Teil(_spritze, PrimitiveType.Cylinder, new Vector3(0f, 0.135f, 0.03f), new Vector3(0.003f, 0.025f, 0.003f), new Color(0.75f, 0.77f, 0.8f));
            _spritze.SetActive(false);
            return _spritze;
        }

        /// <summary>Kleines Tuetchen an den Fingerspitzen.</summary>
        GameObject Tuete()
        {
            if (_tuete != null) return _tuete;
            _tuete = new GameObject("Prop_Tuete");
            Teil(_tuete, PrimitiveType.Cube, new Vector3(0.02f, 0.1f, 0.04f), new Vector3(0.045f, 0.055f, 0.012f), new Color(0.93f, 0.91f, 0.86f));
            Teil(_tuete, PrimitiveType.Cube, new Vector3(0.02f, 0.13f, 0.04f), new Vector3(0.047f, 0.006f, 0.014f), new Color(0.18f, 0.37f, 0.24f));
            _tuete.SetActive(false);
            return _tuete;
        }

        static void Teil(GameObject eltern, PrimitiveType art, Vector3 pos, Vector3 groesse, Color farbe)
        {
            var t = GameObject.CreatePrimitive(art);
            Destroy(t.GetComponent<Collider>());
            t.transform.SetParent(eltern.transform, false);
            t.transform.localPosition = pos;
            t.transform.localScale = groesse;
            var r = t.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", farbe);
            mpb.SetColor("_Color", farbe);
            r.SetPropertyBlock(mpb);
        }
    }

    /// <summary>Namen, die Controller-Werkzeug und Laufzeit teilen.</summary>
    public static class RioKonsumNamen
    {
        public const string Ebene = "Konsum";
    }
}
