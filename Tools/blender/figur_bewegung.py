"""Eigene Animationen der Spielfigur, Bild fuer Bild gerechnet.

Abgeloest werden die Mixamo-Clips. Die waren fuer Mixamos Testfigur
gemacht und passten auf unsere nie ganz: andere Beinlaengen, keine
Zehenknochen, weite Kleidung. Hier entsteht jede Animation fuer genau
dieses Skelett.

Der Unterschied zur ersten Fassung aus Blender (figur_animationen.py,
Haltungen von Hand in Weltwinkeln) ist das Rechnen statt Posieren:

- Die Beine laufen ueber IK. Gegeben ist, wo der Knoechel stehen soll,
  gerechnet werden Ober- und Unterschenkel. Ein Fuss, der auf dem Boden
  steht, steht damit wirklich still auf dem Boden und gleitet nicht.
- Der Fuss rollt ab: Ferse auf, flach, Ferse hoch und ueber den Ballen
  weg. Der Zehenknochen bleibt dabei flach auf dem Boden.
- Die Huefte ist so hoch, wie die Beine reichen. Sie sinkt von selbst,
  wenn beide Fuesse weit auseinander stehen, und steigt ueber dem
  Standbein - das Pendeln eines echten Gangs, ohne dass es eine Zahl
  dafuer gibt.
- Jedes Bild wird einzeln gerechnet und geschluesselt, 60 je Sekunde.
  Kein Zwischenraum, in dem Unity raten muss.

Achsen wie ueberall: Z oben, die Figur schaut nach -Y, links ist +X.
Alle Drehungen hier sind Drehungen im Raum, angewandt auf die Ruhelage
des Knochens. "Rx(10)" am Becken heisst: Becken 10 Grad nach vorn
gekippt, egal wie der Knochen selbst liegt.
"""
import math

from mathutils import Matrix, Quaternion, Vector

import figur_masse as M

FPS = 60

VORN = Vector((0.0, -1.0, 0.0))
OBEN = Vector((0.0, 0.0, 1.0))

# Fussgeometrie, gemessen an Sohle und Skelett: wie weit vor dem Knoechel
# der Ballen auf dem Boden steht und wie weit dahinter die Ferse.
BALLEN_VOR = 0.135
FERSE_HINTER = 0.088
KNOECHEL_HOCH = M.KNOECHEL

# Hoehe des Gelenks zwischen Fuss und Zehe ueber dem Boden, so wie es
# figur_bauen.skelett() setzt: auf der Linie vom Knoechel zum Fussende
# (80 % der Fusslaenge, 3 cm hoch), BALLEN_VOR vor dem Knoechel. 4,45 cm.
BALLEN_HOCH = M.KNOECHEL + (0.030 - M.KNOECHEL) * BALLEN_VOR / (M.FUSS_LAENGE * 0.80)

# Waffe: wohin der Lauf in der Ruhelage der Hand zeigt (figur_waffen).
LAUF_RUHE = Vector((-0.8812, 0.1312, 0.4542))
OBEN_RUHE = Vector((-0.1679, -0.9849, -0.0412))


# ======================================================================
# Kleinwerkzeug
# ======================================================================

def glatt(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3.0 - 2.0 * t)


def ruck(t):
    """Minimaler Ruck: weicher als glatt, Anfang und Ende ohne Beschleunigung."""
    t = min(1.0, max(0.0, t))
    return t * t * t * (t * (6.0 * t - 15.0) + 10.0)


def mischen(a, b, t):
    return a + (b - a) * t


def hermite(p0, v0, p1, v1, s, dauer):
    s2, s3 = s * s, s * s * s
    return ((2 * s3 - 3 * s2 + 1) * p0 + (s3 - 2 * s2 + s) * dauer * v0
            + (-2 * s3 + 3 * s2) * p1 + (s3 - s2) * dauer * v1)


def rx(grad):
    return Quaternion((1, 0, 0), math.radians(grad))


def ry(grad):
    return Quaternion((0, 1, 0), math.radians(grad))


def rz(grad):
    return Quaternion((0, 0, 1), math.radians(grad))


def welt(gieren=0.0, nicken=0.0, rollen=0.0):
    """Drehung im Raum: gieren um Z (positiv nach links), nicken um X
    (positiv nach vorn geneigt), rollen um Y (positiv nach links geneigt)."""
    return rz(gieren) @ rx(nicken) @ ry(rollen)


def _rahmen(richtung, vorn):
    y = richtung.normalized()
    v = vorn - y * vorn.dot(y)
    if v.length < 1e-6:
        v = Vector((0.0, 0.0, 1.0)) - y * y.z
        if v.length < 1e-6:
            v = Vector((1.0, 0.0, 0.0))
    v.normalize()
    x = y.cross(v)
    return Matrix((x, y, v)).transposed()


def drehung_zwischen(rest_richtung, rest_vorn, neu_richtung, neu_vorn):
    """Die Raumdrehung, die einen Knochen aus seiner Ruhelage so stellt,
    dass er nach neu_richtung zeigt und seine Vorderseite nach neu_vorn.

    Die Vorderseite ist bei Knie und Ellbogen die Seite, zu der das Gelenk
    einknickt beziehungsweise hervorsteht. Ueber sie ist die Verdrehung um
    den Knochen festgelegt - ohne sie liesse sich ein Bein beliebig um
    seine eigene Achse drehen, und die Haut am Knie verdrillte sich.
    """
    a = _rahmen(rest_richtung, rest_vorn)
    b = _rahmen(neu_richtung, neu_vorn)
    return (b @ a.transposed()).to_quaternion()


def quat_aus_paaren(a1, a2, b1, b2):
    """Die Drehung, die a1 nach b1 bringt und a2 dabei moeglichst nach b2."""
    def rahmen(x, y):
        x = x.normalized()
        y = (y - x * y.dot(x)).normalized()
        return Matrix((x, y, x.cross(y))).transposed()
    return (rahmen(b1, b2) @ rahmen(a1, a2).transposed()).to_quaternion()


# ======================================================================
# Das Skelett
# ======================================================================

class Skelett:
    """Ruhelage und Posieren in Armatur-Koordinaten.

    Gestellt wird, indem fuer jeden Knochen seine Lage im Raum gerechnet
    wird, von der Wurzel her. Daraus faellt seine Drehung gegenueber dem
    Elternknochen heraus. Das ist umstaendlicher als Drehungen direkt zu
    setzen, aber es ist der einzige Weg, auf dem man IK und
    "Kopf schaut geradeaus" sauber in dieselbe Pose bekommt.
    """

    def __init__(self, arm_obj):
        self.obj = arm_obj
        self.ruhe = {b.name: b.matrix_local.copy() for b in arm_obj.data.bones}
        self.eltern = {b.name: (b.parent.name if b.parent else None)
                       for b in arm_obj.data.bones}
        self.relativ = {}
        for n, e in self.eltern.items():
            if e is not None:
                self.relativ[n] = self.ruhe[e].inverted() @ self.ruhe[n]
        reihe = []
        offen = [n for n, e in self.eltern.items() if e is None]
        while offen:
            n = offen.pop(0)
            reihe.append(n)
            offen += [k for k, e in self.eltern.items() if e == n]
        self.reihe = reihe

        def kopf(n):
            return self.ruhe[n].translation.copy()

        self.kopf_ruhe = {n: kopf(n) for n in self.ruhe}
        self.bein = {}
        for k in ("Left", "Right"):
            h, kn, a = kopf(k + "UpperLeg"), kopf(k + "LowerLeg"), kopf(k + "Foot")
            self.bein[k] = (h, kn, a, (kn - h).length, (a - kn).length)
        self.arm = {}
        for k in ("Left", "Right"):
            s, e, w = kopf(k + "UpperArm"), kopf(k + "LowerArm"), kopf(k + "Hand")
            self.arm[k] = (s, e, w, (e - s).length, (w - e).length)

    def drehung_ruhe(self, n):
        return self.ruhe[n].to_3x3()

    # ------------------------------------------------------------------
    def stellen(self, pose):
        """Setzt eine Pose auf die Knochen (Raum-Drehungen je Knochen)."""
        q = {}
        lage = {}
        for n in self.reihe:
            e = self.eltern[n]
            if e is None:
                kopf = self.kopf_ruhe[n] + pose.get("becken_pos", Vector())
            else:
                kopf = (lage[e] @ self.relativ[n]).translation
            if n in pose["q"]:
                qn = pose["q"][n]
            else:
                qn = q[e] if e is not None else Quaternion()
            q[n] = qn
            m = qn.to_matrix() @ self.drehung_ruhe(n)
            lage[n] = Matrix.Translation(kopf) @ m.to_4x4()

        for n in self.reihe:
            pb = self.obj.pose.bones[n]
            e = self.eltern[n]
            if e is None:
                basis = self.ruhe[n].inverted() @ lage[n]
            else:
                basis = self.relativ[n].inverted() @ lage[e].inverted() @ lage[n]
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = basis.to_quaternion()
            if e is None:
                pb.location = basis.translation
        return lage

    # ------------------------------------------------------------------
    def kopf_im_raum(self, pose, ziel):
        """Wo der Kopf (Anfang) eines Knochens landet, solange nur die
        Knochen oberhalb von ihm gestellt sind. Fuer IK: Hueft- und
        Schultergelenk haengen am Becken beziehungsweise an der Brust."""
        kette = []
        n = ziel
        while n is not None:
            kette.append(n)
            n = self.eltern[n]
        kette.reverse()
        lage = None
        q_vor = Quaternion()
        for n in kette:
            e = self.eltern[n]
            if e is None:
                kopf = self.kopf_ruhe[n] + pose.get("becken_pos", Vector())
            else:
                kopf = (lage @ self.relativ[n]).translation
            if n == ziel:
                return kopf
            qn = pose["q"].get(n, q_vor)
            q_vor = qn
            lage = Matrix.Translation(kopf) @ (qn.to_matrix() @ self.drehung_ruhe(n)).to_4x4()
        return None


# ======================================================================
# Glieder
# ======================================================================

def _zwei_glieder(start, ziel, l1, l2, gelenk_seite):
    """Analytische IK mit zwei Gliedern. Liefert die Gelenkposition und das
    tatsaechlich erreichte Ziel (gekuerzt, falls zu weit)."""
    d = ziel - start
    dist = d.length
    reich = (l1 + l2) * 0.9995
    if dist > reich:
        d = d * (reich / dist)
        dist = reich
    dist = max(dist, abs(l1 - l2) + 1e-4)
    dn = d.normalized()
    a = (l1 * l1 - l2 * l2 + dist * dist) / (2.0 * dist)
    h = math.sqrt(max(0.0, l1 * l1 - a * a))
    p = gelenk_seite - dn * gelenk_seite.dot(dn)
    if p.length < 1e-6:
        p = Vector((0, -1, 0)) - dn * (-dn.y)
    p.normalize()
    return start + dn * a + p * h, start + d, p


def bein_stellen(sk, pose, seite, knoechel, nicken=0.0, gieren=0.0, zehe=0.0, knie=None):
    """Ein Bein per IK. knoechel: Ziel im Raum. nicken > 0: Zehen hoch.
    zehe > 0: Zehen gegenueber dem Fuss nach oben geknickt."""
    k = "Left" if seite > 0 else "Right"
    hr, kr, ar, l1, l2 = sk.bein[k]
    huefte = sk.kopf_im_raum(pose, k + "UpperLeg")
    fuss_q = rz(gieren) @ rx(-nicken)
    if knie is None:
        knie = fuss_q @ VORN + Vector((seite * 0.12, 0, 0))
    knie_pos, erreicht, p = _zwei_glieder(huefte, knoechel, l1, l2, knie)
    pose["q"][k + "UpperLeg"] = drehung_zwischen(kr - hr, VORN, knie_pos - huefte, p)
    pose["q"][k + "LowerLeg"] = drehung_zwischen(ar - kr, VORN, erreicht - knie_pos, p)
    pose["q"][k + "Foot"] = fuss_q
    pose["q"][k + "Toes"] = fuss_q @ rx(-zehe)
    return (erreicht - knoechel).length


def _arm_kette(sk, pose, seite, schulter, ell, hand_pos, hand_q, beuge_vorn):
    k = "Left" if seite > 0 else "Right"
    sr, er, wr, l1, l2 = sk.arm[k]
    pose["q"][k + "UpperArm"] = drehung_zwischen(er - sr, VORN, ell - schulter, beuge_vorn)
    unterarm = hand_pos - ell
    vorn2 = hand_q @ VORN
    pose["q"][k + "LowerArm"] = drehung_zwischen(wr - er, VORN, unterarm, vorn2)
    pose["q"][k + "Hand"] = hand_q


def arm_haengen(sk, pose, seite, schwung, abspreizen, ellbogen, beuge=8.0, koerper=None):
    """Ein Arm aus Winkeln: schwung > 0 nach vorn, abspreizen > 0 vom Koerper
    weg, ellbogen = Beugung. koerper: Drehung des Oberkoerpers, in dessen
    Bezug die Winkel gelten."""
    k = "Left" if seite > 0 else "Right"
    sr, er, wr, l1, l2 = sk.arm[k]
    koerper = koerper or Quaternion()
    schulter = sk.kopf_im_raum(pose, k + "UpperArm")
    unten = koerper @ Vector((0, 0, -1))
    vor = koerper @ VORN
    aus = koerper @ Vector((seite, 0, 0))
    a, b = math.radians(schwung), math.radians(abspreizen)
    u = (unten * (math.cos(a) * math.cos(b)) + vor * (math.sin(a) * math.cos(b))
         + aus * math.sin(b)).normalized()
    # Die Beugung geht nach vorn und leicht zur Koerpermitte - so haengen
    # Haende vor den Oberschenkeln und nicht daneben.
    innen = vor - aus * 0.18
    c = (innen - u * innen.dot(u)).normalized()
    g = math.radians(ellbogen)
    w = u * math.cos(g) + c * math.sin(g)
    ell = schulter + u * l1
    hand = ell + w * l2
    c2 = c * math.cos(g) - u * math.sin(g)
    # Hand: wie der Unterarm, leicht abgeknickt, Handflaeche zum Bein
    unter_q = drehung_zwischen(wr - er, VORN, w, c2)
    knick = Quaternion(w.cross(c2).normalized(), math.radians(beuge))
    hand_q = knick @ unter_q
    pose["q"][k + "UpperArm"] = drehung_zwischen(er - sr, VORN, u, c)
    pose["q"][k + "LowerArm"] = unter_q
    pose["q"][k + "Hand"] = hand_q
    return hand


