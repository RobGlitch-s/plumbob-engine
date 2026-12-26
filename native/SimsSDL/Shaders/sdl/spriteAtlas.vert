#version 450

struct SpriteAtlasInstance {
    vec4 rect;
    vec4 atlas;
    vec4 depthInterval;
    vec4 tint;
};
layout(std140, set = 1, binding = 0) uniform SpriteAtlasBatch {
    vec4 canvas;
    SpriteAtlasInstance instances[63];
} batch;

layout(location = 0) out vec4 outRect;
layout(location = 1) flat out vec4 outTint;
layout(location = 2) flat out vec4 outDepthInterval;
layout(location = 3) flat out vec4 outAtlas;

const vec2 corners[6] = vec2[6](vec2(0, 0), vec2(1, 0), vec2(0, 1), vec2(0, 1), vec2(1, 0), vec2(1, 1));

void main() {
    uint idx = uint(gl_VertexIndex);
    SpriteAtlasInstance inst = batch.instances[idx / 6u];
    vec2 uv = corners[idx % 6u];
    if (inst.tint.a < 0.0) {
        inst.rect.x += (1.0 + inst.tint.a) * inst.rect.w * (1.0 - uv.y);
        inst.tint.a = 1.0;
    }
    vec2 pixel = inst.rect.xy + uv * inst.rect.zw;
    gl_Position = vec4(pixel.x / batch.canvas.x * 2.0 - 1.0, 1.0 - pixel.y / batch.canvas.y * 2.0, 0.0, 1.0);
    outRect = vec4(inst.rect.xy, 1.0 / inst.rect.zw);
    outTint = inst.tint;
    outDepthInterval = inst.depthInterval;
    outAtlas = inst.atlas;
}
