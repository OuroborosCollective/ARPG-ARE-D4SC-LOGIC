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
        public IEnumerator Issue878LightDiagonalStickCanEnterPilgrimPath()
        {
            VillageOnly();
            var origin = Game;
            var hero = Read<Transform>("_hero");
            yield return StickUntil(new Vector2(.006f, -.0196f), () => Game.Progression.PilgrimWalk.HasValue,
                "Enter the path with a light diagonal input", 12);
            Assert.That(Read<long>("_moveWorldZ"), Is.InRange(-199L, -1L));
            Assert.IsFalse(Game.Progression.PilgrimWalk.Value.FromCourt);
            Assert.AreSame(origin, Game);
            Assert.AreSame(hero, Read<Transform>("_hero"));
            yield return StickUntil(Vector2.down, () => Game.Progression.PilgrimWalk?.DistanceMm >= 1000,
                "Keep walking after the approach", 10);
            phone.LiftAll();
            for (int i = 0; i < 3; i++) { phone.Commit(); yield return null; }
            Assert.IsTrue(Game.Progression.PilgrimWalk.HasValue);
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.AreEqual(0, phone.TapCount);
        }

        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878LightDiagonalStickCompletesPilgrimRetreat()
        {
            VillageOnly();
            var origin = Game;
            var hero = Read<Transform>("_hero");
            yield return StickUntil(Vector2.down, () => Game.Progression.PilgrimWalk?.DistanceMm >= 1600,
                "Enter the pilgrim path", 35);
            phone.LiftAll();
            for (int i = 0; i < 3; i++) { phone.Commit(); yield return null; }
            var parked = Game.Progression.PilgrimWalk.Value;
            Assert.IsFalse(parked.FromCourt);
            Assert.IsFalse(phone.StickDown);
            Assert.Greater(parked.DistanceMm, 0L);

            // The complete vector clears the stick dead zone. Its return axis
            // alone stays below 200 bp until the handoff to the village.
            yield return StickUntil(new Vector2(.03f, .01f), () => !Game.Progression.PilgrimWalk.HasValue,
                "Leave the path on a light diagonal input", 40);
            Assert.That(Read<long>("_moveWorldZ"), Is.InRange(1L, 199L));
            Assert.AreEqual(parked.ParkedTick, Game.CurrentTick);
            Assert.AreSame(origin, Game);
            Assert.AreSame(hero, Read<Transform>("_hero"));
            VillageOnly();
            Assert.IsFalse(Read<bool>("_storageFault"));
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key, ""), out var saved));
            Assert.IsFalse(saved.PilgrimWalk.HasValue);
            phone.LiftAll();
            for (int i = 0; i < 3; i++) { phone.Commit(); yield return null; }
            Assert.IsFalse(Game.Progression.PilgrimWalk.HasValue);
            Assert.AreEqual(0, phone.TapCount);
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
        public IEnumerator Issue878PilgrimJournalRemainsReadOnlyAndClosableByTouch()
        {
            VillageOnly();
            yield return StickUntil(Vector2.down, () => Game.Progression.PilgrimWalk?.DistanceMm >= 1000,
                "Walk onto the pilgrim path", 40);
            phone.LiftAll(); phone.Commit(); yield return null;
            long parked = Game.Progression.PilgrimWalk.Value.DistanceMm;
            IEnumerator Tap(Vector2 point)
            {
                phone.Tap(Layout, point);
                for (int i = 0; i < 3; i++) { phone.Commit(); yield return null; }
            }
            yield return Tap(Layout.MenuButtonRect(ArenaRuntime.MenuQuests).center);
            Assert.IsTrue(runtime.MenuOpen);
            Assert.AreEqual(ArenaRuntime.MenuQuests, runtime.MenuTab);
            var menu = runtime.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            var journal = menu.Single(b => b.name == "Journal" && b.gameObject.activeInHierarchy);
            // Invoke the live UGUI button, then play the journal navigation through the real phone input.
            journal.onClick.Invoke();
            Assert.IsFalse(runtime.MenuOpen);
            Assert.IsTrue(Read<bool>("_hungerJournalOpen"));
            var actions = (HungerAction[])typeof(ArenaRuntime).GetMethod("HungerActions", Hidden).Invoke(runtime, null);
            Assert.IsEmpty(actions, "Parked travel must not expose story mutation actions");
            yield return Tap(ArenaRuntime.ChronicleTabRect(Layout).center);
            Assert.IsTrue(Read<bool>("_chroniclePageOpen"), "Journal tab must respond to touch");
            yield return Tap(ArenaRuntime.ChronicleTabRect(Layout).center);
            Assert.IsFalse(Read<bool>("_chroniclePageOpen"));
            Assert.AreEqual(-1, Read<int>("_pendingHungerAction"));
            Assert.AreEqual(parked, Game.Progression.PilgrimWalk.Value.DistanceMm);
            yield return Tap(ArenaRuntime.HungerToggleRect(Layout).center);
            Assert.IsFalse(Read<bool>("_hungerJournalOpen"), "Player must be able to close the modal by touch");
            yield return StickUntil(Vector2.down, () => Game.Progression.PilgrimWalk?.DistanceMm > parked,
                "Walk resumes after journal closes", 20);
            phone.LiftAll(); phone.Commit(); yield return null;
        }

        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878ExteriorPortraitFramesTheDisplayedHero()
        {
            VillageOnly();
            yield return StickUntil(Vector2.down, () => Game.InCourt, "Walk into the bell court", 100);
            phone.LiftAll(); phone.Commit(); yield return null;
            var pose = OpenWorldPilotProjection.Capture(Game);
            Assert.Greater(Vector2.Distance(new Vector2(pose.LocalXmm, pose.LocalZmm) * .001f,
                new Vector2(pose.WorldXmm, pose.WorldZmm) * .001f), 1f);
            phone.Tap(Layout, Layout.MenuButtonRect(ArenaRuntime.MenuCharacter).center);
            for (int i = 0; i < 4; i++) { phone.Commit(); yield return null; }
            Assert.IsTrue(runtime.MenuOpen);
            Assert.AreEqual(ArenaRuntime.MenuCharacter, runtime.MenuTab);
            var camera = Read<Camera>("_portraitCamera");
            Assert.IsNotNull(camera);
            Assert.IsTrue(camera.enabled);
            var renderers = Read<Transform>("_hero").GetComponentsInChildren<Renderer>(true)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer) &&
                    (camera.cullingMask & (1 << r.gameObject.layer)) != 0).ToArray();
            Assert.IsNotEmpty(renderers, "Portrait must have a live hero mesh on its visible layer");
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            Vector3 viewport = camera.WorldToViewportPoint(bounds.center);
            Assert.Greater(viewport.z, camera.nearClipPlane);
            Assert.AreEqual(.5f, viewport.x, .1f);
            Assert.AreEqual(.5f, viewport.y, .1f);
            Assert.IsNotNull(camera.targetTexture);
            var image = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = camera.targetTexture;
                image.ReadPixels(new Rect((camera.targetTexture.width-32)*.5f,
                    (camera.targetTexture.height-32)*.5f, 32, 32), 0, 0, false);
                var pixels = image.GetRawTextureData<Color32>();
                int lo = 765, hi = 0;
                foreach (var pixel in pixels)
                {
                    int light = pixel.r + pixel.g + pixel.b;
                    lo = System.Math.Min(lo, light); hi = System.Math.Max(hi, light);
                }
                Assert.Greater(hi-lo, 5, "The submitted portrait must not be a flat background");
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(image);
                runtime.CloseMenu();
            }
        }

        [UnityTest, Timeout(420000), Category("PlayerRun"), Category("PrivateArt")]
        public IEnumerator Issue878ExteriorCoreAudioSourceUsesDisplayedChart()
        {
            VillageOnly();
            yield return StickUntil(Vector2.down, () => Game.InCourt, "Walk into the bell court", 100);
            phone.LiftAll(); phone.Commit(); yield return null;
            var pose = OpenWorldPilotProjection.Capture(Game);
            var expected = new Vector2(pose.WorldXmm, pose.WorldZmm) * .001f;
            var native = new Vector2(Game.PlayerXmm, Game.PlayerZmm) * .001f;
            Assert.Greater(Vector2.Distance(expected, native), 1f);
            var audio = runtime.GetComponentInChildren<AshenAtmosphere>();
            Assert.IsNotNull(audio);
            Assert.IsTrue(audio.HasMedia, "Requires the actual private atmosphere sounds");
            var effects = audio.GetComponentsInChildren<AudioSource>(true)
                .Where(a => a.name.StartsWith("World effect ")).ToArray();
            Assert.AreEqual(AshenAtmosphere.EffectVoices, effects.Length);
            // Same accepted-contact presentation fixture as the particle regression; the actual
            // preloaded audio clip and AudioSource must use the visible world position.
            var effectIndex = typeof(AshenAtmosphere).GetField("_effectIndex", Hidden);
            int before = (int)effectIndex.GetValue(audio);
            audio.Impact(new SkillResult{Activated=true,Hits=1}, Game);
            int after = (int)effectIndex.GetValue(audio);
            Assert.AreNotEqual(before, after, "The contact must allocate an actual audio voice");
            var source = effects.Single(a => a.name == "World effect " +
                ((after + AshenAtmosphere.EffectVoices - 1) % AshenAtmosphere.EffectVoices));
            Assert.IsNotNull(source.clip, "The actual contact sound must be loaded");
            Assert.Less(Vector2.Distance(expected, new Vector2(source.transform.position.x,
                source.transform.position.z)), .01f, "New spatial voice must be projected, not left at native coordinates");
            Assert.Greater(source.spatialBlend, 0f);
            Assert.Greater(source.maxDistance, 1f);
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

        // Highest actual triangle at (x,z), excluding degenerate vertical faces.
        // Overlapping faces are intentional at the join between paving stones.
        static float StoneHeight878(Vector3[] vertices, int[] indices, float x, float z)
        {
            float highest = float.NegativeInfinity;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = vertices[indices[i]];
                var b = vertices[indices[i + 1]];
                var c = vertices[indices[i + 2]];
                float abX = b.x - a.x, abZ = b.z - a.z, acX = c.x - a.x, acZ = c.z - a.z;
                float det = abX * acZ - abZ * acX;
                if (System.Math.Abs(det) < 1e-10f) continue;
                float u = ((x - a.x) * acZ - (z - a.z) * acX) / det;
                float v = (abX * (z - a.z) - abZ * (x - a.x)) / det;
                if (u < -.00001f || v < -.00001f || u + v > 1.00001f) continue;
                highest = System.Math.Max(highest, a.y + u * (b.y - a.y) + v * (c.y - a.y));
            }
            return highest;
        }

        // Dedicated contact diagnostic, not a frame-time benchmark. Use the
        // actual camera output before the HUD can hide a blank world frame.
        static int GateWorldRange878(RenderTexture target, Texture2D patch)
        {
            var active = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                patch.ReadPixels(new Rect((target.width - patch.width) / 2,
                    (target.height - patch.height) / 2, patch.width, patch.height), 0, 0, false);
                var pixels = patch.GetRawTextureData<Color32>();
                int lo = 765, hi = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 c = pixels[i];
                    int light = c.r + c.g + c.b;
                    lo = System.Math.Min(lo, light);
                    hi = System.Math.Max(hi, light);
                }
                return hi - lo;
            }
            finally { RenderTexture.active = active; }
        }

        static string GateScene878(Scene scene) =>
            $"handle={(ulong)scene.handle.GetRawData()} path='{scene.path}' name='{scene.name}'";

        // Do not collapse the two real meshes into a single renderer AABB.
        // Art which moves, unloads or loses its original mesh invalidates the sample.
        sealed class PilgrimStone878
        {
            readonly MeshRenderer face;
            readonly MeshFilter filter;
            readonly Mesh mesh;
            readonly Vector3[] vertices;
            readonly int[] indices;
            readonly Matrix4x4 projection;

            internal PilgrimStone878(MeshRenderer face)
            {
                this.face = face;
                filter = face.GetComponent<MeshFilter>();
                Assert.IsNotNull(filter);
                mesh = filter.sharedMesh;
                Assert.IsNotNull(mesh);
                Assert.IsTrue(mesh.isReadable, "Gate support mesh unavailable to the native test");
                projection = face.transform.localToWorldMatrix;
                vertices = mesh.vertices;
                indices = mesh.triangles;
                for (int i = 0; i < vertices.Length; i++)
                    vertices[i] = projection.MultiplyPoint3x4(vertices[i]);
            }

            internal float At(Camera camera, Vector3 feet)
            {
                if (!face.isVisible || (camera.cullingMask & (1 << face.gameObject.layer)) == 0)
                    return float.NegativeInfinity;
                var box = face.bounds;
                if (feet.x < box.min.x - .0001f || feet.x > box.max.x + .0001f ||
                    feet.z < box.min.z - .0001f || feet.z > box.max.z + .0001f)
                    return float.NegativeInfinity;
                Assert.AreSame(mesh, filter.sharedMesh);
                Assert.AreEqual(projection, face.transform.localToWorldMatrix);
                return StoneHeight878(vertices, indices, feet.x, feet.z);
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
            // A fresh copy can have the very same mesh and position. Keep
            // the opened southern leaf and its renderer across both walks.
            MeshFilter SouthLeaf()
            {
                var leaf = village.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>())
                    .Single(t => t.name == "SouthWallPanel_5" && t.parent != null && t.parent.name == "SouthWall");
                return leaf.GetComponentsInChildren<MeshFilter>().Single(f => f.sharedMesh != null);
            }
            var panel = SouthLeaf();
            Assert.IsNotNull(panel);
            var landmarks = new[] { towerBody, storehouse, panel };
            var landmarkNames = new[] { "the bell tower", "the village storehouse", "the opened southern palisade" };
            var placements = landmarks.Select(f => f.transform.localToWorldMatrix).ToArray();
            // Follow the five original meshes between the paving and the court.
            // A newly instantiated copy with the same bounds is a discontinuity.
            MeshFilter[] CourtBend()
            {
                var all = village.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>()).ToArray();
                var names = new[] { "Gelaende_Glockenhof", "Pilgerweg_Kurve", "Pilgerweg_Gerade",
                    "Pilgerweg_Halbstueck", "Pilgerweg_Abzweig" };
                return names.Select(name => all.Where(t => t.name == name)
                    .SelectMany(t => t.GetComponentsInChildren<MeshFilter>())
                    .Where(f => f.sharedMesh != null && f.TryGetComponent(out MeshRenderer r) && r.enabled &&
                        !r.forceRenderingOff).Distinct().Single()).ToArray();
            }
            var bend = CourtBend();
            var bendMeshes = bend.Select(f => f.sharedMesh).ToArray();
            var bendPose = bend.Select(f => f.transform.localToWorldMatrix).ToArray();
            int near = 0, far = 0, missing = 0;
            float bendGap = 0f;
            int coldGround = 0, collisionSamples = 0;
            int unsupported = 0, blank = 0, inspected = 0;
            float maxGap = 0f;
            string expectedPath = village.path;
            var expectedHandle = village.handle.GetRawData();
            TestContext.WriteLine("GATE878 START " + GateScene878(village));
            var supports = faces.SelectMany(group => group)
                .Where(renderer => renderer.name != "Pilgerweg_Unterbau")
                .Select(renderer => new PilgrimStone878(renderer)).ToArray();
            Texture2D patch = null;
            int sceneEvents = 0, frames = 0, grounded = 0;
            int lastFrame = -1;
            var prior = OpenWorldPilotProjection.Capture(Game);
            System.Exception fault = null;
            void Loaded(Scene s, LoadSceneMode mode) { sceneEvents++; TestContext.WriteLine($"GATE878 LOAD {mode} " + GateScene878(s)); }
            void Unloaded(Scene s) { sceneEvents++; TestContext.WriteLine("GATE878 UNLOAD " + GateScene878(s)); }
            void Changed(Scene from, Scene to) { sceneEvents++; TestContext.WriteLine("GATE878 ACTIVE " + GateScene878(from) + " to " + GateScene878(to)); }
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
                    Assert.AreEqual(expectedPath, actual.gameObject.scene.path);
                    Assert.AreEqual(expectedHandle, actual.gameObject.scene.handle.GetRawData());
                    Assert.AreEqual(expectedHandle, SceneManager.GetActiveScene().handle.GetRawData());
                    Assert.AreSame(target, actual.targetTexture);
                    Assert.IsTrue(target.IsCreated());
                    int lightRange = GateWorldRange878(target, patch);
                    if (lightRange < 3) blank++;
                    inspected++;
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
                            "The crossing replaced " + landmarkNames[i]);
                        Assert.AreEqual(placements[i], landmark.transform.localToWorldMatrix, "The landmark moved");
                    }
                    for (int i = 0; i < bend.Length; i++)
                    {
                        var f = bend[i];
                        Assert.IsTrue(f != null && f.gameObject.activeInHierarchy && f.gameObject.scene == village &&
                            f.TryGetComponent(out MeshRenderer ground) && ground.enabled && !ground.forceRenderingOff,
                            "The gate rebuilt court ground " + i);
                        Assert.AreSame(bendMeshes[i], f.sharedMesh);
                        Assert.AreEqual(bendPose[i], f.transform.localToWorldMatrix, "Court ground jumped " + i);
                    }
                    // This fixture advances one full tick per game camera frame.
                    // At that tick boundary, interpolation displays the start of
                    // the interval. Use the actual preceding observed Core point.
                    var start = new Vector3(prior.WorldXmm, prior.WorldYmm, prior.WorldZmm) * .001f;
                    prior = pose;
                    var foot = new Vector3(pose.WorldXmm, pose.WorldYmm, pose.WorldZmm) * .001f;
                    var soles = hero.position - Vector3.up * 1.05f;
                    if (soles.z < OpenWorldPilotPilgrimWalk.CourtEdgeZmm * .001f - .5f)
                    {
                        if (pose.Location == OpenWorldPilotProjection.Space.Village) near++;
                        if (pose.Location == OpenWorldPilotProjection.Space.BellCourt) far++;
                        if (!Physics.Raycast(soles + Vector3.up * .25f, Vector3.down, out var floor,
                                .5f, 1 << 29, QueryTriggerInteraction.Ignore) || floor.normal.y <= 0f ||
                            !(floor.collider is MeshCollider actualFloor) || actualFloor.gameObject.scene != village ||
                            !bend.Any(f => f.sharedMesh == actualFloor.sharedMesh &&
                                Vector3.Distance(f.transform.position, actualFloor.transform.position) < .001f))
                            missing++;
                        else bendGap = Mathf.Max(bendGap, Mathf.Abs(soles.y - floor.point.y));
                    }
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
                        var feet = hero.position - Vector3.up * 1.05f;
                        float top = float.NegativeInfinity;
                        foreach (var support in supports)
                            top = Mathf.Max(top, support.At(actual, feet));
                        float gap = feet.y - top;
                        if (!float.IsFinite(top) || Mathf.Abs(gap) > .075f) unsupported++;
                        maxGap = Mathf.Max(maxGap, Mathf.Abs(gap));
                        // Read the same collision layer as the existing outdoor surfaces.
                        // A nearby backdrop or another road does not count as this path.
                        bool hit = Physics.Raycast(feet + Vector3.up * .25f, Vector3.down,
                            out var contact, .5f, 1 << 29, QueryTriggerInteraction.Ignore);
                        float separation = hit ? feet.y - contact.point.y : float.PositiveInfinity;
                        bool pavement = hit && contact.normal.y > 0f && contact.collider.gameObject.scene == village &&
                            paving.Any(part => contact.transform == part || contact.transform.IsChildOf(part));
                        if (!pavement || Mathf.Abs(separation) > .075f) coldGround++;
                        collisionSamples++;
                        TestContext.WriteLine($"GATE878 PHYS {lastFrame} foot={feet:F4} surface={top:F4} " +
                            $"delta={gap:F4} hit={hit} path={pavement} offset={separation:F4}");
                        float phase = Read<float>("_accumulator") / (ArenaSimulation.TickMs * .001f);
                        Assert.AreEqual(.1f, Time.captureDeltaTime, .00001f);
                        Assert.AreEqual(0f, phase, .001f, "Sample must be on a simulation boundary");
                        var raw = new Vector2(foot.x - feet.x, foot.z - feet.z);
                        TestContext.WriteLine($"GATE878 PHASE {lastFrame} tick={Game.CurrentTick} alpha={phase:F6} raw={raw.magnitude:F4} start={start:F4}");
                        Assert.LessOrEqual(raw.magnitude, stride * .001f + .001f, "Never trail by more than one step");
                        Assert.AreEqual(foot.y, feet.y, .025f, "Height against current Core");
                        Assert.LessOrEqual(Vector3.Distance(start, feet), .003f, "Displayed tick start");
                        foot = start;
                        Assert.AreEqual(foot.x, feet.x, .12f, "Projected pilgrim X");
                        Assert.AreEqual(foot.z, feet.z, .12f, "Projected pilgrim Z");
                        Assert.AreEqual(foot.y, feet.y, .025f, "Projected pilgrim Y");
                        TestContext.WriteLine($"GATE878 CONTACT {lastFrame} foot={feet:F4} top={top:F4} gap={gap:F4}");
                    }
                    TestContext.WriteLine($"PILGRIM_FRAME {lastFrame} tick={Game.CurrentTick} scene={village.handle} " +
                        $"poseMm={pose.WorldXmm},{pose.WorldYmm},{pose.WorldZmm} hero={hero.position:F3} " +
                        $"eye={camera.transform.position:F3} rotation={camera.transform.rotation:F4} paving={onPaving} range={lightRange} {GateScene878(actual.gameObject.scene)}");
                    frames++;
                }
                catch (System.Exception e) { fault = e; }
            }
            var player = new JourneyPlayer(() => runtime, 240);
            try
            {
                patch = new Texture2D(192, 112, TextureFormat.RGBA32, false);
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
                Assert.AreSame(panel, SouthLeaf(), "The court must keep a single copy of the open leaf");
                CollectionAssert.AreEqual(bend, CourtBend(), "Missing or duplicated court ground at arrival");
                yield return player.Travel("Aschengrenze", CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2);
                yield return player.Frame();
                if (fault != null) throw fault;
                Assert.AreSame(panel, SouthLeaf(), "The village must reclaim the same palisade");
                Assert.IsTrue(Game.IsVillage);
                Assert.Zero(sceneEvents);
                Assert.Zero(player.Deaths);
                Assert.Zero(phone.TapCount + player.Phone.TapCount);
                Assert.Greater(frames, 20);
                Assert.Greater(grounded, 10);
                TestContext.WriteLine($"GATE878 END {GateScene878(village)} frames={frames} " +
                    $"blank={blank} outside={unsupported}/{grounded} maxGap={maxGap:F4}");
                Assert.AreEqual(frames, inspected);
                Assert.Zero(blank, "Blank game camera before HUD composition");
                TestContext.WriteLine($"GATE878 COLLISION unsupported={coldGround}/{collisionSamples}");
                CollectionAssert.AreEqual(bend, CourtBend(), "Missing or duplicated court ground on return");
                TestContext.WriteLine($"BEND878 village={near} court={far} missed={missing} gap={bendGap:F4}");
                Assert.IsTrue(near > 0 && far > 0, "Measure both sides of the physical bend");
                Assert.Zero(missing, "Every sampled step must meet the real imported court mesh");
                Assert.LessOrEqual(bendGap, .075f, "Foot contact through the bend");
                Assert.AreEqual(grounded, collisionSamples);
                Assert.Zero(unsupported, "Actual paving must meet the feet within 75 mm in both directions");
                Assert.Zero(coldGround, "The walking surface must be physically present on both crossings");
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
                if (patch != null) Object.Destroy(patch);
            }
        }
    }
}
#endif
