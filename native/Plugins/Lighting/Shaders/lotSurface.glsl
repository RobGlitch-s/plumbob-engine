// What the ambient, season and atmosphere passes share about the lot under a screen pixel: its position from the
// lot's depth and the terrain's, and the indoor mask. Include after the samplers depthMap, groundMap and indoorMap and
// ambientUniforms.glsl.

const float DEPTH_UNIT = 27.712813;  // 32 cos 30°: scene pixels along the view axis per unit of x + y

vec4 positionAt(vec2 pixel) {
    ivec2 ip = clamp(ivec2(floor(pixel)), ivec2(0), max(ivec2(ambient.extent.xy) - 1, ivec2(0)));
    vec2 scene = (vec2(ip) + 0.5 - ambient.view.xy) / ambient.view.z;
    float depth = texelFetch(depthMap, ip, 0).r;
    if (depth < 1.0) return vec4(scene, (0.62 - depth) / 0.003 * DEPTH_UNIT, 0.0);
    float ground = texelFetch(groundMap, ip, 0).r;
    if (ground < 1.0) return vec4(scene, ((0.62 - ground) / 0.003 + ambient.view.w) * DEPTH_UNIT, 0.5);
    return vec4(scene, -1.0e5, 1.0);
}

vec3 builtWallPoint(vec2 sceneXY, float key, vec2 n) {
    vec3 shifted = lotPoint(sceneXY, key + 0.14, false, ambient.frame.xy);
    vec2 at = shifted.xy + ambient.frame.w;
    vec2 snapped = at;
    if (abs(n.x) > 0.9) snapped.x = floor(at.x + 0.5);
    else if (abs(n.y) > 0.9) snapped.y = floor(at.y + 0.5);
    else snapped += 0.5 * (floor(at.x + at.y + 0.5) - (at.x + at.y));
    if (length(snapped - at) > 0.25) snapped = at;
    return vec3(snapped + n * 0.035 - ambient.frame.w, shifted.z);
}

float groundAt(vec2 pixel) {
    ivec2 ip = clamp(ivec2(floor(pixel)), ivec2(0), max(ivec2(ambient.extent.xy) - 1, ivec2(0)));
    float ground = texelFetch(groundMap, ip, 0).r;
    return ground < 1.0 ? ((0.62 - ground) / 0.003 + ambient.view.w) * DEPTH_UNIT : -1.0e5;
}

vec3 snowSurfaceOffset(vec4 lift) {
    return lift.z > 0.5 ? vec3(1.25, 1.25, 1.0) * lift.y : vec3(0.0);
}

vec3 snowLampLight(vec3 light, float coverage) {
    float peak = max(light.r, max(light.g, light.b));
    if (peak <= 0.22 || coverage <= 0.001) return light;
    float excess = peak - 0.22;
    float compressed = 0.22 + excess / (1.0 + 2.8 * excess);
    return light * mix(1.0, compressed / peak, smoothstep(0.001, 0.35, coverage));
}

vec3 groundLampNormal(vec2 pixel, vec3 fallback) {
    float scale = max(ambient.view.z, 0.25);
    float radius = max(2.0, round(12.0 * scale));
    vec2 h = vec2(radius, 0.0);
    float l = groundAt(pixel - h);
    float r = groundAt(pixel + h);
    float u = groundAt(pixel - h.yx);
    float d = groundAt(pixel + h.yx);
    if (min(min(l, r), min(u, d)) < -1e4) return fallback;
    return normalize(vec3(l - r, u - d, 2.0 * radius / scale));
}

int indoorBandH(ivec2 size) {
    if (size.x <= 1) return max(1, size.y / 10);
    int orient = int(ambient.clouds.z + 0.5);
    int hTiles = (orient & 1) == 0 ? int(ambient.drift.w + 0.5) : int(ambient.drift.z + 0.5);
    int margin = int(ambient.frame.w + 0.5);
    return hTiles > 0 ? hTiles + 2 * margin : size.x;
}

int indoorStories() {
    ivec2 size = textureSize(indoorMap, 0);
    int bandH = indoorBandH(size);
    return max(1, size.y / max(1, 5 * bandH));
}

int maskAt(ivec2 at, int band) {
    ivec2 size = textureSize(indoorMap, 0);
    int bandH = indoorBandH(size);
    if (at.x < 0 || at.y < 0 || at.x >= size.x || at.y >= bandH || band < 0 || (band + 1) * bandH > size.y) return 0;
    return int(texelFetch(indoorMap, ivec2(at.x, at.y + band * bandH), 0).r * 255.0 + 0.5);
}

