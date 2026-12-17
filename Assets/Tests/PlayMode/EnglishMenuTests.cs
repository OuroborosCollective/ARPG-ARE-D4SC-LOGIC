using System.Collections;
using System.Linq;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Owner decision 2026-12-17 (a tester asked for English): the options switch menus, buttons, hints and the HUD to
        /// English and back. Proper names stay German, and the language never touches the save or the world.
        /// </summary>
        [UnityTest]
        public IEnumerator TheOptionsSwitchMenusButtonsAndTheHudToEnglishAndBack()
        {
            _runtime.enabled = false;
            var updateHud = typeof(ArenaRuntime).GetMethod("UpdateHud", Flags);
            try
            {
                Assert.IsFalse(UiText.English, "The editor and the tests start German");
                string save = Game.Progression.SaveString();
                ulong hash = Game.ComputeWorldHash();
                updateHud.Invoke(_runtime, null);
                Assert.IsTrue(HasText("HELD"), "The German HUD shows HELD");

                _runtime.OpenMenu(ArenaRuntime.MenuSettings);
                yield return null;
                var language = FindButton("Language");
                Assert.GreaterOrEqual(((RectTransform)language.transform).rect.height, 40f, "A full-size touch target");
                StringAssert.Contains("DEUTSCH", ButtonText(language));
                Assert.AreEqual("OPTIONEN", ButtonText(FindButton("Tab" + ArenaRuntime.MenuSettings)));

                language.onClick.Invoke();
                yield return null;
                Assert.IsTrue(UiText.English);
                StringAssert.Contains("ENGLISH", ButtonText(FindButton("Language")));
                Assert.AreEqual("OPTIONS", ButtonText(FindButton("Tab" + ArenaRuntime.MenuSettings)));
                Assert.AreEqual("CAMERA BEHIND THE HERO", ButtonText(FindButton("CameraAuto")));
                StringAssert.Contains(Application.isMobilePlatform ? "Drag bottom left: move" : "WASD: move", MenuText("Help").text);
                _runtime.OpenMenu(ArenaRuntime.MenuInventory);
                yield return null;
                Assert.AreEqual("BAG", ButtonText(FindButton("Tab" + ArenaRuntime.MenuInventory)));
                _runtime.CloseMenu();
                updateHud.Invoke(_runtime, null);
                yield return null; // the replaced German HUD is destroyed at the end of the frame
                Assert.IsTrue(HasText("HERO"), "The HUD rebuilds in English");
                Assert.IsFalse(HasText("HELD"), "No German HUD label is left behind");
                Assert.AreEqual("Hunter", UiText.T("Jäger"));
                Assert.AreEqual("Back in Aschengrenze.", UiText.T("Zurück in Aschengrenze."), "Proper names stay German");
                Assert.AreEqual(save, Game.Progression.SaveString(), "The language never writes the save");
                Assert.AreEqual(hash, Game.ComputeWorldHash(), "The language never changes the world");

                _runtime.OpenMenu(ArenaRuntime.MenuSettings);
                yield return null;
                FindButton("Language").onClick.Invoke();
                yield return null;
                Assert.IsFalse(UiText.English);
                Assert.AreEqual("OPTIONEN", ButtonText(FindButton("Tab" + ArenaRuntime.MenuSettings)));
                _runtime.CloseMenu();
                updateHud.Invoke(_runtime, null);
                yield return null;
                Assert.IsTrue(HasText("HELD"), "Back to German");
                Assert.IsFalse(HasText("HERO"));
            }
            finally
            {
                UiText.SetEnglish(false, false);
            }
        }

        private static string ButtonText(Button button) => button.GetComponentInChildren<Text>(true).text;

        private bool HasText(string text) => _runtime.GetComponentsInChildren<Text>(true).Any(t => t.text == text);
    }
}
