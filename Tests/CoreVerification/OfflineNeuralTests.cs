using System;
using System.Collections.Generic;
using AshenCrypt.MemoryForge;

internal static class OfflineNeuralTests
{
    public static void Run(Action<bool,string> check)
    {
        check(FixedPoint.Multiply(1,5000)==1 && FixedPoint.Multiply(-1,5000)==-1 && FixedPoint.Multiply(3,5000)==2 && FixedPoint.Multiply(-3,5000)==-2,
            "offline173-nearest-half-ties-away-plus-minus-05-15");
        check(FixedPoint.Multiply(40000,10000)==40000 && FixedPoint.Multiply(-40000,10000)==-40000,
            "offline173-extreme-raw-product-and-checked-rounding");
        var cases = new[] { new OfflineNeuralMath.RecoverySample(1000,0,3), new OfflineNeuralMath.RecoverySample(4000,1000,4),
            new OfflineNeuralMath.RecoverySample(0,2000,1), new OfflineNeuralMath.RecoverySample(2000,1500,4) };
        var result = OfflineNeuralMath.Fit(cases);
        var repeat = OfflineNeuralMath.Fit(cases);
        check(result.Network.Hash==repeat.Network.Hash && result.FatigueWeight==repeat.FatigueWeight && result.InjuryWeight==repeat.InjuryWeight && result.RestBias==repeat.RestBias,
            "offline173-repeated-integer-fit-same-network-bytes");
        check(result.Network.HiddenCount==2 && result.Network.InputWeight(0,Feature.Fatigue)==10000 && result.Network.InputWeight(1,Feature.Injury)==10000,
            "offline173-dense-matrix-canonical-feature-order");
        check(result.Network.OutputWeight(ForgeAction.Rest,0)==result.FatigueWeight && result.Network.OutputWeight(ForgeAction.Rest,1)==result.InjuryWeight &&
              result.Network.OutputBias(ForgeAction.Rest)==result.RestBias && result.Network.OutputWeight(ForgeAction.Attack,0)==0,
            "offline173-output-action-order-and-bias");
        var rest = new ObservationFrame(ActionSet.Of(ForgeAction.Rest),new[]{new Observation(Feature.Fatigue,4000),new Observation(Feature.Injury,1000)});
        var forbidden = new ObservationFrame(ActionSet.Of(ForgeAction.Wait),new[]{new Observation(Feature.Fatigue,10000),new Observation(Feature.Injury,10000)});
        check(OfflineNeuralMath.Predict(result.Network,rest)>=0 && OfflineNeuralMath.Predict(result.Network,rest)<=10000,
            "offline173-residual-clamped-and-valid");
        check(OfflineNeuralMath.Predict(result.Network,forbidden)==0,"offline173-hard-legal-mask-precedes-network");
        var baseController = ForgeDefaults.CreateRegistry().BindNew("traveler");
        var candidate = OfflineNeuralMath.Candidate(baseController,result.Network);
        check(candidate.Version==baseController.Version+1 && candidate.Network.Hash==result.Network.Hash && candidate.Hash!=baseController.Hash,
            "offline173-new-immutable-artifact-not-registered");
        check(UtilityEvaluator.Evaluate(candidate,forbidden).Action==ForgeAction.Wait,
            "offline173-candidate-cannot-override-illegal-action");
        bool invalid=false;try{OfflineNeuralMath.Fit(Array.Empty<OfflineNeuralMath.RecoverySample>());}catch(ArgumentException){invalid=true;}
        check(invalid,"offline173-empty-unobserved-data-rejected");
        invalid=false;try{new OfflineNeuralMath.RecoverySample(-1,0,2);}catch(ArgumentOutOfRangeException){invalid=true;}
        check(invalid,"offline173-out-of-range-input-rejected");
        invalid=false;try{new OfflineNeuralMath.RecoverySample(1000,1000,0);}catch(ArgumentOutOfRangeException){invalid=true;}
        check(invalid,"offline173-unobserved-zero-effect-not-labeled");
        invalid=false;try{new QuantizedNetwork(17,new int[17*(int)Feature.Count],new int[17],new int[170],new int[10]);}catch(ArgumentOutOfRangeException){invalid=true;}
        check(invalid,"offline173-unsupported-hidden-dimensions-rejected");
        invalid=false;try{var b=new int[10];b[0]=40001;new QuantizedNetwork(1,new int[(int)Feature.Count],new int[1],new int[10],b);}catch(ArgumentException){invalid=true;}
        check(invalid,"offline173-out-of-range-parameters-rejected-no-truncation");
        var exactInput = new int[(int)Feature.Count];
        exactInput[(int)Feature.Fatigue] = 10000;
        var halfOutput = new int[10];
        halfOutput[(int)ForgeAction.Rest] = 1;
        var halfNetwork = new QuantizedNetwork(1, exactInput, new int[1], halfOutput, new int[10]);
        var halfFrame = new ObservationFrame(ActionSet.Of(ForgeAction.Rest),new[]{new Observation(Feature.Fatigue,5000)});
        check(halfNetwork.HiddenActivations(halfFrame)[0]==5000 &&
              halfNetwork.Evaluate(halfFrame,ActionSet.Of(ForgeAction.Rest))[(int)ForgeAction.Rest]==1,
              "offline173-native-network-round-half-up-at-both-layers");
        halfOutput[(int)ForgeAction.Rest]=-3;
        var negNetwork=new QuantizedNetwork(1,exactInput,new int[1],halfOutput,new int[10]);
        check(negNetwork.Evaluate(halfFrame,ActionSet.Of(ForgeAction.Rest))[(int)ForgeAction.Rest]==-2,
              "offline173-native-network-round-minus-one-point-five-away");
        var highInputs=new int[(int)Feature.Count];highInputs[(int)Feature.Fatigue]=40000;
        var highOutputs=new int[10];highOutputs[(int)ForgeAction.Rest]=40000;
        var extremeNetwork=new QuantizedNetwork(1,highInputs,new[]{40000},highOutputs,new int[10]);
        check(extremeNetwork.HiddenActivations(new ObservationFrame(ActionSet.Of(ForgeAction.Rest),new[]{new Observation(Feature.Fatigue,10000)}))[0]==10000 &&
              extremeNetwork.Evaluate(new ObservationFrame(ActionSet.Of(ForgeAction.Rest),new[]{new Observation(Feature.Fatigue,10000)}),ActionSet.Of(ForgeAction.Rest))[(int)ForgeAction.Rest]==10000,
              "offline173-native-hidden-and-output-are-clamped-at-upper-bound");
        check(extremeNetwork.Evaluate(new ObservationFrame(ActionSet.Of(ForgeAction.Wait),new[]{new Observation(Feature.Fatigue,10000)}),ActionSet.Of(ForgeAction.Wait))[(int)ForgeAction.Rest]==0,
              "offline173-extreme-rest-still-masked-under-hard-ban");
        invalid=false;try{new QuantizedNetwork(1,new int[(int)Feature.Count-1],new int[1],new int[10],new int[10]);}catch(ArgumentException){invalid=true;}
        check(invalid,"offline173-wrong-dense-matrix-dimensions-rejected");
        var metric=OfflineNeuralMath.Score(cases,result.Network,result.CalibratedConstant);
        check(metric.Count==cases.Length && metric.NativeAbsoluteError>=0 && metric.CalibratedAbsoluteError>=0 && metric.NeuralAbsoluteError>=0,
            "offline173-measured-only-actual-action-loss-three-baselines");
    }
}
