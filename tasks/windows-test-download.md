# Windows test download

## Current requested outcome

Produce the Ashen Crypt Windows x64 standalone test build, package the verified
candidate as a free public test ZIP and make that download available through
`arelogic.space`, `ashenkrypt.de`, and `itch.io`.

## Acceptance requirements

- Bind the real Unity build, package lock, declared private inputs, candidate
  file hashes and ZIP to their actual source revision.
- Preserve existing gameplay and deterministic Core contracts, and report real
  regression/native outcomes separately from portable fixture checks.
- Both website links must resolve to the intended ZIP. Record the served byte
  count and SHA-256; a successful page response alone is not download evidence.
- Publish an itch.io project offering the same Windows ZIP without a required
  payment. Verify the downloadable bytes against the packaged candidate and
  record the actual public project URL; an editor draft is not publication.
- Label the deliverable as a test build. Windows hardware launch/input behavior
  remains unverified until the actual downloaded candidate is exercised on
  Windows and its observations are recorded.
- Retain failures, skipped checks and unresolved evidence boundaries in the
  delivery record.
- Keep publication access failures and missing authentication explicit until
  the real website and itch.io downloads can be verified.

## Deferred scope

Steam onboarding, paid activation, authentication, uploads, branch promotion
and Steam distribution are deferred. Existing prepared integration code may
remain; the current request does not resume live Steam operations.
