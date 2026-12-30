#ifndef MONOLITH_COMMON_INCLUDED
#define MONOLITH_COMMON_INCLUDED

// Shared code of the six "Rise Of The Boxes/Monolith" shaders: globals, light, mist, glyphs.
//
// The look is one directional light with URP soft shadows, an ambient cube that turns with the camera, baked sky
// visibility, and a mist that dissolves every distant thing into the backdrop. Exposure, tone mapping, bloom,
// saturation and vignette belong to the Volume.
//
// Two costs, one look. Full: light per pixel. Light: the smooth terms come from the vertices. The second one is used
// when the soft shadows are set to Low, hard or absent (see MonoFullQuality).

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

// ---------------------------------------------------------------------------------------------------------------------
// Globals. MonolithDirector is the only writer. Every colour is LINEAR and already multiplied by its intensity:
// send Color.linear through SetGlobalVector / SetGlobalVectorArray, never through SetGlobalColor.
// With no Director alive (_MonoTone.y == 0) the shaders fall back to the valley's own numbers, written below.
// ---------------------------------------------------------------------------------------------------------------------

float4 _MonoCamDir;         // xyz: unit vector towards the camera (-camera.transform.forward)
float4 _MonoCamRight;       // xyz: camera.transform.right, horizontal
float4 _MonoAmb[6];         // ambient cube: right, left, up, down, front (towards the camera), back
float4 _MonoBg[4];          // backdrop gradient, from the bottom of the picture to the top
float4 _MonoBgStop;         // heights of the four colours, 0 = bottom, 1 = top
float4 _MonoDisc;           // sun or moon: xy centre in the picture (0..1, y up), z radius in picture heights, w opacity (0 = none)
float4 _MonoDiscColor;
float4 _MonoFog;            // radial mist: x start radius, y end radius, z power, w maximum
float4 _MonoFogY;           // low mist: x height where it starts, y height where it is full, z maximum, w radius where it begins
float4 _MonoFogColor;       // tint of the low mist
float4 _MonoGlow[8];        // colour of each glow channel, see MonoGlowVertex
float4 _MonoWarn[3];        // calm, warning, critical
float _MonoHeights[20];     // cells in each column, by the game's column index
float _MonoLit[20];         // bit mask per column: bit r = the block in row r belongs to the group that would break
float4 _MonoAim;            // x: top of the active column (minus the rise lift), y: strength 0..1, z: phase of the danger ring, 0..2 pi
float _MonoActive;          // index of the active column (float)
float4 _MonoState;          // x: progress of the next row 0..1, y: smoothed danger 0..2, z: dimming of the scenery 0..1, w: wind
float4 _MonoTime;           // x: visual time in seconds, y: seconds since the game over or -1, z: column where it ended, w: rise lift 1..0
float4 _MonoTone;           // x: how neutral the light on the enamels is 0..1, y: gain on the enamels (never 0 while a Director is alive), z: lift of the enamels on the shaded side

static const float3 kMonoAmb[6] =
{
    float3(0.18313, 0.22821, 0.38791), float3(0.46079, 0.36153, 0.29860), float3(0.37438, 0.46089, 0.53275),
    float3(0.18315, 0.15630, 0.13356), float3(0.29860, 0.34334, 0.41940), float3(0.14161, 0.19647, 0.28243)
};
static const float3 kMonoBg[4] =
{
    float3(0.71569, 0.79910, 0.76052), float3(0.59720, 0.72306, 0.72306), float3(0.43966, 0.60383, 0.65837), float3(0.31399, 0.47932, 0.57758)
};
static const float4 kMonoBgStop = float4(0.0, 0.40, 0.78, 1.08);
static const float4 kMonoFog = float4(18.0, 40.0, 1.15, 0.94);
static const float4 kMonoFogY = float4(-3.4, -8.5, 0.95, 12.0);
static const float3 kMonoFogColor = float3(0.82279, 0.87137, 0.83880);
static const float3 kMonoGlow[8] =
{
    float3(0.0, 0.0, 0.0), float3(2.10000, 1.41213, 0.65938), float3(1.60000, 1.43403, 1.14511), float3(0.0, 0.0, 0.0),
    float3(0.0, 0.0, 0.0), float3(1.15430, 0.28062, 0.14551), float3(1.50000, 1.00866, 0.47098), float3(1.10000, 0.98590, 0.78726)
};
static const float3 kMonoLuma = float3(0.2126, 0.7152, 0.0722);

