Shader "Dragonland/Forged Metal"
{
    Properties
    {
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Plate("Plate", Color) = (0.32,0.31,0.31,1)
        _Gold("Trim", Color) = (0.88,0.67,0.33,1)
        _Soul("Soul", Color) = (0,0,0,1)
        _Rank("Rank", Float) = 0
        [HDR] _EmissionColor("Casting glow", Color) = (0,0,0,1)
        _Draw("Bowstring pull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Plate, _Gold, _Soul, _EmissionColor;
                float _Rank, _Draw;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 detail : TEXCOORD2;
                float4 shadow : TEXCOORD3;
                half fog : TEXCOORD4;
                half channel : TEXCOORD5;
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, float4 code : COLOR)
            {
                Varyings o;
                o.channel = round(code.a * 8);
                if (o.channel == 6) pos.x += _Draw * saturate(1 - abs(pos.y) / .805);
                // The foundry exports tongues of fire as a separate metal channel on Vigil blades.
                if (o.channel == 8)
                {
                    float wind = _Time.y * 8.3 + pos.y * 34.0;
                    pos.xz += float2(sin(wind),cos(wind * 1.53)) * (.006 + .009 * abs(sin(wind * .43)));
                    pos.y += .017 * sin(wind * .67);
                }
                VertexPositionInputs v = GetVertexPositionInputs(pos);
                o.pos = v.positionCS;
                o.world = v.positionWS;
                o.normal = TransformObjectToWorldNormal(normal);
                o.detail = pos;
                o.shadow = GetShadowCoord(v);
                o.fog = ComputeFogFactor(v.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                Light sun = GetMainLight(i.shadow);
                half m = i.channel;
                half3 metal = m == 0 ? _Plate.rgb : m == 1 ? half3(.61,.65,.71)
                    : m == 3 ? half3(.024,.018,.032) : m == 4 ? half3(.089,.026,.014) : _Gold.rgb;
                half3 shine = 0;
                if (m >= 5)
                {
                    half threshold = m == 5 ? 1 : m == 6 ? 2 : 4;
                    if (_Rank >= threshold)
                    {
                        metal = _Soul.rgb;
                        shine = metal * (.44 + .23 * _Rank * _Rank + .2 * (_Rank - threshold)) *
                            (1 + .14 * sin(_Time.y * 2.4 + i.detail.y * 9));
                    }
                }
                if (m == 8)
                {
                    float heat = .5 + .5 * sin(i.detail.y * 39 - _Time.y * 9 + sin(i.detail.x * 63 + _Time.y * 6));
                    half3 baseFlame = _Rank > 4 ? half3(.018,.54,1) : half3(1,.052,.002);
                    half3 core = _Rank > 4 ? half3(.56,1,1) : half3(1,.66,.095);
                    return half4(MixFog(lerp(baseFlame,core,heat*heat) * (2.1 + heat * 3.9),i.fog),1);
                }
                if (m == 5) shine += _EmissionColor.rgb;
                float3 r = reflect(-v,n);
                half edge = pow(1 - saturate(dot(n,v)), 3);
                half band = pow(saturate(1 - abs(r.y - .38)), 9);
                half3 sky = lerp(half3(.27,.18,.13),half3(.64,.74,.96), saturate(r.y*.8+.5));
                half highlight = pow(saturate(dot(n,normalize(sun.direction+v))), m == 1 ? 80 : 36);
                half3 light = sun.color * sun.shadowAttenuation;
                half3 iron = metal * _BaseColor.rgb;
                half3 lit = iron * (.14 + SampleSH(n) + light * saturate(dot(n,sun.direction)) * .69);
                if (m != 4) lit += (sky * (.36 + edge + 1.48*band) + light * highlight * 1.6) * (iron + .083);
                return half4(MixFog(lit + shine,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
