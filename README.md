# PROJECT RIO

Open-World-Krimi-Sandbox für Mobile, angesiedelt in Rio de Janeiro.
Arbeitsstand: Grundgerüst. Das Spielkonzept liegt in
`GTA Mobile Rio - Spielkonzept (kombiniert).md` auf dem Desktop.

- **Unity 6000.6.10f1**, URP, Zielplattform Android
- **Modus:** erst Solo, Online später
- **Stil:** Low-Mid-Poly, flach schattiert, keine Texturen

## Nach einem frischen Clone

Die Welt und die Spielfigur liegen **nicht** im Repo. Beide entstehen
prozedural aus den Generatoren unter `Assets/Rio/Editor/Basis/`, mit festem
Seed, also jedes Mal identisch. 47 MB Mesh-Assets in der Versionsverwaltung
wären Unsinn, wenn zwei Sekunden Rechenzeit dasselbe liefern.

Deshalb nach dem Clone einmal, in dieser Reihenfolge:

1. **Tools → Rio → Block-Figur bauen**
2. **Tools → Rio → Welt bauen (20 km2)**
3. Szene speichern (Strg+S) als `Assets/Scenes/SampleScene.unity`

Die Reihenfolge ist wichtig: der Weltbau setzt die Figur mitten in die
Stadt, aber nur, wenn es sie schon gibt. Andersherum steht sie auf ihrem
festen Startpunkt (0, 4, −6,5) außerhalb der Stadt, und im Umkreis des
Streamers liegen kaum Häuser. Wer es verkehrt gemacht hat: einfach die
Welt noch einmal bauen.

Die Szene selbst liegt ebenfalls nicht im Repo - sie ist das Ergebnis der
Generatoren, nicht ihre Quelle. Vor dem ersten Bau ist sie leer oder gar
nicht da. Das ist erwartet.

**Zu zweit arbeiten:** siehe `Docs/ZUSAMMENARBEIT.md`.

Beide Generatoren brechen ab, wenn der Play Mode läuft — dort gebaute
Objekte verschwinden beim Stoppen wieder.

## Was wo liegt

Alles Eigene liegt unter `Assets/Rio/`, sortiert nach **Art der Datei**.
In jedem Art-Ordner gibt es einen Unterordner pro Bereich
(Figur, Kampf, Waffenrad, Inventar, Handy, Ui, Heists, Haeuser, Basis, ...).

