// A rolling ring of cloud lying on the ground: an arch of billowing cloud all the way round a circle, drawn in two
// flat tones like the game's other clouds, always churning. The mesh only says where round the ring (uv.x) and
// where across the arch (uv.y) each point is; the ring's size is set here (_Radius, _Width, _Height), so it can
// grow without the mesh being rebuilt. _Form: 0 = flat on the ground, 1 = fully risen.
Shader "TaintedSurge/CloudRing"
{
    Properties
    {
        _Dark ("Shaded cloud", Color) = (0.16, 0.42, 0.08, 1)
        _Pale ("Lit cloud", Color) = (0.86, 1, 0.28, 1)
        [HDR] _Glow ("Light inside the cloud", Color) = (1.6, 2.4, 0.3, 1)
        _Alpha ("How much of it shows", Range(0, 1)) = 1
        _Form ("Risen", Range(0, 1)) = 1
        _Radius ("Radius of the ring", Float) = 15
        _Width ("Width of the arch", Float) = 3.5
        _Height ("Height of the arch", Float) = 3
        _Speed ("Churning speed", Float) = 0.6
        _Around ("Billows going round (whole number)", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Cloud"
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
                half4 _Pale;
                half4 _Glow;
                half _Alpha;
                half _Form;
                float _Radius;
                float _Width;
                float _Height;
                half _Speed;
                half _Around;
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

            float RingHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // Soft noise that repeats every 'period' along x (so it closes up going round).
            float RingNoise(float2 p, float period)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float x0 = i.x - period * floor(i.x / period);
                float x1 = (i.x + 1.0) - period * floor((i.x + 1.0) / period);
                float a = RingHash(float2(x0, i.y));
                float b = RingHash(float2(x1, i.y));
                float c = RingHash(float2(x0, i.y + 1.0));
                float d = RingHash(float2(x1, i.y + 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float t = _Time.y;
                float around = max(1.0, floor(_Around));
                float angle = input.uv.x * 6.2831853;
                float across = input.uv.y * 3.14159265;
                // Billows: the arch swells and sinks along the ring, and the swellings drift.
                float swell = RingNoise(float2(input.uv.x * around + t * _Speed * 0.3, input.uv.y * 2.0 + t * _Speed * 0.5), around);
                float bulge = 0.7 + 0.6 * swell;
                float radial = _Radius - cos(across) * _Width * 0.5 * bulge;
                float high = sin(across) * _Height * bulge * _Form;
                float3 positionOS = float3(cos(angle) * radial, high, sin(angle) * radial);
                output.positionCS = TransformObjectToHClip(positionOS);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float around = max(1.0, floor(_Around));
                float big = RingNoise(float2(input.uv.x * around * 2.0 - t * _Speed * 0.6, input.uv.y * 4.0 + t * _Speed), around * 2.0);
                float fine = RingNoise(float2(input.uv.x * around * 5.0 + t * _Speed * 0.9, input.uv.y * 9.0 - t * _Speed * 1.3), around * 5.0);
                float cloud = big * 0.65 + fine * 0.35;
                float crown = sin(input.uv.y * 3.14159265);          // 0 where the arch meets the ground, 1 along its top

                float thick = cloud * 0.75 + crown * 0.5;
                half alpha = smoothstep(0.42, 0.62, thick) * 0.88 * _Alpha;
                float lit = smoothstep(0.5, 0.56, cloud * 0.55 + crown * 0.45);
                half3 rgb = lerp(_Dark.rgb, _Pale.rgb, lit);

                // Light from inside: it shows through where the cloud is thin, runs along the foot of the arch on both
                // sides, and flashes through the whole ring now and then like sheet lightning.
                float thin = 1.0 - smoothstep(0.5, 0.75, thick);
                float foot = 1.0 - smoothstep(0.0, 0.22, crown);
                float flash = smoothstep(0.82, 1.0, RingNoise(float2(input.uv.x * around * 0.5 + t * 2.5, t * 3.0), around * 0.5));
                float glow = thin * 0.9 + foot * 0.7 + flash * (0.4 + 0.6 * cloud);
                rgb += _Glow.rgb * glow * 0.55;
                alpha = saturate(alpha + (foot * 0.35 + flash * 0.2) * _Alpha * smoothstep(0.3, 0.5, thick));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
