// A thin line of light along the outline of whatever wears it, added on
// top of the object's own material: strongest where the surface turns
// away from the camera, nothing where it faces it - so the object itself
// stays fully visible and only its edge is lit. Draw it as an extra
// material on the same mesh. Rim Power: higher = thinner line.
Shader "TaintedSurge/RimGlow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.45, 1, 0.72, 1)
        _Power ("Rim power (thinness)", Range(0.5, 12)) = 4
        _Strength ("Strength", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Rim"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Power;
                half _Strength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half facing = saturate(dot(normalize(input.normalWS), normalize(input.viewWS)));
                half rim = pow(1.0 - facing, _Power);
                return half4(_Color.rgb * rim * _Strength, 0);
            }
            ENDHLSL
        }
    }
}
