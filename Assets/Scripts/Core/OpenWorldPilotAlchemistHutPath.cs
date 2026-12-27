namespace AreArpg.Core
{
    // Exact 42 source-ground samples from the owner-approved exterior hut side path.
    // The existing city connector remains the only city passage.
    public static class OpenWorldPilotAlchemistHutPath
    {
        public const string SourceSha="50bc585695a55877b087350290c1ad2883d705365de59ad7493e7a810aec0623";
        public const long EntryX=482400,EntryZ=1120000,LengthMm=7237;
        private static readonly int[] Samples={0,9232,177,9233,353,9234,530,9235,706,9237,883,9238,1059,9240,1236,9242,1412,9244,1589,9246,1765,9247,1942,9250,2118,9253,2295,9256,2471,9259,2648,9261,2824,9265,3001,9270,3177,9274,3354,9279,3530,9283,3707,9288,3883,9293,4060,9298,4236,9304,4413,9309,4589,9314,4766,9319,4943,9316,5119,9313,5296,9310,5472,9306,5649,9303,5825,9295,6002,9280,6178,9265,6355,9250,6531,9235,6708,9220,6884,9200,7061,9178,7237,9156};
        public static long GroundMm(long distance)
        {
            if(distance<=0)return Samples[1];if(distance>=LengthMm)return Samples[Samples.Length-1];
            for(int i=2;i<Samples.Length;i+=2)
            {
                if(distance>Samples[i])continue;
                int a=Samples[i-2],b=Samples[i],y=Samples[i-1],z=Samples[i+1];
                return y+(long)(z-y)*(distance-a)/(b-a);
            }
            return Samples[Samples.Length-1];
        }
    }
}
