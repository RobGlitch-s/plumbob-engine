#version 450
#extension GL_GOOGLE_include_directive : require
layout(location = 3) flat in float inOpacity;
layout(location = 4) flat in vec4 inUVRect;
#define HIGHLIGHT
#include "spriteDepth.glsl"
