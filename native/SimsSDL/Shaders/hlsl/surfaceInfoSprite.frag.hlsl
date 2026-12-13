Texture2D<float4> art : register(t0, space2);
SamplerState _art_sampler : register(s0, space2);
Texture2D<float4> depthMap : register(t1, space2);
SamplerState _depthMap_sampler : register(s1, space2);

static float gl_FragDepth;
static float4 inDepthInterval;
static float2 inUV;
static float4 color;
static float4 inTint;

struct SPIRV_Cross_Input
{
    float2 inUV : TEXCOORD0;
    nointerpolation float4 inTint : TEXCOORD1;
    nointerpolation float4 inDepthInterval : TEXCOORD2;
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
    bool _191 = dAB >= 0.2199999988079071044921875f;
    bool _200;
    if (!_191)
    {
        _200 = (dAB * 2.0f) >= minDK;
    }
    else
    {
        _200 = _191;
    }
    if (_200 || (minDK <= 0.07999999821186065673828125f))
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
    bool _235 = M.w > (K.w + 0.25f);
    bool _244;
    if (_235)
    {
        _244 = O.w < (M.w - 0.25f);
    }
    else
    {
        _244 = _235;
    }
    if (_244)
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
        bool _282 = dKS < 0.23999999463558197021484375f;
        bool _290;
        if (_282)
        {
            _290 = (dKS * 1.7999999523162841796875f) < minDK;
        }
        else
        {
            _290 = _282;
        }
        return _290;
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
    float4 _766;
    if (shaped.w > 0.0199999995529651641845703125f)
    {
        _766 = shaped;
    }
    else
    {
        bool4 _777 = (bilinear.w > 0.0199999995529651641845703125f).xxxx;
        _766 = float4(_777.x ? bilinear.x : spread.x, _777.y ? bilinear.y : spread.y, _777.z ? bilinear.z : spread.z, _777.w ? bilinear.w : spread.w);
    }
    float4 source = _766;
    float4 _784;
    if (source.w > 9.9999997473787516355514526367188e-05f)
    {
        _784 = float4((source.xyz / source.w.xxx) * coverage, coverage);
    }
    else
    {
        _784 = 0.0f.xxxx;
    }
    float4 rebuilt = _784;
    return lerp(shaped, rebuilt, magnify.xxxx);
}

