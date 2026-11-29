Shader "Kiva/Ember Character"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base color", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha clipping", Float) = 0
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.45
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [KeywordEnum(Face, Hair, Iris)] _Finish ("Finish", Float) = 0
        [Normal] _BumpMap ("Surface normal", 2D) = "bump" {}
        _DiffuseRamp ("Diffuse ramp", 2D) = "white" {}
        _FaceSdf ("Face shadow distance", 2D) = "white" {}
        _FaceSdfMask ("Face shadow mask", 2D) = "white" {}
        _SkinLut ("Skin shadow color", 2D) = "white" {}
        _FaceHighlight ("Face highlight mask", 2D) = "black" {}
        _HairMask ("Hair reflectance", 2D) = "white" {}
        _HairSpecNormal ("Hair highlight normal", 2D) = "gray" {}
        _HairSpecRamp ("Hair highlight ramp", 2D) = "white" {}
        _HairBrowMask ("Hair and brow overlap mask", 2D) = "black" {}
        _IrisMatcap ("Iris reflection", 2D) = "black" {}
        [HideInInspector] _EmberHeadForward ("Head forward", Vector) = (0,0,1,0)
        [HideInInspector] _EmberHeadRight ("Head right", Vector) = (1,0,0,0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull [_Cull]

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _FINISH_FACE _FINISH_HAIR _FINISH_IRIS
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_DiffuseRamp); SAMPLER(sampler_DiffuseRamp);
            TEXTURE2D(_FaceSdf);
            TEXTURE2D(_FaceSdfMask);
            TEXTURE2D(_SkinLut); SAMPLER(sampler_SkinLut);
            TEXTURE2D(_FaceHighlight);
            TEXTURE2D(_HairMask);
            TEXTURE2D(_HairSpecNormal);
            TEXTURE2D(_HairSpecRamp); SAMPLER(sampler_HairSpecRamp);
            TEXTURE2D(_HairBrowMask);
            TEXTURE2D(_IrisMatcap); SAMPLER(sampler_IrisMatcap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Cutoff;
                half4 _EmberHeadForward;
                half4 _EmberHeadRight;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 tangent : TEXCOORD2;
                half3 bitangent : TEXCOORD3;
                float2 uv : TEXCOORD4;
                half fog : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.world = TransformObjectToWorld(input.position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                VertexNormalInputs basis = GetVertexNormalInputs(input.normal, input.tangent);
                o.normal = basis.normalWS;
                o.tangent = basis.tangentWS;
                o.bitangent = basis.bitangentWS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            half3 SkinInShadow(half3 baseColor)
            {
                // The 32 blue slices sit side by side in the 1024 by 32 lookup.
                half3 unlit = saturate(LinearToSRGB(baseColor));
                float blue = unlit.b * 31;
                float2 uv = (unlit.rg * 31 + .5) / float2(1024, 32);
                uv.x += floor(blue) / 32;
                half3 a = SAMPLE_TEXTURE2D(_SkinLut, sampler_SkinLut, uv).rgb;
                half3 b = SAMPLE_TEXTURE2D(_SkinLut, sampler_SkinLut, uv + float2(1.0/32, 0)).rgb;
                return lerp(a, b, frac(blue));
            }

            struct Surface
            {
                float2 uv;
                half3 normal;
                half3 view;
                half3 highlightNormal;
                half3 bitangent;
                half4 mask;
            };

            void AddLight(Surface s, Light light, inout half3 diffuse, inout half3 highlight)
            {
                half3 strength = light.color * min(light.distanceAttenuation, 1.2) * light.shadowAttenuation;
                half facing = dot(s.normal, light.direction);
                half shade = smoothstep(-.25, .65, facing);
                #if defined(_FINISH_FACE)
                    if (s.mask.r < .995)
                    {
                        half forward = dot(light.direction, _EmberHeadForward.xyz);
                        half side = dot(light.direction, _EmberHeadRight.xyz);
                        half angle = forward * rsqrt(max(forward * forward + side * side, .001)) * .5 + .5;
                        float2 sdfUV = float2(side < 0 ? 1 - s.uv.x : s.uv.x, s.uv.y);
                        half distance = SAMPLE_TEXTURE2D(_FaceSdf, sampler_BaseMap, sdfUV).r;
                        shade = lerp(shade, smoothstep(-.045, .045, angle - distance),
                            (1 - s.mask.r) * .8);
                    }
                    half3 h = SafeNormalize(light.direction + s.view);
                    highlight += strength * s.mask.g * pow(saturate(dot(s.normal, h)), 12) * .2;
                #elif defined(_FINISH_HAIR)
                    half3 h = SafeNormalize(light.direction + s.view);
                    half along = dot(s.bitangent, h);
                    half belt = pow(saturate(1 - along * along), lerp(9, 24, s.mask.a));
                    half sheen = pow(saturate(dot(s.highlightNormal, h)), 5) * belt;
                    half3 lookup = SAMPLE_TEXTURE2D(_HairSpecRamp, sampler_HairSpecRamp,
                        half2(saturate(sheen), s.mask.b)).rgb;
                    highlight += strength * sheen * saturate(facing + .3) *
                        lerp(.08, .38, s.mask.g) * lerp(1, .8, s.mask.r) *
                        lerp(half3(.48, .22, .16), lookup, .55);
                    half grazing = pow(1 - saturate(dot(s.normal, s.view)), 5);
                    half backlight = saturate(-dot(light.direction, s.view));
                    highlight += strength * grazing * backlight * saturate(facing) *
                        half3(.18, .07, .035);
                #endif
                half ramp = SAMPLE_TEXTURE2D(_DiffuseRamp, sampler_DiffuseRamp, half2(shade, .5)).g;
                diffuse = max(diffuse, strength * (lerp(shade, ramp, .2) * .7 + .15));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(baseColor.a - _Cutoff);
                #endif
                Surface s = (Surface)0;
                s.uv = i.uv;
                s.view = GetWorldSpaceNormalizeViewDir(i.world);
                s.normal = normalize(i.normal);
                #if !defined(_FINISH_IRIS)
                    half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv));
                    s.normal = normalize(i.tangent * bump.x + i.bitangent * bump.y + i.normal * bump.z);
                #endif
                #if defined(_FINISH_FACE)
                    s.mask.r = SAMPLE_TEXTURE2D(_FaceSdfMask, sampler_BaseMap, i.uv).r;
                    s.mask.g = SAMPLE_TEXTURE2D(_FaceHighlight, sampler_BaseMap, i.uv).r;
                #elif defined(_FINISH_HAIR)
                    half2 split = SAMPLE_TEXTURE2D(_HairSpecNormal, sampler_BaseMap, i.uv).rg * 2 - 1;
                    s.highlightNormal = normalize(i.normal + i.tangent * split.x + i.bitangent * split.y);
                    s.bitangent = normalize(i.bitangent);
                    s.mask = SAMPLE_TEXTURE2D(_HairMask, sampler_BaseMap, i.uv);
                    s.mask.r = SAMPLE_TEXTURE2D(_HairBrowMask, sampler_BaseMap, i.uv).r;
                #endif

                half3 diffuse = 0;
                half3 highlight = 0;
                const half4 shadowMask = half4(1,1,1,1);
                float4 shadowCoord = TransformWorldToShadowCoord(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.world));
                #endif
                AddLight(s, GetMainLight(shadowCoord, i.world, shadowMask), diffuse, highlight);
                #if defined(_ADDITIONAL_LIGHTS)
                    #if USE_CLUSTER_LIGHT_LOOP
                        [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
                        {
                            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                            AddLight(s, GetAdditionalLight(lightIndex, i.world, shadowMask), diffuse, highlight);
                        }
                    #endif
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clip);
                    LIGHT_LOOP_BEGIN(GetAdditionalLightsCount())
                        AddLight(s, GetAdditionalLight(lightIndex, i.world, shadowMask), diffuse, highlight);
                    LIGHT_LOOP_END
                #endif

                half3 indirect = min(SampleSH(s.normal), .4);
                half3 lighting = saturate(diffuse + indirect * .6 + .26);
                half3 result = baseColor.rgb * lighting + highlight;
                #if defined(_FINISH_FACE)
                    half3 shadeColor = lerp(baseColor.rgb * .62, SkinInShadow(baseColor.rgb), .46);
                    result = lerp(shadeColor, baseColor.rgb, lighting) + highlight;
                #elif defined(_FINISH_IRIS)
                    half2 matcapUV = TransformWorldToViewDir(s.normal).xy * .5 + .5;
                    half4 reflection = SAMPLE_TEXTURE2D(_IrisMatcap, sampler_IrisMatcap, matcapUV);
                    result = baseColor.rgb * lerp(.72, 1, lighting) + reflection.rgb * reflection.a;
                #endif
                return half4(MixFog(result, i.fog), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
