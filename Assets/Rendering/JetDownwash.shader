Shader "Kiva/Jet Downwash"
{
    Properties { _Opacity ("Opacity", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Opacity;
            struct Varyings { float4 position : SV_POSITION; float2 plane : TEXCOORD0; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.plane = v.texcoord.xy * 2 - 1;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float angle = atan2(i.plane.y, i.plane.x);
                float drift = sin(3 * angle + .6) + .54 * sin(7 * angle - 1.3);
                float radius = length(i.plane) - .055 * drift;
                float cloud = smoothstep(.33, .69, radius) * (1 - smoothstep(.72, .91, radius));
                float wisps = smoothstep(-.8, 1.15, sin(5 * angle + 8 * radius) + .65 * drift);
                float3 ink = lerp(float3(.29,.31,.32), float3(.83,.86,.85), smoothstep(.5,.84,radius));
                return half4(ink, cloud * wisps * _Opacity * .58);
            }
            ENDCG
        }
    }
}
