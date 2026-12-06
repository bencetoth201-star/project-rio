using UnityEngine;
using UnityEngine.InputSystem;

namespace Rio.Kampf
{
    /// <summary>
    /// Testgelaende fuer Haltungen, Scharfschuetze und MG: F9 versetzt die
    /// Figur dorthin, noch einmal F9 zurueck an die alte Stelle. Geht im
    /// Editor und in Entwicklungs-Builds.
    ///
    /// Der Schiessstand (F7) steht mitten in der Stadt und reicht bis 60 m -
    /// fuer 300 und 500 m ist dort kein Platz, irgendein Haus steht immer
    /// davor. Darum ein eigenes Plateau im Meer noerdlich der Stadt: die
    /// Haeuser enden bei z = 2450, die Weltgrenze (WorldBounds, unsichtbare
    /// Waende) liegt bei z = 2800 und x = +-4100 - dazwischen ist nur Wasser.
    /// Aus Code gebaut, nichts in der Szene.
    ///
    /// Aufbau, Schussrichtung +x ab der Schusslinie:
    ///   50, 150, 300, 500 m  je eine Zielscheibe (groesser mit der
    ///                        Entfernung) und ein Dummy, ab 300 m zwei
    ///   20 m                 zwei Dummys nah (Treffer-Reaktion, Ragdoll)
    ///   15 m                 Platten aus Holz, Metall, Stein, Erde
    ///   links hinten         Huegel, oben flach genug zum Hinlegen
    ///   rechts hinten        Haus mit Rampe aufs Dach
    ///   rechts               enge Gasse (Hall)
    ///   vorn rechts          niedriger Durchlass (0,8 m): Aufstehen geht nicht
    /// Bodenstreifen alle 50 m, die Ziel-Linien in Waldgruen.
    /// </summary>
    public class RioTestgelaende : MonoBehaviour
    {
        /// <summary>Wo die Schusslinie liegt (Mitte, Bodenhoehe).</summary>
        public static readonly Vector3 Ursprung = new Vector3(0f, 20f, 2620f);

        static readonly Color Dunkelgruen = new Color32(0x1F, 0x3A, 0x2B, 0xFF);
        static readonly Color Waldgruen = new Color32(0x2E, 0x5E, 0x3E, 0xFF);
        static readonly Color Erdbraun = new Color32(0x5A, 0x3E, 0x2B, 0xFF);
        static readonly Color Sandbeige = new Color32(0xD8, 0xC3, 0xA0, 0xFF);
        static readonly Color Gras = new Color(0.43f, 0.5f, 0.3f);
        static readonly Color Putz = new Color(0.82f, 0.76f, 0.66f);

        static RioTestgelaende _da;
        static bool _hatRueckweg;
        static Vector3 _rueckPos;
        static Quaternion _rueckDreh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            _da = null;
            _hatRueckweg = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Waechter()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var go = new GameObject("RioTestgelaendeTaste");
            DontDestroyOnLoad(go);
            go.AddComponent<Taste>();
        }

        class Taste : MonoBehaviour
        {
            void Update()
            {
                var t = Keyboard.current;
                if (t != null && t.f9Key.wasPressedThisFrame) Umschalten();
                if (t != null && t.f8Key.wasPressedThisFrame) ZumParcours();
            }
        }

        /// <summary>Ist die Figur gerade auf dem Gelaende?</summary>
        public static bool Dort => _hatRueckweg;

        /// <summary>Hin oder zurueck.</summary>
        public static void Umschalten()
        {
            var spieler = Spieler();
            if (spieler == null) return;
            if (_hatRueckweg)
            {
                Versetzen(spieler, _rueckPos, _rueckDreh);
                _hatRueckweg = false;
                return;
            }
            _rueckPos = spieler.position;
            _rueckDreh = spieler.rotation;
            _hatRueckweg = true;
            Bauen();
            Versetzen(spieler, Ursprung + new Vector3(-1f, 0.1f, 0f), Quaternion.LookRotation(Vector3.right));
        }

        /// <summary>Stand des Zielhilfe-Parcours, links neben den Bahnen.</summary>
        public static readonly Vector3 ParcoursStand = new Vector3(20f, 0.1f, 28f);

