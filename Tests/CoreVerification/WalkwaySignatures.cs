using System.Globalization;
using System.Text;
using AreArpg.Core;

/// <summary>Digests of generated journey and crypt geometry; only API that main had before the walkway revisions.</summary>
internal static class WalkwaySignatures
{
    internal static ulong Route(JourneyRouteLayout g)
    {
        var s = new StringBuilder();
        s.Append(g.LayoutHash.ToString("X16", CultureInfo.InvariantCulture)).Append('|');
        long half = g.CellMm / 2, low = g.OriginMm - half, high = g.OriginMm + (g.Size - 1L) * g.CellMm + half;
        for (long x = low; x <= high; x += half) for (long z = low; z <= high; z += half) s.Append(g.CanStand(x, z) ? '1' : '0');
        s.Append('|');
        g.Chest(0, out long cx, out long cz);
        var points = new (long x, long z)[] { (g.ReturnX, g.ReturnZ), (g.ForwardX, g.ForwardZ), (g.CaveX, g.CaveZ), (cx, cz) };
        foreach (var a in points) foreach (var b in points) s.Append(g.HasSight(a.x, a.z, b.x, b.z) ? '1' : '0');
        s.Append('|').Append(g.ChestCount).Append(':').Append(cx).Append(',').Append(cz).Append('|');
        for (int i = 0; i < g.MonsterCount; i++) { var m = g.Monster(i); s.Append(m.Id).Append(':').Append(m.Kind).Append(':').Append(m.Xmm).Append(':').Append(m.Zmm).Append(':').Append(m.MaxHealth).Append(';'); }
        return LootCatalog.HashText(s.ToString());
    }

    internal static ulong Cave(JourneyCaveLayout g)
    {
        var s = new StringBuilder();
        for (int x = 0; x < g.Size; x++) for (int z = 0; z < g.Size; z++) s.Append(g.IsFloor(x, z) ? '#' : '.');
        s.Append('|');
        for (long x = -27000; x <= 27000; x += 1000) for (long z = -27000; z <= 27000; z += 1000) s.Append(g.CanStand(x, z) ? '1' : '0');
        s.Append('|').Append(g.HasSight(0, -24000, 0, 24000) ? '1' : '0').Append(g.HasSight(-16000, 0, 16000, 0) ? '1' : '0').Append('|');
        for (int i = 0; i < g.ChestCount; i++) { g.Chest(i, out long cx, out long cz); s.Append(cx).Append(',').Append(cz).Append(';'); }
        for (int i = 0; i < g.MonsterCount; i++) { var m = g.Monster(i); s.Append(m.Id).Append(':').Append(m.Kind).Append(':').Append(m.Xmm).Append(':').Append(m.Zmm).Append(':').Append(m.MaxHealth).Append(';'); }
        return LootCatalog.HashText(s.ToString());
    }

    internal static ulong Crypt(CryptDungeonLayout map)
    {
        var s = new StringBuilder();
        for (int x = -6; x <= 6; x++) for (int z = -6; z <= 6; z++) s.Append(map.IsFloor(x, z) ? '#' : '.');
        bool open = map.GateOpen;
        foreach (bool gate in new[] { false, true })
        {
            map.GateOpen = gate; s.Append('|');
            for (long x = -26000; x <= 26000; x += 1000) for (long z = -26000; z <= 26000; z += 1000) s.Append(map.CanStand(x, z) ? '1' : '0');
            s.Append(map.HasSight(0, -20000, 0, 16000) ? '1' : '0').Append(map.HasSight(-16000, -4000, 16000, -4000) ? '1' : '0');
        }
        map.GateOpen = open;
        s.Append('|').Append(map.ChestMask).Append('|');
        for (int i = 0; i < 2; i++) if (map.HasChest(i)) { map.Chest(i, out long cx, out long cz); s.Append(cx).Append(',').Append(cz).Append(';'); }
        s.Append('|').Append(map.KeyXmm).Append(',').Append(map.KeyZmm).Append('|').Append(map.HasShrine).Append(map.ShrineXmm).Append(',').Append(map.ShrineZmm)
            .Append('|').Append(map.HasTrap).Append(map.TrapCellX).Append(',').Append(map.TrapCellZ).Append('|');
        for (int i = 0; i < map.MonsterCount; i++) { var m = map.Monster(i); s.Append(m.Id).Append(':').Append(m.Kind).Append(':').Append((int)m.Role).Append(':').Append(m.Xmm).Append(':').Append(m.Zmm).Append(':').Append(m.MaxHealth).Append(';'); }
        return LootCatalog.HashText(s.ToString());
    }
}
