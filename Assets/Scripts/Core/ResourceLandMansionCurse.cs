using System;
using System.Globalization;

namespace AreArpg.Core
{
    // One deterministic ledger: each item's bit belongs to exactly one registered guest.
    internal readonly struct MansionCurse
    {
        internal readonly int Guests, Taken, Returned, Bone;
        internal readonly bool Away;
        internal MansionCurse(int guests, int taken, int returned, int bone, bool away = false)
        { Guests = guests; Taken = taken; Returned = returned; Bone = bone; Away = away; }
        internal bool Complete => Guests >= 3 && Bone == 3 && Returned == (1 << Guests) - 1;
        internal string Token => string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3}", Guests, Taken, Returned, Bone) + (Away ? ",1" : "");

        internal static bool TryRead(string token, out MansionCurse result)
        {
            result = default;
            if (string.IsNullOrEmpty(token) || token.Length > 12) return false;
            var p = token.Split(',');
            var c = CultureInfo.InvariantCulture;
            bool away = p.Length == 5 && p[4] == "1";
            if ((p.Length != 4 && !away) ||
                !int.TryParse(p[0], NumberStyles.None, c, out int guests) || guests < 3 || guests > 5 ||
                !int.TryParse(p[1], NumberStyles.None, c, out int taken) || taken >= 1 << guests ||
                !int.TryParse(p[2], NumberStyles.None, c, out int returned) || (returned & ~taken) != 0 ||
                !int.TryParse(p[3], NumberStyles.None, c, out int bone) || bone > 3 || (away && (guests == 5 || bone == 3))) return false;
            result = new MansionCurse(guests, taken, returned, bone, away);
            return result.Token == token;
        }
    }

    public sealed partial class CharacterProgression
    {
        private const string MansionCurseSection = "mansion-curse.v1";
        internal MansionCurse HouseCurse => _sections.TryGetValue(MansionCurseSection, out var raw) &&
            MansionCurse.TryRead(raw, out var curse) ? curse : default;
        internal bool ValidMansionCurse => !_sections.ContainsKey(MansionCurseSection) ||
            (MansionGuestBookMatched && HouseCurse.Guests >= 3);
        internal void SaveMansionCurse(MansionCurse after)
        {
            // The complete ledger is also the reward receipt. No separate uncommitted flag can pay twice.
            if (after.Complete && !HouseCurse.Complete) Crafting.AddMaterial(MaterialKind.Runenerz, 1);
            SetSection(MansionCurseSection, after.Token);
        }
    }

    public sealed partial class ResourceLandExpedition
    {
        // Reachable stations on the checked vestibule, salon, annex and west-wing routes.
        private static readonly (int X, int Z)[] GuestItems =
        {
            (482962, 565715), (480643, 587170), (442334, 596638), (420294, 599198), (502644, 569823)
        };
        public int MansionGuestCount => _village?.Progression.HouseCurse.Guests ?? 0;
        public bool MansionCurseLifted => _village?.Progression.HouseCurse.Bone == 3;
        public bool MansionRewardEarned => _village?.Progression.HouseCurse.Complete == true;
        public int MansionFreedGuestCount
        {
            get
            {
                int count = 0;
                for (int id = 0; id < MansionGuestCount; id++) if (MansionGuestFreed(id)) count++;
                return count;
            }
        }
        public bool MansionGuestFreed(int id) => id >= 0 && id < MansionGuestCount &&
            (_village.Progression.HouseCurse.Returned & (1 << id)) != 0;
        public bool MansionItemAvailable(int id) => id >= 0 && id < MansionGuestCount &&
            (_village.Progression.HouseCurse.Taken & (1 << id)) == 0;
        public static (int X, int Z) MansionItemPosition(int id) => GuestItems[id];

        private void RegisterMansionVisit()
        {
            var p = _village.Progression;
            var c = p.HouseCurse;
            if (!p.MansionGuestBookMatched || c.Guests >= 5 || c.Bone == 3 || (c.Guests != 0 && !c.Away)) return;
            p.SaveMansionCurse(new MansionCurse(c.Guests == 0 ? 3 : c.Guests + 1, c.Taken, c.Returned, c.Bone));
        }

        private void MarkMansionGroundsLeft()
        {
            // Merely toggling the entrance on the porch is not a return visit.
            if (_village == null || InMansion || Within(Xmm, Zmm, MansionApproachXmm, MansionApproachZmm, 8500)) return;
            var p = _village.Progression;
            var c = p.HouseCurse;
            if (c.Guests < 3 || c.Guests >= 5 || c.Bone == 3 || c.Away) return;
            p.SaveMansionCurse(new MansionCurse(c.Guests, c.Taken, c.Returned, c.Bone, true));
        }

        public int FindMansionItem()
        {
            if (_village == null || !UnderMansionRoof || ActiveEncounterIndex >= 0) return -1;
            for (int id = 0; id < MansionGuestCount; id++)
            {
                var point = GuestItems[id];
                if (MansionItemAvailable(id) && Within(Xmm, Zmm, point.X, point.Z, 1300) &&
                    GuardSight(Xmm, Zmm, point.X, point.Z)) return id;
            }
            return -1;
        }

        public bool TryTakeMansionItem(int id)
        {
            if (id < 0 || FindMansionItem() != id) return false;
            var p = _village.Progression;
            var c = p.HouseCurse;
            p.SaveMansionCurse(new MansionCurse(c.Guests, c.Taken | (1 << id), c.Returned, c.Bone));
            return true;
        }

        public int NextMansionReturn
        {
            get
            {
                if (!AtMansionGuestBook || ActiveEncounterIndex >= 0) return -1;
                var c = _village.Progression.HouseCurse;
                for (int id = 0; id < c.Guests; id++)
                    if (((c.Taken & ~c.Returned) & (1 << id)) != 0) return id;
                return -1;
            }
        }

        public bool TryReturnMansionItem(int id)
        {
            if (id < 0 || NextMansionReturn != id) return false;
            var p = _village.Progression;
            var c = p.HouseCurse;
            p.SaveMansionCurse(new MansionCurse(c.Guests, c.Taken, c.Returned | (1 << id), c.Bone));
            return true;
        }

        public bool CanReadMansionBone => AtMansionGuestBook && ActiveEncounterIndex < 0 &&
            _village.Progression.HouseCurse.Bone == 2;

        public bool TryReadMansionBone()
        {
            if (!CanReadMansionBone) return false;
            var p = _village.Progression;
            var c = p.HouseCurse;
            p.SaveMansionCurse(new MansionCurse(c.Guests, c.Taken, c.Returned, 3));
            return true;
        }

        public long MansionGroundHeight(long x, long z) => GroundAt(x, z);
        public bool MansionCanWalk(long fromX, long z, long toX) =>
            InMansion && GuardSight(fromX, z, toX, z);
        public bool MansionBoneOnGround => _village?.Progression.HouseCurse.Bone == 1;
        public bool CanTakeMansionBone => MansionBoneOnGround && UnderMansionRoof && ActiveEncounterIndex < 0 &&
            Within(Xmm, Zmm, NightScribe.HomeX, NightScribe.HomeZ, 1500) &&
            GuardSight(Xmm, Zmm, NightScribe.HomeX, NightScribe.HomeZ);
        public bool TryTakeMansionBone()
        {
            if (!CanTakeMansionBone) return false;
            var p = _village.Progression;
            var c = p.HouseCurse;
            p.SaveMansionCurse(new MansionCurse(c.Guests, c.Taken, c.Returned, 2));
            return true;
        }

        private void DropMansionBone()
        {
            var p = _village.Progression;
            var c = p.HouseCurse;
            if (c.Guests >= 3 && c.Bone == 0) p.SaveMansionCurse(new MansionCurse(c.Guests, c.Taken, c.Returned, 1));
        }
    }
}