#define MONO_COLUMNS 20u
#define MONO_ROWS 13.0
#define MONO_RADIUS 4.0                 // GridSystem places the columns here
#define MONO_STEP 0.314159265           // 18 degrees
#define MONO_DORMANT_SCALE 0.94         // the dormant stones are a little smaller than the blocks...
#define MONO_DORMANT_RADIUS 3.9         // ...and sit a little deeper
#define MONO_NORMAL_OFFSET 0.035        // the shadow is read a little above the surface

bool MonoHasDirector() { return _MonoTone.y > 0.0; }
float3 MonoAmb(uint i) { return MonoHasDirector() ? _MonoAmb[i].rgb : kMonoAmb[i]; }
float3 MonoGlow(uint i) { return MonoHasDirector() ? _MonoGlow[i].rgb : kMonoGlow[i]; }
float2 MonoToneParams() { return MonoHasDirector() ? _MonoTone.xy : float2(0.75, 1.02); }
float MonoLift() { return MonoHasDirector() ? _MonoTone.z : 0.9; }
float MonoEnvDim() { return MonoHasDirector() ? _MonoState.z : 1.0; }

// ---------------------------------------------------------------------------------------------------------------------
// Small tools
// ---------------------------------------------------------------------------------------------------------------------

float MonoSmooth01(float t) { t = saturate(t); return t * t * (3.0 - 2.0 * t); }
float2 MonoSmooth01(float2 t) { t = saturate(t); return t * t * (3.0 - 2.0 * t); }
float3 MonoSmooth01(float3 t) { t = saturate(t); return t * t * (3.0 - 2.0 * t); }
float4 MonoSmooth01(float4 t) { t = saturate(t); return t * t * (3.0 - 2.0 * t); }

// Every solid surface ends here. With MSAA a pixel on the edge of a thin bevel may be shaded outside its triangle, where the values of
// the vertices go anywhere: that is why they are "centroid" in the shaders. A colour below zero is a black dot, and the bloom spreads
// anything that is not a number: neither gets out of here.
half4 MonoOutput(float3 color) { return half4(min(max(color, 0.0), 64.0), 1.0); }

float3 MonoSrgbToLinear(float3 c) { return c <= 0.04045 ? c / 12.92 : pow(abs(c + 0.055) / 1.055, 2.4); }

// Same formula as GridSystem: column c stands at azimuth 18 * c degrees, (4 cos a, y, 4 sin a).
float MonoAzimuth(float2 xz) { return atan2(xz.y, dot(xz, xz) > 1e-6 ? xz.x : 1.0); }
uint MonoColumn(float2 xz) { return uint(floor(MonoAzimuth(xz) / MONO_STEP + 0.5) + 20.0) % MONO_COLUMNS; }
uint MonoWrap(int column) { return uint(column + 20) % MONO_COLUMNS; }

// Smallest distance between two columns, around the ring.
float MonoColumnDistance(float a, float b) { float d = abs(a - b); return min(d, 20.0 - d); }

// Light, normals and view are compared in the frame of the camera: x to the right of the picture, y up, z towards the camera.
// There the ambient cube needs no dot product, and most of the vectors are the same for the whole frame.
float3 MonoToCamera(float3 v)
{
    float3 right = MonoHasDirector() ? _MonoCamRight.xyz : UNITY_MATRIX_V[0].xyz;
    return float3(dot(v.xz, right.xz), v.y, v.x * right.z - v.z * right.x);
}
float3 MonoViewCamera() { return MonoToCamera(MonoHasDirector() ? _MonoCamDir.xyz : UNITY_MATRIX_V[2].xyz); }

