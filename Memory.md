<!-- coderabbit-ai-generated:v1 -->

- 2026-12-28 [Kampfbild] Treffer folgen dem Ziel, Spuren der Waffe und Licht den Materialien. Der erste Lauf fand Restspuren und fehlende Haupttexturzuordnung. Nach Korrektur auf 6895705994 bestanden 21 Unity-Tests und 37.786 Core-Prüfungen mit privaten Karten.

- 2026-12-27 [#877] Vier Orte sind über das Ressourcenland verbunden. Der Rückweg benutzt die gespeicherte Dorfkennung. Schilder, Gefäße und Mondprüfung folgen den tatsächlichen Zugangsregeln. Nach angenommener Spurensuche führt der Weg mit freiwilligem Warten zum Annahmehaus. Pallisade prüfte zwölf Richtungen, 81 Neuladungen und den früher gescheiterten Stationsstand.

- 2026-12-27 [#878 · Unity] `FjordCheckpointSurvivesACompletedJourneyReturn` läuft vom Reisewald über Aschenzoll zum Hafen. Vor #896 löste das Rücklesen die Schreibsperre aus. Mit dem korrigierten Leser bestanden auf Pallisade die Prüfungen von Hauptstand, Sicherung und Wiedereinstieg.

- 2026-12-27 [#878] Am Rotwellen-Fjord prüfte der Lader nach der Rückkehr aus dem Wald zu früh den gesamten Spielstand. Er prüft dort zuerst den Reiseabschnitt. Drei Fehler auf f79a6154 reproduziert, danach 172 Hafen- und 37.759 Core-Prüfungen auf Pallisade bestanden.

- 2026-12-27 [#878 · Immergrün] Während einer Wildwaldreise richteten sich Siedlungstag und Torsperre fälschlich nach der Reisezeit. Beide folgen jetzt der gespeicherten Dorfzeit. Fehler bei Mondtick 19.199 belegt, danach 37.776 Core-Prüfungen und der isolierte Unity-Rückweg bestanden.

- 2026-12-27 [#873/#874] Pallisade konsolidiert. Vorgriffe, Türüberschneidung, falsche Rückwege und unsichere QA-Bereinigung reproduziert. Der Tracker führt zur offenen Abgabe oder zum Norddurchgang. Gegen d5219a84 bestanden 37.733 Core-, 4.088 Quest- und fünf Speicherschutzfälle. Sichtprüfung offen.

- 2026-12-23 [Immergrün #313] Mauerlücken nach dem Neubau 117 → 11 → 0, Stadt D31CD581AB6B2F57. Fehlenden Ladeschritt der Burg wiederhergestellt. Core mit beiden privaten Karten auf a459bdffca98fc7362b3cce6ca63cb5c7dd232e0 mit 33.692 Prüfungen grün. Native Abnahme offen. [Übergabe](docs/evidence/quality-sky-20261116/logbook-handoff.md#immergruen-313-20261223).

- 2026-12-22 [Fjord, Mühle und Wildwald] Die Fährtensucherin ergänzt den Seitenweg zur Klippenroute ohne Eingriff in Speicherstand oder vorhandenen Jäger. Gebackener Efeu und drei bodenbündige Grasstellen ergänzen Mühle und Herrenhaus. Der optionale Skull Bearer hat eine einmalige Beute; private Unity-Tests prüfen seine Darstellung, den vollständigen Kampf und den Neustart. Keine Drittanbieterquelldaten im Repository.

- 2026-12-22 [Aschenzoll · Waystone Travellers] Zwei lokale, rein darstellende Reisende geben Hinweise zu Zollstube und Fährsteg. Nativer PlayMode prüft beide Dialoge ohne Fortschrittsänderung, Neuladen und den freien Fährweg. Separater Herrenhaus-Durchlauf: Nachtschreiber von voller Gesundheit bis zum einmaligen Runenerz und Neustart.

- 2026-12-22 [Krypta · Issue #345] Passive Krypta-Kunst cached jetzt Treffer und Fehlschläge von `Resources.Load`, statt bei jedem Boden-/Wandmodul erneut den Ressourcenpfad zu durchsuchen. Der alte Revision-2-Spielstand bleibt fachlich unverändert; Core und Unity-PlayMode müssen auf dem PR-Head grün sein.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1b5bb058a47820d13dafe11de64a844f00f7e3fb3654b336eede04b7df937c29 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c41472a6b689353db2d7b306e3d961fab742b99ab211e04aa65ec8b313b8b375 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c3ebb6272eef73b1bfad56b9df49f82a366caa628338603f8c46eb999f0fd816 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:65324ee5a743475e401f4f4ebf7adbdb2f57a214c62abcfc79f3e1fc301931ea -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:d3084bd23b4d91efd590a09d8560875bd69e6cd5b83a16f891f59dfacf3cfba9 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f83b6a86d1888f3cd607de7da10ded10603befbcda72f688eb80bb37507a5258 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:901bff2fe0a3e57b80b5967a659538fa4048991721b9a294bbea0395aa9b7464 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f0671dfa088fbe5e5fed8a8917ab5d7b69718af9305a9ebb2be12c9a37c321a8 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:9eb49bed1f6c8f3e3708fc521605c957752cf5e3830445627b1ab266353d4989 -->

### 2026-12-22 – WorldForge weist Byte-Abstände in glTF-Indexpuffern ab

Ein glTF-Export mit `byteStride` im Indexpuffer wurde als fertig veröffentlicht. Der Worker lehnt ihn jetzt ab. 37 Queue- und Guard-Tests bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-index-stride-20261222).

### 2026-12-22 – WorldForge prüft Byte-Abstände eingebetteter glTF-Bilder

<!-- /coderabbit-ai-generated:v1 -->

Der Worker veröffentlichte ein eingebettetes Bild mit `byteStride` als fertig. Jetzt lehnt er den Export ab. 37 Queue- und Guard-Tests bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-image-stride-20261222).

### 2026-12-22 – WorldForge prüft glTF-BufferView-Zieltypen

<!-- /coderabbit-ai-generated:v1 -->

Vier synthetische Exporte mit nicht ganzzahligem Ziel wurden zuvor als fertig veröffentlicht. Der Worker weist sie jetzt ab; Standardziele und benutzerdefinierte Ganzzahlen bleiben zulässig. 37 Queue- und Guard-Tests bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-view-target-20261222).

### 2026-12-22 – WorldForge prüft Byte-Abstände in allen glTF-BufferViews

<!-- /coderabbit-ai-generated:v1 -->

Drei ungültige Exporte mit unreferenzierten BufferViews wurden als fertig veröffentlicht. Der Worker prüft Byte-Abstände jetzt unabhängig von Accessors; 36 gezielte Tests bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-view-stride-20261222).

### 2026-12-22 – WorldForge prüft glTF-Gleitkommagrenzen

<!-- /coderabbit-ai-generated:v1 -->

Drei synthetische Exporte mit überlaufenden oder vertauschten FLOAT-Grenzen wurden als fertig veröffentlicht. Der Worker weist sie jetzt nach Rundung auf einfache Genauigkeit ab; alle 23 Warteschlangentests bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-float-bounds-20261222).

### 2026-12-22 – WorldForge lehnt vertauschte glTF-Ganzzahlgrenzen ab

<!-- /coderabbit-ai-generated:v1 -->

Zwei Exporte mit `min > max` wurden vor dem Fix als fertig veröffentlicht. Der Worker prüft jetzt jedes ganzzahlige Komponentenpaar; 44 gezielte Prüfungen bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-integer-bound-order-20261222).

### 2026-12-22 – WorldForge prüft Ganzzahlgrenzen in glTF-Accessors

<!-- /coderabbit-ai-generated:v1 -->

Drei ungültige Exporte wurden als fertig gemeldet. Ganzzahlgrenzen müssen jetzt ganze Zahlen im Wertebereich ihres Komponententyps sein; 44 gezielte Tests bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-integer-bounds-20261222).

### 2026-12-22 – WorldForge prüft die Struktur von glTF-Accessor-Grenzwerten

<!-- /coderabbit-ai-generated:v1 -->

Vier fehlerhafte Exporte wurden als fertig gemeldet. Der Worker verlangt jetzt pro vorhandener Grenze eine Zahl je Komponente; 44 gezielte Tests bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-accessor-bounds-20261222).

### 2026-12-22 – WorldForge prüft die Normalisierung von glTF-Accessors

<!-- /coderabbit-ai-generated:v1 -->

Vier ungültige Exporte wurden als fertig gemeldet. Der Worker lehnt sie jetzt vor der Veröffentlichung ab; 43 gezielte Tests bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-normalized-20261222).

### 2026-12-22 – WorldForge prüft die Ausrichtung von glTF-Matrixdaten

<!-- /coderabbit-ai-generated:v1 -->

Der Worker hatte drei ungültig ausgerichtete Matrix-Accessors akzeptiert. Er weist sie jetzt vor der Veröffentlichung ab; 34 Queue- und Guard-Tests bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-dense-matrix-alignment-20261222).
<!-- coderabbit-ai-generated:v1 -->

### 2026-12-22 – WorldForge lehnt ungültige JSON-Zahlen in glTF ab

Der Worker veröffentlichte drei Exporte mit `NaN`, `Infinity` oder `-Infinity` fälschlich als fertig. Er meldet sie jetzt als fehlgeschlagen. Der Regressionstest und 32 weitere gezielte Prüfungen sind grün. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-json-constants-20261222).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:130b9c863c4360a4cde1b8274ee56c4b1a7dfa0015cbf06241a69e1cb44c2dea -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:e82865f255e8626f6f0a854f370d57594bf1f1a8b970548f9c5ce583f32e2a21 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b3791cf5d930cae171b6de7da7e61c31e326a921a35c786b24127eedefa05a34 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f22c91eba991326125272b59606a2b6a584b44487b5e95f7810e53fce28c3252 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:458233869c8d72b9fa5d44448f9109cb757b1013bc13eb71d7b968ea8fcf84ad -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:d4f93e95e304cd3bae6ab9735e8a217b3d834b0932b9b42256de7cda961e1395 -->

### 2026-12-22 – WorldForge liest glTF-Ganzzahlfelder exakt

Gültige Schreibweisen wie `1.0` oder `1e0` werden akzeptiert; echte Nachkommawerte werden nicht auf Ganzzahlen gerundet. 19 Warteschlangentests bestanden. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-exact-integer-fields-20261222).

### 2026-12-22 – WorldForge prüft Pflichtfelder von glTF-Accessors ohne Pufferansicht

<!-- /coderabbit-ai-generated:v1 -->

Fünf fehlerhafte Testexporte wurden zuvor als fertig veröffentlicht. Der Worker prüft jetzt auch ohne Pufferansicht Typ, Komponententyp und Anzahl. 24 WorldForge-Tests bestanden; gültige nullinitialisierte Accessors bleiben zulässig. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-viewless-accessor-metadata-20261222).

### 2026-12-22 – WorldForge verlangt eine Pufferansicht für glTF-Offsets

<!-- /coderabbit-ai-generated:v1 -->

Der Worker meldete einen Accessor mit Offset ohne Pufferansicht als fertig. Der Regressionstest bestätigt, dass der Worker ihn jetzt vor der Veröffentlichung abweist und nullinitialisierte Accessors ohne Offset weiter zulässt. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-accessor-offset-view-20261222).

### 2026-12-22 – WorldForge prüft Bytebereiche regulärer glTF-Accessors

Vier fehlerhafte Testexporte meldeten zuvor `ready`. Der Worker lehnt diese vor der Veröffentlichung ab; gültige verschachtelte Daten an der Puffergrenze bleiben zulässig. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-dense-accessor-range-20261222).

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-21 – WorldForge prüft Pufferverweise von Sparse Accessors

<!-- /coderabbit-ai-generated:v1 -->

Fünf fehlerhafte glTF-Exporte wurden vorher als fertig gemeldet. Der Worker lehnt fehlende oder ungültige Pufferverweise für Sparse Accessors ab; 19 WorldForge-Tests bestanden. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-sparse-accessor-views-20261221).

### 2026-12-21 – WorldForge prüft Pufferverweise von glTF-Accessors

<!-- /coderabbit-ai-generated:v1 -->

Drei fehlerhafte Exporte wurden fälschlich als fertig veröffentlicht. Der Worker lehnt ungültige Accessor-Verweise vor der Veröffentlichung ab; 32 gezielte Tests bestanden. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-accessor-views-20261221).

### 2026-12-21 – WorldForge prüft glTF-Pufferbereiche für Geometrie

Vier fehlerhafte Exporte wurden vorher als fertig gemeldet. Jetzt prüft der Worker alle Pufferbereiche vor der Veröffentlichung; 19 WorldForge-Tests bestanden. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-buffer-views-20261221).

<!-- /coderabbit-ai-generated:v1 -->
<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – WorldForge verlangt genau eine glTF-Bildquelle

Der Export-Worker lehnt Bilddefinitionen mit zwei oder ohne Quellen ab. Drei fehlerhafte Ausgaben wurden vorher als fertig veröffentlicht; nach dem Fix bestanden 19 gezielte Tests. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-exactly-one-image-source-20261221).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5eb93b5668b99328884caf8d393ac849b4140b40d9b328c19e805f70c4ba757a -->

### 2026-12-21 – Forge berechnet Sortierschlüssel für Checkout-Pfade einmal (#339)

Im synthetischen Forge-Checkout-Scan mit 9.007 Compile-Pfaden sank der Median von 118,540 auf 98,263 ms. Reihenfolge und Konfliktdiagnosen blieben gleich. [Messung und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#forge-checkout-sort-20261221).

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-21 – Forge verwendet vorhandene Ordnerindizes weiter (#339)

Die Vorabprüfung legt ein Namenswörterbuch nur beim ersten Zugriff auf einen Zielordner an. Mit 10.000 synthetischen Skriptpfaden sank der Median für den Index von 9,473 auf 8,976 ms. [Messung und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#forge-parent-index-reuse-20261221).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Forge vereinfacht das Lesen für Prüfsummen (#339)

Die Forge-Vorprüfung liest dieselben Blöcke ohne Funktionsaufruf über einen Callback. Bei 3.000 Prüfsummen für eine synthetische 2-KiB-Datei sank der Median von 36,778 auf 34,639 ms; acht Prüfsummen blieben unverändert. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#forge-digest-read-loop-20261221).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Forge vereinfacht den Scan des Staging-Ziels (#339)

Die Suche nach veralteten Compile-Dateien spart bei gewöhnlichen Namen eine doppelte Endungsprüfung. Im synthetischen Scan von 8.000 Dateien sank der Median von 57,419 auf 53,457 ms; neun Gegenproben und 100 Forge-Vorabtests bestätigten das Verhalten. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#forge-destination-suffix-20261221).
<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Forge vereinfacht die Endungsprüfung im Checkout (#339)

Beim Scan der Checkout-Quellen reicht bei gewöhnlichen Dateinamen die vorhandene Endungsprüfung. Mit 8.000 synthetischen C#-Dateien sank der Median von 99,744 auf 97,525 ms; Dateiliste und neun Randfälle blieben identisch. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#forge-checkout-suffix-20261221).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c4cff9b70a18402f5099daf3cab3d4d64ab5c09e54092713d856c1cbbebdabc8 -->

### 2026-12-21 – Forge verwendet normalisierte Dateinamen im Importscan (#339)

Der Importscan nutzt den bereits kleingeschriebenen Namen auch zur Einordnung gewöhnlicher Compile-Dateien. Auf einem synthetischen Baum mit 12.000 Einträgen sank der Median von 55,713 auf 53,608 ms; der Scan und acht Gegenproben lieferten dieselben Ergebnisse. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#forge-import-suffix-20261221).

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1aea3c2d737deeab7de3fc0b6e9a3fdad353f81f2ccbd064b70ccfac8c561d9b -->

### 2026-12-21 – Forge indexiert Compile-Pfade als Zeichenketten (#339)

Checkout und Import verwenden für den Aliasindex normalisierte relative Pfade und leiten Elternordner ohne weitere `Path`-Objekte ab. Auf 10.000 synthetischen Pfaden sank der Median von 60,222 auf 10,098 ms; fünf Vergleichsfälle lieferten denselben Index oder dieselbe Diagnose, und 99 Forge-Vorabtests bestanden.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3941550b61f9ac4a5ca230bba2bc4ce938cbec385f91b82dd2755d601a7f97b2 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c13a1ef0bf284a8889d58c79f2006a90744145c69053d11d277b191659a639b3 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:43c66059e0842fad0b7c7897ce409311e4a9aea0b96ba3d4cc69bb7f354087ef -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:33fd2703dcabf47d7b5061ac65fcfb302f099708372e692468be541b4927a2e4 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:dd8bbf5b134105ce3c19659226755ac85a2ea7f044a709d5424c289d3c96c9bd -->

### 2026-12-21 – Forge normalisiert ASCII-Assembly-Namen schneller (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:62577a9d2ffd60aa29a0eaf51529c7ef87dec551e7d5f64115250072922268b8 -->

Der Forge-Vorabcheck verwendet für ASCII-Assembly-Namen die eingebaute Kleinschreibung. Bei 20.000 synthetischen Namen sank der Median dieses Schritts von 153,626 auf 2,667 ms. Alle Unicode-Codepunkte und gemischten Testnamen lieferten dieselben Schlüssel; der statische Unity/Android-Vertragscheck bestand.

### 2026-12-21 – Forge indexiert Zielordner mit Pfadbestandteilen (#339)

Basis: `c2e82f1c90fbf7ce33509bece052d536d2bec1eb`; Skript-SHA-256: `4ef92d44522ee76b576f9a38bcdc7e1a121d2f37e031e328596bb6135da9048b`.
Bei 10.000 synthetischen Compile-Pfaden sank die Medianzeit für den Aufbau des Zielindex von 60,025 auf 7,865 ms (Python 3.14.4, 24 abwechselnde Messpaare). Beide Stände lieferten denselben Index und dieselben Ergebnisse für sechs Dateisystemfälle, darunter Datei- und Ordneraliase sowie Altdateien. Benchmark-SHA-256: `436d3f850eb083dd7d092d6b7b29d2697f425ae7e6d65810d812eaa3821cb39c`. Der statische Unity/Android-Vertragscheck bestand.

Der lokale Neuro Director empfahl Android & Release, Accelerator & Cache sowie Tests & Debugging (Snapshot `b49f4c5061ee6f9b82747f0ab480351fc2d7ba388a59d2be5882422f8d311ffd`), ohne Werkzeuge auszuführen. Das private Evidenzlogbuch verweigerte den Zugriff (HTTP 403); PR- und CI-Belege bei autorisiertem Zugriff nachtragen. Unity-Import, vollständige Release-Dauer und AAB-Vergleich stehen aus.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-21 – Forge überspringt fehlende Zielunterbäume (#339)

<!-- /coderabbit-ai-generated:v1 -->

Der Forge-Vorabcheck überspringt Nachfahren bereits fehlender Zielordner. Im Vergleich mit 2.021 geplanten Ordnern sank der Median für einen teilweise vorhandenen Baum von 13,309 auf 4,797 ms; bei vollständigem Baum blieb er bei rund 12,3 ms. Dateikonflikt und defekter Symlink lieferten dieselben Diagnosen.

### 2026-12-21 – Forge-Zielscan sammelt nur unerwartete Compile-Dateien (#339)

<!-- /coderabbit-ai-generated:v1 -->

Der Release-Vorabcheck nutzt den vorhandenen Namensindex, um nur unerwartete Pfade zu sammeln und zu sortieren. Bei 5.000 synthetischen Compile-Dateien und 5.000 Metadateien sank der Median eines sauberen Zielscans von 64,747 auf 36,021 ms. Fünf Fehlerdiagnosen blieben identisch.

### 2026-12-21 – Gemeinsamer Pfad für Forge-Belege (#339)

<!-- /coderabbit-ai-generated:v1 -->

Der Release-Vorabcheck berechnet den relativen Zielordner einmal pro Beleg. In 20 Messpaaren mit 5.000 synthetischen Einträgen blieben Pfade, Reihenfolge und Prüfsummen gleich; der Median der Belegerstellung sank von 88,679 auf 18,012 ms.

### 2026-12-21 – Forge-Zielordner aus vorhandenem Index (#339)

<!-- /coderabbit-ai-generated:v1 -->

Der Release-Vorabcheck verwendet den vorhandenen Namensindex auch für die Pflichtordner. Fünf Gegenproben lieferten dieselbe Prüfreihenfolge. Bei 5.000 synthetischen Eingaben sank der Median für die Ermittlung der 401 Ordner von 91,562 auf 0,710 ms.

### 2026-12-21 – Namensindex für beide Forge-Zielscans (#339)

<!-- /coderabbit-ai-generated:v1 -->

Der Release-Vorabcheck berechnet erwartete Schreibweisen einmal. Beide Zielscans prüfen weiterhin das Dateisystem live. Bei 5.000 synthetischen Compile-Eingaben sank der Median für die beiden Scans von 314,97 auf 307,40 ms; drei Konfliktdiagnosen blieben identisch.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Gemeinsame temporäre Ordner beim Forge-Staging (#339)

Der Release-Vorabcheck nutzt pro Zielordner einen temporären Ordner. Im synthetischen Vergleich mit 1.006 Compile-Eingaben sank die Zahl temporärer Ordner von 1.006 auf 13 (Median 269,7 auf 223,5 ms). Die Belege waren identisch; alle 99 Vorbereitungstests bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:8b615de1df082665d79070069b8b3a802fe627fa0cefdbc7c06d95ec89dc6bc6 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a0c4089b7570a9e62b624542d4f08aeb393f1727b300333af23e45c50678e174 -->

### 2026-12-21 – Weniger Dateitypabfragen im Forge-Importscan (#339)

Der Forge-Importscan prüft reguläre Compile-Eingaben mit einem Metadatenzugriff pro Datei. Bei 5.000 synthetischen C#-Dateien sank der Median von 80,229 auf 71,167 ms. Der Assembly-Index und sechs Fehlerdiagnosen blieben gleich.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-21 – Relative Ordnerpfade im Forge-Importscan (#339)

Der Forge-Importscan berechnet den relativen Pfad einmal pro Ordner. Bei 5.000 synthetischen C#-Dateien sank der Median von 136,289 auf 82,069 ms. Assembly-Index und Diagnosen für Datei- und Ordneraliase sowie defekte Symlinks blieben gleich.

### 2026-12-21 – Relative Ordnerpfade im Forge-Zielscan (#339)

<!-- /coderabbit-ai-generated:v1 -->

Der Forge-Zielscan verwendet den relativen Ordnerpfad für alle Compile-Eingaben im selben Ordner. Im synthetischen Vergleich mit 5.000 Dateien sank der Median von 222,708 auf 132,072 ms. Die Ergebnisse für saubere Ziele, Altdateien, Namensaliase und defekte Symlinks blieben gleich.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Relative Ordnerpfade im Forge-Quellscan (#339)

Der Release-Vorabcheck berechnet den relativen Elternpfad einmal pro Ordner mit Compile-Eingaben. Bei 5.001 synthetischen Dateien sank der Median von 114,606 auf 71,839 ms. Dateiliste und Aliasdiagnose waren im Vergleich identisch.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Namensprüfung im Forge-Vorabcheck (#339)

Der Vorabcheck baut Pfade erst bei einem Namenskonflikt. Bei 10.000 synthetischen Begleitdateien sank der Median von 24,953 auf 2,386 ms. Die Meldungen für Datei-, Ordner- und Link-Aliasse blieben gleich; 184 gezielte Python-Tests und der statische Unity/Android-Vertragscheck bestanden.
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:85486faafcbcfcc5bb0b29674713c25325400fe76f5a30bb3673dcdcff963e48 -->

### 2026-12-21 – Gezielte Aliasprüfung im Forge-Quellscan (#339)

Der Forge-Vorabcheck verwendet bei Namenskollisionen den vorhandenen Index der Compile-Pfade. Mit 5.000 synthetischen C#-Dateien und einem unbeteiligten Alias sank der Median von 275,78 auf 134,64 ms. Sechs Gegenproben lieferten gleiche Dateilisten oder Fehlermeldungen; 101 gezielte Python-Tests und der statische Unity/Android-Vertragscheck bestanden.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c063a578b868e6354c8f20cc216b3a8d2d3212c22b3deb4f7af7ea000f5c1cb9 -->

### 2026-12-21 – Forge-Quellscan ohne zweiten Pfaddurchlauf (#339)

Der Quellscan spart bei eindeutigen Namen die zweite Ermittlung der Compilerordner. Für 5.000 synthetische C#-Dateien fiel der Median von 354,28 auf 179,33 ms; Dateiliste und Konfliktmeldungen waren in der Gegenprobe gleich.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Weniger wiederholte Pfadprüfungen vor dem Forge-Release (#339)

<!-- /coderabbit-ai-generated:v1 -->

Quell- und Paketscan besuchen bereits geprüfte Elternordner nicht erneut. Bei 5.000 synthetischen C#-Dateien sanken die Mediane von 580 auf 382 ms und von 263 auf 185 ms. Ergebnisse und Fehlermeldungen für Datei- und Ordnerkollisionen waren unverändert. Der statische Unity/Android-Vertragscheck bestand.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0fac54a3172e5934cdd12abf7f00d95c05572319e72fd637f89a14efb194a9e7 -->

### 2026-12-21 – Schnellere Datei-Auswahl im Release-Vorabcheck (#339)

Quell- und Zielscan erzeugen Pfadobjekte erst für mögliche Compile-Eingaben. Mit 10.000 synthetischen Metadateien sanken die Mediane von 30,50 auf 3,92 ms und von 30,92 auf 4,61 ms; Dateiliste, Alias- und Altdateimeldungen blieben gleich. Der statische Unity/Android-Vertragscheck bestand.

### 2026-12-21 – Schnellerer Scan des importierten Forge-Pakets (#339)

Der Release-Vorabcheck prüft Namen von Begleitdateien weiter auf Pfadkonflikte, ohne für jeden Eintrag einen vollständigen Pfad zu erzeugen. Bei 10.000 synthetischen Metadateien sank der Median von 55,73 auf 5,98 ms; Assembly-Liste und Konfliktmeldung waren gleich. Der statische Unity/Android-Vertragscheck bestand.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:45b6c25e44996a8a175d371243ca926751d95eaee8f21f72d3ae668c546ce4a1 -->

### 2026-12-21 – Weniger Verzeichniszugriffe im Release-Vorabcheck (#339)

Die Prüfung bündelt die Suche nach abweichend geschriebenen Treiberordnern je Elternordner. Bei 128 synthetischen Geschwisterordnern liest ein Quellscan den gemeinsamen Ordner zweimal statt 129-mal. Alle 99 Release-Vorabtests und der statische Unity/Android-Vertragscheck bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1fd3dbd6fb26e4d84e854f3f0ec7380fe652f139ad6fefacffc96aa6546e5083 -->

### 2026-12-21 – Quellordner im Release-Vorabcheck (#339)

Der Vorabcheck meldet jetzt abweichende Schreibweisen von `Tools` und `ForgeReleaseVerification` als Konflikt. Beide CLI-Gegenproben quittierten den Konflikt zuvor mit Erfolg; nach dem Fix brechen sie vor dem Staging ab. Alle 99 Tests der Release-Vorabprüfung bestanden auf tmpfs.

<!-- /coderabbit-ai-generated:v1 -->


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:04c715cde35ff38e9dfce4a09d102bb535a7a820041043010bb50789a2011f2f -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:9c8fe442adbbf90f84d0d0d83c95588c9a8b0ab8b3677cd5104399f339ed76a0 -->

### 2026-12-21 – Assets-Pfad im Release-Prüfprojekt (#339)

Die Vorabprüfung weist jetzt `assets` als Alias von `Assets` zurück. Der CLI-Test erhielt vorher einen Erfolgsbeleg; jetzt meldet er beide Pfade ohne Staging. 98 Tests der Vorabprüfung und der statische Unity/Android-Vertragscheck bestanden.

### 2026-12-21 – Pfadkollisionen im Release-Ziel (#339)

<!-- /coderabbit-ai-generated:v1 -->

Der Release-Vorabcheck weist anders geschriebene Datei- und Ordnerpfade im Staging-Ziel vor dem Kopieren ab. Zwei CLI-Gegenproben mit `editor` lieferten vorher einen Erfolgsbeleg; jetzt nennen sie beide Pfade und lassen das Ziel unverändert. Der Metadaten-Wiederholungstest und die statische Unity/Android-Prüfung bestanden.

### 2026-12-20 – Spielerfigur und Ausrüstung im privaten Unity-Profil

Der Adventurer trägt die Ausrüstung am neuen Skelett. Beim Zuschlagen drang Haut durch den Kragen, nach der Anpassung verschwanden die sechs getrennten Stellen im Vergleichsbild. Lokaler Stand `8229c2fe` mit 33.863 Core-Prüfungen und 25 bestandenen PlayMode-Tests. Android und Google Play stehen aus.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:9e5789d81ac5ff44fdc974522fb212219e70f115482df2a32355fae67bff605f -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:05d6c007465d295715a68f750e74458398a4c1f3c4c10fc22bd394c36846ebf6 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4ccf220788eb692ef4add000f4ac5916bd4836cf6e5ba6d3073794128f1e3678 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:52a21207ce8ba4008a947d40f075d9ddf54e09b39abc05059eba623de7565fa1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:908e68f904334eb1bd857c336c15e3f80819145158ffa35451055a0130c122b6 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:d44c65a23073c2adc2067a7bedad862ce4eccf9ecfc64e00abbe2d481ce12cd4 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c9d03a0505bbd89f8622438229030646822531c92847cafd0b06dec23d8f8458 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:32c43603bcdef766b6ccae0530757fd36308f1656f3779fccb31ec03cab7fafe -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:fda3ac08bc3ca55499a3a061528b33d924b3547a3297156b46194651435e99a0 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c94f3443974d30ed16c06dbc1aa0bf57361ab22f7493d9dab71d9d558ee4ba1c -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:8439f0b3955e39644edab77a35ff439ed615ae580053af03eddc862056459215 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0ffa681df9328123673a7ca09e59c56e21e37e5d78ff37c6d3cb0efb65a36369 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c3ab25c5d0ba25872437840dfc8d8ef36f403dbacd9c66d2b66524bc14512cc7 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:e3d3312617674fef60d608c069570f091a93f73d2ff5d1e69d187816bb7ba68d -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4148bf4da245063fbd950e443ceba7f6042a9e115138abc32154b629a19fac4c -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4c2e2f83d81fd2a7c8311518086fef54e7181a8e190dbf59506c0e7923857b8f -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:80702c123b7bf651e15cc55a0a8bfb89dbb7501611c993e14ca8e82544d65610 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:e481d08a4bd141dd98489311d36fc945c9d7a6c0c7e03a800ddce501367fd12f -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f92f3affb9556e000d5fca6690e9d1c22d98155a676a1e54c71de8bc10cbde61 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:85884d3509f10cf0678abb59c5a52f48ded905355de60b357296942936fbc733 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ff837d2e4088701669f9843518414ca816c5463b94aa17cc514a19f503f6cb43 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c96ace69a58e87e6604bbbad4e0fe3b7a8710fd9c07297dadee89bdf4e7bf96a -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:6b9bd884197a2a774acf497258336e5c85247c9b68e6d699c45a2287d64e5c75 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ece8e63c97cb4e43acc60f5737eeef94fceb7af7f83c01fd86dc17fd500864a3 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a0f7da3aa35d1f4588981288574ecf949d8063b8e7bd9552b2687ebed10ff605 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:e1aeed439b03d5137545faa01d4a918cce770747e3d95e48042cc3ceb25a102f -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1af2279fa365a66fece186bf67db0a0a2e7a8d7036788ac21788df86b636b67f -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:2964fc9c9b1cd16aecdab4e9ac235e79e4ac71e87e6cda76ad0ea1e7f2591f1a -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3a3b8d07a83ac6c99b45574a575913dff1f313997663356563e971d7f5379366 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ca65825e20d3633913af8e6d0875139477167f17b27da0edc4edcf05826d82b0 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f0ec7f865505bf7c1e966812330b051a43607a48a346637ab347291173b194fd -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a75b4fd749e310c32195a4d268b4575339a81a4b940427082a3f62274935726c -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:8de21ba42590dd0fa9783200e6f93b113d1e9eecf4f57a1b2d3060fc7de233dc -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4a0c52e7b037806d79f3a046fb38b14ef83761efe3e4e9a4b896c1f08e88f4d3 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:df03e0c151064d0fc3935f7c4e588cc6aae93f0e00af9e462291d7751e61745d -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:83786d65f52e180fd1608f31decab7d561a8bf43d6bce77955d3de685b135900 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:af6f69e4095aa17cf0b56b2846309a2aad4452f5716f9b873271e9d586d25982 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:38c58bc6c9ced87ded1805ba5a356ae4309b8e3022b1e4f96a5f866589f13d06 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:515449f13e9628654c0de0ea361559c20976961c749c83dd347039fdae3857bb -->

### 2026-12-21 – WorldForge prüft Bytebereiche eingebetteter glTF-Bilder

Sieben ungültige Bildbereiche führten fälschlich zu `ready`. Der Worker markiert diese Aufträge jetzt als `failed` und veröffentlicht nichts; 11 Warteschlangentests bestehen. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-embedded-image-bytes-20261221).

### 2026-12-21 – WorldForge meldet die JSON-Tiefengrenze bei glTF

<!-- /coderabbit-ai-generated:v1 -->

WorldForge behandelt einen zu tief verschachtelten glTF-Export als Auftragsfehler. Die Gegenprobe brach vorher mit `RecursionError` ab; alle 11 Warteschlangentests bestehen. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-json-depth-20261221).

### 2026-12-21 – WorldForge meldet fehlende glTF-Pufferdateien

<!-- /coderabbit-ai-generated:v1 -->

Ein fehlender oder auf null gesetzter Puffer-URI führt jetzt zu einem klaren Auftragsfehler. Beide Gegenproben waren vorher rot; danach bestanden alle elf Warteschlangentests. Eingebettete Bilder bleiben zulässig. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-buffer-uri-20261221).

### 2026-12-21 – WorldForge isoliert Exporte mit ungültiger glTF-Struktur

<!-- /coderabbit-ai-generated:v1 -->

Der Export-Worker behandelt falsche JSON-Typen in glTF-Metadaten als Auftragsfehler, ohne die Warteschlange abzubrechen. Fünf Gegenproben warfen vorher unbehandelte Ausnahmen; danach bestanden alle elf Warteschlangentests. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-gltf-structure-20261221).

### 2026-12-21 – WorldForge setzt unterbrochene Exporte trotz beschädigter Ausgabe fort

Der Worker archiviert beschädigte Ausgaben und nutzt die nach einem Abbruch noch vorhandene Quelle erneut. Auf der Basis blieb der Auftrag beschädigt; nach dem Fix sind alle 10 Warteschlangentests grün. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-worker-recovery-20261221).

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-21 – WorldForge erkennt verwaiste Exportpfade

<!-- /coderabbit-ai-generated:v1 -->

Ein verwaister Link am Ergebnispfad wird als `damaged` gemeldet und bei erneuter Einreichung unter `damaged/` aufbewahrt. Der neue Regressionstest zeigte vorher beide Fehler; danach bestanden alle neun Warteschlangentests. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-21--worldforge-erkennt-verwaiste-exportpfade).

### 2026-12-21 – WorldForge meldet ungültige Exportverzeichnisse

WorldForge meldet Exporte mit einem verlinkten Ordner, einem defekten Link oder einer benannten Pipe als `damaged`. Auf der Basis meldeten alle drei Gegenproben fälschlich `ready`; mit dem Fix bestehen alle acht Warteschlangentests. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-21--worldforge-meldet-ungültige-exportverzeichnisse).

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-20 – Editor-Assembly im Memory-Forge-Release-Import (#339)


<!-- /coderabbit-ai-generated:v1 -->

Die Release-Vorbereitung lässt die importierte Editor-Assembly nur mit der Plattformliste `["Editor"]` zu. Drei CLI-Gegenproben (fehlende oder leere Liste, Editor plus Android) meldeten auf der Basis fälschlich Erfolg; der Fix verweigert Staging und Beleg. Der statische Unity/Android-Vertragscheck bestand.

### 2026-12-20 – Belegprüfung bei unveränderten Release-Prüfdateien

<!-- /coderabbit-ai-generated:v1 -->

Beim Wiederverwenden aller Release-Prüfdateien läuft jetzt dieselbe Abschlussprüfung wie beim Kopieren. Drei Gegenproben scheiterten auf der Basis; danach bestanden alle 27 Staging-Tests. Unveränderte Dateien behalten Inode und Änderungszeit.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:82de14bb078255244d9cada872d8aa71f77f558f0ec844e71a3eec022b045c46 -->

### 2026-12-21 – Tastaturfokus in der Filmchronik (#776)

Der Film sperrt die Bedienelemente des Questmenüs und stellt nach dem Schließen die vorherige Auswahl wieder her. Der PlayMode-Test in [#782](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/782) deckt Submit, Navigation und Fokusrückgabe ab. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#film-keyboard-focus-20261221).

### 2026-12-20 – Checkout-Änderungen während der Release-Prüfung

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

Die Release-Vorbereitung überprüft die Checkout-Quellen nach dem Kopieren erneut. Bei Abweichungen gibt sie keinen Beleg aus und nimmt nur ihre neuen Dateien zurück. Alle drei Gegenproben waren auf der Basis rot; nach dem Fix bestanden 26 Staging-Tests.

### 2026-12-20 – Speicherbedarf beim Hashen der Release-Prüfdateien

<!-- /coderabbit-ai-generated:v1 -->

Die Release-Verifikation berechnet SHA-256 jetzt aus 256-KiB-Blöcken. Eine synthetische 64-MiB-Datei ergab unter Python 3.14.4 vor und nach der Änderung dieselbe Prüfsumme; der mit tracemalloc gemessene Spitzenwert sank von 67.109.106 auf 656.434 Bytes.

### 2026-12-20 – Verlinkte Quelldateien bei der Release-Prüfung

<!-- /coderabbit-ai-generated:v1 -->

Die Release-Vorbereitung bricht mit Pfadangabe ab, wenn eine Compile-Quelldatei im Checkout ein symbolischer Link ist. Die Gegenprobe akzeptierte den Link vorher; nach der Korrektur bestanden alle 16 Vorbereitungstests.

### 2026-12-20 – Verlinkte Pfade bei der Release-Prüfung

<!-- /coderabbit-ai-generated:v1 -->

Die Vorbereitung der isolierten Unity-Prüfung weist symbolische Links auf ihren Zielpfaden vor dem Kopieren zurück. Der Regressionstest zeigte vier Fälle, in denen die Basis den Link akzeptierte.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-20 – Fehlende Quellen für die Release-Prüfung

Die Vorbereitung meldete bei fehlenden Prüfquellen Erfolg mit leerem JSON-Beleg. Sie bricht jetzt vor dem Kopieren mit Pfadangabe ab. Der CLI-Regressionstest deckt einen fehlenden und einen nur mit Dokumentation gefüllten Quellordner ab.

### 2026-12-20 – Ordner anstelle einer Release-Prüfquelle

<!-- /coderabbit-ai-generated:v1 -->

Ein Ordner anstelle einer erwarteten Prüfquelle wird vor dem Kopieren mit Pfadangabe gemeldet. Der Regressionstest deckt den Fehler und die unveränderten Inhalte des Ordners ab.

### 2026-12-20 – Blockierte Ordner im Release-Prüfprojekt

Eine Datei anstelle eines Zielordners ließ vier Prüfquellen zurück, bevor die Vorbereitung abbrach. Die Vorabprüfung meldet den blockierten Ordner, bevor sie etwas kopiert. Regression in einem temporären Projekt.


<!-- /coderabbit-ai-generated:v1 -->
### 2026-12-20 – Unveränderte Quellen im Release-Prüfprojekt

<!-- /coderabbit-ai-generated:v1 -->

Wiederholte Vorbereitung lässt bereits identische Quelldateien unangetastet und meldet dieselben Prüfsummen. Der Regressionstest zeigte vorher geänderte Zeitstempel.

### 2026-12-20 – Saubere Quellen im isolierten Release-Prüfprojekt

<!-- /coderabbit-ai-generated:v1 -->

Die Vorbereitung meldet veraltete C#-Dateien und Assembly-Definitionen oder -Verweise vor dem Kopieren. Drei Regressionen waren vorher rot und sind jetzt grün; ein erneuter Lauf erhält Unity-Metadaten und Prüfbeleg.

### 2026-12-20 – Zusätzliche Metadaten im regionalen Kameravergleich (#312)

<!-- /coderabbit-ai-generated:v1 -->

Zwei Kopien derselben Aufnahme konnten trotz identischer Pflichtfelder einen Bericht erzeugen, wenn ein Manifest ein Zusatzfeld enthielt. Die Duplikaterkennung verwendet jetzt nur die Pflichtfelder; NUnit bindet weiterhin die vollständigen Manifestbytes. Die neue Gegenprobe war vor dem Fix rot; danach bestanden 56 Offline-Tests.

### 2026-12-20 – Umformatierte Duplikate im regionalen Kameravergleich (#312)

<!-- /coderabbit-ai-generated:v1 -->

Zwei Kopien derselben Aufnahme konnten mit unterschiedlich formatiertem Manifest einen Bericht erzeugen. Der Vergleich erkennt jetzt identischen JSON-Inhalt und bindet die ursprünglichen Manifestbytes weiterhin an das NUnit-Ergebnis. Die synthetische Gegenprobe war vor dem Fix rot; danach bestanden alle 55 Offline-Tests.

### 2026-12-19 – Doppelte Manifestfelder im regionalen Kameravergleich (#312)

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c3d1831e132b702257125c9472fab5111718cadcc58f5f56f183b63490552afa -->

Der Offline-Kameravergleich lehnt doppelte JSON-Felder auf allen Ebenen ab. Zwei widersprüchliche, ans Test-XML gebundene Gegenproben erzeugten vorher einen Bericht; jetzt bestehen alle 13 Offline-Vergleichstests.

### 2026-12-19 – Eindeutige Belegzeile pro Kameraregion (#312)

Zwei Gegenproben für wiederholte oder widersprüchliche Belegzeilen derselben Region erzeugten bisher einen Bericht. Der Offline-Vergleich verlangt jetzt genau eine passende Zeile pro Region. Alle 21 Offline-Tests bestanden, einschließlich eines Testfalls mit Belegen für mehrere Regionen und Diagnoseausgabe.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – RGB24 im regionalen Kameravergleich (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der Offline-Vergleich prüft die Farbtiefe im PNG-Header. Ein gültiges RGB-PNG mit 16 Bit pro Kanal erzeugte vorher fälschlich einen Bericht; nach dem Fix bestanden alle 12 Offline-Vergleichstests.

### 2026-12-19 – PNG-Prüfsummen im regionalen Kameravergleich (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der Kameravergleich weist PNGs mit beschädigten Bilddaten-Prüfsummen ab. Der Regressionstest reproduzierte einen fälschlich erzeugten Bericht; alle 11 Offline-Vergleichstests bestanden nach der Korrektur.

### 2026-12-19 – Positionsdaten im regionalen Kameravergleich (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der Offline-Vergleich akzeptierte ungültige Fokus- und Kamerawerte, wenn beide Aufnahmen dieselben Werte hatten. Jetzt verlangt er endliche Zahlen. Sechs Gegenproben waren vor dem Fix rot; danach bestanden alle neun Vergleichstests mit synthetischen Aufnahmen.

### 2026-12-19 – Widersprüchliche ZIP-Kopfdaten im APK-Prüfbeleg (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der APK-Prüfer weist einen falschen lokalen CRC-Wert und ein widersprüchliches Data-Descriptor-Bit ab. Drei Gegenproben waren vor dem Fix rot und sind danach grün. Gültige Archive mit und ohne Data Descriptor erhalten weiterhin einen Beleg.

### 2026-12-19 – Zeichensatz für Unity-Paketnamen (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der statische Vorabcheck akzeptierte sechs Paketnamen mit unzulässigen Zeichen. Er prüft jetzt den von Unity dokumentierten Zeichensatz. Die Gegenprobe war vor dem Fix für alle sechs Varianten rot; gültige lokale und Git-Referenzen bleiben erlaubt.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – Leere Paketnamen im Unity-Vorabcheck (#312)

Zwei Gegenproben auf `d120e7be3cf22433064bfbd08408a69150c4b441` zeigten, dass leere Paketnamen und Namen nur aus Leerraum bestanden. Der statische Vorabcheck weist beide jetzt ab; das Projektmanifest besteht weiterhin.

### 2026-12-19 – ZIP-Eintragsnamen im Android-Prüfbeleg (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der APK-Prüfer weist ZIP-Einträge mit einem NUL-Zeichen im Originalnamen ab, bevor er Pflichtdateien zählt. Die Gegenprobe erzeugte auf der Basis einen Beleg; nach dem Fix wird sie abgewiesen. Alle 53 Vertragstests und der statische Projektcheck bestanden.

### 2026-12-19 – YAML-Dokumentgrenzen im Unity-Vorabcheck (#312)

Drei fehlerhafte Workflow-Dateien mit zusätzlichen YAML-Dokumenten oder Inhalt nach dem Dokumentende bestanden den statischen Vorabcheck auf der Basis. Der Check weist sie jetzt zurück und akzeptiert weiterhin den Projektworkflow sowie ein einzelnes Dokument mit expliziten Markern.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – Doppelte Ereignisse im Unity-Vorabcheck (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der statische Unity-Vorabcheck lehnt doppelte direkte Ereignisschlüssel ab. Drei Schreibweisen von `workflow_dispatch` wurden auf der Basis akzeptiert und werden jetzt erkannt. Alle 51 Vertragstests und der statische Projektcheck bestanden.

### 2026-12-19 – Tab-Einrückung im Unity-Vorabcheck (#312)

Der statische Check akzeptierte zwei ungültig eingerückte PlayMode-Ereignisblöcke mit Tabs. Beide Gegenproben sind jetzt grün. Der Projektcheck und 333 Preflight-Tests bestanden; ein Test wurde übersprungen.

### 2026-12-19 – Einrückung im Unity-Vorabcheck (#312)

Zwei fehlerhaft eingerückte PlayMode-Ereignisblöcke bestanden den statischen Preflight auf der Basis fälschlich. Der Check weist eine Ausrückung zwischen Ereignis- und oberster Ebene ab; der vorhandene Workflow besteht weiterhin.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – PR-Filter im Unity-Vorabcheck (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der statische Vorabcheck verlangt einen PlayMode-PR-Trigger ohne Ereignisfilter. Drei Gegenproben mit Branch-, Pfad- und Aktivitätsfiltern wurden zuvor fälschlich akzeptiert; alle 46 Vertragstests und der Projektcheck bestehen nach der Korrektur. Die erlaubte Entscheidung, Unity bei irrelevanten Änderungen zu überspringen, bleibt beim Klassifikator des Basisbranches.

### 2026-12-19 – Doppelte Trigger-Schlüssel im Unity-Vorabcheck (#312)

Der statische Unity-Vorabcheck verlangt genau einen `on`-Schlüssel und darin genau einen direkten `pull_request`-Eintrag. Drei doppelte Schlüsselkonfigurationen wurden auf der Basis akzeptiert; der korrigierte Check weist sie zurück. Die unveränderte Projektkonfiguration besteht.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – PR-Trigger im Unity-Vorabcheck (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der statische Unity-Vorabcheck prüft den PR-Trigger im Ereignisblock. Zwei Gegenproben reproduzierten den falsch grünen Befund im Skript bzw. in den Eingaben eines anderen Events. Der vorhandene Workflow besteht den Projektcheck.

### 2026-12-19 – Editor-Revision im Unity-Vorabcheck (#312)

Der statische Vorabcheck verlangt die seit der Unity-6-Migration festgelegte Editor-Revision. Fünf fehlerhafte Projektdateien ergaben zuvor PASS; danach meldet die CLI Exit 1. Alle 42 Vertragstests und der statische Projektcheck bestanden.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a625dc5d44177899d9c5ffcd8593829a69459d0e1fff9885faeaf264abd4699e -->

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – Leere Unity-Pflichtdateien im Vorabcheck (#312)

Basis: `8d08db0b9d288145be09a4d598245cf1362e1432`. Ein synthetisches Unity-Projekt mit leerer Simulation, Runtime-Datei aus Leerraum und Boot-Testdatei mit nur BOM und Zeilenumbruch meldete fälschlich PASS. Der CLI-Regressionstest bestätigt jetzt Exit 1 mit allen drei Pfaden; alle 41 Vertragstests bestanden unter Python 3.14.4. Die Director-Fachbereiche Tests & Debugging sowie Android & Release enthielten sich. Kein Unity-Build oder Gerätetest. Das private Evidenz-Logbuch verweigert den Zugriff (HTTP 403); diesen Nachtrag bei autorisiertem Zugriff mit PR-, CI- und Merge-Belegen übernehmen.

### 2026-12-19 – ZIP-Lesefehler im APK-Beleg (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der statische APK-Beleg nennt bei ZIP-Lesefehlern jetzt den betroffenen Eintrag. Eine beschädigte Testdatei lieferte zuvor nur „Invalid data stream“; die Gegenprobe liefert Exit 1 mit ZIP-Pfad und ohne Beleg.

### 2026-12-18 – Lesefehler im Unity-Vorabcheck (#312)


<!-- /coderabbit-ai-generated:v1 -->
Der Vorabcheck meldet jetzt nicht lesbare Pflichtdateien mit ihrem Projektpfad. Der Regressionstest war auf der Basis rot; danach bestanden beide Fehlerfälle, der Vorabcheck der Arbeitskopie und der CLI-Test mit entzogenen Leserechten.

### 2026-12-18 – Verschachtelung im Unity-Paketmanifest (#312)

Der Preflight meldet ein überschrittenes JSON-Decoder-Limit als ungültiges Paketmanifest. Der CLI-Test auf Basis `990382d50484b9e95ebde09129904c7a8719455b` zeigte zuvor einen Traceback; danach gab der Check seine Standarddiagnose aus (Exit 1, leeres stderr). Kein Unity- oder Gerätelauf.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-18 – Unicode im Unity-Paketmanifest (#312)

<!-- /coderabbit-ai-generated:v1 -->

Zwei ungültige Unicode-Escapes bestanden den statischen Vorabcheck. Der Check lehnt jetzt alleinstehende Surrogate in Schlüsseln und Werten ab; ein gültiges Paar sowie ein wörtlicher Escape bleiben zulässig.

<!-- coderabbit-ai-generated-section:v1:5a2316750132e03154adf54c0bb622001daa01f3386d18fd67310fa5374382f6 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:912b1bf0ea95bdda6087a3d0b2890d75a48413aa09cd13a7055e00d38de40f78 -->

<!-- coderabbit-ai-generated-section:v1:3a3b8737e7e794d97eeffc3e72f6cb103d266e8321ece322a5210ecaab95f041 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:045defba4641201c648fbbfa0e761f4465a02c1aa72046e4a80da50400959826 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:31a7d3ddc7015ce56476d5d697feb632d2d59a9222b9bcd79c19b4b028628972 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b0613f3ac8a01cc447ebb5642fe2719b9f764e1120624a1b78e59b4afbb01465 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b034f2d59d1c7e92382ddc95546f0b1da2817b342061508012208c7e3f3d68d9 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:d0aa2d102153c9483878063a864208eb1498211854495aec32ce78626f6b942f -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:6adf65b3378ef0a8960b44a1de526fc1430c195b982d4245553e5e028afa875c -->

### 2026-12-18 – Ausgetauschte APK bei der Belegerstellung (#312)

- ZIP-Prüfung und Prüfsumme lesen dieselbe APK-Datei. Ersetzt ein Build den Pfad während der Prüfung, wird kein Beleg erzeugt. Der synthetische Regressionstest war vorher rot; danach waren alle 19 Tests des statischen Vertragsmoduls grün.

### 2026-12-18 – Speicherbedarf beim Android-APK-Beleg (#312)

<!-- /coderabbit-ai-generated:v1 -->

- Die APK-Prüfsumme wird blockweise berechnet. Der Regressionstest mit einer synthetischen 12-MiB-Datei misst rund 12,0 MiB vor und 2,2 MiB nach der Änderung (Python-Allokationen); Prüfsumme und Größe stimmen weiterhin.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-18 – Doppelte ZIP-Einträge im Android-APK-Beleg (#312)

- Zwei gleichnamige Manifest-Einträge erzeugten vor dem Fix einen APK-Beleg. Die statische Prüfung weist doppelte ZIP-Pfade jetzt ab; alle sieben APK-Belegtests bestanden. Die lokalen Director-Fachbereiche Android & Release sowie Tests & Debugging enthielten sich.

### 2026-12-18 – Laufkennung im Android-APK-Beleg (#312)

<!-- /coderabbit-ai-generated:v1 -->

- Der APK-Beleg verlangt jetzt wie der Szenennachweis eine positive ASCII-Laufkennung. Vier zuvor akzeptierte Eingaben reproduzierten die Lücke im Regressionstest; eine gültige ID bleibt im Beleg erhalten.

### 2026-12-18 – Laufkennung im PlayMode-Szenennachweis (#312)

<!-- /coderabbit-ai-generated:v1 -->

- Fehlende oder ungültige GitHub-Lauf- und Versuch IDs führen zu einem Fehlerbericht. 14 zuvor rote Fälle sind grün; ein gültiger Wiederholungslauf bleibt verifiziert.

### 2026-12-18 – Ungültige Unicode-Zeichen in Play-API-Antworten (#312)

<!-- /coderabbit-ai-generated:v1 -->

- Der Edit-Readback meldet einzelne Surrogatzeichen in JSON-Schlüsseln und Werten als Fehler. Vier rote Gegenproben sind grün; gültige Unicode-Paare bleiben lesbar.

### 2026-12-18 – Ungültige Kodierung in archivierten Play-Belegen (#312)

<!-- /coderabbit-ai-generated:v1 -->

- Build- und Publisher-Belege mit ungültigen Unicode-Bytes werden abgewiesen. Zwei Regressionen reproduzierten falsche Erfolgsbelege auf der Ausgangsrevision; die Kodierungen gültiger Belege bleiben lesbar.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-18 – HTTP 202 im Play-Readback (#312)

- Der Play-Readback weist HTTP 202 für Bundle und internen Track ab: Eine noch nicht abgeschlossene Anfrage kann keinen Erfolgsbeleg liefern. Beide Regressionen waren vorher rot und bestehen jetzt mit simuliertem Transport.

### 2026-12-18 – Ungültiger PEM-Schlüssel im Play-Readback (#312)

<!-- /coderabbit-ai-generated:v1 -->

- Fehler beim Einlesen des Signaturschlüssels nutzen die vorhandene Auth-Diagnose ohne Bibliotheksdetails. Der Regressionstest sowie die Gegenprobe mit Google Auth und simuliertem Transport bestätigen den Abbruch vor dem ersten Lesezugriff; ein gültiger Schlüssel erlaubt weiterhin beide Lesezugriffe.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:833023edff38b94e12cdf55eebb3d1ba262828811ed5330b96a9b385b518fef0 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:27b344b227e618e8b92cd222c9822e6500dfe2610e5bb1f55b0c05c42cea65de -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a9eeb5aa2fa6ebda705c17fd07810158f8648bd2ba82c3717e07a6a7411997d6 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:aa0b55b706bfeee8148c95065ecbd1aa5ed8c8a2fbab7dcc3ea6eea2bca5a6be -->

### 2026-12-18 – Mehrdeutiges Dienstkonto-JSON im Play-Readback (#312)

<!-- /coderabbit-ai-generated:v1 -->

- Doppelte Felder und ungültige JSON-Konstanten werden vor der ersten Play-Anfrage abgewiesen. Zwei Gegenproben gaben vorher einen Erfolgsbeleg aus; jetzt bestehen alle 41 Readback-Tests.

### 2026-12-18 – Dienstkonto-JSON mit falschem Wurzeltyp im Play-Readback (#312)

<!-- /coderabbit-ai-generated:v1 -->

- Der Play-Readback prüft den JSON-Wurzeltyp vor der Übergabe an Google Auth. Fünf zuvor rote Fälle liefern jetzt eine klare Diagnose ohne Traceback; ein gültiges synthetisches Dienstkonto durchläuft mit echtem Google Auth und simuliertem Transport weiterhin beide Lesezugriffe.

### 2026-12-18 – Widersprüchliche Bundle-Prüfsummen im Play-Readback (#312)

<!-- /coderabbit-ai-generated:v1 -->

- Zwei rote Gegenproben meldeten trotz widersprüchlicher Prüfsummen Erfolg. Nach dem Fix brechen beide vor der Track-Abfrage ab; identische Prüfsummen bleiben gültig. Alle 40 Readback-Tests bestanden.

### 2026-12-18 – Fehlerhaftes Dienstkonto-JSON im Play-Readback (#312)

<!-- /coderabbit-ai-generated:v1 -->

- Ungültiges Dienstkonto-JSON erhält eine klare Meldung zu `GOOGLE_APPLICATION_CREDENTIALS`. Drei Gegenproben waren vor dem Fix rot; danach Exit 1 ohne Pfad, Traceback oder Play-Anfrage.

<!-- coderabbit-ai-generated-section:v1:83b2d03b9a25c7fd1109e7affecc79b92d8591873ef4eedb36d26defe2a7c08a -->

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-18 – Nicht lesbare Dienstkontodatei im Play-Readback (#312)

- Der Edit-Readback meldet eine nicht lesbare Datei für `GOOGLE_APPLICATION_CREDENTIALS` ohne lokalen Pfad. Beide Gegenproben schlugen vor dem Fix fehl; danach bestanden alle 37 Readback-Tests.

<!-- coderabbit-ai-generated-section:v1:7729a4bb13ad9f3f28872cd06e738140ad57292f91d6d71b0cf8fbfa677e2481 -->

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-18 – Nicht lesbare Eingaben im Play-Readback (#312)

- Der Readback benennt nicht lesbare Eingaben und den Grund ohne lokalen Pfad. Sechs Gegenproben waren rot; nach dem Fix bestanden alle 36 Readback-Tests.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Quelle ungültiger JSON-Daten im Play-Readback (#312)

- Der Readback benennt den fehlerhaften Beleg oder Play-Abruf und erhält die JSON-Diagnose. Vier Gegenproben waren vorher rot; alle 35 Readback-Tests sind grün.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Ungültige Build-Prüfsummen im Play-Readback (#312)

- Der Readback prüft das Format der Build-Prüfsumme vor dem Zugriff auf das AAB. Sechs Gegenproben meldeten zuvor einen Dateifehler; jetzt benennen sie das fehlerhafte Feld. Alle 33 Readback-Tests bestanden.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Unvollständige Play-Build-Belege (#312)

- Das Readback benennt fehlende Felder und nicht als Objekt gespeicherte Abschnitte im Build-Beleg. Ein fehlender Bundle-Hash wird vor dem Lesen des AAB gemeldet. 13 Gegenproben waren vor dem Fix rot; danach bestanden alle 32 Readback-Tests.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Unvollständige Play-Publisher-Belege (#312)

- Fehlende Identitätsfelder und JSON ohne Objekt liefern die bestehende Belegdiagnose. Sieben Gegenproben waren vor dem Fix rot; danach bestanden alle 29 Play-Readback-Tests.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Ungültiger Status im Play-Readback (#312)

- Bei fehlendem Status, einer Liste oder einem Objekt liefert der Publisher-Beleg jetzt eine Belegdiagnose. Vier Gegenproben waren rot; nach der Korrektur bestanden alle 27 Readback-Tests.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Fehlende Dienstkonto-Konfiguration im Play-Readback (#312)

- Der Edit-Readback erklärt, wie `GOOGLE_APPLICATION_CREDENTIALS` gesetzt wird, wenn die Variable fehlt oder leer ist. Beide Gegenproben waren vor dem Fix rot; danach bestanden alle 25 Readback-Tests.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Fehlende Bibliotheken im Play-Readback (#312)

- Der Play-Readback nennt bei fehlenden Bibliotheken für `--edit-id` die Voraussetzungen. Die Regression war mit Traceback rot; danach bestanden alle 24 Readback-Tests, einschließlich Offline-Beleg ohne Bibliotheken.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Tief verschachteltes JSON im Play-Readback (#312)

- Der Play-Readback meldet Rekursionsfehler des JSON-Decoders ohne Traceback oder Erfolgsnachweis. Unter Python 3.11 waren alle vier Eingabepfade vor dem Fix rot; danach bestanden alle 23 Readback-Tests.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Netzwerkfehler im Play-Readback (#312)

- Der Play-Readback nennt bei Verbindungsfehlern nur den betroffenen Schritt. Zwei rote Gegenproben für offengelegte Edit-URLs sind grün; alle 21 Readback-Tests bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:54d9638e6bae4c761fb72133d2729a9137b3330de11b04b6470a54133730f7e3 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:6a35f49899f9d45a40935cc78cdd516fbdb21e33701ffe78cdb144274d00a8c9 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b1414257271e22ecfd9f02d0be332c7da9a533e24f05ad5505d466539ff5337a -->

### 2026-12-18 – Authentifizierungsfehler im Play-Readback (#312)

- Die CLI meldet Google-Auth-Fehler ohne Traceback und ohne Erfolgsnachweis. Drei Gegenproben reproduzierten den Fehler; alle 18 Readback-Tests bestanden.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-18 – Ungültige JSON-Zahlen im Play-Readback

- Play-Readback weist ungültige JSON-Zahlen in archivierten Belegen und Edit-Antworten ab. Zwölf Gegenproben reproduzierten zuvor falsche Erfolgsnachweise; alle 17 gezielten Tests bestanden.

### 2026-12-18 – Doppelte Felder in Play-Antworten

- Der Edit-Readback weist widersprüchliche JSON-Antworten zurück. Zwei Gegenproben waren vor dem Fix rot; alle 15 Readback-Tests bestanden.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Doppelte JSON-Felder im Play-Readback

- Archivierte Build- und Publisher-Belege mit mehrfach vergebenen JSON-Feldern werden ohne Nachweis abgewiesen. Zwei Gegenproben reproduzierten den Fehler; alle 14 gezielten Tests bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f6d012aa8f66e8b172ee9790b6bd8811563206890d508664aaa74026cbae0122 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5931c0df7900873d15891c065ee688adf83c7e7b88bff3dc1b9ca1582d30bc33 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:69a195ceead1f8b8abbda59162d5be64c0ecb9fd6ef48301de4a28a059303ddc -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:9628f8572a6354d5e4d96fff0a373559c2d06dfe4a89b2d9618af66ef3ec7893 -->

### 2026-12-18 – Fehlerstruktur im Play-Readback

- Der Play-Readback meldet ungültige JSON-Antwortstrukturen mit einer Fehlermeldung, ohne einen Nachweis auszugeben. Acht rote Gegenproben sind grün; 13 gezielte Tests bestanden.

### 2026-12-18 – Fehlerhafte Bundle-Einträge im Play-Readback

<!-- /coderabbit-ai-generated:v1 -->

- Fehlerhafte Bundle-Zeilen vor dem gesuchten AAB brachen den Readback ab. Drei rote Gegenproben sind jetzt grün; Prüfsumme und Version müssen weiterhin in derselben Zeile stehen.

### 2026-12-18 – Ungültige Release-Einträge im Play-Readback

<!-- /coderabbit-ai-generated:v1 -->

- Ein ungültiger Eintrag blockierte einen gültigen Nachweis im selben internen Track. Der Readback überspringt jetzt Einträge ohne gültigen Status oder Objektstruktur; die exakte Versionsprüfung bleibt unverändert. Vier rote Gegenproben, danach zehn Readback-Tests und 252 Preflights mit einem bestehenden Skip.

### 2026-12-18 – Vollständige Versionsliste im Play-Readback

- Sechs ungültige Listen bestätigten zuvor die Zielversion; der Readback prüft jetzt jeden Versionscode. Eine gültige Liste mit beibehaltener älterer Version bleibt zulässig. Die acht Readback-Tests bestätigen auch, dass der nachgestellte Transport nur zwei GET-Aufrufe ausführt.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:fa86175ffeea30d23b178ef76327e59f8877c5a02335296a017e41bd1ea4d2cd -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:22a4ce33daf4981ba0c64a4494586a06de1fe9276c90e57eaae82b5534743be2 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:776613a5637d1714acd60b8827e58c616b65ae693b1a4e73f4ed29a12e28b75f -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b4421a5f1f01b7693d46bc9cd26144081a14ba001f9db0fc61e027573aca2dcd -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c85cd701a7458e3cc9c45873f244c5d6bf0c54bd6ac9370c74bdacd6cd6048cd -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a9bc44752121fcfcfa6ef506657a8469faeef8dfdd38892dac8581cfb3b8aef9 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f1c4f9be3c63e2d3c05ee760b45a0e5248382f63ed2e04a9c4555d84dc851fbb -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a0c80075c6b1add9cc7a013ea89ce9e64c8e70673ef3a2a44df7051d11637963 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:e10030827dd5bb9fbf1b3109c54a6e051dacc6025b3af5cd1e3d54771292dac3 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a1337442a3296566774163a76a2dd0ad460c60c90152b87529748e2c971e40f8 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:41c56c5a9c5840fc1236cc5346e96cbf4408bcd179b00a7799a083ee112348fe -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:32258e8f61f11284954da2040ddb871148e718422ce19b6ed6535d9ffcd064f0 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b791d8ae0b95748226ef2dbf3dad37cb3f12e14af7ea8044be472d82bc1a63d8 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:279b560dca6afbd177d6d6ed22a463f752eb66b0c28492b7d098f1139d2836a5 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:240a0bff18db9591d6470761af3bedd6eba74a5d928f3432e89e1ddddf9806bf -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:8709203bb980c78419ad0978f8380cd46cb458aa951c85e8e485bee1f24c4fc4 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1c2fa609543256fd1195911a694ed11c9033521a6065b328fff6b6c8a0eccbd2 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ab56946255fbd9884087cb6827f1dabe962c6f253ce61d1852b8c5ca4003ee58 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:707d751e5d1b4e0328268174d31533bc4686338f72f1bdfeb907e937a1473000 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:6a6b45a756d6958a5c017bbc60dc9c7af8565b42a18e3b5fce7db696291c87f5 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1fde904d71525a123ea868253d9b2235cdb5b7377450f22ffe12f7ce6b382953 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f645ef81089730b7ad273755d4f63ae8359b250804469b6d86fbe99bb4f83c94 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ce2205cdbae1cb85b8f79ca03ecc1bcf37db14a33b912852c63136a7f7b2f677 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1e52a1d0636b637d5f15c3a58fc187a4ebbbb26ece7c7cd770e1e2b1cc419991 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:849be68773a318c9fab7a83823673bc4b8fbee090568341f1b5c88aa361931e0 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b242158e5cd8d474b40d008eef0066a462915cf4839a11cdbf51f280d3992a34 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:add19b1749042a797b14277f0cf644c505a0bea552d7cdff5ab7c50441f69916 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ef9d5b1cf7cb62fcbc09348b1d0713b7bddf36fa0106ec02c1d50ad3bf031c34 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:80c301778aadc2864fff64dc604b65b5dc379d938e65b3d3750770f94382cd73 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0a5c215360aab455668c3eb9d2937f8510b0828519cb0774873a9cf7ea2571e6 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0dd52f9843ab78cefe4601710318e0738c70729e962eee81953a71fd497011ff -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b57f60d1a363f5d64b1b7a930157f6f070f209878123861c80bbf174f6568c06 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:793b2fdf4a178f256264b62b99ad8d378ad643fafcbe22d080942b11c22b05fb -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:54e4df3a555a42033e1033992aca8b0aaa0bf4c5f9b02536c134c9260c7264b3 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:23841378c14f7439ef660c58dcb078c427429d4ecc78adc6b152d4679d178594 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:eb7490e37421dcc2dc0bf5f701101bdc7c978e6105807ae4cac6b4ce7af23f05 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:09f2cd17ac1d2f4972eca631b8e72704485137a7035e11b78830ea8a56bd21ad -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5ce5a27536cde7647c65c0a6206bb000bf4afd05bfaf244ec92ed7a420301e8e -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:2f8dc49b347722d127759d2afb1155df8a86e7e4bcb8e230a0df109cddb94234 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f3749d6435a3072b42183527e3eea526b7b0b856b07e6e1db6fba04bb0a04742 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:742fbb1bdaf27c3c8c1338a212e176158d1b381f9eadd71fead26eb87663dd5d -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:248a7d8b0a377ba9ba7e8532d6055f45a8056d56b059a630f7f911833b22d186 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c7af212123b1ba07b1ac9a100149861aa33740c5b355aa919d5ab8d894ab581a -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b3001186babb15495f81678a12f0d7bdf3a106afaa461148575eb3b5e30f0b16 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:42cd181b0af11582551624b45002bbf3f447e2ff1e97539f1c04ed8e7c576e8f -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:8e9571a4a74493056d6e2532ff043a27b5ff0d8f73c3dde5004778a728c19ad2 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:8c662bb45b7a12b3399afd2fbac9ca4e7040b24ab58ef148d598772ce8454022 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:dcfbd4e406edb6bc63b99985c39598916eb2f9e14acb5cc8fc4b9e4c0e230db9 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3444447223c25436a522af89bf20922f55df0106e950d5d2edcef03b036cf95a -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0ebbb81169f4d4510e959eb7c71eff335f5d4aeb2d931a9eb7da8a8fa5fe144c -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ac37f836218f7d30edc5c6a646b1971a163271ed8d31fef5f4cfe050d8896157 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f1b095b9d57bb4e86147c522b4eb5be2607df52da2856b708d45bd22cbba0acc -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0c60df9dcffca3aae8ce1d195eacaa2ce3f65192862222fe75c0f0b577eb8d05 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0464ea73e16f79504d7e755588343d93ca456d485f6f14c1dfa5a93fd2c50e0a -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f4764fdcfde291bd56efa32f2455bca6cf87436d2278297d93f0de31d546add2 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:48ffb1bf4fd5344c9feacf501773463cdfc382f958ff8746d60cfda24c1ba0df -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c1a0e42253166e51372076a45aa059a8fcc5fc75625fdf20a1af1fd10b061793 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:25a9ae111c0d6af410e7fcaf55e8efcb0e3ccbc6ec707d2001deea975e006d16 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4337ba139d103cddf8a45c9ed681abdb4ddb1344f7b79efce899027417ec50d0 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f26b439710309da05cf21afceacb3e7b73929789a857b29497046c6a36d2421c -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1443d275d5ef355bdd92af811f3455bebbdf35e8d7d357aed5c30631c342397e -->

# ARPG-ARE-D4SC-LOGIC — Memory

- 2026-12-22 [#292 · Herrenhaus] Elins Gästebuch verbindet einzelne Fundstücke mit ihren Gästen. Drei bis fünf Gefangene, der Nachtschreiber und sein Fingerknochen bleiben über Speicherstände hinweg getrennte Zustände. Ein Runenerz wird erst nach gelöstem Fluch und sämtlichen Rückgaben vergeben.

### 2026-12-22 – Abwehr und Ausweichen des Abenteurers (#326)

Der Griff bestimmt Haltung, Gang und Abwehr. Die bisherige Rechtsrolle senkte die Hüfte auf 9,1 cm. Nach der Übertragung von Becken und Beinen blieben bei 20 Ausweichvarianten mindestens 45,9 cm Bodenabstand. 34.788 Core-Prüfungen bestanden. [Laufzeit und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#held-griff-326-20261222).

### 2026-12-21 – Fehlendes Forge-Staging-Ziel überspringt Unterordnerprüfung (#339)

Fehlt der Staging-Zielordner, entfallen die Metadatenabfragen für seine Unterordner. Für 421 geplante Ordner sank der Median dieser Teilprüfung synthetisch von 2,607 ms auf 0,003 ms; 99 Vorbereitungstests bestanden auf tmpfs.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-20 – Verwaiste Assembly-Verweise im Release-Prüfprojekt

Die Vorbereitung weist einen verwaisten symbolischen Link auf eine Compile-Eingabe vor dem Kopieren ab. Die CLI-Gegenprobe meldete auf der Basis fälschlich Erfolg; nach der Korrektur bestanden alle 17 Vorbereitungstests.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:796bc481ce9e019e2cc5f3acd15ac946ee90ef5ed615381640a91145166f1cf0 -->

### 2026-12-20 – Obergrenze im regionalen Kameravergleich (#312)

Der regionale Kameravergleich weist Manifeste mit mehr geänderten Pixeln als Bildpunkten vor dem PNG-Laden ab. Die neue Gegenprobe scheiterte zuvor am Bildzugriff; nach der Änderung bestanden alle 51 Offline-Tests. Keine Aussage über Unity oder Geräte.

### 2026-12-19 – Weniger Bildkopien im regionalen Kameravergleich (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der Vergleich dekodiert die Spielkamera weiterhin vollständig, erstellt aber keine unbenutzte Kopie ihrer Pixel. Alle 45 Offline-Tests bestanden, einschließlich der Ablehnung eines Spielkamerabilds mit ungültigem Zeilenfilter.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – Einzelbildformat im regionalen Kameravergleich (#312)

Der Kameravergleich weist APNG-Aufnahmen ab. Zuvor genügte das erste Bild eines APNG, obwohl der Unity-Erzeuger einzelne RGB24-PNGs schreibt. Beide Gegenproben waren vor dem Fix rot; danach bestanden alle 10 Vergleichstests.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – Lichtdaten im regionalen Kameravergleich

Gleichlautende, ungültige Lichtdaten ließen sich als vergleichbar ausgeben. Der Vergleich prüft jetzt die Typen und Komponenten des Unity-Manifests. Sechs Gegenproben waren vor dem Fix rot; danach bestanden alle acht Offline-Tests.


<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – Kontrollmessung bei regionalen Kameraaufnahmen

Der Offline-Vergleich prüft jetzt dieselben Mindestwerte für den Detail-Effekt wie der Unity-Test und akzeptiert nur ganzzahlige, nichtnegative Wiederholungswerte. Fünf Gegenproben waren vor dem Fix rot; alle sieben Vergleichstests sind danach grün.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – Doppelte Kameraaufnahme im Regionalvergleich

Eine neu gespeicherte NUnit-XML konnte dieselbe Kameraaufnahme als zweiten Eingang erscheinen lassen. Der Vergleich erkennt das Duplikat am Aufnahmemanifest. Die Gegenprobe war vor dem Fix rot; danach bestanden alle fünf lokalen Vergleichstests.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – ZIP-Datendeskriptoren im APK-Prüfbeleg (#312)

Der APK-Prüfer gleicht CRC und Größen angekündigter ZIP-Datendeskriptoren mit dem Zentralverzeichnis ab. Auf Basis `74101a8ebbb14e2e1b69872737ecf214886a8b80` erhielten zwölf synthetische APKs mit widersprüchlichen Angaben einen Prüfbeleg. Nach dem Fix werden sie abgelehnt; gültige 32-Bit- und ZIP64-Varianten mit und ohne Signatur bestehen. Kein Unity-Build oder Gerätelauf.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – YAML-Trennzeichen im Unity-Vorabcheck (#312)

Der statische Vorabcheck erkennt einen Kommentar am Ereignisschlüssel `on` nur mit Leerraum nach dem Doppelpunkt. Drei Schreibweisen ohne Trennzeichen wurden auf Basis `ae14178e1982b4dd18f44110d09af6a7117c18d9` fälschlich akzeptiert. Die Gegenproben weisen sie nach der Korrektur zurück und prüfen dieselben Schreibweisen mit gültigem Trennzeichen. Der unveränderte Projektcheck besteht.


<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator behandelt reine UTF-8-Dateimarkierungen und Leerraum als leeres Log. Drei zuvor akzeptierte Logs werden abgelehnt; der Referenzlauf 50030630328 liefert in beiden GameCI-Pfaden unverändert 302 bestandene und 129 übersprungene Tests.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:241389f33fbbe1e74b23f1a09f7d044d23036b5715d423f62b518c1e1e8b1d56 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator erkennt unmittelbar an eine bekannte Erfolgsmeldung angehängte Fehlerurteile. 24 zuvor falsch grüne Gegenproben werden abgelehnt; der lizenzierte Referenzlauf 50030630328 bleibt unverändert.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator erkennt nichtnull Exitcodes und explizite Fehlerurteile auch bei horizontalem Unicode-Leerraum. Vier vorher fälschlich grüne Gegenproben werden abgelehnt; der Referenzlauf 50030630328 bleibt auf beiden GameCI-Pfaden unverändert.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator lehnt Unitys explizites `(Failed)` auch bei Exitcode null ab. Vier Gegenproben wechselten von rot auf grün; der lizenzierte Referenzlauf 50030630328 liefert unverändert 302 bestandene und 129 übersprungene Tests.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator zerlegt nur noch Logzeilen, die einen Urteilspräfix enthalten. Der lizenzierte Referenzlauf 50030630328 und 56 Gegenproben lieferten identische Ergebnisse und Diagnosen; nur 1 von 15.909 nichtleeren Zeilen benötigte die Zerlegung.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-17 [#312 · Unity-CI] Der PlayMode-Selektor behält Pfade ab der Repository-Wurzel auch bei `diff.relative=true`. Ein Git-Test war rot und ist nach dem Fix grün; 221 Preflight-Tests bestanden, einer bleibt übersprungen.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der PlayMode-Validator lehnt mehrdeutige NUnit-Status-, Zähl- und Identitätsattribute mit XML-Namensraum ab. Sechs Gegenproben waren vorher rot; der Unity-Referenzlauf 49818374474 bleibt auf beiden GameCI-Pfaden gültig.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Integriert #437 auf `main` (`13ed629`): PlayMode-Validator und Szenenbericht lehnen NUnit-Ergebnis- und Fehlerknoten mit XML-Namensraum ab. Zwölf Gegenproben rot → grün; 179 Preflights bestanden, ein bestehender Skip.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [#312 · Unity-CI] Beide NUnit-Auswertungen lehnen Zähler mit Unterstrich oder nicht-ASCII-Ziffern ab. 18 Gegenproben reproduzierten fälschlich grüne Artefakte; der lizenzierte Referenzlauf 49714635859 bleibt gültig und sein Szenenbericht bytegleich.


<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [#312 · Unity-CI] Beide NUnit-Auswertungen erkennen bekannte Fehlerlabels auch mit umgebendem Leerraum. 36 Gegenproben reproduzierten die Lücke; der lizenzierte Referenzlauf 49714635859 bleibt gültig und sein Szenenbericht bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3a761cc7f674cdad02d0e0bf181cb146d1953fcef7c513bfc53ecd47c8286032 -->

- 2026-12-16 [Unity-CI · #312] PlayMode-Validator und Szenenbericht erkennen doppelte NUnit-Identitäten auch mit umgebendem Leerraum. Acht Gegenproben rot → grün; 168 Preflights bestanden, ein bestehender Skip. Separater Replay: Beide GameCI-Pfade akzeptieren das XML aus Lauf 49714635859 mit den geänderten Skripten; der Szenenbericht bleibt bytegleich.


<!-- /coderabbit-ai-generated:v1 -->
<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht lehnt widersprüchliche NUnit-Kurznamen bei den erwarteten Szenentests ab. Zwei Gegenproben waren zuvor fälschlich grün; der lizenzierte Referenzbericht aus Lauf 49714635859 blieb bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht lehnt fremde NUnit-Testfälle ohne ID oder Namen ab. Vier falsche Erfolge reproduziert; der Bericht aus dem lizenzierten Referenzlauf 49705022366 bleibt bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht lehnt wie der PlayMode-Validator doppelte vollqualifizierte Testnamen ohne IDs ab. Zwei falsche Erfolge reproduziert, drei Kompatibilitätsfälle grün; 162 Preflights bestanden, ein bestehender Skip. Lizenzierter Referenzbericht bis auf Pfade unverändert.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht weist widersprüchliche Skip-Metadaten auch bei nicht ausgewählten NUnit-Fällen zurück. Fünf Gegenproben rot → grün, fünf reguläre Skips akzeptiert; 161 Preflights bestanden, ein bestehender Skip. Der lizenzierte Referenzbericht bleibt bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht lehnt ungültige NUnit-Einzelresultate auch außerhalb der Szenenauswahl ab. Vier Gegenproben rot → grün; 160 Preflights bestanden, ein bestehender Skip. Der lizenzierte Referenzbericht ist bis auf lokale Pfade unverändert.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht weist doppelte NUnit-IDs bei Testfällen und Suites zurück. Drei falsch grüne Gegenproben sind behoben; 159 Preflights bestanden, ein bestehender Skip. Der lizenzierte Referenzbericht ist bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht vergleicht vorhandene NUnit-Gesamt-, Bestanden- und Skip-Zähler mit allen Testfällen des jeweiligen Laufs oder der Suite. Acht Gegenproben rot → grün, 158 Preflights bestanden, ein bestehender Skip; lizenzierter Referenzbericht bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [#312 · Unity-CI] Der Szenenbericht lehnt ausdrückliche NUnit-Fehler auch bei grünen Einzeltests ab. Beide Gegenproben waren vorher grün; nach dem Fix bestanden 154 Preflights, einer blieb übersprungen. Der lizenzierte Referenzbericht ist bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:d1d85bf44811f9cbb93ef076056d17bb6ce5b06d3c6f1f90ba3f8150f1b6b116 -->

- 2026-12-15 [#312 · Unity-CI] Der Szenenbericht weist bestandene Tests unter nicht ausführbaren NUnit-Suites ab. Drei rote Gegenproben sind grün; 153 Preflights bestanden, einer blieb übersprungen. Der lizenzierte Referenzbericht ist bytegleich.

- 2026-12-15 [#312 · Unity-CI] Der Szenenbericht lehnt explizit fehlgeschlagene NUnit-Läufe und Suites auch bei grünen Einzeltests ab. Sechs Gegenproben wurden korrigiert; 151 Preflights bestanden, einer blieb übersprungen.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:75fe9cb1bd76119c890496cd76da42e9b6df864e02189fbae1b824129dc6ab41 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f99026419c9d438544638787b6bc457f3c8bd2774968f976a48f031edf859f0f -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1f4d5a5f93cad7f5f586a4a91470139251e7f46ef75a084ecdd30fff812c4083 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:26e917c001f847a2218a8bc4e33d164d295e9590af1ab1ed72ba21d9c81d322f -->

- 2026-12-15 [#312 · Unity-CI] Die separate Szenenauswertung weist nicht ausführbare NUnit-Läufe mit bestandenen Tests zurück. Drei Gegenproben waren vorher rot; 149 Preflights bestanden, ein bestehender Skip. Der Bericht zum Referenzlauf 49623041031 bleibt bytegleich.

- 2026-12-15 [#312 · Unity-CI] Der Szenenbericht weist bestandene Einzeltests mit widersprüchlichem NUnit-Ausführungsstatus oder Skip-Label zurück. Fünf Gegenproben waren vorher rot; der Szenenbericht zum Referenzlauf 49623041031 bleibt bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [#304, #312 · Unity-CI] Der Szenenbericht weist die Bärenrettung und den gespeicherten Questfortschritt aus. Vier Gegenproben waren vorher rot; 148 Preflights bestanden, ein bestehender Skip. Das XML aus Referenzlauf 49623041031 meldet den Rettungstest als bestanden.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [#312 · Unity-CI] Der Szenenbericht führt den Test vom Krypta-Ausgang bis zum Dorf und zum Fortsetzen des Spielstands. Vier Gegenproben waren zuvor rot; 147 Preflight-Tests bestanden, ein bestehender Skip. Das XML aus Referenzlauf 49623041031 weist den Test als bestanden aus.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [#304, #312 · Unity-CI] Der Szenenbericht weist die Sichtbarkeit des Jägers auf der Aschestraße aus. Vier Gegenproben waren vor dem Fix rot; danach bestanden 146 Preflight-Tests bei einem bestehenden Skip. Der lizenzierte Referenzlauf 49623041031 meldet den Jägertest wegen fehlender privater Kunst als ungeprüft.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:dfb3d4d44130931d273189935de99f913dae9e6483987b0d3063276428bca800 -->

- 2026-12-15 [#312 · Unity-CI] Der Szenenbericht erfasst beide Animationstests für die bewaffnete Heldenfigur samt NUnit-Befund. Acht Gegenproben: rot → grün; 145 Preflights bestanden, ein bestehender Skip. Referenzlauf 49623041031 weist fehlende private Heldenkunst als Grund aus.

- 2026-12-15 [#312 · Unity-CI] Der Szenenbericht führt den Bären-Treffertest samt NUnit-Befund. Vier Gegenproben zeigten die Lücke; 144 Preflights bestanden, ein bestehender Skip. Im Referenzlauf 49623041031 bleibt der Bär mangels privatem Asset ausdrücklich ungeprüft.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der PlayMode-Validator zählt identische vollqualifizierte NUnit-Testnamen ohne IDs nicht doppelt. Vier Gegenproben waren vorher rot, 143 Preflights bestanden, einer blieb übersprungen; der lizenzierte Referenzlauf 49611234666 bleibt gültig.


<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Brennerhof · #308] Der Szenenbericht erfasst den integrierten Bodentest. Vier Gegenproben waren zuvor rot; danach 141 Preflight-Tests bestanden, einer übersprungen. Im lizenzierten Referenzlauf 49611234666 ist Brennerhof mangels `EntryKilnWorld` ausdrücklich ungeprüft.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] NUnit-Läufe und -Suiten mit Status `Skipped` und ausschließlich bestandenen Tests ohne übersprungene Untersuite werden abgelehnt. Acht Gegenproben waren vorher rot. 135 Preflights bestanden, ein bestehender Skip. Der lizenzierte Referenzlauf 49561471592 bleibt auf beiden GameCI-Pfaden gültig.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:8807431d50017949df6d0ed95957c6dce9eecaa5c77a022e697b710ac115d6cd -->

- 2026-12-15 [Brennerhof · #308] Der Bodentest aus #383 zählt keine Renderer ohne Material und verwendet die aktive Core-Kollision. Der Rastervergleich bestätigt 60 zu Unrecht erreichbare Torzellen im alten Audit, null nach der Korrektur und 1067 verbleibende Messpunkte. Statischer Preflight: 133 bestanden, ein bestehender Skip. Die Folgeprüfung berücksichtigt zusätzlich breite Bodenplatten und die sichtbare Seite bei Materialien mit bekannter Culling-Einstellung.



<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der PlayMode-Prüfer lehnt den Status `Passed` mit den Skip-Labels `Ignored` oder `Explicit` auch auf Lauf- und Suite-Ebene ab. Alle 16 Gegenproben zeigten den Fehler; danach 133 Preflights bestanden, einer übersprungen. Der lizenzierte Referenzlauf 49561471592 bleibt gültig.


<!-- /coderabbit-ai-generated:v1 -->
- 2026-12-15 [Unity-CI · #312] Der Validator lehnt doppelte Suite-IDs und Kollisionen zwischen Suite- und Fall-IDs ab. Vier Gegenproben waren vorher rot; 130 Preflights bestanden, einer übersprungen. Referenzlauf 49536499331 bleibt auf beiden GameCI-Pfaden gültig.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der Validator weist bestandene NUnit-Tests unter nicht ausführbaren Suiten zurück. Sechs Gegenproben waren zuvor rot; danach 129 Preflights bestanden, ein bestehender Skip. Der lizenzierte Referenzlauf 49536499331 bleibt auf beiden GameCI-Pfaden gültig.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4670b1ce069ae352ae7ce761e41f6109ece8de66fc76273d5b60ce0f3f772ce3 -->

- 2026-12-15 [Unity-CI · #312] NUnit-Fälle mit `Passed` und nicht ausführbarem `runstate` sperren jetzt beide GameCI-Pfade. Sechs Regressionsteilfälle waren vorher rot; 127 Preflight-Tests bestanden. Referenzlauf 49502619773 bleibt gültig (282 bestanden, 124 übersprungen).

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der PlayMode-Validator lehnt Logs mit Nullbytes ab: Ein Nullbyte konnte einen Unity-Abbruch verdecken. Sechs Gegenproben waren vorher rot; 125 Preflights bestanden, einer übersprungen. Referenzlauf 49536499331: Beide GameCI-Pfade akzeptieren weiterhin 282 bestandene und 124 übersprungene Tests.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0f6f4c947b976384033a484ba50a94f11fe1abfa7f9891d8646ad636b58ea776 -->

- 2026-12-15 [Unity-CI · #312] Der PlayMode-Validator legt die Fehlerdiagnose im jeweiligen CI-Artefakt ab. Der Szenenleser erzeugt auch bei nicht verfügbarer NUnit-Quelle einen Fehlerbericht. Fünf Regressionsteilfälle vor dem Fix rot; 124 Preflight-Tests bestanden, ein bestehender Skip. Referenzlauf 49502619773 bleibt gültig, Szenenbericht bytegleich.

<!-- /coderabbit-ai-generated:v1 -->



<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity PlayMode · NUnit-XML] Der Validator meldet nicht lesbares NUnit-XML als konkreten CI-Fehler. Sechs rote Regressionsteilfälle wurden grün; statischer Preflight 122 bestanden, ein bestehender Skip. Referenzlauf 49502619773: auf beiden GameCI-Pfaden 282 bestanden und 124 übersprungen.


<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der Szenenbericht lehnt ungültige NUnit-Dokumente ab und speichert Fehlerstatus, Grund und XML-Prüfsumme. Vier Gegenproben vor dem Fix rot; 121 Preflight-Tests bestanden, ein bestehender Skip. Der Bericht des Referenzlaufs 49502619773 bleibt bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Szenenberichte unterscheiden jetzt bestandene, übersprungene und fehlgeschlagene Prüfnachweise. Vier Fälle waren zuvor ohne Status; 120 Preflight-Tests bestanden, ein bestehender Skip. Referenzlauf 49502619773 bleibt für die drei übersprungenen Szenen ungeprüft.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der Szenenbericht speichert die Ablehnungsgründe jetzt auch im JSON. Der Regressionstest reproduzierte den fehlenden Eintrag; danach 119 Preflight-Tests bestanden, ein bestehender Skip. Das JSON des Referenzlaufs 49502619773 blieb unverändert.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der Szenenbericht meldet widersprüchliche Angaben zu Klasse oder Methode auch dann, wenn der vollständige NUnit-Name auf einen erwarteten Test zeigt. Zwei zuvor falsch grüne Fälle werden abgelehnt; 118 Preflight-Tests bestanden, ein bestehender Skip. Der Bericht für Run 49502619773 bleibt bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der Szenenbericht lehnt widersprüchliche NUnit-Testidentitäten ab. Der Regressionstest war vorher rot; danach 117 Preflight-Tests bestanden und ein bestehender Skip. Das lizenzierte Referenzartefakt 49502619773 erzeugt auf Basis und Fix denselben Bericht.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der Szenenbericht nennt XML-Pfad und vollständige SHA-256 auch bei fehlenden Szenentests. Regression vor dem Fix rot; Preflight: 116 bestanden, ein bestehender Skip. Der Referenzlauf 49502619773 behält seine drei als ungeprüft ausgewiesenen Szenen.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] PlayMode akzeptiert keine beschädigten UTF-8-Logs mehr. Vier Regressionsteilfälle zuvor rot; Preflight: 115 bestanden, ein bestehender Skip. Der lizenzierte Referenzlauf 49491008453 bleibt auf beiden GameCI-Pfaden gültig.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der Szenenbericht übernimmt NUnit-Gründe für übersprungene Prüfungen. Der Regressionstest war zuvor rot; im Referenzlauf 49491008453 bleiben alle drei privaten Prüfungen übersprungen und nennen jetzt die jeweils fehlenden Assets. Preflight: 114 bestanden, ein bestehender Skip.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Der Szenenbericht verlangt pro erwartetem Test genau einen Befund aus der vollständigen Testklasse. Zwei Regressionen waren vor dem Fix rot; Preflight: 113 bestanden, ein bestehender Skip. Der Szenenbericht aus Run 49491008453 blieb bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Der Szenenbericht für Dorf und Krypta liest nur die von der PlayMode-Prüfung ausgewählte Ergebnisdatei. Zwei Regressionstests belegen, dass fremde XML-Dateien weder fehlende Prüfungen ersetzen noch gültige Ergebnisse kippen können; Python-Preflight: 111 bestanden, ein bestehender Skip.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Integriert #361 einschließlich des Review-Funds zum Abbruch ohne Doppelpunkt: 12 Fälle waren vor dem Fix rot und sind jetzt grün. Preflight: 109 bestanden, ein bestehender Skip. Das lizenzierte Referenzartefakt 49477923699 bleibt auf beiden GameCI-Pfaden gültig.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:7fe68a4bead7142dc3721d76ba0bb98589ad97e906e2b05243d3486403c608ff -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:26aefb05cf24ffb78d2ff6463819948b58d2f2fa7abf5adad819c92a7b2ea5be -->

- 2026-12-15 [Unity-CI] Eine explizite Batchmode-Abbruchmeldung schlägt die PlayMode-Prüfung auch bei grünen NUnit-Daten fehl. Drei Fälle wurden zuvor falsch akzeptiert; Referenzlauf 49470914324 bleibt auf beiden GameCI-Pfaden gültig.

- 2026-12-15 [Unity-CI] Der PlayMode-Prüfer weist leere oder rein aus Leerraum bestehende Unity-Logs auch bei GameCI-Erfolg ab; eine UTF-8-Signatur zählt dabei nicht als Inhalt. Die zuvor fälschlich freigegebenen Fälle sind abgedeckt; der lizenzierte Referenzlauf 49465960109 bleibt gültig (280 bestanden, 123 übersprungen).

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [#336 · Ausweich-Messung] Die Hüfthöhe im Ausweichen wird wie jede andere Phase gemessen: wahre Höhe gegen 0,35 m. Der Aufschlag von 0,15 m und die eigene 0,2-m-Grenze aus #342 sind weg; damit hätte eine Hüfte 6 cm über dem Boden noch bestanden. Gemessen im Haupteditor bei festen 60 Hz in drei Runden: Rolle und Rückschritt aller vier Rüstungslasten halten die Hüfte bei 0,68 m (stehend 0,99 m), die Füße bleiben auf dem Boden, 42 Bilder je Ausweichen, in allen Runden gleich. Neu: `TheGroundMeasureTakesTheHipsOfADodgeAsTheyAre` (ohne private Kunst; nativ RED „Expected: 0.1 But was: 3.4028235E+38“, dann grün) und `EveryDodgeOfEveryArmourLoadKeepsTheHeroOverTheFloor` (private Kunst, nativ grün in 190 s). `HeroBreathesWalksStrikesHisComboAndStaysOnTheGround` nativ dreimal in Folge grün. Erkenntnis: Die Schwankung von 0,30 bis 0,36 m aus #336 trat mit den Ausweich-Clips je Rüstungslast (#328) und fester Abtastung nicht mehr auf. Alle acht Ausweichbewegungen haben denselben Hüftverlauf (0,99 → 1,19 → 0,68 m), weil die Knochenpositionen vom Animator kommen und die HCAP-Clips nur drehen; ob das als Rolle gut aussieht, ist offen und gehört zu #326.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [#305 · Wegzeichen an der Aschestraße] Das Wegzeichen mit dem Verband steht neben dem Pflaster statt auf dem Weg: Pfosten bei x 2,60 m (`AshRoadTrailMarkerXmm`; das Pflaster reicht bis 2,50 m, `AshRoadPavingHalfWidthMm`), der Verband ist am Pfosten verknotet und hängt von dort zur Straße. Untersucht wird er bei x 2,35 m von der Straße aus; nur für diese eine Stelle gilt die Reichweite `AshRoadTrailReachMm` von 3,0 m. Vorher stand der Pfosten bei 1,70 m auf dem Pflaster, und der Verband steckte als 75 cm breite Platte im Pfosten (Owner im Stream von Play 1.0.3). Spielstände sind nicht betroffen. RED Core `ash-road-trail-marker-stands-beside-the-paving`, in der Gegenprobe `ash-road-bandage-hangs-on-the-marker's-road-side-not-inside-it`; RED nativ „the marker begins at 1.61 m, the paving reaches to 2.50 m“. GREEN Core 33313 (vorher 33307); `TheTrailMarkerStandsBesideTheAshRoadAndTheBandageHangsOnItsRoadSide` nativ grün, auch mit privater Kunst steht im Umkreis von 1,5 m nichts anderes. Nativ grün außerdem die neun PlayMode-Tests, die zum Wegzeichen gehen (Bärenrettung, Welt-Interaktion, Orsel, Mühle, Aschefeld), und EditMode 312 von 341 (29 übersprungen, 0 rot). Erkenntnis: `Move` und `MoveStory` halten bis zu 0,6 m vor dem Ziel, Testorte brauchen so viel Luft. Der Spieler-Durchlauf `APlayerFinishesTheMillChapterWithStickAndTapsAlone` braucht nativ seit der Hof-Kunst über eine Stunde und wurde abgebrochen; GitHub spielt ihn ohne private Kunst in rund einer Minute.

- 2026-12-15 [#312 · Tests mit privater Kunst] 24 Tests fragten nach `ARE_ENTRY_EVIDENCE_DIR`, bevor sie irgendetwas prüften, und wurden deshalb im Haupteditor (private Kunst vorhanden, Variable nie gesetzt) in jedem Lauf übersprungen, darunter `ArmedRunKeepsTheReviewedGrip`, `StrikeReleasesGripAndResumesRunning`, alle Ton-Tests, Treffer-Reaktionen, Bogenschuss und die Dorf-Bodenprüfungen. Sie fragen jetzt nach der Kunst, die sie brauchen (`RequirePrivateArt`, neu `RequirePrivateAudio`, Dorf-Prefab) und schlagen fehl, wo sie vorhanden und falsch ist. Neue Preflight-Regel `Tests/Preflight/test_private_art_test_gates.py` (RED auf main: 28 Verstöße): Kein Test darf sich nur wegen der fehlenden Variable ignorieren; Ausnahmen sind reine Bildtests (`…PicturesOnRequest`) und drei Authoring-Fixtures, die Projekt-Assets schreiben (Liste in der Regel, darf nur schrumpfen). Nativ im ersten Lauf: 23 von 26 grün. Zwei der drei roten Tests stammten vom November und beschrieben das Dorf vor dem Aschengrenze-Umbau (alte Dorfstraße ausgeschaltet, Horizont ist der Osthang); nach ihrer Anpassung 25 von 26 grün. Offen und nicht kaschiert: `RoadBearReactsToHitsOptically` besteht in der Sache (Rückstoß 0,34 m, zurück auf 0,00 m), läuft nativ aber in die Zeitgrenze, weil ein einzelnes Bild nach dem ersten Treffer 4 bis 21 Minuten braucht; laut Profiler steckt die Zeit im Zeichnen der Wegrand-Sträucher und des Aschegrases (`Render.Mesh`), Verdacht: Kamera fährt beim Kampf-Rückzug durch einen Strauch (#309).

- 2026-12-15 [#304 · Der Jäger kämpft mit dem Bogen] Der gejagte Jäger auf der Aschestraße stand als starre Figur da: Controller `BozoLocomotionM` (nur Stehen und Gehen), Blick stur nach Norden, kein Bogen, obwohl der Core ihn Pfeile auf den Bären schießen lässt. Der Owner sah im Stream „einen, der aussieht wie der Jäger, der bewegt sich nicht“. Jetzt bekommt er den Bogenkampf-Controller (Nahkampf-Controller mit dem Bogenschuss statt des Schlags), den Bogen seiner Waffe in der linken Hand (`HumanoidBowGrip`), schaut zum Bären, solange der Kampf läuft, und spielt den Schuss, sobald der Core einen Pfeil auslöst (`ArrowCooldown` springt hoch). Begleiter und Jäger halten je eine eigene Controller-Instanz; eine geteilte wurde beim Aufräumen des Begleiters zerstört, und der Jäger stand ohne Controller da (vom neuen Test gefunden). Test `TheHuntedHunterFacesTheBearAndShootsHisBow`: rot auf main („controller BozoLocomotionM“), nativ grün in 128 s; die fünf Nachbartests (`HuntedHunterStandsVisibly`, `HunterBearRescuePersists…`, `HunterBowShotMovesTheHumanoidArms`, `RoadBearReactsToHits…`, `RoadWitnessStaysOnTheGround`) grün. Der Test setzt die Kamera nach dem ersten Bild hinter den Helden; mit Gleitfahrt dauerte er 517 s (#309). Gerät nicht geprüft.

- 2026-12-16 [#309 · Kamera pumpt nicht mehr zwischen Säulen] Im Stream (Play 1.0.3, 0:35–0:37) sprang die Kamera im Kampf zwischen Grabsteinen und Säulen: Jede schmale Stütze im Blick zog sie in einem Bild bis zu 3 m heran, sobald der Blick frei war, glitt sie sofort zurück, und das im Sekundentakt. `ArenaCameraRig`: Eine schmale Stütze (Grundfläche höchstens 1,5 m, also Säule, Grabstein, Stamm) zieht die Kamera mit höchstens 30 m/s heran statt in einem Bild; eine Wand weiterhin sofort, damit der Held nie hinter Mauern verschwindet. Im Kampf bleibt die Kamera nach einer Verdeckung 0,75 s nah, bevor sie wie bisher zurückgleitet. Test `FightBetweenPillarsDoesNotPumpTheCamera`: rot auf main („zwischen zwei Säulen von 1,98 auf 4,94 m hinaus“), nativ grün; die sieben Kamera-Nachbartests und `RoadBearReactsToHitsOptically` (54 s) grün. Der zweite Fund aus #309 (7:12, Kamera im dunklen Block) war der Bergblock in Aschenwacht, behoben seit 1.0.5. Gerät nicht geprüft.

- 2026-12-16 [Kampf, Weg A · Standfestigkeit, Taumeln, Niederschlag] Owner-Wahl vom 16.12. ersetzt die Regel vom 15.11. („Treffer stoßen nur optisch zurück“): Treffer zehren an der Standfestigkeit eines Gegners (`CombatV2Rules.Stance`: Ghul, Grunzer, Schütze 2; Ritter, Schildträger 3; Elite 5; Krypta-Bosse 8). Ein Treffer zählt 1, ein Wuchtschlag 3, eine Zweihandwaffe das Doppelte (Wolfram: sonst könnten Zweihänder einen Ghul nie unterbrechen, ihr Hieb kommt nach seinem Ausholen); nach 3 s ohne Treffer ist die Standfestigkeit wieder voll. Gebrochen taumelt der Gegner: sein angesagter Schlag fällt weg, er steht eine volle Erholung. Erreicht die Wucht beim Taumeln das Doppelte, geht er zu Boden und liegt eine weitere Erholung. Beides steckt in der gespeicherten Abklingzeit und bleibt unter einem Ausholen, das Speicherformat ändert sich nicht; die Puls-Welle des Glutwächters ist nicht zu brechen, Bär und Rasselschlange bleiben außen vor. `CombatV2Rules.Revision` 7. Anzeige: der Taumelnde neigt sich zurück, der Niedergeschlagene liegt und steht nach der Pause wieder auf. Core: `CombatPoiseTests` rot („poise-heavy-breaks-the-ghoul-and-drops-its-blow“), dann ALL PASS 33348 (+35). Nativ `BrokenStanceReelsAndAKnockedDownCreatureLiesAndRises`: rot ohne Anzeige (liegt 13,9°), grün mit Anzeige (Schwanken 29,5°, Liegen 88,7°, danach aufrecht 0,0°); acht Kampf-Nachbartests grün. Gerät nicht geprüft; Tempo, Animationen und Niederschlag des Helden folgen.

- 2026-12-15 [#312 · Bären-Treffertest] `RoadBearReactsToHitsOptically` stellt die Kamera zum Helden, bevor er misst (`ArenaCameraRig.SnapToTarget`). Die Aufstellung setzt den Helden 24 m die Straße hinauf, ohne dass ein Bild dazwischen liegt; die Kamera glitt deshalb während der Messung die ganze Strecke nach. Auf diesem Gleitweg braucht im Haupteditor (Software-Grafik llvmpipe) genau ein Bild 232 bis 245 s, der Test lief in die Zeitgrenze. Gemessen (18 Läufe mit zwei Messsonden, 14 davon mit `Probe309`): Das lange Bild kommt bei 60 Hz immer als Bild 29, bei 30 Hz nicht (dort 5 s und 37 s an anderen Stellen), also an bestimmten Kamerastellungen; es kommt auch ohne Schlag, ohne Bär, ohne Pfeil, ohne Wegrand-Bewuchs, mit 64×36-Bild, ohne LOD-Überblendung und ohne Wechsel globaler Shader-Schlüsselwörter; in dem Bild ändert sich an keinem der 378 Renderer etwas, das Bild sieht aus wie das davor, der Hauptthread wartet in einem Zeichenaufruf, und genau ein llvmpipe-Thread rechnet. Was llvmpipe in dieser Stellung rechnet, ist nicht geklärt; ein Fehler im Spiel ist nicht belegt, für Geräte ist nichts gemessen. Mit der Änderung nativ dreimal grün in 44 bis 48 s.

- 2026-12-15 [Unity-CI] NUnit-Ergebnis und Unity-Log müssen im selben Artefaktordner liegen. Beide GameCI-Pfade nahmen getrennte Dateien zuvor an; der erneut geprüfte Lauf 49463098699 bleibt gültig (280 bestanden, 123 übersprungen).

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Der PlayMode-Prüfer lehnt einen im Unity-Log gemeldeten Exitcode ungleich null auch bei grünen NUnit-Daten ab. Vier Regressionsteilfälle waren vorher rot; das echte CI-Artefakt aus Run 49454448899 bleibt gültig.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Der PlayMode-Prüfer gleicht vorhandene NUnit-Suite-Zähler mit den tatsächlichen Testfällen ab. Sechs zuvor falsch akzeptierte Fälle werden abgelehnt; das lizenzierte Referenzartefakt bleibt auf beiden GameCI-Pfaden gültig.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Der PlayMode-Prüfer lehnt falsch platzierte NUnit-Ergebnisknoten ab. Sechs Fälle waren vor dem Fix rot und sind jetzt grün; Unity-Artefakt 49454448899 bleibt auf beiden GameCI-Pfaden gültig.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Der PlayMode-Prüfer lehnt explizite NUnit-Fehlereinträge auf Lauf-, Suite- und Testfallebene auch bei grünen Statuswerten und Summen ab. Sechs Regressionsteilfälle waren vorher rot und sind jetzt grün; PlayMode-Artefakt 49451076158 bleibt gültig.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Der PlayMode-Prüfer lehnt Suites mit fehlgeschlagenen oder unentschiedenen Tests laut Suite-Zähler ab, selbst wenn der Suite-Status grün ist. Vier Regressionsteilfälle waren vorher rot, danach grün; CI-Artefakt 49437236639 bleibt gültig (280 bestanden, 123 übersprungen).

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Der PlayMode-Prüfer lehnt doppelte NUnit-Testfall-IDs auch bei stimmigen Summen ab. Beide Pfade reproduzierten die falsche Freigabe und sind jetzt grün; CI-Artefakt 49437236639 bleibt gültig (280 bestanden, 123 übersprungen).

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Fehlende und unbekannte NUnit-Statuswerte auf Lauf- und Suite-Ebene werden abgelehnt. Alle zwölf Regressionsteilfälle reproduzierten die falsche Freigabe und sind jetzt grün; der echte Lauf 49437236639 bleibt gültig (280 bestanden, 123 übersprungen).

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:798672565770dd569b4e0592b3ad1f430e07c0e7de01d5616903ed61400c7590 -->

- 2026-12-15 [Unity-CI] Der PlayMode-Prüfer weist Fehler auf Lauf- und Suite-Ebene auch bei grünen Einzeltests ab. Beide Regressionen waren vorher rot und sind jetzt grün; der echte CI-Lauf 49437236639 bleibt gültig (280 bestanden, 123 übersprungen).

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Der Prüfer gleicht die NUnit-Zusammenfassung mit den einzelnen Testfällen ab. Regressionstests decken fehlende und widersprüchliche Fälle ab; der historische GitHub-Lauf 49419301272 bleibt gültig (280 bestanden, 123 übersprungen).

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [#338 · Unity-CI] Der PlayMode-Prüfer lehnt Läufe ohne bestandenen Test und eingebettete Erfolgsmeldungen ab. Regressionstests zeigen beide vorherigen falschen Freigaben; Preflight und der erneute Readback von GitHub-Run 49419301272 (280 bestanden, 123 übersprungen) sind grün.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-14 [#340 · Akt-II-Glockenhof-Laterne] Bei gespeicherter angezündeter Laterne setzt `CourtRevisit` den Wiedereinstieg auf den kanonischen Hofanker; das Save-Format bleibt unverändert. Der neue PlayMode-End-to-End-Test folgt dem echten Hofweg, entzündet/rastet, speichert und lädt über `ArenaRuntime.Awake` und prüft Tod/`Restart` ohne Teleport. Unity 6000.6.8f1, PR-Kopf `f66d25d8`: Zieltest `ActTwoReturnLoadsAndRestartsAtTheLitBellCourtAnchor` bestanden; Suite 276/401 bestanden, 2 fehlgeschlagen, 123 übersprungen. Auf exakter Basis `e24f646f` zeigt Run 49231494494 dieselben zwei Suite-Fehler (`AschenwachtPathIsFreeOfBackdropGeometry`, `HunterBearRescuePersistsAndProjectsReviewedAnimations`; 275/400 bestanden, 2 fehlgeschlagen, 123 übersprungen), also keine neu eingeführten Unity-Fehler. PR-Checks `core` und `guard` grün.

- 2026-12-13 [Aschenwacht · Engelempore an der Kinderkapelle] Owner liefert sein Meshy-Modell „Kinderengelempore“ (Engelskind-Grabmal, 2,85 Mio. Dreiecke) und wünscht es verkleinert in der Nähe der Kinderkapelle. Blender-Dezimierung (privat, `tools/engelempore/decimate.py` auf dem VPS) auf 30 000/8 000/2 500 Dreiecke, Texturen 4096→1024 px, Rauheit als Glätte in die Metallic-Map gepackt; Prefab `Resources/ARE/Visuals/Engelempore` (privat) mit LODGroup, 1,90 × 1,90 × 0,84 m. Es steht rechts vor der Kinderkapelle (`ChildMonument` 6,2/60,0 m, Blick zum Pilgerweg); der Core sperrt seine Grundfläche samt Heldenradius (`ChildMonument.Blocks` in `CanStand` des Hofs), ohne Kunst markiert ein Sockel die Stelle. Evidence: Core RED `court-child-monument-blocks-its-footprint`, GREEN 33103 (+2); PlayMode `TheCherubMonumentStandsBesideTheChildrensChapel`.

- 2026-12-13 [#323 · Serach und Glockenlaterne in der Glockenhof-Mitte · Unity-CI ohne private Kunst] Owner-Entscheid „Mitte des Glockenhofs“: Serach steht links vom Pilgerweg vor der Chorkapelle (`CourtLore.SerachXmm/Zmm` −2500/54500, vorher 1490/57020 direkt am Ausgang) und dreht sich zum Hofeingang statt die Drehung einer Platzhalterfigur zu übernehmen; gesprochen wird von `CourtLore.SerachSpeak` (−1500/53500) aus. Der Rastanker des zweiten Akts liegt rechts vom Weg in der Mitte (`CourtLore.BellCourtRest` 1000/52000, vorher 1000/55500 am Ausgang). Die Glockenlaterne steht 3,0 m neben jedem Anker (vorher 1,6 m): außerhalb des 4-m-Wegkorridors, auch mit dem 1,64 m breiten Modell. Tests laufen den Sprechplatz über die Konstante an; `SerachLoreTests` liest die Hofspuren von Nord nach Süd, damit der schlurfende Aschbeter nicht im Weg steht; der Wegtest überspringt Wegpunkte am lebenden Aschbeter. GitHub-Unity-Lauf (ohne private Kunst): Kunsttests ignorieren sich nur ohne ihr Prefab (`RequirePrivateArt`, `ARE_REQUIRE_PRIVATE_ART` erzwingt), gemischte Tests prüfen die Kunst nur, wo sie liegt. Ergebnis: 12 rote → 3 rot → nach diesem Stand erwartet 1 (#329 Bärenkampf nur auf GitHub verloren). Evidence: Core RED `bell-court-rest-anchor-right-of-the-path-in-the-middle`, `bell-court-serach-left-of-the-path-before-the-chapel`, GREEN 33101; nativ Serach 10/10, Glockenlaterne, Totenhain-Sperre und alle angepassten Kunsttests grün.

- 2026-12-12 [#326 · Blocken und Ausweichen je Waffe und Rüstung] Owner: „jede Waffenart hat ihren eigenen Animationsfluss, sogar Blocken und Ausweichen“. `HcapHeroProjection` zeigt jetzt bei gehaltener Deckung den Block der Griffart (`GuardGrip`: one_handed, two_handed, polearm für Speer, bow, catalyst für Stab, unarmed; mit Schild bleibt die eingepasste Schildhaltung): `block_start`, dann `block_hold` in Schleife, nach jedem geblockten Treffer 0,35 s `block_hit`. Ausweichen nach Rüstungslast (`ArmorLoad` aus `ArmorState.ProtectionBp`: <1200 leicht, <2400 mittel, <3600 schwer, sonst überladen) als `armor_<last>__dodge_forward`, ohne Richtung (der Core tritt zurück) als `__backstep`; fehlt ein Clip, bleibt `dodge_forward`. Die 29 Clips kommen aus der privaten `PrivateArt/HcapAuthoring` nach `Resources/ARE/Hcap` (privat, nicht im Repo). `ArenaRuntime.ScriptGuard` hält die Deckung für Tests. Evidence nativ: RED `HcapGuardShowsTheBlockOfTheEquippedGrip` (kein Clip), `HcapDodgeFollowsTheArmorLoadAndItsDirection` (`dodge_forward`), angepasstes `HcapDodgeSamplesTheNewBank`; GREEN alle 8 Hcap-Tests und die drei Kombo-Tests; Core ALL PASS 33098; Kompilierreplay 0 Fehler. Offen: Gehen/Laufen je Griffart (berührt die Grundbewegung, #300) und Schild-Block aus der Bibliothek.

- 2026-12-12 [#324 · Kombo mit gehaltenem Stick] Owner-Test 1.0.6: der Held reiht keine Kombo-Animationen aneinander. Ursache: `StandingMeleeChain` löschte die Kette bei jeder Bewegungseingabe (aus #299/#317); am Handy hält ein Daumen den Stick, also lief immer nur `attack_01`. Owner-Entscheid 12.12. „Stick lenkt nur“: Lenken behält die Kette und den gepufferten Folgeschlag; nur wer zwischen zwei Schlägen mehr als 1 m läuft (`WalkOffMm` = 1000; ein Lenkschritt ist 460–620 mm, Weglaufen bricht nach 2–3 Ticks und damit innerhalb des 5-Tick-Fensters ab), wartet zu lange oder ausweicht/heilt/trinkt, beginnt bei Schlag 1. Test-Gerüst von #299 repariert: `Issue299Rest` wartet einen Frame, weil `Time.captureDeltaTime` erst ab dem nächsten Frame gilt (sonst drei Core-Ticks im ersten `TickOnce`, die #299-Tests waren nativ nie grün). Core: `ChainInputTests` prüft jetzt Lenken mit Folgeschlag, kurzen Schritt und Weglaufen statt „Bewegung löscht“ (ALL PASS 33098, main 33096 + 2). Evidence nativ: RED `TapsWithTheStickHeld…` (Stufen 0,0,0) und `ForwardSteering…BufferedFollowUp` (Puffer -1), GREEN beide plus `ThreeStandingTaps…` nach dem Fix; Kompilierreplay 0 Fehler. Offen: `HeroBreathesWalks…` wackelt beim Ausweichen (Hüfte 0,30–0,36 m gegen 0,35 m, unabhängig von der Kette) → #326.

- 2026-12-12 [CI · Test-Wächter und Schutz von main] Owner-Auftrag 12.12. (Stufe A): `main` nur noch per PR mit grünen Checks `core` und `guard`, auch für Admins, ohne Force-Push. Neuer Workflow `Test guard` (`scripts/ci/test_guard.py`): zählt Core-Prüfungen (check/require-Aufrufe), Unity-Tests ([Test]/[UnityTest]) und Python-Tests zwischen Basis und PR-Kopf; weniger Tests oder neue Ignore/Explicit/skip-Markierungen nur mit Label `tests-removal-approved`, geschützte Dateien (Workflows, Wächter, Packages, ProjectVersion, SaveSections, Core-Testregister) nur mit `owner-approved`. Beleg: 13 Wächter-Tests rot (Import fehlt) → grün, Preflight 86 grün, Trockenlauf gegen 65c9feae: 4443 Core-Prüfungen, 568 Unity-Tests, 202→215 Python-Tests. Grenze: alle Agenten nutzen dasselbe Konto, ein Agent könnte Labels selbst setzen; der Wächter verhindert Versehen, nicht Absicht.

- 2026-12-10 [Gegnerverteilung · Stadtwache · Store-Bilder] Owner-Entscheide 10.12.: (1) Reiseroute 13 statt 4 Gegner, je 5 Heldenstufen +1 normaler und +1 Elite; (2) kleine Gruppen auf den Wegen, Dorf und Städte bleiben sicher; (3) der neue Meshy-Ritter ist die Stadtwache von Immergrün; (4) zwei neue Store-Bilder zum Release. Umsetzung: Routen-Revision 3 (`JourneyRouteLayout.EncounterRevision`, Stufe = Heldenstufe/5 beim Anlegen des Laufs, höchstens 10 = 33 Gegner; Reise-Kopf 3 mit 15 Zahlen; die vier Gegner und der Laufweg von Revision 2 bleiben, die übrigen stehen in Gruppen zu zweit oder dritt mit einem Elite voran; alte Läufe behalten vier). Wegegruppen (`WaysideGroups.cs`): Aschestraße und Mühle je 3+2 an den Rändern, außerhalb der Wahrnehmung (14 m) von Laufweg und Story-Orten; der Speicher erst, wenn das Siegel entschieden ist; Zustand in Sektion `wayside.v1` nur nach einer Veränderung, ein neuer Besuch bringt sie frisch. Wolfram: Route 3.330 EP + 570 je Stufe (vorher 1.140), LP-Summe 6.850 + 1.100 je Stufe (vorher 2.200). Stadtwache: privates Prefab `ImmergruenGuard` (Ritter mit Schwert und Schild im Modell; `meshy_enemy_setup`), Rückfall auf die Dorfwachen. Stadt ohne Himmelskuppel: Kamera-Hintergrund = Nebelfarbe, außerhalb wieder der eigene. Store: `StoreScreenshotsOfImmergruen` nimmt Thronsaal (König) und Stadtwache auf; sie ersetzen Mühle-Szene und Aschengrenze-Szene (Play erlaubt 8). Erkenntnis Kunst: Die Vereinfachung je Teil (/8) nimmt Burgmauern, die Stein für Stein modelliert sind, ganze Steine weg (Löcher, Splitter am Himmel; am Markt aus der Spielkamera sichtbar). Bewiesen: dieselbe Kachel ohne Vereinfachung ist heil, kostet aber 3,34 Mio. Dreiecke; mit 90 % Flächenerhalt 2,09 Mio. und 5,5 Mio. Eckpunkte: für Handys zu schwer. Ausgeliefert wird der leichte Bake; offen ist eine handytaugliche Mauerdarstellung. Evidence: RED `FAIL route-encounter-tier-every-five-hero-levels`, `FAIL wayside-road-mill-storehouse-hold-two-small-groups`, nativ Stadt-Test rot am schwarzen Himmel; GREEN Core `ALL PASS: 32769`, nativ `ImmergruenCityStreamsItsArt…` und `StoreScreenshotsOfImmergruen` grün. Blocker/offen: Mauerlöcher im Stadt-Bake; Leistung auf dem Gerät ungemessen.

- 2026-12-10 [Immergrün · Schritt 2: Laufzeit, Torschluss, Neuro-Wächter] Die Stadt ist im Spiel erreichbar, sobald ihre private Kunst zum gepinnten Karten-Hash passt (`Resources/ARE/Visuals/Immergruen/manifest.txt` mit `map 4E6B09839D5B85FD` und `tiles 64`; sonst bleibt die lange Straße zu). Kunst: 64 Kacheln à 64 m aus dem Hivemind-Pack (Bake-Werkzeuge unter `/srv/ashen-source/tools/immergruen`, nie committet), Wasser-Prefab, Verdeckersäulen für die Kamera (`occluders.bytes`, IOCC, 8287 Säulen). Kacheln streamen um die Core-Position. Mesh-LOD nach Abstand: LOD0 mit Schatten bis 16 m, LOD1 darüber ohne Schatten, verstecken > 88 m (zeigen ≤ 64 m, freigeben > 152 m); Wolfram: ungünstigster Ort 4.881.729 → 2.358.186 Dreiecke (48 %); Nebeldichte 0,02. Gröbere Stufen bleiben ungenutzt. Torschluss (Owner 9.12.): nachts ohne Bleiberecht (350.000 Gold) mit den Ausgesperrten gehen (Hinweis auf den Meisteralchemisten, bleibt auch nach dem Durchgang auf dem Schirm) oder bleiben und gegen vier Stadtwachen (Kind 1, 680 LP, ohne Beute/EP, nie gespeichert) kämpfen; Sieg = Bleiben für diese Nacht (`immergruen-gate.v1`). Die Wachen entstehen mitten im Spiel: ihre Figuren folgen jetzt den Core-Wachen (`SyncCityGuardVisuals`), vorher waren sie unsichtbar. Neuro-Wächter (Owner 9.12., ohne neue Pakete): fünf Prüfknoten (spielstand, anzeige, bildbudget, kunst, region) mit Evidenz-Hysterese (Warnung ab 8, Fehler ab 24, Entwarnung erst bei 0), Ring von 128 Ereignissen, lokale Datei `neuro-waechter.jsonl` ≤ 256 KB, Abfrage `NeuroWaechter.Active.Snapshot()`. Nebenbei: Das Begleiter-Panel nannte Gebiet 2 „Immergrün“, jetzt „Die Aschengrenze“. Evidence: RED nativ `NeuroWaechterTests` 0/6 gegen einen Platzhalter, `CompanionAreaNameTests` („Immergrün“ statt „Die Aschengrenze“), `ImmergruenCityStreamsItsArt…` rot an drei echten Fehlern (Wache ohne Figur Z. 81; Ausweisungstext von der Reisemeldung überschrieben; ferne Kachel ohne LOD-Band); GREEN nativ `NeuroWaechterTests` 6/6, `CompanionAreaNameTests` 1/1, `ImmergruenCityStreamsItsArt…` 1/1; Core `ALL PASS: 32750`. Release-Werkzeug: Die Plattenbereinigung vom 9.12. hatte die Vorlage des Generators gelöscht; `play-release-prepare.py` liest jetzt `play-release-template/` (aus dem Sitzungsprotokoll zurückgeholt, eine abgeschnittene Zeile aus der Quittung vom 3.12. ergänzt); `test_play_release_prepare.py` rot (alter Generator) → grün. Offen: Leistung auf dem Gerät ungeprüft; Thronausrichtung (225°) und Thronhöhe 2,40 m vorläufig; Stadt hat keine Stadtmauer im Pack; Bleiberecht praktisch unerreichbar (bester Verdienst 1,2 Gold/h → 291.667 h, Wolfram).

- 2026-12-09 [Immergrün · Schritt 1: Core der Stadt und lange Straße] Owner-Auftrag 9.12.: Immergrün aus dem gekauften Hivemind „Medieval Kingdom“ (Burg, Stadt, Burgtor, Markt, Thronsaal); Zugang als lange Reise ab dem Ende der Reiseroute. Core: Die Stadt ist eine eigene Reise-Ebene (`ImmergruenLayout : JourneyGeometry`, `JourneyState.City/InCity`) über einer gebackenen WFMAP mit 0,5-m-Zellen (512-m-Quadrat, 1024² Zellen). Der Basisstand bleibt die Route am Weiter-Anker (AC20 unverändert, Lage 1); die Stadt steht in der Sektion `immergruen.v1` (`1,in,mapHash,seed;floor`). Übergang 4 am Weiter-Anker der Route, nur wenn der Katalog die Stadtkarte trägt (`JourneyMapCatalog.WithCity`); zurück über den Ankunftsplatz an das Straßenende. Gebiet 14 (`CurrentAreaId`), Darstellungsort 140, eigene Glockenlaterne (Gebiet 17, `HighestArea` 16→17, Maske bis 262143). In der Stadt: Körperradius 30 cm (`BodyRadiusMm`; der Bake sperrt jede berührte Zelle, Wände sind schon bis zu eine Zelle breiter) und Viertelschritte (ein Schritt von 62 cm ist länger als eine Zelle). Ein anderer Bake (anderer Karten-Hash) behält den Spielstand: Der Held erwacht am neuen Ankunftsplatz; ohne Karte erwacht er am Straßenende. Vorläufig: Der Jäger betritt die Stadt nicht, er bleibt an der Straße gebunden und steht beim Rückweg wieder neben dem Helden. `JourneyFloor.Read` liest jetzt auch Ebenen ohne Kreaturen. Die Karte ist privat (aus der gekauften Szene gemessen, `Assets/Resources/ARE/JourneyMaps/Immergruen.bytes`, gitignored); gepinnt ist `PublishedMapHash = 4E6B09839D5B85FD` (Anker arrival, gate, market, hall, throne; throne vorläufig). Neues Werkzeug `WFGridBake` (`--bake-grid` in Tests/WorldForgeCoreVerification) backt ein gemessenes Raster ohne Unity. Wichtig für die Kunst: Der „Meshes“-Knoten der Pack-Szene ist 180° um Y gedreht (Welt = (−x, y, −z)); Core-lokal = Welt − (8, 136) m; die Szene nie laden (75.886 Instanzen), sondern kachelweise instanziieren. Evidence: RED `FAIL immergruen-long-road-opens-at-the-onward-anchor`, `FAIL immergruen-hero-fits-between-four-pillars`, `FAIL immergruen-hero-slides-into-a-narrow-lane`; GREEN Core `ALL PASS: 32719` (mit der privaten Karte: alle fünf Anker zu Fuß erreicht), WorldForge 15/15, Kompilierreplay Core/Runtime/EditMode/PlayMode ohne Fehler. Wolfram: 58.720 m² begehbar, Ankunft→Tor 36–51 s, →Thron 49–69 s. Nachtrag 9.12. abends: Der Owner hat dem König einen Thron gebaut (eigenes Meshy-Modell, privat unter `Assets/PrivateArt/Props/Meshy/Koenigsthron`). `Tools/Art/meshy/meshy_throne_setup.cs.txt` baut `ImmergruenThrone` (Mesh-LOD, 13 Stufen, 101.661 → 64 Dreiecke; Sitzmarke, Blick +Z) und `ImmergruenKingEnthroned` (Iron Crown Monarch, `Chair_Sit_Idle_M`); der Thron ist auf 2,40 m skaliert (Faktor 0,77), damit die Füße des Königs den Boden fast erreichen. Der Umhang des Königs ragt 0,6 m hinter die Lehne: Thron an eine Wand stellen. Nativ: `ImmergruenThroneArtTests` 2/2 (vorher rot 2/2). Stand der Core-Tests nach der Review-Korrektur: `ALL PASS: 32721`. Review-Nachträge (CodeRabbit, rot zuerst): `WFGridBake` nimmt nur Anker an, die der Kartenleser wieder liest (Texte bis 4096 UTF-8-Bytes, höchstens 65536 Anker); die Viertelschritte gelten über `SlidePlayer` auch für Kampfsystem v2 (Gehen und Ausweichen), außerhalb der Stadt unverändert ein Schritt. RED `FAIL grid-bake-reads-a-measured-grid-byte-for-byte`, `FAIL immergruen-hero-slides-into-a-narrow-lane-under-combat-v2`; GREEN Core `ALL PASS: 32722`, WorldForge 15/15. Unabhängige Rücklese: Subagenten-Prüfung des Core-Stands (ein Befund, behoben in `6aa026ad`); Logbuch-Commit `bae529d`, Entry-Blob `ca5eca6e`, SHA256 `8ca2a1c546c63d97be74700c90097b7e96d4d215d8a3cc85561de2ad298278d9` (getesteter Kopf `6aa026ad`; die Review-Nachträge danach sind lokal und in der CI geprüft, eine eigene Logbuch-Rücklese dazu steht als offener Blocker aus). Blocker/offen: Laufzeit bindet die Karte noch nicht an (Stadt im Build unerreichbar, bis die Kunst steht); Haupteditor liegt im Core hinter main (u. a. ohne Glockenlaterne) und muss vor der nativen Abnahme abgeglichen werden; Kunst-Bake, Thronsaal mit König, Torschluss, Gegner, Begleiter in der Stadt.
- 2026-12-09 [Aschenwacht · Serachs Stimme (Charon)] Owner-Entscheid: Serach spricht mit der TTS-Stimme Charon (Regie „hushed, ominous“), erzeugt im Werkzeug des Owners (Manus); der Owner hat alle 72 gelieferten Sätze angehört und freigegeben („nach Hören gehen, nicht wie es geschrieben aussehen würde“ – Whispers „Kräber“ für „Gräber“ ist gewollt). `SerachVoice` ordnet eine angezeigte Seite lückenlos und in Reihenfolge den Aufnahmen zu (längster passender Satz an Wortgrenze, Leerraum egal); fehlt ein Satz, bleibt die ganze Seite still. `AshenAtmosphere` hat dafür eine eigene Figurenstimme (Stimmenregler und Stumm gelten, 0,3 s Pause zwischen Sätzen, Musik wird gedämpft). `SerachVoicePresentation` spricht die offene Gesprächsseite (auch das Totenhain-Gedenken) oder den Zuruf im Vorhof, einmal je Seitenwechsel; Gesprächsende, Gebietswechsel und Spielende machen ihn stumm. Die WAVs (mono, 16 bit, 24 kHz) liegen privat unter `Assets/Resources/ARE/Voice/Serach` (gitignoriert) mit `serach-voice-index.txt`, erzeugt von `Tools/Audio/serach_voice_index.py` (prüft Namen, Format, Manifest-Prüfsummen; höhere Take ersetzt niedrigere). Stand: 72 von 131 Sätzen, 34 von 54 Seiten vollständig (erste Begegnung, alle Themen, alle Zurufe, Auftragsanfang); die übrigen 59 Sätze erzeugt der Owner mit Manus nach (`MANUS-UEBERGABE-serach-charon.md` im Logbuch). Evidence nativ im Haupteditor: `SerachVoiceTests` 5/5 (vorher rot 5/5), PlayMode `SerachSpeaksHisRecordedPageAndFallsSilentWhenTheTalkEnds` grün, Werkzeugtests 4/4 (vorher rot); Spracherkennung 65/72 wörtlich, Rest Gleichklänge. Kein Core-, Spielstand- oder Welt-Hash-Eingriff. Review-Nachbesserung (unabhängige Prüfung, alles rot zuerst): Barks bleiben stehen, bis ihre Aufnahme gesprochen ist (`SerachVoice.BarkSeconds`; Wolfram: 9 von 10 aufgenommenen Barks wurden vorher bis zu 2,9 s vor Satzende abgeschnitten); eine während einer App-Pause übergebene Seite beginnt beim Fortsetzen statt die Musik dauerhaft abzusenken; Musik weicht nur, wenn die Stimme hörbar ist (Stimmlautstärke > 0); auf Handelsseiten spricht Serach nur seine eigenen Worte, nicht die Ölfrage des Helden, Preise oder „Wärme: N“. `Tools/Audio/serach_voice_index.py` nimmt Teillieferungen an (installierte Takes bleiben, nur ein höherer Take ersetzt), verweigert Ausgabe = Lieferordner, stumme Aufnahmen und Tab/Zeilenumbruch im Text; mit den echten 72 Aufnahmen bytegleicher Index frisch und inkrementell. Nativ: EditMode `SerachVoiceTests` 8/8, PlayMode `FigureSpeechWaitsOutASuspensionAndSpeaksItsSentencesInOrder`, `SerachSpeaksOnlyHisOwnWordsOnTradePages`, `SerachSpeaksHisRecordedPageAndFallsSilentWhenTheTalkEnds` grün; Werkzeug 10/10. Getesteter Kopf `3287b8f2` (native Läufe im Haupteditor, Werkzeug, Kompilierreplay). Logbuch-Rücklese: Commit `a100c018`, Entry-Blob `904f311e`, SHA256 `f88d3a0eb2754ce1b6b8a65bc31c9c233d1f171a28c5ddf908ca3fd9ae8eb894`. Blocker: 59 von 131 Sätzen fehlen noch (Lieferung über Manus; deren Seiten bleiben still); APK-/Gerätelauf offen, der Owner hört im nächsten Testbuild.
- 2026-12-09 [Krypta · Hivemind-Dungeon-Baukasten · Schritt 2] Owner-Freigabe 9.12. („Ja klar super mach mal“): Die prozedurale Krypta (und die Reisehöhlen auf demselben 4-m-Raster) trägt das gekaufte Hivemind „Modular Dungeon“, privat unter `Assets/PrivateArt/HIVEMIND/ModularDungeon` (URP-Teil, 345 Dateien, Texturen Android 1024; nie committet). `HivemindCryptArt` (Menü ARE ARPG/Art/Hivemind/Build Crypt Visuals) baut dieselben Schlüssel wie `DarkFantasyCryptArt`: Boden, Wand mit Sockelband, Fensternische (B), Blendbogen (C), Medaillon mit Schädel und Kerzen (D), Kreuzpfeiler aus zwei Flachpfeilern (quadratisch, passt ungedreht an jede Ecke), Gittertor 3,9×2,8 m, Türbogen mit dem Schleier des alten Sets, Schrein, Requisiten 0, 1, 3–8 (neu 8: Kohlebecken mit Laternenflamme), Grabnischenwand, Gruftkerzen; Hängelaterne, Beinhaus-Säule und `DungeonProp2` (Stein mit Buch, zugleich das Reisespur-Buch der Wege-Kulisse ohne Ersatzschlüssel) bleiben vom Dark-Fantasy-Set. Architektur halb so groß (8-m-Kit auf 4-m-Zellen: Wand 3,75 m, Ecke 3,87 m), Requisiten in Originalgröße; je Teil eine Detailstufe, ein kombiniertes Mesh, URP/Lit-Kopien mit eingerechneter Umgebungsverdeckung (ORM-Rot × Kit-Stärke, linear wie im Kit-Graph, ins sRGB-Farbbild), Kit-Aufhellung über 1 gedeckelt, matt ohne Reflexe. Gestein je Ebene (27.11.) bleibt: Wand- und Bodenstein des Kits als getönte Materialkopie je Ebene (I moosig, II warmer Kalk, III kalter Schiefer; Kopie statt PropertyBlock, damit der SRP-Batcher bündelt). `DarkFantasyCryptArt.Owns`/`Rebuilds` geben Kit-Schlüssel frei, ihr Neubau überschreibt sie nicht; `EntryCombatArtBuilder` beachtet das, `ChamberArt` baut Kit-Nischen nur, wenn die Krypta selbst aus dem Kit ist; fehlt der Schleier-Werkstoff des alten Sets, warnt der Bau. Kein Core-, Spielstand- oder Begehbarkeitscode. Erkenntnis: Bei halber Größe passt die nächst-gröbere Detailstufe des Kits (gleiche Bildschirmgröße bei halber Entfernung): 454.162 → 331.659 Dreiecke je Ebene ohne sichtbaren Unterschied (das Kit hat echte LOD-Stufen, anders als frühere Pakete), Budget 500.000. Gescannte Knochenhaufen bleiben im Textur-Audit kantig (Stufe 5: 29°, 4: 28°, 3: 25° bei vierfachen Dreiecken; erlaubt 23°): günstigste Stufe behalten, als bekannte Meldung notiert. Evidence nativ im Haupteditor auf Code-Commit `b25b57724d` (alle geänderten Dateien im Haupteditor inhaltsgleich geprüft, Zeilenenden ausgenommen): `HivemindCryptVisualTests` 12/12 grün (vorher rot: 8/8 ohne Baukasten, Tönungsdeckel 1/1, Ebenenfarbe 1/1; nach der unabhängigen Prüfung rot 3/10 für Farbraum, Neubau-Regel und Prop2; nach CodeRabbit rot 1/12 für den Besitz erst nach veröffentlichtem Prefab), `DarkFantasyCryptVisualTests` 3 grün und 3 übersprungen (die Schlüssel gehören jetzt dem Kit), `PathDressingEditModeTests` 4/4; PlayMode `DressedCryptFacesItsWallsInward…` grün (vorher rot bei der Ebenenfarbe an `Dungeon_Wall_N_1_-4`, dann am PropertyBlock von `Dungeon_Floor_-1_5`; der Mittelgang wird jetzt am gebundenen Schlüssel `Art_DungeonWall` geprüft), 331.659 ≤ 500.000 Dreiecke; `BurialVaultIsDressed…`, `CaveSideChamber…`, `AnOldCryptSave…`, `ProceduralDungeonThreeFloors…`, `WorldForgePilot…` grün, `OpenedTreasureChest…` grün; explizites Textur-Audit Ebene 1: alle Kit-Module bestehen bis auf 4 Knochenhaufen, die übrigen Meldungen sind Altbestand (Gegner, Fallenplatten-Platzhalter, Laterne und Schleier des Dark-Fantasy-Sets); Wolfram 8/8 Maßprüfungen; Kompilierreplay 0 Fehler. Unabhängige Rücklesung: GitHub-CI auf PR-Kopf `4c2745028d` (Core deterministic verification und Neural-Hub-Prüfungen grün; der lizenzierte Unity-PlayMode-Runner wurde übersprungen), Subagenten-Review und CodeRabbit auf `10c29f22`. Die Unity-Ergebnisse oben sind nur im Haupteditor belegt, nicht unabhängig. Blocker für die Abnahme: Tablet-Messung (Schritt 3) und Owner-Sichtprüfung in der nächsten APK; Höhlen und Seitendungeons der anderen Regionen folgen (Schritt 4).
- 2026-12-09 [#182 · Serach · eine kanonische Flammenentscheidung] Die drei vom Owner benannten Möglichkeiten `Preserve`, `Extinguish` und `Carry` sind jetzt ein einziger kanonischer, irreversibler Zustand `SerachFlameState` (Sektion `serach.flame`, Identität `resident.serach`): Default `none` ohne Sektion, sonst exakt `1,p`, `1,e` oder `1,c`. `CanChangeTo` erlaubt nur Default→eine Entscheidung und die idempotente Selbstkante; jede konkrete Entscheidung ist terminal, kein Wechsel, kein Zurücksetzen. `SetSerachFlame` ist `internal`, verlangt die Erstbegegnung und hat keinen Produktionsaufrufer; `RestoreSerachFlame` prüft kanonisches Token und Erstbegegnung in der Ladekette nach `RestoreSerachPerson`. Alte Saves ohne Sektion bleiben bytegleich, gefälschte Tokens und Entscheidungen vor der Erstbegegnung werden abgewiesen. Der Zustand ändert weder Person, Quest, Vertrauen noch Erinnerung. Wolfram bestätigt die 4×4-Adjazenzmatrix (Ausgangsgrade 4/1/1/1, kein Rückweg zu `none`); Serena löst `SerachFlameState` samt 55 Referenzen auf und zeigt `SetSerachFlame` nur in den neuen Tests sowie `RestoreSerachFlame` genau einmal in `SaveSections.cs`. Evidence auf Code-Commit `087937b8`: RED zuerst an der Übergangsmatrix (`serach-flame-four-state-graph-matches-the-wolfram-adjacency-matrix`), danach `ALL PASS: 32551` (Baseline 32530, +21), lokale Gates grün, `git diff --check` sauber. Offen: konkrete Trigger, Zeitpunkte, Weltfolgen und Kapiteltexte bleiben #182; nativer PlayMode-/Unity-Lauf bleibt #183.
- 2026-12-09 [#180 · Serach · ein kanonischer Personenstatus und Postquesten-Dialog] `resident.serach` hat jetzt genau drei darstellbare Zustände: Dochtwächter/lebend (keine Sektion), Mensch/lebend (`serach.person=1,ha`) und Mensch/tot (`1,hx`). `SerachPersonState` prüft Kanonik, speichert nur Nicht-Default-Zustände und erlaubt ausschließlich die monotonen Übergänge W→W, W→H, H→H, H→D, D→D; Wiederbelebung, Rückverwandlung und Tod als Dochtwächter werden abgewiesen. `RestoreSerachPerson` verlangt Erstbegegnung und ein kanonisches Token; 28 alte Saves bleiben bytegleich. Dialog, Lore-Angebote und Barks verlangen Leben; die tote Figur bleibt im Archiv, wird aber ausgeblendet und schweigt. Nach dem Laternenauftrag liefert `SerachDialogueState` `post_revelation`, und die Weltzeile öffnet mit der bereits veröffentlichten `return.good|neutral|dark.reply` statt der Erstbegegnung. Erkenntnis: Der Wolfram-Zustandsgraph und der Seed-91-Barkvektor bestätigen die Implementierung unabhängig; nach Installation der .NET-10-Laufzeit und Neustart des Serena-MCP-Prozesses löst der C#-LSP `SerachPersonState.CanSpeak`, `SerachDialogueState` und `CompletedLineKey` samt Referenzen auf. Evidence auf Code-Commit `76439860`: Core zuerst rot (`serach-ember-good-counters-kept-apart-and-variant-stored`), danach `ALL PASS: 32530` (Baseline 32367, +163), lokale Gates grün, `git diff --check` sauber; Wolfram-Beleg und Serena-Abfragen im Evidenz-Logbuch. Offen: konkrete Übergangsbedingungen für Menschwerden/Tod bleiben #182, nativer PlayMode-/Unity-Lauf und Abnahme bleiben #183; kein Produktionsaufruf von `SetSerachPerson`.
- 2026-12-09 [Meshy · Roter Ahnengeist und Glühfehler] Der Owner liefert den roten Ahnengeist („rot glühender Wikinger-Ahnengeist“): Er erscheint nach der Tötung des menschgewordenen Serach, spricht für die Roten und verschwindet (Lore #182/#192; im Spiel noch nicht gebaut). Er ist als Privat-Prefab `RoterAhnengeist` vorbereitet: Rede-Animator, leuchtet in seinen eigenen Farben, ohne Waffe, weil seine Axt-Haltung am fingerlosen Rig nicht sicher zu greifen war (die Axt ragte 0,26 m in den Boden). Dazu ist der König von Immergrün importiert; sein Prefab kommt mit dem Thronsaal. Erkenntnis: URP behält `_EMISSION` bei einem neu angelegten Material nur mit emissivem GI-Flag; mit `None` geht das Leuchten beim Speichern verloren (nachgestellt mit zwei Wegwerf-Materialien). Beide Bauskripte setzen jetzt `RealtimeEmissive`. Evidence: EditMode `MeshyEnemyArtTests` rot auf dem alten Materialzustand („The ghost keeps its cold glow“), danach 6/6 im Haupteditor, inklusive Ahnengeist-Test.
- 2026-12-09 [Wildwood · Meshy-Figuren des Owners] Owner-Entscheide: Der Grabenplünderer trägt den Ashen Sentinel, der Moorhenker den Abyssal Warden (Wildwood-Elite), der Hüter der Seitenkammer den Rustbound Sentinel; damit hat jeder der sechs Wildwood-Gegner ein eigenes Modell. Der Geist geplagter Seelen ist als Prefab gebaut; Ort und Regeln im Herrenhaus legt der Owner noch fest. Die originale Glockenwacht am Hof bleibt (Aschenwacht-Vorlage). Nur die Art-Schlüssel in `ResourceLandEncounters.Watch` ändern sich; Namen, Posten, Werte und Spielstände bleiben. Die Figuren (Meshy AI, Unity-Humanoid, eigene Animationen) und ihre Prefabs sind Privat-Kunst; Bauweg in `Tools/Art/meshy/` (Import, URP-Material, Animator nach dem `EntryEnemy2`-Vertrag, fehlende Clips per Humanoid-Retargeting, Schlag aus der schnellsten Handbewegung getaktet, Waffen aus den Spielwaffen an den Handknochen). Erkenntnis: Vor der Aussage „hat kein Modell“ alle Art-Schlüssel und Kulissen prüfen; zweimal lag ich falsch (Glutwächter `EntryEnemy3`, Glockenwacht in `EntryCourtWorld`). Wolfram: die drei getauschten Gegner 76.291 → 42.780 Dreiecke (−44 %). Evidence: Core-Roster-Test rot zuerst (`wildwood-watch-six-distinct-figures`), dann Core grün; EditMode `MeshyEnemyArtTests` 5/5 (Roster rot zuerst); PlayMode Hüter als Rustbound mit Axt in der rechten Hand (rot zuerst). Nachtrag nach Review: Der Hüter-Check im PlayMode-Test greift nur, wenn die Meshy-Figur vorhanden ist; ohne sie läuft der Wächtertest über den Rückfall (rot/grün nachgewiesen durch Ausblenden des Prefabs). Code-Stand: `568cf2e0` plus dieser Nachtrag. Unabhängige Rücklesung: GitHub-Core-CI auf `568cf2e0`, Actions-Lauf 48290981931, ohne private Kunst und Karte; die Figuren-Tests (EditMode, PlayMode) sind nur lokal im Haupteditor belegt. Privat-Kunst-Kennung (SHA-256, 12 Zeichen): Prefabs MeshyAshenSentinel ff5c1fd1efd0, MeshyAbyssalWarden 8d80e1f3517f, MeshyRustboundSentinel 223668587708, MeshyGeist 26c69a5e42e0; FBX Ashen fe5109d6b9d9, Warden 55caed661a39, Rustbound 3a41933fa79f, Geist 00f2de0388d2. Offen: der Geist (Ort, Werte, Geister-Shader), Treffer-Reaktionen (keine Clips), die Waffenlage nur rechnerisch geprüft, Tablet-Abnahme im nächsten APK, Meshy-Nutzungsrechte je Tarif vor einem Store-Release.
- 2026-12-09 [#280 · Schritt 2–3 · Herrenhaus im Wildwood begehbar] Das Hivemind-Herrenhaus (Prefab `Mansion_Hivemind` in PrivateArt, nie committet) steht als Original-Ganzes auf der Mansion-Route bei Wurzel 452968/559225, 12°; Erdgeschoss −8,4 m = Welt 65,5 m. Die Begehbarkeit liest der Core aus dem gebackenen 250-mm-Raster `MansionLayout.cs` (280×240 Zellen, aus `Tools/Art/mansion/`), nicht aus Collidern; neuer Vorplatz 481814/560251 auf der Veranda, Hüter-Posten 504123/564199, ein Anbau verbindet die Küchentür mit dem Westflügel. Alte Spielstände (alter 14-m-Vorplatz, alte Räume, alter Hüterkampf) lesen wie geschrieben und setzen am neuen Vorplatz bzw. Posten fort. Erkenntnisse: (1) Nichts am Haus darf statisch sein – das Wildwood wird nach dem Laden um +2048 m verschoben, statisches Batching ließe die Meshes am Autorenort (unsichtbar); der PlayMode-Wächtertest fand das über veraltete Renderer-Bounds. (2) Der Hausknopf gilt nur auf Boden, der auf der Zielroute begehbar ist (`CanSetMansion`), sonst strandet man in der Halle. (3) Aus mehr als 6 m außerhalb der Mauern werden die Räume gar nicht gezeichnet (`forceRenderingOff`); ihre gröbste Stufe allein kostete am Vorplatzweg ~190.000 Dreiecke. (4) Ein voller Schritt (620 mm) sprang über einstellige feste Rasterzellen (112 Paare); `ClearPath` prüft jetzt Zwischenpunkte. (5) In der neuen Küchentür stand noch die Glaseinheit des alten Fensters; entfernt, Raster neu gebacken (+14 Türzellen). Evidence auf Code-Commit `4f44a515`: Core 32.517 Prüfungen, ohne private Karte (wie CI) 32.364 (rot zuerst: Vorplatz-/Rundreise, Verlassen-in-der-Halle, Anbautür, dünne Wand), EditMode 2/2 mit Budget ≤350.000 Dreiecke/≤800 Renderer in 10 Ansichten, PlayMode Mansion 7/7 nativ im Haupteditor, Kompilierreplay 0 Fehler; unabhängige Prüfung (Subagent, 3 Funde) und CodeRabbit (14 Funde, 13 behoben, 1 mit Probe-Backlauf begründet abgelehnt) auf PR #281; Logbuch-Eintrag 20261209T0800Z. Unabhängige Rücklesung: GitHub-Core-CI auf `2cd6fd4d` (Code = `4f44a515` + dieser Eintrag), Actions-Lauf 48275507724, `ALL PASS: 32364` ohne private Karte, identisch mit dem lokalen Lauf ohne Karte; die kartenabhängigen Prüfungen (Laufrouten, Verlassen) und PlayMode sind nur lokal belegt (private `Wildwood.bytes`, Haupteditor), nicht unabhängig zurückgelesen. Offen: Schritt 4 Westflügel-Fassade, Schritt 6 Dauernacht-Licht, Türblätter Nordtüren, Schritt 7 Texturaudit/Leistung; Tablet-Abnahme durch den Owner im nächsten APK.
- 2026-12-08 [#277 · Schritt 1 · Heiltrank-Flasche] Alle Heiltränke liegen in der Flasche: ihre Ladungen sind die Heiltrank-Zähler von `CraftingState`, Kapazität 1/2/4/6 auf Stufe 0–3 (`HealingFlask.cs`), ein neues Spiel startet mit einer Mittel-Ladung. Einziger Eingang `AddPotion` (voll = false): Brauen wird vor dem Materialverbrauch abgelehnt, Serachs Öl zeigt `FlaskFull` („Flasche voll“, keine Wärme). Rastpunkt = Neustart am Checkpoint nach einer Niederlage (`RestAtCheckpoint`): leere Plätze werden Mittel, gebraute Stufen bleiben. Abschnitt `flask` erst ab Stufe 1, Restore-Schritt, Welt-Hash nur bei vorhandenem Abschnitt; Altstände laden bytegleich, der erste Simulationsschritt gibt überzählige Tränke als ihr Rezept zurück (je 2 Aschenflieder + 1 Glutklee). Erkenntnis: Das Spiel hat keinen eigenen Rastort; der Krypta-Schrein heilt nur den Körper. Zwei Core-Tests setzten unbegrenzte Tränke voraus und bekommen eine größere Testflasche. Evidence auf Code-Commit `4a9b7bb3`: Core zuerst rot gegen Platzhalter („flask-capacity-level-0-holds-1“), danach 32.236 Prüfungen (+100), Kompilierreplay 4/4 ohne Fehler und ohne neue Warnungen. Offen: native PlayMode-Läufe (neu `HealingFlaskDrinksRefillsAtTheRestPointAndRefusesABrewWhenFull`, angepasst `SerachTradeSellsTheOilForWarmthEarnedOnFoot`), Brauen ohne Spielweg, Gerät.
- 2026-12-08 [#204 · Paket A · Siedlungsregeln] Owner-Entscheide umgesetzt als reine Ganzzahlregeln in `SettlementRules.cs`: Produktion additiv 10.000+500·u Bp mit gespeichertem Zwanzigstel-Rest (§6.3), HP₀+335·u, G₀+floor(u/3) Wachplätze, Höchststufe 12·(k+1) je New-Game+-Durchlauf, Wiederbelebung 10×höchster Skill (Level 0 gratis), Zuzug 500 Rationen nur bis Betten+Überbelegungs-Spielraum. HP₀, P₀, G₀, Spielraum und Kosten bleiben Parameter, ungültige Eingaben werfen. Plan für Zuständigkeiten/Save-Migration in `docs/SETTLEMENTS.md` (bestehende Owner erweitern, Wirtschaft Rev. 3 mit träger Hebung, Leser 1/2 bleiben). Erkenntnis: Wirtschafts-/Bau-Owner seit 16a4b62c unverändert; Wildwald parkt die Dorfuhr und füllt Spielerrationen – beides vor Paket D/E zu klären. Evidence: Core zuerst rot gegen Platzhalter („settlement-production-additive-0“), danach 32.136 Prüfungen (+93, nach unabhängigem Review ergänzt: feste §6.3-HP-Tabelle, gekoppelte Rest-/Bp-Konstanten, Überlauf- und Negativfälle), Kompilierreplay Core/Runtime/PlayMode/EditMode 0 Fehler. Plan nach Review präzisiert: Produktionsrest je Gebäude/Ware im Save, siedlungsunabhängige Personen-ID statt resident.village.N, NG+-Übernahme und kumulative Obergrenze nur abgeleitet (Owner bestätigt vor NG+-Integration). Offen: keine Laufzeitdarstellung (reine Regeln), New-Game+-Zähler existiert noch nicht (k=0).
- 2026-12-08 [Aschenwacht · Serach · Handel gegen Wärme · #181] Owner-Entscheide umgesetzt: Wärme nur aus Taten, abgeleitet aus `SerachNamesPreserved` + `SerachEmbersReturned` (0–6, `SerachWarmth.Earned` summiert benannte Quellen; eine spätere Quelle ist ein neuer Enum-Wert, Questcode bleibt unberührt). Preise Laternenöl 2 (wiederholbar), Serachs Messinganhänger 4, Laternenkern 5 (einmalig). Öl = kleiner Heiltrank (200 LP wie der Krypta-Schrein) im bestehenden Trankvorrat, getrunken über die bestehende Flasche; Anhänger = neue übergebene RegionalRelic-Zeile `S_Messinganhaenger` am Gürtel (teilt den Platz mit dem Grubenlicht), 150 Bp Schutz nur getragen (Leder in einem 10-%-Platz); Laternenkern nur verbucht, Runtime-Heldenlicht 2,4/8 m statt 1,8/6,5 m. Gespeichert nur die Ausgabe in `serach.warmth` („1,S,O,P,C“, S explizit, Preise an Version 1 gebunden), erst ab dem ersten Kauf; `RestoreSerachWarmth` nach `RestoreChildChapel` (Kanonik, Summe, Treffen, ausgegeben ≤ verdient, Anhänger genau mit Beleg, zusätzlich in Ständen ohne Abschnitte), Welt-Hash nur bei vorhandenem Abschnitt. Handel erst mit angenommenem Auftrag und ohne wartenden Bericht/Rückkehr (Quest vor Handel, Begrüßung bleibt ≤ 8 Zeilen); Handelsseite ≤ 5 Zeilen, Kauf auf dem nächsten festen Tick mit SaveCharacter, Texte Kapitel 10 wörtlich als Core-Konstanten, „Bei hoher Reputation“ weggelassen. Evidence auf Code-Commit `c032769a`: Core zuerst rot („serach-trade-nothing-without-deeds-5“), danach 32.038 Prüfungen, Kompilierreplay 6/6. Offen: nativer PlayMode-Lauf (`SerachTradeSellsTheOilForWarmthEarnedOnFoot` nur kompiliert), Panelhöhe und helleres Licht nicht auf dem Gerät gesehen, Anhänger ohne eigenes Modell/Icon (Namensfeld), unabhängige Rücklesung.
- 2026-12-08 [Aschenwacht · Hof jederzeit] Owner-Entscheid (zweite Runde am 8.12.): Der Hof ist jederzeit erreichbar, auch nach begonnener Reise hinter Aschenzoll; die Zwischenregel aus #271 (Tor nur bei laufendem Laternenauftrag) ist überholt. `CourtLore.cs` prüft `Journey.Active` an keiner der drei Stellen mehr (Tor im Dorf, Hofbetreten, Laden eines Hof-Stands). Evidence auf Code-Commit `e42b52df`: Core-Test zuerst rot auf der alten Regel („court-return-gate-opens-without-quest“), danach Core 31.935 Prüfungen und Kompilierreplay 6/6; der Test betritt den Hof nach begonnener Reise ohne Auftrag, mit offenem Angebot, nach Ablehnung, während des Auftrags und nach dem Abschluss und liest jeden Stand bytegleich zurück; ein kaputtes Quest-Token wird weiter abgewiesen. Offen: nativer PlayMode-Lauf dieses Wegs, wartender oder gefallener Gefährte im Hof nach begonnener Reise, die Wildwald-Ausflugssperre nach begonnener Reise (`ResourceLandRouteState.cs`, nicht Teil des Entscheids).
- 2026-12-08 [Aschenwacht · Serach · Hof-Rückkehr] Owner-Entscheid 2 A (#179): Der Hof bleibt bei laufendem Laternenauftrag erreichbar, auch nach begonnener Reise hinter Aschenzoll. Befund vorher: Aus allen Gebieten bis Aschenzoll kam man schon zurück (der Hof wird immer vom Dorf aus betreten); nur `Journey.Active` schloss das Südtor dauerhaft, an drei Stellen in `CourtLore.cs`. Regel jetzt: Nach begonnener Reise öffnet das Tor, solange `SerachQuestStatus == "active"`; ohne Auftrag, mit offenem Angebot, nach Ablehnung und nach dem Abschluss bleibt es zu wie bisher. Ein Hof-Stand mit begonnener Reise lädt nur mit laufendem oder dort gerade abgeschlossenem Auftrag (der Wanderer steht nach dem Abschluss noch im Hof); gefälschte Hof-Stände mit Angebot oder Ablehnung werden abgewiesen. Kein neuer Ort, kein neues Feld, alte Stände laden unverändert. Evidence auf Code-Commit `579e912b`: Core-Test zuerst rot („court-return-gate-opens-while-the-quest-runs“), danach Core 31.930 Prüfungen und Kompilierreplay 6/6; der Test betritt den Hof mit begonnener Reise, liest das Nordgrab, geht ins Dorf und zurück, schließt den Auftrag mit allen drei Funken ab und findet das Tor danach wieder verschlossen. Die Dorf-Ausgangslage nach der Reise ist eine gekennzeichnete Fixture (Reisebefehl statt des langen Rückwegs). Offen: nativer PlayMode-Lauf dieses Wegs, unabhängige Rücklesung, wartender oder gefallener Gefährte im Hof nach begonnener Reise.

- 2026-12-08 [Aschenwacht · Totenhain · Gedenkgrab] Eigenständiges Gedenkgrab nach Owner-Auftrag (#266): zerbrochener Stein am Südfuß der Totenesche nördlich des Gartentors (Stein −48,0/18,4 m, weiße Blume −48,75/18,35 m westlich daneben, Lesereichweite 2,2 m), beides auf nie begehbarem Baumgrund; Begehbarkeit und Spielstandformat bleiben unverändert. „Lesen“ zeigt die Inschrift, eine zweite Seite ihre Geschichte. Serach antwortet auf ihren Namen nur dem, den er kennt und der den Namen in diesem Aufenthalt gelesen hat. Lesen und Fragen schreiben nichts: kein Quest-, Funken-, Abschluss-, Vertrauens- oder Spielstandwert; der Lesestand lebt nur in der laufenden Simulation (weder gespeichert noch im Welt-Hash), nach Neuladen, Tod oder Hofwechsel wird neu gelesen. Keine Queststation wurde umgewidmet, das Nordgrab bleibt namenlos. Der Wortlaut ist der freigegebene Text des Owners (`TotenhainMemorial`), im Core-Test per Prüfsumme gebunden. Kunst privat über `ARE ARPG/Art/Build Gedenkgrab`: der originale Bruchstein und ein einzelner Stiel der Nieswurz mit weißer Blüte, weil kein installiertes Kaufpaket eine einzelne weiße Blume enthält; Musterprüfung Stein „im gemessenen Muster“, Blüte „REVIEW“ (Weiß ist in der Bewuchs-Familie neu). Ohne private Kunst stehen einfache Formen. Erkenntnis: Die Wurzeln der Totenesche reichen nach Südosten bis 3,9 m, nach Südwesten ist der Boden frei. Evidence auf Code-Commit `1a2b6155`: Core 31.899 Prüfungen, Kompilierreplay 6/6; nativ im Haupteditor zuerst rot („The memorial stands in the court“), dann grün: Lesen vor dem ersten Treffen, bei laufendem Laternenauftrag, nach Szenen-Neuladen und nach Tod und Neustart, jeweils ohne Speicheränderung; Kunsttest grün. [Bild aus der Spielkamera](docs/evidence/totenhain-gedenkgrab-20261208/gedenkgrab.jpg). Offen: unabhängige, an den Commit gebundene Rücklesung der Belege, vollständige native Suite, APK und Gerät.

- 2026-12-07 [Wildwald · Spielstandfamilien · Beuteherkunft] Historische Layout-1-/24er-Stände werden über Header und alle Gegnerzeilen einschließlich Toter eindeutig gelesen und mit 3/4 geschrieben; neue Layout-2-/24er-Läufe bleiben 5/6. Fremdseed-Beute folgt der tatsächlichen 16-/24er-Familie. Erkenntnis: Header 3/4 allein unterscheiden beide historischen Familien nicht. Evidence zum integrierten Main `88692b90` (Quellbaum `326a26e6`): 31.835 Core-Prüfungen, 15/15 native Zieltests; Vollsuite 248 PASS / 61 FAIL / 62 SKIP, alle bisherigen 369 Urteile unverändert. Serach-Reise PASS, neuer PrivateArt-Fall SKIP; Gesamtstatus weiterhin rot. [Integrationsnachweis und Beleggrenzen](docs/evidence/woodland-density-20261207/main-886-acceptance.md).

- 2026-12-07 [Aschenwacht · Serach · Erinnerungsfunken] Nach der Annahme in der Reihenfolge der Vorlage (sie bindet die Ordinalzahlen an die Orte, „Der dritte Funke lag in einem offenen Grab“): Namen am zerbrochenen Nordgrab lesen (Bruchstein der nördlichsten Totenhain-Beetreihe, x -104/z 37 m), Funke an der Glockenwacht (Figur -0,41/58,26 m), in der geöffneten Kinderkapelle (0/65,4 m, nur von innen), im offenen Grab (Truhengrab -54/-11 m), je 2,2 m Reichweite. Je Funke die Owner-Wahl vom 7.12.: Namen aussprechen und nehmen / ohne Aussprechen nehmen / Namen auslöschen (Funke verloren). Rückkehr: zuerst Serachs offene Berichte (Kapitel 6, nur über genommene Funken, je einmal), dann die Variante (gut: alle Namen gesprochen; neutral: alle Funken zurück, ein Name übergangen; dunkel: ein Name ausgelöscht), dauerhaft gespeichert. Texte wörtlich aus Kapitel 6–7 (20 Fadenwerk-Knoten, Vertrag Serach.v2, die fünf Zieltexte jetzt veröffentlicht und im Hof als Ziel angezeigt); Glutpunkt nur am aktuellen Ort, ohne Collider. `serach.quest` Version 2 `2,a,BCG,H`/`2,c,BCG,H,E` (Version 1 byte-gleich, Altstände aus f60219a samt Welt-Hash als Fixture); names_preserved und embers_returned getrennt (embers_returned erst bei der Rückkehr). Serachs Gedächtnis bekommt `serach.name.spoken|extinguished.*`, `serach.ember.returned.*`, `serach.quest.completed.*` (Quest, Self); das Laden prüft Token, Gedächtnis und offene Kapelle gegeneinander. Evidence: Core 30.335 (Basis 30.026), `SerachEmberTests` 309 mit echten Wegen und Laden nach jedem Schritt, Kompilierreplay 6/6 ohne Fehler, Editor-Datei einzeln gegen das Fadenwerk-Paket kompiliert. Nicht nativ ausgeführt: PlayMode `SerachEmbersAreWalkedReportedAndReturnedAcrossReload`, `SerachEmberPlacesSitOnTheirCourtArt` (PrivateArt), EditMode Fadenwerk-Tests; Hof nur in Akt 1–2 erreichbar (offene Owner-Frage).
- 2026-12-07 [Akt 10 · Rotwellen-Fjord · WorldForge · Speicher] Fjord und Klippenburg aus dem Haupteditor (`refs/editor/sicherung`, `FjordRoute`) als gebackene WFMAP-Karte statt Core-Plan (Owner-Entscheid): Plan `WFRotwellenFjordPlan` → `WFPlanBake` → `Resources/ARE/RegionalMaps/fjord.rotwellen.v2.bytes` (v2 mit Gebäudeankern Name + Grundriss), Hash `EF8F886F1C9BEC72`, reproduzierbar mit `WorldForgeCoreVerification -- --bake-fjord`. `BorderlandMaps(road, mill, fjord)`: in Akt 10 gilt östlich x −14 m die alte Station, westlich die Karte (Spielerradius, Sicht, Teilräume aus Zonenankern). Spielstand: Abschnitt `fjord.v1` (Wert = Karten-Hash) nur, solange eine gespeicherte Akt-10-Position im Fjord liegt; nur mit ihm sind Wald-/Gefährtenpositionen bis ±140 m erlaubt, ohne die Karte wird er abgelehnt. Alte Stände laden byte-gleich. Unabhängig vom AC23-Präfix, also verträglich mit dem späteren Neubacken von Weg/Mühle. Präsentation im selben Branch (Owner: Core und Präsentation werden zusammen gemergt): `FjordPresentation` bindet die private `FjordCastleRoute` (gebaut von `FjordBaukunst` aus den gekauften Kits) oder Primitive aus `FjordLayout`, Raum-Culling, höchstens zwei Feuerlichter, Horizontplatten `fjord_*` (öffentliches Werkzeug `Tools/Art/weltferne`, byte-gleich nachgebaut). Tod im Fjord: Wiedereinstieg an der Station (Owner). Wachposten folgen getrennt.
- 2026-12-07 [Akt 10 · Rotwellen-Fjord · WorldForge · Speicher] Fjord und Klippenburg aus dem Haupteditor (`refs/editor/sicherung`, `FjordRoute`) als gebackene WFMAP-Karte statt Core-Plan (Owner-Entscheid): Plan `WFRotwellenFjordPlan` → `WFPlanBake` → `Resources/ARE/RegionalMaps/fjord.rotwellen.v1.bytes`, Hash `AB9A36FB6A9605D6`, reproduzierbar mit `WorldForgeCoreVerification -- --bake-fjord`. `BorderlandMaps(road, mill, fjord)`: in Akt 10 gilt östlich x −14 m die alte Station, westlich die Karte (Spielerradius, Sicht, Teilräume aus Zonenankern). Spielstand: Abschnitt `fjord.v1` (Wert = Karten-Hash) nur, solange eine gespeicherte Akt-10-Position im Fjord liegt; nur mit ihm sind Wald-/Gefährtenpositionen bis ±140 m erlaubt, ohne die Karte wird er abgelehnt. Alte Stände laden byte-gleich. Unabhängig vom AC23-Präfix, also verträglich mit dem späteren Neubacken von Weg/Mühle. Offen: Präsentation (Burg, Horizont) und Wachposten als Folge-PRs; bis dahin ist der Fjord begehbar, aber unsichtbar.
- 2026-12-07 [Gefährte · Neustart · Tod · alle Gebiete] Owner-Entscheid 7.12. (Option A): Nach Tod und Neustart erscheint ein folgender, lebender Gefährte neben dem Spieler wie beim Gebietswechsel. Core `ArenaSimulation.RejoinCompanionAfterRestart()` (NpcForgeCompanion.cs) auf der neuen Simulation: nur `Following`, `Health>0`, anwesend → `BindCompanion(passageArrival: true)` (Position und Previous, deterministisch); wartende/entlassene/tote Gefährten bleiben, wo sie sind. `ArenaRuntime.Restart` schreibt wie bisher erst den verifizierten Neustartstand, baut die neue Simulation, ruft die Core-Methode und speichert nur bei Versetzung einen normalen Stand nach (`SaveCharacter`); keine eigene Positionslogik, kein neues Spielstandformat, alte Stände unverändert. Nachweise gebunden an den Code-Commit dieses Eintrags (Branch fix/gefaehrte-neustart auf main 077de420): Core 30.119 → 30.160 (`CompanionRestartTests`: Straße ohne/mit Grenzlandkarten, Station Akt 10 ohne/mit Karten, Kontrollen wartend und solo; RED vor der Korrektur: `companion-restart-hunter-was-far-and-rejoins-road`), Kompilier-Replay 6/6 ohne Fehler. Fjord (#259) noch nicht auf diesem Stand: dort fehlt der Test Tod im Saal → Station, Jäger daneben, Stand ohne `fjord.v1`.
- 2026-12-07 [Reise · Krypta · Kammer-Kulisse · Präsentation] Gestaltungsquelle: Owner-Vorgabe 7.12. (genehmigt). Höhlen-Seitenkammer (`JourneyCaveLayout` Revision 2) = ehemaliger Zufluchtsort, natürlicher Fels, ausdrücklich kein Krypta-Look: Erdboden und Felswände statt Kryptaplatten, Wurzeln, zwei alte Lagerstätten, zerbrochene Gefäße, erloschene Feuerstelle, kein neues Licht; Truhe = einfache eisenbeschlagene Holztruhe (`AshChest`). Gruftkammer (`CryptDungeonLayout` Revision 3) = religiöse Bestattung: Mauerwerk mit Grabnischen-Wänden, Tumben, Knochen, Beinhaus-Säule, schwache Kerzen mit genau einem kleinen Punktlicht ohne Schatten; Truhe = schwere ornamentierte Reliquientruhe (`DungeonTreasureChest`) auf Sockel. Andere Truhen unverändert. Code: `ChamberDressingPresentation.cs` (Wurzeln `Journey_Cave_Side_Chamber`, `Dungeon_Burial_Vault`), Haken `chamber` in `DungeonTiles`; alles an Wänden, deterministisch aus Layout/Seed, ohne Collider/Skript; ältere Revisionen ohne Kulisse. Kunst: gekaufte Pakete zuerst (Owner 7.12.) – Werkzeug `ARE ARPG/Art/Chambers/Build Chamber Visuals` (`ChamberArt.cs`) und drei neue Teile in `DarkFantasyCryptArt`; ohne Kunst Primitive mit `RoughSlate`. Kern, Begehbarkeit, Beute, Spielstand, Welt-Hash unverändert. Evidence: `ChamberDressingRuntimeTests` (3), Kompilierreplay 0 Fehler, Core 27.898. Nicht ausgeführt: PlayMode im Editor, Bau der neuen Kunstschlüssel, Fotoprobe.
- 2026-12-07 [Wald Akt 8 · Kammweg · Wildwald · Pilgerpfad · Kulisse] Gestaltungsquelle: Owner-Vorgabe 7.12. (Kammweg = alter Ausweichweg für Reisende, Händler und Pilger um Hauptweg und Aschenzoll: schmaler felsiger Höhenweg, verwitterte Wegmarken, Mauerreste, verfallene Rastplätze, erloschene Laternen, Spuren früherer Reisender, Mondblick; Pilgerpfad = älter als das Herrenhaus, vor dem Aschenfall, Weg zu alten Andachtsstätten: gebrochenes Pflaster, Moos, verwitterte Pilgersteine, kleine Andachtsnischen, Kerzenreste). `PathDressing` plant reine Bildteile deterministisch: `PlanRidgeTrail` aus `WoodlandLayout` nur bei `HasRidgeTrail` (Revision 2) auf Dickichtzellen neben dem Weg, Teile unter der Vegetation ihres Wald-Abschnitts, an Rastplätzen entfällt nur der Randfelsbrocken; `PlanPilgerpfad` aus den 366 Ecken des privaten Pflasters (nur wenn es bindet) neben dem Pflaster, Halter `Wildwood - Pilgerkulisse` unter `Wildwood - Pilgerpflaster`. Nach der ersten Fotoprobe (nahe Verfolgerkamera ist maßgeblich, nie Draufsicht): Kammweg-Teile stehen im äußeren Meter des Wegs (`RidgeMargin` 0,9 m, Dickicht direkt dahinter), größer; Pilgerpfad in Stationen alle 8–10 m. Kunst: Menü „ARE ARPG/Art/Wege-Kulisse“ (`WegeKulisseArt`) backt private `Weg*`-Prefabs aus importierten gekauften Paketen (Daniel Mistage SFNP_Runestone ohne Glühsubmesh als aufrechte Pilger-/Wegsteine, RockMoss; Stylized Dark Fantasy: Votivstation, Kerzen in warm-dunklem Wachs, Bruchpflaster); Laufzeit-Rückfall `A|B` auf ältere Schlüssel (DungeonProp*, AshBrokenWall, AshRuin, AshCrate, OldMillLantern; weiße Kerzen werden zur Laufzeit dunkel getönt), sonst kollisionsfreie Primitive; keine Collider/Skripte/Lichter, Laternen und Kerzen kalt, keine Schatten an Kleinteilen. Kein Core-, Spielstand- oder Welt-Hash-Eingriff. Bessere Katalogkandidaten (Hivemind, HDRP, nicht importiert) nur benannt.
- 2026-12-07 [Wald Akt 8 · Kammweg · Wildwald · Pilgerpfad · Kulisse] Gestaltungsquelle: Owner-Vorgabe 7.12. (Kammweg = alter Ausweichweg für Reisende, Händler und Pilger um Hauptweg und Aschenzoll: schmaler felsiger Höhenweg, verwitterte Wegmarken, Mauerreste, verfallene Rastplätze, erloschene Laternen, Spuren früherer Reisender, Mondblick; Pilgerpfad = älter als das Herrenhaus, vor dem Aschenfall, Weg zu alten Andachtsstätten: gebrochenes Pflaster, Moos, verwitterte Pilgersteine, kleine Andachtsnischen, Kerzenreste). `PathDressing` plant reine Bildteile deterministisch: `PlanRidgeTrail` aus `WoodlandLayout` nur bei `HasRidgeTrail` (Revision 2) auf Dickichtzellen neben dem Weg, Teile unter der Vegetation ihres Wald-Abschnitts, an Rastplätzen entfällt nur der Randfelsbrocken; `PlanPilgerpfad` aus den 366 Ecken des privaten Pflasters (nur wenn es bindet) neben dem Pflaster, Halter `Wildwood - Pilgerkulisse` unter `Wildwood - Pilgerpflaster`. Kunst über vorhandene `PassiveArtVisuals`-Schlüssel (gekaufte Pakete: DungeonProp7/6/4/3/2, AshBrokenWall, AshRuin, AshCrate, OldMillLantern; Moos AshFloraMoss), sonst kollisionsfreie Primitive; keine Collider/Skripte/Lichter, Laternen und Kerzen kalt, keine Schatten an Kleinteilen. Kein Core-, Spielstand- oder Welt-Hash-Eingriff. Bessere Katalogkandidaten (Hivemind, HDRP, nicht importiert) nur benannt.
- 2026-12-07 [Aschenwacht · Serach · Lore, Gedächtnis, Barks · #180/Nocode #9] Kapitel 8, 9 und 11 der Owner-Vorlage ASCHENWACHT wörtlich als Fadenwerk-Dialoge `ashen.serach.lore` und `ashen.serach.barks` mit eigener Bindung `AuthoredSerachLoreBinding` und eigenem Hash, getrennt vom Laternen-Auftrag. Serach merkt sich jedes eröffnete Thema selbst im bestehenden NPC-Archiv (`serach.lore.*`, beim Laden geprüft); serach_trust ist die Vertrauensachse seiner Beziehung (0–100, nur belegte Ereignisse), hero_memory_state die eigene Erinnerung der Figur (Spur „Das Banner des Ordens“ → fragmented, awakening ohne Quelle), bell_state still (kein Owner) – kein neuer Speicherabschnitt. Erste Warnung erst nach der Erstbegegnung, Vergangenheit erst nach Warnung und Wiedererkennen, Glockenwacht erst nach der Spur „Die letzte Wache“; die Aschekönigin bleibt ohne Namensquelle geschlossen (keine Enthüllung). Barks 300–900 Ticks aus Seed/Tick, nie während eines Dialogs; zentrale `DialoguePriority` (Entscheidung > Konfrontation > Quest > Handel = Gespräch > Ambient). Ergänzt: Schaltfläche „Ich habe Fragen.“, Themenseite mit der Redewendung aus Kapitel 3. Evidence auf Code-Commit `c5a28026dc136d59f7ebe205239201c256ff563f` (Baum `2781b5d5`, Basis main `cc9731e0`; der Folgecommit ändert nur diese Memory.md), sauberer Worktree vor und nach dem Lauf: Core 30.118 Assertions (+92 `serach-*`; 10/10 Mutationen rot; Altstände A/B gegen `f60219af` byte-gleich), Log-SHA256 `8b2a30a21f889c9e`; Kompilierreplay 6/6 ohne Fehler, 352 Quellen, Ausgabe-SHA256 `e9523ffd2d9389e6`; Editor-Assembly ohne eigene Fehler. Unabhängiger Readback in eigenem Lauf: alle 3.155 verfolgten Dateien von `c5a2802` aus den Dateibytes neu gehasht und gleich, alle 352 kompilierten Quellen darunter, Urteilszeilen (ALL PASS 30.118, exit 0; 6 × 0 Fehler) zurückgelesen. Nicht nativ ausgeführt: PlayMode `SerachLoreTopicsBarksAndMemorySurviveSceneReload`, EditMode `SerachLore*`.
- 2026-12-07 [Aschenwacht · Serach · Laternen-Auftrag] Serach bietet nach der Erstbegegnung den Auftrag „Der Docht, der nicht erlischt“ an (Kapitel 5 der Owner-Vorlage ASCHENWACHT, Texte wörtlich): nachfragen („Was fehlt ihr?“, „Warum tust du es nicht selbst?“), ablehnen („Ich habe andere Sorgen.“) oder annehmen, auch später nach einer Ablehnung („Ich hole dir die Funken.“). Einzige ergänzte Zeile ist die Spielerschaltfläche „Deine Laterne?“, die den Auftrag anspricht. Der Auftrag liegt als Quest `ashen.serach` mit fünf Zielen (Nordgrab, Glockenwacht, Kinderkapelle, offenes Grab, Rückkehr) und als Dialog `ashen.serach.quest` im Fadenwerk; der Core besitzt Zustand und Folgen (Abschnitt `serach.quest` 1,i/o/w/d/a). Die versiegelte Kinderkapelle am Nordende der Chorkapelle (Abschnitt `serach.chapel`) öffnet sich nur bei angenommenem Auftrag; wer schon dahinter steht, kommt unter beiden Bewegungsregeln (Legacy und Kampf v2) durch die Tür hinaus, hinein nicht. Die zweiflügelige Tür hängt an der Hofseite; geöffnet liegt jeder 1,2-m-Flügel flach auf seinem 2,0-m-Wandstück, außerhalb des begehbaren Hofs. Herkunft: unveröffentlichter Stand eines anderen Agenten im VPS-Workspace `serach-71ba2970-baseline` (Basis Nocode-PR #33 `3df9982`), Hunk für Hunk per Drei-Wege-Merge auf main übertragen; einziger Konflikt war die Lesereihenfolge in `SaveSections` (main's Schmuck-vor-Ressourcenland bleibt). Evidence auf Code-Commit `47c12a9d6260a2cef0be32b51a330c3399e3db00` (Baum `6141fc1b`; der Folgecommit ändert nur diese Memory.md), sauberer Worktree vor und nach dem Lauf: Core 30.026 Assertions (darunter `child-chapel-escape-*`/`child-chapel-entry-blocked-*` für beide Bewegungsregeln, unter v2 vor der Korrektur rot), Log-SHA256 `43685dfd7eb68d62`; Kompilierreplay 6/6 ohne Fehler, 349 Quellen, Ausgabe-SHA256 `6a939e3beaae975a`. Unabhängiger Readback in eigenem Lauf: alle 3.148 verfolgten Dateien von `47c12a9` aus den Dateibytes neu gehasht und gleich, alle 349 kompilierten Quellen darunter, Urteilszeilen (ALL PASS 30.026, exit 0; 6 × 0 Fehler) zurückgelesen. Der Herkunfts-Workspace enthält rote und grüne native Läufe (quest-offer, chapel, order) auf seinem eigenen Stand. Nicht auf diesem Stand nativ ausgeführt: `SerachQuestOffer71ba`, `SerachChapelDoor71ba` (folgt mit der Gesamtabnahme der Serach-Quest).
- 2026-12-06 [Wildwald · Dichte und Legacy-Spielstände] Änderung: unveröffentlichte CodeRabbit-Arbeit aus dem Haupteditor auf `9ef9b1d` portiert: neue Waldläufe 24 Gegner, alte Token 1/2 behalten 16 bis zum echten neuen Lauf; aktuelle Main-Kampf-/Begleiterverträge erhalten. Erkenntnis: die erweiterten Herkunfts-IDs öffneten im ersten Port zwei falsche Legacy-Ladewege für garantierte Vorräte und Waffen; identische Eingaben belegten RED, gezielte Guards schließen beide. Evidence: 29.926 Core-Assertions (Basis 27.816), Build 0 Fehler/Warnungen, Preflight 72 PASS/1 SKIP; Unity 6000.6.8f1 2/2 PlayMode, XML `ec4a16d2c3fd2ea85e6e2947c88acb97b9eedff82e5c6dfdaf73401487b167e9`, unabhängig abgeglichene 2.942 Quelldateien. [PR #245](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/245), veröffentlichte 14 Quellenhashes unabhängig bestätigt; [Herkunft, Readbacks und Grenzen](docs/evidence/woodland-density-20261206/acceptance.md). Öffentliche Ersatzdarstellung geprüft; kein Gesamt-, PrivateArt-, Android- oder Gerätelauf.

- 2026-12-07 [Reise · Krypta · erzeugte Wege · Speicher] Aus dem Haupteditor (c0182ce) nur für neu angelegte Läufe (Owner-Entscheid 7.12.): breitere Wegschulter der Reiseroute (`JourneyRouteLayout` Revision 2), Seitenkammer der Reisehöhle (`JourneyCaveLayout` Revision 2) und eine Gruftkammer im Raumnetz der Mühlenkrypta (`CryptDungeonLayout` Revision 3, neu gebaut für `CryptDungeonLayoutV2`, nicht die Revision-1-Gruft des Editors). Journey-Token: Kopf 1 (12 Zahlen) = Route und Höhle Revision 1 wie bisher; Kopf 2 (14 Zahlen) trägt Routen- und Höhlenrevision getrennt, je neuer Lauf wird hochgesetzt. Krypta-Token 5 = Revision 3 (Form wie 4). Gruftkammer: größter freier Block (3 × 3 bis 1 × 1) abseits des Hallenrings, westlichster zuerst, getrennt mit Gang oder direkt anliegend; leer, keine Gegner/Truhen; Gegner, Truhen, Schlüssel, Schrein, Falle gleich Revision 2. Evidence: `GeneratedWalkwayRevisionTests` (40) – alte Revisionen gleich main b20b41c (Signaturen, zwei main-Spielstände byte-gleich, Welt-Hash), neue Wege begehbar, Ablehnung, Rundlauf; Core 27.856 (main 27.816); Kompilierreplay 0 Fehler. Nachtrag (Owner 7.12.): Gruftkammer und Höhlen-Seitenkammer haben je eine Truhe mit 4, 5 oder 6 Schmiedefragmenten (Seed des Laufs und Etage, eigener Zufallsstrom; jede andere Truhe hat 12, Höhlentruhen 12 je Etage). Neue Aktion `HungerAction.OpenVaultChest` = 47; Krypta-Truhenplatz 2 (Bit 4 in `OpenChests`, Beute-Id 950 + Etage), Höhlentruhe Index 2 (Beute-Id 9002); einmal öffnbar, im Spielstand mit Menge und Ort geprüft. Core 27.879. Nicht ausgeführt: nativer PlayMode-Blick.
- 2026-12-07 [Wald Akt 8 · Kammweg · Speicher] Aus dem Haupteditor (c0182ce) der feste Kammweg im Osten des Akt-8-Walds (Spalte x 8 zwischen Mühlen- und Zolllichtung, Zeilen z ±11), aber nur für neu angelegte Läufe (Owner-Entscheid 7.12.): `WoodlandLayout` hat Revision 1 (ohne) und 2 (mit Kammweg); `WoodlandState.LayoutRevision` wird bei `Accept` und beim neuen Lauf (`Enter` mit `NeedsNewRun`) auf 2 gesetzt. Wald-Token: Version 1/2 = Revision 1 ohne/mit Feldschulter, 3/4 = Revision 2; andere Versionen und unbekannte Revisionen werden abgelehnt. Der Kammweg wird nach allen Zufallszügen gemalt; Gegner, Truhen und Hügel bleiben je Seed gleich. Evidence: `WoodlandRidgeTrailTests` (19) – Revision 1 gleich main b20b41c für feste Seeds (Begehbarkeit, Sicht, Hügel, Spawns), ein main-Spielstand lädt byte-gleich und läuft auf main's Welt-Hash; Core 27.835 (main 27.816); Kompilierreplay 0 Fehler. Nicht ausgeführt: nativer PlayMode-Blick auf den Kammweg.
- 2026-12-07 [Wildwald · Pilgerpfad] Aus dem Haupteditor (Owner-Entscheid 7.12. „mit Schutz nach main“): `ArenaRuntime.AttachWildwoodPilgerpfad` legt beim Laden des Wildwalds das private Pflaster `WildwoodPilgerpfad` (Ankunftsstraße ab dem Spawn und kurzer Gang östlich des Herrenhauses, 366 Ecken auf dem Core-Höhenfeld) unter die Wurzel `Wildwood`; ohne das private Prefab entsteht nichts, auch kein leerer Halter. Kein Collider, die Core-Begehbarkeit bleibt. Generator `OssuaryAuthoring.BuildWildwoodPilgerpfad` (`Assets/Editor/ExtraArt.cs`, Menü ARE ARPG/Art/Wildwood Pilgerpfad) schreibt nur gitignorierte Dateien und bricht mit Meldung ab, wenn der private Wildwald-Plan oder `Wing3.mat` fehlt. Nicht übernommen: DressCave, KilnSurfaces und PolishRegionalArt aus der Editor-Datei, sie hängen an `RegionsAuthoring`/`RegionalCourt` (Höfe-Port); deshalb heißt der Materialordner hier `PilgrimWings`, und `Wing3.mat` erzeugt auf main noch kein Werkzeug (nur im Haupteditor vorhanden). Neuer PlayMode-Test `WildwoodPilgerpfadPlayTests`: ohne Kunst prüft er, dass nichts entsteht, und ignoriert sich (auch in der CI); mit Kunst Eckenzahl, Normalen nach oben, Textur, keine Collider und Skripte. `ExistingVillageLoadsWildwoodMovesHeroAndReturns` prüft zusätzlich: Pflaster genau dann da, wenn die Kunst da ist. Evidence: Kompilierreplay 6/6 ohne Fehler; die OssuaryAuthoring-Teilklassen samt ExtraArt.cs gegen die Editor-Referenzen ohne Fehler und Warnung kompiliert. Nicht ausgeführt: nativer PlayMode-Lauf (der Haupteditor hat die Anbindung noch inline, ohne die neue Methode).
- 2026-12-07 [Aschestraße · Bauplan Revision 18] `Assets/Resources/ARE/BuildLayouts/aschestrasse.json` aus dem Haupteditor (Revision 17, 56 Teile) ersetzt main's Revision 3 (Owner-Entscheid 7.12.); auf Owner-Wunsch ohne Höhlenmund b0239, Torbogen b0240 und Wasserfläche b0232 („misslungener Versuch“), daher Revision 18 mit 53 Teilen, auch im Haupteditor so eingesetzt (Sicherung `/srv/ashen-source/backup-editor-aschestrasse-20261207`); geprüft wurde genau der Blob `eae8a18fafb3` dieses PRs (im Haupteditor byte-gleich eingesetzt: `BuildLayoutEditModeTests` 12 grün/1 übersprungen, `BorderlandArtTests` 26/26); eine unabhängige zweite Lesung fehlt (offen). Die 20 bisherigen Teile bleiben in Lage, Drehung und Größe gleich (nur JsonUtility-Zahlenschreibweise); neu sind 36: eine Waldecke im Nordosten (Bäume, Felsen, Farn, Busch, Wasserfläche `MillWater` 27 × 24 m bei 26/27), Höhlenmund und Torbogen am Mittelweg, Laterne, Mauerrest, Grasbüschel. 17 Teile stehen mit ihrer Mitte außerhalb des Story-Bodens (±27 m), also im WorldForge-Außenbereich der Straße. Bauteile sind reine Kulisse: `BuildLayer` entfernt jeden Collider, der Core liest keine Baupläne (`BorderlandMaps.CanStand`: innen `CanStandInHungerRegion`, außen die Regionalkarte); Begehbarkeit, Welthash und Spielstand bleiben. Nur die abgeleitete Wegrand-Dressur (`RoadsideVisualRecipe`) nimmt den Plan in ihren Digest und meidet belegte Plätze. Wege-Prüfung mit dem echten Core (Scratch-Programm über `BorderlandMaps.CanStand(3, …)`, 250-mm-Raster ±64 m, jeder feste Fußabdruck plus 450 mm Spielerradius als gedachtes Hindernis): kein Außenteil schneidet erreichbaren Boden ab oder berührt Mittelweg (|x| ≤ 1,8 m), Durchgänge, Verbandsspur oder WorldForge-Anker; alle 14 festen Außenteile zusammen umschließen nur einen Rasterpunkt zwischen Baum b0215 und Fels b0220 (Tasche, kein Weg). Offen für den Owner: Höhlenmund b0239 und Torbogen b0240 (Story-Boden, nicht unter den 17) liegen sichtbar quer auf dem Mittelweg, die Wasserfläche über begehbarem Boden; der Spieler läuft hindurch. Evidence: Kompilierreplay 6/6 ohne Fehler, Asset-Meta-Preflight grün. Nicht ausgeführt: nativer Unity-Lauf und Sichtprüfung der neuen Teile auf main's WorldForge-Gelände.
- 2026-12-06 [Aschengrenze · dunkler Look] Der Pflanzen- und Detailatlas `BorderlandAtlas.png` ist dunkler und weniger grün (256 × 256, gleiche .meta); er entsteht byte-gleich aus der öffentlichen Quelle `Tools/Art/village/borderland-atlas-source.png` mit `retexture.py` (Rezept-Eintrag `borderland`, #249). In der Dorferde (`ARE_VILLAGE_EARTH` in `BorderlandGround.shader`) glimmt in den Rissen des offenen Aschefelds rote Glut, nie auf dem Weg (|x| < 3,4 m) und nicht in Maras Hof (Owner-Auftrag 3.12., Punkt 2 „rote Glut“); main's `_StoneTint` bleibt. Evidence nativ im Haupteditor (main- und PR-Dateien nacheinander eingesetzt, danach Editor-Stand zurück): Vorher/Nachher-Fotos aus vier Dorf- und Wegblicken unter Dauernacht – der Unterschied ist dort klein (455–7.094 geänderte Pixel, Bildmittel praktisch gleich); `BorderlandLandscapeTests` 7/7 grün; `TextureAudit04_Aschengrenze` meldet wie bisher Flächen (253/665, vor allem fremde Modelle), der Atlas bleibt dort bei 256 × 256. Readback: eingesetzt und geprüft wurden genau die Blobs dieses PRs (Atlas `0d7f7e80cfe1`, Shader `7f48c32400ce`, Basis main `3d3fc58`), Fotos unter `Logs/DarkLook` im Haupteditor; eine unabhängige zweite Lesung fehlt (offen).
- 2026-12-06 [Werkzeug · Dorf dunkel umfärben] Editor-Werkzeug `VillageRetexture` aus dem Haupteditor: Es färbt die Dorftexturen (Pflaster, Erde, Palisade, Dächer …) nach dem öffentlichen Rezept `Tools/Art/village/retexture.json` mit `retexture.py` dunkler und grauer und hängt die Kopien an die gebauten Dorf-Prefabs; die Quellbilder (`sources.json`) und Ausgaben unter `Assets/PrivateArt/VillageDark` bleiben privat. `EntryWorldArtBuilder` ruft es nach `AuditInputs()` nur auf, wenn die privaten Bilder installiert sind; sonst Warnung und nichts. Auf main angepasst: Texturgröße höchstens 1024 (Owner-Stufen 256/512/1024 aus #229, Editor erlaubte 2048). Evidence: Kompilierreplay ohne Fehler; nativ im Haupteditor `VillageRetextureTests` 4/4 grün (Editor-Fassung, gleich bis auf die Größengrenze). Der Atlas-Umbau der Pflanzen (`ownSource`) ist ein eigener Folge-PR.
- 2026-12-06 [Alte Mühle · Speicher · Krypta-Kunst] Aus dem Haupteditor übernommen: Wandlaterne mit Punktlicht an der Westwand der Mühle (`OldMillLantern`, im reduzierten Modus 45 %), das Mühlrad aus `OldMillWaterwheel` vor dem Borderland-Rad, Ravenhold-Seitenwände und -Torflanken, Darkwood-Torflügel und Castle-Forge-Bogen am Speichersiegel, gefallenes Mauerwerk nach dem Steinschlag (`CryptFallenMasonry`) und die Scharniertruhe in der generierten Krypta (`DungeonTreasureChest`, Deckel +65°, Primitive weiter −65°). Fehlen die Kaufpakete, bleiben die bisherigen Primitive; der Spielstand nutzt weiter die vorhandene `OpenChests`-Bitmaske. Raumnetz (#223), Bonus-Etage (#188) und `InspectEmberPedestal` von main bleiben. Die Editor-Lücke in der östlichen Speicherwand (z −6) ist nicht übernommen; alle 18 Wandsegmente stehen. Drei PlayMode-Tests (`OldMillArtRuntimeTests`, `OldStoreGateTests`, `DungeonTreasureRuntimeTests`) überspringen sich ohne die privaten Visuals. Evidence: Kompilierreplay 6/6 ohne Fehler. Nicht ausgeführt: nativer PlayMode-Lauf mit den Kaufpaketen; die Truhen-Blickwinkel und Seed 41 stammen aus der Editor-Krypta und sind auf der main-Krypta (#224) nicht gesehen.
- 2026-12-06 [Aschengrenze · Marktwaren] Aus dem Haupteditor übernommen: `MarketGoodsPresentation` setzt nach dem Sammeln der Gehflächen Seilerstand, Töpferstand und Maras Vorratskisten (`Markt_Seilerstand`, `Markt_Toepferstand`, `Markt_Vorratskisten`) in die Hüllkörper der bisherigen Marktfässer und der Vorratstruhe und blendet deren Renderer aus; ohne Kaufpakete bleibt alles wie bisher. Handel, Gehflächen, Weltdatei-Hash und Spielstand bleiben unverändert. Neuer PlayMode-Test `AschengrenzeMarketGoodsTests` (aus dem Editor-Test in `CourtFiguresAndMarketTests.cs`, auf der main-Basis `EntryArtRuntimeFixture`) prüft Hüllkörper, Sichtbarkeit, Welthash und Spielstand und überspringt sich ohne die Markt_*-Visuals. Evidence: Kompilierreplay 6/6 ohne Fehler. Nicht ausgeführt: nativer PlayMode-Lauf mit den Kaufpaketen.
- 2026-12-06 [Test · HCAP gehärtet] `HcapAcceptedStrikeSamplesPrivateHero` prüft jetzt auch, dass der importierte Clip `ARE/Hcap/straight_sword__attack_01` nach einem frischen Editor-Prozess da ist, nicht `legacy` ist (Unity 6.6 kann das erzeugte Legacy-Artefakt nicht halten) und 0,9 s dauert; neu `HcapDodgeSamplesTheNewBank`: eine echte Ausweichrolle über den Eingabeweg tastet `dodge_forward` mehr als zweimal ab, ohne Root Motion am Rig. Aus dem Haupteditor, ohne dessen Großschwert-Teil (main hat `HcapGreatswordFollowsFourAcceptedStrikes`). Ohne private Clip-Bank ignoriert (HCAP_REQUIRE_BANK erzwingt). Evidence: Kompilierreplay ohne Fehler; nativ im Haupteditor mit privater Bank beide neuen Prüfungen grün (als temporäre Probe-Kopie, danach entfernt).
- 2026-12-06 [Test · Gotik-Bilderbuch] Neue Testbasis `EntryArtRuntimeFixture` (isolierte AshenEntry-Szene, eigener Speicherplatz `ARE_QA_FigurenMarkt_v1`, der im TearDown gelöscht wird; Gehen, Reise, Foto, Vorher/Nachher-Vergleich) aus dem Haupteditor und das explizite `GothicCryptLookbook`, das zehn Bilder der Startgruft mit Index (sichtbare Renderer, Dreiecke, Nebel, Umgebung) für die Gestaltungsabnahme schreibt; kein Gate, läuft nie in der CI. Evidence: Kompilierreplay 6/6 ohne Fehler. Nicht ausgeführt: der Haupteditor führt beide Klassen noch in eigener Fassung (dort in `CourtFiguresAndMarketTests.cs`), ein Lauf dort belegt nicht diesen Stand; die Blickwinkel wurden für die Editor-Gruft gewählt und sind auf der main-Gruft (#224) nicht gesehen.
- 2026-12-06 [Aschenwacht · Totenhain verschlankt] Owner-Entscheid: Totenhain-, Ossarium- und Prozessionsweg-Kunst schlanker, bis das private Hof-Prefab unter dem Tablet-Budget liegt; das Budget (1.400.000 Dreiecke) bleibt. Offline je Renderer gezählt, wie der Test zählt (deckt sich exakt mit der nativen Messung 1.541.911, davon 347.570 aus Buildern): Westlicher Totenhain 166.844 → 112.588, Schwelle `Prozessionsweg` 89.932 → 12.614, `Grabhain - Sockel und Bewuchs` 24.264 → 8.982, Familiengräber 66.530 → 42.436; nativ gezählt Builder 176.620, Hof 1.370.961 (Platzierungen 1.194.341 unberührt). Hebel nur mit Modellen derselben Sets (LOD-Stufen gibt es in keinem Pack): Schwelle mit Wachturm West/Ost statt gestauchtem Kryptenwestwerk, Kreuzgangbogen statt CastleForge-Bogen, ohne Turm-Gargoyles; Schrein bleibt wie bisher (Kryptenwestwerk, Nische, Gargoyles; Owner-Wahl 6.12. nach Vorher/Nachher-Fotos, kostet 25.586); Kreuzgang als Ruine (4 Bogenruinen, 6 Mauerreste); Hofboden und Gehwegplatten weg (lagen unter Asche bzw. Moosplatten, Ersatz ein Asche-Quad), Mittelweg als Moosplatten; die 24 Grabbeete im Schachbrett Stehstein (Kreuz/Bruch) und Tumba (Grabplatte), Farn nur an Stehsteinen, Kerzen an 8 Beeten; Familiengruppen mit je einem Zierstein (2× Wimperg, Zwilling, Rosette), sonst Kreuz – nur die Modellspalte der CSV, `CourtLayout.cs` byte-gleich. Die drei Builder laufen jetzt wiederholt (entfernen nur ihre eigenen Gruppen, die Stationsgruppe `Prozessionsweg` bleibt; Menü ARE ARPG/Art/Aschenwacht Ossuary), `BuildGrabhain` baut die bisher nicht archivierte Sockel-und-Bewuchs-Gruppe an denselben Stellen nach. Erkenntnis: Die Grabbeet-Deko steckte großteils in den Steinen (Strahltest: Kerzen 78 %, Efeu 63 %, Farn 46 % der Ecken innen); die Hofkamera ist eine Verfolgerkamera (4,2 m, 12°), Bogen und Gargoyles über 13 m sah man nur von fern. Evidence nativ im Haupteditor nach Neubau der drei Pässe (Sicherung vorher): `AschenwachtCourtArtTests` beide grün, `NeueGrabgruppenAmSpielweg` grün, `OssuaryKeepsItsSlateLightAndStairsUnderDauernacht` grün; Offline-Zähler 1.370.961 = Vorhersage.
- 2026-12-06 [CodeRabbit 5847cec3 · Workspace-Abgleich] Änderung: Herkunfts- und Haupteditor-Readback für den bereits durch PR #243 integrierten Auftrag dokumentiert. Erkenntnis: sechs Auftragsdateien sind zwischen Quelle, ARPG-main `9ef9b1d` und dem laufenden Palisade-Haupteditor bytegleich; der siebte Eingabefix ist in beiden Zielständen erhalten, der gesamte Editor bleibt jedoch ein eigener lokaler Stand. Evidence: 2.939 ZIP-Dateien gegen Git-Quelle `6ce989c` geprüft, 0 fehlende Quelldateien in main, frischer CI-Log-Readback von 27.816 Core-Assertions; [Abgleich und Grenzen](docs/evidence/coderabbit-5847cec3-20261206/acceptance.md). Nur Dokumentation ergänzt, keine neue native Unity-/Build-/Geräteprüfung.

- 2026-12-06 [Nocode-Abgleich ohne VPS] Änderung: Nocode PR32 und PR33 bis `6ce989c` übertragen; Schmuck, Serach und die Akt-II-Hofrückkehr integriert. Erkenntnis: Welthash-/Restore-Grenzen, atomare Änderungen aller geprüften Handübergänge, echte Dorf-Ortsprüfungen und ein versionierter Begleiter-Ortsvertrag waren für ladbare, konsistente Rückreisen nötig. Evidence: veröffentlichter Code `6c194106ac56bc9d417115bd023989020f4bd46c`, 27.816 Core-Assertions, Preflight 72 PASS/1 SKIP; unveränderte Regressionen nach belegtem RED grün (Schmuck-/Ausrüstungswege 505/505, Ortsgrenzen 29/29, Begleiter 64/64). [Nachweis und Grenzen](docs/evidence/nocode-sync-20261206/acceptance.md). Kein VPS-, nativer Unity-, Build- oder Gerätelauf.

- 2026-12-05 [Mansion · Gästebuch Elin] Im Lesezimmer der Westbibliothek liegt ein offenes Gästebuch auf dem Lesetisch. Wer die Holzschale „Elin“ mitgenommen hat, vergleicht sie dort einmal (Taste E oder Knopf „Schale mit Gästebuch vergleichen“, ausgeführt im festen 100-ms-Schritt); danach zeigt das HUD „Gästebuch · Unter dem Strich steht Elin. Derselbe Name wie auf der Schale.“ (Owner-Freigabe 5.12., Texte wörtlich aus dem Haupteditor). Während eines Wachenkampfs ist der Abgleich gesperrt; gelesen wird nur im Lesezimmer selbst, nicht durch dessen Westwand aus dem Nachbarraum (Review-Befund, im Editor-Original offen). Neuer optionaler Abschnitt `mansion-guest-book.v1=matched`, erst nach der Handlung geschrieben; Laden lehnt ihn ohne mitgenommene Schale (damit auch ohne Kerze und Reisenden) und mit jedem anderen Wert ab; Stände ohne Abschnitt laden und speichern byteidentisch. Erkenntnis: Der „Hüter der Seitenkammer“ (Watch[5]) kann den Leser nicht bis zum Buch verfolgen: Der nächste Wegpunkt liegt 8,2 m, der Lesetisch 27,7 m von seinem Posten (Leine 4,2 m); die Kampfsperre ist dort eine Schutzregel, und ein provozierter Hüter-Kampf endet im Nachspiel durch die Leine vor dem Tisch. Evidence: Core 27.006 ohne Lizenzdaten (Basis `29f45fa` 26.908: Speicherregeln, 69-Takte-Weg zum Tisch, Abstand zur Leine, Raumgrenze), mit privater `Wildwood.bytes` 27.120 (echter Weg, Schale nötig, Sperre im Kampf, einmaliger Abgleich, Readback, Altstand unverändert); unabhängiges Review mit Sonde durch die Westwand, behoben; Kompilierreplay 6/6 ohne Fehler; Preflight 73 OK; Nachspiel des PlayMode-Wegs mit Wachen im Core-Takt: 69 Takte, keine Sichtung, Ende 452297/598258. Readback: gemessen im Arbeitsbaum `feat/mansion-guest-book` auf Basis `29f45fa` mit genau den Code-Dateien des PR-Stands. Die PlayMode-Ergänzungen sind auf diesem Code nicht ausgeführt (offen bis zur nativen main-Prüfung); der Haupteditor führt den Gästebuch-Ablauf in eigener Testfassung, dort heute grün.
- 2026-12-05 [Aschenwacht · Ossarium und Totenhain] Unter der Startgruft führt am Südende des Schiffs eine 6,8 m breite Treppe in die Sarkophaggalerie (-6 m, 33 m breit), eine zweite in die Reliquienhalle (-12 m, 41 m breit, bis z -137 m); es sperren je drei Pfeilerstationen bei |x| 10,5 m (z -52/-64/-76 und -106/-118/-130 m, wie die Kunst), die Hallen-Stirnwände neben den Treppen (|x| 4–17 bzw. 4–21 m bei z -45/-81/-99 m, mit 450 mm Heldenradius) und die sechs Schiffspfeiler bei |x| 15,5 m (Core: Akt 1 südlich z -27 m über `OssuaryCanStand`, Höhe über `OssuaryHeightMm`). Westlich des Vorhofs liegt der Totenhain (84 × 92 m, Tor bei x -44 bis -39 m, 48 Grabgruppen): `CourtLayout.cs` reicht bis x -127,5 m (684 Spalten) und wird aus der öffentlichen Footprint-Datei `Tools/Art/aschenwacht/totenhain_grabgruppen.csv` erzeugt; `ossuary_grid.py` gibt keine Zelle frei, die mehr als 150 mm über oder unter dem Totenhain-Boden liegt. Dazu Gruftlicht, die Builder `OssuaryAuthoring`/`Threshold`/`Grabhain` (nur gitignorierte Pfade, einmal je Prefab) und ohne Kunst Ersatz aus Primitiven für Totenhain und Ossarium. Owner-Freigabe 5.12.; kein neuer Spielstand-Abschnitt. Erkenntnis: Die Review fand Reliquienhallen-Pfeiler 1 m neben der Kunst, fehlende Stirnwände und an den Westecken des alten Hofrahmens 430 freigegebene Zellen bis 1,15 m hoch (Absatz 575 mm zum Totenhain). Jetzt: 0 begehbare Zellen verloren, +1.164 im alten Rahmen, +104.667 westlich, Höhen aller alten begehbaren Zellen gleich, größte Nachbarstufe im neuen Boden 146 mm (alter Hof 150 mm), sieben BFS-Wege zellgleich; keine Heldenmitte näher als 450 mm an Hallenpfeiler oder Stirnwand, das ganze Ossarium von der Gruft erreichbar. `AschenwachtCourtArtTests` zählt nur Halter der Stationstabelle (am Inhalt erkannt, Builder-Kopien heißen „(Clone)“); offline am Haupteditor-Prefab 2.567 Halter = 2.567 Zeilen. Evidence: Core 26.845 (main 26.805 + 40), neun Mutationen gefangen, Kompilierreplay 6/6 ohne Fehler, Preflight 73 OK; `CourtLayout.cs` mit der Werkzeugkette aus `3cd2ba5` neu erzeugt (122.019 Bytes, SHA-256 `02140644ede2…`). Nativ offen: `AschenwachtCourtArtTests`, `OssuaryFallbackStandsWhereTheCoreBlocksAndOnItsHeights`, `OssuaryKeepsItsSlateLightAndStairsUnderDauernacht`, `FriedhofGehprobe`. Risiko: Hof-Prefab mit Builder-Gruppen nach FBX-Zählung ~1,50 Mio. Dreiecke gegen das Tablet-Budget 1,4 Mio.; das Budget-Assert dürfte nativ rot werden. Nicht übernommen: Regionalhöfe, Wachposten, Bärenhöhlen-Galerie, private Kunst. Nativ im Haupteditor: Ossarium-Lichttest grün; Hof-Kunsttest zählt jetzt richtig (2.567 Platzierungen), reißt aber das Tablet-Budget (1.541.911 statt höchstens 1.400.000 Dreiecke, davon 347.570 aus den neuen Buildern). Owner-Entscheid vom 5.12.: Die Totenhain-Kunst wird in einem Folge-PR verschlankt, bis der Hof unter dem Budget liegt; das Budget bleibt.
- 2026-12-05 [Wildwald · Farm-Wachen] Im Wildwald stehen sechs feste Wachen (Aschstreuner, Grabenplünderer, Wurzelwächter, Köhlerwache, Moorhenker und der „Hüter der Seitenkammer“ im Herrenhaus); Owner-Auftrag vom 3.12., Punkte 3–4: feindliche Begegnungen außerhalb der Dörfer, soulslike, aber schaffbar, vorberechnete Farmgebiete. Der Kampf ist ein deterministisches 1-gegen-1 nach Kampf v2 im Core (`ResourceLandEncounters.cs`): Sichtung, Leine, angekündigter Schlag mit Warnring, Rolle, Ausdauer, Treffsicherheit. Lohn (110–330 EP, 4–12 Münzen, 1–2 Proviant je Wache) gibt es einmal pro Ausflug, Wunden bleiben, eine Niederlage wirft mit halben Lebenspunkten auf den Dorfweg; erst eine echte Rückkehr erneuert die Wachen und gibt die Ausflugs-Lebenspunkte ans Dorf. Neuer Abschnitt `wildwood-watch.v1` nur während eines Ausflugs, bei der Rückkehr gelöscht, ohne `resource-land.v1` abgelehnt; Stände ohne Ausflug oder ohne Kampf bleiben byteidentisch. Owner-Entscheide vom 5.12.: Namen freigegeben; Einzelkämpfe härter nach Variante C „Reine Wucht“ (nur der Schaden der vier stärkeren Wachen steigt: 136/150/172/185 → 650/675/700/725, zwei Treffer töten). An main angepasst: der Heldenschlag trägt Hast (`Primary(weapon, haste)`). Erkenntnis: Mit den Editor-Werten gewann reines Zuschlagen jeden Einzelkampf; unter C verliert es gegen die starken Wachen im gemessenen Anlauf, normales Rollen am Warnring schafft den ganzen Ausflug nicht mehr, nur sauberes Spiel alle sechs. Auf dem echten Weg in die Seitenkammer schlägt ein frischer Held den Hüter aber auch nur zuschlagend (ein Treffer, 475 LP Rest); dort wirkt C über die Abnutzung. Ein menschlicher Spieltest steht aus. Nativ im Haupteditor mit derselben Wachen-Tabelle: Nachtfarm- und Herrenhaus-Wachen-Test grün (Editor-Code, nicht dieser PR-Stand). Evidence: Core 26.868 (mit Variante C unverändert) (darin 46 neue Abschnittsprüfungen ohne Lizenzdaten), mit privater Wildwood.bytes 26.969 (mit Variante C, darin: verwundeter Held fällt dem Hüter nur zuschlagend, frischer Held gewinnt rollend) (darin 46 Wald- und Herrenhauskampf-Prüfungen); Kompilierreplay 6/6 ohne Fehler; Preflight 73 OK; Core-Replay der PlayMode-Herrenhausroute mit Wachen: 2 × 1.194 exakte 620-mm-Schritte, 0 Sichtungen (nächste Wache 12,4 m bei 6,5 m Alarmradius). PlayMode-Tests nativ noch offen. Readback: alle Zahlen auf dem endgültigen Code-Stand dieses Commits gemessen; danach nur Memory.md und Logbuch geändert.
- 2026-12-05 [Dauernacht · Mond im Wildwald] Während eines Wildwald-Ausflugs steht die Dorfuhr still; der Ausflug zählt jetzt seine eigene Himmelszeit (`ResourceLandExpedition.SkyTicks`, ein Takt je fester 100-ms-Schritt, nur solange die Wildwald-Szene aktiv ist), sodass Mond und Mondphase weiterziehen. Gespeichert wird sie nur an den vorhandenen Speicherpunkten als optionales zehntes Feld `|n<Ticks>` im Token `resource-land.v1` (1 bis 57.599, ein Mondzyklus); Tokens ohne Himmelszeit bleiben byteidentisch neunfeldrig, ein älterer Build kann einen Token mit Himmelszeit nicht lesen. Bei der Rückkehr zeigt der Himmel wieder die geparkte Dorfzeit. Erkenntnis: Der Editor-Stand ließ die Himmelszeit nach einem Tag umlaufen; mit Mondphasen muss sie über den ganzen Mondzyklus laufen, sonst springt die Phase. Evidence: Core 26.822 (mit privater Wildwood.bytes 26.873, darin der Ausflug mit stehender Dorfuhr, Speichern, Wiederaufnahme, vollem Mondzyklus und Rückkehr), Kompilierreplay 6/6 ohne Fehler, Preflight 73 OK; neue Token-Prüfungen laufen ohne Lizenzdaten in der öffentlichen CI. Readback auf Code-Stand `0412bf7` (Tree `052d302`, Basis `3cd2ba5`): Core und Kompilierreplay genau auf diesem Stand, ein unabhängiges Review ohne Befund. Die ergänzten PlayMode-Prüfungen (ein Himmelstakt je Schritt, Pause bei fremder Szene, sichtbarer Mondlauf) sind auf diesem Code nicht ausgeführt; offener Blocker für den PlayMode-Nachweis ist die native main-Prüfung (Zeitlimit), der Haupteditor führt eine eigene Umlauf-Fassung. Offen: ob die Dorfuhr die Wildwald-Zeit bei der Rückkehr übernehmen soll (Owner-Frage).
- 2026-12-05 [Mansion · Kerze, Reisender, begehbares Haus] Das Herrenhaus im Wildwald ist begehbar, von der Vorhalle bis in die Sakristei (zwölf Räume, deterministisch im Core). Der Laternenmeister gibt eine Kerze („Nimm diese Kerze. Bring meiner Schwester Licht in die Vorhalle.“), der Held setzt sie in der Vorhalle ab; danach spricht der Reisende („Auf der Schale steht Elin. So heiße ich wohl.“), und die Holzschale „Elin“ lässt sich mitnehmen (Owner-Freigabe 5.12.). Unter dem Dach kein Himmel, kein Mond, keine Wildwald-Außengeometrie, aber das Raumlicht bleibt; der Held steht auf den Dielen; das HUD zeigt „Herrenhaus · Halle“. Neue optionale Abschnitte `mansion-candle.v1` und `mansion-traveler.v1`; der 9-Feld-Token bleibt, alte Stände laden byteidentisch, außer ein Wildwald-Stand im jetzt festen Haus: der steht danach am Herrenhaus-Zugang. Erkenntnis: Von außen ließ sich auf main durch die Hauswände in die Räume laufen; das Haus ist auf der Wildwald-Route jetzt bis zu den Außenwänden plus 450 mm Heldenradius fest. Evidence: Core 26.805 (mit privater Wildwood.bytes 26.845), Kompilierreplay 6/6 ohne Fehler, Preflight 73 OK; Erreichbarkeitsprobe auf echten Höhen im Core-Ganzzahlrahmen: kein Punkt im Haus, kein Held näher als 450 mm an einer Außenwand (gegen die exakte 12°-Drehung gerechnet mindestens 447,9 mm); PlayMode-Weg im Core nachgefahren. Nativ im Haupteditor: acht Raum-Tests (EditMode) 8/8, die Mansion-Spieltests des Editors 7/7 unter derselben Innenraumregel; der portierte PlayMode-Test selbst läuft erst mit main-Code nativ. Readback auf Code-Stand `477a7a5` (Tree `a99ede5`, Basis `fe263d9`) für Core, Kompilierreplay und Preflight; die nativen Ergebnisse gelten dem Haupteditor-Stand. Keine offenen Blocker. Nicht übernommen: Gästebuch, Wildwald-Kämpfe, eigener Himmelsumlauf, Pilgerpfad.
- 2026-12-05 [Dauernacht · Bernsteinfenster] Fertige Wohnhäuser im Dorf tragen je zwei bleiverglaste Bernsteinfenster an der Gassenseite (eigener Shader `AshenCrypt/AmberCasement`, ohne Collider und Schatten); unfertige Bauplätze (Krankenstube, Schmiede, Feldscheune vor dem Bau) bleiben dunkel. Owner-Auftrag vom 3.12.: warm beleuchtete Häuser machen die Wege lesbar. Erkenntnis: Ein im Spiel fertig werdendes Haus bekommt seine Fenster wie seine Schilder beim nächsten Neuaufbau des Dorfs (Ortswechsel oder Haus betreten/verlassen). Evidence: PlayMode-Test `FinishedHomesGlowWithAmberWindowsAndUnbuiltLotsStayDark` nativ im Haupteditor grün; Aufnahmen dreier Hausfronten mit privater Kunst gesichtet (Fenster sitzen auf der Wand in Fensterhöhe); Kompilierreplay aller sechs Assemblies gegen main, Core 26.296 und Preflight 73 OK auf dem PR-Stand (Basis `ee560a9`); der native Test lief im Haupteditor, dessen Fensterbau byte-gleich ist. Keine offenen Blocker. Kein Gerätelauf.
- 2026-12-05 [Dauernacht] Die Welt bleibt in Dauernacht unter einem Vollmond (Owner-Auftrag vom 3.12., `.sdlc/requests/ashen-dauernacht-und-schlossweg.md`; ersetzt den Logbuch-Entscheid „Tag und Nacht bleiben“ vom 24.11.). Owner-Entscheide vom 5.12.: Der Mond geht nie unter (10–56° über dem Horizont) und sein Licht bleibt; über vier Himmelsumläufe (96 Minuten) nimmt er zur Sichel ab und auf derselben Seite wieder zum Vollmond zu, ohne Sprung. Innenräume zeigen keinen Himmel, Mond oder Außenhorizont, behalten aber ihr bisheriges Raumlicht. Der Schlafplan der Dorfbewohner bleibt. Fackeln brennen vom ersten Schritt an, der Wildwald, die Nordwechsel-Schlucht und die alte Arena (Lager und Glutschlucht) liegen unter dem Nachthimmel, die Weltferne-Platten zeigen nur noch Orte im Freien. Reine Optik aus dem gespeicherten Core-Takt, kein Spielstand-Feld. Erkenntnis: Der Editor-Stand nahm Innenräumen jedes Richtlicht (Speicher gemessen 65 % dunkler) und hätte die nur auf main vorhandene Nordwechsel-Schlucht als lichtlosen Innenraum behandelt. Evidence: 26.296 Core-Assertions (Ortswahl inklusive Nordwechsel und alter Arena); Kompilierreplay aller sechs Assemblies gegen main; nativ im Haupteditor, dessen Himmelscode dieselben Owner-Regeln trägt, aber zusätzlich Rotwellen und das Mansion-Dach enthält und die Nordwechsel-Schlucht nicht kennt: Himmel 4/4, Mondbahn, Mondphasen, Außenkulisse verstecken und wiederherstellen, Eröffnungsgruft, Dorffackeln, Dorfräume, Wildwald 2/2, Horizont 25/25, Shader 1/1; Innenraum-Helligkeit unverändert (Gruft 0,150, Speicher 0,187, Dungeon 0,081). Readback auf Code-Stand `9fcd74a` (Tree `0a6539e`, Basis `8bf99c8`): Core, Kompilierreplay und Preflight genau auf diesem Stand; die nativen Läufe gelten dem Haupteditor-Stand (Shader und Horizont byte-gleich, Himmelspräsentation und Monduhr mit zusätzlichem Fjord- und Wildwald-Teil). Keine offenen Blocker; ausstehend: native main-Prüfung nach dem Merge (Zeitlimit). Kein Gerätelauf, keine Leistungsaussage für das Tab A9. [Logbuch](docs/evidence/quality-sky-20261116/logbook-handoff.md)
- 2026-12-05 [ASHEN-103 · SDLC-Aufzeichnung] Laufakte „Haunted Mansion side path integration“ aus dem Haupteditor veröffentlicht (Auftrag, Umfang, Fakten, PM/BA-Artefakte, MOB-001-Zuweisung, Verifikations-XML/JSON, Prüfskripte und Befehls-Evidence als Text) sowie der Auftrag unter `.sdlc/requests/ashen-modernisierung-haunted-mansion.md`. Bilder, Logs und Exit-Dateien bleiben lokal. MOB-001 steht weiter auf `running`; der Mansion-Code selbst folgt im eigenen PR. Evidence: `validate-run ASHEN-103` und `ASHEN-102` OK, `validate-config` OK.
- 2026-12-05 [HCAP · Importer v3] Der HCAP-Importer erzeugt Animationsclips nicht mehr als Legacy-Clips (Importer-Version 2 → 3); der Held tastet sie weiter mit SampleAnimation ab. Erkenntnis: In Unity 6000.6 waren Legacy-Clips nur im Importprozess lesbar und zerfielen nach einem Editor-Neustart; im Haupteditor läuft v3 seit dem 2.12. mit 41 neustartfesten Clips (dortiger Eintrag rattlernest-hcap-abnahme). Evidence: beide HCAP-Spieltests (HcapAcceptedStrikeSamplesPrivateHero, HcapEquippedGreatswordAndDodgeSampleTheNewBank) 2/2 grün im Haupteditor mit dem identischen Importer; einmaliger Neuimport der privaten .hcap-Clips beim nächsten Editorstart. Kein Core- oder Spielstandeinfluss.
- 2026-12-05 [Haupteditor · Store-Schutz] `.gitignore` schließt die gekauften Store-Pakete des Haupteditors (Goblin, 3DForge, InterierDF, Hellbound-Props, RunemarkStudio, Safesim, Scary_Evil, SimpleAssets), das private Brennerhof-Paket und lokale Überreste (abgebrochene Test-Szenen, Szenen-Recovery, verirrter UDS-Speicher im Projektordner, Werkzeug-Temp) aus. Die WorldForge-Standardausgabe bleibt verfolgbar, weil Szenen dort ihre TerrainData ablegen können. Erkenntnis: Beim Sortieren der unveröffentlichten Haupteditor-Arbeit (Owner-Auftrag) lagen rund 1,4 GB Lizenzinhalt ungeschützt neben dem Repo; ein `git add -A` hätte sie veröffentlicht. Evidence (Basis `677a17eb`): `git check-ignore` für jede Regel, eigene Ordner unter Assets/Projects und alle WorldForge-Ordner bleiben verfolgbar; keine verfolgte Datei liegt unter den neuen Mustern. Kein Code geändert, keine offenen Blocker.
- 2026-12-05 [#229 · Textur-Audit, kleine Vegetation] Nachtrag des Owners: Was nicht der Boden selbst und keine größere Fläche wie Wände, Statuen oder Mauern ist, also kleine Pilze, Sträucher, Blumen und Gewächse, wird nicht erfasst. Die Regel: pflanzliche Wortstämme im Namen des Objekts, seines Meshes oder (bei messbarer Form) seiner Eltern und höchstens 3,5 m; Bodenplatten, Bodenwörter und Bauwörter im eigenen Namen bleiben geprüft, Bäume ebenso. Erkenntnis: Ein Workflow ordnete alle 798 Objektgruppen ein; die Regel trifft 37 Pflanzengruppen und keine andere Gruppe, zur Laufzeit dazu die kleinen Büsche der Dorfkulisse. Zwei Prüfer und CodeRabbit fanden eine Beerenschale als Fehltreffer, kleine Mauern mit Pflanzennamen und Testaussagen, die nur an der Größe hingen; behoben in `72ee6bc`. Mit der Regel bestehen 2870 von 8946 Flächen nicht (vorher 4609 von 11460), im Wald 915 statt 2180. Evidence: 36 Detektor-Tests grün im Haupteditor, Lauf `2026-12-05 08:33:36.991 UTC` auf `72ee6bc` über alle 15 Gebiete; [Beleg](docs/evidence/texture-audit-20261205/README.md). Kein Gerätelauf.
- 2026-12-05 [#229 · Textur-Audit] Neuer expliziter PlayMode-Test (Kategorie `TextureAudit`, ein Test je Gebiet über die echten Story-Wege) prüft die beim Eintreffen sichtbaren Flächen gegen die Owner-Stufen Ferne 256², Nebenweg/klein 512², Hauptweg/nah und Figuren 1024² und fällt bei fehlender, zu kleiner, verwaschener, strukturloser oder gestreckter Textur sowie bei Low-Poly-Formen durch; Grasbüschel sind als passive Streu-Assets ausgenommen (Owner), Entfernung geht vor Größe. Flächen mehr als 300 m vom Spieler werden übersprungen und sind ungeprüft, nicht bestanden. Erkenntnis: Im Haupteditor mit privater Kunst bestehen 4609 von 11460 Flächen in 15 Gebieten nicht, vor allem fehlende Texturen (Wald, Waldweg, Aschenzoll) und kantige Formen; Speicher, verborgene Krypta und Seitenhöhle sind am weitesten. Reviews: ein eigenes unabhängiges Review auf `9b77b2e` (elf Punkte, zehn in `48df855` behoben, die Pixelmengen-Regel dokumentiert) und CodeRabbit auf `48df855` (17 Punkte, berechtigte in `39cac3c` behoben; der parallele Autofix `0de1d94` ist per Merge `bb80ee3` verzeichnet, sein Code nicht übernommen); jede Korrektur mit einem Test, der gegen den alten Stand rot war. Evidence: 36 Detektor-Tests grün im Haupteditor auf `39cac3c`, sieben Gesamtläufe, der letzte in einem Lauf über alle 15 Gebiete und für 14 Gebiete zahlengleich mit dem vorigen; [Regeln, Ergebnis und Grenzen](docs/evidence/texture-audit-20261205/README.md). Kein Gerätelauf.
- 2026-12-05 [#127 · Gruppenregel] Unter Kampf v2 kündigen höchstens zwei Kreaturen zugleich einen Schlag gegen den Helden an, der Puls des Glutwächters eingeschlossen. Stehen mehr als zwei im Kampf, sind zwei Nachbarn in ID-Reihenfolge am Zug, und der Zug rückt alle sechs Ticks weiter; wer nicht am Zug ist, wartet 2,6 m vor dem Helden auf dem Ring. Gespeichert wird dafür nichts. Zwei oder weniger Kreaturen und Kampf v1 sind unverändert, Regelrevision 4 → 5. Erkenntnis: Auf Main holten vier Ghule im selben Tick aus; mit der Regel nimmt eine Gruppe dem stehenden Helden etwa das 1,4-Fache von zwei Ghulen, gleich ob vier oder sechs (1.920 und 1.880 statt 2.720 und 4.080 LP). Die erste Fassung vergab Plätze über alle lebenden Kreaturen; das Review von `c553477` zeigte ungerechte Züge und fruchtloses Herantreten, `c3ab2e8` ersetzt sie durch feste Züge. Evidence: 26.267 Core-Assertions, Matrix bis auf den Hash identisch, Unity-Compile-Replay ohne Fehler; [Messung und Grenzen](docs/evidence/attack-tokens-20261205/README.md). Kein Unity-PlayMode-, APK- oder Gerätelauf.
- 2026-12-05 [#188 · Bonus-Etage ohne Garantie] Owner-Entscheidung nach dem ersten Merge: Die vierte Etage hängt nur an den 12 % pro neuem Lauf; der Garantie-Zähler ist wieder entfernt. Das Zählerfeld im Dungeon-Token 4 wird als 0 geschrieben und beim Lesen im alten Bereich geduldet, damit Stände aus den Stunden dazwischen ladbar bleiben. Erkenntnis: Über 20.000 Läufe eines Seeds fallen 11,55 % Bonusläufe an, die längste Folge ohne Fund ist 59 Läufe lang. Evidence: 26.234 Core-Assertions; [Abnahme](docs/evidence/bonus-floor-20261205/README.md). Kein Unity-, APK- oder Gerätelauf.
- 2026-12-05 [#188 · Bonus-Etage, Teil 1] Raumnetz-Läufe der Krypta unter der Mühle erhalten mit 12 % eine vierte Etage, nach acht Läufen ohne sicher; die Entscheidung fällt beim Anlegen des Laufs, hängt am Seed und wird in Token 4 gespeichert. Nach dem Rattler öffnet ein Abstieg von Ebene III; auf Ebene IV hält der vorhandene Glutwächter mit Puls den Nordsaal, sein Sockel zeigt den achtkantigen Einlass und die bestätigte Schlusszeile. Erkenntnis: Die Aktionsweiterleitung leitete neue Aktionswerte über 34 an die Fracht; die Sockel-Aktion wird davor geprüft. Für die Garantie zählen nur durchgespielte Läufe (Rattler gefallen); Erreichen der vierten Etage setzt den Zähler zurück. Codex, CodeRabbit und ein eigenes Review von `39012c8` fanden drei Wege, die den Spielstand brachen (Aufstieg von Ebene IV, Token-3-Stand nach erneutem Speichern, Jäger auf Ebene IV), und Prüflücken; `0e222b6` behebt sie, jeder Fall zuerst rot. Eine zweite Codex-Runde fand noch den gefallenen Jäger auf Ebene IV und den beim Speichern verlorenen Puls des Glutwächters; beides behoben. Evidence: 26.239 Core-Assertions, 20.000 Läufe mit 11,45 % gewürfelter Quote und höchstens acht Läufen ohne, Unity-Compile-Replay ohne Fehler, Matrix bytegleich; [Abnahme](docs/evidence/bonus-floor-20261205/README.md). Kronenstein, Wiedererweckung und Rückkehr bleiben für #186/#189 offen; kein Unity-PlayMode-, APK- oder Gerätelauf.
- 2026-12-05 [Neural Hub · cross-spawn] Die Lock-Datei des Neural Hub hebt die indirekte Abhängigkeit `cross-spawn` von 7.1.0 auf 7.1.1, die kleinste behobene Version zu GHSA-w3gc-668g-rf8f (Befehlsinjektion unter Windows, veröffentlicht am 4.12.); sonst ändert sich keine Zeile. Erkenntnis: Der CI-Schritt `npm audit` schlug seit der Veröffentlichung auf jedem PR und auf main fehl; der Hub läuft unter Linux und ist vom Fehler selbst nicht betroffen. Evidence: 7.1.1 vom 28.11. vom selben Maintainer, gleiche Abhängigkeiten, keine Install-Skripte; `npm ci --ignore-scripts` mit Integritätsprüfung, `npm audit` 0 Funde, 40 Node-Tests, Bridge-Tests und beide MCP-Canaries bestanden.
- 2026-12-04 [#223 · Krypta-Raumnetz] Neue Läufe legen jede Ebene der Krypta unter der Mühle aus `DungeonBuilderV2.BuildCompact` an (7–9 Räume, Schleifen) auf demselben 13×13-Raster; Eingang, Nordsaal mit Abstieg, Riegel, Verband, Rattler und Fallplatte bleiben an ihrem Ort. Der Nordsaal ist nur über ein Tor erreichbar, das der Schlüssel öffnet; Schrein heilt einmal 200, Fallenplatten warnen fünf Ticks und treffen mit 40, der Schatzraum hat eine sichere Truhe; Raumarten geben Untoten-Gruppen mit Rollen (höchstens acht). Token 3 speichert Schlüssel und Schrein, Token 2 lädt die feste Krypta unverändert. Erkenntnis: `Layout.Monster` kopierte Rolle und Familie nicht, und der Spielstand nahm nur Legacy-Abklingzeiten bis 17 an (Fernkämpfer 22); beides behoben. Ein unabhängiges Review von `969ca4d` fand keinen erreichbaren Softlock; ein manipulierter Stand mit dem Helden im verschlossenen Nordsaal wird jetzt abgelehnt. Evidence: 26.194 Core-Assertions, Unity-Compile-Replay ohne Fehler, Matrix bytegleich, Positions-Durchlauf ohne Pendeln; [Abnahme und Draufsichten](docs/evidence/crypt-roomnet-20261204/README.md). Kein Unity-PlayMode-, APK- oder Gerätelauf.
- 2026-12-04 [#221 · Rollen-Taktik] Unter Kampf v2 kämpfen Gegner mit Rolle nach ihrer Rolle: Fernkämpfer weichen unter 4 m zurück und schießen aus ihrem Band (an der Wand trotzdem), Schildträger treten ab 4 m Nähe vor den Helden, ein Schwarm verteilt sich auf die Himmelsrichtungen um ihn, Elite wartet in Reichweite auf die Erholung nach einem Angriff oder einen Trank (höchstens 20 Ticks), und in der Krypta folgt ein Rollen-Gegner ohne Sicht dem Helden höchstens drei Zellen weit um Wände. Legacy-Kreaturen und Kampf v1 unverändert, keine neuen Schadens- oder Zeitwerte, Regelrevision 3 → 4. Erkenntnis: Im Spiel werden bisher keine Rollen-Gegner gespawnt; sichtbar wird die Taktik erst mit dem Raumnetz v2 der Krypta. In der Kampfmatrix ändert sich kein Ausgang, Elite trifft den Blocken-und-Heilen-Spieler etwa halb so oft. Ein unabhängiges Review des Code-Stands `2f8b36f` fand drei Verfolgungsfehler (Fernkämpfer pendelte an einer Ecke, fliehende Kreatur wurde zurückgezogen, Stillstand in derselben Zelle); sie sind mit je einem zuerst roten Test behoben; auf CodeRabbits Hinweis folgt auch ein verdeckter Fernkämpfer in Reichweite dem begrenzten Weg. Verfolgung außer Sicht gilt nur für Kreaturen, deren Geist zuletzt angreifen wollte. Evidence: 26.164 Core-Assertions, Unity-Compile-Replay ohne Fehler, Matrix bytegleich reproduziert; [Matrix](docs/evidence/combat-matrix-20261204/README.md). Kein Unity-PlayMode-, APK- oder Gerätelauf.
- 2026-12-04 [#175/#176 · Keine Controller-Aktivierung] Für den negativen Fall von #175 ist die Entscheidung festgehalten: keine neue Controller-Version, keine Zuweisung, keine Migration; die Release-v1-Utility bleibt einziger Spawn-Controller, der Shadow-Observer bleibt opt-in. Erkenntnis: #173 lieferte keinen Kandidaten mit Mehrwert (Validierung Netz 3406 gegen kalibrierte Utility 0) und #174 keine Aktivierung; damit fehlen Beleg und Owner-Freigabe, die #175 und Abschnitt 9 von #176 verlangen. Evidence: 26.137 Core-Assertions auf `8c5d310c`, darunter die Manifest-, Migrations-, `offline173`- und Shadow-Grenzprüfungen; [Entscheidung](docs/evidence/neural175-20261204/decision.md). Kein Code geändert, kein Unity-, APK- oder Gerätelauf.
- 2026-12-04 [#173 · Offline-Controller] Abschlussbelege auf dem veröffentlichten Main `f99fe0b8`: Der H2-Kandidat entsteht in zwei getrennten Prozessen byte-identisch (SHA-256 `dccd4db2…`), der Readback mit frischem Replay besteht, falscher Hash, manipulierte und neu gehashte Gewichte sowie eine fremde Revision werden abgelehnt. Erkenntnis: Auf der Validierung liegt das Netz mit Fehler 3406 hinter der einfachen kalibrierten Utility (0); der Kandidat bleibt abgelehnt und inaktiv, Noedify bleibt No-Go, für #175 gibt es keinen admissiblen Kandidaten. Evidence: 26.137 Core-Assertions (20 `offline173`), Guard-Experiment 1.722/1.722 erneut ausgeführt, 86 Director- und 73 Preflight-Tests; [Abschlussbelege](docs/evidence/neural173/final-20261204/README.md). Kein Unity-, APK- oder Gerätelauf.
- 2026-12-04 [PR #215 · Arelogic-Katalog] Der öffentliche Stand `bee46410` integriert den Katalog in Director und World Forge. Die fünf Katalogtests bestanden im unabhängigen Lauf. Beide neuen Editor-Dateien und beide Python-Worker stimmen bytegenau mit den dokumentierten SHA-256-Werten überein. [Core-CI](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47227561782) bestanden, lizenzierter Unity-Smoke übersprungen. Der private Welttransfer liegt außerhalb dieses PR.
- 2026-12-03 [ASHEN-103/MOB-001 · PR #213] Wildwood speichert den Weg beim Anhalten und an Übergängen, projiziert die Schritte zwischen 100-ms-Ticks und räumt Szenen auch nach Abbruch auf. Ein additiver Load kann seinen Besitzer überleben. Die Gegenprobe und alle sechs Unity-PlayMode-Fälle sind für `af475fd6` dokumentiert. 26.137 Core-Assertions und 72 portable Projektprüfungen bestanden. [GitHub CI](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47065295036). [Prüfprotokoll](docs/evidence/quality-sky-20261116/logbook-handoff.md#wildwood-mansion-review-zu-pr-213).
- 2026-12-03 [#127 · PR #212 · Gegnertabelle] Unter Kampf v2 laufen Gegner mit den Zielgeschwindigkeiten aus Abschnitt 4 des Issues an, holen mit den Tabellen-Ticks aus (mindestens 5) und stehen nach dem Schlag ihre Erholung ab; feindliche Dorfbewohner und Angreifer des Begleiters kündigen ebenfalls an (Owner 3.12.). Regelrevision 3, Legacy unverändert. Erkenntnis: Der Nahkampfhieb des Glutwächters lief unter v2 über den Puls-Zähler und traf mit Puls-Schaden. Das Review fand außerdem Pause und Warnung in Zählern, die kein Spielstand sichert; beide werden jetzt aus dem gesicherten Angriffs-Cooldown gelesen, ein angekündigter Schlag übersteht das Speichern, und der Core sagt der Darstellung, welcher Angriff angekündigt ist und wem er gilt. Evidence: jede Prüfung zuerst rot, 26.105 Core-Assertions auf `a13b928` lokal und in [CI](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/47054323442); Unity-Skripte mit Unitys eigenen Compiler-Aufrufen übersetzt, 0 Fehler; Matrix 11.063 → 11.315 Siege von 14.040 mit zwei unerklärten Bewegungen, [Beleg und Grenzen](docs/evidence/combat-matrix-20261203/README.md); [Runde im Logbuch-Handoff](docs/evidence/quality-sky-20261116/logbook-handoff.md). Kein Editor-, PlayMode-, APK- oder Gerätelauf; die Lesbarkeit der Warnungen im Bild ist ungeprüft. Stagger, Bossphasen, Gruppenregel und Waffenschutz sind nicht enthalten.

- 2026-11-29 [PR #171 · Living Encounters] Vier vorhandene Straßengerüchte erst beim angenommenen Gespräch als gehörte Chronikreferenz integriert; historische Wissensquelle und Saveformat erhalten. Erkenntnis: Gesprochene Auswahl, Straßenordinal und Archiv-ID müssen getrennt bleiben; Unity deckte außerdem drei veraltete Lock-Tiefen auf. Evidence: echter Core-RED → 25.337 Assertions, 71 Preflights, 78 Director-Tests und [vier erfolgreiche CI-Jobs](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46317884550); auf `f8db82c` nativ 15/15 EditMode und 3/3 PlayMode ohne Skip, sichtbare Antwort und PlayerPrefs-Kaltladen. [Abnahme, Originalbelege und Grenzen](docs/evidence/living-encounters171-20261129/acceptance.md).

- 2026-11-29 [#127 / PR #170] Combat-v2-Blickrichtung an die tatsächliche Core-Aktion gebunden; Legacy-Hold erhalten. Erkenntnis: Die alte 0,45-s-Darstellung lief vor langen Angriffen und während der Menüpause aus, obwohl die Core-Richtung feststand. Evidence: nativer RED mit 3 Richtungsfehlern → GREEN 18/18 ohne Skip auf `c2759eee`, unveränderte Tests/Core, 25.307 Core-Assertions, 71 Preflights, 78 Director-Tests und [vier erfolgreiche Code-CI-Jobs](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46302032980). [Abnahme, Originalprüfsummen und Grenzen](docs/evidence/facing127-20261129/acceptance.md).

- 2026-11-29 [#127 / PR #169] Haste verkürzt die Recovery von Primary und Heavy; Tempo/DPS folgen dem tatsächlichen Core-Aktionsabstand. Erkenntnis: Der bisherige Cooldown änderte das längere Aktionsfenster nicht; angenommenes Timing muss auch im versionierten Welthash stehen. Evidence: echter RED → nativer GREEN 13/13 ohne Skip auf `6edc860c`, 25.307 Core-Assertions, 71 Preflights, 78 Director-Tests und [vier erfolgreiche Code-CI-Jobs](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46297307164). [Abnahme, Fehlversuche und Grenzen](docs/evidence/haste127-20261129/acceptance.md).

- 2026-11-29 [#127 / PR #168] Sechs vorhandene Waffenprofile an ihre vier Primärclips angebunden und Combat-v2-Heil-/Abwehrwerte an die Core-Regeln angepasst; #64 auf Owner-Wunsch als nicht geplant geschlossen. Erkenntnis: Die alte IK-Form sperrte gültige Folgeeingaben, und Legacy-Menüwerte blieben trotz neuer Kampfregeln sichtbar. Evidence: nativer RED 1/6 → GREEN 10/10 auf `3860acfb`, 24 echte Clipaktionen, 24.896 Core-Assertions, 71 Preflights/78 Director-Tests und [vier erfolgreiche CI-Jobs](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46292848469). [Abnahme und Grenzen](docs/evidence/combat127-20261129/acceptance.md).

- 2026-11-29 [#99 / PR #167] Living-Chronicle-Kette über echte NPC-Berichte, sichtbare Antwort, PlayerPrefs-Neuaufbau und Dorfrückkehr nativ belegt; asymmetrische Tablet-Bedienflächen geprüft. Erkenntnis: Ein offenes Journal verdeckt den HUD-Beleg; ein stummer Mono-Zähler benötigt eine positiv geprüfte Profiler-Messung. Evidence: EditMode 4/4 auf `a50a8a02`, PlayMode 2/2 auf `a2af1317`, gemessene 2/64 GC.Alloc-Ereignisse je Cache-/ungecachter Abfrage; 24.614 Core-Assertions in [CI 46287563486](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46287563486). [Abnahme und Revisionsgrenzen](docs/evidence/issue99-20261129/acceptance.md).

- 2026-11-29 [PR #166] Gebiets-, Kampf-/Beutepersistenz und Autorenpfade integriert; Shaderkanäle, Originalanimationen und kanonische Gegner-HP kausal geprüft. Erkenntnis: Testeingaben müssen den Speichervertrag erfüllen; Skips, Gegenproben und Abbrüche behalten ihre tatsächlichen Ergebnisse. Evidence: `9240732b`, 659/659 native Testidentitäten, 24.614 Core-Assertions und [vier grüne CI-Jobs](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46250708660); Originalexporte und zwei historische Herkunftsbelege geprüft. [Prüfumfang und Abschlussreadback](docs/evidence/backlog-20261129/acceptance.md).

- 2026-11-29 [#70 / Mühlenpfad] Nach der leeren Lagerstätte führt der markierte Pfad von der Mühle nach Aschengrenze. Der gebuchte Vorratsentscheid bleibt nach dem Laden erhalten. Auf `d791b37` bestanden 23.910 Core-Prüfungen, 70 Preflights und 3/3 Unity-PlayMode-Fälle. [Nachweise](docs/evidence/quality-sky-20261116/logbook-handoff.md).

- 2026-11-29 [#155 / PR #163] Widerlegte Berichte geben nur den unmittelbar verdrängten Beleg frei. Bereits vergessene Belege bleiben auch nach dem Laden unabrufbar. Auf `2e3a986` bestanden 23.895 Core-Prüfungen und 70 Preflights. Mit #164 zusammen bestanden 4/4 Unity-PlayMode-Fälle. [Evidenz](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/163).

- 2026-11-28 [#70 / PR #162] Der nördliche Mühlenweg bleibt erkennbar und erklärt die fehlende Verband-Spur. Sichtbarer Verband, Ring, Journalaktion und Core prüfen denselben Ort. Unity-PlayMode bestätigt auf `2b86afb8` den gespeicherten Mühleneintritt und auf `5c5c881` den Hin- und Rückweg mit gerettetem Jäger, Laden und Warten an der Straße. 23.866 Core-Prüfungen und 70 Preflights bestanden. [Nachweise](docs/evidence/quality-sky-20261116/logbook-handoff.md).

- 2026-11-28 [#157 / PR #161] Der Waffenleser akzeptiert den garantierten Aschbeter-Beleg aus dem Vorhof. Erst die Beuteaufnahme ließ den zuvor gültigen Stufe-6-Spielstand scheitern. Auf `11ccb655` bestanden 23.863 Core-Prüfungen, 70 Preflights und beide Unity-PlayMode-Gegenproben für Speichern, Neuladen und Slot-Schutz. [Nachweise](docs/evidence/quality-sky-20261116/logbook-handoff.md).

- 2026-11-28 [#158 / PR #160] Weltziele zeigen Ring und Verb, NPC-Gespräche warten auf eine bewusste Antwort. Der gewählte Fund oder die gewählte Vase bleibt bis zum Core-Tick eindeutig, auch bei überlappender Reichweite. Auf `1461c3b` bestanden 23.844 Core-Prüfungen, 70 Preflights und 3/3 Unity-PlayMode-Fälle. [Nachweise](docs/evidence/quality-sky-20261116/logbook-handoff.md). Physische Tab-A9-Abnahme offen.

- 2026-11-28 [PR #159] Drei Ordenssets mit 15 Teilen, Beute- und Setregeln. Die 59 Legacy-Bits bleiben v3, v4 greift beim ersten neuen Besitzbit. Der Art-Build erzeugt die Prefabs und benennt ein fehlendes `Glockenwacht.fbx` vor der Anpassung. Auf `0501035` bestanden 23.833 Core-Prüfungen, vier gezielte Unity-EditMode-Ausführungen und ein PlayMode-Test. VPS-Core-Log SHA-256 `542daef82e91eb65d3d46bbd2d1d1d59738b33351f37e9f20b110494d80e79d5`. [Nachweise](docs/evidence/quality-sky-20261116/logbook-handoff.md). Android-APK und Tab A9 stehen aus.

- 2026-11-27 [Store-Paket 435684, Prüfvorschlag] Zehn statische Glockenhof-Prefabs erhielten in einer Paketkopie neutrale Außenwurzeln. Gefälle und Modellachsen bleiben im Kind erhalten. Unity 6000.6.8f1 bestätigte 16/16 identische Nutzobjekte und 9/9 EditMode-Tests. Kandidat SHA-256 `434526f41615dd916c07f17066892a80aef7f54dba3ac81d7692c2974061dfb3`, [Nachweis](docs/evidence/store-prefab-435684/acceptance.json).

- 2026-11-13 [crypt-three-depths-20261113]: Drei prozedurale Kryptaebenen mit 5–7 Raumknoten, Abzweigen, 4–6 Gegnern und 0–2 Truhen pro Ebene; Rattler auf Ebene III. Vollständiger Rückzug in den Speicher und erneuter Abstieg erneuert Seed, Gegner und Beute; XP/Items und einmalige Brandmal-/Ilyan-Fakten bleiben. AC14/Tokenrevision2 bindet Generator1, Etagenzustände und Beutebelege beim bestehenden Save-Owner; Tod/Laden/Stockwerkwechsel würfeln nicht neu, alte AC11/12 können ausdrücklich einsteigen. Erkenntnis: Mauerecken, Boss-Speichergrenzen und erster Boss-Spawn brauchen die generierte Geometrie (echte Core-REDs a0ca5b1,12ff9a6,16d9c8c,4e6480f); nativer HUD-RED bc30012 verlangte erneute Brandmalentdeckung. GREEN Code cf2a7a96ac84e20253044961b4d1d64d7f6f672d / Tree93be0e1e05865c9f517df6af870460c554fcd4e1: 7308 Core-Assertions (Core/Testquellen bytegleich zu ae3c2e3),38Preflights, CI43362324855 success; Unity6000.6.8f1 PlayMode113/113, EditMode34/34,0Skips. XML-SHA256 Play68d41f3741b0b4ee32f44ec8bfcacaa21a96318d1aa85406e68ba02b805068d5, Edit2220b1e0b6a54d97a719bf54085e43b06dfd682dcb6c13ab06cbf69ea9a6056c. Native Ansichten gesichtet, private Dateien unverändert, Prefs/Settings wiederhergestellt; Evidence crypt-three-depths-20261113/green-play,green-edit,legacy-green-core.log. PR30 bleibt Draft; PR29 auf Waldweg/Bärenhöhle/Folgeversion angepasst. Wald, Fellrüstung und Vier-Fraktionen-Kriegsbären bleiben Design, keine neue APK-/Geräteabnahme. Abschließend folgen nur Dokumentationsänderungen.

- 2026-11-07: Eigenständige Unity-Arena mit C#-Kern, Bewegungs-/Kampf-/Loot-Loop, Touchdarstellung und separaten Core-Tests im Branch `feat/ashen-crypt-vertical-slice` angelegt. Erkenntnis: Original-Fenris-Behauptungen sind keine Engine-Evidenz; Unity-Laufzeit und APK bleiben bis zum echten Build ausdrücklich unbestätigt. Evidence: Ausgangscommit `259242996b9b9455b86040049b4ab76af4d9b37d`, Implementationscommit `eb9ad5b81a676f188ed4a57518b772dd57f8d0e1`, Mathematikreferenz Wolfram-Kernel 2026-11-07 (152 Schadenspunkte, sqrt-Grenzwert 3037000499); CI-Run und Unity-Runtime noch offen.

- 2026-11-07: Unbegrenzte BigInteger-XP/Level-Progression und Mastery-Punkte, einmalige Kill-XP, persistente Ausrüstung und versionierte AC1-PlayerPrefs-Sicherung ergänzt. Erkenntnis: Level und Langzeitfortschritt sind unbegrenzt modelliert, aber Unity/Android-Persistenz bleibt bis zum echten Editor-/Gerätelauf unbelegt. Evidence: TDD-RED `20329c3aaad22675595e68c1d92fe3e9c68a7e67` (CI 42342716687, failure), GREEN `8e028814058c2df24e246e4abc92665f00aeaf64` (Run 42342850516, 325/325 Core-Assertions, Job 128314152742).

- 2026-11-07: Mastery-Punkte als drei permanente Pfade (Might, Vitality, Resolve) investierbar gemacht, AC1->AC2-Migration mit Budgetvalidierung und wirksame Schadens-, HP- und Heilboni implementiert. Erkenntnis: Quellkern besteht 354 deterministische Assertions; Unity-Editor, APK und Android-Persistenz sind weiterhin nicht runtime-verifiziert. Evidence: RED `5586bccdb6220d2b761c930d291a4b510a265929` / CI `42343423770` fehlgeschlagen; GREEN `0f223bb46f7c941ccc038f3aa24c3b6c47581649` / CI `42343517644` / Job `128316170231` / `ALL PASS: 354 deterministic core assertions`; VPS-Readback vom 2026-11-07 ohne Unity-Binary/Lizenzdatei.

- 2026-11-07: Wiederholbare Krypta-Tiefen mit NEXT-CRYPT-Touchknopf, N-Taste, Loot-Vollstaendigkeits-Gate und begrenzter deterministischer Gegner-HP-Skalierung hinzugefuegt; XP/Mastery/Ausruestung bleiben bei Folge- und Wiederholungslaeufen erhalten. Erkenntnis: Krypta-Tiefe ist noch sitzungslokal; Android-/Unity-Laufzeit bleibt unbelegt. Evidence: RED `db862f6f9b3817a812ee59e5b80e236fc22be730` (CI 42346662438 failure); GREEN `1bfbc86381feb1f1720048fb16632f87749d5ee8` (CI 42346740012, Job 128326028737, 373/373 Core-Assertions); Draft PR #1, kein Merge.

- 2026-11-07: Kapitel 2 `Ember Rift / Glutklamm` mit eigener visueller Basalt-/Feuerwelt, neuen Gegnerpositionen und Boss `Ember Warden` inklusive 8-Tick-Telegraph und ausweichbarem Feuerimpuls im deterministischen Kern integriert. Erkenntnis: Boss-Kausalität, Kapitelwechsel und Replay sind per .NET-CI geprüft, Unity-Rendering und Android-APK noch UNVERIFIED. Evidence: RED-Test-Commit `c4c7889b86a0fc36e6a6e3c3e0f04cb96646fa87`; GREEN `6a77df744a7ea6e72632f68190e992b12c721882`, Run `42347612644`, Job `128328654589`, `392/392` Core-Assertions und 8 statische Preflight-Tests; Unity-PlayMode `42347612753` skipped.

- 2026-11-07: Kapitel-Checkpoint im neuen AC3-Save persistiert, AC1/AC2 rueckwaertskompatibel eingelesen und NEXT-CRYPT nach Sieg/Loot mit unveraenderlichem alten Replay-State sowie Save-Readback vor Weltwechsel umgesetzt. Erkenntnis: Neustart kann zur freigeschalteten Glutklamm zurueckkehren; echter Android-/Unity-PlayerPrefs-Lauf bleibt UNVERIFIED. Evidence: RED `f77e98d2d5d1ec6977c96be6738e19749e40391d` / Run `42406191918` failed; GREEN `449e1836c90622562309b54654b81c786e7b67f4` / Run `42406305780` / Job `128504643462` / 413/413 Core-Assertions plus 8 statische Preflights; PlayMode `42406305779` skipped.

- 2026-11-08: Unity CLI beta.17 und Unity Editor 2022.3.62f1 isoliert auf VPS (User unityarpg) installiert, GitHub-PR #1 per SHA geklont und 14 fehlende Unity-.meta-Dateien revisionsstabil angelegt. Erkenntnis: offizielles `unity projects verify` von 14 Fehlern auf 0 Fehler/0 Warnungen; echter Editor-Batchstart EXIT=1 wegen fehlender Unity-Lizenz, daher PlayMode/APK UNVERIFIED. Evidence: RED `60eb15390ecdd706ccca36377093d36424dd503b` CI `42446879996` failure; GREEN `a25e5f81587bd447943a583f7c365356c454bb0e` CI `42446919460` success mit 413 Core-Assertions + 10 Preflights, VPS-Readback `unity editors --installed`, `projects verify`, Editor-Log `No valid Unity Editor license found`; kein Merge.

- 2026-11-08: Unity-Personal-Anmeldung/-Lizenz im isolierten VPS-Account aktiviert; echten Unity-2022.3.62f1-Import von ungueltigem `com.unity.modules.input` befreit und Unity-PlayMode gestartet. Erkenntnis: Paket existiert nicht in BuiltInPackages, alter Unity-Compiler traf TasksMax=160 (pids.max=82), mit TasksMax=512 importiert/kompiliert der Editor sauber; 2/2 reale PlayMode-Smokes bestanden. Evidence: RED `e8fe567324116b6c367fbd3f1852c00893f6e87a` Run `42447581459` failed; GREEN `62ed844ce2deaa1f229c3d476d0b571a09cdc8b0` Run `42447611272` success (413 Core-Assertions + 11 Preflights); VPS Unity-License-Readback active=true, `unity projects verify` 0 Fehler/0 Warnungen, PlayMode XML 2026-11-08T04:41:09Z 2 passed/0 failed, Editor Exit 0. GitHub-PlayMode-Workflow bleibt skipped; APK/Android-Geraet UNVERIFIED, kein Merge.

- 2026-11-09: Offline-Asset-Auswahl fuer Ashen Crypt, Ember Rift und Android-Performance samt privaten Intake-Regeln, .unitypackage-Git-Schutz und 5 reproduzierbaren Python-Tests in Draft-PR #1 integriert. Erkenntnis: Unity-Hub-GUI zeigt noch nicht akzeptierte Nutzungsbedingungen/Keyring-Einrichtung; der offizielle Asset Store lieferte im geprueften VPS-Cache 0 Pakete, daher weder Kaufberechtigung noch Import behauptet. Evidence: `bfcabb0bdb49f38a31419830a11eba4a03560bde`, CI Run `42533207875`, Job `128891754805` success (`413` Core-Assertions + `16` Python-Preflights), Unity-PlayMode `42533207873` skipped; lokal RED ImportError vor Planner, danach 5/5 Planner-Tests gruen; VPS privater Auswahllisten-Readback SHA256 `24baea7a1dda563b55e4dc3e89b8bd95f18823fc27f5d2603087f3e668a0531a`; kein Asset geladen, kein Merge.

- 2026-11-09: Passive visuelle Asset-Bindings fuer Hero, Sword, Monster-Klassen und Krypta-/Glutklamm-Kulissen mit explizitem primitiven Fallback und Prefab-Ablehnung von Skripten, Physik und fehlerhaften Komponenten im separaten Unity-ARPG eingefuegt. Erkenntnis: Freigegebene Mesh-Prefabs lassen sich ohne Einfluss auf deterministische 100-ms-Simulation darstellen; echter Unity-Asset-Store-Import bleibt mangels bestaetigter My-Assets-Sitzung aus (0 private `.unitypackage`), ebenso ein neues Android-APK. Evidence: VPS Unity 2022.3.62f1, RED PlayMode-Kompilierung `CS0103` (fehlende PassiveArtVisuals), nach Implementierung PlayMode XML `/var/lib/unityarpg/.local/share/are-arpg/build-logs/art-bridge-playmode.xml` 5/5 passed, 0 failed, 0 skipped; `python3 -m unittest discover -s Tests/Preflight -q` 16/16 passed; Basis PR-Head `3969d898a5c980bb0f1e56a47f3bec2527ae783f`; nur Source/Tests im GitHub-Draft, kein Merge und keine gekauften Rohassets.

- 2026-11-09: Unity-6-Migration auf 6000.6.8f1 mit offizieller Pipeline 0.10.0-exp.1, Paket-Lock und konsistenten Test-/CI-/Dokupins integriert; Test-Framework-Drift 1.1.33/1.8.0 zuerst real RED reproduziert und gezielt behoben. Erkenntnis: Core bytegleich, echte lokale MCP-StdIO-Proben editor_status/scene_get_hierarchy/console_status erfolgreich; kein direkt in ChatGPT registrierter Unity-Connector und kein Android-Geraetenachweis. Evidence: Code-SHA 91575837c560efaf4068a188631ab886ed391c8d, GitHub Run42664784662/Attempt1/Job129325416518 SUCCESS (413 Core-Assertions +21 Preflights), Unity-GitHub-PlayMode42664784674 SKIPPED; echte Unity6-PlayMode5/5 auf Code-SHA, XML-SHA256 b3bfe738cb9d24734914960c48df71023c22cbeacfe419f9b9e4aae27baf0105; separater VPS-Android-Build Exit0, ARM64/IL2CPP-APK16346460Bytes/SHA256 d535d9bc574c09a1a07fbac359acad47ca6f2af9720457b3ccf8fbbaced29a6e, APK-v2-Debugsignatur gueltig und identischer Signer zur alten Test-APK. Tablet-Installation/Kaltstart/Steuerung/Save-Restore sowie echte Account-Assets bleiben UNVERIFIED; kein Merge, Unity2022 und alte APK erhalten.

- 2026-11-09: Director-Blocker UNTRACKED_GAME_INPUT:Assets/Scenes.meta real reproduziert (Exit2), bestehende Arena-Szene/GUIDs/EditorBuildSettings gezielt versioniert und ProjectState.md als datierten Produktionszustand ergänzt; kein C#-/Core-/Save-Code verändert. Erkenntnis: SHA-gebundene Tests laufen wieder ohne Guard-Ausnahme; andere generierte Settings bleiben im privaten Jobreceipt fingerprinted. Evidence: Code455bb78079c9f851fec5ca0165c2e5ccd0f6e439, CI42676510462/Attempt1/Job129359186830 SUCCESS (413 Core-Assertions+21 Preflights; PR-Testmerge093d6469a5ab5e7633e8deab273ea574d856b7f4), Director-Preflight20261109T184337Z-75ed22c0b13f 21/21, echter Unity6000.6.8f1-PlayMode20261109T184435Z-6867860a60d4 5/5/0skipped, XML-SHA256083e26e28a3ee1ce0020aa2223c4b7020ea68aaba04a1596d60d0917c81caf99 unabhängig gelesen. Eigener Editor danach active; vorhandene APK d535d9bc574c09a1a07fbac359acad47ca6f2af9720457b3ccf8fbbaced29a6e erneut ARM64/IL2CPP/debugsigniert geprüft, weiterhin historischer Code91575837c560efaf4068a188631ab886ed391c8d. Kein neuer APK-/Geräte-/Visual-/Release-Nachweis; ADB leer, Account-Assets weiter offen, PR bleibt Draft und Unity2022 erhalten.

- 2026-11-09: Owner-Paketfreigabe und Director-Zuständigkeit festgehalten; vier Skeleton-Ghost-Grafik-Prefabs privat über bestehenden passiven Binder integriert und drei Ordner-GUIDs versioniert. Erkenntnis: Originalmodelle enthielten Physik; je Grafik-Kopie 2 Komponenten entfernt, Core/Save unverändert. Evidence: Source8e4cfc6a1d27fe79760636b001c33fe10bad1b41 plus privates Overlay-SHA2562aa5cf2c3b0490ff80dad8a56be041c64c17e7e9c7bf7072df5c8ec622ddbbc5, Unity6000.6.8f1-PlayMode am2026-11-09T20:55:46Z 5/5 bestanden/0skipped, XML-SHA25660f07f12a41481307282bd8f97604a2edba1835b28a58217fc84d9a04a60bf7f; Dokumentations-CI42697342873 success auf85eb4e63331075bf27246af7a03c482213191717. Sichtbare Art-/Animations-/Android-Abnahme offen; keine Rohassets öffentlich, kein Merge.

- 2026-11-09: Clone-Metadatenfehler durch CI42697835110/Job129434311927 zuerst real reproduziert:413Core-Assertions bestanden, Preflight orphan metadata:Visuals.meta fehlgeschlagen. README-Anker samt eigener Meta im ansonsten privaten Visual-Ordner ergänzt; Ignore gibt nur diese2Dateien frei, keine Assertion verändert. Handoff-Basis57bbf677cfaab4cdad82df33cc4f214abe50e70a gegen aktuellen Spielsource geprüft: ArpgSimulation, CharacterProgression, ArenaRuntime und PassiveArtVisuals jeweils bytegleich; vorhandene Gameplay-/Save-Struktur wiederverwendet. Reparatur-CI separat zurücklesen.

- 2026-11-09: Owner-Richtung ungecapptes Learn-by-doing/immersive Gebietswechsel umgesetzt:4BigInteger-Übungsdisziplinen aus wirksamen Treffern/Heilung, AC4 mit AC1/2/3-Migration, begehbarer Norddurchgang statt NextCrypt-Fenster/N-Taste; HP/Fokus/Cooldowns reisen mit, Save-Readback vor Weltwechsel. Erkenntnis: bisherige Kill-XP/Mastery/100ms bleiben erhalten, kein fertiges Weltstreaming/Sammel-/Handwerkssystem. Evidence: RED13539ead81d326409d27b6fa8ac543fc8864f0df/CI42700842950 failure; GREEN1dde63549cd8ffb8d205d5d716d8a8767ac10f48/CI42701423292 success, echter SDK8-Core449Assertions und21Preflights, Unity6000.6.8f1-Director20261109T212041Z-5b0ca5aae788 7/7/0skipped inklClient-Ticking undAC4-Roundtrip, XML-SHA25607a43ef09e61c1c77b2b0c8365933a8ed2af688f5f2166fabf200b90db076760. Owner-Save vorTest privatgesichert; eigenerprivaterPrefab-Builder außerhalbAssets erhalten, Guard unverändert. Kein neuerAPK-/Geräte-/Art-/Release-/Mergebeleg.

- 2026-11-10: Aschengrenze-Arrival als Kapitel-1-Projektion mit Lager, Markt, Wachturm, Signalfeuer, Nordweg und NPC-Anzeigenamen eingefuegt, Core/AC5/100ms unangetastet. Erkenntnis: Sichtbare Siedlungsorientierung ist bereits mit dem alten lokalen Social-Owner spielbar, aber kein neuer Quest-/Geruechte-State. Evidence: Unity6 RED 686565f03389e5da7558489c3d68c8b4798da46f Job 20261110T005607Z-7fe76b03beed 9/10 (eine erwartete fehlende Landmarke); GREEN 959e731e46ba07a89edf0134d5d818a54d31ced2 Job 20261110T005851Z-0dd84178f62a 10/10 XML-SHA256 fd6d4e5555b0131739e5f4a360479977362236be7dbe826e7f0af6efb4634502; Preflight Job 20261110T005924Z-d31b89d2b2ef 21/21; echte Unity6-GameView 960x540 PNG-SHA256 784a9a1d74f516fa864a4ba04a5fd95832127346cc2472cb09f091573b74be60. APK-Ausfuehrung durch Tool-Sicherheitsgate blockiert; physische Android-Abnahme, finale Art und NPC-Issues #2-#6 offen.

- 2026-11-10: Aschengrenze-SupplyDispute als AC5-gebundenen Lagerfehlbestand (8/10 bei neuen, unveraenderte Werte bei alten Saves), echte Rationsuebergabe an Mara und Wahl zwischen Ilyan-Hilfe, echter Gewalt oder Vorratsauffuellung implementiert; kein zweiter Quest- oder NPC-Speicher. Erkenntnis: Nur vorhandene SocialLedger-, NpcMemory- und ArenaSimulation-Owner duerfen Spielerproviant, Lager, Cooldown und persoenliche Beziehung veraendern; ein vermuteter Taeter ist kein belegter Taeter. Evidence: RED lokal 01393282efcfe66a4794ad01eaf583c832d704bd, Unity6 Director 20261110T011928Z-4767bf72bbf5 mit 10/11 (fehlende Lager-Landmarke); GREEN Code b2f20402cd5e5e764aab77599c790982db9a56df, 11/11 Unity6 Director 20261110T012422Z-921b8fdaf272, XML SHA256 7a59a9373a568f06514b2de31ac4858431a7c55b4d961cfadabde036556a5f3b; Preflight 20261110T012609Z-20df6fcea512 21/21; GitHub-Tree fe87c9ad16b4f41847e3e100293cdd6c15ffe831, Core Run 42735722284/1 Job 129564341966: 654 echte C#-Assertions und 21 Preflights bestanden. PlayMode-GameView-Neuaufnahme derzeit blockiert durch Unity-Pipeline-Verbindungsabbruch; kein neuer APK-/Tablet-Nachweis, AC6/Zeugenschaft #2-#6 weiter offen.

- 2026-11-10: Aschengrenze PR7-Reviewfix 2026-11-10: CodeRabbit-Fehler korrigiert (Kapitel-1-HUD-Name vereinheitlicht; Unity-PlayMode isoliert realen Kapitel-2-Save und stellt beide PlayerPrefs-Schluessel wieder her, keine Core-Authority-Aenderung); Funktionsdokumentation erweitert. Erkenntnis: vor dem Fix war echter Unity-RED mit Kapitel-2-Save 9/10 (fehlende Chapter-1-Geometrie), nach Fix 10/10, 0 Skips; Owner-Save wird nicht geloescht. Evidence: PR https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/7, RED Source 3dbcd1d3823afc940c1f3188269efe60bfb06260 Director 20261110T015849Z-274637b50c11 XML-SHA256 1a008e8f55eb4b4e429c5df3796345699c1721fd48ef32a5ff453a4da79af40a, GREEN Source 1699e79a2903948eb2b3a080b634c4d0b89f0f50 Director 20261110T020112Z-fd826a2c13dd XML-SHA256 25c4bc3919d09f3d6dc23e3ac1b633a73ffb0b9e952482a83153c7d11a64c52b, .NET8 Core 635 Assertions und 20261110T020228Z-8b8e35ca41a2 21 Preflights. Remote-GitHub-CI und Merge-Readback gesondert erforderlich, Android-APK/Geraeteabnahme fuer diese Revision unverified.

- 2026-11-10: PR8-Reviewfix 2026-11-10 auf der nachweislich gemergten Aschengrenze-Basis (main b4ca551bfd057f394f731d91d8431b90fa059073): negative Spendenantworten genauer, `CampCapacity=10` und `MaraNpcId=1` kanonisch; mobile Touch-Labels ohne G-Taste; zehn Rationsvisuals folgen ausschliesslich aktuellem Core-Bestand; `foundSkill` als UI-Handled-Kontext benannt; PlayMode-Profil isoliert und PlayerPrefs wiederhergestellt. Erkenntnis: Keine neue Lager-/NPC-Authority, echte Core-Handlung bewirkt 8->9 sichtbare Rationen; leerer Proviant/ausgeschaltete Mara/Cooldown/Distanz erzeugen ohne Resource-Mutation gezielte Antworten. Evidence: TDD Core-RED `a925fe55d326ec2642b017d207ad664f5031d3e0` (fehlende Konstanten), Unity6-RED `e865d07308a3b19ca3dbccd1add94d719a77f5b5` Director `20261110T021230Z-c5e9ccc682d3` Compile-Fail (fehlendes DonationButtonLabel); GREEN `b47b5579b25cbe73b6dcc2087ca81efea82a83c6` Unity6000.6.8f1 Director `20261110T021455Z-987c0ab354f6` 11/11/0skipped XML-SHA256 `5e889c1ce5824fead0c82cc08bae8ade91bd45620527db1a37b249459194f0f6`, .NET8 661 echte Core-Assertions, Preflight Director `20261110T021547Z-8428d8f87e0d` 21/21. Cloud-PR8 CI/Review-/Merge-Readback ausstehend; Android-APK/Geraet nicht abgenommen, AC6 #2-#6 offen.

- 2026-11-11 [loot-affix-20261111]: Versionierte Core-Lootdefinitionen, deterministische Item-/Affixbelege und AC7-Checkpoint-Laden integriert; Unity bindet den Katalog bei Start und Restart. Erkenntnis: Neustart verlor zuerst die Katalogbindung (echter Unity-RED); Legacy-Balance, AC5-Hashes, BigInteger-Progression und 100 ms bleiben erhalten, AC6 bleibt reserviert. Evidence: Code 04b0ab6f4b4ae4f2a7b84875754fee53c77f8d6a; GitHub 720d252025fa9f6a5865ed3b7ab7158dc09c0b1d unterscheidet sich nur durch entfernte private Auditdoku, CI42981698603/Job130393372363 PASS (816 Core +22 Preflights); Unity6000.6.8f1 PlayMode12/12 Job20261111T074137Z-1e86020967ff XML93d3c90b12bb586c4368927028c4d273ba58cb4b397c071b7d5573812a75bfb1, EditMode3/3 Job20261111T074444Z-155171cd692e XML9430be8ab952dc6b2b667197ca1126a940574a373ecd0cbe176de245a144c722, jeweils0Skips. Unveraenderte Welt: Killtick6, Rare weapon.upgrade=8, Save/Load/Replay identisch. Kein Android-/Release-Nachweis; PR12-Merge nur nach finalem CI-/Review-Readback.

- 2026-11-12 [world-textures-20261112]: 33 private Texturkarten aus Game Buffs in 18 Weltoberflaechen eingebunden; 45 gebundene Welttexturen auf Android ASTC 6x6/max.1024/Mipmaps begrenzt. Fables HUD, Menues und Kameracode bytegleich erhalten. Erkenntnis: Palette-Meshes brauchen eigene planare UVs; die bestehende Kampfkamera nutzt 5.4 m bei unveraendertem 4.2-m-Standard, der veraltete Test ist nun zustandsgebunden. Evidence: Unity 6000.6.8f1 Code 04856e9d79799ba47a26390d1b3a4113a187ec3a Assets-Tree dc941e100d42618890e6016180a6516530483c6b; PlayMode 96/96 XML 4ec3e1938825203db6593410eba20e2d3fcb5d5346c2a9e6b165eadb2547ef7d; EditMode 31/31 XML 15825d6f07e9c3fa717a23ecd39c250d2aa6cff0ee12a05d6c189ef0d4c4e2b3; 0 Skips, PrivateArt/Spielstaende/Settings im Test unveraendert bzw. wiederhergestellt. Kein neuer APK-/Tablet-Leistungsnachweis; visueller Reviewstand.

- 2026-11-12 [rattler-pr25-20261112]: Akt7 mit blindem MaulwurfRattler, Schleichen, AC12-Checkpoint und Halsbrandmal-Bericht integriert; Review korrigiert Windup-Laden nach Wahrnehmungsablauf, extreme Save-Koordinaten und fehlende Input/HUD-Aufrufe. Erkenntnis: echte Core-REDs bestaetigen beide Speicherfehler; Kamera-Regression benoetigt begrenzte Praesentationszeit statt Wallclock-Warten (Kamera unveraendert). Evidence: Core1840+38statische Preflights auf ea516a20111977c0701486da41651b687db6c90a; Unity6000.6.8f1 PlayMode68/68/0Skips auf ede7bc088a0a202cc26656c552473ad6b0b8006b, AssetsTree 14524020e9d6f8e8e19065d0ae13e4c36f2eb082, XML-SHA256 b8db82414f8fdaa44c06eb2082b76f67f5ef3f4412c39d6a5ed6cd09fedb1e66; EditMode31/31/0Skips auf ea516a2 mit bytegleichem ScriptsTree 0a64b7df3142e72cc302d4c5e0f3d5a4dd465e5b, XML-SHA256 b463b864e5ebee53270c3c9b6bc5b0109e1679cdaa335d4d29060a24126cb1e2. Privates Originalpaket244853 SHA25670bbdc8ed06dbd48c08cd71fb9e34c10f3a4723d3fbf138b3038f5e881329018: LOD1/2107Vertices, vier echte Clips, native Knochenbewegung und Brandmalbindung bestanden; Owner-Save/Settings wiederhergestellt. Offen: finale Wappenzeichnung, Kameraverdeckung am Hoehlenrand und Android-Geraeteabnahme; GitHub-CI/Review-/Merge-Readback folgt vor Merge, keine Rohassets oeffentlich.

- 2026-11-12 [integration-pr25-pr28-20261112]: PR25 nach CodeRabbit-success und sechs aufgeloesten Threads als 86bae8f108aaf1ee508dd7b24dc448e49c2bdc2a gemergt; API/Git-Fetch bestaetigen Tree 7bf2f7901c06614fc81577028a1b1a67b4d9305d. PR28 gegen neues main zusammengefuehrt: beide Memory-Eintraege und Fables sechs UI-/Kameradateien bytegleich erhalten, Zoomtest mit Fable-Grenzen und begrenzten Praesentationsschritten. Erkenntnis: separate Tests waren kein Integrationsbeleg; gemeinsamer Code 18434fca1cca9511bce2cb94685adb6d50c39bb1 / Tree dfe0edbde43c00c3f7c346be74b894507f151b67 besteht 1840 Core-Assertions, 38 Preflights, CI43233152350/Job131233459028 success sowie Unity6000.6.8f1 PlayMode98/98 und EditMode31/31, jeweils0Skips. XML-SHA256 Play 01d86f14ab9bd061d5b893460d4719512962b36d041c96414959fcfa636e146f, Edit 6109c139c3e17f260f3a18e0d9f505f471eaba968c6aa3e6fd6483eb63d743fd. Native Tests mit privaten Texturen und Creep im isolierten Workspace; Prefs/Settings wiederhergestellt, private Assets unveraendert. PR28 bleibt Draft zur Sichtpruefung; Hoehlenverdeckung, Horizonte, Patientenmodelle und finales Wappen offen, kein neuer APK-/Tab-A9-Nachweis.

- 2026-11-12 [rattler-brand-scale-20261112]: Dunkle Sichtverdeckung als uebergrosses Halsbrandmal identifiziert (native Bounds ca.31m, keine Hoehlenwand); private Skalierung ueber RattlerBrandAuthoring auf 0.24m Ausgangsmass korrigiert, Kamera/UI/Core unveraendert. Owner: primaer Lore-Hinweis, kleine Grafik akzeptiert, keine separate Tattoo-Funktion. Evidence: echter RED ef7ca94b3e2a9c05a36cf8c83c8499add38f66f6 mit31.1792355m; GREEN6ba7623ecd55ce0fc7e8c0bcf29a126527ead8b7 / Tree36731d3d0ecb7b5ddf7f217439bfb7ccb372f43a, Core1840+38Preflights, CI43331070721 success, Unity6000.6.8f1 PlayMode98/98 und EditMode31/31/0Skips. XML-SHA256 Play79689490c06dd48e7a99a1f2067927928dc70757c5f075ce0a0a93245b3eab87, Editf500ac1e6aa29807403c43e70c47527220f5fe54d801153b4bf027d4db83687e. Neues natives Bild ohne Verdeckung; einziger privater Diff: Brandmal-localScale in CryptRattler.prefab, SHA25633bc54305504e2609e20c487aa140727ce5a957dd3499ac9209ecc42b1eca5fa. Tests bewahren private Dateien, Prefs/Settings wiederhergestellt; Evidence unter rattler-view-20261112. PR28 bleibt Draft; Horizonte/Patientenmodelle offen, kein APK-/Geraetetest.

- 2026-11-13 [outdoor-horizons-20261113]: Bedeckten Himmel, niedrige Huegel und texturierten Fernboden fuer Dorf/Aschenstrasse/Muehle ergaenzt; statische kollisionsfreie Praesentation ausserhalb der Bewegungsgrenze, 910 eigene Vertices plus zwei optionale vorhandene Felsgruppen, Fable-UI/Kamera/Core unveraendert. Erkenntnis: erster technisch gruener Stand wirkte im nativen Bild wie eine hohe Wand; finale Silhouette abgesenkt und Boden zur Ferne verblendet. Evidence: echter RED785892c245a313716e523160d0eed39645b9fced scheitert am fehlenden Muehlenhorizont; finaler Code e32fd6b3b72e21c780e32e9b56a21de7b56fa4cd / Tree7af5149addbac53e9024efd575283c5543526f36, Core1840+38Preflights, CI43333802027/Job131584764382 success; Unity6000.6.8f1 PlayMode99/99 und EditMode31/31/0Skips. XML-SHA256 Play30f59fc3d3307d8e60c413bf9a49a037d143c3c6ea5da77ff4f20af08cf70108, Editffa2fead54887ff9c7f6cccdc8b1bb5ae7552ca600a7d1dea6d2bb2ccee38245. Test prueft Gesamtbudget<30000Vertices, Shader, Save/Core-Unveraendertheit und Entfernung bei Innenraumreise; drei native Aussenansichten gesichtet. Prefs/Settings wiederhergestellt, private Dateien unveraendert; Evidence outdoor-horizons-20261112/refined-play und refined-edit. PR28 bleibt Draft, Patientenmodelle/weitere Landschaftsdetails offen; kein APK-/Android-Leistungsnachweis.

- 2026-11-13 [mill-patients-20261113]: Drei Kapselpatienten durch private, statisch gebackene Dorfhumanoide mit Decken ersetzt (5648/5263/5648Vertices, keine Animator-/Physikkomponenten); gespeicherte Population und Verschwinden bleiben allein im Core. Erkenntnis: rohe Vendor-Materialien verloren ihre Farben; vorhandene gebackene Dorfatlanten erhalten Haut/Kleidung. Zwei native REDs: 2e10bebb23362e2e98d174fe697fd1a244e12cb6 fehlende Modelle, fa4031e7c2729692f6246715299e9be49a7db992 fehlende Farbtextur. GREEN665f681f1e91d262f23994f988bd7f0df51759b4 / Tree d9c687de3343fe74c37916dff6daa7bd75511b43: Core1840+38Preflights, CI43336707652/Job131594594545 success, Unity6000.6.8f1 PlayMode100/100 und EditMode31/31/0Skips. XML-SHA256 Playd1c19a01eddc98dc9b253777b93d534ce7e5519749dd33e42462beb78642e0da, Editf185bb9e84f4af8b29380919c6a43609f770c98685b09a6c3b036f27d1362f86. Native Nahaufnahmen und Test bestaetigen drei->zwei Patienten, leeres Bett nach Laden, korrekte Bettmasse, Farbtexturen, Save/Core-Unveraendertheit und Entfernung bei Reise. Originalassets unveraendert; einmalige Importnormalisierung ausschliesslich sechs neuer Patientenmaterialien separat erfasst, finale Laeufe mit unveraenderten privaten Dateien und wiederhergestellten Prefs/Settings. Evidence mill-patients-20261113/stable-play, stable-edit, author-result.json, corrected-author-result.json und import-delta.json; Editor-Reproduktion Build Private Mill Patients. PR28 bleibt Draft; Kamera/UI unveraendert, kein APK-/Android-Leistungsnachweis.

- 2026-11-13 [mill-refuge-20261113]: Muehlenzuflucht mit Schutzdach, Bretterzugang, Stoffbetten und Pflegezeug sowie niedrigen Strassenrandbueschen/Felsen ergaenzt. Vier0.24m-Stuetzen teilen kanonische Core-/Renderkoordinaten; Hauptweg und Hinweise bleiben erreichbar, reale Bewegung stoppt an den Stuetzen. Erkenntnis: AshGrass war ein36Vertex-Platzhalter; zwei echte Dorfbusch-Kopien (1920/2064Vertices) ersetzen ihn, vorhandene private Dateien bleiben bei Autorenerzeugung unveraendert. RED007fd396dbac130255b9a4d19d493cd62a0d0ac4 Core/CI43339244396 failure; nativer Pflanzen-REDa1b68591836427b86538b3dd0ff642c48e3a9df9. GREEN6947fadf3d8baf1e923ae05b5e37b2a91c064c32 / Tree a5863fb98f337bf240a654bb902247bbcd359904: Core1866+38Preflights, CI43340748087/Job131608141380 success, Unity6000.6.8f1 PlayMode101/101 und EditMode31/31/0Skips. XML-SHA256 Playdbb85d7ac2537261dd0968d205ef569fefb331c9183ac007533cf2c99368084b, Edit47de07b33c2b707abde5dcf6af680a4225f8c568c00911523d50e9ee4c6b414d. Native Ansichten von Zuflucht und Strasse gesichtet; neuer Test prueft Stuetzentreue, Vegetation, Geometriebudget, Save/Core-Unveraendertheit beim Rendern und Reisebereinigung, bestehende Story-/Krypta-/Rattlerregressionen bestanden. Private Dateien in Tests unveraendert, Prefs/Settings wiederhergestellt. Evidence mill-refuge-20261113/refined-play, refined-edit, author-result.json; Extract Private Roadside Shrubs reproduziert neue Bindungen. Save-Vertrag/Fable-UI/Kamera unveraendert, PR28 bleibt Draft; kein APK-/Android-Leistungsnachweis.

- 2026-11-13 [pr28-review-merge-20261113]: Owner beauftragt PR28 bis zum Merge; Draft aufgehoben,15 initiale Reviewthreads gezielt bearbeitet (zwei Duplikate): Portraet-Layer/Lebensdauer, Legacy-Reset, seitliche Kameranachfuehrung, nahe Verdeckung, Mausgesten, echte Minikartenausgaenge, endlicher XP-Balken, Inventarseiten, Viewport-Neulayout, optionale Prefabliste/UV-Quellnachweis und explizit zwei Patienten nach Reload. Erkenntnis: echter nativer RED79ac8513907177f8a0f10c2a2abf4f6d9ebf0170 mit4 Fehlern; RED1270dff0437a3d57e35172e656e0e4385f8f4aa3 mit6 PlayMode+2 EditMode-Fehlern; Panelverdacht widerlegt. GREEN ef2926f0e0fe0242492638ae3fdabd9aad0fef37 / Tree8f5489b51948a3cf956e5420d6fd75134288ada8: Core1866+38Preflights, Unity6000.6.8f1 PlayMode111/111 und EditMode33/33,0Skips. XML-SHA256 Playe56d84591c4ad8187b545205a17438b9b2add47791c650287c52e17ef51df497, Edit89de9c90abb9d7df9a935847da1ca45caf71e004c7009c489942dad7744f438b. Private Dateien unveraendert, Prefs/Settings wiederhergestellt; Evidence pr28-merge-20261113/green-play,green-edit,green-core.log; finale CI-/Review-/Merge-Readbacks separat unter /workspace/scratch/ashen-continuation/pr28-merge-final.json. Nachreview: fehlender Fixtureordner auf frischem Checkout01dd3813a261049a8631b97966ec84a03a542ff7 realer RED; eigene leere Ordner werden jetzt sicher angelegt/entfernt. GREEN5cb18744f87a42691de42d60cb4cd148b504001b: sauberer Checkout2/2 und privater EditMode33/33,0Skips, XML6e3fb5deb7b94106bffa1fd358297f8cb246612df2923be7d6510d5b4522d0f2; Runtime-/Editor-Quelltrees bytegleich zu ef2926f. Weiterer Fixture-REDccef6e2f08c9a6a15598b787d73b47fd4fbeddd6 belegt Loeschen einer noch nicht importierten Bestandsdatei; Snapshot folgt nun dem synchronen Import. GREENdf36319e2bf4d13e7a6467664a949719d561543e: privater EditMode34/34, sauberer Checkout3/3,0Skips; XML05cb0295fb3a0c5d0c76ddbaccade32a8f3d3185b9c777cf6ddd9c817ac2b756, private Dateien unveraendert und Prefs/Settings wiederhergestellt. Nur Memory/ProjectState folgen df36319; kein Core-/Saveformatwechsel, keine APK-/Android-Leistungsmessung. Aschenzoll bleibt separater Draft PR29; optionale Shader-Mikrooptimierung kein Mergeblocker.

- 2026-11-13 [woodland-equipment-20261113]: Prozeduraler Wald zwischen Mühle und Aschenzoll mit 8 Lichtungen, 16 Gegnern, optionalen Truhen, Hügeln und festen Storyankern; Bärenjungenentscheidung, persönliche Meldung/Schutz durch Mara oder einmalige Fellrüstung. AC15/16 erhalten Dungeon/Story und binden Waldcheckpoint sowie 36 Waffen-/Schildmodelle mit tatsächlichen Affix-, Ausrüstungs- und Kampfwerten. Erkenntnis: reale Tests fanden Haste-Rundung, ausgeblendeten Fernboden und zwei falsche Materialbindungen; alle korrigiert. GREEN 35a93fb227631c930a54406464a05f6a06ea7f3f / Tree6924df611560606e360b069f85d9b380ad70484d: 7860 Core-Assertions,38Preflights, CI43390238851 success; Unity6000.6.8f1 PlayMode116/116, EditMode34/34,0Skips. XML-SHA256 Playcbe1b8d9e8b0e99f885db807235c545ebd46c7eddf82f47fd5eec932cdfdf9f7, Edit9e7c07cef309edb14b8a48bd5f31918846ebe91e4c0995c5de8985eaee6da1c7. Native Wald-/Höhlen-/36-Modellansichten gesichtet; private Dateien in Tests unverändert, Prefs/Settings wiederhergestellt. Evidence woodland-runs-20261113/play-stable,edit-stable,author-stable; Autorenschritt ändert nur eigene private Bindungen/Importmetadaten. PR31 bleibt auf PR30 gestapelt; Aschenzoll ist Ankunft, vollständige Transportermittlung und Fraktionskrieg bleiben offen. Kein neuer APK-/Tab-A9-Leistungsnachweis. Abschließend nur Dokumentation/Ignore.

- 2026-11-13 [npc-forge-ilyan-20261113]: Eigenständige Pure-C#-Registry mit fest gepinnten v1-Hashes, ganzzahliger Utility, harten Aktionsrechten, Hysterese und individuellem Herkunftsgedächtnis im vorhandenen SocialLedger; AC17 erhält historische Save-/Equipmentverträge und vollständige Dorf-/Entscheidungskontinuität. Echte Ilyan-Proviantübergabe verändert Erinnerung/Beziehung, spätere Begrüßung und sichtbare Hinwendung auch nach PlayerPrefs-Reload; Dorn lernt Diebstahl nur bei zulässiger Sicht. Erkenntnis: gespeicherte Entscheidungen benötigten auch Beobachtungen/Haltezeiten; der alte Bewegungs-Smoke musste einen ausgeruhten NPC verlangen, da Ruhen nun berechtigt ist. Native RED d655650c954aa585c36bc632bea2e6a21cb74d83 0/1; Nachbar-RED5862f1d9e34ca40adeb1f6e61b60269262889f23 116/117. GREEN97f91309d93112264d8b6c33dc2067f60dbfd7c2 / Tree06328a7fe42b13d3d2cb68807b9f55daa860269f: 7952 Core-Assertions,38Preflights, CI43395170499 success; Unity6000.6.8f1 PlayMode117/117, EditMode34/34,0Skips. XML-SHA256 Playbf1ff766a4e01fe355fd1219e70c9f1930ff3a258fb33a6e97e784079998989d, Edit018df62f5a265e86aa5d4690b91e27857ab5957c1a007efa197fc28639106908. Native Ilyan-Ansicht gesichtet; private Assets unverändert, Prefs/Settings wiederhergestellt. Evidence npc-forge-20261113/stable-play,stable-edit; Editorinspector zeigt Live-Daten und isolierte Kandidaten. Gemessene .NET8-X64-Baseline ca.5.93µs/3-NPC-Dorftick, kein Android-/Framezeitbeleg. PR32 bleibt Draft auf PR31; Begleiter, neuronale Offline-Experimente, breitere Population, Android/Leistung und Verkaufspaket sind laufende Folgeblöcke, kein behauptetes fertiges Gesamtprodukt.

- 2026-11-13 [npc-forge-companion-population-20261113]: Jäger als eigener Begleiter mit kausaler BigInteger-Übung, Ausrüstung, Versorgung, Warten/Wiederaufnahme und dauerhaftem Tod; persönliche Story-/Tiererinnerungen, exakte Migration und AC18v2 integriert. Erkenntnis: Etagen-/Seedtrennung, endgültige Passageankunft und zugelassene Tieraktionen mussten explizit gebunden werden; Offline-Trainingskandidat fiel im Holdout durch, korrigierte neuronale/Utility-Policies bestehen je1722 Fälle, Utility bleibt schnellerer Standard. Code92228ca3c33aa8b7b3f23a6f297592911e557fde / Tree02106a20e77734da96ca3ae1951f008efe42bb8c:8014Core+38Preflights,CI43411329628 success; Unity6000.6.8f1 Play119/119,Edit36/36,0Skips. XML-SHA256 Play262b7e9680e1b4684cc9db52eec624523a6316759bdd2e102b6796312ddf6f60,Edit399b507b1eacfce992f6095f1cc1638a083ff8b851aa37e2da71d594cca624cc. Vorheriger600s-Importlauf TIMEOUT, keine Runtime-Evidenz; begrenzter1800s-Wiederholungslauf bestanden. APK241545981Bytes/SHA2561a17d959080d9204b351809e468d035c9dbf1e7801e9711da95b1f16b46a27b6 tatsächlich neu gebaut:ARM64/IL2CPP,v2-Signatur,ZIP/ELF16KiB geprüft. Private Assets unverändert,Prefs/Settings wiederhergestellt; docs/evidence/npc-forge-20261113 enthält Readbacks/Forschung. Kein physischer Tab-A9-/FPS-Beleg, keine neue C++-Runtime. Besitzer übernimmt Paketveröffentlichung; Spielarbeit geht mit bestätigtem leerem Tiertransport und Beweisentscheidung in Aschenzoll weiter.

- 2026-11-13 [memory-forge-package-20261113]: Eigenständiges Unity-Quellpaket mit Registry-/Controller-Assets, Inspector, lokalem Beispiel, DE/EN-Anleitung und ausschließlich eigenem Exportumfang erstellt; Besitzer übernimmt Veröffentlichung für9.50USD einmalig. Erkenntnis: Sample-Shaders mussten serialisiert bleiben, der Spiel-Bootstrap durfte fremde Szenen nicht übernehmen; Linux-Xvfb benötigte Fensterfokus und einen prozesslokalen Null-Audioausgang. Source8a37cc0d9d7977df468e9b1462d809a66302562d,CI43417153387 success (8014Core,109Sample,40Preflights); nativer Bootstrapschutz4/4. ExportSHA25644412f0b5b6d811ca1000f54a6157989f154dab8b0faf463a0f2c1c6a135e4a5,53147Bytes,55Assetpfade; leerer Built-in-Import99Dateien bytegleich,Edit8/8,Play1/1,0Skips (XML74d858f9812061b2fe8ca66186d4b7e9e556b6ee07e02ba6bd41711e68e3f300 / 643478648d6128cf64de6f28a2598e2c501f103b3cdcbcfdf1a2e7a9e6645cdf). URP8/8+1/1 und echter Linux-Player auf2dec62440a5c02ed1d51944dc2cb92fc8c505791; Runtime/Editor/Sample zum Export bytegleich, nur2Dokumentationen präzisiert. Unabhängiger Save-Readback:Tick64,Trust1200,Gratitude2000,2Rationen,1Hilfserinnerung,exakte Reserialisierung. Android-IL2CPP-ARM64-APK23964622Bytes/SHA256a385f3afb42e35f9240d3d99191b7c4370153cb0c2aede9a3467abfa84772f27,v2-Signatur,ZIP/ELF16KiB geprüft. Evidence docs/evidence/memory-forge-package-20261113; Download mit freigegebenem Cover,Logo und2echten Player-Vorschauen. Kein physischer Gerätetest und keine Store-Veröffentlichung; finale Portal-Bildformate/Publisherfelder übernimmt der Besitzer.

- 2026-11-13 [woodland-review-20261113]: Neustart erhält den fortgeschrittenen Wald-RNG unabhängig vom Spielercheckpoint; fehlende Pflanzen und Boden teilen ein beim Gebietswechsel freigegebenes Ersatzmaterial. Erkenntnis: Tod darf den bestehenden Run nicht neu würfeln, Unity-Objektzerstörung entsorgt eigene Materialien nicht automatisch. RNG-RED49b84408fb43d62aa595985aad13a256f1a3ce87, GREENd7276d46d958b4f9ba4de50f63f540192c88450e:7862Core+38Preflights,CI43427045363 success. Material-RED924441e96b05ff3e038f047bd9a9f597cc689479 nativ0/1; Fixd7862329b62edfe0ea080bfd778014ba9eb084c8, integrierter Nachweis35ed66d98dbb083e1d9788751a72ad530251e351:Unity6000.6.8f1 gezielt4/4 inklusive Waldreise und beiden Aschenzollzweigen, XMLb4e3c1875af919de4d801b0a6fd5655438c2aa316b1c1031fc49c6bb6297a80a. Private Dateien unverändert, Prefs/Settings wiederhergestellt; docs/evidence/woodland-review-20261113. Kein neuer Gerätebeleg.

- 2026-11-13 [companion-xp-review-20261113]: Besitzerentscheidung umgesetzt: Jäger-Alleinkills vergeben ausschließlich seine kausale Übung, keine Spieler-XP oder Spielerkills; Beute und Storyabschluss bleiben verfügbar. Eigener Killzähler im AC18v3 trennt Zuschreibung vom gemeinsamen monotonen Beuteordinal; alte v1/v2-Spielstände behalten historische Werte. Erkenntnis: Killzuschreibung darf weder Beute-IDs wiederverwenden noch bei Save/Replay Fortschritt duplizieren. RED089a98e953e74555255d25212edebeb157587038, GREENf61b14c7eba33d1353f09bd4c9117f5f1c645b22:8025Core+38Preflights,CI43427550066 success. Nativer Jäger-/Waldablauf auf27907d609a82cbc12bbe2085ca1375009a1a7d61 bestanden2/2; dessen separater Sampletest war erwartetes RED. Integrierter bcb4296feb7bf76a2106b9af6c0146b3b21e6704 besteht121/121 Spieltests (Sample-Rundung separat repariert);0377c9ffd7139114673206dabb32072849923061 besteht40Spiel- und8Sample-EditModefälle. Exakte XML-Hashes und getrennte Ergebnisse in docs/evidence/npc-forge-20261113/companion-xp-review.json. Private Dateien unverändert, Prefs/Settings wiederhergestellt; keine neue Android-Geräteabnahme.

- 2026-11-13 [memory-forge-package-review-20261113]: Paket1.0.1 verarbeitet explizite100ms-Schritte aus FixedUpdate mit ganzzahliger Mikrosekunden-Akkumulation; Renderaufrufe verändern keine Spielticks. Reproduzierbare Vorbereitung kopiert vier reine Prüfquellen ins isolierte Unity-Projekt. Erkenntnis: native REDs zeigten Renderabhängigkeit und anschließend Float-Rundung (9 statt10Ticks). Source9734b6baf3b4c7a2305f7f92ab7750f914f83357,CI43429828316 success; echter Built-in-Upgradeimport99Dateien bytegleich,Edit8/8,Play2/2, URPPlay2/2, Linux-Player tatsächlich ausgeführt und Save unabhängig exakt zurückgelesen. Export53737Bytes/SHA2566b233f6118deab7676022be59543e0fdcbc6a3f99d3fecce5ac4b644482043f2; neues AndroidARM64/IL2CPP-APK23965862Bytes/SHA2566432ac072d941b3b1be7ae22c624629b8122a6a9e306de27a4e3fccc1b693364, gültigev2-Signatur und ZIP-/ELF16KiB. XML-/Build-/Playerbelege unter docs/evidence/memory-forge-package-20261113/release-1.0.1; Prüfsourcen im Übergabe-ZIP. Kein physischer Gerätetest; Besitzer veröffentlicht selbst für9.50USD.

- 2026-11-13 [aschenzoll-freight-20261113]: Gewählten leeren Tiertransport spielbar gemacht: drei örtliche Hinweise, exklusiv Original sichern/aufnehmen oder Weitergabe verfolgen/oben tatsächlich prüfen, persönlicher Ilyan-Bericht und dauerhafter Journalzweig; AC19 erhält AC1–18. Erkenntnis: Ankunft ist kein Beweisbesitz und Bericht bleibt lokales Wissen; native Sichtprüfung verlangte kleinere Schilder und Waldhintergrund. Code35ed66d98dbb083e1d9788751a72ad530251e351,Tree d14b646eb85bb630387c542f4cf19b3214382f77,CI43433696048 success:8096Core+109Sample+40Preflights. Unity6000.6.8f1:121/121 Spiel-PlayMode aufbcb4296feb7bf76a2106b9af6c0146b3b21e6704; getrennte Samplekorrektur0377c9ffd7139114673206dabb32072849923061 besteht2/2Play+48/48Edit. Letzte Wald-/Stationsregression auf35ed66d:4/4,XMLb4e3c1875af919de4d801b0a6fd5655438c2aa316b1c1031fc49c6bb6297a80a; vollständige Resultate in docs/evidence/aschenzoll-freight-20261113. Private Dateien unverändert, Prefs/Settings wiederhergestellt. Nordwechsel, Auftraggeber und Vermisstenschicksale offen; kein neuer Story-APK-/Gerätetest.

- 2026-11-13 [npc-review2-20261113]: Ungültige NMF-Datensatzlängen werden ohne Ausnahme abgelehnt; der Jäger hält außerhalb des Kampfes mit, O öffnet Begleiter und B bleibt NPC-Angriff. Expliziter Dorfneustart speichert den geheilten Spieler bei erhaltener Uhr, NPC-Positionen und Erinnerung; normales Laden eines toten Spielstands heilt nicht. Erkenntnis: Neustart hatte die laufende Dorfkontinuität verworfen und den toten Vorzustand gespeichert. Core-RED7c87efaab41f6dfaf4bba286ec895dcf967c39ee/fcf1733bf773a3ad89e9879ee8093a2a776fc6ab; nativer RED3888a445530fae4dc3d6f00ab6a8a396d8ea2f96 mit2/4 Fehlern. Fixb38c14e76dd01d68fe82bfab40c6da2c8ee22cf5:8028Core,CI43441053792 success. Integriert5977f4c494c07a7a94d24c9e67b29419e0f2673e:8112Core+40Preflights,CI43441375613 success, Unity6000.6.8f1 Play126/126 und Edit52/52 inklusive Pakettests,0Skips. XML Play05b42d3693b5bad4d0ee8b91d7b12444aff48cb051546d6457d4fcdddbb72766, Editbec32b2975fa6868f651d452be981978240aa6ba89197cc7e799ea65d88e969f; private Assets unverändert, Prefs/Settings wiederhergestellt. Evidence docs/evidence/npc-forge-20261113/review-2-*; keine neue Spiel-APK-/Geräteevidenz.

- 2026-11-13 [memory-forge-102-20261113]: Verkaufspaket1.0.2 enthält robuste Ablehnung beschädigter NMF1/2-Archive und vier zusätzliche Editorfälle. Erkenntnis: gültiger Beispiel-Spielstand bleibt zu1.0.1 bytegleich; kein Controller-/Gedächtnisformatwechsel. Quelled703fabadfcb6d138827922eeb46cc4fd7df2e33: Unity6000.6.8f1 URP12/12Edit+2/2Play, Built-in-Upgrade1.0.1 ebenfalls12+2,0Skips;99Export-/Importdateien bytegleich. Tatsächlicher Linux-Player und unabhängiger Readback:Tick64,Vertrauen1200,Dankbarkeit2000,2Rationen,1Erinnerung,exakter Save. AndroidARM64/IL2CPP23965902Bytes/SHA163f3ab90d08cae412996af186e7533f4f6ea1707c5d6dfc74d236734b15a431,Signatur/CRC/16KiB geprüft; kein Gerätetest. Paket54000Bytes/SHA9d84a1e47016d0ee7caf9d7cf1ef06a45957db71c8215f3fde70d33b32f7d352; Übergabe-ZIP3473953Bytes/SHAe24e6613aadeca89e5afd234aabf47d346729cb61f57061bd959456ae1642516 mit Anleitungen, freigegebenem Cover/Logo und zwei neuen echten Playerbildern. Evidence docs/evidence/memory-forge-package-20261113/release-1.0.2; Besitzer veröffentlicht selbst fürUSD9.50, kein Store-Upload.

- 2026-11-13 [freight-review2-20261113]: Aschenzolls Frachtziel bleibt Hauptauftrag bei offener Bärenjungen-Nachbereitung; Mara erscheint zusätzlich als Nebenaufgabe. Erkenntnis: negativer Speicherwert-Verdacht war durch NumberStyles.None bereits ausgeschlossen und ist nun mit neu berechneten AC19-Prüfsummen regressiert; kein Parserformatwechsel. Zielprioritäts-RED22bd388, Fix7b1d1ee47afb3b166b4225459ccdd63b2f6bc705; native Fixture musste auch neue Begegnungen beim Rückweg vom Beutesammeln abschließen. Beide echten Zweige einschließlich verschonter Jungen bestehen auf3888a445530fae4dc3d6f00ab6a8a396d8ea2f96; dessen zwei NPC-Fälle waren erwartetes RED. Gesamt5977f4c494c07a7a94d24c9e67b29419e0f2673e:8112Core,40Preflights,CI43441375613 success,UnityPlay126/126+Edit52/52,0Skips; XML-Hashes und unveränderte private Assets/Persistenz in docs/evidence/npc-forge-20261113/review-2-native.json. Keine neuen Gefangenen, Fraktionskriegsausgänge oder Android-Gerätebehauptungen.

- 2026-11-13 [memory-forge-103-review-20261113]: Sichtlinie färbt das tatsächliche Unlit-Material; separater Prüftreiber erhält vorhandene Saves auch vor Snapshot und bei fehlschlagendem Fehlerlog. Erkenntnis: Vertexfarben wurden vom Shader ignoriert, Fehlerbehandlung brauchte garantiertes Restore/Quit. Native RED7d1a85c235835041fee2223fd658255ceb089310:2/5 bestanden, drei erwartete Fehler. GREENdbe82124ac6d9ad42e874e1f584c4516f2c6c440:8028Core,109Sample,40Preflights,CI43452439257 success; Unity6000.6.8f1 URP12Edit+5Play (zwei reine Prüftreibertests), Built-in-Upgrade12Edit+3Play,0Skips,99Dateien bytegleich. Linux-Player und unabhängiger Save-Readback bestanden (Tick64,Trust1200,Gratitude2000,2Rationen,1Erinnerung,exakt). Neues AndroidARM64/IL2CPP-APK23965826Bytes/SHA34df034bf85116682f339616925546eb6d4ea21f3effd060b4beec84ed5fad44,Signatur/CRC/16KiB bestanden; kein Gerätetest. Paket1.0.3-SHA03a91192b7ddbbad80b93949d2c0dd5a9516c0377389badfa83c0166b8e8a401; Evidence docs/evidence/memory-forge-package-20261113/release-1.0.3. Übergabe-ZIP SHA18534358503a0129c6ca1cfbc0f47b37e995573915e62fe7420619dea5207628, Besitzer veröffentlicht selbst, kein Upload. Nachfolgend nur Dokumentation/Evidence.

- 2026-11-13 [unity-director-tooling-20261113]: Offizielle CLI1.0.0,44Unity-/UVCS-Skills und29weitere Game-Development-/Besitzer-Skills installiert; Director wählt geprüfte Quellen samt Ressourcenhashes, Unity-Pin6000.6.8f1 und Core-Authority bleiben erhalten. Logcat1.4.7 perUPM integriert, echtes Fenster im Intake geöffnet. Erkenntnis: Netcode-develop3.3 verlangt6000.7; kompatibles2.14 bleibt isoliert, UPM löst Transport6.6 auf. Probe-ImportREDb092b21fa9872d9e399f8acf6a5490a47d1b8579 wegen doppelter Testreferenzen; GREEN2cbf795fd880c3a86b3150de0223b7ce2526d0cc startet/beendet lokalen Host zweimal,1/1PlayMode, XML3ccf504846a0e015e365972e37e42935d44a515a8da53ee2ba13671af41ffecf. Spiel-Logcat-Readbackf7cd3dcb4160a630374e5dedaba9daa846b3125d;52/52EditMode aufb092b21, XML19350310ab150666e092aa49dd0e1f4663e6223d7e9c98c738b33548f04cc67a; private Assets unverändert,Prefs/Settings wiederhergestellt. Director-Code26bdb7105fde2baad4be94db7f95b12dbb6c6a55:11Routingtests,CI43517079172/Job132201645524 success,8112Core+40Preflights. Community-Pin25eec57919aec2cfd87d4ef9ae5661832302585e,29/29Skills und88Dateien zurückgelesen. Evidence docs/evidence/unity-tooling-20261113/acceptance.json. Prolog-Demo bis Aschenzoll bestätigt; Hunter-AnimationsRED9af7842b05bde3157a9461587babbd90a2fe4408 bleibt separater nächster Spielblock. Acht Artikel-Basistools nicht im219er-Lizenzbestand nachgewiesen, kein Kauf. Kein neuer Spiel-APK-/Geräte-/Zeitgewinnnachweis;10–20% kürzere Entwicklung war nur eine Planungsannahme.

- 2026-11-13 [spec-director-pilot-20261113]: Spec-Driven Develop14f8c0f2be4421d11b8eb7474cde3ee00fb52b14 und SpecKit2ee2b1e8005905db05f5717300a469b3068b908f (CLI1.4.1.dev0) revisionsgebunden mit bestehendem Director verbunden;15Skills/29Dateien am Host,15aktive Skills im frischen Codex bestätigt. Erkenntnis: Codex-User-Scope statt beliebigem Elternordner; optionale Upstreamtests bleiben den Core-/Reproduktionsregeln untergeordnet, Events/Hooks aus. Routing-RED135f8baa52094eeb5694c3dcbc9ebcbf84e7cce9(4Fehler), GREEN76e83a7c9c04a429b11806d41f902ccdd69373c9:20Director lokal/Host,40Preflights,8112Core in CI43522512396/Job132220048770 success. Hunter-XML2770609741dc8adbeb54de4ad80ab002166dbde74b5859800a377671905d68ad erneut gelesen; Fehlerakte erfasst gemeinsamen Spieler-/Begleiterclip und separate Straßenjägerlücke, Animation bleibt unrepariert. Zwei unabhängige Reviews ohne Befund; docs/evidence/spec-director-20261113/acceptance.json. Kein Gameplay-/Save-/Unity-Pinwechsel, kein neuer Unity-/APK-/Geräte- oder Zeitgewinnnachweis.

- 2026-11-13 [native-fixtures-20261113]: Native Partikel-Pausenprüfung von Sichtbarkeits-Culling getrennt und tatsächliche Materialfarben kanalweise mit1e-6 geprüft; keine Produktionsänderung. Erkenntnis: URP-Auslesen weicht um höchstens5.96e-8 ab; Partikelfehler des Gesamt-RED127/129 bleibt kausal unbelegt, ursprünglicher Einzeltest bestand. Diagnosecbbe523ebe97027959051425d0000bedfb8ce0f1, GREEN6b989e7a5cd85465933688d6f80c7a9d5d4b4846:2/2nativeUnity6000.6.8f1,0Skips,XML99b3d6dce0662c55333811e8122dda06430726f48ab93bdad9b80fba56229524; private Assets unverändert,Prefs/Settings wiederhergestellt. Ausführung auf kombiniertem Bogenstand; identische Fixture-/Effekt-/Sample-/Settings-Dateien zum separaten Test-PR in docs/evidence/native-fixtures-20261113/acceptance.json gebunden. Review ohne Befund; Core8112+40Preflights+20Director in CI43530269464/Job132245928906 auf kombiniertem Stand. Kein neuer Paket-/APK-/Gerätenachweis.

- 2026-11-14 [bow-repair-20261113]: Gemeinsamen Spieler-/Begleiter-Bogenschuss vom einframigen tpose auf den exakten BowShot-Take umgestellt; native Sichtprüfung deckte zusätzlich seitliche Jägerhaltung auf, durch reine Waffen-Handflächenbindung korrigiert. Erkenntnis: Bewegungsassertions allein genügen nicht; Core-Takt, Saves, Original-FBX/GUIDs bleiben erhalten. RED4d068e4551e84c98266d8a368682cd17ad1638ca:0/2 bei0Grad; Autorenerzeugung änderte nur WeaponBowShot. GREEN6b989e7a5cd85465933688d6f80c7a9d5d4b4846:Unity6000.6.8f1 Play129/129+Edit55/55,0Skips;8112Core+40Preflights+20Director,CI43530269464/Job132245928906. XML Play8585ddf9cabd35c12b99ae8a9fb9979f4afbe3525460d4b238af98e382c3678d,Edit3f9366f7506b9a2b3fbc1ac4fb232238d9f1e39e8b187cb0c941ed2b5b21ff07; neun native Aufnahmen gesichtet, echte Wiederholungstreffer sechs Ticks auseinander, Ausrüstung/Nahkampfrückwechsel geprüft. Gesamt-RED127/129 zeigte zusätzlich native Farbrundung und instabilen Partikeltest; nur Fixtures korrigiert, ursprüngliche Partikelursache unbelegt. Private Dateien in Tests unverändert, Prefs/Settings wiederhergestellt; unabhängiger Readback und Reviews in docs/evidence/bow-repair-20261113/acceptance.json. Straßenjäger-Animator/Inari-Modell und APK/Tablet bleiben separat; nachfolgend nur Dokumentation.

- 2026-11-14 [forges-authoring-20261114]: Geprüftes World-Forge-/Fadenwerk-Bundle privat übertragen und isoliert als Autorenwerkzeuge eingebaut; JSON-Zeilentrenner, Helper-Kollision, veränderbare Kartenarrays und aktive Szenen-/Undo-Eingriffe korrigiert. Erkenntnis: Nur eine leere gespeicherte additive Vorlage ohne globale Undo-Aufzeichnung erhält fremde Szenen samt ungespeicherten Änderungen; keine zweite Quest-/Reward-Authority starten. Source f67e20736b3561b549fa66d5faefd20460176d8e: Unity6000.6.8f1 Edit71/71 + Play129/129,0Skips; Core8112 + Preflight40 + Director20 an unveränderte Inputs gebunden, JSON4 und Map2 bestanden. XML Edit839e46b3a573ab094838fb810cb73e8b2f490bf19d4e476d967b423c603a7526, Playbcf35ab19d55f660d5aec986baad12e9248745f9278cd3c9997d4b42b4d386c1; Readback7852c3341cf1afe236be36802da412ebf42910df5c81d052f430e5d1ee4fba2b, docs/evidence/forges-20261114/acceptance.json. Core/Fable6 unverändert, Original-Privatdateien unverändert; nur vier gültige Script-Metadaten im isolierten Overlay ergänzt, GUIDs erhalten. Prefs/Settings restauriert; zwei statische Reviews bestanden. Gameplay-Adapter, atomare Belohnung/Save, wechselnde Waldgebiete und APK/Tablet bleiben offen; kein Merge. Owner autorisiert anschließend Fable-UI-Übernahme und sieben weitere Gestaltungspakete.

- 2026-11-14 [fadenwerk-connect-checkpoint-20261114]: Geschuetzten Browserpfad /fadenwerk, Revisionskonfliktschutz und erste validierte Ilyan-/Muehlentext-Anbindung an den vorhandenen Core eingebaut; freie Quests/Kits bleiben Autorenentwuerfe. Erkenntnis: Speichern ist nicht Publizieren, unerlaubte Struktur-/Rewardaenderungen werden abgelehnt; HTTP503 muss offline anzeigen. Evidence: Native Sourcebecf6e84ba3dbf311b6518a794a1d53de7dc64fd, Unity6000.6.8f1 Edit79/79/0Skips XML63622d457529cf7c139561dbaf6e2a8d46339cdb4036ed063c3712c353816334; CI6699652371a6755c58c69dc8578dd724e1206f8e Run43648334572/Job132611022299 success mit8165Core+40Preflight+20Director+4Gateway+4JSON+2Map, echter HTTPS-Browser-Roundtrip und Tablet-Layouts bestanden. Native130Play wegen erneuter Hoster-CPU-Drosselung unterbrochen, NICHT abgenommen; Owner-Disk-Prefs restauriert, Editor-RAM eingefroren. docs/evidence/fadenwerk-connect-20261114/checkpoint.json; PR43 bleibt Draft. Beide Unity-Prozessbaeume pausiert und gemeinsam auf halben Kern begrenzt, CPU-Guard aktiv; Browser waehrend Pause nicht bedienbar. Owner verlangt ausdruecklich: Status melden und vor jedem weiteren Entwicklungs-/Resume-Schritt auf seine Antwort warten. Keine neue Storyimplementierung oder Merge; Reise-/Spion-/Marschplanvorgaben separat im Branch feat/immergruen-journey-20261114 gesichert.

- 2026-11-15 [fadenwerk-native-resume-20261115]: Besitzer setzt Entwicklung fort; erste Fadenwerk-Text-/Save-Anbindung und benachbarte Hunger-/Ilyan-Regeln nativ bestätigt. Erkenntnis: kurzer gezielter Lauf unter CPU-Deckel funktioniert, alter130erLauf bleibt abgebrochen. Source30e63df00f4251dba76509f239a479ca1e826cc9, Unity6000.6.8f1:3/3Play,0Skips; XML-SHA256 Fadenwerk7f41a64f9576a88dc6dc5e44ec335c91571662439c9fd57914d78824ac702db1, Hunger a8e416f9711d37b27338adb78a246d39923535d7044931df2d007b4d8f136b81, Ilyan b0e71bc23fb5f1ac59a328acb52ce04960a6ebe3570400592aec7857d242409a. Assets/Packages bytegleich zum79/79Edit-Standbecf6e84ba3dbf311b6518a794a1d53de7dc64fd; Core-CI43648334572/Job132611022299 success auf6699652371a6755c58c69dc8578dd724e1206f8e. Editor regulär mit0ungespeicherten Szenen geschlossen, Background-Override entfernt, Owner-Prefs und ausgewählte Settings/Bogeninputs restauriert, getrackter Diff leer; docs/evidence/fadenwerk-connect-20261114/resumed-native-20261115.json. Unity-Gesamtdeckel jetzt1Kern, Renderer1Thread; Operations-Code52ab9b5e72c3c579c3c9554121cfb1a6647a7d6a, CI43656971516 success. Nächster Block World-Forge-Spieleinsatz, später geprüfte Sicherung und eigenständige Pakete USD6/35; keine erneute Besitzerpause, kein Merge-/WorldForge-/Android-/Store-Nachweis.

- 2026-11-15 [fadenwerk-review-merge-20261115]: Erste Browser-/Ilyan-Anbindung zum Merge geprüft; GET-/Write-Trennung, Revisionsschutz, strikte Publikation und kanonische Save-/Kostenpfade ohne neuen Befund. Erkenntnis: Fadenwerk bleibt begrenztes Autorenwerkzeug; freie Quests/Rewards und World-Forge-Spieleinsatz sind Folgearbeit. Evidence: Review-Source5beda3809b0a72ab7d2be0344cae3c3b88ce8602, CI43659376409/Job132645036445 success; drei native Play-XMLs und79/79Edit samt Assets-/Packages-Tree unabhängig erneut gehasht/gelesen, docs/evidence/fadenwerk-connect-20261114/final-review.json. Voller130erLauf bleibt abgebrochen; Editor geschlossen,1Kern-Deckel bleibt, kein Android-/Store-Nachweis.

- 2026-11-15 [worldforge-pilot-integration-20261115]: World-Forge-Waldverbindung (128×128m, 16641 Höhenknoten, 5 Pfade/9 POIs, A/B/A exakt reproduziert) mit gebundenen Karten, erneuerbarer Route und 4-Ebenen-Seitenhöhle (Kampf/Beute/AC20) integriert; Besitzerkanon zu Immergrün bei Torschluss, Meisteralchemist sowie Kräuter-/Alchemiezweigen festgehalten (factsRevision6, 19 REQ/33 AC); MOB-001 über den Lifecycle-Befehl wieder aufgenommen. Review-Fixes: beschädigter AC20-Primärstand fällt nur auf ein gültiges AC20-Backup zurück; Journey-Autorenwerkzeug sichert und restauriert seinen Ordner bei Fehlschlag, lehnt offene Welten desselben Profils und ungespeicherte Änderungen vor jedem Eingriff ab, sichert auch leere Ordner und behält die erzeugte Welt zur Wiederherstellung, wenn das Szenenspeichern scheitert; World Forge verweigert Nachbearbeitung von Terrain außerhalb des Ausgabeordners. Erkenntnis: unter 1 Kern war das 180-s-Testlimit zu knapp; Editor-Beenden nach PlayMode schreibt eine URP-Änderung in ein Vendor-Material, private Inhalte deshalb per Hash gegen das Checkpoint-Manifest prüfen. Evidence: Pilot GREEN 2f296b26767ad0746a2ca26468ef299f91e43b57 (19650 Core-Assertions, CI43665081454); Checkpoint 9741e1d1fa44a76511109c18267061ce805eec0a nativ EditMode 85/85, PlayMode 132/132 ohne Skips inkl. Missing-Map-Fall; Backup 3411281920 Byte SHA8a35a06e…98b exakt restauriert; Review-Fixes nativ EditMode 93/93, echtes A-B-A-Authoring reproduziert die veröffentlichten Karten bytegleich; docs/evidence/worldforge-pilot-20261115 und docs/evidence/pilot-integration-20261115.

- 2026-11-15 [first-village-fixes-20261115]: Erstes Dorf repariert: Boden auf gemeinsamer Höhe, Pflaster nach mittlerer Steinoberfläche sichtbar, Figuren auf sichtbaren Füßen; Dorfbewohner beruhigen sich nach Übergriffen über gespeicherte Ereignisse (Tat bleibt erinnert), Maras Lager als einmalige Nebenaufgabe, gesperrter Abgabe-Button, Diebstahl mit Bestätigung. Erkenntnis: ein einziger Fehltipper sperrte Ilyan dauerhaft und damit die Hauptquest; alte Sozialzähler dürfen nicht sinken, weil der Save-Validator sie an die Tatanzahl bindet. Evidence: Unity 6000.6.8f1 EditMode 85/85, PlayMode 135/135 ohne Skips, Core 19676 Assertions; docs/evidence/first-village-fixes-20261115/acceptance.json; Besitzerentscheidungen docs/specs/first-village-fixes-20261115/owner-decisions.md.

- 2026-11-15 [combat-feel-20261115]: Jede ausgeführte Fertigkeit zeigt eine Heldenaktion (Melee, erzeugte Guard-/Cast-Pose aus der Kampf-Idle), Held dreht sich zum Ziel, optischer Rückstoß mit Trefferstocken am Gegner und Kamera-Ruck, besiegte Gegner kippen um, Level-up mit Licht/Partikeln/Banner. Erkenntnis: Schutz und Ruinensturm hatten nie eine Animation; ein Trefferstocken am Helden verzögert den Schwung, weil der Core Treffer beim Auslösen auflöst. Evidence: Unity 6000.6.8f1 EditMode 85/85, PlayMode 137/137 ohne Skips, Core 19682; docs/evidence/combat-feel-20261115/acceptance.json; Entwurf/Entscheidungen docs/specs/combat-feel-sky-20261115/.

- 2026-11-15 [village-arrival-20261115]: Feste, nicht überspringbare Ankunftsszene im Dorf erklärt den Rationen-Fehlbestand vor jeder Entscheidung; Simulation pausiert, Entscheidungs-HUD verborgen, Core vermerkt die Szene einmalig im Story-Archiv ohne NPC-Erinnerungen zu ändern; Ilyan als verarmter Pfadleser. Besitzerregel: Maras fehlende Rationen werden genau einmal entschieden (Lager ganz auffüllen, entwenden oder Ilyan befragen); danach verschwinden Rationen-Menü, Touch-Felder und G/T dauerhaft, der Core lehnt spätere Versuche ohne Wirkung ab, die Geschichte geht auf jedem Weg weiter. Review-Fixes: Core lehnt Ilyan-Befragung (auch über die Fadenwerk-Bindung), Spende und Diebstahl bis zur gesehenen Szene ab; während der Szene zeichnet die IMGUI-Ebene nichts, und vorher oder währenddessen eingereihte Eingaben verfallen. Erkenntnis: Aktwechsel baut das HUD neu und zerstörte Szenen-Panels; pausierte Ticks lassen Figuren auf der Stelle laufen. Evidence: Unity 6000.6.8f1 EditMode 90/90, PlayMode 146/146 ohne Skips, Core 19731, RED-Gegenproben für Core-Sperren, Rationen-Panel und Szenen-Eingabe; docs/evidence/village-arrival-20261115/acceptance.json; docs/specs/village-arrival-20261115/owner-decisions.md.

- 2026-11-16 [visual-pass-selected-materials-20261116]: Sieben bestehende Weltoberflächen mit 14 Originaltexturen aus Terrain Sample, Lighting Optimisation und Viking Village im isolierten Sky-Workspace aktualisiert; GUIDs erhalten, native URP-Prüfung und verzögertes Materialbild bestätigt. Code c72b2859ec91a081b18c550b633fead0f3fc9e04; Unity6000.6.8f1 native-selected-materials-02 Exit0, 40/40 Preflights nach Übernahme, 19739 Core-Assertions am separat gehashten Arbeitsstand; docs/visual-pass-1/materials-20261116.md. Gate: Materialimport/-zuordnung geprüft, Dorf-/Sky-PlayMode und Android/TabA9 offen; kein Merge.

- 2026-11-16 [visual-pass-sky-native-20261116]: Gespeicherter 24-Minuten-Himmel mit Wolken/Sonne/Mond/Sternen, lesbarer Dämmerungs-/Mondbeleuchtung und gedimmtem Fernland nativ geprüft; Neuaufbau desselben Gebiets bindet das neue Licht, Innenräume und Ambient-Probe werden korrekt behandelt. Erkenntnis: Mondlicht zeigte vorher unter den Boden; identische Area/Tick-Caches hielten alte Lichtreferenzen. Code 24c4fdd13f896afd18c54bc342aa3ab8ae483937; vier echte RED-Gegenproben, Unity6000.6.8f1 PlayMode6/6 XMLd99b9020…1a1d, EditMode1/1 XML5b476ff6…7b99, 40Preflights,19739CoreAssertions bei bytegleichen Corequellen; vier native Phasenbilder gesichtet. Evidence docs/evidence/quality-sky-20261116/acceptance.json; letzte native Läufe ohne private Inhaltsänderung, Prefs/Settings restauriert. Gate: Grafikgrundlage geprüft, Dorf-Hero-Pass/Android/TabA9 offen, kein Merge.


## 2026-11-16 — [visual-pass-logbook-20261116]
Owner requested a persistent Design Report evidence logbook after every work round. Created `Ashen_Crypt_Evidenz_Logbuch.docx`, inspected all eight rendered pages, saved it, and pinned its private identity on the VPS. Draft PR #49 publishes the exact b28c8585 delivery tree as API commit d7cc0645 (tree 3a6aaed2); native code remains 24c4fdd1. GitHub Core run 43809797562 succeeded; licensed Unity run 43809797557 was skipped, not passed. See `docs/evidence/quality-sky-20261116/logbook-handoff.md`. This follow-up changes documentation only; no new native, Android, device, merge or release claim.

- 2026-11-16 [village-hero-native-20261116]: Acht passive Viking-Gruppen im isolierten Dorf-Hero-Prefab gebunden; Tor-Kantensicht von 0,223m auf 4,893m korrigiert und echter Camera-LateUpdate-/Pixelvergleich mit RED/GREEN abgesichert. Code-SHA 0e7db89fc8f2f14bbdb311193dbfb1a4a6014b8c, Tree b614948de863d7c671aa2693f0594cdd62e7eb37; Unity6000.6.8f1 Edit1/1+Play1/1 ohne Skips, Core19857, Preflight40, privater Prefab-SHA b96348497beec31ea8cea3c95e10fdca5de7279e376367456526e5b7606d2f77. Evidence docs/evidence/village-hero-20261116/checkpoint.json; kein Android/TabA9, Wald/Muehle/Hoehlen offen, kein Push/Merge.

- 2026-11-16 [village-approach-feather-20261116]: Dorfweg-/Hofpflasterkanten als ein batched URP-Vertex-Alpha-Erd-Mesh aus geprüfter privater Bodentextur passiv ergänzt; Red zeigt fehlende Übergangsschicht, danach Unity6000.6.8f1 Build Exit0, EditMode1/1 + PlayMode1/1 + alte Hero-EditRegression1/1, 0 Skips, Core19857, Preflight40/40, echter GameView-Bildvergleich. Code 9a0a259179e048bcb651f9a5fbd2cd3ccb9f85f3, Checkpoint docs/evidence/village-approach-20261116/checkpoint.json SHA256 1938abbf00275cfe28e88acbbf1a372c7bda226612f17c2df301077a5161b40f; Erkenntnis: ein transparenter passiver Straßenrand verbessert die harte Materialgrenze ohne Core-/Save-Effekt. Gate: lokale native Tests, kein Android/TabA9/CI/Merge; Lichtinseln folgen separat.\n

- 2026-11-17 [fable-vfx-recovery-20261117]: Fables privaten Commit dc4347671a91fb62ff33b9ca0d89431d584b94ea als 24 bytegleich geprüfte VFX-/Shader-/Testdateien in Draft PR #56 publiziert; fremde Workspace-Edits und Cloud-Settings nicht übernommen. Erkenntnis: Fackeln fehlten in optionalem Dorf-Fallback und nach InstallNewRun-Kapitelwechsel; beide Eintrittspfade korrigiert. Evidence: Native Unity 6000.6.8f1 RED 0/1 XML a58b9a8d00c2a86a7261805220c660d463e7d37f9b8e5884b65b14a25fc0845f, zweiter RED 0/1 XML 56473bbecea4af52920ef2ef7bb9ea1e5a5a2a2c5928a65902061ab6044d69fc; GREEN Code e68a00589c4d03b8dd0c5de89a2fb9372882ba1d PlayMode 1/1 XML aee8d51a87b817b813a2ec6101e050ef7763b0b7c2a834cfe6b938887a7c6541, frühere EditMode 2/2 XML 3babd78d00fc075b56e3521d74996cbfe700917044289ab2e5037ab3e2e6fedd. Core unberührt; vollständige 156er Suite, Android/TabA9 und Merge offen.

- 2026-11-17 [loot-c-coins-20261117]: Vorhandene BigInteger-Münzen ohne Save-/Core-Authority-Wechsel in 100 Kupfer=1 Silber und 100 Silber=1 Gold für Inventar und NPC-HUD projiziert. Erkenntnis: Anzeige lässt AC-Checkpoint unverändert; echte Loot-C-Vorratsbeutel und private Coin-/Bag-Prefabs benötigen weitere Persistenz-/PlayMode-/Android-Gates. Evidence: Core TDD-RED `22acf027897c4f9aa76100b1348be531f3531702` Compilerfehler, GREEN `3d864070dd54c8dccfba7cd4a345d302300780cb` 19.866/19.866 Assertions, Unity6000.6.8f1 PlayMode9/9 0Skips XML-SHA256 `91a794c3462586ec2ccba4a2f752908cbf8ef55bb52d3a90f6d8f6eb8925a660`; GitHub Draft PR #55, kein Merge/Android-Beleg.

- 2026-11-17 [village-npc-ground-20261117]: Mara und Ilyan stehen wieder auf dem Boden statt hüfttief darin. Erkenntnis: Ihr privater Controller lädt, seine Clips fehlen aber im Prüfprojekt; ein humanoider Animator ohne Clip setzt die Hüfte auf den Ursprung (gemessen −0,91/−0,92 m), und der Ersatz-Controller griff nur bei null. Fix: Controller ohne abspielbaren Clip gilt als fehlend, zentral für alle geerdeten Bindungen; generische Rigs behalten ihren eigenen Controller; Straßenzeuge wird in Projektionshöhe erzeugt (sonst 1,0 m schwebend, RED belegt). Evidence an Commit 29120c4 gebunden: Unity6000.6.8f1 EditMode 4/4, Straßenzeuge PlayMode 1/1, PassiveArtVisuals PlayMode 9/9, Bodentest für NPCs grün (+0,005/+0,002 m), Core 19866, Preflight 40; docs/evidence/village-npc-ground-20261117/acceptance.md. Offen: Held bis ~8 cm im erhöhten Pflaster, Übungsschwert als Brett im Prüfprojekt, Android/Tab A9.

- 2026-11-17 [weapon-mastery-20261117]: Waffenkünste im RuneScape-Stil für alle fünf droppbaren Angriffswaffen (Schwert, Dolch, Axt, Stab, Bogen), Stufe 1–99 nach klassischer EP-Tabelle; wirksame Treffer trainieren die angelegte Waffenart (1 EP je 10 LP wie die Disziplinen), alle 5 Stufen +1 freier Wertepunkt und +2,5 % Schaden mit dieser Waffenart; Menüreiter FÄHIGKEITEN mit Stufen, Punkten, Wertewirkung, Schadensanteilen, Krit 19 %/×1,5 und exakter Treffervorschau. Erkenntnis: Waffenpunkte werden getrennt gespeichert (AC21), damit alte Spielstände ihre Rangprüfung behalten; Schilde greifen nie an, ihre Regel ist eine offene Owner-Entscheidung. Evidence an Commit 60a664b: Core 19899 (inkl. 9 feindlicher Save-Fälle), Preflight 40, Unity6000.6.8f1 Menütests 2/2, EditMode 107 (83/0/24 übersprungen), PlayMode 165 (151/14, alle 14 auch auf unverändertem main); docs/evidence/weapon-mastery-20261117/acceptance.md. Offen: Schildregel, Android/Tab A9.

- 2026-11-18 [weapon-families-20261117]: Jede Waffenart hat eigenen Charakter (WeaponProfiles Rev. 1: Dolch schnell, kritisch und kurz; Zweihandaxt schwer, langsam, höchster Schaden; Schwert die Mitte; Bogen zweihändig und weit, trifft erst ab Stufe 32 sicher, 60 % + 1,25 % je Stufe); Schildkunst in der Nebenhand (+0,25 % Vollblock je Stufe, nur Einhandwaffen, 12 Punkte langsamer). Review-Befunde zu #59 behoben (AC21-Ränge vor der Gesundheitsprüfung, die sonst auch Gebietswechsel blockierte; Rang-Überlauf; Reise-Backup; Speichern bei Waffen- und Schild-Stufenaufstieg; Rüstungstext); CodeRabbit-Grenzwerttests übernommen. Auf Owner-Wunsch alle auf main roten Unity-Tests repariert. Erkenntnis: 11 davon waren fehlende private Assets im Prüfprojekt (aus C ergänzt); echte Fehler waren der Held im Dorfpflaster (bis 0,111 m über dem flachen Core), das verlorene 128-m-Pilotprofil (Reimport vor dem Speichern), Dorns privates Modell ohne vier Körper-Meshes (unvollständige Figuren werden jetzt verworfen) und Zeit-Tests, die bei 2–5 FPS Software-Rendering Effekte verpassten (feste Frame-Zeit, Spieluhr für Lesezeit und Diebstahl-Bestätigung). Zweite Review-Runde: Steinplatte ist kein Gegnerangriff, Schleichen behält das Waffen-/Schildtempo, ein beschädigter AC21-Kopf öffnet kein älteres Backup. Evidence an a0162e5: Core 20911, Preflight 40, EditMode 109/109, PlayMode 169/169; docs/evidence/weapon-families-20261117/acceptance.md. Offen: Charakter des Stabs (Owner), Dorns Modell neu authoren, Android/Tab A9.
- 2026-11-18 [save-sections-20261118]: Spielstand als AC22-Abschnittsbehälter (Kopf, Version, ein Abschnitt je System, Prüfsumme über alles) über der bestehenden AC1–AC21-Kette; ein Stand ohne Abschnitt bleibt bytegleich zur alten Kette; AC22 wird erst geschrieben, wenn ein System per SetSection einen Abschnitt beiträgt (ein geladener AC5/AC8-Stand bleibt ohne Abschnitt im alten Format), jeder alte Stand AC1/AC2/AC5/AC8 wird beim ersten Abschnitt umgeschrieben und unverändert zurückgelesen. Erkenntnis: Die drei letzten Speicherfehler kamen aus der Hüllen-Kette; mit einem Behälter fügt jedes neue System einen eigenen Abschnitt hinzu, ohne die anderen anzufassen (Test). Erste Review-Runde behoben (gitar-bot/CodeRabbit): ein beschädigter AC22-Primärstand sperrt jetzt den Backup-Rückfall (MayHoldJourneyProgress blickt in den AC22-Basisfeld), SetSection weist einzelne Surrogate und Überlänge vor dem Ersetzen ab, der Writer verweigert einen zu großen Behälter, und die Negativtests prüfen je Fall nur die benannte Regel (äußere Prüfsumme neu berechnet). Evidence: neuer Core-Test SaveSectionTests (53 Assertions) mit Rundlauf je Altformat, Schutz fremder/unbekannter Abschnitte, Ablehnung von Kürzung, falscher Version/Zahl, veränderter Prüfsumme, nicht-kanonischem Base64, Surrogat- und Größenregel; echter Tests/CoreVerification-Lauf 20966 Assertions grün, Preflight 40, Director 20, FadenwerkGateway 4, FadenwerkJson 4, WorldForge 2. Grenzen: kein Android-PlayerPrefs-/Gerätebeleg; Spielstand-Sektionen der Fachsysteme (Gebiete usw.) folgen in #65.
- 2026-11-18 [region-network-20261118]: Gebietsnetz im Core (#65): Gebiete sind Knoten mit stabilen Story-IDs (`region.aschengrenze.v1` … `region.reise-jenseits-aschenzoll.v1`), Übergängen und eigenem Zustand (freigeschaltet, besucht, geräumt, Ereignisse, Wiederkehr der Gegner); der Story-Fortschritt (Akt 0–10) schaltet Gebiete frei, das Dorf ist der Knotenpunkt, die Reise nur bei tatsächlich laufender Weiterreise. Der Zustand liegt als eigener AC22-Abschnitt `regions`; ohne Gebietszustand bleibt der Stand bytegleich zur alten Kette (alte Stände leiten aktuelles Gebiet und Freischaltungen aus dem Akt ab). Erkenntnis: Ein gemeinsames Modell ersetzt die Sonderlogik pro Szene, ohne die Story-Wahrheit zu duplizieren. Evidence: neuer Core-Test RegionNetworkTests (57 Assertions) — Akt→Gebiet, Freischaltung, Hin-/Rückübergang, verweigerte gesperrte/nicht benachbarte Übergänge, besucht/geräumt/Wiederkehr, Reproduzierbarkeit und Save-Rundlauf; echter Tests/CoreVerification-Lauf 21023 Assertions grün, Preflight 40, Director 20, FadenwerkGateway 4, FadenwerkJson 4, WorldForge 2. Grenzen: WorldForge-Karten/Einbrennen (#66), Dungeon Builder (#67) und die Szenenprojektion folgen; kein Android-/Gerätebeleg.
- 2026-11-18 [dungeon-builder-v2-20261118]: Dungeon Builder v2 (#67) als Core-Blueprint (Revision 2): Raumnetz mit 8–12 Räumen, Schleifen und garantiert lösbarem Weg Eingang → Schlüssel → Tor → Endraum; das Tor ist die einzige Verbindung des Endraums, der Schlüssel liegt ohne Torquerung erreichbar. Themen je Tiefe (Krypta/Mine/Katakombe), Tiefen-Modifikatoren als Risiko gegen Belohnung und je ein Schrein-, Fallen- und Schatzraum (nie Eingang, Schlüssel, Tor oder Ende). Erkenntnis: Ein Netz mit Brücke als Tor macht die Lösbarkeit strukturell garantierbar statt nur wahrscheinlich; Revision 1 bleibt für alte Spielstände unverändert lesbar. Evidence: neuer Core-Test DungeonBuilderTests (15 Assertions) — 10.000 Startwerte lösbar ohne unerreichbaren Raum, Tor umgeht den Endraum nicht, Schlüssel vor dem Tor, Seed-Determinismus, Themen, Risiko/Belohnung und Sonderräume; echter Tests/CoreVerification-Lauf 21038 Assertions grün, Preflight 40, Director 20, FadenwerkGateway 4, FadenwerkJson 4, WorldForge 2. Grenzen: Einbrennen in die Krypta-Szenenprojektion und Spielstand-Anbindung der neuen Räume folgen; kein Android-/Gerätebeleg.
- 2026-11-18 [quest-content-20261118]: Fadenwerk-Prüfer und Inhaltstabellen (#68) auf der Core-Seite: versionierte Quest-Inhaltstabelle mit Prüfsumme, die der Core liest; der Offline-Prüfer lehnt nicht abschließbare (keine Ziele), unerreichbare (fehlende Voraussetzung, Zyklus), doppelte und überhöhte Belohnungen ab. Die Pilot-Quest `ashen.hunger` ist als Tabelleneintrag abgebildet, ihr Tabellenstatus entspricht dem bestehenden Codepfad (`AuthoredHungerBinding.Status`). Erkenntnis: Neue Begegnungen brauchen keinen Sondercode pro Szene; Fadenwerk bleibt Autorenwerkzeug, der Core bleibt die Spielwahrheit. Evidence: neuer Core-Test QuestContentTests (24 Assertions) — gültige Tabelle, unerreichbare Voraussetzung, Zyklus, fehlende Ziele, Belohnungsgrenzen, Duplikat, stabile/veränderliche Prüfsumme, Pilot-Statusgleichheit, Save-Rundlauf als eigener AC22-Abschnitt `content` und Lesbarkeit alter Stände; Erste Review-Runde behoben (gitar-bot): veraltete Prüfsumme nach Tabellenänderung und unversiegelte Tabelle werden abgewiesen, die Signatur versieht jedes Textfeld mit Längenpräfix, enthält den Titel und nimmt die Sonderräume auf, und eine unlesbare content-Sektion wird wie bei regions verworfen. Echter Tests/CoreVerification-Lauf 21066 Assertions grün, Preflight 40, Director 20, FadenwerkGateway 4, FadenwerkJson 4, WorldForge 2. Grenzen: Der Fadenwerk-Browser-Export und das Einbrennen in die Szene folgen; kein Android-/Gerätebeleg.
- 2026-11-18 [monster-roles-20261118]: Rollenmodell und Angriffsankündigung für Gegner (#74, Basis): neue Achsen `MonsterFamily` und `MonsterRole` (Nahkampf, Fernkampf, Schildträger, Schwarm, Elite) neben dem unveränderten `Kind` 0–5; jede Rolle hat eigene Geschwindigkeit, Schaden, Rüstung, Reichweite, Cooldown und einen 8-Tick-Telegraph, dessen Trefferradius man durch Verlassen vermeidet. Alte Gegner behalten `Role None` und damit Verhalten und Welt-Hash bytegleich (Golden-Hash 778990259245021324 unverändert). Erkenntnis: Eine zweite Achse ist nötig, weil `Kind >= 2` überall als Elite/Boss gerechnet wird; neue Arten über `Kind` hätten Rüstung, Beute und XP verfälscht und alte Save-/Beutebelege gebrochen. Evidence: neuer Core-Test MonsterRoleTests (25 Assertions) — Rollenwerte, Fernkämpfer-Treffer aus Distanz, Elite-Telegraph und -Schaden, Schwarm-Tempo, Determinismus, Legacy-Erhalt; Erste Review-Runde behoben (gitar-bot): Der Telegraph zählt jetzt vor der Reichweitenprüfung herunter und der Gegner steht während der Ankündigung still, sodass das Verlassen des Radius den Treffer wirklich vermeidet (neuer Dodge-Test); Role und Family fließen in den Welt-Hash ein, aber nur wenn gesetzt, damit der Legacy-Golden-Hash bleibt. Zweite Review-Runde (CodeRabbit): Eine laufende Rollenankündigung wird jetzt vor dem Wahrnehmungsfilter verarbeitet und läuft auch bei Sichtverlust ab, damit eine veraltete Ankündigung nie später fortsetzt; der Treffer verlangt weiterhin Sicht und verlassenen Radius (neue Tests role-windup-resolves-without-sight und role-windup-without-sight-deals-no-stale-hit). Echter Tests/CoreVerification-Lauf 21090 Assertions grün, Preflight 40, Director 20, FadenwerkGateway 4, FadenwerkJson 4, WorldForge 2. Grenzen: sichtbare Ankündigung/Modelle und die Familieninhalte (Orks, Zentauren, Untote, Menschen, Tiere, Hornreiter, Aschebrut, Seuche) folgen in eigenen Schritten; kein Unity-/Gerätebeleg.
- 2026-11-18 [ork-centaur-families-20261118]: Orks und Zentauren als Core-Gegnerfamilien auf dem Rollenmodell (#74): unveränderlicher MonsterCatalog (Revision 1) mit Ork, Ork-Schamane (Fernkampf), Ork-Krieger (Elite) sowie Zentaur-Schütze (Fernkampf) und Zentaur-Stürmer (Elite); je Eintrag Familie, Rolle, Grundleben und Loot-Kind; Geschwindigkeit, Schaden, Rüstung, Reichweite und Telegraph kommen aus der Rolle, dazu ein Familien-Geschwindigkeitsmodifikator (Zentauren 125 %, Untote 90 %). Erkenntnis: Die Modellnamen aus dem privaten Asset-Register sind von diesem Workspace aus nicht einsehbar (die Datei liegt auf dem VPS); die Core-Gegner sind davon unabhängig und die Modellzuordnung bleibt dem Unity-Schritt vorbehalten. Beute nutzt weiterhin Kind 0–3, damit alte Beutebelege und der gelieferte Loot-Katalog gültig bleiben. Evidence: neuer Core-Test EnemyFamilyTests (14 Assertions) — Familieneinträge, Rollen, Telegraph, Zentaur schneller als Ork, Spawn trägt Familie/Rolle, Elite-Telegraph und -Schaden, Determinismus; echter Tests/CoreVerification-Lauf 21101 Assertions grün, Preflight 40, Director 20, FadenwerkGateway 4, FadenwerkJson 4, WorldForge 2. Grenzen: sichtbare Modelle/Darstellung und die übrigen Familien (Untote, Menschen, Tiere, Hornreiter, Aschebrut, Seuche) folgen; kein Unity-/Gerätebeleg.
- 2026-11-18 [crafting-20261118]: Sammeln und Handwerk (#75) als Core-Regeln: sieben Künste Stufe 1–99 (Kräuterkunde, Bergbau, Holzfällen, Alchemie, Erste Hilfe, Schreiner, Schmied) auf der klassischen EP-Tabelle; EP nur für wirksame Aktionen. Kräuter (Ashenflieder, Glutklee, Grauwurz, Dornbeere, Nachtblüte) und Erze (Ascheisen, Schlackenkupfer, Grausilber, Glutstein, Runenerz) plus Holz werden an echten Stellen mit reproduzierbaren Erträgen gesammelt (höhere Stufe nie weniger). Alchemie braut je Trankart genau EIN Item; die Stufe (klein/mittel/groß) ist ein levelbasierter Zufalls-Affix, keine eigene Kategorie — Dauer 3/6/9 Minuten, Heiltrank heilt sofort, Schutz-/Angriffstrank +25 % für die Dauer. Erste Hilfe: kleine/große/mächtige Bandage und ein einmal verwendbares Wiederbelebungstuch. Schreiner: Holzrahmen und Bogen; platzierbare Kisten/Fassaden/Dorfverstärkungen bleiben einem eigenen Bereich vorbehalten. Schmied: Waffe verbessern und verstärken (bestehender WeaponBonus, kein Beutebeleg) und Affixrunen aus Runenerz. Zustand liegt als eigener AC22-Abschnitt `crafting`; frische Charaktere schreiben keinen, alte Stände bleiben bytegleich. Erkenntnis: Tränke als EIN Item mit Level-Affix halten Inventar und Rezepte schlank; die Schutzdauer-Grenze musste von 35 % auf 60 % steigen, damit der Schutztrank (+25 %) wirkt. Evidence: neuer Core-Test CraftingTests (56 Assertions) — Künste/EP, Sammelerträge, Rezepte, Trankstufen-Roll, Dauern, Buffs und Ablauf, Save-Rundlauf; Erste Review-Runde behoben (gitar-bot): Der Heiltrank hebt jetzt über ArenaSimulation.DrinkPotion die echte Spielerlebenspunkte an, ein laufender Buff zählt als Fortschritt und übersteht Speichern/Laden, und ein voller Runenbestand verweigert das Crafting, statt den Affix zu verlieren. Zweite Review-Runde (CodeRabbit): Das Sammeln sättigt nun wie AddMaterial und vergibt Erfahrung nur für die tatsächlich aufgenommene Menge, sodass ein voller Bestand weder überläuft noch für eine wirkungslose Aktion Erfahrung gibt (Tests craft-gather-saturates, craft-saturated-stock-roundtrips); Heiltrank-, Runenlimit- und Buff-Persistenz-Befunde waren bereits mit der ersten Runde behoben. Echter Tests/CoreVerification-Lauf 21160 Assertions grün, Preflight 40, Director 20, FadenwerkGateway 4, FadenwerkJson 4, WorldForge 2, Golden-Hashes unverändert. Grenzen: Platzierbare Objekte (Kisten/Fassaden/Dorfverstärkungen) und Darstellung brauchen einen eigenen Bereich/Unity; kein Gerätebeleg.
- 2026-11-18 [companion-defeat-20261118]: Begleiter und Folgen bei Niederlage (#76): Ein nicht-tödlicher Treffer, der den Begleiter schwer verwundet (Gesundheit ≤ 200), zieht ihn vom Feld zurück statt ihn zu töten; er kämpft dann nicht mehr und nimmt keinen weiteren Schaden. Persönliche Rettung in der Nähe (≤ 2,4 m, Sicht) startet eine Erholung von ein bis zwei Spieltagen (14 400 Ticks/Tag), die auf den echten Ticks läuft und den Begleiter danach mit halber Gesundheit zurückbringt; MemoryForge erinnert die Rettung. Der bestätigte tödliche Null-Pfad bleibt unverändert (Treffer auf 0 = Tod). Zustand als eigener AC22-Abschnitt `companion`; frische Charaktere schreiben keinen, alte Stände bleiben bytegleich. Owner-Entscheidung: Die Feldheilerin heißt **Orsel, die Botin** (ehemalige Kundschafterin/Notheilerin einer vergessenen Vorhut, misstraut Auftraggebern); sie wird an der alten Mühle mietbar und nutzt dieselben Niederlage-Folgen. Erkenntnis: Die Folgen greifen additiv am bestehenden Schadenspfad, ohne den Tod-Vertrag zu brechen. Evidence: neuer Core-Test CompanionDefeatTests (18 Assertions) — Verwundung statt Tod, keine weiteren Treffer, Rettung nur in der Nähe, 1–2 Tage Erholung, Rückkehr, Memory, Save-Rundlauf; Erste Review-Runde behoben (gitar-bot): Die Rettung ist einmal je Wunde (MarkRescued, im Token serialisiert), sodass kein Vertrauen/Dankbarkeit endlos farmbar ist; der Status vor der Verwundung wird gemerkt und nur ein zuvor folgender Begleiter kehrt ins Folgen zurück (ein entlassener bleibt liegen); die Tagesanzeige nutzt Aufrundung. Echter Tests/CoreVerification-Lauf 21177 Assertions grün, Preflight 40, Director 20, FadenwerkGateway 4, FadenwerkJson 4, WorldForge 2, Golden-Hashes unverändert, bestehender Todestest grün. Grenzen: Orsel selbst (Miete, Ausrüstung, eigene Stufe) und die sichtbare Darstellung folgen; kein Unity-/Gerätebeleg.
- 2026-11-18 [companion-revival-20261118]: Begleiter-Wiederbelebung nach Owner-Regel: Orsel (ortsgebundene Heilerin an der alten Mühle) belebt einen toten Begleiter bis zu dreimal; er ist danach abholbereit aus dem Krankenbett der Mühle (Akt 4). Nach dem dritten Mal ist der Tod dauerhaft; nur das heilige Wiederbelebungstuch der Alten holt ihn zurück. Das heilige Tuch verlangt Erste Hilfe Stufe 85+, verbraucht sehr seltene Ressourcen (8 Runenerz, 6 Glutstein, 6 Nachtblüte, 4 Dornbeere) und gelingt nur per levelbasiertem Zufall (50 % bei 85 bis 92 % bei 99, deterministisch je Startwert); der Versuch verbraucht die Materialien auch bei Misserfolg. Erkenntnis: Der bisherige Vertrag "ein toter Begleiter bleibt tot" war unüberlegt — er hätte die Welt bei aussterbenden Begleitern geleert; die dreifache Orsel-Wiederbelebung plus heiliges Tuch löst das, ohne unendliche Auferstehung. Der Begleiter-Save wird nur gelockert: ein lebender Begleiter darf das Todesereignis tragen (MemoryForge behält es als Fakt); der Wiederbelebungszustand (Version 2 mit RevivalsUsed/PermanentlyDead) ist abwärtskompatibel. Evidence: erweiterter Core-Test CompanionDefeatTests (29 Assertions) — drei Wiederbelebungen, vierter Tod dauerhaft, heiliges Tuch mit Level-/Ressourcen-/Zufallsregel, Save-Rundlauf; echter Tests/CoreVerification-Lauf 21199 Assertions grün, Preflight 40, Director 20, FadenwerkGateway 4, FadenwerkJson 4, WorldForge 2, Golden-Hashes unverändert, bestehender Todestest grün. Grenzen: Orsels Lehren nach der Mühlenquest, das Mühlen-Krankenbett als sichtbarer Ort und Orkels Nebenquest folgen; kein Unity-/Gerätebeleg.
- 2026-11-18 [orsel-orkel-village-20261118]: Orsel (ortsgebundene Heilerin an der alten Mühle) lehrt nach Abschluss der Mühlenquest als Dank Erste Hilfe, einen Heilzauber (500 LP, 30 s Abklingzeit) und ein Mahl (3 min +10 % Angriff/Verteidigung); Freischaltung passiert am echten Mühlenbett-Ereignis (Akt 4, Stufe 4). Orkels Nebenquest: Angebot nach Orsels Vertrauen, Höhle betreten, Fund entweder auf der Flucht oder mit Honig, Rückkehr zu Orsel, dann anheuerbar. Neue Ressource Honig (Sammeln/Höhle) und Regenerationstrank (Honig + Nachtblüte). Story-NPC-Regel (Owner): Ein Story-NPC kann nicht sterben, solange seine Quest offen ist; nach Abschluss darf er sterben (StoryNpcCanDie). Bevölkerung wächst je Dorf um einen Bewohner pro abgeschlossener Hauptquest (Basis 3). Erkenntnis: "Ein toter Begleiter bleibt tot" war ohne Nachwuchs eine schlechte Regel; die Story-Schutzregel plus Bevölkerungszuwachs halten die Welt bevölkert. Der Craffting-Token ist auf Version 2 (Honig/Regenerationstrank) gehoben und liest Version 1 weiter. Evidence: neuer Core-Test VillageServicesTests (29 Assertions) und erweiterte CraftingTests — Orsel-Gate inkl. echtem Mühlenbett-Ereignis, Lehren einmalig, Heilzauber/Buffet, Orkel-Quest beide Ausgänge, Story-NPC-Sterberegel, Bevölkerungszuwachs, Honig/Regenerationstrank, Save-Rundlauf; echter Tests/CoreVerification-Lauf 21229 Assertions grün, Preflight 40, Director 20, FadenwerkGateway 4, FadenwerkJson 4, WorldForge 2, Golden-Hashes und bestehender Todestest unverändert. Grenzen: Orkels Modell/Darstellung, die Höhle als begehbares Gebiet und der spätere Drei-Dörfer-Fraktionskrieg sind Ausbau; kein Unity-/Gerätebeleg.
- 2026-11-18 [neural-director-20261118]: Unity Game Director als einzige Zentrale um 28 versionierte, zuständigkeitsgetrennte Fachabteilungen ergänzt (Tools/Director/neural_cortex.py + neural_catalog.json), an vorhandenen route_work.py nur beratend angebunden. Erkenntnis: höchstens drei deterministisch gewählte Abteilungen reduzieren unnötige Tool-Aktivierungen; unbekannte Intention, fremde Manifeste und Unity!=6000.6.8f1 scheitern geschlossen, keine zweite MCP-/Core-/Save-/Unity-Authority. Evidence: Ausgangs-main 5a697b55be9ff60205e1de2adba4faa01100fe7f; isolierte Python RED fehlendes neural_cortex, danach 10/10 lokale unittest GREEN; GitHub-Branch feat/director-neural-cortex-20261118, Source/Manifest/Test/Router/Doc jeweils GitHub-BLOB zurückgelesen. Vollständige Director-/Core-CI am PR-Head, echtes VPS-Director-Readback nach Integration, MCP-use-Anbindung, Asset-Cache-Hits, Unity-PlayMode und Android weiterhin UNVERIFIED; vor Merge prüfen. Besitzer-DOCX nicht aktualisiert (private Dokumentidentität aus dieser Sitzung nicht sicher schreibbar). Folgeschritt: Draft-PR und exact-head CI, danach separater autorisierter VPS-Adapter.
- 2026-11-18 [shared-architecture-council-20261118]: Bestehendes `docs/ARCHITECTURE.md` append-only als gemeinsame Unity-6000.6.8f1-Wissensbasis fuer alle 28 Neural-Director-Berater ergaenzt, inklusive unveraenderlichem Git-/Doc-/Katalog-Snapshot, asynchronem Read / single-writer CAS-Vorschlagsvertrag und separater Spiel-Core-/Unity-Evidence; `Tools/Director/shared_architecture.py` und `test_shared_architecture.py` hinzugefuegt, altes `docs/evidence/quality-sky-20261116/logbook-handoff.md` erhalten und ergaenzt. Erkenntnis: gleiche Snapshot-Bytes fuer alle Berater, aber keine 28 gleichzeitigen Schreibrechte; Ausfuehrungsberechtigung bleibt bei bestehendem Director/Sovott, 100-ms-Core unveraendert. Evidence: Ausgangs-PR87-Head `40a8211049472f7e3dbf665c429e1c8f4549ce80`, GitHub-Datei-/Blob-Readbacks, lokaler Python TDD-RED (fehlendes Modul und manipulierter Berater-Packet) danach GREEN 10/10; exakter neuer PR-Head CI und echter VPS-/mcp-use-/Unity-Live-Berater-Dispatch noch UNVERIFIED. Keine Unity-, Android-, Save- oder Asset-Mutation, kein Merge/Deploy. Owner-DOCX getrennt UNVERIFIED; Follow-up: exact-head Core/Director-CI, unabhängiger Repo-Readback und autorisierte periphere Live-Anbindung.
- 2026-11-18 [neural-mcp-hub-pilot-20261118]: Im bestehenden Neural-Director-Draft-PR #87 genau EINEN isolierten, read-only mcp-use-v2.12.7-Hub fuer 28 Fachabteilungen aufgebaut: `Tools/Director/neural_hub/` mit 28 `advice_*`-Tools, 28 `brief_*`-Prompts, `director_consult`, `director_snapshot`, gesicherter gemeinsamer ARCHITECTURE-/Catalog-SHA, versionsgebundenen Issue-Referenzen (SUPPLIED/UNVERIFIED), TDD-Tests, echtem MCP-Canary, festem npm-Lock und Dockerfile-spezifischem Build-Context-Filter. Erkenntnis: Fachberater koennen denselben Byte-Snapshot erhalten und drei verschiedene Vorschlagsrichtungen ohne zweites Unity-/Core-/Sovott-Autoritaet liefern; fehlende/geschlossene/alte Quellen -> ABSTAIN bzw. Fehler, nie erfundene Runtime-Evidence. Evidence: GitHub-Quelle am getesteten Docker-Build `3d6fd8882301a948d0855e1d928d96423b6a658e`; VPS isoliertes Git-Checkout, Node 10/10, Python Director 48/48, MCP initialize/list/prompts/call PASS (30 Tools, 28 Prompts), echter `docker build` und `docker run --network none --read-only --cap-drop ALL` Canaries PASS, Image `sha256:d95ebc34e8d2ce1e30b9aeebfba757f13e23db06826731fbb4f48af52f308f33` (387058824 Bytes), npm-lock SHA256 `bea2aed228c53f4e1eab9d587e06c863268ef7cf02edf132e49dddbbfc9a8e83`, npm audit 0 bekannte Advisories. Keine dauerhaft laufenden Neural-Container, kein Unity-/Android-/Save-/Core-Apply; GitHub-Actions-Job `neural-readonly-mcp` im bestehenden Core-Workflow hinzugefuegt, exact-head GitHub-CI und Review nach dieser Aenderung UNVERIFIED, PR bleibt Draft und main fortgeschritten. Grenzen: Issue-Quelle muss zur Laufzeit noch autorisiert und unabhaengig verifiziert werden; KI-Berater sind Prompt-Flaechen, nicht 28 selbststaendige Model-Runtimes; Broker-Auth/Hosting/Director-Dispatch und Owner-DOCX nicht fertig. Next: PR #87 gegen aktuelles main rebasen/CI pruefen, Director-Adapter mit source-bound Toolstatus und Owner-Freigabe separat absichern.
- 2026-11-18 [unity-13-upstream-capability-audit-20261118]: Alle 13 genannten Unity-MCP-/Skill-Upstreams einzeln gegen exakte Commit-SHAs, README, Root-Lizenzblob und vollstaendige Git-Trees inspiziert; nicht ungeprueft installiert. Eine metadata-only, fail-closed Capability-Registry unter `Tools/Director/neural_hub/upstream_sources.json` samt `sources.mjs`/`sources.test.mjs`, 28 Fachbereichs-Zuordnungen, gesperrtem Effektstatus und zwei lesenden MCP-Tools (`director_sources`, `director_source_discover`) eingefuehrt; dazu `docs/DIRECTOR_EXTERNAL_UNITY_SOURCES_20261118.md`. Erkenntnis: Besty nennt jetzt 873 REST-Skills, AnkleBreaker hat eine nicht-MIT Sonderlizenz, Unity Official benutzt die Companion License; README-Zahlen und `SKILL.md`-Tree-Anzahlen sind nicht additive oder Unity-Runtime-bewiesene Werkzeuge. Evidence: Ausgangs-Draft-PR #87, lokales TDD RED fuer fehlende Quellenlogik und ungeprueften 40-hex Source-Drift; auf Git-HEAD `ea9962d6cf7f37295b6d34831dd6704174c2a33e` Node 19/19, bestehender Python-Director 48/48 und echter MCP JSON-RPC/SSE-Canary 32 Tools/28 Prompts/13 Quellen PASS; Docker-Pilot `sha256:0c4826e70787989a967737cb4aaab5a19d9c2c27b50eade698a52e8a483b4d17` (387214035 Bytes) unter `--network none --read-only --cap-drop ALL` PASS, kein dauerhafter Container. Source-Registry SHA256 `82a24bfb1772de8b0bbea5fc8a874fe945a6174911507deba32a04ad996d96e9`. Keine fremden Codeimporte, Unity-Editor-/Android-/PlayMode-/Core-Mutation, neues Plugin oder Merge. Noch offen: PR #87 gegen aktuelles main abgleichen, GitHub-Actions exact-head CI, plugin-eigene Backend-ID/Releaserechte, echte Unity-6000.6.8f1-Adapter-Evaluation sowie vollstaendige granulare Tool-Schema-Extraction. Folgeschritt: sicheren CI-/Rebase-Readback und dann einen einzigen Editor-Bridge-Piloten mit Risiko-, Lizenz-, Performance- und Device-Evidence.
- 2026-11-18 [neural-cortex-review-20261118]: Acht offene Review-Befunde zu PR #87 behoben. neural_cortex.route lehnt projektlose Aufrufe mit PROJECT_REQUIRED ab (Doku: keine NOT_VERIFIED-Kandidaten); shared_architecture.compile_council validiert den Unity-Pin erneut und verlangt, dass jedes Paket source_revision_claim dem Council entspricht; neural_hub/advisory.mjs dekodiert Architektur und Katalog mit strikter UTF-8-Prüfung (kein U+FFFD-Ersatz); sources.mjs führt die Katalog-Abteilung als Autorität, sodass eine reale Abteilung ohne deckende Quelle eine leere Kandidatenliste liefert statt UNKNOWN_DEPARTMENT, und upstreamSkillFiles muss discoveredSkillFiles entsprechen (uloop 72 statt 50, kein stilles 50er-Cap); sources.test.mjs prüft je Negativfall den konkreten Fehlercode; README testet im gebauten Image statt npm install auf dem Host; package.json führt alle *.test.mjs aus. Erkenntnis: Der Discovery-Contract darf die Abteilung nicht allein aus den Quellen ableiten, sonst fehlen reale Fachgebiete; das stille Cap verbarg 22 gepinnte Skill-Pfade. Evidence: Python Director 51 Tests, Node 21 Tests, Preflight 40, FadenwerkGateway 4, Core 21104 am Branchstand; RED-GRÜN für PROJECT_REQUIRED, Paket-Revision und Katalog-Abteilungsdiscovery belegt. Grenzen: Docker-Build, mcp_canary und Unity bleiben VPS-/Editor-gebunden und hier nicht ausgeführt.

- 2026-11-19 [neural-harness-mcp-20261119]: Ashen Neural Hub um begrenzende MCP-Initialisierungsanweisungen, gemeinsame 6-Fall-Harness-Evaluierung und vollständigen 28-Berater-JSON-RPC-Canary ergänzt. Erkenntnis: isolierter MCP-Pilot funktioniert (22 Vorschläge, 6 Enthaltungen aus 17 frisch gelesenen Issues), produktive Broker-/Unity-Anbindung ist noch unbelegt; kanonischer Director funktioniert als `unityarpg` auf abweichender Workspace-SHA. Evidence: Docker-Image `sha256:095d6a88fd3995d160478d31c20ebd091b6fd5b69de4b5b377b9473c0178c747`, Quell-SHA `13faae919bd570dcec33d64a8f0e092664884c30`, CI `44427342825`, 31 Node-/59 Python-Tests, `docs/evidence/ashen-neural-harness-20261119.md`; PR #93 Draft, keine Game-Runtime-/Device-Wirkung.
- 2026-11-20 [neural-review-repair-20261120]: PR #93 CodeRabbit/Gitar-Befunde per TDD repariert: read-only MCP-Routing-Instructions strenger geprüft, World-Issues 66/69/70 und Council-Track-Status exakt, Offline-Traces fail-closed bei MCP isError und Snapshot-ID-Drift, Stabilität erst ab 3 Wiederholungen, Ressourcen-URI-Pagination, Docker-Bridge mit begrenzter gestreamter Ausgabe, Prozessgruppenabbruch und eindeutiger Containerbereinigung; expliziter Python-Bridge-CI-Job. RED SHA d042ed1791ec5e82cfe9b315f3be987706e3b39e / Actions 44653946585 (4/40 Node-Tests fehlgeschlagen), GREEN Code-SHA d0d514deb3fa80f1f1a8aa717e25ec6f9bcf1ea9 / Actions 44654065733 (40/40 Node, Legacy/Modern MCP, npm audit 0, Core grün); Python-Bridge-Neuprüfung am finalen Head steht aus. Erkenntnis: grüne Protocol-CI ersetzt weder Docker-Host-Cleanup-Readback noch authentifizierte Single-Broker-Verbindung. Issue #94 und fehlende Sovott-SSH-Delegation verhindern aktuell Merge-/Produktionsfreigabe; Unity-/Android-/Device-Evidence unverändert UNVERIFIED. Owner-DOCX nicht erreichbar, nicht verändert.
- 2026-11-20 [neural-pr93-broker-live-readback-20261120]: Isolierten PR-HEAD `86f6b41bb21076fef6daab7c872ac28cacd4e55e` auf Sovott-VPS als unveränderliches Image `sha256:059b93a96be4e65c6753ea0fa3900d3e30a5274f339017020730f2b9d948a8dd` gebaut und mit 40/40 Node, realem Legacy-/Modern-MCP, 28 Advisor-Calls, echtem auth-SSH-STDIO-Adapter, frischem 8-Issue-Hash und echtem Docker-Timeout-Cleanup geprüft. Erkenntnis: ursprünglicher SSH-Blocker beseitigt; korrekter `DIRTY_UNITY_PROJECT`-Fail-Closed am kanonischen Unity-HEAD `73337a89301f4b32924c1ffcb235138c88059089` verhindert weiterhin #94-Live-Mergefreigabe, Fables Workspace bleibt unverändert. Evidence: `docs/evidence/ashen-neural-pr93-20261120-live-gates.md`, GitHub Actions 44654210418 grün, Unity CI 44654210461 skipped; kein Merge, Deployment, Editor- oder Device-PASS.

- 2026-11-20 [pr93-merge-readback]: Bestehenden Sovott-Broker gegen Hub `c5835ab766e2c114b2d899d6849169e7f6a5a4a0` und sauberen Unity-Stand `eb4a009f90ed0c11d7013246784239870234d897` geprüft. Zweimal bytegleicher World-Design-Readback, falsche Unity-SHA abgewiesen, Council 28/28; 40 Node-, 59 Director-, 6 Bridge-Tests grün. Evidence: `docs/evidence/quality-sky-20261116/logbook-handoff.md`, CI 44690809203.

- 2026-11-20 [World Forge #95]: Der Asset-Eingang erkennt Waffenbezeichnungen als Namensteile. Schüsseln, Rohrbögen und Waagen bleiben als Dekoration vorschlagbar. Unity 6000.6.8f1 zeigte vier reproduzierte Fehler auf `86b5a21` und 44/44 grüne WorldForge-EditMode-Tests auf `79c6e6f`, einschließlich Import, Verschieben und Löschen. 1.365 private GameObjects geprüft, 21.239 Core-Assertions in CI 44702047124. XML-Hashes im Logbuch-Handoff.
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:13a97aecd034e53d0a50234cde3a974cde3944e8e52708d9545991fe430c08cb -->

- 2026-11-20 [bozo-characters-20261119]: Zwölf menschliche Rollen verwenden die privaten BoZo-Figuren. Der Baker schützt bestehende Assets beim Rebake und stellt die Szenen wieder her. Beim nativen Gegencheck ersetzte der Materialadapter den URP-fähigen Figuren-Shader vor dem ersten Kamerabild. Die Spielerhand verfehlte bei sichtbarkeitsabhängiger IK den Griff um 57 cm. Beide Regressionen sind im Code `a169f3af7c0b2c5990c207f43a9192ae1af1a204` korrigiert. Unity 6000.6.8f1 mit Paket: 11/11 EditMode, 2/2 PlayMode, keine Skips. Core 21 239, Preflight 48/48, CI 44703565340. XML-Hashes, historische Messgrenzen und offene APK-/Geräteprüfung in `docs/evidence/bozo-characters-20261119/acceptance.md`.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-11-19 [bau-modus-20261119]: Bau-Modus: Browser-Aufbausimulation (`/?bau` auf dem vorhandenen Fadenwerk-Server, gleicher Schlüssel und Owner-Proxy) mit isometrischer, von Unity gerenderter Karte, Klick-Baumenü (Häuser, Mauern, Props, Bewohner, Natur, Untergründe), Verschieben/Drehen/Größe, Bestätigen, Bearbeiten, Abriss, Rückgängig, Flächen und deterministischem Wald-Pinsel. Jede Änderung → revisionierter Bauplan `Assets/Resources/ARE/BuildLayouts/<gebiet>.json` → live als DontSave-Vorschau im Editor oder im laufenden Spiel (`BuildLayerLive`) → Antwort mit der tatsächlich in Unity erzeugten Teilezahl. Erkenntnis: die Welt entsteht zur Laufzeit aus Code, daher Bauplan als Spiel-Datei statt Szenen-Edit; Gebautes ist Kulisse ohne Kollision, Core unverändert. Evidence: EditMode 126/126, PlayMode 171/171 (inkl. neuem Live-Test), Core 21239, Preflight 40, Gateway 5/5, Playwright-E2E gegen den echten Editor, siehe `docs/evidence/bau-modus-20261119/acceptance.md`.

- 2026-11-20 [PR97 Bau-Modus]: Rückgängig bindet Browserrevision und gespeicherten Verlauf an den Bauplan. Die alten Npc0–2-Schlüssel zeigen die neuen Dorfbewohner, Merchant0 den Händler. Unity-RED `b801dc9` ergab 200 statt 409. Kombiniert mit #93/#95/#96 auf `40eb8c7ecac79db1cbfa457734cfa3bfa2cbbe76`: öffentlicher EditMode 15/15, PlayMode 1/1, private Figuren 4/4 mit Originalmesh und -material, Browser 409→200 mit Dateirücklesen, Core 21 239. Belege in `docs/evidence/bau-modus-20261119/acceptance.md`.

- 2026-11-20 [Issue #2, kausale Lagerentscheidung]: Diebstahl und letzte Rationsspende liefern dem bestehenden Story-Ereignis ihre Forge-ID. Der abgeleitete Eintrag bleibt beziehungsneutral. NMF3 schreibt nur bei echter Verknüpfung; historische AC5/17/18/19/20 und NMF1/2 wurden bytegleich zurückgelesen. Code `612ae0f1beec62b03d6d94a657ba6a51e2fba11e`, 21.316 Core-Assertions, 48 Preflights, Unity EditMode 7/7 und PlayMode 7/7. [CI 44718441625](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/44718441625), XML-Hashes im Logbuch-Handoff.
- 2026-11-20 [Issue #3, Gerüchte auf der Aschestraße] Gleichzeitige Zuhörer erhalten ihre Forge-Einträge nach NPC-ID. Nach dem Laden behalten Dorfbewohner gehörte Gerüchte. Ein neuer Bericht braucht den Eintrag des Augenzeugen. Code `2e1a3c857fb866a5fb91a67b91c8feac1696da6e`, 21.549 Core-Assertions, 48 Preflights und nativer Spieltest mit Save/Reload bestanden. [CI und Testprotokoll](docs/evidence/quality-sky-20261116/logbook-handoff.md#issue-3)

- 2026-11-20 [World Forge · Blender-Export] Der Asset-Eingang und SSH stellen gepackte Modelle in dieselbe private Exportwarteschlange. Blender 4.5.16 LTS erhält Texturen, Animationsclips und skinnte Geometrie in FBX, GLB und glTF. Die Knochenanzeige des glTF-Importers musste beim Modelleingang abgeschaltet werden. Code `4d0ac1216a06209ce8a64db6a1911e1fb2ce88c7`, 12 geprüfte Blender-Rückimporte an zwei Prüfmodellen, drei Rückimporte des privaten Wandmodells, Unity 12/12, Core 21.549, Preflight 54/54. [Abnahme](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-blender-103).

- 2026-11-20 [Grenzregion #104 · Schneeasche] 26 Blender-Prefabs und zehn Baupläne verbinden graue Schieferasche mit sparsamer Glut. Erst der Kameravergleich deckte unsichtbare Kiefern auf, nach der Korrektur 4.834 sichtbare Pixel. Code `f9b29ed`, Core 21.549, Unity 229 EditMode und 181 PlayMode, Android ARM64 signiert. [Abnahme und Gebietsgrenzen](docs/evidence/borderland-art-20261120/acceptance.md)

- 2026-11-20 [Aschengrenze #105 · Dorfplatz] Der private Dorfboden benötigt die Asche direkt auf seiner ursprünglichen Bodentextur. Bei Mara wechselte derselbe Bodenausschnitt von RGB (99, 85, 57) auf (174, 175, 173), der ausgetretene Weg bleibt sichtbar. Code `1448807`, Core 21.549, Unity 230 EditMode und 181 PlayMode, geprüftes ARM64-APK. [Bilder und Abnahme](docs/evidence/borderland-art-20261120/acceptance.md#aschengrenze-dorfplatz-105)

- 2026-11-20 [Regionale Weltkunst und CPU-LOD-Prüfung] 26 Platzierungen in zehn Bauplänen, acht überarbeitete Regional-Prefabs. Zwei gleiche Kameraposen zeigten das verdeckte Dorfmotiv und die Wirkung des Kryptabogens nach der Korrektur. Kunststand `2afd38070f8915ad2f1f3e060cbb0ff30cc5172a`, Unity 11/11, Core 21.549, ARE SoftwareGPU 12 LOD-Bilder. [Privater Readback](docs/evidence/regionale-weltkunst-20261120/readback.json)

- 2026-11-20 [Feldschulter der Feldheilerin] Die Rüstung ist eine aufhebbare Ritterbeute und übersteht Anlegen, Szenenneustart und Ablegen. An der linken Schulter mussten 668 Dreiecke des vorhandenen Avatars ausgeblendet werden. Privater Code `ff1d1ce`, 21.574 Core-Prüfungen und acht bestandene Unity-Spieltests. [Readback](docs/evidence/feldschulter-20261120/readback.json)

- 2026-11-20 [Mühlwehr und Tiefscharrer] 23 Fundstücke lassen sich regulär finden, anlegen und wieder laden. Die Haube brauchte Platz über der Braue und die Grabpfoten Bodenkontakt an der tatsächlichen Haut. Privater Spielstand `cbe67fea`, 21.919 Core-Prüfungen, 6 Unity-Spieltests. [Fundorte und Prüfbelege](docs/evidence/muehlwehr-20261120/readback.json)

- 2026-11-21 [NPC-Gedächtnis #106] Vier lokale Knoten und 40 Gewichte je NPC verbinden echte Aktionsfolgen mit späterem Verhalten. Gleiche Reisende wählen nach unterschiedlicher Erfahrung Ruhe oder Weitergehen. Nach 43.200 Ticks bleiben Kernaussage und Herkunft. Bestätigtes Hörensagen übernimmt keine fremden Menüdetails, verzögerte Aktionen lernen erst bei tatsächlicher Wirkung aus der ursprünglichen Entscheidung. Code `d5d4ee2`, 21.843 Core-Prüfungen, 11/11 PlayMode, 15/15 EditMode. [Nativer Nachweis](docs/evidence/npc-personal-memory-20261121/native.json)

- 2026-11-21 [Dorfwirtschaft #107] Die Bewohner von Aschengrenze arbeiten auf echten Beständen: Holz, Bogen, Jagd und Küche, dazu Feld, Mühle, Schmiede, Gerberei, Dach und Herd. Sieben Blender-Werkplätze zeigen die Stückzahlen des Kerns, die Dorftafel nimmt Material an. Mit dem mitgelieferten Dorfbewohner-Controller arbeitete niemand; erst ein eigener geprüfter Arbeitscontroller und der Ertrag als Lernsignal brachten Arbeit hervor. Die Prüfung des Pull Requests fand neun Fehler, darunter einen Spielstand, der nach dem letzten Axthieb nicht mehr lud, und einen hungernden Bewohner, der mit seinem Auftrag an der Mühle stehen blieb. Code `7fa2e70`, 22.154 Core-Prüfungen, 238 EditMode, 189/189 PlayMode. [Abnahme](docs/evidence/npc-economy-20261121/acceptance.md) · [Regeln](docs/VILLAGE_ECONOMY.md)

- 2026-11-21 [Dorfhäuser mit eigenen Räumen #108] Krankenstube, Schmiede und Feldscheune lassen sich betreten; Schmied und Pflegerin arbeiten drinnen, Verletzte liegen im Bett, das Feld zeigt den Stand der Saat. Mit der Tür in der Südwand sprang ein gehaltener Stick endlos zwischen drinnen und draußen; mit der Tür in der Nordwand geht jede Tür genau einmal auf. Code `1dcff0f`, Core 22.196, Unity 239 EditMode und 191 PlayMode. [Abnahme](docs/evidence/village-houses-20261121/acceptance.md)

- 2026-11-22 [Bauplätze der Dorfhäuser #110] Schmiede, Feldscheune und Krankenstube beginnen als Bauplatz: Schmied, Bauer und Orsel bitten um Material, und das Haus steht erst beim nächsten Betreten des Dorfs. Orsel zieht nach Mühle und Rattler mit ihren Kranken ins Dorf. Das Figuren-Werkzeug konnte seit dem 20.11. keine Figur mehr erzeugen, weil es im Play-Modus neu serialisierte; es veröffentlicht jetzt im Edit-Modus. Code `2b6ed07`, Core 22.635, Unity 242 EditMode und 200 PlayMode. [Abnahme](docs/evidence/village-building-sites-20261122/acceptance.md)

- 2026-11-22 [Figurenvorrat #112] Zehn Figuren für spätere Rollen sind als Rezepte angelegt: Wachen, gepanzerte Kämpfer, Bote, Schneiderin, Förster, Bäckerin, Arzt. Zwei Figuren mit gleichen Teilen und Formen ergeben beim Backen dasselbe Modell, Eckpunkt für Eckpunkt; eine Farbvariante nutzt deshalb das Modell ihrer Grundfigur und bringt nur eine kleine Textur mit. Unity 13 von 13 Figuren-Tests im Editor; die Größe der Android-APK mit den neuen Figuren ist nicht gemessen. [Figurensystem](docs/BOZO_CHARACTERS.md)

- 2026-11-22 [director-engineering-skills-v132-20261122]: Matt-Pocock-v1.3.2-Skills als SHA-gepinnte, read-only Director-Routen mit Task-DAG-, Authority-, Review-, Mutations- und Wiki-Gates eingebunden; GLOSSARY ergaenzt, Spec Kit/SPD/Core/Unity unangetastet. Erkenntnis: Aufgaben-Zyklen und Review-Bypass gesperrt, NPC-Wirtschaftszyklen erlaubt; Hash-Drift fail-closed. Evidence: VPS-Code b822ff549003dedd526ec5d590d74e09dfe0274c, GitHub-Code dcdd15545e5d7b2041f6324f3799c18ca415f2c4, identischer Tree a14636cae126ecdabc038ad7c16c51bb5a1c3b4f; TDD-RED und GREEN 73 Director/54 Preflight/6 Bridge/5 Gateway/21 Node, 22635 Core, 4 FwJson, 10 WorldForge, 45 Validator. Gitar-Review PR #113: ungeschuetzter Host-Katalog und leere CLI-Aufgabe per echten RED-Tests reproduziert, durch .gitignore und REFUSED-Route korrigiert; GREEN 76/76 Director und restliche lokale Suites erneut bestanden. Unity-/APK-/Geraetetest nicht ausgefuehrt, GitHub-CI/Merge weiter unabgenommen.
- 2026-11-22 [ashen-causal-graph-slice-111]: Quellengebundenen read-only `ashen.knowledge-graph.v1` (Events/CauseEventId/Acquisitions, `why`, SHA-256, `SOURCE_ONLY`) ohne Core-/Save-/NPC-/Tick-Mutation integriert; echte Lageraktion und aktuelle NPC-Kenntnis belegt, Refuted/ersetzte Geruechte duerfen kein aktives `known-by` mehr erzeugen. Erkenntnis: historische Acquisition ist nicht aktuelle NPC-Wahrheit; Git-Quell-ID ist keine Live-Runtime-Provenienz. Evidence: TDD-RED `2577429053c89f83f4e270462b248801920cc4fe` CI `44992125683`, Review-RED `42e2861b2c95e865c601db35bc1969f9ee80c14f` CI `44993338918`, Review-GREEN `5f943d8d4b6a2b5c423e606ca1e4734b0927460d` CI `44993403847` (Core/Neural PASS), Gitar-Fix und Thread-Readback, Unity 6000.6.8f1 Job `20261122T061827Z-7d34d8da66da` auf aelterem Commit separat und nicht als finaler HEAD-Beweis, Final-Unity-Readback/Merge noch offen.

- 2026-11-22 [Köpfe tauschen #116] Figuren mit `parts` bestehen aus Körper und Kopf auf einem Skelett; `FigureComposer` setzt den Kopf einer Figur auf den Körper einer anderen, ohne neues Modell. An den Knochengewichten ließ sich Kopf und Körper nicht sicher trennen (Kapuzen, Helmkragen); getrennt wird deshalb nach den Kleidungsabschnitten, die das Paket beim Zusammenfügen hintereinander hängt. Ein Haar landete zunächst an einem gleichnamigen leeren Helfer neben dem Skelett; gesucht wird jetzt nur im Skelett. Unity 4 von 4 Tausch-Tests und 14 von 14 Figuren-Tests im Editor. [Figurensystem](docs/BOZO_CHARACTERS.md)

- 2026-11-22 [Figurenvorrat für Bewohner #117] `pool.json` beschreibt 30 Arten von Menschen mit je sechs Aussehen; daraus entstehen 180 Figuren in zwei Teilen, deren Farbvarianten Modell, Normal-Textur und Avatar ihres Vorbilds nutzen. Bewohner tragen sie nach ihrer laufenden Nummer, ab der zweiten Runde mit dem Kopf einer anderen Figur gleicher Haut (888 verschiedene Arbeiter). Ein beim Neubacken überschriebenes Modell zeichnete der Editor nicht mehr (Figur ohne Kopf oder unsichtbar), obwohl die Datei stimmte; das Werkzeug lädt es jetzt nach dem Speichern neu. Zwei Figuren lagen über 32.000 Dreiecken (dicker Zopf, Locken). Unity EditMode 261 von 265 und PlayMode 201 von 203, keine Fehler. [Figurensystem](docs/BOZO_CHARACTERS.md)

- 2026-11-22 [Bewohner Art für Art #120] Pool-Figuren werden Art für Art ausgeteilt: In jeder Runde kommt jede der zwölf Arbeiter-Arten einmal, jede mit einem anderen Aussehen. Die reine FNV-1a-Reihenfolge hatte die ersten sechs Bewohner zu Försterinnen gemacht, weil Namen, die sich nur in der letzten Ziffer unterscheiden, nebeneinander landeten. Alle 180 Pool-Figuren sind gebacken; Unity 28 von 28 Figuren-Tests über alle 204 Figuren und 2 von 2 Bewohner-Spieltests auf `639a74b` (Code von #120, Live-Editor, Unity-CLI-Lauf ohne Director-Job). [Figurensystem](docs/BOZO_CHARACTERS.md), [Übergabe](docs/evidence/quality-sky-20261116/logbook-handoff.md)

- 2026-11-22 [Issue #4, kausale NPC-Utility] Feindselige Kampfreaktion erfordert künftig für den Spieler persönliches oder bezeugtes Schadenswissen statt bloß berichteter Feindseligkeit; Mood und LegalMask nutzen dieselbe Forge-Provenienz, ohne neue Policy-/Save-/Tick-Version. Erkenntnis: Gleiche Beziehungssumme aus Hörensagen erlaubte Dorn zuvor fälschlich einen Angriff (echter RED `a1927734dab84e787b7d007438f66701cfb4bc59`, [CI 45062225471](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/45062225471)); Fix `112e6ad36f93fd35236b857ffdd2f283dbac34f5`, [GREEN-CI 45062322997](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/45062322997): 22.668 Core-Assertions, 54 Preflights, 76 Director- und 5 Gateway-Tests, 10.000 Tick-Replay; nativer Unity-/Android-Lauf nicht geprüft. [Abnahme](docs/evidence/issue-4-causal-policy-20261122/acceptance.md).

- 2026-11-22 [Issue #5, kausales Lager/Story-Gate] Erste Ankunft blockiert nun direkte Core-NPC-Aktionen bis zum echten Szenenbeleg; finale Camp-Spende/Diebstahl bleiben exakt an ihre bestehenden Forge-Parent-IDs gebunden, Ilyan ist ein Root-Event. Erkenntnis: `InteractNpc` umging zuvor die nur in Unity geschützte Eingangsszene (echter RED `daa02452d3a9928f17927a45f9e5fa79d10064dc`, [CI 45063318565](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/45063318565)); GREEN `f92416d1e612d2c42e0be0f6f80d7ed302ff823d`, [CI 45063991119](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/45063991119): 22.702 Core-Assertions, 54 Preflights, 76 Director/Skill- und 5 Gateway-Tests; Unity 6000.6.8f1 PlayMode 3/3 gezielt bestanden auf Code-SHA `f92416d1e612d2c42e0be0f6f80d7ed302ff823d`, XML-SHA256 im Abnahmebericht; Android/Gerät UNVERIFIED. [Abnahme](docs/evidence/issue-5-causal-camp-story-20261122/acceptance.md).

- 2026-11-22 [Lebendige Chronik #115] Die Aschenchronik im Hunger-Journal zeigt nur belegte Erlebnisse: eigene angenommene Taten und Aussagen, die ein Dorfbewohner in einem vom Core zugelassenen Gespräch gemacht hat, jeweils mit Herkunft (selbst erlebt, Augenzeuge, nur berichtet). Mara sieht die Spende, Ilyan erfährt sie erst über ein echtes Gespräch im Dorf und gibt sie als Hörensagen weiter; ein Gerücht wandert nicht weiter. Gehörte Aussagen stehen als Verweise im Spielstand (`chronicle.v1`) und werden beim Laden streng geprüft, alte Spielstände laden weiter. Geprüft auf `6f0bbf0` (PR-Kopf `10cee1d` mit main `8f0cd52`): Core 22.792, Unity EditMode 267 von 271 und PlayMode 202 von 204 ohne Fehler (Unity-CLI-Lauf im Live-Editor, kein Director-Job). Nach #121/#122 grüßte Mara im Testdorf eines Chronik-Tests nicht mehr, weil die Ankunftsszene fehlte; der Testaufbau schließt sie jetzt ab (`062f6af`: Core 22.839, Chronik-PlayMode 1/1). [Übergabe](docs/evidence/quality-sky-20261116/logbook-handoff.md)

- 2026-11-29 [#99 / PR #164] Das Questmenü öffnet die Aschenchronik direkt und Spuren führen zur Aufgabenansicht. Auf `f04f3063` blieb der Spielstand beim Navigieren bytegleich. 3/3 Unity-PlayMode-Tests, 23.866 Core-Prüfungen und 70 Preflights bestanden. [Evidenz](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/164).

- 2026-11-22 [Issue #6, Kausal-Regression und Migration] Sechs echte Core-Prüfungen sichern die bestehende Forge-Kausalität ab (`CausalRegressionTests`, keine Produktionsänderung): Ursache ist die letzte Lagertransaktion im selben Tick; manipulierte Ursachen werden trotz gültiger Prüfsummen beim Laden abgewiesen; jede Transaktion wirkt genau einmal; 28 echte Spielstände (AC1–AC5, AC7–AC12, AC14–AC22, NMF1/NMF2) laden und bleiben stabil, ohne neue Schreibversion, AC6/AC13 bleiben gesperrt; zwei Welten bleiben 10.000 Ticks identisch; Berichte nur bei echter Begegnung, Hörensagen wird nie weitergegeben. Erkenntnis: Die Dorf-Weitergabesperre ist allein redundant, die Archivsperre hält (Gegenprobe: nur Dorf-Sperre entfernt grün, Laden ohne Ursachenprüfung und beide Sperren entfernt rot). Code `d883ef9`: Core 22.930 ([CI-Job 137366232380](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/45073732076/job/137366232380)); externer Messlauf: 3-NPC-Dorf p95 2,1 µs je Tick, Forge-Evaluator mit 10/100/1000 Köpfen 3,5/4,0/5,7 µs je Kopf (nur Evaluator, keine Welt-NPCs); Unity 6000.6.8f1 EditMode 4/4 und PlayMode 9/9 mit nativem XML (Unity-CLI-Lauf im Live-Editor auf main `5d94f23`, kein Director-Job), Mono-Allokation ehrlich „unavailable“; APK 275,5 MB, debug-signiert, ARM64, 16 KiB; Gerät UNVERIFIED. [Abnahme](docs/evidence/issue-6-causal-regression-20261122/acceptance.md)

- 2026-11-23 [Google-Play-Paket mit eigenem Upload-Schlüssel] Neuer Menüpunkt „ARE ARPG/3. Build Signed App Bundle for Google Play“ (`ArpgBuildTools.BuildAndroidAppBundle`) baut ein signiertes AAB für eine Play-Testspur: Spieldaten im Install-time-Asset-Pack `UnityDataAssetPack` (Grundpaket 31 MB, Download je Gerät ≈ 275 MB), Versionscode = Sekunden seit 2026-01-01, Upload-Schlüssel nur aus einer Signierdatei außerhalb des Projekts (`ARE_ANDROID_SIGNING`), danach Projekteinstellungen wie vorher. Erkenntnis: Unity schreibt beide Schlüssel-Passwörter im Klartext ins erzeugte Gradle-Projekt (Gradle kopiert sie in seinen Script-Cache im Benutzerordner) und hielt Bundles über 200 MB mit einer modalen Frage an; der Bau entfernt die Passwörter jetzt selbst aus dem Gradle-Projekt, die Schwelle steht auf 3 GB (Owner: Größe okay). Geprüft: EditMode 5/5, zweites AAB (Versionscode 469396) ohne Handgriff gebaut, `jarsigner`-verifiziert mit dem Upload-Zertifikat (SHA-1 `ED:77:84…`), `bundletool validate`; Unity-CLI-Lauf im Live-Editor, kein Director-Job. Offen: Upload in die Play Console (Owner) und Gerätetest. [Abnahme](docs/evidence/play-app-bundle-20261122/acceptance.md)

- 2026-11-23 [Update-Hinweis beim Spielstart] Das Spiel fragt bei jedem Start einmal bei Google Play nach einer neueren Version (In-App Updates, `com.google.android.play:app-update:2.1.0`) und bietet sie in einem Fenster im Stil der Spielmenüs an; „Jetzt aktualisieren“ startet Googles Vollbild-Update, ein begonnenes Update läuft ohne Rückfrage weiter, ohne Play-Antwort startet das Spiel einfach. Neue Inhalte brauchen weiterhin ein neues Paket auf einer Play-Spur. Erkenntnis: Unity 6.6 kennt nur noch adaptive Startsymbole; das Symbol aus der Spielgrafik bleibt bei der privaten Kunst. Geprüft: EditMode `PlayUpdateTests` 3/3 und `AndroidPlayBundleTests` 6/6 (Unity-CLI-Lauf im Live-Editor, kein Director-Job), Bibliothek im signierten Paket 28170992 nachgewiesen, Paket als Entwurf im geschlossenen Test; Update-Ablauf auf einem Gerät UNVERIFIED. [Abnahme](docs/evidence/play-update-prompt-20261123/acceptance.md)

- 2026-11-23 [Unite-2026 Pipeline #126] `com.unity.pipeline` in Manifest/Lock von `0.10.0-exp.1` auf `1.0.0` gepinnt, Unity-6-Migrationstest verschärft; erzwungener Dorftafel-Scrolltest auf Owner-Anweisung entfernt (andere Dorftafel-Tests bleiben). Erkenntnis: echter Editor-Import mit privaten Originalassets statt synthetischer Fixtures, Core-/Save-/Tick-Logik unverändert. Evidence Quell-HEAD `c64483baf42dbe69d6dc1267d0e83bf0668254a8`, GitHub Run 45105548253 (22.930 Core-Assertions, 54 Preflights, Neural Hub success), Unity 6000.6.8f1: EditMode 252 PASS / 0 FAIL / 28 ignored (XML SHA-256 f396e61273c55724fa75fedaf560a82007ea6a1321155d1bca4d9850db5c13db); PlayMode 177 PASS / 0 FAIL / 28 ignored (XML SHA-256 0c2f7f717fbe1cfeed7e546f067b35171cf2edd7188a832690eee42b7a648a95). Unity-CI skipped; Android, Gerät, Grafikperformance unbelegt.

- 2026-11-23 [Spielerdurchlauf Krypta bis Mühle] Ein PlayMode-Test spielt das erste Kapitel nur mit Steuerkreuz und Tipps auf sichtbare Knöpfe durch (`APlayerFinishesTheMillChapterWithStickAndTapsAlone`): Krypta, Aschengrenze, Aschestraße mit Bärenrettung, Mühle, zurück zur Lagerentscheidung, wieder zur Mühle bis zu den Betten; nach jedem Durchgang wird die App geschlossen und aus dem Spielstand neu geöffnet (Gebiet, Story-Stufe, Entscheidung, Tasche, Rationen, Jäger, Standort). Dafür liest das Spiel Eingaben nur noch über `PlayerDevice` (zehn Laufzeitdateien mit `Input`-Alias, ohne Verhaltensänderung); der Test steckt einen geskripteten Handybildschirm ein. Erkenntnis: Wer die App mitten im Gebiet schließt, macht am Gebietseingang weiter (Speicherpunkt); bei voller Bildgröße braucht der Lauf auf dem Server ohne Grafikkarte 54 min, mit 192×108-Bild ohne Schattenkarte 210 s. Evidence: Unity 6000.6.8f1, Unity-CLI im Live-Editor (kein Director-Job), getestete Revision `e85ec0854f1a7c3c064ca3371ac891c5df4e1758` auf main `dac396ca3ecc816288e9948fda6783005d94497a`: Lauf PASS (972 Frames, 0 Niederlagen, 70 Tipps, 8 Neustarts), `PlayerDeviceTests` 2/2, volle Reihen auf dieser Revision EditMode 254 PASS / 0 FAIL / 28 ignoriert und PlayMode 178 PASS / 0 FAIL / 28 ignoriert; Nachlauf auf dem PR-Kopf `c64679c` (Taschen-Identität statt Anzahl, Hinweis von CodeRabbit) PASS in 192 s. Gerät, Ton, Bildrate und die Zweige Offenlegen/Schweigen unbelegt; Abhakliste für den Owner auf dem Play-Build. [Abnahme](docs/evidence/player-journey-run-20261123/acceptance.md)

- 2026-11-23 [Kampf v2 Fundament und Rüstung (Core), #127 Phase 1] Neuer Spielerkampf hinter `CharacterProgression.CombatVersion` (Abschnitt `combat`, nur einmal umschaltbar): Aktionen mit Ausholen, Treffer und Erholung je Waffenart, Ausdauer (100, +6 je Tick nach 5 Ruheticks), Ausweichen (25 Ausdauer, 2,8 m in 8 Ticks, Ticks 2–4 unverwundbar), gehaltener Schutz auf Knopf 2 (Schild 120° voll, Waffe 90° mit 30 % Durchschlag, Kosten ein Viertel des Schlags mit Schildstufen-Kurve, Bruch lässt 50 % durch), Trank wirkt erst auf Tick 6 und wird bei Treffer verschüttet, Nahkampfgegner holen aus (Ghul 5/1/11, Ritter 6/1/10, Krypta-Boss 9/1/6). Owner-Entscheidungen 23.11.: freie Heilung auf Knopf 2 entfällt, Rüstung aus Handwerk und Belohnung, Schutz 0/15/30/45 %, Heilwirkung 100/75/50/25 %, Gewichte Brust 40/Beine 25/Kopf 15/Hände 10/Füße 10 (Abschnitt `armor`). Erkenntnis: Ohne Gegner-Ausholen verlor der Testspieler unter dem neuen Spielerkampf schon den ersten Kryptakampf; Altspielstände und goldene Hashes bleiben ohne neue Abschnitte unverändert. Evidence: echter `Tests/CoreVerification` ALL PASS 22.994 (64 neu), Unity 6000.6.8f1 kompiliert den Core im Live-Editor (Unity-CLI, kein Director-Job), geprüfter Inhalt `5a2b7020ac9a0a7f5d78acb1c51fa8eea1b1a24d` auf main `dac396ca3ecc816288e9948fda6783005d94497a`. Im Spiel noch unsichtbar (die Runtime schaltet niemanden um; nächster Schritt Touch-Steuerung), Balance unbelegt. [Abnahme](docs/evidence/combat-v2-foundation-20261123/acceptance.md)

- 2026-11-23 [Kampf v2 im Spiel: Touch-Steuerung und Umschaltung, #127] Neue Spiele im Einstiegsprofil starten mit Kampfversion 2; ein alter Spielstand wechselt einmal beim Laden und wird sofort gespeichert, eine Meldung nennt die neue Bedienung. Steuerung: SCHUTZ (Knopf 2) halten, AUSWEICHEN und TRANK auf einem äußeren Ring links vom Fähigkeitenbogen, Ausdauerbalken zwischen Leben und Fokus; Schwung und Ton beginnen mit dem Ausholen, Treffer erscheinen auf dem Treffertick des Core. Die NPC-Gesprächskarte endet jetzt 340 Einheiten vor dem rechten Rand, damit AUSWEICHEN nie darauf liegt. Erkenntnis: Unter dem neuen Kampf holt Ruin 6 Ticks aus, und ein Ghul mit 1 LP darf in dieser Zeit fliehen; seine Beute fiel dann aus der Reichweite. Das zeigte sich nur in der vollen Reihe (27 Fälle), die Test-Vorbereitung stellt Gegner jetzt im letzten Ausholtick neben den Helden. Der neue HUD-Test fand die Überlappung mit der Gesprächskarte; das Review (CodeRabbit, Gitar) fand drei weitere echte Fehler: Treffer im Todestick wurden danach jeden Tick wiederholt, ein Übungsaufstieg ohne Kill wurde erst später gespeichert, die Ausdauerfüllung hatte keine Höhe – alle behoben. Evidence: Unity 6000.6.8f1, Unity-CLI im Live-Editor (kein Director-Job): volle PlayMode-Reihe auf `09790f9` 177 PASS / 1 FAIL / 28 ignoriert (der Fehlschlag erwartete noch das Speicherformat ohne Abschnitte, in `acdbed0` behoben, einzeln PASS); auf `d8f4ecc` HUD-Layout 12/12, Kamera 21/21, Handy-Oberfläche 12/12, Dialoge 4/4, volle EditMode-Reihe 254 PASS / 0 FAIL / 28 ignoriert, Spielerlauf unter Kampf v2 PASS in 268 s (1421 Frames, 0 Niederlagen, 75 Tipps). Nach den Review-Korrekturen (`073c83f`): `Tests/CoreVerification` ALL PASS 22.997, HUD-Layout, Kamera, Handy-Oberfläche und Übungs-Speichertests grün. Gerät, Gefühl und Animationen für Ausweichen und Trank unbelegt. [Abnahme](docs/evidence/combat-v2-touch-20261123/acceptance.md)

- 2026-11-23 [Orsels Heilkunst-Lehrgang und Wundschluss, #127 mit dem Heilkunst-Entwurf (Option B)] Orsel steht an der alten Mühle westlich des Krankenunterstands und lehrt nach dem Lager (Ilyans Hilfe aufgedeckt), vor den Betten. Zugang über einen von drei Wegen, die alle zur selben Lehre führen: 2 Rationen, 12 Münzen oder 3 Aschenflieder (Owner 23.11.); dann gibt sie Wundschluss, ihren Einhand-Heilerstab (feste Belohnung `M_Heilerstab`, nicht in der Zufallsbeute) und ihre Robe. Wundschluss (nur Kampf v2, Knopf WUNDSCHLUSS links neben AUSWEICHEN, Taste X): 15 Fokus beim Ansetzen, 4 Ticks Ausholen, Heilung 180 plus Resolve- und Übungsbonus × Stab (Einhand 80 %, Zweihand 100 %) × Rüstungsfaktor, 8 s Abklingzeit ab der Wirkung; Ziel ist der anteilig am schwersten Verletzte (Spieler, Begleiter, Verletzte in den Betten); ein Treffer im Ausholen bricht ab ohne Erstattung; Übung nur für tatsächlich geheilte Lebenspunkte in der Heilkunst (frühere Schutz-Übung). Eigener Spielstand-Abschnitt `healing`; Lehre ohne Stab oder Hilfe vor dem Lager wird abgelehnt. Erkenntnis: Der Unterstand hat Eckpfosten, an denen gerade Testwege hängen blieben; Orsel steht deshalb außerhalb, mehr als zwei Gesprächsweiten von den Betten und dem Fundstück der Glockenträgerin entfernt. Fokus kommt bisher nur durch Treffer zurück. Evidence: Unity 6000.6.8f1, Unity-CLI im Live-Editor (kein Director-Job): `Tests/CoreVerification` ALL PASS 23.068 (79 neu) auf `2c7b129`, volle PlayMode-Reihe auf gleichem Code wie `03fc2bb` 179 PASS / 0 FAIL / 28 ignoriert, Orsel-Spieltest mit echten Tipps auf `22bb7a7` PASS (38 s), volle EditMode-Reihe auf `22bb7a7` 254 PASS / 0 FAIL / 28 ignoriert, Spielerlauf Mühlenkapitel PASS (270 s). Sprachaufnahmen, eigenes Stabmodell, Handgefühl und Fokus-Balance unbelegt. [Abnahme](docs/evidence/orsel-healing-course-20261123/acceptance.md)

- 2026-11-23 [Story-Figuren mit eigenem Look und lebenden Gesichtern] Owner-Hinweis vom 23.11.: Die Hauptfiguren hatten leblose Standardfiguren; Story-Figuren sollen einzigartig und schön sein. Richtung des Owners: das ganze BoZo-Paket, Dark-Fantasy-/Dark-Souls-Look, junge Gesichter, Beine zeigen, sexy innerhalb von 16+ (keine Nacktheit), grobes Leinen und mehr Texturen; Orsel nach Owner-Wahl in Strumpfhalter-Shorts. Neu: Rezepte mit `"expressions": true` behalten die `Expression_*`-Formen des Pakets (45, Dorn 62 mit Bart); Ilyan, Mara, Dorn, Orsel, der Jäger und der Begleiter blinzeln, tragen eine Miene ihrer Rolle und bewegen beim Sprechen den Mund, Dorns Bart folgt mit eigenen Formen. Eigene Stoffe aus `Tools/Art/fabric` (grobes Leinen, abgenutztes Leder) legt der Baker als Webung in Farben und Normalen auf gewählte Kleidungsteile; Haut bleibt glatt. Neue Looks für Ilyan, Mara, Dorn und den Jäger, Stofffarben für die Aufhellung des Bakers vorab abgedunkelt. Erkenntnis: Enge BoZo-Kleidung teilt das Atlas-Layout des Körpers und trägt in Ausschnitten Haut, deshalb lässt die Stoffmaske die Körper- und Kopfinseln und hautfarbene Pixel aus; Ilyan und der Jäger wirkten mit langen Strähnen weiblich und tragen jetzt Männerschnitte. Der Held bleibt unverändert (eigene Kampf- und Rüstungskette). Owner am selben Tag: Ursprünglich war ein realistischer, nebliger Dark-Fantasy-Look gemeint; die Looks sind ein Zwischenstand, zuerst kommt #48 mit den jetzigen Paketen, danach der Designwechsel. Evidence: Unity 6000.6.8f1, Unity-CLI im Live-Editor (kein Director-Job): volle PlayMode-Reihe auf `9720e97` 181 PASS / 0 FAIL / 28 ignoriert, volle EditMode-Reihe auf `9720e97` 254 PASS / 0 FAIL / 28 ignoriert, Figurentests `BozoFigure*` 20/20 auf `f07ea76`, Review-Fixes: der Dank des Jägers bewegt seinen Mund (PASS auf `9d4af45`); der Baker übernimmt die Teile-Aufzeichnung erst mit dem veröffentlichten Bake, webt Stoffe auch ohne Aufhellung und nimmt den Inhalt der Stoffkarten in den Stempel (Orsel-Bake, `BozoFigure*` 20/20 und Orsel-Gesichtstest auf `6ffc6e1`) und gibt bei einem gescheiterten Neuaufbau mit dem alten Bake auch dessen alte Aufzeichnung zurück (`cc9327e`); Core unverändert. Lippensynchronisation zu echter Sprache, Narben und Gesichtsdetails unbelegt. [Abnahme](docs/evidence/story-figures-20261123/acceptance.md)

- 2026-11-23 [Beute v2 und Vorratsbeutel, #48 Block 2] Das Spiel würfelt Beute jetzt mit Katalog-Revision 2 (Owner-Entscheidungen A vom 15.11., C vom 17.11., Werte vom 23.11.): Waffen fallen nur noch von 25 % der normalen Gegner, 45 % der Elite, 75 % der Champions und von jedem Boss; vier Stufen Gewöhnlich/Magisch/Selten/Legendär (weiß, blau, gelb, orange) mit 65/28/7 an der Oberfläche bis 30/45/25 ab Tiefe 4, Kryptaebenen zählen als Tiefe; Legendär nur von Bossen (15 %) und Champions ab Tiefe 3 (2 %); weiße Waffen ohne Zusatz, orange mit zwei um die Hälfte höheren. Vorratsbeutel sind ein eigener Drop (jeder vierte Gegner und jeder Boss, 3–8/8–20/20–50 Kupfer bzw. 1 Silber, jeder dritte mit Ration), liegen im Spielstand-Abschnitt `supplies` und halten wie Waffen die Ausgänge geschlossen, bis sie aufgehoben sind. Rationen kommen jetzt aus Beuteln und Truhen (jeder dritte Beutel ist ein Wurf je Beutel, kein Zähler); die ersten drei Gegner eines Charakters lassen immer einen Beutel mit Ration fallen, damit Maras Aufgabe wie bisher erreichbar bleibt. Die festen Belohnungen von Straßenbär und Rattlernest (12 Waffenpunkte und eine Ration, ohne Drop) bleiben, bis der Owner über Boss-Drops dort entscheidet: ein Silber vor Orsels Lehre würde ihren Preis von 12 Münzen entwerten. Revision-1-Belege laden unverändert, eine Welt auf Revision 1 würfelt wie bisher. Im Bild: Beutel mit Vorratssack und Goldfunken, Waffen funkeln in ihrer Stufenfarbe, Legendäres stärker (auch in der Hand), ein Partikelsystem mit höchstens 96 Partikeln, bei reduzierten Effekten nur Legendäres. Erkenntnis: Der Ritter mit der Feldschulter muss immer droppen, weil das Stück an seinem Drop hängt; Tests rufen den Generator per Reflection mit sechs Argumenten, deshalb bleibt diese Form und die Flags gehen über `GenerateFlagged`. Evidence: Unity 6000.6.8f1, Unity-CLI im Live-Editor (kein Director-Job), TDD-RED `8de0b75`, GREEN `983c591`; auf `758a667`: `Tests/CoreVerification` ALL PASS 23.139 (71 neu), volle EditMode-Reihe 254 PASS / 0 FAIL / 28 ignored, volle PlayMode-Reihe 182 PASS / 0 FAIL / 28 ignored. Review-Fixes auf `72c8601` (Flags eines Belegs passen nur zu ihren zwei Quellen, legendärer Schild funkelt, Fixture liest die Beute-Revision der Welt): `Tests/CoreVerification` ALL PASS 23.143, drei betroffene PlayMode-Tests PASS. Spielgefühl der Knappheit, Rationen für den Begleiter, Münzmodelle und Gerät unbelegt. [Abnahme](docs/evidence/loot-v2-20261123/acceptance.md)

- 2026-11-24 [Echte Kampfclips für den Helden, #48 Block 3] Der Held hat jetzt echte Clips aus dem vorhandenen lizenzierten Animationspaket für Abwehr (BlockingLoop), Zauber (SpellCast), Treffer (GetHit), Niederlage (Death), Ausweichrolle (RollForward) und Trank (Buff); vorher waren Abwehr und Zauber erzeugte Posen, der Rest nur Partikel. `EntryCombatArtBuilder.AddCombatClips` baut sie in den Helden-Controller (Trigger Cast/Hit/Dodge/Drink, Bools `Guarding` und `Dead`, Tempo `ActionSpeed`); `HeroClipPresentation` folgt je Frame dem Core: neue Aktion startet den Clip im Tempo der Aktion (Rolle 0,8 s, Trank 0,9 s), die Abwehr bleibt oben, solange der Core sie hält, ein Treffer lässt den Helden nur zucken, wenn er frei ist, und nach der Niederlage bleibt er liegen. Erkenntnis: Zwei Helden-Aktionstests, die nur mit privatem Overlay laufen, erwarteten noch den alten Kampf (Slot 2 als Fähigkeit, zwei Aktionen in einem Tick) und waren unbemerkt rot; sie folgen jetzt Kampf v2. Das Paket hat keine Trinkbewegung, der Trank zeigt die Buff-Geste. Evidence: Unity 6000.6.8f1, Unity-CLI im Live-Editor (kein Director-Job), Core unverändert; auf `ae194be`: neuer Test `HeroClipsFollowTheCoresActions` PASS, volle EditMode-Reihe 254 PASS / 0 FAIL / 28 ignored, volle PlayMode-Reihe 183 PASS / 0 FAIL / 28 ignored; sieben Animationstests mit privatem Overlay 7/7 PASS auf dem Vorgänger `d423a44`. Review-Fixes auf `ad467b4` (ein neuer Lauf richtet den gefallenen Helden auf, kein verspätetes Zucken, der Builder löst alle Takes vor dem Schreiben auf): Test mit Neustart PASS. Bewegung nur an fünf Standbildern gesichtet; Gerät, Begleiter und Gegner unbelegt. [Abnahme](docs/evidence/combat-clips-20261124/acceptance.md)

### 2026-11-24 — WF-TREE-SOURCE-IDENTITY-20261124

- Änderung: WorldForge tree wrappers verify their nested prefab source before reuse, use full source GUID/local ID for name collisions, and refuse occupied file/directory/meta destinations before saving. Existing matching wrappers retain their paths and GUIDs. Follow-up: reuse an existing source-identity wrapper after deletion of the earlier legacy wrapper.
- Erkenntnis: name/SafeName reuse selected the wrong prefab; a null AssetDatabase load could still overwrite an existing raw file. Native RED observed 48-byte inputs replaced by 4428/4480-byte prefabs. Explicit occupancy checks preserve original bytes and metadata. A newly free legacy path must not replace the surviving wrapper's identity.
- Evidence: Unity 6000.6.8f1, isolated executed commit `53ddee458092f21cf5a564bbb4c232e460f3be0e`, tree `4289c3d3e08ee2055906de62eb2c45daba807d9b`, source blob `a475b469b3b27b2ffe32c0663682dcba85d83e7f`; 7/7 target cases pass. Full run remains 232/296 pass, 9 unchanged baseline failures, 55 skips and Director `TRACKED_WORKTREE_DIRTY`; no complete gate/merge claim. XML SHA256 `2c26655a390dbd4b4a53025bcdac304cda5242cb93f4dc1ae476f48974f00f84`. The published patch transfers only three source/test files, not local fixture ancestry, settings or private assets. See the matching logbook-handoff entry; exact published-head Core/CI verification remains required. Follow-up: two new deletion regressions failed before the repair; all nine targeted cases passed after it with unchanged test code. Complete native acceptance and final published-head CI remain pending.

- 2026-11-24 [art-forge-a-132] Erste lesende `ashen.art-graph.v1`-Canvas über bestehenden Bau/Fadenwerk-Dispatcher und World Forge ergänzt, Core/Save/Tick unverändert. Erkenntnis: Exportbytes und Quellbehauptung/Lizenz/Freigabe sind getrennte Belege; die native Gesamtsuite bleibt wegen identischer Baseline-Assetfehler rot. Evidence: Code `c089fc97ed957fdc4784be35d47892add23c3531`, 35 C# / 62 Preflight / 23.143 Core / 49 neue Unity-Tests PASS, 20 UI + 24 echte JSON-Replay-Prüfgruppen PASS; Baseline und Kandidat dieselben 6 Fehler/52 Skips, 163 reale Knoten mit 38 Budgetdiagnosen. Unity Studio nur optionaler Entwurf; kein Push/Merge, kein Eingriff in den aktiven Editor und kein externes KI-Booking. [Prüfbericht](docs/evidence/art-forge-a-20261124/acceptance.md)

- 2026-11-24 [art-forge-a-137-review] Git-/Byteprüfung in begrenzte Hintergrundaufträge verlegt, tatsächliche Lesereservierung und verspätete Revisionskonflikte abgesichert; Core/Save/Tick unverändert. Erkenntnis: Receipt-Metadaten ersetzen keine erneute Byteprüfung; der bisherige Gleichlängentest verglich 18/17 Bytes. Evidence: native RED `d4ccaf6` mit 8 ArtForge-Fehlern → GREEN `5b4602f` mit 60/60; 23.143 Core / 35 C# / 62 Preflight / 28 Browserfälle / 27 aufgezeichnete Unity-JSON-Replay-Gruppen PASS. Gesamtsuite weiter 6 FAIL/52 SKIP wie Baseline, Director-Settingsfehler erhalten; 163 echte Knoten, Editorupdates während Lesen belegt. Feature-Branch-Fortschreibung für PR #137; Merge, Live-HTTP, Gerät und Studio offen. [Review-Nachtrag](docs/evidence/art-forge-a-20261124/review-fixes.md)

- 2026-11-25 [PR #137] Art Forge gibt Detailplätze beim Graphwechsel frei. Sechs Browserfälle reproduzierten die Blockade. Nach der Korrektur bestanden 73/73 Browserfälle und 66/66 native EditMode-Tests.

- 2026-11-25 [PR #136] Gruftgegner richten Treffer auf das Core-Ziel aus und spielen ihre Angriffs-, Treffer- und Todesclips. Beim Trefferstopp meldete Unity zeitweise eine unendliche Cliplänge. Nach der Korrektur bestanden 213/213 PlayMode-Fälle. Der anschließende Test des letzten möglichen Bogenschusses bestand auf Tree `9f96a47a`. [Abnahme](docs/evidence/crypt-enemies-20261124/acceptance.md)

- 2026-11-25 [PR #138] Sechs Figurenrollen, die eigene Glutwächter-Figur und das Dorf nutzen die überarbeiteten Materialien. Beim erneuten Aufbau verdunkelte sich ein Ausrüstungsteil nochmals. Der reparierte Aufbau erhält den Quellfarbwert. Auf Tree `c89a78b5` bestanden 365 EditMode- und 214 PlayMode-Fälle. [Abnahme](docs/evidence/dark-souls-figures-20261124/acceptance.md)

- 2026-11-26 [PR #141 · Modellwahl Art-Pipeline]: Astra für die sechs 3D-Bereiche, Sol für Oberfläche, Shader, FX und Review. Der Aufruf liefert eine Empfehlung für den Auftragsstart. Echte VPS-CLI-Abnahme auf `0a0533ad6a0472a0149c2cf32a9ebe26a15ea9a0` mit 10/10 Routen und gepinnten Art-Lab-Quellen, Router-SHA256 `736bd7adeed7abc23be1b25f525f3c0d52c9c3a7890385108d82e217c5f90c47`, Host-Receipt `a63585333e884d6087e6f527fcb4001f`, Core-CI [45617102761](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/45617102761). Unity-PlayMode war übersprungen. Modellstart und Unity-Ausführung sind für diesen Router-Nachweis offen.

- 2026-11-25 [aschenwacht-haupteditor-import-20261125] Im privaten Haupteditor auf `460cb1722e34e15e7e18e468f2497f2dd82bf341` den Glockenhof bestätigt und Aschenwacht II mit Unity glTFast 6.21.0 importiert. Erkenntnis: 900 Grasbüschel sind einzeln nutzbar, 128 PBR-Karten decken 21 Oberflächen ab, und der Aschbeter spielt sieben Clips am 34-Knochen-Rig. Evidence: 88/88 Quelldateien aus Paket I, 973/973 native Modelle aus Paket II, Collider-Raycast getroffen; Readback SHA-256 `c443695ffc08463d1ff4e8a9760e0aa8d998509befa8bd407786d73af5293b45`. Die Platzierung im Spiel folgt.

- 2026-11-25 [Aschenwacht zwischen Krypta und Dorf, Anfang der Geschichte] Owner-Auftrag vom 25.11.: das Archiv »Aschenwacht · Der Glockenhof« und Teil 2 »Der entweihte Vorhof« als Eingang zur alten Krypta; das Spiel hatte keinen Anfang, die Vorgeschichte frei erfinden. Der Durchgang der geräumten Krypta führt jetzt nach Aschenwacht (`InCourt`, Token `1,1,c<Spuren>`): Vorhof, Anschluss und Glockenhof als ein begehbarer Ort ohne Kampf, die Turmtür führt ins Dorf. `CourtLayout` (generiert aus Kollisionsfläche, Gebäuden und Szene, `Tools/Art/aschenwacht/station_grid.py`) entscheidet Gehen und Bodenhöhe; die Fassade fehlte in der Kollisionsfläche und blockt jetzt über ihre Geometrie. `CourtLore`: der letzte Läuter des Glockenordens, im Aschenschlaf gelegt, erwacht, als die Glocke verstummt; acht Spuren zum Lesen, keine Regel hängt daran. `AschenwachtCourtBuilder` stellt alle 2569 Teile beider Sets mit verkleinerten Modellen und den Set-Materialien auf (privat). Lange dünne Mauern zählen jetzt stückweise als Kamera-Verdecker. Erkenntnisse: Die Instanzliste von Teil 2 lässt den Hofboden aus; die gelieferte Kollisionsfläche lässt die Westfassade aus; ein Ort jenseits der 27-m-Arena braucht eigene Bodenhöhen für die Darstellung. Evidence auf `39cd6cd`: Core ALL PASS, 23,200 checks (57 of them for Aschenwacht); volle EditMode-Reihe 371 tests: 343 passed, 0 failed, 28 skipped; volle PlayMode-Reihe mit Overlay 215 tests: 210 passed, 1 failed, 4 skipped (the long journey run, see below). Grenzen: Tablet-Bildrate ungemessen; der Aschbeter kämpft nicht (Owner-Frage); Geschichte änderbar. [Abnahme](docs/evidence/aschenwacht-20261125/acceptance.md)

- 2026-11-25 [Brennerhof, Seitenhof von Aschenwacht] Owner-Auftrag vom 25.11.: das Paket »Der verschleierte Brennerhof« komplett in den Editor laden und den Ort einbauen (keine Gegner; Vasen mit Klang, Hellebarde und Speer, Horizont, Nebel mit Glut, ein Rätsel, ein Geheimort). Owner-Wahl: freiwilliger Seitenweg durch ein Tor in der Ostmauer des Vorhofs; die Waffen sind feste Funde (Zufallskatalog bleibt eingefroren). Regeln: `KilnYard`, `KilnLayout` (aus den Kollisionen der Paketszene, `Tools/Art/brennerhof`), Token `1,1,c<Spuren>,b<Zustand>`; das Gitter des Ofengangs ist von der Gangseite verriegelt (Rätsel), der Scherbenschlupf hinter dem Westofen ist der Geheimweg mit der Scherbenhellebarde, der Brennerspeer liegt an der Waffenbank; acht Vasen brechen einmal. `BrennerhofBuilder` stellt den Ort privat aus der Paketszene auf; die Laufzeit macht Glut, Licht, Scherben, Klang und Gitter. Erkenntnisse: Unity 6 fragt bei unsignierten Paketen nach („Import Anyway“); der Textur-Postprocessor des Pakets löst einen Neuimport aller Projekttexturen aus. Evidence auf `50e9734`: Core ALL PASS, 23,297 checks (97 of them for the Brennerhof); volle EditMode-Reihe 372 tests: 336 passed, 8 failed, 28 skipped (the 8: the editor was still busy, see the table); volle PlayMode-Reihe mit Overlay 216 tests: 209 passed, 3 failed, 4 skipped (fixed, see the table). Grenzen: Tablet-Bildrate ungemessen; Vasen geben keine Beute. [Abnahme](docs/evidence/brennerhof-20261125/acceptance.md)

- 2026-11-26 [#142 · Brennerhof-Integration] Zwölf Skript-Metadaten mit ihren Unity-GUIDs integriert und beide Protokollverläufe erhalten. Der direkte Rückweg prüft das Südtor, eine Ofenwand sperrt den Hellebardenfund, und das Journal ist im Hof erreichbar. Auf Codetree `d566ce2f084baa2fe49e1f5cede0a8fe9cf8b053` bestanden 23.300 Core-Assertions und 62 Preflights. [Übergabe](docs/evidence/quality-sky-20261116/logbook-handoff.md)

- 2026-11-26 [#143 · Aschbeter und Glockenwacht] Der Aschbeter zählt innerhalb seiner Erkennungsreichweite als Gegner. Eine Route kann seinen Sicherheitsabstand jetzt von innen verlassen. Schulter- und Gliedrüstung sind als solche beschriftet. Zwei reproduzierte Core-Fehler sind auf Tree `ca878190fbf599cab995f56af2d3c5a7b50499f6` behoben, 23.366 Assertions und 62 Preflights bestanden.

- 2026-11-26 [#144 · Nachtvesper] Der reguläre Weltbau erzeugt das Set bei vorhandener Privatkunst. Eine Gegenprobe mit identischen aktuellen Lebenspunkten bestätigt, dass Anlegen den Welthash ändert und Ablegen ihn wiederherstellt. Bei zwei erfolgreichen Setwürfen erhält Glockenwacht wie vorgesehen Vorrang. Tree `905bc8cbec1c21b94981f38458c43a61893ac0e9`: 23.419 Core-Assertions, 63 Preflights bestanden.

- 2026-11-26 [#145 · Rotfährte und Rußkantor] Der Weltbau ruft beide Archiv-Sets auf, das Inventar zählt acht tragbare Rüstungsteile und der Rußkantor-Bonus prüft den tatsächlichen Gegner zum Beleg. Ein Ork und ein Ghul teilen die Loot-Klasse 0. Auf `c8671ad41533b57908c9122fd650b60d4537017f` bestanden 23.469 Core-Assertions, 63 Preflights und die isolierte Kompilierung von fünf Unity-Assemblies. [Übergabe](docs/evidence/quality-sky-20261116/logbook-handoff.md)

- 2026-11-26 [#146 · Audio und Profiling] Memory Profiler, Profile Analyzer, ProBuilder, Project-Auditor-Regeln, Profiling Core und System Metrics Mali installiert. Im Spiel: Gebiets-Speicherschnappschüsse und ein Leistungsprotokoll (Bildrate, Core-Schritt, Speicher, Mali-Zähler) für Entwicklungs-Builds, drei Profiler-Zähler, eine feste CPU-Route im Dorf. Android: Spielzustand-Hinweis, 30 Bilder im Akku-Spielmodus, „fully drawn“. Audio: zehn Sand- und zehn Holzschritte, sechs Schwerthiebe und sechs Schwerttreffer. Auf `158764d` ist Core grün; Unity-Tests wurden auf Wunsch des Owners nicht mehr ausgeführt, der Project Auditor wurde abgebrochen. [Abnahme](docs/evidence/audio-profiling-20261126/acceptance.md)

- 2026-11-26 [#149 · Ruhige Hand und Feldnaht] Der Setbogen gibt ab vier/acht Rüstungsteilen +2/+4 Prozentpunkte Trefferchance und bei acht die Rolle für 23 Ausdauer. Der Setstab gibt +10/+20 Wundschluss-Basisheilung am Wirkungstick. Mit Kurzstab schließt das Vollset die 160-LP-Wunde an der Mühle. Auf `aa9cafbc6ed14ca56b6f9ae8722fdb96a9d2fe5d` bestanden 23.563 Core-Assertions. [Übergabe](docs/evidence/quality-sky-20261116/logbook-handoff.md#ruhige-hand-und-feldnaht-149)

- 2026-11-26 [#150 · Schlagfolgen im Stand] Einhandschwert, Schwert mit Schild und Zweihandaxt führen vier, drei und drei verbundene Bewegungen aus. Im Stand sinkt die freie Hand unter den Ellbogen. Beim Anlaufen übernimmt der Laufgriff. Auf `cf3c4b3` bestanden 23.602 Core-Prüfungen und vier native PlayMode-Tests am privaten Heldenrig. [Abnahme](docs/evidence/quality-sky-20261116/logbook-handoff.md#schlagfolgen-im-stand-150)

- 2026-11-26 [PR #148] Der Play-Abgleich bindet Build-SHA, AAB-Hash und Versionscode an den Beleg und liest vorhandene Edits ausschließlich per GET. Der VPS bestätigte Version 28500837 aus dem archivierten Publisher-Beleg und wies die falsche SHA ab. Auf Code `f197e3493d7a0166f6d7f135fb7055c5b6d918a4` bestanden 23.657 Core-Assertions und 70 Preflights (CI 45909104364). Der Szenenleser erkannte alle drei Befunde im historischen Unity-XML.

- 2026-11-27 [crypt-woodland-armory]: Kryptenmaterial nach Tiefe, Startkrypta ohne Horizont, Gras und Bärenhöhlenwände an die private Kunstbank gebunden. Erkenntnis: öffentliche Projektion und private Modelle sind getrennt prüfbar. Evidence: Core 23664 auf Integrationsbasis 163647ab, VPS-PlayMode 2/2 auf dee256d3 mit lokalen Änderungen (XML SHA256 e18a0438f72b353f8aa65f76b72f01fa3c45146b9f63fb14b84b06020c5a8d5e), Asset-Abgleich 21+21 Waffen und 41 Clipdateien.

- 2026-11-30 [#111 · Kausalitätsabfragen] Der read-only Inspector prüft Camp-Receipts durch echtes Replay und exportiert beleggebundene Warum-/Abhängigkeitsabfragen. Erkenntnis: Dorns Entscheidung bei Tick 12.099 beweist keine Wirkung seines Berichts bei 12.100; Controllerkausalität und Unity-Anzeige bleiben UNVERIFIED. Evidence: echter CLI-RED/GREEN, 25.384 Core-Assertions, bytegleiche Zwillingswelten und unabhängige Topologieprüfung; [Abnahme und Beleggrenzen](docs/evidence/knowledge-graph111-20261130/acceptance.md).

- 2026-11-30 [#172 · Lern-Evidence] Passiven NPC-Export, eingefrorene Replay-Baselines und begrenzten URP-Buildschutz integriert. Erkenntnis: Treffer brauchen Zielbezug; getrennte Seeds garantieren keinen neuen Lerninhalt. Evidence: 25.442 Core-Assertions, 71 Preflights/78 Director-Tests; auf `38cf68e4` nativ 12 EditMode-/3 PlayMode-Fälle und kanonische ARM64-APK bestanden. [Abnahme und Beleggrenzen](docs/evidence/learning172-20261130/acceptance.md). Formale SDLC-Übergabe und Merge bleiben wegen des nicht erreichbaren ursprünglichen Ausführungsumfelds offen.
- 2026-12-01 [#174 · Shadow-Evaluation] Opt-in-Diagnose für Jäger und Dorf-NPCs integriert: reine Evaluate-Funktion auf dem eingefrorenen Frame, keine zweite Entscheidung, kein Save-/WorldHash-Einfluss. Erkenntnis: Die Infrastruktur ist korrekt zwillingsgeprüft, aber ohne admissiblen #173-Kandidaten und mit 256–327 % synthetischem p95-Overhead bleibt die Aktivierung NO-GO. Evidence: 25.676 Core-Assertions, 71 Preflights/78 Director-Tests, drei SHA-gebundene Benchmarkläufe; [Abnahme und Beleggrenzen](docs/evidence/shadow174-20261201/acceptance.md). Unity-/Gerätetest nicht ausgeführt.
- 2026-12-01 [#174 · Shadow-Optimierung] Punkt 1 und 2 integriert: Archetyp-/Regelkanonik einmalig gecacht, LINQ-Suche im Hysterese-Pfad ersetzt und bei identischer geordneter Regelliste ohne Baseline-Netz die Host-Utility-Prioritäten plus Kandidatennetz wiederverwendet; Punkt 3 (Netzpuffer/Recorder-Schlüssel) bewusst nicht angefasst. Erkenntnis: 100-Mind-p95 sinkt um ca. 37–40 %, die Shadow-Allokation um ca. 47 %, das 10-%-Gate bleibt aber mit ca. 96 % zusätzlich nötiger Zeitreduktion FAIL. Evidence: 25.682 Core-Assertions, sechs Fast-Path-Äquivalenz-/Abgrenzungstests, Mutanten-RED, drei SHA-gebundene Benchmarkläufe; [Abnahme und Grenzen](docs/evidence/shadow174-opt-20261201/acceptance.md). Aktivierung bleibt NO-GO.
- 2026-12-01 [#174 · Shadow-Rotation] Deterministische 3-von-100-Rotation im Harness getestet und das Performance-Gate für dieses Experiment auf 13 % angehoben; die historischen 10-%-Belege bleiben unverändert. Erkenntnis: 3/100 besteht das kombinierte Shadow-/Recorder-Gate in 5/5 Läufen (+4,83 % Shadow, +8,47 % Recorder, Guard; Companion +4,35 %/+8,43 %), während 4/100 am Recorder scheitert. Evidence: fünf SHA-gebundene 1.000-Sweep-Läufe, 3.000/3.000 Bewertungen je Lauf, keine Recorder-Fehler; [Abnahme](docs/evidence/shadow174-rotation-20261201/acceptance.md). Keine Produktions- oder Unity-Aktivierung.
- 2026-12-01 [#174 · Shadow-Aktivierung] Die 3-von-100-Rotation ist als deterministische Standard-Sampling-Policy des opt-in Shadow-Observers aktiviert: im regulären Kadenz wird jedes Mind einmal pro 33 ausgewerteten Entscheidungen erfasst, die Phase stammt aus FNV-1a und Controller-Intervall; Off-Cadence-Ereignisse können die Phase verschieben; `EveryTick` bleibt Fixture-Modus. Erkenntnis: Im 3-NPC-Dorf sinken die Shadow-Evaluierungen von 3.301 auf 99 (3,0 %, −97,0 %), World-Hash und Save-Bytes bleiben identisch; auf `257aea0e` besteht 3/100 das kombinierte 13-%-Gate in 3/3 Läufen für Guard und Companion, 4/100 scheitert am Recorder. Evidence: 25.988 Core-Assertions, 71 Preflights, 78 Director-Tests, drei SHA-gebundene Aktivierungs- und Gate-Läufe; [Abnahme und Grenzen](docs/evidence/shadow174-activation-20261201/acceptance.md). Kein Unity-/Gerätetest; Observer bleibt ohne admissiblen #173-Kandidaten opt-in.

- 2026-12-05 [issue94-authenticated-boundaries-20261205] Die bestehende Neural-Bridge bindet Image-Quellbytes, Discovery und Wiederholungen an ihren Kontext; SIGTERM wird nun auch beim Cleanup-Eintritt bis zur begrenzten Bereinigung vorgemerkt. Erkenntnis: Einzelne Docker-Pässe ersetzen keinen autorisierten Gesamtaufruf; die frühere Signal-Exception konnte das Aufräumen vor dessen erster Zeile abbrechen. Evidence: Reparatur `8f53e887`, zwei RED-Unterfälle, 18 Bridge-/Image-Tests und drei echte Docker-Abbruchfälle ohne Restcontainer/Notbereinigung; Integrations-CI `c9dd2589` mit 26.822 Core-, 73 Preflight-, 86 Director- und 46 Node-Prüfungen; Image/Chromium exakt auf `8f53e887` PASS. [Revisionsbindung und Grenzen](docs/evidence/ashen-broker94-20261205/verify-232-followup.md). Live-/Owner-Abnahme, formaler Abschluss und ursprünglicher DOCX-Writeback bleiben offen; kein Merge-/Produktionsabschluss, interne Betriebsbelege bleiben privat.

- 2026-12-09 [#183 · Serach-Integration] `SerachPersonHash` und `SerachFlameHash` als bedingte Sektionshashes ergänzt und in `ArenaSimulation.ComputeWorldHash()` nur bei vorhandener Sektion gemischt; alte Saves bleiben byte- und hashgleich. Neuer `SerachIntegrationTests` deckt Erstbegegnung, Questabschluss, Person/Flame, Save/Load, Dialog/Barks, Tod ohne Auferstehung und die fünf kanonischen FNV-Werte ab. Evidence: RED `FAIL serach-integration-the-person-state-joins-the-world-hash`, GREEN `ALL PASS: 32627` (Baseline 32551, +76), `ALL LOCAL GATES PASS`, `git diff --check` sauber; Wolfram- und Serena-Belege im Arbeitsverzeichnis; [PR #287](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/287). #183 bleibt für die native Unity-/PlayMode-Abnahme offen.

- 2026-12-09 [#277 · Glockenlaterne als Checkpoint] Schritt 2 umgesetzt: Die Save-Sektion `lantern` hält einen kanonischen Gebietszustand als `1,<mask>` (17 Gebiete, Maximalmaske 131071), erscheint erst nach dem ersten Entzünden und bleibt bei alten Saves byte- und hashgleich. Erster Gebrauch entzündet und setzt den Checkpoint; weitere Gebrauche rasten und füllen LP, Flasche und Cooldowns, normale Gegner (Kind 0/1) kehren an ihre Spawnposition zurück, Bosse/Bär/Rattler bleiben tot. `RestAtCheckpoint()` bleibt der Niederlage-Rastpfad; `ArenaRuntime` bindet `E` an der Laterne ein. Evidence: RED `FAIL lantern-first-use-lights-and-writes-the-canonical-section`, GREEN `ALL PASS: 32655` (Baseline 32627, +28), `ALL LOCAL GATES PASS`, `git diff --check` sauber, CI 6/6 mit neutralem CodeRabbit; [PR #288](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/288). Logbuch: Commit `9feeae38`, Entry-Blob `a33b2523`, SHA256 `7382b0a43f7fbbd057ecae49228b5a9728cd1620ac90786ffab35be294b0cb7f`. #277 bleibt offen für native Unity-/EditMode-/PlayMode-/APK-Abnahme, private Kunst, endgültige Positionen und die restlichen Schritte (Materialien, Sammeln, Upgrades, Brauen).

- 2026-12-09 [#204 · Welt-Hash Revision 2] PR #290 bindet jede vorhandene AC22-Sektion nach ordinaler Name/Wert-Reihenfolge an den Welt-Hash und mischt Revision 2 selbst ein; Welten ohne Sektionen behalten den goldenen Legacy-Hash. `BaseSaveString()` und `WorldHashSections()` verwenden denselben vollständigen Synchronisierungspfad. Evidence: Core `ALL PASS: 32670`, lokale Gates `ALL LOCAL GATES PASS`, Wolfram-/Serena-Gegenprobe ohne Fehler/Warnungen, Merge nach `main` auf `0a7c3546`; native Unity-/PlayMode-/APK-Abnahme und weitere #204-Pakete bleiben offen. Logbuch-Commit `4b7de34b`, Entry-Blob `5ca4854e`, SHA256 `73fd8b1be6184ef4e657feabc96d0a6a96ee51cbb01863eb38bfe42bea6a29ff`.

- 2026-12-09 [#188 · Bonus-Ebene nativ] Neuer PlayMode-Test `BonusFloorFourShowsTheEmberWardenHisPedestalAndTheWayBack` betritt die Krypta über den echten Siegelweg, bereitet einen Bonuslauf wie `BonusFloorTests.Third(true)` vor und prüft im laufenden Unity-Editor: sichtbaren Abstieg nach dem Rattler, Ebene IV aus ihrer eigenen Seed-Karte, lebenden Glutwächter, Sockel samt achtkantigem Einlass, Schlüssel öffnet die Nordhalle, Inschrift mit „Denn einst waren es vier.“, Speichern/Laden auf Ebene IV und den Rückweg zu Ebene III ohne neuen Rattler. Ein früherer Lauf scheiterte, weil der Test den Helden ohne Schlüssel in die Nordhalle teleportierte; der Leser verwirft das zu Recht (#223), main brauchte keinen Fix. Evidence: nativ grün (1/1, 31 s) im Haupteditor; Wolfram-Geometrie (Tor z 6,0–10,0 m, Held in Hallenzelle (0,5), 1,5 m ≤ 2,4 m Reichweite).

- 2026-12-10 [Play 1.0.3 · veröffentlicht] Main `52ccf7b8` (PR #295) als Ashen Crypt 1.0.3, Versionscode 29681335, in den Play-Tracks intern und Alpha; Produktion und Beta leer. Immergrün (Karte und Kunst) ist nicht im Bundle, das Schild sagt „Bald geöffnet“. Store-Eintrag de/en mit 8 Bildern committet (bei Google in Prüfung). Erkenntnis: Unity teilt die gewachsene Wildwood-Szene in `level2.split0..2`; die Release-Prüfung setzt die Teile jetzt in Reihenfolge zusammen (Generator-Test `release-verify-joins-split-scene-data` rot → grün). Evidence: AAB 981.178.442 Byte, SHA-256 `82378442…e143e9`, arm64/IL2CPP, targetSdk 36; verify exit 0 (drei Szenen, Herrenhaus-Merkmal); Rücklese nach beiden Commits mit neuer authentifizierter Bearbeitung. Nicht geprüft: Leistung auf dem Gerät.

- 2026-12-14 [#337 · Fehlerbericht teilen] `Fehlerbericht` (Runtime, reines C#) hält die letzten 50 Fehler/Ausnahmen/Asserts (Wiederholung zählt hoch, Datei `fehlerbericht.jsonl` atomar ersetzt, threadsicher); `ArenaRuntime` greift `Application.logMessageReceivedThreaded` ab Awake ab. OPTIONEN › Kamera und Steuerung: Zeile „FEHLERBERICHT · n gespeichert“ mit TEILEN (Android-Teilen-Menü, Text), KOPIEREN, LÖSCHEN. Bericht: Version, Build-Stempel (`ARE/BuildStamp`, von `ArpgBuildTools` aus `ARE_BUILD_SOURCE` und versionCode, nach dem Build wieder gelöscht), Gerät, Gebiet, Akt, Welt-Hash, Neuro-Wächter; nie Spielstand. RED: PlayMode `AnErrorInTheGameCanBeSharedAndClearedFromTheOptions` ohne Anschluss (Expected 1, was 0). GREEN nativ: EditMode Fehlerbericht 7/7, AndroidPlayBundle 7/7; PlayMode neu 1/1, Menu 3/3, MobileUi 10/10, ResourceLand 6/6; Core ALL PASS 32939. Nicht geprüft: Teilen auf dem Gerät.

- 2026-12-14 [#329 · Wegrand-Gegner im Grenzland] Ein Wegrand-Gegner der Aschestraße darf dem Helden ins Grenzland folgen (Karten geladen). Stand der Held dabei auf der Straße, schrieb das Spiel den einfachen AC22-Kontrollpunkt; dessen Sektion `wayside.v1` wurde beim Rücklesen ohne Grenzland geprüft und abgelehnt, die Runtime setzte `_storageFault` („readback failed; no further overwrites allowed“). Fix: `TryLoadSectionContainer` prüft die Wegrand-Positionen gegen `borderland ?? maps?.Borderland`. RED: `wayside-creature-in-the-borderland-reads-back-with-the-maps` (Position aus dem im Haupteditor aufgezeichneten Kontrollpunkt). GREEN: Core ALL PASS 32955. Gefunden im Haupteditor beim Bären-Test von PR #342.
- 2026-12-14 [Kapitel-Durchlauf · Kontrollpunkte nach Kampf und Rast] Owner-Auftrag: jedes Kapitel vom Start bis zum erreichbaren Endlevel prüfen. Vier neue Core-Tests spielen das Spiel mit den Befehlen der Runtime und prüfen nach jedem Schritt deren Regeln (Kontrollpunkt liest sich zurück, sonst „SPIELSTAND-PRÜFUNG FEHLGESCHLAGEN“; Held, Gegner, Personen auf begehbarem Boden; Beute erreichbar; Neustart nach Niederlage spielbar; gleicher Seed, gleiches Spiel): `ChapterSweepTests` (zufälliger Spieler, 12 Kapitelstarts, 17 Regeln), `PassageCrawlTests` (jeder Ausgang jedes erreichbaren Gebiets: 17 Gebiete, 32 Übergänge), `WalkthroughTests` (neues Spiel bis Rattler, Bärenhöhle und Aschenzoll, nur auf zu Fuß erreichbarem Boden), `KillCheckpointTests` (gezielte Fälle). Gefunden und behoben, jeweils RED zuerst: (1) Wegrand-Gegner auf Straße/Mühle erschlagen, bevor Jäger getroffen oder Kernfläche verlassen: `combat.health` kannte keine gefallenen Wegrand-Gegner (`wayside-kill-checkpoint-reads-back-and-resumes-road-with-the-game-maps`); Wegrand-Sektion wird jetzt vor dem Gesundheits-Kontrollpunkt gelesen. (2) Rast an der Glockenlaterne nach Kämpfen (`lantern-rest-after-kills-checkpoint-reads-back-crypt`). Owner-Entscheidung 14.12.: Rasten geht immer, Beute der zurückkehrenden Gegner verschwindet, sie können erneut droppen; Boss- und Truhenbeute bleibt liegen (`ClearLootOfReturningEnemies`). (3) Rast nach App-Neustart stellte Gegner am Kontrollpunkt-Ort statt am Platz wieder auf (`lantern-rest-after-reopen-returns-the-creatures-home-mill`, auch Krypta-Ebenen, Wald, Waldweg). (4) Rast nach Grenzland-Gang parkte die Regional-Pose (`checkpoint-follows-the-hero-after-a-rest-in-the-borderland-road`). (5) Wegrand-Gegner fällt knapp außerhalb der Kernfläche: Beute-Ort wurde nur gegen ±27 m geprüft (`drop-outside-the-square-checkpoint-reads-back-road`). (6) Rast auf einer passierten Ebene (Krypta unter der Mühle, Seitenhöhle): Leser verlangten jede passierte Ebene geräumt (`lantern-rest-on-a-passed-floor-checkpoint-reads-back-crypt-under-the-mill`); verlangt wird jetzt nur, dass nicht Zurückkehrendes (Art ≥ 2) gefallen bleibt. Runtime: Beute-Figuren werden nach der Rast neu aufgebaut, weil der Core die verbleibende Beute neu nummeriert (PlayMode `LanternRestTakesReturningEnemiesLootAwayAndShowsTheBossLootWhereItLies`). Core: ALL PASS 33303 (vorher 32955). Nicht geprüft: Gerät; Ressourcenland, Immergrün, Fjord und Dorfwirtschaft liegen außerhalb dieser Durchläufe.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3423b8ecb0d5b1ef437e8372a1687c3bac709d31e9f3f7a12424f410f3c95ca6 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5f1c50fa0d2982ec5d845c7bed6bb51c1aa332905bf217929c381131964bdfb4 -->

<!-- coderabbit-ai-generated-section:v1:910c8bb01d6972fcdb3c626283e937877b4dc08aec0d8c4c9231c07197ae29fc -->

- 2026-12-15 [Unity-CI] Als bestanden gemeldete NUnit-Tests mit den Skip-Labels Ignored oder Explicit werden abgewiesen. Assert.Pass bleibt mit Begründung gültig. Vier Gegenproben waren vorher rot; der lizenzierte Referenzlauf 49536499331 bleibt gültig.

- 2026-12-15 [Unity-CI] NUnit-Einträge ohne Testkennung zählen nicht mehr zum PlayMode-Ergebnis. Acht Gegenproben scheiterten vor dem Fix; 137 Preflights und der Replay von Run 49589074152 bestätigen die Korrektur.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI] Integriert #387: NUnit-Läufe mit bestandenen Tests und explizit nicht ausführbarem Status werden abgewiesen. Sechs Gegenproben rot → grün, 140 Preflights bestanden, ein bestehender Skip; lizenzierter Artefakt-Replay 49604530850 auf beiden GameCI-Pfaden gültig.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-15 [Unity-CI · #312] Der Szenenbericht weist bestandene NUnit-Läufe und Suites mit Skip-Labels ab. Acht Gegenproben rot → grün, 155 Preflights bestanden, ein bestehender Skip; Referenzbericht bytegleich.

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht akzeptiert NUnit-Ergebnisse nur unter dem Lauf oder einer Suite. Drei Gegenproben rot → grün, 156 Preflights bestanden, ein bestehender Skip; lizenzierter Referenzbericht bytegleich.

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht weist von null abweichende und ungültige NUnit-Zähler für fehlgeschlagene oder ergebnislose Tests zurück. Acht Gegenproben rot → grün, 157 Preflights bestanden, ein bestehender Skip; der lizenzierte Referenzbericht bleibt bytegleich.

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht weist übersprungene NUnit-Läufe und Suites mit bestandenen Tests ohne passenden Skip-Nachweis ab. Vier Gegenproben rot → grün, 164 Preflights bestanden, ein bestehender Skip; lizenzierter Referenzbericht bytegleich.
<!-- coderabbit-ai-generated:v1 -->

- 2026-12-16 [#312 · NUnit-Fehlerlabels] PlayMode-Validator und Szenenbericht weisen `Error`, `Cancelled` und `Invalid` auch bei grünen Ergebnisfeldern ab. Auf Basis `fa65ac03` waren 36 Gegenproben rot; Referenzlauf 49705022366 bleibt gültig (286 PASS, 126 SKIP), Szenenbericht bytegleich.

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] PlayMode-Validator und Szenenbericht erkennen widersprüchliche NUnit-Skip-Labels und Ausführungszustände auch mit umgebenden Leerzeichen. 57 Gegenproben rot → grün; 168 Preflights bestanden, ein bestehender Skip; lizenzierter Referenzbericht aus Lauf 49714635859 bytegleich.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1d81221de4b048627a143464cd7873cee6e5feb37707cc6486ce1604e8b04228 -->

- 2026-12-16 [Unity-CI · #312] Der PlayMode-Prüfer erkennt Batchmode-Abbrüche mit Leerzeichen oder Tab vor dem Doppelpunkt. Vier zuvor falsch akzeptierte Fälle sind abgedeckt. Preflight: 171 bestanden, ein bestehender Skip. Der lizenzierte Lauf 49737344593 bleibt auf beiden GameCI-Pfaden gültig.

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:53a8e3c22cef793d4eafa8025d6735ebc9f93cc3cf3abed41e9a773b68872442 -->

## 2026-12-16 – Vollnamenkonflikte im Szenennachweis (#312)

- 2026-12-16 [#312 · Unity-CI] Der Szenenbericht erkennt einen fremden NUnit-Fixture-Namen auch dann, wenn qualifizierte Fixture-Namen fehlen. Zwei Gegenproben waren auf der Basis rot. 177 Python-Preflights bestanden, ein bestehender Skip; Referenzlauf 49694341176 unverändert (zwei Szenenprüfungen bestanden, acht ungeprüft).

<!-- /coderabbit-ai-generated:v1 -->

- Auf Basis `ec0f8ff9d7d07da3a64bf21d5d14f9956f58d85c` haben zwei NUnit-Gegenproben mit falscher Klasse oder Methode und umgebendem Leerraum im vollständigen Namen den Szenenbericht fälschlich bestanden. Die Konfliktsuche erkennt nun beide Varianten. Die Zuordnung gültiger Szenentests bleibt exakt. 172 Preflights bestanden, ein bestehender Skip; statischer Unity-/Android-Vertrag bestanden.
- Der lizenzierte Referenzlauf [49743849445](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/49743849445) ergibt denselben Szenenbericht (zwei bestanden, acht ungeprüft). Der lokale Director verwies auf Tests & Debugging. Externe Beratung, Gerätetest und Rückschreibung ins nicht verfügbare Original-DOCX stehen aus.


<!-- coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht lehnt erwartete NUnit-Kurznamen in der richtigen Testklasse mit falscher oder fehlender Methode ab. Drei zuvor fälschlich grüne Gegenproben sind abgedeckt; 174 Preflights bestanden, ein bestehender Skip. Der Referenzbericht aus Lauf 49743849445 bleibt bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:21c6d4b9c02e7b429d872e229298c18e5f660166f5e628fbf777acfba40e7c05 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht erkennt widersprüchliche NUnit-Klassen und Methoden auch bei umgebendem Leerraum. Drei Regressionen rot → grün, gleichnamige Tests anderer Klassen bleiben gültig; der lizenzierte Referenzbericht aus Lauf 49743849445 blieb bytegleich.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:86d8dee1a943ca48aa8b277fc4f68746bc2a6e2a8530a4de6b34983fbcea9d82 -->

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht weist einen Szenentest mit widersprüchlicher NUnit-TestFixture zurück. Drei zuvor falsch grüne Gegenproben sind grün; der lizenzierte Referenzbericht blieb bytegleich.

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht erkennt einen widersprüchlichen zweiten Testeintrag anhand seiner umschließenden NUnit-TestFixture. Zwei zuvor falsch grüne Fälle werden abgelehnt; fremde Fixtures und der lizenzierte Referenzbericht bleiben unverändert.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->
- 2026-12-16 [Kampf, Weg A · Review-Nacharbeiten zu #419] Vier CodeRabbit-Funde übernommen: Ein Gegner, der im Liegen stirbt, fällt aus seiner eigenen Lage statt in der 80°-Kipplage zu erstarren (`UndoStancePose` vor dem Tod). Ein taumelnder oder liegender Gegner zeigt keinen Schlag, obwohl seine Pause neu beginnt (`EnemyClipPresentation`). `ResetCombatFeel` vergisst die Standposen eines alten Laufs. Ein Kommentar am Welt-Hash erklärt, warum die ungespeicherte Standfestigkeit nicht hineinzählt. Zwei Codex-Funde begründet abgelehnt. Core: „nach der Pause ist die Standfestigkeit wieder ganz“, ALL PASS 33353. Nativ `AStaggeringFigureShowsNoBlowAndAFallenOneDiesFromItsOwnPose`: auf main rot mit allen drei Fehlern, mit Fixes grün (103 s); `BrokenStanceReels…` grün. Testfalle: Ein Sprung der Abklingzeit im Testaufbau löst selbst einen Schlag aus, und ein Übergang erscheint im Animator erst nach dessen nächstem Update. Darum wartet der Test vier Bilder und prüft, dass er sauber beginnt.
- 2026-12-16 [Open Beta · Chaos-Test für Spielstände] `SaveChaosTests` (aufgerufen am Ende von `ChapterSweepTests.Run`) nimmt echte Spielstände aller 12 Kapitelstarts, die der Kapitel-Durchlauf erreicht, und beschädigt sie absichtlich: tief in einem Feld der verschachtelten Datensätze (auch in Base64-Abschnitten) mit neu berechneten Prüfsummen, damit die Parser den Schaden sehen, und roh ohne neue Prüfsummen (abschneiden, Zeichen tauschen, auffüllen). Regeln: Laden wirft nie, ein angenommener Stand schreibt, liest sich zurück, öffnet und spielt 40 Ticks ohne Ausnahme. Ergebnis heute: 36 Spielstände, 423 tiefe und 216 rohe Schäden, 21 angenommen, alle spielbar; kein Fehler gefunden (der Test war nie rot, er sichert den Stand). Neu: `ASHEN_SWEEP_SOAK=n` spielt im Kapitel-Durchlauf n zusätzliche Seeds für einen Dauerlauf vor Releases (Standard 0, CI bleibt schnell). Core ALL PASS 33356.
- 2026-12-16 [Test · Dorf-Questfluss] `VillageGreetingAskingAndRationsBehaveLikeTheShownObjective` lief am 14.12. nativ in 57 s und jetzt in 697 bis 779 s in die Zeitgrenze von 180 s. Die Profilmessung zeigte: Die erste Ration kam 8 s vor dem Ende, der Stillstand lag in den wenigen gerenderten Frames davor (rund 90 s pro Frame). Ursache ist die #309-Falle: Der Test versetzt den Helden über Core-Schritte ohne Frames, die Kamera gleitet hinterher durch die Kulisse, und der Software-Renderer des VPS braucht dafür Minuten. `RunFrames` setzt die Kamera jetzt nach dem ersten Frame mit `SnapToTarget` auf ihren Ruheplatz und loggt die Dauer (`QUEST_FRAMES`); Zeitgrenze 600 s wie die übrigen Szenen-Tests. Kein Spielfehler (Spieler gehen, statt zu springen).
<!-- /coderabbit-ai-generated:v1 -->- 2026-12-16 [Open Beta · Circuit Breaker pro Frame-Schritt] Unity bricht ein `Update` bei der ersten Ausnahme ab: Ein Anzeige-Schritt, der in jedem Frame wirft, hielt bisher alle späteren Schritte an (Held, Kamera, HUD und Menü standen, der Core lief weiter), und die Ausnahme wurde in jedem Frame geloggt. `FrameStepBreaker.cs` sichert jeden Schritt von `ArenaRuntime.Update` einzeln ab (Wächter, Eingabe, Simulation, Straße, Begleiter, Ermittlung, Rattler, Dorfwirtschaft, Anzeige, Weltziele, Kamera, Serach ×3, HUD, Menü): erster Fehler einer Serie geloggt (also im Fehlerbericht), nach 3 Fehl-Frames 2 s Ruhe, dann neuer Versuch; ruht die Simulation, steht die Welt still. Test `ABrokenPresenterDoesNotFreezeTheHeroOrTheCamera` (Straße ohne Schlag-Warnmarke): rot auf main in der Unity-CI, grün mit dem Fix.
- 2026-12-16 [Open Beta · Render-Auflösung der 3D-Welt] Owner-Option A vom 15.12., entschieden unter seiner Vollmacht für die Open Beta: Auf Android wird die 3D-Welt mit höchstens den Pixeln des Zielgeräts Galaxy Tab A9 (1340 × 800) gezeichnet und gestreckt (`ArenaRuntime.WorldRenderScaleFor`, gesetzt in `ApplyAndroidHints` über `UniversalRenderPipelineAsset.renderScale`); HUD und Menüs bleiben scharf. 1340 × 800 bleibt bei 1, 2944 × 1840 (sein neues Tablet, Helio G99) bekommt 0,445 (1310 × 819), 2400 × 1080 bekommt 0,643; Untergrenze 0,4. Werte mit Wolfram nachgerechnet. Im Editor ändert sich nichts. Test `WorldRenderScaleTests` (rot auf main, grün mit der Regel). Auf einem Gerät nicht gemessen.
- 2026-12-16 [Open Beta · Speicherwarnung von Android] `ArenaRuntime` meldet sich bei `Application.lowMemory` an (abgemeldet in `OnDestroy`): Bei der Warnung wird der Fortschritt sofort gespeichert und ungenutzte Assets werden freigegeben (`OnLowMemory`, Zähler `LowMemoryWarnings`). Vorher reagierte das Spiel nicht, gespeichert wurde nur beim Pausieren und Beenden. Test `ALowMemoryWarningKeepsTheProgress`: rot auf main, grün mit dem Fix.
- 2026-12-16 [Open Beta · Review-Nacharbeiten zu #432] Codex: Der Wildwood-Pfad (`PollResourceLand`, der dort den ganzen Frame macht) hat einen eigenen Breaker-Schritt; ruht er, steht das Wildwood still, und der Arena-Pfad läuft nie an seiner Stelle. Ein scheiternder oder ruhender Eingabe-Schritt setzt die Bewegung auf null (`HaltMoveInput`), statt die letzte Richtung weiterlaufen zu lassen (Test `ABrokenInputStepStopsTheHero`, rot: Richtung blieb Ost). Auf Android folgt die Render-Skala einem veränderten Fenster (Splitscreen, `WorldScaleIsStale`). CodeRabbit: Der Breaker-Test verlangt jetzt auch, dass der erste Fehler geloggt wird.
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:9a5330e2a3e9a4fd3960987ccd28aea70a2a768c67e01709041c1bc823ed3fb8 -->

- 2026-12-16 [Test · Breaker-Loggrenze] Der native Rundgang loggte im Breaker-Test 10 Fehler in 1,5 s Spielzeit statt höchstens 2: Die Ruhepause des Breakers misst echte Zeit, und auf dem langsamen VPS passen mehrere Serien in das Fenster. Richtig ist das Verhalten (ein Log pro Serie); der Test prüft jetzt genau das: Logs ≤ Auslösungen + 1, Logs < Frames, mindestens ein Log.

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht erkennt eine widersprüchliche NUnit-TestFixture auch bei Leerraum im Typ. Die Regression war auf der Basis rot und ist mit dem Fix grün; der lizenzierte Referenzbericht blieb bytegleich.

<!-- /coderabbit-ai-generated:v1 -->
- 2026-12-16 [Test · Hcap-Zeitgrenze] `HcapAdditionalWeaponFamiliesFollowFourAcceptedPrimaryStrikes` (vier Waffenfamilien mit je vier Schlägen) brauchte nativ 358,9 s und 363 s gegen eine eigene Grenze von 360 s; die Dauer kommt vom software-gerenderten VPS, nicht vom Spiel. Grenze 600 s wie die übrigen Szenen-Tests.


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ba20edefb85f4cecc45a6bcc30e9e808a1eca5147c64d94b0bcbbc1493411819 -->

- 2026-12-16 [Unity-CI · #312] Der NUnit-Szenenbericht lehnt XML-Namensräume bei Ergebnis- und Identitätsattributen ab. Drei Gegenproben rot → grün, 182 Preflights bestanden, ein bestehender Skip; lizenzierter Referenzbericht bytegleich.

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:858f65756b230ef1070f20b7e0a89baa7fc44d2032705adc22c9e83b4fa25d23 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3f53f278534a5076cc10f2babe8b5029f8c12be74eed53e763da07c25cd45244 -->

- 2026-12-16 [Unity-CI · #312] Der PlayMode-Prüfer erkennt Unity-Fehlercodes auch nach Tabs oder mehreren Leerzeichen. Vier Gegenproben rot → grün; lizenzierter Referenzlauf 49743849445 weiterhin gültig (287 bestanden, 127 übersprungen).

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Als übersprungen gemeldete NUnit-Suiten mit `NotRunnable` gelten jetzt in beiden PlayMode-Auswertungen als ungültig. Neue Gegenproben rot → grün; der lizenzierte Referenzbericht blieb bytegleich.

<!-- /coderabbit-ai-generated:v1 -->
- 2026-12-16 [Kampf · Tempo langsam und schwer, Revision 8] Owner 16.12.: „Der Kampf kann ruhig etwas gemütlicher werden … langsam muss nicht bedeuten, dass da keine Kraft und Wucht drinsteckt.“ Die Wucht liegt im Ausholen (`CombatV2Rules`): Held waffenlos 3/1/4, Dolch 2/1/3, Schwert 3/1/4, Streitkolben zweihändig 7/1/6 (Ausholen/Treffer/Erholung in Ticks); Wuchtschlag = Ausholen + 2 + Ausholen/3, Erholung + 2. Gegner holen länger aus und stehen länger: Ghul 7/16, Ritter 8/17, Krypta-Boss 11/18, Schütze 8/21, Elite 10/19, Grunzer 7/16, Schildträger 8/17. Ausweichrolle 1/3/5 bei 260 mm/Tick (2,34 m in 9 Ticks). Während eines Schlags, Wuchtschlags oder Ruin erholt sich die Ausdauer nicht. Laufgeschwindigkeit bleibt. `Revision` 8; Speicherleser angepasst (`LongestSavedCooldownFor`, Begleiter-Markierung, Wildwood-Grenzen), alte Spielstände laden weiter. Matrix: Jede Waffe kann jeden Gegner außer dem Krypta-Boss nach dem Taumeln niederwerfen; den Boss nur Speer, Stab, Bogen und Zweihandschwert. Core ALL PASS 33628; fünf PlayMode-Tests mit alten Zeiten umgestellt (Zweck je Test erhalten). Rüstungsgewicht und Gegnerschaden ×1,25 nicht gebaut.
- 2026-12-16 [Kampf · Tempo-Review #433, Wildwood] Codex: Die Wildwood-Rolle bewegt sich nur in ihren drei Ausweich-Ticks und wäre mit 260 mm/Tick von 1,05 m auf 0,78 m geschrumpft; sie behält ihre eigene Geschwindigkeit `WildwoodRollSpeedMmPerTick` 350 (1,05 m). Im Wildwood kommt wie im Dorf keine Ausdauer zurück, solange ein Schlag läuft. Beide Prüfungen laufen nur mit dem privaten Layout `Resources/ARE/ResourceLand/Wildwood.bytes` (gitignored): rot, dann grün; mit Layout Core ALL PASS 33807 (ohne Layout werden die echten Wildwood-Kämpfe übersprungen).
- 2026-12-16 [Kampf · Tempo #433: Zweihand-Ausdauer und Testbots] Unter der Open-Beta-Vollmacht Option A: Zweihand-Schläge kosten 24 Ausdauer (Wuchtschlag 36), eine volle Leiste trägt die Vier-Schlag-Kette (Wolfram: 4 × 24 = 96). Die übrigen nativen Fehler lagen an Testbots, die beim ersten Warn-Tick rollten: Die Rolle (2,34 m in 9 Ticks) ist kürzer als die Hiebe von Tiefscharrer (2,6 m, 10 Ticks Ausholen) und Bär (2,4 m, 8 Ticks). Spät rollen und nur schlagen, was vor dem nächsten Hieb endet, gewinnt mit jeder Waffe; Core-Nachweis `RattlerTempoTests` (rattler-tempo-*, bear-tempo-*). Rev 8 speichert Wildwood-Kämpfe als `wildwood-watch.v2`. Nativ grün: Hcap 8/8, Kampf 13/13, Rattler 4/4, Tiefscharrer, Bärenrettung, HeroBreathes, Wildwood-Nachtfarm. Core 33815.
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:36ffdee0a03fb4e02d69874e3e2c30b981bcfa9aa0de3807c4f20455130e8eb1 -->

- 2026-12-16 [Kampf · Tempo-Testbots: Ausdauer für die Rolle] Review #433 (CodeRabbit): Die Bots für Tiefscharrer und Bär prüften beim Schlag nur das Zeitfenster. Ein Zweihänder-Schlag konnte die Ausdauer unter die Rollkosten drücken, und während eines Schlags kommt keine Ausdauer zurück. Jetzt verlangen alle fünf Bots (Core `RattlerTempoTests`, `AshWorksJourney`, `RattlerRuntimeTests`, Bärenrettung) nach dem Schlag mindestens `DodgeStaminaCost`. Rot: `rattler-tempo-the-late-bot-never-strikes-itself-out-of-a-roll-sword-2h` (3 Schläge ohne Rollreserve). Grün: Core 33823; mit Zweihändern gewinnt der Bot den Tiefscharrer jetzt ohne Treffer.

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht bestimmt die nächste NUnit-Fixture einmal pro Teilbaum. Historischer und synthetischer Bericht blieben bytegleich; der synthetische Stresstest lief im Median in 0,239 statt 0,851 Sekunden.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der PlayMode-Validator sammelt NUnit-Ergebnisknoten bei der Strukturprüfung und nutzt sie für die folgenden Prüfungen. Referenzlauf 49818374474: auf beiden GameCI-Pfaden weiterhin 294 bestanden und 128 übersprungen, Ausgabe bytegleich.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1da4cd6b899b1078a0f391be8f565f15d0ae89c058a665a21470a74367b46311 -->

- 2026-12-16 [Release-Übergabe · #450] Den Logbuchnachtrag konfliktfrei auf main übernommen. Git-Historie, Rendercode und Testprotokoll #430 bestätigen die Korrekturen zu Merge, Pixelbudget und 639 Mutationen; die Rückschreibung ins Original-DOCX bleibt offen. Den im CI-Audit reproduzierten Vite-Befund behebt der Pin auf 8.1.7; der erneute Audit meldet null Funde.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:927a861ad4b30ed2b17777adf05bc0fa8f6e49170122cc0dd9907fa83fa00031 -->

- 2026-12-16 [Unity-CI · #312] Der PlayMode-Validator erkennt Unity-Exitcodes mit Pluszeichen auch neben einer Erfolgsmeldung. Vier Gegenproben rot → grün; der lizenzierte Referenzlauf 49818374474 bleibt mit 294 bestandenen und 128 übersprungenen Tests unverändert.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3e4a1192be2ef088182f95ab8d0b39b432d1880742dc4dfa7523cd08522b3fd5 -->

- 2026-12-16 [MobileUi-Testisolation · #454] Ein Regional-Spielstand beeinflusste den Inventartest. Die erste Integration bestand den lizenzierten Lauf 49914974049 (294 bestanden, 128 übersprungen); der PR-Review fand ein Verlustrisiko bei Prozessabbruch. Die Fixture verwendet nun einen eigenen temporären Slot; ein zusätzlicher PlayMode-Test prüft den echten Schreibpfad.

<!-- /coderabbit-ai-generated:v1 -->


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0e6aa87454860fc0dcf7c4a92f0491d8db340602427ef9c0afa32da0ee1eab01 -->

- 2026-12-16 [Unity-CI · #312] Fix aus #453 auf aktuellem main integriert: Als übersprungen gemeldete NUnit-Fälle mit `NotRunnable` werden abgelehnt. Beide Validatorpfade rot → grün; 187 Preflights bestanden, ein bestehender Skip. Der lizenzierte Referenzlauf 49917023647 bleibt unverändert bewertet.

- 2026-12-16 [Unity-CI · #312] Der Szenenbericht sammelt NUnit-Knoten bei der Strukturprüfung und verwendet sie für die Auswertung erneut. 49 Szenentests bestanden; der lizenzierte Referenzbericht ist bytegleich.
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:7ce600a8c6117fb89c96af28410ad7a4370d0d5e8e6c7727dea93e040de83773 -->


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4b2869ba86ab734b832758d118d175e46ab55f0ab72d0fad952b7a88bf092852 -->

- 2026-12-16 [Unity-CI · #312] Der NUnit-Szenenbericht zählt Gesamtfälle, bestandene und übersprungene Fälle direkt. Referenzbericht und synthetischer Bericht sind bytegleich; im Test mit 20.000 zusätzlichen Suiten sank die mediane CPU-Zeit von 0,696 auf 0,618 s.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-16 [Unity-CI · #312] Der PlayMode-Validator weist einen Exitcode ungleich null auch bei direkt folgendem Logtext zurück. Regression auf beiden GameCI-Pfaden rot → grün; Referenzlauf unverändert.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:e50bafec75a710017e604140839196bc32ab2ffff13e1d6ef97384196d47cc80 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator überspringt die Erkennung von Abschluss- und Abbruchmarkern bei gewöhnlichen Logzeilen. Im lizenzierten Referenzartefakt 49934571787 sank die mediane CPU-Zeit des Validators von 17,1 auf 12,3 ms; beide GameCI-Ausgaben blieben bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ab7d57d3e7a19ff2fb247f147e7f3173062d05d583e3260a3988dfffd34126cf -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator sucht NUnit-XML und Unity-Log in einem Verzeichnisdurchlauf. Der lizenzierte Referenzbericht und die Diagnosen für doppelte Dateien blieben unverändert; mit 500 zusätzlichen Verzeichnissen sank die mediane CPU-Zeit von 46,6 auf 30,6 ms.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0d68fb780f997ad025ac79e8862debf40a354b5b4e3ce283028ff662bd05f268 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator lehnt unvollständige Verzeichnissuchen ab. Auf beiden GameCI-Pfaden ist der Regressionstest grün; die Ausgaben des lizenzierten Referenzlaufs 49934571787 bleiben bytegleich.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:6d0fc477a0b4a263737e8f3611da3af050473b12350413fce2475fad29bb2cfb -->

- 2026-12-17 [Unity-CI · #312] Die Szenenauswertung lehnt unvollständige Artefaktsuchen ab. Der Regressionstest war rot und ist mit dem Fix grün; der lizenzierte Referenzbericht 49934571787 bleibt bytegleich.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5aef9259b7543c63c217c6cbe0e2270dacfa78ae59a87b0016e1947c80886aea -->

- 2026-12-17 [Unity-CI · #312] Der Szenenbericht lehnt übersprungene NUnit-Fälle mit `NotRunnable` ab. Beide Gegenproben waren rot und sind jetzt grün; Referenzlauf 49934571787 bleibt bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Prüfer wertet Exitcodes ohne Ganzzahlkonvertierung aus. Zwei Regressionen waren auf beiden GameCI-Pfaden rot und sind jetzt grün. Lizenzierter Referenzlauf 49961857248: unverändert 295 bestanden und 128 übersprungen.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ae20b152d17f784b63b2dad34f90c788110510cf017fcba5072c2d8095cf9b8b -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator prüft Namen erst bei fehlender NUnit-ID oder für Fehlerdiagnosen. 193 Preflights bestanden, ein bestehender Skip; beide Ausgaben des lizenzierten Referenzlaufs 49964909318 sind bytegleich.

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Prüfer liest einfache ASCII-Zähler ohne regulären Ausdruck. Beide GameCI-Ausgaben des Referenzlaufs 49964909318 sind bytegleich; 193 Preflights bestanden, ein bestehender Skip.

<!-- /coderabbit-ai-generated:v1 -->
- 2026-12-17 [Prozess · Evidenz-Logbuch] Owner: Das Evidenz-Logbuch ist das private Repository `OuroborosCollective/evidenz-logbuch`. Die Google-Drive-DOCX `Ashen_Crypt_Evidenz_Logbuch.docx` ist abgeschafft. AGENTS.md Zeile 6 nannte noch die DOCX, deshalb verlangten Reviews (Codex P1 an #446 und #454) einen Nachtrag dort. Die Zeile verweist jetzt auf das Repository.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:afe2f5496289f970dd6f3fc37e1d007125a7c03408fa61edee81f7c23ee420cc -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:9ac4484d889f4ce141c3ac08cb3aeee1d887b0cd18530ac89635c3694c67eb68 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Prüfer entfernt nachgestellten Leerraum nur bei möglichen Unity-Statuszeilen. Referenzlauf 49964909318: beide Ausgaben unverändert; 193 Preflights bestanden, ein bestehender Skip.

- 2026-12-17 [Prozess · Evidenz-Logbuch · #469] Auf Basis `f16eb715` auf das private Evidenz-Repository umgestellt; die frühere DOCX-Anweisung ist historisch. Git meldete Konflikte in beiden Protokollen; die bestehenden Einträge bleiben erhalten. Der private Logbuchzugriff lieferte HTTP 403. [Übergabe](docs/evidence/quality-sky-20261116/logbook-handoff.md#aktuelles-evidenz-logbuch-17122026).

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Die Szenenauswertung liest reine ASCII-Zähler ohne regulären Ausdruck. 8.382 Vergleichswerte und der Szenenbericht aus Unity-Referenzlauf 49976127012 bleiben unverändert.

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Die Szenenauswertung überspringt die Namensprüfung für NUnit-Fälle mit eigener ID. Der Bericht aus Referenzlauf 49976127012 bleibt bytegleich; 193 Preflights bestanden, ein bestehender Skip.
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a9dd1392e3d9000b1996bff6868ee96675ddba7aea5f466d4a9ba9b04101a835 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator zählt Passed/Skipped direkt. Beide Pfade des Referenzlaufs 49976127012 und 4.320 Gegenproben liefern dieselben Ergebnisse oder Diagnosen; 193 Preflights bestanden, ein bestehender Skip.

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator prüft bei NUnit-Testfällen nur vorhandene Fehlerlabel-Attribute. Beide GameCI-Pfade des Referenzlaufs 49976127012 bleiben bytegleich; 193 Preflights bestanden, ein bestehender Skip.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Der Szenenbericht weist einen vollständig übersprungenen NUnit-Lauf mit `NotRunnable` als fehlgeschlagen aus. Regression rot → grün; 194 Preflights bestanden (ein bestehender Skip). Referenzbericht 49976127012 bytegleich.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4dae2c1686ff3dd7849d5034cca395027ad4a2dce16c0a3e6ef2102a5eec15be -->

- 2026-12-17 [Unity-CI · #312] PlayMode-Prüfung und Szenenbericht verlangen reguläre Artefaktdateien. Fünf Gegenproben rot → grün; Referenzlauf 49976127012 unverändert.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f629f12fc8b1a865860008c38d351c094b785f213f7678f10f5812d5e15e38b4 -->

- 2026-12-17 [Unity-CI · #312] PlayMode-Prüfer und Szenenbericht lehnen verlinkte Versuchsordner ab. Zwei Regressionstests rot → grün; 199 Preflight-Tests, ein bestehender Skip. Referenzlauf 50003232765 liefert denselben Bericht.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:2bbebd2bafd9f8f7442d5494819ecba10329baa9fd512cd0321fc37ffdfc740e -->

- 2026-12-17 [Unity-CI · #312] Der Szenenbericht löst Diagnose-Namen nur bei Bedarf auf und überspringt fehlende Fehlerlabels bei bereits geprüften Testfällen. Referenzbericht bytegleich; synthetische 100.000 Zusatzfälle im Median 4,1 % schneller. Core: 33.652 Assertions; Preflight: 199 Tests, ein bestehender Skip.

- 2026-12-17 [Unity-CI · #312] Der Szenenbericht spart leere Fixture-Einträge und prüft Testidentitäten direkt. Lizenzierter Referenzbericht bytegleich; bei 100.000 Zusatzfällen sank die mediane CPU-Zeit um 12,7 %. 199 Preflights, ein bestehender Skip.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-17 [CI · Owner-Entscheidung A] Der Unity-PlayMode-Lauf (eine Lizenz, eine Warteschlange, Median 12 min) läuft nur noch, wenn ein PR das Unity-Projekt oder die Bewertung seines Ergebnisses ändern kann; Doku-, Core-Test-, Preflight-, Werkzeug- und andere Workflow-PRs überspringen ihn. Es entscheidet main's eigener Klassifizierer (`scripts/ci/unity_relevant.py`), ein Fehler der Einstufung startet Unity, geteilte Core-Fixtures starten Unity, ein durch neuen Push überholter Lauf (Kopf dreimal abgefragt, nur volle SHA) bricht vor der Lizenzaktivierung ab. Klassifizierer 11 Tests rot → grün, Vertrag 4 Tests rot → grün, Preflights grün.

- 2026-12-17 [Totenhain · Owner-Paket 1] Die Meshy-Stücke des Owners stehen im Totenhain: Friedhofstor am Hofeingang, Mausoleum am Westende des Prozessionswegs mit zwei Gargoyles, Engelsmonument neben dem Schrein am Nordende, die zwei Engelchen allein als Altarfigur in der Kinderkapelle, Grabgruppe, zerbrochenes Kreuz, je zwei gotische Gräber und Runengräber, drei Laternen (15 Stücke, Hof 1.494.019 Dreiecke). Öffentliche Grundrisse in `Tools/Art/aschenwacht/totenhain_ownerstuecke.csv`; `ossuary_grid.py` blockiert dieselben Zeilen in `CourtLayout.cs` (2.264 Zellen im Totenhain, keine im alten Hof), `OssuaryAuthoring.BuildOwnerPieces` stellt die privaten Prefabs auf. Hof-Dreiecksbudget auf Owner-Entscheidung 1,4 → 1,5 Mio. (Gerät ungemessen). Core rot → grün (`totenhain-owner-pieces-block-their-ground`).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:35ec5472cf9442d23705de8703980da0c55fbfa7e4efe247ea9e438e4edde49f -->

- 2026-12-17 [Kampf-Sound · Owner-Waffenpaket] Schwünge und Treffer klingen nach Waffengewicht und Ziel; Ausholen gegen den Helden hat eine eigene Stimme; Rolle, Ausweichen, Klingen- und Schildblock, Deckungsbruch (neuer Core-Zähler `GuardBreaks`, nur Darstellung), Taumeln und Sturz klingen je einmal. Nur Schläge auf den Helden und Kreaturen der aktuellen Region lösen aus. Clips privat (13 Schlüssel × 4), ohne sie gelten die alten Klänge. Core rot → grün (`combat-v2-a-blow-on-an-emptied-guard-counts-one-break`); PlayMode `AtmosphereCombatSoundTests` nativ rot 3/8 → grün 8/8; Kampf 21/21, Jäger 5/5; zwei Quellenzähler 12 → 13 (neue Ausholstimme) nativ grün; Gesamtlauf der Hauptklasse 238/253 mit nur den bekannten #345/#331.

- 2026-12-17 [Unity-CI · #312] Die Szenenauswertung sammelt NUnit-Fälle ohne nutzbare ID direkt bei der ID-Prüfung, damit die spätere Namensprüfung nur diese Fälle besucht. Lizenzierter Referenzbericht bytegleich; mit 100.000 zusätzlichen Fällen mit ID sank die mediane CPU-Zeit in zwölf Messpaaren um 4,7 %.

<!-- /coderabbit-ai-generated:v1 -->


- 2026-12-17 [Englische Menüs] Owner (Wunsch eines Testers): Menüs, Knöpfe, Hinweise und Optionen gibt es auf Englisch. `UiText` (deutscher Text = Schlüssel, `Resources/UiText.en.txt`, 332 Zeilen), Schalter LANGUAGE / SPRACHE in OPTIONEN → Kamera und Steuerung; das HUD baut sich beim Umschalten neu. Handy: Start nach Systemsprache (nicht Deutsch → Englisch), Wahl in PlayerPrefs `ashen.language`; Editor und Tests immer Deutsch, der Editor speichert die Wahl nie. Eigennamen bleiben deutsch; Story, Dialoge, Chronik und Meldungen aus dem Core bleiben vorerst deutsch. Tests: Preflight `test_ui_text_table.py` rot (fehlender Eintrag „Öffnen“) → grün 5/5, EditMode `UiTextTests` 4/4 nativ, PlayMode `TheOptionsSwitchMenusButtonsAndTheHudToEnglishAndBack` 1/1 nativ. Die englische Store-Seite war schon live.

- 2026-12-17 [Totenhain · Owner-Paket 2] Die Untoten des Owners stehen im Totenhain (Owner-Wahl „Neu im Totenhain“): drei Rostige Wiedergänger zwischen den Gräbern und der Skelettkrieger als Elite vor der Mausoleumstür. Core: `TotenhainWatchMember`/`TotenhainWatch` in `TotenhainMemorial.cs` (neben den Krypta-Kreaturen wie der Aschbeter, nicht in `Monsters`): sichten (8 m / Elite 5 m), folgen an der Leine (14 m), ausholen und schlagen nach Kampf-v2-Zeiten; Wiedergänger 380 LP/85 Schaden/180 EP/3 Münzen, Elite 1500/160/900/15 + garantierte Waffe einmal (Abschnitt `totenhain-watch.v1`, Beute-Id 91, im Gesundheits-Checkpoint als Quelle bekannt). Wiedergänger kehren beim Neuaufbau des Hofs und bei der Laternenrast zurück. Welt-Hash nur, sobald die Wache sich verändert hat (alte Hof-Spielstände behalten ihren). Balance mit Wolfram. Bandagierter mit Glockenschild verworfen (Owner). Core rot → grün (33833 → 33849, +16 mit drei Review-Fixes: garantierte Waffe ab Beute-Revision 2 lesbar, Ruinensturm trifft alle im Radius, Zielpunkt im Welt-Hash).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:81b3c36e049f8fde327e7a1f3af28d4075a5300d108582b996ff5220f2a3d675 -->

- 2026-12-17 [Unity-CI · #312] Die Szenenauswahl liest kurze NUnit-Namen erst, wenn sie für ein Ergebnis oder einen Konflikt relevant sind. Die allgemeine Identitätsprüfung liest sie bei Bedarf weiterhin. Die Preflights bestanden mit einem bestehenden Skip; der lizenzierte Referenzbericht blieb bytegleich.

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

- 2026-12-17 [#312 · Unity-CI] Der Szenenbericht überspringt die Zahlenprüfung für fehlende oder exakt als `0` gemeldete Fehler- und Inconclusive-Zähler. Im Unity-Referenzartefakt 49818374474 sinken die Aufrufe der Zahlenprüfung von 205 auf 123; der Szenenbericht bleibt bytegleich.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:86be5e7b0932640ead14bb2bd0d5a1a3018bf0ef88c8ee1541fc0fa9ae545fa9 -->

- 2026-12-17 [Unity-CI] Die Laufentscheidung liest Git-Pfade unverändert: drei Fehlentscheidungen rot → grün, fünf Git-Fälle korrekt; 219 Preflight-Tests bestanden, ein bestehender Skip.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ffc00c604240af2d6c372723bcca265db9348d5c9540bf3534ad41ca3b558697 -->

- 2026-12-17 [#312 · Unity-CI] Der PlayMode-Validator überspringt die Zahlenprüfung für fehlende oder exakt als `0` gemeldete Suite-Fehlerzähler. Am lizenzierten Referenzartefakt 49818374474: 205 → 125 Aufrufe, identische Ergebnisse auf beiden GameCI-Pfaden und 22 Gegenproben mit gleichen Entscheidungen.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5c2e54c59ceba1f56fd38bf5b10b4d6f5bcabaa53a96f015d81e6a17bd4936aa -->

- 2026-12-17 [#312 · Unity-CI] Der PlayMode-Validator vergleicht übliche NUnit-Suite-Zähler direkt mit den beobachteten Werten. Beim Referenzartefakt 49818374474 sinken die Zahlenprüfungen von 125 auf 5; beide GameCI-Pfade und 36 Gegenproben liefern dieselben Ergebnisse und Diagnosen.

- 2026-12-17 [#312 · Unity-CI] Der PlayMode-Validator erkennt Unity-Abbrüche mit direkt angehängtem Logtext. Beide GameCI-Pfade waren vorher rot; der Referenzlauf 49818374474 liefert weiter 294 bestandene Tests und 128 Skips.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c5811d6ff7c15dbfc53f9a3922f9397d82700b2f4ca8db0ba2c905f0825e478b -->

- 2026-12-17 [#312 · Unity-CI] Eine anonyme NUnit-Fixture übernimmt die bekannte Identität der äußeren Fixture. Der Regressionstest erkannte zuvor die falsche Freigabe; 222 Preflight-Tests bestanden bei einem vorhandenen Skip, und der lizenzierte Referenzbericht blieb bytegleich.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Die Szenenauswertung vergleicht übliche NUnit-Zähler direkt. Am lizenzierten Referenzlauf 50030630328 entfallen 126 Zahlenprüfungen; Bericht und Diagnosen bleiben beim Replay und bei 18 Gegenproben unverändert.

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Bei mehreren Git-Merge-Basen startet die Auswahl den Unity-Lauf. Ein echter Git-Test zeigte vor dem Fix eine falsche Überspring-Entscheidung; danach bestanden alle 14 Auswahltests.


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:625c74af58b920421ae56aa4dfe76bd3a6259f5fa741dc1a3599d1074d5ea1e0 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator liest Namen von NUnit-Läufen und -Suites erst bei einer Diagnose. Im lizenzierten Referenzartefakt 50030630328 entfallen pro Auswertung 43 Namensabfragen; beide GameCI-Pfade und 28 Gegenproben liefern dieselben Ergebnisse und Diagnosen.

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f903804e7f7da66a35dc702b74516f79a9e655b7eb34500e8c253005dfcd5257 -->

<!-- coderabbit-ai-generated-section:v1:36f8a3582bf0f7f3b4a25e013486cf5baf20acf66d9a2b733db59b3b92141a10 -->

- 2026-12-17 [Unity-CI · #312] Die Szenenauswertung liest NUnit-Zusammenfassungsnamen erst bei einem Fehler. Der lizenzierte Referenzbericht bleibt bytegleich; 54 Gegenproben liefern dieselben Entscheidungen und Diagnosen.

<!-- /coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator erkennt Fehler nach Unicode-Zeilentrennern. Die Regression reproduzierte zwölf falsch grüne Entscheidungen; 59 Validatortests bestanden und der Unity-Referenzbericht blieb unverändert.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:54652139ae5de545e04c8e890c89be4493890736530c030213760a0e9ce5b957 -->

- 2026-12-17 [Unity-CI · #312] Der Cleanup-Nachweis verlangt eine eigenständige Unity-Erfolgszeile mit normaler Einrückung. 16 Fälle mit eingebetteten Zeilentrennern waren rot und sind grün; der Unity-Referenzlauf 50030630328 liefert unverändert 302 bestandene Tests und 129 Skips.

- 2026-12-17 [Held · #503] Owner-Test 1.0.12/1.0.13 auf Tablet und Handy: bei Angriff, Block und Ausweichen starr und schwebend. Ursache: HcapHeroProjection legte Aufnahmen eines fremden Skeletts ohne Retargeting über die Humanoid-Clips und hob die Hüfte. Owner-Wahl C: Projektion aus (`HcapHeroProjection.Enabled`, Standard false), eigene Clips zeigen die Aktionen; Retargeting folgt erst nach Owner-Abnahme. RED 88 fremde Samples → GREEN; Regression Hcap 8/8 plus 4 HeroMotion-Tests grün; Bildvergleich aus der Spielkamera bestätigt. Dazu `Assets/link.xml` gegen das Engine-Stripping der Collider (Fehlerbericht 1.0.12: CreatePrimitive-Fehler bei jedem Start); EditMode-Test grün, im Build noch nicht geprüft.

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:bb0c79b5a1687b42155201438764142147ae3264be80df57efee47deb149e9c0 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator erkennt Unity-Fehler hinter der UTF-8-Dateimarkierung eines angehängten Logabschnitts. Der Regressionstest reproduzierte zwölf falsche Freigaben; der lizenzierte Referenzlauf 50030630328 behält beim Replay 302 bestandene Tests und 129 Skips.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1f1219928467f34c8646960d2680bdb7d89e8403bf3463247cb818a24686ad00 -->

- 2026-12-17 [Unity-CI · #312] Validator und Szenenbericht weisen NUnit-Assertions mit Failed, Error oder Inconclusive auch bei grünen Gesamtzahlen zurück. Neun Gegenproben wechselten von rot zu grün; Warning und der archivierte Unity-Bericht bleiben unverändert.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Beide NUnit-Auswertungen erkennen fehlgeschlagene Assertions auch außerhalb des üblichen XML-Containers. Neun Gegenproben wechselten von rot auf grün; der lizenzierte Referenzlauf 50030630328 und sein Szenenbericht bleiben unverändert.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-17 – Fehlende und ungültige NUnit-Assertion-Urteile (#312)

PlayMode-Validator und Szenennachweis akzeptieren bei expliziten Assertions nur `Passed` und `Warning`. Zwölf Gegenproben zeigten auf der Basis fälschlich grüne Ergebnisse. Der lizenzierte Referenzlauf 50030630328 bleibt im Replay unverändert (302 bestanden, 129 übersprungen); kein lokaler Unity- oder Gerätelauf.

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Klassifizierer erkennt jetzt Änderungen an Submodul-Revisionen unter `Assets/` auch bei Git-Einstellung `ignore=all`. Der Regressionstest war auf der Basis rot; alle 15 Klassifizierertests und der statische Unity-/Android-Vertrag bestanden.

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312 / #503] Der Szenenbericht verlangt den PlayMode-Test für die eigenen Angriffs-, Block- und Ausweichclips. Drei Regressionstestfälle waren auf der Basis rot. Im Replay von CI-Lauf 50167206752 erscheint der Test mit `Skipped` und dem Grund „Requires the private art EntryHero or Hero“; der Bericht bleibt unverifiziert.

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-17 [Unity-CI · #312] Der PlayMode-Validator erkennt Fehler hinter mehreren aufeinanderfolgenden UTF-8-Dateimarkierungen an Loggrenzen. 18 Gegenproben wechselten von rot auf grün; das archivierte Unity-Ergebnis blieb in beiden GameCI-Pfaden unverändert.

<!-- coderabbit-ai-generated:v1 -->

- 2026-12-18 [Play-Readback · #312] Der interne Play-Track bestätigt eine Version nur als exakten Eintrag in einer Liste. Drei fehlerhafte Antworten erzeugten zuvor einen positiven Nachweis; danach bestanden alle sieben Readback-Tests und der Preflight (249 Fälle, ein bestehender Skip).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – HTTP-Fehler im Play-Readback (#312)

- Der Play-Readback meldet den fehlgeschlagenen Schritt und den HTTP-Status ohne die Edit-URL. Zwei Gegenproben reproduzierten die Ausgabe der URL; danach waren alle 19 Readback-Tests grün.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Weiterleitungen im Play-Readback (#312)

- Der Play-Readback folgt keinen Weiterleitungen und verwendet nur Antworten mit HTTP-Status 2xx. Vier Gegenproben lieferten zuvor falsche Nachweise; alle 20 Readback-Tests sind grün.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Schlüsseltyp im Play-Readback (#312)

- Der Play-Readback prüft, ob der Signaturschlüssel ein JSON-String ist, bevor er Google Auth aufruft. Fünf Regressionen mit simuliertem Transport waren vorher rot; alle 42 Readback-Tests sind grün.


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:7a1ff5f580f4f7dcf6ab3476cb921e1054daba95a024a6219b76e807a6cc16ed -->

### 2026-12-18 – Teilantworten im Play-Readback (#312)

- HTTP 206 erzeugt weder für die Bundle-Liste noch für den Track einen Erfolgsbeleg. Beide Regressionen waren vorher rot; alle 43 Play-Readback-Tests sind grün.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:8f55a8613c1f64a9196cacd382f770d275b57f42926bd30af086933d216c9dc6 -->

### 2026-12-18 – Vollständiger HTTP-Abruf im Play-Readback (#312)

- Bundle und interner Track benötigen HTTP 200. Vier zuvor rote Fälle mit HTTP 201 bzw. 203 liefern jetzt keinen Erfolgsbeleg; alle 45 Readback-Tests bestehen mit simuliertem Transport.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – UTF-8 im Play-Readback (#312)

- Beschädigte UTF-8-Antworten können keinen Play-Nachweis mehr erzeugen. Beide Gegenproben wechselten von rot zu grün; 289 Preflight-Fälle (ein bestehender Skip) und der statische Unity-/Android-Vertrag wurden geprüft.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Einzelne Surrogatcodepunkte in archivierten Play-Belegen (#312)

- Basis `ec4bd2c1f3f8f0348060c35d56587572de2e660c`: Vier synthetische CLI-Fälle erzeugten zuvor trotz unpaariger Unicode-Surrogate einen Erfolgsbeleg. Jetzt werden Schlüssel und Textwerte einschließlich verschachtelter Listen geprüft. Gültige Surrogatpaare und alle bisher geprüften Dateikodierungen bleiben lesbar. 51 Play-Tests, 293 Preflight-Fälle (ein vorhandener Skip) und der statische Unity/Android-Vertrag geprüft. SHA-256: Skript `4003edc6cb17701d24b4ae8984a4e2153a6641e760467555821c5c5081dda606`, Tests `02e05205fd3355ff737d3fb7343bf168e260c6018ad2db44660bc04943133c8f`.
- Die lokalen Fachbereiche Android & Release, Tests & Debugging und Tools enthielten sich. Das private Evidenz-Logbuch antwortete mit HTTP 403; bei Zugriff diesen Nachtrag mit PR-, CI- und Merge-Beleg übernehmen. Kein Live-Play- oder Gerätetest.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3aa4bb7cf4f2abe8410ab22d5316dbc9e1756fb3b9f6669299fd4668a4b1fa58 -->

### 2026-12-18 – Ungültige Unicode-Zeichen in Play-Dienstkontodateien (#312)

- Der Play-Readback prüft JSON-Schlüssel und Textwerte der Dienstkontodatei vor der Authentifizierung. Zwei fehlerhafte Dateien lieferten mit simuliertem Transport zuvor einen Erfolgsbeleg; jetzt brechen sie ohne Anfrage ab. 53 Readback-Tests bestanden, einschließlich eines gültigen Unicode-Paars.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Commit-ID im PlayMode-Szenennachweis (#312)

- Fehlt `SOURCE_SHA` oder ist die Commit-ID ungültig, schreibt der Szenennachweis einen Fehlerbericht statt eines Erfolgsbelegs oder Tracebacks. Alle fünf Regressionen waren vor dem Fix rot; danach bestanden alle 61 Szenenprüfungen.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:91b8f9cd68dddc61c482f5041f218844e4676f8bc1d4fcdcfc9e956c72ac11f9 -->

### 2026-12-18 – Leere Pflichtbestandteile im Android-APK-Beleg (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:713d22a99383e395d410e2dc1410a163aa667f3024655ff2b98e3339ce891ab6 -->

- Der APK-Beleg verlangt ein nichtleeres Manifest, mindestens eine nichtleere DEX-Datei und beide nichtleeren arm64-Unity-Bibliotheken. Vier Fälle erzeugten zuvor einen Beleg; alle sechs Belegtests sind jetzt grün. Der lokale Director benannte Tests & Debugging sowie Android & Release. Unity, Signatur und Gerät bleiben ungeprüft.


<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-18 – APK-Eingabe beim Schreiben des Android-Belegs schützen (#312)

- Der Beleggenerator verweigert den Ausgabepfad, wenn er auf dieselbe Datei wie die Eingabe-APK zeigt. Alle drei Regressionen (direkter Pfad, Symlink, Hardlink) überschrieben vor dem Fix das ZIP-Fixture; danach bleiben dessen Bytes unverändert. Acht Belegtests und der statische Unity-/Android-Vertrag bestanden.

<!-- /coderabbit-ai-generated:v1 -->
<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Android-APK-Preflight prüft Pflichtdateien zuerst (#312)

- Fehlt eine Pflichtdatei, bricht der APK-Preflight vor dem Lesen der ZIP-Inhalte ab. Der Regressionstest war vor dem Fix rot; danach bestanden alle 21 Tests des Vertragsmoduls, einschließlich der CRC-Gegenprobe.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Android-APK-Beleg in einem Schritt veröffentlichen (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:719a82c53afa5e3cab6e0f82a5efaf1ef8b6aa92106c40c883aa05313cf36077 -->

- Ein erst nach der APK-Prüfung angelegter Symlink ließ den Generator die APK überschreiben. Der fertige JSON-Beleg ersetzt jetzt den Zielpfad in einem Schritt. Der zuvor rote Regressionstest und alle 22 Vertragstests bestanden.

### 2026-12-18 – Primäre DEX im Android-APK-Beleg (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:fd7e81c59dca108b449b1d468726461acfcfe9d556a39d91cf17536e22033989 -->

- Die Strukturprüfung verlangt eine nichtleere `classes.dex`. Zwei zuvor rote Fälle mit bloßer `classes2.dex` bzw. leerer primärer DEX bestehen jetzt; ein reguläres Multi-DEX-Archiv erzeugt weiterhin einen Beleg. Alle 23 Vertragstests bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:340fc56877709b01d07c763794fc3590226f604adf60e03815b5e57a8de0d6ce -->

### 2026-12-18 – CLI-Diagnose für Android-APK-Belege (#312)

- Eine ungültige APK führte bei der Belegerstellung zu einem Python-Traceback. Der CLI-Regressionstest reproduziert den Fehler; die CLI gibt nun eine Fehlermeldung auf stderr aus und schreibt keinen Beleg. Der Exitcode bleibt 1.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:2d87109800235e955a6688ac34f956b018cf50ab60b29433432b5bcf64e6fd74 -->

### 2026-12-18 – Beschädigte DEFLATE-Daten im Android-APK-Beleg (#312)

- Ein beschädigter DEFLATE-Strom führte zu einem Traceback. Der Beleggenerator meldet jetzt den Fehler auf stderr, liefert weiterhin Exit 1 und schreibt keinen Beleg. Der zuvor rote Regressionstest und alle 25 Vertragstests bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3bdc0841fc3964496a7e41e61799c7e6e048f53077d1cdaaa2b2387574b6f323 -->

### 2026-12-18 – Nicht unterstützte ZIP-Kompression im Android-APK-Beleg (#312)

- Basis: `2cf15a23cf5bfe1b3a2ebdda61a04a7d2005e676`. Ein synthetisches APK mit einer vom ZIP-Leser nicht unterstützten Kompressionsmethode erzeugte im CLI-Test einen Traceback. Der Regressionstest prüft danach Exit 1, genau eine Fehlerzeile, leeres stdout und keinen Beleg. SHA-256: Skript `a2b0732cadab1051658fb029b3942d9110529ffab6bfd8183ff5ca908ed13a83`, Tests `92d9b7fe86b3ce07c8a173b2ee7d1660ee3a1f418b05119fc5c6868b70d96483`.
- Die lokalen Director-Fachbereiche Tests & Debugging und Android & Release enthielten sich. Kein Unity-Build, keine Signatur- oder Geräteprüfung. Das private Evidenz-Logbuch meldet HTTP 403; bei Freigabe diesen Nachtrag mit PR-, CI- und Merge-Belegen übernehmen.

### 2026-12-18 – Verschlüsselte ZIP-Einträge im Android-APK-Beleg (#312)

- Der synthetische CLI-Regressionstest reproduzierte einen Python-Traceback bei einem ZIP-Eintrag mit gesetztem Verschlüsselungsflag. Die statische Prüfung weist solche APKs jetzt mit Exit 1 und einer klaren Meldung ab; sie gibt keinen Beleg aus.

<!-- /coderabbit-ai-generated:v1 -->


<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Beschädigte LZMA-Daten im Android-APK-Beleg (#312)

- Ein synthetisches APK mit beschädigten LZMA-Daten löste einen Python-Traceback aus. Die CLI meldet den Fehler jetzt auf stderr, behält Exitcode 1 bei und erzeugt keinen Beleg; der Regressionstest prüft alle drei Punkte.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Größenabweichung in Android-APK-Belegen (#312)

- Ein DEFLATE-Eintrag mit gültiger CRC, aber zu großer deklarierter Länge erzeugte fälschlich einen Beleg. Die Prüfung vergleicht die blockweise gelesene Bytezahl mit der deklarierten Größe. Regression rot vor dem Fix, danach grün; 314 Preflight-Tests, einer übersprungen.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Unity-Paketmanifest im CI-Preflight (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:2513d3b5d1277e9860bb964c244af52dd98c0d3869f010ac2178cd62eb4a995d -->

- Der Preflight weist ein falsch strukturiertes Paketmanifest mit einer Diagnose ab. Zuvor stürzten drei der fünf CLI-Fälle ab und zwei bestanden fälschlich. Der neue Regressionstest und die 30 Tests des Vertragsmoduls sind grün.

### 2026-12-18 – UTF-8-Diagnose im Unity-Preflight (#312)

- Pflichtdateien mit ungültigem UTF-8 werden mit Pfadangabe gemeldet. Der zuvor rote CLI-Test prüft zwei betroffene Dateien, Exitcode 1 und keinen Traceback; alle 31 Vertragstests sind grün. Tests & Debugging sowie Android & Release enthielten sich im lokalen Director. Das private Logbuch ist für die Integration nicht zugänglich (HTTP 403).

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0b599e3d363f72717695411f2bfd194e1f1ee4218400087f51599b15c986aa46 -->

### 2026-12-18 – Paketangaben im Unity-Preflight (#312)

- Fünf ungültige Paketangaben bestanden den statischen Vorabcheck fälschlich. Er verlangt jetzt nicht leere Zeichenketten; ein lokaler Dateiverweis besteht weiterhin. Alle 32 Tests des Vertragsmoduls und der statische Projekt-Preflight sind grün.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-18 – Exakter Unity-Editor-Pin im Preflight (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:42658b80bee43c4a95d6e571543ce1932f37ccc24ec320ec5dbdce94ca7cbb25 -->

- Der statische Vorabcheck verlangt genau ein aktives Versionsfeld mit dem vollständigen Pin. Drei falsche Freigaben (Versionspräfix, Kommentar, doppeltes Feld) reproduzierten den Fehler vor dem Fix. Danach bestanden alle 14 Projektvertragstests und der statische Vorabcheck. <!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:dc7fa7f9353699e51f12a6a47cb188fac5b0adbd23013afb510d0331991d0475 -->

<!-- coderabbit-ai-generated-section:v1:7437eb0d184921499f3301a6cec310b3e93026ede598e82b5271afe95882dc59 -->

Eine Gegenprobe aus dem PR-Review bestätigt, dass ein führendes UTF-8-BOM weiterhin zulässig ist.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-18 – Doppelte Manifest-Schlüssel im Unity-Preflight (#312)

- Der Vorabcheck weist doppelte JSON-Schlüssel im Unity-Paketmanifest ab. Zwei vorher rote Gegenproben, alle 35 Vertragsmodultests und der statische Projektcheck bestehen.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-18 – Ungültige JSON-Zahlen im Unity-Preflight (#312)

- Basis: `faeee6986ebd4f650f15e93c7909988530f83f83`. Drei rote Gegenproben für `NaN`, `Infinity` und `-Infinity` in Manifestmetadaten bestehen nach der Korrektur. Gültige JSON-Zahlen wurden weiterhin akzeptiert; alle 36 Vertragstests und der statische Projektcheck bestanden mit Python 3.14.4. Tests & Debugging sowie Android & Release enthielten sich im lokalen Director. Kein Unity-Build oder Gerätetest.


<!-- /coderabbit-ai-generated:v1 -->
<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Ereignisliste im statischen Unity-Vorabcheck (#312)

Der Unity-Vorabcheck akzeptierte eine Liste statt eines Ereignisschlüssels sowie einen Schlüssel ohne Doppelpunkt. Beide Gegenproben werden jetzt abgewiesen; alle 50 Vertragstests und der statische Projektcheck bestanden.


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a9f05b0cafbdc882b2b4ecd386af070bee6d855ebb825fb76d2417400b0a180d -->

### 2026-12-19 – NUL-Zeichen in Unity-Paketverweisen (#312)

Der statische Vorabcheck weist Paketverweise mit NUL-Zeichen ab. Der Regressionstest reproduzierte den Fehler für einen lokalen Pfad und eine Git-URL. Beide fehlerfreien Varianten bleiben erlaubt; der Projektcheck besteht.

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – ZIP-Kompressionsmethode im APK-Prüfbeleg (#312)

Der APK-Prüfer gleicht die Kompressionsmethode aus lokalem ZIP-Header und Inhaltsverzeichnis ab. Der Regressionstest reproduzierte den falschen Prüfbeleg; seit dem Fix wird er abgelehnt. Eine konsistente ZIP-Datei und der statische Projektcheck bestehen.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Verschlüsselungsflag im APK-Prüfbeleg (#312)

Ein APK mit Verschlüsselungsflag nur im lokalen ZIP-Header erhielt zuvor einen Prüfbeleg. Der Prüfer lehnt den widersprüchlichen Eintrag nun ab. Der Regressionstest bestätigte den Fehler auf der Basis und die Ablehnung nach dem Fix; die unveränderte Testdatei erhält weiterhin einen Beleg.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Testpakete im Unity-Vorabcheck (#312)

Der Vorabcheck prüft das optionale Feld `testables` auf eine Liste gültiger Paketnamen. Vier fehlerhafte Varianten wurden zuvor akzeptiert; die 59 Vertragstests und der statische Projektcheck bestehen mit der Korrektur.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Paketregistrys im Unity-Vorabcheck (#312)

Der Vorabcheck meldet falsch strukturierte optionale Paketregistrys. Sieben ungültige Varianten bestanden auf der Basis; der neue Regressionstest weist sie jetzt ab und prüft drei gültige Gegenproben.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Registry-URLs im Unity-Vorabcheck (#312)

Der statische Vorabcheck verlangt bei Paketregistrys eine absolute HTTP(S)-URL mit Host. Acht fehlerhafte Varianten wurden zuvor akzeptiert; der Regressionstest und der statische Projektcheck bestehen mit der Korrektur.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Prozentkodierung in Registry-URLs (#312)

Der statische Vorabcheck weist fehlerhafte Prozentkodierungen in Unity-Registry-URLs ab. Drei ungültige Varianten waren zuvor rot; mit dem Fix bestehen diese Fälle, korrekt kodierte URLs und der statische Projektcheck.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Sonderzeichen in Unity-Registry-URLs (#312)

Der statische Vorabcheck meldet jetzt rohe Sonderzeichen in Registry-URLs. Drei ungültige Varianten wurden vorher akzeptiert; der Regressionstest und der statische Projektcheck bestehen mit der Korrektur. Prozentkodierte Varianten bleiben gültig.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Eckige Klammern in Unity-Registry-URLs (#312)

Der statische Vorabcheck weist rohe eckige Klammern in Pfad, Abfrage und Fragment zurück. Drei Gegenproben waren auf der Basis rot; nach dem Fix bestehen sie zusammen mit der kodierten Gegenprobe und dem statischen Projektcheck. IPv6-Hosts bleiben zulässig.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Trennzeichen in Unity-Registry-URLs (#312)

Der statische Vorabcheck lehnt Registry-Adressen mit mehr als einem unkodierten `@` in der Authority ab. Der Regressionstest war auf der Basis rot und ist mit der Korrektur grün; kodierte Varianten und IPv6 bleiben zulässig. Der statische Projektcheck besteht.


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:2556c81a6f10cbdae435a203f4493471dc81de0cde380421f7a6b1c29358594e -->

### 2026-12-19 – Klammern im Host von Unity-Registry-URLs (#312)

Basis: `e4833dffe1a5dd7651024c8cdc1fb878d028cfc1`. Der statische Vorabcheck erlaubt rohe eckige Klammern in der URL-Authority nur um den vollständigen IP-Literal-Host. Zwei ungültige Benutzerteile bestanden auf der Basis; nach der Korrektur bestehen alle sechs Gegenproben, einschließlich IPv6 mit Port und kodierter Klammern. SHA-256: Skript `b7e3bceed9eabb45a9511fd1120d739fa9ee8d18b5bd37c7af7da3159da3d266`, Test `3b3597e9826a41688f5fc0e34b70d282cae6e99035f48f82750d6a11d1126c45`. Die lokalen Director-Fachbereiche Tools & MCP, Tests & Debugging und Android & Release enthielten sich. Kein Unity-Build oder Gerätetest. Das private Evidenzlogbuch verweigert der Integration den Zugriff (HTTP 403); diesen Nachtrag bei autorisiertem Zugriff mit PR-, CI- und Merge-Belegen übernehmen.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:931b84049793dc3d8ad95fa9b0e1eeb4e07c43aa74c9fb664f44c71f2f52517f -->

### 2026-12-19 – UTF-8-Markierungen vor abgeschnittener PlayMode-Abschlusszeile (#312)

Auf Basis `bb08376122012159809c2a903bc6f4dc35cb6f15` akzeptierte der PlayMode-Validator acht Varianten einer abgeschnittenen Abschlusszeile nach einem früheren Erfolg. Er berücksichtigt nun UTF-8-Markierungen am Anfang der letzten physischen Zeile. Alle 78 Validator-Tests bestehen; weitergeleitete logische Zeilen und die Erkennung eines gültigen Erfolgs behalten ihre bisherigen Regeln.

SHA-256: Validator `b4b5abec5d2ed60688f8537aebe3f7b99af95b1c5ee0fad21a63a4018d8c46ba`, Test `4fe18928eed0506b76f76ce5b64ce9159c0e511fc4bed8966fc7475cf246ebdb`. Die lokalen Director-Fachbereiche Tests & Debugging und Android & Release enthielten sich. Kein nativer Unity-, APK- oder Gerätelauf. Das private Evidenzlogbuch verweigert den Zugriff (HTTP 403); bei autorisiertem Zugriff mit PR-, CI- und Merge-Belegen übernehmen.

### 2026-12-19 – Abgeschnittene Abschlusszeile im Unity-PlayMode-Log (#312)

<!-- /coderabbit-ai-generated:v1 -->

Ein früherer Erfolgsvermerk konnte eine spätere, abgeschnittene letzte Abschlusszeile ohne Exitcode verdecken. Der Regressionstest war in sechs Varianten auf der Basis `c23c7e93ea17a9e23fd6a6250fb53812edb7b26f` rot; nach dem Fix bestehen alle 76 Validator-Tests. Die bestehende Trennung logischer Zeilen bleibt erhalten.


<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Zusammengefügte PlayMode-Abschlussmeldungen (#312)

Der PlayMode-Prüfer weist eine abgeschnittene Abschlussmeldung auch dann ab, wenn sie am Dateiende direkt auf einen vollständigen Erfolgsvermerk folgt. Vier Gegenproben waren vor dem Fix rot und sind danach grün. Alle 79 Validator-Tests und der statische Projektcheck bestanden.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Abgeschnittener PlayMode-Fehlerstatus bei Exitcode 0 (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3fdd4faad3cbe961da4b471830f8f184f3a96efc01bd198da9d88bcdd3840396 -->

Der PlayMode-Validator weist einen am Dateiende abgeschnittenen Fehlerstatus nach Exitcode 0 ab. Zwölf Gegenproben waren auf der Basis rot und sind mit dem Fix grün. Alle 81 Validator-Tests und der statische Projektcheck bestanden.

### 2026-12-19 – Unity-Fehlermeldung nach abweichend geschriebenem Exitcode 0 (#312)

Der PlayMode-Validator erkennt nun eine direkt angehängte Fehlermeldung auch nach einem Nullcode mit Pluszeichen, Minuszeichen, führender Null oder Tabulator. Auf der Basis waren 24 Gegenproben rot; danach bestanden alle 82 Validator-Tests. Die exakte Erfolgszeile bleibt Voraussetzung, um einen GameCI-Aufräumfehler zu tolerieren.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c98b00d21f066cda6d8274d4274b1052b9c3d8c3a4e044efc061a71e084676c2 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4fdd546db20850899b8cba9a8c3043f5c480f54a7e19f165b0a1bb52616b4e98 -->

### 2026-12-19 – Lokale ZIP-Größen im APK-Prüfbeleg (#312)

Der APK-Prüfer gleicht bei Einträgen ohne Data Descriptor die lokalen komprimierten und unkomprimierten Größen, auch in ZIP64, mit dem Zentralverzeichnis ab. Vier synthetische APKs mit widersprüchlichen Angaben erhielten auf der Basis `2c5e00bc7585fe75090cd64e59bc3baf080bb9ac` fälschlich einen Beleg. Die lokalen Director-Fachbereiche Tests & Debugging und Android & Release enthielten sich. Kein APK-Build oder Gerätelauf.

### 2026-12-19 – Abweichender Leerraum vor PlayMode-Erfolgsstatus (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der PlayMode-Prüfer erkennt direkt angehängte Fehler auch bei abweichendem oder fehlendem Leerraum vor dem Erfolgsstatus. Sechs Gegenproben waren auf der Basis rot; die PR-Prüfung fand zwei weitere Fälle ohne Leerraum. Alle 83 Validator-Tests und der statische Projektcheck bestanden nach der Korrektur. Für die GameCI-Ausnahme bleibt die exakte Erfolgszeile erforderlich.


<!-- /coderabbit-ai-generated:v1 -->
<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – NUL-Zeichen in Unity-Pflichtdateien (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f705db6c2c7005f4ca33ef8831823c0fa80fe7ad7a2ed28d2136f0ee4fa40c4e -->

Der statische Unity-Vorabcheck meldet NUL-Zeichen in Pflichtdateien. Vier Varianten wurden auf der Basis fälschlich akzeptiert und werden jetzt abgelehnt; die unveränderten Textdateien bestehen.

### 2026-12-19 – Android ZIP-Kompressionsmethoden im APK-Prüfbeleg (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ed57cc43bc7c1f6e1fe4b39cfb4c5528019ef8e1e62c0de767efd55f2cee1c98 -->

Der APK-Prüfbeleg verlangt STORE oder DEFLATE. Die Gegenprobe zeigte, dass BZIP2 und LZMA zuvor Belege erhielten; die vier Kompressionsvarianten sind jetzt im Regressionstest abgedeckt.

### 2026-12-19 – Größen unkomprimierter APK-Einträge (#312)

Der APK-Prüfer weist STORE-Einträge mit abweichenden gespeicherten und entpackten Größen ab. Der Regressionstest reproduziert den fälschlichen Prüfbeleg auf der Basis und bestätigt nach dem Fix die Ablehnung sowie den Beleg für ein gültiges Archiv.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:8e31edfc3741fb26b23a800c12a8355ad167647f5a931ae7a296f31eba8f57a3 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:7721795973f800335aadac1c64e62d92f4fe511a9588e93971cbf3b24b2ed8c3 -->

### 2026-12-19 – ZIP-Patchdaten im APK-Prüfbeleg (#312)

Der APK-Prüfer weist als komprimierte Patchdaten markierte ZIP-Einträge in beiden Kopfarten ab. Die Gegenprobe zeigte, dass die Markierung allein im lokalen Kopf zuvor einen Prüfbeleg zuließ.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – Vollständige DEFLATE-Daten im APK-Prüfbeleg (#312)

Der APK-Prüfer verlangt einen vollständigen DEFLATE-Datenstrom. Zwei Gegenproben erhielten auf der Basis fälschlich Belege: ein fehlender Endblock und zusätzliche Bytes nach dem DEFLATE-Ende. Der Regressionstest prüft beide Fehler sowie einen gültigen Datenstrom mit mehreren Lese- und Ausgabeblöcken.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a9ea592dd229f53e97b875e6de8772bf8d618cb26a72aa1885633de8cf525d9b -->
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:db36ab63fe7895cb329864da042ec880dc43d2d9d5f9ef2ca7a7ff7a20c2beb4 -->


### 2026-12-19 – Szenenangaben im regionalen Kameravergleich (#312)

Der Offline-Vergleich lehnt ungültige Szenenpfade und GUID-Angaben auch dann ab, wenn sie in beiden Aufnahmen gleich sind. Vier Gegenproben waren vor dem Fix rot; danach bestanden alle 15 Vergleichstests.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:bab52bdb13871359f5b81f3823cb0664cd1da21f774da0208d9e9b88309b8add -->

### 2026-12-19 – Zeitstempel im regionalen Kameravergleich (#312)

Der Offline-Vergleich prüft beide Zeitstempel nach dem Unity-Format für `UInt64`. Vier ungültige Angaben erzeugten vorher einen Bericht, zwei weitere lösten einen Typfehler aus. Nach der Korrektur bestanden alle 16 Vergleichstests einschließlich der beiden gültigen Grenzwerte.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a14d217e29fd459687044c140f97f8b20025b52dd89e70938ad58a8e0fba0ce9 -->

### 2026-12-19 – Ganzzahlfelder im regionalen Kameravergleich (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:775c32b654bcf3f1df9ebe252a362a296b732550505b93874e027ef2d6d4125f -->

Basis: `30f847cc2abad86690a47e8ce817cbfa7bd2c7f5`. Vier XML-gebundene Testfälle mit Dezimalwerten für Bildmaße oder Pixelzahlen wurden zuvor akzeptiert; nach der Typprüfung bestanden alle 17 Vergleichstests mit Python 3.14.4 und Pillow 13.0.0. SHA-256: Vergleicher `486819dbb10dc9e4f89f0e54ddabfd94fb3711b2764ea7aa1be36e0073f2109a`, Test `d4de3cce10a5d76b32b1c7f211c6735e2e5cb61b8516400ed4fb373560b425ec`. Die lokale Director-Route schlug Tests & Debugging sowie Camera & Input vor und führte keine Werkzeuge aus. Kein nativer Unity- oder Gerätelauf. Das private Evidenzlogbuch antwortete mit HTTP 403; bei Zugriff den Nachtrag mit PR-, CI- und Merge-Belegen übernehmen.

### 2026-12-19 – Eindeutige NUnit-Ausgabe im regionalen Kameravergleich (#312)

Basis: `1403a876decfc47d510fbded71a0a7d9bc3a175e`. Der Kameravergleich verlangt genau einen Ausgabeblock im bestandenen NUnit-Testfall. Ein widersprüchlicher zweiter Block ließ vorher einen Bericht zu; alle 19 Offline-Tests bestehen mit der Korrektur. In eingecheckten XML-Beispielen hatten alle 32 Fälle mit Ausgabe genau einen Block.

<!-- /coderabbit-ai-generated:v1 -->


<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – PNG-Endblock im regionalen Kameravergleich (#312)

Der Offline-Kameravergleich verlangt genau einen vollständigen PNG-Endblock mit korrekter Prüfsumme. Drei XML-gebundene Gegenproben erzeugten zuvor irrtümlich einen Bericht. Nach der Korrektur bestanden alle 18 Offline-Vergleichstests.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – NUnit-Dokumentwurzel im regionalen Kameravergleich (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1e2767bd20060f6d5eac303eea0af43e3a9b79d1ff7e8ef079a50edf51afa2c5 -->

Der Offline-Vergleich erwartet `test-run` als XML-Wurzel. Ein eingepacktes Ergebnis wurde zuvor akzeptiert; nach dem Fix bestanden 23 Offline-Tests, einschließlich eines bestandenen Zieltests in einem ansonsten fehlgeschlagenen Lauf. Alle 21 eingecheckten XML-Belege verwenden diese Wurzel.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:14cee6ad01930ada25e141aadff14bdc780d42ed6a1a69c7170605f44eb73515 -->

### 2026-12-19 – NUnit-Ergebnishierarchie im regionalen Kameravergleich (#312)

Der Offline-Kameravergleich akzeptiert Testfälle nur direkt unter dem NUnit-Hauptlauf oder unter dessen Testsuiten. Zwei falsch platzierte Testfälle erzeugten zuvor einen Bericht. Danach bestanden alle 24 Vergleichstests; alle 182 Testfälle aus 29 eingecheckten NUnit-Ergebnissen behalten ihren gültigen Ergebnispfad.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – Transparenz im regionalen Kameravergleich (#312)

Der Offline-Vergleich lehnt RGB-PNGs mit Transparenz ab. Die Gegenprobe erzeugte vorher für Spielkamera und Bestand einen Bericht und für Detail einen Typfehler. Danach bestanden alle 25 Vergleichstests.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – PNG-Bildkopf im regionalen Kameravergleich (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:66a66d5702a7aa7e5f12a10510b32709b634259b0cb5eae9c214f903961d4c46 -->

Zwei XML-gebundene Gegenproben mit überlangem oder doppeltem PNG-Bildkopf erzeugten einen Bericht. Der Vergleich lehnt beide jetzt ab; alle 26 Offline-Tests bestanden.

### 2026-12-19 – Reihenfolge der PNG-Bilddaten im regionalen Kameravergleich (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5fa7626600ca5258eb1b237f5d3cf8e2c5e0061db2525c195f499563b86b5cd7 -->

Ein PNG mit getrennten IDAT-Blöcken erzeugte trotz ungültiger Reihenfolge einen Vergleichsbericht. Der Vergleich lehnt es jetzt ab; gültige aufeinanderfolgende Blöcke bleiben erlaubt. Alle 27 Offline-Tests bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:f078df02e7cf98cde87d572fcf9c54e1262fb4fe1b7515d61a77dbb3aede383d -->

### 2026-12-19 – Unbekannte Pflichtblöcke in regionalen Kamera-PNGs (#312)

Der Kameravergleich lehnt PNGs mit unbekannten Pflichtblöcken ab. Die NUnit-gebundene Gegenprobe erhielt zuvor fälschlich einen Bericht; mit dem Fix bestanden alle 28 Vergleichstests.

### 2026-12-19 – Ungültige PNG-Paletten im regionalen Kameravergleich (#312)

Der Kameravergleich lehnt ungültige optionale PNG-Paletten ab. Fünf Gegenproben erzeugten zuvor fälschlich Berichte; alle 29 Vergleichstests bestanden nach dem Fix.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Ungültige PNG-Kompression im regionalen Kameravergleich (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:d6f1be60dc2cee8ee33a0e68506794755d91d3b47c4f79f833f44e5b2584abb7 -->

Der Kameravergleich weist einen PNG-Header mit unbekanntem Kompressionsverfahren ab. Der neue Regressionstest erzeugte vor dem Fix einen Bericht; danach bestanden alle 30 Vergleichstests.

### 2026-12-19 – PNG-Blocknamen im regionalen Kameravergleich (#312)

Der Offline-Kameravergleich verlangt vier ASCII-Buchstaben pro PNG-Blockname. Zwei ungültige Varianten erzeugten vorher Berichte; jetzt bestehen alle 31 Vergleichstests einschließlich des gültigen Zusatzblocks.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Fehlerdiagnose für Kamera-Manifeste (#312)

Der Offline-Kameravergleich meldet den Dateipfad, wenn das Manifest kein JSON-Objekt ist. Drei CLI-Gegenproben erzeugten vorher einen Traceback; nach der Korrektur bestanden alle 32 Offline-Vergleichstests.


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5b93a125bfda5eef2e928d1bf6f2175f5779fc1ca6653fb693e718da369499a6 -->

### 2026-12-19 – Reine Textausgabe im Kamera-Nachweis (#312)

Der Offline-Kameravergleich lehnt NUnit-Ausgabeblöcke mit XML-Kindelementen ab. Die Gegenprobe erzeugte vorher einen Bericht; danach bestanden alle 33 Offline-Vergleichstests. 32 eingecheckte NUnit-Ausgabeblöcke enthielten keine Kindelemente.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Diagnose für unlesbares NUnit-XML im Kameravergleich (#312)

Eine unbekannte XML-Zeichenkodierung führte zuvor zu einem Traceback. Der Vergleich meldet jetzt die betroffene NUnit-Datei und den Parserfehler; alle 34 Offline-Tests bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:84374441990700c8773189f90a62981fa12095eeca3f23b6121288879d7c4186 -->

### 2026-12-19 – Dateipfad bei beschädigten Kamera-Manifesten (#312)

Der Offline-Kameravergleich nennt bei abgeschnittenem JSON und ungültiger Zeichenkodierung die Manifestdatei und den Parserfehler. Beide Gegenproben scheiterten vor dem Fix an der fehlenden Pfadangabe; alle 35 Offline-Tests bestanden danach.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Private Ausgaberechte für den Kameravergleich (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:2449c064355750b31c6c16f7ccca833d010adcaf265ae16f656ed9716c235a74 -->

Der regionale Kameravergleich erstellt den Ausgabeordner auf POSIX mit Modus `0700`. Der Regressionstest sah vorher `0755`; danach bestanden alle 36 Offline-Vergleichstests.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1348043b0922699258ea9bd6725e3e64dd95bc2f654a59a1e0f04831d6daae34 -->

### 2026-12-19 – Vollständige Zlib-Bilddaten im regionalen Kameravergleich (#312)

Der Offline-Kameravergleich verlangt einen vollständigen Zlib-Datenstrom. Ein PNG mit gültiger Chunk-Prüfsumme, aber fehlender Zlib-Prüfsumme erzeugte zuvor einen Bericht; nach der Korrektur bestanden alle 37 Offline-Tests.

### 2026-12-19 – Exakte PNG-Bildzeilen im regionalen Kameravergleich (#312)

Der Kameravergleich prüft die exakte Länge der entpackten RGB24-Bildzeilen. Ein zusätzliches Raster wurde vorher akzeptiert; danach bestanden 39 Offline-Tests, darunter gültiges Adam7.

<!-- /coderabbit-ai-generated:v1 -->


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a1c193247f2e3e4e779f640cf035c0e9d35d31e23df4507274a89b0cbc7223c8 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c7fc808a8e9d19ba1e262460e2379382d400b36dd540d44dd49bf67d53612ccb -->

### 2026-12-19 – Animationsblöcke im regionalen Kameravergleich (#312)

Der Offline-Vergleich lehnt PNG-Animationsblöcke auch nach den Bilddaten ab. Der gebundene Regressionstest war vor dem Fix rot; danach bestanden alle 40 Vergleichstests.

### 2026-12-19 – Prüfung der Bildmaße im regionalen Kameravergleich (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3281cc55686d033dc7b48e00af6b4cb3e1a2c68b18cd8030efb7e8024e38b9e3 -->

Der Offline-Kameravergleich prüft die festen RGB24-Bildmaße vor dem Öffnen mit Pillow. Die CLI meldet abweichende Maße ohne Traceback; der Regressionstest war vorher rot, danach bestanden alle 41 Vergleichstests.

### 2026-12-19 – Typ der Weltprüfsumme im regionalen Kameravergleich (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:33e51649e4a434541bc5ee35fa4b50c19e8493bceeb07b557774b70153b5b54e -->

Der Offline-Vergleich meldet für eine Weltprüfsumme mit falschem JSON-Typ denselben Validierungsfehler wie für ein falsches Hexformat. Drei Gegenproben lösten zuvor einen TypeError aus; nach dem Fix bestanden 42 Offline-Tests.

### 2026-12-19 – Dateiname bei PNG-Dekodierfehlern im Kameravergleich (#312)

Der Kameravergleich meldet bei einem Dekodierfehler den Pfad der betroffenen Aufnahme. Der Regressionstest mit ungültigem Zeilenfilter erhielt vorher einen kontextlosen Pillow-Fehler; danach bestanden alle 43 Offline-Tests.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Dateipfad beim Öffnen von Kamera-PNGs (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0d79229e548c3dd61792089e7471e0467c8c220e7c4ccce4e5f4310fcf52a3f9 -->

Der Offline-Kameravergleich nennt den Pfad, wenn Pillow ein PNG nicht öffnen kann. Die synthetische Gegenprobe mit ungültiger IHDR-Filtermethode war vor dem Fix rot; danach bestanden alle 44 Vergleichstests.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:934da58ff2e87b8b26cc3f345c92a9252f79038d4f7a053be1c0dee1a2501c1b -->

### 2026-12-19 – Fehlende Pflichtfelder im regionalen Kameravergleich (#312)

Der Vergleich nennt die Manifestdatei und alle fehlenden Pflichtfelder. Der CLI-Regressionstest meldete auf der Basis nur `'lighting'`; nach dem Fix bestanden 45 Offline-Tests.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-19 – Zu tief verschachtelte Kameramanifeste (#312)

Ein übermäßig tief verschachteltes JSON-Manifest löste zuvor einen Python-Traceback aus. Der Vergleich nennt jetzt den Manifestpfad und schreibt keinen Bericht. Die CLI-Gegenprobe war vor dem Fix rot; danach bestanden alle 45 Offline-Tests.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Vollbildvergleich ohne zusätzliche Bildkopien (#312)

Der regionale Kameravergleich spart bei der vollen Bildfläche zwei Bildkopien. Alle 45 Offline-Tests bestanden; eine Gegenprobe bestätigte identische PNG- und JSON-Dateien für zwei Vollbild- und zwei Ausschnittvarianten.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-19 – Weniger Bildmasken beim Kameravergleich (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:7f6ef05c426bcf98c6fd52a28120d6794227b907bad75c89b4b82c5cfb3c1002 -->

Der Offline-Kameravergleich zählt die nativen Detailpixel direkt aus dem Histogramm. Vier synthetische Vergleiche erzeugten bytegleiche PNG- und JSON-Dateien und brauchten jeweils eine statt drei Masken; alle 45 Offline-Tests bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:012150ffec167558cedc5c16d7ed595a8ae19ea7d0544cceb86c6a5d3c0c4c17 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:2a0abb76f9b8c9f64f3e791f4835f8dc6e191044862d77750dd10f39317321a2 -->

### 2026-12-20 – PNG-Prüfsummen im regionalen Kameravergleich (#312)

Der Offline-Vergleich meldet fehlerhafte Prüfsummenfelder im gebundenen Manifest vor dem ersten PNG-Zugriff. Die drei Testfälle lieferten auf der Basis einen Dateifehler; alle 52 Offline-Tests bestanden nach der Änderung. Der Vergleich der tatsächlichen Bildprüfsummen bleibt Pflicht.

Basis: `4eabeefe6ddcce4c676d66d0619271e84c21176e`. SHA-256: Vergleich `28055e1c8759cbfa843734bf86592c6d7c846157853e883a3f5724e9107525ca`, Test `8abdf29cc960dd263ef85fa1b8cbe752ec02f7980c08b391ebb1928878079383`. Der lokale Director wählte Tests & Debugging, Lighting & Atmosphere und Camera & Input als Beratungskandidaten ohne Toolausführung. Kein Unity- oder Gerätelauf. Das private Evidenzlogbuch verweigerte den Zugriff (HTTP 403); diesen Nachtrag bei autorisiertem Zugriff mit CI- und Merge-Belegen übernehmen.

### 2026-12-19 – Dekodierte Kamerabilder ohne Kopien weiterverwenden (#312)

<!-- /coderabbit-ai-generated:v1 -->

Der Offline-Kameravergleich lädt die Pixel vollständig und gibt die Eingabestreams frei. Vier synthetische Vergleiche (zweimal Vollbild, zweimal Ausschnitt) erzeugten bytegleiche PNG- und JSON-Dateien und brauchten keine der zuvor vier Pixelkopien. Alle 45 Offline-Tests bestanden.

<!-- /coderabbit-ai-generated:v1 -->

### Belegte Ausgabeziele im regionalen Kameravergleich (#312)

Der regionale Kameravergleich lehnt belegte Ausgabeziele vor dem Laden der Aufnahmen ab. Bei einem belegten Ziel entfielen beide Aufnahmeladevorgänge, und die vorhandene Datei blieb unverändert. Bei freien Zielen waren Vollbild- und Ausschnittberichte bytegleich zur Basis; alle 45 Offline-Tests bestanden.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### Regionaler Kameravergleich: Bildausschnitt früh prüfen (#312)

Ungültige Ausschnitte werden vor dem Lesen der Aufnahmen abgelehnt. Sechs rote Gegenproben wurden grün; alle 46 Offline-Tests bestanden.

<!-- coderabbit-ai-generated:v1 -->

### Regionaler Kameravergleich: Ausgabeziel mit fehlendem Linkziel (#312)

Der Vergleich erkennt belegte Ausgabeziele auch dann vor dem Lesen der Aufnahmen, wenn der symbolische Link ins Leere zeigt. Der Regressionstest reproduzierte zunächst den falschen Lesefehler. Danach bestanden alle 47 synthetischen Vergleichstests (Python 3.14.4/Pillow 13.0.0); der vorhandene Link blieb unverändert.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1216411cb1a5ad919bb8a121a92ab4d567bcb379153a1b08abd61c3d5d612110 -->

Basis: `5de1b80dc0f02f20546613165c1aae240d3d0e39`. SHA-256: Skript `cbf257e14a038e93bf6d0463a59a01ac7081f0c16bfc85d06b5e9f6b13303ebd`, Test `c8652aa51d7c6657284f7124f966c2f28f9a0b4ad9b4a0e9e585393bc8959f6c`. Die lokalen Director-Fachbereiche Camera & Input und Tests & Debugging enthielten sich. Kein Unity- oder Gerätelauf. Das private Evidenzlogbuch verweigert den Zugriff (HTTP 403); bei autorisiertem Zugriff den Eintrag samt PR-, CI- und Merge-Belegen übernehmen.

### Regionaler Kameravergleich: Übergeordnetes Ausgabeverzeichnis früh prüfen (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:2a8fb1b828091711b5bd7045c869e9de5bafff3303e0028ae8444ced206658f3 -->

Der Vergleich meldet ein fehlendes übergeordnetes Verzeichnis oder eine Datei an dessen Stelle, bevor er Aufnahmen lädt. Beide Gegenproben scheiterten auf der Basis beim Lesen des Kameramanifests und bestanden nach dem Fix. Alle 48 synthetischen Vergleichstests bestanden (Python 3.14.4/Pillow 13.0.0).

### Regionaler Kameravergleich: Aufnahmebedingungen vor PNGs prüfen (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:e1a3514139480f683d33d4315e4824a3ca33d496b1950c3b0885e8319cd12811 -->

Der Offline-Vergleich meldet abweichende Aufnahmebedingungen vor dem Lesen der PNGs. Der neue Test scheiterte zuerst an der fehlenden PNG; danach bestanden alle 49 Offline-Tests. Bei übereinstimmenden Bedingungen bleibt die PNG erforderlich.

### Regionaler Kameravergleich: Ungültige Pixelzahlen vor PNGs melden (#312)

Der Offline-Vergleich prüft beide gemeldeten Pixelzahlen nach dem Abgleich mit dem NUnit-Beleg und vor dem Lesen der PNGs. Die Neuberechnung anhand der Bilder bleibt für gültige Belege Pflicht. Zwei Gegenproben scheiterten vorher beim Lesen einer PNG und liefern jetzt die passende Diagnose; alle 50 synthetischen Tests bestanden.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Nullrotationen im regionalen Kameravergleich (#312)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:9202741c3305d7df70e06e1118ab2f4be261d23a3321dfed44ab4a65be25dc89 -->

Der Offline-Vergleich weist Nullquaternionen für Detailkamera und Sonne vor der Bildprüfung ab. Beide Gegenproben erzeugten auf der Basis fälschlich einen Bericht; alle 53 Offline-Tests bestanden nach dem Fix.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:8a68b72c04e64bdcf0871c5397be757896efeb814d5030b33fcb3084d25ebe4d -->

### 2026-12-20 – Quellenkennungen im regionalen Kameravergleich (#312)

Die Bildbeschriftung unterscheidet Arbeitsstände desselben Git-Commits anhand ihres Diff-Hashes und zeigt bei kollidierenden Kürzeln die vollständigen Kennungen. Die Gegenprobe ergab zuvor dieselbe Beschriftung; alle 54 Offline-Tests bestanden.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-20 – Genau ein Projektpfad für die Release-Verifikation

Das Staging verlangt genau einen Projektpfad. Vorher erzeugten fehlende Argumente einen Traceback, und zwei Pfade legten Dateien im ersten Projekt an. Beide CLI-Gegenproben scheiterten auf der Basis und bestehen nach dem Fix; alle acht Staging-Tests sind grün.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Klare CLI-Fehler bei der Release-Verifikation

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:a25ba69952c350a12a1222a44cc27a8fee356f88e6e67c1a062bb9fced6bb9c8 -->

Der neue Regressionstest reproduzierte den Traceback bei einem fehlenden Memory-Forge-Paket. Nach dem Fix meldet die CLI die Ursache auf stderr mit Status 1, ohne Dateien zu kopieren oder einen JSON-Beleg auszugeben. Neun Staging-Tests und die statische Unity-/Android-Prüfung bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c019efefbb7cd552e320c95ed9bbf6f5421de35273a50804022b2d3d49aae5b2 -->

### 2026-12-20 – Dateisystemfehler bei der Release-Verifikation

Die Staging-CLI meldet fehlende Dateirechte und andere Dateisystemfehler mit Status 1 auf stderr. Der Regressionstest reproduzierte vorher eine ungefangene PermissionError; die Gegenprobe mit einem schreibgeschützten Assets-Ordner ergab nach dem Fix keinen Traceback und keinen JSON-Beleg.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:7656c046093ded6034810eead61b814524c5b9bc93f339d2b5dc4c3705a79c50 -->

### 2026-12-20 – Unlesbare Ordner in der Release-Verifikation

Die Suche nach veralteten Prüfquellen bricht bei einem unlesbaren Ordner vor dem Kopieren ab. Der Regressionstest schlug auf der Basis fehl; alle elf Staging-Tests und die Gegenprobe mit fehlenden Leserechten bestanden nach dem Fix.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:566a555bcc53ec57a99faca1cfcba851e5cb7a9bf9de1b0e4ee366f94887ca0e -->

### 2026-12-20 – Vollständige Quellensuche bei der Release-Verifikation

Das Release-Staging bricht ab, wenn ein Quellordner im Checkout nicht lesbar ist. Auf der Basis unterblieb dieser Abbruch; nach dem Fix bestanden alle zwölf Staging-Tests.


<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-20 – Fehlender Dateieintrag im Release-Staging

Das Release-Staging brach bei einer verwaisten Assembly-Referenz fälschlich mit Erfolg ab. Es meldet die fehlende Prüfquelle jetzt vor dem Kopieren. Der Regressionstest war auf der Basis rot; alle 13 Staging-Tests sind grün.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:7f659fa4ab8c17a25c07ecd1be3d48106bcc2d5d80fe8af0f15291d4b899002b -->

### 2026-12-20 – Verlinkte Quellordner im Release-Staging

Ein verlinkter Quellordner konnte ohne Fehlermeldung aus dem JSON-Beleg fehlen. Das Staging bricht jetzt vor dem Kopieren ab. Der Reproduktionstest war auf der Basis rot; nach dem Fix bestanden alle 14 Staging-Tests.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Verlinkte Zielordner im Release-Staging

Die Bestandsprüfung lehnt verlinkte Ordner im isolierten Prüfprojekt vor dem Kopieren ab. Auf der Basis meldete die CLI Erfolg; mit der Korrektur bestehen alle 15 Staging-Tests.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:51240047ab7b2d92f58bd039fcd6e57881168036d1d63df2d5c6f7a8ac491232 -->

### 2026-12-20 – Lesbare Quellen vor dem Release-Staging

Die isolierte Release-Vorbereitung liest alle Compile-Quellen vor dem ersten Kopiervorgang. Die Gegenprobe ließ auf der Basis ein Teilprojekt zurück. Mit der Korrektur bestehen alle 18 Staging-Tests.

### 2026-12-20 – Unvollständige Release-Prüfdateien

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:88180fa2564d77d3ffab0b1d9e657d43c113604d02943b922d8687ed3fe25810 -->

Eine abgebrochene Kopie hinterließ eine unvollständige Assembly-Datei. Die Release-Vorbereitung prüft neue Dateien jetzt vor der Umbenennung in ihren endgültigen Importpfad. Die Gegenprobe war auf der Basis rot; alle 19 Staging-Tests bestanden nach der Änderung.

### 2026-12-20 – Vollständige Kopien vor dem Unity-Import

Scheitert eine spätere Kopie, veröffentlicht die Release-Vorbereitung keine der neuen Compile-Dateien. Die Gegenprobe ließ auf der Basis eine Assembly-Datei zurück; mit dem Fix bestehen alle 20 Staging-Tests.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Fehler beim Veröffentlichen der Release-Prüfdateien

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b8b03f6712b48cb77b9c18dbbbe4e08b2c8a382249a3df6fbd66e737b15d766e -->

Scheitert eine spätere Umbenennung, entfernt die Release-Vorbereitung bereits veröffentlichte Dateien desselben Laufs. Der Regressionstest ließ vor dem Fix eine C#-Datei zurück. Mit der Korrektur bestehen alle 21 Staging-Tests; vorhandene Dateien bleiben erhalten und die Wiederholung liefert denselben Beleg.

### 2026-12-20 – Zielkonflikt bei Release-Prüfdateien

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:09e982092e0ab4a331261c0150b2bb2d357b2d09c95d42b5698ca533b0ff8cbe -->

Eine zwischen Prüfung und Veröffentlichung angelegte Zieldatei bleibt erhalten. Die Release-Vorbereitung bricht ab und entfernt ihre zuvor veröffentlichten Dateien. Der neue Test war auf der Basis rot; mit dem Fix bestehen 22 Staging-Tests.

### 2026-12-20 – Spät hinzugekommene Compile-Dateien im Release-Staging

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:62f52ca6de7fcbe1a343947e29b797818f6a6008e9e4b604b473b8acf8ba0a39 -->

Der Release-Beleg wird zurückgehalten, wenn nach der Veröffentlichung eine unerwartete Compile-Datei sichtbar ist. Die Gegenprobe war auf der Basis rot; alle 23 Staging-Tests bestanden auf tmpfs, einschließlich Rücknahme neuer Prüfdateien und erfolgreicher Wiederholung.

### 2026-12-20 – Geänderte vorhandene Compile-Dateien im Release-Staging

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4e9f579e86d56e7755cb7893f583585d3ecf30b484f68ff1ddab70f16f4dba86 -->

Nach dem Veröffentlichen neuer Prüfdateien prüft das Skript wiederverwendete Dateien erneut. Der Regressionstest war auf der Basis rot; danach bestanden alle 24 Staging-Tests. Bei einer Änderung nimmt das Skript die von ihm neu veröffentlichten Dateien zurück.

### 2026-12-20 – Fehlende oder ersetzte Compile-Dateien nach dem Staging

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:60d9225c49cd180cf97249a0c34273778b0df766d27f98ce77af66c7e6460fdd -->

Der Release-Beleg setzt voraus, dass auch gerade veröffentlichte Compile-Dateien beim abschließenden Vergleich vorhanden und unverändert sind. Beide Gegenproben waren auf der Basis rot; danach bestanden 25 Staging-Tests. Eine Ersatzdatei eines anderen Schreibers bleibt bei der Rücknahme erhalten.

### 2026-12-20 – Aufräumfehler in der Release-Verifikation (#339)

Die Release-Verifikation nimmt neu bereitgestellte Compile-Dateien auch dann zurück, wenn das Löschen temporärer Dateien scheitert. Auf der Basis blieben fünf Dateien zurück. Danach bestanden die 393 Preflight-Fälle (392 bestanden, ein vorhandener Skip) und der statische Unity-/Android-Vertrag.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:df1c2e728758d76ccb96ac2b43d18097bb68851d47ae201e0a549df17e1a6da9 -->

Basis: `f48158f53d2e0fdba85a7654c3e5365ab2cb5b5e`. SHA-256: Skript `2b8afa10ecb8acda7c710f8399911b0abbbbfda8e3ced2629be8580593034401`, Test `47fd9811bef546bce7377536b9aa391e48ded79bd92e74fe3a059e1984fc04da`. Der lokale Android-&-Release-Berater enthielt sich und führte keine Werkzeuge aus. Kein Unity-Build oder Gerätelauf. GitHub verweigert den Zugriff auf das private Evidenzlogbuch (HTTP 403); PR-, CI- und Merge-Belege bei autorisiertem Zugriff nachtragen.

### 2026-12-20 – Paketprüfung vor dem Release-Beleg (#339)

Verschwindet der importierte Memory-Forge-Ordner beim Bereitstellen, verweigert das Skript den Beleg und nimmt seine neuen Compile-Dateien zurück. Der Regressionstest war auf der Basis rot und danach grün; eine wiederverwendete Datei bleibt erhalten und nach erneutem Import liefert die Wiederholung denselben Beleg.

Basis: `a997575772fdfb977fe8acf9542c9260daf63d30`. Python 3.14.4. SHA-256: Skript `953bf7b8798e2741d2ffd08e6c7c6c2e322f5090067eb2a38bded68b61914ce5`, Test `9cbcf8dbc9b13f782f38918277435f200d2075be59f47a821fb7c0e3582fb047`. Der lokale Neuro Director nannte Tools & MCP sowie Android & Release und führte keine Werkzeuge aus. Kein Unity-, APK- oder Gerätelauf. Das private Evidenzlogbuch verweigert den Zugriff (HTTP 403); PR-, CI- und Merge-Belege bei autorisiertem Zugriff nachtragen.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:eb930c349c6647de9e919a3c08f90ab51aa0a31a9e34490cff7900e1ca836542 -->

### 2026-12-20 – Lokaler Paketimport für Release-Prüfungen

Die isolierte Memory-Forge-Prüfung lehnt symbolische Links im Pfad zum importierten Paket auch beim Erstellen des Belegs ab. Drei Gegenproben waren vorher rot; alle 31 Staging-Tests bestehen auf tmpfs. Bei einem erst während des Stagings ausgetauschten Paket nimmt das Skript seine neuen Compile-Dateien zurück.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Fehlende Assemblies im Release-Prüfprojekt (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1d6ace2780e6eb7459b37ef5cd7c34b32bd7362d7bc9cd0aa4b44f34c2cc005e -->

Ein leerer Memory-Forge-Ordner erzeugte auf Basis `056c974f461c41eacc5f697b232ed1f8ef19bab7` einen Prüfbeleg. Das Skript verlangt jetzt die vier lokalen Assembly-Definitionen des Prüftreibers und prüft sie erneut vor dem Beleg. Die Gegenprobe war zuvor rot; alle 33 Staging-Tests bestehen danach, einschließlich Rückbau bei Verlust der Sample-Assembly. Kein Unity-Build oder Gerätetest.

### 2026-12-20 – Assembly-Namen im Release-Prüfprojekt (#339)

Die Release-Vorbereitung vergleicht jetzt die lokalen Memory-Forge-Assembly-Namen mit den Referenzen des Treibers. Auf Basis `362a572f47675cd4dfca3a187191b0b88115bd14` lieferte die CLI bei ungültigem JSON, einer Liste und einem falschen Namen jeweils noch einen Beleg; der Regressionstest verwirft jetzt alle drei Fälle. Kein Unity-Build oder Gerätetest.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5d55d4eeac85dc1342cfaf5339dd61875bfeac5190e62060e85d31d2124cd36e -->

### 2026-12-20 – Release-Prüftreiber aus Spielkopien fernhalten (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ba4a13069d7eec6a73904ab177cc83d757df548b4a9ef93c01b4aa5622c7b063 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:83281d1446e01bf3342f30aeea74cff3b66240661cb21ef106dce144ee763d8d -->

Die Vorbereitung erkennt weitere Kopien des Spiels an der Unity-`productGUID` und stoppt vor dem Staging. Die CLI erzeugte vorher einen Prüfbeleg für die Spielkopie. Der Review ergänzte Normalisierung für alternative Schreibweisen; alle 37 Staging-Tests bestehen.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:dd6562e4ad6131be3a5dd27b6f8952f0ab19fb2cb89cbc7a91990af014e79c4c -->

### 2026-12-20 – Verlinkte Prüfpfade in Spielkopien (#339)

Die Release-Vorbereitung prüft auch die Eltern des angegebenen Pfads. Ein Link unter den Assets einer Spielkopie darf kein Staging auslösen. Die neue Gegenprobe lieferte zuvor einen Prüfbeleg; nach der Änderung waren 404 Preflight-Tests ohne Fehler (ein bestehender Skip).

### 2026-12-20 – Verschachtelte Release-Prüfprojekte (#339)

<!-- /coderabbit-ai-generated:v1 -->

Der Release-Prüftreiber lehnt nun Ziele innerhalb einer Spielkopie ab, auch wenn das verschachtelte Prüfprojekt eine eigene Unity-GUID besitzt. Die CLI-Gegenprobe war vor dem Fix rot; alle 38 Staging-Tests und der statische Projektcheck bestanden danach.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:7b7828ab8c6c459f31db34757775b8f5dd414b6ec2480d499e6645d9565a7aa6 -->

### 2026-12-20 – Verkettete Alias-Pfade beim Release-Staging (#339)

Die Pfadprüfung kontrolliert die Orte symbolischer Links und das endgültige Ziel. Zwei CLI-Gegenproben waren vorher rot. Nach einem Review-Hinweis bleibt auch ein relativer Pfad zu einem Nachbarprojekt vom Spiel-Checkout aus nutzbar. Alle 42 Staging-Tests und der statische Unity-Vertragscheck bestehen.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Ungültige Elternpfade beim Release-Staging (#339)

Das Release-Prüfskript lehnt `..` nach einem fehlenden Verzeichnis, einer Datei oder einem verwaisten Link ab, bevor es Dateien kopiert. Drei CLI-Gegenproben waren vorher rot. Danach bestanden 43 Staging-Tests und die Preflight-Suite (408 Tests, einer übersprungen). Der Aufruf von einer Spielkopie aus zu einem benachbarten Prüfprojekt funktioniert weiterhin.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Zu lange Linkketten beim Release-Staging (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:753be8e4e39feb11983f6d8dab19cedfdc55dc40ef6254fdfec7436b3815509a -->

Eine Linkkette, die das Betriebssystem mit `ELOOP` ablehnt, lieferte bisher trotzdem einen Staging-Beleg. Die CLI prüft jetzt zuerst den Originalpfad. Die Gegenprobe war auf der Basis rot; danach bestanden alle 44 Staging-Tests auf tmpfs. Gewöhnliche Aliase bleiben benutzbar.

### 2026-12-20 – Unvollständiger Release-Prüftreiber (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:0cd3e320063410e18e3a75c9ccefe10ec921dc45c605de340ec94dc0bb98e79e -->

Fehlen Bestandteile des Release-Prüftreibers, endet die Vorbereitung vor dem Kopieren und ohne Prüfbeleg. Drei CLI-Fälle ergaben vorher fälschlich Erfolg und bestehen jetzt.

<!-- /coderabbit-ai-generated:v1 -->
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4ea140e378d576fd6bf3392573b20ad0bf6ef41b3e45aa46ed5c686465fa67d3 -->


### 2026-12-20 – Fehlende PlayMode-Tests beim Release-Staging (#339)

Ohne `PlayerEvidenceCleanupTests.cs` meldete die CLI auf Basis `d90a3681bfeb1d47312ff1bfbdf31bd2dd54eeb9` fälschlich Erfolg. Die Vollständigkeitsprüfung bricht jetzt vor dem Kopieren ab. Die Gegenprobe war vorher rot; danach bestanden alle 45 Staging-Tests. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--fehlende-playmode-tests-beim-release-staging-339).

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-20 – Assembly-Definitionen beim Release-Staging (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3b844e99634278cca9a90963e3d864f2e7acad6deeb2c0f832e730e0d9bf29de -->

Die Vorbereitung lehnt fehlerhafte oder falsch benannte Definitionen der drei Prüftreiber-Assemblies vor dem Kopieren ab. Alle drei Gegenproben lieferten vorher fälschlich Erfolg und bestehen mit dem Fix. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--assembly-definitionen-beim-release-staging-339).

### 2026-12-20 – PlayMode-Konfiguration beim Release-Staging

Die Release-Vorbereitung prüft die beiden festgelegten PlayMode-Einstellungen vor dem Kopieren. Beide Gegenproben meldeten vorher fälschlich Erfolg; danach bestanden alle 47 Staging-Tests. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md).

<!-- /coderabbit-ai-generated:v1 -->


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Assembly-Referenzen beim Release-Staging (#339)

Drei Gegenproben zeigten, dass die Release-Vorbereitung bei fehlenden Treiberreferenzen Erfolg meldete. Die CLI bricht jetzt vor dem Kopieren und ohne Beleg ab. Preflight: 412 bestanden, 1 übersprungen. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--assembly-referenzen-beim-release-staging-339).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Editor-Plattform beim Release-Staging (#339)

Die CLI prüft vor dem Kopieren, ob der Unity-Editor-Treiber ausschließlich für den Editor konfiguriert ist. Drei Gegenproben waren vorher rot; danach liefen 414 Preflight-Tests mit einem bestehenden Skip. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--editor-plattform-beim-release-staging-339).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – PlayMode-Plattformfilter beim Release-Staging (#339)

Die Release-Vorbereitung weist Plattformfilter ab, die die PlayMode-Tests im Editor ausblenden oder ungültig konfigurieren. Vier CLI-Gegenproben waren auf der Basis rot; danach bestanden alle 50 Staging-Tests. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--playmode-plattformfilter-beim-release-staging-339).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Laufzeitplattformen beim Release-Staging (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4d64e379bd55197cd53cd3f8d8f78349386db5609540e761a8421c72b785ac35 -->

Die CLI lehnt Plattformfilter ab, die die Laufzeit-Assembly im Editor oder für den Linux-Prüfbuild ausblenden. Drei Gegenproben waren vor dem Fix rot; danach bestanden 415 Preflight-Tests bei einem bestehenden Skip. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--laufzeitplattformen-beim-release-staging-339).

### 2026-12-20 – Editor-Ausschlüsse beim Release-Staging (#339)

Die Release-Vorbereitung wendet die vorhandene Plattformprüfung auch auf den Editor-Treiber an. Drei vorher rote CLI-Gegenproben bestehen: widersprüchliche Filter für Editor oder Android und ein ungültiger Ausschlusswert. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--editor-ausschlüsse-beim-release-staging-339).

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Symbolbedingungen beim Release-Staging (#339)

Die Release-Vorbereitung lehnt Symbolbedingungen am Editor- und Laufzeittreiber vor dem Kopieren ab. Vier vorher rote CLI-Gegenproben bestehen. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--symbolbedingungen-beim-release-staging-339).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Testkennzeichen an Release-Treibern (#339)

Das Release-Staging weist als Test-Assembly markierte Editor- und Laufzeittreiber vor dem Kopieren zurück. Beide zuvor roten CLI-Gegenproben bestehen; 418 Preflight-Tests bestanden bei einem bestehenden Skip. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--testkennzeichen-an-release-treibern-339).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4554d2c879d61be5affa1419a72e785f9e43c236f0c4b972a6e0bd1db61bc04b -->

### 2026-12-20 – Unity-Referenzen beim Release-Staging (#339)

Das Release-Staging weist Editor-, Laufzeit- und PlayMode-Assemblies mit abgeschalteten Unity-Referenzen vor dem Kopieren ab. Drei zuvor rote CLI-Gegenproben bestehen; alle 55 Staging-Tests sind grün. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--unity-referenzen-beim-release-staging-339).


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:51bf9aec14435b96b77531b5faf044d18a071686e889d28491dd61a91e80225a -->

### 2026-12-20 – Unity-Referenzen beim Memory-Forge-Import (#339)

Das Release-Staging lehnt importierte Integration-, Samples- und Editor-Assemblies mit abgeschalteten Unity-Referenzen vor dem Kopieren ab. Drei zuvor rote CLI-Gegenproben und alle 56 Staging-Tests sind grün. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--unity-referenzen-beim-memory-forge-import-339).


<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Zielplattformen importierter Release-Assemblies (#339)

Basis: `4698c7acb52d451727dac649bda36fac92e915e5`. Der CLI-Test zeigte vier Fälle, in denen die Vorbereitung trotz ausgeschlossener Zielplattform fälschlich Erfolg meldete. Jetzt prüft sie Editor, Linux und Android für Core, Integration und Samples sowie den Editor für die Editor-Assembly, bevor sie Dateien kopiert und bevor sie den Beleg ausgibt. Der statische Unity/Android-Vertragscheck war grün. SHA-256: Skript `874a96669b54672dd3c30b0528f823c8c7e6bdbeaa769b0be8e8199386e30aaf`, Test `7fa8afa8d37d8268a8ccee0dc6e922274c3b8b76d59558a17a4aeb2874aeb8e7`.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1a979166821b6e9b54eae90e0adc313cc248a1e9be04134613ff6e581610446e -->

Die lokalen Neuro-Director-Berater für Android/Release, Testing und Tooling enthielten sich. Kein nativer Unity-Build, Geräte- oder Importzeitvergleich. Das private Evidenzlogbuch ist nicht zugänglich (HTTP 403); bei autorisiertem Zugriff CI- und Merge-Nachweise übernehmen.

### 2026-12-20 – Abhängigkeiten importierter Release-Assemblies (#339)

Basis: `23363b473a0efdf5048af949104d6816b2096f10`. Die CLI meldete bei drei aus dem Memory-Forge-Import entfernten Assembly-Referenzen fälschlich Erfolg. Jetzt prüft sie die benannten Abhängigkeiten des exportierten Pakets vor dem Kopieren und bei der Abschlussprüfung. Alle 58 Staging-Tests bestanden unter Python 3.14.4 mit `TMPDIR=/dev/shm`. SHA-256: Skript `642e158a47a1b25318b7aefdec34b65266ede3ff71b62c87a417bc67c0465564`; Test `7d7739072c5ff5174c03f39717c1c3ebb56bf8400d4073618e37a62bd6438825`.

Der lokale Neuro Director schlug Android & Release vor und führte keine Werkzeuge aus. Kein nativer Unity-Build, Gerätetest oder Importzeitvergleich. Das private Evidenzlogbuch ist nicht zugänglich (HTTP 403); bei autorisiertem Zugriff PR-, CI- und Merge-Belege nachtragen.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Testbedingungen in importierten Release-Assemblies (#339)

Die Release-Vorprüfung lehnt jetzt Pflicht-Assemblies des Memory-Forge-Imports mit Symbolbedingungen oder Testkennzeichen ab. Vier CLI-Regressionen waren vor dem Fix rot; alle 59 Staging-Tests sind grün. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--testbedingungen-in-importierten-release-assemblies-339).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5479fe1f50e4ac5ec840574c3273008ef269be8246d3d6548599e6b05775f6bc -->

### 2026-12-20 – Doppelte Assembly-Namen im Memory-Forge-Import (#339)

Basis: `5853d1836eceb60d0c8e7cc4684d4b8f0e43d8d2`. SHA-256: Skript `142740ee9e54f1ee11ff903b479c4e89889247437de55ee6a3eb8d8060832c65`, Regressionstest `66a23c7a94f8be53a0daebf744f18fc3bc045e6921ee1c70726549e2ac7184f6`. Python 3.14.4: Die CLI meldete mit einer zweiten Core-Assembly vorher fälschlich Erfolg. Jetzt meldet sie Exitcode 1 und nennt beide Dateien, bevor sie Treiber kopiert oder einen Beleg ausgibt. Python-Preflight: 426 Tests, einer übersprungen; der statische Unity/Android-Vertragscheck bestand.

Die lokalen Neuro-Director-Berater für Android/Release, Testing und Tooling enthielten sich und führten keine Werkzeuge aus. Kein nativer Unity-Build, Geräte- oder Importzeitvergleich. Das private Evidenzlogbuch verweigert den Zugriff (HTTP 403); bei autorisiertem Zugriff den Eintrag mit PR-, CI- und Merge-Belegen nachtragen.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:6074d34773f7abe1b6330ed6bb266d7e481ca87fd76587cfd6d5b09caa1318bd -->

### 2026-12-20 – Namenskollision mit Memory-Forge-Prüftreibern (#339)

Die Release-Vorbereitung weist importierte Assembly-Namen ab, die bereits einem Prüftreiber gehören. Die CLI-Gegenprobe meldete zuvor Erfolg und gibt jetzt beide Pfade an. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--namenskollision-mit-memory-forge-prüftreibern-339).

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Doppelte Assembly-Namen bei zusätzlichen Prüftreibern (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:889725df00bebd6d9f129296c638ac11ef24e6f4d854b5a319f2260c9cb5c45d -->

Die Release-Vorbereitung weist zusätzliche Prüftreiber mit einem bereits vergebenen Assembly-Namen ab. Zwei CLI-Gegenproben zeigten zuvor fälschlich Erfolg. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--doppelte-assembly-namen-bei-zusätzlichen-prüftreibern-339).
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c5dc02377786002bae3b172120af0d334ef3316a1078a634e505367b5bc6494a -->


### 2026-12-20 – Engine-freie Core-Assembly beim Release-Staging (#339)

Die Release-Vorbereitung verlangt für die importierte Memory-Forge-Core-Assembly explizit `noEngineReferences: true`. Drei CLI-Gegenproben meldeten zuvor fälschlich Erfolg. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--engine-freie-core-assembly-beim-release-staging-339).

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-20 – Assembly-Dateien in Prüftreiber-Ordnern (#339)

Die Memory-Forge-Release-Vorbereitung lehnt eine zweite Assembly-Datei im selben Prüftreiber-Ordner vor dem Kopieren ab. Die CLI-Gegenprobe zeigte vorher für `.asmdef` und `.asmref` fälschlich Erfolg. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--assembly-dateien-in-prüftreiber-ordnern-339).


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Assembly-Dateien im importierten Memory-Forge-Paket (#339)

Die Release-Vorbereitung weist eine zweite Assembly-Datei im selben importierten Ordner ab. Beide CLI-Gegenproben meldeten zuvor Erfolg und bestehen jetzt. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--assembly-dateien-im-importierten-memory-forge-paket-339).


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5ff31b4410eec6df45d7415a2f92dacc70f8a53e88e104ef4f4e0fd8a7508921 -->

### 2026-12-20 – Dateitypen importierter Assembly-Referenzen (#339)

Die Release-Vorprüfung lehnt importierte `.asmref`-Links und Spezialdateien vor dem Kopieren ab. Beide Gegenproben meldeten vorher Erfolg. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--dateitypen-importierter-assembly-referenzen-339).

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Format von Memory-Forge-Assembly-Referenzen (#339)

Die Release-Vorprüfung bricht bei fehlerhaften `.asmref`-Dateien im Import und in den Prüftreibern ohne Beleg ab. Zehn CLI-Gegenproben waren vor dem Fix rot und bestehen jetzt. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--format-von-memory-forge-assembly-referenzen-339).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Eindeutige Assembly-Felder bei der Release-Vorprüfung (#339)

Die Memory-Forge-Release-Vorprüfung lehnt doppelte JSON-Felder in Assembly-Definitionen und Assembly-Referenzen ohne Prüfbeleg ab. Drei zuvor rote CLI-Gegenproben bestehen. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--eindeutige-assembly-felder-bei-der-release-vorprüfung-339).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Ungültige JSON-Zahlen in Memory-Forge-Assemblies (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:585dd238464c562f69312721596630c8d211d928119ef23d31b14afb011c6e8d -->

Die Release-Vorbereitung lehnt `NaN`, `Infinity` und `-Infinity` in Assembly-JSON ab. Die CLI-Gegenprobe meldete zuvor fälschlich Erfolg und besteht jetzt. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--ungültige-json-zahlen-in-memory-forge-assemblies-339).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:d3b7b7f8ec34e0296b2e78fb0143cc6cecdae6942fe6459b21d96aa52b61fea2 -->

### 2026-12-20 – Dateipfad bei JSON-Decoderfehlern im Release-Staging (#339)

Basis: `f66811d0f1848b371bb9c69b42129aa1a620ff78`. Python 3.14.4: Eine zu große Ganzzahl in einer Assembly-Definition führte auf der Basis zu Exitcode 1 ohne Eingabepfad. Die Gegenprobe bestätigt jetzt Pfad und Exitcode 1 ohne Traceback, Kopien oder Beleg. Der statische Unity/Android-Vertragscheck bestand.

SHA-256: Skript `0d6cb85a26e438fbc2ff805c7ccade3512a9e3693cdcfc2285a8d39a41a46628`, Regressionstest `ec8651e07d04a1ad0f638df041bf3d985db5b12596eb09338d866073609e9008`. Der lokale Neuro Director schlug Tests & Debugging und Android & Release vor; keine Werkzeugausführung. Kein Unity-Build, Gerätetest oder Vergleich der Importzeit. Das private Evidenzlogbuch antwortete mit HTTP 403; Merge- und CI-Belege bei autorisiertem Zugriff dort nachtragen.

### 2026-12-20 – Rekursionstiefe beim Lesen von Memory-Forge-Assemblies (#339)

Die Release-Vorprüfung meldet bei überschrittener JSON-Rekursionstiefe die betroffene Assembly-Datei. Die zuvor rote CLI-Gegenprobe besteht. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--rekursionstiefe-beim-lesen-von-memory-forge-assemblies-339).

<!-- /coderabbit-ai-generated:v1 -->


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Assembly-Ordner im Release-Prüfprojekt (#339)

Die Vorprüfung lehnt Ordner mit Assembly-Endung im Ziel ab. Beide CLI-Gegenproben lieferten zuvor fälschlich einen Erfolgsbeleg und bestehen jetzt. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--assembly-ordner-im-release-prüfprojekt-339).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:78bb03613b0f90f5d4eaebe35233033ed51ce3c4a901af95048b08534bef27a7 -->

### 2026-12-20 – Assembly-Ordner in den Release-Prüfquellen (#339)

Basis: `a911036fbfb47b930939c97c776103789d396a7d`. Mit `Extra.asmdef` bzw. `Extra.ASMREF` als Quellordner brach die CLI erst nach dem Anlegen der Zielordner ab. Die Gegenprobe war für beide Varianten rot; jetzt meldet die CLI den Quellpfad und beendet sich mit Exitcode 1, bevor Zielordner oder Prüfbeleg entstehen. Die Gegenprobe in Python 3.14.4 und der statische Unity/Android-Vertragscheck bestanden.

SHA-256: Skript `5ce94aee998a395a9f334eb815b8cc15582364187844a74d4781bf8f2f773834`, Regressionstest `fd3be9b75fe0e2922a7f1869d7a02b75f875bfd1d6243577605a51f01f1dda0c`. Die lokalen Neuro-Director-Berater für Testing, Tooling und Android/Release enthielten sich (Snapshot `250158a80e6b78e39875fbfc4d06a57b8119508998506540ad961da87dfc368c`); sie führten keine Werkzeuge aus. Das private Evidenzlogbuch ist für diese Integration gesperrt (HTTP 403); bei autorisiertem Zugriff die PR-, CI- und Merge-Belege nachtragen. Kein Unity-Build, Gerätetest oder Importzeitvergleich.


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – C#-Ordner in der Release-Vorprüfung (#339)

Die Vorprüfung lehnt nun auch Ordner mit C#-Endung in Quelle und Ziel ab. Beide CLI-Gegenproben meldeten auf dem alten Skript fälschlich Erfolg. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--c-ordner-in-der-release-vorprüfung-339).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Verlinkte Unterordner im Memory-Forge-Import (#339)

Die Release-Vorprüfung lehnt verlinkte Unterordner im importierten Paket mit Pfadangabe ab. Die CLI-Gegenprobe meldete vorher fälschlich Erfolg; ein lokal kopierter Unterordner bleibt zulässig. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--verlinkte-unterordner-im-memory-forge-import-339).


<!-- coderabbit-ai-generated:v1 -->

### 2026-12-20 – Verlinkte C#-Dateien im Memory-Forge-Import (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1afc48da80345ffa5eff96a2b141c5a0ee7df5382b3a058a9d44f5bc89102c31 -->

Die Release-Vorprüfung meldet verlinkte C#-Quellen im importierten Paket mit Pfad und bricht vor dem Staging ab. Die CLI-Gegenprobe war auf der Basis rot und akzeptiert mit dem Fix weiterhin die lokal kopierte Datei. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--verlinkte-c-dateien-im-memory-forge-import-339).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:147ffb9f520482f960723682a14f597051f4a6253e1e739835df683d1b5b974b -->

### 2026-12-20 – Leere C#-Treiber in der Release-Vorprüfung

Die CLI bricht vor dem Kopieren ab, wenn ein vorgeschriebener C#-Treiber leer ist. Drei leere Pflichtdateien führten auf der Basis zu Erfolg und werden jetzt mit Pfad gemeldet. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--leere-c-treiber-in-der-release-vorprüfung).

### 2026-12-20 – C#-Ordner im Memory-Forge-Import (#339)

<!-- /coderabbit-ai-generated:v1 -->

Die Release-Vorprüfung lehnt Ordner mit C#-Endung im Paket ab. Die CLI-Gegenprobe meldete zuvor fälschlich Erfolg; eine reguläre C#-Datei am selben Pfad bleibt zulässig. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-20--c-ordner-im-memory-forge-import-339).


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – WorldForge prüft Verweise eingebetteter glTF-Bilder

Der Export-Worker lehnt eingebettete Bilder ohne gültigen Verweis auf einen Pufferausschnitt ab. Fünf ungültige Varianten meldeten vorher `ready`; jetzt werden sie als Auftragsfehler aufgezeichnet. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-embedded-image-view-20261221).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Referenzlisten in der Release-Vorprüfung (#339)

Die Vorprüfung lehnt fehlerhafte Referenzlisten in der importierten Memory-Forge-Core-Assembly ab. Drei vorher fälschlich erfolgreiche Varianten werden vor dem Kopieren mit Dateipfad abgewiesen. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-core-reference-list-20261221).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Referenzlisten zusätzlicher Release-Assemblies (#339)

Die Release-Vorprüfung validiert Referenzlisten jetzt auch bei zusätzlichen Assembly-Definitionen im Memory-Forge-Import und in der Treiberquelle. Sechs Gegenproben aus beiden Verzeichnissen lieferten vorher Exitcode 0; nach der Korrektur liefern sie Exitcode 1 mit Dateipfad, ohne Dateien zu kopieren oder einen Erfolgsbeleg auszugeben.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Plattformfilter zusätzlicher Release-Assemblies (#339)

Die Release-Vorprüfung prüft Plattformfilter jetzt auch in zusätzlichen Assembly-Definitionen. Sechs ungültige Fälle lieferten vorher Exitcode 0 und werden nun vor dem Kopieren mit Dateipfad abgewiesen. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-extra-platform-filters-20261221).

<!-- coderabbit-ai-generated:v1 -->

<a id="release-define-constraints-20261221"></a>

### 2026-12-21 – Define Constraints in zusätzlichen Release-Assemblies (#339)

Basis: `0d3050f231fcec44cb4aa9013dfb03796aff5faa`. Die CLI akzeptierte `null`, einen einzelnen String und eine Liste mit booleschem Element als `defineConstraints` im Memory-Forge-Import und in der Treiberquelle. Der Regressionstest zeigte sechs falsche Erfolgsmeldungen. Die Vorprüfung erwartet jetzt eine Liste von Strings und weist die sechs Fälle mit Dateipfad zurück, bevor Dateien gestagt werden oder ein Erfolgsbeleg ausgegeben wird. Eine gültige Bedingung mit Negation und Oder bleibt erlaubt. Python 3.14.4: gezielter Regressionstest und statischer Unity/Android-Vertragscheck bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:9a8ca566ca40c3c89f14041bcb8a0522592def0f9571cd1f3f2eb91820473817 -->

SHA-256: Skript `f8b4d36ea002f8229b00a6718bdaab85bdf7df8aa0e2728aca2fd032f66606b4`, Regressionstest `bbfbb03ff817b6c420f8bceb7618d147e992b93052991880a4b39b81dc01cd97`. Die lokalen Neuro-Director-Berater für Tests, Tooling und Android/Release enthielten sich (Snapshot `7616a66dec8520cc89cc69de82d712cc75caf3e3d84e2fb99184b9bf380104ab`); keine Werkzeugausführung. Das private Evidenzlogbuch verweigert der Integration den Zugriff (HTTP 403); PR-, CI- und Merge-Belege dort bei autorisiertem Zugriff nachtragen. Kein Unity-Import, AAB-Vergleich oder Importzeitvergleich.

### 2026-12-21 – Optionale Unity-Referenzen im Release-Vorabcheck (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:99b0dee267db18e2d5c112cab839ca447daa60b02f62bf4820e6f44d1ea41b14 -->

Der Release-Vorabcheck weist falsch typisierte `optionalUnityReferences` in zusätzlichen Paket- und Treiber-Assemblies vor dem Kopieren ab. Der CLI-Regressionstest wechselte von sechs Fehlfällen auf grün. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-optional-unity-references-20261221).

### 2026-12-21 – Boolesche Schalter im Release-Vorabcheck (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:fba36719ef8acf19d34fd11f6622cb275738daaa2aea88cdd6a27c0aa07625a6 -->

Die Vorprüfung akzeptierte acht fehlerhafte Assembly-Definitionen im importierten Paket und in der Treiberquelle. Sie weist falsch typisierte Schalter jetzt vor dem Kopieren zurück. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-assembly-boolean-flags-20261221).
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:b5d10e9257f785ea15a39cc0f894d9f44193de3c94f2b6e174e73b6f23b9163a -->


### 2026-12-21 – DLL-Referenzen im Release-Vorabcheck (#339)

Die Vorprüfung weist falsch typisierte `precompiledReferences` vor dem Kopieren zurück. Der CLI-Regressionstest reproduzierte sechs falsche Erfolgsmeldungen und bestätigt die Korrektur für Paket und Treiberquelle. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-precompiled-references-20261221).

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-21 – Versionssymbole im Release-Vorabcheck (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:4038fcfb64c75462a3b93bc82963b70604497a4a454ebbdeeab1a2df9cd641b5 -->

Der Vorabcheck lehnt falsch strukturierte `versionDefines` in Paket und Treiberquelle vor dem Staging ab. Der CLI-Regressionstest reproduzierte zehn falsche Erfolgsmeldungen und enthält gültige Gegenproben. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-version-defines-20261221).

### 2026-12-21 – Leere Assembly-Verweise im Release-Vorabcheck

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:849ed5bf3aadb45077c4189591716eb82025067bf056ae309f201e930c841873 -->

Der CLI-Regressionstest zeigte vier falsche Erfolgsfälle im importierten Paket und in der Treiberquelle. Der Vorabcheck lehnt leere Einträge in `references` jetzt vor dem Kopieren ab. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-empty-assembly-references-20261221).

### 2026-12-21 – Einheitliche Referenzform im Release-Vorabcheck (#339)

Der Release-Vorabcheck weist Assembly-Definitionen mit gemischten Namens- und GUID-Referenzen vor dem Kopieren ab. Vier zuvor akzeptierte Fälle werden jetzt abgewiesen; beide einheitlichen Formen bleiben erlaubt. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-reference-forms-20261221).

<!-- /coderabbit-ai-generated:v1 -->


<!-- /coderabbit-ai-generated:v1 -->


<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – GUID-Format im Release-Vorabcheck (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:3d550f0cc912328f27304a86d25c78c3b3bf04774242e46642f213aeac9a2b18 -->

Der Vorabcheck lehnt ungültige GUID-Verweise in `.asmdef` und `.asmref` vor dem Kopieren ab. Zwölf zuvor als erfolgreich gemeldete CLI-Fälle werden jetzt mit Dateipfad abgewiesen. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-assembly-guid-format-20261221).

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:85302878298a368fdb9b7c28fe367845fde04b07423c665154be6e9c6b227c02 -->

### Release-Vorabcheck: Verlinkter Tools-Ordner (#339)

Die CLI akzeptierte einen verlinkten Checkout-Ordner `Tools` und kopierte dadurch externe Treiberquellen. Sie prüft den Ordner jetzt vor dem Kopieren und beim erneuten Quellscan. Der zuvor rote Regressionstest und 175 gezielte Tests bestanden. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-linked-tools-20261221).

### 2026-12-21 – Doppelte Assembly-Namen im Release-Vorabcheck (#339)

<!-- /coderabbit-ai-generated:v1 -->

Der Vorabcheck erkennt Assembly-Namen auch bei unterschiedlicher Groß- und Kleinschreibung als Duplikate. Drei CLI-Fälle meldeten vorher Erfolg; jetzt nennen sie beide Dateien und brechen vor dem Kopieren ab. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-assembly-name-case-20261221).

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

### Release-Vorabcheck: kollidierende Treiberpfade (#339)

Der Vorabcheck weist Dateien und Ordner mit kollidierender Groß- und Kleinschreibung vor dem Kopieren ab. Beide CLI-Regressionsfälle meldeten vorher Erfolg und bestehen nach der Korrektur. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-driver-path-case-20261221).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Schreibweise des Release-Staging-Ordners (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:cc9fb2ca50b6479c7b350cca3539e3ddff8def8abc941e392a7a7772bc2d5f6b -->

Der Vorabcheck weist Dateien und Ordner mit abweichender Schreibweise von `Assets/ForgeReleaseVerification` ab. Beide CLI-Gegenproben lieferten vorher einen Erfolgsbeleg und bestehen nach der Korrektur. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-staging-root-case-20261221).

### 2026-12-21 – Pfadkollisionen im importierten Release-Paket (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:98f27b7e6c6d6c85509c689beda16323efe6abd9599ddb3bb61d1e625c882577 -->

Der Release-Vorabcheck erkennt kollidierende Schreibweisen von Quelldateien und Ordnern im importierten Memory-Forge-Paket. Beide zuvor fälschlich erfolgreichen CLI-Tests brechen vor dem Kopieren ab. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-imported-compile-path-case-20261221).

### 2026-12-21 – Doppelte Importordner im Release-Vorabcheck (#339)

Der Vorabcheck weist abweichende Schreibweisen von `AshenCrypt` und `MemoryForge` ab. Zwei CLI-Gegenproben lieferten vorher einen Erfolgsbeleg; jetzt nennen sie beide Pfade und brechen vor dem Kopieren ab. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-import-roots-20261221).

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Alias eines Compiler-Ordners im Release-Import (#339)

Der Vorabcheck meldet zwei nur in der Schreibung verschiedene Pfade auch dann, wenn nur einer Kompilierungsquellen enthält. Der CLI-Regressionstest reproduzierte vor dem Fix einen falschen Erfolgsbeleg; danach bricht die Vorbereitung vor dem Kopieren mit beiden Pfaden ab. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#release-import-compile-folder-alias-20261221).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Compilerordner im Release-Quellbaum (#339)

Die Release-Vorabprüfung weist abweichend geschriebene Ordner neben einem Compilerordner zurück. Der CLI-Test reproduzierte zuvor einen falschen Erfolgsbeleg; mit der Korrektur meldet er beide Pfade und bestätigt, dass kein Staging-Ordner angelegt wird.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:271c746d2e46f333c40557369da7b9ceb138e839b520d3643f3b6b14ed217815 -->

### 2026-12-21 – Weniger Ordnerauflistungen im Release-Vorabcheck (#339)

Die Aliasprüfung verwendet die Einträge des bestehenden Quellscans. Bei 128 Treiberordnern wird der gemeinsame Elternordner einmal statt zweimal aufgelistet. Die 184 gezielten Vorabtests und der statische Unity/Android-Vertragscheck bestanden.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-21 – Krypta, Beute und Questanzeige (#532)

Verwundete Monster bleiben im Kampf. Regel 9 berücksichtigt Herkunft, Angriffstempo und Jäger. In der Krypta wechselte das Ziel während der Wuchtvorbereitung. Ein Mehrfachtreffer desselben Pfeils ließ sich nicht belegen. Die Questmeldung brauchte 280 statt 212 Einheiten und bricht jetzt um. Zweimal 34.775 Core-Prüfungen und drei Krypta-Fälle in Pallisade bestanden.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Schnellere Zielprüfung im Release-Vorabcheck (#339)

Die Aliasprüfung vergleicht Dateinamen je Ordner. Mit 10.000 synthetischen Metadateien sank die mediane Laufzeit des Zielscans von 168,90 auf 31,28 ms. Die Aliasdiagnosen blieben identisch, 99 Vorabtests und der statische Unity/Android-Vertragscheck bestanden. [Prüfprotokoll](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-21--schnellere-zielprüfung-im-release-vorabcheck-339).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Gemeinsame Elternpfade im Forge-Zielscan (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:e8c88146d8525ab6d8266105c41c38b143c5cae0a1754dbf015828e93f5d12f9 -->

Der Zielscan erfasst bereits bekannte Elternpfade nicht erneut. Bei 5.000 synthetischen Dateien sank der Median von 265,86 auf 147,17 ms; Alias- und Altdateimeldungen blieben gleich. Alle 99 gezielten Vorabtests und der statische Unity/Android-Vertragscheck bestanden.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:265a6d178d3d13f75521bb525a4779a8221b9d07f5c0254d0b387c506c4f1f97 -->

### 2026-12-21 – Vorhandene Forge-Zieldateien mit einer Metadatenabfrage prüfen (#339)

Der Forge-Vorabcheck ermittelt Existenz und Dateityp vorhandener Zielquellen in einem Zugriff. Bei 5.006 wiederverwendeten Dateien sank der Median von 1.106,34 auf 1.063,02 ms; alle Vorbereitungsergebnisse stimmten überein. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#2026-12-21--vorhandene-forge-zieldateien-mit-einer-metadatenabfrage-prüfen-339).

### 2026-12-21 – Eine Metadatenabfrage pro Forge-Quelldatei (#339)


<!-- /coderabbit-ai-generated:v1 -->

Der Forge-Vorabcheck ermittelt Links und reguläre C#-Quelldateien mit einer Metadatenabfrage pro Datei. Bei 5.000 synthetischen Dateien sank der Median von 110,741 auf 103,064 ms; Dateilisten und Fehlermeldungen blieben gleich.

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-21 · Questanzeige und Menütexte auf kleinen Bildschirmen (layout-96c9d547)

Quest- und Lagertexte teilen sich den Platz mit festen Bedienflächen. Die Standardschrifthöhe konnte im englischen Ziel eine Zeile verschlucken. Nach Messung der tatsächlichen Zeichen bestanden in Pallisade drei Layout-Tests für DE/EN, sechs Ansichtsgrößen und sieben Reiter. Kein Gerätetest.

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Forge-Staging in vorhandener Quellreihenfolge (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:ecea9ae64476352566fbb976abb808ea56c260e393594f52229752686fb62c65 -->

Der Release-Vorabcheck behält für fehlende Dateien die sortierte Quellreihenfolge bei. In 24 synthetischen Messpaaren mit 10.000 Pfaden (5.000 fehlend) sank der Median für Auswahl und Nummerierung von 33,185 auf 3,883 ms. Reihenfolge und Nummern blieben gleich.

### 2026-12-21 – Eine Dateitypabfrage pro Forge-Zielordner (#339)

Die Vorabprüfung liest den Dateityp je geplantem Zielordner einmal. Bei 3.000 vorhandenen Ordnern sank der Median von 22,887 auf 14,223 ms. Fehlende Ordner bleiben zulässig; Dateien und Symlinks lösen dieselben Fehler aus.

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Forge prüft Assembly-Ordner ohne zweiten Quelllauf (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:57d1443ecdc9bdae6c6fbcb3a28ec0565f3a9388cfeb3a9cab358b2e42593a32 -->

Der Forge-Vorabcheck sammelt Assembly-Dateien beim Lesen der Quellen und prüft danach deren Ordner in derselben Reihenfolge. Bei 10.006 synthetischen Eingaben sank der Median des Prüfabschnitts von 132,676 auf 124,844 ms; Prüfsummen, Assembly-Zuordnung und die Konfliktdiagnose blieben gleich.

### 2026-12-21 – Forge gruppiert Quellordnernamen in einem Durchgang (#339)

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:cab365d8c47614ff96941bc2290ad82376f929421c47e4a26e78b92325f0df7b -->

Der Forge-Vorabcheck berechnet die Schreibweise jedes Eintrags für den Vergleich einmal. In 40 Messpaaren mit 3.500 Quellordnern sank der Median des Quellscans von 50,532 auf 49,461 ms. Die 350 Compile-Pfade und vier Fälle mit abweichender Schreibweise lieferten dieselben Ergebnisse; 99 Staging-Tests und der statische Unity/Android-Vertragscheck bestanden.

### 2026-12-21 – Forge verwendet Quell- und Zielpfade erneut (#339)

Beim Forge-Vorabcheck werden Quell- und Zielpfade einmal gebildet. Bei 5.006 wiederverwendeten Compile-Eingaben sank der Median in 16 synthetischen Messpaaren auf tmpfs von 1.047,320 auf 965,152 ms. Reihenfolge und Prüfsummen blieben in allen Durchläufen gleich.

<!-- /coderabbit-ai-generated:v1 -->


<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:72a296c88e963b22829f0c26e4d0dcb76e76ee7eaff6863d4206c7f0ed7edd27 -->

### 2026-12-21 – Forge prüft Zielordner direkt nach Pfadteilen (#339)

Der Forge-Vorabcheck sortiert vorhandene Pfadteile, bevor er Zielpfade erzeugt. Bei 2.020 geplanten Ordnern sank der Median für einen teilweise vorhandenen Baum von 14,585 auf 2,848 ms; fünf Vergleiche mit der Basis lieferten dieselben Ergebnisse oder Diagnosen.

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c82d77d1dadc7479c1a72368ecd61de724caf9a5e6edb627102ac4536702c213 -->

### 2026-12-21 – Forge-Importscan verwendet einen Pfadpräfix pro Ordner (#339)

Der Vorabcheck baut relative Namen für den Compile-Index und die Aliasprüfung aus demselben Ordnerpräfix. Der Median im synthetischen Importscan sank von 118,369 auf 81,871 ms; das Ergebnis und sechs Konfliktdiagnosen blieben gleich. [Messung und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#forge-import-scan-prefix-20261221).


<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Forge-Beleg verwendet einen festen Pfadpräfix (#339)

Der Forge-Vorabcheck serialisiert bereits geprüfte relative Eingabepfade mit einem gemeinsamen Zielpräfix. Die Belege blieben im Vergleich für POSIX- und Windows-Pfadformate identisch; bei 10.000 synthetischen Einträgen sank der Median der Belegerstellung von 72,078 auf 10,662 ms.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:1f38fe1b99bc01529d9a140b828ff587b35642ca8edceb3a9d71816edc131793 -->

### 2026-12-21 – Forge weist leere Assembly-Namen ab (#339)

Der Release-Vorabcheck lehnt Assembly-Definitionen mit reinen Leerzeichen im Namen ab. Die CLI-Gegenprobe erhielt vor der Korrektur einen Erfolgsbeleg. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#forge-blank-assembly-name-20261221).

<!-- /coderabbit-ai-generated:v1 -->


<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – Forge überspringt Pfadpräfixe in reinen Asset-Ordnern (#339)

Der Importscan berechnet den Pfadpräfix erst bei einem Compile-Kandidaten oder einem Namenskonflikt. Im synthetischen Lauf mit wenigen Compile-Dateien sank der Median von 67,329 auf 36,241 ms. Alle 100 Forge-Vorabtests bestanden. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#forge-sparse-import-prefix-20261221).
<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – WorldForge verlangt einen MIME-Typ für eingebettete glTF-Bilder

Vier unvollständige Bilddefinitionen wurden vor der Korrektur als fertige Exporte gemeldet. Der Worker lehnt sie jetzt ab. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-embedded-image-mime-20261221).

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – WorldForge prüft die Anzahl der Sparse-Einträge

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:643930dee189b4bbdc2b092f53231df8c28d0855702e740e886b7ee2f39775ec -->

Sechs ungültige glTF-Exporte wurden zuvor als fertig veröffentlicht. Der Worker lehnt ungültige Anzahlen für Sparse Accessors jetzt ab; 32 gezielte Prüfungen bestanden. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-sparse-count-20261221).

### 2026-12-21 – WorldForge validiert Sparse-Indizes vor der Veröffentlichung

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:77b34e056cc2785bf9d48dee78f8b5a2e9484c1541cf73e222d778f215daa385 -->

Der Worker fängt neun zuvor als fertig gemeldete glTF-Fehlerfälle bei Typ, Offset oder Bytebereich ab. 33 gezielte Tests bestanden. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-sparse-indices-20261221).

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-21 – WorldForge prüft Sparse-Pufferansichten

Vier fehlerhafte Exporte wurden zuvor als fertig veröffentlicht. Der Worker weist `byteStride` und `target` in den Pufferansichten der Sparse-Indizes und -Werte ab. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-sparse-view-properties-20261221).

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

### 2026-12-21 – WorldForge prüft Bytebereiche von Sparse-Werten

Acht ungültige glTF-Exporte wurden zuvor als fertig gemeldet. Der Worker prüft jetzt Offsets und die Länge der Ersatzwerte. 13 Tests der Blender-Warteschlange bestanden. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-sparse-values-range).
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:cccb27b1fb2678e016fca028a60902a45f5caf96cd512fee3407e70fe8790009 -->


<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:d733215625c97911306a77ebc6e1f49310240b264301b903386e0484a0e91590 -->

### 2026-12-22 – WorldForge prüft die Werte von Sparse-Indizes

Drei fehlerhafte Exporte mit doppelten, absteigenden oder zu großen Indizes wurden zuvor als fertig veröffentlicht. Die Warteschlange weist sie jetzt ab. 35 gezielte Prüfungen bestanden. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-sparse-index-values-20261222).

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-22 – WorldForge akzeptiert glTF-Sparse-Zählwerte wie `1.0`

Vier gültige Prüffälle scheiterten vor der Korrektur und bestehen jetzt. Sparse- und reguläre Accessors verwenden dieselbe Prüfung für positive Ganzzahlen. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#worldforge-sparse-integral-counts-20261222).

<!-- /coderabbit-ai-generated:v1 -->

### 2026-12-22 – Alte Mühle, Serachs Funken und die Menschen auf der Aschestraße

Gischt folgt dem Rad, die Flamme dem Queststand und die Figuren ihrer Situation. Im pausierten Test braucht der Jäger den eigenen Straßenschritt und eine eingerichtete Kamera vor dem Dank. 13 verschiedene PlayMode-Fälle auf Pallisade über beide Läufe bestanden. [Prüfbelege zu PR #850](docs/evidence/quality-sky-20261116/logbook-handoff.md#lights-mill-850-20261222).

### 2026-12-22 – Glutklamm mit freiwilligem Duell auf Ebene drei

Der Dämon behält bei der Verwandlung seine Wunden. Der Jäger darf den Hellborn Warlord nicht in den Hauptweg ziehen. Beide Wege bestanden im Unity-Editor auf Pallisade, der zugehörige Quellstand bestand 35.055 Core-Prüfungen. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#glutklamm-20261222).

### 2026-12-23 – Pallisade integriert Kampfregeln 10, Kryptagegner und Kamera

Der Wald-Rückweg behält sein Trefferbudget mit höchstens 12,5 % zusätzlichem Schaden; Abwehr und der Bär bleiben unverändert. Drei neue Kryptagegner behalten Altspielstände; die Kamera prüft beide Ausweichseiten und meldet Eingabe und Minimap den sichtbaren Winkel. Original-Pallisade: 37.197 Core-Prüfungen im Play-Profil, 29/29 Kamera, 1/1 Balance und 1/1 Kryptagegner. [Prüfbelege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#pallisade-whole-integration-20261223).

### 2026-12-23 – DuskbaneCastle im Release (#333)

Die Burg kehrt in den Play-Build zurück. Ihr einziges Material mit dem HDRP-ShaderGraph `S_Master.shadergraph` (fehlende SubGraphs, Import-NullReference) nutzt jetzt URP/Lit, der defekte Graph ist gelöscht; der neue EditMode-Test `VisualsShaderImportEditModeTests` prüft die Shader unter `Resources/ARE/Visuals` und DuskbaneCastle. Die Release-Vorlage hält nur noch Immergrün zurück. Offizieller Build 1.0.18 (`f358605c`): AAB 1.238.969.981 Byte, Log-Guard 0, 38.975 private Inputs inkl. 1.472 aus DuskbaneCastle, kein Play-Upload. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#duskbanecastle-release-333-20261223).

### 2026-12-23 – Flaschen-Upgrade und Sammelstellen (#277)

Der Held verbessert seine Heiltrank-Flasche jetzt selbst (Owner-Freigabe 23.12.: Variante Mittel, ≈16 h gesamt). Bernstein (Holzfällen ab 10, 4 %), Raustein (Bergbau ab 20, 5 %, 1 ergibt 2 Scherben) und Hartfell (Kräuterkunde ab 30, 50 %, 12 ergeben 1 Hartfellleinen, daraus 1 Ummantelung) sind Nebenfinde der Sammelkünste; ihre Fundrolle hängt nur am Seed, nie an der Stufe. Die Flasche steigt an der Glockenlaterne (Taste U oder Button) mit 3 Bernstein, 4 Bernstein + 6 Scherben, 1 Ummantelung auf 1/2/4/6 Ladungen; das Crafting-Token wächst auf Version 3 mit Leser für 1 und 2, eine unlesbare crafting-Sektion wird abgelehnt statt verworfen. Im Wildwood plant der Core aus dem Höhenraster neun Sammelstellen (drei niedrigste = Holz, drei höchste = Hartfell „ganz oben“, dazwischen Erzadern), je drei Aktionen, Sektion `wildwood-gathering.v1`, Rückkehr an der Rast; die Darstellung sind Platzhalter aus Primitiven. 37.059 Core-Prüfungen grün (`FlaskUpgradeTests`), Wolfram: 0,96/3,73/11,14 h bis zu den Stufenschwellen. [Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md).

### 2026-12-24 – Mill-PlayMode nur mit Renderdrosselung (#864)

Der 200-ms-Ansatz blieb wegen des Eingabetakts verworfen; PR #864 drosselt nur die Stamp-Kamera. Im einzelnen vergleichbaren CI-Paar sank der Mill-Test von 139,61 s auf 81,82 s bei jeweils 2.458 Frames, 189 Taps und Krypta-Tick 769. Das ist ein beobachteter Lauf, keine Benchmark-Reihe; 149 PlayMode-Skips bleiben ungeprüft. [Handoff und Prüfbelege](docs/evidence/quality-sky-20261116/logbook-handoff.md#mill-playmode-render-throttle-pr864-20261224).

- 2026-12-24 [#180 · PR #866] Serachs Chronik, Erwachen, Eid, Glocke und Lebenswege an das bestehende Archiv angebunden. Erst Lesen plus Warnung öffnet die Königinfrage, die Flammenwahl entscheidet nicht über den Tod. [Core f9850646](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/51524029149) mit 37.147 Assertions und Guard grün, private Sichtprüfung offen.

- 2026-12-24 [#180/#267] Die echte Blue-Olive-URP-Buchpultvariante wird gezielt ausgewählt. Glockenquest ohne künstlichen Schmiedebeleg: 37.154 Core-Prüfungen bestanden; privater Modellimport und neue Sprachaufnahmen bleiben getrennte Abnahmen. [Nachtrag](docs/evidence/serach-180-20261224/acceptance.md#fortsetzung-2026-12-24).

- 2026-12-24 [#267] Glockenhof: Wiederherstellung und nur Mitternacht am bestehenden 24-Minuten-Himmelstakt läuten; Stille bleibt still, Zerstörung lässt vier Bronzetrümmer am Turmfuß, ohne passageblockierenden Collider. 3/3 echte Pallisade-PlayMode-Fälle auch nach Review-Korrektur bestanden; aktiver Glockenton übersteht konkurrierende Schritte, Core/Save unverändert. [Prüfbelege und Grenzen](docs/evidence/serach-267-20261224/acceptance.md).

- 2026-12-24 [#869] Schwarze Raben: nur die bewusst stille oder endgültig zerstörte Glocke öffnet Rabentods Schutzquest. Leben–Tod–Traum öffnet die physische Kammer unter dem Turm; keine automatische Mitgliedschaft, Wiederherstellung der Glocke oder neue Core-Autorität. Das Originalgedicht wird in der nicht überspringbaren Zwischensequenz präsentiert, als stille Zwischenfassung bis zur Sprecheraufnahme. 37.187 Core-Prüfungen grün; externer Medienzeitgeber und abgeschaltete verdeckte Weltkamera ergeben 3/3 echte Pallisade-PlayMode-Fälle ohne Skip (beide Filme bis Frame 1516). Review-Nachprüfung 3/3 grün (Steinboden und tatsächlicher Film); zusätzlicher realer 0,4-s-Frame-Storyboard-Test grün (5 Strophen, 62,53 s). [Prüfbelege und Grenzen](docs/evidence/serach-869-20261224/acceptance.md).

- 2026-12-24 [#871] Ressourcenland: eigenes vollständiges Expedition-HUD mit echten Vitalwerten und vorhandener Bedienung, sichtbare Wegoberfläche statt 48 mm eingesunkener Figur, neutraler Stein statt privater Farbpaletten-Textur. Native Pallisade 7/7 Routenfälle und 1/1 Steinfälle ohne Skips, 37.187 Core-Prüfungen grün. Review: 8/8 Übersetzungsprüfungen und 1/1 nativer Speicherfehler-Test grün. Gegnerverteilung unverändert; weitere Begegnungen sind eine gesonderte Designentscheidung. [Prüfbelege und Grenzen](docs/evidence/resource-land-871-20261224/acceptance.md).

- 2026-12-26 [#881 · PR #893, QA-Teilpaket] Privates Quellmanifest und APK-Stamp an dieselben gelesenen Bytes gebunden. Ausgabeort bis zur Bestätigung geprüft, doppelte ZIP64-Größen abgeglichen. Lokal je 32 Identitäts- und 31 APK-Tests auf Python 3.10–3.12 sowie 37.432 Core-Prüfungen bestanden. [Handoff](docs/evidence/quality-sky-20261116/logbook-handoff.md#build-identity-881-20261226). Builder und Geräteabnahme bleiben offen.

- 2026-12-27 [#881 · Lokale Unity-Pakete] Die Eingangsprüfung bindet ein ausdrücklich gewähltes lokales Paket an Manifest, Lockdatei und Paketinhalt. Der erste reale Durchlauf scheiterte am externen Editorpaket. Mit Bindung wurden 44.672 Eingaben zweimal gelesen. Je 119 Vorprüfungen in drei Python-Versionen bestanden auf Prüfbaum `88a46fd0` einschließlich versteckter Einträge. [Nachweis](docs/evidence/quality-sky-20261116/logbook-handoff.md#lokale-pakete-881).

- 2026-12-27 [#878 · Rückweg von Aschenzoll] Der neue PlayMode-Test sichert den Heimweg eines älteren Spielstands mit abweichender Dorfkennung ab. Vor der Korrektur fehlte der Wildwald am Wegende. Nach der Korrektur stimmten Dorfkennung und Position auch nach dem Neuladen. [Vergleich und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#nordweg-878-20261227).

- 2026-12-27 [#881 · Gerundete Distanzanzeige] Der Wächter verwendet den letzten Meldungstext weiter, wenn sich die gemessene Entfernung ändert und die Anzeige gleich bleibt. Beim Wechsel zwischen 2,91 und 2,92 m sank die Zahl der in Unity erfassten Allokationen von 2.401 auf eine wie im Kontrolllauf. [Messung und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#distanzanzeige-881-20261227).

- 2026-12-27 [#878 · Oberer Klippenweg] Drei PlayMode-Fälle sichern den Aufstieg mit Brief, den Abstieg nach Torschluss und die Sperre ohne Brief. Die frühere Dorfvorlage kann den Aufstieg seit der Queständerung nicht mehr auslösen. In Unity bestanden alle drei Fälle mit gehaltener Eingabe und erneut gelesenem Spielstand. [Nachweis und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#klippenbrief-878-20261227).

- 2026-12-28 [#339 · Build-Prüfung] Die optionale Prüfung `--unity-run` erkennt einen gescheiterten Unity-Build trotz Exit 0. Bei zwei Durchläufen mit vier archivierten Vorgängen wurde jeweils nur der fehlgeschlagene Versuch abgewiesen. [Belege und Grenzen](docs/evidence/quality-sky-20261116/logbook-handoff.md#batchlauf-339-20261228).

- 2026-12-28 [#878 · Rückweg aus Immergrün] Der Vorlagenspeicher hält verlassene Stadtfelder nicht mehr fest. Bei gleicher Kamerapose am Tor blieben nach dem Entladen im Test null statt acht Vorlagen gebunden. Direkt nach der Rückkehr blieb der gemessene Texturspeicher gleich. [Unity-Vergleich](docs/evidence/quality-sky-20261116/logbook-handoff.md#stadtfelder-878-20261228).

- 2026-12-27 [#881 · Leistungsdiagnose] Der Neuro-Wächter formatiert nur auffällige Werte und verwendet gleichbleibende Meldungen erneut. In Unity verursachten 1.200 unauffällige Beobachtungspaare zuvor 8.400 zusätzliche Zuweisungen, danach keine. Vier PlayMode-Fälle und 37.776 Core-Prüfungen bestanden. [Nachweis](docs/evidence/quality-sky-20261116/logbook-handoff.md#watcher-881-20261227).

- 2026-12-26 [#881 · Paketprüfung] Die Build-Prüfung liest zusätzlich AAB und Windows-ZIP und weist mehrdeutige Kennungen schon vor dem Build ab. Sieben kollidierende Eingaben wurden zuvor akzeptiert. Auf Basis `ee748d7c` je 114 Vorprüfungen unter Python 3.10–3.12 und 37.432 lokale Core-Prüfungen bestanden. [Prüfgrenzen und Übergabe](docs/evidence/quality-sky-20261116/logbook-handoff.md#player-receipts-881-20261226).

- 2026-12-26 [#878, PR #879] Begehbarer Dorf–Wildwald-Übergang, alte Reise- und Sammelstände sowie mobile Anzeige. Der Rückweg sprang vom Radius zum Brückenende. Auf 66294d5 zweimal 0/7 Schrittüberschreitungen, 37.630 Core-Prüfungen mit privaten Karten. HUD-Folgepatch isoliert 4/4 DE/EN-Meldungspaare. Review am 27.12. begrenzt den Klippenschritt auch in Kurven und bereinigt abgebrochene Reisen. Beide Klippenwege zweimal mit jeweils 12.310 Schritten im Limit, 37.717 Core-Prüfungen mit privaten Karten bestanden. Vollständige native Abnahme, Lenovo und Veröffentlichung offen. [Übergabe](docs/evidence/quality-sky-20261116/logbook-handoff.md#übergang-und-mobile-anzeige-in-pr-879).

- 2026-12-27 [Boneforged] Sechs Waffen können auf den ersten beiden prozeduralen Krypta-Ebenen fallen. Der bisherige Wurf entscheidet weiter über Menge und Seltenheit. Auf Pallisade bestanden 37.309 Core-Prüfungen und zwei gezielte PlayMode-Tests. [Nachweis](docs/evidence/quality-sky-20261116/logbook-handoff.md#boneforged-20261227).

- 2026-12-28 [#878] Die Starttests binden vor Awake einen eigenen Prüfslot und entladen ihre Szene vor dem Aufräumen. Vorher blieb ein regulärer Charaktereintrag im getrennten Testprofil. Danach bestanden alle vier Tests ohne verbleibenden Charaktereintrag. [Nachweis](docs/evidence/quality-sky-20261116/logbook-handoff.md#starttests-im-eigenen-speicherplatz).

- 2026-12-28 · Vergleich vor Unity 6.7. Der Entwurf für durchgehende Hof- und Dorfgebäude kompiliert mit 6000.6.8f1. Der ältere Grafiklauf lädt beim Außenübergang erneut eine Szene. Im Vergleichsstand 02795144 ist außerdem die Metadatenprüfung rot. [Prüfstand und offene Geräteabnahme](docs/evidence/quality-sky-20261116/logbook-handoff.md#vergleich-vor-unity-67).

- 2026-12-28 · [#878 und #331] Die Kamera behält am Kryptaausgang die Füße im Bild. Beim Eintritt auf den Pilgerweg zeigte der Held 1,2392 m in einem Schritt, nach der Korrektur höchstens 0,6200 m. Drei Torprüfungen in Unity 6000.7.1f1 bestanden. Der Hofkorridor bleibt offen. [Nachweis](docs/evidence/quality-sky-20261116/logbook-handoff.md#schritte-am-glockenhof).

- 2026-12-29 · [#280 und #878] Der Herrenhaus-Test prüft nach dem Wechsel auf Unity 6.7 beide Ziegelwände gegen die neuen und die bisherigen Prüfsummen. Nur die URP-Materialversion änderte sich. Mit lizenzierten Dateien bestanden zweimal beide Tests. [Nachweis](docs/evidence/quality-sky-20261116/logbook-handoff.md#herrenhaus-nach-dem-wechsel-auf-unity-67).

- 2026-12-29 · [#878] Im Glockenhof hält auch ein fast gerader Schritt die 620 mm ein. 8 mm seitwärts ließen vorher 620 mm vorwärts zu. Der neue Test scheiterte zweimal und bestand nach der Korrektur mit beiden Lenkrichtungen in je zwei Core-Läufen mit und ohne private Karten.

- 2026-12-29 · [#878] Die Brücke zeigt den letzten Uferschritt und prüft die aktuelle Richtung beim Übergang. Beide gehaltenen Wege sprangen in Unity erst 1,24 m und blieben im ersten Korrekturlauf unter 620,011 mm. Umkehren zum Wald scheiterte im Core an der Rückwegmarkierung. Alle acht Fälle bestanden nach der Korrektur zweimal.

- 2026-12-29 · [#878] Android prüft vor der Szenenvorbereitung, ob die privaten Weltdateien, das kompilierte Profil und die Zieleinstellungen zusammenpassen. Ohne Open-World-Schalter geriet der Wald als dritte Szene in die Liste. Der identische Testfall wird jetzt abgewiesen. Auf c878b3fe bestanden 4/4 native EditMode-Tests sowie je zwei Core-Läufe mit und ohne private Karten. Kein Geräte- oder Releasebeleg.

- 2026-12-29 · #878 · An der Kapellenwand hält die Außenkamera Kopf und Brust im Bild, wenn die ganze Figur nicht hineinpasst. Der Dorftrace vergleicht jedes Kamerabild mit der Aufzeichnung. Auf c1e9d724 plus 193c5e0f bestanden 32/32 native Fälle, bei Tick 198 waren 20.566 Brustpixel sichtbar. Core je zweimal 37.983 und 38.637. Gesamtweg und Lenovo bleiben offen.

- 2026-12-30 · #878 · Nach dem Anhalten prüft die Außenkamera den Bildausschnitt erneut, wenn der Abstand im Leerlauf sinkt oder ein Hindernis zurückkehrt. Auf 7d501c14 traten drei Fehler zweimal auf. Auf 5e320ad5 bestanden mit unveränderten Tests 46/46 Kamerafälle und 388/540 PlayMode-Fälle, 152 übersprungen. Core 37.983. Nativer Rundweg und Lenovo bleiben offen.

- 2026-12-30 · #878 · Hof und Dorf prüfen beim Aufbau des Bodens dieselben sichtbaren Quellen wie die Wegbiegung. Deaktivierte Eltern, reine Schatten und Materiallücken erzeugten in neun Fällen unsichtbare Kollisionsflächen. Auf 58714e3f bestanden 20/20 Bindungsfälle und 408/560 PlayMode-Fälle, 152 übersprungen. Die echte Außenstrecke bleibt offen.

- 2026-12-30 · #935–#939 · Die Bodenprüfung erfasst jede Kameraeinreichung mit 75 mm Toleranz. Liegt der ruhende Held im Dialog hinter der Kamera, genügt dort die zugeordnete tragende Fläche. Beim Wechsel zurück ins Gameplay muss dieselbe Fläche wieder sichtbar sein. Die Schrittmessung zählt einmal je Gameplay-Frame. Auf 6a1e215f verglich der Brücken-Kaltstart verschiedene Core-Ticks. Auf 5b69d5b9 bestanden 6/6 native Pallisade-Fälle, einschließlich des identisch rückgelesenen Spielstands von Tick 75 bei Tick 78. Größter Schritt 0,6200 m. [Evidenz](https://github.com/OuroborosCollective/evidenz-logbuch/blob/83c5158ed9ae42229e5592562e0d253dd05796e1/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/entries/20261230T1425Z-935-939-boden-kamera-brueckenspeicher-5b69d5b9.md). Nach weiteren Reviews wurden ein Kamerasprung von 0,409 m und eine veraltete Bodenreferenz reproduziert. Auf fa909a36 bestanden 64/64 private Unity-Fälle und 78 Spurlesertests. [Nachprüfung](https://github.com/OuroborosCollective/evidenz-logbuch/blob/210c03f3b500907471922bd4e528465f0af2ad06/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/entries/20261230T1458Z-935-kamera-hof-rueckweg-spur-fa909a36.md).

- 2026-12-30 · #878 · [#940](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/940) hält den Dorfsteinbogen offen und prüft die vorbereiteten Dorfmodelle vor dem Android-Build. In 45 Kamerabildern sanken blockierte Proben von 152 auf 0. Auf a0acb20b bestanden 2/2 private Unity-Tests und 38.458 Core-Prüfungen. [Nachweis](https://github.com/OuroborosCollective/evidenz-logbuch/blob/dd88424206a881499dd079edf2b480cd27721cec/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/entries/20261230T1600Z-878-dorf-steinbogen-940-a0acb20b.md).

- 2026-12-30 · #878 · [#941](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/941) prüft den vollständigen Außenweg und korrigiert Schrittlänge und Bodenkontakt an Aschestraße und Mühle. Ein bestandener Spieltest hatte 142 Bilder ohne Boden übersehen. Auf 656b949c bestanden zweimal 38.486 Core-Prüfungen und beide Pallisade-Rundwege mit 1.328 und 1.973 vollständig zugeordneten Spielbildern. [Nachweis](https://github.com/OuroborosCollective/evidenz-logbuch/blob/b2918da29b4bb016673494efbdddeb439701fe96/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/entries/20261230T2037Z-878-rundwege-656b949c-elf-uebergaenge.md). Siedlungswege, Leistung und Lenovo bleiben offen.

- 2026-12-30 · SOFA · AGENTS.md erlaubt eigenständige, anonymisierte und unabhängig geprüfte Erkenntnisse. Die Freigabe schützt interne Logik und gilt nur für SOFA. GitHub-Rücklesen auf d30e37207d12 bestätigte den unveränderten Alttext und die neuen Grenzen. Kein Laufzeit- oder Gerätenachweis.

- 2026-12-30 · Android-Release-Quellnachtrag auf `cdf86107` (unveränderte neun Quellpfade des versiegelten `a89064b6`-Kandidaten): Der URP-Guard akzeptiert nur die geprüfte, eng begrenzte Unity-6.7-Paketprojektion und restauriert die Quellen; die Eintrittsprüfung verwendet die echte Ankunfts- und Kameradarstellung. Die vorherigen isolierten nativen Nachweise für genau diese drei Dateien umfassen 27/27 EditMode-Fälle (R5 XML SHA-256 `9f26e06b5a4f6316dcc9b35422b293b29cb63f9a2250b1e1dafdf2fe3205e12b`) und 10/10 PlayMode-Fälle (R3 XML `ad353ce198514298509c0e5c132c310903936eac610554714b2f0f5ca0143506`). Der separat neue Medium-Qualitäts-Transaktionspfad soll den nativen Editorzustand, die vollständige Plattformliste und Quelldatei bei Erfolg wie Ausnahme exakt restaurieren oder den Build sperren. Fünf neue reale Editor-Testfälle und ein separater lizenzierter GitHub-EditMode-Gate (32 erwartete Fälle, ausschließlich der dokumentierte private Launcher-Grafikfall darf fehlen) sichern den Nachlauf; 97/97 Offline-Prüfungen des Receipts und bisherigen PlayMode-Validators sowie 83/83 Spurleser-Regressionen von #941 auf der frischen Basis bestanden. Der echte öffentliche Core wurde mit SDK 8.0.428, 0 Warnungen/Fehlern gebaut und einmal mit 38.486/38.486 Prüfungen ausgeführt; der zweite Determinismus-Nachlauf wird separat protokolliert. Der neue kombinierte Baum wurde noch nicht nativ in Unity kompiliert oder ausgeführt; GitHub-Gates, erneuter signierter Build und Lenovo-Abnahme bleiben getrennt. Keine Änderungen privater Modelle, Assets, Spielstände, Authority oder Live-Auslieferung.

- 2026-12-31 · #881 lokaler Zwischenstand auf dem gemergten #942-Baum `cae3cd8`: Der vorbereitete öffentliche Build-ID-Leser prüft das vollständige kanonische JSON, SHA-256 und unabhängige Zielwerte; eine bloße Quellenkennung darf keine ac1-ID vortäuschen. Die bestehende AAB-Ausgabe verbleibt ausdrücklich im Legacy-Pfad. Der vollständige Merge-Baum entspricht exakt dem zuvor lokal geprüften Entwurf `18801b12`; dieselben zwei Leserdeltas wurden übernommen, ohne QualitySettings-Speicherisolation, Signierpasswortgrenzen, Wiederherstellung oder vorhandene Dokumentation zu ändern. Auf dieser frischen Basis bestanden erneut 84/84 Python-Vorprüfungen der Identitäts-/APK-Prüfkette und 99/99 Offline-Prüfungen der bestehenden Unity-Validatoren. Der getrennte native Reader-Gate umfasst exakt sieben Fälle und ist noch nicht ausgeführt; kein neuer signierter Build, keine produktive End-to-End-Build-ID oder Lenovo-Abnahme.

- 2026-12-30 · #884/#886 Zwischenstand: 19 Patrouillenplätze und ein ursprünglicher Dreiergruppenweg mit zwei Startphasen im echten Core geprüft (vorheriger Prüfstand 54/54 authored). Die separate, danach gehärtete Prüffassung erfordert den ausdrücklichen authored-Aufruf, exakt gepinnten Pfad und für dieses Szenario vollständige 10.000 Patrouillenticks, Druck-Tod/Rückkehr beziehungsweise Verteidigung-vor-Angriff bis zum vollständigen Clear. Auf dem frischen lokalen Stufenbaum nach `cdf86107` bestanden 38.529/38.529 öffentliche Core-Prüfungen (alle 38.486 Ausgangs-PASS-Zeilen bytegleich +43); der ausdrückliche authored-Aufruf ohne die Originaldateien verweigerte die Ausführung mit Exit 1, die 54 authored Prüfungen gehören weiterhin nur zur vorherigen Fassung; neuer authored Nachlauf, weitere echte Wege/Rollen, Unity und Lenovo bleiben offen. Prüfpatch `d4bf0a61bf56a85eec242070abc9d16fef296c7f3cd376b2c1a4cc4720e961e4`.

- 2026-12-30 · #880 Zwischenstand: Ein ausdrücklich übergebener Ziel-ID-Befehl bindet bei bestehenden Primär-/Schwerangriffen genau denselben lebenden, eindeutigen Akteur in Reichweite, Sicht und aktueller Region; ein ungültiges Ziel fällt nicht auf einen anderen Gegner zurück. Freie Angriffe behalten den bisherigen Ablauf. Ein reproduzierter tödlicher Treffer während der Zielbindung ließ den alten Befehl stehen; die gezielte Stornierung nur der expliziten Bindung verhindert Wiederaufnahme nach Rast. 114/114 gezielte Core-Prüfungen und 89/89 Beobachtungsprüfungen auf der frischen Stufe nach `cdf86107` (beide Logs bytegleich zum alten Prüfstand), 38.643/38.643 öffentliche Core-Prüfungen (alle 38.529 der Vorstufe unverändert +114). Die #941-Schrittweitenkorrektur und Zielbindung ergeben in beiden unabhängig angewandten Patch-Reihenfolgen dieselbe ArpgSimulation-Datei (SHA-256 `1a52bc6486e6f28bf62c78c2c5757a1d4e3d07efc9f418e5a9b7c840aea974a7`). Patch `dda411c0dc8374dccef285347e8e068d9a9eae6d23d80ca3c8ba92090cc8c290`. Touch-/Kamera-Zielauswahl, sichtbare Treffer, vollständige Open-World-Akteure und native Lenovo-Abnahme bleiben offen.
  Review-Nachprüfung auf `c031c31b`: Lebende Rast ließ die explizite Bindung weiterlaufen (direkter alter Treffer 50 Schaden, Glockenlaterne alter Trefferbeleg ohne Schaden nach Wiederkehr desselben Gegners); ein tödlicher echter Gegnerschlag in Tick 9 gab 6 Ausdauer zu viel. Fünf neue RED-Prüfungen scheiterten vor der gezielten Korrektur. Danach 146/146 gezielte Bindungs-, 89/89 Beobachtungs- und 38.675/38.675 öffentliche Core-Prüfungen bestanden (+32, alle 38.643 früheren PASS-Zeilen und freien Vergleichshashes unverändert). Keine Änderung am Speicherformat; Unity-PlayMode des korrigierten Stands sowie Touch-/Lenovo-Abnahme noch offen.

- 2026-12-31 · #878/Android: Ein realer Player-Fehler zeigt fehlende lesbare Meshdaten beim Erzeugen der fünf Kollisionsflächen am Glockenhof. Der gezielte Importer-Vertrag erhält ausschließlich diese fünf und dreizehn weitere tatsächlich ausgewählte Forecourt-Laufzeitmodelle lesbar; der Android-Build-Guard prüft die tatsächlichen Mesh-Referenzen und Importer und verweigert zusätzliche aktive Pilgerweg-Teile außerhalb der geprüften Liste, zwei Player-Tests die echten Kollisionsabfragen an beiden Bindepfaden. Geometrie, Core und Spielstände bleiben unverändert. Statische Quellprüfung bestanden; echter Unity-/Android-Neulauf und die Ursache des gesamten Prozessabbruchs bleiben offen.

- 2027-01-01 · #950 · Android-Startspeicher und Grafikautomatik: Textur-Mip-Grenze vor Weltaufbau für speicherarme Geräte, Auto-Auswahl anhand des physischen RAMs sowie persistente manuelle Stufen Niedrig/Mittel/Hoch mit abgestuftem LOD, Schatten und Renderauflösung. Auf `0ccab3db` waren alle fünf CI-Workflows erfolgreich; Unity PlayMode: 431 bestanden, 152 übersprungen, 0 fehlgeschlagen. Die native Dreiecksprofil- und Android-Geräteprüfung bleiben offen; kein Release-Nachweis.

- 2027-01-01 · #880 · Getypte wartende Kampfeingabe: Auf Basis `1b17f2fc` reproduzierte der alte Slot-Puffer den Verlust des expliziten Zieles (RED); die optionale Erfassung der konkreten Gegnerinstanz und Rast-Epoche sowie der getypte Puffer verhindern Zielwechsel und Rückfall auf freie Angriffe. Normale freie Eingaben bleiben unverändert; unterbrochene Gesten werden verworfen. 38.746/38.746 Core-Prüfungen bestanden (+39, alle 38.707 alten PASS-Zeilen in gleicher Reihenfolge), gezielte Bindung 185/185, Beobachtung 89/89. Patch SHA-256 `ddd7d5aa0ac37f5ff55aef3e5fd4e33271ea1828b028ff56937b0f5baf85a468`; kein neues Speicherformat. Native Fokus-/Pause-/Menü-Prüfung, Touch-Zielauswahl, Lenovo und vollständiges #880 bleiben offen.

- 2027-01-01 · #880 · Teilstufe Touch-Zielauswahl: Auf `2f025c0a` scheiterte die neue Auswahl-Gegenprobe beim früheren ID-basierten Erfassen einer Ersatzinstanz (RED). Bestätigter freier Touch am Fingerende, sichtbare Zielmarkierung und der zuletzt tatsächlich projizierte Gegner binden die konkrete Instanz; kein automatischer Wechsel, keine freie Ersatzattacke bei Verlust, kein neuer Kampfwert oder Speicherabschnitt. 38.772/38.772 Core-Prüfungen (+26, sämtliche 38.746 alten PASS-Zeilen unverändert in gleicher Reihenfolge), gezielt 211/211, Beobachtung 89/89. Patch SHA-256 `0feb8debb96aeed6a08aa9a6d63f0500233776c9c7f3ac7efa70bdd02c10d921`; neue native Touch-/Kameraprüfungen vorbereitet, noch nicht ausgeführt. Auswahl über Renderer-Grenzen, keine pixelgenaue Silhouettenprüfung; sichtbare Geräteabnahme und restliches Kampfsystem offen.
  Native Gegenprobe auf `f99715e0`: beide tatsächlichen PlayMode-Versuche 433 bestanden, 1 fehlgeschlagen, 152 unverändert übersprungen; Kamera-Tap bestanden, Stale-Actor-Tap fehlgeschlagen. Sichtbare Vordergrund-Rangfolge wird nun vor der einzigen Core-Instanzprüfung bestimmt, sodass ein ungültiges Vordergrundziel keinen anderen Gegner freigibt. 38.775/38.775 Core-Prüfungen (+3, alle 38.772 zuvor unverändert), gezielt 214/214; Patch SHA-256 `3319effc4d44ba75e335288d3d481e15aad47858282fe59ecbf6dbf35d81319c`. Neuer nativer Gegenlauf ausstehend.

- 2027-01-02 · #880/#952 · Zielauswahl am Bildschirmrand: Auf `260263a5` scheiterte die neue native Gegenprobe in beiden Versuchen exakt an der Auswahl des hinteren Akteurs 1 trotz eines davor liegenden, angeschnittenen Akteurs 2. Beide Versuche: 434 bestanden, 1 fehlgeschlagen, 152 unverändert übersprungen; alle 586 Bestandsergebnisse unverändert. Die Korrektur lässt das tatsächlich getroffene Vordergrund-Renderer-Bounds auch bei außerhalb liegendem Mittelpunkt in der Rangfolge; Touch-, Sicht-, Instanz- und anschließende Retikelprüfung bleiben unverändert. Der korrigierte native Gegenlauf steht aus; kein neuer Build, keine Gerätefreigabe, #880 bleibt offen.
