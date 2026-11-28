"""Rendert die Figur von vorne und von der Seite, als Bild zum Draufschauen.

    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" ^
        --background --python Tools/blender/figur_vorschau.py

Gerendert wird mit Workbench und Materialfarben. Das ist nicht nur schnell,
es zeigt die Figur auch genau so, wie sie im Spiel aussieht: flache Farben,
sichtbare Facetten, keine Texturen.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

ORDNER = os.path.dirname(os.path.abspath(__file__))
if ORDNER not in sys.path:
    sys.path.append(ORDNER)

import figur_bauen as F
import figur_masse as M

ZIEL = os.path.abspath(os.path.join(ORDNER, "..", "..", "Screenshots"))


def kamera(name, richtung, breite):
    """Orthografische Kamera, die die ganze Figur fasst."""
    cam_dat = bpy.data.cameras.new(name)
    cam_dat.type = "ORTHO"
    cam_dat.ortho_scale = breite
    cam = bpy.data.objects.new(name, cam_dat)
    bpy.context.collection.objects.link(cam)

    mitte = Vector((0, 0, M.GROESSE * 0.5))
    cam.location = mitte + richtung.normalized() * 6.0
    # Auf die Figurmitte ausrichten
    nach = (mitte - cam.location).normalized()
    cam.rotation_euler = nach.to_track_quat("-Z", "Y").to_euler()
    return cam


def licht():
    sonne_dat = bpy.data.lights.new("Sonne", type="SUN")
    sonne_dat.energy = 3.0
    sonne = bpy.data.objects.new("Sonne", sonne_dat)
    bpy.context.collection.objects.link(sonne)
    sonne.rotation_euler = (math.radians(55), 0, math.radians(35))


def rendern(cam, pfad, hoehe=1100, verhaeltnis=0.55):
    szene = bpy.context.scene
    szene.render.engine = "BLENDER_WORKBENCH"
    shading = szene.display.shading
    shading.light = "STUDIO"
    shading.color_type = "MATERIAL"
    shading.show_object_outline = False
    shading.show_cavity = True

    # Die Breite muss zur Ansicht passen. Von vorne steht die Figur im
    # T-Pose und ist mit 1,83 m Armspanne breiter als hoch - ein schmales
    # Bild schneidet genau die Haende ab, die man beurteilen will.
    szene.render.resolution_x = int(hoehe * verhaeltnis)
    szene.render.resolution_y = hoehe
    szene.render.resolution_percentage = 100
    szene.render.film_transparent = False
    szene.world = szene.world or bpy.data.worlds.new("Welt")
    szene.camera = cam
    szene.render.filepath = pfad
    bpy.ops.render.render(write_still=True)
    return pfad


def main():
    koerper, arm_obj, art = F.bauen()

    # Das Skelett soll nicht im Bild sein
    arm_obj.hide_render = True

    licht()
    os.makedirs(ZIEL, exist_ok=True)

    spanne = M.SCHULTERBREITE + 2 * (M.OBERARM_LAENGE + M.UNTERARM_LAENGE
                                     + M.HAND_LAENGE)
    bilder = []
    for name, richtung, verh, breite in (
            ("vorne", Vector((0, -1, 0)), 1.06, spanne * 1.06),
            ("seite", Vector((-1, 0, 0)), 0.55, M.GROESSE * 1.08),
            # Der Dreiviertelblick ist der wichtigste: so sieht der Spieler
            # die Figur spaeter wirklich. Von vorne im T-Pose wirken Haende
            # und Arme taeuschend flach, weil man sie auf die Kante sieht.
            ("drei", Vector((-0.75, -0.85, 0.28)), 0.62, M.GROESSE * 1.10)):
        cam = kamera(f"Kamera_{name}", richtung, breite)
        pfad = os.path.join(ZIEL, f"figur_{name}.png")
        bilder.append(rendern(cam, pfad, verhaeltnis=verh))

    mesh = koerper.data
    hoehe = max(v.co.z for v in mesh.vertices)
    print()
    print("=" * 58)
    print(f"  Hoehe {hoehe:.3f} m, Haeutung {art}")
    for b in bilder:
        print("  Bild:", b)
    print("=" * 58)


if __name__ == "__main__":
    main()
