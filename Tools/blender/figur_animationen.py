"""Die Animationen der Spielfigur: Stehen, Gehen, Sprinten, Springen, Ducken.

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
import figur_haare as H
import figur_waffen as W
import figur_masse as M

ZIEL = os.path.abspath(os.path.join(ORDNER, "..", "..",
                                    "Assets", "RioFigur", "Modelle"))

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
FPS = TAKTE_JE_SEKUNDE * DICHTE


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


# ======================================================================
# Haltungen
# ======================================================================

X = (1, 0, 0)
Y = (0, 1, 0)
Z = (0, 0, 1)


def grund(arm_links=72, arm_rechts=-72, ellbogen=26):
    """Die Grundhaltung: Arme unten statt im T-Pose.

    Die Ruhelage des Skeletts ist der T-Pose, weil Unity den zum Einmessen
    des Avatars braucht. Gespielt wird er nie - jede Animation faengt
    damit an, die Arme herunterzunehmen.
    """
    return {
        "LeftUpperArm":  [(Y, arm_links), (Z, -6)],
        "RightUpperArm": [(Y, arm_rechts), (Z, 6)],
        "LeftLowerArm":  [(Z, -ellbogen)],
        "RightLowerArm": [(Z, ellbogen)],
        "LeftHand":      [(Z, -4)],
        "RightHand":     [(Z, 4)],
    }


def mit(basis, **extra):
    """Grundhaltung plus einzelne Aenderungen."""
    h = {k: list(v) for k, v in basis.items()}
    for name, wert in extra.items():
        name = name.replace("__", ".")
        if name == "_hub":
            h["_hub"] = wert
        else:
            h[name] = wert
    return h


# ---------------------------------------------------------------- Stehen

def stehen():
    """Ruhiges Stehen mit Atmung. Zwei Sekunden, laeuft im Kreis.

    Eine Leerlaufanimation darf nicht still stehen - eine Figur, die sich
    gar nicht bewegt, sieht aus wie eingefroren, nicht wie ruhig. Es
    braucht aber auch nicht viel: Brustkorb heben, Gewicht leicht
    verlagern, Kopf minimal mitgehen.
    """
    g = grund()
    a = mit(g, Chest=[(X, -2)], Head=[(X, 1)], _hub=0.0)
    b = mit(g, Chest=[(X, -5)], Head=[(X, -1)], Spine=[(Z, 1.5)],
            LeftUpperArm=[(Y, 73.5), (Z, -6)],
            RightUpperArm=[(Y, -73.5), (Z, 6)], _hub=0.012)
    c = mit(g, Chest=[(X, -3)], Head=[(X, 0)], Spine=[(Z, -1)], _hub=0.004)
    return [(1, a), (17, b), (33, c)]


# ---------------------------------------------------------------- Gehen

def _schritt(vorne, hinten, knie_vorne, knie_hinten, arm_vorne, arm_hinten,
             hub, neigung=5, drall=0.0, kippen=0.0, spreizen=3.0,
             schulter_ab=0.0, ellbogen=34.0, aussen=13.0):
    """Ein Bein vorne, eins hinten - die Grundstellung eines Schritts.

    vorne/hinten sind Winkel um die X-Achse. Positiv ist nach hinten,
    deshalb steht beim vorderen Bein ein negativer Wert.

    arm_vorne/arm_hinten gehoeren zu den Beinen, nicht zu den Armen: der
    Arm schwingt gegen das Bein derselben Seite. Geht das linke Bein nach
    vorne, geht der linke Arm nach hinten. Vorher bekam der linke Arm
    denselben Wert wie das linke Bein - das ist Passgang, und zwar der
    Grund, warum der Oberkoerper wie angeschraubt aussah.

    drall      Becken und Schultern drehen gegeneinander um die Hochachse.
    kippen     Das Becken kippt zur Seite des Standbeins ab.
    spreizen   Wie weit die Beine seitlich auseinanderstehen.
    schulter_ab  Die fuehrende Schulter sinkt leicht ab.
    ellbogen   Wie stark der Arm im Ellbogen gebeugt ist.
    aussen     Wie weit die Arme vom Rumpf abstehen.
    """
    g = grund()
    return mit(
        g,
        # Oberkoerper: Vorlage, Gegendrall, seitliche Balance
        Spine=[(X, neigung), (Z, -drall * 0.55), (Y, -kippen * 0.45)],
        Chest=[(Z, -drall * 0.45), (Y, -kippen * 0.35 - schulter_ab)],
        Head=[(Z, drall * 0.5), (Y, kippen * 0.3)],

        # Becken dreht mit dem vorderen Bein und kippt zum Standbein
        Hips=[(Z, drall), (Y, kippen)],

        LeftUpperLeg=[(Y, -spreizen), (X, vorne)],
        RightUpperLeg=[(Y, spreizen), (X, hinten)],
        LeftLowerLeg=[(X, knie_vorne)],
        RightLowerLeg=[(X, knie_hinten)],
        LeftFoot=[(X, -vorne * 0.35)],
        RightFoot=[(X, -hinten * 0.25)],

        # Der Arm wird erst nach unten geklappt und ein Stueck vom Rumpf
        # weggestellt, und schwingt danach um die Weltachse X vor und
        # zurueck - gegenlaeufig zum Bein derselben Seite.
        LeftUpperArm=[(Y, 70), (Z, -aussen), (X, arm_hinten)],
        RightUpperArm=[(Y, -70), (Z, aussen), (X, arm_vorne)],
        LeftLowerArm=[(Z, -ellbogen - abs(arm_hinten) * 0.30)],
        RightLowerArm=[(Z, ellbogen + abs(arm_vorne) * 0.30)],
        LeftHand=[(Z, -8)],
        RightHand=[(Z, 8)],
        _hub=hub,
    )


def gehen(bilder=15):
    """Gehzyklus mit lockerem, breitem Gang.

    Vier Stellungen je Halbschritt: Aufsetzen, tiefster Punkt,
    Durchschwingen, hoechster Punkt.

    Gegenueber dem ersten Versuch sind drei Dinge anders, und alle drei
    waren als "komisch" zu sehen:

    Die Knie hoben viel zu weit. Beim Durchschwingen stand da 32 Grad
    Kniebeugung - das ist ein Steigschritt, kein Gehen, und sah aus wie
    Staksen. Jetzt 20 Grad.

    Becken und Schultern standen starr. Ein Gang lebt davon, dass sie
    sich gegeneinander drehen und das Becken zum Standbein kippt; ohne
    das bewegt sich nur das Fahrwerk, und der Oberkoerper schwebt steif
    darueber.

    Die Arme schwangen weit nach vorne und lagen dabei eng am Koerper.
    Jetzt haengen sie ein Stueck nach aussen und schwingen weniger -
    locker statt zackig.

    Der Zyklus ist laenger (22 statt 18 Bilder). Ein ruhigerer Takt wirkt
    schwerer; die Schrittlaenge gleicht das Tempo wieder aus.
    """
    # Die Haltung, die den Gang traegt - unabhaengig vom Schritt:
    #
    # neigung  Fast aufrecht statt vorgebeugt. Wer nach vorne gelehnt
    #          geht, wirkt, als haette er es eilig. Brust raus, Kinn hoch.
    # aussen   Die Arme haengen deutlich vom Rumpf ab. Das ist das eine
    #          Merkmal, an dem man einen breiten Gang sofort erkennt.
    # spreizen Breiter Stand. Macht den Schritt schwer statt zierlich.
    def g(vorne, hinten, kv, kh, av, ah, hub, drall, kippen, schulter_ab):
        return _schritt(vorne, hinten, kv, kh, av, ah, hub,
                        neigung=2, aussen=16.0, spreizen=4.2, ellbogen=30.0,
                        drall=drall, kippen=kippen, schulter_ab=schulter_ab)

    # Ein halber Zyklus; die zweite Haelfte ist der gespiegelte erste.
    halb = [
        # Aufsetzen links vorne, Gewicht kommt auf links
        (-27, 23, 6, 14, -15, 15, 0.000, -12, 2.5, 2.0),
        # Tiefster Punkt, volles Gewicht auf links
        (-16, 28, 13, 10, -9, 9, -0.028, -7, 5.0, 2.5),
        # Durchschwingen, Beine nebeneinander
        (2, 18, 8, 24, -2, 2, 0.007, 0, 1.0, 0.0),
        # Hoechster Punkt, Abstossen hinten
        (19, -7, 5, 22, 7, -7, 0.022, 7, -1.5, -1.0),
    ]
    haltungen = [g(*h) for h in halb]
    haltungen += [g(hi, vo, kh, kv, ah, av, hub, -dr, -ki, -sa)
                  for vo, hi, kv, kh, av, ah, hub, dr, ki, sa in halb]

    return _verteilen(haltungen, bilder)


def _verteilen(haltungen, bilder):
    """Legt Haltungen gleichmaessig auf eine Zykluslaenge.

    Die Bildnummern duerfen gebrochen sein, und das ist der Punkt. Vorher
    wurde gerundet: sechs Haltungen auf zehn Bilder ergaben die Nummern
    1, 3, 4, 6, 8, 9 - Abstaende von 2, 1, 2, 2, 1. Zwei von sechs
    Haltungen standen also nur halb so lange wie die anderen, und das ist
    im Lauf als Stolpern zu sehen, zweimal je Zyklus.
    """
    n = len(haltungen)
    return [(1.0 + i * bilder / n, h) for i, h in enumerate(haltungen)]


def sprinten(bilder=10):
    """Sprint.

    Ein Sprint ist kein schnelleres Gehen, und genau so sah es aus. Die
    Unterschiede sind nicht das Tempo, sondern die Haltung:

    Die Ellbogen sind fest um die neunzig Grad gebeugt und bleiben es. Beim
    Gehen haengt der Arm fast gerade; beim Sprint pumpt ein kurzer, steifer
    Hebel. Daran erkennt man einen Sprint sofort, auch aus der Entfernung.

    Die Arme liegen eng am Rumpf statt locker auszuhaengen, der Oberkoerper
    neigt sich deutlich nach vorne, die Ferse kommt hinten weit hoch, und
    es gibt eine Phase, in der beide Fuesse in der Luft sind.
    """
    def s(vorne, hinten, kv, kh, av, ah, hub, drall, kippen):
        return _schritt(vorne, hinten, kv, kh, av, ah, hub, neigung=17,
                        drall=drall, kippen=kippen, spreizen=1.5,
                        ellbogen=88.0, aussen=5.0)

    # Ein halber Zyklus, danach gespiegelt. vorne ist das linke Bein.
    #
    # Die Winkel sind kleiner als im ersten Versuch. Dort standen 40 Grad
    # vorne gegen 44 Grad hinten - 84 Grad Spreizung, also ein Weitsprung
    # je Schritt. Ein Sprinter beugt die Huefte etwa 35 Grad nach vorne und
    # streckt sie 25 Grad nach hinten; die Laenge kommt aus der Flugphase,
    # nicht aus der Spreizung.
    #
    # Was den Sprint ausmacht, ist stattdessen das Knie: hinten klappt es
    # bis fast zum Gesaess zu und schwingt gefaltet nach vorne durch.
    halb = [
        # Linker Fuss setzt auf, rechtes Knie faengt an zuzuklappen
        (-46, 33, 18, 66, -42, 60, 0.018, -11, 2.0),
        # Linkes Standbein unter dem Koerper, rechtes Knie hoch
        (-12, 27, 28, 88, -34, 16, -0.036, -5, 4.0),
        # Linker Fuss stoesst ab, rechtes Bein schwingt gefaltet vor
        (33, -24, 49, 102, 31, -43, 0.056, 7, -1.5),
    ]
    haltungen = []
    for vo, hi, kv, kh, av, ah, hub, dr, ki in halb:
        haltungen.append(s(vo, hi, kv, kh, av, ah, hub, dr, ki))
    for vo, hi, kv, kh, av, ah, hub, dr, ki in halb:
        haltungen.append(s(hi, vo, kh, kv, ah, av, hub, -dr, -ki))

    return _verteilen(haltungen, bilder)


def springen():
    """Sprung: ducken, abstossen, fliegen, landen. Kein Zyklus.

    Die Animation ist absichtlich laenger als der eigentliche Sprung. In
    Unity wird sie zerschnitten: die ersten Bilder sind der Absprung, die
    mittleren laufen in der Luft, die letzten die Landung. So braucht es
    nur eine Datei statt drei.
    """
    g = grund()

    def haltung(huefte, knie, arme, hub, rumpf=0):
        return mit(
            g,
            Spine=[(X, rumpf)],
            LeftUpperLeg=[(X, huefte)], RightUpperLeg=[(X, huefte)],
            LeftLowerLeg=[(X, knie)], RightLowerLeg=[(X, knie)],
            LeftFoot=[(X, -huefte * 0.5)], RightFoot=[(X, -huefte * 0.5)],
            LeftUpperArm=[(Y, 72), (Z, -6), (X, arme)],
            RightUpperArm=[(Y, -72), (Z, 6), (X, arme)],
            LeftLowerArm=[(Z, -42)], RightLowerArm=[(Z, 42)],
            _hub=hub,
        )

    return [
        (1,  haltung(0, 4, 0, 0.0)),            # Stand
        (5,  haltung(-34, 62, 30, -0.145, 16)),  # Tief gehen, Arme zurueck
        (9,  haltung(-6, 8, -52, 0.030, -4)),    # Abstoss, Arme hoch
        (15, haltung(-16, 26, -30, 0.055, 2)),   # Flug
        (21, haltung(-26, 44, -6, 0.020, 8)),    # Fallen, Beine vor
        (25, haltung(-40, 70, 24, -0.120, 18)),  # Landung abfedern
        (33, haltung(0, 4, 0, 0.0)),             # Wieder aufrichten
    ]


def _hocke(g, tief, huefte_l, huefte_r, knie_l, knie_r, hub_extra=0.0, atem=0.0):
    """Eine Haltung in der Hocke. Gemeinsame Grundlage fuer Stehen und Gehen."""
    return mit(
        g,
        Spine=[(X, 26)], Chest=[(X, 8 + atem)], Head=[(X, -24)],
        LeftUpperLeg=[(X, huefte_l)], RightUpperLeg=[(X, huefte_r)],
        LeftLowerLeg=[(X, knie_l)], RightLowerLeg=[(X, knie_r)],
        LeftFoot=[(X, -(huefte_l + knie_l) * 0.42)],
        RightFoot=[(X, -(huefte_r + knie_r) * 0.42)],
        LeftUpperArm=[(Y, 62), (Z, -10), (X, -26)],
        RightUpperArm=[(Y, -62), (Z, 10), (X, -26)],
        LeftLowerArm=[(Z, -58)], RightLowerArm=[(Z, 58)],
        _hub=-tief * 0.74 + hub_extra,
    )


def ducken_gehen(bilder=14):
    """Gehen in der Hocke.

    Ohne diese Animation spielte beim geduckten Laufen die Standhocke
    weiter - die Figur glitt mit stillstehenden Beinen ueber die Strasse.

    Der erste Versuch war fast so schlimm: die Beinwinkel unterschieden
    sich kaum, der Schritt war 16 cm lang und ergab 0,26 m/s. Jetzt wechseln
    die Beine deutlich, bei rund 1,2 m/s.
    """
    g = grund(arm_links=66, arm_rechts=-66, ellbogen=36)
    tief = M.HUEFTE - M.KNIE * 1.05

    def h(hl, hr, kl, kr, hub):
        return _hocke(g, tief, hl, hr, kl, kr, hub_extra=hub)

    haltungen = [
        h(-108, -46, 118, 74, 0.000),
        h(-96, -62, 126, 80, -0.028),
        h(-74, -80, 106, 106, 0.016),
        h(-46, -108, 74, 118, 0.000),
        h(-62, -96, 80, 126, -0.028),
        h(-80, -74, 106, 106, 0.016),
    ]
    return _verteilen(haltungen, bilder)


def ducken():
    """Geduckt stehen. Wie Stehen, nur tief - und das ist der Punkt.

    Ducken kostet als Bewegungszustand fast nichts: eine Haltung, ein
    kuerzerer Kollider. Teuer ist erst ein Deckungssystem, bei dem die
    Welt wissen muss, wo man sich hinter etwas stellen kann. Das ist hier
    bewusst nicht gebaut.
    """
    g = grund(arm_links=66, arm_rechts=-66, ellbogen=36)
    tief = M.HUEFTE - M.KNIE * 1.05        # wie weit die Hueften sinken

    # Der Oberkoerper geht nach VORNE, nicht nach hinten. Mit dem falschen
    # Vorzeichen lehnte die Figur zurueck und sass auf einem unsichtbaren
    # Stuhl. In der Hocke ist der Oberkoerper das Gegengewicht zum Gesaess.
    def haltung(atem):
        return _hocke(g, tief, -78, -74, 104, 100, atem=atem)

    return [(1, haltung(0)), (21, haltung(3)), (41, haltung(1))]


# ======================================================================
# Bauen und ausgeben
# ======================================================================

# ----------------------------------------------------------- Mit Waffe
#
# Drei Haltungen, und alle drei muessen auch beim Laufen funktionieren:
# in Unity laufen sie auf einer eigenen Ebene, die nur den Oberkoerper
# betrifft. Die Beine kommen weiter aus Gehen oder Sprinten.
#
# Deshalb fasst keine dieser Haltungen die Beine an.


def _waffenarm(vor, ellbogen, aussen=8.0, hand=6.0, quer=0.0,
               kippen=0.0, neigen=0.0):
    """Der rechte Arm mit der Waffe.

    vor       wie weit der Arm nach vorne gefuehrt ist (0 = haengend)
    ellbogen  wie stark er gebeugt ist
    aussen    wie weit der Ellbogen vom Rumpf absteht
    quer      zieht den Arm vor dem Koerper nach links, zur Mitte hin
    hand      Handgelenk um die Hochachse
    kippen    Handgelenk zur Seite - legt die Waffe schraeg
    neigen    Handgelenk auf und ab - hebt und senkt die Muendung

    quer ist das Gegenstueck zum gleichnamigen Wert am Stuetzarm. Ohne
    ihn bleibt die Waffe dort, wo die rechte Schulter steht - vierzig
    Zentimeter neben der Mitte -, und die linke Hand muss quer vor dem
    Koerper hinterhergreifen. Beide Haende gehoeren zur Mitte.
    """
    return {
        "RightUpperArm": [(Y, -72 - vor * 0.18), (Z, aussen), (X, -vor),
                          (Z, quer)],
        "RightLowerArm": [(Z, ellbogen)],
        "RightHand": [(Z, hand), (Y, kippen), (X, neigen)],
    }


def _stuetzarm(vor, ellbogen, quer, aussen=-10.0):
    """Der linke Arm. quer zieht ihn vor dem Koerper nach rechts."""
    return {
        "LeftUpperArm": [(Y, 72 + vor * 0.10), (Z, aussen), (X, -vor), (Z, -quer)],
        "LeftLowerArm": [(Z, -ellbogen)],
        "LeftHand": [(Z, -8)],
    }


def waffe_bezug():
    """Die Haltung, in der die Waffe in die Hand gelegt wird.

    Sie ist nirgends zu sehen; sie ist nur das Mass. Frueher wurde in
    der Zielhaltung eingehaengt, und das hatte eine unangenehme Folge:
    jede Aenderung am Zielen aenderte auch, wie die Waffe in jeder
    anderen Haltung in der Hand liegt. Das Nachladen verdrehte sich mit,
    obwohl niemand es angefasst hatte.

    Deshalb steht diese Haltung fest und wird nicht mehr angeruehrt. Sie
    ist die alte Zielhaltung - die, aus der das Nachladen entstanden
    ist. Dass die Waffe in der neuen Zielhaltung trotzdem genau nach
    vorne zeigt, besorgt dort das Handgelenk.
    """
    return mit(grund(),
               Spine=[(X, 5), (Z, -6)],
               Chest=[(X, 0), (Z, -12)],
               Neck=[(Z, 6)],
               Head=[(Z, 7), (X, 3)],
               **_waffenarm(vor=82, ellbogen=18, aussen=4, hand=2),
               **_stuetzarm(vor=71, ellbogen=28, quer=36, aussen=-16))


def waffe_halten():
    """Die Waffe locker gehalten, bereit aber nicht im Anschlag.

    Das ist die Haltung, in der man herumlaeuft. Vorher stand der Arm
    dabei halb ausgestreckt auf Brusthoehe - das sah aus wie ein
    abgebrochener Anschlag, weder das eine noch das andere. Jetzt liegt
    der Oberarm an den Rippen, der Ellbogen ist rechtwinklig, die Waffe
    liegt vor dem Bauch und zeigt schraeg nach vorne unten.

    Dass sie dabei ein Stueck verkantet ist, ist Absicht und kein Rest:
    eine Waffe, die man nicht im Anschlag hat, haelt niemand senkrecht.

    Die Winkel sind gesucht, nicht geraten - auf zwei Dinge zugleich:
    wo der Griff liegt und wohin der Lauf zeigt. Nur die Lage zu treffen
    genuegt nicht, die Waffe kann am richtigen Platz liegen und trotzdem
    zur Seite zeigen. Der Griff sitzt jetzt 2 mm neben der gesuchten
    Stelle, der Lauf 0,1 Grad neben der gesuchten Richtung.
    """
    def h(atem, schulter):
        return mit(grund(),
                   Spine=[(X, 2), (Z, -3)],
                   Chest=[(X, atem), (Z, -5 - schulter)],
                   Head=[(Z, 3)],
                   **_waffenarm(vor=13.3 + atem * 0.7, ellbogen=92.3,
                                aussen=1.7, quer=24.3, hand=-36.9,
                                kippen=30.0, neigen=1.9),
                   **_stuetzarm(vor=4 + atem * 0.5, ellbogen=26, quer=0))

    # Acht Stellungen statt vier. Das Atmen ist langsam, und je langsamer
    # eine Bewegung ist, desto eher sieht man die Ecken zwischen den
    # Stellungen.
    return [
        (1, h(0.0, 0.0)),
        (8, h(0.9, 0.5)),
        (16, h(1.6, 0.8)),
        (24, h(1.0, 0.5)),
        (32, h(0.2, 0.0)),
        (40, h(-0.6, -0.3)),
        (48, h(-1.2, -0.6)),
        (56, h(-0.7, -0.3)),
    ]


def waffe_zielen():
    """Im Anschlag: beide Arme nach vorne, die Waffe auf der Mittellinie.

    Vorher stand die Waffe vierzig Zentimeter neben der Mitte - dort, wo
    die rechte Schulter sitzt -, und die linke Hand griff quer vor dem
    Koerper hinterher. Das sah aus wie ein ausgestreckter Arm mit einem
    Anhaengsel. Jetzt kommt der rechte Arm zur Mitte und der linke von
    der anderen Seite; die Ellbogen stehen gleich weit ab, die Waffe
    liegt vor der Koerpermitte. Das ist die Haltung, die jeder kennt.

    Die acht Winkel sind gesucht, nicht geraten: gesucht wurde die
    Stellung, in der die Faust auf der Mittellinie in Schulterhoehe
    liegt, und danach die, in der die Stuetzhand sie erreicht. Von Hand
    war das aussichtslos - jeder Winkel verschiebt die anderen. Die
    Faust liegt jetzt 1,4 cm neben der Mitte, die Stuetzhand 4 mm von
    ihrem Platz.

    Schulterhoehe und nicht Augenhoehe: eine Waffe vor dem Gesicht
    verdeckt in der Verfolgerkamera genau das, worauf man zielt.
    """
    def h(atem, schwanken):
        return mit(grund(),
                   Spine=[(X, 5), (Z, -3)],
                   Chest=[(X, atem), (Z, -6)],
                   Neck=[(Z, 2)],
                   Head=[(Z, 1), (X, 3)],
                   **_waffenarm(vor=73.9 + schwanken, ellbogen=45.7,
                                aussen=20.2, quer=26.2, hand=-30.5,
                                kippen=40.0, neigen=10.1),
                   **_stuetzarm(vor=54.1 + schwanken, ellbogen=72.8,
                                quer=19.3, aussen=1.3))

    # Mehr Zwischenstellungen als noetig waeren, damit nichts ruckt: das
    # Atmen ist langsam, und auf einer langsamen Bewegung faellt jede
    # Ecke auf.
    return [
        (1, h(0.0, 0.0)),
        (9, h(0.5, 0.7)),
        (18, h(0.8, 1.0)),
        (27, h(0.4, 0.5)),
        (36, h(-0.2, -0.3)),
        (45, h(-0.6, -0.9)),
        (54, h(-0.3, -0.4)),
    ]


def waffe_schiessen():
    """Ein Schuss aus dem Anschlag.

    Kurz: knapp vier Zehntel. Ein Rueckstoss, den man ansehen kann, ist
    schon zu lang - geschossen wird schneller, als man zusieht.

    Der Ablauf ist der echte und nicht umgekehrt: zuerst geht die
    Muendung hoch und die Waffe kommt zum Koerper (die Arme federn, sie
    halten nicht dagegen), dann faellt sie in zwei Stufen zurueck. Das
    Zurueckfallen dauert laenger als das Hochgehen - deshalb liegen die
    spaeteren Stellungen weiter auseinander.

    Der Kopf geht ein Stueck mit. Ein Kopf, der beim Schuss voellig
    still steht, sieht aus wie angeschraubt.
    """
    def h(hoch, druck):
        return mit(grund(),
                   Spine=[(X, 5 - hoch * 0.22), (Z, -3)],
                   Chest=[(X, -hoch * 0.45), (Z, -6)],
                   Neck=[(Z, 2)],
                   Head=[(Z, 1), (X, 3 - hoch * 0.18)],
                   **_waffenarm(vor=73.9 - druck, ellbogen=45.7 + druck * 0.9,
                                aussen=20.2, quer=26.2, hand=-30.5,
                                kippen=40.0, neigen=10.1 + hoch),
                   **_stuetzarm(vor=54.1 - druck, ellbogen=72.8 + druck * 0.9,
                                quer=19.3, aussen=1.3))

    return [
        (1, h(0.0, 0.0)),
        (2, h(13.0, 3.6)),
        (4, h(7.5, 2.1)),
        (6, h(2.8, 0.8)),
        (9, h(0.0, 0.0)),
    ]


def waffe_schiessen_hueft():
    """Ein Schuss aus der lockeren Haltung, ohne zu zielen.

    Dieselbe Bewegung, aber staerker: wer die Waffe nicht mit beiden
    Haenden vor der Mitte hat, bekommt mehr Rueckstoss ab und braucht
    laenger, bis die Waffe wieder liegt.
    """
    def h(hoch, druck):
        return mit(grund(),
                   Spine=[(X, 2 - hoch * 0.18), (Z, -3)],
                   Chest=[(X, -hoch * 0.40), (Z, -5)],
                   Head=[(Z, 3), (X, -hoch * 0.15)],
                   **_waffenarm(vor=13.3 - druck, ellbogen=92.3 + druck * 0.9,
                                aussen=1.7, quer=24.3, hand=-36.9,
                                kippen=30.0, neigen=1.9 + hoch),
                   **_stuetzarm(vor=4, ellbogen=26, quer=0))

    return [
        (1, h(0.0, 0.0)),
        (2, h(18.0, 4.5)),
        (5, h(10.0, 2.6)),
        (8, h(3.5, 0.9)),
        (12, h(0.0, 0.0)),
    ]


def waffe_nachladen():
    """Magazin wechseln. Laeuft einmal durch, kein Zyklus.

    Der Ablauf ist der echte: Waffe an den Koerper heranziehen und nach
    innen kippen, damit der Schacht nach oben zeigt; die linke Hand loest
    das Magazin und geht zum Guertel; neues Magazin holen; hochfuehren und
    einschieben; Verschluss loesen; zurueck in die Haltung.

    Die Stellungen, in denen die linke Hand am Schacht ist, sind
    ausgerechnet - dort steht sie auf drei Millimeter genau. Die
    Zwischenstellungen sind frei gewaehlt; da muss nichts treffen.

    Das Magazin selbst bleibt in der Waffe. Es als eigenes Teil fallen zu
    lassen braucht zwei Magazinobjekte, die in Unity zur richtigen Zeit
    umgeschaltet werden - ein eigener Schritt, der hier bewusst noch
    nicht drin steht.
    """
    def h(vor, ellbogen, kippen, l_vor, l_ellbogen, l_quer, l_aussen=-12.0,
          kopf=0.0):
        return mit(grund(),
                   Spine=[(X, 3), (Z, -4)],
                   Chest=[(X, 2), (Z, -8)],
                   Head=[(Z, 5), (X, kopf)],
                   RightUpperArm=[(Y, -72 - vor * 0.18), (Z, 8), (X, -vor)],
                   RightLowerArm=[(Z, ellbogen)],
                   RightHand=[(Z, 6), (Y, -kippen)],
                   **_stuetzarm(vor=l_vor, ellbogen=l_ellbogen, quer=l_quer,
                                aussen=l_aussen))

    am_schacht = dict(l_vor=46, l_ellbogen=79, l_quer=35, l_aussen=-12)

    return [
        # Ausgangslage, wie beim Halten
        (1,  h(28, 56, 0, 4, 26, 0, -10)),
        # Waffe heranziehen und nach innen kippen, Kopf geht mit
        (7,  h(46, 84, 42, 24, 56, 18, -12, kopf=8)),
        # Linke Hand am Schacht, Magazin loesen
        (13, h(50, 88, 48, kopf=11, **am_schacht)),
        # Linke Hand zum Guertel, neues Magazin holen
        (22, h(48, 86, 46, 6, 62, 26, -12, kopf=9)),
        (28, h(48, 86, 46, 2, 56, 24, -12, kopf=9)),
        # Hochfuehren
        (36, h(50, 88, 48, 40, 74, 33, -12, kopf=11)),
        # Einschieben - kurz und hart, deshalb eng beieinander
        (40, h(50, 88, 48, kopf=11, **am_schacht)),
        (44, h(50, 88, 48, 42, 76, 34, -12, kopf=10)),
        # Verschluss loesen, linke Hand ueber den Schlitten nach hinten
        (50, h(44, 80, 30, 52, 86, 28, -14, kopf=7)),
        (55, h(42, 76, 22, 38, 72, 20, -12, kopf=5)),
        # Zurueck in die Haltung
        (66, h(28, 56, 0, 4, 26, 0, -10)),
    ]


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


# Name, Bauer, laeuft im Kreis, durchgehender Bogen
#
# Bogen nur bei den Laufzyklen: dort ist jede Haltung eine
# Durchgangsstellung. Beim Sprung und beim Atmen im Stand sind die
# Haltungen echte Umkehrpunkte, da soll die Kurve waagerecht auslaufen.
ANIMATIONEN = [
    ("A_TPose", tpose, False, False),
    ("Stehen", stehen, True, False),
    ("Gehen", gehen, True, True),
    ("Sprinten", sprinten, True, True),
    ("Springen", springen, False, False),
    ("Ducken", ducken, True, False),
    ("DuckenGehen", ducken_gehen, True, True),
    # bogen=True: durchgehende Boegen statt an jedem Schluessel flach
    # auslaufender Kurven. Beim Atmen faellt das sofort auf, weil die
    # Bewegung langsam ist.
    ("WaffeHalten", waffe_halten, True, True),
    ("WaffeZielen", waffe_zielen, True, True),
    ("WaffeNachladen", waffe_nachladen, False, False),
    ("WaffeSchiessen", waffe_schiessen, False, True),
    ("WaffeSchiessenHueft", waffe_schiessen_hueft, False, True),
]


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
    for name, bauer, zyklus, bogen in ANIMATIONEN:
        akt = aktion(arm_obj, name, bauer(), zyklus, bogen)
        laenge = akt.frame_range[1] - akt.frame_range[0]
        gebaut.append((name, akt, laenge / FPS))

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
    print(f"  Datei    {pfad}")
    print("=" * 62)

    fehlt = [n for n, _, _, _ in ANIMATIONEN
             if n not in {a.name for a in bpy.data.actions}]
    if fehlt:
        print("  FEHLER: nicht gebaut:", ", ".join(fehlt))
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
