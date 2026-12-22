// The Tainted Bulwark: a ball of shield energy. A honeycomb of light over a thin skin, veins turning in it, waves
// climbing it, a bright edge all round, and three rings of light round its waist - one for each charge: spent
// rings go dark, and the one burning now drains away round the ball. _Hit flares the whole of it for a moment.
// Drawn on a ball whose uv goes once round (x) and bottom to top (y).
Shader "TaintedSurge/EnergyShield"
{
    Properties
    {
        [HDR] _Color ("Energy", Color) = (0.35, 0.8, 1, 1)
        _Skin ("Skin (how solid between the lines)", Range(0, 1)) = 0.14
        _Alpha ("How much of it shows", Range(0, 1)) = 1
        _Cells ("Honeycomb cells, bottom to top (whole number)", Float) = 10
        _Speed ("Speed", Float) = 1
        _Max ("Charges it can hold", Float) = 3
        _Charges ("Charges left", Float) = 3
        _Burn ("Left of the charge burning now", Range(0, 1)) = 1
        _Hit ("Flare of a hit", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Shield"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Skin;
                half _Alpha;
                half _Cells;
                half _Speed;
                half _Max;
                half _Charges;
                half _Burn;
                half _Hit;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            float ShieldHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // Soft noise that repeats every 'period' along x (so it closes up going round the ball).
            float ShieldNoise(float2 p, float period)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float x0 = i.x - period * floor(i.x / period);
                float x1 = (i.x + 1.0) - period * floor((i.x + 1.0) / period);
                float a = ShieldHash(float2(x0, i.y));
                float b = ShieldHash(float2(x1, i.y));
                float c = ShieldHash(float2(x0, i.y + 1.0));
                float d = ShieldHash(float2(x1, i.y + 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // How far a point is from the edge of the honeycomb cell it is in: 0 on a line, 0.5 in a cell's middle.
            float HoneycombEdge(float2 p)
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
                float cells = max(2.0, floor(_Cells + 0.5));
                float2 uv = input.uv;
                // Nearer the top and bottom the ball's skin is squeezed together: everything fades out there.
                float waist = sin(uv.y * 3.14159265);
                waist = saturate(waist * 1.6);

                float2 onSkin = float2(uv.x * cells * 2.0, uv.y * cells * 1.1547);
                float comb = (1.0 - smoothstep(0.0, 0.07, HoneycombEdge(onSkin))) * waist;
                float glint = step(0.9, ShieldHash(floor(onSkin) + floor(t * 3.0) * 0.61)) * 0.3 * waist;

                float veins = ShieldNoise(float2(uv.x * 6.0 + t * 0.35, uv.y * 5.0 - t * 0.6), 6.0);
                veins = veins * veins * veins;
                float waves = smoothstep(0.8, 1.0, frac(uv.y * 2.5 - t * 0.5)) * 0.5 * waist;

                float3 toEye = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float edge = pow(1.0 - saturate(abs(dot(normalize(input.normalWS), toEye))), 2.2);

                // The charges: rings round the waist, the lowest spent first.
                float most = max(1.0, floor(_Max + 0.5));
                float left = floor(_Charges + 0.5);
                float rings = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    if (k >= most) break;
                    float at = 0.5 + (k - (most - 1.0) * 0.5) * 0.11;
                    float ringLine = 1.0 - smoothstep(0.008, 0.02, abs(uv.y - at));
                    // Charges are spent from the top ring down; the one burning drains away round the ball.
                    float lit = k < left - 1.0 ? 1.0 : (k < left ? step(uv.x, saturate(_Burn)) : 0.0);
                    rings += ringLine * lerp(0.1, 1.0, lit);
                }

                float glow = comb * 0.5 + glint * (1.0 - comb) + veins * 0.5 + waves + edge * 1.1 + rings * 1.5;
                half3 rgb = _Color.rgb * (0.3 + glow) * (1.0 + _Hit * 1.5);
                half alpha = saturate(_Skin + comb * 0.35 + glint + veins * 0.3 + waves * 0.5 + edge * 0.8 + rings + _Hit * 0.3) * _Alpha;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
