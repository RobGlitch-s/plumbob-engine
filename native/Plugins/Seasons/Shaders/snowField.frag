#version 450
#extension GL_GOOGLE_include_directive : require
#include "lot.glsl"

layout(set = 2, binding = 0) uniform sampler2D heightMap;
layout(set = 2, binding = 1) uniform sampler2D indoorMap;
layout(set = 2, binding = 2) uniform sampler2D overheadMap;
layout(set = 2, binding = 3) uniform sampler2D surMask;
#include "ambientUniforms.glsl"
layout(location = 0) out vec4 field0;
layout(location = 1) out vec4 field1;
#include "architecture.glsl"
#include "seasonCommon.glsl"

int indoorBandH(ivec2 size) {
    if (size.x <= 1) return max(1, size.y / 10);
    int orient = int(ambient.clouds.z + 0.5);
    int hTiles = (orient & 1) == 0 ? int(ambient.drift.w + 0.5) : int(ambient.drift.z + 0.5);
    int margin = int(ambient.frame.w + 0.5);
    return hTiles > 0 ? hTiles + 2 * margin : size.x;
}

int maskCatFast(ivec2 at, int cat, int row, ivec2 size, int bandH, int stories) {
    if (row < 0 || row >= stories || at.x < 0 || at.y < 0 || at.x >= size.x || at.y >= bandH) return 0;
    int band = cat * stories + row;
    if (band < 0 || (band + 1) * bandH > size.y) return 0;
    return int(texelFetch(indoorMap, ivec2(at.x, at.y + band * bandH), 0).r * 255.0 + 0.5);
}

int maskCatAt(ivec2 at, int cat, int row) {
    ivec2 size = textureSize(indoorMap, 0);
    int bandH = indoorBandH(size);
    int stories = max(1, size.y / max(1, 5 * bandH));
    return maskCatFast(at, cat, row, size, bandH, stories);
}

float indoors(vec3 lot) {
    ivec2 mSize = textureSize(indoorMap, 0);
    int bandH = indoorBandH(mSize);
    int stories = max(1, mSize.y / max(1, 5 * bandH));
    vec2 cell = lot.xy + ambient.frame.w - 0.5;
    ivec2 base = ivec2(floor(cell));
    vec2 f = clamp((fract(cell) - 0.5) / 0.2 + 0.5, 0.0, 1.0);
    float sum = 0.0;
    for (int i = 0; i < 4; i++) {
        float weight = ((i & 1) == 1 ? f.x : 1.0 - f.x) * ((i >> 1) == 1 ? f.y : 1.0 - f.y);
        ivec2 at = base + ivec2(i & 1, i >> 1);
        int baseCode = maskCatFast(at, 1, 0, mSize, bandH, stories);
        if (baseCode == 0) continue;
        float ground = ambient.contact.w + float(baseCode - 1) / 8.0;
        if (lot.z > ground + float(stories) * STORY_HEIGHT - 0.1) continue;
        int row = clamp(int(floor((lot.z - ground + 0.0999) / STORY_HEIGHT)), 0, stories - 1);
        if (maskCatFast(at, 0, row, mSize, bandH, stories) < 2) continue;
        int part = maskCatFast(at, 2, row, mSize, bandH, stories) & 7;
        if (part == 0) { sum += weight; continue; }
        vec2 toward = part == 1 ? vec2(1.0, -1.0) : part == 2 ? vec2(-1.0, 1.0) : part == 3 ? vec2(-1.0) : vec2(1.0);
        sum += weight * smoothstep(-0.06, 0.06, dot(lot.xy + ambient.frame.w - vec2(at) - 0.5, toward));
    }
    return sum;
}

float valueNoise(vec2 q) {
    vec2 i = floor(q), f = fract(q);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash12(i), hash12(i + vec2(1, 0)), f.x), mix(hash12(i + vec2(0, 1)), hash12(i + vec2(1, 1)), f.x), f.y);
}

vec2 lotSource(vec2 camera) {
    vec2 size = ambient.drift.zw;
    int orientation = int(ambient.clouds.z + 0.5);
    return orientation == 1 ? vec2(camera.y, size.y - camera.x)
         : orientation == 2 ? size - camera
         : orientation == 3 ? vec2(size.x - camera.y, camera.x) : camera;
}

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

void sampleSurroundingsMask(vec2 srcPt, out float outPaved, out float outWater, out float outCement) {
    outPaved = 0.0;
    outWater = 0.0;
    outCement = 0.0;
    ivec2 sSize = textureSize(surMask, 0);
    float surMargin = ambient.seasonExtra2.w;
    if (sSize.x <= 4 || surMargin <= 0.5) return;
    vec2 cell = srcPt + surMargin - 0.5;
    ivec2 base = ivec2(floor(cell));
    vec2 fracCell = fract(cell);
    vec2 fp = fracCell;
    vec2 fc = clamp((fracCell - 0.5) / 0.40 + 0.5, 0.0, 1.0);
    float pSum = 0.0;
    float cSum = 0.0;
    float wSum = 0.0;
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
    outPaved = smoothstep(0.50, 0.95, pSum);
    outCement = cSum;
    outWater = wSum;
}

