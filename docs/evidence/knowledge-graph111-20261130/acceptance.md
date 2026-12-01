# Issue #111: beleggebundene Knowledge-/Causality-Abfragen

## Änderung und Abnahmegrenze

Der vorhandene Director-Inspector kann den echten Lager-Replay jetzt als `ashen.observed-knowledge-graph.v1` exportieren und mit `why`, `dependents` und `unverified` abfragen. Jede Abfrage prüft den unabhängig gepinnten Receipt und führt den Managed Core erneut aus. Die Rekonstruktion muss bytegleich sein. Der bisherige `ashen.knowledge-graph.v1`-Archivindex bleibt `SOURCE_ONLY`; seine Serialisierung und seine Zuständigkeit ändern sich nicht.

Die Änderung betrifft den externen Inspector, seine Regressionen und Dokumentation. Keine Datei unter `Assets/` wird geändert. Simulation, 100-ms-Takt, Controller, Saveformate, Migrationen, Quests, Fadenwerk, WorldForge und Unity bleiben bei ihren bestehenden Eigentümern. Die optionale Unity-Diagnoseansicht wird nicht integriert. Die [Owner-Matrix und vollständigen Formate](../../CAUSAL_KNOWLEDGE_GRAPH.md#verified-camp-queries-and-proof-contract) beschreiben die Grenzen.

Ausgangs-main ist `27a506c0f0fe7eefc45f375d342cbed407e4305f`. Die unten genannten lokalen Messungen stammen vom **uncommitteten Änderungskandidaten auf dieser Basis**, SDK 8.0.428, und sind kein sauberer Build dieses Main-Commits. Die endgültige PR-Revision, der tatsächliche CI-Checkout einschließlich eines gegebenenfalls synthetischen Mergecommits, Run/Versuch und Artefaktprüfsummen werden im PR und im [privaten Projektindex](https://github.com/OuroborosCollective/evidenz-logbuch/blob/main/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/INDEX.md) unabhängig zurückgelesen. Ein im eigenen Commit enthaltenes Dokument ersetzt diesen externen Readback nicht.

## Tatsächlich beobachteter Pfad

Seed 9902 läuft durch reale Core-Bewegung und Begegnungen bis Tick 12.100. Die zweite akzeptierte Spende wird als Event 3 bei Tick 44 archiviert. Das Lagerentscheidungs-Event 5 hat Parent 3. Mara kennt die Spende über ihre direkte Acquisition 2; Dorn erhält daraus den Bericht als Acquisition 4 bei Tick 12.100. Die akzeptierte Begrüßung liefert den bestehenden Dialogschlüssel `ashen.chronicle.camp.donation` und den gehörten Chronikverweis. Save und Chronikverweis überstehen den echten Cold Load.

Der Export enthält 14 Knoten und 14 Kanten. Zwölf Kanten sind innerhalb `MANAGED_CORE_REPLAY` verifiziert. Zwei bleiben ausdrücklich `UNVERIFIED`:

- **Bericht → Controllerentscheidung:** Dorns letzte aufgezeichnete Auswertung stammt von Tick 12.099, also vor dem Bericht. Seine echte Policy, Beobachtungen, Legalitätsmaske, Prioritäten, Entscheidung und Kontinuität werden belegt; ein Einfluss dieses späteren Berichts wird nicht erfunden.
- **Dialog → Unity-Anzeige:** Der bestehende Projektions-Owner ist mit seiner Quelle verlinkt. Dieser .NET-Lauf hat keine Unity-Anzeige ausgeführt.

`why` und `dependents` durchlaufen ausschließlich verifizierte Kanten. Der NPC-Knoten ist eine Senke; seine gemeinsame Identität kann die unbewiesene Controllergrenze nicht überbrücken. Der Regionsverweis bezeichnet den tatsächlichen Ort des Chronikstands und behauptet keinen durch die Spende verursachten Regionswechsel.

## RED, GREEN und Regressionen

| Vertrag | Tatsächlicher Nachweis |
|---|---|
| Neue Query zunächst fehlend | `issue111-inspector-red.log`: unveränderte Produktion baut erfolgreich; der neue Test scheitert am fehlenden `inspect-camp`-Vertrag. |
| Implementierter Inspector | `issue111-inspector-build2.log`: 0 Fehler, 0 Warnungen. `issue111-inspector-green2.log`: Exit 0. |
| Reproduzierbarkeit | Wiederholte vollständige Replay-/Graphabfragen sind bytegleich. Python berechnet den kanonischen Graphdigest unabhängig. Der separate Review reproduziert alle 28 Proof-Checksummen und identische Exporte unter drei Locale-Einstellungen. |
| Aussagekräftige Fälschungsabwehr | Vor den Negativfällen muss die unveränderte Python-Neuserialisierung dem Producer bytegleich entsprechen. 13 inhaltliche Änderungen mit jeweils korrekt neu berechnetem Pin scheitern dann an der Replay-Abweichung: fremde SHA/Binäridentität, Zukunft/Orphan/Selbstparent, fehlende Aktion/Witness/Bericht, Controlleraktion/Legalitätsmaske, Dialogtausch und ungültige Kanten. Falscher Pin und übergroßer Receipt scheitern ebenfalls. |
| Keine Wirkung durch Lesen | Bestehender 10.000-Tick-Zwillingslauf mit zwei echten Core-Instanzen: Nur eine Instanz baut und befragt alle 500 Ticks den Graphen. Savebytes, Welthash, 100-ms-Takt und die bestehenden Controller-/Achsen-/Cold-Load-Vergleiche bleiben identisch. |
| Geordnete Identität und Quoten | Ordinale Reihenfolge einschließlich `knowledge:10` vor `knowledge:2`; gleiche Bytes und Pfade bei anderer NPC-Anlagefolge. 20.000 Events/40.000 Acquisitions sind zulässig, jeweils eines darüber wird ohne Archivänderung abgewiesen. Diese Volumenfixtures sind Testdaten, keine Produktionsbeobachtung. |
| Core-Regression | 25.384 deterministische Assertions bestanden; vor der Ergänzung 25.337. Bestehende Save-/Migrations-, Eventparent-, Refutation-, Controller- und Replayprüfungen bleiben aktiv. |
| Bestehende Preflight-Lanes | Lokale Basis: 71 Preflights und 78 Director-Tests bestanden. Der neue formale SDLC-Lauf und CI liefern ihre eigenen frischen Records; Basisläufe werden nicht rückwirkend als deren Ausführung ausgegeben. |
| Statischer Graph | Unveränderter Assembly-Indexer auf der vollständigen Basis-SHA: 21 Assemblies, 21 Abhängigkeiten, 8 ungelöste externe Referenzen, keine SCC-Zyklen. Die bestehenden SCC-Tests bleiben bestehen; ungelöste Referenzen werden nicht stillschweigend entfernt. |
| Unabhängiges Topologieorakel | Wolfram Language prüft den tatsächlich exportierten 14-Knoten-Graphen: verifizierter DAG, Spendenpfad zu Dorn und zur Lagerentscheidung, kein verifizierter Pfad zur früheren Entscheidung oder Unity-Anzeige. Das ist eine Offline-Topologieprüfung, keine zweite Simulationsautorität. |

Lokale GREEN2-Identitäten für den ausdrücklich oben begrenzten Kandidaten:

| Artefakt | SHA-256 |
|---|---|
| Ausgeführte Inspector-DLL | `4c24fc8016ba6a52009188d1251c5bdd037181a2d24d90657d6991e74ec71c50` |
| Camp-Receipt | `d159dc95393b549e5a30dd647a1dd70a11051cb563cac83aa98e87d0a4e1a94e` |
| Kanonischer Graphdigest | `88fa57ea274eb7135d18bfc3eb82f7a7713bab4ebc649c441f853ce684a5de65` |
| Exportdatei einschließlich Query-Wrapper | `7a04633fc21834a9283950095ef82f2fb4a8a579a453b85c65ec8b25fa252ed2` |
| Core-Regressionslog | `5a0262d89b60548b9a5770dbe69e4a28478dc48763455eea3dd2b93d23359f50` |

Ein neuer Commit oder ein anderes Binary ändert diese revisionsgebundenen Identitäten erwartungsgemäß. `BUILD_DECLARED` und die Binärprüfsumme sind keine Signatur und beweisen allein keinen sauberen Quellbuild. Die vorhandene Core-CI archiviert das genaue Binary samt Abhängigkeiten, Receipt, Pin, Replay-Readback und jetzt auch `camp-observed-graph.json`.

## Tatsächlicher Commit und Prüfung nach der Integration

Der anschließend veröffentlichte und unabhängig zurückgelesene Commit ist `73ae0ffdc714efae64f71e6aa23c930b785d2855`, Tree `df8b3de96adf62a5d18cef8084554451b9fb555d`. Remote-Commit, Branch, lokaler Fetch, identischer vorbereiteter Tree und leerer Arbeitsstand wurden tatsächlich geprüft. Auf dieser Revision bestanden erneut 25.384 Core-Assertions, Build mit 0 Warnungen/Fehlern, 71 Preflights und 78 Director-Tests sowie der vollständige Inspector-Nachlauf in einem isolierten Netz-Namespace. Die sechs Code-/Testdateien blieben unverändert.

Der [Integrationsbericht mit Original-Records](../../../.sdlc/runs/KGRAPH-001/artifacts/integration/integration-report.md) trennt diese neuen Ausführungen vom früheren Kandidaten. Der neue Receipt hat SHA-256 `d43baf503fd649ba748dff7cf1ffa07af3e4edfc870f074a43b54b27e0b0e088`. Die spätere Publikation der QC-/Abschlussunterlagen und deren PR-CI bleiben eigene Revisionsschritte. Drei Leerzeichen am Ende tatsächlicher PASS-Zeilen im ursprünglichen Collector-Log bleiben als Originalbytes erhalten; der getrennte Code-/Dokumentations-/Authority-Whitespace-Check besteht. Kein Log und keine Assertion wird dafür bereinigt oder abgeschaltet.

## Gemessene Kosten und Grenzen

Der bestehende `ForgeBenchmark --causal-inspection` führt die wirkliche Drei-NPC-Dorfsimulation über 10.000 Ticks aus. Er verwendet zur kontrollierten Begegnung ausdrücklich Fixture-Positionierung; er ist nicht derselbe natürliche Bewegungs-/Begegnungslauf wie der Camp-Receipt. Messung im Managed Host am uncommitteten Kandidaten:

| Größe | Ergebnis |
|---|---:|
| Simulations-CPU für 10.000 Ticks | 140 ms |
| Tick p50 / p95 / p99 | 9,888 / 13,745 / 46,698 µs |
| Langsamster Tick einschließlich erstem Aufruf | 10,576 ms |
| Graphaufbau, Mittel / p95 der Batchmittel | 68,576 / 78,811 µs |
| `why`, Mittel / p95 der Batchmittel | 2,370 / 2,973 µs |
| Allokation pro Graphaufbau / `why` | ca. 32.397 / 1.112 Byte |
| Prozess-Working-Set/Peak im Benchmark | 49.446.912 Byte |
| Vollständiger neuer `inspect-camp export`-Prozess | 0,487 s Wandzeit; 0,475 s CPU; 52.320 KiB Peak-RSS |

Die letzte Zeile enthält Prozessstart, 12.100 echte Replayticks, Receiptprüfung, Graphaufbau und JSON-Ausgabe. Sie ist keine zusätzliche Last pro Spieltick. Der gemessene Export war bytegleich mit GREEN2. Zeitmessung und Prozessmetriken liegen ausschließlich im externen Harness; der normale 100-ms-Spielpfad erhält keine Grapharbeit. Diese kleine Szene und ein Hostlauf liefern keinen Android-, Unity-, Produktionslast- oder Großgraph-SLA-Beleg. Die festen Quoten begrenzen die zulässige Indexgröße.

## Director, Werkzeuggrenzen und Übergabe

Vor der Änderung wurden die vorhandenen Director-APIs und das bestehende VPS-Projekt tatsächlich gelesen. Der laufende Editor nutzt Unity 6000.6.8f1 und einen anderen, bereits veränderten Quellstand `dee256d3649250b6b1af82b335dfbeb154a99955`. Das ist Inventar und kein Laufzeitbeleg des neuen PR. Vier vorhandene regelbasierte Berater für Core, NPC, Persistenz und Testing antworteten `ABSTAIN`; dies ist keine Freigabe und kein ausgeführter Modellreview. Kein neuer Workspace, MCP-Server oder bezahlter Modellaufruf wurde dafür angelegt.

Die C#-Aufrufanalyse verwendet den bereits vorhandenen Roslyn-Indexer. Der verfügbare Code-Ontology-Ansatz unterstützt Java/Python und wird deshalb nicht als ausgeführter C#-Beweis dargestellt. Wolfram bleibt ein unabhängiges Offline-Orakel. Der tatsächliche native Full-SDLC-Lauf `KGRAPH-001` behandelt den bereits vorhandenen Kandidaten ausdrücklich als Eingabe, mit anschließender echter Aktivierung, Validierung und unabhängiger QC. Frühere Arbeit wird nicht rückwirkend als delegierte Ausführung ausgegeben. Netzwerkisolation wird für die Collector-Ausführung in einem wirklichen User-/Netz-Namespace nachgewiesen; ein gesetztes Attest allein zählt nicht.

Quell- und Teständerungen können als PR geprüft werden. Der eine kurze `Memory.md`-Eintrag verweist auf diesen Bericht. Originale, Manifest, abschließender CI-/Review-Readback und die Fortschreibung des vorhandenen Word-Protokolls werden im privaten Projektlogbuch bewahrt. Der dort bereits offene historische Archivfehlbestand zu ENCOUNTERS-002 bleibt ausdrücklich erhalten. Merge, Issue-Close, Unity-Deployment, APK und physischer Gerätetest werden durch diese Übergabe nicht bestätigt.

## Finalisierungsrunde 2026-12-01: main-Integration und Merge-Vorbereitung
Der Kandidat wurde mit dem damaligen `main` (`fb274574b082d6704c13a9ca24806e8875591bc5`) zusammengeführt. Die sechs Produktdateien blieben inhaltlich unverändert; Konflikte betrafen nur `Memory.md`, `Program.cs` (Vereinigung der Camp- und Lern-/Controller-Kommandozweige) und `verify.py` (Vereinigung mit der bestehenden Lern-Evidence). Auf dem gemergten Stand bestanden erneut 25.462 Core-Assertions, 71 Preflights, 78 Director-Tests, der KnowledgeGraph-Build mit 0 Warnungen/0 Fehlern und `verify.py` mit 13 abgewiesenen feindlichen Receipts sowie erfolgreichem Replay-Readback.
Die unabhängige Wolfram-Topologieprüfung des tatsächlich exportierten 14-Knoten-/14-Kanten-Graphen bestätigt: azyklisch, 14 topologische Positionen, ein schwacher Zusammenhang, alle Kantenreferenzen vorhanden; `action:3` erreicht den wissenden NPC, die Lagerentscheidung, den gebundenen Dialog, die Region und die Projektionsreferenz. Die zwei `UNVERIFIED`-Grenzen (Controllerwirkung, tatsächliche Unity-Anzeige) bleiben aus dem verifizierten Pfad ausgeschlossen. Belege: [topology-wolfram-20261201.json](topology-wolfram-20261201.json) und [camp-observed-graph-88b469c.json](camp-observed-graph-88b469c.json).
Der finale PR-Head, die CI-Ausführung und der Artefakt-Readback werden im PR selbst revisionsgebunden protokolliert. Merge und Issue-Close werden durch die Owner-Freigabe dieser Runde ausgeführt; Unity-, APK-, Geräte- und Produktionsnachweise bleiben weiterhin separat und werden hier nicht behauptet.
