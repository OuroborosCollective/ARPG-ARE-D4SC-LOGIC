# Arelogic-Katalog im Ashen Crypt Director Studio

## Cloud und VPS

- Ausgangspunkt ist `83dca5d6aac78a9f84f1f24bf02552db9e77f03d`. Der existierende private stdio-Launcher zeigt auf das dauerhafte Director-Verzeichnis. `project_status` lief nach der Registrierung weiter und meldete für seinen konfigurierten Unity-Workspace `dee256d3649250b6b1af82b335dfbeb154a99955`, Unity `6000.6.8f1`.
- Ein vollständiger Cloud-Leselauf las 145 Seiten und indizierte 14.408 Asset-Versionen aus 29 Asset-Store-Paketen. 14.406 Einträge hatten Paketzuordnung, 12.185 einen Vorschauverweis und zwei verfügbare Geometriewerte. Kategorien werden aus Namen, Typen, Tags und Quellpfaden abgeleitet. Fehlende Messwerte bleiben sichtbar. Die ausgewertete private Indexdatei hat SHA-256 `6697350000c4875a2aac56b476d716578f99628bccf8d805ac0e598cd6f527ea`.
- Der installierte Launcher listete `asset_catalog` und alle sechs bestehenden Aktionen. In getrennt gestarteten Sessions lieferten Status und Suche denselben Indexhash. Text- und Kategoriefilter, leere Trefferliste, veraltete Auswahl, Bereitstellung ohne `execute=true` und Dateizugriff als unberechtigter Benutzer wurden geprüft.
- Zwei eigenständige Cloud-Versionen hatten denselben Anzeigenamen. Die feste FBX-Auswahl lieferte FBX und `.meta`, jeweils bytegleich zum unabhängigen Browserdownload. Für die andere ID lieferte die API ein Prefab samt drei konkreten Abhängigkeiten, FBX, Material und Textur. Der bereitgestellte Satz enthält insgesamt acht Dateien und 49.762 Byte. Manifest-SHA-256 `461995b5029451f8ec54e31332827139ce17c85b238de07e06c39dbbb5adecae`. Die Dateien wurden auf dem VPS einzeln gegen das Manifest geprüft.
- Die bestehende private Plugin-Identität von Ashen Crypt Director Studio wurde von 1.3.3 auf 1.4.0 aktualisiert. Der unabhängige Release-Readback bestätigte 44 bestehende Dateien und die neue Kataloganleitung mit erhaltener Neuro-Review-Anleitung.

## Native Unity-Abnahme

- Ein erster echter Unity-Compile-Versuch auf `6000.6.8f1` wies einen falschen `Task.Wait`-Overload mit `CS1503` ab. Der unveränderte native Prüfpfad lief nach dem Wechsel auf den Millisekunden-Overload erfolgreich mit Exit 0.
- Der native Prüfstart `ashen104-native-cloud-intake-v2` lief in einer isolierten Kopie von `83dca5d6aac78a9f84f1f24bf02552db9e77f03d` mit den nachstehend gebundenen Editor-Dateien. Der tatsächliche Editor-Harness startete eine MCP-Sitzung, wählte die feste Prefab-Version und importierte einen Mesh mit 24 Vertices und 12 Dreiecken. Unity löste FBX, Material und Textur auf. Ein zweites Prefab verwendete dieselben Material- und Textur-GUIDs wieder, insgesamt vier wiederverwendete Dateien einschließlich `.meta`. Der wiederholte erste Import ergab dieselben Pfade. Ein absichtlich falscher Manifesthash wurde abgewiesen. Der Zustand der aktiven Szene blieb unverändert und die bestehende World-Forge-Prüfung meldete `ReviewRequired`.
- Native Log-SHA-256 `9077b7b476fde34d1c2f8b020288d687989183e832e969d1ab052fb59db428da`. Das Log und die konkreten Asset-Identitäten liegen auf dem VPS im privaten Prüfverzeichnis `director-catalog-ashen104-check`.

| Editor-Datei | SHA-256 der nativ ausgeführten Quelle |
| --- | --- |
| `WFAssetIntakeWindow.cs` | `9652c3338a3f475bc7e85463bbd46ded492a3002d7c1f973bb530ef9379e4728` |
| `WFAssetIntakeWindow.CloudCatalog.cs` | `0bc8ae846fa2aa07bb5fc5f241803da0fd9ef95f31a92342bf197c2487d59d0c` |
| `WFAssetIntakeWindow.CloudImport.cs` | `071dfd91082aed4d9b40fa58cf282ad40e572913d20d653bf22f972cd41c02f4` |

Die portable Regression lief mit 83 Director-Tests, 73 Preflight-Fällen mit einem bestehenden Skip und 26.137 bestandenen deterministischen Core-Assertions. Die beiden neuen Cloud-Worker entsprechen im installierten Director den SHA-256-Werten `d6f3331bcd8d820a89ec20bc4a4e8f9560325b6f030e03c005338c1e230df3f6` und `b7124dd807067659561610a100360ffaef844c8257511394ac49d90973ec02ea`.

