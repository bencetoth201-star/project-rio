using System;
using System.Collections.Generic;
using System.Text;
using Rio.Ui;
using Rio.Waffenrad;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Rio.Handy
{
    /// <summary>
    /// RioNet: der Ingame-Browser. Eine Vollbild-App mit eigener Leiste
    /// (Zurueck, Vor, Neu laden, Adresse, Lesezeichen, Banco, X), Verlauf,
    /// Ladebalken und der Startseite „Achei!“ (Suchmaschine mit Lesezeichen).
    ///
    /// Jede Website (<see cref="RioSiteTheme"/>) bekommt einen eigenen,
    /// absichtlich billigen Rahmen: Kopf mit Logo, Stickern, Fake-Sternen und
    /// Besucherzaehler, Lauftext, Werbebanner am Rand. In der Mitte laeuft die
    /// alte App (Shop, Hehler, Wetten ...) unveraendert - Kaufen, Banco,
    /// Inventar und Rang bleiben ihre Sache, sie bekommt nur Farben und
    /// Schrift der Seite. Seiten werden beim ersten Besuch gebaut und gemerkt;
    /// bewegt wird nur die sichtbare.
    ///
    /// Pop-ups: hoechstens eins, fruehestens alle 8-15 s (je Seite), nie
    /// waehrend Laden, Rueckfrage oder Detailseite/Kauf. Das kleine X trifft
    /// man trotzdem (Mindest-Trefferflaeche), Zurueck schliesst zuerst das Pop-up.
    /// </summary>
    public partial class RioAppBrowser : RioVollbildApp
    {
        public RioNetDaten daten;

        const float ChromeHoehe = 112f, LadeHoehe = 6f, KnopfB = 96f, KnopfH = 88f, Rand = 12f;
        const float KopfQuer = 150f, KopfHoch = 232f, LaufH = 46f, Spalte = 210f, UntenH = 140f;
        string LesezeichenKey => ProfilKey + "Lesezeichen";
        string ProfilKey => RioGeld.Profil + (Privat ? "Rio.Sub." : "Rio.Wave.");
        /// <summary>Submundo (privat, .sub): ruhig, dunkel, ohne Werbung.</summary>
        public bool Privat => daten && daten.profil == RioNetDaten.Profil.Submundo;
        /// <summary>Portal-Layout (Seitenleiste, Krypto-Leiste) statt Billig-Rahmen: nur Submundo.</summary>
        public bool Portal => Privat;
        const string BesuchKey = "Rio.Net.Besuch.";
        const string Fehler = "fehler.rio";

        static readonly Color ChromeGrund = RioHandyFarben.Hex(0xD6D3CC);
        static readonly Color ChromeKnopfFarbe = RioHandyFarben.Hex(0xEDEAE4);
        static readonly Color ChromeKante = RioHandyFarben.Hex(0x7C7A75);
        static readonly Color ChromeText = RioHandyFarben.Hex(0x1E1E1E);
        static readonly Color LadeBlau = RioHandyFarben.Hex(0x2F6FE0);
        static readonly Color Gold = RioHandyFarben.Hex(0xFFC21A);

        public override string Titel => daten ? daten.suchmaschine : "RioWave";
        public override Color Akzent => Privat ? Rot : LadeBlau;
        public override bool EigeneLeiste => true;

        /// <summary>Submundo: Rueckfragen und Meldungen schwarz-rot statt im gruenen Handy-Stil.</summary>
        public override RioVollbild.FrageStil Stil => Privat ? SubmundoStil : null;

        static RioVollbild.FrageStil _submundoStil;
        static RioVollbild.FrageStil SubmundoStil => _submundoStil ??= new RioVollbild.FrageStil
        {
            fenster = RioHandyFarben.Hex(0x15131A),
            kante = RioHandyFarben.A(RioHandyFarben.Hex(0xCD163B), 0.85f),
            abdunkeln = new Color(0.02f, 0.01f, 0.02f, 0.8f),
            titel = RioHandyFarben.Hex(0xEEEAF2),
            text = RioHandyFarben.Hex(0xB4B0BC),
            ja = RioHandyFarben.Hex(0xCD163B),
            zweit = RioHandyFarben.Hex(0x4A4652),
            nein = RioHandyFarben.Hex(0x2C2933),
            meldung = RioHandyFarben.A(RioHandyFarben.Hex(0x1C1A22), 0.97f),
            warnung = RioHandyFarben.A(RioHandyFarben.Hex(0x6E0F22), 0.97f),
        };

        // ------------------------------------------------ Teile

        enum Art { Lauf, Blinken, Pulsieren, Wackeln, Drehen, Flackern, Funkeln, Steigen, Matrix, Neon }

        sealed class Effekt
        {
            public Art art;
            public RectTransform rt;
            public Graphic g;
            public TextMeshProUGUI t;
            public RectTransform feld;
            public Color c1, c2;
            public float tempo = 1f, staerke = 1f, phase, winkel, naechste, letzt;
        }

        sealed class Banner
        {
            public RectTransform rt;
            public RioHandyKnopf knopf;
        }

        sealed class Seite
        {
            public string adresse;
            public RioSiteTheme theme;
            public bool start, fehler;
            public RectTransform root, kopf, lauf, laufMaske, links, rechts, unten, inhalt, inhaltGrund, mitte, kacheln;
            public RioUiStil stil;
            public RioVollbild.Farben farben;
            public RioVollbildApp app;
            public RioHandyKnopf ersterKnopf;
            public TextMeshProUGUI logo, slogan, sterneText, zaehler, countdown, laufText, suche;
            public RectTransform sterne, zaehlerBlock, grinser, countdownBox, suchBox, suchKnoepfe;
            public readonly List<RectTransform> mittelTeile = new List<RectTransform>();
            public readonly List<Banner> banner = new List<Banner>();
            public readonly List<Effekt> effekte = new List<Effekt>();
            public Effekt laufEffekt;
            public int quer = -1, besucher, countdownRest, vorschlag, kachelnStand = -1;
            /// <summary>Eigener Inhalt (Banco, Casino, Wetter, Submundo-Seiten): wird neu gebaut.</summary>
            public RectTransform eigenFlaeche;
            public float eigenBreite = -1f;
            public TextMeshProUGUI[] kurse;
            public Image[] pfeile;
            public RectTransform yafw;
            public int gebautBild = -1;
            public readonly List<RectTransform> seitenKnoepfe = new List<RectTransform>();
            public float zaehlerZeit, countdownZeit, tippZeit;
            public bool ticker;
        }

        // Leiste
        RectTransform _chrome, _flaeche, _adressFeld, _kontoPille, _rechtsGruppe;
        RioKnopf _zurueck, _vor, _neu, _stern, _zu;
        TextMeshProUGUI _adresse, _konto;
        Image _ladeBalken;
        int _kontoStand = int.MinValue;
        int _knoepfeStand = -1;

        // Verlauf und Laden
        readonly List<string> _verlauf = new List<string>();
        int _pos = -1;
        bool _laedt, _langsam;
        float _ladeStart, _ladeDauer;
        string _ladeZiel;
        RectTransform _ladeSchirm, _langsamLeiste, _ladeDreher;
        TextMeshProUGUI _ladeText;

        // Seiten
        readonly Dictionary<string, Seite> _seiten = new Dictionary<string, Seite>();
        Seite _aktiv;
        List<string> _lesezeichen;
        int _lesezeichenStand;
        readonly StringBuilder _sb = new StringBuilder();

        // Pop-up
        RectTransform _popup, _popFenster, _popKopf;
        Image _popGrund, _popVerlauf, _popKopfBild;
        TextMeshProUGUI _popTitel, _popText;
        RioKnopf _popX, _popKnopf;
        bool _popupOffen, _popWackeln, _popKette;
        float _popupNaechste, _popZeit, _beben;
        int _xFlucht;
        RectTransform _popBalken;
        Image _popBalkenFuell;
        TextMeshProUGUI _popProzent;
        RioNetDaten.Popup _popDaten;

        // ------------------------------------------------ Lesezeichen im Handy, Hintergrund

        /// <summary>Die Apps hinter den Websites (fuer ihr Einrichten beim Spielstart).</summary>
        public IEnumerable<RioVollbildApp> SeitenApps()
        {
            if (daten == null || daten.seiten == null) yield break;
            foreach (var s in daten.seiten)
                if (s != null && s.seite != null) yield return s.seite;
        }

        // ------------------------------------------------ Aufbau

        protected override void Einrichten()
        {
            _flaeche = RioUi.Kind("Seiten", Rt);
            RioUi.Strecken(_flaeche);
            _flaeche.offsetMax = new Vector2(0f, -ChromeHoehe);
            _flaeche.gameObject.AddComponent<RectMask2D>();

            LadeSchirmBauen();
            PopupBauen();
            ChromeBauen();
        }

        void ChromeBauen()
        {
            _chrome = RioUi.Kind("Leiste", Rt);
            _chrome.anchorMin = new Vector2(0f, 1f);
            _chrome.anchorMax = Vector2.one;
            _chrome.pivot = new Vector2(0.5f, 1f);
            _chrome.sizeDelta = new Vector2(0f, ChromeHoehe);
            _chrome.anchoredPosition = Vector2.zero;
            StilSetzen(_chrome.gameObject.AddComponent<RioUiStil>(), RioNetSchrift.Billig, RioNetForm.Eckig, false, false, false, ChromeKante);

            RioUi.Strecken(RioUi.Bild("Grund", _chrome, RioUi.Weiss, ChromeGrund).rectTransform);
            RioUi.Strecken(RioUi.Bild("Licht", _chrome, RioUi.Verlauf, RioUi.A(Color.white, 0.55f)).rectTransform);
            var linie = RioUi.Bild("Linie", _chrome, RioUi.Weiss, ChromeKante).rectTransform;
            linie.anchorMin = Vector2.zero;
            linie.anchorMax = new Vector2(1f, 0f);
            linie.pivot = new Vector2(0.5f, 0f);
            linie.sizeDelta = new Vector2(0f, 2f);

            _zurueck = ChromeKnopf("Zurueck", RioNetGrafik.Sprite(RioNetGrafik.Form.Pfeil), Host.Zurueck);
            _zurueck.icon.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            _vor = ChromeKnopf("Vor", RioNetGrafik.Sprite(RioNetGrafik.Form.Pfeil), Vor);
            _neu = ChromeKnopf("Neu", RioNetGrafik.Sprite(RioNetGrafik.Form.NeuLaden), NeuLaden);
            float x = Rand;
            foreach (var k in new[] { _zurueck, _vor, _neu })
            {
                RioUi.Platz(k.rt, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(KnopfB, KnopfH));
                x += KnopfB + 8f;
            }

            // Rechts: Lesezeichen, Banco, X
            _rechtsGruppe = RioUi.Kind("Rechts", _chrome);
            _rechtsGruppe.anchorMin = new Vector2(1f, 0f);
            _rechtsGruppe.anchorMax = Vector2.one;
            _rechtsGruppe.pivot = new Vector2(1f, 0.5f);
            _rechtsGruppe.anchoredPosition = Vector2.zero;
            _stern = ChromeKnopf("Lesezeichen", RioNetGrafik.Sprite(RioNetGrafik.Form.SternRand), LesezeichenUmschalten, _rechtsGruppe);
            _zu = ChromeKnopf("Zu", RioNetGrafik.Sprite(RioNetGrafik.Form.Kreuz), () => Host.Schliessen(true), _rechtsGruppe, 36f);

            var pille = RioUi.Panel("Banco", _rechtsGruppe, RioHandyFarben.Hex(0xFAF8F2));
            _kontoPille = pille.rectTransform;
            _konto = RioUi.Text("Konto", _kontoPille, 30f, RioSchrift.Zahl, ChromeText);
            RioUi.Strecken(_konto.rectTransform, 10f);

            // Adresse dazwischen
            var feld = RioUi.Panel("Adresse", _chrome, Color.white);
            _adressFeld = feld.rectTransform;
            _adressFeld.anchorMin = new Vector2(0f, 0.5f);
            _adressFeld.anchorMax = new Vector2(1f, 0.5f);
            _adressFeld.pivot = new Vector2(0.5f, 0.5f);
            var ak = _adressFeld.gameObject.AddComponent<RioHandyKnopf>();
            ak.flaeche = feld;
            ak.Gedrueckt += () => Gehe(StartAdresse);
            var warn = RioUi.Bild("Warnung", _adressFeld, RioNetGrafik.Sprite(RioNetGrafik.Form.Warnung), RioHandyFarben.Hex(0xD9822B));
            warn.preserveAspect = true;
            RioUi.Platz(warn.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(36f, 36f));
            _adresse = RioUi.Text("Text", _adressFeld, 30f, RioSchrift.Text, ChromeText, TextAlignmentOptions.MidlineLeft);
            RioUi.Strecken(_adresse.rectTransform);
            _adresse.rectTransform.offsetMin = new Vector2(60f, 4f);
            _adresse.rectTransform.offsetMax = new Vector2(-14f, -4f);
            _adresse.enableAutoSizing = true;
            _adresse.fontSizeMin = 18f;
            _adresse.fontSizeMax = 30f;
            _adresse.overflowMode = Portal ? TextOverflowModes.Truncate : TextOverflowModes.Ellipsis;

            var balken = RioUi.Bild("Laden", _chrome, RioUi.Weiss, LadeBlau);
            _ladeBalken = balken;
            var br = balken.rectTransform;
            br.anchorMin = Vector2.zero;
            br.anchorMax = new Vector2(0f, 0f);
            br.pivot = Vector2.zero;
            br.sizeDelta = new Vector2(0f, LadeHoehe);
            br.anchoredPosition = new Vector2(0f, 2f);
            balken.gameObject.SetActive(false);

            if (Portal) PortalLeiste(feld, warn);
            ChromeAnordnen();
        }

        RioKnopf ChromeKnopf(string name, Sprite icon, Action tun, Transform eltern = null, float iconGroesse = 44f)
        {
            var k = RioVollbild.KnopfMitTreffer(name, eltern != null ? eltern : _chrome, ChromeKnopfFarbe, null, icon, 30f, iconGroesse);
            k.rt.GetComponent<RioHandyKnopf>().Gedrueckt += tun;
            return k;
        }

        void ChromeAnordnen()
        {
            float pilleB = Mathf.Max(200f, _konto.GetPreferredValues(_konto.text).x + 40f);
            float x = -Rand;
            RioUi.Platz(_zu.rt, new Vector2(1f, 0.5f), new Vector2(x, 0f), new Vector2(KnopfB, KnopfH));
            x -= KnopfB + 10f;
            RioUi.Platz(_kontoPille, new Vector2(1f, 0.5f), new Vector2(x, 0f), new Vector2(pilleB, KnopfH));
            if (!Portal) x -= pilleB + 10f;
            RioUi.Platz(_stern.rt, new Vector2(1f, 0.5f), new Vector2(x, 0f), new Vector2(KnopfB, KnopfH));
            x -= KnopfB;
            _rechtsGruppe.sizeDelta = new Vector2(-x, 0f);
            float links = Rand + 3f * (KnopfB + 8f) + 4f;
            _adressFeld.offsetMin = new Vector2(links, -KnopfH * 0.5f);
            _adressFeld.offsetMax = new Vector2(x - 10f, KnopfH * 0.5f);
            if (_adresseRoh.Length > 0) AdresseZeigen(_adresseRoh);
        }

        void LadeSchirmBauen()
        {
            _ladeSchirm = RioUi.Kind("Laedt", _flaeche);
            RioUi.Strecken(_ladeSchirm);
            StilSetzen(_ladeSchirm.gameObject.AddComponent<RioUiStil>(), RioNetSchrift.Billig, RioNetForm.Eckig, false, false, false, Color.clear);
            RioUi.Strecken(RioUi.Bild("Grund", _ladeSchirm, RioUi.Weiss, Color.white).rectTransform);
            var dreher = RioUi.Bild("Dreher", _ladeSchirm, RioNetGrafik.Sprite(RioNetGrafik.Form.NeuLaden), LadeBlau);
            dreher.preserveAspect = true;
            _ladeDreher = dreher.rectTransform;
            RioUi.Platz(_ladeDreher, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(90f, 90f));
            _ladeText = RioUi.Text("Text", _ladeSchirm, 32f, RioSchrift.Text, RioHandyFarben.Hex(0x555555));
            RioUi.Platz(_ladeText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1000f, 60f));
            _ladeSchirm.gameObject.SetActive(false);

            _langsamLeiste = RioUi.Kind("Langsam", _flaeche);
            _langsamLeiste.anchorMin = new Vector2(0f, 1f);
            _langsamLeiste.anchorMax = Vector2.one;
            _langsamLeiste.pivot = new Vector2(0.5f, 1f);
            _langsamLeiste.sizeDelta = new Vector2(0f, 58f);
            StilSetzen(_langsamLeiste.gameObject.AddComponent<RioUiStil>(), RioNetSchrift.Billig, RioNetForm.Eckig, false, false, false, Color.clear);
            RioUi.Strecken(RioUi.Bild("Grund", _langsamLeiste, RioUi.Weiss, RioHandyFarben.Hex(0xFFF1A8)).rectTransform);
            var lw = RioUi.Bild("Warnung", _langsamLeiste, RioNetGrafik.Sprite(RioNetGrafik.Form.Warnung), RioHandyFarben.Hex(0xC77700));
            lw.preserveAspect = true;
            RioUi.Platz(lw.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(36f, 36f));
            var lt = RioUi.Text("Text", _langsamLeiste, 26f, RioSchrift.Text, RioHandyFarben.Hex(0x3A2E00), TextAlignmentOptions.MidlineLeft);
            RioUi.Strecken(lt.rectTransform);
            lt.rectTransform.offsetMin = new Vector2(66f, 0f);
            lt.text = "Page loading slowly … Please wait. Or don't.";
            _langsamLeiste.gameObject.SetActive(false);
        }

        // ------------------------------------------------ Lebenslauf (Vollbild)

        public override void Ziel(string adresse)
        {
            _suche = "";
            PopupZu(false);
            if (_aktiv != null)
            {
                _aktiv.root.gameObject.SetActive(false);
                _aktiv = null;
            }
            _verlauf.Clear();
            _verlauf.Add(StartAdresse);
            if (daten != null && !daten.IstStart(adresse)) _verlauf.Add(Anzeige(adresse));
            _pos = _verlauf.Count - 1;
            LadenStarten(_verlauf[_pos]);
        }

        public override void Zeigen()
        {
            _kontoStand = int.MinValue;
            KontoZeigen();
            _knoepfeStand = -1;
            KnoepfeSetzen();
            if (_aktiv != null && !_laedt)
            {
                RioVollbild.FarbenSetzen(_aktiv.farben);
                if (_aktiv.app != null) _aktiv.app.Zeigen();
            }
        }

        public override void Verbergen()
        {
            PopupZu(false);
            Schreiben(false);
            _laedt = false;
            if (_aktiv != null && _aktiv.app != null) _aktiv.app.Verbergen();
        }

        public override void Jedesbild()
        {
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            KontoZeigen();
            if (_laedt) LadenJedesbild(t);
            if (!_laedt) Aktualisieren();
            if (_aktiv != null)
            {
                EffekteLaufen(_aktiv, t, dt);
                SeiteJedesbild(_aktiv, t);
                if (_aktiv.app != null) _aktiv.app.Jedesbild();
            }
            PopupJedesbild(t, dt);
            KnoepfeSetzen();
        }

        public override bool Zurueck()
        {
            if (_popupOffen)
            {
                PopupZu(true);
                return true;
            }
            if (!_laedt && DetailZurueck()) return true;
            if (!_laedt && _aktiv != null && _aktiv.app != null && _aktiv.app.Zurueck()) return true;
            if (_pos > 0)
            {
                _pos--;
                LadenStarten(_verlauf[_pos]);
                return true;
            }
            return false;
        }

        public override void Reiter(int richtung)
        {
            if (!_popupOffen && !_laedt && _aktiv != null && _aktiv.app != null) _aktiv.app.Reiter(richtung);
        }

        public override void GroesseGeaendert()
        {
            ChromeAnordnen();
            if (_aktiv != null)
            {
                Anordnen(_aktiv);
                if (_aktiv.app != null) _aktiv.app.GroesseGeaendert();
            }
            if (_popupOffen) PopupAnordnen();
        }

        public override RioHandyKnopf StartFokus
        {
            get
            {
                if (_popupOffen) return _popX.rt.GetComponent<RioHandyKnopf>();
                if (_aktiv != null && !_laedt)
                {
                    if (_aktiv.app != null && _aktiv.app.StartFokus != null) return _aktiv.app.StartFokus;
                    if (_aktiv.ersterKnopf != null) return _aktiv.ersterKnopf;
                }
                return _neu.rt.GetComponent<RioHandyKnopf>();
            }
        }

        public override bool KnopfErlaubt(RioHandyKnopf k)
        {
            if (k == null) return false;
            if (k.transform.IsChildOf(_chrome)) return !_popupOffen || k.transform.IsChildOf(_zurueck.rt) || k.transform.IsChildOf(_zu.rt);
            if (_popupOffen) return k.transform.IsChildOf(_popup);
            return !_laedt && (_aktiv?.app == null || _aktiv.app.KnopfErlaubt(k));
        }

        public override bool ListeErlaubt(RioHandyListe l) => !_popupOffen && !_laedt && (_aktiv?.app == null || _aktiv.app.ListeErlaubt(l));

        public override bool Beschaeftigt => _tippen || _detail.Length > 0 || _aktiv != null && _aktiv.app != null && _aktiv.app.Beschaeftigt;

        // ------------------------------------------------ Verlauf und Laden

        string StartAdresse => daten != null ? daten.startAdresse : "www.riowave.rio";

        /// <summary>Wie die Adresse in der Leiste steht (Schreibweise der Seite).</summary>
        string Anzeige(string adresse)
        {
            if (daten == null || daten.IstStart(adresse)) return StartAdresse;
            var th = daten.Seite(adresse);
            return th != null ? th.adresse : adresse.Trim();
        }

        /// <summary>Neue Seite oeffnen (Link, Banner, Lesezeichen): Verlauf vorwaerts kappen.</summary>
        void Gehe(string adresse)
        {
            adresse = Anzeige(adresse);
            PopupZu(false);
            if (_pos >= 0 && _pos < _verlauf.Count && RioSiteTheme.Normal(_verlauf[_pos]) == RioSiteTheme.Normal(adresse) && !_laedt)
            {
                NeuLaden();
                return;
            }
            if (_pos < _verlauf.Count - 1) _verlauf.RemoveRange(_pos + 1, _verlauf.Count - _pos - 1);
            _verlauf.Add(adresse);
            _pos = _verlauf.Count - 1;
            LadenStarten(adresse);
        }

        void Vor()
        {
            if (_pos >= _verlauf.Count - 1) return;
            PopupZu(false);
            _pos++;
            LadenStarten(_verlauf[_pos]);
        }

        void NeuLaden()
        {
            if (_pos < 0 || _pos >= _verlauf.Count) return;
            PopupZu(false);
            LadenStarten(_verlauf[_pos]);
        }

        void LadenStarten(string adresse)
        {
            Schreiben(false);
            _detail = "";
            _forecast = 0;
            _laedt = true;
            _ladeZiel = adresse;
            _ladeStart = Time.unscaledTime;
            var z = daten != null ? daten.ladeZeit : new Vector2(0.3f, 0.8f);
            _ladeDauer = Random.Range(z.x, z.y);
            _langsam = daten != null && Random.value < daten.langsamChance;
            if (_langsam) _ladeDauer += Random.Range(daten.langsamZeit.x, daten.langsamZeit.y);
            AdresseZeigen(adresse);
            _ladeText.text = Portal ? "Routing through 3 relays …" : "Connecting to " + adresse + " …";
            _ladeSchirm.gameObject.SetActive(_aktiv == null);
            _ladeSchirm.SetAsLastSibling();
            _langsamLeiste.SetAsLastSibling();
            _popup.SetAsLastSibling();
            _ladeBalken.gameObject.SetActive(true);
            LadeBalken(0f);
            _knoepfeStand = -1;
        }

        void LadenJedesbild(float t)
        {
            float p = Mathf.Clamp01((t - _ladeStart) / Mathf.Max(0.05f, _ladeDauer));
            // Langsam: bleibt lange bei 70 % haengen, dann der Rest auf einmal
            float anzeige = _langsam ? (p < 0.8f ? 0.7f * Mathf.Sqrt(p / 0.8f) : Mathf.Lerp(0.7f, 1f, (p - 0.8f) / 0.2f))
                                     : 1f - (1f - p) * (1f - p);
            LadeBalken(anzeige);
            _ladeDreher.localEulerAngles = new Vector3(0f, 0f, -t * 300f);
            bool langsamZeigen = _langsam && t - _ladeStart > 0.6f;
            if (_langsamLeiste.gameObject.activeSelf != langsamZeigen) _langsamLeiste.gameObject.SetActive(langsamZeigen);
            if (p >= 1f) SeiteZeigen(_ladeZiel);
        }

        void LadeBalken(float p)
        {
            var br = _ladeBalken.rectTransform;
            br.anchorMax = new Vector2(Mathf.Clamp01(p), 0f);
        }

        void SeiteZeigen(string adresse)
        {
            _laedt = false;
            _ladeBalken.gameObject.SetActive(false);
            _langsamLeiste.gameObject.SetActive(false);
            _ladeSchirm.gameObject.SetActive(false);

            string schluessel = Schluessel(adresse);
            bool gleich = _aktiv != null && _aktiv.adresse == schluessel;
            if (_aktiv != null)
            {
                if (_aktiv.app != null) _aktiv.app.Verbergen();
                if (!gleich) _aktiv.root.gameObject.SetActive(false);
            }

            if (!_seiten.TryGetValue(schluessel, out var s) || s == null)
            {
                s = SeiteBauen(schluessel);
                _seiten[schluessel] = s;
            }
            _aktiv = s;
            RioVollbild.FarbenSetzen(s.farben);
            s.root.gameObject.SetActive(true);
            s.root.SetSiblingIndex(0);
            if (s.start && !Portal) KachelnPruefen(s);
            if (Portal) Merken(s);
            if (s.start && _startAnsicht != null)
            {
                _detail = _startAnsicht;
                _startAnsicht = null;
            }
            Anordnen(s);
            EigenPruefen(s, true);
            Besuch(s);
            if (s.app != null)
            {
                s.app.Zeigen();
                s.app.GroesseGeaendert();
            }
            PopupPlanen();
            _knoepfeStand = -1;
            if (Portal && s.app != null && s.app.StartFokus != null) Host.FokusAuf(s.app.StartFokus);
            Host.FokusPruefen();
        }

        string Schluessel(string adresse)
        {
            if (daten == null || daten.IstStart(adresse)) return RioSiteTheme.Normal(StartAdresse);
            return daten.Seite(adresse) != null ? RioSiteTheme.Normal(adresse) : Fehler;
        }

        string _adresseRoh = "";

        /// <summary>Adresszeile; im schmalen Hochformat nur die Adresse (das Warnschild bleibt).</summary>
        void AdresseZeigen(string adresse)
        {
            _adresseRoh = adresse ?? "";
            if (Portal)
            {
                _adresse.text = "<color=#8C8792>sub://</color>" + RioSiteTheme.Normal(_adresseRoh);
                return;
            }
            float b = _adressFeld.rect.width;
            _adresse.text = b > 1f && b < 640f
                ? _adresseRoh
                : "<color=#B3261E>Not secure</color>  <color=#8A8A8A>|  http://</color>" + _adresseRoh + "<color=#8A8A8A>/</color>";
        }

        void KnoepfeSetzen()
        {
            bool zurueck = Portal || _popupOffen || _pos > 0 || Beschaeftigt;
            bool vor = _pos < _verlauf.Count - 1;
            bool stern = _aktiv != null && _aktiv.theme != null && !_laedt;
            bool gemerkt = stern && Gemerkt(_aktiv.theme.adresse);
            int stand = (zurueck ? 1 : 0) | (vor ? 2 : 0) | (stern ? 4 : 0) | (gemerkt ? 8 : 0);
            if (stand == _knoepfeStand) return;
            _knoepfeStand = stand;
            ChromeAn(_zurueck, zurueck);
            ChromeAn(_vor, vor);
            ChromeAn(_stern, stern);
            _stern.icon.sprite = RioNetGrafik.Sprite(gemerkt ? RioNetGrafik.Form.Stern : RioNetGrafik.Form.SternRand);
            if (gemerkt) _stern.icon.color = RioHandyFarben.Hex(0xE09A00);
        }

        /// <summary>Leistenknopf an/aus: aus wie bei alten Browsern hellgrau mit blassem Symbol.</summary>
        void ChromeAn(RioKnopf k, bool an)
        {
            RioVollbild.KnopfAn(k, an);
            if (Portal)
            {
                k.bild.color = an ? k.farbe : Privat ? Nacht : Blau;
                k.icon.color = RioUi.A(Color.white, an ? 1f : .32f);
                return;
            }
            if (an) return;
            k.bild.color = RioHandyFarben.Hex(0xDCD9D2);
            if (k.icon != null) k.icon.color = new Color(0f, 0f, 0f, 0.22f);
        }

        void KontoZeigen()
        {
            int k = RioGeld.Kontostand;
            if (k == _kontoStand) return;
            _kontoStand = k;
            _konto.text = "<size=70%><color=#666666>Banco</color></size>  " + RioGeld.Text(k);
            ChromeAnordnen();
        }

        // ------------------------------------------------ Lesezeichen und Besucher

        List<string> Lesezeichen()
        {
            if (_lesezeichen != null) return _lesezeichen;
            _lesezeichen = new List<string>();
            string key = LesezeichenKey;
            if (Portal && !Privat && !PlayerPrefs.HasKey(key)) key = RioGeld.Profil + "Rio.Net.Lesezeichen";
            string roh = PlayerPrefs.GetString(key, "");
            // Gespeicherte Lesezeichen, die alle ins Leere zeigen (Seiten umbenannt), zaehlen wie keine
            bool gueltig = false;
            if (daten != null)
                foreach (string a in roh.Split('|'))
                    gueltig |= daten.Seite(a) != null;
            if (!PlayerPrefs.HasKey(key) || (!gueltig && roh.Length > 0))
            {
                if (daten != null)
                    foreach (var s in daten.seiten)
                        if (s != null && s.lesezeichen) _lesezeichen.Add(RioSiteTheme.Normal(s.adresse));
            }
            else foreach (string a in roh.Split('|'))
                if (daten.Seite(a) != null && !_lesezeichen.Contains(RioSiteTheme.Normal(a)))
                    _lesezeichen.Add(RioSiteTheme.Normal(a));
            if (Portal && !PlayerPrefs.HasKey(LesezeichenKey)) PlayerPrefs.SetString(LesezeichenKey, string.Join("|", _lesezeichen));
            return _lesezeichen;
        }

        bool Gemerkt(string adresse) => Lesezeichen().Contains(RioSiteTheme.Normal(adresse));

        void LesezeichenUmschalten()
        {
            if (_aktiv == null || _aktiv.theme == null) return;
            var l = Lesezeichen();
            string a = RioSiteTheme.Normal(_aktiv.theme.adresse);
            bool weg = l.Remove(a);
            if (!weg) l.Add(a);
            PlayerPrefs.SetString(LesezeichenKey, string.Join("|", l));
            PlayerPrefs.Save();
            _lesezeichenStand++;
            _knoepfeStand = -1;
            Host.Meldung(weg ? "Bookmark removed." : "Bookmark saved · " + SiteLabel(_aktiv.theme));
        }

        void Besuch(Seite s)
        {
            if (s.theme == null || s.zaehler == null) return;
            string key = BesuchKey + s.adresse;
            s.besucher = PlayerPrefs.GetInt(key, s.theme.besucher) + 1;
            PlayerPrefs.SetInt(key, s.besucher);
            ZaehlerText(s);
            s.zaehlerZeit = Time.unscaledTime + Random.Range(2f, 6f);
        }

        static void ZaehlerText(Seite s) =>
            s.zaehler.text = "<mspace=0.62em>" + Mathf.Clamp(s.besucher, 0, 9999999).ToString("0000000") + "</mspace>";

        // ------------------------------------------------ Seiten bauen

        Seite SeiteBauen(string schluessel)
        {
            var s = new Seite { adresse = schluessel };
            s.root = RioUi.Kind("Seite_" + schluessel, _flaeche);
            RioUi.Strecken(s.root);
            s.stil = s.root.gameObject.AddComponent<RioUiStil>();
            if (Portal)
            {
                s.start = daten.IstStart(schluessel);
                s.theme = daten.Seite(schluessel);
                s.fehler = !s.start && !s.theme;
                s.stil.schatten = false;
                s.farben = s.theme && s.theme.seite ? s.theme.farben : SubFarben();
                RioVollbild.FarbenSetzen(s.farben);
                SubRahmenBauen(s);
                if (s.theme && s.theme.seite) AppEinbauen(s);
                else s.eigenFlaeche = s.inhalt;
                return s;
            }
            if (schluessel == RioSiteTheme.Normal(StartAdresse))
            {
                s.start = true;
                StartBauen(s);
                return s;
            }
            var th = daten != null ? daten.Seite(schluessel) : null;
            if (th == null)
            {
                s.fehler = true;
                FehlerBauen(s);
                return s;
            }
            s.theme = th;
            s.farben = th.farben;
            StilSetzen(s.stil, th.schrift, th.form, th.grossbuchstaben, th.kursiv, th.schatten, th.rand);
            RioVollbild.FarbenSetzen(s.farben);
            if (th.sauber) SauberBauen(s);
            else RahmenBauen(s);
            if (th.seite != null) AppEinbauen(s);
            else if (th.eigen != RioNetEigen.Keine) s.eigenFlaeche = s.inhalt;
            else FakeBauen(s);
            return s;
        }

        static void StilSetzen(RioUiStil st, RioNetSchrift schrift, RioNetForm form, bool gross, bool kursiv, bool schatten, Color rand)
        {
            var billig = TMP_Settings.defaultFontAsset;
            var schmal = RioUi.T != null ? RioUi.T.titel : null;
            st.titel = st.text = st.zahl = schrift == RioNetSchrift.Billig ? billig : schrift == RioNetSchrift.Schmal ? schmal : null;
            st.grossTitel = gross;
            st.kursivTitel = kursiv;
            st.schatten = schatten;
            st.titelAbstand = schrift == RioNetSchrift.Billig ? 0f : 2f;
            st.kontrast = true;
            st.kante = rand;
            switch (form)
            {
                case RioNetForm.Eckig:
                    st.panel = RioNetGrafik.Sprite(RioNetGrafik.Form.Eckig);
                    st.panelRand = RioNetGrafik.Sprite(RioNetGrafik.Form.EckigRand);
                    st.panelPpu = 1.5f;
                    break;
                case RioNetForm.Rund:
                    st.panel = RioNetGrafik.Sprite(RioNetGrafik.Form.Rund);
                    st.panelRand = RioNetGrafik.Sprite(RioNetGrafik.Form.RundRand);
                    st.panelPpu = 2f;
                    break;
                default:
                    st.panel = st.panelRand = null;
                    st.panelPpu = 1f;
                    break;
            }
        }

        Canvas Leinwand(RectTransform rt)
        {
            var c = rt.gameObject.AddComponent<Canvas>();
            var wurzel = Rt.GetComponentInParent<Canvas>();
            if (wurzel != null) c.additionalShaderChannels = wurzel.rootCanvas.additionalShaderChannels;
            return c;
        }

        static RectTransform Oben(RectTransform rt, float hoehe)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, hoehe);
            return rt;
        }

        static Image Verlauf(Transform eltern, Color unten, Color oben)
        {
            var g = RioUi.Bild("Grund", eltern, RioUi.Weiss, unten);
            RioUi.Strecken(g.rectTransform);
            var v = RioUi.Bild("Verlauf", eltern, RioUi.Verlauf, oben);
            RioUi.Strecken(v.rectTransform);
            return g;
        }

        void RahmenBauen(Seite s)
        {
            var th = s.theme;
            RioUi.Strecken(RioUi.Bild("Grund", s.root, RioUi.Weiss, Color.Lerp(th.farben.grund, Color.black, 0.3f)).rectTransform);
            var muster = RioNetGrafik.Muster(th.muster);
            if (muster != null)
            {
                var m = RioUi.Bild("Muster", s.root, muster, th.musterFarbe);
                m.type = Image.Type.Tiled;
                m.pixelsPerUnitMultiplier = th.muster == RioNetMuster.Tarn ? 0.55f : 1.25f;
                RioUi.Strecken(m.rectTransform);
            }
            if ((th.effekte & RioNetEffekt.Matrix) != 0) MatrixBauen(s, s.root, 26, 0.55f);

            KopfBauen(s);
            LaufBauen(s);

            // Werbung am Rand (quer: links und rechts, hoch: unten)
            s.links = RioUi.Kind("Links", s.root);
            s.rechts = RioUi.Kind("Rechts", s.root);
            s.unten = RioUi.Kind("Unten", s.root);
            foreach (var r in new[] { s.links, s.rechts, s.unten }) Leinwand(r);
            var ziele = Werbeziele(th, 4);
            for (int i = 0; i < ziele.Count; i++) s.banner.Add(BannerBauen(s, ziele[i], i));

            // Inhalt
            var ig = RioUi.Bild("InhaltGrund", s.root, RioUi.Weiss, th.farben.grund);
            s.inhaltGrund = ig.rectTransform;
            // Hacker-Regen auch hinter dem Inhalt (zwischen den Karten), leiser
            if ((th.effekte & RioNetEffekt.Matrix) != 0) MatrixBauen(s, s.inhaltGrund, 18, 0.13f);
            s.inhalt = RioUi.Kind("Inhalt", s.root);
            if (th.rand.a > 0.01f)
            {
                var r = RioUi.Bild("Rand", s.inhaltGrund, RioNetGrafik.Sprite(RioNetGrafik.Form.EckigRand), th.rand);
                r.type = Image.Type.Sliced;
                r.pixelsPerUnitMultiplier = 1.2f;
                RioUi.Strecken(r.rectTransform, -5f);
            }
        }

        List<RioSiteTheme> Werbeziele(RioSiteTheme th, int n)
        {
            var quelle = new List<RioSiteTheme>();
            if (th.werbung != null)
                foreach (var w in th.werbung)
                    if (w != null && w != th) quelle.Add(w);
            if (quelle.Count == 0 && daten != null)
                foreach (var w in daten.seiten)
                    if (w != null && w != th) quelle.Add(w);
            // Mischen, dann reihum auffuellen
            for (int i = quelle.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (quelle[i], quelle[j]) = (quelle[j], quelle[i]);
            }
            var l = new List<RioSiteTheme>();
            for (int i = 0; i < n && quelle.Count > 0; i++) l.Add(quelle[i % quelle.Count]);
            return l;
        }

        void KopfBauen(Seite s)
        {
            var th = s.theme;
            s.kopf = RioUi.Kind("Kopf", s.root);
            Leinwand(s.kopf);
            Verlauf(s.kopf, th.kopf2, th.kopf);

            if ((th.effekte & RioNetEffekt.Feuer) != 0)
                for (int i = 0; i < 11; i++)
                {
                    float g = Random.Range(70f, 120f);
                    var f = RioUi.Bild("Flamme", s.kopf, RioNetGrafik.Sprite(RioNetGrafik.Form.Flamme), RioHandyFarben.Hex(0xFF5A00));
                    var fr = f.rectTransform;
                    fr.anchorMin = fr.anchorMax = new Vector2((i + 0.5f) / 11f, 0f);
                    fr.pivot = new Vector2(0.5f, 0.1f);
                    fr.sizeDelta = new Vector2(g * 0.8f, g);
                    fr.anchoredPosition = new Vector2(Random.Range(-20f, 20f), -6f);
                    s.effekte.Add(new Effekt
                    {
                        art = Art.Flackern, rt = fr, g = f, c1 = RioHandyFarben.Hex(0xFF4A00), c2 = RioHandyFarben.Hex(0xFFD21F),
                        tempo = Random.Range(5f, 9f), staerke = 0.35f, phase = Random.value * 50f,
                    });
                }
            if ((th.effekte & RioNetEffekt.Herzen) != 0)
                for (int i = 0; i < 9; i++)
                {
                    float g = Random.Range(22f, 46f);
                    var h = RioUi.Bild("Herz", s.kopf, RioNetGrafik.Sprite(RioNetGrafik.Form.Herz), RioHandyFarben.Hex(i % 2 == 0 ? 0xFF4F8B : 0xFFB3CF));
                    var hr = h.rectTransform;
                    hr.anchorMin = hr.anchorMax = new Vector2(Random.Range(0.42f, 0.98f), 0f);
                    hr.sizeDelta = new Vector2(g, g);
                    s.effekte.Add(new Effekt
                    {
                        art = Art.Steigen, rt = hr, g = h, feld = s.kopf, c1 = h.color,
                        tempo = Random.Range(0.12f, 0.25f), phase = Random.value, staerke = Random.Range(10f, 24f),
                    });
                }

            // Logo (gekippt), Slogan
            var logoHalter = RioUi.Kind("LogoHalter", s.kopf);
            if ((th.effekte & RioNetEffekt.Neon) != 0)
            {
                var glanz = RioUi.Bild("Glanz", logoHalter, RioUi.Glanz, RioUi.A(th.logoRand, 0.45f));
                RioUi.Strecken(glanz.rectTransform, -30f);
            }
            s.logo = RioUi.Text("Logo", logoHalter, 84f, RioSchrift.Titel, th.logoFarbe, TextAlignmentOptions.MidlineLeft);
            RioUi.Strecken(s.logo.rectTransform);
            s.logo.text = th.logo;
            s.logo.enableAutoSizing = true;
            s.logo.fontSizeMin = 36f;
            s.logo.fontSizeMax = 78f;
            if (th.logoRand.a > 0.01f)
            {
                s.logo.outlineWidth = 0.22f;
                s.logo.outlineColor = th.logoRand;
            }
            logoHalter.localEulerAngles = new Vector3(0f, 0f, th.schraeg);
            if ((th.effekte & RioNetEffekt.Neon) != 0)
                s.effekte.Add(new Effekt { art = Art.Neon, g = s.logo, c1 = th.logoFarbe, c2 = Color.Lerp(th.logoFarbe, th.kopf2, 0.7f), phase = Random.value * 10f });
            s.mitte = logoHalter;

            s.slogan = RioUi.Text("Slogan", s.kopf, 28f, RioSchrift.Text, th.sloganFarbe, TextAlignmentOptions.MidlineLeft);
            s.slogan.text = th.slogan;
            s.slogan.fontStyle |= FontStyles.Italic;
            s.slogan.enableAutoSizing = true;
            s.slogan.fontSizeMin = 18f;
            s.slogan.fontSizeMax = 28f;
            if ((th.effekte & RioNetEffekt.Blinken) != 0)
                s.effekte.Add(new Effekt { art = Art.Blinken, g = s.slogan, c1 = th.sloganFarbe, c2 = RioUi.A(th.sloganFarbe, 0.4f), tempo = 1.4f });

            // Sterne und Besucherzaehler
            s.sterne = RioUi.Kind("Sterne", s.kopf);
            for (int i = 0; i < 5; i++)
            {
                var st = RioUi.Bild("Stern" + i, s.sterne, RioNetGrafik.Sprite(RioNetGrafik.Form.Stern), RioUi.Lesbar(Gold, RioUi.A(th.kopf, 1f), 2f));
                RioUi.Platz(st.rectTransform, new Vector2(0f, 0.5f), new Vector2(i * 36f, 0f), new Vector2(34f, 34f));
            }
            s.sterneText = RioUi.Text("Wertung", s.sterne, 22f, RioSchrift.Text, RioUi.Kontrast(th.kopf), TextAlignmentOptions.MidlineLeft);
            RioUi.Platz(s.sterneText.rectTransform, new Vector2(0f, 0.5f), new Vector2(188f, 0f), new Vector2(220f, 34f));
            s.sterneText.text = th.sterne.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " (" + th.bewertungen + " reviews)";

            s.zaehlerBlock = RioUi.Kind("Besucher", s.kopf);
            var zl = RioUi.Text("Text", s.zaehlerBlock, 20f, RioSchrift.Text, RioUi.Kontrast(th.kopf2), TextAlignmentOptions.MidlineLeft);
            RioUi.Platz(zl.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 40f));
            zl.text = "Visitor no.";
            var zb = RioUi.Bild("Kasten", s.zaehlerBlock, RioUi.Weiss, RioHandyFarben.Hex(0x0B0B0B));
            RioUi.Platz(zb.rectTransform, new Vector2(0f, 0.5f), new Vector2(140f, 0f), new Vector2(190f, 42f));
            var zr = RioUi.Bild("Rand", zb.rectTransform, RioNetGrafik.Sprite(RioNetGrafik.Form.EckigRand), RioHandyFarben.Hex(0x9A9A9A));
            zr.type = Image.Type.Sliced;
            zr.pixelsPerUnitMultiplier = 2f;
            RioUi.Strecken(zr.rectTransform);
            s.zaehler = RioUi.Text("Zahl", zb.rectTransform, 28f, RioSchrift.Zahl, RioHandyFarben.Hex(0x39FF6A), TextAlignmentOptions.Center, false);
            RioUi.Strecken(s.zaehler.rectTransform);
            s.besucher = th.besucher;
            ZaehlerText(s);

            // Mitte: Grinser, Sticker
            if ((th.effekte & RioNetEffekt.Grinser) != 0) s.mittelTeile.Add(GrinserBauen(s));
            if (th.sticker != null)
                for (int i = 0; i < th.sticker.Length && i < 3; i++)
                    s.mittelTeile.Add(StickerBauen(s, th.sticker[i], i));

            if ((th.effekte & RioNetEffekt.Glitzer) != 0)
                for (int i = 0; i < 14; i++)
                {
                    float g = Random.Range(16f, 40f);
                    var f = RioUi.Bild("Funkeln", s.kopf, RioNetGrafik.Sprite(RioNetGrafik.Form.Funkeln), i % 3 == 0 ? Gold : Color.white);
                    var fr = f.rectTransform;
                    fr.anchorMin = fr.anchorMax = new Vector2(Random.value, Random.value);
                    fr.sizeDelta = new Vector2(g, g);
                    s.effekte.Add(new Effekt { art = Art.Funkeln, rt = fr, feld = s.kopf, tempo = Random.Range(0.6f, 1.3f), phase = Random.value });
                }
        }

        RectTransform StickerBauen(Seite s, string text, int i)
        {
            var farben = new[] { (0xFFE600, 0xD7001B), (0xE3001B, 0xFFF200), (0x18C93A, 0xFFFFFF) };
            var (grund, schrift) = farben[i % farben.Length];
            var halter = RioUi.Kind("Sticker" + i, s.kopf);
            var b = RioUi.Bild("Stern", halter, RioNetGrafik.Sprite(RioNetGrafik.Form.Sticker), RioHandyFarben.Hex(grund));
            RioUi.Strecken(b.rectTransform);
            var t = RioUi.Text("Text", halter, 30f, RioSchrift.Titel, RioHandyFarben.Hex(schrift), TextAlignmentOptions.Center, false);
            RioUi.Strecken(t.rectTransform, 18f);
            t.text = text;
            t.enableAutoSizing = true;
            t.fontSizeMin = 14f;
            t.fontSizeMax = 34f;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.fontStyle |= FontStyles.Bold;
            float winkel = i % 2 == 0 ? -12f : 10f;
            halter.localEulerAngles = new Vector3(0f, 0f, winkel);
            s.effekte.Add(new Effekt { art = Art.Pulsieren, rt = halter, tempo = 1.1f + i * 0.3f, staerke = 0.07f, phase = i });
            if (i == 0 && (s.theme.effekte & RioNetEffekt.Blinken) != 0)
                s.effekte.Add(new Effekt { art = Art.Blinken, g = b, c1 = RioHandyFarben.Hex(grund), c2 = Color.white, tempo = 2f });
            return halter;
        }

        RectTransform GrinserBauen(Seite s)
        {
            var g = RioUi.Kind("Grinser", s.kopf);
            g.sizeDelta = new Vector2(140f, 140f);
            Color haut = RioHandyFarben.Hex(0xE7B088), dunkel = RioHandyFarben.Hex(0x2A1A10);
            void Teil(string name, Sprite sp, Color c, Vector2 pos, Vector2 groesse, bool rand = false)
            {
                var b = RioUi.Bild(name, g, sp, c);
                if (rand)
                {
                    b.type = Image.Type.Sliced;
                    b.pixelsPerUnitMultiplier = 3f;
                }
                RioUi.Platz(b.rectTransform, new Vector2(0.5f, 0.5f), pos, groesse);
            }
            Teil("Kragen", RioNetGrafik.Sprite(RioNetGrafik.Form.Rund), RioHandyFarben.Hex(0x1F3F9A), new Vector2(0f, -64f), new Vector2(120f, 40f), true);
            Teil("Kopf", RioUi.Kreis, haut, new Vector2(0f, 4f), new Vector2(122f, 128f));
            Teil("Haare", RioNetGrafik.Sprite(RioNetGrafik.Form.Rund), dunkel, new Vector2(0f, 56f), new Vector2(118f, 42f), true);
            Teil("Wange1", RioUi.Kreis, RioUi.A(RioHandyFarben.Hex(0xFF7A8A), 0.55f), new Vector2(-46f, -10f), new Vector2(22f, 16f));
            Teil("Wange2", RioUi.Kreis, RioUi.A(RioHandyFarben.Hex(0xFF7A8A), 0.55f), new Vector2(46f, -10f), new Vector2(22f, 16f));
            Teil("Auge1", RioUi.Kreis, Color.white, new Vector2(-22f, 16f), new Vector2(26f, 22f));
            Teil("Auge2", RioUi.Kreis, Color.white, new Vector2(22f, 16f), new Vector2(26f, 22f));
            Teil("Pupille1", RioUi.Kreis, dunkel, new Vector2(-20f, 14f), new Vector2(11f, 11f));
            Teil("Pupille2", RioUi.Kreis, dunkel, new Vector2(24f, 14f), new Vector2(11f, 11f));
            // Lachen: dunkle Scheibe, oben Zahnreihe, obere Haelfte von Haut verdeckt
            Teil("Mund", RioUi.Kreis, RioHandyFarben.Hex(0x5A1020), new Vector2(0f, -22f), new Vector2(78f, 64f));
            Teil("Zunge", RioUi.Kreis, RioHandyFarben.Hex(0xE0506A), new Vector2(0f, -44f), new Vector2(40f, 20f));
            Teil("Zaehne", RioNetGrafik.Sprite(RioNetGrafik.Form.Rund), Color.white, new Vector2(0f, -25f), new Vector2(68f, 16f), true);
            Teil("Deckel", RioUi.Weiss, haut, new Vector2(0f, -3f), new Vector2(80f, 36f));
            Teil("Braue1", RioNetGrafik.Sprite(RioNetGrafik.Form.Rund), dunkel, new Vector2(-22f, 36f), new Vector2(28f, 8f), true);
            Teil("Braue2", RioNetGrafik.Sprite(RioNetGrafik.Form.Rund), dunkel, new Vector2(22f, 36f), new Vector2(28f, 8f), true);
            var blitz = RioUi.Bild("Blitz", g, RioNetGrafik.Sprite(RioNetGrafik.Form.Funkeln), Color.white);
            RioUi.Platz(blitz.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(24f, -20f), new Vector2(30f, 30f));
            s.effekte.Add(new Effekt { art = Art.Pulsieren, rt = blitz.rectTransform, tempo = 1.6f, staerke = 0.5f });
            s.effekte.Add(new Effekt { art = Art.Wackeln, rt = g, tempo = 1.1f, staerke = 5f });
            return g;
        }

        void LaufBauen(Seite s)
        {
            var th = s.theme;
            s.lauf = RioUi.Kind("Lauf", s.root);
            Leinwand(s.lauf);
            RioUi.Strecken(RioUi.Bild("Grund", s.lauf, RioUi.Weiss, th.lauf).rectTransform);
            s.laufMaske = RioUi.Kind("Maske", s.lauf);
            RioUi.Strecken(s.laufMaske);
            s.laufMaske.gameObject.AddComponent<RectMask2D>();
            s.laufText = RioUi.Text("Text", s.laufMaske, 28f, RioSchrift.Titel, th.laufText, TextAlignmentOptions.MidlineLeft, false);
            var lr = s.laufText.rectTransform;
            lr.anchorMin = new Vector2(0f, 0f);
            lr.anchorMax = new Vector2(0f, 1f);
            lr.pivot = new Vector2(0f, 0.5f);
            s.ticker = (th.effekte & RioNetEffekt.Ticker) != 0;
            LaufTextSetzen(s);
            s.laufEffekt = new Effekt { art = Art.Lauf, rt = lr, t = s.laufText, feld = s.laufMaske, tempo = 150f };
            s.effekte.Add(s.laufEffekt);

            if ((th.effekte & RioNetEffekt.Countdown) != 0)
            {
                var box = RioUi.Bild("Countdown", s.lauf, RioUi.Weiss, RioHandyFarben.Hex(0xD7001B));
                s.countdownBox = box.rectTransform;
                s.countdownBox.anchorMin = new Vector2(1f, 0f);
                s.countdownBox.anchorMax = Vector2.one;
                s.countdownBox.pivot = new Vector2(1f, 0.5f);
                s.countdownBox.sizeDelta = new Vector2(420f, 0f);
                s.countdown = RioUi.Text("Text", s.countdownBox, 28f, RioSchrift.Zahl, RioHandyFarben.Hex(0xFFF200), TextAlignmentOptions.Center, false);
                RioUi.Strecken(s.countdown.rectTransform, 4f);
                s.countdownRest = Random.Range(4 * 60, 10 * 60);
                s.effekte.Add(new Effekt { art = Art.Blinken, g = box, c1 = RioHandyFarben.Hex(0xD7001B), c2 = RioHandyFarben.Hex(0x8A0012), tempo = 1f });
            }
        }

        void LaufTextSetzen(Seite s)
        {
            var th = s.theme;
            _sb.Clear();
            if (s.ticker && RioBoerse.Werte != null && RioBoerse.Werte.Count > 0)
            {
                foreach (var w in RioBoerse.Werte)
                {
                    if (w == null) continue;
                    float p = RioBoerse.Aenderung(w);
                    _sb.Append(w.kuerzel).Append(' ').Append(RioBoerse.KursText(RioBoerse.Kurs(w))).Append(' ')
                       .Append(p >= 0f ? "<color=#39E66B>" : "<color=#FF5A5A>").Append(RioBoerse.ProzentText(p)).Append("</color>     ");
                }
                _sb.Append("+++ TO THE MOON!!! +++     ");
            }
            else if (th.lauftexte != null)
                foreach (var l in th.lauftexte) _sb.Append(l).Append("   +++   ");
            s.laufText.text = _sb.ToString();
            var size = s.laufText.GetPreferredValues(s.laufText.text);
            s.laufText.rectTransform.sizeDelta = new Vector2(size.x + 20f, 0f);
        }

        Banner BannerBauen(Seite s, RioSiteTheme ziel, int i)
        {
            var b = new Banner();
            var halter = RioUi.Kind("Banner" + i, s.links);
            var grund = Verlauf(halter, RioUi.A(ziel.kopf2, 1f), RioUi.A(ziel.kopf, 1f));
            b.rt = halter;

            Color bg = RioUi.A(ziel.kopf, 1f);
            var rand = RioUi.Bild("Rand", halter, RioNetGrafik.Sprite(RioNetGrafik.Form.EckigRand), Gold);
            rand.type = Image.Type.Sliced;
            rand.pixelsPerUnitMultiplier = 0.9f;
            RioUi.Strecken(rand.rectTransform);
            s.effekte.Add(new Effekt { art = Art.Blinken, g = rand, c1 = Gold, c2 = RioHandyFarben.Hex(0xE3001B), tempo = 1.6f + i * 0.2f, phase = i * 0.37f });

            var anzeige = RioUi.Text("Anzeige", halter, 15f, RioSchrift.Text, RioUi.A(RioUi.Kontrast(bg), 0.75f), TextAlignmentOptions.TopLeft, false);
            RioUi.Strecken(anzeige.rectTransform, 10f);
            anzeige.text = "AD";

            var logo = RioUi.Text("Logo", halter, 40f, RioSchrift.Titel, RioUi.Lesbar(ziel.logoFarbe, bg, 3f), TextAlignmentOptions.Center);
            logo.rectTransform.anchorMin = new Vector2(0f, 0.42f);
            logo.rectTransform.anchorMax = new Vector2(1f, 0.92f);
            logo.rectTransform.offsetMin = new Vector2(10f, 0f);
            logo.rectTransform.offsetMax = new Vector2(-10f, 0f);
            logo.text = ziel.logo;
            logo.enableAutoSizing = true;
            logo.fontSizeMin = 18f;
            logo.fontSizeMax = 42f;
            logo.textWrappingMode = TextWrappingModes.Normal;

            Color unten = RioUi.A(ziel.kopf2, 1f);
            var text = RioUi.Text("Text", halter, 24f, RioSchrift.Titel, RioUi.Kontrast(unten), TextAlignmentOptions.Center, false);
            text.rectTransform.anchorMin = new Vector2(0f, 0.06f);
            text.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            text.rectTransform.offsetMin = new Vector2(12f, 0f);
            text.rectTransform.offsetMax = new Vector2(-12f, 0f);
            text.text = ziel.bannerText;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14f;
            text.fontSizeMax = 26f;
            text.textWrappingMode = TextWrappingModes.Normal;
            s.effekte.Add(new Effekt { art = Art.Pulsieren, rt = text.rectTransform, tempo = 1.3f + i * 0.15f, staerke = 0.06f, phase = i });

            b.knopf = halter.gameObject.AddComponent<RioHandyKnopf>();
            b.knopf.flaeche = grund;
            string adresse = ziel.adresse;
            b.knopf.Gedrueckt += () => Gehe(adresse);
            if (s.ersterKnopf == null) s.ersterKnopf = b.knopf;
            return b;
        }

        void MatrixBauen(Seite s, RectTransform eltern, int spalten, float alpha)
        {
            var m = RioUi.Kind("Matrix", eltern);
            RioUi.Strecken(m);
            Leinwand(m);
            m.gameObject.AddComponent<RectMask2D>();
            var schrift = TMP_Settings.defaultFontAsset;
            int Spalten = spalten;
            for (int i = 0; i < Spalten; i++)
            {
                var t = RioUi.Text("Spalte" + i, m, 26f, RioSchrift.Text, RioUi.A(RioHandyFarben.Hex(0x2BFF6A), alpha), TextAlignmentOptions.Top, false);
                if (schrift != null) t.font = schrift;
                t.lineSpacing = -18f;
                t.text = MatrixText(18);
                var r = t.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2((i + 0.5f) / Spalten, 1f);
                r.pivot = new Vector2(0.5f, 0f);
                r.sizeDelta = new Vector2(34f, 600f);
                r.anchoredPosition = new Vector2(0f, -Random.Range(0f, 900f));
                s.effekte.Add(new Effekt { art = Art.Matrix, rt = r, t = t, feld = m, tempo = Random.Range(80f, 210f), naechste = Random.value });
            }
        }

        static readonly char[] MatrixZeichen = "0123456789ABCDEF$#%&@*+=<>?!".ToCharArray();

        string MatrixText(int n)
        {
            _sb.Clear();
            for (int i = 0; i < n; i++)
            {
                if (i > 0) _sb.Append('\n');
                _sb.Append(MatrixZeichen[Random.Range(0, MatrixZeichen.Length)]);
            }
            return _sb.ToString();
        }

        void AppEinbauen(Seite s)
        {
            var th = s.theme;
            var app = Instantiate(th.seite, s.inhalt, false);
            app.name = th.seite.name;
            RioUi.Strecken(app.Rt);
            if (app is RioShopApp shop)
            {
                shop.AkzentStil = th.akzent;
                shop.zahlarten = th.zahlarten;
            }
            if (app is RioAppWetten wetten) wetten.zahlarten = th.zahlarten;
            app.gameObject.SetActive(true);
            app.Anmelden(Host);
            s.app = app;
        }

        void FakeBauen(Seite s)
        {
            var th = s.theme;
            var f = th.farben;
            var titel = RioUi.Text("Titel", s.inhalt, 64f, RioSchrift.Titel, RioUi.Lesbar(th.akzent, f.grund, 3f), TextAlignmentOptions.Center);
            titel.rectTransform.anchorMin = new Vector2(0f, 0.68f);
            titel.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            titel.rectTransform.offsetMin = new Vector2(30f, 0f);
            titel.rectTransform.offsetMax = new Vector2(-30f, 0f);
            titel.text = th.fakeTitel;
            titel.textWrappingMode = TextWrappingModes.Normal;
            titel.enableAutoSizing = true;
            titel.fontSizeMin = 30f;
            titel.fontSizeMax = 72f;
            s.effekte.Add(new Effekt { art = Art.Blinken, g = titel, c1 = titel.color, c2 = RioUi.Lesbar(th.logoFarbe, f.grund, 3f), tempo = 1.5f });

            var text = RioUi.Text("Text", s.inhalt, 32f, RioSchrift.Text, f.text, TextAlignmentOptions.Center);
            text.rectTransform.anchorMin = new Vector2(0f, 0.32f);
            text.rectTransform.anchorMax = new Vector2(1f, 0.68f);
            text.rectTransform.offsetMin = new Vector2(50f, 0f);
            text.rectTransform.offsetMax = new Vector2(-50f, 0f);
            text.text = th.fakeText;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = 20f;
            text.fontSizeMax = 34f;

            var k = RioVollbild.KnopfMitTreffer("Los", s.inhalt, th.akzent, th.fakeKnopf, null, 40f);
            RioUi.Platz(k.rt, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(620f, 128f));
            var ziel = th.fakeZiel;
            string meldung = th.fakeMeldung;
            var hk = k.rt.GetComponent<RioHandyKnopf>();
            hk.Gedrueckt += () =>
            {
                if (ziel != null) Gehe(ziel.adresse);
                else Host.Meldung(meldung, true);
            };
            s.ersterKnopf = hk;

            var klein = RioUi.Text("Kleingedrucktes", s.inhalt, 18f, RioSchrift.Text, RioUi.A(f.text, 0.6f), TextAlignmentOptions.Bottom, false);
            RioUi.Platz(klein.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(1200f, 40f));
            klein.text = "*No guarantee. None at all. Phone required. Legal recourse? Never heard of it.";
        }

        // ------------------------------------------------ Startseite und Fehler

        static RioVollbild.Farben HellFarben() => new RioVollbild.Farben
        {
            grund = Color.white,
            flaeche = RioHandyFarben.Hex(0xF1F1F1),
            karte = RioHandyFarben.Hex(0xEDEDED),
            karteHell = RioHandyFarben.Hex(0xF7F7F7),
            braun = RioHandyFarben.Hex(0xCFCFCF),
            braunHell = RioHandyFarben.Hex(0xE2E2E2),
            text = RioHandyFarben.Hex(0x202124),
            textLeise = RioHandyFarben.Hex(0x5F6368),
            gruen = RioHandyFarben.Hex(0x1E8E3E),
            rot = RioHandyFarben.Hex(0xC5221F),
        };

        void StartBauen(Seite s)
        {
            if (!Privat)
            {
                WelleBauen(s);
                return;
            }
            s.farben = HellFarben();
            StilSetzen(s.stil, RioNetSchrift.Normal, RioNetForm.Rund, false, false, false, RioHandyFarben.Hex(0xC4C4C4));
            RioUi.Strecken(RioUi.Bild("Grund", s.root, RioUi.Weiss, Color.white).rectTransform);
            s.mitte = RioUi.Kind("Mitte", s.root);
            s.mitte.anchorMin = new Vector2(0f, 0f);
            s.mitte.anchorMax = Vector2.one;
            s.mitte.offsetMin = new Vector2(0f, LaufH);
            s.mitte.offsetMax = Vector2.zero;

            string name = daten != null ? daten.suchmaschine : "RioWave";
            s.logo = RioUi.Text("Logo", s.mitte, 150f, RioSchrift.Titel, Color.white);
            _sb.Clear();
            var farben = daten != null && daten.logoFarben != null && daten.logoFarben.Length > 0 ? daten.logoFarben : new[] { LadeBlau };
            for (int i = 0; i < name.Length; i++)
                _sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(farben[i % farben.Length])).Append('>').Append(name[i]).Append("</color>");
            s.logo.text = _sb.ToString();
            s.logo.fontStyle |= FontStyles.Italic;
            s.logo.outlineWidth = 0.12f;
            s.logo.outlineColor = RioHandyFarben.Hex(0x202124);

            s.slogan = RioUi.Text("Slogan", s.mitte, 30f, RioSchrift.Text, RioHandyFarben.Hex(0x5F6368));
            s.slogan.text = daten != null ? daten.startSlogan : "";

            var box = RioUi.Panel("Suche", s.mitte, Color.white);
            s.suchBox = box.rectTransform;
            var lupe = RioUi.Bild("Lupe", s.suchBox, RioNetGrafik.Sprite(RioNetGrafik.Form.Lupe), RioHandyFarben.Hex(0x9AA0A6));
            lupe.preserveAspect = true;
            RioUi.Platz(lupe.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(40f, 40f));
            s.suche = RioUi.Text("Text", s.suchBox, 32f, RioSchrift.Text, RioHandyFarben.Hex(0x202124), TextAlignmentOptions.MidlineLeft);
            RioUi.Strecken(s.suche.rectTransform);
            s.suche.rectTransform.offsetMin = new Vector2(80f, 0f);
            s.suche.rectTransform.offsetMax = new Vector2(-24f, 0f);
            s.suche.overflowMode = TextOverflowModes.Ellipsis;
            var sk = s.suchBox.gameObject.AddComponent<RioHandyKnopf>();
            sk.flaeche = box;
            sk.Gedrueckt += () => VorschlagWeiter(s, true);
            s.vorschlag = Random.Range(0, 100);
            VorschlagWeiter(s, false);

            s.suchKnoepfe = RioUi.Kind("Knoepfe", s.mitte);
            var finden = RioVollbild.KnopfMitTreffer("Finden", s.suchKnoepfe, LadeBlau, "Search!", null, 32f);
            RioUi.Platz(finden.rt, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300f, 96f));
            finden.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => Gehe(VorschlagZiel(s));
            var gluck = RioVollbild.KnopfMitTreffer("Zufall", s.suchKnoepfe, RioHandyFarben.Hex(0xE8EAED), "Surprise me", null, 32f);
            RioUi.Platz(gluck.rt, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(340f, 96f));
            gluck.rt.GetComponent<RioHandyKnopf>().Gedrueckt += () => Gehe(ZufallsSeite());
            s.suchKnoepfe.sizeDelta = new Vector2(660f, 96f);
            s.ersterKnopf = finden.rt.GetComponent<RioHandyKnopf>();

            s.kacheln = RioUi.Kind("Lesezeichen", s.mitte);

            // Schlagzeilen unten
            s.lauf = RioUi.Kind("Lauf", s.root);
            Leinwand(s.lauf);
            s.lauf.anchorMin = Vector2.zero;
            s.lauf.anchorMax = new Vector2(1f, 0f);
            s.lauf.pivot = new Vector2(0.5f, 0f);
            s.lauf.sizeDelta = new Vector2(0f, LaufH);
            RioUi.Strecken(RioUi.Bild("Grund", s.lauf, RioUi.Weiss, RioHandyFarben.Hex(0xF1F3F4)).rectTransform);
            s.laufMaske = RioUi.Kind("Maske", s.lauf);
            RioUi.Strecken(s.laufMaske);
            s.laufMaske.gameObject.AddComponent<RectMask2D>();
            s.laufText = RioUi.Text("Text", s.laufMaske, 26f, RioSchrift.Text, RioHandyFarben.Hex(0x3C4043), TextAlignmentOptions.MidlineLeft, false);
            var lr = s.laufText.rectTransform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = new Vector2(0f, 1f);
            lr.pivot = new Vector2(0f, 0.5f);
            _sb.Clear();
            _sb.Append("<b>New on RioWave:</b>   ");
            if (daten != null && daten.schlagzeilen != null)
                foreach (var z in daten.schlagzeilen) _sb.Append(z).Append("   •   ");
            s.laufText.text = _sb.ToString();
            lr.sizeDelta = new Vector2(s.laufText.GetPreferredValues(s.laufText.text).x + 20f, 0f);
            s.laufEffekt = new Effekt { art = Art.Lauf, rt = lr, t = s.laufText, feld = s.laufMaske, tempo = 110f };
            s.effekte.Add(s.laufEffekt);
        }

        const float TippTempo = 14f;

        /// <summary>Naechster Suchvorschlag; sofort: ganz zeigen (Antippen), sonst Buchstabe fuer Buchstabe.</summary>
        void VorschlagWeiter(Seite s, bool sofort)
        {
            if (sofort) s.vorschlag++;
            var v = daten != null ? daten.suchVorschlaege : null;
            string text = v != null && v.Length > 0 ? v[Mathf.Abs(s.vorschlag) % v.Length] : "";
            int strich = text.IndexOf('|');
            s.suche.text = strich >= 0 ? text.Substring(0, strich) : text;
            int n = s.suche.text.Length;
            s.suche.maxVisibleCharacters = sofort ? n : 0;
            s.tippZeit = Time.unscaledTime - (sofort ? n / TippTempo : 0f);
        }

        string VorschlagZiel(Seite s)
        {
            var v = daten != null ? daten.suchVorschlaege : null;
            if (v == null || v.Length == 0) return ZufallsSeite();
            string text = v[Mathf.Abs(s.vorschlag) % v.Length];
            int strich = text.IndexOf('|');
            return strich >= 0 ? text.Substring(strich + 1).Trim() : ZufallsSeite();
        }

        string ZufallsSeite()
        {
            if (daten == null || daten.seiten == null || daten.seiten.Length == 0) return StartAdresse;
            for (int n = 0; n < 8; n++)
            {
                var s = daten.seiten[Random.Range(0, daten.seiten.Length)];
                if (s != null && (_aktiv == null || _aktiv.theme != s)) return s.adresse;
            }
            return StartAdresse;
        }

        void KachelnPruefen(Seite s)
        {
            if (s.kachelnStand == _lesezeichenStand) return;
            s.kachelnStand = _lesezeichenStand;
            for (int i = s.kacheln.childCount - 1; i >= 0; i--) Destroy(s.kacheln.GetChild(i).gameObject);
            s.kacheln.DetachChildren();
            if (daten == null) return;
            int nr = 0, werbung = 0;
            foreach (var a in Lesezeichen())
            {
                var th = daten.Seite(a);
                if (th == null) continue;
                // RioWave: nach je zwei Lesezeichen eine Werbekachel
                if (!Privat && nr > 0 && nr % 2 == 0) WerbeKachel(s, werbung++);
                nr++;
                var halter = RioUi.Kind("Kachel_" + th.kurzName, s.kacheln);
                halter.sizeDelta = new Vector2(220f, 196f);
                Color bg = RioUi.A(th.kopf, 1f);
                var p = RioUi.Panel("Flaeche", halter, bg);
                RioUi.Platz(p.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(220f, 146f));
                var logo = RioUi.Text("Logo", p.rectTransform, 34f, RioSchrift.Titel, RioUi.Lesbar(th.logoFarbe, bg, 3f));
                RioUi.Strecken(logo.rectTransform, 12f);
                logo.text = th.logo;
                logo.enableAutoSizing = true;
                logo.fontSizeMin = 16f;
                logo.fontSizeMax = 36f;
                logo.textWrappingMode = TextWrappingModes.Normal;
                var name = RioUi.Text("Name", halter, 24f, RioSchrift.Text, Privat ? RioHandyFarben.Hex(0x3C4043) : Color.white, TextAlignmentOptions.Top);
                RioUi.Platz(name.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(220f, 40f));
                name.text = th.kurzName;
                var k = p.gameObject.AddComponent<RioHandyKnopf>();
                k.flaeche = p;
                string adresse = th.adresse;
                k.Gedrueckt += () => Gehe(adresse);
            }
        }

        void FehlerBauen(Seite s)
        {
            s.farben = HellFarben();
            StilSetzen(s.stil, RioNetSchrift.Billig, RioNetForm.Eckig, false, false, false, RioHandyFarben.Hex(0x9A9A9A));
            RioUi.Strecken(RioUi.Bild("Grund", s.root, RioUi.Weiss, Color.white).rectTransform);
            var zahl = RioUi.Text("404", s.root, 200f, RioSchrift.Titel, RioHandyFarben.Hex(0xBDBDBD));
            RioUi.Platz(zahl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(900f, 240f));
            zahl.text = "404";
            var text = RioUi.Text("Text", s.root, 34f, RioSchrift.Text, RioHandyFarben.Hex(0x202124));
            RioUi.Platz(text.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1000f, 120f));
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = "This page does not exist. Or not anymore. Or not yet.\nMaybe it got seized.";
            var k = RioVollbild.KnopfMitTreffer("Start", s.root, LadeBlau, "Back to start", null, 32f);
            RioUi.Platz(k.rt, new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(420f, 100f));
            s.ersterKnopf = k.rt.GetComponent<RioHandyKnopf>();
            s.ersterKnopf.Gedrueckt += () => Gehe(StartAdresse);
        }

        // ------------------------------------------------ Anordnen (quer / hoch)

        void Anordnen(Seite s)
        {
            if (Portal)
            {
                SubAnordnen(s);
                EigenPruefen(s, false);
                return;
            }
            var g = _flaeche.rect.size;
            bool quer = g.x > g.y * 1.15f;
            s.quer = quer ? 1 : 0;
            if (s.start)
            {
                StartAnordnen(s, g, quer);
                return;
            }
            if (s.fehler) return;
            if (s.theme.sauber)
            {
                SauberAnordnen(s, g);
                EigenPruefen(s, false);
                return;
            }

            float kh = quer ? KopfQuer : KopfHoch;
            Oben(s.kopf, kh).anchoredPosition = Vector2.zero;
            Oben(s.lauf, LaufH).anchoredPosition = new Vector2(0f, -kh);
            float oben = kh + LaufH + Rand;

            if (quer)
            {
                Spalten(s.links, Rand, Rand + Spalte, Rand, oben);
                Spalten(s.rechts, g.x - Rand - Spalte, g.x - Rand, Rand, oben);
                s.unten.gameObject.SetActive(false);
                s.links.gameObject.SetActive(true);
                s.rechts.gameObject.SetActive(true);
                for (int i = 0; i < s.banner.Count; i++)
                {
                    var eltern = i < 2 ? s.links : s.rechts;
                    var b = s.banner[i].rt;
                    b.SetParent(eltern, false);
                    b.gameObject.SetActive(true);
                    b.anchorMin = new Vector2(0f, (i % 2 == 0) ? 0.5f : 0f);
                    b.anchorMax = new Vector2(1f, (i % 2 == 0) ? 1f : 0.5f);
                    b.offsetMin = new Vector2(0f, (i % 2 == 0) ? Rand * 0.5f : 0f);
                    b.offsetMax = new Vector2(0f, (i % 2 == 0) ? 0f : -Rand * 0.5f);
                }
                Strecke(s.inhaltGrund, Rand * 2f + Spalte, Rand * 2f + Spalte, Rand, oben);
            }
            else
            {
                s.unten.anchorMin = Vector2.zero;
                s.unten.anchorMax = new Vector2(1f, 0f);
                s.unten.pivot = new Vector2(0.5f, 0f);
                s.unten.offsetMin = new Vector2(Rand, Rand);
                s.unten.offsetMax = new Vector2(-Rand, Rand + UntenH);
                s.unten.gameObject.SetActive(true);
                s.links.gameObject.SetActive(false);
                s.rechts.gameObject.SetActive(false);
                for (int i = 0; i < s.banner.Count; i++)
                {
                    var b = s.banner[i].rt;
                    b.SetParent(s.unten, false);
                    bool zeigen = i < 2;
                    b.gameObject.SetActive(zeigen);
                    b.anchorMin = new Vector2(i == 0 ? 0f : 0.5f, 0f);
                    b.anchorMax = new Vector2(i == 0 ? 0.5f : 1f, 1f);
                    b.offsetMin = new Vector2(i == 0 ? 0f : Rand * 0.5f, 0f);
                    b.offsetMax = new Vector2(i == 0 ? -Rand * 0.5f : 0f, 0f);
                }
                Strecke(s.inhaltGrund, Rand, Rand, Rand * 2f + UntenH, oben);
            }
            s.inhalt.anchorMin = s.inhaltGrund.anchorMin;
            s.inhalt.anchorMax = s.inhaltGrund.anchorMax;
            s.inhalt.pivot = s.inhaltGrund.pivot;
            s.inhalt.offsetMin = s.inhaltGrund.offsetMin;
            s.inhalt.offsetMax = s.inhaltGrund.offsetMax;

            KopfAnordnen(s, g.x, quer, kh);
            EigenPruefen(s, false);
        }

        /// <summary>Eigenen Inhalt neu bauen, wenn die Breite sich geaendert hat (oder immer).</summary>
        void EigenPruefen(Seite s, bool immer)
        {
            if (s.eigenFlaeche == null) return;
            if (immer && s.gebautBild == Time.frameCount) return;
            float b = s.eigenFlaeche.rect.width;
            if (!immer && Mathf.Abs(b - s.eigenBreite) < 1f) return;
            s.eigenBreite = b;
            InhaltBauen(s);
        }

        static void Spalten(RectTransform rt, float x0, float x1, float unten, float oben)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(x0, unten);
            rt.offsetMax = new Vector2(x1, -oben);
        }

        static void Strecke(RectTransform rt, float links, float rechts, float unten, float oben)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(links, unten);
            rt.offsetMax = new Vector2(-rechts, -oben);
        }

        /// <summary>
        /// Gekipptes Logo: dreht um die Textmitte (nicht die linke Kante) und wird so klein,
        /// dass das fallende Ende nicht in den Slogan haengt. platz = Abstand Logomitte bis Slogan.
        /// </summary>
        static void LogoKippen(Seite s, float platz)
        {
            s.logo.fontSizeMax = 78f;
            float grad = Mathf.Abs(s.theme.schraeg);
            if (grad < 0.5f) return;
            var rt = s.mitte;
            float boxB = rt.sizeDelta.x;
            float k = Mathf.Max(0.01f, s.logo.GetPreferredValues(s.logo.text).x / 78f);   // Breite je Schriftpunkt
            float sin = Mathf.Sin(grad * Mathf.Deg2Rad);
            float fs = Mathf.Min(78f, boxB / k, platz / (k * sin * 0.5f + 0.5f));
            s.logo.fontSizeMax = Mathf.Max(s.logo.fontSizeMin, fs);
            var neu = new Vector2(Mathf.Clamp01(k * s.logo.fontSizeMax * 0.5f / boxB), 0.5f);
            rt.anchoredPosition += Vector2.Scale(neu - rt.pivot, rt.sizeDelta);
            rt.pivot = neu;
        }

        void KopfAnordnen(Seite s, float w, bool quer, float kh)
        {
            var logo = s.mitte;
            var sl = s.slogan.rectTransform;
            if (quer)
            {
                RioUi.Platz(logo, new Vector2(0f, 0.5f), new Vector2(34f, 22f), new Vector2(w * 0.4f, 92f));
                RioUi.Platz(sl, new Vector2(0f, 0.5f), new Vector2(40f, -50f), new Vector2(w * 0.4f, 32f));
                RioUi.Platz(s.sterne, new Vector2(1f, 0.5f), new Vector2(-24f, 28f), new Vector2(410f, 40f));
                RioUi.Platz(s.zaehlerBlock, new Vector2(1f, 0.5f), new Vector2(-24f - 80f, -30f), new Vector2(330f, 44f));
                LogoKippen(s, 50f);
            }
            else
            {
                RioUi.Platz(logo, new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(w * 0.6f, 100f));
                RioUi.Platz(sl, new Vector2(0f, 1f), new Vector2(36f, -124f), new Vector2(w * 0.56f, 34f));
                RioUi.Platz(s.sterne, new Vector2(0f, 0f), new Vector2(36f, 18f), new Vector2(410f, 40f));
                RioUi.Platz(s.zaehlerBlock, new Vector2(1f, 0f), new Vector2(-24f, 16f), new Vector2(330f, 44f));
                LogoKippen(s, 46f);
            }

            // Mitte: Grinser und Sticker gleichmaessig verteilt
            int n = s.mittelTeile.Count;
            if (n == 0) return;
            float x0, x1, y, groesse;
            if (quer)
            {
                x0 = 34f + w * 0.4f + 10f;
                x1 = w - 24f - 410f - 10f;
                y = 0f;
                groesse = Mathf.Min(130f, kh - 16f);
            }
            else
            {
                x0 = w * 0.62f + 20f;
                x1 = w - 20f;
                y = 40f;
                groesse = 112f;
            }
            float schritt = (x1 - x0) / n;
            for (int i = 0; i < n; i++)
            {
                var t = s.mittelTeile[i];
                float gr = Mathf.Min(groesse, schritt - 8f);
                t.anchorMin = t.anchorMax = new Vector2(0f, 0.5f);
                t.pivot = new Vector2(0.5f, 0.5f);
                t.anchoredPosition = new Vector2(x0 + schritt * (i + 0.5f), y);
                float k = Mathf.Max(0.4f, gr / 140f);
                if (t.name == "Grinser")
                {
                    t.sizeDelta = new Vector2(140f, 140f);
                    t.localScale = new Vector3(k, k, 1f);
                }
                else t.sizeDelta = new Vector2(gr, gr);
            }
        }

        void StartAnordnen(Seite s, Vector2 g, bool quer)
        {
            if (!Privat)
            {
                WelleAnordnen(s, g, quer);
                return;
            }
            float oben = quer ? 30f : 110f;
            RioUi.Platz(s.logo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -oben), new Vector2(900f, 170f));
            RioUi.Platz(s.slogan.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -oben - 168f), new Vector2(1000f, 40f));
            float boxB = Mathf.Min(960f, g.x - 80f);
            RioUi.Platz(s.suchBox, new Vector2(0.5f, 1f), new Vector2(0f, -oben - 226f), new Vector2(boxB, 92f));
            RioUi.Platz(s.suchKnoepfe, new Vector2(0.5f, 1f), new Vector2(0f, -oben - 336f), new Vector2(660f, 96f));

            // Kacheln: so viele je Reihe wie passen, mittig
            float kOben = oben + 460f;
            float kb = 220f, kh = 196f, abstand = 26f;
            int n = s.kacheln.childCount;
            int proReihe = Mathf.Max(1, Mathf.FloorToInt((g.x - 60f + abstand) / (kb + abstand)));
            proReihe = Mathf.Min(proReihe, Mathf.Max(1, n));
            int reihen = Mathf.CeilToInt(n / (float)proReihe);
            float frei = g.y - LaufH - kOben - 20f;
            float k = reihen > 0 ? Mathf.Clamp(frei / (reihen * (kh + abstand)), 0.55f, 1f) : 1f;
            RioUi.Platz(s.kacheln, new Vector2(0.5f, 1f), new Vector2(0f, -kOben), new Vector2((kb + abstand) * proReihe, reihen * (kh + abstand)));
            s.kacheln.localScale = new Vector3(k, k, 1f);
            for (int i = 0; i < n; i++)
            {
                var t = (RectTransform)s.kacheln.GetChild(i);
                int reihe = i / proReihe, spalte = i % proReihe;
                int inReihe = Mathf.Min(proReihe, n - reihe * proReihe);
                float x = (spalte - (inReihe - 1) * 0.5f) * (kb + abstand);
                t.anchorMin = t.anchorMax = new Vector2(0.5f, 1f);
                t.pivot = new Vector2(0.5f, 1f);
                t.anchoredPosition = new Vector2(x, -reihe * (kh + abstand));
            }
        }

        // ------------------------------------------------ Bewegung (nur die sichtbare Seite)

        void SeiteJedesbild(Seite s, float t)
        {
            if (s.zaehler != null && t >= s.zaehlerZeit)
            {
                s.besucher += Random.Range(1, 4);
                ZaehlerText(s);
                s.zaehlerZeit = t + Random.Range(2.5f, 7f);
            }
            if (s.countdown != null && t >= s.countdownZeit)
            {
                s.countdownZeit = t + 1f;
                s.countdownRest--;
                // Laeuft nie ab: kurz vor null wieder volle zehn Minuten
                if (s.countdownRest <= 3) s.countdownRest = 9 * 60 + 59;
                s.countdown.text = "ONLY " + (s.countdownRest / 3600).ToString("00") + ":" + (s.countdownRest / 60 % 60).ToString("00") + ":"
                                   + (s.countdownRest % 60).ToString("00") + "!";
            }
            if (s.suche != null)
            {
                // Tippt sich selbst, bleibt 3 s stehen, dann der naechste Vorschlag
                int len = s.suche.text.Length;
                int zeichen = Mathf.FloorToInt((t - s.tippZeit) * TippTempo);
                if (zeichen > len + TippTempo * 3f)
                {
                    s.vorschlag++;
                    VorschlagWeiter(s, false);
                }
                else if (Mathf.Min(zeichen, len) != s.suche.maxVisibleCharacters) s.suche.maxVisibleCharacters = Mathf.Min(zeichen, len);
            }
        }

        void EffekteLaufen(Seite s, float t, float dt)
        {
            for (int i = 0; i < s.effekte.Count; i++)
            {
                var e = s.effekte[i];
                switch (e.art)
                {
                    case Art.Lauf:
                    {
                        var p = e.rt.anchoredPosition;
                        p.x -= e.tempo * dt;
                        float breite = e.rt.sizeDelta.x;
                        if (p.x < -breite)
                        {
                            p.x = e.feld.rect.width;
                            if (s.ticker && e == s.laufEffekt) LaufTextSetzen(s);
                        }
                        e.rt.anchoredPosition = p;
                        break;
                    }
                    case Art.Blinken:
                        e.g.color = Mathf.Repeat(t * e.tempo + e.phase, 1f) < 0.55f ? e.c1 : e.c2;
                        break;
                    case Art.Pulsieren:
                    {
                        float k = 1f + e.staerke * Mathf.Sin((t * e.tempo + e.phase) * Mathf.PI * 2f);
                        e.rt.localScale = new Vector3(k, k, 1f);
                        break;
                    }
                    case Art.Wackeln:
                        e.rt.localEulerAngles = new Vector3(0f, 0f, e.winkel + e.staerke * Mathf.Sin((t * e.tempo + e.phase) * Mathf.PI * 2f));
                        break;
                    case Art.Drehen:
                        e.rt.localEulerAngles = new Vector3(0f, 0f, -t * e.tempo);
                        break;
                    case Art.Flackern:
                    {
                        float n1 = Mathf.PerlinNoise(t * e.tempo, e.phase);
                        float n2 = Mathf.PerlinNoise(e.phase, t * e.tempo * 1.3f);
                        e.rt.localScale = new Vector3(0.9f + 0.2f * n2, 1f - e.staerke + 2f * e.staerke * n1, 1f);
                        e.g.color = Color.Lerp(e.c1, e.c2, n2);
                        break;
                    }
                    case Art.Funkeln:
                    {
                        float k = Mathf.Repeat(t * e.tempo + e.phase, 1f);
                        if (k < e.letzt) e.rt.anchorMin = e.rt.anchorMax = new Vector2(Random.value, Random.Range(0.1f, 0.9f));
                        e.letzt = k;
                        float sk = Mathf.Sin(k * Mathf.PI);
                        sk *= sk;
                        e.rt.localScale = new Vector3(sk, sk, 1f);
                        e.rt.localEulerAngles = new Vector3(0f, 0f, k * 90f);
                        break;
                    }
                    case Art.Steigen:
                    {
                        float k = Mathf.Repeat(t * e.tempo + e.phase, 1f);
                        float h = e.feld.rect.height;
                        e.rt.anchoredPosition = new Vector2(Mathf.Sin(k * 9f + e.phase * 6f) * e.staerke, -20f + k * (h + 40f));
                        var c = e.c1;
                        c.a = e.c1.a * Mathf.Sin(k * Mathf.PI);
                        e.g.color = c;
                        break;
                    }
                    case Art.Matrix:
                    {
                        var p = e.rt.anchoredPosition;
                        p.y -= e.tempo * dt;
                        if (p.y < -(e.feld.rect.height + e.rt.sizeDelta.y)) p.y = Random.Range(0f, 200f);
                        e.rt.anchoredPosition = p;
                        if (t >= e.naechste)
                        {
                            e.t.text = MatrixText(18);
                            e.naechste = t + Random.Range(0.5f, 1.2f);
                        }
                        break;
                    }
                    case Art.Neon:
                    {
                        // Kaputte Leuchtschrift: meist an, manchmal kurz aus
                        float n = Mathf.PerlinNoise(t * 3f, e.phase);
                        bool aus = n < 0.28f && Mathf.Repeat(t * 23f, 1f) < 0.5f;
                        e.g.color = aus ? e.c2 : e.c1;
                        break;
                    }
                }
            }
        }

        // ------------------------------------------------ Pop-ups

        void PopupBauen()
        {
            _popup = RioUi.Kind("Popup", _flaeche);
            RioUi.Strecken(_popup);
            Leinwand(_popup);
            StilSetzen(_popup.gameObject.AddComponent<RioUiStil>(), RioNetSchrift.Billig, RioNetForm.Eckig, false, false, false, RioHandyFarben.Hex(0x1E1E1E));
            RioUi.Strecken(RioUi.Bild("Dunkel", _popup, RioUi.Weiss, new Color(0f, 0f, 0f, 0.38f)).rectTransform);

            _popFenster = RioUi.Kind("Fenster", _popup);
            _popGrund = RioUi.Bild("Grund", _popFenster, RioUi.Weiss, Color.yellow);
            RioUi.Strecken(_popGrund.rectTransform);
            _popVerlauf = RioUi.Bild("Verlauf", _popFenster, RioUi.Verlauf, Color.red);
            RioUi.Strecken(_popVerlauf.rectTransform);
            var rand = RioUi.Bild("Rand", _popFenster, RioNetGrafik.Sprite(RioNetGrafik.Form.EckigRand), RioHandyFarben.Hex(0x1E1E1E));
            rand.type = Image.Type.Sliced;
            rand.pixelsPerUnitMultiplier = 1.4f;
            RioUi.Strecken(rand.rectTransform);

            _popKopfBild = RioUi.Bild("Kopf", _popFenster, RioUi.Weiss, LadeBlau);
            _popKopf = Oben(_popKopfBild.rectTransform, 58f);
            _popKopf.offsetMin = new Vector2(4f, _popKopf.offsetMin.y);
            _popKopf.offsetMax = new Vector2(-4f, -4f);
            _popTitel = RioUi.Text("Titel", _popKopf, 28f, RioSchrift.Titel, Color.white, TextAlignmentOptions.MidlineLeft, false);
            RioUi.Strecken(_popTitel.rectTransform);
            _popTitel.rectTransform.offsetMin = new Vector2(16f, 0f);
            _popTitel.rectTransform.offsetMax = new Vector2(-64f, 0f);
            _popTitel.fontStyle |= FontStyles.Bold;
            _popTitel.overflowMode = Portal ? TextOverflowModes.Truncate : TextOverflowModes.Ellipsis;
            // Absichtlich winzig - getroffen wird es trotzdem (RioUi.Trifft: Mindestflaeche)
            _popX = RioVollbild.KnopfMitTreffer("X", _popKopf, RioHandyFarben.Hex(0xD4D0C8), null,
                                                RioNetGrafik.Sprite(RioNetGrafik.Form.Kreuz), 20f, 18f);
            RioUi.Platz(_popX.rt, new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(56f, 50f));
            _popX.rt.GetComponent<RioHandyKnopf>().Gedrueckt += PopupX;

            _popText = RioUi.Text("Text", _popFenster, 34f, RioSchrift.Text, Color.black, TextAlignmentOptions.Center, false);
            _popText.rectTransform.anchorMin = new Vector2(0f, 0.36f);
            _popText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _popText.rectTransform.offsetMin = new Vector2(30f, 0f);
            _popText.rectTransform.offsetMax = new Vector2(-30f, -70f);
            _popText.textWrappingMode = TextWrappingModes.Normal;
            _popText.enableAutoSizing = true;
            _popText.fontSizeMin = 20f;
            _popText.fontSizeMax = 38f;

            _popKnopf = RioVollbild.KnopfMitTreffer("Los", _popFenster, RioHandyFarben.Hex(0x16A31A), "NOW", null, 38f);
            RioUi.Platz(_popKnopf.rt, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(460f, 112f));
            _popKnopf.rt.GetComponent<RioHandyKnopf>().Gedrueckt += PopupKlick;

            // Download-Balken (Trick Download: bleibt bei 72 % haengen)
            _popBalken = RioUi.Kind("Balken", _popFenster);
            RioUi.Platz(_popBalken, new Vector2(0.5f, 0f), new Vector2(0f, 168f), new Vector2(560f, 40f));
            RioUi.Strecken(RioUi.Bild("Grund", _popBalken, RioUi.Weiss, RioHandyFarben.Hex(0x1E1E1E)).rectTransform);
            _popBalkenFuell = RioUi.Bild("Fuell", _popBalken, RioUi.Weiss, RioHandyFarben.Hex(0x16C21A));
            RioUi.Strecken(_popBalkenFuell.rectTransform, 4f);
            _popProzent = RioUi.Text("Prozent", _popBalken, 26f, RioSchrift.Zahl, Color.white, TextAlignmentOptions.Center, false);
            RioUi.Strecken(_popProzent.rectTransform);
            _popBalken.gameObject.SetActive(false);
            _popup.gameObject.SetActive(false);
        }

        void PopupPlanen()
        {
            var a = _aktiv != null && _aktiv.theme != null ? _aktiv.theme.popupAbstand : new Vector2(10f, 15f);
            _popupNaechste = Time.unscaledTime + Random.Range(Mathf.Max(8f, a.x), Mathf.Max(8f, a.y));
        }

        void PopupJedesbild(float t, float dt)
        {
            if (_popupOffen)
            {
                _popZeit += dt;
                float k = _popZeit < 0.18f ? Mathf.Lerp(0.6f, 1.06f, _popZeit / 0.18f) : Mathf.Lerp(1.06f, 1f, Mathf.Clamp01((_popZeit - 0.18f) / 0.1f));
                _popFenster.localScale = new Vector3(k, k, 1f);
                float w = _popWackeln && Mathf.Repeat(_popZeit, 3f) < 0.6f ? Mathf.Sin(_popZeit * 60f) * 2.5f : 0f;
                _popFenster.localEulerAngles = new Vector3(0f, 0f, w);
                float puls = 1f + 0.05f * Mathf.Sin(_popZeit * 7f);
                _popKnopf.text.rectTransform.localScale = new Vector3(puls, puls, 1f);
                if (_popBalken.gameObject.activeSelf)
                {
                    // Steigt schnell auf 72 % und bleibt dort - fuer immer
                    float pr = Mathf.Min(72f, 72f * (1f - Mathf.Pow(1f - Mathf.Clamp01(_popZeit / 1.6f), 3f)));
                    var fr = _popBalkenFuell.rectTransform;
                    fr.anchorMax = new Vector2(pr / 100f, 1f);
                    _popProzent.text = Mathf.FloorToInt(pr) + "%";
                }
                BebenJedesbild(dt);
                return;
            }
            BebenJedesbild(dt);
            if (Privat) return;
            if (daten == null || daten.popups == null || daten.popups.Length == 0 || _aktiv == null || _aktiv.fehler) return;
            if (t < _popupNaechste) return;
            if (_laedt || Host.FrageOffen || Beschaeftigt || RioVollbild.Da == null || !RioVollbild.IstOffen)
            {
                _popupNaechste = t + 2f;
                return;
            }
            float chance = _aktiv.theme != null ? _aktiv.theme.popupChance : 0.45f;
            if (Random.value < chance) PopupZeigen(daten.popups[Random.Range(0, daten.popups.Length)]);
            else PopupPlanen();
        }

        void PopupZeigen(RioNetDaten.Popup p) => PopupZeigen(p, false);

        void PopupZeigen(RioNetDaten.Popup p, bool kette)
        {
            if (p == null || Privat || Host.FrageOffen || _popupOffen || (!kette && Beschaeftigt)) return;
            _popDaten = p;
            _popKette = kette;
            _xFlucht = p.trick == RioNetTrick.XFlieht ? Random.Range(1, 3) : 0;
            _popBalken.gameObject.SetActive(p.trick == RioNetTrick.Download);
            if (p.trick == RioNetTrick.Beben) _beben = 0.7f;
            _popGrund.color = p.farbe2;
            _popVerlauf.color = p.farbe;
            _popKopfBild.color = p.kopf;
            _popTitel.color = RioUi.Kontrast(p.kopf);
            _popTitel.text = p.titel;
            _popText.text = p.text;
            _popText.color = RioUi.Lesbar(p.textFarbe, Color.Lerp(p.farbe, p.farbe2, 0.5f));
            _popKnopf.text.text = p.knopf;
            _popWackeln = p.wackeln;
            _popupOffen = true;
            _popZeit = 0f;
            _popup.gameObject.SetActive(true);
            _popup.SetAsLastSibling();
            PopupAnordnen();
            RioUi.Platz(_popX.rt, new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(56f, 50f));
            Host.Klick(0.9f);
            RioHaptik.Kurz(20);
            Host.FokusPruefen();
        }

        void PopupAnordnen()
        {
            var g = _flaeche.rect.size;
            bool quer = g.x > g.y * 1.15f;
            var gr = quer ? new Vector2(740f, 460f) : new Vector2(900f, 600f);
            gr.x = Mathf.Min(gr.x, g.x - 40f);
            gr.y = Mathf.Min(gr.y, g.y - 80f);
            float fx = Mathf.Max(0f, (g.x - gr.x) * 0.5f - 30f), fy = Mathf.Max(0f, (g.y - gr.y) * 0.5f - 60f);
            RioUi.Platz(_popFenster, new Vector2(0.5f, 0.5f), new Vector2(Random.Range(-fx, fx) * 0.6f, Random.Range(-fy, fy) * 0.5f), gr);
        }

        /// <summary>
        /// X im Pop-up: manchmal springt es weg (hoechstens zweimal), manchmal kommt ein
        /// zweites Pop-up oder die Seite laedt neu. Zurueck schliesst immer sofort.
        /// </summary>
        void PopupX()
        {
            if (!_popupOffen) return;
            if (_xFlucht > 0)
            {
                _xFlucht--;
                var ecken = new[] { new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.78f, 0.5f), new Vector2(0.25f, 0.5f) };
                var e = ecken[Random.Range(0, ecken.Length)];
                RioUi.Platz(_popX.rt, e, new Vector2(e.x < 0.01f ? 6f : 0f, 0f), new Vector2(56f, 50f));
                Host.Klick(0.5f);
                return;
            }
            var p = _popDaten;
            PopupZu(true);
            if (p == null) return;
            if (p.trick == RioNetTrick.ZweitesPopup && !_popKette && daten != null && daten.popups.Length > 1)
            {
                RioNetDaten.Popup zweites;
                do zweites = daten.popups[Random.Range(0, daten.popups.Length)];
                while (zweites == p);
                PopupZeigen(zweites, true);
                return;
            }
            if (p.trick == RioNetTrick.NeuLaden && !_laedt) NeuLaden();
        }

        // Virus-Pop-up: der Bildschirm bebt kurz (nur die Seitenflaeche, nichts sonst)
        void BebenJedesbild(float dt)
        {
            if (_beben <= 0f) return;
            _beben -= dt;
            float st = _beben > 0f ? 14f * _beben : 0f;
            _flaeche.anchoredPosition = new Vector2(Random.Range(-st, st), -ChromeHoehe * 0.5f + Random.Range(-st, st) * 0.6f);
            if (_beben <= 0f) _flaeche.anchoredPosition = new Vector2(0f, -ChromeHoehe * 0.5f);
        }

        void PopupKlick()
        {
            var p = _popDaten;
            PopupZu(true);
            if (p == null) return;
            if (p.ziel != null) Gehe(p.ziel.adresse);
            else Host.Meldung("Nothing happened. As always.", true);
        }

        void PopupZu(bool planen)
        {
            if (_popup == null) return;
            bool war = _popupOffen;
            _popupOffen = false;
            _popup.gameObject.SetActive(false);
            if (_beben > 0f)
            {
                _beben = 0f;
                _flaeche.anchoredPosition = new Vector2(0f, -ChromeHoehe * 0.5f);
            }
            if (planen) PopupPlanen();
            if (war && Host != null) Host.FokusPruefen();
        }
    }
}
