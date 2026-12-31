Shader "Rise Of The Boxes/Monolith/Backdrop"
{
    // Gradient of the sky with its sun or moon, behind everything. Any quad will do: its corners go to the corners of the
    // picture, wherever its transform is. Its bounds must stay inside the view, or the camera drops it.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Plane" }

        Pass
        {
            Name "Backdrop"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "MonolithCommon.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = float4(sign(positionOS.xy), UNITY_RAW_FAR_CLIP_VALUE, 1.0);
                output.uv = MonoScreenUV(output.positionCS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 color = MonoBackdrop(input.uv);
                float disc = 1.0 - MonoSmooth01((MonoDiscDistance(input.uv) - _MonoDisc.z) / 0.0024 + 0.5);
                color = lerp(color, _MonoDiscColor.rgb, _MonoDisc.w * disc) + MonoHalo(input.uv);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
