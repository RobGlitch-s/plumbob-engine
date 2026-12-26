Texture2D<float4> surfaceMask : register(t3, space2);
SamplerState _surfaceMask_sampler : register(s3, space2);
Texture2D<float4> surfaceColor : register(t2, space2);
SamplerState _surfaceColor_sampler : register(s2, space2);
Texture2D<float4> art : register(t0, space2);
SamplerState _art_sampler : register(s0, space2);
Texture2D<float4> depthMap : register(t1, space2);
SamplerState _depthMap_sampler : register(s1, space2);

static float4 gl_FragCoord;
static float gl_FragDepth;
static float4 inDepthInterval;
static float2 inUV;
static float4 color;
static float4 inTint;
static float inOpacity;
static float4 inUVRect;

struct SPIRV_Cross_Input
{
    float2 inUV : TEXCOORD0;
    nointerpolation float4 inTint : TEXCOORD1;
    nointerpolation float4 inDepthInterval : TEXCOORD2;
    nointerpolation float inOpacity : TEXCOORD3;
    nointerpolation float4 inUVRect : TEXCOORD4;
    float4 gl_FragCoord : SV_Position;
};

struct SPIRV_Cross_Output
{
    float4 color : SV_Target0;
    float gl_FragDepth : SV_Depth;
};

uint2 spvTextureSize(Texture2D<float4> Tex, uint Level, out uint Param)
{
    uint2 ret;
    Tex.GetDimensions(Level, ret.x, ret.y, Param);
    return ret;
}

float4 fetchArt(int2 dims, int2 c)
{
    return art.Load(int3(clamp(c, int2(0, 0), dims - int2(1, 1)), 0));
}

float fetchDepth(int2 dims, int2 c)
{
    return depthMap.Load(int3(clamp(c, int2(0, 0), dims - int2(1, 1)), 0)).x;
}

float4 highlighted(float4 c)
{
    float3 lit = c.xyz / max(c.w, 9.9999997473787516355514526367188e-05f).xxx;
    float alpha = c.w;
    uint _107_dummy_parameter;
    if (int2(spvTextureSize(surfaceMask, uint(0), _107_dummy_parameter)).x > 1)
    {
        int2 pixel = int2(gl_FragCoord.xy);
        float4 mask = surfaceMask.Load(int3(pixel, 0));
        if (mask.z > 0.5f)
        {
            discard;
        }
        bool _136 = mask.z < 0.0f;
        bool _143;
        if (!_136)
        {
            _143 = mask.x > 0.5f;
        }
        else
        {
            _143 = _136;
        }
        if (_143)
        {
            lit = surfaceColor.Load(int3(pixel, 0)).xyz;
            alpha *= lerp(0.119999997317790985107421875f, 1.0f, smoothstep(0.0199999995529651641845703125f, 0.180000007152557373046875f, mask.y));
            alpha *= (1.0f - (0.62000000476837158203125f * smoothstep(0.0500000007450580596923828125f, 0.800000011920928955078125f, -mask.z)));
        }
    }
    float3 srgb = lerp(lit * 12.9200000762939453125f, (pow(max(lit, 0.0f.xxx), 0.4166666567325592041015625f.xxx) * 1.05499994754791259765625f) - 0.054999999701976776123046875f.xxx, step(0.003130800090730190277099609375f.xxx, lit));
    srgb = clamp(srgb + 0.0900000035762786865234375f.xxx, 0.0f.xxx, 1.0f.xxx);
    return float4(pow((srgb + 0.054999999701976776123046875f.xxx) / 1.05499994754791259765625f.xxx, 2.400000095367431640625f.xxx) * alpha, alpha);
}

float semiTap(float a)
{
    return float((a > 0.02999999932944774627685546875f) && (a < 0.949999988079071044921875f));
}

float colorDist(float4 a, float4 b)
{
    float3 pa = sqrt(max(a.xyz, 0.0f.xxx));
    float3 pb = sqrt(max(b.xyz, 0.0f.xxx));
    float3 d = pa - pb;
    float da = a.w - b.w;
    return sqrt((dot(d, d) * 0.64999997615814208984375f) + ((da * da) * 1.35000002384185791015625f));
}

