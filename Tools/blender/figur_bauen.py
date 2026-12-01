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


def rohr_bunt(name, ringe, materialien, deckel_unten=True, deckel_oben=True,
              streifen=None, streifen_spalten=(), streifen_auf=None):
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

    streifen faerbt einzelne Spalten um und laeuft damit laengs statt quer
    - fuer den hellen Streifen aussen am Bein der Badeshorts. Er laeuft
    nur ueber die Baender aus streifen_auf, sonst zoege er sich ueber
    das nackte Bein weiter hinunter. streifen_spalten sagt, welche
    Spalten er trifft; Spalte i ist die Flaeche zwischen Ringpunkt i
    und i+1.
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

    if streifen is not None and streifen not in schaechte:
        schaechte.append(streifen)

    for k in range(len(ringe) - 1):
        a = k * n
        b = (k + 1) * n
        schacht = schaechte.index(materialien[k])
        for i in range(n):
            j = (i + 1) % n
            faces.append([a + i, a + j, b + j, b + i])
            if (streifen is not None and i in streifen_spalten
                    and materialien[k] is streifen_auf):
                je_flaeche.append(schaechte.index(streifen))
            else:
                je_flaeche.append(schacht)

    if deckel_unten:
        faces.append(list(range(n - 1, -1, -1)))
        je_flaeche.append(schaechte.index(materialien[0]))
    if deckel_oben:
        a = (len(ringe) - 1) * n
        faces.append([a + i for i in range(n)])
        je_flaeche.append(schaechte.index(materialien[-1]))

    return gitter(name, verts, faces, schaechte, je_flaeche)


def schale(name, ringe, von, bis, dicke, mat):
    """Ein offener Mantel mit Wandstaerke - ein Kleidungsstueck, kein Rohr.

    Gebraucht fuer das offene Hemd. Eine Roehre ginge vorne zu, und eine
    einzelne Flaeche ohne Staerke waere von innen gar nicht da: Unity
    verwirft rueckwaertige Flaechen, und man saehe durch den Ruecken des
    Hemds hindurch. Deshalb bekommt der Mantel eine Innenseite und
    geschlossene Kanten - ein duenner, aber vollstaendiger Koerper.

    von und bis sind Ringpunkte; gezaehlt wird vorwaerts, mit Umlauf.
    Alles dazwischen wird bespannt, der Rest bleibt offen.
    """
    n = len(ringe[0])
    spalten = [(von + i) % n for i in range((bis - von) % n + 1)]
    b = len(spalten)

    aussen, innen = [], []
    for r in ringe:
        mitte = Vector((0, 0, 0))
        for pkt in r:
            mitte += pkt
        mitte /= n
        for i in spalten:
            p = r[i]
            nach_innen = (mitte - p)
            nach_innen.z = 0.0
            if nach_innen.length > 1e-9:
                nach_innen.normalize()
            aussen.append(p)
            innen.append(p + nach_innen * dicke)

    verts = aussen + innen
    versatz = len(aussen)

    def a(k, i): return k * b + i
    def e(k, i): return versatz + k * b + i

    faces = []
    for k in range(len(ringe) - 1):
        for i in range(b - 1):
            faces.append([a(k, i), a(k, i + 1), a(k + 1, i + 1), a(k + 1, i)])
            faces.append([e(k, i), e(k + 1, i), e(k + 1, i + 1), e(k, i + 1)])
        # Die beiden senkrechten Kanten, also die offenen Raender vorne
        faces.append([a(k, 0), a(k + 1, 0), e(k + 1, 0), e(k, 0)])
        faces.append([a(k, b - 1), e(k, b - 1), e(k + 1, b - 1), a(k + 1, b - 1)])

    o = len(ringe) - 1
    for i in range(b - 1):
        faces.append([a(0, i), e(0, i), e(0, i + 1), a(0, i + 1)])        # Saum
        faces.append([a(o, i), a(o, i + 1), e(o, i + 1), e(o, i)])        # Schulter

    obj = gitter(name, verts, faces, mat)

    # Die Wicklung von Hand richtig hinzuschreiben ist muehsam und faellt
    # erst in Unity auf, wenn eine Flaeche fehlt. Der Koerper ist
    # geschlossen, also kann Blender die Normalen selbst ausrichten.
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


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

