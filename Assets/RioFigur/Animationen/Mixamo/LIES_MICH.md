# Mixamo-Animationen: was hier liegt

Die Dateien liegen inzwischen hier. Heruntergeladen wurden sie am
30.11.2026 ueber Bences angemeldetes Mixamo-Konto; welche Animation
hinter welchem Dateinamen steckt, steht unten in der Tabelle.

Unity macht den Rest von selbst —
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

## Welche Dateien liegen hier

**Der Dateiname ist wichtig, der Mixamo-Name nicht.** Der Importeur
benennt den Clip nach der Datei, der Animator sucht nach diesen Namen.
Wer eine Animation austauscht, behaelt also einfach den Dateinamen.

### Ohne Waffe

| Dateiname | Mixamo | Anmerkung |
|---|---|---|
| `Stehen.fbx` | *Breathing Idle* | ruhiges Atmen im Stand |
| `Gehen.fbx` | *Walking Forwards* | schlichter Gehzyklus |
| `Sprinten.fbx` | *Running Forward Quickly* | schlichter Laufzyklus |
| `Springen.fbx` | *Jumping And Landing In Place* | Absprung und Landung in einem |
| `Ducken.fbx` | *Crouch Idle* | die zweite der beiden gleichnamigen; die erste heisst intern *Crouch Torch Idle* und haelt eine Fackel |
| `DuckenGehen.fbx` | *Crouched Walk* | |

### Mit Waffe im Anschlag

Die fuenf Laeufe stammen aus dem **Pistol/Handgun Locomotion Pack** (20
Animationen, ein Download als ZIP). Dort heissen sie knapp `pistol
walk`, `pistol run` und so weiter.

| Dateiname | Mixamo | Anmerkung |
|---|---|---|
| `WaffeHalten.fbx` | *Ready Alert Two Hand Pistol Grip* | Waffe gezogen, noch nicht im Anschlag |
| `WaffeZielen.fbx` | *Idle With Aimed Pistol* | |
| `WaffeGehen.fbx` | Paket: `pistol walk` | |
| `WaffeRueckwaerts.fbx` | Paket: `pistol walk backward` | |
| `WaffeRennen.fbx` | Paket: `pistol run` | |
| `WaffeLinks.fbx` | Paket: `pistol strafe` | **welche von beiden links ist, sagt das Paket nicht** |
| `WaffeRechts.fbx` | Paket: `pistol strafe (2)` | siehe oben |
| `WaffeNachladen.fbx` | *Gun Reload While Walking* | im Gehen aufgenommen; auf der Waffenebene faellt das nicht auf |
| `WaffeSchiessen.fbx` | *Shooting Handgun* | schlichter Schuss im Stand |
| `WaffeZiehen.fbx` | *Quickly Grabbing A Pistol On The Floor And Taking Aim* | **greift vom Boden**, siehe unten |

Das sind **17 Dateien**.

### Zu `WaffeLinks` und `WaffeRechts`

Im Paket heissen die beiden Seitwaertsschritte `pistol strafe` und
`pistol strafe (2)`, und nichts daran sagt, welche nach links geht.
Vergeben sind die Namen vorlaeufig in dieser Reihenfolge. Pruefen laesst
sich das an der Richtung, in die der Clip reist:
`Tools / Rio / Mixamo-Tempo messen` liest `averageSpeed` aus, und dessen
x-Anteil ist bei einem Linksschritt negativ. Stimmt es nicht, tauscht man
die beiden Dateien.

### Zu `WaffeZiehen`

Mixamo hat keinen Zug aus dem Holster. Die naechstbeste Animation hebt
die Pistole vom Boden auf — die Figur bueckt sich also, wo sie nur zum
Guertel greifen sollte. Zwei Auswege, falls das stoert: entweder im
Importeur nur die zweite Haelfte des Clips verwenden (das Aufrichten mit
der Waffe), oder die Animation ganz weglassen und den Zug vom Uebergang
`Halten` -> `Zielen` erledigen lassen. Der Animator blendet dort ohnehin.

### Warum es kein `WaffeGehenGesenkt` gibt

Im Video haengt die Waffe beim Laufen **gesenkt in einer Hand**, und der
freie Arm pendelt ganz normal mit. Erst beim Zielen kommen beide Haende
an die Waffe.

Mixamo hat dafuer keinen Clip: gesenkt gibt es nur *Running With A
Pistol*, kein Gehen. Gebraucht wird er aber auch nicht, denn genau das
macht die zweite Waffenebene. Der Animator hat `Waffe` (Koerper, Kopf,
rechter Arm) und `WaffeLinks` (nur linker Arm), und `WaffeLinks` bekommt
Gewicht erst, wenn der Zustand nicht mehr `Halten` ist. Beim Laufen mit
gesenkter Waffe laeuft also `Gehen` auf dem Koerper, die rechte Hand
haelt die Pistole, und der linke Arm pendelt aus `Gehen` weiter — ohne
eigenen Clip.

`WaffeRennenGesenkt.fbx` (*Running With A Pistol*) liegt trotzdem hier:
beim Rennen reisst der ganze Oberkoerper mit, und dafuer ist ein eigener
Clip besser als die Ebenenmischung.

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
