---
run_id: "WOODRECOVER-20261207"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Validation rules

Die Invalid-behavior-Spalte fordert beobachtbare Ablehnung beziehungsweise eine ausdrücklich offene Evidenzgrenze. Sie gibt keine Erlaubnis, Fehler zu normalisieren, Prüfungen zu überspringen oder historische erwartete Bytes neu zu erzeugen.

| Validation ID | Related REQ | Input | Valid behavior | Invalid behavior | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| VAL-001 | REQ-001 | Tatsächlich neu angelegter Lauf und dessen ausstehende/aufgenommene Feldschulter. | Layout 2, Population 24, Header 5/6; Drop und Besitz wechseln genau über die bestehende Sammelaktion. | Reload darf weder einen weiteren Lauf erzeugen noch dieselbe Schulter erneut vergeben. | CLAIM-001, CLAIM-003 |
| VAL-002 | REQ-002 | Header und vollständige Gegnerzeilen, einschließlich Health = 0. | Genau BR-002 bis BR-005 wählen; Population entspricht jeder gespeicherten Zeile. | Unbekannte Header, unpassende Population und Zeilenzahlen 15/17/23/25 liefern false im inneren und vollständigen Loader. | CLAIM-002 |
| VAL-003 | REQ-002 | Feldzahl, kanonische Zahlen, Lauf-/Tickwerte und gespeicherte Flags. | Ungerade Header mit 16 Feldern, gerade mit 17; vorhandene kanonische Werte und Zustandsbeziehungen gelten. | Falsche Form, Header 03, Lauf 0/-1/01 oder ungültige Flagkombinationen ablehnen; keine Fallback-Familie versuchen. | CLAIM-002 |
| VAL-004 | REQ-002 | Vollständiger Save mit intakten äußeren Checksummen, aber manipulierten Gegner-, Beute- oder Truhenfeldern. | Vorhandene Gesundheits-, Cooldown-, Loot-Flag-, Positions-, ID- und Truhenmaskengrenzen erhalten. | Ungültiger Inhalt bleibt nach der gewählten Familie ungültig; Test muss die semantische Prüfung erreichen. | CLAIM-002 |
| VAL-005 | REQ-002 | Spieler-, Gegner- oder Beuteposition ausschließlich auf dem Kammweg. | Layout-2-/16er-Stand akzeptieren, sofern übriger Inhalt gültig ist. | Layout-1-/24er-Stand ablehnen, obwohl sein Header ebenfalls 3/4 ist. | CLAIM-002 |
| VAL-006 | REQ-002 | Relabel-/Kürzungsprobe, deren vollständige Bytes einen gültigen historischen Main-Stand ergeben. | Gültige Layout-2-/16er-Semantik und bytegleichen Rundlauf erhalten. | Keine Ablehnung aufgrund einer nicht in den Bytes belegbaren Writer-Vermutung; keine Behauptung, die Probe sei Original-Writer-Evidence. | CLAIM-002 |
| VAL-007 | REQ-003 | Save/Reload, Tod/Restart, Höhlenrückkehr, Mühlenausgang und Wiedereintritt. | Bestehenden Lauf erhalten; beim echten NeedsNewRun-Wiedereintritt Seed und Run genau einmal fortschalten. | Keine Populations-/Layoutmigration durch Reload, Restart oder Höhlenrückkehr und keine zweite Erzeugung beim Laden des Folgelaufs. | CLAIM-002, CLAIM-003 |
| VAL-008 | REQ-004 | Historische Referenz-SHA256, Layoutsignaturen, Anfangs-/40-Tick-Hashes und gleiche feste Seeds. | Referenz und aktuelle deterministische Ergebnisse vergleichen; gültige Beute- und RNG-Fortsetzung erhalten. | Abweichung offen als Fehler behandeln; Referenz nicht aus dem Kandidaten neu erzeugen und vorhandene Sollwerte nicht still ersetzen. | CLAIM-004 |
| VAL-009 | REQ-005 | 64 Paare aus zwei 16er-Familien, zwei Lootkatalogen, zwei Seed-Kontexten und IDs 216–223. | Kanonisches gewöhnliches Inventar ohne Schulteranspruch akzeptieren und genau einmal erhalten. | Nur um Besitzanspruch/äußere Checksummen veränderten vollständigen Save ablehnen, unabhängig vom fremden Seed. | CLAIM-004 |
| VAL-010 | REQ-005 | Pending-Schulter, Supply-Beleg, Equipment-Hülle und Ordinal-/Quellbeziehungen. | Echte passende tote Ritterquelle, kanonischen Beleg und vorhandene positive Kontrollfälle akzeptieren. | Quelle außerhalb Population, lebende/falsche Art, fehlender Drop, falscher Supply-Seed, zukünftiger Supply-Tick, fehlende Equipment-Hülle oder doppelte/zeitlich unzulässige Ansprüche ablehnen. | CLAIM-004 |
| VAL-011 | REQ-005 | Früher tatsächlich erworbene Schulter aus Legacy/Main/PR-Familie oder gültiger Krypta-Quelle. | Gültigen Besitz, Ausrüstungszustand, Beleg und Ordinal über Reload sowie spätere Seed-/Layoutwechsel bewahren. | Keine pauschale Sperre historischer Fremdseed-Beute; garantierte zusätzliche 216–223-Quellen bleiben im 16er-Stand unzulässig. | CLAIM-004 |
| VAL-012 | REQ-006 | Identische Zustände/Seeds, geordnete Eingaben und 40 Core-Steps. | TickMs 100, je Step genau ein Tick, identische Welthashes und SaveStrings in beiden Läufen. | Jede neue autoritative Wallclock-/Framedelta-/ungesetzte Zufallsabhängigkeit oder Tickabweichung als Vertragsverletzung behandeln. | CLAIM-005 |
| VAL-013 | REQ-007 | Begrenzter Produktdiff auf veröffentlichter Main-Basis mit bestehenden Integrationen. | Aktuelle Verhaltens-/Speicherverträge, Combat-Migration und Core-Autorität erhalten. | Ein Erfolg einzelner Waldtests legitimiert weder eine Serach-/Kampf-/Begleiterregression noch einen neuen Unity-Zustandsbesitzer. | CLAIM-006 |
| VAL-014 | REQ-008 | Native Voraussetzungen, neue Rohresultate, Quellen-/Artefakthashes und unabhängige Reviews. | Tatsächlich passende Ausführung und Grenzen zuordnen; reguläre neue Lifecycle-/Collector-Belege separat erzeugen lassen. | Fehlende, abgebrochene, fremdrevidierte, übersprungene oder nur synthetische Ergebnisse bleiben unbewiesen; kein Gate-PASS durch BA. | CLAIM-007 |
| VAL-015 | REQ-008 | Historische Akten, autorisierter Merge und spätere Owner-Entscheidung. | Historische offene Entscheidungen erhalten; genau ein Memory-Eintrag und tatsächliche konkrete Merge-/Abnahmeherkunft. | Fehlende lokale Dateien, alte Zustimmung, unbekannte Host-Modellwerte oder finale Abnahme nicht erfinden oder übernehmen. | CLAIM-007 |
