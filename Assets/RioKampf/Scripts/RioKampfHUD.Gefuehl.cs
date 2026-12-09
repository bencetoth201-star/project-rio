using UnityEngine;
using UnityEngine.UI;

namespace Rio.Kampf
{
    /// <summary>
    /// Der Teil des HUD fuer Haltungen und Spielgefuehl:
    ///
    /// * Haltungs-Icon oben links: eine kleine Figur aus Flaechen, die
    ///   zwischen Stehen, Hocken und Liegen weich umgeht, darunter das Wort.
    /// * Hitze oben rechts, unter der Munition, wenn deren Tafel an ist
    ///   (nur Waffen mit Hitze, also das MG): Sandbeige kalt, Erdbraun
    ///   heiss, blinkt beim Ueberhitzen.
    /// * Im Zielfernrohr unten Mitte: Atem-Balken und Zoomstufe.
    /// * Meldungen in der Bildmitte unten: kein Platz zum Aufstehen,
    ///   ueberhitzt, Kugel-Kamera an/aus.
    /// * Touch-Knoepfe Haltung (tippen hocken, halten hinlegen), Atem
    ///   (halten), Zoom und Schulter.
    ///
    /// Texte nur aus festen Zeichenketten; neu gesetzt wird nur, was sich
    /// aendert.
    /// </summary>
    public partial class RioKampfHUD
    {
        const string TextStehen = "STEHEN", TextHocken = "HOCKEN", TextLiegen = "LIEGEN";
        const string TextKeinPlatz = "Kein Platz zum Aufstehen";
        const string TextUeberhitzt = "Überhitzt!";
        const string TextKeineMunition = "Keine Munition";
        const string TextKugelAn = "Kugel-Kamera an (K)", TextKugelAus = "Kugel-Kamera aus (K)";
        static readonly Color Heiss = Hex(0xB03A22);

        /// <summary>Lage, Groesse, Drehung eines Teils des Haltungs-Icons.</summary>
        struct Teil
        {
            public Vector2 lage, groesse;
            public float dreh;
            public Teil(float x, float y, float b, float h, float d)
            {
                lage = new Vector2(x, y);
                groesse = new Vector2(b, h);
                dreh = d;
            }
        }

        // Seitenansicht, Blick nach rechts: Kopf, Rumpf, Oberschenkel, Unterschenkel
        static readonly Teil[][] Posen =
        {
            new[] { new Teil(0f, 40f, 18f, 18f, 0f), new Teil(0f, 9f, 14f, 34f, 0f),
                    new Teil(0f, -18f, 11f, 20f, 0f), new Teil(0f, -38f, 10f, 20f, 0f) },
            new[] { new Teil(11f, 20f, 18f, 18f, 0f), new Teil(3f, -5f, 14f, 30f, -16f),
                    new Teil(9f, -21f, 11f, 22f, -88f), new Teil(18f, -34f, 10f, 22f, -10f) },
            new[] { new Teil(40f, -34f, 18f, 18f, 0f), new Teil(11f, -38f, 14f, 30f, -90f),
                    new Teil(-14f, -38f, 11f, 20f, -90f), new Teil(-34f, -38f, 10f, 20f, -90f) },
        };

        RectTransform _haltung;
        readonly RectTransform[] _haltungTeile = new RectTransform[4];
        readonly Teil[] _haltungVon = new Teil[4];
        Text _haltungText;
        int _haltungZiel = -1;
        float _haltungBlend = 1f;

        RectTransform _hitze, _hitzeFuellung;
        Image _hitzeBild;

        RectTransform _atem, _atemFuellung;
        Image _atemBild;
        Text _zoomText;
        float _zoomGezeigt = -1f;

        Text _meldung;
        float _meldungAb = -99f;
        float _keinPlatzGemerkt = -99f, _kugelGemerkt = -99f;
        bool _ueberhitztGemerkt, _leerGemerkt;

        Knopf _kHaltung, _kAtem, _kZoom, _kSchulter, _kModus;

        // ------------------------------------------------ Aufbau

