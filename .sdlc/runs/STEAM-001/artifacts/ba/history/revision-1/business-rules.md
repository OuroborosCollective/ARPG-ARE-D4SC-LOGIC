---
run_id: "STEAM-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# Business rules

| Rule ID | Related REQ | Rule | Exception | Owner | Claim IDs |
| --- | --- | --- | --- | --- | --- |
| BR-001 | REQ-001 | Windows delivery requires a real Windows x64 build and Windows launch/input evidence for the existing playtest. | No alternate-platform result substitutes for Windows evidence. | product-owner | CLAIM-001, CLAIM-005, CLAIM-006 |
| BR-002 | REQ-002 | Only a candidate whose complete actual files and provenance pass independent verification may be packaged or uploaded. | Failed or unavailable verification blocks the operation. | product-owner | CLAIM-005 |
| BR-003 | REQ-003 | Use the requested UnityBuildUploader source for the explicitly configured Playtest app and Windows depot; keep credentials and SDK state external to source and the player. | Missing prerequisites produce an explicit failure. | product-owner | CLAIM-002, CLAIM-003, CLAIM-005 |
| BR-004 | REQ-003 | Upload records transport status and does not automatically activate a Steam branch. | None authorized by this requirement. | product-owner | CLAIM-002, CLAIM-003, CLAIM-005 |
| BR-005 | REQ-004 | Setup must cover app, depot, launch options, build account, upload, separate activation and tester access; availability requires authenticated provenance and tester installation/launch. | Setup documentation or upload success alone is insufficient. | product-owner | CLAIM-002, CLAIM-004, CLAIM-005 |
| BR-006 | REQ-005 | Preserve existing gameplay, deterministic 100-ms Core timing, presentation and persistence ownership; required failures and missing evidence remain visible. | No weakened gate or synthetic runtime success is permitted. | product-owner | CLAIM-005, CLAIM-006 |
