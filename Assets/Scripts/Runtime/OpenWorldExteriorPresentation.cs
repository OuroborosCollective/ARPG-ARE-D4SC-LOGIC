using AreArpg.Core;
using UnityEngine;
using Exterior = AreArpg.Core.OpenWorldPilotProjection;

namespace AreArpg.UnityClient
{
    // Core movement stays on the original map. Resolve the fixed frame from
    // that map or from the end that owns a connector, including cold returns.
    internal static class RegionalExteriorFrame
    {
        internal static bool TryGet(ArenaSimulation game, Exterior.Space location,
            out Vector3 origin, out Quaternion rotation)
        {
            origin = Vector3.zero;
            rotation = Quaternion.identity;
            switch (location)
            {
                case Exterior.Space.NorthTransit:
                    // On the way out the connector already uses absolute positions.
                    var visit = game.Progression.PilotNorthVisit;
                    if (!visit.HasValue || !visit.Value.Returning) return false;
                    if (visit.Value.Spoke == OpenWorldPilotSpoke.South) goto case Exterior.Space.RotwellenHarbour;
                    goto case Exterior.Space.AschenzollStation;
                case Exterior.Space.RoadTransit:
                    if (game.Progression.PilotRoadTransit?.Returning == true) goto case Exterior.Space.Reisewald;
                    goto case Exterior.Space.AschenzollStation;
                case Exterior.Space.CityTransit:
                case Exterior.Space.AlchemistHut:
                    if (game.Progression.PilotCityTransit?.Returning == true) goto case Exterior.Space.ImmergruenTown;
                    goto case Exterior.Space.Reisewald;
                case Exterior.Space.AschenzollStation:
                    origin = OpenWorldPilotNorthSurface.StationOrigin;
                    return true;
                case Exterior.Space.RotwellenHarbour:
                    origin = OpenWorldPilotNorthSurface.FjordOrigin;
                    // The authored axes map (x, z) to (-z, x).
                    const float halfRoot = .7071067811865475f;
                    rotation = new Quaternion(0, -halfRoot, 0, halfRoot);
                    return true;
                case Exterior.Space.Reisewald:
                    origin = OpenWorldPilotRoadSurface.RoadOrigin;
                    return true;
                case Exterior.Space.ImmergruenTown:
                    origin = OpenWorldPilotCitySurface.CityOrigin;
                    rotation = new Quaternion(0, 1, 0, 0);
                    return true;
                default:
                    return false;
            }
        }
    }

    public sealed partial class ArenaRuntime
    {
        // A single, unit-scale origin for all visible parts of the current
        // area, including both sides of each adjoining path. Neither actors
        // nor the camera use the chart derivative as a ground velocity.
        private Transform _exteriorOrigin;
        private bool _nativeCombatEffectFrame;
        private WorldHorizon _exteriorHorizon;
        private bool _refreshExteriorSite;

        internal Transform ExteriorOrigin => _exteriorOrigin;
        private static float ExteriorBearing(Exterior.Space area) =>
            area == Exterior.Space.BellCourt ? 90f : 0f;

        private static bool Neighbours(Exterior.Space a, Exterior.Space b) =>
            (a == Exterior.Space.BellCourt && b == Exterior.Space.Village) ||
            (a == Exterior.Space.Village && b == Exterior.Space.AshRoad) ||
            (a == Exterior.Space.AshRoad && b == Exterior.Space.OldMill);

        private static Vector3 ExteriorTranslation(Exterior.Pose p, Quaternion bearing)
        {
            var native = new Vector3(p.LocalXmm, p.LocalYmm, p.LocalZmm) * .001f;
            var world = new Vector3(p.WorldXmm, p.WorldYmm, p.WorldZmm) * .001f;
            return world - bearing * native;
        }

