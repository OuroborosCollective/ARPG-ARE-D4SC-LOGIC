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
    /// Owner 2026-12-12 (issue #321): the game must show the large cemetery with the votive niches and the watch pillars (the
    /// western Totenhain of the court), the sarcophagus gallery and the reliquary hall under the Gothic cathedral crypt, and the
    /// children's chapel of Serach's lantern errand. A regression lock: the start crypt and the court the game builds hold them.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private int CountNamed(string name) =>
            _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Count(t => t.name == name);

        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator TheCryptAndCourtShowTheirGalleriesTheGreatTotenhainAndTheChildrensChapel()
        {
            if (Resources.Load<GameObject>("ARE/Visuals/EntryCourtWorld") == null) Assert.Ignore("Requires the private court art");
            _runtime.enabled = false;
            yield return null;
            Assert.IsNotNull(Find("Gotik_Domkrypta"), "The start crypt is the Gothic cathedral crypt");
            Assert.IsNotNull(Find("Sarkophaggalerie"), "The sarcophagus gallery under the crypt");
            Assert.IsNotNull(Find("Reliquienhalle"), "The reliquary hall under the crypt");

            ArrangeCryptKill(); CollectCryptLoot();
            MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt);
            yield return null;
            var totenhain = Find("Westlicher Totenhain");
            Assert.IsNotNull(totenhain, "The court holds the western Totenhain");
            Assert.IsTrue(totenhain.activeInHierarchy, "The Totenhain is shown");
            Assert.GreaterOrEqual(CountNamed("Wachtpfeiler"), 6, "The great cemetery keeps its watch pillars");
            Assert.GreaterOrEqual(CountNamed("Votivnische"), 6, "The great cemetery keeps its votive niches");
            Assert.IsNotNull(Find("Kinderkapelle_Tuerblatt_West") ?? Find("Kinderkapelle_Tuerblatt_Ost") ??
                _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .FirstOrDefault(t => t.name.StartsWith("Kinderkapelle"))?.gameObject,
                "The children's chapel of Serach's errand stands in the court");
        }
    }
}
