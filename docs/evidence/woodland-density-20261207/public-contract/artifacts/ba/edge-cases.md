---
run_id: "WOODRECOVER-20261207"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Edge cases

| Edge ID | Related REQ | Scenario | Expected behavior | Risk | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| EDGE-001 | REQ-002 | Ein Header-3/4-Stand enthält 24 Zeilen, davon acht tote Gegner. | 24 Zeilen ergeben Layout 1/Population 24; Leichen bleiben Teil des Zustands. | Zählen nur lebender Gegner würde die falsche 16er-Familie auswählen. | CLAIM-002 |
| EDGE-002 | REQ-002 | Ein korrekter Header mit passender Zeilenzahl enthält falsche Feldzahl oder ungültigen Inhalt. | Innerer und vollständiger Loader lehnen ab; keine zweite Familieninterpretation. | Ein Retry könnte beschädigte Bytes legitimieren. | CLAIM-002 |
| EDGE-003 | REQ-002 | Eine Relabel-/Kürzungsprobe ist bytegleich mit gültigen Main-Bytes. | Als gültigen Layout-2-/16er-Stand akzeptieren; Prüfsumme nicht als Writer-Authentifizierung deuten. | Pauschale Manipulationsablehnung würde echte historische Saves aussperren. | CLAIM-002 |
| EDGE-004 | REQ-002 | Spieler, Gegner oder Drop steht ausschließlich auf dem Kammweg. | Die einmal gewählte Layoutrevision entscheidet; Main-16 akzeptiert, PR-24 mit Layout 1 lehnt ab. | Header allein würde falsche Begehbarkeit und Beuteorte erlauben. | CLAIM-002 |
| EDGE-005 | REQ-003 | Ein historischer Lauf wird als Todescheckpoint geladen und anschließend neu gestartet. | Tod bleibt bis zur echten Restart-Aktion; deren Spieler-Respawn erhält Familie, Gegner, Beute, Truhen und RNG. | Restart könnte unbemerkt auf aktuelle Dichte migrieren oder Beute verdoppeln. | CLAIM-002, CLAIM-003 |
| EDGE-006 | REQ-003 | Höhlenrückkehr und Mühlenrückkehr sehen beide wie erneutes Betreten aus. | Höhle führt in denselben Lauf; Mühlenausgang markiert NeedsNewRun, der spätere echte Wiedereintritt erzeugt den Folgelauf. | Gemeinsamer Szenenpfad könnte die Migrationsgrenze verwischen. | CLAIM-002, CLAIM-003 |
| EDGE-007 | REQ-003 | Zwischen Mühlenausgang und Wiedereintritt oder unmittelbar nach neuem Lauf wird erneut geladen. | Markierung bleibt bis zum echten Eintritt erhalten; danach Run/Seed nicht nochmals erhöhen. | Doppelter Seed-/Laufsprung. | CLAIM-002, CLAIM-003 |
| EDGE-008 | REQ-005 | Gewöhnlicher ungeflaggter Beleg für ID 216–223 ist gültiges historisches Inventar, der Save behauptet zusätzlich Schulterbesitz. | Inventar-Positive bleibt gültig; gefälschter Besitz-Negative scheitert für beide 16er-Familien und beide Kataloge bei gleichem/fremdem Seed. | Zu breite Reparatur löscht Altbeute; zu schmale lässt Fremdseed-Ausstattung zu. | CLAIM-004 |
| EDGE-009 | REQ-005 | Eine echte Schulter eines zusätzlichen Ritters wurde im historischen Layout-1-/24er-Lauf erworben, später ändern sich Seed und Layout. | Beleg, Besitz, Ausrüstungszustand und Ordinal bleiben genau einmal gültig. | Eine globale Sperre zusätzlicher oder fremdseediger Quellen würde gültige Beute verwerfen. | CLAIM-004 |
| EDGE-010 | REQ-005 | Ein toter Nicht-Ritter trägt gewöhnliche gültige Beute und wird als Pending-Schulterquelle markiert. | Gewöhnlichen Drop akzeptieren, Schulteranspruch ablehnen. | Tod allein ersetzt die bestehende Gegnerart-/Ausrüstungsberechtigung. | CLAIM-004 |
| EDGE-011 | REQ-005 | Pending und Besitz/Inventar beanspruchen dieselbe Auszeichnung, die Equipment-Hülle fehlt oder ihr FirstOrdinal liegt zu spät. | Bestehende Exklusivitäts-/Ordinalprüfungen lehnen den vollständigen Save ab; passende positive Kontrollen bleiben gültig. | Doppelte Vergabe oder zeitlich unmögliche Herkunft. | CLAIM-004 |
| EDGE-012 | REQ-001 | Header 6 enthält einen toten zusätzlichen Ritter und dessen noch nicht aufgenommene Schulter. | 24 Zeilen und Quelle über Reload erhalten; echter Pickup wechselt zu Header 5 ohne zusätzliche Vergabe. | Leichenfilter oder vorzeitiges Besitzflag zerstört den Pending-Zustand. | CLAIM-001, CLAIM-003 |
| EDGE-013 | REQ-004 | Ein aktueller Kandidat liefert andere Layout-/Welthashes als die alten Writer. | Abweichung erklären und korrigieren; unveränderte historische Referenzbytes bleiben Vergleichsgrundlage. | Neu erzeugte Sollwerte würden die Regression verdecken. | CLAIM-004 |
| EDGE-014 | REQ-006 | Rendering ist langsam, pausiert oder interpoliert zwischen Steps. | Core bleibt bei seinen deterministischen 100-ms-Schritten; Renderzeit entscheidet keinen Simulationszustand. | Wallclock-/Framedelta-Kopplung zerstört Replay-Gleichheit. | CLAIM-005 |
| EDGE-015 | REQ-007 | Awake wendet die bereits bestehende einmalige Combat-v2-Migration auf einen alten Save an. | Historischen Woodland-Token unverändert halten; den tatsächlichen danach geschriebenen Adapter-Checkpoint vollständig bytegleich kalt laden. | Eine Forderung nach unverändertem gesamtem Originalwrapper würde gültige Main-Migration verbieten. | CLAIM-006 |
| EDGE-016 | REQ-008 | Ein fail-fast Core-RED stoppt beim ersten Defekt oder eine native Prüfung ist noch nicht belegt. | Nur tatsächlich ausgeführte Fälle und Ergebnisse nennen; spätere Fälle beziehungsweise native Wirkung bleiben offen. | Diagnoseumfang könnte fälschlich als vollständige Regression oder Unity-PASS gelten. | CLAIM-007 |
| EDGE-017 | REQ-008 | Quellrevision driftet, lokale Originaldateien sind unerreichbar oder eine alte menschliche Entscheidung ist pending. | Betroffene Quellbindung neu herstellen; fehlende Bytes unbekannt und historische Zustände unberührt lassen; aktuelle finale Abnahme gesondert erfassen. | Vermischte Revisionen und übertragene Freigaben erzeugen scheinbare Evidence. | CLAIM-007 |
