// The ground of an item's card, by how rare the item is.
//  - A top item (_Rainbow 0): its colour glowing up from the foot of the card, a band of light crossing it now and then.
//  - The developer's item (_Rainbow 1): every colour, flowing across the card, with glints of white.
// Drawn on a plain UI image (no sprite: its UVs run 0-1 across the card) the size of the card (_Size, in the card's
// own units), which cuts its own rounded corners (_Radius).
// _Clock is handed over by the script (the game is standing still while the cards are up).
Shader "TaintedSurge/ItemTier"
{
    Properties
    {
        [PerRendererData] _MainTex ("Shape", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 0.25, 0.85, 1)
        _Rainbow ("Every colour (0 or 1)", Float) = 0
        _Strength ("How much of it shows", Range(0, 1)) = 1
        _Size ("Card size", Vector) = (232, 300, 0, 0)
        _Radius ("Corner radius", Float) = 12
        _Clock ("Clock", Float) = 0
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
            float _Rainbow;
            float _Strength;
            float4 _Size;
            float _Radius;
            float _Clock;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float3 Hue(float h)
            {
                float3 k = float3(0.0, 2.0 / 3.0, 1.0 / 3.0);
                return saturate(abs(frac(h + k) * 6.0 - 3.0) - 1.0);
            }

            float TierHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv;     // 0-1 across the card, 0 at its foot

                // The card's shape: a rectangle with round corners, a hair inside the card's own edge.
                float2 inner = _Size.xy * 0.5 - 1.0;
                float2 q = abs((p - 0.5) * _Size.xy) - (inner - _Radius);
                float away = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - _Radius;
                float shape = saturate(0.5 - away) * tex2D(_MainTex, i.uv).a * i.color.a;
                float t = _Clock;

                // The plain kind: a glow from the foot, a little at the top, and the band of light.
                float glow = pow(saturate(1.0 - p.y), 1.6) * 0.36 + pow(saturate(p.y), 4.0) * 0.10;
                float band = sin((p.x + p.y * 0.7) * 5.0 - t * 1.7) * 0.5 + 0.5;
                band = pow(band, 8.0) * 0.10;
                float3 plain = _Color.rgb * (1.0 + band * 1.5);
                float plainAlpha = glow + band + 0.04;

                // Every colour: bands of it sliding across, rippling, with glints.
                float hue = p.x * 0.55 + p.y * 0.85 - t * 0.22 + 0.07 * sin(p.y * 9.0 + t * 2.1) + 0.05 * sin(p.x * 7.0 - t * 1.3);
                float3 every = lerp(float3(1, 1, 1), Hue(frac(hue)), 0.8);
                float2 cell = floor(p * float2(14.0, 18.0));
                float glint = TierHash(cell);
                glint = step(0.9, glint) * pow(saturate(sin(t * 1.2 + glint * 40.0)), 6.0);     // (few, slow and faint: the words over it must stay easy to read)
                float sweep = pow(saturate(sin((p.x - p.y * 0.5) * 3.0 - t * 1.1) * 0.5 + 0.5), 10.0);
                every += glint * 0.12 + sweep * 0.2;
                float everyAlpha = 0.30 + 0.08 * sin(p.y * 6.0 - t * 1.6) + glint * 0.04 + sweep * 0.08;

                float3 rgb = lerp(plain, every, saturate(_Rainbow));
                float a = lerp(plainAlpha, everyAlpha, saturate(_Rainbow));
                return fixed4(rgb, saturate(a) * shape * _Strength);
            }
            ENDCG
        }
    }
}
