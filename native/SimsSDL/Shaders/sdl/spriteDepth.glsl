#ifdef SURFACE_INFO
#define SPRITE_OUT(c) inTint
#define SPRITE_DEPTH(z) max(0.0, (z) - 0.00001)
#elif defined(HIGHLIGHT)
#define SPRITE_OUT(c) highlighted(c)
#define SPRITE_DEPTH(z) max(0.0, (z) - 0.00001)
#else
#define SPRITE_OUT(c) (c)
#define SPRITE_DEPTH(z) (z)
#endif
layout(set = 2, binding = 0) uniform sampler2D art;
layout(set = 2, binding = 1) uniform sampler2D depthMap;
#ifdef SPRITE_ATLAS
layout(location = 0) in vec4 inRect;
#else
layout(location = 0) in vec2 inUV;
#endif
layout(location = 1) flat in vec4 inTint;
layout(location = 2) flat in vec4 inDepthInterval;
#ifdef SPRITE_ATLAS
layout(location = 3) flat in vec4 inAtlas;
#endif
layout(location = 0) out vec4 color;

#ifdef HIGHLIGHT
layout(set = 2, binding = 2) uniform sampler2D surfaceColor;
layout(set = 2, binding = 3) uniform sampler2D surfaceMask;

// kHiliteOffset in Sims.exe, added to the palette's display values.
const float highlightOffset = 0.09;

vec4 highlighted(vec4 c) {
    vec3 lit = c.rgb / max(c.a, 1e-4);
    float alpha = c.a;
    if (textureSize(surfaceMask, 0).x > 1) {
        ivec2 pixel = ivec2(gl_FragCoord.xy);
        vec4 mask = texelFetch(surfaceMask, pixel, 0);
        if (mask.z > 0.5) discard;
        if (mask.z < 0.0 || mask.x > 0.5) {
            lit = texelFetch(surfaceColor, pixel, 0).rgb;
            alpha *= mix(0.12, 1.0, smoothstep(0.02, 0.18, mask.y));
            alpha *= 1.0 - 0.62 * smoothstep(0.05, 0.80, -mask.z);
        }
    }
    vec3 srgb = mix(lit * 12.92, 1.055 * pow(max(lit, vec3(0.0)), vec3(1.0 / 2.4)) - 0.055, step(0.0031308, lit));
    srgb = clamp(srgb + highlightOffset, 0.0, 1.0);
    return vec4(pow((srgb + 0.055) / 1.055, vec3(2.4)) * alpha, alpha);
}
#endif

float colorDist(vec4 a, vec4 b) {
    vec3 pa = sqrt(max(a.rgb, vec3(0.0)));
    vec3 pb = sqrt(max(b.rgb, vec3(0.0)));
    vec3 d = pa - pb;
    float da = a.a - b.a;
    return sqrt(dot(d, d) * 0.65 + da * da * 1.35);
}

float semiTap(float a) {
    return (a > 0.03 && a < 0.95) ? 1.0 : 0.0;
}

#ifdef SPRITE_ATLAS
vec4 fetchArt(ivec2 dims, ivec2 c) {
    return texelFetch(art, ivec2(inAtlas.xy) + clamp(c, ivec2(0), dims - 1), 0);
}

float fetchDepth(ivec2 dims, ivec2 c) {
    return texelFetch(depthMap, ivec2(inAtlas.xy) + clamp(c, ivec2(0), dims - 1), 0).r;
}
#else
vec4 fetchArt(ivec2 dims, ivec2 c) {
    return texelFetch(art, clamp(c, ivec2(0), dims - 1), 0);
}

float fetchDepth(ivec2 dims, ivec2 c) {
    return texelFetch(depthMap, clamp(c, ivec2(0), dims - 1), 0).r;
}
#endif