| Pfad | Inhalt |
|---|---|
| `Assets/Rio/Scripts/<Bereich>/` | Laufzeitcode (C#) |
| `Assets/Rio/Editor/<Bereich>/` | Editor-Werkzeuge (Menü `Tools → Rio → ...`) |
| `Assets/Rio/Modelle/<Bereich>/` | Alle 3D-Objekte (glb/fbx) samt ihrer Paket-JSONs |
| `Assets/Rio/Animationen/<Bereich>/` | Animationen, Mixamo-Clips, `RioFigur.controller` |
| `Assets/Rio/Prefabs/<Bereich>/` | Prefabs (Handy-Apps, Duffelbag, Props) |
| `Assets/Rio/Materialien/<Bereich>/` | Materialien |
| `Assets/Rio/Bilder/<Bereich>/` | Texturen, Icons, Symbole, Kontaktbilder |
| `Assets/Rio/Klaenge/<Bereich>/` | Sounds (Waffen, Schreie, Radio) |
| `Assets/Rio/Daten/<Bereich>/` | ScriptableObject-Daten (Waffen, Kontakte, Shops) |
| `Assets/Rio/Resources/` | Was zur Laufzeit per `Resources.Load` geladen wird |
| `Assets/Rio/Schriften/` | Schriften (Barlow) |
| `Assets/Rio/Generiert/` | Erzeugte Meshes und Hausdaten — nicht im Repo |
| `Docs/` | Übergabe (`UEBERGABE.md`), Zusammenarbeit, Anleitung für Felix, Modell-Anleitungen |
| `Tools/` | Python-Skripte (Kataloge, Karten) und Blender-Skripte für die Figur |

Wichtige Bereiche:

| Pfad | Inhalt |
|---|---|
| `Assets/Rio/Editor/Basis/World/` | Weltgenerator: Kartendaten, Gelände, Hausverteilung, Wahrzeichen |
| `Assets/Rio/Editor/Basis/Player/` | Generator für die Block-Figur |
| `Assets/Rio/Scripts/Basis/Player/` | Steuerung, Kamera, Lauf-Rig |
| `Assets/Rio/Modelle/Haeuser/` | 33 Gebäudemodelle, darunter Stadion, Nachtclub, Juwelier |
| `Assets/Rio/Modelle/Strassen/` | 56 Straßen-, Brücken- und Geländeteile |
| `Assets/Rio/Modelle/Hafen/`, `Strand/`, `Fahrzeuge/` | Hafen-Baukasten, 20 Strandobjekte, Valente GT |
| `Assets/Rio/Modelle/Heists/`, `Kanalisation/` | Casa Império, Megayacht SOBERANA, Maya-Kanalisation |
| `Assets/Rio/Modelle/Online/` | Flughafen, Cristo, Krankenhaus, Militärbasis, Casino, Hochhäuser, Waffen |
| `Assets/Rio/Scripts/Gemeinsam/` | Hitboxen für alle Modelle (`Tools → Rio → Hitboxen einrichten`) |

**Neue Dateien** bitte gleich nach diesem Schema ablegen, also nicht wieder
einen eigenen `Assets/RioXyz/`-Ordner anlegen.

## Wahrzeichen

Die Orte aus der Legende sind keine Klötze mehr, sondern echte Modelle
(`Assets/Rio/Editor/Basis/World/RioWahrzeichen.cs`). Jedes sucht sich beim
Weltbau einen Platz nahe seinem Ort auf der Karte, nimmt seine Fläche aus
der Stadt, ebnet das Gelände ein und wird am Ende mit Hitboxen und Farben
gesetzt. Dazu kommen Hochhäuser, Drughouse, Tuning-Werkstatt, ein
Containerhafen an der Küste und Strandobjekte am Strandbogen. Die Lage
folgt der Whiteboard-Skizze; der große Flughafen liegt wie Santos Dumont
als Halbinsel an Rios Ostküste.

## Stadt und Gang-Viertel

Gebaut wird nur innerhalb der beiden grünen Stadtumrisse der Skizze
(`RioWorldLayout.StadtRioPx` / `StadtNiteroiPx`), dort aber dicht: die
Viertel in `RioDistricts.cs` sind bewusst zu groß und überlappen sich, der
Umriss schneidet sie außen ab. Außerhalb liegt nur freies Land.

**Organisch statt Raster:** Jedes Viertel hat unregelmäßige
Straßenabstände, und einzelne Straßenstücke zwischen zwei Kreuzungen fallen
weg (`RioDistricts.IstStrasse`). Die Blocks sind deshalb ungleich und
verwinkelt. Häuser stehen nicht in Reihe: An jeder Straßenkante wird eines
mit zufälligem Versatz, eigenem Abstand zur Straße und leicht schräg
versucht, danach füllen Hinterhäuser die Blockmitte
(`RioHousePlanner.BlockBebauen`).

**Ein Straßennetz je Insel:** Alle Viertel einer Insel liegen auf demselben
12-m-Raster mit derselben Drehung (`RioDistricts.D`, Rio 8°, Niterói −8°).
An der Naht zwischen zwei Vierteln treffen die Straßen deshalb genau
aufeinander und werden direkt verbunden (`RioStrassenplan.NaehteVerbinden`);
die Ringstraße an einer Naht gehört dem Viertel mit dem kleineren Index.
Rio und Niterói sind jeweils ein zusammenhängendes Netz. Das Log zeigt beim
Weltbau, welche Viertel in welchem Teilnetz liegen.

Die Brücke zwischen den Inseln kommt später als eigenes Modell. Der alte
Brückengenerator (`RioStrassenplan.Bruecke`, mit Zufahrt über
`BrueckeAnbinden`) steht noch im Code, wird aber nicht mehr aufgerufen.
Die Brückenenden aus der Skizze (`RioWorldLayout.BridgePx`) halten die
Wahrzeichen weiter frei.

Die beiden Gang-Viertel (`Kind.Favela`): **Jacarezinho** in Rio zwischen
Zona Oeste und Stadion (mit dem Drughouse) und **Morro do Estado** im Osten
von Niterói. Dort stehen nur arme Häuser, die Gassen sind enger und
brechen öfter ab, und jede Lücke bis den Hang hinauf füllen Favela-Hütten.
Hütten gibt es sonst nirgends.

Die beiden kleinen Flugplätze bekommen später ein eigenes Modell; bis dahin
steht dort nichts.

Die Casa Império (Banco Central) hat drei Untergeschosse und darunter die
Maya-Kanalisation - dort bleibt das Gelände offen. Die abgeriegelte Version
liegt deckungsgleich und abgeschaltet daneben (`RioAbriegelung`).

## Häuser: nah echt, fern Klötze

32.000 Gebäude passen nicht gleichzeitig in den Speicher — alle auf einmal
wären 75 Millionen Dreiecke. Deshalb zwei Darstellungen aus derselben
Platzierungsliste:

- **Fern:** grobe Klötze, nach Chunks von 300 m gruppiert. Stehen immer.
- **Nah:** die echten Modelle, vom `RioHouseStreamer` im Umkreis von 420 m
  erzeugt und darüber hinaus wieder gelöscht. Der zugehörige Fern-Chunk wird
  dabei ausgeblendet, sonst stünde alles doppelt.

Entladen passiert erst 80 m weiter draußen als das Laden, sonst würde ein
Chunk an der Grenze bei jedem Schritt flackern. Pro Frame entstehen höchstens
25 Häuser, damit das Betreten eines Chunks keinen Ruckler gibt. Beide Werte
stehen am `RioHouseStreamer` auf der Weltwurzel.

`RioWorldLayout.cs` ist die Karte als Daten. Alle Koordinaten stehen dort in
Pixeln der Whiteboard-Skizze; wer etwas verschieben will, vergleicht mit der
Skizze, nicht mit Weltkoordinaten.

## Steuerung

WASD laufen · Shift rennen · Leertaste springen · Maus schauen · Escape
gibt den Mauszeiger frei.

## Stand der Welt

Rund 22 km² Land auf 8,2 × 5,6 km, zwei Inseln nach der Skizze: **Rio** im
Westen mit See, Strandbogen und den Morros an der Südküste, **Niterói** im
Osten, verbunden über eine Brücke. Dazu 17 Orte aus der Legende —
Flughäfen, Banken, Krankenhäuser, Stadion, Hafen, Casino, Militärbasis,
Jesus-Statue.

Alles ist Blockout: Lage, Größe und Wege stimmen, die Optik nicht.
