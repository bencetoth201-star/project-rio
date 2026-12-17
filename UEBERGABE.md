# Übergabe — Stand und nächste Schritte

Für die nächste Sitzung. Projekt: **PROJECT RIO**, Open-World-Krimi-Sandbox
für Mobile, Rio de Janeiro, Unity 6000.6.10f1, URP, Android, Solo zuerst.

Das Spielkonzept liegt als `GTA Mobile Rio - Spielkonzept (kombiniert).md`
auf dem Desktop im Ordner `GTA6 MOBILE`.

---

## In einem Satz

Die Welt entsteht komplett prozedural aus Daten; nichts davon liegt im Repo.
Das Straßennetz wird **erst als Graph geplant** und danach in Kacheln
übersetzt — nicht umgekehrt. Das ist der Kern von allem, was hier steht.

## Wie man anfängt

```powershell
cd "C:\dev\PROJECT RIO"
```

Unity öffnen, dann im Menü:

1. **Tools → Rio → Plan exportieren (2D)** — rechnet Gelände und Stadtplan,
   schreibt `Screenshots/rio_plan.txt`. Dauert ~20 s, baut nichts in 3D.
2. `python -I Tools/stadtplan_zeichnen.py` — macht daraus
   `Screenshots/RIO_STADTPLAN.png`.
3. **Tools → Rio → Block-Figur bauen** — legt die Spielfigur an.
4. **Tools → Rio → Welt bauen (20 km2)** — baut die 3D-Welt und setzt die
   Figur nach Centro. Dauert ~20 s. Erst die Figur, dann die Welt -
   andersherum bleibt die Figur auf ihrem festen Startpunkt ausserhalb der
   Stadt.

Beide Generatoren brechen ab, wenn der Play Mode läuft.

**Wichtige Falle:** Unity liest Dateien, die von außen geschrieben werden,
bei unfokussiertem Editor **nicht** von selbst neu ein. Vor dem
Neukompilieren braucht es

```
unity command script eval --code 'UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceUpdate); return "ok";'
```

sonst läuft stillschweigend der alte Stand weiter.

---

## Aufbau

| Datei | Rolle |
|---|---|
| `RioWorldLayout.cs` | Die Karte als Daten — Küstenlinien, Berge, See, Strand, Orte. Alle Koordinaten in **Pixeln der Whiteboard-Skizze**, `MetersPerPixel = 8`. |
| `RioDistricts.cs` | 17 benannte Viertel als Ellipsen mit eigener Ausrichtung, plus die Liste, welche verbunden sind. |
| `RioWorldTerrain.cs` | Höhenfeld, **12-m-Raster**. Dazu die Stempel-Schnittstelle, über die die Stadt ihre Höhen anmeldet. |
| `RioModelCatalog.cs` | **Automatisch erzeugt** von `Tools/katalog_erzeugen.py` aus `strassen.json`. 28 Gebäude + 55 Straßen-, Brücken- und Geländeteile mit Lot, Höhe, Anschlussmaske und **allen Ankern in Unity-Koordinaten**. |
| `RioStrassenplan.cs` | Der Netzplaner: Viertelraster als Graph, Avenidas, Schnellstraßen, Brücke, Höhenausgleich, Kachelauswahl. |
| `RioStrassennetz.cs` | Die **Messung**: baut aus den Ankern den Graphen der wirklich zusammenhängenden Kacheln und zählt offene Enden und Teilnetze. |
| `RioHousePlanner.cs` | Belegungsraster und Häuser. Setzt keine Straßen mehr. |
| `RioHouseBaker.cs` | Macht aus den Platzierungen die Streamer-Daten und die Fern-Klötze. |
| `RioWorldBuilder.cs` | Ruft alles in der richtigen Reihenfolge auf und baut Gelände, Wasser und Wahrzeichen. |
| `RioHouseStreamer.cs` | Lädt echte Modelle um den Spieler, Klötze in der Ferne. |

### Vier Dinge, die man wissen muss

**Die Reihenfolge ist der Kern.** Erst plant die Stadt, dann legt sie ihre
Höhen fest, dann meldet sie die Flächen beim Gelände an, und **erst dann**
wird das Geländenetz gebaut. Vorher stand das Gelände fest, bevor die erste
Kachel gesetzt war — daher die schwebenden Objekte.

**glTFast spiegelt beim Import die X-Achse.** Ein Anschluss, der in der
glTF-Datei nach Osten zeigt, liegt in Unity im Westen. Der erzeugte Katalog
steht bereits in Unity-Koordinaten — nicht nochmal umrechnen.

**Unity dreht im Uhrzeigersinn.** `RioDistricts.ToWorld` benutzte die übliche
mathematische 2D-Drehung, die andersherum dreht. Kachelraster und
Kacheldrehung liefen dadurch gegeneinander; in einem um 26 Grad gedrehten
Viertel lagen benachbarte Anschlüsse bis zu 10 m auseinander. Wer die
Funktion anfasst, muss sie und `ToLocal` gegenseitig invers halten.

**Das Belegungsraster prüft gedrehte Rechtecke exakt** und zieht sich beim
Prüfen um `Einzug` nach innen zurück, damit zwei aneinanderstoßende Kacheln
sich nicht gegenseitig für belegt halten.

---

## Wie man Qualität misst

Nicht nach Augenmaß. Jeder Lauf schreibt zwei Zeilen ins Log:

```
[Rio] Strassenplan: ... 0 Stufen ohne Kachel ...
[Rio] Strassennetz: ... offene Enden ... Teilnetze ...
```

* **Offene Enden** — Anschlüsse ohne Partner. Jeder davon ist eine Straße,
  die im Nichts aufhört.
* **Teilnetze** — Zusammenhangskomponenten. Zwischen zwei Teilnetzen kann man
  nicht fahren.
* **Stufen ohne Kachel** — Höhenwechsel ohne Steigungskachel. Jeder davon ist
  ein Bruch in der Fahrbahn.
* **Größter Überstand über Gelände** — wie weit die Fahrbahn über dem Boden
  schwebt oder darin versinkt.

Zum Vergleich der Stand, bevor daran gearbeitet wurde: 15.012 Kacheln in
**12.924 Teilnetzen** mit **31.031 offenen Enden**. Das Netz war Staub,
obwohl es auf der Karte wie ein Netz aussah.

---

## Stand

Rund 15.000 Straßenkacheln, 9.400 Häuser, 9.700 Favela-Hütten, 1.080 Blocks
auf 22 km². Gelände 642.000 Dreiecke.

| Maß | Wert |
|---|---|
| Offene Enden | **unter 50** |
| Teilnetze | **rund 20** |
| Stufen ohne Steigungskachel | **0** |
| Größter Überstand über Gelände | **0,94 m** |
| Größter Knick an einer Fuge | **1,1 Grad** |
| Brücke nach Niterói | durchgehend, 132 Teile auf echten Pfeilern |

### Was als Nächstes dran ist, in dieser Reihenfolge

1. **Schnellstraßenring.** Der einzige Teil, der nicht läuft. Von 7
   Abschnitten schließt 1. Der Ring wird deshalb komplett verworfen —
   `SchnellVerworfen` im Log — damit keine breite Fahrbahn im Feld endet.
   Die Mechanik steht (`Ring`, `RampenKandidaten`, `Abschnitt`), es fehlt der
   Suche die Trefferquote über 1–2 km. Ansätze: mehr Startrampen probieren
   statt nur der besten, Zwischenziele auf halber Strecke setzen, oder den
   Ring in kürzere Abschnitte mit mehr Auffahrten zerlegen.
2. **Die 9 nicht geschlossenen Avenida-Strecken** (von 23). Gleiche Ursache,
   gleiche Hebel.
3. **Stützmauern an den Terrassenkanten.** Die Höhen stehen auf einem
   1,5-m-Raster; wo zwei Terrassen aneinanderstoßen, gehört eine Mauer hin
   (Modelle 51, 28, 29) oder eine Böschung (32). Im Moment läuft das Gelände
   dort weich durch, was die 0,94 m Überstand erklärt.
4. **Favela-Wege**: Becos, Escadarias und Hangstraßen gibt es als Modelle,
   werden aber nicht benutzt. Die Hütten stehen ohne Erschließung da.
5. **Tunnel durch die Morros.** `20_tunnel` und `34_tunnel_mitte` liegen
   bereit, werden aber nicht gesetzt.
6. **Zu viel leeres Land** zwischen den Vierteln.
7. **Darstellung**: 33.000 Objekte mit je ~16 Materialslots ergeben über
   200.000 Renderer. Daran erstickt die Bildrate, nicht an den Dreiecken.
   Der Fix ist GPU-Instancing. Platzierung und Darstellung sind dafür schon
   getrennt. Dazu kommen 642.000 Dreiecke Gelände — für Mobile zu viel, das
   Raster müsste außerhalb der Stadt gröber werden.

---

## Modelle

**28 Gebäude**: Barraco bis Mansão Joatinga, dazu Torre Centro (139 m),
Edifício 70er (118 m), Igreja, Lagerhalle, drei Eckgebäude, Praça, Parque.
Bank und Tankstelle haben Ankerpunkte (Tresor, Kasse, Zapfsäule), die zur
Heist-Leiter aus dem Konzept passen.

**55 Straßen-, Brücken- und Geländeteile**: Rua und Avenida in allen
Varianten, Bögen mit 15 und 30 Grad, Kreisverkehr, Copacabana-Promenade,
Beco, Escadaria, Hangstraße, Viadukt, Tunnel mit Mittelstück, Serpentinen,
sanfte Steigung, komplette Brücke mit stapelbaren Pfeilern, Schnellstraße mit
Bögen, Auf- und Abfahrt und Viadukt, Stützmauern in 2/4/8 m mit Abschlüssen
und Böschung. Die Beschreibung aller Teile liegt in
`Assets/RioStrassen/ANLEITUNG_STRASSEN.md`.

**Farbsystem**: Materialien `slot_*` werden pro Haus nach einem Seed
umgefärbt. Die Favela-Reihe allein hat 2,1 Millionen Kombinationen.

## Spielfigur (Bence)

Stand 04.12.2026. Figur, Textur und alle Animationen entstehen aus Code in
`Tools/blender/`; nichts davon ist von Hand modelliert.

