#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        [UnityTest, Timeout(900000)]
        public IEnumerator WildwoodRoundTripKeepsTheOriginalSceneUnderHeldTouch()
        {
            Scene exterior = SceneManager.GetActiveScene();
            var sceneEvents = new List<string>();
            void Loaded(Scene scene, LoadSceneMode mode) => sceneEvents.Add("loaded " + scene.path);
            void Unloaded(Scene scene) => sceneEvents.Add("unloaded " + scene.path);
            void ActiveChanged(Scene from, Scene to) => sceneEvents.Add(from.name + " -> " + to.name);
            SceneManager.sceneLoaded += Loaded;
            SceneManager.sceneUnloaded += Unloaded;
            SceneManager.activeSceneChanged += ActiveChanged;
            try
            {
                yield return StickUntil(Vector2.right, () => Game.PlayerXmm >= 19500, "East through village");
                yield return StickUntil(Vector2.up, () => Game.PlayerZmm >= -350 || Bridge.HasValue, "North to gate");
                yield return StickUntil(Vector2.right, () => Land != null && !Busy, "Walk into Wildwood", 2400);
                Assert.IsEmpty(sceneEvents, string.Join(", ", sceneEvents));
                Assert.AreEqual(exterior, SceneManager.GetActiveScene());
                var hero = Read<Transform>("_hero");
                Physics.SyncTransforms();
                Assert.IsTrue(Physics.Raycast(hero.position + Vector3.up, Vector3.down, out var hit, 3f),
                    "The first playable forest position requires a collider.");
                Assert.AreEqual(exterior, hit.collider.gameObject.scene);
                yield return StickUntil(Vector2.left, () => Bridge.HasValue && Bridge.Value.Returning,
                    "Reverse at the forest landing", 120);
                yield return StickUntil(Vector2.left, () => !Bridge.HasValue, "Back to village", 2400);
                VillageOnly();
                Assert.AreEqual(exterior, SceneManager.GetActiveScene());
                Assert.IsEmpty(sceneEvents, string.Join(", ", sceneEvents));
                Assert.AreEqual(0, phone.TapCount);
            }
            finally
            {
                SceneManager.sceneLoaded -= Loaded;
                SceneManager.sceneUnloaded -= Unloaded;
                SceneManager.activeSceneChanged -= ActiveChanged;
            }
        }
    }
}
#endif
