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
Werte im Skript.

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
* **F6** schaltet die Zielhilfe ab und wieder an (bleibt gespeichert). Mit
  der Maus ist sie ohnehin aus.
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
* **Zielhilfe light** (`RioZielhilfe`): bremst das Fadenkreuz in der Nähe
  eines Gegners und zieht im Anschlag leicht zum Ziel. Scheiben zieht sie
  nicht an.
* **Messer:** Combo aus zwei Hieben und einem Stich, kleiner Schritt nach
  vorn, Ausrichten auf das nächste Ziel (bis 75° neben der Blickrichtung),
  Hitstop 50 ms, Ton, Haptik.
* **Faust:** links, rechts, links; schwerer Schlag beim Halten. Wenig
  Schaden, Gegner taumeln; der schwere stößt sie zurück. Hitstop 30 ms,
  beim schweren 70 ms.
* **HUD** in den Rio-Farben: Fadenkreuz (Lücke wächst mit der Streuung),
  Munition oben rechts (Magazin pulsiert, wenn es knapp wird, Ladebalken,
  „Nachladen“ / „Keine Munition“), Fernrohr, Touch-Knöpfe.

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
| Zielhilfe | Bremse 0,74 bei 2° daneben; im Anschlag 2° → 0,04° in 1,3 s |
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
| `Scripts/RioTrefferEffekte.cs` | Funken, Staub, Löcher: drei Partikelsysteme, `Emit` statt Instanzen. |
| `Scripts/RioKlang.cs` | 12 AudioSources im Pool. |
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
5. Zielhilfe an für Pad und Touch, aus, sobald die Maus bewegt wird.
6. F6 und F7 sind Entwickler-Tasten.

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
* NPCs, die zurückschießen; Treffer-Reaktionen (Ragdoll).
* Rakete als Geschoss mit Explosion, Granate.

## Nicht im Repo

`Assets/_Project/Generated/` — erzeugte Meshes und Hausdaten, rund 47 MB.
Entstehen bei festem Seed in Sekunden neu. Nach einem Clone einmal beide
Generatoren laufen lassen.
