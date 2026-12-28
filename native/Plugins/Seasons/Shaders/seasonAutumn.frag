#version 450
#extension GL_GOOGLE_include_directive : require
#include "lot.glsl"

layout(set = 2, binding = 0) uniform sampler2D depthMap;
layout(set = 2, binding = 1) uniform sampler2D groundMap;
layout(set = 2, binding = 2) uniform sampler2D heightMap;
layout(set = 2, binding = 3) uniform sampler2D indoorMap;
layout(set = 2, binding = 4) uniform sampler2D source;
layout(set = 2, binding = 5) uniform sampler2D trailMap;
layout(set = 2, binding = 6) uniform sampler2D overheadMap;
layout(set = 2, binding = 7) uniform sampler2D simMap;
layout(set = 2, binding = 8) uniform sampler2D spriteMap;
layout(set = 2, binding = 9) uniform sampler2D outFloraMap;
layout(set = 2, binding = 10) uniform sampler2D surMask;
layout(set = 2, binding = 11) uniform sampler2D builtSurfaceMap;
#include "ambientUniforms.glsl"
layout(location = 0) out vec4 color;
layout(location = 1) out vec4 lift;
#include "lotSurface.glsl"
#include "architecture.glsl"
#define HAS_INDOOR_EXPOSURE
#include "seasonCommon.glsl"

float dirtField(vec2 l) {
    vec2 w = vec2(valueNoise(l * 0.55 + 4.3), valueNoise(l * 0.55 + 19.7)) - 0.5;
    return valueNoise((l + w * 1.4) * 0.30 + 2.1) * 0.55
         + valueNoise(l * 0.95 + 13.7) * 0.30
         + valueNoise(l * 2.8 + 27.3) * 0.15;
}

float topAt(vec2 at) {
    vec2 gridSize = vec2(textureSize(heightMap, 0));
    return (0.5 - texture(heightMap, (at + ambient.frame.w) * ambient.frame.z / gridSize).r) * HEIGHT_RANGE;
}

vec4 sampleFloraTex(sampler2D tex, vec2 lotPt, float texels, vec2 margin, out float speciesLumRef) {
    ivec2 size = textureSize(tex, 0);
    if (size.x < 4) {
        speciesLumRef = 0.0;
        return vec4(0.0);
    }
    vec2 texel = (lotPt + margin) * texels - 0.5;
    if (texel.x < -0.5 || texel.y < -0.5 || texel.x > float(size.x) - 0.5 || texel.y > float(size.y) - 0.5) {
        speciesLumRef = 0.0;
        return vec4(0.0);
    }
    ivec2 base = ivec2(floor(texel));
    vec2 f = texel - vec2(base);
    float keepGreen = 0.0;
    float drop = 0.0;
    float hueSum = 0.0;
    float lumSum = 0.0;
    float hueW = 0.0;
    for (int i = 0; i < 4; i++) {
        ivec2 c = clamp(base + ivec2(i & 1, i >> 1), ivec2(0), size - 1);
        float w = ((i & 1) == 1 ? f.x : 1.0 - f.x) * ((i >> 1) == 1 ? f.y : 1.0 - f.y);
        vec4 tap = texelFetch(tex, c, 0);
        keepGreen += tap.r * w;
        drop += tap.g * w;
        if (tap.b > 0.04) {
            hueSum += tap.b * w;
            lumSum += tap.a * w;
            hueW += w;
        }
    }
    float hue = hueW > 1e-4 ? hueSum / hueW : 0.0;
    speciesLumRef = hueW > 1e-4
        ? mix(0.020, 0.140, clamp((lumSum / hueW - 0.38) / 0.24, 0.0, 1.0))
        : 0.0;
    return vec4(keepGreen, drop, hue, hueW);
}

vec4 floraAt(vec2 at, out float speciesLumRef) {
    vec2 lotPt = lotSource(at);
    vec2 lotSize = ambient.drift.zw;
    vec2 outsideDist = max(max(-lotPt, lotPt - lotSize), vec2(0.0));
    float outDist = max(outsideDist.x, outsideDist.y);
    ivec2 inSize = textureSize(trailMap, 0);
    bool hasIn = inSize.x > 4 && abs(texelFetch(trailMap, ivec2(0, 0), 0).a - 0.5) < 0.18;
    bool hasOut = ambient.prevView.w > 0.5 && ambient.prevView.x > 0.0 && textureSize(outFloraMap, 0).x > 4;
    if (hasIn && (!hasOut || outDist <= 0.55)) {
        return sampleFloraTex(trailMap, lotPt, TRAIL_TEXELS, vec2(TRAIL_MARGIN), speciesLumRef);
    }
    if (hasOut && (!hasIn || outDist >= 0.92)) {
        return sampleFloraTex(outFloraMap, lotPt, ambient.prevView.x, ambient.prevView.yz, speciesLumRef);
    }
    if (!hasIn && !hasOut) {
        speciesLumRef = 0.0;
        return vec4(0.0);
    }
    float t = smoothstep(0.55, 0.92, outDist);
    float lumIn = 0.0, lumOut = 0.0;
    vec4 fIn = sampleFloraTex(trailMap, lotPt, TRAIL_TEXELS, vec2(TRAIL_MARGIN), lumIn);
    vec4 fOut = sampleFloraTex(outFloraMap, lotPt, ambient.prevView.x, ambient.prevView.yz, lumOut);
    speciesLumRef = lumIn > 0.0 && lumOut > 0.0 ? mix(lumIn, lumOut, t) : (lumOut > 0.0 ? lumOut : lumIn);
    float hue = fIn.w > 1e-4 && fOut.w > 1e-4 ? mix(fIn.z, fOut.z, t) : (fOut.w > 1e-4 ? fOut.z : fIn.z);
    return vec4(mix(fIn.x, fOut.x, t), mix(fIn.y, fOut.y, t), hue, mix(fIn.w, fOut.w, t));
}

