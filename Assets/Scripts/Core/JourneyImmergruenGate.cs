using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace AreArpg.Core
{
    /// <summary>The gate state of Immergrün, independent of the city's baked map: a licence bought stays even if the city is rebuilt.</summary>
    public sealed partial class JourneyState
    {
        /// <summary>The residence licence (33,000 gold): the gate stays open to the hero at night, forever.</summary>
        public bool CityLicence { get; internal set; }
        /// <summary>The sky day of the night in which the hero beat the guards and stays inside by force; -1 for none.</summary>
        public long CityForcedDay { get; internal set; } = -1;
    }

    public sealed partial class CharacterProgression
    {
        internal const string ImmergruenGateSectionName = "immergruen-gate.v1";

        /// <summary>"licence,forcedDay+1": written only when the hero holds the licence or has stayed by force.</summary>
        private void SyncImmergruenGateSection()
        {
            if (Journey.CityLicence || Journey.CityForcedDay >= 0)
                SetSection(ImmergruenGateSectionName, (Journey.CityLicence ? "1" : "0") + "," + (Journey.CityForcedDay + 1).ToString(CultureInfo.InvariantCulture));
            else _sections.Remove(ImmergruenGateSectionName);
        }

        private bool RestoreImmergruenGateSection()
        {
            if (!_sections.TryGetValue(ImmergruenGateSectionName, out string token)) return true;
            string[] f = token.Split(',');
            if (!Journey.Active || f.Length != 2 || (f[0] != "0" && f[0] != "1") ||
                !long.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out long forced) || forced.ToString(CultureInfo.InvariantCulture) != f[1]) return false;
            bool licence = f[0] == "1";
            if (!licence && forced == 0) return false;                 // the section exists only for a real state
            ulong today = Social.Forge != null ? Social.Forge.ProcessedTicks / WorldSkyClock.TicksPerDay : 0UL;
            if (forced > 0 && (ulong)(forced - 1) > today) return false; // a forced night lies in the past or is tonight
            Journey.CityLicence = licence; Journey.CityForcedDay = forced - 1;
            return true;
        }
    }

    public sealed partial class SocialLedger
    {
        /// <summary>Pay a sum beyond the int range (Immergrün's licence): all or nothing.</summary>
        internal bool SpendCoins(BigInteger count)
        {
            if (count <= 0 || Coins < count) return false;
            Coins -= count;
            return true;
        }
    }

    /// <summary>
    /// Torschluss in Immergrün (owner decision of 9 December 2026): at nightfall a hero without the residence licence must leave
    /// with the poor. He walks out and the gate falls shut behind him until morning, or he stays and the guards attack; beaten,
    /// they leave him inside by force for that night. Ignoring the bells calls the guards after a grace time. The guards are
    /// passing creatures: never saved (a reload brings the choice back), they drop nothing and count no kill. The expelled point
    /// to the master alchemist (canon of 15 November 2026).
    /// </summary>
    public sealed partial class ArenaSimulation
    {
        public const int CityGuardFirstId = 1401, CityGuardCount = 4, CurfewGraceTicks = 600;
        public const int CityGuardHealth = 680;
        /// <summary>What the hero hears when he leaves with the poor at Torschluss; the gate passage shows it again on the road.</summary>
        public const string ImmergruenLeaveText = "Mit den Ausgesperrten gehst du zum Tor. Einer von ihnen raunt von einem Meisteralchemisten, der mehr über die Transporte wissen könnte. Hinter euch fällt das Tor ins Schloss.";
        public const long ResidenceLicenceGold = 33000;
        public static readonly BigInteger ResidenceLicenceCopper = new BigInteger(ResidenceLicenceGold) * 10000;
        public static string ResidenceLicenceCostMessage => "Das Bleiberecht von Immergrün kostet " +
            ResidenceLicenceGold.ToString("N0", CultureInfo.GetCultureInfo("de-DE")) + " Gold.";
        private ulong _curfewSinceTick;

        /// <summary>Night in Immergrün on the settlement calendar, including queries from outside the city.</summary>
        public bool ImmergruenNight => VillageEconomyRules.IsNight(WorldSkyClock.SettlementTicks(this));
        public ulong SkyDay => WorldSkyClock.SettlementTicks(this) / WorldSkyClock.TicksPerDay;
        /// <summary>The city gate: open by day, at night only to the licence holder.</summary>
        public bool CityGateOpen => !ImmergruenNight || Progression.Journey.CityLicence;
        /// <summary>
        /// The hero is in the city's streets at night without the licence and has not stayed by force tonight. Inside the
        /// castle nobody is sent away; the bells ask again once he steps out.
        /// </summary>
        public bool ImmergruenCurfew => InImmergruen && !InImmergruenCastle && ImmergruenNight && !Progression.Journey.CityLicence &&
            Progression.Journey.CityForcedDay != (long)SkyDay;
        private static bool IsCityGuard(MonsterState m) => m.Id >= CityGuardFirstId && m.Id < CityGuardFirstId + CityGuardCount;
        public bool CityGuardsCalled => Monsters.Exists(m => IsCityGuard(m) && !m.IsDead);

        public HungerAction[] CurfewActions()
        {
            if (!ImmergruenCurfew || GameOver) return new HungerAction[0];
            var actions = new List<HungerAction> { HungerAction.LeaveImmergruen };
            if (!CityGuardsCalled) actions.Add(HungerAction.DefyImmergruenCurfew);
            if (Progression.Social.Coins >= ResidenceLicenceCopper) actions.Add(HungerAction.BuyImmergruenLicence);
            return actions.ToArray();
        }

        private SocialResult ActOnImmergruenGate(HungerAction action)
        {
            var result = new SocialResult { Text = "Das gilt nur in Immergrün." };
            if (!InImmergruen || GameOver) return result;
            switch (action)
            {
                case HungerAction.BuyImmergruenLicence:
                    if (Progression.Journey.CityLicence) { result.Text = "Du besitzt das Bleiberecht bereits."; return result; }
                    if (!Progression.Social.SpendCoins(ResidenceLicenceCopper)) { result.Text = ResidenceLicenceCostMessage; return result; }
                    Progression.Journey.CityLicence = true; RemoveCityGuards();
                    result.Text = "Du erwirbst das Bleiberecht von Immergrün. Die Tore bleiben dir nun auch nachts offen.";
                    result.Accepted = true; return result;
                case HungerAction.LeaveImmergruen:
                    if (!ImmergruenCurfew) { result.Text = "Die Tore stehen offen; niemand weist dich hinaus."; return result; }
                    RemoveCityGuards();
                    var g = JourneyGeometry;
                    PlayerXmm = PrevPlayerXmm = g.ReturnX; PlayerZmm = PrevPlayerZmm = g.ReturnZ;
                    result.Text = ImmergruenLeaveText;
                    Progression.RememberAlchemistCurfewHint();
                    result.Accepted = true; return result;
                case HungerAction.DefyImmergruenCurfew:
                    if (!ImmergruenCurfew || CityGuardsCalled) { result.Text = "Niemand verlangt, dass du gehst."; return result; }
                    SpawnCityGuards();
                    result.Text = "Du bleibst. Die Wachen von Immergrün ziehen die Klingen.";
                    result.Accepted = true; return result;
            }
            return result;
        }

        /// <summary>Each tick in the city: guards come when the bells are ignored, leave when beaten (the night is won) or at dawn.</summary>
        private void StepImmergruenCurfew()
        {
            if (!InImmergruen) return;
            bool called = Monsters.Exists(IsCityGuard);
            if (!ImmergruenCurfew) { if (called) RemoveCityGuards(); _curfewSinceTick = 0; return; }
            if (_curfewSinceTick == 0) _curfewSinceTick = CurrentTick;
            if (called)
            {
                if (Monsters.TrueForAll(m => !IsCityGuard(m) || m.IsDead)) { Progression.Journey.CityForcedDay = (long)SkyDay; RemoveCityGuards(); }
                return;
            }
            if (CurrentTick - _curfewSinceTick >= CurfewGraceTicks) SpawnCityGuards();
        }

        /// <summary>The guards step up around the hero, on ground he could stand on.</summary>
        private void SpawnCityGuards()
        {
            RemoveCityGuards();
            int placed = 0;
            foreach (long radius in new[] { 7000L, 9000L, 5000L, 11000L })
                for (int k = 0; k < 8 && placed < CityGuardCount; k++)
                {
                    long diagonal = radius * 7071 / 10000;
                    long dx = k == 0 ? radius : k == 4 ? -radius : k == 2 || k == 6 ? 0 : k == 1 || k == 7 ? diagonal : -diagonal;
                    long dz = k == 2 ? radius : k == 6 ? -radius : k == 0 || k == 4 ? 0 : k == 1 || k == 3 ? diagonal : -diagonal;
                    long x = PlayerXmm + dx, z = PlayerZmm + dz;
                    if (!CanStand(x, z) || Monsters.Exists(m => IsCityGuard(m) && DistanceSquared(m.Xmm, m.Zmm, x, z) < FixedMath.Square(1500))) continue;
                    Monsters.Add(new MonsterState { Id = CityGuardFirstId + placed, Kind = 1, Xmm = x, Zmm = z, PreviousXmm = x, PreviousZmm = z,
                        MaxHealth = CityGuardHealth, Health = CityGuardHealth, LootGranted = true });
                    placed++;
                }
            _curfewSinceTick = CurrentTick;
        }

        private void RemoveCityGuards() { Monsters.RemoveAll(IsCityGuard); }

        /// <summary>After a defeat in the city the guards withdraw; the bells ask again from now.</summary>
        private void ResetImmergruenCurfewAfterRestart()
        {
            if (!InImmergruen) return;
            RemoveCityGuards();
            _curfewSinceTick = CurrentTick;
        }
    }
}
