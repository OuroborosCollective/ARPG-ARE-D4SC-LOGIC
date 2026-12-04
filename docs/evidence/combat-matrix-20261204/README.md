# Combat v2 encounter benchmark after the role tactics of issue #221

Rerun of the existing Core benchmark (`--combat-benchmark`, unchanged harness) after the role tactics (owner decision of
4 December 2026). Same seed (123), same three scripted policies, same 600-tick ceiling as the
[run of 3 December](../combat-matrix-20261203/README.md).

## Reproduction

```sh
git worktree add --detach ../arpg-matrix 2f8b36f
cd ../arpg-matrix
dotnet build Tests/CoreVerification/CoreVerification.csproj --configuration Release
dotnet Tests/CoreVerification/bin/Release/net8.0/CoreVerification.dll --combat-benchmark > encounters.csv
gzip -dc <your checkout>/docs/evidence/combat-matrix-20261204/encounters.csv.gz | cmp - encounters.csv
```

The file was produced from `2f8b36f` and reproduced byte for byte from `0cbfdd4`, which fixes three pursuit stalls found
in the independent review; that fix concerns the crypt only, so the arena benchmark does not move.
Uncompressed CSV, SHA-256 `884eb8d2086d3ead1aa085925a621c8bf2060f5e4bbef5b09751ea776ffd8f47`, 14,040 rows.

Main `8c5d310c` reproduced the stored file of 3 December byte for byte (SHA-256 `f002f9fadbc63f86…`), so the
comparison below is between two runs on this host with the same harness.

## Result

| State | CSV SHA-256 (first 16) | Wins | Defeats | Timeouts |
| --- | --- | ---: | ---: | ---: |
| main `8c5d310c` | `f002f9fadbc63f86` | 11,315 | 2,565 | 160 |
| role tactics `2f8b36f` | `884eb8d2086d3ead` | 11,315 | 2,565 | 160 |

The rule revision changed from 3 to 4, so `world_hash` differs in all 14,040 rows. 12,416 rows are identical in every
other column. The other 27 of the 39 opponent-and-policy groups are unchanged apart from the hash: the legacy opponents and
the ork grunt (role Melee, which has no tactic).

The 1,624 changed rows belong to the four role opponents with a tactic. No outcome changed:

| Opponent (role), policy | Wins | Rows changed | Mean HP lost, main → tactics | Median ticks of a win |
| --- | ---: | ---: | ---: | ---: |
| Centaur archer (Ranged), dodge, cast and heal | 408 → 408 | 200 | 13 → 12 | 11 → 11 |
| Centaur archer (Ranged), guard and heal | 408 → 408 | 60 | 9 → 10 | 19 → 19 |
| Centaur archer (Ranged), strike | 408 → 408 | 3 | 33 → 33 | 14 → 14 |
| Ork shaman (Ranged), dodge, cast and heal | 408 → 408 | 200 | 12 → 12 | 11 → 11 |
| Ork shaman (Ranged), guard and heal | 408 → 408 | 46 | 9 → 9 | 19 → 19 |
| Ork shaman (Ranged), strike | 408 → 408 | 1 | 30 → 30 | 14 → 14 |
| Centaur charger (Elite), dodge, cast and heal | 408 → 408 | 212 | 0 → 0 | 10 → 10 |
| Centaur charger (Elite), guard and heal | 408 → 408 | 260 | 63 → 40 | 25 → 25 |
| Centaur charger (Elite), strike | 408 → 408 | 111 | 76 → 74 | 18 → 18 |
| Ork warrior (Elite), dodge, cast and heal | 408 → 408 | 107 | 3 → 0 | 10 → 10 |
| Ork warrior (Elite), guard and heal | 408 → 408 | 272 | 83 → 41 | 27 → 28 |
| Ork warrior (Elite), strike | 408 → 408 | 152 | 55 → 48 | 22 → 22 |

"Mean HP lost" is the mean of `hp_lost_on_damage_ticks` over the 408 attempts.

## Reading and limits

- The largest movement: an elite against the guard-and-heal script takes about half the health it took before. The
  elite now waits for the recovery of an attack or a drink, at most 20 ticks; a player who mostly guards gives it few
  openings. Against attacking scripts the change is small. Whether elites should punish a passive player harder is a
  balance question for the owner.
- Archers back off from a close player. Against these scripts that barely changes the damage taken.
- Shield bearers and swarm creatures are not in the benchmark catalogue (`MonsterCatalog` has no such entry), so
  their tactics are covered by the Core tests only.
- Single-opponent scenarios with three fixed scripts on one seed. They show the direction of the change. They are
  not a balance verdict and replace no play test.
- Core only. Nothing here ran in Unity or on a device.
