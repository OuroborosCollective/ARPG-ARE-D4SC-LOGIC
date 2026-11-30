---
run_id: "KGRAPH-001"
task_id: "BA-001"
producer: ba
status: draft
revision: 1
---

# User stories

The eight requirements derive from facts.yaml revision 1. Approved facts authorize scope; they do not establish implementation correctness or Owner acceptance. The existing candidate and original direct RED/GREEN runs predate KGRAPH-001. This package specifies forward verification.

| REQ ID | Actor | Need | Value | Priority |
| --- | --- | --- | --- | --- |
| REQ-001 | Maintainer | Inspect existing causal nodes and edges read-only, retaining their canonical gameplay, save, memory, quest and controller owners. | Explain the existing system without introducing another authority. | must_have |
| REQ-002 | Maintainer | Run the existing CLI operations dependents, export, unverified and why. | Navigate causes, consequences, the graph and evidence gaps. | must_have |
| REQ-003 | Evidence reviewer | Require an independent receipt digest and a fresh real replay of the same binary revision before an observed query. | Tie observed claims to reproducible execution. | must_have |
| REQ-004 | Evidence reviewer | Reject foreign revisions, tampered evidence and invalid causal relationships. | Prevent invalid input from becoming trusted evidence. | must_have |
| REQ-005 | Maintainer | Obtain canonically sorted output bytes and stable digests using existing IDs. | Compare and reproduce graph results reliably. | must_have |
| REQ-006 | Simulation owner | Preserve the existing 100-ms simulation tick. | Keep authoritative simulation timing unchanged. | must_have |
| REQ-007 | Evidence reviewer | Distinguish source evidence, managed replay evidence and unverified controller or Unity claims. | Read each conclusion within its proven boundary. | must_have |
| REQ-008 | Product Owner | Receive a reviewable candidate and its evidence without automatic merge, issue closure or acceptance. | Make the final decision from actual results and explicit limits. | must_have |
