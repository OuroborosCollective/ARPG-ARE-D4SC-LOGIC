---
run_id: "WOODRECOVER-20261207"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Acceptance criteria

Alle Kriterien beschreiben erforderliches Verhalten und erwartete Nachweise. Ihre Aufnahme ist weder ein ausgeführter Test noch eine Anforderungs- oder Produktfreigabe. Die genannten vorhandenen Testdateien sind Prüfverträge; ihre tatsächliche Ausführung muss gesondert belegt werden.

## AC-001

requirement_id: REQ-001
claim_ids: [CLAIM-001, CLAIM-003]

Given der bestehende Transport-/Waldzugang erzeugt tatsächlich einen neuen Durchlauf
When der Core den Lauf anlegt und der vollständige Spielstand gespeichert und wieder geladen wird
Then besitzt der Wald Layoutrevision 2 einschließlich Kammweg, 24 gespeicherte Gegner mit IDs 200 bis 223 und ohne ausstehende Feldschulter Header 5 mit 16 Feldern; das Laden erzeugt keinen weiteren Lauf

evidence_expected: WoodlandTokenCollisionTests.NewCombinedRunsUseUnambiguousVersions und nativer Test NewCombinedWoodlandRunUsesFiveAcrossReloadAndActualReentry mit Quellbindung, tatsächlichem Adapter-Checkpoint und Szenenersetzung.

## AC-002

requirement_id: REQ-001
claim_ids: [CLAIM-001, CLAIM-003]

Given ein neuer Lauf aus AC-001 und ein über den echten Kampf-/Beutepfad getöteter berechtigter Ritter
When seine ausstehende Feldschulter gespeichert, kalt geladen, über die bestehende Sammelaktion aufgenommen und erneut geladen wird
Then schreibt der ausstehende Zustand Header 6 mit 17 Feldern und 24 Gegnerzeilen einschließlich der Leiche; nach Aufnahme gilt Header 5, genau ein unveränderter Beleg ist im Inventar und dieselbe Schulter wird nicht erneut vergeben

evidence_expected: Core-Fall für Version 6 und NewCombinedWoodlandPendingPauldronUsesSixAndReloads; arrangierte Zielgesundheit als Testanordnung kennzeichnen und echte Kill-/Pickup-/Adapter-Ausführung nachweisen.

## AC-003

requirement_id: REQ-002
claim_ids: [CLAIM-002]

Given die sechs unveränderten Originalfixtures legacy-forest, legacy-pending, main-forest, main-pending, pr-forest und pr-pending aus den drei gebundenen historischen Writern
When CharacterProgression.TryLoad lädt und SaveString sowie Woodland.Token unmittelbar erneut ausgibt
Then werden alle sechs akzeptiert, vollständige Save- und Tokenbytes bleiben gleich, und die Familien sind 1/2 mit 16 Zeilen = Layout 1/Population 16, 3/4 mit 16 Zeilen = Layout 2/Population 16 sowie 3/4 mit 24 Zeilen = Layout 1/Population 24

evidence_expected: WoodlandTokenCollisionTests.Manifest und OriginalRoundTrip gegen WoodlandCollisionOriginals.cs; Original-SHA256 und Writer-Revisionen aus docs/evidence/woodland-density-20261207/original-writers/ rücklesen.

## AC-004

requirement_id: REQ-002
claim_ids: [CLAIM-002]

Given ein ansonsten gültiger Token einer freigegebenen Familie, dessen Gegnerzeilen auch tote Gegner enthalten
When die Speicherfamilie aus Header und Gesamtzahl aller gespeicherten Gegnerzeilen bestimmt wird
Then zählen lebende und tote Zeilen gleich; insbesondere bleiben 24 Zeilen mit acht Toten Population 24, und Header 5/6 ist ausschließlich Layout 2/Population 24

evidence_expected: Positive Familien- und Leichenkontrollen im Core; vollständige Zeilen zählen und die einmalige Auswahl der Familie im Produktdiff nachvollziehen.

## AC-005

requirement_id: REQ-002
claim_ids: [CLAIM-002]

