#version 450

#extension GL_GOOGLE_include_directive : require
#include "lot.glsl"

layout(set = 2, binding = 0) uniform sampler2D sunRawMap;
layout(set = 2, binding = 1) uniform sampler2D depthMap;
layout(set = 2, binding = 2) uniform sampler2D groundMap;
layout(set = 2, binding = 3) uniform sampler2D liftMap;
layout(set = 2, binding = 4) uniform sampler2D simMaskMap;
#include "ambientUniforms.glsl"
layout(location = 0) out vec4 color;

const float DEPTH_UNIT = 27.712813;

struct SurfaceSample {
    vec3 lot;
    float z;
    float soft;
    int cls;
};

float ignFilter(vec2 pixel) {
    return fract(52.9829189 * fract(dot(pixel, vec2(0.06711056, 0.00583715))));
}

SurfaceSample surfaceSampleAt(ivec2 pixel, bool hasLift, bool hasSimMask) {
    SurfaceSample s;
    s.lot = vec3(0.0);
    s.z = -1.0e5;
    s.soft = 0.0;
    s.cls = -1;

    float depth = texelFetch(depthMap, pixel, 0).r;
    bool terrain = depth >= 1.0;
    if (terrain) depth = texelFetch(groundMap, pixel, 0).r;
    if (depth >= 1.0) return s;

    float scale = max(ambient.view.z, 0.25);
    vec2 scene = (vec2(pixel) + 0.5 - ambient.view.xy) / scale;
    float key = (0.62 - depth) / 0.003 + (terrain ? ambient.view.w : 0.0);
    vec3 surface = lotPoint(scene, key, terrain, ambient.frame.xy);
    int cls = terrain ? 1 : 0;

    if (hasLift) {
        vec4 lift = texelFetch(liftMap, pixel, 0);
        if (lift.z > 0.5) {
            surface += vec3(1.25, 1.25, 1.0) * lift.y;
            key = surface.x + surface.y + 0.8 * surface.z;
            cls = 2;
        } else if (!terrain && lift.z < -0.002) {
            s.soft = clamp(-lift.z, 0.0, 1.0);
        }
    } else if (terrain) {
        key = surface.x + surface.y + 0.8 * surface.z;
    }

    if (cls == 0 && hasSimMask) {
        s.soft = max(s.soft, texelFetch(simMaskMap, pixel, 0).r * 0.65);
    }

    s.lot = surface;
    s.z = key * DEPTH_UNIT;
    s.cls = cls;
    return s;
}

bool reconstructPlane(SurfaceSample c, SurfaceSample l, SurfaceSample r, SurfaceSample u, SurfaceSample d, float spanPx, float scale, out vec3 outN) {
    outN = vec3(0.0, 0.0, 1.0);
    float maxStep = (0.28 * spanPx) / max(scale, 0.35) + 0.08;
    bool lOk = l.cls == c.cls && length(c.lot - l.lot) < maxStep;
    bool rOk = r.cls == c.cls && length(r.lot - c.lot) < maxStep;
    bool uOk = u.cls == c.cls && length(c.lot - u.lot) < maxStep;
    bool dOk = d.cls == c.cls && length(d.lot - c.lot) < maxStep;
    if (!(lOk && rOk && uOk && dOk)) return false;

    float curvX = length((r.lot - c.lot) - (c.lot - l.lot));
    float curvY = length((d.lot - c.lot) - (c.lot - u.lot));
    if (max(curvX, curvY) > 0.055 * spanPx) return false;

    vec3 cr = cross(r.lot - l.lot, d.lot - u.lot);
    float crLen = length(cr);
    if (crLen <= 1e-6) return false;
    outN = cr / crLen;
    return true;
}

float effectiveDepthDelta(SurfaceSample here, SurfaceSample tap, bool isPlanar, vec3 nLot, vec2 deltaPx, float scale, float localTol) {
    float rawDz = abs(tap.z - here.z);
    float minSoft = min(here.soft, tap.soft);
    if (isPlanar && tap.cls == here.cls) {
        float planeDist = abs(dot(nLot, tap.lot - here.lot));
        float maxInPlane = length(deltaPx) / (13.5 * max(scale, 0.25)) + 0.12;
        float excess3D = max(0.0, length(tap.lot - here.lot) - maxInPlane);
        return (planeDist * 2.15 + excess3D * 1.85) * DEPTH_UNIT;
    }
    bool snowVsTerrain = (here.cls >= 1 && tap.cls >= 1);
    float clsPenalty = (tap.cls != here.cls && !snowVsTerrain)
        ? 1.65 * localTol * (1.0 - smoothstep(0.10, 0.55, minSoft))
        : 0.0;
    if (min(here.cls, tap.cls) == 0 && max(here.cls, tap.cls) == 2) clsPenalty = 8.0 * localTol;
    return rawDz + clsPenalty;
}

