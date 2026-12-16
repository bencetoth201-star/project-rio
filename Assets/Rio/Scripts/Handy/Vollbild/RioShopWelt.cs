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
    /// Treffen (Escort): kommt die Figur in die Naehe des gebuchten
    /// Treffpunkts (6 m), blendet der Schirm schwarz, die Zeit springt
    /// weiter, Leben und Ausdauer sind danach voll - mehr nicht, keine
    /// Inhalte, keine Animationen. Danach ist die Buchung erledigt.
    ///
    /// Speicher (Imóveis): an jedem eigenen Haus mit Speicher steht ein
    /// <see cref="RioLager"/> fuer Bricks (die Schnellleiste zeigt dort
    /// Ein-/Auslagern). Der Ort des Hauses kann auf einem Dach liegen (vom
    /// Werkzeug von oben gesucht): steht die Figur waagrecht nah genug, geht
    /// das Lager auf ihre Hoehe, so ist es von der Strasse wie vom Dach da.
    /// </summary>
    public class RioShopWelt : MonoBehaviour
    {
        const float TreffAbstand = 6f;

        static RioShopWelt _da;
        static RioEscortProfil _treffen;
        static readonly Dictionary<string, RioLager> _lager = new Dictionary<string, RioLager>();
        static readonly Dictionary<RioLager, Vector3> _orte = new Dictionary<RioLager, Vector3>();

        bool _blendet;
        float _naechstesLager;
        Canvas _canvas;
        CanvasGroup _schwarz;
        TextMeshProUGUI _text;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _da = null;
            _treffen = null;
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

        /// <summary>Das gebuchte Treffen (null: keins).</summary>
        public static RioEscortProfil Gebucht => _treffen;

        /// <summary>Treffen merken (null: abgesagt oder erledigt).</summary>
        public static void Treffen(RioEscortProfil p)
        {
            _treffen = p;
            if (p != null) _ = Da;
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

            if (_treffen == null || _blendet || RioHandy.IstOffen || RioVollbild.IstOffen) return;
            var figur = Figur();
            if (figur == null) return;
            var d = figur.position - _treffen.treffpunkt;
            d.y = 0f;
            if (d.sqrMagnitude > TreffAbstand * TreffAbstand) return;
            StartCoroutine(Blende(_treffen, figur));
        }

        /// <summary>Die Spielfigur (Wurzel), sonst null.</summary>
        internal static Transform Figur()
        {
            var s = RioKampfStatus.Spieler;
            if (s != null && s.Wurzel != null) return s.Wurzel;
            var c = FindAnyObjectByType<BlockCharacterController>();
            return c != null ? c.transform : null;
        }

        IEnumerator Blende(RioEscortProfil p, Transform figur)
        {
            _blendet = true;
            Bauen();
            _text.text = "Ein ruhiger Abend mit " + p.anzeigeName + " in " + p.viertel + " …";
            _canvas.gameObject.SetActive(true);
            bool sperrteSelbst = !BlockCharacterController.AllesGesperrt;
            BlockCharacterController.AllesGesperrt = true;

            yield return Blenden(0f, 1f, 0.7f);

            // Im Schwarzen: Zeit vergeht, Leben und Ausdauer voll, Buchung erledigt
            RioUhr.Stellen(0, RioUhr.Minute + Mathf.Max(0, p.minuten));
            var leben = figur != null ? figur.GetComponentInParent<RioLeben>() : null;
            if (leben == null && figur != null) leben = figur.GetComponentInChildren<RioLeben>();
            if (leben != null && leben.Lebt) leben.Heilen();
            var sprint = figur != null ? figur.GetComponentInChildren<RioFigurSprint>() : null;
            if (sprint == null) sprint = FindAnyObjectByType<RioFigurSprint>();
            if (sprint != null) sprint.AusdauerVoll();
            if (RioWegpunkt.Gesetzt && (RioWegpunkt.Ort - p.treffpunkt).sqrMagnitude < 1f) RioWegpunkt.Loeschen();
            RioAppEscort.Beenden();

            float bis = Time.unscaledTime + 1.6f;
            while (Time.unscaledTime < bis) yield return null;

            yield return Blenden(1f, 0f, 0.9f);
            _canvas.gameObject.SetActive(false);
            if (sperrteSelbst && !RioVollbild.IstOffen) BlockCharacterController.AllesGesperrt = false;
            RioInventar.Melden("Erholt: Leben und Ausdauer voll");
            _blendet = false;
        }

        IEnumerator Blenden(float von, float bis, float dauer)
        {
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / dauer);
                _schwarz.alpha = Mathf.Lerp(von, bis, Mathf.SmoothStep(0f, 1f, t));
                _text.alpha = Mathf.Clamp01((_schwarz.alpha - 0.6f) / 0.4f);
                yield return null;
            }
        }

        void Bauen()
        {
            if (_canvas != null) return;
            var go = new GameObject("Blende", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(transform, false);
            // Ueber allem ausser der Versionsnummer (400)
            RioUi.Leinwand(go, 300, out _canvas);
            var grund = RioUi.Bild("Schwarz", go.transform, RioUi.Weiss, Color.black);
            RioUi.Strecken(grund.rectTransform, -8f);
            grund.raycastTarget = false;
            _schwarz = go.AddComponent<CanvasGroup>();
            _schwarz.blocksRaycasts = false;
            _schwarz.alpha = 0f;
            _text = RioUi.Text("Text", go.transform, 40f, RioSchrift.Text, RioHandyFarben.Sand);
            RioUi.Strecken(_text.rectTransform, 80f);
            _text.textWrappingMode = TextWrappingModes.Normal;
            go.SetActive(false);
        }
    }
}
