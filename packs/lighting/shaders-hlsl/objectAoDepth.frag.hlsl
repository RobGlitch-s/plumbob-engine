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
Texture2D<float4> groundMap : register(t1, space2);
SamplerState _groundMap_sampler : register(s1, space2);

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
        bool _263 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _272;
        if (_263)
        {
            _272 = abs(dL - dR) < 0.00200000009499490261077880859375f;
        }
        else
        {
            _272 = _263;
        }
        bool _280;
        if (_272)
        {
            _280 = abs(dU - dD) < 0.00200000009499490261077880859375f;
        }
        else
        {
            _280 = _272;
        }
        if (_280)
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
    bool _414 = bridge < 1.0f;
    bool _422;
    if (_414)
    {
        _422 = (rawDepth - bridge) > 0.0005000000237487256526947021484375f;
    }
    else
    {
        _422 = _414;
    }
    return _422 ? bridge : rawDepth;
}

float2 splitKey(float depth)
{
    if (depth >= 1.0f)
    {
        return float2(-10000.0f, 0.0f);
    }
    float key = (0.62000000476837158203125f - depth) / 0.0030000000260770320892333984375f;
    float whole = floor(key);
    return float2(whole, key - whole);
}

float closeWidePinholesDepth(int2 fullPx, float rawDepth, float scale, int2 limitPx)
{
    int s1 = max(1, int(round(scale * 0.550000011920928955078125f)));
    int s2 = max((s1 + 1), int(round(scale * 1.14999997615814208984375f)));
    float dL = min(depthMap.Load(int3(clamp(fullPx - int2(s1, 0), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx - int2(s2, 0), int2(0, 0), limitPx), 0)).x);
    float dR = min(depthMap.Load(int3(clamp(fullPx + int2(s1, 0), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx + int2(s2, 0), int2(0, 0), limitPx), 0)).x);
    float dU = min(depthMap.Load(int3(clamp(fullPx - int2(0, s1), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx - int2(0, s2), int2(0, 0), limitPx), 0)).x);
    float dD = min(depthMap.Load(int3(clamp(fullPx + int2(0, s1), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx + int2(0, s2), int2(0, 0), limitPx), 0)).x);
    float closed = rawDepth;
    if (rawDepth >= 1.0f)
    {
        bool _541 = max(dL, dR) < 1.0f;
        bool _548;
        if (_541)
        {
            _548 = max(dU, dD) < 1.0f;
        }
        else
        {
            _548 = _541;
        }
        bool _556;
        if (_548)
        {
            _556 = abs(dL - dR) < 0.00200000009499490261077880859375f;
        }
        else
        {
            _556 = _548;
        }
        bool _564;
        if (_556)
        {
            _564 = abs(dU - dD) < 0.00200000009499490261077880859375f;
        }
        else
        {
            _564 = _556;
        }
        if (_564)
        {
            closed = 0.25f * (((dL + dR) + dU) + dD);
        }
    }
    else
    {
        float bridge = min(max(dL, dR), max(dU, dD));
        bool _585 = bridge < 1.0f;
        bool _592;
        if (_585)
        {
            _592 = (rawDepth - bridge) > 0.0005000000237487256526947021484375f;
        }
        else
        {
            _592 = _585;
        }
        if (_592)
        {
            closed = bridge;
        }
    }
    return closed;
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _56;
    if (terrain)
    {
        _56 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _56 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _56;
    float _80;
    if (terrain)
    {
        _80 = key;
    }
    else
    {
        _80 = key - (0.800000011920928955078125f * h);
    }
    float s = _80;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

void frag_main()
{
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = min(int2(gl_FragCoord.xy), limitPx);
    float scale = max(ambient_view.z, 0.25f);
    float rawDepth = depthMap.Load(int3(fullPx, 0)).x;
    int2 param = fullPx;
    float param_1 = rawDepth;
    float param_2 = scale;
    int2 param_3 = limitPx;
    float param_4 = closePinholesDepth(param, param_1, param_2, param_3);
    int2 param_5 = fullPx;
    float param_6 = rawDepth;
    float param_7 = scale;
    int2 param_8 = limitPx;
    float param_9 = closeWidePinholesDepth(param_5, param_6, param_7, param_8);
    color = float4(splitKey(param_4), splitKey(param_9));
    if (color.z < (-9000.0f))
    {
        float ground = groundMap.Load(int3(fullPx, 0)).x;
        if (ground < 1.0f)
        {
            float2 param_10 = ((float2(fullPx) + 0.5f.xx) - ambient_view.xy) / scale.xx;
            float param_11 = ((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w;
            bool param_12 = true;
            float2 param_13 = ambient_frame.xy;
            float3 lot = lotPoint(param_10, param_11, param_12, param_13);
            float key = (lot.x + lot.y) + (0.800000011920928955078125f * lot.z);
            float2 _749 = float2(floor(key), frac(key));
            color.z = _749.x;
            color.w = _749.y;
        }
    }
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
