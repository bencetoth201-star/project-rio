"""Die Textur der Spielfigur: ein Bild fuer die ganze Figur.

Vorlage ist das Charakterblatt in vier Ansichten, abgelegt unter
Tools/blender/vorlage/charakterblatt.webp: offenes rotes Hawaiihemd mit cremefarbenen
Hibiskusblueten, dunkelgraue Boardshorts mit hellem Seitenstreifen,
Dreck und Loechern ueber dem Saum, Flip-Flops.

Warum ueberhaupt eine Textur. Bis hierhin war die Figur nur aus
einfarbigen Materialien gebaut, und alles, was ein Muster sein sollte,
war Geometrie: Blueten als Sterne aus Dreiecken, Risse als dunkle
Plaettchen, Augen als Klotz. So ist es auf der Vorlage nicht. Dort ist
der Koerper grob facettiert, aber Stoff, Druck und Gesicht sind gemalt -
und genau das macht sie sauber. Ein Muster aus Geometrie ist aus der
Naehe immer ein Basteln.

Ein Bild statt mehrerer, und ein Material statt zehn: auf dem Telefon
kostet jedes Material einen eigenen Zeichenaufruf je Figur. Der Atlas
ist 1024 x 1024 Pixel und so aufgeteilt (Pixel, oben links Null):

    HEMD     0..1024 x   0..400   Rumpf des Hemds, rundherum
    AERMEL   0..512  x 400..640   ein Aermel, rundherum
    BEIN   512..1024 x 400..720   ein Hosenbein, rundherum
    FLACH    0..512  x 640..768   einfarbige Felder, je 32 x 32
    GESICHT  0..256  x 768..1024  das Gesicht, von vorn
    BUND   256..1024 x 768..896   Hosenbund mit Kordel, rundherum

Wo ein Bereich rundherum laeuft, liegt die Naht auf einer Ringspalte
des Gitters - dort, wo ohnehin zwei Flaechen aneinanderstossen. Keine
Flaeche ueberspannt sie, und der Bereich wird an seiner Kante nicht
ueberlaufen. Der Hemdbereich ist so breit wie das Bild; dort uebernimmt
die Wiederholung der Textur den Rest.

Alles hier ist fest, nicht zufaellig: dieselbe Saat gibt dieselbe
Figur. Gemalt wird in sRGB, so wie die Farben auf der Vorlage stehen.
"""
import math
import os

import bpy
import numpy as np

import figur_masse as M

GROESSE = 1024
DATEI = "figur_textur.png"
MATERIAL = "RioFigurAtlas"

# Bereiche: x, y, Breite, Hoehe in Pixeln, y von oben
HEMD = (0, 0, 1024, 400)
AERMEL = (0, 400, 512, 240)
BEIN = (512, 400, 512, 320)
FLACH = (0, 640, 512, 128)
GESICHT = (0, 768, 256, 256)
BUND = (256, 768, 768, 128)

# ---------------------------------------------------------------- Farben
# Abgenommen von der Vorlage, sRGB. Die Hautfarbe muss im Gesichtsbereich
# und im einfarbigen Feld genau dieselbe sein, sonst steht am Uebergang
# zwischen Gesicht und Wange eine Kante.
HAUT = (0.590, 0.436, 0.322)
HEMD_ROT = (0.448, 0.158, 0.146)
HEMD_BLASS = (0.620, 0.330, 0.290)
CREME = (0.835, 0.720, 0.615)
BLUETE_MITTE = (0.520, 0.120, 0.115)
BLUETE_ADER = (0.640, 0.220, 0.200)
HOSE = (0.275, 0.298, 0.337)
HOSE_BUND = (0.215, 0.232, 0.265)
STREIFEN = (0.705, 0.665, 0.615)
KORDEL = (0.740, 0.710, 0.660)
DRECK = (0.355, 0.278, 0.215)
LOCH = (0.200, 0.120, 0.085)
LOCH_RAND = (0.470, 0.320, 0.220)
AUGE_DUNKEL = (0.090, 0.060, 0.050)
BRAUE = (0.165, 0.110, 0.080)
LIPPE = (0.540, 0.345, 0.290)

# Die einfarbigen Felder. Jedes Material, das kein Muster traegt, bekommt
# eines davon; alle seine Ecken zeigen auf die Feldmitte.
FELDER = {
    "haut": HAUT,
    "haar": (0.215, 0.148, 0.104),
    "haar_hell": (0.275, 0.190, 0.134),
    "haar_dunkel": (0.150, 0.102, 0.074),
    "sandale": (0.231, 0.169, 0.133),
    "sohle": (0.150, 0.110, 0.090),
    "dunkel": (0.090, 0.060, 0.050),
    "hemd": HEMD_ROT,
    "hose": HOSE,
    "hose_innen": (0.150, 0.160, 0.180),
}
FELD = 32

