// Soft golden glow for the Level 2 Hall of Odd and Even (Scene4_HallGoldenLight).
// Adds light on top of what is behind it (additive), so it only brightens the place where it is drawn.
// "Face Camera" turns the quad towards the viewer (used for the glow around the torch flames).
// Made by Editor/Scene4HallGoldenLightBuilder.cs.
Shader "HallGoldenLight/Additive Glow"
{
    Properties
    {
        _MainTex ("Glow Shape (alpha)", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 0.6, 0.2, 1)
        _Intensity ("Strength", Range(0, 3)) = 1
        [Toggle(_FACE_CAMERA)] _FaceCamera ("Face Camera", Float) = 0
        _Pull ("Pull Towards Camera (m)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            Lighting Off
            Offset -1, -1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature _FACE_CAMERA
            #include "UnityCG.cginc"

            sampler2D _MainTex; float4 _MainTex_ST;
            fixed4 _Color; half _Intensity; float _Pull;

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
            #ifdef _FACE_CAMERA
                float sx = length(unity_ObjectToWorld._m00_m10_m20);
                float sy = length(unity_ObjectToWorld._m01_m11_m21);
                float3 c = UnityObjectToViewPos(float3(0, 0, 0));
                c += normalize(-c) * _Pull;
                float3 p = c + float3(v.vertex.x * sx, v.vertex.y * sy, 0);
                o.pos = mul(UNITY_MATRIX_P, float4(p, 1));
            #else
                o.pos = UnityObjectToClipPos(v.vertex);
            #endif
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                half a = tex2D(_MainTex, i.uv).a;
                return fixed4(_Color.rgb * (a * _Intensity), 1);
            }
            ENDCG
        }
    }
}
