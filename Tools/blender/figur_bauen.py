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


def _superellipse(w, kante):
    """Ein Punkt auf einer Superellipse, auf den Einheitskreis bezogen.

    kante = 2 ergibt eine Ellipse. Groessere Werte schieben die Punkte in
    die Ecken, der Querschnitt wird kastiger.

    Das ist nicht Geschmack, sondern der Grund, warum der Koerper vorher
    keine Tiefe hatte: ein runder Querschnitt hat bei flacher Schattierung
    nur einen weichen Verlauf ueber die Facetten. Ein kastiger hat eine
    Brust- und eine Ruecken-Flaeche, die unterschiedlich im Licht stehen -
    und erst dadurch sieht man, dass der Koerper dick ist.
    """
    c, s = math.cos(w), math.sin(w)
    p = 2.0 / kante
    x = math.copysign(abs(c) ** p, c)
    y = math.copysign(abs(s) ** p, s)
    return x, y


def ring(mitte, breite, tiefe, seiten, kante=2.0):
    """Ein waagerechter Ring aus Punkten um eine Mitte."""
    punkte = []
    for i in range(seiten):
        w = 2.0 * math.pi * i / seiten
        x, y = _superellipse(w, kante)
        punkte.append(Vector((mitte.x + x * breite * 0.5,
                              mitte.y + y * tiefe * 0.5,
                              mitte.z)))
    return punkte


def ring_quer(mitte, achse, breite, tiefe, seiten, kante=2.0):
    """Wie ring(), aber um eine waagerechte Achse - fuer die Arme im T-Pose."""
    achse = achse.normalized()
    hoch = Vector((0, 0, 1))
    u = achse.cross(hoch).normalized()      # quer zur Achse, waagerecht
    v = u.cross(achse).normalized()         # quer zur Achse, senkrecht
    punkte = []
    for i in range(seiten):
        w = 2.0 * math.pi * i / seiten
        x, y = _superellipse(w, kante)
        punkte.append(mitte + u * (x * tiefe * 0.5) + v * (y * breite * 0.5))
    return punkte


def rohr(name, ringe, mat, deckel_unten=True, deckel_oben=True):
    """Eine Roehre aus gleich langen Punktringen, in einem Material."""
    return rohr_bunt(name, ringe, [mat] * (len(ringe) - 1),
                     deckel_unten, deckel_oben)


def rohr_bunt(name, ringe, materialien, deckel_unten=True, deckel_oben=True):
    """Eine Roehre, deren Baender verschiedene Materialien haben koennen.

    Das ist kein Komfort, sondern der Grund, warum die Figur ueberhaupt
    zusammenhaelt. Vorher wurde ein Arm aus zwei geschlossenen Roehren
    gebaut - Aermel und Haut -, die an der Naht Deckel an Deckel standen.
    Zwei getrennte Huellen bekommen bei der automatischen Haeutung
    unabhaengige Gewichte, und sobald sich das Gelenk bewegt, driften sie
    auseinander: die Gliedmassen zerfielen sichtbar in einzelne Wuerste.

    Jetzt ist jede Gliedmasse ein durchgehendes Gitter. Der Materialwechsel
    liegt auf den Flaechen, nicht zwischen zwei Objekten, und die Haeutung
    laeuft ueber die Naht hinweg.

    materialien hat einen Eintrag je Band, also ein Element weniger als
    ringe.
    """
    if len(materialien) != len(ringe) - 1:
        raise ValueError(f"{name}: {len(ringe)} Ringe brauchen "
                         f"{len(ringe) - 1} Materialien, nicht {len(materialien)}")

    verts = []
    faces = []
    je_flaeche = []          # Materialschacht je Flaeche
    n = len(ringe[0])

    for r in ringe:
        if len(r) != n:
            raise ValueError("Alle Ringe brauchen gleich viele Punkte")
        verts.extend(r)

    # Die Schaechte in der Reihenfolge ihres ersten Auftretens
    schaechte = []
    for m in materialien:
        if m not in schaechte:
            schaechte.append(m)

    for k in range(len(ringe) - 1):
        a = k * n
        b = (k + 1) * n
        schacht = schaechte.index(materialien[k])
        for i in range(n):
            j = (i + 1) % n
            faces.append([a + i, a + j, b + j, b + i])
            je_flaeche.append(schacht)

    if deckel_unten:
        faces.append(list(range(n - 1, -1, -1)))
        je_flaeche.append(schaechte.index(materialien[0]))
    if deckel_oben:
        a = (len(ringe) - 1) * n
        faces.append([a + i for i in range(n)])
        je_flaeche.append(schaechte.index(materialien[-1]))

    return gitter(name, verts, faces, schaechte, je_flaeche)


