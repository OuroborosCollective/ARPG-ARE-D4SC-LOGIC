using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        private void BellLead(SerachLead lead, string answer)
        {
            TapWorldLabel("History",(int)lead);
            SelectSerachAnswer(answer); TickOnce();
            SelectSerachAnswer("Verlassen");
        }

        private void ReachBellTower()
        {
            var trace=CourtLore.Traces[7];
            var candidates=from dx in Enumerable.Range(-4,9) from dz in Enumerable.Range(-4,9)
                let x=trace.Xmm+dx*CourtLayout.CellMm
                let z=trace.Zmm+dz*CourtLayout.CellMm
                where Game.CanStand(x,z) && !((x-CourtLayout.ExitXmm)*(x-CourtLayout.ExitXmm)+(z-CourtLayout.ExitZmm)*(z-CourtLayout.ExitZmm)<4000000)
                orderby dx*dx+dz*dz
                select new long[]{x,z};
            var p=candidates.First(); Assert.IsTrue(WalkCourt(p[0],p[1],450,1500),"Tower must be physically reachable");
        }

        private IEnumerator PrepareActualBellQuest()
        {
                yield return SceneManager.LoadSceneAsync("AshenEntry",LoadSceneMode.Additive);
                var scene=SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(scene.IsValid() && scene.isLoaded);
                Assert.IsTrue(SceneManager.SetActiveScene(scene));
                yield return SceneManager.UnloadSceneAsync(_scene); _scene=scene;
                _runtime=new GameObject("Serach_Bell_Quest_Runtime").AddComponent<ArenaRuntime>(); _runtime.enabled=false;
                Assert.AreEqual(3,ArrangeCryptKill().Kills); CollectCryptLoot();
                MoveStory(0,24000); CallWorldInteraction("AdvanceCrypt"); Assert.IsTrue(Game.InCourt);
                Assert.IsTrue(WalkCourt(0,40000,500,1500));
                BellLead(SerachLead.Nights,"Ordensbuch lesen"); Assert.IsTrue(Game.Progression.HasSerachLead(SerachLead.Nights));
                ReachBellTower();
                TapWorldLabel("CourtTrace",7); TickOnce();
                Assert.IsTrue((Game.Progression.CourtTraces & (1<<7))!=0);
                Assert.IsTrue(WalkCourt(0,49000,500,1500));
                BellLead(SerachLead.Clapper,"Klöppel bergen");
                Assert.IsTrue(Game.Progression.HasSerachLead(SerachLead.Clapper));
                Assert.IsTrue(WalkCourt(CourtLayout.ExitXmm,CourtLayout.ExitZmm,1500,1500));
                CallWorldInteraction("AdvanceCrypt"); Assert.IsTrue(Game.IsVillage);
                if(Game.ArrivalScenePending) Assert.IsTrue(Game.CompleteArrivalScene());
                RaiseHouses(VillagePlace.Smithy); // Fixture only: the rest of the route and quest events are actual gameplay.
                EnterHouse(VillagePlace.Smithy);
                BellLead(SerachLead.Cast,"Klöppel neu gießen lassen");
                Assert.IsTrue(Game.Progression.HasSerachLead(SerachLead.Cast));
                LeaveHouse();
                WalkPlayerTo(0,ArenaSimulation.ReturnPassageZmm);
                CallWorldInteraction("AdvanceCrypt"); Assert.IsTrue(Game.InCourt);
                ReachBellTower();
                TickOnce();
        }

        private AshenAtmosphere BellAtmosphere => (AshenAtmosphere)WorldRuntimeField("_atmosphere");
        private ParticleSystem BellAsh => BellAtmosphere.GetComponentsInChildren<ParticleSystem>(true).Single(p=>p.name=="Falling ash");
        private CourtBellVisual ActualBellVisual()
        {
            var art=Resources.Load<CourtBellArt>(CourtBellArt.ResourceKey);
            if(art==null) return null; // Public CI has no purchased art. The state and effect assertions still execute.
            // Travel schedules outgoing objects for destruction at the frame boundary. Select the current
            // chapter's published scenery, not a global search that can return a deferred old tower.
            var roots=(System.Collections.Generic.List<Transform>)WorldRuntimeField("_chapterScenery");
            var tower=roots.Where(r=>r!=null).Select(r=>r.Find("Art_EntryCourtWorld/Glockenhof/Glockenturm")).Single(t=>t!=null);
            var visual=tower.GetComponent<CourtBellVisual>();
            Assert.IsNotNull(visual,"The private bake must bind to the current placed tower");
            Assert.AreSame(visual,typeof(AshenAtmosphere).GetField("_courtBellVisual",Flags).GetValue(BellAtmosphere),
                "The current tower is the same projection receiving the observed bell state");
            Assert.AreEqual(CourtBellArt.BellTriangles*3,art.Bell.GetIndexCount(0));
            Assert.AreEqual(CourtBellArt.OtherBronzeTriangles*3,art.TowerWithoutBell.GetIndexCount(CourtBellArt.BronzeSlot));
            Assert.AreEqual((long)CourtBellArt.BellTriangles*3,art.Fragments.Sum(m=>(long)m.GetIndexCount(0)));
            return visual;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator SerachBellRestorationRingsAndSheltersActualCourt()
        {
            Time.timeScale=5f;
            try {
                yield return PrepareActualBellQuest();
                var atmosphere=BellAtmosphere; var ash=BellAsh;
                Assert.IsFalse(Game.BellSheltersHero);Assert.IsTrue(ash.isPlaying);
                var visual=ActualBellVisual();
                if(visual!=null) Assert.IsTrue(visual.BellVisible);
                BellLead(SerachLead.Ring,"Glocke wiederherstellen");
                Assert.AreEqual(BellState.Ringing,Game.Progression.Bell);
                Assert.IsTrue(Game.BellSheltersHero); Assert.IsFalse(ash.isPlaying,"Only the restored bell protects the court");
                Assert.AreEqual(1,atmosphere.RequestedEffects.Count(k=>k=="court_bell"),"Restoration audibly rings precisely once");
                Assert.IsFalse(Game.TryFollowSerachLead(SerachLead.Shatter));
                var library=Resources.Load<AtmosphereLibrary>("AshenAtmosphere");
                if(library!=null && library.Clips.Any(c=>c.Key=="court_bell"))
                {
                    var toll=library.Find("court_bell");
                    Assert.IsNotNull(toll,"An existing private bell entry must bind the actual reviewed clip");
                    Assert.AreEqual(1,library.Clips.Count(c=>c.Key=="court_bell"),"One canonical audio entry");
                    var voice=atmosphere.GetComponentsInChildren<AudioSource>(true).Single(a=>a.clip==toll && a.isPlaying);
                    Assert.IsNotNull(library.Find("step_stone_0"),"Reviewed competing footstep exists");
                    for(int i=0;i<AshenAtmosphere.EffectVoices*2;i++)
                        atmosphere.Effect("step_stone_0",Vector3.zero,.1f);
                    Assert.AreSame(toll,voice.clip,"The ordinary effect pool must not overwrite an active bell");
                    Assert.IsTrue(voice.isPlaying,"The toll continues while footsteps use the bounded pool");
                }
                // Advance real Core time; observe the exact midnight boundary, not a Unity or wall-clock timer.
                ulong beforeMidnight=WorldSkyClock.TicksPerDay/2-1;
                for(ulong t=0;t<WorldSkyClock.TicksPerDay && WorldSkyClock.CurrentPhaseTicks(Game)!=beforeMidnight;t++) Game.Step();
                Assert.AreEqual(beforeMidnight,WorldSkyClock.CurrentPhaseTicks(Game));
                atmosphere.ObserveTick(Game,Game.PlayerXmm,Game.PlayerZmm,Game.PlayerHealth);
                Assert.AreEqual(1,atmosphere.RequestedEffects.Count(k=>k=="court_bell"),"No catch-up toll before midnight");
                Game.Step();
                Assert.AreEqual(WorldSkyClock.TicksPerDay/2,WorldSkyClock.CurrentPhaseTicks(Game));
                atmosphere.ObserveTick(Game,Game.PlayerXmm,Game.PlayerZmm,Game.PlayerHealth);
                Assert.AreEqual(2,atmosphere.RequestedEffects.Count(k=>k=="court_bell"),"Exactly one midnight toll");
                atmosphere.ObserveTick(Game,Game.PlayerXmm,Game.PlayerZmm,Game.PlayerHealth);
                Assert.AreEqual(2,atmosphere.RequestedEffects.Count(k=>k=="court_bell"),"Re-observing the same tick cannot ring again");
                CallWorldInteraction("RebuildAtmosphere");
                atmosphere.ObserveTick(Game,Game.PlayerXmm,Game.PlayerZmm,Game.PlayerHealth);
                Assert.AreEqual(2,atmosphere.RequestedEffects.Count(k=>k=="court_bell"),"Rebinding midnight is not a new toll");
                Assert.IsFalse(BellAsh.isPlaying,"Shelter is already projected on rebind");
                Assert.IsTrue(WalkCourt(0,CourtLayout.BellCourtZmm-3000,500,1500));
                TickOnce(); Assert.IsFalse(Game.BellSheltersHero); Assert.IsTrue(BellAsh.isPlaying,"Rain continues beyond the court");
            } finally { Time.timeScale=1f; }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator SerachBellSilenceRemainsIntactAndUnprotected()
        {
            Time.timeScale=5f;
            try {
                yield return PrepareActualBellQuest();
                BellLead(SerachLead.Ring,"Stille bewahren");
                Assert.IsTrue(Game.Progression.HasSerachLead(SerachLead.Silence));
                Assert.AreEqual(BellState.Silent,Game.Progression.Bell);
                Assert.IsFalse(Game.BellSheltersHero); Assert.IsTrue(BellAsh.isPlaying);
                Assert.IsFalse(BellAtmosphere.RequestedEffects.Contains("court_bell"));
                var visual=ActualBellVisual();
                if(visual!=null) { Assert.IsTrue(visual.BellVisible); Assert.AreEqual(0,visual.VisibleFragmentCount); }
                Assert.IsFalse(Game.TryFollowSerachLead(SerachLead.Ring));
            } finally { Time.timeScale=1f; }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator SerachBellDestructionLeavesBronzeAndNoShelter()
        {
            Time.timeScale=5f;
            try {
                yield return PrepareActualBellQuest();
                BellLead(SerachLead.Ring,"Glocke endgültig zerstören");
                Assert.AreEqual(BellState.Broken,Game.Progression.Bell);
                Assert.IsTrue(Game.Progression.HasSerachLead(SerachLead.Shatter));
                Assert.IsFalse(Game.BellSheltersHero); Assert.IsTrue(BellAsh.isPlaying);
                Assert.IsFalse(BellAtmosphere.RequestedEffects.Contains("court_bell"));
                var visual=ActualBellVisual();
                if(visual!=null) {
                    Assert.IsFalse(visual.BellVisible); Assert.AreEqual(4,visual.VisibleFragmentCount);
                    var fragments=visual.transform.Find("ARE_CourtBell_BronzeFragments");
                    Assert.IsNotNull(fragments); Assert.AreEqual(0,fragments.GetComponentsInChildren<Collider>().Length);
                    foreach(var r in fragments.GetComponentsInChildren<MeshRenderer>())
                    {
                        Vector3 p=r.transform.position;
                        Assert.AreEqual(CourtLayout.HeightMm((long)(p.x*1000),(long)(p.z*1000))/1000f+.035f,r.bounds.min.y,.01f);
                    }
                }
                Assert.IsFalse(Game.TryFollowSerachLead(SerachLead.Ring));
                // Cold scene reload is the actual persisted player checkpoint, not an injected decision.
                Assert.IsTrue(SceneManager.SetActiveScene(_previous));
                yield return SceneManager.UnloadSceneAsync(_scene);
                yield return SceneManager.LoadSceneAsync("AshenEntry",LoadSceneMode.Additive);
                _scene=SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                _runtime=new GameObject("Serach_Bell_Reload").AddComponent<ArenaRuntime>(); _runtime.enabled=false;
                Assert.AreEqual(BellState.Broken,Game.Progression.Bell);
                var reloaded=ActualBellVisual();
                if(reloaded!=null) {Assert.IsFalse(reloaded.BellVisible);Assert.AreEqual(4,reloaded.VisibleFragmentCount);}
                Assert.IsFalse(BellAtmosphere.RequestedEffects.Contains("court_bell"));
                Assert.IsTrue(WalkCourt(CourtLayout.ExitXmm,CourtLayout.ExitZmm,1500,1500),"The broken tower never blocks the village passage");
            } finally { Time.timeScale=1f; }
        }
    }
}
