using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Dressing of the cave side chamber and the crypt's burial vault (owner decision of 7 December 2026): only in the new
    /// revisions, every piece at a wall of its chamber, nothing that collides or runs, at most one small light (vault only),
    /// the chest of each place in its own look, and neither save nor world hash touched by the projection.
    /// The art part is reported as ignored where the private visuals are missing; the primitive stand-ins are always checked.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private static void AssertPassiveChamber(Transform root)
        {
            foreach (var collider in root.GetComponentsInChildren<Collider>(true))
                Assert.IsFalse(collider.enabled, collider.name + ": chamber dressing never collides");
            Assert.IsEmpty(root.GetComponentsInChildren<MonoBehaviour>(true), root.name + ": no script in the dressing");
            Assert.IsEmpty(root.GetComponentsInChildren<ParticleSystem>(true), root.name + ": no particle system");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator BurialVaultIsDressedAsAGraveChamberWithAReliquaryOnlyInCryptRevisionThree()
        {
            InstallDungeonFixture(); MoveStory(0, 18000);
            yield return StoryAction(HungerAction.OpenDungeonSeal);
            MoveStory(0, 24000); TravelStory(); yield return null;
            Assert.IsTrue(Game.InDungeon);
            var d = Game.Progression.Dungeon; var map = d.Current.Layout;
            Assert.AreEqual(CryptDungeonLayout.ReaverRevision, d.LayoutRevision);
            var prior = CryptDungeonLayout.Create(d.Seed, d.Depth, CryptDungeonLayout.BurialVaultRevision);
            Assert.AreEqual(CryptDungeonLayout.BurialVaultRevision, prior.Revision);
            Assert.AreEqual(prior.BurialVaultCellX, map.BurialVaultCellX);
            Assert.AreEqual(prior.BurialVaultCellZ, map.BurialVaultCellZ);
            Assert.IsTrue(map.HasBurialVault, "A new run lays its vault");
            string save = Game.Progression.SaveString(); ulong hash = Game.ComputeWorldHash();
            DungeonProject(); yield return null;
            Assert.AreEqual(save, Game.Progression.SaveString(), "The dressing never touches the save");
            Assert.AreEqual(hash, Game.ComputeWorldHash(), "The dressing never touches the world hash");

            var vault = Find(ArenaRuntime.BurialVaultRoot);
            Assert.IsNotNull(vault, "The vault is dressed");
            AssertPassiveChamber(vault.transform);
            var lights = vault.GetComponentsInChildren<Light>(true);
            Assert.AreEqual(1, lights.Length, "One small candle light per vault");
            Assert.AreEqual(LightShadows.None, lights[0].shadows); Assert.LessOrEqual(lights[0].range, 6f); Assert.LessOrEqual(lights[0].intensity, 3f);
            Assert.AreEqual(ArenaRuntime.VaultCandleLight, lights[0].name);
            float half = CryptDungeonDressing.TileMetres * .5f;
            Vector3 chest = new Vector3(map.BurialVaultCellX * 4f, 0f, map.BurialVaultCellZ * 4f);
            int tombs = 0;
            foreach (Transform piece in vault.transform)
            {
                if (piece.name.StartsWith("Dungeon_Vault_Tomb_", System.StringComparison.Ordinal) && piece.name.Split('_').Length == 4) tombs++;
                if (piece.GetComponent<Light>() != null) continue;
                int x = Mathf.RoundToInt(piece.position.x / 4f), z = Mathf.RoundToInt(piece.position.z / 4f);
                Assert.IsTrue(map.InBurialVault(x, z), piece.name + " stands inside the vault");
                var local = piece.position - new Vector3(x * 4f, 0f, z * 4f);
                Assert.GreaterOrEqual(Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z)), half - 1.1f, piece.name + " stands at a wall, off the walked middle");
                Assert.Greater(new Vector2(piece.position.x - chest.x, piece.position.z - chest.z).magnitude, .7f, piece.name + " keeps the reliquary free");
            }
            Assert.That(tombs, Is.InRange(map.BurialVaultWidth * map.BurialVaultLength > 1 ? 1 : 0, 3), "Chest tombs along the walls");
            Assert.IsNotNull(Find("Dungeon_Vault_Plinth"), "The reliquary stands on a plinth");
            var reliquary = Find("Dungeon_Chest_" + CryptDungeonLayout.VaultChestIndex);
            Assert.IsNotNull(reliquary);
            Assert.Greater(reliquary.transform.position.y, .2f, "Raised onto its plinth");
            bool art = reliquary.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Art_DungeonTreasureChest");
            if (!art) Assert.IsNotNull(Find("Dungeon_Reliquary_Trim"), "Without the art a gilded reliquary stands in");
            Assert.IsNull(Find(ArenaRuntime.SideChamberRoot));
            if (!PassiveArtVisuals.Has("DungeonCorner")) Assert.Ignore("Art part requires the private crypt set (purchased pack, never in the repository)");
            Assert.IsTrue(art, "The vault's reliquary is the ornamented treasure chest");
            var niches = Object.FindObjectsByType<Transform>().Where(t => t.parent == null && t.name.StartsWith("Dungeon_Vault_Niche_", System.StringComparison.Ordinal)).ToArray();
            Assert.Greater(niches.Length, 0, "Grave-niche walls close the vault");
            foreach (var niche in niches) Assert.IsTrue(niche.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith("Art_", System.StringComparison.Ordinal)), niche.name + " is real masonry");
        }

        [UnityTest, Timeout(600000)]   // scene loads on this software-rendered VPS take minutes (as on main 2026-12-10: 211-307 s)
        public IEnumerator AnOldCryptSaveKeepsItsUndressedFloorAndItsSave()
        {
            string path = System.IO.Path.Combine(Application.dataPath, "../Tests/CoreVerification/Fixtures/walkways-main-b20b41c-crypt.txt");
            if (!System.IO.File.Exists(path)) Assert.Ignore("Requires the Core verification fixtures of the repository");
            string old = System.IO.File.ReadAllText(path).Trim();
            _runtime.enabled = false;
            Assert.IsTrue(CharacterProgression.TryLoad(old, out var p));
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Flags).Invoke(_runtime, new object[] { new ArenaSimulation(123, p, 1, LootCatalog.Version1), "Alte Krypta" });
            yield return null; DungeonProject();
            Assert.IsTrue(Game.InDungeon); Assert.AreEqual(CryptDungeonLayout.RoomNetworkRevision, Game.Progression.Dungeon.LayoutRevision);
            Assert.IsNull(Find(ArenaRuntime.BurialVaultRoot), "Revision 2 has no vault and no vault dressing");
            Assert.IsNull(Find("Dungeon_Vault_Plinth"));
            Assert.IsNull(Find(ArenaRuntime.VaultCandleLight));
            Assert.AreEqual(old, Game.Progression.SaveString(), "The old save stays byte for byte");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator CaveSideChamberIsANaturalRefugeWithAPlainChestOnlyInCaveRevisionTwo()
        {
            InstallJourneyStationFixture(); MoveStory(0, 18000); TravelStory(); yield return null; DungeonProject();
            Assert.IsTrue(Game.InJourney);
            JourneyNativeClear(); // the side cave opens only once the road is cleared
            var route = (JourneyRouteLayout)Game.JourneyGeometry; JourneyNativeWalk(route.CaveX, route.CaveZ); TravelStory(); yield return null;
            Assert.IsTrue(Game.InJourneyCave, "The cleared road leads into the cave");
            var cave = (JourneyCaveLayout)Game.JourneyGeometry;
            Assert.IsTrue(cave.HasSideChamber, "A new cave run lays its side chamber");
            string save = Game.Progression.SaveString(); ulong hash = Game.ComputeWorldHash();
            DungeonProject(); yield return null;
            Assert.AreEqual(save, Game.Progression.SaveString()); Assert.AreEqual(hash, Game.ComputeWorldHash());

            var chamber = Find(ArenaRuntime.SideChamberRoot);
            Assert.IsNotNull(chamber, "The side chamber is dressed");
            AssertPassiveChamber(chamber.transform);
            Assert.IsEmpty(chamber.GetComponentsInChildren<Light>(true), "The refuge's fire went out long ago: no light");
            Assert.IsNull(Find(ArenaRuntime.BurialVaultRoot));
            float tile = CryptDungeonDressing.TileMetres;
            int rocks = 0; bool fire = false, bed = false;
            Vector3 chestAt = new Vector3(cave.Centre(cave.SideChamberCellX) / 1000f, 0f, cave.Centre(JourneyCaveLayout.SideChamberCellZ) / 1000f);
            foreach (Transform piece in chamber.transform)
            {
                if (piece.name.StartsWith("Cave_Chamber_Rock_", System.StringComparison.Ordinal) && !piece.name.EndsWith("_Boulder", System.StringComparison.Ordinal)) rocks++;
                if (piece.name.StartsWith("Cave_Chamber_FirePit", System.StringComparison.Ordinal)) fire = true;
                if (piece.name.StartsWith("Cave_Chamber_Bedding_", System.StringComparison.Ordinal)) bed = true;
                int x = Mathf.RoundToInt((piece.position.x * 1000f - cave.OriginMm) / cave.CellMm), z = Mathf.RoundToInt((piece.position.z * 1000f - cave.OriginMm) / cave.CellMm);
                Assert.IsTrue(Mathf.Abs(x - cave.SideChamberCellX) <= 1 && Mathf.Abs(z - JourneyCaveLayout.SideChamberCellZ) <= 1, piece.name + " stands in the side chamber");
                if (piece.name.StartsWith("Cave_Chamber_Floor_", System.StringComparison.Ordinal)) continue;
                Assert.Greater(new Vector2(piece.position.x - chestAt.x, piece.position.z - chestAt.z).magnitude, tile * .5f - .1f, piece.name + " keeps the chest's tile free");
            }
            Assert.Greater(rocks, 3, "Natural rock walls close the chamber"); Assert.IsTrue(fire, "A dead fire pit"); Assert.IsTrue(bed, "Old sleeping places");
            // No crypt module inside the chamber: no slab floor, brick wall or pillar of the crypt set.
            foreach (var t in Object.FindObjectsByType<Transform>().Where(t => t.parent == null && t.name.StartsWith("Journey_Cave_", System.StringComparison.Ordinal) && t.name != ArenaRuntime.SideChamberRoot))
            {
                string[] parts = t.name.Split('_');
                if (parts.Length < 5 || (parts[2] != "Floor" && parts[2] != "Wall" && parts[2] != "Prop")) continue;
                int x = int.Parse(parts[parts.Length - 2]), z = int.Parse(parts[parts.Length - 1]);
                Assert.IsFalse(Mathf.Abs(x - cave.SideChamberCellX) <= 1 && Mathf.Abs(z - JourneyCaveLayout.SideChamberCellZ) <= 1, t.name + ": no crypt look in the refuge");
            }
            var chest = Find("Journey_Chest_" + JourneyCaveLayout.SideChamberChestIndex);
            Assert.IsNotNull(chest);
            Assert.IsFalse(chest.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Art_DungeonTreasureChest"), "No crypt reliquary in the cave");
            bool art = chest.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Art_CaveChest" || t.name == "Art_AshChest");
            if (!art) Assert.IsNotNull(Find("Journey_Chest_Iron_" + JourneyCaveLayout.SideChamberChestIndex), "Without the art an iron-bound wooden box stands in");
            if (!PassiveArtVisuals.Has("CaveChest") && !PassiveArtVisuals.Has("AshChest")) Assert.Ignore("Art part requires the private chest visual (never in the repository)");
            Assert.IsTrue(art, "The side chamber's chest is the plain iron-bound wooden chest");
        }
    }
}
