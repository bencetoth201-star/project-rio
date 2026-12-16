"""Baut die Spielfigur mit allen Animationen und schreibt figur.fbx.

Die Animationen selbst stehen in figur_bewegung.py: Bild fuer Bild
gerechnet, Beine ueber IK, Fuesse fest am Boden. Hier ist nur noch der
Rahmen - Figur, Haare, Waffe, Ruhelage, Export - und die Ruhelage A_TPose,
an der Unity den Avatar einmisst.

Die Haltungen von Hand, die hier frueher standen, sind ersetzt. Erst
kamen sie aus Weltwinkeln je Knochen, dann eine Weile von Mixamo; beides
passte auf diese Figur nicht.

    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" ^
        --background --python Tools/blender/figur_animationen.py

Posiert wird in Weltachsen, nicht in Knochenachsen. Das ist der Grund,
warum dieser Teil ueberhaupt lesbar ist: ein Knochen hat seine eigenen
Achsen, die von seiner Richtung und seinem Roll abhaengen, und "drehe den
Oberschenkel um seine lokale X-Achse" sagt niemandem etwas. "Schwinge das
linke Bein 25 Grad nach vorne" dagegen schon. Die Umrechnung macht
drehen().

Merksatz fuer die Vorzeichen: die Figur schaut nach -Y.
  Drehung um  X  positiv  -> Bein nach hinten, Arm nach hinten
  Drehung um  Y  positiv  -> linker Arm nach unten, rechter nach oben
  Drehung um  Z  positiv  -> nach links gedreht
"""
import math
import os
import sys

import bpy
from mathutils import Quaternion, Vector

ORDNER = os.path.dirname(os.path.abspath(__file__))
if ORDNER not in sys.path:
    sys.path.append(ORDNER)

import figur_bauen as F
import figur_bewegung as FB
import figur_haare as H
import figur_waffen as W
import figur_masse as M

ZIEL = os.path.abspath(os.path.join(ORDNER, "..", "..",
                                    "Assets", "Rio", "Modelle", "Figur"))

# Die Bildnummern in den Animationen unten zaehlen in Takten, nicht in
# ausgegebenen Bildern. DICHTE sagt, wie viele Bilder je Takt
# herauskommen; die Dauer einer Animation bleibt dabei gleich, weil die
# Bildrate mitwaechst.
#
# Warum das noetig ist: der Sprint dauert 0,42 Sekunden. Bei 24 Bildern je
# Sekunde sind das zehn Bilder fuer einen ganzen Laufzyklus. Unity spielt
# mit 60 und muss dazwischen raten; aus einer runden Bewegung werden zehn
# gerade Stuecke, und das sieht man als Ruckeln.
TAKTE_JE_SEKUNDE = 24
DICHTE = 3
# Bildrate der Szene und damit der Ausgabe: die der gerechneten
# Animationen. Die Takte oben gelten nur noch fuer die Ruhelage.
FPS = FB.FPS


# ======================================================================
# Posieren
# ======================================================================

def drehen(pb, drehungen):
    """Setzt die Drehung eines Knochens aus Angaben in Weltachsen.

    drehungen ist eine Liste von (achse, grad); die Achsen sind Weltachsen,
    und sie bleiben es auch, wenn mehrere angegeben sind.

    Das war der Fehler, an dem der Gang gescheitert ist. Vorher wurde jede
    Achse einzeln in die Ruhelage des Knochens umgerechnet und die
    Drehungen dann aneinandergehaengt. Damit wirkt die zweite Drehung um
    eine Achse, die die erste schon mitgedreht hat.

    Am Arm war das fatal. Im T-Pose zeigt der Arm entlang X. Erst wird er
    um Y nach unten geklappt; die X-Achse klappt mit und zeigt danach
    ungefaehr den Arm entlang. Die Drehung um X, die den Arm nach vorne und
    hinten schwingen sollte, wurde dadurch zu einer Drehung um den Arm
    selbst - der Arm schwang nicht, er schraubte sich, und die Hand kippte
    seitlich weg. Genau so sah es aus.

    Jetzt wird die ganze Drehung erst in Weltkoordinaten zusammengesetzt
    und danach in einem Stueck in die Knochenachsen gedreht. Die zuletzt
    angegebene Drehung ist die, die aussen liegt.
    """
    pb.rotation_mode = "QUATERNION"
    rest = pb.bone.matrix_local.to_3x3()
    inv = rest.inverted()

    welt = Quaternion((1, 0, 0, 0))
    for achse, grad in drehungen:
        welt = Quaternion(Vector(achse).normalized(), math.radians(grad)) @ welt

    # Dieselbe Drehung, in den Achsen des Knochens ausgedrueckt
    pb.rotation_quaternion = (inv @ welt.to_matrix() @ rest).to_quaternion()


