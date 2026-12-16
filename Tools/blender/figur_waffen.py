"""Haengt eine Waffe in die Hand der Figur.

Die Waffen kommen aus Assets/Rio/Modelle/Online/waffen und sind fertige
Modelle; hier wird nichts modelliert, nur eingehaengt.

Gehaeutet wird sie an einen einzigen Knochen, die rechte Hand, mit
Gewicht eins. Die Pistole verformt sich dabei nicht, sie folgt nur der
Hand. Der naheliegendere Weg - das Objekt an den Knochen haengen - geht
in Blender gut und in Unity schief; warum, steht bei anhaengen.

Wo die Waffe sitzt, wird gerechnet und nicht geraten. Drei Dinge werden
dafuer am Modell gemessen, alle im eigenen System der Waffe:

  Griffmitte  Das Magazin steckt im Griff, also liegt seine Mitte im
              Griff - nur tiefer als die Faust, deshalb kommt Hoehe dazu.
  Laufachse   Die laengste Ausdehnung; die Muendung ist das Ende, das
              weiter von der Griffmitte entfernt liegt.
  Oben        Vom Magazin zur Waffenmitte, quer zum Lauf gerechnet.

Daraus wird die Waffe in einer gegebenen Pose so gelegt, dass die
Griffmitte in der Hand liegt und der Lauf dorthin zeigt, wo er soll. Die
Verschiebung gegenueber dem Knochen faellt dabei heraus und gilt danach
in jeder Pose.
"""
import math
import os

import bpy
from mathutils import Matrix, Vector

ORDNER = os.path.dirname(os.path.abspath(__file__))
WAFFEN = os.path.abspath(os.path.join(
    ORDNER, "..", "..", "Assets", "Rio", "Modelle", "Online", "waffen"))

# Welche Waffe. Fuer den Anfang die Pistole: einhaendig zu fuehren, das
# Nachladen ist kurz, und zu einem Siebzehnjaehrigen aus der Favela passt
# keine Panzerfaust.
WAFFE = "pistole.glb"

# ------------------------------------------------- Wohin der Lauf zeigt
#
# Eingepasst wird in der RUHELAGE, nicht in einer Zielpose.
#
# Vorher stand es andersherum: die Waffe wurde in unsere eigene Zielpose
# gelegt, und dort zeigte der Lauf nach vorne. Das war richtig gedacht,
# solange die Animationen auch aus Blender kamen. Seit Mixamo die
# Haltungen liefert, haelt die Figur das Handgelenk anders - und weil die
# Waffe starr an der Hand haengt, zeigte sie daneben.
#
# Die Regel lautet: in Mixamos Zielhaltung zeigt der Lauf geradeaus und
# die Waffe steht aufrecht. Also genau das, was die alte Einpassung
# wollte - nur gemessen in der Haltung, die wirklich gespielt wird.
#
# Nicht den Unterarm entlang. Das war ein Zwischenschritt, und er war
# falsch: beim beidhaendigen Anschlag kreuzt der Unterarm den Koerper,
# die Hand liegt auf der Mittellinie und der Ellbogen steht aussen.
# Gemessen zeigt er 61 Grad neben der Blickrichtung. Eine Pistole, die
# dem Unterarm folgt, zielt dann 61 Grad daneben.
#
# Gemessen wurde in Unity an Mixamos Zielhaltung (WaffeZielen),
# zurueckgerechnet in die Ruhelage und in Blenders Achsen gedreht:
#
#   Unity  (x, y, z)  ->  Blender  (-x, -z, y)
#
# In der T-Haltung zeigt der Lauf damit am rechten Arm nach aussen (-X)
# und das Waffenoberteil nach vorn (-Y). Genau das muss dabei
# herauskommen, und es ist die Probe, ob die Umrechnung stimmt.
#
# Neu messen laesst sich das mit dem Skript, das auch die Hauptachse des
# Gitters bestimmt. Achtung bei deren Vorzeichen: das weiteste Eck vom
# Schwerpunkt ist beim Pistolengitter der GRIFFBODEN, nicht die
# Muendung. Die Muendung ist das Ende, das weiter vom Handgelenk weg
# liegt - 29,8 gegen 7,1 cm.
LAUF_RUHE = (-0.8812, 0.1312, 0.4542)
OBEN_RUHE = (-0.1679, -0.9849, -0.0412)

