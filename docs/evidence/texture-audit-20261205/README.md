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
- Ausgenommen: kleine Vegetation – Pilze, Sträucher, Blumen, Gräser, Farne, Moos, Efeu und Schilf bis 3,5 m, erkannt an pflanzlichen Wortstämmen im Namen; der Boden selbst (flache Platten, Grasstreifen, Bodenwörter im eigenen Namen), Wände, Statuen, Mauern und Bäume bleiben geprüft (Owner, 5.12.2026). Außerdem leuchtende Durchgangs- und Warnsignale, Effekt-Shader und transparente Flächen ohne Textur. Alpha-getestete Karten (Blätter, Farne) werden nur über ihre Textur bewertet. Bewertet wird jede Farbschicht, die der Shader tatsächlich nutzt; Normal Maps zählen nur mit aktivem Schlüsselwort und in ihrer eingestellten Stärke.
- Texturen werden über die GPU zurückgelesen (auch komprimierte, nicht lesbare Importe), nicht lesbare Meshes über ihre GPU-Puffer.

## Ablauf und Kalibrierung

Neun Läufe über alle 15 Gebiete im Haupteditor mit privater Kunst (Unity 6000.6.8f1, Ziel Android):

1. Erster Lauf: Werte gegen echte Kunst geprüft. Daraufhin: Dreiecke pro m² durch Facettenwinkel ersetzt (große Architektur fiel sonst pauschal durch), Kontrast relativ statt absolut (dunkle Materialien), Texeldichte an der 6,5-m-Spielkamera ausgerichtet (128/64/32 px/m), GPU-Kopie ohne Halbtexel-Unschärfe.
2. Zweiter Lauf mit Grasbüschel-Ausnahme, Normal-Map-Relief, Fasen- und Achteckregel, Seitenhöhle erreichbar.
3. Dritter Lauf mit gemeinsamem Strukturmaß aus Farbe und Relief.
4. Ein unabhängiges Review fand unter anderem: kein Hauptweg in Wald- und Reisegebieten (Ausgänge fehlten), Bounding-Box statt Dreiecks-Fußabdruck (Hänge rund um das Feld galten als Hauptweg), zu lasche Hochskalier-Schwelle (vierfach hochskalierte Texturen bestanden), L-förmige Routen, ignorierte Normal-Map-Stärke und Shader-Schlüsselwörter, die falsche Schicht beim Aschegrund und Durchgangsbögen, die als Signal übersprungen wurden. Alle Punkte sind mit Tests behoben, die gegen den alten Stand rot waren (vierter Lauf).
5. Der vierte Lauf zeigte zwei Folgefehler: Die schärfere Detailschwelle hielt Atlas-Texturen (Inseln auf dunklem Grund) für verwaschen, und die Bärenhöhle hatte ohne ihr Nest keinen Hauptweg (die neue Prüfung auf einen Hauptweg schlug an). Seither vergleicht die Detailmessung benachbarte Oktaven, und Story-Orte des Core zählen als Ziele des Hauptwegs. 
6. CodeRabbit (PR #230, Stand `48df855`) fand 17 Punkte; berechtigt und behoben: ungerade Texturgrößen (513 px) und Ränder nicht kachelnder Texturen zählten als Detail, gemessene Nulldichte galt als „unbekannt“, Tönung aus Property-Blocks und Inhalt von Detailkarten wurden nicht geprüft, dieselbe Textur in zwei Bindungen wurde nur einmal bewertet, Transparenz hing an der Render-Queue statt am Oberflächentyp, Routen-Abkürzungen prüften nicht jede gekreuzte Zelle, nicht erreichbare Ausgänge fielen stillschweigend weg, die Übersicht mischte ältere Läufe, unlesbare Meshes bestanden still, ein Bericht wurde vor der Gültigkeitsprüfung geschrieben, Aschenzoll wird jetzt über den echten Waldübergang erreicht. Ein parallel gepushter CodeRabbit-Autofix (`0de1d94`) setzte dieselben Befunde ungeprüft in Unity um; übernommen wurde die im Haupteditor geprüfte Fassung `39cac3c` mit vier daraus angepassten Tests. Abweichend vom Autofix gilt Entfernung vor Größe (siehe Regeln).
7. Der siebte Lauf (ein Lauf, alle 15 Gebiete, Lauf-ID `2026-12-05 06:59:06.016 UTC`) ergab 4609 von 11460 nicht bestandene Flächen; für die 14 Gebiete außer Aschenzoll stimmt er Zahl für Zahl mit dem sechsten überein.

8. Nachtrag des Owners: „alles was nicht der Boden selbst ist und keine größere Fläche wie Wände Statuen Mauern, also alle Pilze Sträucher Blumen Gewächse in kleinerer Form“ wird nicht erfasst. Ein Workflow ordnete alle 798 Objektgruppen des siebten Laufs ein (20 Einordner, 20 Gegenprüfer). Die Regel aus pflanzlichen Wortstämmen und höchstens 3,5 m trifft 37 Pflanzengruppen und keine andere Gruppe; zur Laufzeit kommen über ihr Elternobjekt „bush“ kleine Büsche der Dorfkulisse hinzu. Flache Bodenplatten und Bodenwörter im eigenen Namen schützen den Boden, Bauwörter (Mauer, Wand, Säule, Pfeiler, Statue, Grabmal) Mauern und Statuen.
9. Zwei unabhängige Prüfer und CodeRabbit fanden: die Beerenschale `Stock_ThornBerry` ist eine Requisite (Stämme „thorn“/„berry“ entfernt), kleine Mauern mit Pflanzennamen wurden übersprungen (Bauwort-Schutz), Testaussagen hingen nur an der Größengrenze, ein unlesbarer Flecken unter einem Flora-Klumpen wäre still übersprungen worden (Elternnamen zählen nur bei messbarer Form), der Waldfarn-Schlüssel `WoodlandFern` fehlte. Behoben in `72ee6bc`. Der neunte Lauf ergibt die Tabelle unten.

## Ergebnis neunter Lauf

Stand `72ee6bc3c14322d78ba11f11c2cad4c3c84d45a2` (die vier Testdateien im Haupteditor byte-gleich zurückgelesen), Lauf-ID `2026-12-05 08:33:36.991 UTC`, alle 15 Gebiete in einem Lauf. Gesamt: 2870 von 8946 geprüften Flächen bestehen nicht (32 %). Im siebten Lauf vor der Vegetationsregel waren es 4609 von 11460.

| Gebiet | nicht bestanden / Flächen | Hauptweg/nah | Nebenweg/klein | Ferne | häufigste Gründe | größte Hauptweg-Gruppen (Flächen) |
|---|---:|---:|---:|---:|---|---|
| Ashen Crypt | 129 / 1262 | 85 | 44 | 0 | Low Poly 70, Textur zu klein 47, verwaschen 37 | SM_church_window_a_LOD ×18, SM_church_window_a_glass ×14, Eingelegter Schiefer ×12 |
| Aschenwacht – Der entweihte Vorhof | 306 / 2787 | 138 | 168 | 0 | Low Poly 245, verwaschen 57, Textur zu klein 23 | Glutkorb ×32, Gargoyle ×30, Wachtpfeiler ×12 |
| Aschenwacht – Der verschleierte Brennerhof | 360 / 718 | 80 | 257 | 23 | Low Poly 239, strukturlos 116, verwaschen 52 | Ofenschutt ×32, Fassadennische ×9, Mauer ×7 |
| Die Aschengrenze | 234 / 361 | 47 | 183 | 4 | Low Poly 126, keine Textur 68, gestreckt 67 | pf_build_wall_panel_01_low ×4, Marktpfosten ×4, Torch post ×3 |
| Die Aschestrasse | 123 / 205 | 13 | 92 | 18 | Low Poly 96, keine Textur 81, gestreckt 24 | AshPineDetail ×2, RangedQuiverDetail ×2, Sword ×2 |
| Die alte Muehle | 180 / 276 | 35 | 140 | 5 | Textur zu klein 130, gestreckt 115, verwaschen 104 | OldMill_Refuge_Walkboard ×7, Mill wooden board ×5, Mesh ×3 |
| Der alte Speicher | 38 / 173 | 10 | 28 | 0 | keine Textur 20, verwaschen 12, Textur zu klein 12 | Stock_WoodFrame ×2, Sword ×1, Stock_Bow ×1 |
| Die verborgene Krypta | 23 / 174 | 12 | 11 | 0 | Low Poly 18, Textur zu klein 5, keine Textur 5 | Votivkerzen ×4, RibPillarDetail ×1, StoneOutcropDetail ×1 |
| Das Rattlernest | 55 / 184 | 17 | 38 | 0 | Low Poly 35, gestreckt 21, Textur zu klein 13 | ashen_basalt_rubble_cluster_01_Model ×6, BearDenRockMobile ×2, RattlerDen_FeedingTrace ×1 |
| Krypta unter der Muehle - Ebene 1 | 99 / 515 | 88 | 11 | 0 | Textur zu klein 50, Low Poly 39, verwaschen 20 | Art_DungeonWall ×30, Art_DungeonLantern ×14, Art_DungeonWallB ×11 |
| Der Wald nach Aschenzoll | 915 / 1184 | 159 | 415 | 341 | Low Poly 880, keine Textur 648, verwaschen 127 | ashen_basalt_rubble_cluster_01_Model ×39, ashen_tree_twisted_a_Model ×30, ashen_tree_burnt_b_Model ×20 |
| Die Bärenhöhle | 62 / 86 | 5 | 57 | 0 | gestreckt 52, Low Poly 37, verwaschen 3 | Sword ×1, Woodland_Sign_Zurück zum Wald ×1, DenLitterDetail ×1 |
| Aschenzoll – Frachtplatz | 239 / 488 | 5 | 224 | 10 | Low Poly 158, gestreckt 110, keine Textur 105 | Basaltküste und Klippenhang ×1, Sword ×1, Woodland_Sign_Zurück zum Wald ×1 |
| Waldweg jenseits von Aschenzoll | 75 / 168 | 41 | 27 | 7 | Low Poly 67, keine Textur 51, verwaschen 9 | ashen_basalt_rubble_cluster_01_Model ×18, AshPine_Stand ×2, Clothe_low ×2 |
| Seitenhöhle – Ebene 1 | 32 / 365 | 18 | 14 | 0 | Low Poly 19, verwaschen 12, keine Textur 7 | Saber_low ×3, Body_low ×3, Clothe_low ×3 |

Gründe über alle Gebiete (Flächen mit diesem Grund): Low Poly 2144, keine Textur 1034, verwaschen 583, gestreckt 562, Textur zu klein 461, strukturlos 121

Die vollständigen Berichte mit Objekt, Material, Texturdatei und Grund liegen im Haupteditor unter `Logs/TextureAudit/` (nicht im Repository, weil sie Pfade privater Kunst nennen).

## Rücklesen

Für jeden Lauf getrennt vom Schreiber zurückgelesen: die Testergebnisse über die Editor-Schnittstelle (`unity command … test status`, 15 Tests mit ihren Zusammenfassungen), die JSON-Berichte aus `Logs/TextureAudit/` mit einem eigenen Python-Skript, das die Summen je Gebiet neu bildet und die ausgenommenen Gruppen auflistet, und der Code-Stand durch byteweisen Vergleich (`cmp`) der vier Testdateien im Haupteditor mit dem Commit `72ee6bc`. Die Lauf-ID in allen 15 Berichten ist dieselbe.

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
