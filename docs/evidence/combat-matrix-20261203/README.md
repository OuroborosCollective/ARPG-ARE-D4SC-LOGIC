# Combat v2 encounter benchmark after the enemy table of issue #127

Rerun of the existing Core benchmark (`--combat-benchmark`, unchanged harness) with a clean tree. The stored file was
produced from commit `20797574c29a7890b59617a5b0973a70a7245d40` and reproduced byte for byte from
`a13b9281e4b31ed5aed5ac559382e9a604757df8`, the last commit of this change that touches code. The commits that add or
refresh this folder change documentation only. The earlier run stays in `docs/evidence/combat-matrix-20261129/`.

The file was first stored from commit `ab86c6696b1427f0229c0e8404029c2ff0b9f215` (CSV SHA-256
`01701aa279417b6dbf454ac335efb5332696bf57af171a6a7c312b1988a340d7`). The review fixes that followed took two counters
no world saves out of the v2 world hash, so the `world_hash` column changed in all 14,040 rows. Every other column of
every row is identical between the two runs; all counts and tables below hold for both.

## Reproduction

The CSV holds a `world_hash` column, so it only reproduces from the recorded source. Build that commit in a worktree
of its own and compare with the stored file of the checkout you came from:

```sh
git worktree add --detach ../arpg-matrix a13b9281e4b31ed5aed5ac559382e9a604757df8
cd ../arpg-matrix
dotnet build Tests/CoreVerification/CoreVerification.csproj --configuration Release
dotnet Tests/CoreVerification/bin/Release/net8.0/CoreVerification.dll --combat-benchmark > encounters.csv
gzip -dc ../ARPG-ARE-D4SC-LOGIC/docs/evidence/combat-matrix-20261203/encounters.csv.gz | cmp - encounters.csv
```

Adjust the last path to the name of your checkout. A later revision may change the hash column again and then no
longer matches this file; that does not make the file wrong.

Uncompressed CSV, SHA-256 `f002f9fadbc63f86e4df2c2a251956b6349ba5cb94f69f6ec239414b55d93e0a`, 14,040 scenario rows.
Same seed (123), same three scripted policies and the same 600-tick ceiling as before.

## States compared

| State | CSV SHA-256 (first 16) | Wins | Defeats | Timeouts |
| --- | --- | ---: | ---: | ---: |
| Stored run of 29 Nov | `dfdd7c6da91e77b5` | 11,063 | 2,817 | 160 |
| main `cb3ff3d0`, rerun | `1b2ca0fb482491e9` | 11,063 | 2,817 | 160 |
| `ab86c669` (enemy table) | `01701aa279417b6d` | 11,315 | 2,565 | 160 |
| `20797574` and `a13b9281` (after the review fixes, stored here) | `f002f9fadbc63f86` | 11,315 | 2,565 | 160 |

The stored run and main differ in bytes but not in outcomes; the stored file predates the Haste recovery change.

## What moved from main to the enemy table

29 of 39 opponent-and-policy groups have the same number of wins. The ten that changed:

| Opponent, policy | Wins on main | Wins now | Attempts |
| --- | ---: | ---: | ---: |
| Ember warden, strike | 160 | 357 | 408 |
| Ember warden, dodge, cast and heal | 407 | 408 | 408 |
| Ember warden, guard and heal | 16 | 0 | 408 |
| Crypt boss, guard and heal | 16 | 7 | 408 |
| Rattler, dodge, cast and heal | 314 | 366 | 408 |
| Rattler, guard and heal | 2 | 5 | 408 |
| Rattler, strike | 29 | 32 | 408 |
| Rattler with waiting hunter, dodge, cast and heal | 52 | 82 | 96 |
| Rattler with following hunter, strike | 95 | 96 | 96 |
| Road bear, dodge, cast and heal | 374 | 364 | 408 |

Median ticks of winning runs changed by at most three for every opponent except the Rattler (229 to 253) and the
Rattler with a waiting hunter (249 to 266).

## Reading and limits

- The largest change is the ember warden under the strike policy. It fits the repaired fault (his melee swing no
  longer resolves as a pulse), but his chase speed and recovery pause changed in the same commits and the three
  effects were not measured separately.
- Two movements are recorded without an explanation: the guard-and-heal policy wins less often against the crypt
  boss and the ember warden, and the road bear yields ten fewer wins to the dodge policy although it tracks more
  slowly. Neither was investigated.
- These are outcomes of three fixed scripts on one seed in single-opponent scenarios. They show the direction of the
  change. They are not a balance verdict, set no thresholds and replace no play test.
- The matched seed and affix sensitivity mode was not rerun.
- Core only. Nothing here was executed in Unity or on a device.
