#version 450

#extension GL_GOOGLE_include_directive : require
#include "lot.glsl"

layout(set = 2, binding = 0) uniform sampler2D ambientMap;
layout(set = 2, binding = 1) uniform sampler2D depthMap;
layout(set = 2, binding = 2) uniform sampler2D groundMap;
layout(set = 2, binding = 3) uniform sampler2D liftMap;
layout(set = 2, binding = 4) uniform sampler2D simMaskMap;
layout(set = 2, binding = 5) uniform sampler2D previousLightMap;
#include "ambientUniforms.glsl"
layout(location = 0) out vec4 color;

const float DEPTH_UNIT = 27.712813;

struct SurfaceSample {
    vec3 lot;
    float z;
    float soft;
    int cls;
};

SurfaceSample surfaceSampleAt(ivec2 pixel, bool hasLift, bool hasSimMask) {
    SurfaceSample s;
    s.lot = vec3(0.0);
    s.z = -1.0e5;
    s.soft = 0.0;
    s.cls = -1;

    float depth = texelFetch(depthMap, pixel, 0).r;
    bool terrain = depth >= 1.0;
    float scale = max(ambient.view.z, 0.25);
    vec4 lift = hasLift ? texelFetch(liftMap, pixel, 0) : vec4(0.0);
    if (terrain && lift.z <= 0.5) {
        ivec2 lim = max(ivec2(ambient.extent.xy) - 1, ivec2(0));
        int s1 = max(1, int(round(scale * 0.55)));
        int s2 = max(2, int(round(scale * 1.15)));
        float dL = min(
            texelFetch(depthMap, clamp(pixel - ivec2(s1, 0), ivec2(0), lim), 0).r,
            texelFetch(depthMap, clamp(pixel - ivec2(s2, 0), ivec2(0), lim), 0).r);
        if (dL < 1.0) {
            float dR = min(
                texelFetch(depthMap, clamp(pixel + ivec2(s1, 0), ivec2(0), lim), 0).r,
                texelFetch(depthMap, clamp(pixel + ivec2(s2, 0), ivec2(0), lim), 0).r);
            float dU = min(
                texelFetch(depthMap, clamp(pixel - ivec2(0, s1), ivec2(0), lim), 0).r,
                texelFetch(depthMap, clamp(pixel - ivec2(0, s2), ivec2(0), lim), 0).r);
            float dD = min(
                texelFetch(depthMap, clamp(pixel + ivec2(0, s1), ivec2(0), lim), 0).r,
                texelFetch(depthMap, clamp(pixel + ivec2(0, s2), ivec2(0), lim), 0).r);
            if (max(dR, max(dU, dD)) < 1.0 && abs(dL - dR) < 0.0018 && abs(dU - dD) < 0.0018) {
                depth = 0.25 * (dL + dR + dU + dD);
                terrain = false;
            }
        }
    }
    if (terrain) depth = texelFetch(groundMap, pixel, 0).r;
    if (depth >= 1.0) return s;

    vec2 scene = (vec2(pixel) + 0.5 - ambient.view.xy) / scale;
    float key = (0.62 - depth) / 0.003 + (terrain ? ambient.view.w : 0.0);
    vec3 surface = lotPoint(scene, key, terrain, ambient.frame.xy);
    int cls = terrain ? 1 : 0;

    if (hasLift) {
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

bool reconstructPlane(SurfaceSample c, SurfaceSample l, SurfaceSample r, SurfaceSample u, SurfaceSample d, float scale, float pStep, out vec3 outN) {
    outN = vec3(0.0, 0.0, 1.0);
    float maxStep = 0.30 * pStep / max(scale, 0.35) + 0.12;
    bool lOk = l.cls == c.cls && length(c.lot - l.lot) < maxStep;
    bool rOk = r.cls == c.cls && length(r.lot - c.lot) < maxStep;
    bool uOk = u.cls == c.cls && length(c.lot - u.lot) < maxStep;
    bool dOk = d.cls == c.cls && length(d.lot - c.lot) < maxStep;
    if (!(lOk && rOk && uOk && dOk)) return false;

    float curvX = length((r.lot - c.lot) - (c.lot - l.lot));
    float curvY = length((d.lot - c.lot) - (c.lot - u.lot));
    if (max(curvX, curvY) > 0.075 * max(1.0, pStep / max(scale, 1.0))) return false;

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
        ? 1.55 * localTol * (1.0 - smoothstep(0.10, 0.55, minSoft))
        : 0.0;
    if (min(here.cls, tap.cls) == 0 && max(here.cls, tap.cls) == 2) clsPenalty = 8.0 * localTol;
    return rawDz + clsPenalty;
}

// .w: dither class, or -1 to write the light as is.
vec4 resolveLight(ivec2 pixel) {
    ivec2 limit = ivec2(ambient.extent.xy) - 1;
    if (any(greaterThan(pixel, limit))) return vec4(0.5, 0.5, 0.5, -1.0);
    bool hasLift = textureSize(liftMap, 0).x > 1;
    bool hasSimMask = textureSize(simMaskMap, 0).x > 1;
    float scale = max(ambient.view.z, 0.25);
    float tolerance = mix(3.2, 8.5, clamp((1.5 - ambient.view.z) / 1.0, 0.0, 1.0));
    float ambScale = ambient.extent.w > 0.5 ? ambient.extent.w : 1.0;
    vec3 total = vec3(0.0);
    float weight = 0.0;

    if (ambScale > 1.5) {
        ivec2 ambLimit = textureSize(ambientMap, 0) - 1;
        vec2 pCenter = vec2(pixel) + 0.5;
        vec2 ambCoord = (pCenter - 0.5 - termShift(ambScale)) / ambScale;
        ivec2 baseAmb = ivec2(floor(ambCoord)) - 1;
        float rMax = 1.96 * ambScale;
        vec3 minC = vec3(2.0);
        vec3 maxC = vec3(-1.0);
        vec3 c00 = vec3(0.5), c10 = vec3(0.5), c01 = vec3(0.5), c11 = vec3(0.5);
        vec3 radTotal = vec3(0.0);
        float radWeight = 0.0;
        for (int y = 0; y < 4; y++) {
            for (int x = 0; x < 4; x++) {
                ivec2 ambTap = clamp(baseAmb + ivec2(x, y), ivec2(0), ambLimit);
                vec3 v = texelFetch(ambientMap, ambTap, 0).rgb;
                minC = min(minC, v);
                maxC = max(maxC, v);
                if (y == 1 && x == 1) c00 = v;
                else if (y == 1 && x == 2) c10 = v;
                else if (y == 2 && x == 1) c01 = v;
                else if (y == 2 && x == 2) c11 = v;
                ivec2 fullTap = clamp(ivec2(termPixel(vec2(ambTap), ambScale)), ivec2(0), limit);
                float uDist = clamp(1.0 - length(vec2(fullTap) + 0.5 - pCenter) / rMax, 0.0, 1.0);
                float sw = uDist * uDist * (3.0 - 2.0 * uDist);
                radTotal += v * sw;
                radWeight += sw;
            }
        }
        vec2 biFrac = clamp(ambCoord - vec2(baseAmb + 1), 0.0, 1.0);
        vec3 biCol = mix(mix(c00, c10, biFrac.x), mix(c01, c11, biFrac.x), biFrac.y);
        vec3 span = maxC - minC;
        float maxSpan = max(span.r, max(span.g, span.b));
        float dC = texelFetch(depthMap, pixel, 0).r;
        bool snow = hasLift && texelFetch(liftMap, pixel, 0).z > 0.5;
        if (maxSpan <= 0.0025) {
            if (dC >= 1.0 && texelFetch(groundMap, pixel, 0).r >= 1.0) return vec4(0.5, 0.5, 0.5, -1.0);
            return vec4(biCol, snow ? 2.0 : (dC >= 1.0 ? 1.0 : 0.0));
        }
        ivec2 pTL = clamp(pixel + ivec2(-3, -3), ivec2(0), limit);
        ivec2 pTR = clamp(pixel + ivec2( 3, -3), ivec2(0), limit);
        ivec2 pBL = clamp(pixel + ivec2(-3,  3), ivec2(0), limit);
        ivec2 pBR = clamp(pixel + ivec2( 3,  3), ivec2(0), limit);
        float dTL = texelFetch(depthMap, pTL, 0).r;
        float dTR = texelFetch(depthMap, pTR, 0).r;
        float dBL = texelFetch(depthMap, pBL, 0).r;
        float dBR = texelFetch(depthMap, pBR, 0).r;
        if (min(dC, min(min(dTL, dTR), min(dBL, dBR))) >= 1.0) {
            float gC = texelFetch(groundMap, pixel, 0).r;
            if (gC >= 1.0) return vec4(0.5, 0.5, 0.5, -1.0);
            float gTL = texelFetch(groundMap, pTL, 0).r;
            float gBR = texelFetch(groundMap, pBR, 0).r;
            if (max(abs(gTL - gC), abs(gBR - gC)) < 0.0012 && radWeight > 1e-4) {
                return vec4(radTotal / radWeight, snow ? 2.0 : 1.0);
            }
        } else if (maxSpan <= 0.008
            && max(dC, max(max(dTL, dTR), max(dBL, dBR))) < 1.0
            && abs(0.5 * (dTL + dBR) - dC) < 0.00012
            && abs(0.5 * (dTR + dBL) - dC) < 0.00012
            && max(abs(dBR - dTL), abs(dBL - dTR)) < 0.0020
            && (!hasSimMask || texelFetch(simMaskMap, pixel, 0).r <= 0.001)
            && radWeight > 1e-4) {
            if (!hasLift) {
                return vec4(radTotal / radWeight, float(0));
            }
            vec4 lC = texelFetch(liftMap, pixel, 0);
            vec4 lTL = texelFetch(liftMap, pTL, 0);
            vec4 lBR = texelFetch(liftMap, pBR, 0);
            if (lC.z <= 0.5 && lTL.z <= 0.5 && lBR.z <= 0.5) {
                return vec4(radTotal / radWeight, float(0));
            }
            if (lC.z > 0.5 && lTL.z > 0.5 && lBR.z > 0.5
                && max(abs(lTL.y - lC.y), abs(lBR.y - lC.y)) < 0.06) {
                return vec4(radTotal / radWeight, float(2));
            }
        }

        SurfaceSample here = surfaceSampleAt(pixel, hasLift, hasSimMask);
        if (here.cls < 0) return vec4(0.5, 0.5, 0.5, -1.0);

        int pStep = here.cls == 0 ? max(1, int(ceil(scale * 1.15))) : 1;
        SurfaceSample sL = surfaceSampleAt(clamp(pixel + ivec2(-pStep, 0), ivec2(0), limit), hasLift, hasSimMask);
        SurfaceSample sR = surfaceSampleAt(clamp(pixel + ivec2( pStep, 0), ivec2(0), limit), hasLift, hasSimMask);
        SurfaceSample sU = surfaceSampleAt(clamp(pixel + ivec2(0, -pStep), ivec2(0), limit), hasLift, hasSimMask);
        SurfaceSample sD = surfaceSampleAt(clamp(pixel + ivec2(0,  pStep), ivec2(0), limit), hasLift, hasSimMask);
        vec3 nLot;
        bool isPlanar = reconstructPlane(here, sL, sR, sU, sD, scale, float(pStep), nLot);

        float bestDz = 1.0e9;
        float maxTapZ = -1.0e9;
        float bestLuma = -1.0;
        vec3 bestColor = vec3(0.5);
        vec3 brightColor = c00;
        for (int y = 0; y < 4; y++) {
            for (int x = 0; x < 4; x++) {
                ivec2 ambTap = clamp(baseAmb + ivec2(x, y), ivec2(0), ambLimit);
                ivec2 fullTap = clamp(ivec2(termPixel(vec2(ambTap), ambScale)), ivec2(0), limit);
                vec2 fullCenter = vec2(fullTap) + 0.5;
                vec2 delta = fullCenter - pCenter;
                float uDist = clamp(1.0 - length(delta) / rMax, 0.0, 1.0);
                if (uDist <= 0.0) continue;
                SurfaceSample tap = surfaceSampleAt(fullTap, hasLift, hasSimMask);
                if (tap.cls < 0) continue;
                vec3 tapCol = texelFetch(ambientMap, ambTap, 0).rgb;
                float localTol = tolerance + 22.0 * smoothstep(0.10, 0.65, min(here.soft, tap.soft));
                float dz = effectiveDepthDelta(here, tap, isPlanar, nLot, delta, scale, localTol);
                maxTapZ = max(maxTapZ, tap.z);
                float lum = dot(tapCol, LUMA);
                if (lum > bestLuma) {
                    bestLuma = lum;
                    brightColor = tapCol;
                }
                if (dz < bestDz) {
                    bestDz = dz;
                    bestColor = tapCol;
                }
                float spatialW = uDist * uDist * (3.0 - 2.0 * uDist);
                float creaseAA = (here.cls == 0 && tap.cls == 0)
                    ? 0.28 * smoothstep(0.60, 0.90, uDist) * (1.0 - smoothstep(5.0, 18.0, dz))
                    : 0.0;
                float w = max(exp(-dz / localTol), creaseAA) * spatialW;
                total += tapCol * w;
                weight += w;
            }
        }
        if (weight < 0.05) {
            const ivec2 RING_OUT[8] = ivec2[8](
                ivec2(-1, 1), ivec2(4, 1), ivec2(1, -1), ivec2(1, 4),
                ivec2(-1, 2), ivec2(4, 2), ivec2(2, -1), ivec2(2, 4));
            float rOuter = 2.85 * ambScale;
            for (int i = 0; i < 8; i++) {
                ivec2 ambTap = clamp(baseAmb + RING_OUT[i], ivec2(0), ambLimit);
                ivec2 fullTap = clamp(ivec2(termPixel(vec2(ambTap), ambScale)), ivec2(0), limit);
                vec2 fullCenter = vec2(fullTap) + 0.5;
                vec2 delta = fullCenter - pCenter;
                float uDist = clamp(1.0 - length(delta) / rOuter, 0.0, 1.0);
                if (uDist <= 0.0) continue;
                SurfaceSample tap = surfaceSampleAt(fullTap, hasLift, hasSimMask);
                if (tap.cls < 0) continue;
                float localTol = tolerance + 22.0 * smoothstep(0.10, 0.65, min(here.soft, tap.soft));
                float dz = effectiveDepthDelta(here, tap, isPlanar, nLot, delta, scale, localTol);
                vec3 tapCol = texelFetch(ambientMap, ambTap, 0).rgb;
                maxTapZ = max(maxTapZ, tap.z);
                if (dz < bestDz) {
                    bestDz = dz;
                    bestColor = tapCol;
                }
                float w = exp(-dz / localTol) * (uDist * uDist * (3.0 - 2.0 * uDist));
                total += tapCol * w;
                weight += w;
            }
        }
        vec3 fallbackCol = (here.z - maxTapZ > 2.5 * tolerance) ? brightColor : bestColor;
        vec3 resolved = weight > 1e-4 ? total / weight : fallbackCol;
        return vec4(resolved, float(here.cls));
    }

    SurfaceSample here = surfaceSampleAt(pixel, hasLift, hasSimMask);
    if (here.cls < 0) return vec4(0.5, 0.5, 0.5, -1.0);

    SurfaceSample grid[9];
    int gIdx = 0;
    for (int y = -1; y <= 1; y++) {
        for (int x = -1; x <= 1; x++) {
            grid[gIdx++] = (x == 0 && y == 0)
                ? here
                : surfaceSampleAt(clamp(pixel + ivec2(x, y), ivec2(0), limit), hasLift, hasSimMask);
        }
    }
    vec3 nLot;
    int pStep1 = here.cls == 0 ? max(1, int(ceil(scale * 1.15))) : 1;
    bool isPlanar = pStep1 == 1
        ? reconstructPlane(here, grid[3], grid[5], grid[1], grid[7], scale, 1.0, nLot)
        : reconstructPlane(
            here,
            surfaceSampleAt(clamp(pixel + ivec2(-pStep1, 0), ivec2(0), limit), hasLift, hasSimMask),
            surfaceSampleAt(clamp(pixel + ivec2( pStep1, 0), ivec2(0), limit), hasLift, hasSimMask),
            surfaceSampleAt(clamp(pixel + ivec2(0, -pStep1), ivec2(0), limit), hasLift, hasSimMask),
            surfaceSampleAt(clamp(pixel + ivec2(0,  pStep1), ivec2(0), limit), hasLift, hasSimMask),
            scale,
            float(pStep1),
            nLot);

    float baseTol1 = here.cls == 0 ? max(tolerance * 2.1, 9.5) : tolerance;
    gIdx = 0;
    for (int y = -1; y <= 1; y++) {
        for (int x = -1; x <= 1; x++) {
            ivec2 tapPx = clamp(pixel + ivec2(x, y), ivec2(0), limit);
            SurfaceSample tap = grid[gIdx++];
            if (tap.cls < 0) continue;
            float localTol = baseTol1 + 22.0 * smoothstep(0.10, 0.65, min(here.soft, tap.soft));
            float dz = effectiveDepthDelta(here, tap, isPlanar, nLot, vec2(float(x), float(y)), scale, localTol);
            float w = exp(-dz / localTol) * exp(-float(x * x + y * y) / 2.6);
            total += texelFetch(ambientMap, tapPx, 0).rgb * w;
            weight += w;
        }
    }
    float outerFade = smoothstep(1.15, 1.65, ambient.view.z);
    if (outerFade > 0.001) {
        const ivec2 OUTER[8] = ivec2[8](
            ivec2(2, 0), ivec2(-2, 0), ivec2(0, 2), ivec2(0, -2),
            ivec2(2, 2), ivec2(-2, 2), ivec2(2, -2), ivec2(-2, -2));
        for (int i = 0; i < 8; i++) {
            float d2 = float(OUTER[i].x * OUTER[i].x + OUTER[i].y * OUTER[i].y);
            float outerSpatial = outerFade * exp(-d2 / 3.4);
            ivec2 tapPx = clamp(pixel + OUTER[i], ivec2(0), limit);
            SurfaceSample tap = surfaceSampleAt(tapPx, hasLift, hasSimMask);
            if (tap.cls < 0) continue;
            float localTol = baseTol1 + 22.0 * smoothstep(0.10, 0.65, min(here.soft, tap.soft));
            float dz = effectiveDepthDelta(here, tap, isPlanar, nLot, vec2(OUTER[i]), scale, localTol);
            float w = exp(-dz / localTol) * outerSpatial;
            total += texelFetch(ambientMap, tapPx, 0).rgb * w;
            weight += w;
        }
    }
    vec3 outCol = weight > 1e-4 ? total / weight : texelFetch(ambientMap, pixel, 0).rgb;
    return vec4(outCol, float(here.cls));
}

void main() {
    color = resolveLight(ivec2(gl_FragCoord.xy));
    if (ambient.previousView.z <= 0.0 || color.a < 0.0 || color.a > 1.0) return;
    vec2 scene = (gl_FragCoord.xy - ambient.view.xy) / ambient.view.z;
    vec2 previousPx = scene * ambient.previousView.z + ambient.previousView.xy;
    if (any(lessThan(previousPx, vec2(0.5))) || any(greaterThan(previousPx, ambient.extent.xy - 0.5))) return;
    if (textureSize(simMaskMap, 0).x > 1 && texelFetch(simMaskMap, ivec2(gl_FragCoord.xy), 0).r > 0.0) return;
    vec4 history = textureLod(previousLightMap, previousPx / ambient.extent.xy, 0.0);
    if (abs(history.a - color.a) > 0.1) return;
    vec3 delta = history.rgb - color.rgb;
    float difference = max(max(abs(delta.r), abs(delta.g)), abs(delta.b));
    color.rgb += delta * (0.65 * (1.0 - smoothstep(0.025, 0.10, difference)));
}
