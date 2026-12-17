using System.Collections;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Issue #337 (owner 2026-12-14): an error in the running game lands in the report; OPTIONEN shows how many are kept,
        /// TEILEN hands the report to the share sheet, LÖSCHEN empties it. Reading or sharing never touches the save or the world.
        /// </summary>
        [UnityTest]
        public IEnumerator AnErrorInTheGameCanBeSharedAndClearedFromTheOptions()
        {
            _runtime.enabled = false;
            string shared = null;
            ArenaRuntime.FehlerberichtShareOverride = text => { shared = text; return true; };
            try
            {
                _runtime.ClearFehlerbericht();
                LogAssert.Expect(LogType.Error, "Fehlerbericht-Probe: Wildwood binding failed");
                Debug.LogError("Fehlerbericht-Probe: Wildwood binding failed");
                yield return null;
                Assert.AreEqual(1, _runtime.Fehler.Count, "The running game keeps the error");

                string save = Game.Progression.SaveString();
                ulong hash = Game.ComputeWorldHash();
                _runtime.OpenMenu(ArenaRuntime.MenuSettings);
                yield return null;
                StringAssert.Contains("1 Fehler gespeichert", MenuText("FehlerberichtStatus").text);
                foreach (string name in new[] { "FehlerberichtTeilen", "FehlerberichtKopieren", "FehlerberichtLoeschen" })
                    Assert.GreaterOrEqual(((RectTransform)FindButton(name).transform).rect.height, 44f, name + " is a full-size touch target");

                FindButton("FehlerberichtTeilen").onClick.Invoke();
                yield return null;
                Assert.IsNotNull(shared, "TEILEN opens the share sheet");
                StringAssert.Contains("ASHEN CRYPT FEHLERBERICHT", shared);
                StringAssert.Contains("Fehlerbericht-Probe: Wildwood binding failed", shared);
                StringAssert.Contains("Akt " + Game.Progression.EntryAct, shared);
                StringAssert.Contains(ArenaRuntime.DisplayChapterName(Game), shared);
                StringAssert.DoesNotContain(save, shared, "The save game never leaves the device");

                FindButton("FehlerberichtLoeschen").onClick.Invoke();
                yield return null;
                Assert.AreEqual(0, _runtime.Fehler.Count);
                StringAssert.Contains("keine Fehler gespeichert", MenuText("FehlerberichtStatus").text);
                Assert.IsFalse(FindButton("FehlerberichtLoeschen").interactable, "Nothing left to clear");
                Assert.AreEqual(save, Game.Progression.SaveString(), "Sharing and clearing never write the save");
                Assert.AreEqual(hash, Game.ComputeWorldHash(), "Sharing and clearing never change the world");
                _runtime.CloseMenu();
            }
            finally
            {
                ArenaRuntime.FehlerberichtShareOverride = null;
            }
        }
    }
}
