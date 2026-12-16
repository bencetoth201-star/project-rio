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

import bmesh
import bpy
from mathutils import Vector

ORDNER = os.path.dirname(os.path.abspath(__file__))
if ORDNER not in sys.path:
    sys.path.append(ORDNER)

import figur_masse as M
import figur_textur as T

ZIEL = os.path.abspath(os.path.join(ORDNER, "..", "..",
                                    "Assets", "Rio", "Modelle", "Figur"))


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


# Wie weit der erste Ringpunkt vom Nullwinkel weggedreht wird.
#
# Das klingt nach einer Feinheit und entscheidet bei wenigen Seiten die
# ganze Form. Ohne Versatz liegt bei vier Seiten je ein Punkt auf jeder
# Achse - der Querschnitt ist eine auf die Spitze gestellte Raute, oben
# und unten spitz. Ein Finger daraus ist ein Keil. Mit einer Achtel
# Umdrehung liegen die vier Punkte in den Ecken, und derselbe Ring wird
# ein Rechteck mit flachem Ruecken. Bei acht oder zehn Seiten faellt der
# Unterschied kaum auf, bei vier ist er alles.
VIERTEL = math.pi / 4


def ring(mitte, breite, tiefe, seiten, kante=2.0, versatz=0.0):
    """Ein waagerechter Ring aus Punkten um eine Mitte."""
    punkte = []
    for i in range(seiten):
        w = 2.0 * math.pi * i / seiten + versatz
        x, y = _superellipse(w, kante)
        punkte.append(Vector((mitte.x + x * breite * 0.5,
                              mitte.y + y * tiefe * 0.5,
                              mitte.z)))
    return punkte


def ring_quer(mitte, achse, breite, tiefe, seiten, kante=2.0, versatz=0.0):
    """Wie ring(), aber um eine waagerechte Achse - fuer die Arme im T-Pose."""
    achse = achse.normalized()
    hoch = Vector((0, 0, 1))
    u = achse.cross(hoch).normalized()      # quer zur Achse, waagerecht
    v = u.cross(achse).normalized()         # quer zur Achse, senkrecht
    punkte = []
    for i in range(seiten):
        w = 2.0 * math.pi * i / seiten + versatz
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


def normalen_nach_aussen(teile):
    """Dreht in jedem Teil alle Flaechen nach aussen.

    rohr und rohr_bunt wickeln ihre Flaechen so, wie die Ringe laufen.
    Beim Rumpf laufen sie von unten nach oben, beim Bein von oben nach
    unten - und damit zeigte jedes Bein mit seinen Flaechen nach innen.
    Solange alles einfarbig war, fiel das nicht auf: eine Roehre, deren
    Vorderseite weggeworfen wird, zeigt ihre hintere Innenwand, und die
    hat dieselbe Farbe und denselben Umriss. Mit dem Atlas sah man es
    sofort: der Seitenstreifen der Shorts fehlte, weil man die
    Innenseite des Beins von der anderen Seite her sah.

    bmesh rechnet die Richtung je zusammenhaengendem Stueck aus der Form
    selbst, auch bei Roehren mit offenem Ende.
    """
    for t in teile:
        bm = bmesh.new()
        bm.from_mesh(t.data)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(t.data)
        bm.free()
        t.data.update()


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

# Die Farben hier sind nur noch Platzhalter fuer die Materialschaechte,
# an denen beim Bauen jede Flaeche erkennt, wohin sie im Atlas gehoert.
# Was man sieht, steht in figur_textur: dort sind Stoff, Druck, Gesicht
# und alle einfarbigen Felder gemalt.
HAUT     = (0.60, 0.45, 0.34)
HEMD     = (0.48, 0.17, 0.16)
SHORTS   = (0.28, 0.30, 0.34)
SANDALE  = (0.23, 0.17, 0.13)
HOSE_INNEN = (0.15, 0.16, 0.18)
HAAR     = (0.20, 0.14, 0.11)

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
        # Weit genug fuer die weiten Hosenbeine, die oben darin stecken
        r(M.SCHRITT + 0.015, M.HUEFT_BREITE * 1.17, M.HUEFT_TIEFE * 1.10, 0.010),
        r(M.HUEFTE - 0.045, M.HUEFT_BREITE * 1.10, M.HUEFT_TIEFE * 1.14, 0.014),
        r(M.HUEFTE, M.HUEFT_BREITE * 1.02, M.HUEFT_TIEFE * 1.14, 0.016),
        r(M.SHORTS_OBEN, M.HUEFT_BREITE * 0.97, M.HUEFT_TIEFE * 1.04, 0.006),
    ]
    teile.append(rohr("Becken", unten, material("slot_shorts", SHORTS)))

    # Oberer Teil: nackte Haut. Das Hemd haengt offen darueber und wird
    # getrennt gebaut, siehe hemd().
    oben = [
        r(M.SHORTS_OBEN, M.HUEFT_BREITE * 0.97, M.HUEFT_TIEFE * 1.04, 0.006),
        r(M.TAILLE, M.TAILLE_BREITE, M.TAILLE_TIEFE * 1.10, 0.004, 3.3),
        # Rippenbogen, Unterkante der Brust, voller Brustmuskel.
        #
        # Der erste Versuch setzte die Kante unter dem Brustmuskel auf
        # zweieinhalb Zentimeter Hoehe und 1,6 cm Tiefensprung. Bei
        # kantigem Querschnitt hat so ein Absatz scharfe Ecken, und
        # heraus kamen zwei hautfarbene Flossen, die links und rechts
        # aus der Brust standen - aus jeder Richtung ein Fehler, kein
        # Muskel.
        #
        # Jetzt verteilt sich derselbe Sprung auf vier Zentimeter
        # Hoehe, und die Querschnitte sind weniger kastig. Was bleibt,
        # ist ein Knick in der Flaeche: bei flacher Schattierung ein
        # Helligkeitswechsel auf einer waagerechten Linie, und genau
        # daran liest man den unteren Rand des Brustmuskels.
        r(M.TAILLE + 0.085, M.TAILLE_BREITE * 1.06,
          M.TAILLE_TIEFE * 1.17, 0.000, 3.3),
        r(M.BRUST - 0.090, M.BRUST_BREITE * 0.95,
          M.BRUST_TIEFE * 1.09, -0.002, 3.3),
        r(M.BRUST - 0.050, M.BRUST_BREITE * 0.98,
          M.BRUST_TIEFE * 1.19, -0.012, 3.3),
        r(M.BRUST, M.BRUST_BREITE, M.BRUST_TIEFE * 1.20, -0.012, 3.3),
        # Schulterjoch: hier reicht der Rumpf bis zum Arm hinaus
        r(M.SCHULTER - 0.045, M.SCHULTER_AUSSEN * 0.93, M.BRUST_TIEFE * 1.10, -0.004),
        r(M.SCHULTER, M.SCHULTER_AUSSEN, M.BRUST_TIEFE * 1.00, 0.002, 3.4),
        r(M.SCHULTER + 0.022, M.SCHULTER_AUSSEN * 0.86, M.BRUST_TIEFE * 0.86, 0.006),
        r(M.SCHULTER_OBEN, M.SCHULTER_AUSSEN * 0.52, M.BRUST_TIEFE * 0.74, 0.010),
    ]
    teile.append(rohr("Oberkoerper", oben, material("slot_haut", HAUT)))
    return teile


