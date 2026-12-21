using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        private string[] FilmButtons() => _runtime.GetComponentsInChildren<Button>(false)
            .Select(b => b.name).Where(n => n.StartsWith("Film_F", System.StringComparison.Ordinal)).ToArray();

        [UnityTest]
        public IEnumerator AshenFilmOwnsSubmitAndRestoresChronicleSelection()
        {
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            FindButton("ChronicleFilms").onClick.Invoke();
            yield return null;

            var film = FindButton("Film_F04");
            var back = FindButton("FilmBack");
            var events = EventSystem.current;
            Assert.IsTrue(back.IsInteractable());
            events.SetSelectedGameObject(film.gameObject);
            ExecuteEvents.Execute(film.gameObject, new BaseEventData(events), ExecuteEvents.submitHandler);

            var close = FindButton("FilmClose");
            Assert.AreSame(close.gameObject, events.currentSelectedGameObject);
            Assert.IsFalse(back.IsInteractable());
            var move = new AxisEventData(events) { moveDir = MoveDirection.Down };
            ExecuteEvents.Execute(close.gameObject, move, ExecuteEvents.moveHandler);
            Assert.AreSame(close.gameObject, events.currentSelectedGameObject);

            ExecuteEvents.Execute(close.gameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
            yield return null;

            Assert.AreSame(film.gameObject, events.currentSelectedGameObject);
            Assert.IsTrue(back.IsInteractable());
            Assert.AreEqual(ArenaRuntime.MenuQuests, _runtime.MenuTab);
            _runtime.CloseMenu();
        }

        [UnityTest]
        public IEnumerator AshenFilmStartShowsOnlyThePrologueAndPreservesTheSave()
        {
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            var before = Game.Progression.SaveString();
            var hash = Game.ComputeWorldHash();
            var tick = Game.CurrentTick;
            var button = FindButton("ChronicleFilms");
            Assert.GreaterOrEqual(((RectTransform)button.transform).rect.height, 40f);
            button.onClick.Invoke();
            yield return null;
            CollectionAssert.AreEqual(new[] { "Film_F04" }, FilmButtons());
            FindButton("FilmBack").onClick.Invoke();
            yield return null;
            Assert.AreEqual(ArenaRuntime.MenuQuests, _runtime.MenuTab);
            Assert.AreEqual(tick, Game.CurrentTick);
            Assert.AreEqual(before, Game.Progression.SaveString());
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            _runtime.CloseMenu();
        }

        [UnityTest]
        public IEnumerator AshenFilmSafeSealDoesNotExposeTheTrapOrTheBrand()
        {
            yield return CompleteSupplyJourney();
            MoveStory(0, 24000); TravelStory(); MoveStory(0, 0); MoveStory(-6500, 0);
            yield return StoryAction(HungerAction.StoreBandage);
            MoveStory(0, 0); MoveStory(0, -3000); MoveStory(6500, -3000);
            yield return StoryAction(HungerAction.StoreTracks);
            MoveStory(0, -3000); MoveStory(0, 18000);
            yield return StoryAction(HungerAction.InspectSeal);
            yield return StoryAction(HungerAction.OpenSeal);
            Assert.AreEqual(SealApproach.Investigated, Game.Progression.Investigation.Approach);
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            FindButton("ChronicleFilms").onClick.Invoke();
            yield return null;
            CollectionAssert.DoesNotContain(FilmButtons(), "Film_F10", "Do not reveal the trace before its examination");
            _runtime.CloseMenu();
            yield return null;
            MoveStory(0, 24000); TravelStory(); MoveStory(0, 15000);
            yield return StoryAction(HungerAction.InspectCryptTrace);
            Assert.IsTrue(Game.Progression.Investigation.TraceFound);
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            FindButton("ChronicleFilms").onClick.Invoke();
            yield return null;
            var films = FilmButtons();
            CollectionAssert.Contains(films, "Film_F09");
            CollectionAssert.Contains(films, "Film_F10");
            CollectionAssert.DoesNotContain(films, "Film_F11");
            CollectionAssert.DoesNotContain(films, "Film_F12");
            CollectionAssert.DoesNotContain(films, "Film_F32");
            CollectionAssert.DoesNotContain(films, "Film_F36");
            _runtime.CloseMenu();
        }

        [UnityTest]
        public IEnumerator AshenFilmPrologueDecodesPictureAndAudioAndCanBeDismissed()
        {
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            var tick = Game.CurrentTick;
            var before = Game.Progression.SaveString();
            var hash = Game.ComputeWorldHash();
            FindButton("ChronicleFilms").onClick.Invoke();
            yield return null;
            FindButton("Film_F04").onClick.Invoke();
            yield return null;
            var picture = _runtime.GetComponentsInChildren<RawImage>().Single(t => t.name == "FilmPicture");
            var player = picture.GetComponentInParent<UnityEngine.Video.VideoPlayer>();
            Assert.IsNotNull(player);
            double until = Time.realtimeSinceStartupAsDouble + 20;
            while (player != null && (!picture.enabled || player.frame < 2) && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            Assert.IsTrue(picture.enabled && player.frame >= 2, "Decoded frames must actually advance");
            Assert.IsNotNull(picture.texture);
            Assert.AreEqual(960, picture.texture.width);
            Assert.AreEqual(540, picture.texture.height);
            Assert.AreEqual(1, player.audioTrackCount);
            Assert.AreEqual(2, player.GetAudioChannelCount(0));
            Assert.AreEqual(48000, player.GetAudioSampleRate(0));
            FindButton("FilmClose").onClick.Invoke();
            yield return null;
            Assert.IsTrue(player == null);
            Assert.AreEqual(ArenaRuntime.MenuQuests, _runtime.MenuTab);
            CollectionAssert.AreEqual(new[] { "Film_F04" }, FilmButtons());
            Assert.AreEqual(tick, Game.CurrentTick);
            Assert.AreEqual(before, Game.Progression.SaveString());
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            _runtime.CloseMenu();
        }

        [UnityTest]
        public IEnumerator AshenFilmBrokenSealWaitsForSpentTrapAndDiscoveredTrace()
        {
            yield return CompleteSupplyJourney();
            MoveStory(0, 24000); TravelStory(); MoveStory(0, 18000);
            yield return StoryAction(HungerAction.InspectSeal);
            yield return StoryAction(HungerAction.BreakSeal);
            MoveStory(0, 24000); TravelStory(); MoveStory(0, -3000);
            Assert.Greater(Game.Progression.Investigation.TrapTicks, 0);
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            FindButton("ChronicleFilms").onClick.Invoke();
            yield return null;
            CollectionAssert.DoesNotContain(FilmButtons(), "Film_F11");
            _runtime.CloseMenu();
            yield return null;
            for (int i = 0; i < 15; i++) Game.Step();
            Assert.AreEqual(-1, Game.Progression.Investigation.TrapTicks);
            MoveStory(0, 15000);
            yield return StoryAction(HungerAction.InspectCryptTrace);
            Assert.IsTrue(Game.Progression.Investigation.TraceFound);
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            FindButton("ChronicleFilms").onClick.Invoke();
            yield return null;
            CollectionAssert.Contains(FilmButtons(), "Film_F11");
            CollectionAssert.DoesNotContain(FilmButtons(), "Film_F10");
            CollectionAssert.DoesNotContain(FilmButtons(), "Film_F12");
            _runtime.CloseMenu();
        }

        [UnityTest]
        public IEnumerator AshenFilmRoyalBrandRequiresPersonalReportToIlyan()
        {
            yield return RattlerDenUsesBlindCombatAndPersistsTheRoyalBrand();
            Assert.IsTrue(Game.Progression.Rattler.BrandExamined);
            Assert.IsFalse(Game.Progression.Rattler.Reported);
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            FindButton("ChronicleFilms").onClick.Invoke();
            yield return null;
            CollectionAssert.DoesNotContain(FilmButtons(), "Film_F12");
            _runtime.CloseMenu();
            yield return null;
            for (int act = 6; act >= 3; act--) { MoveStory(0, -24000); TravelStory(); }
            Assert.AreEqual(2, Game.Progression.EntryAct);
            var ilyan = Game.Npcs.Find(n => n.Id == 0);
            Assert.IsNotNull(ilyan);
            MoveStory(ilyan.Xmm, ilyan.Zmm);
            yield return StoryAction(HungerAction.ReportRoyalBrand);
            Assert.IsTrue(Game.Progression.Rattler.Reported);
            Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), NativeJourneyMaps, out var saved));
            Assert.IsTrue(saved.Rattler.Reported && saved.Rattler.BrandExamined);
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            FindButton("ChronicleFilms").onClick.Invoke();
            yield return null;
            CollectionAssert.Contains(FilmButtons(), "Film_F12");
            CollectionAssert.DoesNotContain(FilmButtons(), "Film_F11");
            CollectionAssert.DoesNotContain(FilmButtons(), "Film_F32");
            var unchanged = Game.Progression.SaveString();
            FindButton("Film_F12").onClick.Invoke();
            yield return null;
            var picture = _runtime.GetComponentsInChildren<RawImage>().Single(t => t.name == "FilmPicture");
            var player = picture.GetComponentInParent<UnityEngine.Video.VideoPlayer>();
            Assert.IsNotNull(player);
            double until = Time.realtimeSinceStartupAsDouble + 42;
            long lastFrame = -1;
            while (player != null && Time.realtimeSinceStartupAsDouble < until)
            {
                if (picture.enabled && picture.texture != null) lastFrame = System.Math.Max(lastFrame, player.frame);
                yield return null;
            }
            Assert.GreaterOrEqual(lastFrame, 400, "The 18-second F12 story cut must reach Ilyan");
            Assert.IsTrue(player == null, "The overlay must close at the end of the film");
            Assert.AreEqual(unchanged, Game.Progression.SaveString());
            CollectionAssert.Contains(FilmButtons(), "Film_F12");
            _runtime.CloseMenu();
        }
    }
}
