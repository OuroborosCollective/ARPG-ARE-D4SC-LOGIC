---
run_id: ASHEN-103
task_id: MOB-001
producer: frontend
status: draft
revision: 1
---

# Wildwood und der Vorplatz des Herrenhauses

MOB-001 bleibt im Status `running`. Der vollständige Weg vom Dorf zum Vorplatz, der Neustart aus dem tatsächlichen QA-Spielstand und die Rückkehr zum Dorf bestanden im Haupteditor. Bei der visuellen Abnahme bleibt REQ-002 offen. Der native Editor löst alle fünf Original-Normalmapbindungen auf. Das Ausschalten der beiden Ziegel-Normalmaps änderte am geprüften Eingang in zwei getrennten Durchläufen jeweils 0 von 256.000 Pixeln. Die unveränderte Mindestanforderung beträgt mehr als 40 Pixel mit einer RGB-Summendifferenz über 4.

Der Auftrag `ASN-11857407802174463854` liegt in Revision 2 vor, SHA-256 `dac0a5c2f5bf13be4df976967f525a498417eac7976eca1e01dd5d256a290622`. Die gebundenen Fakten haben Revision 3, SHA-256 `9e3092e0e41921d48fe63328be8132d3986be46dccf28917ae0f1d0ae50ae286`. Die Hauptprüfung lief auf dem ursprünglichen Arbeitsstand `dee256d3649250b6b1af82b335dfbeb154a99955` einschließlich der vorhandenen Besitzeränderungen, im Editor `6000.6.8f1 / 237b6593792b` und mit .NET-SDK `8.0.318`.

## Route und Spielstand

Am Wegweiser in Aschengrenze lädt die bestehende Kontextaktion die Wildwood-Szene. Am vermessenen Eingang wechselt dieselbe Aktion zum begehbaren Vorplatz. Der Core erlaubt genau eine Expedition. Der AC22-Abschnitt `resource-land.v1` bindet `wildwood.haunted-mansion` an die Layoutrevision, den Dorfseed, den geparkten Tick, die genaue Torposition, die Phase und die aktuellen X/Z-Koordinaten in Millimetern. Das Originalgelände liefert die Höhe. Der bestehende Forge-Dorfcheckpoint behält seine eigenen Werte für Position, Personen, RNG und Kampf. Im Altstand ohne Forge stellt der Routenabschnitt den geparkten Tick und die Torposition wieder her.

Angenommene Bewegungen und Phasenwechsel schreiben über den vorhandenen Speicherpfad. Leerlauf, doppelte Eingaben und eine vom Gebäude abgewiesene Bewegung lassen Primär- und Sicherungsslot unangetastet. Die Unity-Prüfung verwendete den abgetrennten QA-Schlüssel `ARE_QA_HauntedMansion_v1` und stellte vorherige Testwerte wieder her.

| Anforderung | Tatsächlicher Nachweis |
| --- | --- |
| REQ-001 und REQ-003, Route und Persistenz | Vor dem abschließenden Materialimport lief `ashen103-mob001-mansion-green2.xml` bis zum Ende. 1.196 feste Schritte zum Punkt X/Z/Y 447723/549880/64211 mm, fünf Schritte in den Vorplatz, weitere drei bis zur Gebäudesperre. Ein neuer `ArenaRuntime` lud den echten Primärslot und setzte bei derselben Position und demselben Tick fort. Der Spieler lief zurück zum Wegweiser bei 19840/−60 mm. Der vollständige Dorfspielstand war anschließend bytegleich. Ein weiterer Start blieb im Dorf. XML-SHA-256 `a19818664e29c1cc682408a3deb5c0cca83dd6dcf7a9d875b99ab3b7295196a1`. |
| Bestehender Wildwood-Weg | `ashen103-mob001-wildwood-green.xml`, beide Tests bestanden. Eintritt in 7.047 ms, 34 Ladeframes, 0 voll gerenderte Dorfframes. SHA-256 `8dc0bbe1a1ec65f4b9cb9e43573d4a16b31c0020c069fc2c386107ca3c4af1b6`. |
| REQ-004, Determinismus | 100 ms pro Tick. Vor der Korrektur fiel der Altstand von Tick 69 auf 0, danach lud er Tick 69. Der unabhängige Vorher-/Nachher-Vergleich bestätigte dieselben 12 Grundrisse für 41, 123, 777 und 778 auf drei Ebenen, dieselben zwei V2-Baupläne und denselben AC14-Spielstand. Beide echten AC22-Besitzerslots haben vor und nach den Tests jeweils identische Eingabe- und kanonische Ausgabehashes. Die Einzelwerte stehen in `MOB-001-pruefprotokolle/seeds-{vorher,nachher}.txt` und `slots-{vorher,nachher}.sha256.txt` im privaten Prüfarchiv. |
| REQ-005, Herkunft und Wiederherstellung | Die eingerichtete Szene, das Originalprefab und die Höhenbytes stimmen mit den geprüften Ausgangsbytes überein. Das Vorher-Archiv `HauntedMansion-Integrationsschnitt-dee256d-20261203T015118Z.zip` hat SHA-256 `d440d4df9f676b19f43447e4f4443f76659b3e80864427be1704c8ba3190deab`. Die zusätzliche private Sicherung mit 74 Einträgen hat SHA-256 `a558b184abf15bcacfc7c09871d8f395aaab923816ee0275e51266d88ff7871e`. |

