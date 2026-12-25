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
layout(set = 2, binding = 9) uniform sampler2D snowField0;
layout(set = 2, binding = 10) uniform sampler2D snowField1;
layout(set = 2, binding = 11) uniform sampler2D surMask;
#include "ambientUniforms.glsl"
layout(location = 0) out vec4 color;
layout(location = 1) out vec4 lift;
#include "lotSurface.glsl"
#include "architecture.glsl"
#define HAS_INDOOR_EXPOSURE
#include "seasonCommon.glsl"

float snowCrust(vec2 lq) {
    return valueNoise(lq * 3.6 + 3.2) * 0.65 + valueNoise(lq * 8.8 + 17.4) * 0.35;
}

const vec2 ROOF_DIRS[12] = vec2[12](
    vec2(1.0, 0.0),
    vec2(0.70710678, 0.70710678),
    vec2(0.0, 1.0),
    vec2(-0.70710678, 0.70710678),
    vec2(-1.0, 0.0),
    vec2(-0.70710678, -0.70710678),
    vec2(0.0, -1.0),
    vec2(0.70710678, -0.70710678),
    vec2(0.8944272, 0.4472136),
    vec2(0.8944272, -0.4472136),
    vec2(-0.8944272, 0.4472136),
    vec2(-0.8944272, -0.4472136));

float topAt(vec2 at) {
    vec2 gridSize = vec2(textureSize(heightMap, 0));
    return (0.5 - texture(heightMap, (at + ambient.frame.w) * ambient.frame.z / gridSize).r) * HEIGHT_RANGE;
}

vec2 snowFieldUv(vec2 q, ivec2 sfSize) {
    return (q + SNOW_FIELD_MARGIN) * SNOW_FIELD_TEXELS / vec2(sfSize);
}

void evalExtendedSnowFields(vec2 q, bool needDirt, out vec4 outSf0, out vec4 outSf1) {
    vec2 l = lotSource(q);
    float paved = 0.0;
    float water = 0.0;
    float cement = 0.0;
    ivec2 sSize = textureSize(surMask, 0);
    float surMargin = ambient.seasonExtra2.w;
    if (sSize.x > 4 && surMargin > 0.5) {
        vec2 cell = l + surMargin - 0.5;
        ivec2 base = ivec2(floor(cell));
        vec2 fracCell = fract(cell);
        vec2 fp = fracCell;
        vec2 fc = clamp((fracCell - 0.5) / 0.40 + 0.5, 0.0, 1.0);
        float pSum = 0.0, cSum = 0.0, wSum = 0.0;
        for (int i = 0; i < 4; i++) {
            ivec2 at = clamp(base + ivec2(i & 1, i >> 1), ivec2(0), sSize - 1);
            int code = int(texelFetch(surMask, at, 0).r * 255.0 + 0.5);
            float wp = ((i & 1) == 1 ? fp.x : 1.0 - fp.x) * ((i >> 1) == 1 ? fp.y : 1.0 - fp.y);
            float wc = ((i & 1) == 1 ? fc.x : 1.0 - fc.x) * ((i >> 1) == 1 ? fc.y : 1.0 - fc.y);
            float ww = ((i & 1) == 1 ? fracCell.x : 1.0 - fracCell.x) * ((i >> 1) == 1 ? fracCell.y : 1.0 - fracCell.y);
            if ((code & 80) != 0) pSum += wp;
            if ((code & 128) != 0) cSum += wc;
            if ((code & 32) != 0) wSum += ww;
        }
        paved = smoothstep(0.50, 0.95, pSum);
        cement = cSum;
        water = wSum;
    }
    const vec2 wDir = vec2(0.9284767, 0.3713907);
    const vec2 wPerp = vec2(-0.3713907, 0.9284767);
    vec2 wCoord = vec2(dot(l, wDir) * 0.085, dot(l, wPerp) * 0.22);
    float windSwell = valueNoise(wCoord + vec2(3.7, 7.1)) * 0.76 + valueNoise(l * 0.14 + 11.3) * 0.24;
    float dirt = 0.0;
    if (needDirt) {
        vec2 w = vec2(valueNoise(l * 0.55 + 4.3), valueNoise(l * 0.55 + 19.7)) - 0.5;
        dirt = valueNoise((l + w * 1.4) * 0.30 + 2.1) * 0.55
             + valueNoise(l * 0.95 + 13.7) * 0.30
             + valueNoise(l * 2.8 + 27.3) * 0.15;
    }
    outSf0 = vec4(1.0, 0.0, 0.0, paved);
    outSf1 = vec4(water, cement, windSwell, dirt);
}

void sampleSnowFields(vec2 q, ivec2 sfSize, bool needDirt, out vec4 outSf0, out vec4 outSf1) {
    vec2 sfMaxQ = vec2(sfSize) / SNOW_FIELD_TEXELS - SNOW_FIELD_MARGIN;
    float inBox = min(
        min(q.x + SNOW_FIELD_MARGIN - 0.75, q.y + SNOW_FIELD_MARGIN - 0.75),
        min(sfMaxQ.x - 0.75 - q.x, sfMaxQ.y - 0.75 - q.y));
    if (inBox >= 0.75) {
        vec2 uv = snowFieldUv(q, sfSize);
        outSf0 = texture(snowField0, uv);
        outSf1 = texture(snowField1, uv);
        return;
    }
    vec4 ext0, ext1;
    evalExtendedSnowFields(q, needDirt, ext0, ext1);
    if (inBox <= -0.75) {
        outSf0 = ext0;
        outSf1 = ext1;
        return;
    }
    float t = smoothstep(-0.75, 0.75, inBox);
    vec2 uv = snowFieldUv(q, sfSize);
    outSf0 = mix(ext0, texture(snowField0, uv), t);
    outSf1 = mix(ext1, texture(snowField1, uv), t);
}

float sampleWindSwellAt(vec2 q, ivec2 sfSize) {
    vec4 sf0, sf1;
    sampleSnowFields(q, sfSize, false, sf0, sf1);
    return sf1.b;
}

float pressedAt(vec2 at) {
    ivec2 size = textureSize(trailMap, 0);
    if (size.x < 4) return 0.0;
    vec2 lotPt = lotSource(at);
    vec2 texel = (lotPt + TRAIL_MARGIN) * TRAIL_TEXELS - 0.5;
    if (texel.x < -0.5 || texel.y < -0.5 || texel.x > float(size.x) - 0.5 || texel.y > float(size.y) - 0.5) return 0.0;
    float sum = texture(trailMap, (lotPt + TRAIL_MARGIN) * TRAIL_TEXELS / vec2(size)).r;
    return smoothstep(0.35, 0.65, sum);
}

float samplePondWaterTap(ivec2 ip, ivec2 maxI, bool hasSprite) {
    ip = clamp(ip, ivec2(0), maxI);
    vec3 c = unlitOutdoor(texelFetch(source, ip, 0).rgb);
    if (hasSprite) {
        vec4 sp = texelFetch(spriteMap, ip, 0);
        if (sp.a > 0.004 && sp.a < 0.99) {
            c = clamp((c - unlitOutdoor(sp.rgb)) / max(1.0 - sp.a, 0.02), vec3(0.0), maxUnlitOutdoor());
        }
    }
    return pondWaterOf(c);
}

float samplePondGroundWater(vec2 q, float base, float wTile) {
    vec2 scene = vec2(32.0 * (q.x - q.y), 16.0 * (q.x + q.y) - 40.0 * base) + ambient.frame.xy;
    vec2 px = scene * ambient.view.z + ambient.view.xy;
    if (px.x < 0.5 || px.y < 0.5 || px.x >= ambient.extent.x - 0.5 || px.y >= ambient.extent.y - 0.5)
        return smoothstep(0.55, 0.90, wTile);
    ivec2 maxI = max(ivec2(ambient.extent.xy) - 1, ivec2(0));
    ivec2 ip0 = clamp(ivec2(floor(px)), ivec2(0), maxI);
    bool hasSprite = textureSize(spriteMap, 0).x > 4;
    if (texelFetch(depthMap, ip0, 0).r < 1.0) {
        float stepPx = max(2.0, 3.0 * ambient.view.z);
        const vec2 OFFS[4] = vec2[4](vec2(1.0, 0.0), vec2(-1.0, 0.0), vec2(0.0, 1.0), vec2(0.0, -1.0));
        float acc = 0.0;
        float wSum = 0.0;
        for (int k = 0; k < 4; k++) {
            ivec2 np = clamp(ivec2(floor(px + OFFS[k] * stepPx)), ivec2(0), maxI);
            if (texelFetch(depthMap, np, 0).r >= 1.0) {
                acc += samplePondWaterTap(np, maxI, hasSprite);
                wSum += 1.0;
            }
        }
        return wSum > 0.0 ? acc / wSum : smoothstep(0.55, 0.90, wTile);
    }
    vec2 t = px - 0.5;
    ivec2 b = ivec2(floor(t));
    vec2 f = t - vec2(b);
    float sum = 0.0;
    for (int i = 0; i < 4; i++) {
        ivec2 cIdx = clamp(b + ivec2(i & 1, i >> 1), ivec2(0), maxI);
        float w = ((i & 1) == 1 ? f.x : 1.0 - f.x) * ((i >> 1) == 1 ? f.y : 1.0 - f.y);
        float tap = texelFetch(depthMap, cIdx, 0).r >= 1.0
            ? samplePondWaterTap(cIdx, maxI, hasSprite)
            : samplePondWaterTap(ip0, maxI, hasSprite);
        sum += tap * w;
    }
    return sum;
}

