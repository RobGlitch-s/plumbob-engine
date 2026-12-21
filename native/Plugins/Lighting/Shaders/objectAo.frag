#version 450
#extension GL_GOOGLE_include_directive : require
#include "lot.glsl"

layout(set = 2, binding = 0) uniform sampler2D depthMap;
layout(set = 2, binding = 1) uniform sampler2D liftMap;
layout(set = 2, binding = 2) uniform sampler2D simMaskMap;
#include "ambientUniforms.glsl"
layout(location = 0) out vec4 color;

const float DEPTH_UNIT = 27.712813;

float min3Tap(ivec2 fullPx, ivec2 axis, int s1, int s2, int s3, ivec2 limitPx) {
    float a = texelFetch(depthMap, clamp(fullPx + axis * s1, ivec2(0), limitPx), 0).r;
    float b = texelFetch(depthMap, clamp(fullPx + axis * s2, ivec2(0), limitPx), 0).r;
    float c = texelFetch(depthMap, clamp(fullPx + axis * s3, ivec2(0), limitPx), 0).r;
    return min(a, min(b, c));
}

float closePinholesDepth(ivec2 fullPx, float rawDepth, float scale, ivec2 limitPx) {
    int s1 = max(1, int(round(scale * 0.45)));
    int s2 = max(s1 + 1, int(round(scale * 0.85)));
    int s3 = max(s2 + 1, int(round(scale * 1.25)));
    float dL = min3Tap(fullPx, ivec2(-1,  0), s1, s2, s3, limitPx);
    float dR = min3Tap(fullPx, ivec2( 1,  0), s1, s2, s3, limitPx);
    float dU = min3Tap(fullPx, ivec2( 0, -1), s1, s2, s3, limitPx);
    float dD = min3Tap(fullPx, ivec2( 0,  1), s1, s2, s3, limitPx);
    if (rawDepth >= 1.0) {
        float hMax = max(dL, dR);
        float vMax = max(dU, dD);
        if (hMax < 1.0 && vMax < 1.0 && abs(dL - dR) < 0.0020 && abs(dU - dD) < 0.0020) {
            return 0.25 * (dL + dR + dU + dD);
        }
        return rawDepth;
    }
    float dNW = min(
        texelFetch(depthMap, clamp(fullPx + ivec2(-s1, -s1), ivec2(0), limitPx), 0).r,
        texelFetch(depthMap, clamp(fullPx + ivec2(-s2, -s2), ivec2(0), limitPx), 0).r);
    float dSE = min(
        texelFetch(depthMap, clamp(fullPx + ivec2( s1,  s1), ivec2(0), limitPx), 0).r,
        texelFetch(depthMap, clamp(fullPx + ivec2( s2,  s2), ivec2(0), limitPx), 0).r);
    float dNE = min(
        texelFetch(depthMap, clamp(fullPx + ivec2( s1, -s1), ivec2(0), limitPx), 0).r,
        texelFetch(depthMap, clamp(fullPx + ivec2( s2, -s2), ivec2(0), limitPx), 0).r);
    float dSW = min(
        texelFetch(depthMap, clamp(fullPx + ivec2(-s1,  s1), ivec2(0), limitPx), 0).r,
        texelFetch(depthMap, clamp(fullPx + ivec2(-s2,  s2), ivec2(0), limitPx), 0).r);
    float bridge = min(
        min(max(dL, dR), max(dU, dD)),
        min(max(dNW, dSE), max(dNE, dSW)));
    return (bridge < 1.0 && rawDepth - bridge > 0.00050) ? bridge : rawDepth;
}

