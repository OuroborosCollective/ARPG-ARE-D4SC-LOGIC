using System;
namespace AreArpg.Core
{
    public enum OpenWorldPilotSpoke : byte { North, South }
    /// <summary>Exact pilot-authored world coordinates. North is linear; South uses a
    /// grade-verified intermediate edge at 556m before following the actual harbour arm.
    /// No visual collider can authorize a different route.</summary>
    public static class OpenWorldPilotSpokeGeometry
    {
        public static bool ApproachingGate(long forward, long lateral, long travelled) =>
            travelled > 0 && OpenWorldPilotBridge.WantsDeparture(forward, lateral);

        // The Fjord station is rotated relative to its Wildwood exit. Keep
        // both raw components so SetMoveInput normalizes the whole gesture once.
        public static (long Across, long Along) TravelAxes(long x, long z, bool south, bool returning) =>
            south && returning ? (z, x) : (x, z);

        public static bool IsReversing((long Across, long Along) axes, bool south, bool returning)
        {
            long along = ArenaSimulation.NormalizeMoveInput(axes.Across, axes.Along).Z;
            long progress = south ? -along : along;
            return returning ? progress >= OpenWorldPilotBridge.AxisThresholdBp :
                progress <= -OpenWorldPilotBridge.AxisThresholdBp;
        }

        public static long LocalArrivalX(OpenWorldPilotSpoke s)=>s==OpenWorldPilotSpoke.South?-15000:0;
        public static long LocalArrivalZ(OpenWorldPilotSpoke s)=>s==OpenWorldPilotSpoke.South?-4000:-15000;
        public static long WorldX(OpenWorldPilotSpoke s,long localX,long localZ)=>s==OpenWorldPilotSpoke.South?558000-localZ:456000+localX;
        public static long WorldZ(OpenWorldPilotSpoke s,long localX,long localZ)=>s==OpenWorldPilotSpoke.South?localX-433000:530000+localZ;
        public static OpenWorldPilotGates.Gate Gate(OpenWorldPilotSpoke s)=>s==OpenWorldPilotSpoke.South?OpenWorldPilotGates.Gate.RotwellenFjordSouth:OpenWorldPilotGates.Gate.AschenzollNorth;
        public static bool ValidGate(OpenWorldPilotSpoke s,long x,long z)
        {
            if(s==OpenWorldPilotSpoke.South)
                // This bounded approach is the sampled safe fan of the source south gate,
                // before the original terrain gives way to the new connector.
                return Math.Abs(x-362453)<=500&&Math.Abs(z-1574)<=500;
            long dx=x-264000,dz=z-599000;return dx*dx+dz*dz<=2600L*2600L;
        }
        static long SegmentLength(long ax,long az,long bx,long bz)=>FixedMath.IntegerSqrt((bx-ax)*(bx-ax)+(bz-az)*(bz-az));
        public static long Length(OpenWorldPilotSpoke s,long ax,long az,long bx,long bz)
        {
            if(s==OpenWorldPilotSpoke.North)return SegmentLength(ax,az,bx,bz);
            return SegmentLength(ax,az,556000,-299880)+4120+SegmentLength(556000,-304000,bx,bz);
        }
        // The integer segment length and projected coordinates round separately.
        // Keep the original route and save parameter, but limit each world-space
        // displacement to the distance actually requested on this tick.
        internal static long Advance(OpenWorldPilotSpoke s,long ax,long az,long bx,long bz,long distance,long step)
        {
            long target=Math.Max(0,Math.Min(Length(s,ax,az,bx,bz),distance+step));
            if(target==distance)return distance;
            var from=Position(s,ax,az,bx,bz,distance);
            for(;target!=distance;target-=Math.Sign(step))
            {
                var to=Position(s,ax,az,bx,bz,target);
                long dx=to.X-from.X,dz=to.Z-from.Z;
                if(dx*dx+dz*dz<=step*step)return target;
            }
            return distance;
        }

        public static (long X,long Z) Position(OpenWorldPilotSpoke s,long ax,long az,long bx,long bz,long distance)
        {
            (long,long) Segment(long x,long z,long tx,long tz,long d)
            {long l=SegmentLength(x,z,tx,tz);return l==0?(tx,tz):(x+(tx-x)*Math.Min(l,d)/l,z+(tz-z)*Math.Min(l,d)/l);}
            if(s==OpenWorldPilotSpoke.North)return Segment(ax,az,bx,bz,distance);
            long first=SegmentLength(ax,az,556000,-299880);
            if(distance<=first)return Segment(ax,az,556000,-299880,distance);
            distance-=first;if(distance<=4120)return(556000,-299880-distance);
            return Segment(556000,-304000,bx,bz,distance-4120);
        }
    }
}
