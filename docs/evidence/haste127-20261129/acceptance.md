# Haste recovery — begrenzte Abnahme zu #127 / PR #169

## Änderung und Regelgrenze

Haste verkürzt jetzt ausschließlich die Erholung von Combat-v2-Primary und Heavy. Der Core rechnet `max(2, ceil(baseRecovery * (10000 - hasteBp) / 10000))` mit einem `long`-Zwischenwert. Heavy wird vor der einmaligen Haste-Anwendung vollständig aufgebaut. Startup, Active, Ausdauer, Fokus und der 100-ms-Takt bleiben erhalten. Kleine Boni können durch die ganzzahlige Aufrundung ohne Tickersparnis bleiben.

Das Timing wird bei der Annahme gebunden. Ein späterer Ausrüstungswechsel retimet die laufende Aktion nicht. Regelrevision 2 und die vier Timingfelder einer laufenden Aktion gehen in den Combat-v2-Welthash ein; beendetes Timing bleibt außerhalb des Idle-Hashes. Damit ändern sich v2-Welthashes absichtlich. Der Save-Token `combat=2`, die vorhandene Checkpoint-Semantik und Legacy-Kampf bleiben erhalten.

Das Werte-Menü nutzt für Tempo und nominalen DPS dieselbe Core-Ableitung: `max(AttackCooldown(0), effectivePrimary.Total)`. Der Detailtext benennt den Schlagabstand und weist beim DPS auf Ausdauerpausen hin.

## Revisionsgebundene Ausführung

| Grenze | Tatsächliches Ergebnis |
| --- | --- |
| Tests-only RED | `7d583b5675667a3d21244a4bd9d5058b14dfda8e`; Produktion gegenüber Main `aad721f9` unverändert |
| Core RED | Release, Exit 1: Recovery 6 statt 5; 2.865 vorherige PASS-Assertions |
| Native RED | Unity 6000.6.8f1, 3 Fälle: 2 fachliche FAIL, 1 Legacy-PASS, 0 Skips; Exit 2 |
| Geprüfter Code | `6edc860c87f9e71b1891f8056a7c76b702981c24`, Tree `2d3a020818e6b8a6bc8e6a600de6dd6603314296` |
| Core GREEN | Release, Exit 0, **25.307 deterministische Assertions**; 411 zusätzliche Prüfungen gegenüber Main |
| Native GREEN | **13/13 PlayMode-PASS, 0 Fehler, 0 Skips**, Exit 0; drei neue und zehn bestehende Kampf-/Menüfälle |
| Offline-Collector | Alle vier konfigurierten Befehle bestanden: Core 25.307, Release-Build, 71 Preflights, 78 Director-Tests; tatsächliche Netzwerksperre im Eltern- und gestarteten Kindprozess |
| GitHub Code-CI | [Run 46297307164](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46297307164): 4/4 Jobs, 55/55 Schritte erfolgreich |

Der CI-Core und die Protokollprüfungen checkten den echten PR-Testmerge `5f84cf1d35c6966bd9fd48e98ff25956f317f3f5` aus; dessen Tree ist identisch mit dem geprüften Code. Image- und Chromium-Jobs checkten `6edc860c` direkt aus. Die separate lizenzierte GitHub-Unity-Lane war **skipped**; der native Unity-Beleg stammt aus dem tatsächlich ausgeführten Editorlauf.

Der lokale SDLC-Collector lief auf einer gesonderten Fortsetzung mit denselben Core-, Runtime- und Test-Bäumen und den aktuellen PM-Zuweisungen. Seine Befunde ersetzen keinen Unity-Lauf. Der Task und die übergeordneten Mobile-/Integration-/QC-Gates bleiben offen.

## Beobachtete Wirkung

Die deklarierte Ausrüstungsfixture ist ein echter generierter und vom Save-Reader akzeptierter V3-Beleg: Seed 2456, Ordinal 1, `glut.12`, Haste 2038. Bei diesem Zweihandhammer sinkt Primary-Recovery 6→5 und Heavy-Recovery 8→7; die Gesamtdauer beträgt dadurch 10 beziehungsweise 14 Ticks.

