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

import random

import bmesh
import bpy
from mathutils import Vector

import figur_bauen as B
import figur_masse as M
import figur_textur as T

HAAR_SCHWARZ = (0.055, 0.045, 0.040)
HAAR_BRAUN = (0.20, 0.14, 0.11)

# Wie weit das Haar ueber der Kopfhaut sitzt. Zu wenig und die Flaechen
# flackern gegeneinander, zu viel und es schwebt wie ein Helm.
LUFT = 1.055


# Die Hoehen im Gesicht, von der Kinnspitze bis zum Scheitel. Ein Kopf von
# 24 cm teilt sich ungefaehr so auf - das ist der Grund, warum die erste
# Fassung falsch aussah: der Haaransatz lag dort auf 1,672 m und damit
# genau auf Augenhoehe.
# Die Hoehen im Gesicht stehen in figur_bauen; hier standen sie noch
# einmal abgeschrieben, und nach einer Aenderung dort wichen sie ab.
MUND       = B.MUND            # 1,605
NASENBASIS = B.NASENBASIS      # 1,632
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


def _kraus(ringe, staerke=0.011, hoehe=0.008, saat=0.0, abwaerts=0.0):
    """Macht glatte Haarringe unregelmaessig.

    Ohne das ist eine Frisur ein Rohr. Im Spiel sah die Wuschelfrisur
    deshalb aus wie ein Helm: eine glatte Kappe, von der an den Seiten
    gerade Flaechen herunterhingen. Haar ist nicht glatt, und bei
    flacher Schattierung ist genau die unruhige Silhouette das, was man
    als Locken liest - nicht die Farbe.

    Jeder Punkt wird um einen festen Betrag nach aussen oder innen und
    in der Hoehe versetzt. Fest, nicht zufaellig: die Figur muss bei
    jedem Lauf dieselbe werden, sonst ist jeder Export ein anderes
    Modell und keine Aenderung mehr nachvollziehbar. Die Zahlen kommen
    aus dem gebrochenen Anteil eines grossen Sinus - der alte Trick aus
    der Shaderprogrammierung, der ohne Zustand auskommt.

    staerke ist der Ausschlag nach aussen, hoehe der nach oben. Beide
    muessen deutlich kleiner bleiben als der Abstand zwischen zwei
    Ringen, sonst ueberholt ein Ring den naechsten und die Kappe
    stuelpt sich um.

    abwaerts verschiebt den Hoehenausschlag nach unten: bei 0,5 geht es
    nur noch nach unten, nie nach oben. Das ist fuer den untersten Ring
    gedacht. Ein ausgefranster Haaransatz ist das halbe Erkennungs-
    zeichen einer Wuschelfrisur, aber nach oben darf dieser Ring nicht
    wandern - dort liegt schon der naechste, und ein Ring, der den
    naechsten ueberholt, stuelpt die Kappe um.
    """
    def wirr(a, b):
        h = math.sin(a * 12.9898 + b * 78.233 + saat * 37.719) * 43758.5453
        return h - math.floor(h)                       # fest zwischen 0 und 1

    raus = []
    for k, r in enumerate(ringe):
        mitte = Vector((0, 0, 0))
        for pkt in r:
            mitte += pkt
        mitte /= len(r)

        neu = []
        for i, pkt in enumerate(r):
            nach_aussen = pkt - mitte
            nach_aussen.z = 0.0
            if nach_aussen.length > 1e-9:
                nach_aussen.normalize()
            # Nach aussen mehr als nach innen: Locken stehen ab, sie
            # graben sich nicht in den Kopf.
            auss = (wirr(i, k) - 0.32) * staerke
            hoch = (wirr(i + 101, k + 7) - 0.5 - abwaerts) * hoehe
            neu.append(pkt + nach_aussen * auss + Vector((0, 0, hoch)))
        raus.append(neu)
    return raus


def _steigend(name, ringe):
    """Wirft, wenn ein Ring den naechsten ueberholt.

    rohr() verbindet Punkt i eines Rings mit Punkt i des naechsten.
    Liegt dabei irgendwo der untere Punkt hoeher als der obere, ist die
    Flaeche zwischen ihnen verdreht: die Kappe stuelpt sich um und auf
    dem Kopf steht ein Kasten. Zweimal passiert, beide Male erst im
    Bild gesehen - mit Krause sind die Abstaende zu klein, um das noch
    im Kopf nachzurechnen.
    """
    for k, (unten, oben) in enumerate(zip(ringe, ringe[1:])):
        for i, (a, b) in enumerate(zip(unten, oben)):
            if b.z <= a.z:
                raise ValueError(
                    f"{name}: Ring {k + 1} Punkt {i} liegt auf {b.z:.4f} m "
                    f"und damit nicht ueber Ring {k} auf {a.z:.4f} m")
    return ringe


