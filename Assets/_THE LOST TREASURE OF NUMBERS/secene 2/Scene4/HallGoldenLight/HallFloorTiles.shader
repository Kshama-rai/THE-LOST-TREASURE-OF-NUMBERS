// Stone-tile look for the floor of the Level 2 Hall of Odd and Even (Scene4_HallGoldenLight).
// Multiplies the floor under it by a warm tile picture (tiles + dark joints), fading out at the edges of the area.
// The floor's own lighting stays; only this area of floor changes. Made by Editor/Scene4HallImage3Dressing.cs.
Shader "HallGoldenLight/Multiply Tiles"
{
    Properties
    {
        _MainTex ("Tiles (RGB, repeats)", 2D) = "white" {}
        _Mask ("Area (alpha, edges fade)", 2D) = "white" {}
        _TileScale ("Tile Repeat (x, y)", Vector) = (4, 6, 0, 0)
        _Strength ("Strength", Range(0, 1)) = 1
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

            sampler2D _MainTex; sampler2D _Mask;
            float4 _TileScale; half _Strength;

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
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed3 t = tex2D(_MainTex, i.uv * _TileScale.xy).rgb;
                half a = tex2D(_Mask, i.uv).a * _Strength;
                return fixed4(lerp(fixed3(1, 1, 1), t, a), 1);
            }
            ENDCG
        }
    }
}
