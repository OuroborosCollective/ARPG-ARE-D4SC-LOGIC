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

## Comparing regional camera captures

Run the PlayMode methods `AschepassLandmarksFollowTheRealChapterJourney` (crypt, village, road and mill) or `AschepassStoreAndCryptFollowTheSavedInvestigation` (store and hidden crypt) in the licensed editor at each source revision. Give each run its own private `ASHEN_REGION_OUTPUT` directory and retain its NUnit result XML. Both runs need the regional capture instrumentation and the same private overlay, renderer and camera setup.

With Python 3 and Pillow, compare the two detail-camera frames. Supply the expected full Git SHA and dirty-source SHA256 for each run from the source readback.

```bash
python3 scripts/forge/compare_region_captures.py muehle "$before_dir" "$after_dir" \
  --before-xml "$before_xml" --after-xml "$after_xml" \
  --before-source "$before_identity" --after-source "$after_identity" \
  --output "$private_directory/mill-comparison"
```

Use `--roi X Y WIDTH HEIGHT` to measure an image rectangle in pixels from the top left. The output directory contains a private side-by-side PNG with a thresholded difference mask and a JSON report. The report binds source identities, test XML, native manifests, input PNGs, camera and renderer. Within each revision the tool recalculates the native detail-on/off pixel count. Between revisions it measures detail-on versus detail-on, requiring matching recorded camera, renderer, ambient/sun/fog settings, LOD bias, simulation clocks and world hash.

Review lighting, animation, occlusion, material appearance and HUD readability in the actual captures. The tool reports changed pixels and leaves the visual judgment pending. Re-run the offline contract tests with `python3 -m unittest discover -s scripts/forge -p 'test_compare_region_captures.py' -v`.
