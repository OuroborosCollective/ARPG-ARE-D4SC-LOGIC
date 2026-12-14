# Bug Fix: Akt-II-Hof nach Load am angezündeten Glockenlaternen-Checkpoint

- **Slug**: `act2-bell-court-respawn`
- **Fixed**: 2026-12-14
- **Assessment**: [assessment.md](./assessment.md)
- **Status**: Commit erstellt und gepusht; Draft-PR #340 offen, nicht gemergt

## Summary

Der Core-Kaltstart eines gespeicherten Akt-II-Hofbesuchs ignorierte eine gespeicherte angezündete Hoflaterne: Der Konstruktor überschrieb den vorhandenen Rastanker mit dem festen Wiedereinstieg `CourtRevisit`. Der positionsgenaue RED-Test reproduzierte `(1000,55500)` statt `(1000,52000)`. Der minimale C#-Fix verwendet beim Akt-II-Hofbesuch den bereits vorhandenen `TryGetCheckpointLanternAnchor()` nur dann, wenn die Laterne dieses Gebiets bereits angezündet ist. Andernfalls bleibt der bisherige Wiedereinstieg unverändert.

## Changes

| Datei | Änderung | Wirkung |
|---|---|---|
| `Assets/Scripts/Core/ArpgSimulation.cs` | Akt-II-Hofkonstruktion wählt bei gesetztem Laternenbit den kanonischen Checkpointanker und initialisiert Spieler- sowie Vorherposition | Load nach angezündeter Laterne startet exakt am Rastanker; unangezündete Altstände behalten `CourtRevisit` |
| `Tests/CoreVerification/CourtTests.cs` | Neuer Core-Verhaltenstest mit echter Hof-Rückkehr, Fußweg, Entzünden, Rasten, Save/Load sowie unangezündetem Kontrollstand | Prüft Statusroundtrip, millimetergenaue Spieler-/Vorherposition und Erhalt des historischen Wiedereinstiegs |

Kein Save-Format, keine Laterneninteraktion, kein Wegtest und keine Akt-I-/Brennerhof-Regel wurden geändert. Der Core-Test-Gesamtstand enthält sechs zusätzliche deterministische Assertions.

## Test-first evidence

Der neue Test ging vor der Produktionsänderung rot. Vor dem Fix betrug die geladene Position `(1000,55500)` statt `(1000,52000)`; nach dem Fix bestand der vollständige Core-Lauf. Vollständige Logs und Hashes: [Verifikationsreport](./test.md) und [Evidence-Ordner](./evidence/).

## Delivery

Der geprüfte Code-/Teststand ist Commit `ff0360e8b437520fa210a9a800ca996f906cb91f` auf `fix/334-act2-bell-court-respawn`, gepusht nach `origin`. [Draft-PR #340](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/340) ist offen. Core-/Guard- und statische Checks sind lokal belegt; der PR-Core-Check lief beim letzten Readback noch. Unity-PlayMode auf dem finalen Kandidaten und Merge sind offen.