// Wind on trees and grass. The minus signs keep the kit's motion in Unity's mirrored z.
float3 MonoSway(float3 positionWS, float sway)
{
    float s = sway * _MonoState.w, t = _MonoTime.x;
    positionWS.x += s * 0.09 * sin(t * 1.1 + positionWS.x * 0.31 - positionWS.z * 0.23);
    positionWS.z -= s * 0.05 * cos(t * 0.9 - positionWS.z * 0.27);
    return positionWS;
}

// ---------------------------------------------------------------------------------------------------------------------
// Light
// ---------------------------------------------------------------------------------------------------------------------

// The sun stays on the left of the picture: the faces of the blocks turned to the right get brighter, so their colours stay
// readable. side: normal . camera right for a block, column direction . camera right for the sphere, which keeps its own shading.
float MonoSideLift(float side) { return 1.0 + MonoLift() * MonoSmooth01((side + 0.35) / 1.35); }

// env: 1 = scenery, 0 = enamels. The enamels get a neutral light, so a colour is the same colour all around the tower.
float3 MonoToned(float3 c, float env)
{
    float2 tone = MonoToneParams();
    return lerp(c, dot(c, kMonoLuma), (1.0 - env) * tone.x) * lerp(tone.y, 1.0, env);
}

// Ambient cube, n in the frame of the camera. The vector may have any length: divide by its square when it is not 1.
float3 MonoAmbientCube(float3 n)
{
    float3 w = n * n;
    return w.x * (n.x > 0.0 ? _MonoAmb[0].rgb : _MonoAmb[1].rgb)
         + w.y * (n.y > 0.0 ? _MonoAmb[2].rgb : _MonoAmb[3].rgb)
         + w.z * (n.z > 0.0 ? _MonoAmb[4].rgb : _MonoAmb[5].rgb);
}
float3 MonoAmbientCubeVertex(float3 n)
{
    float3 w = n * n;
    return w.x * MonoAmb(n.x > 0.0 ? 0u : 1u) + w.y * MonoAmb(n.y > 0.0 ? 2u : 3u) + w.z * MonoAmb(n.z > 0.0 ? 4u : 5u);
}

// Highlight of the sun, GGX. The constants depend on the roughness only: x = k, y = a2 - 1, z = strength, w = ceiling.
float4 MonoLobe(float rough, float fresnel)
{
    float al = rough * rough, a2 = al * al, fade = 1.0 - rough * 0.55;
    return float4(al * 0.5, a2 - 1.0, a2 * 0.25 * fresnel * fade, 4.0 * fade);
}
float MonoSpecular(float4 lobe, float nl, float nv, float nh)
{
    float d = nh * nh * lobe.y + 1.0;
    float2 g = float2(nl, max(nv, 0.05)) * (1.0 - lobe.x) + lobe.x;
    return min(lobe.z / (d * d * g.x * g.y), lobe.w);
}

// The sky seen in the surface: a few per cent of the light. n and view in the frame of the camera, nv = n.view.
float3 MonoSkyVertex(float3 n, float3 view, float nv, float rough)
{
    float f = 0.025 + 0.4 * pow(1.0 - saturate(nv), 5.0) * (1.0 - rough);
    return MonoAmbientCubeVertex(normalize(n * (2.0 * nv + rough) - view)) * f;
}
float3 MonoSky(float3 n, float3 view, float nv, float rough)
{
    float f = 0.025 + 0.4 * pow(1.0 - saturate(nv), 5.0) * (1.0 - rough);
    return MonoAmbientCube(normalize(n * (2.0 * nv + rough) - view)) * f;
}

// What the vertex shader prepares for the light. Directions are in the frame of the camera.
struct MonoLight
{
    float3 sunDir;
    float3 halfDir;         // between the sun and the camera
    float halfLength;       // length of sun + view: N.V = N.H * halfLength - N.L
    float3 sun;             // irradiance of the sun, toned and dimmed
    float fresnel;          // of the sun in the direction of the camera
    float2 tone;            // toned ambient = rgb * x + luma * y
    float3 ambient;         // ambient light at the vertex, toned and dimmed
    float3 sky;             // reflection of the sky at the vertex, toned and dimmed
};

