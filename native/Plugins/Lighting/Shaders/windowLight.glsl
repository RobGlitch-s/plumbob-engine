vec2 windowSource(vec3 glass, int room, int row) {
    vec2 power = vec2(0.0);
    for (int i = 0; i < MAX_LAMPS; i++) {
        if (i >= int(ambient.lamp.x)) break;
        vec4 lamp = ambient.lamps[i];
        vec3 pos = lotPoint(lamp.xy, lamp.z, false, ambient.frame.xy);
        vec2 at = pos.xy + ambient.frame.w;
        ivec2 cell = ivec2(floor(at));
        float distance = length(pos.xy - glass.xy);
        if (distance >= 7.0 || effectiveRoomAt(cell, row, fract(at)) != room) continue;
        float z = pos.z - floorAt(cell, row, glass.z - 1.5);
        if (z < -0.05 || z >= STORY_HEIGHT) continue;
        float hit = abs(lamp.w) * (1.0 - smoothstep(0.5, 7.0, distance));
        power += lamp.w < 0.0 ? vec2(0.0, hit) : vec2(hit, 0.0);
    }
    float total = power.x + power.y;
    return vec2(1.0 - exp(-2.6 * total), power.y / max(total, 1e-4));
}

float paneEdge(ivec2 pixel, ivec2 limit, float depth, float reach) {
    ivec2 dx = ivec2(max(1, int(round(reach))), 0);
    ivec2 dy = ivec2(0, max(1, int(round(1.35 * reach))));
    float left = texelFetch(depthMap, max(pixel - dx, ivec2(0)), 0).r;
    float right = texelFetch(depthMap, min(pixel + dx, limit), 0).r;
    float above = texelFetch(depthMap, max(pixel - dy, ivec2(0)), 0).r;
    float below = texelFetch(depthMap, min(pixel + dy, limit), 0).r;
    vec3 gap = smoothstep(vec3(0.0006), vec3(0.0015), vec3(max(left, right), above, below) - depth);
    return max(0.72 * gap.x, max(gap.y, 0.44 * gap.z));
}

float windowRim(vec3 here, ivec2 pixel, ivec2 limit) {
    vec2 at = here.xy + ambient.frame.w;
    ivec2 cell = ivec2(floor(at));
    ivec2 size = textureSize(indoorMap, 0);
    int row = storyRowAt(cell, here.z, ambient.contact.w, 0.0);
    if (!nearWindow(cell, fract(at), row, size, indoorBandH(size), indoorStories())) return 0.0;
    vec2 inner = at - 0.20;
    vec2 outer = at + 0.20;
    int room = effectiveRoomAt(ivec2(floor(inner)), row, fract(inner));
    if (room == 0 || effectiveRoomAt(ivec2(floor(outer)), row, fract(outer)) != 0) return 0.0;
    float depth = texelFetch(depthMap, pixel, 0).r;
    float edge = 0.65 * paneEdge(pixel, limit, depth, 0.70 * ambient.view.z)
               + 0.35 * paneEdge(pixel, limit, depth, 1.50 * ambient.view.z);
    if (edge <= 0.0) return 0.0;
    return edge * windowSource(here, room, row).x;
}

float windowVisibility(vec3 here, vec3 glass) {
    vec3 ray = glass - here;
    float span = length(ray.xy);
    if (span <= 0.35) return 1.0;
    float limit = 1.0 - 0.35 / span;
    vec2 start = (here.xy + ambient.frame.w) * ambient.frame.z;
    vec2 delta = ray.xy * ambient.frame.z;
    vec2 invSize = 1.0 / vec2(textureSize(heightMap, 0));
    int steps = int(ceil(limit * max(abs(delta.x), abs(delta.y))));
    float blocked = 0.0;
    for (int i = 0; i < steps; i++) {
        float t = limit * (float(i) + 0.5) / float(steps);
        vec2 texel = start + delta * t;
        vec4 tops = (0.5 - textureGather(heightMap, texel * invSize)) * HEIGHT_RANGE;
        float z = here.z + ray.z * t + 0.08;
        float penumbra = 0.06 + 0.72 * t;
        vec4 cover = smoothstep(vec4(z - penumbra), vec4(z + penumbra), tops);
        vec2 f = fract(texel - 0.5);
        float sampleCover = mix(mix(cover.w, cover.z, f.x), mix(cover.x, cover.y, f.x), f.y);
        blocked = max(blocked, sampleCover);
        if (blocked > 0.995) break;
    }
    return 1.0 - blocked;
}

bool pavedGround(vec2 here) {
    vec2 lot = lotSource(here);
    if (any(lessThan(lot, vec2(1.0))) || any(greaterThanEqual(lot, ambient.drift.zw - 1.0))) {
        float margin = ambient.drift.y;
        if (margin <= 0.0) return false;
        ivec2 at = ivec2(floor(lot + margin));
        if (any(lessThan(at, ivec2(0))) || any(greaterThanEqual(at, textureSize(seasonalSurface, 0)))) return false;
        int bits = int(texelFetch(seasonalSurface, at, 0).r * 255.0 + 0.5);
        bool paved = (bits & (0x10 | 0x40)) != 0;
        bool waterOrSidewalk = (bits & (0x20 | 0x80)) != 0;
        return paved && !waterOrSidewalk;
    }
    vec2 at = here + ambient.frame.w;
    int floorBits = maskCatAt(ivec2(floor(at)), 2, 0);
    return (floorBits & 0xB0) == 0x10 && inCellPart(floorBits & 7, fract(at));
}

