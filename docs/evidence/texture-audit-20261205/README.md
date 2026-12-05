# Textur-Audit, erster Lauf im Haupteditor (5.12.2026)

Auftrag: [#229](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/229). Der Test prüft jede beim Eintreffen sichtbare Fläche eines Gebiets gegen ihre Stufe und listet, was noch Textur- oder Formarbeit braucht.

## Regeln

| Stufe | Flächen | Textur | Texeldichte | Facetten |
|---|---|---|---|---|
| Hauptweg/nah | Wege, Wände und Objekte über 1,5 m bis 4 m neben dem Hauptweg, Figuren | ≥ 1024² | ≥ 128 px/m | ≤ 15° |
| Nebenweg/klein | übriger erreichbarer Bereich, Dinge bis 1,5 m | ≥ 512² | ≥ 64 px/m | ≤ 22,5° |
| Ferne | mehr als 8 m von begehbarem Boden | ≥ 256² | ≥ 32 px/m | ≤ 30° |

- Entfernung hat Vorrang vor Größe: Ein kleines Ding außer Reichweite darf 256² haben („entfernte, nicht nah erreichbare Flächen“).
- Der Hauptweg führt von der Ankunft zu den Durchgängen des Gebiets (wie der Core sie öffnet), zu Personen, Gegnern, Beute und Story-Orten: Breitensuche über das Core-`CanStand`-Raster (1 m), danach wie ein Spieler geradeaus geglättet. Maßgeblich ist der Fußabdruck der Dreiecke von oben, nicht die Bounding-Box.
- Durchfallen: keine Textur, Textur kleiner als die Stufe (gemessen an der Pixelmenge: 2048 × 512 zählt wie 1024²), echtes Detail unter der halben Stufe (Verhältnis benachbarter Oktaven: erkennt hochskalierte und weiche Texturen, auch in Atlanten), Struktur unter 0,08 (relativer Farbkontrast und beleuchtetes Normal-Map-Relief zusammen), zu dunkel eingefärbt, zu geringe Texeldichte, Unity-Grundkörper als Platzhalter, nackte Blockformen, kantig gestufte Rundungen, grobe Formen aus wenigen Dreiecken.
- Ausgenommen: Grasbüschel als passive Streu-Assets (Owner, 5.12.2026), leuchtende Durchgangs- und Warnsignale, Effekt-Shader und transparente Flächen ohne Textur. Alpha-getestete Karten (Blätter, Farne) werden nur über ihre Textur bewertet. Bewertet wird jede Farbschicht, die der Shader tatsächlich nutzt; Normal Maps zählen nur mit aktivem Schlüsselwort und in ihrer eingestellten Stärke.
- Texturen werden über die GPU zurückgelesen (auch komprimierte, nicht lesbare Importe), nicht lesbare Meshes über ihre GPU-Puffer.

## Ablauf und Kalibrierung

Sieben Läufe über alle 15 Gebiete im Haupteditor mit privater Kunst (Unity 6000.6.8f1, Ziel Android):

1. Erster Lauf: Werte gegen echte Kunst geprüft. Daraufhin: Dreiecke pro m² durch Facettenwinkel ersetzt (große Architektur fiel sonst pauschal durch), Kontrast relativ statt absolut (dunkle Materialien), Texeldichte an der 6,5-m-Spielkamera ausgerichtet (128/64/32 px/m), GPU-Kopie ohne Halbtexel-Unschärfe.
2. Zweiter Lauf mit Grasbüschel-Ausnahme, Normal-Map-Relief, Fasen- und Achteckregel, Seitenhöhle erreichbar.
3. Dritter Lauf mit gemeinsamem Strukturmaß aus Farbe und Relief.
4. Ein unabhängiges Review fand unter anderem: kein Hauptweg in Wald- und Reisegebieten (Ausgänge fehlten), Bounding-Box statt Dreiecks-Fußabdruck (Hänge rund um das Feld galten als Hauptweg), zu lasche Hochskalier-Schwelle (vierfach hochskalierte Texturen bestanden), L-förmige Routen, ignorierte Normal-Map-Stärke und Shader-Schlüsselwörter, die falsche Schicht beim Aschegrund und Durchgangsbögen, die als Signal übersprungen wurden. Alle Punkte sind mit Tests behoben, die gegen den alten Stand rot waren (vierter Lauf).
5. Der vierte Lauf zeigte zwei Folgefehler: Die schärfere Detailschwelle hielt Atlas-Texturen (Inseln auf dunklem Grund) für verwaschen, und die Bärenhöhle hatte ohne ihr Nest keinen Hauptweg (die neue Prüfung auf einen Hauptweg schlug an). Seither vergleicht die Detailmessung benachbarte Oktaven, und Story-Orte des Core zählen als Ziele des Hauptwegs. 
6. CodeRabbit (PR #230, Stand `48df855`) fand 17 Punkte; berechtigt und behoben: ungerade Texturgrößen (513 px) und Ränder nicht kachelnder Texturen zählten als Detail, gemessene Nulldichte galt als „unbekannt“, Tönung aus Property-Blocks und Inhalt von Detailkarten wurden nicht geprüft, dieselbe Textur in zwei Bindungen wurde nur einmal bewertet, Transparenz hing an der Render-Queue statt am Oberflächentyp, Routen-Abkürzungen prüften nicht jede gekreuzte Zelle, nicht erreichbare Ausgänge fielen stillschweigend weg, die Übersicht mischte ältere Läufe, unlesbare Meshes bestanden still, ein Bericht wurde vor der Gültigkeitsprüfung geschrieben, Aschenzoll wird jetzt über den echten Waldübergang erreicht. Ein parallel gepushter CodeRabbit-Autofix (`0de1d94`) setzte dieselben Befunde ungeprüft in Unity um; übernommen wurde die im Haupteditor geprüfte Fassung `39cac3c` mit vier daraus angepassten Tests. Abweichend vom Autofix gilt Entfernung vor Größe (siehe Regeln).
7. Der siebte Lauf (ein Lauf, alle 15 Gebiete, Lauf-ID `2026-12-05 06:59:06.016 UTC`) ergibt die Tabelle unten; für die 14 Gebiete außer Aschenzoll stimmt er Zahl für Zahl mit dem sechsten überein.

## Ergebnis siebter Lauf

Gesamt: 4609 von 11460 geprüften Flächen bestehen nicht (40 %). Nicht erreichbare Ausgänge beim Eintreffen: der Durchgang bei z = 24 m im Speicher, in der verborgenen Krypta, im Rattlernest, auf Krypta-Ebene 1 und in der Seitenhöhle (dort noch verschlossen).

| Gebiet | nicht bestanden / Flächen | Hauptweg/nah | Nebenweg/klein | Ferne | häufigste Gründe | größte Hauptweg-Gruppen (Flächen) |
|---|---:|---:|---:|---:|---|---|
| Ashen Crypt | 130 / 1264 | 85 | 45 | 0 | Low Poly 70, Textur zu klein 48, verwaschen 37 | SM_church_window_a_LOD ×18, SM_church_window_a_glass ×14, Eingelegter Schiefer ×12 |
| Aschenwacht – Der entweihte Vorhof | 382 / 3469 | 213 | 169 | 0 | Low Poly 320, verwaschen 57, Textur zu klein 24 | Dornbusch ×34, Glutkorb ×32, Gargoyle ×30 |
| Aschenwacht – Der verschleierte Brennerhof | 413 / 772 | 80 | 304 | 29 | Low Poly 239, strukturlos 168, verwaschen 98 | Ofenschutt ×32, Fassadennische ×9, Mauer ×7 |
| Die Aschengrenze | 267 / 397 | 58 | 205 | 4 | Low Poly 126, gestreckt 95, keine Textur 68 | LOD ×11, Marktpfosten ×4, pf_build_wall_panel_01_low ×4 |
| Die Aschestrasse | 206 / 313 | 27 | 158 | 21 | Low Poly 106, keine Textur 101, Textur zu klein 78 | Art_RoadsideShrub ×8, RangedQuiverDetail ×2, Sword ×2 |
| Die alte Muehle | 231 / 338 | 50 | 176 | 5 | Textur zu klein 181, gestreckt 149, verwaschen 147 | Art_RoadsideShrub ×8, OldMill_Refuge_Walkboard ×7, Mill wooden board ×5 |
| Der alte Speicher | 39 / 175 | 10 | 29 | 0 | keine Textur 20, Textur zu klein 13, Low Poly 12 | Stock_WoodFrame ×2, GrainBayDetail ×1, Base ×1 |
| Die verborgene Krypta | 25 / 178 | 12 | 13 | 0 | Low Poly 18, Textur zu klein 7, keine Textur 5 | Votivkerzen ×4, RibPillarDetail ×1, StoneOutcropDetail ×1 |
| Das Rattlernest | 56 / 189 | 18 | 38 | 0 | Low Poly 36, gestreckt 21, Textur zu klein 13 | ashen_basalt_rubble_cluster_01_Model ×6, BearDenRockMobile ×2, AshRocks ×1 |
| Krypta unter der Muehle - Ebene 1 | 99 / 515 | 88 | 11 | 0 | Textur zu klein 50, Low Poly 39, verwaschen 20 | Art_DungeonWall ×30, Art_DungeonLantern ×14, Art_DungeonWallB ×11 |
| Der Wald nach Aschenzoll | 2180 / 2551 | 232 | 1122 | 826 | keine Textur 1812, Low Poly 929, verwaschen 223 | ashen_shrub_thorny_01_Model ×72, ashen_basalt_rubble_cluster_01_Model ×39, ashen_tree_twisted_a_Model ×30 |
| Die Bärenhöhle | 70 / 104 | 5 | 65 | 0 | gestreckt 52, Low Poly 37, Textur zu klein 10 | Sword ×1, DenLitterDetail ×1, BearCave_Floor ×1 |
| Aschenzoll – Frachtplatz | 281 / 534 | 5 | 256 | 20 | Low Poly 158, keine Textur 140, gestreckt 110 | Sword ×1, Aschenzoll_NoticeBoard ×1, Basaltküste und Klippenhang ×1 |
| Waldweg jenseits von Aschenzoll | 198 / 296 | 59 | 111 | 28 | keine Textur 157, Low Poly 69, verwaschen 25 | ashen_basalt_rubble_cluster_01_Model ×18, ashen_shrub_thorny_01_Model ×18, AshPine_Stand ×2 |
| Seitenhöhle – Ebene 1 | 32 / 365 | 18 | 14 | 0 | Low Poly 19, verwaschen 12, keine Textur 7 | Body_low ×3, Saber_low ×3, Clothe_low ×3 |

Gründe über alle Gebiete (Flächen mit diesem Grund): keine Textur 2359, Low Poly 2292, verwaschen 844, gestreckt 668, Textur zu klein 602, strukturlos 216

Die vollständigen Berichte mit Objekt, Material, Texturdatei und Grund liegen im Haupteditor unter `Logs/TextureAudit/` (nicht im Repository, weil sie Pfade privater Kunst nennen).

## Starten

- Test Runner, PlayMode, Kategorie `TextureAudit`, „Run Selected“ (die Tests sind `[Explicit]` und laufen in gewöhnlichen Läufen nicht mit).
- Kommandozeile: `unity command --project-path <Projekt> test run --mode playmode --filter TextureAudit --filter-type Category --include-explicit true --async-tests`, danach `test status`.
- Ausgabeordner: `Logs/TextureAudit/` oder `ASHEN_TEXTURE_AUDIT_OUTPUT`.

## Grenzen

- Geprüft wird beim Eintreffen; entfernungsabhängig ausgeblendete Renderer (Waldvegetation) zählt der Bericht als „nicht geprüft“.
- Flächen mehr als 300 m vom Spieler entfernt werden übersprungen; sie gelten als nicht geprüft, nicht als bestanden.
- Ausgänge, die vom Ankunftsort nicht erreichbar sind (z. B. hinter geschlossenen Toren), nennt der Bericht; der Test schlägt nur fehl, wenn kein Ausgang erreichbar ist.
- Jeder Testlauf hat eine eigene Lauf-ID; die Übersicht zeigt nur Berichte dieses Laufs, ältere stehen getrennt darunter.
- Nicht abgedeckt: Ember Rift, Innenräume der Dorfhäuser, Krypta-Ebenen 2–4 und die Bonus-Etage, Seitenhöhle Ebenen 2–4.
- Die Stufenzuordnung ist eine Lageregel; was als Hauptweg gilt, folgt aus Ankunft, Durchgang, Personen, Gegnern und Beute zum Prüfzeitpunkt.
- Kein Gerätelauf; Werte gelten für die Editor-Importe des Android-Ziels.
