#!/usr/bin/env python3
"""Test guard for pull requests into main (owner order 2026-12-12).

A pull request may add tests, never weaken them. Between the base and the head of the pull request it compares:

- Core checks: ``check(``/``require(``/``Require(`` call sites under ``Tests/`` (the engine-free Core suites).
- Unity tests: ``[Test]`` and ``[UnityTest]`` methods under ``Assets/Tests/``.
- Python tests: ``def test_`` functions under ``Tests/`` and ``Tools/``.
- Skip markers: NUnit ``Ignore``/``Explicit`` attributes in C# and ``@unittest.skip``/``@pytest.mark.skip`` decorators
  in Python, in those test trees.
  ``Assert.Ignore`` stays allowed: tests that need private art use it when the art is absent.

The three counts must not fall and the skip markers must not grow, unless the owner put the label
``tests-removal-approved`` on the pull request. Guarded files (workflows, this guard, packages, project version, the
save sections, the Core test registry) may change only with the label ``owner-approved``; the tests label does not open
them. The guard reads the two commits only; it runs no project code.
"""
import argparse
import json
import os
import re
import subprocess
import sys

TESTS_LABEL = "tests-removal-approved"
OWNER_LABEL = "owner-approved"

GUARDED = (
    ".github/",
    "scripts/ci/test_guard.py",
    "Packages/manifest.json",
    "Packages/packages-lock.json",
    "ProjectSettings/ProjectVersion.txt",
    "Assets/Scripts/Core/SaveSections.cs",
    "Tests/CoreVerification/Program.cs",
    "Tests/CoreVerification/CoreVerification.csproj",
)

COUNTERS = (
    # name, path prefixes, file suffix, pattern
    # The suites name each check by label through a local check(...)/require(...) delegate or Program.Require(...).
    ("Core checks", ("Tests/",), ".cs", re.compile(r"(?<![\w.])(?:check|Check|require|Require)\s*\(")),
    ("Unity tests", ("Assets/Tests/",), ".cs", re.compile(r"\[\s*(?:UnityTest|Test)\b")),
    ("Python tests", ("Tests/", "Tools/"), ".py", re.compile(r"(?m)^\s*(?:async\s+)?def\s+test_")),
)
# C#: an NUnit attribute list entry ("[Ignore(...)]", "[Test, Explicit]"); Assert.Ignore(...) calls do not match.
# Python: a skip decorator.
SKIPS = {".cs": re.compile(r"[\[,]\s*(?:Ignore|Explicit)\b"),
         ".py": re.compile(r"(?m)^\s*@(?:unittest\.skip|pytest\.mark\.skip)")}
SKIP_TREES = (("Tests/", ".cs"), ("Assets/Tests/", ".cs"), ("Tests/", ".py"), ("Tools/", ".py"))


def _git(repo, *args):
    return subprocess.run(["git", *args], cwd=repo, check=True, capture_output=True).stdout


def _blobs(repo, ref, wanted):
    """Text of every file under the commit whose path satisfies ``wanted``."""
    listing = _git(repo, "ls-tree", "-r", "-z", ref).split(b"\0")
    entries = []
    for line in listing:
        if not line:
            continue
        meta, path = line.split(b"\t", 1)
        mode, kind, sha = meta.split()
        name = path.decode("utf-8", "replace")
        if kind == b"blob" and mode != b"120000" and wanted(name):
            entries.append((name, sha.decode()))
    if not entries:
        return {}
    batch = subprocess.run(["git", "cat-file", "--batch"], cwd=repo, check=True, capture_output=True,
                           input="".join(sha + "\n" for _, sha in entries).encode()).stdout
    texts, at = {}, 0
    for name, _ in entries:
        header_end = batch.index(b"\n", at)
        size = int(batch[at:header_end].split()[2])
        texts[name] = batch[header_end + 1:header_end + 1 + size].decode("utf-8", "replace")
        at = header_end + 1 + size + 1
    return texts


def _in(name, prefixes, suffix):
    return name.endswith(suffix) and name.startswith(prefixes)


def measure(repo, ref):
    trees = {(p, s) for _, prefixes, s, _ in COUNTERS for p in prefixes} | set(SKIP_TREES)
    texts = _blobs(repo, ref, lambda n: any(_in(n, (p,), s) for p, s in trees))
    counts = {}
    for name, prefixes, suffix, pattern in COUNTERS:
        counts[name] = sum(len(pattern.findall(t)) for n, t in texts.items() if _in(n, prefixes, suffix))
    counts["skip markers"] = sum(len(SKIPS[n[n.rfind("."):]].findall(t)) for n, t in texts.items()
                                 if any(_in(n, (p,), s) for p, s in SKIP_TREES))
    return counts


def changed_files(repo, base, head):
    out = _git(repo, "diff", "--name-only", "-z", base, head).split(b"\0")
    return [p.decode("utf-8", "replace") for p in out if p]


def evaluate(repo, base, head, labels=()):
    """Problems that block the pull request; an empty list lets it through."""
    labels = set(labels)
    problems = []
    before, after = measure(repo, base), measure(repo, head)
    if TESTS_LABEL not in labels:
        for name, _, _, _ in COUNTERS:
            if after[name] < before[name]:
                problems.append("%s fell from %d to %d" % (name, before[name], after[name]))
        if after["skip markers"] > before["skip markers"]:
            problems.append("skip markers grew from %d to %d" % (before["skip markers"], after["skip markers"]))
    if OWNER_LABEL not in labels:
        for path in changed_files(repo, base, head):
            hit = next((g for g in GUARDED if path == g or (g.endswith("/") and path.startswith(g))), None)
            if hit:
                problems.append("guarded file changed: %s (needs the owner's label '%s')" % (path, OWNER_LABEL))
    return problems


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--base", required=True)
    parser.add_argument("--head", required=True)
    parser.add_argument("--repo", default=".")
    args = parser.parse_args(argv)
    labels = json.loads(os.environ.get("PR_LABELS") or "[]")
    before, after = measure(args.repo, args.base), measure(args.repo, args.head)
    for name in before:
        print("%-14s %6d -> %6d" % (name, before[name], after[name]))
    problems = evaluate(args.repo, args.base, args.head, labels)
    for problem in problems:
        print("::error::" + problem)
    if problems:
        print("Blocked. Tests may only grow. Removing or skipping tests needs the owner's label '%s'; guarded files "
              "need '%s'." % (TESTS_LABEL, OWNER_LABEL))
        return 1
    print("Test guard passed.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