bool shouldBevelCorner(
    vec4 K, vec4 A, vec4 B, vec4 O,
    ivec2 dims, ivec2 i0, ivec2 s1Off, ivec2 s2Off
) {
    vec4 M = 0.5 * (A + B);
    float dAB = colorDist(A, B);
    float dKA = colorDist(K, A);
    float dKB = colorDist(K, B);
    float minDK = min(dKA, dKB);
    if (dAB >= 0.22 || dAB * 2.0 >= minDK || minDK <= 0.08) {
        return false;
    }
    float dOM = colorDist(O, M);
    float dKM = colorDist(K, M);
    if (dOM < dKM * 0.65) {
        return true;
    }
    if (M.a > K.a + 0.25 && O.a < M.a - 0.25) {
        return true;
    }
    if (dOM < 0.22) {
        vec4 S1 = fetchArt(dims, i0 + s1Off);
        vec4 S2 = fetchArt(dims, i0 + s2Off);
        float dKS = min(colorDist(K, S1), colorDist(K, S2));
        return dKS < 0.24 && dKS * 1.8 < minDK;
    }
    return false;
}

vec4 catmullRomWeights(float t) {
    float t2 = t * t;
    float t3 = t2 * t;
    return vec4(
        -0.5 * t + t2 - 0.5 * t3,
        1.0 - 2.5 * t2 + 1.5 * t3,
        0.5 * t + 2.0 * t2 - 1.5 * t3,
        -0.5 * t2 + 0.5 * t3
    );
}

vec4 catmullRomSlopes(float t) {
    return vec4(
        -0.5 + 2.0 * t - 1.5 * t * t,
        -5.0 * t + 4.5 * t * t,
        0.5 + 4.0 * t - 4.5 * t * t,
        -t + 1.5 * t * t
    );
}

vec4 bSplineWeights(float t) {
    float u = 1.0 - t;
    float t2 = t * t;
    float t3 = t2 * t;
    return vec4(u * u * u, 3.0 * t3 - 6.0 * t2 + 4.0, -3.0 * t3 + 3.0 * t2 + 3.0 * t + 1.0, t3) / 6.0;
}

vec4 bSplineSlopes(float t) {
    float u = 1.0 - t;
    return vec4(-0.5 * u * u, 1.5 * t * t - 2.0 * t, -1.5 * t * t + t + 0.5, 0.5 * t * t);
}

int spriteQualityBits() {
    return int(round(fract(inDepthInterval.w) * 8.0));
}

bool smoothEdgesRequested() {
    return (spriteQualityBits() & 2) != 0;
}

float magnification(vec2 fw) {
    return smoothstep(0.95, 0.7, max(fw.x, fw.y));
}

const float edgeSmoothing = 0.75;
const float edgeSoftness = 1.0;
const float fringeDepthCoverage = 0.5;

