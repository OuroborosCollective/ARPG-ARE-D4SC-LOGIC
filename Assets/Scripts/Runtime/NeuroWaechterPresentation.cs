using UnityEngine;
using PilotSpace = AreArpg.Core.OpenWorldPilotProjection.Space;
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
                Vector3 expected = new Vector3(_game.PlayerXmm * .001f, 0f, _game.PlayerZmm * .001f);
                if (OpenWorldPilotRuntimeEnabled)
                {
                    var pose = AreArpg.Core.OpenWorldPilotProjection.Capture(_game);
                    var world = new Vector3(pose.WorldXmm * .001f, 0f, pose.WorldZmm * .001f);
                    // Update samples the hero before BeginExteriorUpdate restores the local frame.
                    switch (pose.Location)
                    {
                        case PilotSpace.BellCourt:
                        case PilotSpace.Village:
                        case PilotSpace.AshRoad:
                        case PilotSpace.OldMill:
                            // Match PresentExterior, including the walk while the local actor is parked.
                            if (_entryProfile && _resourceLand == null && _game.Progression.EntryAct != 0 &&
                                pose.HasWorldPose && _exteriorOrigin != null)
                                expected = world;
                            break;
                        case PilotSpace.AschenzollStation:
                        case PilotSpace.RotwellenHarbour:
                        case PilotSpace.NorthTransit:
                        case PilotSpace.RoadTransit:
                        case PilotSpace.Reisewald:
                        case PilotSpace.CityTransit:
                        case PilotSpace.ImmergruenTown:
                        case PilotSpace.AlchemistHut:
                            // Compare against the independent Core point, never a
                            // conversion back through the surface under observation.
                            if (pose.HasWorldPose && _entryProfile) expected = world;
                            break;
                        case PilotSpace.MansionInteriorInstance:
                            expected = ResourceLandOffset + new Vector3(pose.LocalXmm * .001f, 0f, pose.LocalZmm * .001f);
                            break;
                        case PilotSpace.BridgeTransit:
                        case PilotSpace.WildwoodExterior:
                        case PilotSpace.CliffApproach:
                        case PilotSpace.UpperCliffApproach:
                        case PilotSpace.BlackCityTechnical:
                        case PilotSpace.HiddenFjordTechnical:
                            expected = world;
                            break;
                    }
                }
                Neuro.ObservePresentation(expected.x, expected.z, _hero.position.x, _hero.position.z);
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
