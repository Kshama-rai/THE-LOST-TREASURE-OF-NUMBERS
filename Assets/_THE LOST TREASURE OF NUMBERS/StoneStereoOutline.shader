Shader "Custom/StoneStereoOutline"
{
    Properties
    {
        _GlowColor ("Glow Color", Color) = (1, 0.6, 0.1, 1)
        _Width ("Width", Float) = 0.03
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Cull Front
            ZWrite Off
            Blend One One
            ColorMask RGB

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half4 _GlowColor;
            float _Width;

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 worldPosition = mul(unity_ObjectToWorld, input.vertex).xyz;
                worldPosition += UnityObjectToWorldNormal(input.normal) * _Width;
                output.position = UnityWorldToClipPos(worldPosition);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return _GlowColor;
            }
            ENDCG
        }
    }
}
