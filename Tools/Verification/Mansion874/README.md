# Mansion door checks for #874

These probes stay outside Unity's Assets directory. The regular regression suite uses Tests/CoreVerification/MansionDoorProjection874.cs. No private mesh, scene, save or recording is committed.

## Offline

Work at the Pallisade root with the approved private Wildwood layout and a restored CoreVerification project. Export M pointing to the private parent of authoring and D to a fresh absolute evidence directory containing control-v4.bytes. Use Python 3 with NumPy and assertions enabled. Run `bash Tools/Verification/Mansion874/check.sh`. The two independent entry points walk the route and apply the visibility rule. The geometry probes sample the actual V6 leaves at three heights, with a separate V4 control for the doorway rays.

## Private PlayMode run

1. Use Blender in background with auto-execution disabled and run export874.py against the hash-bound authoring files. This creates v6-portal-uv.bytes in D.
2. Run `python3 Tools/Verification/Mansion874/prepare.py "$D/overlay" "$D/v6-portal-uv.bytes"` at the project root. It prepares only the changed files, including a test hook in ResourceLandPresentation. Never import this directory as part of a shipping build.
3. Present the prepared files in a temporary private mount at the Pallisade project path. Keep the existing editor lock and isolated profile policy. Set QA874 to D, QA874_ART to M/authoring and QA874_OUT to a fresh private output directory. With the pinned editor and ASHEN_OPEN_WORLD_PALLISADE enabled, run MansionPhysics874Tests and MansionCircuit874Tests. Retain the XML, editor log and frames, inspect the A/B/A comparison, then confirm the original project hashes.

These tests require the private materials, maps, scenes and geometry. An offline pass does not establish a rendered open-world circuit.
