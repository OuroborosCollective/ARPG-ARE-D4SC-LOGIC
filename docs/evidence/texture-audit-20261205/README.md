# Textur-Audit, erster Lauf im Haupteditor (5.12.2026)

Auftrag: [#229](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/229). Der Test prüft jede beim Eintreffen sichtbare Fläche eines Gebiets gegen ihre Stufe und listet, was noch Textur- oder Formarbeit braucht.

## Regeln

| Stufe | Flächen | Textur | Texeldichte | Facetten |
|---|---|---|---|---|
| Hauptweg/nah | Wege, Wände und Objekte über 1,5 m bis 4 m neben dem Hauptweg, Figuren | ≥ 1024² | ≥ 128 px/m | ≤ 15° |
| Nebenweg/klein | übriger erreichbarer Bereich, Dinge bis 1,5 m auch in der Ferne | ≥ 512² | ≥ 64 px/m | ≤ 22,5° |
| Ferne | übrige Flächen mehr als 8 m von begehbarem Boden | ≥ 256² | ≥ 32 px/m | ≤ 30° |

- Der Hauptweg führt von der Ankunft zu den Durchgängen des Gebiets (wie der Core sie öffnet), zu Personen, Gegnern, Beute und Story-Orten: Breitensuche über das Core-`CanStand`-Raster (1 m), danach wie ein Spieler geradeaus geglättet. Maßgeblich ist der Fußabdruck der Dreiecke von oben; wenn das Mesh nicht auslesbar ist, schätzt die Bounding-Box den Abstand, und die Geometrie ist als nicht messbar gekennzeichnet. Nicht erreichte Pflichtausgänge stehen mit Koordinaten im Bericht. Sie allein machen den Bericht nicht ungültig; fehlende Flächen oder ein fehlender Hauptweg verhindern die Veröffentlichung.
- Durchfallen: keine Textur, Textur kleiner als die Stufe (gemessen an der Pixelmenge: 2048 × 512 zählt wie 1024²), echtes Detail der jeweiligen Farbschicht unter der halben Stufe (Verhältnis benachbarter Oktaven: erkennt hochskalierte und weiche Texturen, auch in Atlanten), Struktur unter 0,08 (relativer Farbkontrast und beleuchtetes Normal-Map-Relief zusammen), zu dunkel eingefärbt, zu geringe Texeldichte, Unity-Grundkörper als Platzhalter, nackte Blockformen, kantig gestufte Rundungen, grobe Formen aus wenigen Dreiecken.
- Ausgenommen: Grasbüschel als passive Streu-Assets (Owner, 5.12.2026), leuchtende Durchgangs- und Warnsignale, Effekt-Shader und transparente Flächen ohne Textur. Alpha-getestete Karten (Blätter, Farne) werden nur über ihre Textur bewertet. Bewertet wird jede Farbschicht, die der Shader tatsächlich nutzt; Normal Maps zählen nur mit aktivem Schlüsselwort und in ihrer eingestellten Stärke.
- Texturen werden über die GPU zurückgelesen (auch komprimierte, nicht lesbare Importe), nicht lesbare Meshes über ihre GPU-Puffer.

## Ablauf und Kalibrierung

Fünf Läufe über alle 15 Gebiete im Haupteditor mit privater Kunst (Unity 6000.6.8f1, Ziel Android):

1. Erster Lauf: Werte gegen echte Kunst geprüft. Daraufhin: Dreiecke pro m² durch Facettenwinkel ersetzt (große Architektur fiel sonst pauschal durch), Kontrast relativ statt absolut (dunkle Materialien), Texeldichte an der 6,5-m-Spielkamera ausgerichtet (128/64/32 px/m), GPU-Kopie ohne Halbtexel-Unschärfe.
2. Zweiter Lauf mit Grasbüschel-Ausnahme, Normal-Map-Relief, Fasen- und Achteckregel, Seitenhöhle erreichbar.
3. Dritter Lauf mit gemeinsamem Strukturmaß aus Farbe und Relief.
4. Ein unabhängiges Review fand unter anderem: kein Hauptweg in Wald- und Reisegebieten (Ausgänge fehlten), Bounding-Box statt Dreiecks-Fußabdruck (Hänge rund um das Feld galten als Hauptweg), zu lasche Hochskalier-Schwelle (vierfach hochskalierte Texturen bestanden), L-förmige Routen, ignorierte Normal-Map-Stärke und Shader-Schlüsselwörter, die falsche Schicht beim Aschegrund und Durchgangsbögen, die als Signal übersprungen wurden. Alle Punkte sind mit Tests behoben, die gegen den alten Stand rot waren (vierter Lauf).
5. Der vierte Lauf zeigte zwei Folgefehler: Die schärfere Detailschwelle hielt Atlas-Texturen (Inseln auf dunklem Grund) für verwaschen, und die Bärenhöhle hatte ohne ihr Nest keinen Hauptweg (die neue Prüfung auf einen Hauptweg schlug an). Seither vergleicht die Detailmessung benachbarte Oktaven, und Story-Orte des Core zählen als Ziele des Hauptwegs. Der fünfte Lauf ergibt die Tabelle unten.

## Ergebnis fünfter Lauf

Historischer Stand vor den folgenden Review-Korrekturen; die Tabelle wurde mit den neuen Auditregeln nicht erneut gemessen.

Gesamt: 4400 von 11460 geprüften Flächen bestehen nicht (38 %).

| Gebiet | nicht bestanden / Flächen | Hauptweg/nah | Nebenweg/klein | Ferne | häufigste Gründe | größte Hauptweg-Gruppen (Flächen) |
|---|---:|---:|---:|---:|---|---|
| Ashen Crypt | 120 / 1264 | 79 | 41 | 0 | Low Poly 70, Textur zu klein 48, gestreckt 31 | SM_church_window_a_LOD ×18, SM_church_window_a_glass ×14, Eingelegter Schiefer ×12 |
| Aschenwacht – Der entweihte Vorhof | 376 / 3469 | 209 | 167 | 0 | Low Poly 320, verwaschen 49, Textur zu klein 24 | Dornbusch ×34, Glutkorb ×32, Gargoyle ×30 |
| Aschenwacht – Der verschleierte Brennerhof | 409 / 772 | 76 | 304 | 29 | Low Poly 239, strukturlos 168, verwaschen 93 | Ofenschutt ×32, Fassadennische ×9, Mauer ×5 |
| Die Aschengrenze | 254 / 397 | 57 | 195 | 2 | Low Poly 126, keine Textur 68, gestreckt 64 | LOD ×11, pf_build_wall_panel_01_low ×4, Marktpfosten ×4 |
| Die Aschestrasse | 202 / 313 | 28 | 156 | 18 | Low Poly 106, keine Textur 101, Textur zu klein 79 | Art_RoadsideShrub ×8, Art_AshFloraMushroomsSmall ×4, AshPineDetail ×2 |
| Die alte Muehle | 227 / 338 | 49 | 176 | 2 | Textur zu klein 181, verwaschen 147, Low Poly 114 | Art_RoadsideShrub ×8, OldMill_Refuge_Walkboard ×7, Mill wooden board ×5 |
| Der alte Speicher | 36 / 175 | 8 | 28 | 0 | keine Textur 20, Textur zu klein 13, Low Poly 12 | Stock_WoodFrame ×2, StoneOutcropDetail ×1, GrainBayDetail ×1 |
| Die verborgene Krypta | 24 / 178 | 12 | 12 | 0 | Low Poly 17, Textur zu klein 7, keine Textur 5 | Votivkerzen ×4, StoneOutcropDetail ×1, RibPillarDetail ×1 |
| Das Rattlernest | 51 / 189 | 15 | 36 | 0 | Low Poly 36, gestreckt 19, Textur zu klein 13 | ashen_basalt_rubble_cluster_01_Model ×6, BearDenRockMobile ×2, Sword ×1 |
| Krypta unter der Muehle - Ebene 1 | 88 / 515 | 78 | 10 | 0 | Textur zu klein 50, Low Poly 39, verwaschen 4 | Art_DungeonWall ×30, Art_DungeonLantern ×14, Art_DungeonWallB ×11 |
| Der Wald nach Aschenzoll | 2069 / 2551 | 205 | 1041 | 823 | keine Textur 1812, Low Poly 929, gestreckt 98 | ashen_shrub_thorny_01_Model ×66, ashen_basalt_rubble_cluster_01_Model ×36, ashen_tree_twisted_a_Model ×30 |
| Die Bärenhöhle | 68 / 104 | 4 | 64 | 0 | gestreckt 51, Low Poly 37, Textur zu klein 10 | CaveMouthDetail ×1, DenLitterDetail ×1, Woodland_Sign_Zurück zum Wald ×1 |
| Aschenzoll – Frachtplatz | 270 / 534 | 6 | 247 | 17 | Low Poly 159, keine Textur 140, Textur zu klein 103 | Sword ×1, Woodland_Sign_Zurück zum Wald ×1, Basaltküste und Klippenhang ×1 |
| Waldweg jenseits von Aschenzoll | 181 / 296 | 55 | 98 | 28 | keine Textur 157, Low Poly 69, gestreckt 8 | ashen_shrub_thorny_01_Model ×18, ashen_basalt_rubble_cluster_01_Model ×18, AshPine_Stand ×2 |
| Seitenhöhle – Ebene 1 | 25 / 365 | 12 | 13 | 0 | Low Poly 19, keine Textur 7, Textur zu klein 3 | Body_low ×3, RibPillarDetail ×2, StoneOutcropDetail ×1 |

Gründe über alle Gebiete (Flächen mit diesem Grund): keine Textur 2359, Low Poly 2292, Textur zu klein 603, verwaschen 486, gestreckt 385, strukturlos 216

Die vollständigen Berichte mit Objekt, Material, Texturdatei und Grund liegen im Haupteditor unter `Logs/TextureAudit/` (nicht im Repository, weil sie Pfade privater Kunst nennen).

## Starten

- Test Runner, PlayMode, Kategorie `TextureAudit`, „Run Selected“ (die Tests sind `[Explicit]` und laufen in gewöhnlichen Läufen nicht mit).
- Kommandozeile: `unity command --project-path <Projekt> test run --mode playmode --filter TextureAudit --filter-type Category --include-explicit true --async-tests`, danach `test status`.
- Ausgabeordner: je Lauf ein eigener Unterordner in `Logs/TextureAudit/` oder `ASHEN_TEXTURE_AUDIT_OUTPUT`. Seine Übersicht enthält nur geprüfte Gebiete dieses Laufs.

## Grenzen

- Geprüft wird beim Eintreffen; entfernungsabhängig ausgeblendete Renderer (Waldvegetation) zählt der Bericht als „nicht geprüft“. Auch sichtbare Flächen außerhalb des Prüfrasters (bis zu 300 m vom Spieler je Achse) werden übersprungen. Übersprungene Flächen sind ungeprüft und zählen nicht als bestanden.
- Nicht abgedeckt: Ember Rift, Innenräume der Dorfhäuser, Krypta-Ebenen 2–4 und die Bonus-Etage, Seitenhöhle Ebenen 2–4.
- Die Stufenzuordnung ist eine Lageregel; was als Hauptweg gilt, folgt aus Ankunft, Durchgang, Personen, Gegnern und Beute zum Prüfzeitpunkt.
- Kein Gerätelauf; Werte gelten für die Editor-Importe des Android-Ziels.