Vor den Korrekturen zeigten reale Prüfungen einen ungültig akzeptierten Routenabschnitt, einen falschen Primärslot nach Eintritt, eine akzeptierte doppelte Eintrittsanfrage und den verlorenen Altstandstick. Ein weiterer nativer Lauf deckte die unerwünschte Positionsverschiebung des Forge-Tors auf. Die ursprünglichen Befunde stehen in `verification/core-red.log`, `clock-red.log`, `ashen103-mob001-village-red-retry1.xml`, `ashen103-mob001-mansion-red.xml` und `ashen103-mob001-mansion-green1.xml`.

## Originalmaterial und offene Bildprüfung

Der Abgleich mit der erworbenen Unreal-Textur `T_Bricks01_N.uasset` (SHA-256 `43422c5c1e66347438ef1aaa8e2b1c1509e7434d17b33a32be99a8e52ef82e37`) bestätigte die lineare 4096²-RGBA16-Quelle. Alle 134.217.728 Quellbytes konnten bitgenau rückkodiert werden. Ein unabhängiger Decoder las die gespeicherten Komponenten der 2048²-RGBA16-Ableitung identisch zurück. Die Originaldaten behalten ihre DirectX-Grünrichtung. Unity konvertiert sie einmal mit `flipGreenChannel`. Die Textur ist als lineare Normalmap mit maximal 2048 Pixeln und GUID `263849687327ac98881a49a6bfed6b7d` importiert. Beide Ziegelmaterialien binden sie im Bump-Slot mit aktiviertem `_NORMALMAP`. `MOB-001-brick-quelle.json` im privaten Prüfarchiv hat SHA-256 `50d08bd0bf37bef25c2ccf6f139bcc98d5086001519cda1fc66985f10c3c5f4d`.

Die folgenden vier privaten Produktpfade beziehen sich auf `Assets/PrivateArt/Ressourcenland/Mansion/`. Die beiden Materialien stammen aus dem überprüften Vorher-Archiv. PNG und Importer-Meta wurden für die originale Ableitung angelegt. Der Git-Änderungssatz enthält den öffentlich verwendbaren Quellcode. Die tatsächlichen Bytes aller vier privaten Pfade stehen separat im Ergebnis des provisionierten Preflights `EVD-f7bcfeb31e3c6bca`.

| Produktpfad | SHA-256 vorher | SHA-256 nachher |
| --- | --- | --- |
| `Materialien/MI_Bricks_External_Wall.mat` | `cbb46f59ac9ded8e90c2f185c410eb3be9d4375ae02fe1bd21ec13ec8d7452db` | `5e9ef27f2c3a2d7508a9d5d1aee6c8134bf39ae638098277a697ed3815a17a16` |
| `Materialien/MI_Bricks_External_BaseWall.mat` | `f4051a7830ab989979fe3c9ddebcc44d6e9c6ee5dbc9e38ce8982c122b4ec2fd` | `4c767ecb32e3a2464d3af8e2edb8228f35f52157320edc768b8729562b2b44e1` |
| `Texturen/T_Bricks01_N.png` | fehlte | `05a4b3a826912ab6945c384cc8b43cddf480caa8a06920f5828c2b25324e22f1` |
| `Texturen/T_Bricks01_N.png.meta` | fehlte | `e0a245e96a4f21a7e976a53dae7e6315bda82283a6429d2891faad007a0aca51` |

