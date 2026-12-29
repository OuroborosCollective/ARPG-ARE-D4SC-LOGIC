using System;
using System.Globalization;
using System.Text;

namespace AreArpg.UnityClient
{
    // BuildStamp mirrors the public ID verbatim. Keep old source / version resources readable.
    // Unknown or damaged source identity must stay unknown on older builds.
    internal static class BuildIdentity
    {
        private static bool LowerHex(string value, int start)
        {
            for (int i = start; i < value.Length; i++)
            {
                char c = value[i];
                if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f')) return false;
            }
            return true;
        }

        internal static string Parse(string stamp, string unknown)
        {
            if (string.IsNullOrEmpty(stamp) || stamp.Length > 64) return unknown;
            if (stamp.StartsWith("ac1-", StringComparison.Ordinal))
                return stamp.Length == 20 && LowerHex(stamp, 4) ? stamp : unknown;
            string text = stamp.TrimEnd('\r', '\n');
            int split = text.IndexOf(" / ", StringComparison.Ordinal);
            if (split != 8 && split != 9) return unknown;
            string code = text.Substring(split + 3);
            if (!int.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ||
                n < 1 || n.ToString(CultureInfo.InvariantCulture) != code) return unknown;
            string source = text.Substring(0, split);
            if (source == "unbekannt") return unknown + " / " + code;
            return source.Length == 8 && LowerHex(source, 0) ? text : unknown;
        }
    }

    // One window of actual frame times. Flush on reaching capacity even if the
    // real-time second has not elapsed. No sliding truncation of slow frames.
    internal sealed class FrameWindow
    {
        internal const int Capacity = 1024;
        internal const string Header = "frames,over33_3ms,over50ms,over100ms,p50Ms,p95Ms,p99Ms," +
            "cpuMs,gpuMs,triangles,drawCalls,cpuSamples,gpuSamples,triangleSamples,drawSamples," +
            "systemPeakMB,gcPeakMB,gfxPeakMB,systemSamples,gcSamples,gfxSamples";

        private readonly double[] _times = new double[Capacity];
        internal int Count { get; private set; }
        internal double Mean => Count == 0 ? 0 : _sum / Count;
        internal double Worst { get; private set; }
        private double _sum, _cpuTotal, _gpuTotal;
        private int _over33, _over50, _over100, _cpuCount, _gpuCount, _triCount, _drawCount;
        private long _triangles, _draws;

        private struct MemoryPeak
        {
            internal long Bytes;
            internal int Samples;

            internal void Observe(long bytes)
            {
                if (bytes <= 0) return;
                Bytes = Math.Max(Bytes, bytes);
                Samples++;
            }
        }

        private MemoryPeak _system, _gc, _gfx;

        // Like the existing MB columns, these use MiB and leave missing values blank.
        internal static string Mb(long bytes) =>
            bytes > 0 ? (bytes / (1024d * 1024)).ToString("0.0", CultureInfo.InvariantCulture) : "";

        internal void Add(double frameMs, double cpuMs, double gpuMs, long triangles, long draws,
            long systemBytes, long gcBytes, long gfxBytes)
        {
            _times[Count++] = frameMs;
            _sum += frameMs;
            if (frameMs > Worst) Worst = frameMs;
            if (frameMs > 33.3) _over33++;
            if (frameMs > 50) _over50++;
            if (frameMs > 100) _over100++;
            if (cpuMs > 0 && !double.IsInfinity(cpuMs)) { _cpuTotal += cpuMs; _cpuCount++; }
            if (gpuMs > 0 && !double.IsInfinity(gpuMs)) { _gpuTotal += gpuMs; _gpuCount++; }
            if (triangles > 0) { _triangles = Math.Max(_triangles, triangles); _triCount++; }
            if (draws > 0) { _draws = Math.Max(_draws, draws); _drawCount++; }
            _system.Observe(systemBytes);
            _gc.Observe(gcBytes);
            _gfx.Observe(gfxBytes);
        }

        // Nearest rank over this exact interval. Timing averages use only
        // supported samples. Render counts are maxima, never asset totals.
        internal void Append(StringBuilder row)
        {
            Array.Sort(_times, 0, Count);
            var c = CultureInfo.InvariantCulture;
            row.Append(Count).Append(',').Append(_over33).Append(',').Append(_over50).Append(',').Append(_over100);
            foreach (int percentile in Percentiles)
            {
                row.Append(',');
                if (Count > 0) row.Append(_times[(Count * percentile + 99) / 100 - 1].ToString("0.000", c));
            }
            row.Append(',');
            if (_cpuCount > 0) row.Append((_cpuTotal / _cpuCount).ToString("0.000", c));
            row.Append(',');
            if (_gpuCount > 0) row.Append((_gpuTotal / _gpuCount).ToString("0.000", c));
            row.Append(',');
            if (_triCount > 0) row.Append(_triangles.ToString(c));
            row.Append(',');
            if (_drawCount > 0) row.Append(_draws.ToString(c));
            row.Append(',').Append(_cpuCount).Append(',').Append(_gpuCount).Append(',').Append(_triCount).Append(',').Append(_drawCount);
            row.Append(',').Append(Mb(_system.Bytes)).Append(',').Append(Mb(_gc.Bytes)).Append(',').Append(Mb(_gfx.Bytes));
            row.Append(',').Append(_system.Samples).Append(',').Append(_gc.Samples).Append(',').Append(_gfx.Samples);
        }

        private static readonly int[] Percentiles = { 50, 95, 99 };

        internal void Reset()
        {
            Count = _over33 = _over50 = _over100 = _cpuCount = _gpuCount = _triCount = _drawCount = 0;
            _sum = Worst = _cpuTotal = _gpuTotal = 0;
            _triangles = _draws = 0;
            _system = _gc = _gfx = default;
        }
    }
}
