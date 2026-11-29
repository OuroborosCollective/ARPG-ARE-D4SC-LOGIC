#!/usr/bin/env bash
set -euo pipefail
repo=$(git rev-parse --show-toplevel)
probe=$(mktemp -d)
trap 'rm -rf "$probe"' EXIT
cat >"$probe/Probe.csproj" <<'XML'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework></PropertyGroup>
  <ItemGroup><ProjectReference Include="$(AshenRepo)/Tests/CoreVerification/CoreVerification.csproj" /></ItemGroup>
</Project>
XML
cat >"$probe/Program.cs" <<'CS'
using System;
using System.IO;
using System.Security.Cryptography;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;

foreach (var (region, act) in new[] { (RegionNetwork.Aschenstrasse, 3), (RegionNetwork.AlteMuehle, 4) })
{
    var bytes = File.ReadAllBytes(Path.Combine(args[0], "Assets/Resources/ARE/RegionalMaps", region + ".bytes"));
    var map = ForgedWorldMap.FromBytes(bytes);
    int current = 0, lost = 0, outside = 0;
    for (long z = -27000; z <= 27000; z += 1000)
        for (long x = -27000; x <= 27000; x += 1000)
        {
            if (!ArenaSimulation.CanStandInHungerRegion(act, x, z)) continue;
            current++;
            if (!map.CanStand(x, z, ArenaSimulation.PlayerRadiusMm)) lost++;
        }
    for (long z = -125000; z <= 125000; z += 2000)
        for (long x = -125000; x <= 125000; x += 2000)
            if ((Math.Abs(x) > 27000 || Math.Abs(z) > 27000) && map.CanStand(x, z, ArenaSimulation.PlayerRadiusMm))
                outside++;
    var arrival = map.FindPoi("arrival");
    Console.WriteLine($"{region} hash={map.ContentHash:X16} sha256={Convert.ToHexString(SHA256.HashData(bytes))}");
    Console.WriteLine($"  extent={map.WidthMm}x{map.DepthMm} mm arrival=({arrival.Xmm},{arrival.Zmm})");
    Console.WriteLine($"  historical positions rejected={lost}/{current} outer samples admitted={outside}");
    Console.WriteLine($"  baked height at the mill shortcut coordinates={map.HeightMm(ArenaSimulation.MillShortcutXmm, ArenaSimulation.MillShortcutZmm)} mm");
}
CS
AshenRepo="$repo" dotnet run --project "$probe/Probe.csproj" -c Release -- "$repo"