bool shouldBevelCorner(float4 K, float4 A, float4 B, float4 O, int2 dims, int2 i0, int2 s1Off, int2 s2Off)
{
    float4 M = (A + B) * 0.5f;
    float4 param = A;
    float4 param_1 = B;
    float dAB = colorDist(param, param_1);
    float4 param_2 = K;
    float4 param_3 = A;
    float dKA = colorDist(param_2, param_3);
    float4 param_4 = K;
    float4 param_5 = B;
    float dKB = colorDist(param_4, param_5);
    float minDK = min(dKA, dKB);
    bool _315 = dAB >= 0.2199999988079071044921875f;
    bool _324;
    if (!_315)
    {
        _324 = (dAB * 2.0f) >= minDK;
    }
    else
    {
        _324 = _315;
    }
    if (_324 || (minDK <= 0.07999999821186065673828125f))
    {
        return false;
    }
    float4 param_6 = O;
    float4 param_7 = M;
    float dOM = colorDist(param_6, param_7);
    float4 param_8 = K;
    float4 param_9 = M;
    float dKM = colorDist(param_8, param_9);
    if (dOM < (dKM * 0.64999997615814208984375f))
    {
        return true;
    }
    bool _359 = M.w > (K.w + 0.25f);
    bool _368;
    if (_359)
    {
        _368 = O.w < (M.w - 0.25f);
    }
    else
    {
        _368 = _359;
    }
    if (_368)
    {
        return true;
    }
    if (dOM < 0.2199999988079071044921875f)
    {
        int2 param_10 = dims;
        int2 param_11 = i0 + s1Off;
        float4 S1 = fetchArt(param_10, param_11);
        int2 param_12 = dims;
        int2 param_13 = i0 + s2Off;
        float4 S2 = fetchArt(param_12, param_13);
        float4 param_14 = K;
        float4 param_15 = S1;
        float4 param_16 = K;
        float4 param_17 = S2;
        float dKS = min(colorDist(param_14, param_15), colorDist(param_16, param_17));
        bool _406 = dKS < 0.23999999463558197021484375f;
        bool _414;
        if (_406)
        {
            _414 = (dKS * 1.7999999523162841796875f) < minDK;
        }
        else
        {
            _414 = _406;
        }
        return _414;
    }
    return false;
}

int spriteQualityBits()
{
    return int(round(frac(inDepthInterval.w) * 8.0f));
}

bool smoothEdgesRequested()
{
    return (spriteQualityBits() & 2) != 0;
}

float magnification(float2 fw)
{
    return smoothstep(0.949999988079071044921875f, 0.699999988079071044921875f, max(fw.x, fw.y));
}

float4 catmullRomWeights(float t)
{
    float t2 = t * t;
    float t3 = t2 * t;
    return float4((((-0.5f) * t) + t2) - (0.5f * t3), (1.0f - (2.5f * t2)) + (1.5f * t3), ((0.5f * t) + (2.0f * t2)) - (1.5f * t3), ((-0.5f) * t2) + (0.5f * t3));
}

float4 catmullRomSlopes(float t)
{
    return float4(((-0.5f) + (2.0f * t)) - ((1.5f * t) * t), ((-5.0f) * t) + ((4.5f * t) * t), (0.5f + (4.0f * t)) - ((4.5f * t) * t), (-t) + ((1.5f * t) * t));
}

float4 bSplineWeights(float t)
{
    float u = 1.0f - t;
    float t2 = t * t;
    float t3 = t2 * t;
    return float4((u * u) * u, ((3.0f * t3) - (6.0f * t2)) + 4.0f, ((((-3.0f) * t3) + (3.0f * t2)) + (3.0f * t)) + 1.0f, t3) / 6.0f.xxxx;
}

float4 bSplineSlopes(float t)
{
    float u = 1.0f - t;
    return float4(((-0.5f) * u) * u, ((1.5f * t) * t) - (2.0f * t), ((((-1.5f) * t) * t) + t) + 0.5f, (0.5f * t) * t);
}

