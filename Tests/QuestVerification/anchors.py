# Verify authored render anchors independently of the interaction table and UI projection.
from pathlib import Path
import re,sys,os
J=Path(os.environ['SOURCE_DIR'])
P=Path.cwd()
def read(name):
 path=J/(name+'.cs')
 if not path.is_file(): path=P/'Assets/Scripts/Runtime'/(name+'.cs')
 return path.read_text()
count=failed=0
def check(ok,label):
 global count,failed
 count+=1
 if not ok: failed+=1
 print('PASS' if ok else 'FAIL',label)
def at(file,name,x,z):
 s=read(file)
 match=re.search('"'+name+r'"\s*,\s*new Vector3\(([-.\d]+)f?\s*,[^,]+,\s*([-.\d]+)f?\)',s)
 check(match is not None and (float(match[1])*1000,float(match[2])*1000)==(x,z),name)
at('WoodlandPresentation','Aschenzoll_NoticeBoard',-5000,-12000)
at('AschenzollPresentation','Aschenzoll_FreightDesk',-3000,-1000)
at('AschenzollPresentation','Freight_OriginalManifest',-3000,-1000)
at('HungerJourneyPresentation','OldMill_Medical_Supplies',-4000,-2000)
at('HungerJourneyPresentation','OldMill_Torn_Bandage',-4000,5000)
at('CryptInvestigationPresentation','OldStore_Bandage',-6500,0)
at('CryptInvestigationPresentation','HiddenCrypt_FreshBandage',0,15000)
def has(file,*strings):
 src=re.sub(r'\s+','',read(file))
 for t in strings:check(t in src,file+' '+t)
has('HungerJourneyPresentation','bandageX=ArenaSimulation.AshRoadBandageXmm*.001f','bandageZ=ArenaSimulation.AshRoadBandageZmm*.001f','"AshRoad_Bandage",centre+newVector3(bandageX,AshRoadBandageHeight,bandageZ)')
has('HungerJourneyPresentation','privatevoidPlaceStreetMarker(Vector3centre)',
    'PlaceStreetMarker(Vector3.zero);',
    '"AshRoad_Bandage_Knot",centre+newVector3(markerX,AshRoadBandageHeight,bandageZ)',
    '"AshRoad_Trail_Marker",centre+newVector3(markerX,.8f,bandageZ)')
has('OpenWorldExteriorPaths','varcentre=newVector3(0,RoadRise,RoadOffset);',
    'PlaceStreetMarker(centre);','RoadRise=Exterior.RoadGroundMm*.001f;',
    'RoadOffset=Exterior.StreetSpacingMm*.001f;')
has('WorldInteractionPresentation','AshRoadBandageHeight=1.1f;')
has('AschenzollPresentation','_freightCart.position=newVector3(FreightState.CargoX/1000f,0,f.CargoZ/1000f)')
has('CryptInvestigationPresentation','ClueMark("OldStore_BandageMark",-6.5f,0)','ClueMark("OldStore_TraceMark",6.5f,-3)','ClueMark("OldStore_SealMark",0,18)')
has('CryptDungeonPresentation','keyAt=newVector3(map.KeyXmm/1000f,0,map.KeyZmm/1000f)','"Dungeon_Room_Key",keyAt+Vector3.up*.9f')
has('SerachEmberPresentation','x=SerachQuestSites.Xmm(site)*.001f','z=SerachQuestSites.Zmm(site)*.001f')
has('HudPresentation','stringobjective=PresentedTrackerObjective();','_hudObjective.text=objective;')
has('MenuPresentation','+PresentedTrackerObjective();')
has('HungerJourneyPresentation','530,70),PresentedTrackerObjective(),_smallStyle)')
journal=read('HungerJourneyPresentation')
check('AuthoredHungerBinding.Status(_game.Progression) == "active"' in journal, 'Hunger journal title only during an active Hunger quest')
run=read('ArenaRuntime')
check('AKT II: Folge dem Dorfweg' not in run,'Arrival and load do not announce the next quest')
check('next.HungerObjective' not in run and '_game.HungerObjective' not in run,'No outdated objective in last message')
print('Source checks',count,'failures',failed)
sys.exit(1 if failed else 0)
