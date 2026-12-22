static const float2 _1562[8] = { float2(1.0f, 0.0f), float2(0.92387950420379638671875f, 0.38268339633941650390625f), 0.7071068286895751953125f.xx, float2(0.38268339633941650390625f, 0.92387950420379638671875f), float2(0.0f, 1.0f), float2(-0.38268339633941650390625f, 0.92387950420379638671875f), float2(-0.7071068286895751953125f, 0.7071068286895751953125f), float2(-0.92387950420379638671875f, 0.38268339633941650390625f) };
static const float _1585[4] = { 2.400000095367431640625f, 4.80000019073486328125f, 8.3999996185302734375f, 13.0f };
static const float _1860[4] = { 1.0f, 0.89999997615814208984375f, 0.699999988079071044921875f, 0.4600000083446502685546875f };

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

Texture2D<float4> depthMap : register(t0, space2);
SamplerState _depthMap_sampler : register(s0, space2);
Texture2D<float4> liftMap : register(t1, space2);
SamplerState _liftMap_sampler : register(s1, space2);
Texture2D<float4> simMaskMap : register(t2, space2);
SamplerState _simMaskMap_sampler : register(s2, space2);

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

float min3Tap(int2 fullPx, int2 axis, int s1, int s2, int s3, int2 limitPx)
{
    float a = depthMap.Load(int3(clamp(fullPx + (axis * s1.xx), int2(0, 0), limitPx), 0)).x;
    float b = depthMap.Load(int3(clamp(fullPx + (axis * s2.xx), int2(0, 0), limitPx), 0)).x;
    float c = depthMap.Load(int3(clamp(fullPx + (axis * s3.xx), int2(0, 0), limitPx), 0)).x;
    return min(a, min(b, c));
}

float closePinholesDepth(int2 fullPx, float rawDepth, float scale, int2 limitPx)
{
    int s1 = max(1, int(round(scale * 0.449999988079071044921875f)));
    int s2 = max((s1 + 1), int(round(scale * 0.85000002384185791015625f)));
    int s3 = max((s2 + 1), int(round(scale * 1.25f)));
    int2 param = fullPx;
    int2 param_1 = int2(-1, 0);
    int param_2 = s1;
    int param_3 = s2;
    int param_4 = s3;
    int2 param_5 = limitPx;
    float dL = min3Tap(param, param_1, param_2, param_3, param_4, param_5);
    int2 param_6 = fullPx;
    int2 param_7 = int2(1, 0);
    int param_8 = s1;
    int param_9 = s2;
    int param_10 = s3;
    int2 param_11 = limitPx;
    float dR = min3Tap(param_6, param_7, param_8, param_9, param_10, param_11);
    int2 param_12 = fullPx;
    int2 param_13 = int2(0, -1);
    int param_14 = s1;
    int param_15 = s2;
    int param_16 = s3;
    int2 param_17 = limitPx;
    float dU = min3Tap(param_12, param_13, param_14, param_15, param_16, param_17);
    int2 param_18 = fullPx;
    int2 param_19 = int2(0, 1);
    int param_20 = s1;
    int param_21 = s2;
    int param_22 = s3;
    int2 param_23 = limitPx;
    float dD = min3Tap(param_18, param_19, param_20, param_21, param_22, param_23);
    if (rawDepth >= 1.0f)
    {
        float hMax = max(dL, dR);
        float vMax = max(dU, dD);
        bool _301 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _310;
        if (_301)
        {
            _310 = abs(dL - dR) < 0.00200000009499490261077880859375f;
        }
        else
        {
            _310 = _301;
        }
        bool _318;
        if (_310)
        {
            _318 = abs(dU - dD) < 0.00200000009499490261077880859375f;
        }
        else
        {
            _318 = _310;
        }
        if (_318)
        {
            return 0.25f * (((dL + dR) + dU) + dD);
        }
        return rawDepth;
    }
    float dNW = min(depthMap.Load(int3(clamp(fullPx + int2(-s1, -s1), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx + int2(-s2, -s2), int2(0, 0), limitPx), 0)).x);
    float dSE = min(depthMap.Load(int3(clamp(fullPx + s1.xx, int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx + s2.xx, int2(0, 0), limitPx), 0)).x);
    float dNE = min(depthMap.Load(int3(clamp(fullPx + int2(s1, -s1), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx + int2(s2, -s2), int2(0, 0), limitPx), 0)).x);
    float dSW = min(depthMap.Load(int3(clamp(fullPx + int2(-s1, s1), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx + int2(-s2, s2), int2(0, 0), limitPx), 0)).x);
    float bridge = min(min(max(dL, dR), max(dU, dD)), min(max(dNW, dSE), max(dNE, dSW)));
    bool _452 = bridge < 1.0f;
    bool _460;
    if (_452)
    {
        _460 = (rawDepth - bridge) > 0.0005000000237487256526947021484375f;
    }
    else
    {
        _460 = _452;
    }
    return _460 ? bridge : rawDepth;
}

