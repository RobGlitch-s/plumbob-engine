#version 450
layout(set = 2, binding = 0) uniform sampler2D art;
layout(location = 0) in vec2 inUV;
layout(location = 1) flat in vec4 inTint;
layout(location = 2) flat in vec4 inDepthInterval;
layout(location = 3) flat in float inOpacity;
layout(location = 0) out vec4 color;

vec3 toSrgb(vec3 c) {
    return mix(c * 12.92, 1.055 * pow(max(c, vec3(0.0031308)), vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c));
}

vec3 toLinear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

// The original's palette for an object that cannot be placed: 90% of the mean channel, plus 0x30 red.
vec3 unplaceable(vec3 c) {
    float grey = dot(toSrgb(clamp(c, 0.0, 1.0)), vec3(0.3));
    return toLinear(vec3(min(grey + 48.0 / 255.0, 1.0), grey, grey));
}

void main() {
    vec4 sampled = texture(art, inUV);
    if (inTint.g < 0.5 && sampled.a > 0.0) {
        sampled.rgb = unplaceable(sampled.rgb / sampled.a) * sampled.a;
    }
    color = sampled * inOpacity;
}
