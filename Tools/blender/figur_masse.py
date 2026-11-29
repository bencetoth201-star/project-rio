"""Die Masse der Spielfigur, in Metern.

Eine Spielfigur ist nicht einfach ein Mensch in klein. Wenn die Proportionen
nicht stimmen, sieht jede Animation falsch aus, die Kamera sitzt auf der
falschen Hoehe, und Tueren, Autos und Treppen passen nicht. Deshalb stehen
die Zahlen hier an einer Stelle und nicht verstreut im Generator.

Grundlage sind anthropometrische Mittelwerte fuer einen Mann von 1,80 m,
angepasst an die Vorgabe: 17 oder 18 Jahre alt, schlank, muskuloes. Das
heisst gegenueber dem Mittelwert vor allem: schmalere Taille, etwas
schmalere Hueften, Schultern verhaeltnismaessig breit.

Alle Hoehen sind Abstaende vom Boden. Breiten sind volle Breiten, nicht
Halbachsen.
"""

# ---------------------------------------------------------------- Gesamt
GROESSE = 1.80

# ---------------------------------------------------------------- Hoehen
# Die Kette Scheitel - Kinn - Schulter - Ellbogen - Handgelenk - Schritt -
# Knie - Knoechel ist das Geruest. Alles andere haengt daran.
SCHEITEL      = 1.800
AUGEN         = 1.680     # Kamerahoehe fuer die Ego-Perspektive
KINN          = 1.560     # Kopfhoehe also 24 cm, macht 7,5 Koepfe
NACKEN        = 1.545     # Halsansatz unten am Schaedel
SCHULTER_OBEN = 1.490     # Oberkante Schulter, da sitzt der Hals auf
SCHULTER      = 1.460     # Schultergelenk, Drehpunkt des Arms
BRUST         = 1.330
TAILLE        = 1.080
HUEFTE        = 0.950     # Huftgelenkhoehe, Drehpunkt des Beins: Becken
SCHRITT       = 0.840     # Schritthoehe, da teilen sich die Beine
KNIE          = 0.480
KNOECHEL      = 0.070
BODEN         = 0.000

# ---------------------------------------------------------------- Arme
# Die Arme werden ueber Segmentlaengen beschrieben, nicht ueber Hoehen.
# Das ist kein Detail: die Figur steht im T-Pose, die Arme sind waagerecht,
# und eine "Ellbogenhoehe" gibt es dabei nicht. Aus Hoehen bei haengendem
# Arm abgeleitet kam eine Armspanne von 2,00 m heraus - 20 cm zu lang.
#
# Fingerspitze zu Fingerspitze entspricht ungefaehr der Koerpergroesse;
# daran wird unten geprueft.
OBERARM_LAENGE  = 0.300   # Schultergelenk bis Ellbogen
UNTERARM_LAENGE = 0.255   # Ellbogen bis Handgelenk
HAND_LAENGE     = 0.185   # Handgelenk bis Fingerspitze

# ---------------------------------------------------------------- Breiten
# Breiter als der anatomische Mittelwert. Eine Spielfigur wird fast immer
# von schraeg hinten gesehen und aus einiger Entfernung; dabei wirkt eine
# korrekt gebaute Figur schmaechtig. Die Schultern tragen das am meisten,
# deshalb liegen sie am weitesten ueber dem Mittelwert.
SCHULTERBREITE = 0.372    # Schultergelenk zu Schultergelenk, nicht Aussenkante
SCHULTER_AUSSEN = 0.478   # sichtbare Breite ueber die Deltamuskeln
BRUST_BREITE   = 0.368
BRUST_TIEFE    = 0.248
TAILLE_BREITE  = 0.302    # schlank: deutlich schmaler als die Brust
TAILLE_TIEFE   = 0.195
HUEFT_BREITE   = 0.328
HUEFT_TIEFE    = 0.210

HALS_DICKE     = 0.115
KOPF_BREITE    = 0.150
KOPF_TIEFE     = 0.205
KOPF_HOEHE     = KINN_BIS_SCHEITEL = SCHEITEL - KINN