Given vollständige Negativspielstände mit korrekt erneuerten äußeren Prüfsummen, aber unbekanntem Header, 15/17/23/25 Gegnerzeilen, falscher 16-/17-Feldform, nichtkanonischen Zahlen oder ungültigen Gegner-/Beuteinhalten
When der innere Woodland-Parser und der vollständige CharacterProgression-Loader diese Bytes lesen
Then lehnen sie die jeweils ungültigen Eingaben ab; Header 1/2 mit 24 Zeilen und 5/6 mit 16 Zeilen werden abgelehnt, und inhaltliches Scheitern nach einer Familienauswahl führt zu keinem zweiten Interpretationsversuch

evidence_expected: WoodlandTokenCollisionTests.RejectMalformedTokens mit innerem und vollständigem Ladeweg, einschließlich Header 0/7/9/-3/03/leer und der vorhandenen kanonischen Zustandsgrenzen; Review der einmaligen Auswahl. Ein bloßer Checksum-Fehler erfüllt dieses Kriterium nicht.

## AC-006

requirement_id: REQ-002
claim_ids: [CLAIM-002]

Given eine ausdrücklich manipulierte Testeingabe, deren vollständige resultierende Bytes einen gültigen Main-Stand mit Header 3 und 16 Zeilen bilden, darunter die dokumentierte Kürzung des PR-Fixtures auf exakt die originalen Main-Bytes
When der vollständige Loader diese Bytes validiert
Then akzeptiert er den gültigen Layout-2-/16er-Stand und erhält seinen Rundlauf; er behauptet keine aus der Prüfsumme ableitbare Writer-Identität und lehnt ihn nicht wegen der Herstellung der Testeingabe ab

evidence_expected: WoodlandTokenCollisionTests.HistoricalUnionHasNoWriterAuthentication mit Byteidentitätskontrolle; manipulierte Eingabe getrennt von unveränderten Original-Writer-Ausgaben kennzeichnen.

## AC-007

requirement_id: REQ-002
claim_ids: [CLAIM-002]

Given eine Position, die auf dem Kammweg der Layoutrevision 2 begehbar ist und auf Layoutrevision 1 nicht, jeweils für Spieler, Gegner oder ausstehende Beute
When ansonsten gültige Header-3/4-Spielstände mit 16 beziehungsweise 24 Zeilen geladen werden
Then wird die Position nur in der aus den Bytes gewählten Layout-2-/16er-Familie akzeptiert und in der Layout-1-/24er-Familie abgelehnt

evidence_expected: WoodlandTokenCollisionTests.RidgePositionsFollowTheSelectedFamily über inneren und vollständigen Loader; identische Positionskontrolle für die jeweiligen Familien.

## AC-008

requirement_id: REQ-002
claim_ids: [CLAIM-002]

Given jedes der sechs Originalfixtures im isolierten vorhandenen Save-Slot ohne verdeckenden Backup-Stand
When der echte ArenaRuntime.Awake-Lader die Szene aufbaut, der bestehende Pause-Adapter einen Checkpoint schreibt und die Szene tatsächlich entladen und neu aufgebaut wird
Then bleibt der originale Woodland-Token samt Familie erhalten, der vom Adapter geschriebene Checkpoint lädt vollständig bytegleich, der alte Adapter ist zerstört und genau ein neuer Adapter lebt; eine bestehende einmalige Combat-Migration wird nicht als verbotene Änderung des gesamten historischen Wrappers ausgegeben

evidence_expected: Die sechs OriginalLegacy/Main/PrWoodland-PlayMode-Fälle und tatsächliche Checkpoint-/Adapter-Readbacks. Coverage gilt der vorhandenen isolierten AshenEntry-Testszene, nicht automatisch dem Bootstrap einer authored .unity-Datei.

## AC-009

requirement_id: REQ-003
claim_ids: [CLAIM-002, CLAIM-003]

Given ein gültiger historischer Lauf einer der drei ursprünglichen Familien
When er geladen, nach echtem Tod erneut geladen und über die bestehende Restart-Aktion fortgesetzt oder über die echte Höhle verlassen und zurück betreten wird
Then bleiben Seed, Laufnummer, Layoutrevision, Population, Gegnerzustände, Bodenbeute, Truhen und Lauf-RNG nach den bestehenden Aktionen erhalten; Respawn ändert nur den dafür vorgesehenen Spielerzustand und erzeugt keinen neuen Wald

