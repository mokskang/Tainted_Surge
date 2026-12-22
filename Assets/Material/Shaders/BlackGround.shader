// The Black Zone's floor: black, veined with violet energy that turns and is drawn in toward the middle (where
// the pillar takes it up), a bright line at its edge. Drawn on a flat disc whose uv is 0.5 at the middle and
// reaches the zone's edge at 1 / 1.08 of the way to the uv's border.
Shader "TaintedSurge/BlackGround"
{
    Properties
    {
        [HDR] _Dark ("Dark", Color) = (0.02, 0.01, 0.03, 1)
        [HDR] _Glow ("Energy", Color) = (0.3, 0.2, 0.42, 1)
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
                float2 p = (input.uv - 0.5) * 2.0 * 1.08;      // 1 = the zone's edge
                float r = length(p);
                float angle = atan2(p.y, p.x) / 6.2831853 + 0.5;
                float around = max(1.0, floor(_Around));

                float veins = ZoneNoise(float2((angle + t * _Spin + r * 0.35) * around, r * _Up * 2.0 + t * _Speed * 0.7), around);
                veins = veins * veins * veins;
                float band = smoothstep(0.88, 1.0, frac(r * 3.0 + t * _Speed * 0.5));
                float inside = 1.0 - smoothstep(0.96, 1.0, r);
                float rim = smoothstep(0.9, 0.985, r) * (1.0 - smoothstep(1.0, 1.08, r));
                float energy = saturate((veins * 1.4 + band * 0.55) * inside + rim);

                half3 rgb = lerp(_Dark.rgb, _Glow.rgb, energy);
                half alpha = saturate(0.9 * inside + rim) * _Alpha;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
