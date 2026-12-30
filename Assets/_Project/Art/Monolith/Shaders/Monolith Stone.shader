Shader "Rise Of The Boxes/Monolith/Stone"
{
    // Tower, pointer, terrain, trees, rocks, ruins, mountains, clouds. Colour and occlusion come from the vertices,
    // light and mist from the globals: there is nothing to set on the material.
    // COLOR rgb albedo (sRGB), a baked sky visibility. UV0 roughness, glow channel / 8. UV1 sway, unused.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "MonolithCommon.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 color : COLOR;
            float2 surface : TEXCOORD0;
            float2 motion : TEXCOORD1;
        };

        float3 StonePosition(Attributes input)
        {
            return MonoSway(TransformObjectToWorld(input.positionOS), input.motion.x);
        }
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

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                centroid float4 place : TEXCOORD0;              // see MonoShadowVertex
                centroid float4 normal : TEXCOORD1;             // normal; baked sky visibility
                centroid float4 albedo : TEXCOORD2;             // colour; how much the lit line darkens it
                centroid float4 glow : TEXCOORD3;               // colour of the line; where it is lit
                centroid float4 reach : TEXCOORD4;              // see MonoMistData; gradient along the line
                centroid float4 backdrop : TEXCOORD5;           // backdrop behind this vertex; mist: power
                centroid float4 ambient : TEXCOORD6;            // ambient light at the vertex; mist: radial maximum
                centroid float4 sky : TEXCOORD7;                // reflection of the sky; mist: low maximum
                centroid float4 lobe : TEXCOORD8;
                nointerpolation float4 halfDir : TEXCOORD9;     // see MonoLight; length of sun + view
                nointerpolation float3 sunDir : TEXCOORD10;
                nointerpolation float3 sun : TEXCOORD11;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = StonePosition(input);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 normal = MonoToCamera(normalWS);
                output.positionCS = TransformWorldToHClip(positionWS);

                MonoLight light = MonoLightVertex(normal, input.surface.x, 1.0);
                MonoGlowLine glow = MonoGlowVertex(uint(input.surface.y * 8.0 + 0.5), positionWS);
                MonoMistData mist = MonoMistVertex(positionWS, output.positionCS);
                output.place = MonoShadowVertex(positionWS, normalWS);
                output.normal = float4(normal, input.color.a);
                output.albedo = float4(MonoSrgbToLinear(input.color.rgb), glow.dial);
                output.glow = float4(glow.color, glow.edge.x);
                output.reach = float4(mist.reach, glow.edge.y);
                output.backdrop = float4(mist.backdrop, mist.shape.x);
                output.ambient = float4(light.ambient, mist.shape.y);
                output.sky = float4(light.sky, mist.shape.z);
                output.lobe = MonoLobe(input.surface.x, light.fresnel);
                output.halfDir = float4(light.halfDir, light.halfLength);
                output.sunDir = light.sunDir;
                output.sun = light.sun;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normal.xyz);
                float2 lit = MonoSmooth01(float2(input.glow.w, input.reach.w));
                float3 albedo = max(input.albedo.rgb, 0.0) * (1.0 - input.albedo.w * lit.x);
                float3 emission = input.glow.rgb * (lit.x * (0.55 + 0.45 * lit.y));

                float nl = dot(normal, input.sunDir);
                float3 direct = albedo, ambient = input.ambient.rgb;
                UNITY_BRANCH
                if (MonoFullQuality())
                {
                    float nh = dot(normal, input.halfDir.xyz);
                    direct += MonoSpecular(input.lobe, saturate(nl), nh * input.halfDir.w - nl, nh);
                    ambient = MonoAmbientCube(normal) * _MonoState.z;
                }

                float3 color = direct * input.sun * (saturate(nl) * MonoShadow(input.place, MonoShadowSlope(input.normal.xyz, input.sunDir), input.positionCS.xy, true));
                color += (albedo * ambient * 0.92 + input.sky.rgb) * input.normal.w;
                float2 mist = MonoMistAmount(input.reach.xyz, float3(input.backdrop.w, input.ambient.w, input.sky.w));
                return MonoOutput(MonoMist(color, input.backdrop.rgb, mist) + emission);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float4 Vert(Attributes input) : SV_POSITION
            {
                return MonoShadowCasterPosition(StonePosition(input), TransformObjectToWorldNormal(input.normalOS));
            }

            half4 Frag() : SV_Target
            {
                return 0.0;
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
                return TransformWorldToHClip(StonePosition(input));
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

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(StonePosition(input));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