# Die Kopfhaut als Ellipsoid, auf dem die Straehnen wurzeln. Leicht
# groesser als der Schaedel: oben 5 mm ueber dem Scheitel, an der Stirn
# auf Hoehe des Ponys knapp 4 mm vor der Haut.
KOPF_MITTE = Vector((0.0, 0.012, 1.700))
# Nicht die Kopfhaut, sondern die Aussenseite der Haarmasse: die Kappe
# darunter steht oben gut einen Zentimeter ab. Auf der Haut gewurzelt
# lagen die Straehnen flach am Kopf, und die Frisur war eine Buerste.
KOPF_RADIEN = (0.099, 0.116, 0.123)


def _kopfpunkt(azimut, hoehe):
    """Punkt auf der Kopfhaut, ihre Normale und die beiden Richtungen.

    azimut in Grad: 0 vorne (-Y), 90 links (+X), 180 hinten.
    hoehe in Grad: 0 am Aequator des Ellipsoids, 90 auf dem Scheitel.
    Zurueck kommen der Punkt, die Normale, die Richtung "an der Kopfhaut
    abwaerts" und die Richtung "um den Kopf herum".
    """
    a, b, c = KOPF_RADIEN
    fa, fh = math.radians(azimut), math.radians(hoehe)
    ca, sa = math.cos(fa), math.sin(fa)
    ch, sh = math.cos(fh), math.sin(fh)
    p = KOPF_MITTE + Vector((a * ch * sa, -b * ch * ca, c * sh))
    d = p - KOPF_MITTE
    normale = Vector((d.x / a ** 2, d.y / b ** 2, d.z / c ** 2)).normalized()
    ab = Vector((a * sh * sa, -b * sh * ca, -c * ch)).normalized()
    herum = Vector((a * ca, b * sa, 0.0))
    if herum.length < 1e-9:
        herum = Vector((1.0, 0.0, 0.0))
    herum.normalize()
    return p, normale, ab, herum


