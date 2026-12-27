using System;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Circuit breaker for the steps of one frame (open beta, 2026-12-16). Unity ends an Update at its first exception, so
    /// one presenter that throws every frame used to stop every later step too: the hero, the camera, the HUD and the menu
    /// froze while the Core kept ticking, and the player could neither see nor flee. Now each step is contained: its first
    /// failure of a streak is logged (and so reaches the in-game error report), after <see cref="StepTripAfter"/> failing
    /// frames in a row it rests for <see cref="StepRestSeconds"/>, then it is tried again. The other steps go on.
    /// A resting simulation step holds the world still instead of letting it run on unseen.
    /// </summary>
    public partial class ArenaRuntime
    {
        internal enum FrameStep
        {
            Watcher, ResourceLand, Input, Simulation, Road, Companion, Investigation, Rattler, VillageEconomy, Presentation, WorldTargets,
            Camera, SerachBark, SerachPresence, SerachVoice, Hud, Menu, Performance, Count,
        }

        internal const int StepTripAfter = 3;
        internal const float StepRestSeconds = 2f;
        private readonly int[] _stepFailures = new int[(int)FrameStep.Count];
        private readonly int[] _stepTrips = new int[(int)FrameStep.Count];
        private readonly float[] _stepOpenUntil = new float[(int)FrameStep.Count];

        /// <summary>How often a step's breaker opened in this session (tests and the error report read it).</summary>
        internal int FrameStepTrips(FrameStep step) => _stepTrips[(int)step];

        private bool StepClosed(FrameStep step) => Time.unscaledTime >= _stepOpenUntil[(int)step];

        private void StepOk(FrameStep step) => _stepFailures[(int)step] = 0;

        /// <summary>A failing or resting input step must not leave the last direction steering the hero (review of #432).</summary>
        private void HaltMoveInput()
        {
            if (_game != null) _game.SetMoveInput(0, 0);
            _moveWorldX = _moveWorldZ = 0;
        }

        private void StepFailed(FrameStep step, Exception error)
        {
            int i = (int)step;
            if (_stepFailures[i]++ == 0) Debug.LogException(error);
            if (_stepFailures[i] < StepTripAfter) return;
            _stepFailures[i] = 0;
            _stepTrips[i]++;
            _stepOpenUntil[i] = Time.unscaledTime + StepRestSeconds;
            Debug.LogWarning("ARE_FRAME_BREAKER open " + step + " for " + StepRestSeconds + " s after " + StepTripAfter +
                             " failing frames (trip " + _stepTrips[i] + "): " + error.GetType().Name + ": " + error.Message);
        }
    }
}
