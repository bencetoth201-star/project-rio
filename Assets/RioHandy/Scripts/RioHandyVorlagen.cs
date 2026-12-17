using System;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Die Ausgangsdaten des Handys: Apps, Platzhalter-Kontakte mit Chat
    /// und Anrufen, Testnachrichten, Schnellantworten. Der Editor
    /// (Tools → Rio → Handy → Alles einrichten) macht daraus Assets;
    /// danach gelten die Assets, nicht mehr diese Tabelle.
    ///
    /// Alle Namen und Texte sind erfunden und Platzhalter.
    /// </summary>
    public static class RioHandyVorlagen
    {
        // ------------------------------------------------ Formen

        // Die Bilder sind so gross, dass sie auf dem Telefon (Leinwand-Faktor
        // 1,2 bis 1,8) kaum hochgezogen werden: sonst werden die Ecken weich.
        // Radien bis RundRadius kommen aus „Rund", groessere aus „RundGross".
        public const int RundPx = 128, RundRadius = 44;
        public const int KleinPx = 48, KleinRadius = 12;
        public const int GrossPx = 256, GrossRadius = 100;
        public const int RandPx = 96, RandRadius = 26, RandDicke = 4;
        public const int SchattenPx = 160, SchattenRadius = 60, SchattenWeich = 30;

        /// <summary>Helle Holzkante aussen am Gehaeuse (Ring).</summary>
        public const int KantePx = 216, KanteRadius = 100, KanteDicke = 5;

        /// <summary>Dunkelgruene Blende zwischen Gehaeuse und Display (Ring, deckt den Rand des Displays).</summary>
        public const int BlendePx = 144, BlendeRadius = 64, BlendeDicke = 9;

        // ------------------------------------------------ Hintergruende und Klingeltoene

        /// <summary>Namen der Hintergruende (Einstellungen-App); 0 ist das Bild „Hintergrund".</summary>
        public static readonly string[] Hintergruende = { "Abend", "Nacht", "Wald", "Erde" };

        /// <summary>Klingeltoene: Anzeige und Datei (Klaenge/*.wav); 0 ist „Klingelton".</summary>
        public static readonly (string name, string datei)[] Klingeltoene =
        {
            ("Marimba", "Klingelton"), ("Bells", "Klingelton_Glocken"), ("Agogô", "Klingelton_Agogo"),
        };

        // ------------------------------------------------ Apps

        public struct AppVorlage
        {
            public string name, symbol;
            public Color farbe, zeichen;
            public Func<RioHandyBau, RioHandyApp> bauen;
        }

        public static readonly AppVorlage[] Apps =
        {
            new AppVorlage { name = "Kontakte", symbol = "App_Kontakte", farbe = RioHandyFarben.Hex(0x5A3E2B), zeichen = RioHandyFarben.SandHell, bauen = RioAppKontakte.Bauen },
            new AppVorlage { name = "Nachrichten", symbol = "App_Nachrichten", farbe = RioHandyFarben.Hex(0x4F8A57), zeichen = RioHandyFarben.SandHell, bauen = RioAppNachrichten.Bauen },
            new AppVorlage { name = "Kamera", symbol = "App_Kamera", farbe = RioHandyFarben.Hex(0x2A211B), zeichen = RioHandyFarben.Sand, bauen = RioAppKamera.Bauen },
            new AppVorlage { name = "Galerie", symbol = "App_Galerie", farbe = RioHandyFarben.Hex(0x3E6B48), zeichen = RioHandyFarben.SandHell, bauen = RioAppGalerie.Bauen },
            new AppVorlage { name = "Bank", symbol = "App_Bank", farbe = RioHandyFarben.Hex(0xC9A86E), zeichen = RioHandyFarben.Dunkelgruen, bauen = RioAppBank.Bauen },
            // Karte wieder da (Dezember): zeigt eigene Haeuser und Treffpunkte der Shop-Apps (RioKartenMarker)
            new AppVorlage { name = "Karte", symbol = "App_Karte", farbe = RioHandyFarben.Hex(0x2E5E3E), zeichen = RioHandyFarben.Sand, bauen = RioAppKarte.Bauen },
            new AppVorlage { name = "Einstellungen", symbol = "App_Einstellungen", farbe = RioHandyFarben.Hex(0x7A5A40), zeichen = RioHandyFarben.SandHell, bauen = RioAppEinstellungen.Bauen },
        };

        /// <summary>
        /// Vorerst weggelassen: fliegen beim Einrichten auch aus
        /// RioHandyMittel, ihr Prefab wird geloescht. Der Code bleibt.
        /// Die Karte war es seit 06.12. (Bence); seit den Shop-Apps (Dezember)
        /// ist sie wieder dabei, weil Haeuser und Treffpunkte als Marker auf
        /// ihr stehen. Wieder weg: oben die Zeile „Karte" streichen und hier
        /// "Karte" eintragen.
        /// </summary>
        public static readonly string[] Weggelassen = { };

        /// <summary>Baut eine App ohne Prefab (Notfall), nach Namen.</summary>
        public static RioHandyApp AppBauen(string name, RioHandyBau b)
        {
            foreach (var a in Apps) if (a.name == name) return a.bauen(b);
            return null;
        }

        // ------------------------------------------------ Kontakte

        public struct KontaktVorlage
        {
            public string datei, name, beschreibung, nummer;
            public int art;
            public Color hinten, haut, haar, hemd;
            /// <summary>Zeilen, "> " vorn heisst: vom Spieler.</summary>
            public string[] verlauf, anruf, eingehend;
        }

        public static readonly KontaktVorlage[] Kontakte =
        {
            new KontaktVorlage
            {
                datei = "TioBeto", name = "Tio Beto", beschreibung = "Uncle, Ilha garage",
                nummer = "+55 21 9 8412-3307", art = 0,
                hinten = RioHandyFarben.Hex(0x2E5E3E), haut = RioHandyFarben.Hex(0xA8714A),
                haar = RioHandyFarben.Hex(0x4A4440), hemd = RioHandyFarben.Hex(0x5A3E2B),
                verlauf = new[] { "Kid, the garage needs you Monday morning.", "> I'll be there, Tio.",
                                  "And bring the Valente's key." },
                anruf = new[] { "Alô? Ah, it's you.", "> You doing okay?",
                                "Lots of work. The Valente is back again. Gearbox.",
                                "Drop by when you have time. And take care of yourself." },
                eingehend = new[] { "Listen, I heard something.", "People are asking about you. Down at the harbor.",
                                    "> Who?", "No idea. Stay away from there tonight." },
            },
            new KontaktVorlage
            {
                datei = "Luana", name = "Luana", beschreibung = "Friend, Copacabana",
                nummer = "+55 21 9 9730-1145", art = 1,
                hinten = RioHandyFarben.Hex(0x5A3E2B), haut = RioHandyFarben.Hex(0x7A4B2E),
                haar = RioHandyFarben.Hex(0x1E1714), hemd = RioHandyFarben.Hex(0xD8C3A0),
                verlauf = new[] { "Coming to the beach today?", "> Later, got something to take care of.",
                                  "Always the same with you..." },
                anruf = new[] { "Oi! Finally you call.", "> Had a lot going on.",
                                "You say that every time.", "Lapa tonight? The others are coming too." },
                eingehend = new[] { "Where are you? We're waiting at Posto 6.", "> Almost there.",
                                    "Hurry up, the sun is about to set." },
            },
            new KontaktVorlage
            {
                datei = "Dente", name = "Dente", beschreibung = "Contact, Jacarezinho",
                nummer = "+55 21 9 6650-0912", art = 2,
                hinten = RioHandyFarben.Hex(0x8A6242), haut = RioHandyFarben.Hex(0x93603D),
                haar = RioHandyFarben.Hex(0x2E5E3E), hemd = RioHandyFarben.Hex(0x1F3A2B),
                verlauf = new[] { "Got a job for you. Good money.", "> What kind of job?",
                                  "Not in writing. Call me when you're ready." },
                anruf = new[] { "Yeah?", "> It's me. About the job.", "Good. Tomorrow, after dark.",
                                "I'll send you the place. Come alone." },
                eingehend = new[] { "Change of plans.", "Meeting point is now at the harbor, warehouse three.",
                                    "> Got it.", "And keep your phone off when you're there." },
            },
            // Dezember: Kontakte mit Faehigkeiten (Arzt, Anwalt); Hacker ist Dente, Fahrer Tio Beto
            new KontaktVorlage
            {
                datei = "Helena", name = "Dra. Helena", beschreibung = "Doctor, Botafogo",
                nummer = "+55 21 9 7781-2290", art = 1,
                hinten = RioHandyFarben.Hex(0x1F3A2B), haut = RioHandyFarben.Hex(0xC08A62),
                haar = RioHandyFarben.Hex(0x3A2418), hemd = RioHandyFarben.Hex(0xF4EAD6),
                verlauf = new[] { "If anything happens again: call me, no hospital.", "> Thanks, Doutora.",
                                  "And cash, as always." },
                anruf = new[] { "Helena's practice.", "> It's me.", "Are you hurt?",
                                "If you are, use my contact in your phone. I'll come." },
                eingehend = new[] { "I heard there was trouble in Lapa.", "> All good.",
                                    "Good. I packed my bag anyway." },
            },
            new KontaktVorlage
            {
                datei = "Saulo", name = "Dr. Saulo", beschreibung = "Lawyer, Centro",
                nummer = "+55 21 9 3304-8817", art = 0,
                hinten = RioHandyFarben.Hex(0x332820), haut = RioHandyFarben.Hex(0xB98159),
                haar = RioHandyFarben.Hex(0x9A9A96), hemd = RioHandyFarben.Hex(0x13261C),
                verlauf = new[] { "My card, in case the police ask.", "> Hopefully never.",
                                  "All my clients say that." },
                anruf = new[] { "Saulo Law Office, bom dia.", "> I might need help.",
                                "With the police? Then talk to nobody but me." },
                eingehend = new[] { "A friend on the force says they're looking for someone like you.",
                                    "> What should I do?", "Stay calm. And pay me." },
            },
        };

        /// <summary>Testnachrichten fuer die Debug-Taste: Kontakt (Index) und Text.</summary>
        public static readonly (int kontakt, string text)[] TestNachrichten =
        {
            (0, "Don't forget: Monday, seven o'clock."),
            (1, "Have you seen my sunglasses?"),
            (2, "Are you near the harbor?"),
            (1, "That sunset today! Where are you?"),
            (2, "It goes down soon. Be ready."),
            (0, "Call your mãe, she's worried."),
        };

        /// <summary>Schnellantworten im Chat und was der Kontakt darauf schreibt.</summary>
        public static readonly string[] Antworten = { "Ok", "On my way", "Later" };
        public static readonly string[] Rueckantworten = { "Good.", "Alright, see you soon.", "As always..." };

        // ------------------------------------------------ Bauen

        /// <summary>Kontakt mit beiden Dialogen, im Speicher.</summary>
        public static RioKontakt KontaktBauen(KontaktVorlage v, Sprite bild, out RioDialog anruf, out RioDialog eingehend)
        {
            anruf = DialogBauen(v.anruf);
            anruf.name = v.datei + "_Anruf";
            eingehend = DialogBauen(v.eingehend);
            eingehend.name = v.datei + "_Eingehend";
            var k = ScriptableObject.CreateInstance<RioKontakt>();
            k.name = v.datei;
            k.anzeigeName = v.name;
            k.beschreibung = v.beschreibung;
            k.nummer = v.nummer;
            k.bild = bild;
            k.farbe = v.hinten;
            k.anrufDialog = anruf;
            k.eingehenderDialog = eingehend;
            k.verlauf = new RioKontakt.Zeile[v.verlauf.Length];
            for (int i = 0; i < v.verlauf.Length; i++)
            {
                bool ich = v.verlauf[i].StartsWith("> ");
                k.verlauf[i] = new RioKontakt.Zeile { ich = ich, text = ich ? v.verlauf[i].Substring(2) : v.verlauf[i] };
            }
            k.istPlatzhalter = true;
            return k;
        }

        static RioDialog DialogBauen(string[] zeilen)
        {
            var d = ScriptableObject.CreateInstance<RioDialog>();
            d.zeilen = new RioDialog.Zeile[zeilen.Length];
            for (int i = 0; i < zeilen.Length; i++)
            {
                bool ich = zeilen[i].StartsWith("> ");
                d.zeilen[i] = new RioDialog.Zeile { ich = ich, text = ich ? zeilen[i].Substring(2) : zeilen[i] };
            }
            return d;
        }

        public static Texture2D PortraetRechnen(KontaktVorlage v, int groesse = 128) =>
            RioHandyErzeugen.Portraet(groesse, v.art, v.hinten, v.haut, v.haar, v.hemd);

        /// <summary>Sprite aus einem Bild; mit Rand zum Strecken.</summary>
        public static Sprite Bild(Texture2D tex, string name, float rand = 0f)
        {
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                                  SpriteMeshType.FullRect, new Vector4(rand, rand, rand, rand));
            s.name = name;
            tex.name = name;
            return s;
        }

        /// <summary>Alles im Speicher, wenn das Asset fehlt. Apps dann ohne Prefab.</summary>
        public static RioHandyMittel Notfall()
        {
            var m = ScriptableObject.CreateInstance<RioHandyMittel>();
            m.name = "RioHandyMittel (im Spiel gerechnet)";
            m.rund = Bild(RioHandyErzeugen.Rund(RundPx, RundRadius), "Rund", RundRadius + 2);
            m.rundKlein = Bild(RioHandyErzeugen.Rund(KleinPx, KleinRadius), "RundKlein", KleinRadius + 2);
            m.rundGross = Bild(RioHandyErzeugen.Rund(GrossPx, GrossRadius), "RundGross", GrossRadius + 2);
            m.rundRand = Bild(RioHandyErzeugen.RundRand(RandPx, RandRadius, RandDicke), "RundRand", RandRadius + 4);
            m.kante = Bild(RioHandyErzeugen.RundRand(KantePx, KanteRadius, KanteDicke), "Kante", KanteRadius + 4);
            m.blende = Bild(RioHandyErzeugen.RundRand(BlendePx, BlendeRadius, BlendeDicke), "Blende", BlendeRadius + 4);
            m.kreis = Bild(RioHandyErzeugen.Glyphe(128, p => p.magnitude - 63f), "Kreis");
            m.schatten = Bild(RioHandyErzeugen.Schatten(SchattenPx, SchattenRadius, SchattenWeich), "Schatten",
                              SchattenRadius + SchattenWeich);
            m.hintergrund = RioHandyErzeugen.Hintergrund(512, 1024);
            m.hintergrundUnscharf = RioHandyErzeugen.Unscharf(m.hintergrund, 4, 4, 3, 0.82f);
            // Im Notfall nur der erste Hintergrund und der erste Klingelton (spart Rechenzeit)
            m.hintergruende = new[] { m.hintergrund };
            m.hintergruendeUnscharf = new[] { m.hintergrundUnscharf };
            m.symbole = new Sprite[RioHandyErzeugen.Symbole.Length];
            for (int i = 0; i < m.symbole.Length; i++)
                m.symbole[i] = Bild(RioHandyErzeugen.Glyphe(128, RioHandyErzeugen.Symbole[i].form), RioHandyErzeugen.Symbole[i].name);
            m.apps = new RioHandyMittel.App[Apps.Length];
            for (int i = 0; i < Apps.Length; i++)
                m.apps[i] = new RioHandyMittel.App
                {
                    name = Apps[i].name, symbol = m.Symbol(Apps[i].symbol), farbe = Apps[i].farbe, zeichen = Apps[i].zeichen,
                };
            m.kontakte = new RioKontakt[Kontakte.Length];
            for (int i = 0; i < Kontakte.Length; i++)
                m.kontakte[i] = KontaktBauen(Kontakte[i], Bild(PortraetRechnen(Kontakte[i]), Kontakte[i].datei), out _, out _);
            m.oeffnen = RioHandyErzeugen.Klang("Oeffnen");
            m.schliessen = RioHandyErzeugen.Klang("Schliessen");
            m.tippen = RioHandyErzeugen.Klang("Tippen");
            m.nachricht = RioHandyErzeugen.Klang("Nachricht");
            m.klingelton = RioHandyErzeugen.Klang("Klingelton");
            m.klingeltoene = new[] { m.klingelton };
            m.waehlen = RioHandyErzeugen.Klang("Waehlen");
            m.ausloeser = RioHandyErzeugen.Klang("Ausloeser");
            m.auflegen = RioHandyErzeugen.Klang("Auflegen");
            m.wegpunkt = RioHandyErzeugen.Klang("Wegpunkt");
            return m;
        }
    }
}
