"""Frisuren und Baerte als eigene Objekte, zum Umschalten im Spiel.

Jede Variante ist ein eigenes Gitter, das am Kopfknochen haengt. In Unity
sind das Kindobjekte der Figur; ein Skript schaltet sie an und aus. Das ist
der billigste Weg zu "schnell wechseln koennen": kein zweites Modell, kein
Neuladen, nur ein Haken.

Die Formen kommen aus den Referenzbildern im Ordner IDEEN FUER
CHARAKTERDESIGN: Curly Taper Fade und Locs sind das, was man in Rio auf
der Strasse sieht.
"""
import math

import bpy
from mathutils import Vector

import figur_bauen as B
import figur_masse as M

HAAR_SCHWARZ = (0.055, 0.045, 0.040)
HAAR_BRAUN = (0.16, 0.10, 0.07)

# Wie weit das Haar ueber der Kopfhaut sitzt. Zu wenig und die Flaechen
# flackern gegeneinander, zu viel und es schwebt wie ein Helm.
LUFT = 1.055


# Die Hoehen im Gesicht, von der Kinnspitze bis zum Scheitel. Ein Kopf von
# 24 cm teilt sich ungefaehr so auf - das ist der Grund, warum die erste
# Fassung falsch aussah: der Haaransatz lag dort auf 1,672 m und damit
# genau auf Augenhoehe.
MUND       = M.KINN + 0.045    # 1,605
NASENBASIS = M.KINN + 0.072    # 1,632
AUGEN      = M.AUGEN           # 1,680
BRAUEN     = M.KINN + 0.132    # 1,692
HAARANSATZ = M.KINN + 0.170    # 1,730

# Der Ansatz liegt vorne hoch und hinten tief: die Stirn ist frei, im
# Nacken waechst das Haar bis weit herunter.
NEIGUNG = 0.042


def _kopfring(hoehe, breite, tiefe, y, seiten=8, kante=2.6, luft=LUFT,
              neigung=0.0):
    """Ein Ring um den Schaedel, auf Wunsch nach hinten abfallend.

    neigung hebt die vorderen Punkte und senkt die hinteren. Ohne das
    laesst sich kein Haaransatz bauen, der ueber der Stirn hoeher liegt
    als im Nacken - und genau daran erkennt man eine Frisur.
    """
    punkte = B.ring(Vector((0, y, hoehe)), breite * luft, tiefe * luft,
                    seiten, kante)
    if not neigung:
        return punkte

    halb = max(1e-6, tiefe * luft * 0.5)
    gekippt = []
    for pkt in punkte:
        t = max(-1.0, min(1.0, (pkt.y - y) / halb))   # -1 vorne, +1 hinten
        gekippt.append(Vector((pkt.x, pkt.y, pkt.z - neigung * t)))
    return gekippt


def _schale(name, ringe, von, bis, mat, seiten=8):
    """Baut nur ein Stueck des Mantels, von Ringpunkt 'von' bis 'bis'.

    Gebraucht fuer den Bart: ein geschlossener Ring um den Kiefer wuerde
    auch hinter dem Kopf liegen und dort abstehen. Index 0 zeigt nach +X,
    gezaehlt wird gegen den Uhrzeigersinn; die Figur schaut nach -Y, vorne
    liegt also bei Index 6 von 8.
    """
    verts, faces = [], []
    n = len(ringe[0])
    spalten = [(von + i) % n for i in range((bis - von) % n + 1)]

    for r in ringe:
        for i in spalten:
            verts.append(r[i])

    breite = len(spalten)
    for k in range(len(ringe) - 1):
        a, b = k * breite, (k + 1) * breite
        for i in range(breite - 1):
            faces.append([a + i, a + i + 1, b + i + 1, b + i])

    return B.gitter(name, verts, faces, mat)


# ======================================================================
# Frisuren
# ======================================================================