MonoLight MonoLightVertex(float3 normal, float rough, float env)
{
    MonoLight o;
    float3 view = MonoViewCamera();
    float2 tone = MonoToneParams();
    float dim = lerp(1.0, MonoEnvDim(), env), neutral = (1.0 - env) * tone.x;
    o.sunDir = MonoToCamera(_MainLightPosition.xyz);
    o.halfLength = max(length(o.sunDir + view), 1e-3);
    o.halfDir = (o.sunDir + view) / o.halfLength;
    o.sun = MonoToned(_MainLightColor.rgb, env) * dim;
    o.fresnel = 0.04 + 0.96 * pow(1.0 - saturate(dot(view, o.halfDir)), 5.0);
    o.tone = float2(1.0 - neutral, neutral) * (lerp(tone.y, 1.0, env) * dim);
    o.ambient = MonoToned(MonoAmbientCubeVertex(normal), env) * dim;
    o.sky = MonoToned(MonoSkyVertex(normal, view, dot(normal, view), rough), env) * dim;
    return o;
}

// ---------------------------------------------------------------------------------------------------------------------
// Backdrop and mist
// ---------------------------------------------------------------------------------------------------------------------

float3 MonoGradient(float t, float3 c0, float3 c1, float3 c2, float3 c3, float4 stops)
{
    float3 s = MonoSmooth01((t - stops.xyz) / (stops.yzw - stops.xyz));
    return lerp(lerp(lerp(c0, c1, s.x), c2, s.y), c3, s.z);
}

float MonoAspect() { return _ScaledScreenParams.x / _ScaledScreenParams.y; }
float MonoDiscDistance(float2 uv) { return length((uv - _MonoDisc.xy) * float2(MonoAspect(), 1.0)); }

// uv: 0..1 on the picture, y = 0 at the bottom.
float3 MonoBackdrop(float2 uv)
{
    if (!MonoHasDirector())
        return MonoGradient(uv.y, kMonoBg[0], kMonoBg[1], kMonoBg[2], kMonoBg[3], kMonoBgStop);
    return MonoGradient(uv.y, _MonoBg[0].rgb, _MonoBg[1].rgb, _MonoBg[2].rgb, _MonoBg[3].rgb, _MonoBgStop);
}
float3 MonoHalo(float2 uv) { return _MonoDiscColor.rgb * (_MonoDisc.w * 0.16 * exp(-5.0 * MonoDiscDistance(uv))); }

float2 MonoScreenUV(float4 positionCS)
{
    float2 uv = positionCS.xy / positionCS.w;
    return float2(uv.x, uv.y * _ProjectionParams.x) * 0.5 + 0.5;
}

// The vertices carry the plain distances and the colour of the backdrop behind them (it changes slowly), the pixel shapes
// them. A disc in the sky is drawn by the backdrop only: solid things hide it, its halo reaches the mist.
struct MonoMistData
{
    float3 reach;           // radial, height and inner radius, not clamped
    float3 shape;           // power of the radial mist, its maximum, maximum of the low mist
    float3 backdrop;
};

MonoMistData MonoMistVertex(float3 positionWS, float4 positionCS)
{
    MonoMistData o;
    float4 radial = MonoHasDirector() ? _MonoFog : kMonoFog, low = MonoHasDirector() ? _MonoFogY : kMonoFogY;
    float r = length(positionWS.xz);
    float2 uv = MonoScreenUV(positionCS);
    o.reach = float3((r - radial.x) / (radial.y - radial.x), (low.x - positionWS.y) / (low.x - low.y), (r - low.w) / 6.0);
    o.shape = float3(radial.zw, low.z);
    o.backdrop = MonoBackdrop(uv) + MonoHalo(uv);
    return o;
}

// x: how much of the backdrop covers the point because it is far; y: how much low mist covers it.
float2 MonoMistAmount(float3 reach, float3 shape)
{
    reach = saturate(reach);
    return float2(pow(reach.x, shape.x) * shape.y, reach.y * shape.z * (reach.z * reach.z * (3.0 - 2.0 * reach.z)));
}

float3 MonoMist(float3 c, float3 backdrop, float2 amount)
{
    c = lerp(c, lerp(backdrop, MonoHasDirector() ? _MonoFogColor.rgb : kMonoFogColor, 0.35), amount.y);
    return lerp(c, backdrop, amount.x);
}