def _front_enger(ringe, n, mass):
    """Zieht die beiden vorderen Randpunkte zur Mitte.

    Die offene Front eines Hemds ist so breit, wie die ausgesparte
    Flaeche breit ist - und bei zehn Ringpunkten ist das eine ganze
    Flaeche, also achtzehn Zentimeter Brust. Mehr Ringpunkte waeren der
    saubere Weg, kosten aber ueberall Punkte, auch am Ruecken, wo
    niemand etwas davon hat.

    Stattdessen wandern die beiden Randpunkte nach innen. Das ist auch
    das, was ein halb zugeknoepftes Hemd tut: die Haelften ueberlappen
    zur Mitte hin. mass gibt je Ring an, um wie viel - unten viel, oben
    wenig, und daraus wird das V.

    Nach hinten geht es dabei ein Stueck mit: ein Hemdrand, der nach
    innen wandert und vorne bleibt, steht in der Luft. Er soll an der
    Brust anliegen.
    """
    vorn_rechts = n * 3 // 4            # Punkt 7 bei zehn Seiten
    vorn_links = (vorn_rechts + 1) % n  # Punkt 8
    for ring, dx in zip(ringe, mass):
        for i, richtung in ((vorn_rechts, 1.0), (vorn_links, -1.0)):
            ring[i] = Vector((ring[i].x + richtung * dx,
                              ring[i].y + dx * 0.22,
                              ring[i].z))


def _ausgefranst(punkte, tief, saat=0.0):
    """Laesst einen Ring unregelmaessig tief herunterhaengen.

    Fuer den Saum der Shorts. Ein gerader Saum ist ein Saum: genaeht,
    gekauft, heil. Diese Hose ist keine - sie ist unten abgeschnitten
    und ausgefranst, und das sieht man nur an der Kante.

    Fest, nicht zufaellig: die Figur muss bei jedem Lauf dieselbe
    werden. Dieselbe Sinus-Streuung wie bei den Haaren, aber nur nach
    unten - ein Faden haengt, er steht nicht.
    """
    raus = []
    for i, pkt in enumerate(punkte):
        h = math.sin(i * 12.9898 + saat * 78.233) * 43758.5453
        raus.append(Vector((pkt.x, pkt.y, pkt.z - (h - math.floor(h)) * tief)))
    return raus


def hemd():
    """Das offene Hawaiihemd: ein weites, gerade geschnittenes Camp-Hemd.

    Vorlage ist das Charakterblatt in vier Ansichten. Das Hemd steht
    dort vom Kragen bis zum Saum offen, ueberall etwa zehn Zentimeter,
    und faellt gerade von der Brust herab - es liegt an keiner Stelle an.
    Der Saum endet am Hosenbund und ist an mehreren Stellen eingerissen.

    Vierzehn Ringpunkte statt der zehn des Oberkoerpers. Bei zehn war
    jede Flaeche 36 Grad breit; der Saum war ein Zehneck und ein Riss
    darin eine Kerbe von zwanzig Zentimetern. Vierzehn ist die naechste
    Zahl, bei der die Mitte vorne wieder zwischen zwei Punkten liegt,
    zwischen 10 und 11 - _front_enger und das Aussparen der Front
    verlassen sich darauf.

    Das Muster ist nicht hier. Blueten als Geometrie wurden Sterne, und
    aus der Naehe ist jedes Muster aus Dreiecken Bastelei. Der Druck
    steht im Atlas (figur_textur) und wird ueber die UVs aufgelegt.
    """
    s = 14
    luft = 0.020          # wie weit der Stoff vom Koerper absteht

    def r(h, b, t, y=0.0, kante=3.1):
        return ring(Vector((0, y, h)), b + luft * 2, t + luft * 2, s, kante)

    # Unterhalb der Brust kaum schmaler als an der Brust: das Hemd haengt
    # gerade herab. Die Ringe an Rippenbogen und Brustmuskel bleiben, weil
    # der Koerper darunter dort Ringe hat - ohne sie stand die Brust durch
    # den Stoff (zwei hautfarbene Rauten mitten auf dem Hemd).
    ringe = [
        r(M.HEMD_UNTEN, M.HUEFT_BREITE * 1.06, M.HUEFT_TIEFE * 1.14, 0.004),
        r(M.TAILLE, M.TAILLE_BREITE * 1.22, M.TAILLE_TIEFE * 1.30, 0.002),
        r(M.TAILLE + 0.085, M.TAILLE_BREITE * 1.22,
          M.TAILLE_TIEFE * 1.32, 0.000),
        r(M.BRUST - 0.050, M.BRUST_BREITE * 1.03,
          M.BRUST_TIEFE * 1.27, -0.010),
        r(M.BRUST, M.BRUST_BREITE * 1.04, M.BRUST_TIEFE * 1.22, -0.010),
        r(M.SCHULTER - 0.045, M.SCHULTER_AUSSEN * 0.96,
          M.BRUST_TIEFE * 1.13, -0.004),
        r(M.HEMD_OBEN, M.SCHULTER_AUSSEN * 1.01, M.BRUST_TIEFE * 1.03,
          0.002, 3.4),
        r(M.SCHULTER_OBEN - 0.004, M.SCHULTER_AUSSEN * 0.60,
          M.BRUST_TIEFE * 0.88, 0.014, 3.0),
    ]
    # Rund zehn Zentimeter Spalt von unten bis zur Brust, darueber laeuft
    # er zum Kragen hin in ein V aus.
    _front_enger(ringe, s, [0.025, 0.024, 0.024, 0.024, 0.023,
                            0.010, 0.0, 0.0])

    # Eingerissen. Auf der Vorlage hat der Saum hinten und an der Seite
    # hochgerissene Zacken. Ein angehobener Saumpunkt macht eine Kerbe;
    # der Atlas dunkelt die Saumkante dazu ab.
    for i, hoch in ((3, 0.034), (5, 0.026), (8, 0.030), (13, 0.020)):
        p = ringe[0][i]
        ringe[0][i] = Vector((p.x, p.y, p.z + hoch))

    stoff = material("slot_hemd", HEMD)
    vorn = (s * 3) // 4
    teile = [schale("Hemd", ringe, vorn + 1, vorn, 0.010, stoff)]

    # Der Kragen: ein Resortkragen, der flach nach aussen auf die
    # Schulter faellt. Ein Kragen endet am Schluesselbein; als er sechzig
    # Prozent der Schulterbreite mass, stand er als Platte ueber beiden
    # Schultern.
    kragen = [
        ring(Vector((0, 0.018, M.SCHULTER_OBEN - 0.020)),
             M.SCHULTER_AUSSEN * 0.48 + 0.030, M.BRUST_TIEFE * 0.70 + 0.030,
             s, 2.9),
        ring(Vector((0, 0.014, M.SCHULTER_OBEN + 0.022)),
             M.HALS_DICKE_KRAGEN, M.HALS_DICKE_KRAGEN * 1.12, s, 2.6),
    ]
    teile.append(schale("Kragen", kragen, vorn + 1, vorn, 0.010, stoff))
    return teile


