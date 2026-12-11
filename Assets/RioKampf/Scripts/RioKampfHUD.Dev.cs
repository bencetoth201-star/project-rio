using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rio.Kampf
{
    /// <summary>
    /// Developer-Feld im Kampf-HUD: F1 oder Knopf DEV oben links (mit Touch
    /// immer da, mit Maus nach Escape). Zeigt alle Eintraege aus
    /// <see cref="RioDev"/>, je Gruppe eine Zeile, und baut sich neu, wenn
    /// welche dazukommen. Neue Knoepfe gehoeren in RioDev, nicht hierher.
    ///
    /// Nur im Editor und in Entwicklungs-Builds. Offen bleibt der Zeiger
    /// frei; Optionen und Developer-Feld schliessen einander. Dazu die
    /// Tasten F10 (Bot) und Shift+F10 (alle Bots weg).
    /// </summary>
    public partial class RioKampfHUD
    {
        const float DevLinks = 168f, DevSpalte = 104f, DevZeile = 58f;
        const int DevJeZeile = 4;

        Feld _devKnopf;
        RectTransform _devFeld;
        bool _devOffen;
        int _devStand = -1;
        readonly List<Feld> _devFelder = new List<Feld>();
        readonly List<RioDev.Eintrag> _devEintraege = new List<RioDev.Eintrag>();
        readonly List<bool> _devAnGezeigt = new List<bool>();

        void DevBauen()
        {
            if (!RioDev.Erlaubt) return;
            _devKnopf = FeldBauen("Dev", _sicher, "DEV", 17);
            _devKnopf.rt.anchorMin = _devKnopf.rt.anchorMax = new Vector2(0f, 1f);
            _devKnopf.rt.pivot = new Vector2(0f, 1f);
            _devKnopf.rt.sizeDelta = new Vector2(90f, 44f);
            _devKnopf.rt.anchoredPosition = new Vector2(168f, -KnoepfeY);
            _devKnopf.rt.gameObject.SetActive(false);

            var tafel = Dunkelgruen;
            tafel.a = 0.9f;
            _devFeld = Flaeche("DevFeld", _sicher, null, tafel);
            Fasen(_devFeld);
            _devFeld.anchorMin = _devFeld.anchorMax = new Vector2(0f, 1f);
            _devFeld.pivot = new Vector2(0f, 1f);
            _devFeld.anchoredPosition = new Vector2(36f, -KnoepfeY - 54f);
            _devFeld.gameObject.SetActive(false);
        }

        /// <summary>Inhalt aus RioDev aufbauen (beim ersten Oeffnen und nach Aenderungen).</summary>
        void DevInhalt()
        {
            var liste = RioDev.Eintraege;
            _devStand = RioDev.Stand;
            for (int i = _devFeld.childCount - 1; i >= 0; i--)
                Destroy(_devFeld.GetChild(i).gameObject);
            _devFelder.Clear();
            _devEintraege.Clear();
            _devAnGezeigt.Clear();

            var titel = Schrift("Titel", _devFeld, 20, FontStyle.Bold, TextAnchor.UpperLeft, Sand);
            titel.text = "DEVELOPER";
            Platz(titel, new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(300f, 26f), new Vector2(0f, 1f));

            // Gruppen in der Reihenfolge, in der sie zuerst vorkommen
            var gruppen = new List<string>();
            for (int i = 0; i < liste.Count; i++)
                if (!gruppen.Contains(liste[i].gruppe)) gruppen.Add(liste[i].gruppe);

            float y = -66f;
            int spalten = 1;
            foreach (var g in gruppen)
            {
                var wort = Schrift("Gruppe", _devFeld, 17, FontStyle.Bold, TextAnchor.MiddleLeft, Sand);
                wort.text = g;
                Platz(wort, new Vector2(0f, 1f), new Vector2(18f, y), new Vector2(DevLinks - 24f, 26f), new Vector2(0f, 0.5f));
                int n = 0;
                for (int i = 0; i < liste.Count; i++)
                {
                    var e = liste[i];
                    if (e.gruppe != g) continue;
                    if (n == DevJeZeile)
                    {
                        n = 0;
                        y -= DevZeile;
                    }
                    var f = FeldBauen("Eintrag", _devFeld, e.text, 15);
                    f.rt.anchorMin = f.rt.anchorMax = new Vector2(0f, 1f);
                    f.rt.pivot = new Vector2(0f, 0.5f);
                    f.rt.sizeDelta = new Vector2(96f, 44f);
                    f.rt.anchoredPosition = new Vector2(DevLinks + n * DevSpalte, y);
                    bool an = e.an != null && e.an();
                    Waehlen(f, an);
                    _devFelder.Add(f);
                    _devEintraege.Add(e);
                    _devAnGezeigt.Add(an);
                    n++;
                    spalten = Mathf.Max(spalten, n);
                }
                y -= DevZeile;
            }

            var hinweis = Schrift("Hinweis", _devFeld, 14, FontStyle.Normal, TextAnchor.LowerLeft, Sand);
            hinweis.text = RioDev.Hinweis;
            Platz(hinweis, new Vector2(0f, 0f), new Vector2(18f, 12f), new Vector2(540f, 22f), new Vector2(0f, 0f));

            _devFeld.sizeDelta = new Vector2(Mathf.Max(470f, DevLinks + spalten * DevSpalte + 10f), -y + 8f);
        }

        /// <summary>Jedes Bild, aus Optionen(): Knopf, Tasten, Feld.</summary>
        void Dev(bool rad, bool knopf)
        {
            if (_devFeld == null) return;
            var tasten = Keyboard.current;
            Zeigen(_devKnopf.rt, knopf);

            if (!rad && tasten != null)
            {
                if (tasten.f1Key.wasPressedThisFrame) DevUmschalten();
                if (tasten.f10Key.wasPressedThisFrame)
                    Melden(tasten.shiftKey.isPressed ? RioDev.BotsWeg() : RioDev.Bot(null));
            }
            if (rad) _devOffen = false;

            Zeigen(_devFeld, _devOffen);
            if (!_devOffen) return;
            if (_devStand != RioDev.Stand) DevInhalt();

            // Schalter hell, solange sie an sind
            for (int i = 0; i < _devFelder.Count; i++)
            {
                var e = _devEintraege[i];
                if (e.an == null) continue;
                bool an = e.an();
                if (an == _devAnGezeigt[i]) continue;
                _devAnGezeigt[i] = an;
                Waehlen(_devFelder[i], an);
            }
        }

        void DevUmschalten()
        {
            _devOffen = !_devOffen;
            if (_devOffen) _optOffen = false;
        }

        /// <summary>Tippen oder Klicken; true, wenn es den Knopf DEV oder das Feld traf.</summary>
        bool DevDruecken(Vector2 wo)
        {
            if (_devFeld == null) return false;
            if (_devKnopf.rt.gameObject.activeInHierarchy && Trifft(_devKnopf.rt, wo))
            {
                DevUmschalten();
                return true;
            }
            if (!_devOffen) return false;
            for (int i = 0; i < _devFelder.Count; i++)
            {
                if (!Trifft(_devFelder[i].rt, wo)) continue;
                var klick = _devEintraege[i].klick;
                string meldung = klick != null ? klick() : null;
                if (!string.IsNullOrEmpty(meldung)) Melden(meldung);
                return true;
            }
            return Trifft(_devFeld, wo);
        }
    }
}
