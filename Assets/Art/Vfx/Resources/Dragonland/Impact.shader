Shader "Dragonland/Impact"
{
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 position : SV_POSITION; float3 uv : TEXCOORD0; half4 col : COLOR; };
            Varyings Vert(float3 position : POSITION, float3 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.col = color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv.xy;
                float r2 = dot(p,p);
                half3 tint = i.col.rgb;
                if (i.uv.z < .5)
                {
                    p.y *= 1.15 - .39*p.x;
                    float a = (1-smoothstep(.57,1.0,dot(p,p)))*i.col.a;
                    p += float2(-.26,.34);
                    return half4((tint + half3(.6,.15,.11)*exp(-28*dot(p,p)))*a,a);
                }
                if (i.uv.z < 1.5)
                {
                    half streak = saturate(1-abs(p.y)) * saturate(1-p.x*p.x);
                    return half4((2.3*tint + streak*streak*half3(1,.65,.32))*streak*i.col.a,0);
                }
                if (i.uv.z < 2.5)
                {
                    float haze = exp(-6*r2) + 1.8*exp(-49*r2);
                    float ray = exp(-55*abs(p.y))*saturate(1-abs(p.x));
                    return half4((tint*(haze+ray)+exp(-120*r2))*i.col.a,0);
                }
                float rim = .42 + .08*sin(13*p.x+6*p.y) + .065*sin(p.x*24-p.y*29) + .034*cos(p.y*49);
                float body = 1-smoothstep(rim-.05,rim+.04,r2);
                float2 cell = floor(p*7);
                float2 drift = frac(sin(float2(dot(cell,float2(17,31)),dot(cell,float2(11,57))))*1381);
                float2 bead = frac(p*7)-(.19+.62*drift);
                float splatter = (1-smoothstep(.002,.021,dot(bead,bead)))*step(.68,drift.y)*saturate(4-4*r2);
                float opacity = max(body,splatter)*i.col.a;
                return half4(tint*(.72+.65*r2)*opacity,opacity);
            }
            ENDHLSL
        }
    }
}