# Der Kopf als Zahlen statt als Ringe.
#
# Frueher standen die Ringe direkt im Code. Das reichte, solange der Kopf
# eine glatte Huelle war. Mit Augen, Brauen, Mund und Ohren braucht man
# aber den umgekehrten Weg: "wo ist die Haut bei dieser Hoehe und dieser
# Seitenlage" - und das laesst sich nur beantworten, wenn die Form als
# Parameter vorliegt und nicht als fertige Punktwolke.
#
# Je Eintrag: Hoehe, Breite und Tiefe als Vielfaches von KOPF_BREITE und
# KOPF_TIEFE, Versatz nach hinten, Kantigkeit. Die Figur schaut nach -Y,
# vorne ist also negatives y.
#
# Die Ringe sind gegeneinander verschoben, nicht nur verschieden gross.
# Das Kinn steht vorne, der Hinterkopf hinten, dazwischen sitzen die
# Wangenknochen am weitesten aussen. Ein Kopf aus mittig gestapelten
# Ringen ist ein Ei - so sah er im ersten Versuch aus.
#
# Die Kante steigt zum Gesicht hin stark an, und das ist der Grund,
# warum das Gesicht ueberhaupt eines ist. Mit der runden 2,7 faellt der
# Kopf schon bei sechzig Prozent der Halbbreite um dreieinhalb
# Zentimeter nach hinten weg - ein Auge, das drei Zentimeter breit ist,
# liegt dann innen vor der Haut und aussen dahinter, und man sieht
# davon nur einen Strich. Mit 4,8 bleibt dieselbe Strecke unter einem
# Zentimeter. Nebenbei ist es der Stil: ein Low-Poly-Kopf ist ein
# abgeschraegter Quader, kein Ei.
KOPF_RINGE = [
    # Hoehe,                  Breite, Tiefe, y,      Kante
    (M.NACKEN - 0.012,        0.78,   0.74,  0.020,  2.8),   # Schaedelbasis
    (M.KINN + 0.004,          0.86,   0.90, -0.008,  3.2),   # Kinn
    (M.KINN + 0.030,          0.93,   0.95, -0.010,  3.8),   # Kieferwinkel
    (M.KINN + 0.050,          0.95,   0.96, -0.012,  4.2),   # Mund
    (M.KINN + 0.072,          0.97,   0.97, -0.008,  4.6),   # Nasenbasis
    (M.KINN + 0.098,          1.00,   1.00, -0.002,  4.8),   # Wangenknochen
    (M.AUGEN - 0.014,         1.00,   1.00,  0.000,  4.8),   # Augen unten
    (M.AUGEN + 0.014,         0.99,   0.99,  0.004,  4.6),   # Augen oben
    (M.KINN + 0.132,          0.98,   0.98,  0.008,  4.2),   # Brauen
    (M.KINN + 0.158,          0.97,   0.97,  0.010,  3.4),   # Schlaefen
    (M.SCHEITEL - 0.040,      0.94,   0.93,  0.014,  2.4),
    (M.SCHEITEL - 0.016,      0.84,   0.82,  0.016,  2.2),
    # Oberster Ring genau auf Scheitelhoehe, damit der Schaedel rund
    # schliesst. Ohne ihn war die Figur 1,782 m statt 1,800 m hoch.
    # Nicht zu schmal: mit 0,47 lief der Schaedel oben spitz zu und der
    # Kopf wurde ein Ei. Ein Hinterkopf ist oben fast so breit wie an
    # den Schlaefen und knickt erst ganz oben ab.
    (M.SCHEITEL,              0.62,   0.60,  0.018,  2.0),
]


# Wie stark die Vorderseite eines Kopfrings schmaler wird als seine
# Rueckseite, je Ring. Ein Ring aus der Tabelle oben ist vorn so breit wie
# hinten - am Kiefer ergab das einen Kasten bis unter das Kinn, und der
# Unterkiefer war so breit wie die Wangenknochen. Auf der Vorlage laeuft
# er V-foermig zum Kinn zu, und der Hals kommt schmal von hinten darunter
# hervor. Die Verjuengung greift nur vorn und waechst zur Mitte hin.
KOPF_SPITZ = [0.30, 0.50, 0.26, 0.10] + [0.0] * (len(KOPF_RINGE) - 4)


def _kopf_bei(z):
    """Die Ringwerte auf einer beliebigen Hoehe, zwischen den Ringen
    geradlinig gemischt. Ausserhalb wird der aeusserste Ring genommen."""
    if z <= KOPF_RINGE[0][0]:
        return KOPF_RINGE[0][1:]
    if z >= KOPF_RINGE[-1][0]:
        return KOPF_RINGE[-1][1:]
    for a, b in zip(KOPF_RINGE, KOPF_RINGE[1:]):
        if a[0] <= z <= b[0]:
            t = (z - a[0]) / (b[0] - a[0])
            return tuple(av + (bv - av) * t for av, bv in zip(a[1:], b[1:]))
    raise ValueError(z)


