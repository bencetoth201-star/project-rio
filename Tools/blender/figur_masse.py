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

# ------------------------------------------------- Beugung in der Ruhelage
# Die Ruhelage ist der Nullpunkt, auf den Unity den Humanoid-Avatar
# einmisst. Eine fremde Animation kommt umso genauer an, je naeher unsere
# Ruhelage an der des Rigs liegt, von dem sie stammt.
#
# Mixamos Rig steht in T-Haltung mit vollstaendig gestrecktem Ellbogen und
# rund 4,5 Grad Beugung im Knie. Mit diesen Werten weicht unsere Figur bei
# denselben Clips im Mittel 1 Grad am Bein und 5 bis 8 Grad am Arm ab -
# nachgemessen gegen Mixamos eigenes Skelett im selben Projekt.
#
# Ein paar Grad Beugung in den Ellbogen dazuzugeben klingt richtig: eine
# exakt gestreckte Gliedmasse laesst offen, in welcher Ebene sie sich
# beugt. Gemessen war es aber schlechter, 6,3 gegen 5,9 Grad im Mittel.
# Der gemeinsame Nullpunkt wiegt schwerer als die Eindeutigkeit der Ebene.
# Deshalb steht der Ellbogen hier gerade.
ELLBOGEN_BEUGUNG = 0.0    # Grad, Ellbogen nach hinten
KNIE_BEUGUNG     = 5.0    # Grad, Knie nach vorn

# ---------------------------------------------------------------- Breiten
# Breiter als der anatomische Mittelwert. Eine Spielfigur wird fast immer
# von schraeg hinten gesehen und aus einiger Entfernung; dabei wirkt eine
# korrekt gebaute Figur schmaechtig. Die Schultern tragen das am meisten,
# deshalb liegen sie am weitesten ueber dem Mittelwert.
# Die sichtbare Statur ist schmaler als frueher: der Spieler ist jetzt ein
# schlaksiger Siebzehnjaehriger, kein durchtrainierter Mann. Geaendert sind
# nur die Huellmasse - SCHULTERBREITE und HUEFT_BREITE bleiben, weil an
# ihnen die Gelenke haengen. Damit bleibt das Skelett Zeichen fuer Zeichen
# dasselbe, und die auf Mixamo eingemessene Umrechnung gilt unveraendert
# weiter.
SCHULTERBREITE = 0.372    # Schultergelenk zu Schultergelenk, nicht Aussenkante
SCHULTER_AUSSEN = 0.424   # sichtbare Breite ueber die Deltamuskeln
BRUST_BREITE   = 0.330
# Flacher als vorher (0,216): mit den Aufschlaegen im Rumpf war der
# Brustkorb 26 cm tief - tiefer als Mixamos Testfigur, fuer die alle
# Animationen gemacht sind. Arme, die dort vor der Brust kreuzen, liefen
# bei uns durch Brust und Hemd. Der Junge auf dem Charakterblatt ist
# ohnehin duenn.
BRUST_TIEFE    = 0.196
TAILLE_BREITE  = 0.268    # schlank: deutlich schmaler als die Brust
TAILLE_TIEFE   = 0.172
HUEFT_BREITE   = 0.328
HUEFT_TIEFE    = 0.210

# Vorlage fuer alle Huellmasse ab dem 02.12.2026 ist das Charakterblatt
# (Tools/blender/vorlage/charakterblatt.webp): ein duenner Siebzehnjaehriger, schmaler Hals, schmale
# Glieder. Gelenke und Knochen bleiben, wo sie sind - nur die Huelle
# wird duenner, die Mixamo-Umrechnung gilt unveraendert weiter.
HALS_DICKE     = 0.094
# Wie weit der Kragen am Hals offen steht. Ein Kragen liegt nicht
# an: zwischen Stoff und Hals passt ein Finger, sonst sieht er aus
# wie angeklebt.
HALS_DICKE_KRAGEN = 0.158
KOPF_BREITE    = 0.150
# Der Schaedel war mit 0,205 m ein Langschaedel: 37 Prozent tiefer
# als breit, und von der Seite las sich das als Ei. Ein Kopf ist
# ungefaehr ein Viertel tiefer als breit.
KOPF_TIEFE     = 0.190
KOPF_HOEHE     = KINN_BIS_SCHEITEL = SCHEITEL - KINN