def haltung_setzen(arm_obj, haltung):
    """Setzt eine ganze Pose. Knochen ohne Eintrag gehen in die Ruhelage."""
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion((1, 0, 0, 0))
        pb.location = (0, 0, 0)

    for name, drehungen in haltung.items():
        if name == "_hub":
            continue
        pb = arm_obj.pose.bones.get(name)
        if pb is None:
            raise KeyError(f"Knochen {name} gibt es nicht")
        drehen(pb, drehungen)

    # _hub hebt oder senkt die ganze Figur, ueber die Hueften
    hub = haltung.get("_hub", 0.0)
    if hub:
        hips = arm_obj.pose.bones["Hips"]
        rest = hips.bone.matrix_local.to_3x3()
        hips.location = rest.inverted() @ Vector((0, 0, hub))


def schluessel(arm_obj, frame):
    for pb in arm_obj.pose.bones:
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        if pb.name == "Hips":
            pb.keyframe_insert("location", frame=frame)


def aktion(arm_obj, name, bilder, zyklus=True, bogen=False):
    """Baut eine Aktion aus (Takt, Haltung)-Paaren.

    Bei einem Zyklus wird die erste Haltung am Ende wiederholt, damit der
    Uebergang von der letzten zur ersten Bildnummer sauber laeuft.

    bogen entscheidet ueber die Form der Kurve zwischen den Haltungen:

    Ohne (AUTO_CLAMPED) laeuft die Kurve an jeder Haltung waagerecht aus.
    Das ist richtig, wo eine Haltung wirklich ein Umkehrpunkt ist - beim
    Sprung, beim Atmen im Stand. In einem Laufzyklus ist es falsch: dort
    ist jede Haltung nur eine Durchgangsstellung, und die Figur bremst an
    jeder einzelnen ab und beschleunigt wieder. Sechs Haltungen je Zyklus
    ergeben dann sechs kleine Stopps - das "zack, zack, zack".

    Mit bogen (AUTO) laeuft eine durchgehende Kurve durch die Haltungen
    hindurch, ohne an ihnen anzuhalten.
    """
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    akt = bpy.data.actions.new(name)
    akt.use_fake_user = True
    arm_obj.animation_data.action = akt

    folge = list(bilder)
    if zyklus:
        letzte = folge[-1][0]
        folge.append((letzte + (folge[1][0] - folge[0][0]), folge[0][1]))

    for takt, haltung in folge:
        haltung_setzen(arm_obj, haltung)
        schluessel(arm_obj, 1.0 + (takt - 1.0) * DICHTE)

    gedreht = quaternionen_glaetten(akt)

    griff = "AUTO" if bogen else "AUTO_CLAMPED"
    for kurve in kurven(akt):
        for k in kurve.keyframe_points:
            k.interpolation = "BEZIER"
            k.handle_left_type = griff
            k.handle_right_type = griff

    if gedreht:
        print(f"  {name}: {gedreht} Schluesselbilder umgedreht")

    arm_obj.animation_data.action = None
    return akt


