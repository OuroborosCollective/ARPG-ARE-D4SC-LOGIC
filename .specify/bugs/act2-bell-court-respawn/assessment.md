# Bug Assessment: Akt-II-Hof setzt Wiederaufnahme nicht an die Glockenlaterne

- **Slug**: `act2-bell-court-respawn`
- **Created**: 2026-12-14
- **Source**: https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/334
- **Verdict**: durch Core RED bestätigt; minimaler Core-Fix angewandt, committed und gepusht
- **Severity**: medium (P2 in Issue #334)

## Report

Issue #334, „[P2][Aschenwacht] Nach Tod oder Laden steht der Held im zweiten Akt am Hoftor statt an der Glockenlaterne“, berichtet, dass Akt-II-Spieler nach Tod oder Laden am früheren Hof-Wiedereintritt statt am Checkpoint der Glockenlaterne stehen. Der Bericht sagt, ein früherer Versuch, `CourtRevisit` an den Laternenanker zu setzen, habe einen Core-Fußmatten-/Wegtest gebrochen. Quelle: [Issue #334](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/issues/334).

## Symptom und Reproduktion

Der deterministische Core-Test nutzt die echte Akt-II-Hof-Rückkehrfixture `RevisitedCourt()`, läuft zur Laterne, entzündet sie, rastet, serialisiert `CharacterProgression.SaveString()`, lädt mit `TryLoad()` und konstruiert eine neue `ArenaSimulation`. Er vergleicht `PlayerXmm/Zmm` und `PrevPlayerXmm/Zmm` exakt mit `CourtLore.BellCourtRestXmm/Zmm`.

Vor dem Fix lief der Test rot: Soll `(1000,52000)`, tatsächlich und vorherige Position `(1000,55500)`. Der unangezündete Kontrollstand behielt `(1000,55500)`. Laternen- und Hofstatus überlebten den Save/Load; unmittelbar nach der Rast stand der Spieler bereits am exakten Laternenanker.

## Bestätigte Ursache und Fix

`ArenaSimulation` setzte beim Erzeugen eines Akt-II-Hofbesuchs unabhängig vom gespeicherten Laternenstatus `CourtRevisitXmm/Zmm`. Dieser Wiedereinstieg `(1000,55500)` überschrieb den vorhandenen Checkpointanker `(1000,52000)`. Der Abstand von 3,5 m liegt innerhalb der 5-m-Interaktionsreichweite und konnte einen bloßen „Laterne in Reichweite“-Test grün lassen.

Bei gespeichert angezündeter Laterne verwendet der Konstruktor nun `TryGetCheckpointLanternAnchor()`; Spieler- und Vorherposition werden auf diesen Anker gesetzt. Ohne gespeicherten Laternenstatus bleibt `CourtRevisit` erhalten. Kein Save-Formatwechsel. Details: [Fixbericht](./fix.md).

## Verifikation

Vor Produktionsänderung: Core RED, Soll `(1000,52000)`, Ist `(1000,55500)`. Nach Änderung auf Code-Commit `ff0360e8b437520fa210a9a800ca996f906cb91f`: derselbe vollständige Core-Befehl besteht mit **32945 deterministischen Assertions**. Der reale PR-Test-Guard bestand; Zähler: Core 4450→4456, Unity 572→572, Python 215→215, Skip-Marker 19→19. Test-Guard-Einheitstests 13/13, statischer Unity-/Android-Vertrags-Preflight und `git diff --check` bestanden. Protokolle und Hashes stehen im [Verifikationsreport](./test.md).

Der bestehende Unity-PlayMode-Workflow #49212604709 war auf der Basisrevision, nicht auf dem Fix. Sein gezielter Laternen-Interaktionstest bestand, der Gesamtworkflow war jedoch fehlgeschlagen (275 bestanden, 2 fehlgeschlagen, 123 übersprungen). Auf dem PR-Code-Commit meldete GitHub beim letzten Readback: Guard SUCCESS; Core und Chromium-Preview noch IN_PROGRESS; lizenzierter Unity-PlayMode-Job SKIPPED. Das ist kein Unity-GREEN für den Fix.

## Lieferung und Grenzen

Code-Commit: `ff0360e8b437520fa210a9a800ca996f906cb91f`; Branch `fix/334-act2-bell-court-respawn` wurde nach `origin` gepusht. [Draft-PR #340](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/340) ist offen. Der finale Unity-PlayMode-Zyklus für Load und Runtime-Todesneustart, Unity Editor, Android-Build und Gerät sind noch nicht auf dem Kandidaten verifiziert. Der Runtime-Neustart ruft `RestAtCheckpoint()` auf, speichert und konstruiert anschließend eine neue Simulation; der positionsgenaue Kandidatentest deckt derzeit den Kaltstart nach Save/Load ab.

Es wurde nichts gemergt. Issue #334 bleibt offen. Das Owner-DOCX wurde aus der Sandbox nicht geöffnet oder geändert.
