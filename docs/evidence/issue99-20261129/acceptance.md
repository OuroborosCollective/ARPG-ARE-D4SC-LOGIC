# Issue #99 · Living Chronicle · Abnahme vor Merge

## Stand und Umfang

**Stand 29. November 2026: Die Abnahme vor Merge ist abgeschlossen. Auf `a50a8a02` bestanden 4/4 native EditMode- und 2/2 PlayMode-Fälle; der ergänzende Allokationslauf auf `a2af1317` bestand erneut mit 2/2 PlayMode-Fällen, jeweils ohne Fehler oder Skips. CI auf `a50a8a02` bestand mit 4/4 Jobs und 55/55 Schritten. Der aktuelle APK-Binärhash ist zurückgelesen.** Maßgeblich sind [Issue #99](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/99), die unten genannten Ausführungsrevisionen und [PR #167](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/167). Dieses Dokument hält die Abnahme vor Merge fest; finaler PR-/`main`-Readback, Mergeantwort und Issuezustand gehören in den [kanonischen Logbucheintrag][logbook].

Die Pilotstrecke bleibt die vorhandene Lagerentscheidung **Spende/Diebstahl → Mara/Dorn/Ilyan → belegtes Gespräch → Aschenchronik → Rückkehr nach Aschengrenze**. Keine neue Lore, kein neuer Hunter-/Mühlenverlauf und keine zusätzliche Memory-, Quest-, Event-, Karten-, Director- oder Save-Authority. Der ergänzende World-Visual-Ausbau aus #100 ist kein hier behaupteter neuer Implementationsnachweis. GitHub-Readback dieser Runde bestätigt **#2, #3, #4, #5, #6 und #69 geschlossen**; deren Verträge werden konsumiert.

Die Codeänderungen beschränken sich auf die Testflächen `Assets/Tests/EditMode/LivingChronicleHudTests.cs` (Layout/Touch) und `Assets/Tests/PlayMode/LivingChronicleRuntimeTests.cs` (Runtime/Persistenz/Projektion und Messung). Core, Produktionscode, kanonische Persistenz, Inhalt, Effekte und 100-ms-Takt bleiben bytegleich. Der eingelesene Produktionsvertrag trennt:

| Fläche | Kanonischer Owner und Grenze |
| --- | --- |
| Core / Produktion | `ArenaSimulation`, `SocialLedger.Forge`, `MemoryArchive`, zugelassene Controller: Aktionen, Ressourcen, Ereignisse, Herkunft und feste Ticks. |
| Persistenz | `CharacterProgression` / `SaveSections`, `MemoryPersistence`, `ArenaRuntime.SaveCharacter`: bestehender Writer/Reader und geprüfter PlayerPrefs-Readback. `chronicle.v1` enthält höchstens 64 gehörte Referenzen, keinen zweiten Eventlog. |
| Runtime-Projektion | `HungerJourneyPresentation`, `AshenFadenwerkText`, HUD: abgeleitete Texte, Navigation und Touch; kein Zurückschreiben von Weltkoordinaten oder Questentscheidungen. |
| Autoren-/Effektfläche | `AshenFadenwerkEditor.Compile` und veröffentlichte Inhaltsdaten: validierte terminale Textknoten; keine freien Rewards, Flags oder Aktionen. |
| Tests / Messung | Neue asymmetrische Tablet-Fälle und erweiterte native Ereigniskette. Kontaktpositionen sind deklarierte Fixtures; Hostvalidierung, Aktionen, Weitergabe und Speichern bleiben echte Methoden. |

## Revisions- und Artefaktgrenzen

| Beleg | Tatsächliche Revision und Aussage |
| --- | --- |
| Vorhandene native Vollabnahme | `9240732bc1807b94f1b9c656163d14a619ef17dd`, Unity 6000.6.8f1. [PR-166-Abnahme](../backlog-20261129/acceptance.md#vollständige-abnahme-auf-9240732b): 659 unterschiedliche Testidentitäten mit bestandenen XML-Blättern; Skips der Vollserien bleiben Skips und sind nur durch ihre getrennten tatsächlichen Kontextläufe ergänzt. Dies beweist die damaligen Tests, nicht die neuen Assertions. |
| Ausgangs-`main` | `3086721ef116e054cccb25943fbef33d23aa34dd`. Gegenüber `9240732b` ändern sich nur `Memory.md` und die PR-166-Abnahmedokumentation. An dessen älteren Replay-Receipt ist die ergänzende Wolfram-Prüfung gebunden. |
| Android-Buildquelle | `5451b6f8c8ff6aff1d430284eb9f8bbef856fcde`; der vollständige Git-Baum ist identisch zu `3086721e`. Build-Receipt und direkter Artefakt-Readback werden separat geführt; kein Umbenennen einer älteren APK in einen neuen Build. |
| Lokal geprüfte Testerweiterung | `34cda1c747e1f4a7bc6dc82f93e86391088c3dfe`. Nur die beiden oben genannten Testdateien unterscheiden sich von `main`. |
| Native Funktionsabnahme / CI | `a50a8a02c219469f727cf9f3d4e55bae63e04f0b`, Baum `1ff619bdbc00164a3ef4862e35d26bf292362bae`. Dieser Baum ist exakt gleich dem lokal geprüften `34cda1c`; unterschiedliche Commit-Metadaten sind keine Codeänderung. Die sechs neuen nativen Ausführungen und CI unten gehören zu diesem Stand. |
| Ergänzender Profilerlauf / abschließender Codepin | `a2af131735681533aafd25f8ac642568cce0064e`, Baum `1e3979be8637299f08b2a418398c1eaa0f61b159`, Parent `a50a8a02`. Nur der PlayMode-Messhelper ergänzt `GC.Alloc` mit positiver Allokationskontrolle; funktionale Assertions und EditMode-Quelle bleiben erhalten. Beide PlayMode-Fälle erneut bestanden; gemessene Allokationsereignisse unten. |

Der Git-Unterbaum `Assets/Scripts` lautet in den aufgeführten Codezuständen `f9194eb10d3805406d416e42c8d089becc01d74e`. Die Gleichheit gilt für getrackte Quellen; private native Eingaben und das APK benötigen ihre eigenen Manifeste/Receipts. [source-identity.json](source-identity.json) bindet die gelesenen Ausgangsrevisionen, den abschließenden Codepin und Dateidifferenzen mit SHA-256 `10708edf37578aa15e75ac659e6d22841790600dc90d0516c3061b3839ca5b67`. [native-evidence.json](native-evidence.json) enthält die unabhängig aus den Originaldateien gelesenen Testidentitäten, Messzeilen und XML-/Log-Digests; vollständige Originale bleiben auf dem nativen Prüfserver und in der lokalen Evidenzkopie. Der kanonische Logbucheintrag übernimmt die öffentlich verfügbaren Faktenprojektionen und Prüfsummen, keine privaten Rohprotokolle.

## Ausgeführte CI auf `a50a8a02`

[CI 46287563486, Versuch 1][ci] endete am 29. November 2026 um 17:08:10 UTC erfolgreich: **4 Jobs, 55 Schritte, keine fehlgeschlagenen oder übersprungenen Schritte**. Core und Protokoll verwendeten den GitHub-Testmerge `389aabe5364024757e7671c0bfa3b238c7f2fcb0`; sein über GitHub separat zurückgelesener Baum ist exakt `1ff619bdbc00164a3ef4862e35d26bf292362bae`, also derselbe wie `a50a8a02`. Chromium und Image-Build verwendeten den Quell-HEAD direkt.

| Job | Tatsächlich ausgeführter Umfang |
| --- | --- |
| Core `141423574420` | **24.614 Core-Assertions**, 39 Art-Forge-Fälle, 4 Fadenwerk-JSON-Assertions, 12 World-Forge-Szenarien, 45 Fadenwerk-Assertions, 71 Preflights, 78 Director-Tests, 5 Gateway-Tests, 109 Memory-Forge-Sample-Assertions sowie je 4 Capturevergleichs- und Geometrieprüfungen. Camp-Replay und unabhängiger CI-Replayprozess bestanden. |
| Neural-Protokoll `141423574364` | 8 Python-Bridge- und 40 Node-Tests; keine Node-Skips. Echte Subprozess-/MCP-Verträge, kein Unity-Produktivnachweis. |
| Chromium `141423574397` | 73/73 Regressionausführungen plus separater Condition-Preview-Fall. HTTP-Fixtures; kein Unity-Renderer. |
| Neural-Image `141423574462` | Revisionsgebundener Image-Build und 40/40 Node-Tests im begrenzten Offline-Container; keine Node-Skips. |

Die absichtlichen Forge-Forschungsgegenproben bleiben mit ihren tatsächlichen Fehlern erhalten: faulty 8/12, repaired heldout 21/24 und broader domain 1366/1681. Die vollständige Reparatur und einfache Utility bestanden jeweils 1681/1681, die Admission 1722/1722. Diese Forschungsreihen werden nicht pauschal als fehlerfreie Einzelfälle gezählt. Der separate lizenzabhängige [Unity-CI-Lauf 46287563492](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46287563492) blieb **skipped, null Schritte**; die native Evidence stammt aus den tatsächlichen Editorläufen unten.

Readback: `issue99-ci-a50a8a0.json`, SHA-256 `7917ed24725804fbb26c769f9a00edf718ed978c9ccb3547dd15f7b95565758a`; relevantes originales Core-Log `issue99-core-relevant-a50a8a0.log`, SHA-256 `e8b90b1e232f4c684776326f902850862c46eeaafcc2a7b5d3afd11abe85b135`. Dies sind Ergebnisse des genannten Teststandes, keine Behauptung eines späteren Dokumentations- oder Merge-Commits.

## Pilotkette und tatsächliche Eingaben

### Ausgeführter Managed-Core-Readback im neuen CI

`camp-replay.json` (Schema `ashen.core-camp-replay.v1`, SHA-256 `f6d0b6f65d54e1ff51985ef94028582889901976358e39c8f23e2fe115aa4073`) und `camp-readback.json` (SHA-256 `1a6759ea567599e77cb13564d8fb5a380f11f396ed974e3e20a5e9f0f7a53f3c`) stammen aus Testmerge `389aabe5364024757e7671c0bfa3b238c7f2fcb0`. Der separate CI-Prozess bestätigte `replayMatches = true`. Das anschließend heruntergeladene Originalartefakt `15321010634` wurde unabhängig gehasht: ZIP-SHA-256 `7ce11ade9d960d6641d24da1f74eee7c9f4bf688943213b3b1f2af48639c907d`, übereinstimmend mit GitHub; ausführende `KnowledgeGraph.dll` SHA-256 `4d9f6477f45ed6ec7f733b246faecaa31aea8ddab60c719bedf4d91ed12ff8c8`. Dieser lokale Artefakt-Readback ist kein zusätzlicher lokaler .NET-Replaylauf. Scope bleibt **MANAGED_CORE_REPLAY**.

| Pfeil | Identifizierbarer Beleg |
| --- | --- |
| Akzeptierte Handlung → vorhandenes Ereignis | Seed `9902`, zwei akzeptierte Spenden; letzte Spende `camp.donation`, Event `3`, Tick `44`, Actor `player`, Target `mara`. |
| Ereignis → finale Lagerentscheidung | Event `5`, `camp.decision.replaced`, Tick `44`, `CauseEventId = 3`. |
| Direkte Kenntnis → späterer Bericht | Mara besitzt Akquisition `2` seit Tick `44`. Dorn erwirbt Bericht `4` bei Tick `12100`, Quelle `mara`, `SourceSequence = 2`. |
| Bericht → akzeptiertes Gespräch → Chronik | Sprecher `dorn`, Event `3`, Schlüssel `chronicle.camp.donation`, Fadenwerk-ID `ashen.chronicle.camp.donation`; Graphkante zur gehörten Chronikreferenz `4`, Region `region.aschengrenze.v1`. |
| Speichern → unabhängiges Laden | `coldReloadSameBytes = true`, Save-SHA-256 `e1de46d3eaa5c71f2202212e0ffa97766df33819e289843da536a66d2e5f1a15`, End-WorldHash `91C041851D4D2805`; unabhängiger Readback bestätigt denselben Receipt-Digest. |

Der Receipt nennt Controller `ashen.guard`, Hash `eabad422b8127f050594eb2327901652b3fc79286827e7051fc609c10c5a189c`, Aktion `Rest`. **Sein `causalLinkToDonation` und `unityDisplay` bleiben ausdrücklich `UNVERIFIED`.** Ein beobachteter Controllerzustand allein beweist keine durch diese Spende verursachte Utility-Entscheidung und keine sichtbare Unity-Reaktion. Die sichere Policy-Grenze besitzt eigene Regressionen; die konkrete spätere Anzeige wird durch den folgenden nativen Fall geprüft.

Eine separate Wolfram-Kernelprüfung ist an den älteren `3086721e`-Receipt SHA-256 `241db7336cb68e0487f6dfc2e0d0352e822c4a057dc51d9c3d2d0904e4f8c0e2` gebunden: 10 Knoten, 9 Kanten, azyklisch, Pfad Handlung→Chronik vorhanden; Quellenfolge, Berichtszeit und Eltern-ID erfüllen die geprüften Ordnungen. 12.100 Ticks entsprechen bei 100 ms genau 1.210 Simulationssekunden. `wolfram-observation.json` SHA-256 `8fb8a4f6f85e338b88fa82fe459f48c01134e6e0ad319e1d0b64467ffcc1d1d1` dokumentiert eine mathematische Auswertung beobachteter Daten, keine erneute Runtime-Ausführung und keinen Wolfram-Lauf auf dem neuen Receipt.

### Neue native Kette auf `a50a8a02` — bestanden

[`LivingChronicleShowsRealNpcReportOnlyAfterPlayerConversationAndReload`][native] führt zwei echte Spenden aus, lässt den Core-Cooldown vergehen und prüft die finale Ursache. Mara und Ilyan werden für einen Kontakt platziert; erst `world.Step()` und der bestehende Kontakt-/Quellvertrag erzeugen Ilyans `Reported`-Kenntnis. Ein akzeptiertes Core-Gespräch erzeugt die Spielerreferenz. Der Test prüft anschließend:

- Cache-Abfrage ohne Änderung von Save, Welt-Hash oder Archiv; belegte Ereignis-/Akquisitionszahlen und Speicher-/Query-Messung.
- Den echten `SaveCharacter`-Adapter, PlayerPrefs-Readback und einen neu konstruierten `ArenaRuntime` nach Szenenentladung: gleiche Savebytes, Ereignisherkunft, WorldHash, Tick und Lootrevision.
- Die Chronikkennzeichnung „Nur berichtet von ilyan“, danach Schließen des Journals und ein späteres `QueueNpcAction(Greet)` über den Runtime-Tick. HUD-Objekt aktiv und tatsächlich gebundener Text geprüft; keine doppelte gehörte Referenz.
- Freigabe des bestehenden Weges durch `HearIlyan`, festen Core-Bewegungsinput, echte Hin-/Rückreiseadapter und erneuten Save-Readback. Die Lagerentscheidung bleibt sichtbar geschlossen; genau eine eigene Handlung und eine gehörte Referenz dieses Events bleiben erhalten.

Das ist ein **Unity-Szenen-/Runtime-Neuaufbau im selben Prozess**, kein behaupteter Betriebssystem- oder Android-Kaltstart. Der Test arrangiert Kontakte und beweist keine autonome Wegfindung. Die neue Kette benutzt Ilyan; der separate Managed-Receipt benutzt Dorn. Ihre IDs/Quellen dürfen nicht zu einem vermeintlich einzigen Lauf vermischt werden.

Die tatsächliche Ausgabe bestätigt `event=3`, `causeOf=5`, `sourceSequence=2`, `reportSequence=4`, `speaker=ilyan`, `origin=Reported`, `coldHash=3F32D8CAF613648B` und `returnedRegion=region.aschengrenze.v1`.

### Native Ergebnisse, Eingangsbindung und Kosten

Ausgeführt mit **Unity 6000.6.8f1, OpenGLCore, StandaloneLinux64**. Beide Prozesse endeten mit Exitcode 0. Die XML-Blätter wurden einzeln gelesen und ihre Hashes gegen `native-summary.json` geprüft.

| Lauf | Ergebnis und Identitäten | SHA-256 des XML / Logs |
| --- | --- | --- |
| `issue99-a50a8a0-editmode` | **4/4 bestanden**, 0 Fehler/Skips: `ChronicleTouchTargetsStayInsideLogicalModal` bei 1007×601 und 1920×1080 sowie `ChronicleTabletTargetsRespectAsymmetricSafeAreaAndRenderedTouchMapping` bei 1340×800 und 1920×1080 mit den unten angegebenen Insets. | XML `23ef9e37eb1857a8e56a990b883356bdc210f938e91840e0608a2a2a87b4574d`; Log `fd1a3740a43bc6fb0e296bbd1f456be0b92aecd55e6d24c76838f8742c1974f9` |
| `issue99-a50a8a0-playmode` | **2/2 bestanden**, 0 Fehler/Skips: `LivingChronicleShowsRealNpcReportOnlyAfterPlayerConversationAndReload` und `QuestMenuOpensChronicleAndKeepsTheSpurenEntrySeparate`. | XML `5bc0e847dcd655a19197885aeaef2141fe4f460129b406ad2557c5a2ba2d52c1`; Log `12445ed38e71d5a9cd69b5b7ff04d9c0ad4020cbf691a4bb7eb21788caba6225` |

`native-summary.json` SHA-256 `dd017298fff27c303547f5991f17b2529128dd01854e30cb09ab3d741824cf01` bindet diese Läufe, Befehle und Testdateien. `runtime-inputs.json` SHA-256 `fc7eeba352a5db12ce6d4fc45dc0addb0263aea089b3c10d9111497ba642dbbc` prüft **41 getrackte** Karten-, Layout-, Fadenwerk-, Engine- und Paket-Eingaben gegen den ausgeführten Commit. Das ist kein vollständiges Inventar privater Visual-Assets. Unity-generierte Änderungen an Paketlock und Projekteinstellungen wurden als Patch gebunden (`50e2c6bb28ef76aa44d5fa2801e3ae5ecc08db75e0eebf5eb0da5e72ca9962a5`) und zurückgesetzt; der abschließende getrackte Status war leer.

Der gemessene native Zustand umfasste **3 NPCs, 6 Ereignisse, 5 Akquisitionen und 9.992 UTF-8-Savebytes**. Der gemeldete Mono-Heap betrug **52.969.472 Bytes**; das ist der gesamte gemeldete Heap, kein isolierter Chronicle-Verbrauch. Je Pfad wurden nach Warmup 20 Batches mit je 50 realen Abfragen ausgeführt:

| Abfrage auf `a50a8a02` | Aufrufe | Median der Batchmittel pro Aufruf | P95 der Batchmittel pro Aufruf | Allokierte Bytes pro Aufruf |
| --- | ---: | ---: | ---: | --- |
| Cache | 1.000 | 0,142 µs | 0,246 µs | `unavailable` |
| Uncached `VisibleToPlayer` | 1.000 | 8,370 µs | 76,354 µs | `unavailable` |

Das sind Editor-Mono-Abfragekosten; keine Android-/IL2CPP-Latenzen, Framezeiten oder FPS. Die bestehende Hosttick-/Populationsevidence bleibt separat im [#6-Beleg][reg-evidence]. Der Mono-Bytezähler lieferte hier 0/0 und damit keine Messung; daraus wurde keine Null-Allokationsbehauptung abgeleitet.

### Ergänzender nativer Allokationslauf auf `a2af1317` — bestanden

Der Nachlauf endete am 29. November 2026 um **17:18:45 UTC mit 2/2 bestandenen PlayMode-Fällen, null Fehlern und Skips**. Er führte dieselben beiden oben benannten funktionalen Tests mit dem ergänzten Messhelper aus. XML-SHA-256 **`55c959785c14000c3039d3ccdb5fd1c9e5a68eac76eb55e65d3bca558c3dac41`**, Log-SHA-256 **`62fa57cae01d50d47eac84328089f8bed4b5abafc668d43218543a8b07944e68`**. Unity-Version und Renderer blieben `6000.6.8f1` / `OpenGLCore`.

Der Zustand enthielt erneut **3 NPCs, 6 Ereignisse, 5 Akquisitionen und 9.992 Savebytes**; der gemeldete gesamte Mono-Heap betrug **47.407.104 Bytes**. Die Kette bestätigte erneut Event 3, Entscheidung 5, Quellenfolge 2, Bericht 4, Sprecher Ilyan, `Reported`, Cold-Hash `3F32D8CAF613648B` und Rückkehr nach `region.aschengrenze.v1`.

| Abfrage auf `a2af1317` | Aufrufe | Median / P95 der Batchmittel pro Aufruf | Gemessene `GC.Alloc`-Ereignisse | Ereignisse pro Aufruf | `rawValue` / Einheit |
| --- | ---: | --- | ---: | ---: | --- |
| Cache | 1.000 | 0,304 / 0,634 µs | 2.000 | **2** | 95.090 / `TimeNanoseconds` |
| Uncached `VisibleToPlayer` | 1.000 | 9,330 / 10,174 µs | 64.000 | **64** | 2.474.701 / `TimeNanoseconds` |

Die echte positive Kontrollallokation wurde vor jedem Query-Fenster erfasst: jeweils **ein Ereignis**, Rohwerte 240 bzw. 210 `TimeNanoseconds`. Erst danach löschte `Reset` die Samples; ein neuer `Start`/`Stop`-Abschnitt erfasste genau 1.000 reale Abfragen synchron auf dem aktuellen Thread, ohne Assertions, Logs oder Frame-Yields im Fenster. Die Latenzbatches liefen separat ohne diesen Recorder. Die ungecachte Abfrage musste zusätzlich mehr als null Allokationsereignisse liefern.

Damit ist die Allokationsaktivität tatsächlich gemessen, einschließlich **zwei Ereignissen pro Cache-Abfrage**. Die Einheit des Recorders ist hier `TimeNanoseconds`, daher bleiben **allokierte Bytes pro Aufruf `unavailable`**. Ereignisanzahl und Zeitrohwert werden nicht in Speicherbytes umgedeutet; der Testhelper gibt Bytes nur bei `UnitType == Bytes` aus. Diese Einheitenbegrenzung bleibt Teil des Messergebnisses und ist kein offener Ausführungsschritt.

## Android-Artefakt: direkter Readback

Am 29. November 2026 um 17:06:43 UTC wurde die vorhandene ARM64-APK aus Quelle `5451b6f8c8ff6aff1d430284eb9f8bbef856fcde` erneut direkt gehasht: **455.301.461 Bytes**, SHA-256 **`13e19669cf3f6442166f78773300bd837e6cb710505c3ad56d393af040166581`**. Ihr vollständiger Quellbaum ist identisch mit Ausgangs-`main` `3086721e`; die späteren Chronicle-Änderungen betreffen ausschließlich Tests.

Build-, Signatur-, Zipalign-, Android-Manifest- und Quellreceipt-Logs wurden erneut gegen den ursprünglichen Receipt SHA-256 `7d949c427ef66446a71f8b4bf01b9a53860e51431505db4e7dd2ae4cdfe7d5e6` gehasht. Die an genau diese APK gebundenen vorhandenen Toolergebnisse bestätigen **v2-Signatur, 16-KiB-Zipalign und 16-KiB-ARM64-ELF-Ausrichtung**; 8 native Bibliotheken und 30 ARM64-LOAD-Segmente. Zertifikat-SHA-256 `7b6c7bffa6cc5ff397b317fe10169ab9ba56a2440e90fa19d13308f490377f4a`.

`apk-current-readback.json` SHA-256 `e80a2a5ce294e4a15e7e7c55bb558eec198d03168079c3f1f9b79f9d54e3bb1d` unterscheidet ausdrücklich: **aktuelle Bytes und vorhandene Logs erneut gehasht; kein neuer Build und keine erneut ausgeführten Signatur-/Alignment-Tools**. Ein physischer Tablet-Lauf wurde nicht durchgeführt und ist gemäß AGENTS.md für den Issueabschluss optional.

## Vollständige Zuordnung der Abnahmekriterien

Die Tabelle ordnet Anforderungen den bestehenden kanonischen Grenzen und konkreten Tests zu. Die unveränderten Core-Prüfungen sind im neuen CI ausgeführt; die neuen nativen Assertions sind durch vier EditMode- und zwei PlayMode-Testidentitäten belegt. Die beiden PlayMode-Fälle wurden auf dem abschließenden Codepin `a2af1317` erneut ausgeführt. Angrenzende native Fälle gehören zur ausdrücklich getrennten Vollabnahme auf `9240732b`.

| Anforderung aus #99 | Kanonische Quelle und konkrete Prüfung |
| --- | --- |
| Abgelehnte Aktion ohne Wirkung | `ArpgSimulation.DonateCampRation/TakeCampRation`, vorhandene Gates; [LivingChronicleTests][core] `RejectedAndAcceptedCampActions`, [CausalCampSliceTests][camp] `IntroInputGate`, [CausalRegressionTests][regression] `TransactionsHappenOnce`: Save-/Hash-/Event-/Ressourcenvergleich vor und nach Ablehnung. |
| Akzeptierte Transaktion genau einmal; Teilspende/finale Spende | Bestehender SocialLedger-Transfer und `RecordCampDecision`; [Camp][camp] `RefillFinalOnly`, `GateAfterDecision`; [Regression][regression] `CausalParentValid`, `TransactionsHappenOnce`. Nur die letzte Spende wird Ursache der vorhandenen Entscheidung. |
| Diebstahl, echtes Opfer und sichtbarer Dorn | `ArpgSimulation.TakeCampRation`, `NpcForgeBehavior.RememberNpcAction`; [Camp][camp] `RobExistingWitness`, [NpcForgeIntegrationTests][integration] sichtbare/gebäudeverdeckte Fälle, [CampDecisionRuntimeTests][camp-native] `StealingFromMaraIsTheDecisionAndRemovesTheRationPanel`. Keine Bezeugung aus Abwesenheit. |
| Ursache vorhanden, gleiches Archiv, richtige Zeit/Semantik, keine Zyklen | [NpcMemory.cs][archive] `ValidateCause` und `MemoryPersistence.TryLoad`; [CausalArchiveTests][causes] und [Regression][regression] `CorruptCauseWithValidChecksumsIsRejected`: fremde/fehlende/zu frühe Teilspenden-/Selbst-/Vorwärtsverweise werden trotz neu berechneter gültiger Checksummen abgewiesen. |
| Bericht nur bei echter Begegnung; Region, Abstand, Sicht, Bewusstsein | [VillageEconomyCommunity][contacts] `StepVillageContacts`, `InVillageContact`, `CanConverse`, `TellCampNews`; [Core][core] `RealMeetingAndPlayerKnowledge`, `NoRumorWithoutSafeMeetingOrDirectWitness`; [RoadReportTests][road] `CheckEncounterBounds` prüft sichtbar, Distanz, Wand, andere Region, bewusstlos und vor Begegnung. Die Road-Fälle bleiben Belege ihres bestehenden Road-Adapters. |
| Fehlende Quelle, Wiederholung und Hörensagen nicht waschen/weiterreichen | [Archiv][archive] `Report/AcceptReport`; [Regression][regression] `ReportedKnowledgeNeedsARealMeeting`, [Core][core] `NoOmniscientOrLaunderedRumors`; [Road][road] `CheckNoRelay`, `CheckUnwitnessedDeath`, `CheckRefutedClaimAtMeeting`. Herkunft und Quellenfolge bleiben erhalten, `Reported` wird nicht zum Augenzeugenfakt. |
| Zulässige Policy, keine Gewalt/Ökonomie aus bloßem Gerücht | `NpcForgeBehavior.StepForgeNpc`, `NpcAgent.HasDirectHostileKnowledge`, bestehende Controller-Admission; [CausalPolicyTests][policy] `KnownVersusReported`, `IndirectThreat`, `DangerAndNeeds`, `ScoreDoesNotMintResources`, `ExactControllerRestore`. Isolierte Wissensfixtures sind keine Behauptung einer automatisch abgelaufenen Camp-Begegnung. |
| Bestehender Intro-/Camp-/Ilyan-/Belohnungsloop unverändert | [Camp][camp] `IntroInputGate`, `RefillFinalOnly`, `RobExistingWitness`, `GateAfterDecision`, `LegacyNoRetroactiveParent`; native Ankunfts-, Diebstahl- und Ilyan-Fälle in [CampDecisionRuntimeTests][camp-native]. Produktionsbytevergleich dieser Runde. |
| Keine allwissende Chronik; eigene Tat als Fakt, fremde Aussage mit Sprecher | [ChronicleKnowledge][chronicle] `HearAtRealGreeting`, `VisibleToPlayer`; [Core][core] `NoOmniscientOrLaunderedRumors`, `RealMeetingAndPlayerKnowledge`; [HungerJourneyPresentation][presentation] `ChronicleStatement`; [Native][native] bestätigt Herkunft und sichtbare Aussage. Nicht unterstützte fremde/verdächtige/widerlegte Archivbehauptungen werden nicht als Spielerfakt angezeigt. |
| Stabile Reihenfolge, begrenzter Recall und kein Archivaufbau pro Frame | [ChronicleKnowledge][chronicle] ordnet nach Tick/Event-ID und anschließend Herkunft/Quellenfolge. [HungerJourneyPresentation][presentation] `CachedPlayerChronicle` erneuert nur bei anderem Owner, Event-/Akquisitionsstand oder Referenztoken; vier Zeilen je Seite. Der neue [native Fall][native] prüft dieselbe Cache-Instanz sowie unveränderten Save/Hash/Archiv. `NpcMind.Relevant` begrenzt gewöhnlichen Recall, ohne Archivhistorie zu löschen. |
| Bestehender Save-Owner, begrenzte Referenzen, Legacy und fail-closed | [ChronicleKnowledge][chronicle] `Decode/Restore`, `SaveSections` ruft `RestoreChronicleSection`; [Core][core] `RejectCorruptedChronicleReferences`; [Regression][regression] `CurrentAndHistoricalFormatsStayValid` mit 28 echten AC-/NMF-Ständen; [Ursachenprüfungen][causes] erhalten Controller-/Migrationsherkunft ohne erfundene Eltern. AC6/AC13 bleiben reserviert. |
| 10.000 Ticks, zwei echte Instanzen, mindestens zwei Reloads | [Core][core] `TenThousandTickIndependentReplayWithTwoColdLoads` (Reloads nach 3000/7000 Ticks); [Regression][regression] `TenThousandTickCausalReplay` (3333/6666), Hash jedes Ticks und Archiv/Save periodisch verglichen. Kein Uhrzeit- oder Testdouble-Ersatz für `Step`. |
| Vorhandene Regressionen weiterhin wirksam | `Tests/CoreVerification/Program.cs` ruft u. a. NpcForge-, Integration-, ForgePolicy-, CampDecision-, SupplyTheft-, ArrivalScene-, Companion-, Dungeon-, Loot- und Reisefälle weiter auf; keine Assertion entfernt oder Lane abgeschaltet. [Baseline][baseline] und neues CI getrennt ausweisen. |
| Fadenwerk-Version/Textkeys/Checksumme; ungültiger Inhalt abgewiesen | `AuthoredHungerBinding.ChronicleFadenwerkBinding`, `AshenFadenwerkEditor.Compile`, `AshenFadenwerkText.ChronicleValid/ChronicleTextFor`; [FadenwerkBindingTests][faden-tests] `LivingChronicleKeysArePublishedFromValidFadenwerkDialogues`, `TamperedChronicleFadenwerkTextFailsClosed`, `UnsupportedGameplayEditsDoNotChangePublishedAsset`. Nur terminale, wirkungsfreie Chronicle-Knoten werden kompiliert. |
| Unity zeigt Core-Zustand; Projektion erzeugt keine Autorität | [Native][native] `QuestMenuOpensChronicleAndKeepsTheSpurenEntrySeparate` und erweiterter Report-/Reloadfall; Navigation/Cache gegen kanonische Savebytes und Hash geprüft. [Baseline][baseline] umfasst angrenzende native Runtime-Projektionen. |
| Dorf → freigeschaltetes Gebiet → Dorf, sichtbare Entscheidung ohne Duplikat | [Core][core] `RealMeetingAndPlayerKnowledge`, neuer [Native-Reportfall][native]; `MoveStory` verwendet festen Core-Bewegungsinput, `TravelStory` den bestehenden Reise-/Saveadapter. #69 ist separat geschlossen. |
| Journal, Tablet-Touch und Safe Area | [LivingChronicleHudTests][hud] `ChronicleTouchTargetsStayInsideLogicalModal` sowie neuer `ChronicleTabletTargetsRespectAsymmetricSafeAreaAndRenderedTouchMapping`: 1340×800 mit Insets 37/21/23/39 und 1920×1080 mit 29/31/63/17; GUI-Matrix gegen echte Touch-Transformation, Randpunkte, fremde Insets und Nichtüberlappung. Mindestgröße 44 physische Pixel gilt für diese zwei Tablet-Fälle, nicht pauschal für jede Auflösung. Native Questmenünavigation bei denselben Ansichtsgrößen. |
| Unterstützte Population, Tick-/Query-/Allokations-/Speicherkosten | `NpcForgePerformanceTests.RecordActualUnityManagedDecisionMemoryAndHostTickCosts` prüft drei tatsächliche Dorf-NPCs; [historischer #6-Beleg][reg-evidence] trennt reale Hostticks und künstliche Evaluator-Populationen. Die neue [Native-Messung][native] liefert die oben gebundenen NPC-/Event-/Akquisitionszahlen, Savebytes, Mono-Heap und 20×50 Cache-/Uncached-Abfragen. Auf `a2af1317` zusätzlich 2 bzw. 64 gemessene Allokationsereignisse pro Abfrage; Byte-Mengen bleiben wegen der Recorder-Einheit unverfügbar. Zeitmessung liegt außerhalb des Core. |
| Android ARM64, Signatur, SHA-256 separat | Buildquelle `5451b6f8`, direkter aktueller Artefakt-Readback und vorhandene bytegebundene Signatur-/Alignment-Belege oben. Keine Unity-Editor-Messung wird als IL2CPP-/Android-Latenz oder mobile FPS ausgegeben. Physischer Tablet-Test optional und nicht ausgeführt. |

## Quellbytes der zentralen Grenzen

Diese SHA-256-Werte wurden aus den tatsächlich gelesenen Dateien berechnet; sie sind Quellenidentität, kein Laufresultat. Die PlayMode-Datei hat für den ergänzenden Messlauf einen eigenen Pin.

| Datei | SHA-256 |
| --- | --- |
| `Assets/Scripts/Core/ChronicleKnowledge.cs` | `5305b5cf63865b26e2b9228539ca8f5468058faf313279ba6781e90beee69514` |
| `Assets/Scripts/Runtime/HungerJourneyPresentation.cs` | `d370dd7afebd529c7c0c45b602d2412dfda47b3cf0cb7507bf63e99a23e84670` |
| `Assets/Scripts/Runtime/AshenFadenwerkText.cs` | `9f84286998da2e64880cf5c7a4f162d58e8b598b702e4a4f9c7875ab7babeeb0` |
| `Assets/Resources/AshenFadenwerkText.asset` | `57049a222d72d4edbe0324bd76ee13cabe6b02033f6cbe35f03ee20e2b3e90c0` |
| `Assets/Tests/PlayMode/LivingChronicleRuntimeTests.cs` auf `a50a8a02` | `63670b77400345176f43135fc398f22275708ae7a7b24d681073f60cb1f5bf6c` |
| `Assets/Tests/PlayMode/LivingChronicleRuntimeTests.cs` auf `a2af1317` | `eceff21ddd8bd69164e39b2d6e007dd7596c75f173e07751fde428b4de593635` |
| `Assets/Tests/EditMode/LivingChronicleHudTests.cs` | `1474755d9c2a631476406a7187f800a4992dd461c9269bd584fe350e4b0e7da4` |

Der veröffentlichte Chronicle-Inhalt hat Vertrag `AshenCrypt.Fadenwerk.LivingChronicle.v1` und separaten Inhalts-Hash `d099ce6305697ea7dc9d0dfcda1ddc115f35ce56196a6fc25c3c545463166fe6`. Dieser semantische Inhalts-Hash ist vom Dateihash zu unterscheiden.

## Abnahmestand vor Merge

| Gate | Gegenwärtiger belegbarer Status |
| --- | --- |
| Neue Unity-EditMode-/PlayMode-Assertions auf `a50a8a02` | **BESTANDEN:** 4/4 + 2/2, null Fehler/Skips; XML, Logs, Testdateien und getrackte Eingaben oben gebunden. |
| Native Querykosten, Heap und Save auf `a50a8a02` | **GEMESSEN:** konkrete Werte oben; Allokations-Bytezähler ausdrücklich `unavailable`. |
| Ergänzende Allokationsmessung und funktionaler Nachlauf auf `a2af1317` | **BESTANDEN UND GEMESSEN:** 2/2 PlayMode-Fälle, null Fehler/Skips; positive Kontrollen erfolgreich, 2 bzw. 64 `GC.Alloc`-Ereignisse pro Abfrage. Byte-Mengen unverfügbar; keine Null-Allokationsbehauptung. |
| ARM64-APK `5451b6f8` | **ZURÜCKGELESEN:** aktuelle Binärbytes und die vorhandenen Build-/Signatur-/Ausrichtungsbelege unabhängig gehasht; kein neuer Build oder Gerätelauf. |
| CI auf `a50a8a02` / gleichem Testmerge-Baum | **BESTANDEN:** 4/4 Jobs, 55/55 Schritte, 24.614 Core-Assertions und unabhängiger CI-Replay; lizenzabhängiger Unity-Skip separat erhalten. |

Es wird **kein neuer Live-Director-/Neuro-Produktivnachweis** aus Skills, Quellrouting, Managed Replay oder GitHub-CI abgeleitet. Geräteausführung, Store-Veröffentlichung und autonome Wegfindung liegen außerhalb des hier belegten Umfangs. Die endgültigen Integrationsreadbacks werden im [kanonischen Logbucheintrag][logbook] geführt; dieses Dokument behauptet keinen Merge und keinen geschlossenen Issuezustand.

[ci]: https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46287563486
[logbook]: https://github.com/OuroborosCollective/Evidenz-Logbuch/blob/main/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/entries/20261129-issue99-chronicle-abschluss.md
[baseline]: ../backlog-20261129/acceptance.md
[reg-evidence]: ../issue-6-causal-regression-20261122/acceptance.md
[core]: ../../../Tests/CoreVerification/LivingChronicleTests.cs
[camp]: ../../../Tests/CoreVerification/CausalCampSliceTests.cs
[regression]: ../../../Tests/CoreVerification/CausalRegressionTests.cs
[integration]: ../../../Tests/CoreVerification/NpcForgeIntegrationTests.cs
[causes]: ../../../Tests/CoreVerification/CausalArchiveTests.cs
[policy]: ../../../Tests/CoreVerification/CausalPolicyTests.cs
[road]: ../../../Tests/CoreVerification/RoadReportTests.cs
[archive]: ../../../Assets/AshenCrypt/MemoryForge/Core/NpcMemory.cs
[contacts]: ../../../Assets/Scripts/Core/VillageEconomyCommunity.cs
[chronicle]: ../../../Assets/Scripts/Core/ChronicleKnowledge.cs
[presentation]: ../../../Assets/Scripts/Runtime/HungerJourneyPresentation.cs
[native]: ../../../Assets/Tests/PlayMode/LivingChronicleRuntimeTests.cs
[camp-native]: ../../../Assets/Tests/PlayMode/CampDecisionRuntimeTests.cs
[hud]: ../../../Assets/Tests/EditMode/LivingChronicleHudTests.cs
[faden-tests]: ../../../Assets/Tests/EditMode/FadenwerkBindingTests.cs