# Wie weit die Hand vom Handgelenk entfernt greift, anteilig an der
# Handlaenge. Ein Griff liegt an der Fingerwurzel, nicht in der Handmitte.
GRIFF_IN_DER_HAND = 0.40

# Wie weit der Griff aus der Handflaeche heraussteht. Die Finger
# umschliessen ihn, die Waffe liegt also nicht in der Handebene.
GRIFF_UEBER_HANDFLAECHE = 0.010


# ======================================================================
# Laden
# ======================================================================

def laden():
    """Holt die Waffe herein. Erstes Teil ist der Koerper, dann das Magazin."""
    pfad = os.path.join(WAFFEN, WAFFE)
    if not os.path.exists(pfad):
        raise FileNotFoundError(pfad)

    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    neu = [o for o in bpy.data.objects if o not in vorher]

    netze = [o for o in neu if o.type == "MESH"]
    sonst = [o for o in neu if o.type != "MESH"]
    if not netze:
        raise RuntimeError(f"{WAFFE} enthaelt kein Netz")

    # Die Hilfsobjekte aus der Datei weg, aber die Weltlage behalten -
    # sonst springen die Netze an den Ursprung.
    for o in netze:
        welt = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = welt
    for o in sonst:
        bpy.data.objects.remove(o, do_unlink=True)

    koerper = next(o for o in netze if "magazin" not in o.name.lower())
    rest = [o for o in netze if o is not koerper]

    koerper.name = "Waffe_Pistole"
    koerper.data.name = "Waffe_Pistole"
    for o in rest:
        o.name = "Waffe_Pistole_Magazin"
        o.data.name = "Waffe_Pistole_Magazin"
    return [koerper] + rest


# ======================================================================
# Am Modell messen
# ======================================================================
#
# Alle Masse hier stehen im eigenen System des Waffenkoerpers, nicht in
# Weltkoordinaten. Das ist kein Detail: nach dem Einhaengen steht die
# Waffe woanders, und ein in Weltkoordinaten gemessener Griff waere
# danach falsch. Im eigenen System bleibt er richtig.

def _huelle(obj, bezug):
    """Die Huelle von obj, ausgedrueckt im System von bezug."""
    hinein = bezug.matrix_world.inverted() @ obj.matrix_world
    punkte = [hinein @ v.co for v in obj.data.vertices]
    tief = Vector((min(p.x for p in punkte), min(p.y for p in punkte),
                   min(p.z for p in punkte)))
    hoch = Vector((max(p.x for p in punkte), max(p.y for p in punkte),
                   max(p.z for p in punkte)))
    return tief, hoch


def masse(teile):
    """Griffmitte, Laufrichtung, Obenrichtung und Muendung der Waffe."""
    koerper = teile[0]
    k_tief, k_hoch = _huelle(koerper, koerper)
    k_mitte = (k_tief + k_hoch) * 0.5

    if len(teile) > 1:
        m_tief, m_hoch = _huelle(teile[1], koerper)
        m_mitte = (m_tief + m_hoch) * 0.5
        griff = m_mitte + (m_hoch - m_tief) * 0.45 * _hochachse(m_hoch - m_tief)
        magazin_mitte = m_mitte
    else:
        griff = Vector((k_mitte.x, k_mitte.y, k_tief.z))
        magazin_mitte = griff

    # Laufachse: laengste Ausdehnung, Muendung weg von der Griffmitte
    ausdehnung = k_hoch - k_tief
    i = max(range(3), key=lambda j: ausdehnung[j])
    lauf = Vector((0.0, 0.0, 0.0))
    lauf[i] = -1.0 if abs(k_tief[i] - griff[i]) > abs(k_hoch[i] - griff[i]) else 1.0

    # Oben: vom Magazin zur Waffenmitte, quer zum Lauf
    oben = k_mitte - magazin_mitte
    oben -= lauf * oben.dot(lauf)
    if oben.length < 1e-6:
        oben = Vector((0.0, 0.0, 1.0))
    oben.normalize()

    # Muendung: das Laufende, auf Laufhoehe statt auf Griffhoehe
    muendung = k_mitte + lauf * (ausdehnung[i] * 0.5)
    muendung += oben * (k_mitte - magazin_mitte).dot(oben) * 0.55
    return griff, lauf, oben, muendung


