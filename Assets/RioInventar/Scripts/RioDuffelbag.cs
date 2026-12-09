using System;
using System.Collections.Generic;
using Rio.Waffenrad;
using UnityEngine;

namespace Rio.Inventar
{
    /// <summary>
    /// Duffelbag zum Aufheben. Wer sie traegt, hat die hoeheren Limits
    /// (RioInventarDaten: Bricks 10, Waffenrad-Slots 6 ...). Ablegen
    /// (Schnellleiste, Taste V) laesst sie mit allem ueber dem normalen
    /// Limit hier liegen; Aufheben (Knopf in der Naehe, Taste F) nimmt
    /// den Inhalt wieder auf.
    ///
    /// In der Szene: leeres Objekt mit diesem Bauteil (oder das Prefab
    /// RioInventar/Prefabs/Duffelbag). Ohne eigenes Modell baut es sich
    /// eine schlichte Tasche.
    /// </summary>
    [AddComponentMenu("Rio/Duffelbag")]
    public class RioDuffelbag : MonoBehaviour
    {
        [Serializable]
        public class Waffe
        {
            public RioWaffenDaten daten;
            [Tooltip("-1: volles Magazin.")]
            public int magazin = -1;
            public int reserve;
        }

        [Header("Inhalt")]
        public int heals;
        public int packungen;
        public int bricks;
        public List<Waffe> waffen = new List<Waffe>();

        [Tooltip("So nah muss der Spieler sein, um sie aufzuheben (m).")]
        public float reichweite = 2.2f;

        /// <summary>Alle Bags, die gerade in der Welt liegen.</summary>
        public static readonly List<RioDuffelbag> Liegend = new List<RioDuffelbag>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() => Liegend.Clear();

        void Awake()
        {
            if (GetComponentInChildren<Renderer>() == null) AussehenBauen();
        }

        void OnEnable()
        {
            if (!Liegend.Contains(this)) Liegend.Add(this);
        }

        void OnDisable() => Liegend.Remove(this);

        public void Leeren()
        {
            heals = packungen = bricks = 0;
            waffen.Clear();
        }

        /// <summary>Die naechste Bag in Reichweite, oder null.</summary>
        public static RioDuffelbag Naechste(Vector3 p)
        {
            RioDuffelbag beste = null;
            float best = float.MaxValue;
            foreach (var b in Liegend)
            {
                if (b == null) continue;
                float d = (b.transform.position - p).sqrMagnitude;
                if (d <= b.reichweite * b.reichweite && d < best)
                {
                    best = d;
                    beste = b;
                }
            }
            return beste;
        }

        /// <summary>Schlichte Tasche: dunkelgruener Koerper, brauner Griff.</summary>
        void AussehenBauen()
        {
            Teil(PrimitiveType.Capsule, new Vector3(0f, 0.19f, 0f), Quaternion.Euler(0f, 0f, 90f),
                 new Vector3(0.38f, 0.36f, 0.38f), new Color(0.16f, 0.29f, 0.21f));
            Teil(PrimitiveType.Cube, new Vector3(0f, 0.39f, 0f), Quaternion.identity,
                 new Vector3(0.3f, 0.035f, 0.06f), new Color(0.35f, 0.24f, 0.17f));
        }

        void Teil(PrimitiveType art, Vector3 pos, Quaternion dreh, Vector3 groesse, Color farbe)
        {
            var go = GameObject.CreatePrimitive(art);
            go.name = "Aussehen";
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.transform.SetParent(transform, false);
            go.transform.SetLocalPositionAndRotation(pos, dreh);
            go.transform.localScale = groesse;
            var r = go.GetComponent<Renderer>();
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", farbe);
            mpb.SetColor("_Color", farbe);
            r.SetPropertyBlock(mpb);
        }
    }
}
