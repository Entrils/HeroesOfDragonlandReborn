Shader "Heroes of Dragonland/Environment/Borderwood Particles"
{
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../BorderwoodWind.hlsl"
            float3 _WetWeather;

            struct Attributes
            {
                float3 center : POSITION;
                float2 corner : TEXCOORD0;
                float4 data : TEXCOORD1; // Kind, seed, radius in metres, speed.
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR0;
                nointerpolation float kind : TEXCOORD1;
                float phase : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float kind = input.data.x;
                float seed = input.data.y;
                float t = _Time.y * input.data.w;
                float phase = t + seed * TWO_PI;
                float age = frac(seed + t * (kind == 4 ? .35 : .114));
                float fade = smoothstep(0, .18, age) * (1-smoothstep(.72, 1, age));
                float3 center = input.center;
                float gust = BorderwoodGust(center.xz, _Time.y);
                float2 q = input.corner * input.data.z;
                float3 tint = float3(1.65, .93, .26);
                float alpha = .86;
                float flutter = sin(phase * 1.53);
                float drift = age - .5 + gust*.095;
                if (kind == 0) // Pollen
                {
                    center += float3(drift*2.7, .31*flutter, .58*cos(phase));
                    alpha *= .72 + .28*sin(phase*2);
                }
                else if (kind == 1) // Tumbling leaves
                {
                    center += float3(drift*3.4 + flutter*.5, (.5-age)*5 + gust*.24, cos(phase)*.7 + drift*.81);
                    q.x *= .48 + .32*flutter;
                    float a = phase * 1.9;
                    q = float2(q.x*cos(a)-q.y*sin(a), q.x*sin(a)+q.y*cos(a));
                    tint = lerp(float3(.29,.103,.015), float3(1.2,.64,.105), .5+.5*flutter);
                }
                else if (kind == 2) // Windblown grit
                {
                    center += float3(drift*7, .21*flutter, drift*1.6);
                    tint = float3(.84,.72,.51);
                    alpha = .48;
                    q.x *= 1.85;
                }
                else if (kind == 3) // Cold flakes rising from the spires
                {
                    center += float3(drift*1.7, 2.4*age, .46*flutter);
                    tint = lerp(float3(.28,.26,.29), float3(.71,.81,.94), seed);
                    q.x *= .68;
                    alpha = .67;
                }
                else if (kind == 4) // Sparks
                {
                    center += float3(age*(.44+.28*flutter), age*1.84, .26*age*cos(phase*3));
                    tint = float3(2.8, .86, .13);
                    q *= float2(.56, 1.29) * (1-.52*age);
                }
                else if (kind == 5) // Low mist
                {
                    center.x += 3.8*drift;
                    q.y *= .21;
                    tint = float3(.48,.54,.51);
                    alpha = .115;
                }
                else if (kind == 6) // Wisp marking a gate pier
                {
                    center.y += .045*flutter;
                    fade = 1;
                    tint = float3(2.8, .84, .135);
                    q *= .95 + .05*sin(phase*6);
                }
                else if (kind >= 8)
                {
                    center += float3(.82*sin(phase), .24*sin(phase*2.7)+.09*flutter, .64*cos(phase*1.6));
                    if (kind == 8)
                    {
                        q.x *= .26+.74*abs(cos(phase*12));
                        tint = lerp(float3(.29,.64,.98),float3(1,.52,.085),step(.46,seed));
                        alpha = .94 * _WetWeather.z;
                    }
                    else
                    {
                        tint = float3(1.75,2.1,.51);
                        alpha = (.56+.44*sin(phase*3.25)) * (1-_WetWeather.z);
                    }
                    alpha *= 1-_WetWeather.x;
                }
                else // Rooks circle the watchtowers, wheeling into profile as they turn.
                {
                    float turn = .22*_Time.y + seed*1.6;
                    center += float3(8*cos(turn), .7*sin(2*turn+seed), 5*sin(turn));
                    q.x *= .48 + .52*abs(cos(turn));
                    tint = float3(.033,.039,.048);
                    alpha = .93;
                    fade = 1;
                }

                if (kind == 0 || kind == 2) alpha *= 1 - _WetWeather.x;
                if (kind == 5) alpha *= 1 + 1.6 * _WetWeather.y;
                float distanceToEye = length(center - _WorldSpaceCameraPos);
                fade *= smoothstep(kind == 5 ? 4 : .85, kind == 5 ? 8 : 2.2, distanceToEye);
                fade *= 1 - smoothstep(kind == 7 ? 68 : kind == 6 ? 26 : 15,
                                       kind == 7 ? 96 : kind == 6 ? 40 : 25, distanceToEye);
                float3 view = TransformWorldToView(center);
                view.xy += q * step(.001, fade);
                o.position = mul(UNITY_MATRIX_P, float4(view, 1));
                o.uv = input.corner;
                o.color = half4(tint, alpha*fade);
                o.kind = kind;
                o.phase = phase;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv;
                float r2 = dot(p,p);
                half4 result = i.color;
                float profile = exp2(-9*r2) + .19*exp2(-3*r2);
                if (i.kind == 1)
                {
                    float leaf = abs(p.x + .14*sin(3*p.y)) + .86*abs(p.y) + .28*p.y*p.y;
                    profile = 1-smoothstep(.76, .94, leaf);
                }
                else if (i.kind == 5)
                {
                    float ripple = sin(p.x*7+i.phase) * sin(p.y*4-i.phase*.4);
                    profile = pow(saturate(1-r2), 2) * (.79+.21*ripple);
                }
                else if (i.kind == 6)
                {
                    profile = .28*exp2(-6*r2) + exp2(-92*r2);
                    result.rgb += half3(2, 1.36, .51)*exp2(-120*r2);
                }
                else if (i.kind == 7)
                {
                    float span = abs(p.x);
                    float flap = .34*sin(i.phase*4.6);
                    float edge = (.19+flap)*sin(span*2.7) + flap*span*span;
                    float wing = abs(p.y-edge) / (.035+.115*(1-span));
                    float body = length(p*float2(7,3.8));
                    profile = (1-smoothstep(.72,1,min(wing,body))) * (1-smoothstep(.86,1,span));
                }
                else if (i.kind == 8)
                {
                    p.x = abs(p.x);
                    float wing = min(length((p-float2(.48,.25))*float2(2.1,2.45)),
                                     length((p-float2(.33,-.28))*float2(3.2,3.55)));
                    profile = 1-smoothstep(.86,1,wing);
                    result.rgb *= .32 + .68*(1-smoothstep(.6,.81,wing));
                }
                result.a = saturate(result.a * profile);
                return result;
            }
            ENDHLSL
        }
    }
}