def auf_kopf(z, x):
    """Wo die Haut vorne am Kopf liegt: y bei dieser Hoehe und Seitenlage.

    Die Superellipse wird dafuer umgekehrt. Parametrisch ist sie
    x = cos(w)^p mit p = 2/kante; implizit heisst das
    |x|^(kante/2) + |y|^(kante/2) = 1, und daraus faellt y heraus.

    Gebraucht fuer alles, was im Gesicht sitzt. Augen und Mund einfach
    auf gut Glueck vor den Kopf zu setzen geht schief: bei einem Kopf,
    der nach oben schmaler und nach hinten versetzt ist, schwebt dasselbe
    y auf Augenhoehe vor der Stirn und steckt auf Mundhoehe im Kinn.
    """
    breite, tiefe, y, kante = _kopf_bei(z)
    b = M.KOPF_BREITE * breite
    t = M.KOPF_TIEFE * tiefe
    e = kante / 2.0
    xr = min(abs(x) / (b * 0.5), 1.0)
    yr = (1.0 - xr ** e) ** (1.0 / e)
    return y - yr * t * 0.5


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
    # Der unterste Ring sitzt am Hals und ist breiter als dieser. Vorher
    # fing der Kopf am Kinn an und war dort schmaler als der Hals; der Kopf
    # sass eingeschnuert obenauf statt aus dem Hals zu wachsen.
    #
    # Zwoelf Seiten statt acht. Acht reichen fuer einen Arm, aber nicht
    # fuer ein Gesicht: bei acht Seiten liegt vorne eine einzige Kante,
    # und links und rechts davon je eine Flaeche, die vom Nasenruecken
    # bis zum Ohr durchlaeuft. Darauf hat kein Auge Platz.
    kopf = []
    for (h, b, t, y, kante), spitz in zip(KOPF_RINGE, KOPF_SPITZ):
        punkte = ring(Vector((0, y, h)), M.KOPF_BREITE * b,
                      M.KOPF_TIEFE * t, M.SEITEN_KOPF, kante)
        if spitz:
            halb = M.KOPF_TIEFE * t * 0.5
            punkte = [Vector((p.x * (1.0 - spitz * max(0.0, (y - p.y) / halb) ** 1.5),
                              p.y, p.z)) for p in punkte]
        kopf.append(punkte)
    teile.append(rohr("Kopf", kopf, haut))
    teile += gesicht()
    return teile


# Die Hoehen im Gesicht. Ein Kopf von 24 cm teilt sich ungefaehr so auf.
MUND       = M.KINN + 0.045
NASENBASIS = M.KINN + 0.072
# Die Braue lag auf 1,690 m und damit genau auf der Oberkante des
# Auges (1,689 m). Im Bild war vom Auge nur ein Schlitz uebrig, und
# weil die Braue 9 mm vorsteht und das Auge 5 mm, lag dieser Schlitz
# auch noch im Schatten. Jetzt sind 1,3 cm dazwischen.
BRAUEN     = M.KINN + 0.142   # gemalt, siehe figur_textur
OHR_MITTE  = M.KINN + 0.105


def gesicht():
    """Nase und Ohren - was am Gesicht Form ist.

    Augen, Brauen und Mund waren hier lange eigene kleine Koerper:
    dunkle Plaettchen, die aus dem Kopf standen. Eine Textur gab es
    nicht, also blieb nur Geometrie, und von der Seite sah man jedes
    Plaettchen als Kante. Jetzt sind sie gemalt (figur_textur, Bereich
    GESICHT) und liegen dort, wo sie hingehoeren: auf der Haut.

    Nase und Ohren bleiben Geometrie, weil sie die Umrisslinie machen.

    Wo genau die Stuecke sitzen, rechnet auf_kopf aus. Von Hand gesetzte
    y-Werte waren der erste Versuch und gingen schief: dieselbe Zahl
    schwebt auf Augenhoehe vor der Stirn und steckt auf Mundhoehe im
    Kinn, weil der Kopf nach oben schmaler wird und nach hinten rueckt.
    """
    haut = material("slot_haut", HAUT)
    teile = []

    # Die Nase: drei Ringe uebereinander - Fluegel, Spitze, Ruecken.
    #
    # Jeder Ring hat fuenf Punkte, nicht vier: links und rechts die
    # Flanke, dazwischen ein Punkt auf dem Nasenruecken. Mit vier
    # Punkten ist die Vorderseite eine einzige senkrechte Flaeche, und
    # eine Flaeche hat bei flacher Schattierung genau eine Helligkeit -
    # im Bild lag mitten im Gesicht eine gleichmaessig helle Platte, die
    # wie ein Schild aussah. Mit dem Grat sind es zwei Flaechen, die
    # unterschiedlich zum Licht stehen, und erst daran liest man eine
    # Nase.
    #
    # Breiteste Stelle sind die Fluegel unten, nicht die Spitze. Eine
    # Nase, die unten am breitesten und in der Mitte am weitesten vorn
    # ist, liest sich als Nase; eine, bei der beides zusammenfaellt,
    # als Schnabel.
    #
    # Vorne ist -Y. Was vorstehen soll, bekommt ein kleineres y, nicht
    # ein groesseres; andersherum verschwindet es im Schaedel.
    nase_oben = M.AUGEN - 0.004
    nase_spitze = NASENBASIS + 0.016
    nasenringe = [
        # Hoehe,       halbe Breite, Grat, Flanke, Tiefe im Kopf
        (NASENBASIS,   0.016,        0.013, 0.008, 0.014),
        (nase_spitze,  0.012,        0.020, 0.012, 0.016),
        (nase_oben,    0.007,        0.006, 0.004, 0.016),
    ]
    nase_verts = []
    for hoehe, halb, grat, flanke, hinten in nasenringe:
        haut_y = auf_kopf(hoehe, 0.0)
        nase_verts += [
            Vector((-halb, haut_y - flanke, hoehe)),   # links vorn
            Vector((0.0, haut_y - grat, hoehe)),       # Grat in der Mitte
            Vector((halb, haut_y - flanke, hoehe)),    # rechts vorn
            Vector((halb, haut_y + hinten, hoehe)),    # rechts hinten
            Vector((-halb, haut_y + hinten, hoehe)),   # links hinten
        ]
    nase_faces = [[0, 4, 3, 2, 1], [10, 11, 12, 13, 14]]
    for a in (0, 5):
        for i in range(5):
            j = (i + 1) % 5
            nase_faces.append([a + i, a + j, a + 5 + j, a + 5 + i])
    teile.append(gitter("Nase", nase_verts, nase_faces, haut))

    for seite in (1, -1):
        # Das Ohr: eine flache Platte an der Seite, etwas hinter der
        # Mitte. Ohne Ohren wirkt ein Kopf von der Seite wie ein Ei.
        #
        # Es sitzt zur Haelfte im Schaedel, damit keine Kante
        # dazwischensteht - es soll am Kopf wachsen, nicht angeklebt
        # sein. Mehr Form braucht es nicht; eine Ohrmuschel waere bei
        # dieser Groesse drei Flaechen, die zu Matsch verschmelzen.
        #
        # Die halbe Kopfbreite ist hier 7,5 cm, aber das Ohr sitzt
        # 3 cm hinter der Mitte, und dort ist der Schaedel schon auf
        # 7,0 cm eingelaufen. Mit dem alten Faktor 0,47 lag die
        # Aussenkante des Ohres auf 7,8 cm - acht Millimeter neben
        # einem Schaedel, der dort 70 Millimeter misst. Im Profil war
        # davon nichts zu sehen: die Seite des Kopfes war eine glatte
        # Flaeche. Jetzt steht es ueber einen Zentimeter ab.
        breite, _tiefe, yv, _kante = _kopf_bei(OHR_MITTE)
        xo = seite * M.KOPF_BREITE * breite * 0.515
        teile.append(quader(f"Ohr_{seite}",
                            Vector((xo, yv + 0.030, OHR_MITTE)),
                            (0.019, 0.034, 0.060), haut))

    return teile


