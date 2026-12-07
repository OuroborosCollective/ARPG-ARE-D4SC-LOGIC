# Wildwald: Integrationsnachweis auf Main 886

## Geprüftes Ergebnis

Die Korrektur der historischen Wildwald-Spielstandfamilien und der Fremdseed-Beutegrenze ist mit Main `88692b9030ddd7b24546a3b61f30cddaab783a7a` einschließlich Serach-PR #262 zusammengeführt. Der kombinierte Stand besteht **31.835 Core-Prüfungen** und **15 von 15 gezielten nativen PlayMode-Regressionen**.

Die vollständige native Suite enthält **371 Fälle: 248 Passed, 61 Failed, 62 Skipped; Exit 2**. Sie ist insgesamt fehlgeschlagen. Unter den bisherigen 369 Fällen ändern sich weder Urteil, Label, Fehlermeldung noch Skip-Grund. Die beiden neuen Serach-Fälle werden gesondert ausgewiesen. Diese Feststellung begrenzt die Aussage „keine zusätzliche Regression“ auf den tatsächlich geprüften Umfang.

Die Ursache, der minimale Produktpatch, die historischen Originalwriter, die vier Save-Familien und die fachliche RED-vor-GREEN-Abfolge bleiben im [historischen E31-Nachweis](recovery-acceptance.md) dokumentiert. E31-Ergebnisse werden nicht als neue Main-886-Ausführungen ausgegeben.

## Zusammenführung und Quellenbindung

Die neue Main-Entwicklung wurde als tatsächlicher Git-Nachfolger der E31-Basis integriert. Von den vorbereiteten öffentlichen Dateien überschnitten sich nur `Memory.md`, `Tests/CoreVerification/CoreVerification.csproj` und `Tests/CoreVerification/Program.cs` mit dem neuen Main. Die Registrierungen wurden dreiseitig zusammengeführt; die neuen Serach-Registrierungen und sämtliche Wildwald-Registrierungen bleiben enthalten. Der Memory-Nachtrag von Serach bleibt ebenfalls erhalten.

Die beiden reparierten Produktdateien und die 14 nativen Test-/Metadateien änderten sich bei dieser Zusammenführung nicht. Es wurde kein älterer Editor-Dateistand über neueren Main-Code kopiert.

| Identität | Tatsächlicher Wert |
|---|---|
| Quellrepository-HEAD | `88692b9030ddd7b24546a3b61f30cddaab783a7a` |
| Mit Git erzeugter, gestagter Quellbaum für Core und Unity | `326a26e6be44f209160f4fc97a9c572708d34ab4` |
| Vorhandener Git-HEAD der nativen Projektkopie | `e31f50568cb23e05dc6ee3a0abec2178f51b1f2c` |

Der gestagte Baum ist **kein Commit**. Der abweichende native Git-HEAD wird nicht umetikettiert: Die ausgeführten Dateien sind durch 3.285 SHA256-/Git-Blob-/Modusbindungen dem tatsächlichen Quellbaum zugeordnet. Darunter liegen 1.724 öffentliche Unity-Eingaben. Core und Unity verwendeten dieselben gebundenen Projektquellen; Core-only-Dateien werden nicht als nativ ausgeführte Tests ausgegeben.

Siehe [Integrationsbindung](main-886-integration-binding.json) und [aktuellen Ergebnisindex](public-results/main-886-result-index-v3.json).

## Tatsächliche Prüfungen des kombinierten Standes

Alle Zeitpunkte dieser Tabelle sind Originalzeiten in UTC.

| Prüfung | Zeitpunkt | Ergebnis | Beleg |
|---|---|---|---|
| Regulärer INT-Core-Collector | 14:39:02–14:39:37 | 31.835 PASS, 0 FAIL, Exit 0 | [Core Main 886](public-results/core-main-886.json) |
| Native Zielregression V31 | 14:49:32–14:51:32 | 15 Passed, 0 Failed, 0 Skipped; Exit 0 | [Zielregression](public-results/native-v31-targeted-green.json) |
| Native vollständige Suite V31, ungefiltert | 14:52:58–15:02:10 | 248 Passed, 61 Failed, 62 Skipped; Exit 2 | [Vollständige Suite](public-results/native-v31-full-regression.json) |
| Vollständiger Vergleich V30 → V31 | nach dem nativen Abschluss | 369 bisherige Fälle vorhanden und unveränderte Urteile, Labels, Fehlermeldungen und Skip-Gründe | [Fallvergleich](public-results/native-v30-to-v31-comparison.json) |

Die Core-Ausführung verwendete das tatsächliche SDK 8.0.428, die bestehende CPU-Begrenzung und eine echte Seccomp-Netzsperre. Ihr regulärer Collector ist `EVD-21064f9db7acf510`; die Nachprüfung bestätigte unveränderte Quellen. Der native Lauf verwendete Unity 6000.6.8f1 und Unity Test Framework 1.8.0. Alle 15 Zielregressionen bestehen auch innerhalb des vollständigen Laufs.

Die neuen Fälle aus Main #262:

