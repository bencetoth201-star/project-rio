using System.Collections.Generic;
using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>Welche Art Test-Bot.</summary>
    public enum RioBotArt { Steht = 0, Geht = 1, Rennt = 2 }

    /// <summary>
    /// Test-Bots: Puppen (RioDummy) zum Ausprobieren von Waffen und
    /// Zielhilfe, ueberall, wo man gerade steht. Sie erscheinen vor der
    /// Kamera, schauen den Spieler an und laufen quer zur Blickrichtung - so
    /// merkt man das Mitziehen am besten. Nach dem Tod stehen sie nach 3 s
    /// wieder auf (wie alle Puppen).
    ///
    /// | Art | Abstand | Tempo | Strecke |
    /// |---|---|---|---|
    /// | steht | 10 m | - | - |
    /// | geht | 14 m | 1,4 m/s | 8 m |
    /// | rennt | 22 m | 3,2 m/s | 10 m |
    ///
    /// Steht eine Wand davor, erscheint der Bot davor. Jeder weitere steht
    /// etwas versetzt, damit sie sich nicht stapeln. Hoechstens
    /// <see cref="Hoechstens"/> auf einmal, sonst geht der aelteste.
    ///
    /// Nur im Editor und in Entwicklungs-Builds. Bedienung im Kampf-HUD:
    /// Knopf BOT +, Zeile Test-Bots im Optionsfeld, F10 (Shift+F10: alle
    /// weg), am Pad Y bei offenem Optionsfeld.
    /// </summary>
    public static class RioTestBots
    {
        public const int Hoechstens = 12;

        /// <summary>Nur im Editor und in Entwicklungs-Builds.</summary>
        public static bool Erlaubt => Application.isEditor || Debug.isDebugBuild;

        static readonly List<RioDummy> _bots = new List<RioDummy>();
        static Transform _wurzel;
        static int _naechste, _versatz;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _bots.Clear();
            _wurzel = null;
            _naechste = 0;
            _versatz = 0;
        }

        /// <summary>Wie viele Bots gerade da sind.</summary>
        public static int Anzahl
        {
            get
            {
                Aufraeumen();
                return _bots.Count;
            }
        }

        /// <summary>Der Reihe nach: steht, geht, rennt.</summary>
        public static RioBotArt NaechsteArt => (RioBotArt)(_naechste % 3);

        public static string Name(RioBotArt art) =>
            art == RioBotArt.Steht ? "steht" : art == RioBotArt.Geht ? "geht" : "rennt";

        /// <summary>Ein Bot der naechsten Art. Null, wenn es hier nicht geht.</summary>
        public static RioDummy Neu()
        {
            var art = NaechsteArt;
            var d = Neu(art);
            if (d != null) _naechste++;
            return d;
        }

        /// <summary>Ein Bot vor der Kamera. Null, wenn es hier nicht geht.</summary>
        public static RioDummy Neu(RioBotArt art)
        {
            if (!Erlaubt) return null;
            var st = RioKampfStatus.Spieler;
            var kamera = Camera.main;
            if (st == null || st.Wurzel == null || kamera == null) return null;

            Aufraeumen();
            while (_bots.Count >= Hoechstens)
            {
                if (_bots[0] != null) Object.Destroy(_bots[0].gameObject);
                _bots.RemoveAt(0);
            }

            Transform spieler = st.Wurzel;
            Vector3 vorn = kamera.transform.forward;
            vorn.y = 0f;
            if (vorn.sqrMagnitude < 1e-4f) vorn = spieler.forward;
            vorn.Normalize();

            // Nebeneinander statt aufeinander: 0, +7, -7, +14, -14 Grad
            int v = _versatz++ % 5;
            float seite = v == 0 ? 0f : (v % 2 == 1 ? 1f : -1f) * 7f * ((v + 1) / 2);
            Vector3 richtung = Quaternion.Euler(0f, seite, 0f) * vorn;

            float abstand = art == RioBotArt.Steht ? 10f : art == RioBotArt.Geht ? 14f : 22f;
            Vector3 fuss = spieler.position;
            abstand = Frei(spieler, fuss + Vector3.up * 1.2f, richtung, abstand);

            Vector3 wo = fuss + richtung * abstand;
            wo.y = Boden(spieler, wo, fuss.y);
            Vector3 zumSpieler = fuss - wo;
            zumSpieler.y = 0f;
            var blick = Quaternion.LookRotation(zumSpieler.sqrMagnitude > 1e-4f ? zumSpieler : -richtung);

            if (_wurzel == null) _wurzel = new GameObject("RioTestBots").transform;
            var d = RioDummy.Bauen(_wurzel, wo, blick, art != RioBotArt.Steht);
            d.name = "Bot_" + Name(art);
            if (art == RioBotArt.Geht)
            {
                d.tempo = 1.4f;
                d.strecke = 8f;
            }
            else if (art == RioBotArt.Rennt)
            {
                d.tempo = 3.2f;
                d.strecke = 10f;
            }
            _bots.Add(d);
            return d;
        }

        /// <summary>Alle Bots weg. Gibt zurueck, wie viele es waren.</summary>
        public static int AlleWeg()
        {
            Aufraeumen();
            int n = _bots.Count;
            for (int i = 0; i < _bots.Count; i++)
                if (_bots[i] != null) Object.Destroy(_bots[i].gameObject);
            _bots.Clear();
            _versatz = 0;
            return n;
        }

        static void Aufraeumen()
        {
            for (int i = _bots.Count - 1; i >= 0; i--)
                if (_bots[i] == null) _bots.RemoveAt(i);
        }

        /// <summary>Wie weit frei ist: vor einer Wand 1,5 m Abstand, mindestens 3 m.</summary>
        static float Frei(Transform spieler, Vector3 von, Vector3 richtung, float abstand)
        {
            float frei = abstand;
            foreach (var h in Physics.RaycastAll(von, richtung, abstand + 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Gehoert(spieler, h.collider)) continue;
                frei = Mathf.Min(frei, h.distance - 1.5f);
            }
            return Mathf.Max(3f, frei);
        }

        /// <summary>Boden unter dem Punkt, moeglichst auf Hoehe des Spielers (nicht auf dem Dach).</summary>
        static float Boden(Transform spieler, Vector3 wo, float sonst)
        {
            float best = sonst, naechst = float.MaxValue;
            var oben = new Vector3(wo.x, sonst + 30f, wo.z);
            foreach (var h in Physics.RaycastAll(oben, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Gehoert(spieler, h.collider)) continue;
                float weg = Mathf.Abs(h.point.y - sonst);
                if (weg < naechst)
                {
                    naechst = weg;
                    best = h.point.y;
                }
            }
            return best;
        }

        /// <summary>Spieler und Puppen zaehlen nicht als Wand oder Boden.</summary>
        static bool Gehoert(Transform spieler, Collider c) =>
            c.transform.IsChildOf(spieler) || c.GetComponentInParent<RioLeben>() != null;
    }
}
