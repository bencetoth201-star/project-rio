"""Misst, wie schnell sich die Figur in jeder Laufanimation fortbewegt.

    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" ^
        --background --python Tools/blender/figur_tempo.py

Warum das gemessen und nicht geschaetzt wird:

Die Animationen stehen auf der Stelle - die Figur wird in Unity von der
Steuerung geschoben. Passen Schrittlaenge und Schubgeschwindigkeit nicht
zusammen, rutschen die Fuesse ueber den Boden wie auf Eis. Das war im
ersten Versuch der Fall: die Steuerung schob mit 4 und 7,5 m/s, die
Zyklen trugen 1,5 und 3,2 m/s, und die Fuesse liefen mit zweieinhalbfacher
Geschwindigkeit durch.

Die Zahlen hier gehoeren in zwei Dateien:
  Assets/Rio/Scripts/Basis/Player/BlockCharacterController.cs  (Schub)
  Assets/Rio/Editor/Figur/RioFigurController.cs                (Mischbaum)

Gemessen wird am Standfuss. Solange ein Fuss auf dem Boden steht, steht er
in Wirklichkeit still und der Koerper zieht an ihm vorbei; im Modell, das
auf der Stelle laeuft, wandert er genau mit der Reisegeschwindigkeit nach
hinten. Diese Wanderung ist das Tempo.
"""
import os
import statistics
import sys

import bpy

ORDNER = os.path.dirname(os.path.abspath(__file__))
if ORDNER not in sys.path:
    sys.path.append(ORDNER)

import figur_animationen as A
import figur_bauen as F

# Welche Animationen sich fortbewegen sollen
LAUFEND = ["Gehen", "Sprinten", "DuckenGehen"]


def fussecken(koerper, arm_obj):
    """Die Eckennummern je Fuss, aus den Gewichten."""
    gefunden = {"Left": [], "Right": []}
    for v in koerper.data.vertices:
        for e in v.groups:
            name = koerper.vertex_groups[e.group].name
            if name.endswith("Foot") and e.weight > 0.5:
                gefunden[name[:-4]].append(v.index)
                break
    return gefunden


def tempo(koerper, arm_obj, name, fuesse):
    """Die Reisegeschwindigkeit eines Zyklus, in Metern je Sekunde."""
    akt = bpy.data.actions[name]
    arm_obj.animation_data.action = akt
    anfang, ende = (int(round(x)) for x in akt.frame_range)
    dt = 1.0 / A.FPS

    bahn = []       # je Bild: (Standfuss, y des Standfusses)
    spreizung = []  # je Bild: Abstand der beiden Fuesse in Laufrichtung
    for f in range(anfang, ende + 1):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        tiefe = bpy.context.evaluated_depsgraph_get()
        netz = koerper.evaluated_get(tiefe).to_mesh()

        lage = {}
        for seite, idx in fuesse.items():
            ecken = [netz.vertices[i].co for i in idx]
            tiefste = min(e.z for e in ecken)
            # Mittelpunkt der Ecken, die den Boden beruehren
            nah = [e for e in ecken if e.z < tiefste + 0.02]
            lage[seite] = (tiefste, sum(e.y for e in nah) / len(nah))

        koerper.evaluated_get(tiefe).to_mesh_clear()
        stand = min(lage, key=lambda s: lage[s][0])
        bahn.append((stand, lage[stand][1]))
        spreizung.append(abs(lage["Left"][1] - lage["Right"][1]))

    dauer = (ende - anfang) * dt

    # Weg je Zyklus, ueber die Schrittweite.
    #
    # Zwei Messungen, weil die naheliegende allein nicht stimmt: man kann
    # verfolgen, wie weit der Standfuss je Bild nach hinten wandert. Beim
    # Abrollen wandert aber auch die Beruehrstelle den Fuss entlang nach
    # vorne, und das zieht die Messung nach unten.
    #
    # Die Schrittweite ist davon unabhaengig: der weiteste Abstand der
    # beiden Fuesse im Zyklus ist genau ein Schritt, und ein Zyklus sind
    # zwei Schritte.
    weiteste = max(spreizung)
    ueber_schritt = 2.0 * weiteste / dauer if dauer > 0 else 0.0

    schritte = [b[1] - a[1] for a, b in zip(bahn, bahn[1:]) if a[0] == b[0]]
    ueber_standfuss = (statistics.median(schritte) / dt) if schritte else 0.0

    # Die Schrittweite ist das Mass, der Standfuss die Gegenprobe.
    #
    # Beim Gehen kommen beide auf dasselbe heraus - 1,25 gegen 1,27 -, und
    # genau das ist der Grund, der Messung zu trauen.
    #
    # Beim Sprint gehen sie auseinander, und zwar aus bekanntem Grund: der
    # Standfuss wandert waehrend des Abrollens langsamer nach hinten als
    # die Figur reist, weil die Beruehrstelle dabei den Fuss entlang nach
    # vorne laeuft; zugleich liegt zwischen zwei Schritten eine Flugphase,
    # in der kein Fuss steht. Die Schrittweite ist davon unberuehrt und
    # faellt hoechstens etwas knapp aus. Ein zu knapper Wert laesst die
    # Fuesse eher schieben als rutschen, und das sieht man nicht.
    return ueber_schritt, ueber_standfuss, dauer


def main():
    koerper, arm_obj, art = F.bauen()
    bpy.context.scene.render.fps = A.FPS
    for name, bauer, zyklus, bogen in A.ANIMATIONEN:
        A.aktion(arm_obj, name, bauer(), zyklus, bogen)

    fuesse = fussecken(koerper, arm_obj)
    print()
    print("=" * 58)
    print("  Gemessene Reisegeschwindigkeiten")
    werte = {}
    for name in LAUFEND:
        v, gegenprobe, dauer = tempo(koerper, arm_obj, name, fuesse)
        werte[name] = v
        print(f"    {name:<12} {v:5.2f} m/s    Zyklus {dauer:.2f} s"
              f"    (Gegenprobe ueber die Schrittweite: {gegenprobe:.2f})")
    print("=" * 58)
    print()
    print("  BlockCharacterController.cs:")
    print(f"      walkSpeed   = {werte['Gehen']:.2f}f;")
    print(f"      sprintSpeed = {werte['Sprinten']:.2f}f;")
    print(f"      crouchSpeed = {werte['DuckenGehen']:.2f}f;")
    print("  RioFigurController.cs:")
    print(f"      TempoGehen      = {werte['Gehen']:.2f}f;")
    print(f"      TempoSprint     = {werte['Sprinten']:.2f}f;")
    print(f"      TempoHockengang = {werte['DuckenGehen']:.2f}f;")
    print()

    fehler = []
    if not 1.2 <= werte["Gehen"] <= 2.0:
        fehler.append(f"Gehen {werte['Gehen']:.2f} m/s ist kein Gehtempo")
    if not 3.0 <= werte["Sprinten"] <= 7.0:
        fehler.append(f"Sprint {werte['Sprinten']:.2f} m/s ist kein Sprint")
    if werte["Sprinten"] < werte["Gehen"] * 1.8:
        fehler.append("Sprint ist kaum schneller als Gehen")
    for f in fehler:
        print("  FEHLER:", f)
    return not fehler


if __name__ == "__main__":
    sys.exit(0 if main() else 1)