def _kette(name, start, richtung, seite, glieder, dicke, breite, mat,
           seiten=4, kante=2.5):
    """Ein gegliedertes Rohr, das sich an jedem Gelenk weiterbeugt.

    Gebraucht fuer Finger und Zehen. start ist der Anfang, richtung die
    Richtung des ersten Glieds, glieder eine Liste (laenge, beugung in
    Grad). Gebeugt wird zur Handflaeche hin, also nach unten; das
    Vorzeichen haengt an der Seite, weil der linke Arm nach +X zeigt und
    der rechte nach -X.

    dicke und breite sind Listen mit einem Wert je Ring, also einem mehr
    als Glieder. So laeuft ein Finger zur Spitze hin schmaler zu, ohne
    dass man das hier ausrechnen muss.
    """
    from mathutils import Matrix

    if len(dicke) != len(glieder) + 1 or len(breite) != len(glieder) + 1:
        raise ValueError(f"{name}: {len(glieder)} Glieder brauchen "
                         f"{len(glieder) + 1} Dicken und Breiten")

    p = start.copy()
    r = richtung.normalized()
    # ring_quer legt "tiefe" quer-waagerecht und "breite" senkrecht. Bei
    # einem Finger, der nach aussen zeigt, ist das quer-waagerechte die
    # Fingerbreite und das senkrechte die Fingerdicke.
    ringe = [ring_quer(p, r, dicke[0], breite[0], seiten, kante, VIERTEL)]
    for i, (laenge, beugung) in enumerate(glieder):
        r = (Matrix.Rotation(math.radians(beugung) * seite, 3, "Y") @ r)
        r.normalize()
        p = p + r * laenge
        ringe.append(ring_quer(p, r, dicke[i + 1], breite[i + 1], seiten,
                               kante, VIERTEL))
    return rohr(name, ringe, mat)


# Die Finger, von vorne nach hinten. Die Figur schaut nach -Y, der
# Daumen steht vorne, also liegt der Zeigefinger am weitesten vorne und
# der kleine Finger hinten.
#
# Die Laengen sind die echten Verhaeltnisse einer Hand, auf 8,5 cm
# Mittelfinger gerechnet. Alle gleich lang zu machen waere einfacher
# gewesen und sieht sofort falsch aus: eine Hand liest man an der
# Kurve ueber die Fingerspitzen, nicht an den einzelnen Fingern.
#
# Gebeugt sind sie leicht. Eine flach ausgestreckte Hand wirkt wie eine
# Schaufel und sieht an einer Figur, die staendig etwas haelt, tot aus;
# eine ganz geschlossene Faust kann nichts mehr aufnehmen. Zwanzig Grad
# je Gelenk ist die entspannte Haltung, in der eine Hand herunterhaengt.
#
# Die y-Anteile sind so gewaehlt, dass die Finger einander beruehren:
# vier Finger auf 100 mm Handbreite heisst 25 mm Teilung, und so breit
# ist der Finger dann auch. Mit Luft dazwischen sieht die Hand aus wie
# eine Harke.
FINGER = [
    # name,    y-Anteil, Laenge, Breite
    ("Zeige",  -0.345,   0.084,  0.023),
    ("Mittel", -0.115,   0.090,  0.023),
    ("Ring",    0.115,   0.082,  0.022),
    ("Klein",   0.345,   0.066,  0.020),
]


def hand(seite, x_knoechel, z, mat):
    """Finger und Daumen. Die Mittelhand gehoert zum Armrohr.

    Vorher war die Hand ein abgeflachtes Rohrende mit einem Quader als
    Daumen - aus der Entfernung ein Spatel. Bei einer Figur, die eine
    Pistole haelt, ist die Hand aber genau das, worauf man schaut.

    Die Finger sind eigene Stuecke und haengen starr am Handknochen. Das
    ist Absicht: eigene Fingerknochen wuerden das Skelett von 19 auf 49
    Knochen bringen, und keine unserer Animationen bewegt sie. Starr
    gebeugt sehen sie in jeder Haltung richtig aus - und die Naht am
    Knoechel faellt nicht auf, weil sich dort nichts gegeneinander
    verschiebt.
    """
    teile = []

    for name, anteil, laenge, dick in FINGER:
        y = anteil * M.HAND_BREITE
        # Die Finger laufen leicht auseinander, statt parallel zu
        # stehen. An einer entspannten Hand zeigt der Zeigefinger ein
        # wenig nach vorne und der kleine nach hinten; parallel gelegt
        # wirkt die Hand wie ein Werkzeug.
        aussen = Vector((seite, anteil * 0.30, 0))
        # Drei Glieder, wie an einer echten Hand: Grund-, Mittel- und
        # Endglied im Verhaeltnis 4:3:2.
        glieder = [(laenge * 0.44, 18.0),
                   (laenge * 0.33, 22.0),
                   (laenge * 0.23, 20.0)]
        breiten = [dick * 1.00, dick * 0.96, dick * 0.88, dick * 0.72]
        dicken = [dick * 1.12, dick * 1.06, dick * 0.96, dick * 0.80]
        teile.append(_kette(f"{name}_{seite}",
                            Vector((x_knoechel, y, z - 0.004)),
                            aussen, seite, glieder, dicken, breiten, mat))

    # Der Daumen sitzt nicht in der Reihe, sondern vorne an der Handkante
    # und zeigt schraeg nach vorne. Er hat zwei Glieder, nicht drei.
    #
    # Er faengt weiter innen an als die Finger: der Daumenballen sitzt am
    # Handgelenk, nicht am Knoechel. Deshalb der Versatz nach innen.
    daumen_start = Vector((x_knoechel - seite * 0.060,
                           -M.HAND_BREITE * 0.30, z + 0.004))
    richtung = Vector((seite * 0.68, -0.62, -0.39))
    teile.append(_kette(f"Daumen_{seite}", daumen_start, richtung, seite,
                        [(0.038, 12.0), (0.028, 18.0)],
                        [0.031, 0.027, 0.021],
                        [0.029, 0.025, 0.019], mat))
    return teile


