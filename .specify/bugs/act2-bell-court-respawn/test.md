# Bug Verification: Akt-II-Hof-Wiedereinstieg an der Glockenlaterne

- **Slug**: `act2-bell-court-respawn`
- **Tested**: 2026-12-14
- **Assessment**: [assessment.md](./assessment.md)
- **Fix**: [fix.md](./fix.md)
- **Result**: Core-Verhalten reproduziert und nach lokalem Fix verifiziert; native Unity-Verifikation auf Kandidat ausstehend
- **Base revision**: `e24f646f9e3567c373ab60802f279c55e074513a`
- **Branch**: `fix/334-act2-bell-court-respawn`

## Ergebnis

Der neue positionsgenaue Core-Test ist vor dem Produktionsfix rot geworden und danach im unveränderten vollständigen CoreVerification-Projekt grün. Das rote Signal war spezifisch: Nach Laterne entzünden, Rasten, Speichern und Laden meldete der Core `(1000,55500)` statt `(1000,52000)`; die Laternen-/Hofzustände waren beim Laden vorhanden, und direkt nach der Rast stand der Spieler bereits auf dem Sollanker. Der unangezündete Legacy-Kontrollstand blieb am bisherigen Wiedereinstieg.

## Ausgeführte Checks

| Check | Befehl / Aktion | Ergebnis | Grenze |
|---|---|---|---|
| Core RED vor Produktionsfix | `dotnet run --project Tests/CoreVerification/CoreVerification.csproj --configuration Release` | Exit 1 am neuen Check `court-act-two-lit-lantern-load-resumes-at-the-exact-anchor`; erwartet `(1000,52000)`, tatsächlich `(1000,55500)`, vorherige Position ebenfalls `(1000,55500)` | Kein Compiler-/Setupfehler; dies ist die gezielte falsche Core-Position |
| Core GREEN nach Fix | derselbe vollständige `dotnet run`-Befehl | Exit 0; `ALL PASS: 32945 deterministic core assertions`; neuer Check erwartet und erhält Spieler-/Vorherposition `(1000,52000)` | Lokaler Core-Lauf, kein Unity-Editor-Lauf |
| Altstand-Kontrolle | im neuen Core-Verhaltenstest: Akt-II-Hof ohne angezündete Laterne speichern/laden | PASS; bleibt exakt `(1000,55500)` | Bewahrt den bisherigen unangezündeten Einstieg |
| Laternen- und Save-Regeln | vollständiger Core-Lauf einschließlich `GlockenlaterneTests` | PASS; Abschnittsroundtrip, Laternenmasken und `lantern-legacy-save-remains-byte-identical` | Save-Format blieb unverändert |
| Test Guard | `python3 -m unittest Tests.Preflight.test_test_guard -v` | 13/13 PASS | Wächtertests, nicht der PR-Head-Guard gegen einen veröffentlichten Commit |
| Unity-/Android-Vertrags-Preflight | `python3 scripts/ci/unity_contract.py preflight` | PASS: `Static Unity/Android configuration contract PASS; actual Unity runtime UNVERIFIED` | Belegt ausdrücklich keine Runtime-Ausführung |
| Diff-Prüfung | `git diff --check` | PASS | Kein Whitespacefehler |
| SDLC-Preflight | `node .sdlc/runtime.cjs preflight --json` | `ready: true`; Services und Execution `not_checked` | Kein SDLC-Run und keine Anwendungsausführung |

## Konsolenevidence

Die vollständigen Core-Ausgaben sind komprimiert archiviert: [RED-Log](./evidence/core-red.log.gz) und [GREEN-Log](./evidence/core-green.log.gz).

- Unkomprimiertes RED-Log SHA-256: `bc60b9f937c1624a111e82e9c7d2cfcc67af6bd1ff8de483c67787808a5f113e`
- Komprimiertes RED-Log SHA-256: `f2ebf212ae34baa4f01bef5de0d96b653dd18ba929b133c6d1ab8671392fe6a5`
- Unkomprimiertes GREEN-Log SHA-256: `880b5ad9ee291ca88977e4412d8b3c6659f9b5548dce62169b733d887e848159`
- Komprimiertes GREEN-Log SHA-256: `493724ecdfdfcfc4a91e5ed3373e86cd920a02967beb3315719d89dafc77ddea`
- SHA-256 des binären Source-/Test-Diffs (vor Erstellung dieses Reports): `e01a14827b78bb8db5c630969186e6729f4b96439ced40280ede0286efa60752`

## Getrennte Unity-Evidence

Unity-PlayMode-Workflow [#49212604709](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/49212604709) lief auf der Basisrevision `e24f646f9e3567c373ab60802f279c55e074513a`, also **vor** dem lokalen Core-Fix. Der gezielte Test `GlockenlaterneStandsAtEveryCheckpointAndBurnsBrighterOnceLit` war Passed. Der Gesamtworkflow war Failed (275 bestanden, 2 fehlgeschlagen, 123 übersprungen); die Fehler waren `AschenwachtPathIsFreeOfBackdropGeometry` und `HunterBearRescuePersistsAndProjectsReviewedAnimations`. Dies ist weder ein Lauf des neuen Positions-/Load-Verhaltens noch ein Unity-GREEN für den lokalen Kandidaten.

## Offene Abnahme

`ArenaRuntime.Restart()` ruft `RestAtCheckpoint()` auf, schreibt den Charakterstand und konstruiert anschließend eine neue Simulation. Der hier ausgeführte RED/GREEN-Test prüft die kalte Save-/Load-Konstruktion und die unangezündete Legacy-Kontrolle, aber nicht den vollständigen Unity-Restart auf dem Kandidaten. Vor externem Abschluss sind Unity 6000.6.8f1 PlayMode und ein revisiongebundener CI-/Readback-Lauf erforderlich. APK, Gerät, Commit, Push, PR und Issue-Schließung sind nicht erfolgt.