# Welche Materialien worauf abgebildet werden. Was hier fehlt, ist ein
# Fehler - lieber laut als eine Flaeche, die still auf Pixel (0, 0) zeigt.
EINFARBIG = {
    "slot_sandale": "sandale",
    "slot_sohle": "sohle",
    "slot_haar": "haar",
    "slot_haar_hell": "haar_hell",
    "slot_haar_dunkel": "haar_dunkel",
    "slot_auge": "dunkel",
    "slot_hose_innen": "hose_innen",
}

# Hoehenbereiche, auf die die rundum laufenden Bereiche abgebildet werden.
HEMD_Z = (M.HEMD_UNTEN - 0.060, M.SCHULTER_OBEN + 0.035)
AERMEL_X = (0.095, 0.425)
BEIN_Z = (M.SHORTS_UNTEN - 0.035, M.SCHRITT + 0.035)
BUND_Z = (M.SCHRITT, M.SHORTS_OBEN + 0.008)
GESICHT_X = 0.090
GESICHT_OBEN = 1.735
GESICHT_HOEHE = 0.180

# Halbachsen des Rumpfs fuer den Winkel um die Koerperachse. Mit dem
# blanken Winkel wuerden die Blueten auf Brust und Ruecken gestaucht und
# an den Seiten gedehnt, weil der Rumpf breiter als tief ist.
RUMPF_A, RUMPF_B = 0.190, 0.155


# ======================================================================
# Malen
# ======================================================================

