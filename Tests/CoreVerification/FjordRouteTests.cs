using System;
using System.Linq;
using AreArpg.Core;

internal static class FjordRouteTests
{
    static bool Legal(int x,int z)=>ArenaSimulation.CanStandInWoodland(10,null,x*1000L,z*1000L);
    static void Walk(ArenaSimulation game,int x,int z){
        for(int i=0;i<320;i++){
            long dx=x*1000L-game.PlayerXmm,dz=z*1000L-game.PlayerZmm;
            if(Math.Abs(dx)<550 && Math.Abs(dz)<550){game.SetMoveInput(0,0);return;}
            game.SetMoveInput(Math.Abs(dx)<500?0:Math.Sign(dx)*10000,Math.Abs(dz)<500?0:Math.Sign(dz)*10000);
            if(game.Monsters.Any(m=>!m.IsDead && Math.Abs(m.Xmm-game.PlayerXmm)<4500 && Math.Abs(m.Zmm-game.PlayerZmm)<4500)){
                game.ActivateSkill(0);game.ActivateSkill(1);
            }
            game.Step();
            if(game.GameOver)break;
        }
        throw new Exception($"Fjord walk to {x}/{z} stopped at {game.PlayerXmm}/{game.PlayerZmm}, HP {game.PlayerHealth}");
    }
    public static void Run(Action<bool,string> check)
    {
        foreach(var p in new[]{(-14,-4),(-42,-4),(-42,15),(-42,28),(-42,43),(-42,59),(-42,68),(-42,99),
            (-42,102),(-56,114),(-59,114),(-64,114),(-25,114),(-20,114),(-42,125),(-42,131),(-42,134)})
            check(Legal(p.Item1,p.Item2),"fjord-usable-door-or-room-"+p);
        foreach(var p in new[]{(-14,21),(-20,-8),(-55,9),(-53,73),(-61,94),(-57,109),(-26,119),(-50,107),(-40,137)})
            check(!Legal(p.Item1,p.Item2),"fjord-solid-house-pier-or-wall-"+p);
        check(FjordRoute.HasSight(-64000,114000,-20000,114000),"fjord-open-gallery-sight-through-two-portals");
        check(!FjordRoute.HasSight(-64000,109000,-42000,109000),"fjord-no-fire-through-west-archive-wall");
        check(!FjordRoute.HasSight(-52000,107000,-42000,107000),"fjord-native-pillar-blocks-shot");
        check(FjordRoute.HasSight(-42000,16000,-42000,98000),"fjord-road-and-real-gate-sight");
        check(!FjordRoute.HasSight(-55000,0,-55000,14000),"fjord-occupied-longhouse-blocks-ray");
        check(FjordRoute.HeightMm(-42000,125000)==0 && FjordRoute.HeightMm(-42000,128000)==1200 &&
            FjordRoute.HeightMm(-42000,133000)==2400,"fjord-ascending-throne-landing");
        var game=AschenzollTests.Station();game.Progression.AddWeaponUpgrade(2000);
        Walk(game,-10,-4);Walk(game,-42,-4);check(game.FjordPlace==FjordPlace.Village,"fjord-player-enters-settlement");
        Walk(game,-42,35);Walk(game,-42,85);Walk(game,-42,114);Walk(game,-64,114);Walk(game,-20,114);Walk(game,-42,114);Walk(game,-42,133);
        var x=game.PlayerXmm;var z=game.PlayerZmm;var clone=WoodlandTests.Reload(game);
        check(clone.PlayerXmm==x && clone.PlayerZmm==z && clone.FjordPlace==FjordPlace.Hall,"fjord-real-save-restores-distant-hall");
        Walk(clone,-42,85);Walk(clone,-42,14);Walk(clone,-42,-4);Walk(clone,-10,-4);
        check(clone.FjordPlace==FjordPlace.None && clone.InAschenzoll,"fjord-player-returns-from-castle-to-original-station");
        Walk(clone,0,-18);
        check(clone.AtWoodlandPassage,"fjord-original-woodland-exit-reachable-after-return");
    }
}