        void GefuehlBauen()
        {
            var tafel = Dunkelgruen;
            tafel.a = 0.8f;

            // Haltung oben links, rechts neben der Karte
            _haltung = Flaeche("Haltung", _sicher, null, tafel);
            _haltung.anchorMin = _haltung.anchorMax = new Vector2(0f, 1f);
            _haltung.pivot = new Vector2(0f, 1f);
            _haltung.sizeDelta = new Vector2(124f, 146f);
            _haltung.anchoredPosition = new Vector2(36f + KarteGroesse + 16f, -32f);
            var leiste = Flaeche("Leiste", _haltung, null, Waldgruen);
            leiste.anchorMin = new Vector2(0f, 0f);
            leiste.anchorMax = new Vector2(0f, 1f);
            leiste.pivot = new Vector2(0f, 0.5f);
            leiste.sizeDelta = new Vector2(6f, 0f);
            var buehne = Flaeche("Figur", _haltung, null, Color.clear);
            buehne.anchorMin = buehne.anchorMax = new Vector2(0.5f, 1f);
            buehne.sizeDelta = Vector2.zero;
            buehne.anchoredPosition = new Vector2(3f, -62f);
            for (int i = 0; i < 4; i++)
            {
                var bild = i == 0 && _mittel != null ? _mittel.kreis : null;
                _haltungTeile[i] = Flaeche(i == 0 ? "Kopf" : "Teil", buehne, bild, Sand);
            }
            _haltungText = Schrift("Wort", _haltung, 19, FontStyle.Bold, TextAnchor.LowerCenter, Sand);
            Platz(_haltungText, new Vector2(0.5f, 0f), new Vector2(3f, 8f), new Vector2(120f, 24f), new Vector2(0.5f, 0f));
            HaltungSetzen(0, true);
            _haltung.gameObject.SetActive(false);

            // Hitze oben rechts; eigene Tafel, damit sie auch ohne die
            // Munitions-Tafel steht (Lage in HitzeAnordnen)
            _hitze = Flaeche("Hitze", _sicher, null, tafel);
            _hitze.anchorMin = _hitze.anchorMax = new Vector2(1f, 1f);
            _hitze.pivot = new Vector2(1f, 1f);
            _hitze.sizeDelta = new Vector2(330f, 30f);
            var hitzeWort = Schrift("Wort", _hitze, 16, FontStyle.Bold, TextAnchor.MiddleLeft, Sand);
            hitzeWort.text = "HITZE";
            Platz(hitzeWort, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(70f, 24f), new Vector2(0f, 0.5f));
            var rinne = Flaeche("Rinne", _hitze, null, new Color(0f, 0f, 0f, 0.35f));
            rinne.anchorMin = new Vector2(0f, 0.5f);
            rinne.anchorMax = new Vector2(1f, 0.5f);
            rinne.offsetMin = new Vector2(84f, -5f);
            rinne.offsetMax = new Vector2(-14f, 5f);
            _hitzeFuellung = Flaeche("Fuellung", rinne, null, Sand);
            _hitzeFuellung.anchorMin = Vector2.zero;
            _hitzeFuellung.anchorMax = new Vector2(0f, 1f);
            _hitzeFuellung.offsetMin = _hitzeFuellung.offsetMax = Vector2.zero;
            _hitzeBild = _hitzeFuellung.GetComponent<Image>();
            _hitze.gameObject.SetActive(false);

            // Atem und Zoom im Fernrohr, unten Mitte
            _atem = Flaeche("Atem", _sicher, null, tafel);
            _atem.anchorMin = _atem.anchorMax = new Vector2(0.5f, 0f);
            _atem.pivot = new Vector2(0.5f, 0f);
            _atem.sizeDelta = new Vector2(360f, 40f);
            _atem.anchoredPosition = new Vector2(0f, 70f);
            var atemWort = Schrift("Wort", _atem, 16, FontStyle.Bold, TextAnchor.MiddleLeft, Sand);
            atemWort.text = "ATEM";
            Platz(atemWort, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(60f, 24f), new Vector2(0f, 0.5f));
            var atemRinne = Flaeche("Rinne", _atem, null, new Color(0f, 0f, 0f, 0.35f));
            atemRinne.anchorMin = new Vector2(0f, 0.5f);
            atemRinne.anchorMax = new Vector2(1f, 0.5f);
            atemRinne.offsetMin = new Vector2(70f, -5f);
            atemRinne.offsetMax = new Vector2(-86f, 5f);
            _atemFuellung = Flaeche("Fuellung", atemRinne, null, Sand);
            _atemFuellung.anchorMin = Vector2.zero;
            _atemFuellung.anchorMax = Vector2.one;
            _atemFuellung.offsetMin = _atemFuellung.offsetMax = Vector2.zero;
            _atemBild = _atemFuellung.GetComponent<Image>();
            _zoomText = Schrift("Zoom", _atem, 20, FontStyle.Bold, TextAnchor.MiddleRight, Sand);
            Platz(_zoomText, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(70f, 26f), new Vector2(1f, 0.5f));
            _atem.gameObject.SetActive(false);

            // Meldung
            _meldung = Schrift("Meldung", _sicher, 30, FontStyle.Bold, TextAnchor.MiddleCenter, Sand);
            Platz(_meldung, new Vector2(0.5f, 0.3f), Vector2.zero, new Vector2(900f, 40f), new Vector2(0.5f, 0.5f));
            var schatten = _meldung.gameObject.AddComponent<Shadow>();
            schatten.effectColor = new Color(0.07f, 0.13f, 0.1f, 0.9f);
            schatten.effectDistance = new Vector2(2f, -2f);
            _meldung.enabled = false;

            // Touch-Knoepfe neben Feuer, Zielen, Nachladen
            _kHaltung = KnopfBauen("Haltung", "HALTUNG", new Vector2(-330f, 340f), 112f, 17);
            _kSchulter = KnopfBauen("Schulter", "SCHULTER", new Vector2(-560f, 265f), 92f, 14);
            _kAtem = KnopfBauen("Atem", "ATEM", new Vector2(-575f, 120f), 112f, 20);
            _kZoom = KnopfBauen("Zoom", "ZOOM", new Vector2(-470f, 410f), 92f, 18);
            _kModus = KnopfBauen("Modus", "AUTO", new Vector2(-310f, 470f), 92f, 16);
        }

