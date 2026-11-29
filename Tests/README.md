# Ashen Crypt rule and PlayMode tests

Run `dotnet run --project Tests/CoreVerification/CoreVerification.csproj --configuration Release` from the project root to exercise the authoritative rules. The following cases moved from `ArenaBootSmokeTests` to that executable for issue #64.

| Former PlayMode test | Core method | Coverage |
| --- | --- | --- |
| `SharedSimulationCanBeDrivenWithoutUnityPhysics` | `Program.TestCollisionAndMovement` | Seed `0xBEEF`, one rightward input, positive X after one step, 100 ms per step |
| `NewPracticeFormatRoundTripsInUnity` | `ProgressionTests.Run` | Award exactly 10⁵⁰ XP to a fresh progression, write AC5, reload, compare hash and verify the restored level exceeds UInt64.MaxValue |
| `PersonalNpcMemoryRoundTripsInUnity` | `NpcSocialTests.Run` | Seed 137, help nearby NPC 0, reload, verify eight personal positive points and compare progression hashes |

The remaining boot smoke tests exercise the actual client. They check its hero, enemies and camera, observe simulation advancement behind the passage, and compare the visible NPC with its simulated position.

The HUD tests `ExperienceBarStaysFiniteBeyondDoubleRange` and `QuestChronicleReadsPersistedCoreProgressOnly` still run in Unity and call the actual `ArenaRuntime` projection methods. They now belong to `ArenaHudLayoutTests`, so these two cases no longer build and tear down the entire entry scene or modify PlayerPrefs during setup.

## Selecting a PlayMode subset

Use the Unity Test Runner’s category filter or append the following arguments to the normal licensed test command. The categories apply to fixtures in `AreArpg.PlayMode.Tests` and `AshenCrypt.MemoryForge.PlayTests`.

| Tests wanted | Runner arguments |
| --- | --- |
| Camera, HUD, material assignments, village projection and passive art fixtures | `-testPlatform PlayMode -testCategory Presentation` |
| Boot, shared entry scene, loot and camp flows, and the Memory Forge sample | `-testPlatform PlayMode -testCategory RuntimeFlow` |
| Full PlayMode baseline or regression | `-testPlatform PlayMode` without name or category filters |

The shared entry fixture exercises projections as part of complete scene flows. Its methods retain their existing `PrivateArt`, `PlayerRun` and `Profiling` labels where applicable. For the full-suite timing comparison, keep editor version, test assemblies, explicit-test settings, overlay and renderer fixed. Retain the source SHA, XML duration, case counts and outcomes from both runs.
