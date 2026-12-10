using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AreArpg.Core
{
    /// <summary>The wayside groups of the act the hero is in; empty elsewhere. Kept like the road's bear: the members are the very
    /// creatures of the running world, so a checkpoint carries their state exactly.</summary>
    public sealed class WaysideState
    {
        public int Act { get; internal set; }
        internal readonly List<MonsterState> Members = new List<MonsterState>();
        public IReadOnlyList<MonsterState> Creatures => Members;
        internal void Reset() { Act = 0; Members.Clear(); }
    }

    public sealed partial class CharacterProgression
    {
        public WaysideState Wayside { get; } = new WaysideState();
        internal const string WaysideSectionName = "wayside.v1";

        /// <summary>"act;x,z,px,pz,health,cooldown,loot/..." — written only once a member differs from its fresh spawn.</summary>
        private void SyncWaysideSection()
        {
            var fresh = Wayside.Act == EntryAct ? ArenaSimulation.WaysideSpawns(Wayside.Act, Investigation.Approach) : null;
            if (fresh == null || Wayside.Members.Count != fresh.Count || Wayside.Members.Zip(fresh, ArenaSimulation.SameWaysideState).All(x => x))
            { _sections.Remove(WaysideSectionName); return; }
            SetSection(WaysideSectionName, Wayside.Act.ToString(CultureInfo.InvariantCulture) + ";" + string.Join("/", Wayside.Members.Select(m =>
                string.Join(",", new long[] { m.Xmm, m.Zmm, m.PreviousXmm, m.PreviousZmm, m.Health, m.SavedCooldown, m.LootGranted ? 1 : 0 }.Select(v => v.ToString(CultureInfo.InvariantCulture))))));
        }

        private bool RestoreWaysideSection(BorderlandMaps borderland)
        {
            if (!_sections.TryGetValue(WaysideSectionName, out string token)) return true;
            string[] f = token.Split(';');
            if (f.Length != 2 || !int.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out int act) || act.ToString(CultureInfo.InvariantCulture) != f[0] || act != EntryAct) return false;
            var members = ArenaSimulation.WaysideSpawns(act, Investigation.Approach);
            string[] ms = f[1].Split('/');
            if (members == null || ms.Length != members.Count) return false;
            for (int i = 0; i < ms.Length; i++)
            {
                var n = JourneyNumbers.Read(ms[i], 7); var m = members[i];
                if (n == null) return false;
                for (int k = 0; k < 4; k++) if (n[k] < -10000000 || n[k] > 10000000) return false;
                if (!ArenaSimulation.WaysideCanStand(act, Investigation.Approach, borderland, (long)n[0], (long)n[1]) ||
                    !ArenaSimulation.WaysideCanStand(act, Investigation.Approach, borderland, (long)n[2], (long)n[3]) ||
                    n[4] < 0 || n[4] > m.MaxHealth || n[5] < 0 || n[5] > MonsterState.SavedCompanionTarget + MonsterState.LongestSavedCooldownOfAnyRole ||
                    n[6] < 0 || n[6] > 1 || (n[4] == 0) != (n[6] == 1)) return false;
                m.Xmm = (long)n[0]; m.Zmm = (long)n[1]; m.PreviousXmm = (long)n[2]; m.PreviousZmm = (long)n[3]; m.Health = (int)n[4];
                if (!m.TryReadSavedCooldown((long)n[5])) return false;
                m.LootGranted = n[6] == 1;
            }
            // One spelling per state: an untouched group writes no section.
            if (members.Zip(ArenaSimulation.WaysideSpawns(act, Investigation.Approach), ArenaSimulation.SameWaysideState).All(x => x)) return false;
            Wayside.Reset(); Wayside.Act = act; Wayside.Members.AddRange(members);
            return true;
        }
    }

    /// <summary>
    /// Small groups on the ways (owner decision of 10 December 2026: "Kleine Gruppen auch aber Dorf Städte bleiben sicher"). The
    /// Aschestraße (act 3), the mill (act 4) and the old storehouse (act 5) each hold two groups, one of three and one of two,
    /// an elite (Kind 1) leading each. On the road and at the mill they wait at the sides of the open story floor, beyond an
    /// enemy's notice (14 m, <see cref="MonsterTactics.AggroMm"/>) of the walking line and of every story site, so the story
    /// scenes stay undisturbed and the fight is the player's choice. The narrow storehouse (24 m wide) holds them once its
    /// seal is decided: then it is part of the way to every crypt run; they stand at its sides, 6 m from every site. Companions take the first free spot 2.2 m around the leader. Their state lives in the checkpoint
    /// (section <c>wayside.v1</c>, only once something happened to them), so a reload restores the same world; a new visit to
    /// the act brings them back fresh, and resting at a lantern revives them. The village, the Aschenzoll and Immergrün stay
    /// without enemies.
    /// </summary>
    public sealed partial class ArenaSimulation
    {
        public const int WaysideFirstId = 2301;
        /// <summary>Group anchors per act (3, 4, 5): the first group has three members, the second two.</summary>
        internal static readonly (long x, long z)[][] WaysideAnchors =
        {
            new[] { (-22000L, -14000L), (22000L, 16000L) },   // Aschestraße: far west in the south, far east beyond the hunter
            new[] { (22000L, -14000L), (-22000L, -14000L) },  // mill: east and west of the southern approach
            new[] { (9500L, -7000L), (-9000L, -10500L) },     // storehouse: east of the hall's middle, west below the south crates
        };
        /// <summary>Health of a normal and an elite member per act (3, 4, 5).</summary>
        internal static readonly (int normal, int elite)[] WaysideHealth = { (340, 600), (360, 620), (380, 640) };
        private static readonly (long x, long z)[] WaysideOffsets = { (2200, 0), (-2200, 0), (0, 2200), (0, -2200), (1600, 1600), (-1600, -1600) };

        /// <summary>The story floor a wayside creature may stand on: the act's own floor in the core square, the road and mill
        /// bakes beyond it (only with their maps).</summary>
        internal static bool WaysideCanStand(int act, SealApproach approach, BorderlandMaps borderland, long x, long z)
        {
            if (act == 5) return CanStandInInvestigation(5, approach, x, z);
            if (BorderlandMaps.InCore(x, z)) return CanStandInHungerRegion(act, x, z);
            return borderland != null && borderland.CanStand(act, x, z);
        }

        /// <summary>Road and mill always; the storehouse once its seal is decided (the way to the crypt is open), so the first
        /// walk through it, the investigation, stays undisturbed.</summary>
        internal static bool WaysideActive(int act, SealApproach approach) => act == 3 || act == 4 || (act == 5 && approach != SealApproach.Undecided);

        /// <summary>The fresh groups of an act, or null where none wait.</summary>
        internal static List<MonsterState> WaysideSpawns(int act, SealApproach approach)
        {
            if (!WaysideActive(act, approach)) return null;
            var anchors = WaysideAnchors[act - 3]; var health = WaysideHealth[act - 3];
            var members = new List<MonsterState>(); int id = WaysideFirstId + (act - 3) * 100;
            for (int g = 0; g < anchors.Length; g++)
            {
                var (x, z) = anchors[g];
                int size = g == 0 ? 3 : 2, placed = 1;
                members.Add(NewMonster(id++, 1, x, z, health.elite));
                foreach (var (ox, oz) in WaysideOffsets)
                {
                    if (placed == size) break;
                    if (!WaysideCanStand(act, approach, null, x + ox, z + oz)) continue;
                    members.Add(NewMonster(id++, 0, x + ox, z + oz, health.normal)); placed++;
                }
            }
            return members;
        }

        internal static bool SameWaysideState(MonsterState a, MonsterState b) =>
            a.Id == b.Id && a.Xmm == b.Xmm && a.Zmm == b.Zmm && a.PreviousXmm == b.PreviousXmm && a.PreviousZmm == b.PreviousZmm &&
            a.Health == b.Health && a.SavedCooldown == b.SavedCooldown && a.LootGranted == b.LootGranted;

        private void AddWaysideGroups()
        {
            int act = Progression.EntryAct;
            if (!WaysideActive(act, Progression.Investigation.Approach) || InDungeon || InNordwechselRift || Progression.InCourt) return;
            var w = Progression.Wayside;
            if (w.Act != act || w.Members.Count == 0)
            {
                w.Reset(); w.Act = act; w.Members.AddRange(WaysideSpawns(act, Progression.Investigation.Approach));
            }
            Monsters.AddRange(w.Members);
        }
    }
}
