Shader "Rise Of The Boxes/Monolith/Water"
{
    // Still water around the tower: a flat colour, the sheen of the sky, thin ripples that travel outwards.
    // Colour and occlusion come from the vertices, everything else from the globals: there is nothing to set on the material.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "MonolithCommon.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float4 color : COLOR;
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #define WATER_ROUGHNESS 0.32

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                centroid float4 place : TEXCOORD0;              // see MonoShadowVertex
                float2 water : TEXCOORD1;                       // position on the water, in the frame of the camera
                centroid float4 albedo : TEXCOORD2;             // colour; baked sky visibility
                centroid float3 reach : TEXCOORD3;              // see MonoMistData
                centroid float4 backdrop : TEXCOORD4;           // backdrop behind this vertex; mist: power
                centroid float4 sky : TEXCOORD5;                // reflection of the sky; mist: radial maximum
                nointerpolation float4 ambient : TEXCOORD6;     // ambient light from above; mist: low maximum
                nointerpolation float4 lobe : TEXCOORD7;
                nointerpolation float4 halfDir : TEXCOORD8;     // see MonoLight; length of sun + view
                nointerpolation float3 sunDir : TEXCOORD9;
                nointerpolation float3 sun : TEXCOORD10;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                const float3 up = float3(0.0, 1.0, 0.0);
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);

                MonoLight light = MonoLightVertex(up, WATER_ROUGHNESS, 1.0);
                MonoMistData mist = MonoMistVertex(positionWS, output.positionCS);
                output.place = MonoShadowVertex(positionWS, up);
                output.water = MonoToCamera(positionWS).xz;
                output.albedo = float4(MonoSrgbToLinear(input.color.rgb), input.color.a);
                output.reach = mist.reach;
                output.backdrop = float4(mist.backdrop, mist.shape.x);
                output.sky = float4(light.sky, mist.shape.y);
                output.ambient = float4(light.ambient, mist.shape.z);
                output.lobe = MonoLobe(WATER_ROUGHNESS, light.fresnel);
                output.halfDir = float4(light.halfDir, light.halfLength);
                output.sunDir = light.sunDir;
                output.sun = light.sun;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // ripples: one ring every 0.7 cells, almost still beyond the shore
                float r = length(input.water), slope, wave;
                sincos(r * 9.0 - _MonoTime.x * 1.4, wave, slope);
                float crest = MonoSmooth01((wave * 0.5 - 0.43) / 0.07) * (1.0 - 0.8 * MonoSmooth01((r - 8.4) / 2.2));
                float3 normal = normalize(float3(input.water * (slope * 0.05 / max(r, 0.01)), 1.0)).xzy;

                float3 albedo = max(input.albedo.rgb, 0.0), direct = albedo, sky = input.sky.rgb;
                float nl = dot(normal, input.sunDir);
                UNITY_BRANCH
                if (MonoFullQuality())
                {
                    float nh = dot(normal, input.halfDir.xyz), nv = nh * input.halfDir.w - nl;
                    float3 view = input.halfDir.xyz * input.halfDir.w - input.sunDir;
                    direct += MonoSpecular(input.lobe, saturate(nl), nv, nh);
                    sky = MonoSky(normal, view, nv, WATER_ROUGHNESS) * _MonoState.z;
                }

                float3 color = direct * input.sun * (saturate(nl) * MonoShadow(input.place, MonoShadowSlope(float3(0.0, 1.0, 0.0), input.sunDir), input.positionCS.xy, true));
                color += (albedo * input.ambient.rgb * 0.92 + sky) * input.albedo.a + input.ambient.rgb * (crest * 0.05);
                float2 mist = MonoMistAmount(input.reach, float3(input.backdrop.w, input.sky.w, input.ambient.w));
                return MonoOutput(MonoMist(color, input.backdrop.rgb, mist));
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(Attributes input) : SV_POSITION
            {
                return TransformObjectToHClip(input.positionOS);
            }

            half Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(Attributes input) : SV_POSITION
            {
                return TransformObjectToHClip(input.positionOS);
            }

            half4 Frag() : SV_Target
            {
                return half4(0.0, 1.0, 0.0, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