        // Resolve an accepted impact in its own exterior chart, even when the
        // live origin was cleared for this simulation tick or a gate is crossed later in the frame.
        internal static Vector3 DisplayExteriorImpactPoint(ArenaSimulation game, Vector3 native)
        {
            if (game == null) return native;
            var pose = Exterior.Capture(game);
            if (pose.HasWorldPose && RegionalExteriorFrame.TryGet(game, pose.Location, out var origin, out var rotation))
                return origin + rotation * native;
            if (!pose.HasWorldPose || (pose.Location != Exterior.Space.BellCourt &&
                pose.Location != Exterior.Space.Village && pose.Location != Exterior.Space.AshRoad &&
                pose.Location != Exterior.Space.OldMill)) return native;
            Quaternion bearing = Quaternion.Euler(0, ExteriorBearing(pose.Location), 0);
            return bearing * native + ExteriorTranslation(pose, bearing);
        }

        private Vector3 CombatFxPoint(Vector3 native) =>
            _nativeCombatEffectFrame && _resourceLand == null ? DisplayExteriorImpactPoint(_game, native) : native;

        private Vector3 CombatFxDirection(Vector3 native) =>
            _nativeCombatEffectFrame && _resourceLand == null
                ? DisplayExteriorImpactPoint(_game, native) - DisplayExteriorImpactPoint(_game, Vector3.zero)
                : native;

        private bool ExteriorJoin(ArenaSimulation next, out float turn, out Vector3 shift)
        {
            shift = Vector3.zero;
            turn = 0f;
            if (!OpenWorldPilotRuntimeEnabled || !_entryProfile || _resourceLand != null) return false;
            var a = Exterior.Capture(_game);
            var b = Exterior.Capture(next);
            if (!a.HasWorldPose || !b.HasWorldPose ||
                !(Neighbours(a.Location, b.Location) || Neighbours(b.Location, a.Location))) return false;
            turn = ExteriorBearing(a.Location) - ExteriorBearing(b.Location);
            Quaternion source = Quaternion.Euler(0, ExteriorBearing(a.Location), 0);
            Quaternion destination = Quaternion.Euler(0, ExteriorBearing(b.Location), 0);
            shift = Quaternion.Inverse(destination) *
                (ExteriorTranslation(a, source) - ExteriorTranslation(b, destination));
            return true;
        }

        // Update reads and writes native coordinates, including the cached
        // camera obstacles and the walk surface matrices. LateUpdate and the
        // submitted image share a single scene transform. No per-mesh scaling.
        private void BeginExteriorUpdate()
        {
            if (_exteriorOrigin == null) return;
            if (_cameraRig != null) _cameraRig.SetExteriorOrigin(null);
            _exteriorOrigin.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (_refugeFlora != null) _refugeFlora.SetWheelDisplay(Matrix4x4.identity);
        }

        private void OnDisable()
        {
            BeginExteriorUpdate();
            if (_atmosphere != null) _atmosphere.SetMillDisplay(Matrix4x4.identity);
        }

        // The two old checkpoints do not describe the same point. Keep the
        // district and its save owner until the player reaches the other end.
        private bool OnPilgrimPath => OpenWorldPilotRuntimeEnabled && _entryProfile &&
            _game != null && _game.Progression.PilgrimWalk.HasValue;
        private static bool PilgrimHudControl(ArenaHudControl c) =>
            c == ArenaHudControl.MenuCharacter || c == ArenaHudControl.MenuInventory ||
            c == ArenaHudControl.MenuQuests || c == ArenaHudControl.MenuSettings ||
            c == ArenaHudControl.CameraCloser || c == ArenaHudControl.CameraFarther || c == ArenaHudControl.CameraReset;
        private bool _pilgrimMoved;
        private bool _pilgrimDirty;
        private long _pilgrimStepXmm, _pilgrimStepZmm;

        // Only the two endpoints of the displayed step. The parked Core
        // district retains its original tick and position throughout the walk.
        private Vector3? _pilgrimStepFrom;
        private ulong? _pilgrimLandingTick;