vec4 reshapeEdge(
    vec4 shaped, vec4 c00, vec4 c10, vec4 c01, vec4 c11,
    vec2 texel, vec2 fw, ivec2 dims
) {
    float magnify = magnification(fw);
    float semiCount = semiTap(c00.a) + semiTap(c10.a) + semiTap(c01.a) + semiTap(c11.a);
    float minA = min(min(c00.a, c10.a), min(c01.a, c11.a));
    if (magnify <= 0.0 || semiCount > 2.5 || minA >= 0.99) {
        return shaped;
    }

    vec2 p = texel - 0.5;
    ivec2 i0 = ivec2(floor(p));
    vec2 f = p - vec2(i0);
    vec4 cx = catmullRomWeights(f.x);
    vec4 cy = catmullRomWeights(f.y);
    vec4 cdx = catmullRomSlopes(f.x);
    vec4 cdy = catmullRomSlopes(f.y);
    vec4 bx = bSplineWeights(f.x);
    vec4 by = bSplineWeights(f.y);
    vec4 bdx = bSplineSlopes(f.x);
    vec4 bdy = bSplineSlopes(f.y);

    vec3 crField = vec3(0.0);
    vec3 bsField = vec3(0.0);
    vec4 spread = vec4(0.0);
    for (int dy = 0; dy < 4; dy++) {
        vec4 t0 = fetchArt(dims, i0 + ivec2(-1, dy - 1));
        vec4 t1 = fetchArt(dims, i0 + ivec2(0, dy - 1));
        vec4 t2 = fetchArt(dims, i0 + ivec2(1, dy - 1));
        vec4 t3 = fetchArt(dims, i0 + ivec2(2, dy - 1));
        vec4 row = vec4(t0.a, t1.a, t2.a, t3.a);
        crField += vec3(dot(row, cx) * cy[dy], dot(row, cdx) * cy[dy], dot(row, cx) * cdy[dy]);
        bsField += vec3(dot(row, bx) * by[dy], dot(row, bdx) * by[dy], dot(row, bx) * bdy[dy]);
        spread += (t0 * bx.x + t1 * bx.y + t2 * bx.z + t3 * bx.w) * by[dy];
    }
    vec3 field = mix(crField, bsField, edgeSmoothing);
    vec2 edgeFw = max(fw, vec2(edgeSoftness));
    float screenSlope = abs(field.y) * edgeFw.x + abs(field.z) * edgeFw.y;
    float coverage = clamp((field.x - 0.5) / max(screenSlope, 1e-4) + 0.5, 0.0, 1.0);

    vec4 bilinear = mix(mix(c00, c10, f.x), mix(c01, c11, f.x), f.y);
    vec4 source = shaped.a > 0.02 ? shaped : (bilinear.a > 0.02 ? bilinear : spread);
    vec4 rebuilt = source.a > 1e-4 ? vec4(source.rgb / source.a * coverage, coverage) : vec4(0.0);
    return mix(shaped, rebuilt, magnify);
}