float sampleAutumnSurMask(vec2 srcPt, int bitMask) {
    ivec2 sSize = textureSize(surMask, 0);
    float surMargin = ambient.seasonExtra2.w;
    if (sSize.x <= 4 || surMargin <= 0.5) return 0.0;
    vec2 cell = srcPt + surMargin - 0.5;
    ivec2 base = ivec2(floor(cell));
    vec2 f = clamp((fract(cell) - 0.5) / 0.4 + 0.5, 0.0, 1.0);
    float sum = 0.0;
    for (int i = 0; i < 4; i++) {
        ivec2 at = clamp(base + ivec2(i & 1, i >> 1), ivec2(0), sSize - 1);
        int code = int(texelFetch(surMask, at, 0).r * 255.0 + 0.5);
        if ((code & bitMask) != 0) {
            sum += ((i & 1) == 1 ? f.x : 1.0 - f.x) * ((i >> 1) == 1 ? f.y : 1.0 - f.y);
        }
    }
    return sum;
}

float pavedAt(vec2 q) {
    vec2 sourcePoint = lotSource(q);
    bool scenery = any(lessThan(sourcePoint, vec2(1.0))) || any(greaterThan(sourcePoint, ambient.drift.zw - 1.0));
    float surPaved = sampleAutumnSurMask(sourcePoint, 80);
    if (scenery && textureSize(surMask, 0).x > 4 && ambient.seasonExtra2.w > 0.5) return surPaved;
    vec2 size = ambient.drift.zw;
    int orientation = int(ambient.clouds.z + 0.5);
    if (orientation == 1 || orientation == 3) size = size.yx;
    vec2 edge = clamp(q, vec2(1.5), size - vec2(1.5));
    ivec2 inward = ivec2(sign(edge - q));
    vec2 beyond = abs(edge - q);
    int reach = min(12, int(ceil(max(beyond.x, beyond.y) - 0.5)));
    q = edge;
    vec2 cell = q + ambient.frame.w - 0.5;
    ivec2 base = ivec2(floor(cell));
    vec2 f = clamp((fract(cell) - 0.5) / 0.4 + 0.5, 0.0, 1.0);
    float sum = 0.0;
    for (int i = 0; i < 4; i++) {
        ivec2 at = base + ivec2(i & 1, i >> 1);
        if (maskCatAt(at, 0, 0) >= 2) continue;
        int f4 = maskCatAt(at, 2, 0);
        if ((f4 & 16) == 0 || (f4 & 160) != 0) continue;
        if (scenery) {
            bool street = true;
            for (int k = 0; k < reach && street; k++) street = (maskCatAt(at + inward * k, 2, 0) & 64) != 0;
            if (!street) continue;
        }
        float weight = ((i & 1) == 1 ? f.x : 1.0 - f.x) * ((i >> 1) == 1 ? f.y : 1.0 - f.y);
        int part = f4 & 7;
        if (part != 0) {
            vec2 toward = part == 1 ? vec2(1.0, -1.0) : part == 2 ? vec2(-1.0, 1.0) : part == 3 ? vec2(-1.0) : vec2(1.0);
            weight *= smoothstep(-0.06, 0.06, dot(q + ambient.frame.w - vec2(at) - 0.5, toward));
        }
        sum += weight;
    }
    return sum;
}

float cementAt(vec2 q) {
    vec2 sourcePoint = lotSource(q);
    if (any(lessThan(sourcePoint, vec2(1.0))) || any(greaterThan(sourcePoint, ambient.drift.zw - 1.0))) {
        return sampleAutumnSurMask(sourcePoint, 128);
    }
    vec2 cell = q + ambient.frame.w - 0.5;
    ivec2 base = ivec2(floor(cell));
    vec2 f = clamp((fract(cell) - 0.5) / 0.4 + 0.5, 0.0, 1.0);
    float sum = 0.0;
    for (int i = 0; i < 4; i++) {
        ivec2 at = base + ivec2(i & 1, i >> 1);
        if (maskCatAt(at, 1, 0) == 0 || maskCatAt(at, 0, 0) >= 2) continue;
        if ((maskCatAt(at, 2, 0) & 128) == 0) continue;
        sum += ((i & 1) == 1 ? f.x : 1.0 - f.x) * ((i >> 1) == 1 ? f.y : 1.0 - f.y);
    }
    return sum;
}

