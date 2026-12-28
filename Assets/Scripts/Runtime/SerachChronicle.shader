Shader "AshenCrypt/ChronicleWear"
{
    Properties
    {
        [MainTexture] _BaseMap ("Original", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Foot ("Foot", Vector) = (0,0,0,0)
        _Extent ("Extent", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _Foot, _Extent;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 loc : TEXCOORD1; float3 n : TEXCOORD2; };
            V Vert(float3 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0)
            {
                V o;
                o.pos = TransformObjectToHClip(p);
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.loc = mul((float3x3)unity_ObjectToWorld, p - _Foot.xyz) / max(_Extent.xyz, 0.001);
                o.n = TransformObjectToWorldNormal(n);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float3 p = i.loc;
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                float grain = sin(47*p.x + 7*sin(23*p.z)) * cos(63*p.y + 3*sin(107*p.x));
                float edge = max(abs(p.x), abs(p.z)) + .035*grain + .035*p.x;
                float burn = smoothstep(.34,.48,edge) * smoothstep(.67,.84,p.y);
                c = lerp(c, c*half3(.24,.105,.052), burn);
                c = lerp(c, half3(.012,.008,.006), smoothstep(.79,1,burn)*.87);
                float moss = (1-smoothstep(.03,.29,p.y + .045*grain)) * (.56 + .23*grain);
                c = lerp(c, c*half3(.34,.49,.21) + half3(.012,.019,.005), moss);
                Light sun = GetMainLight();
                half3 normalWS = normalize(i.n);
                return half4(c * (max(SampleSH(normalWS), .13) + sun.color*saturate(dot(normalWS,sun.direction))),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
