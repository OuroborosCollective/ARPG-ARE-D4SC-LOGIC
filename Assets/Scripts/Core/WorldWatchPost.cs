using System;
using System.Collections.Generic;

namespace AreArpg.Core
{
    /// <summary>Fixed posts in authored side areas. IDs and coordinates in this revision are part of the checkpoint contract.</summary>
    public sealed class WorldWatchPost
    {
        public const int Ossuary = 101, Forecourt = 102, Kilns = 103, EmberSmithy = 104;
        public readonly int Id, Site, Health, Kind, StrikeDamage;
        public readonly long X, Z;
        public readonly MonsterFamily Family;
        public readonly MonsterRole Role;
        public readonly FjordPlace Fjord;
        public readonly string Name;
        public const long NoticeMm = 8500, TerritoryMm = 12000;

        private WorldWatchPost(int id,int site,int x,int z,int hp,MonsterFamily family,MonsterRole role,string name,FjordPlace fjord=FjordPlace.None,int strikeDamage=0)
        {
            Id=id; Site=site; X=x*1000L; Z=z*1000L; Health=hp; Family=family; Role=role; Name=name; Fjord=fjord;
            StrikeDamage=strikeDamage==0?MonsterRoles.AttackDamage(role):strikeDamage;
            Kind=role==MonsterRole.Shield || role==MonsterRole.Elite ? 1 : 0;
        }

        private static readonly WorldWatchPost[] Posts = {
            new WorldWatchPost(14000,Ossuary,0,-59,300,MonsterFamily.Undead,MonsterRole.Melee,"Gruftdiener"),
            new WorldWatchPost(14001,Ossuary,-3,-118,385,MonsterFamily.Undead,MonsterRole.Shield,"Siegelwache"),
            new WorldWatchPost(14002,Forecourt,-78,3,300,MonsterFamily.Undead,MonsterRole.Melee,"Grabknecht"),
            new WorldWatchPost(14003,Forecourt,-100,3,325,MonsterFamily.Undead,MonsterRole.Ranged,"Urnenschütze"),
            new WorldWatchPost(14004,Kilns,0,28,345,MonsterFamily.AshBrut,MonsterRole.Melee,"Schlackenwächter"),
            new WorldWatchPost(14005,3,40,-3,340,MonsterFamily.Human,MonsterRole.Melee,"Wegelagerer"),
            new WorldWatchPost(14006,3,48,-10,330,MonsterFamily.Human,MonsterRole.Ranged,"Wegschütze"),
            new WorldWatchPost(14007,4,42,-7,355,MonsterFamily.Human,MonsterRole.Shield,"Mühlenwache"),
            new WorldWatchPost(14008,4,51,-8,350,MonsterFamily.Human,MonsterRole.Ranged,"Armbrustwache"),
            new WorldWatchPost(14009,5,21,-6,330,MonsterFamily.Plague,MonsterRole.Melee,"Speicherschleicher"),
            new WorldWatchPost(14010,6,22,-6,380,MonsterFamily.Undead,MonsterRole.Shield,"Stifterwacht"),
            new WorldWatchPost(14011,7,23,-7,400,MonsterFamily.Plague,MonsterRole.Melee,"Schiefernager"),
            new WorldWatchPost(14012,9,29,-8,375,MonsterFamily.Human,MonsterRole.Melee,"Höhlenplünderer"),
            new WorldWatchPost(14013,10,35,-12,355,MonsterFamily.Human,MonsterRole.Ranged,"Kai-Plünderer"),
            new WorldWatchPost(14014,10,-42,35,395,MonsterFamily.Human,MonsterRole.Shield,"Torwache",FjordPlace.CastleRoad,130),
            new WorldWatchPost(14015,10,-39,52,365,MonsterFamily.Human,MonsterRole.Ranged,"Wallbogner",FjordPlace.CastleRoad,105),
            new WorldWatchPost(14016,10,-51,82,425,MonsterFamily.Human,MonsterRole.Shield,"Hofgardist",FjordPlace.Bailey,155),
            new WorldWatchPost(14017,10,-32,93,365,MonsterFamily.Human,MonsterRole.Ranged,"Zinnenschütze",FjordPlace.Bailey,120),
            new WorldWatchPost(14018,10,-40,118,575,MonsterFamily.Undead,MonsterRole.Elite,"Hütermarschall",FjordPlace.Hall,195),
            new WorldWatchPost(14019,EmberSmithy,47,-7,465,MonsterFamily.AshBrut,MonsterRole.Elite,"Schlackenvogt")
        };
        public static IReadOnlyList<WorldWatchPost> All { get; } = Array.AsReadOnly(Posts);
        public static WorldWatchPost Find(int id) => id>=14000 && id<14000+Posts.Length ? Posts[id-14000] : null;
        public bool OnWalkableGround(long x,long z)
        {
            if(Fjord!=FjordPlace.None)return FjordRoute.CanStand(x,z);
            if(Site==Ossuary)return ArenaSimulation.OssuaryCanStand(x,z);
            if(Site==Forecourt)return CourtLayout.CanStand(x,z);
            if(Site==Kilns)return KilnLayout.CanStand(x,z);
            return RegionalCourt.For(Site==EmberSmithy?11:Site).Allows(x,z);
        }
        public bool Contains(long x,long z,long limit)
        {
            // Bound before subtracting/squaring a possibly untrusted saved position.
            if(x<X-limit || x>X+limit || z<Z-limit || z>Z+limit) return false;
            long dx=x-X,dz=z-Z;
            if(dx*dx+dz*dz>limit*limit) return false;
            if(Fjord!=FjordPlace.None) return z>=24000 && FjordRoute.At(x,z)==Fjord;
            // The side rooms stop at their door. A bear family, mill healer or freight official stays safe outside it.
            if(Site>=3 && Site<=10) return x>=RegionalCourt.For(Site).Hall*1000L;
            return true;
        }
    }
}