def _hochachse(ausdehnung):
    """Die laengste Achse eines Magazins ist seine Hochachse."""
    i = max(range(3), key=lambda j: ausdehnung[j])
    v = Vector((0.0, 0.0, 0.0))
    v[i] = 1.0
    return v


# ======================================================================
# Einhaengen
# ======================================================================

def anhaengen(arm_obj, teile, lauf_ziel, oben_ziel=None, hand="RightHand"):
    """Legt die Waffe in die Hand der gerade gesetzten Pose.

    lauf_ziel ist die Weltrichtung, in die der Lauf danach zeigt.
    Abgeleitet wird daraus eine Verschiebung im Knochensystem, die in
    jeder anderen Pose weiter gilt.
    """
    koerper = teile[0]
    griff_l, lauf_l, oben_l, _ = masse(teile)

    von = koerper.matrix_world.copy()
    dreh_von = von.to_3x3()
    griff_w = von @ griff_l
    lauf_w = (dreh_von @ lauf_l).normalized()
    oben_w = (dreh_von @ oben_l).normalized()
    seite_w = lauf_w.cross(oben_w).normalized()

    pb = arm_obj.pose.bones[hand]
    knochen = arm_obj.data.bones[hand]

    handgelenk = arm_obj.matrix_world @ pb.head
    fingerspitze = arm_obj.matrix_world @ pb.tail
    laengs = (fingerspitze - handgelenk).normalized()
    # Die lokale Z-Achse des Handknochens steht senkrecht auf der
    # Handflaeche; damit ist bekannt, zu welcher Seite die Finger schliessen.
    flaeche = ((arm_obj.matrix_world @ pb.matrix).to_3x3()
               @ Vector((0, 0, 1))).normalized()

    packstelle = (handgelenk
                  + laengs * (knochen.length * GRIFF_IN_DER_HAND)
                  - flaeche * GRIFF_UEBER_HANDFLAECHE)

    lauf_ziel = Vector(lauf_ziel).normalized()
    if oben_ziel is None:
        oben_ziel = Vector((0.0, 0.0, 1.0))
    oben_ziel = Vector(oben_ziel)
    oben_ziel -= lauf_ziel * oben_ziel.dot(lauf_ziel)
    oben_ziel.normalize()
    seite_ziel = lauf_ziel.cross(oben_ziel).normalized()

    # Drehung von der einen Dreibein-Lage in die andere
    b_von = Matrix.Identity(3)
    b_von.col[0], b_von.col[1], b_von.col[2] = seite_w, lauf_w, oben_w
    b_ziel = Matrix.Identity(3)
    b_ziel.col[0], b_ziel.col[1], b_ziel.col[2] = seite_ziel, lauf_ziel, oben_ziel
    dreh = (b_ziel @ b_von.transposed()).to_4x4()

    # Auf Weltpunkte angewandt: Griff auf die Packstelle, Lauf ans Ziel
    rueck = (Matrix.Translation(packstelle) @ dreh
             @ Matrix.Translation(-griff_w))

    # Gehaeutet, nicht an den Knochen gehaengt - mit einem einzigen
    # Knochen und Gewicht eins.
    #
    # Der Umweg hat einen Grund. Blender haengt ein Objekt ans
    # Knochenende und merkt sich den Versatz zum Knochenanfang in
    # matrix_parent_inverse. In Blender stimmt das Bild damit. Diese
    # Matrix ueberlebt den FBX-Weg nach Unity aber nicht: dort sitzt der
    # Knochenursprung am Handgelenk, und die Pistole schwebte genau eine
    # Handknochenlaenge daneben - achtzehn Zentimeter ueber der Faust,
    # die sich um nichts schloss.
    #
    # Eine Haut kennt das Problem nicht. Die Bindelage steht im FBX, und
    # der Koerper der Figur geht denselben Weg und kommt richtig an.
    rest = arm_obj.matrix_world @ knochen.matrix_local
    gestellt = arm_obj.matrix_world @ pb.matrix
    zurueck = rest @ gestellt.inverted()

    for o in teile:
        alt = o.matrix_world.copy()
        o.parent = arm_obj
        o.parent_type = "OBJECT"
        o.matrix_parent_inverse = arm_obj.matrix_world.inverted()
        # Erst an die richtige Stelle der gesetzten Pose, dann mit der
        # Hand zurueck in die Ruhelage. Dort wird gebunden; die Pose
        # stellt der Knochen danach selbst wieder her.
        o.matrix_world = zurueck @ rueck @ alt

        gruppe = o.vertex_groups.new(name=hand)
        gruppe.add(range(len(o.data.vertices)), 1.0, "REPLACE")
        haut = o.modifiers.new(name="Armature", type="ARMATURE")
        haut.object = arm_obj


