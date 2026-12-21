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
    vec2 cell = vec2(pixel) - floor(ambient.view.xy + 0.5);
    float tri = ignBlur(cell + vec2(5.0, 13.0)) + ignBlur(cell + vec2(29.0, 47.0)) - 1.0;
    vec3 stepLin = mix(vec3(1.0 / (12.92 * 255.0)), 2.2 * pow(max(c, vec3(0.0031308)), vec3(0.545)) / 255.0, step(vec3(0.0031308), c));
    return clamp(c + tri * 0.22 * stepLin, 0.0, 1.0);
}

const float EDGE_DEPTH_GAP = 0.0006;

vec4 edgeLightDelta(ivec2 pixel, ivec2 axis, float depth, vec3 here, vec3 light) {
    ivec2 limit = ivec2(ambient.extent.xy) - 1;
    ivec2 a = max(pixel - axis, ivec2(0));
    ivec2 b = min(pixel + axis, limit);
    float da = abs(texelFetch(depthMap, a, 0).r - depth);
    float db = abs(texelFetch(depthMap, b, 0).r - depth);
    if (max(da, db) < EDGE_DEPTH_GAP || min(da, db) >= EDGE_DEPTH_GAP) return vec4(0.0);

    ivec2 other = da > db ? a : b;
    vec3 sameColor = texelFetch(sceneColorMap, da > db ? b : a, 0).rgb;
    vec3 otherColor = texelFetch(sceneColorMap, other, 0).rgb;
    vec3 span = otherColor - sameColor;
    float contrast = dot(span, span);
    float energy = dot(sameColor, sameColor) + dot(otherColor, otherColor);
    float separation = contrast / max(energy, 1e-3);
    if (separation <= 0.25) return vec4(0.0);

    float coverage = dot(here - sameColor, span) / contrast;
    if (coverage <= 0.0 || coverage >= 0.6) return vec4(0.0);
    vec3 estimate = sameColor + span * coverage;
    vec3 error = here - estimate;
    float residual = dot(error, error) / contrast;
    float confidence = smoothstep(0.25, 0.5, separation)
                     * (1.0 - smoothstep(0.001, 0.01, residual))
                     * smoothstep(0.0, 0.125, coverage)
                     * (1.0 - smoothstep(0.5, 0.6, coverage));
    vec3 otherLight = texelFetch(lightMap, other, 0).rgb;
    vec3 share = (coverage * otherColor) / max(estimate, vec3(1e-3));
    return vec4((otherLight - light) * share * confidence, confidence);
}

vec4 fringeLight(ivec2 pixel, ivec2 axis, float depth, vec3 here, vec3 light) {
    ivec2 limit = ivec2(ambient.extent.xy) - 1;
    int reach = clamp(int(ceil(ambient.view.z * 0.75)), 1, 4);
    ivec2 stepPx = axis * reach;
    ivec2 a = max(pixel - stepPx, ivec2(0));
    ivec2 b = min(pixel + stepPx, limit);
    float da = texelFetch(depthMap, a, 0).r;
    float db = texelFetch(depthMap, b, 0).r;
    if (depth - min(da, db) < EDGE_DEPTH_GAP) return vec4(0.0);
    ivec2 front = da < db ? a : b;
    ivec2 back = da < db ? b : a;
    vec3 frontLight = texelFetch(lightMap, front, 0).rgb;
    float ratio = dot(frontLight, vec3(0.2126, 0.7152, 0.0722)) /
        max(dot(light, vec3(0.2126, 0.7152, 0.0722)), 1e-4);
    if (ratio >= 0.85) return vec4(0.0);
    float confidence = 1.0 - smoothstep(0.55, 0.85, ratio);
    if (depth - max(da, db) >= EDGE_DEPTH_GAP) {
        vec3 bound = max(frontLight, texelFetch(lightMap, back, 0).rgb);
        return vec4(min(bound - light, vec3(0.0)) * confidence, confidence);
    }
    vec3 background = texelFetch(sceneColorMap, back, 0).rgb;
    vec3 foreground = texelFetch(sceneColorMap, front, 0).rgb;
    vec3 span = foreground - background;
    float contrast = dot(span, span);
    float coverage = clamp(dot(here - background, span) / max(contrast, 1e-5), 0.0, 1.0);
    vec3 error = here - mix(background, foreground, coverage);
    confidence *= (1.0 - smoothstep(0.015, 0.10, dot(error,error) / max(contrast, 1e-5)))
                * smoothstep(0.02, 0.15, coverage);
    vec3 estimate = mix(background, foreground, coverage);
    vec3 share = coverage * foreground / max(estimate, vec3(1e-3));
    vec3 resolved = mix(light, frontLight, share);
    vec3 litFront = foreground * frontLight;
    vec3 litBack = background * light;
    vec3 bounded = clamp(resolved * here, min(litFront, litBack), max(litFront, litBack));
    vec3 correction = bounded / max(here, vec3(1e-3)) - light;
    return vec4(min(correction, vec3(0.0)) * confidence, confidence);
}

vec3 edgeBlendedLight(ivec2 pixel, vec3 light) {
    float depth = texelFetch(depthMap, pixel, 0).r;
    vec3 here = texelFetch(sceneColorMap, pixel, 0).rgb;
    vec4 fx = fringeLight(pixel, ivec2(1, 0), depth, here, light);
    vec4 fy = fringeLight(pixel, ivec2(0, 1), depth, here, light);
    if (max(fx.w, fy.w) > 0.0) return light + (fx.w > fy.w ? fx.rgb : fy.rgb);
    vec4 x = edgeLightDelta(pixel, ivec2(1, 0), depth, here, light);
    vec4 y = edgeLightDelta(pixel, ivec2(0, 1), depth, here, light);
    return light + (x.rgb + y.rgb) / max(x.w + y.w, 1.0);
}

void main() {
    ivec2 pixel = ivec2(gl_FragCoord.xy);
    vec4 resolved = texelFetch(lightMap, pixel, 0);
    if (resolved.w < 0.0) {
        color = vec4(resolved.rgb, 1.0);
        return;
    }
    int cls = int(resolved.w + 0.5);
    vec3 light = edgeBlendedLight(pixel, resolved.rgb);
    color = vec4(ditherOut(light, pixel, cls), 1.0);
}