        /// <summary>
        /// F8: an den Zielhilfe-Parcours (baut das Gelaende, falls noetig).
        /// Zurueck wie immer mit F9.
        /// </summary>
        public static void ZumParcours()
        {
            var spieler = Spieler();
            if (spieler == null) return;
            if (!_hatRueckweg)
            {
                _rueckPos = spieler.position;
                _rueckDreh = spieler.rotation;
                _hatRueckweg = true;
            }
            Bauen();
            Versetzen(spieler, Ursprung + ParcoursStand, Quaternion.LookRotation(Vector3.right));
        }

        static Transform Spieler()
        {
            var st = RioKampfStatus.Spieler;
            if (st != null && st.Wurzel != null) return st.Wurzel;
            var go = GameObject.Find("Player");
            return go != null ? go.transform : null;
        }

        static void Versetzen(Transform spieler, Vector3 wo, Quaternion dreh)
        {
            var cc = spieler.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            spieler.SetPositionAndRotation(wo, dreh);
            Physics.SyncTransforms();
            if (cc != null) cc.enabled = true;
            var kamera = Object.FindAnyObjectByType<Rio.Player.ThirdPersonCamera>();
            if (kamera != null) kamera.BlickSetzen(dreh.eulerAngles.y, 8f);
        }

        /// <summary>Baut das Gelaende, falls es noch nicht steht.</summary>
        public static RioTestgelaende Bauen()
        {
            if (_da != null) return _da;
            var go = new GameObject("RioTestgelaende");
            go.transform.position = Ursprung;
            _da = go.AddComponent<RioTestgelaende>();
            _da.Aufbauen();
            Debug.Log("[Rio] Testgelaende steht bei " + Ursprung + " (F9 hin und zurueck).");
            return _da;
        }

