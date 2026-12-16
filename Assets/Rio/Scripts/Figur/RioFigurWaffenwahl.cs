using System.Collections.Generic;
using Rio.Kampf;
using Rio.Waffenrad;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rio.Figur
{
    /// <summary>
    /// Der Waffen-Controller der Figur: ruestet aus, was im Waffenrad
    /// gewaehlt ist.
    ///
    /// Das Waffenrad (Assets/Rio/Scripts/Waffenrad) kennt die Figur nicht, und die
    /// Waffenskripte der Figur kennen das Rad nicht. Dieses Bauteil sitzt
    /// dazwischen und hoert auf zwei Ereignisse:
    ///
    /// * <see cref="RioWaffenInventar.Gewechselt"/>: eine andere Waffe in
    ///   die Hand. Erst wird die alte weggesteckt (die Waffenebene blendet
    ///   aus, ca. 0,15 s), dann die neue gezogen (ca. 0,15 s); solange
    ///   wird weder geschossen noch geschlagen. Die eingebaute Pistole wird
    ///   gezogen wie bisher; jede andere Waffe kommt als eigenes Modell an
    ///   den rechten Handknochen. Schusswaffen bekommen ihre Werte in
    ///   RioFigurSchuss, Messer und Faust gehen an RioFigurNahkampf.
    /// * <see cref="RioWaffenrad.OffenGeaendert"/>: solange das Rad offen
    ///   ist, drehen Maus und Stick die Kamera nicht, es wird nicht
    ///   geschossen und nicht gezielt (Q blaettert dann im Rad).
    ///
    /// Andersherum: zieht jemand die Waffe mit G, nimmt die Figur die
    /// zuletzt benutzte Schusswaffe; steckt er sie weg, steht im Inventar
    /// die Faust.
    ///
    /// Haltung und Animationen sind fuer alle Schusswaffen die der
    /// Pistole. Fuer Langwaffen ist das ein Platzhalter, bis es eigene
    /// Haltungen gibt.
    ///
    /// Meldet sich als <see cref="RioKampfStatus.Spieler"/> an; daraus
    /// liest das HUD Munition, Streuung und Zielfernrohr.
    ///
    /// Haengt sich beim Spielstart selbst an die Figur des Spielers; keine
    /// Szene muss dafuer angefasst werden. Den Startsatz liest es aus
    /// Resources/RioWaffenStart.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-40)]
    public class RioFigurWaffenwahl : MonoBehaviour, IRioKampfStatus
    {
        public const string StartSatzName = "RioWaffenStart";

        [Tooltip("Startausruestung. Leer: Resources/RioWaffenStart.")]
        public RioWaffenSatz startSatz;

        [Tooltip("Sekunden fuers Wegstecken der alten Waffe.")]
        public float wegsteckDauer = 0.15f;

        [Tooltip("Sekunden fuers Ziehen der neuen Waffe.")]
        public float ziehDauer = 0.15f;

        class Modell
        {
            public GameObject go;
            public Transform muendung;
        }

        RioFigurWaffe _waffe;
        RioFigurSchuss _schuss;
        RioFigurNahkampf _nahkampf;
        Animator _animator;
        RioWaffenInventar _inv;
        Transform _hand;

        readonly Dictionary<RioWaffenDaten, Modell> _modelle = new Dictionary<RioWaffenDaten, Modell>();
        Modell _gezeigt;
        RioWaffenInventar.Eintrag _ausgeruestet, _letzteSchusswaffe, _ziel;
        // Feuermodus je Waffe, wenn umgeschaltet (Auto/Einzel)
        readonly Dictionary<RioWaffenDaten, RioFeuermodus> _modi = new Dictionary<RioWaffenDaten, RioFeuermodus>();
        bool _ruestet, _radOffen, _sperrtBlick;
        int _gemeldetMag = int.MinValue, _gemeldetRes = int.MinValue;

        // Wechsel: 0 nichts, 1 alte wird weggesteckt, 2 neue wird gezogen
        int _phase;
        float _phaseBis;

        bool _imFernrohr;
        RioFigurFernrohr _glas;
        readonly List<Renderer> _versteckt = new List<Renderer>();

        // ------------------------------------------------ selbst anhaengen

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            SceneManager.sceneLoaded -= Geladen;
            SceneManager.sceneLoaded += Geladen;
            Suchen();
        }

        static void Geladen(Scene s, LoadSceneMode m) => Suchen();

        static void Suchen()
        {
            var spieler = FindAnyObjectByType<Rio.Player.BlockCharacterController>();
            if (spieler == null) return;
            if (spieler.GetComponent<RioFigurHaltung>() == null)
                spieler.gameObject.AddComponent<RioFigurHaltung>();
            var waffe = spieler.GetComponentInChildren<RioFigurWaffe>(true);
            if (waffe == null || waffe.GetComponent<RioFigurWaffenwahl>() != null) return;
            waffe.gameObject.AddComponent<RioFigurWaffenwahl>();
        }

        // ------------------------------------------------ Leben

        void Awake()
        {
            _waffe = GetComponent<RioFigurWaffe>();
            _schuss = GetComponent<RioFigurSchuss>();
            _animator = GetComponent<Animator>();
            _inv = GetComponent<RioWaffenInventar>();
            if (_inv == null) _inv = gameObject.AddComponent<RioWaffenInventar>();
            _nahkampf = GetComponent<RioFigurNahkampf>();
            if (_nahkampf == null) _nahkampf = gameObject.AddComponent<RioFigurNahkampf>();
            _glas = GetComponent<RioFigurFernrohr>();
            if (_glas == null) _glas = gameObject.AddComponent<RioFigurFernrohr>();
            // Haltung je Waffe (Haende, Anschlag, Blick) ueber Animation Rigging
            if (GetComponent<RioFigurWaffenRig>() == null) gameObject.AddComponent<RioFigurWaffenRig>();

            // Das alte OnGUI-Fadenkreuz schweigt; das Kampf-HUD zeigt jetzt
            // Fadenkreuz, Treffer und Munition auf einer Leinwand.
            var visier = GetComponent<RioFigurVisier>();
            if (visier != null) visier.enabled = false;
        }

        void Start()
        {
            if (startSatz == null) startSatz = Resources.Load<RioWaffenSatz>(StartSatzName);
            if (startSatz == null || _waffe == null)
            {
                Debug.LogWarning("[Rio] Waffenrad: kein Startsatz (Resources/" + StartSatzName
                               + ") oder keine RioFigurWaffe. Tools → Rio → Waffenrad → "
                               + "Waffen anlegen.", this);
                enabled = false;
                return;
            }

            _inv.Fuellen(startSatz);
            _inv.AlsSpielerMelden();
            _inv.Gewechselt += Wechseln;
            _waffe.GezogenGeaendert += PerTaste;
            RioWaffenrad.OffenGeaendert += RadOffen;
            RioKampfStatus.Spieler = this;

            // War die Pistole schon gezogen, bleibt sie es
            if (_waffe.Gezogen && _inv.Gewaehlt(RioWaffenKlasse.Pistole) != null)
                _inv.Waehlen(RioWaffenKlasse.Pistole);
            else
            {
                Ausruesten(_inv.Aktuell);
                _phase = 0;
            }
        }

        void OnDestroy()
        {
            if (_inv != null) _inv.Gewechselt -= Wechseln;
            if (_waffe != null) _waffe.GezogenGeaendert -= PerTaste;
            RioWaffenrad.OffenGeaendert -= RadOffen;
            if (_sperrtBlick) Rio.Player.ThirdPersonCamera.BlickGesperrt = false;
            if (ReferenceEquals(RioKampfStatus.Spieler, this)) RioKampfStatus.Spieler = null;
            Rio.Player.ThirdPersonCamera.ZielFovFaktor = 1f;
            Rio.Player.ThirdPersonCamera.Bereit = false;
            Rio.Player.BlockCharacterController.ZielTempoFaktor = 1f;
            Rio.Player.BlockCharacterController.WaffenTempoFaktor = 1f;
        }

        void Update()
        {
            // Wechsel weiterschalten
            if (_phase == 1 && Time.time >= _phaseBis)
            {
                Ausruesten(_ziel);
                _phase = 2;
                _phaseBis = Time.time + ziehDauer;
            }
            else if (_phase == 2 && Time.time >= _phaseBis)
            {
                _phase = 0;
            }

            var haltung = RioFigurHaltung.Spieler;
            bool gesperrt = _radOffen || _phase != 0 || (haltung != null && haltung.Wechselt)
                            || RioKugelKamera.Aktiv;
            if (_schuss != null) _schuss.AbzugGesperrt = gesperrt;
            if (_nahkampf != null) _nahkampf.Gesperrt = gesperrt;

            // Zielen per Gamepad oder Touch, nur mit Schusswaffe
            bool schusswaffe = _ausgeruestet != null && _ausgeruestet.daten.IstSchusswaffe;
            _waffe.ZielenExtern = schusswaffe && RioKampfEingabe.ZielenExtern;
            // Mit gezogener Schusswaffe rueckt die Kamera an die Schulter,
            // damit das Fadenkreuz frei liegt
            Rio.Player.ThirdPersonCamera.Bereit = schusswaffe && _waffe.Gezogen;

            Fernrohr(schusswaffe && _ausgeruestet.daten.zielfernrohr && _waffe.Zielt);
            // Wackeln, Atem, Zoomstufen, Fernrohr-Bild
            _glas.Takt(schusswaffe ? _ausgeruestet.daten : null, _imFernrohr);

            // Schulterwechsel (X, rechter Stick, Knopf) und Kugel-Kamera an/aus (K)
            if (RioKampfEingabe.SchulterWechsel && !_radOffen)
                Rio.Player.ThirdPersonCamera.Schulter = Rio.Player.ThirdPersonCamera.Schulter >= 0f ? -1f : 1f;
            if (RioKampfEingabe.KugelKameraSchalter && !_radOffen) RioKugelKamera.Umschalten();

            // Feuermodus Auto/Einzel (B, Knopf MODUS), je Waffe gemerkt
            if (RioKampfEingabe.FeuermodusWechsel && !_radOffen && schusswaffe && _schuss != null
                && _ausgeruestet.daten.modusWechsel)
            {
                _schuss.feuermodus = _schuss.feuermodus == RioFeuermodus.Auto ? RioFeuermodus.Einzel : RioFeuermodus.Auto;
                _modi[_ausgeruestet.daten] = _schuss.feuermodus;
                var klick = RioKampfMittel.Da;
                if (klick != null) RioKlang.Spielen(klick.zoomKlick, transform.position + Vector3.up * 1.5f, 0.5f);
            }

            // Munitionsstand der Waffe in der Hand ins Inventar, nur wenn er sich aendert
            if (_ausgeruestet == null || _schuss == null || !_ausgeruestet.daten.HatMunition) return;
            if (_schuss.Schuesse == _gemeldetMag && _schuss.Reserve == _gemeldetRes) return;
            _gemeldetMag = _schuss.Schuesse;
            _gemeldetRes = _schuss.Reserve;
            _ausgeruestet.magazin = _gemeldetMag;
            _ausgeruestet.reserve = Mathf.Max(0, _gemeldetRes);
        }

        // ------------------------------------------------ Wechsel

        /// <summary>Das Inventar will eine andere Waffe: erst weg, dann ziehen.</summary>
        void Wechseln(RioWaffenInventar.Eintrag e)
        {
            if (e == null || _waffe == null) return;
            _ziel = e;

            bool etwasInDerHand = _ausgeruestet != null && _ausgeruestet.daten.InDerHand && _phase != 1;
            if (!etwasInDerHand)
            {
                Ausruesten(e);
                _phase = 2;
                _phaseBis = Time.time + ziehDauer;
                return;
            }

            // Wegstecken: Waffenebene blendet aus, die Hand geht nach unten
            _ruestet = true;
            if (_schuss != null) _schuss.NachladenAbbrechen();
            if (_nahkampf != null) _nahkampf.Ablegen();
            _waffe.Ziehen(false);
            _ruestet = false;
            _phase = 1;
            _phaseBis = Time.time + wegsteckDauer;
        }

        /// <summary>Die Waffe wirklich in die Hand: Modell, Werte, Haltung.</summary>
        void Ausruesten(RioWaffenInventar.Eintrag e)
        {
            if (e == null || _waffe == null) return;
            _ruestet = true;

            if (_gezeigt != null)
            {
                _gezeigt.go.SetActive(false);
                _gezeigt = null;
            }
            if (_schuss != null) _schuss.NachladenAbbrechen();

            var d = e.daten;
            if (d.IstNahkampf)
            {
                // Messer und Faust: keine Waffenebene, die Arme bleiben frei
                _waffe.Ziehen(false);
                if (d.prefab != null)
                {
                    _gezeigt = ModellHolen(d);
                    if (_gezeigt != null) _gezeigt.go.SetActive(true);
                }
                _nahkampf.Ausruesten(d);
                Rio.Player.ThirdPersonCamera.ZielFovFaktor = 1f;
                Rio.Player.BlockCharacterController.ZielTempoFaktor = 1f;
                Rio.Player.BlockCharacterController.WaffenTempoFaktor = 1f;
            }
            else if (!d.InDerHand)
            {
                _nahkampf.Ablegen();
                _waffe.Ziehen(false);
                Rio.Player.BlockCharacterController.WaffenTempoFaktor = 1f;
            }
            else
            {
                _nahkampf.Ablegen();
                bool eingebaut = !string.IsNullOrEmpty(d.figurTeil);
                _waffe.EigeneTeileZeigen = eingebaut;
                if (!eingebaut)
                {
                    _gezeigt = ModellHolen(d);
                    if (_gezeigt != null) _gezeigt.go.SetActive(true);
                }

                if (_schuss != null) WerteSetzen(d, e);
                Rio.Player.ThirdPersonCamera.ZielFovFaktor = d.zoom;
                Rio.Player.BlockCharacterController.ZielTempoFaktor = d.zielTempo;
                Rio.Player.BlockCharacterController.WaffenTempoFaktor = d.tempoFaktor;
                _waffe.Ziehen(true);
                _letzteSchusswaffe = e;

                var mittel = RioKampfMittel.Da;
                if (mittel != null) RioKlang.Spielen(mittel.ziehen, transform.position + Vector3.up * 1.1f, 0.5f);
            }

            _ausgeruestet = e;
            _ruestet = false;
        }

        void WerteSetzen(RioWaffenDaten d, RioWaffenInventar.Eintrag e)
        {
            var s = _schuss;
            s.daten = d;
            s.ZweibeinAusgeklappt = false;
            s.magazin = Mathf.Max(1, d.magazin);
            s.schaden = d.schaden;
            s.feuermodus = d.modusWechsel && _modi.TryGetValue(d, out var gemerkt) ? gemerkt : d.Modus;
            s.salve = Mathf.Max(1, d.salve);
            s.pellets = Mathf.Max(1, d.pellets);
            s.abfallAb = d.abfallAb;
            s.abfallBis = d.abfallBis;
            s.abfallRest = d.abfallRest;
            s.reichweite = d.reichweite;
            s.schussabstand = d.schussabstand;
            s.streuung = d.streuung;
            s.streuungHuefte = d.streuungHuefte;
            s.streuungZuwachs = d.streuungZuwachs;
            s.streuungMax = d.streuungMax;
            s.streuungLaufen = d.streuungLaufen;
            s.nachladedauer = d.nachladedauer;
            s.rueckstoss = d.rueckstoss;
            s.ton = d.ton;
            s.lautstaerke = d.lautstaerke;
            s.blitzGroesse = d.blitzGroesse;
            s.muendungsfeuer = d.muendungsfeuer;
            s.muendungExtern = _gezeigt != null ? _gezeigt.muendung : null;
            s.Reserve = e.reserve;
            s.MagazinSetzen(e.magazin);
            _gemeldetMag = s.Schuesse;
            _gemeldetRes = s.Reserve;
        }

        /// <summary>Gezogen oder weggesteckt, ohne dass das Inventar es wollte (Taste G).</summary>
        void PerTaste(bool gezogen)
        {
            if (_ruestet || _inv == null || _inv.Aktuell == null) return;

            if (gezogen && !_inv.Aktuell.daten.IstSchusswaffe)
            {
                var ziel = _letzteSchusswaffe ?? ErsteSchusswaffe();
                _ruestet = true;
                _waffe.Ziehen(false);   // erst das Inventar entscheiden lassen
                _ruestet = false;
                if (ziel != null) _inv.Waehlen(ziel);
            }
            else if (!gezogen && _inv.Aktuell.daten.IstSchusswaffe && _inv.Faust != null)
            {
                _inv.Waehlen(_inv.Faust);
            }
        }

        RioWaffenInventar.Eintrag ErsteSchusswaffe()
        {
            for (int k = 0; k < RioWaffenKlassen.Anzahl; k++)
            {
                var e = _inv.Gewaehlt((RioWaffenKlasse)k);
                if (e != null && e.daten.IstSchusswaffe) return e;
            }
            return null;
        }

        void RadOffen(bool offen)
        {
            _radOffen = offen;
            _sperrtBlick = offen;
            Rio.Player.ThirdPersonCamera.BlickGesperrt = offen;
            if (_schuss != null) _schuss.AbzugGesperrt = offen || _phase != 0;
            if (_waffe != null) _waffe.ZielenGesperrt = offen;
        }

        /// <summary>
        /// Im Zielfernrohr verschwindet die eigene Figur. Bei vierfachem Zoom
        /// stuende sonst die Schulter mitten im Bild.
        /// </summary>
        void Fernrohr(bool an)
        {
            if (an == _imFernrohr) return;
            _imFernrohr = an;
            if (an)
            {
                transform.root.GetComponentsInChildren(false, _versteckt);
                for (int i = 0; i < _versteckt.Count; i++) _versteckt[i].forceRenderingOff = true;
            }
            else
            {
                for (int i = 0; i < _versteckt.Count; i++)
                    if (_versteckt[i] != null) _versteckt[i].forceRenderingOff = false;
                _versteckt.Clear();
            }
        }

        // ------------------------------------------------ Zustand fuers HUD

        public Transform Wurzel => transform.root;
        public RioWaffenDaten Waffe => (_phase == 1 ? _ziel : _ausgeruestet)?.daten;
        public RioFeuermodus Feuermodus => _schuss != null ? _schuss.feuermodus : RioFeuermodus.Einzel;
        public bool Schusswaffe => _ausgeruestet != null && _ausgeruestet.daten.IstSchusswaffe && _waffe.Gezogen;
        public bool Nahkampf => _ausgeruestet != null && _ausgeruestet.daten.IstNahkampf;
        public bool Zielt => _waffe != null && _waffe.Zielt;
        public bool ImFernrohr => _imFernrohr;
        public bool Wechselt => _phase != 0;
        /// <summary>Zweite Haelfte des Wechsels: die neue Waffe ist schon in der Hand.</summary>
        public bool Zieht => _phase == 2;
        public int Magazin => _schuss != null ? _schuss.Schuesse : 0;
        public int MagazinGroesse => _schuss != null ? _schuss.magazin : 0;
        public int Reserve => _schuss != null ? _schuss.Reserve : 0;
        public bool Laedt => _schuss != null && _schuss.Laedt;
        public float LadeAnteil => _schuss != null ? _schuss.LadeAnteil : 0f;
        public float Streuung => _schuss != null ? _schuss.AktuelleStreuung : 0f;

        public RioHaltung Haltung => RioFigurHaltung.Spieler != null ? RioFigurHaltung.Spieler.Haltung : RioHaltung.Stehen;
        public float Treffbar => RioFigurHaltung.Spieler != null ? RioFigurHaltung.Spieler.Treffbar : 1f;
        public float KeinPlatzSeit => RioFigurHaltung.Spieler != null ? RioFigurHaltung.Spieler.KeinPlatzSeit : -99f;
        public float Hitze => _schuss != null ? _schuss.Hitze : 0f;
        public bool HatHitze => Schusswaffe && _ausgeruestet.daten.hitzeJeSchuss > 0f;
        public bool Ueberhitzt => _schuss != null && _schuss.Ueberhitzt;
        public float Atem => _glas != null ? _glas.Luft : 1f;
        public bool HatAtem => _glas != null && _glas.Aktiv;
        public bool AtemAn => _glas != null && _glas.Haelt;
        public int ZoomStufe => _glas != null ? _glas.Stufe : 0;
        public int ZoomStufen => Waffe != null && Waffe.zielfernrohr ? Waffe.ZoomAnzahl : 1;

        // ------------------------------------------------ Modelle

        /// <summary>
        /// Das Modell einer Waffe an der Hand, einmal angelegt und danach
        /// nur noch ein- und ausgeblendet.
        /// </summary>
        Modell ModellHolen(RioWaffenDaten d)
        {
            if (_modelle.TryGetValue(d, out var m)) return m;
            if (_hand == null && _animator != null)
                _hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (_hand == null || d.prefab == null) return null;

            var go = Instantiate(d.prefab, _hand, false);
            go.name = "Waffenmodell_" + d.name;
            var t = go.transform;
            t.localPosition = d.griffPosition;
            t.localRotation = Quaternion.Euler(d.griffDrehung);
            t.localScale = Vector3.one * d.griffGroesse;

            // Nur zum Ansehen: keine Hitboxen, die mit der Figur kollidieren
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Transform>(true)) r.gameObject.layer = gameObject.layer;

            var mu = new GameObject("Muendung").transform;
            mu.SetParent(t, false);
            mu.localPosition = d.muendung;

            // Zweibein (MG): aus Code an den Lauf
            if (d.zweibein)
                RioFigurZweibein.Anbauen(go, mu, d.zweibeinGrenze, _schuss);

            go.SetActive(false);
            m = new Modell { go = go, muendung = mu };
            _modelle[d] = m;
            return m;
        }
    }
}
