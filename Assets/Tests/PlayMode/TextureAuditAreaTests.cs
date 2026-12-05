using System;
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
    /// <summary>
    /// Texture audit per area (owner request 2026-12-05). Each test reaches its area through the real story paths, then
    /// judges every visible surface against its tier and fails with the list of surfaces that still need texture or
    /// geometry work. Explicit: an art audit is started on purpose and does not block ordinary runs. Reports go to
    /// Logs/TextureAudit (or ASHEN_TEXTURE_AUDIT_OUTPUT), one Markdown and one JSON file per area plus an overview.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private const string AuditReason = "Kunst-Audit: bewusst starten; listet die Flächen, die noch Texturen oder Form brauchen.";

        /// <summary>Each test run is one audit run: its overview lists only the areas audited in it.</summary>
        [OneTimeSetUp]
        public void StartTextureAuditRun() => TextureAuditScene.StartRun();

        private IEnumerator AuditArea(string area, Func<IEnumerator> arrive)
        {
            _runtime.enabled = false;
            if (arrive != null) yield return arrive();
            DungeonProject();
            yield return null;
            yield return null;
            var exits = AuditExits();
            var places = AuditStorySites();
            places.AddRange(Game.Npcs.Select(n => (n.Xmm, n.Zmm)));
            places.AddRange(Game.Monsters.Where(m => !m.IsDead).Select(m => (m.Xmm, m.Zmm)));
            places.AddRange(Game.GroundLoot.Select(l => (l.Xmm, l.Zmm)));
            // The arrival above runs with strict logs. The audit itself reads every mesh and texture back from the GPU;
            // log lines that reading may cause are not what this test judges.
            LogAssert.ignoreFailingMessages = true;
            AuditReport report = TextureAuditScene.Audit(area, ArenaRuntime.DisplayChapterName(Game), Game.CanStand, Game.PlayerXmm, Game.PlayerZmm, exits, places);
            // An audit without surfaces or without a main route would publish wrong tiers: fail before writing any report.
            Assert.Greater(report.Surfaces, 0, "the area shows surfaces to judge");
            Assert.Greater(report.ResolvedExits, 0, "the main route reaches at least one exit; unresolved: " + string.Join(", ", report.UnresolvedExits));
            Assert.Greater(report.RouteCells, 20, "the main route reaches the area's exits; without it every surface would count as a side way");
            string path = TextureAuditScene.Write(report);
            TestContext.WriteLine("ASHEN_TEXTURE_AUDIT " + area + " " + report.Failed + "/" + report.Surfaces + " " + path);
            if (report.Failed > 0) Assert.Fail(TextureAuditScene.Summary(report, path));
        }

        private void AuditTravel() => typeof(ArenaRuntime).GetMethod("AdvanceCrypt", Flags).Invoke(_runtime, null);

        /// <summary>The passages the Core opens in the current area: the main route leads to them.</summary>
        private List<(long x, long z)> AuditExits()
        {
            var exits = new List<(long x, long z)>();
            int act = Game.Progression.EntryAct;
            if (Game.InJourney)
            {
                var geometry = Game.JourneyGeometry;
                exits.Add((geometry.ReturnX, geometry.ReturnZ));
                if (Game.InJourneyCave) exits.Add((geometry.ForwardX, geometry.ForwardZ));
                else { var route = (JourneyRouteLayout)geometry; exits.Add((route.CaveX, route.CaveZ)); }
            }
            else if (Game.InWoodlandRegion)
            {
                // Woodland passages as WoodlandPassage and JourneyPassage locate them; the bear cave's nest is its story site.
                if (act == 8) { exits.Add((0, -48000)); exits.Add((0, 48000)); exits.Add((-36000, 0)); }
                else exits.Add((0, -18000));
                if (act == 9) exits.Add((0, 5000)); // the cubs' nest, where the story inspects them
                if (act == 10) exits.Add((0, 18000));
            }
            else if (Game.InKilnYard) exits.Add((KilnLayout.ExitXmm, KilnLayout.ExitZmm));
            else if (Game.InCourt)
            {
                exits.Add((CourtLayout.ExitXmm, CourtLayout.ExitZmm));
                exits.Add((KilnYard.SideGateXmm, KilnYard.SideGateZmm));
            }
            else
            {
                exits.Add((ArenaSimulation.PassageXmm, ArenaSimulation.PassageZmm));
                if (act >= 3) exits.Add((0, ArenaSimulation.ReturnPassageZmm));
                if (act == 4 && Game.Progression.Woodland.Active) exits.Add((ArenaSimulation.MillForestXmm, ArenaSimulation.MillForestZmm));
            }
            return exits;
        }

        /// <summary>Story sites the Core currently offers (main has TryGetWorldStorySite; older editors without it have none).</summary>
        private List<(long x, long z)> AuditStorySites()
        {
            var sites = new List<(long x, long z)>();
            var site = typeof(ArenaSimulation).GetMethod("TryGetWorldStorySite", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            if (site != null)
                foreach (HungerAction action in Enum.GetValues(typeof(HungerAction)))
                {
                    object[] args = { action, 0L, 0L, 0 };
                    if ((bool)site.Invoke(Game, args)) sites.Add(((long)args[1], (long)args[2]));
                }
            return sites;
        }

        private IEnumerator ArriveAtCourt()
        {
            ArrangeCryptKill(); CollectCryptLoot(); MoveStory(0, 24000); AuditTravel();
            yield return null;
            Assert.IsTrue(Game.InCourt, "the cleared crypt opens into Aschenwacht");
        }

        private IEnumerator ArriveAtKilnYard()
        {
            yield return ArriveAtCourt();
            Assert.IsTrue(WalkCourt(39375, KilnYard.SideGateZmm, 650, 400), "the side gate is reachable on foot");
            AuditTravel();
            yield return null;
            Assert.IsTrue(Game.InKilnYard);
        }

        private IEnumerator ArriveInVillage()
        {
            ArrangeCryptKill(); CollectCryptLoot(); MoveStory(0, 24000); TravelStory();
            yield return null;
            Assert.AreEqual(2, Game.Progression.EntryAct);
        }

        private IEnumerator ArriveOnRoad()
        {
            yield return ArriveInVillage();
            var ilyan = Game.Npcs.Find(n => n.Id == 0); ilyan.Xmm = Game.PlayerXmm + 1000; ilyan.Zmm = Game.PlayerZmm;
            yield return StoryAction(HungerAction.HearIlyan);
            MoveStory(0, 24000); TravelStory();
            yield return null;
            Assert.AreEqual(3, Game.Progression.EntryAct);
        }

        private IEnumerator ArriveAtMill()
        {
            yield return ArriveOnRoad();
            MoveStory(0, -2000); yield return StoryAction(HungerAction.InspectTrail);
            MoveStory(0, 24000); TravelStory();
            yield return null;
            Assert.AreEqual(4, Game.Progression.EntryAct);
        }

        private IEnumerator ArriveAtStore()
        {
            yield return CompleteSupplyJourney();
            MoveStory(0, 24000); TravelStory();
            yield return null;
            Assert.AreEqual(5, Game.Progression.EntryAct);
        }

        private IEnumerator ArriveInHiddenCrypt()
        {
            yield return ArriveAtStore();
            MoveStory(0, 0); MoveStory(-6500, 0); yield return StoryAction(HungerAction.StoreBandage);
            MoveStory(0, 0); MoveStory(0, -3000); MoveStory(6500, -3000); yield return StoryAction(HungerAction.StoreTracks);
            MoveStory(0, -3000); MoveStory(0, 18000);
            yield return StoryAction(HungerAction.InspectSeal); yield return StoryAction(HungerAction.OpenSeal);
            MoveStory(0, 24000); TravelStory();
            yield return null;
            Assert.AreEqual(6, Game.Progression.EntryAct);
        }

        private IEnumerator ArriveInRattlerNest()
        {
            yield return ArriveInHiddenCrypt();
            MoveStory(0, 15000);
            yield return StoryAction(HungerAction.InspectCryptTrace); yield return StoryAction(HungerAction.OpenInnerDoor);
            MoveStory(0, 24000); TravelStory();
            yield return null;
            Assert.AreEqual(7, Game.Progression.EntryAct);
        }

        private IEnumerator ArriveOnDungeonFloor()
        {
            InstallDungeonFixture(); MoveStory(0, 18000);
            yield return StoryAction(HungerAction.OpenDungeonSeal);
            MoveStory(0, 24000); TravelStory();
            yield return null;
            Assert.IsTrue(Game.InDungeon);
        }

        private IEnumerator ArriveInForest()
        {
            InstallWoodlandFixture();
            yield return null;
            Assert.AreEqual(8, Game.Progression.EntryAct);
        }

        private IEnumerator ArriveInBearCave()
        {
            yield return ArriveInForest();
            WoodlandWalk(-36000, 0); ClearWoodlandLoot(); WoodlandWalk(-36000, 0); TravelStory();
            yield return null;
            Assert.AreEqual(9, Game.Progression.EntryAct);
        }

        private void ClearWoodlandLoot()
        {
            while (Game.GroundLoot.Count > 0) { var drop = Game.GroundLoot[0]; WoodlandWalk(drop.Xmm, drop.Zmm); Game.TryCollectLoot(); }
            while (Game.GroundSupplies.Count > 0) { var bag = Game.GroundSupplies[0]; WoodlandWalk(bag.Xmm, bag.Zmm); Game.TryCollectLoot(); }
        }

        /// <summary>Through the forest's north passage, as a player arrives (loot left on the ground keeps the passage shut).</summary>
        private IEnumerator ArriveInAschenzoll()
        {
            yield return ArriveInForest();
            // Fights on the way can drop new loot; sweep until the passage is reached with nothing left on the ground.
            for (int sweep = 0; sweep < 8; sweep++)
            {
                WoodlandWalk(0, 48000);
                if (Game.GroundLoot.Count == 0 && Game.GroundSupplies.Count == 0) break;
                ClearWoodlandLoot();
            }
            Assert.AreEqual(0, Game.GroundLoot.Count + Game.GroundSupplies.Count, "loot left on the ground keeps the passage shut");
            Assert.AreEqual(10, Game.WoodlandPassage, "at the forest's north passage");
            TravelStory();
            yield return null;
            Assert.IsTrue(Game.InAschenzoll, "arrived through the passage: act " + Game.Progression.EntryAct);
        }

        private IEnumerator ArriveOnForestRoad()
        {
            InstallJourneyStationFixture(); MoveStory(0, 18000); TravelStory();
            yield return null;
            Assert.IsTrue(Game.InJourney && !Game.InJourneyCave);
        }

        private IEnumerator ArriveInSideCave()
        {
            yield return ArriveOnForestRoad();
            JourneyNativeClear(); // the side cave opens once the road is cleared, as in the World Forge pilot
            var route = (JourneyRouteLayout)Game.JourneyGeometry; JourneyNativeWalk(route.CaveX, route.CaveZ); TravelStory();
            yield return null;
            Assert.IsTrue(Game.InJourneyCave);
        }

        private const int AuditTimeout = 1800000;

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit01_Krypta() { yield return AuditArea("01-krypta", null); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit02_Aschenwacht() { yield return AuditArea("02-aschenwacht", ArriveAtCourt); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit03_Brennerhof() { yield return AuditArea("03-brennerhof", ArriveAtKilnYard); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit04_Aschengrenze() { yield return AuditArea("04-aschengrenze", ArriveInVillage); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit05_Aschestrasse() { yield return AuditArea("05-aschestrasse", ArriveOnRoad); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit06_Muehle() { yield return AuditArea("06-muehle", ArriveAtMill); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit07_Speicher() { yield return AuditArea("07-speicher", ArriveAtStore); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit08_VerborgeneKrypta() { yield return AuditArea("08-verborgene-krypta", ArriveInHiddenCrypt); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit09_Rattlernest() { yield return AuditArea("09-rattlernest", ArriveInRattlerNest); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit10_KryptaEbene1() { yield return AuditArea("10-krypta-ebene-1", ArriveOnDungeonFloor); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit11_Wald() { yield return AuditArea("11-wald", ArriveInForest); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit12_Baerenhoehle() { yield return AuditArea("12-baerenhoehle", ArriveInBearCave); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit13_Aschenzoll() { yield return AuditArea("13-aschenzoll", ArriveInAschenzoll); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit14_Waldweg() { yield return AuditArea("14-waldweg", ArriveOnForestRoad); }

        [UnityTest, Explicit(AuditReason), Category("TextureAudit"), Timeout(AuditTimeout)]
        public IEnumerator TextureAudit15_Seitenhoehle() { yield return AuditArea("15-seitenhoehle", ArriveInSideCave); }
    }
}
