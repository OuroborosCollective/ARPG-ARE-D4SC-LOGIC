using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public partial class EntryJourneyRuntimeTests
    {
        /// <summary>
        /// Open beta, 2026-12-16: Android warns before it ends a starving app (Application.lowMemory). The game then keeps
        /// the player's progress at once and releases assets nothing uses, so a kill right after the warning loses nothing.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator ALowMemoryWarningKeepsTheProgress()
        {
            _runtime.enabled = false;
            yield return null;
            PlayerPrefs.SetString(_keys[0], "stale"); // as if the last checkpoint were long gone
            var handler = typeof(ArenaRuntime).GetMethod("OnLowMemory", Flags);
            Assert.IsNotNull(handler, "The runtime answers Android's low-memory warning");
            handler.Invoke(_runtime, null);
            yield return null;
            string saved = PlayerPrefs.GetString(_keys[0]);
            Assert.AreNotEqual("stale", saved, "The warning writes the checkpoint at once");
            Assert.IsTrue(CharacterProgression.TryLoad(saved, out var loaded), "The written checkpoint loads");
            Assert.AreEqual(Game.Progression.StableHash, loaded.StableHash, "It holds the progress of the running game");
        }
    }
}