evidence_expected: WoodlandTokenCollisionTests.Lifecycle sowie HistoricalLegacy/Main/PrWoodlandDeathAndRestartPreserveBothAxes; Höhlen-Rückkehr im echten Core-Passagepfad und native Checkpoint-/Restart-Ausführung getrennt ausweisen.

## AC-010

requirement_id: REQ-003
claim_ids: [CLAIM-002, CLAIM-003]

Given ein vorhandener Lauf mit bekanntem Seed und bekannter Laufnummer
When der Spieler über den tatsächlichen Mühlenausgang geht, dort speichert/lädt und anschließend bei gesetztem NeedsNewRun wieder in den Wald eintritt
Then markiert der Ausgang nur den nächsten Lauf; erst der Wiedereintritt erhöht die Laufnummer genau einmal, nimmt den nächsten deterministischen Seed, erzeugt Layout 2/Population 24/Header 5 mit lebenden Gegnern und ohne alte Bodenbeute und löscht NeedsNewRun; ein weiterer Reload erhöht nichts erneut

evidence_expected: Core-Lifecycle aller drei historischen Familien und NewCombinedWoodlandRunUsesFiveAcrossReloadAndActualReentry, einschließlich Save vor und nach dem tatsächlichen Übergang.

## AC-011

requirement_id: REQ-004
claim_ids: [CLAIM-004]

Given die eingefrorenen Originalfixtures und ihre vor der aktuellen Korrektur erfassten Layoutsignaturen, Anfangs-Welthashes und Welthashes nach 40 Nord-Eingabeticks
When die aktuellen Core-Pfade dieselben Quellenparameter und Eingaben ausführen
Then stimmen Begehbarkeit, Sicht, Höhen, Gegneridentitäten/-spawns, Truhen und die erfassten Hashes mit jeder historischen Referenz überein; RNG-/Beutezustände werden beim Laden oder Fortsetzen nicht neu gewürfelt

evidence_expected: OriginalRoundTrip, WoodlandCollisionFixtureContract.Signature/WalkNorth40 und bestehende WoodlandDensityTests/WoodlandRidgeTrailTests; Referenzbytes bleiben unverändert und werden nicht durch die zu prüfende Implementierung ersetzt.

## AC-012

requirement_id: REQ-004
claim_ids: [CLAIM-004]

Given derselbe feste Seed für den historischen Layout-1-/24er-Lauf, den historischen Kammweg und einen tatsächlich neuen kombinierten Lauf
When die bestehende Erzeugung für Layout 2/Population 24 aufgerufen wird
Then behalten alle 24 Spawns die PR-Identität, Art, Position und maximale Gesundheit; Boden- und Truhenziehungen entsprechen dem historischen Kammweg, und die bestehenden WoodlandLayout-Konstruktoren ohne explizite Erweiterung behalten ihren 16er-Vertrag

evidence_expected: NewCombinedRunsUseUnambiguousVersions und vorhandene deterministische Generation-/Dichte-Regression; keine geänderten Sollwerte zur Überdeckung abweichender Zufallsfolgen.

## AC-013

requirement_id: REQ-005
claim_ids: [CLAIM-004]

Given beide gespeicherten 16er-Familien, LootCatalog-Versionen 1 und 2, gleicher und fremder Seed sowie jede zusätzliche ID 216 bis 223
When jeder der 64 gepaarten vollständigen Spielstände zunächst mit gültigem gewöhnlichem Inventarbeleg ohne Ausstattungsanspruch und dann mit ausschließlich gefälschtem Feldschulter-Besitzanspruch plus angepassten äußeren Prüfsummen geladen wird
Then bleibt der gewöhnliche Inventarstand mit einem Beleg, derselben Familie und ohne neue Schulter gültig; jeder gefälschte Besitzstand wird abgelehnt, auch bei einem fremden Seed, für den dieselbe ID in einer 24er-Population tatsächlich ein Ritter wäre

evidence_expected: WoodlandGenericPauldronTests.Run mit allen 64 Paaren; WoodlandGenericPauldronFixture als manipulierte Validierungseingabe kennzeichnen. Herkunftsprüfung muss die gespeicherte Population verwenden.

## AC-014

requirement_id: REQ-005
claim_ids: [CLAIM-004]

