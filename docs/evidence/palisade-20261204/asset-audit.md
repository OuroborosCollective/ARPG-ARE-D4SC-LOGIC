# Pallisade · Modell- und Materialbestand am 4. Dezember 2026

Im Schiefernest fand die Bestandsprüfung vor dem Ausbau 31 erreichbare Asset-Dateien. Acht davon sind Materialien und 16 Bildtexturen. Der Boden und die vorhandenen Felsgruppen greifen auf Projektkunst zurück. Für diesen Flügel fand sich kein Verweis in den sieben geprüften Fab-Importordnern oder im Cloud-Staging. Dagegen verbindet die Startkrypta nachweisbar CastleForge und Ravenhold mit dem Aschenwacht-Bestand. Der Ausbau konzentrierte sich deshalb auf den Chor im Schiefernest.

## Welche Bestände tatsächlich vorliegen

| Quelle auf dem VPS | Gelesener Stand | Einordnung |
| --- | --- | --- |
| Unity Hub, `projects-v1.json` | `are-arpg-village-palisade-clean-native-20261116`, Unity 6000.6.8f1 | Hauptprojekt im Hub bestätigt. Git-Basis `a029b0b2fe9a5f11ca2d2bd4a3f6b644f5b52fc6` mit privaten Ergänzungen und lokalen Änderungen. |
| Unity My Assets, 04.12. 00:00 UTC | 293 Produkte, einschließlich versteckter und veralteter Einträge | Enthält Modular Cave **306634**, Temple Of Cthulhu **306635**, Modular Medieval Castle **360578** und Hearthvale **403134**. |
| Unity-Cloud-Katalog, 03.12. 17:49 UTC | 22.027 Asset-Einträge, 29 Pakete | Für Cthulhu liegen 586 Katalogeinträge vor, davon 158 vom Typ 3D Model. Für Cave of Hidden Tomb sind es 808, davon 97 vom Typ 3D Model. Die technisch relevanten Modelle, Materialdateien und Texturen sind jeweils einzelne Einträge. |
| Fab-Archiv, Inventar vom 01.12. und Dateiprüfung vom 04.12. | 35 Produkttitel im Register und aktuell lokale ZIPs für 11 Produkt-IDs | Unter anderem Crownfall, Castle Forge, Temple Of Cthulhu, Modular Ancient Ruins, Modular Cave und Rivervale. Für Modular Cave liegt ein ZIP vor. Für Cthulhu und Ancient Ruins ergab die Suche im Fab-Archiv kein ZIP. |
| Private Importordner in Pallisade | 108 Ravenhold-, vier CastleForge-, vier Crownfall- und je ein DungeonForge-, Wildwood-, Windvale- und MedievalFurniture-Prefab | Anzahl gespeicherter Prefabs, einschließlich Teilimporten. Dieselben Produkte können in mehreren Registern vorkommen. |

Die Käuferangabe von 60 Paketen und 6.000 US-Dollar lässt sich aus diesen Registern allein nicht vollständig abgleichen. Unterschiedliche Vertriebskanäle führen teils dieselben Titel. Das ältere Fab-Prioritätsdokument markiert Modular Cave noch als wartend. Der neuere Dateibefund und die Unity-My-Assets-ID machen den Höhlenbausatz heute konkret auffindbar.

## Welche Orte die Quellen verwenden

Die Prüfung indizierte 14.536 eindeutige GUIDs aus `Assets/**/*.meta`. Vom unten genannten Prefab, der Szene oder der Ressourcenauswahl folgte sie rekursiv den GUIDs in Unity-YAML und den Importer-Metadaten. Die Dateizahl umfasst die Wurzel, die Material- und Texturspalten zählen eindeutige Dateien. Die Paketerkennung folgt den sieben ausgewiesenen privaten Importordnern und löst den Cloud-Staging-Pfad über die Asset-ID zum Produkt auf. Aus anderen Ordnern gebackene Modelle können dieselbe Herkunft haben. Eine leere Paketzelle ist daher eine konkrete Prüfpriorität. Pro Wurzel blieben 0–11 GUIDs außerhalb des indizierten Assets-Baums, etwa für Engine- oder Paketobjekte. Laufzeit-Schlüssel wie `Resources.Load` und Skript-Shader werden gesondert behandelt.

