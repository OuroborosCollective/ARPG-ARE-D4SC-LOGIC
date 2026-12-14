# Bug Fix: Akt-II-Hof nach Load am angezündeten Glockenlaternen-Checkpoint

- **Slug**: `act2-bell-court-respawn`
- **Fixed**: 2026-12-14
- **Assessment**: [assessment.md](./assessment.md)
- **Status**: lokal angewandt; kein Commit oder Push

## Summary

Der Core-Kaltstart eines gespeicherten Akt-II-Hofbesuchs ignorierte eine gespeicherte angezündete Hoflaterne: Der Konstruktor überschrieb den vorhandenen Rastanker mit dem festen Wiedereinstieg `CourtRevisit`. Der positionsgenaue RED-Test reproduzierte `(1000,55500)` statt `(1000,52000)`. Der minimale C#-Fix verwendet beim Akt-II-Hofbesuch den bereits vorhandenen `TryGetCheckpointLanternAnchor()` nur dann, wenn die Laterne dieses Gebiets gespeichert angezündet ist. Andernfalls bleibt der bisherige Wiedereinstieg unverändert.

## Changes

| Datei | Änderung | Wirkung |
|---|---|---|
| `Assets/Scripts/Core/ArpgSimulation.cs` | Akt-II-Hofkonstruktion wählt bei gesetztem Laternenbit den kanonischen Checkpointanker und initialisiert Spieler- sowie Vorherposition | Load nach angezündeter Laterne startet exakt am Rastanker; unangezündete Altstände behalten `CourtRevisit` |
| `Tests/CoreVerification/CourtTests.cs` | Neuer Core-Verhaltenstest mit echter Hof-Rückkehr, Fußweg, Entzünden, Rasten, Save/Load sowie unangezündetem Kontrollstand | Prüft Statusroundtrip, millimetergenaue Spieler-/Vorherposition und Erhalt des historischen Wiedereinstiegs |

Kein Save-Format, keine Laterneninteraktion, kein Wegtest und keine Akt-I-/Brennerhof-Regel wurden geändert. Der Core-Test-Gesamtstand enthält sechs zusätzliche deterministische Assertions.

## Test-first evidence

Der neue Test wurde vor der Produktionsänderung ausgeführt und ging rot. Die unabhängige Prüfung der geladenen Laternen-/Hofzustände und der Position unmittelbar nach der Rast bestand; nur der Kaltstart-Positionsvergleich fiel durch. Danach bestand derselbe vollständige CoreVerification-Befehl. Details und vollständige komprimierte Konsolenausgaben stehen im [Verifikationsreport](./test.md) und unter [`evidence/`](./evidence/).

## Limits

Der Fix und die Core-Regression sind lokal verifiziert, aber noch nicht an einen Commit gebunden. Unity-PlayMode, Unity Editor, Android-Build, physisches Gerät, GitHub-CI, PR und Remote-Issue-Schließung wurden auf diesem Kandidaten nicht ausgeführt. Das vorhandene Runtime-Neustartverfahren ruft `RestAtCheckpoint()` auf, persistiert den Zustand und erzeugt anschließend eine neue `ArenaSimulation`; ein nativer Test dieses vollständigen Neustarts auf dem finalen Kandidaten bleibt ausstehend.
