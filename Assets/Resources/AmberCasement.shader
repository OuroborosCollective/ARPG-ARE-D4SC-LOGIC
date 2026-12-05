Shader "AshenCrypt/AmberCasement"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float3 pos:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings vert(Attributes i) { Varyings o; o.pos=TransformObjectToHClip(i.pos); o.uv=i.uv; return o; }
            half4 frag(Varyings i):SV_Target
            {
                float2 p=i.uv;
                float2 edge=min(p,1-p);
                float lead=min(abs(p.x-.5)*1.1,abs(p.y-.52));
                float frame=smoothstep(.04,.065,min(edge.x,edge.y))*smoothstep(.013,.029,lead);
                float panes=frac(sin(dot(floor(p*float2(2,2)),float2(15.71,63.41)))*4375.1);
                float glow=saturate(1.0-length((p-float2(.36,.34))*float2(1.1,.79)));
                half3 glass=lerp(half3(.34,.085,.016),half3(1.42,.65,.19),.14+.66*glow+.2*panes);
                return half4(lerp(half3(.029,.020,.017),glass,frame),1);
            }
            ENDHLSL
        }
    }
}
