using System.Collections.Generic;
using Rio.Handy;
using Rio.Ui;
using Rio.Waffenrad;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Inventar
{
    /// <summary>
    /// Benachrichtigungen unten mittig (ueber den Kontext-Knoepfen): was der
    /// Spieler bekommt oder abgibt, mit Icon, Menge und Name - "+1 Heal",
    /// "+ R$ 2.500", "Pistole → Tasche" - und kurze Hinweise bzw. Warnungen
    /// (kein Platz, abgebrochen).
    ///
    /// Jeder Eintrag blendet weich ein (einblenden, 0,15 s), bleibt halten
    /// Sekunden und blendet aus. Mehrere stapeln sich nach oben, hoechstens
    /// maxEintraege; gleiche Dinge, solange sie zu sehen sind, werden
    /// zusammengefasst ("+3 Heals" statt dreimal "+1") und bleiben dann
    /// wieder voll stehen.
    ///
    /// Hoert auf RioInventar (Bekommen, Abgegeben, WaffeBewegt,
    /// BargeldGeaendert, Meldung) und auf Heist-Beute (RioBeute.Gestohlen).
    /// Eigene Leinwand ueber allen Menues, nicht antippbar.
    /// </summary>
    public class RioHinweise : MonoBehaviour
    {
        [Tooltip("So lange bleibt ein Eintrag voll stehen (Sekunden).")]
        [SerializeField] float halten = 1.8f;
        [Tooltip("Hoechstens so viele Eintraege gleichzeitig.")]
        [SerializeField] int maxEintraege = 4;
        [Tooltip("Unterkante des Stapels ueber dem Schirmrand (ueber den Kontext-Knoepfen).")]
        [SerializeField] float hoeheUnten = 262f;
        [SerializeField] float eintragHoehe = 76f;

        class Eintrag
        {
            public string schluessel;
            public RectTransform rt;
            public CanvasGroup gruppe;
            public Image akzent, icon;
            public TextMeshProUGUI menge, name;
            public int anzahl;
            public float ab, y;
            public bool raus;
            public float rausAb;
        }

        const float Rand = 18f, IconB = 52f;

        static RioHinweise _da;
        RectTransform _stapel;
        readonly List<Eintrag> _eintraege = new List<Eintrag>();
        readonly Stack<Eintrag> _frei = new Stack<Eintrag>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (_da != null) return;
            var go = new GameObject("RioHinweise");
            DontDestroyOnLoad(go);
            _da = go.AddComponent<RioHinweise>();
        }

        void Awake()
        {
            var sicher = RioUi.Leinwand(gameObject, 260, out _);
            _stapel = RioUi.Kind("Stapel", sicher);
            RioUi.Platz(_stapel, new Vector2(0.5f, 0f), new Vector2(0f, hoeheUnten), new Vector2(900f, 400f));
        }

        void OnEnable()
        {
            RioInventar.Bekommen += Bekommen;
            RioInventar.Abgegeben += Abgegeben;
            RioInventar.WaffeBewegt += WaffeBewegt;
            RioInventar.BargeldGeaendert += Bargeld;
            RioInventar.Meldung += Meldung;
            RioBeute.Gestohlen += Beute;
        }

        void OnDisable()
        {
            RioInventar.Bekommen -= Bekommen;
            RioInventar.Abgegeben -= Abgegeben;
            RioInventar.WaffeBewegt -= WaffeBewegt;
            RioInventar.BargeldGeaendert -= Bargeld;
            RioInventar.Meldung -= Meldung;
            RioBeute.Gestohlen -= Beute;
        }

        // ------------------------------------------------ Ereignisse

        void Bekommen(RioGut g, int n)
        {
            var e = Holen("+" + g, RioUi.T.blatt, Icon(g), n);
            e.menge.text = "+" + e.anzahl;
            e.name.text = e.anzahl == 1 ? RioInventar.Einzahl(g) : RioInventar.Name(g);
            Fertig(e);
        }

        void Abgegeben(RioGut g, int n)
        {
            // Bei offener Bag: in die Bag gelegt, nicht weg
            bool bag = RioBagFenster.IstOffen;
            var e = Holen((bag ? ">" : "-") + g, RioUi.T.sand, Icon(g), n);
            e.menge.text = (bag ? "" : "−") + e.anzahl;
            e.name.text = (e.anzahl == 1 ? RioInventar.Einzahl(g) : RioInventar.Name(g)) + (bag ? "  → Bag" : "");
            Fertig(e);
        }

        void WaffeBewegt(RioWaffenDaten d, bool inBag)
        {
            if (d == null) return;
            var e = Holen("w" + d.name + inBag, inBag ? RioUi.T.sand : RioUi.T.blatt, d.icon, 1);
            e.menge.text = "";
            e.name.text = d.anzeigeName + (inBag ? "  → Bag" : "  → Waffenrad");
            Fertig(e);
        }

        void Bargeld(int betrag)
        {
            if (betrag == 0) return;
            var e = Holen(betrag > 0 ? "geld+" : "geld-", betrag > 0 ? RioUi.T.blatt : RioUi.T.gefahr, null, betrag);
            e.menge.text = RioGeld.Text(e.anzahl, true);
            e.name.text = "";
            Fertig(e);
        }

        void Beute(RioBeute b)
        {
            if (b == null) return;
            string art = string.IsNullOrEmpty(b.Art) ? "Beute" : b.Art;
            if (b.Wert > 0)
            {
                var e = Holen("beute" + art, RioUi.T.blatt, null, b.Wert);
                e.menge.text = RioGeld.Text(e.anzahl, true);
                e.name.text = art;
                Fertig(e);
            }
            else
            {
                var e = Holen("ausr" + art, RioUi.T.blatt, null, 1);
                e.menge.text = "+" + e.anzahl;
                e.name.text = art;
                Fertig(e);
            }
        }

        void Meldung(string text, bool warnung)
        {
            if (string.IsNullOrEmpty(text)) return;
            var e = Holen((warnung ? "!" : "i") + text, warnung ? RioUi.T.gefahr : RioUi.T.sand, null, 1);
            e.menge.text = "";
            e.name.text = text;
            e.name.color = warnung ? Color.Lerp(RioUi.T.sandHell, RioUi.T.gefahr, 0.35f) : RioUi.T.sandHell;
            Fertig(e);
        }

        static Sprite Icon(RioGut g)
        {
            var w = RioInventar.Ware(g);
            if (w.icon != null) return w.icon;
            switch (g)
            {
                case RioGut.Heal: return RioInventarUi.Icon(RioInventarUi.Form.Heal);
                case RioGut.Packung: return RioInventarUi.Icon(RioInventarUi.Form.Packung);
                case RioGut.Chick: return RioInventarUi.Icon(RioInventarUi.Form.Chick);
                case RioGut.Zigarre: return RioInventarUi.Icon(RioInventarUi.Form.Zigarre);
                default: return RioInventarUi.Icon(RioInventarUi.Form.Brick);
            }
        }

        // ------------------------------------------------ Eintraege

        /// <summary>Den sichtbaren Eintrag mit diesem Schluessel (Menge dazu) oder einen neuen.</summary>
        Eintrag Holen(string schluessel, Color akzent, Sprite icon, int n)
        {
            foreach (var x in _eintraege)
            {
                if (x.raus || x.schluessel != schluessel) continue;
                x.anzahl += n;
                // Wieder voll stehen lassen, kurz antippen
                x.ab = Time.unscaledTime - RioUi.T.einblenden;
                RioUiAnim.Tippen(x.rt);
                return x;
            }
            var e = _frei.Count > 0 ? _frei.Pop() : Bauen();
            e.schluessel = schluessel;
            e.anzahl = n;
            e.ab = Time.unscaledTime;
            e.raus = false;
            e.y = -eintragHoehe * 0.5f;
            e.akzent.color = akzent;
            e.icon.sprite = icon;
            e.icon.gameObject.SetActive(icon != null);
            e.menge.color = akzent == RioUi.T.sand ? RioUi.T.sandHell : akzent;
            e.name.color = RioUi.T.sandHell;
            e.rt.gameObject.SetActive(true);
            e.rt.SetAsLastSibling();
            _eintraege.Add(e);
            // Zu viele: der aelteste geht sofort (bei offener Bag nur einer)
            int sichtbar = 0, erlaubt = RioBagFenster.IstOffen ? 1 : maxEintraege;
            foreach (var x in _eintraege) if (!x.raus) sichtbar++;
            for (int i = 0; i < _eintraege.Count && sichtbar > erlaubt; i++)
            {
                if (_eintraege[i].raus) continue;
                Raus(_eintraege[i]);
                sichtbar--;
            }
            return e;
        }

        /// <summary>Breite nach dem Text: Icon, Menge, Name nebeneinander.</summary>
        void Fertig(Eintrag e)
        {
            float x = Rand;
            bool icon = e.icon.gameObject.activeSelf;
            if (icon)
            {
                var ir = e.icon.rectTransform;
                ir.anchoredPosition = new Vector2(x, 0f);
                x += IconB + 12f;
            }
            float mb = string.IsNullOrEmpty(e.menge.text) ? 0f : e.menge.GetPreferredValues(e.menge.text).x;
            e.menge.rectTransform.anchoredPosition = new Vector2(x, 0f);
            e.menge.rectTransform.sizeDelta = new Vector2(mb + 2f, eintragHoehe);
            if (mb > 0f) x += mb + 12f;
            float nb = string.IsNullOrEmpty(e.name.text) ? 0f : Mathf.Min(560f, e.name.GetPreferredValues(e.name.text).x);
            e.name.rectTransform.anchoredPosition = new Vector2(x, 0f);
            e.name.rectTransform.sizeDelta = new Vector2(nb + 2f, eintragHoehe);
            x += nb + Rand + 6f;
            e.rt.sizeDelta = new Vector2(Mathf.Max(220f, x), eintragHoehe);
        }

        void Raus(Eintrag e)
        {
            if (e.raus) return;
            e.raus = true;
            e.rausAb = Time.unscaledTime;
        }

        void Update()
        {
            float jetzt = Time.unscaledTime;
            // Bei offener Bag unter das Fenster, sonst ueber die Kontext-Knoepfe
            float unten = RioBagFenster.IstOffen ? 6f : hoeheUnten;
            var sp = _stapel.anchoredPosition;
            if (Mathf.Abs(sp.y - unten) > 0.5f)
                _stapel.anchoredPosition = new Vector2(0f, Mathf.Lerp(sp.y, unten, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 16f)));
            float ein = Mathf.Max(0.01f, RioUi.T.einblenden), aus = Mathf.Max(0.01f, RioUi.T.ausblenden + 0.1f);
            // Bei offener Bag ist unter dem Fenster nur Platz fuer einen: aeltere gehen
            if (RioBagFenster.IstOffen)
            {
                bool erster = true;
                for (int i = _eintraege.Count - 1; i >= 0; i--)
                {
                    if (_eintraege[i].raus) continue;
                    if (!erster) Raus(_eintraege[i]);
                    erster = false;
                }
            }

            // Ziel-Hoehen: der neueste unten, die aelteren darueber
            float ziel = 0f;
            for (int i = _eintraege.Count - 1; i >= 0; i--)
            {
                var e = _eintraege[i];
                if (!e.raus && jetzt - e.ab > ein + halten) Raus(e);
                float alpha;
                if (e.raus)
                {
                    float t = (jetzt - e.rausAb) / aus;
                    if (t >= 1f)
                    {
                        e.rt.gameObject.SetActive(false);
                        _eintraege.RemoveAt(i);
                        _frei.Push(e);
                        continue;
                    }
                    alpha = 1f - t;
                }
                else alpha = Mathf.SmoothStep(0f, 1f, (jetzt - e.ab) / ein);
                // Weich an den Platz gleiten (unabhaengig von der Bildrate)
                e.y = Mathf.Lerp(e.y, ziel, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
                e.rt.anchoredPosition = new Vector2(0f, e.y);
                e.gruppe.alpha = alpha;
                if (!e.raus) ziel += eintragHoehe + 10f;
            }
        }

        Eintrag Bauen()
        {
            var e = new Eintrag();
            var panel = RioUi.Panel("Hinweis", _stapel, RioUi.T.panel, true, false, 12f);
            e.rt = panel.rectTransform;
            e.rt.anchorMin = e.rt.anchorMax = new Vector2(0.5f, 0f);
            e.rt.pivot = new Vector2(0.5f, 0f);
            e.gruppe = panel.gameObject.AddComponent<CanvasGroup>();
            e.gruppe.interactable = e.gruppe.blocksRaycasts = false;

            // Farbiger Streifen links: gruen bekommen, sand abgegeben, rot Warnung
            e.akzent = RioUi.Flaeche("Akzent", e.rt, RioUi.T.blatt, 3f);
            var ar = e.akzent.rectTransform;
            ar.anchorMin = new Vector2(0f, 0f);
            ar.anchorMax = new Vector2(0f, 1f);
            ar.pivot = new Vector2(0f, 0.5f);
            ar.sizeDelta = new Vector2(6f, -18f);
            ar.anchoredPosition = new Vector2(6f, 0f);

            e.icon = RioUi.Bild("Icon", e.rt, null, RioUi.T.sandHell);
            e.icon.preserveAspect = true;
            var ir = e.icon.rectTransform;
            ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f);
            ir.pivot = new Vector2(0f, 0.5f);
            ir.sizeDelta = new Vector2(IconB, IconB);

            e.menge = RioUi.Text("Menge", e.rt, 38f, RioSchrift.Zahl, RioUi.T.blatt, TextAlignmentOptions.MidlineLeft);
            e.name = RioUi.Text("Name", e.rt, 30f, RioSchrift.Text, RioUi.T.sandHell, TextAlignmentOptions.MidlineLeft);
            foreach (var t in new[] { e.menge.rectTransform, e.name.rectTransform })
            {
                t.anchorMin = t.anchorMax = new Vector2(0f, 0.5f);
                t.pivot = new Vector2(0f, 0.5f);
            }
            return e;
        }
    }
}
