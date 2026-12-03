# Windows test download

## Current requested outcome

Produce the Ashen Crypt Windows x64 standalone test build, package the verified
candidate as a ZIP and make that download available through `arelogic.space`
and `ashenkrypt.de`.

## Acceptance requirements

- Bind the real Unity build, package lock, declared private inputs, candidate
  file hashes and ZIP to their actual source revision.
- Preserve existing gameplay and deterministic Core contracts, and report real
  regression/native outcomes separately from portable fixture checks.
- Both website links must resolve to the intended ZIP. Record the served byte
  count and SHA-256; a successful page response alone is not download evidence.
- Label the deliverable as a test build. Windows hardware launch/input behavior
  remains unverified until the actual downloaded candidate is exercised on
  Windows and its observations are recorded.
- Retain failures, skipped checks and unresolved evidence boundaries in the
  delivery record.

## Deferred scope

Steam onboarding, paid activation, authentication, uploads, branch promotion
and Steam distribution are deferred. Existing prepared integration code may
remain; the current request does not resume live Steam operations.
