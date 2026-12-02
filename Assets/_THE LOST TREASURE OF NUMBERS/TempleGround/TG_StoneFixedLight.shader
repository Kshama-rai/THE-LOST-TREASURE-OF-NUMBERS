// Temple courtyard stone, lit the same way in every level: its own sun and warm sky colours are set on the
// material (copied from Level 1), so the scene's lights and ambient colour do not change how it looks.
// Used for the Level 3 floor so it looks like the Level 1 floor. Made by Editor/TempleGroundBuilder.cs.
Shader "TempleGround/Stone Fixed Light"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        [Normal] [NoScaleOffset] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 1
        [NoScaleOffset] _EmissionMap ("Emission Map", 2D) = "white" {}
        _EmissionColor ("Emission", Color) = (0,0,0,1)
        [Toggle(_ALPHATEST_ON)] _AlphaTest ("Cut Out By Alpha", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        _SunDirection ("Direction to the sun (world)", Vector) = (0, 0.711, 0.703, 0)
        _SunColor ("Sun colour x strength", Color) = (0.5, 0.469, 0.408, 1)
        _SkyColor ("Light from the sky", Color) = (1, 0.88, 0.68, 1)
        _HorizonColor ("Light from the horizon", Color) = (0.85, 0.65, 0.42, 1)
        _GroundColor ("Light from below", Color) = (0.62, 0.46, 0.3, 1)
        _Diffuse ("Diffuse amount", Range(0,1.5)) = 0.78
        _Sheen ("Sky reflection amount", Range(0,1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature _ALPHATEST_ON
            #include "UnityCG.cginc"
            #include "UnityStandardUtils.cginc"

            sampler2D _MainTex; float4 _MainTex_ST;
            sampler2D _BumpMap; half _BumpScale;
            sampler2D _EmissionMap; fixed4 _EmissionColor;
            fixed4 _Color; half _Cutoff;
            float4 _SunDirection;
            fixed4 _SunColor, _SkyColor, _HorizonColor, _GroundColor;
            half _Diffuse, _Sheen;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 t0 : TEXCOORD1;
                half3 t1 : TEXCOORD2;
                half3 t2 : TEXCOORD3;
                float3 worldPos : TEXCOORD4;
                UNITY_FOG_COORDS(5)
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
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                half3 n = UnityObjectToWorldNormal(v.normal);
                half3 t = UnityObjectToWorldDir(v.tangent.xyz);
                half3 b = cross(n, t) * v.tangent.w * unity_WorldTransformParams.w;
                o.t0 = half3(t.x, b.x, n.x);
                o.t1 = half3(t.y, b.y, n.y);
                o.t2 = half3(t.z, b.z, n.z);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 alb = tex2D(_MainTex, i.uv) * _Color;
                #ifdef _ALPHATEST_ON
                clip(alb.a - _Cutoff);
                #endif
                half3 tn = UnpackScaleNormal(tex2D(_BumpMap, i.uv), _BumpScale);
                half3 n = normalize(half3(dot(i.t0, tn), dot(i.t1, tn), dot(i.t2, tn)));

                // warm three-colour sky light (like Level 1's Trilight ambient)
                half up = n.y;
                half3 amb = up >= 0 ? lerp(_HorizonColor.rgb, _SkyColor.rgb, up * 0.7)
                                    : lerp(_HorizonColor.rgb, _GroundColor.rgb, -up * 0.7);
                // sun
                half ndl = saturate(dot(n, normalize(_SunDirection.xyz)));
                // a little sky reflection, stronger at low angles
                half3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                half grazing = pow(1 - saturate(dot(n, v)), 4);

                half3 col = alb.rgb * _Diffuse * (amb + _SunColor.rgb * ndl)
                          + amb * _Sheen * lerp(1, 1.8, grazing)
                          + tex2D(_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                UNITY_APPLY_FOG(i.fogCoord, col);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