int maskCatFast(ivec2 at, int cat, int row, ivec2 size, int bandH, int stories) {
    if (row < 0 || row >= stories || at.x < 0 || at.y < 0 || at.x >= size.x || at.y >= bandH) return 0;
    int band = cat * stories + row;
    if (band < 0 || (band + 1) * bandH > size.y) return 0;
    return int(texelFetch(indoorMap, ivec2(at.x, at.y + band * bandH), 0).r * 255.0 + 0.5);
}

// Category 4 marks windows on a cell's low-x (0x40) and low-y (0x80) edges; category 0 bit 0 is a window in a diagonal wall.
bool windowEdge(ivec2 from, ivec2 to, int row, ivec2 size, int bandH, int stories) {
    int bit = from.x != to.x ? 0x40 : 0x80;
    return (maskCatFast(max(from, to), 4, row, size, bandH, stories) & bit) != 0;
}

bool nearWindow(ivec2 at, vec2 u, int row, ivec2 size, int bandH, int stories) {
    const float REACH = 0.22;
    int here = maskCatFast(at, 4, row, size, bandH, stories);
    if (u.x < REACH && (here & 0x40) != 0) return true;
    if (u.y < REACH && (here & 0x80) != 0) return true;
    if (u.x > 1.0 - REACH && (maskCatFast(at + ivec2(1, 0), 4, row, size, bandH, stories) & 0x40) != 0) return true;
    if (u.y > 1.0 - REACH && (maskCatFast(at + ivec2(0, 1), 4, row, size, bandH, stories) & 0x80) != 0) return true;
    if (abs(u.x - u.y) >= REACH && abs(u.x + u.y - 1.0) >= REACH) return false;
    return (maskCatFast(at, 0, row, size, bandH, stories) & 1) != 0;
}

int maskCatAt(ivec2 at, int cat, int row) {
    ivec2 size = textureSize(indoorMap, 0);
    int bandH = indoorBandH(size);
    int stories = max(1, size.y / max(1, 5 * bandH));
    return maskCatFast(at, cat, row, size, bandH, stories);
}

float floorAt(ivec2 at, int row, float fallback) {
    int code = maskCatAt(at, 1, row);
    return code == 0 ? fallback : ambient.contact.w + float(row) * STORY_HEIGHT + float(code - 1) / 8.0;
}

float indoors(vec3 lot) {
    ivec2 mSize = textureSize(indoorMap, 0);
    int bandH = indoorBandH(mSize);
    int stories = max(1, mSize.y / max(1, 5 * bandH));
    vec2 cell = lot.xy + ambient.frame.w - 0.5;
    ivec2 base = ivec2(floor(cell));
    vec2 f = clamp((fract(cell) - 0.5) / 0.2 + 0.5, 0.0, 1.0);
    float sum = 0.0;
    for (int i = 0; i < 4; i++) {
        float weight = ((i & 1) == 1 ? f.x : 1.0 - f.x) * ((i >> 1) == 1 ? f.y : 1.0 - f.y);
        ivec2 at = base + ivec2(i & 1, i >> 1);
        int baseCode = maskCatFast(at, 1, 0, mSize, bandH, stories);
        if (baseCode == 0) continue;
        float ground = ambient.contact.w + float(baseCode - 1) / 8.0;
        if (lot.z > ground + float(stories) * STORY_HEIGHT - 0.1) continue;
        if (lot.z < ground - 0.12) continue;
        int row = clamp(int(floor((lot.z - ground + 0.0999) / STORY_HEIGHT)), 0, stories - 1);
        if (maskCatFast(at, 0, row, mSize, bandH, stories) < 2) continue;
        int part = maskCatFast(at, 2, row, mSize, bandH, stories) & 7;
        if (part == 0) { sum += weight; continue; }
        vec2 toward = part == 1 ? vec2(1.0, -1.0) : part == 2 ? vec2(-1.0, 1.0) : part == 3 ? vec2(-1.0) : vec2(1.0);
        sum += weight * smoothstep(-0.06, 0.06, dot(lot.xy + ambient.frame.w - vec2(at) - 0.5, toward));
    }
    return sum;
}

// Smooth value noise over unit cells.
float valueNoise(vec2 q) {
    vec2 i = floor(q), f = fract(q);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash12(i), hash12(i + vec2(1, 0)), f.x), mix(hash12(i + vec2(0, 1)), hash12(i + vec2(1, 1)), f.x), f.y);
}
// Camera tiles back to the lot's own tiles, so what is fixed to the lot (clouds, puddles) stays put when the camera turns.
vec2 lotSource(vec2 camera) {
    vec2 size = ambient.drift.zw;
    int orientation = int(ambient.clouds.z + 0.5);
    return orientation == 1 ? vec2(camera.y, size.y - camera.x)
         : orientation == 2 ? size - camera
         : orientation == 3 ? vec2(size.x - camera.y, camera.x) : camera;
}