void frag_main()
{
    uint _812_dummy_parameter;
    int2 artDims = int2(spvTextureSize(art, uint(0), _812_dummy_parameter));
    uint _816_dummy_parameter;
    int2 depthDims = int2(spvTextureSize(depthMap, uint(0), _816_dummy_parameter));
    float2 texSize = float2(artDims);
    float2 halfTexel = 0.5f.xx / texSize;
    float2 clampedUV = clamp(inUV, halfTexel, 1.0f.xx - halfTexel);
    float2 texel = clampedUV * texSize;
    float2 fw = max(fwidth(texel), 9.9999997473787516355514526367188e-05f.xx);
    float _846;
    if (inDepthInterval.z < 0.0f)
    {
        _846 = -inDepthInterval.z;
    }
    else
    {
        float _856;
        if (inDepthInterval.z > 1.0f)
        {
            _856 = inDepthInterval.z - 1.0f;
        }
        else
        {
            _856 = inDepthInterval.z;
        }
        _846 = _856;
    }
    float cutoff = _846;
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
            float _923;
            if (inDepthInterval.z < 0.0f)
            {
                _923 = min(0.5f, cutoff);
            }
            else
            {
                _923 = 0.0039215688593685626983642578125f;
            }
            float rawLow = _923;
            float _935;
            if (inDepthInterval.z > 1.0f)
            {
                _935 = min(0.5f, cutoff);
            }
            else
            {
                _935 = cutoff;
            }
            float rawHigh = _935;
            bool _946 = raw.w >= rawHigh;
            bool _954;
            if (!_946)
            {
                _954 = raw.w < rawLow;
            }
            else
            {
                _954 = _946;
            }
            if (_954)
            {
                discard;
            }
            float stepBias = max(1.9999999949504854157567024230957e-06f, (0.25f * abs(inDepthInterval.y - inDepthInterval.x)) / 254.0f);
            color = inTint;
            gl_FragDepth = max(0.0f, max(0.0f, lerp(inDepthInterval.x, inDepthInterval.y, (d * 255.0f) / 254.0f) - stepBias) - 9.9999997473787516355514526367188e-06f);
            return;
        }
        if (raw.w < cutoff)
        {
            discard;
        }
        float _1000 = raw.w;
        float4 _1002 = raw;
        float3 _1005 = _1002.xyz / max(_1000, 9.9999997473787516355514526367188e-05f).xxx;
        raw.x = _1005.x;
        raw.y = _1005.y;
        raw.z = _1005.z;
        raw.w = 1.0f;
        color = inTint;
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
        int2 param_4 = artDims;
        int2 param_5 = i0;
        c00 = fetchArt(param_4, param_5);
        int2 param_6 = artDims;
        int2 param_7 = i0 + int2(1, 0);
        c10 = fetchArt(param_6, param_7);
        int2 param_8 = artDims;
        int2 param_9 = i0 + int2(0, 1);
        c01 = fetchArt(param_8, param_9);
        int2 param_10 = artDims;
        int2 param_11 = i0 + int2(1, 1);
        c11 = fetchArt(param_10, param_11);
    }
    else
    {
        int2 param_12 = artDims;
        int2 param_13 = i0;
        c00 = fetchArt(param_12, param_13);
        int2 param_14 = artDims;
        int2 param_15 = i0 + int2(1, 0);
        c10 = fetchArt(param_14, param_15);
        int2 param_16 = artDims;
        int2 param_17 = i0 + int2(0, 1);
        c01 = fetchArt(param_16, param_17);
        int2 param_18 = artDims;
        int2 param_19 = i0 + int2(1, 1);
        c11 = fetchArt(param_18, param_19);
        maxTapA = max(max(c00.w, c10.w), max(c01.w, c11.w));
        if (maxTapA < 0.0039215688593685626983642578125f)
        {
            discard;
        }
        float param_20 = c00.w;
        float param_21 = c10.w;
        float param_22 = c01.w;
        float param_23 = c11.w;
        float semiX = lerp(max(semiTap(param_20), semiTap(param_21)), max(semiTap(param_22), semiTap(param_23)), f.y);
        float param_24 = c00.w;
        float param_25 = c01.w;
        float param_26 = c10.w;
        float param_27 = c11.w;
        float semiY = lerp(max(semiTap(param_24), semiTap(param_25)), max(semiTap(param_26), semiTap(param_27)), f.x);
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
            float4 param_28 = c00;
            float4 param_29 = c10;
            float4 param_30 = c01;
            float4 param_31 = c11;
            int2 param_32 = artDims;
            int2 param_33 = i0;
            int2 param_34 = int2(-1, 1);
            int2 param_35 = int2(1, -1);
            if (shouldBevelCorner(param_28, param_29, param_30, param_31, param_32, param_33, param_34, param_35))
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
                float4 param_36 = c11;
                float4 param_37 = c10;
                float4 param_38 = c01;
                float4 param_39 = c00;
                int2 param_40 = artDims;
                int2 param_41 = i0;
                int2 param_42 = int2(2, 0);
                int2 param_43 = int2(0, 2);
                if (shouldBevelCorner(param_36, param_37, param_38, param_39, param_40, param_41, param_42, param_43))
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
                    float4 param_44 = c10;
                    float4 param_45 = c00;
                    float4 param_46 = c11;
                    float4 param_47 = c01;
                    int2 param_48 = artDims;
                    int2 param_49 = i0;
                    int2 param_50 = int2(2, 1);
                    int2 param_51 = int2(0, -1);
                    if (shouldBevelCorner(param_44, param_45, param_46, param_47, param_48, param_49, param_50, param_51))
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
                        float4 param_52 = c01;
                        float4 param_53 = c00;
                        float4 param_54 = c11;
                        float4 param_55 = c10;
                        int2 param_56 = artDims;
                        int2 param_57 = i0;
                        int2 param_58 = int2(-1, 0);
                        int2 param_59 = int2(1, 2);
                        if (shouldBevelCorner(param_52, param_53, param_54, param_55, param_56, param_57, param_58, param_59))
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
            float4 param_60 = sampled;
            float4 param_61 = c00;
            float4 param_62 = c10;
            float4 param_63 = c01;
            float4 param_64 = c11;
            float2 param_65 = texel;
            float2 param_66 = fw;
            int2 param_67 = artDims;
            sampled = reshapeEdge(param_60, param_61, param_62, param_63, param_64, param_65, param_66, param_67);
        }
    }
    float _1557;
    if (minified || (maxTapA >= cutoff))
    {
        _1557 = min(cutoff, 0.4900000095367431640625f);
    }
    else
    {
        _1557 = cutoff;
    }
    float coreCutoff = _1557;
    bool isEdgePass = inDepthInterval.w > 1.5f;
    if (isEdgePass)
    {
        float _1577;
        if (inDepthInterval.z < 0.0f)
        {
            _1577 = min(0.5f, coreCutoff);
        }
        else
        {
            _1577 = 0.0039215688593685626983642578125f;
        }
        float bandLow = _1577;
        float _1588;
        if (inDepthInterval.z > 1.0f)
        {
            _1588 = min(0.5f, coreCutoff);
        }
        else
        {
            _1588 = coreCutoff;
        }
        float bandHigh = _1588;
        bool _1599 = sampled.w >= bandHigh;
        bool _1607;
        if (!_1599)
        {
            _1607 = sampled.w < bandLow;
        }
        else
        {
            _1607 = _1599;
        }
        if (_1607)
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
    int2 param_68 = depthDims;
    int2 param_69 = i0;
    float d00 = fetchDepth(param_68, param_69);
    int2 param_70 = depthDims;
    int2 param_71 = i0 + int2(1, 0);
    float d10 = fetchDepth(param_70, param_71);
    int2 param_72 = depthDims;
    int2 param_73 = i0 + int2(0, 1);
    float d01 = fetchDepth(param_72, param_73);
    int2 param_74 = depthDims;
    int2 param_75 = i0 + int2(1, 1);
    float d11 = fetchDepth(param_74, param_75);
    float minValidD = 2.0f;
    float maxValidD = -1.0f;
    float minCoreD = 2.0f;
    bool _1662 = d00 < 1.0f;
    bool _1668;
    if (_1662)
    {
        _1668 = c00.w > 0.0f;
    }
    else
    {
        _1668 = _1662;
    }
    if (_1668)
    {
        minValidD = min(minValidD, d00);
        maxValidD = max(maxValidD, d00);
        if (c00.w >= 0.5f)
        {
            minCoreD = min(minCoreD, d00);
        }
    }
    bool _1686 = d10 < 1.0f;
    bool _1692;
    if (_1686)
    {
        _1692 = c10.w > 0.0f;
    }
    else
    {
        _1692 = _1686;
    }
    if (_1692)
    {
        minValidD = min(minValidD, d10);
        maxValidD = max(maxValidD, d10);
        if (c10.w >= 0.5f)
        {
            minCoreD = min(minCoreD, d10);
        }
    }
    bool _1710 = d01 < 1.0f;
    bool _1716;
    if (_1710)
    {
        _1716 = c01.w > 0.0f;
    }
    else
    {
        _1716 = _1710;
    }
    if (_1716)
    {
        minValidD = min(minValidD, d01);
        maxValidD = max(maxValidD, d01);
        if (c01.w >= 0.5f)
        {
            minCoreD = min(minCoreD, d01);
        }
    }
    bool _1734 = d11 < 1.0f;
    bool _1740;
    if (_1734)
    {
        _1740 = c11.w > 0.0f;
    }
    else
    {
        _1740 = _1734;
    }
    if (_1740)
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
        int2 param_76 = depthDims;
        int2 param_77 = center + int2(-r, -r);
        float n0 = fetchDepth(param_76, param_77);
        int2 param_78 = depthDims;
        int2 param_79 = center + int2(r, -r);
        float n1 = fetchDepth(param_78, param_79);
        int2 param_80 = depthDims;
        int2 param_81 = center + int2(-r, r);
        float n2 = fetchDepth(param_80, param_81);
        int2 param_82 = depthDims;
        int2 param_83 = center + r.xx;
        float n3 = fetchDepth(param_82, param_83);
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
            bool _1876 = d00 < 1.0f;
            bool _1882;
            if (_1876)
            {
                _1882 = c00.w > 0.0f;
            }
            else
            {
                _1882 = _1876;
            }
            float _1883;
            if (_1882)
            {
                _1883 = w00 * c00.w;
            }
            else
            {
                _1883 = 0.0f;
            }
            float dw00 = _1883;
            bool _1894 = d10 < 1.0f;
            bool _1900;
            if (_1894)
            {
                _1900 = c10.w > 0.0f;
            }
            else
            {
                _1900 = _1894;
            }
            float _1901;
            if (_1900)
            {
                _1901 = w10 * c10.w;
            }
            else
            {
                _1901 = 0.0f;
            }
            float dw10 = _1901;
            bool _1912 = d01 < 1.0f;
            bool _1918;
            if (_1912)
            {
                _1918 = c01.w > 0.0f;
            }
            else
            {
                _1918 = _1912;
            }
            float _1919;
            if (_1918)
            {
                _1919 = w01 * c01.w;
            }
            else
            {
                _1919 = 0.0f;
            }
            float dw01 = _1919;
            bool _1930 = d11 < 1.0f;
            bool _1936;
            if (_1930)
            {
                _1936 = c11.w > 0.0f;
            }
            else
            {
                _1936 = _1930;
            }
            float _1937;
            if (_1936)
            {
                _1937 = w11 * c11.w;
            }
            else
            {
                _1937 = 0.0f;
            }
            float dw11 = _1937;
            float dwSum = ((dw00 + dw10) + dw01) + dw11;
            float _1956;
            if (dwSum > 9.9999997473787516355514526367188e-06f)
            {
                _1956 = ((((d00 * dw00) + (d10 * dw10)) + (d01 * dw01)) + (d11 * dw11)) / dwSum;
            }
            else
            {
                _1956 = minValidD;
            }
            resolvedDepth = _1956;
        }
        else
        {
            float frontCut = minValidD + 0.01568627543747425079345703125f;
            float fW = 0.0f;
            float fD = 0.0f;
            float bW = 0.0f;
            float bD = 0.0f;
            bool _1988 = d00 < 1.0f;
            bool _1994;
            if (_1988)
            {
                _1994 = c00.w > 0.0f;
            }
            else
            {
                _1994 = _1988;
            }
            if (_1994)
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
            bool _2025 = d10 < 1.0f;
            bool _2031;
            if (_2025)
            {
                _2031 = c10.w > 0.0f;
            }
            else
            {
                _2031 = _2025;
            }
            if (_2031)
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
            bool _2062 = d01 < 1.0f;
            bool _2068;
            if (_2062)
            {
                _2068 = c01.w > 0.0f;
            }
            else
            {
                _2068 = _2062;
            }
            if (_2068)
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
            bool _2099 = d11 < 1.0f;
            bool _2105;
            if (_2099)
            {
                _2105 = c11.w > 0.0f;
            }
            else
            {
                _2105 = _2099;
            }
            if (_2105)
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
            float _2141;
            if ((fW >= bW) && (fW > 9.9999997473787516355514526367188e-06f))
            {
                _2141 = fD / fW;
            }
            else
            {
                float _2150;
                if (bW > 9.9999997473787516355514526367188e-06f)
                {
                    _2150 = bD / bW;
                }
                else
                {
                    _2150 = (minCoreD < 1.0f) ? minCoreD : minValidD;
                }
                _2141 = _2150;
            }
            resolvedDepth = _2141;
        }
    }
    float fragZ = lerp(inDepthInterval.x, inDepthInterval.y, (resolvedDepth * 255.0f) / 254.0f);
    if (isEdgePass)
    {
        float stepBias_1 = max(1.9999999949504854157567024230957e-06f, (0.25f * abs(inDepthInterval.y - inDepthInterval.x)) / 254.0f);
        fragZ = max(0.0f, fragZ - stepBias_1);
    }
    color = inTint;
    gl_FragDepth = max(0.0f, fragZ - 9.9999997473787516355514526367188e-06f);
}

SPIRV_Cross_Output main(SPIRV_Cross_Input stage_input)
{
    inDepthInterval = stage_input.inDepthInterval;
    inUV = stage_input.inUV;
    inTint = stage_input.inTint;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.gl_FragDepth = gl_FragDepth;
    stage_output.color = color;
    return stage_output;
}
