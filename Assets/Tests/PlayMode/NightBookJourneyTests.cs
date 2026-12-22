#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using AreArpg.Core;
using AreArpg.TestFixtures;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class HauntedMansionRouteTests
    {
        private AudioSource HouseAudio(string field) =>
            (AudioSource)typeof(AshenAtmosphere).GetField(field, Hidden).GetValue(Field<AshenAtmosphere>("_atmosphere"));

        private IEnumerator FollowHouseRoad()
        {
            var profile = CharacterProgression.CreateEntryProfile();
            Assert.IsTrue((bool)typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(profile, null));
            profile.Social.EnableForge();
            Assert.IsTrue(new ArenaSimulation(9863, profile).CompleteArrivalScene());
            PlayerPrefs.SetString(Slot, profile.SaveString());
            PlayerPrefs.DeleteKey(Keys[1]);
            PlayerPrefs.Save();
            Boot();
            var game = _runtime.Simulation;
            game.SetMoveInput(10000, 0);
            for (int i = 0; i < 52 && game.PlayerXmm < 19500; i++) game.Step();
            game.SetMoveInput(0, 10000);
            for (int i = 0; i < 52 && game.PlayerZmm < -350; i++) game.Step();
            game.SetMoveInput(0, 0);
            var arrival = HouseAudio("_musicA").clip;
            Assert.IsTrue(Gate());
            yield return WaitForZone();
            var grove = Resources.Load<AudioClip>("ARE/Waybook/Grove");
            var playing = HouseAudio("_musicA");
            Debug.Log($"HOUSE_AUDIO entry={arrival?.name} forest={playing.clip?.name}");
            Assert.IsTrue(grove);
            Assert.AreSame(grove, playing.clip, "The walk to the house should play Grove.");
            Assert.AreNotSame(arrival, playing.clip);
            Assert.IsNotNull(GameObject.Find("Wildwood_MoonTrail"), "The moonlit route must be present in the streamed world.");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator WildwoodApproachLeadsToElinsBook()
        {
            yield return FollowHouseRoad();
            var atmosphere = Field<AshenAtmosphere>("_atmosphere");
            var dust = (ParticleSystem)typeof(AshenAtmosphere).GetField("_dust", Hidden).GetValue(atmosphere);
            var trail = GameObject.Find("Wildwood_MoonTrail");
            Assert.IsNotNull(trail);
            Assert.That(trail.GetComponentsInChildren<Renderer>(true).Length, Is.GreaterThanOrEqualTo(12));
            Assert.IsTrue(trail.GetComponentsInChildren<Collider>(true).All(c => !c.enabled), "There is no verge collision.");
            var initial = atmosphere.ReducedEffects;
            var music = HouseAudio("_musicA");
            try
            {
                atmosphere.SetPreferences(atmosphere.MusicVolume, atmosphere.VoiceVolume, atmosphere.EffectsVolume, atmosphere.Muted, false);
                Assert.IsTrue(dust.main.startSize3D, "The Wildwood has low banks of fog.");
                int fullBudget = dust.main.maxParticles;
                atmosphere.SetPreferences(atmosphere.MusicVolume, atmosphere.VoiceVolume, atmosphere.EffectsVolume, atmosphere.Muted, true);
                Assert.That(dust.main.maxParticles, Is.LessThan(fullBudget));
                Assert.AreSame(music, HouseAudio("_musicA"));
            }
            finally
            {
                atmosphere.SetPreferences(atmosphere.MusicVolume, atmosphere.VoiceVolume, atmosphere.EffectsVolume, atmosphere.Muted, initial);
            }

            bool Action(string name) => (bool)typeof(ArenaRuntime).GetMethod(name, Hidden).Invoke(_runtime, null);
            yield return WalkWildwood(false);
            yield return WalkLegs(MansionRouteFixture.OntoOldApproach, MansionRouteFixture.OldApproachXmm, MansionRouteFixture.OldApproachZmm, "old road");
            yield return WalkLegs(MansionRouteFixture.Forecourt, MansionRouteFixture.PorchXmm, MansionRouteFixture.PorchZmm, "new road");
            yield return WalkLegs(MansionRouteFixture.Keeper, MansionRouteFixture.KeeperXmm, MansionRouteFixture.KeeperZmm, "keeper");
            try
            {
                atmosphere.SetPreferences(atmosphere.MusicVolume, atmosphere.VoiceVolume, atmosphere.EffectsVolume, atmosphere.Muted, false);
                var normal = Photograph(Field<Camera>("_camera"), "haus1222-mondweg-normal");
                atmosphere.SetPreferences(atmosphere.MusicVolume, atmosphere.VoiceVolume, atmosphere.EffectsVolume, atmosphere.Muted, true);
                var reduced = Photograph(Field<Camera>("_camera"), "haus1222-mondweg-reduziert");
                Assert.That(normal.Count(pixel => pixel.r + pixel.g + pixel.b > 15), Is.GreaterThan(normal.Length / 20));
                Assert.That(reduced.Count(pixel => pixel.r + pixel.g + pixel.b > 15), Is.GreaterThan(reduced.Length / 20));
            }
            finally
            {
                atmosphere.SetPreferences(atmosphere.MusicVolume, atmosphere.VoiceVolume, atmosphere.EffectsVolume, atmosphere.Muted, initial);
            }
            Assert.IsTrue(Action("QueueMansionCandle")); StepLand(0, 0);
            Assert.IsTrue(Gate()); StepLand(0, 0);
            Assert.IsTrue(dust.isPlaying, "The porch is still outdoors.");
            Assert.AreSame(music, HouseAudio("_musicA"), "Entering the house does not restart Grove.");
            yield return WalkLegs(MansionRouteFixture.Hall, MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm, "hall");
            Assert.IsFalse(dust.isPlaying, "The open-world mist ends under the mansion roof.");
            Assert.IsTrue(Action("QueueMansionCandle")); StepLand(0, 0);
            yield return WalkLegs(MansionRouteFixture.Salon, MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm, "salon");
            Assert.IsTrue(Action("QueueMansionTraveler")); StepLand(0, 0);
            Assert.IsTrue(Action("QueueMansionTraveler")); StepLand(0, 0);
            yield return WalkLegs(MansionRouteFixture.Book, MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm, "book");
            Assert.IsTrue(Action("QueueMansionGuestBook")); StepLand(0, 0);
            Assert.AreEqual(3, Land.MansionGuestCount);
            Assert.AreEqual(0, Land.MansionFreedGuestCount);
            Assert.IsFalse(Land.MansionCurseLifted);
            Assert.IsFalse(Action("QueueMansionGuestBook"), "The book will not release a guest before the keepsake has been collected.");

            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Book), MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm, "ring");
            Assert.IsTrue(Action("QueueMansionGuestBook")); StepLand(0, 0);
            yield return WalkLegs(MansionRouteFixture.Book, MansionRouteFixture.BookXmm, MansionRouteFixture.BookZmm, "return ring");
            Assert.IsTrue(Action("QueueMansionGuestBook")); StepLand(0, 0);
            Assert.IsFalse(Action("QueueMansionGuestBook"));
            Assert.IsTrue(Land.MansionGuestFreed(1));
            Assert.IsFalse(Land.MansionGuestFreed(0));
            Assert.IsFalse(Land.MansionCurseLifted);
            var guest = GameObject.Find("Befreit · Mara");
            Assert.IsNotNull(guest);
            var position = guest.transform.position;
            for (int i = 0; i < 12; i++) StepLand(0, 0);
            Assert.That(Vector3.Distance(guest.transform.position, position), Is.GreaterThan(.03f));
            string released = PlayerPrefs.GetString(Slot);
            Assert.IsTrue(CharacterProgression.TryLoad(released, out _));
            yield return ShutDown();
            Boot(); yield return WaitForZone();
            Assert.AreEqual(1, Land.MansionFreedGuestCount);
            Assert.AreEqual(3, Land.MansionGuestCount, "Restarting at the book is not a new return.");
            Assert.IsTrue(Land.MansionGuestFreed(1));
            Assert.AreSame(Resources.Load<AudioClip>("ARE/Waybook/Grove"), HouseAudio("_musicA").clip);
            atmosphere = Field<AshenAtmosphere>("_atmosphere");
            dust = (ParticleSystem)typeof(AshenAtmosphere).GetField("_dust", Hidden).GetValue(atmosphere);
            Assert.IsFalse(dust.isPlaying, "Restoring from a checkpoint under the roof keeps outdoor mist off.");
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Book), MansionRouteFixture.SalonXmm, MansionRouteFixture.SalonZmm, "back to salon");
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Salon), MansionRouteFixture.HallXmm, MansionRouteFixture.HallZmm, "back to hall");
            yield return WalkLegs(MansionRouteFixture.Reversed(MansionRouteFixture.Hall), MansionRouteFixture.KeeperXmm, MansionRouteFixture.KeeperZmm, "back to porch");
            Assert.IsTrue(dust.isPlaying && dust.main.startSize3D, "Going outside restores low Wildwood mist.");
            atmosphere.EnterRegion(11);
            Assert.IsTrue(dust.isPlaying, "The older forest journey also retains mist in region 11.");
            var sync = typeof(AshenAtmosphere).GetMethod("SyncWildwoodRegion", Hidden);
            Assert.IsNotNull(sync);
            void Sync(bool indoors) => sync.Invoke(atmosphere, new object[] { indoors });
            Sync(false);
            var wind = HouseAudio("_ambience");
            var windClip = wind.clip;
            Assert.IsNotNull(windClip, "The provisioned region must have its audible wind clip.");
            wind.timeSamples = windClip.samples / 4;
            int first = wind.timeSamples;
            Assert.That(first, Is.GreaterThan(0), "The test must start from a nonzero wind playback position.");
            Assert.IsTrue(wind.isPlaying, "The wind must be playing before the door transition.");
            var figure = HouseAudio("_character");
            var effect = ((AudioSource[])typeof(AshenAtmosphere).GetField("_effects", Hidden).GetValue(atmosphere))[0];
            // Use a provisioned clip in both sources so the checks' lifetime does not depend on a particular voice asset.
            void StartDoorAudio()
            {
                atmosphere.SpeakCharacter(new[] { windClip });
                effect.clip = windClip;
                effect.Play();
                Assert.IsTrue(figure.isPlaying && effect.isPlaying, "The figure and effect must be playing before crossing.");
            }
            void CheckDoorAudio(string direction)
            {
                Assert.AreSame(windClip, wind.clip);
                Assert.IsTrue(wind.isPlaying, $"Going {direction} must not pause the wind.");
                Assert.IsTrue(figure.isPlaying && atmosphere.CharacterSpeaking, $"Going {direction} must not cancel the figure's line.");
                Assert.IsTrue(effect.isPlaying, $"Going {direction} must not stop an active effect.");
            }
            StartDoorAudio();
            Sync(true);
            CheckDoorAudio("in");
            Assert.That(wind.timeSamples, Is.GreaterThanOrEqualTo(first), "Going in must not rewind the wind loop.");
            int inside = wind.timeSamples;
            Sync(false);
            CheckDoorAudio("out");
            Assert.That(wind.timeSamples, Is.GreaterThanOrEqualTo(inside), "Going out must not rewind the wind loop.");
            atmosphere.EnterRegion(2);
            Assert.IsFalse(figure.isPlaying || effect.isPlaying, "Real region travel still stops local voices and effects.");
        }
    }
}
#endif
