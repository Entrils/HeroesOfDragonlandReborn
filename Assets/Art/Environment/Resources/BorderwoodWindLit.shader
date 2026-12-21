Shader "Heroes of Dragonland/Environment/Borderwood Wind Lit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base map", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0,1)) = .25
        _Metallic("Metallic", Range(0,1)) = 0
        _MetallicGlossMap("Metallic and smoothness", 2D) = "white" {}
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = 1
        _OcclusionMap("Occlusion", 2D) = "white" {}
        _OcclusionStrength("Occlusion strength", Range(0,1)) = 1
        [HideInInspector] _SpecColor("Specular", Color) = (.2,.2,.2,1)
        [HideInInspector] _Cutoff("Cutoff", Float) = .5
        [HideInInspector] _Surface("Surface", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Cull [_Cull]

        HLSLINCLUDE
        #pragma target 3.5
        #pragma multi_compile_instancing
        #pragma multi_compile_local _ BW_LEAF BW_GRASS BW_BUSH BW_FLAG
        // Only bark uses the full set of texture maps on the battlefield.
        #if !defined(BW_LEAF) && !defined(BW_GRASS) && !defined(BW_BUSH) && !defined(BW_FLAG)
            #define _NORMALMAP 1
            #define _METALLICSPECGLOSSMAP 1
            #define _OCCLUSIONMAP 1
        #endif
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "../BorderwoodWind.hlsl"

        void WindVertex(inout float4 positionOS, inout float3 normalOS, float blade)
        {
            float3 p = positionOS.xyz;
        #if defined(BW_FLAG)
            float2 pole = TransformObjectToWorld(float3(0,0,0)).xz;
            float3 delta = BorderwoodCloth(p, pole, _Time.y);
            // Transport the original cloth normal through the changing folds.
            float3 dx = float3(.005,0,0), dy = float3(0,.005,0);
            float3 du = (BorderwoodCloth(p+dx, pole, _Time.y) - delta) / dx.x;
            float3 dv = (BorderwoodCloth(p+dy, pole, _Time.y) - delta) / dy.y;
            float3 u = float3(1,0,0) + du;
            float3 v = float3(0,1,0) + dv;
            float3 w = float3(0,0,1);
            normalOS = normalize(normalOS.x*cross(v,w) + normalOS.y*cross(w,u) + normalOS.z*cross(u,v));
            positionOS.xyz += delta;
        #else
            float3 world = TransformObjectToWorld(p);
            float3 delta = BorderwoodOffset(p, world, blade, _Time.y);
            positionOS.xyz += mul((float3x3)GetWorldToObjectMatrix(), delta);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex WindForward
            #pragma fragment LitPassFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            Varyings WindForward(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                WindVertex(input.positionOS, input.normalOS, input.texcoord.y);
                return LitPassVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex WindShadow
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"

            Varyings WindShadow(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                WindVertex(input.positionOS, input.normalOS, input.texcoord.y);
                return ShadowPassVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex WindNormals
            #pragma fragment DepthNormalsFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"

            Varyings WindNormals(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                WindVertex(input.positionOS, input.normal, input.texcoord.y);
                return DepthNormalsVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex WindDepth
            #pragma fragment WindDepthFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"

            Varyings WindDepth(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                WindVertex(input.positionOS, input.normal, input.texcoord.y);
                return DepthNormalsVertex(input);
            }

            float WindDepthFragment(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }
    }
}
