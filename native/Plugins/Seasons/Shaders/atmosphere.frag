#version 450
#extension GL_GOOGLE_include_directive : require

#include "lot.glsl"
#include "ambientUniforms.glsl"
layout(set = 2, binding = 0) uniform sampler2D ambientMap;  // the ambient term; its alpha is 1 less the standing water
layout(set = 2, binding = 1) uniform sampler2D depthMap;
layout(set = 2, binding = 2) uniform sampler2D groundMap;
layout(set = 2, binding = 3) uniform sampler2D overheadMap;
layout(set = 2, binding = 4) uniform sampler2D trailMap;
layout(set = 2, binding = 5) uniform sampler2D outFloraMap;
layout(set = 2, binding = 6) uniform sampler2D indoorMap;
layout(set = 2, binding = 7) uniform sampler2D surMask;
layout(location = 0) out vec4 color;
#include "lotSurface.glsl"
#include "architecture.glsl"

float exposedAt(vec2 pixel) {
    float depth = texelFetch(depthMap, ivec2(pixel), 0).r;
    bool terrain = depth >= 1.0;
    if (terrain) depth = texelFetch(groundMap, ivec2(pixel), 0).r;
    if (depth >= 1.0) return 1.0;
    vec3 point = lotPoint((pixel - ambient.view.xy) / ambient.view.z,
        (0.62 - depth) / 0.003 + (terrain ? ambient.view.w : 0.0), terrain, ambient.frame.xy);
    return architecturalExposure(point);
}

const vec3 WORLD_UP = vec3(0.0, -0.8660254, 0.5);

vec4 atmosPosAt(vec2 px) {
    vec2 cpx = clamp(px, vec2(0.5), ambient.extent.xy - 0.5);
    vec2 sc = (cpx - ambient.view.xy) / max(ambient.view.z, 0.25);
    float d = texelFetch(depthMap, ivec2(cpx), 0).r;
    if (d < 1.0) return vec4(sc, (0.62 - d) / 0.003, 0.0);
    float g = texelFetch(groundMap, ivec2(cpx), 0).r;
    if (g < 1.0) return vec4(sc, (0.62 - g) / 0.003 + ambient.view.w, 0.5);
    return vec4(sc, -1.0e5, 1.0);
}

float atmosMeshKey(vec4 pos) {
    if (pos.w < 0.25) return pos.z;
    if (pos.w < 0.75) {
        vec3 lp = lotPoint(pos.xy, pos.z, true, ambient.frame.xy);
        return lp.x + lp.y + 0.8 * lp.z;
    }
    return -1.0e5;
}

// Planar exposed-roof detector pointing into the upper hemisphere so bottom eave pixels match while
// indoor-poking lower-story roof shingles, walls, windows, trees, and covered surfaces are rejected.
bool isExposedRoofAt(vec2 px, float scale, out float outKey) {
    outKey = -1.0e5;
    vec4 c = atmosPosAt(px);
    if (c.w > 0.25) return false;
    vec3 lot = lotPoint(c.xy, c.z, false, ambient.frame.xy);
    if (lot.z - terrainBaseAt(lot.xy, lot.z) <= STORY_HEIGHT + 0.05) return false;
    if (architecturalExposure(lot + vec3(0.0, 0.0, 0.45)) <= 0.5) return false;

    vec3 v0 = vec3(c.xy, c.z * DEPTH_UNIT);
    vec2 maxPx = ambient.extent.xy - 0.5;
    float rP = max(2.0, 6.0 * scale);
    float wP = max(0.8, 1.5 * scale);
    const vec2 PITCH_DIRS[5] = vec2[5](
        vec2(-0.8944272, -0.4472136),
        vec2( 0.8944272, -0.4472136),
        vec2(-0.7071068, -0.7071068),
        vec2( 0.7071068, -0.7071068),
        vec2( 0.0,       -1.0)
    );
    for (int i = 0; i < 5; i++) {
        vec2 dir = PITCH_DIRS[i];
        vec2 perp = vec2(-dir.y, dir.x);
        vec2 pML = px + dir * (0.5 * rP) + perp * (0.5 * wP);
        vec2 pMR = px + dir * (0.5 * rP) - perp * (0.5 * wP);
        vec2 pT  = px + dir * rP;
        vec2 pL  = px + dir * rP + perp * wP;
        vec2 pR  = px + dir * rP - perp * wP;
        if (any(lessThan(pML, vec2(0.5))) || any(greaterThan(pML, maxPx)) ||
            any(lessThan(pMR, vec2(0.5))) || any(greaterThan(pMR, maxPx)) ||
            any(lessThan(pT,  vec2(0.5))) || any(greaterThan(pT,  maxPx)) ||
            any(lessThan(pL,  vec2(0.5))) || any(greaterThan(pL,  maxPx)) ||
            any(lessThan(pR,  vec2(0.5))) || any(greaterThan(pR,  maxPx))) continue;
        vec4 qL = atmosPosAt(pL);
        vec3 vL = vec3(qL.xy, qL.z * DEPTH_UNIT);
        if (qL.w >= 0.25 || abs(vL.z - v0.z) >= 22.0) continue;
        vec4 qR = atmosPosAt(pR);
        vec3 vR = vec3(qR.xy, qR.z * DEPTH_UNIT);
        if (qR.w >= 0.25 || abs(vR.z - v0.z) >= 22.0 || abs(vL.z - vR.z) >= 7.5) continue;
        vec3 cr = cross(vL - v0, vR - v0);
        float crLen = length(cr);
        if (crLen <= 1.0) continue;
        vec3 nW = cr / crLen;
        if (nW.z < 0.0) nW = -nW;
        float wFacing = dot(nW, WORLD_UP);
        if (wFacing <= 0.32 || wFacing >= 0.90 || nW.z <= 0.35 || abs(nW.x) <= 0.15) continue;
        vec4 qT = atmosPosAt(pT);
        vec3 vT = vec3(qT.xy, qT.z * DEPTH_UNIT);
        if (qT.w >= 0.25 || abs(vT.z - v0.z) >= 22.0 || abs(dot(vT - v0, nW)) / nW.z >= 0.55) continue;
        vec4 qML = atmosPosAt(pML);
        vec3 vML = vec3(qML.xy, qML.z * DEPTH_UNIT);
        if (qML.w >= 0.25 || abs(vML.z - v0.z) >= 14.0 || abs(dot(vML - v0, nW)) / nW.z >= 0.55) continue;
        vec4 qMR = atmosPosAt(pMR);
        vec3 vMR = vec3(qMR.xy, qMR.z * DEPTH_UNIT);
        if (qMR.w >= 0.25 || abs(vMR.z - v0.z) >= 14.0 || abs(dot(vMR - v0, nW)) / nW.z >= 0.55) continue;
        outKey = c.z;
        return true;
    }
    float rF = max(6.0, 20.0 * scale);
    float wF = max(3.0, 9.0 * scale);
    const vec2 FLAT_DIRS[2] = vec2[2](vec2(-0.7071068, -0.7071068), vec2(0.7071068, -0.7071068));
    for (int i = 0; i < 2; i++) {
        vec2 dir = FLAT_DIRS[i];
        vec2 perp = vec2(-dir.y, dir.x);
        vec2 pML = px + dir * (0.5 * rF) + perp * (0.5 * wF);
        vec2 pMR = px + dir * (0.5 * rF) - perp * (0.5 * wF);
        vec2 pT  = px + dir * rF;
        vec2 pL  = px + dir * rF + perp * wF;
        vec2 pR  = px + dir * rF - perp * wF;
        if (any(lessThan(pML, vec2(0.5))) || any(greaterThan(pML, maxPx)) ||
            any(lessThan(pMR, vec2(0.5))) || any(greaterThan(pMR, maxPx)) ||
            any(lessThan(pT,  vec2(0.5))) || any(greaterThan(pT,  maxPx)) ||
            any(lessThan(pL,  vec2(0.5))) || any(greaterThan(pL,  maxPx)) ||
            any(lessThan(pR,  vec2(0.5))) || any(greaterThan(pR,  maxPx))) continue;
        vec4 qL = atmosPosAt(pL);
        vec3 vL = vec3(qL.xy, qL.z * DEPTH_UNIT);
        if (qL.w >= 0.25 || abs(vL.z - v0.z) >= 48.0) continue;
        vec4 qR = atmosPosAt(pR);
        vec3 vR = vec3(qR.xy, qR.z * DEPTH_UNIT);
        if (qR.w >= 0.25 || abs(vR.z - v0.z) >= 48.0 || abs(vL.z - vR.z) >= 20.0) continue;
        vec3 cr = cross(vL - v0, vR - v0);
        float crLen = length(cr);
        if (crLen <= 1.0) continue;
        vec3 nW = cr / crLen;
        if (nW.z < 0.0) nW = -nW;
        float wFacing = dot(nW, WORLD_UP);
        if (wFacing < 0.92 || nW.z <= 0.35) continue;
        vec4 qT = atmosPosAt(pT);
        vec3 vT = vec3(qT.xy, qT.z * DEPTH_UNIT);
        if (qT.w >= 0.25 || abs(vT.z - v0.z) >= 48.0 || abs(dot(vT - v0, nW)) / nW.z >= 0.80) continue;
        vec4 qML = atmosPosAt(pML);
        vec3 vML = vec3(qML.xy, qML.z * DEPTH_UNIT);
        if (qML.w >= 0.25 || abs(vML.z - v0.z) >= 28.0 || abs(dot(vML - v0, nW)) / nW.z >= 0.80) continue;
        vec4 qMR = atmosPosAt(pMR);
        vec3 vMR = vec3(qMR.xy, qMR.z * DEPTH_UNIT);
        if (qMR.w >= 0.25 || abs(vMR.z - v0.z) >= 28.0 || abs(dot(vMR - v0, nW)) / nW.z >= 0.80) continue;
        outKey = c.z;
        return true;
    }
    return false;
}

