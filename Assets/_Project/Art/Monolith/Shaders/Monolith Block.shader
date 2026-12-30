Shader "Rise Of The Boxes/Monolith/Block"
{
    // Coloured blocks, the sphere and the row of dormant stones. One material per colour, shared by blocks and spheres.
    // Nothing is read from the renderer: column and row come from the position, everything else from the globals.
    //   - the glyph lights up when its row is set in _MonoLit;
    //   - after a game over the colour turns to stone in a wave that starts from the column where it ended;
    //   - a new row wakes up from the stone of the dormant one while it rises (_MonoTime.w);
    //   - the dormant row goes down by _MonoTime.w by itself: its transform never moves;
    //   - a block pushed outwards from the wall flashes, fully at 0.12 cells: the copies left behind by a broken group use it.
    // Mesh: z outwards, centred. UV0 local x, y. UV1.y kind: 0 block, 1 sphere, 2 dormant stone.
    Properties
    {
        [MainColor] _BaseColor("Colore dello smalto", Color) = (0.976, 0.831, 0.357, 1)
        [IntRange] _Glyph("Glifo (1 cerchio, 2 triangolo, 3 rombo, 4 croce, 5 stella, 6 esagono)", Range(1, 6)) = 1
        _StoneColor("Colore della pietra", Color) = (0.812, 0.788, 0.722, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "MonolithCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _StoneColor;
            float _Glyph;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 color : COLOR;
            float2 face : TEXCOORD0;
            float2 kind : TEXCOORD1;
        };

        struct Place
        {
            float3 positionWS;
            float3 normalWS;
            float3 local;       // position in the block, -0.5..0.5, z outwards
            float2 outward;     // from the axis of the tower, xz
            float foot;         // height of the lower side
            uint column;
            bool sphere;
            bool dormant;
        };

        Place PlaceVertex(Attributes input)
        {
            Place o;
            o.sphere = input.kind.y > 0.5 && input.kind.y < 1.5;
            o.dormant = input.kind.y > 1.5;
            o.positionWS = TransformObjectToWorld(input.positionOS);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            if (o.dormant)
            {
                // twenty stones in one mesh: each vertex finds its own
                o.column = MonoColumn(o.positionWS.xz);
                sincos(o.column * MONO_STEP, o.outward.y, o.outward.x);
                float across = dot(o.positionWS.xz, float2(o.outward.y, -o.outward.x));
                o.local = float3(across < 0.0 ? -abs(input.face.x) : abs(input.face.x), input.face.y,
                                 (dot(o.positionWS.xz, o.outward) - MONO_DORMANT_RADIUS) / MONO_DORMANT_SCALE);
                o.positionWS.y -= _MonoTime.w;
                o.foot = -1.0 - _MonoTime.w;
            }
            else
            {
                float4x4 m = GetObjectToWorldMatrix();
                o.column = MonoColumn(m._m03_m23);
                o.outward = normalize(m._m02_m22);
                o.local = input.positionOS;
                o.foot = m._m13 - 0.5 * length(m._m01_m11_m21);
            }
            return o;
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
                centroid float4 normal : TEXCOORD1;             // normal; highlight at the vertex
                float4 face : TEXCOORD2;                        // position from the centre of the face; depth in the block 0..1, height 0..1
                centroid float4 haze : TEXCOORD3;               // light added on top; how much of the surface the mist leaves
                centroid float4 ambient : TEXCOORD4;            // ambient light at the vertex; above 0 where there is no engraving
                centroid float4 sky : TEXCOORD5;                // reflection of the sky; fill of the dormant stones
                centroid float4 occlusion : TEXCOORD6;          // see MonoBlockOcclusion; light that a visible face never loses
                nointerpolation float4 base : TEXCOORD7;        // colour; engraving: change that follows the colour...
                nointerpolation float4 carved : TEXCOORD8;      // ...part that is added; part that follows its square
                nointerpolation float4 ink : TEXCOORD9;         // light of the engraving; half width of its walls
                nointerpolation float4 sunDir : TEXCOORD10;     // direction; length of sun + view
                nointerpolation float4 halfDir : TEXCOORD11;    // direction; glyph * 4
                nointerpolation float4 sun : TEXCOORD12;        // irradiance; toned ambient, x
                nointerpolation float4 tilt : TEXCOORD13;       // how the walls of the engraving turn the normal; toned ambient, y
                nointerpolation float4 lobe : TEXCOORD14;       // see MonoLobe
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                Place place = PlaceVertex(input);
                float3 local = place.local, normal = MonoToCamera(place.normalWS);
                float3 outward = MonoToCamera(float3(place.outward.x, 0.0, place.outward.y));
                float rough = place.sphere ? 0.34 : place.dormant ? 0.92 : 0.58, env = place.dormant ? 1.0 : 0.0;
                MonoLight light = MonoLightVertex(normal, rough, env);
                output.positionCS = TransformWorldToHClip(place.positionWS);

                // awake or stone
                float3 enamel = place.dormant ? MonoSrgbToLinear(input.color.rgb) : _BaseColor.rgb;
                float dead = 0.0, glow = 0.0, tone = 1.0, lift = saturate(_MonoTime.w);
                if (!place.sphere && !place.dormant)
                {
                    float variety = frac(place.column * 0.6180340 + place.foot * 0.7548777);
                    tone = 1.0 + (abs(variety * 2.0 - 1.0) - 0.5) * 0.07;
                    float row = floor(place.foot + lift + 0.5), away = MonoColumnDistance(place.column, _MonoTime.z);
                    dead = saturate((_MonoTime.y - 0.25 - away * 0.05 - (MONO_ROWS - place.foot) * 0.028) / 0.45);
                    dead = row < 0.5 ? max(dead, pow(lift, 0.3333)) : dead;
                    uint rows = uint(_MonoLit[place.column] + 0.5);
                    glow = row >= 0.0 && ((rows >> uint(max(row, 0.0))) & 1u) != 0u ? 0.75 : 0.0;
                    float pushed = length(GetObjectToWorldMatrix()._m03_m23) - MONO_RADIUS;
                    glow = pushed > 0.002 ? 0.75 + 1.6 * saturate(pushed / 0.12) : glow;
                }
                output.base.rgb = lerp(enamel, _StoneColor.rgb * 0.82, dead) * tone;

                // engraving: carved darker in the light enamels, inlaid lighter in the dark ones
                float dark = place.dormant ? 0.0 : (1.0 - MonoSmooth01((dot(enamel, kMonoLuma) - 0.2) / 0.04)) * (1.0 - dead);
                float3 mixing = lerp(lerp(float3(0.2, 0.42, 0.0), float3(0.5, 0.0, 0.5), dark), float3(0.55, 0.0, 0.0), dead);
                mixing = place.dormant ? float3(0.62, 0.0, 0.0) : mixing;
                mixing = lerp(float3(1.0, 0.0, 0.0), mixing, place.sphere ? 0.92 : 1.0);
                float lit = saturate(glow) * 0.55;
                output.base.a = mixing.x * (1.0 - lit) - 1.0;
                output.carved = float4(mixing.z * (1.0 - lit) * float3(1.0, 0.94, 0.84) + lit * float3(1.0, 0.97, 0.90), mixing.y * (1.0 - lit));
                output.ink.rgb = place.dormant ? MonoGlow(1) : lerp(enamel, float3(1.0, 0.95, 0.84), 0.72) * (glow * 1.15);
                output.ink.a = place.sphere ? 0.010 : 0.013;

                // light of the glow on the edges, and mist
                float facing = saturate(dot(normal, light.halfDir) * light.halfLength - dot(normal, light.sunDir)), rim = 1.0 - facing;
                MonoMistData mist = MonoMistVertex(place.positionWS, output.positionCS);
                float2 covered = MonoMistAmount(mist.reach, mist.shape);
                output.haze.rgb = enamel * (glow * (0.1 + 0.7 * rim * rim * rim)) + MonoMist(0.0, mist.backdrop, covered);
                output.haze.a = (1.0 - covered.x) * (1.0 - covered.y) * (place.dormant ? 1.0 : lerp(MonoSideLift(place.sphere ? outward.x : normal.x), 1.0, dead));

                bool next = dot(place.positionWS.xz, float2(place.outward.y, -place.outward.x)) < 0.0;
                output.occlusion.xyz = MonoBlockOcclusion(place.sphere, place.column, place.foot, next, float3(dot(normal.xz, float2(-outward.z, outward.x)), normal.y, dot(normal, outward)), local.z);
                output.occlusion.w = 0.3 * (1.0 - env) * facing;

                output.place = MonoShadowVertex(place.positionWS, place.normalWS);
                output.place.w *= lerp(0.58, 1.0, env);             // an enamel keeps 0.42 of the sun in the shadow
                output.lobe = MonoLobe(rough, light.fresnel);
                output.normal.xyz = normal;
                output.normal.w = MonoSpecular(output.lobe, saturate(dot(normal, light.sunDir)), facing, saturate(dot(normal, light.halfDir)));
                float2 p = local.xy * (place.sphere ? 1.28 : 1.0);
                output.face = float4(p, local.z + 0.5, place.sphere ? 0.6505 : local.y + 0.5);
                output.ambient = float4(light.ambient, place.sphere ? -4.0 * local.z : 10.0 * (0.72 - dot(normal, outward)));
                output.sky = float4(light.sky, place.dormant ? (_MonoState.x + 0.005 - local.y - 0.5) / 0.025 : 1.0);
                output.sunDir = float4(light.sunDir, light.halfLength);
                output.halfDir = float4(light.halfDir, place.dormant ? 0.0 : 4.0 * floor(_Glyph + 0.5));
                output.sun = float4(light.sun, light.tone.x);
                output.tilt = float4(0.95 * float3(-outward.z, 1.0, outward.x), light.tone.y);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // distance from the edges of the front face, depth and height in the block
                float4 s = MonoSmooth01(abs(input.face.xwzw) * float4(5.5556, -5.0, 1.0, 1.0) + float4(-1.8889, 1.0, 0.0, 0.0));
                float ao = input.occlusion.x + input.occlusion.y * s.z - input.occlusion.z * (s.x + s.y);
                float3 albedo = input.base.rgb * (0.9 + 0.14 * s.w);

                // engraving, one pixel soft
                float d = MonoGlyph(int(input.halfDir.w), input.face.xy);
                float2 slope = float2(ddx(d), ddy(d));
                d = max(d, input.ambient.w);
                float soft = 1.0 / ((abs(slope.x) + abs(slope.y)) * 1.162 + 1e-5), inside = saturate(0.5 - d * soft);
                albedo += (albedo * (input.base.w + input.carved.w * albedo) + input.carved.rgb) * inside;

                float3 normal = input.normal.xyz, ambient = input.ambient.rgb;
                float highlight = input.normal.w, nl;
                UNITY_BRANCH
                if (MonoFullQuality())
                {
                    // the walls of the engraving turn the normal along the gradient of the distance
                    float wall = saturate(1.1455 + (input.ink.w - abs(d + input.ink.w)) * soft * 1.3333);
                    float4 across = float4(ddx(input.face.xy), ddy(input.face.xy));
                    float area = across.x * across.w - across.z * across.y;
                    float2 g = (across.wx * slope - across.yz * slope.yx) * (area / max(area * area, 1e-20) * wall);
                    normal = normalize(normal - input.tilt.xyz * g.xyx);
                    nl = dot(normal, input.sunDir.xyz);
                    float nh = dot(normal, input.halfDir.xyz), nv = nh * input.sunDir.w - nl;
                    nl = max(nl, 0.0);
                    highlight = MonoSpecular(input.lobe, nl, nv, nh);
                    ambient = MonoAmbientCube(normal);
                    ambient = ambient * input.sun.w + dot(ambient, kMonoLuma) * input.tilt.w;
                }
                else
                    nl = saturate(dot(normal, input.sunDir.xyz));

                float light = max(nl, input.occlusion.w) * MonoShadow(input.place, MonoShadowSlope(input.normal.xyz, input.sunDir.xyz), input.positionCS.xy, false);
                float3 color = (albedo + highlight * (1.0 - inside)) * input.sun.rgb * light + (albedo * ambient * 0.92 + input.sky.rgb) * ao;
                return MonoOutput(color * input.haze.w + input.haze.rgb + input.ink.rgb * (inside * saturate(input.sky.w)));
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

            float4 Vert(Attributes input) : SV_POSITION
            {
                Place place = PlaceVertex(input);
                return MonoShadowCasterPosition(place.positionWS, place.normalWS);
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
                return TransformWorldToHClip(PlaceVertex(input).positionWS);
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
                output.positionCS = TransformWorldToHClip(PlaceVertex(input).positionWS);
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
