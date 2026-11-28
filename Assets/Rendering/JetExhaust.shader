Shader "Kiva/Jet Exhaust"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One One
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float distance = saturate(i.uv.y);
                float3 heat = lerp(float3(1.3, 1.8, 2.0), float3(.04, .42, 1.15), smoothstep(0, .45, distance));
                float rings = .84 + .16 * cos(distance * 27 - _Time.y * 21);
                return half4(heat * (1 - distance) * rings, 0);
            }
            ENDCG
        }
    }
}
