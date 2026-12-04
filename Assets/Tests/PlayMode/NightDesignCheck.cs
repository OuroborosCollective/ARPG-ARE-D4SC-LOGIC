using System;
using System.Collections;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest,Category("PrivateArt"),Timeout(900000)]
        public IEnumerator NightDesignCameraSurvey()
        {
            _runtime.enabled=false;
            var world=CharacterProgression.CreateEntryProfile();
            DungeonFixtureSet(world,"EntryAct",2);
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,
                new object[]{new ArenaSimulation(71,world,1,LootCatalog.Version1),"Lichtprobe"});
            yield return null;
            yield return null;
            var clock=WorldSkyClock.CurrentPhaseTicks(Game);
            typeof(ArenaRuntime).GetMethod("RefreshWorldSky",Flags).Invoke(_runtime,null);
            var shot=Environment.GetEnvironmentVariable("NIGHT_PHASE")??"Pruefung";
            var before=Game.ComputeWorldHash();
            WorldDesignPhoto(shot+"-Aschengrenze",new Vector3(3.2f,3.8f,-20.3f),new Vector3(-5,5.3f,3),68);
            var sky=RenderSettings.skybox;
            var direction=sky && sky.HasProperty("_MoonDirection")?(Vector3)sky.GetVector("_MoonDirection"):new Vector3(.35f,.48f,.80f);
            var pos=new Vector3(0,3,-17);
            WorldDesignPhoto(shot+"-Mond",pos,pos+direction.normalized*24,69);
            Debug.Log("NIGHT_CAMERA "+shot+" phase="+clock+" material="+(sky?sky.name:"room"));
            Assert.AreEqual(before,Game.ComputeWorldHash());
        }

        [UnityTest,Category("PrivateArt"),Timeout(900000)]
        public IEnumerator OutsideIsMoonlitFromFreshSave()
        {
            _runtime.enabled=false;
            var p=CharacterProgression.CreateEntryProfile();DungeonFixtureSet(p,"EntryAct",2);
            typeof(ArenaRuntime).GetMethod("InstallNewRun",Flags).Invoke(_runtime,new object[]{new ArenaSimulation(71,p,1,LootCatalog.Version1),"Erster Abend"});
            yield return null;
            typeof(ArenaRuntime).GetMethod("RefreshWorldSky",Flags).Invoke(_runtime,null);
            var sky=RenderSettings.skybox;
            Assert.IsNotNull(sky);
            Assert.That(sky.GetFloat("_Daylight"),Is.LessThanOrEqualTo(.01f),"A new arrival sees moonlight immediately.");
        }
    }
}
