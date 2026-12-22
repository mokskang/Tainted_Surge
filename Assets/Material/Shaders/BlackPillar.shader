// The Black Zone's pillar: a wall of black cloud standing round the zone, streaming upward, with streaks and
// rings of violet energy climbing it. Drawn on an open cylinder whose uv goes once round (x) and foot to top (y).
Shader "TaintedSurge/BlackPillar"
{
    Properties
    {
        [HDR] _Dark ("Dark", Color) = (0.02, 0.01, 0.03, 1)
        [HDR] _Glow ("Energy", Color) = (0.2, 0.17, 0.26, 1)
        _Alpha ("How much of it shows", Range(0, 1)) = 1
        _Speed ("Speed", Float) = 0.8
        _Spin ("Turning", Float) = 0.12
        _Around ("Tiles going round (whole number)", Float) = 6
        _Up ("Tiles going up / in", Float) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Dark"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Dark;
                half4 _Glow;
                half _Alpha;
                half _Speed;
                half _Spin;
                half _Around;
                half _Up;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float ZoneHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // Soft noise that repeats every 'period' along x (so it closes up going round).
            float ZoneNoise(float2 p, float period)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float x0 = i.x - period * floor(i.x / period);
                float x1 = (i.x + 1.0) - period * floor((i.x + 1.0) / period);
                float a = ZoneHash(float2(x0, i.y));
                float b = ZoneHash(float2(x1, i.y));
                float c = ZoneHash(float2(x0, i.y + 1.0));
                float d = ZoneHash(float2(x1, i.y + 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 uv = input.uv;
                uv.x += t * _Spin;
                float around = max(1.0, floor(_Around));

                float big = ZoneNoise(float2(uv.x * around, uv.y * _Up * 4.0 - t * _Speed * 2.0), around);
                float fine = ZoneNoise(float2(uv.x * around * 2.0, uv.y * _Up * 8.0 - t * _Speed * 3.3), around * 2.0);
                float cloud = big * 0.65 + fine * 0.35;

                float streak = ZoneNoise(float2(uv.x * around * 4.0, uv.y * _Up - t * _Speed * 1.5), around * 4.0);
                streak = streak * streak * streak * streak;
                float ring = smoothstep(0.86, 1.0, frac(input.uv.y * 3.0 - t * _Speed * 0.6)) * (0.5 + 0.5 * big);
                float energy = saturate(streak * 1.8 + ring);

                float foot = smoothstep(0.0, 0.04, input.uv.y);
                float top = 1.0 - smoothstep(0.4, 1.0, input.uv.y);
                float body = saturate(0.5 + 0.65 * cloud);

                half3 rgb = lerp(_Dark.rgb, _Glow.rgb, energy);
                half alpha = saturate(body * 0.85 + energy) * foot * top * _Alpha;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
