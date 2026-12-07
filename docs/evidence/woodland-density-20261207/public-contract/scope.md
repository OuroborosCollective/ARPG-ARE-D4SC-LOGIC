---
run_id: "WOODRECOVER-20261207"
task_id: "PM-001"
producer: pm
status: draft
revision: 1
---

# Delivery scope

## Included

Die mobile Unity-Anwendung im Repository-Stamm erhält die kleinste Korrektur zur eindeutigen Behandlung bestehender Wildwald-Speicherfamilien und zur populationsgebundenen Feldschulter-Herkunft. Die in request.md aufgeführten Header-/Zeilenzahl-Familien sind abgeleitete Kompatibilitätsverträge der vorhandenen Veröffentlichungen. Neue Durchläufe bleiben bei 24 Gegnern und Layoutrevision 2. Bestehende Zustände und deterministische Erzeugungsfolgen werden erhalten.

Voraussichtliche Produktflächen sind Assets/Scripts/Core/WoodlandState.cs und Assets/Scripts/Core/LootItem.cs. Die 14 eingefrorenen Testdateien bilden die neue Regression. Ihre Übernahme ist bereits bytegleich belegt; Produktcode bleibt bis zur vollständigen nativen Baseline und einem semantischen PlayMode-RED eingefroren.

Dieser Full-Lauf enthält frische Intake-, unabhängige BA-, PM-Anforderungsreview-, Mobile-, Integrations-, unabhängige QC- und Delivery-Arbeit. Bestehende Zugriffs- und Freigabegrenzen gelten weiter.

## Excluded

Keine neue Dichte-, Balance-, Lore-, Art- oder Content-Entscheidung. Keine Übernahme fehlender lokaler Run-Dateien, alten Task-Erfolgs, alter Dispatches oder menschlicher Entscheidungen. Kein DOCX-Update, Haupteditor-Neustart, PrivateArt-/Store-Commit oder Produktionsdeployment. Der historische WOODLAND-20261206 einschließlich DEC-FINALIZE-2bf22c568f und der unerreichbare WOODCOMPAT-20261207 bleiben unangetastet.

## Risks and dependencies

| Risiko oder Abhängigkeit | Konsequenz und Maßnahme | Verantwortlich |
| --- | --- | --- |
| Mehrdeutige Header 3 / 4 | Gesamtzahl aller gespeicherten Zeilen einschließlich toter Gegner genau einmal auswerten; Rundlauf- und Negativfälle prüfen. | Implementierung / QC |
| Fremdseedige Feldschulter | Alte 16er-Zustände dürfen IDs 216–223 nicht als Ausstattung legitimieren; gültige Altbeute bleibt gültig. | Implementierung / QC |
| Laufzeit noch nicht vollständig belegt | Komplette native Baseline und neuer semantischer PlayMode-RED bleiben vor Produktkorrekturen erforderlich. | Runtime-Verantwortlicher / PM |
| Main oder Quellen ändern sich | Pin, Source-Manifest und betroffene Belege neu abgleichen; kein pauschales Editor-Kopieren. | Root / Integration |
| Executor-Ausfall | Neue VPS-Ausführungen kennzeichnen; fehlende Originalbytes unbekannt lassen. | Alle Rollen |
| Finale menschliche Abnahme | Nur eine tatsächlich gegebene Entscheidung zum konkreten Ergebnis erfassen. | Owner / PM |
