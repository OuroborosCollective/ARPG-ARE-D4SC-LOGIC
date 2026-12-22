#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class HauntedMansionRouteTests
    {
        private const int SkullFordRoadTicks = 702;
        private const long SkullFordX = 205603, SkullFordRoadZ = 534240, SkullFordZ = 509440;
        private const string SkullFordPrefab = "ARE/Visuals/SkullBearer";
        private const string SkullFordHost = "Wildwood · Schädelträger";

        [UnityTest, Timeout(900000)]
        public IEnumerator WildwoodFordSkullBearerFullHealthBattlePaysOnceAndRestoresWithoutFallback()
        {
            // A public runner without the real Wildwood exits through RequireProvisionedMansion.
            // In the licensed native checkout a missing or rejected Skull prefab is a real test failure.
            var prefab = Resources.Load<GameObject>(SkullFordPrefab);
            Assert.IsNotNull(prefab, "The accepted native checkout needs the reviewed SkullBearer prefab.");
            var prefabMeshes = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Select(skin => skin.sharedMesh).Where(mesh => mesh).ToArray();
            Assert.IsNotEmpty(prefabMeshes, "The Skull source prefab needs a real skinned mesh.");

            yield return FollowHouseRoad();
            var skull = ResourceLandExpedition.SkullBearer;
            int id = Enumerable.Range(0, Land.EncounterCount).Single(i => ReferenceEquals(Land.EncounterAt(i), skull));
            Assert.AreEqual(7, id, "The historical watch and the mansion boss keep their slots.");
            Assert.AreSame(ResourceLandExpedition.NightScribe, Land.EncounterAt(6));
            Assert.AreEqual(SkullFordX, skull.HomeX);
            Assert.AreEqual(SkullFordZ, skull.HomeZ);
            var atmosphere = Field<AshenAtmosphere>("_atmosphere");
            var grove = HouseAudio("_musicA");
            var wind = HouseAudio("_ambience");
            var groveClip = grove.clip;
            var windClip = wind.clip;
            Assert.IsNotNull(groveClip);
            Assert.IsNotNull(windClip);
            int npcLines = atmosphere.SpeechCount, figureLines = atmosphere.CharacterLinesStarted;

            int walked = 0;
            foreach (string run in WalkToMansion.Split(' '))
            {
                long dx = run[0] == 'E' ? 10000 : run[0] == 'W' ? -10000 : 0;
                long dz = run[0] == 'N' ? 10000 : run[0] == 'S' ? -10000 : 0;
                int count = int.Parse(run.Substring(1), System.Globalization.CultureInfo.InvariantCulture);
                for (int i = 0; i < count && walked < SkullFordRoadTicks; i++)
                {
                    long x = Land.Xmm, z = Land.Zmm;
                    StepLand(dx, dz);
                    Assert.AreEqual(x + dx * 620 / 10000, Land.Xmm, "Main path X");
                    Assert.AreEqual(z + dz * 620 / 10000, Land.Zmm, "Main path Z");
                    Assert.AreNotEqual(id, Land.ActiveEncounterIndex, "The optional enemy never auto-aggros the mandatory paving.");
                    if (++walked % 40 == 0) yield return null;
                }
                if (walked == SkullFordRoadTicks) break;
            }
            Assert.AreEqual(SkullFordRoadTicks, walked);
            Assert.AreEqual(SkullFordX, Land.Xmm);
            Assert.AreEqual(SkullFordRoadZ, Land.Zmm);
            Assert.AreEqual(skull.MaxHealth, Land.EncounterHealth(id));

            var profile = _runtime.Simulation.Progression;
            var xp = profile.TotalExperience;
            var kills = profile.LifetimeKills;
            var coins = profile.Social.Coins;
            Assert.IsFalse(profile.SkullBearerDefeated);
            for (int step = 0; step < 40; step++)
            {
                StepLand(0, -10000);
                Assert.AreEqual(SkullFordX, Land.Xmm, "Ford approach X");
                Assert.AreEqual(SkullFordRoadZ - (step + 1) * 620L, Land.Zmm, "Ford approach Z");
            }
            Assert.AreEqual(SkullFordZ, Land.Zmm);
            Assert.AreEqual(27043, Land.Ymm);
            Assert.IsFalse(Land.InMansion);
            Assert.AreEqual(id, Land.ActiveEncounterIndex, "The real forty-step detour wakes the actual SkullBearer.");
            Assert.AreEqual(skull.MaxHealth, Land.EncounterHealth(id), "Fight starts at full health; no hidden damage or forced target.");
            Assert.AreEqual(kills, profile.LifetimeKills);

            var actor = GameObject.Find(SkullFordHost);
            Assert.IsNotNull(actor, "The spawned encounter has its own live projection.");
            var art = actor.transform.Find("Art_" + prefab.name);
            Assert.IsNotNull(art, "The actual SKU prefab is bound, not Enemy2 art or the capsule fallback.");
            Assert.IsTrue(art.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(skin =>
                skin.enabled && skin.gameObject.activeInHierarchy && skin.sharedMesh && prefabMeshes.Contains(skin.sharedMesh) &&
                skin.bones.Length > 0 && skin.sharedMaterials.All(material => material && material.shader &&
                    material.shader.name != "Hidden/InternalErrorShader")), "The exact reviewed source mesh is live, skinned and has renderable materials.");
            Assert.IsFalse(art.GetComponentsInChildren<Collider>(true).Any(collider => collider.enabled), "Imported art has no movement authority.");
            int attack = Animator.StringToHash("Attack");
            var rig = art.GetComponentsInChildren<Animator>(true).FirstOrDefault(candidate =>
                candidate.enabled && candidate.isHuman && candidate.avatar && candidate.avatar.isValid &&
                !candidate.applyRootMotion && PassiveArtVisuals.HasPlayableClip(candidate.runtimeAnimatorController) &&
                candidate.HasState(0, attack));
            Assert.IsNotNull(rig, "The exact prefab has a playable humanoid combat rig, including Attack.");

            var strike = typeof(ArenaRuntime).GetMethod("QueueWildwoodStrike", Hidden);
            Assert.IsNotNull(strike);
            int back = 0, hits = 0, warnings = 0, routedDistance = 6500;
            bool warned = false, spentRecovery = Land.EncounterWindup == 0;
            for (int tick = 0; tick < 2400 && Land.EncounterHealth(id) > 0; tick++)
            {
                bool warning = Land.EncounterWindup > 0;
                if (warning && !warned)
                {
                    warnings++;
                    if (warnings == 1)
                    {
                        var ring = Field<LineRenderer>("_wildwoodWarning");
                        Assert.IsTrue(ring && ring.enabled && ring.loop, "The live telegraph is rendered around the encounter.");
                        // Evaluate the Animator's already queued crossfade. Do not select or play a state from the test.
                        rig.Update(.06f);
                        Assert.IsTrue(rig.GetCurrentAnimatorStateInfo(0).shortNameHash == attack ||
                            (rig.IsInTransition(0) && rig.GetNextAnimatorStateInfo(0).shortNameHash == attack),
                            "The real telegraph drives the reviewed Skull rig into Attack.");
                    }
                }
                if (!warning && warned) spentRecovery = false;
                warned = warning;
                Assert.AreEqual(id, Land.ActiveEncounterIndex, "The actor stays in its own fight on the branch.");
                int before = Land.EncounterHealth(id);
                long z = Land.Zmm;
                if (warning && back < 4)
                {
                    StepLand(0, 10000);
                    if (Land.Zmm > z) back++;
                }
                else if (!warning && back > 0)
                {
                    StepLand(0, -10000);
                    if (Land.Zmm < z) back--;
                }
                else
                {
                    long dx = Land.EncounterX(id) - Land.Xmm, dz = Land.EncounterZ(id) - Land.Zmm;
                    long reach = _runtime.Simulation.AttackRange(0);
                    if (!warning && !spentRecovery && dx * dx + dz * dz <= reach * reach)
                        spentRecovery = (bool)strike.Invoke(_runtime, null);
                    StepLand(0, 0);
                }
                if (Land.EncounterHealth(id) < before) hits++;
                Assert.That(System.Math.Abs(Land.Zmm - SkullFordZ), Is.LessThan(routedDistance),
                    $"A defeat cannot silently send the player to the Wildwood gate (tick {tick}, hits {hits}).");
                if (tick % 40 == 39) yield return null;
            }
            Assert.That(hits, Is.GreaterThan(1));
            Assert.That(warnings, Is.GreaterThan(0));
            Assert.AreEqual(0, Land.EncounterHealth(id), "The bounded real-input replay defeats the full-health enemy.");
            Assert.IsTrue(profile.SkullBearerDefeated);
            Assert.AreEqual(kills + 1, profile.LifetimeKills);
            Assert.AreEqual(xp + skull.Experience, profile.TotalExperience);
            Assert.AreEqual(coins + skull.Coins, profile.Social.Coins);
            Assert.AreEqual(0, Land.MansionGuestCount, "The ford rewards never touch the mansion ledger.");
            Assert.That(Field<string>("_wildwoodNotice"), Does.Contain(skull.Name + " besiegt"));
            Assert.AreSame(grove, HouseAudio("_musicA"));
            Assert.AreSame(groveClip, grove.clip);
            Assert.AreSame(wind, HouseAudio("_ambience"));
            Assert.AreSame(windClip, wind.clip);
            Assert.AreEqual(npcLines, atmosphere.SpeechCount, "The ford cannot trigger unrelated NPC dialogue.");
            Assert.AreEqual(figureLines, atmosphere.CharacterLinesStarted, "This unvoiced encounter cannot trigger unrelated figure dialogue.");

            string won = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(won, out var saved) && saved.SkullBearerDefeated,
                "The natural combat reward persists in the actual runtime's checkpoint.");
            Assert.AreEqual(kills + 1, saved.LifetimeKills);
            Assert.AreEqual(xp + skull.Experience, saved.TotalExperience);
            Assert.AreEqual(coins + skull.Coins, saved.Social.Coins);
            yield return ShutDown();
            Boot(); yield return WaitForZone();
            Assert.IsTrue(_runtime.Simulation.Progression.SkullBearerDefeated);
            Assert.AreEqual(0, Land.EncounterHealth(id));
            Assert.IsNull(GameObject.Find(SkullFordHost), "The defeated private actor cannot reappear after cold load.");
            for (int i = 0; i < 6; i++) StepLand(0, 10000);
            for (int i = 0; i < 6; i++) StepLand(0, -10000);
            Assert.AreNotEqual(id, Land.ActiveEncounterIndex);
            Assert.IsFalse((bool)strike.Invoke(_runtime, null));
            Assert.AreEqual(kills + 1, _runtime.Simulation.Progression.LifetimeKills);
            Assert.AreEqual(xp + skull.Experience, _runtime.Simulation.Progression.TotalExperience);
            Assert.AreEqual(coins + skull.Coins, _runtime.Simulation.Progression.Social.Coins);
            Debug.Log($"SKULL_FORD_NATIVE max={skull.MaxHealth} hits={hits} warnings={warnings} coins={skull.Coins} xp={skull.Experience}");
        }
    }
}
#endif