| Spielort und untersuchte Wurzel | Dateien | Materialien | Texturen | Erkannte Paketquellen | Bedarf oder offene Sichtprüfung |
| --- | ---: | ---: | ---: | --- | --- |
| Startkrypta, EntryCryptWorld | 109 | 23 | 58 | CastleForge, Ravenhold | Offen: Bleiben Treppenansätze im Schatten der hohen Bögen aus der Spielkamera erkennbar? |
| Gräbervorhof, EntryCourtWorld | 208 | 34 | 92 | CastleForge | Offen: Bleibt die Blickachse vom Westtor zum Schrein zwischen den Grabgruppen frei? |
| Aschengrenze, EntryVillageWorld | 168 | 39 | 71 | Hearthvale, Modular Medieval Castle, Viking Village, Medieval Town | Offen: Sind Taverneneingang und Nachbarhaus bei Nacht anhand von Dachlinie und Laibung unterscheidbar? |
| Brennerhof, EntryKilnWorld | 84 | 15 | 39 | — | Offen: Bleiben Ofenkante und begehbarer Boden bei Feuerlicht und Rauch getrennt lesbar? |
| Zimmermannsmarkt, RegionWing2 | 83 | 24 | 43 | Hearthvale, Viking Village | Befund an der festen Prüfkamera: Die hellblaue Schicht verdeckt Pflaster und Marktstände weitgehend. Sicht vom Spielerstandpunkt offen. |
| Verfallene Wegwacht, RegionWing3 | 41 | 11 | 22 | — | Befund an der festen Prüfkamera: Die hellblaue Schicht verdeckt Boden und große Teile der Wegwacht. Die Ruinenkontur aus Spielerhöhe bleibt zu prüfen. |
| Radmacherhof, RegionWing4 | 61 | 18 | 30 | Hearthvale, Viking Village | Befund an der festen Prüfkamera: Hinter der hellblauen Schicht ist die Hoffläche kaum lesbar. Wasserrad und Werkbank mit der normalen Kamera prüfen. |
| Gewölbelager, RegionWing5 | 37 | 10 | 17 | CastleForge, Ravenhold, Hearthvale, Viking Village | Offen: Passen die Steinformate von Ravenhold-Wand und CastleForge-Bogen an der Fuge zusammen? |
| Halle der Stifter, RegionWing6 | 67 | 15 | 43 | — | Befund an der festen Prüfkamera: Altar und Kerzen sind deutlich heller als die kaum lesbare dunkle Rückwand. Lichtverteilung aus Spielerhöhe prüfen. |
| Schiefernest, RegionWing7 vor dem Ausbau | 31 | 8 | 16 | — | Belegt: In der ersten Choransicht war über den Mauern freier Horizont sichtbar. Ein Überhang aus Modular Cave schließt die Galerie ab. |
| Bärengalerie, RegionWing9 | 34 | 9 | 17 | — | Befund an der festen Prüfkamera: Hinter hellen, isolierten Felsgruppen bleiben Horizontbögen sichtbar. Eine Höhlenkontur bei freiem Laufweg für Spieler und Bären prüfen. |
| Zollkai, RegionWing10 | 66 | 19 | 34 | Hearthvale, Viking Village | Befund an der festen Prüfkamera: Die hellblaue Schicht verdeckt Boden und Architektur, einzelne Uferobjekte ragen darüber. Sicht auf Deckkante und Rückweg aus Spielerhöhe prüfen. |
| Schlackenschmiede, RegionWing11 | 56 | 12 | 34 | CastleForge | Befund an der festen Prüfkamera: Die hellblaue Schicht verdeckt große Teile der Schmiede. Lesbarkeit von Feuerkorb und Arbeitsfläche mit der normalen Kamera prüfen. |
| Fjord und Klippenburg, FjordCastleRoute | 135 | 32 | 55 | CastleForge, Ravenhold, Viking Village, Modular Medieval Castle, Medieval Town | Offen: Ist die offene Saalpforte beim Übergang vom Burghof ins Innere auch im Mondlicht erkennbar? |
| Wildwood und Herrenhaus, Ressourcenland_Wildwood | 321 | 31 | 69 | Ravenhold, DungeonForge. Die Szene verwendet außerdem 211 Dateien im Ressourcenland-Pfad einschließlich Gelände- und Mansion-Inhalten. | Offen: Lassen sich Stollenmund und Herrenhauszugang an der Weggabelung aus Spielhöhe unterscheiden? |
| WildwoodPilgerpfad, separater Laufzeitaufsatz | 6 | 1 | 3 | — | Offen: Liegt das Pilgerpflaster auf den Steigungen sichtbar auf dem Gelände auf? |
| Reise im Freien, neun benannte Prefabs und zwei Bodenmaterialien | 48 | 17 | 12 | — | Offen: Bleibt der Weg zwischen Böschung und Gehölz auf allen drei Karten erkennbar? |
| Dungeon-Bauteile für die generierte Höhle, vorhandene Dungeon-Prefabs | 114 | 23 | 47 | — | Offen: Lassen wiederholte Ecken und Tore die Abzweigungen auf mehreren Höhlenebenen unterscheidbar? |

