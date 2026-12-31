namespace AreArpg.UnityClient
{
    /// <summary>Presentation-only Android texture upload budget for the physical 4 GB memory tier.</summary>
    public static class AndroidStartupTextureBudget
    {
        public const int DeviceMemoryTierMb = 4096;
        public const int LowMemoryMipLimit = 1;

        /// <summary>Never raise texture resolution; leave larger devices and an unknown memory size unchanged.</summary>
        public static int RequiredMipLimit(int deviceMemoryMb, int configuredMipLimit) =>
            deviceMemoryMb > 0 && deviceMemoryMb <= DeviceMemoryTierMb && configuredMipLimit < LowMemoryMipLimit
                ? LowMemoryMipLimit : configuredMipLimit;
    }
}
