// Moving water for the water boss's attacks (its bubbles, its jet, the
// puddles they leave): see-through, with lighter streaks drifting across
// it (made in the shader, no texture), a bright edge where the surface
// turns away from the camera, and - for a bubble - a surface that wobbles.
//
//   Flow        how fast the streaks move across the surface (in UVs a second)
//   Side fade   softens the two long sides (a jet's edges); 0 = hard
//   End fade    fades the far end (UV y near 1); 0 = hard
//   Wobble      how far the surface swells in and out (a bubble); 0 = still
//   Opacity     multiplies everything (set per object to fade it out)
Shader "TaintedSurge/BossWater"
{
    Properties
    {
        _Color ("Body colour (alpha = how solid)", Color) = (0.2, 0.6, 0.75, 0.6)
        [HDR] _Light ("Streak / edge colour", Color) = (0.8, 1, 1, 1)
        _Scale ("Streak size", Float) = 4
        _Flow ("Flow (x, y)", Vector) = (0, -1, 0, 0)
        _Rim ("Edge light", Range(0, 3)) = 1
        _SideFade ("Side fade", Range(0, 0.5)) = 0
        _EndFade ("End fade", Range(0, 1)) = 0
        _Wobble ("Wobble", Range(0, 0.3)) = 0
        _WobbleSpeed ("Wobble speed", Float) = 6
        _Opacity ("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Light;
                float _Scale;
                float4 _Flow;
                half _Rim;
                half _SideFade;
                half _EndFade;
                half _Wobble;
                float _WobbleSpeed;
                half _Opacity;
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
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
            };

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash(i), b = hash(i + float2(1, 0)), c = hash(i + float2(0, 1)), d = hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 p = input.positionOS.xyz;
                // The surface swells in and out, unevenly.
                float swell = sin(_Time.y * _WobbleSpeed + p.y * 7.0 + p.x * 5.0) * 0.6 + sin(_Time.y * _WobbleSpeed * 1.7 + p.z * 9.0) * 0.4;
                p += input.normalOS * (swell * _Wobble);
                float3 positionWS = TransformObjectToWorld(p);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Two layers of soft noise sliding over each other: where they meet, a lighter streak.
                float2 at = input.uv * _Scale + _Time.y * _Flow.xy;
                float n = noise(at) * 0.6 + noise(at * 2.3 + _Time.y * _Flow.xy * 0.7 + 11.0) * 0.4;
                half streak = smoothstep(0.52, 0.78, n);

                half facing = abs(dot(normalize(input.normalWS), normalize(input.viewWS)));
                half rim = pow(1.0 - facing, 2.5) * _Rim;

                half3 colour = lerp(_Color.rgb, _Light.rgb, saturate(streak * 0.75 + rim));
                half alpha = saturate(_Color.a * (0.75 + 0.35 * n) + rim * 0.5 + streak * 0.2);

                if (_SideFade > 0.0) alpha *= smoothstep(0.0, _SideFade, min(input.uv.x, 1.0 - input.uv.x));
                if (_EndFade > 0.0) alpha *= 1.0 - smoothstep(1.0 - _EndFade, 1.0, input.uv.y);
                return half4(colour, alpha * _Opacity);
            }
            ENDHLSL
        }
    }
}