float4 reshapeEdge(float4 shaped, float4 c00, float4 c10, float4 c01, float4 c11, float2 texel, float2 fw, int2 dims)
{
    float2 param = fw;
    float magnify = magnification(param);
    float param_1 = c00.w;
    float param_2 = c10.w;
    float param_3 = c01.w;
    float param_4 = c11.w;
    float semiCount = ((semiTap(param_1) + semiTap(param_2)) + semiTap(param_3)) + semiTap(param_4);
    float minA = min(min(c00.w, c10.w), min(c01.w, c11.w));
    if (((magnify <= 0.0f) || (semiCount > 2.5f)) || (minA >= 0.9900000095367431640625f))
    {
        return shaped;
    }
    float2 p = texel - 0.5f.xx;
    int2 i0 = int2(floor(p));
    float2 f = p - float2(i0);
    float param_5 = f.x;
    float4 cx = catmullRomWeights(param_5);
    float param_6 = f.y;
    float4 cy = catmullRomWeights(param_6);
    float param_7 = f.x;
    float4 cdx = catmullRomSlopes(param_7);
    float param_8 = f.y;
    float4 cdy = catmullRomSlopes(param_8);
    float param_9 = f.x;
    float4 bx = bSplineWeights(param_9);
    float param_10 = f.y;
    float4 by = bSplineWeights(param_10);
    float param_11 = f.x;
    float4 bdx = bSplineSlopes(param_11);
    float param_12 = f.y;
    float4 bdy = bSplineSlopes(param_12);
    float3 crField = 0.0f.xxx;
    float3 bsField = 0.0f.xxx;
    float4 spread = 0.0f.xxxx;
    for (int dy = 0; dy < 4; dy++)
    {
        int2 param_13 = dims;
        int2 param_14 = i0 + int2(-1, dy - 1);
        float4 t0 = fetchArt(param_13, param_14);
        int2 param_15 = dims;
        int2 param_16 = i0 + int2(0, dy - 1);
        float4 t1 = fetchArt(param_15, param_16);
        int2 param_17 = dims;
        int2 param_18 = i0 + int2(1, dy - 1);
        float4 t2 = fetchArt(param_17, param_18);
        int2 param_19 = dims;
        int2 param_20 = i0 + int2(2, dy - 1);
        float4 t3 = fetchArt(param_19, param_20);
        float4 row = float4(t0.w, t1.w, t2.w, t3.w);
        crField += float3(dot(row, cx) * cy[dy], dot(row, cdx) * cy[dy], dot(row, cx) * cdy[dy]);
        bsField += float3(dot(row, bx) * by[dy], dot(row, bdx) * by[dy], dot(row, bx) * bdy[dy]);
        spread += (((((t0 * bx.x) + (t1 * bx.y)) + (t2 * bx.z)) + (t3 * bx.w)) * by[dy]);
    }
    float3 field = lerp(crField, bsField, 0.75f.xxx);
    float2 edgeFw = max(fw, 1.0f.xx);
    float screenSlope = (abs(field.y) * edgeFw.x) + (abs(field.z) * edgeFw.y);
    float coverage = clamp(((field.x - 0.5f) / max(screenSlope, 9.9999997473787516355514526367188e-05f)) + 0.5f, 0.0f, 1.0f);
    float4 bilinear = lerp(lerp(c00, c10, f.x.xxxx), lerp(c01, c11, f.x.xxxx), f.y.xxxx);
    float4 _885;
    if (shaped.w > 0.0199999995529651641845703125f)
    {
        _885 = shaped;
    }
    else
    {
        bool4 _896 = (bilinear.w > 0.0199999995529651641845703125f).xxxx;
        _885 = float4(_896.x ? bilinear.x : spread.x, _896.y ? bilinear.y : spread.y, _896.z ? bilinear.z : spread.z, _896.w ? bilinear.w : spread.w);
    }
    float4 source = _885;
    float4 _903;
    if (source.w > 9.9999997473787516355514526367188e-05f)
    {
        _903 = float4((source.xyz / source.w.xxx) * coverage, coverage);
    }
    else
    {
        _903 = 0.0f.xxxx;
    }
    float4 rebuilt = _903;
    return lerp(shaped, rebuilt, magnify.xxxx);
}