def quaternionen_glaetten(akt):
    """Dreht Quaternionen so, dass aufeinanderfolgende nahe beieinander liegen.

    Ein Quaternion und sein Negativ beschreiben dieselbe Drehung. Beim
    Interpolieren ist das aber nicht gleichgueltig: liegen zwei
    aufeinanderfolgende Schluesselbilder auf gegenueberliegenden
    Halbkugeln, nimmt Blender den langen Weg und dreht den Knochen fast
    einmal herum, statt die paar Grad dazwischen.

    Genau das sah man an den Beinen: statt eines Schritts machten sie eine
    Schleife. Jede Drehung wird hier, wenn noetig, durch ihr Negativ
    ersetzt - dieselbe Haltung, aber der kurze Weg dorthin.

    Liefert, wie viele Schluesselbilder umgedreht wurden.
    """
    gruppen = {}
    for fc in kurven(akt):
        if not fc.data_path.endswith("rotation_quaternion"):
            continue
        gruppen.setdefault(fc.data_path, {})[fc.array_index] = fc

    gedreht = 0
    for achsen in gruppen.values():
        if len(achsen) != 4:
            continue
        vier = [achsen[i] for i in range(4)]
        anzahl = min(len(c.keyframe_points) for c in vier)
        vorher = None
        for k in range(anzahl):
            q = [c.keyframe_points[k].co[1] for c in vier]
            if vorher is not None:
                punkt = sum(a * b for a, b in zip(q, vorher))
                if punkt < 0.0:
                    for c in vier:
                        kp = c.keyframe_points[k]
                        kp.co[1] = -kp.co[1]
                        kp.handle_left[1] = -kp.handle_left[1]
                        kp.handle_right[1] = -kp.handle_right[1]
                    q = [-x for x in q]
                    gedreht += 1
            vorher = q
    return gedreht


def kurven(akt):
    """Alle F-Kurven einer Aktion, egal welche Blender-Fassung.

    Bis Blender 4.3 hingen die Kurven direkt an der Aktion. Seit 4.4 gibt
    es Ebenen, Streifen und Slots dazwischen; action.fcurves existiert dann
    nicht mehr.
    """
    direkt = getattr(akt, "fcurves", None)
    if direkt is not None:
        for fc in direkt:
            yield fc
        return

    for ebene in akt.layers:
        for streifen in ebene.strips:
            for beutel in getattr(streifen, "channelbags", ()):
                for fc in beutel.fcurves:
                    yield fc


def tpose():
    """Ein einzelnes Bild in der Ruhelage.

    Der Clip wird im Spiel nie abgespielt. Er ist dafuer da, dass Unity
    beim Import den T-Pose sieht.

    Unity zeigt am Modell das erste Bild des alphabetisch ersten Clips, und
    genau daraus misst es den Humanoid-Avatar ein. Ohne diesen Clip war das
    "Ducken" - der Avatar wurde auf einer geduckten Figur eingemessen, und
    danach stimmte in jeder Animation die Armhaltung nicht mehr. Der Name
    faengt mit A an, damit er vorne steht.
    """
    return [(1, {})]


