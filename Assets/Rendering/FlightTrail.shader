Shader "Hidden/Kiva/Flight Trail"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        // Camera-space travel weighted by speed, followed by the integrated animation phase.
        float4 _FlightDirection;
        ENDHLSL
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 center = uv - .5;
                float edge = smoothstep(.48, .98, 2 * max(abs(center.x), abs(center.y)));
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (edge == 0) return scene;

                float2 lateral = _FlightDirection.xy * float2(_ScreenParams.y / _ScreenParams.x, 1);
                lateral.y *= _ProjectionParams.x;
                #if UNITY_UV_STARTS_AT_TOP
                    lateral.y = -lateral.y;
                #endif
                float2 smear = edge * (.045 * center * _FlightDirection.z - .027 * lateral);
                half3 sum = 9 * scene.rgb;
                [unroll] for (int i = 1; i <= 8; i++)
                {
                    float2 tap = uv + smear * (i / 8.0);
                    sum += (9 - i) * SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, tap).rgb;
                }
                return half4(sum / 45.0h, scene.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Speed lines"
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LineVertex
            #pragma fragment LineFragment

            struct LineVaryings
            {
                float4 position : SV_POSITION;
                float2 ndc : TEXCOORD0;
                float2 stroke : TEXCOORD1;
                float2 widthOpacity : TEXCOORD2;
            };

            float Hash(float value)
            {
                float h = frac(value * .1031);
                h *= h + 33.33;
                return frac(h * (h + h));
            }

            LineVaryings LineVertex(uint vertex : SV_VertexID)
            {
                uint slot = vertex / 6;
                uint corner = vertex % 6;
                float phase = _FlightDirection.w + frac(slot * .618034);
                float age = frac(phase);
                // Change the seed only between strokes, while their opacity is zero.
                float seed = slot * 23 + fmod(floor(phase), 256.0) * 17;
                float jitter = Hash(seed + 1);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                // Golden-angle spacing distributes even the first few slots around the rim.
                float angle = TWO_PI * frac(slot * .381966 + .047 * (jitter - .5));
                float2 rim = float2(cos(angle), sin(angle));
                rim /= max(abs(rim.x), abs(rim.y));
                float2 anchor = rim * float2(aspect, 1) * lerp(.76, .93, Hash(seed + 3));

                float strength = saturate(length(_FlightDirection.xyz));
                float3 direction = _FlightDirection.xyz / max(strength, .0001);
                float2 flow = anchor * direction.z - direction.xy * abs(UNITY_MATRIX_P._m11);
                float motion = length(flow);
                float2 tangent = flow / max(motion, .0001);
                float2 side = float2(-tangent.y, tangent.x);
                float2 center = anchor + flow * ((age - .5) * lerp(.28, .54, Hash(seed + 5)));
                float halfLength = lerp(.032, .18, strength * strength) * lerp(.70, 1.28, jitter) * min(motion, 1.45);
                float halfWidth = lerp(.0021, .0039, Hash(seed + 7)) * lerp(.75, 1, strength);
                float pad = halfWidth + 2 / _ScreenParams.y;
                float end = (corner == 1 || corner == 2 || corner == 4) ? 1 : -1;
                float across = (corner == 2 || corner == 4 || corner == 5) ? 1 : -1;
                float2 cornerPosition = center + tangent * (end * halfLength) + side * (across * pad);

                float onset = .8 * frac(slot * .414214);
                float density = smoothstep(onset, onset + .16, strength);
                float lifetime = smoothstep(.03, .20, age) * (1 - smoothstep(.64, .95, age));
                LineVaryings o;
                o.ndc = cornerPosition / float2(aspect, 1);
                o.position = float4(o.ndc, UNITY_NEAR_CLIP_VALUE, 1);
                o.position.y *= _ProjectionParams.x;
                o.stroke = float2(end, across * pad);
                o.widthOpacity = float2(halfWidth, .64 * strength * density * lifetime);
                return o;
            }

            half4 LineFragment(LineVaryings i) : SV_Target
            {
                float taper = saturate(1 - i.stroke.x * i.stroke.x);
                float distance = i.widthOpacity.x * taper - abs(i.stroke.y);
                float coverage = saturate(distance / max(fwidth(i.stroke.y), .00001) + .5);
                float edge = smoothstep(.50, .77, max(abs(i.ndc.x), abs(i.ndc.y)));
                return half4(.84h, .91h, 1.0h, coverage * edge * i.widthOpacity.y);
            }
            ENDHLSL
        }
    }
}