// ---------------------------------------------------------------------------------------------------------------------
// Shadow of the sun
// ---------------------------------------------------------------------------------------------------------------------

// Light per pixel comes with Medium or High soft shadows and needs a Director. On a PC the quality is a number, known only while
// drawing: 1 low, 2 medium, 3 high.
bool MonoFullQuality()
{
    if (!MainLightShadowsAvailable() || !SoftShadowsAvailable() || _SHADOWS_SOFT_LOW)
        return false;
    return (!_SHADOWS_SOFT || _MainLightShadowParams.y > 1.5) && MonoHasDirector();
}

// xyz: where to read the shadow, in the map for a single cascade, else in the world; w: strength, down to 0 at the shadow distance.
float4 MonoShadowVertex(float3 positionWS, float3 normalWS)
{
    float4 o = float4(positionWS, 0.0);
    if (!_MAIN_LIGHT_SHADOWS_SCREEN)
        o.xyz += normalWS * MONO_NORMAL_OFFSET;
    #if defined(_MAIN_LIGHT_SHADOWS)
        o.xyz = TransformWorldToShadowCoord(o.xyz, false).xyz;
    #endif
    if (MainLightShadowsAvailable())
        o.w = _MainLightShadowParams.x * (1.0 - GetMainLightShadowFade(positionWS));
    return o;
}

// The edge of every shadow is a disc this wide in the world, like the sun of the prototype: the softness does not depend on the
// resolution of the shadow map, on the cascade or on the quality level, which only decides how many times the map is read.
#define MONO_SHADOW_SOFTNESS 0.4

// Every fourth point of a spiral. The four pixels of a square turn it by 0, 1, 2 and 3 golden angles: together they read the whole
// spiral, so that few samples do not draw the edge of a shadow as a staircase.
static const float2 kMonoDisc16[16] =
{
    float2(0.1661, 0.0606), float2(-0.2649, -0.1535), float2(0.3023, 0.2547), float2(-0.2997, -0.3591),
    float2(0.2637, 0.4601), float2(-0.1985, -0.5517), float2(0.1081, 0.6282), float2(0.0032, -0.6846),
    float2(-0.1303, 0.7171), float2(0.2677, -0.7225), float2(-0.4095, 0.6990), float2(0.5494, -0.6457),
    float2(-0.6813, 0.5631), float2(0.7991, -0.4529), float2(-0.8973, 0.3180), float2(0.9708, -0.1621)
};
static const float2 kMonoDisc9[9] =
{
    float2(0.2214, 0.0808), float2(-0.3533, -0.2046), float2(0.4031, 0.3396), float2(-0.3996, -0.4787), float2(0.3517, 0.6135),
    float2(-0.2647, -0.7356), float2(0.1441, 0.8375), float2(0.0043, -0.9129), float2(-0.1738, 0.9562)
};
static const float2 kMonoTurn[4] = { float2(1.0, 0.0), float2(-0.7374, 0.6755), float2(0.0874, -0.9962), float2(0.6084, 0.7936) };

// How fast a surface comes towards the sun along the two axes of the shadow map. With it the disc lies on the surface: a disc that
// faces the sun would find the surface itself and darken every slope. normal and sunDir are in the frame of the camera.
float2 MonoShadowSlope(float3 normal, float3 sunDir)
{
    float3 u = MonoToCamera(_MainLightWorldToShadow[0][0].xyz), v = MonoToCamera(_MainLightWorldToShadow[0][1].xyz);
    float2 along = float2(dot(normal, u), dot(normal, v)) * rsqrt(max(float2(dot(u, u), dot(v, v)), 1e-12));
    return along / -max(dot(normal, sunDir), 0.2);
}