## Betrieb

Der Harness rendert den Katalog über `asset_catalog`. Im Unity Editor steht dieselbe Aktion im vorhandenen **Tools → World Forge → Asset-Eingang → Arelogic-Cloud-Katalog** zur Verfügung. Ein Refresh aktualisiert den privaten Index aus Unity Cloud. Dauerhafte Quell- und Vorschaudateien werden erst bei einer Auswahl geladen. Bundles enthalten die Cloud-Identität und Quellprüfsummen. Eine Freigabe zur Spielplatzierung verbleibt im bestehenden Editor-Workflow.

Das Host-Setup nutzt den bereits installierten Unity-Cloud-Transport auf `13699105f4fa0aa1ed9b1e9deada9b14849f36e1`. `cloud_catalog_hook.py` registriert die Aktion in der vorhandenen `mcp_server.py`. Die installierte Konfiguration und eine Sicherung des ursprünglichen stdio-Skripts liegen privat am Director. Ein neuer Harness-Prozess übernimmt die Werkzeugliste vom vorhandenen Launcher.

Die zugehörige Datei `Ashen_Crypt_Evidenz_Logbuch.docx` war im aktuellen Zugriff nicht sichtbar. Dieser repositorygebundene Eintrag legt die Prüfung nachvollziehbar ab.


## Übernahme in den laufenden privaten Haupteditor am 3. Dezember 2026

Der geprüfte Katalogstand stammt aus `b3c2aee89ef6ad0528511f3733305c4bf6bda2d8` auf `83dca5d6aac78a9f84f1f24bf02552db9e77f03d`. Die 15 betroffenen Pfade wurden auf der Haupteditor-Revision `ae1db89f75d05f0c667a91bf295d41c108ec1335` zusammengeführt. Im bestehenden Asset-Eingangsfenster wurden die sechs Änderungen des Katalogs auf die vorhandene Blender-Integration angewendet. Beide Studio-Manifeste nennen 1.4.0. Der private Launcher verwendet die beiden oben aufgeführten Worker-Hashes.

Der bereits geöffnete Unity Editor 6000.6.8f1 kompilierte und lud die World-Forge-Assembly mit beiden Katalog-Teilklassen. Die Assembly hat SHA-256 `80ce7d817ba59019fe2c61cfd186b8c470f8b7094c06557d5b40a7110523253f`, die geladene Modulkennung lautet `473116c5-9659-4681-98a7-60b52a3acc43`. Beide Teilklassen stimmen mit den separat nativ geprüften Quellhashes in der Tabelle überein.

Der aktive Editor rief über die vorhandene Katalogmethode den dauerhaften Harness auf. Status und Suche bestätigten jeweils denselben Index mit SHA-256 `28f735e05129a73f6209f421c0f05c93876ab8087f3f4586fcd0c3a961feba77`. Dieser umfasst 22.027 Versionen, 29 Pakete, 221 Seiten und 18.973 Vorschauen. Die Suche nach „castle“ ergab 5.494 Treffer. Der Test wählte die frühere Prefab-Version anhand der drei vom Editor erhaltenen Felder aus und rief die bestehende Bereitstellung auf. Der aktuelle Importpfad prüfte den zurückgegebenen Manifesthash, 49.762 Byte und alle acht Dateien mit ihren drei gepinnten Abhängigkeiten. Anschließend wies er den absichtlich falschen Hash ab. Die aktive Szene behielt Pfad und Änderungsstatus.

Die beiden früher über die Unity-AssetDatabase importierten Prefabs wurden im separaten, dauerhaften Prüfprojekt erneut auf der Platte gelesen. Je acht Quellen bzw. Metadateien, die importierten GUIDs und die bezeugten Versionen stimmen mit den Manifesten überein. Das zweite Manifest hat SHA-256 `cde026f018b9a9140f34ac8801f50fd97a62a607350e74afe026c614c96bcac8`. Der laufende Haupteditor prüfte bei dieser Abnahme den Importplan vor dem Anlegen neuer Projektdateien.

Die Regression auf dem Haupteditorstand umfasst 81 Director-Tests, sechs zusätzliche Python-Bridge-Tests und 40 Node-Tests des Neural Hub. Alle 48 Python-Tests der dauerhaft installierten Director-Laufzeit bestehen ebenfalls. Deren bestehender echter MCP-Test erwartete zunächst sechs Werkzeuge. Er prüft jetzt die vollständige Liste aller sieben Werkzeugnamen, einschließlich der sechs vorhandenen Aktionen. Private Einzelbelege liegen im Prüfverzeichnis `haupteditor-cloud-katalog-20261203`.