void main() {
#ifdef SPRITE_ATLAS
    ivec2 artDims = ivec2(abs(inAtlas.zw));
    ivec2 depthDims = artDims;
    vec2 inUV = (gl_FragCoord.xy - inRect.xy) * inRect.zw;
    if (inAtlas.z < 0.0) inUV.x = 1.0 - inUV.x;
#else
    ivec2 artDims = textureSize(art, 0);
    ivec2 depthDims = textureSize(depthMap, 0);
#endif
    vec2 texSize = vec2(artDims);
    vec2 halfTexel = 0.5 / texSize;
    vec2 clampedUV = clamp(inUV, halfTexel, 1.0 - halfTexel);
    vec2 texel = clampedUV * texSize;
#ifdef SPRITE_ATLAS
    vec2 fw = max(texSize * inRect.zw, vec2(1e-4));
#else
    vec2 fw = max(fwidth(texel), vec2(1e-4));
#endif
    // inDepthInterval.z: alpha cutoff; edge pass below 0 draws only the mostly covered band, above 1 only the rest.
    float cutoff = inDepthInterval.z < 0.0 ? -inDepthInterval.z : (inDepthInterval.z > 1.0 ? inDepthInterval.z - 1.0 : inDepthInterval.z);

    // inDepthInterval.w < 0.5: non-AA two-pass mode (0 = core Z-write, -1 = fringe blend).
    if (inDepthInterval.w < 0.5) {
        ivec2 nearest = clamp(ivec2(clamp(inUV, 0.0, 1.0) * texSize), ivec2(0), artDims - 1);
        vec4 raw = fetchArt(artDims, nearest);
        ivec2 depthCoord = clamp(ivec2(clamp(inUV, 0.0, 1.0) * vec2(depthDims)), ivec2(0), depthDims - 1);
        float d = fetchDepth(depthDims, depthCoord);
        if (d >= 1.0) discard;
        if (inDepthInterval.w < -0.5) {
            float rawLow = inDepthInterval.z < 0.0 ? min(fringeDepthCoverage, cutoff) : (1.0 / 255.0);
            float rawHigh = inDepthInterval.z > 1.0 ? min(fringeDepthCoverage, cutoff) : cutoff;
            if (raw.a >= rawHigh || raw.a < rawLow) discard;
            float stepBias = max(2e-6, 0.25 * abs(inDepthInterval.y - inDepthInterval.x) / 254.0);
            color = SPRITE_OUT(raw * inTint);
            gl_FragDepth = SPRITE_DEPTH(max(0.0, mix(inDepthInterval.x, inDepthInterval.y, d * 255.0 / 254.0) - stepBias));
            return;
        }
        if (raw.a < cutoff) discard;
        raw.rgb /= max(raw.a, 1e-4);
        raw.a = 1.0;
        color = SPRITE_OUT(raw * inTint);
        gl_FragDepth = SPRITE_DEPTH(mix(inDepthInterval.x, inDepthInterval.y, d * 255.0 / 254.0));
        return;
    }

    vec2 p = texel - 0.5;
    ivec2 i0 = ivec2(floor(p));
    vec2 f = p - vec2(i0);

    bool minified = max(fw.x, fw.y) > 1.05;
    vec4 c00 = vec4(0.0);
    vec4 c10 = vec4(0.0);
    vec4 c01 = vec4(0.0);
    vec4 c11 = vec4(0.0);
    float w00 = (1.0 - f.x) * (1.0 - f.y);
    float w10 = f.x * (1.0 - f.y);
    float w01 = (1.0 - f.x) * f.y;
    float w11 = f.x * f.y;
    vec4 sampled;
    float maxTapA;
    if (minified) {
#ifdef SPRITE_ATLAS
        sampled = texture(art, (inAtlas.xy + clampedUV * texSize) / vec2(textureSize(art, 0)));
#else
        sampled = texture(art, clampedUV);
#endif
        if (sampled.a < (1.0 / 255.0)) discard;
        maxTapA = sampled.a;
        c00 = fetchArt(artDims, i0);
        c10 = fetchArt(artDims, i0 + ivec2(1, 0));
        c01 = fetchArt(artDims, i0 + ivec2(0, 1));
        c11 = fetchArt(artDims, i0 + ivec2(1, 1));
    } else {
        c00 = fetchArt(artDims, i0);
        c10 = fetchArt(artDims, i0 + ivec2(1, 0));
        c01 = fetchArt(artDims, i0 + ivec2(0, 1));
        c11 = fetchArt(artDims, i0 + ivec2(1, 1));
        maxTapA = max(max(c00.a, c10.a), max(c01.a, c11.a));
        if (maxTapA < (1.0 / 255.0)) discard;
        float semiX = mix(max(semiTap(c00.a), semiTap(c10.a)), max(semiTap(c01.a), semiTap(c11.a)), f.y);
        float semiY = mix(max(semiTap(c00.a), semiTap(c01.a)), max(semiTap(c10.a), semiTap(c11.a)), f.x);
        vec2 baseFw = min(fw, vec2(1.0));
        vec2 effFw = vec2(
            mix(baseFw.x, max(baseFw.x, 0.85), semiX),
            mix(baseFw.y, max(baseFw.y, 0.85), semiY)
        );
        vec2 ws = clamp((f - 0.5) / effFw + 0.5, 0.0, 1.0);
        ws = ws * ws * (3.0 - 2.0 * ws);

        w00 = (1.0 - ws.x) * (1.0 - ws.y);
        w10 = ws.x * (1.0 - ws.y);
        w01 = (1.0 - ws.x) * ws.y;
        w11 = ws.x * ws.y;

        float aaWidth = clamp(0.5 * max(effFw.x, effFw.y), 0.06, 0.5);
        if (f.x + f.y < 0.5 + aaWidth) {
            if (shouldBevelCorner(c00, c10, c01, c11, artDims, i0, ivec2(-1, 1), ivec2(1, -1))) {
                float bevel = 1.0 - smoothstep(0.5 - aaWidth, 0.5 + aaWidth, f.x + f.y);
                float cut = max(0.0, w00 - bevel);
                w00 -= cut;
                w10 += 0.5 * cut;
                w01 += 0.5 * cut;
            }
        } else if ((1.0 - f.x) + (1.0 - f.y) < 0.5 + aaWidth) {
            if (shouldBevelCorner(c11, c10, c01, c00, artDims, i0, ivec2(2, 0), ivec2(0, 2))) {
                float bevel = 1.0 - smoothstep(0.5 - aaWidth, 0.5 + aaWidth, (1.0 - f.x) + (1.0 - f.y));
                float cut = max(0.0, w11 - bevel);
                w11 -= cut;
                w10 += 0.5 * cut;
                w01 += 0.5 * cut;
            }
        } else if ((1.0 - f.x) + f.y < 0.5 + aaWidth) {
            if (shouldBevelCorner(c10, c00, c11, c01, artDims, i0, ivec2(2, 1), ivec2(0, -1))) {
                float bevel = 1.0 - smoothstep(0.5 - aaWidth, 0.5 + aaWidth, (1.0 - f.x) + f.y);
                float cut = max(0.0, w10 - bevel);
                w10 -= cut;
                w00 += 0.5 * cut;
                w11 += 0.5 * cut;
            }
        } else if (f.x + (1.0 - f.y) < 0.5 + aaWidth) {
            if (shouldBevelCorner(c01, c00, c11, c10, artDims, i0, ivec2(-1, 0), ivec2(1, 2))) {
                float bevel = 1.0 - smoothstep(0.5 - aaWidth, 0.5 + aaWidth, f.x + (1.0 - f.y));
                float cut = max(0.0, w01 - bevel);
                w01 -= cut;
                w00 += 0.5 * cut;
                w11 += 0.5 * cut;
            }
        }
        sampled = c00 * w00 + c10 * w10 + c01 * w01 + c11 * w11;
        if (smoothEdgesRequested()) {
            sampled = reshapeEdge(sampled, c00, c10, c01, c11, texel, fw, artDims);
        }
    }

    float coreCutoff = (minified || maxTapA >= cutoff) ? min(cutoff, 0.49) : cutoff;
    bool isEdgePass = inDepthInterval.w > 1.5;
    if (isEdgePass) {
        float bandLow = inDepthInterval.z < 0.0 ? min(fringeDepthCoverage, coreCutoff) : (1.0 / 255.0);
        float bandHigh = inDepthInterval.z > 1.0 ? min(fringeDepthCoverage, coreCutoff) : coreCutoff;
        if (sampled.a >= bandHigh || sampled.a < bandLow) discard;
    } else {
        if (sampled.a < coreCutoff) discard;
        sampled = vec4(sampled.rgb / max(sampled.a, 1e-4), 1.0);
    }

    float d00 = fetchDepth(depthDims, i0);
    float d10 = fetchDepth(depthDims, i0 + ivec2(1, 0));
    float d01 = fetchDepth(depthDims, i0 + ivec2(0, 1));
    float d11 = fetchDepth(depthDims, i0 + ivec2(1, 1));

    float minValidD = 2.0;
    float maxValidD = -1.0;
    float minCoreD = 2.0;
    if (d00 < 1.0 && c00.a > 0.0) { minValidD = min(minValidD, d00); maxValidD = max(maxValidD, d00); if (c00.a >= 0.5) minCoreD = min(minCoreD, d00); }
    if (d10 < 1.0 && c10.a > 0.0) { minValidD = min(minValidD, d10); maxValidD = max(maxValidD, d10); if (c10.a >= 0.5) minCoreD = min(minCoreD, d10); }
    if (d01 < 1.0 && c01.a > 0.0) { minValidD = min(minValidD, d01); maxValidD = max(maxValidD, d01); if (c01.a >= 0.5) minCoreD = min(minCoreD, d01); }
    if (d11 < 1.0 && c11.a > 0.0) { minValidD = min(minValidD, d11); maxValidD = max(maxValidD, d11); if (c11.a >= 0.5) minCoreD = min(minCoreD, d11); }
    if (minValidD >= 1.0 && minified) {
        int r = max(1, int(round(0.5 * max(fw.x, fw.y))));
        ivec2 center = clamp(ivec2(texel), ivec2(0), depthDims - 1);
        float n0 = fetchDepth(depthDims, center + ivec2(-r, -r));
        float n1 = fetchDepth(depthDims, center + ivec2( r, -r));
        float n2 = fetchDepth(depthDims, center + ivec2(-r,  r));
        float n3 = fetchDepth(depthDims, center + ivec2( r,  r));
        if (n0 < 1.0) minValidD = min(minValidD, n0);
        if (n1 < 1.0) minValidD = min(minValidD, n1);
        if (n2 < 1.0) minValidD = min(minValidD, n2);
        if (n3 < 1.0) minValidD = min(minValidD, n3);
        maxValidD = minValidD;
    }
    if (minValidD >= 1.0) discard;

    float resolvedDepth;
    if (isEdgePass) {
        resolvedDepth = minCoreD < 1.0 ? minCoreD : minValidD;
    } else if (maxValidD - minValidD <= (4.0 / 255.0)) {
        float dw00 = (d00 < 1.0 && c00.a > 0.0) ? w00 * c00.a : 0.0;
        float dw10 = (d10 < 1.0 && c10.a > 0.0) ? w10 * c10.a : 0.0;
        float dw01 = (d01 < 1.0 && c01.a > 0.0) ? w01 * c01.a : 0.0;
        float dw11 = (d11 < 1.0 && c11.a > 0.0) ? w11 * c11.a : 0.0;
        float dwSum = dw00 + dw10 + dw01 + dw11;
        resolvedDepth = dwSum > 1e-5 ? (d00 * dw00 + d10 * dw10 + d01 * dw01 + d11 * dw11) / dwSum : minValidD;
    } else {
        float frontCut = minValidD + (4.0 / 255.0);
        float fW = 0.0, fD = 0.0, bW = 0.0, bD = 0.0;
        if (d00 < 1.0 && c00.a > 0.0) { float tw = w00 * c00.a; if (d00 <= frontCut) { fW += tw; fD += d00 * tw; } else { bW += tw; bD += d00 * tw; } }
        if (d10 < 1.0 && c10.a > 0.0) { float tw = w10 * c10.a; if (d10 <= frontCut) { fW += tw; fD += d10 * tw; } else { bW += tw; bD += d10 * tw; } }
        if (d01 < 1.0 && c01.a > 0.0) { float tw = w01 * c01.a; if (d01 <= frontCut) { fW += tw; fD += d01 * tw; } else { bW += tw; bD += d01 * tw; } }
        if (d11 < 1.0 && c11.a > 0.0) { float tw = w11 * c11.a; if (d11 <= frontCut) { fW += tw; fD += d11 * tw; } else { bW += tw; bD += d11 * tw; } }
        resolvedDepth = (fW >= bW && fW > 1e-5) ? (fD / fW) : (bW > 1e-5 ? (bD / bW) : (minCoreD < 1.0 ? minCoreD : minValidD));
    }

    float fragZ = mix(inDepthInterval.x, inDepthInterval.y, resolvedDepth * 255.0 / 254.0);
    if (isEdgePass) {
        float stepBias = max(2e-6, 0.25 * abs(inDepthInterval.y - inDepthInterval.x) / 254.0);
        fragZ = max(0.0, fragZ - stepBias);
    }
    color = SPRITE_OUT(sampled * inTint);
    gl_FragDepth = SPRITE_DEPTH(fragZ);
}
