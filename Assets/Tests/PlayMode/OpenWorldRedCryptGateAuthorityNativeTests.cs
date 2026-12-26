#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using AshenCrypt.WorldForge.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEditor;
using Unity.Profiling;
using Object=UnityEngine.Object;
namespace AreArpg.PlayMode.Tests
{
public sealed class OpenWorldRedCryptGateAuthorityNativeTests
{
    static int checks,steps,attacks,coldRestarts;
    static GameObject host,hero;
    static OpenWorldPilotRedCryptInteriorSurface surface;
    Scene previous,scene;Camera camera;RenderTexture target;ProfilerRecorder triangles,draws;
    int originalQuality;
    static void Need(bool b,string msg){checks++;Assert.IsTrue(b,msg);}
    static JourneyMapCatalog Maps()
    {
        ForgedWorldMap Read(string p){var t=Resources.Load<TextAsset>("ARE/"+p);Need(t!=null,"actual authored map "+p);return ForgedWorldMap.FromBytes(t.bytes);}
        return new JourneyMapCatalog(new BorderlandMaps(Read("RegionalMaps/"+RegionNetwork.Aschenstrasse),Read("RegionalMaps/"+RegionNetwork.AlteMuehle),Read("RegionalMaps/"+BorderlandMaps.FjordAsset)),new[]{Read("JourneyMaps/Wald_256_731906"),Read("JourneyMaps/Wald_v1_731904"),Read("JourneyMaps/Wald_v1_731905")}).WithCity(Read("JourneyMaps/Immergruen"));
    }
    static void SyncActor(ArenaSimulation g)
    {
        surface.SyncFromCore(g);float x=g.PlayerXmm*.001f,z=g.PlayerZmm*.001f;
        Need(surface.GroundCollider.Raycast(new Ray(new Vector3(x,1,z),Vector3.down),out var hit,1.1f),"actual interior floor supports Core hero");
        hero.transform.position=new Vector3(x,hit.point.y+1.05f,z);
    }
    static void GateCheck(ArenaSimulation g,bool expected)
    {
        surface.SyncFromCore(g);Need(surface.PresentedGateOpen==expected&&g.PilotRedCryptGateEligible==expected,"native collider projects actual Core eligibility");
        Physics.SyncTransforms();var ray=new Ray(new Vector3(28.5f,1.3f,0),Vector3.right);
        bool visible=surface.GateLeaves.Any(t=>t.GetComponent<BoxCollider>().Raycast(ray,out _,2.3f));Need(visible!=expected,"actual native gate blocks exactly until both wins");
    }
    static void Step(ArenaSimulation g,long x=0,long z=0)
    {
        g.SetMoveInput(x,z);g.Step();steps++;SyncActor(g);Need(!g.GameOver,"actual technical hero defeated at "+g.PlayerXmm+","+g.PlayerZmm+" HP="+g.PlayerHealth);
    }
    static void Walk(ArenaSimulation g,long x,long z)
    {
        int n=0;
        while(Math.Abs(g.PlayerXmm-x)>380||Math.Abs(g.PlayerZmm-z)>380)
        {
            long dx=x-g.PlayerXmm,dz=z-g.PlayerZmm;long d=Math.Max(Math.Abs(dx),Math.Abs(dz));
            Need(++n<800,"actual walk blocked "+x+","+z+" from "+g.PlayerXmm+","+g.PlayerZmm);
            Step(g,Math.Abs(dx)<220?0:dx*10000/d,Math.Abs(dz)<220?0:dz*10000/d);
        }
        Step(g);
    }
    static ArenaSimulation Reload(ArenaSimulation g,JourneyMapCatalog maps)
    {
        string saved=g.SaveHealthCheckpoint();Need(CharacterProgression.TryLoad(saved,maps,out var p),"canonical actual technical combat save readback");
        Need(p.PilotRedCryptTechnicalRun!=null,"run owner restored");
        var next=new ArenaSimulation(p.PilotRedCryptTechnicalRun.Seed,p,1,LootCatalog.Version1,maps);
        Need(next.ResumeHealthCheckpoint(),"existing combat checkpoint resume");
        Need(next.SaveHealthCheckpoint()==saved,"byte-identical save after cold rebuild");
        Need(next.PilotRedCryptGateEligible==g.PilotRedCryptGateEligible,"derived gate state cold resume");surface.Dispose();surface=OpenWorldPilotRedCryptInteriorSurface.Create(host.transform);SyncActor(next);GateCheck(next,next.PilotRedCryptGateEligible);coldRestarts++;
        return next;
    }
    static void Fight(ArenaSimulation g,int id)
    {
        var boss=g.Monsters.Single(m=>m.Id==id);int t=0;int accepted=0,hits=0,startingKills=g.Kills;
        Need(!boss.IsDead,"actual boss alive before fight");
        long sx=id==OpenWorldPilotRedCryptGeometry.NorthSideId?1:-1;
        Walk(g,19800,0);Walk(g,19800,sx*6200);
        TestContext.WriteLine($"SOURCE_COMBAT_ARC primaryRange={g.AttackRange(0)} heavyRange={g.AttackRange(1)} primaryTicks={g.PrimaryAttackIntervalTicks}");
        while(!boss.IsDead)
        {
            Need(++t<7000,"actual boss combat timeout hp="+boss.Health+" hero="+g.PlayerHealth);
            long dx=boss.Xmm-g.PlayerXmm,dz=boss.Zmm-g.PlayerZmm;
            long scale=Math.Max(1L,Math.Max(Math.Abs(dx),Math.Abs(dz)));long x=dx*10000/scale,z=dz*10000/scale;
            long d2=dx*dx+dz*dz;
            long towardX=x,towardZ=z,awayX=-x,awayZ=-z;
            // Keep the fight inside its side room: a retreat through the chord doorway is legal,
            // but don't steer into the other boss chamber.
            if(sx*g.PlayerZmm<4000&&sx*awayZ<0){awayZ=0;awayX=(g.PlayerXmm<19800?-10000:10000);}
            if(t%100==0)TestContext.WriteLine($"COMBAT_TICK t={t} targetHP={boss.Health} hero={g.PlayerHealth} d={(int)Math.Sqrt(d2)} windup={boss.BossWindupTicks} cooldown={boss.AttackCooldownTicks} action={g.ActionKind} focus={g.Resource}");
            if(g.ActionKind==CombatActionKind.None)
            {
                if(g.PlayerHealth<g.MaxPlayerHealth/2&&d2>3000L*3000&&g.DrinkPotion(PotionType.Heal)){Step(g,awayX,awayZ);continue;}
                if(boss.BossWindupTicks>0&&d2<=3000L*3000)
                {
                    if(boss.BossWindupTicks<=4&&g.StartDodge(awayX,awayZ)){Step(g);continue;}
                    Step(g,awayX,awayZ);continue;
                }
                int slot=-1;
                // Punish actual recovery or stay at the shipped heavy/Ruin reach outside the boss's hit radius.
                bool recovery=boss.BossWindupTicks==0&&boss.AttackCooldownTicks>=7;
                if(d2<=g.AttackRange(3)*g.AttackRange(3)&&g.Resource>=30&&g.Cooldowns[3]==0&&d2>=3000L*3000)slot=3;
                else if(d2<=g.AttackRange(1)*g.AttackRange(1)&&g.Resource>=25&&g.Cooldowns[1]==0&&(recovery||d2>=3200L*3200))slot=1;
                else if(d2<=g.AttackRange(0)*g.AttackRange(0)&&g.Cooldowns[0]==0&&recovery)slot=0;
                if(slot>=0)
                {
                    var r=g.ActivateSkill(slot);
                    if(r.Activated){accepted++;attacks++;if(r.Hits>0)hits+=r.Hits;Step(g,d2>g.AttackRange(slot)*g.AttackRange(slot)?towardX:awayX,d2>g.AttackRange(slot)*g.AttackRange(slot)?towardZ:awayZ);}
                    else Step(g,d2<2200L*2200?awayX:towardX,d2<2200L*2200?awayZ:towardZ);
                }
                else if(recovery&&d2>g.AttackRange(0)*g.AttackRange(0))Step(g,towardX,towardZ);
                else if(d2<2350L*2350)Step(g,awayX,awayZ);
                else if(d2>3900L*3900)Step(g,towardX,towardZ);
                else Step(g);
            }
            else
            {
                if(g.ActionPhase==CombatPhase.Windup&&d2>g.AttackRange(Math.Max(0,g.ActionSlot))*g.AttackRange(Math.Max(0,g.ActionSlot)))Step(g,towardX,towardZ);
                else Step(g,boss.BossWindupTicks>0||d2<2200L*2200?awayX:0,boss.BossWindupTicks>0||d2<2200L*2200?awayZ:0);
            }
            hits+=g.Impacts.Sum(i=>i.Hits);
        }
        Need(boss.IsDead&&boss.LootGranted&&g.Kills==startingKills+1&&accepted>0&&hits>0,"actual accepted weapon hits and one real reward");
        TestContext.WriteLine($"ACTUAL_SIDE_BOSS id={id} ticks={t} accepted={accepted} hitCount={hits} hp={g.PlayerHealth}/{g.MaxPlayerHealth} kills={g.Kills}");
        // Actual committed loot collection through existing source item/fragment path.
        foreach(var l in g.GroundLoot.ToArray())
        {
            Walk(g,19800,sx*7500);Walk(g,l.Xmm,l.Zmm);
            Need(g.TryCollectLoot(),"real committed loot reward");
        }
        Walk(g,19800,sx*5500);Walk(g,19800,0);
    }
    static void AssertClosed(ArenaSimulation g)
    {
        Need(!g.PilotRedCryptGateEligible,"only actual two side boss wins");GateCheck(g,false);
        Need(g.Monsters.Single(m=>m.Id==OpenWorldPilotRedCryptGeometry.ThirdId).Health==2400,"third stays alive behind closed gate");
        Need(!g.CanStand(29600,0)&&!g.CanStand(29600,4400),"actual gate and flank blocked");
        for(int i=0;i<60;i++)Step(g,10000,0);
        Need(g.PlayerXmm<29600&&g.PlayerXmm>=28000,"actual fixed-step movement stopped by closed gate");
        var r=g.ActivateSkill(0);Need(!r.HasTarget,"no target through closed source gate");
        // Walk back to encounter doors before selecting the next room.
        Walk(g,19800,0);
    }
    static ArenaSimulation Scenario(string save,JourneyMapCatalog maps,int first,int second,ulong seed)
    {
        Need(CharacterProgression.TryLoad(save,maps,out var p),"genuine original unlocked village save");
        Need(p.EntryAct==2&&!p.ResourceLandRoute.HasValue,"genuine village technical snapshot");
        p.UseCombatV2();var xp=p.TotalExperience;var baselineKills=p.LifetimeKills;
        if(surface!=null)surface.Dispose();surface=OpenWorldPilotRedCryptInteriorSurface.Create(host.transform);
        var g=(ArenaSimulation)typeof(ArenaSimulation).GetMethod("StartPilotRedCryptTechnical",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{seed,p});Need(g!=null&&g.InPilotRedCryptTechnical,"actual technical mode starts without lore progression");
        SyncActor(g);GateCheck(g,false);Need(g.Monsters.Count==3&&g.Monsters.All(m=>m.Health==2400)&&!g.PilotRedCryptGateEligible,"three actual source archetype combatants");
        TestContext.WriteLine($"TECHNICAL_PROFILE level={g.Progression.Level} hp={g.PlayerHealth} weapon={g.WeaponBonus} combatV2={g.CombatV2} sourceStart={g.PlayerXmm},{g.PlayerZmm}");
        Walk(g,19800,0);AssertClosed(g);
        Fight(g,first);Need(!g.PilotRedCryptGateEligible,"one side win insufficient");
        Need(g.Monsters.Single(m=>m.Id==second).Health==2400,"other side untouched");
        g=Reload(g,maps);Need(g.Monsters.Single(m=>m.Id==first).IsDead&&!g.PilotRedCryptGateEligible,"first side persists, door closed");
        var xpOne=g.Progression.TotalExperience;var killOne=g.Progression.LifetimeKills;
        for(int i=0;i<30;i++)Step(g);
        Need(g.Progression.LifetimeKills==killOne&&g.Progression.TotalExperience==xpOne,"no duplicate reward on cold idle");
        AssertClosed(g);
        Fight(g,second);Need(g.PilotRedCryptGateEligible&&g.Progression.PilotRedCryptTechnicalRun.ThirdBossAlive,"both side wins open with third alive, no key");GateCheck(g,true);
        Need(g.Progression.LifetimeKills==baselineKills+2&&g.Progression.TotalExperience>xp,"actual two player-credit rewards");
        g=Reload(g,maps);Need(g.PilotRedCryptGateEligible,"gate derived after two-win cold reload");
        Need(g.CanStand(29600,0),"actual open threshold movement");
        Walk(g,31000,0);Need(g.PlayerXmm>29600&&g.Progression.PilotRedCryptTechnicalRun.ThirdBossAlive,"real closed-to-open traversal, third alive");
        var final=g.Progression.LifetimeKills;g=Reload(g,maps);Need(g.PilotRedCryptGateEligible&&g.Progression.LifetimeKills==final&&g.PlayerXmm>29600,"crossed door persists without duplicate reward");
        TestContext.WriteLine($"ACTUAL_GATE_ORDER_PASS first={first} second={second} lifetimeDelta={g.Progression.LifetimeKills-baselineKills} xpDelta={g.Progression.TotalExperience-xp} thirdAlive={g.Progression.PilotRedCryptTechnicalRun.ThirdBossAlive}");return g;
    }