float waterAt(vec2 q) {
    vec2 size = ambient.drift.zw;
    int orientation = int(ambient.clouds.z + 0.5);
    if (orientation == 1 || orientation == 3) size = size.yx;
    vec2 edge = clamp(q, vec2(1.5), size - vec2(1.5));
    vec2 cell = edge + ambient.frame.w - 0.5;
    ivec2 base = ivec2(floor(cell));
    vec2 f = fract(cell);
    float sum = 0.0;
    for (int i = 0; i < 4; i++) {
        ivec2 at = base + ivec2(i & 1, i >> 1);
        if (maskCatAt(at, 1, 0) == 0 || maskCatAt(at, 0, 0) >= 2) continue;
        if ((maskCatAt(at, 2, 0) & 32) == 0) continue;
        sum += ((i & 1) == 1 ? f.x : 1.0 - f.x) * ((i >> 1) == 1 ? f.y : 1.0 - f.y);
    }
    return sum;
}

float peakRiseAt(vec2 q, float base) {
    ivec2 size = textureSize(heightMap, 0);
    vec2 t = (q + ambient.frame.w) * ambient.frame.z - 0.5;
    ivec2 b = ivec2(floor(t));
    float peak = 0.0;
    for (int i = 0; i < 4; i++) {
        ivec2 c = clamp(b + ivec2(i & 1, i >> 1), ivec2(0), size - 1);
        peak = max(peak, (0.5 - texelFetch(heightMap, c, 0).r) * HEIGHT_RANGE - base);
    }
    return peak;
}

float treeCrownAt(vec2 q, float baseZ) {
    float peak = peakRiseAt(q, baseZ);
    if (peak <= 2.05) return 0.0;
    float crownSpan = step(1.65, peakRiseAt(q + vec2(0.35, 0.0), baseZ))
                    + step(1.65, peakRiseAt(q - vec2(0.35, 0.0), baseZ))
                    + step(1.65, peakRiseAt(q + vec2(0.0, 0.35), baseZ))
                    + step(1.65, peakRiseAt(q - vec2(0.0, 0.35), baseZ));
    if (crownSpan < 2.0) return 0.0;
    vec3 p = vec3(q, baseZ + 0.1);
    if (indoors(p) > 0.05 || architecturalExposure(p) < 0.95) return 0.0;
    const vec2 DIRS8[8] = vec2[8](
        vec2(1.0, 0.0), vec2(0.70710678, 0.70710678),
        vec2(0.0, 1.0), vec2(-0.70710678, 0.70710678),
        vec2(-1.0, 0.0), vec2(-0.70710678, -0.70710678),
        vec2(0.0, -1.0), vec2(0.70710678, -0.70710678));
    for (int i = 0; i < 8; i++) {
        vec2 dir = DIRS8[i];
        bool connectedHigh = true;
        for (int k = 1; k <= 3; k++) {
            vec2 nxy = q + dir * (0.85 * float(k));
            vec3 np = vec3(nxy, baseZ + 0.1);
            if (k == 1 && (indoors(np) > 0.05 || architecturalExposure(np) < 0.95)) return 0.0;
            if (topAt(nxy) - baseZ <= 1.35) {
                connectedHigh = false;
                break;
            }
            if (connectedHigh && (indoors(np) > 0.05 || architecturalExposure(np) < 0.95)) return 0.0;
        }
    }
    return smoothstep(2.05, 2.65, peak);
}

vec3 autumnRamp5(vec3 c0, vec3 c1, vec3 c2, vec3 c3, vec3 c4, float s) {
    return s < 0.25 ? mix(c0, c1, s / 0.25)
         : s < 0.52 ? mix(c1, c2, (s - 0.25) / 0.27)
         : s < 0.78 ? mix(c2, c3, (s - 0.52) / 0.26)
         : mix(c3, c4, (s - 0.78) / 0.22);
}

vec3 makinMagicTreeSrgb(float sunlitT, float familyHue) {
    float s = clamp(sunlitT, 0.0, 1.0);
    float h = clamp(familyHue, 0.0, 1.0);

    vec3 goldColor = autumnRamp5(
        vec3(0.325, 0.247, 0.078),
        vec3(0.580, 0.451, 0.137),
        vec3(0.808, 0.635, 0.180),
        vec3(0.925, 0.784, 0.251),
        vec3(0.984, 0.882, 0.349),
        s);

    vec3 tangerineColor = autumnRamp5(
        vec3(0.349, 0.169, 0.047),
        vec3(0.620, 0.306, 0.075),
        vec3(0.839, 0.459, 0.125),
        vec3(0.949, 0.612, 0.180),
        vec3(0.984, 0.769, 0.251),
        s);

    vec3 scarletColor = autumnRamp5(
        vec3(0.306, 0.086, 0.027),
        vec3(0.537, 0.145, 0.047),
        vec3(0.745, 0.224, 0.075),
        vec3(0.894, 0.353, 0.118),
        vec3(0.965, 0.525, 0.180),
        s);

    vec3 burgundyColor = autumnRamp5(
        vec3(0.255, 0.082, 0.090),
        vec3(0.412, 0.161, 0.169),
        vec3(0.561, 0.239, 0.247),
        vec3(0.706, 0.345, 0.353),
        vec3(0.835, 0.467, 0.475),
        s);

    if (h < 0.34) return mix(goldColor, tangerineColor, h / 0.34);
    if (h < 0.70) return mix(tangerineColor, scarletColor, (h - 0.34) / 0.36);
    return mix(scarletColor, burgundyColor, (h - 0.70) / 0.30);
}

