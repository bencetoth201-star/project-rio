using System.Collections;
using System.Collections.Generic;
using Rio.Figur;
using Rio.Inventar;
using Rio.Kampf;
using Rio.Player;
using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Was die Shop-Apps in der Welt tun, auch bei zugeklapptem Handy:
    ///
    /// Speicher (Imóveis): an jedem eigenen Haus mit Speicher steht ein
    /// <see cref="RioLager"/> fuer Bricks (die Schnellleiste zeigt dort
    /// Ein-/Auslagern). Der Ort des Hauses kann auf einem Dach liegen (vom
    /// Werkzeug von oben gesucht): steht die Figur waagrecht nah genug, geht
    /// das Lager auf ihre Hoehe, so ist es von der Strasse wie vom Dach da.
    /// </summary>
    public class RioShopWelt : MonoBehaviour
    {
        static RioShopWelt _da;
        static readonly Dictionary<string, RioLager> _lager = new Dictionary<string, RioLager>();
        static readonly Dictionary<RioLager, Vector3> _orte = new Dictionary<RioLager, Vector3>();

        float _naechstesLager;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _da = null;
            _lager.Clear();
            _orte.Clear();
        }

        static RioShopWelt Da
        {
            get
            {
                if (_da != null) return _da;
                var go = new GameObject("RioShopWelt");
                DontDestroyOnLoad(go);
                return _da = go.AddComponent<RioShopWelt>();
            }
        }

        /// <summary>Lager am Haus an oder weg.</summary>
        public static void HausLager(RioImmobilie h, bool an)
        {
            if (h == null) return;
            string id = h.Id;
            if (!an)
            {
                if (_lager.TryGetValue(id, out var weg) && weg != null)
                {
                    _orte.Remove(weg);
                    Destroy(weg.gameObject);
                }
                _lager.Remove(id);
                return;
            }
            if (_lager.TryGetValue(id, out var da) && da != null) return;
            var go = new GameObject("Speicher_" + id);
            go.transform.SetParent(Da.transform, false);
            go.transform.position = h.ort;
            var l = go.AddComponent<RioLager>();
            l.anzeigeName = "Speicher " + h.anzeigeName;
            l.reichweite = 6f;
            _lager[id] = l;
            _orte[l] = h.ort;
        }

        /// <summary>Lager auf die Hoehe der Figur, wenn sie waagrecht nah ist (sonst am Ort des Hauses).</summary>
        static void LagerNachziehen(Transform figur)
        {
            foreach (var paar in _orte)
            {
                var l = paar.Key;
                if (l == null) continue;
                var ort = paar.Value;
                if (figur != null)
                {
                    var d = figur.position - ort;
                    d.y = 0f;
                    if (d.sqrMagnitude <= (l.reichweite + 3f) * (l.reichweite + 3f)) ort.y = figur.position.y;
                }
                l.transform.position = ort;
            }
        }

        void Update()
        {
            if (_orte.Count > 0 && Time.unscaledTime >= _naechstesLager)
            {
                _naechstesLager = Time.unscaledTime + 0.25f;
                LagerNachziehen(Figur());
            }
        }

        /// <summary>Die Spielfigur (Wurzel), sonst null.</summary>
        internal static Transform Figur()
        {
            var s = RioKampfStatus.Spieler;
            if (s != null && s.Wurzel != null) return s.Wurzel;
            var c = FindAnyObjectByType<BlockCharacterController>();
            return c != null ? c.transform : null;
        }
    }
}
