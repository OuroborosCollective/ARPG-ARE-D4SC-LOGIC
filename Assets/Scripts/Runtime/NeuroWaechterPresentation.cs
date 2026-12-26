using UnityEngine;
using UnityEngine.Profiling;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Feeds the Neuro-Wächter from the running game: every frame its duration, the memory in use and the hero against the Core;
    /// every checkpoint the result of the save readback the game already does; every scenery build the area; the city's art
    /// binding. Reading the snapshot (NeuroWaechter.Active.Snapshot()) is the query; nothing here changes the game.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        private NeuroWaechter _neuro;
        internal NeuroWaechter Neuro => _neuro ?? (_neuro = new NeuroWaechter(Application.persistentDataPath));

        private void UpdateNeuroWaechter()
        {
            Neuro.ObserveFrame(Time.unscaledDeltaTime, Profiler.GetTotalAllocatedMemoryLong());
            if (_game != null && _hero != null && !_game.GameOver)
            {
                long x = _game.PlayerXmm, z = _game.PlayerZmm;
                if (OpenWorldPilotRuntimeEnabled)
                {
                    var pose = AreArpg.Core.OpenWorldPilotProjection.Capture(_game);
                    if (pose.HasWorldPose) { x = pose.WorldXmm; z = pose.WorldZmm; }
                }
                Neuro.ObservePresentation(x / 1000f, z / 1000f, _hero.position.x, _hero.position.z);
            }
        }

        private void ReportNeuroSave(bool readsBack)
        {
            if (readsBack) { if (Neuro.Node(NeuroWaechter.Spielstand).Zustand != NeuroZustand.Ok) Neuro.Report(NeuroWaechter.Spielstand, NeuroZustand.Ok, "Spielstand liest sich zurück"); }
            else Neuro.Report(NeuroWaechter.Spielstand, NeuroZustand.Fehler, "Spielstand liest sich nach dem Schreiben nicht zurück");
        }

        private void ReportNeuroRegion()
        {
            if (_game == null) return;
            Neuro.Report(NeuroWaechter.Region, NeuroZustand.Ok, "Gebiet " + _game.CurrentAreaId + " · " + _game.ChapterName);
        }

        private void ReportNeuroArt(string what, bool bound)
        {
            if (bound) { if (Neuro.Node(NeuroWaechter.Kunst).Zustand != NeuroZustand.Ok) Neuro.Report(NeuroWaechter.Kunst, NeuroZustand.Ok, what + " gebunden"); }
            else Neuro.Report(NeuroWaechter.Kunst, NeuroZustand.Warnung, what + " fehlt, Platzhalter");
        }
    }
}
