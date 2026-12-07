---
run_id: "WOODRECOVER-20261207"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Business rules

Die folgenden Regeln konkretisieren die verknüpften Claims anhand von request.md und den vorhandenen Fixture-/Produktverträgen. Ihre Ausnahmefelder beschreiben geltende Grenzen und keine zusätzliche Freigabe.

| Rule ID | Related REQ | Rule | Exception | Owner | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| BR-001 | REQ-001 | Tatsächlich neu erzeugte Läufe besitzen Layoutrevision 2 und 24 Gegner; ohne/mit ausstehender Feldschulter schreiben sie Header 5/6. | Fortgesetzte gespeicherte Läufe folgen BR-002 bis BR-005 und BR-008. | product-owner | CLAIM-001, CLAIM-003 |
| BR-002 | REQ-002 | Header 1/2 mit genau 16 gespeicherten Gegnerzeilen bedeutet Layoutrevision 1 und Population 16. | Keine andere Zeilenzahl ist für diese Header gültig. | product-owner | CLAIM-002 |
| BR-003 | REQ-002 | Header 3/4 mit genau 16 gespeicherten Gegnerzeilen bedeutet Layoutrevision 2 und Population 16. | Die gleiche Headergruppe mit 24 Zeilen folgt BR-004. | product-owner | CLAIM-002 |
| BR-004 | REQ-002 | Header 3/4 mit genau 24 gespeicherten Gegnerzeilen bedeutet Layoutrevision 1 und Population 24. | Die gleiche Headergruppe mit 16 Zeilen folgt BR-003. | product-owner | CLAIM-002 |
| BR-005 | REQ-002 | Header 5/6 mit genau 24 gespeicherten Gegnerzeilen bedeutet Layoutrevision 2 und Population 24. | 16 Zeilen sind für diese Header ungültig. | product-owner | CLAIM-002 |
| BR-006 | REQ-002 | Alle gespeicherten Gegnerzeilen einschließlich Leichen zählen. Ungerade Header haben 16 Felder, gerade Header mit ausstehender Schulter 17. Genau eine Familienauswahl geht der vollständigen Inhaltsprüfung voraus; ein Scheitern erlaubt keine andere Interpretation. | Nur die vier gültigen Familien; bestehende Inhaltsvalidierungen bleiben wirksam. | product-owner | CLAIM-002 |
| BR-007 | REQ-002 | Akzeptanz richtet sich nach den vollständigen kanonischen Bytes und ihrer gültigen Familiensemantik. Save-Prüfsummen authentifizieren keinen Writer. | Eine Manipulation, die exakt gültige Main-Bytes ergibt, ist als Main-Familie zu akzeptieren; sie wird dadurch kein historisches Originalfixture. | product-owner | CLAIM-002 |
| BR-008 | REQ-003 | Laden, Tod/Restart und Höhlenrückkehr migrieren keine Familie. Der Mühlenausgang setzt nur NeedsNewRun; erst der echte Wiedereintritt erzeugt den nächsten Seed/Lauf mit aktueller Familie. | Der vorgesehene Spieler-Respawn und bereits bestehende Nicht-Woodland-Migrationen bleiben zulässig. | product-owner | CLAIM-002, CLAIM-003 |
| BR-009 | REQ-004 | Historische Layout-/Hashreferenzen, RNG-Zustände und Terrain-, Gegner-, Truhen- und Beutezufallsfolgen bleiben reproduzierbar. Bestehende Layout-Konstruktoren ohne explizite Erweiterung behalten 16 Gegner. | Der bereits autorisierte neue kombinierte Lauf nutzt Layout 2 und 24; sein Kammweg verändert keine zuvor bestimmten Spawn-/Truhenziehungen. | product-owner | CLAIM-004 |
| BR-010 | REQ-005 | Feldschulter-Herkunft verwendet bei gleichem und fremdem Seed die tatsächliche gespeicherte Population. Ein 16er-Zustand berechtigt nie zu zusätzlicher Ausrüstung aus IDs 216–223. | Gewöhnliche gültige ungeflaggte Inventarbelege bleiben gewöhnliches Inventar und erzeugen beim Laden keinen Besitzanspruch. | product-owner | CLAIM-004 |
| BR-011 | REQ-005 | Bestehende Seed-, Tick-, Gegnerart-, Todes-, Drop-, Ausrüstungs- und Ordinalregeln sowie der Ausschluss doppelter Ansprüche bleiben wirksam. Echte erworbene Altbeute bleibt über Seed-/Layoutwechsel gültig. | Gültige Krypta-Quellen und echte zusätzliche Ritter eines historischen 24er-Laufs bleiben zulässig; ein fremder Seed erweitert keinen gespeicherten 16er-Lauf. | product-owner | CLAIM-004 |
| BR-012 | REQ-006 | Jeder Core-Step verwendet weiterhin 100 ms; Simulation und RNG bleiben deterministisch und von Renderzeit sowie ungesetztem Zufall unabhängig. | Rendering darf vorhandene Interpolation verwenden, ohne den Core-Zustand zu bestimmen. | product-owner | CLAIM-005 |
| BR-013 | REQ-007 | Main-Verträge einschließlich Serach, Kampf, Begleiter, Save-Adapter und Combat-Migration bleiben erhalten; Core besitzt Zustand und Beute, Unity projiziert. | Keine neue Balance-, Lore-, Art-, Content-, API- oder Backend-Entscheidung ist in diesem Auftrag enthalten. | product-owner | CLAIM-006 |
| BR-014 | REQ-008 | Vollständige native Baseline und neuer semantischer PlayMode-RED sind vor Produktkorrekturen erforderlich. Danach folgen reale Regression, Quellenbindung, unabhängige QC und reguläre neue Reviews/Gates. | Vorhandene Core-Rohdiagnosen und Writer-Fixtures belegen ausschließlich ihren dokumentierten Umfang; sie ersetzen weder Unity noch Collector-Evidence. | product-owner | CLAIM-007 |
| BR-015 | REQ-008 | Alte Lauf-/Gate-/Entscheidungszustände bleiben getrennt. Merge und finale menschliche Abnahme benötigen ihre tatsächlichen Nachweise; vor autorisiertem Merge erfolgt genau ein kurzer Memory-Eintrag. | Kein neuer DOCX-Schreibauftrag, Haupteditor-Neustart, PrivateArt-/Store-Commit oder Produktionsdeployment folgt aus dem BA-Auftrag. | product-owner | CLAIM-007 |
