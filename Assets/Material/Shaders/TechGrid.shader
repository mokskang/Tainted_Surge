// A machine's skin: a dark body ruled with a grid of light, cells of it blinking on and off like data, a band
// of light scanning over it again and again, and a bright edge. For the Needle Storm's spirit and its spikes.
Shader "TaintedSurge/TechGrid"
{
    Properties
    {
        [MainColor] _BaseColor ("Blinking cells", Color) = (0.3, 0.9, 1, 1)
        [HDR] _EmissionColor ("Lines, scan and edge", Color) = (0.4, 1.5, 2.2, 1)
        _Dark ("Body", Color) = (0.02, 0.05, 0.09, 1)
        _Cells ("Cells (top to bottom)", Float) = 8
        _Line ("Width of the lines", Range(0.01, 0.3)) = 0.08
        _Speed ("Speed", Float) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Tech"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
                half4 _Dark;
                half _Cells;
                half _Line;
                half _Speed;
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

            float TechHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 grid = float2(input.uv.x * _Cells * 2.0, input.uv.y * _Cells);
                float2 fromMiddle = abs(frac(grid) - 0.5);
                float lines = smoothstep(0.5 - _Line, 0.5, max(fromMiddle.x, fromMiddle.y));

                // Cells that are lit just now: a different handful several times a second.
                float lit = step(0.82, TechHash(floor(grid) + floor(t * 6.0) * 0.37));
                float scan = smoothstep(0.85, 1.0, frac(input.uv.y * 2.0 - t));

                float3 toEye = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float edge = pow(1.0 - saturate(dot(normalize(input.normalWS), toEye)), 2.5);

                half3 rgb = _Dark.rgb
                          + _EmissionColor.rgb * (lines * 0.55 + scan * 0.9 + edge * 0.8)
                          + _BaseColor.rgb * lit * 0.9 * (1.0 - lines);
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
