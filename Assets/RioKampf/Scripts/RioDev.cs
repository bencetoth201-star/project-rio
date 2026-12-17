using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Developer-Feld: Knoepfe zum Testen, im HUD mit F1 oder dem Knopf DEV
    /// oben links (RioKampfHUD.Dev.cs). Nur im Editor und in
    /// Entwicklungs-Builds.
    ///
    /// Neues dazu: in <see cref="Standard"/> eine Zeile, zum Beispiel
    ///
    ///     Hinzu("Welt", "TAG", () => { ...; return "Es ist Tag"; });
    ///
    /// oder ein Schalter, dessen Knopf hell ist, solange er an ist:
    ///
    ///     Hinzu("Welt", "ZEITLUPE", Umschalten, () => istAn);
    ///
    /// Die Rueckgabe erscheint als Meldung im HUD (null: keine). Je Gruppe
    /// eine Zeile, vier Knoepfe je Zeile, mehr brechen um. Von ausserhalb
    /// geht dasselbe mit <see cref="Knopf"/>; das Feld baut sich dann neu.
    /// </summary>
    public static class RioDev
    {
        public sealed class Eintrag
        {
            public string gruppe;
            public string text;
            public Func<string> klick;
            public Func<bool> an;
        }

        /// <summary>Nur im Editor und in Entwicklungs-Builds.</summary>
        public static bool Erlaubt => Application.isEditor || Debug.isDebugBuild;

        /// <summary>Zeile unten im Feld.</summary>
        public static string Hinweis = "F1 zu   ·   F Fliegen an/aus   ·   F10 Bot, Shift+F10 alle weg";

        static readonly List<Eintrag> _eintraege = new List<Eintrag>();
        static bool _standard;

        /// <summary>Zaehlt jede Aenderung; das HUD baut neu, wenn er sich aendert.</summary>
        public static int Stand { get; private set; }

        public static IReadOnlyList<Eintrag> Eintraege
        {
            get
            {
                StandardAnlegen();
                return _eintraege;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _eintraege.Clear();
            _standard = false;
            _flug = null;
            _atms.Clear();
            Stand++;
        }

        /// <summary>Ein Knopf von ausserhalb; die eingebauten stehen davor.</summary>
        public static void Knopf(string gruppe, string text, Func<string> klick, Func<bool> an = null)
        {
            StandardAnlegen();
            Hinzu(gruppe, text, klick, an);
        }

        static void Hinzu(string gruppe, string text, Func<string> klick, Func<bool> an = null)
        {
            _eintraege.Add(new Eintrag { gruppe = gruppe, text = text, klick = klick, an = an });
            Stand++;
        }

        static void StandardAnlegen()
        {
            if (_standard) return;
            _standard = true;
            Standard();
        }

        /// <summary>Die eingebauten Knoepfe. Neues hier dazuschreiben.</summary>
        static void Standard()
        {
            Hinzu("Bewegung", "FLIEGEN", Fliegen, () => Flug() != null && Flug().Aktiv);

            Hinzu("Test-Bots", "STEHT", () => Bot(RioBotArt.Steht));
            Hinzu("Test-Bots", "GEHT", () => Bot(RioBotArt.Geht));
            Hinzu("Test-Bots", "RENNT", () => Bot(RioBotArt.Rennt));
            Hinzu("Test-Bots", "ALLE WEG", BotsWeg);

            Hinzu("Bankautomat", "SPAWNEN", Bankautomat);
            Hinzu("Bankautomat", "ALLE WEG", BankautomatenWeg);
        }

        // ------------------------------------------------ Fliegen

        static Rio.Player.RioFlugmodus _flug;

        /// <summary>Der Flugmodus an der Figur (haengt sich im Editor selbst an).</summary>
        static Rio.Player.RioFlugmodus Flug()
        {
            if (_flug == null) _flug = UnityEngine.Object.FindAnyObjectByType<Rio.Player.RioFlugmodus>();
            return _flug;
        }

        static string Fliegen()
        {
            var f = Flug();
            if (f == null) return "Kein Flugmodus an der Figur";
            f.Umschalten(!f.Aktiv);
            return f.Aktiv ? "Fliegen an: WASD, Leertaste hoch, Strg runter, Shift schnell" : "Fliegen aus";
        }

        // ------------------------------------------------ Bankautomat

        static readonly List<GameObject> _atms = new List<GameObject>();

        /// <summary>
        /// Bankautomat.glb 2 m vor der Figur auf den Boden, Front (+Z) zur
        /// Figur. Ist die Banco-Logik da (Resources/Banco/RioGeldautomat),
        /// wird deren Prefab genommen und bekommt die Meshes aus dem GLB:
        /// dann ist er mit E bedienbar. Sonst nur das Modell mit Collider
        /// (Resources/Dev/Bankautomat, Variante des GLB).
        /// </summary>
        static string Bankautomat()
        {
            var w = RioKampfStatus.Spieler?.Wurzel;
            if (w == null) return "Keine Spielfigur";
            var modell = Resources.Load<GameObject>("Dev/Bankautomat");
            if (modell == null) return "Bankautomat.glb fehlt (Resources/Dev/Bankautomat)";

            Vector3 vor = w.forward;
            vor.y = 0f;
            if (vor.sqrMagnitude < 0.01f) vor = Vector3.forward;
            vor.Normalize();
            Vector3 ort = Rio.Inventar.RioDuffelbag.Boden(w.position + vor * 2f, w);
            var drehung = Quaternion.LookRotation(-vor, Vector3.up);

            var logik = Resources.Load<GameObject>("Banco/RioGeldautomat");
            GameObject atm;
            if (logik != null)
            {
                atm = UnityEngine.Object.Instantiate(logik, ort, drehung);
                // Teile gleichen Namens (Gehaeuse, Klappe, Scheine) zeigen das GLB
                foreach (var teil in modell.GetComponentsInChildren<MeshFilter>(true))
                {
                    var ziel = atm.transform.Find(teil.name);
                    if (ziel == null || !ziel.TryGetComponent<MeshFilter>(out var filter)) continue;
                    filter.sharedMesh = teil.sharedMesh;
                    if (ziel.TryGetComponent<MeshRenderer>(out var r) && teil.TryGetComponent<MeshRenderer>(out var quelle))
                        r.sharedMaterials = quelle.sharedMaterials;
                }
            }
            else atm = UnityEngine.Object.Instantiate(modell, ort, drehung);
            atm.name = "Dev-Bankautomat";
            _atms.RemoveAll(a => a == null);
            _atms.Add(atm);
            return (logik != null ? "Bankautomat gespawnt: hingehen, E" : "Bankautomat gespawnt (nur Modell)")
                 + "  (" + _atms.Count + " da)";
        }

        static string BankautomatenWeg()
        {
            int n = 0;
            foreach (var a in _atms)
            {
                if (a == null) continue;
                UnityEngine.Object.Destroy(a);
                n++;
            }
            _atms.Clear();
            return n > 1 ? n + " Bankautomaten weg" : n == 1 ? "1 Bankautomat weg" : "Keine gespawnten Bankautomaten";
        }

        // ------------------------------------------------ Test-Bots

        static readonly string[] TextBot = { "Bot steht, 10 m", "Bot geht, 14 m", "Bot rennt, 22 m" };

        /// <summary>Ein Bot; ohne Art der Reihe nach. Gibt die Meldung zurueck.</summary>
        public static string Bot(RioBotArt? art)
        {
            var welche = art ?? RioTestBots.NaechsteArt;
            var d = art.HasValue ? RioTestBots.Neu(art.Value) : RioTestBots.Neu();
            return d != null ? TextBot[(int)welche] + "  (" + RioTestBots.Anzahl + " da)" : "Bot geht hier nicht";
        }

        public static string BotsWeg()
        {
            int n = RioTestBots.AlleWeg();
            return n > 1 ? n + " Bots weg" : n == 1 ? "1 Bot weg" : "Keine Bots da";
        }
    }
}
