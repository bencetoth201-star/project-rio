using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rio.Handy
{
    /// <summary>
    /// Nachrichten: Liste der Chats (neuester oben, mit Vorschau und Zahl
    /// ungelesener), antippen oeffnet den Verlauf als Sprechblasen. Unten
    /// drei Schnellantworten; der Kontakt schreibt ein paar Sekunden spaeter
    /// zurueck (Platzhalter, bis Missionen eigene Antworten haben).
    ///
    /// Der Verlauf liegt in RioHandyEreignisse; die App zeigt ihn nur und
    /// baut neu, wenn sich dort etwas aendert.
    /// </summary>
    public class RioAppNachrichten : RioHandyApp
    {
        const float BlaseMax = 286f, AntwortHoehe = 86f;

        public RioHandyListe chats;
        public RectTransform chat;
        public RioHandyListe blasen;
        public RioHandyKnopf[] antworten;

        readonly List<RioHandyKnopf> _zeilen = new List<RioHandyKnopf>();
        RioKontakt _kontakt;
        int _stand = -1;

        /// <summary>Der Kontakt, dessen Chat gerade offen ist (sonst null).</summary>
        public RioKontakt Offen => chat != null && chat.gameObject.activeSelf ? _kontakt : null;

        public static RioHandyApp Bauen(RioHandyBau b)
        {
            var app = b.AppWurzel<RioAppNachrichten>("App_Nachrichten", "Nachrichten");
            app.kopfTitel = b.Kopf(app.Rt, "Nachrichten", out app.zurueckKnopf);
            app.chats = b.Liste("Chats", app.Rt);
            RioHandyBau.Fuellen(app.chats.Rt, 0f, RioHandyBau.KopfHoehe, 0f, 0f);

            var c = b.Kind("Chat", app.Rt);
            RioHandyBau.Fuellen(c, 0f, RioHandyBau.KopfHoehe, 0f, 0f);
            app.chat = c;
            app.blasen = b.Liste("Verlauf", c);
            RioHandyBau.Fuellen(app.blasen.Rt, 0f, 0f, 0f, AntwortHoehe);

            var leiste = b.Kind("Antworten", c);
            RioHandyBau.Unten(leiste, 0f, AntwortHoehe);
            var grund = b.Bild("Grund", leiste, null, RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.5f));
            RioHandyBau.Fuellen(grund.rectTransform);
            var texte = RioHandyVorlagen.Antworten;
            app.antworten = new RioHandyKnopf[texte.Length];
            float[] breite = new float[texte.Length];
            float summe = 0f;
            for (int i = 0; i < texte.Length; i++)
            {
                breite[i] = 34f + texte[i].Length * 11f;
                summe += breite[i];
            }
            float x = (RioHandyBau.Breite - summe - (texte.Length - 1) * 8f) * 0.5f;
            for (int i = 0; i < texte.Length; i++)
            {
                var k = b.Knopf("Antwort", leiste, new Vector2(breite[i], 58f), RioHandyFarben.Waldgruen, texte[i], null, null, 20, 29f);
                RioHandyBau.Setzen(k.Rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(breite[i], 58f));
                k.index = i;
                app.antworten[i] = k;
                x += breite[i] + 8f;
            }
            c.gameObject.SetActive(false);
            return app;
        }

        protected override void Einrichten()
        {
            for (int i = 0; i < antworten.Length; i++)
            {
                int n = i;
                antworten[i].Gedrueckt += () => Antworten(n);
            }
        }

        public override void Zeigen() => _stand = -1;

        public override void Jedesbild()
        {
            if (Offen != null) RioHandyEreignisse.Gelesen(_kontakt);
            if (RioHandyEreignisse.Stand == _stand) return;
            _stand = RioHandyEreignisse.Stand;
            if (Offen != null) VerlaufBauen();
            else ChatsBauen();
        }

        /// <summary>Den Chat mit diesem Kontakt zeigen (auch von aussen: Benachrichtigung, Kontakte).</summary>
        public void ChatOeffnen(RioKontakt k)
        {
            if (k == null) return;
            _kontakt = k;
            chats.gameObject.SetActive(false);
            chat.gameObject.SetActive(true);
            if (kopfTitel != null) kopfTitel.text = k.anzeigeName;
            RioHandyEreignisse.Gelesen(k);
            _stand = RioHandyEreignisse.Stand;
            VerlaufBauen();
            Handy.FokusAuf(antworten.Length > 0 ? antworten[0] : null);
        }

        public override bool Zurueck()
        {
            if (Offen == null) return false;
            var war = _kontakt;
            chat.gameObject.SetActive(false);
            chats.gameObject.SetActive(true);
            if (kopfTitel != null) kopfTitel.text = titel;
            _stand = RioHandyEreignisse.Stand;
            ChatsBauen();
            for (int i = 0; i < _zeilen.Count; i++)
                if (_zeilen[i].ziel == war) Handy.FokusAuf(_zeilen[i]);
            return true;
        }

        public override RioHandyKnopf StartFokus =>
            Offen != null ? (antworten.Length > 0 ? antworten[0] : null) : _zeilen.Count > 0 ? _zeilen[0] : null;

        /// <summary>Im Chat schiebt der rechte Stick den Verlauf.</summary>
        public override bool Stick(RioHandyKnopf fokus, Vector2 wert)
        {
            if (Offen == null || Mathf.Abs(wert.y) < 0.2f) return false;
            blasen.Ziehen(-wert.y * 700f * Time.unscaledDeltaTime, 0f);
            return true;
        }

        void Antworten(int i)
        {
            if (_kontakt == null) return;
            var k = _kontakt;
            RioHandyEreignisse.Senden(k, RioHandyVorlagen.Antworten[i]);
            var r = RioHandyVorlagen.Rueckantworten;
            if (i < r.Length)
            {
                string text = r[i];
                Handy.Spaeter(2.5f + 0.5f * i, () => RioHandyEreignisse.Nachricht(k, text));
            }
        }

        // ------------------------------------------------ Bauen (nur wenn sich etwas aendert)

        void ChatsBauen()
        {
            Leeren(chats.inhalt);
            _zeilen.Clear();
            var b = Handy.Bau;
            var liste = RioHandyEreignisse.Chats;
            float y = 8f;
            for (int i = 0; i < liste.Count; i++)
            {
                var k = liste[i];
                var verlauf = RioHandyEreignisse.Verlauf(k);
                int neu = RioHandyEreignisse.Ungelesen(k);
                var karte = b.Karte("Chat_" + k.name, chats.inhalt, neu > 0 ? 0.7f : 0.45f, 20f);
                RioHandyBau.Oben(karte.rectTransform, y, 94f, RioHandyBau.Rand, RioHandyBau.Rand);
                var knopf = karte.gameObject.AddComponent<RioHandyKnopf>();
                knopf.flaeche = karte;
                knopf.ziel = k;
                var bild = b.Bild("Bild", karte.rectTransform, k.bild, Color.white);
                bild.preserveAspect = true;
                RioHandyBau.Setzen(bild.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f),
                                   new Vector2(68f, 68f));
                var name = b.Schrift("Name", karte.rectTransform, 24, FontStyle.Bold, TextAnchor.UpperLeft, RioHandyFarben.SandHell);
                name.text = k.anzeigeName;
                RioHandyBau.Oben(name.rectTransform, 14f, 30f, 92f, 82f);
                var letzte = verlauf.Count > 0 ? verlauf[verlauf.Count - 1] : default;
                var vorschau = b.Schrift("Vorschau", karte.rectTransform, 20, neu > 0 ? FontStyle.Bold : FontStyle.Normal,
                                         TextAnchor.UpperLeft, neu > 0 ? RioHandyFarben.SandHell : RioHandyFarben.Sand, true);
                vorschau.verticalOverflow = VerticalWrapMode.Truncate;
                vorschau.text = letzte.text == null ? "" : (letzte.ich ? "Du: " : "") + letzte.text;
                RioHandyBau.Oben(vorschau.rectTransform, 50f, 28f, 92f, neu > 0 ? 56f : 16f);
                var zeit = b.Schrift("Zeit", karte.rectTransform, 18, FontStyle.Normal, TextAnchor.UpperRight, RioHandyFarben.Sand);
                zeit.text = letzte.minute >= 0 ? RioUhr.Text(letzte.minute) : "gestern";
                RioHandyBau.Oben(zeit.rectTransform, 18f, 24f, 250f, 16f);
                if (neu > 0)
                {
                    var punkt = b.Kreis("Neu", karte.rectTransform, RioHandyFarben.Blattgruen, 32f);
                    RioHandyBau.Setzen(punkt.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 14f),
                                       new Vector2(32f, 32f));
                    var zahl = b.Schrift("Zahl", punkt.rectTransform, 19, FontStyle.Bold, TextAnchor.MiddleCenter,
                                         RioHandyFarben.SandHell);
                    zahl.text = RioHandyTexte.Zahl(neu);
                    RioHandyBau.Fuellen(zahl.rectTransform);
                }
                var kontakt = k;
                knopf.Gedrueckt += () => ChatOeffnen(kontakt);
                _zeilen.Add(knopf);
                y += 104f;
            }
            if (liste.Count == 0)
            {
                var leer = b.Schrift("Leer", chats.inhalt, 22, FontStyle.Normal, TextAnchor.MiddleCenter, RioHandyFarben.Sand);
                leer.text = "Noch keine Nachrichten.";
                RioHandyBau.Oben(leer.rectTransform, 40f, 30f);
                y = 80f;
            }
            chats.Hoehe(y + 8f);
            KnoepfeNeu();
        }

        void VerlaufBauen()
        {
            Leeren(blasen.inhalt);
            var b = Handy.Bau;
            var verlauf = RioHandyEreignisse.Verlauf(_kontakt);
            float y = 12f;
            for (int i = 0; i < verlauf.Count; i++)
            {
                var n = verlauf[i];
                var farbe = n.ich ? RioHandyFarben.Blattgruen : RioHandyFarben.A(RioHandyFarben.Nachtgruen, 0.78f);
                var blase = b.Rund(n.ich ? "Ich" : "Er", blasen.inhalt, farbe, 20f);
                var text = b.Schrift("Text", blase.rectTransform, 22, FontStyle.Normal, TextAnchor.UpperLeft,
                                     n.ich ? RioHandyFarben.SandHell : RioHandyFarben.SandHell, true);
                text.text = n.text;
                // Erst ohne Umbruch messen, dann auf hoechstens BlaseMax umbrechen
                var trt = text.rectTransform;
                trt.anchorMin = trt.anchorMax = new Vector2(0f, 1f);
                trt.pivot = new Vector2(0f, 1f);
                float w = Mathf.Min(text.preferredWidth + 2f, BlaseMax);
                trt.sizeDelta = new Vector2(w, 10f);
                float h = text.preferredHeight;
                trt.sizeDelta = new Vector2(w, h);
                trt.anchoredPosition = new Vector2(16f, -12f);

                var brt = blase.rectTransform;
                brt.anchorMin = brt.anchorMax = new Vector2(n.ich ? 1f : 0f, 1f);
                brt.pivot = new Vector2(n.ich ? 1f : 0f, 1f);
                brt.sizeDelta = new Vector2(w + 32f, h + 24f);
                brt.anchoredPosition = new Vector2(n.ich ? -RioHandyBau.Rand : RioHandyBau.Rand, -y);
                y += h + 24f + 10f;

                if (n.minute >= 0 && (i == verlauf.Count - 1 || verlauf[i + 1].ich != n.ich))
                {
                    var zeit = b.Schrift("Zeit", blasen.inhalt, 17, FontStyle.Normal,
                                         n.ich ? TextAnchor.UpperRight : TextAnchor.UpperLeft,
                                         RioHandyFarben.A(RioHandyFarben.Sand, 0.7f));
                    zeit.text = RioUhr.Text(n.minute);
                    RioHandyBau.Oben(zeit.rectTransform, y - 6f, 22f, RioHandyBau.Rand + 6f, RioHandyBau.Rand + 6f);
                    y += 20f;
                }
            }
            blasen.Hoehe(y + 8f);
            blasen.NachUnten();
            KnoepfeNeu();
        }
    }
}
