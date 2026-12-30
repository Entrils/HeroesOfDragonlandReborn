Shader "Heroes of Dragonland/Environment/Borderwood Rain"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Shower;
            struct Varyings { float4 position : SV_POSITION; half2 uv : TEXCOORD0; half alpha : TEXCOORD1; };

            Varyings vert(uint id : SV_VertexID)
            {
                Varyings o;
                uint vertex = id % 6;
                float2 corner = float2(vertex == 1 || vertex == 2 || vertex == 4 ? 1 : -1,
                                       vertex == 0 || vertex == 1 || vertex == 3 ? -1 : 1);
                float3 seed = frac((id / 6 + 1) * float3(.75487766, .56984029, .438289));
                seed = frac((seed + dot(seed, seed.yzx + 17.3)) * seed.zxy);
                float3 velocity = float3(2.4, -10.5, .58) * (.8 + seed.x * .4);
                // World anchored repeating volume. Fade before wrapping at its boundaries.
                float3 relative = frac(seed + (velocity * _Shower.x - _WorldSpaceCameraPos) / 28 + .5) * 28 - 14;
                float distanceToEye = length(relative);
                float fade = smoothstep(1.25, 3.2, distanceToEye) * (1 - smoothstep(9, 14, distanceToEye));
                float3 center = _WorldSpaceCameraPos + relative;
                float3 right = cross(velocity, relative);
                right *= rsqrt(max(dot(right, right), .001));
                float3 world = center + velocity * corner.y * .016 + right * corner.x * (.005 + .0008 * distanceToEye);
                o.position = TransformWorldToHClip(world);
                o.uv = corner;
                o.alpha = fade * _Shower.y * (.20 + seed.z * .24) * smoothstep(0, .35, center.y);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half strength = saturate(1 - abs(i.uv.x)) * (1 - i.uv.y * i.uv.y);
                return half4(lerp(half3(.3,.48,.72), half3(.68,.81,.95), _Shower.z), strength * i.alpha);
            }
            ENDHLSL
        }
    }
}
