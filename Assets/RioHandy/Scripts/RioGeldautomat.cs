using System;
using System.Collections.Generic;
using Rio.Inventar;
using Rio.Kampf;
using Rio.Player;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rio.Handy
{
    // +Z is the customer side. The two GLB markers are standing positions.
    [DefaultExecutionOrder(500)]
    public sealed class RioGeldautomat : MonoBehaviour
    {
        public RioAtmDaten daten;
        public Transform klappe, scheine, hand;
        public bool fremd = true;
        public static event Action<int, Vector3> Benutzt; // positive = withdrawal
        static readonly List<RioGeldautomat> alle = new();
        static RioGeldautomat aktiv, prefab;
        static int spieltag, heute;
        static string profil;
        enum Phase { Menue, Bestaetigen, Zaehlen, Ausgabe, Warten, Nehmen, Einzug, Einzahlung }
        Phase phase;
        float start, offen;
        int betrag, kosten;
        Transform spieler, kamera;
        RioLeben leben;
        RioAtmBildschirm ui;
        Vector3 kamOrt;
        Quaternion kamDrehung;
        ThirdPersonCamera folge;
        bool folgen, sichtbar;
        readonly List<Renderer> figurTeile = new();
        readonly List<Renderer> verborgen = new();
        CursorLockMode zeiger;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSpiel()
        {
            alle.Clear();
            aktiv = prefab = null;
            profil = null;
            Benutzt = null;
            SceneManager.sceneLoaded -= Szene;
            SceneManager.sceneLoaded += Szene;
        }

        static void Szene(Scene szene, LoadSceneMode modus)
        {
            foreach (var root in szene.GetRootGameObjects())
            {
                foreach (var haus in root.GetComponentsInChildren<Transform>(true))
                {
                    if (haus.name == "StreamedHouses" && !haus.TryGetComponent<RioAtmQuartiere>(out _))
                        haus.gameObject.AddComponent<RioAtmQuartiere>();
                    else Anker(haus);
                }
            }
        }

        internal static void Anker(Transform punkt)
        {
            string name = punkt.name;
            bool innen = name == "ATM_Innen";
            if (!innen && name != "ATM_Aussen") return;
            if (punkt.GetComponentInChildren<RioGeldautomat>(true) != null) return;
            if (!prefab) prefab = Resources.Load<RioGeldautomat>("Banco/RioGeldautomat");
            if (!prefab) return;
            var atm = Instantiate(prefab, punkt, false);
            atm.fremd = false;
            atm.transform.localPosition = Vector3.back * (innen ? .51f : .52f);
        }

        void OnEnable() => alle.Add(this);
        void OnDisable() { alle.Remove(this); Schliessen(); }
        void OnApplicationPause(bool pause) { if (pause) Schliessen(); }
        void OnApplicationFocus(bool fokus) { if (!fokus) Schliessen(); }

        public static RioGeldautomat Naechster(Vector3 ort)
        {
            if (aktiv || BlockCharacterController.AllesGesperrt || ThirdPersonCamera.BlickGesperrt) return null;
            RioGeldautomat nah = null;
            float best = float.MaxValue;
            foreach (var atm in alle)
            {
                Vector3 p = atm.transform.InverseTransformPoint(ort);
                if (p.z < .05f || p.sqrMagnitude > atm.daten.radius * atm.daten.radius || p.sqrMagnitude >= best) continue;
                best = p.sqrMagnitude;
                nah = atm;
            }
            return nah;
        }

        public void Oeffnen(RioLeben figur)
        {
            var w = RioKampfStatus.Spieler?.Wurzel;
            if (!w || !figur || !figur.Lebt || Naechster(w.position) != this || RioKampfEingabe.Gesperrt) return;
            var cam = Camera.main;
            if (!cam) return;
            spieler = w;
            leben = figur;
            kamera = cam.transform;
            kamOrt = kamera.position;
            kamDrehung = kamera.rotation;
            folge = cam.GetComponent<ThirdPersonCamera>();
            folgen = folge && folge.enabled;
            zeiger = Cursor.lockState;
            sichtbar = Cursor.visible;
            if (!ui) ui = gameObject.AddComponent<RioAtmBildschirm>();
            aktiv = this;
            if (folgen) folge.enabled = false;
            // Keep the player's body out of the close-up, including at the standing marker.
            spieler.GetComponentsInChildren(false, figurTeile);
            foreach (var teil in figurTeile)
            {
                if (teil.forceRenderingOff || teil is ParticleSystemRenderer) continue;
                verborgen.Add(teil);
                teil.forceRenderingOff = true;
            }
            figurTeile.Clear();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ThirdPersonCamera.BlickGesperrt = BlockCharacterController.AllesGesperrt = RioKampfEingabe.Gesperrt = true;
            offen = Time.unscaledTime;
            Wechsel(Phase.Menue);
            ui.Starten(this);
        }

        internal void Schliessen()
        {
            if (aktiv != this) return;
            aktiv = null;
            foreach (var teil in verborgen) if (teil) teil.forceRenderingOff = false;
            verborgen.Clear();
            if (ui) ui.Ende();
            Darstellung(0, 0, 0);
            if (kamera) kamera.SetPositionAndRotation(kamOrt, kamDrehung);
            if (folgen && folge) folge.enabled = true;
            BlockCharacterController.AllesGesperrt = false;
            if (RioHandy.IstOffen || RioBagFenster.IstOffen) return;
            if (!RioKonsum.Aktiv) RioKampfEingabe.Gesperrt = false;
            if (!RioWaffenrad.IstOffen) ThirdPersonCamera.BlickGesperrt = false;
            Cursor.lockState = zeiger;
            Cursor.visible = sichtbar;
        }

        void Wechsel(Phase neu) { phase = neu; start = Time.unscaledTime; }
        static void Tageswechsel()
        {
            if (spieltag == RioUhr.Tag && profil == RioGeld.Profil) return;
            spieltag = RioUhr.Tag;
            profil = RioGeld.Profil;
            heute = 0;
        }

        // Recheck the exact quoted amount at handover. Never silently change a confirmed quote.
        string Fehler()
        {
            Tageswechsel();
            if (betrag == 0 || betrag == int.MinValue) return "Enter a valid amount";
            if (betrag < 0)
            {
                if (RioInventar.Bargeld < -betrag) return "Insufficient funds";
                if ((long)RioGeld.Kontostand - betrag > int.MaxValue) return "Account limit reached";
                return null;
            }
            if ((long)betrag + kosten > RioGeld.Kontostand) return "Insufficient funds";
            if ((long)heute + betrag > daten.tageslimit) return "Daily limit reached";
            if ((long)RioInventar.Bargeld + betrag > RioInventarDaten.Da.bargeldLimit) return "Cash limit reached";
            return null;
        }

        internal void Angebot(int wunsch, bool einzahlen)
        {
            if (phase != Phase.Menue || wunsch <= 0) return;
            int platz = Mathf.Max(0, RioInventarDaten.Da.bargeldLimit - RioInventar.Bargeld);
            betrag = einzahlen ? -wunsch : Mathf.Min(wunsch, platz);
            kosten = !einzahlen && fremd ? Mathf.Max(0, daten.gebuehr) : 0;
            string fehler = betrag == 0 ? "Cash limit reached" : Fehler();
            if (fehler != null) { ui.Menue(fehler); return; }
            Wechsel(Phase.Bestaetigen);
            string frage = (einzahlen ? "Deposit " : "Withdraw ") + RioGeld.Text(Math.Abs(betrag));
            if (!einzahlen && wunsch != betrag) frage += " • Cash limit";
            if (kosten > 0) frage += " • Fee " + RioGeld.Text(kosten);
            ui.Status(frage, "Confirm", Bestaetigen);
        }

        void Bestaetigen()
        {
            if (phase != Phase.Bestaetigen) return;
            string fehler = Fehler();
            if (fehler != null) { Fertig(fehler); return; }
            Wechsel(betrag > 0 ? Phase.Zaehlen : Phase.Einzahlung);
            ui.Status("Counting cash…");
            ui.Ton(1);
        }

        void Nehmen()
        {
            if (phase != Phase.Warten || Time.unscaledTime - start >= daten.warten) return;
            Wechsel(Phase.Nehmen);
            ui.Status("Collecting cash…");
        }

        void Fertig(string text)
        {
            Darstellung(0, 0, 0);
            Wechsel(Phase.Menue);
            ui.Menue(text);
        }

        void Buchen()
        {
            string fehler = Fehler();
            if (fehler != null) { Fertig(fehler); return; }
            bool aus = betrag > 0;
            Wechsel(Phase.Menue);
            if (aus) heute += betrag;
            // The inventory notifies listeners after updating cash. Even if a listener
            // throws, complete the corresponding bank entry within the same frame.
            try { RioInventar.BargeldDazu(betrag); }
            finally { RioGeld.Buchen(-betrag - kosten, aus ? "ATM withdrawal" : "ATM deposit"); }
            string meldung = (aus ? "Collected " : "Deposited ") + RioGeld.Text(Math.Abs(betrag));
            if (aus)
            {
                RioHaptik.Kurz(24);
                string key = profil + "Rio.Banco.CashTip";
                if (!PlayerPrefs.HasKey(key))
                {
                    PlayerPrefs.SetInt(key, 1);
                    meldung = "Cash is lost on death. Your bank balance is safe.";
                }
            }
            if (aktiv == this) Fertig(meldung);
            Benutzt?.Invoke(betrag, transform.position);
        }

        void Darstellung(float auf, float geld, float griff)
        {
            klappe.localPosition = new Vector3(0, .81f + .11f * auf, .081f);
            scheine.gameObject.SetActive(geld > 0);
            scheine.localPosition = new Vector3(0, .81f, -.01f + .22f * geld);
            hand.gameObject.SetActive(griff > 0);
            hand.localPosition = Vector3.Lerp(new Vector3(-.25f, .52f, .56f), new Vector3(-.04f, .807f, .355f), griff);
        }

        static float Anteil(float t, float dauer) => Mathf.SmoothStep(0, 1, t / Mathf.Max(.01f, dauer));

        void LateUpdate()
        {
            if (aktiv != this) return;
            if (!spieler || !leben || !leben.Lebt || !kamera || RioHandy.IstOffen || RioBagFenster.IstOffen ||
                spieler != RioKampfStatus.Spieler?.Wurzel || transform.InverseTransformPoint(spieler.position).sqrMagnitude > daten.radius * daten.radius)
            { Schliessen(); return; }
            float zeit = Time.unscaledTime - offen;
            float f = Anteil(zeit, daten.fahrt);
            Vector3 ort = transform.TransformPoint(.05f, 1.25f, .90f);
            Quaternion ziel = Quaternion.LookRotation(transform.TransformPoint(.05f, 1.04f, .06f) - ort, transform.up);
            kamera.SetPositionAndRotation(Vector3.Lerp(kamOrt, ort, f), Quaternion.Slerp(kamDrehung, ziel, f));
            ui.Eingabe(Anteil(zeit, daten.blende));
            if (aktiv != this) return;
            float t = Time.unscaledTime - start;
            float s = Anteil(t, daten.schieben);
            switch (phase)
            {
                case Phase.Zaehlen:
                    if (t >= daten.zaehlen) { Wechsel(Phase.Ausgabe); ui.Ton(2); }
                    break;
                case Phase.Ausgabe:
                    Darstellung(Mathf.Min(1, s * 4), Mathf.Max(0, (s - .25f) / .75f), 0);
                    if (s >= 1) { Wechsel(Phase.Warten); ui.Status(RioGeld.Text(betrag), "Take cash", Nehmen); }
                    break;
                case Phase.Warten:
                    if (t >= daten.warten) { Wechsel(Phase.Einzug); ui.Status("Retracting cash…"); ui.Ton(2); }
                    break;
                case Phase.Einzug:
                    Darstellung(Mathf.Min(1, (1-s) * 4), Mathf.Max(0, 1 - s * 1.34f), 0);
                    if (s >= 1) Fertig("Cash retracted • No charge");
                    break;
                case Phase.Nehmen:
                    float g = Anteil(t, daten.greifen);
                    Darstellung(1-g*g, 1 + Mathf.Max(0, g-.6f)*2, Mathf.Sin(g*Mathf.PI));
                    if (g >= 1) { ui.Ton(2); Buchen(); }
                    break;
                case Phase.Einzahlung:
                    Darstellung(Mathf.Clamp01(4 * (1-s)), Mathf.Max(0, 1 - s * 1.34f), 0);
                    if (t >= Mathf.Max(daten.zaehlen, daten.schieben)) { ui.Ton(2); Buchen(); }
                    break;
            }
        }
    }

    // StreamedHouses gets new chunk children before their meshes are batched.
    // Wait until LateUpdate so moving pieces never enter the static batch.
    sealed class RioAtmQuartiere : MonoBehaviour
    {
        readonly List<Transform> neu = new();
        readonly List<Transform> knoten = new();
        void OnTransformChildrenChanged()
        {
            if (transform.childCount > 0) neu.Add(transform.GetChild(transform.childCount - 1));
        }
        void LateUpdate()
        {
            foreach (var block in neu)
            {
                if (!block) continue;
                for (int i = 0; i < block.childCount; i++)
                {
                    var haus = block.GetChild(i);
                    if (!haus.name.Contains("19_banco_brasilia")) continue;
                    haus.GetComponentsInChildren(true, knoten);
                    foreach (var k in knoten) RioGeldautomat.Anker(k);
                }
            }
            neu.Clear();
            knoten.Clear();
        }
    }
}