### Bauen

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python "C:\dev\PROJECT RIO\Tools\blender\figur_animationen.py"
```

Schreibt `Assets/RioFigur/Modelle/figur.fbx` und `figur_textur.png`. Danach
in Unity: FBX neu importieren (ForceUpdate) und **Tools → Rio →
Figur-Controller bauen**. Der Controller muss neu, sobald sich Länge oder
Name eines Clips ändert.

| Datei | Rolle |
|---|---|
| `Tools/blender/vorlage/charakterblatt.webp` | **Die Vorlage.** Die Figur soll ihr 1:1 entsprechen, ohne eigene Zutaten. |
| `figur_masse.py` | Alle Maße. Skelett-Gelenke nicht anfassen, nur Hüllmaße. |
| `figur_bauen.py` | Körper, Hemd, Shorts, Kopf, Hände, Skelett (21 Knochen inkl. Zehen), Häutung. |
| `figur_textur.py` | Textur-Atlas 1024²: Hibiskus-Hemd, Shorts mit Streifen/Dreck/Löchern, Gesicht, Farbfelder. Ein Material für alles. |
| `figur_haare.py` | Frisuren und Bärte als Varianten am Kopfknochen; Standard ist `Haar_Wuschel`. |
| `figur_bewegung.py` | **Alle Animationen**, Bild für Bild gerechnet: Bein-IK, Abrollen über Ferse/Ballen, Hüfte als Welle. |
| `figur_animationen.py` | Rahmen: baut alles, rechnet die Animationen, exportiert. |
| `Assets/RioFigur/Editor/RioFigurImport.cs` | Import: Atlas aufs Material, Schleifen, Wurzelbewegung in die Pose backen, enge Kompression (0,1°). |
| `Assets/RioFigur/Editor/RioFigurController.cs` | Baut den Animator-Controller aus den Clips in `figur.fbx` und hängt FussIK und Feder an die Figur. |
| `Assets/RioFigur/Scripts/RioFigurAnimator.cs` | Füttert den Controller: Tempo, Schrittrate, Anlaufen/Anhalten auf dem Schritt, Landung, Kurvenneigung, Pausen. |
| `Assets/RioFigur/Scripts/RioFigurFussIK.cs` | Füße auf den echten Boden (zwei Strahlen je Bild), Becken mit, Neigung und Landefedern übers Becken. |
| `Assets/RioFigur/Scripts/RioFigurFeder.cs` | Hemdsaum schwingt nach (drei Federknochen, Fahrtwind). |
| `Assets/_Project/Scripts/Player/BlockCharacterController.cs` | Beschleunigen/Bremsen statt Sofort-Tempo, träger drehen im Sprint, Anhalten auf vorgegebenem Weg. |

### Animationen

Eigene statt Mixamo (die Mixamo-Dateien liegen noch in
`Assets/RioFigur/Animationen/Mixamo/`, werden aber nicht benutzt). Die
**Waffen-Animationen sind abgenommen — nicht mehr ändern.** Gehen und
Sprinten wurden am 04.12. überarbeitet und abgenommen.

Gemessen im Play Mode mit dem echten Controller (tiefste Ecke über Boden,
Hub der Hüfte):

| | Boden | Hüfte |
|---|---|---|
| Stehen | −0,2 cm | — |
| Gehen 1,70 m/s | −0,9 cm | 2,7 cm, max. 7,5 m/s² |
| Sprinten 4,40 m/s | −1,1 cm | 4,2 cm, max. 13,7 m/s² |
| Ducken / Hockengang | −0,2 / −0,5 cm | — |
| Zielen | Zielneigung korrigiert nur 2,7° | — |

**Tempo an drei Stellen gleich halten:** `figur_bewegung.py` (gehen,
sprinten, hockengang), `RioFigurController` (Schwellen) und
`BlockCharacterController` (walkSpeed usw.). Sonst rutschen die Füße.
Achtung: die Szene speichert walkSpeed & Co. selbst und überstimmt die
Werte im Skript. Seit 07.12. stehen die Clip-Tempi als Konstanten in
`RioFigurAnimator` (TempoSchlendern/Gehen/Rennen/Sprint), und die
Schrittrate rechnet von dort aus; siehe „Movement“ weiter unten.

#### Übergänge (seit 04.12. abends)

Neue Clips: **Schlendern** (0,85 m/s, im Laufen-Baum unter Gehen),
**Anlaufen** (erster Schritt aus dem Stand), **Abbremsen** (letzter
Schritt bis zum Stand), **LandenLeicht/LandenSchwer** (nach Fallhöhe
gemischt), drei Pausen im Stehen (**StehenUmschauen, StehenGewicht,
StehenStrecken**, alle 8–15 s, nur ohne gezogene Waffe). Anlaufen,
Abbremsen, Landen und die Pausen werden gespiegelt, je nachdem, welcher
Fuß dran ist.

So hält die Figur an: Taste los → die Steuerung hält Gehtempo, bis der
nächste Fuß aufsetzt (`SchrittAbwarten`) → `RioFigurAnimator` erkennt den
Fersenauftritt am Laufzyklus, startet Abbremsen und ruft
`Anhalten(Bremsweg)` → die Steuerung bremst gleichmäßig auf genau diesem
Weg. Darum steht der Fuß dabei still.

**Diese Zahlen sind gekoppelt** — ändert man eine, muss die andere mit:

| Wert | Python (`figur_bewegung.py`) | C# |
|---|---|---|
| Anfahren 6 m/s² | `ANLAUF_BESCHLEUNIGUNG` | `BlockCharacterController.beschleunigung` |
| Bremsweg 0,322 m | ergibt sich in `Abbremsen`, Blender gibt ihn aus | `RioFigurAnimator.Bremsweg` |
| Schlendern 0,85 m/s | `schlendern()` | `RioFigurAnimator.TempoSchlendern`, `RioFigurController` |

Blender druckt am Ende des Baus „Kennzahlen“: Bremsweg, Anlauf-Weg, und
ob ein Standfuß sein Ziel verfehlt. Alles außer dem Bremsweg muss 0 sein.

Gemessen im Play Mode mit einer Messfahrt (Tasten simuliert, 18 s:
Anlaufen, Gehen, Anhalten, Sprint, Kurve, Sprung, Sprung im Gehen),
Rutschen des Fußballens, solange er am Boden ist:

| | vorher | jetzt |
|---|---|---|
| Gehen, je Bodenkontakt | 4–5 cm vor, 6–7 cm seitlich | 0,3–0,8 cm vor, 0 seitlich |
| Sprinten, je Bodenkontakt | 4–5 cm vor, 4–6 cm seitlich | 0,3–1,3 cm vor, 0 seitlich |
| Gehen / Sprinten, Median | 0,185 / 0,34 m/s | 0,02 / 0,05 m/s |
| Abbremsen / Landen / Stehen, Median | — | 0,02 / 0,00 / 0,00 m/s |

Zwei alte Fehler, beide in `figur_bewegung.py`:

* Seitlich: der Standfuß lief entlang seiner nach außen gedrehten
  Richtung statt gerade nach hinten (`Gang.fuss`).
* Nach vorn: mit gehobener Ferse kippte der Fuß um einen Punkt am Boden
  statt um das Gelenk zur Zehe, das 4,45 cm höher liegt
  (`knoechel_bei`, `BALLEN_HOCH`). Beim Abrollen wanderte das Gelenk
  dadurch 2,6 cm vor und 0,9 cm runter; beim Sprint, der ganz auf dem
  Ballen läuft, während des ganzen Bodenkontakts.

Im Generator selbst steht der Ballen jetzt über den ganzen Bodenkontakt
still (gemessen mit 200 Bildern je Zyklus). Was im Spiel bleibt, ist das
Abheben und Aufsetzen. Waffen-Clips sind davon nicht berührt: dort stehen
die Füße flach, und für flache Füße rechnet `knoechel_bei` wie vorher.
Kurvenneigung im Sprint bis 9°, im Gehen 2°.

Die Haare schwingen absichtlich nicht mit: jede Frisur bräuchte dafür ein
eigenes gehäutetes Netz, also einen SkinnedMeshRenderer mehr je Passant.
Für Android zu teuer, siehe `RioFigurFeder`.

### Testen

* **Flugmodus**: Taste **F** im Play Mode (Leertaste hoch, Strg runter,
  Shift schnell). Hängt sich nur im Editor und in Entwicklungs-Builds an.
* Messen statt schauen: Skripte für Bodenkontakt und Hüftverlauf lagen im
  Scratchpad der Sitzung; das Prinzip: im Play Mode `RioFigurAnimator` und
  `BlockCharacterController` abschalten, Parameter setzen, `animator.Update`
  von Hand weiterschalten, mit `BakeMesh` die tiefste Ecke messen.
* **Play Mode läuft nicht weiter, solange Unity keinen Fokus hat** —
  vorher `unity command editor focus`.
* Simulierte Tasten (`InputSystem.QueueStateEvent`) kommen nur an, solange
  die Game-Ansicht den Fokus hat. Ein Testtreiber setzt deshalb für die
  Dauer des Tests `InputSystem.settings.editorInputBehaviorInPlayMode =
  AllDeviceInputAlwaysGoesToGameView` und `backgroundBehavior =
  IgnoreFocus` und stellt beides danach zurück. Und: ein Testobjekt nur im
  laufenden Play Mode anlegen (vorher `Application.isPlaying` prüfen), sonst
  landet es in der Szene und startet bei jedem Play mit.
* Neue Skriptdateien kompiliert Unity erst nach `AssetDatabase.Refresh`.

### Offen

1. Im Anschlag laufen die Beine bei seitwärts/rückwärts trotzdem vorwärts
   (die Grundebene kennt keine Richtung). Bewusst verschoben.
2. Touch-Steuerung fehlt; Laufen und Flugmodus gehen nur mit Tastatur oder
   Gamepad. Bewusst zurückgestellt, bis das Spiel steht. Eine fertige,
   am Tablet getestete Fassung liegt bei Bence im Git-Stash
   „Touch-Steuerung 04.12.“, die Anleitung dazu im Stash in
   `TOUCH_STEUERUNG.md`.
3. Fadenkreuz ist noch `OnGUI`, für Mobile gehört es auf ein Canvas.
4. Beim Nachladen bleibt das Magazin in der Waffe (nur die Hand bewegt sich).
5. Sprung und Landung laufen im Spiel (Messfahrt), aber noch nicht mit
   eigenen Augen auf dem Telefon angesehen.
6. Beim Abheben streift die Zehenspitze im Gehen noch etwa 4 cm knapp
   (unter 6 mm) über den Boden, bevor sie frei ist. Sie berührt ihn
   nicht; wer mehr Abstand will, hebt den Schwung in `Gang.fuss` früher an.
7. Die Figur schwebt 3 cm über dem Boden (Skin des CharacterControllers).
   FussIK setzt die Füße trotzdem auf den echten Boden.
8. Auf der Stelle drehen hat keinen eigenen Clip; die Füße drehen mit.
9. In scharfen Sprintkurven verliert der CharacterController kurz den
   Boden, die Figur zeigt dann einen Bruchteil einer Sekunde „Springen“.

## Waffenrad (Bence)

Stand 04.12.2026, erste Fassung. Im Editor mit Tastatur, Gamepad und
simuliertem Touch getestet, **auf dem Handy noch nicht** (kein Gerät
angeschlossen). Ein APK der SampleScene baut fehlerfrei (IL2CPP, ARM64,
95 MB, rund 9 Minuten) nach `Builds/PROJECT_RIO_Waffenrad.apk`.

Achtung beim Bauen: der Build schreibt nebenbei in fünf Einstellungsdateien
(`Mobile_RPAsset`, `UniversalRenderPipelineGlobalSettings`,
`GraphicsSettings`, `ProjectSettings`, `UnityConnectSettings` — dort
schaltet er sogar Unity Connect ein). Das ist kein Teil der Arbeit; vor dem
Commit mit `git checkout --` zurücksetzen.

### Bedienung

| | Öffnen | Wählen | Blättern in der Klasse | Bestätigen |
|---|---|---|---|---|
| Tastatur/Maus | Tab halten | Maus schieben | Mausrad oder Q/E | Tab loslassen |
| Gamepad | LB halten | rechter Stick | Steuerkreuz links/rechts | LB loslassen |
| Touch | Waffenknopf oben rechts halten | Finger wischen | zweiter Finger auf ‹ › | Finger heben |

Kurz tippen (unter 0,18 s) wechselt zur zuletzt benutzten Waffe. Solange
das Rad offen ist: Zeitlupe 0,3×, Welt unscharf und abgedunkelt, Kamera,
Abzug und Zielen gesperrt. Graue Felder (nicht im Besitz) lassen sich
nicht wählen. **Faust** heißt: Waffe weg. **G** zieht wie bisher, und zwar
die zuletzt benutzte Schusswaffe.

### Aufbau

Eigenes Modul in `Assets/RioWaffenrad/`, Namensraum `Rio.Waffenrad`. Es
kennt die Figur nicht; die Verbindung macht ein Adapter auf Seite der
Figur, über Ereignisse.

| Datei | Rolle |
|---|---|
| `Scripts/RioWaffenDaten.cs` | **Eine Waffe** als ScriptableObject: Name, Bild, Klasse, Munition, Modell, Griff, Mündung, Schusswerte, Platzhalter-Vermerk. |
| `Scripts/RioWaffenSatz.cs` | Startausrüstung: welche Waffen man hat, mit wie viel Munition, und welche grau dastehen. |
| `Scripts/RioWaffenInventar.cs` | Was der Spieler trägt; Ereignis `Gewechselt`. |
| `Scripts/RioWaffenrad.cs` | Das Rad selbst: Oberfläche, Eingabe, Zeitlupe, Unschärfe. Legt sich beim Start selbst an, keine Szene muss angefasst werden. Ereignis `OffenGeaendert`. |
| `Scripts/RioHaptik.cs` | Kurzer Vibrationsimpuls (Android über JNI, Gamepad über Rumble). |
| `Editor/RioWaffenradWerkzeug.cs` | Menüs unter **Tools → Rio → Waffenrad**. |
| `Daten/`, `Icons/`, `Resources/RioWaffenStart.asset` | Die zehn Waffen, ihre Bilder, der Startsatz. |
| `Assets/RioFigur/Scripts/RioFigurWaffenwahl.cs` | **Adapter**: hört auf beide Ereignisse, legt das Modell an den rechten Handknochen und gibt `RioFigurSchuss` Werte und Munition der Waffe. |

Keine Allokationen pro Bild (gemessen: 0 Byte über 100 Bilder, Rad zu,
offen mit Stick, offen mit Finger).

### Neue Waffe ohne Code

1. Modell nach `Assets/RioOnline/Modelle/waffen/` legen, aufgebaut wie die
   anderen: Lauf nach +Z, oben +Y, Ursprung am Abzug.
2. Projektfenster → **Create → Rio → Waffe**, Felder ausfüllen (Klasse,
   Munition, Prefab = das Modell).
3. Datei markieren, **Tools → Rio → Waffenrad → Griff und Bild fuer Auswahl
   rechnen**. Das setzt Griff, Mündung und ein Platzhalter-Bild.
4. In `Resources/RioWaffenStart` unter „Waffen“ eintragen (oder unter
   „Noch nicht im Besitz“).

Ein eigenes Bild: ins Feld `icon` ziehen und `iconIstPlatzhalter` aus.
Dann überschreibt es kein Menü mehr. **Tools → Rio → Waffenrad →
Platzhalter auflisten** schreibt in die Konsole, was noch fehlt.

### Platzhalter

* **Alle Bilder.** Aus den Modellen gerechnete Umrisse, Faust und
  Granate von Hand gezeichnet.
* **Haltung:** alle Langwaffen (MP, Gewehr, Schrotflinte,
  Scharfschützengewehr, MG, Raketenwerfer) hängen in der Pistolenhaltung
  an einer Hand. Eigene Haltungen und Animationen fehlen.
* Schwere Pistole: Modell ist die Pistole, 15 % größer.
* ~~Schrotflinte ohne Schrotkugeln, Scharfschützengewehr ohne Zoom, Faust
  ohne Angriff~~ — seit 05.12. erledigt, siehe Abschnitt Kampf.
* Raketenwerfer: ein Strahl, keine Rakete, keine Explosion.
* Granate: kein Modell, kein Wurf, nicht im Startsatz (Feld grau).

### Annahmen, bitte bestätigen

1. Modul heißt `RioWaffenrad` statt „WeaponWheel“, wie der Rest des
   Projekts auf Deutsch.
2. Faust = keine Waffe in der Hand.
3. Die Zeitlupe gilt für alles (`Time.timeScale`), auch für Passanten und
   Physik. Der Ton wird nicht verlangsamt.
4. Der Waffenknopf hat seinen eigenen Platz oben rechts. Kommt die
   Touch-Steuerung aus dem Stash zurück, muss deren Knopf „WAFFE“ weg
   oder auf das Rad umgestellt werden, sonst gibt es zwei.
5. Blättern mit Q: solange das Rad offen ist, zielt Q nicht.

### Eingriffe in bestehende Skripte

Alle nur zusätzlich; ohne Waffenrad verhält sich alles wie vorher.

| Datei | Was dazukam |
|---|---|
| `RioFigurWaffe.cs` | `EigeneTeileZeigen` (eingebaute Pistole ein/aus), `ZielenGesperrt`, Ereignis `GezogenGeaendert`. |
| `RioFigurSchuss.cs` | `automatisch` (Dauerfeuer), `muendungExtern`, `Reserve` (−1 = unbegrenzt wie bisher), `AbzugGesperrt`, `MagazinSetzen`, `NachladenAbbrechen`. |
| `RioFigurVisier.cs` | Munitionsanzeige zeigt die Reserve, wenn es eine gibt. |
| `Assets/_Project/Scripts/Player/ThirdPersonCamera.cs` | `BlickGesperrt` (gemeinsamer Ordner, **Felix Bescheid geben**). |

## Kampf (Bence)

Stand 05.12.2026, MVP. Im Editor im Play Mode getestet — mit simuliertem
Gamepad, Touch und Tastatur, gemessen statt geschätzt (Tabelle unten).
**Auf dem Handy noch nicht.** Baut auf Waffenrad, Waffendaten und dem
Pistolen-System auf; nichts davon ist ersetzt.

### Ausprobieren

1. Einmal **Tools → Rio → Kampf → Alles einrichten** (ist schon gelaufen;
   nur nach Änderungen an den Vorlagen nötig). Legt Bilder, Töne,
   Materialien, das Messer und `Resources/RioKampfMittel` an, ergänzt das
   Messer im Startsatz und setzt die Kampfwerte aller Waffen.
2. Play, **F7**: vor der Figur steht ein Schießstand. Noch einmal F7 baut
   ihn ab. Geht nur im Editor und in Entwicklungs-Builds.
3. Waffe über das Rad wählen, schießen, schlagen.

Der Schießstand, in Blickrichtung der Figur:

| Abstand | Was | Wofür |
|---|---|---|
| 2 m, weit links und rechts | zwei Dummys | Messer, Faust |
| 8 m | Zielscheibe | Pistole, Schrot |
| 12 m | zwei Dummys | Zonen (Kopf, Brust, Beine) |
| 16–18 m | Zielscheibe, davor ein Dummy, der quer läuft | Mitziehen, Salve |
| 35 m | Zielscheibe und Dummy | Gewehr, Schrot-Abfall |
| 60 m | Zielscheibe und Dummy | Scharfschütze |

Verdeckt ein Haus ein fernes Ziel, rückt es zur Mitte und dann in
5-m-Schritten näher (höchstens bis 20 m). Dummys haben 100 Lebenspunkte,
Scheiben 150; beide stehen nach 2–3 s wieder auf. Die Lebensleiste hängt
darüber. Der innere Kreis einer Scheibe zählt als Kopf.

### Steuerung

| | Feuer / Schlag | Zielen | Nachladen |
|---|---|---|---|
| Maus/Tastatur | linke Maustaste (Zeiger gefangen) | rechte Maustaste oder Q halten | R |
| Gamepad | RT | LT | X |
| Touch | FEUER / SCHLAG unten rechts | ZIELEN (schaltet um) | LADEN |

* Messer und Faust: jedes Tippen ist der nächste Schlag der Combo (3
  Schläge, der letzte macht ×1,25). Faust **halten** (ab 0,28 s) = schwerer
  Schlag.
* **F6** schaltet die Zielhilfe durch: Aus, Leicht, Normal (bleibt
  gespeichert). Mit der Maus ist sie aus. Mehr unter „Zielhilfe
  (Aim-Assist)“.
* Leeres Magazin lädt nach 0,25 s von selbst nach.

### Was fertig ist

* **Zentrales Waffen-System:** `RioFigurWaffenwahl` rüstet aus, was im
  Rad gewählt ist: Modell an den Handknochen, Haltung über die
  Waffen-Ebenen des Animators, alle Werte aus `RioWaffenDaten`. Wechsel:
  0,15 s wegstecken + 0,15 s ziehen, Abzug und Schläge solange gesperrt.
* **Schaden:** Interface `IVerwundbar`, Trefferzonen über
  `RioTrefferzone` am Collider: Kopf ×2, Körper ×1, Glieder ×0,7.
  `RioLeben` ist die fertige Umsetzung für Dummys, Scheiben und später
  NPCs.
* **Schusswaffen:** Hitscan vom Kamerazentrum, Mündungsfeuer am Lauf.
  Feuermodi Einzel, Auto, Salve. Schrot: 8 Kugeln mit Streuung und
  Schadensabfall auf Distanz (Abfall gibt es auch bei den anderen Waffen,
  nur weiter draußen). Zielen: Zoom, weniger Streuung, langsamer gehen.
  Scharfschütze mit Fernrohr-Bild; die eigene Figur wird darin
  ausgeblendet. Rückstoß als Kamera-Ruck, der sich weich zurückstellt.
  Streuung wächst im Dauerfeuer und beim Laufen.
* **Kamera aus der Hüfte:** mit gezogener Schusswaffe rückt die Kamera ein
  Stück an die Schulter. Vorher lag das Fadenkreuz genau auf dem
  Hinterkopf der Figur.
* **Feedback:** Funken und Staub am Einschlag, Einschusslöcher (die
  letzten 64), Treffermarker im Fadenkreuz (Kopf größer mit Ring, tödlich
  mit Erdbraun-Rand), Treffer- und Kopftreffer-Ton, Haptik am Handy und
  Rumble am Pad.
* **Zielhilfe** (`RioZielhilfe`): seit 05.12. ausgebaut, siehe
  „Zielhilfe (Aim-Assist)“. Scheiben zieht sie nicht an.
* **Messer:** Combo aus zwei Hieben und einem Stich, kleiner Schritt nach
  vorn, Ausrichten auf das nächste Ziel (jetzt über die Zielhilfe: 2 m, 70°),
  Hitstop 50 ms, Ton, Haptik.
* **Faust:** seit 08.12. mit eigenen Clips: Jab links, Cross rechts,
  Haken links; schwerer Schlag beim Halten. Treffer im Bild der vollen
  Streckung per Animation Event (siehe „Zielen, Nahkampf, HUD und
  Handy-Feinschliff“). Wenig Schaden, Gegner taumeln; der schwere stößt
  sie zurück. Hitstop 30 ms, beim schweren 70 ms.
* **HUD** in den Rio-Farben: Fadenkreuz (Lücke wächst mit der Streuung),
  Fernrohr, Touch-Knöpfe. Die Tafel mit Waffe und Munition oben rechts
  (Magazin pulsiert, Ladebalken, „Nachladen“) ist seit 08.12. **aus**
  (`RioKampfHUD.zeigeMunition`); Munition, Nachladen und Hitze laufen
  weiter, „Keine Munition“ kommt dann als Meldung in der Mitte.

Gemessen im Editor:

| Prüfung | Ergebnis |
|---|---|
| Zonen | Pistole (24): Kopf 48, Körper 24. MP (14) am Bein: 9,8 |
| Schrot | 8 Kugeln; 10,8 je Kugel auf 8 m, 1,7 auf 35 m |
| Sturmgewehr | Salve von genau 3 Schuss |
| MP | rund 13 Schuss/s; Streuung 2,8° → 4,6° nach 0,8 s Dauerfeuer |
| Scharfschütze | Zoom auf 22 % (FOV 13°), Figur ausgeblendet |
| Wechsel | 0,3 s, Abzug in der Zeit gesperrt; bei offenem Rad ebenso |
| Messer | 34 / 34 / 42,5, Schritt nach vorn, Hitstop |
| Faust | 8 / 8 / 10, schwer 22 mit Taumeln und Rückstoß |
| Zielhilfe | neu gemessen, siehe „Zielhilfe (Aim-Assist)“ |
| Touch | FEUER schießt, ZIELEN schaltet um, LADEN lädt |
| Speicher | **0 Byte je Schuss** (MP 20 Schuss, Schrot mit Löchern), 0 Byte je Bild für HUD und Zielhilfe |

### Aufbau

Eigenes Modul `Assets/RioKampf/`, Namensraum `Rio.Kampf`. Die Seite der
Figur bleibt in `Assets/RioFigur/`.

| Datei | Rolle |
|---|---|
| `Scripts/IVerwundbar.cs` | Interface, Zonen, `RioTreffer`, `RioKampfRegeln` (Faktoren, `Austeilen`, Ereignis `Getroffen`). |
| `Scripts/RioTrefferzone.cs` | Zone an einem Collider. |
| `Scripts/RioLeben.cs` | Lebenspunkte, Taumeln, Ereignisse; Liste `Alle` für Zielhilfe und Nahkampf. |
| `Scripts/RioKampfEingabe.cs` | Feuer/Zielen/Nachladen aus Maus, Pad und Touch, einmal je Bild gelesen. |
| `Scripts/RioKampfStatus.cs` | Was das HUD über den Spieler wissen muss (Interface). |
| `Scripts/RioKampfHUD.cs` | Fadenkreuz, Treffermarker, Munition, Fernrohr, Touch-Knöpfe. Legt sich selbst an. |
| `Scripts/RioZielhilfe.cs` | Zielhilfe. |
| `Scripts/RioTrefferEffekte.cs` | Funken, Staub, Splitter, Blut, Rauch, Löcher: fünf Partikelsysteme, `Emit` statt Instanzen. |
| `Scripts/RioKlang.cs` | 20 AudioSources im Pool. |
| `Scripts/RioHitstop.cs` | Kurzer Treffer-Stopp über `Time.timeScale`; verträgt sich mit der Zeitlupe des Rads. |
| `Scripts/RioKampfMittel.cs` | Asset in `Resources/`: Materialien, Bilder, Töne, Dummy-Modell. |
| `Scripts/RioSchiessstand.cs`, `RioDummy.cs`, `RioZielscheibe.cs`, `RioLebensleiste.cs` | Testbereich. |
| `Editor/RioKampfWerkzeug.cs` | Menüs unter **Tools → Rio → Kampf**. |
| `Assets/RioFigur/Scripts/RioFigurWaffenwahl.cs` | Das zentrale Waffen-System (siehe oben). |
| `Assets/RioFigur/Scripts/RioFigurSchuss.cs` | Schießen: Strahl, Zonen, Streuung, Rückstoß, Munition. |
| `Assets/RioFigur/Scripts/RioFigurNahkampf.cs` | Messer und Faust: Combo, Schritt, Ausrichten, Treffer-Check per `OverlapSphere`, Schläge über Hand-IK. |

Eine NPC-Figur wird verwundbar, indem sie `RioLeben` bekommt und an den
Knochen Collider mit `RioTrefferzone` — so wie `RioDummy.ZonenBauen`.

### Werte ändern

Jede Waffe in `Assets/RioWaffenrad/Daten/*.asset`, im Inspector unter
*Schuss*, *Zielen*, *Nahkampf*, *Ton und Bild*. Die Ausgangswerte stehen
als Vorlagen in `RioWaffenradWerkzeug.cs`. **Achtung:** **Tools → Rio →
Kampf → Kampfwerte aus Vorlagen setzen** überschreibt alle Waffen. Wer im
Inspector feinjustiert hat, ändert danach die Vorlage mit oder lässt das
Menü weg.

### Platzhalter

* **Alle Töne** sind aus Code gerechnet (`Assets/RioKampf/Klaenge/`).
  Echte Aufnahmen unter demselben Namen ablegen, oder in die Felder `ton`
  / `trefferTon` der Waffe und in `RioKampfMittel` ziehen.
* **Messer-Modell** aus Code gebaut (Klinge und Griff).
* **Schläge und Ziehen/Wegstecken** laufen über Hand-IK und das Ein- und
  Ausblenden der Waffen-Ebenen, nicht über eigene Clips. Die abgenommenen
  Waffen-Clips sind unverändert.
* Langwaffen weiter in der Pistolenhaltung; keine Deckung, kein Blocken.
* Raketenwerfer: Strahl statt Rakete, keine Explosion. Granate: kein Wurf.
* Dummys: das Figurmodell, einfarbig. Sie schießen nicht zurück.
* Mündungsfeuer: das eingebaute Licht, je Waffe skaliert. Ein eigenes
  Prefab kann ins Feld `muendungsfeuer`.

### Annahmen, bitte bestätigen

1. `IVerwundbar` statt „IDamageable“, wie der Rest auf Deutsch.
2. Mit gezogener Schusswaffe rückt die Kamera zu 60 % an die Schulter
   (`ThirdPersonCamera.bereitAnteil`), damit man aus der Hüfte sieht,
   worauf man schießt.
3. Scharfschütze aus der Hüfte streut 6° — mit Absicht, man soll das
   Fernrohr nehmen.
4. Die Touch-Knöpfe FEUER, ZIELEN, LADEN liegen im Kampf-HUD. Die
   Touch-Steuerung im Stash hat eigene Knöpfe; kommt sie zurück, muss ein
   Satz weg.
5. Zielhilfe voll für Touch, schwächer am Pad, aus mit der Maus (zuletzt
   benutztes Gerät zählt).
6. F1 und F6 bis F10 sind Entwickler-Tasten.

### Eingriffe in bestehende Skripte

| Datei | Was dazukam |
|---|---|
| `RioFigurSchuss.cs` | Kampfwerte, Feuermodi, Kugeln, Abfall, Streuung, Rückstoß, Zonen, Strahl ohne Allokation, Auto-Nachladen. Eingabe über `RioKampfEingabe` (dieselben Tasten). |
| `RioFigurWaffenwahl.cs` | Ist jetzt das zentrale Waffen-System: Wechsel in Phasen, Nahkampf, Fernrohr, Status fürs HUD. Schaltet `RioFigurVisier` ab (das HUD macht jetzt `RioKampfHUD`). |
| `RioFigurWaffe.cs` | `ZielenGesperrt`. |
| `RioWaffenDaten.cs`, `RioWaffenradWerkzeug.cs`, `RioWaffenrad.cs` | Kampffelder, Vorlagen samt Messer, Zeitlupe verträgt Hitstop. |
| `Assets/_Project/Scripts/Player/ThirdPersonCamera.cs` | `ZielFovFaktor` (Zoom), `Verlangsamung` und `Zug` (Zielhilfe), `Rueckstoss()`, `Bereit` (Schulter mit gezogener Waffe). Gemeinsamer Ordner, **Felix Bescheid geben**. Ohne Waffe verhält sie sich wie vorher. |
| `Assets/_Project/Scripts/Player/BlockCharacterController.cs` | `ZielTempoFaktor` (langsamer im Anschlag). Gemeinsamer Ordner, **Felix Bescheid geben**. |

### Offen

* Test auf dem Handy: 60 FPS auf Mittelklasse-Android, Haptik, Touch mit
  echten Fingern.
* Echte Töne, Messer-Modell, Schlag- und Zieh-Animationen,
  Langwaffen-Haltungen.
* NPCs, die zurückschießen (die Treffer-Reaktionen und der Ragdoll der
  Dummys sind seit dem 05.12. da, siehe unten).
* Rakete als Geschoss mit Explosion, Granate.

## Haltungen, MG, Scharfschütze, Spielgefühl (Bence)

Stand 05.12.2026, MVP. Baut auf dem Kampf-System oben auf, ersetzt nichts.
Im Editor im Play Mode getestet, mit simuliertem Gamepad und simulierter
Tastatur, gemessen (Tabelle unten). **Auf dem Handy noch nicht.**

### Ausprobieren

1. Play, **F9**: die Figur steht am Testgelände (noch einmal F9 bringt sie
   zurück). Geht nur im Editor und in Entwicklungs-Builds. Der kleine
   Schießstand von F7 geht weiterhin.
2. Waffe über das Rad wählen: Scharfschützengewehr (Klasse
   Scharfschütze), Maschinengewehr (Klasse **Schwer**, neu im Rad).
3. Hinlegen (Z oder B halten), zielen, schießen.

Das Testgelände liegt auf einem Plateau im Meer nördlich der Stadt
(`RioTestgelaende.Ursprung` = 0, 20, 2620), innerhalb der WorldBounds.
Schussrichtung nach Osten:

| Wo | Was |
|---|---|
| 50, 150, 300, 500 m | je eine Zielscheibe und ein Dummy (ab 300 m zwei), Schild mit der Entfernung, Linien alle 50 m |
| 20 m | ein stehender und ein laufender Dummy |
| 15 m links | vier Platten aus Holz, Metall, Stein, Erde (Effekte je Material) |
| links hinten | Hügel zum Hinlegen |
| rechts hinten | Haus mit Rampe aufs Flachdach |
| links | Gasse aus zwei 8 m hohen Wänden (Hall) |
| vorne rechts | Durchgang mit Decke auf 0,8 m (Aufstehen geht nicht) |

### Steuerung

| | Hocken | Liegen | Atem anhalten | Zoomstufe | Schulter | Kugel-Kamera |
|---|---|---|---|---|---|---|
| Tastatur | C | Z (Leertaste steht auf) | Shift im Anschlag | Mausrad im Anschlag | X | K an/aus |
| Gamepad | B tippen | B halten (A steht auf) | linken Stick drücken | Steuerkreuz hoch | rechten Stick drücken | – |
| Touch | Haltungs-Knopf tippen | Haltungs-Knopf halten | Atem-Knopf halten | Zoom-Knopf | Schulter-Knopf | – |

Aus dem Liegen: tippen geht in die Hocke, halten in den Stand. Halten heißt
ab 0,32 s. Shift ist sonst Sprinten; im Anschlag wird ohnehin nicht
gesprintet.

### Was fertig ist

**Haltungen** (`RioFigurHaltung`)
* Stehen, Hocken, Liegen mit weichen Übergängen: Hinlegen 0,9 s,
  Aufstehen 0,8 s, solange steht die Figur still und schießt nicht.
* Kollider-Höhe und Kamera folgen der Haltung (Kamera in 0,35 s).
* Im Liegen: Robben mit 0,55 m/s, kein Sprinten, Drehen höchstens 55°/s.
  Im Anschlag darf die Kamera nur 38° von der Körperrichtung weg, sonst
  dreht der Körper langsam mit. Blick nach unten 18°, nach oben 30°.
* Aufstehen nur mit Platz über dem Kopf. Sonst „Kein Platz zum Aufstehen“
  im HUD und ein kurzer Ruck am Handy.
* Faktoren je Haltung, weich gemischt:

| | Höhe | Streuung | Rückstoß | Wackeln | Treffbar |
|---|---|---|---|---|---|
| Stehen | 1 | 1 | 1 | 1 | 1 |
| Hocken | 0,58 | 0,7 | 0,75 | 0,5 | 0,75 |
| Liegen | 0,34 | 0,4 | 0,45 | 0,1 | 0,45 |

  `Treffbar` ist für späteren NPC-/Polizei-Beschuss vorbereitet
  (`RioFigurHaltung.Spieler.Treffbar`), wird aber noch von niemandem
  gelesen.

**Maschinengewehr** (neue Waffe, Klasse Schwer)
* Magazin 100, Reserve 200 (höchstens 500), Nachladen 5,5 s, rund
  13 Schuss/s, Schaden 18.
* Stehend: Streuung 1,5° und wächst bis 5°, starker Rückstoß, nur 72 %
  Lauftempo.
* Liegend: **Zweibein** klappt am Modell aus (aus Code gebaut). Streuung
  und Rückstoß dann zusätzlich ×0,3, die Kamera darf nur 28° zur Seite.
* **Hitze**: 1,25 % je Schuss, 22 %/s Abbau. Bei 100 % 2,5 s Pause, das
  HUD blinkt „Überhitzt!“. Der Hitzebalken steht oben rechts (unter der
  Munitionstafel, wenn sie an ist).
* **Leuchtspur** jede 3. bis 5. Kugel.

**Scharfschütze** (`RioFigurFernrohr`, `RioGeschosse`)
* Fernrohr wackelt stehend spürbar (eine Acht plus Rauschen, 0,8°),
  hockend halb so stark, liegend kaum (×0,1).
* Atem anhalten: bis zu 3 s fast ruhig (6 %). Danach wackelt es bis zu
  1,6 s lang 2,2-mal stärker, je länger angehalten, desto länger. Die Luft
  füllt sich in 3 s wieder auf. Neu anhalten geht erst ab 25 % Luft.
  Atembalken unten in der Mitte.
* Zwei Zoomstufen (22 % und 9 % des Sichtfelds), mit Klick.
* Vignette und Tiefenunschärfe am Rand (`RioNachbearbeitung`, eigenes
  Volume). Auf Stufe Hoch Bokeh, auf Mittel Gauß, auf Niedrig keine.
* **Ballistik statt Hitscan**: Die Kugel fliegt mit 820 m/s und fällt.
  Eingeschossen auf 100 m, dort trifft sie die Mitte. Die Leuchtspur zeigt
  die Bahn.
* **Kugel-Kamera** bei Kopfschuss oder Kill ab 80 m: Zeitlupe, die Kamera
  folgt der Kugel und hält kurz am Einschlag. Höchstens alle 6 s.
  Abschaltbar mit K (wird gemerkt) oder in `RioGefuehlWerte`. Ob sie
  kommt, entscheidet die vorausberechnete Bahn.

**Spielgefühl**
* **Kamera**: Schütteln je Schuss und FOV-Stoß je Waffe. Beim Zielen rückt
  die Kamera über die Schulter; mit X bzw. R3 wechselt die Schulter
  (weich in 0,22 s).
* **Treffer**: Marker mit Ton. Der Kill-Marker ist größer, hält länger,
  hat einen Erdbraun-Rand und einen eigenen Ton.
* **Effekte je Material** (`RioOberflaeche`):

  | Material | Effekt |
  |---|---|
  | Metall | Funken |
  | Holz | Splitter |
  | Erde | Brocken und Staub |
  | Glas | Scherben |
  | Stein | Staub mit Splittern |
  | Fleisch | Blut |

  Weiter weg werden die Effekte größer (bis ×3,5 ab 42 m), sonst sieht man
  sie am Handy nicht.
* **Einschusslöcher**: gepoolt, die letzten 64.
* **Dummys**: zucken an der getroffenen Stelle (Feder am Knochen). Beim
  Kill werden sie zum Ragdoll mit 11 Körpern und Gelenken; die Wucht
  hängt vom Schaden ab. Nach dem Aufstehen sind sie wieder animiert.
* **Ton**:
  * Wuchtigere Schüsse mit Tiefbass.
  * Hall je Umgebung (`RioUmgebungsKlang`): 9 Strahlen messen, wie eng es
    ist, und blenden weich zwischen offen und Gasse.
  * Hülsen klimpern.
  * Nachladen in drei Klängen im Takt der Animation: Magazin raus,
    Magazin rein, Verschluss.
* **Mündung**:
  * Licht-Blitz (auf Stufe Niedrig aus).
  * Hülsenauswurf: Messing, beim Schrot rot. Die Hülsen springen und
    bleiben 5 s liegen.
  * Rauch nach Dauerfeuer, beim Überhitzen und nach schweren Einzelschüssen.
* **Zeitlupe beim letzten Kill**: wenn im Umkreis von 80 m niemand mehr
  lebt, 0,7 s auf 30 %.
* **Haptik je Waffe**:

  | Waffe | Vibration je Schuss |
  |---|---|
  | Pistole | kurz, 12 ms |
  | MG | schnell pulsierend, 10 ms je Schuss |
  | Scharfschütze | ein starker Stoß, 70 ms bei voller Stärke |
  | Schrot | 38 ms |

* **HUD im Rio-Look**:
  * Haltungs-Icon oben links: eine Figur, die sich mitbewegt, mit dem
    Wort STEHEN, HOCKEN oder LIEGEN. Seit 08.12. **aus**
    (`RioKampfHUD.zeigeHaltung`), die Haltungen selbst gehen weiter.
  * Hitzebalken fürs MG.
  * Atembalken und Zoomstufe für den Scharfschützen.
  * Meldungen in der Mitte.
  * Vier neue Touch-Knöpfe: Haltung, Schulter, Atem, Zoom.

**Technik**
* Alle Werte in ScriptableObjects (Tabelle unten).
* **Pooling**:

  | Was | Vorrat |
  |---|---|
  | Kugeln mit Spur | 24 |
  | Hülsen | 40 |
  | Partikelsysteme für alle Effekte | 5 |
  | Löcher | 64 |
  | AudioSources | 20 |

  Pro Schuss wird kein Speicher angefordert: `RioTreffer` ist ein struct,
  `Emit` mit festen Parametern, Strahlen über `RaycastNonAlloc`.
* **Effektstufe** Automatisch, Niedrig, Mittel oder Hoch
  (`RioGefuehlWerte.stufe`). Automatisch folgt der Unity-Qualitätsstufe.

  | Stufe | Partikel | Hülsen | Licht-Blitz | Rauch | Hall | Tiefenunschärfe |
  |---|---|---|---|---|---|---|
  | Niedrig | 40 % | aus | aus | aus | aus | aus |
  | Mittel | 70 % | 24 | an | an | an | Gauß |
  | Hoch | 100 % | 40 | an | an | an | Bokeh |

Gemessen im Editor:

| Prüfung | Ergebnis |
|---|---|
| Fernrohr stehend | Wackeln im Mittel 0,52°, höchstens 0,82° |
| Atem anhalten | 0,04°; danach 0,70°, dann wieder normal |
| Fernrohr liegend | 0,06° |
| Zoom | Sichtfeld 13,2° → 5,4° |
| Kugelfall (eingeschossen auf 100 m) | 300 m: 0,54 m, 500 m: 1,09 m |
| Kugel-Kamera | Kopfschuss auf 150 m: Zeitlupe 0,17, rund 1 s Flug, Halt am Einschlag, danach zurück |
| MG Hitze | überhitzt nach rund 81 Schuss (6,5 s Dauerfeuer); kühlt ab |
| Hall | offen 0,15–0,23, in der Gasse 1,0 |
| Schulter | 1 → −1 → 1 |
| Ragdoll | Animator aus, Körper frei, Kopf fällt von 1,86 m auf 0,25 m |
| Letzter Kill | Zeit 0,30 → 0,68 → 1,0 |
| Hülsen, Rauch, Licht-Blitz, Kill-Marker | da (Bilder angesehen) |

### Werte ändern

| Wo | Was |
|---|---|
| `Assets/RioKampf/Resources/RioHaltungsWerte.asset` | Höhe, Kamera, Streuung, Rückstoß, Wackeln und Treffbar je Haltung; Robben, Drehen, Blickgrenzen, Dauer der Übergänge, Haltezeit für den Knopf. |
| `Assets/RioKampf/Resources/RioGefuehlWerte.asset` | Effektstufe, Kugel-Kamera (an/aus, Pause, Flugdauer, Halten, Abstand), Zeitlupe beim letzten Kill, Vignette, Tiefenunschärfe, Hall-Takt. |
| Jede Waffe in `Assets/RioWaffenrad/Daten/*.asset` | Neue Gruppen im Inspector: *Gewicht und Zweibein*, *Hitze*, *Leuchtspur*, *Zielfernrohr* (Wackeln, Atem, Zoomstufen), *Ballistik* (Tempo, Einschießen, Fall, Kugel-Kamera ab), *Gefühl* (Schütteln, FOV-Stoß, Haptik, Hülsen, Nachlade-Takt). |

Die Ausgangswerte der Waffen stehen wie bisher als Vorlagen in
`RioWaffenradWerkzeug.cs`; dieselbe Warnung wie oben gilt (**Kampfwerte aus
Vorlagen setzen** überschreibt). Die beiden Werte-Assets legt
**Tools → Rio → Kampf → Alles einrichten** nur an, wenn sie fehlen.

### Aufbau

| Datei | Rolle |
|---|---|
| `Assets/RioFigur/Scripts/RioFigurHaltung.cs` | Haltung, Eingabe dafür, Platz-Prüfung, Faktoren. |
| `Assets/RioFigur/Scripts/RioFigurZweibein.cs` | Zweibein am MG-Modell, klappt im Liegen aus. |
| `Assets/RioFigur/Scripts/RioFigurFernrohr.cs` | Wackeln, Atem, Zoomstufen, Bild (Vignette/Unschärfe). |
| `Assets/RioKampf/Scripts/RioHaltungsWerte.cs`, `RioGefuehlWerte.cs` | Die beiden Werte-Assets. |
| `Assets/RioKampf/Scripts/RioGeschosse.cs` | Fliegende Kugeln mit Fall, Bahn-Vorhersage, Einschießen. |
| `Assets/RioKampf/Scripts/RioKugelKamera.cs` | Kugel-Kamera. |
| `Assets/RioKampf/Scripts/RioZeitlupe.cs` | Eine Stelle für Zeitlupe; weicht dem Rad und dem Hitstop. |
| `Assets/RioKampf/Scripts/RioLetzterKill.cs` | Zeitlupe beim letzten Kill. |
| `Assets/RioKampf/Scripts/RioNachbearbeitung.cs` | Volume für Vignette und Tiefenunschärfe. |
| `Assets/RioKampf/Scripts/RioOberflaeche.cs` | Material eines Colliders: Komponente, sonst geraten aus dem Namen. |
| `Assets/RioKampf/Scripts/RioHuelsen.cs` | Hülsen. |
| `Assets/RioKampf/Scripts/RioUmgebungsKlang.cs` | Hall je Umgebung. |
| `Assets/RioKampf/Scripts/RioKampfHUD.Gefuehl.cs` | Haltungs-Icon, Hitze, Atem, Zoom, Meldungen, neue Touch-Knöpfe. |
| `Assets/RioKampf/Scripts/RioTestgelaende.cs` | Testgelände (F9). |
| `Assets/RioKampf/Klaenge/` | Neu: Zischen, Kill, Huelse, MagazinRaus, MagazinRein, Verschluss, AtemEin, AtemAus, ZoomKlick. |

Geändert, nur ergänzt:

| Datei | Was dazukam |
|---|---|
| `RioFigurSchuss.cs` | Haltungs- und Zweibein-Faktoren, Hitze, Leuchtspur-Takt, Ballistik, Kugel-Kamera, Material-Effekte, Licht-Blitz, Hülsen, Rauch, Nachlade-Klänge, Schütteln, Haptik je Waffe. |
| `RioFigurWaffenwahl.cs` | Fernrohr, Schulterwechsel, Kugel-Kamera-Schalter, Status für das HUD. |
| `RioDummy.cs` | Ragdoll und Zucken. |
| `RioTrefferEffekte.cs` | Materialien, Blut, Rauch, Größe nach Entfernung. |
| `RioKampfHUD.cs`, `RioKampfEingabe.cs`, `RioKampfStatus.cs` | Neue Anzeigen und Eingaben. |
| `RioWaffenDaten.cs`, `RioWaffenKlasse.cs`, `RioWaffenrad.cs`, `RioWaffenradWerkzeug.cs`, `RioHaptik.cs` | Neue Felder, MG, Zeitlupe über `RioZeitlupe`, Haptik je Waffe. |
| `RioFigurController.cs`, `RioFigurImport.cs`, `RioFigurAnimator.cs`, `RioFigurFussIK.cs`, `Tools/blender/figur_bewegung.py` | Neue Clips Hinlegen, Liegen, Robben, Aufstehen. Die abgenommenen Clips sind unverändert. |
| `Assets/_Project/Scripts/Player/BlockCharacterController.cs` | `HaltungExtern`, `HaltungSetzen`, `Liegt`, `BewegungGesperrt`, `proneSpeed`, `proneDrehen`, `StehHoehe`, `WaffenTempoFaktor`. Gemeinsamer Ordner, **Felix Bescheid geben**. Ohne `RioFigurHaltung` wie vorher. |
| `Assets/_Project/Scripts/Player/ThirdPersonCamera.cs` | `Senken`, `Schulter`, Blickgrenzen (`GierGrenze`, `GierMitte`, `NickenMin`/`NickenMax`), `Wackeln`, `Schuetteln()`, `FovStoss()`, `Uebernommen` (Kugel-Kamera), `BlickSetzen()`. Gemeinsamer Ordner, **Felix Bescheid geben**. Alles steht auf neutral, solange niemand es setzt. |

### Annahmen, bitte bestätigen

1. **Keine Mixamo-Clips.** Hinlegen, Liegen, Robben und Aufstehen sind wie
   die anderen Clips der Figur in Blender gerechnet
   (`figur_bewegung.py`), passend zum Skelett. Hocken nutzt den
   vorhandenen Duck-Clip. Wer Mixamo will: Clips unter denselben Namen
   tauschen.
2. **Touch-Knöpfe im Kampf-HUD.** Haltung, Schulter, Atem und Zoom liegen
   wie FEUER, ZIELEN und LADEN im Kampf-HUD. Der Stash
   „Touch-Steuerung 04.12.“ ist nicht angefasst. Kommt er zurück, müssen
   die Knöpfe zusammengelegt werden.
3. **Testgelände im Meer nördlich der Stadt.** Wenn Felix die Karte
   dorthin erweitert, `RioTestgelaende.Ursprung` verschieben.
4. **Material-Erkennung nach Namen.** Ohne `RioOberflaeche`-Komponente
   wird das Material aus dem Namen geraten: Objekt, Physik-Material,
   Material oder Rigidbody („auto“, „holz“, „glas“, „sand“ …). Sonst gilt
   Stein. Für die Karte am besten die Komponente setzen.
5. **Kugel-Kamera ist an.** Taste K schaltet sie aus und merkt sich das.
6. **Einschießen auf 100 m.** Dahinter hält man höher; das Fernrohr hat
   keine Absehen-Striche.

### Offen

* Test auf dem Handy: 60 FPS, Haptik, Touch-Knöpfe mit echten Fingern.
* Im Liegen sieht man die Nachlade-Animation nicht, weil die
  Waffen-Ebenen dort aus sind. Nachgeladen wird trotzdem.
* Töne sind weiter aus Code gerechnet. Die vorhandenen WAVs klingen
  minimal anders, weil der Generator neu lief.
* Die Kugel-Kamera rechnet die Bahn vor. Bewegt sich das Ziel in der
  Flugzeit, kann sie trotz Fehlschuss starten oder bei einem Treffer
  fehlen.
* `Treffbar` wartet auf NPCs, die schießen.
* MG und Scharfschütze in der Pistolenhaltung, solange es keine
  Langwaffen-Haltungen gibt (im Liegen halten die Liege-Clips die Waffe).

## Zielhilfe (Aim-Assist) (Bence)

Stand 05.12.2026, MVP. Baut auf Waffenrad, Kampf und Haltungen auf. Die
alte „Zielhilfe light“ ist darin aufgegangen (dieselbe Klasse
`RioZielhilfe`). Im Editor im Play Mode getestet, mit simuliertem Gamepad
und simuliertem Finger. Der Finger läuft über den Maus-Weg der Kamera:
Genau diese Rechnung nimmt der Touch-Blick aus dem Stash. **Auf dem Handy
noch nicht**, denn der Touch-Blick liegt im Stash (siehe Offen).

Grundidee: Die Hilfe soll helfen, nicht spielen. Sie bremst, zieht ein
wenig mit und rastet beim Zielen ein, alles weich und nie auf den Kopf.

### Ausprobieren

1. Play, dann **F8**: Die Figur steht am Zielhilfe-Parcours auf dem
   Testgelände, 20 m voraus und 28 m links vom Schießstand (zurück mit
   F9). Geht nur im Editor und in Entwicklungs-Builds.
2. Pistole oder MP wählen und zielen.
3. Stufe wechseln und vergleichen: **F6**, Knopf **OPTIONEN** oben links
   (mit Touch immer da, mit Maus nach Escape) oder am Pad **Start** und
   dann Steuerkreuz links/rechts.
4. Debug: In der Scene-Ansicht mit Gizmos an zeigen Ringe den Kegel bei
   5 m, 15 m und der Reichweite. Eine Linie mit Kugeln markiert das
   aktuelle Ziel (Körper und Kopf), cyan heißt, es rastet gerade ein.
5. Überall sonst: **Test-Bots** (unten).

### Test-Bots

Puppen zum Ausprobieren von Waffen und Zielhilfe, wo man gerade steht,
auch mitten in der Stadt. Nur im Editor und in Entwicklungs-Builds.

| | Bot dazu | Alle weg |
|---|---|---|
| Tastatur | **F10** (der Reihe nach: steht, geht, rennt) | Shift+F10 |
| Maus, Touch | Developer-Feld (**F1** oder Knopf **DEV**), Zeile Test-Bots: STEHT / GEHT / RENNT | dort ALLE WEG |

| Art | Abstand | Tempo | Strecke |
|---|---|---|---|
| steht | 10 m | – | – |
| geht | 14 m | 1,4 m/s | 8 m hin und her |
| rennt | 22 m | 3,2 m/s | 10 m hin und her |

Die Bots erscheinen in Blickrichtung auf dem Boden (auf Höhe des Spielers,
nicht auf Dächern). Steht eine Wand davor, erscheinen sie davor. Jeder
weitere steht etwas versetzt. Sie laufen quer zur Blickrichtung, stehen
nach dem Tod nach 3 s wieder auf und haben `RioZiel`, also wirkt die
Zielhilfe auf sie. Höchstens 12 auf einmal, sonst verschwindet der
älteste. Ein Klick auf einen HUD-Knopf löst keinen Schuss aus: Der Zeiger
bleibt frei, bis die Maustaste los ist. Mehr zum Feld unter
„Developer-Feld“.

Getestet in der Stadt: Abstände 10 / 14 / 22 m, Höhe auf 3 cm genau am
Boden. F10, Shift+F10 und die Knöpfe gehen. Aus 14
werden 12, die Zielhilfe greift, ein getöteter Bot steht nach 3 s wieder
auf, ein gehaltener Klick auf einen HUD-Knopf schießt nicht.

Laufende Bots gehen geradeaus ohne Kollision. An Hängen oder Wänden
können sie schweben oder durch etwas laufen; für Tests auf ebener Straße
reicht es.

| Ziel | Entfernung | Bewegung |
|---|---|---|
| steht | 10 m | – |
| geht | 12 m | 1,4 m/s, 8 m hin und her |
| rennt | 25 m | 3,2 m/s, 8 m hin und her |
| läuft weit | 40 m | 2,2 m/s, 6 m hin und her |
| hinter der Mauer | 19 m, links | steht im Kegel, ist aber nicht zu sehen: keine Hilfe |

### Wie es wirkt

**Stärke = Stufe × Gerät.** Es zählt das Gerät, das zuletzt benutzt
wurde. Vorgabe ist Normal; die Stufe wird in den PlayerPrefs gespeichert
(`RioZielhilfeStufe`).

| | Touch | Gamepad | Maus/Tastatur |
|---|---|---|---|
| Normal | 1,0 | 0,6 | aus |
| Leicht | 0,5 | 0,3 | aus |
| Aus | aus | aus | aus |

* **Ziele:** Nur was die Komponente `RioZiel` hat (Körper- und Kopfpunkt);
  die Dummys haben sie. Alle stehen in der Liste `RioZiel.Alle`, gesucht
  wird nicht in der Szene. Zählen nur Ziele, die leben, in Reichweite und
  im Kegel um die Bildmitte liegen. Gewählt wird nach Winkel zur
  Körperachse (Hüfte bis Kopf) und Entfernung. Nur die besten drei
  bekommen einen Sicht-Strahl, also keine Hilfe durch Wände.
* **Bremse:** Liegt das Fadenkreuz nah am Ziel, dreht die Kamera
  langsamer, zum Rand des Kegels weich auslaufend. Gebremst wird nur, was
  schneller als das Ziel oder gegen es dreht. Wer einem laufenden Ziel
  nachführt, wird nicht gebremst, sonst hebt die Bremse das Mitziehen auf.
* **Mitziehen:** Läuft das Ziel, dreht die Kamera einen Teil seiner
  Bewegung mit. Das passiert nur, solange man zielt oder selbst dreht, und
  nur hinterher, nie voraus (sonst schießt es zusammen mit dem eigenen
  Vorhalten übers Ziel).
* **Einrasten:** Beim Drücken von ZIELEN dreht die Kamera in 0,15 s weich
  auf den Körper des besten Ziels. Bei Leicht und am Pad geht sie nur
  einen Teil des Wegs. Sie rastet nie auf den Kopf und nicht, wenn das
  Kreuz schon auf dem Ziel liegt (wer auf den Kopf zielt, bleibt dort).
* **Nahkampf:** Messer und Faust drehen die Figur beim Schlag zum Gegner
  in 2 m (bis 70° neben dem Blick). Bei Leicht geschieht das langsamer,
  mit Maus oder Aus gar nicht.
* **Hocken und Liegen:** gleiche Stärke wie im Stehen.
* **Fadenkreuz:** wird weich sandbeige (#D8C3A0), solange es auf einem
  gültigen Ziel liegt.

### Werte einstellen

| Wo | Was |
|---|---|
| Jede Waffe in `Assets/RioWaffenrad/Daten/*.asset`, Gruppe **Zielhilfe (Aim-Assist)** | **Kegel** in Grad (0 = keine Hilfe), **Bremse** (0,45 heißt 45 % langsamer), **Zug** (Anteil der Zielbewegung), **Einrasten** an/aus, **Reichweite** (0 = Reichweite der Waffe), **Nur im Anschlag**. Die Werte gelten für Normal am Touch; Leicht und Pad rechnen sich daraus. Im Play Mode sofort wirksam und bleibt gespeichert. |
| `RioZielhilfe` am Objekt `RioKampfHUD` (entsteht beim Start) | Faktoren für Leicht/Normal und Touch/Gamepad/Maus, Zielbreite, kleinster Kegel, Gewicht der Entfernung, Trefferradius (ab wann das Kreuz „drauf“ ist), Mitziehen ab welcher Drehung, höchster Zug, Einrast-Dauer, Glätten. Darunter Live-Werte: Ziel, Stufe, Gerät, Stärke, Winkel, Kegel, Bremse, Zug, Einrasten. Im Play Mode live änderbar; dauerhaft als Vorgabe in `RioZielhilfe.cs`. |
| `RioWaffenradWerkzeug.cs`, `ZielhilfeSetzen` | Ausgangswerte je Klasse (Tabelle unten). **Kampfwerte aus Vorlagen setzen** überschreibt die Assets. |

| Klasse | Kegel | Bremse | Zug | Einrasten | Reichweite |
|---|---|---|---|---|---|
| Pistole | 6° | 0,45 | 0,42 | ja | 50 m |
| MP | 6° | 0,45 | 0,42 | ja | 45 m |
| Gewehr | 4,5° | 0,35 | 0,30 | ja | 90 m |
| Schwer (MG) | 4,5° | 0,32 | 0,28 | ja | 90 m |
| Schrotflinte | 5° | 0,22 | 0,15 | nein | 25 m |
| Scharfschütze | 2,5° | 0,20 | – | nein | 500 m, nur im Zielfernrohr |
| Spezial | 3° | 0,15 | – | nein | 150 m |
| Nahkampf | 70° | – | – | – | 2 m (Ausrichten beim Schlag) |
| Wurf, Sonstiges | aus | | | | |

Im Zielfernrohr wird der Kegel mit dem Zoom kleiner, wie das Bild.

### Gemessen

Funktion (Pistole, Dummy in 10 m):

| Was | Ergebnis |
|---|---|
| Einrasten Normal Touch | 3,9° → 0° in 0,16 s, höchstens 0,22° je Bild |
| Einrasten Leicht / Pad | 4,1° → 2,1° (halber Weg) / 4,1° → 1,7° |
| Kreuz schon auf dem Kopf | kein Einrasten |
| 4° neben dem Kopf | rastet auf den Körper, Kopf bleibt 1,9° daneben |
| Bremse Normal Touch | 0,55 auf dem Körper, 0,65 bei 1,5°, 0,85 bei 3°, ab 5° keine |
| Bremse sonst | Leicht 0,78, Pad 0,73, Maus und Aus 1,0; gehockt 0,55 wie stehend |
| Mitziehen ohne eigene Eingabe, nur gezielt | Normal: Kamera folgt 39 % der Zielbewegung, Aus: 0 |
| Dummy hinter der Mauer | kein Ziel, keine Bremse, kein Einrasten |
| Totes Ziel | sofort kein Ziel mehr, nach dem Aufstehen wieder |
| Stufe | gespeichert und nach Neuladen gleich; F6: Normal → Aus → Leicht |
| Fadenkreuz | #D8C3A0 auf dem Ziel, weiß daneben |
| Speicher | 0 Byte je Bild (Zielhilfe und HUD, je 300 Aufrufe) |
| Messer, Dummy 34° daneben | Normal dreht die Figur 32° hin, Aus 0° |

Treffen mit dem Finger (simuliert, Pistole, je 2 × 6 s im Anschlag).
„Geübt“ hält das Ziel gut vor, „Anfänger“ reagiert langsamer und hält
wenig vor. Beide zittern und dosieren 15 % ungenau. „Auf dem Ziel“ heißt
höchstens 20 cm neben der Körperachse.

| Spieler, Ziel | Aus | Leicht | Normal |
|---|---|---|---|
| Geübt, geht 12 m: auf dem Ziel | 78 % | 84 % | 95 % |
| Geübt, geht 12 m: mittlerer Fehler | 0,60° | 0,49° | 0,28° |
| Geübt, rennt 25 m: auf dem Ziel | 27 % | 37 % | 42 % |
| Anfänger, geht 12 m: auf dem Ziel | 5 % | 27 % | 78 % |
| Anfänger, geht 12 m: Treffer | 1 | 7 | 29 |
| Anfänger, rennt 25 m: Treffer | 0 | 1 | 10 |
| Anteil Mitziehen an der Drehung | – | 9–19 % | 22–34 % |

Dasselbe am Stick (mit Totzone):

| Spieler, Ziel | Aus | Leicht | Normal Pad | Normal Touch |
|---|---|---|---|---|
| Geübt, geht 12 m: auf dem Ziel | 75 % | 84 % | 86 % | 88 % |
| Geübt, geht 12 m: mittlerer Fehler | 0,66° | 0,50° | 0,45° | 0,39° |
| Geübt, rennt 25 m: Trefferquote | 50 % | 50 % | 54 % | 60 % |
| Anfänger, geht 12 m: auf dem Ziel | 5 % | 24 % | 40 % | 59 % |
| Anfänger, geht 12 m: Treffer | 1 | 3 | 14 | 21 |
| Anfänger, rennt 25 m: Treffer | 0 | 1 | 2 | 6 |
| Anteil Mitziehen an der Drehung | – | 10–20 % | 13–20 % | 22–31 % |

Den Rest der Drehung macht der Spieler selbst. Ohne die Regel „Bremse
nicht beim Nachführen“ war die Hilfe beim laufenden Ziel sogar
schlechter als Aus; ohne „nur hinterher“ schoss Normal beim rennenden Ziel
übers Ziel.

### Aufbau

| Datei | Rolle |
|---|---|
| `Assets/RioKampf/Scripts/RioZiel.cs` | Neu: markiert ein Ziel, Körper- und Kopfpunkt, Liste `Alle`. |
| `Assets/RioKampf/Scripts/RioZielhilfe.cs` | Neu geschrieben: Stufen, Gerät, Zielsuche, Bremse, Mitziehen, Einrasten, Gizmos. |
| `Assets/RioKampf/Scripts/RioKampfHUD.Optionen.cs` | Neu: Optionsfeld (Zielhilfe, Kugel-Kamera), Farbe des Fadenkreuzes. |
| `Assets/RioKampf/Scripts/RioTestBots.cs` | Neu: Test-Bots erzeugen und entfernen. |

Geändert, nur ergänzt:

| Datei | Was dazukam |
|---|---|
| `RioWaffenDaten.cs`, `RioWaffenradWerkzeug.cs` | Gruppe *Zielhilfe (Aim-Assist)*, Ausgangswerte je Klasse. |
| `RioKampfEingabe.cs` | `Geraet` (Touch, Pad, Maus: zuletzt benutzt). `MitMaus` heißt jetzt „zuletzt Maus“. |
| `RioDummy.cs` | Bekommt `RioZiel` mit Kopf- und Brustzone. |
| `RioFigurNahkampf.cs` | Ausrichten über `RioZiel.Alle` und die Zielhilfe-Werte der Waffe. |
| `RioKampfHUD.cs`, `RioKampfHUD.Gefuehl.cs` | Optionen, Fadenkreuzfarbe, Meldung beim Umschalten. |
| `RioTestgelaende.cs` | Parcours und F8. |
| `Assets/_Project/Scripts/Player/ThirdPersonCamera.cs` | `EigeneDrehung` (wie schnell der Spieler selbst dreht, in Grad/s). Gemeinsamer Ordner, **Felix Bescheid geben**. `Verlangsamung` und `Zug` gab es schon. |

### Annahmen, bitte bestätigen

1. **Fadenkreuzfarbe auch bei Aus und mit Maus.** Sie ist nur Anzeige
   und keine Hilfe.
2. **Gerät = zuletzt benutzt.** Ohne Eingabe gilt am Handy Touch, sonst
   das Pad, wenn eins da ist, sonst die Maus.
3. **Nahkampf-Ausrichten gehört jetzt zur Zielhilfe.** Mit Maus oder bei
   Aus richtet sich die Figur nicht mehr aus (vorher immer). Die
   Reichweite ist 2 m, der Winkel 70° statt 75°.
4. **Touch-Blick.** Er liegt im Stash „Touch-Steuerung 04.12.“. Geprüft,
   ohne ihn anzuwenden: Seine drei Kamera-Zeilen lassen sich ohne
   Konflikt in die heutige `ThirdPersonCamera` einfügen. Sie landen
   zwischen Maus und Stick und drehen mit `empfindlich`, also wirken
   Bremse und Mitziehen auch mit dem Finger. Der Finger beachtet
   `BlickGesperrt` (offenes Rad) noch nicht; das gehört beim Zurückholen
   dazu.
5. **Zielscheiben haben kein `RioZiel`.** Auf die zielt man selbst.

### Offen

* **Test auf dem Handy mit echten Daumen.** Die Zahlen oben sind
  simuliert. Dafür muss der Touch-Blick aus dem Stash zurück, und der ist
  laut Absprache zurückgestellt. Am einfachsten geht es dann mit der
  Unity-Remote-App (der Fix dafür liegt im selben Stash): Handy per USB,
  Play, am Rechner F8, auf dem Handy zielen und die Stufen im Optionsfeld
  vergleichen. Im Build selbst gibt es keine F-Tasten.
* Gegner und NPCs brauchen `RioZiel` (Brust- und Kopfknochen), sobald es
  sie gibt.
* Werte nach dem Handy-Test nachstellen, vor allem Schrotflinte und
  Spezial (kaum getestet).

## Developer-Feld (Bence)

Stand 06.12.2026. Ein Feld mit Knöpfen zum Testen, nur im Editor und in
Entwicklungs-Builds. **F1** öffnet und schließt es, ebenso der Knopf
**DEV** oben links neben OPTIONEN (mit Touch immer da, mit Maus nach
Escape). Solange es offen ist, bleibt der Mauszeiger frei; Optionen und
Developer-Feld schließen einander.

| Gruppe | Knöpfe | Was |
|---|---|---|
| Bewegung | FLIEGEN | Flugmodus an/aus (`RioFlugmodus`, sonst Taste F). Im Flug: WASD dorthin, wohin die Kamera schaut, Leertaste hoch, Strg runter, Shift schnell. Hell, solange er an ist. Aus: Die Figur fällt und landet. |
| Test-Bots | STEHT, GEHT, RENNT, ALLE WEG | Siehe „Test-Bots“ oben; F10 und Shift+F10 gehen auch bei geschlossenem Feld. |
| Bankautomat | SPAWNEN, ALLE WEG | Stellt `Assets/RioHaeuser/Modelle/Bankautomat.glb` 2 m vor die Figur auf den Boden, Front zur Figur. Ist die Banco-Logik da (`Resources/Banco/RioGeldautomat`), wird deren Prefab genommen und zeigt die Meshes aus dem GLB: hingehen, E. Sonst nur Modell mit Collider (`Assets/RioKampf/Resources/Dev/Bankautomat.prefab`, Variante des GLB). ALLE WEG entfernt die gespawnten. |

Getestet im Play Mode in der Stadt: F1, DEV und das Schließen gehen; FLIEGEN
schaltet an (1 s W + Leertaste: 8 m vor, 6 m hoch) und aus (Figur fällt).
Die Bot-Knöpfe, F10 und Shift+F10 gehen, ein von außen angemeldeter Knopf
erscheint sofort. Das HUD erzeugt 0 Byte Speicherabfall je Bild, offen wie
zu.

**Neues dazu:** in `Assets/RioKampf/Scripts/RioDev.cs`, Methode
`Standard()`, eine Zeile:

```csharp
Hinzu("Welt", "TAG", () => { /* ... */ return "Es ist Tag"; });
Hinzu("Welt", "ZEITLUPE", Umschalten, () => istAn);   // Schalter, hell solange an
```

Die Rückgabe erscheint als Meldung im HUD (`null`: keine). Je Gruppe eine
Zeile, vier Knöpfe je Zeile, mehr brechen um. Aus einem anderen Skript
geht dasselbe mit `RioDev.Knopf(...)`; das Feld baut sich dann neu. Die
Zeile unten im Feld ist `RioDev.Hinweis`.

| Datei | Rolle |
|---|---|
| `Assets/RioKampf/Scripts/RioDev.cs` | Liste der Knöpfe, die eingebauten in `Standard()`. |
| `Assets/RioKampf/Scripts/RioKampfHUD.Dev.cs` | Feld und Knopf DEV im Kampf-HUD, F1, F10. |
| `RioKampfHUD.Optionen.cs` | Bot-Zeile und Knopf BOT + sind ins Developer-Feld gewandert. |

## Handy (Bence)

Stand 08.12.2026 (Galerie, Handy-Einstellungen, neuer Rahmen; siehe
„Zielen, Nahkampf, HUD und Handy-Feinschliff“), MVP vom 07.12. Ein
Ingame-Smartphone mit eigenem Look
(Dunkelgrün, Grün, Holzbraun, Sand, Glas-Unschärfe), fünf Apps und
einem Ereignis-System für Nachrichten und Anrufe. Die Karte ist seit
12.12. wieder da (siehe Apps), dazu vier Vollbild-Apps (eigener Abschnitt
„Handy: Vollbild-Apps“). Es baut auf Waffenrad,
Kampf und Figur auf und ersetzt nichts davon. Im Editor im Play Mode
getestet, mit simulierter Tastatur, simuliertem Pad und simuliertem
Finger. Für Android kompiliert und als APK gebaut, **auf einem echten
Gerät noch nicht** (siehe Offen).

### Ausprobieren

1. Play. Das Handy entsteht von selbst, keine Szene muss geändert werden.
2. **P** oder **Pfeil hoch**, am Pad **Steuerkreuz hoch**, mit Touch der
   runde Handy-Knopf rechts oben unter dem Waffenrad-Knopf. Das Handy
   fährt in 0,25 s von unten rechts ins Bild, die Figur steckt die Waffe
   weg und hält es vor die Brust.
3. **F2**: Test-Nachricht (Banner oben, Ton, Vibration, Zähler am
   Handy-Knopf). **F3**: Test-Anruf (das Handy geht von selbst auf und
   klingelt). Beides auch im Developer-Feld (**F1**), Gruppe **Handy**,
   dort zusätzlich **GELD +500** für die Bank. Nur im Editor und in
   Entwicklungs-Builds.

### Steuerung

| | Öffnen | Navigieren | Bestätigen | Zurück | Schließen |
|---|---|---|---|---|---|
| Touch | Handy-Knopf, Tippen aufs Banner | tippen, Listen ziehen | tippen | Pfeil in der Navi-Leiste | Zu-Knopf in der Navi-Leiste, nach unten wischen |
| Pad | Steuerkreuz hoch (nicht beim Zielen) | Steuerkreuz oder rechter Stick | A (das erste A zeigt nur den Rahmen) | B | B auf dem Homescreen |
| Tastatur | P, Pfeil hoch | Pfeiltasten | Enter | Escape, Rücktaste | P, Escape auf dem Homescreen |

Mit offenem Handy läuft das Spiel weiter. Gehen geht (WASD, linker
Stick), Sprinten, Springen, Schießen, Zielen, Nachladen, Haltungen und das
Waffenrad nicht. Die Sperren fallen erst, wenn das Handy ganz zu ist
**und** die Tasten los sind, damit das schließende B oder A nicht im
Spiel ankommt. Die Navi-Leiste unten hat Zurück, Home und Zu.

### Apps

| App | Was |
|---|---|
| Kontakte | 3 Platzhalter (Tio Beto, Luana, Dente). Tippen zeigt Bild, Nummer, Text; **ANRUFEN** öffnet den Anruf-Bildschirm, **SCHREIBEN** den Chat. |
| Nachrichten | Chat-Verläufe mit Ungelesen-Zähler, Sprechblasen, drei Schnellantworten (Ok, Bin unterwegs, Später); der Kontakt antwortet nach ein paar Sekunden. |
| Kamera | Selfie und Foto, ziehen schwenkt. Im Selfie hält die Figur das Handy mit rechts hoch, die Kamera sitzt im Handy. Unten im Bild vier Posen für den linken Arm: **Winken**, **Jubeln** (Faust hoch), **Lässig** (Hand hinter dem Kopf), **Stark** (Bizeps); noch einmal tippen nimmt die Pose zurück. Der Auslöser speichert ein PNG (720 px breit) nach `persistentDataPath/Galerie/`. Das Vorschaubild unten links öffnet die **Galerie**: eigene Seite, neuestes Foto zuerst, Pfeile oder Wischen blättern, Zurück schließt; Fotos früherer Sitzungen kommen von der Platte. |
| Einstellungen | **Nur das Handy:** Hintergrund (Abend, Nacht, Wald, Erde), Klingelton (Marimba, Glocken, Agogô, mit Hörprobe), Helligkeit des Handy-Bildschirms (30–100 %), Benachrichtigungen (AN / LAUTLOS / AUS). Wirkt sofort, gespeichert in PlayerPrefs (`RioHandyEinstellungen`). Spielweite Einstellungen (Grafik, Empfindlichkeit, Zielhilfe, Lautstärke des Spiels) sind raus; dafür kommt später ein eigenes Menü, `RioEinstellungen` wendet die gespeicherten Werte weiter an. |
| Bank | Kontostand und letzte Buchungen aus `RioGeld`. |

Dazu der Anruf-Bildschirm: Bild, Name, Zustand, das Gespräch als
Untertitel (Sprecher und Zeile). Eingehend klingelt und vibriert er
25 s, dann „Verpasst“. Selbst angerufen geht der Kontakt nach 3 s ran
(ohne Dialog: „Keine Antwort“).

**Karte wieder da (12.12.):** Die Karten-App war vom 07. bis 12.12.
weggelassen. Seit den Vollbild-Apps (siehe „Handy: Vollbild-Apps“) ist sie
wieder auf dem Homescreen, weil gekaufte Häuser und Treffpunkte dort als
Marker stehen. Wieder weglassen: „Karte“ in `RioHandyVorlagen.Weggelassen`
eintragen, die Zeile in `RioHandyVorlagen.Apps` auskommentieren und „Alles
einrichten“ laufen lassen; die Marker gehen dann nur noch über den
Wegpunkt (`RioWegpunkt`, das HUD zeigt Richtung und Entfernung).

### Für Missionen

Alles über statische Aufrufe, ohne Verweis aufs Handy:

```csharp
using Rio.Handy;

