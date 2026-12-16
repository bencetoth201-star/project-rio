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
            ("Marimba", "Klingelton"), ("Glocken", "Klingelton_Glocken"), ("Agogô", "Klingelton_Agogo"),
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
                datei = "TioBeto", name = "Tio Beto", beschreibung = "Onkel, Werkstatt Ilha",
                nummer = "+55 21 9 8412-3307", art = 0,
                hinten = RioHandyFarben.Hex(0x2E5E3E), haut = RioHandyFarben.Hex(0xA8714A),
                haar = RioHandyFarben.Hex(0x4A4440), hemd = RioHandyFarben.Hex(0x5A3E2B),
                verlauf = new[] { "Junge, die Werkstatt braucht dich Montag früh.", "> Bin da, Tio.",
                                  "Und bring den Schlüssel vom Valente mit." },
                anruf = new[] { "Alô? Ah, du bist's.", "> Alles gut bei dir?",
                                "Viel Arbeit. Der Valente steht wieder hier, Getriebe.",
                                "Komm vorbei, wenn du Zeit hast. Und pass auf dich auf." },
                eingehend = new[] { "Hör zu, ich hab was gehört.", "Da fragen Leute nach dir. Unten am Hafen.",
                                    "> Wer?", "Weiß ich nicht. Halt dich heute Nacht da fern." },
            },
            new KontaktVorlage
            {
                datei = "Luana", name = "Luana", beschreibung = "Freundin, Copacabana",
                nummer = "+55 21 9 9730-1145", art = 1,
                hinten = RioHandyFarben.Hex(0x5A3E2B), haut = RioHandyFarben.Hex(0x7A4B2E),
                haar = RioHandyFarben.Hex(0x1E1714), hemd = RioHandyFarben.Hex(0xD8C3A0),
                verlauf = new[] { "Kommst du heute an den Strand?", "> Später, muss noch was erledigen.",
                                  "Immer dasselbe mit dir..." },
                anruf = new[] { "Oi! Endlich rufst du mal an.", "> Hatte viel um die Ohren.",
                                "Das sagst du jedes Mal.", "Heute Abend Lapa? Die anderen kommen auch." },
                eingehend = new[] { "Wo steckst du? Wir warten am Posto 6.", "> Bin gleich da.",
                                    "Beeil dich, die Sonne geht gleich unter." },
            },
            new KontaktVorlage
            {
                datei = "Dente", name = "Dente", beschreibung = "Kontakt, Jacarezinho",
                nummer = "+55 21 9 6650-0912", art = 2,
                hinten = RioHandyFarben.Hex(0x8A6242), haut = RioHandyFarben.Hex(0x93603D),
                haar = RioHandyFarben.Hex(0x2E5E3E), hemd = RioHandyFarben.Hex(0x1F3A2B),
                verlauf = new[] { "Hab einen Job für dich. Gutes Geld.", "> Was für ein Job?",
                                  "Nicht am Telefon. Ruf an, wenn du so weit bist." },
                anruf = new[] { "Ja?", "> Ich bin's. Wegen dem Job.", "Gut. Morgen, wenn es dunkel ist.",
                                "Ich schick dir den Ort. Komm allein." },
                eingehend = new[] { "Planänderung.", "Treffpunkt ist jetzt am Hafen, Lagerhalle drei.",
                                    "> Verstanden.", "Und lass das Handy aus, wenn du da bist." },
            },
            // Dezember: Kontakte mit Faehigkeiten (Arzt, Anwalt); Hacker ist Dente, Fahrer Tio Beto
            new KontaktVorlage
            {
                datei = "Helena", name = "Dra. Helena", beschreibung = "Ärztin, Botafogo",
                nummer = "+55 21 9 7781-2290", art = 1,
                hinten = RioHandyFarben.Hex(0x1F3A2B), haut = RioHandyFarben.Hex(0xC08A62),
                haar = RioHandyFarben.Hex(0x3A2418), hemd = RioHandyFarben.Hex(0xF4EAD6),
                verlauf = new[] { "Wenn wieder was ist: ruf an, nicht ins Krankenhaus.", "> Danke, Doutora.",
                                  "Und bar, wie immer." },
                anruf = new[] { "Praxis Helena.", "> Ich bin's.", "Bist du verletzt?",
                                "Wenn ja, nutz das Profil im Handy. Ich komme." },
                eingehend = new[] { "Ich hab gehört, es gab Ärger in Lapa.", "> Alles gut.",
                                    "Gut. Ich hab meine Tasche trotzdem gepackt." },
            },
            new KontaktVorlage
            {
                datei = "Saulo", name = "Dr. Saulo", beschreibung = "Anwalt, Centro",
                nummer = "+55 21 9 3304-8817", art = 0,
                hinten = RioHandyFarben.Hex(0x332820), haut = RioHandyFarben.Hex(0xB98159),
                haar = RioHandyFarben.Hex(0x9A9A96), hemd = RioHandyFarben.Hex(0x13261C),
                verlauf = new[] { "Meine Karte, falls die Polizei fragt.", "> Hoffentlich nie.",
                                  "Das sagen alle meine Mandanten." },
                anruf = new[] { "Kanzlei Saulo, bom dia.", "> Ich brauch vielleicht Hilfe.",
                                "Mit der Polizei? Dann rede mit niemandem außer mir." },
                eingehend = new[] { "Ein Freund bei der Polizei sagt, sie suchen jemanden wie dich.",
                                    "> Was soll ich tun?", "Ruhig bleiben. Und mich bezahlen." },
            },
        };

        /// <summary>Testnachrichten fuer die Debug-Taste: Kontakt (Index) und Text.</summary>
        public static readonly (int kontakt, string text)[] TestNachrichten =
        {
            (0, "Vergiss nicht: Montag, sieben Uhr."),
            (1, "Hast du meine Sonnenbrille gesehen?"),
            (2, "Bist du in der Nähe vom Hafen?"),
            (1, "Der Sonnenuntergang heute! Wo bist du?"),
            (2, "Die Sache steigt bald. Halt dich bereit."),
            (0, "Ruf mal deine Mãe an, sie macht sich Sorgen."),
        };

        /// <summary>Schnellantworten im Chat und was der Kontakt darauf schreibt.</summary>
        public static readonly string[] Antworten = { "Ok", "Bin unterwegs", "Später" };
        public static readonly string[] Rueckantworten = { "Gut.", "Alles klar, bis gleich.", "Wie immer..." };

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
