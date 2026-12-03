---
run_id: "STEAM-001"
task_id: "MOB-001"
producer: frontend
status: draft
revision: 1
---

# Windows test publication: independent delivery summary

## Current result and limits

The public itch.io project delivers the intended Windows test ZIP without
payment, a Cookie header or an Authorization header. The full response and a
separate subsequent disk read both yielded **892008677 bytes** and SHA-256
`ae9fd26f4336e0d2aa303028b8e0bc93d19c0e55eacde9c4768699b3f1a40b37`.

This proves the itch.io transport boundary for the existing candidate. It does
not prove Windows execution or complete the three-channel delivery. Publication
and byte readback through `arelogic.space` and `ashenkrypt.de` remain unverified.
The Windows-hardware launch/input criterion AC-002 is also unverified. No
implementation handoff, quality gate or final acceptance is claimed here.

The canonical assignment is revision 1, facts revision 2, for
`STEAM-001/MOB-001`. The PM dispatch brief is revision 2. The actual activated
worker is `/root/windows_itch_publication`. Its repository baseline is
`1a3a8e5895912542c7d2c8691c051528fdc1639d`. The existing `mobile` application
mapping denotes this Unity repository; this task did not build Android.

## Candidate identity and prior work

| Item | Observed identity |
| --- | --- |
| ZIP name | `AshenCrypt-Windows-x64-test-74f57b6.zip` |
| ZIP bytes | `892008677` |
| ZIP SHA-256 | `ae9fd26f4336e0d2aa303028b8e0bc93d19c0e55eacde9c4768699b3f1a40b37` |
| Native build source | `74f57b6f6cbbe10c247b48ffe5846e5f6ee1b005` |
| Native build source tree | `171804c36dad89e6460fee79d4724ce28fb1647d` |
| Separate packager source | `7791c42d2a8075c7907e04d12130ca28f86f5bbb` |
| Unity / target / backend | `6000.6.8f1` / `StandaloneWindows64` / `Mono2x` |
| Public project | [Ashen Krypt – Aschenlande](https://arelogic.itch.io/ashen-krypt-aschenlande) |
| Public free-download entry | [Purchase / optional-contribution page](https://arelogic.itch.io/ashen-krypt-aschenlande/purchase) |
| Public upload identifier | `21051740` |
| Observed final delivery host | `dl.itch.zone` |

The native build, packager, desktop help, first ZIP, pricing documentation,
project draft and first upload attempt predate this dispatch. They are not new
worker product writes. The existing
[Windows acceptance record](../../../../../docs/evidence/windows-standalone-20261203/acceptance.md)
retains their actual source revisions, earlier failures, native results,
regressions and limitations.

At `2026-12-03T11:42:02.942605Z`, this worker independently streamed and hashed
both the original staged ZIP and the copy in `itchio-zip-only`. Both matched the
size and digest above; that upload directory contained exactly that one file.

The worker also opened the original archive and read its actual embedded
reports. There are 211 file entries: 207 player files and four evidence files.
This is an archive readback, not a new native build or Windows runtime run.
An additional file-set read at `2026-12-03T11:59:22.998262Z` confirmed exact
equality with the manifest's 207 unique player paths plus the four reports,
with no duplicate archive paths.

| Embedded report | SHA-256 independently read |
| --- | --- |
| `evidence/manifest.json` | `9ad4cc0b9b93d858a51e5c26d125132cac7c74069b95756bd2ac75bdb0cf6631` |
| `evidence/build-report.json` | `acec7914b64b0be991ea50db4ca21af85daade9f0972e2c20aaef86ee6de4694` |
| `evidence/staging-report.json` | `56d0eeb45ead5b8937bdb932f1d230e9831c32667dbd96b159710f095518d7e1` |

The build report identifies `Succeeded`, 0 errors and 54 warnings. Its input
digest is `ac4c0c96a057ee9c8bfae868a013913f0d3e42a5ec1b432d74391a3f273dcda1`;
the package-lock digest is
`8a12eadf27abe3ea2048c8754fa751c401b71d8576d832ab22d5fcb5064c7afa`.
The manifest agrees with those values and the actual build-report digest. The
staging report identifies packager `7791c42` and script digest
`02cd0fc2dc424dc5af775570c4d108637d252c90dc6bfaec878f3341e175caa9`.
The embedded `runtimeVerified`, `windowsRuntimeVerified` and
`steamReadbackVerified` flags remain false where present.

## Actual operators

| Operation | Actual operator and attribution |
| --- | --- |
| Prior native build, packaging and first draft/upload work | Pre-existing work; preserved under its original source/provenance record |
| Credential-bearing Butler upload, attempt 2 | Root; not this worker |
| Public publication state first encountered | Already published when root observed it; the publishing operator is unknown to this worker and is not relabelled as root |
| Bilingual game title/description/install instructions and concept-art disclosure | Root reported actual saves; this worker independently read the resulting public text |
| Candidate hashing, anonymous public route, complete download and separate downloaded-file hashing | `/root/windows_itch_publication` |
| Devlog and subsequent GLB-offer work | Separate root work; outside this worker's MOB-001 contribution |
| Own-site publication interfaces | Root-owned; no completed publication/readback supplied to this worker yet |

No credentials, account-specific authentication state, payment information,
cookies or temporary access URLs are recorded in this artifact.

## Upload outcome, kept separate from public delivery

Root's second Butler invocation used the existing ZIP-only directory,
`--no-auto-unzip`, the target `arelogic/ashen-krypt-aschenlande:windows-zip`,
and user version `74f57b6`.

This worker independently read the second-attempt receipt. It records
`completed`, exit 0, operator `root`, and update time
`2026-12-03T11:42:42Z`. Its declared source size/digest match the worker's own
source-file hash. Butler `15.32.0` was independently observed from the actual
version command's stderr with exit 0.

The upload receipt is 502 bytes, SHA-256
`7ce9bfb68a4202966de5690720246e48eb4748bfedbeefc0101e04bbc182f5e4`.
Its 349-byte log has SHA-256
`edc2f8e1dd1747707548c77ec08d86482968b6417d97d1ec6477799dc370ebb9`.
The log mentioned processing. That mention and exit 0 were not treated as
public availability. The receipt still correctly carries
`publicDownloadVerified: false`; the later independent observation below is a
separate result. The original failed upload attempt was not overwritten.

## Public route and complete byte verification

The first worker request to the public project returned HTTP 200 at
`2026-12-03T11:43:27.767608Z`. The optional-contribution page returned HTTP 200
at `2026-12-03T11:44:18.003009Z` and visibly offered the no-payment path.

The worker followed the normal publicly delivered client flow:

1. Read the public optional-contribution page without a session.
2. Use its public meta CSRF value as the site's own client does; request the
   normal free download page. No checkout or payment was submitted.
3. Read the visible Windows download button and its current upload identifier.
4. Request the corresponding normal public file endpoint. No proxy override,
   quarantine bypass or access-control workaround was used.
5. Stream the full HTTPS response, count and hash every byte, and persist the
   received ZIP under this attempt's separate filename.
6. Read the stored file independently and compare its full size and digest.

The early preparatory probe stopped before its POST because it looked for the
CSRF value in the unfilled form input. Reading the public client established
that it uses the public meta element. The corrected ordinary route returned
HTTP 200 and a real download page at
`2026-12-03T11:46:58.461600Z`. Token values stayed in process memory.

### First full-stream attempt: outcome unknown

The first full-stream command returned `SSH_SHELL_OUTCOME_UNKNOWN`, no
exitcode and no output. Its request identifier is
`54bdf39920784473ac6ad583030cba0f`; its execution identifier is
`097e752cb23c4db09299d5305e7245a5`; its command digest is
`a7abf850c0fda4e634c4f4d724440fbe0dc7390cfe324222f05524e28f11de48`.

Separate stdout/stderr reads were empty and at EOF. At
`2026-12-03T11:53:42.014072Z`, a process-name/start-time inventory found no
Python process started that day except the inspector itself. No process
command lines or environments were read. The first download command was no
longer running and had produced no recoverable complete-byte receipt. Its
outcome remains unknown; it is not upgraded to success or assigned an invented
exitcode.

### Second full-stream attempt: completed and independently reconciled

A separate detached controller was actually launched at
`2026-12-03T11:55:41.605162Z`. Its launcher returned exit 0; that launch was not
the download result. The controller observed the download worker's real exit
code after the complete body read.

| Observation | Actual result |
| --- | --- |
| Body download started | `2026-12-03T11:55:47.929322+00:00` |
| Complete body finished | `2026-12-03T11:56:03.339688+00:00` |
| Actual worker exit observed | `2026-12-03T11:56:03.354921+00:00` |
| Worker exit code | `0` |
| Purchase / free-route / download-page / file-endpoint / file response | HTTP 200 at each boundary |
| Cookie / Authorization headers | Neither sent |
| Payment submitted | No |
| Complete response bytes | `892008677` |
| Complete response SHA-256 | `ae9fd26f4336e0d2aa303028b8e0bc93d19c0e55eacde9c4768699b3f1a40b37` |
| Separate stored-file read observation | `2026-12-03T11:56:31.750709+00:00` |
| Separate stored-file size/SHA comparison | Both exactly match the original candidate |
| Final MIME type | `application/octet-stream` |
| Content length | `892008677` |
| ZIP signature | `504b0304` |
| Final delivery host | `dl.itch.zone` |

The public endpoint was
`https://arelogic.itch.io/ashen-krypt-aschenlande/file/21051740`.
The ephemeral access parameters and CDN URL were neither printed nor saved.
They are obtained again through the normal public free route when needed.

Actual files are retained in the authorized VPS stage
`/var/lib/unityarpg/workspaces/ashen-pr213-native-20261203/steam-001`:

- `itchio-public-readback-74f57b6-attempt2.py`, script SHA-256
  `785c42707161316e509abc2adfe2b0a4f6dbc072b1df26f71de0e81aebb5b37b`.
- `itchio-public-readback-74f57b6-attempt2.status.json`,
  2260 bytes, SHA-256
  `ac3dc164a311c5902f08c302b1f7e7e507f7241b6a7e0990d15160d231b883a5`.
- `itchio-public-readback-74f57b6-attempt2.log`, 12,785 bytes of actual progress
  output, SHA-256
  `db188256f954d9b6fffbc9aa61afead6de9c49ffd157d0f5347839faf8512af5`.
- `itchio-public-readback-74f57b6-attempt2.zip`, the independently rehashed
  received file.

The terminal receipt's `sha256` is the complete-body digest. Its retained
`sha256_of_bytes_so_far` belongs to the last downloading checkpoint: 889,192,448
bytes at `2026-12-03T11:56:03.188098Z`, independently read from the progress
log. It must not be interpreted as the terminal digest. The receipt is
preserved unchanged; its complete-body `sha256` and the independent full-file
hash above resolve the 892,008,677-byte file identity.

These are operator observations and original download artifacts. They are not
runtime-collector evidence and are not placed in the collector-owned evidence
directory.

## Public text readback

At `2026-12-03T11:51:13.926131Z`, a fresh anonymous public project request
returned HTTP 200, 27,494 response bytes, SHA-256
`d7287384278c505dd89956ef2b4455a2560cb3aee368db0ca576d7e973f31eb2`.
The visible authored content included:

- German and English game description, installation and controls.
- A zero required price and optional donations, with the no-donation route.
- The correct ZIP filename, source version, byte count and SHA-256.
- Explicit statements in both languages that Windows-hardware startup,
  graphics, audio and saving/loading are not yet verified.
- A German/English notice that the cover and six gallery images are concept
  art, not gameplay screenshots of this Windows build.

The download page also showed bilingual install instructions and the open
Windows-hardware test. These are timestamped public observations; they do not
prove that every future page revision remains unchanged.

## Requirements and remaining work

| Requirement | Reconciled boundary | Remaining boundary |
| --- | --- | --- |
| REQ-001 — Windows player build provenance | Existing native report/source/pin/backend reconciled | AC-002: downloaded candidate has not run on Windows hardware; the whole requirement is not claimed complete |
| REQ-002 — Verified Windows ZIP | Original, upload-source copy and actual itch.io-delivered ZIP have identical full bytes; embedded provenance read back | Historical negative/seal/native checks retain their original evidence; no new native run is claimed |
| REQ-003 — Steam distribution deferred | No Steam upload, promotion or tester distribution performed by this worker | Steam remains outside current live distribution |
| REQ-004 — Steam setup deferred | No Steam setup, login, account creation or paid activation performed | Steam prerequisites are not used to block the approved free ZIP |
| REQ-005 — Preserved runtime contracts | No product source/test/generated changes; Core, tick, save and presentation sources untouched by this worker | Assigned current-task collectors and independent integration/QC are still outstanding |
| REQ-006 — Public test downloads | itch.io free route, full bytes, bilingual test label and limitations verified | Each own-site public entry and its full downloaded bytes remain separately unverified |

No complete three-channel delivery is claimed. Root reported that Hostinger
access was still unconfirmed when this summary was prepared; this worker has
not independently exercised that account boundary. Own-site URLs and readbacks
must follow actual publication, not a guessed link or an itch.io result.

The assigned commands remain `sdlc_test`, `sdlc_typecheck`,
`mobile_analyze`, `foundation_verify` and `sdlc_validate`.
They have not been executed for this worker handoff. Root is coordinating their
real isolated GitHub Actions execution and byte-for-byte import under the
declared policy. No local disabled-network attestation is set. The earlier
configuration collector result does not substitute for these current-task
checks, public transport or Windows hardware.

The task remains `running`. The worker has not requested `awaiting_review` or
`completed`, authored a typed delivery report, approved a gate, or claimed
final acceptance. Those steps must follow the actual complete requirements and
runtime-generated authority records.

## Integrity and ownership

The worker read `AGENTS.md`, `Memory.md`, the logbook handoff, assignment,
PM scope, requirements review and acceptance criteria. The real local Director
route returned `CANDIDATES_ONLY`, execution `NONE` and runtime evidence
`NOT_EXECUTED`; its engineering catalog was missing. Release Director and
Quality Lab guidance was read and applied to keep build, transport and device
evidence separate. No advisor/model runtime is inferred from that routing.

Repository writes for this contribution are limited to this genuine frontend
artifact. Product `changedFiles` is truthfully `[]`. Existing committed
production/tests are not claimed as new writes. Memory already has the logical
task entry and was not edited again. Logbook continuation and later formal
collector/import/gate work remain coordinator-owned. No commit, push or merge
was performed by this worker.
