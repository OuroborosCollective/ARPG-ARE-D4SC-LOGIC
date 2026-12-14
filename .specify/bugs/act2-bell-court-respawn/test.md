# Bug Verification: Akt-II-Hof-Wiedereinstieg an der Glockenlaterne

- **Slug**: `act2-bell-court-respawn`
- **Tested**: 2026-12-14
- **Assessment**: [assessment.md](./assessment.md)
- **Fix**: [fix.md](./fix.md)
- **Result**: Core-Verhalten vor Fix reproduziert und auf Code-Commit verifiziert; Unity-Kandidatenabnahme ausstehend
- **Code commit**: `ff0360e8b437520fa210a9a800ca996f906cb91f`
- **Branch**: `fix/334-act2-bell-court-respawn`
- **Pull request**: [Draft #340](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/340)

## Ergebnis

Der positionsgenaue Core-Test ist vor dem Produktionsfix rot geworden und danach im unveränderten vollständigen CoreVerification-Projekt grün. Das rote Signal war spezifisch: Nach Laterne entzünden, Rasten, Speichern und Laden meldete der Core `(1000,55500)` statt `(1000,52000)`; Laternen- und Hofstatus waren geladen, und direkt nach der Rast stand der Spieler bereits auf dem Sollanker. Der unangezündete Legacy-Kontrollstand behielt `(1000,55500)`.

## Ausgeführte Checks

| Check | Befehl / Aktion | Ergebnis | Grenze |
|---|---|---|---|
| Core RED vor Produktionsfix | `dotnet run --project Tests/CoreVerification/CoreVerification.csproj --configuration Release` | Exit 1 am neuen Check; erwartet `(1000,52000)`, tatsächlich `(1000,55500)`, Previous-Position ebenfalls `(1000,55500)` | Gezielte Positionsabweichung, kein Compiler-/Setupfehler |
| Core GREEN auf Code-Commit | derselbe vollständige Befehl, zuletzt direkt auf `ff0360e8b437520fa210a9a800ca996f906cb91f` ausgeführt | Exit 0; `ALL PASS: 32945 deterministic core assertions`; Ist und Previous-Position `(1000,52000)` | Lokaler Core-Lauf, kein Unity-Editor-Lauf |
| PR-Test-Guard | `python3 scripts/ci/test_guard.py --base <origin/main> --head ff0360e8b437520fa210a9a800ca996f906cb91f --repo .` | PASS; Core checks 4450→4456, Unity tests 572→572, Python tests 215→215, Skip-Marker 19→19 | Guard zählt keine entfallenen Tests und keine neuen Skip-Marker |
| Test-Guard-Unit-Tests | `python3 -m unittest Tests.Preflight.test_test_guard -v` | 13/13 PASS | Unit-Tests des Wächters |
| Unity-/Android-Vertrags-Preflight | `python3 scripts/ci/unity_contract.py preflight` | PASS: `Static Unity/Android configuration contract PASS; actual Unity runtime UNVERIFIED` | Belegt ausdrücklich keine Runtime-Ausführung |
| Diff-Prüfung | `git diff --check` | PASS | Kein Whitespacefehler |
| GitHub-PR-Checks, letzter Readback | `gh pr checks 340` | Guard SUCCESS; Core und Chromium-Preview IN_PROGRESS; lizenzierter Unity-PlayMode-Job SKIPPED; vier Checks SUCCESS insgesamt | PR-Head beim Readback war Code-Commit `ff0360e8`; keine Unity-Runtime-Freigabe |

## Konsolenevidence

Vollständige Komprimierte Core-Ausgaben: [RED-Log](./evidence/core-red.log.gz) und [GREEN-Log](./evidence/core-green.log.gz).

- Unkomprimiertes RED-Log SHA-256: `bc60b9f937c1624a111e82e9c7d2cfcc67af6bd1ff8de483c67787808a5f113e`
- Komprimiertes RED-Log SHA-256: `f2ebf212ae34baa4f01bef5de0d96b653dd18ba929b133c6d1ab8671392fe6a5`
- Unkomprimiertes GREEN-Log SHA-256: `880b5ad9ee291ca88977e4412d8b3c6659f9b5548dce62169b733d887e848159`
- Komprimiertes GREEN-Log SHA-256: `493724ecdfdfcfc4a91e5ed3373e86cd920a02967beb3315719d89dafc77ddea`
- SHA-256 des binären Source-/Test-Diffs: `e01a14827b78bb8db5c630969186e6729f4b96439ced40280ede0286efa60752`

## Getrennte Unity-Evidence

Unity-PlayMode-Workflow [#49212604709](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/actions/runs/49212604709) lief auf der Basisrevision `e24f646f9e3567c373ab60802f279c55e074513a`, also vor dem lokalen Core-Fix. Der gezielte Test `GlockenlaterneStandsAtEveryCheckpointAndBurnsBrighterOnceLit` war Passed. Der Gesamtworkflow war Failed (275 bestanden, 2 fehlgeschlagen, 123 übersprungen). Dies ist weder ein Lauf des neuen Positions-/Load-Verhaltens noch ein Unity-GREEN für den Kandidaten.

## Offene Abnahme

`ArenaRuntime.Restart()` ruft `RestAtCheckpoint()` auf, schreibt den Charakterstand und konstruiert anschließend eine neue Simulation. Der RED/GREEN-Test prüft die kalte Save-/Load-Konstruktion und die unangezündete Legacy-Kontrolle, aber nicht den vollständigen Unity-Restart auf dem Kandidaten. Unity 6000.6.8f1 PlayMode für Load und Runtime-Todesneustart, APK und Gerät sind offen. [Draft-PR #340](https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/pull/340) bleibt bis zur erforderlichen Abnahme nicht gemergt; Issue #334 ist offen.
