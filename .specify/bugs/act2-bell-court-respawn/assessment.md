# Bug Assessment: Akt-II-Hof setzt Wiederaufnahme nicht an die Glockenlaterne

- **Slug**: `act2-bell-court-respawn`
- **Created**: 2026-12-14
- **Source**: https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/334
- **Source host / URL policy**: `github.com`; allowlisted public bug-report source; Issue-Seite direkt abgerufen.
- **Verdict**: confirmed by Core RED; minimal Core fix applied and Core GREEN
- **Severity**: medium (P2 in Issue #334)

## Report

Issue #334, „[P2][Aschenwacht] Nach Tod oder Laden steht der Held im zweiten Akt am Hoftor statt an der Glockenlaterne“, berichtet, dass Akt-II-Spieler nach Tod oder Laden am früheren Hof-Wiedereintritt statt am Checkpoint der Glockenlaterne stehen. Der Bericht sagt, ein früherer Versuch, `CourtRevisit` an den Laternenanker zu setzen, habe einen Core-Fußmatten-/Wegtest gebrochen. Quelle: [Issue #334](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/334).

## Symptom and reproduction

Der deterministische Core-Test nutzt die echte Akt-II-Hof-Rückkehrfixture `RevisitedCourt()`, läuft zur Laterne, entzündet sie, rastet, serialisiert `CharacterProgression.SaveString()`, lädt mit `TryLoad()` und konstruiert eine neue `ArenaSimulation`. Er vergleicht `PlayerXmm/Zmm` und `PrevPlayerXmm/Zmm` exakt mit `CourtLore.BellCourtRestXmm/Zmm`.

Vor dem Fix lief der Test rot: Soll `(1000,52000)`, tatsächlich und vorherige Position `(1000,55500)`. Der unangezündete Altstand wurde separat geprüft und behielt `(1000,55500)`. Laternen- und Hofstatus überlebten den Save/Load; der Spieler stand bereits unmittelbar nach der Rast am exakten Laternenanker.

## Confirmed root cause

`ArenaSimulation` setzte beim Erzeugen eines Akt-II-Hofbesuchs unabhängig vom gespeicherten Laternenstatus `CourtRevisitXmm/Zmm`. Dieser feste Wiedereinstieg `(1000,55500)` überschrieb den vorhandenen, dynamisch ermittelbaren Checkpointanker `(1000,52000)`. Der Abstand beträgt 3,5 m und liegt damit innerhalb der 5-m-Interaktionsreichweite; ein bloßer Reichweitentest konnte die Positionsabweichung übersehen.

## Applied remediation

Bei einem Akt-II-Hofbesuch verwendet der Konstruktor nun `TryGetCheckpointLanternAnchor()` genau dann, wenn die Laterne des aktuellen Gebiets bereits angezündet ist. `Player`- und `PreviousPlayer`-Koordinaten werden gemeinsam auf diesen kanonischen Anker gesetzt. Ohne gespeicherten Laternenstatus bleibt der historische `CourtRevisit`-Wiedereinstieg unverändert. Das Save-Format wurde nicht geändert. Details: [fix.md](./fix.md).

## Verification

- Core RED vor Produktionsänderung und Core GREEN danach: [test.md](./test.md).
- Der vollständige Core-Lauf besteht mit **32945 deterministischen Assertions**.
- Test-Guard-Suite: 13/13; statischer Unity-/Android-Vertrags-Preflight: PASS; `git diff --check`: PASS.
- Der vorhandene Unity-PlayMode-Workflow #49212604709 lief auf Basisrevision `e24f646f9e3567c373ab60802f279c55e074513a`, nicht auf dem finalen lokalen Kandidaten. Der gezielte Laternen-Interaktionstest bestand. Der Gesamtworkflow scheiterte an zwei anderen Tests und übersprang 123 Tests; dies ist kein Unity-GREEN für diesen Fix.

## Risks and limits

- Der Test belegt den Core-Kaltstart nach Laden. Der Runtime-Todesneustart ruft `RestAtCheckpoint()`, speichert und konstruiert anschließend eine neue Simulation; ein Unity-PlayMode-Lauf dieses vollständigen Zyklus auf dem finalen Kandidaten steht noch aus.
- Unity Editor, Android-Build und Gerät wurden auf dem Kandidaten nicht ausgeführt.
- Die Issue-Angabe von ungefähr 7 m wird durch die aktuellen Koordinaten nicht bestätigt; der hier reproduzierte Core-Abstand beträgt 3,5 m.
- Die native Laternen-Interaktionsverifikation auf der Basisrevision ist gesondert von der Positions-/Load-Regression zu betrachten.
- Änderungen sind lokal und uncommitted. Es wurden kein Commit, Push, PR und keine Änderung am GitHub-Issue vorgenommen.

## Follow-up

Vor einer vollständigen externen Abnahme den Kandidaten auf Unity 6000.6.8f1 ausführen und die gespeicherte Akt-II-Hof-Laterne nach Laden sowie im Runtime-Todesneustart positionsgenau prüfen. Danach CI/Readback an den exakten Commit binden; Issue #334 bleibt bis dahin offen.
