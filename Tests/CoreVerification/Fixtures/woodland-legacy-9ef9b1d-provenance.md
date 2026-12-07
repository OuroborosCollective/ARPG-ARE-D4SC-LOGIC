# Independent Woodland 16-monster reference

Captured on 2026-12-06 before any production edits from exact Git revision `9ef9b1d2801cf607c47612430425dc8c06a6fdf8`. The capture program is the sibling `woodland-legacy-9ef9b1d.capture.cs.txt`; it was added only to an isolated snapshot of that revision, never to the reference production source.

## Reference source identities

| Original file | SHA-256 |
| --- | --- |
| `Assets/Scripts/Core/WoodlandLayout.cs` | `ed1efc4b69e786b0e1fd202ae0922d57d77ba1bd48651b80b38a9b947ee74894` |
| `Assets/Scripts/Core/WoodlandState.cs` | `40b8cb51ae85f78a0520a9226e94f8e118a98e4d3263db65de3393ac0e9a8890` |
| `Assets/Scripts/Core/LootCatalog.cs` | `afc16bee2a83430d15a37f94f911555717176b4875633ede2f0d40f5302dca05` |
| `Assets/Scripts/Core/LootItem.cs` | `a1c13dfaaee0477ede3f72bcca15f8fa423409d58d22983a66d1b0ea013719be` |
| `Tests/CoreVerification/WoodlandTests.cs` | `3cad90a20e25323ddf12eb342e6914f207d1a985c3e649d1423d7920850557db` |
| `Tests/CoreVerification/CoreVerification.csproj` | `bb87fc28bf7954c3b68fc16c7f81c4bb4dc1ef39c3544f5285751d90b32bb480` |

## Frozen outputs

| File | SHA-256 |
| --- | --- |
| `woodland-legacy-9ef9b1d-layouts.txt` | `29901306aced642d08e391749832105251ea72252f8217d822692eeb96b8360b` |
| `woodland-legacy-9ef9b1d-saves.txt` | `a9bb1b6e4b2dd64b29467f45580592f404a12fdc729ef375b0e254e55e4eea46` |
| `woodland-legacy-9ef9b1d.capture.cs.txt` | `9c504c677e2375b014367ea11ffda090b194c5f0d9bb881ee8f45be2f6f02458` |

## Contents and limits

The layout file covers seeds 0 through 127. Its columns record each seed, SHA-256 of all 567 floor cells, SHA-256 of 567 sampled heights, exact chest mask and positions, exact first-sixteen spawn records, and a SHA-256 of the fixed-order v1/v2 weapon/supply/guaranteed-knight receipts. The last columns record the old RNG state after its original 40 draws (8 clearings + 12 joins + 16 kinds + 4 chest decisions) and the next eight kinds. The changed implementation is compared against these frozen expected values; it never creates its own expected baseline.

The save file contains five actual save/token pairs: accepted before entry, forest entry, pending field pauldron, acquired/equipped field pauldron and mill after the actual south exit. The two pauldron cases explicitly use a low-HP/position fixture; the original production damage, kill, drop, pickup, equip and canonical save/load paths produce the results. They are test fixtures, not production user saves. Versions 1 and 2 were emitted by the unchanged old writer. The pre-existing `region-checkpoints-2f296b2.txt` remains untouched.

## Reproduction

Check out the exact reference revision with its tracked source/tests/resources. Copy the capture text to `Tests/CoreVerification/WoodlandBaselineCapture.cs` in that isolated checkout. Build using .NET SDK 8.0.428, then execute the capture entry point with a separate output directory:

```sh
dotnet build Tests/CoreVerification/CoreVerification.csproj -t:Rebuild -p:StartupObject=WoodlandBaselineCapture
dotnet Tests/CoreVerification/bin/Debug/net8.0/CoreVerification.dll /absolute/reference-output
```

The original capture ran with the task's Linux seccomp network-isolation wrapper. Recompute the three SHA-256 values above after reproduction. Do not regenerate these fixtures from the changed density implementation. Remove the added capture entry point before running the baseline normal Program; the normal project requires its tracked repository data and `AGENTS.md` root marker. The successful baseline run reported 27,816 assertions. Failed setup attempts are retained separately in the delivery evidence and are not baseline product failures.