vec2 windowGroundLight(vec3 here, bool reflectGround, out float reflection) {
    const int row = 0;
    const int radius = 3;
    const float WINDOW_SILL = 0.75;
    const float WINDOW_TOP = 2.35;
    reflection = 0.0;
    vec3 reflectedGlass = vec3(0.0);
    vec2 at = here.xy + ambient.frame.w;
    ivec2 cell = ivec2(floor(at));
    if (effectiveRoomAt(cell, row, fract(at)) != 0) return vec2(0.0);
    vec2 best = vec2(0.0);
    vec3 glass = vec3(0.0);
    vec2 halfPane = vec2(0.0);
    for (int y = -radius; y <= radius; y++) {
        for (int x = -radius; x <= radius; x++) {
            ivec2 tile = cell + ivec2(x, y);
            int edges = maskCatAt(tile, 4, row) & 0xC0;
            int code = maskCatAt(tile, 0, row);
            if (edges == 0 && (code & 1) == 0) continue;
            for (int axis = 0; axis < 3; axis++) {
                vec2 normal;
                vec2 center = vec2(tile) + 0.5;
                int room;
                if (axis == 2) {
                    if ((code & 1) == 0 || code < 2) continue;
                    int part = maskCatAt(tile, 2, row) & 7;
                    if (part == 0) continue;
                    normal = 0.707107 * (part == 1 ? vec2(-1,1) : part == 2 ? vec2(1,-1) : part == 3 ? vec2(1) : vec2(-1));
                    room = code >> 1;
                } else {
                    if ((edges & (axis == 0 ? 0x40 : 0x80)) == 0) continue;
                    vec2 stepDir = axis == 0 ? vec2(1,0) : vec2(0,1);
                    center -= 0.5 * stepDir;
                    int a = effectiveRoomAt(tile, row, 0.5 - 0.49 * stepDir);
                    int b = effectiveRoomAt(tile - ivec2(stepDir), row, 0.5 + 0.49 * stepDir);
                    if ((a == 0) == (b == 0)) continue;
                    normal = a == 0 ? stepDir : -stepDir;
                    room = max(a, b);
                }
                float depth = dot(at - center, normal);
                float side = abs(dot(at - center, vec2(-normal.y, normal.x)));
                float width = axis == 2 ? 0.54 : 0.40;
                ivec2 inner = ivec2(floor(center - 0.25 * normal));
                float base = floorAt(inner, row, ambient.contact.w + float(row) * STORY_HEIGHT);
                float mirror = 0.0;
                float travel = 0.0;
                if (depth <= 0.0 || depth >= 3.0) continue;
                float weight = smoothstep(0.08, 0.85, depth) * (1.0 - smoothstep(0.60, 3.0, depth));
                weight *= 1.0 - smoothstep(width - 0.16, width + 0.12 + depth * 0.38, side);
                float facing = normal.x + normal.y;
                if (reflectGround && facing > 0.5) {
                    // The reflected isometric sightline rises 32/40 tiles for each (-1,-1) step.
                    travel = depth / facing;
                    float h = here.z + 0.8 * travel - base;
                    float u = abs(dot(at - travel - center, vec2(-normal.y, normal.x)));
                    float blur = 0.18 + 0.10 * travel;
                    mirror = (1.0 - smoothstep(width - blur, width + blur, u))
                           * smoothstep(WINDOW_SILL - 0.32, WINDOW_SILL + 0.22, h)
                           * (1.0 - smoothstep(WINDOW_TOP - 0.48, WINDOW_TOP + 0.08, h))
                           * (1.0 - smoothstep(2.40, 3.0, depth));
                }
                if (weight <= best.x && mirror <= reflection) continue;
                vec3 candidate = vec3(center - ambient.frame.w, base + 1.5);
                vec2 source = windowSource(candidate, room, row);
                if (mirror * source.x > reflection) {
                    reflection = mirror * source.x;
                    reflectedGlass = here + vec3(-travel, -travel, 0.8 * travel);
                }
                if (weight * source.x > best.x) {
                    best = vec2(weight * source.x, source.y);
                    glass = candidate;
                    halfPane = vec2(-normal.y, normal.x) * (0.70 * width);
                }
            }
        }
    }
    if (reflection > 0.0) reflection *= windowVisibility(here, reflectedGlass);
    if (best.x <= 0.0) return best;
    vec3 offset = vec3(halfPane, 0.0);
    best.x *= 0.5 * windowVisibility(here, glass)
            + 0.25 * (windowVisibility(here, glass - offset) + windowVisibility(here, glass + offset));
    return best;
}

vec3 wetWindowLight(vec2 here, vec3 albedo, float reflection) {
    vec2 wave = vec2(here.x - here.y, here.x + here.y);
    float sheen = 0.36 + 0.84 * smoothNoise(wave * vec2(2.4, 6.0))
                       + 0.32 * smoothNoise(wave * vec2(1.1, 2.7));
    return vec3(0.185, 0.100, 0.045) * (reflection * sheen) / max(albedo, vec3(0.08));
}