        private Vector3 PilgrimFoot()
        {
            var pose = Exterior.Capture(_game);
            var foot = new Vector3(pose.LocalXmm, pose.LocalYmm, pose.LocalZmm) * .001f;
            if (_gateBend != null && pose.WorldZmm <= OpenWorldPilotPilgrimWalk.CourtEdgeZmm)
            {
                var world = new Vector3(pose.WorldXmm, pose.WorldYmm, pose.WorldZmm) * .001f;
                foot.y += CourtFootOffset(world);
            }
            else if (pose.WorldZmm >= OpenWorldPilotPilgrimWalk.VillageEdgeZmm &&
                VillageFootHeight(pose.WorldXmm * .001f, pose.WorldZmm * .001f, out float villageY))
            {
                // The parked district can still be the court. Apply only the
                // measured displacement, in the same frame as the current foot.
                foot.y += villageY - pose.WorldYmm * .001f;
            }
            return foot;
        }

        private bool HandlePilgrimGate()
        {
            if (!OpenWorldPilotRuntimeEnabled || !_entryProfile) return false;
            bool village = _game.AtVillageCourtGate;
            if (!village)
            {
                if (!_game.InCourt || _game.AtKilnSideGate || _game.AtRavenRefugeDoor) return false;
                long dx = _game.PlayerXmm - CourtLayout.ExitXmm;
                long dz = _game.PlayerZmm - CourtLayout.ExitZmm;
                if (dx * dx + dz * dz > ArenaSimulation.PassageRadiusMm * ArenaSimulation.PassageRadiusMm)
                    return false;
            }
            // No entry on an idle load or while turning back out of the trigger.
            long moved = village ? _game.PrevPlayerZmm - _game.PlayerZmm : _game.PrevPlayerXmm - _game.PlayerXmm;
            long input = village ? -_moveWorldZ : -_moveWorldX;
            if (moved <= 0 || input < 200 || _game.ActionKind != CombatActionKind.None || SimulationPaused) return true;
            if (!_game.TryBeginPilgrimWalk())
            {
                SetMessage(() => UiText.English ? "Follow the path between the tower and the village." :
                    "Folge dem Weg zwischen Turm und Dorf.");
                return true;
            }
            // The trigger was entered in a normal district step. Finish
            // displaying that step instead of jumping to its far endpoint.
            float x = _game.PrevPlayerXmm * .001f, z = _game.PrevPlayerZmm * .001f;
            _pilgrimStepFrom = new Vector3(x, HeroFloor(x, z), z);
            _pilgrimLandingTick = null;
            ResetWorldInteractions();
            _meleeChain.Clear();
            _pilgrimMoved = _pilgrimDirty = false;
            SaveCharacter();
            return true;
        }

        // Reuse the ordinary input owner and accumulator, including pause,
        // frame catch-up, touch cancellation and the camera's native basis.
        private bool StepPilgrimPath()
        {
            _pilgrimStepFrom = PilgrimFoot();
            var before = _game.Progression.PilgrimWalk.Value;
            var from = Exterior.Capture(_game);
            long start = BeginStepTiming();
            StepObservedSimulation();
            EndStepTiming(start);
            var walk = _game.Progression.PilgrimWalk.Value;
            long input = walk.FromCourt ? _moveWorldX : _moveWorldZ;
            _pilgrimMoved = before.DistanceMm != walk.DistanceMm;
            var to = Exterior.Capture(_game);
            _pilgrimStepXmm = _pilgrimMoved ? to.LocalXmm - from.LocalXmm : 0;
            _pilgrimStepZmm = _pilgrimMoved ? to.LocalZmm - from.LocalZmm : 0;
            _pilgrimDirty |= _pilgrimMoved;
            if (walk.DistanceMm == walk.LengthMm)
            {
                var next = _game.TryPreparePilgrimArrival();
                if (next != null) PresentPassageArrival(next);
                else SetMessage(() => UiText.English ? "Passage unavailable. You can turn back." :
                    "Der Durchgang ist versperrt. Du kannst umkehren.");
                return true;
            }
            if (walk.DistanceMm == 0 && input > 200 && _game.TryCancelPilgrimWalk())
            {
                _pilgrimLandingTick = _game.CurrentTick;
                SaveCharacter();
                _pilgrimMoved = _pilgrimDirty = false;
                return true;
            }
            if (!_pilgrimMoved && _pilgrimDirty)
            {
                SaveCharacter();
                _pilgrimDirty = false;
            }
            return _storageFault;
        }