RioHandyEreignisse.Nachricht(kontakt, "Komm zum Hafen.");   // Banner, Ton, Vibration, Chat
RioHandyEreignisse.Anruf(kontakt, dialog);                  // klingelt; ohne Dialog: kontakt.eingehenderDialog
RioHandyEreignisse.AnrufAngenommen += k => { /* ... */ };
RioHandyEreignisse.AnrufBeendet += (k, abgelehnt) => { /* ... */ };
RioHandyEreignisse.NachrichtGesendet += n => { /* Spieler hat geantwortet */ };

RioWegpunkt.Setzen(ort);  RioWegpunkt.Loeschen();
RioGeld.Buchen(500, "Auftrag");  bool ok = RioGeld.Bezahlen(200, "Werkstatt");
RioUhr.Stellen(22, 30);   // Spielzeit
```

Kontakte und Dialoge sind ScriptableObjects (**Create → Rio → Handy →
Kontakt / Dialog**), liegen in `Assets/RioHandy/Daten/`. Ein Dialog ist
eine Liste von Zeilen (ich ja/nein, Text, optional Dauer und Sprachclip).
Neue Kontakte unter `RioHandyMittel → Kontakte` eintragen.

### Aufbau

| Datei | Rolle |
|---|---|
| `Scripts/RioHandy.cs` | Der Manager: baut das Handy, öffnen/schließen, Seiten, Sperren, Töne, Debug F2/F3. `RioHandy.Da`, `RioHandy.IstOffen`. |
| `Scripts/RioHandy.Eingabe.cs` | Touch, Maus, Pad, Tastatur; Fokus-Navigation, Ziehen, Wischen. |
| `Scripts/RioHandy.HUD.cs` | Handy-Knopf, Banner, Wegpunkt-Anzeige, Safe Area. |
| `Scripts/RioHandyApp.cs` | Basisklasse jeder App. |
| `Scripts/RioHandyHeim.cs` | Homescreen: Uhr, Datum, Hinweiskarte, App-Raster. |
| `Scripts/Apps/` | Die Apps (auch die weggelassene Karte) und der Anruf-Bildschirm, je mit `Bauen()`. |
| `Scripts/RioHandyBau.cs` | Baukasten für die Oberfläche (Karte, Knopf, Liste, Kopfzeile). |
| `Scripts/RioHandyInHand.cs` | Figur: Ebene Handy hochziehen, Waffe wegstecken und zurück, das Gerät in der Hand; in der Kamera-App die Ebene Selfie mit der gewählten Pose. |
| `Scripts/RioHandyEreignisse.cs`, `RioGeld.cs`, `RioWegpunkt.cs`, `RioUhr.cs`, `RioEinstellungen.cs` | Die Schnittstellen nach außen. |
| `Scripts/RioHandyEinstellungen.cs` | Die Einstellungen des Handys (Hintergrund, Klingelton, Helligkeit, Benachrichtigungen), `Stand` und `Geaendert`. |
| `Resources/RioHandyMittel.asset` | Alles, was das Handy braucht: Formen, Symbole, Apps (Prefabs), Kontakte, Töne. |
| `Prefabs/App_*.prefab`, `Anruf.prefab` | Je App ein Prefab. |
| `Editor/RioHandyWerkzeug.cs` | **Tools → Rio → Handy → Alles einrichten** legt an, was fehlt. „Alles neu rechnen“ überschreibt (fragt vorher). **„Formen und App-Prefabs neu bauen“** rechnet die Rahmen-Formen neu und baut alle App-Prefabs aus dem Code, Kontakte, Töne und Hintergründe bleiben — nach jeder Änderung an einem `Bauen()`. |

uGUI, ohne EventSystem: Treffer und Fokus rechnet das Handy selbst. Zwei
Canvas, beide nur aktiv, wenn nötig: das Handy (Sortierung 160, Expand
mit Bezug 1600×900, `RioHandy.HandyBezug`, aktiv nur offen oder in
Bewegung) und der HUD-Teil (155, Shrink 1920×1080 wie das Kampf-HUD).
Beide liegen in einem Safe-Area-Rahmen (Notch). Seitenwechsel blenden in
0,18 s, der Glas-Effekt ist ein vorher weichgezeichnetes Bild mit
mitlaufendem Ausschnitt.

**Lesbarkeit:** Das Handy ist 400×830 Einheiten groß und füllt fast die
Bildhöhe. Schriften in Handy-Einheiten: nichts unter 18, Fließtext
21–24, Titel 30–31 (Regel im Kopf von `RioHandyBau.cs`). Symbole und
Formen haben Mipmaps (trilinear), damit sie verkleinert nicht flimmern
oder pixeln; „Alles einrichten“ stellt das bei den Bildern ein.

**Rahmen und Display (08.12.):** Braunes Gehäuse (Erdbraun) mit heller
Holzkante außen, darin eine dunkelgrüne Blende, darin das Display. Alle
Ecken sind konzentrisch (Gehäuse 56, Blende 50 ab 6 Einheiten, Display 44
ab 12), so ist der Rahmen ringsum gleich breit. Das Display schneidet eine
Maske (Stencil, harte Kante); die Blende ist ein Ring (`Formen/Blende.png`),
der 1 Einheit über den Display-Rand reicht und ihn mit weicher Kante
abdeckt — deshalb keine Treppen und keine Lücke. Die Rund-Formen sind so
groß gerechnet (`Rund` 44 px Radius, `RundGross` 100 px, Kante 100 px),
dass sie auf dem Telefon (Leinwand-Faktor 1,2 bis 1,8) nicht hochgezogen
werden; PPU 100 wie `referencePixelsPerUnit`, trilinear mit Mipmaps.
`Einpassen()` verkleinert das Handy, wenn der sichere Bereich zu klein ist
(Aussparung, Gestenleiste). Getestet mit der Handy-Leinwand in einer
RenderTexture: 16:9 (1920×1080), 20:9 (2400×1080), 18,5:9 (2960×1440),
16:10, 4:3, 720p und 20:9 mit Aussparung links und unten — das Handy
passt überall ganz hinein, Ecken sauber.

**Selfie:** Ebene „Selfie“ im Animator (Maske `RioSelfie`: Rumpf, Kopf,
beide Arme, Gewicht 0) mit den Zuständen Selfie, SelfieWinken,
SelfieJubeln, SelfieLaessig, SelfieStark; die Clips rechnet
`figur_bewegung.py` (Klasse `Selfie`). `RioHandyInHand` zieht die Ebene
hoch, sobald die Kamera-App im Selfie vorn ist, und blendet zwischen den
Posen in 0,3 s. Die Kamera sitzt im Gerät und zielt neben das Kinn zur
linken Schulter mit 84° Bildwinkel, so passen Gesicht und Pose ins
Hochformat (`SelfieSeite`, `SelfieTiefer`, `SelfieSicht` in
`RioAppKamera`).

**Neue App:** Klasse von `RioHandyApp` ableiten (`Einrichten`, `Zeigen`,
`Jedesbild`, bei Bedarf `Zurueck`, `Tippen`, `Stick`), eine statische
`Bauen(RioHandyBau b)` dazu, in `RioHandyVorlagen.Apps` eintragen und
„Alles einrichten“ laufen lassen. Oder das Prefab von Hand bauen und unter
`RioHandyMittel → Apps` mit Name, Symbol und Farbe eintragen. Das Raster
zeigt alle eingetragenen, drei je Reihe.

Gemessen im Play Mode: 0 Byte Speicherabfall je Bild, zu wie offen, auch
in Kamera, Chat und Anruf (06.12.); nach dem Umbau am 07.12. wieder
0 Byte auf dem Homescreen, im Selfie ohne Pose, mit Pose und beim
Posenwechsel. Gehen mit offenem Handy 1,53 m/s, zu mit Shift 4,39 m/s
(Sprint).

### Annahmen, bitte bestätigen

1. **Eigener Clip „Handy“ statt Mixamo „Texting“.** Mixamo braucht eine
   Anmeldung, die ich nicht machen darf. Der Clip ist in
   `Tools/blender/figur_bewegung.py` gerechnet (rechte Hand vor der Brust,
   Kopf gesenkt, dreimal je Zyklus ein Tipp-Ruck). Wer „Texting“ will:
   herunterladen und unter dem Namen „Handy“ einsetzen, die Ebene bleibt.
2. **Waffe wird weggesteckt**, solange das Handy offen ist, und danach
   wieder gezogen.
3. **Grafik** stellt Auflösung (nur auf dem Handy) und Schatten, ändert
   aber keine Assets (URP-Asset, QualitySettings), damit im Editor keine
   Projektdateien umgeschrieben werden.
4. **Spielzeit:** Bis es einen Tag-Nacht-Wechsel gibt, läuft `RioUhr`
   (eine Spielminute je Sekunde, Start 09:00 am 6. Dezember).
5. **Fotos** bleiben im App-Ordner (`persistentDataPath/Galerie`), nicht
   in der Galerie des Telefons.
6. **Größe:** Das Handy skaliert mit Expand gegen 1600×900, damit es
   groß und lesbar ist, auf breiten Bildschirmen aber nicht über den Rand
   wächst; der HUD-Teil wie das Kampf-HUD mit Shrink gegen 1920×1080.
7. **Selfie-Posen sind eigene Clips** (Blender, ohne Mixamo). Ohne
   Fingerknochen gibt es nur Arm-, Rumpf- und Kopfposen, kein
   Peace-Zeichen. „Lässig“ ist die Hand hinter dem Kopf: die Hand an der
   Hüfte lag unter dem Selfie-Bild, weil das Handy nur eine Armlänge weg
   ist.

### Eingriffe in bestehende Skripte

Alles additiv, nichts umgebaut:

| Datei | Was |
|---|---|
| `RioKampfEingabe` | Neu `Gesperrt`: kein Feuer, Zielen, Nachladen, Haltung. |
| `RioWaffenrad`, `RioKampfHUD`, `RioFigurHaltung`, `RioFigurWaffe` | Beachten `Gesperrt` (eine Zeile je Stelle). |
| `BlockCharacterController` | Neu `NurGehen`: kein Sprint, kein Sprung, Pfeiltasten laufen nicht. **Felix Bescheid geben.** |
| `RioFigurController`, `RioFigurImport`, `figur_bewegung.py` | Clip und Ebene „Handy“ (Kopf und rechter Arm, Gewicht 0); fünf Selfie-Clips und Ebene „Selfie“ (Rumpf, Kopf, beide Arme, Gewicht 0). Waffen-, Geh- und Sprint-Clips unverändert. |

`ThirdPersonCamera` ist unverändert; das Handy nutzt das vorhandene
`BlickGesperrt` und `lockCursor`.

### Offen

* **Test auf dem Gerät mit Touch und Pad.** Es war kein Handy per adb
  angeschlossen. Die APK unter `Builds/PROJECT_RIO_Handy.apk`
  (Development-Build, sonst gäbe es auf dem Gerät keine Debug-Knöpfe)
  ist am 07.12. neu gebaut, mit dem größeren Layout, den Selfie-Posen und
  ohne Karte (0 Fehler, 123 MB, nur ARM64). Am 07.12. war wieder kein
  Gerät per adb da.
  Prüfschritte: Handy-Knopf rechts oben tippen, eine App öffnen, nach
  unten wischen; mit Pad Steuerkreuz hoch, A, B. Test-Nachricht und
  Test-Anruf: Knopf **DEV** oben links, Gruppe Handy, **NACHRICHT** und
  **ANRUF** (F-Tasten gibt es auf dem Gerät nicht). Der Touch-Blick liegt
  weiter im Stash „Touch-Steuerung 04.12.“; das Handy selbst braucht ihn
  nicht.
* Echte Töne (Öffnen, Tippen, Nachricht, Klingelton sind gerechnete
  Platzhalter in `Klaenge/`), echte Symbole und Kontaktbilder (PNGs unter
  demselben Namen ersetzen), Sprachclips für die Dialoge.
* Mixamo „Texting“, falls gewünscht (siehe Annahme 1).
* Karten-App: zurückholen, wenn es eine bessere Karte als die Ansicht von
  oben gibt (siehe Apps).

## Handy: Vollbild-Apps (Bence)

Stand 12.12.2026, MVP. Vier neue Apps im Handy, die im **Vollbild**
aufgehen wie eine Seite im Browser: **Clothing** (Kleidung), **Imóveis**
(Häuser), **Escort** (Begleitservice) und **Armas** (Waffen). Alle vier
sind dieselbe Vorlage (Shop) mit anderen Daten; nichts davon ersetzt etwas.
Im Editor im Play Mode getestet (Maus, Tastatur, quer 2960×1440 und hoch
1440×2960). Als APK gebaut: `Builds/PROJECT_RIO_Shops.apk`
(Development-Build, 0 Fehler, 129 MB, alle 48 Shop-Assets, 4 App-Prefabs
und 5 neuen Symbole drin; die 11 Warnungen gab es schon vorher). **Auf
dem Gerät noch nicht** (kein Gerät per adb).

### Ausprobieren

1. Play, Handy auf (P), auf dem Homescreen eine der vier Apps antippen.
   Das Handy blendet aus, die App blendet in 0,2 s ein.
2. Geld: Developer-Feld (**F1**), **GELD +500**, oder im Code
   `RioGeld.Buchen(50000, "Test")`. Startgeld 2.500 reicht für Kleidung,
   Escort und kleine Waffen, für Häuser nicht (ab 15.000).
3. Oben die Leiste: Zurück, App-Name, Kontostand (blinkt grün/rot bei
   jeder Buchung), X. Darunter die Reiter, dann das Raster. Karte antippen
   öffnet die Detailseite mit bis zu drei Knöpfen; Kaufen fragt nach.

### Bedienung

| | Zurück | Schließen | Reiter | Bestätigen |
|---|---|---|---|---|
| Touch | Pfeil oben links, Android-Zurück | X oben rechts | antippen | antippen |
| Pad | B | — | LB / RB | A |
| Tastatur | Escape, Rücktaste | — | Q / E | Enter |

Zurück geht Schritt für Schritt: erst die Rückfrage, dann die Detailseite,
dann die App (zurück zum Handy). X macht App **und** Handy zu. Listen
lassen sich ziehen (Touch, Maus), mit dem Mausrad und dem rechten Stick
schieben; Pfeile und Steuerkreuz wandern mit einem Fokus-Rahmen.

Solange eine App offen ist, steht die Figur: `BlockCharacterController.
AllesGesperrt` (kein Gehen, Springen, Ducken), dazu die Sperren des
offenen Handys (Kampf, Blick). Das Spiel läuft weiter (kein
`timeScale`, das nutzen Hitstop, Zeitlupe und Rad). Die Knöpfe des
Kampf-HUD (OPTIONEN, DEV) sind unter der App aus, damit kein Tipp
durchgeht.

### Die vier Apps

| App | Reiter | Kaufen bewirkt | Sonst |
|---|---|---|---|
| Clothing | Oberteile, Hosen, Schuhe, Accessoires, Kleiderschrank | Stück in den Kleiderschrank (gespeichert) | ANZIEHEN / AUSZIEHEN (ein Stück je Platz), ANPROBIEREN zeigt eine Platzhalter-Figur in der Farbe des Stücks. **Die 3D-Figur ändert sich nicht** (Charakterblatt). |
| Imóveis | Apartamentos, Casas, Luxo, Meine Häuser | Haus gehört dir, Marker auf der Karte, bei „Speicher“ ein Brick-Lager (`RioLager`) am Haus | ROUTE setzt den Wegpunkt, VERKAUFEN zu 70 % mit Rückfrage (Marker und Lager weg). |
| Escort | — | Treffpunkt als Marker und Wegpunkt; nur eine Buchung zugleich | STORNIEREN gibt die Hälfte zurück. Am Treffpunkt (6 m, Handy zu) blendet das Bild schwarz, „Ein ruhiger Abend mit … in …“, die Uhr springt 2 h weiter, Leben und Ausdauer voll, Buchung und Marker weg. Keine Inhalte, keine Animation. |
| Armas | Pistolen, SMGs, Gewehre, Munition, Westen | Waffe direkt ins Waffenrad (schon da: nur Munition dazu), Munition für alle Waffen der Klasse im Rad, Weste füllt Rüstung | Bessere Waffen erst ab Rang (`RioRang`, Olheiro bis Dono): Karte mit Schloss, Knopf „AB RANG …“. |

Gemessen im Play Mode (12.12.): Kauf zieht genau den Preis ab, Verkauf
bringt 70 %, Storno 50 %; Haus-Marker und Lager nach Neustart von Play
wieder da; Treffen: Leben 35 → 100, Ausdauer 0,2 → 1, Uhr +120 min;
Munition +36 auf beide Pistolen; Weste 50 → 100; mit offener App 0 m
gelaufen (ohne App 9,7 m in 1,5 s mit W).

### Neue Artikel ohne Code

**Create → Rio → Shop → Kleidung / Immobilie / Escort-Profil /
Waffen-Artikel**, Felder ausfüllen (Name, Preis, Bild, Farbe, Kategorie =
Reiter, Rang nötig, Beschreibung, dazu je Art Viertel/Ort/Vorteile,
Treffpunkt/Minuten, Waffe/Menge/Klasse/Rüstung) und im **Katalog** der
App unter `artikel` eintragen (`Assets/RioHandy/Shops/<App>/Katalog.asset`).
Ohne Bild zeichnet die App einen Platzhalter (Form je Art, Farbe des
Artikels, Schild PLATZHALTER); mit Bild das Häkchen „bild ist Platzhalter“
setzen, solange es kein echtes ist. Orte (Häuser, Treffpunkte) sind
Weltkoordinaten; das Werkzeug hat sie aus den Viertel-Mitten
(`RioDistricts`) und einem Strahl nach unten gesetzt — bitte mit Felix
gegen die echte Map prüfen.

**Tools → Rio → Handy → Shop-Apps einrichten** legt fehlende Kataloge,
Artikel und App-Prefabs an und trägt die Apps vor „Einstellungen“ in
`RioHandyMittel` ein (ruft vorher „Alles einrichten“ auf). „Shop-Apps neu
(überschreibt)“ setzt die Beispieldaten zurück. Nur außerhalb von Play.

### Aufbau

| Datei (`Assets/RioHandy/`) | Rolle |
|---|---|
| `Scripts/Vollbild/RioVollbild.cs` | Der Rahmen: eigene Leinwand (Sortierung 170, über dem Handy 160, unter Rad 200), Canvas Scaler 1080×1920 hoch bzw. 1920×1080 quer, Safe Area, Leiste, Ein-/Ausblenden 0,2 s, Rückfrage, Meldung, Eingabe (Touch, Maus, Pad, Tastatur, Fokus). `RioVollbild.IstOffen`, `FaengtEingabe`. |
| `Scripts/Vollbild/RioVollbildApp.cs` | Basisklasse jeder Vollbild-App (`Einrichten`, `Zeigen`, `Verbergen`, `Zurueck`, `Reiter`, `Hintergrund`). |
| `Scripts/Vollbild/RioShopApp.cs` | Die Shop-Vorlage: Reiter, Raster (2–6 Spalten je nach Breite), Detailseite (quer zweispaltig, hoch untereinander), Kaufen mit Rückfrage, Rangsperre. Die Apps überschreiben nur Haken (`Liefern`, `Aktionen`, `DetailText`, `KannKaufen` …). |
| `Scripts/Vollbild/RioApp{Kleidung,Imoveis,Escort,Armas}.cs` | Die vier Apps. |
| `Scripts/Vollbild/RioShopArtikel.cs` + `RioKleidungArtikel`, `RioImmobilie`, `RioEscortProfil`, `RioWaffenArtikel`, `RioShopKatalog` | Die Daten (ScriptableObjects). |
| `Scripts/Vollbild/RioKaeufe.cs` | Speichern in PlayerPrefs (`Rio.Kaeufe.*`): Besitz, Kleiderschrank, Escort-Buchung. |
| `Scripts/Vollbild/RioKartenMarker.cs` | Marker für die Karten-App (Haus grün, Treffpunkt rot, Lieferung braun); antippen setzt den Wegpunkt genau darauf. |
| `Scripts/Vollbild/RioShopWelt.cs` | In der Welt: das Treffen (Abblende) und die Lager an den Häusern. |
| `Scripts/Vollbild/RioShopBilder.cs` | Gerechnete Platzhalterbilder (Karten 320×240, Detailseite doppelt, Mipmaps). |
| `Scripts/RioHandy.Vollbild.cs` | Anbindung ans Handy (Rahmen ausblenden, App öffnen, Marker beim Start). |
| `Shops/<App>/` | Kataloge und Artikel (48 Assets). |
| `Prefabs/Vollbild/App_*.prefab` | Je App ein Prefab (nur Komponente + Katalog, die Oberfläche baut der Code). |
| `Editor/RioShopWerkzeug.cs` | Das Werkzeug mit den Beispieldaten. |

Schriften: Barlow (TMP, dynamisch), nichts unter 18 Einheiten, Fließtext
30, Titel 48–58. Umlaute und „·“ sind im Font; „✓“ nicht (deshalb „+“).

### Annahmen, bitte bestätigen

1. **Lieferung direkt ins Inventar** (Armas), kein Abholpunkt.
2. **Kleidung nur im Kleiderschrank**, die Figur bleibt wie im
   Charakterblatt. Wenn Kleidung sichtbar werden soll, braucht es Modelle.
3. **Rang wird nicht gespeichert** (`RioRang.Stufe` startet bei Soldado);
   Waffenrad, Munition und Rüstung auch nicht — nur Geld, Käufe,
   Kleiderschrank und Buchung.
4. **Preise** (Kleidung 60–1.800, Häuser 15.000–780.000, Escort 700–2.500,
   Waffen 1.500–35.000, Munition und Westen 150–2.000) sind Vorschläge.
5. **Karten-App wieder auf dem Homescreen** (für die Marker).

### Eingriffe in bestehende Skripte

| Datei | Was |
|---|---|
| `BlockCharacterController` | Neu `AllesGesperrt` (kein Gehen, Springen, Ducken), drei Zeilen. `BewegungGesperrt` ging nicht: `RioFigurHaltung` schreibt es jedes Bild. **Felix Bescheid geben.** |
| `RioFigurSprint` | Neu `AusdauerVoll()`. |
| `RioKampfHUD` | Eine Zeile: Knöpfe aus, solange eine Vollbild-App offen ist. |
| `RioHandy`, `RioHandy.Eingabe`, `RioHandyHeim`, `RioHandyMittel`, `RioHandyErzeugen`, `RioHandyVorlagen`, `RioHandyWerkzeug` | Vollbild-Apps im Raster (4 je Reihe ab 7 Apps), Öffnen, Eingabe abgeben, Symbole, Karte zurück. |
| `RioAppKarte` | Marker zeichnen und antippen. |

### Offen

* **Test auf dem Gerät** mit `Builds/PROJECT_RIO_Shops.apk`: Handy-Knopf,
  eine App antippen, Kaufen (Geld über **DEV → GELD +500**), Android-Zurück
  (eine Ebene je Druck), X, Hoch- und Querformat, Safe Area mit Notch.
* **Echte Bilder** für alle 44 Artikel (jetzt Platzhalter mit Schild).
* Orte der Häuser und Treffpunkte mit der echten Map abgleichen (Felix).
* Marker nur in der Karten-App, nicht auf der Minimap.
* Inhalt der Haus-Lager wird nicht gespeichert (wie alle `RioLager`).
* Rang, Waffen und Rüstung speichern, sobald es ein Speichersystem gibt.

## Handy-Erweiterung: Hehler, Radio, Wetter, Wetten, Aktien, Fähigkeiten (Bence)

Stand 13.12.2026, MVP. Fünf neue Vollbild-Apps mit derselben Leiste wie
die Shops (Zurück, Name, Kontostand, X, 0,2 s Blende, Safe Area,
Android-Zurück schließt) und **Fähigkeiten** bei vier Kontakten. Daten als
ScriptableObjects, Spielstand in PlayerPrefs. Im Editor im Play Mode
getestet (quer 2960×1440): alle Apps, Kauf und Verkauf, Übergabe am
Treffpunkt, Wette bis zur Auszahlung, Radio im Mixer, Regen, alle vier
Fähigkeiten. **Kein neues Paket**: uGUI + TextMeshPro, Input System und
Audio Mixer waren schon da. Auf dem Gerät noch nicht.

### Einrichten

`Tools → Rio → Handy → Handy-Erweiterung einrichten` (ist schon gelaufen).
Mehrfach ausführbar, geänderte Werte bleiben; `… neu (überschreibt)` setzt
alles auf die Tabellen im Code zurück und rechnet die Radio-Töne neu.
Danach zeigen 9 `.png.meta` unter `RioHandy/Bilder` Änderungen (Import
200→100 px/Einheit) - **mit `git checkout` zurücksetzen**, wie beim
Shop-Werkzeug.

### Ausprobieren

1. Play, Handy (P). Der Homescreen hat jetzt 16 Apps in 4 Reihen.
2. **Hehler**: Reiter Beute / Drogen / Wertsachen. Unter Wertsachen liegt
   Startware (Goldkette, Smartphone …), Drogen kommen aus dem Inventar,
   Heist-Beute landet beim Stehlen von selbst hier. Karte → VERKAUFEN 1,
   ALLE n oder TREFFPUNKT (+20 %, ab R$ 1.500): Marker und Wegpunkt auf der
   Karte, hingehen (6 m), Geld kommt.
3. **Aktien** (Bolsa Rio): Reiter Aktien / Krypto / Depot, Kurse alle 5
   Spielminuten. Detailseite: großer Chart, Hoch/Tief, Depot mit
   Einstand und Gewinn/Verlust, Meldungen, Kaufen 1/10, Alle verkaufen.
4. **Wetten**: Einsatz oben wählen (über dem Rang-Höchsteinsatz grau),
   Quote 1/X/2 antippen. Ergebnis nach 45 Spielminuten (= 45 s), Gewinn
   aufs Konto. Reiter MEINE WETTEN mit Bilanz.
5. **Radio**: Sender antippen, Play/Pause, Q/E oder ‹ › wechseln, − / +
   Lautstärke. Läuft weiter, wenn die App zu ist.
6. **Wetter**: Uhrzeit, Wetter jetzt mit Temperatur, heute in vier
   Blöcken, die nächsten drei Tage. In der Welt: Sonne wandert, Nacht wird
   dunkel, Regen mit Tropfen und Rauschen.
7. **Fähigkeiten**: Kontakte → Dente / Tio Beto / Dra. Helena / Dr. Saulo
   → Knopf unter SCHREIBEN (Preis, danach Wartezeit, gesperrt zeigt den Rang).
   Schneller testen: `RioUhr.Tempo = 30f` (Uhr springt nicht mehr).

### Was wo

| Teil | Daten (Assets) | Code |
|---|---|---|
| Hehler | `Shops/Hehler` (Katalog mit Faktoren je Viertel-Art und Tageszeit, Treffpunkte, 25 Waren) | `RioHehler`, `RioAppHehler`, `RioHehlerWare`, `RioHehlerKatalog` |
| Viertel zur Laufzeit | `Resources/RioViertel` (aus `RioDistricts` gebacken) | `RioViertel` |
| Aktien | `Shops/Aktien` (8 Werte: IMPR, SOBR, GNBR, PATL, MRTL, RIOC, SMBT, CRNV) | `RioBoerse`, `RioAppBoerse`, `RioBoersenWert`, `RioLinienChart` |
| Wetten | `Shops/Wetten/Wetten.asset` (8 Teams, Spielplan, Marge, Höchsteinsatz je Rang 500 … 25.000) | `RioWettbuero`, `RioAppWetten`, `RioWettDaten` |
| Radio | `Shops/Radio` (4 Sender), `Klaenge/Radio` (8 WAV), Mixer-Gruppe **Radio** in `RioKampf/Resources/RioMixer` | `RioRadio`, `RioAppRadio`, `RioRadioSender` |
| Wetter, Uhr | `Resources/RioWetterDaten`, `Daten/Regen.mat` | `RioWetter`, `RioTageslauf`, `RioUhr`, `RioAppWetter` |
| Fähigkeiten | `Daten/Faehigkeit_*.asset`, eingetragen in den Kontakten | `RioFaehigkeit`, `RioKontaktDienste`, `RioFahndung` (mit `RioSicherheit`) |
| Prefabs | `Prefabs/Vollbild/App_Hehler, App_Aktien, App_Wetten, App_Radio, App_Wetter` | Werkzeug: `RioHandyPlusWerkzeug` |

Neue Kontakte: **Dra. Helena** (Ärztin) und **Dr. Saulo** (Anwalt), mit
Platzhalter-Porträt.

### Schnittstellen für Missionen und andere Systeme

```csharp
RioUhr.ZeitGeaendert += minute => …;        // TimeChanged, auch StundeGeaendert, TagGeaendert
RioWetter.WetterGeaendert += (alt, neu) => …; // WeatherChanged; RioWetter.Setzen(RioWetterArt.Regen, 60)
RioBoerse.Ereignis("IMPR", -12f, "Chef verhaftet");  // Kurssprung; EreignisGemeldet hört zu
RioHehler.Verkauft += (ware, menge, betrag) => …;
RioWettbuero.Ausgewertet += wette => …;
RioKontaktDienste.Genutzt += (kontakt, faehigkeit) => …;
RioRadio.InsAuto(wagen); RioRadio.Wechseln(+1); RioRadio.AusDemAuto();  // fürs Auto
```

Automatisch: Casa Império abgeriegelt → IMPR −9 %; Beute aus der Casa
Império / Yacht Soberana gestohlen → IMPR / SOBR fallen je Teil (höchstens
25 % je Kursschritt).

### Eingriffe in bestehende Skripte

| Datei | Was |
|---|---|
| `RioUhr` | Ereignisse ZeitGeaendert/StundeGeaendert/TagGeaendert, `Gesamtminuten`, `Stunde`, `Wochentag`, `Tagesdatum`; `Tempo` ist jetzt eine Eigenschaft (Ändern lässt die Uhr nicht mehr springen). |
| `RioKontakt` | Feld `faehigkeit`. |
| `RioAppKontakte` | Knopf „Fähigkeit" im Profil. |
| `RioHandyVorlagen` | Kontakte Helena und Saulo. |
| `RioHandyHeim` | Ab 13 Apps 4 Reihen zu 4, Uhr und Hinweis rücken zusammen. |
| `RioHandyErzeugen` | 11 neue Symbole (App_Hehler … Regen, Mond, Play, Pause). |
| `RioShopApp` | Haken `StandExtra`, `KartenBild`, `Platzhalter`, `BildZusatz` (für Chart und Icons); Bild aus, wenn es keins gibt. |
| `RioShopWelt` | `Figur()` ist `internal`. |

### Platzhalter und offen

* **Fahndung, Kameras/Alarm, Fahrzeuge gibt es noch nicht.** `RioFahndung`
  (Sterne) und `RioSicherheit` (Alarm aus) sind Platzhalter mit
  Ereignissen; Polizei und Kameras müssen sie abfragen. Der Fluchtwagen
  ist das Modell `valente_gt.glb`, **nicht fahrbar**, mit Marker; ein
  Fahrzeugsystem hört auf `FluchtwagenAngefordert` und setzt
  `FluchtwagenUebernommen = true`. Das Modell hat beim Import leere Bounds
  (wird sonst weggeschnitten) - beim Spawnen behoben, am Import sollte
  es Felix/wer es importiert hat sich ansehen.
* **Radio-Titel** sind gerechnet (12 s je Titel, Talk ist Silben-Gebrabbel),
  Feld `titel` im Sender gegen echte Musik tauschen, `istPlatzhalter` aus.
* **Bilder** der Hehler-Beute sind Platzhalter (Drogen und Zigarren zeigen
  die Inventar-Icons).
* Treffpunkte des Hehlers aus der Viertel-Mitte, mit der echten Map
  abgleichen (Felix).
* Kurse, Wetter-Verlauf vor dem Start und Wetten aus einer alten Sitzung
  werden gerechnet bzw. beim Laden ausgewertet; die Uhr selbst wird nicht
  gespeichert (startet 09:00).
* Tag/Nacht: Die Szenen-Sonne gilt als „Mittag bei Sonne"; ausschalten mit
  `RioWetterDaten → Tageslauf Licht`.
* Test auf dem Gerät.

## Handy: Browser „RioNet“ mit Fake-Websites (Bence)

> **Abgelöst** durch den Abschnitt „Handy-Browser: RioWave und Submundo“
> (17.12.2026) weiter unten. RioNet ist jetzt RioWave; das Menü heißt
> `Browser einrichten (RioWave + Submundo)`. Der Rest hier ist Historie.

Stand 16.12.2026, MVP. Die website-artigen Apps sind jetzt **Lesezeichen**
in einem Browser: Clothing, Imóveis, Escort, Armas, Hehler, Wetten,
Aktien. Neue App **RioNet** (Globus) im Homescreen nach der Karte. Die
Basis-Apps (Nachrichten, Kontakte, Karte, Banco, Einstellungen, Radio,
Wetter) sehen aus wie vorher. **Kauf-, Inventar- und Banco-Logik sind
unverändert**: Jede Seite ist das alte Shop-Prefab, das in einen
billigen 2000er-Rahmen eingebaut wird. Im Editor im Play Mode getestet,
quer (2960×1440) und hoch (1440×2960): alle Seiten, Pop-ups,
Zurück-Reihenfolge, Lesezeichen, Kauf über Banco. Kein neues Paket, keine
GIFs oder Videos, keine Downloads.

### Einrichten

`Tools → Rio → Handy → RioNet einrichten` (ist schon gelaufen). Mehrfach
ausführbar: Geänderte Werte bleiben, nur fehlende Dateien kommen dazu.
Es trägt die 7 Lesezeichen im Handy ein und legt die RioNet-App an.
`… RioNet neu (überschreibt)` setzt Websites, Pop-ups und Schlagzeilen
auf die Tabellen im Code zurück. Shop- und Handy-Erweiterungs-Werkzeug
lassen Lesezeichen jetzt in Ruhe, wenn sie noch einmal laufen.

### Ausprobieren

1. Play, Handy (P). Der Homescreen hat 17 Apps in 5 Spalten.
2. **Armas** antippen: Der Browser öffnet direkt
   `http://www.armas-baratas.rio/`. Der Ladebalken braucht 0,3–0,8 s,
   manchmal kommt „Seite lädt langsam …“ (gelb).