float pondBasinKeep(vec2 q, float base, float wTile) {
    if (wTile <= 0.008) return 1.0;
    float w0 = samplePondGroundWater(q, base, wTile);
    const float R1 = 0.048;
    const float R2 = 0.072;
    float wCard = 0.25 * (
        samplePondGroundWater(q + vec2(R1, 0.0), base, wTile) +
        samplePondGroundWater(q - vec2(R1, 0.0), base, wTile) +
        samplePondGroundWater(q + vec2(0.0, R1), base, wTile) +
        samplePondGroundWater(q - vec2(0.0, R1), base, wTile));
    if (w0 > 0.85 && wCard > 0.80) return 0.0;
    float wDiag = 0.25 * (
        samplePondGroundWater(q + vec2(R2, R2), base, wTile) +
        samplePondGroundWater(q - vec2(R2, R2), base, wTile) +
        samplePondGroundWater(q + vec2(R2, -R2), base, wTile) +
        samplePondGroundWater(q - vec2(R2, -R2), base, wTile));
    float wSmooth = 0.26 * w0 + 0.44 * wCard + 0.30 * wDiag;
    return 1.0 - smoothstep(0.08, 0.56, wSmooth);
}

float nearIndoorWall(vec2 xy, float z, float radius) {
    float w = 0.0;
    for (int i = 0; i < 4; i++) {
        vec2 card = radius * vec2(i == 0 ? 1.0 : i == 1 ? -1.0 : 0.0, i == 2 ? 1.0 : i == 3 ? -1.0 : 0.0);
        vec2 diag = radius * vec2(i < 2 ? 1.0 : -1.0, (i & 1) == 1 ? 1.0 : -1.0);
        w = max(w, indoors(vec3(xy + card, z)));
        w = max(w, indoors(vec3(xy + diag, z)));
    }
    return w;
}

float openSnowHeight(float windSwell, float full, float amount) {
    float windLead = (windSwell - 0.5) * 0.18 * smoothstep(0.0, 0.10, amount) * (1.0 - 0.65 * smoothstep(0.55, 1.05, amount));
    float onset = clamp((amount + windLead) / max(amount, 1e-4), 0.0, 1.35);
    return onset <= 0.001 ? 0.0 : full * onset * (0.84 + 0.32 * windSwell);
}

float snowHeight(vec2 q, float base, float full, float amount, float groundWear, float isVac, ivec2 sfSize, bool hasTrail) {
    if (amount <= 0.001) return 0.0;
    float expOut = surfaceSkyExposure(vec3(q, base + 0.1));
    if (expOut <= 0.001) return 0.0;
    vec4 sf0, sf1;
    sampleSnowFields(q, sfSize, false, sf0, sf1);
    float outside = min(sf0.r, expOut);
    if (outside <= 0.001) return 0.0;

    float bank = sf0.g;
    float overhead = sf0.b;
    float paved = sf0.a;
    float windSwell = sf1.b;

    float vacWear = isVac * groundWear * 0.72;
    float shelterDelay = (0.16 * overhead + 0.14 * vacWear) * (1.0 - 0.62 * smoothstep(0.42, 1.05, amount));
    float windLead = ((windSwell - 0.5) * 0.18 + 0.05 * bank) * smoothstep(0.0, 0.10, amount) * (1.0 - 0.65 * smoothstep(0.55, 1.05, amount));
    float effAmt = max(0.0, amount * (1.0 + 0.14 * bank) - shelterDelay + windLead);
    float onset = clamp(effAmt / max(amount, 1e-4), 0.0, 1.35);
    if (onset <= 0.001) return 0.0;
    float depthScale = (0.84 + 0.32 * windSwell) * (1.0 - 0.24 * overhead - 0.45 * vacWear);
    float paveKeep = 1.0;
    if (paved > 0.001) {
        vec2 lqP = lotSource(q);
        float driftN = valueNoise(lqP * 1.35 + 5.1) * 0.62 + valueNoise(lqP * 4.2 + 19.3) * 0.38;
        float effPaved = smoothstep(0.06 + 0.46 * driftN, 0.78 + 0.20 * driftN, paved);
        paveKeep = 1.0 - effPaved * mix(0.97, 0.996, clamp(amount - 0.6, 0.0, 1.0));
    }
    float waterKeep = sf1.r > 0.008 ? pondBasinKeep(q, base, sf1.r) : 1.0;
    float snow = full * onset * outside * depthScale * (1.0 + 0.16 * bank) * paveKeep * waterKeep;
    if (snow <= 0.001) return 0.0;
    return hasTrail ? snow - min(0.025, snow * 0.5) * pressedAt(q) : snow;
}

void evalGroundTerms(
    vec3 c, vec2 xy, float isGroundF, float vacLot, ivec2 sfSize, out float isVacSnowLot,
    out float earthMask, out float terrainWear, out float greenOut, out float lumOut, out float wTileOut)
{
    lumOut = dot(c, LUMA);
    float pondBlue = pondWaterOf(c);
    greenOut = greenOf(c) * (1.0 - pondBlue);
    float pavedHere = 0.0;
    float cementHere = 0.0;
    float waterHere = 0.0;
    if (isGroundF > 0.5 && sfSize.x > 4) {
        vec4 sf0, sf1;
        sampleSnowFields(xy, sfSize, false, sf0, sf1);
        pavedHere = sf0.a;
        waterHere = sf1.r;
        cementHere = sf1.g;
    }
    wTileOut = waterHere;
    float vacSnowBlue = (isGroundF > 0.5 && pavedHere < 0.35 && cementHere < 0.35 && waterHere < 0.10)
        ? smoothstep(0.32, 0.52, c.b) * smoothstep(0.01, 0.05, c.b - c.r)
        : 0.0;
    isVacSnowLot = clamp(max(vacLot, vacSnowBlue), 0.0, 1.0);
    float warmOverGreen = smoothstep(-0.01, 0.04, (c.r - c.g) / max(c.r, 0.05));
    float vacWarmth = (c.r - c.b) / max(c.r + c.b, 0.05);
    float naturalEarth = max(greenOut, smoothstep(0.34, 0.52, vacWarmth)) * (1.0 - pondBlue);
    earthMask = isGroundF * clamp(max(naturalEarth, isVacSnowLot * (1.0 - pondBlue)), 0.0, 1.0) * (1.0 - cementHere);
    float vacDirt = (isGroundF > 0.5 && pavedHere < 0.35 && pondBlue < 0.25)
        ? warmOverGreen * smoothstep(0.015, 0.24, vacWarmth) * smoothstep(0.03, 0.10, c.r)
          * isVacSnowLot * (1.0 - cementHere)
        : 0.0;
    float homeWear = (isGroundF > 0.5 && pavedHere < 0.35 && waterHere < 0.10 && pondBlue < 0.25)
        ? smoothstep(0.76, 1.12, c.r / max(c.g, 0.015))
          * smoothstep(0.42, 0.58, vacWarmth)
          * smoothstep(0.015, 0.045, max(c.r, c.g))
          * (1.0 - isVacSnowLot) * (1.0 - cementHere)
        : 0.0;
    terrainWear = max(vacDirt, homeWear);
}

vec3 winterDullColor(vec3 c, vec3 herePt, vec2 lotPt, float lumVal, float greenVal, float hereCrust, float isVacSnowLot, float coveredVal, bool isGround, float amount, float wTile) {
    float snowPresence = smoothstep(0.0, 0.35, amount);
    if (isGround && wTile > 0.008) {
        vec2 xy = herePt.xy;
        float pondWater = pondWaterOf(c);
        float baseZ = herePt.z;
        const float R1 = 0.055;
        const float R2 = 0.115;
        float wInner = 0.25 * (
            samplePondGroundWater(xy + vec2(R1, 0.0), baseZ, wTile) +
            samplePondGroundWater(xy - vec2(R1, 0.0), baseZ, wTile) +
            samplePondGroundWater(xy + vec2(0.0, R1), baseZ, wTile) +
            samplePondGroundWater(xy - vec2(0.0, R1), baseZ, wTile));
        float wOuter = 0.125 * (
            samplePondGroundWater(xy + vec2(R2, 0.0), baseZ, wTile) +
            samplePondGroundWater(xy - vec2(R2, 0.0), baseZ, wTile) +
            samplePondGroundWater(xy + vec2(0.0, R2), baseZ, wTile) +
            samplePondGroundWater(xy - vec2(0.0, R2), baseZ, wTile) +
            samplePondGroundWater(xy + vec2(0.707 * R2, 0.707 * R2), baseZ, wTile) +
            samplePondGroundWater(xy + vec2(-0.707 * R2, 0.707 * R2), baseZ, wTile) +
            samplePondGroundWater(xy + vec2(0.707 * R2, -0.707 * R2), baseZ, wTile) +
            samplePondGroundWater(xy + vec2(-0.707 * R2, -0.707 * R2), baseZ, wTile));
        float freezeNoise = valueNoise(lotPt * 2.4 + 5.7) * 0.60 + valueNoise(lotPt * 6.8 + 19.3) * 0.40;
        float wField = 0.45 * wInner + 0.55 * wOuter;
        float shoreRim = smoothstep(0.04, 0.78, (1.0 - wField) + (freezeNoise - 0.5) * 0.24);
        float ripple = clamp((lumVal - 0.040) * 3.0, -0.07, 0.09);
        vec3 coldWater = mix(c, srgbToLinear(vec3(0.16, 0.28, 0.42)) * clamp(lumVal / 0.042, 0.65, 1.35), 0.58 * snowPresence);
        float effFreeze = amount * (1.0 - 0.18 * coveredVal) + 0.28 * shoreRim + (freezeNoise - 0.5) * 0.16;
        float iceSheet = smoothstep(0.15, 0.66, effFreeze);
        float rimeCover = smoothstep(0.42, 1.12, effFreeze + 0.24 * shoreRim + (hereCrust - 0.5) * 0.18);
        vec3 blueIce = srgbToLinear(vec3(0.46, 0.59, 0.73)) * (0.94 + ripple + 0.11 * hereCrust);
        vec3 frostRim = mix(SNOW_SHADE, SNOW, 0.54 + 0.28 * hereCrust);
        vec3 frozen = mix(blueIce, frostRim, clamp(0.24 * rimeCover + 0.64 * shoreRim * smoothstep(0.18, 0.70, amount), 0.0, 0.90));
        vec3 icedPond = mix(coldWater, frozen, iceSheet);

        float bankMask = clamp(max(max(wInner, wOuter) * 2.2, smoothstep(0.08, 0.36, (c.r - c.b) / max(c.r + c.b, 0.04)) * (1.0 - greenVal)), 0.0, 1.0);
        vec3 coldBank = recolor(c, srgbToLinear(vec3(0.42, 0.45, 0.49)));
        vec3 snowBank = mix(SNOW_SHADE, SNOW, 0.62 + 0.24 * hereCrust);
        vec3 frostedBank = mix(coldBank, snowBank, smoothstep(0.08, 0.42, amount));
        vec3 nonWaterCol = mix(c, frostedBank, bankMask * snowPresence);
        if (pondWater > 0.01 || bankMask > 0.01) {
            return mix(nonWaterCol, icedPond, pondWater);
        }
    }
    vec3 targetHue = (isGround && isVacSnowLot < 0.5) ? vec3(0.31, 0.38, 0.28) : vec3(0.30, 0.42, 0.36);
    return mix(c, recolor(c, targetHue), 0.38 * greenVal * snowPresence);
}

