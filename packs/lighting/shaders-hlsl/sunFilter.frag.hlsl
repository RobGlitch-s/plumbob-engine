struct SurfaceSample
{
    float3 lot;
    float z;
    float soft;
    int cls;
};

static const int2 _845[4] = { int2(1, 0), int2(-1, 0), int2(0, 1), int2(0, -1) };
static const int2 _915[4] = { int2(1, 1), int2(-1, 1), int2(1, -1), int2(-1, -1) };

cbuffer Ambient : register(b0, space3)
{
    float4 ambient_view : packoffset(c0);
    float4 ambient_params : packoffset(c1);
    float4 ambient_light : packoffset(c2);
    float4 ambient_extent : packoffset(c3);
    float4 ambient_lamp : packoffset(c4);
    float4 ambient_contact : packoffset(c5);
    float4 ambient_frame : packoffset(c6);
    float4 ambient_sunLot : packoffset(c7);
    float4 ambient_clouds : packoffset(c8);
    float4 ambient_drift : packoffset(c9);
    float4 ambient_weather : packoffset(c10);
    float4 ambient_tone : packoffset(c11);
    float4 ambient_lamps[64] : packoffset(c12);
    float4 ambient_skyExtra : packoffset(c76);
    float4 ambient_shadowView : packoffset(c77);
    float4 ambient_dynShadowBounds : packoffset(c78);
    float4 ambient_voxShadowBounds : packoffset(c79);
    float4 ambient_roofShadowBounds : packoffset(c80);
    float4 ambient_casterZBounds : packoffset(c81);
    float4 ambient_sceneryShadowView : packoffset(c82);
    float4 ambient_previousView : packoffset(c83);
};

Texture2D<float4> depthMap : register(t1, space2);
SamplerState _depthMap_sampler : register(s1, space2);
Texture2D<float4> groundMap : register(t2, space2);
SamplerState _groundMap_sampler : register(s2, space2);
Texture2D<float4> liftMap : register(t3, space2);
SamplerState _liftMap_sampler : register(s3, space2);
Texture2D<float4> simMaskMap : register(t4, space2);
SamplerState _simMaskMap_sampler : register(s4, space2);
Texture2D<float4> sunRawMap : register(t0, space2);
SamplerState _sunRawMap_sampler : register(s0, space2);

static float4 gl_FragCoord;
static float4 color;

struct SPIRV_Cross_Input
{
    float4 gl_FragCoord : SV_Position;
};

struct SPIRV_Cross_Output
{
    float4 color : SV_Target0;
};

float mod(float x, float y)
{
    return x - y * floor(x / y);
}

float2 mod(float2 x, float2 y)
{
    return x - y * floor(x / y);
}

float3 mod(float3 x, float3 y)
{
    return x - y * floor(x / y);
}

float4 mod(float4 x, float4 y)
{
    return x - y * floor(x / y);
}

uint2 spvTextureSize(Texture2D<float4> Tex, uint Level, out uint Param)
{
    uint2 ret;
    Tex.GetDimensions(Level, ret.x, ret.y, Param);
    return ret;
}

float2 termShift(float s)
{
    return mod(floor(ambient_view.xy + 0.5f.xx), s.xx);
}

float2 termPixel(float2 texel, float s)
{
    float param = s;
    return (texel * s) + termShift(param);
}

