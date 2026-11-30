Shader "Hidden/Kiva/Character Overview Grade"
{
    Properties { _MainTex("Portrait",2D)="black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Bloom;
        float4 _MainTex_TexelSize, _Bloom_TexelSize, _Grade;
        float _Scatter;
        half3 Bright(float2 uv)
        {
            half4 p=tex2D(_MainTex,uv);
            half brightness=max(p.r,max(p.g,p.b));
            return p.rgb*(saturate((brightness-_Grade.z)/max(brightness,.001))*p.a);
        }
        float4 Extract(v2f_img i):SV_Target
        {
            float2 d=_MainTex_TexelSize.xy;
            return float4((Bright(i.uv+d)+Bright(i.uv-d)+Bright(i.uv+d*float2(1,-1))+Bright(i.uv+d*float2(-1,1)))*.25,1);
        }
        float4 Composite(v2f_img i):SV_Target
        {
            float4 p=tex2D(_MainTex,i.uv);
            float2 d=_Bloom_TexelSize.xy*(1+3*_Scatter);
            float3 glow=(tex2D(_Bloom,i.uv+d)+tex2D(_Bloom,i.uv-d)+
                tex2D(_Bloom,i.uv+d*float2(1,-1))+tex2D(_Bloom,i.uv+d*float2(-1,1))).rgb*.25;
            float3 rgb=p.rgb+glow*_Grade.w;
            float luminance=dot(rgb,float3(.2126,.7152,.0722));
            rgb=max(0,lerp(luminance,rgb,_Grade.x))*(1+_Grade.y*(1-smoothstep(0,.3,luminance)));
            // Roll bright channels into display range before compositing the UI.
            rgb=min(rgb,.8)+.2*(1-exp(-5*max(rgb-.8,0)));
            return float4(rgb,p.a);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Extract
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Composite
            ENDCG
        }
    }
}