Given die acht nativen Kontrollpaare aus zwei 16er-Familien, zwei Katalogversionen und gleichem/fremdem Seed für ID 216, ohne gültigen Backup-Slot
When der echte Szenenreload zuerst den gültigen Inventarstand und anschließend den gefälschten Besitzstand über Awake lädt und die Pause-Speicheraktion ausgelöst wird
Then lädt die positive Kontrolle ohne Storage-Fault; die Fälschung setzt den vorhandenen Storage-Fault, vergibt keine Schulter, erhält die ungültigen Primärbytes und erzeugt oder überschreibt keinen der anderen drei gesicherten Slots

evidence_expected: LegacySixteenWoodlandRejectsForgedGenericPauldronAtActualReload und RidgeSixteenWoodlandRejectsForgedGenericPauldronAtActualReload mit echtem Adapterersatz, erwarteter Fehlermeldung und Slot-Readback. Kein vorgeschalteter negativer Core-TryLoad darf die native Ablehnung ersetzen.

## AC-015

requirement_id: REQ-005
claim_ids: [CLAIM-004]

Given ausstehende Feldschultern und Versorgungsbeutel sowie passende positive Kontrollen aus vorhandenen historischen Familien
When vollständige Saves mit außerhalb der Population liegender Quelle, lebender/falscher Gegnerart, fehlendem Drop, falschem Seed oder zukünftiger Beutel-Ticknummer, fehlender Ausrüstungshülle, unzulässiger Ordinalfolge oder doppeltem Pending-/Besitzanspruch validiert werden
Then bleiben die bestehenden Ablehnungen erhalten; gültige Pending-Drops, gewöhnliche Nicht-Ritter-Beute und gültiger ursprünglicher Krypta-Schulterbesitz bleiben jeweils akzeptiert, während garantierte zusätzliche 216–223-Inventarquellen in einem 16er-Stand abgelehnt bleiben

evidence_expected: LegacyReceiptBoundaries, PendingSupplyBoundaries, PendingEquipmentBoundaries und RejectMalformedTokens mit passenden positiven Kontrollen. Keine pauschale Sperre gültiger ungeflaggter Altbelege.

## AC-016

requirement_id: REQ-005
claim_ids: [CLAIM-004]

Given eine über den echten Pickup erworbene historische Feldschulter, einschließlich eines tatsächlich getöteten zusätzlichen Ritters eines gespeicherten Layout-1-/24er-Laufs
When der Spieler die Schulter ausrüstet, speichert/lädt, den echten Mühlenweg zum nächsten Layout-2-/24er-Lauf nimmt und erneut lädt
Then bleiben derselbe Beleg genau einmal, Besitz, Ausrüstungszustand und Kill-Ordinal gültig, obwohl Seed und gegebenenfalls Layoutrevision gewechselt haben

evidence_expected: AcquiredPauldronSurvivesNewRun, AppendedHistoricalPauldronSurvivesLayoutChange und HistoricalAppendedKnightPauldronSurvivesActualSeedAndLayoutChange; tatsächlicher neuer Kill als Testausführung getrennt vom historischen Pending-Original.

## AC-017

requirement_id: REQ-006
claim_ids: [CLAIM-005]

Given zwei gleiche gültige historische Zustände und dieselbe geordnete Eingabefolge, einer davon unmittelbar aus dem vollständigen Save wiederhergestellt
When beide Core-Simulationen 40 Schritte ausführen
Then gilt TickMs = 100, jeder Step erhöht den Tick genau um eins und nach jedem Schritt stimmen Tick, Welthash und SaveString überein; neue Uhrzeit-, Framedelta- oder ungesetzte Zufallsquellen beeinflussen den Core nicht

evidence_expected: OriginalRoundTrip-Replay über alle sechs Originalfixtures und gezieltes Diff-Review der unveränderten deterministischen Zeit-/RNG-Grenze; gerenderte Framerate ist kein Core-Taktnachweis.

## AC-018

requirement_id: REQ-007
claim_ids: [CLAIM-006]

