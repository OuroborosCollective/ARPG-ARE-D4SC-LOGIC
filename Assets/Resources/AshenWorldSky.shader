Shader "AshenCrypt/WorldSky"
{
    Properties
    {
        _MoonDirection ("Full moon, world direction", Vector) = (0.32,0.22,0.92,0)
        _MoonRadius ("Full moon angular radius", Range(0.06,0.13)) = 0.091
        _MoonPhase ("Moon phase angle, 0 = full, +-2.45 = thin crescent", Range(-2.6,2.6)) = 0
        _Daylight ("Daylight contribution", Range(0,1)) = 0
        _CloudAmount ("Cloud opacity", Range(0,1)) = 0.94
        _CloudPhase ("Persisted orbit", Float) = 0
        _StarAmount ("Stars", Range(0,1)) = 1
        _SunDirection ("Immergrün sun, world direction", Vector) = (0,0.86,0.5,0)
        _SunTear ("Tear in the star sky around the sun, seen from outside Immergrün", Range(0,1)) = 0
        _SunTearDirection ("Tear centre, world direction (xyz); radius in tangent units (w)", Vector) = (0,0.5,-0.86,0.17)
        _SunBeam ("Beam through the sky from the tear down to Immergrün", Range(0,1)) = 0
        _CityDirection ("Immergrün on the horizon, world direction from the viewer", Vector) = (0,0.05,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _MoonDirection, _SunDirection, _SunTearDirection, _CityDirection;
                float _MoonRadius, _MoonPhase, _Daylight, _CloudAmount, _CloudPhase, _StarAmount, _SunTear, _SunBeam;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.ray = input.positionOS;
                return o;
            }
            // Single-precision hashes avoid half-precision overflow on tile GPUs.
            float hash21(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float noise21(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f*f*(3.0-2.0*f);
                return lerp(lerp(hash21(i), hash21(i+float2(1,0)),f.x),
                            lerp(hash21(i+float2(0,1)), hash21(i+1),f.x),f.y);
            }
            float brokenNoise(float2 p)
            {
                float2 a = float2(.8*p.x-.6*p.y,.6*p.x+.8*p.y);
                return .56*noise21(p)+.29*noise21(2.07*a+9.7)+.15*noise21(4.29*p-17.3);
            }
            float crater(float2 p, float2 centre, float radius)
            {
                float distance = length(p-centre)/radius;
                return -.12*(1-smoothstep(.55,1.0,distance)) + .07*(1-smoothstep(0,.15,abs(distance-.92)));
            }
            float starField(float2 p, float seed)
            {
                float2 cell = floor(p), uv = frac(p);
                float h = hash21(cell + seed);
                float2 center = .25+.5*float2(hash21(cell+3.1+seed),hash21(cell+91.4+seed));
                float distance = length(uv-center);
                return step(.86,h) * (1-smoothstep(.018,.105,distance)) * lerp(.22,1,h*h*h);
            }
            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.ray), moon = normalize(_MoonDirection.xyz);
                float height = saturate(d.y);
                float3 sky = lerp(float3(.102,.121,.170),float3(.017,.030,.070),smoothstep(0,.82,height));
                // The disc and stars are composited before the near cloud layer.
                float2 skyUV = d.xz / (max(d.y,0.0)+.72);
                float stars = _StarAmount * smoothstep(.015,.26,d.y) * (starField(skyUV*81,0)+.58*starField(skyUV*139,7.3));
                sky += stars*float3(.74,.82,.98);
                float cosSeparation = dot(d,moon);
                float2 basis = float2(0,0);
                float3 right = normalize(cross(float3(0,1,0),moon));
                basis = float2(dot(d,right), dot(d,cross(moon,right))) / _MoonRadius;
                float r2 = dot(basis,basis);
                float disc = step(0,cosSeparation)*(1-smoothstep(.984,1.018,r2))*smoothstep(-.006,.008,d.y);
                // The glow around the moon follows how much of the disc is lit.
                float halo = pow(saturate(cosSeparation),76.0) * lerp(.30,1.0,.5+.5*cos(_MoonPhase));
                sky += float3(.059,.080,.125)*halo;
                UNITY_BRANCH if (disc>0)
                {
                    float latitude = sqrt(saturate(1-r2));
                    float2 p = basis / (.74+.26*latitude);
                    float maria = smoothstep(.36,.66,brokenNoise(p*2.7 + float2(5.2,1.8)));
                    float albedo = .98-.38*maria+.11*(brokenNoise(p*18.6)-.5);
                    albedo += crater(p,float2(-.35,.22),.17)+crater(p,float2(.28,-.45),.10)+crater(p,float2(.43,.18),.075);
                    // Phase: the lit hemisphere turns away from the viewer by _MoonPhase radians; the unlit
                    // part keeps a faint ash glow so the whole disc stays readable as the moon.
                    float3 facet = float3(basis, latitude);
                    float lit = smoothstep(-.035,.035,dot(facet,float3(sin(_MoonPhase),0,cos(_MoonPhase))));
                    float3 surface = float3(.84,.89,.98)*albedo*(.75+.25*latitude);
                    sky = lerp(sky,surface*lerp(.075,1.0,lit),disc);
                }
                UNITY_BRANCH if (_CloudAmount>0 && d.y>-.04)
                {
                    float2 plane = d.xz/(max(d.y,0.0)+.19);
                    float2 wind = float2(cos(_CloudPhase),sin(_CloudPhase));
                    float2 uv = plane*float2(1.48,2.25) + wind*3.3;
                    float cover = brokenNoise(uv) + .11*noise21(uv*5+wind*1.7);
                    float opacity = smoothstep(.48,.69,cover)*_CloudAmount*smoothstep(-.04,.08,d.y);
                    float rim = (1-smoothstep(.50,.73,cover))*halo;
                    float3 cloud = lerp(float3(.047,.054,.084),float3(.21,.26,.36),saturate(.17*cover+.83*rim));
                    sky = lerp(sky,cloud,opacity);
                }
                // Immergrün is the only place with a day (owner 2026-12-10). In the city the whole sky turns to day (_Daylight).
                // Seen from outside, the sun stands opposite the moon at the moon's height and the starry Dauernacht sky is torn
                // open around it (_SunTear): a jagged tear, its broken edge glowing, thin cracks running out into the night.
                // With both at zero the night above is returned unchanged.
                float inTear = 0, tearEdge = 0;
                UNITY_BRANCH if (_SunTear > 0)
                {
                    float3 axis = normalize(_SunTearDirection.xyz);
                    float facing = dot(d, axis);
                    float3 tx = normalize(cross(float3(0,1,0), axis) + float3(1e-4,0,0));
                    float3 ty = cross(axis, tx);
                    float2 t = float2(dot(d,tx), dot(d,ty)) / max(facing, .05);
                    float dist = length(t) / _SunTearDirection.w;
                    float2 around = t / max(length(t), 1e-5);   // direction around the sun, continuous (no seam)
                    float jag = .70 + .38*noise21(around*2.3 + 1.7) + .22*pow(noise21(around*9.0 + 5.3), 3.0) + .10*noise21(around*31.0 + 9.1);
                    float front = step(0, facing);
                    float inside = front * (1 - smoothstep(jag - .04, jag + .01, dist));
                    float rimBand = front * (1 - smoothstep(0, .07, abs(dist - jag)));
                    float crack = front * step(jag, dist) * smoothstep(.93, .995, noise21(around*44.0 + 3.3)) * (1 - smoothstep(jag, jag*2.3, dist));
                    inTear = _SunTear * inside;
                    tearEdge = _SunTear * saturate(rimBand + .8*crack);
                }
                float dayAmount = max(_Daylight, inTear);
                UNITY_BRANCH if (dayAmount > 0)
                {
                    float3 sun = normalize(_SunDirection.xyz);
                    float3 daySky = lerp(float3(.74,.84,.94), float3(.31,.53,.87), smoothstep(0,.62,height));
                    daySky = lerp(daySky, float3(.62,.70,.74), smoothstep(.0,-.12,d.y));
                    float cs = saturate(dot(d, sun));
                    daySky += float3(1,.94,.80) * (6.0*smoothstep(.99955,.99985,cs) + .32*pow(cs,10.0) + .10*pow(cs,2.0));
                    UNITY_BRANCH if (_CloudAmount>0 && d.y>-.04)
                    {
                        float2 plane = d.xz/(max(d.y,0.0)+.19);
                        float2 wind = float2(cos(_CloudPhase),sin(_CloudPhase));
                        float2 uv = plane*float2(1.48,2.25) + wind*3.3;
                        float cover = brokenNoise(uv) + .11*noise21(uv*5+wind*1.7);
                        float opacity = smoothstep(.56,.76,cover)*_CloudAmount*smoothstep(-.04,.08,d.y);
                        float3 cloud = lerp(float3(.80,.84,.90), float3(1,.99,.96), saturate(1.4*(cover-.5)+.35*pow(cs,4.0)));
                        daySky = lerp(daySky, cloud, opacity);
                    }
                    sky = lerp(sky, daySky, dayAmount);
                }
                sky += tearEdge * float3(1.0,.86,.55) * 1.1;
                // The beam: light falls from the tear along the great circle down to Immergrün on the horizon, widening as it
                // goes; between the two only, so the rest of the night stays untouched.
                UNITY_BRANCH if (_SunBeam > 0)
                {
                    float3 S = normalize(_SunTearDirection.xyz), C = normalize(_CityDirection.xyz);
                    float3 n = normalize(cross(S, C) + float3(1e-5,0,0));
                    float off = dot(d, n);
                    float between = step(0, dot(cross(S, d), n)) * step(0, dot(cross(d, C), n)) * step(0, dot(d, S + C));
                    float arc = acos(clamp(dot(S, C), -1, 1));
                    float a = saturate(acos(clamp(dot(d, S), -1, 1)) / max(arc, 1e-3));
                    float width = lerp(.03, .085, a);
                    float core = 1 - smoothstep(0, width, abs(off));
                    sky += _SunBeam * between * core * core * (.30 + .70*a) * float3(1,.85,.55) * .8;
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    sky = SRGBToLinear(sky);
                #endif
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
