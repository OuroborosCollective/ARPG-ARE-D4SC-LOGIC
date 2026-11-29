# BACKLOG-001 – Implementationsübersicht für PR #166

Stand dieser dokumentarischen Übergabe: `371169a9c03b0a0060fde2f86771e2750ebf3d5b`, 2026-11-29. Maßgeblich sind der [Manifeststand](../../manifest.yaml), die [18 Issue-Verträge](../ba/acceptance-criteria.md), der [Abhängigkeitsplan](../../../../../tasks/plan.md) und die [Abnahme mit getrennten Evidenzgrenzen](../../../../../docs/evidence/backlog-20261129/acceptance.md).

## Lieferumfang und Lifecycle-Grenze

PR #166 integriert einen begrenzten Abschlussumfang aus dem 18-Issue-Auftrag. Die zehn bestehenden `Closes`-Verweise bleiben #62, #66, #69, #70, #71, #72, #73, #77, #100 und #155. #48, #60, #64, #94, #99, #111, #127 und #132 bleiben offen; ihre Restabnahme steht in der verlinkten Acceptance-Matrix. Insbesondere ist weder das Grenzregion-Epic noch der gesamte `BACKLOG-001`-Run abgeschlossen.

Auf der dokumentierten Basis lautet der tatsächliche Manifeststatus `implementation`, die Phase `mobile_implementation` und `MOB-001` steht auf `ready`. Integrations-/QC-Gates und Product-Owner-Abnahme sind noch nicht abgeschlossen. Diese Datei beschreibt die Implementierung; sie ist kein vom SDLC-Runtimekommando erzeugter Ausführungsbeleg, kein Delivery-Report und keine Statusänderung. Lebenszyklusübergänge, Zuordnung echter Evidence und weitere Pflichtartefakte erfolgen ausschließlich über die bestehende Runtime und deren Gates.

## Integrierte Flächen

| Fläche | Umsetzung und bestehende Zuständigkeit |
| --- | --- |
| Core und Persistenz | Rückkehr und Gebietsübergänge, Originalkarten der 256-m-Außenbereiche, regionaler Sicherungsslot, Spieler-/Gegner-HP, besiegte Gegner und ausstehende Beute. Eine laufende Kampfaktion beginnt nach dem Laden im Ruhezustand. Der bestehende Core bleibt Spiel-/Save-Owner mit 100-ms-Takt. |
| NPC und Chronik | Direkte und berichtete Kenntnis, Herkunft, getrenntes Wissen, Korrektur und Kaltstart über vorhandene Memory-/Policy-Pfade. Der lesende Kausalitätsindex erweitert keine Spielautorität. |
| Autorenwerkzeuge und Darstellung | Vorhandene WorldForge-/Fadenwerk-Pfade, regionale Zustandsrezepte und PBR-Zuordnung aus echten Blender-Ergebnissen. Die Browser-Zustandsvorschau verwirft verzögerte Bildantworten einer überholten Auswahl. Der optionale Schmiede-Adapter erhält das Originalmesh und bestehende private Dekoration. |
| Tests und CI | Gezielte Verhaltensregression zur Bildantwort-Reihenfolge, Chromium-Ausführung auf dem PR-HEAD und gebautes Neural-Hub-Image mit Offline-MCP-Prüfungen, OCI-Revision, Image-Readback und Archivevidenz. npm-/Container-Builds laufen in GitHub Actions. |

## Ausgeführte Evidence

[GitHub-Lauf 46239615358, Versuch 1](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46239615358) weist vier erfolgreiche Jobs aus. Core und die vorhandene Neuro-Protokolllane führten GitHubs Testmerge `9b49af1d59048330fdd3455352bc36729c291ede` aus: 24.614 Core-Assertions, acht Python- und 40 Node-Tests bestanden. Die neue Browser- und Image-Lane checkten `371169a9c03b0a0060fde2f86771e2750ebf3d5b` direkt aus und prüften dessen Identität.

