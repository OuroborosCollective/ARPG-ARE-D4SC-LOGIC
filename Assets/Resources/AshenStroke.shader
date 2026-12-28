Shader "ARE/AshenStroke"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Output { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Output Vert(Input v)
            {
                Output o;
                o.pos = TransformObjectToHClip(v.vertex.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half2 d = i.uv * 2 - 1;
                half fade = saturate(1 - dot(d,d));
                return half4(i.color.rgb * (0.8h + 0.4h * fade), i.color.a * fade);
            }
            ENDHLSL
        }
    }
}
