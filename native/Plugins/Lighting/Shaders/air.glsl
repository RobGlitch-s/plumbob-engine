#include "daylight.glsl"

float windowShaft(vec3 here, float floorZ, int row) {
    float z = max(here.z - floorZ, 0.0);
    float span = 2.25 - z;
    if (span < 0.08) return 0.0;
    vec2 projection = shadowProjection();
    vec2 start = gl_FragCoord.xy - projection * z;
    vec2 size = vec2(textureSize(sunShadowMap, 0));
    vec2 at = here.xy + ambient.frame.w;
    int room = effectiveRoomAt(ivec2(floor(at)), row, fract(at));
    if (room == 0) return 0.0;
    float sum = 0.0;
    for (int i = 0; i < 12; i++) {
        float rise = (float(i) + 0.5) * (span / 12.0);
        vec2 point = at + 1.25 * rise;
        if (effectiveRoomAt(ivec2(floor(point)), row, fract(point)) != room) break;
        vec2 tap = start - projection * rise;
        if (any(lessThan(tap, vec2(0.5))) || any(greaterThan(tap, size - 0.5))) break;
        float window = textureLod(sunShadowMap, tap / size, 0.0).g;
        sum += window * (1.0 - smoothstep(1.45, 2.25, rise + z));
    }
    return min(1.0, sum * (span / 9.0));
}

vec3 outdoorAir(vec3 light, vec3 albedo, vec3 here, float height, float sun, float amount) {
    float season = ambient.drift.x;
    float day = 1.0 - ambient.weather.w;
    vec3 grade = vec3(1.0);
    vec3 mist = vec3(0.59, 0.68, 0.78);
    if (season >= 0.0) {
        if (season < 0.5) {
            grade = vec3(1.01, 1.06, 1.03);
            mist = vec3(0.66, 0.77, 0.72);
        } else if (season < 1.5) {
            grade = mix(vec3(0.98, 1.00, 1.06), vec3(1.07, 1.02, 0.96), sun);
        } else if (season < 2.5) {
            grade = vec3(1.12, 1.01, 0.90);
            mist = vec3(0.85, 0.69, 0.53);
        } else {
            grade = vec3(0.94, 1.00, 1.09);
            mist = vec3(0.62, 0.74, 0.90);
        }
    }
    float dawn = 1.0 - smoothstep(0.04, 0.30, ambient.tone.w);
    float damp = max(ambient.weather.x, ambient.weather.y);
    float density = 0.025 * dawn * day + 0.019 * damp + 0.004 * ambient.clouds.x;
    vec3 graded = light * mix(vec3(1.0), grade, day);
    if (density > 0.0001) {
        vec2 source = lotSource(here.xy);
        float veil = density * (0.32 + 0.68 * smoothNoise(source * 0.14))
                   * (1.0 - smoothstep(0.0, 3.2, height));
        mist = mix(vec3(0.065, 0.085, 0.13), mist, day);
        graded = mix(graded, mist / max(albedo, vec3(0.022)), veil);
    }
    return mix(light, graded, amount);
}
