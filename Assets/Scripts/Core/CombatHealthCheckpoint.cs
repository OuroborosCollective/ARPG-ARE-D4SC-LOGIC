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
            return FormattableString.Invariant($"{Format};{Seed:X16};{Area(p)};{Player};{Kills};{NextLoot};{PenitentLife};{enemies};{drops}");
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
            if (f.Length != 9 || (f[0] != "1" && f[0] != "2") || f[2] != Area(p) ||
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
            var parsed = new CombatHealthCheckpoint { Format = f[0] == "1" ? 1 : 2, Seed = seed, Player = hp, PenitentLife = penitent,
                Kills = kills, NextLoot = next, EnemyHealth = roster.Select(m => m.Health).ToArray() };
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
        /// <summary>Capture committed health, enemies and their pending rewards; commands and windups are ephemeral.</summary>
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
            if (PlayerHealth == MaxPlayerHealth && (penitent < 0 || penitent == 2) &&
                GroundLoot.Count == 0 && Kills == 0 && Monsters.All(m => m.Health == m.MaxHealth)) return Progression.SaveString();
            var hp = new CombatHealthCheckpoint { Seed = _runSeed, Player = PlayerHealth, PenitentLife = penitent,
                Kills = Kills, NextLoot = _nextLootId, EnemyHealth = CombatHealthCheckpoint.HasStaticRoster(Progression) ? Monsters.Select(m => m.Health).ToArray() : Array.Empty<int>() };
            hp.Drops.AddRange(GroundLoot);
            return Progression.SaveWithHealth(hp);
        }

        /// <summary>Apply a verified checkpoint only at cold load, never to a new area or an explicit restart.</summary>
        public bool ResumeHealthCheckpoint()
        {
            var hp = Progression.LoadedHealth;
            if (hp == null) return true;
            if (hp.Seed != _runSeed || CombatHealthCheckpoint.HasStaticRoster(Progression) && hp.EnemyHealth.Length != Monsters.Count) return false;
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