// Keep synchronized with atmosphere.frag fallenLeafColorSrgb.
vec3 fallenLeafColorSrgb(float hueSeed, float speciesHue) {
    float s = clamp(hueSeed, 0.0, 1.0);
    float h = clamp(speciesHue, 0.0, 1.0);

    vec3 goldLeaf = s < 0.34 ? mix(vec3(0.945, 0.867, 0.255), vec3(0.898, 0.710, 0.173), s / 0.34)
        : s < 0.72 ? mix(vec3(0.898, 0.710, 0.173), vec3(0.835, 0.565, 0.165), (s - 0.34) / 0.38)
        : mix(vec3(0.835, 0.565, 0.165), vec3(0.686, 0.455, 0.141), (s - 0.72) / 0.28);

    vec3 spellboundLeaf = s < 0.28 ? mix(vec3(0.953, 0.835, 0.235), vec3(0.945, 0.588, 0.145), s / 0.28)
        : s < 0.64 ? mix(vec3(0.945, 0.588, 0.145), vec3(0.894, 0.345, 0.098), (s - 0.28) / 0.36)
        : mix(vec3(0.894, 0.345, 0.098), vec3(0.682, 0.235, 0.082), (s - 0.64) / 0.36);

    vec3 scarletLeaf = s < 0.32 ? mix(vec3(0.949, 0.655, 0.184), vec3(0.890, 0.349, 0.106), s / 0.32)
        : s < 0.70 ? mix(vec3(0.890, 0.349, 0.106), vec3(0.757, 0.208, 0.078), (s - 0.32) / 0.38)
        : mix(vec3(0.757, 0.208, 0.078), vec3(0.545, 0.149, 0.067), (s - 0.70) / 0.30);

    vec3 burgundyLeaf = s < 0.34 ? mix(vec3(0.820, 0.451, 0.459), vec3(0.682, 0.314, 0.325), s / 0.34)
        : s < 0.70 ? mix(vec3(0.682, 0.314, 0.325), vec3(0.549, 0.220, 0.231), (s - 0.34) / 0.36)
        : mix(vec3(0.549, 0.220, 0.231), vec3(0.396, 0.145, 0.157), (s - 0.70) / 0.30);

    if (h < 0.30) return mix(goldLeaf, spellboundLeaf, h / 0.30);
    if (h < 0.62) return mix(spellboundLeaf, scarletLeaf, (h - 0.30) / 0.32);
    if (h < 0.80) return mix(scarletLeaf, burgundyLeaf, (h - 0.62) / 0.18);
    return burgundyLeaf;
}

vec4 fallenLeafLayer(vec2 lot, float freq, float angleRad, float seed, float density, float minSize, float maxSize, float lotPixelScale) {
    if (density <= 0.005) return vec4(0.0);
    float ca = cos(angleRad), sa = sin(angleRad);
    vec2 g = mat2(ca, sa, -sa, ca) * (lot * freq);
    vec2 base = floor(g - 0.5);
    float bestOrder = -1.0;
    float bestMask = 0.0;
    float bestShade = 1.0;
    float bestHue = 0.5;
    float shadowAcc = 0.0;
    for (int m = 0; m < 4; m++) {
        vec2 cell = base + vec2(float(m & 1), float(m >> 1));
        float h1 = hash12(cell + seed);
        if (h1 > density) continue;
        float h2 = hash12(cell + seed + vec2(17.3, 9.1));
        float h3 = hash12(cell + seed + vec2(43.7, 29.4));
        float h4 = hash12(cell + seed + vec2(71.9, 53.2));
        vec2 center = cell + 0.22 + 0.56 * vec2(fract(h1 * 13.7), fract(h2 * 19.3));
        vec2 d = g - center;
        float size = mix(minSize, maxSize, h3);
        if (dot(d, d) > size * size * 1.44) continue;
        float la = h4 * 6.2831853;
        float lc = cos(la), ls = sin(la);
        vec2 local = vec2(d.x * lc + d.y * ls, -d.x * ls + d.y * lc) / size;
        float bend = (fract(h3 * 23.1) - 0.5) * 0.36;
        float ly = local.y + bend * local.x * local.x;
        float ruffle = 1.0 + 0.06 * sin(local.x * 7.0 + h4 * 6.2831853);
        float pinch = max(0.32, 1.0 - 0.42 * clamp(local.x * local.x, 0.0, 1.0)) * ruffle;
        float shape = length(vec2(local.x / 0.85, ly / (0.46 * pinch)));
        float aa = clamp(lotPixelScale * freq * 0.85 / max(size, 0.12), 0.10, 0.48);
        float alpha = 1.0 - smoothstep(1.0 - aa, 1.0 + aa, shape);

        vec2 sOff = mat2(ca, sa, -sa, ca) * (vec2(0.10, 0.10) * size);
        vec2 sd = d - sOff;
        vec2 sLocal = vec2(sd.x * lc + sd.y * ls, -sd.x * ls + sd.y * lc) / (size * 1.12);
        float sly = sLocal.y + bend * sLocal.x * sLocal.x;
        float sPinch = max(0.32, 1.0 - 0.42 * clamp(sLocal.x * sLocal.x, 0.0, 1.0));
        float sShape = length(vec2(sLocal.x / 0.85, sly / (0.48 * sPinch)));
        float sAlpha = (1.0 - smoothstep(0.65, 1.25, sShape)) * 0.65;
        shadowAcc = max(shadowAcc, sAlpha);

        if (alpha > 0.01) {
            float order = h2 + 0.01 * float(m);
            if (order > bestOrder) {
                bestOrder = order;
                bestMask = alpha;
                bestShade = 0.86 + 0.28 * fract(h1 * 31.7 + h3 * 7.3) * smoothstep(-0.9, 0.7, -local.y);
                bestHue = fract(h4 * 17.3 + h2 * 5.9);
            }
        }
    }
    return vec4(bestMask, shadowAcc, bestShade, bestHue);
}