def main():
    koerper, arm_obj, art = F.bauen()
    haare = H.bauen(arm_obj)

    # Eingehaengt wird in der Ruhelage. Frueher war es unsere eigene
    # Zielpose - das ging, solange die Animationen auch aus Blender
    # kamen. Mixamo haelt das Handgelenk anders, und die Waffe stand
    # dann schief in der Hand. Die Ruhelage ist der eine Nullpunkt, den
    # beide Seiten teilen; welche Richtung der Lauf dort bekommt, steht
    # in figur_waffen.LAUF_RUHE.
    haltung_setzen(arm_obj, {})
    waffen = W.bauen(arm_obj, lambda: haltung_setzen(arm_obj, {}))

    bpy.context.scene.render.fps = FPS

    gebaut = []
    akt = aktion(arm_obj, "A_TPose", tpose(), False, False)
    gebaut.append(("A_TPose", akt, 0.0))

    sk = FB.Skelett(arm_obj)
    kennzahlen = []
    for name, bewegung, dauer, zyklus in FB.alle(sk):
        # Wie weit ein Fuss, der stehen soll, sein Ziel verfehlt - weil das
        # Bein nicht hinreicht. Mehr als ein paar Millimeter sieht man als
        # Rutschen.
        if hasattr(bewegung, "fehl"):
            bewegung.fehl = 0.0
        akt = FB.aufnehmen(sk, name, bewegung, dauer, zyklus,
                           quaternionen_glaetten, kurven)
        gebaut.append((name, akt, dauer))
        kenn = []
        if hasattr(bewegung, "info"):
            kenn.append(bewegung.info())
        if hasattr(bewegung, "fehl"):
            kenn.append(f"Standfuss verfehlt hoechstens {bewegung.fehl * 1000:.1f} mm")
        if kenn:
            kennzahlen.append(f"  {name}: " + "; ".join(kenn))

    # Zurueck in die Ruhelage.
    #
    # Das ist nicht Kosmetik. Die FBX schreibt die aktuelle Pose als
    # Grundstellung des Skeletts, und Unity misst den Humanoid-Avatar genau
    # daran ein. Ohne diesen Schritt stand in der Datei die zuletzt gebaute
    # Animation - die Hocke -, und der Avatar wurde auf einer geduckten
    # Figur eingemessen: Huefte auf 0,62 m statt 0,95 m, Arme unten.
    #
    # Die Aktion muss dafuer abgehaengt und der Abhaengigkeitsgraph neu
    # gerechnet werden, sonst sieht der Exporter weiter die alte Pose.
    if arm_obj.animation_data is not None:
        arm_obj.animation_data.action = None
    haltung_setzen(arm_obj, {})
    bpy.context.view_layer.update()

    hips = arm_obj.pose.bones["Hips"]
    kopf = arm_obj.pose.bones["Head"]
    pruef_hips = (arm_obj.matrix_world @ hips.matrix).translation.z
    pruef_kopf = (arm_obj.matrix_world @ kopf.matrix).translation.z
    if abs(pruef_hips - M.HUEFTE) > 0.01 or abs(pruef_kopf - M.NACKEN) > 0.01:
        raise SystemExit(
            f"Ruhelage stimmt nicht: Huefte {pruef_hips:.3f} statt {M.HUEFTE:.3f}, "
            f"Kopf {pruef_kopf:.3f} statt {M.NACKEN:.3f}")

    os.makedirs(ZIEL, exist_ok=True)
    pfad = os.path.join(ZIEL, "figur.fbx")

    bpy.ops.object.select_all(action="DESELECT")
    koerper.select_set(True)
    arm_obj.select_set(True)
    for h in haare:
        h.select_set(True)
    for w in waffen:
        w.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    # FBX statt glTF, und zwar nur fuer die Figur.
    #
    # Zwei Gruende. Erstens bricht der glTF-Importer an gehaeuteten Gittern
    # mit einem Fehler in SortAndNormalizeBoneWeightsJob ab - ein Fehler in
    # der Bibliothek, kein Problem der Datei. Zweitens, und wichtiger: nur
    # Unitys eigener Importer kann Humanoid-Avatare bauen. Erst damit sind
    # die Animationen zwischen Figuren austauschbar, und genau dafuer heissen
    # die Knochen wie bei Unity.
    #
    # Haeuser und Strassen bleiben bei glTF; die sind nicht gehaeutet.
    bpy.ops.export_scene.fbx(
        filepath=pfad,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        # Ohne das haengt Unity an jeden Knochen noch einen Endknochen an
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        apply_scale_options="FBX_SCALE_ALL",
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.0,
        bake_anim_step=1.0,
        axis_forward="-Z",
        axis_up="Y",
    )

    mesh = koerper.data
    dreiecke = sum(len(p.vertices) - 2 for p in mesh.polygons)
    print()
    print("=" * 62)
    print(f"  Figur mit Animationen, Haeutung {art}")
    print(f"  Hoehe    {max(v.co.z for v in mesh.vertices):.3f} m")
    print(f"  Dreiecke {dreiecke}, Knochen {len(arm_obj.data.bones)}")
    print("  Animationen:")
    for name, akt, sek in gebaut:
        print(f"      {name:<10} {sek:4.2f} s   {sum(1 for _ in kurven(akt)):3d} Kurven")
    print("  Varianten:", ", ".join(h.name for h in haare))
    print("  Kennzahlen:")
    for zeile in kennzahlen:
        print("  " + zeile)
    print(f"  Datei    {pfad}")
    print("=" * 62)

    fehlt = [n for n, _, _ in gebaut
             if n not in {a.name for a in bpy.data.actions}]
    if fehlt:
        print("  FEHLER: nicht gebaut:", ", ".join(fehlt))
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
