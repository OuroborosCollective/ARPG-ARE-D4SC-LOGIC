# Combat v2 encounter benchmark

The Core executed 14,040 scenarios twice. Both executions produced identical input and final-world hashes and identical measured outcomes in every scenario. One fixed seed and three scripted policies yielded 11,063 victories, 2,817 defeats and 160 timeouts. These frequencies describe the specified policies on the included fixtures. Human win rates, control feel and frame times require separate observations.

## Reproduction

Build and run from this revision of the repository. The ordinary Core test invocation continues to run its regression suite. The optional argument selects the benchmark. On Linux the uncompressed CSV has SHA-256 `dfdd7c6da91e77b5a63bf421ce54fb923d966c60493201a761f52de89f09b21e`. The compressed raw observations are included beside this document.

```sh
dotnet build Tests/CoreVerification/CoreVerification.csproj --configuration Release
dotnet Tests/CoreVerification/bin/Release/net8.0/CoreVerification.dll --combat-benchmark > encounters.csv
gzip -dc docs/evidence/combat-matrix-20261129/encounters.csv.gz | cmp - encounters.csv
```

The main comparison uses 102 hand items, four starting mastery builds (all admitted skills at levels 1, 25, 50 or 99), eleven opponents and three policies. The paired hunter comparison adds 24 regional hand items, four levels, two party states and the same policies. Characters gain experience on effective actions during a run. Shields are equipped alone over the standard unarmed offense. The first eligible actual final-crypt receipt for each of the 78 randomly generated weapons/shields fixes its upgrade and affixes. The other 24 hand items use their regional definitions and fixed attributes. The CSV records all four equipped affix values. The twelve mace/spear definitions with no admitted associated skill have `training=none`; their mastery mapping needs a gameplay decision.

The test sets up fresh scenario characters with weapon experience, one acquired item and one small flask. The simulation decides acceptance, cost, damage, movement, mastery, healing and outcomes. The crypt and ember scenarios retain a single original spawned opponent. Named catalog opponents use their production spawn and AI at five metres in the arena. The two story bosses use the actual road and den checkpoint owners. The hunter comparison starts after recruitment and varies whether the hunter travels to the den or waits on the road. This extra pair has a common prior rescue and differs from the standard unaccompanied den scenario. The Aschbeter uses a separate stance-and-flanking encounter and does not participate in this HP-based comparison.

All runs use seed 123, 100 ms ticks and a ceiling of 600 ticks. Ticks include approach time and all action phases. `enemy_hp_removed` includes ally damage. `hp_lost_on_damage_ticks` sums negative net player-health changes on individual simulation steps, so healing and damage within one tick can offset one another. `warning_ticks` counts positive boss/monster windup at the decision point. The input hash covers every offered movement direction and action, including rejected inputs. The world hash covers the final canonical state. Both hashes support repeatability comparisons. For a victory, elapsed seconds are ticks divided by ten and encounter DPS is enemy HP removed divided by those seconds. A victory records a dead target and a living player. The road encounter may still have consequences for the hunter. A timeout means the target and player were both alive at the cutoff.

## Outcomes

Each column below counts wins. Each standard opponent has 408 attempts per policy. Each hunter control has 96. The median time covers winning runs only, pooled across policies.

| Opponent | Strike | Guard and heal | Dodge, cast and heal | Median victory, s |
| --- | ---: | ---: | ---: | ---: |
| Ghoul | 408 | 408 | 408 | 0.9 |
| Knight | 408 | 408 | 408 | 2.4 |
| Ork grunt | 408 | 408 | 408 | 1.0 |
| Ork shaman | 408 | 408 | 408 | 1.4 |
| Ork warrior | 408 | 408 | 408 | 2.4 |
| Centaur archer | 408 | 408 | 408 | 1.5 |
| Centaur charger | 408 | 408 | 408 | 2.0 |
| Crypt boss | 403 | 16 | 408 | 10.3 |
| Ember Warden | 160 | 16 | 407 | 14.2 |
| Road bear | 0 | 27 | 374 | 26.3 |
| Rattler | 29 | 2 | 314 | 22.9 |
| Rattler, hunter following | 95 | 95 | 96 | 11.6 |
| Rattler, hunter waiting | 1 | 0 | 52 | 24.9 |