def wohin(teile, arm_obj=None, hand="RightHand"):
    """Wo Muendung und Griff gerade in der Welt liegen, und wohin der Lauf zeigt.

    Mit arm_obj wird die Haut mitgerechnet: die Objektlage ist seit dem
    Einhaengen die Bindelage, bewegt wird die Waffe vom Handknochen. Ohne
    arm_obj kaeme hier die Ruhelage heraus, also die T-Pose.
    """
    koerper = teile[0]
    griff_l, lauf_l, oben_l, muendung_l = masse(teile)
    m = koerper.matrix_world
    if arm_obj is not None and hand in arm_obj.pose.bones:
        rest = arm_obj.matrix_world @ arm_obj.data.bones[hand].matrix_local
        gestellt = arm_obj.matrix_world @ arm_obj.pose.bones[hand].matrix
        m = gestellt @ rest.inverted() @ m
    return {
        "griff": m @ griff_l,
        "muendung": m @ muendung_l,
        "lauf": (m.to_3x3() @ lauf_l).normalized(),
        "oben": (m.to_3x3() @ oben_l).normalized(),
    }


def bauen(arm_obj, pose_setzen, lauf_ziel=LAUF_RUHE, oben_ziel=OBEN_RUHE):
    """Laedt die Waffe und haengt sie in der gesetzten Pose ein.

    Eingehaengt wird in der RUHELAGE. Die Richtungen oben im Modul sind
    darauf gerechnet; wer hier eine andere Pose setzt, muss auch andere
    Richtungen mitgeben, sonst sitzt die Waffe schief.

    Frueher wurde in unserer eigenen Zielpose eingepasst. Warum das mit
    Mixamos Animationen nicht mehr geht, steht bei LAUF_RUHE.
    """
    teile = laden()
    pose_setzen()
    bpy.context.view_layer.update()
    anhaengen(arm_obj, teile, lauf_ziel, oben_ziel)

    dreiecke = sum(len(p.vertices) - 2 for o in teile for p in o.data.polygons)
    lage = wohin(teile, arm_obj)
    print(f"  Waffe {WAFFE}: {len(teile)} Teile, {dreiecke} Dreiecke")
    print(f"    Griff in der Ruhelage  "
          f"y {lage['griff'].y:+.3f}  z {lage['griff'].z:+.3f}")
    print(f"    Muendung               "
          f"y {lage['muendung'].y:+.3f}  z {lage['muendung'].z:+.3f}")
    return teile
