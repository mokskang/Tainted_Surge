// A still picture given a little life: chosen parts of it (a character, a
// weapon, a monster) swell and sink as if breathing, or drift up and
// down, while the rest stays still. Nothing is cut out - the picture is
// gently stretched inside each part's oval, strongest in its middle and
// fading to nothing at its edge, so there is no seam. LivingPicture (the
// script) hands over the parts.
Shader "TaintedSurge/LivingPicture"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _Color;
            // Up to 24 parts. Oval: its middle (xy) and half size (zw), in 0-1 of the picture.
            // Foot: the point it swells from (xy); how much it swells (z) and drifts (w).
            // Beat: how fast (x), where in its breath it starts (y), how far it leans sideways (z).
            float4 _Ovals[24];
            float4 _Feet[24];
            float4 _Beats[24];
            int _Parts;
            float _Clock;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 shift = 0;
                for (int k = 0; k < 24; k++)
                {
                    if (k >= _Parts) break;
                    float2 d = (uv - _Ovals[k].xy) / _Ovals[k].zw;
                    float inside = saturate(1.0 - dot(d, d));
                    float w = inside * inside * (3.0 - 2.0 * inside);       // full in the middle, nothing at the edge
                    float wave = sin(_Clock * _Beats[k].x + _Beats[k].y);
                    // Breathing: taller as it draws breath, and a touch narrower; from its foot.
                    float2 fromFoot = uv - _Feet[k].xy;
                    shift += float2(-fromFoot.x * 0.35, fromFoot.y) * (_Feet[k].z * wave * w);
                    // Drifting: the whole part up and down, leaning a little.
                    shift += float2(_Beats[k].z * cos(_Clock * _Beats[k].x * 0.5 + _Beats[k].y), 1.0) * (_Feet[k].w * wave * w);
                }
                fixed4 c = tex2D(_MainTex, uv - shift) * i.color;
                return c;
            }
            ENDCG
        }
    }
}
