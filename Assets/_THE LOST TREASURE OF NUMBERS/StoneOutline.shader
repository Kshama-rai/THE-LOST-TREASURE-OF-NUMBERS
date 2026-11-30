Shader "Custom/StoneOutline"
{
    Properties
    {
        _MainTex ("Scene Texture", 2D) = "white" {}
        _MaskTex ("Stone Mask", 2D) = "black" {}

        _GlowColor ("Glow Color", Color) = (1, 0.6, 0.1, 1)

        _OutlineWidth ("Outline Width", Float) = 2

        _GlowIntensity ("Glow Intensity", Float) = 1.5

        _GlowRadius ("Glow Radius", Float) = 6

        _FlipMaskY ("Flip Mask Y", Float) = 1
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM

            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _MaskTex;

            float4 _MaskTex_TexelSize;

            float4 _GlowColor;

            float _OutlineWidth;
            float _GlowIntensity;
            float _GlowRadius;
            float _FlipMaskY;

            // =================================
            // FIX VERTICAL MASK ALIGNMENT
            // =================================

            float SampleMask(float2 uv)
            {
                if (_FlipMaskY > 0.5)
                {
                    uv.y = 1.0 - uv.y;
                }

                return tex2D(_MaskTex, uv).r;
            }

            half4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;

                half4 scene = tex2D(_MainTex, uv);

                float center = SampleMask(uv);

                float outline = 0.0;

                float glow = 0.0;

                float2 pixel =
                    abs(_MaskTex_TexelSize.xy);

                // Sample the outside boundary.

                for (int k = 0; k < 16; k++)
                {
                    float angle =
                        k * 6.2831853 / 16.0;

                    float2 direction = float2(
                        cos(angle),
                        sin(angle)
                    );

                    float2 edgeOffset =
                        direction *
                        pixel *
                        _OutlineWidth;

                    outline = max(
                        outline,
                        SampleMask(uv + edgeOffset)
                    );

                    float2 glowOffset =
                        direction *
                        pixel *
                        _GlowRadius;

                    glow += SampleMask(
                        uv + glowOffset
                    );
                }

                glow /= 16.0;

                // Remove all interior highlighting.

                outline = saturate(outline - center);

                glow = saturate(glow - center);

                // Golden external glow.

                float3 glowEffect =
                    _GlowColor.rgb *
                    (outline + glow * 0.8) *
                    _GlowIntensity;

                scene.rgb += glowEffect;

                return scene;
            }

            ENDCG
        }
    }

    FallBack Off
}