        void Aufbauen()
        {
            var t = transform;
            Quaternion zurueck = Quaternion.LookRotation(Vector3.left);

            // Plateau: 580 m lang, 90 m breit, steht 70 m hoch vom Meeresgrund
            // (Grund bei -46 bis -17, Wasser bei -13) - ein Tafelberg im Meer
            Klotz("Plateau", new Vector3(250f, -35f, 0f), new Vector3(580f, 70f, 90f), Gras);
            // Unsichtbare Raender, damit niemand hinunterfaellt
            Rand(new Vector3(250f, 2f, 45.5f), new Vector3(580f, 4f, 1f));
            Rand(new Vector3(250f, 2f, -45.5f), new Vector3(580f, 4f, 1f));
            Rand(new Vector3(-40.5f, 2f, 0f), new Vector3(1f, 4f, 90f));
            Rand(new Vector3(540.5f, 2f, 0f), new Vector3(1f, 4f, 90f));

            // Schusslinie und Bodenstreifen alle 50 m
            Klotz("Schusslinie", new Vector3(0f, 0.01f, 0f), new Vector3(0.3f, 0.02f, 30f), Sandbeige, false);
            for (int m = 50; m <= 500; m += 50)
            {
                bool ziel = m == 50 || m == 150 || m == 300 || m == 500;
                Klotz("Streifen" + m, new Vector3(m, 0.01f, 0f), new Vector3(ziel ? 0.8f : 0.3f, 0.02f, ziel ? 30f : 12f),
                      ziel ? Waldgruen : Erdbraun, false);
                if (ziel) Schild(m);
            }

            // Ziele: Scheibe links, Dummy rechts; ab 300 m ein zweiter Dummy
            foreach (int m in new[] { 50, 150, 300, 500 })
            {
                float d = 1f + m / 250f;
                RioZielscheibe.Bauen(t, Punkt(m, -4f - d), zurueck, d);
                RioDummy.Bauen(t, Punkt(m, 3f), zurueck, false);
                if (m >= 300) RioDummy.Bauen(t, Punkt(m, 6f), zurueck, false);
            }

            // Nah: zwei Dummys fuer Treffer-Reaktion und Ragdoll, einer laeuft
            RioDummy.Bauen(t, Punkt(20f, -9f), zurueck, false);
            var laeufer = RioDummy.Bauen(t, Punkt(22f, -14f), zurueck, true);
            laeufer.strecke = 6f;

            // Platten: Holz, Metall, Stein, Erde (Einschlag-Effekte je Material)
            Platte("Platte_Holz", 15f, 10f, new Color(0.55f, 0.38f, 0.22f), RioMaterial.Holz);
            Platte("Platte_Metall", 15f, 12.5f, new Color(0.55f, 0.57f, 0.6f), RioMaterial.Metall);
            Platte("Platte_Stein", 15f, 15f, new Color(0.7f, 0.68f, 0.64f), RioMaterial.Stein);
            Platte("Platte_Erde", 15f, 17.5f, Erdbraun, RioMaterial.Erde);

            // Huegel links hinten: Ellipsoid, am Fuss gut 30 Grad, oben flach
            var huegel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            huegel.name = "Huegel";
            huegel.transform.SetParent(t, false);
            huegel.transform.localPosition = new Vector3(-8f, -6f, -26f);
            huegel.transform.localScale = new Vector3(40f, 20f, 40f);
            Object.Destroy(huegel.GetComponent<Collider>());
            var mc = huegel.AddComponent<MeshCollider>();
            mc.sharedMesh = huegel.GetComponent<MeshFilter>().sharedMesh;
            Faerben(huegel, Waldgruen);
            Oberflaeche(huegel, RioMaterial.Erde);

            // Haus rechts hinten, Rampe von hinten aufs Dach (25 Grad)
            Klotz("Haus", new Vector3(-6f, 2.5f, 24f), new Vector3(10f, 5f, 10f), Putz).gameObject
                .AddComponent<RioOberflaeche>().material = RioMaterial.Stein;
            Klotz("Dachkante", new Vector3(-6f, 5.1f, 24f), new Vector3(10.2f, 0.2f, 10.2f), Erdbraun);
            float lauf = 5f / Mathf.Tan(25f * Mathf.Deg2Rad);
            float lang = Mathf.Sqrt(lauf * lauf + 25f);
            var rampe = Klotz("Rampe", new Vector3(-11f - lauf * 0.5f, 2.5f - 0.15f, 24f),
                              new Vector3(lang, 0.3f, 3f), Erdbraun);
            rampe.localRotation = Quaternion.Euler(0f, 0f, 25f);
            Oberflaeche(rampe.gameObject, RioMaterial.Holz);

            // Gasse rechts: zwei Waende, 3,5 m auseinander, 8 m hoch (Hall)
            Klotz("Gasse_Wand1", new Vector3(-22f, 4f, 8f), new Vector3(22f, 8f, 0.6f), Putz).gameObject
                .AddComponent<RioOberflaeche>().material = RioMaterial.Stein;
            Klotz("Gasse_Wand2", new Vector3(-22f, 4f, 12.1f), new Vector3(22f, 8f, 0.6f), Putz).gameObject
                .AddComponent<RioOberflaeche>().material = RioMaterial.Stein;

            // Niedriger Durchlass: Decke auf 0,8 m, zum Robben
            Klotz("Durchlass_Decke", new Vector3(6f, 0.95f, 17f), new Vector3(4f, 0.3f, 3f), Erdbraun);
            Klotz("Durchlass_Pfosten1", new Vector3(6f, 0.4f, 15.3f), new Vector3(4f, 0.8f, 0.4f), Erdbraun);
            Klotz("Durchlass_Pfosten2", new Vector3(6f, 0.4f, 18.7f), new Vector3(4f, 0.8f, 0.4f), Erdbraun);

            Parcours(zurueck);
        }

        /// <summary>
        /// Zielhilfe-Parcours (F8): ein stehender Dummy, drei laufende in
        /// verschiedenen Entfernungen und Tempi, und einer hinter einer
        /// Mauer - auf den darf die Zielhilfe nicht helfen.
        /// </summary>
        void Parcours(Quaternion zurueck)
        {
            var t = transform;
            Vector3 s = ParcoursStand;
            Klotz("Parcours_Stand", new Vector3(s.x, 0.01f, s.z), new Vector3(0.3f, 0.02f, 8f), Sandbeige, false);
            var tafel = new Vector3(s.x + 6f, 1.2f, s.z - 7f);
            Tafel("Parcours_Tafel", "ZIELHILFE  (F6: Aus / Leicht / Normal)", tafel,
                  new Vector3(tafel.x - s.x, 0f, tafel.z - s.z), 0.6f);

            RioDummy.Bauen(t, Punkt(s.x + 10f, s.z - 3f), zurueck, false);              // 10 m, steht
            var gehen = RioDummy.Bauen(t, Punkt(s.x + 12f, s.z + 3f), zurueck, true);    // 12 m, geht
            gehen.tempo = 1.4f;
            gehen.strecke = 8f;
            var rennen = RioDummy.Bauen(t, Punkt(s.x + 25f, s.z), zurueck, true);        // 25 m, rennt
            rennen.tempo = 3.2f;
            rennen.strecke = 8f;
            var weit = RioDummy.Bauen(t, Punkt(s.x + 40f, s.z - 2f), zurueck, true);     // 40 m, laeuft
            weit.tempo = 2.2f;
            weit.strecke = 6f;

            // Mauer mit Dummy dahinter: im Kegel, aber nicht zu sehen
            // (so weit links, dass der gehende Dummy nicht durch die Sichtlinie laeuft)
            Klotz("Parcours_Mauer", new Vector3(s.x + 16f, 1.6f, s.z + 12f), new Vector3(0.6f, 3.2f, 6f), Putz)
                .gameObject.AddComponent<RioOberflaeche>().material = RioMaterial.Stein;
            RioDummy.Bauen(t, Punkt(s.x + 19f, s.z + 13.5f), zurueck, false);
        }

