using System;
using System.Collections.Generic;

namespace AreArpg.Core
{
    public enum FjordPlace { None, HarbourRoad, Village, CastleRoad, Bailey, Hall }

    // Authored in whole metres. Only integer millimetres and the normal player radius enter movement.
    public static class FjordRoute
    {
        public const int SaveBoundMm=140000;
        public readonly struct Parcel
        {
            public readonly int West, East, South, North;
            public readonly FjordPlace Place;
            public readonly string Name;
            public Parcel(FjordPlace place, string name, int west, int east, int south, int north)
            { Place=place;Name=name;West=west;East=east;South=south;North=north; }
            public bool Covers(long x,long z) => x>=West*1000L && x<=East*1000L && z>=South*1000L && z<=North*1000L;
        }
        private static readonly Parcel[] Sections={
            new Parcel(FjordPlace.HarbourRoad,"Fährsteg",-24,-13,-7,-1),
            new Parcel(FjordPlace.Village,"Rotwellenhafen",-63,-24,-20,15),
            new Parcel(FjordPlace.CastleRoad,"Torgefälle",-46,-38,15,28),
            new Parcel(FjordPlace.CastleRoad,"Klippenweg",-52,-37,28,43),
            new Parcel(FjordPlace.CastleRoad,"Schlangenkehre",-48,-32,43,59),
            new Parcel(FjordPlace.CastleRoad,"Torbrücke",-46,-38,59,68),
            new Parcel(FjordPlace.Bailey,"Vorburg",-66,-18,68,99),
            new Parcel(FjordPlace.Bailey,"Pforte",-46,-38,99,102),
            new Parcel(FjordPlace.Hall,"Rittersaal",-56,-28,102,125),
            new Parcel(FjordPlace.Hall,"Westportal",-59,-56,112,117),
            new Parcel(FjordPlace.Hall,"Archiv",-68,-59,108,122),
            new Parcel(FjordPlace.Hall,"Ostportal",-28,-25,112,117),
            new Parcel(FjordPlace.Hall,"Rüstkammer",-25,-16,108,122),
            new Parcel(FjordPlace.Hall,"Throntreppe",-47,-37,125,131),
            new Parcel(FjordPlace.Hall,"Hochsitz",-52,-32,131,136)
        };
        // Building exteriors, bastions and real load-bearing pillars. Render from the same plan.
        private static readonly Parcel[] Solids={
            new Parcel(FjordPlace.Village,"Halle der Roten",-61,-50,3,13),
            new Parcel(FjordPlace.Village,"Fischerhaus",-61,-53,-17,-9),
            new Parcel(FjordPlace.Village,"Seilerei",-37,-28,-18,-10),
            new Parcel(FjordPlace.Village,"Langhaus",-36,-26,5,13),
            new Parcel(FjordPlace.Bailey,"Westliches Torhaus",-59,-50,68,77),
            new Parcel(FjordPlace.Bailey,"Östliches Torhaus",-34,-25,68,77),
            new Parcel(FjordPlace.Bailey,"Archivturm",-65,-57,90,98),
            new Parcel(FjordPlace.Bailey,"Zeugturm",-27,-19,90,98),
            new Parcel(FjordPlace.Hall,"Pfeiler West I",-51,-49,106,108),
            new Parcel(FjordPlace.Hall,"Pfeiler Ost I",-35,-33,106,108),
            new Parcel(FjordPlace.Hall,"Pfeiler West II",-51,-49,119,121),
            new Parcel(FjordPlace.Hall,"Pfeiler Ost II",-35,-33,119,121)
        };
        public static IReadOnlyList<Parcel> Floors { get; }=Array.AsReadOnly(Sections);
        public static IReadOnlyList<Parcel> Obstacles { get; }=Array.AsReadOnly(Solids);
        public static FjordPlace At(long x,long z)
        {
            if(x< -68000||x>=-14000||z< -20000||z>136000)return FjordPlace.None;
            // A threshold belongs to the space beyond it (most importantly the enclosed great hall).
            for(int i=Sections.Length-1;i>=0;i--)
                if(Sections[i].Covers(x,z))return Sections[i].Place;
            return FjordPlace.None;
        }
        public static bool CanStand(long x,long z)
        {
            if(x< -68000||x>=-14000||z< -20000||z>136000)return false;
            const long r=ArenaSimulation.PlayerRadiusMm;
            bool Foot(long px,long pz)
            {
                if(px>=-14000 && px<=-13000 && pz>=-7000 && pz<=-1000)return true;
                return At(px,pz)!=FjordPlace.None;
            }
            if(!Foot(x-r,z-r)||!Foot(x+r,z-r)||!Foot(x-r,z+r)||!Foot(x+r,z+r))return false;
            foreach(var solid in Solids)
                if(x>=solid.West*1000L-r && x<=solid.East*1000L+r &&
                   z>=solid.South*1000L-r && z<=solid.North*1000L+r)return false;
            return true;
        }
        // Intersect a line with the exact floor and obstruction rectangles. Fractions stay in integer
        // millimetres; even a grazing edge or a narrow slice of wall cannot fall between samples.
        private readonly struct Fraction
        {
            public readonly long N,D;
            public Fraction(long n,long d) { N=n;D=d; }
            public int Compare(Fraction other) => (N*other.D).CompareTo(other.N*D);
        }
        private static bool ClipAxis(long origin,long delta,long low,long high,ref Fraction enter,ref Fraction leave)
        {
            if(delta==0)return origin>=low && origin<=high;
            var near=delta>0?new Fraction(low-origin,delta):new Fraction(origin-high,-delta);
            var far=delta>0?new Fraction(high-origin,delta):new Fraction(origin-low,-delta);
            if(near.Compare(enter)>0)enter=near;
            if(far.Compare(leave)<0)leave=far;
            return enter.Compare(leave)<=0;
        }
        private static bool Clip(long ax,long az,long dx,long dz,long west,long east,long south,long north,
            out Fraction enter,out Fraction leave)
        {
            enter=new Fraction(0,1);leave=new Fraction(1,1);
            return ClipAxis(ax,dx,west,east,ref enter,ref leave) && ClipAxis(az,dz,south,north,ref enter,ref leave);
        }
        public static bool HasSight(long ax,long az,long bx,long bz)
        {
            if(ax>=-14000 && bx>=-14000)return true;
            if(ax < -68000||ax>42000||bx < -68000||bx>42000||az < -24000||az>136000||bz < -24000||bz>136000)return false;
            long dx=bx-ax,dz=bz-az;
            foreach(var solid in Solids)
                if(Clip(ax,az,dx,dz,solid.West*1000L,solid.East*1000L,solid.South*1000L,solid.North*1000L,out _,out _))return false;
            var covered=new Fraction(0,1);
            // A straight line may traverse any number of contiguous parcels, including station -> ferry.
            // Re-scan without allocating collections: every successful pass consumes at least one parcel.
            for(int pass=0;pass<Sections.Length+3;pass++){
                var before=covered;
                void Extend(long w,long e,long s,long n){
                    if(Clip(ax,az,dx,dz,w,e,s,n,out var start,out var end) &&
                        start.Compare(covered)<=0 && end.Compare(covered)>0)covered=end;
                }
                Extend(-14000,14000,-20000,20000);
                Extend(14000,19000,-14500,-9500);
                Extend(19000,42000,-24000,0);
                foreach(var tile in Sections)Extend(tile.West*1000L,tile.East*1000L,tile.South*1000L,tile.North*1000L);
                if(covered.N==covered.D)return true;
                if(covered.Compare(before)==0)break;
            }
            return false;
        }
        public static long HeightMm(long x,long z)
        {
            if(At(x,z)!=FjordPlace.Hall||z<=125000)return 0;
            return Math.Min(2400,(z-125000)*2/5);
        }
        public static string Title(FjordPlace place)
        {
            switch(place){
                case FjordPlace.HarbourRoad:return "Der Fährsteg nach Rotwellen";
                case FjordPlace.Village:return "Rotwellen – Hafen des roten Klans";
                case FjordPlace.CastleRoad:return "Rotwellen – Weg zur Klippenburg";
                case FjordPlace.Bailey:return "Klippenburg – der Burghof";
                case FjordPlace.Hall:return "Klippenburg – der Rittersaal";
                default:return "Aschenzoll – Frachtplatz";
            }
        }
    }

    public sealed partial class ArenaSimulation
    {
        public FjordPlace FjordPlace => !InJourney && Progression.EntryAct==10
            ? FjordRoute.At(PlayerXmm,PlayerZmm) : AreArpg.Core.FjordPlace.None;
    }
}