float MonoSoftShadow(float3 coord, float4x4 worldToShadow, float2 slope, float2 pixel, bool high)
{
    // one unit of the world in the map: across, up, towards the sun
    float3 unit = float3(length(worldToShadow[0].xyz), length(worldToShadow[1].xyz), dot(worldToShadow[2].xyz, _MainLightPosition.xyz));
    float2 radius = MONO_SHADOW_SOFTNESS * unit.xy, rise = slope * (MONO_SHADOW_SOFTNESS * unit.z);

    // the cascades share one texture: the disc stays inside its own
    float2 tile = _MAIN_LIGHT_SHADOWS_CASCADE ? float2(0.5, _MainLightShadowmapSize.z > _MainLightShadowmapSize.w ? 1.0 : 0.5) : 1.0;
    float2 low = floor(coord.xy / tile) * tile + radius, centre = clamp(coord.xy, low, low + tile - 2.0 * radius);
    coord = float3(centre, coord.z + dot((centre - coord.xy) / max(radius, 1e-6), rise));

    // the two axes of the disc, on the surface
    uint2 place = uint2(pixel) & 1u;
    float2 turn = kMonoTurn[place.x + 2u * place.y];
    float3 across = float3(turn * radius, dot(turn, rise)), along = float3(float2(-turn.y, turn.x) * radius, dot(float2(-turn.y, turn.x), rise));

    float lit = 0.0;
    UNITY_BRANCH
    if (high)
    {
        UNITY_UNROLL
        for (int i = 0; i < 16; i++)
            lit += SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, coord + across * kMonoDisc16[i].x + along * kMonoDisc16[i].y) / 16.0;
    }
    else
    {
        UNITY_UNROLL
        for (int j = 0; j < 9; j++)
            lit += SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, coord + across * kMonoDisc9[j].x + along * kMonoDisc9[j].y) / 9.0;
    }

    // each pixel takes the mean of its square: 64 or 36 readings for the price of 16 or 9. It is the reason for shader target 4.5.
    lit = lerp(lit, QuadReadAcrossX(lit, place), 0.5);
    return lerp(lit, QuadReadAcrossY(lit, place), 0.5);
}

// 1 in the sun, 0 in the shadow. The quality comes from the light or from the pipeline asset: Low and hard shadows are URP's own.
// slope: see MonoShadowSlope, 0 for something small. pixel: SV_Position. checked: the point may be outside the shadow map. Only large triangles need it:
// elsewhere the strength is already 0 there.
float MonoShadow(float4 place, float2 slope, float2 pixel, bool checked)
{
    if (!MainLightShadowsAvailable())
        return 1.0;
    float4 coord = float4(place.xyz, 1.0);
    float4x4 worldToShadow = _MainLightWorldToShadow[0];
    #if !defined(_MAIN_LIGHT_SHADOWS)
        if (_MAIN_LIGHT_SHADOWS_SCREEN)
            return lerp(1.0, SampleScreenSpaceShadowmap(TransformWorldToShadowCoord(place.xyz, false)), place.w);
        worldToShadow = _MainLightWorldToShadow[_MAIN_LIGHT_SHADOWS_CASCADE ? ComputeCascadeIndex(place.xyz) : 0];
        coord.xyz = mul(worldToShadow, coord).xyz;
    #endif

    half quality = _SHADOWS_SOFT_HIGH ? SOFT_SHADOW_QUALITY_HIGH : _SHADOWS_SOFT_MEDIUM ? SOFT_SHADOW_QUALITY_MEDIUM
                 : _SHADOWS_SOFT_LOW ? SOFT_SHADOW_QUALITY_LOW : _SHADOWS_SOFT ? _MainLightShadowParams.y : SOFT_SHADOW_QUALITY_OFF;
    float lit;
    UNITY_BRANCH
    if (quality >= SOFT_SHADOW_QUALITY_MEDIUM)
        lit = MonoSoftShadow(coord.xyz, worldToShadow, slope, pixel, quality >= SOFT_SHADOW_QUALITY_HIGH);
    else if (quality > SOFT_SHADOW_QUALITY_OFF)
        lit = SampleShadowmapFilteredLowQuality(TEXTURE2D_ARGS(_MainLightShadowmapTexture, sampler_LinearClampCompare), coord, GetMainLightShadowSamplingData());
    else
        lit = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, coord.xyz);
    return checked && (BEYOND_SHADOW_FAR(coord)) ? 1.0 : lerp(1.0, lit, place.w);
}