float sampleSmoothSpriteKey(vec2 samplePx, float scale, ivec2 limitPx, out float outValid) {
    float sp = max(scale * 0.65, 1.0);
    vec2 origin = sp > 1.0 ? ambient.view.xy : vec2(0.0);
    vec2 gc = (samplePx - origin) / sp - 0.5;
    vec2 base = floor(gc);
    vec2 f = gc - base;
    vec2 u = f * f * (3.0 - 2.0 * f);
    ivec2 p00 = clamp(ivec2(floor(origin + (base + vec2(0.5, 0.5)) * sp)), ivec2(0), limitPx);
    ivec2 p10 = clamp(ivec2(floor(origin + (base + vec2(1.5, 0.5)) * sp)), ivec2(0), limitPx);
    ivec2 p01 = clamp(ivec2(floor(origin + (base + vec2(0.5, 1.5)) * sp)), ivec2(0), limitPx);
    ivec2 p11 = clamp(ivec2(floor(origin + (base + vec2(1.5, 1.5)) * sp)), ivec2(0), limitPx);
    float d00 = closePinholesDepth(p00, texelFetch(depthMap, p00, 0).r, scale, limitPx);
    float d10 = closePinholesDepth(p10, texelFetch(depthMap, p10, 0).r, scale, limitPx);
    float d01 = closePinholesDepth(p01, texelFetch(depthMap, p01, 0).r, scale, limitPx);
    float d11 = closePinholesDepth(p11, texelFetch(depthMap, p11, 0).r, scale, limitPx);
    float v00 = d00 < 1.0 ? (1.0 - u.x) * (1.0 - u.y) : 0.0;
    float v10 = d10 < 1.0 ? u.x * (1.0 - u.y) : 0.0;
    float v01 = d01 < 1.0 ? (1.0 - u.x) * u.y : 0.0;
    float v11 = d11 < 1.0 ? u.x * u.y : 0.0;
    float vSum = v00 + v10 + v01 + v11;
    if (vSum < 0.25) {
        outValid = 0.0;
        return 0.0;
    }
    outValid = smoothstep(0.25, 0.75, vSum);
    float dSmooth = (d00 * v00 + d10 * v10 + d01 * v01 + d11 * v11) / vSum;
    return (0.62 - dSmooth) / 0.003;
}

float sampleOuterSpriteKey(vec2 samplePx, float scale, ivec2 limitPx, out float outValid) {
    ivec2 fullPx = clamp(ivec2(floor(samplePx)), ivec2(0), limitPx);
    float rawDepth = texelFetch(depthMap, fullPx, 0).r;
    int s1 = max(1, int(round(scale * 0.55)));
    int s2 = max(s1 + 1, int(round(scale * 1.15)));
    float dL = min(
        texelFetch(depthMap, clamp(fullPx - ivec2(s1, 0), ivec2(0), limitPx), 0).r,
        texelFetch(depthMap, clamp(fullPx - ivec2(s2, 0), ivec2(0), limitPx), 0).r);
    float dR = min(
        texelFetch(depthMap, clamp(fullPx + ivec2(s1, 0), ivec2(0), limitPx), 0).r,
        texelFetch(depthMap, clamp(fullPx + ivec2(s2, 0), ivec2(0), limitPx), 0).r);
    float dU = min(
        texelFetch(depthMap, clamp(fullPx - ivec2(0, s1), ivec2(0), limitPx), 0).r,
        texelFetch(depthMap, clamp(fullPx - ivec2(0, s2), ivec2(0), limitPx), 0).r);
    float dD = min(
        texelFetch(depthMap, clamp(fullPx + ivec2(0, s1), ivec2(0), limitPx), 0).r,
        texelFetch(depthMap, clamp(fullPx + ivec2(0, s2), ivec2(0), limitPx), 0).r);
    float closed = rawDepth;
    if (rawDepth >= 1.0) {
        if (max(dL, dR) < 1.0 && max(dU, dD) < 1.0 && abs(dL - dR) < 0.0020 && abs(dU - dD) < 0.0020) {
            closed = 0.25 * (dL + dR + dU + dD);
        }
    } else {
        float bridge = min(max(dL, dR), max(dU, dD));
        if (bridge < 1.0 && rawDepth - bridge > 0.00050) closed = bridge;
    }
    if (closed >= 1.0) {
        outValid = 0.0;
        return 0.0;
    }
    outValid = 1.0;
    return (0.62 - closed) / 0.003;
}

