---
run_id: ASHEN-105
task_id: INT-001
producer: pm
status: reviewed
revision: 1
---

# Integration im vorhandenen Haupteditor

Nach dem lokalen Weltmerge `0a7f00a0f1f4f67649633a9c0c8de6e383eccee6` wurden die betroffenen .cs.meta-Importer bei gleicher GUID vervollständigt. Privater Git-Endstand ist `ae1db89f75d05f0c667a91bf295d41c108ec1335`. Der laufende Editor 6000.6.8f1 löste bei allen 18 berichtigten Skripten die native Klasse MonoImporter, das richtige MonoScript und die originale Referenz (lokale ID 11500000) auf. Sieben Dateien bleiben lokale Authoringmetadaten. Zwei zusätzliche Leserechte für den Editorbenutzer bewahrten die ursprünglichen Bytes.

Die maschinelle Schlussprüfung `main-final-asset-readback.json` umfasst 196 produktbezogene Dateipfade des Haupteditors mit SHA-256. Jeder der 101 getrackten Pfade wurde gegen den Git-Inhalt am Endcommit geprüft. Der ursprüngliche Abgleich erfasste 184 Projektdateien und 145 private Asset-Abhängigkeiten. Der räumlich getrennte Unity-Prüflauf mit übereinstimmenden Produktbytes bestand 20 gezielte PlayMode- und 26 EditMode-Fälle ohne Auslassungen. Private Bildaufnahmen zeigen den Torweg und das bedienbare Tor, den Burghof, den begehbaren Rittersaal, Krypta und Vollmond.

Der installierte SDLC-Reconciler verglich den Bericht mit Zuteilung, tatsächlichen Änderungen, Produktausgaben und fünf Collector-Belegen. Die Prüfung meldete keine Abweichung. Nach dem Merge und nach der Metakorrektur wiederholte der Integrationsauftrag die vollständige konfigurierte Prüfserie im netzisolierten Hauptarbeitsbereich.

| Prüfserie | Ergebnis | Collector |
| --- | --- | --- |
| Core-Spielregeln | 24.346 Prüfungen bestanden | EVD-17abf88531893f4f |
| C#-Build | erfolgreich | EVD-17100cd74d3c981b |
| Unity-/Android-Projektvorprüfungen | 66 von 66 bestanden | EVD-1bba378e519b862d |
| Director | 76 von 76 bestanden | EVD-dbc7b2fc7674e0d2 |
| SDLC-Projektkonfiguration | gültig | EVD-600f400a97882dbb |

Die Änderung ist im privaten Editor integriert. Hardwaremessungen auf Android und eine menschliche Spielabnahme stehen separat.
