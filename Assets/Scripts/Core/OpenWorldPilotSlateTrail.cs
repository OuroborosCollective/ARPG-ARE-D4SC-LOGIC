using System;

namespace AreArpg.Core
{
    // #199–201. Absent on legacy saves. The order is also the only legal progression.
    public enum SlateStage : byte { None, Lesson, Accepted, Tracks, Vessel, Letter, Revealed, Guard, Reception }

    public sealed partial class CharacterProgression
    {
        private const string SlateSection = "transport-slate-trail.v1";
        private static readonly string[] SlateTokens =
            { null, "lesson", "accepted", "tracks", "vessel", "letter", "revealed", "guard", "reception" };

        public SlateStage SlateTrail
        {
            get
            {
                if (!TryGetSection(SlateSection, out var raw)) return SlateStage.None;
                int index = Array.IndexOf(SlateTokens, raw);
                return index > 0 ? (SlateStage)index : SlateStage.None;
            }
        }

        private bool RestoreSlateTrail() => !TryGetSection(SlateSection, out _) ||
            (KnowsAlchemistCrescentMark && SlateTrail != SlateStage.None);

        internal bool RecordSlateStep(SlateStage next)
        {
            if (!KnowsAlchemistCrescentMark || (int)next != (int)SlateTrail + 1 ||
                next > SlateStage.Reception) return false;
            SetSection(SlateSection, SlateTokens[(int)next]);
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        public const int SlateGuardX = 1598500, SlateGuardZ = OpenWorldPilotBlackCityTechnicalLayout.EntryZ;
        public const int SlateReceptionX = 1611000, SlateReceptionZ = -184500;
        public const int SlateTracksMm = 8000, SlateVesselMm = 14000, SlateLetterMm = 20000;

        // Both the interaction and its presentation use the same authored ground coordinates.
        public bool TrySlateTarget(out long x, out long z)
        {
            x = z = 0;
            var p = Progression;
            if (!p.KnowsAlchemistCrescentMark || GameOver || LootOnGround) return false;
            if (p.SlateTrail <= SlateStage.Lesson)
            {
                if (!p.PilotHiddenFjordVisit.HasValue || !HiddenFjordAnchor(p.PilotHiddenFjordVisit.Value)) return false;
                x = OpenWorldPilotFjordGuestLayout.LodgingX;
                z = OpenWorldPilotFjordGuestLayout.LodgingZ;
                return true;
            }
            if (!CliffAnchor()) return false;
            if (p.PilotBlackCityTechnicalVisit.HasValue)
            {
                if (p.SlateTrail != SlateStage.Revealed && p.SlateTrail != SlateStage.Guard) return false;
                x = p.SlateTrail == SlateStage.Guard ? SlateReceptionX : SlateGuardX;
                z = p.SlateTrail == SlateStage.Guard ? SlateReceptionZ : SlateGuardZ;
                return true;
            }
            if (p.PilotUpperCliffVisit.HasValue || p.SlateTrail > SlateStage.Vessel) return false;
            int distance = p.SlateTrail == SlateStage.Accepted ? SlateTracksMm :
                p.SlateTrail == SlateStage.Tracks ? SlateVesselMm : SlateLetterMm;
            var site = OpenWorldPilotCliffPath.Pose(distance, 0);
            x = site.X;
            z = site.Z;
            return true;
        }

        // This is the action the player may request now, not a future quest objective.
        public SlateStage SlateAction
        {
            get
            {
                if (!TrySlateTarget(out long x, out long z)) return SlateStage.None;
                var stage = Progression.SlateTrail;
                if (stage <= SlateStage.Lesson)
                    return !AtPilotFjordLodging ? SlateStage.None :
                        stage == SlateStage.None ? SlateStage.Lesson : SlateStage.Accepted;

                var pose = OpenWorldPilotProjection.Capture(this);
                if (!pose.HasWorldPose || (stage >= SlateStage.Revealed &&
                    pose.WorldXmm < OpenWorldPilotBlackCityTechnicalLayout.GateX)) return SlateStage.None;
                long dx = pose.WorldXmm - x, dz = pose.WorldZmm - z;
                return dx * dx + dz * dz <= 1450L * 1450 ? (SlateStage)((int)stage + 1) : SlateStage.None;
            }
        }

        public bool TrySlateAction(SlateStage requested)
        {
            if (requested == SlateStage.None || requested != SlateAction) return false;
            if (requested == SlateStage.Lesson)
            {
                // One teacher-supplied batch, using the existing recipe and alchemy XP.
                var craft = Progression.Crafting;
                CraftingRules.PotionRecipe(PotionType.Ward, out var a, out int ca, out var b, out int cb);
                if (craft.MaterialCount(a) > int.MaxValue - ca || craft.MaterialCount(b) > int.MaxValue - cb)
                    return false;
                long stock = 0;
                for (int i = 0; i < CraftingRules.TierCount; i++)
                    stock += craft.PotionCount(PotionType.Ward, (PotionTier)i);
                if (stock >= int.MaxValue) return false;
                craft.AddMaterial(a, ca);
                craft.AddMaterial(b, cb);
                if (!craft.BrewPotion(PotionType.Ward, CurrentTick)) return false;
            }
            return Progression.RecordSlateStep(requested);
        }

        // The outing clock is the only thing that moves. Neither waiting nor
        // reaching the gate issues a ticket for a future inward crossing.
        public bool CanWaitForSlateWindow
        {
            get
            {
                if (PilotCliffCityStatus != OpenWorldPilotGates.Status.BlackCityLunarGateClosed) return false;
                var city = Progression.PilotBlackCityTechnicalVisit;
                return !city.HasValue || city.Value.Xmm < OpenWorldPilotBlackCityTechnicalLayout.GateX;
            }
        }

        public bool TryWaitForSlateWindow()
        {
            if (!CanWaitForSlateWindow) return false;
            ulong now = WorldSkyClock.CurrentLunarTicks(this);
            ulong delta = 1;
            while (delta < WorldSkyClock.TicksPerLunarCycle &&
                !OpenWorldPilotGates.BlackCityTimeAllowsTravel(now + delta, false)) delta++;
            if (delta == WorldSkyClock.TicksPerLunarCycle) return false;
            for (ulong i = 0; i < delta; i++) ActiveResourceLand.AdvanceSkyTick();
            ActiveResourceLand.RecordSkyAtCheckpoint();
            return true;
        }

        private bool SlateEntryOpen => Progression.SlateTrail >= SlateStage.Revealed &&
            OpenWorldPilotGates.BlackCityTimeAllowsTravel(WorldSkyClock.CurrentLunarTicks(this), false);
    }
}
