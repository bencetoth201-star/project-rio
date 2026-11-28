"""Baut die Spielfigur in Blender: Koerper, Skelett, Export nach glTF.

Laufen laesst man das so, aus dem Projektordner:

    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" ^
        --background --python Tools/blender/figur_bauen.py

Warum ein Skript und nicht von Hand modelliert: In diesem Projekt entsteht
alles aus Code - die Stadt, die Strassen, das Gelaende. Eine von Hand
gebaute Figur waere das einzige Stueck, das man nicht nachrechnen und nicht
veraendern kann. So dagegen laesst sich die Groesse, die Statur oder die
Kleidung an einer Stelle aendern, und die Figur entsteht neu.

Achsen: Blender hat Z nach oben, die Figur schaut nach -Y, links ist +X.
Beim Export nach glTF und dem Import mit glTFast drehen sich Blickrichtung
und Haendigkeit beide um - sie heben sich gegenseitig auf, links bleibt
links. Das ist geprueft, nicht geraten.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

ORDNER = os.path.dirname(os.path.abspath(__file__))
if ORDNER not in sys.path:
    sys.path.append(ORDNER)

import figur_masse as M

ZIEL = os.path.abspath(os.path.join(ORDNER, "..", "..",
                                    "Assets", "RioFigur", "Modelle"))


# ======================================================================
# Hilfsmittel
# ======================================================================

def szene_leeren():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for block in (bpy.data.meshes, bpy.data.armatures, bpy.data.materials):
        for item in list(block):
            if item.users == 0:
                block.remove(item)


def material(name, farbe):
    """Ein flaches Material. Die Namen folgen der Konvention des Projekts:
    was mit slot_ anfaengt, wird spaeter per Seed umgefaerbt."""
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*farbe, 1.0)
        if "Roughness" in bsdf.inputs:
            bsdf.inputs["Roughness"].default_value = 0.85
        # In Blender 4 heisst der Eingang anders als frueher; beide versuchen
        for name_spec in ("Specular IOR Level", "Specular"):
            if name_spec in bsdf.inputs:
                bsdf.inputs[name_spec].default_value = 0.1
                break
    mat.diffuse_color = (*farbe, 1.0)
    return mat


def ring(mitte, breite, tiefe, seiten):
    """Ein waagerechter Ring aus Punkten um eine Mitte, als Ellipse."""
    punkte = []
    for i in range(seiten):
        w = 2.0 * math.pi * i / seiten
        punkte.append(Vector((mitte.x + math.cos(w) * breite * 0.5,
                              mitte.y + math.sin(w) * tiefe * 0.5,
                              mitte.z)))
    return punkte


def ring_quer(mitte, achse, breite, tiefe, seiten):
    """Wie ring(), aber um eine waagerechte Achse - fuer die Arme im T-Pose."""
    achse = achse.normalized()
    hoch = Vector((0, 0, 1))
    u = achse.cross(hoch).normalized()      # quer zur Achse, waagerecht
    v = u.cross(achse).normalized()         # quer zur Achse, senkrecht
    punkte = []
    for i in range(seiten):
        w = 2.0 * math.pi * i / seiten
        punkte.append(mitte + u * (math.cos(w) * tiefe * 0.5)
                            + v * (math.sin(w) * breite * 0.5))
    return punkte


def rohr(name, ringe, mat, deckel_unten=True, deckel_oben=True):
    """Baut eine Roehre aus einer Liste gleich langer Punktringe."""
    verts = []
    faces = []
    n = len(ringe[0])

    for r in ringe:
        if len(r) != n:
            raise ValueError("Alle Ringe brauchen gleich viele Punkte")
        verts.extend(r)

    for k in range(len(ringe) - 1):
        a = k * n
        b = (k + 1) * n
        for i in range(n):
            j = (i + 1) % n
            faces.append([a + i, a + j, b + j, b + i])

    if deckel_unten:
        faces.append(list(range(n - 1, -1, -1)))
    if deckel_oben:
        a = (len(ringe) - 1) * n
        faces.append([a + i for i in range(n)])

    return gitter(name, verts, faces, mat)


def quader(name, mitte, groesse, mat):
    """Achsparalleler Quader. groesse ist die volle Kantenlaenge."""
    hx, hy, hz = (g * 0.5 for g in groesse)
    v = [Vector((mitte.x + sx * hx, mitte.y + sy * hy, mitte.z + sz * hz))
         for sx, sy, sz in ((-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1),
                            (-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1))]
    f = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4],
         [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]]
    return gitter(name, v, f, mat)


def gitter(name, verts, faces, mat):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.update()
    # Flach schattiert: der Stil lebt von sichtbaren Facetten
    for p in mesh.polygons:
        p.use_smooth = False
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


# ======================================================================
# Koerperteile
# ======================================================================

HAUT    = (0.62, 0.42, 0.28)      # mittlerer Braunton, Latino
SHIRT   = (0.86, 0.86, 0.84)      # helles T-Shirt
SHORTS  = (0.22, 0.28, 0.42)      # dunkelblaue Shorts
SCHUH   = (0.16, 0.16, 0.18)
HAAR    = (0.09, 0.07, 0.06)


def rumpf():
    """Becken, Bauch, Brust. Geteilt dort, wo das Shirt anfaengt."""
    s = M.SEITEN_RUMPF
    teile = []

    # Die Ringe sind gegeneinander verschoben, nicht nur verschieden gross.
    # Ein Rumpf aus mittig gestapelten Ringen ist ein Brett - von der Seite
    # sah die Figur im ersten Versuch genau so aus. Gesaess nach hinten,
    # Brust nach vorne, Bauch dazwischen zurueck: das gibt das Profil.
    # Die Figur schaut nach -Y, vorne ist also negatives y.
    def r(h, b, t, y=0.0):
        return ring(Vector((0, y, h)), b, t, s)

    # Unterer Teil steckt in den Shorts
    unten = [
        r(M.SCHRITT + 0.02, M.HUEFT_BREITE * 0.92, M.HUEFT_TIEFE * 0.98, 0.012),
        r(M.HUEFTE, M.HUEFT_BREITE, M.HUEFT_TIEFE * 1.08, 0.014),
        r(M.SHIRT_UNTEN, M.HUEFT_BREITE * 0.94, M.HUEFT_TIEFE * 1.00, 0.006),
    ]
    teile.append(rohr("Becken", unten, material("slot_shorts", SHORTS)))

    # Oberer Teil im Shirt: Taille schmal, Brust breit und tief
    oben = [
        r(M.SHIRT_UNTEN, M.HUEFT_BREITE * 0.94, M.HUEFT_TIEFE * 1.00, 0.006),
        r(M.TAILLE, M.TAILLE_BREITE, M.TAILLE_TIEFE, 0.004),
        r(M.BRUST, M.BRUST_BREITE, M.BRUST_TIEFE * 1.12, -0.012),
        r(M.SCHULTER - 0.03, M.SCHULTER_AUSSEN * 0.94, M.BRUST_TIEFE * 1.05, -0.006),
        r(M.SCHULTER_OBEN - 0.02, M.SCHULTER_AUSSEN * 0.82, M.BRUST_TIEFE * 0.88, 0.004),
        r(M.SCHULTER_OBEN, M.SCHULTER_AUSSEN * 0.60, M.BRUST_TIEFE * 0.72, 0.008),
    ]
    teile.append(rohr("Oberkoerper", oben, material("slot_shirt", SHIRT)))
    return teile


def kopf_und_hals():
    haut = material("slot_haut", HAUT)
    s = 8
    teile = []

    hals = [
        ring(Vector((0, 0, M.SCHULTER_OBEN - 0.02)), M.HALS_DICKE * 1.25,
             M.HALS_DICKE * 1.25, s),
        ring(Vector((0, 0, M.NACKEN)), M.HALS_DICKE, M.HALS_DICKE, s),
    ]
    teile.append(rohr("Hals", hals, haut))

    # Der Kopf.
    #
    # Die Ringe sind nicht nur unterschiedlich gross, sie sind auch gegen-
    # einander verschoben. Das ist der ganze Trick: das Kinn steht vorne,
    # der Hinterkopf hinten, und dazwischen sitzen die Wangenknochen am
    # weitesten aussen. Ein Kopf aus mittig gestapelten Ringen ist ein Ei -
    # so sah er im ersten Versuch auch aus.
    #
    # Die Figur schaut nach -Y, vorne ist also negatives y.
    k = M.KOPF_BREITE
    t = M.KOPF_TIEFE
    kopf = [
        # Kinn: schmal, steht vor
        ring(Vector((0, -0.012, M.KINN)), k * 0.54, t * 0.50, s),
        # Kiefer
        ring(Vector((0, -0.008, M.KINN + 0.040)), k * 0.82, t * 0.76, s),
        # Wangenknochen, breiteste Stelle
        ring(Vector((0, 0.004, M.KINN + 0.095)), k * 1.00, t * 1.00, s),
        # Schlaefen, Schaedel setzt sich nach hinten fort
        ring(Vector((0, 0.012, M.KINN + 0.155)), k * 0.98, t * 0.98, s),
        ring(Vector((0, 0.016, M.SCHEITEL - 0.032)), k * 0.86, t * 0.84, s),
        # Oberster Ring genau auf Scheitelhoehe, damit der Schaedel rund
        # schliesst. Ohne ihn war die Figur 1,782 m statt 1,800 m hoch.
        ring(Vector((0, 0.018, M.SCHEITEL)), k * 0.48, t * 0.46, s),
    ]
    teile.append(rohr("Kopf", kopf, haut))

    # Nase. Ein kleiner Keil, aber ohne sie sieht man dem Kopf nicht an,
    # wo vorne ist - und das braucht man spaetestens bei den Animationen.
    teile.append(quader("Nase", Vector((0, -t * 0.47, M.KINN + 0.072)),
                        (0.034, 0.040, 0.052), haut))
    return teile


def arm(seite):
    """seite: +1 ist links (in Blender +X), -1 ist rechts."""
    s = M.SEITEN_ARM
    achse = Vector((seite, 0, 0))
    z = M.SCHULTER
    teile = []

    def r(x, d):
        return ring_quer(Vector((x, 0, z)), achse, d, d, s)

    x0 = seite * M.SCHULTERBREITE * 0.5
    x_aermel = x0 + seite * (M.OBERARM_LAENGE * 0.55)
    x_ellbogen = x0 + seite * M.OBERARM_LAENGE
    x_handgelenk = x_ellbogen + seite * M.UNTERARM_LAENGE

    # Schulter und Oberarm bis zum Aermelsaum: Shirt.
    # Der erste Ring sitzt noch im Rumpf und ist bewusst dick - das ist der
    # Deltamuskel. Ohne ihn wirkte der Arm angeklebt statt angewachsen.
    teile.append(rohr(f"Aermel_{seite}", [
        r(x0 - seite * 0.055, M.OBERARM_DICKE * 1.55),
        r(x0 - seite * 0.010, M.OBERARM_DICKE * 1.70),
        r(x0 + seite * 0.050, M.OBERARM_DICKE * 1.30),
        r(x_aermel, M.OBERARM_DICKE * 1.04),
    ], material("slot_shirt", SHIRT)))

    # Rest des Arms: Haut
    teile.append(rohr(f"Arm_{seite}", [
        r(x_aermel, M.OBERARM_DICKE),
        r(x_ellbogen, M.UNTERARM_DICKE * 1.08),
        r(x_ellbogen + seite * M.UNTERARM_LAENGE * 0.45, M.UNTERARM_DICKE),
        r(x_handgelenk, M.HANDGELENK_DICKE),
    ], material("slot_haut", HAUT), deckel_oben=False))

    # Hand.
    #
    # Als einfacher Quader war sie kaum vom Unterarm zu unterscheiden - der
    # Arm endete einfach. Eine Hand liest man an zwei Dingen: sie ist an den
    # Knoecheln breiter als am Gelenk, und sie ist flach. Dazu ein Daumen,
    # sonst sieht man nicht, wo die Handflaeche hinzeigt. Im T-Pose zeigen
    # die Handflaechen nach unten, der Daumen also nach vorne (-Y).
    haut = material("slot_haut", HAUT)

    def h(x, dicke, breite):
        return ring_quer(Vector((x, 0, z)), achse, dicke, breite, 6)

    teile.append(rohr(f"Hand_{seite}", [
        h(x_handgelenk, M.HANDGELENK_DICKE * 0.92, M.HANDGELENK_DICKE * 1.06),
        h(x_handgelenk + seite * 0.045, M.HAND_DICKE * 1.30, M.HAND_BREITE * 0.98),
        h(x_handgelenk + seite * 0.115, M.HAND_DICKE * 1.18, M.HAND_BREITE * 1.04),
        h(x_handgelenk + seite * M.HAND_LAENGE, M.HAND_DICKE * 0.78,
          M.HAND_BREITE * 0.88),
    ], haut))

    daumen = Vector((x_handgelenk + seite * 0.062, -M.HAND_BREITE * 0.52, z))
    teile.append(quader(f"Daumen_{seite}", daumen,
                        (0.062, 0.042, M.HAND_DICKE * 1.05), haut))
    return teile


def bein(seite):
    s = M.SEITEN_BEIN
    x = seite * M.HUEFT_BREITE * 0.26
    teile = []

    def r(h, d):
        return ring(Vector((x, 0, h)), d, d, s)

    # Oberschenkel bis zum Saum der Shorts
    teile.append(rohr(f"Shorts_{seite}", [
        r(M.SCHRITT + 0.03, M.OBERSCHENKEL_DICKE * 1.05),
        r(M.SHORTS_UNTEN + 0.08, M.OBERSCHENKEL_DICKE * 0.86),
        r(M.SHORTS_UNTEN, M.OBERSCHENKEL_DICKE * 0.80),
    ], material("slot_shorts", SHORTS)))

    # Knie und Wade
    teile.append(rohr(f"Bein_{seite}", [
        r(M.SHORTS_UNTEN, M.OBERSCHENKEL_DICKE * 0.78),
        r(M.KNIE, M.KNIE_DICKE),
        r(M.KNIE - 0.09, M.WADE_DICKE),
        r(M.SCHUH_OBEN, M.KNOECHEL_DICKE * 1.15),
    ], material("slot_haut", HAUT)))

    # Sneaker. Vorher war das ein Roehrchen am Knoechel und darunter eine
    # achsparallele Platte - die beiden beruehrten sich kaum, und von der
    # Seite sah es aus, als schwebe die Figur ueber einem Brett. Jetzt ist
    # der Schuh eine durchgehende Form von der Ferse bis zur Zehe, und der
    # Knoechelschaft steckt darin.
    schuh = material("slot_schuhe", SCHUH)
    laengs = Vector((0, -1, 0))        # nach vorne

    teile.append(rohr(f"Knoechel_{seite}", [
        r(M.SCHUH_OBEN + 0.015, M.KNOECHEL_DICKE * 1.15),
        r(0.085, M.KNOECHEL_DICKE * 1.40),
    ], schuh, deckel_unten=False))

    def fr(y, hoch, quer, mitte_z):
        return ring_quer(Vector((x, y, mitte_z)), laengs, hoch, quer, 8)

    teile.append(rohr(f"Fuss_{seite}", [
        fr(+0.075, 0.090, M.FUSS_BREITE * 0.86, 0.047),      # Ferse
        fr(+0.015, 0.105, M.FUSS_BREITE * 1.00, 0.053),      # Rist
        fr(-0.080, 0.078, M.FUSS_BREITE * 0.98, 0.039),
        fr(-0.150, 0.056, M.FUSS_BREITE * 0.86, 0.028),
        fr(-0.190, 0.040, M.FUSS_BREITE * 0.62, 0.021),      # Zehe
    ], schuh))
    return teile


# ======================================================================
# Skelett
# ======================================================================

def skelett():
    """Ein Skelett nach Unitys Humanoid-Schema.

    Die Knochennamen sind genau die, die Unity intern benutzt. Damit findet
    der Avatar-Assistent sie ohne Zutun, und die Figur kann Animationen mit
    jeder anderen Humanoid-Figur tauschen - auch mit fertigen aus
    Bibliotheken. Eigene Namen waeren huebscher und wuerden das verhindern.
    """
    arm_dat = bpy.data.armatures.new("RioFigurSkelett")
    obj = bpy.data.objects.new("Skelett", arm_dat)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")

    def knochen(name, kopf, schwanz, eltern=None, verbunden=False):
        b = arm_dat.edit_bones.new(name)
        b.head = Vector(kopf)
        b.tail = Vector(schwanz)
        if eltern:
            b.parent = arm_dat.edit_bones[eltern]
            b.use_connect = verbunden
        return b

    # --- Wirbelsaeule
    knochen("Hips", (0, 0, M.HUEFTE), (0, 0, M.TAILLE))
    knochen("Spine", (0, 0, M.TAILLE), (0, 0, M.BRUST), "Hips", True)
    knochen("Chest", (0, 0, M.BRUST), (0, 0, M.SCHULTER_OBEN), "Spine", True)
    knochen("Neck", (0, 0, M.SCHULTER_OBEN), (0, 0, M.NACKEN), "Chest", True)
    knochen("Head", (0, 0, M.NACKEN), (0, 0, M.SCHEITEL), "Neck", True)

    for seite, kuerzel in ((1, "Left"), (-1, "Right")):
        # --- Arm, waagerecht im T-Pose
        x0 = seite * M.SCHULTERBREITE * 0.5
        x1 = x0 + seite * M.OBERARM_LAENGE
        x2 = x1 + seite * M.UNTERARM_LAENGE
        x3 = x2 + seite * M.HAND_LAENGE

        knochen(f"{kuerzel}Shoulder",
                (seite * 0.035, 0, M.SCHULTER_OBEN - 0.025),
                (x0, 0, M.SCHULTER), "Chest")
        knochen(f"{kuerzel}UpperArm", (x0, 0, M.SCHULTER), (x1, 0, M.SCHULTER),
                f"{kuerzel}Shoulder", True)
        knochen(f"{kuerzel}LowerArm", (x1, 0, M.SCHULTER), (x2, 0, M.SCHULTER),
                f"{kuerzel}UpperArm", True)
        knochen(f"{kuerzel}Hand", (x2, 0, M.SCHULTER), (x3, 0, M.SCHULTER),
                f"{kuerzel}LowerArm", True)

        # --- Bein
        bx = seite * M.HUEFT_BREITE * 0.26
        knochen(f"{kuerzel}UpperLeg", (bx, 0, M.HUEFTE), (bx, 0, M.KNIE), "Hips")
        knochen(f"{kuerzel}LowerLeg", (bx, 0, M.KNIE), (bx, 0, M.KNOECHEL),
                f"{kuerzel}UpperLeg", True)
        knochen(f"{kuerzel}Foot", (bx, 0, M.KNOECHEL),
                (bx, -M.FUSS_LAENGE * 0.55, 0.035), f"{kuerzel}LowerLeg", True)
        knochen(f"{kuerzel}Toes", (bx, -M.FUSS_LAENGE * 0.55, 0.035),
                (bx, -M.FUSS_LAENGE * 0.95, 0.030), f"{kuerzel}Foot", True)

    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


# ======================================================================
# Zusammenbau
# ======================================================================

def bauen():
    szene_leeren()

    teile = []
    teile += rumpf()
    teile += kopf_und_hals()
    for seite in (1, -1):
        teile += arm(seite)
        teile += bein(seite)

    # Zu einem Gitter zusammenfassen, Materialschaechte bleiben erhalten
    bpy.ops.object.select_all(action="DESELECT")
    for t in teile:
        t.select_set(True)
    bpy.context.view_layer.objects.active = teile[0]
    bpy.ops.object.join()

    koerper = bpy.context.view_layer.objects.active
    koerper.name = "RioFigur"
    koerper.data.name = "RioFigurGitter"

    arm_obj = skelett()

    # Haeuten. Die automatische Gewichtung rechnet mit Waermeverteilung und
    # kann an sich ueberschneidender Geometrie scheitern; dann die Huellen.
    bpy.ops.object.select_all(action="DESELECT")
    koerper.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    try:
        bpy.ops.object.parent_set(type="ARMATURE_AUTO")
        art = "automatisch"
    except RuntimeError:
        bpy.ops.object.parent_set(type="ARMATURE_ENVELOPE")
        art = "ueber Huellen"

    return koerper, arm_obj, art


def ausgeben(koerper, arm_obj, art):
    os.makedirs(ZIEL, exist_ok=True)
    pfad = os.path.join(ZIEL, "figur_basis.glb")

    bpy.ops.object.select_all(action="DESELECT")
    koerper.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.gltf(
        filepath=pfad,
        export_format="GLB",
        use_selection=True,
        export_apply=True,
        export_yup=True,
        export_skins=True,
        export_animations=False,
    )

    mesh = koerper.data
    dreiecke = sum(len(p.vertices) - 2 for p in mesh.polygons)
    hoehe = max(v.co.z for v in mesh.vertices)
    breite = max(v.co.x for v in mesh.vertices) * 2

    print()
    print("=" * 58)
    print(f"  Figur gebaut, Haeutung {art}")
    print(f"  Hoehe       {hoehe:.3f} m   (Vorgabe {M.GROESSE:.2f} m)")
    print(f"  Armspanne   {breite:.3f} m")
    print(f"  Ecken       {len(mesh.vertices)}")
    print(f"  Dreiecke    {dreiecke}")
    print(f"  Material    {', '.join(m.name for m in mesh.materials)}")
    print(f"  Knochen     {len(arm_obj.data.bones)}")
    print(f"  Datei       {pfad}")
    print("=" * 58)

    fehler = []
    if abs(hoehe - M.GROESSE) > 0.02:
        fehler.append(f"Hoehe {hoehe:.3f} statt {M.GROESSE:.2f}")
    if dreiecke > 4000:
        fehler.append(f"{dreiecke} Dreiecke sind fuer Mobile zu viel")
    if len(arm_obj.data.bones) < 15:
        fehler.append("Unity-Humanoid braucht mindestens 15 Knochen")
    for f in fehler:
        print("  FEHLER:", f)
    return not fehler


if __name__ == "__main__":
    koerper, arm_obj, art = bauen()
    ok = ausgeben(koerper, arm_obj, art)
    sys.exit(0 if ok else 1)
