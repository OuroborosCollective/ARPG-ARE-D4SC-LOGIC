// The sunbeam that falls from the tear in the starry sky onto Immergrün (owner 2026-12-10). Additive, soft across, brightest
// on the city and fading towards the sky; fogless, so it reads through the road's night fog. uv.x across, uv.y along (0 = city).
Shader "ARE/ImmergruenSunShaft"
{
    Properties
    {
        _Color ("Sunlight", Color) = (1,0.86,0.58,1)
        _Intensity ("Strength", Range(0,2)) = 0.8
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Intensity;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS); o.uv = i.uv; return o; }
            half4 frag(Varyings i) : SV_Target
            {
                half across = sin(saturate(i.uv.x) * 3.14159);
                half along = pow(1 - saturate(i.uv.y), 1.6) * smoothstep(0, .3, i.uv.y);   // soft foot: no quad edge on the city
                return half4(_Color.rgb * (_Intensity * across * across * along), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