# Am 02.12.2026 um knapp einen Zentimeter angehoben. Anatomisch waren
# die alten 0,102 m richtig, im Bild aber nicht: neben einer Hand mit
# ausmodellierten Fingern wirkte der Arm wie ein Stock, der in einem
# Handschuh steckt. Detail an einer Stelle verlangt Masse an der
# naechsten - sonst verschiebt sich nur, was zuerst auffaellt.
OBERARM_DICKE  = 0.098    # duenn wie auf der Vorlage
# Unterarm, Handgelenk und Waden sind bewusst etwas kraeftiger als beim
# echten Menschen. Anatomisch genaue Werte sehen im Low-Poly-Stil spindelig
# aus: ein Arm, der zum Handgelenk auf zwei Drittel zulaeuft, wird bei acht
# Seitenflaechen zur Klinge. Die Referenzfigur hat denselben Zuschlag.
UNTERARM_DICKE = 0.086
HANDGELENK_DICKE = 0.064
HAND_BREITE    = 0.100
HAND_DICKE     = 0.052
# Wo an der Hand die Finger ansetzen. An einer echten Hand ist die
# Mittelhand etwas laenger als der laengste Finger: 9,5 zu 9,0 cm bei
# 18,5 cm Gesamtlaenge. Haelftig geteilt wirken die Finger zu lang und
# die Hand wie eine Kralle.
MITTELHAND_LAENGE = 0.095

# Die Beine wurden mit dem Oberkoerper mitverbreitert. Bleiben sie beim
# anatomischen Mittelwert, waehrend die Schultern aufgehen, wirken sie wie
# Stelzen unter einem zu grossen Koerper.
OBERSCHENKEL_DICKE = 0.150
KNIE_DICKE         = 0.097
WADE_DICKE         = 0.106
KNOECHEL_DICKE     = 0.070
FUSS_LAENGE        = 0.265
FUSS_BREITE        = 0.108

# ---------------------------------------------------------------- Kleidung
# Die Anfangskleidung: offenes Hawaiihemd ueber nacktem Oberkoerper,
# Badeshorts mit hellem Seitenstreifen, Flip-Flops. Das sind die Hoehen,
# an denen das Material wechselt oder ein Kleidungsstueck anfaengt.
SHORTS_OBEN    = 1.005    # Bund der Badeshorts, sitzt auf der Huefte
SHORTS_UNTEN   = 0.590    # Saum, eine Handbreit ueber dem Knie
HEMD_OBEN      = 1.470    # Schulternaht, gleich unter dem Schulterdach
HEMD_UNTEN     = 0.925    # Saum, haengt eine Handbreit ueber den Bund
HEMD_AERMEL    = 1.300    # Ende des kurzen Aermels am Oberarm
SOHLE_DICK     = 0.020    # Dicke der Flip-Flop-Sohle

# ---------------------------------------------------------------- Aufloesung
# Wie viele Seiten die Roehren haben. Der Stil lebt von sichtbaren Facetten;
# zu viele Seiten und es wird rund, zu wenige und es wird eckig statt
# kantig. Acht ist der Punkt, an dem man die Facetten sieht und die Form
# trotzdem liest.
SEITEN_ARM  = 8
# Zehn statt acht: bei acht Seiten und kantigen Ringen sahen die nackten
# Beine aus wie aufeinandergestapelte Kisten. Die Vorlage hat glatte,
# schlanke Beine. (Die Arme bleiben bei acht - die Naht des Aermels im
# Atlas liegt auf der Ringspalte unter der Achsel, und die gibt es nur
# bei acht Seiten.)
SEITEN_BEIN = 10
SEITEN_RUMPF = 10
# Der Kopf braucht mehr als die Glieder. Bei acht Seiten liegt
# vorne eine Kante und daneben je eine Flaeche vom Nasenruecken bis
# zum Ohr - darauf hat kein Auge Platz, und das Gesicht bleibt ein
# Ei. Zwoelf ist der Punkt, an dem Stirn, Wange und Schlaefe eigene
# Flaechen haben und der Schaedel trotzdem facettiert bleibt.
SEITEN_KOPF = 12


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