3. Leiste: **‹** zurück, **›** vor, **⟳** neu laden, Adressfeld (Tippen
   führt zur Startseite), **★** Lesezeichen, Banco-Kontostand, **X**.
4. **Zurück** (auch die Android-Taste) schließt der Reihe nach: Pop-up,
   Detailseite im Shop, vorige Seite, Startseite. Auf der Startseite
   schließt Zurück den Browser.
5. **Startseite „Achei!“** (`www.achei.rio`): Suchmaschinen-Parodie mit
   Kacheln für alle Lesezeichen, „Finden!“, „Überrasch mich“ und
   Schlagzeilen-Laufband.
6. **Werbebanner** links und rechts (hoch: unten) führen auf andere
   Seiten. Darunter sind vier Fake-Seiten ohne Shop: Você Ganhou,
   Crédito na Hora, Antivirus Grátis, Solteiros Copacabana.
7. **Pop-ups**: Es ist höchstens eins offen, frühestens alle 8–15 s, die
   Chance ist je Seite einstellbar. Beim Laden, bei offener Rückfrage
   und auf einer Detailseite (Kauf) kommt keins. Das kleine X und Zurück
   schließen es. Der Knopf im Pop-up führt auf eine Fake-Seite.
8. Unbekannte Adresse: 404-Seite mit „Zur Startseite“.