// ---------------------------------------------------------------------------------------------------------------------
// Lines that light up. The channel is a number of the vertex; everything that is constant along a line is decided here,
// so the pixel shader only evaluates two smooth steps.
// ---------------------------------------------------------------------------------------------------------------------

struct MonoGlowLine
{
    float3 color;
    float dial;         // how much the lit part darkens the stone under it (the dial of the crown)
    float2 edge;        // x: how far the line is lit, y: gradient along the line; both go through MonoSmooth01
};

// 1 warm line, 2 active flute, 3 warning notches, 4 crown dial, 5 danger ring, 6 lamps, 7 pointer.
MonoGlowLine MonoGlowVertex(uint channel, float3 positionWS)
{
    MonoGlowLine o;
    o.color = MonoGlow(channel);
    o.dial = 0.0;
    o.edge = 1.0;
    float turns = MonoAzimuth(positionWS.xz) / MONO_STEP;       // azimuth, in columns
    if (channel == 2u)
    {
        // the two edges beside the active column and the dashes in the middle of it (one per free cell: the path of the sphere),
        // above its last block, brighter towards the crown
        o.color *= (MonoColumnDistance(turns < 0.0 ? turns + 20.0 : turns, _MonoActive) <= 0.5834 ? 1.0 : 0.0) * _MonoAim.y;
        o.edge = float2((positionWS.y - _MonoAim.x + 0.02) / 0.08, (positionWS.y - _MonoAim.x) / max(MONO_ROWS - _MonoAim.x, 0.01));
    }
    else if (channel == 3u)
    {
        // the notches at 10 and 12 cells light up when a column beside them gets there
        int left = int(floor(turns));
        float height = max(_MonoHeights[MonoWrap(left)], _MonoHeights[MonoWrap(left + 1)]);
        bool last = positionWS.y > 11.0;
        o.color = _MonoWarn[last ? 2 : 1].rgb * (height > (last ? 11.99 : 9.99) ? 1.0 : 0.0);
    }
    else if (channel == 4u)
    {
        // each groove of the dial fills up like the column under it
        uint column = MonoColumn(positionWS.xz);
        float height = _MonoHeights[column], angle = column * MONO_STEP;
        float along = (dot(positionWS.xz, float2(cos(angle), sin(angle))) - 1.42) / (3.12 - 1.42);
        o.color = _MonoWarn[height > 11.5 ? 2 : height > 9.5 ? 1 : 0].rgb;
        o.dial = 0.45;
        o.edge.x = (height / MONO_ROWS + 0.012 - along) / 0.024;
    }
    else if (channel == 5u)
    {
        float danger = _MonoState.y;
        float pulse = 0.74 + 0.26 * sin(_MonoAim.z);
        o.color = lerp(_MonoWarn[1].rgb, _MonoWarn[2].rgb, MonoSmooth01((danger - 1.1) / 0.7)) * (MonoSmooth01((danger - 0.1) / 0.9) * pulse);
    }
    return o;
}

// ---------------------------------------------------------------------------------------------------------------------
// Glyphs, as signed distances in cells: negative inside, y up, all symmetric in x.
// Each one is a single straight edge repeated by symmetry and then hollowed or rounded, so one piece of code draws them
// all, without a switch. The shapes are the ones of the kit (offline test: glyphs).
// ---------------------------------------------------------------------------------------------------------------------

