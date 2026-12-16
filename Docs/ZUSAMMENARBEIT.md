# Zu zweit an PROJECT RIO arbeiten

Kurzfassung: **GitHub**. Das Projekt liegt dort als privates Repository, ihr
habt beide eine eigene Kopie auf eurem Rechner, und Git gleicht die
Änderungen ab. Jeder lässt Claude Code in seiner eigenen Kopie laufen.

---

## Einmalig: Repository anlegen (einer von euch)

Das Projekt ist lokal schon ein Git-Repository mit 16 Commits. Es fehlt nur
der Platz im Internet, an den es geschoben wird.

1. Auf **github.com** einloggen (oder kostenlos registrieren).
2. Oben rechts **+ → New repository**.
   - Name: `project-rio`
   - **Private** auswählen
   - **Nichts** ankreuzen — kein README, kein .gitignore, keine Lizenz.
     Das Repository muss leer sein, sonst gibt es beim ersten Push Ärger.
3. **Create repository**.
4. Dann im Terminal, im Projektordner:

```powershell
git remote add origin https://github.com/DEIN-NAME/project-rio.git
git push -u origin main
```

GitHub fragt nach Login. Das läuft über den Browser oder über ein
Personal Access Token — am einfachsten ist, vorher **GitHub Desktop** oder
den **Git Credential Manager** installiert zu haben, dann öffnet sich
einfach ein Fenster.

5. **Freund einladen:** im Repository auf **Settings → Collaborators →
   Add people**, seinen GitHub-Namen eintragen. Er bekommt eine Mail.

---

## Einmalig: beim Freund

Er braucht dasselbe wie du:

- **Unity 6000.6.10f1** — exakt diese Version, sonst schreibt Unity bei ihm
  alle Projektdateien um und ihr habt bei jedem Commit Krach
- **Git** und **Git LFS**
- **Claude Code**

Dann:

```powershell
git lfs install
git clone https://github.com/DEIN-NAME/project-rio.git "C:\dev\PROJECT RIO"
```

**Wichtig:** nicht in OneDrive klonen. OneDrive synchronisiert Unitys
`Library`-Ordner mit über 20.000 Dateien und macht das Projekt unbenutzbar.
`C:\dev\...` oder irgendwas anderes außerhalb von OneDrive.

Danach Unity öffnen und einmal, genau in dieser Reihenfolge:

1. **Tools → Rio → Block-Figur bauen**
2. **Tools → Rio → Welt bauen (20 km2)**
3. Szene speichern (Strg+S) als `Assets/Scenes/SampleScene.unity`

Erst die Figur, dann die Welt: der Weltbau setzt die Figur in die Stadt,
aber nur, wenn es sie schon gibt. Andersherum steht sie außerhalb der Stadt
— dann einfach die Welt noch einmal bauen.

Vorher ist die Szene leer — das ist richtig so, siehe unten. Nach jedem
`git pull`, der etwas am Weltgenerator ändert, die Welt neu bauen.

---

## Der tägliche Ablauf

**Vor dem Anfangen immer:**

```powershell
git pull
```

**Für jede Aufgabe einen eigenen Zweig:**

```powershell
git switch -c strassen-tunnel
```

Dann arbeiten (auch mit Claude Code), und wenn es läuft:

```powershell
git add -A
git commit -m "Tunnel durch die Morros"
git push -u origin strassen-tunnel
```

GitHub zeigt dann einen Knopf **Compare & pull request**. Draufklicken, der
andere schaut drüber, **Merge**. Danach bei beiden:

```powershell
git switch main
git pull
```

In Claude Code geht das auch mit `/ship` — das committet, pusht, macht den
Pull Request auf und begleitet ihn.

---

## Gleichzeitig arbeiten

Ja, das geht — und bei diesem Projekt sogar besser als bei Unity üblich.
Der Grund steht unter Regel 2: die Szene liegt nicht im Repo. Damit fällt
genau die Datei weg, an der sonst jede Zusammenarbeit in Unity scheitert.

Ihr müsst euch also nicht abwechseln. Ihr könnt beide zur selben Zeit im
Projekt sitzen, beide Claude Code laufen lassen, beide bauen und testen.

**Einmalig bei jedem von euch:**

```powershell
git config pull.rebase true
git config rerere.enabled true
```

Das erste hängt eure Arbeit beim `git pull` hinten an, statt jedes Mal
einen Merge-Commit zu machen — die Historie bleibt eine Linie und man
sieht noch, wer was wann gemacht hat. Das zweite merkt sich, wie ihr
einen Konflikt gelöst habt, und löst ihn beim nächsten Mal von selbst.

**Wenn der Push abgelehnt wird**, hat der andere in der Zwischenzeit
gepusht. Das ist normal und kein Schaden:

```powershell
git pull --rebase
git push
```

Was du dabei **nie** tun darfst, ist `git push --force`. Damit löschst du
die Arbeit des anderen. Wenn etwas hakt: `git status` lesen, nicht raten.

**Nach jedem Pull, der am Weltgenerator etwas ändert, die Welt neu
bauen.** Der Code ist dann neu, deine Szene noch alt — und weil die Szene
nicht im Repo liegt, merkt Git davon nichts und sagt auch nichts.

---

## Die fünf Regeln, die bei Unity wirklich zählen

**1. Nie beide gleichzeitig an derselben Datei.**
Das ist die wichtigste. C#-Dateien kann Git zusammenführen, solange ihr
verschiedene Stellen anfasst — aber `RioStrassenplan.cs` hat 1400 Zeilen,
und wenn ihr beide darin arbeitet, wird es hässlich. Sagt euch vorher, wer
woran sitzt.

