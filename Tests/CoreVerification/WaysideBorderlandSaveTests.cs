using System;
using System.IO;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;

/// <summary>
/// #329 / PR #342, found 2026-12-14 in the main editor: a wayside creature of the Aschestraße chased the hero and the hunter
/// north past the passage into the borderland (allowed in play: the journey maps are loaded). The hero stood on the road,
/// so the checkpoint was the plain AC22 container, whose wayside section was then validated without the borderland and
/// rejected; the runtime's readback failed and every later save was refused ("no further overwrites allowed").
/// </summary>
internal static class WaysideBorderlandSaveTests
{
    internal static void Run(Action<bool, string> check)
    {
        ForgedWorldMap Read(string asset) => ForgedWorldMap.FromBytes(File.ReadAllBytes("Assets/Resources/ARE/" + asset + ".bytes"));
        var borderland = new BorderlandMaps(Read("RegionalMaps/" + RegionNetwork.Aschenstrasse), Read("RegionalMaps/" + RegionNetwork.AlteMuehle));
        var maps = new JourneyMapCatalog(borderland, new[] { Read("JourneyMaps/Wald_v1_731904") });
        if (!CharacterProgression.TryLoad(HunterEncounterTests.Road().Progression.SaveString(), maps, out var profile)) throw new InvalidDataException();
        var w = new ArenaSimulation(123, profile, BigInteger.One, LootCatalog.Version1, maps);
        w.Step();
        // The exact spot from the failing editor checkpoint: north of the road, outside the core square, standable borderland.
        const long x = 20744, z = 35937;
        check(!BorderlandMaps.InCore(x, z) && borderland.CanStand(3, x, z) && BorderlandMaps.InCore(w.PlayerXmm, w.PlayerZmm) &&
              w.Progression.Wayside.Creatures.Count == 5, "wayside-borderland-fixture");
        var chaser = w.Progression.Wayside.Creatures[3];
        chaser.Xmm = chaser.PreviousXmm = x; chaser.Zmm = chaser.PreviousZmm = z; chaser.Health = Math.Min(74, chaser.MaxHealth);
        string save = w.SaveHealthCheckpoint();
        check(save.StartsWith("AC22|", StringComparison.Ordinal), "wayside-borderland-hero-on-the-road-writes-plain-checkpoint");
        check(CharacterProgression.TryLoad(save, maps, out var back) && back.StableHash == w.Progression.StableHash &&
              back.Wayside.Creatures[3].Zmm == z, "wayside-creature-in-the-borderland-reads-back-with-the-maps");
    }
}
