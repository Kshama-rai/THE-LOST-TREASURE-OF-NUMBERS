// Warm shade / gold tint for the Level 2 Hall of Odd and Even (Scene4_HallGoldenLight).
// Multiplies what is behind it by a colour (darker / more golden), fading out with the alpha of its shape.
// "Use Texture Colour" takes the colour from the picture (used for the gold ring + orange disc of the wheel).
// It only changes the place where it is drawn. Made by Editor/Scene4HallGoldenLightBuilder.cs.
Shader "HallGoldenLight/Multiply Shade"
{
    Properties
    {
        _MainTex ("Shape (alpha)", 2D) = "white" {}
        _Color ("Shade Colour", Color) = (0.8, 0.68, 0.55, 1)
        _Strength ("Strength", Range(0, 1)) = 1
        [Toggle] _TexColor ("Use Texture Colour", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Blend DstColor Zero
            ZWrite Off
            Cull Off
            Lighting Off
            Offset -1, -1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex; float4 _MainTex_ST;
            fixed4 _Color; half _Strength; half _TexColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                half a = t.a * _Strength;
                fixed3 tint = lerp(_Color.rgb, t.rgb * _Color.rgb, _TexColor);
                return fixed4(lerp(fixed3(1, 1, 1), tint, a), 1);
            }
            ENDCG
        }
    }
}
