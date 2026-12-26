Shader "Dragonland/Cinders"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 position : SV_POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(float4 position : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.col = color;
                o.uv = 2 * uv - 1;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float d = dot(i.uv,i.uv);
                half core = exp(-32*d);
                return half4(i.col.rgb * (1.7 + core) + core*.55, i.col.a * saturate(exp(-5*d)+core));
            }
            ENDHLSL
        }
    }
}