vec3 applyAutumnFoliage(vec3 col, vec3 here, float fallbackBaseZ, vec2 lot, float amount, float outdoor, bool sim, bool mapped, bool hasLiveFloraMap, out float outFolAct) {
    outFolAct = 0.0;
    float lum = dot(col, LUMA);
    float denom = max(col.g, 0.002);
    float blueDrop = (col.g - col.b) / denom;
    float greenVsRed = (col.g - col.r) / denom;
    float keepGreen = 0.0;
    float explicitDeciduous = 0.0;
    float stampedLumRef = 0.0;
    float speciesHue = 0.14 + 0.76 * valueNoise(lot * 0.24 + 7.3);
    float relZ = mapped ? (here.z - terrainBaseAt(here.xy, fallbackBaseZ)) : here.z;
    if (hasLiveFloraMap) {
        vec4 flora = floraAt(here.xy, stampedLumRef);
        float lowBlock = smoothstep(0.22, 0.46, flora.r);
        float tallBlock = smoothstep(0.70, 0.88, flora.r);
        keepGreen = mix(lowBlock, tallBlock, smoothstep(1.25, 1.65, relZ));
        explicitDeciduous = clamp(flora.w * 2.5, 0.0, 1.0);
        speciesHue = mix(speciesHue, flora.b, explicitDeciduous);
    }
    float strictFoliage = smoothstep(0.20, 0.50, blueDrop) * smoothstep(-0.22, 0.06, greenVsRed);
    float coolLeafFoliage = smoothstep(0.12, 0.34, blueDrop) * smoothstep(0.08, 0.26, greenVsRed);
    float foliageGreen = mix(strictFoliage, max(strictFoliage, coolLeafFoliage), explicitDeciduous);
    float isDeciduous = (1.0 - keepGreen) * (hasLiveFloraMap ? explicitDeciduous : smoothstep(0.14, 0.32, relZ));
    float isCanopy = smoothstep(0.85, 1.45, relZ);
    float defaultLumRef = mix(0.076, 0.036, isCanopy);
    float lumRef = (hasLiveFloraMap && stampedLumRef > 0.005)
        ? mix(defaultLumRef, stampedLumRef, explicitDeciduous)
        : defaultLumRef;
    float u = lum / max(lumRef, 0.018);
    float sunlit = 0.86 * smoothstep(0.16, 1.95, u) + 0.14 * clamp(u / 2.35, 0.0, 1.0);
    float leafDetail = valueNoise(lot * 5.5 + vec2(here.z * 3.1, -here.z * 2.4) + 19.1);
    float boughCluster = valueNoise(lot * 2.3 + vec2(relZ * 1.9, -relZ * 1.5) + 5.7) * 0.65
                       + valueNoise(lot * 5.2 - vec2(relZ * 2.7, relZ * 2.1) + 31.4) * 0.35;
    float sunlitT = clamp(0.05 + 0.88 * sunlit + 0.09 * (leafDetail - 0.5) + 0.04 * (amount - 0.5), 0.0, 1.0);
    float evergreenWarm = (sim ? 0.0 : strictFoliage) * keepGreen * outdoor
                        * smoothstep(0.08, 0.70, amount) * (0.14 + 0.16 * leafDetail);
    float turned = (sim ? 0.0 : foliageGreen) * isDeciduous * outdoor
                 * smoothstep(0.04 + 0.06 * (1.0 - sunlit), 0.22 + 0.08 * (1.0 - sunlit), amount);
    float decBranch = (!sim && hasLiveFloraMap) ? isDeciduous * outdoor * smoothstep(0.35, 0.85, relZ) : 0.0;
    outFolAct = max(max(turned, evergreenWarm), decBranch);
    if (turned <= 0.005 && evergreenWarm <= 0.005) return col;
    vec3 baseCol = evergreenWarm > 0.005
        ? mix(col, recolor(col, vec3(0.48, 0.44, 0.14)), evergreenWarm)
        : col;
    if (turned <= 0.005) return baseCol;

    float localHue = speciesHue;
    if (speciesHue >= 0.77) {
        float burgShift = (boughCluster - 0.5) * 0.12 + (leafDetail - 0.5) * 0.06;
        localHue = clamp(0.76 + (speciesHue - 0.77) * 1.15 + burgShift, 0.75, 1.0);
    } else if (isCanopy > 0.35) {
        float spellWeight = smoothstep(0.18, 0.36, speciesHue);
        float crownGold = (smoothstep(1.85, 3.15, relZ) * 0.52 + sunlit * 0.48) * 0.24 * spellWeight;
        float boughBlaze = (0.54 - boughCluster) * mix(0.18, 0.46, spellWeight);
        localHue = clamp(speciesHue - crownGold + boughBlaze + (leafDetail - 0.5) * 0.06, 0.02, 0.69);
    } else {
        float tipFlare = smoothstep(0.48, 0.86, leafDetail * 0.62 + sunlit * 0.38) * (1.0 - smoothstep(0.44, 0.68, speciesHue));
        float shrubVar = (boughCluster - 0.5) * 0.16;
        localHue = clamp(speciesHue + 0.30 * tipFlare + shrubVar, 0.04, 0.69);
    }

    vec3 turnedColor = srgbToLinear(makinMagicTreeSrgb(sunlitT, localHue));
    float darkCrevice = mix(0.40, 1.0, smoothstep(0.03, 0.34, u));
    float brightSpark = 1.0 + 0.12 * clamp(u - 1.65, 0.0, 1.15);
    turnedColor *= darkCrevice * brightSpark;
    float peak = max(turnedColor.r, max(turnedColor.g, turnedColor.b));
    if (peak > 1.0) turnedColor /= peak;
    float blend = mix(0.94, 0.995, sunlit);
    return mix(baseCol, turnedColor, turned * blend);
}

