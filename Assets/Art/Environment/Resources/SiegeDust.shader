Shader "Heroes of Dragonland/Environment/Siege Dust"
{
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 position : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(float4 position : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.color = color;
                o.uv = 2 * uv - 1;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv;
                float r = dot(p,p);
                float ripple = sin(7*p.x + cos(11*p.y)) * cos(8*p.y - sin(9*p.x));
                float a = 1 - smoothstep(.02, .92, r + .12*ripple);
                return half4(i.color.rgb * (.95 + .13 * ripple + .12 * p.y), i.color.a * a);
            }
            ENDHLSL
        }
    }
}
