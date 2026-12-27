using System.Collections;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        private const string FolioArtPath = "ARE/Waybook/";
        private static readonly string[] FolioArt =
        {
            "Scholar", "SamuraiWarrior", "Hunter", "Huntress", "LittleDemon", "SkullBearer",
            "InfernalDeathKnight", "HellbornWarlord", "InfernalDestroyer", "InfernalArchmage",
            "InfernalVoidheart", "InfernalKing"
        };

        private static void CheckWaybookMask(AshenAtmosphere audio, string field, string key)
        {
            var system = (ParticleSystem)typeof(AshenAtmosphere).GetField(field, Flags).GetValue(audio);
            var props = new MaterialPropertyBlock();
            system.GetComponent<ParticleSystemRenderer>().GetPropertyBlock(props);
            var fallback = (Texture2D)typeof(AshenAtmosphere).GetField("_particleTexture", Flags).GetValue(audio);
            var mask = key == null ? null : Resources.Load<Texture2D>(FolioArtPath + key);
            Assert.AreSame(mask ? mask : fallback, props.GetTexture("_MainTex"));
        }

        [UnityTest]
        public IEnumerator WaybookPagesAreReachableAndReadOnly()
        {
            _runtime.OpenMenu(ArenaRuntime.MenuQuests);
            yield return null;
            var tick = Game.CurrentTick;
            var save = Game.Progression.SaveString();
            var hash = Game.ComputeWorldHash();
            FindButton("Waybook").onClick.Invoke();
            yield return null;
            var page = Resources.Load<Texture2D>(FolioArtPath + "Paper");
            if (page)
            {
                var background = _runtime.GetComponentsInChildren<RawImage>().Single(t => t.name == "WaybookPaper");
                Assert.AreSame(page, background.texture);
                Assert.IsFalse(background.raycastTarget);
            }
            var fallen = Resources.Load<Texture2D>(FolioArtPath + "Undead");
            if (fallen)
            {
                var hud = (GameObject)typeof(ArenaRuntime).GetField("_hudDefeat", Flags).GetValue(_runtime);
                var emblem = hud.GetComponentsInChildren<RawImage>(true).Single(t => t.name == "FallenPortrait");
                Assert.AreSame(fallen, emblem.texture);
                Assert.IsFalse(emblem.raycastTarget);
                Assert.LessOrEqual(-emblem.rectTransform.anchoredPosition.y + emblem.rectTransform.sizeDelta.y,
                    -hud.GetComponentsInChildren<Image>(true).Single(t=>t.name=="Panel").rectTransform.anchoredPosition.y);
            }
            for (int i = 0; i < FolioArt.Length; i++)
            {
                var detail = _runtime.GetComponentsInChildren<Text>().Single(t => t.name == "WaybookHint");
                Assert.IsFalse(string.IsNullOrWhiteSpace(detail.text));
                Assert.LessOrEqual(detail.preferredHeight, detail.rectTransform.rect.height + 1);
                var art = _runtime.GetComponentsInChildren<RawImage>().Single(t => t.name == "WaybookPlate");
                Assert.IsFalse(art.raycastTarget);
                var source = Resources.Load<Texture2D>(FolioArtPath + FolioArt[i]);
                Assert.AreEqual(source != null, art.enabled);
                if (source)
                {
                    Assert.AreSame(source, art.texture);
                    Assert.AreEqual(320, source.width);
                    Assert.AreEqual(400, source.height);
                }
                Assert.GreaterOrEqual(((RectTransform)FindButton("WaybookNext").transform).rect.height, 40);
                FindButton("WaybookNext").onClick.Invoke();
                yield return null;
            }
            FindButton("WaybookPrev").onClick.Invoke();
            yield return null;
            var last = _runtime.GetComponentsInChildren<RawImage>().Single(t => t.name == "WaybookPlate");
            Assert.AreSame(Resources.Load<Texture2D>(FolioArtPath + "InfernalKing"), last.texture);
            FindButton("WaybookBack").onClick.Invoke();
            yield return null;
            Assert.IsTrue(FindButton("ChronicleFilms").IsInteractable());
            Assert.AreEqual(save, Game.Progression.SaveString());
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            Assert.AreEqual(tick, Game.CurrentTick);
            _runtime.CloseMenu();
        }

        [UnityTest]
        public IEnumerator WaybookArrivalFollowsEverySpeakerWithoutChangingTheLine()
        {
            _runtime.enabled = false;
            UseDeviceFrameClock();
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000);
            TravelStoryWithArrivalScene();
            _runtime.enabled = true;
            yield return null;
            yield return null;
            var tick = Game.CurrentTick;
            UseFrameClock(.25f);
            var portraits = new[] { "Elder", "Adventuress", "Dorn" };
            var step = typeof(ArenaRuntime).GetMethod("AdvanceArrivalScene", Flags);
            foreach (var line in ArrivalScene.Lines)
            {
                var group = (GameObject)typeof(ArenaRuntime).GetField("_sceneRoot", Flags).GetValue(_runtime);
                var image = group.GetComponentsInChildren<RawImage>().Single(q => q.name == "SpeakerPortrait");
                var text = (Text)typeof(ArenaRuntime).GetField("_sceneText", Flags).GetValue(_runtime);
                Assert.AreEqual(line.Text, text.text);
                var source = Resources.Load<Texture2D>(FolioArtPath + portraits[line.SpeakerId]);
                Assert.AreEqual(source != null, image.enabled);
                Assert.AreSame(source, image.texture);
                Assert.IsFalse(image.raycastTarget);
                if (source) Assert.LessOrEqual(image.rectTransform.anchoredPosition.x + image.rectTransform.sizeDelta.x, text.rectTransform.anchoredPosition.x);
                Assert.AreEqual(tick, Game.CurrentTick);
                yield return new WaitForSeconds(.65f);
                step.Invoke(_runtime, null);
                yield return null;
            }
            Assert.IsFalse(_runtime.SceneOpen);
            Assert.IsFalse(Game.ArrivalScenePending);
        }

        [UnityTest]
        public IEnumerator WaybookMusicFollowsRegionsWithoutAddingVoices()
        {
            _runtime.enabled = false;
            var audio = _runtime.GetComponentInChildren<AshenAtmosphere>();
            var voices = audio.GetComponentsInChildren<AudioSource>().Where(s => s.name.StartsWith("Music ")).ToArray();
            Assert.AreEqual(2, voices.Length);
            var before = Game.ComputeWorldHash();
            var ids = new[] { 2, 21, 8, 10, 12, 11, 9 };
            var expected = new[] { "Hearth", "Market", "Grove", "Quay", "Limestone", "Grove", "Limestone" };
            for (int i = 0; i < ids.Length; i++)
            {
                audio.EnterRegion(ids[i]);
                yield return null;
                var src = (AudioSource)typeof(AshenAtmosphere).GetField("_musicA", Flags).GetValue(audio);
                var song = Resources.Load<AudioClip>(FolioArtPath + expected[i]);
                if (song)
                {
                    Assert.AreSame(song, src.clip);
                    Assert.IsTrue(src.loop && src.isPlaying);
                    Assert.AreEqual(AudioClipLoadType.Streaming, song.loadType);
                    Assert.Greater(song.length, 100f);
                }
                else Assert.IsFalse(voices.Any(s => s.clip != null && s.clip.name == expected[i]));
            }
            var groups = audio.GetComponentsInChildren<ParticleSystem>().Length;
            audio.EnterRegion(12);
            CheckWaybookMask(audio, "_ash", "Ember");
            audio.EnterRegion(8);
            CheckWaybookMask(audio, "_ash", "Leaves");
            CheckWaybookMask(audio, "_dust", "Mist");
            audio.EnterRegion(4);
            CheckWaybookMask(audio, "_ash", null);
            CheckWaybookMask(audio, "_dust", "Mill");
            audio.EnterRegion(9);
            CheckWaybookMask(audio, "_dust", "Cave");
            audio.EnterRegion(2);
            CheckWaybookMask(audio, "_dust", "Mist");
            audio.EnterRegion(21);
            CheckWaybookMask(audio, "_dust", null);
            Assert.AreEqual(groups, audio.GetComponentsInChildren<ParticleSystem>().Length);
            Assert.AreEqual(before, Game.ComputeWorldHash());
            Assert.AreEqual(13, audio.GetComponentsInChildren<AudioSource>().Length);
        }
    }
}

