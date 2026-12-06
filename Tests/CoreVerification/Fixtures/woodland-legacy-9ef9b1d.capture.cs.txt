using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AreArpg.Core;

internal static class WoodlandBaselineCapture
{
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static string Numbers(params object[] values) => string.Join(",", values.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture)));

    public static int Main(string[] args)
    {
        string destination = args[0];
        Directory.CreateDirectory(destination);
        var records = new List<string> { "# Frozen from unmodified production source 9ef9b1d2801cf607c47612430425dc8c06a6fdf8; seed 0..127.",
            "# seed<TAB>floor SHA256<TAB>height SHA256<TAB>chest mask/positions<TAB>first16 spawns<TAB>legacy loot SHA256<TAB>RNG state after original40 draws<TAB>next8 kinds" };
        for (ulong seed = 0; seed < 128; seed++)
        {
            var layout = new WoodlandLayout(seed);
            if (layout.MonsterCount != 16) throw new Exception("Baseline must have sixteen monsters");
            var floor = new StringBuilder(); var heights = new List<string>(); var loot = new List<string>();
            for (int x = -10; x <= 10; x++) for (int z = -13; z <= 13; z++)
            {
                floor.Append(layout.IsFloor(x,z) ? '1' : '0');
                heights.Add(layout.HeightMm(x * 4000L + 137, z * 4000L - 253).ToString(CultureInfo.InvariantCulture));
            }
            var chests = new List<string> { layout.ChestMask.ToString(CultureInfo.InvariantCulture) };
            for (int i = 0; i < 4; i++) { layout.Chest(i,out var x,out var z); chests.Add(Numbers(x,z)); }
            var monsters = new List<string>();
            for (int i = 0; i < 16; i++)
            {
                var m = layout.Monster(i);
                monsters.Add(Numbers(m.Id,m.Kind,m.Xmm,m.Zmm,m.PreviousXmm,m.PreviousZmm,m.Health,m.MaxHealth));
                ulong tick = (ulong)(101+i*17); int ordinal=i+1;
                loot.Add(LootCatalog.Version1.Generate(seed,1,tick,m.Id,m.Kind,ordinal).Token());
                loot.Add(LootCatalog.Version2.Generate(seed,1,tick,m.Id,m.Kind,ordinal)?.Token() ?? "-");
                loot.Add(LootCatalog.Version2.Supply(seed,1,tick,m.Id,m.Kind,ordinal)?.Token() ?? "-");
                if (m.Kind == 1) loot.Add(LootCatalog.Version2.GenerateFlagged(seed,1,tick,m.Id,m.Kind,ordinal,LootCatalog.GuaranteedFlag).Token());
            }
            // Original source has 8 clearing, 12 Join, 16 enemy and 4 chest draws, in that order.
            // The post-legacy RNG state and next values are captured independently of the changed generator.
            var rng = new DeterministicRng(seed ^ 0xF04E57UL);
            for (int i = 0; i < 40; i++) rng.Next64();
            string state=Numbers(rng.S0,rng.S1);
            string next=string.Join(",",Enumerable.Range(0,8).Select(_ => rng.Next64()%3==0 ? "1" : "0"));
            records.Add(string.Join("\t",seed.ToString(CultureInfo.InvariantCulture),Hash(floor.ToString()),Hash(string.Join(",",heights)),
                string.Join("/",chests),string.Join("/",monsters),Hash(string.Join("\n",loot)),state,next));
        }
        File.WriteAllLines(Path.Combine(destination,"woodland-legacy-9ef9b1d-layouts.txt"),records,new UTF8Encoding(false));

        var saves = new List<string> { "# Actual saves produced by unchanged 9ef9b1d production code; low-HP combat fixture explicitly identified below." };
        void Save(string key, ArenaSimulation world)
        {
            string save=world.Progression.SaveString();
            if(!CharacterProgression.TryLoad(save,out var loaded) || loaded.SaveString()!=save) throw new Exception("Invalid baseline save "+key);
            saves.Add(key+"\t"+save);
            saves.Add(key+"-token\t"+world.Progression.Woodland.Token());
        }
        Save("accepted-before-entry",WoodlandTests.Accepted());
        Save("forest",WoodlandTests.Enter());
        var pending=WoodlandTests.Enter();
        pending.Progression.Equipment.Enable(pending.Progression);
        var knight=pending.Monsters.First(m=>m.Kind==1);
        knight.Xmm=pending.PlayerXmm+700;knight.Zmm=pending.PlayerZmm;knight.Health=1;
        for(int tick=0;tick<20&&!knight.IsDead;tick++){pending.ActivateSkill(0);pending.Step();}
        if(!knight.IsDead || !pending.GroundLoot.Single().HasFieldPauldron)throw new Exception("Real kill did not grant pending shoulder");
        Save("pending-pauldron-low-hp-combat-fixture",pending);
        if(!pending.TryCollectLoot() || !pending.TrySetFieldPauldronEquipped(true))throw new Exception("Actual pickup/equip failed");
        Save("acquired-pauldron-low-hp-combat-fixture",pending);
        var exit=WoodlandTests.Enter();
        WoodlandTests.Walk(exit,0,-48000);
        exit=exit.TryTraversePassage() ?? throw new Exception("Actual south exit failed");
        Save("mill-awaiting-next-run",exit);
        File.WriteAllLines(Path.Combine(destination,"woodland-legacy-9ef9b1d-saves.txt"),saves,new UTF8Encoding(false));
        Console.WriteLine("Captured128 original layouts and5 canonical actual save/token pairs from9ef9b1d; production sources unchanged.");
        return 0;
    }
}