vec3 applyAutumnGround(vec3 col, vec3 hereG, vec2 gLot, float gPixelScale, float amount, float gOutdoor, float gSkyExposed, bool mapped, bool hasLiveFloraMap, bool leavesOnlyOnTurf) {
    float gLum = dot(col, LUMA);
    float pondWater = pondWaterOf(col);
    float gGreen = smoothstep(0.06, 0.22, (col.g - max(col.r, col.b)) / max(col.g, 0.04)) * (1.0 - pondWater);
    vec3 outCol = col;
    float autPaved = mapped ? pavedAt(hereG.xy) : 0.0;
    float autCement = mapped ? cementAt(hereG.xy) : 0.0;
    float autWaterTile = mapped ? waterAt(hereG.xy) : 0.0;
    float onTurf = gGreen * (1.0 - 0.95 * autPaved) * (1.0 - autCement);
    if (onTurf > 0.01) {
        float bladeShade = smoothstep(0.025, 0.13, gLum);
        vec3 mmGrass = mix(srgbToLinear(vec3(0.408, 0.235, 0.125)), srgbToLinear(vec3(0.565, 0.478, 0.220)), bladeShade);
        float mulchPatch = smoothstep(0.52, 0.84, dirtField(gLot)) * amount;
        vec3 mmMulch = srgbToLinear(vec3(0.459, 0.294, 0.157)) * clamp(gLum / 0.095, 0.45, 1.25);
        vec3 autumnTurf = mix(recolor(col, mmGrass), mmMulch, mulchPatch * 0.42);
        outCol = mix(outCol, autumnTurf, onTurf * gOutdoor * gSkyExposed * clamp(0.72 * amount, 0.0, 0.78));
    }
    if (autWaterTile > 0.02 && pondWater < 0.85) {
        float warmSand = smoothstep(0.01, 0.08, col.r - col.g)
                       * smoothstep(0.03, 0.12, col.g - col.b)
                       * (1.0 - pondWater)
                       * smoothstep(0.02, 0.25, autWaterTile);
        if (warmSand > 0.01) {
            vec3 autBank = mix(recolor(col, srgbToLinear(vec3(0.48, 0.35, 0.20))), col * vec3(0.88, 0.80, 0.68), 0.35);
            outCol = mix(outCol, autBank, warmSand * gOutdoor * gSkyExposed * clamp(0.75 * amount, 0.0, 0.80));
        }
    }
    if (pondWater > 0.02) {
        vec3 autWater = mix(col, col * vec3(0.84, 0.88, 0.92), clamp(0.55 * amount, 0.0, 0.55) * gOutdoor * gSkyExposed);
        outCol = mix(outCol, autWater, pondWater);
    }
    float notWater = (1.0 - pondWater) * (1.0 - smoothstep(0.01, 0.05, col.b - max(col.r, col.g)));
    float leafGround = (1.0 - 0.95 * autPaved) * (1.0 - 0.90 * autCement) * notWater;
    if (leavesOnlyOnTurf) leafGround *= smoothstep(0.02, 0.14, onTurf);
    if (mapped && leafGround > 0.05 && gOutdoor > 0.01 && gSkyExposed > 0.01) {
        float innerCanopy = 0.0;
        float outerCanopy = 0.0;
        float treeHue = 0.35;
        if (hasLiveFloraMap) {
            float unusedLumRef = 0.0;
            vec4 flora = floraAt(hereG.xy, unusedLumRef);
            float edgeBreak = (valueNoise(gLot * 1.4 + 9.2) * 0.65 + valueNoise(gLot * 3.8 + 21.4) * 0.35 - 0.5) * 0.38;
            float dropField = clamp(flora.g + edgeBreak * smoothstep(0.0, 0.45, flora.g), 0.0, 1.0);
            innerCanopy = smoothstep(0.26, 0.80, dropField);
            outerCanopy = smoothstep(0.02, 0.54, dropField);
            float defaultHue = 0.16 + 0.58 * valueNoise(gLot * 0.24 + 7.3);
            treeHue = mix(defaultHue, flora.b, clamp(flora.w * 2.5, 0.0, 1.0));
        } else {
            const vec2 DIRS8[8] = vec2[8](
                vec2(1.0, 0.0), vec2(0.70710678, 0.70710678),
                vec2(0.0, 1.0), vec2(-0.70710678, 0.70710678),
                vec2(-1.0, 0.0), vec2(-0.70710678, -0.70710678),
                vec2(0.0, -1.0), vec2(0.70710678, -0.70710678));
            float anyPeak = peakRiseAt(hereG.xy, hereG.z);
            if (anyPeak <= 2.05) {
                for (int i = 0; i < 8; i++) {
                    anyPeak = max(anyPeak, peakRiseAt(hereG.xy + DIRS8[i] * 1.20, hereG.z));
                    if (anyPeak > 2.05) break;
                }
            }
            if (anyPeak > 2.05) {
                innerCanopy = treeCrownAt(hereG.xy, hereG.z);
                outerCanopy = innerCanopy * 0.72;
                for (int i = 0; i < 8; i++) {
                    vec2 dir = DIRS8[i];
                    innerCanopy = max(innerCanopy, 0.94 * treeCrownAt(hereG.xy + dir * 0.45, hereG.z));
                    outerCanopy = max(outerCanopy, 0.56 * treeCrownAt(hereG.xy + dir * 0.90, hereG.z));
                }
                outerCanopy = max(outerCanopy, innerCanopy * 0.72);
                treeHue = valueNoise(gLot * 0.24 + 7.3);
            }
        }
        if (outerCanopy > 0.02) {
            float patchNoise = valueNoise(gLot * 2.2 + 3.7) * 0.65 + valueNoise(gLot * 5.0 + 11.3) * 0.35;
            float baseLumScale = clamp(gLum / 0.10, 0.55, 1.15) * 0.92;
            float leafWeight = gOutdoor * gSkyExposed * leafGround;

            float d0 = clamp(innerCanopy * amount * smoothstep(0.14, 0.64, patchNoise + 0.42 * innerCanopy) * 0.96, 0.0, 0.96);
            float d1 = clamp(max(innerCanopy * 0.88, outerCanopy * 0.62) * amount * smoothstep(0.20, 0.70, patchNoise + 0.32 * outerCanopy) * 0.86, 0.0, 0.88);
            float d2 = clamp(max(innerCanopy * 0.66, outerCanopy * 0.42) * amount * smoothstep(0.26, 0.76, patchNoise + 0.24 * outerCanopy) * 0.68, 0.0, 0.70);

            vec4 l0 = fallenLeafLayer(gLot,  7.4, 0.00,  3.1, d0, 0.30, 0.42, gPixelScale);
            if (l0.x > 0.005 || l0.y > 0.005) {
                outCol *= 1.0 - 0.32 * l0.y * leafWeight * (1.0 - l0.x);
                vec3 c0 = srgbToLinear(fallenLeafColorSrgb(l0.w, treeHue)) * 0.78 * l0.z * baseLumScale;
                outCol = mix(outCol, c0, l0.x * leafWeight * 0.94);
            }
            vec4 l1 = fallenLeafLayer(gLot,  9.4, 0.67, 19.7, d1, 0.28, 0.40, gPixelScale);
            if (l1.x > 0.005 || l1.y > 0.005) {
                outCol *= 1.0 - 0.30 * l1.y * leafWeight * (1.0 - l1.x);
                vec3 c1 = srgbToLinear(fallenLeafColorSrgb(l1.w, treeHue)) * 1.04 * l1.z * baseLumScale;
                outCol = mix(outCol, c1, l1.x * leafWeight * 0.94);
            }
            vec4 l2 = fallenLeafLayer(gLot, 11.6, 1.31, 41.3, d2, 0.27, 0.38, gPixelScale);
            if (l2.x > 0.005 || l2.y > 0.005) {
                outCol *= 1.0 - 0.28 * l2.y * leafWeight * (1.0 - l2.x);
                vec3 c2 = srgbToLinear(fallenLeafColorSrgb(l2.w, treeHue)) * 1.18 * l2.z * baseLumScale;
                outCol = mix(outCol, c2, l2.x * leafWeight * 0.94);
            }
        }
    }
    return outCol;
}

