namespace AreArpg.UnityClient
{
    /// <summary>Stable local preference values, never character or authority data.</summary>
    public enum AndroidGraphicsMode { Auto = 0, Low = 1, Medium = 2, High = 3 }

    public static class AndroidGraphicsSettings
    {
        public const string PreferenceKey = "ashen.android.graphics.v1";
        public const long RenderedTriangleCeiling = 2530000L;

        public static AndroidGraphicsMode Parse(int stored) => stored >= 0 && stored <= 3
            ? (AndroidGraphicsMode)stored : AndroidGraphicsMode.Auto;

        // RAM alone cannot identify a high-performance GPU; High remains an explicit choice.
        public static AndroidGraphicsMode Resolve(AndroidGraphicsMode preference, int deviceMemoryMb)
        {
            preference = Parse((int)preference);
            if (preference != AndroidGraphicsMode.Auto) return preference;
            return deviceMemoryMb <= AndroidStartupTextureBudget.DeviceMemoryTierMb
                ? AndroidGraphicsMode.Low : AndroidGraphicsMode.Medium;
        }

        public static string QualityName(AndroidGraphicsMode mode) => mode switch
        {
            AndroidGraphicsMode.Low => "Low", AndroidGraphicsMode.Medium => "Medium",
            AndroidGraphicsMode.High => "High", _ => null
        };

        // Unity may reorder or omit quality levels for a platform; never assume index 1/2/3.
        public static int FindQualityIndex(string[] names, AndroidGraphicsMode mode)
        {
            string name = QualityName(mode);
            if (names == null || name == null) return -1;
            int selected = -1;
            for (int i = 0; i < names.Length; i++)
                if (names[i] == name)
                {
                    if (selected >= 0) return -1;
                    selected = i;
                }
            return selected;
        }

        public static int StartupQualityIndex(string[] names, AndroidGraphicsMode preference, int deviceMemoryMb)
        {
            int selected = FindQualityIndex(names, Resolve(preference, deviceMemoryMb));
            // Fail conservatively to available Low; if absent, leave the packed setting untouched.
            return selected >= 0 ? selected : FindQualityIndex(names, AndroidGraphicsMode.Low);
        }

        public static AndroidGraphicsMode ModeAt(string[] names, int index)
        {
            if (names == null || index < 0 || index >= names.Length) return AndroidGraphicsMode.Auto;
            for (int i = 1; i <= 3; i++)
                if (FindQualityIndex(names, (AndroidGraphicsMode)i) == index) return (AndroidGraphicsMode)i;
            return AndroidGraphicsMode.Auto;
        }

        public static float PixelScale(AndroidGraphicsMode mode) => mode switch
        {
            AndroidGraphicsMode.Low => .75f, AndroidGraphicsMode.Medium => .9f, _ => 1f
        };

        public static float ShadowDistance(AndroidGraphicsMode mode) => mode switch
        {
            AndroidGraphicsMode.Low => 20f, AndroidGraphicsMode.Medium => 40f,
            AndroidGraphicsMode.High => 60f, _ => -1f
        };

        // Auto can select Low for unknown hardware without changing its configured texture budget.
        // An explicit Low opts in only when the Low preset is actually active.
        public static int StartupMipLimit(AndroidGraphicsMode preference, AndroidGraphicsMode active,
            int deviceMemoryMb, int configured)
        {
            if (deviceMemoryMb <= 0 && Parse((int)preference) != AndroidGraphicsMode.Low)
                return configured;
            return TextureMipLimit(active, deviceMemoryMb, configured);
        }

        // Keep the 4GB crash mitigation even for explicit High; Low opts into it on larger devices too.
        public static int TextureMipLimit(AndroidGraphicsMode active, int deviceMemoryMb, int configured)
        {
            int limited = AndroidStartupTextureBudget.RequiredMipLimit(deviceMemoryMb, configured);
            return active == AndroidGraphicsMode.Low && limited < AndroidStartupTextureBudget.LowMemoryMipLimit
                ? AndroidStartupTextureBudget.LowMemoryMipLimit : limited;
        }
    }
}
