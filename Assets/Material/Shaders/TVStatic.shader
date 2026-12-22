// Television snow for the UI: a grid of grey specks that reshuffles many
// times a second, with a brighter band rolling slowly down it. StaticScreen
// (the script) sets the size of the specks, how fast they change, how
// strong it all is, and the clock - real time, so it also runs while the
// game is frozen.
Shader "TaintedSurge/TVStatic"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cells ("Specks from top to bottom", Float) = 180
        _Speed ("Reshuffles a second", Float) = 24
        _Aspect ("Width / height of the picture", Float) = 1.78
        _Clock ("Clock", Float) = 0
        _Dark ("Darkest speck", Range(0,1)) = 0.05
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

            fixed4 _Color;
            float _Cells, _Speed, _Aspect, _Clock, _Dark;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float step_ = floor(_Clock * _Speed);
                // Square specks, a little wider than tall like a real tube's.
                float2 cell = floor(i.uv * float2(_Cells * _Aspect * 0.7, _Cells));
                float n = hash(cell + step_ * float2(17.13, 31.71));
                // Each line of the picture is a touch brighter or darker than its neighbours.
                float line_ = hash(float2(cell.y, step_ * 0.37)) * 0.25;
                // The band that rolls down the screen.
                float roll = frac(i.uv.y + _Clock * 0.23);
                float band = smoothstep(0.0, 0.06, roll) * smoothstep(0.16, 0.06, roll) * 0.3;
                float grey = saturate(_Dark + n * (1.0 - _Dark) * (0.75 + line_) + band);
                return fixed4(grey * i.color.rgb, i.color.a);
            }
            ENDCG
        }
    }
}