The strike policy approaches until in primary range and requests primary attacks. The guard policy also raises guard during announced windups and requests its flask at or below half health after the warning clears. The third policy times a dodge during the last three warning ticks, uses Ruin when ready, heals below half health and explicitly approaches the hunter to trigger the road encounter. The 160 timeouts all occurred for twenty bows or staves on the road under the first two policies. These policies stopped at attack range before the quest began. The third policy's higher rate includes that pathing difference and the use of Ruin as well as dodging. Its wins cannot isolate the contribution of any one action.

The runs recorded 3,336 blocks, 6,667 dodged attacks and 2,374 consumed flasks. Among the 119 opponent/policy/level groups with a victory in the main comparison, no one item was tied for fastest in every group. Thirteen more groups had no winner. This comparison uses one receipt per random item and one seed. Matchups across additional affix rolls, encounter mixes, guard break and true stagger telemetry, and human/native playtests remain open.

## Persistence boundary

The ordinary Core suite exercises real saves on both sides of a committed heavy strike and a flask effect in the Rattler den. A pre-impact restart returns idle with committed focus and cooldown and no delayed hit. After impact, the enemy retains the injury and receives no second hit. A flask before its effect remains in inventory with no healing. After its effect the player keeps the heal and the flask remains consumed. The canonical character checkpoint stores this progress. The normal Unity save also carries hero HP, the health of each fixed crypt enemy, and any of its pending loot receipts. Cold load returns the player to idle. A dead crypt guardian cannot grant a second reward. Road, mill, village and generated-area saves continue to use their own health checkpoint where available.

## Matched seed and affix sensitivity

A second CLI mode compares two combat seeds (123, 98765) and two actual final-crypt loot receipts for each of the 78 randomly acquired hand items. Each pair uses the same weapon ID, rarity, upgrade points and set of active affix types. At least one affix magnitude differs. Both seed settings use the same receipt pair. Fixed-source regional gear has no random affixes. This test covers the ghoul, ork shaman, crypt boss and Ember Warden. Each starts from the supplied combat seed rather than a checkpoint with a saved RNG state. Each combination uses the same movement and combat policy; a change in combat state can change its next requested input.

With all four mastery builds and three policies, the 14,976 rows took 29,952 simulation executions including exact repeats. The uncompressed CSV digest is `1361c36af5c40c96c3aa957ad1e86294f6508fc5965f57b7f924fc1954496104`. The comparison script checks receipt identity and the four per-affix values before counting a seed pair. For a roll pair it checks the same active types, changed magnitudes, equal rarity and equal upgrade points. TTK comparisons count only victories in both arms.

| Factor changed | Matched pairs | Same win time | Faster victory | Slower victory | Changed outcome | Same non-winning outcome |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| World seed 123 → 98765 | 7,488 | 5,084 | 112 | 712 | 58 | 1,522 |
| Original → alternate affix roll | 7,488 | 5,682 | 100 | 146 | 18 | 1,542 |

Examples use 100 ms ticks. With the same `axe_1h_newbie.1` roll at level 1 against the ghoul, primary attacks won in 14 ticks under both seeds. With its tactical policy against the crypt boss the same roll took 106 and 125 ticks. At level 25, the reference `axe_1h_newbie.2` against the Ember Warden won at tick 117 under seed 123 and lost at tick 118 under seed 98765. Holding seed 123 fixed for a level-1 tactical Ember Warden run, its two rolls (Power 372 vs. 699 bp and Haste 1313 vs. 1337 bp) took 202 and 174 ticks to win. Those two affixes vary together in this comparison.

```sh
dotnet Tests/CoreVerification/bin/Release/net8.0/CoreVerification.dll --combat-sensitivity > sensitivity.csv
python3 docs/evidence/combat-matrix-20261129/compare_sensitivity.py sensitivity.csv
sha256sum sensitivity.csv
```
