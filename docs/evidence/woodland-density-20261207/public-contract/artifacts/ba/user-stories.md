---
run_id: "WOODRECOVER-20261207"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# User stories

| REQ ID | Actor | Need | Value | Priority |
| --- | --- | --- | --- | --- |
| REQ-001 | Spieler mit einem tatsächlich neuen Wildwald-Durchlauf | Einen Wald mit Layoutrevision 2, 24 Gegnern und eindeutiger Speicherfamilie 5/6 beginnen. | Die bestehende Entscheidung für höhere Dichte und Kammweg gilt zuverlässig für neue Läufe. | must_have |
| REQ-002 | Spieler mit einem gültigen gespeicherten Wildwald-Durchlauf | Seine anhand von Header und vollständiger Gegnerzeilenzahl erkannte Familie mit unveränderten gültigen Zuständen laden und speichern. | Historische 16er- und 24er-Durchläufe bleiben nutzbar; eine falsche Interpretation zerstört keinen Fortschritt. | must_have |
| REQ-003 | Spieler beim Fortsetzen, Sterben, Wiederaufstehen oder Reisen | Seinen bestehenden Lauf behalten und erst beim tatsächlich erzeugten Folgelauf zur aktuellen Familie wechseln. | Ein Ladevorgang oder Szenenwechsel erzeugt weder Gegner noch Beute erneut und zieht keinen Lauf vor. | must_have |
| REQ-004 | Spieler und unabhängiger Prüfer | Terrain, Begehbarkeit, Gegner, Truhen, Beute und deterministische Fortsetzung anhand unveränderter historischer Referenzen reproduzieren. | Die Kompatibilitätskorrektur erhält Herkunft und Zufallsfolgen. | must_have |
| REQ-005 | Spieler mit Inventar, ausstehender oder erworbener Feldschulter | Nur durch die tatsächliche Population gedeckte Ausstattungsansprüche laden und seine gültige Altbeute weiterhin verwenden. | Fehlende Gegner werden nicht durch fremde Seeds zu Beutequellen; rechtmäßig gültige Belege gehen nicht verloren. | must_have |
| REQ-006 | Spieler und Replay-Prüfer | Die Simulation weiterhin ausschließlich im bestehenden deterministischen 100-ms-Takt fortsetzen. | Gleiche Quellen, Seeds, Zustände und Eingaben ergeben dieselbe Simulation. | must_have |
| REQ-007 | Spieler des aktuellen veröffentlichten Main-Standes | Serach, Kampf, Begleiter, Speicheradapter und bestehende Core-/Unity-Grenzen unverändert weiterverwenden. | Die begrenzte Wildwald-Korrektur beschädigt keine vorhandene Integration. | must_have |
| REQ-008 | Owner, Integrationsverantwortlicher und unabhängige QC | Einen überprüfbaren Fehlernachweis, minimale Korrektur und echte Regression auf den tatsächlich gebundenen Quellen erhalten. | Produktwirkung, Grenzen und spätere Abnahme beruhen auf ausgeführter Evidence. | must_have |

## Scope and authority

Quelle dieser Anforderungen sind request.md, facts.yaml Revision 1, scope.md, assumptions.md und artifacts/pm/discovery-report.md dieses Laufs. Alle acht Anforderungen sind technische Ausformulierungen der sieben freigegebenen Fakten; semantic-claims.yaml hält deren unveränderte typisierte Werte fest. Die Familienmatrix und populationsgebundene Beuteherkunft wählen keine neue Balance.

Das Repository ist das eigenständige Unity-Projekt Ashen Crypt. Betroffen ist ausschließlich die konfigurierte mobile Anwendung im Repository-Stamm. Eine Backend-, Web-, Datenbank-, neue API-, Lore-, Art- oder Content-Aufgabe wird nicht hinzugefügt. Die voraussichtlichen Korrekturflächen WoodlandState.cs und LootItem.cs sind eine technische Arbeitshypothese. BA verändert ausschließlich diese sieben Anforderungsartefakte.
