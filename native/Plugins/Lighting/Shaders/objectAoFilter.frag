#version 450
#extension GL_GOOGLE_include_directive : require
#include "lot.glsl"

layout(set = 2, binding = 0) uniform sampler2D aoRawMap;
layout(set = 2, binding = 1) uniform sampler2D closedKeyMap;
layout(set = 2, binding = 2) uniform sampler2D sceneColorMap;
#include "ambientUniforms.glsl"
layout(location = 0) out vec4 color;

const float NO_KEY = -9000.0;

vec3 fetchPerceptualRgb(ivec2 fullPx, bool hasColor) {
    if (!hasColor) return vec3(0.5);
    vec3 c = texelFetch(sceneColorMap, fullPx, 0).rgb;
    return sqrt(clamp(c, vec3(0.0), vec3(1.0)));
}

void main() {
    ivec2 aoSize = textureSize(aoRawMap, 0);
    vec2 invAoSize = 1.0 / vec2(max(aoSize, ivec2(1)));
    vec2 uv = gl_FragCoord.xy * invAoSize;

    float ambScale = ambient.extent.w > 0.5 ? ambient.extent.w : 1.0;
    float scale = max(ambient.view.z, 0.25);
    float strideAo = max(1.0, scale / ambScale);
    vec2 checkSpan = vec2(2.5 * strideAo) * invAoSize;
    float c0 = texture(aoRawMap, uv).r;
    float c1 = texture(aoRawMap, uv + vec2(-checkSpan.x, -checkSpan.y)).r;
    float c2 = texture(aoRawMap, uv + vec2( checkSpan.x, -checkSpan.y)).r;
    float c3 = texture(aoRawMap, uv + vec2(-checkSpan.x,  checkSpan.y)).r;
    float c4 = texture(aoRawMap, uv + vec2( checkSpan.x,  checkSpan.y)).r;
    if (min(c0, min(min(c1, c2), min(c3, c4))) >= 0.996) {
        color = vec4(1.0);
        return;
    }

    vec2 rawPx = termPixel(floor(gl_FragCoord.xy), ambScale);
    if (rawPx.x >= ambient.extent.x + ambScale || rawPx.y >= ambient.extent.y + ambScale) {
        color = vec4(1.0);
        return;
    }
    ivec2 limitPx = max(ivec2(ambient.extent.xy) - 1, ivec2(0));
    ivec2 fullPx = clamp(ivec2(floor(rawPx)), ivec2(0), limitPx);

    vec2 hereSplit = texelFetch(closedKeyMap, fullPx, 0).rg;
    if (hereSplit.x <= NO_KEY) {
        color = vec4(1.0);
        return;
    }
    vec2 hereScene = (vec2(fullPx) + 0.5 - ambient.view.xy) / scale;
    float hereKey = hereSplit.x + hereSplit.y;
    vec3 hereLot = lotPoint(hereScene, hereKey, false, ambient.frame.xy);
    bool hasColor = textureSize(sceneColorMap, 0).x > 1;
    vec3 hereRgb = fetchPerceptualRgb(fullPx, hasColor);

    float sum = 0.0;
    float wSum = 0.0;

    for (int oy = -3; oy <= 3; oy++) {
        for (int ox = -3; ox <= 3; ox++) {
            vec2 sceneOff = vec2(float(ox), float(oy));
            float r2 = dot(sceneOff, sceneOff);
            if (r2 > 10.5) continue;
            float gW = exp(-r2 / 4.2);
            if (ox == 0 && oy == 0) {
                sum += c0 * gW;
                wSum += gW;
                continue;
            }
            vec2 tapAoCoord = clamp(gl_FragCoord.xy + sceneOff * strideAo, vec2(0.5), vec2(aoSize) - 0.5);
            ivec2 tapFull = clamp(ivec2(floor(termPixel(tapAoCoord - 0.5, ambScale) + 0.5)), ivec2(0), limitPx);
            vec2 tapSplit = texelFetch(closedKeyMap, tapFull, 0).rg;
            if (tapSplit.x <= NO_KEY) continue;
            vec2 tapScene = (vec2(tapFull) + 0.5 - ambient.view.xy) / scale;
            vec3 tapLot = lotPoint(tapScene, tapSplit.x + tapSplit.y, false, ambient.frame.xy);
            float lotDist = length(tapLot - hereLot);
            float tapVal = texture(aoRawMap, tapAoCoord * invAoSize).r;
            float edgeW = 1.0;
            if (lotDist > 0.16) {
                vec3 tapRgb = fetchPerceptualRgb(tapFull, hasColor);
                float rgbDist = length(tapRgb - hereRgb);
                float colorW = exp(-rgbDist / 0.16);
                float aaCore = exp(-r2 / 2.2) * (1.0 - smoothstep(0.28, 0.62, lotDist));
                float creaseW = max(colorW * (1.0 - smoothstep(0.38, 0.72, lotDist)), 0.52 * aaCore);
                edgeW = mix(1.0, creaseW, smoothstep(0.16, 0.32, lotDist));
            }
            float w = gW * edgeW;
            sum += tapVal * w;
            wSum += w;
        }
    }

    float filtered = wSum > 1e-4 ? (sum / wSum) : c0;
    color = vec4(clamp(filtered, 0.0, 1.0), 0.0, 0.0, 1.0);
}