### Was wo

| Teil | Daten (Assets) | Code |
|---|---|---|
| Browser | `Prefabs/Vollbild/App_RioNet.prefab` | `RioAppBrowser` (Rahmen, Verlauf, Laden, Seitenbau, Effekte, Pop-ups) |
| Website-Look | `Shops/RioNet/Seite_*.asset` (11 Seiten) | `RioSiteTheme` (ScriptableObject, Menü *Rio/Handy/RioNet-Seite*) |
| Suchmaschine, Pop-ups, Schlagzeilen, Ladezeiten | `Shops/RioNet/RioNet.asset` | `RioNetDaten` |
| Formen (Sterne, Sticker, Flammen, Herzen, Rahmen, Muster) | `Resources/RioNetAtlas.png` (1024², ASTC, mit Mipmaps) | `RioNetGrafik` (rechnet den Atlas als SDF, gestochen scharf) |
| Lesezeichen im Handy | `Resources/RioHandyMittel.asset` (Feld `adresse` je App) | `RioHandyMittel.App.adresse`, `RioHandy.WebOeffnen(adresse)` |
| Werkzeug | | `Editor/RioNetWerkzeug` |

Adressen: `armas-baratas.rio`, `sem-perguntas.rio` (Hehler),
`imoveis-top10.com.rio`, `aposta-certa.rio`, `moda-mega-liquida.rio`
(Clothing), `encontros-vip.rio` (Escort), `bolsa-do-povo.rio` (Aktien).

