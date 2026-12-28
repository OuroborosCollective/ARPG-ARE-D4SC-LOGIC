#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AreArpg.Core;

namespace AreArpg.PlayMode.Tests
{
    // One quiet route only. Any fight, gathering, reward, clue or unrelated
    // change is a failure here. Never filter fields out of the stored save.
    internal sealed class PilotMansionCheckpoint
    {
        const string Route = "resource-land.v1";
        const string Patrol = "openworld-packs.v1";
        const string Gather = "wildwood-gathering.v1";
        const string Moon = "openworld-pilot-moon.v1";
        const ulong LunarCycle = 4 * 14400UL;
        readonly ulong startingMoon;
        ulong returnedMoon;
        readonly string village;
        readonly SortedDictionary<string, string> parked;
        readonly CharacterProgression profile;
        readonly OpenWorldPilotTransitState gate;
        readonly string gathering;
        readonly int health;
        ulong? returnedPatrol;
        internal readonly ulong InitialPatrol;

        internal PilotMansionCheckpoint(string original, OpenWorldPilotTransitState outbound, PilotMansionCheckpoint previous)
        {
            gate = outbound;
            profile = Read(original, "parked");
            var owner = Restore(profile);
            Require(!gate.Returning && gate.DistanceMm == 0 && OpenWorldPilotBridge.AnchorMatches(owner, gate) &&
                ResourceLandExpedition.CanDepart(owner), "Wrong departure owner");
            health = owner.PlayerHealth;
            var fields = original.Split('|');
            village = fields[2];
            parked = new SortedDictionary<string, string>(StringComparer.Ordinal);
            for (int i = 4; i < fields.Length - 1; i++)
            {
                int split = fields[i].IndexOf('=');
                parked.Add(fields[i].Substring(0, split), fields[i].Substring(split + 1));
            }
            Require(!parked.ContainsKey(Route) && !parked.ContainsKey(OpenWorldPilotTransitState.Id), "Route already active");
            if (previous == null)
            {
                Require(!parked.ContainsKey(Patrol) && !parked.ContainsKey(Gather), "Expected first departure");
            }
            else
            {
                Require(previous.returnedPatrol.HasValue, "Previous return was not checked");
                InitialPatrol = previous.returnedPatrol.Value;
                startingMoon = previous.returnedMoon;
                Require(parked.TryGetValue(Patrol, out var savedPack) && savedPack == Pack(InitialPatrol) &&
                    parked.TryGetValue(Gather, out var savedGather) && savedGather == previous.gathering,
                    "Previous expedition receipts changed in the village");
            }
            Require(startingMoon == 0 ? !parked.ContainsKey(Moon) :
                parked.TryGetValue(Moon, out var savedMoon) &&
                savedMoon == Encode(startingMoon.ToString(CultureInfo.InvariantCulture)),
                "Completed moon time changed before departure");
            ulong seed = unchecked(gate.Seed ^ gate.ParkedTick * 0x9E3779B97F4A7C15UL);
            gathering = Encode("2," + seed.ToString("X16", CultureInfo.InvariantCulture) + ",0,0");
        }

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException(detail);
        }

        static CharacterProgression Read(string text, string phase)
        {
            if (!text.StartsWith("AC22|1|", StringComparison.Ordinal) ||
                !CharacterProgression.TryLoad(text, out var saved) || saved.SaveString() != text)
                throw new InvalidDataException(phase + " invalid or noncanonical AC22");
            return saved;
        }

        ArenaSimulation Restore(CharacterProgression p)
        {
            var owner = new ArenaSimulation(gate.Seed, p);
            Require(owner.ResumeHealthCheckpoint() && owner.PlayerXmm == gate.AnchorXmm &&
                owner.PlayerZmm == gate.AnchorZmm && owner.CurrentTick == gate.ParkedTick,
                "Village anchor, tick or health checkpoint changed");
            return owner;
        }

        static string Encode(string token) => Convert.ToBase64String(Encoding.UTF8.GetBytes(token));

        // This walk avoids all patrols. Positions follow the public patrol
        // catalogue exactly here, including when a second outing resumes them.
        static string Pack(ulong tick)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                w.Write(1);
                w.Write(tick);
                // No site, attacker or target. All timers and aim are clear.
                foreach (int value in new[] { -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, CombatV2Rules.StaminaMax, 0, 0, 0, 0 })
                    w.Write(value);
                w.Write(19);
                int count = 0;
                for (int site = 0; site < OpenWorldPilotPatrols.Count; site++)
                    for (int m = 0; m < OpenWorldPilotPatrols.MemberCount(site); m++)
                    {
                        var q = OpenWorldPilotPatrols.Position(site, m, tick);
                        w.Write(240 + m * 60);
                        w.Write(q.X);
                        w.Write(q.Z);
                        w.Write(0);
                        count++;
                    }
                Require(count == 19, "Review the authored patrol roster");
                return Encode(Convert.ToBase64String(stream.ToArray()));
            }
        }

        internal void At(string stage, string save, ulong patrol, ulong sky, bool inside, long x, long z)
        {
            string token = ResourceLandRouteState.RouteId + "|" + ResourceLandRouteState.LayoutHash +
                FormattableString.Invariant($"|{gate.Seed:X16}|{gate.ParkedTick}|{gate.AnchorXmm}|{gate.AnchorZmm}") +
                (sky == 0 ? "" : "|n" + sky.ToString(CultureInfo.InvariantCulture)) +
                (inside ? "|mansion|" : "|wildwood|") + FormattableString.Invariant($"{x}|{z}");
            Exact(stage, save, patrol, token);
        }

        internal void Home(string save, ulong patrol, ulong outingSky)
        {
            // Time under the roof advances the moon while the outdoor patrol is parked.
            ulong next = (startingMoon + outingSky % LunarCycle) % LunarCycle;
            Exact("returned", save, patrol, null, next);
            returnedMoon = next;
            returnedPatrol = patrol;
        }

        void Exact(string stage, string save, ulong patrol, string route, ulong? completedMoon = null)
        {
            var loaded = Read(save, stage);
            var owner = Restore(loaded);
            Require(loaded.TotalExperience == profile.TotalExperience && loaded.LootCollected == profile.LootCollected &&
                loaded.LifetimeKills == profile.LifetimeKills && owner.PlayerHealth == health && !owner.LootOnGround,
                stage + " unexpected reward, kill, drop or health change");
            var fields = save.Split('|');
            Require(fields[2] == village, stage + " parked base changed");
            var expected = new SortedDictionary<string, string>(parked, StringComparer.Ordinal)
            {
                [Patrol] = Pack(patrol),
                [Gather] = gathering
            };
            if (route != null) expected.Add(Route, Encode(route));
            if (completedMoon.HasValue)
            {
                if (completedMoon.Value == 0) expected.Remove(Moon);
                else expected[Moon] = Encode(completedMoon.Value.ToString(CultureInfo.InvariantCulture));
            }
            Require(fields.Length == expected.Count + 5 && fields[3] == expected.Count.ToString(CultureInfo.InvariantCulture),
                stage + " unexpected section count");
            int index = 4;
            foreach (var field in expected)
                Require(fields[index++] == field.Key + "=" + field.Value, stage + " changed section " + field.Key);
            // The final field is checked by TryLoad and the exact canonical re-encode in Read.
        }
    }
}
#endif