    void LightAt(string name,Vector3 pos,Color color,float intensity,float range)
    {
        var l=new GameObject(name).AddComponent<Light>();l.transform.position=pos;l.type=LightType.Point;l.intensity=intensity;l.color=color;l.range=range;l.shadows=LightShadows.None;
    }
    IEnumerator Measure(string place,Vector3 eye,Vector3 focus)
    {
        camera.transform.position=eye;camera.transform.LookAt(focus);
        yield return new WaitForSecondsRealtime(.25f);long t=0,d=0;int valid=0;
        for(int i=0;i<24;i++){yield return null;if(triangles.Valid&&triangles.LastValue>0){t=Math.Max(t,triangles.LastValue);valid++;}if(draws.Valid)d=Math.Max(d,draws.LastValue);}
        Assert.Greater(valid,0);Assert.LessOrEqual(t,2530000L);
        var prior=RenderTexture.active;var shot=new Texture2D(960,540,TextureFormat.RGB24,false);
        try{RenderTexture.active=target;shot.ReadPixels(new Rect(0,0,960,540),0,0);shot.Apply(false);File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.temporaryCachePath,"native_red_crypt_core_"+place+".png")),shot.EncodeToPNG());}
        finally{RenderTexture.active=prior;Object.DestroyImmediate(shot);}
        TestContext.WriteLine($"ACTUAL_CORE_GATE_FRAME {place} triangles={t} draws={d} valid={valid}");
    }
    [UnityTest,Timeout(180000)]
    public IEnumerator ActualCoreSideBossWinsDriveNativeGateInBothOrders()
    {
        checks=steps=attacks=coldRestarts=0;previous=SceneManager.GetActiveScene();originalQuality=QualitySettings.GetQualityLevel();QualitySettings.SetQualityLevel(2,true);
        scene=SceneManager.CreateScene("Red crypt actual technical combat gate proof");SceneManager.SetActiveScene(scene);
        host=new GameObject("ARE actual technical crypt host");
        var prefab=Resources.Load<GameObject>("ARE/Visuals/EntryCombatHero");Assert.IsNotNull(prefab,"actual source player prefab");
        hero=Object.Instantiate(prefab);hero.name="Actual source hero projected from Core";foreach(var c in hero.GetComponentsInChildren<Collider>(true))c.enabled=false;
        Assert.Greater(hero.GetComponentsInChildren<Renderer>(true).Length,0);
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.085f,.06f,.065f);RenderSettings.fog=false;
        LightAt("Corridor preview",new Vector3(13,3.3f,-3.3f),new Color(1,.55f,.3f),1.6f,11);
        LightAt("Gate preview",new Vector3(27.8f,5.5f,0),new Color(1,.41f,.19f),2,14);
        LightAt("Third chamber preview",new Vector3(33,4,0),new Color(.75f,.6f,.45f),2,8);
        target=new RenderTexture(960,540,24);camera=new GameObject("Actual Core gate camera").AddComponent<Camera>();camera.targetTexture=target;camera.aspect=960f/540f;camera.fieldOfView=65;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.02f,.02f,.04f);camera.farClipPlane=85;
        triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
        var source=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Tests/PlayMode/OpenWorldCliffMovementFixture/actual-unlocked-village.txt");Assert.IsNotNull(source);
        var maps=Maps();var save=source.text.Trim();
        var g=Scenario(save,maps,OpenWorldPilotRedCryptGeometry.NorthSideId,OpenWorldPilotRedCryptGeometry.SouthSideId,730019UL);
        yield return Measure("north_then_south",new Vector3(25,2.1f,-1),new Vector3(31,2,0));
        Assert.IsTrue(g.PilotRedCryptGateEligible);
        g=Scenario(save,maps,OpenWorldPilotRedCryptGeometry.SouthSideId,OpenWorldPilotRedCryptGeometry.NorthSideId,730019UL);
        yield return Measure("south_then_north",new Vector3(25,2.1f,1),new Vector3(31,2,0));
        Assert.IsTrue(g.PilotRedCryptGateEligible);Assert.GreaterOrEqual(coldRestarts,6);
        TestContext.WriteLine($"RED_CRYPT_NATIVE_CORE_GATE_PASS checks={checks} actualFixedSteps={steps} attacks={attacks} coldRestarts={coldRestarts}");
    }
    [UnityTearDown] public IEnumerator Cleanup()
    {
        if(camera!=null)camera.targetTexture=null;if(target!=null){target.Release();Object.DestroyImmediate(target);}
        if(triangles.Valid)triangles.Dispose();if(draws.Valid)draws.Dispose();
        surface?.Dispose();surface=null;hero=null;host=null;
        if(scene.IsValid()&&scene.isLoaded){if(previous.IsValid())SceneManager.SetActiveScene(previous);yield return SceneManager.UnloadSceneAsync(scene);}
        QualitySettings.SetQualityLevel(originalQuality,true);
    }
}
}
#endif
