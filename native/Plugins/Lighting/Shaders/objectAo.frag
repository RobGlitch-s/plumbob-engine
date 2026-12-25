#version 450
#extension GL_GOOGLE_include_directive : require
#include "lot.glsl"

layout(set = 2, binding = 0) uniform sampler2D closedKeyMap;
layout(set = 2, binding = 1) uniform sampler2D liftMap;
layout(set = 2, binding = 2) uniform sampler2D simMaskMap;
#include "ambientUniforms.glsl"
layout(location = 0) out vec4 color;

const float DEPTH_UNIT = 27.712813;
const float NO_KEY = -9000.0;
const int TAP_COUNT = 40;
const float RADIUS = 30.0;
const float FALLOFF = 14.0;
const float LIFT = 2.6;
const float STRENGTH = 1.575;

float depthAt(vec2 at, ivec2 limitPx) {
    vec2 key = texelFetch(closedKeyMap, clamp(ivec2(floor(at)), ivec2(0), limitPx), 0).ba;
    return key.x > NO_KEY ? (key.x + key.y) * DEPTH_UNIT : -1.0e5;
}

vec2 slope(float centre, float before, float after, float before2, float after2, float span) {
    float back = centre - before;
    float ahead = after - centre;
    float bump = min(back, -ahead);
    if (abs(back - ahead) < 1.2) return vec2(0.5 * (back + ahead) / span, bump);
    float backBend = abs(back - (before - before2));
    float aheadBend = abs(ahead - (after2 - after));
    return vec2((backBend < aheadBend ? back : ahead) / span, bump);
}

const vec3 TAPS[TAP_COUNT] = vec3[TAP_COUNT](vec3(0.0187, 0.0000, 0.1205), vec3(-0.0399, 0.0365, 0.1972), vec3(0.0099, -0.1125, 0.3128), vec3(0.1188, 0.1549, 0.4483), vec3(-0.2957, -0.0523, 0.5962), vec3(0.3605, -0.2293, 0.7517), vec3(-0.0191, 0.0712, 0.1168), vec3(-0.0624, -0.1201, 0.1953), vec3(0.2121, 0.0774, 0.2991), vec3(-0.3146, 0.1299, 0.4166), vec3(0.2022, -0.4321, 0.5420), vec3(0.1899, 0.6055, 0.6716), vec3(-0.0992, -0.0575, 0.1134), vec3(0.1961, -0.0431, 0.1859), vec3(-0.1820, 0.2588, 0.2747), vec3(-0.0586, -0.4524, 0.3719), vec3(0.4723, 0.3980, 0.4731), vec3(-0.7983, 0.0330, 0.5754), vec3(0.1110, -0.1105, 0.1060), vec3(-0.0122, 0.2632, 0.1677), vec3(-0.2558, -0.3066, 0.2387), vec3(0.5538, 0.0745, 0.3136), vec3(-0.6069, 0.4222, 0.3890), vec3(0.0254, -0.1128, 0.0569), vec3(0.0997, 0.1739, 0.0923), vec3(-0.3094, -0.0987, 0.1394), vec3(0.4327, -0.1999, 0.1902), vec3(-0.2515, 0.6009, 0.2409), vec3(-0.2864, -0.7962, 0.2889), vec3(0.1259, 0.0662, 0.0446), vec3(-0.2373, 0.0626, 0.0704), vec3(0.2076, -0.3228, 0.0999), vec3(0.0928, 0.5403, 0.1284), vec3(-0.5803, -0.4494, 0.1532), vec3(0.9353, -0.0775, 0.1723), vec3(-0.1172, 0.1267, 0.0274), vec3(0.0014, -0.2901, 0.0390), vec3(0.2951, 0.3253, 0.0483), vec3(-0.6096, -0.0565, 0.0526), vec3(0.6412, -0.4867, 0.0499));

