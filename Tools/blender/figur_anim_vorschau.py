"""Rendert aussagekraeftige Einzelbilder aus jeder Animation.

    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" ^
        --background --python Tools/blender/figur_anim_vorschau.py

Laufen und Springen beurteilt man von der Seite, Stehen und Ducken im
Dreiviertelblick. Eine Animation, die man nicht angesehen hat, ist keine
fertige Animation.
"""
import os
import sys

import bpy
from mathutils import Vector

ORDNER = os.path.dirname(os.path.abspath(__file__))
if ORDNER not in sys.path:
    sys.path.append(ORDNER)

import figur_animationen as A
import figur_bauen as F
import figur_masse as M
import figur_vorschau as V

ZIEL = os.path.abspath(os.path.join(ORDNER, "..", "..", "Screenshots"))

# Welche Bilder zeigen, worauf es ankommt
#
# Die Seitenansicht zeigt den Schritt, die Vorderansicht die Arme. Beides
# wird gebraucht: ein Arm, der sich statt zu schwingen um sich selbst
# dreht, ist von der Seite kaum zu sehen und von vorne sofort.
BILDER = [
    ("Stehen",   "drei",  [1]),
    ("Gehen",    "seite", [1, 6, 11, 16]),
    ("Gehen",    "vorne", [1, 6, 11]),
    ("Sprinten", "weit", [1, 4, 7, 10]),
    ("Sprinten", "vorne", [1, 7]),
    ("Springen", "weit", [5, 9, 15, 25]),
    ("Ducken",   "drei",  [1]),
    ("DuckenGehen", "seite", [1, 7]),
]


def main():
    koerper, arm_obj, art = F.bauen()
    bpy.context.scene.render.fps = A.FPS

    # Erst pruefen, dann rendern.
    #
    # Eine Figur in Ruhelage sieht auch mit kaputten Gewichten richtig aus -
    # deshalb ist der Fehler zweimal durchgerutscht. Die Pruefung rechnet
    # nach, dass jede Ecke voll an Knochen haengt.
    fehler, schlimmste = F.gewichte_pruefen(koerper, arm_obj)
    print(f"[Gewichte] Haeutung {art}, groesste Abweichung "
          f"{schlimmste:.4f}")
    if fehler:
        for f in fehler:
            print("  FEHLER:", f)
        raise SystemExit(1)

    for name, bauer, zyklus in A.ANIMATIONEN:
        A.aktion(arm_obj, name, bauer(), zyklus)

    arm_obj.hide_render = True
    V.licht()
    os.makedirs(ZIEL, exist_ok=True)

    kameras = {
        "seite": V.kamera("K_seite", Vector((-1, 0, 0)), M.GROESSE * 1.12),
        "drei":  V.kamera("K_drei", Vector((-0.75, -0.85, 0.28)),
                          M.GROESSE * 1.12),
        "vorne": V.kamera("K_vorne", Vector((0, -1, 0.05)),
                          M.GROESSE * 1.12),
        # Sprint und Sprung brauchen mehr Rand. Beim ersten Versuch lag der
        # hintere Fuss ausserhalb des Bildes, und das sah im Bild aus wie
        # ein Bein ohne Schuh - ein Fehler, den es gar nicht gab.
        "weit": V.kamera("K_weit", Vector((-1, 0, 0)), M.GROESSE * 1.75),
    }

    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    geschrieben = []
    for name, sicht, frames in BILDER:
        arm_obj.animation_data.action = bpy.data.actions[name]
        for f in frames:
            bpy.context.scene.frame_set(f)
            pfad = os.path.join(ZIEL, f"anim_{name.lower()}_{sicht}_{f:02d}.png")
            V.rendern(kameras[sicht], pfad, hoehe=620, verhaeltnis=0.62)
            geschrieben.append(pfad)

    print()
    print("=" * 58)
    for p in geschrieben:
        print("  ", os.path.basename(p))
    print("=" * 58)


if __name__ == "__main__":
    main()