OBERARM_DICKE  = 0.114    # muskuloes, aber schlank
# Unterarm, Handgelenk und Waden sind bewusst etwas kraeftiger als beim
# echten Menschen. Anatomisch genaue Werte sehen im Low-Poly-Stil spindelig
# aus: ein Arm, der zum Handgelenk auf zwei Drittel zulaeuft, wird bei acht
# Seitenflaechen zur Klinge. Die Referenzfigur hat denselben Zuschlag.
UNTERARM_DICKE = 0.100
HANDGELENK_DICKE = 0.068
HAND_BREITE    = 0.100
HAND_DICKE     = 0.052

# Die Beine wurden mit dem Oberkoerper mitverbreitert. Bleiben sie beim
# anatomischen Mittelwert, waehrend die Schultern aufgehen, wirken sie wie
# Stelzen unter einem zu grossen Koerper.
OBERSCHENKEL_DICKE = 0.178
KNIE_DICKE         = 0.120
WADE_DICKE         = 0.142
KNOECHEL_DICKE     = 0.092
FUSS_LAENGE        = 0.265
FUSS_BREITE        = 0.108

# ---------------------------------------------------------------- Kleidung
# Die Figur traegt Shorts und ein T-Shirt, wie auf den Referenzbildern aus
# der Favela. Das sind die Hoehen, an denen das Material wechselt.
SHIRT_UNTEN    = 0.990    # Saum des T-Shirts
SHIRT_AERMEL   = 1.290    # Ende des kurzen Aermels am Oberarm
SHORTS_UNTEN   = 0.620    # Knielange Shorts, wie auf den Bildern
SCHUH_OBEN     = 0.150    # Oberkante Sneaker

# ---------------------------------------------------------------- Aufloesung
# Wie viele Seiten die Roehren haben. Der Stil lebt von sichtbaren Facetten;
# zu viele Seiten und es wird rund, zu wenige und es wird eckig statt
# kantig. Acht ist der Punkt, an dem man die Facetten sieht und die Form
# trotzdem liest.
SEITEN_ARM  = 8
SEITEN_BEIN = 8
SEITEN_RUMPF = 10


def pruefen():
    """Rechnet die Kette nach. Faengt Tippfehler in den Zahlen oben."""
    fehler = []

    if abs(SCHEITEL - GROESSE) > 1e-6:
        fehler.append(f"Scheitel {SCHEITEL} passt nicht zur Groesse {GROESSE}")

    kette = [
        ("Scheitel", SCHEITEL), ("Augen", AUGEN), ("Kinn", KINN),
        ("Nacken", NACKEN), ("Schulter oben", SCHULTER_OBEN),
        ("Schulter", SCHULTER), ("Brust", BRUST), ("Taille", TAILLE),
        ("Huefte", HUEFTE), ("Schritt", SCHRITT), ("Knie", KNIE),
        ("Knoechel", KNOECHEL), ("Boden", BODEN),
    ]
    # Die Hoehen muessen streng fallen; sonst steckt irgendwo ein Zahlendreher
    for (na, ha), (nb, hb) in zip(kette, kette[1:]):
        if hb >= ha:
            fehler.append(f"{nb} ({hb}) liegt nicht unter {na} ({ha})")

    # Armspanne entspricht ungefaehr der Koerpergroesse
    arm = OBERARM_LAENGE + UNTERARM_LAENGE + HAND_LAENGE
    spanne = SCHULTERBREITE + 2 * arm
    if abs(spanne - GROESSE) > 0.06:
        fehler.append(f"Armspanne {spanne:.2f} m weicht zu stark von "
                      f"{GROESSE:.2f} m ab")

    # Kopfhoehe: ein Koerper ist etwa 7,5 Koepfe hoch
    koepfe = GROESSE / KOPF_HOEHE
    if not 7.0 <= koepfe <= 8.0:
        fehler.append(f"Koerper ist {koepfe:.1f} Koepfe hoch, erwartet 7 bis 8")

    return fehler, kette, koepfe, spanne


if __name__ == "__main__":
    fehler, kette, koepfe, spanne = pruefen()
    print(f"Figur {GROESSE:.2f} m, {koepfe:.1f} Koepfe hoch, "
          f"Armspanne {spanne:.2f} m\n")
    for name, h in kette:
        print(f"  {name:<16} {h:6.3f} m")
    print()
    if fehler:
        print("FEHLER:")
        for f in fehler:
            print("  -", f)
        raise SystemExit(1)
    print("Masse in sich stimmig.")
