// A model drawn as a cartoon: its texture in two flat tones (lit side, shaded side) by the direction of the
// level's main light, at a brightness of its own - so it reads just as well in a dark level as in a bright one.
// (No shadows received, no other lights.) _EmissionColor is added on top: the enemies' hit flash sets it.
Shader "TaintedSurge/ToonLit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shaded side (multiplies the texture)", Color) = (0.55, 0.5, 0.65, 1)
        _Edge ("Where the shade begins (-1 to 1)", Range(-1, 1)) = 0.05
        _Soft ("Softness of the line between the tones", Range(0.001, 0.5)) = 0.04
        _Glow ("Brightness of its own", Range(0, 3)) = 1.15
        [HDR] _EmissionColor ("Added light (the hit flash)", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Toon"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadeColor;
                half4 _EmissionColor;
                half _Edge;
                half _Soft;
                half _Glow;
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
                half fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 colour = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half facing = dot(normalize(input.normalWS), _MainLightPosition.xyz);
                half lit = smoothstep(_Edge - _Soft, _Edge + _Soft, facing);
                half3 rgb = colour.rgb * lerp(_ShadeColor.rgb, half3(1, 1, 1), lit) * _Glow + _EmissionColor.rgb;
                rgb = MixFog(rgb, input.fogFactor);
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