        private void PresentPilgrim(float alpha)
        {
            Vector3 end = PilgrimFoot();
            Vector3 foot = Vector3.Lerp(_pilgrimStepFrom ?? end, end, alpha);
            _hero.position = foot + Vector3.up * 1.05f;
            // Keep the accepted 100-ms displacement on every rendered frame until the next Core tick.
            AnimateActor(_hero, _pilgrimMoved ? _pilgrimStepXmm : 0, _pilgrimMoved ? _pilgrimStepZmm : 0);
            FollowHeroLight();
            if (_cameraRig != null) _cameraRig.SetContext(_pilgrimMoved, false, false, Vector3.zero);
        }

        private void PresentExterior()
        {
            bool canPresent = OpenWorldPilotRuntimeEnabled && _entryProfile && _resourceLand == null &&
                _game != null && _hero != null && _game.Progression.EntryAct != 0;
            var pose = canPresent ? Exterior.Capture(_game) : default;
            // The deck and the outdoor landing already use world coordinates.
            // They have no regional origin to identify them to the lens.
            if (_cameraRig != null)
                _cameraRig.FrameWalkingSurface = pose.Location == Exterior.Space.BridgeTransit ||
                    (OpenWorldPilotRuntimeEnabled && _resourceLand != null && !_resourceLand.UnderMansionRoof);
            bool atGate = pose.HasWorldPose &&
                (pose.Location == Exterior.Space.BellCourt || pose.Location == Exterior.Space.Village);
            bool showGateBuildings = atGate || (pose.HasWorldPose && pose.Location == Exterior.Space.BridgeTransit);
            ShowGateBuildings(showGateBuildings, pose.HasWorldPose && pose.Location == Exterior.Space.AshRoad);
            if (_pilgrimPaving != null && _pilgrimPaving.gameObject.activeSelf != atGate)
                _pilgrimPaving.gameObject.SetActive(atGate);
            bool regional = RegionalExteriorFrame.TryGet(_game, pose.Location, out var origin, out var rotation);
            if (!pose.HasWorldPose || (!regional && pose.Location != Exterior.Space.BellCourt &&
                pose.Location != Exterior.Space.Village && pose.Location != Exterior.Space.AshRoad &&
                pose.Location != Exterior.Space.OldMill))
            {
                if (_atmosphere != null) _atmosphere.SetMillDisplay(Matrix4x4.identity);
                return;
            }

            bool startup = _exteriorOrigin == null;
            if (_exteriorOrigin == null)
            {
                _exteriorOrigin = new GameObject("Exterior walking frame").transform;
                _exteriorOrigin.SetParent(transform, true);
                _exteriorHorizon = GetComponentInChildren<WorldHorizon>();
            }
            if (startup && regional && (PilotNorthActive || PilotRoadActive || PilotCityActive))
            {
                // A saved connector owns a world point distinct from the parked
                // station. Resolve its collision and actor before the first draw.
                bool present = PilotNorthActive ? ShowPilotNorthHero() :
                    PilotRoadActive ? ShowPilotRoadHero() : ShowPilotCityHero();
                if (!present)
                {
                    FailResourceLand(() => UiText.T("Der gespeicherte Weg ist nicht verfügbar."));
                    _storageFault = true;
                    return;
                }
            }
            else if (startup)
            {
                // In a cold save the visual and lens are initially at the
                // prefab origin. Start on the verified checkpoint instead.
                float x = pose.LocalXmm * .001f, z = pose.LocalZmm * .001f;
                float ground = OnPilgrimPath ? PilgrimFoot().y : HeroFloor(x, z);
                _hero.position = new Vector3(x, 1.05f + ground, z);
                if (_cameraRig != null) { RefreshCameraOccluders(); _cameraRig.SnapToTarget(); }
            }
            if (!regional) UpdateVillageDetail(_hero.position);
            RegisterArea(false);
            // Keep village terrain available to the live walk-surface and camera
            // probes under the identity chart. It never belongs to chapter cleanup.
            if (pose.Location == Exterior.Space.Village && _villageBank != null &&
                _villageBank.transform.parent != _exteriorOrigin)
                _villageBank.transform.SetParent(_exteriorOrigin, true);
            RegisterExterior(_hero);
            RegisterExterior(_companionVisual);
            RegisterExterior(_pilotEscortActor);
            if (_heroLight != null) RegisterExterior(_heroLight.transform);
            if (_levelLight != null) RegisterExterior(_levelLight.transform);
            if (_bossWarning != null) RegisterExterior(_bossWarning.transform);
            if (!regional)
            {
                rotation = Quaternion.Euler(0, ExteriorBearing(pose.Location), 0);
                origin = ExteriorTranslation(pose, rotation);
            }
            _exteriorOrigin.SetPositionAndRotation(origin, rotation);
            if (pose.Location == Exterior.Space.OldMill)
            {
                var mill = _exteriorOrigin.localToWorldMatrix;
                if (_refugeFlora != null) _refugeFlora.SetWheelDisplay(mill);
                if (_atmosphere != null) _atmosphere.SetMillDisplay(mill);
            }
            if (_cameraRig != null) _cameraRig.SetExteriorOrigin(_exteriorOrigin);
            // The portrait camera is owned by the runtime, not the exterior chart.
            // UpdateMenu framed the native hero earlier; frame its displayed bounds now.
            if (MenuOpen && _menuTab == MenuCharacter && _portraitCamera != null && _portraitCamera.enabled)
                AimPortraitCamera();
            if (_exteriorHorizon != null) _exteriorHorizon.RefreshSite(startup || _refreshExteriorSite);
            _refreshExteriorSite = false;
        }