def haar_wuschel(mat):
    """Dichtes, welliges Haar: volle Kappe, tief im Nacken, Stirn frei.

    Das ist die Frisur, mit der die Figur anfaengt. Vom Taper Fade
    unterscheidet sie sich an den Seiten: dort ist nichts ausrasiert,
    das Haar sitzt bis unter die Schlaefen und faellt hinten bis in den
    Nacken.

    Der erste Versuch war eine Kappe, die nur auf dem Scheitel sass -
    im Spiel sah man eine breite nackte Stirn und einen nackten
    Hinterkopf. Der Grund: der unterste Ring lag auf 1,696 m, also nur
    zehn Zentimeter unter dem Scheitel. Jetzt liegt er auf 1,675 m und
    ist staerker geneigt. Dadurch steht er vorne auf 1,740 (Stirn frei)
    und hinten auf 1,610 (Nacken bedeckt) - dieselbe Kante, 13 cm
    Unterschied.

    Die Ringhoehen muessen dabei der Reihe nach steigen, auch an der
    vorderen Spitze. Steht der unterste Ring vorne hoeher als der
    naechste, stuelpt sich die Kappe um und ueber der Stirn steht ein
    Kasten vor - genau das ist beim Bauen schon einmal passiert.
    Vorne: 1,740 unter 1,760 unter 1,782 unter 1,812. Es passt.
    """
    k, t = M.KOPF_BREITE, M.KOPF_TIEFE
    ringe = [
        _kopfring(HAARANSATZ - 0.055, k * 1.015, t * 1.015, -0.002,
                  luft=1.085, neigung=0.065),
        _kopfring(M.SCHEITEL - 0.040, k * 0.96, t * 0.95, 0.012, luft=1.130),
        _kopfring(M.SCHEITEL - 0.018, k * 0.82, t * 0.80, 0.016, luft=1.140),
        _kopfring(M.SCHEITEL + 0.012, k * 0.50, t * 0.48, 0.018, luft=1.105),
    ]
    return [B.rohr("Haar_Wuschel", ringe, mat, deckel_unten=False)]


def haar_kurz(mat):
    """Sehr kurz geschnitten. Liegt eng am Schaedel an."""
    k, t = M.KOPF_BREITE, M.KOPF_TIEFE
    ringe = [
        _kopfring(HAARANSATZ, k * 0.985, t * 0.985, 0.010, luft=1.028,
                  neigung=NEIGUNG),
        _kopfring(M.SCHEITEL - 0.046, k * 0.93, t * 0.92, 0.014, luft=1.032),
        _kopfring(M.SCHEITEL - 0.018, k * 0.78, t * 0.76, 0.016, luft=1.036),
        _kopfring(M.SCHEITEL + 0.004, k * 0.45, t * 0.43, 0.018, luft=1.036),
    ]
    return [B.rohr("Haar_Kurz", ringe, mat, deckel_unten=False)]


def haar_fade(mat):
    """Curly Taper Fade: oben voll und kraus, an den Seiten ausrasiert.

    Der Fade ist der Punkt: unten liegt das Haar eng an, nach oben wird es
    deutlich dicker. Deshalb waechst die Luft von Ring zu Ring.
    """
    k, t = M.KOPF_BREITE, M.KOPF_TIEFE
    ringe = [
        # Unten ausrasiert: liegt fast auf der Haut
        _kopfring(HAARANSATZ - 0.030, k * 0.99, t * 0.99, 0.008, luft=1.014,
                  neigung=NEIGUNG),
        _kopfring(HAARANSATZ + 0.006, k * 0.97, t * 0.96, 0.012, luft=1.060,
                  neigung=NEIGUNG * 0.6),
        # Nach oben wird es voll - das ist der Fade
        _kopfring(M.SCHEITEL - 0.040, k * 0.90, t * 0.89, 0.014, luft=1.120),
        _kopfring(M.SCHEITEL - 0.012, k * 0.74, t * 0.72, 0.016, luft=1.135),
        _kopfring(M.SCHEITEL + 0.022, k * 0.42, t * 0.40, 0.016, luft=1.115),
    ]
    teile = [B.rohr("Haar_Fade", ringe, mat, deckel_unten=False)]

    # Keine aufgesetzten Locken.
    #
    # Als einzelne Quader ueber der Kappe sahen sie aus wie Kisten auf dem
    # Kopf - bei flacher Schattierung hat jede Kante ihre eigene Helligkeit,
    # und ein aufgesetzter Wuerfel liest sich als Fremdkoerper. Das Volumen
    # kommt stattdessen aus der Kappe selbst, die nach oben dicker wird.
    return teile


def haar_locs(mat):
    """Dreadlocks: enge Kappe, dazu haengende Straehnen bis auf die Schulter."""
    k, t = M.KOPF_BREITE, M.KOPF_TIEFE
    ringe = [
        _kopfring(HAARANSATZ, k * 0.985, t * 0.985, 0.010, luft=1.040,
                  neigung=NEIGUNG),
        _kopfring(M.SCHEITEL - 0.044, k * 0.92, t * 0.91, 0.014, luft=1.070),
        _kopfring(M.SCHEITEL - 0.014, k * 0.77, t * 0.75, 0.016, luft=1.080),
        _kopfring(M.SCHEITEL + 0.010, k * 0.45, t * 0.43, 0.018, luft=1.072),
    ]
    teile = [B.rohr("Haar_Locs", ringe, mat, deckel_unten=False)]

    # Die Straehnen haengen am Hinterkopf und an den Seiten, nicht vorne
    ansatz = HAARANSATZ - 0.030
    for i in range(9):
        w = math.radians(-58 + i * 14.5)          # von links hinten nach rechts
        rx = math.sin(w) * k * 0.56
        ry = math.cos(w) * t * 0.56 + 0.012
        laenge = 0.16 + 0.055 * math.cos(w * 0.9)
        unten = ansatz - laenge
        strang = [
            B.ring(Vector((rx, ry, ansatz)), 0.030, 0.030, 5, 2.4),
            B.ring(Vector((rx * 1.08, ry * 1.10, ansatz - laenge * 0.45)),
                   0.027, 0.027, 5, 2.4),
            B.ring(Vector((rx * 1.12, ry * 1.16, unten)), 0.021, 0.021, 5, 2.4),
        ]
        teile.append(B.rohr(f"Loc_{i}", strang, mat))
    return teile


