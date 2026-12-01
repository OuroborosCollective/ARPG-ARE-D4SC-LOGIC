using System;
using System.Collections.Generic;
using System.Linq;
using AshenCrypt.MemoryForge;

/// <summary>
/// Entirely offline, deterministic, integer-only, ACTUAL observed-recovery fitting.
/// No simulator authority, Save, clocks, random number generator, network or registration side effects.
/// Each label is a witnessed Rest physical recovery delta, not a counterfactual action reward.
/// </summary>
internal static class OfflineNeuralMath
{
    public const int ModelHidden = 2;
    public const int TargetScale = 1000;
    public const string TrainerVersion = "ashen.offline-recovery-grid.v1;input=14;hidden=2;output=10;Q=10000;physical-recovery-only;fatigue,injury;grid=-4000..4000/500;bias=0..5000/500;objective=sum-absolute-error;tie=min-L1-then-enumeration;no-rng";

    internal readonly struct RecoverySample
    {
        public int Fatigue { get; }
        public int Injury { get; }
        public int PhysicalRecovery { get; }
        public RecoverySample(int fatigue, int injury, int physicalRecovery)
        {
            if (fatigue < 0 || fatigue > FixedPoint.Scale) throw new ArgumentOutOfRangeException(nameof(fatigue));
            if (injury < 0 || injury > FixedPoint.Scale) throw new ArgumentOutOfRangeException(nameof(injury));
            if (physicalRecovery < 1 || physicalRecovery > 4) throw new ArgumentOutOfRangeException(nameof(physicalRecovery), "Only directly witnessed bounded recovery is supported.");
            Fatigue = fatigue;
            Injury = injury;
            PhysicalRecovery = physicalRecovery;
        }
        public int Target => checked(PhysicalRecovery * TargetScale);
    }

    internal sealed class Model
    {
        public int FatigueWeight { get; }
        public int InjuryWeight { get; }
        public int RestBias { get; }
        public int CalibratedConstant { get; }
        public QuantizedNetwork Network { get; }
        internal Model(int f, int i, int bias, int calibrated)
        {
            FatigueWeight = f; InjuryWeight = i; RestBias = bias; CalibratedConstant = calibrated;
            Network = NetworkFrom(f, i, bias);
        }
    }

    internal readonly struct Metrics
    {
        public int Count { get; }
        public long NativeAbsoluteError { get; }
        public long CalibratedAbsoluteError { get; }
        public long NeuralAbsoluteError { get; }
        public Metrics(int count, long native, long calibrated, long neural)
        { Count = count; NativeAbsoluteError = native; CalibratedAbsoluteError = calibrated; NeuralAbsoluteError = neural; }
    }

    private static QuantizedNetwork NetworkFrom(int fatigueWeight, int injuryWeight, int restBias)
    {
        if (Math.Abs((long)fatigueWeight) > 40000 || Math.Abs((long)injuryWeight) > 40000 || Math.Abs((long)restBias) > 40000)
            throw new ArgumentOutOfRangeException(nameof(fatigueWeight));
        var input = new int[ModelHidden * (int)Feature.Count];
        input[(int)Feature.Fatigue] = FixedPoint.Scale;
        input[(int)Feature.Count + (int)Feature.Injury] = FixedPoint.Scale;
        var output = new int[10 * ModelHidden];
        output[(int)ForgeAction.Rest * ModelHidden] = fatigueWeight;
        output[(int)ForgeAction.Rest * ModelHidden + 1] = injuryWeight;
        var bias = new int[10]; bias[(int)ForgeAction.Rest] = restBias;
        return new QuantizedNetwork(ModelHidden, input, new int[ModelHidden], output, bias);
    }

    private static int Prediction(int fatigue, int injury, int wf, int wi, int bias)
    {
        int raw = checked(bias + FixedPoint.Multiply(wf, fatigue) + FixedPoint.Multiply(wi, injury));
        return Math.Max(-FixedPoint.Scale, Math.Min(FixedPoint.Scale, raw));
    }

    internal static Model Fit(IReadOnlyList<RecoverySample> observed)
    {
        if (observed == null || observed.Count == 0) throw new ArgumentException("No physically observed labels; refuse any candidate.", nameof(observed));
        var targets = observed.Select(s => s.Target).OrderBy(v => v).ToArray();
        int calibrated = targets[(targets.Length - 1) / 2];
        int bestF = 0, bestI = 0, bestBias = 0;
        long bestLoss = long.MaxValue, bestComplexity = long.MaxValue;
        // Integer grid, no float, RNG, clock or dependence on iteration order of input collections.
        for (int wf = -4000; wf <= 4000; wf += 500)
            for (int wi = -4000; wi <= 4000; wi += 500)
                for (int bias = 0; bias <= 5000; bias += 500)
                {
                    long loss = 0;
                    for (int idx = 0; idx < observed.Count; idx++)
                    {
                        var s = observed[idx];
                        loss = checked(loss + Math.Abs((long)Prediction(s.Fatigue, s.Injury, wf, wi, bias) - s.Target));
                    }
                    long complexity = (long)Math.Abs(wf) + Math.Abs(wi) + Math.Abs(bias);
                    if (loss < bestLoss || loss == bestLoss && complexity < bestComplexity)
                    {
                        bestLoss = loss; bestComplexity = complexity;
                        bestF = wf; bestI = wi; bestBias = bias;
                    }
                }
        return new Model(bestF, bestI, bestBias, calibrated);
    }

    internal static int Predict(QuantizedNetwork network, ObservationFrame frame)
    {
        if (network == null || frame == null) throw new ArgumentNullException(network == null ? nameof(network) : nameof(frame));
        ulong legal = frame.LegalActions & ActionSet.Known;
        return network.Evaluate(frame, legal)[(int)ForgeAction.Rest];
    }

    private static int Predict(QuantizedNetwork network, RecoverySample s)
    {
        var frame = new ObservationFrame(ActionSet.Of(ForgeAction.Rest), new[] {
            new Observation(Feature.Fatigue, s.Fatigue), new Observation(Feature.Injury, s.Injury)
        });
        return Predict(network, frame);
    }

    internal static Metrics Score(IReadOnlyList<RecoverySample> observed, QuantizedNetwork network, int calibrated)
    {
        if (observed == null || network == null || observed.Count == 0 || calibrated < -10000 || calibrated > 10000)
            throw new ArgumentException("Only valid physically observed actions may be evaluated.");
        long native = 0, simple = 0, neural = 0;
        foreach (var s in observed)
        {
            native = checked(native + Math.Abs((long)s.Target)); // existing native policy has zero residual
            simple = checked(simple + Math.Abs((long)s.Target - calibrated));
            neural = checked(neural + Math.Abs((long)s.Target - Predict(network, s)));
        }
        return new Metrics(observed.Count, native, simple, neural);
    }

    internal static ControllerArtifact Candidate(ControllerArtifact source, QuantizedNetwork network)
    {
        if (source == null || network == null || source.Network != null)
            throw new ArgumentException("Only an unchanged, known utility-only base can produce an inactive candidate.");
        return new ControllerArtifact(source.Archetype, source.ControllerId, checked(source.Version + 1), source.Rules,
            source.DecisionInterval, source.MinimumDuration, source.Hysteresis,
            source.RuntimeVersion, source.MemoryVersion, network);
    }
}
