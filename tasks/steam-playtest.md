# Windows and Steam Playtest delivery

## Requested outcome

Extend the existing Ashen Crypt playtest to Windows and Steam. Integrate
[UnityBuildUploader](https://github.com/JamesVeug/UnityBuildUploader) with the
existing Unity project and provide the setup needed for a Steam Playtest.

## Requirements

- Produce a Windows x64 player from the pinned Unity project and an identified
  source revision, including the existing gameplay scenes and input behavior.
- Seal and independently verify the candidate's actual files, build report,
  package lock identity, and source revision before packaging or upload.
- Upload only the verified player to an explicitly configured Steam Playtest app
  and Windows depot. Keep credentials and SDK state outside source control and
  outside the distributable player.
- Provide reviewable setup instructions for the Steam Playtest app, depot,
  Windows launch options, build account, upload, branch activation, and tester
  access. Keep activation separate from uploading a candidate.
- Preserve existing gameplay and deterministic core behavior. Retain regression
  checks and add meaningful artifact, configuration, and native integration
  checks.
- Distinguish source checks, native build success, Windows runtime behavior,
  upload transport, and Steam readback. Missing evidence remains unverified;
  synthetic fixtures are never live runtime or publishing evidence.

## Acceptance evidence

Delivery requires a revision-bound successful Windows build, sealed artifact
verification, Windows launch/input smoke evidence, and regression results.
Steam availability additionally requires authenticated evidence binding the
intended app, depot, BuildID, branch, and candidate provenance, followed by a
tester installation and launch. An upload exit code alone is insufficient.
