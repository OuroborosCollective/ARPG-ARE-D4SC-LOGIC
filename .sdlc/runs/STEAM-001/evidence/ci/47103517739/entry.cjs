const fs = require('node:fs');
const os = require('node:os');
const crypto = require('node:crypto');
const {spawnSync, execFileSync} = require('node:child_process');
const YAML = require('/work/.sdlc/tooling/node_modules/yaml');
const root = '/work/.sdlc/runs/STEAM-001';
const ids = ['sdlc_test', 'sdlc_typecheck', 'mobile_analyze', 'foundation_verify', 'sdlc_validate'];
const declarations = [
  ['dotnet', ['run', '--project', 'Tests/CoreVerification/CoreVerification.csproj', '--configuration', 'Release'], true],
  ['dotnet', ['build', 'Tests/CoreVerification/CoreVerification.csproj', '--configuration', 'Release', '--no-restore'], true],
  ['python3', ['-m', 'unittest', 'discover', '-s', 'Tests/Preflight', '-v'], true],
  ['python3', ['-m', 'unittest', 'discover', '-s', 'Tools/Director', '-v'], true],
  ['node', ['.sdlc/runtime.cjs', 'validate-config'], false]
];
const hash = data => crypto.createHash('sha256').update(data).digest('hex');
const read = path => YAML.parse(fs.readFileSync(path, 'utf8'));
const mob = manifest => manifest.tasks.find(task => task.id === 'MOB-001');
const neutral = manifest => { const copy=structuredClone(manifest); mob(copy).evidence=[]; return copy; };
const states = m => ({run:m.run.status, tasks:m.tasks.map(t=>[t.id,t.status]), gates:Object.entries(m.quality_gates).map(([id,g])=>[id,g.status])});
function inventory(directory, prefix='', result={}) {
  for (const name of fs.readdirSync(directory).sort()) {
    const path=directory+'/'+name, relative=prefix+name, stat=fs.lstatSync(path);
    if (stat.isDirectory()) inventory(path,relative+'/',result);
    else if (stat.isFile()) result[relative]=hash(fs.readFileSync(path));
    else throw new Error('Unsupported run filesystem entry');
  }
  return result;
}
const receipt = {schema:'ashen.sdlc-mob-isolation.v1', evidenceKind:'HARNESS_AND_COLLECTOR_EXECUTION', status:'failed', commands:[], windowsRuntimeVerified:false, publicDownloadsVerified:false};
let exitCode=1;
function run(args, name, allowFailure=false) {
  const result=spawnSync(process.execPath,['.sdlc/runtime.cjs',...args,'--json'],{cwd:'/work',encoding:'utf8',timeout:600000,maxBuffer:16*1024*1024});
  fs.writeFileSync('/evidence/'+name+'.stdout.txt',result.stdout || '');
  fs.writeFileSync('/evidence/'+name+'.stderr.txt',result.stderr || '');
  receipt.commands.push({args,exitCode:result.status,signal:result.signal,error:result.error ? result.error.code : null});
  if (!allowFailure && (result.status!==0 || result.error)) throw new Error('Declared runtime command failed: '+name);
  const value=JSON.parse(result.stdout);
  if (!allowFailure && !value.ok) throw new Error('Runtime rejected '+name);
  return value.result;
}
try {
  receipt.interfaces=fs.readdirSync('/sys/class/net').sort();
  receipt.addresses=os.networkInterfaces();
  if (JSON.stringify(receipt.interfaces)!=='["lo"]') throw new Error('Unexpected non-loopback interface');
  if (process.env.CODEX_SDLC_NETWORK_POLICY!=='disabled') throw new Error('Missing enforcing-harness attestation');
  // .NET 8.0.32+ stores user-scoped mutexes here; the image home stays read-only.
  const runtimeDirectory='/tmp/ashen-runtime';
  if (process.env.XDG_RUNTIME_DIR!==runtimeDirectory) throw new Error('Unexpected .NET mutex directory');
  fs.mkdirSync(runtimeDirectory,{mode:0o700});
  const runtimeDirectoryStat=fs.statSync(runtimeDirectory);
  if (runtimeDirectoryStat.uid!==process.getuid() || (runtimeDirectoryStat.mode & 0o777)!==0o700) throw new Error('Runtime directory must be private and user-owned');
  receipt.runtimeDirectory={path:runtimeDirectory,uid:runtimeDirectoryStat.uid,mode:'0700'};
  receipt.nodeVersion=process.version;
  receipt.dotnetVersion=execFileSync('dotnet',['--version'],{cwd:'/work',encoding:'utf8'}).trim();
  receipt.pythonVersion=execFileSync('python3',['--version'],{encoding:'utf8'}).trim();
  receipt.gitVersion=execFileSync('git',['--version'],{encoding:'utf8'}).trim();
  receipt.containerHome=os.homedir();
  if (receipt.containerHome!=='/home/ashen-collector') throw new Error('Unexpected collector home');
  if (receipt.nodeVersion!=='v24.16.0' || !/^8\.0\.[0-9]+$/.test(receipt.dotnetVersion)) throw new Error('Unexpected Node or .NET SDK version');
  receipt.sourceSha=execFileSync('git',['rev-parse','HEAD'],{cwd:'/work',encoding:'utf8'}).trim();
  if (receipt.sourceSha!==process.env.ASHEN_EXPECTED_SHA) throw new Error('Source revision mismatch');
  execFileSync('git',['diff','--exit-code'],{cwd:'/work'});
  receipt.toolingLockSha256=hash(fs.readFileSync('/work/.sdlc/tooling/package-lock.json'));
  receipt.projectSha256=hash(fs.readFileSync('/work/.sdlc/project.yaml'));
  receipt.coreProjectSha256=hash(fs.readFileSync('/work/Tests/CoreVerification/CoreVerification.csproj'));
  receipt.restoredAssetsSha256=hash(fs.readFileSync('/work/Tests/CoreVerification/obj/project.assets.json'));
  receipt.assignmentSha256=hash(fs.readFileSync(root+'/tasks/MOB-001.assignment.yaml'));
  if (fs.readdirSync('/work/Tests/CoreVerification/bin').length) throw new Error('Core outputs were built before isolated collection');
  const before=read(root+'/manifest.yaml'), assignment=read(root+'/tasks/MOB-001.assignment.yaml');
  const requirements=assignment.evidence_requirements;
  const project=read('/work/.sdlc/project.yaml');
  if (before.workflow_profile?.name==='compact' || before.run.id!=='STEAM-001') throw new Error('Expected existing Full STEAM-001 run');
  if (before.tasks.filter(t=>t.id==='MOB-001').length!==1 || mob(before).status!=='running' || mob(before).role!=='frontend' || mob(before).target!=='mobile' || mob(before).stage!=='mobile_implementation') throw new Error('Expected actually running frontend/mobile MOB task');
  if (!mob(before).agent_dispatches?.length) throw new Error('No recorded real task dispatch');
  if (assignment.run_id!=='STEAM-001' || assignment.task_id!=='MOB-001' || assignment.role!=='frontend' || assignment.target!=='mobile') throw new Error('Assignment identity mismatch');
  if (!Array.isArray(requirements) || JSON.stringify(requirements.map(r=>r.command_key))!==JSON.stringify(ids) || requirements.some(r=>r.required!==true || r.owner!=='runtime_collector')) throw new Error('Expected exactly five required assigned collector commands');
  ids.forEach((id,index)=>{
    const c=project.commands[id], [executable,args,mutates]=declarations[index];
    if (!c || c.executable!==executable || JSON.stringify(c.args)!==JSON.stringify(args) || c.cwd!=='.' || c.network!=='disabled' || c.mutates!==mutates) throw new Error('Declared command changed: '+id);
  });
  const beforeFiles=inventory(root), beforeVersion=read(root+'/.sdlc-authority-version.json').version;
  receipt.beforeStates=states(before);
  receipt.beforeManifestSha256=hash(fs.readFileSync(root+'/manifest.yaml'));
  fs.copyFileSync(root+'/manifest.yaml','/evidence/before-manifest.yaml');
  fs.writeFileSync('/evidence/before-files.json',JSON.stringify(beforeFiles,null,2)+'\n');
  run(['validate-run','STEAM-001'],'validate-before');
  // A real failed check still receives an independent after-state audit.
  let checks=null,collectorError=null,afterValidationError=null;
  try { checks=run(['check-task','STEAM-001','MOB-001'],'collector',true); }
  catch (error) { collectorError=error.message; }
  try { run(['validate-run','STEAM-001'],'validate-after'); }
  catch (error) { afterValidationError=error.message; }
  const after=read(root+'/manifest.yaml'), afterFiles=inventory(root);
  receipt.afterStates=states(after);
  if (JSON.stringify(neutral(before))!==JSON.stringify(neutral(after))) throw new Error('Collector changed lifecycle, gates, decisions, dispatches or non-MOB evidence');
  const prior=mob(before).evidence,fresh=mob(after).evidence.slice(prior.length);
  if (JSON.stringify(mob(after).evidence.slice(0,prior.length))!==JSON.stringify(prior) || fresh.length>ids.length) throw new Error('Unexpected task evidence changes');
  if (read(root+'/.sdlc-authority-version.json').version!==beforeVersion+fresh.length) throw new Error('Unexpected authority version change');
  const allowed=new Set(['manifest.yaml','.sdlc-authority-version.json']);
  const records=[];
  receipt.newEvidence=fresh.map((reference,index)=>{
    if (!/^evidence\/commands\/EVD-[0-9a-f]{16}(?:-[0-9]+)?\/evidence\.json$/.test(reference)) throw new Error('Invalid new evidence reference');
    const bytes=fs.readFileSync(root+'/'+reference),e=JSON.parse(bytes);
    if (e.run_id!=='STEAM-001' || e.task_id!=='MOB-001' || e.command_id!==ids[index] || e.evidence_path!==reference || !['passed','failed'].includes(e.result_status) || !Number.isInteger(e.exit_code) || e.exit_code<0 || (e.result_status==='passed')!==(e.exit_code===0)) throw new Error('Invalid real collector result');
    for (const path of [e.evidence_path,e.stdout_path,e.stderr_path]) {
      if (!/^evidence\/commands\/EVD-[0-9a-f]{16}(?:-[0-9]+)?\/(?:evidence\.json|stdout\.txt|stderr\.txt)$/.test(path) || path in beforeFiles) throw new Error('Invalid new evidence path');
      allowed.add(path);
    }
    records.push(e);
    return {id:e.id,commandId:e.command_id,path:e.evidence_path,status:e.result_status,exitCode:e.exit_code,sha256:hash(bytes),stdoutSha256:afterFiles[e.stdout_path],stderrSha256:afterFiles[e.stderr_path]};
  });
  if (Object.keys(beforeFiles).some(path=>!(path in afterFiles))) throw new Error('Collector removed a pre-existing run file');
  if (Object.keys(afterFiles).some(path=>afterFiles[path]!==beforeFiles[path] && !allowed.has(path))) throw new Error('Collector changed an unexpected run file');
  // Only the active run overlay may change; its exact delta is checked above.
  execFileSync('git',['diff','--exit-code','--','.',':(exclude).sdlc/runs/STEAM-001'],{cwd:'/work'});
  receipt.afterManifestSha256=hash(fs.readFileSync(root+'/manifest.yaml'));
  receipt.authorityUnchangedExceptNewEvidence=true;
  receipt.remainingCommands=checks?.remaining_commands ?? null;
  if (collectorError) throw new Error(collectorError);
  if (afterValidationError) throw new Error(afterValidationError);
  if (!checks || checks.task_id!=='MOB-001' || JSON.stringify(checks.evidence)!==JSON.stringify(records) || JSON.stringify(checks.remaining_commands)!==JSON.stringify(ids.slice(fresh.length))) throw new Error('Collector result/readback mismatch');
  const collectorExecution=receipt.commands.find(c=>c.args[0]==='check-task');
  if (collectorExecution.exitCode!==0 || collectorExecution.error || checks.passed!==true || records.length!==ids.length || records.some(e=>e.result_status!=='passed')) throw new Error('Not all five declared checks passed; original failed and not-run outcomes are retained');
  receipt.status='five-commands-executed-gates-unchanged';
  exitCode=0;
} catch (error) { receipt.error=error.message; }
finally {
  fs.writeFileSync('/evidence/isolation-receipt.json',JSON.stringify(receipt,null,2)+'\n');
  process.exitCode=exitCode;
}