### Neue Website anlegen

1. Rechtsklick in `Shops/RioNet` → *Create → Rio → Handy → RioNet-Seite*.
2. Adresse, Logo, Slogan, Farben, Schrift, Form, Muster und Effekte
   (Flammen, Glitzer, Grinser, Matrix, Neon, Countdown, Herzen, Ticker,
   Blinken) eintragen. Lauftexte und Sticker sind einfache Textlisten.
3. **Mit Shop**: Feld `seite` = ein Vollbild-Prefab (z. B. ein neuer
   `RioShopApp`-Katalog). **Ohne Shop**: Fake-Titel, -Text, -Knopf und
   Ziel ausfüllen.
4. In `RioNet.asset` unter `seiten` eintragen. `werbung` verlinkt andere
   Seiten als Banner.
5. Als Handy-App: In `RioHandyMittel` einen Eintrag mit `vollbild` =
   `App_RioNet` und `adresse` = die neue Adresse. Aus Code geht
   `RioHandy.Da.WebOeffnen("www.…rio")`.

### Eingriffe in bestehende Skripte

| Datei | Was |
|---|---|
| `RioVollbild` | Farbpalette je Website (`Farben`, `FarbenSetzen`), App ohne eigene Leiste, App darf Knöpfe und Liste für den Fokus filtern, `Oeffnen(vorlage, adresse)`. |
| `RioVollbildApp` | Virtuelle Haken `EigeneLeiste`, `Ziel(adresse)`, `KnopfErlaubt`, `ListeErlaubt`, `Beschaeftigt`. |
| `RioShopApp` | `AkzentStil` (Akzent je Website), `Beschaeftigt` bei offener Detailseite, Preise und Texte bleiben auf jeder Palette lesbar. |
| `RioUi` / neu `RioUiStil` | Optionaler Stil je Teilbaum (Schrift, eckige Kanten, Kontrast). Ohne Stil bleibt alles wie vorher. |
| `RioHandy`, `RioHandy.Vollbild` | Adresse an den Browser durchreichen, Website-Prefabs beim Start vorwärmen, `WebOeffnen`. |
| `RioHandyHeim` | Ab 17 Apps 5 Spalten. |
| `RioHandyErzeugen` | Globus-Symbol `App_RioNet`. |
| `RioShopWerkzeug`, `RioHandyPlusWerkzeug` | Überschreiben Lesezeichen nicht mehr. |

### Offen

* **Comic-Schrift**: „Billig“-Seiten nutzen LiberationSans (liegt bei
  TextMeshPro). Eine echte Comic-Schrift (OFL) wäre ein Download, das
  steht noch aus.
* Die Shops in den Seiten sind die alten Prefabs mit Website-Farben. Ein
  eigenes Karten-Layout je Seite wäre der nächste Schritt.
* Effekte laufen nur auf der sichtbaren Seite; auf dem Gerät messen
  (Atlas ≈ 1,3 MB mit Mipmaps, jede Seite hat eigene Canvases für die
  Animationen).
* Hehler-Seite: Der Hacker-Regen liegt leise auch hinter dem Inhalt. Wenn
  er stört, in `RioAppBrowser.MatrixBauen` den zweiten Aufruf streichen.
* Test auf dem Gerät.

## Handy-Browser: RioWave und Submundo (Bence)

Stand 17.12.2026, MVP. Zwei Browser auf derselben Klasse `RioAppBrowser`:
**RioWave** (umgebautes RioNet: öffentlich, billig, laut, Werbung,
Pop-ups) und **Submundo** (zweite Instanz mit eigenem Rahmen: privat,
`.sub`-Adressen, schwarz/dunkelgrau/rot, ruhig, Krypto-Leiste oben). Alle
Spieltexte Englisch (ab und zu „Obrigado“), Währung R$, nur erfundene
Marken. Code-Kommentare deutsch. Im Editor im Play Mode getestet, quer und
hoch.

### Einrichten

`Tools → Rio → Handy → Browser einrichten (RioWave + Submundo)`
(`Editor/RioNetWerkzeug.cs`, ist schon gelaufen). Setzt bei jedem Lauf
alle Seiten auf die Tabellen im Code, legt die Kataloge Autos, Verstecke
und Daten samt Prefabs an, dazu `Resources/RioKrypto.asset` und die
Symbole `App_RioWave` (drei bunte Wellen) und `App_SUBMUNDO` (kantiges
rotes S). Räumt den Homescreen auf. Voraussetzung: „Alles einrichten“ und
„Handy-Erweiterung einrichten“ sind gelaufen.

`Tools → Rio → Handy → Basis-Apps neu bauen (Homescreen bleibt)`
(`Editor/RioNetWerkzeug.Basis.cs`, ist schon gelaufen): baut die Prefabs
der Basis-Apps (Nachrichten, Kontakte, Karte, Kamera, Galerie,
Einstellungen, Bank) und `Anruf.prefab` mit den englischen Texten neu.
Reihenfolge, Farben und Symbole im Homescreen bleiben.

Test-Menü (nur Play Mode): `Tools → Rio → Handy → Krypto testen →` Woche
weiter, Pump, Crash, Rugpull, YOU ARE FUCKED WEEKEND, Eingang, + R$ 500
Bargeld.

### Homescreen

9 Apps: Messages, Contacts, Map, **RioWave**, **Submundo**, Camera,
Gallery, Radio, Settings. Die internen Namen bleiben deutsch (Schlüssel
für Werkzeuge und Prefabs `App_<name>`); angezeigt wird
`RioHandyTexte.App(name)`. Datum, Uhr-Texte, Anrufe, Kontakte,
Dienste, Radio und Einstellungen sind englisch. Banco, Clothing, Imóveis, Armas, Hehler,
Aktien, Wetten und Wetter sind keine Apps mehr; ihre Logik läuft als
Website weiter. Escort ist gelöscht (Skripte, Profile, Prefab, Symbol,
Seite, Treffpunkt in der Welt).

### RioWave

| Adresse | Seite | Bezahlen |
| --- | --- | --- |
| `www.riowave.rio` | Start: Suchmaschine, Riesenlogo, Laufbänder, Sticker, Besucherzähler, Werbung an den Rändern und zwischen den Kacheln | – |
| `www.megasale-wear.rio` | Kleidung (alte Shop-App) | Banco |
| `www.dreamhomes-top10.rio` | Immobilien | Banco |
| `www.goalgamble.rio` | Sportwetten | Bargeld oder Banco (Auswahl) |
| `www.peoples-exchange.rio` | Börse, nur Aktien | Banco |
| `www.banco.rio` | Banco: Kontostand, Senden, Empfänger, Verlauf (grau/braun, grün) | – |
| `www.lucky-lagoon.rio` | Casino: Slots und Roulette, Chips | Einzahlen bar oder Banco, Auszahlen auf Banco |
| `www.weathernow.rio` | Wetter: immer „Look outside, you bastard.“ | – |
| `www.turbo-tonys.rio` | Autohändler (Katalog) | Banco |
| you-won, cash-in-a-flash, free-antivirus, lonely-hearts | Fake-Seiten, keine Ware | – |