        // ------------------------------------------------ jedes Bild

        void Gefuehl(IRioKampfStatus st, bool rad)
        {
            bool kugel = RioKugelKamera.Aktiv;
            if (st == null)
            {
                Zeigen(_haltung, false);
                Zeigen(_hitze, false);
                Zeigen(_atem, false);
                _meldung.enabled = false;
                return;
            }

            // Haltung (nur die Anzeige; RioFigurHaltung arbeitet unabhaengig davon)
            bool haltung = zeigeHaltung && !rad && !kugel;
            Zeigen(_haltung, haltung);
            if (haltung)
            {
                int ziel = (int)st.Haltung;
                if (ziel != _haltungZiel) HaltungSetzen(ziel, false);
                if (_haltungBlend < 1f)
                {
                    _haltungBlend = Mathf.MoveTowards(_haltungBlend, 1f, Time.unscaledDeltaTime / 0.25f);
                    HaltungZeichnen(Mathf.SmoothStep(0f, 1f, _haltungBlend));
                }
            }

            // Hitze
            bool hitze = st.HatHitze && st.Waffe != null && !rad && !kugel;
            Zeigen(_hitze, hitze);
            if (hitze)
            {
                float h = Mathf.Clamp01(st.Hitze);
                _hitzeFuellung.anchorMax = new Vector2(h, 1f);
                Color c = h < 0.6f ? Color.Lerp(Sand, Erdbraun, h / 0.6f) : Color.Lerp(Erdbraun, Heiss, (h - 0.6f) / 0.4f);
                if (st.Ueberhitzt) c.a = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 10f));
                _hitzeBild.color = c;
            }

            // Atem und Zoom
            bool atem = st.HatAtem && st.ImFernrohr && !rad && !kugel;
            Zeigen(_atem, atem);
            if (atem)
            {
                _atemFuellung.anchorMax = new Vector2(Mathf.Clamp01(st.Atem), 1f);
                _atemBild.color = st.AtemAn ? SandHell : (st.Atem < 0.25f ? Erdbraun : Sand);
                float faktor = Rio.Player.ThirdPersonCamera.ZielFovFaktor;
                if (!Mathf.Approximately(faktor, _zoomGezeigt))
                {
                    _zoomGezeigt = faktor;
                    // Nur beim Umschalten eine neue Zeichenkette
                    _zoomText.text = (1f / Mathf.Max(0.01f, faktor)).ToString("0.#") + "×";
                }
            }