def _glatt(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _rauschen(h, w, zy, zx, rng, oktaven=3):
    """Weiches Wertrauschen, waagerecht periodisch, 0..1."""
    summe = np.zeros((h, w))
    gewicht = 0.0
    amp = 1.0
    for _ in range(oktaven):
        g = rng.random((zy + 1, zx))
        y = np.arange(h) * zy / h
        x = np.arange(w) * zx / w
        y0 = np.floor(y).astype(int)
        x0 = np.floor(x).astype(int)
        fy = y - y0
        fx = x - x0
        fy = fy * fy * (3 - 2 * fy)
        fx = fx * fx * (3 - 2 * fx)
        x1 = (x0 + 1) % zx
        a = g[y0][:, x0]
        b = g[y0][:, x1]
        c = g[y0 + 1][:, x0]
        d = g[y0 + 1][:, x1]
        oben = a + (b - a) * fx[None, :]
        unten = c + (d - c) * fx[None, :]
        summe += amp * (oben + (unten - oben) * fy[:, None])
        gewicht += amp
        amp *= 0.5
        zy, zx = zy * 2, zx * 2
    return summe / gewicht


def _mischen(bild, farbe, alpha, ys, xs):
    """farbe ueber bild legen, an den Stellen ys/xs, mit Deckkraft alpha."""
    teil = bild[ys, xs]
    a = alpha[..., None]
    bild[ys, xs] = teil * (1.0 - a) + np.asarray(farbe) * a


def _fenster(bild, cx, cy, rx, ry, periodisch=True):
    """Die Pixelbereiche, die eine Form um (cx, cy) beruehrt - mit Umlauf."""
    h, w = bild.shape[:2]
    versaetze = (-w, 0, w) if periodisch else (0,)
    for v in versaetze:
        x0 = max(0, int(math.floor(cx + v - rx)) - 1)
        x1 = min(w, int(math.ceil(cx + v + rx)) + 2)
        y0 = max(0, int(math.floor(cy - ry)) - 1)
        y1 = min(h, int(math.ceil(cy + ry)) + 2)
        if x0 >= x1 or y0 >= y1:
            continue
        ys, xs = np.mgrid[y0:y1, x0:x1]
        yield ys, xs, cx + v


def _hibiskus(bild, cx, cy, rx, ry, drehung, deckkraft, verschleiss, rng):
    """Eine Hibiskusbluete: fuenf breite Blaetter, dunkle Mitte, Staubgefaess.

    rx und ry sind der Radius in Pixeln, waagerecht und senkrecht - sie
    unterscheiden sich, weil der Bereich auf dem Koerper nicht in beiden
    Richtungen gleich dicht liegt. Auf dem Stoff ist die Bluete rund.

    Die Kerben zwischen den Blaettern sind spitz, die Blattenden rund.
    So sieht ein Hibiskus aus, dessen Blaetter sich ueberlappen; mit
    runden Kerben wird es eine Wolke, mit tiefen ein Stern.
    """
    stempel = drehung + math.pi / 5 + rng.uniform(-0.35, 0.35)
    for ys, xs, mx in _fenster(bild, cx, cy, rx * 1.1, ry * 1.1):
        dx = (xs + 0.5 - mx) / rx
        dy = (ys + 0.5 - cy) / ry
        r = np.hypot(dx, dy)
        th = np.arctan2(dy, dx) - drehung
        sektor = 2.0 * math.pi / 5.0
        delta = th - np.round(th / sektor) * sektor
        t = delta / (sektor / 2.0)
        rand = 0.76 + 0.24 * np.sqrt(np.clip(1.0 - t * t, 0.0, 1.0))
        rand = rand * (1.0 + 0.035 * np.cos(3.0 * math.pi * t))

        pixel = 1.0 / min(rx, ry)
        innen = np.clip((rand - r) / (1.6 * pixel) + 0.5, 0.0, 1.0)
        if not innen.any():
            continue

        farbe = np.empty(r.shape + (3,))
        hell = 0.90 + 0.10 * np.clip(r / rand, 0.0, 1.0)
        farbe[:] = np.asarray(CREME)
        farbe *= hell[..., None]

        # Die Linien, an denen sich zwei Blaetter ueberlappen
        linie = _glatt(0.80, 0.97, np.abs(t)) * _glatt(0.15, 0.30, r)
        farbe = farbe * (1.0 - 0.16 * linie[..., None])

        # Adern laengs jedes Blatts, nach aussen auslaufend
        abstand = r * np.abs(np.sin(delta))
        ader = (1.0 - _glatt(0.010, 0.030, abstand)) * (1.0 - _glatt(0.20, 0.58, r))
        farbe = farbe * (1 - 0.7 * ader[..., None]) + np.asarray(BLUETE_ADER) * 0.7 * ader[..., None]

        # Dunkle Mitte
        mitte = 1.0 - _glatt(0.10, 0.22, r)
        farbe = farbe * (1 - mitte[..., None]) + np.asarray(BLUETE_MITTE) * mitte[..., None]

        # Das Staubgefaess: ein Stiel aus der Mitte, am Ende ein Knopf
        sx, sy = math.cos(stempel), math.sin(stempel)
        laenge = 0.64
        proj = np.clip(dx * sx + dy * sy, 0.0, laenge)
        quer = np.hypot(dx - proj * sx, dy - proj * sy)
        stiel = (1.0 - _glatt(0.016, 0.034, quer)) * (proj > 0.05)
        knopf = 1.0 - _glatt(0.045, 0.075, np.hypot(dx - laenge * sx, dy - laenge * sy))
        st = np.clip(stiel + knopf, 0.0, 1.0)
        farbe = farbe * (1 - st[..., None]) + np.asarray(BLUETE_MITTE) * st[..., None]

        # Ein Hauch dunklerer Rand, damit sich die Bluete vom Stoff loest
        kante = _glatt(0.0, 0.07, rand - r)
        farbe = farbe * (0.90 + 0.10 * kante[..., None])

        alpha = innen * deckkraft * verschleiss[ys, xs]
        _mischen(bild, farbe, alpha, ys, xs)


def _blatt(bild, cx, cy, laenge, breite, winkel, deckkraft, verschleiss):
    """Ein schmales Blatt mit Mittelrippe, wie sie zwischen den Blueten stehen."""
    for ys, xs, mx in _fenster(bild, cx, cy, laenge, laenge):
        dx = xs + 0.5 - mx
        dy = ys + 0.5 - cy
        s = (dx * math.cos(winkel) + dy * math.sin(winkel)) / laenge
        q = (-dx * math.sin(winkel) + dy * math.cos(winkel)) / breite
        huelle = np.sin(np.clip(s, 0.0, 1.0) * math.pi) ** 0.8
        drin = np.clip((huelle - np.abs(q)) * breite / 1.4 + 0.5, 0.0, 1.0)
        drin *= (s > 0.0) * (s < 1.0)
        if not drin.any():
            continue
        farbe = np.empty(s.shape + (3,))
        farbe[:] = np.asarray(CREME) * 0.95
        rippe = 1.0 - _glatt(0.05, 0.18, np.abs(q))
        farbe = farbe * (1 - 0.25 * rippe[..., None])
        _mischen(bild, farbe, drin * deckkraft * verschleiss[ys, xs], ys, xs)


def _streuen(anzahl, b, h, abstand, rng, versuche=4000):
    """Punkte mit Mindestabstand, waagerecht mit Umlauf (Poisson-Scheiben)."""
    punkte = []
    for _ in range(versuche):
        if len(punkte) >= anzahl:
            break
        x, y = rng.uniform(0, b), rng.uniform(0, h)
        gut = True
        for px, py in punkte:
            ddx = abs(px - x)
            ddx = min(ddx, b - ddx)
            if ddx * ddx + (py - y) ** 2 < abstand * abstand:
                gut = False
                break
        if gut:
            punkte.append((x, y))
    return punkte


def _stoff_rot(h, w, rng):
    """Der rote Grund: fleckig, an manchen Stellen ausgeblichen."""
    bild = np.empty((h, w, 3))
    bild[:] = np.asarray(HEMD_ROT)
    flecken = _rauschen(h, w, 3, 8, rng, 4)
    bild *= (0.90 + 0.18 * flecken)[..., None]
    blass = _glatt(0.58, 0.80, _rauschen(h, w, 2, 6, rng, 3)) * 0.42
    bild = bild * (1 - blass[..., None]) + np.asarray(HEMD_BLASS) * blass[..., None]
    bild += rng.normal(0.0, 0.010, (h, w, 1))
    return bild


def _blumenstoff(h, w, px_x, px_y, rng, anzahl, abstand_m, radius_m):
    """Roter Stoff mit Hibiskusdruck. px_x/px_y: Pixel je Meter."""
    bild = _stoff_rot(h, w, rng)
    verschleiss = 0.76 + 0.24 * _glatt(0.25, 0.65, _rauschen(h, w, 4, 10, rng, 3))

    # Gestreut wird in Metern; der Abstand gilt auf dem Stoff, nicht im Bild.
    b_m, h_m = w / px_x, h / px_y
    punkte = _streuen(anzahl, b_m, h_m, abstand_m, rng)
    for x_m, y_m in punkte:
        r_m = radius_m * rng.uniform(0.82, 1.12)
        dreh = rng.uniform(0, 2 * math.pi)
        deck = rng.uniform(0.90, 1.0)
        _hibiskus(bild, x_m * px_x, y_m * px_y, r_m * px_x, r_m * px_y,
                  dreh, deck, verschleiss, rng)
        if rng.random() < 0.30:
            w_blatt = dreh + rng.uniform(-0.6, 0.6)
            ax = x_m + math.cos(w_blatt) * r_m * 1.0
            ay = y_m + math.sin(w_blatt) * r_m * 1.0
            _blatt(bild, ax * px_x, ay * px_y, r_m * 0.75 * px_x,
                   r_m * 0.22 * px_x, w_blatt, deck * 0.9, verschleiss)
    return bild


def _hemd(rng):
    _, _, w, h = HEMD
    umfang = 1.18
    hoehe = HEMD_Z[1] - HEMD_Z[0]
    # Gross und locker verteilt wie auf der Vorlage: auf dem Ruecken
    # stehen dort fuenf Blueten, jede fast ein Drittel so breit wie er.
    bild = _blumenstoff(h, w, w / umfang, h / hoehe, rng,
                        anzahl=24, abstand_m=0.205, radius_m=0.068)
    # Saum: abgestossen und dunkler
    saum = _glatt(h - 14, h - 2, np.arange(h))[:, None, None]
    bild *= 1.0 - 0.22 * saum
    return bild


def _aermel(rng):
    _, _, w, h = AERMEL
    umfang = 0.48
    laenge = AERMEL_X[1] - AERMEL_X[0]
    bild = _blumenstoff(h, w, w / umfang, h / laenge, rng,
                        anzahl=5, abstand_m=0.19, radius_m=0.062)
    # Aermelsaum, ebenfalls abgestossen
    saum = _glatt(h - 26, h - 4, np.arange(h))[:, None, None]
    bild *= 1.0 - 0.22 * saum
    return bild


def _hosenstoff(h, w, rng):
    bild = np.empty((h, w, 3))
    bild[:] = np.asarray(HOSE)
    bild *= (0.93 + 0.12 * _rauschen(h, w, 3, 6, rng, 4))[..., None]
    bild += rng.normal(0.0, 0.009, (h, w, 1))
    return bild


def _streifen(bild, mitte_x, halb, y0=0, y1=None):
    """Der helle Seitenstreifen mit dunkleren Kanten, mit Umlauf."""
    h, w = bild.shape[:2]
    y1 = h if y1 is None else y1
    xs = np.arange(w) + 0.5
    d = np.abs(xs - mitte_x)
    d = np.minimum(d, w - d)
    drin = np.clip(halb - d + 0.5, 0.0, 1.0)
    kante = np.clip(1.2 - np.abs(d - halb), 0.0, 1.0) * 0.5
    teil = bild[y0:y1]
    teil[:] = teil * (1 - drin[None, :, None]) + np.asarray(STREIFEN) * drin[None, :, None]
    teil *= (1.0 - kante)[None, :, None]


def _loch(bild, cx, cy, gr, rng):
    """Ein Loch im Stoff: unregelmaessige Raute, dunkel, mit ausgefranstem Rand."""
    zacken = rng.uniform(0.7, 1.15, 7)
    for ys, xs, mx in _fenster(bild, cx, cy, gr * 1.6, gr * 1.6, periodisch=False):
        dx = (xs + 0.5 - mx) / gr
        dy = (ys + 0.5 - cy) / gr
        th = np.arctan2(dy, dx)
        idx = ((th + math.pi) / (2 * math.pi) * 7).astype(int) % 7
        raute = (np.abs(dx) + np.abs(dy) * 1.15) / zacken[idx]
        rand = np.clip((1.45 - raute) * gr / 1.5, 0.0, 1.0)
        kern = np.clip((1.0 - raute) * gr / 1.2, 0.0, 1.0)
        _mischen(bild, LOCH_RAND, rand * 0.85, ys, xs)
        _mischen(bild, LOCH, kern, ys, xs)


def _bein(rng):
    """Ein Hosenbein, rundherum. Spalte 0 ist die Aussenseite.

    u laeuft vom Streifen aussen ueber hinten (0,25), innen (0,5) und
    vorne (0,75) zurueck zum Streifen. v laeuft vom Schritt zum Saum.
    """
    _, _, w, h = BEIN
    bild = _hosenstoff(h, w, rng)
    px = w / 0.58
    # 3,4 cm breit und ein Stueck nach vorn geschoben: auf der Vorlage
    # sieht man ihn auch von vorn am Rand des Hosenbeins.
    _streifen(bild, -0.025 * w, 0.017 * px)

    # Dreck: nach unten zunehmend, vorne und an den Seiten mehr als hinten
    v = (np.arange(h) + 0.5) / h
    u = (np.arange(w) + 0.5) / w
    vorne = 0.55 + 0.45 * np.cos((u - 0.75) * 2 * math.pi) ** 2
    # Kraeftig wie auf der Vorlage: die untere Haelfte ist dort braun
    # verschmiert, nicht nur angehaucht.
    maske = _glatt(0.30, 0.90, v)[:, None] * vorne[None, :]
    flecken = _glatt(0.30, 0.70, _rauschen(h, w, 3, 7, rng, 4))
    dreck = np.clip(maske * (0.50 + 0.80 * flecken), 0.0, 0.90)
    bild = bild * (1 - dreck[..., None]) + np.asarray(DRECK) * dreck[..., None]

    # Loecher: eines vorne innen ueber dem Saum, ein kleines hinten
    _loch(bild, 0.64 * w, 0.72 * h, 0.026 * px, rng)
    _loch(bild, 0.30 * w, 0.80 * h, 0.016 * px, rng)

    # Ausgefranster Saum
    faeden = _glatt(h - 22, h - 6, np.arange(h))[:, None] * (rng.random(w) > 0.45)[None, :]
    bild = bild * (1 - 0.45 * faeden[..., None]) + np.asarray(STREIFEN) * 0.45 * faeden[..., None] * 0.6
    return bild


def _bund(rng):
    """Hosenbund rundherum: Streifen an beiden Hueften, Kordel vorne."""
    _, _, w, h = BUND
    bild = _hosenstoff(h, w, rng)
    px = w / 1.05
    _streifen(bild, -0.018 * w, 0.017 * px)
    _streifen(bild, w * 0.518, 0.017 * px)

    # Der Bund selbst: dunkler, oben eine helle Kante
    y = np.arange(h) + 0.5
    bund = 1.0 - _glatt(18, 22, y)
    bild = bild * (1 - bund[:, None, None]) + np.asarray(HOSE_BUND) * bund[:, None, None]
    bild[0:2] *= 1.12

    # Hosenschlitz vorne
    vorne = w * 0.75
    xs = np.arange(w) + 0.5
    naht = (1.0 - _glatt(0.6, 1.6, np.abs(xs - vorne)))[None, :] * (y > 24)[:, None]
    bild *= 1.0 - 0.35 * naht[..., None]

    # Kordel: zwei Enden aus zwei Oesen, leicht auseinander
    for seite in (-1, 1):
        ox = vorne + seite * 7.0
        _mischen(bild, AUGE_DUNKEL, np.ones((5, 5)) * 0.8,
                 *np.mgrid[10:15, int(ox) - 2:int(ox) + 3])
        punkte = []
        for i in range(40):
            t = i / 39.0
            punkte.append((ox + seite * (2.0 + 5.0 * t * t), 13 + 82 * t))
        for px_, py_ in punkte:
            for ys, xs_, mx in _fenster(bild, px_, py_, 2.4, 2.4, periodisch=False):
                d = np.hypot(xs_ + 0.5 - mx, ys + 0.5 - py_)
                _mischen(bild, KORDEL, np.clip(2.0 - d, 0.0, 1.0), ys, xs_)
        ex, ey = punkte[-1]
        for ys, xs_, mx in _fenster(bild, ex, ey + 2, 4, 4, periodisch=False):
            d = np.hypot(xs_ + 0.5 - mx, ys + 0.5 - (ey + 2))
            _mischen(bild, KORDEL, np.clip(3.4 - d, 0.0, 1.0) * 0.95, ys, xs_)
    return bild


def _gesicht(rng):
    """Das Gesicht, von vorn gemalt. Rand und Grund sind reine Hautfarbe.

    Die Vorlage zeigt einen muede blickenden Jungen: schwere Oberlider,
    dichte dunkle Brauen, schmaler ernster Mund. Gemalt sind nur die
    Zuege; die Form - Nase, Wangen, Kinn - kommt aus dem Gitter.
    """
    _, _, w, h = GESICHT
    bild = np.empty((h, w, 3))
    bild[:] = np.asarray(HAUT)
    px = w / (2 * GESICHT_X)

    def pos(x, z):
        return (x + GESICHT_X) * px, (GESICHT_OBEN - z) * px

    ys, xs = np.mgrid[0:h, 0:w]
    X = (xs + 0.5) / px - GESICHT_X
    Z = GESICHT_OBEN - (ys + 0.5) / px

    def weich(rx, rz, x0, z0):
        return np.clip(1.0 - ((X - x0) / rx) ** 2 - ((Z - z0) / rz) ** 2, 0, 1)

    # Schatten: Augenhoehlen, unter den Augen, Wangen, unter der Unterlippe
    schatten = np.zeros((h, w))
    for s in (-1, 1):
        schatten += 0.16 * weich(0.026, 0.016, s * 0.030, 1.688) ** 1.2
        schatten += 0.07 * weich(0.020, 0.008, s * 0.031, 1.669)
        schatten += 0.04 * weich(0.016, 0.040, s * 0.056, 1.630)
    schatten += 0.07 * weich(0.016, 0.006, 0.0, 1.592)
    schatten += 0.05 * weich(0.006, 0.020, -0.012, 1.655)
    bild *= (1.0 - np.clip(schatten, 0, 0.35))[..., None]

    # Augen: mandelfoermig, schwere Oberlider, dunkle Iris
    for s in (-1, 1):
        mx, mz = s * 0.031, 1.6805
        sx = (X - mx) / 0.0135
        oben = 0.0046 * np.clip(1 - sx * sx, 0, 1) ** 0.75
        unten = 0.0038 * np.clip(1 - sx * sx, 0, 1) ** 0.9
        dz = Z - mz
        drin = np.clip((np.minimum(oben - dz, dz + unten)) * px / 1.2 + 0.5, 0, 1)
        drin *= np.abs(sx) < 1
        weiss = np.empty((h, w, 3))
        weiss[:] = (0.760, 0.700, 0.640)
        iris_d = np.hypot(X - mx - s * 0.001, Z - mz - 0.0006)
        iris = np.clip((0.0045 - iris_d) * px + 0.5, 0, 1)
        pupille = np.clip((0.0018 - iris_d) * px + 0.5, 0, 1)
        weiss = weiss * (1 - iris[..., None]) + np.array((0.170, 0.100, 0.070)) * iris[..., None]
        weiss = weiss * (1 - pupille[..., None]) + np.array((0.04, 0.03, 0.03)) * pupille[..., None]
        bild = bild * (1 - drin[..., None]) + weiss * drin[..., None]
        # Oberlid: dicker dunkler Strich, aussen etwas verlaengert
        lid_z = mz + oben
        lid = np.clip(1.4 - np.abs(Z - lid_z) * px, 0, 1) * (np.abs(sx) < 1.12)
        bild = bild * (1 - lid[..., None]) + np.asarray(AUGE_DUNKEL) * lid[..., None]
        # Lidfalte darueber
        falte_z = mz + oben + 0.0042
        falte = np.clip(1.0 - np.abs(Z - falte_z) * px / 1.2, 0, 1) * (np.abs(sx) < 0.9) * 0.35
        bild *= (1 - falte)[..., None]
        # Unterlid, schwach
        unt = np.clip(1.0 - np.abs(Z - (mz - unten)) * px, 0, 1) * (np.abs(sx) < 0.85) * 0.25
        bild *= (1 - unt)[..., None]

    # Brauen: dicht, innen kraeftiger, leicht gewoelbt
    for s in (-1, 1):
        innen_x, aussen_x = 0.010, 0.052
        t = np.clip((np.abs(X) - innen_x) / (aussen_x - innen_x), 0, 1)
        auf_seite = (X * s > innen_x - 0.002) & (X * s < aussen_x + 0.002)
        mitte_z = 1.7005 + 0.0028 * np.sin(t * math.pi * 0.85) - 0.0012 * t
        dicke = 0.0046 * (1 - t) + 0.0026 * t
        braue = np.clip((dicke - np.abs(Z - mitte_z)) * px / 1.3 + 0.5, 0, 1)
        braue *= auf_seite
        braue *= np.clip((aussen_x - np.abs(X)) * px / 2 + 0.5, 0, 1)
        haar = 0.85 + 0.15 * rng.random((h, w))
        bild = bild * (1 - braue[..., None]) + np.asarray(BRAUE) * (braue * haar)[..., None]

    # Nasenloecher
    for s in (-1, 1):
        nl = np.clip(1.0 - ((X - s * 0.0085) / 0.0040) ** 2 - ((Z - 1.6335) / 0.0022) ** 2, 0, 1)
        bild *= (1 - 0.55 * nl)[..., None]

    # Mund: schmal, Mundwinkel leicht nach unten
    sx = X / 0.0205
    linie_z = 1.6050 - 0.0011 * sx * sx
    am_mund = np.clip(1 - sx * sx, 0, 1)
    ober = np.clip(((linie_z + 0.0042 * am_mund ** 0.6 * (1 - 0.25 * np.exp(-(sx / 0.18) ** 2))) - Z) * px + 0.5, 0, 1)
    ober *= (Z > linie_z) * (np.abs(sx) < 1)
    unter = np.clip((Z - (linie_z - 0.0050 * am_mund ** 0.7)) * px + 0.5, 0, 1)
    unter *= (Z < linie_z) * (np.abs(sx) < 1)
    bild = bild * (1 - 0.8 * ober[..., None]) + np.asarray(LIPPE) * 0.92 * 0.8 * ober[..., None]
    bild = bild * (1 - 0.8 * unter[..., None]) + np.asarray(LIPPE) * 0.8 * unter[..., None]
    spalt = np.clip(1.3 - np.abs(Z - linie_z) * px, 0, 1) * np.clip(1.15 - np.abs(sx), 0, 1)
    bild = bild * (1 - spalt[..., None]) + np.array((0.25, 0.14, 0.12)) * spalt[..., None]

    # Rand garantiert hautfarben
    rand = 4
    bild[:rand] = HAUT
    bild[-rand:] = HAUT
    bild[:, :rand] = HAUT
    bild[:, -rand:] = HAUT
    return bild


def _flach():
    _, _, w, h = FLACH
    bild = np.zeros((h, w, 3))
    for i, farbe in enumerate(FELDER.values()):
        sp, ze = i % (w // FELD), i // (w // FELD)
        bild[ze * FELD:(ze + 1) * FELD, sp * FELD:(sp + 1) * FELD] = farbe
    return bild


def malen(ziel_ordner, saat=22):
    """Malt den Atlas und speichert ihn als PNG neben die Figur."""
    rng = np.random.default_rng(saat)
    atlas = np.zeros((GROESSE, GROESSE, 3))
    for bereich, maler in ((HEMD, _hemd), (AERMEL, _aermel), (BEIN, _bein),
                           (BUND, _bund), (GESICHT, _gesicht)):
        x, y, w, h = bereich
        atlas[y:y + h, x:x + w] = maler(rng)
    x, y, w, h = FLACH
    atlas[y:y + h, x:x + w] = _flach()
    atlas = np.clip(atlas, 0.0, 1.0)

    pfad = os.path.join(ziel_ordner, DATEI)
    name = "RioFigurTextur"
    if name in bpy.data.images:
        bpy.data.images.remove(bpy.data.images[name])
    bild = bpy.data.images.new(name, GROESSE, GROESSE, alpha=False)
    rgba = np.ones((GROESSE, GROESSE, 4), dtype=np.float32)
    rgba[..., :3] = atlas[::-1]
    bild.pixels.foreach_set(rgba.ravel())
    bild.filepath_raw = pfad
    bild.file_format = "PNG"
    bild.save()
    return bild


# ======================================================================
# UVs
# ======================================================================

def _uv(bereich, u, v):
    """Ort im Bereich (u, v von oben) -> UV im Atlas (v von unten)."""
    x, y, w, h = bereich
    return (x + u * w) / GROESSE, 1.0 - (y + v * h) / GROESSE


def _feld_uv(name):
    i = list(FELDER).index(name)
    _, _, w, _ = FLACH
    sp, ze = i % (w // FELD), i // (w // FELD)
    x, y = FLACH[0] + (sp + 0.5) * FELD, FLACH[1] + (ze + 0.5) * FELD
    return x / GROESSE, 1.0 - y / GROESSE


def _naechster(winkel, bezug):
    """winkel um volle Umdrehungen so verschieben, dass er bei bezug liegt."""
    return winkel + 2 * math.pi * round((bezug - winkel) / (2 * math.pi))


def _rundherum(punkte, winkel_von, u_versatz=0.0):
    """u fuer eine Flaeche, deren Ecken um eine Achse liegen.

    Der Winkel jeder Ecke wird an den Winkel der Flaechenmitte
    herangezogen. Sonst bekaeme eine Flaeche an der Naht Ecken mit u nahe
    0 und nahe 1 und wuerde die ganze Textur rueckwaerts ueberstreichen.
    """
    mitte = [sum(c) / len(punkte) for c in zip(*punkte)]
    wm = winkel_von(mitte)
    us = []
    for p in punkte:
        w = _naechster(winkel_von(p), wm)
        us.append(w / (2 * math.pi) + u_versatz)
    # Die ganze Flaeche in eine Umdrehung schieben, die bei ihrer Mitte liegt
    schub = math.floor(wm / (2 * math.pi) + u_versatz)
    return [u - schub for u in us]


def _klemmen(x):
    return min(1.0, max(0.0, x))


def _uv_flaeche(teil, mat, punkte, normale):
    """Die UVs einer Flaeche, je nach Teil und Material."""
    if mat == "slot_hemd" and teil.startswith("Arm_"):
        def winkel(p):
            return math.atan2(p[1], -(p[2] - M.SCHULTER))
        us = _rundherum(punkte, winkel)
        return [_uv(AERMEL, _klemmen(u),
                    _klemmen((abs(p[0]) - AERMEL_X[0]) / (AERMEL_X[1] - AERMEL_X[0])))
                for u, p in zip(us, punkte)]

    if mat == "slot_hemd":
        def winkel(p):
            return math.atan2(p[1] / RUMPF_B, p[0] / RUMPF_A)
        us = _rundherum(punkte, winkel)
        hz = HEMD_Z[1] - HEMD_Z[0]
        # Keine Klemme waagerecht: der Hemdbereich ist so breit wie das
        # Bild, die Textur wiederholt sich dort nahtlos.
        return [_uv(HEMD, u, _klemmen((HEMD_Z[1] - p[2]) / hz))
                for u, p in zip(us, punkte)]

    if mat == "slot_shorts" and teil.startswith("Bein_"):
        seite = 1 if teil.endswith("_1") else -1
        x_bein = seite * M.HUEFT_BREITE * 0.26

        def winkel(p):
            return math.atan2(p[1], (p[0] - x_bein) * seite)
        us = _rundherum(punkte, winkel)
        hz = BEIN_Z[1] - BEIN_Z[0]
        return [_uv(BEIN, _klemmen(u), _klemmen((BEIN_Z[1] - p[2]) / hz))
                for u, p in zip(us, punkte)]

    if mat == "slot_shorts":
        def winkel(p):
            return math.atan2(p[1] / RUMPF_B, p[0] / RUMPF_A)
        us = _rundherum(punkte, winkel)
        hz = BUND_Z[1] - BUND_Z[0]
        return [_uv(BUND, _klemmen(u), _klemmen((BUND_Z[1] - p[2]) / hz))
                for u, p in zip(us, punkte)]

    if mat == "slot_haut":
        if teil in ("Kopf", "Nase") and normale[1] < -0.25:
            return [_uv(GESICHT,
                        _klemmen((p[0] + GESICHT_X) / (2 * GESICHT_X)),
                        _klemmen((GESICHT_OBEN - p[2]) / GESICHT_HOEHE))
                    for p in punkte]
        return [_feld_uv("haut")] * len(punkte)

    if mat in EINFARBIG:
        return [_feld_uv(EINFARBIG[mat])] * len(punkte)

    raise KeyError(f"{teil}: Material {mat} hat keinen Platz im Atlas")


def atlas_material(bild):
    """Das eine Material der Figur: Atlas in die Grundfarbe, matt."""
    if MATERIAL in bpy.data.materials:
        return bpy.data.materials[MATERIAL]
    mat = bpy.data.materials.new(MATERIAL)
    mat.use_nodes = True
    baum = mat.node_tree
    bsdf = next(n for n in baum.nodes if n.type == "BSDF_PRINCIPLED")
    tex = baum.nodes.new("ShaderNodeTexImage")
    tex.image = bild
    tex.interpolation = "Linear"
    baum.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if "Roughness" in bsdf.inputs:
        bsdf.inputs["Roughness"].default_value = 0.9
    for name_spec in ("Specular IOR Level", "Specular"):
        if name_spec in bsdf.inputs:
            bsdf.inputs[name_spec].default_value = 0.1
            break
    return mat


def umstellen(teile, bild=None):
    """Gibt jedem Teil UVs in den Atlas und ersetzt seine Materialien.

    Muss vor dem Verbinden laufen: nur dann ist noch bekannt, aus welchem
    Teil eine Flaeche stammt - und ein Aermel wird anders abgewickelt als
    der Hemdrumpf, obwohl beide dasselbe Material tragen.
    """
    if bild is None:
        bild = bpy.data.images["RioFigurTextur"]
    atlas = atlas_material(bild)
    for t in teile:
        mesh = t.data
        if not mesh.uv_layers:
            mesh.uv_layers.new(name="UVMap")
        uvs = mesh.uv_layers.active.data
        namen = [m.name if m else "" for m in mesh.materials]
        for poly in mesh.polygons:
            mat = namen[poly.material_index] if namen else ""
            punkte = [tuple(mesh.vertices[mesh.loops[li].vertex_index].co)
                      for li in poly.loop_indices]
            werte = _uv_flaeche(t.name, mat, punkte, tuple(poly.normal))
            for li, uv in zip(poly.loop_indices, werte):
                uvs[li].uv = uv
        mesh.materials.clear()
        mesh.materials.append(atlas)
        for poly in mesh.polygons:
            poly.material_index = 0
