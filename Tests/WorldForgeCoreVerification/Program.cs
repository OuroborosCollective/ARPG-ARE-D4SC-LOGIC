using System;
using System.Collections.Generic;
using System.IO;
using AshenCrypt.WorldForge.EditorTools;
using System.Linq;
using AshenCrypt.WorldForge.Core;
internal static class Program
{
    static int failures;
    static int scenarios;
    static ForgedWorldMap Map() => new ForgedWorldMap(0,0,1000,3,3,new int[9],new[]{true,true,true,true},
        new[]{new ForgedObstacle(1000,1000,100,ForgedObstacleFlags.BlocksMovement)},
        new[]{new ForgedPoiRecord("camp",ForgedPoiKind.Landmark,1000,1000,300,"safe")});
    static ForgedWorldMap Slope() => new ForgedWorldMap(0,0,1000,3,3,
        new[]{0,1000,2000, 0,1000,2000, 0,1000,2000},
        new[]{true,true,true,true}, Array.Empty<ForgedObstacle>(), Array.Empty<ForgedPoiRecord>());
    static ForgedWorldMap PartlyBlocked() => new ForgedWorldMap(0,0,1000,3,3,new int[9],
        new[]{false,true,true,true}, Array.Empty<ForgedObstacle>(), Array.Empty<ForgedPoiRecord>());
    static ForgedWorldMap SightWall() => new ForgedWorldMap(0,0,1000,5,5,new int[25],
        new bool[16].Select(_ => true).ToArray(),
        new[]{new ForgedObstacle(2000,0,200,ForgedObstacleFlags.BlocksSight)},
        new[]{new ForgedPoiRecord("gate",ForgedPoiKind.Waypoint,2000,0,50,"north,stone"),
              new ForgedPoiRecord("home",ForgedPoiKind.NpcHome,0,0,10,"safe")});
    static void Check(bool ok,string message) { if(!ok)throw new Exception(message); }
    static void Run(string name,Action test)
    {
        scenarios++;
        try { test();Console.WriteLine("PASS "+name); }
        catch(Exception e) { failures++;Console.Error.WriteLine("FAIL "+name+": "+e.Message); }
    }
    static int Main(string[] args)
    {
        // Erzeugt die Fjordkarte reproduzierbar ohne Unity. Veröffentlichte Bytes werden nie überschrieben, nur bestätigt.
        if (args.Length == 1 && args[0] == "--bake-fjord")
        {
            string path = WFRotwellenFjordPlan.ResourceFolder + "/" + WFRotwellenFjordPlan.AssetName + ".bytes";
            byte[] baked = WFRotwellenFjordPlan.Bake().ToBytes();
            if (File.Exists(path))
            {
                if (!File.ReadAllBytes(path).SequenceEqual(baked)) { Console.Error.WriteLine("Veröffentlichte Fjordkarte weicht ab; neue Version backen: " + path); return 1; }
            }
            else File.WriteAllBytes(path, baked);
            Console.WriteLine(path + ": " + ForgedWorldMap.FromBytes(baked).ContentHash.ToString("X16"));
            return 0;
        }
        // Backt ein gemessenes Raster (private Orte wie Immergrün) ohne Unity. Eine vorhandene, abweichende Karte bleibt unberührt.
        if (args.Length == 3 && args[0] == "--bake-grid")
        {
            byte[] baked;
            using (var reader = new StreamReader(args[1])) baked = WFGridBake.Read(reader).ToBytes();
            if (File.Exists(args[2]) && !File.ReadAllBytes(args[2]).SequenceEqual(baked)) { Console.Error.WriteLine("Vorhandene Karte weicht ab; erst entfernen: " + args[2]); return 1; }
            if (!File.Exists(args[2])) File.WriteAllBytes(args[2], baked);
            Console.WriteLine(args[2] + ": " + ForgedWorldMap.FromBytes(baked).ContentHash.ToString("X16"));
            return 0;
        }
        Run("grid-bake-reads-a-measured-grid-byte-for-byte", () => {
            var heights = new[] { 5, -7, 70000, 0, 1, 2, -90000, 3, 4 };
            var cells = new[] { true, false, true, true };
            var pois = new[] { new ForgedPoiRecord("arrival", ForgedPoiKind.Waypoint, 250, 250, 3000, "exit"), new ForgedPoiRecord("hall", ForgedPoiKind.Landmark, 750, 750, 0, "") };
            var expected = new ForgedWorldMap(-500, -500, 500, 3, 3, heights, cells, Array.Empty<ForgedObstacle>(), pois);
            string h = Convert.ToBase64String(heights.SelectMany(BitConverter.GetBytes).ToArray()), w = Convert.ToBase64String(cells.Select(c => (byte)(c ? 1 : 0)).ToArray());
            string text = "WFGRID 1\nmap -500 -500 500 3 3\npoi arrival Waypoint 250 250 3000 exit\npoi hall Landmark 750 750 0 -\nheights " + h + "\nwalk " + w + "\n";
            var map = WFGridBake.Read(new StringReader(text));
            Check(map.ToBytes().SequenceEqual(expected.ToBytes()) && map.ContentHash == expected.ContentHash, "grid text and constructor give the same bytes");
            Check(map.IsWalkableCell(0, 0) && !map.IsWalkableCell(1, 0) && map.FindPoi("hall").Tags == "" && map.HeightMm(500, -500) == 70000, "cells, anchors and heights as written");
            foreach (string bad in new[] { text.Replace("WFGRID 1", "WFGRID 2"), text.Replace("map -500 -500 500 3 3", "map -500 -500 500 4 3"), text.Replace("Waypoint", "Harbour"),
                         text.Replace("walk " + w, "walk " + Convert.ToBase64String(new byte[] { 1, 0, 2, 1 })), text.Replace("heights " + h + "\n", ""), text + "walk " + w + "\n" })
            {
                bool refused = false;
                try { WFGridBake.Read(new StringReader(bad)); } catch (FormatException) { refused = true; }
                Check(refused, "a wrong grid file is refused");
            }
            // Only what the map reader can read again (review of PR #295): anchor texts up to 4096 UTF-8 bytes, up to 65536 anchors.
            string Grid(string pois) => "WFGRID 1\nmap -500 -500 500 3 3\n" + pois + "heights " + h + "\nwalk " + w + "\n";
            string longest = new string('ä', 2048), tooLong = longest + "a";
            Check(WFGridBake.Read(new StringReader(Grid("poi " + longest + " Landmark 0 0 0 " + longest + "\n"))).FindPoi(longest) != null, "anchor texts of exactly 4096 bytes are read");
            var many = new System.Text.StringBuilder(); for (int i = 0; i < 65536; i++) many.Append("poi p").Append(i).Append(" Waypoint 0 0 0 -\n");
            Check(WFGridBake.Read(new StringReader(Grid(many.ToString()))).Pois.Count == 65536, "exactly 65536 anchors are read");
            foreach (string bad in new[] { Grid("poi " + tooLong + " Landmark 0 0 0 -\n"), Grid("poi id Landmark 0 0 0 " + tooLong + "\n"), Grid(many + "poi one-more Waypoint 0 0 0 -\n") })
            {
                bool refused = false;
                try { WFGridBake.Read(new StringReader(bad)); } catch (FormatException) { refused = true; }
                Check(refused, "anchors the map reader cannot read are refused");
            }
        });
        Run("regional-bake-rejects-isolated-but-standable-anchor", () => {
            var cells = Enumerable.Repeat(true, 25).ToArray();
            for (int row = 0; row < 5; row++) cells[row * 5 + 2] = false;
            var anchors = new[] {
                new ForgedPoiRecord("arrival", ForgedPoiKind.Waypoint, 1500, 2500, 0, ""),
                new ForgedPoiRecord("onward", ForgedPoiKind.Waypoint, 3500, 2500, 0, "") };
            var map = new ForgedWorldMap(0, 0, 1000, 6, 6, new int[36], cells, Array.Empty<ForgedObstacle>(), anchors);
            var report = WFRegionalWalkability.Measure(map, 450);
            Check(report.UnwalkableCellCount == 5 && report.CellCount == 25, "blocked area");
            Check(report.UnreachableAnchors.SequenceEqual(new[]{"onward"}), "disconnected anchor");
            Check(WFRegionalWalkability.Measure(map, long.MaxValue).UnreachableAnchors.Length == 2, "oversize footprint");

        });
        Run("published-borderland-maps-reach-every-authored-anchor", () => {
            var maps = Directory.GetFiles("Assets/Resources/ARE/RegionalMaps", "*.bytes").OrderBy(path => path, StringComparer.Ordinal)
                .Concat(new[]{"Assets/Resources/ARE/JourneyMaps/Wald_256_731906.bytes"}).ToArray();
            Check(maps.Length == 7, "pilot, five regional landscapes and the Rotwellen fjord");
            foreach (var path in maps) {
                var map = ForgedWorldMap.FromBytes(File.ReadAllBytes(path));
                var report = WFRegionalWalkability.Measure(map, 450);
                Check(report.UnreachableAnchors.Length == 0, path + ": " + string.Join(", ", report.UnreachableAnchors));
                Console.WriteLine($"{path}: {map.ContentHash:X16}, {report.UnwalkableCellCount}/{report.CellCount} blocked cells, {map.Pois.Count} anchors reachable");
            }
        });
        Run("fjord-plan-bakes-the-published-bytes", () => {
            byte[] first = WFRotwellenFjordPlan.Bake().ToBytes(), second = WFRotwellenFjordPlan.Bake().ToBytes();
            Check(first.SequenceEqual(second), "repeated bake differs");
            Check(first.SequenceEqual(File.ReadAllBytes(WFRotwellenFjordPlan.ResourceFolder + "/" + WFRotwellenFjordPlan.AssetName + ".bytes")),
                "published fjord map is not the bake of the plan");
            var map = ForgedWorldMap.FromBytes(first);
            Check(map.Pois.Count == WFRotwellenFjordPlan.Parcels.Length + WFRotwellenFjordPlan.Solids.Length + 1 && map.FindPoi("fjord.hochsitz") != null, "zone anchors");
            Check(map.CanStand(-42000, 133000, 450) && !map.CanStand(-50000, 107000, 450) && !map.CanStand(-55000, 8000, 450), "floor, pillar, hall of the reds");
        });
        Run("plan-bake-rejects-off-grid-walls", () => {
            Check(Throws(() => WFPlanBake.Bake(0, 0, 1000, 3, 3, new[] { new WFPlanBake.Rect("a", 0, 2000, 0, 2000) },
                new[] { new WFPlanBake.Rect("b", 500, 1000, 0, 1000) }, (x, z) => 0, null)), "off-grid solid accepted");
            var map = WFPlanBake.Bake(0, 0, 1000, 3, 3, new[] { new WFPlanBake.Rect("a", 0, 2000, 0, 2000) },
                new[] { new WFPlanBake.Rect("b", 1000, 2000, 0, 1000) }, (x, z) => (int)z, null);
            Check(map.IsWalkableCell(0, 0) && !map.IsWalkableCell(1, 0) && map.IsWalkableCell(1, 1) && map.HeightMm(0, 1500) == 1500, "cells and heights");
        });
        Run("obstacle-exposure-cannot-change-collision-or-hash",()=>{
            var m=Map();byte[] before=m.ToBytes();ulong hash=m.ContentHash;
            try { if(m.Obstacles is IList<ForgedObstacle> list)list[0]=new ForgedObstacle(1700,1700,100,ForgedObstacleFlags.BlocksMovement); }
            catch(NotSupportedException) { }
            Check(!m.CanStand(1000,1000,50),"external collection mutation removed real collision");
            Check(before.SequenceEqual(m.ToBytes()),"external mutation changed serialized content");
            Check(m.ContentHash==hash && ForgedWorldMap.FromBytes(m.ToBytes()).ContentHash==hash,"content identity drifted");
        });
        Run("poi-exposure-cannot-change-identity-or-serialization",()=>{
            var m=Map();byte[] before=m.ToBytes();
            try { if(m.Pois is IList<ForgedPoiRecord> list)list[0]=new ForgedPoiRecord("mutated",ForgedPoiKind.Landmark,1700,1700,20,""); }
            catch(NotSupportedException) { }
            Check(m.FindPoi("camp")!=null && m.FindPoi("mutated")==null,"external collection mutation replaced map POI");
            Check(before.SequenceEqual(m.ToBytes()),"POI mutation changed serialized content");
        });
        Run("bounds-and-walkable-queries",()=>{
            var m=Map();
            Check(m.WidthMm==2000 && m.DepthMm==2000 && m.CellsX==2 && m.CellsZ==2,"derived dimensions");
            Check(m.InBounds(0,0) && m.InBounds(2000,2000),"corner points are inside");
            Check(!m.InBounds(-1,0) && !m.InBounds(2001,0) && !m.InBounds(0,2001),"outside points are rejected");
            Check(m.IsWalkableCell(0,0) && m.IsWalkableCell(1,1),"in-range walkable cells");
            Check(!m.IsWalkableCell(-1,0) && !m.IsWalkableCell(2,0),"out-of-range cells are not walkable");
            Check(m.IsWalkablePoint(1500,1500),"walkable point");
            Check(!m.IsWalkablePoint(2500,0) && !m.IsWalkablePoint(-1,0),"out-of-bounds point is not walkable");
            var blocked=PartlyBlocked();
            Check(!blocked.IsWalkableCell(0,0) && !blocked.IsWalkablePoint(500,500),"blocked cell is not walkable");
            Check(blocked.IsWalkablePoint(1500,1500),"unblocked cell stays walkable");
        });
        Run("height-bilinear-interpolation-and-clamping",()=>{
            var m=Slope();
            Check(m.HeightMm(0,0)==0,"node height at origin");
            Check(m.HeightMm(1000,0)==1000,"node height one cell over");
            Check(m.HeightMm(500,0)==500,"half-cell interpolates linearly");
            Check(m.HeightMm(2000,0)==2000,"far node height");
            Check(m.HeightMm(-100,-100)==0,"negative coordinates clamp to the near edge");
            Check(m.HeightMm(99999,99999)==2000,"far coordinates clamp to the last node");
        });
        Run("canstand-radius-bounds-and-movement-obstacle",()=>{
            var m=Slope();
            Check(m.CanStand(1000,1000,450),"centre with radius inside the map");
            Check(!m.CanStand(100,100,450),"radius larger than the margin is rejected");
            Check(!m.CanStand(1000,1000,3000),"radius larger than the map is rejected");
            Check(m.CanStand(0,0,0),"zero radius at the corner is standable");
            var blocked=Map();
            Check(!blocked.CanStand(1000,1000,0),"a movement obstacle blocks the point");
            Check(!blocked.CanStand(1000,1000,50),"a movement obstacle blocks a radius");
            Check(blocked.CanStand(200,200,50),"a clear point stays standable");
        });
        Run("sight-is-blocked-by-a-sight-obstacle",()=>{
            var m=SightWall();
            Check(!m.HasSight(0,0,4000,0),"a sight obstacle blocks the line");
            Check(m.HasSight(0,0,0,4000),"a perpendicular line stays clear");
            Check(m.HasSight(1000,0,1500,0),"a short clear line stays visible");
        });
        Run("poi-find-tags-and-containment",()=>{
            var m=SightWall();
            var gate=m.FindPoi("gate");
            Check(gate!=null && gate.Kind==ForgedPoiKind.Waypoint,"find POI by id");
            Check(m.FindPoi("missing")==null,"unknown POI id returns null");
            Check(m.FindPois(ForgedPoiKind.NpcHome).Count==1 && m.FindPois(ForgedPoiKind.Shrine).Count==0,"find POIs by kind");
            Check(gate.HasTag("north") && gate.HasTag("STONE") && !gate.HasTag("south"),"tags are trimmed and case-insensitive");
            Check(!gate.HasTag("") && !gate.HasTag(null),"empty tag is never matched");
            Check(gate.Contains(2000,0) && gate.Contains(2040,0) && !gate.Contains(2100,0),"containment radius");
        });
        Run("serialization-roundtrip-and-corruption-rejection",()=>{
            var m=SightWall();
            byte[] bytes=m.ToBytes();
            var back=ForgedWorldMap.FromBytes(bytes);
            Check(back.ContentHash==m.ContentHash,"content hash survives a round-trip");
            Check(back.ToBytes().SequenceEqual(bytes),"byte-identical re-serialization");
            Check(back.FindPoi("gate")!=null && back.CanStand(0,0,0),"restored map answers queries");
            var corrupt=(byte[])bytes.Clone();corrupt[bytes.Length/2]^=0xFF;
            Check(Throws(()=>ForgedWorldMap.FromBytes(corrupt)),"a flipped byte is rejected");
            Check(Throws(()=>ForgedWorldMap.FromBytes(bytes.Take(bytes.Length-1).ToArray())),"truncated data is rejected");
            Check(Throws(()=>ForgedWorldMap.FromBytes(new byte[]{1,2,3})),"too-short data is rejected");
            var badMagic=(byte[])bytes.Clone();badMagic[0]^=0xFF;
            Check(Throws(()=>ForgedWorldMap.FromBytes(badMagic)),"bad magic is rejected");
        });
        Run("fnv1a64-is-deterministic-and-sensitivity-to-input",()=>{
            Check(ForgedWorldMap.Fnv1a64(Array.Empty<byte>())==14695981039346656037UL,"empty input is the FNV offset basis");
            var a=new byte[]{1,2,3,4};var b=new byte[]{1,2,3,4};
            Check(ForgedWorldMap.Fnv1a64(a)==ForgedWorldMap.Fnv1a64(b),"identical input hashes identically");
            Check(ForgedWorldMap.Fnv1a64(a)!=ForgedWorldMap.Fnv1a64(new byte[]{1,2,3,5}),"a changed byte changes the hash");
            Check(ForgedWorldMap.Fnv1a64(a,2)!=ForgedWorldMap.Fnv1a64(a),"a shorter prefix hashes differently");
        });
        Run("constructor-rejects-invalid-dimensions",()=>{
            Check(Throws(()=>new ForgedWorldMap(0,0,0,3,3,new int[9],new bool[4],null,null)),"non-positive spacing is rejected");
            Check(Throws(()=>new ForgedWorldMap(0,0,1000,1,3,new int[3],new bool[2],null,null)),"fewer than 2x2 nodes is rejected");
            Check(Throws(()=>new ForgedWorldMap(0,0,1000,3,3,new int[8],new bool[4],null,null)),"height node count mismatch is rejected");
            Check(Throws(()=>new ForgedWorldMap(0,0,1000,3,3,new int[9],new bool[3],null,null)),"walkable cell count mismatch is rejected");
        });
        Console.WriteLine("RESULT: "+(scenarios-failures)+"/"+scenarios+" real world-map scenarios passed");
        return failures==0?0:1;
    }
    static bool Throws(Action action)
    {
        try { action();return false; } catch(FormatException) { return true; } catch(ArgumentException) { return true; }
    }
}
