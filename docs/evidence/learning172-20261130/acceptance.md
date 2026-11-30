# Issue #172 — Lern-Evidence und Utility-Baseline

Stand: 30. November 2026. **Die unten genannten technischen Prüfungen sind bestanden. Die formale SDLC-Übergabe, Integration und QC bleiben blockiert; Merge und Issue-Schließung sind offen.** Dieser Beleg ersetzt keine fehlende Prozessabnahme.

## Quellen und Zuständigkeiten

[Issue #172](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/172) verlangt wiederholbare Daten aus tatsächlich zugelassenen NPC-Entscheidungen und Wirkungen. Native Tests und Zielbuild dieses Belegs liefen auf [`38cf68e49add14ec5b8c065249e88384117a2d6f`](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/commit/38cf68e49add14ec5b8c065249e88384117a2d6f), ausgehend von Main `1287015adb4fa568570d186b7391cfe26da0ed87`. Der native Git-Tree ist `dd15c35cc176faa3d060f140dfd4123e30e5cb1d`. Ein späterer Dokumentationscommit darf diese Revision nicht als seine eigene Testausführung ausgeben.

Die folgende Zuordnung beschreibt statische Quellflächen. Eine Pfadzuordnung allein beweist keine Runtime-Ausführung; dafür gelten die getrennten Belege weiter unten.

| Fläche | Geänderte Eigentümer / Dateien | Grenze |
| --- | --- | --- |
| Core-Produktion | `Assets/AshenCrypt/MemoryForge/Core/LearningEvidence.cs`, `Assets/Scripts/Core/NpcForgeLearningEvidence.cs` | Optionaler, begrenzter Recorder; liest die tatsächlich zugelassene Entscheidung samt unmittelbarer Beobachtung und persönlicher Gewichte. |
| Effekte / Runtime | `NpcForgeBehavior.cs`, `NpcForgeCompanion.cs`, `NpcForgePopulation.cs`, `NpcForgeCompanionCombat.cs`, `HunterEncounter.cs` unter `Assets/Scripts/Core/` | Beobachtung an vorhandenen Entscheidungs- und Wirkungsstellen; bestehende Spielregeln und Reihenfolge bleiben erhalten. |
| Persistenz | Transienter externer Recorder | Kein neuer Save-Owner und keine Speicherung des Recorders im Spielstand. Der vorhandene 100-ms-Tick und der persönliche 4×10-Lernpfad bleiben bestehen. |
| Offline-Export | `Tools/Director/KnowledgeGraph/{LearningReplay.cs,Program.cs,verify.py,LEARNING.md}` | Vorhandenen Inspector und CI-Verifier erweitert; keine zusätzliche Produktions-Authority. |
| Tests | `Tests/CoreVerification/LearningEvidenceTests.cs`, native `LearningEvidenceEditModeTests.cs` / `LearningEvidencePlayModeTests.cs`, `UrpBuildProjectionTests.cs` | Synthetische adverse Fixtures bleiben von realen Replay-Daten getrennt. |
| Editor-Buildprojektion | `Assets/Editor/UrpBuildProjectionGuard.cs`, `ArpgBuildTools.cs` | Nur drei kanonische BuildPlayer-Aufrufe umschlossen; externer Director, Signing-/BuildReport-Prüfungen und Workflows bleiben erhalten. |
| Evidence | Diese Abnahme, vorhandener Logbook-Nachtrag, ein Memory-Eintrag | Quellen, Messungen und offene Grenzen; keine Simulationsdaten oder neuen Gameplay-Regeln. |

## R1–R4: ausgeführte Nachweise

Der [Daten- und Befehlsvertrag](../../../Tools/Director/KnowledgeGraph/LEARNING.md) beschreibt Schema, Einheiten, Export, Replay-Verifikation und Grenzen vollständig. `ashen.learning-evidence.v1` exportiert stabile, längenpräfixierte Felder mit SHA256. Unbewiesene kanonische Event-IDs bleiben `unknown`.

| Kriterium | Nachweis |
| --- | --- |
| R1: Reproduzierbarkeit und Autorität | Zwei getrennte Prozesse liefern pro eingefrorener Gruppe identische Receipt-/Exportbytes. Ein weiterer echter Replay prüft den unabhängigen Digest-Pin. Aufnahme an/aus erhält dieselben geordneten Eingaben, autoritativen Hashes nach jedem Input, physische Metriken und exakten finalen Saves. |
| R2: belegte Wirkung / Settlement | Recorder prüft Originalentscheidung, Legalität, Frame-Identität und tatsächlichen Empfänger. Doppelte, fremde, unbelegte, refutierte und falsch zugeordnete Wirkungen werden abgewiesen. Die reale Bärenwirkung von Tick 142 trifft nach Save/Cold-Load bei Tick 150 genau einmal für 320 Spieler-LP. |
| R3: Herkunft / Split / Manipulation | Alle NPCs und benachbarten Episoden eines Szenario-/Seed-Verlaufs bleiben zusammen. Split-Überlappung scheitert. Falsche Pins und selbst konsistent neu gehashte manipulative Receipts scheitern am unabhängigen Core-Replay. Fehlende Herkunft sperrt den Export. |
| R4: reale Baselines | Tatsächlich ausgeführte Controller-Trajektorien liefern Szenarioerfolg, Schaden, Ressourcen, Aktionswechsel und Entscheidungszahlen. Separate echte Messläufe schreiben Timing-/Allokationsreceipts mit Einheiten, Umgebung, Revision, Binary- und Receipt-Hash. Native Prüfung und Zielbuild sind unten separat gebunden. |

Der Recorder ist ein passiver Beobachter. Die unveränderte zugelassene Utility-/Personal-Kognition entscheidet weiterhin. Die lesende Shadow-Auswertung liefert ausschließlich Entscheidungsvergleich und Übereinstimmung. Unausgeführte Alternativen erhalten `UNKNOWN_UNEXECUTED`, keine zugeschriebenen Schäden, Erfolge oder negativen Rewards. Ein bereits zugelassenes Netzwerk wird im Shadow-Typ ausdrücklich gekennzeichnet; die mitgelieferten Szenariocontroller besitzen keines.

Der reale verzögerte Treffer braucht den über Cold-Load erhaltenen externen Recorder mit seiner ursprünglichen Entscheidung. Ein neuer Recorder ohne diesen Ursprung sperrt den Export, während der bestehende Spielpfad unverändert weiterläuft. Damit wird kein fehlender Ursprung aus einem Save erfunden.

### Eingefrorene Läufe

Die folgenden Zahlen stammen aus dem erfolgreichen [Core-CI-Job](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46529869038/job/142240641319).

| Gruppe | Seed / Partition | Tatsächlicher Verlauf | Entscheidungen / Wirkungen |
| --- | --- | --- | ---: |
| `village-hunger` | 9902 / Train | 5.000 normale Ticks; natürliche Bedürfnisse und zugelassener Rationsverbrauch. | 15.000 / 289 |
| `hunter-follow-wait` | 9903 / Validation | Echte Quest-/Passagefreigabe, Bär mit regulären 6.500 LP, Rettung, Rekrutierung, Folgen/Warten und Cold-Load; 253 Ticks. | 286 / 152 |
| `village-hunger` | 9904 / Holdout | Eine bestehende Ilyan-Rationshilfe mit echtem Proviantabzug, Weggehen, natürliche Erholung/Hunger bis insgesamt 13.000 Ticks. | 39.000 / 184 |

Ein zuerst nur über den Seed getrennter Dorfverlauf enthielt identische Verhaltensdaten. Das vor jedem Training eingefrorene Protokoll v2 verwendet deshalb einen tatsächlich anderen bestehenden Eingabeverlauf. Der inhaltliche Vergleich entfernt Identität, Seed, Tick, Gewichte und sonstige Metadaten. Er fand **84 Holdout-Wirkungsvorkommen in neuen gelabelten Kontexten**, davon **48 innerhalb des Train-Tickbereichs**; 100 Wirkungsvorkommen blieben in bekannten Kontexten. Die längere Dauer allein erklärt damit die Neuheit nicht. Das ist eine begrenzte verfasste Rationshilfe-Variante und kein Nachweis statistischer Unabhängigkeit oder Policy-Generalisierung.

Ein weiterer echter Befund betraf einen Rattler-Schlag mit zwei Empfängern. Die gezielt platzierte adverse Fixture führt die vorhandene angekündigte Attacke aus: 280 Spieler-LP plus 280 Begleiter-LP. Die erste Recorderfassung verlor eine Wirkung. Die korrigierte Identität `(ursprüngliche Sequenz, Ziel)` erfasst beide und weist Wiederholung desselben Ziels ab; die bestehende persönliche Lernreihenfolge bleibt erhalten. Diese Fixture wird nicht als natürlicher Baseline-Verlauf ausgegeben. Begleiterkampf ist auf der ausgewählten natürlichen Rettungsroute mangels verbleibenden zugelassenen lebenden Gegners ausdrücklich nicht abgedeckt.

`dataset-freeze.json` bindet Quelle, Binary, Protokoll, Split, Metrikvertrag sowie tatsächliche Input-, Dataset- und Receipt-Digests. Die kleine Jäger-Receipt-Verifikation bestand zusätzlich unter einer 32-MiB-Managed-Heap-Grenze. Das ist kein RSS-Limit. Timing und Allokationen stammen aus einer kalten Einzelprozess-Sequenz ohne Warmup und sind keine Gerätebenchmarks.

## CI, Native und Android getrennt

[CI 46529869038](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46529869038) ist erfolgreich: Core, Neural-Hub-Protokoll, revisiongebundenes Image/offline MCP und Chromium. Der Core-Job bestand **25.442 Core-Assertions, 71 Preflights und 78 Director-Tests**, die echten Lern-Replays, hostile Receipt-Prüfungen und die unveränderte historische Guard-Forschung. Deren synthetischer Controllervergleich bleibt außerhalb der Runtime-Trainingsdaten.

Der tatsächliche Core-/ForgeResearch-Checkout in diesem PR-Lauf war **`fedb47474db80320a1febf57c4f1b61074e3c56f`**, die von GitHub erzeugte Mergerevision. Er wird nicht als Ausführung von `38cf68e4` umetikettiert. Die separate lizenzierte Unity-CI war übersprungen; die folgenden nativen Läufe sind eigenständige tatsächliche Unity-6000.6.8f1-Ausführungen auf dem vollständigen Quellstand `38cf68e49add14ec5b8c065249e88384117a2d6f`.

| Native Prüfung | Job | Tatsächliches Ergebnis |
| --- | --- | --- |
| EditMode | `20261130T224338Z-cf7f2e249b95` | 12/12 bestanden: neun URP-Guard- und drei Learning-Fälle; kein Skip, Exit 0, Director PASS. |
| PlayMode | `20261130T224445Z-a35c0ed4f10a` | 3/3 bestanden; kein Skip, Exit 0, Director PASS. |
| Kanonischer Android-Build | `20261130T224540Z-419185281d35` | Exit 0, APK erzeugt, Director PASS, kein offenes Projektionsjournal. |

Bei allen drei finalen nativen Läufen blieben **2.672 getrackte Dateien unverändert**. Die Build-Manifeste vor/nach der Ausführung haben beide SHA256 `d39078f1b32be204e4b2840b2ea305f2ac7220d4fb862481777a3156b696367b`.

| Originalbeleg | SHA256 |
| --- | --- |
| EditMode XML | `b69e41589aa91d83235d603b662b9a04cd99353b58b1412d64c71966a4b69678` |
| EditMode Receipt | `62fe2ed7b9245706673f2e159ce4f187789e1485877f4e1081675fbcaa669044` |
| PlayMode XML | `b3b8b1d27c10e5743951619bf6b4b32011bb3108905e37d2f7e288eb92cf6e99` |
| PlayMode Receipt | `b6bc3968766d94f58a68209f7c22db863d8f349ce169f56c64c7cb5443091231` |
| Android Receipt | `d3660b0de929e72c918952434280fc2cb84c7a7babaa5ba5e928b8c727a8dabd` |
| Android Unity-Log | `add4547375090271f60fe17f733124202fdc711418f165abedef8bbe9f53c7ce` |
| Projektionsmanifest | `28a99df7f9f6287cb97bd80352d62987d59ffa82c91249e5f5a12a5021fb826d` |
| Abschließender nativer Readback | `647155767355c8cf1b59733de8aee54610e22c0333dc9863012ed934bc893670` |

Die finale APK hat **67.943.311 Bytes**, SHA256 **`ef7f1e5cc12cbae905abe5f0f375f91e7e7e4ef5cb9bc77a28ebbceacc6d19bb`**. Sie enthält ARM64-IL2CPP/libunity; Signaturprüfung, `aapt` und 16-KiB-Zip-Ausrichtung bestanden mit Exit 0. Paket: `com.ouroboroscollective.areashencrypt`, minSDK 26, targetSDK 36. Es gab keinen physischen Gerätelauf, keine Installation, Veröffentlichung oder Bereitstellung.

### Kausale Buildkorrektur und erhaltene Fehlversuche

Der frühere Android-Job `20261130T204932Z-92220267faa5` erzeugte zwar eine APK, scheiterte aber korrekt an `TRACKED_WORKTREE_DIRTY`. Drei unverändert vom Ausgangs-Main übernommene URP-Assets wurden durch die installierten Paket-Callbacks beschrieben: Default-Volume-Komponenten, die Runtime-Settings-Projektion und berechnete Shader-Prefilter.

Der Editor-Guard prüft ausschließlich diese drei bekannten Projektionen gegen ihre Eigentümerregeln, hält ursprüngliche und erzeugte Bytes samt Hashes fest und stellt alle ursprünglichen Quellbytes wieder her. Default-Komponenten werden gegen tatsächlich durch Unity erzeugte Paket-Defaults geprüft. Fremde Eigenschaften, ungültige Referenzen/Enumwerte, beschädigte Sicherungen und Build-Ausnahmen bleiben Fehler. Wiederherstellung wird auch nach Fehlern versucht; unvollständige Journale bleiben offen. Synchroner Import, gezieltes Speichern und abschließende Quellen-/Archivhashes verhindern einen bloßen unmittelbaren Disk-Scheinbeleg.

Der echte Test-RED auf `979654e0f4f078028c4b87ae55c47208af6b7a07` lieferte fünf Verhaltensfehler wegen der fehlenden Transaktion, ohne Compilerfehler. Der nachfolgende Kandidat `bafc6ceefb9ed6666aa2337d5a9b7fa652774e78` scheiterte separat an einer ungültigen Meta-GUID; der unveränderte Preflight erkannte sie ebenfalls. Die Metadatenkorrektur auf `38cf68e4` ging dem finalen GREEN voraus. Frühere Native-/Buildfehler werden nicht nachträglich als bestanden bezeichnet.

Das finale reale Buildjournal enthält **19 tatsächliche Default-Komponenten-Orakel**, alle drei validierten und wiederhergestellten Projektionen sowie **26 unabhängig nachgeprüfte Originaldateien**; `archivesComplete=true`, `errors=[]`. Es wurden weder die drei Render-Assets dauerhaft angepasst noch der externe Worktree-Gate abgeschaltet.

## Offene Grenzen

Die Original-XMLs, Receipts, Logs und Buildbelege sind erhalten; diese öffentliche Zusammenfassung enthält ihre Identitäten und Prüfsummen, nicht die Roharchive. Die formale `LEARNING-001/MOB-001`-Übergabe sowie Integration und QC sind weiterhin **BLOCKED** und werden nicht aus den technischen Ergebnissen rekonstruiert. Ein kanonischer Dokumentabgleich und ein formaler Merge-/Close-Abschluss werden hier nicht behauptet. Es wurde kein neuer Controller trainiert oder zugelassen und kein produktiver Noedify-Import vorgenommen.