def quader(name, mitte, groesse, mat):
    """Achsparalleler Quader. groesse ist die volle Kantenlaenge."""
    hx, hy, hz = (g * 0.5 for g in groesse)
    v = [Vector((mitte.x + sx * hx, mitte.y + sy * hy, mitte.z + sz * hz))
         for sx, sy, sz in ((-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1),
                            (-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1))]
    f = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4],
         [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]]
    return gitter(name, v, f, mat)


def gitter(name, verts, faces, mat, je_flaeche=None):
    """Baut ein Gitter. mat ist ein Material oder eine Liste von Schaechten."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.update()

    # Flach schattiert: der Stil lebt von sichtbaren Facetten
    for p in mesh.polygons:
        p.use_smooth = False

    schaechte = mat if isinstance(mat, (list, tuple)) else [mat]
    for m in schaechte:
        mesh.materials.append(m)

    if je_flaeche is not None:
        for p, schacht in zip(mesh.polygons, je_flaeche):
            p.material_index = schacht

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
    """Becken, Bauch, Brust, Schultern. Geteilt, wo das Shirt anfaengt.

    Zwei Dinge sind hier wichtig, und beide waren im ersten Versuch falsch.

    Erstens die Tiefe. Die Querschnitte sind keine Ellipsen mehr, sondern
    Superellipsen - kastig genug, dass Brust und Ruecken eigene Flaechen
    bekommen. Bei flacher Schattierung ist das der ganze Unterschied
    zwischen einem Koerper und einem Brett.

    Zweitens die Schulter. Der Rumpf reicht jetzt selbst bis nach aussen zum
    Arm; der Deltamuskel gehoert zum Rumpf, nicht zum Arm. Vorher sass auf
    dem schmalen Rumpf eine dicke Armroehre, die seitlich darueber
    hinausstand - deshalb sahen die Gliedmassen angeklebt aus. Jetzt endet
    der Rumpf genau dort, wo der Arm anfaengt, und die Silhouette laeuft
    durch.
    """
    s = M.SEITEN_RUMPF
    teile = []

    # Die Figur schaut nach -Y, vorne ist also negatives y. Die Ringe sind
    # gegeneinander verschoben: Gesaess hinten, Brust vorne.
    def r(h, b, t, y=0.0, kante=3.1):
        return ring(Vector((0, y, h)), b, t, s, kante)

    # Unterer Teil steckt in den Shorts. Der unterste Ring ist breit genug,
    # dass die Oberschenkel darin verschwinden statt darunter hervorzustehen.
    unten = [
        r(M.SCHRITT + 0.015, M.HUEFT_BREITE * 1.06, M.HUEFT_TIEFE * 1.00, 0.010),
        r(M.HUEFTE - 0.045, M.HUEFT_BREITE * 1.04, M.HUEFT_TIEFE * 1.10, 0.014),
        r(M.HUEFTE, M.HUEFT_BREITE, M.HUEFT_TIEFE * 1.12, 0.016),
        r(M.SHIRT_UNTEN, M.HUEFT_BREITE * 0.95, M.HUEFT_TIEFE * 1.02, 0.006),
    ]
    teile.append(rohr("Becken", unten, material("slot_shorts", SHORTS)))

    # Oberer Teil im Shirt. Taille schmal, Brust tief, Schulter breit.
    oben = [
        r(M.SHIRT_UNTEN, M.HUEFT_BREITE * 0.95, M.HUEFT_TIEFE * 1.02, 0.006),
        r(M.TAILLE, M.TAILLE_BREITE, M.TAILLE_TIEFE * 1.10, 0.004),
        r(M.BRUST - 0.055, M.BRUST_BREITE * 0.98, M.BRUST_TIEFE * 1.16, -0.008),
        r(M.BRUST, M.BRUST_BREITE, M.BRUST_TIEFE * 1.18, -0.012),
        # Schulterjoch: hier reicht der Rumpf bis zum Arm hinaus
        r(M.SCHULTER - 0.045, M.SCHULTER_AUSSEN * 0.93, M.BRUST_TIEFE * 1.10, -0.004),
        r(M.SCHULTER, M.SCHULTER_AUSSEN, M.BRUST_TIEFE * 1.00, 0.002, 3.4),
        r(M.SCHULTER + 0.022, M.SCHULTER_AUSSEN * 0.86, M.BRUST_TIEFE * 0.86, 0.006),
        r(M.SCHULTER_OBEN, M.SCHULTER_AUSSEN * 0.52, M.BRUST_TIEFE * 0.74, 0.010),
    ]
    teile.append(rohr("Oberkoerper", oben, material("slot_shirt", SHIRT)))
    return teile


def kopf_und_hals():
    haut = material("slot_haut", HAUT)
    s = 8
    teile = []

    hals = [
        ring(Vector((0, 0.006, M.SCHULTER_OBEN - 0.030)), M.HALS_DICKE * 1.40,
             M.HALS_DICKE * 1.45, s, 2.4),
        ring(Vector((0, 0.010, M.NACKEN)), M.HALS_DICKE * 1.05,
             M.HALS_DICKE * 1.15, s, 2.4),
    ]
    teile.append(rohr("Hals", hals, haut))

    # Der Kopf.
    #
    # Die Ringe sind gegeneinander verschoben, nicht nur verschieden gross.
    # Das Kinn steht vorne, der Hinterkopf hinten, dazwischen sitzen die
    # Wangenknochen am weitesten aussen. Ein Kopf aus mittig gestapelten
    # Ringen ist ein Ei - so sah er im ersten Versuch aus.
    #
    # Der unterste Ring sitzt am Hals und ist breiter als dieser. Vorher
    # fing der Kopf am Kinn an und war dort schmaler als der Hals; der Kopf
    # sass eingeschnuert obenauf statt aus dem Hals zu wachsen.
    #
    # Die Figur schaut nach -Y, vorne ist also negatives y.
    k = M.KOPF_BREITE
    t = M.KOPF_TIEFE
    kopf = [
        # Am Hals, Schaedelbasis
        ring(Vector((0, 0.016, M.NACKEN - 0.012)), k * 0.84, t * 0.70, s, 2.6),
        # Kieferwinkel
        ring(Vector((0, 0.004, M.KINN + 0.012)), k * 0.92, t * 0.86, s, 2.8),
        # Kinn und Kieferlinie, steht vor
        ring(Vector((0, -0.012, M.KINN + 0.042)), k * 0.94, t * 0.94, s, 2.9),
        # Wangenknochen, breiteste Stelle
        ring(Vector((0, -0.002, M.KINN + 0.098)), k * 1.00, t * 1.00, s, 2.7),
        # Schlaefen
        ring(Vector((0, 0.010, M.KINN + 0.158)), k * 0.97, t * 0.97, s, 2.5),
        ring(Vector((0, 0.016, M.SCHEITEL - 0.032)), k * 0.85, t * 0.83, s),
        # Oberster Ring genau auf Scheitelhoehe, damit der Schaedel rund
        # schliesst. Ohne ihn war die Figur 1,782 m statt 1,800 m hoch.
        ring(Vector((0, 0.018, M.SCHEITEL)), k * 0.47, t * 0.45, s),
    ]
    teile.append(rohr("Kopf", kopf, haut))

    # Nase. Ein kleiner Keil, aber ohne sie sieht man dem Kopf nicht an,
    # wo vorne ist - und das braucht man spaetestens bei den Animationen.
    teile.append(quader("Nase", Vector((0, -t * 0.47, M.KINN + 0.072)),
                        (0.034, 0.040, 0.052), haut))
    return teile


def arm(seite):
    """Ein Arm als durchgehendes Gitter: Schulter bis Fingerspitze.

    seite: +1 ist links (in Blender +X), -1 ist rechts.
    """
    s = M.SEITEN_ARM
    achse = Vector((seite, 0, 0))
    z = M.SCHULTER
    shirt = material("slot_shirt", SHIRT)
    haut = material("slot_haut", HAUT)

    def r(x, d, kante=2.4, dz=0.0):
        return ring_quer(Vector((x, 0, z + dz)), achse, d, d, s, kante)

    x0 = seite * M.SCHULTERBREITE * 0.5
    x_aermel = x0 + seite * (M.OBERARM_LAENGE * 0.55)
    x_ellbogen = x0 + seite * M.OBERARM_LAENGE
    x_handgelenk = x_ellbogen + seite * M.UNTERARM_LAENGE
    x_hand = x_handgelenk + seite * M.HAND_LAENGE

    # Die inneren Ringe sitzen tiefer als das Schultergelenk: der
    # Deltamuskel haengt unter dem Schulterdach. Auf Gelenkhoehe gesetzt
    # ragte die Armroehre ueber die Schulterlinie, und man sah von der
    # Seite in ihr offenes Ende.
    ringe = [
        r(x0 - seite * 0.075, M.OBERARM_DICKE * 1.06, dz=-0.022),
        r(x0, M.OBERARM_DICKE * 1.16, dz=-0.018),
        r(x0 + seite * 0.060, M.OBERARM_DICKE * 1.10, dz=-0.008),
        r(x_aermel, M.OBERARM_DICKE * 1.04),          # Aermelsaum
        r(x_ellbogen - seite * 0.035, M.OBERARM_DICKE * 0.96),
        r(x_ellbogen, M.UNTERARM_DICKE * 1.10),       # Ellbogen
        r(x_ellbogen + seite * 0.035, M.UNTERARM_DICKE * 1.04),
        r(x_ellbogen + seite * M.UNTERARM_LAENGE * 0.55, M.UNTERARM_DICKE),
        r(x_handgelenk, M.HANDGELENK_DICKE),          # Handgelenk
        r(x_handgelenk + seite * 0.045, M.HAND_DICKE * 1.30, kante=2.0),
        r(x_handgelenk + seite * 0.115, M.HAND_DICKE * 1.18, kante=2.0),
        r(x_hand, M.HAND_DICKE * 0.80, kante=2.0),
    ]
    # Vier Baender Shirt, der Rest Haut
    baender = [shirt] * 3 + [haut] * (len(ringe) - 4)

    teile = [rohr_bunt(f"Arm_{seite}", ringe, baender)]

    # Der Daumen darf ein eigenes Stueck sein: er bewegt sich nicht gegen
    # die Hand, und an einem Wuerfel sieht man keine Naht.
    daumen = Vector((x_handgelenk + seite * 0.062, -M.HAND_BREITE * 0.52, z))
    teile.append(quader(f"Daumen_{seite}", daumen,
                        (0.062, 0.042, M.HAND_DICKE * 1.05), haut))
    return teile


def bein(seite):
    """Ein Bein als durchgehendes Gitter: Schritt bis Zehe."""
    s = M.SEITEN_BEIN
    x = seite * M.HUEFT_BREITE * 0.26
    shorts = material("slot_shorts", SHORTS)
    haut = material("slot_haut", HAUT)
    schuh = material("slot_schuhe", SCHUH)

    def r(h, d, kante=2.2):
        return ring(Vector((x, 0, h)), d, d, s, kante)

    ringe = [
        r(M.SCHRITT + 0.03, M.OBERSCHENKEL_DICKE * 1.05),
        r(M.SHORTS_UNTEN + 0.08, M.OBERSCHENKEL_DICKE * 0.88),
        r(M.SHORTS_UNTEN, M.OBERSCHENKEL_DICKE * 0.82),      # Saum der Shorts
        r(M.SHORTS_UNTEN - 0.05, M.OBERSCHENKEL_DICKE * 0.78),
        r(M.KNIE + 0.045, M.KNIE_DICKE * 1.06),
        r(M.KNIE, M.KNIE_DICKE),                             # Knie
        r(M.KNIE - 0.045, M.WADE_DICKE * 0.98),
        r(M.KNIE - 0.11, M.WADE_DICKE),                      # Wade
        r(M.SCHUH_OBEN + 0.05, M.KNOECHEL_DICKE * 1.08),
        r(M.SCHUH_OBEN, M.KNOECHEL_DICKE * 1.14),            # Oberkante Schuh
        r(0.085, M.KNOECHEL_DICKE * 1.36),
    ]
    baender = [shorts] * 2 + [haut] * 7 + [schuh]

    teile = [rohr_bunt(f"Bein_{seite}", ringe, baender, deckel_unten=True,
                       deckel_oben=False)]

    # Der Schuh ist eine eigene Form, aber er verformt sich nicht: er haengt
    # starr am Fussknochen (siehe fuesse_festzurren). Eine Naht am Knoechel
    # faellt deshalb nicht auf.
    laengs = Vector((0, -1, 0))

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
        # Kein Zehenknochen.
        #
        # Unity braucht ihn nicht, und mit ihm wurde der Sneaker beim Gehen
        # zu einer Spitze verzerrt: die automatische Gewichtung verteilte
        # die Schuhspitze zwischen Fuss und Zehe, und beim Abrollen zogen
        # beide in verschiedene Richtungen. Ein klobiger Low-Poly-Schuh soll
        # sich ohnehin nicht biegen - er ist ein Stueck.
        knochen(f"{kuerzel}Foot", (bx, 0, M.KNOECHEL),
                (bx, -M.FUSS_LAENGE * 0.80, 0.030), f"{kuerzel}LowerLeg", True)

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

    fuesse_festzurren(koerper)
    gewichte_begrenzen(koerper)
    return koerper, arm_obj, art


def gewichte_begrenzen(koerper, hoechstens=4):
    """Laesst je Ecke hoechstens vier Knochen zu und normiert danach.

    Zwei Gruende. Erstens rechnet Unity auf Mobilgeraeten ohnehin mit vier
    Einfluessen; alles darueber wird beim Import verworfen, und zwar ohne
    zu normieren - die Figur schrumpft dann an den betroffenen Stellen.
    Zweitens stolpert der glTF-Importer darueber: mit mehr als vier
    Einfluessen bricht er mit einem Fehler in SortAndNormalizeBoneWeightsJob
    ab, und es entsteht gar kein Modell.
    """
    bpy.ops.object.select_all(action="DESELECT")
    koerper.select_set(True)
    bpy.context.view_layer.objects.active = koerper

    bpy.ops.object.vertex_group_limit_total(limit=hoechstens)
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)


def fuesse_festzurren(koerper):
    """Bindet die Schuhe starr an den Fussknochen.

    Die automatische Gewichtung rechnet mit Waermeverteilung ueber das
    Gitter. Am Knoechel stecken zwei Roehren ineinander - Bein und
    Schuhschaft -, und sie verteilte den Schuh zwischen Unterschenkel und
    Fuss. Beim Gehen zogen dann beide Knochen daran, und der Sneaker wurde
    zu einer langen Spitze.

    Ein klobiger Low-Poly-Schuh soll sich nicht verformen. Unterhalb des
    Knoechels gehoert er dem Fuss, darueber laeuft ein kurzer Uebergang zum
    Unterschenkel, damit die Fessel nicht knickt.
    """
    unten = 0.100      # darunter gehoert alles dem Fuss
    oben = 0.175       # darueber bleibt die automatische Gewichtung

    gruppen = {n: koerper.vertex_groups.get(n)
               for n in ("LeftFoot", "RightFoot", "LeftLowerLeg", "RightLowerLeg")}
    if not all(gruppen.values()):
        return 0

    geaendert = 0
    for v in koerper.data.vertices:
        z = v.co.z
        if z >= oben:
            continue

        seite = "Left" if v.co.x >= 0 else "Right"
        fuss, bein = gruppen[seite + "Foot"], gruppen[seite + "LowerLeg"]

        if z <= unten:
            anteil = 1.0
        else:
            anteil = 1.0 - (z - unten) / (oben - unten)

        for g in koerper.vertex_groups:
            if g.name not in (fuss.name, bein.name):
                try:
                    g.remove([v.index])
                except RuntimeError:
                    pass
        fuss.add([v.index], anteil, "REPLACE")
        bein.add([v.index], 1.0 - anteil, "REPLACE")
        geaendert += 1

    return geaendert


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
