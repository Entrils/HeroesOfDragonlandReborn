Shader "Heroes of Dragonland/Sky/Ashen Borderwood"
{
    Properties
    {
        [NoScaleOffset] _NightSky ("Night sky radiance", 2D) = "black" {}
        _Exposure ("Sky exposure (stops)", Range(-2, 2)) = 0
        [HideInInspector] _Weather ("Day, twilight, cloud, elapsed", Vector) = (0,0,-1,0)
        [HideInInspector] _Haze ("Horizon", Color) = (.5,.6,.7,1)
        [HideInInspector] _KeyDirection ("Light direction", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NightSky);
            SAMPLER(sampler_NightSky);
            CBUFFER_START(UnityPerMaterial)
                float _Exposure;
                float4 _Weather, _Haze, _KeyDirection;
            CBUFFER_END

            struct Varyings { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings vert(float4 vertex : POSITION)
            {
                Varyings output;
                output.position = TransformObjectToHClip(vertex.xyz);
                output.direction = vertex.xyz;
                return output;
            }

            float cloudHash(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(.1031, .11369, .13787));
                p += dot(p, p.yzx + 19.19);
                return frac((p.x + p.y) * p.z);
            }

            float cloudNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 t = frac(p);
                t *= t * (3 - 2 * t);
                return lerp(lerp(cloudHash(cell), cloudHash(cell + float2(1,0)), t.x),
                            lerp(cloudHash(cell + float2(0,1)), cloudHash(cell + 1), t.x), t.y);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                float longitude = atan2(ray.x, ray.z);
                float2 uv = float2(0.5 + longitude / TWO_PI, 0.5 + asin(clamp(ray.y, -1, 1)) / PI);
                // Keep the native mip footprint when a pixel quad crosses the longitude seam.
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                half3 radiance = SAMPLE_TEXTURE2D_GRAD(_NightSky, sampler_NightSky, uv, dx, dy).rgb;
                if (_Weather.z < 0) return half4(radiance * exp2(_Exposure), 1);
                float day = _Weather.x, warmth = _Weather.y, cover = _Weather.z;
                float elevation = saturate(ray.y);
                float facing = saturate(dot(ray, _KeyDirection.xyz));
                float3 zenith = lerp(radiance * .52 + float3(.006,.013,.043), float3(.065,.245,.52), day);
                float3 sky = lerp(_Haze.rgb, zenith, sqrt(elevation));
                float3 key = lerp(float3(.65,.82,1), float3(1,.94,.76), day);
                key = lerp(key, float3(1,.37,.09), warmth);
                // The authored night panorama already contains the eclipse.
                sky += key * (pow(facing, 11) * (.045 + warmth * .65) + pow(facing, 270) * .28) * day;
                float edge = max(fwidth(facing), .00001);
                sky += key * smoothstep(.99984 - edge, .99984 + edge, facing) * (4.3 * day * day);

                // Project the wind over a curved cloud layer, independent of panorama longitude.
                float2 p = ray.xz * (2.1 / (.14 + elevation)) - _Weather.w * float2(.018,.0043);
                float density = .58 * cloudNoise(p) + .28 * cloudNoise(p*2.37 + 8.3)
                              + .14 * cloudNoise(p*5.7 - _Weather.w*.005);
                float clouds = smoothstep(.62 - cover*.52, .81 - cover*.47, density);
                float3 overcast = lerp(float3(.055,.078,.14), float3(.48,.57,.70), day);
                float3 layer = overcast * (1.22 - .65*density) * (1 - cover*.56);
                layer += key * (.1 + .6*warmth) * pow(facing, 5) * (1 - clouds*.8);
                sky = lerp(sky, layer, clouds);
                sky = lerp(_Haze.rgb, sky, smoothstep(0, .23 + .31 * _KeyDirection.w, elevation));
                return half4(sky * exp2(_Exposure), 1);
            }
            ENDHLSL
        }
    }
}
