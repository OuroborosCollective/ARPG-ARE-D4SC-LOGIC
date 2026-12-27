from pathlib import Path
import os
# Exercise the C# text and map placement code without an Editor. Unity handles
# the actual RectTransform, camera rotation, translations and drawing in PlayMode.
tests=Path(__file__).resolve().parent
J=Path(os.environ['SOURCE_DIR'])
out=Path(os.environ['out'])
def src(name):
 path=J/(name+'.cs')
 if not path.exists():path=Path('Assets/Scripts/Runtime')/(name+'.cs')
 return path.read_text()
def method(text,start):
 i=text.index(start)
 return text[i:text.index('\n        }',i)+10]
hud=src('HudPresentation')
f=src('AshenFadenwerkText')
s=f.index('private string PresentedTrackerObjective()')
tracker=f[s:f.index(';',s)+1]
if '{' in tracker:tracker=method(f,'private string PresentedTrackerObjective()')
import json
lines=Path('Assets/Resources/AshenFadenwerkText.asset').read_text().split('  serachObjectives:\n')[1].splitlines()[:5]
authored=', '.join(json.dumps(json.loads(line.split('- ',1)[1])) for line in lines)
offset=hud[hud.index('Vector2 offset =',hud.index('void PlaceDot(')):hud.index('if (used >= _hudDots.Count)',hud.index('void PlaceDot('))]
assert 'float yaw = _cameraRig != null ? _cameraRig.ViewYaw : 0f;' in hud and '_hudMinimapDots.localEulerAngles = new Vector3(0f, 0f, yaw);' in hud
probe="""using System;
using System.Collections.Generic;
using AreArpg.Core;
namespace AreArpg.UnityClient {
internal static class UiText { public static bool English {get;set;} public static string T(string s)=>s; }
internal sealed class HudProbe {
 readonly ArenaSimulation _game;
 internal HudProbe(ArenaSimulation game){_game=game;}
 internal string Text => PresentedTrackerObjective();
 string PresentedHungerObjective()=>_game.HungerObjective;
 internal static bool Published {get;set;}
 static string[] copy={"""+authored+"""};
 string PresentedSerachObjective()=>Published&&_game.InCourt&&_game.Progression.SerachQuestObjective>=0?copy[_game.Progression.SerachQuestObjective]:null;
 internal struct Vector2{
   public float x,y;
   public Vector2(float xx,float yy){x=xx;y=yy;}
   public float magnitude=>(float)Math.Sqrt(x*x+y*y);
   public Vector2 normalized=>this*(1/magnitude);
   public static Vector2 operator *(Vector2 v,float scale)=>new Vector2(v.x*scale,v.y*scale);
 }
 internal List<Vector2> Pixels=new List<Vector2>();
 struct Color { public Color(float r, float g, float b){} }
 sealed class Portal { public P position =>default; }
 struct P { public float x=>0; public float z=>0; }
 readonly Portal _returnPassage=null,_worldPassage=null;
 readonly List<Portal> _woodlandPortals=new List<Portal>();
 internal List<(long x,long z)> Dots=new List<(long,long)>();
 void PlaceDot(ref int used,long xmm,long zmm,Color color,float size,float perMetre,float radius){
   """+offset+"""
   used++; if(size==16f){Dots.Add((xmm,zmm));Pixels.Add(offset);}
 }
 internal void Update(){
 """+hud[hud.index('const float PerMetre',hud.index('void UpdateMinimap(')):hud.index('float yaw',hud.index('void UpdateMinimap('))]+"""
"""+hud[hud.index('int used = 0;',hud.index('void UpdateMinimap(')):hud.index('for (int i = used;',hud.index('void UpdateMinimap('))]+"""
 }
"""+tracker+'\n'+method(hud,'public static string ObjectiveText(')+'\n'+method(src('MenuPresentation'),'public static List<KeyValuePair<string, bool>> QuestMilestones(')+'\n}}\n'
(out/'Probe.cs').write_text(probe)
from xml.etree import ElementTree as ET
project=ET.Element("Project")
group=ET.SubElement(project,"ItemGroup")
for name in ['WorldInteraction.cs','AschenzollFreight.cs','CryptDungeon.cs']:
 if (J/name).is_file():
  ET.SubElement(group,"Compile",Remove="../../Assets/Scripts/Core/"+name)
  ET.SubElement(group,"Compile",Include=str(J/name))
guide=J/'QuestGuide.cs'
if not guide.is_file():guide=Path.cwd()/'Assets/Scripts/Runtime/QuestGuide.cs'
ET.SubElement(group,"Compile",Include=str(guide))
for test in (out/'Probe.cs',tests/'QuestRegression.cs'):
 ET.SubElement(group,"Compile",Include=str(test))
ET.SubElement(ET.SubElement(project,"PropertyGroup"),"StartupObject").text="QuestRegression"
ET.ElementTree(project).write(out/'Quest.targets',encoding="utf-8")