def arm_greifen(sk, pose, seite, hand_ziel, hand_q, ellbogen_seite):
    """Ein Arm per IK: das Handgelenk an hand_ziel, die Hand gedreht nach
    hand_q. ellbogen_seite: wohin der Ellbogen herausstehen soll."""
    k = "Left" if seite > 0 else "Right"
    sr, er, wr, l1, l2 = sk.arm[k]
    schulter = sk.kopf_im_raum(pose, k + "UpperArm")
    ell, erreicht, p = _zwei_glieder(schulter, hand_ziel, l1, l2, ellbogen_seite)
    unterarm = (erreicht - ell).normalized()
    beuge_vorn = unterarm - (ell - schulter).normalized() * unterarm.dot((ell - schulter).normalized())
    if beuge_vorn.length < 1e-5:
        beuge_vorn = -p
    _arm_kette(sk, pose, seite, schulter, ell, erreicht, hand_q, beuge_vorn)
    return (erreicht - hand_ziel).length


def ziel_hand_q(nicken=0.0, gieren=0.0, rollen=0.0):
    """Drehung der rechten Hand, bei der die Pistole geradeaus zeigt und
    aufrecht steht - dazu ein Nicken (positiv: Lauf hoch), Gieren
    (positiv: Lauf nach links) und Rollen um den Lauf."""
    gerade = quat_aus_paaren(LAUF_RUHE, OBEN_RUHE, VORN, OBEN)
    # rx(-n): ein positives Nicken hebt den Lauf. rx(+n) dreht -Y nach
    # unten - genau falsch herum fuer "Lauf hoch".
    return rz(gieren) @ rx(-nicken) @ Quaternion(VORN, math.radians(rollen)) @ gerade


def stuetz_hand_q(rechte_q):
    """Die linke Hand am Griff: umfasst die rechte von links unten.

    Ruhelage der linken Hand: Finger nach +X, Handflaeche nach unten.
    Gewuenscht: Finger um den Griff nach rechts vorn unten gelegt,
    Handflaeche nach rechts oben gegen die rechte Hand.
    """
    lauf = rechte_q @ LAUF_RUHE
    oben = rechte_q @ OBEN_RUHE
    rechts = lauf.cross(oben).normalized()       # aus Sicht des Schuetzen rechts
    finger = (rechts * 0.75 + lauf * 0.25 - oben * 0.35).normalized()
    flaeche = (rechts * 0.55 + oben * 0.45 - lauf * 0.2).normalized()
    return quat_aus_paaren(Vector((1, 0, 0)), Vector((0, 0, -1)), finger, flaeche)


# ======================================================================
# Fuss am Boden
# ======================================================================

def bodenpunkt(x, vor, gieren):
    """Wo ein flacher Fuss steht, als Punkt auf dem Boden: seitlich x, und
    vor entlang seiner eigenen Richtung - wie bei fuss_auf_boden."""
    return Vector((x, 0.0, 0.0)) + (rz(gieren) @ VORN) * vor


def knoechel_bei(boden, nicken, gieren):
    """Wie fuss_auf_boden, nur mit dem Bodenpunkt als Ort statt als Strecke.

    Gebraucht, sobald ein Fuss an einer festen Stelle im Raum steht und
    die Figur ueber ihn hinwegfaehrt. fuss_auf_boden misst entlang der
    Fussrichtung; ein gedrehter Fuss wanderte damit schraeg ueber den
    Boden, wenn die Figur geradeaus faehrt.

    Zehen hoch (nicken > 0): der Fuss kippt um die Ferse, und zwar um
    ihren Punkt am Boden - die Ferse ist starr, ihre Sohle bleibt liegen.

    Ferse hoch (nicken < 0): der Fuss kippt um das Gelenk zur Zehe, nicht
    um einen Punkt am Boden darunter. Die Zehe knickt dabei um denselben
    Winkel zurueck und bleibt flach liegen; nur das Gelenk ist beiden
    Knochen gemeinsam. Bis Dezember lag der Drehpunkt am Boden, 4,45 cm
    unter dem Gelenk. Bei 36 Grad Abrollen wanderte das Gelenk damit
    2,6 cm nach vorn und 0,9 cm nach unten, und mit ihm Zehen und
    Sohlenspitze - im Spiel 4-5 cm Schleifen bei jedem Schritt, beim
    Sprinten, das ganz auf dem Ballen laeuft, ueber den ganzen Bodenkontakt.
    """
    w = math.radians(nicken)
    if nicken >= 0.0:
        dreh, dreh_z, vf = -FERSE_HINTER, 0.0, FERSE_HINTER
    else:
        dreh, dreh_z, vf = BALLEN_VOR, BALLEN_HOCH, -BALLEN_VOR
    vz = KNOECHEL_HOCH - dreh_z
    f = dreh + vf * math.cos(w) - vz * math.sin(w)
    z = dreh_z + vf * math.sin(w) + vz * math.cos(w)
    return Vector((boden.x, boden.y, 0.0)) + (rz(gieren) @ VORN) * f + Vector((0, 0, z))


def fuss_auf_boden(boden_punkt, nicken, seite_x, gieren=0.0):
    """Knoechelposition fuer einen Fuss, dessen Sohle am Boden haengt.

    boden_punkt: wo der Knoechel stuende, laege der Fuss flach (nur
    vorn/hinten zaehlt, als Wert entlang -Y). nicken < 0: Ferse hoch, der
    Fuss dreht um den Ballen; nicken > 0: Zehen hoch, er dreht um die
    Ferse. So bleibt der Punkt, der den Boden beruehrt, wo er ist.
    """
    return knoechel_bei(bodenpunkt(seite_x, boden_punkt, gieren), nicken, gieren)


# ======================================================================
# Gang: Gehen, Sprinten, Hockengang
# ======================================================================

class Gang:
    """Ein Schrittzyklus, aus wenigen Zahlen gerechnet.

    tempo        m/s, mit dem der Boden unter der Figur nach hinten zieht.
                 Muss zur Steuerung passen, sonst rutschen die Fuesse.
    dauer        Sekunden fuer einen ganzen Zyklus (zwei Schritte).
    stand        Anteil am Zyklus, den ein Fuss am Boden ist. Ueber 0,5
                 ist Gehen (zeitweise beide Fuesse unten), darunter Laufen
                 (zeitweise keiner).
    hoehe        mittlere Hoehe des Beckens
    wippen       halber Hub des Beckens. Beim Gehen ist es ueber dem
                 Standbein oben, beim Laufen in der Flugphase.
    """

    def __init__(self, sk, tempo, dauer, stand, spur, hoehe, wippen,
                 heben=0.09, ferse=14.0, abstoss=-38.0, mitte=0.0,
                 neigen=3.0, becken_gieren=5.0, becken_rollen=3.0,
                 seite=0.018, brust_gegen=0.7, arm_schwung=18.0,
                 arm_vor=0.0, ellbogen=14.0, ellbogen_vor=14.0,
                 abspreizen=11.0, ferse_hoch=0.0,
                 kopf_nicken=0.0, knie_aus=0.10, gieren_fuss=6.0):
        self.sk = sk
        self.tempo, self.dauer, self.stand = tempo, dauer, stand
        self.spur = spur
        self.hoehe, self.wippen = hoehe, wippen
        self.laeuft = stand < 0.5
        self.heben, self.ferse, self.abstoss = heben, ferse, abstoss
        self.neigen = neigen
        self.becken_gieren, self.becken_rollen = becken_gieren, becken_rollen
        self.seite = seite
        self.brust_gegen = brust_gegen
        self.arm_schwung, self.arm_vor = arm_schwung, arm_vor
        self.ellbogen, self.ellbogen_vor = ellbogen, ellbogen_vor
        self.abspreizen = abspreizen
        self.ferse_hoch = ferse_hoch
        self.kopf_nicken = kopf_nicken
        self.knie_aus = knie_aus
        self.gieren_fuss = gieren_fuss
        weg = tempo * dauer * stand
        # Wo der Fuss aufsetzt: die Standstrecke liegt etwas vor der
        # Huefte (mitte > 0) oder darunter.
        self.vorn = weg * 0.5 + mitte
        self.hinten = self.vorn - weg
        self._hoehen = None
        self._hoehen = self._hoehen_rechnen()

    # -------------------------------------------------- ein einzelner Fuss
    #
    # Der Standfuss wandert gerade nach hinten, nicht entlang seiner
    # eigenen Richtung. Er ist um gieren_fuss nach aussen gedreht; bis
    # Dezember lief er auch in diese Richtung, also schraeg, und rutschte
    # bei jedem Schritt seitlich ueber den Boden - beim Gehen mit 0,18 m/s,
    # beim Sprinten mit 0,31 m/s, gemessen am Fussballen im Spiel. Ein
    # Fuss, der steht, bewegt sich gegenueber der Figur genau so, wie die
    # Figur ueber den Boden faehrt: geradeaus.
    @staticmethod
    def _boden(x, vor):
        return Vector((x, 0.0, 0.0)) + VORN * vor

    def fuss(self, phase, seite):
        """Knoechel, Nicken, Zehenknick und ob der Fuss steht."""
        x = seite * self.spur
        gier = seite * self.gieren_fuss
        if phase < self.stand:
            s = phase / self.stand
            boden = self.vorn - (self.vorn - self.hinten) * s
            # Ferse auf, abrollen auf flach, flach, Ferse hoch
            if s < 0.14:
                nick = self.ferse * (1.0 - glatt(s / 0.14))
            elif s < 0.52:
                nick = 0.0
            else:
                nick = self.abstoss * glatt((s - 0.52) / 0.48)
            if self.ferse_hoch:
                # Beim Laufen setzt der Fuss auf dem Ballen auf
                nick = min(nick, -self.ferse_hoch * (1.0 - glatt(s / 0.25))) if s < 0.25 else nick
            zehe = -nick if nick < 0 else 0.0
            return knoechel_bei(self._boden(x, boden), nick, gier), nick, zehe, True
        s = (phase - self.stand) / (1.0 - self.stand)
        a0 = knoechel_bei(self._boden(x, self.hinten), self.abstoss, gier)
        nick_ende = self.ferse if not self.ferse_hoch else -self.ferse_hoch
        a1 = knoechel_bei(self._boden(x, self.vorn), nick_ende, gier)
        schwung_dauer = self.dauer * (1.0 - self.stand)
        boden_v = -self.tempo * VORN
        p = hermite(a0, boden_v, a1, boden_v, s, schwung_dauer)
        p.z = mischen(a0.z, a1.z, s) + self.heben * math.sin(math.pi * s) ** 1.2 \
            * (1.0 - 0.35 * s)
        nick = mischen(self.abstoss, nick_ende, ruck(min(1.0, s * 1.15)))
        zehe = -self.abstoss * (1.0 - glatt(s / 0.35)) \
            + max(0.0, -nick_ende) * glatt((s - 0.7) / 0.3)
        return p, nick, zehe, False

    def stand_boden(self, fp, seite):
        """Fuer einen stehenden Fuss: sein Bodenpunkt als Ort, Nicken,
        Zehenknick und Drehung. Anlaufen und Abbremsen setzen damit an
        den Gang an."""
        s = fp / self.stand
        vor = self.vorn - (self.vorn - self.hinten) * s
        gier = seite * self.gieren_fuss
        _k, nick, zehe, _steht = self.fuss(fp, seite)
        return self._boden(seite * self.spur, vor), nick, zehe, gier

    # -------------------------------------------------- Huefthoehe
    def _becken(self, phase):
        """Becken ohne Hoehe: Seitversatz und Drehungen.

        Phase 0: linke Ferse setzt auf. Bis zur Mitte des linken Stands
        wandert das Becken nach links ueber das Standbein (+X), die rechte
        Seite sackt ab (Rollen negativ heisst: rechte Huefte tiefer), und
        die linke Huefte steht vorn (Gieren negativ dreht +X nach -Y).
        """
        w = 2.0 * math.pi * phase
        x = self.seite * math.sin(w)
        gier = -self.becken_gieren * math.cos(w)
        roll = -self.becken_rollen * math.sin(w)
        return x, gier, roll

    def _grenze(self, phase):
        """Wie hoch der Beckenkopf hoechstens stehen darf, damit die
        Standbeine den Boden noch erreichen - mit etwas Knie. Ohne
        Standbein (Flugphase) gibt es keine Grenze."""
        sk = self.sk
        x, gier, roll = self._becken(phase)
        q_b = welt(gier, self.neigen * 0.5, roll)
        hips_kopf = sk.kopf_ruhe["Hips"]
        grenze = 10.0
        for seite in (1, -1):
            k = "Left" if seite > 0 else "Right"
            fp = (phase + (0.0 if seite > 0 else 0.5)) % 1.0
            knoechel, _n, _z, steht = self.fuss(fp, seite)
            if not steht:
                continue
            hr, kr, ar, l1, l2 = sk.bein[k]
            off = q_b @ (hr - hips_kopf)           # Hueftgelenk ab Beckenkopf
            gelenk_x = x + off.x
            gelenk_y = hips_kopf.y + off.y
            reich = (l1 + l2) * 0.975
            waag = (knoechel.x - gelenk_x) ** 2 + (knoechel.y - gelenk_y) ** 2
            if waag >= reich * reich:
                grenze = min(grenze, knoechel.z - off.z)
                continue
            grenze = min(grenze, knoechel.z + math.sqrt(reich * reich - waag) - off.z)
        return grenze

    def _wunsch(self, phase):
        """Die gewollte Beckenhoehe: eine glatte Welle, zwei je Zyklus.

        Gehen: oben ueber dem Standbein, unten, wenn beide Fuesse am
        Boden sind - das Pendeln ueber das gestreckte Bein. Laufen: unten
        mitten im Stand, wo das Knie federt, oben in der Flugphase.
        """
        if self.laeuft:
            oben = (self.stand + 0.5) * 0.5
        else:
            oben = self.stand * 0.5
        return self.hoehe + self.wippen * math.cos(4.0 * math.pi * (phase - oben))

    def _hoehen_rechnen(self, n=240):
        """Die Beckenhoehe ueber den Zyklus.

        Frueher war das die Grenze selbst: das Becken stand immer so hoch,
        wie das vordere Bein gerade noch reichte. Beim Aufsetzen sprang die
        Grenze nach unten, und das Becken mit - beim Gehen 7 cm, beim
        Sprinten 18 cm, jedes Mal von einem Bild aufs naechste. Gerechnet
        waren das Schlaege von 700 und 3500 m/s2, und genau so sah es aus:
        als druecke bei jedem Schritt etwas die Figur nach unten.

        Jetzt ist die Hoehe eine ruhige Welle (_wunsch), und die Schritte
        sind so gewaehlt, dass die Beine sie fast ueberall erreichen. Wo
        ein Bein trotzdem zu kurz ist, sinkt das Becken - aber verteilt
        ueber ein Zehntel des Zyklus davor und danach, nicht in einem Bild.
        Dafuer wird der Fehlbetrag erst verbreitert (Maximum ueber das
        Fenster) und dann geglaettet; so deckt er die Spitze ganz ab und
        hat trotzdem keine Kante.
        """
        wunsch = [self._wunsch(i / n) for i in range(n)]
        grenze = [self._grenze(i / n) for i in range(n)]
        zuviel = [max(0.0, wunsch[i] - grenze[i]) for i in range(n)]
        halb = max(1, n // 20)
        breit = [max(zuviel[(i + j) % n] for j in range(-halb, halb + 1))
                 for i in range(n)]
        gew = [math.cos(j / (halb + 1) * math.pi * 0.5) ** 2
               for j in range(-halb, halb + 1)]
        summe = sum(gew)
        weich = [sum(breit[(i + j - halb) % n] * gew[j] for j in range(len(gew))) / summe
                 for i in range(n)]
        h = [wunsch[i] - weich[i] for i in range(n)]
        self.rest = max(0.0, max(h[i] - grenze[i] for i in range(n)))
        return h

    def info(self):
        return f"Becken fehlt hoechstens {self.rest * 100:.1f} cm"

    def huefthoehe(self, phase):
        n = len(self._hoehen)
        f = phase * n
        i = int(math.floor(f)) % n
        t = f - math.floor(f)
        return mischen(self._hoehen[i], self._hoehen[(i + 1) % n], t)

    # -------------------------------------------------- ganze Pose
    def pose(self, t):
        sk = self.sk
        ph = (t / self.dauer) % 1.0
        x, gier, roll = self._becken(ph)
        hoehe = self.huefthoehe(ph)
        hips_kopf = sk.kopf_ruhe["Hips"]
        pose = {"q": {}, "becken_pos": Vector((x, 0.0, hoehe - hips_kopf.z))}
        q_becken = welt(gier, self.neigen * 0.5, roll)
        pose["q"]["Hips"] = q_becken
        w = 2.0 * math.pi * ph
        brust_gier = -gier * self.brust_gegen
        q_brust = welt(brust_gier, self.neigen, -roll * 0.5)
        pose["q"]["Spine"] = q_becken.slerp(q_brust, 0.5)
        pose["q"]["Chest"] = q_brust
        # Kopf schaut geradeaus: er gleicht Neigung und Drehung aus
        q_kopf = welt(0.0, self.kopf_nicken + math.sin(2 * w) * 0.6, 0.0)
        pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.5)
        pose["q"]["Head"] = q_kopf
        pose["q"]["LeftShoulder"] = q_brust
        pose["q"]["RightShoulder"] = q_brust

        for seite in (1, -1):
            fp = (ph + (0.0 if seite > 0 else 0.5)) % 1.0
            knoechel, nick, zehe, _s = self.fuss(fp, seite)
            gier_f = seite * self.gieren_fuss
            knie = rz(gier_f) @ VORN + Vector((seite * self.knie_aus, 0, 0))
            bein_stellen(sk, pose, seite, knoechel, nick, gier_f, zehe, knie)

        # Arme gegenlaeufig: linkes Bein vorn (Phase 0) -> rechter Arm vorn
        for seite in (1, -1):
            versatz = 0.0 if seite < 0 else 0.5
            a = math.cos(2.0 * math.pi * (ph - versatz - 0.04))
            schwung = self.arm_vor + self.arm_schwung * a
            ell = self.ellbogen + self.ellbogen_vor * max(0.0, math.cos(
                2.0 * math.pi * (ph - versatz - 0.08)))
            arm_haengen(sk, pose, seite, schwung, self.abspreizen, ell, koerper=q_brust)
        return pose


