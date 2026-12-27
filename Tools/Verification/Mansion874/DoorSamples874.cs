using System;
using System.IO;
using AreArpg.TestFixtures;
static class DoorSamples874
{
    static void Main(string[] args)
    {
        foreach (var line in File.ReadLines(args[0]))
        {
            var a=line.Split(' ');
            if (a.Length != 7 || a[0]=="PASS") continue;
            long x=long.Parse(a[1]), z=long.Parse(a[3]);
            Console.WriteLine(MansionDoorProjection874.ShowClosed(bool.Parse(a[4]),x,z,x,z) ? "closed" : "open");
        }
    }
}
