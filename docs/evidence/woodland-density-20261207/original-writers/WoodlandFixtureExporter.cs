using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Globalization;
using AreArpg.Core;
using AreArpg.TestFixtures;

// Test-only exporter. The original Core and project files remain unchanged.
// The arranged saves are not production player data or Unity runtime evidence.
internal static class WoodlandFixtureExporter
{
    private static object Capture(string id, string authorSha, int layoutRevision, ArenaSimulation original)
    {
        string save = original.Progression.SaveString();
        if (!CharacterProgression.TryLoad(save, out var loaded) || loaded.SaveString() != save)
            throw new Exception(id + ": original writer rejected its own canonical save");
        var restored = new ArenaSimulation(71, loaded, 1, LootCatalog.Version1);
        ulong worldHash = restored.ComputeWorldHash();
        ulong layoutSignature = WoodlandCollisionFixtureContract.Signature(restored.Progression.Woodland.Layout);
        ulong after40NorthHash = WoodlandCollisionFixtureContract.WalkNorth40(restored);
        return new
        {
            id,
            authorSha,
            save,
            saveSha256 = WoodlandCollisionFixtureContract.Sha256(save),
            token = WoodlandCollisionFixtureContract.WoodlandToken(save),
            layoutRevision,
            monsterCount = original.Progression.Woodland.Monsters.Length,
            worldHash,
            after40NorthHash,
            layoutSignature
        };
    }

    private static int Main(string[] args)
    {
        if (args.Length != 4) throw new ArgumentException("Expected FAMILY AUTHOR_SHA LAYOUT_REVISION OUTPUT_JSON");
        string family = args[0], author = args[1], output = args[3];
        int layout = int.Parse(args[2], CultureInfo.InvariantCulture);
        var plain = WoodlandTests.Enter(71);
        var pending = WoodlandTests.Enter(71);
        pending.Progression.Equipment.Enable(pending.Progression);
        var knight = pending.Monsters.First(m => m.Kind == 1);
        if (knight.Id != 201) throw new Exception("Historical seed-71 fixture did not select knight 201");
        knight.Xmm = pending.PlayerXmm + 700;
        knight.Zmm = pending.PlayerZmm;
        knight.Health = 1;
        for (int tick = 0; tick < 80 && !knight.IsDead; tick++)
        {
            pending.ActivateSkill(0);
            pending.Step();
        }
        if (!knight.IsDead) throw new Exception("The actual historical attack did not kill the arranged knight");
        for (int tick = 0; tick < 20; tick++)
        {
            pending.SetMoveInput(0, 0);
            pending.Step();
        }
        if (pending.GroundLoot.Count(l => l.HasFieldPauldron) != 1)
            throw new Exception("The historical kill did not leave exactly one pending field pauldron");
        object[] records =
        {
            Capture(family + "-forest", author, layout, plain),
            Capture(family + "-pending", author, layout, pending)
        };
        string json = JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true }) + "\n";
        using (var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            byte[] data = new UTF8Encoding(false).GetBytes(json);
            stream.Write(data, 0, data.Length);
        }
        Console.WriteLine(family + ": 2 original-writer fixtures exported; " + output);
        return 0;
    }
}