# ======================================================================
# Die Animationen
# ======================================================================

# kopf_nicken: positiv schaut nach unten. Der Kopf wird im Raum gestellt,
# nicht gegenueber der Brust - er gleicht die Vorlage des Oberkoerpers aus
# und schaut beim Laufen nach vorn, nicht auf den Boden.

def gehen(sk):
    # Kuerzere Schritte als zuerst (0,84 statt 0,92 s je Zyklus, 143
    # Schritte je Minute): bei 0,92 s stand der Fuss beim Aufsetzen 40 cm
    # vor der Huefte, und das Bein reichte nur, wenn das Becken 7 cm
    # absackte. Die Welle hebt und senkt es um 2,4 cm.
    return Gang(sk, tempo=1.70, dauer=0.84, stand=0.57, spur=0.085,
                hoehe=0.902, wippen=0.012, heben=0.08, ferse=13.0,
                abstoss=-36.0, mitte=-0.06, neigen=3.0, becken_gieren=7.0,
                becken_rollen=3.0, seite=0.015, arm_schwung=19.0, arm_vor=-2.0,
                ellbogen=14.0, ellbogen_vor=15.0, abspreizen=11.0,
                kopf_nicken=2.0)


def schlendern(sk):
    # Langsames Gehen fuer einen halb gedrueckten Stick. Vorher lief dafuer
    # der normale Gang in Zeitlupe - dieselben langen Schritte, nur
    # zaeher. Wer langsam geht, macht kuerzere Schritte, nicht langsamere:
    # 0,47 m je Schritt statt 0,71, 109 Schritte je Minute statt 143.
    return Gang(sk, tempo=0.85, dauer=1.10, stand=0.62, spur=0.090,
                hoehe=0.918, wippen=0.008, heben=0.060, ferse=10.0,
                abstoss=-28.0, mitte=-0.03, neigen=2.0, becken_gieren=5.0,
                becken_rollen=2.5, seite=0.018, arm_schwung=11.0, arm_vor=-3.0,
                ellbogen=13.0, ellbogen_vor=9.0, abspreizen=10.5,
                kopf_nicken=2.5)


def rennen(sk):
    # Lockeres Laufen (Joggen) fuer den voll gedrueckten Stick, zwischen
    # Gehen und Sprinten: 167 Schritte je Minute, 1,08 m je Schritt, eine
    # kurze Flugphase. Die Arme gebeugt, aber ruhiger als im Sprint, der
    # Fuss setzt flach auf. Das Tempo gehoert zu runSpeed in der Steuerung
    # und zu TempoRennen in RioFigurController.
    return Gang(sk, tempo=3.00, dauer=0.72, stand=0.36, spur=0.080,
                hoehe=0.885, wippen=0.017, heben=0.17, ferse=3.0,
                abstoss=-46.0, mitte=-0.10, neigen=8.0, becken_gieren=8.0,
                becken_rollen=3.0, seite=0.012, brust_gegen=0.85,
                arm_schwung=30.0, arm_vor=4.0, ellbogen=66.0, ellbogen_vor=18.0,
                abspreizen=12.0, kopf_nicken=2.5, knie_aus=0.08, gieren_fuss=5.0)


def sprinten(sk):
    # Kurzer Bodenkontakt, der Fuss setzt unter dem Koerper auf statt weit
    # davor. Zuerst landete er 54 cm vor der Huefte, und das Becken fiel
    # bei jeder Landung 18 cm. Jetzt federt es um 4 cm: tief mitten im
    # Stand, hoch im Flug.
    return Gang(sk, tempo=4.40, dauer=0.66, stand=0.30, spur=0.075,
                hoehe=0.875, wippen=0.020, heben=0.30, ferse=0.0,
                abstoss=-54.0, mitte=-0.14, neigen=16.0, becken_gieren=9.0,
                becken_rollen=3.0, seite=0.010, brust_gegen=1.0,
                arm_schwung=44.0, arm_vor=8.0, ellbogen=78.0, ellbogen_vor=22.0,
                abspreizen=13.0, ferse_hoch=8.0, kopf_nicken=3.0,
                knie_aus=0.06, gieren_fuss=4.0)


def hockengang(sk):
    # Kurze, schnelle Schritte. Mit dem Zyklus des Gehens wurden es bei
    # dieser Huefthoehe Ausfallschritte.
    return Gang(sk, tempo=1.43, dauer=0.80, stand=0.62, spur=0.115,
                hoehe=0.645, wippen=0.008, heben=0.055, ferse=8.0, abstoss=-26.0,
                mitte=0.0, neigen=26.0, becken_gieren=5.0, becken_rollen=2.0,
                seite=0.020, arm_schwung=12.0, arm_vor=26.0, ellbogen=42.0,
                ellbogen_vor=10.0, abspreizen=14.0, kopf_nicken=6.0,
                knie_aus=0.22, gieren_fuss=10.0)


# Wo die Fuesse im Stand stehen: seitlich, vor/zurueck, Drehung nach aussen.
# Anlaufen, Abbremsen und Landen fangen hier an oder hoeren hier auf.
STAND_SPUR = 0.105
STAND_VOR = 0.025
STAND_GIER = 9.0


class Stand:
    """Stehen: Atmen, Gewicht wandert langsam, Blick wandert ein wenig.

    zus sind Zuschlaege auf die Haltung, alle in Grad oder Metern und alle
    null, wenn nichts angegeben ist. Daraus werden die Pausen im Stehen
    und die Landung: dieselbe Figur, nur fuer eine Weile anders. Weil die
    Zuschlaege am Ende wieder auf null gehen, enden sie genau im Stand.

        x, y, h                   Becken seitlich, nach hinten, hoeher
        b_gier, b_nick, b_roll    Becken drehen
        c_gier, c_nick, c_roll    Brust drehen
        k_gier, k_nick, k_roll    Kopf drehen (im Raum)
        ferse_l, ferse_r          Ferse heben (negativ: Ferse hoch)
        knie_l, knie_r            Knie weiter nach aussen
        as_l, ap_l, ae_l (und _r) Arm: Schwung, Abspreizen, Ellbogen
    """

    def __init__(self, sk, dauer=4.0):
        self.sk, self.dauer = sk, dauer
        self.fehl = 0.0

    def pose(self, t, zus=None):
        sk = self.sk
        z = zus or {}

        def plus(name):
            return z.get(name, 0.0)

        w = 2.0 * math.pi * t / self.dauer
        atem = math.sin(w)            # ein Atemzug je Zyklus
        hips_kopf = sk.kopf_ruhe["Hips"]
        x = 0.012 * math.sin(w) + plus("x")
        hoehe = 0.940 + 0.002 * atem + plus("h")
        pose = {"q": {}, "becken_pos": Vector((x, 0.004 + plus("y"), hoehe - hips_kopf.z))}
        q_b = welt(1.5 * math.sin(w) + plus("b_gier"), 1.0 + plus("b_nick"),
                   -1.8 * math.sin(w) + plus("b_roll"))
        pose["q"]["Hips"] = q_b
        q_brust = welt(-1.0 * math.sin(w) + plus("c_gier"),
                       1.5 - 1.2 * atem + plus("c_nick"),
                       1.0 * math.sin(w) + plus("c_roll"))
        pose["q"]["Spine"] = q_b.slerp(q_brust, 0.5)
        pose["q"]["Chest"] = q_brust
        q_kopf = welt(4.0 * math.sin(w + 1.2) + plus("k_gier"),
                      0.5 + 1.2 * math.sin(2 * w + 0.4) + plus("k_nick"),
                      plus("k_roll"))
        pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.5)
        pose["q"]["Head"] = q_kopf
        pose["q"]["LeftShoulder"] = q_brust
        pose["q"]["RightShoulder"] = q_brust
        # Fuesse stehen fest, leicht auswaerts, links etwas vor
        self.fehl_letzt = 0.0
        for seite, vor in ((1, STAND_VOR), (-1, -STAND_VOR)):
            s = "_l" if seite > 0 else "_r"
            g = seite * STAND_GIER
            nick = plus("ferse" + s)
            kn = fuss_auf_boden(vor, nick, seite * STAND_SPUR, g)
            fehl = bein_stellen(sk, pose, seite, kn, nick, g, -nick if nick < 0 else 0.0,
                                rz(g) @ VORN + Vector((seite * (0.15 + plus("knie" + s)), 0, 0)))
            self.fehl_letzt = max(self.fehl_letzt, fehl)
        self.fehl = max(self.fehl, self.fehl_letzt)
        for seite in (1, -1):
            s = "_l" if seite > 0 else "_r"
            arm_haengen(sk, pose, seite, -2.0 + 1.0 * atem + plus("as" + s),
                        11.0 + 0.8 * atem + plus("ap" + s), 13.0 + plus("ae" + s),
                        koerper=q_brust)
        return pose


class Hocke:
    """Geduckt stehen: tief, Gewicht auf den Fussballen, Oberkoerper vor,
    Unterarme vor den Knien, ruhiges Atmen."""

    def __init__(self, sk, dauer=3.0):
        self.sk, self.dauer = sk, dauer

    def pose(self, t):
        sk = self.sk
        w = 2.0 * math.pi * t / self.dauer
        atem = math.sin(w)
        hips_kopf = sk.kopf_ruhe["Hips"]
        pose = {"q": {}, "becken_pos": Vector((0.004 * atem, 0.045, 0.565 + 0.004 * atem - hips_kopf.z))}
        q_b = welt(0.0, 16.0, 0.0)
        pose["q"]["Hips"] = q_b
        q_brust = welt(0.0, 27.0 - 1.5 * atem, 0.0)
        pose["q"]["Spine"] = q_b.slerp(q_brust, 0.5)
        pose["q"]["Chest"] = q_brust
        q_kopf = welt(2.0 * math.sin(w * 0.5), -4.0, 0.0)
        pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.4)
        pose["q"]["Head"] = q_kopf
        pose["q"]["LeftShoulder"] = q_brust
        pose["q"]["RightShoulder"] = q_brust
        for seite, vor in ((1, 0.06), (-1, -0.07)):
            g = seite * 14.0
            # Ferse leicht hoch: in der tiefen Hocke steht man auf dem Ballen
            nick = -6.0 if seite < 0 else 0.0
            kn = fuss_auf_boden(vor, nick, seite * 0.135, g)
            bein_stellen(sk, pose, seite, kn, nick, g, -nick if nick < 0 else 0.0,
                         rz(g) @ VORN + Vector((seite * 0.30, 0, 0)))
        for seite in (1, -1):
            arm_haengen(sk, pose, seite, 34.0 + 1.0 * atem, 16.0, 52.0, beuge=14.0,
                        koerper=q_brust)
        return pose