HAUT     = (0.62, 0.42, 0.28)     # mittlerer Braunton, Latino
HEMD     = (0.40, 0.12, 0.13)     # dunkelrotes Hawaiihemd, offen getragen
SHORTS   = (0.27, 0.31, 0.37)     # graublaue Badeshorts
STREIFEN = (0.78, 0.76, 0.72)     # heller Streifen aussen am Shortsbein
SANDALE  = (0.13, 0.11, 0.10)     # Flip-Flops
HAAR     = (0.09, 0.07, 0.06)

# Das Hemd bleibt einfarbig.
#
# Auf der Vorlage traegt es ein Hibiskusmuster. Gemalt bekommt man das in
# diesem Stil nicht: bei acht bis zehn Seitenflaechen je Ring ist eine
# Bluete groesser als die Flaeche, auf der sie liegen soll, und als
# Materialwechsel je Flaeche wird daraus ein Schachbrett. Muster gehoeren
# auf eine Textur, nicht ins Gitter. Die Farbe traegt die Figur auch so.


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

    # Unterer Teil steckt in den Badeshorts. Der unterste Ring ist breit
    # genug, dass die Oberschenkel darin verschwinden statt darunter
    # hervorzustehen. Oben steht der Bund als Kante ab - eine Badehose
    # liegt nicht an, sie sitzt auf.
    unten = [
        r(M.SCHRITT + 0.015, M.HUEFT_BREITE * 1.08, M.HUEFT_TIEFE * 1.02, 0.010),
        r(M.HUEFTE - 0.045, M.HUEFT_BREITE * 1.06, M.HUEFT_TIEFE * 1.12, 0.014),
        r(M.HUEFTE, M.HUEFT_BREITE * 1.02, M.HUEFT_TIEFE * 1.14, 0.016),
        r(M.SHORTS_OBEN, M.HUEFT_BREITE * 0.97, M.HUEFT_TIEFE * 1.04, 0.006),
    ]
    teile.append(rohr("Becken", unten, material("slot_shorts", SHORTS)))

    # Oberer Teil: nackte Haut. Das Hemd haengt offen darueber und wird
    # getrennt gebaut, siehe hemd().
    oben = [
        r(M.SHORTS_OBEN, M.HUEFT_BREITE * 0.97, M.HUEFT_TIEFE * 1.04, 0.006),
        r(M.TAILLE, M.TAILLE_BREITE, M.TAILLE_TIEFE * 1.10, 0.004),
        r(M.BRUST - 0.055, M.BRUST_BREITE * 0.98, M.BRUST_TIEFE * 1.16, -0.008),
        r(M.BRUST, M.BRUST_BREITE, M.BRUST_TIEFE * 1.18, -0.012),
        # Schulterjoch: hier reicht der Rumpf bis zum Arm hinaus
        r(M.SCHULTER - 0.045, M.SCHULTER_AUSSEN * 0.93, M.BRUST_TIEFE * 1.10, -0.004),
        r(M.SCHULTER, M.SCHULTER_AUSSEN, M.BRUST_TIEFE * 1.00, 0.002, 3.4),
        r(M.SCHULTER + 0.022, M.SCHULTER_AUSSEN * 0.86, M.BRUST_TIEFE * 0.86, 0.006),
        r(M.SCHULTER_OBEN, M.SCHULTER_AUSSEN * 0.52, M.BRUST_TIEFE * 0.74, 0.010),
    ]
    teile.append(rohr("Oberkoerper", oben, material("slot_haut", HAUT)))
    return teile