Das geladene Originalmodul hat 1.772 Vertices, 1.977 Dreiecke, fünf Submeshes, Normale, zwei UV-Kanäle und neun aktive MeshCollider. Im früheren grünen Lauf änderte das Ausblenden des Renderers 30.981/256.000 Pixel. Der unabhängige Editor-Readback nach dem Import löste fünf URP/Lit-Materialien mit Base Maps und Normalmaps sowie 22 Abhängigkeiten auf. `MOB-001-eingang-editor-nach-import.json` hat SHA-256 `4ea6d9f8456394430d331844a3e872aea2f486d6789d7f40b0fbc14c283692bf`.

| Native Prüfung | Ergebnis |
| --- | --- |
| `ashen103-mob001-brick-red.xml` | Vor der Reparatur war der Bump-Slot am Original leer. SHA-256 `83f37b600242bb32cab6be4cb61b7d802155164298193744b7592dc50b499cba`. |
| `ashen103-mob001-mansion-final.xml` | 1/2 bestanden. Der Materialbindungstest bestand nach dem Import. Der Laufweg erreichte den Vorplatz und scheiterte am Normalmap-Bildvergleich mit 0/256.000 Pixeln. Dieser Durchlauf endete vor dem Rückweg. SHA-256 `7503bfebb95e3172eec486664e8083fa4f5c63652d801c12079c7f37d5e51ca5`. |
| `ashen103-mob001-mansion-slots.xml` | Die zusätzliche Slotdiagnose wies die tatsächliche Sichtbarkeit beider Ziegelmaterialien nach. Die Wand trug 1.064, der Sockel 13.650 Pixel bei. Der Normalmap-Vergleich scheiterte wieder mit 0/256.000 Pixeln. Beide vollständigen Vergleichs-JPEGs im Ordner `verification/` haben SHA-256 `cbe8169368342158cf26a563cdbf88a8c8a2dafe1b7128f885413153d44c3488`. XML-SHA-256 `7d1be4861631cb569655e2d16f52fa446d0b6c51cf6c1e06678c702c7fd16f44`. |

Die letzten Vollbilder gehören zur Slotdiagnose (`slots-*.jpg`). Die erste Abschluss-XML ist mit den vor dem Folgelauf gesicherten Miniaturen (`final-*-small.jpg`) dokumentiert. Die vorherigen Vollbilder des grünen Routenlaufs sind gesondert bezeichnet. Die Szene hat SHA-256 `b3c1e6339c6873ccf35e7596516db75796c723d537d39ccaec975f08ed3f737d`, das Eingangs-Prefab `7afa5b9e5ee2d459d82aad1a8ac2a6e5ebc667eb4c4b2bcf0ca1d0e8d7d89331` und der Wildwood-Datensatz `89bc34e0d93826747bf5df91f2cd248a7f97df3e7cedb21941e3d7666a06e43d`.

## Abschlussprüfungen

Der offizielle Collector lief nach den nativen Materialprüfungen in einem eigenen Netz-Namespace. Er prüfte ein einziges Loopback-Interface und eine leere Routingtabelle, bevor er alle vier Befehle startete. `verification/collector-final.json` hat SHA-256 `d900eb2f093b350af511142c843585160ff955633b97b0211fe5c79b27352ea8`.

| Befehl | Ergebnis | Collector-ID |
| --- | --- | --- |
| `sdlc_test` | 23.721 deterministische Core-Assertions bestanden | `EVD-5ef6c5c0f1d2a1d4` |
| `sdlc_typecheck` | Build mit 0 Fehlern | `EVD-44560d8c0db12716` |
| `mobile_analyze` | 66 Preflights bestanden, einschließlich der vier privaten Produktpfade. Acht separate Negativkontrollen wiesen fehlende oder falsche Bytes für jeden Pfad zurück. | `EVD-f7bcfeb31e3c6bca` |
| `foundation_verify` | 76 Director-Tests bestanden | `EVD-405482803cc0ad11` |

Die überprüfte Spielfläche endet am Vorplatz. Ein Innenraum, Kämpfe im Herrenhaus, ein APK und ein physischer Android-Gerätelauf gehörten nicht zu diesen Prüfungen. Die visuelle Anforderung bleibt für die Review-Übergabe offen.