void main() {
    float ambScale = ambient.extent.w > 0.5 ? ambient.extent.w : 1.0;
    vec2 rawPx = termPixel(floor(gl_FragCoord.xy), ambScale);
    if (rawPx.x >= ambient.extent.x + ambScale || rawPx.y >= ambient.extent.y + ambScale || ambient.params.y <= 0.001 || ambient.sunLot.w <= 0.0) {
        color = vec4(1.0);
        return;
    }
    ivec2 limitPx = max(ivec2(ambient.extent.xy) - 1, ivec2(0));
    ivec2 fullPx = clamp(ivec2(floor(rawPx)), ivec2(0), limitPx);
    float scale = max(ambient.view.z, 0.25);

    float rawD = texelFetch(depthMap, fullPx, 0).r;
    float closedD = closePinholesDepth(fullPx, rawD, scale, limitPx);
    if (closedD >= 1.0) {
        color = vec4(1.0);
        return;
    }

    float snowCap = 0.0;
    if (textureSize(liftMap, 0).x > 1) {
        vec4 lift = texelFetch(liftMap, fullPx, 0);
        if (lift.z > 0.5 || lift.w >= 0.99) {
            color = vec4(1.0);
            return;
        }
        if (lift.z < -0.002) snowCap = clamp(-lift.z, 0.0, 1.0);
    }
    vec2 pixel = vec2(fullPx) + 0.5;
    if (textureSize(simMaskMap, 0).x > 1 && texture(simMaskMap, pixel / ambient.extent.xy).r > 0.45) {
        color = vec4(1.0);
        return;
    }

    float baseKey = (0.62 - closedD) / 0.003;
    float sp = max(scale, 1.0);
    float vC, vE, vW, vS, vN;
    float kC = sampleSmoothSpriteKey(pixel, scale, limitPx, vC);
    if (vC < 0.5 || baseKey - kC > 0.25) kC = baseKey;

    float mStep = 1.05 * sp;
    float kE = sampleSmoothSpriteKey(pixel + vec2( mStep, 0.0), scale, limitPx, vE);
    float kW = sampleSmoothSpriteKey(pixel - vec2( mStep, 0.0), scale, limitPx, vW);
    float kS = sampleSmoothSpriteKey(pixel + vec2(0.0,  mStep), scale, limitPx, vS);
    float kN = sampleSmoothSpriteKey(pixel - vec2(0.0,  mStep), scale, limitPx, vN);
    if (vE > 0.5 && vW > 0.5 && vS > 0.5 && vN > 0.5) {
        float nMin = min(min(kE, kW), min(kS, kN));
        float nMax = max(max(kE, kW), max(kS, kN));
        if (nMax - nMin < 0.34) {
            kC = clamp(kC, nMin, nMax);
        }
    }
    float kSum = kC * 1.8;
    float kWgt = 1.8;
    if (vE > 0.5 && abs(kE - kC) < 0.26) { kSum += kE; kWgt += 1.0; }
    if (vW > 0.5 && abs(kW - kC) < 0.26) { kSum += kW; kWgt += 1.0; }
    if (vS > 0.5 && abs(kS - kC) < 0.26) { kSum += kS; kWgt += 1.0; }
    if (vN > 0.5 && abs(kN - kC) < 0.26) { kSum += kN; kWgt += 1.0; }
    float k0 = kSum / kWgt;

    float invScale = 1.0 / scale;
    vec2 scene0 = (pixel - ambient.view.xy) * invScale;
    vec3 lot0 = lotPoint(scene0, k0, false, ambient.frame.xy);

    float hSpanPx = max(3.2 * scale, 2.5);
    float hSpanScene = hSpanPx * invScale;
    float vhE, vhW, vhS, vhN;
    float khE = sampleSmoothSpriteKey(pixel + vec2( hSpanPx, 0.0), scale, limitPx, vhE);
    float khW = sampleSmoothSpriteKey(pixel - vec2( hSpanPx, 0.0), scale, limitPx, vhW);
    float khS = sampleSmoothSpriteKey(pixel + vec2(0.0,  hSpanPx), scale, limitPx, vhS);
    float khN = sampleSmoothSpriteKey(pixel - vec2(0.0,  hSpanPx), scale, limitPx, vhN);
    float zmE = lotPoint(scene0 + vec2( hSpanScene, 0.0), khE, false, ambient.frame.xy).z;
    float zmW = lotPoint(scene0 + vec2(-hSpanScene, 0.0), khW, false, ambient.frame.xy).z;
    float zmS = lotPoint(scene0 + vec2(0.0,  hSpanScene), khS, false, ambient.frame.xy).z;
    float zmN = lotPoint(scene0 + vec2(0.0, -hSpanScene), khN, false, ambient.frame.xy).z;
    float flatX = max(
        vhE * (1.0 - smoothstep(0.016, 0.030, abs(zmE - lot0.z))),
        vhW * (1.0 - smoothstep(0.016, 0.030, abs(zmW - lot0.z))));
    float flatY = max(
        vhS * (1.0 - smoothstep(0.016, 0.030, abs(zmS - lot0.z))),
        vhN * (1.0 - smoothstep(0.016, 0.030, abs(zmN - lot0.z))));
    float isHorizShelf = flatX * flatY;

    float contE = vhE * (1.0 - smoothstep(0.18, 0.36, abs(khE - k0)));
    float contW = vhW * (1.0 - smoothstep(0.18, 0.36, abs(khW - k0)));
    float contS = vhS * (1.0 - smoothstep(0.24, 0.44, abs(khS - k0)));
    float contN = vhN * (1.0 - smoothstep(0.24, 0.44, abs(khN - k0)));
    float patchSupport = max(isHorizShelf, max(contE, contW) * max(contS, contN));
    float pairBias = mix(3.15, 2.35, patchSupport);

    const vec2 DIR[8] = vec2[8](
        vec2( 1.0000000, 0.0000000),
        vec2( 0.9238795, 0.3826834),
        vec2( 0.7071068, 0.7071068),
        vec2( 0.3826834, 0.9238795),
        vec2( 0.0000000, 1.0000000),
        vec2(-0.3826834, 0.9238795),
        vec2(-0.7071068, 0.7071068),
        vec2(-0.9238795, 0.3826834)
    );
    const float RAD[4] = float[4](2.4, 4.8, 8.4, 13.0);
    const float RW[4]  = float[4](1.00, 0.90, 0.70, 0.46);
    const float R_SPH  = 16.0;

    float dirAccum = 0.0;
    for (int d = 0; d < 8; d++) {
        vec2 dir = DIR[d];
        float radAccum = 0.0;
        for (int s = 0; s < 4; s++) {
            float stepPx = max(RAD[s] * scale, float(s + 1) * 1.25);
            vec2 offPx = dir * stepPx;
            float rScene = stepPx * invScale;
            float vp, vn;
            float kp, kn;
            if (s == 0) {
                kp = sampleSmoothSpriteKey(pixel + offPx, scale, limitPx, vp);
                kn = sampleSmoothSpriteKey(pixel - offPx, scale, limitPx, vn);
            } else {
                kp = sampleOuterSpriteKey(pixel + offPx, scale, limitPx, vp);
                kn = sampleOuterSpriteKey(pixel - offPx, scale, limitPx, vn);
            }
            vec3 lotP = lot0;
            vec3 lotN = lot0;
            float wp = 0.0;
            float wn = 0.0;
            if (vp > 0.01) {
                lotP = lotPoint(scene0 + dir * rScene, kp, false, ambient.frame.xy);
                wp = vp * (1.0 - smoothstep(0.15, 0.35, length(lotP - lot0) - 0.046 * rScene));
            }
            if (vn > 0.01) {
                lotN = lotPoint(scene0 - dir * rScene, kn, false, ambient.frame.xy);
                wn = vn * (1.0 - smoothstep(0.15, 0.35, length(lotN - lot0) - 0.046 * rScene));
            }
            float wPair = wp * wn;
            float chord = sqrt(max(R_SPH * R_SPH - rScene * rScene, 12.0));
            float pairObs = 0.0;
            if (wPair > 0.01) {
                float pairDz = ((kp - k0) + (kn - k0)) * DEPTH_UNIT;
                pairObs = clamp((pairDz - pairBias) / (0.74 * chord), 0.0, 1.0) * wPair;
            }
            float shelfObs = 0.0;
            if (isHorizShelf > 0.02) {
                float pBest = 0.0;
                if (vp > 0.05) {
                    float dzP = lotP.z - lot0.z;
                    float dxyP = length(lotP.xy - lot0.xy);
                    float wSp = vp * (1.0 - smoothstep(0.18, 0.36, dxyP)) * smoothstep(0.035, 0.080, dzP);
                    pBest = max(pBest, clamp((dzP * 40.0 - 1.35) / (0.58 * chord), 0.0, 1.0) * wSp);
                }
                if (vn > 0.05) {
                    float dzN = lotN.z - lot0.z;
                    float dxyN = length(lotN.xy - lot0.xy);
                    float wSn = vn * (1.0 - smoothstep(0.18, 0.36, dxyN)) * smoothstep(0.035, 0.080, dzN);
                    pBest = max(pBest, clamp((dzN * 40.0 - 1.35) / (0.58 * chord), 0.0, 1.0) * wSn);
                }
                shelfObs = pBest * isHorizShelf;
            }
            radAccum += max(pairObs, shelfObs) * RW[s];
        }
        float sliceNorm = radAccum / 1.48;
        dirAccum += clamp(sliceNorm / (1.0 + 0.30 * sliceNorm), 0.0, 1.0);
    }

    float supportGain = mix(0.18, 1.0, patchSupport);
    float occ = clamp((dirAccum * 0.125) * 1.34 * supportGain, 0.0, 0.68) * (1.0 - snowCap);
    color = vec4(1.0 - occ, 0.0, 0.0, 1.0);
}