Der Vergleich der neun nativen Zwischenstandsaufnahmen (private Bildreihe <code>schiefernest-20261204/architektur/Region-…png</code>) ergab eine gemeinsame Sichtlücke in den festen Prüfkameras der Akte 2, 3, 4, 10 und 11. Eine nahezu geschlossene hellblaue Schicht verdeckt den Boden und große Teile der Architektur. Mond sowie einzelne Dach- und Uferobjekte ragen darüber. **Erste gebietsübergreifende Priorität** ist eine Aufnahme vom tatsächlichen Spielerstandpunkt mit derselben Beleuchtung. Kamerahöhe, Bodenhöhe und Nebeleinstellung sind getrennt zu prüfen. Aus den Zwischenstandsbildern allein lässt sich die Ursache nicht bestimmen.

Für Akt 8 gibt es keinen RegionWing8 im regulären Satz der Regionalhöfe. Die Laufzeit erzeugt das Reisegelände aus drei vorhandenen Karten, bindet Gehölz und Felsen über Namen und erstellt Höhlen aus Dungeon-Modulen. Deshalb gilt die Dungeon-Zeile für den verfügbaren Bauteilsatz. Die tatsächliche Elementauswahl variiert nach Karte und Spielstand.

Beim Himmel lädt `WorldSkyPresentation` den Shader `AshenWorldSky`. Die Flammenbeleuchtung verwendet `AshenFlame`. `AshenAtmosphere` erzeugt die Partikeltextur und das Material im Spiel und verwendet den Shader `AshenCrypt/Atmosphere`. Die Audiobibliothek unter `Assets/PrivateArt/Resources/AshenAtmosphere.asset` hat 89 erreichbare Dateien. Die ungebundene Fab-Paketspalte ist für solche prozeduralen Effekte kein sinnvolles Qualitätsmaß. Der vorhandene reduzierte Effektmodus begrenzt den Kryptennebel auf sechs Partikel gegenüber 24 im vollen Modus.

## Originalstatue für den neuen Chor

Der bestehende Director leitete die Qualitätsfrage über die Route `review` an `asset_pipeline` und `materials`. Er verwies auf fünf gepinnte Prüftechniken für Asset-QA, Mehransichten, Optimierung und Bewegungsprüfung. Daraus folgten hier überprüfbare Entscheidungen für Ansichten, UV-Erhalt, Materialzuordnung und Spiel-LOD.

Über den privaten Director-Katalog wurden das originale FBX und sechs Originalkarten aus Unity-Produkt **306635**, Paketstand **1583624**, separat mit der jeweiligen Asset-Version geladen. Der Blender-Import ergab vier Künstler-LODs mit 33.352, 16.676, 8.338 und 4.168 Dreiecken sowie einen separaten Konvexkörper. Das Spielmodell verwendet **LOD2 mit 8.338 Dreiecken**. Nach dem Export bestätigte der FBX-Reimport 4.886 Vertices, zwei UV-Layer, einen Sockel mit 1.988 und die Figur mit 6.350 Dreiecken. Der Quellmaßstab entspricht 1,955 m Breite, 2,204 m Tiefe und 4,183 m Höhe. Vier orthografische Ansichten zeigen die Vorderseite in Blender aus Richtung −X.

Sockel und Figur behalten ihre getrennten Materialslots. Jedes Set enthält Albedo, normalisierte Tangenten-Normalen und eine lineare Maske mit Metall in R, AO in G und Glätte in A. Jede Karte misst 1.024 × 1.024 Pixel. Die ursprüngliche Normalmap-Importer-Einstellung verwendet lineare Daten ohne Grünkanalumkehr. Modell und sechs Karten belegen zusammen 7.224.173 Byte im privaten Arbeitsordner. Auflösung und Dateigröße liefern keine Messung des GPU-Speicherbedarfs auf Android.

