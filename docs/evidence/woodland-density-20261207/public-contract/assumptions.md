---
run_id: "WOODRECOVER-20261207"
task_id: "PM-001"
producer: pm
status: draft
revision: 1
---

# Assumptions

| ID | Assumption | Impact if false | Owner | Status |
| --- | --- | --- | --- | --- |
| ASM-001 | Der neue Lauf arbeitet auf dem bytegeprüften veröffentlichten Commit cc9731e0f08acc6426f40e49f91536250ae4ca5e. Das ist eine aktuelle Quellenbindung, keine Behauptung, dass Main künftig unverändert bleibt. | Bei Quellenänderungen ist die Bindung der betroffenen Belege neu herzustellen. | integration | confirmed_at_intake |
| ASM-002 | Die zwei identifizierten Core-Flächen reichen für die beschriebenen Defekte aus. Dies ist eine technische Arbeitshypothese, keine Freigabe zusätzlicher Produktänderungen. | Weitere betroffene Pfade müssen vor Bearbeitung konkret begründet und zugeordnet werden. | implementation | open_technical |
| ASM-003 | Vollständige native Baseline und neuer semantischer PlayMode-RED haben bei dieser Intake-Erstellung noch kein hier verifiziertes Endergebnis. | Keine Produktkorrektur beginnen, bevor der Runtime-Verantwortliche diese Voraussetzungen tatsächlich belegt. | runtime | pending_evidence |

## Owner-Entscheidungen und offene Fragen

Die bereits beauftragte Kompatibilitätskorrektur führt keine neue Produktwahl ein. Es wird keine neue Lore-, Art- oder Balance-Entscheidung getroffen. Die spätere finale menschliche Abnahme bleibt ausstehend; der jetzige Arbeitsauftrag ist keine Vorab-Abnahme eines noch nicht gelieferten Ergebnisses.

## Herkunftsgrenzen

Der Checkpoint des ausgefallenen Executors beschreibt nur zuletzt beobachtete Zustände. Er ersetzt keine fehlenden Rohdateien. In diesem Lauf werden ausschließlich vorhandene Quellen und tatsächlich neu ausgeführte Nachweise verwendet. Der alte pending Entscheid und alte Rollen-/Taskzustände werden nicht übertragen.