float paneTransmission(vec3 point, int room, int row) {
    vec2 at = point.xy + ambient.frame.w;
    ivec2 tile = ivec2(floor(at));
    if (maskCatAt(tile, 0, row) >= 2) return 0.0;
    float transmission = 0.0;
    for (int i = 0; i < 4; i++) {
        ivec2 axis = i < 2 ? ivec2(1, 0) : ivec2(0, 1);
        ivec2 stepToRoom = (i & 1) == 0 ? axis : -axis;
        ivec2 edge = tile + max(stepToRoom, ivec2(0));
        if ((maskCatAt(edge, 4, row) & (i < 2 ? 0x40 : 0x80)) == 0) continue;
        if ((maskCatAt(tile + stepToRoom, 0, row) >> 1) != room) continue;
        float height = point.z - floorAt(tile + stepToRoom, row, ambient.contact.w);
        float pane = smoothstep(0.0, 0.9, height) * (1.0 - smoothstep(2.1, 2.8, height));
        vec2 delta = at - vec2(tile) - 0.5 - 0.5 * vec2(stepToRoom);
        transmission = max(transmission, pane * (1.0 - smoothstep(0.05, 0.95, dot(delta, delta))));
    }
    return transmission;
}

vec3 classicRainLight(vec3 point) {
    vec3 light = ambient.outdoorTint.rgb * (1.0 - 0.20 * ambient.clouds.x - 0.10 * ambient.weather.x);
    for (int i = 0; i < MAX_LAMPS; i++) {
        if (i >= int(ambient.lamp.x)) break;
        vec4 lamp = ambient.lamps[i];
        vec3 pos = lotPoint(lamp.xy, lamp.z, false, ambient.frame.xy);
        vec3 delta = pos - point;
        float d2 = dot(delta, delta);
        if (d2 >= 12.25) continue;
        ivec2 tile = ivec2(floor(pos.xy + ambient.frame.w));
        int row = max(0, int(floor((pos.z - floorAt(tile, 0, pos.z) + 0.1) / STORY_HEIGHT)));
        int room = maskCatAt(tile, 0, row) >> 1;
        float visible = room == 0 ? 1.0 : paneTransmission(point, room, row);
        float power = visible * abs(lamp.w) * (1.0 - smoothstep(0.0, 12.25, d2)) / (1.0 + 0.38 * d2);
        light += (lamp.w < 0.0 ? FIRE_COLOR : vec3(1.0, 0.64, 0.32)) * power;
    }
    return light;
}

float lampWarmth(vec3 light) {
    float moon = ambient.params.y * ambient.weather.w;
    return smoothstep(0.012, 0.105, light.r - light.b * (1.0 - 0.56 * moon));
}

vec4 rainLight(vec3 light, float flash) {
    float warm = lampWarmth(light);
    float energy = clamp(dot(light, LUMA) + 0.28 * warm + flash, 0.0, 1.0);
    vec3 cool = mix(vec3(0.77, 0.87, 0.96), vec3(0.43, 0.58, 0.82), ambient.weather.w);
    vec3 tint = mix(cool, vec3(1.0, 0.66, 0.31), warm);
    vec3 glint = tint * (0.095 + 0.48 * energy + 0.63 * light);
    return vec4(min(glint, vec3(1.2)) + vec3(0.72, 0.81, 1.0) * flash,
                0.55 + 0.45 * smoothstep(0.04, 0.62, energy));
}

