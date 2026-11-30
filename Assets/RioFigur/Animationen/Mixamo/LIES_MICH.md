# Mixamo-Animationen: was hier hinein muss

Dieser Ordner ist leer, bis jemand die Animationen herunterlaedt. Das
muss ein Mensch machen: Mixamo gibt nichts ohne Adobe-Anmeldung heraus,
und Konten sind nichts, was ein Werkzeug fuer dich bedient.

Sobald die Dateien hier liegen, macht Unity den Rest von selbst —
`Assets/RioFigur/Editor/RioMixamoImport.cs` stellt jede Datei in diesem
Ordner automatisch auf Humanoid, benennt den Clip nach dem Dateinamen
und entscheidet, ob er sich wiederholt.

## Einstellungen beim Herunterladen

Auf [mixamo.com](https://www.mixamo.com) oben rechts **DOWNLOAD**, dann:

| Feld | Wert |
|---|---|
| Format | **FBX for Unity (.fbx)** |
| Skin | **Without Skin** |
| Frames per Second | **30** |
| Keyframe Reduction | **none** |
| In Place | **nicht anhaken** |

Zu **In Place**: der Haken laesst die Figur auf der Stelle laufen. Das
klingt richtig, weil unsere Steuerung die Figur selbst schiebt — aber
dann steckt im Clip keine Strecke mehr, und ohne Strecke kann niemand
ausrechnen, wie schnell die Animation eigentlich reist. Genau das
brauchen wir: stimmt der Schub nicht mit der Animation ueberein,
rutschen die Fuesse ueber den Boden. Ohne den Haken bleibt die Strecke
im Clip, `Tools / Rio / Mixamo-Tempo messen` liest sie aus, und
abgespielt wird trotzdem auf der Stelle, weil die Figur mit
`applyRootMotion = false` laeuft.

Zu **Without Skin**: wir brauchen nur die Bewegung. Die Figur kommt aus
unserem eigenen Blender-Generator, der Koerper von Mixamo wuerde nur
Platz kosten.

## Welche Dateien

**Der Dateiname ist wichtig, der Mixamo-Name nicht.** Benenne jede
heruntergeladene Datei genau so um, wie es in der ersten Spalte steht.
Danach ist egal, welche Variante du ausgesucht hast — es gibt bei
Mixamo zu jedem Suchbegriff Dutzende, und die meisten taugen.

### Ohne Waffe

| Dateiname | Suchen nach | Beschreibung bei Mixamo |
|---|---|---|
| `Stehen.fbx` | `idle` | ruhiges Stehen |
| `Gehen.fbx` | `walking` | normales Gehen |
| `Sprinten.fbx` | `running` | Rennen |
| `Springen.fbx` | `jump` | Sprung aus dem Stand |
| `Ducken.fbx` | `crouch idle` | *Crouch Idle* |
| `DuckenGehen.fbx` | `crouch walk forward` | *Walking Forward While Crouched* |

### Mit Waffe

| Dateiname | Suchen nach | Beschreibung bei Mixamo |
|---|---|---|
| `WaffeZiehen.fbx` | `grabbing pistol` | *Quickly Grabbing A Pistol On The Floor And Taking Aim* |
| `WaffeHalten.fbx` | `pistol idle` | *Ready Alert Two Hand Pistol Grip* |
| `WaffeZielen.fbx` | `pistol idle` | *Idle With Aimed Pistol* |
| `WaffeNachladen.fbx` | `reloading` | *Gun Reload While Walking* |
| `WaffeSchiessen.fbx` | `shooting pistol` | *Shooting A Pistol From Behind Cover* |
| `WaffeGehen.fbx` | `pistol walk` | *Walking With An Aimed Pistol* |
| `WaffeRueckwaerts.fbx` | `pistol walk backward` | *Walking Backward With An Aimed Pistol* |
| `WaffeLinks.fbx` | `pistol strafe` | *Strafe Left With An Aimed Pistol* |
| `WaffeRechts.fbx` | `pistol strafe` | *Strafe Right With An Aimed Pistol* |
| `WaffeRennen.fbx` | `pistol run` | *Running With Aimed Pistol* |

Damit sind es **18 Dateien**.

### Mit Waffe, aber gesenkt

Im Video haengt die Waffe beim Laufen **gesenkt in einer Hand**, und
der freie Arm pendelt ganz normal mit. Erst beim Zielen kommen beide
Haende an die Waffe. Das ist der Grund, warum die Figur dort beim
Laufen lebendig aussieht und bei uns steif: bei uns greift die
Waffenebene auf beide Arme, also hoert der linke Arm auf zu pendeln.

Mixamo unterscheidet das in der Beschreibung: *With A Pistol* ist
gesenkt, *With An Aimed Pistol* ist im Anschlag. Achte darauf.

| Dateiname | Suchen nach | Beschreibung bei Mixamo |
|---|---|---|
| `WaffeGehenGesenkt.fbx` | `pistol walk` | eine **ohne** das Wort *Aimed* |
| `WaffeRennenGesenkt.fbx` | `pistol run` | *Running With A Pistol* |

**Abkuerzung:** die fuenf Laeufe im Anschlag und noch einiges mehr stecken im
**Pistol/Handgun Locomotion Pack** (20 Animationen) — ein Download
statt fuenf. Die Dateien darin heissen anders und muessen trotzdem
umbenannt werden.

## Was danach passiert

1. Dateien in diesen Ordner legen, Unity einmal in den Vordergrund
   holen. Der Import laeuft von selbst.
2. `Tools / Rio / Mixamo-Tempo messen` sagt, wie schnell Gehen und
   Sprinten wirklich sind, und traegt die Werte ein. Unsere bisherigen
   2,17 und 5,94 m/s stammen aus den Blender-Animationen und gelten
   dann nicht mehr.
3. `Tools / Rio / Figur-Controller bauen` baut den Animator neu.
4. Die Pistole muss neu in die Hand eingepasst werden: sie ist auf
   unsere eigene Zielhaltung kalibriert und sitzt bei einer fremden
   Handhaltung erst einmal schief.

## Rechtliches

Mixamo-Animationen darfst du mit einem Adobe-Konto kostenlos in
eigenen Spielen verwenden, auch kommerziell. Die **Figuren** von
Mixamo duerfen nicht einfach weiterverteilt werden — deshalb laden wir
nur Bewegungen ohne Koerper herunter, und unsere Figur kommt ohnehin
aus `Tools/blender/`. Die genauen Bedingungen stehen in Adobes
Nutzungsbedingungen; wer das Spiel verkauft, liest sie besser selbst.