def _aermelsaum(punkte, seite):
    """Zieht einige Saumpunkte Richtung Ellbogen: ein eingerissener Saum.

    Auf der Vorlage sind die Aermelsaeume ausgefranst. Die Punkte
    wandern nur nach aussen - nach innen laege der Saum hinter dem
    naechsten Ring, und der Aermel stuelpte sich um.
    """
    raus = list(punkte)
    for i, mehr in ((1, 0.016), (4, 0.020), (6, 0.010)):
        p = raus[i]
        raus[i] = Vector((p.x + seite * mehr, p.y, p.z))
    return raus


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

    def r2(x, hoch, tief, kante=2.4, dz=0.0):
        """Wie r(), aber oval: hoch ist das Mass von oben nach unten.

        Ein Unterarm ist im T-Pose, mit der Handflaeche nach unten,
        deutlich breiter von vorn nach hinten als von oben nach unten -
        da liegen die Beuger und Strecker nebeneinander. Rund gebaut
        verliert er genau das, was ihn von einem Besenstiel
        unterscheidet.
        """
        return ring_quer(Vector((x, 0, z + dz)), achse, hoch, tief, s, kante)

    x0 = seite * M.SCHULTERBREITE * 0.5
    # Der Aermel reicht bis kurz vor den Ellbogen, wie auf der Vorlage.
    x_aermel = x0 + seite * (M.OBERARM_LAENGE * 0.66)
    x_ellbogen = x0 + seite * M.OBERARM_LAENGE
    x_handgelenk = x_ellbogen + seite * M.UNTERARM_LAENGE
    # Die Hand teilt sich in Mittelhand und Finger. Der Knoechel liegt
    # etwas ueber der Haelfte - an einer Hand ist die Mittelhand laenger
    # als der laengste Finger.
    x_knoechel = x_handgelenk + seite * M.MITTELHAND_LAENGE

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
        #
        # Weit wie auf der Vorlage: der Aermel steht um den Arm herum ab,
        # am Saum anderthalbmal so dick wie der Arm darin.
        r(x0 - seite * 0.075, M.OBERARM_DICKE * 1.34, dz=-0.022),
        r(x0, M.OBERARM_DICKE * 1.56, dz=-0.018),
        r(x0 + seite * 0.070, M.OBERARM_DICKE * 1.64, dz=-0.010),
        _aermelsaum(r(x_aermel, M.OBERARM_DICKE * 1.70, dz=-0.004), seite),
        # Von hier an nackter Arm. Er war bis zum 02.12.2026 ein
        # Besenstiel: zwischen Aermelsaum und Handgelenk schwankte der
        # Durchmesser um keine zwei Millimeter, und die ganze
        # Verjuengung lag im letzten Stueck vor der Hand. Aus drei
        # Metern - die uebliche Kameraentfernung - war das eine
        # gleichmaessige Stange.
        #
        # Was einen Arm ausmacht, ist der Wechsel: Bizepsbauch, enge
        # Stelle ueber dem Gelenk, vorstehender Ellbogen, breiter
        # Unterarmbauch, duennes Handgelenk. Die Ringe stehen jetzt an
        # genau diesen fuenf Stellen, und zwischen der engsten und der
        # weitesten liegt ein Drittel.
        #
        # Dazu kantigere Querschnitte (2,7 statt 2,4): ein runder
        # Zylinder hat bei flacher Schattierung ueberall dieselbe
        # Helligkeitsfolge, erst eigene Flaechen zeigen die Form.
        r2(x_aermel - seite * 0.006, M.OBERARM_DICKE * 1.02,
           M.OBERARM_DICKE * 1.09, 2.3),              # Bizepsbauch
        r2(x_ellbogen - seite * 0.072, M.OBERARM_DICKE * 1.00,
           M.OBERARM_DICKE * 1.02, 2.3),
        r2(x_ellbogen - seite * 0.024, M.OBERARM_DICKE * 0.82,
           M.OBERARM_DICKE * 0.88, 2.3),
        r2(x_ellbogen, M.UNTERARM_DICKE * 1.20,
           M.UNTERARM_DICKE * 1.28, 2.3),             # Ellbogen
        r2(x_ellbogen + seite * 0.032, M.UNTERARM_DICKE * 1.08,
           M.UNTERARM_DICKE * 1.24, 2.3),
        r2(x_ellbogen + seite * M.UNTERARM_LAENGE * 0.46,
           M.UNTERARM_DICKE * 0.90, M.UNTERARM_DICKE * 1.02, 2.3),
        r2(x_handgelenk - seite * 0.026, M.HANDGELENK_DICKE * 0.98,
           M.HANDGELENK_DICKE * 1.22, 2.3),
        r2(x_handgelenk, M.HANDGELENK_DICKE * 0.88,
           M.HANDGELENK_DICKE * 1.14, 2.3),           # Handgelenk
        # Die Mittelhand. Sie endet am Knoechel, dort setzen die Finger
        # an; frueher lief das Rohr bis zur Fingerspitze durch und war
        # damit die ganze Hand.
        hand_ring(x_handgelenk + seite * 0.012, M.HAND_BREITE * 0.78, 0.048),
        hand_ring(x_handgelenk + seite * 0.055, M.HAND_BREITE * 0.99, 0.050),
        hand_ring(x_knoechel, M.HAND_BREITE * 1.00, 0.044),
    ]
    # Vier Baender Hemd, der Rest Haut
    baender = [hemd_mat] * 4 + [haut] * (len(ringe) - 5)

    teile = [rohr_bunt(f"Arm_{seite}", ringe, baender)]
    teile += hand(seite, x_knoechel, z, haut)
    return teile


