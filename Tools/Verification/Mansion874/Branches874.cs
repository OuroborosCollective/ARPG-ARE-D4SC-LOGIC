using System;
using System.IO;
using AreArpg.Core;
using F = AreArpg.TestFixtures.MansionRouteFixture;

internal static class PorchRoute874
{
    static void Check(bool success, string why) { if (!success) throw new Exception(why); }
    static void Main()
    {
        byte[] bytes = File.ReadAllBytes("Assets/Resources/ARE/ResourceLand/Wildwood.bytes");
        var profile = CharacterProgression.CreateEntryProfile();
        Check(profile.EnterVillage(), "village"); profile.Social.EnableForge();
        var game = new ArenaSimulation(9863,profile);
        Check(game.CompleteArrivalScene(),"arrival");
        game.SetMoveInput(10000,0);
        for (int i=0;i<52 && game.PlayerXmm<19500;i++) game.Step();
        game.SetMoveInput(0,10000);
        for (int i=0;i<52 && game.PlayerZmm< -350;i++) game.Step();
        game.SetMoveInput(0,0);
        var land = new ResourceLandExpedition(bytes);
        Check(land.TryBind(game), "depart");
        int walked=0,loads=0,alternates=0;
        Console.WriteLine($"radius {ArenaSimulation.PlayerRadiusMm}");
        void Sample(string label) {
            var point=game.Progression.ResourceLandRoute.Value;
            Check(point.Xmm==land.Xmm && point.Zmm==land.Zmm && point.InMansion==land.InMansion,"route receipt");
            long x=land.Xmm+OpenWorldPilotProjection.WildwoodOffsetXmm, y=land.Ymm+OpenWorldPilotProjection.WildwoodOffsetYmm, z=land.Zmm+OpenWorldPilotProjection.WildwoodOffsetZmm;
            var raw=game.Progression.SaveString();
            Check(CharacterProgression.TryLoad(raw,out var loaded) && loaded.SaveString()==raw,"save byte equality");
            var reload=new ArenaSimulation(9863,loaded);
            var test=new ResourceLandExpedition(bytes);
            Check(test.TryBind(reload) && test.Xmm==land.Xmm && test.Zmm==land.Zmm && test.Ymm==land.Ymm && test.InMansion==land.InMansion && test.UnderMansionRoof==land.UnderMansionRoof,"cold reload "+label);
            Check(test.CanSetMansion==land.CanSetMansion,"reload interaction");
            if (label!="reload" && test.CanSetMansion && test.InMansion)
            {
                Check(test.TrySetMansion(false) && !test.InMansion,"legal early leave");
                var exitSave=reload.Progression.SaveString();
                Check(CharacterProgression.TryLoad(exitSave,out var exitState) && exitState.SaveString()==exitSave,"exit receipt");
                var after=new ResourceLandExpedition(bytes);
                Check(after.TryBind(new ArenaSimulation(9863,exitState)) && !after.InMansion && !after.UnderMansionRoof && after.CanSetMansion && after.Xmm==land.Xmm && after.Ymm==land.Ymm && after.Zmm==land.Zmm,"restored early leave");
                Console.WriteLine($"alternate {x} {y} {z} {after.InMansion} {after.UnderMansionRoof} {after.CanSetMansion}");
                Check(after.TrySetMansion(true),"reopen");
                alternates++;
            }
            loads++;
            Console.WriteLine($"{label} {x} {y} {z} {land.InMansion} {land.UnderMansionRoof} {land.CanSetMansion}");
            if (label=="reload") { game=reload;land=test; }
        }
        void Step(long x,long z) {
            long mag=FixedMath.IntegerSqrt(x*x+z*z);
            long px=land.Xmm+x*ArenaSimulation.PlayerSpeedMmPerTick/mag;
            long pz=land.Zmm+z*ArenaSimulation.PlayerSpeedMmPerTick/mag;
            land.Step(x,z,10000);
            Check(land.Xmm==px && land.Zmm==pz,"blocked "+walked);
            walked++;
        }
        void Walk(int[][] legs,string phase) {
            foreach(var leg in legs)for(int i=0;i<leg[2];i++) { Step(leg[0],leg[1]); Sample(phase); }
        }
        void Lattice(bool back) {
            var runs=F.WalkToOldApproach.Split(' '); if(back) Array.Reverse(runs);
            foreach(string run in runs) {
                int speed=back?-10000:10000;
                for(int i=0;i<int.Parse(run.Substring(1));i++) Step(run[0]=='E'?speed:run[0]=='W'?-speed:0,run[0]=='N'?speed:run[0]=='S'?-speed:0);
            }
        }
        Lattice(false);
        Walk(F.OntoOldApproach,"start");Walk(F.Forecourt,"forecourt");Walk(F.Keeper,"keeper");
        Check(land.AtMansionApproach && !land.InMansion && land.TrySetMansion(true),"enter");
        Sample("entered");Walk(F.Hall,"in");
        Check(land.UnderMansionRoof && land.Xmm==F.HallXmm && land.Zmm==F.HallZmm,"hall");
        Sample("reload");Walk(F.Reversed(F.Hall),"out");
        Check(land.TrySetMansion(false) && !land.InMansion,"leave");Sample("left");
        Walk(F.Reversed(F.Keeper),"from-keeper");Walk(F.Reversed(F.Forecourt),"return");Walk(F.Reversed(F.OntoOldApproach),"end");
        Lattice(true);Check(land.AtReturn && land.TryReturn(),"village return");
        Check(walked==2546 && loads==161,"case count");
        Check(alternates==10,"all toggles"); Console.WriteLine($"PASS steps {walked} reloads {loads} alternates {alternates}");
    }
}
