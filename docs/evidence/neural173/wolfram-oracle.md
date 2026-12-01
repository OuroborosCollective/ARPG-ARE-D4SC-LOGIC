# Independent Wolfram exact-integer mathematical oracle – Issue #173

Source: executed `mcp__Wolfram__WolframLanguageEvaluator` on 2026-12-01; it evaluates pure Wolfram Language integer expressions, NOT C# or Unity runtime, and NOT a measured timing benchmark.

```wl
Module[{q=10000,pairs={{1,5000},{-1,5000},{3,5000},{-3,5000},{40000,10000},{-40000,10000}},rounded,params,mults},
 rounded=({#[[1]],#[[2]],Sign[#[[1]]*#[[2]]]*Quotient[Abs[#[[1]]*#[[2]]]+q/2,q]}& /@ pairs);
 params=14*16+16+16*10+10;
 mults=14*16+16*10;
 <|"roundingGoldenVectors"->rounded,"parameterCountH16"->params,
   "multiplicationsH16"->mults,"maximumRawProduct"->40000*10000,
   "maximumHiddenSum"->40000+14*40000,
   "maximumOutputSum"->40000+16*40000|>]
```

Actual output:

```
roundingGoldenVectors: {{1,5000,1},{-1,5000,-1},{3,5000,2},{-3,5000,-2},{40000,10000,40000},{-40000,10000,-40000}}
parameterCountH16: 410
multiplicationsH16: 384
maximumRawProduct: 400000000
maximumHiddenSum: 600000
maximumOutputSum: 680000
```

Each term is `Sign[p] * Floor[Abs[p]/10000 + 1/2]` with integer-only `Quotient[Abs[p]+5000,10000]`. Hidden clamp is 0..10000 and signed output clamp ±10000. Weights and biases bounded ±40000. This checks exact values and worst-case structure independent of C# arithmetic; it **does not** prove performance, GPU safety, model quality or all possible policy behavior. Native C# CoreVerification checks the matching golden and negative parameter/permission cases with real executed code.
