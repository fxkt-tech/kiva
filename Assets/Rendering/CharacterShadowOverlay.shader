Shader "Kiva/Character Shadow Overlay"
{
    Properties
    {
        [MainTexture] _BaseMap("Shadow coverage", 2D) = "white" {}
        [MainColor] _BaseColor("Shadow tint", Color) = (1,1,1,1)
        [HideInInspector] _IrisStencil("Iris stencil reference", Float) = 0
        [HideInInspector] _IrisReadMask("Iris stencil read mask", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite Off
            Cull Off
            Blend DstColor Zero
            ColorMask RGB
            Stencil { Ref [_IrisStencil] ReadMask [_IrisReadMask] Comp Equal Pass Keep }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half coverage = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).r;
                return half4(lerp(1, _BaseColor.rgb, coverage * _BaseColor.a), 1);
            }
            ENDHLSL
        }
    }
}