void accumPenumbra(vec4 s, float spatialW, inout vec3 minVal, inout vec3 maxVal, inout float penSum, inout float penW) {
    minVal = min(minVal, s.rgb);
    maxVal = max(maxVal, s.rgb);
    float occ = max(max(1.0 - s.x, 1.0 - s.z), s.y);
    if (occ > 0.002 && s.a > 0.001) {
        float w = occ * spatialW;
        penSum += w * s.a;
        penW += w;
    }
}

void main() {
    ivec2 ip = ivec2(gl_FragCoord.xy);
    ivec2 sunSize = textureSize(sunRawMap, 0);
    ivec2 sunLimit = max(sunSize - 1, ivec2(0));
    bool hasLift = textureSize(liftMap, 0).x > 1;
    bool hasSimMask = textureSize(simMaskMap, 0).x > 1;
    float ambScale = ambient.extent.w > 0.5 ? ambient.extent.w : 1.0;
    vec2 rawCenter = termPixel(vec2(ip), ambScale);
    if (rawCenter.x >= ambient.extent.x + ambScale || rawCenter.y >= ambient.extent.y + ambScale || ambient.sunLot.w <= 0.0 || ambient.params.z <= 0.001) {
        color = vec4(1.0, 0.0, 1.0, 1.0);
        return;
    }

    vec4 c0 = texelFetch(sunRawMap, clamp(ip, ivec2(0), sunLimit), 0);
    float scale = max(ambient.view.z, 0.25);
    float scaleInSun = scale / ambScale;
    int rInner = max(1, int(floor(2.0 * scaleInSun + 0.5)));
    int rOuter = clamp(int(ceil(7.0 * scaleInSun)), 3, 9);
    int rDiag = max(2, int(floor(float(rOuter) * 0.70710678 + 0.5)));

    vec3 minVal = c0.rgb;
    vec3 maxVal = c0.rgb;
    float penSum = 0.0;
    float penW = 0.0;
    accumPenumbra(c0, 2.5, minVal, maxVal, penSum, penW);

    const ivec2 CARD[4] = ivec2[4](ivec2(1, 0), ivec2(-1, 0), ivec2(0, 1), ivec2(0, -1));
    const ivec2 DIAG[4] = ivec2[4](ivec2(1, 1), ivec2(-1, 1), ivec2(1, -1), ivec2(-1, -1));
    for (int i = 0; i < 4; i++) {
        vec4 sIn = texelFetch(sunRawMap, clamp(ip + CARD[i] * rInner, ivec2(0), sunLimit), 0);
        accumPenumbra(sIn, 1.1, minVal, maxVal, penSum, penW);
        vec4 sOutC = texelFetch(sunRawMap, clamp(ip + CARD[i] * rOuter, ivec2(0), sunLimit), 0);
        accumPenumbra(sOutC, 0.45, minVal, maxVal, penSum, penW);
        vec4 sOutD = texelFetch(sunRawMap, clamp(ip + DIAG[i] * rDiag, ivec2(0), sunLimit), 0);
        accumPenumbra(sOutD, 0.45, minVal, maxVal, penSum, penW);
    }

    vec3 span = maxVal - minVal;
    if (max(span.x, max(span.y, span.z)) <= 0.002) {
        color = vec4(c0.rgb, 1.0);
        return;
    }

    ivec2 fullLimit = max(ivec2(ambient.extent.xy) - 1, ivec2(0));
    ivec2 fullCenter = clamp(ivec2(floor(rawCenter)), ivec2(0), fullLimit);
    SurfaceSample here = surfaceSampleAt(fullCenter, hasLift, hasSimMask);
    if (here.cls < 0) {
        color = vec4(c0.rgb, 1.0);
        return;
    }

    int stepFull = max(1, int(floor(ambScale + 0.5)));
    SurfaceSample sL = surfaceSampleAt(clamp(fullCenter + ivec2(-stepFull, 0), ivec2(0), fullLimit), hasLift, hasSimMask);
    SurfaceSample sR = surfaceSampleAt(clamp(fullCenter + ivec2( stepFull, 0), ivec2(0), fullLimit), hasLift, hasSimMask);
    SurfaceSample sU = surfaceSampleAt(clamp(fullCenter + ivec2(0, -stepFull), ivec2(0), fullLimit), hasLift, hasSimMask);
    SurfaceSample sD = surfaceSampleAt(clamp(fullCenter + ivec2(0,  stepFull), ivec2(0), fullLimit), hasLift, hasSimMask);
    vec3 nLot;
    bool isPlanar = reconstructPlane(here, sL, sR, sU, sD, float(stepFull), scale, nLot);

    float localPenumbra = penW > 1e-4 ? clamp(penSum / penW, 0.04, 1.0) : 0.22;
    float radTexels = clamp((1.45 + 6.2 * localPenumbra) * scaleInSun, 1.40, 8.8);
    float tolerance = mix(3.2, 8.5, clamp((1.5 - ambient.view.z) / 1.0, 0.0, 1.0));

    bool openTerrainPlane = isPlanar && here.cls >= 1 && here.soft < 0.02;
    if (openTerrainPlane) {
        int rFull = int(ceil((radTexels + 1.0) * ambScale));
        int rHalf = max(1, rFull / 2);
        for (int i = 0; i < 4 && openTerrainPlane; i++) {
            ivec2 pC1 = clamp(fullCenter + CARD[i] * rHalf, ivec2(0), fullLimit);
            ivec2 pC2 = clamp(fullCenter + CARD[i] * rFull, ivec2(0), fullLimit);
            ivec2 pD1 = clamp(fullCenter + DIAG[i] * rHalf, ivec2(0), fullLimit);
            ivec2 pD2 = clamp(fullCenter + DIAG[i] * rFull, ivec2(0), fullLimit);
            if (texelFetch(depthMap, pC1, 0).r < 1.0 || texelFetch(depthMap, pC2, 0).r < 1.0 ||
                texelFetch(depthMap, pD1, 0).r < 1.0 || texelFetch(depthMap, pD2, 0).r < 1.0) {
                openTerrainPlane = false;
                break;
            }
            SurfaceSample corner = surfaceSampleAt(pD2, hasLift, false);
            if (corner.cls < 1 || effectiveDepthDelta(here, corner, true, nLot, vec2(pD2 - fullCenter), scale, tolerance) > 0.32 * tolerance) {
                openTerrainPlane = false;
            }
        }
    }

    vec2 ignCoord = vec2(ip) - floor(floor(ambient.view.xy + 0.5) / ambScale) + vec2(11.0, 23.0);
    float baseAng = ignFilter(ignCoord) * 6.2831853;
    vec2 sunSizeF = vec2(max(sunSize, ivec2(1)));
    vec2 invSunSize = 1.0 / sunSizeF;
    vec2 centerSunPos = vec2(ip) + 0.5;
    vec2 uvMin = vec2(0.5) * invSunSize;
    vec2 uvMax = (sunSizeF - 0.5) * invSunSize;

    vec3 total = c0.rgb;
    float weight = 1.0;

    if (openTerrainPlane) {
        for (int k = 0; k < 20; k++) {
            float rNorm2 = (float(k) + 0.5) * (1.0 / 20.0);
            float rNorm = sqrt(rNorm2);
            float theta = baseAng + float(k) * 2.3999632;
            vec2 off = vec2(cos(theta), sin(theta)) * (rNorm * radTexels);
            vec2 uv = clamp((centerSunPos + off) * invSunSize, uvMin, uvMax);
            float w = exp(-2.10 * rNorm2);
            total += texture(sunRawMap, uv).rgb * w;
            weight += w;
        }
        color = vec4(total / weight, 1.0);
        return;
    }

    vec2 pFullCenter = vec2(fullCenter) + 0.5;
    ivec2 prevTapSun = ivec2(-99999);
    float prevExpDz = 0.0;
    vec3 prevTapRgb = vec3(0.0);
    bool prevValid = false;
    for (int k = 0; k < 20; k++) {
        float rNorm2 = (float(k) + 0.5) * (1.0 / 20.0);
        float rNorm = sqrt(rNorm2);
        float theta = baseAng + float(k) * 2.3999632;
        vec2 off = vec2(cos(theta), sin(theta)) * (rNorm * radTexels);
        ivec2 tapSun = clamp(ivec2(floor(centerSunPos + off)), ivec2(0), sunLimit);
        if (tapSun != prevTapSun) {
            prevTapSun = tapSun;
            ivec2 tapFull = clamp(ivec2(termPixel(vec2(tapSun), ambScale)), ivec2(0), fullLimit);
            SurfaceSample tap = surfaceSampleAt(tapFull, hasLift, hasSimMask);
            if (tap.cls < 0) {
                prevValid = false;
                continue;
            }
            vec2 deltaFull = (vec2(tapFull) + 0.5) - pFullCenter;
            float localTol = tolerance + 22.0 * smoothstep(0.10, 0.65, min(here.soft, tap.soft));
            float dz = effectiveDepthDelta(here, tap, isPlanar, nLot, deltaFull, scale, localTol);
            prevExpDz = exp(-dz / localTol);
            prevTapRgb = texelFetch(sunRawMap, tapSun, 0).rgb;
            prevValid = true;
        } else if (!prevValid) {
            continue;
        }
        float w = exp(-2.10 * rNorm2) * prevExpDz;
        total += prevTapRgb * w;
        weight += w;
    }

    color = vec4(total / max(weight, 1e-4), 1.0);
}