| Fall | Urteil und Grenze |
|---|---|
| `SerachEmbersAreWalkedReportedAndReturnedAcrossReload` | Passed; 2,554620 Sekunden |
| `SerachEmberPlacesSitOnTheirCourtArt` | Skipped / Ignored; der Originalgrund nennt die fehlende private Hofkunst für Glockenwacht und Totenhain |

Die insgesamt 62 Skips enthalten 17 Explicit- und 45 Ignored-Fälle. Der zusätzliche Kunstfall ist kein bestandener Test. Die bestehenden 61 Fehler bleiben sichtbar; dahinter nicht ausgeführte Assertions sind nicht bewiesen.

Neun ursprüngliche Fehlerstacks unterscheiden sich ausschließlich in compilererzeugten Enumeratornummern `d__NNN`, jeweils um elf. Methoden, Quelldateien, Zeilen und IL-Offsets bleiben gleich. Die Originalstacks sind getrennt erhalten; der Vergleich ersetzt keine Rohdaten durch normalisierte Strings.

## Laufzeitgrenzen und Abschluss

Das tatsächliche native Profil war Vulkan/LLVMpipe mit 128-Bit-Vektorbreite, 720 × 405, Ultra und URP. Private Kunstpakete wurden nicht in den öffentlichen Kandidaten kopiert. Ein anfänglicher Größenprofil-Guard stoppte die Vorbereitung vor den Tests; erst nach tatsächlicher Wiederherstellung und Rückprüfung des vorgesehenen Profils liefen die Prüfungen. Timeouts, Assertions und Produktlogik wurden dafür nicht geändert.

Der finale Rücklesezeitpunkt ist 15:04:29 UTC. Alle 3.285 Quellen einschließlich Git-Blobs und Modi, alle 22 gebundenen generierten Profileingaben und alle 93 kompilierten DLLs entsprechen ihrem vorgesehenen Stand. 21 Compilerantwortdateien sind gebunden. Die dokumentierten temporären Settings-Serialisierungen wurden eng begrenzt zurückgeführt.

Die eigenen Testprozesse sind beendet. Ausschließlich der eigene GameView-Eintrag wurde aus dem aktuellen Präferenzstand entfernt; die globalen Layoutdateien sind am Ende bytegleich zum V31-Start. Die getesteten Entry-Schlüssel sind nach Fixture-TearDown in beiden eigenen Präferenzablagen abwesend. Die Prozessidentität des laufenden Haupteditors bleibt unverändert. Daraus wird keine vollständige Fehlerfreiheit seines privaten Projekts abgeleitet.

Die Wildwald-Tests verwenden echte Unity-Test-Szenen, `ArenaRuntime.Awake`, `SceneManager.UnloadSceneAsync`, Save/Reload, Tod/Neustart und tatsächliche Core-Aktionen für Beute, Seedwechsel und Wiedereintritt. Sie beweisen keinen authored `.unity`-Szenenwechsel mit `LoadSceneAsync`, kein manuelles Durchspielen und keinen APK-, Geräte- oder Leistungsnachweis.

## Integrität, Dokumentation und weitere Freigaben

Dieser aktuelle Nachweis und die Aktualisierung **desselben einen** Wildwald-Memory-Eintrags erfolgen nach den ausgeführten Tests. Der eingefrorene Testbaum bleibt unverändert; der Dokumentationsnachtrag ändert keinen getesteten Ausführungscode. Der historische E31-Nachweis und seine Originalbindungen bleiben erhalten.

Die [öffentliche Belegbeschreibung](PUBLIC-EVIDENCE.md) unterscheidet unveränderte historische Dateien und abgeleitete Ergebnisansichten. Die öffentlichen Ansichten behalten Originalhashes und Fallinformationen; interne Betriebsdetails werden kenntlich entfernt. Ein Rohdateihash macht das private Original nicht öffentlich abrufbar.

PR-, GitHub-CI-, unabhängiger QC- und Merge-Status müssen jeweils durch ihre tatsächlichen Aufzeichnungen belegt werden. Dieser technische Nachweis ersetzt weder diese Schritte noch eine menschliche Endabnahme. Private Assets, Zugangsdaten und Änderungen am geschützten DOCX-Logbuch sind nicht Teil dieses Pakets.

Wesentliche Originalbindungen:

- INT-Core-Collector: `c948b525e2163892bd801179dc04207f38df52cc01a33972923bc6c3c4602295`.
- INT-Core-Originalausgabe: `9a5d4e3d891fb4edbc0ec3c7aa7b62e7ce4fe370f225b8cb217f7e35455ba68b`.
- V31-Ziel-XML: `e19556a741a29542e687624604b6b8ea82e25a2ba030248df5eea0a3e119b5eb`.
- V31-Voll-XML: `ce48cecd219ee40baf7b2a7ece2640fb218fbedfd17526c7b94f0fca0e89620b`.
- Finaler nativer Rücklesebeleg: `4b5779ba9004955c1142a8e94f0373372c01aee9782d70de93f184f07ef764df`.