vec3 fallingLight(vec3 drop, vec3 localLight) {
    if (ambient.params.y < 0.01) return classicRainLight(drop);
    float base = terrainBaseAt(drop.xy, ambient.contact.w);
    float height = max(0.0, drop.z - base);
    float low = 1.0 - smoothstep(0.5, 3.2, height);
    vec3 sky = mix(vec3(0.72, 0.76, 0.82), vec3(0.09, 0.12, 0.18), ambient.weather.w);
    float bounce = lampWarmth(localLight);
    vec3 light = mix(sky, localLight, 0.52 + 0.48 * max(low, bounce));
    if (low <= 0.0) return light;
    vec2 foot = sceneOf(vec3(drop.xy, base)) * ambient.view.z + ambient.view.xy;
    if (all(greaterThanEqual(foot, vec2(0.0))) && all(lessThan(foot, ambient.extent.xy))
        && texelFetch(depthMap, ivec2(foot), 0).r >= 1.0) {
        float scale = ambient.extent.w;
        vec2 shift = mod(floor(ambient.view.xy + 0.5), scale);
        ivec2 uv = clamp(ivec2((foot - shift) / scale), ivec2(0), textureSize(ambientMap, 0) - 1);
        vec3 below = texelFetch(ambientMap, uv, 0).rgb * 2.0;
        light = mix(light, below, low * mix(0.64, 0.12, bounce));
    }
    return light;
}

// Sparse animated rain droplets dripping from visible outer rooftop eaves (in lot-anchored drip columns).
vec4 rooftopEaveDroplets(vec2 pixel, vec2 q, float scale, float time, float dripDrive, vec3 localLight, float flash) {
    float zoomFade = smoothstep(0.45, 0.90, scale);
    if (zoomFade <= 0.01 || ambient.sunLot.w <= 0.0) return vec4(0.0);

    const float COL_SPACING = 18.0;
    float colX = q.x - ambient.frame.x;
    float colId = floor(colX / COL_SPACING);
    float colHash = hash12(vec2(colId, 47.3));
    float spoutSceneX = (colId + 0.18 + 0.64 * colHash) * COL_SPACING + ambient.frame.x;
    float dxScene = q.x - spoutSceneX;
    if (abs(dxScene) > 1.8) return vec4(0.0);

    float spoutPxX = ambient.view.x + spoutSceneX * scale;
    if (spoutPxX < 2.0 || spoutPxX >= ambient.extent.x - 2.0) return vec4(0.0);

    vec4 cHere = atmosPosAt(pixel);
    float keyPixel = atmosMeshKey(cHere);

    bool found = false;
    float foundDy = 0.0;
    float eaveKey = 0.0;
    for (int i = 0; i <= 13; i++) {
        float dy = 1.0 + 4.0 * float(i);
        float candY = pixel.y - dy * scale;
        if (candY < 2.0) break;
        vec4 cUp = atmosPosAt(vec2(spoutPxX, candY));
        if (cUp.w < 0.25 && cUp.z > keyPixel + 0.02 * dy + 0.12) {
            float candKey = 0.0;
            if (isExposedRoofAt(vec2(spoutPxX, candY), scale, candKey)) {
                found = true;
                foundDy = dy;
                eaveKey = candKey;
                break;
            }
        }
    }
    if (!found) return vec4(0.0);

    float lo = max(0.0, foundDy - 4.0);
    float hi = foundDy;
    for (int k = 0; k < 3; k++) {
        float mid = 0.5 * (lo + hi);
        float candKey = 0.0;
        if (isExposedRoofAt(vec2(spoutPxX, pixel.y - mid * scale), scale, candKey)) {
            hi = mid;
            eaveKey = candKey;
        } else {
            lo = mid;
        }
    }
    float eaveDy = hi;

    // Require clear non-roof overhang drop directly below the detected lip so seams, ridges, and back edges never drip.
    vec2 belowPx1 = vec2(spoutPxX, pixel.y - (eaveDy - 3.5) * scale);
    vec2 belowPx2 = vec2(spoutPxX, pixel.y - (eaveDy - 7.0) * scale);
    float dummyKey = 0.0;
    if (isExposedRoofAt(belowPx1, scale, dummyKey) || isExposedRoofAt(belowPx2, scale, dummyKey)) return vec4(0.0);
    float belowKey = atmosMeshKey(atmosPosAt(belowPx1));
    if (eaveKey - belowKey <= 0.16) return vec4(0.0);

    float fallDist = eaveDy;
    float keyDrop = eaveKey - 0.02 * fallDist;
    if (keyDrop <= keyPixel + 0.12) return vec4(0.0);

    float eaveSceneY = q.y - fallDist;
    float eaveBucket = floor((eaveSceneY - ambient.frame.y) / 16.0);
    float spoutSeed = hash12(vec2(colId, eaveBucket + 19.3));
    if (spoutSeed > 0.32 + 0.38 * dripDrive) return vec4(0.0);

    float period = 1.85 * (0.72 + 0.65 * hash12(vec2(colId + 11.7, eaveBucket + 71.1)));
    float phaseOff = hash12(vec2(colId + 37.1, eaveBucket + 5.9));
    float phase = fract(time / period + phaseOff);

    bool hanging = phase < 0.20;
    float dropY = 0.0;
    float rx = 0.0;
    float ry = 0.0;
    float fade = 0.0;
    if (hanging) {
        float swell = smoothstep(0.0, 0.18, phase);
        dropY = 0.55 + 0.75 * swell * swell;
        rx = mix(0.28, 0.44, swell);
        ry = mix(0.45, 0.95, swell);
        fade = swell;
    } else if (phase < 0.84) {
        float t = (phase - 0.20) / 0.64;
        dropY = 1.3 + 46.0 * t * t;
        rx = mix(0.40, 0.28, t);
        ry = mix(1.40, 4.40, t);
        fade = 1.0 - smoothstep(0.72, 1.0, t);
    } else {
        return vec4(0.0);
    }

    // Ensure at least a crisp hairline half-width at Medium/Far zoom so droplets never vanish sub-pixel.
    float effRx = max(rx, 0.36 / scale);
    float dropX = clamp(ambient.tone.y * dropY * 0.05, -0.5, 0.5);
    vec2 rel = vec2(dxScene - dropX, fallDist - dropY);
    float vPos = clamp(rel.y / max(ry, 0.2), -1.0, 1.0);
    float taper = rel.y < 0.0 ? mix(1.0, 0.38, -vPos) : mix(1.0, 0.82, vPos);
    float d = length(vec2(rel.x / max(effRx * taper, 0.14), rel.y / max(ry, 0.2)));
    float aa = 0.50 / scale;
    float body = (1.0 - smoothstep(1.0 - aa, 1.0 + aa, d)) * fade * zoomFade;
    if (body <= 0.005) return vec4(0.0);

    float tailGrad = hanging ? mix(0.55, 1.0, smoothstep(-0.85, 0.55, vPos))
                             : smoothstep(-1.0, 0.45, vPos);
    float coreGrad = 1.0 - smoothstep(0.15, 0.98, d);
    vec2 glintPos = vec2(rel.x / max(effRx * 0.72, 0.14), (rel.y - ry * 0.32) / max(ry * 0.48, 0.18));
    float glint = exp(-dot(glintPos, glintPos) * 2.4) * body;
    float rim = smoothstep(0.55, 0.98, d) * body;

    vec3 drop = lotPoint(q, keyDrop, false, ambient.frame.xy);
    vec4 dripShade = rainLight(fallingLight(drop, localLight), flash);
    float streakCover = body * tailGrad * (0.14 + 0.10 * dripDrive) * (0.65 + 0.35 * coreGrad);
    float glintCover = glint * (0.14 + 0.08 * dripDrive);
    float darkRim = rim * (0.08 + 0.04 * dripDrive);

    vec3 waterCol = vec3(0.66, 0.74, 0.84) * dripShade.rgb;
    vec3 glintCol = vec3(0.80, 0.86, 0.94) * dripShade.rgb;
    vec3 premulRgb = waterCol * streakCover + glintCol * glintCover;
    float outAlpha = clamp(streakCover + glintCover + darkRim, 0.0, 0.38);
    return vec4(premulRgb, outAlpha) * dripShade.a;
}

