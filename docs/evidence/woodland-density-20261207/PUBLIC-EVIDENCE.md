# Public evidence selection for Woodland save-family compatibility

This package is a reviewable file overlay on published base e31f50568cb23e05dc6ee3a0abec2178f51b1f2c, tree 20bedcbe47ebe3f2749c95ad043713293dd9d70b. It does not create a commit or approve a release.

## Original bytes

The 23 current product and test files are unchanged copies. Every file matches the actual Core-GREEN source-after manifest; the 18 prepared test files also match v4, and the other five match the recorded implementation. public-source-binding.json gives the relative paths and exact SHA256/Git-blob hashes.

The selected historical six fixtures plus the selected eight-dead fixture, exporters, contracts, source manifests, and small Core-RED assertion logs retain their original bytes. Integer-valued fixture data was not reserialized. Historical artifact manifests may bind locally retained, unselected originals by SHA256; their presence does not mean every historical artifact is part of this package.

The eleven copies under public-contract are explicitly non-authoritative historical contracts. Their original and copied SHA256 values are recorded there. The complete authoritative run remains local.

## Derived public views

Files under public-results are deliberately reduced JSON views of the identified actual records and NUnit XML. They are **not byte-identical raw originals**. Each view records the exact SHA256 of its raw input, which remains local. public-results/result-index.json records each public view's own SHA256.

All native test case names, results, labels, durations, failure messages, and skip reasons are retained. Absolute host paths are neutralized if present. Full stack traces and process, command, environment, session, and grant metadata are omitted. Durations remain the original XML strings.

The views contain the actual 30,297-assertion Core baseline, the two Core RED diagnostics, the actual 31,526-assertion Core GREEN run, native V26 baseline (354 total: 231 passed, 62 failed, 61 skipped), V28 RED (15: 6 passed, 9 failed), V29 controls (2 passed), and V30 GREEN (15 passed). The baseline failures and skips remain failures and skips. The completed 369-case suite is included with 247 passed, 61 failed, and 61 skipped (native exit 2). The explicit baseline-to-current comparison preserves all 354 existing verdicts, shows the one expected improvement, and identifies the 15 added passing cases. It does not claim that the full suite passes.

## Deliberate exclusions

The unselected first eight-dead export attempt, large full Core stdout logs, archives, build outputs, caches, private overlays, raw native XML, and raw execution metadata are not public files in this selection. The originals and their hashes remain locally available for provenance and review. No direct Git-blob reference to excluded raw metadata is published.

This is a local publication proposal. No upload, tree, commit, ref, pull request, SDLC state change, or new test execution is performed by preparing it.
