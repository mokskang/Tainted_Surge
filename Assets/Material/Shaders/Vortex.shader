// The Purifying Vortex: a whirlpool of clean light lying on the ground. Arms of light wind in toward a bright
// eye and turn; finer threads run between them; rings are drawn in from its edge. _Pulse flares the whole of it
// (the moment it stuns). Drawn on a flat square whose uv is 0.5 at the middle; the vortex reaches the uv's border.
Shader "TaintedSurge/Vortex"
{
    Properties
    {
        [HDR] _Color ("Light", Color) = (0.45, 1.5, 0.8, 1)
        [HDR] _Eye ("The eye", Color) = (1.4, 1.9, 1.5, 1)
        _Alpha ("How much of it shows", Range(0, 1)) = 1
        _Arms ("Arms (whole number)", Float) = 5
        _Twist ("How tightly they wind", Float) = 5
        _Speed ("Turning speed", Float) = 1.4
        _Pulse ("Flare", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Vortex"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Eye;
                half _Alpha;
                half _Arms;
                half _Twist;
                half _Speed;
                half _Pulse;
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

            float VortexHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // Soft noise that repeats every 'period' along x (so it closes up going round).
            float VortexNoise(float2 p, float period)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float x0 = i.x - period * floor(i.x / period);
                float x1 = (i.x + 1.0) - period * floor((i.x + 1.0) / period);
                float a = VortexHash(float2(x0, i.y));
                float b = VortexHash(float2(x1, i.y));
                float c = VortexHash(float2(x0, i.y + 1.0));
                float d = VortexHash(float2(x1, i.y + 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 p = (input.uv - 0.5) * 2.0;        // 1 = the vortex's edge
                float r = length(p);
                float turn = atan2(p.y, p.x) / 6.2831853 + 0.5;
                float arms = max(1.0, floor(_Arms + 0.5));

                // The arms: bands of light winding inward, the whole turning.
                float wound = turn * arms + r * _Twist - t;
                float arm = abs(frac(wound) - 0.5) * 2.0;             // 0 along an arm's middle, 1 between two
                arm = 1.0 - smoothstep(0.0, 0.75, arm);
                arm = arm * arm;

                // Threads between them, running the same way round but faster.
                float threads = VortexNoise(float2(turn * arms * 4.0 + r * _Twist * 4.0 - t * 2.2, r * 7.0 - t * 0.9), arms * 4.0);
                threads = threads * threads * threads;

                // Rings drawn in from the edge to the eye.
                float rings = smoothstep(0.82, 1.0, frac(r * 3.0 + t * 0.55)) * 0.6;

                float eye = 1.0 - smoothstep(0.0, 0.3, r);
                float edge = 1.0 - smoothstep(0.75, 1.0, r);
                float rim = smoothstep(0.9, 0.97, r) * (1.0 - smoothstep(0.97, 1.0, r));

                float glow = (arm * 0.9 + threads * 0.9 + rings) * edge * (0.35 + 0.65 * r) + rim * 0.7;
                half3 rgb = _Color.rgb * glow * (1.0 + _Pulse * 2.0) + _Eye.rgb * eye * eye * (1.0 + _Pulse * 1.5);
                half alpha = saturate(glow + eye + _Pulse * 0.25 * edge) * _Alpha * (1.0 - smoothstep(0.985, 1.0, r));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