vec4 rainMist(vec2 pixel, vec3 point, float rain, float time, vec3 light) {
    if (ambient.sunLot.w <= 0.0 || (ambient.params.y > 0.5 && ambient.clouds.y < 0.5))
        return vec4(0.0);
    float rise = max(0.0, point.z - ambient.contact.w);
    float distance = (0.65 * ambient.extent.y - pixel.y) / ambient.view.z - 40.0 * rise;
    float farSide = smoothstep(0.0, 620.0, distance);
    float density = smoothstep(0.10, 0.95, rain) * (0.004 + 0.047 * farSide);
    if (density < 0.0005) return vec4(0.0);
    vec2 field = lotSource(point.xy) * vec2(0.105, 0.15) - time * vec2(0.024, 0.011);
    float veil = density * (0.40 + 0.60 * valueNoise(field)) * (1.0 - 0.65 * lampWarmth(light));
    vec3 mist = mix(vec3(0.40, 0.51, 0.60), vec3(0.045, 0.066, 0.102), ambient.weather.w);
    return vec4(mist, 1.0) * veil;
}

float rainSurface(vec2 camera, float fallback, bool hideCovered) {
    vec2 source = lotSource(camera);
    if (any(lessThan(source, vec2(0.0))) || any(greaterThanEqual(source, ambient.drift.zw))) return fallback;
    ivec2 size = textureSize(overheadMap, 0);
    bool extended = size.y >= 2 * size.x && size.x > 1;
    if (extended) size.y /= 2;
    ivec2 at = min(ivec2(source * vec2(size) / ambient.drift.zw), size - 1);
    ivec4 data = ivec4(texelFetch(overheadMap, at, 0) * 255.0 + 0.5);
    if (data.a == 0) return fallback;
    float base = float(data.g * 256 + data.b - 32768) / 256.0;
    if (hideCovered && (data.r & 1) != 0) return 1e5;
    float top = float(max(0, data.a - 2)) / (extended ? 4.0 : 8.0);
    if ((data.r & (1 | 32)) != 0) top = max(top, STORY_HEIGHT);
    return base + top;
}

vec4 fallingRain(vec2 pixel, float scale, float time, float rain, vec4 surfPos, vec3 localLight, float flash) {
    if (rain <= 0.005 || surfPos.w >= 0.75 || ambient.sunLot.w <= 0.0) return vec4(0.0);
    vec2 scene = surfPos.xy - ambient.frame.xy;
    bool terrain = surfPos.w > 0.25;
    float groundD = surfPos.z;
    if (!terrain) {
        float ground = texelFetch(groundMap, ivec2(pixel), 0).r;
        groundD = ground < 1.0 ? (0.62 - ground) / 0.003 + ambient.view.w
                               : (scene.y + 40.0 * ambient.contact.w) / 16.0;
    }
    float groundZ = (16.0 * groundD - scene.y) / 40.0;
    float wind = clamp(0.16 + ambient.tone.y, -0.42, 0.42);
    const int layers = 5;
    const float maxHeight = 2.6 * STORY_HEIGHT;
    const float spacing = maxHeight * 40.0 / (16.0 * float(layers));
    const float laneWidth = 13.33;
    float first = floor(groundD / spacing) + 1.0;
    float coverage = 0.0;
    float strongest = 0.0;
    vec3 head = vec3(0.0);
    for (int i = 0; i < layers; i++) {
        float plane = first + float(i);
        float depth = plane * spacing;
        float height = (16.0 * depth - scene.y) / 40.0;
        if (!terrain && depth + 0.8 * height <= surfPos.z) continue;
        float layer = hash12(vec2(plane, 3.4));
        float slope = wind * (0.78 + 0.44 * layer);
        float lane = (scene.x + slope * height * 40.0) / laneWidth + layer * 9.7;
        vec2 column = vec2(floor(lane), plane);
        float rate = 6.6 + 3.4 * hash12(column + 7.3);
        float cycle = (height + time * rate) * 0.25 + hash12(column + 32.7);
        float trail = fract(cycle) * 4.0;
        if (trail > 0.98) continue;
        vec2 event = column + vec2(floor(cycle), -floor(cycle) * 0.73);
        trail -= 0.52 * hash12(event + 1.3);
        float size = hash12(event + 19.7);
        float span = 0.20 + 0.25 * size;
        if (trail < 0.0 || trail >= span) continue;
        float density = smoothstep(0.0, 0.14, 0.15 + 0.88 * rain - hash12(event + 34.8));
        if (density <= 0.0) continue;
        float t = trail / span;
        float dx = (fract(lane) - 0.12 - 0.76 * hash12(event + 9.1)) * laneWidth;
        float radius = (0.36 + 0.23 * size) * (1.0 - 0.56 * t) * sqrt(scale);
        float line = 1.0 - smoothstep(max(0.0, radius - 0.60), radius + 0.60, abs(dx) * scale);
        if (line <= 0.005) continue;
        float u = (scene.x - dx + slope * trail * 40.0) / 32.0;
        vec3 drop = vec3(0.5 * (depth + u), 0.5 * (depth - u), height - trail);
        float clearance = drop.z - rainSurface(drop.xy, groundZ, ambient.params.z < 0.5);
        if (clearance <= 0.0) continue;
        // A windblown drop that crossed an eave cannot emerge below it.
        for (int story = 1; story <= int(maxHeight / STORY_HEIGHT); story++) {
            float eave = groundZ + float(story) * STORY_HEIGHT;
            if (drop.z >= eave) continue;
            vec2 upstream = drop.xy - vec2(1.0, -1.0) * (slope * (40.0 / 64.0) * (eave - drop.z));
            if (rainSurface(upstream, groundZ, false) >= eave - 0.06) clearance = 0.0;
        }
        float visibility = smoothstep(0.0, 0.10, clearance)
                         * (1.0 - smoothstep(STORY_HEIGHT, maxHeight, height - groundZ));
        float taper = smoothstep(0.0, 0.12, t) * (1.0 - smoothstep(0.08, 1.0, t));
        float glint = 1.0 - smoothstep(0.0, 0.19, abs(t - 0.19));
        float weight = line * (taper + 0.34 * glint) * visibility * density * (0.50 + 0.50 * size);
        if (weight > strongest) {
            head = drop;
            strongest = weight;
        }
        coverage += weight;
    }
    if (coverage <= 0.002) return vec4(0.0);
    vec4 lit = rainLight(fallingLight(head, localLight), flash);
    float snow = ambient.season.x > 1.5 ? smoothstep(0.02, 0.35, ambient.season.y) * (1.0 - ambient.weather.w) : 0.0;
    vec3 tint = mix(lit.rgb, vec3(0.16, 0.24, 0.38), snow);
    float alpha = min(coverage * mix(0.23, 0.32, rain) * lit.a * smoothstep(0.0, 0.10, rain), 0.42);
    return vec4(tint, mix(0.78, 1.0, snow)) * alpha;
}

