Shader "Rise Of The Boxes/Monolith/Chip"
{
    // Chips of enamel that fly off a broken block. For a Particle System in Mesh mode, with or without GPU instancing.
    // Particle colour rgb: the enamel; alpha: how much it shines by itself. The chips are small and flat, so only the
    // shadow is read per pixel. No mist: they live a few cells away from the tower.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "MonolithCommon.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/Particles/ParticlesInstancing.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // The same as GetParticleColor in Particles.hlsl of the Core package. That file also brings the keywords of foveated
        // rendering, which mean nothing here and leave a warning in every build.
        half4 ChipColor(half4 color)
        {
        #if defined(UNITY_PARTICLE_INSTANCING_ENABLED) && !defined(UNITY_PARTICLE_INSTANCE_DATA_NO_COLOR)
            color = lerp(half4(1.0, 1.0, 1.0, 1.0), color, unity_ParticleUseMeshColors);
            color *= half4(UnpackFromR8G8B8A8(unity_ParticleInstanceData[unity_InstanceID].color));
        #endif
            return color;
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
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:ParticleInstancingSetup

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                centroid float4 place : TEXCOORD0;      // see MonoShadowVertex
                centroid float3 sunlit : TEXCOORD1;     // light of the sun
                centroid float3 color : TEXCOORD2;      // everything else
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = GetParticleVertexPositionInputs(input.positionOS).positionWS;
                float3 normalWS = GetParticleVertexNormalInputs(input.normalOS).normalWS;
                float4 enamel = ChipColor(input.color);
                output.positionCS = TransformWorldToHClip(positionWS);

                const float rough = 0.55;
                float3 normal = MonoToCamera(normalWS);
                MonoLight light = MonoLightVertex(normal, rough, 0.0);
                float nl = saturate(dot(normal, light.sunDir)), nh = saturate(dot(normal, light.halfDir));
                float nv = saturate(dot(normal, light.halfDir) * light.halfLength - dot(normal, light.sunDir));
                float3 direct = enamel.rgb + MonoSpecular(MonoLobe(rough, light.fresnel), nl, nv, nh);
                output.sunlit = direct * light.sun * max(nl, 0.3 * nv);
                output.color = enamel.rgb * light.ambient * 0.92 + light.sky + enamel.rgb * enamel.a;
                output.place = MonoShadowVertex(positionWS, normalWS);
                output.place.w *= 0.58;                 // an enamel keeps 0.42 of the sun in the shadow
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return MonoOutput(input.color + input.sunlit * MonoShadow(input.place, 0.0, input.positionCS.xy, false));
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:ParticleInstancingSetup

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return MonoShadowCasterPosition(GetParticleVertexPositionInputs(input.positionOS).positionWS, GetParticleVertexNormalInputs(input.normalOS).normalWS);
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
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:ParticleInstancingSetup

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return GetParticleVertexPositionInputs(input.positionOS).positionCS;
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
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:ParticleInstancingSetup

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = GetParticleVertexPositionInputs(input.positionOS).positionCS;
                output.normalWS = GetParticleVertexNormalInputs(input.normalOS).normalWS;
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
