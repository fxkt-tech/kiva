Shader "Kiva/Endfield Character"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo and material mask", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [KeywordEnum(Skin, Face, Hair, Eye, Cloth)] _Part("Surface", Float) = 0
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _DiffRampMap("Diffuse ramp", 2D) = "white" {}
        _SpecRampMap("Specular ramp", 2D) = "white" {}
        _MetallicGlossMap("Metal, specular, shadow, smoothness", 2D) = "white" {}
        _SDFLightmap("Face distance field", 2D) = "white" {}
        _SDFMask("Face lighting masks", 2D) = "white" {}
        _HighlightMap("Face highlights", 2D) = "black" {}
        _ShadowLutTex("Skin shadow LUT", 2D) = "white" {}
        _SplitNormalMap("Hair highlight normal", 2D) = "gray" {}
        _LineMap("Hair strands", 2D) = "black" {}
        _HairBrowMask("Hair / brow mask", 2D) = "white" {}
        _MatcapTex("Eye reflection", 2D) = "black" {}
        [HDR] _MatcapColor("Reflection tint", Color) = (1,1,1,1)
        [HDR] _EyeScatteringColor("Iris scattering", Color) = (1,1,1,1)
        [HDR] _EyeHighLightColor("Eye glint", Color) = (1,1,1,1)
        _EmissionMap("Emission", 2D) = "black" {}
        [HDR] _EmissionColor("Emission tint", Color) = (0,0,0,1)
        _EmissionBrightness("Emission intensity", Float) = 0
        _CharacterReflection("Character environment", Cube) = "" {}
        _ShadowColorBrightness("Shadow brightness", Float) = 0.55
        _ShadowColorSaturation("Shadow saturation", Float) = 1
        _Smoothness("Smoothness", Range(0,1)) = 1
        _LineAmount("Strand frequency", Float) = 300
        _LineIntensity("Strand intensity", Float) = 0.35
        _AnisotropyValue("Primary lobe shift", Range(0,1)) = 0.555
        _AnisotropyValue2("Secondary lobe shift", Range(0,1)) = 0.575
        _AnisotropyRange2("Secondary lobe width", Range(0,1)) = 0.68
        _AnisotropyIntensity("Anisotropic intensity", Float) = 1.5
        _AnisotropyColor2("Secondary lobe tint", Color) = (0.52,0.30875,0.21125,1)
        _OutlineMask("Outline mask", 2D) = "white" {}
        _OutlineWidth("Outline width", Float) = 0
        _OutlineColorBrightness("Outline brightness", Float) = 0.5
        _OutlineColorSaturation("Outline saturation", Float) = 1.4
        _Cutoff("Cutout threshold", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [HideInInspector] _Transparent("Transparent", Float) = 0
        [HideInInspector] _SrcBlend("Source blend", Float) = 1
        [HideInInspector] _DstBlend("Destination blend", Float) = 0
        [HideInInspector] _ZWrite("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DiffRampMap); SAMPLER(sampler_DiffRampMap);
        TEXTURE2D(_ShadowLutTex); SAMPLER(sampler_ShadowLutTex);
        TEXTURE2D(_BumpMap); TEXTURE2D(_SpecRampMap); TEXTURE2D(_MetallicGlossMap);
        TEXTURE2D(_SDFLightmap); TEXTURE2D(_SDFMask); TEXTURE2D(_HighlightMap);
        TEXTURE2D(_SplitNormalMap); TEXTURE2D(_LineMap); TEXTURE2D(_HairBrowMask);
        TEXTURE2D(_MatcapTex); TEXTURE2D(_EmissionMap); TEXTURE2D(_OutlineMask);
        TEXTURECUBE(_CharacterReflection); SAMPLER(sampler_CharacterReflection);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _MatcapColor, _EyeScatteringColor, _EyeHighLightColor, _EmissionColor;
            half _EmissionBrightness, _ShadowColorBrightness, _ShadowColorSaturation, _Smoothness;
            half _LineAmount, _LineIntensity, _OutlineWidth, _OutlineColorBrightness, _OutlineColorSaturation;
            half _AnisotropyValue, _AnisotropyValue2, _AnisotropyRange2, _AnisotropyIntensity;
            half4 _AnisotropyColor2;
            half _Transparent, _Cutoff, _Cull;
        CBUFFER_END
        float4 _EmberHeadForward, _EmberHeadRight;
        float4 _OverviewKey, _OverviewSkinColor, _OverviewShadow, _OverviewSkinShadow, _OverviewEnvironment;
        // Per-renderer values, set only on the preview instance. Positions use model space.
        float4x4 _OverviewWorldToModel;
        float4 _OverviewLights[10], _OverviewColors[10], _OverviewLightAxes[10];
        int _OverviewLightCount;
        half3 AdjustSaturation(half3 rgb, half amount)
        {
            return max(0, lerp(Luminance(rgb), rgb, amount));
        }
        struct Attributes { float4 position:POSITION; float3 normal:NORMAL; float4 tangent:TANGENT; float2 uv:TEXCOORD0; };
        ENDHLSL
        Pass
        {
            Name "Character"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull] ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _PART_SKIN _PART_FACE _PART_HAIR _PART_EYE _PART_CLOTH
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            struct Varyings
            {
                float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1;
                half3 tangent:TEXCOORD2; half3 bitangent:TEXCOORD3; float2 uv:TEXCOORD4; half fog:TEXCOORD5;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                VertexNormalInputs n = GetVertexNormalInputs(v.normal,v.tangent);
                o.normal=n.normalWS; o.tangent=n.tangentWS; o.bitangent=n.bitangentWS;
                o.uv=TRANSFORM_TEX(v.uv,_BaseMap); o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half3 SkinShadow(half3 color)
            {
                float3 p=saturate(LinearToSRGB(color))*31;
                float2 uv=(p.rg+.5)/float2(1024,32)+float2(floor(p.b)/32,0);
                float2 next=min(uv+float2(1./32,0),float2(1,1));
                return lerp(SAMPLE_TEXTURE2D(_ShadowLutTex,sampler_ShadowLutTex,uv).rgb,
                    SAMPLE_TEXTURE2D(_ShadowLutTex,sampler_ShadowLutTex,next).rgb,frac(p.b));
            }
            half4 Frag(Varyings i):SV_Target
            {
                half4 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(base.a-_Cutoff);
                #endif
                half3 n=normalize(i.normal), v=GetWorldSpaceNormalizeViewDir(i.world);
                half3 tangent=normalize(i.tangent), bitangent=normalize(i.bitangent);
                #if !defined(_PART_EYE)
                    half3 bump=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BaseMap,i.uv));
                    n=normalize(tangent*bump.x+bitangent*bump.y+n*bump.z);
                #endif
                // Several double-sided armor panels on this rig expose their reverse side.
                if (_Cull==0 && dot(i.normal,v)<0) n=-n;
                bool studio=_OverviewKey.w>0;
                float4 shadowCoord=TransformWorldToShadowCoord(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
                #endif
                const half4 shadowMask=half4(1,1,1,1);
                Light main=GetMainLight(shadowCoord,i.world,shadowMask);
                half3 l=studio?_OverviewKey.xyz:main.direction;
                half3 key=studio?_OverviewKey.www:main.color;
                half visibility=studio?1:main.shadowAttenuation;
                half3 shadeTint=studio?_OverviewShadow.rgb:half3(.87,.90,1);
                half3 fill=0, specLight=0, rimLight=0;
                if (studio)
                {
                    float3 p=mul(_OverviewWorldToModel,float4(i.world,1)).xyz;
                    half3 localN=normalize(mul((float3x3)_OverviewWorldToModel,n));
                    half3 localV=normalize(mul((float3x3)_OverviewWorldToModel,v));
                    for(int j=0;j<_OverviewLightCount;j++)
                    {
                        float3 delta=_OverviewLights[j].xyz-p;
                        float d2=max(dot(delta,delta),.00001);
                        half3 dir=delta*rsqrt(d2);
                        half a=saturate(1-d2*_OverviewLights[j].w);
                        half4 lamp=_OverviewColors[j];
                        half3 power=lamp.rgb*(a*a);
                        if(lamp.w==1) specLight+=power*pow(saturate(dot(localN,SafeNormalize(localV+dir))),24);
                        else if(lamp.w==2) rimLight+=power*pow(1-saturate(dot(n,v)),3)*saturate(dot(localN,dir));
                        else
                        {
                            if(lamp.w==3) power*=smoothstep(_OverviewLightAxes[j].w,1,dot(_OverviewLightAxes[j].xyz,-dir));
                            fill+=power*saturate(dot(localN,dir));
                        }
                    }
                }
                #if defined(_ADDITIONAL_LIGHTS)
                else
                {
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.world;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                    LIGHT_LOOP_BEGIN(GetAdditionalLightsCount())
                        Light a=GetAdditionalLight(lightIndex,i.world,shadowMask);
                        half3 power=a.color*min(a.distanceAttenuation,2)*a.shadowAttenuation;
                        fill+=power*saturate(dot(n,a.direction));
                        specLight+=power*pow(saturate(dot(n,SafeNormalize(a.direction+v))),32);
                    LIGHT_LOOP_END
                }
                #endif
                half facing=dot(n,l);
                half ndl=saturate(facing*.5+.5+(studio?_OverviewEnvironment.z:0));
                half3 h=SafeNormalize(v+l);
                half env=studio?_OverviewEnvironment.x:saturate(Luminance(SampleSH(n)));
                half4 mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_BaseMap,i.uv);
                #if defined(_PART_HAIR) || defined(_PART_CLOTH)
                    ndl*=mask.b;
                #endif
                #if defined(_PART_FACE)
                    half2 direction=normalize(half2(dot(l,_EmberHeadRight.xyz),dot(l,_EmberHeadForward.xyz))+half2(.0001,0));
                    float2 uv=float2(direction.x<0?1-i.uv.x:i.uv.x,i.uv.y);
                    half sdf=SAMPLE_TEXTURE2D(_SDFLightmap,sampler_BaseMap,uv).r;
                    half coverage=1-SAMPLE_TEXTURE2D(_SDFMask,sampler_BaseMap,i.uv).r;
                    ndl=lerp(ndl,smoothstep(sdf-.03,sdf+.03,direction.y*.5+.5),coverage);
                #endif
                half4 ramp=SAMPLE_TEXTURE2D(_DiffRampMap,sampler_DiffRampMap,float2(ndl,.5));
                half3 dark=AdjustSaturation(base.rgb,_ShadowColorSaturation)*_ShadowColorBrightness;
                if(studio) dark/=max(.01,_OverviewEnvironment.y);
                half3 result;
                #if defined(_PART_EYE)
                    half3 normalVS=TransformWorldToViewDir(n);
                    // The imported rig has planar irises. Recover the corneal dome from the iris disc UV.
                    half2 disc=i.uv*2-1;
                    half3 dome=normalize(half3(disc,sqrt(saturate(1-dot(disc,disc)))));
                    half2 capUV=saturate(half2(.5,.32)+half2(dome.x,-dome.y)*.5+normalVS.xy*.12);
                    half4 cap=SAMPLE_TEXTURE2D(_MatcapTex,sampler_DiffRampMap,capUV);
                    half3 glint=_EyeHighLightColor.rgb*smoothstep(.72,1,Luminance(base.rgb));
                    result=base.rgb*lerp(.65,1.08,ramp.a)+base.a*_EyeScatteringColor.rgb*sqrt(saturate(base.rgb))+
                        (cap.rgb+cap.a)*_MatcapColor.rgb*_MatcapColor.a+glint;
                #elif defined(_PART_HAIR)
                    half2 split=SAMPLE_TEXTURE2D(_SplitNormalMap,sampler_BaseMap,i.uv).rg*2-1;
                    half3 hn=normalize(n+tangent*split.x+bitangent*split.y);
                    half along=dot(normalize(bitangent+hn*(_AnisotropyValue*2-1)),h);
                    half along2=dot(normalize(bitangent+hn*(_AnisotropyValue2*2-1)),h);
                    half belt=pow(saturate(1-along*along),24)*saturate(dot(hn,l));
                    half belt2=pow(saturate(1-along2*along2),lerp(64,8,_AnisotropyRange2))*saturate(dot(hn,l));
                    half strands=SAMPLE_TEXTURE2D(_LineMap,sampler_LinearRepeat,float2(i.uv.x*_LineAmount,i.uv.y)).r;
                    half brow=SAMPLE_TEXTURE2D(_HairBrowMask,sampler_BaseMap,i.uv).r;
                    half3 shine=SAMPLE_TEXTURE2D(_SpecRampMap,sampler_DiffRampMap,half2(belt,mask.a)).rgb;
                    half3 hairSpec=(shine*belt*key*_AnisotropyColor2.rgb+base.rgb*belt2)*_AnisotropyIntensity;
                    result=lerp(dark*.35*shadeTint,base.rgb,ramp.rgb*visibility)*key+
                        base.rgb*(env*.32+fill*.24)+(hairSpec*.64+specLight*base.rgb)*mask.g*(1-strands*_LineIntensity)*(1-.2*brow)+rimLight*.06;
                #elif defined(_PART_CLOTH)
                    half metal=mask.r, gloss=mask.a;
                    half3 diffuse=lerp(dark*.46*shadeTint,base.rgb,ramp.rgb*visibility);
                    half opacity=base.a;
                    BRDFData brdf;
                    InitializeBRDFData(base.rgb,metal,0,gloss,opacity,brdf);
                    half spec=DirectBRDFSpecular(brdf,n,l,v)*saturate(facing)*visibility;
                    half3 specColor=SAMPLE_TEXTURE2D(_SpecRampMap,sampler_DiffRampMap,half2(saturate(dot(n,h)),gloss)).rgb;
                    half3 reflectDir=reflect(-v,n);
                    if(studio) reflectDir=mul((float3x3)_OverviewWorldToModel,reflectDir);
                    half3 reflected=SAMPLE_TEXTURECUBE_LOD(_CharacterReflection,sampler_CharacterReflection,reflectDir,7*(1-gloss)).rgb;
                    half3 f0=lerp(.04,base.rgb,metal);
                    half fresnel=pow(1-saturate(dot(n,v)),5);
                    result=diffuse*(key+.25*env+fill*.35)*(1-metal)+
                        (reflected*env*(studio?_OverviewEnvironment.w:1)+specColor*spec*key+specLight+rimLight)*mask.g*lerp(f0,1,fresnel);
                    result+=SAMPLE_TEXTURE2D(_EmissionMap,sampler_BaseMap,i.uv).rgb*_EmissionColor.rgb*_EmissionBrightness;
                #else
                    if(studio){key*=_OverviewSkinColor.rgb; shadeTint=_OverviewSkinShadow.rgb;}
                    half3 shade=lerp(dark,SkinShadow(base.rgb),.65)*shadeTint;
                    result=lerp(shade,base.rgb,ramp.rgb*visibility)*key+base.rgb*(env*.9+fill*.16);
                    #if defined(_PART_FACE)
                        result+=SAMPLE_TEXTURE2D(_HighlightMap,sampler_BaseMap,i.uv).r*pow(saturate(dot(n,h)),16)*.2;
                    #endif
                #endif
                return half4(studio?result:MixFog(result,i.fog),lerp(1,base.a,_Transparent));
            }
            ENDHLSL
        }
        Pass
        {
            Name "CharacterOutline"
            Tags { "LightMode"="EndfieldCharacterOutline" }
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            struct OutlineVaryings { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; };
            OutlineVaryings OutlineVert(Attributes v)
            {
                OutlineVaryings o;
                o.uv=TRANSFORM_TEX(v.uv,_BaseMap);
                float mask=SAMPLE_TEXTURE2D_LOD(_OutlineMask,sampler_LinearRepeat,o.uv,0).r;
                o.clip=TransformObjectToHClip(v.position.xyz+v.normal*(_OutlineWidth*.0035*mask));
                return o;
            }
            half4 OutlineFrag(OutlineVaryings i):SV_Target
            {
                clip(_OutlineWidth-.001);
                half4 pixel=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                clip(pixel.a-_Cutoff);
                return half4(AdjustSaturation(pixel.rgb,_OutlineColorSaturation)*_OutlineColorBrightness*.35,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
