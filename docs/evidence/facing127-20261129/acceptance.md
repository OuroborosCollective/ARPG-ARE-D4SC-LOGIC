# Issue #127 — Angriffsrichtung aus der tatsächlichen Core-Aktion

## Ergebnis und Umfang

Der sichtbare Held behält in Combat v2 die bereits angenommene Core-Richtung über die vollständige Aktion `Strike`, `HeavyStrike` oder `Ruin`. `HoldTargetFacing` liest die vorhandenen `FacingXbp`/`FacingZbp` nach der Bewegungsprojektion. Ende, Abbruch und andere v2-Aktionen geben die Ausrichtung sofort frei. `GameOver` verhindert, dass eine nach dem Tod noch gespeicherte Angriffsart den Darstellungszweig weiter besitzt. Der Legacy-Pfad behält seine bisherige Zeitbindung.

Dies ist ein abgegrenzter Entwicklungsschritt in [PR #170](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/170), auf Basis von main `90873d0cbf2ca222c497b4767eb5c4a25de898c3`. [Issue #127](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/127) und die übergeordneten SDLC-Gates bleiben offen. Die neue Regel gehört ausschließlich zur Darstellung; Core-Timing, Trefferwahl, Schaden, Ressourcen und Speicherformate wurden nicht geändert.

## Ursache und kausale Gegenprobe

Die alte Darstellung hielt eine vorhandene Zielrichtung nur `0.45f` Sekunden. Danach schrieb `AnimateActor` wieder die Laufrichtung, obwohl der Core seine Angriffsrichtung weiterhin festhielt. Ohne Zielbeleg wurde die zeitliche Bindung überhaupt nicht gesetzt; während einer Menüpause konnte sie ablaufen, ohne dass die Simulation einen Tick weiterging.

Der Tests-only-Commit scheitert nativ an genau diesen drei Richtungsassertionen. Der schwere Haste-Angriff liefert in spätem Windup, Active und Recovery einen Richtungs-Skalarwert von etwa `0` statt `1`. Leerraum und Pause zeigen denselben Fehler. Ausweichen und Legacy bestehen schon auf RED: Die bestehende Clip-Projektion löst den alten Timer beim Dodge bereits. Diese beiden Fälle sind Erhaltungsprüfungen, keine zusätzlich behaupteten Fehler.

Nach dem einzigen Produktionspatch liefern alle fünf Fälle `1` für die verlangte Ausrichtung. Die Tests blieben zwischen RED und GREEN bytegleich. Der schwere Angriff verwendet eine echte, speicherbare Haste-Waffenquittung und endet nach seinen angenommenen **6/1/7 = 14 Ticks**. Die Eingaben laufen durch die vorhandene HUD-/Bewegungsqueue und echte Runtime-Ticks. Gegnerpositionen und Angriffscooldowns sind deklarierte Szenenfixtures; die neuen Tests setzen keine Lebenspunkte, Core-Richtung oder Aktionszustände.

## Revisionsbindung

| Nachweis | Commit | Ergebnis |
|---|---|---|
| Tests-only RED | `eb1c534a4d18ec961eb0b68f58a3647007b97e80` | 5 Fälle: 3 erwartete Richtungsfehler, 2 bestanden, 0 Skips; Unity Exit 2 |
| Produktionskorrektur / native GREEN | `c2759eeef20b36031cb7a2d324962190cf3f5fdc` | 18/18 bestanden, 0 Skips; Unity Exit 0 |
| Code-CI | Run `46302032980` | Vier Jobs erfolgreich |
| Lokaler SDLC-Collector | `c2759eeef20b36031cb7a2d324962190cf3f5fdc` | Vier echte Befehle erfolgreich, sauberer Quellstand vor dem Lauf |

Der Core-Baum ist auf Basis, RED und GREEN identisch: `e7bf150cdabb4b667b0bafe5043929d6c926c3a1`. Der Testbaum bleibt zwischen RED und GREEN `b0603d0c24f092adf036a738f3d1e0f2bc8588b5`. Der GREEN-Runtime-Baum ist `efde0e185ba838766297e6ca5eadfb8456b72ded`, der vollständige geprüfte Codebaum `4afbfba1e8f122078928f9ff436d840593f0c425`. [Alle Quellbindungen](source-bindings.json).

Original-XML-Prüfsummen:

- RED: `6ce8d6d5e87cf9890f6de45bf695433ed45e6226cd7439fc099654e0d38bea3f`.
- GREEN: `b87c2b46cc56a33dfabe32927ce081a7abd2da8ade9ed5f403dc338db5529453`.

Die tatsächlichen Fallnamen, Ausgaben, Zeitpunkte, Exitcodes, Runner-/Log-/XML-Hashes und Prozessgrenzen stehen im [nativen Readback](native-readback.json). Die Original-XMLs gehören zusätzlich zum unten verlinkten privaten Logbuchnachtrag.

## Ausgeführte Regression

Unity **6000.6.8f1** lief im vorhandenen Linux-Prüfprojekt mit Software-Renderer und vorhandenen privaten Eingaben. Die 18 Fälle umfassen die fünf Richtungsprüfungen, die vierteiligen Originalclip-Ketten der zusätzlichen Waffenfamilien, Großschwert und stehende Waffenketten, die Haste-Primär-/Heavy-Erholung sowie die bereits integrierten Combat-v2-/Legacy-Werteanzeigen. Die Hashes aller 84 HCAP-Bankdateien (41 `.hcap`, 42 `.meta` und `index.json`) blieben vor, zwischen und nach RED/GREEN identisch. Der bereits laufende Haupteditor blieb als derselbe Prozess bestehen; das ist kein Deploymentnachweis für dessen eigenen Quellstand.

Die Menüpause hielt Tick, ActionTick, Welthash und Savebytes unverändert, nachdem das Öffnen des Menüs die Bewegung regulär freigegeben hatte. Der Dodge wurde tatsächlich in der Erholung angenommen, bewegte den Spieler, verbrauchte die kanonischen Ausdauerkosten und zeigte nach 0,4 Sekunden bereits seine Bewegungsrichtung. Nach dem schweren Angriff folgt der nächste freie Tick wieder der Bewegung.

Der [SDLC-Readback](sdlc-readback.json) bindet **25.307 Core-Assertions**, einen Build mit **0 Warnungen/0 Fehlern**, **71 Preflights** und **78 Director-Tests** an den geprüften Commit. Die unveränderte, gesperrte Runtime erzeugte die vier Evidence-IDs selbst; Authority 15 → 19 stammt aus diesen Schreibvorgängen. `MOB-001` bleibt `running`, die übergeordneten Reviews und Gates bleiben ausstehend. Der [Ausführungsbeleg](sdlc-execution.json) enthält die wirkliche seccomp-Sperre und erfolgreiche Gegenproben für verweigerte IPv4-/IPv6-Sockets in Eltern- und Exec-Kindprozess. Dies ersetzt keinen Unity-Lauf.

Die vier Jobs in [Code-CI 46302032980](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46302032980) prüfen Core, Neural-Protokolle, gebautes Offline-MCP-Image und Chromium. Core/Neural checkten den GitHub-Testmerge `30dcd4abc3521c20606506990d052fb058382783` aus; dessen vollständiger Baum wurde unabhängig als identisch mit `c2759ee` gelesen. Image/Chromium checkten `c2759ee` direkt aus. [Job-, Log- und Quellnachweise](code-ci-readback.json). Die separate [GitHub-Unity-Lane](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/46302033033) war **skipped**; der Unity-Beleg stammt aus dem ausgeführten nativen Lauf.

## Beratung, Rechnung und Review

Der vorhandene Neuro-Adapter rief vor und nach der Änderung tatsächlich Combat, Core Logic und Testing auf. Alle sechs Antworten lauten **ABSTAIN**. Der Katalog am unveränderten Pin `5451b6f8c8ff6aff1d430284eb9f8bbef856fcde` verarbeitet Snapshot-ID und Issue-Metadaten; Code, Diff und Testergebnisse wurden nicht als Beraterinput übergeben. Diese Antworten sind keine Freigabe. [Tatsächliche Aufrufe und Grenzen](neuro-readback.json).

Der getrennte ChatGPT-Fachreview nach den Director-, Engineering-, AI-DevKit- und Fullstack-Verträgen findet keinen blockierenden Quellbefund. Die schriftlichen Combat-/Runtime-/Test- und Fullstack-Prüfungen stehen in [review.md](review.md). Wolfram hat die gelieferten bestehenden Tickdauern exakt berechnet: `1/10` Sekunde je Tick, `9/20` Sekunde alter Hold, `3/5` Sekunde Startup und `7/5` Sekunden Gesamtzeit beim Haste-Heavy. Die [unveränderte Evaluatorantwort](wolfram-timing.json) ist Rechenhilfe und keine Runtime-Evidence.

## Geänderte Flächen und verbleibende Grenzen

| Fläche | Tatsächliche Änderung / Grenze |
|---|---|
| Produktion / Runtime-Projektion | Ein Zweig in `CombatFeelPresentation.HoldTargetFacing`; schreibt nur Heldenrotation |
| Tests | Vier neue PlayMode-Fälle und echte Legacy-Fixture im bestehenden Facing-Test; stabile neue `.meta` |
| Core / Persistenz | Quellbaum bytegleich; vorhandener 100-ms-Takt bleibt Eigentümer |
| Effekte / Animationen | Kein neuer Clip, Effekt, Asset oder Animator-Vertrag; vorhandene Ketten nativ regressiert |
| SDLC / Evidenz | Laufende Teilaufgabe präzisiert; echte Collector-Ausgaben und Revisionsbelege ergänzt |

Die neue `Ruin`-Verzweigung und der Schutz bei Tod während eines noch gespeicherten Angriffs sind quellengeprüft, aber nicht durch einen eigenen neuen nativen Fall belegt. Die Ausführung umfasst gezielte Fälle und keine vollständige Unity-Suite. Ein neues APK, physisches Tablet, eine Produktionsbereitstellung und ein Merge werden hier nicht behauptet. Der native Haupteditor und das alte Director-Config-Checkout sind eigene, ältere Quellstände; ihre bloße Erreichbarkeit macht sie nicht zum geprüften Commit.

Nach `c2759ee` folgen nur Dokumentations- und echte SDLC-Evidence-Dateien. Der endgültige PR-Head und seine CI werden separat zurückgelesen; Produkt- und Testbäume müssen dem nativen GREEN entsprechen. Genau ein kurzer Eintrag in `Memory.md` hält diese Runde fest.

Die vollständige Git-Whitespace-Prüfung meldet 13 Ausgabezeilen im unveränderten Core-Rohlog (CRLF und Leerzeichen am Ende von Assertionsnamen). Diese Originalbytes werden bewusst erhalten. Der [Format-Readback](format-readback.json) enthält den tatsächlichen Exit 2 und die separate erfolgreiche Prüfung aller übrigen Änderungen; kein Runtime-Test oder Collector-Befehl wurde abgeschaltet.

Kanonischer Abschlussort: [unveränderlicher Nachtrag im privaten Evidenz-Logbuch](https://github.com/OuroborosCollective/Evidenz-Logbuch/blob/main/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/entries/20261129-issue127-action-facing.md), mit Fortschreibung derselben [Word-Datei](https://github.com/OuroborosCollective/Evidenz-Logbuch/blob/main/projects/github.com/ouroboroscollective/arpg-are-d4sc-logic/evidenz/20261129-ashen-word-abgleich/Ashen_Crypt_Word_Abgleich_2026-11-29.docx). Die tatsächliche Veröffentlichung und der Erhalt der bisherigen 15 Dokumentseiten sind erst durch den separaten Abschlussreadback im Logbuch belegt.