void frag_main()
{
    uint _931_dummy_parameter;
    int2 artDims = int2(spvTextureSize(art, uint(0), _931_dummy_parameter));
    uint _935_dummy_parameter;
    int2 depthDims = int2(spvTextureSize(depthMap, uint(0), _935_dummy_parameter));
    float2 texSize = float2(artDims);
    float2 halfTexel = 0.5f.xx / texSize;
    float2 clampedUV = clamp(inUV, halfTexel, 1.0f.xx - halfTexel);
    float2 texel = clampedUV * texSize;
    float2 fw = max(fwidth(texel), 9.9999997473787516355514526367188e-05f.xx);
    float _965;
    if (inDepthInterval.z < 0.0f)
    {
        _965 = -inDepthInterval.z;
    }
    else
    {
        float _975;
        if (inDepthInterval.z > 1.0f)
        {
            _975 = inDepthInterval.z - 1.0f;
        }
        else
        {
            _975 = inDepthInterval.z;
        }
        _965 = _975;
    }
    float cutoff = _965;
    if (inDepthInterval.w < 0.5f)
    {
        int2 nearest = clamp(int2(clamp(inUV, 0.0f.xx, 1.0f.xx) * texSize), int2(0, 0), artDims - int2(1, 1));
        int2 param = artDims;
        int2 param_1 = nearest;
        float4 raw = fetchArt(param, param_1);
        int2 depthCoord = clamp(int2(clamp(inUV, 0.0f.xx, 1.0f.xx) * float2(depthDims)), int2(0, 0), depthDims - int2(1, 1));
        int2 param_2 = depthDims;
        int2 param_3 = depthCoord;
        float d = fetchDepth(param_2, param_3);
        if (d >= 1.0f)
        {
            discard;
        }
        if (inDepthInterval.w < (-0.5f))
        {
            float _1042;
            if (inDepthInterval.z < 0.0f)
            {
                _1042 = min(0.5f, cutoff);
            }
            else
            {
                _1042 = 0.0039215688593685626983642578125f;
            }
            float rawLow = _1042;
            float _1054;
            if (inDepthInterval.z > 1.0f)
            {
                _1054 = min(0.5f, cutoff);
            }
            else
            {
                _1054 = cutoff;
            }
            float rawHigh = _1054;
            bool _1065 = raw.w >= rawHigh;
            bool _1073;
            if (!_1065)
            {
                _1073 = raw.w < rawLow;
            }
            else
            {
                _1073 = _1065;
            }
            if (_1073)
            {
                discard;
            }
            float stepBias = max(1.9999999949504854157567024230957e-06f, (0.25f * abs(inDepthInterval.y - inDepthInterval.x)) / 254.0f);
            float4 param_4 = raw * inTint;
            float4 _1096 = highlighted(param_4);
            color = _1096;
            gl_FragDepth = max(0.0f, max(0.0f, lerp(inDepthInterval.x, inDepthInterval.y, (d * 255.0f) / 254.0f) - stepBias) - 9.9999997473787516355514526367188e-06f);
            return;
        }
        if (raw.w < cutoff)
        {
            discard;
        }
        float _1123 = raw.w;
        float4 _1125 = raw;
        float3 _1128 = _1125.xyz / max(_1123, 9.9999997473787516355514526367188e-05f).xxx;
        raw.x = _1128.x;
        raw.y = _1128.y;
        raw.z = _1128.z;
        raw.w = 1.0f;
        float4 param_5 = raw * inTint;
        float4 _1140 = highlighted(param_5);
        color = _1140;
        gl_FragDepth = max(0.0f, lerp(inDepthInterval.x, inDepthInterval.y, (d * 255.0f) / 254.0f) - 9.9999997473787516355514526367188e-06f);
        return;
    }
    float2 p = texel - 0.5f.xx;
    int2 i0 = int2(floor(p));
    float2 f = p - float2(i0);
    bool minified = max(fw.x, fw.y) > 1.0499999523162841796875f;
    float4 c00 = 0.0f.xxxx;
    float4 c10 = 0.0f.xxxx;
    float4 c01 = 0.0f.xxxx;
    float4 c11 = 0.0f.xxxx;
    float w00 = (1.0f - f.x) * (1.0f - f.y);
    float w10 = f.x * (1.0f - f.y);
    float w01 = (1.0f - f.x) * f.y;
    float w11 = f.x * f.y;
    float4 sampled;
    float maxTapA;
    if (minified)
    {
        sampled = art.Sample(_art_sampler, clampedUV);
        if (sampled.w < 0.0039215688593685626983642578125f)
        {
            discard;
        }
        maxTapA = sampled.w;
        int2 param_6 = artDims;
        int2 param_7 = i0;
        c00 = fetchArt(param_6, param_7);
        int2 param_8 = artDims;
        int2 param_9 = i0 + int2(1, 0);
        c10 = fetchArt(param_8, param_9);
        int2 param_10 = artDims;
        int2 param_11 = i0 + int2(0, 1);
        c01 = fetchArt(param_10, param_11);
        int2 param_12 = artDims;
        int2 param_13 = i0 + int2(1, 1);
        c11 = fetchArt(param_12, param_13);
    }
    else
    {
        int2 param_14 = artDims;
        int2 param_15 = i0;
        c00 = fetchArt(param_14, param_15);
        int2 param_16 = artDims;
        int2 param_17 = i0 + int2(1, 0);
        c10 = fetchArt(param_16, param_17);
        int2 param_18 = artDims;
        int2 param_19 = i0 + int2(0, 1);
        c01 = fetchArt(param_18, param_19);
        int2 param_20 = artDims;
        int2 param_21 = i0 + int2(1, 1);
        c11 = fetchArt(param_20, param_21);
        maxTapA = max(max(c00.w, c10.w), max(c01.w, c11.w));
        if (maxTapA < 0.0039215688593685626983642578125f)
        {
            discard;
        }
        float param_22 = c00.w;
        float param_23 = c10.w;
        float param_24 = c01.w;
        float param_25 = c11.w;
        float semiX = lerp(max(semiTap(param_22), semiTap(param_23)), max(semiTap(param_24), semiTap(param_25)), f.y);
        float param_26 = c00.w;
        float param_27 = c01.w;
        float param_28 = c10.w;
        float param_29 = c11.w;
        float semiY = lerp(max(semiTap(param_26), semiTap(param_27)), max(semiTap(param_28), semiTap(param_29)), f.x);
        float2 baseFw = min(fw, 1.0f.xx);
        float2 effFw = float2(lerp(baseFw.x, max(baseFw.x, 0.85000002384185791015625f), semiX), lerp(baseFw.y, max(baseFw.y, 0.85000002384185791015625f), semiY));
        float2 ws = clamp(((f - 0.5f.xx) / effFw) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
        ws = (ws * ws) * (3.0f.xx - (ws * 2.0f));
        w00 = (1.0f - ws.x) * (1.0f - ws.y);
        w10 = ws.x * (1.0f - ws.y);
        w01 = (1.0f - ws.x) * ws.y;
        w11 = ws.x * ws.y;
        float aaWidth = clamp(0.5f * max(effFw.x, effFw.y), 0.0599999986588954925537109375f, 0.5f);
        if ((f.x + f.y) < (0.5f + aaWidth))
        {
            float4 param_30 = c00;
            float4 param_31 = c10;
            float4 param_32 = c01;
            float4 param_33 = c11;
            int2 param_34 = artDims;
            int2 param_35 = i0;
            int2 param_36 = int2(-1, 1);
            int2 param_37 = int2(1, -1);
            if (shouldBevelCorner(param_30, param_31, param_32, param_33, param_34, param_35, param_36, param_37))
            {
                float bevel = 1.0f - smoothstep(0.5f - aaWidth, 0.5f + aaWidth, f.x + f.y);
                float cut = max(0.0f, w00 - bevel);
                w00 -= cut;
                w10 += (0.5f * cut);
                w01 += (0.5f * cut);
            }
        }
        else
        {
            if (((1.0f - f.x) + (1.0f - f.y)) < (0.5f + aaWidth))
            {
                float4 param_38 = c11;
                float4 param_39 = c10;
                float4 param_40 = c01;
                float4 param_41 = c00;
                int2 param_42 = artDims;
                int2 param_43 = i0;
                int2 param_44 = int2(2, 0);
                int2 param_45 = int2(0, 2);
                if (shouldBevelCorner(param_38, param_39, param_40, param_41, param_42, param_43, param_44, param_45))
                {
                    float bevel_1 = 1.0f - smoothstep(0.5f - aaWidth, 0.5f + aaWidth, (1.0f - f.x) + (1.0f - f.y));
                    float cut_1 = max(0.0f, w11 - bevel_1);
                    w11 -= cut_1;
                    w10 += (0.5f * cut_1);
                    w01 += (0.5f * cut_1);
                }
            }
            else
            {
                if (((1.0f - f.x) + f.y) < (0.5f + aaWidth))
                {
                    float4 param_46 = c10;
                    float4 param_47 = c00;
                    float4 param_48 = c11;
                    float4 param_49 = c01;
                    int2 param_50 = artDims;
                    int2 param_51 = i0;
                    int2 param_52 = int2(2, 1);
                    int2 param_53 = int2(0, -1);
                    if (shouldBevelCorner(param_46, param_47, param_48, param_49, param_50, param_51, param_52, param_53))
                    {
                        float bevel_2 = 1.0f - smoothstep(0.5f - aaWidth, 0.5f + aaWidth, (1.0f - f.x) + f.y);
                        float cut_2 = max(0.0f, w10 - bevel_2);
                        w10 -= cut_2;
                        w00 += (0.5f * cut_2);
                        w11 += (0.5f * cut_2);
                    }
                }
                else
                {
                    if ((f.x + (1.0f - f.y)) < (0.5f + aaWidth))
                    {
                        float4 param_54 = c01;
                        float4 param_55 = c00;
                        float4 param_56 = c11;
                        float4 param_57 = c10;
                        int2 param_58 = artDims;
                        int2 param_59 = i0;
                        int2 param_60 = int2(-1, 0);
                        int2 param_61 = int2(1, 2);
                        if (shouldBevelCorner(param_54, param_55, param_56, param_57, param_58, param_59, param_60, param_61))
                        {
                            float bevel_3 = 1.0f - smoothstep(0.5f - aaWidth, 0.5f + aaWidth, f.x + (1.0f - f.y));
                            float cut_3 = max(0.0f, w01 - bevel_3);
                            w01 -= cut_3;
                            w00 += (0.5f * cut_3);
                            w11 += (0.5f * cut_3);
                        }
                    }
                }
            }
        }
        sampled = (((c00 * w00) + (c10 * w10)) + (c01 * w01)) + (c11 * w11);
        if (smoothEdgesRequested())
        {
            float4 param_62 = sampled;
            float4 param_63 = c00;
            float4 param_64 = c10;
            float4 param_65 = c01;
            float4 param_66 = c11;
            float2 param_67 = texel;
            float2 param_68 = fw;
            int2 param_69 = artDims;
            sampled = reshapeEdge(param_62, param_63, param_64, param_65, param_66, param_67, param_68, param_69);
        }
    }
    float _1684;
    if (minified || (maxTapA >= cutoff))
    {
        _1684 = min(cutoff, 0.4900000095367431640625f);
    }
    else
    {
        _1684 = cutoff;
    }
    float coreCutoff = _1684;
    bool isEdgePass = inDepthInterval.w > 1.5f;
    if (isEdgePass)
    {
        float _1704;
        if (inDepthInterval.z < 0.0f)
        {
            _1704 = min(0.5f, coreCutoff);
        }
        else
        {
            _1704 = 0.0039215688593685626983642578125f;
        }
        float bandLow = _1704;
        float _1715;
        if (inDepthInterval.z > 1.0f)
        {
            _1715 = min(0.5f, coreCutoff);
        }
        else
        {
            _1715 = coreCutoff;
        }
        float bandHigh = _1715;
        bool _1726 = sampled.w >= bandHigh;
        bool _1734;
        if (!_1726)
        {
            _1734 = sampled.w < bandLow;
        }
        else
        {
            _1734 = _1726;
        }
        if (_1734)
        {
            discard;
        }
    }
    else
    {
        if (sampled.w < coreCutoff)
        {
            discard;
        }
        sampled = float4(sampled.xyz / max(sampled.w, 9.9999997473787516355514526367188e-05f).xxx, 1.0f);
    }
    int2 param_70 = depthDims;
    int2 param_71 = i0;
    float d00 = fetchDepth(param_70, param_71);
    int2 param_72 = depthDims;
    int2 param_73 = i0 + int2(1, 0);
    float d10 = fetchDepth(param_72, param_73);
    int2 param_74 = depthDims;
    int2 param_75 = i0 + int2(0, 1);
    float d01 = fetchDepth(param_74, param_75);
    int2 param_76 = depthDims;
    int2 param_77 = i0 + int2(1, 1);
    float d11 = fetchDepth(param_76, param_77);
    float minValidD = 2.0f;
    float maxValidD = -1.0f;
    float minCoreD = 2.0f;
    bool _1789 = d00 < 1.0f;
    bool _1795;
    if (_1789)
    {
        _1795 = c00.w > 0.0f;
    }
    else
    {
        _1795 = _1789;
    }
    if (_1795)
    {
        minValidD = min(minValidD, d00);
        maxValidD = max(maxValidD, d00);
        if (c00.w >= 0.5f)
        {
            minCoreD = min(minCoreD, d00);
        }
    }
    bool _1813 = d10 < 1.0f;
    bool _1819;
    if (_1813)
    {
        _1819 = c10.w > 0.0f;
    }
    else
    {
        _1819 = _1813;
    }
    if (_1819)
    {
        minValidD = min(minValidD, d10);
        maxValidD = max(maxValidD, d10);
        if (c10.w >= 0.5f)
        {
            minCoreD = min(minCoreD, d10);
        }
    }
    bool _1837 = d01 < 1.0f;
    bool _1843;
    if (_1837)
    {
        _1843 = c01.w > 0.0f;
    }
    else
    {
        _1843 = _1837;
    }
    if (_1843)
    {
        minValidD = min(minValidD, d01);
        maxValidD = max(maxValidD, d01);
        if (c01.w >= 0.5f)
        {
            minCoreD = min(minCoreD, d01);
        }
    }
    bool _1861 = d11 < 1.0f;
    bool _1867;
    if (_1861)
    {
        _1867 = c11.w > 0.0f;
    }
    else
    {
        _1867 = _1861;
    }
    if (_1867)
    {
        minValidD = min(minValidD, d11);
        maxValidD = max(maxValidD, d11);
        if (c11.w >= 0.5f)
        {
            minCoreD = min(minCoreD, d11);
        }
    }
    if ((minValidD >= 1.0f) && minified)
    {
        int r = max(1, int(round(0.5f * max(fw.x, fw.y))));
        int2 center = clamp(int2(texel), int2(0, 0), depthDims - int2(1, 1));
        int2 param_78 = depthDims;
        int2 param_79 = center + int2(-r, -r);
        float n0 = fetchDepth(param_78, param_79);
        int2 param_80 = depthDims;
        int2 param_81 = center + int2(r, -r);
        float n1 = fetchDepth(param_80, param_81);
        int2 param_82 = depthDims;
        int2 param_83 = center + int2(-r, r);
        float n2 = fetchDepth(param_82, param_83);
        int2 param_84 = depthDims;
        int2 param_85 = center + r.xx;
        float n3 = fetchDepth(param_84, param_85);
        if (n0 < 1.0f)
        {
            minValidD = min(minValidD, n0);
        }
        if (n1 < 1.0f)
        {
            minValidD = min(minValidD, n1);
        }
        if (n2 < 1.0f)
        {
            minValidD = min(minValidD, n2);
        }
        if (n3 < 1.0f)
        {
            minValidD = min(minValidD, n3);
        }
        maxValidD = minValidD;
    }
    if (minValidD >= 1.0f)
    {
        discard;
    }
    float resolvedDepth;
    if (isEdgePass)
    {
        resolvedDepth = (minCoreD < 1.0f) ? minCoreD : minValidD;
    }
    else
    {
        if ((maxValidD - minValidD) <= 0.01568627543747425079345703125f)
        {
            bool _2003 = d00 < 1.0f;
            bool _2009;
            if (_2003)
            {
                _2009 = c00.w > 0.0f;
            }
            else
            {
                _2009 = _2003;
            }
            float _2010;
            if (_2009)
            {
                _2010 = w00 * c00.w;
            }
            else
            {
                _2010 = 0.0f;
            }
            float dw00 = _2010;
            bool _2021 = d10 < 1.0f;
            bool _2027;
            if (_2021)
            {
                _2027 = c10.w > 0.0f;
            }
            else
            {
                _2027 = _2021;
            }
            float _2028;
            if (_2027)
            {
                _2028 = w10 * c10.w;
            }
            else
            {
                _2028 = 0.0f;
            }
            float dw10 = _2028;
            bool _2039 = d01 < 1.0f;
            bool _2045;
            if (_2039)
            {
                _2045 = c01.w > 0.0f;
            }
            else
            {
                _2045 = _2039;
            }
            float _2046;
            if (_2045)
            {
                _2046 = w01 * c01.w;
            }
            else
            {
                _2046 = 0.0f;
            }
            float dw01 = _2046;
            bool _2057 = d11 < 1.0f;
            bool _2063;
            if (_2057)
            {
                _2063 = c11.w > 0.0f;
            }
            else
            {
                _2063 = _2057;
            }
            float _2064;
            if (_2063)
            {
                _2064 = w11 * c11.w;
            }
            else
            {
                _2064 = 0.0f;
            }
            float dw11 = _2064;
            float dwSum = ((dw00 + dw10) + dw01) + dw11;
            float _2083;
            if (dwSum > 9.9999997473787516355514526367188e-06f)
            {
                _2083 = ((((d00 * dw00) + (d10 * dw10)) + (d01 * dw01)) + (d11 * dw11)) / dwSum;
            }
            else
            {
                _2083 = minValidD;
            }
            resolvedDepth = _2083;
        }
        else
        {
            float frontCut = minValidD + 0.01568627543747425079345703125f;
            float fW = 0.0f;
            float fD = 0.0f;
            float bW = 0.0f;
            float bD = 0.0f;
            bool _2115 = d00 < 1.0f;
            bool _2121;
            if (_2115)
            {
                _2121 = c00.w > 0.0f;
            }
            else
            {
                _2121 = _2115;
            }
            if (_2121)
            {
                float tw = w00 * c00.w;
                if (d00 <= frontCut)
                {
                    fW += tw;
                    fD += (d00 * tw);
                }
                else
                {
                    bW += tw;
                    bD += (d00 * tw);
                }
            }
            bool _2152 = d10 < 1.0f;
            bool _2158;
            if (_2152)
            {
                _2158 = c10.w > 0.0f;
            }
            else
            {
                _2158 = _2152;
            }
            if (_2158)
            {
                float tw_1 = w10 * c10.w;
                if (d10 <= frontCut)
                {
                    fW += tw_1;
                    fD += (d10 * tw_1);
                }
                else
                {
                    bW += tw_1;
                    bD += (d10 * tw_1);
                }
            }
            bool _2189 = d01 < 1.0f;
            bool _2195;
            if (_2189)
            {
                _2195 = c01.w > 0.0f;
            }
            else
            {
                _2195 = _2189;
            }
            if (_2195)
            {
                float tw_2 = w01 * c01.w;
                if (d01 <= frontCut)
                {
                    fW += tw_2;
                    fD += (d01 * tw_2);
                }
                else
                {
                    bW += tw_2;
                    bD += (d01 * tw_2);
                }
            }
            bool _2226 = d11 < 1.0f;
            bool _2232;
            if (_2226)
            {
                _2232 = c11.w > 0.0f;
            }
            else
            {
                _2232 = _2226;
            }
            if (_2232)
            {
                float tw_3 = w11 * c11.w;
                if (d11 <= frontCut)
                {
                    fW += tw_3;
                    fD += (d11 * tw_3);
                }
                else
                {
                    bW += tw_3;
                    bD += (d11 * tw_3);
                }
            }
            float _2268;
            if ((fW >= bW) && (fW > 9.9999997473787516355514526367188e-06f))
            {
                _2268 = fD / fW;
            }
            else
            {
                float _2277;
                if (bW > 9.9999997473787516355514526367188e-06f)
                {
                    _2277 = bD / bW;
                }
                else
                {
                    _2277 = (minCoreD < 1.0f) ? minCoreD : minValidD;
                }
                _2268 = _2277;
            }
            resolvedDepth = _2268;
        }
    }
    float fragZ = lerp(inDepthInterval.x, inDepthInterval.y, (resolvedDepth * 255.0f) / 254.0f);
    if (isEdgePass)
    {
        float stepBias_1 = max(1.9999999949504854157567024230957e-06f, (0.25f * abs(inDepthInterval.y - inDepthInterval.x)) / 254.0f);
        fragZ = max(0.0f, fragZ - stepBias_1);
    }
    float4 param_86 = sampled * inTint;
    float4 _2321 = highlighted(param_86);
    color = _2321;
    gl_FragDepth = max(0.0f, fragZ - 9.9999997473787516355514526367188e-06f);
}

SPIRV_Cross_Output main(SPIRV_Cross_Input stage_input)
{
    gl_FragCoord = stage_input.gl_FragCoord;
    gl_FragCoord.w = 1.0 / gl_FragCoord.w;
    inDepthInterval = stage_input.inDepthInterval;
    inUV = stage_input.inUV;
    inTint = stage_input.inTint;
    inOpacity = stage_input.inOpacity;
    inUVRect = stage_input.inUVRect;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.gl_FragDepth = gl_FragDepth;
    stage_output.color = color;
    return stage_output;
}