class Sprung:
    """In der Luft: abdruecken, Knie hoch, dann ruhig mit Armen zum
    Ausbalancieren. Laeuft einmal und bleibt auf dem letzten Bild stehen,
    solange die Figur in der Luft ist.

    Die Arme gehen beim Abdruck kurz nach vorn oben und danach zur Seite.
    Blieben sie vorn, sah der Sprung aus wie ein Schlafwandler.
    """

    def __init__(self, sk, dauer=1.0):
        self.sk, self.dauer = sk, dauer

    def pose(self, t):
        sk = self.sk
        hips_kopf = sk.kopf_ruhe["Hips"]
        a = glatt(t / 0.12)                  # gestreckt abdruecken
        b = glatt((t - 0.10) / 0.28)         # Knie anziehen
        c = glatt((t - 0.40) / 0.60)         # schweben
        schwebe = math.sin(2.0 * math.pi * max(0.0, t - 0.4) / 1.2)
        hoehe = mischen(0.955, 0.985, a) - 0.02 * b
        pose = {"q": {}, "becken_pos": Vector((0.0, 0.0, hoehe - hips_kopf.z))}
        q_b = welt(0.0, mischen(6.0, -3.0, a) + 9.0 * b - 3.0 * c, 0.0)
        pose["q"]["Hips"] = q_b
        q_brust = welt(0.0, mischen(8.0, -2.0, a) + 8.0 * b - 3.0 * c, 0.0)
        pose["q"]["Spine"] = q_b.slerp(q_brust, 0.5)
        pose["q"]["Chest"] = q_brust
        q_kopf = welt(0.0, 3.0 - 2.0 * b + 2.0 * c, 0.0)
        pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.5)
        pose["q"]["Head"] = q_kopf
        pose["q"]["LeftShoulder"] = q_brust
        pose["q"]["RightShoulder"] = q_brust
        for seite in (1, -1):
            vorn = seite > 0
            # Abdruck: auf den Zehen, Ferse hoch, Zehen flach am Boden.
            # In der Luft: Knie hoch, das eine mehr als das andere.
            z = mischen(0.15, 0.17, a) + b * (0.24 if vorn else 0.16) \
                - 0.06 * c + 0.012 * schwebe * seite
            f = b * (0.10 if vorn else -0.04) + 0.03 * c * (1 if vorn else -1)
            nick = mischen(-34.0, -28.0, a) * (1.0 - b) + (-16.0 if vorn else -24.0) * b
            zehe = 34.0 * (1.0 - b)
            kn = Vector((seite * 0.10, -f, z))
            bein_stellen(sk, pose, seite, kn, nick, seite * 5.0, zehe,
                         VORN + Vector((seite * 0.10, 0, 0.25)))
            schwung = mischen(-22.0, 38.0, a) * (1.0 - b) + 16.0 * b + 4.0 * schwebe * seite
            spreiz = mischen(10.0, 18.0, a) + 30.0 * b + 6.0 * c
            arm_haengen(sk, pose, seite, schwung, spreiz, mischen(18.0, 30.0, b),
                        koerper=q_brust)
        return pose


# ----------------------------------------------------------------- Anlaufen, Abbremsen

# Mit dieser Beschleunigung faehrt die Steuerung an, in m/s2. Dieselbe
# Zahl steht in BlockCharacterController.beschleunigung. Der Anlauf ist
# genau dafuer gerechnet: der Standfuss bleibt nur dann am Boden stehen,
# wenn die Figur so schnell losfaehrt, wie er hier nach hinten wandert.
ANLAUF_BESCHLEUNIGUNG = 6.0

# Die Knochen ueber dem Becken. Anlaufen und Abbremsen mischen sie
# zwischen Stand und Gang; die Beine rechnen sie selbst.
OBERKOERPER = ("Spine", "Chest", "Neck", "Head", "LeftShoulder", "RightShoulder",
               "LeftUpperArm", "LeftLowerArm", "LeftHand",
               "RightUpperArm", "RightLowerArm", "RightHand")


def _oben_mischen(pose, a, b, w, vorbeugen=0.0):
    """Oberkoerper aus zwei Posen mischen, dazu die Brust vorgebeugt."""
    for n in OBERKOERPER:
        pose["q"][n] = a["q"][n].slerp(b["q"][n], w)
    if vorbeugen:
        dazu = welt(0.0, vorbeugen, 0.0)
        for n in ("Chest", "LeftShoulder", "RightShoulder"):
            pose["q"][n] = dazu @ pose["q"][n]
        pose["q"]["Spine"] = welt(0.0, vorbeugen * 0.5, 0.0) @ pose["q"]["Spine"]


def _schwingen(a0, a1, s, heben):
    """Ein Fuss in der Luft, von a0 nach a1 (Knoechel im Raum). Beide Enden
    in Ruhe, dazwischen angehoben - wie beim Gang."""
    p = a0.lerp(a1, s * s * (3.0 - 2.0 * s))
    p.z = mischen(a0.z, a1.z, s) + heben * math.sin(math.pi * s) ** 1.2 * (1.0 - 0.35 * s)
    return p


def _hin(p, weg):
    """Ein Punkt, der im Raum fest steht, im Bezug der Figur: die Figur ist
    um weg nach vorn (-Y) gefahren, der Punkt also nach hinten."""
    return p + Vector((0.0, weg, 0.0))


class Anlauf:
    """Aus dem Stand los.

    Das Gewicht geht nach vorn und auf den linken Fuss, der rechte macht
    den ersten Schritt. Der ist kuerzer als ein Gangschritt, weil die
    Figur erst Fahrt aufnimmt. Der linke Fuss bleibt dabei stehen und
    rollt ab, waehrend die Figur ueber ihn hinwegfaehrt.

    Gerechnet fuer genau die Fahrt, die die Steuerung macht: aus dem
    Stand mit ANLAUF_BESCHLEUNIGUNG bis auf Gehtempo. Der Clip endet in
    der Gangphase 0,5, wenn die rechte Ferse aufsetzt, und laeuft danach
    noch `nach` Sekunden als Gang weiter. In dieser Zeit blendet Unity in
    den Gang ueber, und beide zeigen dasselbe - es gibt keinen Sprung.
    Den Zeitpunkt, an dem das Ueberblenden beginnt, liefert `ende`.

    Ohne diesen Clip wurde vom Stehen ins Gehen gemischt: die Fuesse
    glitten aus der Standhaltung in die Schrittstellung, waehrend die
    Figur schon losfuhr.
    """

    def __init__(self, sk, gang, stand, a=ANLAUF_BESCHLEUNIGUNG, nach=0.10):
        self.sk, self.g, self.a = sk, gang, a
        self.st0 = stand.pose(0.0)
        self.v = gang.tempo
        # Linker Fuss steht: vom Platz im Stand an seinen Platz im Gang
        self.l0 = bodenpunkt(STAND_SPUR, STAND_VOR, STAND_GIER)
        self.l1, self.nick_l1, self.zehe_l1, self.gier_l1 = gang.stand_boden(0.5, 1)
        # So weit muss die Figur fahren, bis der linke Fuss dort ist
        self.weg_ende = self.l1.y - self.l0.y
        t_rampe = self.v / a
        weg_rampe = self.v * self.v / (2.0 * a)
        if self.weg_ende > weg_rampe:
            self.ende = t_rampe + (self.weg_ende - weg_rampe) / self.v
        else:
            self.ende = math.sqrt(2.0 * self.weg_ende / a)
        self.dauer = self.ende + nach
        # Der Rest an seitlichem Versatz wird ueber den Anlauf verteilt
        self.l_korr = self.l1 - _hin(self.l0, self.weg_ende)
        # Rechter Fuss: hebt ab und setzt mit der Ferse auf, wo der Gang ihn
        # in Phase 0,5 hat
        self.r0 = bodenpunkt(-STAND_SPUR, -STAND_VOR, -STAND_GIER)
        self.gier_r1 = -gang.gieren_fuss
        self.r1 = Gang._boden(-gang.spur, gang.vorn)
        self.nick_r1 = gang.ferse if not gang.ferse_hoch else -gang.ferse_hoch
        self.t_ab = 0.08                 # so lange schaelt sich die Ferse ab
        self.nick_ab = -22.0
        self.fehl = 0.0

    def info(self):
        return (f"bis Phase 0,5 {self.ende:.3f} s, Weg {self.weg_ende:.3f} m, "
                f"Ueberblenden ab {self.ende / self.dauer:.3f}")

    def weg(self, t):
        t_rampe = self.v / self.a
        if t <= t_rampe:
            return 0.5 * self.a * t * t
        return 0.5 * self.a * t_rampe * t_rampe + self.v * (t - t_rampe)

    def pose(self, t):
        g, sk = self.g, self.sk
        if t >= self.ende:
            return g.pose(0.5 * g.dauer + (t - self.ende))
        u = t / self.ende
        w = ruck(u)
        d = self.weg(t)
        hips_kopf = sk.kopf_ruhe["Hips"]

        # Becken: tiefer in die Gangwelle, kurz nach links ueber den
        # Standfuss und ein wenig nach vorn gelehnt
        bx, bgier, broll = g._becken(0.5)
        x = mischen(0.0, bx, w) + 0.020 * math.sin(math.pi * u)
        h = mischen(0.940, g.huefthoehe(0.5), w)
        pose = {"q": {}, "becken_pos": Vector((x, mischen(0.004, 0.0, w), h - hips_kopf.z))}
        pose["q"]["Hips"] = welt(mischen(0.0, bgier, w),
                                 mischen(1.0, g.neigen * 0.5, w) + 3.0 * math.sin(math.pi * u),
                                 mischen(0.0, broll, w))

        # Linker Fuss steht, die Ferse hebt sich in der zweiten Haelfte
        gier_l = mischen(STAND_GIER, self.gier_l1, w)
        nick_l = self.nick_l1 * glatt((u - 0.45) / 0.55)
        boden_l = _hin(self.l0, d) + self.l_korr * w
        kn_l = knoechel_bei(boden_l, nick_l, gier_l)
        knie_l = rz(gier_l) @ VORN + Vector((mischen(0.15, g.knie_aus, w), 0, 0))
        self.fehl = max(self.fehl, bein_stellen(sk, pose, 1, kn_l, nick_l, gier_l,
                                                -nick_l if nick_l < 0 else 0.0, knie_l))

        # Rechter Fuss: Ferse schaelt sich ab, dann der erste Schritt
        if t < self.t_ab:
            s_ab = ruck(t / self.t_ab)
            nick_r = self.nick_ab * s_ab
            gier_r = -STAND_GIER
            kn_r = knoechel_bei(_hin(self.r0, d), nick_r, gier_r)
            zehe_r = -nick_r
            steht_r = True
        else:
            s = (t - self.t_ab) / (self.ende - self.t_ab)
            a0 = knoechel_bei(self.r0, self.nick_ab, -STAND_GIER)
            a1 = knoechel_bei(_hin(self.r1, -self.weg_ende), self.nick_r1, self.gier_r1)
            kn_r = _hin(_schwingen(a0, a1, s, g.heben), d)
            nick_r = mischen(self.nick_ab, self.nick_r1, ruck(min(1.0, s * 1.15)))
            gier_r = mischen(-STAND_GIER, self.gier_r1, ruck(s))
            zehe_r = -self.nick_ab * (1.0 - glatt(s / 0.35)) \
                + max(0.0, -self.nick_r1) * glatt((s - 0.7) / 0.3)
            steht_r = False
        knie_r = rz(gier_r) @ VORN + Vector((-mischen(0.15, g.knie_aus, w), 0, 0))
        fehl_r = bein_stellen(sk, pose, -1, kn_r, nick_r, gier_r, zehe_r, knie_r)
        if steht_r:
            self.fehl = max(self.fehl, fehl_r)

        # Oberkoerper: vom Stand in den Gang, der Gang laeuft dabei schon
        # im Takt auf Phase 0,5 zu. Die Brust geht kurz mit nach vorn.
        gang_pose = g.pose((0.5 - (self.ende - t) / g.dauer) % 1.0 * g.dauer)
        _oben_mischen(pose, self.st0, gang_pose, w, 4.0 * math.sin(math.pi * u))
        return pose