Die native Queue akzeptierte Primary 01 bei Tick 2, den gepufferten Primary 02 bei Tick 12 und Heavy 04 bei Tick 23. Die drei Originalclips lieferten 24/24/38 Samples und je genau einen tatsächlichen Core-Impact. Die Trefferzeitpunkte bleiben Startup+1. Im Werte-Menü sind **1/s und nominal 330 DPS** sichtbar; das reale Legacy-Profil zeigt weiter **2,5/s und 825 DPS**. Beide Ansichten wurden aus den Original-PNGs bei 1920×1080 gelesen. Insgesamt entstanden sieben Screenshots. Alle 84 vorhandenen HCAP-Dateien und der bereits laufende Haupteditor blieben erhalten.

Core-Regressionen prüfen echte Lootbelege bis zum legalen Haste-Maximum 4500, den Zweihand-/Schildausschluss, unveränderte Kosten und Trefferzeitpunkte, Folgeeingabe und Dodge, gebundenes Timing nach Ausrüstungswechsel, Hash-Sensitivität, Idle-Konvergenz, 200 identische Eingabeticks sowie Speichern vor und nach dem Treffer.

## Erhaltene Fehlversuche

Zwei Core-Versuche scheiterten in der neuen Checkpoint-Fixture. Messung: Seed 907 erzeugte einen tödlichen Treffer mit 323 Schaden gegen kanonische 320 HP, aber keinen Gegenstand; Lebensraub heilte zusätzlich 3 LP. Der Test verdient den Drop jetzt am echten V3-Origin Seed 910 / Tiefe 1 / Tick 5 / Gegner 1 / Art 0 / Ordinal 2 und vergleicht nach dem Laden Receipt-Hash, Waffen-XP und die tatsächlich erreichten 1.133 LP. Gegner-HP wurden nicht gekürzt; die Prüfungen wurden erweitert. Die beiden Fehlerprotokolle bleiben erhalten. Die nativen Tests blieben zwischen RED und GREEN unverändert.

Der erste Offline-Collector-Aufruf stoppte vor seinen Prüfungen, weil die ignorierte Runtime-Installation im frischen Worktree fehlte. Nach bytegleicher Übernahme der vorhandenen, gepinnten Installation bestand der zweite Aufruf; kein Gate wurde übersprungen.

## Mathematik und Review

Wolfram prüfte tatsächlich 31.507 ganzzahlige Kombinationen (Basis-Recovery 2–8, Haste 0–4500): Aufrundungsäquivalenz, untere/obere Grenze, unveränderte Null-Haste und monotone Recovery bestanden. Das ist Mathematikevidenz; das Spielverhalten belegen Core und Unity separat.

Studio-Fachreviews sowie EngineeringSuite-, AI-DevKit-, Fullstack-, Fable- und Guardian-Methoden begleiteten die begrenzte Umsetzung. Die installierten Studio-Fachrollen arbeiteten als ChatGPT-Quellreviews; ein unabhängiger Live-Neuro-Endpunkt war nicht aufrufbar. Sovott, Wolfram und GitHub wurden tatsächlich benutzt, die gepinnte Unity-Beratung über omgskills gelesen. Aris bot keinen passenden Unity-Vorgang. Zwei unabhängige Quellreviews fanden keinen konkreten In-Scope-Blocker. Gitar genehmigte den Code; seine funktionale Validierung war nicht aktiviert.

## Prüfsummen und Grenzen

- Native RED XML SHA256: `ed7fb874a9ebbb8098b5a55718a44657b749e27a8f46ef16b9e2a90a2b51b88c`.
- Native GREEN XML SHA256: `73cd29450a42951530dcdef146b94723794424a0e3813d06989c90aa101f6828`.
- Core GREEN Log SHA256: `b8b3bce80c8f0ce287d95b0aa7948910f5f20a81d6a26426369197ad6d324063`.
- Produktionsdiff-Review SHA256: `fcaa81d90be6b8f8b30341a7fcb2a70eaade633fd5cb09c2ac03bcc589124bbd`.

Nach dem geprüften Code folgen nur diese Abnahme und genau ein Memory-Eintrag. Der endgültige PR-Head und seine CI werden im [PR #169](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/169) separat zurückgelesen. Umfang: native Unity-Editor-Ausführung auf Linux mit Software-Renderer; keine neue APK, physische Tablet-Abnahme oder Langzeit-Balanceaussage. Die bereits bestehende Verwendung aktueller Waffenwerte am späteren Impact bleibt eine eigene, hier nicht geänderte Regelgrenze. #127 bleibt offen.
