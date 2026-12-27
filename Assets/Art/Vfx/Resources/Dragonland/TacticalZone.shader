Shader "Dragonland/TacticalZone"
{
    Properties { _Tint ("Tint", Color) = (1,1,1,1) _Smoke ("Smoke", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Smoke;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float3 local : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.local = position * float3(2, 1, 2);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.local;
                float r = length(p.xz);
                float t = _Time.y;
                float curl = sin(8*p.x + cos(7*p.z+t) + t) * sin(9*p.z - 4*p.y + t);
                float waves = .5 + .5 * sin(r*27 - t*4 + curl);
                if (_Smoke > .5)
                {
                    float density = saturate(.84 + .12*curl + .08*waves - .65*smoothstep(.35,1,p.y));
                    return half4(_Tint.rgb * (.8 + .25*curl + .22*p.y), density);
                }
                clip(p.y - .99);
                float edge = smoothstep(.962,.984,r);
                float inner = 1 - smoothstep(.006,.018,abs(r - .9));
                return half4(_Tint.rgb * (.85 + .48*waves + edge), .105 + .11*waves + .55*edge + .22*inner);
            }
            ENDHLSL
        }
    }
}
