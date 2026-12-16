# Mixamo-Animationen: was hier liegt

Die Dateien liegen inzwischen hier. Heruntergeladen wurden sie am
30.11.2026 ueber Bences angemeldetes Mixamo-Konto; welche Animation
hinter welchem Dateinamen steckt, steht unten in der Tabelle.

Unity macht den Rest von selbst —
`Assets/Rio/Editor/Figur/RioMixamoImport.cs` stellt jede Datei in diesem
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
| `Gehen.fbx` | *Unarmed Walk Forward* | schlichter Gehzyklus, 1,06 m/s. **Am 01.12.2026 ausgetauscht**, siehe unten |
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

### Zu `Gehen.fbx`: einmal falsch heruntergeladen

Bis zum 01.12.2026 lag hier die falsche Animation. Im Spiel hing der
rechte Arm waagrecht in der Luft und bewegte sich nicht mit. Gemessen
auf **Mixamos eigenem Skelett** - also ohne unsere Figur im Spiel -
stand der rechte Oberarm ueber den ganzen Zyklus bei 72 bis 80 Grad
gegen die Senkrechte:

| t | links | rechts |
|---|---|---|
| 0,00 | 43,0 | **74,7** |
| 0,23 | 42,4 | **79,5** |
| 0,45 | 44,9 | **71,9** |
| 0,68 | 40,4 | **79,4** |

Damit war klar: das Retargeting war in Ordnung, die Datei war es nicht.
Was drin lag, war aller Wahrscheinlichkeit nach *Walking While Texting*
(Mixamo-Beschreibung: *Male Walking While Texting On A Smartphone*) -
die Figur haelt ein Handy vor sich, und genau so sah es auch aus.

Ersetzt durch *Unarmed Walk Forward* (Beschreibung: *Walking Forward*),
41 Bilder. Danach pendelt der Oberarm zwischen 18 und 37 Grad, also ein
echter Gehzyklus.

**Daraus die Lehre:** nach jedem Austausch einer Animation nachmessen,
nicht nur hinsehen. Das Skript dafuer vergleicht denselben Clip auf
Mixamos Rig und auf unserer Figur in Weltkoordinaten; liegen beide
beieinander und sieht es trotzdem falsch aus, ist die Datei schuld.
Das Mixamo-Rig dafuer liegt in `Rig/MixamoRig.fbx`.

Mit dem neuen Clip ist das Gehtempo von 1,75 auf **1,06 m/s**
gefallen - der neue Schritt ist gemuetlicher. Eingetragen ist das in
`BlockCharacterController.cs`. Wer zuegiger gehen will, nimmt einen
anderen Clip; den Wert einfach hochzudrehen laesst die Fuesse
rutschen.

### Zu `WaffeLinks` und `WaffeRechts`

Im Paket heissen die beiden Seitwaertsschritte `pistol strafe` und
`pistol strafe (2)`, und nichts daran sagt, welche nach links geht.
Vergeben waren die Namen vorlaeufig in dieser Reihenfolge.

**Am 01.12.2026 nachgemessen: sie stimmen.** Gemessen wurde nicht
`averageSpeed`, sondern die Strecke, die die Wurzel im Clip
tatsaechlich zuruecklegt (die Figur steht dabei auf +Z blickend im
Ursprung):

| Clip | Richtung | Tempo | Zyklus |
|---|---|---|---|
| `WaffeGehen` | (0, +1) vorwaerts | 2,69 m/s | 0,80 s |
| `WaffeRueckwaerts` | (0, -1) rueckwaerts | 1,48 m/s | 1,03 s |
| `WaffeLinks` | (-1, 0) nach links | 2,27 m/s | 0,57 s |
| `WaffeRechts` | (+1, 0) nach rechts | 2,55 m/s | 0,60 s |

Die vier haengen seit demselben Tag im Zustand `Zielen` der
Waffenebene, als Mischbaum ueber `Seitwaerts` und `Vorwaerts`. Ihr
Reisetempo spielt dabei keine Rolle - die Ebene nimmt nur den
Oberkoerper, die Beine kommen aus der Grundebene. Ihre **Zykluslaenge**
spielt eine: jeder Clip laeuft so schnell, dass sein Zyklus genauso
lange dauert wie der Gehzyklus unten. Der Animator rechnet das aus den
Cliplaengen selbst aus, es steht keine Zahl im Code.

Eine Unschoenheit bleibt: in `WaffeLinks` haelt Mixamo die Waffenhand
13 cm tiefer als in den anderen dreien (1,33 m gegen 1,45 bis 1,48 m
im Mittel). Beim Seitwaertslaufen nach links sinkt die Waffe also
etwas ab. Die Richtung stimmt trotzdem, dafuer sorgt die Zielneigung.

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
4. Die Pistole ist seit dem 01.12.2026 neu eingepasst. Sie wird
   jetzt in der RUHELAGE in die Hand gelegt, mit Richtungen, die an
   Mixamos Zielhaltung gemessen sind: dort zeigt der Lauf geradeaus
   und die Waffe steht aufrecht. Die Zahlen stehen in
   `Tools/blender/figur_waffen.py` bei `LAUF_RUHE`.

   Wer sie neu messen will, passe auf die Laufachse auf. Die
   Hauptachse der Ecken ist beim Pistolengitter **22 Grad** gegen den
   Lauf verdreht, weil der Griff schwer nach unten haengt, und die
   weiteste Ecke vom Schwerpunkt ist der Griffboden, nicht die
   Muendung. Richtig ist die laengste Achse des Huellquaders im
   eigenen System der Waffe - das rechnet `figur_waffen.masse()`.

## Rechtliches

Mixamo-Animationen darfst du mit einem Adobe-Konto kostenlos in
eigenen Spielen verwenden, auch kommerziell. Die **Figuren** von
Mixamo duerfen nicht einfach weiterverteilt werden — deshalb laden wir
nur Bewegungen ohne Koerper herunter, und unsere Figur kommt ohnehin
aus `Tools/blender/`. Die genauen Bedingungen stehen in Adobes
Nutzungsbedingungen; wer das Spiel verkauft, liest sie besser selbst.