Pop-ups (7, in `Shops/RioNet/RioWave.asset`) mit Tricks (`RioNetTrick`):
X flieht, zweites Pop-up, Bildschirm bebt, Seite lädt neu, Download hängt
bei 72 %. Frühestens alle 8 s. Zurück schließt immer zuerst das Pop-up.
Pop-ups fassen nie Geld oder Spielstand an.

Casino-Quoten (`RioAppBrowser.Casino.cs`): Paar 11 % (×2), Jackpot 1 %
(×20), Farbe 30 % (×2), Grün 2 % (×14). Auf Dauer gewinnt das Haus.

### Submundo

* `submundo.sub`: schmale Seitenleiste (Home, Categories, Messages, My
  Account, Settings), Logo, Suche, Kategorien (Weapons, Drugs, Money,
  Data, Misc), Verzeichnis, rot-schwarze Rio-Nacht. Keine Werbung.
* Krypto-Leiste auf jeder Seite: 4 Coins, Kurs in R$, Pfeil. Bei YAFW
  großes rotes Banner darunter.
* `armas.sub`: „Everything your heart desires.“ Premium (`rangNoetig` ≥ 3)
  wird erst eine Rangstufe vorher sichtbar. Produktbilder gezeichnet
  (`RioPanorama.WaffenBild`): dunkles Studio, rotes Licht, Silhouette je
  Pistole/SMG/Gewehr/Munition/Weste, Premium mit Gold. Keine
  Platzhalter-Schilder mehr.
* `sem-perguntas.sub`: Hehler. Auszahlung wählbar: Bargeld oder Krypto.
* `safehouses.sub`: Verstecke, Waffenlager, Drogenlabore (Katalog).
* `data-vault.sub`: Daten und Baupläne. Kauf = Besitz in `RioKaeufe`,
  noch ohne Folgefunktion.
* `wallet.sub`: Gesamtwert mit Verlauf, Coin-Liste, Receive/Send/Buy.
  Kaufen mit Bargeld, Verkaufen als Gegenstück. Eigene Adresse `sub1q…`.

Bezahlt wird in Submundo nur bar oder mit Krypto, nie über Banco.

Rückfragen, Zahlart-Auswahl und Meldungen haben in Submundo einen eigenen
Look (`RioVollbild.FrageStil`, gesetzt über `RioVollbildApp.Stil`):
schwarzes Fenster mit roter Kante, Ja rot, zweite Wahl silbergrau,
Warnung weinrot. RioWave und alle anderen behalten den Standard.

### Krypto und Zahlung

* `Resources/RioKrypto.asset` (`RioKryptoDaten`): Piece1Coin, Etheon,
  PuppyCoin, Solvex mit Startkurs, Wochenschwankung (wenige %) und
  Chancen/Faktoren für Pump, Rugpull, Crash und YAFW.
* Kurse, Bestände, Banco-Verlauf: PlayerPrefs `Rio.Geld.Zusatz.1` (JSON).
  Bargeld ist das Welt-Bargeld (`RioInventar.Bargeld`, nicht gespeichert).
* `RioZahlung` ist die eine Geld-Schnittstelle für Bargeld, Banco und
  Krypto: `Stand`, `Reicht`, `Abbuchen(art, betrag, text, out fehler)`,
  `Gutschreiben`. Jede Seite trägt `zahlarten` im Theme. Erlaubt sie
  mehrere, fragt `RioVollbild.Wahl` nach der Zahlart.

### Wichtige Dateien

| Datei | Inhalt |
| --- | --- |
| `Scripts/Vollbild/RioAppBrowser.cs` | Browser-Kern, Pop-ups, Lesezeichen (veraltete fallen auf die Standardliste zurück) |
| `RioAppBrowser.Welle.cs` | RioWave-Startseite |
| `RioAppBrowser.Portal.cs` | Submundo-Rahmen, Seitenleiste, Krypto-Leiste |
| `RioAppBrowser.Konten.cs` | Banco und Wallet |
| `RioAppBrowser.Casino.cs`, `RioAppBrowser.Cidade.cs` | Casino, Wetter |
| `RioAppKatalog.cs`, `RioKatalogArtikel.cs`, `RioPanorama.cs` | Katalog-Shops und ihre gezeichneten Produktbilder |
| `Scripts/RioZahlung.cs`, `RioGeld.Wallet.cs`, `RioKryptoDaten.cs` | Geld-Schnittstelle, Wallet, Krypto-Werte |
| `Editor/RioNetWerkzeug.cs`, `RioNetWerkzeug.Portale.cs` | Einrichten, Krypto-Test-Menü |

### Offen

* Autos, Verstecke, Daten und Baupläne sind nur Besitz, ohne Funktion in
  der Welt (`RioGut` liegt außerhalb des Handys).
* Keine Comic-Schrift (wäre ein Download); RioWave nutzt LiberationSans
  fett/kursiv.
* `Docs/RioMVP/` (Bericht vom 16.12., portugiesische Texte) ist veraltet.
* Außerhalb des Handys ist noch deutsch (HUD: OPTIONEN, DEV, „Rang:“,
  Waffenname „Faust“). Laut Auftrag nichts außerhalb des Handys umgebaut.
* Test auf dem Gerät.

## Movement: Gehen, Rennen, Sprinten (Bence)

Stand 07.12.2026, MVP. Baut auf `BlockCharacterController` und
`RioFigurAnimator` auf, ersetzt nichts. Neu ist die Gangart **Rennen**
(3,0 m/s) zwischen Gehen und Sprint. Gehen, Sprinten und die
Waffen-Clips sind unverändert. Im Editor im Play Mode gemessen, **auf
einem Android-Gerät nicht** (siehe Offen).

### Steuerung

| | Gehen | Rennen | Sprinten |
|---|---|---|---|
| Stick (Pad, später Touch) | wenig Ausschlag (bis 0,55) | viel Ausschlag | Stick drücken (L3), halten oder umschalten |
| Tastatur | WASD + **Alt** gehalten | WASD | WASD + **Shift** |

Der Ausschlag wählt das Tempo stufenlos: 0,85 m/s (kleinster Ausschlag)
bis 1,70 m/s bei 0,55, dann bis 3,00 m/s bei vollem Ausschlag. Sprint ist
4,40 m/s. Im Anschlag, geduckt, liegend und mit offenem Handy bleibt es
beim Gehen wie vorher.

### Was wo

| Datei | Was |
|---|---|
| `Tools/blender/figur_bewegung.py` | Neuer Clip `rennen()`: 3,0 m/s, 0,72 s Zyklus, 167 Schritte/min, kurze Flugphase. |
| `Assets/RioFigur/Editor/RioFigurImport.cs` | „Rennen“ als Schleife. |
| `Assets/RioFigur/Editor/RioFigurController.cs` | Laufbaum (1D über `Speed`, bis 12.12. `Tempo`): **Stehen 0 · Schlendern 0,85 · Gehen 1,70 · Rennen 3,00 · Sprinten 4,40**. Der Stand läuft im Baum so schnell, dass sein Zyklus so lang ist wie das Schlendern; sonst zöge er den Gang in die Zeitlupe. |
| `Assets/RioFigur/Scripts/RioFigurAnimator.cs` | `Speed` gedämpft per `SetFloat(…, dampTime, dt)`; Schrittrate mit Rennen, gerechnet von den Clip-Tempi (Konstanten) und mit Ausgleich für die Dämpfung; Tempo-Deckel, solange der Clip Anlaufen spielt. |
| `Assets/_Project/Scripts/Player/BlockCharacterController.cs` | Analoge Gangwahl, Sprint halten/umschalten, SmoothDamp, sanftere Beschleunigung über Gehtempo, Boden fangen auf Treppen, Rutschen an steilen Hängen. **Felix Bescheid geben** (nur dazugekommen, siehe Eingriffe). |

Neu bauen wie immer: Blender-Befehl oben unter „Spielfigur → Bauen“,
dann FBX neu importieren und **Tools → Rio → Figur-Controller bauen**.

### Werte zum Tunen

Alles am `Player` im Inspector. Die Szene speichert die Werte selbst und
überstimmt das Skript.

| Komponente | Feld | Jetzt | Wirkung |
|---|---|---|---|
| BlockCharacterController | `walkSpeed` / `runSpeed` / `sprintSpeed` | 1,70 / 3,00 / 4,40 m/s | Tempo der Gangarten. `runSpeed` frei (die Schrittrate passt sich an); Gehen und Sprint besser lassen, Anlaufen und Abbremsen sind für 1,70 gerechnet. |
| | `gehAusschlag` | 0,55 | Bis hier Gehen, darüber Rennen. |
| | `langsamTempo` | 0,85 m/s | Tempo beim kleinsten Ausschlag. |
| | `sprintUmschalten` | aus | An: Sprint-Taste schaltet um statt halten. |
| | `gehenTaste` | Left Alt | Tastatur: gehen statt rennen. |
| | `beschleunigung` / `abbremsen` | 6 / 8 m/s² | Bis Gehtempo. 6 gehört zum Clip Anlaufen. |
| | `laufBeschleunigung` / `laufAbbremsen` | 3,5 / 5 m/s² | Über Gehtempo. Schneller heißt mehr Fußgleiten beim Mischen. |
| | `tempoGlaettung` | 0,10 s | SmoothDamp-Zeit; 0 = gleichmäßig wie vorher. |
| | `turnSmoothing` / `sprintDrehen` | 0,08 / 0,15 s | Drehen in die Laufrichtung (kamerarelativ), im Sprint träger. |
| | `bodenFangen` | 0,40 m | Treppab/über Kuppen an den Boden ziehen; 0 = aus. |
| | `rutschTempo` | 4 m/s | Rutschen auf Hängen steiler als Slope Limit; 0 = aus. |
| | `gravity` | −22 m/s² | Schwerkraft. |
| CharacterController | `Step Offset` / `Slope Limit` | 0,35 m / 50° | Stufenhöhe, steilster begehbarer Hang. |
| RioFigurAnimator | `tempoGlaettung` | 0,05 s | dampTime für `Speed` im Animator. |

### Gemessen

Play Mode, Teststrecke hoch über der Stadt (Bahn, Treppe 12 × 18 cm, Hang
25°, Hang 60°), Pad und Tastatur simuliert. Fußgleiten: der tiefere
Fußballen, solange er am Boden steht.

| Fahrt | Tempo | Fußgleiten (Median / 75 %) | in der Luft |
|---|---|---|---|
| Stick 0,30 / 0,55 / 0,80 / 1,0 | 1,14 / 1,66 / 2,55 / 3,00 m/s | 0,00–0,02 / bis 0,07 m/s | 0 Bilder |
| Sprint (L3, Shift, umgeschaltet) | 4,40 m/s | 0,04 / 0,06 m/s | 0 |
| Treppe ab / auf, rennend | 3,00 m/s | 0,01 / 0,02 m/s | 0, kein „Springen“ |
| Hang 25° ab (Sprint) / auf | 4,40 / 3,00 m/s | — | 0 |
| Hang 60° | rutscht bis unten | — | — |
| Tastatur W / W+Alt / W+Shift | 3,00 / 1,70 / 4,40 m/s | 0,01 / 0,01 / 0,04 m/s | 0 |

Beschleunigung ohne Sprung: höchstens 6 m/s² bis Gehtempo, 3,5 darüber,
Bremsen 5 bzw. 8. Aus dem Stand ins Rennen 90 % nach 0,6–0,8 s, vom
Rennen in den Sprint nach 0,7 s (aus dem Stand gerechnet gut 1 s).

**Rest-Gleiten beim Hochbeschleunigen:** Beim Anfahren ins Rennen
rutscht der Standfuß rund 0,5 s lang mit 0,2–0,6 m/s (Mittel 0,19). Das
liegt am Blend Tree selbst: Gehen steht 57 % des Zyklus am Boden, Rennen
36 %, und beim Mischen wandert der Standfuß eine feste Strecke. Langsamer
beschleunigen verteilt sie nur (darum `laufBeschleunigung` 3,5). Vorher
war das beim Übergang Gehen → Sprint dasselbe; ganz weg ginge es nur mit
Fuß-Festhalten per IK.

### Annahmen, bitte bestätigen

1. **Der Speed-Parameter hieß zuerst `Tempo`.** Seit 12.12.2026 heißt er
   `Speed` (Abschnitt „Sprint mit Waffe“).
2. **Stand bleibt auch ein eigener Zustand** (mit Anlaufen, Abbremsen auf
   dem Schritt und Pausen). Im Baum steht er zusätzlich bei 0, für
   weiches Anfahren und Ausrollen ohne diese Clips.
3. **WASD ist Rennen**, Alt gehalten ist Gehen. Vorher war WASD Gehen.
4. **Eigener Clip Rennen statt Mixamo** (Mixamo braucht eine Anmeldung).
5. **SmoothDamp mit Obergrenze:** weich an den Enden, dazwischen höchstens
   die eingestellte Beschleunigung. Das Anhalten auf dem Schritt bremst
   weiter gleichmäßig, sonst stünde der Fuß dabei nicht.
6. **Min Move Distance 0:** Die Steuerung setzt das am CharacterController
   selbst. Mit 0,001 verschluckte er kleine Schritte, die Figur ruckte
   beim Anfahren auf 0,2 m/s.

### Eingriffe in bestehende Skripte

| Datei | Was |
|---|---|
| `BlockCharacterController` | Nur dazugekommen: Felder (Rennen, Gangarten, Boden), `Gangtempo`, `SprintAktiv`, `SprintPressed`, `BodenSpalt`, `TempoDeckel`; das Tempo zieht per SmoothDamp nach statt MoveTowards (mit `tempoGlaettung` 0 wie vorher); `minMoveDistance = 0` in Awake. Eingabe weiter über `ReadMoveInput`/`SprintHeld`, dort dockt der Touch-Stick aus dem Stash unverändert an. **Felix Bescheid geben.** |
| `RioFigurAnimator`, `RioFigurController`, `RioFigurImport`, `figur_bewegung.py` | Rennen, Stand im Baum, gedämpftes Tempo, Schrittrate, Tempo-Deckel im Anlauf. |

### Offen

* **60 FPS auf einem Android-Gerät:** nicht geprüft, es war weder ein
  Handy noch ein Emulator da; Bence hat den Test am 07.12. auf später
  verschoben. Die Development-APK mit dem Movement liegt fertig in
  `Builds/PROJECT_RIO_Handy.apk` (07.12.). Prüfen: Handy mit
  USB-Debugging anschließen, APK installieren, Profiler verbinden,
  rennen, Treppe, Hang. Teuer sind je Bild nur ein SphereCast und bei
  steilem Boden ein Raycast, ohne Speicherabfall.
* Touch-Stick: liegt im Stash „Touch-Steuerung 04.12.“ und liefert über
  `ReadMoveInput` schon den Ausschlag; Sprint per Umschalten bräuchte dort
  einen Tipp-Knopf statt Halten.

## Zielen, Nahkampf, HUD und Handy-Feinschliff (Bence)

Stand 08.12.2026. Sechs Punkte auf einmal: HUD aufgeräumt, Waffen beim
Zielen je Typ realistisch gehalten, Faust-Nahkampf mit eigenen Clips und
neuen Tönen, im Handy Galerie-Fehler behoben, Einstellungs-App nur noch
fürs Handy, Rahmen und Display sauber. Alles im Editor im Play Mode
getestet, **auf dem Gerät nicht** (siehe Offen).

### Ausprobieren

1. **HUD:** Play. Oben links kein Haltungs-Icon, rechts keine
   Waffen-/Munitionstafel. C, X (Hocken, Liegen), Nachladen, MG-Hitze
   gehen weiter; leer geschossen kommt „Keine Munition“ in der Mitte.
   Zurückholen: am `RioKampfHUD` (legt sich selbst an, im Play Mode unter
   „RioKampfHUD“) `zeigeMunition` / `zeigeHaltung` anhaken.
2. **Waffenhaltung:** jede Waffe wählen, rechte Maustaste / Zielen. Pistole
   beidhändig (Isosceles), schwere Pistole im Weaver-Anschlag, MP, Gewehre,
   Schrotflinte und MG mit Schaft an der Schulter und Stützhand am
   Vorderschaft bzw. an der Pumpe, Kopf an den Schaft geneigt; der
   Werfer liegt auf der Schulter. Gezogen ohne Zielen: tiefe Bereithaltung
   mit beiden Händen (Langwaffen).
3. **Nahkampf:** Faust wählen (Waffenrad), dreimal schnell tippen bzw.
   klicken: Jab, Cross, Haken. Halten: schwerer Schlag. Testgegner: **F7**
   (Schießstand, je ein Dummy 2 m weit links und rechts). Messer:
   Animation wie vorher, neue Töne.
4. **Galerie:** Handy, Kamera, Auslöser, dann das Vorschaubild unten links
   antippen → Galerie mit dem neuen Foto, Pfeile/Wischen blättern, Zurück.
5. **Einstellungen:** Handy → Einstellungen: Hintergrund antippen (sofort
   neu, auch die Glas-Flächen), Klingelton (Hörprobe; F3 klingelt damit),
   Helligkeit −/+ (nur das Handy wird dunkler), Benachrichtigungen AUS und
   F2: kein Banner, kein Ton, die Nachricht steht im Chat.
6. **Rahmen:** Game-View auf 2400×1080 oder 2960×1440 stellen und das
   Handy öffnen; Ecken, Rahmenbreite, Display-Kante ansehen.

### Waffenhaltung beim Zielen

Recherche (Schießlehre, nicht aus Spielen):