        private void RegisterExterior(Transform part, bool retire = false)
        {
            if (part == null) return;
            // Do not wait for deferred Destroy before replacing the outgoing
            // chapter. No shared hero, camera, lights or UI are retired here.
            if (retire) { part.gameObject.SetActive(false); return; }
            // Only project roots owned by this runtime. Preserve nested rigs.
            if (part.parent == null || part.parent == transform) part.SetParent(_exteriorOrigin, true);
        }

        private void RegisterArea(bool retire)
        {
            foreach (var part in _chapterScenery)
                if (!IsStreetSlab(part)) RegisterExterior(part, retire);
            foreach (var part in _monsterVisuals.Values) RegisterExterior(part, retire);
            foreach (var part in _lootVisuals.Values) RegisterExterior(part, retire);
            foreach (var part in _supplyVisuals.Values) RegisterExterior(part, retire);
            foreach (var part in _npcVisuals.Values) RegisterExterior(part, retire);
            foreach (var part in _npcBlowWarnings.Values) RegisterExterior(part, retire);
            foreach (var part in _regionalSources.Values) RegisterExterior(part, retire);
            RegisterExterior(_regionalWorker, retire);
            RegisterExterior(_regionalDetails, retire);
            RegisterExterior(_roadBear, retire);
            RegisterExterior(_roadHunter, retire);
            RegisterExterior(_roadTraveler, retire);
            RegisterExterior(_roadWarning, retire);
            RegisterExterior(_roadArrow, retire);
            RegisterExterior(_hunterPurse, retire);
            RegisterExterior(_villageResidents, retire);
            RegisterExterior(_villageWork, retire);
            RegisterExterior(_buildLayer, retire);
            RegisterExterior(_buildGhost, retire);
            RegisterExterior(_resourceSign, retire);
            RegisterExterior(_orselFigure, retire);
        }
    }
}