float pavedAt(vec2 q, bool hasSur, float surPaved) {
    vec2 sourcePoint = lotSource(q);
    bool scenery = any(lessThan(sourcePoint, vec2(1.0))) || any(greaterThan(sourcePoint, ambient.drift.zw - 1.0));
    if (scenery && hasSur) return surPaved;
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
    vec2 f = fract(cell);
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
    return smoothstep(0.50, 0.95, sum);
}

float cementAt(vec2 q, bool hasSur, float surCement) {
    vec2 sourcePoint = lotSource(q);
    if (any(lessThan(sourcePoint, vec2(1.0))) || any(greaterThan(sourcePoint, ambient.drift.zw - 1.0))) {
        return hasSur ? surCement : 0.0;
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

float waterAt(vec2 q, bool hasSur, float surWater) {
    vec2 sourcePoint = lotSource(q);
    if ((any(lessThan(sourcePoint, vec2(1.0))) || any(greaterThan(sourcePoint, ambient.drift.zw - 1.0))) && hasSur) {
        return surWater;
    }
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

float wallBank(vec2 q, float base) {
    float nearCheck = max(
        max(max(topAt(q + vec2(0.68, 0.0)), topAt(q - vec2(0.68, 0.0))),
            max(topAt(q + vec2(0.0, 0.68)), topAt(q - vec2(0.0, 0.68)))),
        max(max(topAt(q + vec2(0.48, 0.48)), topAt(q - vec2(0.48, 0.48))),
            max(topAt(q + vec2(0.48, -0.48)), topAt(q - vec2(0.48, -0.48)))));
    if (nearCheck <= base + 0.25) return 0.0;
    const vec2 DIRS8[8] = vec2[8](
        vec2(1.0, 0.0), vec2(0.70710678, 0.70710678),
        vec2(0.0, 1.0), vec2(-0.70710678, 0.70710678),
        vec2(-1.0, 0.0), vec2(-0.70710678, -0.70710678),
        vec2(0.0, -1.0), vec2(0.70710678, -0.70710678));
    float r1 = 0.0, r2 = 0.0, r3 = 0.0;
    for (int i = 0; i < 8; i++) {
        vec2 d = DIRS8[i];
        r1 += smoothstep(0.35, 1.35, topAt(q + d * 0.18) - base);
        r2 += smoothstep(0.35, 1.35, topAt(q + d * 0.36) - base);
        r3 += smoothstep(0.35, 1.35, topAt(q + d * 0.54) - base);
    }
    return clamp((r1 * 0.50 + r2 * 0.35 + r3 * 0.15) / 8.0, 0.0, 1.0);
}

void main() {
    vec2 q = gl_FragCoord.xy / SNOW_FIELD_TEXELS - SNOW_FIELD_MARGIN;
    float base = terrainBaseClamped(q, ambient.contact.w);
    vec3 p3 = vec3(q, base + 0.1);
    float inRoom = indoors(p3);
    float roomOut = 1.0 - smoothstep(0.32, 0.48, inRoom);

    float bank = wallBank(q, base);
    float overhead = smoothstep(1.1, 2.5, max(0.0, topAt(q) - base));
    overhead += smoothstep(1.1, 2.5, max(0.0, topAt(q + vec2(0.28, 0.0)) - base));
    overhead += smoothstep(1.1, 2.5, max(0.0, topAt(q - vec2(0.28, 0.0)) - base));
    overhead += smoothstep(1.1, 2.5, max(0.0, topAt(q + vec2(0.0, 0.28)) - base));
    overhead += smoothstep(1.1, 2.5, max(0.0, topAt(q - vec2(0.0, 0.28)) - base));
    overhead *= 0.2;

    vec2 l = lotSource(q);
    bool hasSur = textureSize(surMask, 0).x > 4 && ambient.seasonExtra2.w > 0.5;
    float surPaved = 0.0, surWater = 0.0, surCement = 0.0;
    sampleSurroundingsMask(l, surPaved, surWater, surCement);
    float paved = pavedAt(q, hasSur, surPaved);
    float water = waterAt(q, hasSur, surWater);
    float cement = cementAt(q, hasSur, surCement);
    const vec2 wDir = vec2(0.9284767, 0.3713907);
    const vec2 wPerp = vec2(-0.3713907, 0.9284767);
    vec2 wCoord = vec2(dot(l, wDir) * 0.085, dot(l, wPerp) * 0.22);
    float windSwell = valueNoise(wCoord + vec2(3.7, 7.1)) * 0.76 + valueNoise(l * 0.14 + 11.3) * 0.24;
    float dirt = dirtField(l);

    field0 = vec4(roomOut, bank, overhead, paved);
    field1 = vec4(water, cement, windSwell, dirt);
}
