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
Rutschen des Fußballens, solange er am Boden ist, Median:

| | vorher | jetzt |
|---|---|---|
| Gehen | 0,185 m/s | 0,05 m/s |
| Sprinten | 0,34 m/s | 0,20 m/s |
| Abbremsen / Landen / Stehen | — | 0,01 / 0,00 / 0,00 m/s |
| seitlich je Schritt | 6–7 cm | 0,2–0,3 cm |

Das seitliche Rutschen war ein alter Fehler in `Gang.fuss`: der
Standfuß lief entlang seiner nach außen gedrehten Richtung statt gerade
nach hinten. Kurvenneigung im Sprint bis 9°, im Gehen 2°.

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
   Gamepad.
3. Fadenkreuz ist noch `OnGUI`, für Mobile gehört es auf ein Canvas.
4. Beim Nachladen bleibt das Magazin in der Waffe (nur die Hand bewegt sich).
5. Sprung und Landung laufen im Spiel (Messfahrt), aber noch nicht mit
   eigenen Augen auf dem Telefon angesehen.
6. Beim Abheben schleift der Ballen in Gehen und Sprinten noch 4–5 cm nach
   vorn, bevor er frei ist (Schwungbeginn in `Gang.fuss`). War schon vor
   dem 04.12. so; nicht angefasst, weil Gehen/Sprinten abgenommen sind.
7. Die Figur schwebt 3 cm über dem Boden (Skin des CharacterControllers).
   FussIK setzt die Füße trotzdem auf den echten Boden.
8. Auf der Stelle drehen hat keinen eigenen Clip; die Füße drehen mit.
9. In scharfen Sprintkurven verliert der CharacterController kurz den
   Boden, die Figur zeigt dann einen Bruchteil einer Sekunde „Springen“.

## Nicht im Repo

`Assets/_Project/Generated/` — erzeugte Meshes und Hausdaten, rund 47 MB.
Entstehen bei festem Seed in Sekunden neu. Nach einem Clone einmal beide
Generatoren laufen lassen.