        /// <summary>Schild mit Schrift; blick: in welche Richtung man draufschaut.</summary>
        void Tafel(string name, string text, Vector3 lage, Vector3 blick, float g)
        {
            var dreh = Quaternion.LookRotation(blick.normalized);
            Klotz(name, lage + dreh * new Vector3(0f, 0f, 0.08f), new Vector3(0.62f * text.Length * g * 0.5f, 0.9f * g * 2f, 0.1f),
                  Dunkelgruen).localRotation = dreh;
            var go = new GameObject(name + "_Text");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = lage;
            go.transform.localRotation = dreh;
            var tm = go.AddComponent<TextMesh>();
            var schrift = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (schrift != null)
            {
                tm.font = schrift;
                go.GetComponent<MeshRenderer>().sharedMaterial = schrift.material;
            }
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = 0.1f * g;
            tm.color = Sandbeige;
        }

        /// <summary>Punkt auf dem Plateau: voraus (x) und seitlich (z).</summary>
        Vector3 Punkt(float voraus, float seite) => transform.position + new Vector3(voraus, 0f, seite);

        Transform Klotz(string name, Vector3 lage, Vector3 groesse, Color farbe, bool fest = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = lage;
            go.transform.localScale = groesse;
            if (!fest) Object.Destroy(go.GetComponent<Collider>());
            Faerben(go, farbe);
            return go.transform;
        }

        void Rand(Vector3 lage, Vector3 groesse)
        {
            var go = new GameObject("Rand");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = lage;
            var b = go.AddComponent<BoxCollider>();
            b.size = groesse;
        }

        void Platte(string name, float voraus, float seite, Color farbe, RioMaterial art)
        {
            var p = Klotz(name, new Vector3(voraus, 0.9f, seite), new Vector3(0.12f, 1.8f, 2f), farbe);
            Oberflaeche(p.gameObject, art);
        }

        static void Oberflaeche(GameObject go, RioMaterial art)
        {
            var o = go.GetComponent<RioOberflaeche>();
            if (o == null) o = go.AddComponent<RioOberflaeche>();
            o.material = art;
        }

        void Schild(int meter)
        {
            // Tafel mit der Entfernung, abseits der Bahnen; weiter weg groesser
            float g = Mathf.Max(1f, meter / 200f);
            float hoch = 1.4f * g;
            float mitte = 0.2f + hoch * 0.5f;
            Klotz("Schild" + meter, new Vector3(meter, mitte, -28f), new Vector3(0.1f, hoch, 2.6f * g), Dunkelgruen);
            var text = new GameObject("Text");
            text.transform.SetParent(transform, false);
            text.transform.localPosition = new Vector3(meter - 0.07f, mitte, -28f);
            text.transform.localRotation = Quaternion.LookRotation(Vector3.right);
            var tm = text.AddComponent<TextMesh>();
            var schrift = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (schrift != null)
            {
                tm.font = schrift;
                text.GetComponent<MeshRenderer>().sharedMaterial = schrift.material;
            }
            tm.text = meter + " m";
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = 0.05f * g;
            tm.color = Sandbeige;
        }

        static void Faerben(GameObject go, Color farbe)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            var m = RioKampfMittel.Da;
            if (m != null && m.flach != null) r.sharedMaterial = m.flach;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", farbe);
            block.SetColor("_Color", farbe);
            r.SetPropertyBlock(block);
        }

        void OnDestroy()
        {
            if (_da == this) _da = null;
        }
    }
}
