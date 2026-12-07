using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Eine Liste, die man mit dem Finger (oder der Maus) schiebt. Das
    /// Fenster ist dieses Objekt (mit RectMask2D), der Inhalt haengt oben
    /// daran und ist so hoch, wie die App ihn baut (<see cref="Hoehe"/>).
    /// Der Fokus mit dem Pad schiebt die Liste so, dass der gewaehlte Knopf
    /// zu sehen ist.
    /// </summary>
    public class RioHandyListe : MonoBehaviour
    {
        public RectTransform inhalt;

        float _pos, _schwung;
        bool _haelt;
        static readonly Vector3[] Ecken = new Vector3[4];

        public RectTransform Rt => (RectTransform)transform;

        float Max => inhalt == null ? 0f : Mathf.Max(0f, inhalt.rect.height - Rt.rect.height);

        /// <summary>Hoehe des Inhalts setzen (nach dem Bauen).</summary>
        public void Hoehe(float h)
        {
            if (inhalt == null) return;
            inhalt.sizeDelta = new Vector2(inhalt.sizeDelta.x, h);
            Setzen(_pos);
        }

        /// <summary>Um dy verschieben (positiv: Inhalt nach oben, man sieht weiter unten).</summary>
        public void Ziehen(float dy, float dt)
        {
            Setzen(_pos + dy);
            if (dt > 0f)
            {
                _haelt = true;
                _schwung = Mathf.Lerp(_schwung, dy / dt, 0.5f);
            }
        }

        /// <summary>Nach dem Loslassen weitergleiten.</summary>
        public void Loslassen() => _haelt = false;

        public void Anhalten()
        {
            _schwung = 0f;
            _haelt = false;
        }

        /// <summary>Wo die Liste steht: 0 oben.</summary>
        public float Stand => _pos;

        void Update()
        {
            if (_haelt || Mathf.Abs(_schwung) < 5f) return;
            float dt = Time.unscaledDeltaTime;
            Setzen(_pos + _schwung * dt);
            _schwung *= Mathf.Exp(-dt * 5f);
        }

        public void NachOben()
        {
            _schwung = 0f;
            Setzen(0f);
        }

        public void NachUnten()
        {
            _schwung = 0f;
            Setzen(Max);
        }

        /// <summary>So schieben, dass das Kind ganz zu sehen ist.</summary>
        public void Zeigen(RectTransform kind)
        {
            if (inhalt == null || kind == null || !kind.IsChildOf(inhalt)) return;
            kind.GetWorldCorners(Ecken);
            Vector3 oben = inhalt.InverseTransformPoint(Ecken[1]);
            Vector3 unten = inhalt.InverseTransformPoint(Ecken[0]);
            // inhalt: Pivot oben, y nach unten negativ
            float von = -oben.y, bis = -unten.y, fenster = Rt.rect.height;
            float p = _pos;
            if (von < p) p = von - 8f;
            else if (bis > p + fenster) p = bis - fenster + 8f;
            _schwung = 0f;
            Setzen(p);
        }

        void Setzen(float p)
        {
            _pos = Mathf.Clamp(p, 0f, Max);
            if (inhalt != null) inhalt.anchoredPosition = new Vector2(inhalt.anchoredPosition.x, _pos);
        }
    }
}
