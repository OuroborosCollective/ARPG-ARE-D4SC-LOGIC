using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest, Timeout(360000)]
        public IEnumerator MillSprayStaysAtWheelWhenHeroWalksToBeds()
        {
            EnterVillageAfterScene();
            StandNearWorldNpc(Game.Npcs.Find(n => n.Id == 0));
            Assert.IsTrue(Game.ActOnHunger(HungerAction.HearIlyan).Accepted);
            MoveStory(0, ArenaSimulation.PassageZmm); TravelStory();
            MoveStory(ArenaSimulation.AshRoadBandageXmm, ArenaSimulation.AshRoadBandageZmm - 1300);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectTrail).Accepted);
            MoveStory(0, ArenaSimulation.PassageZmm); TravelStory();
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            var atmosphere = _runtime.GetComponentInChildren<AshenAtmosphere>();
            var spray = (ParticleSystem)typeof(AshenAtmosphere).GetField("_dust", Flags).GetValue(atmosphere);
            var wheel = Find("OldMill_Wheel").transform;
            var source = new Vector3(wheel.position.x, 0.18f, wheel.position.z);
            Assert.That(Vector3.Distance(spray.transform.position, source), Is.LessThan(.05f));
            Assert.That(spray.shape.scale.x, Is.LessThanOrEqualTo(1.2f));
            Assert.That(spray.shape.scale.z, Is.LessThanOrEqualTo(2f));
            Assert.AreEqual(ParticleSystemSimulationSpace.World, spray.main.simulationSpace);
            var pool = Find("Mill_Tailrace").GetComponent<Renderer>().sharedMaterial;
            Assert.IsTrue(pool.shader.isSupported);
            Assert.AreEqual("AshenCrypt/LastLights", pool.shader.name);
            var waves = Resources.Load<Texture2D>("ARE/LastLights/Ripples");
            if (waves != null) Assert.AreSame(waves, pool.mainTexture);
            var leaves = Resources.Load<Texture2D>("ARE/LastLights/Ivy");
            if (leaves != null) Assert.AreSame(leaves, Find("Mill_Ivy").GetComponent<Renderer>().sharedMaterial.mainTexture);
            Assert.IsTrue(spray.velocityOverLifetime.enabled);
            Assert.Greater(spray.velocityOverLifetime.y.constant, 0f);
            var stream = (AudioSource)typeof(AshenAtmosphere).GetField("_water", Flags).GetValue(atmosphere);
            Assert.That(Vector3.Distance(stream.transform.position, source), Is.LessThan(1.05f));
            var ash = (ParticleSystem)typeof(AshenAtmosphere).GetField("_ash", Flags).GetValue(atmosphere);
            var hero = Find("Wanderer").transform;
            Assert.Less(Vector3.Distance(ash.transform.position, hero.position + Vector3.up * atmosphere.AshEmitterHeight), .1f);
            var refuge = Find("OldMill_Refuge").GetComponent<RefugeScenery>();
            var rays = Find("Mill_Moonlight");
            var ivyHost = refuge.transform.Find("Mill_Ivy");
            var bakedIvy = ivyHost.Find("Art_MillIvyArch");
            bool requireFieldDressing = System.Environment.GetEnvironmentVariable("ARE_REQUIRE_FIELD_DRESSING") == "1";
            if (requireFieldDressing || Resources.Load<GameObject>("ARE/Visuals/MillIvyArch") != null)
                Assert.IsNotNull(bakedIvy, "The reviewed Ivy Studio crop must pass the passive visual and budget gates.");
            var eye = wheel.position + new Vector3(-5.4f, 1.15f, -2f);
            try
            {
                refuge.SetReducedEffects(false);
                Assert.IsTrue(rays.activeInHierarchy);
                if (bakedIvy != null)
                {
                    Assert.IsTrue(bakedIvy.gameObject.activeInHierarchy);
                    Assert.IsFalse(ivyHost.GetComponent<MeshRenderer>().enabled, "No overdraw from stacking both ivy representations.");
                    Assert.IsEmpty(bakedIvy.GetComponentsInChildren<Collider>(true));
                    var renderers = bakedIvy.GetComponentsInChildren<MeshRenderer>();
                    Assert.That(renderers.Length, Is.InRange(1, 2));
                    var bounds = renderers[0].bounds;
                    long indices = 0;
                    foreach (var renderer in renderers)
                    {
                        Assert.IsTrue(renderer.sharedMaterial.shader.isSupported);
                        Assert.AreNotEqual("Hidden/InternalErrorShader", renderer.sharedMaterial.shader.name);
                        indices += renderer.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0);
                        bounds.Encapsulate(renderer.bounds);
                    }
                    Assert.That(indices, Is.InRange(3L, 2160L));
                    Assert.That(bounds.size.x, Is.LessThan(.32f), "Only a shallow accent against the west wall.");
                    Assert.That(bounds.size.y, Is.InRange(1.7f, 3f));
                    Assert.That(bounds.size.z, Is.InRange(.75f, 1.65f));
                    yield return Capture("mill-ivy-arch.png", overridePosition: eye, overrideFocus: bounds.center);
                }
                yield return Capture("wheel.png", overridePosition: eye, overrideFocus: wheel.position);
                refuge.SetReducedEffects(true);
                Assert.IsFalse(rays.activeInHierarchy);
                if (bakedIvy != null)
                {
                    Assert.IsFalse(bakedIvy.gameObject.activeInHierarchy);
                    Assert.IsTrue(ivyHost.GetComponent<MeshRenderer>().enabled, "Reduced effects keep the old wall strip.");
                    yield return Capture("mill-ivy-reduced.png", overridePosition: eye, overrideFocus: ivyHost.GetComponent<MeshRenderer>().bounds.center);
                }
                yield return Capture("wheel-reduced.png", overridePosition: eye, overrideFocus: wheel.position);
                yield return Capture("shelter.png", refugeDetail: true);
            }
            finally { refuge.SetReducedEffects(atmosphere.ReducedEffects); }
            var startRotation = wheel.rotation;
            var unchanged = Game.ComputeWorldHash();
            yield return new WaitForSeconds(.20f);
            if (wheel.Find("Art_OldMillWaterwheel") != null)
                Assert.Greater(Quaternion.Angle(startRotation, wheel.rotation), .5f, "The grounded wheel turns");
            Assert.AreEqual(unchanged, Game.ComputeWorldHash());
            MoveStory(0, -2000); MoveStory(-4000, -2000);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.InspectShelter).Accepted);
            MoveStory(0, -2000); MoveStory(0, 5000); MoveStory(-4000, 5000);
            CallWorldInteraction("UpdatePresentation", 1f);
            var before = Game.ComputeWorldHash();
            yield return null;
            Assert.That(Vector3.Distance(spray.transform.position, source), Is.LessThan(.05f));
            Assert.IsNotNull(Find("Mill_Tailrace"));
            Assert.IsNotNull(Find("Mill_Ivy"));
            Assert.AreEqual(before, Game.ComputeWorldHash());
            MoveStory(0, 5000); MoveStory(0, ArenaSimulation.ReturnPassageZmm); TravelStory();
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            Assert.AreEqual(3, Game.Progression.EntryAct);
            Assert.That(spray.shape.scale.x, Is.EqualTo(18f));
            Assert.IsFalse(spray.velocityOverLifetime.enabled, "Road mist no longer sprays upward");
            Assert.That(spray.main.startLifetime.constant, Is.EqualTo(10f));
            Assert.IsNull(Find("Mill_Tailrace"));
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator LastLightVillageAndHunterOwnOneGroundedRigEach()
        {
            EnterVillageAfterScene();
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            yield return null;
            void CheckFigure(string host, string key)
            {
                var actor = Find(host);
                Assert.IsNotNull(actor, host);
                var art = Resources.Load<GameObject>("ARE/Visuals/" + key);
                var rigs = actor.GetComponentsInChildren<Animator>();
                Assert.LessOrEqual(rigs.Length, 1, host);
                if (art)
                {
                    Assert.IsNotNull(actor.transform.Find("Art_" + key), key);
                    Assert.IsTrue(rigs.Single().isHuman);
                    Assert.IsFalse(rigs.Single().applyRootMotion);
                    Assert.IsNotNull(rigs[0].GetBoneTransform(HumanBodyBones.LeftHand));
                    Assert.IsTrue(actor.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r => r.enabled &&
                        r.sharedMesh.GetBlendShapeIndex("Expression_Eyes_UpperClosed_L") >= 0));
                }
                Assert.IsNotNull(actor.GetComponent("LastLightPose"), host);
            }
            CheckFigure("ARE_NPC_0", "LightsIlyan");
            CheckFigure("ARE_NPC_1", "LightsMara");
            CheckFigure("ARE_NPC_2", "LightsDorn");
            foreach (string id in new[] { "0", "1", "2" })
            {
                var person = Find("ARE_NPC_" + id).transform;
                yield return Capture("camp-" + id + ".png", overridePosition: person.position + person.forward * 3.2f + Vector3.up * .32f,
                    overrideFocus: person.position + Vector3.up * .18f);
            }
            var ilyan = Game.Npcs.Find(n => n.Id == 0);
            StandNearWorldNpc(ilyan);
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            var pose = Find("ARE_NPC_0").GetComponent<LastLightPose>();
            float Inclination() => (float)typeof(LastLightPose).GetField("_lean", Flags).GetValue(pose);
            float tired = Inclination();
            Assert.IsTrue(Game.InteractNpc(0, NpcAction.Help).Accepted);
            yield return null;
            yield return null;
            if (pose.enabled) Assert.Less(Inclination(), tired, "Food and help let Ilyan straighten");
            for (int tick = 0; tick < 10 && ilyan.InteractionCooldownTicks > 0; tick++) TickOnce();
            Assert.AreEqual(0, ilyan.InteractionCooldownTicks);
            StandNearWorldNpc(ilyan);
            Assert.IsTrue(Game.ActOnHunger(HungerAction.HearIlyan).Accepted);
            MoveStory(0, ArenaSimulation.PassageZmm); TravelStory();
            Camera.main.GetComponent<ArenaCameraRig>().SnapToTarget();
            Assert.AreEqual(3, Game.Progression.EntryAct);
            // EnterVillageAfterScene pauses Update. Run its separate road step in frame order.
            CallWorldInteraction("UpdateRoadPresentation");
            CallWorldInteraction("UpdatePresentation", 1f);
            yield return null;
            CheckFigure("ARE_Road_Hunter", "LightsHunter");
            var hunter = Find("ARE_Road_Hunter").transform;
            if (hunter.Find("Art_LightsHunter"))
            {
                var shoulder = hunter.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "Armor_Shoulder_R");
                Assert.IsFalse(shoulder.enabled);
            }
            yield return Capture("road-archer.png", overridePosition: hunter.position + hunter.forward * 3.4f + Vector3.up * .35f,
                overrideFocus: hunter.position);
        }
    }
}
