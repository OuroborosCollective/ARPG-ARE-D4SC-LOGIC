using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Owner decision 2026-12-17 (package 2, "Neu im Totenhain"): the court shows the three Rusted Revenants and the Skeleton
        /// Warrior where the rules put them, in the owner's rigged figures when the private prefabs are installed (the crypt's
        /// creatures stand in otherwise). A wind-up plays the attack clip, a fall the death clip, and the fallen figure stays.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheTotenhainShowsItsUndeadWindingUpAndFalling()
        {
            _runtime.enabled = false;
            ArrangeCryptKill(); CollectCryptLoot(); MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt && Game.TotenhainWatch != null && Game.TotenhainWatch.Count == 4, "the Totenhain's undead stand in the court");
            _runtime.enabled = true;
            yield return null; yield return null;
            _runtime.enabled = false;
            var watch = Game.TotenhainWatch;
            var views = new Transform[watch.Count];
            for (int i = 0; i < watch.Count; i++)
            {
                views[i] = Find("Totenhain · " + watch[i].Name + " " + i).transform;
                Assert.AreEqual(watch[i].Xmm / 1000f, views[i].position.x, .1f, watch[i].Name + " " + i + " stands where the rules put it (x)");
                Assert.AreEqual(watch[i].Zmm / 1000f, views[i].position.z, .1f, watch[i].Name + " " + i + " stands where the rules put it (z)");
            }
            bool revenantFigure = Resources.Load<GameObject>("ARE/Visuals/" + watch[0].Art) != null;
            bool warriorFigure = Resources.Load<GameObject>("ARE/Visuals/" + watch[3].Art) != null;
            Animator revenant = views[0].GetComponentInChildren<Animator>(), second = views[1].GetComponentInChildren<Animator>();
            if (revenantFigure)
            {
                Assert.IsTrue(revenant != null && revenant.runtimeAnimatorController != null, "the owner's Revenant is bound with its clips");
                Assert.IsTrue(revenant.avatar != null && revenant.avatar.isHuman && revenant.avatar.isValid, "the Revenant moves on its humanoid rig");
            }
            if (warriorFigure)
            {
                var warrior = views[3].GetComponentInChildren<Animator>();
                Assert.IsTrue(warrior != null && warrior.avatar != null && warrior.avatar.isHuman, "the owner's Skeleton Warrior is bound on its rig");
                Assert.IsNotNull(FindChildStartingWith(views[3], "Waffe_"), "the Skeleton Warrior holds his sword");
            }

            // A wind-up is shown with the attack clip; a fall with the death clip, and the figure stays where it fell.
            watch[0].Windup = 6;
            watch[1].Health = 0;
            _runtime.enabled = true;
            for (int i = 0; i < 4; i++) yield return null;
            _runtime.enabled = false;
            if (revenantFigure)
            {
                Assert.IsTrue(IsAny(revenant, "Attack"), "the wind-up plays the attack clip");
                Assert.IsTrue(IsAny(second, "Death"), "the fallen Revenant plays its death clip");
            }
            Assert.IsTrue(views[1] != null && views[1].gameObject.activeInHierarchy, "the fallen Revenant stays where it fell");
            Assert.AreEqual(0, Game.Monsters.Count, "the undead never join the crypt's creatures");
        }

        private static Transform FindChildStartingWith(Transform root, string prefix)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith(prefix)) return t;
            return null;
        }
    }
}