def hemd():
    """Das offene Hawaiihemd: ein Mantel um den Oberkoerper, vorne offen.

    Es ist ein eigenes Stueck und nicht - wie das alte T-Shirt - ein
    Materialband auf dem Rumpf. Ein Band kann nicht offen stehen, und
    genau das macht dieses Hemd aus: die Brust bleibt frei, die beiden
    Haelften haengen daneben.

    Vorne ist -Y. Bei zehn Ringpunkten liegt die Mitte vorne zwischen
    Punkt 7 und 8; ausgespart werden die beiden Flaechen davor und danach,
    also gut siebzig Grad offene Front.
    """
    s = M.SEITEN_RUMPF
    luft = 0.022          # wie weit der Stoff vom Koerper absteht

    def r(h, b, t, y=0.0, kante=3.1):
        return ring(Vector((0, y, h)), b + luft * 2, t + luft * 2, s, kante)

    ringe = [
        r(M.HEMD_UNTEN, M.HUEFT_BREITE * 1.00, M.HUEFT_TIEFE * 1.08, 0.006),
        r(M.TAILLE, M.TAILLE_BREITE * 1.06, M.TAILLE_TIEFE * 1.16, 0.004),
        r(M.BRUST, M.BRUST_BREITE * 1.02, M.BRUST_TIEFE * 1.20, -0.010),
        r(M.SCHULTER - 0.045, M.SCHULTER_AUSSEN * 0.95, M.BRUST_TIEFE * 1.12, -0.004),
        r(M.HEMD_OBEN, M.SCHULTER_AUSSEN, M.BRUST_TIEFE * 1.02, 0.002, 3.4),
        # Kragen: steht ab und faellt nach hinten - ein Resorthemd hat
        # keinen Steg, es liegt flach auf der Schulter.
        r(M.SCHULTER_OBEN - 0.004, M.SCHULTER_AUSSEN * 0.60,
          M.BRUST_TIEFE * 0.88, 0.014, 3.0),
    ]
    return [schale("Hemd", ringe, 8, 6, 0.012,
                   material("slot_hemd", HEMD))]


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
    hemd_mat = material("slot_hemd", HEMD)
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
    # Die Hand ist flach, nicht rund.
    #
    # Vorher bekam sie fuer Breite und Tiefe denselben Wert, also einen
    # quadratischen Querschnitt von knapp sieben Zentimetern Kante - ein
    # Stummel, der aus keiner Richtung als Hand zu lesen war und im Spiel
    # hohl wirkte. Eine Hand ist zehn Zentimeter breit und keine vier dick;
    # erst mit diesem Verhaeltnis sieht man Handruecken und Kante.
    #
    # ring_quer legt "tiefe" auf die Y-Achse und "breite" auf die Z-Achse.
    # Im T-Pose heisst das: tiefe ist die Handbreite, breite die Dicke.
    def hand_ring(x, breit, dick, kante=2.9):
        return ring_quer(Vector((x, -0.004, z)), achse, dick, breit, s, kante)

    ringe = [
        # Der Aermel ist weiter als der Arm darunter: Hemdstoff haengt,
        # er sitzt nicht an. Am Saum springt er sichtbar zurueck, und
        # erst diese Kante laesst ihn als Kleidung lesen.
        r(x0 - seite * 0.075, M.OBERARM_DICKE * 1.16, dz=-0.022),
        r(x0, M.OBERARM_DICKE * 1.28, dz=-0.018),
        r(x0 + seite * 0.060, M.OBERARM_DICKE * 1.24, dz=-0.008),
        r(x_aermel, M.OBERARM_DICKE * 1.18),          # Aermelsaum
        r(x_aermel - seite * 0.006, M.OBERARM_DICKE * 0.98),
        r(x_ellbogen - seite * 0.035, M.OBERARM_DICKE * 0.96),
        r(x_ellbogen, M.UNTERARM_DICKE * 1.10),       # Ellbogen
        r(x_ellbogen + seite * 0.035, M.UNTERARM_DICKE * 1.04),
        r(x_ellbogen + seite * M.UNTERARM_LAENGE * 0.55, M.UNTERARM_DICKE),
        r(x_handgelenk, M.HANDGELENK_DICKE),          # Handgelenk
        hand_ring(x_handgelenk + seite * 0.030, M.HAND_BREITE * 0.86, 0.046),
        hand_ring(x_handgelenk + seite * 0.105, M.HAND_BREITE * 1.00, 0.048),
        hand_ring(x_handgelenk + seite * 0.150, M.HAND_BREITE * 0.94, 0.042),
        hand_ring(x_hand, M.HAND_BREITE * 0.66, 0.028),
    ]
    # Vier Baender Hemd, der Rest Haut
    baender = [hemd_mat] * 4 + [haut] * (len(ringe) - 5)

    teile = [rohr_bunt(f"Arm_{seite}", ringe, baender)]

    # Der Daumen darf ein eigenes Stueck sein: er bewegt sich nicht gegen
    # die Hand, und an einem Keil sieht man keine Naht. Er sitzt vorne an
    # der Handkante, nicht unten - die Handflaeche zeigt im Stand zum
    # Oberschenkel.
    daumen = Vector((x_handgelenk + seite * 0.072,
                     -M.HAND_BREITE * 0.46, z - 0.002))
    teile.append(quader(f"Daumen_{seite}", daumen,
                        (0.062, 0.044, 0.040), haut))
    return teile


