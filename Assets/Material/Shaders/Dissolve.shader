// A body eaten away: the model's own picture going dark while holes open in it and spread upward from its feet
// until nothing is left, a dim line of embers at the edge of every hole. _Dissolve goes 0 (whole) to 1 (gone);
// _FootY and _Height say where the body stands, in the world.
Shader "TaintedSurge/Dissolve"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Dissolve ("Eaten away", Range(0, 1)) = 0
        [HDR] _EdgeColor ("Edge of the holes", Color) = (0.55, 0.32, 0.75, 1)
        _EdgeWidth ("Width of that edge", Range(0.005, 0.3)) = 0.07
        _Grain ("Size of the holes (bigger = finer)", Float) = 3.5
        _FootY ("Feet (world height)", Float) = 0
        _Height ("Height", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Dissolve"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EdgeColor;
                half _Dissolve;
                half _EdgeWidth;
                half _Grain;
                float _FootY;
                float _Height;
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
                float3 positionWS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            float HuskHash(float3 p)
            {
                return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453);
            }

            float HuskNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(HuskHash(i), HuskHash(i + float3(1, 0, 0)), f.x);
                float b = lerp(HuskHash(i + float3(0, 1, 0)), HuskHash(i + float3(1, 1, 0)), f.x);
                float c = lerp(HuskHash(i + float3(0, 0, 1)), HuskHash(i + float3(1, 0, 1)), f.x);
                float d = lerp(HuskHash(i + float3(0, 1, 1)), HuskHash(i + float3(1, 1, 1)), f.x);
                return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float grain = HuskNoise(input.positionWS * _Grain) * 0.6 + HuskNoise(input.positionWS * _Grain * 2.7) * 0.4;
                float up = saturate((input.positionWS.y - _FootY) / max(0.01, _Height));
                // What is left of each point: the feet go first, the head last.
                float left = grain * 0.55 + up * 0.45 - _Dissolve * 1.08;
                clip(left);

                half4 colour = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half3 rgb = colour.rgb * lerp(0.9, 0.12, saturate(_Dissolve * 1.6));
                float edge = 1.0 - smoothstep(0.0, _EdgeWidth, left);
                rgb = lerp(rgb, _EdgeColor.rgb, edge * saturate(_Dissolve * 8.0));
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