            Meldungen(st);
        }

        void HaltungSetzen(int ziel, bool sofort)
        {
            ziel = Mathf.Clamp(ziel, 0, 2);
            // Von der gerade gezeigten Lage aus weiter, auch mitten im Wechsel
            for (int i = 0; i < 4; i++)
            {
                var rt = _haltungTeile[i];
                _haltungVon[i] = new Teil(rt.anchoredPosition.x, rt.anchoredPosition.y,
                                          rt.sizeDelta.x, rt.sizeDelta.y, rt.localEulerAngles.z > 180f
                                              ? rt.localEulerAngles.z - 360f : rt.localEulerAngles.z);
            }
            _haltungZiel = ziel;
            _haltungBlend = sofort ? 1f : 0f;
            _haltungText.text = ziel == 0 ? TextStehen : ziel == 1 ? TextHocken : TextLiegen;
            HaltungZeichnen(sofort ? 1f : 0f);
        }

        void HaltungZeichnen(float t)
        {
            var nach = Posen[Mathf.Clamp(_haltungZiel, 0, 2)];
            for (int i = 0; i < 4; i++)
            {
                var a = _haltungVon[i];
                var b = nach[i];
                var rt = _haltungTeile[i];
                rt.anchoredPosition = Vector2.Lerp(a.lage, b.lage, t);
                rt.sizeDelta = Vector2.Lerp(a.groesse, b.groesse, t);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(a.dreh, b.dreh, t));
            }
        }

        void Meldungen(IRioKampfStatus st)
        {
            if (st.KeinPlatzSeit > _keinPlatzGemerkt + 0.01f)
            {
                _keinPlatzGemerkt = st.KeinPlatzSeit;
                Melden(TextKeinPlatz);
            }
            if (st.Ueberhitzt && !_ueberhitztGemerkt) Melden(TextUeberhitzt);
            _ueberhitztGemerkt = st.Ueberhitzt;
            // Ohne Munitions-Tafel sagt die Mitte einmal, wenn alles leer ist
            var w = st.Waffe;
            bool leer = !zeigeMunition && w != null && w.HatMunition && !st.Nahkampf
                        && st.Magazin == 0 && st.Reserve == 0;
            if (leer && !_leerGemerkt) Melden(TextKeineMunition);
            _leerGemerkt = leer;
            if (RioKugelKamera.GeschaltetUm > _kugelGemerkt + 0.01f)
            {
                _kugelGemerkt = RioKugelKamera.GeschaltetUm;
                Melden(RioKugelKamera.Eingeschaltet ? TextKugelAn : TextKugelAus);
            }
            if (RioZielhilfe.GeschaltetUm > _zielhilfeGemerkt + 0.01f)
            {
                _zielhilfeGemerkt = RioZielhilfe.GeschaltetUm;
                Melden(TextZielhilfe[(int)RioZielhilfe.Stufe]);
            }

            float alter = Time.unscaledTime - _meldungAb;
            bool an = alter < 1.6f;
            if (_meldung.enabled != an) _meldung.enabled = an;
            if (!an) return;
            var c = Sand;
            c.a = alter < 1.1f ? 1f : 1f - (alter - 1.1f) / 0.5f;
            _meldung.color = c;
        }

        /// <summary>Hitze unter die Munitions-Tafel, ohne Tafel an deren Platz.</summary>
        void HitzeAnordnen(bool touch)
        {
            float x = touch ? -230f : -36f;
            float y = zeigeMunition ? -32f - _munition.sizeDelta.y - 14f : -32f;
            _hitze.anchoredPosition = new Vector2(x, y);
        }

        void Melden(string text)
        {
            if (!ReferenceEquals(_meldung.text, text)) _meldung.text = text;
            _meldungAb = Time.unscaledTime;
        }
    }
}