void main() {
    ivec2 ip = ivec2(floor(gl_FragCoord.xy));
    vec4 orig = texelFetch(source, ip, 0);
    lift = vec4(0.0);
    vec2 pixel = vec2(ip) + 0.5;
    if (pixel.x >= ambient.extent.x || pixel.y >= ambient.extent.y) {
        color = orig;
        return;
    }
    vec4 centre = positionAt(pixel);
    if (centre.w > 0.75) {
        color = orig;
        return;
    }
    vec3 src = unlitOutdoor(orig.rgb);
    bool ground = centre.w > 0.25;
    bool mapped = ambient.sunLot.w > 0.0;
    float key = ground ? (0.62 - texelFetch(groundMap, ip, 0).r) / 0.003 + ambient.view.w
                       : (0.62 - texelFetch(depthMap, ip, 0).r) / 0.003;
    vec3 here = lotPoint(centre.xy, key, ground, ambient.frame.xy);
    float outdoor = mapped ? 1.0 - indoors(here) : 1.0;
    if (mapped && !ground) outdoor = min(outdoor, 1.0 - indoors(here - vec3(0.0, 0.0, 0.25)));
    if (outdoor <= 0.0) {
        color = orig;
        return;
    }
    float skyExposed = mapped ? surfaceSkyExposure(ground ? here : here + vec3(0.0, 0.0, 0.45)) : 1.0;
    vec2 lot = lotSource(here.xy);
    float lotPixelScale = max(length(fwidth(lot)), 0.002);
    float amount = ambient.season.y;
    float frost = clamp(ambient.seasonExtra2.y, 0.0, 1.0);
    float lum = dot(src, LUMA);
    float srcPondBlue = ground ? pondWaterOf(src) : 0.0;
    float green = smoothstep(0.06, 0.22, (src.g - max(src.r, src.b)) / max(src.g, 0.04)) * (1.0 - srcPondBlue);
    vec3 result = src;
    bool sim = textureSize(simMap, 0).x > 1 && texelFetch(simMap, ip, 0).r > 0.5;
    bool hasInFloraMap = mapped && textureSize(trailMap, 0).x > 4
                      && abs(texelFetch(trailMap, ivec2(0, 0), 0).a - 0.5) < 0.18;
    bool hasOutFloraMap = mapped && ambient.prevView.w > 0.5 && ambient.prevView.x > 0.0
                       && textureSize(outFloraMap, 0).x > 4;
    bool hasLiveFloraMap = hasInFloraMap || hasOutFloraMap;

    bool hasSpriteLayer = textureSize(spriteMap, 0).x > 4;
    vec4 sp = hasSpriteLayer ? texelFetch(spriteMap, ip, 0) : vec4(0.0);
    float folAct = 0.0;
    bool wall = int(texelFetch(builtSurfaceMap, ip, 0).a * 4.0 + 0.5) == 2;
    if (ground && !wall) {
        result = applyAutumnGround(src, here, lot, lotPixelScale, amount, outdoor, skyExposed, mapped, hasLiveFloraMap, false);
    } else if (!wall) {
        float autGroundAlt = mapped ? groundAt(pixel) : -1.0e5;
        float autFallbackBase = autGroundAlt > -1.0e4
            ? lotPoint(centre.xy, autGroundAlt / DEPTH_UNIT, true, ambient.frame.xy).z
            : terrainBaseClamped(here.xy, ambient.contact.w);
        if (hasSpriteLayer && sp.a > 0.002 && sp.a < 0.99) {
            vec3 spUnlit = unlitOutdoor(sp.rgb);
            vec3 maxUnlit = maxUnlitOutdoor();
            vec3 F = clamp(spUnlit / sp.a, vec3(0.0), maxUnlit);
            vec3 B = clamp((src - spUnlit) / max(1.0 - sp.a, 0.02), vec3(0.0), maxUnlit);
            vec3 F_aut = applyAutumnFoliage(F, here, autFallbackBase, lot, amount, outdoor, sim, mapped, hasLiveFloraMap, folAct);
            folAct *= smoothstep(0.02, 0.25, sp.a);
            vec3 B_aut = B;
            float gDepth = texelFetch(groundMap, ip, 0).r;
            if (!sim && gDepth < 1.0) {
                float gKey = (0.62 - gDepth) / 0.003 + ambient.view.w;
                vec3 hereG = lotPoint(centre.xy, gKey, true, ambient.frame.xy);
                float gOutdoor = mapped ? 1.0 - indoors(hereG) : 1.0;
                if (gOutdoor > 0.0) {
                    float gSkyExposed = mapped ? architecturalExposure(hereG) : 1.0;
                    vec2 gLot = lotSource(hereG.xy);
                    float gPixelScale = max(1.0 / (36.0 * max(ambient.view.z, 0.12)), 0.002);
                    B_aut = applyAutumnGround(B, hereG, gLot, gPixelScale, amount, gOutdoor, gSkyExposed, mapped, hasLiveFloraMap, true);
                }
            }
            result = src + sp.a * (F_aut - F) + (1.0 - sp.a) * (B_aut - B);
        } else {
            result = applyAutumnFoliage(src, here, autFallbackBase, lot, amount, outdoor, sim, mapped, hasLiveFloraMap, folAct);
        }
        if (!sim && folAct > 0.01) {
            lift = vec4(clamp(folAct, 0.0, 1.0), 0.0, 0.0, 0.0);
        }
    }
    if (frost > 0.02 && skyExposed > 0.001 && !sim && !wall && (ground || green > 0.05)) {
        float rime = smoothstep(0.38, 0.84, valueNoise(lot * 6.0) * 0.55 + valueNoise(lot * 19.0 + 7.1) * 0.45);
        float mask = ground ? (1.0 - 0.85 * pavedAt(here.xy)) : green;
        vec3 frostTint = srgbToLinear(vec3(0.78, 0.86, 0.95)) * clamp(lum / 0.12, 0.35, 1.25);
        result = mix(result, frostTint, frost * rime * mask * skyExposed * (ground ? 0.30 : 0.20));
    }
    if (ambient.params.y < 0.01 && skyExposed > 0.001) {
        float overcastDim = 1.0 - 0.22 * clamp(ambient.clouds.x, 0.0, 1.0) - 0.10 * clamp(ambient.weather.x, 0.0, 1.0);
        float wetDark = 1.0 - 0.22 * clamp(ambient.weather.y, 0.0, 1.0) * (ground ? 1.0 : 0.55);
        result *= mix(1.0, overcastDim * wetDark, skyExposed);
    }
    if (all(lessThan(abs(result - src), vec3(1e-4)))) {
        color = orig;
        return;
    }
    color = vec4(litOutdoor(result), 1.0);
}
