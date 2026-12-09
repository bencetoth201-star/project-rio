using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Lebenspunkte. Die einfachste Fassung von <see cref="IVerwundbar"/>:
    /// zieht Schaden ab, merkt sich das Taumeln und meldet Treffer und Tod.
    /// Wie das aussieht (umfallen, wanken), macht ein anderes Bauteil, das
    /// auf die Ereignisse hoert - der Dummy etwa, spaeter ein NPC.
    ///
    /// Jedes lebende RioLeben steht in <see cref="Alle"/>; Zielhilfe und
    /// Nahkampf suchen dort, statt die Szene abzusuchen.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioLeben : MonoBehaviour, IVerwundbar
    {
        public float lebenMax = 100f;

        [Tooltip("Nach so vielen Sekunden wieder voll da. 0: bleibt tot.")]
        public float wiederkommen;

        [Tooltip("Zielpunkt fuer Zielhilfe und Nahkampf. Leer: 1,2 m ueber dem Ursprung.")]
        public Transform zielpunkt;

        [Tooltip("Ob die Zielhilfe es anzieht. Zielscheiben: nein.")]
        public bool zielhilfe = true;

        [Header("Ruestung (vorerst nur ein Wert fuer das HUD, schuetzt noch nicht)")]
        public float ruestung;
        public float ruestungMax = 100f;
        public float RuestungAnteil => ruestungMax > 0f ? Mathf.Clamp01(ruestung / ruestungMax) : 0f;

        /// <summary>Alle, die gerade da sind.</summary>
        public static readonly List<RioLeben> Alle = new List<RioLeben>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Leeren() => Alle.Clear();

        // -1: noch unberuehrt, dann gilt lebenMax. So stimmt der Wert auch,
        // wenn lebenMax erst nach AddComponent gesetzt wird.
        float _leben = -1f;
        public float Leben { get => _leben < 0f ? lebenMax : _leben; private set => _leben = value; }
        public bool Lebt => Leben > 0f;
        public float Anteil => lebenMax > 0f ? Leben / lebenMax : 0f;

        /// <summary>Bis wann es taumelt (Time.time).</summary>
        public float TaumelnBis { get; private set; } = -1f;
        public bool Taumelt => Time.time < TaumelnBis;

        /// <summary>Der letzte Treffer, fuer Wanken und Umfallen.</summary>
        public RioTreffer LetzterTreffer { get; private set; }

        public event Action<RioTreffer> Getroffen;

        /// <summary>
        /// Jeder Schaden, der wirklich abgezogen wurde - Schuss, Nahkampf,
        /// Atem, spaeter alles andere -, gleich nach dem Abziehen (Leben ist
        /// schon neu). Fuer Rueckmeldung: HUD-Vignette, Lebensring, Ton,
        /// Kamera-Wackler. Getroffen bleibt fuer Treffer-Reaktionen.
        /// </summary>
        public event Action<RioTreffer> OnDamaged;

        public event Action<RioTreffer> Gestorben;
        public event Action Wiederbelebt;

        float _wiederAb = -1f;

        public Vector3 Zielpunkt =>
            zielpunkt != null ? zielpunkt.position : transform.position + Vector3.up * 1.2f;

        void OnEnable() { if (!Alle.Contains(this)) Alle.Add(this); }
        void OnDisable() => Alle.Remove(this);

        public void Treffen(in RioTreffer t)
        {
            if (!Lebt) return;
            LetzterTreffer = t;
            float vorher = Leben;
            Leben = Mathf.Max(0f, Leben - t.schaden);
            if (t.taumeln > 0f) TaumelnBis = Mathf.Max(TaumelnBis, Time.time + t.taumeln);
            Getroffen?.Invoke(t);
            if (Leben < vorher) OnDamaged?.Invoke(t);
            if (!Lebt)
            {
                if (wiederkommen > 0f) _wiederAb = Time.time + wiederkommen;
                Gestorben?.Invoke(t);
            }
        }

        /// <summary>Lebenspunkte dazu, hoechstens bis lebenMax (nur lebend; Heal aus der Schnellleiste).</summary>
        public void Heilen(float menge)
        {
            if (!Lebt || menge <= 0f) return;
            Leben = Mathf.Min(lebenMax, Leben + menge);
        }

        /// <summary>Volle Lebenspunkte, sofort.</summary>
        public void Heilen()
        {
            bool war = Lebt;
            Leben = lebenMax;
            TaumelnBis = -1f;
            _wiederAb = -1f;
            if (!war) Wiederbelebt?.Invoke();
        }

        void Update()
        {
            if (_wiederAb > 0f && Time.time >= _wiederAb) Heilen();
        }
    }
}
