using System.Collections;
using System.Collections.Generic;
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
        [UnityTest]
        public IEnumerator CinemaStrikeFollowsTargetAndClearsTrail()
        {
            UseFrameClock(1f / 30f);
            var victim = Game.Monsters.Find(m => !m.IsDead);
            foreach (var m in Game.Monsters)
            {
                m.AttackCooldownTicks = 10000;
                m.Xmm = m.PreviousXmm = Game.PlayerXmm + (m == victim ? 1250 : 24000);
                m.Zmm = m.PreviousZmm = Game.PlayerZmm;
            }
            victim.Health = victim.MaxHealth = 50000;
            var target = ((Dictionary<int, Transform>)typeof(ArenaRuntime).GetField("_monsterVisuals", Flags).GetValue(_runtime))[victim.Id];
            yield return null;
            var hero = Find("Wanderer");
            int health = victim.Health;
            bool arc = false, impact = false;
            typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { ArenaHudControl.Skill0 });
            for (int i = 0; i < 38; i++)
            {
                yield return null;
                var trail = hero.GetComponentsInChildren<TrailRenderer>(true).FirstOrDefault(t => t.name == "Ashen weapon arc");
                if (trail != null && trail.emitting && trail.positionCount >= 2)
                {
                    Assert.That(Game.ActionKind, Is.EqualTo(CombatActionKind.Strike));
                    Assert.That(trail.sharedMaterial.shader.isSupported, Is.True);
                    arc = true;
                }
                var plume = GameObject.Find("Ashen impact Ash");
                if (victim.Health == health)
                {
                    Assert.IsTrue(plume == null || !plume.GetComponent<ParticleSystem>().IsAlive());
                    continue;
                }
                if (!impact && plume != null && plume.GetComponent<ParticleSystem>().particleCount > 0)
                {
                    var p = plume.transform.position;
                    Assert.Less(Vector3.Distance(p, target.position), Vector3.Distance(p, hero.transform.position));
                    Assert.IsTrue(Camera.main.GetComponent<ArenaCameraRig>().Shaking);
                    Debug.Log("CINEMA target " + target.position + " hit " + p + " age " + Game.ActionTick);
                    impact = true;
                    if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ARE_ENTRY_EVIDENCE_DIR")))
                        yield return Capture("cinema-strike.png",true);
                }
            }
            Assert.Less(victim.Health, health);
            Assert.IsTrue(impact, "No ash at confirmed ghoul strike");
            Assert.IsTrue(arc, "No moving sword trail");
            Assert.IsFalse(hero.GetComponentsInChildren<TrailRenderer>(true).Any(t => t.name == "Ashen weapon arc" && (t.emitting || t.positionCount > 0)));
        }

        [UnityTest]
        public IEnumerator CinemaMoonUsesLiveHeroAndEnemyMaterials()
        {
            yield return null;
            var moon = Resources.Load<Shader>("AshenMoon");
            Assert.IsNotNull(moon);
            Assert.IsTrue(moon.isSupported, "Moon graph unsupported");
#if UNITY_EDITOR
            var errors = UnityEditor.ShaderUtil.GetShaderMessages(moon)
                .Where(m => m.severity.ToString() == "Error").Select(m => m.message).ToArray();
            Assert.IsEmpty(errors,string.Join("\n",errors));
#endif
            var victim = Game.Monsters.Find(m => !m.IsDead);
            var bodies = new[] { Find("Wanderer"), Find("Enemy_" + victim.Id) };
            foreach (var actor in bodies)
            {
                var lit = actor.GetComponentsInChildren<Renderer>()
                    .Where(m => m.enabled).SelectMany(m => m.sharedMaterials)
                    .Where(m => m != null && m.shader == moon).ToArray();
                Assert.IsNotEmpty(lit, actor.name + " missing visible moonlit surface");
                Assert.Greater(lit[0].GetFloat("_AshenMoon"), 0);
                Assert.Greater(lit[0].GetFloat("_AshenLantern"), 0);
                Debug.Log("CINEMA " + actor.name + " materials=" + lit.Length);
            }
        }

        [UnityTest]
        public IEnumerator CinemaSurfaceAndAccessibility()
        {
            var picture = _runtime.GetComponent<CombatPicture>();
            Assert.IsNotNull(picture);
            var m = Game.Monsters.First(x => !x.IsDead);
            var old = m.Family;
            var role = m.Role;
            m.Role = MonsterRole.None;
            m.Family = MonsterFamily.Undead;
            Assert.AreEqual(CombatPicture.Surface.Ash,CombatPicture.Classify(m));
            m.Family = MonsterFamily.Animal;
            Assert.AreEqual(CombatPicture.Surface.Blood,CombatPicture.Classify(m));
            m.Role = MonsterRole.Shield;
            Assert.AreEqual(CombatPicture.Surface.Steel,CombatPicture.Classify(m));
            m.Role = role; m.Family = old;
            var p = Find("Wanderer").transform.position;
            foreach (CombatPicture.Surface surface in System.Enum.GetValues(typeof(CombatPicture.Surface)))
            {
                picture.Burst(surface,p,Vector3.forward,true,true);
                var ps = GameObject.Find("Ashen impact " + surface).GetComponent<ParticleSystem>();
                Assert.That(ps.particleCount, Is.InRange(1,3));
                Assert.AreEqual(ParticleSystemSimulationSpace.World,ps.main.simulationSpace);
                Assert.AreEqual(p,ps.transform.position);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator CinemaLicensedSteelAndBlockEmit()
        {
            if (Resources.Load<GameObject>("ARE/Cinema/Steel") == null &&
                string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ASHEN_CINEMA_REQUIRED")))
            {
                Assert.IsNull(Resources.Load<GameObject>("ARE/Cinema/Block"), "Incomplete private effect set");
                var fallback = _runtime.GetComponent<CombatPicture>();
                fallback.Burst(CombatPicture.Surface.Steel,Vector3.zero,Vector3.right,false,false);
                Assert.Greater(GameObject.Find("Ashen impact Steel").GetComponent<ParticleSystem>().particleCount,0);
                Assert.IsNull(GameObject.Find("Ashen accent Steel"));
                yield break;
            }
            UseFrameClock(1f / 60f);
            var fx = _runtime.GetComponent<CombatPicture>();
            foreach (var surface in new[] { CombatPicture.Surface.Steel, CombatPicture.Surface.Block })
            {
                var point = Find("Wanderer").transform.position + Vector3.up*.35f;
                fx.Burst(surface,point,Vector3.forward,false,false);
                var accent = GameObject.Find("Ashen accent " + surface);
                Assert.IsNotNull(accent, surface.ToString());
                Assert.AreEqual(point,accent.transform.position);
                Assert.IsEmpty(accent.GetComponentsInChildren<AudioSource>(true));
                Assert.IsEmpty(accent.GetComponentsInChildren<MonoBehaviour>(true));
                var systems = accent.GetComponentsInChildren<ParticleSystem>(true);
                bool emitted = false;
                for (int i=0;i<8;i++)
                {
                    yield return null;
                    foreach (var ps in systems)
                    {
                        if (ps.particleCount == 0) continue;
                        var mat = ps.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                        Assert.IsNotNull(mat);
                        Assert.IsTrue(mat.shader.isSupported,mat.name);
                        StringAssert.StartsWith("SquigglyFish/",mat.shader.name);
                        emitted = true;
                    }
                }
                Assert.IsTrue(emitted, surface + " did not emit");
                fx.Burst(surface,point,Vector3.forward,false,false);
                Assert.AreSame(accent,GameObject.Find("Ashen accent " + surface));
                Debug.Log("CINEMA verified SquigglyFish " + surface);
            }
        }

        [UnityTest]
        public IEnumerator CinemaWeaponProfilesMatchReceipts()
        {
            var owner = Game.Progression;
            var gear = owner.Equipment;
            gear.Enable(owner);
            var fx = _runtime.GetComponent<CombatPicture>();
            var hand = (Transform)typeof(ArenaRuntime).GetField("_weaponHost", Flags).GetValue(_runtime);
            var root = Find("Wanderer").transform;
            var seen = new HashSet<WeaponFamily>();
            var tints = new HashSet<Color>();
            var generate = typeof(LootCatalog).GetMethod("Generate", System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(generate);
            bool heavy = false;
            for (ulong seed=1;seed<=3000;seed++)
            {
                // Hammers and spears enter the equipment pool with the Glutklamm catalogue.
                var receipt = (LootItem)generate.Invoke(seed % 2 == 0 ? LootCatalog.Version1 : LootCatalog.Version3,
                    new object[] { seed, System.Numerics.BigInteger.One, 1UL, 3, 3, owner.LifetimeKills+1 });
                var item = gear.ForItem(receipt);
                if (item == null || item.Definition.Family == WeaponFamily.Shield) continue;
                bool first = seen.Add(item.Definition.Family);
                if (!first && (item.Value <= 0 || tints.Count >= 4) && (heavy || !item.Definition.TwoHanded)) continue;
                fx.Swing(root,hand,item,true,false);
                var arc = (TrailRenderer)typeof(CombatPicture).GetField("arc",Flags).GetValue(fx);
                Assert.IsTrue(arc.transform.IsChildOf(hand));
                Assert.AreEqual(item.Definition.Family == WeaponFamily.Dagger ? .026f :
                    item.Definition.TwoHanded ? .155f : .079f, arc.startWidth,.002f);
                if (item.Value>0 && item.Definition.Family != WeaponFamily.Bow) tints.Add(arc.startColor);
                heavy |= item.Definition.TwoHanded && item.Definition.Family != WeaponFamily.Bow;
                fx.Swing(root,hand,item,true,true);
                Assert.IsFalse((bool)typeof(CombatPicture).GetField("swing",Flags).GetValue(fx));
                if (seen.Count == 7 && tints.Count == 4 && heavy) break;
            }
            CollectionAssert.IsSubsetOf(new[] {WeaponFamily.Dagger,WeaponFamily.Sword,WeaponFamily.Mace,WeaponFamily.Axe,WeaponFamily.Spear},seen);
            Assert.AreEqual(7,seen.Count);
            Assert.AreEqual(4,tints.Count);
            Assert.IsTrue(heavy);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CinemaCriticalKickAndFlashFollowTheOriginalRoll()
        {
            UseFrameClock(1f / 60f);
            yield return null;
            var present = typeof(ArenaRuntime).GetMethod("PresentImpact",Flags);
            var camera = Camera.main.GetComponent<ArenaCameraRig>();
            var end = typeof(ArenaCameraRig).GetField("_kickEnd",Flags);
            var stop = typeof(ArenaRuntime).GetField("_hitStopUntil",Flags);
            bool standard = false, critical = false;
            for (ulong seed = 1; seed <= 128 && !critical; seed++)
            {
                var progression = new CharacterProgression();
                progression.UseCombatV2();
                var battle = new ArenaSimulation(seed,progression);
                foreach (var m in battle.Monsters)
                {
                    m.Xmm = battle.PlayerXmm + (m == battle.Monsters[0] ? 900 : 20000);
                    m.Zmm = battle.PlayerZmm;
                    m.AttackCooldownTicks = 100000;
                    m.Health = m.MaxHealth = 50000;
                }
                battle.ActivateSkill(0);
                for (int i = 0; i < 4; i++) battle.Step();
                var hit = battle.Impacts[0];
                bool rolled = hit.CriticalMonsterIds.Contains(battle.Monsters[0].Id);
                if (rolled != standard) continue;
                present.Invoke(_runtime,new object[] { hit, 0 });
                Assert.AreEqual(rolled,(float)end.GetValue(camera) > Time.unscaledTime);
                Assert.AreEqual(rolled ? .105f : .06f,(float)stop.GetValue(_runtime)-Time.unscaledTime,.002f);
                if (rolled) critical = true;
                else standard = true;
            }
            Assert.IsTrue(critical && standard);
            var weapon = (Transform)typeof(ArenaRuntime).GetField("_weaponHost",Flags).GetValue(_runtime);
            var glowing = weapon.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials)
                .Where(m => m != null && m.HasProperty("_AshenFlash") && m.GetFloat("_AshenFlash") > 0).ToArray();
            Assert.IsNotEmpty(glowing);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.IsTrue(glowing.All(m => m.GetFloat("_AshenFlash") == 0));
            Assert.LessOrEqual((float)end.GetValue(camera),Time.unscaledTime);
        }

        [UnityTest]
        public IEnumerator CinemaGrubenlichtKeepsUntexturedGlow()
        {
            yield return null;
            var prefab = Resources.Load<GameObject>("AshenRelics/Grubenlicht_World");
            var original = Resources.Load<Material>("AshenRelics/Gruenspan");
            Assert.IsNotNull(prefab);
            Assert.IsNotNull(original);
            Assert.IsTrue(original.IsKeywordEnabled("_EMISSION"));
            Assert.IsNull(original.GetTexture("_EmissionMap"));
            var glow = original.GetColor("_EmissionColor");
            Assert.Greater(glow.g, 0f);
            var actor = Object.Instantiate(prefab,Find("Wanderer").transform.position + Vector3.right,Quaternion.identity);
            try
            {
                var picture = _runtime.GetComponent<CombatPicture>();
                Material coat = null;
                float until = Time.time + 1f;
                do
                {
                    picture.Near(actor.transform);
                    coat = actor.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials)
                        .FirstOrDefault(m => m != null && m.HasProperty("_AshenFlash") && m.name.Contains("Gruenspan"));
                    if (coat == null) yield return null;
                } while (coat == null && Time.time < until);
                Assert.IsNotNull(coat);
                Assert.AreEqual(glow,coat.GetColor("_EmissionColor"));
                Assert.AreEqual(Texture2D.whiteTexture,coat.GetTexture("_EmissionMap"));
                Debug.Log("CINEMA Grubenlicht glow verified");
            }
            finally { Object.Destroy(actor); }
        }

        [UnityTest]
        public IEnumerator CinemaTiefscharrerKeepsMappedMetalAndFlash()
        {
            yield return null;
            var prefab = Resources.Load<GameObject>("Equipment/Tiefscharrer/Tiefscharrer_World");
            Assert.IsNotNull(prefab);
            var original = Resources.Load<Material>("Equipment/Tiefscharrer/Tiefscharrer_Atlas");
            Assert.IsNotNull(original);
            var texture = original.GetTexture("_MetallicGlossMap");
            Assert.IsNotNull(texture);
            var actor = Object.Instantiate(prefab,Find("Wanderer").transform.position + Vector3.right,Quaternion.identity);
            try
            {
                var picture = _runtime.GetComponent<CombatPicture>();
                // The normal refresh owns nearby actors. Give it a complete refresh interval.
                float until = Time.time + .6f;
                Material coat = null;
                do
                {
                    picture.Near(actor.transform);
                    coat = actor.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials)
                        .FirstOrDefault(m => m != null && m.HasProperty("_AshenFlash") &&
                            m.GetTexture("_MetallicGlossMap") == texture);
                    if (coat == null) yield return null;
                } while (coat == null && Time.time < until);
                Assert.IsNotNull(coat, "Tiefscharrer must keep its metal map on the moon graph");
                Assert.AreEqual(1f,coat.GetFloat("_Metallic"),.001f,"Tiefscharrer metallic map is multiplied away");
                picture.Flash(actor.transform,false);
                Assert.Greater(coat.GetFloat("_AshenFlash"),.99f);
                yield return new WaitForSecondsRealtime(.25f);
                Assert.AreEqual(0f,coat.GetFloat("_AshenFlash"),.001f);
                Debug.Log("CINEMA Tiefscharrer map and flash verified");
            }
            finally { Object.Destroy(actor); }
        }
    }
}