class Abbremsen:
    """Aus dem Gehen anhalten.

    Faengt an, wenn die linke Ferse aufsetzt (Gangphase 0). Ab da bremst
    die Figur gleichmaessig, bis der linke Fuss genau dort steht, wo er im
    Stand steht. Der rechte stoesst sich noch ab und setzt neben dem
    linken auf. Die Brust nickt dabei nach vorn nach und pendelt zurueck.

    Fuer den rechten Fuss vorn spiegelt Unity den Clip; dort beginnt er
    in Gangphase 0,5.

    Die Bremsung ist gleichmaessig verzoegert. Das hat einen Vorteil:
    ihr Verlauf sieht bei jedem Anfangstempo gleich aus, nur schneller
    oder langsamer. Kommt die Figur langsamer als mit Gehtempo an, spielt
    Unity den Clip entsprechend langsamer, und die Steuerung bremst auf
    demselben Weg - der Fuss bleibt trotzdem stehen.

    Der Weg ergibt sich aus der Stellung der Fuesse (weg_ende). Die
    Steuerung muss ihn kennen, um auf genau dieser Strecke anzuhalten;
    er steht deshalb auch in RioFigurAnimator.Bremsweg, und der Generator
    gibt ihn beim Bauen aus.
    """

    def __init__(self, sk, gang, stand, nach=0.65):
        self.sk, self.g = sk, gang
        self.st0 = stand.pose(0.0)
        self.v = gang.tempo
        self.l0 = Gang._boden(gang.spur, gang.vorn)
        self.l1 = bodenpunkt(STAND_SPUR, STAND_VOR, STAND_GIER)
        self.weg_ende = self.l1.y - self.l0.y
        self.bremsen = self.v * self.v / (2.0 * self.weg_ende)
        self.halt = 2.0 * self.weg_ende / self.v
        self.dauer = self.halt + nach
        self.l_korr = self.l1 - _hin(self.l0, self.weg_ende)
        self.t_ferse = 0.14 * gang.stand * gang.dauer
        # Rechts hinten, Ferse hoch, rollt bis zum Abheben weiter ab
        self.r0, _n, _z, self.gier_r0 = gang.stand_boden(0.5, -1)
        self.t_ab = (gang.stand - 0.5) * gang.dauer
        self.r1 = bodenpunkt(-STAND_SPUR, -STAND_VOR, -STAND_GIER)
        self.t_auf = self.halt + 0.06
        self.fehl = 0.0

    def info(self):
        return (f"Bremsweg {self.weg_ende:.3f} m in {self.halt:.3f} s, "
                f"{self.bremsen:.2f} m/s2")

    def weg(self, t):
        if t >= self.halt:
            return self.weg_ende
        return self.v * t - 0.5 * self.bremsen * t * t

    def pose(self, t):
        g, sk = self.g, self.sk
        d = self.weg(t)
        hips_kopf = sk.kopf_ruhe["Hips"]
        u_ende = min(1.0, t / self.dauer)
        w_oben = ruck(t / (self.halt + 0.30))

        # Becken: hoch in den Stand, kurz ueber den linken Fuss, beim
        # Aufsetzen des rechten ein kleines Nachfedern
        bx, bgier, broll = g._becken(0.0)
        h = mischen(g.huefthoehe(0.0), 0.940, ruck(t / (self.halt + 0.30))) \
            - 0.008 * math.exp(-((t - self.t_auf - 0.05) / 0.09) ** 2)
        x = bx + 0.015 * math.sin(math.pi * min(1.0, t / (self.t_auf + 0.10)))
        pose = {"q": {}, "becken_pos": Vector((x, mischen(0.0, 0.004, ruck(u_ende)),
                                               h - hips_kopf.z))}
        zurueck = -2.0 * math.sin(math.pi * min(1.0, t / self.halt))
        pose["q"]["Hips"] = welt(mischen(bgier, 0.0, w_oben),
                                 mischen(g.neigen * 0.5, 1.0, w_oben) + zurueck,
                                 mischen(broll, 0.0, w_oben))

        # Linker Fuss steht vorn: Ferse runter, dann flach
        gier_l = mischen(g.gieren_fuss, STAND_GIER, ruck(u_ende))
        nick_l = g.ferse * (1.0 - glatt(t / self.t_ferse))
        boden_l = _hin(self.l0, d) + self.l_korr * ruck(u_ende)
        kn_l = knoechel_bei(boden_l, nick_l, gier_l)
        knie_l = rz(gier_l) @ VORN + Vector((mischen(g.knie_aus, 0.15, ruck(u_ende)), 0, 0))
        self.fehl = max(self.fehl, bein_stellen(sk, pose, 1, kn_l, nick_l, gier_l, 0.0, knie_l))

        # Rechter Fuss: rollt ab wie im Gang, hebt ab, setzt neben dem
        # linken auf
        if t < self.t_ab:
            _k, nick_r, zehe_r, _s = g.fuss(0.5 + t / g.dauer, -1)
            gier_r = self.gier_r0
            kn_r = knoechel_bei(_hin(self.r0, d), nick_r, gier_r)
            steht_r = True
        elif t < self.t_auf:
            s = (t - self.t_ab) / (self.t_auf - self.t_ab)
            a0 = knoechel_bei(self.r0, g.abstoss, self.gier_r0)
            a1 = knoechel_bei(_hin(self.r1, -self.weg_ende), 0.0, -STAND_GIER)
            kn_r = _hin(_schwingen(a0, a1, s, 0.05), d)
            nick_r = mischen(g.abstoss, 0.0, ruck(min(1.0, s * 1.15)))
            zehe_r = -g.abstoss * (1.0 - glatt(s / 0.35))
            gier_r = mischen(self.gier_r0, -STAND_GIER, ruck(s))
            steht_r = False
        else:
            nick_r, zehe_r, gier_r = 0.0, 0.0, -STAND_GIER
            kn_r = knoechel_bei(self.r1, 0.0, gier_r)
            steht_r = True
        knie_r = rz(gier_r) @ VORN + Vector((-mischen(g.knie_aus, 0.15, ruck(u_ende)), 0, 0))
        fehl_r = bein_stellen(sk, pose, -1, kn_r, nick_r, gier_r, zehe_r, knie_r)
        if steht_r:
            self.fehl = max(self.fehl, fehl_r)

        # Oberkoerper: der Gang laeuft im Takt des Wegs aus, die Brust
        # nickt nach vorn nach und pendelt zurueck
        gang_pose = g.pose((d / (g.tempo * g.dauer)) % 1.0 * g.dauer)
        t_nick = self.halt + 0.08
        if t < t_nick:
            nach = 5.0 * math.sin(math.pi * t / t_nick)
        else:
            nach = -1.5 * math.sin(math.pi * min(1.0, (t - t_nick) / 0.40))
        _oben_mischen(pose, gang_pose, self.st0, w_oben, nach)
        return pose


# ----------------------------------------------------------------- Landen

def _schluessel(t, liste):
    """Zuschlaege aus Schluesseln [(zeit, {name: wert}), ...], dazwischen
    mit minimalem Ruck gemischt. Fehlt ein Name, ist er null."""
    for i in range(len(liste) - 1):
        t0, a = liste[i]
        t1, b = liste[i + 1]
        if t <= t1:
            s = ruck((t - t0) / max(t1 - t0, 1e-6))
            return {k: mischen(a.get(k, 0.0), b.get(k, 0.0), s) for k in set(a) | set(b)}
    return dict(liste[-1][1])


class Landung:
    """Aufkommen aus dem Sprung, im Stand.

    staerke 0: leicht, aus einem normalen Sprung - die Knie federn ein
    paar Zentimeter, die Arme kommen herunter. staerke 1: schwer, aus ein
    paar Metern - tief in die Knie, Oberkoerper vor, Arme nach vorn zum
    Abfangen, kurz unten bleiben. Unity mischt zwischen beiden nach der
    Fallhoehe.

    Faengt mit den Armen dort an, wo der Sprung sie laesst (zur Seite),
    und endet genau im Stand.
    """

    def __init__(self, sk, stand, staerke):
        self.st, self.s = stand, staerke
        self.dauer = mischen(0.55, 0.95, staerke)
        self.tief = mischen(0.060, 0.220, staerke)
        self.t_tief = mischen(0.09, 0.15, staerke)
        self.halten = mischen(0.0, 0.12, staerke)
        self.vor = mischen(8.0, 30.0, staerke)
        self.fehl = 0.0

    def pose(self, t):
        s = self.s
        t1 = self.t_tief
        t2 = t1 + self.halten
        t3 = self.dauer - 0.08
        if t < t1:
            k = 1.0 - (1.0 - t / t1) ** 2      # mit Schwung hinein, unten ruhig
        elif t < t2:
            k = 1.0
        else:
            k = 1.0 - ruck((t - t2) / (t3 - t2))
        anfang = 0.035                          # Knie beim Aufsetzen schon etwas krumm
        if t < t1:
            h = -(anfang + (self.tief - anfang) * k)
        else:
            h = -self.tief * k
        # Die Brust kommt etwas spaeter als das Becken
        kb = k if t >= t1 else ruck(t / t1)
        arme = _schluessel(t, [
            (0.0, {"as": 18.0, "ap": 40.0, "ae": 17.0}),
            (t1, {"as": mischen(8.0, 32.0, s), "ap": mischen(18.0, 14.0, s),
                  "ae": mischen(10.0, 26.0, s)}),
            (t2, {"as": mischen(8.0, 32.0, s), "ap": mischen(18.0, 14.0, s),
                  "ae": mischen(10.0, 26.0, s)}),
            (self.dauer - 0.05, {}),
            (self.dauer, {}),
        ])
        zus = {
            "h": h, "y": 0.040 * s * k,
            "b_nick": self.vor * 0.45 * kb, "c_nick": self.vor * kb,
            "k_nick": 3.0 * kb,
            "knie_l": 0.12 * s * k, "knie_r": 0.12 * s * k,
        }
        for seite in ("_l", "_r"):
            for n in ("as", "ap", "ae"):
                zus[n + seite] = arme.get(n, 0.0)
        pose = self.st.pose(0.0, zus)
        self.fehl = max(self.fehl, self.st.fehl_letzt)
        return pose


class Pause:
    """Etwas tun, waehrend man steht: umschauen, das Gewicht verlagern,
    den Nacken strecken. Laeuft auf dem Stand mit seinem Atem weiter und
    endet genau dort, wo der Stand wieder anfaengt - die Dauer ist ein
    ganzer Atemzug."""

    def __init__(self, stand, schluessel):
        self.st, self.k = stand, schluessel
        self.dauer = stand.dauer
        self.fehl = 0.0

    def pose(self, t):
        pose = self.st.pose(t, _schluessel(t, self.k))
        self.fehl = max(self.fehl, self.st.fehl_letzt)
        return pose


def umschauen(st):
    links = {"k_gier": 38.0, "c_gier": 9.0, "b_gier": 2.0, "k_nick": -2.0}
    rechts = {"k_gier": -30.0, "c_gier": -7.0, "b_gier": -1.5, "k_nick": 1.0}
    return Pause(st, [(0.0, {}), (0.4, {}), (1.15, links), (1.85, links),
                      (2.65, rechts), (3.15, rechts), (3.85, {}), (4.0, {})])


def gewicht(st):
    # Das Gewicht auf das rechte Bein: Becken nach rechts, die linke
    # Huefte sackt, die Schultern kippen dagegen, die linke Ferse hebt sich
    rechts = {"x": -0.035, "h": -0.008, "b_roll": 4.5, "c_roll": -3.0, "k_roll": 2.0,
              "ferse_l": -9.0, "knie_l": 0.06, "as_l": 2.0, "ae_l": 4.0}
    return Pause(st, [(0.0, {}), (0.5, {}), (1.4, rechts), (2.8, rechts),
                      (3.75, {}), (4.0, {})])


def strecken(st):
    # Kopf zur Seite neigen, zur anderen, dann nach vorn; die Brust geht
    # dabei auf und die Schultern zurueck
    auf = {"c_nick": -4.0, "ap_l": 5.0, "ap_r": 5.0}
    return Pause(st, [(0.0, {}), (0.4, {}),
                      (1.0, dict(auf, k_roll=-16.0, k_nick=-3.0)),
                      (1.5, dict(auf, k_roll=-16.0, k_nick=-3.0)),
                      (2.1, dict(auf, k_roll=14.0, k_nick=-3.0)),
                      (2.6, dict(auf, k_roll=14.0, k_nick=-3.0)),
                      (3.1, {"k_nick": 12.0, "c_nick": -1.0}),
                      (3.4, {"k_nick": 12.0, "c_nick": -1.0}),
                      (3.9, {}), (4.0, {})])


# ----------------------------------------------------------------- Waffe

def _oberkoerper(pose, sk, nicken, gieren=0.0, kopf_nicken=0.0, kopf_gieren=0.0, atem=0.0):
    """Becken, Rumpf und Kopf fuer die Waffenhaltungen. Die Beine kommen im
    Spiel aus der Grundebene; hier stehen sie nur, damit der Clip auch
    allein vernuenftig aussieht."""
    hips_kopf = sk.kopf_ruhe["Hips"]
    pose["becken_pos"] = Vector((0.0, 0.0, 0.935 - hips_kopf.z))
    q_b = welt(0.0, 1.0, 0.0)
    pose["q"]["Hips"] = q_b
    q_brust = welt(gieren, nicken - 1.0 * atem, 0.0)
    pose["q"]["Spine"] = q_b.slerp(q_brust, 0.5)
    pose["q"]["Chest"] = q_brust
    q_kopf = welt(kopf_gieren, kopf_nicken, 0.0)
    pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.5)
    pose["q"]["Head"] = q_kopf
    pose["q"]["LeftShoulder"] = q_brust
    pose["q"]["RightShoulder"] = q_brust
    for seite, vor in ((1, 0.05), (-1, -0.06)):
        g = seite * 10.0
        kn = fuss_auf_boden(vor, 0.0, seite * 0.13, g)
        bein_stellen(sk, pose, seite, kn, 0.0, g, 0.0,
                     rz(g) @ VORN + Vector((seite * 0.15, 0, 0)))
    return q_brust


# Die Haltepunkte der Haende, im Raum. Gemessen vom Boden, -Y ist vorn.
ZIEL_RECHTS = Vector((-0.035, -0.47, 1.405))    # Handgelenk im Anschlag
HALTEN_RECHTS = Vector((-0.17, -0.20, 1.02))     # Handgelenk tief, Lauf zum Boden


def _anschlag(sk, pose, wackeln=Vector(), nick_dazu=0.0):
    rechte_q = ziel_hand_q(nicken=nick_dazu)
    hand_r = ZIEL_RECHTS + wackeln
    arm_greifen(sk, pose, -1, hand_r, rechte_q, Vector((-0.6, 0.15, -0.8)))
    linke_q = stuetz_hand_q(rechte_q)
    # Die linke Hand liegt links unter der rechten, Finger um deren Finger
    hand_l = hand_r + rechte_q @ Vector((0.0, 0.0, 0.0)) + Vector((0.055, 0.025, -0.045))
    arm_greifen(sk, pose, 1, hand_l, linke_q, Vector((0.6, 0.15, -0.8)))


def _halten_rechts(sk, pose, atem=0.0, q_brust=None):
    rechte_q = ziel_hand_q(nicken=-48.0, gieren=12.0)
    hand = HALTEN_RECHTS + Vector((0.0, 0.0, 0.004 * atem))
    arm_greifen(sk, pose, -1, hand, rechte_q, Vector((-0.5, 0.6, -0.4)))


class Zielen:
    def __init__(self, sk, dauer=2.0, gang=None):
        self.sk, self.dauer, self.gang = sk, dauer, gang

    def pose(self, t):
        sk = self.sk
        w = 2.0 * math.pi * t / self.dauer
        if self.gang is not None:
            pose = self.gang.pose(t)
            # Oberkoerper ruhig halten, nur ein wenig Federn vom Gang
            hips_kopf = sk.kopf_ruhe["Hips"]
            q_brust = welt(0.0, 4.0, 0.0)
            pose["q"]["Spine"] = pose["q"]["Hips"].slerp(q_brust, 0.6)
            pose["q"]["Chest"] = q_brust
            q_kopf = welt(0.0, 7.0, 0.0)
            pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.5)
            pose["q"]["Head"] = q_kopf
            pose["q"]["LeftShoulder"] = q_brust
            pose["q"]["RightShoulder"] = q_brust
            ph = (t / self.gang.dauer) % 1.0
            feder = Vector((0.0, 0.0, 0.006 * math.cos(4.0 * math.pi * ph)))
            _anschlag(sk, pose, feder + Vector((0, 0, pose["becken_pos"].z + hips_kopf.z - 0.935)))
            return pose
        pose = {"q": {}}
        atem = math.sin(w)
        _oberkoerper(pose, sk, 4.0, 0.0, 7.0, 0.0, atem * 0.5)
        _anschlag(sk, pose, Vector((0.0, 0.0, 0.003 * atem)))
        return pose


