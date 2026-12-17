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
        // Only shown objects count: a hidden pillar or niche is a regression of what the player sees.
        private int CountShown(Transform under, string name) =>
            under.GetComponentsInChildren<Transform>(false).Count(t => t.name == name && t.gameObject.activeInHierarchy);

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
            var court = totenhain.transform.root;
            Assert.GreaterOrEqual(CountShown(court, "Wachtpfeiler"), 6, "The great cemetery shows its watch pillars");
            Assert.GreaterOrEqual(CountShown(court, "Votivnische"), 6, "The great cemetery shows its votive niches");
            // BuildChildChapel: drawn walls and both door leaves (Kinderkapelle_Tuerblatt_Links/Rechts), not just a hinge holder.
            var chapel = _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Renderer>(false))
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && r.name.StartsWith("Kinderkapelle")).Select(r => r.name).ToArray();
            Assert.Contains("Kinderkapelle_Tuerblatt_Links", chapel, "The chapel's left door leaf is drawn");
            Assert.Contains("Kinderkapelle_Tuerblatt_Rechts", chapel, "The chapel's right door leaf is drawn");
            Assert.GreaterOrEqual(chapel.Length, 5, "The children's chapel of Serach's errand stands with its walls: " + string.Join(", ", chapel));
        }


        [UnityTest, Timeout(600000), Category("PrivateArt")]
        public IEnumerator TheCherubMonumentStandsBesideTheChildrensChapel()
        {
            // Owner 2026-12-13: the owner's cherub monument (2.85 M triangles from Meshy) in the game, reduced, near the chapel.
            RequirePrivateArt("Engelempore");
            _runtime.enabled = false;
            yield return null;
            ArrangeCryptKill(); CollectCryptLoot();
            MoveStory(0, 24000);
            CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt);
            yield return null;
            var monument = Find("ARE_Engelempore");
            Assert.IsNotNull(monument, "The court places the cherub monument");
            var group = monument.GetComponentInChildren<LODGroup>();
            Assert.IsNotNull(group, "Bound as the owner's model with its detail levels, not the plinth");
            Assert.AreEqual(3, group.lodCount);
            long triangles = 0;
            foreach (var r in group.GetLODs()[0].renderers)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
            }
            Assert.LessOrEqual(triangles, 30000, "Reduced for the phone: " + triangles + " triangles near");
            var shown = monument.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            var body = shown[0].bounds; foreach (var r in shown) body.Encapsulate(r.bounds);
            Assert.That(body.size.y, Is.InRange(1.5f, 2.3f), "About as tall as a grave monument: " + body.size.y.ToString("F2") + " m");
            Assert.AreEqual(monument.transform.position.y, body.min.y, .2f, "It stands on the ground");
            var door = new Vector3(ChildChapel.DoorXmm * .001f, 0f, ChildChapel.DoorZmm * .001f);
            var at = monument.transform.position; at.y = 0f;
            Assert.Less(Vector3.Distance(at, door), 8f, "It stands beside the children's chapel");
            Assert.IsFalse(Game.CanStand(ChildMonument.Xmm, ChildMonument.Zmm), "The wanderer walks round it");
        }
    }
}
