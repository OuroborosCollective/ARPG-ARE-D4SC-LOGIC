#if UNITY_EDITOR || (UNITY_WEBGL && ASHEN_DIRECTOR_ARENA)
using System;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Scripting;

namespace AreArpg.UnityClient
{
    /// <summary>Private Director player only. The editor uses the same path for PlayMode verification.</summary>
    public sealed partial class ArenaRuntime
    {
        private const string DirectorScene = "Assets/Scenes/AshenEntry.unity";
        private const string DirectorSlot = "ARE_Director_Arena_v1";
        private bool _directorRestarting;

        // Bind the temporary slot before Awake can read a checkpoint or choose the regional slot.
        public static ArenaRuntime InstallDirectorArena()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!Application.isPlaying || !scene.isLoaded || scene.path != DirectorScene)
                throw new InvalidOperationException("Director requires the active AshenEntry scene.");
            // Unity can create service objects during scene handover. Only one game may own the slot.
            if (FindAnyObjectByType<ArenaRuntime>(FindObjectsInactive.Include) != null)
                throw new InvalidOperationException("Director cannot replace an existing runtime.");

            foreach (string suffix in new[] { "", "_backup", "_regional_v1", "_regional_v1_backup" })
                PlayerPrefs.DeleteKey(DirectorSlot + suffix);
            PlayerPrefs.Save();

            var root = new GameObject("ARE_ARPG_Runtime");
            root.SetActive(false);
            var runtime = root.AddComponent<ArenaRuntime>();
            runtime.EditorTestSaveKey = DirectorSlot;
            root.SetActive(true);
            if (runtime._storageFault || runtime._game == null)
                throw new InvalidOperationException("Director failed to start the crypt.");
            runtime.LogDirectorState("ARE_DIRECTOR_ARENA_READY");
            return runtime;
        }

        // Reload the empty entry scene so equipment, menus, queued touches and world objects all restart.
        // Consume a second request during the handover without creating a second game.
        [Preserve]
        public void DirectorArenaRestart(string ignored)
        {
            if (EditorTestSaveKey != DirectorSlot || _directorRestarting || gameObject.scene.path != DirectorScene) return;
            _directorRestarting = true;
            enabled = false;
            // The new copy must not coexist with another scene with the same path. Give teardown
            // an empty, temporary destination, including for objects spawned during OnDestroy.
            Scene oldWorld = gameObject.scene;
            Scene transition = SceneManager.CreateScene("DirectorArenaTransition");
            if (!SceneManager.SetActiveScene(transition))
                throw new InvalidOperationException("Director cannot prepare the next round.");
            Debug.Log($"ARE_DIRECTOR_ARENA_RESTART old={oldWorld.handle} transition={transition.handle}");
            SceneManager.UnloadSceneAsync(oldWorld).completed += _ => LoadDirectorEntry(transition);
        }

        private static void LoadDirectorEntry(Scene transition)
        {
            SceneManager.LoadSceneAsync(DirectorScene, LoadSceneMode.Additive).completed += _ =>
            {
                Scene entry = SceneManager.GetSceneByPath(DirectorScene);
                if (!entry.isLoaded || !SceneManager.SetActiveScene(entry))
                    throw new InvalidOperationException("Director cannot activate AshenEntry.");
                Debug.Log($"ARE_DIRECTOR_ARENA_ENTRY scene={entry.handle} transition={transition.handle}");
                SceneManager.UnloadSceneAsync(transition).completed += unused => InstallDirectorArena();
            };
        }

        [Preserve]
        public void DirectorArenaStatus(string ignored)
        {
            if (EditorTestSaveKey == DirectorSlot && !_directorRestarting && !_storageFault)
                LogDirectorState("ARE_DIRECTOR_ARENA_STATE");
        }

        private void LogDirectorState(string label)
        {
            int enemies = 0, foeHp = 0;
            foreach (var monster in _game.Monsters)
                if (!monster.IsDead) { ++enemies; foeHp += monster.Health; }
            Debug.Log($"{label} tickMs={ArenaSimulation.TickMs} tick={_game.CurrentTick} hp={_game.PlayerHealth}" +
                      $" x={_game.PlayerXmm} z={_game.PlayerZmm} enemies={enemies} foeHp={foeHp}" +
                      $" kills={_game.Kills} hash={_game.ComputeWorldHash():x16}");
        }
    }
}
#endif
