#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Linq;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        // Stop beyond the wall, reopen the normal save, and return on foot.
        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878SouthWalkCanStopBehindThePalisadeReloadAndRetreat()
        {
            VillageOnly();
            var origin = Game;
            string slot = Key;
            int health = Game.PlayerHealth;
            var stage = Game.Progression.HungerStage;
            var quest = Game.Progression.SerachQuestStatus;
            var story = Game.Progression.SupplyChoice;
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            OpenWorldPilotProjection.Pose Pose() => OpenWorldPilotProjection.Capture(Game);
            void Check()
            {
                var point = Pose();
                Assert.IsTrue(point.HasWorldPose && Game.IsVillage);
                Assert.IsFalse(Game.GameOver || Busy || Bridge.HasValue || Forest.isLoaded ||
                    runtime.SceneOpen || Read<bool>("_storageFault"));
                Assert.AreEqual(stage, Game.Progression.HungerStage);
                Assert.AreEqual(quest, Game.Progression.SerachQuestStatus);
                Assert.AreEqual(story, Game.Progression.SupplyChoice);
                Assert.AreEqual(health, Game.PlayerHealth);
                Assert.AreEqual(slot, Key);
                Assert.LessOrEqual(Read<UnityEngine.UI.Image>("_hudFade").color.a, .001f);
                Assert.IsTrue(Read<Camera>("_camera").isActiveAndEnabled);
            }
            IEnumerator Release()
            {
                phone.LiftAll();
                for(int i=0;i<3;i++){phone.Commit(); yield return null;}
            }

            yield return StickUntil(Vector2.down, () => Game != origin || Pose().WorldZmm <= -32000,
                "Hold south past the rim", 35);
            Assert.AreSame(origin, Game, "The village was exchanged before the far face of its wall");
            yield return Release();
            Check();
            int ReadDrift(string phase)
            {
                var watcher = Read<NeuroWaechter>("_neuro");
                Assert.IsNotNull(watcher);
                var view = watcher.Node(NeuroWaechter.Anzeige);
                var hero = Read<Transform>("_hero").position;
                var point = Pose();
                var gap = Vector2.Distance(new Vector2(hero.x, hero.z),
                    new Vector2(point.WorldXmm, point.WorldZmm) * .001f);
                var offset = Vector2.Distance(new Vector2(hero.x, hero.z),
                    new Vector2(Game.PlayerXmm, Game.PlayerZmm) * .001f);
                TestContext.WriteLine($"WALK878 {phase} local={offset:F3} world={gap:F3} score={view.Evidenz} state={view.Zustand} last={view.Nachricht}");
                Assert.Greater(offset, NeuroWaechter.PresentationToleranceMetres, phase + " moved far enough to distinguish origins");
                Assert.Less(gap, .12f, phase);
                return view.Evidenz;
            }
            int beforeLoad = ReadDrift("parked");
            var parked = Pose();
            Assert.LessOrEqual(parked.WorldZmm, -32000);
            Assert.LessOrEqual(System.Math.Abs(parked.WorldXmm), 450L);
            CheckPose(OpenWorldPilotProjection.Space.Village);
            runtime.SendMessage("OnApplicationPause", true);
            Check();
            string raw = PlayerPrefs.GetString(slot, "");
            Assert.IsTrue(CharacterProgression.TryLoad(raw, out var saved));
            Assert.AreEqual(raw, saved.SaveString());
            var hash = Game.ComputeWorldHash();
            yield return Reopen();
            for(int i=0;i<4;i++){phone.Commit(); yield return null; Check();}
            for (int i = 0; i < NeuroWaechter.FailEvidence + 3; i++)
            {
                phone.Commit();
                yield return null;
                Check();
                CheckPose(OpenWorldPilotProjection.Space.Village);
            }
            int afterLoad = ReadDrift("resumed");
            var cold = Pose();
            TestContext.WriteLine($"Parked {parked.WorldXmm},{parked.WorldZmm}, resumed {cold.WorldXmm},{cold.WorldZmm}");
            Assert.AreEqual(parked.WorldXmm, cold.WorldXmm);
            Assert.AreEqual(parked.WorldYmm, cold.WorldYmm);
            Assert.AreEqual(parked.WorldZmm, cold.WorldZmm);
            Assert.AreEqual(hash, Game.ComputeWorldHash(), "A cold wait changed the parked traveller");
            CheckPose(OpenWorldPilotProjection.Space.Village);
            var traveller = Game;
            yield return StickUntil(Vector2.up, () => Game != traveller || Pose().WorldZmm >= -21500,
                "Reverse into the original street", 35);
            Assert.AreSame(traveller, Game);
            yield return Release();
            Check();
            VillageOnly();
            Assert.GreaterOrEqual(Game.PlayerZmm, -21500);
            Assert.IsFalse(Game.AtAnyPassage);
            Assert.AreEqual(0, phone.TapCount);
            Assert.AreEqual(0, beforeLoad + afterLoad, "A world-aligned pilgrim was compared with the parked local actor.");
        }

        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878PilgrimAnimationRetainsMotionBetweenCoreTicks()
        {
            VillageOnly();
            yield return StickUntil(Vector2.down, () => Game.Progression.PilgrimWalk?.DistanceMm >= 1000,
                "Hold south along the pilgrim path", 40);
            var hero = Read<Transform>("_hero");
            var animators = hero.GetComponentsInChildren<Animator>(true)
                .Where(a => a.parameters.Any(p => p.name == "MoveMagnitude" &&
                    p.type == AnimatorControllerParameterType.Float)).ToArray();
            Assert.IsNotEmpty(animators, "Actual hero must have a movement animator");
            float oldCapture = Time.captureDeltaTime;
            int noTickFrames = 0;
            try
            {
                Time.captureDeltaTime = 1f / 60f;
                long prior = Game.Progression.PilgrimWalk.Value.DistanceMm;
                for (int i = 0; i < 12; i++)
                {
                    Assert.IsTrue(phone.StickDown);
                    phone.Commit();
                    yield return null;
                    Assert.IsTrue(Game.Progression.PilgrimWalk.HasValue);
                    long now = Game.Progression.PilgrimWalk.Value.DistanceMm;
                    if (now == prior) noTickFrames++;
                    foreach (var animator in animators)
                        Assert.Greater(animator.GetFloat("MoveMagnitude"), .9f, "Held walk must animate every frame");
                    prior = now;
                }
                Assert.Greater(noTickFrames, 0, "Test must render without a fresh Core step");
                phone.LiftAll();
                for (int i = 0; i < 12; i++) { phone.Commit(); yield return null; }
                foreach (var animator in animators)
                    Assert.Less(animator.GetFloat("MoveMagnitude"), .1f, "Idle returns after releasing the stick");
            }
            finally { phone.LiftAll(); Time.captureDeltaTime = oldCapture; }
        }

        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878ExteriorContactMotesDeferToDisplayedChart()
        {
            VillageOnly();
            yield return StickUntil(Vector2.down, () => Game.InCourt, "Walk into the bell court", 100);
            phone.LiftAll(); phone.Commit(); yield return null;
            var pose = OpenWorldPilotProjection.Capture(Game);
            Assert.IsTrue(pose.HasWorldPose && Game.InCourt);
            var expected = new Vector2(pose.WorldXmm, pose.WorldZmm) * .001f;
            var native = new Vector2(Game.PlayerXmm, Game.PlayerZmm) * .001f;
            Assert.Greater(Vector2.Distance(expected, native), 1f, "Exercise a non-identity exterior chart.");
            var audio = runtime.GetComponentInChildren<AshenAtmosphere>();
            Assert.IsNotNull(audio);
            var sparks = audio.transform.Find("Confirmed hit motes").GetComponent<ParticleSystem>();
            sparks.Clear();
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic;
            var begin=typeof(AshenAtmosphere).GetMethod("BeginExteriorHitFrame", flags);
            var flush=typeof(AshenAtmosphere).GetMethod("FlushExteriorHitFrame", flags);
            Assert.IsNotNull(begin); Assert.IsNotNull(flush);
            // Explicit confirmed-contact presentation fixture, not a claim about a new combat encounter.
            begin.Invoke(audio, new object[]{true});
            try
            {
                audio.Impact(new SkillResult{Activated=true,Hits=1}, Game);
                Assert.AreEqual(0, sparks.particleCount, "Do not emit early in native coordinates.");
                flush.Invoke(audio, null);
                Assert.Greater(sparks.particleCount,0);
                Assert.Less(Vector2.Distance(expected,new Vector2(sparks.transform.position.x,
                    sparks.transform.position.z)),.01f);
            }
            finally { flush.Invoke(audio,null); }
        }

        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878ExteriorWorldSpaceCombatEffectsUseDisplayedChart()
        {
            VillageOnly();
            yield return StickUntil(Vector2.down, () => Game.InCourt, "Walk into the bell court", 100);
            phone.LiftAll(); phone.Commit(); yield return null;
            var pose = OpenWorldPilotProjection.Capture(Game);
            Assert.IsTrue(pose.HasWorldPose && Game.InCourt);
            var expected = new Vector2(pose.WorldXmm, pose.WorldZmm) * .001f;
            var native = new Vector2(Game.PlayerXmm, Game.PlayerZmm) * .001f;
            Assert.Greater(Vector2.Distance(expected, native), 1f);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic;
            var begin=typeof(ArenaRuntime).GetMethod("BeginExteriorUpdate",flags);
            var finish=typeof(ArenaRuntime).GetMethod("PresentExterior",flags);
            var frame=typeof(ArenaRuntime).GetField("_nativeCombatEffectFrame",flags);
            Assert.IsNotNull(begin); Assert.IsNotNull(finish); Assert.IsNotNull(frame);
            // Exercise the runtime's real native-to-displayed projection at the explicit effect boundary.
            // These accepted-result fixtures prove placement, not a fresh combat encounter.
            begin.Invoke(runtime,null);
            frame.SetValue(runtime,true);
            try
            {
                typeof(ArenaRuntime).GetMethod("PresentHeal",flags).Invoke(runtime,
                    new object[]{new HealResult{Target=HealTargetKind.Self,Amount=1}});
                var heal=Read<ParticleSystem>("_guardShimmer");
                Assert.IsNotNull(heal);
                Assert.Less(Vector2.Distance(expected,new Vector2(heal.transform.position.x,heal.transform.position.z)),.15f);
                typeof(ArenaRuntime).GetMethod("PresentImpact",flags).Invoke(runtime,new object[]{new SkillResult{Activated=true},3});
                var ruin=Read<ParticleSystem>("_shockwave");
                Assert.IsNotNull(ruin);
                Assert.Less(Vector2.Distance(expected,new Vector2(ruin.transform.position.x,ruin.transform.position.z)),.15f);
                typeof(ArenaRuntime).GetMethod("ShowContact",flags).Invoke(runtime,
                    new object[]{Read<Transform>("_hero"),null,false,false});
                var dust=runtime.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(ps=>ps.name=="Ashen impact Dust");
                Assert.IsNotNull(dust);
                Assert.Less(Vector2.Distance(expected,new Vector2(dust.transform.position.x,dust.transform.position.z)),3f);
            }
            finally
            {
                frame.SetValue(runtime,false);
                finish.Invoke(runtime,null);
            }
        }

        // Follow the submitted camera frame throughout both crossings. A replacement
        // floor at identical coordinates still loses the original renderer and fails.
        [UnityTest, Timeout(600000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878PilgrimPavingPersistsAcrossBothGateCrossings()
        {
            VillageOnly();
            var camera = Read<Camera>("_camera");
            var hero = Read<Transform>("_hero");
            var display = camera.targetTexture;
            var target = RenderTexture.GetTemporary(1280, 800, 24);
            var paving = village.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>())
                .Where(t => t.name == "Pilgerweg_Schiefer").OrderBy(t => t.position.z).ToArray();
            Assert.AreEqual(9, paving.Length, "Actual paving across the open space between districts");
            var matrices = paving.Select(t => t.localToWorldMatrix).ToArray();
            var faces = paving.Select(t => t.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.enabled && !r.forceRenderingOff).ToArray()).ToArray();
            Assert.IsTrue(faces.All(f => f.Length > 0));
            // Find the authored landmarks by mesh and placement independently of
            // the district currently owning the quest. Instance identity must
            // survive every rendered frame, including the hand-off in both directions.
            var bellArt = Resources.Load<CourtBellArt>(CourtBellArt.ResourceKey);
            Assert.IsNotNull(bellArt);
            var hall = Resources.Load<GameObject>("ARE/Visuals/EntryVillageWorld").transform.Find(
                "AschengrenzeDorfumbau/Häuser und Vorratshalle/Vorratshalle mit Schnitzgiebel");
            Assert.IsNotNull(hall);
            var gable = hall.GetComponentInChildren<MeshFilter>();
            Assert.IsNotNull(gable);
            var sceneMeshes = village.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshFilter>())
                .Where(f => f.TryGetComponent(out MeshRenderer r) && r.enabled && !r.forceRenderingOff).ToArray();
            var towerBody = sceneMeshes.Single(f => f.sharedMesh == bellArt.TowerWithoutBell);
            var storehouse = sceneMeshes.Where(f => f.sharedMesh == gable.sharedMesh)
                .OrderBy(f => (f.transform.position - gable.transform.position).sqrMagnitude).First();
            Assert.Less(Vector3.Distance(storehouse.transform.position, gable.transform.position), .02f);
            var landmarks = new[] { towerBody, storehouse };
            var placements = landmarks.Select(f => f.transform.localToWorldMatrix).ToArray();
            int sceneEvents = 0, frames = 0, grounded = 0;
            int lastFrame = -1;
            var prior = OpenWorldPilotProjection.Capture(Game);
            System.Exception fault = null;
            void Loaded(Scene s, LoadSceneMode mode) { sceneEvents++; }
            void Unloaded(Scene s) { sceneEvents++; }
            void Changed(Scene from, Scene to) { sceneEvents++; }
            void Observe(ScriptableRenderContext context, Camera actual)
            {
                if (actual != camera || fault != null) return;
                try
                {
                    Assert.AreEqual(0, sceneEvents);
                    Assert.AreEqual(village, SceneManager.GetActiveScene());
                    Assert.AreSame(hero, Read<Transform>("_hero"));
                    Assert.AreEqual(village, hero.gameObject.scene);
                    Assert.LessOrEqual(Read<UnityEngine.UI.Image>("_hudFade").color.a, .001f);
                    if (lastFrame >= 0) Assert.AreEqual(lastFrame + 1, Time.frameCount);
                    lastFrame = Time.frameCount;
                    var pose = OpenWorldPilotProjection.Capture(Game);
                    Assert.IsTrue(pose.HasWorldPose && prior.HasWorldPose);
                    long dx = pose.WorldXmm - prior.WorldXmm, dz = pose.WorldZmm - prior.WorldZmm;
                    long stride = ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000;
                    Assert.LessOrEqual(dx * dx + dz * dz, stride * stride, "Horizontal movement per 100 ms input sample");
                    for (int i = 0; i < landmarks.Length; i++)
                    {
                        var landmark = landmarks[i];
                        Assert.IsTrue(landmark != null && landmark.gameObject.activeInHierarchy &&
                            landmark.TryGetComponent(out MeshRenderer mesh) && mesh.enabled && !mesh.forceRenderingOff,
                            "The crossing replaced " + (i == 0 ? "the bell tower" : "the village storehouse"));
                        Assert.AreEqual(placements[i], landmark.transform.localToWorldMatrix, "The landmark moved");
                    }
                    prior = pose;
                    var foot = new Vector3(pose.WorldXmm, pose.WorldYmm, pose.WorldZmm) * .001f;
                    bool onPaving = false;
                    for (int i = 0; i < paving.Length; i++)
                    {
                        Assert.IsTrue(paving[i] != null && paving[i].gameObject.activeInHierarchy,
                            "The gate replaced a loaded paving slab at " + foot.ToString("F3"));
                        Assert.AreEqual(matrices[i], paving[i].localToWorldMatrix, "The exterior moved under the traveller");
                        foreach (var face in faces[i])
                        {
                            Assert.IsTrue(face != null && face.enabled && !face.forceRenderingOff &&
                                face.gameObject.activeInHierarchy && face.gameObject.scene == village);
                            var bounds = face.bounds;
                            onPaving |= bounds.Contains(new Vector3(foot.x, bounds.center.y, foot.z)) &&
                                Mathf.Abs(bounds.max.y - foot.y) <= .075f;
                        }
                    }
                    if (pose.WorldZmm < OpenWorldPilotPilgrimWalk.VillageEdgeZmm - 500 &&
                        pose.WorldZmm > OpenWorldPilotPilgrimWalk.CourtEdgeZmm + 500)
                    {
                        Assert.IsTrue(onPaving, "No rendered paving at " + foot.ToString("F3"));
                        grounded++;
                    }
                    TestContext.WriteLine($"PILGRIM_FRAME {lastFrame} tick={Game.CurrentTick} scene={village.handle} " +
                        $"poseMm={pose.WorldXmm},{pose.WorldYmm},{pose.WorldZmm} hero={hero.position:F3} " +
                        $"eye={camera.transform.position:F3} rotation={camera.transform.rotation:F4} paving={onPaving}");
                    frames++;
                }
                catch (System.Exception e) { fault = e; }
            }
            var player = new JourneyPlayer(() => runtime, 240);
            try
            {
                camera.targetTexture = target;
                SceneManager.sceneLoaded += Loaded;
                SceneManager.sceneUnloaded += Unloaded;
                SceneManager.activeSceneChanged += Changed;
                RenderPipelineManager.endCameraRendering += Observe;
                yield return StickUntil(Vector2.down, () => OpenWorldPilotProjection.Capture(Game).WorldZmm <= -33000,
                    "Walk into the gate", 50);
                phone.LiftAll();
                phone.Commit();
                yield return null;
                long parked = OpenWorldPilotProjection.Capture(Game).WorldZmm;
                for (int i = 0; i < 4; i++)
                {
                    phone.Commit();
                    yield return null;
                    Assert.AreEqual(parked, OpenWorldPilotProjection.Capture(Game).WorldZmm, "Stop in the gate");
                }
                yield return StickUntil(Vector2.up, () => OpenWorldPilotProjection.Capture(Game).WorldZmm >= parked + 1200,
                    "Turn towards the village inside the gate", 16);
                phone.LiftAll();
                phone.Commit();
                yield return null;
                PlayerDevice.Scripted = player.Phone;
                yield return player.Travel("Glockenhof", 0, ArenaSimulation.ReturnPassageZmm, 2);
                Assert.IsTrue(Game.InCourt);
                yield return player.Travel("Aschengrenze", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                yield return player.Frame();
                if (fault != null) throw fault;
                Assert.IsTrue(Game.IsVillage);
                Assert.Zero(sceneEvents);
                Assert.Zero(player.Deaths);
                Assert.Zero(phone.TapCount + player.Phone.TapCount);
                Assert.Greater(frames, 20);
                Assert.Greater(grounded, 10);
            }
            finally
            {
                RenderPipelineManager.endCameraRendering -= Observe;
                SceneManager.activeSceneChanged -= Changed;
                SceneManager.sceneUnloaded -= Unloaded;
                SceneManager.sceneLoaded -= Loaded;
                player.Phone.LiftAll();
                PlayerDevice.Scripted = phone;
                camera.targetTexture = display;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
#endif
