Shader "Kiva/UI/Settings Symbols"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Stencil
        {
            Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp]
            ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]
        }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            float4 _ClipRect;
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 localPosition : TEXCOORD1;
                fixed4 color : COLOR;
            };
            Varyings Vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.localPosition = v.vertex.xy;
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }

            float Box(float2 p, float2 center, float2 halfSize)
            {
                float2 q = abs(p - center) - halfSize;
                return length(max(q, 0)) + min(max(q.x, q.y), 0);
            }
            float Stroke(float2 p, float2 a, float2 b, float radius)
            {
                float2 ab = b - a;
                return length(p - a - ab * saturate(dot(p-a, ab) / dot(ab, ab))) - radius;
            }
            float Edge(float2 p, float2 a, float2 b)
            {
                float2 v = normalize(b - a);
                return dot(p - a, float2(v.y, -v.x));
            }
            float Triangle(float2 p, float2 a, float2 b, float2 c)
            {
                return max(Edge(p,a,b), max(Edge(p,b,c), Edge(p,c,a)));
            }

            // Icon coordinates run from 0 to 32, with the origin in the top left.
            // The tile order matches SettingsGraphic.Part.
            float IconDistance(int part, float2 p)
            {
                if (part == 3) // monitor
                {
                    float frame = max(Box(p, float2(16,13), float2(14,10)), -Box(p, float2(16,12), float2(11.5,6.5)));
                    return min(frame, min(Box(p,float2(16,24),float2(2,3)), Box(p,float2(16,28),float2(7,1.3))));
                }
                if (part == 4) // speaker with two wave fronts
                {
                    float horn = max(Box(p,float2(10,16),float2(7,11)), abs(p.y-16) - (.75*p.x - 1));
                    float body = min(horn, Box(p,float2(5.5,16),float2(3.5,4)));
                    float r = length(p - float2(13,16));
                    float waves = min(abs(r-10), abs(r-15)) - 1.35;
                    return min(body, max(waves, abs(p.y-16) - .75*(p.x-13)));
                }
                if (part == 5) // three adjustment sliders
                {
                    float d = 32;
                    [unroll] for (int i=0; i<3; i++)
                    {
                        float y = 6 + i*10;
                        float rail = Box(p, float2(16,y), float2(14,1.3));
                        float knob = Box(p, float2(i==1 ? 21 : 10,y), float2(2.6,3.4));
                        d = min(d, min(rail,knob));
                    }
                    return d;
                }
                if (part == 6) // interface panels
                    return min(min(Box(p,float2(16,6.5),float2(13,2.5)), Box(p,float2(7,20),float2(4,8))),
                               min(Box(p,float2(21.5,15.5),float2(7.5,3.5)), Box(p,float2(21.5,25),float2(7.5,3))));
                if (part == 7) // close
                    return min(Stroke(p,float2(6,6),float2(26,26),2.1), Stroke(p,float2(26,6),float2(6,26),2.1));
                if (part == 8) // reset
                {
                    float arc = abs(length(p-float2(16,16))-10.5) - 2.8;
                    arc = max(arc, min(p.x-16, 15-p.y));
                    return min(arc, Triangle(p,float2(15,0.6),float2(26,5.5),float2(15,12)));
                }
                if (part == 9) // dropdown
                    return Triangle(p,float2(3,10),float2(29,10),float2(16,24));
                if (part == 12) // arrow leaving a doorway
                {
                    float jamb = min(Box(p,float2(26,16),float2(2,12)),
                                     min(Box(p,float2(21,5),float2(7,1.5)),Box(p,float2(21,27),float2(7,1.5))));
                    float arrow = min(Box(p,float2(15,16),float2(7,2)),Triangle(p,float2(3,16),float2(12,8),float2(12,24)));
                    return min(jamb, arrow);
                }
                if (part == 13) // resume
                    return Triangle(p,float2(8,4),float2(27,16),float2(8,28));
                if (part == 14) // power: open circular arc and vertical stroke
                {
                    float2 q = float2(abs(p.x-16), p.y-17);
                    const float2 tip = float2(.6, -.8);
                    float arc = dot(q, float2(-tip.y, tip.x)) < 0
                        ? length(q - 11*tip) : abs(length(q) - 11);
                    return min(arc - 2, Stroke(p,float2(16,3.5),float2(16,15),2));
                }
                // Double slash in the page header
                float x = p.x + (p.y-16) * .47;
                return min(Box(float2(x,p.y),float2(10,16),float2(3.5,9)),
                           Box(float2(x,p.y),float2(21,16),float2(3.5,9)));
            }

            fixed4 Frag(Varyings i) : SV_Target
            {
                // Keep the neighboring samples used by screen derivatives inside the same tile
                // at both edges of the quad, including at fractional canvas positions.
                int part = (int)floor((i.uv.x + .5) * .5);
                float2 uv = float2(i.uv.x - part * 2, i.uv.y);
                float2 pixel = max(fwidth(i.uv), .00001);
                float coverage;
                fixed4 c = i.color;
                if (part == 23) // A soft edge shade keeps white controls legible across screen formats.
                {
                    float side = smoothstep(.16, .52, abs(uv.x - .5));
                    coverage = side * (.52 * (1-smoothstep(0,.27,uv.y)) + .44 * smoothstep(.72,1,uv.y));
                }
                else if (part == 24) // Flat action plate with a single lower-right chamfer.
                {
                    float2 fromCorner = (1 - uv) / pixel;
                    float cut = .15 / pixel.y;
                    coverage = saturate(.5 + (fromCorner.x + fromCorner.y - cut) * .707107);
                }
                else if (part == 26) // Right-facing chevron with flat terminals and a mitered tip.
                {
                    float2 p = uv * float2(14, 20);
                    float spine = 11.6 - .8 * abs(p.y - 10);
                    float edge = abs(p.x - spine) - 2.2;
                    coverage = saturate(.5 - edge / max(fwidth(edge), .001));
                }
                else if (part == 25)
                {
                    float2 extent = .5 / pixel;
                    float radius = extent.y * .24;
                    float2 q = abs((2*uv-1)*extent) - (extent-radius);
                    float edge = length(max(q,0)) + min(max(q.x,q.y),0) - radius;
                    float unit = 1 / max(fwidth(i.localPosition.y), .00001);
                    coverage = saturate(.5-edge) * saturate(edge + 1.65 * unit);
                }
                else if (part == 19) coverage = pow(saturate(1 - dot(2*uv-1, 2*uv-1)), 2);
                else if (part == 20) // Folded yellow field at the outer edge of the mech profile.
                {
                    float left = max(.12, 1.03 - 1.92 * uv.y);
                    float bottom = min(1, 1.14 - .48 * uv.x);
                    coverage = smoothstep(-pixel.x, max(pixel.x, .024 * saturate(1-2*uv.y)), uv.x-left)
                        * smoothstep(-pixel.y,.012,bottom-uv.y);
                }
                else if (part == 21) // Square-screen tint behind the serial number and level.
                {
                    float2 cell = 1 - abs(frac(uv / (pixel * 6)) * 2 - 1);
                    coverage = smoothstep(.16,.42,min(cell.x,cell.y));
                }
                else if (part == 22) // Unclosed outer ring, raised rim and inset face of each skill.
                {
                    float2 q = (uv-.5)*2;
                    float r = length(q), aa = max(pixel.x,pixel.y)*2;
                    float dial = 1-smoothstep(.80-aa,.80+aa,r);
                    float rim = (1-smoothstep(aa,2*aa,abs(r-.945)-.016)) * step(q.y,.72);
                    c.rgb = lerp(c.rgb * lerp(.75,1.18,1-uv.y), float3(1,1,1), rim);
                    coverage = max(dial,rim);
                }
                else if (part == 0) coverage = 1; // untextured row highlights and hatching
                else if (part == 1 || part == 2 || part == 11 || part == 15 || part == 16 || part == 17 || part == 18)
                {
                    float2 extent = .5 / pixel;
                    float radius = min(extent.x, extent.y);
                    if (part == 1) radius *= 4.0 / 28.0; // four layout units on a 56-high row
                    if (part == 11) radius *= .2;
                    float2 edge = abs(uv*2-1);
                    if (part == 16 || part == 17)
                    {
                        radius = min(radius, 4 / max(fwidth(i.localPosition.x), .00001));
                        if (part == 17) edge.x = max(0, 1-2*uv.x); // Only the outer edge of the color band is rounded.
                    }
                    if (part == 15) // Level card RawImage uses UV tile 30 and Unity's bottom-left texture origin.
                    {
                        radius = min(radius, 7 / max(fwidth(i.localPosition.x), .00001));
                        edge.y = max(0, uv.y*2-1); // The straight bottom edge meets the title bar.
                        float aspect = (extent.x / extent.y) * (_MainTex_TexelSize.w / _MainTex_TexelSize.z);
                        float2 crop = min(float2(aspect, 1/aspect), 1);
                        c *= tex2D(_MainTex, (uv-.5)*crop+.5);
                    }
                    if (part == 18) // Square module card, with a transparent model portrait above the caption.
                    {
                        radius = min(radius, 4 / max(fwidth(i.localPosition.x), .00001));
                        float2 portrait = (uv - float2(.5,.59)) / .87 + .5;
                        fixed4 model = tex2D(_MainTex, saturate(portrait));
                        float contour = uv.y * 10 + 1.2*sin(uv.x*4+uv.y*2) + .25*sin(uv.x*11);
                        float etch = 1 - smoothstep(.012, .012 + fwidth(contour), abs(frac(contour)-.5));
                        float3 face = lerp(float3(.012,.014,.017), float3(.030,.034,.039), uv.y) + etch*.005;
                        face = lerp(face, model.rgb, model.a);
                        face *= lerp(.46, 1, smoothstep(.03,.30,uv.y));
                        face = lerp(float3(.87,.43,.19), face, smoothstep(.022,.022+pixel.y,uv.y));
                        c.rgb *= face;
                    }
                    float2 q = edge*extent - (extent-radius);
                    float pixelDistance = length(max(q,0)) + min(max(q.x,q.y),0) - radius;
                    coverage = saturate(.5 - pixelDistance);
                }
                else
                {
                    float d = IconDistance(part, uv*32);
                    coverage = saturate(.5 - d / (32 * max(pixel.x, pixel.y)));
                }
                c.a *= coverage;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.localPosition, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - .001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