vec2 cameraFromLot(vec2 lot) {
    vec2 size = ambient.drift.zw;
    int orientation = int(ambient.clouds.z + 0.5);
    return orientation == 1 ? vec2(size.y - lot.y, lot.x)
         : orientation == 2 ? size - lot
         : orientation == 3 ? vec2(lot.y, size.x - lot.x) : lot;
}

bool pavedGround(vec2 camera, vec2 lot) {
    if (any(lessThan(lot, vec2(1.0))) || any(greaterThanEqual(lot, ambient.drift.zw - 1.0))) {
        float margin = ambient.seasonExtra2.w;
        if (margin <= 0.0) return false;
        ivec2 at = ivec2(floor(lot + margin));
        if (any(lessThan(at, ivec2(0))) || any(greaterThanEqual(at, textureSize(surMask, 0)))) return false;
        int bits = int(texelFetch(surMask, at, 0).r * 255.0 + 0.5);
        bool paved = (bits & (0x10 | 0x40)) != 0;
        bool waterOrSidewalk = (bits & (0x20 | 0x80)) != 0;
        return paved && !waterOrSidewalk;
    }
    ivec2 tile = ivec2(floor(camera + ambient.frame.w));
    return (maskCatAt(tile, 2, 0) & 0xB0) == 0x10;
}

vec4 rainImpacts(vec2 pixel, float scale, float time, float rain, float water, vec4 surfPos, vec3 localLight, float flash) {
    float zoomFade = smoothstep(0.28, 1.45, scale);
    if (zoomFade <= 0.01 || rain <= 0.02 || surfPos.w >= 0.75 || ambient.sunLot.w <= 0.0) return vec4(0.0);
    bool ground = surfPos.w > 0.25;
    vec3 surf = lotPoint(surfPos.xy, surfPos.z, ground, ambient.frame.xy);
    if (!ground && surf.z - terrainBaseAt(surf.xy, surf.z) <= STORY_HEIGHT + 0.05) return vec4(0.0);
    vec2 lot = lotSource(surf.xy);
    float pool = 0.0;
    if (ground && pavedGround(surf.xy, lot))
        pool = ambient.params.y > 0.5 ? water : smoothstep(0.12, 0.85, ambient.weather.y);
    float splash = 0.0;
    float ripple = 0.0;
    float trough = 0.0;
    for (int layer = 0; layer < 2; layer++) {
        float frequency = layer == 0 ? 1.32 : 2.15;
        vec2 g = lot * frequency + float(layer) * vec2(17.3, 9.1);
        vec2 cell = floor(g);
        float seed = hash12(cell + 37.5 * float(layer));
        float phase = time * (1.12 + 0.67 * seed) + seed * 23.7;
        vec2 event = cell + vec2(floor(phase), 41.9 * float(layer));
        if (hash12(event + 3.1) > rain * (0.28 + 0.34 * pool)) continue;
        float t = fract(phase);
        if (t > 0.26 && pool < 0.08) continue;
        vec2 d = fract(g) - 0.33 - 0.34 * vec2(hash12(event + 7.9), hash12(event + 31.4));
        float r = length(d);
        if (r > 0.33) continue;
        vec2 view = cameraFromLot(d) - cameraFromLot(vec2(0.0));
        vec2 iso = vec2(view.x - view.y, view.x + view.y) * 0.707107;
        float aa = frequency / (32.0 * scale);
        float lean = 2.0 * hash12(event + 56.4) - 1.0;
        if (t < 0.26) {
            float hop = t / 0.26;
            float lift = (0.25 + 0.15 * seed) * hop * (1.0 - hop);
            vec2 spray = vec2(iso.x - lean * 0.11 * hop, 0.5 * iso.y + lift);
            spray.x += lean * spray.y * 0.5;
            spray.y *= 0.56 + 0.44 * hop;
            float width = 0.012 * frequency + 0.46 * aa;
            splash += (1.0 - smoothstep(0.0, width, length(spray))) * (1.0 - hop);
        }
        if (pool < 0.08) continue;
        float radius = (0.22 + 0.08 * seed) * (1.0 - (1.0 - t) * (1.0 - t));
        vec2 dir = iso / max(r, 0.001);
        float width = max(0.014 * frequency, aa * (0.76 + 0.64 * abs(dir.y)));
        float rim = 1.0 - smoothstep(0.0, width, abs(r - radius));
        float facing = dot(dir, normalize(vec2(lean * 0.95, 1.0)));
        float arc = smoothstep(0.39, 0.97, abs(facing));
        float fade = smoothstep(0.02, 0.18, t) * (1.0 - smoothstep(0.18, 0.92, t));
        float glint = arc * fade * mix(0.27, 1.0, smoothstep(-0.2, 0.2, facing));
        ripple += rim * glint;
        trough += (1.0 - smoothstep(0.0, width, abs(r - radius + width))) * glint;
    }
    float strength = (0.25 * splash + 0.30 * ripple * pool) * zoomFade;
    float shade = 0.12 * trough * pool * zoomFade;
    if (strength + shade < 0.002) return vec4(0.0);
    if (!ground) {
        float roofKey;
        if (!isExposedRoofAt(pixel, scale, roofKey)) return vec4(0.0);
    }
    vec3 light = ambient.params.y < 0.01 ? classicRainLight(surf) : localLight;
    vec4 lit = rainLight(light, flash);
    float snow = ambient.season.x > 1.5 ? smoothstep(0.02, 0.35, ambient.season.y) * (1.0 - ambient.weather.w) : 0.0;
    vec3 tint = mix(lit.rgb, vec3(0.18, 0.26, 0.40), snow);
    float alpha = min(strength * lit.a * (1.0 + snow), 0.48);
    return vec4(tint * alpha, alpha + shade * (1.0 - alpha));
}

