using System;
using System.Collections.Generic;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>
    /// #277 step 2, owner decision 2026-12-09: the checkpoint of every area is a bell-shaped bronze lantern, not a campfire.
    /// The lantern is lit once per area and is then the explicit rest point: it restores health and the healing flask and
    /// brings the area's ordinary enemies back. A defeat still restarts at the same checkpoint and refills the flask; that
    /// path stays independent of whether the player has already lit the lantern. The state is saved only once a lantern is
    /// lit, so every older save stays byte-identical and keeps its exact world hash. Bosses are not ordinary enemies and
    /// stay dead; only kind 0 and 1 return.
    /// </summary>
    internal static class CheckpointLanternState
    {
        internal const string Section = "lantern";
        internal const int HighestArea = 17; // 17: Immergrün
        internal const int AllAreasMask = (1 << (HighestArea + 1)) - 1;

        internal static int AreaBit(int area)
        {
            if (area < 0 || area > HighestArea) throw new ArgumentOutOfRangeException(nameof(area));
            return 1 << area;
        }

        internal static string Token(int mask) => "1," + mask.ToString(CultureInfo.InvariantCulture);

        /// <summary>Only the canonical, non-empty mask of known areas is accepted; zero is represented by no section.</summary>
        internal static bool TryRead(string token, out int mask)
        {
            mask = 0;
            if (string.IsNullOrEmpty(token)) return false;
            string[] fields = token.Split(',');
            if (fields.Length != 2 || fields[0] != "1") return false;
            if (fields[1].Length == 0 || fields[1].Length > 1 && fields[1][0] == '0') return false;
            for (int i = 0; i < fields[1].Length; i++)
                if (fields[1][i] < '0' || fields[1][i] > '9') return false;
            if (!int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out mask)) return false;
            if (mask <= 0 || mask > AllAreasMask || Token(mask) != token) return false;
            return true;
        }
    }

    /// <summary>The answer to one use of a checkpoint lantern; accepted means the state changed or a rest happened.</summary>
    public sealed class CheckpointLanternResult
    {
        public bool Accepted;
        public bool Lit;
        public int Refilled;
        public string Text = "";
    }

    public sealed partial class CharacterProgression
    {
        /// <summary>The canonical lit-area mask, or zero when the save has no lantern section.</summary>
        internal int CheckpointLanternMask
        {
            get
            {
                if (!TryGetSection(CheckpointLanternState.Section, out string token)) return 0;
                return CheckpointLanternState.TryRead(token, out int mask) ? mask : 0;
            }
        }

        public bool IsCheckpointLanternLit(int area) =>
            (CheckpointLanternMask & CheckpointLanternState.AreaBit(area)) != 0;

        /// <summary>Lights one area's lantern and writes the section on the first light. Returns false if it already burned.</summary>
        internal bool LightCheckpointLantern(int area)
        {
            int bit = CheckpointLanternState.AreaBit(area);
            int mask = CheckpointLanternMask;
            if ((mask & bit) != 0) return false;
            SetSection(CheckpointLanternState.Section, CheckpointLanternState.Token(mask | bit));
            return true;
        }

        /// <summary>Validates the section before the container's byte round trip; no section is the valid unlit default.</summary>
        private bool RestoreCheckpointLanternSection() =>
            !TryGetSection(CheckpointLanternState.Section, out string token) ||
            CheckpointLanternState.TryRead(token, out _);

        /// <summary>Enters the world hash only while at least one lantern is lit.</summary>
        internal ulong? CheckpointLanternHash =>
            TryGetSection(CheckpointLanternState.Section, out string value) ? HashText(value) : (ulong?)null;
    }

    public sealed partial class ArenaSimulation
    {
        /// <summary>Five metres: the authored arrival offset of a journey passage stays inside the lantern's reach.</summary>
        public const long CheckpointLanternRadiusMm = 5000L;
        public const long DefaultCheckpointLanternZmm = -23000L;

        /// <summary>One lantern per playable area, not one per individual floor or checkpoint instance.</summary>
        public int CheckpointLanternAreaId
        {
            get
            {
                if (InJourney) return InImmergruen ? 17 : InJourneyCave ? 12 : 11;
                if (InDungeon) return 13;
                if (InCourt) return 14;
                if (InKilnYard) return 15;
                if (InNordwechselRift) return 16;
                return Progression.EntryAct;
            }
        }

        /// <summary>
        /// The authored checkpoint the existing restart paths already use. The lantern stands there; no new map coordinate
        /// or private art asset is invented here.
        /// </summary>
        public bool TryGetCheckpointLanternAnchor(out long x, out long z)
        {
            if (InRavenRefuge) { x=z=0;return false; }
            if (InJourney)
            {
                x = JourneyGeometry.ReturnX;
                z = JourneyGeometry.ReturnZ;
                return true;
            }
            if (InDungeon) { x = 0; z = -23000; return true; }
            if (InCourt)
            {
                if (Progression.EntryAct == 2) { x = CourtLore.BellCourtRestXmm; z = CourtLore.BellCourtRestZmm; }
                else if (Progression.KilnVisited) { x = KilnYard.CourtReturnXmm; z = KilnYard.CourtReturnZmm; }
                else { x = CourtLayout.SpawnXmm; z = CourtLayout.SpawnZmm; }
                return true;
            }
            if (InKilnYard) { x = KilnLayout.SpawnXmm; z = KilnLayout.SpawnZmm; return true; }
            if (InNordwechselRift) { x = RiftArrivalXmm; z = RiftArrivalZmm; return true; }
            if (InForest) { x = 0; z = -45000; return true; }
            if (InWoodlandRegion) { x = 0; z = -15000; return true; }
            if (IsVillage)
            {
                x = 0;
                z = Progression.HungerStage > 0 ? (Progression.EntryFromNorth ? 21000L : -21000L) : -23000L;
                return true;
            }
            x = 0; z = DefaultCheckpointLanternZmm;
            return true;
        }

        public bool NearCheckpointLantern
        {
            get
            {
                if (!TryGetCheckpointLanternAnchor(out long x, out long z)) return false;
                return DistanceSquared(PlayerXmm, PlayerZmm, x, z) <= FixedMath.Square(CheckpointLanternRadiusMm);
            }
        }

        public bool CheckpointLanternLit => Progression.IsCheckpointLanternLit(CheckpointLanternAreaId);

        /// <summary>
        /// One interaction at the checkpoint: the first use lights the lantern and sets the checkpoint; every later use
        /// rests. Both require the player to stand at the authored checkpoint. The answer is presentation-friendly and the
        /// caller saves the character after an accepted result.
        /// </summary>
        public CheckpointLanternResult UseCheckpointLantern()
        {
            var result = new CheckpointLanternResult();
            if (!NearCheckpointLantern)
            {
                result.Text = "Die Glockenlaterne ist außer Reichweite.";
                return result;
            }
            if (GameOver)
            {
                result.Text = "Die Glockenlaterne wartet auf deinen Neustart.";
                return result;
            }
            if (!CheckpointLanternLit)
            {
                if (!Progression.LightCheckpointLantern(CheckpointLanternAreaId))
                {
                    result.Text = "Die Glockenlaterne brennt bereits.";
                    return result;
                }
                result.Accepted = true;
                result.Lit = true;
                result.Text = "Die Glockenlaterne entzündet sich. Der Checkpoint ist gesetzt.";
                return result;
            }
            int refilled = RestAtLantern();
            if (refilled < 0)
            {
                result.Text = "Die Glockenlaterne ist außer Reichweite.";
                return result;
            }
            result.Accepted = true;
            result.Lit = true;
            result.Refilled = refilled;
            result.Text = refilled > 0
                ? "Du rastest an der Glockenlaterne. " + HealingFlask.RefilledLabel(Progression.Crafting.FlaskCharges, Progression.Crafting.FlaskCapacity)
                : "Du rastest an der Glockenlaterne. " + HealingFlask.FullLabel + ", die normalen Gegner sind zurück.";
            return result;
        }

        /// <summary>
        /// Rests only at a lit lantern in reach: full health, full flask and the ordinary enemies of this area return.
        /// Returns the number of flask charges filled, or -1 when the rest is not allowed.
        /// </summary>
        public int RestAtLantern()
        {
            if (GameOver || !CheckpointLanternLit || !NearCheckpointLantern) return -1;
            int refilled = RestAtCheckpoint();
            ClearLootOfReturningEnemies();
            RespawnOrdinaryEnemies();
            RestoreTotenhainRevenants();
            SaveAreaAfterLanternRest();
            return refilled;
        }

        /// <summary>
        /// Owner decision 2026-12-14: a rest is always possible; the loot on the ground disappears, the enemies stand again
        /// and can drop a second time. What does not return keeps its loot: the drop of a boss and the content of an opened
        /// chest stay where they lie. So every drop on the ground still names a fallen creature or an open chest, which is
        /// what each checkpoint reader checks (a rest after kills used to write a checkpoint the game itself refused).
        /// </summary>
        private void ClearLootOfReturningEnemies()
        {
            // The generated places number a drop by its creature; elsewhere it carries this visit's running number.
            bool place = InJourney || InDungeon || InForest;
            bool Returns(int enemy) => _restSpawns.Exists(s => s.Monster != null && s.Monster.Id == enemy && s.Monster.Kind < 2);
            GroundLoot.RemoveAll(l => l.Item != null ? Returns(l.Item.SourceEnemyId) : place ? Returns(l.Id) : l.WeaponBonus < 34);
            Progression.Supplies.RemoveWhere(d => Returns(d.Bag.EnemyId));
            if (place) return;
            for (int i = 0; i < GroundLoot.Count; i++) GroundLoot[i].Id = i + 1;
            _nextLootId = GroundLoot.Count + 1;
        }

        /// <summary>
        /// Snapshot of every enemy at the moment the area was entered. Only references and authored spawn coordinates are
        /// kept; the snapshot is not saved and does not change a legacy hash.
        /// </summary>
        private readonly List<(MonsterState Monster, long Xmm, long Zmm, int MaxHealth)> _restSpawns =
            new List<(MonsterState Monster, long Xmm, long Zmm, int MaxHealth)>();

        private void CaptureRestSpawns()
        {
            _restSpawns.Clear();
            foreach (MonsterState monster in Monsters)
            {
                MonsterState place = AuthoredSpawn(monster);
                _restSpawns.Add((monster, place.Xmm, place.Zmm, place.MaxHealth));
            }
        }

        /// <summary>
        /// The place a creature was laid at. A world opened from a checkpoint holds its creatures where the checkpoint left
        /// them, standing or fallen; a rest must still return them to their own places (chapter sweep, 2026-12-14).
        /// </summary>
        private MonsterState AuthoredSpawn(MonsterState monster)
        {
            int i;
            if (InJourney) { var f = Progression.Journey.Current; return (i = Array.IndexOf(f.Monsters, monster)) >= 0 ? f.Geometry.Monster(i) : monster; }
            if (InDungeon) { var f = Progression.Dungeon.Current; if ((i = Array.IndexOf(f.Monsters, monster)) >= 0) return f.Layout.Monster(i); }
            if (InForest) { var f = Progression.Woodland; if ((i = Array.IndexOf(f.Monsters, monster)) >= 0) return f.Layout.Monster(i); }
            var wayside = Progression.Wayside;
            if ((i = wayside.Members.IndexOf(monster)) >= 0)
            {
                var places = WaysideSpawns(wayside.Act, Progression.Investigation.Approach);
                if (places != null && i < places.Count) return places[i];
            }
            return monster;
        }

        /// <summary>Kind 0 and 1 are ordinary creatures; bosses, the bear and the Rattler keep their death.</summary>
        private void RespawnOrdinaryEnemies()
        {
            foreach (var spawn in _restSpawns)
            {
                MonsterState monster = spawn.Monster;
                if (monster == null || monster.Kind >= 2) continue;
                monster.Xmm = monster.PreviousXmm = spawn.Xmm;
                monster.Zmm = monster.PreviousZmm = spawn.Zmm;
                monster.MaxHealth = spawn.MaxHealth;
                monster.Health = monster.MaxHealth;
                monster.AttackCooldownTicks = 0;
                monster.BossWindupTicks = 0;
                monster.BossPulseCooldownTicks = 0;
                monster.PulseWindup = false;
                monster.WindupAtCompanion = false;
                monster.LootGranted = false;
            }
        }

        private void SaveAreaAfterLanternRest()
        {
            // The rest shares the restart's reset, which parks the borderland pose for a world that is built anew. This world
            // plays on: its pose is captured again, as after the world was opened (chapter sweep, 2026-12-14).
            if (RegionalMap != null) { Progression.RegionalPose = "-"; Progression.CaptureBorderland = SaveRegionalPose; }
            // A live rest keeps this simulation. Only a restart may leave the parked
            // village snapshot in charge until the next world is constructed.
            if (IsVillage && Progression.EntryAct == 2 && Progression.Social.Forge != null)
                BindVillageCapture(Progression.Social.Forge);
            SaveJourneyPlayer();
            SaveRoadPlayer();
            SaveInvestigationPlayer();
            SaveDungeonPlayer();
            SaveWoodlandPlayer();
        }
    }
}
