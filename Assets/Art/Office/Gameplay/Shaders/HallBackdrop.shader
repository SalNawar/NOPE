// The anime hall's lit painting (HallBackdrop): the 2D Renderer's picture of
// the hall's painted layers under its Light2Ds, drawn by the office camera as
// one full-screen triangle before anything else (the Background queue, no
// depth test or write), so the preserved 3D desk and every gameplay drawing
// land over it. The triangle's corners are placed in clip space (the mesh is
// the triangle itself), flipped as the camera's projection is when it renders
// into a texture; the picture is read by screen position. _Brightness scales
// the picture as it reads on screen (its sRGB values; 1 shows it as lit):
// HallBackdrop.Brightness, which HallLightingRig sets from the knobs'
// paintedDeskBrightness while the painted desk is installed (desk v3), and
// _Grade scales each channel on top (HallBackdrop.Grade: the booth's
// paintedBoothGrade, desk v3 round 13; white: none).
Shader "TimeDesk/HallBackdrop"
{
    Properties
    {
        [NoScaleOffset] _BackdropTex ("The lit hall", 2D) = "black" {}
        _Brightness ("Brightness on screen (the sRGB values' scale; 1: as lit)", Range(0, 2)) = 1
        _Grade ("Grade on screen (the sRGB values' scale per channel; white: none)", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Backdrop"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_BackdropTex);
            SAMPLER(sampler_BackdropTex);

            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
                float4 _Grade;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 ndc = input.positionOS.xy;
                output.uv = ndc * 0.5 + 0.5;
                output.positionCS = float4(ndc.x, ndc.y * _ProjectionParams.x, (UNITY_NEAR_CLIP_VALUE + UNITY_RAW_FAR_CLIP_VALUE) * 0.5, 1.0);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float4 picture = SAMPLE_TEXTURE2D_LOD(_BackdropTex, sampler_BackdropTex, input.uv, 0);
                // Below the painted canvas the 2D camera drew nothing (alpha 0, HallBackdrop clears it so): when the camera tilts
                // (the desk view, TAB) the window shows that gap as a black band. Take the colour of the nearest painted texel above it.
                UNITY_BRANCH
                if (picture.a < 0.02)
                {
                    for (int k = 0; k < 24; k++)
                    {
                        float2 up = float2(input.uv.x, input.uv.y + 0.006 * pow(1.28, k));
                        if (up.y > 1.0)
                            break;
                        float4 above = SAMPLE_TEXTURE2D_LOD(_BackdropTex, sampler_BackdropTex, up, 0);
                        if (above.a >= 0.98)
                        {
                            picture = above;
                            break;
                        }
                    }
                }
                float3 hall = picture.rgb;
                // The brightness scales what the screen shows (the sRGB values the
                // desk v3 review measured against the painting), not the light; at 1
                // the picture passes untouched.
                float3 scale = _Brightness * _Grade.rgb;
                UNITY_BRANCH
                if (any(scale != 1.0))
                {
                #ifdef UNITY_COLORSPACE_GAMMA
                    hall *= scale;
                #else
                    hall = SRGBToLinear(LinearToSRGB(hall) * scale);
                #endif
                }
                return half4(hall, 1.0);
            }
            ENDHLSL
        }
    }
}
