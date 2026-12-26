Shader "Dragonland/RelicLight"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.col = color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float d = abs(2*i.uv.y - 1);
                float pulse = .9 + .1 * sin(7*_Time.y - i.uv.x * 11);
                return half4(i.col.rgb * 2.3, i.col.a * pulse * pow(saturate(1-d),2.6));
            }
            ENDHLSL
        }
    }
}