class Halten:
    def __init__(self, sk, dauer=3.0):
        self.sk, self.dauer = sk, dauer

    def pose(self, t):
        sk = self.sk
        w = 2.0 * math.pi * t / self.dauer
        atem = math.sin(w)
        pose = {"q": {}}
        q_brust = _oberkoerper(pose, sk, 2.0, 0.0, -2.0, 3.0 * math.sin(w + 1.0), atem)
        _halten_rechts(sk, pose, atem, q_brust)
        arm_haengen(sk, pose, 1, -2.0 + atem, 12.0, 15.0, koerper=q_brust)
        return pose


class Schuss:
    """Rueckstoss: Haende und Lauf schnellen hoch und zurueck."""

    def __init__(self, sk, dauer=0.30, hueft=False):
        self.sk, self.dauer, self.hueft = sk, dauer, hueft

    def pose(self, t):
        sk = self.sk
        # 35 ms hoch, dann in etwa 0,2 s abklingen
        k = glatt(t / 0.035) if t < 0.035 else math.exp(-(t - 0.035) / 0.07)
        pose = {"q": {}}
        if self.hueft:
            q_brust = _oberkoerper(pose, sk, 2.0 - 2.0 * k, 0.0, -2.0, 0.0)
            rechte_q = ziel_hand_q(nicken=-48.0 + 14.0 * k, gieren=12.0)
            hand = HALTEN_RECHTS + Vector((0.0, 0.03 * k, 0.03 * k))
            arm_greifen(sk, pose, -1, hand, rechte_q, Vector((-0.5, 0.6, -0.4)))
            arm_haengen(sk, pose, 1, -2.0, 12.0, 15.0, koerper=q_brust)
        else:
            _oberkoerper(pose, sk, 4.0 - 2.5 * k, 0.0, 7.0 - 2.0 * k, 0.0)
            _anschlag(sk, pose, Vector((0.0, 0.035 * k, 0.03 * k)), nick_dazu=11.0 * k)
        return pose


class Nachladen:
    """Magazin wechseln: Waffe heranziehen und kippen, links zur Huefte,
    neues Magazin von unten in den Griff, Schlitten ziehen, zurueck."""

    def __init__(self, sk, dauer=2.2):
        self.sk, self.dauer = sk, dauer

    def pose(self, t):
        sk = self.sk
        pose = {"q": {}}
        heran = glatt(t / 0.30) * (1.0 - glatt((t - 1.75) / 0.40))
        q_brust = _oberkoerper(pose, sk, mischen(2.0, 9.0, heran), mischen(0.0, -8.0, heran),
                               mischen(-2.0, 20.0, heran), mischen(0.0, -12.0, heran))
        # Rechte Hand: von tief vor die Brust, Waffe gekippt
        nah = Vector((-0.09, -0.30, 1.17))
        rechts = HALTEN_RECHTS.lerp(nah, heran)
        rechte_q = ziel_hand_q(nicken=mischen(-48.0, 25.0, heran),
                               gieren=mischen(12.0, 35.0, heran),
                               rollen=mischen(0.0, -40.0, heran))
        # Schlitten: kurzer Ruck der rechten Hand nach vorn
        ruck_r = math.exp(-((t - 1.33) / 0.05) ** 2)
        rechts = rechts + Vector((0.0, -0.03 * ruck_r, 0.0))
        arm_greifen(sk, pose, -1, rechts, rechte_q, Vector((-0.5, 0.4, -0.6)))

        # Linke Hand: haengen, zur Huefte, hoch zum Griff, einschieben,
        # Schlitten ziehen, wieder haengen
        griff = rechts + rechte_q @ (OBEN_RUHE * -0.10) + Vector((0.02, 0.0, 0.0))
        tasche = Vector((0.20, 0.02, 0.97))
        schlitten = rechts + rechte_q @ (LAUF_RUHE * 0.10) + rechte_q @ (OBEN_RUHE * 0.05)
        punkte = [
            (0.00, None), (0.25, None), (0.55, tasche), (0.70, tasche),
            (0.98, griff - rechte_q @ (OBEN_RUHE * 0.06)), (1.08, griff),
            (1.18, griff), (1.30, schlitten), (1.40, schlitten + Vector((0.0, 0.06, 0.0))),
            (1.65, None), (2.20, None),
        ]
        linke_q_greifen = stuetz_hand_q(rechte_q)
        haengen = None
        for i in range(len(punkte) - 1):
            t0, p0 = punkte[i]
            t1, p1 = punkte[i + 1]
            if t0 <= t <= t1:
                s = ruck((t - t0) / max(t1 - t0, 1e-6))
                if p0 is None and p1 is None:
                    haengen = 1.0
                elif p0 is None or p1 is None:
                    ziel = p1 if p0 is None else p0
                    haengen = (1.0 - s) if p0 is None else s
                    _probe = {"q": dict(pose["q"]), "becken_pos": pose["becken_pos"]}
                    hand_h = arm_haengen(sk, _probe, 1, -2.0, 12.0, 15.0, koerper=q_brust)
                    pos = hand_h.lerp(ziel, 1.0 - haengen)
                    q_h = _probe["q"]["LeftHand"].slerp(linke_q_greifen, 1.0 - haengen)
                    arm_greifen(sk, pose, 1, pos, q_h, Vector((0.7, 0.3, -0.6)))
                    haengen = None
                    break
                else:
                    pos = p0.lerp(p1, s)
                    arm_greifen(sk, pose, 1, pos, linke_q_greifen, Vector((0.7, 0.3, -0.6)))
                    break
        if haengen is not None:
            arm_haengen(sk, pose, 1, -2.0, 12.0, 15.0, koerper=q_brust)
        return pose


# ----------------------------------------------------------------- Handy
#
# Aufs Handy schauen. Die rechte Hand haelt es vor der Brust, der
# Bildschirm zeigt zum Gesicht, der Kopf ist gesenkt. Im Spiel zaehlen
# davon nur rechter Arm und Kopf (Ebene Handy); Rumpf, linker Arm und
# Beine kommen aus der Grundebene, die Figur kann damit also gehen.
#
# Gemessen vom Boden, -Y ist vorn, +X links. Die Hand liegt rechts unter
# dem Handy; die Finger zeigen nach links vorn ueber seinen Ruecken.
HANDY_RECHTS = Vector((-0.065, -0.25, 1.20))     # Handgelenk
HANDY_FINGER = Vector((0.62, -0.55, 0.25))       # links, vorn, etwas hoch
HANDY_FLAECHE = Vector((0.0, 0.45, 0.89))        # Handflaeche: hoch und zurueck


def handy_hand_q(nicken=0.0, rollen=0.0):
    """Drehung der rechten Hand mit dem Handy.

    Ruhelage der rechten Hand (Spiegel der linken, siehe stuetz_hand_q):
    Finger nach -X, Handflaeche nach unten. nicken kippt die Hand quer zu
    den Fingern (Tippen), rollen dreht sie um die Fingerachse."""
    f = HANDY_FINGER.normalized()
    n = (HANDY_FLAECHE - f * HANDY_FLAECHE.dot(f)).normalized()
    q = quat_aus_paaren(Vector((-1.0, 0.0, 0.0)), Vector((0.0, 0.0, -1.0)), f, n)
    quer = f.cross(n).normalized()
    return Quaternion(f, math.radians(rollen)) @ Quaternion(quer, math.radians(nicken)) @ q


class Handy:
    """Rechte Hand mit dem Handy vor der Brust, Kopf gesenkt, ruhiges
    Atmen. Dreimal je Zyklus ein kurzer Ruck im Handgelenk - so sieht es
    nach Tippen aus, auch ohne Fingerknochen."""

    TIPPEN = (0.40, 1.30, 2.10)

    def __init__(self, sk, dauer=3.0):
        self.sk, self.dauer = sk, dauer

    def pose(self, t):
        sk = self.sk
        w = 2.0 * math.pi * t / self.dauer
        atem = math.sin(w)
        pose = {"q": {}}
        q_brust = _oberkoerper(pose, sk, 5.0, 0.0, 32.0 + 1.0 * math.sin(2.0 * w + 0.5),
                               2.0 * math.sin(w + 0.8), atem * 0.5)
        tipp = sum(math.sin(math.pi * min(1.0, max(0.0, (t - ab) / 0.14))) for ab in self.TIPPEN)
        hand = HANDY_RECHTS + Vector((0.0, 0.0, 0.003 * atem - 0.004 * tipp))
        hand_q = handy_hand_q(nicken=-3.0 * tipp, rollen=1.5 * math.sin(w))
        arm_greifen(sk, pose, -1, hand, hand_q, Vector((-0.5, 0.5, -0.7)))
        arm_haengen(sk, pose, 1, -2.0 + atem, 11.0, 14.0, koerper=q_brust)
        return pose


# ----------------------------------------------------------------- Selfie
#
# Die rechte Hand haelt das Handy auf Armlaenge vor das Gesicht hoch, die
# Handflaeche (und damit der Bildschirm) zeigt zum Gesicht. Das Handy legt
# RioHandyInHand im Spiel aufrecht in die Hand, die Kamera der Kamera-App
# sitzt darin. Der linke Arm, der Oberkoerper und der Kopf machen die
# Pose. Im Spiel zaehlen Oberkoerper, Kopf und Arme (Ebene Selfie), die
# Beine kommen aus der Grundebene.
#
# Ohne Fingerknochen: Posen nur mit Arm, Rumpf und Kopf.
SELFIE_RECHTS = Vector((-0.17, -0.46, 1.60))      # Handgelenk, rechts vor dem Gesicht
SELFIE_FINGER = Vector((0.25, 0.0, 1.0))          # hoch, etwas zur Mitte
SELFIE_ELLBOGEN = Vector((-0.55, 0.05, -0.85))    # nach unten aussen
SELFIE_GESICHT = Vector((0.0, -0.06, M.AUGEN))


def selfie_hand_q():
    """Rechte Hand mit dem Handy: Finger hoch, Handflaeche zum Gesicht."""
    n = (SELFIE_GESICHT - SELFIE_RECHTS).normalized()
    return quat_aus_paaren(Vector((-1.0, 0.0, 0.0)), Vector((0.0, 0.0, -1.0)),
                           SELFIE_FINGER.normalized(), n)


def linke_hand_q(finger, flaeche):
    """Linke Hand: Finger nach finger, Handflaeche nach flaeche.
    Ruhelage: Finger nach +X, Handflaeche nach unten."""
    return quat_aus_paaren(Vector((1.0, 0.0, 0.0)), Vector((0.0, 0.0, -1.0)),
                           finger.normalized(), flaeche.normalized())


class Selfie:
    """Selfie-Haltung, art: None (ohne Pose), "Winken", "Jubeln",
    "Laessig" (Hand hinter dem Kopf) oder "Stark" (Bizeps). Jeder Clip ist
    eine Schleife: die Bewegungen laufen ganzzahlig oft je Dauer."""

    def __init__(self, sk, art=None, dauer=3.0):
        self.sk, self.art, self.dauer = sk, art, dauer

    def pose(self, t):
        sk = self.sk
        w = 2.0 * math.pi * t / self.dauer
        atem = math.sin(w)
        art = self.art
        # Brust nicken (vor), gieren (links), Kopf nicken, gieren, rollen
        brust_n, brust_g, kopf_n, kopf_g, kopf_r = 2.0, -6.0, -4.0, -14.0, 0.0
        if art == "Winken":
            kopf_r = 6.0
        elif art == "Jubeln":
            brust_n, kopf_n, kopf_r = -5.0, -9.0, 4.0
        elif art == "Laessig":
            brust_g, kopf_n, kopf_r = -9.0, -8.0, 6.0
        elif art == "Stark":
            brust_n, brust_g = -4.0, -3.0
        pose = {"q": {}}
        q_brust = _oberkoerper(pose, sk, brust_n, brust_g, kopf_n, kopf_g, atem * 0.5)
        if kopf_r != 0.0:
            q_kopf = welt(kopf_g, kopf_n, kopf_r)
            pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.5)
            pose["q"]["Head"] = q_kopf

        # Rechts: das Handy, ruhig - die Kamera sitzt darin
        hand = SELFIE_RECHTS + Vector((0.0, 0.0, 0.002 * atem))
        arm_greifen(sk, pose, -1, hand, selfie_hand_q(), SELFIE_ELLBOGEN)

        # Links: die Pose
        if art == "Winken":
            # zweimal je Dauer, die Hand neben dem Kopf, Handflaeche nach vorn
            a = math.radians(24.0 * math.sin(2.0 * w))
            hand = Vector((0.27 + 0.015 * math.sin(2.0 * w), -0.14, 1.72))
            q = linke_hand_q(Vector((math.sin(a), 0.0, math.cos(a))), Vector((0.0, -1.0, 0.0)))
            arm_greifen(sk, pose, 1, hand, q, Vector((0.8, 0.2, -0.6)))
        elif art == "Jubeln":
            # Faust hoch, zweimal je Dauer nachgestossen
            p = 0.5 + 0.5 * math.sin(2.0 * w)
            hand = Vector((0.24, -0.08, 1.90 + 0.05 * p))
            q = linke_hand_q(Vector((0.0, 0.0, 1.0)), Vector((-0.3, -0.95, 0.0)))
            arm_greifen(sk, pose, 1, hand, q, Vector((1.0, 0.3, -0.3)))
        elif art == "Laessig":
            # Hand hinter dem Kopf, Ellbogen hoch nach aussen. (Die Hand an
            # der Huefte laege unter dem Selfie-Bild, das Handy ist zu nah.)
            hand = Vector((0.07, 0.13, 1.72 + 0.004 * atem))
            q = linke_hand_q(Vector((-1.0, 0.0, 0.25)), Vector((0.0, -1.0, 0.0)))
            arm_greifen(sk, pose, 1, hand, q, Vector((1.0, -0.15, 0.45)))
        elif art == "Stark":
            # Bizeps: Oberarm zur Seite, Faust zum Kopf, langsames Anspannen
            p = 0.5 - 0.5 * math.cos(w)
            hand = Vector((0.34 - 0.015 * p, -0.10, 1.66 + 0.02 * p))
            q = linke_hand_q(Vector((-0.55, 0.0, 0.83)), Vector((-0.9, 0.2, -0.3)))
            arm_greifen(sk, pose, 1, hand, q, Vector((1.0, 0.2, -0.2)))
        else:
            arm_haengen(sk, pose, 1, -2.0 + atem, 10.0, 14.0, koerper=q_brust)
        return pose


