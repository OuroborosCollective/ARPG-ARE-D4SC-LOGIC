using System.Collections;
using System.Linq;
using AreArpg.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        // Owner order 2026-12-03: warm lit houses keep the safe village readable at night.
        [UnityTest]
        public IEnumerator FinishedHomesGlowWithAmberWindowsAndUnbuiltLotsStayDark()
        {
            _runtime.enabled = false;
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000);
            TravelStory();
            Assert.IsTrue(Game.IsVillage);
            yield return null;

            var panes = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.name.StartsWith("Amber window ", System.StringComparison.Ordinal)).ToArray();
            int finished = 0;
            for (int i = 0; i < EntryWorldLayout.BuildingCount; i++)
            {
                var house = EntryWorldLayout.Building(i);
                if (!house.Id.StartsWith("home-", System.StringComparison.Ordinal)) continue;
                bool built = true;
                for (int j = 1; j <= VillagePlaceLayout.PlaceCount; j++)
                    if (house.Id == VillagePlaceLayout.House((VillagePlace)j)) built = Game.Progression.Houses.Built((VillagePlace)j);
                int shown = panes.Count(r => r.name.StartsWith("Amber window " + house.Id + " ", System.StringComparison.Ordinal));
                Assert.AreEqual(built ? 2 : 0, shown, house.Id + ": two leaded panes on a finished home, none on an unbuilt lot");
                if (built) finished++;
            }
            Assert.Greater(finished, 0, "The settled village has lived-in homes");
            Assert.AreEqual(2 * finished, panes.Length);
            foreach (var pane in panes)
            {
                Assert.IsNull(pane.GetComponent<Collider>(), "Window light never blocks the way");
                Assert.AreEqual(ShadowCastingMode.Off, pane.shadowCastingMode);
                Assert.IsFalse(pane.receiveShadows);
                Assert.AreEqual("AshenCrypt/AmberCasement", pane.sharedMaterial.shader.name);
                Assert.Greater(pane.transform.position.y, 1f, "The panes sit at window height, not on the ground");
            }
        }
    }
}