// [0] two mirrors through the centre (normals * sqrt 2)   [1] edge: start, vector (the outside is on its right)
// [2] edge vector / its squared length, shift in y, cap   [3] hollow, thickness, thickness of the spokes (99 = none)
static const float4 kMonoGlyph[28] =
{
    float4(0.0, -1.4142136, -1.0, 1.0), float4(0.2, -0.8, 0.0, 1.0), float4(0.0, 1.0, 0.0, 99.0), float4(-0.02, 0.024, 99.0, 0.0),  // 0 square of the dormant stones
    float4(0.0, 0.0, 0.0, 0.0), float4(0.0, 0.0, 0.0, 0.0), float4(0.0, 0.0, 0.0, 99.0), float4(-0.2, 0.058, 99.0, 0.0),  // 1 circle
    float4(0.70710678, 1.2247449, 0.0, 0.0), float4(0.0, -0.14722432, 0.255, 0.0), float4(3.9215686, 0.0, 0.035, 99.0), float4(1.0, 1.018, 99.0, 0.0),  // 2 triangle
    float4(0.0, -1.4142136, 0.0, 0.0), float4(0.225, 0.0, -0.225, 0.315), float4(-1.5015015, 2.1021021, 0.0, 99.0), float4(0.055, 0.055, 99.0, 0.0),  // 3 rhombus
    float4(0.0, -1.4142136, -1.0, 1.0), float4(0.27, 0.07, -1.27, 0.0), float4(-0.78740157, 0.0, 0.0, 0.27), float4(1.0, 1.008, 99.0, 0.0),  // 4 cross
    float4(1.1441228, -0.83125388, -1.1441228, -0.83125388), float4(0.077587653, 0.10679024, -0.077587653, 0.19320976), float4(-1.7898019, 4.4569875, 0.012, 99.0), float4(1.0, 1.006, 99.0, 0.0),  // 5 star
    float4(0.70710678, 1.2247449, 0.0, 0.0), float4(0.0, -0.27135463, 0.235, 0.13567731), float4(3.1914894, 1.8426072, 0.0, 99.0), float4(0.035, 0.035, -0.03, 0.0)   // 6 hexagon with a cube inside
};

// first: 4 * glyph. p: from the centre of the face, y up.
float MonoGlyph(int first, float2 p)
{
    const float4 mirrors = kMonoGlyph[first], edge = kMonoGlyph[first + 1], extra = kMonoGlyph[first + 2], shape = kMonoGlyph[first + 3];
    p = float2(abs(p.x), p.y + extra.z);
    p -= saturate(dot(mirrors.xy, p)) * mirrors.xy;
    p -= saturate(dot(mirrors.zw, p)) * mirrors.zw;
    p.x = abs(p.x);

    // signed distance from the edge; the cross also needs the short side at the end of its arms
    float2 a = p - edge.xy;
    float d = length(a - edge.zw * saturate(dot(a, extra.xy)));
    d = max(a.x * edge.w < a.y * edge.z ? -d : d, p.x - extra.w);

    // hexagon: three spokes from the centre to the outline
    return min(abs(d + shape.x) - shape.y, max(p.x + shape.z, d + 0.005));
}

// ---------------------------------------------------------------------------------------------------------------------
// Occlusion of a block. Nothing is baked: the neighbours are known from the heights of the columns.
// ---------------------------------------------------------------------------------------------------------------------

// The result is linear in three numbers that do not change on a flat face: x + y * (smooth step along the depth)
// - z * (smooth steps towards the edges of the front face).
// normal: x sideways, y up, z outwards. next: the vertex is on the side of the next column. foot: height of the lower side.
float3 MonoBlockOcclusion(bool sphere, uint column, float foot, bool next, float3 normal, float depth)
{
    if (sphere)
        return float3(0.82 + 0.18 * MonoSmooth01((depth + 0.4) / 0.8), 0.0, 0.0);
    bool covered = _MonoHeights[MonoWrap(int(column) + (next ? 1 : -1))] > foot + 0.5 || foot < -0.01;
    bool under = _MonoHeights[column] > foot + 1.5;
    float2 side = covered ? float2(0.12, 0.54) : float2(0.30, 0.65);
    float2 cap = normal.y < 0.0 ? float2(0.25, 0.0) : under ? float2(0.20, 0.0) : float2(0.50, 0.50);
    float3 w = normal * normal;
    return float3(w.x * side.x + w.y * cap.x + w.z, w.x * side.y + w.y * cap.y, w.z * 0.1);
}

// ---------------------------------------------------------------------------------------------------------------------
// Shadow and depth passes
// ---------------------------------------------------------------------------------------------------------------------

float3 _LightDirection;
float3 _LightPosition;

float4 MonoShadowCasterPosition(float3 positionWS, float3 normalWS)
{
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
        float3 direction = normalize(_LightPosition - positionWS);
    #else
        float3 direction = _LightDirection;
    #endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, direction)));
}

#endif
