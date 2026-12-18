# Project Rio · 01 Canarinho

Vier einzeln kombinierbare Artikel für die Spielfigur aus `Assets/RioFigur/Modelle/figur.fbx`. Jede Zeile steht für einen eigenen Kauf und einen eigenen Ausrüstungsplatz.

| Artikel | ID | Shop-Kategorie | Dreiecke |
|---|---|---|---:|
| [Trikot](Trikot/) | `rio01_trikot` | 0 · Oberteil | 1.500 |
| [Cargoshorts](Cargoshorts/) | `rio01_cargoshorts` | 1 · Hose | 1.366 |
| [Flip-Flops als Paar](FlipFlops/) | `rio01_flipflops` | 2 · Schuhe | 828 |
| [Cap](Cap/) | `rio01_cap` | 3 · Accessoire | 1.104 |

## In Blender anprobieren

[Canarinho_Anprobe.blend](Canarinho_Anprobe.blend) in Blender 5.3 öffnen. Im Outliner **Skelett** auswählen und unter **Objekteigenschaften → Benutzerdefinierte Eigenschaften** die vier Schalter mit der Kennung **01** umlegen. Jeder Schalter wechselt unabhängig zwischen dem neuen und dem ursprünglichen Teil. Bei ausgeschalteter Cap ist die Kurzhaarfrisur sichtbar. Für eine bewegte Vorschau die Zeitleiste starten. Die ursprüngliche Spielfigur im Unity-Projekt bleibt unverändert.

## Einzelteile für die Produktion

In jedem Artikelordner liegen das bearbeitbare Blender-Modell, FBX und GLB mit eingebetteter Textur, die separate Farbtextur und ein transparentes Shopbild `Icon.png` mit 640 × 640 Pixeln. Die Einzelmodelle enthalten jeweils ein Kleidungs-Mesh und das passende Referenzskelett in Ruhepose. Der gemeinsame Ursprung liegt am Boden. Das Trikot hat die Rückennummer 10. Das R-Wappen ist ein eigenständiges Motiv für Project Rio.

[Artikel.json](Artikel.json) enthält Kennungen, Kategorien, Geometriedaten und die verwendeten Knochen. Für die spätere Unity-Anbindung pro Artikel nur eine Modellvariante importieren und den SkinnedMeshRenderer dem Spielerskelett zuordnen. Das gemeinsame Skelett der Figur steuert alle vier Teile. Die bisherigen Kleidungsflächen sind im Originalmesh enthalten und müssen beim Wechsel entsprechend der Anprobe ausgeblendet oder ersetzt werden. Die Cap ist für Haar_Kurz ausgelegt.

Die Kauf- und Ausrüstungslogik ist in diesem Modellpaket noch nicht mit dem Unity-Shop verknüpft. Es wurden keine Preise festgelegt.

## Ansichten

[Von vorn](Canarinho.png) · [Von hinten](Rueckseite.png)