# ----------------------------------------------------------------- Faustschlaege
#
# Vier Schlaege fuer die Faust, alle aus der Deckung und zurueck in die
# Deckung, damit sie sich zu einer Kombo aneinanderreihen lassen:
#   Schlag1      Jab mit links (Fuehrhand), kurz und schnell
#   Schlag2      Gerade mit rechts, Hueftdrehung nach links
#   Schlag3      Haken mit links, Ellbogen auf Schulterhoehe (Abschluss)
#   SchlagSchwer rechter Schwinger mit Ausholen (Knopf halten)
# Im Spiel nur Oberkoerper, Kopf und Arme (Ebene Nahkampf), die Beine
# kommen aus der Grundebene - man kann im Schlagen gehen.
#
# Der Treffer-Zeitpunkt (Faust ganz vorn) steht als Anteil der Dauer in
# SCHLAG_TREFFER; RioFigurImport setzt dort ein Animation Event
# (NahkampfTreffer), dieselben Zahlen stehen dort. Wer hier eine Zeit
# aendert, aendert sie dort mit.
#
# Koordinaten wie ueberall hier: +X links, -Y vorn, +Z oben, Meter ueber
# dem Boden. Haende ohne Fingerknochen: "Finger" ist die Richtung der
# Knoechel, "Flaeche" die der Handflaeche.

DECKUNG_L = Vector((0.14, -0.25, 1.44))     # Fuehrhand (links), Handgelenk
DECKUNG_R = Vector((-0.12, -0.17, 1.45))    # Schlaghand (rechts), Handgelenk


def rechte_hand_q(finger, flaeche):
    """Rechte Hand: Knoechel nach finger, Handflaeche nach flaeche.
    Ruhelage: Finger nach -X, Handflaeche nach unten."""
    return quat_aus_paaren(Vector((-1.0, 0.0, 0.0)), Vector((0.0, 0.0, -1.0)),
                           finger.normalized(), flaeche.normalized())


def _deckung(seite):
    """Faust in der Deckung: Knoechel hoch und leicht vor, Handflaeche zur Mitte."""
    if seite > 0:
        return (DECKUNG_L, Vector((-0.15, -0.45, 0.88)), Vector((-0.9, -0.15, -0.3)), Vector((0.35, 0.15, -1.0)))
    return (DECKUNG_R, Vector((0.15, -0.45, 0.88)), Vector((0.9, -0.15, -0.3)), Vector((-0.35, 0.15, -1.0)))


def _gerade(seite, wo):
    """Faust vorn: Knoechel nach vorn, Handflaeche nach unten (gedreht)."""
    return (wo, Vector((0.0, -1.0, -0.05)), Vector((0.0, -0.05, -1.0)), Vector((seite * 0.55, 0.1, -0.6)))


# Je Schlag: Dauer, Schluessel (Anteil, Brust gieren, Brust nicken, links, rechts, Art des Wegs)
# Art: "an" = beschleunigt (Schlag), sonst weich. Gieren positiv dreht nach links.
SCHLAG_TREFFER = {"Schlag1": 0.36, "Schlag2": 0.40, "Schlag3": 0.45, "SchlagSchwer": 0.52}


def _schlag_schluessel(art):
    dl, dr = _deckung(1), _deckung(-1)
    eng_l = (DECKUNG_L + Vector((-0.03, 0.02, 0.04)), dl[1], dl[2], dl[3])
    eng_r = (DECKUNG_R + Vector((0.02, 0.02, 0.05)), dr[1], dr[2], dr[3])
    if art == "Schlag1":
        return 0.42, [
            (0.00, 0.0, 3.0, dl, dr, ""),
            (0.10, 4.0, 2.0, (DECKUNG_L + Vector((0.0, 0.03, -0.01)), dl[1], dl[2], dl[3]), dr, ""),
            (0.36, -18.0, 5.0, _gerade(1, Vector((0.08, -0.61, 1.47))), eng_r, "an"),
            (0.50, -14.0, 4.0, _gerade(1, Vector((0.10, -0.55, 1.46))), eng_r, ""),
            (1.00, 0.0, 3.0, dl, dr, ""),
        ]
    if art == "Schlag2":
        return 0.48, [
            (0.00, 0.0, 3.0, dl, dr, ""),
            (0.12, -6.0, 2.0, dl, (DECKUNG_R + Vector((0.0, 0.03, -0.01)), dr[1], dr[2], dr[3]), ""),
            (0.40, 28.0, 7.0, eng_l, _gerade(-1, Vector((-0.03, -0.62, 1.47))), "an"),
            (0.54, 24.0, 6.0, eng_l, _gerade(-1, Vector((-0.04, -0.56, 1.46))), ""),
            (1.00, 0.0, 3.0, dl, dr, ""),
        ]
    if art == "Schlag3":
        # Haken: Ellbogen raus auf Schulterhoehe, die Faust kommt von aussen
        haken_aus = (Vector((0.31, -0.24, 1.47)), Vector((-0.6, -0.75, 0.2)), Vector((0.0, 0.25, -1.0)), Vector((1.0, 0.25, 0.1)))
        haken = (Vector((0.03, -0.46, 1.50)), Vector((-0.85, -0.5, 0.05)), Vector((0.0, 0.25, -1.0)), Vector((1.0, 0.1, 0.15)))
        nach = (Vector((-0.04, -0.40, 1.49)), Vector((-0.9, -0.35, 0.05)), Vector((0.0, 0.3, -1.0)), Vector((1.0, 0.0, 0.1)))
        return 0.55, [
            (0.00, 0.0, 3.0, dl, dr, ""),
            (0.22, 14.0, 3.0, haken_aus, eng_r, ""),
            (0.45, -24.0, 6.0, haken, eng_r, "an"),
            (0.58, -30.0, 6.0, nach, eng_r, ""),
            (1.00, 0.0, 3.0, dl, dr, ""),
        ]
    # SchlagSchwer: weit ausholen (Faust ans Ohr, Brust nach rechts), dann
    # mit voller Drehung nach links leicht von oben durch
    aus = (Vector((-0.21, -0.04, 1.53)), Vector((0.2, -0.3, 0.93)), Vector((0.9, 0.0, -0.4)), Vector((-0.6, 0.6, 0.2)))
    durch = _gerade(-1, Vector((-0.02, -0.63, 1.42)))
    durch = (durch[0], Vector((0.0, -1.0, -0.18)), durch[2], durch[3])
    nach = _gerade(-1, Vector((0.02, -0.57, 1.40)))
    return 0.80, [
        (0.00, 0.0, 3.0, dl, dr, ""),
        (0.32, -22.0, -3.0, eng_l, aus, ""),
        (0.52, 38.0, 11.0, eng_l, durch, "an"),
        (0.64, 40.0, 10.0, eng_l, nach, ""),
        (1.00, 0.0, 3.0, dl, dr, ""),
    ]


def _hand_mischen(a, b, s):
    return (a[0].lerp(b[0], s), a[1].lerp(b[1], s), a[2].lerp(b[2], s), a[3].lerp(b[3], s))


class Faustschlag:
    """Ein Faustschlag aus Schluesseln (siehe _schlag_schluessel)."""

    def __init__(self, sk, art):
        self.sk, self.art = sk, art
        self.dauer, self.schluessel = _schlag_schluessel(art)

    def pose(self, t):
        sk = self.sk
        u = min(1.0, max(0.0, t / self.dauer))
        k = self.schluessel
        i = 0
        while i < len(k) - 2 and u > k[i + 1][0]:
            i += 1
        a, b = k[i], k[i + 1]
        s = (u - a[0]) / max(b[0] - a[0], 1e-6)
        s = min(1.0, max(0.0, s))
        # Der Schlag selbst beschleunigt bis zum Treffer, alles andere weich
        # "an": beschleunigt bis zum Treffer (schnellste Stelle am Ziel), dann
        # bremst der naechste Abschnitt ab - das gibt den Ruck beim Aufprall
        s = s * s if b[5] == "an" else ruck(s)
        gier = mischen(a[1], b[1], s)
        nick = mischen(a[2], b[2], s)
        pose = {"q": {}}
        # Kopf bleibt aufs Ziel gerichtet, die Brust dreht in den Schlag
        _oberkoerper(pose, sk, nick, gier, 2.0, 0.15 * gier)
        links = _hand_mischen(a[3], b[3], s)
        rechts = _hand_mischen(a[4], b[4], s)
        arm_greifen(sk, pose, 1, links[0], linke_hand_q(links[1], links[2]), links[3])
        arm_greifen(sk, pose, -1, rechts[0], rechte_hand_q(rechts[1], rechts[2]), rechts[3])
        return pose


# ----------------------------------------------------------------- Liegen
#
# Bauchlage, Robben, Hinlegen und Aufstehen. Im Spiel laufen diese Clips
# ohne die Waffenebenen: die Waffenhaltungen sind fuer einen aufrechten
# Oberkoerper gerechnet und braechen einen liegenden. Deshalb halten die
# Haende die Waffe hier selbst, im Anschlag nach vorn.
#
# Die Figur liegt mit der Brust ueber dem Drehpunkt der Steuerung, das
# Becken eine Handbreit dahinter. So bleibt der Koerper ungefaehr dort,
# wo der Kollider ist, und der Kopf ragt nicht weit hinaus.

LIEGEN_BECKEN = Vector((0.0, 0.30, 0.150))   # Hueftgelenk im Raum, knapp ueber dem Boden
LIEGEN_HEBEN = 24.0                          # Brust auf die Ellbogen gestuetzt, Grad
LIEGEN_HAND = Vector((0.05, -0.30, -0.05))   # rechtes Handgelenk gegen die rechte Schulter
ROBBEN_TEMPO = 0.55                          # m/s, gehoert zu proneSpeed der Steuerung
ROBBEN_DAUER = 1.30                          # s je Zyklus (zwei Zuege)


def liegend(gieren=0.0, heben=0.0, rollen=0.0):
    """Drehung eines liegenden Rumpfs: erst um die eigene Laengsachse
    rollen, dann flach hinlegen (heben richtet ihn um so viel Grad auf),
    dann im Raum gieren. welt() taugt dafuer nicht: dort waere das Rollen
    nach dem Hinlegen ein Gieren."""
    return rz(gieren) @ rx(90.0 - heben) @ rz(rollen)


def _voll(sk, pose):
    """Raumdrehung jedes Knochens, auch der, die die Pose ihrem Eltern
    ueberlaesst - so wie Skelett.stellen sie liest."""
    q = {}
    for n in sk.reihe:
        if n in pose["q"]:
            q[n] = pose["q"][n]
        else:
            e = sk.eltern[n]
            q[n] = q[e] if e is not None else Quaternion()
    return q


def posen_mischen(sk, a, b, s):
    """Zwei ganze Posen mischen: Drehungen auf dem kurzen Weg, Becken
    geradlinig."""
    qa, qb = _voll(sk, a), _voll(sk, b)
    pa = a.get("becken_pos", Vector())
    pb = b.get("becken_pos", Vector())
    pose = {"q": {}, "becken_pos": pa.lerp(pb, s)}
    for n in sk.reihe:
        x, y = qa[n], qb[n]
        if x.dot(y) < 0.0:
            y = Quaternion((-y.w, -y.x, -y.y, -y.z))
        pose["q"][n] = x.slerp(y, s)
    return pose


def _liegen(sk, zus=None):
    """Bauchlage, auf die Ellbogen gestuetzt, Waffe im Anschlag.

    zus (alle null, wenn nicht angegeben):
        x, y, h                Becken seitlich, nach hinten, hoeher
        b_gier, b_roll         Becken drehen
        c_heben, c_gier, c_roll  Brust aufrichten, drehen, rollen
        k_nick                 Kopf weiter vor
        anschlag               0..1: Haende an der Waffe (1) oder Robben (0)
        hand_l, hand_r         Handgelenke beim Robben, im Raum (Vector)
        bein_l, bein_r         Knoechel im Raum (Vector) statt gestreckt
        knie_l, knie_r         Knie-Richtung nach aussen (Robben)
    """
    z = zus or {}

    def plus(name):
        return z.get(name, 0.0)

    hips_kopf = sk.kopf_ruhe["Hips"]
    becken = LIEGEN_BECKEN + Vector((plus("x"), plus("y"), plus("h")))
    pose = {"q": {}, "becken_pos": becken - hips_kopf}
    q_b = liegend(plus("b_gier"), 0.0, plus("b_roll"))
    pose["q"]["Hips"] = q_b
    q_brust = liegend(plus("c_gier"), LIEGEN_HEBEN + plus("c_heben"), plus("c_roll"))
    pose["q"]["Spine"] = q_b.slerp(q_brust, 0.5)
    pose["q"]["Chest"] = q_brust
    # Der Kopf schaut nach vorn, nicht in den Boden: der Nacken streckt
    # sich, so weit er kann, die Augen tun den Rest.
    q_kopf = welt(plus("c_gier") * 0.5, 38.0 + plus("k_nick"), 0.0)
    pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.55)
    pose["q"]["Head"] = q_kopf
    pose["q"]["LeftShoulder"] = q_brust
    pose["q"]["RightShoulder"] = q_brust

    # Beine gestreckt nach hinten, leicht gespreizt, Zehen im Boden
    for seite in (1, -1):
        k = "Left" if seite > 0 else "Right"
        s = "_l" if seite > 0 else "_r"
        h, kn, a, l1, l2 = sk.bein[k]
        huefte = sk.kopf_im_raum(pose, k + "UpperLeg")
        knoechel = z.get("bein" + s)
        if knoechel is None:
            weg = (l1 + l2) * 0.965
            knoechel = huefte + Vector((seite * 0.17, 0.0, 0.0)) \
                + Vector((0.0, math.sqrt(max(0.0, weg * weg - 0.17 ** 2 - 0.035 ** 2)), -0.035))
        aussen = plus("knie" + s)
        knie = Vector((seite * (0.25 + aussen), 0.0, -1.0 + aussen * 0.6))
        bein_stellen(sk, pose, seite, knoechel, -150.0 + aussen * 40.0, seite * 18.0, 0.0, knie)

    # Arme: im Anschlag beide an der Waffe, sonst auf die Unterarme
    # gestuetzt, wie beim Robben
    anschlag = z.get("anschlag", 1.0)
    schulter_r = sk.kopf_im_raum(pose, "RightUpperArm")
    hand_r = schulter_r + LIEGEN_HAND + Vector((0.0, 0.0, 0.003 * plus("atem")))
    rechte_q = ziel_hand_q()
    hand_l = hand_r + Vector((0.055, 0.025, -0.045))
    linke_q = stuetz_hand_q(rechte_q)
    if anschlag < 1.0:
        rob_r = z.get("hand_r", hand_r)
        rob_l = z.get("hand_l", hand_l)
        hand_r = rob_r.lerp(hand_r, anschlag)
        hand_l = rob_l.lerp(hand_l, anschlag)
        # Beim Robben liegt die Waffe flach auf dem Unterarm
        flach = ziel_hand_q(nicken=-4.0, gieren=8.0, rollen=-70.0)
        rechte_q = flach.slerp(rechte_q, anschlag)
        offen = welt(-20.0, 0.0, 0.0) @ quat_aus_paaren(Vector((1, 0, 0)), Vector((0, 0, -1)),
                                                        Vector((0.25, -1.0, -0.1)), Vector((0, 0, -1)))
        linke_q = offen.slerp(linke_q, anschlag)
    arm_greifen(sk, pose, -1, hand_r, rechte_q, Vector((-0.55, 0.15, -1.0)))
    arm_greifen(sk, pose, 1, hand_l, linke_q, Vector((0.55, 0.15, -1.0)))
    return pose


