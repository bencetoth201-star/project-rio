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

def fuss_auf_boden(boden_punkt, nicken, seite_x, gieren=0.0):
    """Knoechelposition fuer einen Fuss, dessen Sohle am Boden haengt.

    boden_punkt: wo der Knoechel stuende, laege der Fuss flach (nur
    vorn/hinten zaehlt, als Wert entlang -Y). nicken < 0: Ferse hoch, der
    Fuss dreht um den Ballen; nicken > 0: Zehen hoch, er dreht um die
    Ferse. So bleibt der Punkt, der den Boden beruehrt, wo er ist.
    """
    w = math.radians(nicken)
    if nicken >= 0.0:
        drehpunkt = boden_punkt - FERSE_HINTER
        vf, vz = FERSE_HINTER, KNOECHEL_HOCH
    else:
        drehpunkt = boden_punkt + BALLEN_VOR
        vf, vz = -BALLEN_VOR, KNOECHEL_HOCH
    f = drehpunkt + vf * math.cos(w) - vz * math.sin(w)
    z = vf * math.sin(w) + vz * math.cos(w)
    richtung = rz(gieren) @ VORN
    return Vector((seite_x, 0.0, 0.0)) + richtung * f + Vector((0, 0, z))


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
            return fuss_auf_boden(boden, nick, x, gier), nick, zehe, True
        s = (phase - self.stand) / (1.0 - self.stand)
        a0 = fuss_auf_boden(self.hinten, self.abstoss, x, gier)
        nick_ende = self.ferse if not self.ferse_hoch else -self.ferse_hoch
        a1 = fuss_auf_boden(self.vorn, nick_ende, x, gier)
        schwung_dauer = self.dauer * (1.0 - self.stand)
        boden_v = -self.tempo * (rz(gier) @ VORN)
        p = hermite(a0, boden_v, a1, boden_v, s, schwung_dauer)
        p.z = mischen(a0.z, a1.z, s) + self.heben * math.sin(math.pi * s) ** 1.2 \
            * (1.0 - 0.35 * s)
        nick = mischen(self.abstoss, nick_ende, ruck(min(1.0, s * 1.15)))
        zehe = -self.abstoss * (1.0 - glatt(s / 0.35)) \
            + max(0.0, -nick_ende) * glatt((s - 0.7) / 0.3)
        return p, nick, zehe, False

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


class Stand:
    """Stehen: Atmen, Gewicht wandert langsam, Blick wandert ein wenig."""

    def __init__(self, sk, dauer=4.0):
        self.sk, self.dauer = sk, dauer

    def pose(self, t):
        sk = self.sk
        w = 2.0 * math.pi * t / self.dauer
        atem = math.sin(w)            # ein Atemzug je Zyklus
        hips_kopf = sk.kopf_ruhe["Hips"]
        x = 0.012 * math.sin(w)
        hoehe = 0.940 + 0.002 * atem
        pose = {"q": {}, "becken_pos": Vector((x, 0.004, hoehe - hips_kopf.z))}
        q_b = welt(1.5 * math.sin(w), 1.0, -1.8 * math.sin(w))
        pose["q"]["Hips"] = q_b
        q_brust = welt(-1.0 * math.sin(w), 1.5 - 1.2 * atem, 1.0 * math.sin(w))
        pose["q"]["Spine"] = q_b.slerp(q_brust, 0.5)
        pose["q"]["Chest"] = q_brust
        q_kopf = welt(4.0 * math.sin(w + 1.2), 0.5 + 1.2 * math.sin(2 * w + 0.4), 0.0)
        pose["q"]["Neck"] = q_brust.slerp(q_kopf, 0.5)
        pose["q"]["Head"] = q_kopf
        pose["q"]["LeftShoulder"] = q_brust
        pose["q"]["RightShoulder"] = q_brust
        # Fuesse stehen fest, leicht auswaerts, links etwas vor
        for seite, vor in ((1, 0.025), (-1, -0.025)):
            g = seite * 9.0
            kn = fuss_auf_boden(vor, 0.0, seite * 0.105, g)
            bein_stellen(sk, pose, seite, kn, 0.0, g, 0.0,
                         rz(g) @ VORN + Vector((seite * 0.15, 0, 0)))
        for seite in (1, -1):
            arm_haengen(sk, pose, seite, -2.0 + 1.0 * atem, 11.0 + 0.8 * atem,
                        13.0, koerper=q_brust)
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
    sp = sprinten(sk)
    hg = hockengang(sk)
    ziel = Zielen(sk)
    return [
        ("Stehen", Stand(sk), 4.0, True),
        ("Gehen", g, g.dauer, True),
        ("Sprinten", sp, sp.dauer, True),
        ("Springen", Sprung(sk), 1.0, False),
        ("Ducken", Hocke(sk), 3.0, True),
        ("DuckenGehen", hg, hg.dauer, True),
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
    ]