def bein(seite):
    """Ein Bein als durchgehendes Gitter: Schritt bis Zehe."""
    s = M.SEITEN_BEIN
    x = seite * M.HUEFT_BREITE * 0.26
    shorts = material("slot_shorts", SHORTS)
    innen = material("slot_hose_innen", HOSE_INNEN)
    haut = material("slot_haut", HAUT)
    sandale = material("slot_sandale", SANDALE)

    def r(h, d, kante=2.2):
        return ring(Vector((x, 0, h)), d, d, s, kante)

    # Badeshorts fallen gerade und weit und enden knapp ueber dem Knie.
    # Unter dem Saum springt das Bein stark zurueck; an dieser Kante
    # liest man ueberhaupt erst, dass da eine Hose ist und nicht nur
    # eine andere Farbe auf dem Bein.
    def r2(h, b, t, kante=2.4, y=0.0):
        """Wie r(), aber mit eigener Breite und Tiefe.

        Ein Bein ist nicht rund. Die Wade sitzt hinten, die Kniescheibe
        vorn, und das Schienbein ist eine Kante.
        """
        return ring(Vector((x, y, h)), b, t, s, kante)

    def rs(h, d, kante=2.2):
        """Ein Ring der Shorts, einen Zentimeter nach aussen versetzt.

        Die Shorts sind weit geschnitten. Um die Beinachse gelegt,
        ueberschnitten sich die beiden Hosenbeine innen um einen
        Zentimeter; so bleibt zwischen ihnen ein Spalt.
        """
        return ring(Vector((x + seite * 0.010, 0, h)), d, d, s, kante)

    ringe = [
        rs(M.SCHRITT + 0.03, M.OBERSCHENKEL_DICKE * 1.18),
        rs(0.700, M.OBERSCHENKEL_DICKE * 1.20),
        # Der Saum: leicht ausgefranst, weit offen. Darunter geht es nicht
        # sofort in die Haut, sondern erst nach innen zum Bein - das ist
        # die Innenseite der Hose, dunkel. Hautfarben sah man von unten
        # in ein helles Rohr. Der Ring nach innen liegt fast waagerecht:
        # vier Zentimeter tiefer stand er von vorn als dunkler Streifen
        # unter dem Saum, den die Vorlage nicht hat.
        _ausgefranst(rs(M.SHORTS_UNTEN, M.OBERSCHENKEL_DICKE * 1.22),
                     0.016, saat=seite + 2.0),
        r(M.SHORTS_UNTEN - 0.020, M.OBERSCHENKEL_DICKE * 0.70),
        r2(M.KNIE + 0.024, M.KNIE_DICKE * 0.97, M.KNIE_DICKE * 1.02, 2.2),
        # Das Knie nur angedeutet: mit 12 % Vorsprung und kantigem Ring
        # sah es aus wie das Gelenk einer Puppe.
        r2(M.KNIE, M.KNIE_DICKE * 1.06, M.KNIE_DICKE * 1.04, 2.3, -0.004),
        r2(M.KNIE - 0.042, M.WADE_DICKE * 0.92, M.WADE_DICKE * 1.00, 2.2),
        # Wadenbauch: schmal von vorn, tief nach hinten, und der ganze
        # Ring sitzt hinter der Beinachse.
        r2(M.KNIE - 0.098, M.WADE_DICKE * 0.92, M.WADE_DICKE * 1.18,
           2.2, 0.012),
        r2(M.KNIE - 0.165, M.WADE_DICKE * 0.82, M.WADE_DICKE * 0.96,
           2.1, 0.006),
        r(0.200, M.KNOECHEL_DICKE * 1.10),
        r(0.150, M.KNOECHEL_DICKE * 1.00),                   # Knoechel
        r(0.085, M.KNOECHEL_DICKE * 0.96),
    ]
    baender = [shorts, shorts, innen] + [haut] * (len(ringe) - 4)

    # Streifen, Dreck und Loecher sind gemalt (figur_textur, Bereich BEIN).
    teile = [rohr_bunt(f"Bein_{seite}", ringe, baender, deckel_unten=True,
                       deckel_oben=False)]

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

    # Zehen.
    #
    # An einem Schuh braeuchte es sie nicht, an einem Flip-Flop schon:
    # der Fuss ist offen, und ein Fussruecken, der vorne glatt abbricht,
    # sieht aus wie abgeschnitten. Fuenf kleine Kloetze reichen - was
    # man liest, ist die Reihe, nicht der einzelne Zeh.
    #
    # Die grosse Zehe sitzt innen, also zur Koerpermitte hin. Bei der
    # linken Seite (x positiv) ist das das kleinere x, deshalb laeuft
    # die Reihe mit -seite nach aussen.
    zehen = [
        # Versatz nach aussen, Laenge, Breite, Hoehe
        (0.000, 0.028, 0.023, 0.019),
        (0.021, 0.026, 0.016, 0.016),
        (0.037, 0.023, 0.015, 0.015),
        (0.052, 0.019, 0.014, 0.013),
        (0.066, 0.015, 0.012, 0.011),
    ]
    x_innen = x - seite * M.FUSS_BREITE * 0.36
    for i, (ab, lang, breit, hoch) in enumerate(zehen):
        teile.append(quader(
            f"Zehe{i}_{seite}",
            Vector((x_innen + seite * (ab + breit * 0.5),
                    -0.196 - lang * 0.5, d + hoch * 0.5 + 0.002)),
            (breit, lang, hoch), haut))

    # Der Flip-Flop ist eine flache Sohle und ein Riemen, mehr nicht.
    # Mehr vertraegt der Stil auch nicht: ein runder Zehensteg aus acht
    # Ecken waere bei dieser Aufloesung ein Klotz zwischen den Zehen.
    teile.append(rohr(f"Sohle_{seite}", [
        # Etwas groesser als der Fuss, vorn ueber die Zehen hinaus: auf
        # der Vorlage sieht man die Sohle rundherum.
        fr(+0.098, d, M.FUSS_BREITE * 0.86, d * 0.5),
        fr(+0.015, d, M.FUSS_BREITE * 1.16, d * 0.5),
        fr(-0.115, d, M.FUSS_BREITE * 1.14, d * 0.5),
        fr(-0.228, d, M.FUSS_BREITE * 0.80, d * 0.5),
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
        # Fuss und Zehe, geteilt am Ballen.
        #
        # Lange gab es hier keinen Zehenknochen. Mit dem Sneaker der alten
        # Figur war das richtig: die automatische Gewichtung verteilte die
        # Schuhspitze zwischen Fuss und Zehe, beim Abrollen zogen beide in
        # verschiedene Richtungen, und der Schuh wurde zu einer Spitze.
        #
        # Mit Flip-Flops und nackten Zehen ist es umgekehrt. Mixamo hebt
        # beim Abrollen und in der Hocke die Ferse und knickt die Zehen
        # nach oben; ohne Zehenknochen kippte der ganze Fuss starr um den
        # Knoechel, und die Sohlenspitze stak beim Ducken in jedem Bild
        # 4,7 cm im Boden, beim Sprinten bis zu 7 cm. Die Gewichte setzt
        # haeuten() jetzt selbst und scharf am Ballen, nicht automatisch -
        # damit gibt es die Spitze von damals nicht.
        #
        # Der Fussknochen behaelt seine Richtung und endet nur frueher, am
        # Ballen. Seine Lage im Avatar bleibt damit dieselbe.
        fuss_kopf = Vector((bx, 0, M.KNOECHEL))
        fuss_ende = Vector((bx, -M.FUSS_LAENGE * 0.80, 0.030))
        ballen = fuss_kopf.lerp(fuss_ende, (-BALLEN_Y) / (M.FUSS_LAENGE * 0.80))
        knochen(f"{kuerzel}Foot", tuple(fuss_kopf), tuple(ballen),
                f"{kuerzel}LowerLeg", True)
        knochen(f"{kuerzel}Toes", tuple(ballen), (bx, -0.215, 0.022),
                f"{kuerzel}Foot", True)

    # --- Federknochen fuer das offene Hemd. Sie gehoeren nicht zum
    # Humanoid; Unity laesst sie in Ruhe, und RioFigurFeder schwingt sie
    # zur Laufzeit nach. Siehe FEDER_HEMD und _gewichte_hemd.
    for name, kopf, ende in FEDER_HEMD:
        knochen(name, kopf, ende, "Hips")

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

    # Der Atlas: erst malen, dann jedem Teil seine UVs geben. Das muss vor
    # dem Verbinden geschehen, solange noch bekannt ist, ob eine rote
    # Flaeche zum Aermel oder zum Hemdrumpf gehoert.
    normalen_nach_aussen(teile)
    bild = T.malen(ZIEL)
    T.umstellen(teile, bild)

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
    "Becken": "rumpf", "Oberkoerper": "rumpf", "Hemd": "hemd",
    "Hals": "kopf", "Kopf": "kopf", "Nase": "kopf",
    "Kragen": "rumpf",
    "Ohr_1": "kopf", "Ohr_-1": "kopf",
    "Arm_1": "arm_L", "Arm_-1": "arm_R",
    "Bein_1": "bein_L", "Bein_-1": "bein_R",
    "Fuss_1": "fuss_L", "Fuss_-1": "fuss_R",
    "Sohle_1": "fuss_L", "Sohle_-1": "fuss_R",
    "Riemen_1": "fuss_L", "Riemen_-1": "fuss_R",
    "Steg_1": "fuss_L", "Steg_-1": "fuss_R",
}

# Finger und Daumen haengen alle am Handknochen. Die Eintraege werden
# erzeugt und nicht abgetippt: die Liste der Finger steht schon oben,
# und zwei Listen, die dasselbe sagen, laufen frueher oder spaeter
# auseinander.
for _name in [f[0] for f in FINGER] + ["Daumen"]:
    ZUORDNUNG[f"{_name}_1"] = "hand_L"
    ZUORDNUNG[f"{_name}_-1"] = "hand_R"

# Dasselbe fuer die Zehen am Fussknochen.
for _i in range(5):
    ZUORDNUNG[f"Zehe{_i}_1"] = "fuss_L"
    ZUORDNUNG[f"Zehe{_i}_-1"] = "fuss_R"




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


# Wo der Fuss in Fuss und Zehe geteilt wird: der Ballen, 13,5 cm vor dem
# Knoechel. Dazu die halbe Breite des Uebergangs - schmal, weil eine
# Sohle am Ballen knickt und nicht ueber die ganze Laenge.
BALLEN_Y = -0.135
BALLEN_UEBERGANG = 0.012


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


# Das Hemd schwingt nach - aber nur unten, wo es lose haengt.
#
# Drei Knochen: die beiden Vorderteile links und rechts der Oeffnung und
# der Ruecken. Sie haengen am Becken, nicht an der Brust. Der Saum folgt
# heute schon ganz dem Becken (_gewichte_rumpf), und solange die Federn
# ruhen, bleibt das genau so: ein Federknochen ohne Ausschlag bewegt sich
# wie sein Elternknochen. Erst wenn RioFigurFeder ihn auslenkt, schwingt
# der Stoff.
#
# Oberhalb von FEDER_OBEN schwingt nichts. Darueber liegt das Hemd an
# Brust und Schultern an, und ein Ausschlag dort saehe aus, als rutsche
# es von der Figur.
FEDER_OBEN = M.TAILLE + 0.085
FEDER_HEMD = (
    ("HemdLinks", (0.100, -0.125, FEDER_OBEN + 0.040), (0.100, -0.135, M.HEMD_UNTEN)),
    ("HemdRechts", (-0.100, -0.125, FEDER_OBEN + 0.040), (-0.100, -0.135, M.HEMD_UNTEN)),
    ("HemdHinten", (0.000, 0.125, FEDER_OBEN + 0.040), (0.000, 0.135, M.HEMD_UNTEN)),
)


def _gewichte_hemd(co):
    """Wie der Rumpf, und unten zusaetzlich an den Federknochen.

    Der Anteil der Feder waechst von FEDER_OBEN bis zum Saum auf 90
    Prozent. Ringsum: vorn je nach Seite links oder rechts, hinten der
    Ruecken, an den Flanken wenig von beiden - dort reibt der Stoff am
    Arm und soll ruhig bleiben.
    """
    w = _gewichte_rumpf(co)
    f = _band(FEDER_OBEN - co.z, 0.0, FEDER_OBEN - M.HEMD_UNTEN) * 0.9
    if f <= 0.0:
        return w
    # 0 Grad vorn in der Mitte, 90 an der linken Flanke, 180 hinten
    winkel = abs(math.degrees(math.atan2(co.x, -co.y)))
    vorn = 1.0 - _band(winkel, 75.0, 115.0)
    hinten = _band(winkel, 115.0, 150.0)
    rest = 1.0 - f * (vorn + hinten)
    aus = {k: v * rest for k, v in w.items()}
    if vorn > 0.0:
        aus["HemdLinks" if co.x > 0.0 else "HemdRechts"] = f * vorn
    if hinten > 0.0:
        aus["HemdHinten"] = f * hinten
    return aus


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
        elif teil == "hemd":
            w = _gewichte_hemd(v.co)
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
            # Fuss, Zehen und Flip-Flop: hinter dem Ballen am Fuss, davor an
            # der Zehe, dazwischen ein kurzer weicher Uebergang. Vorne ist -y.
            k = "Left" if teil.endswith("L") else "Right"
            zehe = _band(-v.co.y, -BALLEN_Y - BALLEN_UEBERGANG,
                         -BALLEN_Y + BALLEN_UEBERGANG)
            w = {k + "Foot": 1.0 - zehe, k + "Toes": zehe}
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