| Beleg | SHA-256 |
| --- | --- |
| Schiefernest-Prefab vor Ausbau | `efc63cb09e9dd00e18e397487e0d0cab88b4c462b517cb225d7fb6a1f426244a` |
| My-Assets-Auszug | `5df549ecaf0a341a90038dc34b1b7e84cf6fba595b063676582a809650092899` |
| Unity-Cloud-Katalog | `28f735e05129a73f6209f421c0f05c93876ab8087f3f4586fcd0c3a961feba77` |
| Fab-Inventar | `9bc891958831e981ead741631bb2715e1b572e9ef17300e17f5172ebaba83d01` |
| Original-FBX | `67bd38746e53eac08cca8bdc1076b393f81e4b6d678374981a1af54ee2d56c22` |
| Exportiertes LOD2-FBX | `85a8506f7733b4c206ae2e7214d9ff6925bb43c7716d7c2bb70dfe28e6f97861` |
| Privates Quellen- und Ausgabemanifest, `palisade-chor-20261204/statue/delivery.json` | `890e368564366f78dda84784dc2d6a885090a75ee4239143af910ef4934dbe98` |

## Nächste konkrete Bearbeitungsstellen

1. **Bärengalerie und Reisehöhlen.** Modular Cave liefert mit `SM_RockWall_E` und `SM_Arch_B` konkrete Prüfkandidaten für Felsrücken und den Höhleneingang. Große Silhouetten neben dem Laufweg benötigen eine Sichtprüfung mit der normalen Kamera und freiem Platz für Bären und Spieler.
2. **Halle der Stifter und Verfallene Wegwacht.** Beide Flügel tragen vorhandene Aschenwacht-Kunst. Für die Halle stehen Crownfall-Fenster und -Säulen bereits im Hauptprojekt. Für die Wegwacht passen beschädigte Ravenhold-Mauersegmente. Ein Seitenvergleich bei gleichem Licht zeigt, ob die Architektur lesbarer wird.
3. **Dorfhäuser und Höfe.** Aschengrenze verbindet bereits vier Cloud-Pakete. Weitere Arbeit sollte sich auf einen konkreten Eingang, Dachumriss oder Übergang konzentrieren. Am Brennerhof lohnt zuerst der Vergleich des Ofens mit Boden, Feuerlicht und Rauch im laufenden Spiel.

Im fertigen Chor bestanden die beiden finalen PlayMode-Fälle in Unity 6000.6.8f1: der Hin- und Rückweg durch das Tor und die bestehende Tiefscharrer-Regression. Die Spielkamera-Aufnahme entstand mit OpenGL Core über llvmpipe. Eine Messung auf dem Tablet steht aus. [Finale Test-XML](playmode.xml) · [Ergebnis und Bildprüfsummen](ergebnis.json)

## Höhlenabschluss nach der ersten Choransicht

Die erste Unity-Ansicht zeigte hinter den Mauerkronen den offenen Horizont. Für den Abschluss wurden die Director-Fachbereiche Weltgestaltung und Dungeons über die Route `level` erneut konsultiert. Der Abgleich ergab einen konkreten Baustein aus **Modular Cave** (Unity-Produkt **306634**, Paketstand **1583632**). Der Director lud das Original-FBX `SM_RockWall_E` sowie das eingebettete Material `MI_RockWall_E_Simple` mit dessen beiden Texturabhängigkeiten. Die zusätzlich geprüfte Shader-Graph-Variante scheiterte am nicht unterstützten Dateityp. Das vom FBX tatsächlich angeforderte einfache Material war vollständig verfügbar.

Für die Galerie wurde der dritte von fünf Künstler-LODs exportiert. Der unabhängige FBX-Reimport bestätigte **1.886 Dreiecke**, 1.401 Vertices, zwei UV-Layer und einen Materialslot. Der Fels misst 15,49 m in der Breite, 13,70 m in der Tiefe und 13,05 m in der Höhe. Sein Ursprung liegt 6,52 m über der Unterkante. Vier orthografische Ansichten zeigen einen Überhang mit einer konkaven, stark zerklüfteten Seite aus Blender +Y. Die Original-Texturen für Farbe und Normale messen bereits 1.024 × 1.024 Pixel und wurden bytegleich übernommen. Das Material nutzt UV0 mit Wiederholung 1, Metallwert 0, Glätte 0,5 und Normalenstärke 1.

Privates Modellmanifest `d30ea6c9d03afa4cc7b56637e19823a228e48a7d6280e60c43860cdaa76f8924`, Materialmanifest `999635aa0963b5a969ff937af4a16660337a80001cd214b463e820af6806a799`, Spiel-FBX `47d300d6eff467387fb3cc346a1a19a3fd73d231acb2f1903c3edbc68e250b6d`. Der private Nachweis `palisade-chor-20261204/cave/delivery.json` bindet die Eingangs- und Ausgabedateien, SHA-256 `918a881b405f096b3a7f077891dabe1393c4c475e279f44c4cfda9fd3a420b13`.