def _straehne(name, azimut, hoehe, laenge, breite, dicke, mat,
              schwung=0.0, abstehen=0.0, kringel=0.0):
    """Eine Haarstraehne: flach, am Kopf entlang gebogen, spitz auslaufend.

    Sie waechst bei (azimut, hoehe) aus der Haarmasse und laeuft auf ihr
    entlang nach unten, um schwung Grad zur Seite gedreht. Erst gegen das
    Ende hebt sie ab (abstehen) und biegt zur Seite (kringel). Genau so
    steht welliges Haar auf der Vorlage: am Kopf glatt, an den Spitzen
    Zacken.

    Dass die Straehne dem Kopf folgt und nicht geradeaus geht, ist der
    Unterschied zwischen Pony und Schirmmuetze. Als gerade Strecke stand
    ein Pony vom Ansatz aus vier Zentimeter vor der Stirn in die Luft;
    von vorn sah man ihn verkuerzt, und die Stirn war kahl.

    Querschnitt ist eine flache Raute, oben mit Grat, unten flacher.
    Der Grat faengt das Licht, und eine Lage aus vielen solchen
    Straehnen liest sich bei flacher Schattierung als Haar - eine glatte
    Kappe las sich als Helm, Kugeln als Beeren.
    """
    a_, b_, c_ = KOPF_RADIEN
    spanne = math.degrees(laenge / ((a_ + b_ + c_) / 3.0))
    sw = math.radians(schwung)
    mitte_h = math.radians(hoehe - math.cos(sw) * spanne * 0.5)
    seit = math.sin(sw) * spanne / max(0.35, math.cos(mitte_h))

    def auf_masse(t):
        p, n, _ab, _herum = _kopfpunkt(azimut + seit * t,
                                       hoehe - math.cos(sw) * spanne * t)
        return p, n

    def ort(t):
        p, n = auf_masse(t)
        # Abstehen mit der dritten Potenz: die Straehne liegt zwei Drittel
        # ihrer Laenge an und biegt erst am Ende ab. Mit dem Quadrat stand
        # sie von der Wurzel an schraeg ab, und der Kopf wurde ein Igel.
        p = p + n * (abstehen * laenge * t * t * t)
        return p, n

    def rahmen(t):
        p, n = ort(t)
        vor, _ = ort(min(1.0, t + 0.04))
        zur, _ = ort(max(0.0, t - 0.04))
        richtung = (vor - zur).normalized()
        quer = richtung.cross(n).normalized()
        oben = quer.cross(richtung).normalized()
        return p + quer * (kringel * laenge * t * t), quer, oben

    stufen = ((0.0, 1.00, 1.00), (0.34, 0.97, 0.92),
              (0.66, 0.86, 0.76), (0.88, 0.56, 0.50))
    verts = []
    for t, fb, fd in stufen:
        p, quer, oben = rahmen(t)
        hb, hd = breite * fb * 0.5, dicke * fd * 0.5
        verts += [p + quer * hb, p + oben * hd, p - quer * hb,
                  p - oben * hd * 0.35]
    spitze, _q, _o = rahmen(1.0)
    verts.append(spitze)
    letzte = 4 * (len(stufen) - 1)
    faces = [[0, 1, 2, 3]]
    for k in range(len(stufen) - 1):
        a, b = 4 * k, 4 * (k + 1)
        for i in range(4):
            j = (i + 1) % 4
            faces.append([a + i, b + i, b + j, a + j])
    for i in range(4):
        j = (i + 1) % 4
        faces.append([letzte + j, letzte + i, letzte + 4])
    obj = B.gitter(name, verts, faces, mat)

    # Die Straehne ist geschlossen, also kann bmesh die Normalen selbst
    # nach aussen drehen. In Unity werden Rueckseiten nicht gezeichnet;
    # eine falsch gewickelte Straehne waere schlicht nicht da.
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    return obj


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
    """Wuschelige, wellige braune Haare - wie auf dem Charakterblatt.

    Auf der Vorlage: dichtes, welliges Haar mittlerer Laenge, oben voll,
    vorne ein Pony aus ein paar Straehnen bis knapp ueber die Brauen,
    an den Seiten ueber die Ohren abstehend, hinten zackig im Nacken.
    Der Umriss ist der Punkt: aus jeder Richtung eine Reihe spitzer,
    leicht nach aussen gebogener Enden.

    Gebaut als duenne Kappe, die nur die Kopfhaut deckt, und darauf
    gut dreissig einzelne Straehnen. Vorher waren es Kugeln auf einer
    Kappe - aus der Naehe Beeren, und braun war es auch nicht.

    Die Straehnen sind fest verteilt, nicht zufaellig im Sinne von
    jedes Mal anders: dieselbe Saat gibt dieselbe Frisur.
    """
    k, t = M.KOPF_BREITE, M.KOPF_TIEFE
    s = 12
    dunkel = B.material("slot_haar_dunkel", HAAR_BRAUN)
    hell = B.material("slot_haar_hell", HAAR_BRAUN)

    # Die Kappe. Sie liegt eng an und deckt nur die Haut; was man von
    # ihr sieht, ist der dunkle Grund zwischen den Straehnen.
    ansatz = [
        # Vorne 1,745 m, also unter dem naechsten Ring (1,756), hinten
        # 1,575 m im Nacken. Mehr Neigung bei gleicher Hoehe hob den
        # Ansatz vorne ueber den naechsten Ring - _steigend hat es
        # abgefangen.
        _kopfring(HAARANSATZ - 0.070, k * 1.015, t * 1.015, -0.002,
                  seiten=s, luft=1.060, neigung=0.085),
    ]
    kappe = [
        _kopfring(HAARANSATZ + 0.026, k * 1.00, t * 0.99, 0.010,
                  seiten=s, luft=1.110),
        _kopfring(M.SCHEITEL - 0.020, k * 0.92, t * 0.90, 0.014,
                  seiten=s, luft=1.140),
        _kopfring(M.SCHEITEL + 0.004, k * 0.76, t * 0.74, 0.017,
                  seiten=s, luft=1.130),
        _kopfring(M.SCHEITEL + 0.020, k * 0.50, t * 0.48, 0.018,
                  seiten=s, luft=1.080),
    ]
    ringe = _kraus(ansatz, staerke=0.004, hoehe=0.005, saat=3.0,
                   abwaerts=0.5)
    ringe += _kraus(kappe, staerke=0.004, hoehe=0.004)
    _steigend("Haar_Wuschel", ringe)
    # Die Kappe in der normalen Haarfarbe: wo sie zwischen den Straehnen
    # durchscheint, stand sie dunkler als grauer Fleck im Nacken.
    teile = [B.rohr("Haar_Wuschel", ringe, mat, deckel_unten=False)]

    zufall = random.Random(22)

    def z(a, b):
        return zufall.uniform(a, b)

    # Je Straehne: azimut, hoehe, laenge, breite, dicke, schwung,
    # abstehen, kringel. Die Masse kommt aus der Kappe, der Umriss aus
    # den Spitzen - deshalb stehen die Spitzen an den Seiten und hinten
    # weit ab, oben etwas, am Pony kaum.
    straehnen = []
    # Pony: ein paar Locken in die Stirn, nach rechts gestrichen, bis
    # knapp ueber die Brauen. Dazwischen bleibt Stirn frei.
    for az in (-40, -20, -2, 17, 36):
        straehnen.append((az + z(-4, 4), z(46, 52), z(0.080, 0.094),
                          z(0.060, 0.070), z(0.022, 0.028),
                          z(-26, -10), z(0.04, 0.10), z(-0.20, 0.20)))
    # Oberkopf, zwei Kraenze vom Wirbel nach aussen, Spitzen hoch
    for az in (0, 60, 120, 180, 240, 300):
        straehnen.append((az + z(-10, 10), z(76, 82), z(0.090, 0.110),
                          z(0.064, 0.076), z(0.028, 0.034),
                          z(-15, 15), z(0.14, 0.24), z(-0.18, 0.18)))
    for az in (22, 67, 112, 157, 202, 247, 292, 337):
        straehnen.append((az + z(-8, 8), z(58, 66), z(0.088, 0.104),
                          z(0.060, 0.070), z(0.026, 0.032),
                          z(-15, 15), z(0.18, 0.28), z(-0.20, 0.20)))
    # Schlaefen: vor dem Ohr herunter, sonst blieb dort eine kahle Ecke
    for az in (40, -40):
        straehnen.append((az + z(-3, 3), z(30, 36), z(0.078, 0.088),
                          z(0.050, 0.058), z(0.022, 0.026),
                          z(-6, 6), z(0.10, 0.18), z(-0.10, 0.10)))
    # Seiten: ueber den Ohren, Spitzen weit nach aussen - auf der Vorlage
    # ist der Schopf hier fast doppelt so breit wie das Gesicht.
    for az in (58, 80, 102, 124, -58, -80, -102, -124):
        straehnen.append((az + z(-5, 5), z(30, 40), z(0.086, 0.102),
                          z(0.056, 0.066), z(0.026, 0.032),
                          z(-12, 12), z(0.48, 0.62), z(-0.22, 0.22)))
    # Hinterkopf oben
    for az in (145, 170, 195, 220):
        straehnen.append((az + z(-6, 6), z(36, 44), z(0.090, 0.104),
                          z(0.060, 0.070), z(0.026, 0.032),
                          z(-14, 14), z(0.18, 0.26), z(-0.18, 0.18)))
    # Hinterkopf unten bis in den Nacken, unten zackig
    for az in (132, 154, 176, 198, 220, 242):
        straehnen.append((az + z(-5, 5), z(10, 18), z(0.078, 0.092),
                          z(0.054, 0.064), z(0.024, 0.030),
                          z(-14, 14), z(0.14, 0.22), z(-0.18, 0.18)))
    for az in (140, 160, 182, 204, 224):
        straehnen.append((az + z(-5, 5), z(-12, -6), z(0.060, 0.072),
                          z(0.050, 0.058), z(0.020, 0.024),
                          z(-10, 10), z(0.06, 0.12), z(-0.12, 0.12)))

    for nr, (az, h, laenge, breite, dicke, schwung, ab, kr) in enumerate(straehnen):
        mat_s = hell if nr % 3 == 1 else (dunkel if nr % 5 == 3 else mat)
        teile.append(_straehne(f"Straehne{nr}", az, h, laenge, breite, dicke,
                               mat_s, schwung, ab, kr))
    return teile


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
        # Dasselbe eine Material wie der Koerper, mit UVs in die
        # einfarbigen Haarfelder des Atlas.
        B.normalen_nach_aussen([obj])
        T.umstellen([obj])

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