# ======================================================================
# Baerte
# ======================================================================

def bart_stoppel(mat):
    """Drei-Tage-Bart: duenne Schale entlang Kiefer und Kinn."""
    k, t = M.KOPF_BREITE, M.KOPF_TIEFE
    # Oben endet er unter der Nase, nicht darueber - sonst wird aus dem
    # Bart eine schwarze Maske ueber dem halben Gesicht.
    ringe = [
        _kopfring(M.KINN + 0.004, k * 0.90, t * 0.84, 0.004, luft=1.018),
        _kopfring(M.KINN + 0.034, k * 0.94, t * 0.93, -0.010, luft=1.018),
        _kopfring(NASENBASIS - 0.006, k * 0.97, t * 0.98, -0.008, luft=1.016),
    ]
    return [_schale("Bart_Stoppel", ringe, 5, 7, mat)]


def bart_voll(mat):
    """Voller kurzer Bart, mit Schnurrbart."""
    k, t = M.KOPF_BREITE, M.KOPF_TIEFE
    ringe = [
        _kopfring(M.KINN - 0.022, k * 0.74, t * 0.66, 0.006, luft=1.060),
        _kopfring(M.KINN + 0.008, k * 0.90, t * 0.85, 0.004, luft=1.080),
        _kopfring(M.KINN + 0.040, k * 0.94, t * 0.94, -0.012, luft=1.072),
        _kopfring(NASENBASIS - 0.002, k * 0.97, t * 0.98, -0.008, luft=1.040),
    ]
    teile = [_schale("Bart_Voll", ringe, 5, 7, mat)]
    teile.append(B.quader("Schnurrbart",
                          Vector((0, -t * 0.48, MUND + 0.016)),
                          (0.070, 0.028, 0.020), mat))
    return teile


# ======================================================================
# Einhaengen
# ======================================================================

VARIANTEN = [
    # Die erste Frisur ist die, mit der die Figur im Spiel anfaengt.
    ("Haar_Wuschel", haar_wuschel),
    ("Haar_Kurz", haar_kurz),
    ("Haar_Fade", haar_fade),
    ("Haar_Locs", haar_locs),
    ("Bart_Keiner", None),
    ("Bart_Stoppel", bart_stoppel),
    ("Bart_Voll", bart_voll),
]


def bauen(arm_obj):
    """Baut alle Varianten und haengt sie an den Kopfknochen.

    Jede Variante wird zu einem Objekt zusammengefasst. Am Knochen zu
    haengen statt mitgehaeutet zu werden ist Absicht: ein Haarschopf
    verformt sich nicht, er folgt nur dem Kopf. Das spart in Unity einen
    SkinnedMeshRenderer je Variante.
    """
    mat = B.material("slot_haar", HAAR_BRAUN)
    gebaut = []

    for name, bauer in VARIANTEN:
        if bauer is None:
            continue
        teile = bauer(mat)

        bpy.ops.object.select_all(action="DESELECT")
        for t in teile:
            t.select_set(True)
        bpy.context.view_layer.objects.active = teile[0]
        if len(teile) > 1:
            bpy.ops.object.join()

        obj = bpy.context.view_layer.objects.active
        obj.name = name
        obj.data.name = name

        obj.parent = arm_obj
        obj.parent_type = "BONE"
        obj.parent_bone = "Head"
        # Blender setzt den Ursprung beim Knochenende; die Verschiebung
        # rueckgaengig machen, sonst sitzt das Haar ueber dem Scheitel.
        obj.matrix_parent_inverse = (
            arm_obj.matrix_world
            @ arm_obj.pose.bones["Head"].matrix
            @ _kopfversatz(arm_obj)
        ).inverted()

        gebaut.append(obj)

    return gebaut


def _kopfversatz(arm_obj):
    """Blender haengt an das Knochenende; wir wollen den Knochenanfang."""
    from mathutils import Matrix
    laenge = arm_obj.data.bones["Head"].length
    return Matrix.Translation((0, laenge, 0))