| Waffe | Anschlag | Quelle |
|---|---|---|
| Pistole | **Isosceles**: beide Arme gestreckt, Dreieck vor der Brust, Stützhand umfasst die Schusshand | [Gun Digest](https://gundigest.com/more/how-to/firearm-training/shooting-stances) |
| Schwere Pistole | **Weaver**: Schussarm fast gestreckt, Stützarm gebeugt mit Ellbogen nach unten, Druck-Zug-Spannung | [Wikipedia: Weaver stance](https://en.wikipedia.org/wiki/Weaver_stance) |
| MP, Sturmgewehr, Scharfschützengewehr, MG | Schaft in der Schultertasche, Wange am Schaft, Stützhand am Vorderschaft, Schussellbogen etwas abgespreizt | [Guns.com](https://www.guns.com/news/proper-grip-and-stance-for-ar-15-rifles), [Let's Go Shooting](https://letsgoshooting.org/articles/seven-tips-to-perfecting-the-rifle-standing-position) |
| Pump-Schrotflinte | wie das Gewehr, Stützhand fest an der Pumpe (zieht sie gegen den Rückstoß in die Schulter) | [Mossberg](https://resources.mossberg.com/journal/reduce-recoil-when-shooting-a-tactical-shotgun), [Athlon Outdoors](https://athlonoutdoors.com/article/how-to-hold-a-shotgun/) |
| Raketenwerfer | auf der Schulter, Stützhand vorn am Rohr | — |

Umsetzung **nur über Daten**, eine neue Waffe braucht keinen Code:

* `RioWaffenHaltung` (ScriptableObject, **Create → Rio → Waffenhaltung**,
  liegen in `Assets/RioWaffenrad/Daten/Haltungen/`): zwei Posen
  **Anschlag** (Zielen) und **Bereit** (gezogen, ohne Zielen; Gewicht 0 =
  aus). Je Pose im Brustraum (x rechts, y oben, z vorn, Meter ab dem
  Brustknochen): `anker` (wo der Ankerpunkt der Waffe sitzt), `drehung`,
  Gewicht rechte und linke Hand, Ellbogen-Hinweise, Oberkörper- und
  Kopf-Gewicht, `kopfNeigung` (Wange an den Schaft). Dazu Finger- und
  Handflächenrichtung der Stützhand und `wechsel` (Blendzeit).
* An der Waffe (`RioWaffenDaten`, Kopf „Haltung“): `haltung`,
  `ankerPunkt` (bei Langwaffen die Schaftkappe, Pistole 0) und
  `griffLinks` (Mitte der Stützhand, z.B. Vorderschaft oder Pumpe), beide
  im Raum der Waffe (+Z Lauf, Ursprung am Griff).
* `RioFigurWaffenRig` (hängt `RioFigurWaffenwahl` selbst an) baut zur
  Laufzeit **Animation Rigging**: Two Bone IK für rechte Hand und
  Stützhand, Multi-Aim für Oberkörper und Kopf (Blick auf den Punkt unter
  dem Fadenkreuz). Aus bei Nahkampf, Wechsel, Nachladen und im Liegen.
  Die bestehende Zielneigung (Lauf aufs Fadenkreuz) läuft danach weiter.
* Werte: **Tools → Rio → Waffenrad → Haltungen einrichten** (füllt nur
  Waffen ohne Haltung) bzw. **Haltungen aus Vorlagen setzen**
  (überschreibt, fragt vorher). Vier Haltungen: Pistole_Isosceles,
  Pistole_Weaver, Gewehr_Schulter, Werfer_Schulter.
* Neue Waffe: `haltung` zuweisen, `ankerPunkt` und `griffLinks` am Modell
  ablesen (im Prefab ein leeres Objekt an Schaftkappe und Vorderschaft
  setzen, Position ablesen), fertig.
* Paket neu: `com.unity.animation.rigging` 6.6.0.
* Die abgenommenen Waffen-Clips (Halten, Zielen, Nachladen, Schießen)
  sind **unverändert**; das Rig liegt darüber.

### Nahkampf (Faust)

* **Clips** in `Tools/blender/figur_bewegung.py` (Klasse `Faustschlag`,
  eigene Keys, kein Mixamo — dort wäre eine Anmeldung nötig): `Schlag1`
  Jab links 0,42 s, `Schlag2` Cross rechts 0,48 s, `Schlag3` Haken links
  0,55 s, `SchlagSchwer` mit Ausholen 0,80 s. Deckung mit der anderen
  Hand, Hüfte und Brust drehen mit, beschleunigt bis zum Treffer.
* **Animator:** Ebene „Nahkampf“ (Maske `RioNahkampf`, Override, Gewicht 0)
  mit Leer und den vier Schlägen, gebaut von `RioFigurController`.
  `RioFigurNahkampf` blendet sie mit `CrossFadeInFixedTime`
  (`einblenden` 0,06 s, `ueberblenden` 0,07 s zwischen Schlägen,
  `ausblenden` 0,22 s). Ein Tippen ab 15 % des Schlags wird gemerkt, der
  nächste Schlag startet ab `kettenAb` (62 %) — schnelles Tippen trägt die
  Kombo.
* **Treffer im richtigen Bild:** Animation Event `NahkampfTreffer(int)`
  bei voller Streckung, gesetzt beim Import (`RioFigurImport.SchlagTreffer`:
  Schlag1 36 %, Schlag2 40 %, Schlag3 45 %, SchlagSchwer 52 %). Nur falls
  kein Event kommt, prüft die Zeit 15 % später. Gemessen: 4 von 4 Treffern
  per Event, 0 per Zeit.
* **Töne:** **Tools → Rio → Kampf → Nahkampf-Töne rechnen** schreibt nach
  `Assets/RioKampf/Klaenge/`: `Faust_Schwung_1..3`, `Faust_Treffer_1..3`,
  `Faust_Treffer_Schwer`, `Messer_Schwung_1..3`, `Messer_Treffer_1..3`
  (gerechnet: dumpfer Schlag mit Tiefbass und Hautklatschen, Messer
  heller Zischer und Stich), und trägt sie an Faust und Messer ein.
  `RioKlang.Variiert` nimmt nie zweimal dieselbe Variante und streut
  Tonhöhe und Lautstärke (`tonhoeheStreuung` 0,08 / `lautstaerkeStreuung`
  0,15 an der Waffe). Messer: nur die Töne neu, die Animation (Hand-IK)
  bleibt.

### Handy

Galerie, Einstellungen und Rahmen: siehe Abschnitt „Handy“ (Apps, Aufbau,
Rahmen und Display).

**Galerie-Fehler, Ursache:** Der Knopf reagierte, aber die alte „Ansicht“
legte das Foto genau an die Stelle der Live-Vorschau, mit SELFIE-Schild
und Posen-Knöpfen darüber — direkt nach dem Foto sah das aus wie vorher.
Ohne Foto in dieser Sitzung passierte wirklich nichts (das Bild lag nur
im Speicher), obwohl auf der Platte Fotos lagen. Jetzt: eigene
Galerie-Seite über allem, Kamera-Knöpfe aus, solange sie offen ist (das
Handy prüft Treffer selbst, ohne EventSystem, und hätte sonst den
Auslöser unter der Seite getroffen).

### Eingriffe in bestehende Skripte

| Datei | Was |
|---|---|
| `RioKampfHUD.cs`, `RioKampfHUD.Gefuehl.cs` | `zeigeMunition`, `zeigeHaltung` (aus); Hitzebalken eigenständig; Meldung „Keine Munition“. |
| `RioWaffenDaten.cs` | Felder Haltung, `ankerPunkt`, `griffLinks`; Ton-Varianten und Streuung. |
| `RioFigurWaffenwahl.cs` | hängt `RioFigurWaffenRig` an. |
| `RioFigurNahkampf.cs` | Faust über Clips, Event, Kombo-Puffer, Ton-Varianten; Messer unverändert bis auf Töne. |
| `RioFigurController.cs`, `RioFigurImport.cs`, `figur_bewegung.py` | Ebene Nahkampf, Events, Schlag-Clips. |
| `RioKlang.cs` | `Variiert`. |
| `RioHandy*.cs`, `Apps/RioAppKamera.cs`, `Apps/RioAppEinstellungen.cs`, `Apps/RioHandyAnruf.cs` | Rahmen, Einpassen, Handy-Einstellungen, Galerie, Klingelton. |

Nichts in `Assets/_Project/Scripts/` angefasst.

### Offen

* **Auf dem Gerät prüfen** (kein Handy per adb da): Rahmen-Schärfe bei
  echter Pixeldichte, Tippen aufs Galerie-Bild, Wischen in der Galerie,
  Kombo mit Touch-Tippen.
* Echte Schlag-Töne und Klingeltöne (die gerechneten unter demselben
  Namen ersetzen). Echte Mixamo-Punches, falls gewünscht: unter den Namen
  `Schlag1..3`, `SchlagSchwer` ins FBX, die Events setzt der Import.
* Haltungs-Feinschliff je Modell (`griffLinks` an echten Waffenmodellen
  nachmessen).
* Spielweite Einstellungen bekommen ein eigenes Menü (bewusst nicht
  gebaut).

## Sprint mit Waffe (Bence)

Stand 12.12.2026. MVP: Sprinten ohne Waffe, mit Pistole und mit
Langwaffe. Die Beine bleiben dieselben, nur der Oberkörper wechselt. Kein
neuer Clip, keine neue Ebene. Dazu Ausdauer, der Parameter `Speed` und
Culling Mode Cull Update Transforms. Im Editor im Play Mode getestet,
Android-APK gebaut, **auf dem Gerät nicht getestet** (siehe Offen).

### Ausprobieren

1. Play, Waffe im Waffenrad wählen, **Shift** (Gamepad **L3**) halten und
   laufen:
   * Pistole und schwere Pistole hängen gesenkt an der rechten Hüfte
     (Lauf nach vorn unten), der linke Arm pendelt frei.
   * MP, Sturmgewehr, Schrot, Scharfschütze und MG liegen schräg vor der
     Brust (Port Arms): Schaft unten rechts, Lauf zur linken Schulter.
   * Der Raketenwerfer liegt quer vor der Brust wie im Stand.
   * Ohne Waffe, mit Faust oder Messer: wie bisher.
2. Im Sprint **rechte Maustaste / Q / LT**: Der Sprint bricht ab, und es
   geht direkt in den Anschlag.
3. Im Sprint **Linksklick / RT**: Der Sprint endet sofort; der Schuss
   kommt etwa 0,15 s später, sobald der Oberkörper aus der Sprinthaltung
   ist. Danach (Taste weiter gehalten) geht es zurück in den Sprint.
4. Im Sprint die Waffe wechseln: Die neue Waffe gleitet in 0,15 s in ihre
   Sprinthaltung.
5. Lange sprinten: Nach 10 s ist die Ausdauer leer, die Figur läuft im
   Renntempo (Joggen, 3 m/s) weiter. Mit gehaltener Taste sprintet sie
   wieder, sobald 30 % Ausdauer zurück sind (etwa 2,5 s). Keine Anzeige,
   kein Text.

### Wie es gebaut ist

* **Beine:** unverändert der Laufbaum der Grundebene, jetzt über
  `Speed` (Stehen 0 · Schlendern 0,85 · Gehen 1,70 · Rennen/Joggen 3,00 ·
  Sprinten 4,40 m/s). Die Schrittrate ist an das Tempo gekoppelt
  (`Schritt`), Root Motion ist aus, Foot IK an. An den Beinen und Clips
  ist nichts geändert.
* **`Speed`:** Der Laufparameter hieß `Tempo`. Er ist umbenannt, mit
  allen Bäumen und Bedingungen (11 Stellen im Controller) und allen
  Lesern: `RioFigurAnimator`, `RioFigurSprint`, `RioKonsum`, `RioDummy`.
  Das Werkzeug unten benennt um, wenn noch `Tempo` da ist; der Neubau
  legt gleich `Speed` an.
* **Oberkörper:** Die Ebenen `Waffe` (Maske Rumpf, Kopf, rechter Arm) und
  `WaffeLinks` haben einen neuen Zustand **Sprinten**. Er spielt den
  abgenommenen Clip `Sprinten` unverändert, mit Motion Time =
  `LaufPhase`. Dadurch laufen Rumpf und Arme im Takt der Beine, statt
  steif in der Haltepose zu bleiben.
* **Übergänge:**
  * Halten → Sprinten, wenn `Sprint` und `WeaponType > 0`, 0,15 s.
  * Zurück, wenn `!Sprint`, 0,15 s.
  * Sprinten → Zielen 0,12 s; Sprinten → Nachladen 0,12 s.
  * Aus SchiessenHueft und Schiessen direkt zurück in den Sprint, 0,15 s.
* **Waffe:** Die Lage kommt vom Waffen-Rig (`RioFigurWaffenRig`) über die
  neue Pose **sprint** der Haltung (`RioWaffenHaltung`: `sprintEigen`,
  `sprint`). Sie blendet in 0,15 s von Bereit herüber. Die Werte wurden
  an der sprintenden Figur nachgestellt; setzen kann man sie mit
  **Tools → Rio → Waffenrad → Sprinthaltungen setzen** (ändert nur die
  Sprint-Pose).
* **Neue Parameter** (setzt `RioFigurSprint`, hängt sich über
  `RioFigurWaffe` selbst an):

  | Parameter | Typ | Bedeutung |
  |---|---|---|
  | `Speed` | Float | m/s über Grund (umbenannt aus `Tempo`, setzt weiter `RioFigurAnimator`) |
  | `WeaponType` | Int | 0 keine (auch Faust, Messer, Granate), 1 Pistole, 2 Langwaffe |
  | `Sprint` | Bool | Oberkörper sprintet (Sprint aktiv, ab 2,6 m/s, nicht im Anschlag) |
  | `LaufPhase` | Float | Abspielstand des Laufbaums, 0–1 |

* **Einbauen:** **Tools → Rio → Figur → Sprint mit Waffe einbauen**. Das
  Werkzeug baut in den vorhandenen Controller ein und ist mehrfach
  aufrufbar. „Figur-Controller bauen“ legt die Datei neu an (neue GUID,
  Szene und Kampfmittel zeigen dann ins Leere) und ruft dieselben
  Bausteine, verliert den Sprint also nicht.
* **Kein Schuss aus dem Sprint:** `RioFigurSprint` sperrt den Sprint
  0,35 s nach jedem Abzug (`BlockCharacterController.SprintSperreBis`).
  `RioFigurSchuss` hält den Schuss zurück, solange `SchussWarten`;
  der Tastendruck bleibt bis dahin gespeichert.
* **Waffenwechsel im Sprint:** Das Rig greift schon beim Ziehen der neuen
  Waffe (`RioFigurWaffenwahl.Zieht`). Sonst schwenkte sie einen Moment mit
  dem Sprintarm herum.
* **Ausdauer** (`RioFigurSprint`, Gruppe „Ausdauer“): volle Ausdauer
  reicht 10 s Sprint (`sprintDauer`). Die Erholung setzt 1 s nach dem
  Sprint ein (`erholVerzug`), leer bis voll dauert 5 s (`erholDauer`).
  Leer gelaufen, sperrt sie den Sprint über dieselbe Sperre wie der Abzug
  (`SprintSperreBis`), bis wieder 30 % da sind (`wiederAb`). Die
  Steuerung läuft dann im Renntempo (Joggen) weiter. Gilt mit und ohne
  Waffe. `ausdauerAn` aus = Sprint ohne Grenze. `Ausdauer` (0–1) und
  `Erschoepft` sind für ein späteres HUD lesbar.
* **Culling:** Der Animator der Spielfigur läuft mit **Cull Update
  Transforms** (`RioFigurAnimator.CullingEinstellen`, zur Laufzeit in
  `Awake`, weil die Szene nicht im Repo ist). Vorher stand er auf Always
  Animate, weil die Hülle des Körpernetzes aus der T-Pose stammte: vorn
  und hinten nur 38 cm tief, Arme und Waffe im Anschlag lagen davor, die
  Figur konnte im Bild einfrieren. Jetzt hat das Körpernetz eine Hülle um
  alles, was die Figur ausstreckt (1,9 × 2,0 × 1,3 m im System der
  Hüfte, dreht sich mit).

### Gemessen (Editor, Play Mode)

* **Handgeschwindigkeit relativ zum Körper**, als Maß fürs Ruckeln:

  | Situation | höchstens |
  |---|---|
  | Sprint ohne Waffe (normales Armpendeln) | 4,0 m/s |
  | Sprintstart und -stopp mit Pistole | 3,5 m/s |
  | Sprintstart und -stopp mit Gewehr | 6 m/s |
  | Waffenwechsel im Sprint | bis 8 m/s |

  Beim Gewehr wechselt die Waffe dabei in 0,15 s zwischen Bereit und Port
  Arms. Den Waffenwechsel Bild für Bild verfolgt: Alle Gewichte laufen
  stetig über 0,15 s, es gibt keinen Sprung. Die Spitzen kamen aus
  langsamen Editor-Bildern (bis 29 ms).
* **Abzug im Sprint:** Der Sprint ist im selben Bild aus, der Schuss kommt
  nach 0,15–0,19 s.
* **Ausdauer:** 10 s Sprint (4,4 m/s), dann Joggen (3,0 m/s, `Speed`
  3,0). Bei gehaltener Taste nach 2,5 s wieder Sprint. Im Stand nach 6 s
  wieder voll.
* **Culling:** Im Stand, beim Zielen, mit Handy und im Lauf, dazu die
  Kamera in 30°-Schritten einmal ganz herum und ganz hoch und tief: Die
  Figur war jedes Mal sichtbar und animiert. Die Gegenprobe (Figur aus
  dem Bild, Knochen stehen still) geht im Editor nicht: Auch mit
  weggeschobener Szenenansicht, ausgeblendeter Figur und sogar mit Cull
  Completely an einem Dummy schreibt der Animator im Play Mode weiter.
  Der Editor wendet das Animator-Culling hier also nicht an. **Ob die
  Einsparung greift, zeigt erst ein Build** (Handy oder Emulator).
* **`Speed`:** Laufbaum, Konsum (Sprint-Erkennung) und laufende Dummies
  lesen bzw. setzen ihn.
* **Regression** (Waffenrad, Schuss, Bag, Handy, Beute): unverändert.
* **Android:** APK gebaut, `Builds/PROJECT_RIO_Sprint.apk` (IL2CPP,
  ARM64, 107 MB, 0 Fehler). Kein Gerät angeschlossen, also nicht auf dem
  Handy gestartet.

### Eingriffe in bestehende Skripte

| Datei | Was |
|---|---|
| `_Project/Scripts/Player/BlockCharacterController.cs` (**Felix**) | nur dazu: `Sprintet` (lesen), `SprintSperreBis` (Sperre wie im Anschlag); eine Bedingung in `SprintAktiv` ergänzt. Ohne Leser und Sperre wie vorher. |
| `RioFigurWaffe.cs` | hängt `RioFigurSprint` an; `Sprinten` zählt für den linken Arm wie `Halten`. |
| `RioFigurWaffenRig.cs` | mischt die Sprint-Pose ein; im Sprint schon beim Ziehen an. |
| `RioFigurSchuss.cs` | wartet mit dem Schuss, solange `SchussWarten`. |
| `RioFigurWaffenwahl.cs` | `Zieht` (lesen). |
| `RioWaffenHaltung.cs`, `RioWaffenHaltungWerkzeug.cs`, 4 Haltungen | Pose `sprint`, Vorlagen, Menüpunkt. |
| `RioFigurController.cs`, `RioFigur.controller` | ruft die Sprint-Bausteine, legt `Speed` statt `Tempo` an, Culling über `RioFigurAnimator`. Der Controller ist ergänzt, nur `Tempo` → `Speed` umbenannt. |
| `RioFigurAnimator.cs` | `Speed` statt `Tempo`; `CullingEinstellen` (Cull Update Transforms und Hülle). |
| `RioInventar/Scripts/RioKonsum.cs`, `RioKampf/Scripts/RioDummy.cs` | lesen bzw. setzen `Speed` statt `Tempo`. |

Neu: `RioFigur/Scripts/RioFigurSprint.cs`, `RioFigur/Editor/RioFigurSprintWerkzeug.cs`.

### Offen und Platzhalter

* **Gerätetest zurückgestellt:** Android wird erst ganz am Ende getestet
  (Entscheidung Bence, 12.12.). Bis dahin ist nur das APK gebaut,
  `Builds/PROJECT_RIO_Sprint.apk`. Beim Gerätetest auch prüfen, ob Cull
  Update Transforms greift.
* **Handy/Touch:** Sprint auf dem Telefon geht über den Sprint-Knopf der
  Touch-Steuerung (`RioTouchSteuerung.Sprinten` → `SprintHeld`). Die liegt
  im Stash vom 04.12. und wurde nicht neu gebaut. Ohne sie ist das APK auf
  dem Handy nur mit Gamepad steuerbar. Meine Änderungen an der Steuerung
  berühren andere Zeilen als der Stash.
* **Platzhalter Clips:** Es gibt keine eigenen Sprint-mit-Waffe-Clips. Der
  Oberkörper ist der abgenommene Sprint-Clip, die Waffenlage sind
  IK-Posen. Echte Clips (z.B. Mixamo „Rifle Run“) ließen sich später als
  Motion des Zustands Sprinten einsetzen, je `WeaponType` ein eigener
  Zustand.
* **Platzhalter Ausdauer:** Die Werte (10 s / 5 s / 30 %) sind ein erster
  Wurf, eine Anzeige gibt es nicht.
* **Dummies** laufen weiter mit Always Animate (nur die Spielfigur war
  verlangt). Bei vielen NPCs lohnt dort Cull Update Transforms.
* **Granate:** nicht getestet, sie war nicht im Test-Inventar. Typ 0,
  also wie ohne Waffe.
* **Waffenwechsel im Sprint:** Die neue Waffe ist etwa 0,1 s in der
  Haltepose zu sehen, bevor sie in die Sprinthaltung gleitet.

## Nicht im Repo

`Assets/_Project/Generated/` — erzeugte Meshes und Hausdaten, rund 47 MB.
Entstehen bei festem Seed in Sekunden neu. Nach einem Clone einmal beide
Generatoren laufen lassen.

## Banco-Geldautomat · Bence · 17.12.2026

Der lokale Stand nutzt Assets/RioHandy und Assets/RioInventar. Unter
Assets/RioHandy/Resources/Banco liegen RioGeldautomat.prefab, RioAtmDaten.asset,
vier Meshes und die gemeinsamen URP-Materialien. Felix kann das Prefab frei
platzieren, die lokale +Z-Achse zeigt zum Kunden. Bei der Banco ergänzt
RioGeldautomat die beiden Anker der GLB um eine bedienbare Front. Die kleinen
Versätze berücksichtigen die vorhandenen Gehäuse. RioAtmQuartiere beobachtet
StreamedHouses nach dem statischen Batching. Bei einer Umbenennung von
StreamedHouses oder 19_banco_brasilia die Erkennung erneut prüfen.

RioSchnellleiste bietet Use ATM nach Bag und Lager an. E oder Gamepad X öffnet,
Pfeiltasten oder Steuerkreuz wählen, E/Enter oder A bestätigen, Escape/B oder
Exit schließen. Touch bedient dieselben Felder. Das Ziffernfeld nimmt auch
Zahlentasten an. Die synthetischen Töne und die einfache Greifhand sind Platzhalter.

RioAtmDaten enthält Beträge, Zeiten, Radius sowie das gemeinsame Tageslimit
von R$ 10.000 je laufendem Spieltag nach RioUhr.Tag. Ein neuer Spielstart setzt
die Spieluhr und das Tageslimit zurück. Die Gebühr gilt nur für Abhebungen
an freien Geräten und steht auf null. RioInventarDaten.bargeldLimit ist ein
vorläufiges Auszahlungslimit von R$ 50.000. Andere Beute bleibt unverändert.
RioGeldautomat.Benutzt meldet den ausgegebenen Betrag positiv, Einzahlungen
negativ und die Position. Erst bei Übergabe werden die bestehenden APIs
RioInventar.BargeldDazu und RioGeld.Buchen aufgerufen. Keine Vormerkung.
Das Konto wird wie bisher gespeichert, Bargeld ist an die Spielsitzung gebunden.

### Abnahme

1. Im frischen Play Mode eine der Banken aufsuchen. Die Bankmittelpunkte im
   aktuellen RioHouseWorld liegen bei (-1512, 8.12, -640) und (1800, 9.74, 672).
2. Außen Withdraw, R$ 500, Confirm wählen. Bis Take cash müssen beide Salden
   gleich bleiben. Nach dem Griff Konto −500, Bargeld +500 und genau eine
   Buchung in Statement und der Banco-Seite prüfen.
3. Innen Deposit über Other amount mit 500 testen. Beide Salden müssen wieder
   dem Ausgangsstand entsprechen. Exit, zehn Sekunden Warten, Versetzen der
   Figur sowie Deaktivieren des Geräts vor Übergabe dürfen nichts buchen.
4. Auf Android Safe Area, Touch, Haptik, Sicht auf den Schlitz, Kamera und
   Eingabesperren sowie GC Alloc im Profiler prüfen.

Unity 6000.6.10f1 hat die Assets geladen. Temporäre Bank und nachgeladener
Testblock ergaben je zwei Automaten. Der isolierte Ablauf mit Testsalden und
simulierter Zeit bestand Abheben, Doppeltippen, Einzahlen, Abbruch, Entfernung,
Timeout, Limits, Tageswechsel, Gebühr und geänderte Deckung. Die letzte
Codefassung kompiliert mit Unity-Roslyn. Ein vollständiger Durchlauf mit
echter Figur, Bank-App und Android-Gerät steht noch aus. Nach einem Domain
Reload im laufenden Spiel können HUD und Schnellleiste Referenzen verlieren.
Für die Abnahme den Play Mode frisch starten.
