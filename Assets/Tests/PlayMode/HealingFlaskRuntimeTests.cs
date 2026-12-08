using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// #277 step 1, the healing flask through the real interaction path: a new game sets out with one charge shown on the flask
    /// button, the flask control drinks it on the fixed ticks and the checkpoint knows, the restart after a defeat (the rest
    /// point) refills it with a Medium charge and says so, and a full flask refuses a brew. Rules, saves and the legacy
    /// migration are proven in HealingFlaskTests; this checks the projection and the stored checkpoint.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private string FlaskButtonText()
        {
            CallWorldInteraction("UpdateHud");
            return ((Text)WorldRuntimeField("_hudFlaskText")).text;
        }

        private void PressFlask() =>
            typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { ArenaHudControl.Flask });

        [UnityTest, Timeout(600000)]
        public IEnumerator HealingFlaskDrinksRefillsAtTheRestPointAndRefusesABrewWhenFull()
        {
            Time.timeScale = 5f;
            try
            {
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                var scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(scene.IsValid() && scene.isLoaded);
                Assert.IsTrue(SceneManager.SetActiveScene(scene));
                yield return SceneManager.UnloadSceneAsync(_scene);
                _scene = scene;
                _runtime = new GameObject("Healing_Flask_Runtime").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;

                // A new game: one Medium charge, the start flask full, shown on the flask button (a 70-unit touch target).
                Assert.IsTrue(Game.CombatV2, "A new game fights with combat v2 and its flask button");
                var flask = Game.Progression.Crafting;
                Assert.AreEqual(1, flask.FlaskCharges, "The hero sets out with one heal charge");
                Assert.AreEqual(1, flask.PotionCount(PotionType.Heal, HealingFlask.RestTier));
                Assert.AreEqual(1, flask.FlaskCapacity);
                StringAssert.StartsWith("FLASCHE", FlaskButtonText());
                StringAssert.EndsWith("1/1", FlaskButtonText());
                var layout = (ArenaHudLayout)CallWorldInteraction("CurrentHudLayout");
                Assert.GreaterOrEqual(layout.FlaskRect.height, 48f, "The flask button stays a real touch target");

                // Into the bell court, where nothing fights at the portal: the crypt kill, its loot and the passage.
                Assert.AreEqual(3, ArrangeCryptKill().Kills);
                CollectCryptLoot();
                MoveStory(0, 24000);
                CallWorldInteraction("AdvanceCrypt");
                Assert.IsTrue(Game.InCourt);
                flask = Game.Progression.Crafting;
                Assert.AreEqual(1, flask.FlaskCharges, "The charge travels with the hero");

                // Drink it through the flask control: lifted on the fixed ticks, used up on the effect tick, saved at once.
                typeof(ArenaSimulation).GetMethod("ReceiveBlowFrom", Flags).Invoke(Game,
                    new object[] { 500, Game.PlayerXmm, Game.PlayerZmm - 1000 });
                int hurt = Game.PlayerHealth;
                Assert.Less(hurt, Game.MaxPlayerHealth, "The blow got through");
                PressFlask();
                TickOnce();
                Assert.AreEqual(CombatActionKind.Drink, Game.ActionKind, "The flask control starts the drink on the next tick");
                Assert.AreEqual(1, flask.FlaskCharges, "Lifting the flask uses nothing yet");
                for (int tick = 0; tick < CombatV2Rules.Drink.Total && flask.FlaskCharges > 0; tick++) TickOnce();
                Assert.AreEqual(0, flask.FlaskCharges, "One charge is used up on the effect tick");
                Assert.AreEqual(System.Math.Min(Game.MaxPlayerHealth, hurt + 400), Game.PlayerHealth, "The Medium charge heals 400");
                StringAssert.EndsWith("0/1", FlaskButtonText());
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var drunk));
                Assert.AreEqual(0, drunk.Crafting.FlaskCharges, "The checkpoint knows the charge is gone");
                for (int tick = 0; tick < 10 && Game.ActionKind != CombatActionKind.None; tick++) TickOnce();
                PressFlask();
                TickOnce();
                Assert.AreEqual(HealingFlask.EmptyLabel, WorldRuntimeField("_message"), "An empty flask says so");
                Assert.AreEqual(CombatActionKind.None, Game.ActionKind, "and nothing is lifted");

                // The rest point: a defeat alone refills nothing; the restart at the checkpoint refills the flask for free.
                typeof(ArenaSimulation).GetMethod("ReceiveBlowFrom", Flags).Invoke(Game,
                    new object[] { 9999, Game.PlayerXmm, Game.PlayerZmm - 1000 });
                Assert.IsTrue(Game.GameOver);
                Assert.AreEqual(0, Game.Progression.Crafting.FlaskCharges, "Falling refills nothing");
                CallWorldInteraction("Restart");
                flask = Game.Progression.Crafting;
                Assert.IsTrue(Game.InCourt && !Game.GameOver && Game.PlayerHealth == Game.MaxPlayerHealth, "The hero stands up healed");
                Assert.AreEqual(1, flask.PotionCount(PotionType.Heal, HealingFlask.RestTier), "The empty slot is filled with a Medium charge");
                StringAssert.StartsWith(HealingFlask.RefilledLabel(1, 1), (string)WorldRuntimeField("_message"), "The refill is told neutrally");
                StringAssert.EndsWith("1/1", FlaskButtonText());
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var rested));
                Assert.AreEqual(1, rested.Crafting.FlaskCharges, "The refill is in the checkpoint");

                // A full flask refuses a brew and keeps every herb (no brewing station exists yet: the Core's own brew).
                flask.AddMaterial(MaterialKind.Ashenflieder, 2);
                flask.AddMaterial(MaterialKind.Glutklee, 1);
                string before = Game.Progression.SaveString();
                Assert.IsFalse(flask.BrewPotion(PotionType.Heal, 277UL), "A full flask takes no brewed heal potion");
                Assert.AreEqual(2, flask.MaterialCount(MaterialKind.Ashenflieder));
                Assert.AreEqual(1, flask.MaterialCount(MaterialKind.Glutklee));
                Assert.AreEqual(before, Game.Progression.SaveString(), "The refused brew changed nothing");
                StringAssert.EndsWith("1/1", FlaskButtonText());
            }
            finally { Time.timeScale = 1f; }
        }
    }
}
