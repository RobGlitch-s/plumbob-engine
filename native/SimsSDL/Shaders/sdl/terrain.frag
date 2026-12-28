#version 450
layout(location = 0) in vec4 inColor;
layout(location = 1) in vec2 inCoordinate;
layout(location = 2) in vec4 inLight;
layout(location = 3) in vec4 inDark;
layout(location = 4) in vec4 inTint;
layout(location = 5) in float inGrass;
layout(location = 6) flat in vec4 inDetail;
layout(location = 0) out vec4 color;

uint hash(ivec2 point, uint salt) {
    uint value = uint(point.x) * 0x8da6b343u ^ uint(point.y) * 0xd8163841u ^ salt * 0xcb1ab31fu;
    value ^= value >> 16; value *= 0x7feb352du;
    value ^= value >> 15; value *= 0x846ca68bu;
    value ^= value >> 16;
    return value;
}

vec3 toLinear(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c)); }

void main() {
    int detail = int(inDetail.x + 0.5);
    int zoom = clamp(int(inDetail.y + 0.5), 1, 3);
    vec2 artCoord = inCoordinate * float(1 << zoom) * 0.25;
    ivec2 pixel = ivec2(floor(artCoord));
    vec2 fw = fwidth(artCoord);
    gl_FragDepth = 1.0;
    float depthSlope = clamp(dFdy(inDark.a) / dFdy(inCoordinate.y), -0.0005, 0.0);
    vec2 edgeRate = max(-dFdy(inColor.xy) / dFdy(inCoordinate.y), vec2(0.00001));
    vec2 edge = inColor.xy / edgeRate;
    float lawnDistance = inLight.a < 0.0 ? min(edge.x, edge.y) : 0.0;
    float ditherWeight = 1.0 - smoothstep(0.95, 1.85, max(fw.x, fw.y));
    int column = pixel.x & 3;
    float shade = ((pixel.y & 1) == 0 ? (column == 1 ? -8.0 : column == 3 ? -6.0 : 0.0)
                                      : (column == 0 ? -6.0 : column == 2 ? -8.0 : 0.0)) * ditherWeight;
    if (detail > 0) {
        float value = 127.0 - floor(inGrass * 255.0 + 0.5);
        float low = detail == 1 ? 300.0 : 500.0;
        float high = detail == 1 ? 800.0 : 1200.0;
        float count = value >= 85.0 ? high : value <= -73.0 ? low : floor(low + (high - low) * (value + 73.0) / 158.0);
        if (zoom == 1) count = floor(count / 4.0);
        float tile = float(16 << zoom);
        float coverage = 1.0 - exp(-count / (tile * tile * 0.25));
        int tallest = zoom == 3 ? 4 : 1;
        for (int below = tallest - 1; below >= 0; below--) {
            ivec2 start = pixel + ivec2(0, below);
            if (float(hash(start, 1u) & 0xffffffu) >= coverage * 16777216.0) continue;
            uint random = hash(start, 2u);
            int height = tallest > 1 ? tallest - int(random % uint(tallest / 2)) : tallest;
            if (value <= -73.0) height = max(1, height - 1);
            if (below >= height) continue;
            uint spread = (random >> 8) % 31u;
            shade = ((random >> 16) & 1u) == 1u ? 30.0 - float(spread) : 30.0 + float(spread);
            if (zoom == 3 && value > -73.0) {
                shade = clamp(shade + 12.0 - 20.0 * float(below) / float(height - 1), 0.0, 60.0);
                float rise = (float(below) + 0.5) * 0.5;
                float rootDistance = (float(start.y + 1) - artCoord.y) * 0.5;
                if (inDark.a < 0.999 && rootDistance >= lawnDistance) {
                    float bladeDepth = inDark.a + rise * (depthSlope - 0.003 * 0.81649658 / 40.0);
                    gl_FragDepth = mix(inDetail.z, inDetail.w, clamp(bladeDepth, 0.0, 1.0));
                }
            }
            break;
        }
    }
    vec3 ramp = clamp(inLight.rgb + (inDark.rgb - inLight.rgb) * shade / 128.0, 0.0, 1.0);
    color = vec4(toLinear(floor(ramp * 255.0 + 0.5) / 255.0) * inTint.rgb, 1.0);
}
