Shader "Kiva/Forgeborn Blade"
{
    Properties
    {
        _BaseMap("Refined base color and relief mask", 2D) = "white" {}
        _BaseColor("Base color", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = 1
        _MetallicGlossMap("Metallic and smoothness", 2D) = "white" {}
        _Metallic("Metallic", Range(0,1)) = 0.748
        _Smoothness("Smoothness", Range(0,1)) = 0.749
        _ParallaxTex("Blade relief", 2D) = "black" {}
        [HDR] _ParallaxColor("Relief color", Color) = (5.2164755,0.16386834,0,1)
        _ParallaxScale("Relief depth", Float) = 0.5
        [IntRange] _ParallaxMarchNum("Relief samples", Range(1,20)) = 3
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Culling", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment BladeFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define _NORMALMAP 1
            #define _METALLICSPECGLOSSMAP 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            TEXTURE2D(_ParallaxTex);
            SAMPLER(sampler_ParallaxTex);
            float4 _ParallaxTex_ST, _ParallaxColor;
            float _ParallaxScale, _ParallaxMarchNum;

            half BladeRelief(float2 uv, float3 viewTS)
            {
                float2 start = TRANSFORM_TEX(uv, _ParallaxTex);
                int samples = clamp((int)_ParallaxMarchNum, 1, 20);
                float stride = rcp((float)samples);
                float2 stepUV = -viewTS.xy / max(viewTS.z, 0.001) * (_ParallaxScale * stride);
                float2 dx = ddx(uv), dy = ddy(uv);
                float2 previousUV = start;
                float previousGap = 1;
                for (int layer = 1; layer <= samples + 1; layer++)
                {
                    float2 currentUV = start + layer * stepUV;
                    float height = SAMPLE_TEXTURE2D_GRAD(_ParallaxTex, sampler_ParallaxTex, currentUV, dx, dy).r;
                    float gap = (1 - layer * stride) - height;
                    if (gap < 0)
                    {
                        float2 hit = lerp(previousUV, currentUV, previousGap / (previousGap - gap));
                        return SAMPLE_TEXTURE2D_GRAD(_ParallaxTex, sampler_ParallaxTex, hit, dx, dy).r;
                    }
                    previousGap = gap;
                    previousUV = currentUV;
                }
                return 0;
            }

            half4 BladeFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                InputData lighting;
                InitializeInputData(input, surface.normalTS, lighting);
                InitializeBakedGIData(input, lighting);
                float3 viewTS = GetViewDirectionTangentSpace(input.tangentWS, input.normalWS, lighting.viewDirectionWS);
                half mask = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a;
                surface.emission = _ParallaxColor.rgb * mask * BladeRelief(input.uv, viewTS);
                half4 color = UniversalFragmentPBR(lighting, surface);
                return half4(MixFog(color.rgb, lighting.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
