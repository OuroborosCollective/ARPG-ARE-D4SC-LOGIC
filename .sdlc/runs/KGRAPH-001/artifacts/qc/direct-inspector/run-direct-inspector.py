from datetime import datetime, timezone
from pathlib import Path
import hashlib
import json
import os
import shutil
import subprocess
import sys

ROOT = Path('/workspace/scratch/b6310ac69649/ashen')
RUN = ROOT / '.sdlc/runs/KGRAPH-001'
OUT = Path(__file__).resolve().parent
REVISION = '73ae0ffdc714efae64f71e6aa23c930b785d2855'
DLL = ROOT / 'Tools/Director/KnowledgeGraph/bin/Release/net8.0/KnowledgeGraph.dll'


def now():
    return datetime.now(timezone.utc).isoformat()


def sha(content):
    return hashlib.sha256(content).hexdigest()


def identity():
    head = subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=ROOT, text=True).strip()
    assert head == REVISION, head
    rows = []
    for item in json.loads((RUN / 'tasks/MOB-001.handoff.json').read_text())['files']:
        raw = (ROOT / item['path']).read_bytes()
        committed = subprocess.check_output(['git', 'show', head + ':' + item['path']], cwd=ROOT)
        actual = sha(raw)
        assert item['repository'] == 'coordinator' and raw == committed and actual == item['sha256'], item['path']
        rows.append({'path': item['path'], 'actual_sha256': actual, 'native_handoff_sha256': item['sha256'], 'committed_bytes_match': True})
    assert not subprocess.check_output(['git', 'diff', '27a506c0f0fe7eefc45f375d342cbed407e4305f', head, '--', 'Assets'], cwd=ROOT)
    return {'source_revision': head, 'files': rows, 'assets_diff_from_base_empty': True}


receipt = {
    'kind': 'direct_independent_qc_execution',
    'run_id': 'KGRAPH-001',
    'task_id': 'QC-001',
    'executor': '/root/acceptance_audit',
    'evidence_owner': 'QC direct execution; not a native runtime_collector record',
    'scope': 'Managed Core local committed product validation; no clean remote CI, Unity, APK or device claim',
    'started_at': now(),
    'host_network_namespace': sys.argv[1],
    'network_namespace': os.readlink('/proc/self/ns/net'),
    'user_namespace': os.readlink('/proc/self/ns/user'),
    'network_device_table': Path('/proc/net/dev').read_text(),
    'route_table': Path('/proc/net/route').read_text(),
    'network_policy_attestation': os.environ.get('CODEX_SDLC_NETWORK_POLICY'),
    'dotnet_executable': shutil.which('dotnet'),
    'dotnet_sdk': subprocess.check_output(['dotnet', '--version'], text=True).strip(),
    'source_before': identity(),
    'commands': [],
}
interfaces = [line.split(':', 1)[0].strip() for line in receipt['network_device_table'].splitlines()[2:] if ':' in line]
assert receipt['network_namespace'] != receipt['host_network_namespace']
assert interfaces == ['lo'] and receipt['network_policy_attestation'] == 'disabled'


def execute(label, command, expected=0):
    started = now()
    result = subprocess.run(command, cwd=ROOT, capture_output=True)
    (OUT / (label + '.stdout.txt')).write_bytes(result.stdout)
    (OUT / (label + '.stderr.txt')).write_bytes(result.stderr)
    receipt['commands'].append({
        'name': label, 'command': command, 'cwd': str(ROOT), 'started_at': started,
        'completed_at': now(), 'expected_exit_code': expected, 'actual_exit_code': result.returncode,
        'stdout': label + '.stdout.txt', 'stderr': label + '.stderr.txt',
        'stdout_sha256': sha(result.stdout), 'stderr_sha256': sha(result.stderr),
    })
    print(label, 'actual exit', result.returncode, 'expected', expected, flush=True)
    if result.returncode != expected:
        raise RuntimeError(label + ': ' + result.stderr.decode(errors='replace'))
    return result


