using System;

namespace AshenCrypt.MemoryForge
{
    /// <summary>
    /// Deterministic sampling for the opt-in shadow observer. The default targets three of every hundred
    /// evaluated decisions per mind: in the regular decision cadence every mind is observed once per 33
    /// decisions, independent of wall-clock time, random state or collection order. Event-triggered off-cadence
    /// evaluations can shift the phase. Sampling only decides whether the transient observer runs; it never
    /// changes the authoritative decision, save data or world hash.
    /// </summary>
    public sealed class ShadowEvaluationRotation
    {
        public const int Window = 100;
        public const int SamplesPerWindow = 3;

        /// <summary>The activated production default: one capture per mind per 33 evaluated decisions.</summary>
        public static readonly ShadowEvaluationRotation ThreeOfHundred = new ShadowEvaluationRotation(SamplesPerWindow, Window);

        /// <summary>Explicit full-capture mode for diagnostic fixtures and equivalence tests.</summary>
        public static readonly ShadowEvaluationRotation EveryTick = new ShadowEvaluationRotation(Window, Window);

        public int Samples { get; }
        public int WindowSize { get; }
        private readonly int period;

        public ShadowEvaluationRotation(int samples, int windowSize)
        {
            if (windowSize <= 0) throw new ArgumentOutOfRangeException(nameof(windowSize));
            if (samples <= 0 || samples > windowSize) throw new ArgumentOutOfRangeException(nameof(samples));
            Samples = samples; WindowSize = windowSize;
            period = Math.Max(1, windowSize / samples);
        }

        /// <summary>True when this mind's stable phase matches the current evaluated decision. The phase is derived
        /// from the mind ID and the controller's decision interval, so in the regular cadence every mind is captured
        /// once per <see cref="period"/> evaluated decisions without shared mutable state. Off-cadence event
        /// evaluations can shift the phase; the 3% rate remains the long-run target.</summary>
        public bool ShouldCapture(NpcMind mind, ulong tick)
        {
            if (mind == null) throw new ArgumentNullException(nameof(mind));
            if (Samples == WindowSize) return true;
            if (mind.DecisionState.EvaluatedTick != tick) return false;
            return IsSelected(mind.Id, mind.Controller.DecisionInterval, tick);
        }

        /// <summary>Pure phase check used by the host and by deterministic tests. The evaluated tick is divided by
        /// the controller interval, so a decision cadence that starts at tick 1 or 2 still yields one capture per
        /// <see cref="period"/> on-cadence decisions. Event-triggered evaluations can shift the phase.</summary>
        public bool IsSelected(string mindId, int decisionInterval, ulong evaluatedTick)
        {
            if (mindId == null) throw new ArgumentNullException(nameof(mindId));
            if (decisionInterval <= 0) throw new ArgumentOutOfRangeException(nameof(decisionInterval));
            if (Samples == WindowSize) return true;
            ulong decisionIndex = evaluatedTick / (ulong)decisionInterval;
            return decisionIndex % (ulong)period == (ulong)(Ordinal(mindId) % (uint)period);
        }

        private uint Ordinal(string id)
        {
            // FNV-1a over UTF-16 code units: allocation-free, platform-independent and stable across runs.
            uint hash = 2166136261u;
            for (int i = 0; i < id.Length; i++)
            {
                hash ^= id[i];
                hash *= 16777619u;
            }
            return hash % (uint)WindowSize;
        }
    }
}
