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
        [HideInInspector] _ZTest("Depth comparison", Float) = 4
        [HideInInspector] _IrisStencil("Iris stencil reference", Float) = 0
        [HideInInspector] _IrisWriteMask("Iris stencil write mask", Float) = 0
        [Toggle(_CLOTH_SHADOW_LUT)] _ClothShadowLut("Use cloth shadow LUT", Float) = 0
        [Toggle(_CLOTH_CLEARCOAT)] _ClearCoat("Coated transparent cloth", Float) = 0
        _ClearCoatMask("Coating coverage", 2D) = "black" {}
        _ClearCoatSmoothness("Coating smoothness", Range(0,1)) = 1
        _ClearCoatMetallic("Coating metallic", Range(0,1)) = 0
        _ClearCoatColor("Coating tint", Color) = (1,1,1,1)
        [Toggle(_EYE_ATLAS_LIGHTING)] _EyeAtlasLighting("Separate iris and highlight atlas regions", Float) = 0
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
        TEXTURE2D(_ClearCoatMask);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _LineMap_ST;
            half4 _BaseColor, _MatcapColor, _EyeScatteringColor, _EyeHighLightColor, _EmissionColor;
            half _EmissionBrightness, _ShadowColorBrightness, _ShadowColorSaturation, _Smoothness;
            half _LineAmount, _LineIntensity, _OutlineWidth, _OutlineColorBrightness, _OutlineColorSaturation;
            half _AnisotropyValue, _AnisotropyValue2, _AnisotropyRange2, _AnisotropyIntensity;
            half4 _AnisotropyColor2;
            half _Transparent, _Cutoff, _Cull;
            half4 _ClearCoatColor;
            half _ClearCoatSmoothness, _ClearCoatMetallic;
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
            Cull [_Cull] ZWrite [_ZWrite] ZTest [_ZTest]
            Stencil { Ref [_IrisStencil] WriteMask [_IrisWriteMask] Comp Always Pass Replace }
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _PART_SKIN _PART_FACE _PART_HAIR _PART_EYE _PART_CLOTH
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _CLOTH_SHADOW_LUT
            #pragma shader_feature_local_fragment _CLOTH_CLEARCOAT
            #pragma shader_feature_local_fragment _EYE_ATLAS_LIGHTING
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
            struct CharacterSurface
            {
                half4 base, mask;
                half3 normal, view, shadow;
                #if defined(_PART_FACE)
                    half2 faceSdf;
                    half faceCoverage, faceHighlight;
                #elif defined(_PART_EYE)
                    half4 eyeReflection;
                    half iris;
                #elif defined(_PART_HAIR)
                    half3 hairNormal, bitangent;
                    half strandFactor;
                #elif defined(_PART_CLOTH)
                    half3 reflection, emission;
                    #if defined(_CLOTH_CLEARCOAT)
                        half coat;
                        half3 coatReflection;
                    #endif
                #endif
            };

            // Sample the material on the whole pixel quad before entering the clustered light loop.
            CharacterSurface ReadSurface(Varyings i, half4 base, half3 n, half3 v, bool studio)
            {
                CharacterSurface s=(CharacterSurface)0;
                s.base=base;
                s.mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_BaseMap,i.uv);
                s.normal=n;
                s.view=v;
                half3 dark=AdjustSaturation(base.rgb,_ShadowColorSaturation)*_ShadowColorBrightness;
                if(studio) dark/=max(.01,_OverviewEnvironment.y);
                #if defined(_PART_EYE)
                    half3 normalVS=TransformWorldToViewDir(n);
                    // Recover the corneal dome from the planar iris UVs.
                    half2 disc=i.uv*2-1;
                    half3 dome=normalize(half3(disc,sqrt(saturate(1-dot(disc,disc)))));
                    half2 capUV=saturate(half2(.5,.32)+half2(dome.x,-dome.y)*.5+normalVS.xy*.12);
                    s.eyeReflection=SAMPLE_TEXTURE2D(_MatcapTex,sampler_DiffRampMap,capUV);
                    half2 atlas=frac(i.uv)*2-1;
                    s.iris=1-step(1,dot(atlas,atlas));
                #elif defined(_PART_HAIR)
                    half2 split=SAMPLE_TEXTURE2D(_SplitNormalMap,sampler_BaseMap,i.uv).rg*2-1;
                    s.bitangent=normalize(i.bitangent);
                    s.hairNormal=normalize(n+normalize(i.tangent)*split.x+s.bitangent*split.y);
                    float2 strandUV=float2(i.uv.x*_LineAmount,i.uv.y)*_LineMap_ST.xy+_LineMap_ST.zw;
                    half strands=SAMPLE_TEXTURE2D(_LineMap,sampler_LinearRepeat,strandUV).r;
                    half brow=SAMPLE_TEXTURE2D(_HairBrowMask,sampler_BaseMap,i.uv).r;
                    s.strandFactor=(1-strands*_LineIntensity)*(1-.2*brow);
                    s.shadow=dark*.35;
                #elif defined(_PART_CLOTH)
                    #if defined(_CLOTH_SHADOW_LUT)
                        s.shadow=SkinShadow(base.rgb);
                    #else
                        s.shadow=dark*.46;
                    #endif
                    half3 reflected=reflect(-v,n);
                    if(studio) reflected=mul((float3x3)_OverviewWorldToModel,reflected);
                    s.reflection=SAMPLE_TEXTURECUBE_LOD(_CharacterReflection,sampler_CharacterReflection,reflected,7*(1-s.mask.a)).rgb;
                    #if defined(_CLOTH_CLEARCOAT)
                        s.coat=SAMPLE_TEXTURE2D(_ClearCoatMask,sampler_BaseMap,i.uv).r;
                        s.coatReflection=SAMPLE_TEXTURECUBE_LOD(_CharacterReflection,sampler_CharacterReflection,reflected,7*(1-_ClearCoatSmoothness)).rgb;
                    #endif
                    s.emission=SAMPLE_TEXTURE2D(_EmissionMap,sampler_BaseMap,i.uv).rgb*_EmissionColor.rgb*_EmissionBrightness;
                #else
                    s.shadow=lerp(dark,SkinShadow(base.rgb),.65);
                    #if defined(_PART_FACE)
                        s.faceSdf.x=SAMPLE_TEXTURE2D(_SDFLightmap,sampler_BaseMap,i.uv).r;
                        s.faceSdf.y=SAMPLE_TEXTURE2D(_SDFLightmap,sampler_BaseMap,float2(1-i.uv.x,i.uv.y)).r;
                        s.faceCoverage=1-SAMPLE_TEXTURE2D(_SDFMask,sampler_BaseMap,i.uv).r;
                        s.faceHighlight=SAMPLE_TEXTURE2D(_HighlightMap,sampler_BaseMap,i.uv).r;
                    #endif
                #endif
                return s;
            }

            // Only the single-level light ramps are indexed per light.
            half3 ShadeCharacter(CharacterSurface s, half3 l, half3 key, half3 env, half3 fill,
                half3 specLight, half3 rimLight, bool studio)
            {
                half4 base=s.base, mask=s.mask;
                half3 n=s.normal, v=s.view;
                half3 shadeTint=studio?_OverviewShadow.rgb:half3(.87,.90,1);
                half facing=dot(n,l);
                half ndl=saturate(facing*.5+.5+(studio?_OverviewEnvironment.z:0));
                half3 h=SafeNormalize(v+l);
                #if defined(_PART_HAIR) || defined(_PART_CLOTH)
                    ndl*=mask.b;
                #endif
                #if defined(_PART_FACE)
                    half2 direction=normalize(half2(dot(l,_EmberHeadRight.xyz),dot(l,_EmberHeadForward.xyz))+half2(.0001,0));
                    half sdf=direction.x<0?s.faceSdf.y:s.faceSdf.x;
                    ndl=lerp(ndl,smoothstep(sdf-.03,sdf+.03,direction.y*.5+.5),s.faceCoverage);
                #endif
                half4 ramp=SAMPLE_TEXTURE2D_LOD(_DiffRampMap,sampler_DiffRampMap,float2(ndl,.5),0);
                half3 result;
                #if defined(_PART_EYE)
                    half4 cap=s.eyeReflection;
                    #if defined(_EYE_ATLAS_LIGHTING)
                        // The source eye shader reserves the area outside the central UV disc for glints.
                        half iris=s.iris;
                        half3 pigment=base.rgb*lerp(1,_EyeScatteringColor.rgb,base.a);
                        half3 reflection=cap.rgb*_MatcapColor.a+cap.a*_MatcapColor.rgb;
                        result=pigment*lerp(_EyeHighLightColor.rgb,lerp(.65,1.08,ramp.a),iris)+iris*reflection*ndl;
                    #else
                        half3 glint=_EyeHighLightColor.rgb*smoothstep(.72,1,Luminance(base.rgb));
                        result=base.rgb*lerp(.65,1.08,ramp.a)+base.a*_EyeScatteringColor.rgb*sqrt(saturate(base.rgb))+
                            (cap.rgb+cap.a)*_MatcapColor.rgb*_MatcapColor.a+glint;
                    #endif
                    if (!studio) result*=env+key*lerp(.35,1,ndl);
                #elif defined(_PART_HAIR)
                    half3 hn=s.hairNormal, bitangent=s.bitangent;
                    half along=dot(normalize(bitangent+hn*(_AnisotropyValue*2-1)),h);
                    half along2=dot(normalize(bitangent+hn*(_AnisotropyValue2*2-1)),h);
                    half belt=pow(saturate(1-along*along),24)*saturate(dot(hn,l));
                    half belt2=pow(saturate(1-along2*along2),lerp(64,8,_AnisotropyRange2))*saturate(dot(hn,l));
                    half3 shine=SAMPLE_TEXTURE2D_LOD(_SpecRampMap,sampler_DiffRampMap,half2(belt,mask.a),0).rgb;
                    half3 hairSpec=(shine*belt*key*_AnisotropyColor2.rgb+base.rgb*belt2*(studio?half3(1,1,1):key))*_AnisotropyIntensity;
                    result=lerp(s.shadow*shadeTint,base.rgb,ramp.rgb)*key+
                        base.rgb*(env*.32+fill*.24)+(hairSpec*.64+specLight*base.rgb)*mask.g*s.strandFactor+rimLight*.06;
                #elif defined(_PART_CLOTH)
                    half metal=mask.r, gloss=mask.a;
                    half3 diffuse=lerp(s.shadow*shadeTint,base.rgb,ramp.rgb);
                    half opacity=base.a;
                    BRDFData brdf;
                    InitializeBRDFData(base.rgb,metal,0,gloss,opacity,brdf);
                    half spec=DirectBRDFSpecular(brdf,n,l,v)*saturate(facing);
                    half3 specColor=SAMPLE_TEXTURE2D_LOD(_SpecRampMap,sampler_DiffRampMap,half2(saturate(dot(n,h)),gloss),0).rgb;
                    half3 f0=lerp(.04,base.rgb,metal);
                    half fresnel=pow(1-saturate(dot(n,v)),5);
                    result=diffuse*(key+.25*env+fill*.35)*(1-metal)+
                        (s.reflection*env*(studio?_OverviewEnvironment.w:1)+specColor*spec*key+specLight+rimLight)*mask.g*lerp(f0,1,fresnel);
                    #if defined(_CLOTH_CLEARCOAT)
                        BRDFData coatBRDF;
                        InitializeBRDFDataClearCoat(s.coat,_ClearCoatSmoothness,brdf,coatBRDF);
                        half3 coatF0=lerp(kDielectricSpec.rgb,_ClearCoatColor.rgb,_ClearCoatMetallic);
                        half3 coatFresnel=lerp(coatF0,1,fresnel);
                        half coatSpec=DirectBRDFSpecular(coatBRDF,n,l,v)*saturate(facing);
                        // The native transparent cloth uses premultiplied blending. Its surface
                        // reflects light even where the fabric underneath is translucent.
                        result=result*base.a*(1-s.coat*coatFresnel)+s.coat*
                            (coatF0*coatSpec*key+coatFresnel*s.coatReflection*env*(studio?_OverviewEnvironment.w:1));
                    #endif
                #else
                    if(studio){key*=_OverviewSkinColor.rgb; shadeTint=_OverviewSkinShadow.rgb;}
                    half3 shade=s.shadow*shadeTint;
                    result=lerp(shade,base.rgb,ramp.rgb)*key+base.rgb*(env*.9+fill*.16);
                    #if defined(_PART_FACE)
                        result+=s.faceHighlight*pow(saturate(dot(n,h)),16)*.2*(studio?half3(1,1,1):key);
                    #endif
                #endif
                return result;
            }

            half3 ShadeLocalLight(CharacterSurface s, Light light, inout half directLevel)
            {
                half3 radiance=light.color*min(light.distanceAttenuation,1)*light.shadowAttenuation;
                if (!any(radiance>0)) return 0;
                directLevel+=Luminance(radiance);
                return ShadeCharacter(s,light.direction,radiance,0,0,0,0,false);
            }

            half4 Frag(Varyings i):SV_Target
            {
                half4 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(base.a-_Cutoff);
                #endif
                half3 n=normalize(i.normal), v=GetWorldSpaceNormalizeViewDir(i.world);
                #if !defined(_PART_EYE)
                    half3 tangent=normalize(i.tangent), bitangent=normalize(i.bitangent);
                    half3 bump=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BaseMap,i.uv));
                    n=normalize(tangent*bump.x+bitangent*bump.y+n*bump.z);
                #endif
                // Several double-sided armor panels on this rig expose their reverse side.
                if (_Cull==0 && dot(i.normal,v)<0) n=-n;
                CharacterSurface surface=ReadSurface(i,base,n,v,_OverviewKey.w>0);
                if (_OverviewKey.w>0)
                {
                    half3 fill=0, specLight=0, rimLight=0;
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

                    half3 portrait=ShadeCharacter(surface,_OverviewKey.xyz,_OverviewKey.www,
                        _OverviewEnvironment.xxx,fill,specLight,rimLight,true);
                    #if defined(_PART_CLOTH)
                        portrait+=surface.emission;
                    #endif
                    return half4(portrait,lerp(1,base.a,_Transparent));
                }

                float4 shadowCoord=TransformWorldToShadowCoord(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
                #endif
                const half4 shadowMask=half4(1,1,1,1);
                Light main=GetMainLight(shadowCoord,i.world,shadowMask);
                half3 key=main.color*main.distanceAttenuation*main.shadowAttenuation;
                // Keep skylight on backlit surfaces and retain its colour in the absence of a sun.
                half3 sky=max(0,SampleSH(half3(0,1,0)));
                half3 ambient=max(SampleSH(n),sky*.5);
                ambient=lerp(Luminance(ambient),ambient,.4);
                half directLevel=Luminance(key);
                half3 result=ShadeCharacter(surface,main.direction,key,ambient,0,0,0,false);
                #if defined(_ADDITIONAL_LIGHTS)
                    #if USE_CLUSTER_LIGHT_LOOP
                        [loop] for (uint lightIndex=0; lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS); ++lightIndex)
                        {
                            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                            result+=ShadeLocalLight(surface,GetAdditionalLight(lightIndex,i.world,shadowMask),directLevel);
                        }
                    #endif
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.world;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                    uint count=(uint)GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        result+=ShadeLocalLight(surface,GetAdditionalLight(lightIndex,i.world,shadowMask),directLevel);
                    LIGHT_LOOP_END
                #endif
                // Give the broad sky probe a direction for the character's authored face and hair ramps.
                // Its contribution falls away in direct light and vanishes in an unlit environment.
                half skyLevel=Luminance(sky);
                half skyFill=min(1,1.35*sqrt(skyLevel))*saturate(1-directLevel);
                if (skyFill>0)
                {
                    half3 up=half3(0,1,0);
                    half3 right=SafeNormalize(half3(UNITY_MATRIX_V[0].x,0,UNITY_MATRIX_V[0].z));
                    half3 skyDir=.53*up+.147*right+.835*cross(up,right);
                    half3 skyColor=lerp(1,sky/max(skyLevel,.0001),.25)*skyFill;
                    result+=ShadeCharacter(surface,skyDir,skyColor,0,0,0,0,false);
                }
                #if defined(_PART_CLOTH)
                    result+=surface.emission;
                #endif
                return half4(MixFog(result,i.fog),lerp(1,base.a,_Transparent));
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
