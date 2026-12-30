Shader "Dragonland/Borderwood Surface"
{
    Properties
    {
        _Forest ("Forest litter", 2D) = "white" {}
        _Rock ("Highland gravel", 2D) = "white" {}
        _Ash ("Corrupted ash", 2D) = "white" {}
        _Paving ("Flagstones", 2D) = "white" {}
        _Earth ("Exposed earth", 2D) = "white" {}
        _Track ("Distance to track", 2D) = "white" {}
        [Normal] _DirtNormal ("Gravel and mud relief", 2D) = "bump" {}
        [Normal] _StoneNormal ("Flagstone relief", 2D) = "bump" {}
        [Toggle(_DETAIL)] _Detail ("Vertex colour geometry", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma shader_feature_local _DETAIL
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Environment/BorderwoodWind.hlsl"
            TEXTURE2D(_Forest);
            TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
            TEXTURE2D(_Ash);
            TEXTURE2D(_Paving);
            TEXTURE2D(_Earth);
            TEXTURE2D(_Track); SAMPLER(sampler_Track);
            TEXTURE2D(_StoneNormal);
            TEXTURE2D(_DirtNormal);
            struct Input { float4 pos:POSITION; float3 normal:NORMAL; half4 color:COLOR; };
            struct Output { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half4 tint:COLOR; half fog:TEXCOORD2; };
            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.pos.xyz);
                #if defined(_DETAIL)
                    // The dressing baker reserves alpha 240/255 for flexible foliage.
                    if (abs(v.color.a - 240.0 / 255.0) < .001)
                    {
                        float sway = BorderwoodGust(o.world.xz, _Time.y);
                        o.world.xz += float2(.088,.032) * smoothstep(.01,.46,o.world.y) * sway * (.6 + .4*sin(4*_Time.y + o.world.x));
                    }
                    else if (v.color.a > .97)
                    {
                        float pulse = sin(6.7*_Time.y + dot(o.world, float3(7,11,3)));
                        o.world.xy += float2(.041, .083) * pulse;
                    }
                #endif
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.tint = v.color;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            half3 Soil(float2 p, out half3 glow, out half3 normal, out half wetness)
            {
                float2 uv = p / 110 + .5;
                half3 marks = SAMPLE_TEXTURE2D(_Track, sampler_Track, uv).rgb;
                half3 gravel = SAMPLE_TEXTURE2D(_Rock, sampler_Rock, p / 3.65).rgb;
                half3 leaf = SAMPLE_TEXTURE2D(_Forest, sampler_Rock, p / 5.6).rgb;
                half3 ash = SAMPLE_TEXTURE2D(_Ash, sampler_Rock, p / 4.4).rgb;
                half3 tile = SAMPLE_TEXTURE2D(_Paving, sampler_Rock, p / 5).rgb;
                half3 earth = SAMPLE_TEXTURE2D(_Earth, sampler_Rock, p / 3.4).rgb;
                float2 q = abs(p) + (marks.gb - .5) * 6 + (gravel.r - .25) * 1.4;
                half woodland = smoothstep(-1.5, 1.5, -p.x * sign(p.y));
                half3 base = lerp(gravel * half3(.53,.49,.39), leaf * half3(.96,1.14,.78), woodland);
                half scar = 1 - smoothstep(4, 10, q.x);
                half rim = smoothstep(11, 16, q.y);
                base = lerp(base, ash * half3(.31,.22,.46), scar);
                base = lerp(tile * half3(.36,.34,.31), base, rim);
                half road = marks.r * 4 + .22 * (marks.g - .5) + .17 * (leaf.r - .3);
                half rut = 1 - smoothstep(.05, .18, abs(road - .74));
                half verge = 1 - smoothstep(1.05, 2.15, road + .56 * (marks.b - .5));
                half3 path = earth * half3(.91,.75,.56) * (.93 - rut * .47);
                half ring = length(p);
                half tread = verge * (.83 - .45 * scar * rim) * smoothstep(5, 7, ring);
                base = lerp(base, path, tread);
                base *= .75 + .46 * marks.g + .13 * marks.b;
                half stone = (1 - rim) * (1 - tread);
                half2 rough = UnpackNormal(SAMPLE_TEXTURE2D(_DirtNormal, sampler_Rock, p / 3.4)).xy;
                half2 block = UnpackNormal(SAMPLE_TEXTURE2D(_StoneNormal, sampler_Rock, p / 5)).xy;
                half2 relief = lerp(rough * .58, block * .82, stone);
                // Broken patches of water collect in wheel ruts and gaps between flags.
                half pool = marks.g * .62 + marks.b * .38 - gravel.r * .15;
                half hollows = saturate(rut * tread + stone * (.68 - tile.r));
                wetness = smoothstep(.46,.69,pool) * hollows;
                normal = normalize(half3(relief.x, 1, relief.y) * (1 - wetness*.8) + half3(0,wetness*.8,0));
                base *= 1 - wetness * .42;
                glow = half3(.12,.028,.25) * scar * rim * pow(saturate(ash.r * 2.3), 5);
                return base;
            }

            half4 Frag(Output i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 glow, albedo;
                half3 n = normalize(i.normal);
                #if defined(_DETAIL)
                    n *= IS_FRONT_VFACE(face, 1, -1);
                    half grain = SAMPLE_TEXTURE2D(_Rock, sampler_Rock, (i.world.xz + i.world.y * float2(.56,.85)) * .54).r;
                    albedo = i.tint.rgb * (.8 + .6 * grain);
                    glow = i.tint.rgb * i.tint.a * 1.65;
                    if (i.tint.a > .9 && i.tint.a < .96)
                        glow = i.tint.rgb * .09;
                    if (i.tint.a > .97)
                    {
                        float phase = dot(i.world, float3(8, -9, 6)) + _Time.y * 11;
                        half heat = .5 + .31 * sin(phase) + .19 * sin(phase * 2.7);
                        glow = lerp(half3(.68,.045,.009), half3(2.4,.95,.16), heat);
                    }
                #else
                    half wetness;
                    albedo = Soil(i.world.xz, glow, n, wetness);
                #endif
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadow = ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadow = TransformWorldToShadowCoord(i.world);
                #endif
                Light sun = GetMainLight(shadow);
                half3 lit = max(SampleSH(n),half3(.09,.10,.12)) + sun.color * saturate(dot(n,sun.direction)) * sun.shadowAttenuation;
                #if !defined(_DETAIL)
                    half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                    half grazing = pow(1 - saturate(dot(n,eye)), 3);
                    half highlight = pow(saturate(dot(reflect(-eye,n), sun.direction)), 68);
                    glow += wetness * (half3(.21,.30,.39) * (.07 + .45*grazing) +
                        highlight * sun.color * sun.shadowAttenuation * .72);
                #endif
                return half4(MixFog(lit * albedo + glow, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
