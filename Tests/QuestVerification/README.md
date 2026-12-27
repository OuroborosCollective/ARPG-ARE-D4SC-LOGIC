# Quest tracker regressions

Restore Tests/CoreVerification/CoreVerification.csproj first. Run `bash Tests/QuestVerification/run.sh` from the repository root. An optional first argument names a private directory containing replacement C# files. All other sources come from this checkout. The command keeps separate build products and prints the evidence directory.

The harness exercises real production movement, story actions, refusals, save/load, quest text and minimap target placement. Fixture helpers arrange chapter checkpoints and some NPC contacts. The test extracts the HUD methods, supplies the five published Serach strings from the asset or simulates missing content, and records dot arguments and offsets. Other Unity dependencies use small headless adapters. The companion source checks compare authored positions and screen wiring.

Run the full CoreVerification suite separately. For a real canvas, camera and pooled icons, run the PlayMode case `QuestTrackerFollowsAcceptedStoryAndReplacesThePreviousDot`. The headless tests do not verify rendering, every quest, translations, or obstacle-aware navigation.