class Liegen:
    """Bauchlage im Anschlag, ruhiges Atmen."""

    def __init__(self, sk, dauer=4.0):
        self.sk, self.dauer = sk, dauer

    def pose(self, t):
        w = 2.0 * math.pi * t / self.dauer
        atem = math.sin(w)
        return _liegen(self.sk, {"h": 0.004 * atem, "c_heben": 0.8 * atem, "atem": atem,
                                 "k_nick": 0.6 * math.sin(2 * w + 0.4)})


class Robben:
    """Vorwaerts auf den Unterarmen: links ziehen, rechtes Knie schiebt,
    dann umgekehrt. An Ort und Stelle gerechnet; was am Boden liegt, gleitet
    mit ROBBEN_TEMPO nach hinten, die Steuerung schiebt die Figur genau so
    schnell nach vorn."""

    def __init__(self, sk, dauer=ROBBEN_DAUER, tempo=ROBBEN_TEMPO):
        self.sk, self.dauer, self.tempo = sk, dauer, tempo
        self.zug = tempo * dauer * 0.5       # so weit gleitet eine Hand in einem Zug (0,36 m)

    def _glied(self, phase, ruhe, heben):
        """Ein Glied, das eine halbe Periode liegt (und nach hinten gleitet)
        und eine halbe vorgreift. phase 0..1, ruhe: Mitte des Wegs."""
        halb = self.zug * 0.5
        if phase < 0.5:
            s = phase / 0.5
            return ruhe + Vector((0.0, mischen(-halb, halb, s), 0.0))
        s = (phase - 0.5) / 0.5
        p = ruhe + Vector((0.0, mischen(halb, -halb, glatt(s)), 0.0))
        p.z += heben * math.sin(math.pi * s)
        return p

    def pose(self, t):
        sk = self.sk
        ph = (t / self.dauer) % 1.0
        w = 2.0 * math.pi * ph
        # Wer gerade zieht, auf dessen Seite neigt sich der Koerper
        seite = math.sin(w)
        z = {
            "x": -0.025 * seite, "h": 0.012 * abs(math.cos(w)) - 0.012,
            "b_roll": 5.0 * seite, "b_gier": 4.0 * seite,
            "c_heben": -9.0, "c_roll": -6.0 * seite, "c_gier": -5.0 * seite,
            "k_nick": 6.0, "anschlag": 0.0,
        }
        # Becken, Schultern und Hueften erst stellen, dann die Glieder
        # dazu suchen: dafuer einmal ohne sie rechnen.
        probe = _liegen(sk, dict(z, anschlag=1.0))
        sch_l = sk.kopf_im_raum(probe, "LeftUpperArm")
        sch_r = sk.kopf_im_raum(probe, "RightUpperArm")
        hu_l = sk.kopf_im_raum(probe, "LeftUpperLeg")
        hu_r = sk.kopf_im_raum(probe, "RightUpperLeg")
        boden_hand = 0.045
        # Links liegt in der ersten Haelfte, rechts in der zweiten
        z["hand_l"] = self._glied(ph, Vector((sch_l.x - 0.07, sch_l.y - 0.22, boden_hand)), 0.04)
        z["hand_r"] = self._glied((ph + 0.5) % 1.0,
                                  Vector((sch_r.x + 0.07, sch_r.y - 0.22, boden_hand)), 0.04)
        # Das Bein gegenueber zieht das Knie an, waehrend der Arm zieht
        for s, hu, sx, versatz in (("_r", hu_r, -1, 0.0), ("_l", hu_l, 1, 0.5)):
            anz = 0.5 - 0.5 * math.cos(2.0 * math.pi * ((ph + versatz) % 1.0))
            gestreckt = hu + Vector((sx * 0.17, 0.80, -0.035))
            angezogen = hu + Vector((sx * 0.36, 0.48, -0.03))
            z["bein" + s] = gestreckt.lerp(angezogen, anz)
            z["knie" + s] = 0.9 * anz
        return _liegen(sk, z)


def _knien(sk):
    """Halb unten: rechtes Knie am Boden, linker Fuss steht, Haende auf dem
    Weg zum Boden."""
    hips_kopf = sk.kopf_ruhe["Hips"]
    pose = {"q": {}, "becken_pos": Vector((0.0, 0.10, 0.50 - hips_kopf.z))}
    q_b = welt(0.0, 30.0, 0.0)
    pose["q"]["Hips"] = q_b
    q_brust = welt(0.0, 52.0, 0.0)
    pose["q"]["Spine"] = q_b.slerp(q_brust, 0.5)
    pose["q"]["Chest"] = q_brust
    q_kopf = welt(0.0, 30.0, 0.0)
    pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.5)
    pose["q"]["Head"] = q_kopf
    pose["q"]["LeftShoulder"] = q_brust
    pose["q"]["RightShoulder"] = q_brust
    # Links: Fuss steht vor, Knie hoch
    kn = fuss_auf_boden(-0.22, 0.0, 0.15, 10.0)
    bein_stellen(sk, pose, 1, kn, 0.0, 10.0, 0.0, Vector((0.3, -1.0, 0.0)))
    # Rechts: Knie am Boden, Fuss dahinter auf den Zehen
    bein_stellen(sk, pose, -1, Vector((-0.13, 0.42, 0.11)), -60.0, -8.0, 0.0,
                 Vector((-0.1, -0.6, -1.0)))
    for seite in (1, -1):
        arm_haengen(sk, pose, seite, 58.0, 14.0, 22.0, beuge=10.0, koerper=q_brust)
    return pose


def _stuetz(sk):
    """Auf Knien und Haenden, kurz bevor der Koerper ablegt."""
    hips_kopf = sk.kopf_ruhe["Hips"]
    pose = {"q": {}, "becken_pos": Vector((0.0, 0.26, 0.40 - hips_kopf.z))}
    q_b = welt(0.0, 62.0, 0.0)
    pose["q"]["Hips"] = q_b
    q_brust = welt(0.0, 74.0, 0.0)
    pose["q"]["Spine"] = q_b.slerp(q_brust, 0.5)
    pose["q"]["Chest"] = q_brust
    q_kopf = welt(0.0, 45.0, 0.0)
    pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.5)
    pose["q"]["Head"] = q_kopf
    pose["q"]["LeftShoulder"] = q_brust
    pose["q"]["RightShoulder"] = q_brust
    for seite in (1, -1):
        bein_stellen(sk, pose, seite, Vector((seite * 0.15, 0.78, 0.10)), -120.0, seite * 10.0,
                     0.0, Vector((seite * 0.15, -0.3, -1.0)))
    for seite in (1, -1):
        k = "Left" if seite > 0 else "Right"
        sch = sk.kopf_im_raum(pose, k + "UpperArm")
        hand = Vector((sch.x + seite * 0.03, sch.y - 0.12, 0.06))
        flach = quat_aus_paaren(Vector((seite, 0, 0)), Vector((0, 0, -1)),
                                Vector((seite * 0.2, -1.0, 0.0)), Vector((0, 0, -1)))
        arm_greifen(sk, pose, seite, hand, flach, Vector((seite * 0.6, 0.3, -0.2)))
    return pose


class Hinlegen:
    """Aus der Hocke in die Bauchlage: aufs Knie, Haende zum Boden, ablegen,
    in den Anschlag. Endet genau im ersten Bild von Liegen."""

    def __init__(self, sk, dauer=0.90):
        self.sk, self.dauer = sk, dauer
        self.k = [(0.0, Hocke(sk).pose(0.0)), (0.30, _knien(sk)), (0.56, _stuetz(sk)),
                  (dauer, Liegen(sk).pose(0.0))]

    def pose(self, t):
        return _schluesselposen(self.sk, self.k, t)


class Aufstehen:
    """Aus der Bauchlage hoch: abstuetzen, aufs Knie, in die Hocke. Endet in
    der Hocke; aus der steht die Figur im Spiel mit einer Ueberblendung auf."""

    def __init__(self, sk, dauer=0.80):
        self.sk, self.dauer = sk, dauer
        self.k = [(0.0, Liegen(sk).pose(0.0)), (0.26, _stuetz(sk)), (0.52, _knien(sk)),
                  (dauer, Hocke(sk).pose(0.0))]

    def pose(self, t):
        return _schluesselposen(self.sk, self.k, t)


def _schluesselposen(sk, k, t):
    for i in range(len(k) - 1):
        t0, a = k[i]
        t1, b = k[i + 1]
        if t <= t1:
            return posen_mischen(sk, a, b, ruck((t - t0) / max(t1 - t0, 1e-6)))
    return posen_mischen(sk, k[-1][1], k[-1][1], 0.0)


# ======================================================================
# Aufnehmen
# ======================================================================

def aufnehmen(sk, name, bewegung, dauer, zyklus, glaetten=None, kurven=None):
    """Rechnet die Animation Bild fuer Bild und schluesselt jedes.

    Bei einem Zyklus ist das letzte Bild gleich dem ersten, damit Unity
    die Schleife ohne Sprung schliesst.
    """
    import bpy
    arm_obj = sk.obj
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()
    akt = bpy.data.actions.new(name)
    akt.use_fake_user = True
    arm_obj.animation_data.action = akt

    bilder = max(1, int(round(dauer * FPS)))
    for i in range(bilder + 1):
        t = dauer * i / bilder
        if zyklus and i == bilder:
            t = 0.0
        pose = bewegung.pose(t)
        sk.stellen(pose)
        for pb in arm_obj.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=1 + i)
            if pb.name == "Hips":
                pb.keyframe_insert("location", frame=1 + i)

    if glaetten is not None:
        glaetten(akt)
    if kurven is not None:
        for kurve in kurven(akt):
            for k in kurve.keyframe_points:
                k.interpolation = "LINEAR"
    arm_obj.animation_data.action = None
    return akt


def alle(sk):
    """Alle Animationen: (Name, Bewegung, Dauer, Zyklus)."""
    g = gehen(sk)
    sl = schlendern(sk)
    sp = sprinten(sk)
    rn = rennen(sk)
    hg = hockengang(sk)
    st = Stand(sk)
    ziel = Zielen(sk)
    anlauf = Anlauf(sk, g, st)
    bremsen = Abbremsen(sk, g, st)
    leicht = Landung(sk, st, 0.0)
    schwer = Landung(sk, st, 1.0)
    pausen = [("StehenUmschauen", umschauen(st)), ("StehenGewicht", gewicht(st)),
              ("StehenStrecken", strecken(st))]
    return [
        ("Stehen", st, 4.0, True),
        ("Gehen", g, g.dauer, True),
        ("Schlendern", sl, sl.dauer, True),
        ("Sprinten", sp, sp.dauer, True),
        ("Rennen", rn, rn.dauer, True),
        ("Anlaufen", anlauf, anlauf.dauer, False),
        ("Abbremsen", bremsen, bremsen.dauer, False),
        ("Springen", Sprung(sk), 1.0, False),
        ("LandenLeicht", leicht, leicht.dauer, False),
        ("LandenSchwer", schwer, schwer.dauer, False),
        ("Ducken", Hocke(sk), 3.0, True),
        ("DuckenGehen", hg, hg.dauer, True),
    ] + [(n, p, p.dauer, False) for n, p in pausen] + [
        ("WaffeHalten", Halten(sk), 3.0, True),
        ("WaffeZielen", ziel, 2.0, True),
        ("WaffeNachladen", Nachladen(sk), 2.2, False),
        ("WaffeSchiessen", Schuss(sk), 0.30, False),
        ("WaffeSchiessenHueft", Schuss(sk, 0.35, hueft=True), 0.35, False),
        # Fuer den Zielbaum (Laufen im Anschlag). Im Spiel zaehlt davon nur
        # der Oberkoerper - die Beine kommen aus der Grundebene.
        ("WaffeGehen", Zielen(sk, g.dauer, g), g.dauer, True),
        ("WaffeRueckwaerts", Zielen(sk, g.dauer, g), g.dauer, True),
        ("WaffeLinks", Zielen(sk, g.dauer, g), g.dauer, True),
        ("WaffeRechts", Zielen(sk, g.dauer, g), g.dauer, True),
        # Haltungen: Bauchlage im Anschlag, Robben, Hinlegen, Aufstehen.
        # Im Spiel ohne Waffenebene - die Haende halten die Waffe selbst.
        ("Liegen", Liegen(sk), 4.0, True),
        ("Robben", Robben(sk), ROBBEN_DAUER, True),
        ("Hinlegen", Hinlegen(sk), 0.90, False),
        ("Aufstehen", Aufstehen(sk), 0.80, False),
        # Handy in der rechten Hand. Im Spiel nur rechter Arm und Kopf
        # (Ebene Handy), die Beine kommen aus der Grundebene.
        ("Handy", Handy(sk), 3.0, True),
        # Selfie: rechts das Handy hoch, links die Pose. Im Spiel Oberkoerper,
        # Kopf und Arme (Ebene Selfie), die Beine aus der Grundebene.
        ("Selfie", Selfie(sk), 3.0, True),
        ("SelfieWinken", Selfie(sk, "Winken", 1.2), 1.2, True),
        ("SelfieJubeln", Selfie(sk, "Jubeln", 1.0), 1.0, True),
        ("SelfieLaessig", Selfie(sk, "Laessig", 3.0), 3.0, True),
        ("SelfieStark", Selfie(sk, "Stark", 1.6), 1.6, True),
    ] + [
        # Faustschlaege fuer die Kombo (Ebene Nahkampf: Oberkoerper, Kopf,
        # Arme). Treffer-Zeitpunkt in SCHLAG_TREFFER.
        (n, Faustschlag(sk, n), Faustschlag(sk, n).dauer, False)
        for n in ("Schlag1", "Schlag2", "Schlag3", "SchlagSchwer")
    ]
