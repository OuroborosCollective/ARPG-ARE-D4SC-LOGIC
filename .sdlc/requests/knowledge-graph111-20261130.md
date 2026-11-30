# Issue #111 — bestehende Kausalgraph-Ergänzung fertigstellen und unabhängig prüfen

## Auftrag und Herkunft

Der Owner beauftragt die Erledigung von https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/111 bis zu einer konkret prüfbaren Merge-/Close-Entscheidung. Dieser Lauf nimmt den bereits uncommitted entwickelten Kandidaten im Branch `feat/issue111-verified-causal-inspection` auf. Ausgangscommit ist `27a506c0f0fe7eefc45f375d342cbed407e4305f`.

Die erste Implementierung sowie direkte RED-/GREEN-Ausführungen begannen vor diesem SDLC-Lauf. Sie sind eingehende Quell- und Testbelege, keine nachträglich autorisierten SDLC-Ausführungen. Dieser neue Full-Lauf prüft den vorhandenen Kandidaten vorwärts, führt erforderliche Korrekturen nach echter Aufgabenaktivierung aus und erhebt neue Collector-Evidence. Frühere Delegationen und Testzeitpunkte werden nicht rückdatiert.

## Verbindlicher Umfang

Den vorhandenen read-only Inspector vervollständigen: revisions- und receiptgebundene Graphknoten/-kanten mit kanonischen Ownern, deterministische `why`-, `dependents`- und `unverified`-Abfragen; vor beobachteten Abfragen unabhängigen Digest prüfen und denselben realen Managed-Core-Replay erneut ausführen. Quellenindex und beobachteter Replay bleiben unterscheidbar. Fremde Revisionen, manipulierte Belege, ungültige Kausalbeziehungen und fehlende Quellen werden abgewiesen. Nicht belegte Controller-Ursache und Unity-Anzeige bleiben ausdrücklich unbewiesen.

Bestehende Gameplay-, Save-, Memory-, Quest- und Controller-Owner sowie 100-ms-Takt erhalten. Keine Graphdatenbank, externe Modellabhängigkeit, zweite Autorität oder Unity-Diagnoseansicht einführen. Bestehende Save-/Replay-/SCC-/Negativtests, direkte Inspector-Belege und tatsächliche CPU-/Speichermessung auswerten. Kein neuer APK-/Geräte-/Deployment-Nachweis wird aus Managed-Core-Tests abgeleitet.

## Abschlussgrenze

Ergebnis ist ein unabhängig geprüfter, dokumentierter Kandidat samt neu erhobenen Tests und expliziten Grenzen. Die abschließende Owner-Entscheidung bleibt offen. Dieser Lauf erteilt keine Merge-, Issue-Close-, Produktions-, Billing- oder Veröffentlichungsfreigabe.