**2. Die Szene liegt nicht im Repo.**
`SampleScene.unity` ist das *Ergebnis* der Generatoren, nicht ihre Quelle.
Nach einem Weltbau stehen dort über 1000 Objekte und 2,3 MB, die sich bei
jedem Lauf komplett ändern. Zwei Leute, die beide bauen, bekommen garantiert
einen Konflikt, den Git nicht auflösen kann. Deshalb ist sie in
`.gitignore`. Jeder baut sie lokal — bei festem Seed kommt bei beiden
dasselbe heraus.

Dasselbe gilt für `Assets/Rio/Generiert/` (47 MB Meshes).

**3. Immer `git pull` vor dem Anfangen, immer pushen vor dem Aufhören.**
Ein Zweig, der drei Tage lokal liegt, lässt sich kaum noch einfügen.

**4. Die großen Dateien laufen über Git LFS.**
Ist schon eingerichtet (`.gitattributes`), alle `.glb` und Bilder gehen
darüber. GitHub gibt dafür kostenlos 1 GB Speicher und 1 GB Download pro
Monat. Ihr liegt bei **21 MB**, also weit darunter — aber ladet keine
Videos oder unkomprimierten Texturen hoch, das ist schnell aufgebraucht.

**5. Binärdateien lassen sich nicht zusammenführen.**
Das ist die Ausnahme von Regel 1, und sie ist härter. Bei einer
C#-Datei führt Git zwei Änderungen zusammen, solange ihr verschiedene
Stellen angefasst habt. Bei `.fbx`, `.glb`, `.png` geht das nicht — dort
gewinnt einer, und der andere verliert seine Arbeit vollständig, ohne
Warnung. Das betrifft die Hausmodelle, die Straßenkacheln und
`figur.fbx`. Wer eins davon anfasst, sagt es vorher.

---

## Wie die Arbeit gerade geteilt ist

Nicht mehr nur ein Vorschlag — so läuft es inzwischen:

| Wer | Gebiet | Ordner |
|---|---|---|
| **Felix** | Welt, Gelände, Straßen, Viertel, Häuserplaner | `Assets/Rio/Editor/Basis/World/` |
| **Bence** | Spielfigur, Animationen, Waffen, Waffenrad, Kampf | `Figur`, `Waffenrad`, `Kampf`, `Inventar`, `Handy` in allen `Assets/Rio/*/`-Ordnern, `Tools/blender/` |

Diese beiden Ordner berühren sich nicht. Deshalb könnt ihr parallel
arbeiten, ohne euch abzusprechen.

Was euch beiden gehört und wo es deshalb knallen kann:

- `README.md`, `Docs/UEBERGABE.md`, `Docs/ZUSAMMENARBEIT.md` — Textdateien, Git
  bekommt das zusammen, solange ihr nicht dieselbe Zeile ändert
- `Assets/Rio/Scripts/Basis/Player/` — die Steuerung. Die Gehgeschwindigkeit
  steht dort und gehört zur Figur, der Rest zum Spiel. Kurz abstimmen.
- `Assets/Rio/Modelle/Haeuser/`, `Assets/Rio/Modelle/Strassen/` — die Modelle. Binärdateien,
  siehe Regel 5.

**Für Felix, Stand 05.12.:** Bence hat für Haltungen, Scharfschütze und
Spielgefühl in `Assets/Rio/Scripts/Basis/Player/` etwas ergänzt. Es wurde
nichts umgebaut, die Liste steht in `UEBERGABE.md` unter „Haltungen, MG,
Scharfschütze, Spielgefühl“.

- **`ThirdPersonCamera.cs`:** statische Werte, die die Kampf-Skripte
  setzen, nämlich `Senken`, `Schulter`, die Blickgrenzen, `Wackeln`,
  `Schuetteln()`, `FovStoss()` und `Uebernommen`. Dazu kommt
  `BlickSetzen()`. Solange niemand sie setzt, steht alles auf neutral.
  Für die Zielhilfe kam `EigeneDrehung` dazu: Die Kamera schreibt hinein,
  wie schnell der Spieler selbst dreht, und die Zielhilfe liest es nur.
- **`BlockCharacterController.cs`:** `HaltungExtern`, `HaltungSetzen()`,
  `Liegt`, `BewegungGesperrt`, `proneSpeed`, `proneDrehen`, `StehHoehe`
  und `WaffenTempoFaktor`. Ohne die Figur-Haltung läuft das Ducken wie
  vorher.
- **Testgelände (F9):** Es liegt auf einem Plateau im Meer nördlich der
  Stadt, bei (0, 20, 2620), innerhalb der WorldBounds. Wenn die Karte
  dorthin wächst, verschiebt Bence es. Die Stelle ist
  `RioTestgelaende.Ursprung`.
- **Treffer-Effekte je Material:** Sie raten das Material aus dem Namen,
  zum Beispiel „metal“, „holz“, „glas“, „sand“. Sonst gilt Stein. Wer
  Weltobjekte genauer haben will, hängt `Rio.Kampf.RioOberflaeche` an den
  Collider.

Noch frei und für beide offen: Fahrzeuge, HUD, Missionen, Gegner, Ton.

---

## Wenn doch mal ein Konflikt kommt

Nicht in Panik raten. `git status` sagt, welche Datei betroffen ist, und
Claude Code kann den Konflikt lesen und auflösen — zeig ihm einfach die
Datei. Was du **nie** tun solltest: `git push --force` auf `main`. Damit
löschst du die Arbeit des anderen.