vec3 marchSnowDrift(
    vec3 srcCol, vec3 baseCol, float lumVal, vec3 pt, float baseZ, float h0,
    float amount, float deep, float earthMask, float terrainWear, float isVacSnowLot, bool isGround, ivec2 sfSize,
    out float outEdge, out float outHitT, out float outHitS)
{
    outEdge = 0.0;
    outHitT = -1.0;
    outHitS = 0.0;
    if (sfSize.x <= 4) return baseCol;
    float full = 0.055 * min(amount, 1.0) + 0.285 * deep;
    float top = full * 1.95;
    if (h0 >= top) return baseCol;
    if (!isGround) {
        if (pt.z < baseZ - 0.02 && nearIndoorWall(pt.xy, baseZ + 0.1, 0.12) >= 0.05) return baseCol;
        for (int i = 0; i < 3; i++) {
            float toCamera = i == 0 ? 0.08 : i == 1 ? 0.20 : 0.32;
            if (indoors(vec3(pt.xy + toCamera, baseZ + 0.1)) > 0.30) return baseCol;
        }
        float mWallR = 0.42 * smoothstep(0.08, 0.22, h0);
        if (mWallR > 0.005) {
            float wall = max(nearIndoorWall(pt.xy, baseZ + 0.1, mWallR),
                         max(nearIndoorWall(pt.xy, baseZ + STORY_HEIGHT + 0.1, mWallR), nearIndoorWall(pt.xy, pt.z, mWallR)));
            if (wall >= 0.05) return baseCol;
        }
    }
    float groundWear = (isGround && earthMask > 0.01) ? terrainWear : 0.0;
    bool hasTrail = textureSize(trailMap, 0).x > 1;
    float e = 0.12;
    float hitT = -1.0, hitS = 0.0;
    float faceBlend = 0.0;
    vec2 q = pt.xy;
    float gx = 0.0, gy = 0.0;
    bool analyticDone = false;

    if (isGround && h0 == 0.0 && groundWear <= 1e-4 && amount > 0.001) {
        float maxOff = 0.5 * (top / 0.4) + 0.14;
        vec2 farPt = pt.xy + vec2(maxOff);
        vec4 sf0A, sf1A, sf0B, sf1B;
        sampleSnowFields(pt.xy, sfSize, false, sf0A, sf1A);
        sampleSnowFields(farPt, sfSize, false, sf0B, sf1B);
        if (min(sf0A.r, sf0B.r) > 0.999
            && max(max(sf0A.g, sf0B.g), max(sf0A.b, sf0B.b)) <= 1e-4
            && max(sf0A.a, sf0B.a) <= 1e-4) {
            if (max(sf1A.r, sf1B.r) <= 1e-4
                && surfaceSkyExposure(vec3(pt.xy, baseZ + 0.1)) > 0.999
                && surfaceSkyExposure(vec3(farPt, baseZ + 0.1)) > 0.999
                && (!hasTrail || (pressedAt(pt.xy) <= 0.0 && pressedAt(pt.xy + vec2(0.5 * maxOff)) <= 0.0))) {
                float shA = openSnowHeight(sf1A.b, full, amount);
                if (shA > 0.001) {
                    float shB = openSnowHeight(sf1B.b, full, amount);
                    float slope = (shB - shA) / max(0.8 * maxOff, 1e-4);
                    float candT = max(0.0, (shA / 0.4) / max(1.0 - slope, 0.2));
                    vec2 candQ = pt.xy + 0.5 * candT;
                    if (!hasTrail || pressedAt(candQ) <= 0.0) {
                        hitT = candT;
                        q = candQ;
                        hitS = openSnowHeight(sampleWindSwellAt(q, sfSize), full, amount);
                        gx = (openSnowHeight(sampleWindSwellAt(q + vec2(e, 0.0), sfSize), full, amount) - hitS) / e;
                        gy = (openSnowHeight(sampleWindSwellAt(q + vec2(0.0, e), sfSize), full, amount) - hitS) / e;
                        analyticDone = true;
                    }
                }
            }
        }
    }

    if (!analyticDone) {
        int steps = amount > 1.0 ? 8 : 6;
        float dt = (top - h0) / 0.4 / float(steps);
        float nextS = -1.0;
        float prevDiff = 0.0, prevS = 0.0;
        bool hasPrev = false;
        for (int i = steps - 1; i >= 0; i--) {
            float t = float(i) * dt;
            float sh = snowHeight(pt.xy + 0.5 * t, baseZ, full, amount, groundWear, isVacSnowLot, sfSize, hasTrail);
            float diff = sh - (h0 + 0.4 * t);
            if (diff > 0.0) {
                hitT = t;
                hitS = sh;
                if (hasPrev) {
                    hitT += dt * diff / max(diff - prevDiff, 1e-4);
                    nextS = prevS;
                }
                break;
            }
            prevDiff = diff;
            prevS = sh;
            hasPrev = true;
        }
        if (hitT < 0.0) return baseCol;
        q = pt.xy + 0.5 * hitT;
        faceBlend = nextS >= 0.0
            ? smoothstep(1.8 * 0.4 * dt + 0.018, 1.8 * 0.4 * dt + 0.052, hitS - nextS)
            : 0.0;
        float s0 = isGround ? snowHeight(q, baseZ, full, amount, groundWear, isVacSnowLot, sfSize, hasTrail) : h0 + 0.4 * hitT;
        gx = (snowHeight(q + vec2(e, 0.0), baseZ, full, amount, groundWear, isVacSnowLot, sfSize, hasTrail) - s0) / e;
        gy = (snowHeight(q + vec2(0.0, e), baseZ, full, amount, groundWear, isVacSnowLot, sfSize, hasTrail) - s0) / e;
    }
    vec4 qSf0, qSf1;
    sampleSnowFields(q, sfSize, isGround && isVacSnowLot > 0.35, qSf0, qSf1);
    float qPaved = isGround ? qSf0.a : 0.0;
    float qCement = isGround ? qSf1.g : 0.0;
    float thinTaper = isGround ? (1.0 - smoothstep(0.015, 0.085, hitS)) : 0.0;
    float paveEdgeSoft = max(smoothstep(0.02, 0.36, qPaved), thinTaper);
    faceBlend *= 1.0 - paveEdgeSoft;
    vec3 n2 = normalize(vec3(-gx, -gy, 1.0));
    vec3 sunDir = normalize(ambient.sunLot.xyz);
    float lit = clamp(1.0 + 1.05 * (dot(n2, sunDir) - sunDir.z), 0.72, 1.18);
    lit = mix(lit, max(lit, 0.98), paveEdgeSoft);
    if (isGround && !analyticDone) {
        vec4 nearX, nearY, unusedField;
        sampleSnowFields(q + vec2(e, 0.0), sfSize, false, nearX, unusedField);
        sampleSnowFields(q + vec2(0.0, e), sfSize, false, nearY, unusedField);
        float roadside = smoothstep(0.0, 0.05, max(qPaved, max(nearX.a, nearY.a)));
        lit = mix(lit, clamp(lit, 0.98, 1.04), roadside);
    }
    vec2 lq = lotSource(q);
    float qCrust = snowCrust(lq);
    float qSwell = valueNoise(lq * 0.26 + 9.0);
    float grainShade = (1.0 - qCrust) * mix(0.09, 0.04, deep) + (1.0 - smoothstep(0.2, 0.8, qSwell)) * 0.09;
    vec3 qSnow = mix(SNOW, SNOW_SHADE, clamp(grainShade, 0.0, 0.30));
    float greySlab = isGround
        ? clamp(max(qCement, smoothstep(0.16, 0.32, lumVal) * (1.0 - smoothstep(0.03, 0.12, greenOf(srcCol)))), 0.0, 1.0)
        : 0.0;
    float under = isGround ? mix(min(lumVal, 0.22), 0.09, greySlab) : 0.21;
    qSnow *= 1.0 + 0.26 * (1.0 - smoothstep(0.018, 0.065, hitS)) * (under - 0.16);
    if (isGround && qPaved < 0.35 && isVacSnowLot > 0.35) {
        float qEarth = earthMask * (1.0 - qCement);
        if (qEarth > 0.01) {
            float thinness = 1.0 - smoothstep(0.012, 0.10, hitS);
            float qBank = qSf0.g;
            float patchDirt = smoothstep(0.56, 0.88, qSf1.a) * (1.0 - 0.80 * qBank);
            float rawDirt = max(terrainWear * 0.86, patchDirt * 0.10);
            float thinScale = mix(0.70 + 0.30 * thinness, 0.40 + 0.60 * thinness, 1.0 - terrainWear);
            float dirtMix = clamp(rawDirt * thinScale * (1.0 - qPaved) * qEarth, 0.0, 0.86);
            float dirtBlend = smoothstep(0.12, 0.82, dirtMix + (0.5 - qCrust) * 0.10) * isVacSnowLot;
            vec3 qDirt = mix(DIRT_DARK, DIRT_LIGHT, 0.35 + 0.55 * qCrust) * mix(0.82, 1.15, smoothstep(0.06, 0.22, lumVal));
            qDirt = mix(qDirt, srcCol, 0.65 * isVacSnowLot * smoothstep(0.10, 0.30, terrainWear));
            qSnow = mixPerceptual(qSnow, qDirt, dirtBlend);
        }
    }
    float pressed = (!analyticDone && hasTrail) ? pressedAt(q) : 0.0;
    if (pressed > 0.0) {
        vec2 toSun = normalize(ambient.sunLot.xy + vec2(1e-4)) * 0.03;
        float shaded = clamp(pressed - pressedAt(q + toSun), 0.0, 1.0);
        float facing2 = clamp(pressed - pressedAt(q - toSun), 0.0, 1.0);
        qSnow = mix(qSnow, SNOW_SHADE * 0.90, 0.28 * pressed) * (1.0 - 0.12 * shaded + 0.07 * facing2);
    }
    float daySun2 = max(0.0, 1.0 - ambient.weather.w);
    float qGlint = smoothstep(0.68, 0.94, valueNoise(lq * 24.0) * valueNoise(lq * 41.0 + 31.7)) * daySun2;
    qSnow += vec3(0.020, 0.024, 0.034) * qGlint;
    vec3 seen = mix(qSnow * lit, SNOW_SHADE * (0.90 + 0.08 * qCrust), faceBlend);
    float edge;
    if (isGround) {
        float pondWater = pondWaterOf(srcCol);
        float normSnow = hitS / 0.055;
        float tuft = valueNoise(lq * 22.0 + 4.1) * 0.65 + valueNoise(lq * 39.0 + 13.7) * 0.35;
        float grassBlade = greenOf(srcCol) * (1.0 - pondWater) * clamp(0.45 * smoothstep(0.04, 0.16, lumVal) + 0.55 * tuft, 0.0, 1.0);
        float roughness = mix(grassBlade, max(grassBlade, 0.30 + 0.40 * tuft), greySlab);
        float stoneGrain = qPaved > 0.01 ? (0.55 + 0.45 * tuft) : 1.0;
        float dust = smoothstep(0.03, 0.32, normSnow * stoneGrain)
                   * (1.0 - 0.48 * roughness * (1.0 - smoothstep(0.22, 0.62, normSnow)));
        float blanket = smoothstep(0.22 + 0.10 * roughness, 0.62, normSnow);
        baseCol *= mix(1.0, 0.30, greySlab * smoothstep(0.12, 0.45, normSnow));
        edge = clamp(mix(0.45 * dust, 1.0, blanket), 0.0, 1.0);
    } else {
        edge = smoothstep(0.006, 0.024, hitS);
    }
    outEdge = edge;
    outHitT = hitT;
    outHitS = hitS;
    return mixPerceptual(baseCol, seen, edge);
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
    float inHere = mapped ? indoors(here) : 0.0;
    float outdoor = mapped ? 1.0 - inHere : 1.0;
    if (mapped && !ground) outdoor = min(outdoor, 1.0 - indoors(here - vec3(0.0, 0.0, 0.25)));
    if (outdoor <= 0.0) {
        color = orig;
        return;
    }
    float skyExposed = mapped ? surfaceSkyExposure(ground ? here : here + vec3(0.0, 0.0, 0.45)) : 1.0;
    float winterOutdoor = min(outdoor, skyExposed);
    if (mapped) winterOutdoor *= 1.0 - smoothstep(0.32, 0.48, inHere);

    vec3 result = src;
    if (winterOutdoor > 1e-4) {
        vec2 lot = lotSource(here.xy);
        float amount = ambient.season.y;
        ivec2 sfSize = textureSize(snowField0, 0);
        vec4 sf0Here = vec4(1.0, 0.0, 0.0, 0.0);
        vec4 sf1Dummy = vec4(0.0);
        if (ground && sfSize.x > 4) {
            sampleSnowFields(here.xy, sfSize, false, sf0Here, sf1Dummy);
        }
        float covered = 0.0;
        if (mapped && !(ground && sfSize.x > 4 && sf0Here.g <= 1e-4 && sf0Here.b <= 1e-4)) {
            covered = smoothstep(0.3, 0.9, topAt(here.xy) - here.z);
            covered += smoothstep(0.3, 0.9, topAt(here.xy + vec2(0.35, 0.0)) - here.z);
            covered += smoothstep(0.3, 0.9, topAt(here.xy - vec2(0.35, 0.0)) - here.z);
            covered += smoothstep(0.3, 0.9, topAt(here.xy + vec2(0.0, 0.35)) - here.z);
            covered += smoothstep(0.3, 0.9, topAt(here.xy - vec2(0.0, 0.35)) - here.z);
            covered *= 0.2;
        }
        bool sim = textureSize(simMap, 0).x > 1 && texelFetch(simMap, ip, 0).r > 0.5;
        bool hasSpriteLayer = textureSize(spriteMap, 0).x > 4;
        vec4 sp = hasSpriteLayer ? texelFetch(spriteMap, ip, 0) : vec4(0.0);
        bool hasPartialSprite = hasSpriteLayer && sp.a > 0.004 && sp.a < 0.99;
        vec3 spUnlit = unlitOutdoor(sp.rgb);
        vec3 maxUnlit = maxUnlitOutdoor();
        vec3 spriteB = hasPartialSprite ? clamp((src - spUnlit) / max(1.0 - sp.a, 0.02), vec3(0.0), maxUnlit) : src;
        vec3 spriteF = hasPartialSprite ? clamp(spUnlit / sp.a, vec3(0.0), maxUnlit) : src;
        vec3 workSrc = (ground && hasPartialSprite) ? spriteB : ((!ground && hasPartialSprite) ? spriteF : src);
        float vacLot = 1.0 - smoothstep(0.25, 0.75, ambient.seasonExtra.x);
        float isVacSnowLot, earthMask, terrainWear, workGreen, workLum, wTileHere;
        evalGroundTerms(workSrc, here.xy, ground ? 1.0 : 0.0, vacLot, sfSize, isVacSnowLot, earthMask, terrainWear, workGreen, workLum, wTileHere);
        float hereCrust = snowCrust(lot);
        vec3 dull = sim ? workSrc : winterDullColor(workSrc, here, lot, workLum, workGreen, hereCrust, isVacSnowLot, covered, ground, amount, wTileHere);
        float deep = clamp(amount - 1.0, 0.0, 1.0);
        float poolWater = 0.0;
        bool hasClampedBaseG = ground || !mapped;
        float clampedBaseG = here.z;
        if (!sim && (!ground || !mapped)) {
            vec2 maxIdx = ambient.extent.xy - 1.0;
            float facing = 1.0;
            bool smoothVertWall = false;
            if (!ground) {
                vec3 p = centre.xyz;
                float s1 = max(2.0, 2.0 * ambient.view.z);
                float s2 = s1 * 2.0;
                float wxSum = 0.0, wySum = 0.0;
                vec3 dxAcc = vec3(0.0), dyAcc = vec3(0.0);
                bool lOk1 = false, rOk1 = false, uOk1 = false, dOk1 = false;
                for (int r = 0; r < 2; r++) {
                    float st = r == 0 ? s1 : s2;
                    float w = r == 0 ? 0.60 : 0.40;
                    vec2 lPx = floor(clamp(pixel - vec2(st, 0.0), vec2(0.0), maxIdx)) + 0.5;
                    vec2 rPx = floor(clamp(pixel + vec2(st, 0.0), vec2(0.0), maxIdx)) + 0.5;
                    vec4 ql = positionAt(lPx);
                    vec4 qr = positionAt(rPx);
                    float dxl = abs(p.x - ql.x);
                    float dxr = abs(qr.x - p.x);
                    bool lOk = ql.w < 0.25 && dxl > 0.25 && abs(ql.z - p.z) < 1.6 * dxl + 4.5;
                    bool rOk = qr.w < 0.25 && dxr > 0.25 && abs(qr.z - p.z) < 1.6 * dxr + 4.5;
                    if (workGreen < 0.15) {
                        if (lOk && greenOf(unlitOutdoor(texelFetch(source, ivec2(lPx), 0).rgb)) > 0.35) lOk = false;
                        if (rOk && greenOf(unlitOutdoor(texelFetch(source, ivec2(rPx), 0).rgb)) > 0.35) rOk = false;
                        if (r == 0) {
                            if (lOk) {
                                vec2 mPx = floor(clamp(pixel - vec2(0.5 * st, 0.0), vec2(0.0), maxIdx)) + 0.5;
                                vec4 qm = positionAt(mPx);
                                if (qm.w >= 0.25 || abs(qm.z - p.z) >= 1.6 * abs(p.x - qm.x) + 4.5 || greenOf(unlitOutdoor(texelFetch(source, ivec2(mPx), 0).rgb)) > 0.35) lOk = false;
                            }
                            if (rOk) {
                                vec2 mPx = floor(clamp(pixel + vec2(0.5 * st, 0.0), vec2(0.0), maxIdx)) + 0.5;
                                vec4 qm = positionAt(mPx);
                                if (qm.w >= 0.25 || abs(qm.z - p.z) >= 1.6 * abs(qm.x - p.x) + 4.5 || greenOf(unlitOutdoor(texelFetch(source, ivec2(mPx), 0).rgb)) > 0.35) rOk = false;
                            }
                        } else {
                            lOk = lOk && lOk1;
                            rOk = rOk && rOk1;
                        }
                    }
                    if (r == 0) { lOk1 = lOk; rOk1 = rOk; }
                    if (lOk && rOk) { dxAcc += (qr.xyz - ql.xyz) * (0.5 * w); wxSum += w; }
                    else if (rOk)   { dxAcc += (qr.xyz - p) * w;              wxSum += w; }
                    else if (lOk)   { dxAcc += (p - ql.xyz) * w;              wxSum += w; }

                    vec2 uPx = floor(clamp(pixel - vec2(0.0, st), vec2(0.0), maxIdx)) + 0.5;
                    vec2 dPx = floor(clamp(pixel + vec2(0.0, st), vec2(0.0), maxIdx)) + 0.5;
                    vec4 qu = positionAt(uPx);
                    vec4 qd = positionAt(dPx);
                    float dyu = abs(p.y - qu.y);
                    float dyd = abs(qd.y - p.y);
                    bool uOk = qu.w < 0.25 && dyu > 0.25 && abs(qu.z - p.z) < 2.2 * dyu + 4.5;
                    bool dOk = qd.w < 0.25 && dyd > 0.25 && abs(qd.z - p.z) < 2.2 * dyd + 4.5;
                    if (workGreen < 0.15) {
                        if (uOk && greenOf(unlitOutdoor(texelFetch(source, ivec2(uPx), 0).rgb)) > 0.35) uOk = false;
                        if (dOk && greenOf(unlitOutdoor(texelFetch(source, ivec2(dPx), 0).rgb)) > 0.35) dOk = false;
                        if (r == 0) {
                            if (uOk) {
                                vec2 mPx = floor(clamp(pixel - vec2(0.0, 0.5 * st), vec2(0.0), maxIdx)) + 0.5;
                                vec4 qm = positionAt(mPx);
                                if (qm.w >= 0.25 || abs(qm.z - p.z) >= 2.2 * abs(p.y - qm.y) + 4.5 || greenOf(unlitOutdoor(texelFetch(source, ivec2(mPx), 0).rgb)) > 0.35) uOk = false;
                            }
                            if (dOk) {
                                vec2 mPx = floor(clamp(pixel + vec2(0.0, 0.5 * st), vec2(0.0), maxIdx)) + 0.5;
                                vec4 qm = positionAt(mPx);
                                if (qm.w >= 0.25 || abs(qm.z - p.z) >= 2.2 * abs(qm.y - p.y) + 4.5 || greenOf(unlitOutdoor(texelFetch(source, ivec2(mPx), 0).rgb)) > 0.35) dOk = false;
                            }
                        } else {
                            uOk = uOk && uOk1;
                            dOk = dOk && dOk1;
                        }
                    }
                    if (r == 0) { uOk1 = uOk; dOk1 = dOk; }
                    if (uOk && dOk) { dyAcc += (qd.xyz - qu.xyz) * (0.5 * w); wySum += w; }
                    else if (dOk)   { dyAcc += (qd.xyz - p) * w;              wySum += w; }
                    else if (uOk)   { dyAcc += (p - qu.xyz) * w;              wySum += w; }
                }
                facing = 0.0;
                if (wxSum > 0.0 && wySum > 0.0) {
                    vec3 dx = dxAcc / wxSum;
                    vec3 dy = dyAcc / wySum;
                    vec3 cr = cross(dy, dx);
                    float crLen = length(cr);
                    if (crLen > 1e-5) {
                        vec3 n = cr / crLen;
                        if (n.z < 0.0) n = -n;
                        facing = clamp(dot(n, WORLD_UP), 0.0, 1.0);
                    }
                }
                smoothVertWall = lOk1 && rOk1 && uOk1 && dOk1 && facing < 0.22;
            }
            float macroWind = valueNoise(lot * 0.18 + 4.3) * 0.74 + valueNoise(lot * 0.42 + 13.1) * 0.26;
            float effDepth = max(0.0, amount * (1.0 - 0.32 * covered) + (macroWind - 0.5) * 0.05 * smoothstep(0.0, 0.16, amount));
            float lying = clamp(mix(0.45 * smoothstep(0.012, 0.28, effDepth), 1.0, smoothstep(0.20, 0.68, effDepth)), 0.0, 1.0);
            float baseAlt = mapped ? groundAt(pixel) : -1.0e5;
            float groundFallback = baseAlt > -1.0e4 ? lotPoint(centre.xy, baseAlt / DEPTH_UNIT, true, ambient.frame.xy).z : ambient.contact.w;
            float roofBase = mapped ? terrainBaseAt(here.xy, groundFallback) : groundFallback;
            if (mapped && baseAlt > -1.0e4) {
                clampedBaseG = roofBase;
                hasClampedBaseG = true;
            }
            float relZ = mapped ? here.z - roofBase : 0.0;
            int roofWedges = 0;
            float bestRoofFacing = 0.0;
            if (!ground && mapped && !smoothVertWall && relZ > STORY_HEIGHT + 0.08 && workGreen < 0.35) {
                vec3 p0 = centre.xyz;
                vec2 maxPx = ambient.extent.xy - 0.5;
                float rP = max(3.0, 6.5 * ambient.view.z);
                float wP = max(1.2, 1.5 * ambient.view.z);
                float planeTol = clamp(0.32 / max(ambient.view.z, 0.25), 0.32, 1.15);
                for (int i = 0; i < 12; i++) {
                    vec2 dir = ROOF_DIRS[i];
                    vec2 perp = vec2(-dir.y, dir.x);
                    vec2 pT = clamp(floor(pixel + dir * rP)             + 0.5, vec2(0.5), maxPx);
                    vec2 pL = clamp(floor(pixel + dir * rP + perp * wP) + 0.5, vec2(0.5), maxPx);
                    vec2 pR = clamp(floor(pixel + dir * rP - perp * wP) + 0.5, vec2(0.5), maxPx);
                    if (length(pT - pixel) < 0.65 * rP || length(pL - pR) < 0.75 * wP) continue;
                    vec4 qL = positionAt(pL);
                    if (qL.w >= 0.25 || abs(qL.z - p0.z) >= 130.0) continue;
                    vec4 qR = positionAt(pR);
                    if (qR.w >= 0.25 || abs(qR.z - p0.z) >= 130.0 || abs(qL.z - qR.z) >= 45.0) continue;
                    vec3 cr = cross(qL.xyz - p0, qR.xyz - p0);
                    float crLen = length(cr);
                    if (crLen <= 1.0) continue;
                    vec3 nW = cr / crLen;
                    if (nW.z < 0.0) nW = -nW;
                    float wFacing = dot(nW, WORLD_UP);
                    if (wFacing <= 0.32 || wFacing >= 0.94 || nW.z <= 0.025 || ((!hasSpriteLayer || sp.a > 0.004) && abs(nW.x) <= 0.12)) continue;
                    vec4 qT = positionAt(pT);
                    if (qT.w >= 0.25 || abs(qT.z - p0.z) >= 130.0 || abs(dot(qT.xyz - p0, nW)) >= planeTol) continue;
                    vec2 pML = clamp(floor(pixel + dir * (0.5 * rP) + perp * (0.5 * wP)) + 0.5, vec2(0.5), maxPx);
                    vec4 qML = positionAt(pML);
                    if (qML.w >= 0.25 || abs(qML.z - p0.z) >= 75.0 || abs(dot(qML.xyz - p0, nW)) >= planeTol) continue;
                    vec2 pMR = clamp(floor(pixel + dir * (0.5 * rP) - perp * (0.5 * wP)) + 0.5, vec2(0.5), maxPx);
                    vec4 qMR = positionAt(pMR);
                    if (qMR.w >= 0.25 || abs(qMR.z - p0.z) >= 75.0 || abs(dot(qMR.xyz - p0, nW)) >= planeTol) continue;
                    roofWedges = 1;
                    bestRoofFacing = wFacing;
                    break;
                }
                if (roofWedges == 0) {
                    float shift = max(2.0, 5.0 * ambient.view.z);
                    for (int i = 0; i < 12; i++) {
                        vec2 dir = ROOF_DIRS[i];
                        vec2 perp = vec2(-dir.y, dir.x);
                        vec2 pB = clamp(floor(pixel + dir * shift) + 0.5, vec2(0.5), maxPx);
                        if (length(pB - pixel) < 1.0) continue;
                        vec4 qB = positionAt(pB);
                        if (qB.w >= 0.25 || abs(qB.z - p0.z) >= 60.0) continue;
                        vec2 pT = clamp(floor(pB + dir * rP)             + 0.5, vec2(0.5), maxPx);
                        vec2 pL = clamp(floor(pB + dir * rP + perp * wP) + 0.5, vec2(0.5), maxPx);
                        vec2 pR = clamp(floor(pB + dir * rP - perp * wP) + 0.5, vec2(0.5), maxPx);
                        if (length(pT - pB) < 0.65 * rP || length(pL - pR) < 0.75 * wP) continue;
                        vec4 qL = positionAt(pL);
                        if (qL.w >= 0.25 || abs(qL.z - qB.z) >= 130.0) continue;
                        vec4 qR = positionAt(pR);
                        if (qR.w >= 0.25 || abs(qR.z - qB.z) >= 130.0 || abs(qL.z - qR.z) >= 45.0) continue;
                        vec3 cr = cross(qL.xyz - qB.xyz, qR.xyz - qB.xyz);
                        float crLen = length(cr);
                        if (crLen <= 1.0) continue;
                        vec3 nW = cr / crLen;
                        if (nW.z < 0.0) nW = -nW;
                        float wFacing = dot(nW, WORLD_UP);
                        if (wFacing <= 0.32 || wFacing >= 0.94 || nW.z <= 0.025 || ((!hasSpriteLayer || sp.a > 0.004) && abs(nW.x) <= 0.12)) continue;
                        if (abs(dot(p0 - qB.xyz, nW)) >= planeTol * 2.2) continue;
                        vec4 qT = positionAt(pT);
                        if (qT.w >= 0.25 || abs(qT.z - qB.z) >= 130.0 || abs(dot(qT.xyz - qB.xyz, nW)) >= planeTol) continue;
                        vec2 pML = clamp(floor(pB + dir * (0.5 * rP) + perp * (0.5 * wP)) + 0.5, vec2(0.5), maxPx);
                        vec4 qML = positionAt(pML);
                        if (qML.w >= 0.25 || abs(qML.z - qB.z) >= 75.0 || abs(dot(qML.xyz - qB.xyz, nW)) >= planeTol) continue;
                        vec2 pMR = clamp(floor(pB + dir * (0.5 * rP) - perp * (0.5 * wP)) + 0.5, vec2(0.5), maxPx);
                        vec4 qMR = positionAt(pMR);
                        if (qMR.w >= 0.25 || abs(qMR.z - qB.z) >= 75.0 || abs(dot(qMR.xyz - qB.xyz, nW)) >= planeTol) continue;
                        roofWedges = 1;
                        bestRoofFacing = wFacing;
                        break;
                    }
                }
                if (roofWedges == 0 && facing >= 0.91) {
                    float rF = max(6.0, 22.0 * ambient.view.z);
                    float wF = max(3.0, 10.0 * ambient.view.z);
                    for (int i = 0; i < 8; i++) {
                        vec2 dir = ROOF_DIRS[i];
                        vec2 perp = vec2(-dir.y, dir.x);
                        vec2 pML = pixel + dir * (0.5 * rF) + perp * (0.5 * wF);
                        vec2 pMR = pixel + dir * (0.5 * rF) - perp * (0.5 * wF);
                        vec2 pT  = pixel + dir * rF;
                        vec2 pL  = pixel + dir * rF + perp * wF;
                        vec2 pR  = pixel + dir * rF - perp * wF;
                        if (any(lessThan(pML, vec2(0.5))) || any(greaterThan(pML, maxPx)) ||
                            any(lessThan(pMR, vec2(0.5))) || any(greaterThan(pMR, maxPx)) ||
                            any(lessThan(pT,  vec2(0.5))) || any(greaterThan(pT,  maxPx)) ||
                            any(lessThan(pL,  vec2(0.5))) || any(greaterThan(pL,  maxPx)) ||
                            any(lessThan(pR,  vec2(0.5))) || any(greaterThan(pR,  maxPx))) continue;
                        vec4 qL = positionAt(pL);
                        if (qL.w >= 0.25 || abs(qL.z - p0.z) >= 48.0) continue;
                        vec4 qR = positionAt(pR);
                        if (qR.w >= 0.25 || abs(qR.z - p0.z) >= 48.0 || abs(qL.z - qR.z) >= 20.0) continue;
                        vec3 cr = cross(qL.xyz - p0, qR.xyz - p0);
                        float crLen = length(cr);
                        if (crLen <= 1.0) continue;
                        vec3 nW = cr / crLen;
                        if (nW.z < 0.0) nW = -nW;
                        float wFacing = dot(nW, WORLD_UP);
                        if (wFacing < 0.92 || nW.z <= 0.35) continue;
                        vec4 qT = positionAt(pT);
                        if (qT.w >= 0.25 || abs(qT.z - p0.z) >= 48.0 || abs(dot(qT.xyz - p0, nW)) / nW.z >= 0.80) continue;
                        vec4 qML = positionAt(pML);
                        if (qML.w >= 0.25 || abs(qML.z - p0.z) >= 28.0 || abs(dot(qML.xyz - p0, nW)) / nW.z >= 0.80) continue;
                        vec4 qMR = positionAt(pMR);
                        if (qMR.w >= 0.25 || abs(qMR.z - p0.z) >= 28.0 || abs(dot(qMR.xyz - p0, nW)) / nW.z >= 0.80) continue;
                        roofWedges = 1;
                        bestRoofFacing = wFacing;
                        break;
                    }
                }
            }
            bool onRoof = !ground && mapped && (relZ > STORY_HEIGHT + 0.08) && (roofWedges >= 1);
            poolWater = (!ground && mapped && !onRoof && abs(relZ) < 0.22 && facing > 0.82)
                ? smoothstep(0.14, 0.26, workSrc.b)
                  * smoothstep(1.55, 2.15, workSrc.b / max(workSrc.r, 0.015))
                  * smoothstep(1.25, 1.75, workSrc.g / max(workSrc.r, 0.015))
                : 0.0;
            float settle = 1.0;
            float organic = 0.0;
            float pillowField = 0.0;
            float selfFol = foliageOf(workSrc);
            float isFoliage = selfFol;
            vec2 capLot = lot;
            float capCrust = hereCrust;
            float capLying = lying;
            float rimGuard = 1.0;
            float ledgeShade = 0.0;
            float snowGrow = clamp(amount / 1.15, 0.0, 1.0);
            if (!ground) {
                if (onRoof) {
                    float roofSlope = max(facing, bestRoofFacing);
                    settle = smoothstep(0.20, 0.48, roofSlope);
                    float pitchHold = smoothstep(0.24, 0.78, roofSlope);
                    float eaveBase = max(1.0, floor((relZ + 0.15 * STORY_HEIGHT) / STORY_HEIGHT)) * STORY_HEIGHT;
                    float upSlope = clamp((relZ - eaveBase) / max(0.85 * STORY_HEIGHT, 0.5), 0.0, 1.0);
                    const vec2 rwDir = vec2(0.9284767, 0.3713907);
                    const vec2 rwPerp = vec2(-0.3713907, 0.9284767);
                    float roofRibbon = valueNoise(vec2(dot(lot, rwDir) * 0.09, dot(lot, rwPerp) * 0.24) + vec2(6.3, 2.9));
                    float tileRidge = smoothstep(0.05, 0.22, workLum);
                    float eaveLead = (0.15 * (1.0 - upSlope) + (roofRibbon - 0.5) * 0.14)
                                   * smoothstep(0.0, 0.10, amount) * (1.0 - 0.65 * smoothstep(0.50, 0.95, amount));
                    float roofAmt = max(0.0, amount * (0.86 + 0.22 * pitchHold) + eaveLead);
                    float roofDust = smoothstep(0.02, 0.30, roofAmt)
                                   * (1.0 - 0.42 * tileRidge * (1.0 - smoothstep(0.22, 0.60, roofAmt)));
                    float roofBlanket = smoothstep(0.22, 0.68, roofAmt - 0.10 * tileRidge);
                    capLying = clamp(mix(0.42 * roofDust, 1.0, roofBlanket), 0.0, 1.0);
                } else if (amount <= 0.001) {
                    isFoliage = 0.0;
                    settle = 0.0;
                } else {
                    bool blossomCand = (selfFol < 0.15) && (workLum > 0.08) && (workSrc.b > 0.08) && (workSrc.b > 0.68 * workSrc.g);
                    bool darkCreviceCand = (selfFol < 0.15) && (workLum < 0.025) && (workSrc.g > 1.20 * max(workSrc.r, workSrc.b));
                    if (smoothVertWall && selfFol <= 0.08 && !blossomCand && !darkCreviceCand) {
                        isFoliage = 0.0;
                        settle = 0.0;
                    } else {
                        const vec3 RING_TAPS[14] = vec3[14](
                            vec3(-3.5, -2.5, 1.0), vec3( 3.5, -2.5, 1.0),
                            vec3(-3.5,  2.5, 1.0), vec3( 3.5,  2.5, 1.0),
                            vec3( 0.0, -6.5, 1.3), vec3( 0.0,  6.5, 1.3),
                            vec3(-6.5,  0.0, 1.0), vec3( 6.5,  0.0, 1.0),
                            vec3(-9.5, -6.5, 0.8), vec3( 9.5, -6.5, 0.8),
                            vec3(-9.5,  6.5, 0.8), vec3( 9.5,  6.5, 0.8),
                            vec3( 0.0,-12.5, 0.75), vec3(0.0, 12.5, 0.75)
                        );
                        const vec3 UP_TAPS[9] = vec3[9](
                            vec3( 0.0,  -4.5, 0.16), vec3(-3.5,  -5.5, 0.12), vec3( 3.5,  -5.5, 0.12),
                            vec3( 0.0,  -9.5, 0.18), vec3(-5.5, -10.5, 0.11), vec3( 5.5, -10.5, 0.11),
                            vec3( 0.0, -15.5, 0.10), vec3(-4.5, -15.5, 0.05), vec3( 4.5, -15.5, 0.05)
                        );
                        vec3 p = centre.xyz;
                        float sc = max(ambient.view.z, 0.25);
                        float wSum = 0.35;
                        float folW = 0.35 * smoothstep(0.05, 0.25, selfFol);
                        float mxSum = 0.0, mySum = 0.0, mzSum = 0.35 * p.z;
                        float greenNbr = selfFol, greenW = 1.0;
                        float rawFolNbr = selfFol, rawFolW = 1.0;
                        float tightGreen = 0.0, tightW = 0.0;
                        vec4 tapData[14];
                        for (int i = 0; i < 14; i++) {
                            vec2 qPx = floor(clamp(pixel + RING_TAPS[i].xy * sc, vec2(0.0), maxIdx)) + 0.5;
                            vec4 q = positionAt(qPx);
                            if (q.w < 0.25) {
                                vec2 dxy = q.xy - p.xy;
                                float dist = length(dxy);
                                vec3 qCol = unlitOutdoor(texelFetch(source, ivec2(qPx), 0).rgb);
                                float qFol = foliageOf(qCol);
                                float qBlos = smoothstep(0.08, 0.16, qCol.b) * smoothstep(0.68, 0.92, qCol.b / max(qCol.g, 0.02));
                                float qPlant = max(qFol, 0.60 * qBlos);
                                float fw = RING_TAPS[i].z * (1.0 - smoothstep(12.0, 22.0, abs(q.z - p.z)));
                                rawFolNbr += qFol * fw;
                                rawFolW += fw;
                                if (i < 4) {
                                    float tw = RING_TAPS[i].z * (1.0 - smoothstep(10.0, 18.0, abs(q.z - p.z)));
                                    tightGreen += qFol * tw;
                                    tightW += tw;
                                }
                                float dw;
                                if (selfFol >= 0.15) {
                                    dw = (1.0 - smoothstep(20.0, 42.0, abs(q.z - p.z))) * smoothstep(0.06, 0.30, qPlant);
                                } else if (blossomCand || darkCreviceCand) {
                                    dw = (1.0 - smoothstep(14.0, 28.0, abs(q.z - p.z))) * smoothstep(0.06, 0.30, qPlant);
                                } else {
                                    dw = qFol > 0.35 ? 0.0 : (1.0 - smoothstep(1.8 * dist + 3.0, 2.2 * dist + 6.0, abs(q.z - p.z)));
                                    if (dw > 1e-4) {
                                        vec2 mPx = floor(clamp(0.5 * (pixel + qPx), vec2(0.0), maxIdx)) + 0.5;
                                        vec4 qm = positionAt(mPx);
                                        if (qm.w >= 0.25 || abs(qm.z - 0.5 * (p.z + q.z)) >= 1.8 * (0.5 * dist) + 5.0 || foliageOf(unlitOutdoor(texelFetch(source, ivec2(mPx), 0).rgb)) > 0.35) {
                                            dw = 0.0;
                                        }
                                    }
                                }
                                float wt = RING_TAPS[i].z * dw;
                                if (wt > 1e-4) {
                                    wSum += wt;
                                    folW += wt * smoothstep(0.10, 0.45, qPlant);
                                    mxSum += wt * dxy.x;
                                    mySum += wt * dxy.y;
                                    mzSum += wt * q.z;
                                    greenNbr += qFol * wt;
                                    greenW += wt;
                                    tapData[i] = vec4(dxy.x, dxy.y, q.z, wt);
                                } else {
                                    tapData[i] = vec4(0.0);
                                }
                            } else {
                                tapData[i] = vec4(0.0);
                            }
                        }
                        float mx = mxSum / wSum;
                        float my = mySum / wSum;
                        float zSmooth = mzSum / wSum;
                        float sxx = 0.35 * mx * mx;
                        float syy = 0.35 * my * my;
                        float sxy = 0.35 * mx * my;
                        float sxz = -0.35 * mx * (p.z - zSmooth);
                        float syz = -0.35 * my * (p.z - zSmooth);
                        for (int i = 0; i < 14; i++) {
                            float wt = tapData[i].w;
                            if (wt > 0.0) {
                                float dx = tapData[i].x - mx;
                                float dy = tapData[i].y - my;
                                float dz = tapData[i].z - zSmooth;
                                sxx += wt * dx * dx;
                                syy += wt * dy * dy;
                                sxy += wt * dx * dy;
                                sxz += wt * dx * dz;
                                syz += wt * dy * dz;
                            }
                        }
                        float det = sxx * syy - sxy * sxy;
                        float gx_m = 0.0, gy_m = 0.0;
                        float facMacro = 0.0;
                        float planeErr = 0.0;
                        if (det > 32.0) {
                            gx_m = (syy * sxz - sxy * syz) / det;
                            gy_m = (sxx * syz - sxy * sxz) / det;
                            vec3 nm = normalize(vec3(-gx_m, -gy_m, 1.0));
                            facMacro = clamp(dot(nm, WORLD_UP), 0.0, 1.0);
                            float errSum = 0.0, errW = 0.0;
                            for (int i = 0; i < 14; i++) {
                                float wt = tapData[i].w;
                                if (wt > 0.0) {
                                    float pred = zSmooth + gx_m * (tapData[i].x - mx) + gy_m * (tapData[i].y - my);
                                    errSum += wt * abs(tapData[i].z - pred);
                                    errW += wt;
                                }
                            }
                            planeErr = errW > 1e-4 ? errSum / errW : 0.0;
                        }
                        float greenLocal = greenNbr / max(greenW, 1e-4);
                        float tg = tightW > 1e-4 ? tightGreen / tightW : 0.0;
                        float selfFoliage = smoothstep(0.08, 0.28, selfFol);
                        float blossom = smoothstep(0.08, 0.18, workLum)
                                      * smoothstep(0.08, 0.16, workSrc.b)
                                      * smoothstep(0.68, 0.92, workSrc.b / max(workSrc.g, 0.02))
                                      * smoothstep(0.50, 0.80, tg);
                        float darkCrevice = darkCreviceCand ? smoothstep(0.58, 0.82, tg) * smoothstep(2.6, 3.6, tightW) : 0.0;
                        isFoliage = max(selfFoliage, max(blossom, darkCrevice));
                        organic = isFoliage * smoothstep(0.24, 0.48, greenLocal) * smoothstep(0.95, 1.85, planeErr);

                        float planarFactor = det > 32.0 ? smoothstep(1.30, 0.45, planeErr) : 0.0;
                        float solidSupport = smoothstep(2.2, 4.6, wSum) * smoothstep(28.0, 96.0, det);
                        float nearFolFrac = rawFolNbr / max(rawFolW, 1e-4);
                        float notBushRim = mix(1.0, 1.0 - smoothstep(0.14, 0.36, nearFolFrac) * (1.0 - isFoliage), smoothstep(0.05, 0.18, relZ));
                        rimGuard = mix(1.0, notBushRim, smoothstep(0.95, 1.85, planeErr));
                        float solidFacing = max(mix(facing, facMacro, 0.65 * planarFactor), facMacro * planarFactor);
                        bool needUpTaps = organic > 1e-4 || (solidFacing > 0.54 - 0.12 * snowGrow && solidSupport > 1e-4 && notBushRim > 1e-4);
                        float topClear = 0.0, overhang = 0.0;
                        if (needUpTaps) {
                            for (int i = 0; i < 9; i++) {
                                vec2 qPx = floor(clamp(pixel + UP_TAPS[i].xy * sc, vec2(0.0), maxIdx)) + 0.5;
                                vec4 q = positionAt(qPx);
                                float distY = max(p.y - q.y, 1.0);
                                float openW = max(step(0.25, q.w), smoothstep(18.0, 36.0, zSmooth - q.z));
                                float slopeOpen = smoothstep(-0.22, 0.52, (zSmooth - q.z) / distY);
                                float overT = (1.0 - openW) * smoothstep(0.16, 0.85, (q.z - zSmooth) / distY);
                                float wt = UP_TAPS[i].z;
                                topClear += (openW + (1.0 - openW) * slopeOpen) * wt;
                                overhang += overT * wt;
                            }
                        }
                        float settleSolid = smoothstep(0.54 - 0.12 * snowGrow, 0.84 - 0.14 * snowGrow, solidFacing) * solidSupport * notBushRim * (1.0 - smoothstep(0.28, 0.55, overhang));
                        float settleFoliage = 0.0;
                        if (organic > 1e-4) {
                            vec3 hereSm = lotPoint(centre.xy, zSmooth / DEPTH_UNIT, false, ambient.frame.xy);
                            vec2 lotSm = lotSource(hereSm.xy);
                            float edgeSupport = smoothstep(1.6, 5.2, folW);
                            float leafSoft = smoothstep(0.015, 0.13, workLum);
                            float pillowNoise = valueNoise(lotSm * 1.4 + vec2(hereSm.z * 1.1, -hereSm.z * 0.9));
                            float dome = facMacro * 0.46 + topClear * 0.54;
                            pillowField = dome * (1.0 - smoothstep(0.20, 0.58, overhang)) + (pillowNoise - 0.5) * 0.08 + (leafSoft - 0.45) * 0.05;
                            float folAmt = max(0.0, amount * (1.0 - 0.30 * covered));
                            float folGrow = clamp(folAmt / 1.15, 0.0, 1.0);
                            settleFoliage = smoothstep(0.54 - 0.24 * folGrow, 0.86 - 0.22 * folGrow, pillowField) * edgeSupport;
                            if (organic > 0.01) {
                                capLot = mix(lot, lotSm, organic);
                                capCrust = snowCrust(capLot);
                                float folDust = smoothstep(0.015, 0.28, folAmt);
                                float folBlanket = smoothstep(0.20, 0.68, folAmt);
                                float folLying = clamp(mix(0.46 * folDust, 1.0, folBlanket), 0.0, 1.0);
                                capLying = mix(lying, folLying, organic);
                            }
                        }
                        settle = mix(settleSolid, settleFoliage, organic) * (1.0 - poolWater);
                    }
                }
            }
            if (!ground && mapped && !onRoof && amount > 0.001 && relZ > 0.08 && organic < 0.5) {
                float ledge = (2.0 * min(amount, 1.0) + 2.6 * deep) * (0.75 + 0.5 * valueNoise(lot * 5.0));
                for (int i = 1; i <= 4; i++) {
                    float rise = 0.25 * float(i) * ledge * max(ambient.view.z, 0.25);
                    vec4 q = positionAt(floor(clamp(pixel - vec2(0.0, rise), vec2(0.0), ambient.extent.xy - 1.0)) + 0.5);
                    if (q.w >= 0.25 || centre.z - q.z > 14.0) {
                        float ledgeSnow = (1.0 - 0.10 * float(i - 1)) * rimGuard * (1.0 - 2.0 * organic) * (1.0 - poolWater);
                        ledgeShade = (0.16 + 0.16 * float(i)) * smoothstep(0.0, 0.5, ledgeSnow - settle);
                        settle = max(settle, ledgeSnow);
                        break;
                    }
                }
            }
            float wallBlock = 0.0;
            if (!ground && mapped && !onRoof && settle > 1e-4) {
                int storiesN = indoorStories();
                float solidWallR = mix(0.12, 0.48, smoothstep(0.06, 0.22, relZ));
                float wallR = isFoliage > 0.25 ? 0.11 : solidWallR;
                wallBlock = nearIndoorWall(here.xy, here.z, wallR);
                int maxCheckRow = min(storiesN - 1, max(1, int(floor(max(0.0, relZ + 0.15) / STORY_HEIGHT))));
                for (int r = 0; r <= maxCheckRow && wallBlock < 0.25; r++) {
                    float zr = roofBase + float(r) * STORY_HEIGHT + 0.1;
                    wallBlock = max(wallBlock, nearIndoorWall(here.xy, zr, wallR));
                    if (isFoliage < 0.25 && relZ > float(r + 1) * STORY_HEIGHT - 0.15) {
                        vec2 wallXY = here.xy - vec2(1.25 * max(0.0, relZ - float(r + 1) * STORY_HEIGHT));
                        wallBlock = max(wallBlock, max(indoors(vec3(wallXY, zr)), nearIndoorWall(wallXY, zr, 0.52)));
                    }
                }
            }
            settle *= 1.0 - smoothstep(0.02, 0.25, wallBlock);
            float capAlpha = onRoof ? mix(0.88, 0.94, smoothstep(0.50, 1.05, amount)) : mix(0.88, 0.94, organic);
            float cover = ground ? capLying * winterOutdoor : clamp(capLying * settle * winterOutdoor * capAlpha, 0.0, 1.0);
            if (cover > 1e-4) {
                float swell = valueNoise(capLot * 0.26 + 9.0);
                float capShade = (1.0 - capCrust) * mix(0.09, 0.04, deep) + (1.0 - smoothstep(0.2, 0.8, swell)) * 0.09;
                vec3 snow = mix(SNOW, SNOW_SHADE, min(clamp(capShade, 0.0, 0.30) + ledgeShade, 1.0));
                float objUnder = ground ? workLum : max(workLum, 0.16);
                snow *= 1.0 + 0.28 * (1.0 - 0.7 * deep) * (objUnder - 0.22);
                if (!ground && !onRoof && organic > 0.01) {
                    float pillowTop = smoothstep(0.42, 0.82, pillowField);
                    float orgShade = clamp((1.0 - pillowTop) * 0.48 + (1.0 - capCrust) * 0.06, 0.0, 0.52);
                    vec3 snowOrg = mix(SNOW, SNOW_SHADE, orgShade) * (0.96 + 0.08 * smoothstep(0.015, 0.13, workLum));
                    snow = mix(snow, snowOrg, organic);
                }
                float daySun = max(0.0, 1.0 - ambient.weather.w);
                float glint = smoothstep(0.68, 0.94, valueNoise(capLot * 24.0) * valueNoise(capLot * 41.0 + 31.7)) * daySun;
                snow += vec3(0.020, 0.024, 0.034) * glint * winterOutdoor;
                result = mixPerceptual(dull, snow, cover);
            } else {
                result = dull;
            }
            if (poolWater > 0.01) {
                float coolT = smoothstep(0.0, 0.40, amount) * winterOutdoor;
                vec3 coldPool = mix(workSrc, recolor(workSrc, vec3(0.20, 0.38, 0.54)), 0.34 * coolT);
                vec4 sf0Pool, sf1Pool;
                sampleSnowFields(here.xy, sfSize, false, sf0Pool, sf1Pool);
                float rimBank = sf0Pool.g;
                float iceFreeze = smoothstep(0.32 - 0.10 * rimBank, 1.05 - 0.15 * rimBank, amount * (1.0 - 0.25 * covered)) * winterOutdoor;
                vec3 iceCol = mix(SNOW_SHADE, SNOW, 0.55 + 0.25 * capCrust) * clamp(0.72 + 0.55 * workLum, 0.68, 1.05);
                vec3 icedPool = mix(coldPool, iceCol, iceFreeze * (0.42 + 0.26 * rimBank));
                result = mix(result, icedPool, poolWater);
            }
            if (!ground && hasPartialSprite) {
                vec3 B_win = spriteB;
                if (mapped && texelFetch(groundMap, ip, 0).r < 1.0
                    && (greenOf(spriteB) > 0.05 || (vacLot > 0.5 && spriteB.b > spriteB.r))) {
                    float gKey = (0.62 - texelFetch(groundMap, ip, 0).r) / 0.003 + ambient.view.w;
                    vec3 hereG = lotPoint(centre.xy, gKey, true, ambient.frame.xy);
                    float gWinOut = min(1.0 - indoors(hereG), surfaceSkyExposure(hereG));
                    if (gWinOut > 0.0) {
                        vec2 gLot = lotSource(hereG.xy);
                        float gOver = smoothstep(0.3, 0.9, topAt(hereG.xy) - hereG.z);
                        float gVacSnow, gEarth, gWear, gGrn, gLum, gWTile;
                        evalGroundTerms(spriteB, hereG.xy, 1.0, vacLot, sfSize, gVacSnow, gEarth, gWear, gGrn, gLum, gWTile);
                        vec3 gDull = winterDullColor(spriteB, hereG, gLot, gLum, gGrn, snowCrust(gLot), gVacSnow, gOver, true, amount, gWTile);
                        float gEdge, gHitT, gHitS;
                        vec3 gMarch = marchSnowDrift(spriteB, gDull, gLum, hereG, hereG.z, 0.0, amount, deep, gEarth, gWear, gVacSnow, true, sfSize, gEdge, gHitT, gHitS);
                        B_win = mix(spriteB, gMarch, gWinOut);
                    }
                }
                result = sp.a * result + (1.0 - sp.a) * B_win;
            }
            if (!ground) {
                if (!hasClampedBaseG) {
                    clampedBaseG = terrainBaseAt(here.xy, terrainBaseClamped(here.xy, ambient.contact.w));
                    hasClampedBaseG = true;
                }
                float h0Cap = mapped ? max(0.0, here.z - clampedBaseG) : 1.0;
                float roofW = (onRoof && workGreen < 0.35 && cover > 0.05) ? cover : 0.0;
                lift = vec4(isFoliage, h0Cap, -max(cover, 0.001), roofW);
            }
        } else {
            result = dull;
        }
        if (mapped && !sim && poolWater < 0.5) {
            float base = here.z;
            if (!ground) {
                if (!hasClampedBaseG) {
                    float terrain = groundAt(pixel);
                    float fallbackBase = terrain > -1.0e4
                        ? lotPoint(centre.xy, terrain / DEPTH_UNIT, true, ambient.frame.xy).z
                        : terrainBaseClamped(here.xy, ambient.contact.w);
                    clampedBaseG = terrainBaseAt(here.xy, fallbackBase);
                    hasClampedBaseG = true;
                }
                base = clampedBaseG;
            }
            float h0 = ground ? 0.0 : max(0.0, here.z - base);
            float mEdge, mHitT, mHitS;
            result = marchSnowDrift(workSrc, result, workLum, here, base, h0, amount, deep, earthMask, terrainWear, isVacSnowLot, ground, sfSize, mEdge, mHitT, mHitS);
            if (mEdge > 0.85 && mHitS > 0.032) {
                lift = vec4(mHitT, base + mHitS - here.z, 1.0, 0.0);
            } else if (ground && hasPartialSprite) {
                lift = vec4(1.0, 0.0, 0.0, 0.0);
            }
        } else if (!mapped && ground && hasPartialSprite && !sim) {
            lift = vec4(1.0, 0.0, 0.0, 0.0);
        }
    } else {
        if (all(lessThan(abs(result - src), vec3(1e-4)))) {
            color = orig;
            return;
        }
    }
    if (ambient.params.y < 0.01 && skyExposed > 0.001) {
        float overcastDim = 1.0 - 0.22 * clamp(ambient.clouds.x, 0.0, 1.0) - 0.10 * clamp(ambient.weather.x, 0.0, 1.0);
        result *= mix(1.0, overcastDim, skyExposed);
    }
    if (all(lessThan(abs(result - src), vec3(1e-4)))) {
        color = orig;
        return;
    }
    color = vec4(litOutdoor(result), 1.0);
}
