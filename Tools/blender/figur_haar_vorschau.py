"""Rendert den Kopf mit jeder Frisur und jedem Bart.

    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" ^
        --background --python Tools/blender/figur_haar_vorschau.py
"""
import os
import sys

import bpy
from mathutils import Vector

ORDNER = os.path.dirname(os.path.abspath(__file__))
if ORDNER not in sys.path:
    sys.path.append(ORDNER)

import figur_bauen as F
import figur_haare as H
import figur_masse as M
import figur_vorschau as V

ZIEL = os.path.abspath(os.path.join(ORDNER, "..", "..", "Screenshots"))

# Welche Kombinationen zeigen
PROBEN = [
    ("wuschel", ["Haar_Wuschel"]),
    ("kurz", ["Haar_Kurz"]),
    ("fade", ["Haar_Fade", "Bart_Stoppel"]),
    ("locs", ["Haar_Locs", "Bart_Voll"]),
]


def kopfkamera(name, richtung):
    cam_dat = bpy.data.cameras.new(name)
    cam_dat.type = "ORTHO"
    cam_dat.ortho_scale = 0.42
    cam = bpy.data.objects.new(name, cam_dat)
    bpy.context.collection.objects.link(cam)

    mitte = Vector((0, 0, M.KINN + 0.095))
    cam.location = mitte + richtung.normalized() * 4.0
    cam.rotation_euler = (mitte - cam.location).normalized() \
        .to_track_quat("-Z", "Y").to_euler()
    return cam


def main():
    koerper, arm_obj, art = F.bauen()
    haare = H.bauen(arm_obj)
    arm_obj.hide_render = True
    V.licht()
    os.makedirs(ZIEL, exist_ok=True)

    cam = kopfkamera("K_kopf", Vector((-0.65, -0.95, 0.22)))

    geschrieben = []
    for name, sichtbar in PROBEN:
        for h in haare:
            h.hide_render = h.name not in sichtbar
        pfad = os.path.join(ZIEL, f"haar_{name}.png")
        V.rendern(cam, pfad, hoehe=560, verhaeltnis=0.86)
        geschrieben.append(pfad)

    print()
    print("=" * 52)
    for p in geschrieben:
        print("  ", os.path.basename(p))
    print("=" * 52)


if __name__ == "__main__":
    main()
