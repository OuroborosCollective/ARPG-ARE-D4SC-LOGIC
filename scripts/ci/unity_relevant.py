"""Decide whether a pull request needs the Unity PlayMode run (owner decision 2026-12-17, option A).

Only one Unity run can hold the Personal licence at a time, so every pull request waits in one queue. A change that
cannot alter what Unity builds, nor how its result is judged, skips the run. The rule fails closed: a path that is not
known to be outside the Unity project, an empty change list, or a git error all mean "run Unity".

Usage in CI: python3 scripts/ci/unity_relevant.py --base <sha> --head <sha>  (prints unity=true|false for GITHUB_OUTPUT)
"""
import argparse
import os
import posixpath
import subprocess
import sys

# Always run: these judge or define the Unity result, even though they sit in otherwise skipped folders.
ALWAYS = (
    '.github/workflows/unity-playmode-smoke.yml',
    'scripts/ci/validate_unity_playmode.py',
    'scripts/ci/unity_relevant.py',
)
# Core fixtures are shared: PlayMode tests read some of them at run time (ChamberDressingRuntimeTests reads
# Tests/CoreVerification/Fixtures/walkways-main-b20b41c-crypt.txt), so a changed fixture runs Unity.
ALWAYS_PREFIXES = ('scripts/events/', 'Tests/CoreVerification/Fixtures/')

# Outside the Unity project: documentation, Core tests (they run in the core check), preflight tests, art tools,
# the other workflows and the remaining CI scripts.
SKIP_PREFIXES = ('docs/', 'Tests/CoreVerification/', 'Tests/Preflight/', 'Tools/', '.github/workflows/', 'scripts/')


def _normal(path):
    path = posixpath.normpath(path)
    return None if path.startswith('../') or path in ('..', '.') or path.startswith('/') else path


def needs_unity(paths):
    """True unless every changed path is known to lie outside the Unity project."""
    found_path = False
    for raw in paths:
        found_path = True
        path = _normal(raw)
        if path is None or path in ALWAYS or path.startswith(ALWAYS_PREFIXES):
            return True
        if path.startswith(('Assets/', 'Packages/', 'ProjectSettings/')):
            return True
        if path.startswith(SKIP_PREFIXES):
            continue
        if '/' not in path and path.endswith('.md'):
            continue  # Memory.md, AGENTS.md, README.md at the repository root
        return True
    return not found_path


def changed_files(base, head, repo='.'):
    # Classify repository-root paths even when invoked below the root with diff.relative enabled.
    # A committed submodule revision still counts when Git is configured to ignore it.
    # Unlike the three-dot form, --merge-base fails if Git finds several merge bases.
    out = subprocess.run(['git', '-C', repo, 'diff', '--no-relative', '--name-only', '-z', '--no-renames',
                          '--ignore-submodules=none', '--merge-base', base, head, '--'],
                         capture_output=True, timeout=120, check=True)
    # Git's NUL format preserves literal names, including newline and backslash bytes.
    if not out.stdout:
        return []
    if not out.stdout.endswith(b'\0'):
        raise ValueError('unterminated Git path list')
    return [os.fsdecode(path) for path in out.stdout[:-1].split(b'\0')]


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument('--base', default='')
    parser.add_argument('--head', default='')
    parser.add_argument('--repo', default='.')
    args = parser.parse_args(argv)
    try:
        if not args.base or not args.head:
            raise ValueError('no pull request range (manual run)')
        paths = changed_files(args.base, args.head, args.repo)
        unity = needs_unity(paths)
        reason = f'{len(paths)} changed file(s)'
    except Exception as error:  # fail closed: any doubt runs Unity
        unity, reason = True, f'could not read the change list ({error.__class__.__name__}); running Unity'
    print(f'unity={"true" if unity else "false"}')
    print(f'Unity PlayMode run needed: {unity} ({reason})', file=sys.stderr)
    return 0


if __name__ == '__main__':
    sys.exit(main())