- [Browser-Artefakt 15301496376](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46239615358/artifacts/15301496376): reale Chromium-Verhaltensprüfung mit HTTP-Testantworten. Der Test ersetzt keinen aktuellen authentifizierten Unity-/Fadenwerk-Lauf.
- [Image-Artefakt 15300894222](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46239615358/artifacts/15300894222): tatsächlich gebautes Image, Offline-Tests und MCP-Canaries mit ausdrücklich gekennzeichneten Issue-Fixtures. Image-ID, Tarball-Digest, OCI-Revision und Quellbindung stehen im Artefakt; ein produktiver Image-Pin oder erfolgreicher Broker-Abgleich wird daraus nicht abgeleitet.
- Historischer nativer Save-Readback auf `ca7ef8c6593f5e9aba6dbca6ebb87e5951560a3c`: drei gezielte PlayMode-Fälle bestanden ohne Skips; XML-SHA-256 `82587fb1fd7bdd93a6c026a4fe5a9ce7f40cfd395cf0b1ace24562c5f00ed438`. Spätere Quelländerungen verlangen eine eigene Zuordnung und gegebenenfalls erneute Prüfung.
- Historische ARM64-Prüf-APK auf `87fd95c6b5e59fbcf2767e8fffa8cd8cf1880f12`: 440.695.411 Byte, SHA-256 `c6b95344a98210eeda71631aa3c0762569dacaaf1aa88fde9df9539d6d23b3b3`, APK-v2-Debugsignatur sowie ZIP-/ELF-Ausrichtung mit 16 KiB verifiziert. Für den jetzigen HEAD ist damit kein neuer Build nachgewiesen. Physische Tabletprüfung wird separat erfasst und ist gemäß `AGENTS.md` optional.

## Native und produktive Gegenproben

Auf `3ab747d0b6a04300d1440e51b6dd50c7e359d406` bestanden 15/15 native EditMode-Fälle und 3/3 PlayMode-Fälle ohne Skips. Die beiden neuen Schmiedefälle scheiterten zuvor auf altem Produktionscode mit denselben Testbytes. Ein separater Vergleich von 73 privaten Originaldateien fand keine Byteabweichung. Die [Acceptance](../../../../../docs/evidence/backlog-20261129/acceptance.md#native-gegenproben-und-originalbestand) enthält Testauswahl und XML-Digests.

Der bestehende interne Broker bestätigte Status, Quellen, schmale Beratung, eine Fachrunde aus zwei Abteilungen, Wiederholung und negative Revisions-/Argument-/Berechtigungsgrenzen. Snapshot und Issue-Digest blieben gleich; der kanonische Projektstatus änderte sich nicht. Beratung bleibt `ADVISORY_ONLY` ohne Spielausführung. Die [Acceptance](../../../../../docs/evidence/backlog-20261129/acceptance.md#produktiver-advisor-abgleich) trennt den produktiven Advisor-Stand von der Spielruntime und hält die verbleibende Transportabnahme von #94 offen.

Der private Abschlussreadback bindet die endgültige PR-Revision, CI, Word-Abgleich und tatsächliche Merge-Antwort. Weitere Prüfungen oder neu gebaute APKs gelten ausschließlich für ihre dort gelesene Revision. Private Assets und Betriebsdetails bleiben außerhalb dieses öffentlichen Dokuments. Der bestehende PR166-Absatz in `Memory.md` wird einmal aktualisiert; ein vollständiger SDLC- oder Epic-Abschluss wird daraus nicht abgeleitet.

## Begrenzte Fortsetzung und native Task-Aktivierung — 2026-11-29

Der Owner hat #64 abgebrochen und als `closed/not_planned` schließen lassen (GitHub-Schließzeit `2026-11-29T17:49:03Z`). Die historischen Angaben oben bleiben an ihren damaligen Stand gebunden. `FACT-064` und `CLAIM-064` sind nun in Revision 2 als `out_of_scope` dokumentiert. Daraus wird kein Geschwindigkeitsgewinn und keine erfüllte frühere Messanforderung abgeleitet.

Die bestehende SDLC-Runtime hat Assignment `ASN-7544457664219034962`, Revision 1, für zwei Fähigkeiten von `REQ-127` erzeugt: `combat_stats_projection` und `existing_primary_combo_projection`. Am `2026-11-29T17:53:26.303Z` bestätigte `activate-task` den legalen Übergang `ready -> running` für `MOB-001`, gebunden an die tatsächlich vorhandene Agentidentität `/root/combat_review`. Der unabhängige Manifest-Readback und `validate-run` bestätigten diesen Zustand bei Authority-Version 14. Der Modellplan enthält `requested: null`, `selected: null`; beobachtetes Modell und Reasoning bleiben mangels Hostattestation `null`.

Dieser Nachtrag belegt ausschließlich Vorbereitung und Aktivierung. Die beiden Implementierungen, ihre gezielten Gegenproben, nativen Unity-Ergebnisse und CI sind hier noch nicht als bestanden erfasst. Die vorhandenen SDLC-Kommandos für Core, .NET-Build, Python-Preflight und Director ersetzen keinen Unity-Darstellungsnachweis. `MOB-001` bleibt für den umfassenderen Backlog offen; Mobile-/Integrations-/QC-Gates, nachgelagerte Tasks und Owner-Gesamtabnahme bleiben ausstehend. Es wurde kein globaler Handoff, Abschluss oder `finalize` ausgeführt.
