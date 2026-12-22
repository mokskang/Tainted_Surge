// The track the Tainted Bulwark burns along the ground: a band of energy - a honeycomb of light with a current
// running along it and bright seams at its edges - drawn on a trail (uv.x runs along it, uv.y across; the trail's
// own colours fade it out toward its end).
Shader "TaintedSurge/EnergyTrail"
{
    Properties
    {
        [HDR] _Color ("Energy", Color) = (0.35, 0.8, 1, 1)
        _Cells ("Honeycomb cells across", Float) = 5
        _Speed ("Speed of the current", Float) = 1.2
        _Skin ("How solid between the lines", Range(0, 1)) = 0.1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Trail"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            // Lying on the ground it would fight the ground for the same depth (and flicker as either won): it is drawn
            // as if a little nearer the camera than it is.
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Cells;
                half _Speed;
                half _Skin;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float TrailHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float TrailNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = TrailHash(i);
                float b = TrailHash(i + float2(1.0, 0.0));
                float c = TrailHash(i + float2(0.0, 1.0));
                float d = TrailHash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // How far a point is from the edge of the honeycomb cell it is in: 0 on a line, 0.5 in a cell's middle.
            float TrailComb(float2 p)
            {
                float2 size = float2(1.0, 1.7320508);
                float2 halfSize = size * 0.5;
                float2 a = p - size * floor(p / size) - halfSize;
                float2 q = p - halfSize;
                float2 b = q - size * floor(q / size) - halfSize;
                float2 cell = dot(a, a) < dot(b, b) ? a : b;
                cell = abs(cell);
                float across = max(dot(cell, float2(0.5, 0.8660254)), cell.x);
                return 0.5 - across;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 uv = input.uv;
                float fromMiddle = abs(uv.y - 0.5) * 2.0;          // 0 along the middle, 1 at the edges

                float2 onBand = float2(uv.x * _Cells, uv.y * _Cells);
                float comb = 1.0 - smoothstep(0.0, 0.08, TrailComb(onBand));
                // Some cells are brighter than others, each swelling and sinking slowly in its own time (nothing blinks:
                // on the fading end of the band a blink reads as a flicker).
                float cellSeed = TrailHash(floor(onBand));
                float glint = step(0.7, cellSeed) * (0.5 + 0.5 * sin(t * 1.3 + cellSeed * 40.0)) * 0.35;

                float current = TrailNoise(float2(uv.x * 3.0 - t * 2.0, uv.y * 4.0));
                current = current * current;
                float seam = smoothstep(0.78, 0.92, fromMiddle) * (1.0 - smoothstep(0.94, 1.0, fromMiddle));
                float side = 1.0 - smoothstep(0.9, 1.0, fromMiddle);

                float glow = _Skin + comb * 0.5 + glint * (1.0 - comb) + current * 0.7 + seam * 1.3;
                half3 rgb = _Color.rgb * input.color.rgb * glow;
                half alpha = saturate(glow) * side * input.color.a;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
