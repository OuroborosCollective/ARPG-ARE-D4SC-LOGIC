from pathlib import Path
import argparse, hashlib, shutil
parser = argparse.ArgumentParser(description="Prepare private #874 test inputs. Files go to an empty staging directory outside Assets.")
parser.add_argument("out", type=Path)
parser.add_argument("mesh", type=Path)
args = parser.parse_args()
out = args.out.resolve()
assets = Path("Assets").resolve()
tools = Path(__file__).resolve().parent
runtime = Path("Assets/Scripts/Runtime")
base = runtime / "ResourceLandPresentation.cs"
if out == assets or assets in out.parents or out.exists():
    raise SystemExit("Use a new private staging directory outside Assets.")
if hashlib.sha256(base.read_bytes()).hexdigest() != 'dba9bc9956a173154f8fd703fc82de086d8e328bf3d7bafbc46281dd21f3dd86':
    raise SystemExit("Review the changed resource presentation before preparing the door probe.")
s=base.read_text()
def after(needle,body):
    global s
    if s.count(needle) != 1:
        raise ValueError(needle)
    s=s.replace(needle,needle+'\n#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE\n'+body+'\n#endif')
after('        private Scene _resourceScene, _resourceDepartureScene;', '        private MansionPortal874 _portal874;')
after('            ApplyMansionDetail();','''            if (OpenWorldPilotRuntimeEnabled && _mansionEntrance && _resourceScene.isLoaded)
            {
                if (!_portal874) _portal874 = MansionPortal874.Load(_resourceScene);
                _portal874.Present(_resourceLand, _hero.position);
            }''')
after('            _mansionEntrance = null;','''            if (_portal874) Destroy(_portal874.gameObject);
            _portal874 = null;''')
def copy(source,target):
    target.parent.mkdir(exist_ok=True,parents=True)
    shutil.copyfile(source,target)
out.mkdir(parents=True)
copy(args.mesh,out/'Assets/Resources/QA874/Portal.bytes')
copy(tools/'MansionPortal874.cs',out/runtime/'MansionPortal874.cs')
copy('Tests/CoreVerification/MansionDoorProjection874.cs',out/runtime/'MansionDoorProjection874.cs')
(out/base).write_text(s)
for name in ['MansionCircuit874Tests.cs','MansionPhysics874Tests.cs','PortalObservation874.cs']:
    copy(tools/name,out/'Assets/Tests/PlayMode'/name)
