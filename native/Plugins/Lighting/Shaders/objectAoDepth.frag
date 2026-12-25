#version 450
#extension GL_GOOGLE_include_directive : require

layout(set = 2, binding = 0) uniform sampler2D depthMap;
layout(set = 2, binding = 1) uniform sampler2D groundMap;
#include "lot.glsl"
#include "ambientUniforms.glsl"
layout(location = 0) out vec4 color;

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

float closeWidePinholesDepth(ivec2 fullPx, float rawDepth, float scale, ivec2 limitPx) {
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
    return closed;
}

vec2 splitKey(float depth) {
    if (depth >= 1.0) return vec2(-1.0e4, 0.0);
    float key = (0.62 - depth) / 0.003;
    float whole = floor(key);
    return vec2(whole, key - whole);
}

void main() {
    ivec2 limitPx = max(ivec2(ambient.extent.xy) - 1, ivec2(0));
    ivec2 fullPx = min(ivec2(gl_FragCoord.xy), limitPx);
    float scale = max(ambient.view.z, 0.25);
    float rawDepth = texelFetch(depthMap, fullPx, 0).r;
    color = vec4(
        splitKey(closePinholesDepth(fullPx, rawDepth, scale, limitPx)),
        splitKey(closeWidePinholesDepth(fullPx, rawDepth, scale, limitPx)));
    if (color.b < -9000.0) {
        float ground = texelFetch(groundMap, fullPx, 0).r;
        if (ground < 1.0) {
            vec3 lot = lotPoint((vec2(fullPx) + 0.5 - ambient.view.xy) / scale, (0.62 - ground) / 0.003 + ambient.view.w, true, ambient.frame.xy);
            float key = lot.x + lot.y + 0.8 * lot.z;
            color.ba = vec2(floor(key), fract(key));
        }
    }
}
