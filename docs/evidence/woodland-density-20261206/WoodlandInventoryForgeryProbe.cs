using System;
using System.IO;
using System.Linq;
using AreArpg.Core;

internal static class WoodlandInventoryForgeryProbe
{
    public static int Main(string[] args)
    {
        string prefix="forest\t";
        string saved=File.ReadLines(args[0]).Single(line=>line.StartsWith(prefix,StringComparison.Ordinal)).Substring(prefix.Length);
        foreach(bool guaranteed in new[]{true,false})foreach(bool collected in new[]{true,false})
        {
            if(!CharacterProgression.TryLoad(saved,out var p))throw new Exception("Original historical save rejected");
            p.RecordKill();
            var item=guaranteed?LootCatalog.Version2.GenerateFlagged(p.Woodland.Seed,1,p.Woodland.Tick,216,1,p.LootOrdinal,LootCatalog.GuaranteedFlag)
                :LootCatalog.Version1.Generate(p.Woodland.Seed,1,p.Woodland.Tick,216,1,p.LootOrdinal);
            if(collected)p.CollectItem(item);
            else p.Woodland.Loot.Add(new LootState{Id=216,Xmm=0,Zmm=-45000,WeaponBonus=17,Item=item});
            string attack=p.SaveString();
            string kind=(guaranteed?"guaranteed":"generic")+"-"+(collected?"inventory":"pending");
            File.WriteAllText(Path.Combine(args[1],kind+".txt"),attack);
            Console.WriteLine(kind+"_accepted="+CharacterProgression.TryLoad(attack,out _));
        }
        return 0;
    }
}