try:
    execute('build', ['dotnet', 'build', 'Tools/Director/KnowledgeGraph', '-c', 'Release', '--no-restore'])
    execute('verify', ['python3', 'Tools/Director/KnowledgeGraph/verify.py', str(DLL), str(OUT)])
    source = execute('source-export', ['dotnet', str(DLL), REVISION,
                     'Tests/CoreVerification/Fixtures/road-before-meeting-NMF1.txt', 'export'])
    missing = execute('missing-pin', ['dotnet', str(DLL), REVISION, 'inspect-camp',
                      str(OUT / 'camp-replay.json'), 'export'], expected=2)
    assert not missing.stdout and b'Usage:' in missing.stderr
    observed = json.loads((OUT / 'camp-observed-graph.json').read_bytes())
    replay_bytes = (OUT / 'camp-replay.json').read_bytes()
    replay = json.loads(replay_bytes)
    readback = json.loads((OUT / 'camp-readback.json').read_bytes())
    source_graph = json.loads(source.stdout)
    assert source_graph['Proof'] == 'SOURCE_ONLY' and source_graph['SourceRevision'] == REVISION
    assert all(edge['ValidationStatus'] == 'SOURCE_ONLY' for edge in source_graph['Result']['Edges'])
    assert observed['SourceRevision'] == replay['sourceRevision'] == readback['sourceRevision'] == REVISION
    assert observed['Scope'] == replay['scope'] == readback['scope'] == 'MANAGED_CORE_REPLAY'
    assert observed['SourceBinding'] == replay['sourceBinding'] == readback['sourceBinding'] == 'BUILD_DECLARED'
    assert observed['BinarySha256'] == replay['binarySha256'] == sha(DLL.read_bytes())
    assert observed['ReceiptSha256'] == readback['receiptSha256'] == sha(replay_bytes)
    assert readback['replayMatches'] and replay['inspectionUnchanged'] and replay['coldReloadSameBytes']
    canonical = {key: observed[key] for key in ('Contract', 'SourceRevision', 'SourceBinding', 'Scope',
                    'ReceiptSha256', 'BinarySha256', 'SourceGraphDigest')}
    canonical.update(observed['Result'])
    encode = lambda value: json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(',', ':')).encode()
    assert observed['Digest'] == sha(encode(canonical))
    for item in [*observed['Result']['Nodes'], *observed['Result']['Edges']]:
        section = item['ProofRef'].split('#/', 1)[1]
        assert item['ProofChecksum'] == sha(encode(replay[section]))
        prefix = 'https://github.com/OuroborosCollective/ARPG-ARE-D4SC-LOGIC/blob/' + REVISION + '/'
        assert item['SourceRef'].startswith(prefix)
        assert (ROOT / item['SourceRef'].removeprefix(prefix)).is_file()
    gaps = [item for item in observed['Result']['Edges'] if item['ValidationStatus'] == 'UNVERIFIED']
    assert len(gaps) == 2 and {item['Relation'] for item in gaps} == {'causal-effect-on-controller-choice', 'displayed-by'}
    assert replay['controller']['EvaluatedTick'] < replay['report']['LearnedTick']
    receipt['output_audit'] = {
        'source_revision': REVISION, 'source_binding': observed['SourceBinding'], 'scope': observed['Scope'],
        'nodes': len(observed['Result']['Nodes']), 'edges': len(observed['Result']['Edges']),
        'unverified_relations': [item['Relation'] for item in gaps],
        'receipt_sha256': sha(replay_bytes), 'observed_graph_digest': observed['Digest'],
        'export_file_sha256': sha((OUT / 'camp-observed-graph.json').read_bytes()),
        'independent_graph_digest_matches': True, 'all_independent_proof_checksums_match': True,
        'controller_evaluated_tick': replay['controller']['EvaluatedTick'], 'report_learned_tick': replay['report']['LearnedTick'],
        'source_only_output_preserved': True, 'inspection_unchanged': replay['inspectionUnchanged'],
        'cold_reload_same_bytes': replay['coldReloadSameBytes'], 'missing_pin_rejected_without_stdout': True,
    }
    receipt['result'] = 'passed'
except Exception as error:
    receipt['result'] = 'failed'
    receipt['error'] = str(error)
    raise
finally:
    receipt['source_after'] = identity()
    receipt['candidate_unchanged'] = receipt['source_before'] == receipt['source_after']
    receipt['executed_binary_sha256'] = sha(DLL.read_bytes()) if DLL.exists() else None
    receipt['completed_at'] = now()
    receipt['files_sha256'] = {str(path.relative_to(OUT)): sha(path.read_bytes()) for path in sorted(OUT.rglob('*'))
        if path.is_file() and path.name not in ('execution-receipt.json', 'driver.stdout.txt', 'driver.stderr.txt')}
    (OUT / 'execution-receipt.json').write_text(json.dumps(receipt, indent=2) + '\n')
assert receipt['candidate_unchanged']
print(json.dumps({'result': receipt['result'], 'output_audit': receipt['output_audit'], 'candidate_unchanged': True}), flush=True)
