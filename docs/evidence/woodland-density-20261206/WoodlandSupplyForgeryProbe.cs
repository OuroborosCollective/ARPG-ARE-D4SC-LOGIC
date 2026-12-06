using System;
using System.IO;
using System.Linq;
using AreArpg.Core;

internal static class WoodlandSupplyForgeryProbe
{
    public static int Main(string[] args)
    {
        string prefix="pending-pauldron-low-hp-combat-fixture\t";
        string saved=File.ReadLines(args[0]).Single(line=>line.StartsWith(prefix,StringComparison.Ordinal)).Substring(prefix.Length);
        if(!CharacterProgression.TryLoad(saved,out var p))throw new Exception("Independent legacy save rejected before probe");
        var world=new ArenaSimulation(71,p,1,LootCatalog.Version2);
        var forged=LootCatalog.Version2.Supply(p.Woodland.Seed,1,p.Woodland.Tick,216,1,p.LootOrdinal,LootCatalog.GuaranteedFlag);
        p.Supplies.Add(forged,world.PlayerXmm,world.PlayerZmm);
        string attack=p.SaveString();
        File.WriteAllText(args[1],attack);
        bool accepted=CharacterProgression.TryLoad(attack,out var restored);
        Console.WriteLine("legacy_population="+p.Woodland.Monsters.Length);
        Console.WriteLine("guaranteed_supply_source=216; current_map_has_source="+p.Woodland.Monsters.Any(m=>m.Id==216));
        Console.WriteLine("forged_pending_supply_accepted="+accepted);
        return accepted?1:0;
    }
}
