Shader "Kiva/UI/Lobby Portrait"
{
    Properties
    {
        [PerRendererData] _MainTex ("Lobby illustration", 2D) = "white" {}
        _Breath ("Breathing amplitude", Range(0, 2)) = 1
        _Breeze ("Hair sway amplitude", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Breath, _Breeze;
            // Rig coordinates are in pixels of the original painting, measured from its top left.
            static const float2 artSize = float2(1672, 941);

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 artPoint : TEXCOORD0;
                float4 motion : TEXCOORD1; // breath, head sway, breeze at roots and tips
                float blink : TEXCOORD2;
                fixed4 color : COLOR;
            };

            float Blink(float seconds)
            {
                return smoothstep(0, 0.085, seconds) * (1 - smoothstep(0.11, 0.265, seconds));
            }

            Varyings Vert(appdata_full input)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(input.vertex);
                o.artPoint = float2(input.texcoord.x, 1 - input.texcoord.y) * artSize;
                o.color = input.color;
                float t = _Time.y;
                o.motion.x = _Breath * (0.88 * sin(1.43*t) + 0.12 * sin(2.86*t));
                o.motion.y = _Breath * sin(0.81*t);
                o.motion.z = _Breeze * (0.74 * sin(1.54*t) + 0.26 * sin(2.62*t));
                o.motion.w = _Breeze * (0.74 * sin(1.54*t - 1.65) + 0.26 * sin(2.62*t - 1.9));
                float cycle = fmod(t, 12.4);
                o.blink = Blink(cycle - 2.1) + Blink(cycle - 6.85) + Blink(cycle - 10.6);
                return o;
            }

            float PinWeight(float2 p, float2 center, float2 radius)
            {
                float2 d = (p - center) / radius;
                return 1 - smoothstep(0.26, 1, dot(d, d));
            }

            float2 PortraitOffset(float2 p, float4 motion)
            {
                float head = PinWeight(p, float2(830, 208), float2(238, 306));
                float chest = PinWeight(p, float2(903, 510), float2(285, 255));
                // Pin the sparkler, fingers and wrist while the nearer shoulder rises.
                float freeShoulder = smoothstep(636, 724, p.x);
                float2 offset = max(0.72 * head, chest) * freeShoulder * motion.x * float2(-1.4, -5.8);
                offset += head * freeShoulder * motion.y * float2(2.2, 0.55);

                // Bend the long locks progressively, with the ends following the roots out of phase.
                float reach = smoothstep(898, 1512, p.x);
                float top = lerp(115, 181, reach);
                float bottom = lerp(814, 586, reach);
                float hair = reach * smoothstep(top, top + 90, p.y) * (1 - smoothstep(bottom - 72, bottom, p.y));
                hair *= 1 - smoothstep(1590, 1672, p.x);
                float strand = saturate(0.75 * reach + (p.y - 270) / 920);
                float wind = lerp(motion.z, motion.w, strand);
                offset += hair * float2(9 * wind, 16 * wind + 3 * motion.z);
                return offset;
            }

            float2 ArtUV(float2 p)
            {
                return float2(p.x / artSize.x, 1 - p.y / artSize.y);
            }

            // Each cubic traces both painted lids: x is the upper lash, y the lower rim.
            float2 LidCurves(float x, float2 a, float2 b, float2 c, float2 d)
            {
                float s = 1 - x;
                return s*s*s*a + 3*s*x*(s*b + x*c) + x*x*x*d;
            }

            fixed4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.artPoint - PortraitOffset(i.artPoint, i.motion);
                fixed4 color = tex2D(_MainTex, ArtUV(p));
                if (i.blink > 0 && p.y > 185 && p.y < 268 &&
                    ((p.x > 741 && p.x < 783) || (p.x > 826 && p.x < 887)))
                {
                    float2 lids;
                    if (p.x < 783)
                        lids = LidCurves((p.x - 741) / 42, float2(261.7,261.7), float2(237.6,271),
                                         float2(237.3,251), float2(242.2,242.2));
                    else
                        lids = LidCurves((p.x - 826) / 61, float2(221.6,221.6), float2(189.5,220),
                                         float2(217.5,228), float2(207.4,207.4));

                    // Slide the original lash over the iris. Skin above it stretches to meet it.
                    float travel = i.blink * max(0, lids.y - lids.x);
                    float edge = lids.x + travel;
                    // Keep a nine-pixel band of lashes rigid as the skin unfolds above it.
                    float stretch = saturate((p.y - lids.x + 19) / (travel + 10));
                    float coverage = 1 - smoothstep(edge - 0.7, edge + 0.7, p.y);
                    float2 lidPoint = p - float2(0, travel * stretch);
                    color = lerp(color, tex2D(_MainTex, ArtUV(lidPoint)), coverage);
                }
                return color * i.color;
            }
            ENDCG
        }
    }
}
