using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace AreArpg.Core
{
    // Only places without a native health checkpoint use this section. The static crypt roster is
    // regenerated from its definition. A dead foe must stay dead even after its loot has been taken.
    internal sealed class CombatHealthCheckpoint
    {
        internal const string Name = "combat.health";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal int Format = 2;
        internal ulong Seed;
        internal int Player, Kills, NextLoot, PenitentLife;
        internal int[] EnemyHealth;
        // Format 3 is the active, story-unlocked first Rift surface only.
        // Old health formats remain readable; no travel provenance is synthesized.
        internal int[] RiftPose;
        internal readonly List<LootState> Drops = new List<LootState>();

        internal static bool UsesExistingOwner(CharacterProgression p)
        {
            return p.BorderlandUsed && (p.EntryAct == 3 || p.EntryAct == 4) ||
                p.Journey.Location != 0 || p.EntryAct >= 8 && p.EntryAct <= 10 ||
                p.EntryAct == 2 && !p.InCourt && p.Social.Forge != null || p.EntryAct == 3 && p.Road.Started ||
                p.EntryAct >= 5 && p.EntryAct <= 7 && p.Investigation.Active;
        }

        internal static bool HasStaticRoster(CharacterProgression p) =>
            p.EntryAct == 0 || p.EntryAct == 1 && !p.InCourt || p.EntryAct == CharacterProgression.NordwechselAct;

        private static string Area(CharacterProgression p) =>
            FormattableString.Invariant($"{p.EntryAct},{p.UnlockedCryptDepth},{(p.InRavenRefuge ? 3 : p.InKilnYard ? 2 : p.InCourt ? 1 : 0)}");

        internal string Token(CharacterProgression p)
        {
            string enemies = string.Join(",", EnemyHealth.Select(h => h.ToString(Inv)));
            string drops = string.Join("/", Drops.Select(d => FormattableString.Invariant(
                $"{d.Id}:{d.Xmm}:{d.Zmm}:{d.WeaponBonus}:{(d.HasFieldPauldron ? 1 : 0)}:{d.Item?.Token() ?? "-"}")));
            string token = FormattableString.Invariant($"{Format};{Seed:X16};{Area(p)};{Player};{Kills};{NextLoot};{PenitentLife};{enemies};{drops}");
            return Format == 3 ? token + ";" + string.Join(",", RiftPose.Select(n => n.ToString(Inv))) : token;
        }

        /// <summary>Retain the original arena and wayside bounds. Only the starting crypt also
        /// has the stairs and two ossuary floors below the nave. Use the same walls as movement.</summary>
        private static bool DropCanLie(CharacterProgression p, BorderlandMaps borderland, long x, long z) =>
            Math.Abs(x) <= ArenaSimulation.ArenaLimitMm && Math.Abs(z) <= ArenaSimulation.ArenaLimitMm ||
            p.EntryAct == 1 && p.UnlockedCryptDepth.IsOne && z < ArenaSimulation.OssuaryEntryZmm &&
                ArenaSimulation.OssuaryCanStand(x, z) ||
            (p.EntryAct == 3 || p.EntryAct == 4) && ArenaSimulation.WaysideCanStand(p.EntryAct, p.Investigation.Approach, borderland, x, z);

        internal static bool TryRead(string value, CharacterProgression p, BorderlandMaps borderland, out CombatHealthCheckpoint checkpoint)
        {
            checkpoint = null;
            if (value == null || p.CombatVersion < 2 || UsesExistingOwner(p)) return false;
            var f = value.Split(';');
            bool riftPose = f.Length == 10 && f[0] == "3";
            if ((!riftPose && (f.Length != 9 || (f[0] != "1" && f[0] != "2"))) ||
                (riftPose && !ArenaSimulation.SupportsRiftPose(p)) || f[2] != Area(p) ||
                !ulong.TryParse(f[1], NumberStyles.HexNumber, Inv, out var seed) ||
                !Integer(f[3], out var hp) || hp < 0 || hp > (f[0] == "1" ? CombatRules.PreviousHealth(p, p.NachtvesperPiecesWorn) : CombatRules.MaximumHealth(p)) ||
                !Integer(f[4], out var kills) || !Integer(f[5], out var next) || !Integer(f[6], out var penitent)) return false;
            bool hasPenitent = p.InCourt && !p.InKilnYard && !p.InRavenRefuge && !p.AschbeterFallen;
            if (hasPenitent ? penitent < 0 || penitent > 2 : penitent != -1) return false;

            var roster = new List<MonsterState>();
            if (HasStaticRoster(p)) ArenaSimulation.AddJourneyRoster(roster, p.UnlockedCryptDepth, p);
            string[] enemies = f[7].Length == 0 ? Array.Empty<string>() : f[7].Split(',');
            if (enemies.Length != roster.Count) return false;
            int dead = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                if (!Integer(enemies[i], out var life) || life < 0 || life > roster[i].MaxHealth) return false;
                roster[i].Health = life;
                if (life == 0) dead++;
            }
            var combatants = roster.ToList();
            if (p.InCourt && !p.InKilnYard && !p.InRavenRefuge && p.AschbeterFallen)
            {
                combatants.Add(new MonsterState { Id = ArenaSimulation.AschbeterLootId, Kind = p.EntryAct == 2 ? 0 : 2, Health = 0 });
                dead++;
            }
            // The Skeleton Warrior of the Totenhain (2026-12-17) leaves his weapon once, like the Aschbeter.
            if (p.InCourt && !p.InKilnYard && !p.InRavenRefuge && p.TotenhainEliteFallen)
            {
                combatants.Add(new MonsterState { Id = ArenaSimulation.TotenhainEliteLootId, Kind = 1, Health = 0 });
                dead++;
            }
            // The wayside groups of road and mill fall like roster creatures: their loot numbers and drops count too.
            foreach (var member in p.Wayside.Members)
                if (member.IsDead) { combatants.Add(member); dead++; }
            if (kills < 0 || kills > p.LifetimeKills || next < 1 || next > dead + 1) return false;
            var parsed = new CombatHealthCheckpoint { Format = riftPose ? 3 : f[0] == "1" ? 1 : 2, Seed = seed, Player = hp, PenitentLife = penitent,
                Kills = kills, NextLoot = next, EnemyHealth = roster.Select(m => m.Health).ToArray() };
            if (riftPose)
            {
                var fields = f[9].Split(',');
                if (fields.Length != 4) return false;
                var pose = new int[4];
                for (int i = 0; i < pose.Length; i++)
                    if (!Integer(fields[i], out pose[i])) return false;
                if (!ValidRiftPose(pose)) return false;
                parsed.RiftPose = pose;
            }
            var ordinals = new HashSet<BigInteger>(p.Items.Select(item => item.KillOrdinal));
            var sources = new HashSet<int>();
            foreach (var row in f[8].Length == 0 ? Array.Empty<string>() : f[8].Split('/'))
            {
                var fields = row.Split(':');
                if (fields.Length != 6 || !Integer(fields[0], out var id) || id <= 0 || id >= next ||
                    parsed.Drops.Count != 0 && id <= parsed.Drops[parsed.Drops.Count - 1].Id ||
                    !Integer(fields[1], out var x) ||
                    !Integer(fields[2], out var z) || (p.InRavenRefuge ? !RavenRefuge.CanStand(x,z) : p.InCourt ? !CourtLayout.CanStand(x, z) : !DropCanLie(p, borderland, x, z)) ||
                    !Integer(fields[3], out var bonus) || (fields[4] != "0" && fields[4] != "1")) return false;
                LootItem item = null;
                if (fields[5] != "-" && !LootItem.TryRead(fields[5], out item)) return false;
                var source = combatants.FirstOrDefault(m => m.IsDead && !sources.Contains(m.Id) &&
                    (item == null || m.Id == item.SourceEnemyId && m.Kind == item.EnemyKind) &&
                    bonus == (m.Kind >= 2 ? 34 : m.Kind == 1 ? 17 : 8));
                if (source == null) return false;
                sources.Add(source.Id);
                if (item != null && (!ordinals.Add(item.KillOrdinal) || item.KillOrdinal > p.LootOrdinal ||
                    !fields[5].StartsWith(FormattableString.Invariant($"{item.CatalogRevision},{seed:X16},{p.UnlockedCryptDepth},"), StringComparison.Ordinal))) return false;
                bool pauldron = fields[4] == "1";
                if (pauldron && (item == null || !item.IsFieldPauldronSource(p) || p.Equipment.FieldPauldronOwned)) return false;
                parsed.Drops.Add(new LootState { Id = id, Xmm = x, Zmm = z, WeaponBonus = bonus, Item = item, HasFieldPauldron = pauldron });
            }
            if (parsed.Token(p) != value) return false;
            checkpoint = parsed;
            return true;
        }

        private static bool ValidRiftPose(int[] pose) =>
            ArenaSimulation.CanStandStaticArena(pose[0], pose[1]) && ValidFacing(pose[2], pose[3]);

        private static bool ValidFacing(int x, int z)
        {
            if (x < -10000 || x > 10000 || z < -10000 || z > 10000) return false;
            long length2 = (long)x * x + (long)z * z;
            if (length2 < 9998L * 9998) return false;
            if (length2 <= 10050L * 10050) return true;
            // Face() can target a one-mm separation. Integer square-root rounding
            // admits wider vectors (e.g. 1,1 -> 10000,10000). For a norm over
            // 10050 only a source length denominator <200 is possible. Derive
            // its unique candidate components, and verify exact normalization.
            int ax = Math.Abs(x), az = Math.Abs(z);
            for (long d = 1; d < 200; d++)
            {
                long a = (ax * d + 9999) / 10000, b = (az * d + 9999) / 10000;
                long squared = a * a + b * b;
                if (squared >= d * d && squared < (d + 1) * (d + 1) &&
                    a * 10000 / d == ax && b * 10000 / d == az) return true;
            }
            return false;
        }

        private static bool Integer(string text, out int value) =>
            int.TryParse(text, NumberStyles.AllowLeadingSign, Inv, out value);
    }

    public sealed partial class CharacterProgression
    {
        internal CombatHealthCheckpoint LoadedHealth { get; private set; }
        internal bool ReadHealthCheckpoint(BorderlandMaps borderland) => !_sections.TryGetValue(CombatHealthCheckpoint.Name, out var token) ||
            ReadHealthToken(token, borderland);
        private bool ReadHealthToken(string token, BorderlandMaps borderland)
        {
            if (!CombatHealthCheckpoint.TryRead(token, this, borderland, out var hp)) return false;
            LoadedHealth = hp;
            return true;
        }

        internal void DetachHealthCheckpoint()
        {
            LoadedHealth = null;
            _sections.Remove(CombatHealthCheckpoint.Name);
        }

        internal string SaveWithHealth(CombatHealthCheckpoint hp)
        {
            SetSection(CombatHealthCheckpoint.Name, hp.Token(this));
            try { return SaveString(); }
            finally { _sections.Remove(CombatHealthCheckpoint.Name); }
        }

        public ulong HealthCheckpointSeedOr(ulong seed)
        {
            if (LoadedHealth != null) return LoadedHealth.Seed;
            if (PilgrimWalk.HasValue) return PilgrimWalk.Value.Seed;
            // A healthy hero returning from Wildwood can have neither an HP token
            // nor an active route. BindForge must still see the saved village seed.
            if (EntryAct == 2 && !InCourt && PilotRedCryptTechnicalRun == null && Social.Forge != null &&
                ForgeVillageCheckpoint.TryRead(Social.Forge.Checkpoint, out var village) && village != null)
                return village.Seed;
            return seed;
        }
    }

    public sealed partial class ArenaSimulation
    {
        internal static bool SupportsRiftPose(CharacterProgression p) =>
            FloorFor(p, p.UnlockedCryptDepth) == 1 && p.HasNordwechselCheckpoint && !p.InCourt;

        /// <summary>Capture committed health, enemies and their pending rewards; commands and windups are ephemeral.
        /// The first Rift surface additionally owns its committed position and facing.
        /// Previous interpolation samples and held input are transient, not saved commands.</summary>
        public string SaveHealthCheckpoint()
        {
            if(InPilotRedCryptTechnical){SavePilotRedCryptTechnicalPlayer();return Progression.SaveString();}
            if (!CombatV2) return Progression.SaveString();
            if (RegionalMap != null && RequiresRegionalPose) return Progression.SaveString();
            if (CombatHealthCheckpoint.UsesExistingOwner(Progression))
            {
                SaveRoadPlayer(); SaveInvestigationPlayer(); SaveDungeonPlayer(); SaveWoodlandPlayer();
                return Progression.SaveString();
            }
            int penitent = Aschbeter == null || Progression.AschbeterFallen ? -1 : Aschbeter.Stamina;
            // The authored arrival already reconstructs exactly without pose
            // data. Preserve historical checkpoint bytes there (including the
            // old health/drop owner if wounded); only a changed pose needs v3.
            bool riftPose = SupportsRiftPose(Progression) &&
                (PlayerXmm != RiftArrivalXmm || PlayerZmm != RiftArrivalZmm ||
                 FacingXbp != RiftArrivalFacingXbp || FacingZbp != RiftArrivalFacingZbp);
            if (!riftPose && PlayerHealth == MaxPlayerHealth && (penitent < 0 || penitent == 2) &&
                GroundLoot.Count == 0 && Kills == 0 && Monsters.All(m => m.Health == m.MaxHealth)) return Progression.SaveString();
            var hp = new CombatHealthCheckpoint { Seed = _runSeed, Player = PlayerHealth, PenitentLife = penitent,
                Kills = Kills, NextLoot = _nextLootId, EnemyHealth = CombatHealthCheckpoint.HasStaticRoster(Progression) ? Monsters.Select(m => m.Health).ToArray() : Array.Empty<int>() };
            if (riftPose)
            {
                hp.Format = 3;
                hp.RiftPose = new[] { (int)PlayerXmm, (int)PlayerZmm, (int)FacingXbp, (int)FacingZbp };
            }
            hp.Drops.AddRange(GroundLoot);
            return Progression.SaveWithHealth(hp);
        }

        /// <summary>Apply a verified checkpoint only at cold load, never to a new area or an explicit restart.</summary>
        public bool ResumeHealthCheckpoint()
        {
            var hp = Progression.LoadedHealth;
            if (hp == null) return true;
            if (hp.Seed != _runSeed || CombatHealthCheckpoint.HasStaticRoster(Progression) && hp.EnemyHealth.Length != Monsters.Count) return false;
            if (hp.Format == 3)
            {
                var pose = hp.RiftPose;
                if (!SupportsRiftPose(Progression) || !CanStand(pose[0], pose[1])) return false;
                // Do not interpolate from an old frame or replay a touch that no
                // longer exists. Fresh input from the client owns the next stride.
                PlayerXmm = PrevPlayerXmm = pose[0];
                PlayerZmm = PrevPlayerZmm = pose[1];
                FacingXbp = pose[2]; FacingZbp = pose[3];
                _directionXbp = _directionZbp = 0;
            }
            PlayerHealth = hp.Format == 1 ? CombatRules.ResumeHealth(Progression, hp.Player) : hp.Player;
            Kills = hp.Kills;
            _nextLootId = hp.NextLoot;
            if (hp.PenitentLife >= 0) Aschbeter.RestoreLife(hp.PenitentLife);
            for (int i = 0; i < hp.EnemyHealth.Length; i++)
            {
                Monsters[i].Health = hp.EnemyHealth[i];
                Monsters[i].LootGranted = Monsters[i].IsDead;
            }
            GroundLoot.AddRange(hp.Drops);
            Progression.DetachHealthCheckpoint();
            return true;
        }
    }
}
