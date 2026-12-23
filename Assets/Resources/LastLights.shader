Shader "AshenCrypt/LastLights"
{
    Properties
    {
        _MainTex ("Mask", 2D) = "white" {}
        _Haze ("Haze", 2D) = "white" {}
        _Grain ("Glass", 2D) = "gray" {}
        _Ash ("Fine grain", 2D) = "gray" {}
        _Kind ("Projection", Float) = 0
        _Gather ("Approach", Range(0,1)) = 0
        _Release ("Return", Range(0,1)) = 0
        _Reduced ("Quiet", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            sampler2D _MainTex, _Haze, _Grain, _Ash;
            CBUFFER_START(UnityPerMaterial)
            float _Kind, _Gather, _Release, _Reduced;
            CBUFFER_END
            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Pixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.position = TransformObjectToHClip(v.position.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Flame(float2 uv, float t)
            {
                float2 p = uv - .5;
                // Two drifting masks bend a tapered wick. A dark penumbra takes colour
                // out of the immediate surroundings without sampling the camera buffer.
                float grain = tex2D(_Grain, frac(uv * .72 - float2(0, t * .14))).a;
                float haze = tex2D(_Haze, uv).a;
                float stamp = tex2D(_MainTex, uv).a;
                float strength = .55 + _Gather * .45;
                float2 q = p;
                float lift = smoothstep(-.14, .31, p.y);
                q.x += (grain - .4) * .067 + .062 * sin(12 * uv.y - t * 3) * lift;
                // The foot rests in the oil. Only the tip follows the draft.
                float taper = 1.82 + lift * lift * 4.1;
                float radius = length(float2(q.x * taper, q.y * (1.09 - .38 * lift)));
                radius -= stamp * .025;
                float tongue = length(float2((q.x + .108 - .057 * lift) * 4.9, p.y + .025));
                radius = min(radius, tongue + .074 + .029 * sin(t * 3.4));
                float wick = (.195 + .063 * _Gather) * (1 - _Release);
                float body = 1 - smoothstep(wick, wick + .04, radius);
                float rim = smoothstep(wick - .052, wick, radius);
                float shadow = (1 - smoothstep(.08, .5, length(p))) * (.57 + .25 * haze);
                half3 silver = lerp(half3(.50,.29,.88), half3(.88,.81,1), stamp * .7 + .25 * grain);
                half3 soot = half3(.006,.004,.014);
                half3 colour = lerp(soot, silver * strength, saturate(rim * body * (1.14 + .66 * grain)));
                float coverage = max(body, shadow) * (1 - _Release);

                // Rising points gather towards the wick, then separate as the wick burns down.
                float2 cloud = float2(p.x * (1 + .68 * _Gather - .46 * _Release), p.y);
                cloud.x += .048 * sin(p.y * 11 + t * 1.7);
                float2 cells = cloud * float2(6,5);
                cells.y -= t * (.88 + .32 * sin(floor(cells.x) * 2.4));
                float seed = tex2D(_Ash, frac((floor(cells) + 32.5) / 64)).a;
                float2 delta = frac(cells) - float2(.28 + .42 * seed, .65 - .28 * seed);
                float mote = 1 - smoothstep(.025,.146, length(delta));
                mote *= smoothstep(.1,.66,seed) * (1 - smoothstep(.32,.49,length(p))) * (1 - _Reduced);
                mote *= strength * (1 - smoothstep(.65,1,_Release));
                return half4(lerp(colour, silver, mote), max(coverage,mote));
            }

            half4 Frag(Pixel i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                if (_Kind < .5) return Flame(uv, t);
                float2 edge = 1 - abs(2 * uv - 1);
                float fade = smoothstep(0,.29,min(edge.x,edge.y));
                if (_Kind < 1.5)
                {
                    float wave = tex2D(_MainTex, frac(uv * float2(1,3) + float2(.035,.12) * t)).r;
                    float crossWave = tex2D(_MainTex, frac(uv.yx * float2(4,1) + float2(.17,-.03) * t)).g;
                    float foam = tex2D(_Haze, saturate((uv - float2(.7,.5)) * float2(1,2.1) + .5)).a;
                    float gleam = smoothstep(.63,1.4,wave + crossWave);
                    return half4(lerp(half3(.022,.059,.089),half3(.48,.65,.76), gleam * .52 + foam * .53), .86 * fade);
                }
                half4 mask = tex2D(_MainTex, uv);
                if (_Kind < 2.5)
                {
                    float leaf = 1 - smoothstep(.44,.49,length((uv - .5) * float2(1 + abs(uv.y - .5),1)));
                    return half4(mask.rgb * half3(.37,.52,.45), mask.a * leaf);
                }
                return half4(.54,.65,.92, .17 * fade * mask.a);
            }
            ENDHLSL
        }
    }
}