void main() {
    float ambScale = ambient.extent.w > 0.5 ? ambient.extent.w : 1.0;
    vec2 rawPx = termPixel(floor(gl_FragCoord.xy), ambScale);
    color = vec4(1.0);
    if (rawPx.x >= ambient.extent.x + ambScale || rawPx.y >= ambient.extent.y + ambScale || ambient.params.y <= 0.001 || ambient.sunLot.w <= 0.0) return;
    ivec2 limitPx = max(ivec2(ambient.extent.xy) - 1, ivec2(0));
    ivec2 fullPx = clamp(ivec2(floor(rawPx)), ivec2(0), limitPx);
    vec2 closedKey = texelFetch(closedKeyMap, fullPx, 0).rg;
    if (closedKey.x <= NO_KEY) return;

    float snowCap = 0.0;
    if (textureSize(liftMap, 0).x > 1) {
        vec4 lift = texelFetch(liftMap, fullPx, 0);
        if (lift.z > 0.5 || lift.w >= 0.99) return;
        if (lift.z < -0.002) snowCap = clamp(-lift.z, 0.0, 1.0);
    }
    vec2 pixel = vec2(fullPx) + 0.5;
    if (textureSize(simMaskMap, 0).x > 1 && texture(simMaskMap, pixel / ambient.extent.xy).r > 0.45) return;

    float scale = max(ambient.view.z, 0.25);
    float span = 4.5;
    float spanPx = span * scale;
    float z = (closedKey.x + closedKey.y) * DEPTH_UNIT;
    vec2 acrossX = slope(z, depthAt(pixel - vec2(spanPx, 0.0), limitPx), depthAt(pixel + vec2(spanPx, 0.0), limitPx),
                      depthAt(pixel - vec2(2.0 * spanPx, 0.0), limitPx), depthAt(pixel + vec2(2.0 * spanPx, 0.0), limitPx), span);
    vec2 acrossY = slope(z, depthAt(pixel - vec2(0.0, spanPx), limitPx), depthAt(pixel + vec2(0.0, spanPx), limitPx),
                      depthAt(pixel - vec2(0.0, 2.0 * spanPx), limitPx), depthAt(pixel + vec2(0.0, 2.0 * spanPx), limitPx), span);
    float solid = 1.0 - smoothstep(1.0, 5.0, max(acrossX.y, acrossY.y));
    vec2 tilt = clamp(vec2(acrossX.x, acrossY.x), -4.0, 4.0) * solid;
    vec3 normal = normalize(vec3(-tilt, 1.0));
    vec3 lifted = vec3(0.0, 0.0, z) + normal * LIFT;

    ivec2 cell = ivec2(mod(floor((pixel - ambient.view.xy) / ambScale), 4.0));
    int order = cell.x + 4 * cell.y;
    float turn = (float((order * 7) & 15) + 0.5) / 16.0;
    float stride = (float((order * 11 + 5) & 15) + 0.5) / 16.0;
    float reach = RADIUS * mix(0.6933333, 0.9966667, stride);
    float spin = turn * 6.2831853;
    float k = 1.0 / (1.0 + normal.z);
    vec3 t0 = vec3(1.0 - normal.x * normal.x * k, -normal.x * normal.y * k, -normal.x);
    vec3 b0 = vec3(-normal.x * normal.y * k, 1.0 - normal.y * normal.y * k, -normal.y);
    vec3 tangent = cos(spin) * t0 + sin(spin) * b0;
    vec3 bitangent = cos(spin) * b0 - sin(spin) * t0;
    float hits = 0.0;
    for (int i = 0; i < TAP_COUNT; i++) {
        vec3 tap = TAPS[i] * reach;
        vec3 at = lifted + tangent * tap.x + bitangent * tap.y + normal * tap.z;
        float over = depthAt(pixel + at.xy * scale, limitPx) - at.z;
        hits += smoothstep(0.0, 2.0, over) * smoothstep(0.0, 1.0, FALLOFF / max(over, 1e-3));
    }
    float occ = clamp(hits / float(TAP_COUNT) * STRENGTH, 0.0, 0.85) * (1.0 - snowCap) * mix(0.3, 1.0, solid);
    color = vec4(1.0 - occ, 0.0, 0.0, 1.0);
}
