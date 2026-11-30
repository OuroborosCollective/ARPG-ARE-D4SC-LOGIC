from pathlib import Path
from datetime import datetime, timezone
import hashlib
import json
import os
import shutil
import subprocess
import sys

root = Path('/workspace/scratch/b6310ac69649/ashen')
folder = Path(__file__).resolve().parent
candidate_paths = [
    'Tests/CoreVerification/CausalKnowledgeGraphTests.cs',
    'Tests/CoreVerification/CausalRegressionTests.cs',
    'Tools/Director/KnowledgeGraph/CampReplay.cs',
    'Tools/Director/KnowledgeGraph/Program.cs',
    'Tools/Director/KnowledgeGraph/ObservedCampGraph.cs',
    'Tools/Director/KnowledgeGraph/verify.py',
]

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def now():
    return datetime.now(timezone.utc).isoformat()

def capture_source():
    return {
        'base_head': subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=root, text=True).strip(),
        'candidate_git_status': subprocess.check_output(['git', 'status', '--porcelain', '--', *candidate_paths], cwd=root, text=True),
        'candidate_files_sha256': {path: sha(root / path) for path in candidate_paths},
        'assets_tracked_diff_empty': not subprocess.check_output(['git', 'diff', '--', 'Assets'], cwd=root),
    }

receipt = {
    'kind': 'direct_inspector_execution',
    'evidence_owner': 'MOB-001 direct runner; NOT runtime_collector',
    'run_id': 'KGRAPH-001',
    'task_id': 'MOB-001',
    'scope': 'Forward verification of preexisting uncommitted candidate; no clean source or Unity claim',
    'started_at': now(),
    'network_namespace': os.readlink('/proc/self/ns/net'),
    'host_network_namespace': sys.argv[1],
    'user_namespace': os.readlink('/proc/self/ns/user'),
    'network_interfaces': [line.split(':', 1)[0].strip() for line in Path('/proc/net/dev').read_text().splitlines()[2:] if ':' in line],
    'network_device_table': Path('/proc/net/dev').read_text(),
    'route_table': Path('/proc/net/route').read_text(),
    'attestation': os.environ.get('CODEX_SDLC_NETWORK_POLICY'),
    'dotnet_executable': shutil.which('dotnet'),
    'sdk_version': subprocess.check_output(['dotnet', '--version'], text=True).strip(),
    'source_before': capture_source(),
    'commands': [],
}
if receipt['network_namespace'] == receipt['host_network_namespace']:
    raise SystemExit('Refusing direct evidence without a distinct network namespace')
if any(name != 'lo' for name in receipt['network_interfaces']):
    raise SystemExit('Refusing direct evidence with a non-loopback network interface')
commands = [
    ('build', ['dotnet', 'build', 'Tools/Director/KnowledgeGraph', '-c', 'Release', '--no-restore']),
    ('verify', ['python3', 'Tools/Director/KnowledgeGraph/verify.py', 'Tools/Director/KnowledgeGraph/bin/Release/net8.0/KnowledgeGraph.dll', str(folder)]),
]
exit_code = 0
for name, argv in commands:
    started_at = now()
    run = subprocess.run(argv, cwd=root, capture_output=True)
    (folder / (name + '.stdout.txt')).write_bytes(run.stdout)
    (folder / (name + '.stderr.txt')).write_bytes(run.stderr)
    receipt['commands'].append({
        'command': argv,
        'cwd': str(root),
        'started_at': started_at,
        'completed_at': now(),
        'exit_code': run.returncode,
        'stdout': name + '.stdout.txt',
        'stderr': name + '.stderr.txt',
    })
    print(name + ' exit=' + str(run.returncode), flush=True)
    if run.returncode:
        exit_code = run.returncode
        break
receipt['source_after'] = capture_source()
receipt['candidate_unchanged'] = receipt['source_before'] == receipt['source_after']
receipt['completed_at'] = now()
binary = root / 'Tools/Director/KnowledgeGraph/bin/Release/net8.0/KnowledgeGraph.dll'
receipt['executed_binary_sha256'] = sha(binary) if binary.exists() else None
receipt['files_sha256'] = {str(path.relative_to(folder)): sha(path) for path in sorted(folder.rglob('*')) if path.is_file()}
receipt['completed_commands_succeeded'] = len(receipt['commands']) == len(commands) and all(command['exit_code'] == 0 for command in receipt['commands'])
(folder / 'execution-receipt.json').write_text(json.dumps(receipt, indent=2) + '\n')
print(json.dumps({'receipt': str(folder / 'execution-receipt.json'), 'all_commands_exit_zero': receipt['completed_commands_succeeded'], 'candidate_unchanged': receipt['candidate_unchanged']}), flush=True)
if not receipt['candidate_unchanged']:
    raise SystemExit('Candidate bytes changed during direct inspection')
sys.exit(exit_code)