def bein(seite):
    """Ein Bein als durchgehendes Gitter: Schritt bis Zehe."""
    s = M.SEITEN_BEIN
    x = seite * M.HUEFT_BREITE * 0.26
    shorts = material("slot_shorts", SHORTS)
    streifen_mat = material("slot_streifen", STREIFEN)
    haut = material("slot_haut", HAUT)
    sandale = material("slot_sandale", SANDALE)

    def r(h, d, kante=2.2):
        return ring(Vector((x, 0, h)), d, d, s, kante)

    # Badeshorts fallen gerade und weit und enden knapp ueber dem Knie.
    # Unter dem Saum springt das Bein stark zurueck; an dieser Kante
    # liest man ueberhaupt erst, dass da eine Hose ist und nicht nur
    # eine andere Farbe auf dem Bein.
    ringe = [
        r(M.SCHRITT + 0.03, M.OBERSCHENKEL_DICKE * 1.10),
        r(0.700, M.OBERSCHENKEL_DICKE * 1.06),
        r(M.SHORTS_UNTEN, M.OBERSCHENKEL_DICKE * 1.02),      # Saum der Shorts
        r(M.SHORTS_UNTEN - 0.008, M.OBERSCHENKEL_DICKE * 0.74),
        r(M.KNIE + 0.040, M.KNIE_DICKE * 1.08),
        r(M.KNIE, M.KNIE_DICKE),                             # Knie
        r(M.KNIE - 0.045, M.WADE_DICKE * 0.98),
        r(M.KNIE - 0.11, M.WADE_DICKE),                      # Wade
        r(0.200, M.KNOECHEL_DICKE * 1.10),
        r(0.150, M.KNOECHEL_DICKE * 1.00),                   # Knoechel
        r(0.085, M.KNOECHEL_DICKE * 0.96),
    ]
    baender = [shorts] * 3 + [haut] * 7

    # Der helle Streifen laeuft aussen am Hosenbein herunter. Spalte 0
    # liegt beim linken Bein aussen; gespiegelt ist das rechts die
    # Spalte gegenueber.
    spalte = 0 if seite > 0 else (M.SEITEN_BEIN // 2) - 1

    teile = [rohr_bunt(f"Bein_{seite}", ringe, baender, deckel_unten=True,
                       deckel_oben=False, streifen=streifen_mat,
                       streifen_spalten=(spalte,), streifen_auf=shorts)]

    # Fuss und Flip-Flop sind eigene Formen, verformen sich aber nicht:
    # sie haengen starr am Fussknochen (siehe haeuten). Eine Naht am
    # Knoechel faellt deshalb nicht auf.
    laengs = Vector((0, -1, 0))
    d = M.SOHLE_DICK

    def fr(y, hoch, quer, mitte_z):
        return ring_quer(Vector((x, y, mitte_z)), laengs, hoch, quer, 8)

    # Der nackte Fuss steht auf der Sohle, nicht auf dem Boden - sonst
    # steckt er in ihr.
    teile.append(rohr(f"Fuss_{seite}", [
        fr(+0.072, 0.082, M.FUSS_BREITE * 0.80, d + 0.041),  # Ferse
        fr(+0.015, 0.094, M.FUSS_BREITE * 0.94, d + 0.047),  # Rist
        fr(-0.080, 0.064, M.FUSS_BREITE * 0.96, d + 0.032),
        fr(-0.150, 0.044, M.FUSS_BREITE * 0.88, d + 0.022),
        fr(-0.195, 0.030, M.FUSS_BREITE * 0.66, d + 0.015),  # Zehen
    ], haut))

    # Der Flip-Flop ist eine flache Sohle und ein Riemen, mehr nicht.
    # Mehr vertraegt der Stil auch nicht: ein runder Zehensteg aus acht
    # Ecken waere bei dieser Aufloesung ein Klotz zwischen den Zehen.
    teile.append(rohr(f"Sohle_{seite}", [
        fr(+0.090, d, M.FUSS_BREITE * 0.78, d * 0.5),
        fr(+0.015, d, M.FUSS_BREITE * 1.06, d * 0.5),
        fr(-0.110, d, M.FUSS_BREITE * 1.04, d * 0.5),
        fr(-0.205, d, M.FUSS_BREITE * 0.74, d * 0.5),
    ], sandale))

    # Riemen quer ueber den Rist, Steg von dort nach vorne zur Sohle.
    teile.append(quader(f"Riemen_{seite}",
                        Vector((x, -0.058, d + 0.046)),
                        (M.FUSS_BREITE * 1.04, 0.028, 0.012), sandale))
    teile.append(quader(f"Steg_{seite}",
                        Vector((x, -0.130, d + 0.019)),
                        (0.014, 0.120, 0.010), sandale))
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

    def versatz(grad, oben, unten):
        """Wie weit ein Gelenk aus der Verbindungslinie ruecken muss.

        Gesucht ist der Abstand d, bei dem die beiden Glieder zusammen den
        gewuenschten Winkel einschliessen: atan(d/oben) + atan(d/unten).
        Fuer wenige Grad ist der Arkustangens praktisch sein Argument, und
        die Umkehrung damit d = Bogenmass / (1/oben + 1/unten).
        """
        return math.radians(grad) / (1.0 / oben + 1.0 / unten)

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
        # Der Ellbogen rueckt nach hinten (+y), damit der Unterarm nach
        # vorne beugt - wie bei einem Menschen. Schulter und Handgelenk
        # bleiben auf ihrer Linie, die Armspanne aendert sich also nicht.
        # Steht ELLBOGEN_BEUGUNG auf null, bleibt der Arm gerade; warum
        # das hier die bessere Wahl ist, steht in figur_masse.py.
        ey = versatz(M.ELLBOGEN_BEUGUNG, M.OBERARM_LAENGE, M.UNTERARM_LAENGE)

        knochen(f"{kuerzel}UpperArm", (x0, 0, M.SCHULTER), (x1, ey, M.SCHULTER),
                f"{kuerzel}Shoulder", True)
        knochen(f"{kuerzel}LowerArm", (x1, ey, M.SCHULTER), (x2, 0, M.SCHULTER),
                f"{kuerzel}UpperArm", True)
        knochen(f"{kuerzel}Hand", (x2, 0, M.SCHULTER), (x3, 0, M.SCHULTER),
                f"{kuerzel}LowerArm", True)

        # --- Bein
        bx = seite * M.HUEFT_BREITE * 0.26
        # Das Knie rueckt nach vorn (-y), damit der Unterschenkel nach
        # hinten beugt. Huefte und Knoechel bleiben, wo sie waren - die
        # Figur steht danach keinen Millimeter tiefer.
        ky = -versatz(M.KNIE_BEUGUNG, M.HUEFTE - M.KNIE, M.KNIE - M.KNOECHEL)

        knochen(f"{kuerzel}UpperLeg", (bx, 0, M.HUEFTE), (bx, ky, M.KNIE), "Hips")
        knochen(f"{kuerzel}LowerLeg", (bx, ky, M.KNIE), (bx, 0, M.KNOECHEL),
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

    # Selbstpruefung: die Ruhelage muss eine saubere T-Haltung sein.
    #
    # Daran misst Unity den Humanoid-Avatar ein, und daran haengt, ob
    # fremde Animationen richtig ankommen. Geprueft werden die Geraden,
    # die zaehlen: Schulter zu Handgelenk waagerecht, Huefte zu Knoechel
    # senkrecht. Die Beugung rueckt nur das Gelenk dazwischen heraus und
    # darf diese Geraden nicht antasten.
    schief = []
    for seite, kuerzel in ((1, "Left"), (-1, "Right")):
        arm = (arm_dat.edit_bones[f"{kuerzel}Hand"].head
               - arm_dat.edit_bones[f"{kuerzel}UpperArm"].head)
        bein = (arm_dat.edit_bones[f"{kuerzel}Foot"].head
                - arm_dat.edit_bones[f"{kuerzel}UpperLeg"].head)
        w_arm = math.degrees(arm.angle(Vector((seite, 0, 0))))
        w_bein = math.degrees(bein.angle(Vector((0, 0, -1))))
        if w_arm > 1.0:
            schief.append(f"{kuerzel}-Arm {w_arm:.2f} Grad aus der Waagerechten")
        if w_bein > 1.0:
            schief.append(f"{kuerzel}-Bein {w_bein:.2f} Grad aus der Senkrechten")
    if schief:
        raise SystemExit("Ruhelage ist keine T-Haltung: " + ", ".join(schief))

    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


# ======================================================================
# Zusammenbau
# ======================================================================

def bauen():
    szene_leeren()

    teile = []
    teile += rumpf()
    teile += hemd()
    teile += kopf_und_hals()
    for seite in (1, -1):
        teile += arm(seite)
        teile += bein(seite)

    markieren(teile)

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
    art = haeuten(koerper, arm_obj)
    gewichte_begrenzen(koerper)
    return koerper, arm_obj, art


# ======================================================================
# Haeutung
# ======================================================================
#
# Die Gewichte werden gerechnet, nicht geschaetzt.
#
# Blenders automatische Haeutung verteilt Waerme ueber das Gitter. Das
# setzt voraus, dass benachbarte Flaechen auch anatomisch benachbart sind -
# und genau das stimmt bei dieser Figur nicht. Arm und Rumpf stecken an der
# Schulter ineinander, Oberschenkel und Becken ebenso, und die beiden Beine
# stehen dicht nebeneinander. Die Waerme sprang quer ueber diese Luecken:
# Armecken bekamen Brustgewichte, Beinecken Gewichte des anderen Beins.
#
# Im Stand sieht man davon nichts. Sobald sich ein Gelenk bewegt, zieht die
# eine Haelfte einer Ecke mit dem Knochen und die andere bleibt stehen -
# die Gliedmasse zerreisst in der Mitte oder zieht sich wie Gummi lang.
# Genau so sah es aus.
#
# Die Figur wird aus Ringen gebaut, deren Lage im Code steht. Damit ist
# fuer jede Ecke bekannt, zu welchem Knochen sie gehoert; es gibt keinen
# Grund, das zu raten. Jedes Teil wird beim Bauen markiert, und die
# Gewichte ergeben sich aus der Lage entlang der Knochenkette.

MARKE = "_teil_"

ZUORDNUNG = {
    "Becken": "rumpf", "Oberkoerper": "rumpf", "Hemd": "rumpf",
    "Hals": "kopf", "Kopf": "kopf", "Nase": "kopf",
    "Arm_1": "arm_L", "Arm_-1": "arm_R",
    "Daumen_1": "hand_L", "Daumen_-1": "hand_R",
    "Bein_1": "bein_L", "Bein_-1": "bein_R",
    "Fuss_1": "fuss_L", "Fuss_-1": "fuss_R",
    "Sohle_1": "fuss_L", "Sohle_-1": "fuss_R",
    "Riemen_1": "fuss_L", "Riemen_-1": "fuss_R",
    "Steg_1": "fuss_L", "Steg_-1": "fuss_R",
}


def markieren(teile):
    """Haengt jedem Teil seine Zugehoerigkeit an, bevor alles verschmilzt.

    Nach dem Verbinden ist nicht mehr zu sehen, welche Ecke aus welchem
    Teil kam. bpy.ops.object.join fuehrt Scheitelgruppen gleichen Namens
    zusammen und rechnet die Indizes um, also ueberlebt eine Markierung als
    Scheitelgruppe das Verbinden. Sie wird nach der Haeutung geloescht.
    """
    for t in teile:
        name = ZUORDNUNG.get(t.name)
        if name is None:
            raise KeyError(f"Teil {t.name} hat keine Zuordnung")
        g = t.vertex_groups.new(name=MARKE + name)
        g.add(range(len(t.data.vertices)), 1.0, "REPLACE")


def _band(t, a, b):
    """Weicher Uebergang: 0 bei t<=a, 1 bei t>=b, dazwischen glatt.

    Ein linearer Verlauf macht an beiden Enden einen Knick, und ein Knick
    im Gewicht ist im Gitter als Kante zu sehen. Die Glaettungsstufe
    beginnt und endet waagerecht.
    """
    if b <= a:
        return 0.0 if t < a else 1.0
    u = (t - a) / (b - a)
    u = 0.0 if u < 0.0 else (1.0 if u > 1.0 else u)
    return u * u * (3.0 - 2.0 * u)


def _gewichte_arm(co, seite):
    """Schulter - Ellbogen - Handgelenk, entlang der Armachse."""
    x0 = M.SCHULTERBREITE * 0.5
    x1 = x0 + M.OBERARM_LAENGE
    x2 = x1 + M.UNTERARM_LAENGE
    t = seite * co.x
    k = "Left" if seite > 0 else "Right"

    # Die innersten Ringe stecken im Rumpf. Sie gehoeren ueberwiegend dem
    # Oberarm - der Deltamuskel dreht mit dem Arm -, behalten aber einen
    # Anteil Brust, damit die Schulter beim Heben nicht aufreisst.
    f = _band(t, x0 - 0.090, x0 + 0.010)
    w_brust = (1.0 - f) * 0.55
    w_arm = 1.0 - w_brust

    e = _band(t, x1 - 0.055, x1 + 0.055)      # Ellbogen
    h = _band(t, x2 - 0.030, x2 + 0.035)      # Handgelenk

    return {
        "Chest": w_brust,
        k + "UpperArm": w_arm * (1.0 - e),
        k + "LowerArm": w_arm * e * (1.0 - h),
        k + "Hand": w_arm * e * h,
    }


def _gewichte_bein(co, seite):
    """Huefte - Knie - Knoechel, entlang der Hoehe."""
    k = "Left" if seite > 0 else "Right"

    # Der oberste Ring steckt in den Shorts. Haengt er ganz am Oberschenkel,
    # schiebt er sich beim Anheben des Knies durch den Hosenbund.
    f = _band(co.z, M.SCHRITT - 0.030, M.SCHRITT + 0.055)
    w_huefte = f * 0.35
    w_bein = 1.0 - w_huefte

    kn = 1.0 - _band(co.z, M.KNIE - 0.065, M.KNIE + 0.065)   # 1 unterhalb
    fu = 1.0 - _band(co.z, 0.085, 0.170)                     # 1 am Knoechel

    return {
        "Hips": w_huefte,
        k + "UpperLeg": w_bein * (1.0 - kn),
        k + "LowerLeg": w_bein * kn * (1.0 - fu),
        k + "Foot": w_bein * kn * fu,
    }


def _gewichte_rumpf(co):
    a = _band(co.z, M.TAILLE - 0.075, M.TAILLE + 0.075)
    b = _band(co.z, M.BRUST - 0.075, M.BRUST + 0.075)
    return {
        "Hips": 1.0 - a,
        "Spine": a * (1.0 - b),
        "Chest": a * b,
    }


def _gewichte_kopf(co):
    c = _band(co.z, M.SCHULTER_OBEN - 0.035, M.SCHULTER_OBEN + 0.010)
    n = _band(co.z, M.NACKEN - 0.020, M.NACKEN + 0.025)
    return {
        "Chest": 1.0 - c,
        "Neck": c * (1.0 - n),
        "Head": c * n,
    }


def haeuten(koerper, arm_obj):
    """Bindet das Gitter mit gerechneten Gewichten an das Skelett."""
    bpy.ops.object.select_all(action="DESELECT")
    koerper.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    # ARMATURE_NAME legt die Gruppen je Knochen an und haengt den Modifier
    # dran, laesst die Gewichte aber leer. Genau das wollen wir.
    bpy.ops.object.parent_set(type="ARMATURE_NAME")

    marken = {g.index: g.name[len(MARKE):]
              for g in koerper.vertex_groups if g.name.startswith(MARKE)}
    if not marken:
        raise RuntimeError("Keine Teilmarkierungen gefunden")

    gruppen = {}

    def gruppe(name):
        if name not in gruppen:
            g = koerper.vertex_groups.get(name)
            if g is None:
                g = koerper.vertex_groups.new(name=name)
            gruppen[name] = g
        return gruppen[name]

    ohne = 0
    for v in koerper.data.vertices:
        teil = None
        for eintrag in v.groups:
            if eintrag.group in marken:
                teil = marken[eintrag.group]
                break
        if teil is None:
            ohne += 1
            continue

        if teil == "rumpf":
            w = _gewichte_rumpf(v.co)
        elif teil == "kopf":
            w = _gewichte_kopf(v.co)
        elif teil.startswith("arm_"):
            w = _gewichte_arm(v.co, 1 if teil.endswith("L") else -1)
        elif teil.startswith("bein_"):
            w = _gewichte_bein(v.co, 1 if teil.endswith("L") else -1)
        elif teil.startswith("hand_"):
            # Daumen: starr an der Hand
            w = {("Left" if teil.endswith("L") else "Right") + "Hand": 1.0}
        elif teil.startswith("fuss_"):
            # Schuh: starr am Fuss. Ein klobiger Low-Poly-Sneaker soll sich
            # nicht biegen; geteilt zwischen Unterschenkel und Fuss wurde er
            # beim Abrollen zu einer Spitze gezogen.
            w = {("Left" if teil.endswith("L") else "Right") + "Foot": 1.0}
        else:
            raise KeyError(teil)

        for name, wert in w.items():
            if wert > 0.0005:
                gruppe(name).add([v.index], wert, "REPLACE")

    for g in [g for g in koerper.vertex_groups if g.name.startswith(MARKE)]:
        koerper.vertex_groups.remove(g)

    if ohne:
        raise RuntimeError(f"{ohne} Ecken ohne Teilmarkierung")
    return "gerechnet"


def gewichte_begrenzen(koerper, hoechstens=4):
    """Laesst je Ecke hoechstens vier Knochen zu und normiert danach.

    Zwei Gruende. Erstens rechnet Unity auf Mobilgeraeten ohnehin mit vier
    Einfluessen; alles darueber wird beim Import verworfen, und zwar ohne
    zu normieren - die Figur schrumpft dann an den betroffenen Stellen.
    Zweitens stolpert der glTF-Importer darueber: mit mehr als vier
    Einfluessen bricht er mit einem Fehler in SortAndNormalizeBoneWeightsJob
    ab, und es entsteht gar kein Modell.

    Die gerechnete Haeutung bleibt von sich aus unter vier Knochen je Ecke.
    Der Aufruf steht trotzdem da: er normiert, und er faengt es ab, falls
    das spaeter nicht mehr stimmt.
    """
    bpy.ops.object.select_all(action="DESELECT")
    koerper.select_set(True)
    bpy.context.view_layer.objects.active = koerper

    bpy.ops.object.vertex_group_limit_total(limit=hoechstens)
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)


def gewichte_pruefen(koerper, arm_obj):
    """Selbstpruefung: jede Ecke haengt an Knochen, und die Summe ist eins.

    Das ist der Test, der beim letzten Mal gefehlt hat. Eine Figur in
    Ruhelage sieht auch mit kaputten Gewichten richtig aus; sichtbar wird
    der Fehler erst in Bewegung. Hier faellt er vorher auf.
    """
    knochen = {b.name for b in arm_obj.data.bones}
    fehler = []
    schlimmste = 0.0
    for v in koerper.data.vertices:
        summe = 0.0
        for eintrag in v.groups:
            name = koerper.vertex_groups[eintrag.group].name
            if name in knochen:
                summe += eintrag.weight
        schlimmste = max(schlimmste, abs(summe - 1.0))
        if abs(summe - 1.0) > 0.01 and len(fehler) < 10:
            fehler.append(f"Ecke {v.index} bei {tuple(round(c, 3) for c in v.co)}"
                          f" hat Gewichtssumme {summe:.3f}")
    return fehler, schlimmste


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
