# Living Encounters: geprüfter Code und offener Dokumentationsabschluss

## Stand

Die Implementierung in [PR #171](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/171) ist ausgeführt und geprüft. Der PR bleibt Draft, weil die vollständigen Originaldateien des abschließenden lokalen SDLC-Laufs beim Ausfall der Arbeitsumgebung noch nicht veröffentlicht waren. Dieser Bericht dokumentiert den belastbaren Zwischenstand; er ersetzt keine fehlende Runtime-Authority.

Geprüfter Produktcommit: `f8db82c6376ff0d9b85c9e37e7f2394a6b48e07b`. Produkt-Tree: `ab37f6ab3040c6cb419a1befa9d9239f5e2eb391`. Die Prüfung fand am 29. November 2026 statt; der spätere Sicherungscheckpoint wird am 30. November 2026 (Europe/Berlin) geführt.

## Eingebautes Verhalten

Die vier vorhandenen Straßenberichte über Rettung, Tod, verweigerte Hilfe und Leichenraub gelangen erst nach einer angenommenen Begrüßung in die bestehende Spielerchronik. Der Eintrag übernimmt genau die tatsächlich gesprochene Meldung und ihre bestehende Archiv- und Wissensreferenz.

Die Meldung bleibt als gehört gekennzeichnet. Aktuell widerlegtes oder nicht belegbares Wissen erzeugt keinen neuen Höreintrag. Eine spätere Widerlegung zerstört die historische Referenz eines bereits gehörten Berichts nicht. Wiederholte Gespräche behalten die erste Quelle; ungesprochene Archivfakten erscheinen nicht automatisch als Spielerwissen.

| Fläche | Änderung und Grenze |
| --- | --- |
| Core / Persistenzprüfung | Validierte Straßenzuordnung und historische Wissensreferenzen in der bestehenden, begrenzten `chronicle.v1`-Sektion. |
| Produktionsintegration | Ein Aufruf im bestehenden angenommenen Begrüßungspfad nach Auswahl von `FollowupSpeech`. |
| Autoren-/Runtime-Projektion | Vier passende Fadenwerk-Texte, insgesamt 15 veröffentlichte Chronikschlüssel. |
| Tests | Echte Core-Gegenproben sowie gezielte Unity-Eingabe-, HUD-, Chronik- und Kaltladeprüfung. |
| Build-Metadaten | Drei von Unity erzeugte Dependency-Tiefen korrigiert; Paketversionen und Abhängigkeitskanten unverändert. |

Die bestehende Simulation, Begegnungsregeln, Belohnungen und Save-Eigentümerschaft bleiben erhalten. Der Core-Takt bleibt 100 ms. Straßenordinal und Archiv-ID werden getrennt aufgelöst; Kontext, Ereignistyp, Akteur, Ziel, Sprecher und Wissensquelle müssen zusammenpassen.

## Ausgeführte Prüfungen

| Grenze | Tatsächliches Ergebnis |
| --- | --- |
| Verhalten vor der Korrektur | [RED 46309172959](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46309172959/job/141491398960): realer Core-Lauf scheitert an `living-encounters-spoken-death-records-source-once`. |
| Endgültiger Produktstand | [CI 46317884550](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46317884550): vier Jobs erfolgreich. |
| Core | 25.337 deterministische Assertions bestanden. |
| Preflight | 71 Tests bestanden. |
| Director | 78 Tests bestanden. |
| Native Unity EditMode | 15/15 bestanden, keine Fehler und keine Skips. |
| Native Unity PlayMode | 3/3 bestanden, keine Fehler und keine Skips. |

GitHub führte den synthetischen PR-Merge `13b4fc911e172ef4b3221e4d982f883b6f4a5ba2` aus. Sein Tree ist identisch mit dem oben genannten Produkt-Tree. Die nativen Unity-Prüfungen liefen separat auf dem exakten Produktcommit unter Unity 6000.6.8f1; ein übersprungener GitHub-Unity-Workflow wird nicht als nativer Nachweis ausgegeben.

Die neue native Straßenprüfung durchläuft tatsächlichen Jäger-Bär-Kampf, Reisendenzeugnis, Übertragung an Mara, die Runtime-Eingabewarteschlange und angenommene Begrüßung. Sie prüft die aktive HUD-Antwort und die zugehörige Chronik, speichert über PlayerPrefs und baut die Runtime neu auf. Tick, Welt-Hash, Archiv und Wissensreferenz bleiben beim Laden erhalten. Die bestehende Lagerberichtkette und der getrennte Chronik-/Spuren-Einstieg bestehen ebenfalls.

Alle 1.540 getrackten Unity-Eingabedateien wurden unabhängig gegen die beiden nativen Quellmanifeste abgeglichen. Zwei vorausgehende native Fehlversuche bleiben fehlgeschlagen: zunächst verhinderte Schreibschutz die notwendige Lockfile-Aktualisierung; anschließend wies der unveränderte Director den dadurch geänderten Arbeitsstand zurück. Erst der separat festgeschriebene, saubere Lockfile-Stand bestand die abschließenden Prüfungen.

## Originalbelege und Wiederaufnahme

Die nativen Originalbelege bleiben erhalten. Die detaillierte interne Provenienz, Fehlversuche und Wiederherstellungsbelege werden im vorhandenen privaten Projektjournal geführt. Dieser öffentliche Bericht enthält die Ergebnisprojektion und öffentliche Code-/CI-Referenzen.

Der tatsächliche lokale SDLC-Lauf hatte vor dem Infrastrukturwechsel alle sieben Tasks und vier Gates abgeschlossen und die menschliche Endabnahme vorbereitet. Eine menschliche Entscheidung wurde nicht eingetragen. Die Originaldateien dieses Laufs sind derzeit nicht erreichbar; ihr Verlust ist nicht bewiesen, ihre Veröffentlichung aber ebenfalls nicht. Beobachtete Prüfsummen werden im privaten Recovery-Inventar als Vergleichswerte erhalten, ohne daraus neue Collector- oder Lifecycle-Dateien zu erfinden.

Zur Fortsetzung muss die ursprüngliche Arbeitsumgebung wieder erreichbar sein. Dann sind die originalen Run-Dateien gegen die erhaltenen Prüfsummen zu prüfen, unverändert zu veröffentlichen und unabhängig zurückzulesen. Erst anschließend kann die konkrete menschliche Endabnahme erfolgen. Dieser Checkpoint behauptet keinen Merge oder Live-Rollout.

## Grenzen

Die native Straßenkette prüft konkret den priorisierten Bericht über verweigerte Hilfe. Alle vier Straßenvarianten sind durch echte Core-Prüfungen und die native Veröffentlichungskontrolle abgedeckt. NPC-Kontaktpositionen sind ausdrücklich arrangierte Testfixtures; die Prüfung belegt kein autonomes NPC-Pathfinding und kein gerendertes Journalbild.

Die gezielten Unity-Editor-Tests sind keine vollständige Unity-Suite, umfassende visuelle Abnahme, Android-/APK-/AAB-Prüfung oder physische Geräteprüfung. Vorhandene Warnungen zu unvollständigen Kunstprefabs bleiben dokumentiert. Der benutzte Testbetrieb wurde vor dem Ausfall auf seinen gesicherten Ausgangszustand zurückgeführt; die bestehende laufende Hauptarbeitsumgebung wurde durch diese Tests nicht verändert.
