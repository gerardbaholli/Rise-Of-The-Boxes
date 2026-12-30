Shader "Rise Of The Boxes/Monolith/Mark"
{
    // Marks of light on the wall: rings, frames, dust, thin lines. MarkBatch draws all of them with one mesh.
    // POSITION world corner. COLOR linear colour, may be above 1; alpha opacity, not premultiplied.
    // UV0.xy position in the mark -1..1, z shape, w parameter:
    //   0 ring (half thickness)              1 four open corners (half thickness)   2 closed frame (half thickness)
    //   3 soft disc                          4 ring of energy (progress 0..1)       5 small rhombus
    //   6 thin vertical line (half width)
    // Shapes 3 and 4 add light, the others cover what is behind them.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Mark"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "MonolithCommon.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color : COLOR;
                float4 mark : TEXCOORD0;
            };

            // Every shape is a box with round corners, hollow or full: a ring is a box whose corners are as round as the box is wide.
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 p : TEXCOORD0;
                nointerpolation float4 box : TEXCOORD1;     // half size without the corners, radius of the corners, how much is left in the middle
                nointerpolation float4 look : TEXCOORD2;    // thickness inside, half thickness outside, soft disc or not, how much it covers
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                float2 p = input.mark.xy;
                uint shape = uint(input.mark.z + 0.5);
                float f = input.mark.w, open = -99.0;
                float3 box;
                float4 look = float4(f, f, 0.0, 1.0);
                if (shape == 0u)
                    box = float3(0.0, 0.0, 0.8);
                else if (shape == 1u)
                {
                    box = float3(0.70, 0.70, 0.12);
                    open = 0.42;
                }
                else if (shape == 2u)
                    box = float3(0.66, 0.66, 0.16);
                else if (shape == 3u)
                {
                    box = float3(2.0, 2.0, 0.0);
                    look = float4(99.0, 0.0, 1.0, 0.0);
                }
                else if (shape == 4u)
                {
                    box = float3(0.0, 0.0, lerp(0.12, 0.92, f));
                    look = float4(0.09 * (1.0 - f) + 0.004, 0.09 * (1.0 - f) + 0.004, 0.0, 0.0);
                    output.color.a *= (1.0 - f) * (1.0 - 0.3 * f);
                }
                else if (shape == 5u)
                {
                    p = float2(p.x + p.y, p.x - p.y) * 0.70710678;
                    box = float3(0.42426407, 0.42426407, 0.0);
                    look = float4(99.0, 0.0, 0.0, 1.0);
                }
                else
                {
                    box = float3(f, 0.98, 0.0);
                    look = float4(99.0, 0.0, 0.0, 1.0);
                }
                output.p = p;
                output.box = float4(box, open);
                output.look = look;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = abs(input.p), q = p - input.box.xy;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - input.box.z;
                d = max(max(d - input.look.y, -d - input.look.x), input.box.w - min(p.x, p.y));

                float soft = 1.0 - MonoSmooth01(length(input.p));
                float m = 1.0 - MonoSmooth01(0.5 * d / max(fwidth(d), 0.004) + 0.5);
                m *= input.color.a * lerp(1.0, soft * soft, input.look.z);
                clip(m - 0.003);
                return half4(input.color.rgb * m, m * input.look.w);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