void accumPenumbra(float4 s, float spatialW, inout float3 minVal, inout float3 maxVal, inout float penSum, inout float penW)
{
    minVal = min(minVal, s.xyz);
    maxVal = max(maxVal, s.xyz);
    float occ = max(max(1.0f - s.x, 1.0f - s.z), s.y);
    bool _653 = occ > 0.00200000009499490261077880859375f;
    bool _660;
    if (_653)
    {
        _660 = s.w > 0.001000000047497451305389404296875f;
    }
    else
    {
        _660 = _653;
    }
    if (_660)
    {
        float w = occ * spatialW;
        penSum += (w * s.w);
        penW += w;
    }
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _83;
    if (terrain)
    {
        _83 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _83 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _83;
    float _107;
    if (terrain)
    {
        _107 = key;
    }
    else
    {
        _107 = key - (0.800000011920928955078125f * h);
    }
    float s = _107;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

SurfaceSample surfaceSampleAt(int2 pixel, bool hasLift, bool hasSimMask)
{
    SurfaceSample s;
    s.lot = 0.0f.xxx;
    s.z = -100000.0f;
    s.soft = 0.0f;
    s.cls = -1;
    float depth = depthMap.Load(int3(pixel, 0)).x;
    bool terrain = depth >= 1.0f;
    if (terrain)
    {
        depth = groundMap.Load(int3(pixel, 0)).x;
    }
    if (depth >= 1.0f)
    {
        return s;
    }
    float scale = max(ambient_view.z, 0.25f);
    float2 scene = ((float2(pixel) + 0.5f.xx) - ambient_view.xy) / scale.xx;
    float _243;
    if (terrain)
    {
        _243 = ambient_view.w;
    }
    else
    {
        _243 = 0.0f;
    }
    float key = ((0.62000000476837158203125f - depth) / 0.0030000000260770320892333984375f) + _243;
    float2 param = scene;
    float param_1 = key;
    bool param_2 = terrain;
    float2 param_3 = ambient_frame.xy;
    float3 surface = lotPoint(param, param_1, param_2, param_3);
    int cls = int(terrain);
    if (hasLift)
    {
        float4 lift = liftMap.Load(int3(pixel, 0));
        if (lift.z > 0.5f)
        {
            surface += (float3(1.25f, 1.25f, 1.0f) * lift.y);
            key = (surface.x + surface.y) + (0.800000011920928955078125f * surface.z);
            cls = 2;
        }
        else
        {
            bool _300 = !terrain;
            bool _307;
            if (_300)
            {
                _307 = lift.z < (-0.00200000009499490261077880859375f);
            }
            else
            {
                _307 = _300;
            }
            if (_307)
            {
                s.soft = clamp(-lift.z, 0.0f, 1.0f);
            }
        }
    }
    else
    {
        if (terrain)
        {
            key = (surface.x + surface.y) + (0.800000011920928955078125f * surface.z);
        }
    }
    if ((cls == 0) && hasSimMask)
    {
        s.soft = max(s.soft, simMaskMap.Load(int3(pixel, 0)).x * 0.64999997615814208984375f);
    }
    s.lot = surface;
    s.z = key * 27.7128124237060546875f;
    s.cls = cls;
    return s;
}

bool reconstructPlane(SurfaceSample c, SurfaceSample l, SurfaceSample r, SurfaceSample u, SurfaceSample d, float spanPx, float scale, out float3 outN)
{
    outN = float3(0.0f, 0.0f, 1.0f);
    float maxStep = ((0.2800000011920928955078125f * spanPx) / max(scale, 0.3499999940395355224609375f)) + 0.07999999821186065673828125f;
    bool _373 = l.cls == c.cls;
    bool _384;
    if (_373)
    {
        _384 = length(c.lot - l.lot) < maxStep;
    }
    else
    {
        _384 = _373;
    }
    bool lOk = _384;
    bool _390 = r.cls == c.cls;
    bool _401;
    if (_390)
    {
        _401 = length(r.lot - c.lot) < maxStep;
    }
    else
    {
        _401 = _390;
    }
    bool rOk = _401;
    bool _407 = u.cls == c.cls;
    bool _418;
    if (_407)
    {
        _418 = length(c.lot - u.lot) < maxStep;
    }
    else
    {
        _418 = _407;
    }
    bool uOk = _418;
    bool _424 = d.cls == c.cls;
    bool _435;
    if (_424)
    {
        _435 = length(d.lot - c.lot) < maxStep;
    }
    else
    {
        _435 = _424;
    }
    bool dOk = _435;
    if (!(((lOk && rOk) && uOk) && dOk))
    {
        return false;
    }
    float curvX = length((r.lot - c.lot) - (c.lot - l.lot));
    float curvY = length((d.lot - c.lot) - (c.lot - u.lot));
    if (max(curvX, curvY) > (0.054999999701976776123046875f * spanPx))
    {
        return false;
    }
    float3 cr = cross(r.lot - l.lot, d.lot - u.lot);
    float crLen = length(cr);
    if (crLen <= 9.9999999747524270787835121154785e-07f)
    {
        return false;
    }
    outN = cr / crLen.xxx;
    return true;
}

float effectiveDepthDelta(SurfaceSample here, SurfaceSample tap, bool isPlanar, float3 nLot, float2 deltaPx, float scale, float localTol)
{
    float rawDz = abs(tap.z - here.z);
    float minSoft = min(here.soft, tap.soft);
    bool _533;
    if (isPlanar)
    {
        _533 = tap.cls == here.cls;
    }
    else
    {
        _533 = isPlanar;
    }
    if (_533)
    {
        float planeDist = abs(dot(nLot, tap.lot - here.lot));
        float maxInPlane = (length(deltaPx) / (13.5f * max(scale, 0.25f))) + 0.119999997317790985107421875f;
        float excess3D = max(0.0f, length(tap.lot - here.lot) - maxInPlane);
        return ((planeDist * 2.150000095367431640625f) + (excess3D * 1.85000002384185791015625f)) * 27.7128124237060546875f;
    }
    bool _577 = here.cls >= 1;
    bool _583;
    if (_577)
    {
        _583 = tap.cls >= 1;
    }
    else
    {
        _583 = _577;
    }
    bool snowVsTerrain = _583;
    float _593;
    if ((tap.cls != here.cls) && (!snowVsTerrain))
    {
        _593 = (1.64999997615814208984375f * localTol) * (1.0f - smoothstep(0.100000001490116119384765625f, 0.550000011920928955078125f, minSoft));
    }
    else
    {
        _593 = 0.0f;
    }
    float clsPenalty = _593;
    bool _612 = min(here.cls, tap.cls) == 0;
    bool _621;
    if (_612)
    {
        _621 = max(here.cls, tap.cls) == 2;
    }
    else
    {
        _621 = _612;
    }
    if (_621)
    {
        clsPenalty = 8.0f * localTol;
    }
    return rawDz + clsPenalty;
}

float ignFilter(float2 pixel)
{
    return frac(52.98291778564453125f * frac(dot(pixel, float2(0.067110560834407806396484375f, 0.005837149918079376220703125f))));
}

void frag_main()
{
    int2 ip = int2(gl_FragCoord.xy);
    uint _686_dummy_parameter;
    int2 sunSize = int2(spvTextureSize(sunRawMap, uint(0), _686_dummy_parameter));
    int2 sunLimit = max((sunSize - int2(1, 1)), int2(0, 0));
    uint _696_dummy_parameter;
    bool hasLift = int2(spvTextureSize(liftMap, uint(0), _696_dummy_parameter)).x > 1;
    uint _702_dummy_parameter;
    bool hasSimMask = int2(spvTextureSize(simMaskMap, uint(0), _702_dummy_parameter)).x > 1;
    float _709;
    if (ambient_extent.w > 0.5f)
    {
        _709 = ambient_extent.w;
    }
    else
    {
        _709 = 1.0f;
    }
    float ambScale = _709;
    float2 param = float2(ip);
    float param_1 = ambScale;
    float2 rawCenter = termPixel(param, param_1);
    bool _729 = rawCenter.x >= (ambient_extent.x + ambScale);
    bool _740;
    if (!_729)
    {
        _740 = rawCenter.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _740 = _729;
    }
    bool _748;
    if (!_740)
    {
        _748 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _748 = _740;
    }
    bool _755;
    if (!_748)
    {
        _755 = ambient_params.z <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _755 = _748;
    }
    if (_755)
    {
        color = float4(1.0f, 0.0f, 1.0f, 1.0f);
        return;
    }
    float4 c0 = sunRawMap.Load(int3(clamp(ip, int2(0, 0), sunLimit), 0));
    float scale = max(ambient_view.z, 0.25f);
    float scaleInSun = scale / ambScale;
    int rInner = max(1, int(floor((2.0f * scaleInSun) + 0.5f)));
    int rOuter = clamp(int(ceil(7.0f * scaleInSun)), 3, 9);
    int rDiag = max(2, int(floor((float(rOuter) * 0.707106769084930419921875f) + 0.5f)));
    float3 minVal = c0.xyz;
    float3 maxVal = c0.xyz;
    float penSum = 0.0f;
    float penW = 0.0f;
    float4 param_2 = c0;
    float param_3 = 2.5f;
    float3 param_4 = minVal;
    float3 param_5 = maxVal;
    float param_6 = penSum;
    float param_7 = penW;
    accumPenumbra(param_2, param_3, param_4, param_5, param_6, param_7);
    minVal = param_4;
    maxVal = param_5;
    penSum = param_6;
    penW = param_7;
    for (int i = 0; i < 4; i++)
    {
        float4 sIn = sunRawMap.Load(int3(clamp(ip + (_845[i] * rInner.xx), int2(0, 0), sunLimit), 0));
        float4 param_8 = sIn;
        float param_9 = 1.10000002384185791015625f;
        float3 param_10 = minVal;
        float3 param_11 = maxVal;
        float param_12 = penSum;
        float param_13 = penW;
        accumPenumbra(param_8, param_9, param_10, param_11, param_12, param_13);
        minVal = param_10;
        maxVal = param_11;
        penSum = param_12;
        penW = param_13;
        float4 sOutC = sunRawMap.Load(int3(clamp(ip + (_845[i] * rOuter.xx), int2(0, 0), sunLimit), 0));
        float4 param_14 = sOutC;
        float param_15 = 0.449999988079071044921875f;
        float3 param_16 = minVal;
        float3 param_17 = maxVal;
        float param_18 = penSum;
        float param_19 = penW;
        accumPenumbra(param_14, param_15, param_16, param_17, param_18, param_19);
        minVal = param_16;
        maxVal = param_17;
        penSum = param_18;
        penW = param_19;
        float4 sOutD = sunRawMap.Load(int3(clamp(ip + (_915[i] * rDiag.xx), int2(0, 0), sunLimit), 0));
        float4 param_20 = sOutD;
        float param_21 = 0.449999988079071044921875f;
        float3 param_22 = minVal;
        float3 param_23 = maxVal;
        float param_24 = penSum;
        float param_25 = penW;
        accumPenumbra(param_20, param_21, param_22, param_23, param_24, param_25);
        minVal = param_22;
        maxVal = param_23;
        penSum = param_24;
        penW = param_25;
    }
    float3 span = maxVal - minVal;
    if (max(span.x, max(span.y, span.z)) <= 0.00200000009499490261077880859375f)
    {
        color = float4(c0.xyz, 1.0f);
        return;
    }
    int2 fullLimit = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullCenter = clamp(int2(floor(rawCenter)), int2(0, 0), fullLimit);
    int2 param_26 = fullCenter;
    bool param_27 = hasLift;
    bool param_28 = hasSimMask;
    SurfaceSample here = surfaceSampleAt(param_26, param_27, param_28);
    if (here.cls < 0)
    {
        color = float4(c0.xyz, 1.0f);
        return;
    }
    int stepFull = max(1, int(floor(ambScale + 0.5f)));
    int2 param_29 = clamp(fullCenter + int2(-stepFull, 0), int2(0, 0), fullLimit);
    bool param_30 = hasLift;
    bool param_31 = hasSimMask;
    SurfaceSample sL = surfaceSampleAt(param_29, param_30, param_31);
    int2 param_32 = clamp(fullCenter + int2(stepFull, 0), int2(0, 0), fullLimit);
    bool param_33 = hasLift;
    bool param_34 = hasSimMask;
    SurfaceSample sR = surfaceSampleAt(param_32, param_33, param_34);
    int2 param_35 = clamp(fullCenter + int2(0, -stepFull), int2(0, 0), fullLimit);
    bool param_36 = hasLift;
    bool param_37 = hasSimMask;
    SurfaceSample sU = surfaceSampleAt(param_35, param_36, param_37);
    int2 param_38 = clamp(fullCenter + int2(0, stepFull), int2(0, 0), fullLimit);
    bool param_39 = hasLift;
    bool param_40 = hasSimMask;
    SurfaceSample sD = surfaceSampleAt(param_38, param_39, param_40);
    SurfaceSample param_41 = here;
    SurfaceSample param_42 = sL;
    SurfaceSample param_43 = sR;
    SurfaceSample param_44 = sU;
    SurfaceSample param_45 = sD;
    float param_46 = float(stepFull);
    float param_47 = scale;
    float3 param_48;
    bool _1080 = reconstructPlane(param_41, param_42, param_43, param_44, param_45, param_46, param_47, param_48);
    float3 nLot = param_48;
    bool isPlanar = _1080;
    float _1086;
    if (penW > 9.9999997473787516355514526367188e-05f)
    {
        _1086 = clamp(penSum / penW, 0.039999999105930328369140625f, 1.0f);
    }
    else
    {
        _1086 = 0.2199999988079071044921875f;
    }
    float localPenumbra = _1086;
    float radTexels = clamp((1.4500000476837158203125f + (6.19999980926513671875f * localPenumbra)) * scaleInSun, 1.39999997615814208984375f, 8.80000019073486328125f);
    float tolerance = lerp(3.2000000476837158203125f, 8.5f, clamp((1.5f - ambient_view.z) / 1.0f, 0.0f, 1.0f));
    bool _1125;
    if (isPlanar)
    {
        _1125 = here.cls >= 1;
    }
    else
    {
        _1125 = isPlanar;
    }
    bool _1132;
    if (_1125)
    {
        _1132 = here.soft < 0.0199999995529651641845703125f;
    }
    else
    {
        _1132 = _1125;
    }
    bool openTerrainPlane = _1132;
    if (openTerrainPlane)
    {
        int rFull = int(ceil((radTexels + 1.0f) * ambScale));
        int rHalf = max(1, (rFull / 2));
        for (int i_1 = 0; (i_1 < 4) && openTerrainPlane; i_1++)
        {
            int2 pC1 = clamp(fullCenter + (_845[i_1] * rHalf.xx), int2(0, 0), fullLimit);
            int2 pC2 = clamp(fullCenter + (_845[i_1] * rFull.xx), int2(0, 0), fullLimit);
            int2 pD1 = clamp(fullCenter + (_915[i_1] * rHalf.xx), int2(0, 0), fullLimit);
            int2 pD2 = clamp(fullCenter + (_915[i_1] * rFull.xx), int2(0, 0), fullLimit);
            bool _1210 = depthMap.Load(int3(pC1, 0)).x < 1.0f;
            bool _1220;
            if (!_1210)
            {
                _1220 = depthMap.Load(int3(pC2, 0)).x < 1.0f;
            }
            else
            {
                _1220 = _1210;
            }
            bool _1230;
            if (!_1220)
            {
                _1230 = depthMap.Load(int3(pD1, 0)).x < 1.0f;
            }
            else
            {
                _1230 = _1220;
            }
            bool _1240;
            if (!_1230)
            {
                _1240 = depthMap.Load(int3(pD2, 0)).x < 1.0f;
            }
            else
            {
                _1240 = _1230;
            }
            if (_1240)
            {
                openTerrainPlane = false;
                break;
            }
            int2 param_49 = pD2;
            bool param_50 = hasLift;
            bool param_51 = false;
            SurfaceSample corner = surfaceSampleAt(param_49, param_50, param_51);
            bool _1253 = corner.cls < 1;
            bool _1278;
            if (!_1253)
            {
                SurfaceSample param_52 = here;
                SurfaceSample param_53 = corner;
                bool param_54 = true;
                float3 param_55 = nLot;
                float2 param_56 = float2(pD2 - fullCenter);
                float param_57 = scale;
                float param_58 = tolerance;
                _1278 = effectiveDepthDelta(param_52, param_53, param_54, param_55, param_56, param_57, param_58) > (0.319999992847442626953125f * tolerance);
            }
            else
            {
                _1278 = _1253;
            }
            if (_1278)
            {
                openTerrainPlane = false;
            }
        }
    }
    float2 ignCoord = (float2(ip) - floor(floor(ambient_view.xy + 0.5f.xx) / ambScale.xx)) + float2(11.0f, 23.0f);
    float2 param_59 = ignCoord;
    float baseAng = ignFilter(param_59) * 6.283185482025146484375f;
    float2 sunSizeF = float2(max(sunSize, int2(1, 1)));
    float2 invSunSize = 1.0f.xx / sunSizeF;
    float2 centerSunPos = float2(ip) + 0.5f.xx;
    float2 uvMin = 0.5f.xx * invSunSize;
    float2 uvMax = (sunSizeF - 0.5f.xx) * invSunSize;
    float3 total = c0.xyz;
    float weight = 1.0f;
    if (openTerrainPlane)
    {
        for (int k = 0; k < 20; k++)
        {
            float rNorm2 = (float(k) + 0.5f) * 0.0500000007450580596923828125f;
            float rNorm = sqrt(rNorm2);
            float theta = baseAng + (float(k) * 2.3999631404876708984375f);
            float2 off = float2(cos(theta), sin(theta)) * (rNorm * radTexels);
            float2 uv = clamp((centerSunPos + off) * invSunSize, uvMin, uvMax);
            float w = exp((-2.099999904632568359375f) * rNorm2);
            total += (sunRawMap.Sample(_sunRawMap_sampler, uv).xyz * w);
            weight += w;
        }
        color = float4(total / weight.xxx, 1.0f);
        return;
    }
    float2 pFullCenter = float2(fullCenter) + 0.5f.xx;
    int2 prevTapSun = int2(-99999, -99999);
    float prevExpDz = 0.0f;
    float3 prevTapRgb = 0.0f.xxx;
    bool prevValid = false;
    for (int k_1 = 0; k_1 < 20; k_1++)
    {
        float rNorm2_1 = (float(k_1) + 0.5f) * 0.0500000007450580596923828125f;
        float rNorm_1 = sqrt(rNorm2_1);
        float theta_1 = baseAng + (float(k_1) * 2.3999631404876708984375f);
        float2 off_1 = float2(cos(theta_1), sin(theta_1)) * (rNorm_1 * radTexels);
        int2 tapSun = clamp(int2(floor(centerSunPos + off_1)), int2(0, 0), sunLimit);
        if (any(bool2(tapSun.x != prevTapSun.x, tapSun.y != prevTapSun.y)))
        {
            prevTapSun = tapSun;
            float2 param_60 = float2(tapSun);
            float param_61 = ambScale;
            int2 tapFull = clamp(int2(termPixel(param_60, param_61)), int2(0, 0), fullLimit);
            int2 param_62 = tapFull;
            bool param_63 = hasLift;
            bool param_64 = hasSimMask;
            SurfaceSample tap = surfaceSampleAt(param_62, param_63, param_64);
            if (tap.cls < 0)
            {
                prevValid = false;
                continue;
            }
            float2 deltaFull = (float2(tapFull) + 0.5f.xx) - pFullCenter;
            float localTol = tolerance + (22.0f * smoothstep(0.100000001490116119384765625f, 0.64999997615814208984375f, min(here.soft, tap.soft)));
            SurfaceSample param_65 = here;
            SurfaceSample param_66 = tap;
            bool param_67 = isPlanar;
            float3 param_68 = nLot;
            float2 param_69 = deltaFull;
            float param_70 = scale;
            float param_71 = localTol;
            float dz = effectiveDepthDelta(param_65, param_66, param_67, param_68, param_69, param_70, param_71);
            prevExpDz = exp((-dz) / localTol);
            prevTapRgb = sunRawMap.Load(int3(tapSun, 0)).xyz;
            prevValid = true;
        }
        else
        {
            if (!prevValid)
            {
                continue;
            }
        }
        float w_1 = exp((-2.099999904632568359375f) * rNorm2_1) * prevExpDz;
        total += (prevTapRgb * w_1);
        weight += w_1;
    }
    color = float4(total / max(weight, 9.9999997473787516355514526367188e-05f).xxx, 1.0f);
}

SPIRV_Cross_Output main(SPIRV_Cross_Input stage_input)
{
    gl_FragCoord = stage_input.gl_FragCoord;
    gl_FragCoord.w = 1.0 / gl_FragCoord.w;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.color = color;
    return stage_output;
}
