#version 450
layout(set = 2, binding = 0) uniform sampler2D drawnDepth;
layout(location = 0) in vec4 inColor;
layout(location = 1) in vec2 inCoordinate;
layout(location = 2) in vec4 inLight;
layout(location = 3) in vec4 inDark;
layout(location = 4) in vec4 inTint;
layout(location = 5) in float inGrass;
layout(location = 6) flat in vec4 inDetail;

void main() {
    float depth = texelFetch(drawnDepth, ivec2(gl_FragCoord.xy), 0).r;
    if (depth < inDetail.z || depth > inDetail.w) discard;
    gl_FragDepth = 1.0;
}