float sampleSmoothSpriteKey(float2 samplePx, float scale, int2 limitPx, out float outValid)
{
    float sp = max(scale * 0.64999997615814208984375f, 1.0f);
    float2 _474;
    if (sp > 1.0f)
    {
        _474 = ambient_view.xy;
    }
    else
    {
        _474 = 0.0f.xx;
    }
    float2 origin = _474;
    float2 gc = ((samplePx - origin) / sp.xx) - 0.5f.xx;
    float2 base = floor(gc);
    float2 f = gc - base;
    float2 u = (f * f) * (3.0f.xx - (f * 2.0f));
    int2 p00 = clamp(int2(floor(origin + ((base + 0.5f.xx) * sp))), int2(0, 0), limitPx);
    int2 p10 = clamp(int2(floor(origin + ((base + float2(1.5f, 0.5f)) * sp))), int2(0, 0), limitPx);
    int2 p01 = clamp(int2(floor(origin + ((base + float2(0.5f, 1.5f)) * sp))), int2(0, 0), limitPx);
    int2 p11 = clamp(int2(floor(origin + ((base + 1.5f.xx) * sp))), int2(0, 0), limitPx);
    int2 param = p00;
    float param_1 = depthMap.Load(int3(p00, 0)).x;
    float param_2 = scale;
    int2 param_3 = limitPx;
    float d00 = closePinholesDepth(param, param_1, param_2, param_3);
    int2 param_4 = p10;
    float param_5 = depthMap.Load(int3(p10, 0)).x;
    float param_6 = scale;
    int2 param_7 = limitPx;
    float d10 = closePinholesDepth(param_4, param_5, param_6, param_7);
    int2 param_8 = p01;
    float param_9 = depthMap.Load(int3(p01, 0)).x;
    float param_10 = scale;
    int2 param_11 = limitPx;
    float d01 = closePinholesDepth(param_8, param_9, param_10, param_11);
    int2 param_12 = p11;
    float param_13 = depthMap.Load(int3(p11, 0)).x;
    float param_14 = scale;
    int2 param_15 = limitPx;
    float d11 = closePinholesDepth(param_12, param_13, param_14, param_15);
    float _619;
    if (d00 < 1.0f)
    {
        _619 = (1.0f - u.x) * (1.0f - u.y);
    }
    else
    {
        _619 = 0.0f;
    }
    float v00 = _619;
    float _634;
    if (d10 < 1.0f)
    {
        _634 = u.x * (1.0f - u.y);
    }
    else
    {
        _634 = 0.0f;
    }
    float v10 = _634;
    float _648;
    if (d01 < 1.0f)
    {
        _648 = (1.0f - u.x) * u.y;
    }
    else
    {
        _648 = 0.0f;
    }
    float v01 = _648;
    float _662;
    if (d11 < 1.0f)
    {
        _662 = u.x * u.y;
    }
    else
    {
        _662 = 0.0f;
    }
    float v11 = _662;
    float vSum = ((v00 + v10) + v01) + v11;
    if (vSum < 0.25f)
    {
        outValid = 0.0f;
        return 0.0f;
    }
    outValid = smoothstep(0.25f, 0.75f, vSum);
    float dSmooth = ((((d00 * v00) + (d10 * v10)) + (d01 * v01)) + (d11 * v11)) / vSum;
    return (0.62000000476837158203125f - dSmooth) / 0.0030000000260770320892333984375f;
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _68;
    if (terrain)
    {
        _68 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _68 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _68;
    float _92;
    if (terrain)
    {
        _92 = key;
    }
    else
    {
        _92 = key - (0.800000011920928955078125f * h);
    }
    float s = _92;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float sampleOuterSpriteKey(float2 samplePx, float scale, int2 limitPx, out float outValid)
{
    int2 fullPx = clamp(int2(floor(samplePx)), int2(0, 0), limitPx);
    float rawDepth = depthMap.Load(int3(fullPx, 0)).x;
    int s1 = max(1, int(round(scale * 0.550000011920928955078125f)));
    int s2 = max((s1 + 1), int(round(scale * 1.14999997615814208984375f)));
    float dL = min(depthMap.Load(int3(clamp(fullPx - int2(s1, 0), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx - int2(s2, 0), int2(0, 0), limitPx), 0)).x);
    float dR = min(depthMap.Load(int3(clamp(fullPx + int2(s1, 0), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx + int2(s2, 0), int2(0, 0), limitPx), 0)).x);
    float dU = min(depthMap.Load(int3(clamp(fullPx - int2(0, s1), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx - int2(0, s2), int2(0, 0), limitPx), 0)).x);
    float dD = min(depthMap.Load(int3(clamp(fullPx + int2(0, s1), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx + int2(0, s2), int2(0, 0), limitPx), 0)).x);
    float closed = rawDepth;
    if (rawDepth >= 1.0f)
    {
        bool _838 = max(dL, dR) < 1.0f;
        bool _845;
        if (_838)
        {
            _845 = max(dU, dD) < 1.0f;
        }
        else
        {
            _845 = _838;
        }
        bool _853;
        if (_845)
        {
            _853 = abs(dL - dR) < 0.00200000009499490261077880859375f;
        }
        else
        {
            _853 = _845;
        }
        bool _861;
        if (_853)
        {
            _861 = abs(dU - dD) < 0.00200000009499490261077880859375f;
        }
        else
        {
            _861 = _853;
        }
        if (_861)
        {
            closed = 0.25f * (((dL + dR) + dU) + dD);
        }
    }
    else
    {
        float bridge = min(max(dL, dR), max(dU, dD));
        bool _882 = bridge < 1.0f;
        bool _889;
        if (_882)
        {
            _889 = (rawDepth - bridge) > 0.0005000000237487256526947021484375f;
        }
        else
        {
            _889 = _882;
        }
        if (_889)
        {
            closed = bridge;
        }
    }
    if (closed >= 1.0f)
    {
        outValid = 0.0f;
        return 0.0f;
    }
    outValid = 1.0f;
    return (0.62000000476837158203125f - closed) / 0.0030000000260770320892333984375f;
}

void frag_main()
{
    float _910;
    if (ambient_extent.w > 0.5f)
    {
        _910 = ambient_extent.w;
    }
    else
    {
        _910 = 1.0f;
    }
    float ambScale = _910;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _933 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _944;
    if (!_933)
    {
        _944 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _944 = _933;
    }
    bool _952;
    if (!_944)
    {
        _952 = ambient_params.y <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _952 = _944;
    }
    bool _960;
    if (!_952)
    {
        _960 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _960 = _952;
    }
    if (_960)
    {
        color = 1.0f.xxxx;
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float scale = max(ambient_view.z, 0.25f);
    float rawD = depthMap.Load(int3(fullPx, 0)).x;
    int2 param_2 = fullPx;
    float param_3 = rawD;
    float param_4 = scale;
    int2 param_5 = limitPx;
    float closedD = closePinholesDepth(param_2, param_3, param_4, param_5);
    if (closedD >= 1.0f)
    {
        color = 1.0f.xxxx;
        return;
    }
    float snowCap = 0.0f;
    uint _1011_dummy_parameter;
    if (int2(spvTextureSize(liftMap, uint(0), _1011_dummy_parameter)).x > 1)
    {
        float4 lift = liftMap.Load(int3(fullPx, 0));
        bool _1024 = lift.z > 0.5f;
        bool _1032;
        if (!_1024)
        {
            _1032 = lift.w >= 0.9900000095367431640625f;
        }
        else
        {
            _1032 = _1024;
        }
        if (_1032)
        {
            color = 1.0f.xxxx;
            return;
        }
        if (lift.z < (-0.00200000009499490261077880859375f))
        {
            snowCap = clamp(-lift.z, 0.0f, 1.0f);
        }
    }
    float2 pixel = float2(fullPx) + 0.5f.xx;
    uint _1054_dummy_parameter;
    bool _1056 = int2(spvTextureSize(simMaskMap, uint(0), _1054_dummy_parameter)).x > 1;
    bool _1068;
    if (_1056)
    {
        _1068 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x > 0.449999988079071044921875f;
    }
    else
    {
        _1068 = _1056;
    }
    if (_1068)
    {
        color = 1.0f.xxxx;
        return;
    }
    float baseKey = (0.62000000476837158203125f - closedD) / 0.0030000000260770320892333984375f;
    float sp = max(scale, 1.0f);
    float2 param_6 = pixel;
    float param_7 = scale;
    int2 param_8 = limitPx;
    float param_9;
    float _1088 = sampleSmoothSpriteKey(param_6, param_7, param_8, param_9);
    float vC = param_9;
    float kC = _1088;
    bool _1091 = vC < 0.5f;
    bool _1099;
    if (!_1091)
    {
        _1099 = (baseKey - kC) > 0.25f;
    }
    else
    {
        _1099 = _1091;
    }
    if (_1099)
    {
        kC = baseKey;
    }
    float mStep = 1.0499999523162841796875f * sp;
    float2 param_10 = pixel + float2(mStep, 0.0f);
    float param_11 = scale;
    int2 param_12 = limitPx;
    float param_13;
    float _1119 = sampleSmoothSpriteKey(param_10, param_11, param_12, param_13);
    float vE = param_13;
    float kE = _1119;
    float2 param_14 = pixel - float2(mStep, 0.0f);
    float param_15 = scale;
    int2 param_16 = limitPx;
    float param_17;
    float _1133 = sampleSmoothSpriteKey(param_14, param_15, param_16, param_17);
    float vW = param_17;
    float kW = _1133;
    float2 param_18 = pixel + float2(0.0f, mStep);
    float param_19 = scale;
    int2 param_20 = limitPx;
    float param_21;
    float _1147 = sampleSmoothSpriteKey(param_18, param_19, param_20, param_21);
    float vS = param_21;
    float kS = _1147;
    float2 param_22 = pixel - float2(0.0f, mStep);
    float param_23 = scale;
    int2 param_24 = limitPx;
    float param_25;
    float _1161 = sampleSmoothSpriteKey(param_22, param_23, param_24, param_25);
    float vN = param_25;
    float kN = _1161;
    if ((((vE > 0.5f) && (vW > 0.5f)) && (vS > 0.5f)) && (vN > 0.5f))
    {
        float nMin = min(min(kE, kW), min(kS, kN));
        float nMax = max(max(kE, kW), max(kS, kN));
        if ((nMax - nMin) < 0.3400000035762786865234375f)
        {
            kC = clamp(kC, nMin, nMax);
        }
    }
    float kSum = kC * 1.7999999523162841796875f;
    float kWgt = 1.7999999523162841796875f;
    bool _1209 = vE > 0.5f;
    bool _1218;
    if (_1209)
    {
        _1218 = abs(kE - kC) < 0.2599999904632568359375f;
    }
    else
    {
        _1218 = _1209;
    }
    if (_1218)
    {
        kSum += kE;
        kWgt += 1.0f;
    }
    bool _1227 = vW > 0.5f;
    bool _1235;
    if (_1227)
    {
        _1235 = abs(kW - kC) < 0.2599999904632568359375f;
    }
    else
    {
        _1235 = _1227;
    }
    if (_1235)
    {
        kSum += kW;
        kWgt += 1.0f;
    }
    bool _1244 = vS > 0.5f;
    bool _1252;
    if (_1244)
    {
        _1252 = abs(kS - kC) < 0.2599999904632568359375f;
    }
    else
    {
        _1252 = _1244;
    }
    if (_1252)
    {
        kSum += kS;
        kWgt += 1.0f;
    }
    bool _1261 = vN > 0.5f;
    bool _1269;
    if (_1261)
    {
        _1269 = abs(kN - kC) < 0.2599999904632568359375f;
    }
    else
    {
        _1269 = _1261;
    }
    if (_1269)
    {
        kSum += kN;
        kWgt += 1.0f;
    }
    float k0 = kSum / kWgt;
    float invScale = 1.0f / scale;
    float2 scene0 = (pixel - ambient_view.xy) * invScale;
    float2 param_26 = scene0;
    float param_27 = k0;
    bool param_28 = false;
    float2 param_29 = ambient_frame.xy;
    float3 lot0 = lotPoint(param_26, param_27, param_28, param_29);
    float hSpanPx = max(3.2000000476837158203125f * scale, 2.5f);
    float hSpanScene = hSpanPx * invScale;
    float2 param_30 = pixel + float2(hSpanPx, 0.0f);
    float param_31 = scale;
    int2 param_32 = limitPx;
    float param_33;
    float _1328 = sampleSmoothSpriteKey(param_30, param_31, param_32, param_33);
    float vhE = param_33;
    float khE = _1328;
    float2 param_34 = pixel - float2(hSpanPx, 0.0f);
    float param_35 = scale;
    int2 param_36 = limitPx;
    float param_37;
    float _1342 = sampleSmoothSpriteKey(param_34, param_35, param_36, param_37);
    float vhW = param_37;
    float khW = _1342;
    float2 param_38 = pixel + float2(0.0f, hSpanPx);
    float param_39 = scale;
    int2 param_40 = limitPx;
    float param_41;
    float _1356 = sampleSmoothSpriteKey(param_38, param_39, param_40, param_41);
    float vhS = param_41;
    float khS = _1356;
    float2 param_42 = pixel - float2(0.0f, hSpanPx);
    float param_43 = scale;
    int2 param_44 = limitPx;
    float param_45;
    float _1370 = sampleSmoothSpriteKey(param_42, param_43, param_44, param_45);
    float vhN = param_45;
    float khN = _1370;
    float2 param_46 = scene0 + float2(hSpanScene, 0.0f);
    float param_47 = khE;
    bool param_48 = false;
    float2 param_49 = ambient_frame.xy;
    float zmE = lotPoint(param_46, param_47, param_48, param_49).z;
    float2 param_50 = scene0 + float2(-hSpanScene, 0.0f);
    float param_51 = khW;
    bool param_52 = false;
    float2 param_53 = ambient_frame.xy;
    float zmW = lotPoint(param_50, param_51, param_52, param_53).z;
    float2 param_54 = scene0 + float2(0.0f, hSpanScene);
    float param_55 = khS;
    bool param_56 = false;
    float2 param_57 = ambient_frame.xy;
    float zmS = lotPoint(param_54, param_55, param_56, param_57).z;
    float2 param_58 = scene0 + float2(0.0f, -hSpanScene);
    float param_59 = khN;
    bool param_60 = false;
    float2 param_61 = ambient_frame.xy;
    float zmN = lotPoint(param_58, param_59, param_60, param_61).z;
    float flatX = max(vhE * (1.0f - smoothstep(0.01600000075995922088623046875f, 0.02999999932944774627685546875f, abs(zmE - lot0.z))), vhW * (1.0f - smoothstep(0.01600000075995922088623046875f, 0.02999999932944774627685546875f, abs(zmW - lot0.z))));
    float flatY = max(vhS * (1.0f - smoothstep(0.01600000075995922088623046875f, 0.02999999932944774627685546875f, abs(zmS - lot0.z))), vhN * (1.0f - smoothstep(0.01600000075995922088623046875f, 0.02999999932944774627685546875f, abs(zmN - lot0.z))));
    float isHorizShelf = flatX * flatY;
    float contE = vhE * (1.0f - smoothstep(0.180000007152557373046875f, 0.36000001430511474609375f, abs(khE - k0)));
    float contW = vhW * (1.0f - smoothstep(0.180000007152557373046875f, 0.36000001430511474609375f, abs(khW - k0)));
    float contS = vhS * (1.0f - smoothstep(0.23999999463558197021484375f, 0.439999997615814208984375f, abs(khS - k0)));
    float contN = vhN * (1.0f - smoothstep(0.23999999463558197021484375f, 0.439999997615814208984375f, abs(khN - k0)));
    float patchSupport = max(isHorizShelf, max(contE, contW) * max(contS, contN));
    float pairBias = lerp(3.150000095367431640625f, 2.349999904632568359375f, patchSupport);
    float dirAccum = 0.0f;
    float kp;
    float vp;
    float param_65;
    float kn;
    float vn;
    float param_69;
    float param_73;
    float param_77;
    for (int d = 0; d < 8; d++)
    {
        float2 dir = _1562[d];
        float radAccum = 0.0f;
        for (int s = 0; s < 4; s++)
        {
            float stepPx = max(_1585[s] * scale, float(s + 1) * 1.25f);
            float2 offPx = dir * stepPx;
            float rScene = stepPx * invScale;
            if (s == 0)
            {
                float2 param_62 = pixel + offPx;
                float param_63 = scale;
                int2 param_64 = limitPx;
                float _1621 = sampleSmoothSpriteKey(param_62, param_63, param_64, param_65);
                vp = param_65;
                kp = _1621;
                float2 param_66 = pixel - offPx;
                float param_67 = scale;
                int2 param_68 = limitPx;
                float _1634 = sampleSmoothSpriteKey(param_66, param_67, param_68, param_69);
                vn = param_69;
                kn = _1634;
            }
            else
            {
                float2 param_70 = pixel + offPx;
                float param_71 = scale;
                int2 param_72 = limitPx;
                float _1646 = sampleOuterSpriteKey(param_70, param_71, param_72, param_73);
                vp = param_73;
                kp = _1646;
                float2 param_74 = pixel - offPx;
                float param_75 = scale;
                int2 param_76 = limitPx;
                float _1657 = sampleOuterSpriteKey(param_74, param_75, param_76, param_77);
                vn = param_77;
                kn = _1657;
            }
            float3 lotP = lot0;
            float3 lotN = lot0;
            float wp = 0.0f;
            float wn = 0.0f;
            if (vp > 0.00999999977648258209228515625f)
            {
                float2 param_78 = scene0 + (dir * rScene);
                float param_79 = kp;
                bool param_80 = false;
                float2 param_81 = ambient_frame.xy;
                lotP = lotPoint(param_78, param_79, param_80, param_81);
                wp = vp * (1.0f - smoothstep(0.1500000059604644775390625f, 0.3499999940395355224609375f, length(lotP - lot0) - (0.0460000000894069671630859375f * rScene)));
            }
            if (vn > 0.00999999977648258209228515625f)
            {
                float2 param_82 = scene0 - (dir * rScene);
                float param_83 = kn;
                bool param_84 = false;
                float2 param_85 = ambient_frame.xy;
                lotN = lotPoint(param_82, param_83, param_84, param_85);
                wn = vn * (1.0f - smoothstep(0.1500000059604644775390625f, 0.3499999940395355224609375f, length(lotN - lot0) - (0.0460000000894069671630859375f * rScene)));
            }
            float wPair = wp * wn;
            float chord = sqrt(max(256.0f - (rScene * rScene), 12.0f));
            float pairObs = 0.0f;
            if (wPair > 0.00999999977648258209228515625f)
            {
                float pairDz = ((kp - k0) + (kn - k0)) * 27.7128124237060546875f;
                pairObs = clamp((pairDz - pairBias) / (0.7400000095367431640625f * chord), 0.0f, 1.0f) * wPair;
            }
            float shelfObs = 0.0f;
            if (isHorizShelf > 0.0199999995529651641845703125f)
            {
                float pBest = 0.0f;
                if (vp > 0.0500000007450580596923828125f)
                {
                    float dzP = lotP.z - lot0.z;
                    float dxyP = length(lotP.xy - lot0.xy);
                    float wSp = (vp * (1.0f - smoothstep(0.180000007152557373046875f, 0.36000001430511474609375f, dxyP))) * smoothstep(0.0350000001490116119384765625f, 0.07999999821186065673828125f, dzP);
                    pBest = max(pBest, clamp(((dzP * 40.0f) - 1.35000002384185791015625f) / (0.579999983310699462890625f * chord), 0.0f, 1.0f) * wSp);
                }
                if (vn > 0.0500000007450580596923828125f)
                {
                    float dzN = lotN.z - lot0.z;
                    float dxyN = length(lotN.xy - lot0.xy);
                    float wSn = (vn * (1.0f - smoothstep(0.180000007152557373046875f, 0.36000001430511474609375f, dxyN))) * smoothstep(0.0350000001490116119384765625f, 0.07999999821186065673828125f, dzN);
                    pBest = max(pBest, clamp(((dzN * 40.0f) - 1.35000002384185791015625f) / (0.579999983310699462890625f * chord), 0.0f, 1.0f) * wSn);
                }
                shelfObs = pBest * isHorizShelf;
            }
            radAccum += (max(pairObs, shelfObs) * _1860[s]);
        }
        float sliceNorm = radAccum / 1.480000019073486328125f;
        dirAccum += clamp(sliceNorm / (1.0f + (0.300000011920928955078125f * sliceNorm)), 0.0f, 1.0f);
    }
    float supportGain = lerp(0.180000007152557373046875f, 1.0f, patchSupport);
    float occ = clamp(((dirAccum * 0.125f) * 1.34000003337860107421875f) * supportGain, 0.0f, 0.680000007152557373046875f) * (1.0f - snowCap);
    color = float4(1.0f - occ, 0.0f, 0.0f, 1.0f);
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
