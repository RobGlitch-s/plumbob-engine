#version 450

#extension GL_GOOGLE_include_directive : require

layout(set = 2, binding = 0) uniform sampler2D lightMap;
layout(set = 2, binding = 1) uniform sampler2D depthMap;
layout(set = 2, binding = 2) uniform sampler2D sceneColorMap;
#include "ambientUniforms.glsl"
layout(location = 0) out vec4 color;

float ignBlur(vec2 pixel) {
    return fract(52.9829189 * fract(dot(pixel, vec2(0.06711056, 0.00583715))));
}

vec3 ditherOut(vec3 c, ivec2 pixel, int cls) {
    c = clamp(c, 0.0, 1.0);
    if (cls == 2) return c;
    vec2 cell = vec2(pixel);
    float tri = ignBlur(cell + vec2(5.0, 13.0)) + ignBlur(cell + vec2(29.0, 47.0)) - 1.0;
    vec3 stepLin = mix(vec3(1.0 / (12.92 * 255.0)), 2.2 * pow(max(c, vec3(0.0031308)), vec3(0.545)) / 255.0, step(vec3(0.0031308), c));
    return clamp(c + tri * 0.22 * stepLin, 0.0, 1.0);
}

const float EDGE_DEPTH_GAP = 0.0006;
const float EDGE_PURE_BAND = 0.15;

const uint EDGE_NEAR[25] = uint[25](7399u, 15855u, 32767u, 31710u, 29596u, 236775u, 507375u, 1048575u, 1014750u, 947100u, 7576807u, 16236015u, 33554431u, 32472030u, 30307228u, 7576800u, 16236000u, 33554400u, 32472000u, 30307200u, 7576576u, 16235520u, 33553408u, 32471040u, 30306304u);

vec3 edgeBlendedLight(ivec2 pixel, vec3 light) {
    ivec2 limit = ivec2(ambient.extent.xy) - 1;
    float depths[25];
    float frontD = 2.0;
    float backD = -1.0;
    for (int i = 0; i < 25; i++) {
        ivec2 tap = clamp(pixel + ivec2(i % 5 - 2, i / 5 - 2), ivec2(0), limit);
        depths[i] = texelFetch(depthMap, tap, 0).r;
        frontD = min(frontD, depths[i]);
        backD = max(backD, depths[i]);
    }
    if (backD - frontD < EDGE_DEPTH_GAP) return light;

    float mid = 0.5 * (frontD + backD);
    uint frontMask = 0u;
    for (int i = 0; i < 25; i++) {
        if (depths[i] < mid) frontMask |= 1u << uint(i);
    }
    vec3 colors[25];
    vec3 front = vec3(0.0);
    vec3 back = vec3(0.0);
    float frontCount = 0.0;
    float backCount = 0.0;
    for (int i = 0; i < 25; i++) {
        colors[i] = texelFetch(sceneColorMap, clamp(pixel + ivec2(i % 5 - 2, i / 5 - 2), ivec2(0), limit), 0).rgb;
        if (i == 12) continue;
        if (depths[i] < mid) { front += colors[i]; frontCount += 1.0; }
        else { back += colors[i]; backCount += 1.0; }
    }
    if (frontCount < 1.0 || backCount < 1.0) return light;
    front /= frontCount;
    back /= backCount;
    vec3 across = front - back;
    float acrossLength = dot(across, across);
    if (acrossLength < 1e-4) return light;

    float minT = 1e9;
    float maxT = -1e9;
    int frontTap = -1;
    int backTap = -1;
    for (int i = 0; i < 25; i++) {
        if (i == 12) continue;
        float t = dot(colors[i] - back, across) / acrossLength;
        if (depths[i] < mid) { if (t > maxT) { maxT = t; frontTap = i; } }
        else if (t < minT) { minT = t; backTap = i; }
    }
    vec3 pureFront = vec3(0.0);
    vec3 pureBack = vec3(0.0);
    float pureFrontCount = 0.0;
    float pureBackCount = 0.0;
    for (int i = 0; i < 25; i++) {
        if (i == 12) continue;
        bool isFront = depths[i] < mid;
        if (((isFront ? ~frontMask : frontMask) & EDGE_NEAR[i]) != 0u) continue;
        if (isFront) { pureFront += colors[i]; pureFrontCount += 1.0; }
        else { pureBack += colors[i]; pureBackCount += 1.0; }
    }
    bool frontFallback = pureFrontCount < 1.0;
    bool backFallback = pureBackCount < 1.0;
    for (int i = 0; i < 25; i++) {
        if (i == 12) continue;
        float t = dot(colors[i] - back, across) / acrossLength;
        if (depths[i] < mid) {
            if (frontFallback && t >= maxT - EDGE_PURE_BAND) { pureFront += colors[i]; pureFrontCount += 1.0; }
        } else if (backFallback && t <= minT + EDGE_PURE_BAND) {
            pureBack += colors[i];
            pureBackCount += 1.0;
        }
    }
    front = pureFront / pureFrontCount;
    back = pureBack / pureBackCount;

    vec3 here = colors[12];
    across = front - back;
    acrossLength = dot(across, across);
    if (acrossLength < 1e-4) return light;
    float coverage = clamp(dot(here - back, across) / acrossLength, 0.0, 1.0);
    bool hereIsFront = depths[12] < mid;
    ivec2 frontPx = clamp(pixel + ivec2(frontTap % 5 - 2, frontTap / 5 - 2), ivec2(0), limit);
    ivec2 backPx = clamp(pixel + ivec2(backTap % 5 - 2, backTap / 5 - 2), ivec2(0), limit);
    vec3 frontLight = light;
    vec3 backLight = light;
    if (hereIsFront) backLight = texelFetch(lightMap, backPx, 0).rgb;
    else frontLight = texelFetch(lightMap, frontPx, 0).rgb;
    vec3 lit = coverage * front * frontLight + (1.0 - coverage) * back * backLight;
    vec3 blended = lit / max(here, vec3(1e-3));
    return clamp(blended, min(frontLight, backLight), max(frontLight, backLight));
}

void main() {
    ivec2 pixel = ivec2(gl_FragCoord.xy);
    vec4 resolved = texelFetch(lightMap, pixel, 0);
    if (resolved.w < 0.0) {
        color = vec4(resolved.rgb, 1.0);
        return;
    }
    int code = int(resolved.w + 0.5);
    vec3 light = code >= 4 ? edgeBlendedLight(pixel, resolved.rgb) : resolved.rgb;
    color = vec4(ditherOut(light, pixel, code & 3), 1.0);
}
