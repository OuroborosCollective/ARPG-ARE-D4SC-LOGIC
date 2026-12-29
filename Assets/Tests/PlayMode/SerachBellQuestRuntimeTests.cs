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
            if (Game.InCourt) PresentSerachCourt();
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
                FollowPilgrimPassage(true); Assert.IsTrue(Game.IsVillage);
                if(Game.ArrivalScenePending) Assert.IsTrue(Game.CompleteArrivalScene());
                RaiseHouses(VillagePlace.Smithy); // Fixture only: the rest of the route and quest events are actual gameplay.
                EnterHouse(VillagePlace.Smithy);
                BellLead(SerachLead.Cast,"Klöppel neu gießen lassen");
                Assert.IsTrue(Game.Progression.HasSerachLead(SerachLead.Cast));
                LeaveHouse();
                WalkPlayerTo(0,ArenaSimulation.ReturnPassageZmm);
                FollowPilgrimPassage(false); Assert.IsTrue(Game.InCourt);
                ReachBellTower();
                TickOnce();
        }

        private AshenAtmosphere BellAtmosphere => (AshenAtmosphere)WorldRuntimeField("_atmosphere");
        private ParticleSystem BellAsh => BellAtmosphere.GetComponentsInChildren<ParticleSystem>(true).Single(p=>p.name=="Falling ash");
        private CourtBellVisual ActualBellVisual()
        {
            var art=Resources.Load<CourtBellArt>(CourtBellArt.ResourceKey);
            if(art==null) return null; // Public CI has no purchased art. The state and effect assertions still execute.
            // The joined outdoor world gives the tower one fixed owner across the
            // court/village/bridge. Never select its retired chapter-local copy.
            var fixedView=(CourtBellVisual)WorldRuntimeField("_gateBell");
            var fixedTower=(Transform)WorldRuntimeField("_gateTower");
            CourtBellVisual visual;
            bool joined=(bool)typeof(ArenaRuntime).GetProperty("OpenWorldPilotRuntimeEnabled",
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).GetValue(null) &&
                (bool)WorldRuntimeField("_entryProfile");
            if(joined)
            {
                Assert.IsNotNull(fixedTower,"Joined exterior must have its actual fixed tower; legacy art is not a fallback");
                Assert.IsTrue(fixedTower.gameObject.activeInHierarchy);
                Assert.IsNotNull(fixedView,"The actual fixed tower must bind the private bake");
                Assert.IsTrue(fixedView.isActiveAndEnabled && fixedView.transform.IsChildOf(fixedTower));
                Assert.AreEqual(_scene,fixedView.gameObject.scene);
                visual=fixedView;
                var visible=VisibleTowerGeometry(art,_scene);
                Assert.AreEqual(0,visible.Count(f=>f.sharedMesh==art.SourceMesh),"No intact duplicate survives the fixed bell");
                Assert.AreEqual(1,visible.Count(f=>f.sharedMesh==art.TowerWithoutBell && f.transform.IsChildOf(fixedTower)));
                Assert.AreEqual(1,visible.Length,"One authored visible tower is allowed in the joined exterior");
            }
            else
            {
                // The non-pilot court owns the chapter-local art as before.
                var roots=(System.Collections.Generic.List<Transform>)WorldRuntimeField("_chapterScenery");
                var tower=roots.Where(r=>r!=null).Select(r=>r.Find("Art_EntryCourtWorld/Glockenhof/Glockenturm")).Single(t=>t!=null);
                visual=tower.GetComponent<CourtBellVisual>();
                Assert.IsNotNull(visual,"The private bake must bind to the current placed tower");
                Assert.IsTrue(visual.isActiveAndEnabled && visual.gameObject.scene==_scene);
            }
            var owner=(CourtBellVisual)typeof(AshenAtmosphere).GetField("_courtBellVisual",Flags).GetValue(BellAtmosphere);
            Assert.IsNotNull(owner);
            Assert.IsTrue(visual==owner,"The current tower is the same projection receiving the observed bell state");
            Assert.AreEqual(visual.GetEntityId(),owner.GetEntityId());
            Assert.AreEqual(CourtBellArt.BellTriangles*3,art.Bell.GetIndexCount(0));
            Assert.AreEqual(CourtBellArt.OtherBronzeTriangles*3,art.TowerWithoutBell.GetIndexCount(CourtBellArt.BronzeSlot));
            Assert.AreEqual((long)CourtBellArt.BellTriangles*3,art.Fragments.Sum(m=>(long)m.GetIndexCount(0)));
            return visual;
        }

        // The fixed tower is not a child of either disposable verge. Count all
        // actually enabled authored source/stripped renderers in this scene.
        private static MeshFilter[] VisibleTowerGeometry(CourtBellArt art,Scene scene)
        {
            return UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude)
                .Where(f=>f.gameObject.scene==scene && (f.sharedMesh==art.SourceMesh || f.sharedMesh==art.TowerWithoutBell))
                .Where(f=>{var r=f.GetComponent<MeshRenderer>();return r!=null && r.enabled && !r.forceRenderingOff;}).ToArray();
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
                // CourtLayout is local to the court. Compare the rendered
                // underside in that same frame, including after a rotated
                // exterior projection. A yaw keeps the vertical axis intact.
                void CheckBronzeGround(MeshRenderer r, Transform frame)
                {
                    Vector3 p=r.transform.position;
                    float foot=r.bounds.min.y;
                    if(frame!=null)
                    {
                        Assert.IsTrue(r.transform.IsChildOf(frame));
                        Assert.Less(Vector3.Distance(frame.up,Vector3.up),.0001f);
                        p=frame.InverseTransformPoint(p);
                        foot=frame.InverseTransformPoint(r.bounds.min).y;
                    }
                    float ground=CourtLayout.HeightMm((long)(p.x*1000),(long)(p.z*1000))/1000f;
                    TestContext.WriteLine("BELL878 "+r.name+" local="+p.ToString("F3")+" foot="+foot+" ground="+ground);
                    Assert.AreEqual(ground+.035f,foot,.01f,r.name);
                }
                Transform CourtFrame()
                {
#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
                    var fixedTower=(Transform)WorldRuntimeField("_gateTower");
                    Assert.IsNotNull(fixedTower,"Joined exterior must retain the actual fixed tower");
                    Assert.IsTrue(fixedTower.gameObject.activeInHierarchy && fixedTower.parent!=null);
                    return fixedTower.parent; // actual CourtBellVisual.BindInCourt frame
#else
                    return null;
#endif
                }
                var visual=ActualBellVisual();
                if(visual!=null) {
                    Assert.IsFalse(visual.BellVisible); Assert.AreEqual(4,visual.VisibleFragmentCount);
                    var fragments=visual.transform.Find("ARE_CourtBell_BronzeFragments");
                    Assert.IsNotNull(fragments); Assert.AreEqual(0,fragments.GetComponentsInChildren<Collider>().Length);
                    foreach(var r in fragments.GetComponentsInChildren<MeshRenderer>())
                    {
                        CheckBronzeGround(r,CourtFrame());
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
#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
                // The tower remains in view beyond the exit. A passive copy of
                // its intact source mesh would silently undo the player's choice.
                Assert.IsNotNull(reloaded, "The private court must load its actual bell");
                var art=Resources.Load<CourtBellArt>(CourtBellArt.ResourceKey);
                Vector3[] Shards(CourtBellVisual view, Transform frame)
                {
                    Assert.IsFalse(view.BellVisible);
                    Assert.AreEqual(4,view.VisibleFragmentCount);
                    var root=view.transform.Find("ARE_CourtBell_BronzeFragments");
                    Assert.IsNotNull(root);
                    Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true));
                    var renderers=root.GetComponentsInChildren<MeshRenderer>().OrderBy(r=>r.name).ToArray();
                    Assert.AreEqual(4,renderers.Length);
                    foreach(var r in renderers)
                    {
                        Assert.IsTrue(r.enabled && !r.forceRenderingOff && r.sharedMaterial!=null);
                        CollectionAssert.Contains(art.Fragments,r.GetComponent<MeshFilter>().sharedMesh);
                        CheckBronzeGround(r,frame);
                    }
                    return renderers.Select(r=>view.transform.InverseTransformPoint(r.transform.position)).ToArray();
                }
                var actual=Shards(reloaded,CourtFrame());
                FollowPilgrimPassage(true);
                Assert.IsTrue(Game.IsVillage && !Game.ArrivalScenePending);
                Assert.AreEqual(BellState.Broken,Game.Progression.Bell);
                var fixedTower=(Transform)WorldRuntimeField("_gateTower");
                var fixedView=(CourtBellVisual)WorldRuntimeField("_gateBell");
                Assert.IsNotNull(fixedTower);Assert.IsNotNull(fixedView);
                Assert.IsTrue(fixedTower.gameObject.activeInHierarchy && fixedView.isActiveAndEnabled && fixedView.transform.IsChildOf(fixedTower));
                Assert.IsTrue(reloaded==fixedView,"Walking out must preserve the one actual tower owner");
                Assert.AreEqual(reloaded.GetEntityId(),fixedView.GetEntityId());
                var filters=VisibleTowerGeometry(art,_scene);
                var intact=filters.Count(f=>f.sharedMesh==art.SourceMesh);
                var bare=filters.Count(f=>f.sharedMesh==art.TowerWithoutBell && f.transform.IsChildOf(fixedTower));
                var views=UnityEngine.Object.FindObjectsByType<CourtBellVisual>(FindObjectsInactive.Exclude)
                    .Where(v=>v.isActiveAndEnabled && v.gameObject.scene==_scene).ToArray();
                TestContext.WriteLine("BELL878 broken village source="+intact+" bare="+bare+" views="+views.Length+" fixed="+fixedView.GetEntityId());
                Assert.AreEqual(0,intact,"The unbroken bell reappeared at the village end of the walk");
                Assert.AreEqual(1,bare,"A single stripped tower must remain in the approach");
                Assert.AreEqual(1,filters.Length,"No extra authored tower rendered in another scene branch");
                Assert.AreEqual(1,views.Length);
                Assert.IsTrue(views.Single()==fixedView);
                var projected=Shards(fixedView,CourtFrame());
                for(int i=0;i<actual.Length;i++)
                    Assert.Less(Vector3.Distance(projected[i],actual[i]),.01f,"Bronze changed position beside the tower "+i);
                Assert.IsFalse(BellAtmosphere.RequestedEffects.Contains("court_bell"));
                WalkPlayerTo(0,ArenaSimulation.ReturnPassageZmm);
                FollowPilgrimPassage(false);
                Assert.IsTrue(Game.InCourt && !Game.BellSheltersHero);
                Assert.AreEqual(BellState.Broken,Game.Progression.Bell);
                var returned=Shards(ActualBellVisual(),CourtFrame());
                for(int i=0;i<actual.Length;i++)
                    Assert.Less(Vector3.Distance(returned[i],actual[i]),.01f,"Bronze moved on walking back "+i);

                // Earned the broken bell in this same run. Depart from the village through the
                // actual Core bridge API and save/cold boot before arriving in another region.
                Assert.IsTrue(WalkCourt(CourtLayout.ExitXmm,CourtLayout.ExitZmm,1500,1500));
                FollowPilgrimPassage(true);
                Assert.IsTrue(Game.IsVillage);
                WalkPlayerTo(ResourceLandExpedition.EntranceXmm, ResourceLandExpedition.EntranceZmm);
                Assert.IsTrue(OpenWorldPilotBridge.TryBeginDeparture(Game), "Canonical bridge departure");
                Assert.IsTrue(OpenWorldPilotBridge.Advance(Game,10000));
                Assert.IsTrue(Game.Progression.OpenWorldPilotTransit.HasValue);
                typeof(ArenaRuntime).GetMethod("SaveCharacter",Flags,null,System.Type.EmptyTypes,null).Invoke(_runtime,null);
                Assert.IsTrue(SceneManager.SetActiveScene(_previous));
                yield return SceneManager.UnloadSceneAsync(_scene);
                yield return SceneManager.LoadSceneAsync("AshenEntry",LoadSceneMode.Additive);
                _scene=SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(SceneManager.SetActiveScene(_scene));
                _runtime=new GameObject("Serach_Bell_Bridge_Reload").AddComponent<ArenaRuntime>(); _runtime.enabled=false;
                Assert.IsTrue(Game.Progression.OpenWorldPilotTransit.HasValue,"Cold bridge ownership");
                Assert.AreEqual(BellState.Broken,Game.Progression.Bell);
                var bridgeBell=(CourtBellVisual)WorldRuntimeField("_gateBell");
                Assert.IsNotNull(bridgeBell,"Bridge startup must bind the authored passive tower.");
                Assert.IsFalse(bridgeBell.BellVisible);
                Assert.AreEqual(4,bridgeBell.VisibleFragmentCount);
                Assert.IsFalse(BellAtmosphere.RequestedEffects.Contains("court_bell"),"Bridge must not acquire court sound ownership.");
#endif
            } finally { Time.timeScale=1f; }
        }
    }
}
