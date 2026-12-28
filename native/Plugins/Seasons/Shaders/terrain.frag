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

float rand01(ivec2 point, uint salt) {
    return float(hash(point, salt) & 0x00ffffffu) * (1.0 / 16777216.0);
}

vec3 toLinear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c));
}

void main() {
    int detail = int(inDetail.x + 0.5);
    int zoom = clamp(int(inDetail.y + 0.5), 1, 3);
    gl_FragDepth = 1.0;

    float value = 127.0 - inGrass * 255.0;
    float growth = clamp((value + 73.0) / 158.0, 0.0, 1.0);

    // Keep Sims 1's exact hill lighting and soil-to-grass vertex harmony, with only a subtle clean green lift
    // where the vertex itself is healthy green lawn (0% effect on brown soil, sand, or snow terrain).
    float greenness = smoothstep(0.005, 0.032, inLight.g - inLight.r)
                    * smoothstep(0.08, 0.18, inLight.g - inLight.b) * growth;
    vec3 lightCol = clamp(mix(inLight.rgb, inLight.rgb * vec3(0.95, 1.04, 0.96) + vec3(0.0, 0.010, 0.002), 0.60 * greenness), 0.0, 1.0);
    vec3 darkCol  = clamp(mix(inDark.rgb,  inDark.rgb  * vec3(0.93, 1.03, 0.96), 0.60 * greenness), 0.0, 1.0);

    if (detail <= 0) {
        color = vec4(toLinear(lightCol) * inTint.rgb, 1.0);
        return;
    }

    float count = detail == 1 ? mix(300.0, 800.0, growth) : mix(500.0, 1200.0, growth);
    float density = count / 1024.0;
    float cell = zoom == 1 ? 2.0 : 1.0;
    vec2 p = inCoordinate / cell;
    vec2 fw = fwidth(p);
    float depthSlope = clamp(dFdy(inDark.a) / dFdy(inCoordinate.y), -0.0005, 0.0);
    vec2 edgeRate = max(-dFdy(inColor.xy) / dFdy(inCoordinate.y), vec2(0.00001));
    vec2 edge = inColor.xy / edgeRate;
    float lawnDistance = inLight.a < 0.0 ? min(edge.x, edge.y) : 0.0;

    ivec2 grainCell = ivec2(floor(inCoordinate * 1.5));
    float fineGrain = (rand01(grainCell, 91u) - 0.5) * 0.045;
    float bedShade = 0.12 * density + fineGrain;
    vec3 turfSrgb = clamp(mix(lightCol, darkCol, bedShade), 0.0, 1.0);

    float bladeLod = 1.0 - smoothstep(0.7, 1.4, fw.x);
    float granLod = 1.0 - smoothstep(0.85, 1.75, max(fw.x, fw.y));
    float snowOrSand = smoothstep(0.24, 0.34, inLight.b) * smoothstep(0.10, 0.20, inDark.b);
    float bareSoil = smoothstep(0.16, 0.23, (inLight.r - inLight.g) / max(inLight.r, 0.05))
                   * smoothstep(0.05, 0.15, inLight.r - inLight.b);
    float granularTerrain = max(snowOrSand, bareSoil);
    if (granularTerrain < 0.99) {
        float grain = rand01(ivec2(floor(p)), 17u);
        float coverage = 1.0 - exp(-density);
        float fleck = grain < coverage ? rand01(ivec2(floor(p)), 18u) * 0.47 : fineGrain;
        vec3 shortGrass = mix(turfSrgb, mix(lightCol, darkCol, fleck), 0.68);
        if (zoom < 3) {
            turfSrgb = shortGrass;
        } else {
            int baseX = int(floor(p.x));
            float aa = max(fw.x * 0.48, 0.07);
            float flow = 0.13 * sin(p.x * 0.085 + 0.75 * sin(p.y * 0.105));
            float second = detail == 2 ? density * 0.30 * growth : 0.0;
            float closestRise = 0.0;
            for (int i = -1; i <= 1; i++) {
                int column = baseX + i;
                float shift = rand01(ivec2(column, 0), 73u);
                int row = int(floor(p.y + shift));
                for (int dy = 0; dy <= 2; dy++) {
                    ivec2 rc = ivec2(column, row + dy);
                    for (int b = 0; b < detail; b++) {
                        uint salt = uint(b) * 37u;
                        if (rand01(rc, 1u + salt) >= (b == 0 ? density - second : second)) continue;
                        float rise = float(rc.y) + rand01(rc, 3u + salt) - shift - p.y;
                        float h = mix(1.5, 2.0, rand01(rc, 4u + salt)) * mix(0.72, 1.0, smoothstep(0.0, 0.45, growth));
                        if (rise <= 0.0 || rise >= h) continue;
                        float t = rise / h;
                        float lean = (rand01(rc, 5u + salt) - 0.5) * 0.36 + flow;
                        float spineX = float(rc.x) + rand01(rc, 2u + salt) + lean * t * t;
                        float halfW = mix(0.34, 0.10, t * t);
                        float cov = 1.0 - smoothstep(halfW - aa, halfW + aa, abs(p.x - spineX));
                        if (cov <= 0.005) continue;
                        float shade = mix(0.06, 0.43, rand01(rc, 6u + salt)) + 0.14 - 0.26 * t;
                        turfSrgb = mix(turfSrgb, mix(lightCol, darkCol, shade), cov);
                        if (cov * bladeLod * (1.0 - granularTerrain) > 0.5 && rise > closestRise)
                            closestRise = rise;
                    }
                }
            }
            turfSrgb = mix(shortGrass, turfSrgb, bladeLod);
            if (closestRise > 0.125 && closestRise >= lawnDistance && inDark.a < 0.999) {
                float bladeDepth = inDark.a + closestRise * (depthSlope - 0.003 * 0.81649658 / 40.0);
                gl_FragDepth = mix(inDetail.z, inDetail.w, clamp(bladeDepth, 0.0, 1.0));
            }
        }
    }
    if (granularTerrain > 0.01) {
        ivec2 gPix = ivec2(floor(inCoordinate * 2.0));
        ivec2 gCoarse = ivec2(floor(inCoordinate * 1.0));
        float g1 = rand01(gPix, 131u);
        float g2 = rand01(gCoarse, 157u);
        float gBlend = mix(0.06, mix(0.02, 0.12, 0.55 * g1 + 0.45 * g2), granLod);
        vec3 granularSrgb = clamp(mix(lightCol, darkCol, gBlend * mix(0.75, 1.05, 1.0 - growth)), 0.0, 1.0);
        turfSrgb = mix(turfSrgb, granularSrgb, granularTerrain);
    }

    color = vec4(toLinear(turfSrgb) * inTint.rgb, 1.0);
}
