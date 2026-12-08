---
run_id: "WOODRECOVER-20261207"
task_id: "PM-001"
producer: pm
status: draft
revision: 1
---

# Discovery report

## Existing patterns

Memory.md und AGENTS.md wurden vor dieser Intake-Erstellung gelesen. Ashen Crypt ist das eigenständige Unity-ARPG dieses Repositorys. Der Core besitzt Simulation, Speicherzustand und Beuteautorität; Unity projiziert diesen Zustand. Die aktuelle Serach-Integration auf Main bleibt erhalten.

Die beiden vorhandenen Veröffentlichungsfamilien verwenden Header 3 / 4 unterschiedlich. Für die bereits beauftragte Kompatibilitätskorrektur ergibt sich die in request.md dokumentierte Matrix aus Header und Gesamtzahl gespeicherter Gegnerzeilen. Gerade Header tragen die ausstehende Feldschulter. Die Auswahl erfolgt einmal; unbekannte oder unpassende Kombinationen sowie ungültige Inhalte werden abgelehnt. Die fremdseedige Ausstattungsprüfung muss dieselbe gespeicherte Population respektieren wie die übrige Beuteherkunft.

## Affected applications

Nur mobile, root ".", framework generic, language generic gemäß .sdlc/project.yaml; Unity-C#-Core und dessen echte Runtime-Regression. Keine Backend-, Web-, Datenbank- oder neue API-Aufgabe. Die reguläre Schnittstellenprüfung betrifft bestehende Save-/Runtime-Verträge im PM-Anforderungsreview; eine Backend-Stufe wird nicht erfunden.

## Vorhandene neue Quellen und Diagnosen

Der separate Recovery-Baum ist auf Commit cc9731e0f08acc6426f40e49f91536250ae4ca5e, Baum 54100d43ccf676a19ec905a5906385220d285f9b gebunden. Alle 3.148 veröffentlichten Dateien wurden gegen echte Git-Blobs und SHA256 geprüft. Die 14 eingefrorenen Testdateien wurden unverändert übernommen; danach sind 3.160 Sourcepfade gebunden.

Neue, tatsächlich ausgeführte VPS-Diagnosen unter recovery-evidence/:

| Ausführung | Beobachtetes Ergebnis | Quelle |
| --- | --- | --- |
| Komplette veröffentlichte Core-Baseline | Exit 0; 30.026 Assertions PASS | core-baseline-cc9731-vps/record.json |
| Core- und Reflection-Builds | Je Exit 0; 0 Warnungen / 0 Fehler | core-red-cc9731-vps/record.json |
| Collision-Diagnose | Exit 1; echter ursprünglicher PR-Wald bei Versuch 438 abgelehnt; spätere Fälle nicht ausgeführt | core-red-cc9731-vps/record.json |
| Feldschulter-Diagnose | Exit 1; 385 Assertions, 32 Fehler; alle 64 Paare ausgeführt | core-red-cc9731-vps/record.json |

Die 32 falschen Akzeptanzen betreffen fremdseedige Ausstattungsherkunft; alle 32 gleichseedigen Fälschungen wurden korrekt abgelehnt. Die Quellen blieben während der Läufe unverändert. Die echte Seccomp-Hülle wies IPv4-, IPv6- und Unix-Socket-Proben mit EPERM ab. Diese Rohdiagnosen sind keine nachträglich erfundenen SDLC-Collector-Einträge und kein nativer Unity-Nachweis.

Der neue Readback recovery-evidence/recovery-readback.json hat SHA256 948694012c00ecfe9c804569ed8d057d7a1e2310a251dcee45d694f8cec7ea55. Baseline-Record: 6f7a92b021190838582489386dc3241aa05b9a25f407b0935535ca6332256b48. RED-Record: 49da1a21469516a709c355f72dc5db4e5f4f9cb4680ff99e313c380edc25ba82.

## Faktenherkunft und Freigabegrenze

FACT-001 folgt der ausdrücklichen Owner-Entscheidung 24 statt 16. FACT-002 bis FACT-004 halten die beauftragte Erhaltung bestehender Durchläufe, deterministischer Herkunft und gültiger Beute fest. FACT-005 bis FACT-007 folgen den bestehenden deterministischen Integrations- und Evidenzvorgaben sowie dem Auftrag, den aktuellen Main-Vertrag zu erhalten. Diese Fakten werden neu aus den vorhandenen Anweisungen formuliert; sie sind keine behauptete Wiederherstellung der sieben ursprünglichen lokalen Faktenbytes.

Die Familie-/Herkunftsdetails sind technische Ableitungen der bestehenden Verträge und müssen von BA, Implementierung und QC an den eingefrorenen Originalfixtures und aktuellen Quellen überprüft werden. Es wird damit keine neue Produktoption gewählt und keine spätere menschliche Abnahme behauptet.

## Delivery risks

Die vollständige native Baseline und der neue semantische PlayMode-RED bleiben Voraussetzungen für Produktkorrekturen. Laufzeit-, Szenenwechsel-, Speicher- und Herkunftsgrenzen benötigen anschließend echte Regression mit Quellenbindung; alleinige Core-Diagnosen reichen nicht. Der Native-Kandidat bleibt ausschließlich beim Runtime-Verantwortlichen. Ein Neuro-Director-Aufruf des Koordinators lieferte wegen ausgeschöpfter Quote keinen Rat; es wird kein Director-Urteil behauptet.

Die lokale Runtime 1.0.1 stammt aus einer bytegeprüften Kopie vorhandener gepinnter Abhängigkeiten, ohne npm-Installation oder globale Änderung. Bootstrap- und Lifecycle-Aufzeichnungen dokumentieren neue Infrastrukturvorgänge; sie ersetzen keine Collector- oder Produktbelege.
