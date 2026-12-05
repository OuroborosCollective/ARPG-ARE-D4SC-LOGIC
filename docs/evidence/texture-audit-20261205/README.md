# Textur-Audit, erster Lauf im Haupteditor (5.12.2026)

Auftrag: [#229](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/229). Der Test prüft jede beim Eintreffen sichtbare Fläche eines Gebiets gegen ihre Stufe und listet, was noch Textur- oder Formarbeit braucht.

## Regeln

| Stufe | Flächen | Textur | Texeldichte | Facetten |
|---|---|---|---|---|
| Hauptweg/nah | Hauptwege, Wände, große Objekte bis 4 m am Hauptweg, Figuren | ≥ 1024² | ≥ 128 px/m | ≤ 15° |
| Nebenweg/klein | übriger erreichbarer Bereich, Dinge bis 1,5 m | ≥ 512² | ≥ 64 px/m | ≤ 22,5° |
| Ferne | mehr als 8 m von begehbarem Boden | ≥ 256² | ≥ 32 px/m | ≤ 30° |

- Der Hauptweg führt von der Ankunft zum Durchgang, zu Personen, Gegnern und Beute (Breitensuche über das Core-`CanStand`-Raster, 1 m).
- Durchfallen: keine Textur, Textur kleiner als die Stufe, echtes Detail unter der halben Stufe (Oktav-Energie, erkennt hochskalierte und weiche Texturen), Struktur unter 0,08 (relativer Farbkontrast und beleuchtetes Normal-Map-Relief zusammen), zu dunkel eingefärbt, zu geringe Texeldichte, Unity-Grundkörper als Platzhalter, nackte Blockformen, kantig gestufte Rundungen, grobe Formen aus wenigen Dreiecken.
- Ausgenommen: Grasbüschel als passive Streu-Assets (Owner, 5.12.2026), Spielsignale, transparente Effekte. Alpha-getestete Karten (Blätter, Farne) werden nur über ihre Textur bewertet.
- Texturen werden über die GPU zurückgelesen (auch komprimierte, nicht lesbare Importe), nicht lesbare Meshes über ihre GPU-Puffer.

## Ablauf und Kalibrierung

Drei Läufe über alle 15 Gebiete im Haupteditor mit privater Kunst (Unity 6000.6.8f1, Ziel Android):

1. Erster Lauf: Werte gegen echte Kunst geprüft. Daraufhin: Dreiecke pro m² durch Facettenwinkel ersetzt (große Architektur fiel sonst pauschal durch), Kontrast relativ statt absolut (dunkle Materialien), Texeldichte an der 6,5-m-Spielkamera ausgerichtet (128/64/32 px/m), GPU-Kopie ohne Halbtexel-Unschärfe.
2. Zweiter Lauf mit Grasbüschel-Ausnahme, Normal-Map-Relief, Fasen- und Achteckregel, Seitenhöhle erreichbar.
3. Dritter Lauf (Tabelle unten) mit gemeinsamem Strukturmaß aus Farbe und Relief.

## Ergebnis dritter Lauf

Gesamt: 4212 von 11412 geprüften Flächen bestehen nicht (37 %).

| Gebiet | nicht bestanden / Flächen | Hauptweg/nah | Nebenweg/klein | Ferne | häufigste Gründe | größte Hauptweg-Gruppen (Flächen) |
|---|---:|---:|---:|---:|---|---|
| Ashen Crypt | 124 / 1264 | 93 | 31 | 0 | Low Poly 72, Textur zu klein 48, gestreckt 35 | SM_church_window_a_LOD ×18, SM_church_window_a_glass ×14, Eingelegter Schiefer ×12 |
| Aschenwacht – Der entweihte Vorhof | 302 / 3469 | 153 | 149 | 0 | Low Poly 278, Textur zu klein 23, gestreckt 16 | Glutkorb ×24, Dornbusch ×22, Gargoyle ×18 |
| Aschenwacht – Der verschleierte Brennerhof | 375 / 772 | 88 | 261 | 26 | Low Poly 243, strukturlos 138, keine Textur 7 | Ofenschutt ×36, Fassadennische ×12, Mauer ×7 |
| Die Aschengrenze | 253 / 395 | 63 | 188 | 2 | Low Poly 117, keine Textur 68, gestreckt 65 | LOD ×13, pf_build_wall_panel_01_low ×5, Marktpfosten ×4 |
| Die Aschestrasse | 176 / 286 | 32 | 126 | 18 | Low Poly 112, keine Textur 101, Textur zu klein 53 | Art_RoadsideShrub ×10, AshPine_Stand ×4, Art_AshFloraMushroomsSmall ×2 |
| Die alte Muehle | 210 / 322 | 44 | 164 | 2 | Textur zu klein 164, verwaschen 131, Low Poly 52 | OldMill_Refuge_Walkboard ×7, Art_RoadsideShrub ×6, Mill wooden board ×5 |
| Der alte Speicher | 36 / 175 | 5 | 31 | 0 | keine Textur 20, Textur zu klein 13, Low Poly 12 | Sword ×1, Stock_Bow ×1, Base ×1 |
| Die verborgene Krypta | 26 / 178 | 13 | 13 | 0 | Low Poly 20, Textur zu klein 7, keine Textur 5 | Votivkerzen ×6, RibPillarDetail ×1, Sword ×1 |
| Das Rattlernest | 50 / 189 | 16 | 34 | 0 | Low Poly 36, gestreckt 19, Textur zu klein 14 | ashen_basalt_rubble_cluster_01_Model ×6, BearDenRockMobile ×3, RattlerDen_Ground ×1 |
| Krypta unter der Muehle - Ebene 1 | 45 / 513 | 36 | 9 | 0 | Low Poly 39, verwaschen 7, Textur zu klein 3 | Art_DungeonLantern ×14, Art_DungeonProp ×5, Body_low ×5 |
| Der Wald nach Aschenzoll | 2074 / 2551 | 281 | 1038 | 755 | keine Textur 1812, Low Poly 932, gestreckt 113 | ashen_shrub_thorny_01_Model ×100, ashen_tree_twisted_a_Model ×60, ashen_basalt_rubble_cluster_01_Model ×45 |
| Die Bärenhöhle | 63 / 104 | 3 | 60 | 0 | gestreckt 51, Low Poly 32, Textur zu klein 10 | Woodland_Sign_Zurück zum Wald ×1, CaveMouthDetail ×1, Sword ×1 |
| Aschenzoll – Frachtplatz | 269 / 533 | 5 | 252 | 12 | keine Textur 140, Textur zu klein 103, Low Poly 99 | Sword ×1, WorldForge_region.aschenzoll.v ×1, AshPine_Stand ×1 |
| Waldweg jenseits von Aschenzoll | 182 / 296 | 63 | 91 | 28 | keine Textur 157, Low Poly 70, gestreckt 9 | ashen_shrub_thorny_01_Model ×24, ashen_basalt_rubble_cluster_01_Model ×21, AshPine_Stand ×3 |
| Seitenhöhle – Ebene 1 | 27 / 365 | 14 | 13 | 0 | Low Poly 19, keine Textur 7, verwaschen 4 | Body_low ×3, Art_DungeonWallD ×2, RibPillarDetail ×2 |

Gründe über alle Gebiete (Flächen mit diesem Grund): keine Textur 2359, Low Poly 2133, Textur zu klein 518, gestreckt 384, verwaschen 315, strukturlos 139

Die vollständigen Berichte mit Objekt, Material, Texturdatei und Grund liegen im Haupteditor unter `Logs/TextureAudit/` (nicht im Repository, weil sie Pfade privater Kunst nennen).

## Starten

- Test Runner, PlayMode, Kategorie `TextureAudit`, „Run Selected“ (die Tests sind `[Explicit]` und laufen in gewöhnlichen Läufen nicht mit).
- Kommandozeile: `unity command --project-path <Projekt> test run --mode playmode --filter TextureAudit --filter-type Category --include-explicit true --async-tests`, danach `test status`.
- Ausgabeordner: `Logs/TextureAudit/` oder `ASHEN_TEXTURE_AUDIT_OUTPUT`.

## Grenzen

- Geprüft wird beim Eintreffen; entfernungsabhängig ausgeblendete Renderer (Waldvegetation) zählt der Bericht als „nicht geprüft“.
- Nicht abgedeckt: Ember Rift, Innenräume der Dorfhäuser, Krypta-Ebenen 2–4 und die Bonus-Etage, Seitenhöhle Ebenen 2–4.
- Die Stufenzuordnung ist eine Lageregel; was als Hauptweg gilt, folgt aus Ankunft, Durchgang, Personen, Gegnern und Beute zum Prüfzeitpunkt.
- Kein Gerätelauf; Werte gelten für die Editor-Importe des Android-Ziels.
