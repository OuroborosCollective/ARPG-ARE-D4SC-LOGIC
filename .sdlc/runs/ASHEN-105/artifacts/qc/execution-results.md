---
run_id: ASHEN-105
task_id: QC-001
producer: qc
status: reviewed
revision: 1
---

# Ausführung

Auf Endrevision `ae1db89f75d05f0c667a91bf295d41c108ec1335` führte die QC-Stufe die zentralen Prüfungen im abgetrennten Netzwerk-Namensraum nochmals aus. EVD-ac891acdfe2bbf39 schloss 24.346 Core-Prüfungen ab. EVD-904db01d75a0564a bestand alle 66 Vorprüfungen, EVD-a1f62c235d3414eb alle 76 Director-Tests. EVD-1534b434cb4c834e bestätigt die gültige Projektkonfiguration. Der zusätzliche Build aus der Integrationsstufe ist in EVD-17100cd74d3c981b verzeichnet.

Die unabhängige QA las 20/20 gezielte native PlayMode- und 26/26 EditMode-Ergebnisse ohne übersprungene Tests, dazu die ursprünglichen Fehler-XML. Der PlayMode-Lauf ist `journey-final.xml` mit SHA-256 `2d8a3232d07b4d7e039a3bc09d7b5f51be0204887edb64820b6a766804083761`, der EditMode-Lauf `night-edit-final.xml` mit `d535cd2b11fc8ed8032d80db574f5301f49e770d7c81bd64edfe18ff0c30b81f`. Die danach korrigierten Metadaten bestanden den nativen MonoImporter-GUID-Rücklesetest im Haupteditor.

Der finale Inhaltsabgleich `main-final-asset-readback.json` hat SHA-256 `f8947d27e10a7f8138e20dc7d9b297fa0cc90d81efac5fd502d6a4bf243f2a81`. Alle angeführten externen Belege liegen unter `/var/lib/unityarpg/.local/share/are-arpg/vollmond-welt-20261203`.