Given der veröffentlichte Main-Vertrag auf cc9731e0f08acc6426f40e49f91536250ae4ca5e einschließlich Serach, Kampf, Begleiter und Save-Adapter
When die begrenzte Korrektur integriert und die einschlägige bestehende Regression auf dem konkreten Kandidaten ausgeführt wird
Then erfüllen diese Integrationen weiterhin ihre bestehenden Verhaltens-, Save- und Autoritätsverträge; Core bleibt Zustands-/Beuteautorität und Unity dessen Projektion, und die bestehende Combat-Migration wird erhalten

evidence_expected: Minimaler Produktdiff, vollständige CoreVerification, Build und einschlägige native Regression mit Revision-/Hashbindung; vorherige Main-Nachweise sind Baseline, kein Kandidaten-PASS. APK-/Geräte-/PrivateArt-Ergebnisse nur bei tatsächlicher entsprechender Ausführung ausweisen.

## AC-019

requirement_id: REQ-008
claim_ids: [CLAIM-007]

Given die veröffentlichte Basis und die 14 unverändert übernommenen Testdateien
When der Übergang zu Produktkorrekturen vorbereitet wird
Then liegen vorher die vollständige native Baseline des veröffentlichten Standes und ein neuer semantischer PlayMode-RED mit tatsächlichen Quellen-, Prozess- und Ergebnisbindungen vor; bis zu deren Nachweis bleibt der Produktdiff eingefroren

evidence_expected: Native Baseline-/RED-Rohbelege und Vorher-Quellmanifest des Runtime-Verantwortlichen. Die neuen Core-REDs, Compilerfehler, ausgefallene Infrastruktur oder vorhandene Testdateien ersetzen diese Voraussetzungen nicht.

## AC-020

requirement_id: REQ-008
claim_ids: [CLAIM-007]

Given die minimale Korrektur und die verbindlichen Prüffälle aus AC-001 bis AC-018
When Integration und unabhängige QC das konkrete Ergebnis prüfen
Then sind einschlägige vollständige Core-, Build-, PlayMode-, Szenenwechsel-, Speicher- und Herkunftsregressionen mit tatsächlichen Revisionen, Quellenhashes, Rohresultaten und Grenzen nachvollziehbar; Fehlschläge und Skips bleiben sichtbar, Sollwerte oder Assertions werden nicht zur Erzeugung eines Erfolgs abgeschwächt

evidence_expected: Echte ausführende Nachweise und reguläre neue SDLC-Collector-/Review-Aufzeichnungen der zuständigen Rollen; BA-Formatprüfungen und vorhandene Rohdiagnosen werden nicht als neue Collector-Evidence ausgegeben.

## AC-021

requirement_id: REQ-008
claim_ids: [CLAIM-007]

Given der ausgefallene lokale WOODCOMPAT-Lauf, der historische WOODLAND-Lauf mit offener Entscheidung sowie die tatsächlich importierten Original-Writer-Dateien
When Quellen und Nachweise für diesen neuen Lauf zusammengestellt werden
Then bleiben fehlende Originalbytes unbekannt, die sechs arrangierten Writer-Fixtures als Testdaten bezeichnet und alte Aufgaben-, Dispatch-, Gate- und menschliche Entscheidungszustände unübernommen; jede neue Ausführung behält ihren echten Ursprung

evidence_expected: Unveränderte historische Laufakten, Originalimport-Readback, neue Lifecycle-Aufzeichnungen und konkrete Quellenreferenzen; kein rekonstruierter Erfolg und keine erfundene Writer-Authentifizierung.

## AC-022

requirement_id: REQ-008
claim_ids: [CLAIM-007]

Given ein geprüftes konkretes Integrationsergebnis und ein gegebenenfalls autorisierter Merge
When die zuständigen Rollen Übergabe, Memory-Eintrag, PR/Review und Abschluss erfassen
Then erhält Memory.md vor dem Merge genau einen kurzen Eintrag mit Änderung, Erkenntnis und echter Evidence, PR/Review und exakter Merge-SHA bleiben an diese Nachweise gebunden und finale menschliche Abnahme wird ausschließlich aus der tatsächlich zum Ergebnis gegebenen Entscheidung erfasst

evidence_expected: Tatsächlicher Memory-Diff, revisionsgebundene PR-/Review-/Merge-Nachweise und gesonderte reale Owner-Entscheidung. BA- oder Intake-Fertigstellung ersetzt keine Produktabnahme; DOCX bleibt ohne gesonderte Freigabe unverändert.
