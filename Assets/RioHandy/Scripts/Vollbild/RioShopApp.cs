using System;
using System.Collections.Generic;
using System.Text;
using Rio.Inventar;
using Rio.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Vorlage fuer alle Shop-Apps im Vollbild ("ShopApp"): oben Reiter
    /// (Kategorien aus dem Katalog, optional ein Reiter fuer das, was man
    /// besitzt), darunter ein Raster aus Karten (Bild, Name, Zeile, Preis,
    /// Abzeichen), das sich der Breite anpasst (hochkant 3, quer 5-6
    /// Spalten). Antippen oeffnet die Detailseite (grosses Bild, Text,
    /// bis zu drei Knoepfe); Kaufen fragt nach und zieht das Geld ueber
    /// <see cref="RioGeld"/> (Banco) ab.
    ///
    /// Die Apps (Kleidung, Imóveis, Armas) ueberschreiben nur, was
    /// anders ist: Zeile und Abzeichen der Karte, Text und Knoepfe der
    /// Detailseite, was ein Kauf liefert. Gesperrt ist ein Artikel, solange
    /// der Gang-Rang (<see cref="RioRang"/>) unter rangNoetig liegt.
    /// </summary>
    public class RioShopApp : RioVollbildApp
    {
        [Tooltip("Daten der App: Titel, Akzent, Reiter, Artikel (Assets/RioHandy/Shops/...).")]
        public RioShopKatalog katalog;
        /// <summary>Schaufenster-Layout (grosse Bilder, Marke oben) statt Liste.</summary>
        protected bool English => this is RioAppKleidung || this is RioAppImoveis || this is RioAppKatalog;
        protected string Label(RioShopArtikel a) => RioShopText.English(a).name;
        protected string Copy(RioShopArtikel a) => RioShopText.English(a).copy;

        /// <summary>Womit man hier bezahlt (setzt der Browser je Website; Standard: Banco).</summary>
        [NonSerialized] public RioZahlart zahlarten = RioZahlart.Banco;

        public override string Titel => katalog != null ? katalog.titel : name;
        public override string Unterzeile => katalog != null ? katalog.unterzeile : "";
        public override Color Akzent => AkzentStil ?? (katalog != null ? katalog.akzent : base.Akzent);

        /// <summary>Akzent der Website im Browser (RioNet), sonst null.</summary>
        public Color? AkzentStil { get; set; }

        public override bool Beschaeftigt => _offen != null;

        /// <summary>Ein Knopf der Detailseite.</summary>
        protected struct Aktion
        {
            public string text;
            public Color farbe;
            public Action tun;
            public bool an;

            public Aktion(string text, Color farbe, Action tun, bool an = true)
            {
                this.text = text;
                this.farbe = farbe;
                this.tun = tun;
                this.an = an;
            }
        }

        class Karte
        {
            public RectTransform rt, bildRahmen;
            public Image grund, bild, schloss, abzeichenGrund;
            public GameObject platzhalter;
            public TextMeshProUGUI name, zeile, preis, abzeichen;
            public RioHandyKnopf knopf;
            public RioShopArtikel artikel;
            public Component zusatz;
        }

        // Masse (Einheiten; die kurze Schirmseite hat 1080)
        const float Rand = 24f, Abstand = 20f, KarteMin = 300f, Innen = 12f, KartenText = 156f;
        const float ReiterHoehe = 92f, ReiterOben = 18f;

        TextMeshProUGUI _storeBalance;
        float ShopTop => ReiterOben + (English ? 86f : 0f);
        RectTransform _reiterLeiste;
        readonly List<RioKnopf> _reiter = new List<RioKnopf>();
        RioHandyListe _liste;
        CanvasGroup _listeGruppe;
        readonly List<Karte> _karten = new List<Karte>();
        readonly List<RioShopArtikel> _sicht = new List<RioShopArtikel>();
        TextMeshProUGUI _leer;
        int _reiterIndex, _stand = int.MinValue;

        // Detailseite
        RectTransform _detail, _detailInhalt, _detailBildRahmen, _detailText;
        CanvasGroup _detailGruppe;
        Image _detailBild, _detailSchloss;
        GameObject _detailPlatzhalter;
        TextMeshProUGUI _detailName, _detailPreis, _detailInfo;
        RioHandyListe _detailListe;
        readonly List<RioKnopf> _knoepfe = new List<RioKnopf>();
        readonly List<Aktion> _aktionen = new List<Aktion>();
        RioShopArtikel _offen;
        Component _detailZusatz;
        readonly StringBuilder _sb = new StringBuilder();

        /// <summary>Der Artikel, dessen Detailseite offen ist (null: keine).</summary>
        protected RioShopArtikel Offen => _offen;

        protected int ReiterIndex => _reiterIndex;

        int ReiterAnzahl => KategorienZahl + (MeineReiter ? 1 : 0);

        /// <summary>Wie viele Kategorien als Reiter erscheinen (die Boerse blendet Krypto aus: das lebt in Submundo).</summary>
        protected virtual int KategorienZahl => katalog != null ? katalog.kategorien.Length : 0;

        bool MeineReiter => katalog != null && !string.IsNullOrEmpty(katalog.meineReiter);

        /// <summary>Ist der Reiter der „Meine"-Reiter (besessene Sachen)?</summary>
        protected bool IstMeineReiter(int r) => MeineReiter && r == ReiterAnzahl - 1;

        public override RioHandyKnopf StartFokus
        {
            get
            {
                if (_offen != null)
                    foreach (var k in _knoepfe)
                    {
                        var t = k.rt.GetComponent<RioHandyKnopf>();
                        if (k.rt.gameObject.activeSelf && t != null && t.enabled) return t;
                    }
                foreach (var k in _karten)
                    if (k.rt.gameObject.activeSelf) return k.knopf;
                return _reiterIndex < _reiter.Count ? _reiter[_reiterIndex].rt.GetComponent<RioHandyKnopf>() : null;
            }
        }

        // ------------------------------------------------ Aufbau

        protected override void Einrichten()
        {
            if (English)
            {
                var store = RioUi.Bild("Storefront", Rt, RioUi.Weiss, RioVollbild.Grund);
                RioUi.Strecken(store.rectTransform);
                var sign = RioUi.Text("Brand", Rt, 48, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.MidlineLeft, false);
                sign.text = katalog != null && !string.IsNullOrEmpty(katalog.titel) ? katalog.titel : Titel;
                var balance = RioUi.Text("Balance", Rt, 34, RioSchrift.Zahl, RioVollbild.Text, TextAlignmentOptions.MidlineRight, false);
                foreach(var field in new[]{sign,balance})
                {
                    var r = field.rectTransform;
                    r.anchorMin=new Vector2(0,1);
                    r.anchorMax=Vector2.one;
                    r.offsetMin=new Vector2(Rand,-90);
                    r.offsetMax=new Vector2(-Rand,-8);
                }
                _storeBalance = balance;
            }
            _reiterLeiste = RioUi.Kind("Reiter", Rt);
            _reiterLeiste.anchorMin = new Vector2(0f, 1f);
            _reiterLeiste.anchorMax = new Vector2(1f, 1f);
            _reiterLeiste.pivot = new Vector2(0.5f, 1f);
            _reiterLeiste.sizeDelta = new Vector2(0f, ReiterHoehe);
            _reiterLeiste.anchoredPosition = new Vector2(0f, -ShopTop);
            for (int i = 0; i < ReiterAnzahl; i++)
            {
                int n = i;
                var k = RioVollbild.KnopfMitTreffer("Reiter" + i, _reiterLeiste, RioVollbild.Karte, ReiterName(i), null, 30f);
                k.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => ReiterWaehlen(n);
                _reiter.Add(k);
            }
            if (ReiterAnzahl == 0) _reiterLeiste.gameObject.SetActive(false);

            _liste = RioVollbild.Liste("Liste", Rt);
            _liste.Rt.offsetMax = new Vector2(0f, ReiterAnzahl > 0 ? -(ShopTop + ReiterHoehe + 8f) : 0f);
            _listeGruppe = _liste.gameObject.AddComponent<CanvasGroup>();

            _leer = RioUi.Text("Leer", _liste.Rt, 34f, RioSchrift.Text, RioVollbild.TextLeise);
            RioUi.Strecken(_leer.rectTransform, 60f);
            _leer.textWrappingMode = TextWrappingModes.Normal;
            _leer.gameObject.SetActive(false);

            DetailBauen();
            Bauen();
        }

        /// <summary>Fuer eigene Teile der App (nach dem Aufbau der Vorlage).</summary>
        protected virtual void Bauen() { }

        void DetailBauen()
        {
            var grund = RioUi.Bild("Detail", Rt, RioUi.Weiss, RioVollbild.Grund);
            _detail = grund.rectTransform;
            RioUi.Strecken(_detail);

            _detailInhalt = RioUi.Kind("Inhalt", _detail);
            RioUi.Strecken(_detailInhalt);
            _detailGruppe = _detailInhalt.gameObject.AddComponent<CanvasGroup>();

            var flaeche = RioUi.Panel("Flaeche", _detailInhalt, RioVollbild.Flaeche, true, 22f);
            RioUi.Strecken(flaeche.rectTransform, Rand);

            _detailBildRahmen = RioUi.Panel("BildRahmen", _detailInhalt, RioHandyFarben.Hex(0x0B1710), false, 14f).rectTransform;
            _detailBild = RioUi.Bild("Bild", _detailBildRahmen, null, Color.white);
            RioUi.Strecken(_detailBild.rectTransform, 8f);
            _detailSchloss = RioUi.Bild("Schloss", _detailBildRahmen, RioVollbild.Symbol("Schloss"), RioVollbild.Text);
            _detailSchloss.preserveAspect = true;
            RioUi.Platz(_detailSchloss.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));
            _detailPlatzhalter = PlatzhalterSchild(_detailBildRahmen, 24f).gameObject;

            _detailText = RioUi.Kind("Text", _detailInhalt);
            _detailName = RioUi.Text("Name", _detailText, 58f, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.TopLeft);
            var nr = _detailName.rectTransform;
            nr.anchorMin = new Vector2(0f, 1f);
            nr.anchorMax = new Vector2(1f, 1f);
            nr.pivot = new Vector2(0f, 1f);
            nr.sizeDelta = new Vector2(0f, 70f);
            nr.anchoredPosition = Vector2.zero;
            _detailName.overflowMode = TextOverflowModes.Ellipsis;

            _detailPreis = RioUi.Text("Preis", _detailText, 46f, RioSchrift.Zahl, Akzent, TextAlignmentOptions.TopLeft);
            var pr = _detailPreis.rectTransform;
            pr.anchorMin = new Vector2(0f, 1f);
            pr.anchorMax = new Vector2(1f, 1f);
            pr.pivot = new Vector2(0f, 1f);
            pr.sizeDelta = new Vector2(0f, 58f);
            pr.anchoredPosition = new Vector2(0f, -74f);

            _detailListe = RioVollbild.Liste("Info", _detailText);
            _detailListe.Rt.offsetMax = new Vector2(0f, -142f);
            _detailListe.Rt.offsetMin = new Vector2(0f, 136f);
            _detailInfo = RioUi.Text("Info", _detailListe.inhalt, 30f, RioSchrift.Text, RioVollbild.Text, TextAlignmentOptions.TopLeft, false);
            var ir = _detailInfo.rectTransform;
            ir.anchorMin = new Vector2(0f, 1f);
            ir.anchorMax = new Vector2(1f, 1f);
            ir.pivot = new Vector2(0.5f, 1f);
            ir.anchoredPosition = Vector2.zero;
            _detailInfo.textWrappingMode = TextWrappingModes.Normal;
            _detailInfo.lineSpacing = 8f;

            for (int i = 0; i < 3; i++)
            {
                int n = i;
                var k = RioVollbild.KnopfMitTreffer("Aktion" + i, _detailText, Akzent, "AKTION", null, 32f);
                k.rt.anchorMin = k.rt.anchorMax = k.rt.pivot = new Vector2(0f, 0f);
                k.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => AktionTun(n);
                _knoepfe.Add(k);
            }

            _detail.gameObject.SetActive(false);
        }

        /// <summary>Schild PLATZHALTER oben links in einem Bild.</summary>
        protected static RectTransform PlatzhalterSchild(Transform bild, float groesse)
        {
            var schild = RioUi.Flaeche("Platzhalter", bild, new Color(0.04f, 0.07f, 0.05f, 0.78f), 8f);
            var rt = schild.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(10f, -10f);
            var t = RioUi.Text("Text", rt, groesse, RioSchrift.Titel, RioHandyFarben.Hex(0xF2C14E));
            RioUi.Strecken(t.rectTransform);
            t.text = "PLACEHOLDER";
            rt.sizeDelta = new Vector2(groesse * 6f + 24f, groesse + 16f);
            SchildMessen(rt.gameObject);
            return rt;
        }

        /// <summary>
        /// Breite des Schilds nach dem Text. In einer inaktiven Hierarchie misst
        /// TMP 0: dann bleibt die Schaetzung und es wird beim Zeigen nachgemessen.
        /// </summary>
        protected static void SchildMessen(GameObject schild)
        {
            var t = schild.GetComponentInChildren<TMP_Text>(true);
            if (t == null || !t.isActiveAndEnabled) return;
            float b = t.GetPreferredValues(t.text).x;
            if (b > 1f) ((RectTransform)schild.transform).sizeDelta = new Vector2(b + 24f, t.fontSize + 16f);
        }

        Karte KarteBauen(int i)
        {
            var k = new Karte();
            k.grund = RioUi.Panel("Karte" + i, _liste.inhalt, RioVollbild.Karte, true, 18f);
            k.rt = k.grund.rectTransform;
            k.rt.anchorMin = k.rt.anchorMax = k.rt.pivot = new Vector2(0f, 1f);
            k.knopf = k.grund.gameObject.AddComponent<RioHandyKnopf>();
            k.knopf.flaeche = k.grund;
            k.knopf.Gedrueckt += () => DetailOeffnen(k.artikel);

            k.bildRahmen = RioUi.Kind("BildRahmen", k.rt);
            k.bildRahmen.anchorMin = new Vector2(0f, 1f);
            k.bildRahmen.anchorMax = new Vector2(1f, 1f);
            k.bildRahmen.pivot = new Vector2(0.5f, 1f);
            k.bild = RioUi.Bild("Bild", k.bildRahmen, null, Color.white);
            RioUi.Strecken(k.bild.rectTransform);
            k.schloss = RioUi.Bild("Schloss", k.bildRahmen, RioVollbild.Symbol("Schloss"), RioVollbild.Text);
            k.schloss.preserveAspect = true;
            RioUi.Platz(k.schloss.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
            k.platzhalter = PlatzhalterSchild(k.bildRahmen, 18f).gameObject;

            k.name = RioUi.Text("Name", k.rt, 32f, RioSchrift.Titel, RioVollbild.Text, TextAlignmentOptions.TopLeft);
            k.name.overflowMode = TextOverflowModes.Ellipsis;
            k.zeile = RioUi.Text("Zeile", k.rt, 23f, RioSchrift.Text, RioVollbild.TextLeise, TextAlignmentOptions.TopLeft, false);
            k.zeile.overflowMode = TextOverflowModes.Ellipsis;
            if (English)
            {
                k.zeile.textWrappingMode = TextWrappingModes.Normal;
                k.zeile.enableAutoSizing = true;
                k.zeile.fontSizeMin = 20;
                k.zeile.fontSizeMax = 27;
            }
            k.preis = RioUi.Text("Preis", k.rt, 34f, RioSchrift.Zahl, Akzent, TextAlignmentOptions.BottomLeft);

            k.abzeichenGrund = RioUi.Flaeche("Abzeichen", k.rt, RioVollbild.Gruen, 8f);
            var ar = k.abzeichenGrund.rectTransform;
            ar.anchorMin = ar.anchorMax = ar.pivot = new Vector2(1f, 0f);
            ar.anchoredPosition = new Vector2(-14f, 18f);
            k.abzeichen = RioUi.Text("Text", ar, 20f, RioSchrift.Titel, RioVollbild.Text);
            RioUi.Strecken(k.abzeichen.rectTransform);
            return k;
        }

        // ------------------------------------------------ Anzeigen

        public override void Zeigen()
        {
            if (_offen != null && !_offen) _offen = null;
            Auffrischen();
            _liste.NachOben();
        }

        public override void Verbergen()
        {
            // Beim naechsten Oeffnen wieder im Raster
            if (_offen != null) DetailSchliessen(false);
        }

        public override void Jedesbild()
        {
            if (AktuellerStand != _stand) Auffrischen();
        }

        int AktuellerStand => RioKaeufe.Stand * 31 + RioRang.Stufe * 7 + RioGeld.Kontostand + StandExtra * 131;

        /// <summary>Was die App ausserdem neu fuellen laesst (Bestand, Kurse, Uhrzeit); aendert sich der Wert, wird neu gefuellt.</summary>
        protected virtual int StandExtra => 0;

        public override void GroesseGeaendert() => Anordnen();

        public override void Reiter(int richtung)
        {
            if (_offen != null || ReiterAnzahl == 0) return;
            ReiterWaehlen((_reiterIndex + richtung + ReiterAnzahl) % ReiterAnzahl);
            Host.Klick(0.4f);
        }

        public override bool Zurueck()
        {
            if (_offen == null) return false;
            DetailSchliessen(true);
            return true;
        }

        protected void ReiterWaehlen(int i)
        {
            if (i < 0 || i >= ReiterAnzahl) return;
            bool neu = i != _reiterIndex;
            _reiterIndex = i;
            Auffrischen();
            if (neu)
            {
                _liste.NachOben();
                RioUiAnim.Einblenden(_listeGruppe);
            }
        }

        /// <summary>Alles neu fuellen (nach Kauf, Rang, Geld, Reiter).</summary>
        protected void Auffrischen()
        {
            _stand = AktuellerStand;
            for (int i = 0; i < _reiter.Count; i++)
            {
                var k = _reiter[i];
                k.text.text = ReiterName(i);
                RioVollbild.KnopfFarbe(k, i == _reiterIndex ? Akzent : RioVollbild.Karte);
            }

            if (_storeBalance) _storeBalance.text = StandText();
            _sicht.Clear();
            ArtikelIm(_reiterIndex, _sicht);
            while (_karten.Count < _sicht.Count) _karten.Add(KarteBauen(_karten.Count));
            for (int i = 0; i < _karten.Count; i++)
            {
                var k = _karten[i];
                bool da = i < _sicht.Count;
                if (k.rt.gameObject.activeSelf != da) k.rt.gameObject.SetActive(da);
                if (da) KarteFuellen(k, _sicht[i]);
            }
            _leer.gameObject.SetActive(_sicht.Count == 0);
            if (_sicht.Count == 0) _leer.text = LeerText(_reiterIndex);
            Anordnen();
            if (_offen != null) DetailFuellen();
        }

        void KarteFuellen(Karte k, RioShopArtikel a)
        {
            k.artikel = a;
            bool gesperrt = Gesperrt(a);
            k.bild.sprite = KartenBild(a);
            k.bild.enabled = k.bild.sprite != null;
            k.bild.color = gesperrt ? new Color(0.42f, 0.42f, 0.42f, 1f) : Color.white;
            if (k.zusatz == null) k.zusatz = BildZusatz(k.bildRahmen, false);
            if (k.zusatz != null) BildZusatzFuellen(k.zusatz, a, false);
            k.schloss.gameObject.SetActive(gesperrt);
            bool schild = !English && Platzhalter(a);
            k.platzhalter.SetActive(schild);
            if (schild) SchildMessen(k.platzhalter);
            k.name.text = Label(a);
            k.zeile.text = KartenZeile(a);
            k.preis.text = PreisText(a);
            k.preis.color = PreisFarbe(a);
            if (RioVollbild.Gestylt) k.preis.color = RioUi.Lesbar(k.preis.color, k.grund.color);
            Abzeichen(a, out string text, out Color farbe);
            bool zeigen = !string.IsNullOrEmpty(text);
            k.abzeichenGrund.gameObject.SetActive(zeigen);
            if (zeigen)
            {
                k.abzeichen.text = text;
                k.abzeichenGrund.color = farbe;
                if (RioVollbild.Gestylt) k.abzeichen.color = RioUi.Kontrast(farbe);
                k.abzeichenGrund.rectTransform.sizeDelta = new Vector2(k.abzeichen.GetPreferredValues(text).x + 26f, 40f);
            }
        }

        void Anordnen()
        {
            if (_liste == null) return;
            var r = Rt.rect;
            // Reiter: gleich breit, hoechstens 340
            int n = _reiter.Count;
            if (n > 0)
            {
                float breiteR = (r.width - 2f * Rand - (n - 1) * 12f) / n;
                if (!English) breiteR = Mathf.Min(breiteR, 340f);
                for (int i = 0; i < n; i++)
                {
                    var rt = _reiter[i].rt;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                    rt.anchoredPosition = new Vector2(Rand + i * (breiteR + 12f), 0f);
                    rt.sizeDelta = new Vector2(breiteR, ReiterHoehe);
                }
            }

            float breite = _liste.Rt.rect.width - 2f * Rand;
            int spalten = Mathf.Clamp(Mathf.FloorToInt((breite + Abstand) / (KarteMin + Abstand)), 2, 6);
            if (English) spalten = breite < 1330f ? 2 : Mathf.Clamp(_sicht.Count,3,4);
            float w = (breite - (spalten - 1) * Abstand) / spalten;
            float bildH = (w - 2f * Innen) * 0.75f;
            if (English) bildH = Mathf.Min(437f,bildH);
            float h = Innen + bildH + KartenText + (English ? 48f : 0f);
            int zeilen = 0;
            for (int i = 0; i < _sicht.Count && i < _karten.Count; i++)
            {
                var k = _karten[i];
                int sp = i % spalten, ze = i / spalten;
                zeilen = ze + 1;
                k.rt.anchoredPosition = new Vector2(Rand + sp * (w + Abstand), -(14f + ze * (h + Abstand)));
                k.rt.sizeDelta = new Vector2(w, h);
                k.bildRahmen.offsetMin = new Vector2(Innen, 0f);
                k.bildRahmen.offsetMax = new Vector2(-Innen, 0f);
                k.bildRahmen.sizeDelta = new Vector2(-2f * Innen, bildH);
                k.bildRahmen.anchoredPosition = new Vector2(0f, -Innen);
                Setzen(k.name.rectTransform, new Vector2(18f, -(Innen + bildH + 12f)), new Vector2(w - 36f, 42f));
                Setzen(k.zeile.rectTransform, new Vector2(18f, -(Innen + bildH + 58f)), new Vector2(w - 36f, English ? 78f : 32f));
                var pr = k.preis.rectTransform;
                pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0f, 0f);
                pr.anchoredPosition = new Vector2(18f, 14f);
                pr.sizeDelta = new Vector2(w * 0.6f, 50f);
            }
            // Platz unten fuer die Meldung
            _liste.Hoehe(14f + zeilen * (h + Abstand) + 120f);

            if (_offen != null) DetailAnordnen();
        }

        static void Setzen(RectTransform rt, Vector2 pos, Vector2 groesse)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = groesse;
        }

        // ------------------------------------------------ Detailseite

        protected void DetailOeffnen(RioShopArtikel a)
        {
            if (a == null) return;
            _offen = a;
            _detail.gameObject.SetActive(true);
            _detail.SetAsLastSibling();
            _liste.gameObject.SetActive(false);
            _reiterLeiste.gameObject.SetActive(false);
            _detailListe.NachOben();
            DetailFuellen();
            DetailAnordnen();
            RioUiAnim.Einblenden(_detailGruppe);
            DetailGeoeffnet(a);
            Host.FokusPruefen();
        }

        protected void DetailSchliessen(bool weich)
        {
            var war = _offen;
            _offen = null;
            _detail.gameObject.SetActive(false);
            _liste.gameObject.SetActive(true);
            _reiterLeiste.gameObject.SetActive(ReiterAnzahl > 0);
            if (weich) RioUiAnim.Einblenden(_listeGruppe);
            foreach (var k in _karten)
                if (k.artikel == war && k.rt.gameObject.activeSelf)
                {
                    Host.FokusAuf(k.knopf);
                    break;
                }
        }

        /// <summary>Nach dem Oeffnen der Detailseite (z. B. Anprobe zuruecksetzen).</summary>
        protected virtual void DetailGeoeffnet(RioShopArtikel a) { }

        /// <summary>Detailseite neu fuellen (Knoepfe, Text, Bild).</summary>
        protected void DetailFuellen()
        {
            var a = _offen;
            if (a == null) return;
            bool gesperrt = Gesperrt(a);
            DetailBild(a, out Sprite bild, out bool platzhalter);
            _detailBild.sprite = bild;
            _detailBild.enabled = bild != null;
            if (_detailZusatz == null) _detailZusatz = BildZusatz(_detailBildRahmen, true);
            if (_detailZusatz != null) BildZusatzFuellen(_detailZusatz, a, true);
            _detailBild.color = gesperrt ? new Color(0.42f, 0.42f, 0.42f, 1f) : Color.white;
            _detailSchloss.gameObject.SetActive(gesperrt);
            _detailPlatzhalter.SetActive(platzhalter && !English);
            if (platzhalter) SchildMessen(_detailPlatzhalter);
            _detailName.text = Label(a);
            _detailPreis.text = PreisText(a);
            _detailPreis.color = PreisFarbe(a);
            if (RioVollbild.Gestylt) _detailPreis.color = RioUi.Lesbar(_detailPreis.color, RioVollbild.Flaeche);

            _sb.Clear();
            DetailText(a, _sb);
            _detailInfo.text = RioVollbild.Gestylt ? RioUi.FarbenLesbar(_sb.ToString(), RioVollbild.Flaeche) : _sb.ToString();

            _aktionen.Clear();
            Aktionen(a, _aktionen);
            for (int i = 0; i < _knoepfe.Count; i++)
            {
                var k = _knoepfe[i];
                bool da = i < _aktionen.Count;
                k.Zeigen(da);
                if (!da) continue;
                var ak = _aktionen[i];
                k.text.text = ak.text;
                RioVollbild.KnopfFarbe(k, ak.farbe);
                RioVollbild.KnopfAn(k, ak.an);
                // Gesperrt auf gestylten Seiten: zur Seitenfarbe abdunkeln statt zum gruenlichen Standard-Dunkel
                if (!ak.an && RioVollbild.Gestylt) k.bild.color = Color.Lerp(ak.farbe, RioVollbild.Grund, 0.5f);
            }
            DetailAnordnen();
        }

        void DetailAnordnen()
        {
            var r = Rt.rect;
            float innen = Rand + 28f;
            float w = r.width - 2f * innen, h = r.height - 2f * innen;
            bool quer = r.width > r.height * 1.15f;
            float bw, bh;
            if (quer)
            {
                bw = Mathf.Min(w * 0.46f, h * 4f / 3f);
                bh = bw * 0.75f;
                Platz(_detailBildRahmen, new Vector2(innen, -innen), new Vector2(bw, bh));
                Platz(_detailText, new Vector2(innen + bw + 40f, -innen), new Vector2(w - bw - 40f, h));
            }
            else
            {
                bw = w;
                bh = Mathf.Min(w * 0.75f, h * 0.4f);
                float bildB = bh * 4f / 3f;
                Platz(_detailBildRahmen, new Vector2(innen + (w - bildB) * 0.5f, -innen), new Vector2(bildB, bh));
                Platz(_detailText, new Vector2(innen, -innen - bh - 30f), new Vector2(w, h - bh - 30f));
            }

            // Knoepfe unten nebeneinander
            float tw = _detailText.rect.width;
            int n = Mathf.Max(1, _aktionen.Count);
            float kb = Mathf.Min((tw - (n - 1) * 18f) / n, 520f);
            for (int i = 0; i < _knoepfe.Count; i++)
            {
                var k = _knoepfe[i].rt;
                k.anchoredPosition = new Vector2(i * (kb + 18f), 0f);
                k.sizeDelta = new Vector2(kb, 116f);
            }

            // Info-Text so hoch wie noetig, die Liste schiebt
            float iw = _detailListe.Rt.rect.width;
            float ih = _detailInfo.GetPreferredValues(_detailInfo.text, iw, 0f).y + 16f;
            _detailInfo.rectTransform.sizeDelta = new Vector2(0f, ih);
            _detailListe.Hoehe(ih);
        }

        static void Platz(RectTransform rt, Vector2 pos, Vector2 groesse)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = groesse;
        }

        void AktionTun(int i)
        {
            if (i < 0 || i >= _aktionen.Count) return;
            var a = _aktionen[i];
            if (a.an) a.tun?.Invoke();
        }

        // ------------------------------------------------ Kaufen

        /// <summary>Kaufen mit Rueckfrage: Rang, Platz, Geld pruefen, dann fragen.</summary>
        protected void KaufenFragen(RioShopArtikel a)
        {
            if (a == null) return;
            if (Gesperrt(a))
            {
                Host.Meldung("Requires rank " + (a.rangNoetig + 1) + " (you: " + (RioRang.Stufe + 1) + ").", true);
                return;
            }
            if (!KannKaufen(a, out string grund))
            {
                Host.Meldung(grund, true);
                return;
            }
            BezahlenFragen(FrageTitel(a), KaufText(a), a.preis, art => Kaufen(a, art));
        }

        /// <summary>
        /// Zahlart waehlen (nur die, die diese Seite annimmt) und bezahlen lassen.
        /// Eine Art: einfache Rueckfrage. Mehrere: Auswahl mit Stand je Art.
        /// </summary>
        protected void BezahlenFragen(string titel, string text, int preis, Action<RioZahlart> tun)
        {
            var arten = RioZahlung.Einzeln(zahlarten == RioZahlart.Keine ? RioZahlart.Banco : zahlarten);
            if (arten.Count == 1)
            {
                var art = arten[0];
                if (!RioZahlung.Reicht(art, preis))
                {
                    Host.Meldung("Not enough " + RioZahlung.Name(art).ToLowerInvariant() + ". Short by " + RioGeld.Real(preis - RioZahlung.Stand(art)) + ".", true);
                    return;
                }
                Host.Frage(titel, text + "\nPaid with " + RioZahlung.Name(art) + ".", "PAY · " + RioGeld.Text(preis), Akzent, () => tun(art), "CANCEL");
                return;
            }
            var namen = new string[arten.Count];
            var farben = new Color[arten.Count];
            var an = new bool[arten.Count];
            for (int i = 0; i < arten.Count; i++)
            {
                namen[i] = RioZahlung.Name(arten[i]).ToUpperInvariant() + "\n<size=70%>" + RioGeld.Real(RioZahlung.Stand(arten[i])) + "</size>";
                farben[i] = ZahlFarbe(arten[i]);
                an[i] = RioZahlung.Reicht(arten[i], preis);
            }
            Host.Wahl(titel, text + "\nChoose how to pay " + RioGeld.Text(preis) + ":", namen, farben, an, i => tun(arten[i]), "CANCEL");
        }

        /// <summary>Farbe des Zahlart-Knopfs.</summary>
        public static Color ZahlFarbe(RioZahlart art) => art switch
        {
            RioZahlart.Bargeld => RioHandyFarben.Hex(0x4E7A3A),
            RioZahlart.Krypto => RioHandyFarben.Hex(0x9A1730),
            _ => RioHandyFarben.Hex(0x5A4636),
        };

        /// <summary>Stand der hier angenommenen Arten, z. B. "Cash R$ 300,00   ·   Crypto R$ 12,00".</summary>
        protected string StandText()
        {
            _sb.Clear();
            foreach (var art in RioZahlung.Einzeln(zahlarten == RioZahlart.Keine ? RioZahlart.Banco : zahlarten))
            {
                if (_sb.Length > 0) _sb.Append("   ·   ");
                _sb.Append(RioZahlung.Name(art)).Append("  ").Append(RioGeld.Real(RioZahlung.Stand(art)));
            }
            return _sb.ToString();
        }

        /// <summary>Hat man genug in irgendeiner angenommenen Art?</summary>
        protected bool KannZahlen(int preis)
        {
            foreach (var art in RioZahlung.Einzeln(zahlarten == RioZahlart.Keine ? RioZahlart.Banco : zahlarten))
                if (RioZahlung.Reicht(art, preis)) return true;
            return false;
        }

        void Kaufen(RioShopArtikel a, RioZahlart art)
        {
            if (Gesperrt(a) || (Einmalig && Besitzt(a)) || !KannKaufen(a, out _)) return;
            if (!RioZahlung.Abbuchen(art, a.preis, Titel + ": " + Label(a), out string fehler))
            {
                Host.Meldung(fehler, true);
                return;
            }
            Liefern(a);
            Host.Meldung(GekauftMeldung(a));
            Auffrischen();
            Host.FokusPruefen();
        }

        // ------------------------------------------------ Zum Ueberschreiben

        /// <summary>Name des Reiters i.</summary>
        protected virtual string ReiterName(int i)
        {
            if (katalog == null) return "";
            var label = i < KategorienZahl ? katalog.kategorien[i] : katalog.meineReiter;
            return RioShopText.Tab(label).ToUpperInvariant();
        }

        /// <summary>Was im Reiter steht: die Kategorie, im Meine-Reiter was man besitzt.</summary>
        protected virtual void ArtikelIm(int reiter, List<RioShopArtikel> ziel)
        {
            if (katalog == null) return;
            bool meine = IstMeineReiter(reiter);
            foreach (var a in katalog.artikel)
            {
                if (a == null) continue;
                if (meine ? Besitzt(a) : a.kategorie == reiter) ziel.Add(a);
            }
        }

        /// <summary>Text, wenn ein Reiter leer ist.</summary>
        protected virtual string LeerText(int reiter) =>
            IstMeineReiter(reiter) ? "Nothing bought yet." : "No items here yet.";

        /// <summary>Gehoert der Artikel dem Spieler schon?</summary>
        protected virtual bool Besitzt(RioShopArtikel a) => RioKaeufe.Hat(a);

        /// <summary>Kauft man den Artikel nur einmal (Kleidung, Haus) oder immer wieder (Munition)?</summary>
        protected virtual bool Einmalig => true;

        /// <summary>Unter dem Rang des Artikels: gesperrt.</summary>
        protected virtual bool Gesperrt(RioShopArtikel a) => a.rangNoetig > RioRang.Stufe;

        /// <summary>Zeile unter dem Namen auf der Karte.</summary>
        protected virtual string KartenZeile(RioShopArtikel a) => a.beschreibung.Split('\n')[0];

        protected virtual string PreisText(RioShopArtikel a) => RioGeld.Text(a.preis);

        protected virtual Color PreisFarbe(RioShopArtikel a) =>
            Besitzt(a) && Einmalig ? RioVollbild.TextLeise
            : !KannZahlen(a.preis) ? RioHandyFarben.Hex(0xE7A57E) : Color.Lerp(Akzent, Color.white, 0.2f);

        /// <summary>Abzeichen unten rechts auf der Karte (leer: keins).</summary>
        protected virtual void Abzeichen(RioShopArtikel a, out string text, out Color farbe)
        {
            if (Gesperrt(a))
            {
                text = "RANK " + (a.rangNoetig + 1);
                farbe = RioVollbild.Braun;
                return;
            }
            if (Einmalig && Besitzt(a))
            {
                text = "OWNED";
                farbe = RioHandyFarben.Hex(0x3C7A45);
                return;
            }
            text = null;
            farbe = default;
        }

        /// <summary>Bild der Detailseite und ob es ein Platzhalter ist.</summary>
        protected virtual void DetailBild(RioShopArtikel a, out Sprite bild, out bool platzhalter)
        {
            bild = English && !a.bild ? null : a.BildGross;
            platzhalter = Platzhalter(a);
        }

        /// <summary>Bild der Karte im Raster. null: keins (dann nur <see cref="BildZusatz"/>).</summary>
        protected virtual Sprite KartenBild(RioShopArtikel a) => English && !a.bild ? null : a.Bild;

        /// <summary>Steht PLATZHALTER auf dem Bild?</summary>
        protected virtual bool Platzhalter(RioShopArtikel a) => a.ZeigtPlatzhalter;

        /// <summary>
        /// Eigenes Bild-Element ueber dem Bild (z. B. Kurs-Chart), einmal je
        /// Karte und fuer die Detailseite gebaut. null: keins.
        /// </summary>
        protected virtual Component BildZusatz(RectTransform rahmen, bool gross)
        {
            if (!English) return null;
            var illustration = RioUi.Kind("Product", rahmen).gameObject.AddComponent<RioPanorama>();
            illustration.raycastTarget = false;
            illustration.motif = RioPanorama.Motif.Product;
            RioUi.Strecken(illustration.rectTransform);
            illustration.transform.SetSiblingIndex(1);
            return illustration;
        }

        /// <summary>Das eigene Bild-Element fuer einen Artikel fuellen.</summary>
        protected virtual void BildZusatzFuellen(Component zusatz, RioShopArtikel a, bool gross)
        {
            if (zusatz is not RioPanorama illustration) return;
            illustration.item = a;
            illustration.enabled = !a.bild && (!gross || !_detailBild.enabled);
            illustration.SetVerticesDirty();
        }

        /// <summary>Text der Detailseite (Rich Text).</summary>
        protected virtual void DetailText(RioShopArtikel a, StringBuilder sb)
        {
            string zeile = KartenZeile(a);
            if (!string.IsNullOrEmpty(zeile)) sb.Append("<color=#D8C3A0>").Append(zeile).Append("</color>\n");
            RangZeile(a, sb);
            // Steht die Beschreibung schon in der Zeile (kurze Texte), nicht doppelt
            if (!string.IsNullOrEmpty(Copy(a)) && (zeile == null || !zeile.Contains(Copy(a).Trim())))
                sb.Append('\n').Append(Copy(a));
        }

        /// <summary>"Ab Rang Gerente (du: Soldado)" in Rot bzw. Gruen.</summary>
        protected void RangZeile(RioShopArtikel a, StringBuilder sb)
        {
            if (a.rangNoetig <= 0) return;
            bool frei = !Gesperrt(a);
            sb.Append(frei ? "<color=#8FD37F>" : "<color=#E7896E>")
              .Append(frei ? "Unlocked at rank " : "Requires rank ")
              .Append(a.rangNoetig + 1).Append(" (you: ").Append(RioRang.Stufe + 1).Append(")</color>\n");
        }

        /// <summary>Knoepfe der Detailseite (hoechstens drei).</summary>
        protected virtual void Aktionen(RioShopArtikel a, List<Aktion> l)
        {
            if (Gesperrt(a)) l.Add(new Aktion("RANK " + (a.rangNoetig + 1), RioVollbild.Braun, null, false));
            else if (Einmalig && Besitzt(a)) l.Add(new Aktion("OWNED", RioHandyFarben.Hex(0x3C7A45), null, false));
            else l.Add(new Aktion("BUY · " + RioGeld.Text(a.preis), Akzent, () => KaufenFragen(a)));
        }

        /// <summary>Darf man gerade kaufen (Platz im Inventar...)? Sonst grund als Meldung.</summary>
        protected virtual bool KannKaufen(RioShopArtikel a, out string grund)
        {
            grund = null;
            return true;
        }

        protected virtual string FrageTitel(RioShopArtikel a) => "Confirm purchase";

        protected virtual string KaufText(RioShopArtikel a) => "Buy " + Label(a) + " for " + RioGeld.Text(a.preis) + "?";

        protected virtual string GekauftMeldung(RioShopArtikel a) => "Purchased: " + Label(a);

        /// <summary>Was der Kauf bringt (Standard: in die Kaeufe, z. B. Kleiderschrank).</summary>
        protected virtual void Liefern(RioShopArtikel a) => RioKaeufe.Dazu(a);

        protected static string RangName(int stufe) => RioRang.Namen[Mathf.Clamp(stufe, 0, RioRang.Namen.Length - 1)];
    }
}
