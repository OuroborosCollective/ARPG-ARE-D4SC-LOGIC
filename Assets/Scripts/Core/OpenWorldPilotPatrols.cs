using System;

namespace AreArpg.Core
{
    /// <summary>Isolated open-world experiment: stable patrol site IDs and exact 100-ms integer paths.
    /// No encounter slots, quest flags, save state or player health are owned by this geometry catalog.</summary>
    public static class OpenWorldPilotPatrols
    {
        public const int Revision=1;
        public const int TicksPerLeg=50;
        public const int LegMm=14000;
        public const int PeriodTicks=TicksPerLeg*4;
        public const int BossReserveX=135000, BossReserveZ=85000, BossReserveRadiusMm=21000;
        private static readonly (int X,int Z,int Members)[] Sites={
            (160000,35000,2), (435000,435000,3), (160000,385000,2), (385000,210000,3),
            (35000,210000,2), (185000,235000,2), (285000,435000,3), (285000,185000,2)
        };
        public static int Count=>Sites.Length;
        public static int MemberCount(int site)=>Sites[site].Members;
        public static (int X,int Z) Centre(int site)=>(Sites[site].X,Sites[site].Z);
        public static (int X,int Z) Position(int site,int member,ulong ticks)
        {
            if(site<0||site>=Sites.Length)throw new ArgumentOutOfRangeException(nameof(site));
            if(member<0||member>=MemberCount(site))throw new ArgumentOutOfRangeException(nameof(member));
            var centre=Sites[site];
            // Stable site phase and offset formation; 280 mm per fixed tick per leg.
            // Mod before addition prevents unsigned overflow and guarantees cold-replay equality.
            int phase=((int)(ticks%PeriodTicks)+site*23)%PeriodTicks;
            int leg=phase/TicksPerLeg, d=(phase%TicksPerLeg)*LegMm/TicksPerLeg;
            int offset=(member-1)*1200;
            int x,z;
            switch(leg)
            {
                case 0:x=-7000+d;z=-7000;break;
                case 1:x=7000;z=-7000+d;break;
                case 2:x=7000-d;z=7000;break;
                default:x=-7000;z=7000-d;break;
            }
            return(centre.X+x+offset,centre.Z+z+offset);
        }
    }
}