// Keep synchronized with season.frag fallenLeafColorSrgb.
vec3 fallenLeafColorSrgb(float hueSeed, float speciesHue) {
    float s = clamp(hueSeed, 0.0, 1.0);
    float h = clamp(speciesHue, 0.0, 1.0);

    vec3 goldLeaf = s < 0.34 ? mix(vec3(0.945, 0.867, 0.255), vec3(0.898, 0.710, 0.173), s / 0.34)
        : s < 0.72 ? mix(vec3(0.898, 0.710, 0.173), vec3(0.835, 0.565, 0.165), (s - 0.34) / 0.38)
        : mix(vec3(0.835, 0.565, 0.165), vec3(0.686, 0.455, 0.141), (s - 0.72) / 0.28);

    vec3 spellboundLeaf = s < 0.28 ? mix(vec3(0.953, 0.835, 0.235), vec3(0.945, 0.588, 0.145), s / 0.28)
        : s < 0.64 ? mix(vec3(0.945, 0.588, 0.145), vec3(0.894, 0.345, 0.098), (s - 0.28) / 0.36)
        : mix(vec3(0.894, 0.345, 0.098), vec3(0.682, 0.235, 0.082), (s - 0.64) / 0.36);

    vec3 scarletLeaf = s < 0.32 ? mix(vec3(0.949, 0.655, 0.184), vec3(0.890, 0.349, 0.106), s / 0.32)
        : s < 0.70 ? mix(vec3(0.890, 0.349, 0.106), vec3(0.757, 0.208, 0.078), (s - 0.32) / 0.38)
        : mix(vec3(0.757, 0.208, 0.078), vec3(0.545, 0.149, 0.067), (s - 0.70) / 0.30);

    vec3 burgundyLeaf = s < 0.34 ? mix(vec3(0.820, 0.451, 0.459), vec3(0.682, 0.314, 0.325), s / 0.34)
        : s < 0.70 ? mix(vec3(0.682, 0.314, 0.325), vec3(0.549, 0.220, 0.231), (s - 0.34) / 0.36)
        : mix(vec3(0.549, 0.220, 0.231), vec3(0.396, 0.145, 0.157), (s - 0.70) / 0.30);

    if (h < 0.30) return mix(goldLeaf, spellboundLeaf, h / 0.30);
    if (h < 0.62) return mix(spellboundLeaf, scarletLeaf, (h - 0.30) / 0.32);
    if (h < 0.80) return mix(scarletLeaf, burgundyLeaf, (h - 0.62) / 0.18);
    return burgundyLeaf;
}

vec4 treeFallingLeaves(vec2 q, float scale, float time, vec4 surfPos, vec3 localLight) {
    if (ambient.season.x <= 0.5 || ambient.season.x >= 1.5 || ambient.season.y <= 0.25) return vec4(0.0);
    ivec2 trailSize = textureSize(trailMap, 0);
    ivec2 outSize = textureSize(outFloraMap, 0);
    bool hasInTrail = trailSize.x > 4 && abs(texelFetch(trailMap, ivec2(0, 0), 0).a - 0.5) < 0.18;
    bool hasOutFlora = ambient.prevView.w > 0.5 && ambient.prevView.x > 0.0 && outSize.x > 4;
    if (!hasInTrail && !hasOutFlora) return vec4(0.0);

    vec3 surf = surfPos.w < 0.75
        ? lotPoint(surfPos.xy, surfPos.z, surfPos.w > 0.25, ambient.frame.xy)
        : vec3(0.0);
    float surfKey = atmosMeshKey(surfPos);
    float surfGroundFallback = surfPos.w > 0.25 ? surf.z : terrainBaseClamped(surf.xy, ambient.contact.w);
    float refBaseZ = surfPos.w < 0.75 ? terrainBaseAt(surf.xy, surfGroundFallback) : ambient.contact.w;

    float u = (q.x - ambient.frame.x) / 32.0;
    float localY = q.y - ambient.frame.y;
    float midH = refBaseZ + 1.5;
    float midD = (localY + 40.0 * midH) / 16.0;
    vec2 midCam = vec2(0.5 * (midD + u), 0.5 * (midD - u));
    vec2 midLot = lotSource(midCam);
    vec2 lotSize = ambient.drift.zw;

    const float CELL = 3.0;
    vec2 baseCell = floor(midLot / CELL);
    float spawnProb = clamp((ambient.season.y - 0.25) * 0.80, 0.0, 0.55);
    float dayDim = mix(1.0, 0.28, ambient.weather.w);
    vec4 acc = vec4(0.0);

    for (int oy = -1; oy <= 1; oy++) {
        for (int ox = -1; ox <= 1; ox++) {
            vec2 cell = baseCell + vec2(float(ox), float(oy));
            float period = 16.0 + 10.0 * hash12(cell + vec2(17.3, 41.9));
            float phase = hash12(cell + vec2(53.1, 7.7));
            float cycleT = time / period + phase;
            float cycleId = floor(cycleT);
            float cycleFrac = fract(cycleT);

            float rSpawn = hash12(cell * 1.37 + vec2(cycleId * 13.1, 29.7));
            if (rSpawn > spawnProb) continue;

            float fallDur = 3.8 + 1.6 * hash12(cell + vec2(cycleId * 7.3, 61.1));
            float activeFrac = fallDur / period;
            if (cycleFrac >= activeFrac) continue;
            float p = cycleFrac / activeFrac;

            vec2 spawnLot = (cell + vec2(
                hash12(cell + vec2(cycleId * 19.7, 3.1)),
                hash12(cell + vec2(11.3, cycleId * 23.9)))) * CELL;
            bool inLot = spawnLot.x >= -0.5 && spawnLot.y >= -0.5 && spawnLot.x <= lotSize.x + 0.5 && spawnLot.y <= lotSize.y + 0.5;
            vec4 flora = vec4(0.0);
            if (inLot && hasInTrail) {
                vec2 texel = (spawnLot + TRAIL_MARGIN) * TRAIL_TEXELS - 0.5;
                ivec2 tc = ivec2(floor(texel + 0.5));
                if (any(lessThan(tc, ivec2(0))) || any(greaterThanEqual(tc, trailSize))) continue;
                flora = texelFetch(trailMap, tc, 0);
            } else if (hasOutFlora) {
                vec2 texel = (spawnLot + ambient.prevView.yz) * ambient.prevView.x - 0.5;
                ivec2 tc = ivec2(floor(texel + 0.5));
                if (any(lessThan(tc, ivec2(0))) || any(greaterThanEqual(tc, outSize))) continue;
                flora = texelFetch(outFloraMap, tc, 0);
            } else {
                continue;
            }
            if (flora.g < 0.35 || flora.r > 0.35) continue;

            vec2 spawnCam = cameraFromLot(spawnLot);
            float leafBaseZ = terrainBaseAt(spawnCam, refBaseZ);
            float rH = hash12(cell + vec2(cycleId * 31.3, 47.1));
            float hStart = leafBaseZ + 1.85 + 0.95 * rH;
            float hEnd = leafBaseZ + 0.04;

            float flutterFreq = 1.35 + 0.75 * rH;
            float flutterPhase = rSpawn * 6.28318 * 7.0;
            float swayArg = p * 6.28318 * flutterFreq + flutterPhase;

            float pVert = clamp(p + 0.022 * sin(swayArg * 2.0), 0.0, 1.0);
            float lh = mix(hStart, hEnd, pVert);

            float windMag = 0.28 + 0.26 * abs(ambient.tone.y);
            vec2 driftDir = normalize(vec2(0.75, -0.45) + 0.35 * vec2(rH - 0.5, fract(rSpawn * 17.3) - 0.5));
            vec2 perpDir = vec2(-driftDir.y, driftDir.x);
            float sway = sin(swayArg) * 0.16 * sin(p * 3.14159);
            vec2 leafLot = spawnLot + driftDir * (windMag * p) + perpDir * sway;
            vec2 leafCam = cameraFromLot(leafLot);

            vec2 leafScene = sceneOf(vec3(leafCam, lh));
            vec2 d = q - leafScene;
            if (dot(d, d) > 12.0) continue;

            if (architecturalExposure(vec3(leafCam, lh)) <= 0.5) continue;
            float leafKey = leafCam.x + leafCam.y + 0.8 * lh;
            if (leafKey < surfKey - 0.40) continue;

            float ang = 0.65 * cos(swayArg) + (rH - 0.5) * 1.4;
            float ca = cos(ang), sa = sin(ang);
            vec2 rd = vec2(d.x * ca - d.y * sa, d.x * sa + d.y * ca);
            float tumble = 0.42 + 0.58 * abs(sin(swayArg * 0.85 + 1.1));
            float halfLen = 1.85;
            float halfWid = 0.92 * tumble;
            float lu = rd.x / halfLen;
            float bend = (lu * lu - 0.35) * 0.28 * halfWid;
            float lv = (rd.y - bend) / max(halfWid, 0.28);
            float profile = sqrt(max(0.0, 1.0 - lu * lu)) * (1.0 - 0.25 * lu);
            float edgeSoft = 0.34 / max(scale, 0.5);
            float mask = abs(lu) < 1.0 ? (1.0 - smoothstep(-edgeSoft, edgeSoft, abs(lv) - profile)) : 0.0;
            float lifeFade = smoothstep(0.0, 0.12, p) * (1.0 - smoothstep(0.86, 1.0, p));
            float alpha = mask * 0.78 * lifeFade;
            if (alpha > 0.01) {
                float speciesHue = flora.b > 0.04 ? flora.b : 0.42;
                float hueSeed = fract(rSpawn * 19.37 + rH * 7.13);
                vec3 leafCol = fallenLeafColorSrgb(hueSeed, speciesHue);
                float leafShade = mix(0.78, 1.12, clamp(0.5 - 0.35 * lv + 0.25 * lu, 0.0, 1.0));
                vec3 leafLight = ambient.params.y < 0.01
                    ? vec3(dayDim)
                    : mix(vec3(0.35 * dayDim), clamp(localLight, vec3(0.22), vec3(1.60)), 0.85);
                acc += vec4(leafCol * leafShade * leafLight * alpha, alpha);
            }
        }
    }
    return acc;
}

