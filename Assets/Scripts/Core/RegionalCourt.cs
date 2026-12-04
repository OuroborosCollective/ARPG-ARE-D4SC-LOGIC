namespace AreArpg.Core
{
    // Geometry is specified in metres for authors. Simulation queries use integer millimetres.
    public sealed class RegionalCourt
    {
        public readonly int Act, Threshold, Hall, End, Centre, HalfDepth;
        public readonly string Name;
        private RegionalCourt(int act,string name,int threshold,int hall,int end,int centre,int halfDepth)
        { Act=act; Name=name; Threshold=threshold; Hall=hall; End=end; Centre=centre; HalfDepth=halfDepth; }

        static readonly RegionalCourt[] Courts = {
            new RegionalCourt(2,"Zimmermannsmarkt",27,33,58,-6,15),
            new RegionalCourt(3,"Verfallene Wegwacht",27,33,54,-6,15),
            new RegionalCourt(4,"Radmacherhof",27,33,57,-6,15),
            new RegionalCourt(5,"Gewoelbelager",12,16,26,-6,8),
            new RegionalCourt(6,"Halle der Stifter",12,16,26,-6,8),
            new RegionalCourt(7,"Schiefernest",12,16,26,-6,8),
            new RegionalCourt(9,"Baerengalerie",10,15,34,-8,10),
            new RegionalCourt(10,"Zollkai",14,19,42,-12,12),
            new RegionalCourt(11,"Schlackenschmiede",27,33,57,-6,15)
        };
        public static RegionalCourt For(int act)
        {
            foreach(var court in Courts) if(court.Act==act)return court;
            return null;
        }
        // Editor floor and deterministic player footprint share the same metre grid.
        public const int ChapelWest = 15, ChapelEast = 31, ChapelSouth = 7, ChapelNorth = 23;
        public const float ChapelDoorWest = 16.5f, ChapelDoorEast = 20.5f;
        public int PropX(int index) => Hall+(End-Hall)*(index==0?1:2)/3;
        public int PropZ(int index) => Centre+(index==0?-1:1)*(HalfDepth-3);
        public int PropWidth => HalfDepth>9?5:3;
        public int PropDepth => HalfDepth>9?4:2;
        public bool Allows(long x,long z)
        {
            const long r=ArenaSimulation.PlayerRadiusMm;
            if (Act == 7) {
                const long doorWest = (long)(ChapelDoorWest * 1000), doorEast = (long)(ChapelDoorEast * 1000);
                if (x >= doorWest+r && x <= doorEast-r && z >= (Centre+HalfDepth)*1000L-r && z <= ChapelSouth*1000L+r)
                    return true;
                if (x >= ChapelWest*1000L+r && x <= ChapelEast*1000L-r && z >= ChapelSouth*1000L+r && z <= ChapelNorth*1000L-r)
                    return true;
            }
            if(x<Threshold*1000L-r || x>End*1000L-r || z<(Centre-HalfDepth)*1000L+r || z>(Centre+HalfDepth)*1000L-r)return false;
            if(x<Hall*1000L+r && (z<Centre*1000L-2500+r || z>Centre*1000L+2500-r))return false;
            for(int i=0;i<2;i++)
                if(System.Math.Abs(x-PropX(i)*1000L)<=PropWidth*500L+r && System.Math.Abs(z-PropZ(i)*1000L)<=PropDepth*500L+r)return false;
            return true;
        }
    }
}