void main() {
    vec2 pixel = floor(gl_FragCoord.xy) + 0.5;
    if (pixel.x >= ambient.extent.x || pixel.y >= ambient.extent.y) { color = vec4(0.0); return; }
    float scale = max(ambient.view.z, 0.25);
    float cover = 0.0;
    float rain = ambient.weather.x;
    float time = ambient.weather.z;
    bool snowing = ambient.seasonExtra.z > 0.5 || (abs(ambient.seasonExtra.z) < 0.25 && ambient.season.x > 1.5);
    vec2 q = (pixel - ambient.view.xy) / scale;

    if (rain > 0.0 && snowing) {
        float aaPad = 0.5 / scale;
        for (int layer = 0; layer < 3; layer++) {
            float cell = 26.0 + 14.0 * float(layer);
            float speed = 40.0 + 25.0 * float(layer);
            float radius = 1.2 + 0.8 * float(layer);
            vec2 moved = q - vec2(ambient.tone.y * speed * 1.5 * time, speed * time) + float(layer) * 113.0;
            vec2 at = floor(moved / cell);
            float r = hash12(at + float(layer) * 31.0);
            if (r > rain * 0.9) continue;
            float maxR = radius + aaPad;
            float centreY = (at.y + 0.2 + 0.6 * hash12(at + 9.0)) * cell;
            if (abs(moved.y - centreY) >= maxR) continue;
            vec2 centre = vec2((at.x + 0.2 + 0.6 * hash12(at + 5.0)) * cell, centreY);
            centre.x += 4.0 * sin(time * (1.2 + r) + r * 40.0);
            if (abs(moved.x - centre.x) >= maxR) continue;
            float d = length(moved - centre);
            cover += (1.0 - smoothstep(radius * 0.4, maxR, d)) * (0.5 + 0.2 * float(layer));
        }
        bool empty = cover <= 0.0005;
        if (empty && ambient.weather.y <= 0.001) {
            color = vec4(0.0);
            return;
        }
        float ambScaleSnow = ambient.extent.w > 0.5 ? ambient.extent.w : 1.0;
        ivec2 ambLimSnow = textureSize(ambientMap, 0) - 1;
        vec4 sampleSnow = texelFetch(ambientMap, clamp(ivec2(floor(pixel / ambScaleSnow)), ivec2(0), ambLimSnow), 0);
        float waterSnow = 1.0 - sampleSnow.a;
        if (empty && waterSnow <= 0.0) {
            color = vec4(0.0);
            return;
        }
        float exposedSnow = exposedAt(pixel);
        if (exposedSnow <= 0.01) {
            if (ambient.weather.y <= 0.001) {
                color = vec4(0.0);
                return;
            }
            vec3 skySnow = mix(vec3(0.32, 0.40, 0.54), vec3(0.24, 0.27, 0.32), clamp(ambient.clouds.x, 0.0, 1.0))
                         * mix(1.0, 0.22, ambient.weather.w);
            color = vec4(skySnow, 1.0) * 0.028 * waterSnow;
            return;
        }
        cover = clamp(cover * 0.8, 0.0, 0.75) * exposedSnow;
        vec3 snowLight = sampleSnow.rgb * 2.0;
        vec3 snowShade = ambient.params.y < 0.01
            ? clamp(ambient.outdoorTint.rgb, vec3(0.0), vec3(1.0))
            : mix(vec3(0.45), clamp(snowLight, vec3(0.28), vec3(1.65)), 0.78);
        vec3 snowTint = vec3(0.95, 0.96, 1.0) * snowShade;
        color = vec4(snowTint * cover, cover);
        return;
    }

    float ambScale = ambient.extent.w > 0.5 ? ambient.extent.w : 1.0;
    ivec2 ambLimit = textureSize(ambientMap, 0) - 1;
    vec2 shift = mod(floor(ambient.view.xy + 0.5), ambScale);
    vec4 ambientSample = texelFetch(ambientMap, clamp(ivec2(floor((pixel - shift) / ambScale)), ivec2(0), ambLimit), 0);
    float water = 1.0 - ambientSample.a;
    vec3 localLight = ambientSample.rgb * 2.0;
    vec4 surfPos = atmosPosAt(pixel);
    vec3 sky = mix(vec3(0.32, 0.40, 0.54), vec3(0.24, 0.27, 0.32), clamp(ambient.clouds.x, 0.0, 1.0))
             * mix(1.0, 0.22, ambient.weather.w);
    vec4 reflection = vec4(sky, 1.0) * 0.028 * water;
    float hail = clamp(ambient.seasonExtra2.x, 0.0, 1.0);
    float thunderPulse = clamp(ambient.seasonExtra2.z, 0.0, 1.0);
    float fireflies = clamp(ambient.seasonExtra.w, 0.0, 1.0);
    float thunderFlash = 0.0;
    bool hasThunder = rain > 0.0 && (rain > 0.6 || thunderPulse > 0.5);
    if (hasThunder) {
        // Synchronized double flicker of lightning over the whole view (matches ambient.frag).
        float slot = floor(time / 7.0);
        float stormChance = thunderPulse > 0.5 ? 0.55 : (rain - 0.6) * 1.6;
        float strikes = step(hash12(vec2(slot, 3.0)), stormChance);
        float dt = time - slot * 7.0 - 1.0 - 4.0 * hash12(vec2(slot, 7.0));
        float flash = dt < 0.0 ? 0.0 : exp(-dt * 10.0) + (dt < 0.18 ? 0.0 : 0.7 * exp(-(dt - 0.18) * 9.0));
        thunderFlash = clamp(flash * strikes, 0.0, 1.0) * 0.28;
    }
    vec3 flashVeil = vec3(0.92, 0.94, 1.0) * thunderFlash * (ambient.params.y < 0.01 ? 1.0 : 0.03);

    float rainTime = ambient.tone.x;
    float dripDrive = (!snowing && rain > 0.02) ? rain : 0.0;
    vec4 eaveDrip = dripDrive > 0.01 ? rooftopEaveDroplets(pixel, q, scale, rainTime, dripDrive, localLight, thunderFlash) : vec4(0.0);

    vec3 surface = lotPoint(surfPos.xy, surfPos.z, surfPos.w > 0.25, ambient.frame.xy);
    float exposed = surfPos.w < 0.75 ? architecturalExposure(surface) : 1.0;
    vec4 rain3d = fallingRain(pixel, scale, rainTime, rain, surfPos, localLight, thunderFlash);
    if (exposed <= 0.01) {
        vec4 behind = rain3d + reflection * (1.0 - rain3d.a) + vec4(flashVeil, 0.0);
        color = eaveDrip + behind * (1.0 - eaveDrip.a);
        return;
    }
    vec4 rainCol = vec4(0.0);
    if (rain > 0.0) {
        vec4 mist = surfPos.w < 0.75 ? rainMist(pixel, surface, rain, rainTime, localLight) : vec4(0.0);
        reflection = mist + reflection * (1.0 - mist.a);
        vec4 groundFx = rainImpacts(pixel, scale, rainTime, rain, water, surfPos, localLight, thunderFlash);
        rainCol = rain3d + groundFx * (1.0 - rain3d.a);
        cover = rainCol.a;

        float hailCover = 0.0;
        if (hail > 0.05) {
            for (int layer = 0; layer < 2; layer++) {
                float cell = 24.0 + 12.0 * float(layer);
                float speed = 640.0 + 220.0 * float(layer);
                vec2 moved = q - vec2(ambient.tone.y * speed * 0.6 * rainTime, speed * rainTime) + float(layer) * 79.0;
                vec2 at = floor(moved / cell);
                if (hash12(at + float(layer) * 53.0) > hail * 0.45) continue;
                vec2 centre = (at + 0.25 + 0.5 * vec2(hash12(at + 11.0), hash12(at + 19.0))) * cell;
                float r = 1.3 + 0.6 * float(layer);
                hailCover += (1.0 - smoothstep(r * 0.4, r + 0.4 / scale, length(moved - centre))) * 0.55;
            }
            hailCover = clamp(hailCover, 0.0, 0.6) * exposed;
        }
        if (hasThunder || hailCover > 0.001) {
            vec3 hailShade = ambient.params.y < 0.01
                ? clamp(ambient.outdoorTint.rgb, vec3(0.0), vec3(1.0))
                : mix(vec3(0.48), clamp(localLight, vec3(0.32), vec3(1.70)), 0.76) + vec3(0.50, 0.56, 0.66) * thunderFlash;
            vec3 hailTint = vec3(0.95, 0.98, 1.0) * hailShade;
            vec4 baseCol = vec4(rainCol.rgb + hailTint * hailCover + flashVeil,
                                clamp(rainCol.a + hailCover, 0.0, 0.75)) + reflection * (1.0 - rainCol.a);
            color = eaveDrip + baseCol * (1.0 - eaveDrip.a);
            return;
        }
    }

    vec4 airborne = vec4(0.0);
    if (rain <= 0.02) {
        airborne += treeFallingLeaves(q, scale, time, surfPos, localLight);
        if (exposed > 0.5 && fireflies > 0.05) {
            float cell = 320.0;
            vec2 moved = q + vec2(149.0, 83.0);
            vec2 at = floor(moved / cell);
            float r = hash12(at + 29.0);
            if (r <= fireflies * 0.055) {
                vec2 clump = (at + 0.25 + 0.5 * vec2(hash12(at + 5.0), hash12(at + 17.0))) * cell;
                if (length(moved - clump) < 30.0) {
                    for (int k = 0; k < 4; k++) {
                        float fk = float(k);
                        float h1 = hash12(at + vec2(fk * 11.3, 3.7));
                        float h2 = hash12(at + vec2(7.1, fk * 17.9));
                        vec2 pos = clump + vec2(
                            (h1 - 0.5) * 18.0 + 4.5 * sin(time * (0.65 + 0.45 * h2) + fk * 2.1 + h1 * 19.0),
                            (h2 - 0.5) * 12.0 + 3.2 * cos(time * (0.80 + 0.35 * h1) + fk * 3.4 + h2 * 13.0));
                        float pulse = pow(0.5 + 0.5 * sin(time * (0.95 + 0.7 * h1) + fk * 1.9 + h2 * 29.0), 4.2);
                        float dist = length(moved - pos);
                        float core = (1.0 - smoothstep(0.15, 0.85, dist)) * pulse * fireflies * 0.95 * exposed;
                        float halo = exp(-dist * dist / 24.0) * pulse * fireflies * 0.22 * exposed;
                        airborne += vec4(vec3(1.0, 0.94, 0.58) * core + vec3(1.0, 0.86, 0.34) * halo, clamp(core * 0.75 + halo * 0.32, 0.0, 0.85));
                    }
                }
            }
        }
    }

    airborne = clamp(airborne, vec4(0.0), vec4(1.0));
    vec4 baseCol = rainCol + reflection * (1.0 - cover) + airborne * (1.0 - cover);
    color = eaveDrip + baseCol * (1.0 - eaveDrip.a);
}
