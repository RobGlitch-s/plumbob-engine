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
Texture2D<float4> indoorMap : register(t2, space2);
SamplerState _indoorMap_sampler : register(s2, space2);
Texture2D<float4> overheadMap : register(t4, space2);
SamplerState _overheadMap_sampler : register(s4, space2);
Texture2D<float4> voxelMap : register(t7, space2);
SamplerState _voxelMap_sampler : register(s7, space2);
Texture2D<float4> worldDepthMap : register(t5, space2);
SamplerState _worldDepthMap_sampler : register(s5, space2);
Texture2D<float4> worldBackDepthMap : register(t6, space2);
SamplerState _worldBackDepthMap_sampler : register(s6, space2);
Texture2D<float4> sceneryDepthMap : register(t9, space2);
SamplerState _sceneryDepthMap_sampler : register(s9, space2);
Texture2D<float4> builtSurfaceMap : register(t10, space2);
SamplerState _builtSurfaceMap_sampler : register(s10, space2);
Texture2D<float4> liftMap : register(t3, space2);
SamplerState _liftMap_sampler : register(s3, space2);
Texture2D<float4> simMaskMap : register(t8, space2);
SamplerState _simMaskMap_sampler : register(s8, space2);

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

float4 positionAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float2 scene = ((float2(ip) + 0.5f.xx) - ambient_view.xy) / ambient_view.z.xx;
    float depth = depthMap.Load(int3(ip, 0)).x;
    if (depth < 1.0f)
    {
        return float4(scene, ((0.62000000476837158203125f - depth) / 0.0030000000260770320892333984375f) * 27.7128124237060546875f, 0.0f);
    }
    float ground = groundMap.Load(int3(ip, 0)).x;
    if (ground < 1.0f)
    {
        return float4(scene, (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f, 0.5f);
    }
    return float4(scene, -100000.0f, 1.0f);
}

float3 snowSurfaceOffset(float4 lift)
{
    float3 _706;
    if (lift.z > 0.5f)
    {
        _706 = float3(1.25f, 1.25f, 1.0f) * lift.y;
    }
    else
    {
        _706 = 0.0f.xxx;
    }
    return _706;
}

float closeSpritePinholesDepth(int2 fullPx, float rawDepth, float scale, int2 limitPx)
{
    int s1 = max(1, int(round(scale * 0.550000011920928955078125f)));
    int s2 = max(2, int(round(scale * 1.14999997615814208984375f)));
    float dL2 = min(depthMap.Load(int3(clamp(fullPx - int2(s1, 0), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx - int2(s2, 0), int2(0, 0), limitPx), 0)).x);
    float dR2 = min(depthMap.Load(int3(clamp(fullPx + int2(s1, 0), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx + int2(s2, 0), int2(0, 0), limitPx), 0)).x);
    float dU2 = min(depthMap.Load(int3(clamp(fullPx - int2(0, s1), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx - int2(0, s2), int2(0, 0), limitPx), 0)).x);
    float dD2 = min(depthMap.Load(int3(clamp(fullPx + int2(0, s1), int2(0, 0), limitPx), 0)).x, depthMap.Load(int3(clamp(fullPx + int2(0, s2), int2(0, 0), limitPx), 0)).x);
    if (rawDepth >= 1.0f)
    {
        float hMax = max(dL2, dR2);
        float vMax = max(dU2, dD2);
        bool _10769 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _10778;
        if (_10769)
        {
            _10778 = abs(dL2 - dR2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _10778 = _10769;
        }
        bool _10786;
        if (_10778)
        {
            _10786 = abs(dU2 - dD2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _10786 = _10778;
        }
        if (_10786)
        {
            return 0.25f * (((dL2 + dR2) + dU2) + dD2);
        }
        return rawDepth;
    }
    float dNW = depthMap.Load(int3(clamp(fullPx + int2(-s1, -s1), int2(0, 0), limitPx), 0)).x;
    float dSE = depthMap.Load(int3(clamp(fullPx + s1.xx, int2(0, 0), limitPx), 0)).x;
    float dNE = depthMap.Load(int3(clamp(fullPx + int2(s1, -s1), int2(0, 0), limitPx), 0)).x;
    float dSW = depthMap.Load(int3(clamp(fullPx + int2(-s1, s1), int2(0, 0), limitPx), 0)).x;
    float bridge = min(min(max(dL2, dR2), max(dU2, dD2)), min(max(dNW, dSE), max(dNE, dSW)));
    bool _10868 = bridge < 1.0f;
    bool _10876;
    if (_10868)
    {
        _10876 = (rawDepth - bridge) > 0.000349999987520277500152587890625f;
    }
    else
    {
        _10876 = _10868;
    }
    return _10876 ? bridge : rawDepth;
}

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _739;
    if ((orient & 1) == 0)
    {
        _739 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _739 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _739;
    int margin = int(ambient_frame.w + 0.5f);
    int _759;
    if (hTiles > 0)
    {
        _759 = hTiles + (2 * margin);
    }
    else
    {
        _759 = size.x;
    }
    return _759;
}

int indoorStories()
{
    uint _777_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _777_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _345;
    if (terrain)
    {
        _345 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _345 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _345;
    float _369;
    if (terrain)
    {
        _369 = key;
    }
    else
    {
        _369 = key - (0.800000011920928955078125f * h);
    }
    float s = _369;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _689;
    if (ground < 1.0f)
    {
        _689 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _689 = -100000.0f;
    }
    return _689;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1476 = size.x <= 0.0f;
    bool _1483;
    if (!_1476)
    {
        _1483 = size.y <= 0.0f;
    }
    else
    {
        _1483 = _1476;
    }
    if (_1483)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1496;
    if (orientation == 1)
    {
        _1496 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1510;
        if (orientation == 2)
        {
            _1510 = size - _point;
        }
        else
        {
            float2 _1519;
            if (orientation == 3)
            {
                _1519 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1519 = _point;
            }
            _1510 = _1519;
        }
        _1496 = _1510;
    }
    float2 source = _1496;
    uint _1538_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1538_dummy_parameter));
    bool _1545 = mapSize.y >= (mapSize.x * 2);
    bool _1551;
    if (_1545)
    {
        _1551 = mapSize.x > 1;
    }
    else
    {
        _1551 = _1545;
    }
    int2 _1552;
    if (_1551)
    {
        _1552 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1552 = mapSize;
    }
    int2 baseSize = _1552;
    if (baseSize.x <= 1)
    {
        return fallback;
    }
    float2 clamped = clamp(source, 0.0f.xx, max(size - 0.001000000047497451305389404296875f.xx, 0.0f.xx));
    float2 texelsPerTile = float2(baseSize) / max(size, 1.0f.xx);
    int2 at = clamp(int2(floor(clamped * texelsPerTile)), int2(0, 0), baseSize - int2(1, 1));
    int4 data = int4((overheadMap.Load(int3(at, 0)) * 255.0f) + 0.5f.xxxx);
    if (data.w == 0)
    {
        return fallback;
    }
    return float(((data.y * 256) + data.z) - 32768) / 256.0f;
}

float terrainBaseAt(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1336;
    if (orientation == 1)
    {
        _1336 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1350;
        if (orientation == 2)
        {
            _1350 = size - _point;
        }
        else
        {
            float2 _1359;
            if (orientation == 3)
            {
                _1359 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1359 = _point;
            }
            _1350 = _1359;
        }
        _1336 = _1350;
    }
    float2 source = _1336;
    bool _1378 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1386;
    if (!_1378)
    {
        _1386 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1386 = _1378;
    }
    if (_1386)
    {
        return fallback;
    }
    uint _1395_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1395_dummy_parameter));
    bool _1402 = mapSize.y >= (mapSize.x * 2);
    bool _1408;
    if (_1402)
    {
        _1408 = mapSize.x > 1;
    }
    else
    {
        _1408 = _1402;
    }
    int2 _1409;
    if (_1408)
    {
        _1409 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1409 = mapSize;
    }
    int2 baseSize = _1409;
    float2 texelsPerTile = float2(baseSize) / max(size, 1.0f.xx);
    int2 at = int2(floor(source * texelsPerTile));
    if (any(bool2(at.x >= baseSize.x, at.y >= baseSize.y)))
    {
        return fallback;
    }
    int4 data = int4((overheadMap.Load(int3(at, 0)) * 255.0f) + 0.5f.xxxx);
    if (data.w == 0)
    {
        return fallback;
    }
    return float(((data.y * 256) + data.z) - 32768) / 256.0f;
}

float riseAt(float2 pixel, float z)
{
    float2 param = pixel;
    float ground = groundAt(param);
    float2 param_1 = pixel + float2(0.0f, 4.0f);
    float below = groundAt(param_1);
    if ((ground < (-10000.0f)) || (below < (-10000.0f)))
    {
        return 0.0f;
    }
    float slope = ((below - ground) * ambient_view.z) / 4.0f;
    float _3212;
    if (slope > 0.100000001490116119384765625f)
    {
        _3212 = max(0.0f, (z - ground) / ((slope * 4.0f) / 3.0f));
    }
    else
    {
        _3212 = 0.0f;
    }
    return _3212;
}

float spriteFlatness(float2 pixel, float hereZ, float scale)
{
    float sxz = 0.0f;
    float sxx = 0.0f;
    float hxz = 0.0f;
    float hxx = 0.0f;
    for (int i = -3; i <= 3; i++)
    {
        if (i == 0)
        {
            continue;
        }
        float off = 2.0f * float(i);
        float2 param = pixel + float2(0.0f, off * scale);
        float4 v = positionAt(param);
        if (v.w < 0.25f)
        {
            float2 param_1 = v.xy;
            float param_2 = v.z / 27.7128124237060546875f;
            bool param_3 = false;
            float2 param_4 = ambient_frame.xy;
            float dz = lotPoint(param_1, param_2, param_3, param_4).z - hereZ;
            float w = 1.0f - smoothstep(0.100000001490116119384765625f, 0.180000007152557373046875f, abs(dz));
            sxz += ((w * off) * dz);
            sxx += ((w * off) * off);
        }
        float2 param_5 = pixel + float2(off * scale, 0.0f);
        float4 h = positionAt(param_5);
        if (h.w < 0.25f)
        {
            float2 param_6 = h.xy;
            float param_7 = h.z / 27.7128124237060546875f;
            bool param_8 = false;
            float2 param_9 = ambient_frame.xy;
            float dz_1 = lotPoint(param_6, param_7, param_8, param_9).z - hereZ;
            float w_1 = 1.0f - smoothstep(0.100000001490116119384765625f, 0.180000007152557373046875f, abs(dz_1));
            hxz += ((w_1 * off) * dz_1);
            hxx += ((w_1 * off) * off);
        }
    }
    float slope = 40.0f * max(abs(sxz) / max(sxx, 8.0f), abs(hxz) / max(hxx, 8.0f));
    return 1.0f - smoothstep(0.3499999940395355224609375f, 0.699999988079071044921875f, slope);
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _797 = (row < 0) || (row >= stories);
    bool _804;
    if (!_797)
    {
        _804 = at.x < 0;
    }
    else
    {
        _804 = _797;
    }
    bool _811;
    if (!_804)
    {
        _811 = at.y < 0;
    }
    else
    {
        _811 = _804;
    }
    bool _820;
    if (!_811)
    {
        _820 = at.x >= size.x;
    }
    else
    {
        _820 = _811;
    }
    bool _828;
    if (!_820)
    {
        _828 = at.y >= bandH;
    }
    else
    {
        _828 = _820;
    }
    if (_828)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _839 = band < 0;
    bool _850;
    if (!_839)
    {
        _850 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _850 = _839;
    }
    if (_850)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _1032_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _1032_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    int stories = max(1, (size.y / max(1, (5 * bandH))));
    int2 param_1 = at;
    int param_2 = cat;
    int param_3 = row;
    int2 param_4 = size;
    int param_5 = bandH;
    int param_6 = stories;
    return maskCatFast(param_1, param_2, param_3, param_4, param_5, param_6);
}

float floorAt(int2 at, int row, float fallback)
{
    int2 param = at;
    int param_1 = 1;
    int param_2 = row;
    int code = maskCatAt(param, param_1, param_2);
    float _1069;
    if (code == 0)
    {
        _1069 = fallback;
    }
    else
    {
        _1069 = (ambient_contact.w + (float(row) * 2.9500000476837158203125f)) + (float(code - 1) / 8.0f);
    }
    return _1069;
}

float matchArchWall(float3 rawHere, float2 sceneXY, float rawKey, float nSurfX, out float3 outWallPos, out float2 outWallN)
{
    outWallPos = rawHere;
    outWallN = 0.0f.xx;
    uint _5416_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _5416_dummy_parameter));
    if (mSize.x <= 1)
    {
        return 0.0f;
    }
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 param_1 = sceneXY;
    float param_2 = rawKey + 0.14000000059604644775390625f;
    bool param_3 = false;
    float2 param_4 = ambient_frame.xy;
    float3 shifted = lotPoint(param_1, param_2, param_3, param_4);
    float2 atS = shifted.xy + ambient_frame.w.xx;
    float2 atR = rawHere.xy + ambient_frame.w.xx;
    int2 baseCell = int2(floor(atS - 0.5f.xx));
    float bestW = 0.0f;
    float bestScore = -100000.0f;
    float2 bestN = 0.707106769084930419921875f.xx;
    float2 snappedAt = atS;
    bool bestOverhangs = false;
    bool hasDiagonal = false;
    float2 diagonalAt = atS;
    float hasNx = step(0.1500000059604644775390625f, abs(nSurfX));
    float clampedNx = clamp(nSurfX, -0.75f, 0.75f);
    float _5554;
    int _5602;
    int _5609;
    int _5631;
    float _5652;
    float _5772;
    float _5793;
    float2 _5813;
    float2 _5820;
    float2 _5831;
    float2 _5847;
    float2 _5858;
    float2 _5865;
    bool _6022;
    float _6182;
    for (int cy = 0; cy <= 1; cy++)
    {
        for (int cx = 0; cx <= 1; cx++)
        {
            int2 cell = baseCell + int2(cx, cy);
            bool _5511 = cell.x < 0;
            bool _5518;
            if (!_5511)
            {
                _5518 = cell.y < 0;
            }
            else
            {
                _5518 = _5511;
            }
            bool _5527;
            if (!_5518)
            {
                _5527 = cell.x >= mSize.x;
            }
            else
            {
                _5527 = _5518;
            }
            bool _5535;
            if (!_5527)
            {
                _5535 = cell.y >= bandH;
            }
            else
            {
                _5535 = _5527;
            }
            if (_5535)
            {
                continue;
            }
            int2 param_5 = cell;
            int param_6 = 1;
            int param_7 = 0;
            int2 param_8 = mSize;
            int param_9 = bandH;
            int param_10 = stories;
            int baseCode = maskCatFast(param_5, param_6, param_7, param_8, param_9, param_10);
            if (baseCode == 0)
            {
                float2 param_11 = (float2(cell) + 0.5f.xx) - ambient_frame.w.xx;
                float param_12 = ambient_contact.w;
                _5554 = terrainBaseAt(param_11, param_12);
            }
            else
            {
                _5554 = ambient_contact.w + (float(baseCode - 1) / 8.0f);
            }
            float base0 = _5554;
            int rBase = clamp(int(floor((shifted.z - base0) / 2.9500000476837158203125f)), 0, stories - 1);
            int wBits = 0;
            for (int rOff = 0; rOff <= 2; rOff++)
            {
                if (rOff == 0)
                {
                    _5602 = rBase;
                }
                else
                {
                    if (rOff == 1)
                    {
                        _5609 = rBase - 1;
                    }
                    else
                    {
                        _5609 = rBase + 1;
                    }
                    _5602 = _5609;
                }
                int r = _5602;
                if ((r < 0) || (r >= stories))
                {
                    continue;
                }
                if (r == 0)
                {
                    _5631 = baseCode;
                }
                else
                {
                    int2 param_13 = cell;
                    int param_14 = 1;
                    int param_15 = r;
                    int2 param_16 = mSize;
                    int param_17 = bandH;
                    int param_18 = stories;
                    _5631 = maskCatFast(param_13, param_14, param_15, param_16, param_17, param_18);
                }
                int rowCode = _5631;
                if (rowCode == 0)
                {
                    _5652 = base0 + (float(r) * 2.9500000476837158203125f);
                }
                else
                {
                    _5652 = (ambient_contact.w + (float(r) * 2.9500000476837158203125f)) + (float(rowCode - 1) / 8.0f);
                }
                float floorZ = _5652;
                bool _5677 = shifted.z < (floorZ - 0.1599999964237213134765625f);
                bool _5688;
                if (!_5677)
                {
                    _5688 = shifted.z > ((floorZ + 2.9500000476837158203125f) + 0.07999999821186065673828125f);
                }
                else
                {
                    _5688 = _5677;
                }
                if (_5688)
                {
                    continue;
                }
                int2 param_19 = cell;
                int param_20 = 3;
                int param_21 = r;
                int2 param_22 = mSize;
                int param_23 = bandH;
                int param_24 = stories;
                int cellW = maskCatFast(param_19, param_20, param_21, param_22, param_23, param_24);
                if (shifted.z > (floorZ + 0.319999992847442626953125f))
                {
                    int upMask = (((cellW & 64) != 0) ? 3 : 0) | (((cellW & 128) != 0) ? 60 : 0);
                    cellW &= upMask;
                }
                wBits |= (cellW & 63);
            }
            if (wBits == 0)
            {
                continue;
            }
            float2 cMin = float2(cell);
            float2 cMax = cMin + 1.0f.xx;
            for (int d = 0; d < 4; d++)
            {
                if ((wBits & (1 << d)) == 0)
                {
                    continue;
                }
                bool2 _5767 = (d <= 1).xx;
                float2 wn = float2(_5767.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _5767.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
                if (d <= 1)
                {
                    _5772 = clamp(atS.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _5772 = clamp(atS.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pS = _5772;
                if (d <= 1)
                {
                    _5793 = clamp(atR.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _5793 = clamp(atR.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pR = _5793;
                if (d == 0)
                {
                    _5813 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _5820 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _5831 = cMin;
                        }
                        else
                        {
                            _5831 = float2(cMin.x, cMax.y);
                        }
                        _5820 = _5831;
                    }
                    _5813 = _5820;
                }
                float2 segA = _5813;
                if (d == 0)
                {
                    _5847 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _5858 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _5865 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _5865 = cMax;
                        }
                        _5858 = _5865;
                    }
                    _5847 = _5858;
                }
                float2 segB = _5847;
                float2 clS = lerp(segA, segB, pS.xx);
                float2 clR = lerp(segA, segB, pR.xx);
                float dS = length(atS - clS);
                float dR = length(atR - clR);
                bool useR = (dot(atR - clR, wn) >= (-0.0199999995529651641845703125f)) && (dR < dS);
                float dist = useR ? dR : dS;
                float w = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist);
                if (w > 0.0f)
                {
                    bool2 _5929 = useR.xx;
                    float2 closest = float2(_5929.x ? clR.x : clS.x, _5929.y ? clR.y : clS.y);
                    float pSeg = useR ? pR : pS;
                    float2 segMid = (segA + segB) * 0.5f;
                    float camDelta = (segMid.x + segMid.y) - (closest.x + closest.y);
                    float nearLowEnd = 1.0f - smoothstep(-0.189999997615814208984375f, -0.100000001490116119384765625f, pSeg);
                    float nearHighEnd = smoothstep(0.800000011920928955078125f, 0.959999978542327880859375f, pSeg);
                    float endPen = (nearLowEnd * 0.14000000059604644775390625f) + (nearHighEnd * ((camDelta < (-0.100000001490116119384765625f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f));
                    float expNx = (wn.x - wn.y) * 0.4799999892711639404296875f;
                    float nxBonus = (hasNx * 0.119999997317790985107421875f) * (1.0f - abs(clampedNx - expNx));
                    float score = ((1.0f - (dist / 0.1599999964237213134765625f)) - endPen) + nxBonus;
                    bestW = max(bestW, w);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestN = wn;
                        float column = (atS.x - atS.y) - (segA.x - segA.y);
                        if (d <= 1)
                        {
                            _6022 = (column > 0.0f) || (column < (-1.0f));
                        }
                        else
                        {
                            _6022 = (column < 0.0f) || (column > 1.0f);
                        }
                        bestOverhangs = _6022;
                        snappedAt = closest + (wn * 0.0350000001490116119384765625f);
                    }
                }
            }
            if ((wBits & 32) != 0)
            {
                float2 wn_1 = 0.707106769084930419921875f.xx;
                float2 segA_1 = float2(cMin.x, cMax.y);
                float2 segB_1 = float2(cMax.x, cMin.y);
                float pS_1 = clamp(0.5f * ((atS.x - cMin.x) - (atS.y - cMax.y)), 0.0f, 1.0f);
                float pR_1 = clamp(0.5f * ((atR.x - cMin.x) - (atR.y - cMax.y)), 0.0f, 1.0f);
                float2 clS_1 = lerp(segA_1, segB_1, pS_1.xx);
                float2 clR_1 = lerp(segA_1, segB_1, pR_1.xx);
                float dS_1 = length(atS - clS_1);
                float dR_1 = length(atR - clR_1);
                bool useR_1 = (dot(atR - clR_1, wn_1) >= (-0.0199999995529651641845703125f)) && (dR_1 < dS_1);
                float dist_1 = useR_1 ? dR_1 : dS_1;
                float w_1 = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist_1);
                if (w_1 > 0.0f)
                {
                    bool2 _6139 = useR_1.xx;
                    float2 closest_1 = float2(_6139.x ? clR_1.x : clS_1.x, _6139.y ? clR_1.y : clS_1.y);
                    if ((pS_1 > 0.0f) && (pS_1 < 1.0f))
                    {
                        hasDiagonal = true;
                        diagonalAt = closest_1 + (wn_1 * 0.0350000001490116119384765625f);
                    }
                    float pSeg_1 = useR_1 ? pR_1 : pS_1;
                    float2 segMid_1 = (segA_1 + segB_1) * 0.5f;
                    float camDelta_1 = (segMid_1.x + segMid_1.y) - (closest_1.x + closest_1.y);
                    if ((pSeg_1 <= 0.00200000009499490261077880859375f) || (pSeg_1 >= 0.99800002574920654296875f))
                    {
                        _6182 = (camDelta_1 < (-0.20000000298023223876953125f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f;
                    }
                    else
                    {
                        _6182 = 0.0f;
                    }
                    float endPen_1 = _6182;
                    float nxBonus_1 = (hasNx * 0.119999997317790985107421875f) * (1.0f - abs(clampedNx));
                    float score_1 = ((1.0f - (dist_1 / 0.1599999964237213134765625f)) - endPen_1) + nxBonus_1;
                    bestW = max(bestW, w_1);
                    if (score_1 > bestScore)
                    {
                        bestScore = score_1;
                        bestN = wn_1;
                        bestOverhangs = false;
                        snappedAt = closest_1 + (wn_1 * 0.0350000001490116119384765625f);
                    }
                }
            }
            if ((wBits & 16) != 0)
            {
                float pS_2 = clamp(0.5f * ((atS.x - cMin.x) + (atS.y - cMin.y)), 0.0f, 1.0f);
                float pR_2 = clamp(0.5f * ((atR.x - cMin.x) + (atR.y - cMin.y)), 0.0f, 1.0f);
                float2 clS_2 = cMin + pS_2.xx;
                float2 clR_2 = cMin + pR_2.xx;
                float side = ((atS.x - cMin.x) >= (atS.y - cMin.y)) ? 1.0f : (-1.0f);
                float2 wn_2 = float2(0.707106769084930419921875f * side, (-0.707106769084930419921875f) * side);
                float dS_2 = length(atS - clS_2);
                float dR_2 = length(atR - clR_2);
                bool useR_2 = (dot(atR - clR_2, wn_2) >= (-0.0199999995529651641845703125f)) && (dR_2 < dS_2);
                float dist_2 = useR_2 ? dR_2 : dS_2;
                float w_2 = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist_2);
                if (w_2 > 0.0f)
                {
                    bool2 _6320 = useR_2.xx;
                    float2 closest_2 = float2(_6320.x ? clR_2.x : clS_2.x, _6320.y ? clR_2.y : clS_2.y);
                    float pSeg_2 = useR_2 ? pR_2 : pS_2;
                    float2 segMid_2 = cMin + 0.5f.xx;
                    float camDelta_2 = (segMid_2.x + segMid_2.y) - (closest_2.x + closest_2.y);
                    float nearLowEnd_1 = 1.0f - smoothstep(0.0f, 0.07999999821186065673828125f, pSeg_2);
                    float nearHighEnd_1 = smoothstep(0.839999973773956298828125f, 0.9700000286102294921875f, pSeg_2);
                    float endPen_2 = (nearLowEnd_1 * 0.14000000059604644775390625f) + (nearHighEnd_1 * ((camDelta_2 < (-0.100000001490116119384765625f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f));
                    float score_2 = (1.0f - (dist_2 / 0.1599999964237213134765625f)) - endPen_2;
                    bestW = max(bestW, w_2);
                    if (score_2 > bestScore)
                    {
                        bestScore = score_2;
                        bestN = wn_2;
                        bestOverhangs = false;
                        snappedAt = closest_2 + (wn_2 * 0.0350000001490116119384765625f);
                    }
                }
            }
        }
    }
    if (bestW <= 0.001000000047497451305389404296875f)
    {
        return 0.0f;
    }
    if (bestOverhangs && hasDiagonal)
    {
        bestN = 0.707106769084930419921875f.xx;
        snappedAt = diagonalAt;
    }
    outWallN = bestN;
    outWallPos = float3(snappedAt - ambient_frame.w.xx, shifted.z);
    return bestW;
}

float3 builtWallPoint(float2 sceneXY, float key, float2 n)
{
    float2 param = sceneXY;
    float param_1 = key + 0.14000000059604644775390625f;
    bool param_2 = false;
    float2 param_3 = ambient_frame.xy;
    float3 shifted = lotPoint(param, param_1, param_2, param_3);
    float2 at = shifted.xy + ambient_frame.w.xx;
    float2 snapped = at;
    if (abs(n.x) > 0.89999997615814208984375f)
    {
        snapped.x = floor(at.x + 0.5f);
    }
    else
    {
        if (abs(n.y) > 0.89999997615814208984375f)
        {
            snapped.y = floor(at.y + 0.5f);
        }
        else
        {
            snapped += (0.5f * (floor((at.x + at.y) + 0.5f) - (at.x + at.y))).xx;
        }
    }
    if (length(snapped - at) > 0.25f)
    {
        snapped = at;
    }
    return float3((snapped + (n * 0.0350000001490116119384765625f)) - ambient_frame.w.xx, shifted.z);
}

int voxelAoRows(int2 oSize)
{
    int aoSize = max(1, (oSize.x / 4));
    return max(1, (((oSize.y - oSize.x) - 256) / (512 + aoSize)));
}

float sampleHullDilated(float2 op, float key, int yOffset, int2 sliceMax, float pad)
{
    int2 center = int2(floor(op));
    float best = 0.0f;
    for (int dy = -1; dy <= 1; dy++)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            int2 c = clamp(center + int2(dx, dy), int2(0, 0), sliceMax);
            int4 r = int4((voxelMap.Load(int3(int2(c.x, c.y + yOffset), 0)) * 255.0f) + 0.5f.xxxx);
            int f = (r.x * 256) + r.y;
            if (f == 0)
            {
                continue;
            }
            float frontKey = (float(f) / 256.0f) - 16.0f;
            float backKey = (float((r.z * 256) + r.w) / 256.0f) - 16.0f;
            float v = smoothstep(-pad, 0.0599999986588954925537109375f, frontKey - key) * smoothstep(-pad, 0.0599999986588954925537109375f, key - backKey);
            best = max(best, v);
        }
    }
    return best;
}

float dualViewHullSolid(float3 q, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float pad)
{
    float2 op0 = float2(((q.x - q.y) + lotSz.x) * 16.0f, (((q.x + q.y) * 8.0f) - (q.z * 20.0f)) + topMarginHalf);
    bool _5281 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _5291;
    if (!_5281)
    {
        _5291 = op0.x >= float(oSize.x);
    }
    else
    {
        _5291 = _5281;
    }
    bool _5300;
    if (!_5291)
    {
        _5300 = op0.y >= float(halfH);
    }
    else
    {
        _5300 = _5291;
    }
    if (_5300)
    {
        return 0.0f;
    }
    float2 param = op0;
    float param_1 = (q.x + q.y) + (0.800000011920928955078125f * q.z);
    int param_2 = 0;
    int2 param_3 = sliceMax;
    float param_4 = pad;
    float in0 = sampleHullDilated(param, param_1, param_2, param_3, param_4);
    if (in0 <= 0.00999999977648258209228515625f)
    {
        return 0.0f;
    }
    float3 qB = float3(lotSz.y - q.y, q.x, q.z);
    float2 op1 = float2(((qB.x - qB.y) + lotSz.x) * 16.0f, (((qB.x + qB.y) * 8.0f) - (qB.z * 20.0f)) + topMarginHalf);
    bool _5364 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _5374;
    if (!_5364)
    {
        _5374 = op1.x >= float(oSize.x);
    }
    else
    {
        _5374 = _5364;
    }
    bool _5383;
    if (!_5374)
    {
        _5383 = op1.y >= float(halfH);
    }
    else
    {
        _5383 = _5374;
    }
    if (_5383)
    {
        return 0.0f;
    }
    float2 param_5 = op1;
    float param_6 = (qB.x + qB.y) + (0.800000011920928955078125f * qB.z);
    int param_7 = halfH;
    int2 param_8 = sliceMax;
    float param_9 = pad;
    float in1 = sampleHullDilated(param_5, param_6, param_7, param_8, param_9);
    return min(in0, in1);
}

float indoors(float3 lot)
{
    uint _1093_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1093_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1145;
    float _1158;
    float2 _1279;
    float2 _1287;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _1145 = f.x;
        }
        else
        {
            _1145 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1158 = f.y;
        }
        else
        {
            _1158 = 1.0f - f.y;
        }
        float weight = _1145 * _1158;
        int2 at = base + int2(i & 1, i >> 1);
        int2 param_1 = at;
        int param_2 = 1;
        int param_3 = 0;
        int2 param_4 = mSize;
        int param_5 = bandH;
        int param_6 = stories;
        int baseCode = maskCatFast(param_1, param_2, param_3, param_4, param_5, param_6);
        if (baseCode == 0)
        {
            continue;
        }
        float ground = ambient_contact.w + (float(baseCode - 1) / 8.0f);
        if (lot.z > ((ground + (float(stories) * 2.9500000476837158203125f)) - 0.100000001490116119384765625f))
        {
            continue;
        }
        if (lot.z < (ground - 0.119999997317790985107421875f))
        {
            continue;
        }
        int row = clamp(int(floor(((lot.z - ground) + 0.099899999797344207763671875f) / 2.9500000476837158203125f)), 0, stories - 1);
        int2 param_7 = at;
        int param_8 = 0;
        int param_9 = row;
        int2 param_10 = mSize;
        int param_11 = bandH;
        int param_12 = stories;
        if (maskCatFast(param_7, param_8, param_9, param_10, param_11, param_12) < 2)
        {
            continue;
        }
        int2 param_13 = at;
        int param_14 = 2;
        int param_15 = row;
        int2 param_16 = mSize;
        int param_17 = bandH;
        int param_18 = stories;
        int part = maskCatFast(param_13, param_14, param_15, param_16, param_17, param_18) & 7;
        if (part == 0)
        {
            sum += weight;
            continue;
        }
        if (part == 1)
        {
            _1279 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _1287 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _1295 = (part == 3).xx;
                _1287 = float2(_1295.x ? (-1.0f).xx.x : 1.0f.xx.x, _1295.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _1279 = _1287;
        }
        float2 toward = _1279;
        sum += (weight * smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((lot.xy + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward)));
    }
    return sum;
}

bool onActiveLot(float2 _point)
{
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _463;
    if ((orient & 1) == 0)
    {
        _463 = ambient_drift.zw;
    }
    else
    {
        _463 = ambient_drift.wz;
    }
    float2 size = max(_463, 1.0f.xx);
    bool _483 = all(bool2(_point.x >= 0.25f.xx.x, _point.y >= 0.25f.xx.y));
    bool _492;
    if (_483)
    {
        float2 _489 = size - 0.25f.xx;
        _492 = all(bool2(_point.x <= _489.x, _point.y <= _489.y));
    }
    else
    {
        _492 = _483;
    }
    return _492;
}

float foundationHitT(int2 c, float2 start, float2 direction, float rise, float startZ, float tEnter, float tExit, int2 maskSize, int bandH, int stories)
{
    int2 param = c;
    int param_1 = 2;
    int param_2 = 0;
    int2 param_3 = maskSize;
    int param_4 = bandH;
    int param_5 = stories;
    int halfCode = maskCatFast(param, param_1, param_2, param_3, param_4, param_5);
    if ((halfCode & 8) == 0)
    {
        return -1.0f;
    }
    int2 param_6 = c;
    int param_7 = 1;
    int param_8 = 0;
    int2 param_9 = maskSize;
    int param_10 = bandH;
    int param_11 = stories;
    int code = maskCatFast(param_6, param_7, param_8, param_9, param_10, param_11);
    if (code == 0)
    {
        return -1.0f;
    }
    float top = (ambient_contact.w + (float(code - 1) / 8.0f)) - 0.0599999986588954925537109375f;
    if ((startZ + (tEnter * rise)) >= top)
    {
        return -1.0f;
    }
    int part = halfCode & 7;
    if (part == 0)
    {
        return tEnter;
    }
    float2 _3351;
    if (part == 1)
    {
        _3351 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _3357;
        if (part == 2)
        {
            _3357 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _3363 = (part == 3).xx;
            _3357 = float2(_3363.x ? (-1.0f).xx.x : 1.0f.xx.x, _3363.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _3351 = _3357;
    }
    float2 toward = _3351;
    float2 entry = (start + (direction * tEnter)) - float2(c);
    if (dot(entry - 0.5f.xx, toward) >= 0.0f)
    {
        return tEnter;
    }
    float _3389;
    if (part <= 2)
    {
        _3389 = direction.x - direction.y;
    }
    else
    {
        _3389 = direction.x + direction.y;
    }
    float denom = _3389;
    if (abs(denom) <= 9.9999997473787516355514526367188e-05f)
    {
        return -1.0f;
    }
    float _3413;
    if (part <= 2)
    {
        _3413 = ((start.y - float(c.y)) - (start.x - float(c.x))) / denom;
    }
    else
    {
        _3413 = ((1.0f - (start.x - float(c.x))) - (start.y - float(c.y))) / denom;
    }
    float tD = _3413;
    bool _3455 = (tD > tEnter) && (tD <= tExit);
    bool _3465;
    if (_3455)
    {
        _3465 = (startZ + (tD * rise)) < top;
    }
    else
    {
        _3465 = _3455;
    }
    return _3465 ? tD : (-1.0f);
}

int effectiveRoomAt(int2 cell, int row, float2 localU)
{
    int2 param = cell;
    int param_1 = 0;
    int param_2 = row;
    int code = maskCatAt(param, param_1, param_2);
    int room = code >> 1;
    if (room == 0)
    {
        return 0;
    }
    int2 param_3 = cell;
    int param_4 = 2;
    int param_5 = row;
    int part = maskCatAt(param_3, param_4, param_5) & 7;
    if (part == 0)
    {
        return room;
    }
    float2 _3259;
    if (part == 1)
    {
        _3259 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _3265;
        if (part == 2)
        {
            _3265 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _3271 = (part == 3).xx;
            _3265 = float2(_3271.x ? (-1.0f).xx.x : 1.0f.xx.x, _3271.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _3259 = _3265;
    }
    float2 toward = _3259;
    return (dot(localU - 0.5f.xx, toward) >= 0.0f) ? room : 0;
}

bool windowEdge(int2 from, int2 to, int row, int2 size, int bandH, int stories)
{
    int bit = (from.x != to.x) ? 64 : 128;
    int2 param = max(from, to);
    int param_1 = 4;
    int param_2 = row;
    int2 param_3 = size;
    int param_4 = bandH;
    int param_5 = stories;
    return (maskCatFast(param, param_1, param_2, param_3, param_4, param_5) & bit) != 0;
}

float3 wallRay(float3 here, float onFlatFloor, float2 horizN)
{
    float3 sun = ambient_sunLot.xyz;
    float across = length(sun.xy);
    if (across < 0.001000000047497451305389404296875f)
    {
        return float3(1.0f, 0.0f, 0.0f);
    }
    uint _3487_dummy_parameter;
    int2 maskTexSize = int2(spvTextureSize(indoorMap, uint(0), _3487_dummy_parameter));
    int2 param = maskTexSize;
    int maskBandH = indoorBandH(param);
    int stories = max(1, (maskTexSize.y / max(1, (5 * maskBandH))));
    float2 direction = sun.xy / across.xx;
    float rise = sun.z / across;
    float invAcross = length(sun) / across;
    float2 start = (here.xy + ambient_frame.w.xx) + (horizN * (0.0599999986588954925537109375f * (1.0f - onFlatFloor)));
    float startZ = here.z;
    float topGuard = lerp(0.0f, 0.119999997317790985107421875f, onFlatFloor);
    int2 cell = int2(floor(start));
    int2 stepDir = int2(sign(direction));
    float2 safeDir = direction + (float2(bool2(direction.x == 0.0f.xx.x, direction.y == 0.0f.xx.y)) * 9.9999997473787516355514526367188e-06f);
    float2 delta = abs(1.0f.xx / safeDir);
    float2 next = ((float2(cell) + max(float2(stepDir), 0.0f.xx)) - start) / safeDir;
    float maxReachH = (ambient_sunLot.w * across) + 0.25f;
    float maxDist = min(maxReachH, ((float(stories) * 2.9500000476837158203125f) + 1.5f) / max(rise, 0.119999997317790985107421875f));
    float vis = 1.0f;
    float winHit = 0.0f;
    float wallOccTSum = 0.0f;
    float wallOccW = 0.0f;
    float tPrev = 0.0f;
    float _3659;
    float _3858;
    float _3882;
    int2 _4452;
    float _4482;
    float _4495;
    float _4556;
    float2 _4605;
    int _4646;
    int _4653;
    int _4675;
    int _4690;
    int _4735;
    int _4751;
    int _4795;
    int _4811;
    int _4948;
    int _4963;
    float _5014;
    for (int i = 0; i < 64; i++)
    {
        bool _3599 = cell.x < 0;
        bool _3605;
        if (_3599)
        {
            _3605 = stepDir.x <= 0;
        }
        else
        {
            _3605 = _3599;
        }
        bool _3620;
        if (!_3605)
        {
            bool _3613 = cell.x >= maskTexSize.x;
            bool _3619;
            if (_3613)
            {
                _3619 = stepDir.x >= 0;
            }
            else
            {
                _3619 = _3613;
            }
            _3620 = _3619;
        }
        else
        {
            _3620 = _3605;
        }
        bool _3633;
        if (!_3620)
        {
            bool _3626 = cell.y < 0;
            bool _3632;
            if (_3626)
            {
                _3632 = stepDir.y <= 0;
            }
            else
            {
                _3632 = _3626;
            }
            _3633 = _3632;
        }
        else
        {
            _3633 = _3620;
        }
        bool _3647;
        if (!_3633)
        {
            bool _3640 = cell.y >= maskBandH;
            bool _3646;
            if (_3640)
            {
                _3646 = stepDir.y >= 0;
            }
            else
            {
                _3646 = _3640;
            }
            _3647 = _3646;
        }
        else
        {
            _3647 = _3633;
        }
        if (_3647)
        {
            break;
        }
        bool alongX = next.x < next.y;
        if (alongX)
        {
            _3659 = next.x;
        }
        else
        {
            _3659 = next.y;
        }
        float t = _3659;
        float segEnd = min(t, maxDist);
        int2 param_1 = cell;
        int param_2 = 1;
        int param_3 = 0;
        int2 param_4 = maskTexSize;
        int param_5 = maskBandH;
        int param_6 = stories;
        int cellCode0 = maskCatFast(param_1, param_2, param_3, param_4, param_5, param_6);
        if (i == 0)
        {
            int2 param_7 = cell;
            float2 param_8 = start;
            float2 param_9 = direction;
            float param_10 = rise;
            float param_11 = startZ;
            float param_12 = 0.0f;
            float param_13 = min(t, maxDist);
            int2 param_14 = maskTexSize;
            int param_15 = maskBandH;
            int param_16 = stories;
            float tB = foundationHitT(param_7, param_8, param_9, param_10, param_11, param_12, param_13, param_14, param_15, param_16);
            if (tB > 0.0f)
            {
                wallOccTSum += (vis * (tB * invAcross));
                wallOccW += vis;
                vis = 0.0f;
                break;
            }
        }
        if ((segEnd > tPrev) && (cellCode0 != 0))
        {
            float cellBase0 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
            float zMid = startZ + ((0.5f * (tPrev + segEnd)) * rise);
            int midRow = clamp(int(floor(((zMid - cellBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
            int lowR = max(0, (midRow - 1));
            int highR = min((stories - 1), (midRow + 1));
            int firstPart = 0;
            int secondPart = 0;
            for (int r = lowR; r <= highR; r++)
            {
                int2 param_17 = cell;
                int param_18 = 0;
                int param_19 = r;
                int2 param_20 = maskTexSize;
                int param_21 = maskBandH;
                int param_22 = stories;
                if (maskCatFast(param_17, param_18, param_19, param_20, param_21, param_22) < 2)
                {
                    continue;
                }
                int2 param_23 = cell;
                int param_24 = 2;
                int param_25 = r;
                int2 param_26 = maskTexSize;
                int param_27 = maskBandH;
                int param_28 = stories;
                int p = maskCatFast(param_23, param_24, param_25, param_26, param_27, param_28) & 7;
                if (p == 0)
                {
                    continue;
                }
                if (firstPart == 0)
                {
                    firstPart = p;
                }
                else
                {
                    if ((p != firstPart) && (secondPart == 0))
                    {
                        secondPart = p;
                    }
                }
            }
            for (int _pass = 0; _pass < 2; _pass++)
            {
                int part = (_pass == 0) ? firstPart : secondPart;
                if (part == 0)
                {
                    continue;
                }
                if (part <= 2)
                {
                    _3858 = direction.x - direction.y;
                }
                else
                {
                    _3858 = direction.x + direction.y;
                }
                float denom = _3858;
                if (abs(denom) <= 9.9999997473787516355514526367188e-05f)
                {
                    continue;
                }
                if (part <= 2)
                {
                    _3882 = ((start.y - float(cell.y)) - (start.x - float(cell.x))) / denom;
                }
                else
                {
                    _3882 = ((1.0f - (start.x - float(cell.x))) - (start.y - float(cell.y))) / denom;
                }
                float tDiag = _3882;
                bool _3921 = tDiag <= (tPrev + 9.9999997473787516355514526367188e-05f);
                bool _3929;
                if (!_3921)
                {
                    _3929 = tDiag > (t + 9.9999997473787516355514526367188e-05f);
                }
                else
                {
                    _3929 = _3921;
                }
                if (_3929 || (tDiag > maxDist))
                {
                    continue;
                }
                float2 uDiag = (start + (direction * tDiag)) - float2(cell);
                bool _3950 = any(bool2(uDiag.x < (-0.00999999977648258209228515625f).xx.x, uDiag.y < (-0.00999999977648258209228515625f).xx.y));
                bool _3959;
                if (!_3950)
                {
                    _3959 = any(bool2(uDiag.x > 1.0099999904632568359375f.xx.x, uDiag.y > 1.0099999904632568359375f.xx.y));
                }
                else
                {
                    _3959 = _3950;
                }
                if (_3959)
                {
                    continue;
                }
                float zDiag = startZ + (tDiag * rise);
                int dRow = clamp(int(floor(((zDiag - cellBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
                int hitRow = -1;
                int2 param_29 = cell;
                int param_30 = 0;
                int param_31 = dRow;
                int2 param_32 = maskTexSize;
                int param_33 = maskBandH;
                int param_34 = stories;
                bool _3993 = maskCatFast(param_29, param_30, param_31, param_32, param_33, param_34) >= 2;
                bool _4011;
                if (_3993)
                {
                    int2 param_35 = cell;
                    int param_36 = 2;
                    int param_37 = dRow;
                    int2 param_38 = maskTexSize;
                    int param_39 = maskBandH;
                    int param_40 = stories;
                    _4011 = (maskCatFast(param_35, param_36, param_37, param_38, param_39, param_40) & 7) == part;
                }
                else
                {
                    _4011 = _3993;
                }
                if (_4011)
                {
                    hitRow = dRow;
                }
                else
                {
                    bool _4017 = dRow > 0;
                    bool _4034;
                    if (_4017)
                    {
                        int2 param_41 = cell;
                        int param_42 = 0;
                        int param_43 = dRow - 1;
                        int2 param_44 = maskTexSize;
                        int param_45 = maskBandH;
                        int param_46 = stories;
                        _4034 = maskCatFast(param_41, param_42, param_43, param_44, param_45, param_46) >= 2;
                    }
                    else
                    {
                        _4034 = _4017;
                    }
                    bool _4053;
                    if (_4034)
                    {
                        int2 param_47 = cell;
                        int param_48 = 2;
                        int param_49 = dRow - 1;
                        int2 param_50 = maskTexSize;
                        int param_51 = maskBandH;
                        int param_52 = stories;
                        _4053 = (maskCatFast(param_47, param_48, param_49, param_50, param_51, param_52) & 7) == part;
                    }
                    else
                    {
                        _4053 = _4034;
                    }
                    if (_4053)
                    {
                        hitRow = dRow - 1;
                    }
                    else
                    {
                        bool _4062 = (dRow + 1) < stories;
                        bool _4079;
                        if (_4062)
                        {
                            int2 param_53 = cell;
                            int param_54 = 0;
                            int param_55 = dRow + 1;
                            int2 param_56 = maskTexSize;
                            int param_57 = maskBandH;
                            int param_58 = stories;
                            _4079 = maskCatFast(param_53, param_54, param_55, param_56, param_57, param_58) >= 2;
                        }
                        else
                        {
                            _4079 = _4062;
                        }
                        bool _4098;
                        if (_4079)
                        {
                            int2 param_59 = cell;
                            int param_60 = 2;
                            int param_61 = dRow + 1;
                            int2 param_62 = maskTexSize;
                            int param_63 = maskBandH;
                            int param_64 = stories;
                            _4098 = (maskCatFast(param_59, param_60, param_61, param_62, param_63, param_64) & 7) == part;
                        }
                        else
                        {
                            _4098 = _4079;
                        }
                        if (_4098)
                        {
                            hitRow = dRow + 1;
                        }
                    }
                }
                if (hitRow < 0)
                {
                    continue;
                }
                int botRow = hitRow;
                for (;;)
                {
                    bool _4116 = botRow > 0;
                    bool _4133;
                    if (_4116)
                    {
                        int2 param_65 = cell;
                        int param_66 = 0;
                        int param_67 = botRow - 1;
                        int2 param_68 = maskTexSize;
                        int param_69 = maskBandH;
                        int param_70 = stories;
                        _4133 = maskCatFast(param_65, param_66, param_67, param_68, param_69, param_70) >= 2;
                    }
                    else
                    {
                        _4133 = _4116;
                    }
                    bool _4152;
                    if (_4133)
                    {
                        int2 param_71 = cell;
                        int param_72 = 2;
                        int param_73 = botRow - 1;
                        int2 param_74 = maskTexSize;
                        int param_75 = maskBandH;
                        int param_76 = stories;
                        _4152 = (maskCatFast(param_71, param_72, param_73, param_74, param_75, param_76) & 7) == part;
                    }
                    else
                    {
                        _4152 = _4133;
                    }
                    if (_4152)
                    {
                        botRow--;
                        continue;
                    }
                    else
                    {
                        break;
                    }
                }
                int topRow = hitRow;
                for (;;)
                {
                    bool _4165 = (topRow + 1) < stories;
                    bool _4182;
                    if (_4165)
                    {
                        int2 param_77 = cell;
                        int param_78 = 0;
                        int param_79 = topRow + 1;
                        int2 param_80 = maskTexSize;
                        int param_81 = maskBandH;
                        int param_82 = stories;
                        _4182 = maskCatFast(param_77, param_78, param_79, param_80, param_81, param_82) >= 2;
                    }
                    else
                    {
                        _4182 = _4165;
                    }
                    bool _4201;
                    if (_4182)
                    {
                        int2 param_83 = cell;
                        int param_84 = 2;
                        int param_85 = topRow + 1;
                        int2 param_86 = maskTexSize;
                        int param_87 = maskBandH;
                        int param_88 = stories;
                        _4201 = (maskCatFast(param_83, param_84, param_85, param_86, param_87, param_88) & 7) == part;
                    }
                    else
                    {
                        _4201 = _4182;
                    }
                    if (_4201)
                    {
                        topRow++;
                        continue;
                    }
                    else
                    {
                        break;
                    }
                }
                int2 param_89 = cell;
                int param_90 = botRow;
                float param_91 = cellBase0 + (float(botRow) * 2.9500000476837158203125f);
                float wallBot = floorAt(param_89, param_90, param_91);
                int2 param_92 = cell;
                int param_93 = topRow;
                float param_94 = cellBase0 + (float(topRow) * 2.9500000476837158203125f);
                float wallTop = floorAt(param_92, param_93, param_94) + 2.9500000476837158203125f;
                float topClearD = 1.0f - smoothstep(wallTop - max(topGuard, 0.1599999964237213134765625f), wallTop - 0.02999999932944774627685546875f, here.z);
                if (topClearD > 0.001000000047497451305389404296875f)
                {
                    float pen = min((0.04500000178813934326171875f * tDiag) + 0.0350000001490116119384765625f, 0.5f);
                    float wallV = (topClearD * smoothstep(wallBot - 0.039999999105930328369140625f, wallBot + 0.039999999105930328369140625f, zDiag)) * (1.0f - smoothstep(wallTop - (0.25f * pen), wallTop + (0.75f * pen), zDiag));
                    float winOpen = 0.0f;
                    int winRow = clamp(int(floor(((zDiag - cellBase0) + 0.00999999977648258209228515625f) / 2.9500000476837158203125f)), botRow, topRow);
                    int2 param_95 = cell;
                    int param_96 = 0;
                    int param_97 = winRow;
                    int2 param_98 = maskTexSize;
                    int param_99 = maskBandH;
                    int param_100 = stories;
                    int winMask = maskCatFast(param_95, param_96, param_97, param_98, param_99, param_100);
                    bool _4302 = winMask >= 2;
                    bool _4320;
                    if (_4302)
                    {
                        int2 param_101 = cell;
                        int param_102 = 2;
                        int param_103 = winRow;
                        int2 param_104 = maskTexSize;
                        int param_105 = maskBandH;
                        int param_106 = stories;
                        _4320 = (maskCatFast(param_101, param_102, param_103, param_104, param_105, param_106) & 7) == part;
                    }
                    else
                    {
                        _4320 = _4302;
                    }
                    bool _4326;
                    if (_4320)
                    {
                        _4326 = (winMask & 1) != 0;
                    }
                    else
                    {
                        _4326 = _4320;
                    }
                    if (_4326)
                    {
                        int2 param_107 = cell;
                        int param_108 = winRow;
                        float param_109 = cellBase0 + (float(winRow) * 2.9500000476837158203125f);
                        float winFloor = floorAt(param_107, param_108, param_109);
                        float relH = zDiag - winFloor;
                        float along = uDiag.x;
                        float wPen = (0.039999999105930328369140625f * tDiag) + 0.039999999105930328369140625f;
                        winOpen = ((smoothstep(0.75f - wPen, 0.75f + wPen, relH) * (1.0f - smoothstep(2.349999904632568359375f - wPen, 2.349999904632568359375f + wPen, relH))) * smoothstep(0.14000000059604644775390625f - wPen, 0.14000000059604644775390625f + wPen, along)) * smoothstep(0.14000000059604644775390625f - wPen, 0.14000000059604644775390625f + wPen, 1.0f - along);
                    }
                    float distFade = 1.0f - smoothstep(maxReachH * 0.86000001430511474609375f, maxReachH, tDiag);
                    float occ = (wallV * (1.0f - winOpen)) * distFade;
                    float prevVis = vis;
                    vis = min(vis, 1.0f - occ);
                    float dVis = max(0.0f, prevVis - vis);
                    wallOccTSum += (dVis * (tDiag * invAcross));
                    wallOccW += dVis;
                    winHit = max(winHit, (winOpen * wallV) * distFade);
                    if (vis <= 0.00999999977648258209228515625f)
                    {
                        break;
                    }
                }
            }
            if (vis <= 0.00999999977648258209228515625f)
            {
                break;
            }
        }
        if (t > maxDist)
        {
            break;
        }
        float zCross = startZ + (t * rise);
        if (alongX)
        {
            _4452 = int2(stepDir.x, 0);
        }
        else
        {
            _4452 = int2(0, stepDir.y);
        }
        int2 to = cell + _4452;
        int2 param_110 = to;
        int param_111 = 1;
        int param_112 = 0;
        int2 param_113 = maskTexSize;
        int param_114 = maskBandH;
        int param_115 = stories;
        int toCode0 = maskCatFast(param_110, param_111, param_112, param_113, param_114, param_115);
        if (toCode0 != 0)
        {
            if (alongX)
            {
                _4482 = next.x + delta.x;
            }
            else
            {
                _4482 = next.x;
            }
            if (alongX)
            {
                _4495 = next.y;
            }
            else
            {
                _4495 = next.y + delta.y;
            }
            float tExit = min(_4482, _4495);
            int2 param_116 = to;
            float2 param_117 = start;
            float2 param_118 = direction;
            float param_119 = rise;
            float param_120 = startZ;
            float param_121 = t;
            float param_122 = min(tExit, maxDist);
            int2 param_123 = maskTexSize;
            int param_124 = maskBandH;
            int param_125 = stories;
            float tB_1 = foundationHitT(param_116, param_117, param_118, param_119, param_120, param_121, param_122, param_123, param_124, param_125);
            if (tB_1 >= 0.0f)
            {
                wallOccTSum += (vis * (tB_1 * invAcross));
                wallOccW += vis;
                vis = 0.0f;
                break;
            }
        }
        if ((cellCode0 | toCode0) != 0)
        {
            if (cellCode0 != 0)
            {
                _4556 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
            }
            else
            {
                _4556 = ambient_contact.w + (float(toCode0 - 1) / 8.0f);
            }
            float base0 = _4556;
            if (zCross > ((base0 + (float(stories) * 2.9500000476837158203125f)) + 0.25f))
            {
                break;
            }
            int wRow = clamp(int(floor(((zCross - base0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
            float2 crossing = start + (direction * t);
            if (alongX)
            {
                _4605 = float2(float(stepDir.x), 0.0f);
            }
            else
            {
                _4605 = float2(0.0f, float(stepDir.y));
            }
            float2 edgeStep = _4605;
            float2 localA = (crossing - float2(cell)) - (edgeStep * 0.00999999977648258209228515625f);
            float2 localB = (crossing - float2(to)) + (edgeStep * 0.00999999977648258209228515625f);
            int hitRow_1 = -1;
            for (int off = 0; off <= 2; off++)
            {
                if (off == 0)
                {
                    _4646 = wRow;
                }
                else
                {
                    if (off == 1)
                    {
                        _4653 = wRow - 1;
                    }
                    else
                    {
                        _4653 = wRow + 1;
                    }
                    _4646 = _4653;
                }
                int r_1 = _4646;
                if ((r_1 < 0) || (r_1 >= stories))
                {
                    continue;
                }
                if (cellCode0 != 0)
                {
                    int2 param_126 = cell;
                    int param_127 = r_1;
                    float2 param_128 = localA;
                    _4675 = effectiveRoomAt(param_126, param_127, param_128);
                }
                else
                {
                    _4675 = 0;
                }
                int rA = _4675;
                if (toCode0 != 0)
                {
                    int2 param_129 = to;
                    int param_130 = r_1;
                    float2 param_131 = localB;
                    _4690 = effectiveRoomAt(param_129, param_130, param_131);
                }
                else
                {
                    _4690 = 0;
                }
                int rB = _4690;
                bool _4704 = rA != rB;
                bool _4712;
                if (_4704)
                {
                    _4712 = (rA > 0) || (rB > 0);
                }
                else
                {
                    _4712 = _4704;
                }
                if (_4712)
                {
                    hitRow_1 = r_1;
                    break;
                }
            }
            if (hitRow_1 >= 0)
            {
                int botRow_1 = hitRow_1;
                while (botRow_1 > 0)
                {
                    if (cellCode0 != 0)
                    {
                        int2 param_132 = cell;
                        int param_133 = botRow_1 - 1;
                        float2 param_134 = localA;
                        _4735 = effectiveRoomAt(param_132, param_133, param_134);
                    }
                    else
                    {
                        _4735 = 0;
                    }
                    int rA_1 = _4735;
                    if (toCode0 != 0)
                    {
                        int2 param_135 = to;
                        int param_136 = botRow_1 - 1;
                        float2 param_137 = localB;
                        _4751 = effectiveRoomAt(param_135, param_136, param_137);
                    }
                    else
                    {
                        _4751 = 0;
                    }
                    int rB_1 = _4751;
                    bool _4766 = rA_1 == rB_1;
                    bool _4775;
                    if (!_4766)
                    {
                        _4775 = (rA_1 == 0) && (rB_1 == 0);
                    }
                    else
                    {
                        _4775 = _4766;
                    }
                    if (_4775)
                    {
                        break;
                    }
                    botRow_1--;
                }
                int topRow_1 = hitRow_1;
                while ((topRow_1 + 1) < stories)
                {
                    if (cellCode0 != 0)
                    {
                        int2 param_138 = cell;
                        int param_139 = topRow_1 + 1;
                        float2 param_140 = localA;
                        _4795 = effectiveRoomAt(param_138, param_139, param_140);
                    }
                    else
                    {
                        _4795 = 0;
                    }
                    int rA_2 = _4795;
                    if (toCode0 != 0)
                    {
                        int2 param_141 = to;
                        int param_142 = topRow_1 + 1;
                        float2 param_143 = localB;
                        _4811 = effectiveRoomAt(param_141, param_142, param_143);
                    }
                    else
                    {
                        _4811 = 0;
                    }
                    int rB_2 = _4811;
                    bool _4826 = rA_2 == rB_2;
                    bool _4835;
                    if (!_4826)
                    {
                        _4835 = (rA_2 == 0) && (rB_2 == 0);
                    }
                    else
                    {
                        _4835 = _4826;
                    }
                    if (_4835)
                    {
                        break;
                    }
                    topRow_1++;
                }
                int2 param_144 = to;
                int param_145 = botRow_1;
                float param_146 = base0 + (float(botRow_1) * 2.9500000476837158203125f);
                int2 param_147 = cell;
                int param_148 = botRow_1;
                float param_149 = floorAt(param_144, param_145, param_146);
                float wallBot_1 = floorAt(param_147, param_148, param_149);
                int2 param_150 = to;
                int param_151 = topRow_1;
                float param_152 = base0 + (float(topRow_1) * 2.9500000476837158203125f);
                int2 param_153 = cell;
                int param_154 = topRow_1;
                float param_155 = floorAt(param_150, param_151, param_152);
                float wallTop_1 = floorAt(param_153, param_154, param_155) + 2.9500000476837158203125f;
                float topClearO = 1.0f - smoothstep(wallTop_1 - max(topGuard, 0.1599999964237213134765625f), wallTop_1 - 0.02999999932944774627685546875f, here.z);
                if (topClearO > 0.001000000047497451305389404296875f)
                {
                    float pen_1 = min((0.04500000178813934326171875f * t) + 0.0350000001490116119384765625f, 0.5f);
                    float wallV_1 = (topClearO * smoothstep(wallBot_1 - 0.039999999105930328369140625f, wallBot_1 + 0.039999999105930328369140625f, zCross)) * (1.0f - smoothstep(wallTop_1 - (0.25f * pen_1), wallTop_1 + (0.75f * pen_1), zCross));
                    float winOpen_1 = 0.0f;
                    int winRow_1 = clamp(int(floor(((zCross - base0) + 0.00999999977648258209228515625f) / 2.9500000476837158203125f)), botRow_1, topRow_1);
                    int2 param_156 = cell;
                    int2 param_157 = to;
                    int param_158 = winRow_1;
                    int2 param_159 = maskTexSize;
                    int param_160 = maskBandH;
                    int param_161 = stories;
                    bool winEdge = windowEdge(param_156, param_157, param_158, param_159, param_160, param_161);
                    if (cellCode0 != 0)
                    {
                        int2 param_162 = cell;
                        int param_163 = winRow_1;
                        float2 param_164 = localA;
                        _4948 = effectiveRoomAt(param_162, param_163, param_164);
                    }
                    else
                    {
                        _4948 = 0;
                    }
                    int wRA = _4948;
                    if (toCode0 != 0)
                    {
                        int2 param_165 = to;
                        int param_166 = winRow_1;
                        float2 param_167 = localB;
                        _4963 = effectiveRoomAt(param_165, param_166, param_167);
                    }
                    else
                    {
                        _4963 = 0;
                    }
                    int wRB = _4963;
                    bool _4977 = wRA != wRB;
                    bool _4985;
                    if (_4977)
                    {
                        _4985 = (wRA > 0) || (wRB > 0);
                    }
                    else
                    {
                        _4985 = _4977;
                    }
                    if (_4985 && winEdge)
                    {
                        int2 param_168 = to;
                        int param_169 = winRow_1;
                        float param_170 = base0 + (float(winRow_1) * 2.9500000476837158203125f);
                        int2 param_171 = cell;
                        int param_172 = winRow_1;
                        float param_173 = floorAt(param_168, param_169, param_170);
                        float winFloor_1 = floorAt(param_171, param_172, param_173);
                        float relH_1 = zCross - winFloor_1;
                        if (alongX)
                        {
                            _5014 = crossing.y;
                        }
                        else
                        {
                            _5014 = crossing.x;
                        }
                        float along_1 = frac(_5014);
                        float wPen_1 = (0.039999999105930328369140625f * t) + 0.039999999105930328369140625f;
                        winOpen_1 = ((smoothstep(0.75f - wPen_1, 0.75f + wPen_1, relH_1) * (1.0f - smoothstep(2.349999904632568359375f - wPen_1, 2.349999904632568359375f + wPen_1, relH_1))) * smoothstep(0.100000001490116119384765625f - wPen_1, 0.100000001490116119384765625f + wPen_1, along_1)) * smoothstep(0.100000001490116119384765625f - wPen_1, 0.100000001490116119384765625f + wPen_1, 1.0f - along_1);
                    }
                    float distFade_1 = 1.0f - smoothstep(maxReachH * 0.86000001430511474609375f, maxReachH, t);
                    float occ_1 = (wallV_1 * (1.0f - winOpen_1)) * distFade_1;
                    float prevVis_1 = vis;
                    vis = min(vis, 1.0f - occ_1);
                    float dVis_1 = max(0.0f, prevVis_1 - vis);
                    wallOccTSum += (dVis_1 * (t * invAcross));
                    wallOccW += dVis_1;
                    winHit = max(winHit, (winOpen_1 * wallV_1) * distFade_1);
                    if (vis <= 0.00999999977648258209228515625f)
                    {
                        break;
                    }
                }
            }
        }
        cell = to;
        tPrev = t;
        if (alongX)
        {
            next.x += delta.x;
        }
        else
        {
            next.y += delta.y;
        }
    }
    float _5130;
    if (wallOccW > 9.9999997473787516355514526367188e-05f)
    {
        _5130 = wallOccTSum / wallOccW;
    }
    else
    {
        _5130 = 0.0f;
    }
    return float3(vis, winHit * vis, _5130);
}

void clipAxisSlab(float orig, float dir, float lo, float hi, inout float tEnter, inout float tExit)
{
    if (abs(dir) < 9.9999999747524270787835121154785e-07f)
    {
        if ((orig < lo) || (orig > hi))
        {
            tEnter = 1000000.0f;
            tExit = -1000000.0f;
        }
        return;
    }
    float invD = 1.0f / dir;
    float a = (lo - orig) * invD;
    float b = (hi - orig) * invD;
    tEnter = max(tEnter, min(a, b));
    tExit = min(tExit, max(a, b));
}

float2 sceneOf(float3 q)
{
    return float2(32.0f * (q.x - q.y), (16.0f * (q.x + q.y)) - (40.0f * q.z)) + ambient_frame.xy;
}

float rayStepOf(float relT, float dtBase, float sCap, float relTCap)
{
    if (relT <= 0.0f)
    {
        return 0.0f;
    }
    float _8576;
    if (relT <= relTCap)
    {
        _8576 = log(1.0f + ((0.03599999845027923583984375f * relT) / dtBase)) / 0.03599999845027923583984375f;
    }
    else
    {
        _8576 = sCap + ((relT - relTCap) / 0.20000000298023223876953125f);
    }
    return _8576;
}

float rayRelT(float s, float dtBase, float sCap, float relTCap)
{
    float _8547;
    if (s <= sCap)
    {
        _8547 = (dtBase / 0.03599999845027923583984375f) * (exp(0.03599999845027923583984375f * s) - 1.0f);
    }
    else
    {
        _8547 = relTCap + (0.20000000298023223876953125f * (s - sCap));
    }
    return _8547;
}

float canopyBlockedTexel(int4 data, int slabMask16, bool hasBand1, float canopyClearZ, float qPrevZ, float qZ, float pen, float smoothRoofTop)
{
    bool _1623 = data.w == 0;
    bool _1631;
    if (!_1623)
    {
        _1631 = data.w == 255;
    }
    else
    {
        _1631 = _1623;
    }
    if (_1631)
    {
        return 0.0f;
    }
    bool hasCeil1 = (data.x & 32) != 0;
    bool hasAnyUpper = (data.x & 64) != 0;
    bool _1650 = (!hasCeil1) && (!hasAnyUpper);
    bool _1656;
    if (_1650)
    {
        _1656 = data.w <= 1;
    }
    else
    {
        _1656 = _1650;
    }
    if (_1656)
    {
        return 0.0f;
    }
    float qBase = float(((data.y * 256) + data.z) - 32768) / 256.0f;
    float prevRel = qPrevZ - qBase;
    float curRel = qZ - qBase;
    float topScale = hasBand1 ? 4.0f : 8.0f;
    float _1686;
    if (data.w >= 2)
    {
        float _1691;
        if (smoothRoofTop >= 0.0f)
        {
            _1691 = smoothRoofTop;
        }
        else
        {
            _1691 = float(data.w - 2) / topScale;
        }
        _1686 = _1691;
    }
    else
    {
        _1686 = -1.0f;
    }
    float canopyTop = _1686;
    float botPen = min(pen, 0.14000000059604644775390625f);
    float topPen = min(pen, 0.62000000476837158203125f);
    if (prevRel > ((max(canopyTop, 2.9500000476837158203125f) + 0.3499999940395355224609375f) + (0.64999997615814208984375f * topPen)))
    {
        return 0.0f;
    }
    float occ = 0.0f;
    float clear1 = 1.0f - smoothstep(2.730000019073486328125f, 2.8900001049041748046875f, canopyClearZ);
    if (hasCeil1 && (clear1 > 0.001000000047497451305389404296875f))
    {
        float top1 = max(canopyTop, 3.13000011444091796875f);
        occ = max(occ, (clear1 * smoothstep(2.849999904632568359375f - botPen, 2.849999904632568359375f + botPen, curRel)) * (1.0f - smoothstep(top1 - (0.3499999940395355224609375f * topPen), top1 + (0.64999997615814208984375f * topPen), prevRel)));
    }
    int topUpperStory = 1;
    int upperBits = slabMask16 & 65534;
    if (hasBand1 && (upperBits != 0))
    {
        int _1780;
        if ((upperBits & 65280) != 0)
        {
            _1780 = 16;
        }
        else
        {
            _1780 = ((upperBits & 240) != 0) ? 8 : 4;
        }
        int maxK = _1780;
        for (int k = 2; k <= maxK; k++)
        {
            if ((upperBits & (1 << (k - 1))) == 0)
            {
                continue;
            }
            topUpperStory = k;
            float slabH = float(k) * 2.9500000476837158203125f;
            float clearK = 1.0f - smoothstep(slabH - 0.2199999988079071044921875f, slabH - 0.0599999986588954925537109375f, canopyClearZ);
            if (clearK > 0.001000000047497451305389404296875f)
            {
                float prevH = float(k - 1) * 2.9500000476837158203125f;
                float botK = lerp(prevH - 0.100000001490116119384765625f, slabH - 0.100000001490116119384765625f, smoothstep(prevH - 0.2199999988079071044921875f, prevH - 0.0599999986588954925537109375f, canopyClearZ));
                float topK = max(canopyTop, slabH + 0.180000007152557373046875f);
                occ = max(occ, (clearK * smoothstep(botK - botPen, botK + botPen, curRel)) * (1.0f - smoothstep(topK - (0.3499999940395355224609375f * topPen), topK + (0.64999997615814208984375f * topPen), prevRel)));
            }
        }
    }
    else
    {
        if ((!hasBand1) && hasAnyUpper)
        {
            topUpperStory = 2;
            for (int k_1 = 3; k_1 <= 5; k_1++)
            {
                if ((data.x & (1 << (k_1 - 1))) != 0)
                {
                    topUpperStory = k_1;
                }
            }
            for (int k_2 = 2; k_2 <= topUpperStory; k_2++)
            {
                bool _1912 = k_2 > 2;
                bool _1922;
                if (_1912)
                {
                    _1922 = (data.x & (1 << (k_2 - 1))) == 0;
                }
                else
                {
                    _1922 = _1912;
                }
                if (_1922)
                {
                    continue;
                }
                float slabH_1 = float(k_2) * 2.9500000476837158203125f;
                float clearK_1 = 1.0f - smoothstep(slabH_1 - 0.2199999988079071044921875f, slabH_1 - 0.0599999986588954925537109375f, canopyClearZ);
                if (clearK_1 > 0.001000000047497451305389404296875f)
                {
                    float prevH_1 = float(k_2 - 1) * 2.9500000476837158203125f;
                    float botK_1 = lerp(prevH_1 - 0.100000001490116119384765625f, slabH_1 - 0.100000001490116119384765625f, smoothstep(prevH_1 - 0.2199999988079071044921875f, prevH_1 - 0.0599999986588954925537109375f, canopyClearZ));
                    float topK_1 = max(canopyTop, slabH_1 + 0.180000007152557373046875f);
                    occ = max(occ, (clearK_1 * smoothstep(botK_1 - botPen, botK_1 + botPen, curRel)) * (1.0f - smoothstep(topK_1 - (0.3499999940395355224609375f * topPen), topK_1 + (0.64999997615814208984375f * topPen), prevRel)));
                }
            }
        }
    }
    if (canopyTop >= 2.900000095367431640625f)
    {
        float roofStories = max(floor((canopyTop + 0.0500000007450580596923828125f) / 2.9500000476837158203125f), 1.0f);
        float _2006;
        if (hasCeil1 || hasAnyUpper)
        {
            _2006 = min(roofStories, float(topUpperStory));
        }
        else
        {
            _2006 = roofStories;
        }
        float eaveStories = _2006;
        float eaveBase = eaveStories * 2.9500000476837158203125f;
        float clearE = 1.0f - smoothstep(eaveBase - 0.2199999988079071044921875f, eaveBase - 0.0599999986588954925537109375f, canopyClearZ);
        if (clearE > 0.001000000047497451305389404296875f)
        {
            float topR = max(canopyTop, eaveBase + 0.180000007152557373046875f);
            occ = max(occ, (clearE * smoothstep((eaveBase - 0.14000000059604644775390625f) - botPen, (eaveBase - 0.14000000059604644775390625f) + botPen, curRel)) * (1.0f - smoothstep(topR - (0.3499999940395355224609375f * topPen), topR + (0.64999997615814208984375f * topPen), prevRel)));
        }
    }
    return occ;
}

float canopyOcclusionAt(float2 _point, float canopyClearZ, float qPrevZ, float qZ, float pen)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _2077;
    if (orientation == 1)
    {
        _2077 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _2091;
        if (orientation == 2)
        {
            _2091 = size - _point;
        }
        else
        {
            float2 _2100;
            if (orientation == 3)
            {
                _2100 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _2100 = _point;
            }
            _2091 = _2100;
        }
        _2077 = _2091;
    }
    float2 source = _2077;
    bool _2118 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _2126;
    if (!_2118)
    {
        _2126 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _2126 = _2118;
    }
    if (_2126)
    {
        return 0.0f;
    }
    uint _2133_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _2133_dummy_parameter));
    bool _2140 = mapSize.y >= (mapSize.x * 2);
    bool _2146;
    if (_2140)
    {
        _2146 = mapSize.x > 1;
    }
    else
    {
        _2146 = _2140;
    }
    bool hasBand1 = _2146;
    int2 _2149;
    if (hasBand1)
    {
        _2149 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _2149 = mapSize;
    }
    int2 baseSize = _2149;
    float2 fPos = (source * (float2(baseSize) / max(size, 1.0f.xx))) - 0.5f.xx;
    int2 i0 = int2(floor(fPos));
    float2 f = frac(fPos);
    int2 maxIdx = baseSize - int2(1, 1);
    int2 gi = clamp(i0, int2(0, 0), max((maxIdx - int2(1, 1)), int2(0, 0)));
    float2 gUv = (float2(gi) + 1.0f.xx) / float2(max(mapSize, int2(1, 1)));
    float4 gR = overheadMap.GatherRed(_overheadMap_sampler, gUv);
    float4 gA = overheadMap.GatherAlpha(_overheadMap_sampler, gUv);
    bool _2218 = max(max(gR.x, gR.y), max(gR.z, gR.w)) < 0.123529411852359771728515625f;
    bool _2234;
    if (_2218)
    {
        _2234 = max(max(gA.x, gA.y), max(gA.z, gA.w)) < 0.0058823530562222003936767578125f;
    }
    else
    {
        _2234 = _2218;
    }
    if (_2234)
    {
        return 0.0f;
    }
    int2 p00 = clamp(i0, int2(0, 0), maxIdx);
    int2 p10 = clamp(i0 + int2(1, 0), int2(0, 0), maxIdx);
    int2 p01 = clamp(i0 + int2(0, 1), int2(0, 0), maxIdx);
    int2 p11 = clamp(i0 + int2(1, 1), int2(0, 0), maxIdx);
    int4 c00 = int4((overheadMap.Load(int3(p00, 0)) * 255.0f) + 0.5f.xxxx);
    int4 c10 = int4((overheadMap.Load(int3(p10, 0)) * 255.0f) + 0.5f.xxxx);
    int4 c01 = int4((overheadMap.Load(int3(p01, 0)) * 255.0f) + 0.5f.xxxx);
    int4 c11 = int4((overheadMap.Load(int3(p11, 0)) * 255.0f) + 0.5f.xxxx);
    int rUnion = ((c00.x | c10.x) | c01.x) | c11.x;
    int aMax = max(max(c00.w, c10.w), max(c01.w, c11.w));
    if (((rUnion & 96) == 0) && (aMax <= 1))
    {
        return 0.0f;
    }
    bool _2330 = c00.w != 0;
    bool _2336;
    if (_2330)
    {
        _2336 = c00.w != 255;
    }
    else
    {
        _2336 = _2330;
    }
    bool v00 = _2336;
    bool _2340 = c10.w != 0;
    bool _2346;
    if (_2340)
    {
        _2346 = c10.w != 255;
    }
    else
    {
        _2346 = _2340;
    }
    bool v10 = _2346;
    bool _2350 = c01.w != 0;
    bool _2356;
    if (_2350)
    {
        _2356 = c01.w != 255;
    }
    else
    {
        _2356 = _2350;
    }
    bool v01 = _2356;
    bool _2360 = c11.w != 0;
    bool _2366;
    if (_2360)
    {
        _2366 = c11.w != 255;
    }
    else
    {
        _2366 = _2360;
    }
    bool v11 = _2366;
    if ((((!v00) && (!v10)) && (!v01)) && (!v11))
    {
        return 0.0f;
    }
    float _2383;
    if (v00)
    {
        _2383 = float(((c00.y * 256) + c00.z) - 32768) / 256.0f;
    }
    else
    {
        float _2397;
        if (v10)
        {
            _2397 = float(((c10.y * 256) + c10.z) - 32768) / 256.0f;
        }
        else
        {
            float _2411;
            if (v01)
            {
                _2411 = float(((c01.y * 256) + c01.z) - 32768) / 256.0f;
            }
            else
            {
                _2411 = float(((c11.y * 256) + c11.z) - 32768) / 256.0f;
            }
            _2397 = _2411;
        }
        _2383 = _2397;
    }
    float refBase = _2383;
    if ((qZ - refBase) < 2.5299999713897705078125f)
    {
        return 0.0f;
    }
    float roofOcc = 0.0f;
    if (aMax >= 2)
    {
        float topScale = hasBand1 ? 4.0f : 8.0f;
        if ((qPrevZ - refBase) <= (((float(aMax - 2) / topScale) + 0.60000002384185791015625f) + min(pen, 0.62000000476837158203125f)))
        {
            float2 um = 1.0f.xx - f;
            float4 wx = float4(((um.x * um.x) * um.x) / 6.0f, (((((3.0f * f.x) * f.x) * f.x) - ((6.0f * f.x) * f.x)) + 4.0f) / 6.0f, (((((((-3.0f) * f.x) * f.x) * f.x) + ((3.0f * f.x) * f.x)) + (3.0f * f.x)) + 1.0f) / 6.0f, ((f.x * f.x) * f.x) / 6.0f);
            float4 wy = float4(((um.y * um.y) * um.y) / 6.0f, (((((3.0f * f.y) * f.y) * f.y) - ((6.0f * f.y) * f.y)) + 4.0f) / 6.0f, (((((((-3.0f) * f.y) * f.y) * f.y) + ((3.0f * f.y) * f.y)) + (3.0f * f.y)) + 1.0f) / 6.0f, ((f.y * f.y) * f.y) / 6.0f);
            float2 invM = 1.0f.xx / float2(max(mapSize, int2(1, 1)));
            int2 gTL = clamp(i0 - int2(1, 1), int2(0, 0), max((maxIdx - int2(1, 1)), int2(0, 0)));
            int2 gTR = clamp(i0 + int2(1, -1), int2(0, 0), max((maxIdx - int2(1, 1)), int2(0, 0)));
            int2 gBL = clamp(i0 + int2(-1, 1), int2(0, 0), max((maxIdx - int2(1, 1)), int2(0, 0)));
            int2 gBR = clamp(i0 + int2(1, 1), int2(0, 0), max((maxIdx - int2(1, 1)), int2(0, 0)));
            float4 qTL = floor((overheadMap.GatherAlpha(_overheadMap_sampler, (float2(gTL) + 1.0f.xx) * invM) * 255.0f) + 0.5f.xxxx);
            float4 qTR = floor((overheadMap.GatherAlpha(_overheadMap_sampler, (float2(gTR) + 1.0f.xx) * invM) * 255.0f) + 0.5f.xxxx);
            float4 qBL = floor((overheadMap.GatherAlpha(_overheadMap_sampler, (float2(gBL) + 1.0f.xx) * invM) * 255.0f) + 0.5f.xxxx);
            float4 qBR = floor((overheadMap.GatherAlpha(_overheadMap_sampler, (float2(gBR) + 1.0f.xx) * invM) * 255.0f) + 0.5f.xxxx);
            float4 vTL = step(1.5f.xxxx, qTL) * step(qTL, 254.5f.xxxx);
            float4 vTR = step(1.5f.xxxx, qTR) * step(qTR, 254.5f.xxxx);
            float4 vBL = step(1.5f.xxxx, qBL) * step(qBL, 254.5f.xxxx);
            float4 vBR = step(1.5f.xxxx, qBR) * step(qBR, 254.5f.xxxx);
            float4 wTL = vTL * float4(wx.x * wy.y, wx.y * wy.y, wx.y * wy.x, wx.x * wy.x);
            float4 wTR = vTR * float4(wx.z * wy.y, wx.w * wy.y, wx.w * wy.x, wx.z * wy.x);
            float4 wBL = vBL * float4(wx.x * wy.w, wx.y * wy.w, wx.y * wy.z, wx.x * wy.z);
            float4 wBR = vBR * float4(wx.z * wy.w, wx.w * wy.w, wx.w * wy.z, wx.z * wy.z);
            float roofW = ((dot(wTL, 1.0f.xxxx) + dot(wTR, 1.0f.xxxx)) + dot(wBL, 1.0f.xxxx)) + dot(wBR, 1.0f.xxxx);
            if (roofW > 9.9999997473787516355514526367188e-05f)
            {
                float sumTop = (((dot(wTL, qTL - 2.0f.xxxx) + dot(wTR, qTR - 2.0f.xxxx)) + dot(wBL, qBL - 2.0f.xxxx)) + dot(wBR, qBR - 2.0f.xxxx)) / topScale;
                float smoothRoofTop = sumTop / roofW;
                bool _2864 = c00.w >= 2;
                bool _2870;
                if (_2864)
                {
                    _2870 = c00.w != 255;
                }
                else
                {
                    _2870 = _2864;
                }
                int4 _2871;
                if (_2870)
                {
                    _2871 = c00;
                }
                else
                {
                    bool _2878 = c10.w >= 2;
                    bool _2884;
                    if (_2878)
                    {
                        _2884 = c10.w != 255;
                    }
                    else
                    {
                        _2884 = _2878;
                    }
                    int4 _2885;
                    if (_2884)
                    {
                        _2885 = c10;
                    }
                    else
                    {
                        bool _2892 = c01.w >= 2;
                        bool _2898;
                        if (_2892)
                        {
                            _2898 = c01.w != 255;
                        }
                        else
                        {
                            _2898 = _2892;
                        }
                        bool4 _2902 = _2898.xxxx;
                        _2885 = int4(_2902.x ? c01.x : c11.x, _2902.y ? c01.y : c11.y, _2902.z ? c01.z : c11.z, _2902.w ? c01.w : c11.w);
                    }
                    _2871 = _2885;
                }
                int4 cRef = _2871;
                int4 param = cRef;
                int param_1 = 0;
                bool param_2 = hasBand1;
                float param_3 = canopyClearZ;
                float param_4 = qPrevZ;
                float param_5 = qZ;
                float param_6 = pen;
                float param_7 = smoothRoofTop;
                roofOcc = clamp(roofW, 0.0f, 1.0f) * canopyBlockedTexel(param, param_1, param_2, param_3, param_4, param_5, param_6, param_7);
            }
        }
    }
    if ((rUnion & 96) == 0)
    {
        return roofOcc;
    }
    int s00 = 0;
    int s10 = 0;
    int s01 = 0;
    int s11 = 0;
    bool _2942;
    if (hasBand1)
    {
        _2942 = (rUnion & 64) != 0;
    }
    else
    {
        _2942 = hasBand1;
    }
    if (_2942)
    {
        int2 bOff = int2(0, baseSize.y);
        if ((c00.x & 64) != 0)
        {
            int4 d = int4((overheadMap.Load(int3(p00 + bOff, 0)) * 255.0f) + 0.5f.xxxx);
            s00 = d.z | (d.w << 8);
        }
        if ((c10.x & 64) != 0)
        {
            int4 d_1 = int4((overheadMap.Load(int3(p10 + bOff, 0)) * 255.0f) + 0.5f.xxxx);
            s10 = d_1.z | (d_1.w << 8);
        }
        if ((c01.x & 64) != 0)
        {
            int4 d_2 = int4((overheadMap.Load(int3(p01 + bOff, 0)) * 255.0f) + 0.5f.xxxx);
            s01 = d_2.z | (d_2.w << 8);
        }
        if ((c11.x & 64) != 0)
        {
            int4 d_3 = int4((overheadMap.Load(int3(p11 + bOff, 0)) * 255.0f) + 0.5f.xxxx);
            s11 = d_3.z | (d_3.w << 8);
        }
    }
    float _3046;
    if ((c00.x & 96) != 0)
    {
        int4 param_8 = int4(c00.xyz, 1);
        int param_9 = s00;
        bool param_10 = hasBand1;
        float param_11 = canopyClearZ;
        float param_12 = qPrevZ;
        float param_13 = qZ;
        float param_14 = pen;
        float param_15 = -1.0f;
        _3046 = canopyBlockedTexel(param_8, param_9, param_10, param_11, param_12, param_13, param_14, param_15);
    }
    else
    {
        _3046 = 0.0f;
    }
    float b00 = _3046;
    float _3078;
    if ((c10.x & 96) != 0)
    {
        int4 param_16 = int4(c10.xyz, 1);
        int param_17 = s10;
        bool param_18 = hasBand1;
        float param_19 = canopyClearZ;
        float param_20 = qPrevZ;
        float param_21 = qZ;
        float param_22 = pen;
        float param_23 = -1.0f;
        _3078 = canopyBlockedTexel(param_16, param_17, param_18, param_19, param_20, param_21, param_22, param_23);
    }
    else
    {
        _3078 = 0.0f;
    }
    float b10 = _3078;
    float _3109;
    if ((c01.x & 96) != 0)
    {
        int4 param_24 = int4(c01.xyz, 1);
        int param_25 = s01;
        bool param_26 = hasBand1;
        float param_27 = canopyClearZ;
        float param_28 = qPrevZ;
        float param_29 = qZ;
        float param_30 = pen;
        float param_31 = -1.0f;
        _3109 = canopyBlockedTexel(param_24, param_25, param_26, param_27, param_28, param_29, param_30, param_31);
    }
    else
    {
        _3109 = 0.0f;
    }
    float b01 = _3109;
    float _3140;
    if ((c11.x & 96) != 0)
    {
        int4 param_32 = int4(c11.xyz, 1);
        int param_33 = s11;
        bool param_34 = hasBand1;
        float param_35 = canopyClearZ;
        float param_36 = qPrevZ;
        float param_37 = qZ;
        float param_38 = pen;
        float param_39 = -1.0f;
        _3140 = canopyBlockedTexel(param_32, param_33, param_34, param_35, param_36, param_37, param_38, param_39);
    }
    else
    {
        _3140 = 0.0f;
    }
    float b11 = _3140;
    return max(roofOcc, lerp(lerp(b00, b10, f.x), lerp(b01, b11, f.x), f.y));
}

bool voxelColumnOverlap(float2 xy, float qMinZ, float qMaxZ, int vAoSize, int vAoYBase, float2 lotSz)
{
    bool _7974 = xy.x < (-0.449999988079071044921875f);
    bool _7981;
    if (!_7974)
    {
        _7981 = xy.y < (-0.449999988079071044921875f);
    }
    else
    {
        _7981 = _7974;
    }
    bool _7991;
    if (!_7981)
    {
        _7991 = xy.x > (lotSz.x + 0.449999988079071044921875f);
    }
    else
    {
        _7991 = _7981;
    }
    bool _8001;
    if (!_7991)
    {
        _8001 = xy.y > (lotSz.y + 0.449999988079071044921875f);
    }
    else
    {
        _8001 = _7991;
    }
    if (_8001)
    {
        return false;
    }
    int2 cg = clamp(int2(floor(xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
    int y = vAoYBase + cg.y;
    int allMaxB = int((voxelMap.Load(int3(int2(cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _8032 = allMaxB == 0;
    bool _8045;
    if (!_8032)
    {
        _8045 = qMinZ > ((float(allMaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _8045 = _8032;
    }
    if (_8045)
    {
        return false;
    }
    int allMinB = int((voxelMap.Load(int3(int2(vAoSize + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _8064 = allMinB > 0;
    bool _8075;
    if (_8064)
    {
        _8075 = qMaxZ < ((float(allMinB - 1) * 0.125f) - 4.38000011444091796875f);
    }
    else
    {
        _8075 = _8064;
    }
    if (_8075)
    {
        return false;
    }
    int s1MaxB = int((voxelMap.Load(int3(int2((2 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _8095 = s1MaxB == 0;
    bool _8106;
    if (!_8095)
    {
        _8106 = qMinZ > ((float(s1MaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _8106 = _8095;
    }
    if (_8106)
    {
        int upMinB = int((voxelMap.Load(int3(int2((3 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
        bool _8125 = upMinB == 0;
        bool _8136;
        if (!_8125)
        {
            _8136 = qMaxZ < ((float(upMinB - 1) * 0.125f) - 4.38000011444091796875f);
        }
        else
        {
            _8136 = _8125;
        }
        if (_8136)
        {
            return false;
        }
    }
    return true;
}

bool nearWindow(int2 at, float2 u, int row, int2 size, int bandH, int stories)
{
    int2 param = at;
    int param_1 = 4;
    int param_2 = row;
    int2 param_3 = size;
    int param_4 = bandH;
    int param_5 = stories;
    int here = maskCatFast(param, param_1, param_2, param_3, param_4, param_5);
    bool _918 = u.x < 0.2199999988079071044921875f;
    bool _924;
    if (_918)
    {
        _924 = (here & 64) != 0;
    }
    else
    {
        _924 = _918;
    }
    if (_924)
    {
        return true;
    }
    bool _931 = u.y < 0.2199999988079071044921875f;
    bool _937;
    if (_931)
    {
        _937 = (here & 128) != 0;
    }
    else
    {
        _937 = _931;
    }
    if (_937)
    {
        return true;
    }
    bool _944 = u.x > 0.7799999713897705078125f;
    bool _963;
    if (_944)
    {
        int2 param_6 = at + int2(1, 0);
        int param_7 = 4;
        int param_8 = row;
        int2 param_9 = size;
        int param_10 = bandH;
        int param_11 = stories;
        _963 = (maskCatFast(param_6, param_7, param_8, param_9, param_10, param_11) & 64) != 0;
    }
    else
    {
        _963 = _944;
    }
    if (_963)
    {
        return true;
    }
    bool _969 = u.y > 0.7799999713897705078125f;
    bool _988;
    if (_969)
    {
        int2 param_12 = at + int2(0, 1);
        int param_13 = 4;
        int param_14 = row;
        int2 param_15 = size;
        int param_16 = bandH;
        int param_17 = stories;
        _988 = (maskCatFast(param_12, param_13, param_14, param_15, param_16, param_17) & 128) != 0;
    }
    else
    {
        _988 = _969;
    }
    if (_988)
    {
        return true;
    }
    bool _998 = abs(u.x - u.y) >= 0.2199999988079071044921875f;
    bool _1009;
    if (_998)
    {
        _1009 = abs((u.x + u.y) - 1.0f) >= 0.2199999988079071044921875f;
    }
    else
    {
        _1009 = _998;
    }
    if (_1009)
    {
        return false;
    }
    int2 param_18 = at;
    int param_19 = 0;
    int param_20 = row;
    int2 param_21 = size;
    int param_22 = bandH;
    int param_23 = stories;
    return (maskCatFast(param_18, param_19, param_20, param_21, param_22, param_23) & 1) != 0;
}

float sampleHullIntervalSlice(float2 op, float kMin, float kMax, float pad, float kTop, int yOffset, int2 sliceMax, float2 invVSize)
{
    float2 p = op - 0.5f.xx;
    int2 i0 = int2(floor(p));
    int2 gi = clamp(i0, int2(0, 0), max((sliceMax - int2(1, 1)), int2(0, 0)));
    float2 gUv = (float2(gi) + float2(1.0f, float(yOffset) + 1.0f)) * invVSize;
    float4 gR = voxelMap.GatherRed(_voxelMap_sampler, gUv) * 255.0f;
    float maxR = max(max(gR.x, gR.y), max(gR.z, gR.w));
    bool _7273 = maxR < 0.5f;
    bool _7284;
    if (!_7273)
    {
        _7284 = (maxR - 14.8999996185302734375f) < (kMin - pad);
    }
    else
    {
        _7284 = _7273;
    }
    if (_7284)
    {
        return 0.0f;
    }
    float4 gB = voxelMap.GatherBlue(_voxelMap_sampler, gUv) * 255.0f;
    bool _7297 = gR.x > 0.5f;
    bool _7307;
    if (_7297)
    {
        _7307 = (gR.x - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7307 = _7297;
    }
    bool _7318;
    if (_7307)
    {
        _7318 = (gB.x - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7318 = _7307;
    }
    bool _7321 = gR.y > 0.5f;
    bool _7331;
    if (_7321)
    {
        _7331 = (gR.y - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7331 = _7321;
    }
    bool _7341;
    if (_7331)
    {
        _7341 = (gB.y - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7341 = _7331;
    }
    bool _7344 = gR.z > 0.5f;
    bool _7354;
    if (_7344)
    {
        _7354 = (gR.z - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7354 = _7344;
    }
    bool _7364;
    if (_7354)
    {
        _7364 = (gB.z - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7364 = _7354;
    }
    bool _7367 = gR.w > 0.5f;
    bool _7377;
    if (_7367)
    {
        _7377 = (gR.w - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7377 = _7367;
    }
    bool _7387;
    if (_7377)
    {
        _7387 = (gB.w - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7387 = _7377;
    }
    bool4 cand = bool4(_7318, _7341, _7364, _7387);
    if (!any(cand))
    {
        return 0.0f;
    }
    float2 f = clamp(p - float2(i0), 0.0f.xx, 1.0f.xx);
    if (all(bool2(gi.x == i0.x, gi.y == i0.y)))
    {
        float4 gG = voxelMap.GatherGreen(_voxelMap_sampler, gUv) * 255.0f;
        float4 gA = voxelMap.GatherAlpha(_voxelMap_sampler, gUv) * 255.0f;
        float4 fCode = (floor(gR + 0.5f.xxxx) * 256.0f) + floor(gG + 0.5f.xxxx);
        float4 bCode = (floor(gB + 0.5f.xxxx) * 256.0f) + floor(gA + 0.5f.xxxx);
        float4 fk = (fCode * 0.00390625f) - 16.0f.xxxx;
        float4 bk = (bCode * 0.00390625f) - 16.0f.xxxx;
        float4 nz = step(0.5f.xxxx, fCode);
        float4 vv = (nz * smoothstep((-pad).xxxx, kTop.xxxx, fk - kMin.xxxx)) * smoothstep((-pad).xxxx, kTop.xxxx, kMax.xxxx - bk);
        return lerp(lerp(vv.w, vv.z, f.x), lerp(vv.x, vv.y, f.x), f.y);
    }
    int2 c00 = clamp(i0, int2(0, 0), sliceMax);
    int2 c10 = clamp(i0 + int2(1, 0), int2(0, 0), sliceMax);
    int2 c01 = clamp(i0 + int2(0, 1), int2(0, 0), sliceMax);
    int2 c11 = clamp(i0 + int2(1, 1), int2(0, 0), sliceMax);
    int4 r00 = int4((voxelMap.Load(int3(int2(c00.x, c00.y + yOffset), 0)) * 255.0f) + 0.5f.xxxx);
    int4 r10 = int4((voxelMap.Load(int3(int2(c10.x, c10.y + yOffset), 0)) * 255.0f) + 0.5f.xxxx);
    int4 r01 = int4((voxelMap.Load(int3(int2(c01.x, c01.y + yOffset), 0)) * 255.0f) + 0.5f.xxxx);
    int4 r11 = int4((voxelMap.Load(int3(int2(c11.x, c11.y + yOffset), 0)) * 255.0f) + 0.5f.xxxx);
    int f00 = (r00.x * 256) + r00.y;
    int f10 = (r10.x * 256) + r10.y;
    int f01 = (r01.x * 256) + r01.y;
    int f11 = (r11.x * 256) + r11.y;
    if ((((f00 | f10) | f01) | f11) == 0)
    {
        return 0.0f;
    }
    float _7619;
    if (f00 == 0)
    {
        _7619 = 0.0f;
    }
    else
    {
        _7619 = smoothstep(-pad, kTop, ((float(f00) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _7619;
    float _7653;
    if (f10 == 0)
    {
        _7653 = 0.0f;
    }
    else
    {
        _7653 = smoothstep(-pad, kTop, ((float(f10) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _7653;
    float _7687;
    if (f01 == 0)
    {
        _7687 = 0.0f;
    }
    else
    {
        _7687 = smoothstep(-pad, kTop, ((float(f01) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _7687;
    float _7721;
    if (f11 == 0)
    {
        _7721 = 0.0f;
    }
    else
    {
        _7721 = smoothstep(-pad, kTop, ((float(f11) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _7721;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float evalHullInterval3D(float3 qSub, float3 halfStepQ, float pad, float kTop, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float2 invVSize)
{
    float2 op0 = float2(((qSub.x - qSub.y) + lotSz.x) * 16.0f, (((qSub.x + qSub.y) * 8.0f) - (qSub.z * 20.0f)) + topMarginHalf);
    bool _7792 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _7802;
    if (!_7792)
    {
        _7802 = op0.x >= float(oSize.x);
    }
    else
    {
        _7802 = _7792;
    }
    bool _7811;
    if (!_7802)
    {
        _7811 = op0.y >= float(halfH);
    }
    else
    {
        _7811 = _7802;
    }
    if (_7811)
    {
        return 0.0f;
    }
    float k0Mid = (qSub.x + qSub.y) + (0.800000011920928955078125f * qSub.z);
    float dk0 = abs((halfStepQ.x + halfStepQ.y) + (0.800000011920928955078125f * halfStepQ.z));
    float2 param = op0;
    float param_1 = k0Mid - dk0;
    float param_2 = k0Mid + dk0;
    float param_3 = pad;
    float param_4 = kTop;
    int param_5 = 0;
    int2 param_6 = sliceMax;
    float2 param_7 = invVSize;
    float in0 = sampleHullIntervalSlice(param, param_1, param_2, param_3, param_4, param_5, param_6, param_7);
    if (in0 <= 0.004999999888241291046142578125f)
    {
        return 0.0f;
    }
    float3 qB = float3(lotSz.y - qSub.y, qSub.x, qSub.z);
    float2 op1 = float2(((qB.x - qB.y) + lotSz.x) * 16.0f, (((qB.x + qB.y) * 8.0f) - (qB.z * 20.0f)) + topMarginHalf);
    bool _7899 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _7909;
    if (!_7899)
    {
        _7909 = op1.x >= float(oSize.x);
    }
    else
    {
        _7909 = _7899;
    }
    bool _7918;
    if (!_7909)
    {
        _7918 = op1.y >= float(halfH);
    }
    else
    {
        _7918 = _7909;
    }
    if (_7918)
    {
        return 0.0f;
    }
    float k1Mid = (qB.x + qB.y) + (0.800000011920928955078125f * qB.z);
    float dk1 = abs(((-halfStepQ.y) + halfStepQ.x) + (0.800000011920928955078125f * halfStepQ.z));
    float2 param_8 = op1;
    float param_9 = k1Mid - dk1;
    float param_10 = k1Mid + dk1;
    float param_11 = pad;
    float param_12 = kTop;
    int param_13 = halfH;
    int2 param_14 = sliceMax;
    float2 param_15 = invVSize;
    float in1 = sampleHullIntervalSlice(param_8, param_9, param_10, param_11, param_12, param_13, param_14, param_15);
    return min(in0, in1);
}

void stepHullCone4(float3 qMid, float3 dQ, float3 coneU, float3 coneV, float rTiles, float pad, float kTop, float distFade, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float2 invVSize, inout float4 laneLit)
{
    float marginPx = (rTiles * 24.0f) + 3.0f;
    float2 op0Mid = float2(((qMid.x - qMid.y) + lotSz.x) * 16.0f, (((qMid.x + qMid.y) * 8.0f) - (qMid.z * 20.0f)) + topMarginHalf);
    float2 _8173 = (-marginPx).xx;
    bool _8175 = any(bool2(op0Mid.x < _8173.x, op0Mid.y < _8173.y));
    bool _8187;
    if (!_8175)
    {
        _8187 = op0Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _8187 = _8175;
    }
    bool _8198;
    if (!_8187)
    {
        _8198 = op0Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _8198 = _8187;
    }
    if (_8198)
    {
        return;
    }
    float3 qBMid = float3(lotSz.y - qMid.y, qMid.x, qMid.z);
    float2 op1Mid = float2(((qBMid.x - qBMid.y) + lotSz.x) * 16.0f, (((qBMid.x + qBMid.y) * 8.0f) - (qBMid.z * 20.0f)) + topMarginHalf);
    float2 _8239 = (-marginPx).xx;
    bool _8241 = any(bool2(op1Mid.x < _8239.x, op1Mid.y < _8239.y));
    bool _8253;
    if (!_8241)
    {
        _8253 = op1Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _8253 = _8241;
    }
    bool _8264;
    if (!_8253)
    {
        _8264 = op1Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _8264 = _8253;
    }
    if (_8264)
    {
        return;
    }
    float3 halfStepQ = dQ * 0.5f;
    if (rTiles <= 0.02199999988079071044921875f)
    {
        if (max(max(laneLit.x, laneLit.y), max(laneLit.z, laneLit.w)) > 0.006000000052154064178466796875f)
        {
            float3 param = qMid;
            float3 param_1 = halfStepQ;
            float param_2 = pad;
            float param_3 = kTop;
            int2 param_4 = oSize;
            int param_5 = halfH;
            float param_6 = topMarginHalf;
            int2 param_7 = sliceMax;
            float2 param_8 = lotSz;
            float2 param_9 = invVSize;
            float occC = evalHullInterval3D(param, param_1, param_2, param_3, param_4, param_5, param_6, param_7, param_8, param_9) * distFade;
            laneLit = min(laneLit, (1.0f - occC).xxxx);
        }
        return;
    }
    float3 uScaled = coneU * rTiles;
    float3 vScaled = coneV * rTiles;
    float3 off0 = (uScaled * 0.1599999964237213134765625f) + (vScaled * 0.36000001430511474609375f);
    float3 off1 = ((-uScaled) * 0.579999983310699462890625f) + (vScaled * 0.300000011920928955078125f);
    float3 off2 = ((-uScaled) * 0.439999997615814208984375f) - (vScaled * 0.680000007152557373046875f);
    float3 off3 = (uScaled * 0.86000001430511474609375f) + (vScaled * 0.0199999995529651641845703125f);
    if (laneLit.x > 0.006000000052154064178466796875f)
    {
        float3 param_10 = qMid + off0;
        float3 param_11 = halfStepQ;
        float param_12 = pad;
        float param_13 = kTop;
        int2 param_14 = oSize;
        int param_15 = halfH;
        float param_16 = topMarginHalf;
        int2 param_17 = sliceMax;
        float2 param_18 = lotSz;
        float2 param_19 = invVSize;
        float occ0 = evalHullInterval3D(param_10, param_11, param_12, param_13, param_14, param_15, param_16, param_17, param_18, param_19) * distFade;
        laneLit.x = min(laneLit.x, 1.0f - occ0);
    }
    if (laneLit.y > 0.006000000052154064178466796875f)
    {
        float3 param_20 = qMid + off1;
        float3 param_21 = halfStepQ;
        float param_22 = pad;
        float param_23 = kTop;
        int2 param_24 = oSize;
        int param_25 = halfH;
        float param_26 = topMarginHalf;
        int2 param_27 = sliceMax;
        float2 param_28 = lotSz;
        float2 param_29 = invVSize;
        float occ1 = evalHullInterval3D(param_20, param_21, param_22, param_23, param_24, param_25, param_26, param_27, param_28, param_29) * distFade;
        laneLit.y = min(laneLit.y, 1.0f - occ1);
    }
    if (laneLit.z > 0.006000000052154064178466796875f)
    {
        float3 param_30 = qMid + off2;
        float3 param_31 = halfStepQ;
        float param_32 = pad;
        float param_33 = kTop;
        int2 param_34 = oSize;
        int param_35 = halfH;
        float param_36 = topMarginHalf;
        int2 param_37 = sliceMax;
        float2 param_38 = lotSz;
        float2 param_39 = invVSize;
        float occ2 = evalHullInterval3D(param_30, param_31, param_32, param_33, param_34, param_35, param_36, param_37, param_38, param_39) * distFade;
        laneLit.z = min(laneLit.z, 1.0f - occ2);
    }
    if (laneLit.w > 0.006000000052154064178466796875f)
    {
        float3 param_40 = qMid + off3;
        float3 param_41 = halfStepQ;
        float param_42 = pad;
        float param_43 = kTop;
        int2 param_44 = oSize;
        int param_45 = halfH;
        float param_46 = topMarginHalf;
        int2 param_47 = sliceMax;
        float2 param_48 = lotSz;
        float2 param_49 = invVSize;
        float occ3 = evalHullInterval3D(param_40, param_41, param_42, param_43, param_44, param_45, param_46, param_47, param_48, param_49) * distFade;
        laneLit.w = min(laneLit.w, 1.0f - occ3);
    }
}

float sceneryShellOcc(float2 sp, float2 scSize, float key, float shellDepth, float frontSoft)
{
    bool _6750 = any(bool2(sp.x < 1.0f.xx.x, sp.y < 1.0f.xx.y));
    bool _6760;
    if (!_6750)
    {
        float2 _6757 = scSize - 1.0f.xx;
        _6760 = any(bool2(sp.x >= _6757.x, sp.y >= _6757.y));
    }
    else
    {
        _6760 = _6750;
    }
    if (_6760)
    {
        return 0.0f;
    }
    float4 wFront = sceneryDepthMap.GatherRed(_sceneryDepthMap_sampler, sp / scSize);
    if (min(min(wFront.x, wFront.y), min(wFront.z, wFront.w)) >= 0.99989998340606689453125f)
    {
        return 0.0f;
    }
    float2 f = frac(sp - 0.5f.xx);
    float backSoft = max(0.180000007152557373046875f, 0.449999988079071044921875f * shellDepth);
    float4 vFront = step(wFront, 0.99989998340606689453125f.xxxx);
    float4 bFront = ((0.62000000476837158203125f.xxxx - wFront) / 0.0030000000260770320892333984375f.xxxx) - key.xxxx;
    float4 shl = (vFront * clamp((bFront + (0.550000011920928955078125f * frontSoft).xxxx) / frontSoft.xxxx, 0.0f.xxxx, 1.0f.xxxx)) * clamp((shellDepth.xxxx - bFront) / backSoft.xxxx, 0.0f.xxxx, 1.0f.xxxx);
    return lerp(lerp(shl.w, shl.z, f.x), lerp(shl.x, shl.y, f.x), f.y);
}

void stepSceneryCone4(float3 qMid, float3 dQ, float3 rotU, float3 rotV, float rTiles, float shellDepth, float frontSoft, float distFade, float2 scSize, inout float4 laneLit)
{
    float scScale = ambient_sceneryShadowView.z;
    float3 param = qMid;
    float2 spMid = ambient_sceneryShadowView.xy + (sceneOf(param) * scScale);
    float marginPx = (((rTiles * 42.0f) + 3.0f) * scScale) + 2.0f;
    float2 _6877 = (-marginPx).xx;
    bool _6879 = any(bool2(spMid.x < _6877.x, spMid.y < _6877.y));
    bool _6890;
    if (!_6879)
    {
        float2 _6887 = scSize + marginPx.xx;
        _6890 = any(bool2(spMid.x >= _6887.x, spMid.y >= _6887.y));
    }
    else
    {
        _6890 = _6879;
    }
    if (_6890)
    {
        return;
    }
    float kMid = (qMid.x + qMid.y) + (0.800000011920928955078125f * qMid.z);
    float dkHalf = 0.5f * abs((dQ.x + dQ.y) + (0.800000011920928955078125f * dQ.z));
    float effFront = frontSoft + dkHalf;
    float effShell = shellDepth + dkHalf;
    if (rTiles <= 0.02199999988079071044921875f)
    {
        if (max(max(laneLit.x, laneLit.y), max(laneLit.z, laneLit.w)) > 0.006000000052154064178466796875f)
        {
            float2 param_1 = spMid;
            float2 param_2 = scSize;
            float param_3 = kMid;
            float param_4 = effShell;
            float param_5 = effFront;
            float occC = sceneryShellOcc(param_1, param_2, param_3, param_4, param_5) * distFade;
            laneLit = min(laneLit, (1.0f - occC).xxxx);
        }
        return;
    }
    float3 uScaled = rotU * rTiles;
    float3 vScaled = rotV * rTiles;
    float3 off0 = (uScaled * 0.1599999964237213134765625f) + (vScaled * 0.36000001430511474609375f);
    float3 off1 = ((-uScaled) * 0.579999983310699462890625f) + (vScaled * 0.300000011920928955078125f);
    float3 off2 = ((-uScaled) * 0.439999997615814208984375f) - (vScaled * 0.680000007152557373046875f);
    float3 off3 = (uScaled * 0.86000001430511474609375f) + (vScaled * 0.0199999995529651641845703125f);
    if (laneLit.x > 0.006000000052154064178466796875f)
    {
        float2 sp0 = spMid + (float2(32.0f * (off0.x - off0.y), (16.0f * (off0.x + off0.y)) - (40.0f * off0.z)) * scScale);
        float2 param_6 = sp0;
        float2 param_7 = scSize;
        float param_8 = ((kMid + off0.x) + off0.y) + (0.800000011920928955078125f * off0.z);
        float param_9 = effShell;
        float param_10 = effFront;
        float occ0 = sceneryShellOcc(param_6, param_7, param_8, param_9, param_10) * distFade;
        laneLit.x = min(laneLit.x, 1.0f - occ0);
    }
    if (laneLit.y > 0.006000000052154064178466796875f)
    {
        float2 sp1 = spMid + (float2(32.0f * (off1.x - off1.y), (16.0f * (off1.x + off1.y)) - (40.0f * off1.z)) * scScale);
        float2 param_11 = sp1;
        float2 param_12 = scSize;
        float param_13 = ((kMid + off1.x) + off1.y) + (0.800000011920928955078125f * off1.z);
        float param_14 = effShell;
        float param_15 = effFront;
        float occ1 = sceneryShellOcc(param_11, param_12, param_13, param_14, param_15) * distFade;
        laneLit.y = min(laneLit.y, 1.0f - occ1);
    }
    if (laneLit.z > 0.006000000052154064178466796875f)
    {
        float2 sp2 = spMid + (float2(32.0f * (off2.x - off2.y), (16.0f * (off2.x + off2.y)) - (40.0f * off2.z)) * scScale);
        float2 param_16 = sp2;
        float2 param_17 = scSize;
        float param_18 = ((kMid + off2.x) + off2.y) + (0.800000011920928955078125f * off2.z);
        float param_19 = effShell;
        float param_20 = effFront;
        float occ2 = sceneryShellOcc(param_16, param_17, param_18, param_19, param_20) * distFade;
        laneLit.z = min(laneLit.z, 1.0f - occ2);
    }
    if (laneLit.w > 0.006000000052154064178466796875f)
    {
        float2 sp3 = spMid + (float2(32.0f * (off3.x - off3.y), (16.0f * (off3.x + off3.y)) - (40.0f * off3.z)) * scScale);
        float2 param_21 = sp3;
        float2 param_22 = scSize;
        float param_23 = ((kMid + off3.x) + off3.y) + (0.800000011920928955078125f * off3.z);
        float param_24 = effShell;
        float param_25 = effFront;
        float occ3 = sceneryShellOcc(param_21, param_22, param_23, param_24, param_25) * distFade;
        laneLit.w = min(laneLit.w, 1.0f - occ3);
    }
}

float dynamicSimOccInterval(float2 wp, float2 wSize, float kMin, float kMax, float pad)
{
    bool _6412 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _6422;
    if (!_6412)
    {
        float2 _6419 = wSize - 0.5f.xx;
        _6422 = any(bool2(wp.x >= _6419.x, wp.y >= _6419.y));
    }
    else
    {
        _6422 = _6412;
    }
    if (_6422)
    {
        return 0.0f;
    }
    float2 uv = wp / wSize;
    float4 wFront = worldDepthMap.GatherRed(_worldDepthMap_sampler, uv);
    if (min(min(wFront.x, wFront.y), min(wFront.z, wFront.w)) >= 0.99989998340606689453125f)
    {
        return 0.0f;
    }
    float4 wBack = worldBackDepthMap.GatherRed(_worldBackDepthMap_sampler, uv);
    float4 valid = step(wFront, 0.99989998340606689453125f.xxxx) * step(9.9999997473787516355514526367188e-05f.xxxx, wBack);
    float4 fKey = (0.62000000476837158203125f.xxxx - wFront) / 0.0030000000260770320892333984375f.xxxx;
    float4 bKey = (0.62000000476837158203125f.xxxx - wBack) / 0.0030000000260770320892333984375f.xxxx;
    float4 inSim = (valid * smoothstep((-pad).xxxx, 0.0500000007450580596923828125f.xxxx, fKey - kMin.xxxx)) * smoothstep((-pad).xxxx, 0.0500000007450580596923828125f.xxxx, kMax.xxxx - bKey);
    float2 f = frac(wp - 0.5f.xx);
    return lerp(lerp(inSim.w, inSim.z, f.x), lerp(inSim.x, inSim.y, f.x), f.y);
}

void stepSimCone2(float3 qMid, float3 dQ, float pad, float rPx, float2 simOffUnit, float distFade, float2 wSize, inout float2 simLaneLit)
{
    if (ambient_shadowView.w <= 0.5f)
    {
        return;
    }
    float2 sceneMid = float2(32.0f * (qMid.x - qMid.y), (16.0f * (qMid.x + qMid.y)) - (40.0f * qMid.z)) + ambient_frame.xy;
    float2 wpMid = ambient_shadowView.xy + (sceneMid * ambient_shadowView.z);
    float rBound = (0.64999997615814208984375f * rPx) + 2.0f;
    bool _6571 = wpMid.x < (ambient_dynShadowBounds.x - rBound);
    bool _6582;
    if (!_6571)
    {
        _6582 = wpMid.y < (ambient_dynShadowBounds.y - rBound);
    }
    else
    {
        _6582 = _6571;
    }
    bool _6593;
    if (!_6582)
    {
        _6593 = wpMid.x > (ambient_dynShadowBounds.z + rBound);
    }
    else
    {
        _6593 = _6582;
    }
    bool _6604;
    if (!_6593)
    {
        _6604 = wpMid.y > (ambient_dynShadowBounds.w + rBound);
    }
    else
    {
        _6604 = _6593;
    }
    if (_6604)
    {
        return;
    }
    bool _6611 = any(bool2(wpMid.x < (-3.0f).xx.x, wpMid.y < (-3.0f).xx.y));
    bool _6621;
    if (!_6611)
    {
        float2 _6618 = wSize + 3.0f.xx;
        _6621 = any(bool2(wpMid.x >= _6618.x, wpMid.y >= _6618.y));
    }
    else
    {
        _6621 = _6611;
    }
    if (_6621)
    {
        return;
    }
    float kMid = (qMid.x + qMid.y) + (0.800000011920928955078125f * qMid.z);
    float dkHalf = 0.5f * abs((dQ.x + dQ.y) + (0.800000011920928955078125f * dQ.z));
    float kMin = kMid - dkHalf;
    float kMax = kMid + dkHalf;
    if (rPx <= 0.75f)
    {
        if (max(simLaneLit.x, simLaneLit.y) > 0.006000000052154064178466796875f)
        {
            float2 param = wpMid;
            float2 param_1 = wSize;
            float param_2 = kMin;
            float param_3 = kMax;
            float param_4 = pad;
            float occ = dynamicSimOccInterval(param, param_1, param_2, param_3, param_4) * distFade;
            simLaneLit = min(simLaneLit, (1.0f - occ).xx);
        }
        return;
    }
    float2 off = simOffUnit * (0.579999983310699462890625f * rPx);
    if (simLaneLit.x > 0.006000000052154064178466796875f)
    {
        float2 param_5 = wpMid - off;
        float2 param_6 = wSize;
        float param_7 = kMin;
        float param_8 = kMax;
        float param_9 = pad;
        float occ0 = dynamicSimOccInterval(param_5, param_6, param_7, param_8, param_9) * distFade;
        simLaneLit.x = min(simLaneLit.x, 1.0f - occ0);
    }
    if (simLaneLit.y > 0.006000000052154064178466796875f)
    {
        float2 param_10 = wpMid + off;
        float2 param_11 = wSize;
        float param_12 = kMin;
        float param_13 = kMax;
        float param_14 = pad;
        float occ1 = dynamicSimOccInterval(param_10, param_11, param_12, param_13, param_14) * distFade;
        simLaneLit.y = min(simLaneLit.y, 1.0f - occ1);
    }
}

float3 sunMarchFast(float3 here, float3 snowOffset, float start, float canopyClearZ, float selfSimGuard, float scenerySelfGuard, float ignPhase, float ignAngle, int2 vSize, int stories)
{
    bool hasVoxels = vSize.x > 1;
    float2 invVSize = 1.0f.xx / float2(max(vSize, int2(1, 1)));
    uint _8609_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _8609_dummy_parameter)));
    uint _8614_dummy_parameter;
    float2 scSize = float2(int2(spvTextureSize(sceneryDepthMap, uint(0), _8614_dummy_parameter)));
    bool _8619 = ambient_sceneryShadowView.w > 0.5f;
    bool _8625;
    if (_8619)
    {
        _8625 = scSize.x > 1.5f;
    }
    else
    {
        _8625 = _8619;
    }
    bool hasScenery = _8625;
    uint _8629_dummy_parameter;
    bool hasOverhead = int2(spvTextureSize(overheadMap, uint(0), _8629_dummy_parameter)).x > 1;
    int _8634;
    if (hasVoxels)
    {
        int2 param = vSize;
        _8634 = voxelAoRows(param);
    }
    else
    {
        _8634 = 1;
    }
    int vAoRows = _8634;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _8661 = hasVoxels && (vAoSize > 0);
    bool _8670;
    if (_8661)
    {
        _8670 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _8670 = _8661;
    }
    bool hasColBounds = _8670;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 sLotSz = max(ambient_drift.zw, 1.0f.xx);
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _8697;
    if ((orient & 1) == 0)
    {
        _8697 = ambient_drift.zw;
    }
    else
    {
        _8697 = ambient_drift.wz;
    }
    float2 camLotSz = max(_8697, 1.0f.xx);
    uint _8712_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _8712_dummy_parameter));
    int2 param_1 = mSize;
    int mBandH = indoorBandH(param_1);
    float3 sunDir = ambient_sunLot.xyz;
    float2 sunProj = float2(32.0f * (sunDir.x - sunDir.y), (16.0f * (sunDir.x + sunDir.y)) - (40.0f * sunDir.z));
    float projLen = length(sunProj);
    float2 _8745;
    if (projLen > 0.001000000047497451305389404296875f)
    {
        _8745 = sunProj / projLen.xx;
    }
    else
    {
        _8745 = float2(1.0f, 0.0f);
    }
    float2 sunDirPx = _8745;
    float2 sunPerp = float2(-sunDirPx.y, sunDirPx.x);
    float maxCasterH = max(10.5f, (float(stories) * 2.9500000476837158203125f) + 4.599999904632568359375f);
    float maxVoxelH = (float(stories) * 2.9500000476837158203125f) + 3.7999999523162841796875f;
    float maxSimH = (float(stories) * 2.9500000476837158203125f) + 2.400000095367431640625f;
    float minCanopyZ = (ambient_contact.w + 2.9500000476837158203125f) - 0.449999988079071044921875f;
    float maxReach = ambient_sunLot.w + 0.20000000298023223876953125f;
    float maxT = min(maxReach, maxCasterH / max(sunDir.z, 0.14000000059604644775390625f));
    if (maxT <= (start + 0.00999999977648258209228515625f))
    {
        return float3(1.0f, 1.0f, 0.0f);
    }
    float marginLo = (-ambient_frame.w) + (1.0f / max(ambient_frame.z, 1.0f));
    float2 marginHi = (camLotSz + ambient_frame.w.xx) - (1.0f / max(ambient_frame.z, 1.0f)).xx;
    float lotEnter = start;
    float lotExit = maxT;
    float param_2 = here.x;
    float param_3 = sunDir.x;
    float param_4 = marginLo;
    float param_5 = marginHi.x;
    float param_6 = lotEnter;
    float param_7 = lotExit;
    clipAxisSlab(param_2, param_3, param_4, param_5, param_6, param_7);
    lotEnter = param_6;
    lotExit = param_7;
    float param_8 = here.y;
    float param_9 = sunDir.y;
    float param_10 = marginLo;
    float param_11 = marginHi.y;
    float param_12 = lotEnter;
    float param_13 = lotExit;
    clipAxisSlab(param_8, param_9, param_10, param_11, param_12, param_13);
    lotEnter = param_12;
    lotExit = param_13;
    bool hitsLotRegion = lotEnter < (lotExit - 0.00999999977648258209228515625f);
    float2 tVox = float2(1000000.0f, -1000000.0f);
    bool _8876 = hitsLotRegion && hasVoxels;
    bool _8884;
    if (_8876)
    {
        _8884 = ambient_voxShadowBounds.x <= ambient_voxShadowBounds.z;
    }
    else
    {
        _8884 = _8876;
    }
    bool _8893;
    if (_8884)
    {
        _8893 = ambient_casterZBounds.x <= ambient_casterZBounds.y;
    }
    else
    {
        _8893 = _8884;
    }
    if (_8893)
    {
        float ve = lotEnter;
        float vx = min(lotExit, (maxVoxelH + 0.25f) / max(sunDir.z, 9.9999997473787516355514526367188e-05f));
        float param_14 = here.x;
        float param_15 = sunDir.x;
        float param_16 = ambient_voxShadowBounds.x;
        float param_17 = ambient_voxShadowBounds.z;
        float param_18 = ve;
        float param_19 = vx;
        clipAxisSlab(param_14, param_15, param_16, param_17, param_18, param_19);
        ve = param_18;
        vx = param_19;
        float param_20 = here.y;
        float param_21 = sunDir.y;
        float param_22 = ambient_voxShadowBounds.y;
        float param_23 = ambient_voxShadowBounds.w;
        float param_24 = ve;
        float param_25 = vx;
        clipAxisSlab(param_20, param_21, param_22, param_23, param_24, param_25);
        ve = param_24;
        vx = param_25;
        float param_26 = here.z;
        float param_27 = sunDir.z;
        float param_28 = ambient_casterZBounds.x;
        float param_29 = ambient_casterZBounds.y;
        float param_30 = ve;
        float param_31 = vx;
        clipAxisSlab(param_26, param_27, param_28, param_29, param_30, param_31);
        ve = param_30;
        vx = param_31;
        if (ve <= vx)
        {
            tVox = float2(ve, vx);
        }
    }
    float2 tRoof = float2(1000000.0f, -1000000.0f);
    bool _8975 = hitsLotRegion && hasOverhead;
    bool _8984;
    if (_8975)
    {
        _8984 = ambient_roofShadowBounds.x <= ambient_roofShadowBounds.z;
    }
    else
    {
        _8984 = _8975;
    }
    bool _8992;
    if (_8984)
    {
        _8992 = ambient_casterZBounds.z <= ambient_casterZBounds.w;
    }
    else
    {
        _8992 = _8984;
    }
    if (_8992)
    {
        float re = lotEnter;
        float rx = lotExit;
        float param_32 = here.x;
        float param_33 = sunDir.x;
        float param_34 = ambient_roofShadowBounds.x;
        float param_35 = ambient_roofShadowBounds.z;
        float param_36 = re;
        float param_37 = rx;
        clipAxisSlab(param_32, param_33, param_34, param_35, param_36, param_37);
        re = param_36;
        rx = param_37;
        float param_38 = here.y;
        float param_39 = sunDir.y;
        float param_40 = ambient_roofShadowBounds.y;
        float param_41 = ambient_roofShadowBounds.w;
        float param_42 = re;
        float param_43 = rx;
        clipAxisSlab(param_38, param_39, param_40, param_41, param_42, param_43);
        re = param_42;
        rx = param_43;
        float param_44 = here.z;
        float param_45 = sunDir.z;
        float param_46 = max(minCanopyZ, ambient_casterZBounds.z);
        float param_47 = ambient_casterZBounds.w;
        float param_48 = re;
        float param_49 = rx;
        clipAxisSlab(param_44, param_45, param_46, param_47, param_48, param_49);
        re = param_48;
        rx = param_49;
        if (re <= rx)
        {
            tRoof = float2(re, rx);
        }
    }
    float wScale = max(ambient_shadowView.z, 0.5f);
    bool _9077;
    if (hitsLotRegion)
    {
        _9077 = ambient_shadowView.w > 0.5f;
    }
    else
    {
        _9077 = hitsLotRegion;
    }
    bool _9085;
    if (_9077)
    {
        _9085 = ambient_dynShadowBounds.x <= ambient_dynShadowBounds.z;
    }
    else
    {
        _9085 = _9077;
    }
    bool hasAnyDynSims = _9085;
    float2 tSim = float2(1000000.0f, -1000000.0f);
    if (hasAnyDynSims)
    {
        float se = max(lotEnter, selfSimGuard - 0.180000007152557373046875f);
        float sx = min(lotExit, (maxSimH + 0.25f) / max(sunDir.z, 9.9999997473787516355514526367188e-05f));
        float3 param_50 = here;
        float2 wpOrig = ambient_shadowView.xy + (sceneOf(param_50) * ambient_shadowView.z);
        float2 wpDir = sunProj * ambient_shadowView.z;
        float simPad = ((1.60000002384185791015625f * wScale) + (0.25f * length(wpDir))) + 4.0f;
        float param_51 = wpOrig.x;
        float param_52 = wpDir.x;
        float param_53 = ambient_dynShadowBounds.x - simPad;
        float param_54 = ambient_dynShadowBounds.z + simPad;
        float param_55 = se;
        float param_56 = sx;
        clipAxisSlab(param_51, param_52, param_53, param_54, param_55, param_56);
        se = param_55;
        sx = param_56;
        float param_57 = wpOrig.y;
        float param_58 = wpDir.y;
        float param_59 = ambient_dynShadowBounds.y - simPad;
        float param_60 = ambient_dynShadowBounds.w + simPad;
        float param_61 = se;
        float param_62 = sx;
        clipAxisSlab(param_57, param_58, param_59, param_60, param_61, param_62);
        se = param_61;
        sx = param_62;
        if (se <= sx)
        {
            tSim = float2(se, sx);
        }
    }
    float2 tScn = float2(1000000.0f, -1000000.0f);
    float2 tCore = float2(1000000.0f, -1000000.0f);
    if (hasScenery)
    {
        float sce = max(start, scenerySelfGuard);
        float scx = min(maxT, 7.19999980926513671875f / max(sunDir.z, 9.9999997473787516355514526367188e-05f));
        float3 param_63 = here;
        float2 scOrig = ambient_sceneryShadowView.xy + (sceneOf(param_63) * ambient_sceneryShadowView.z);
        float2 scDir = sunProj * ambient_sceneryShadowView.z;
        float scPad = 14.0f;
        float param_64 = scOrig.x;
        float param_65 = scDir.x;
        float param_66 = -scPad;
        float param_67 = scSize.x + scPad;
        float param_68 = sce;
        float param_69 = scx;
        clipAxisSlab(param_64, param_65, param_66, param_67, param_68, param_69);
        sce = param_68;
        scx = param_69;
        float param_70 = scOrig.y;
        float param_71 = scDir.y;
        float param_72 = -scPad;
        float param_73 = scSize.y + scPad;
        float param_74 = sce;
        float param_75 = scx;
        clipAxisSlab(param_70, param_71, param_72, param_73, param_74, param_75);
        sce = param_74;
        scx = param_75;
        if (sce <= scx)
        {
            tScn = float2(sce, scx);
        }
        bool _9271 = camLotSz.x > 4.5f;
        bool _9277;
        if (_9271)
        {
            _9277 = camLotSz.y > 4.5f;
        }
        else
        {
            _9277 = _9271;
        }
        if (_9277)
        {
            float ce = start;
            float cx = maxT;
            float param_76 = here.x;
            float param_77 = sunDir.x;
            float param_78 = 2.2000000476837158203125f;
            float param_79 = camLotSz.x - 2.2000000476837158203125f;
            float param_80 = ce;
            float param_81 = cx;
            clipAxisSlab(param_76, param_77, param_78, param_79, param_80, param_81);
            ce = param_80;
            cx = param_81;
            float param_82 = here.y;
            float param_83 = sunDir.y;
            float param_84 = 2.2000000476837158203125f;
            float param_85 = camLotSz.y - 2.2000000476837158203125f;
            float param_86 = ce;
            float param_87 = cx;
            clipAxisSlab(param_82, param_83, param_84, param_85, param_86, param_87);
            ce = param_86;
            cx = param_87;
            if (ce <= cx)
            {
                tCore = float2(ce, cx);
            }
        }
    }
    float _9335;
    if (tVox.x <= tVox.y)
    {
        _9335 = tVox.x;
    }
    else
    {
        _9335 = 1000000.0f;
    }
    float _9347;
    if (tRoof.x <= tRoof.y)
    {
        _9347 = tRoof.x;
    }
    else
    {
        _9347 = 1000000.0f;
    }
    float _9360;
    if (tSim.x <= tSim.y)
    {
        _9360 = tSim.x;
    }
    else
    {
        _9360 = 1000000.0f;
    }
    float _9372;
    if (tScn.x <= tScn.y)
    {
        _9372 = tScn.x;
    }
    else
    {
        _9372 = 1000000.0f;
    }
    float tEnter = min(min(_9335, _9347), min(_9360, _9372));
    float _9387;
    if (tVox.x <= tVox.y)
    {
        _9387 = tVox.y;
    }
    else
    {
        _9387 = -1000000.0f;
    }
    float _9399;
    if (tRoof.x <= tRoof.y)
    {
        _9399 = tRoof.y;
    }
    else
    {
        _9399 = -1000000.0f;
    }
    float _9412;
    if (tSim.x <= tSim.y)
    {
        _9412 = tSim.y;
    }
    else
    {
        _9412 = -1000000.0f;
    }
    float _9424;
    if (tScn.x <= tScn.y)
    {
        _9424 = tScn.y;
    }
    else
    {
        _9424 = -1000000.0f;
    }
    float tExit = max(max(_9387, _9399), max(_9412, _9424));
    if (tEnter > tExit)
    {
        return float3(1.0f, 1.0f, 0.0f);
    }
    float dtBase = clamp(1.32000005245208740234375f / max(projLen, 20.0f), 0.048000000417232513427734375f, 0.0579999983310699462890625f);
    float sCap = log(0.20000000298023223876953125f / dtBase) / 0.03599999845027923583984375f;
    float relTCap = (0.20000000298023223876953125f - dtBase) / 0.03599999845027923583984375f;
    float param_88 = tEnter - start;
    float param_89 = dtBase;
    float param_90 = sCap;
    float param_91 = relTCap;
    int iStart = max(0, int(floor(rayStepOf(param_88, param_89, param_90, param_91))));
    float param_92 = tExit - start;
    float param_93 = dtBase;
    float param_94 = sCap;
    float param_95 = relTCap;
    int iEnd = min(168, (int(ceil(rayStepOf(param_92, param_93, param_94, param_95))) + 1));
    if (iStart >= iEnd)
    {
        return float3(1.0f, 1.0f, 0.0f);
    }
    float sunChebRate = max(max(abs(sunDir.x), abs(sunDir.y)), 9.9999997473787516355514526367188e-05f);
    float3 sunDir3 = normalize(sunDir);
    bool3 _9514 = (abs(sunDir3.z) < 0.920000016689300537109375f).xxx;
    float3 refAxis = float3(_9514.x ? float3(0.0f, 0.0f, 1.0f).x : float3(1.0f, 0.0f, 0.0f).x, _9514.y ? float3(0.0f, 0.0f, 1.0f).y : float3(1.0f, 0.0f, 0.0f).y, _9514.z ? float3(0.0f, 0.0f, 1.0f).z : float3(1.0f, 0.0f, 0.0f).z);
    float3 baseU = normalize(cross(sunDir3, refAxis));
    float3 baseV = cross(sunDir3, baseU);
    float phi = ignAngle * 6.283185482025146484375f;
    float cPhi = cos(phi);
    float sPhi = sin(phi);
    float3 rotU = (baseU * cPhi) + (baseV * sPhi);
    float3 rotV = ((-baseU) * sPhi) + (baseV * cPhi);
    float2 simOffUnit = normalize((sunPerp * cPhi) + (sunDirPx * (0.3499999940395355224609375f * sPhi)));
    float4 laneLit = 1.0f.xxxx;
    float2 simLaneLit = 1.0f.xx;
    float roofLit = 1.0f;
    float blockerTSum = 0.0f;
    float blockerW = 0.0f;
    int2 prevWinCell = int2(-99999, -99999);
    int cachedBaseCode0 = 0;
    int _10347;
    float _10368;
    float _10517;
    for (int i = iStart; i < iEnd; i++)
    {
        float param_96 = float(i);
        float param_97 = dtBase;
        float param_98 = sCap;
        float param_99 = relTCap;
        float t = start + rayRelT(param_96, param_97, param_98, param_99);
        if (t >= tExit)
        {
            break;
        }
        float param_100 = float(i + 1);
        float param_101 = dtBase;
        float param_102 = sCap;
        float param_103 = relTCap;
        float tNext = min(start + rayRelT(param_100, param_101, param_102, param_103), tExit);
        float stepLen = tNext - t;
        if (stepLen <= 9.9999997473787516355514526367188e-05f)
        {
            break;
        }
        float param_104 = float(i) + ignPhase;
        float param_105 = dtBase;
        float param_106 = sCap;
        float param_107 = relTCap;
        float tMid = min(start + rayRelT(param_104, param_105, param_106, param_107), tExit);
        bool _9647 = tRoof.x <= tRoof.y;
        bool _9654;
        if (_9647)
        {
            _9654 = tNext >= tRoof.x;
        }
        else
        {
            _9654 = _9647;
        }
        bool _9661;
        if (_9654)
        {
            _9661 = t <= tRoof.y;
        }
        else
        {
            _9661 = _9654;
        }
        bool inRoof = _9661;
        bool _9667 = tVox.x <= tVox.y;
        bool _9674;
        if (_9667)
        {
            _9674 = tNext >= tVox.x;
        }
        else
        {
            _9674 = _9667;
        }
        bool _9681;
        if (_9674)
        {
            _9681 = t <= tVox.y;
        }
        else
        {
            _9681 = _9674;
        }
        bool inVox = _9681;
        bool _9687 = tSim.x <= tSim.y;
        bool _9694;
        if (_9687)
        {
            _9694 = tNext >= tSim.x;
        }
        else
        {
            _9694 = _9687;
        }
        bool _9701;
        if (_9694)
        {
            _9701 = t <= tSim.y;
        }
        else
        {
            _9701 = _9694;
        }
        bool inSim = _9701;
        bool _9707 = tCore.x <= tCore.y;
        bool _9714;
        if (_9707)
        {
            _9714 = t >= tCore.x;
        }
        else
        {
            _9714 = _9707;
        }
        bool _9721;
        if (_9714)
        {
            _9721 = tNext <= tCore.y;
        }
        else
        {
            _9721 = _9714;
        }
        bool insideCore = _9721;
        bool _9727 = tScn.x <= tScn.y;
        bool _9734;
        if (_9727)
        {
            _9734 = tNext >= tScn.x;
        }
        else
        {
            _9734 = _9727;
        }
        bool _9741;
        if (_9734)
        {
            _9741 = t <= tScn.y;
        }
        else
        {
            _9741 = _9734;
        }
        bool inScn = _9741 && (!insideCore);
        if ((((!inRoof) && (!inVox)) && (!inSim)) && (!inScn))
        {
            float nextEnter = 1000000.0f;
            bool _9763 = tVox.x <= tVox.y;
            bool _9770;
            if (_9763)
            {
                _9770 = tVox.x > tNext;
            }
            else
            {
                _9770 = _9763;
            }
            if (_9770)
            {
                nextEnter = min(nextEnter, tVox.x);
            }
            bool _9781 = tRoof.x <= tRoof.y;
            bool _9788;
            if (_9781)
            {
                _9788 = tRoof.x > tNext;
            }
            else
            {
                _9788 = _9781;
            }
            if (_9788)
            {
                nextEnter = min(nextEnter, tRoof.x);
            }
            bool _9799 = tSim.x <= tSim.y;
            bool _9806;
            if (_9799)
            {
                _9806 = tSim.x > tNext;
            }
            else
            {
                _9806 = _9799;
            }
            if (_9806)
            {
                nextEnter = min(nextEnter, tSim.x);
            }
            if (tScn.x <= tScn.y)
            {
                if (tScn.x > tNext)
                {
                    nextEnter = min(nextEnter, tScn.x);
                }
                else
                {
                    bool _9839;
                    if (insideCore)
                    {
                        _9839 = tCore.y <= tScn.y;
                    }
                    else
                    {
                        _9839 = insideCore;
                    }
                    bool _9846;
                    if (_9839)
                    {
                        _9846 = tCore.y > tNext;
                    }
                    else
                    {
                        _9846 = _9839;
                    }
                    if (_9846)
                    {
                        nextEnter = min(nextEnter, tCore.y);
                    }
                }
            }
            if (nextEnter >= 100000.0f)
            {
                break;
            }
            float param_108 = nextEnter - start;
            float param_109 = dtBase;
            float param_110 = sCap;
            float param_111 = relTCap;
            int jumpIdx = int(floor(rayStepOf(param_108, param_109, param_110, param_111))) - 1;
            if (jumpIdx > i)
            {
                i = jumpIdx;
            }
            continue;
        }
        float3 qPrev = here + (sunDir * t);
        float3 q = here + (sunDir * tNext);
        bool _9904;
        if (inRoof)
        {
            _9904 = max(qPrev.z, q.z) >= minCanopyZ;
        }
        else
        {
            _9904 = inRoof;
        }
        bool activeRoof = _9904;
        bool _9914 = (((!activeRoof) && (!inSim)) && (!inScn)) && hasColBounds;
        bool _9920;
        if (_9914)
        {
            _9920 = qPrev.x >= 0.0f;
        }
        else
        {
            _9920 = _9914;
        }
        bool _9926;
        if (_9920)
        {
            _9926 = qPrev.y >= 0.0f;
        }
        else
        {
            _9926 = _9920;
        }
        bool _9934;
        if (_9926)
        {
            _9934 = qPrev.x < sLotSz.x;
        }
        else
        {
            _9934 = _9926;
        }
        bool _9942;
        if (_9934)
        {
            _9942 = qPrev.y < sLotSz.y;
        }
        else
        {
            _9942 = _9934;
        }
        if (_9942)
        {
            int2 cg0 = clamp(int2(floor(qPrev.xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
            int y0 = vAoYBase + cg0.y;
            int m0 = int((voxelMap.Load(int3(int2(cg0.x, y0), 0)).w * 255.0f) + 0.5f);
            if (m0 == 0)
            {
                int dCheb = int((voxelMap.Load(int3(int2(vAoSize + cg0.x, y0), 0)).w * 255.0f) + 0.5f);
                if (dCheb >= 2)
                {
                    float tTarget = min(t + ((float(dCheb - 1) * 0.125f) / sunChebRate), tExit);
                    bool _10009 = tRoof.x <= tRoof.y;
                    bool _10016;
                    if (_10009)
                    {
                        _10016 = tRoof.y > t;
                    }
                    else
                    {
                        _10016 = _10009;
                    }
                    if (_10016)
                    {
                        float tRoofActive = max(tRoof.x, (minCanopyZ - here.z) / max(sunDir.z, 9.9999997473787516355514526367188e-05f));
                        if (tRoofActive > t)
                        {
                            tTarget = min(tTarget, tRoofActive);
                        }
                    }
                    bool _10043 = tSim.x <= tSim.y;
                    bool _10050;
                    if (_10043)
                    {
                        _10050 = tSim.x > t;
                    }
                    else
                    {
                        _10050 = _10043;
                    }
                    if (_10050)
                    {
                        tTarget = min(tTarget, tSim.x);
                    }
                    if (tScn.x <= tScn.y)
                    {
                        if (tScn.x > t)
                        {
                            tTarget = min(tTarget, tScn.x);
                        }
                        bool _10081;
                        if (insideCore)
                        {
                            _10081 = tCore.y > t;
                        }
                        else
                        {
                            _10081 = insideCore;
                        }
                        if (_10081)
                        {
                            tTarget = min(tTarget, tCore.y);
                        }
                    }
                    float param_112 = tTarget - start;
                    float param_113 = dtBase;
                    float param_114 = sCap;
                    float param_115 = relTCap;
                    int jumpIdx_1 = int(floor(rayStepOf(param_112, param_113, param_114, param_115))) - 1;
                    if (jumpIdx_1 > i)
                    {
                        i = jumpIdx_1;
                        continue;
                    }
                }
                continue;
            }
        }
        float3 qMid = here + (sunDir * tMid);
        float relZPrev = qPrev.z - here.z;
        if ((qMid.z - here.z) > maxCasterH)
        {
            break;
        }
        float startFade = smoothstep(0.0f, dtBase * 1.14999997615814208984375f, tMid - start);
        float reachFade = 1.0f - smoothstep(maxReach * 0.86000001430511474609375f, maxReach, tMid);
        float distFade = reachFade * startFade;
        float prevVis = min(roofLit, min(dot(laneLit, 0.25f.xxxx), 0.5f * (simLaneLit.x + simLaneLit.y)));
        bool _10175;
        if (inRoof)
        {
            _10175 = max(qPrev.z, q.z) >= minCanopyZ;
        }
        else
        {
            _10175 = inRoof;
        }
        if (_10175)
        {
            float roofPen = (0.08200000226497650146484375f * tMid) + 0.054999999701976776123046875f;
            float2 param_116 = qMid.xy;
            float param_117 = canopyClearZ;
            float param_118 = qPrev.z;
            float param_119 = q.z;
            float param_120 = roofPen;
            float cOcc = canopyOcclusionAt(param_116, param_117, param_118, param_119, param_120) * distFade;
            roofLit = min(roofLit, 1.0f - cOcc);
        }
        bool _10206 = roofLit > 0.004999999888241291046142578125f;
        bool _10214;
        if (_10206)
        {
            _10214 = (inVox || inSim) || inScn;
        }
        else
        {
            _10214 = _10206;
        }
        if (_10214 && (relZPrev <= maxVoxelH))
        {
            float3 dQ = sunDir * stepLen;
            float rTiles = clamp(0.017999999225139617919921875f + (0.026000000536441802978515625f * tMid), 0.017999999225139617919921875f, 0.25f);
            if (inVox)
            {
                bool _10237 = !hasColBounds;
                bool _10263;
                if (!_10237)
                {
                    float2 param_121 = qMid.xy;
                    float param_122 = min(qPrev.z, q.z);
                    float param_123 = max(qPrev.z, q.z);
                    int param_124 = vAoSize;
                    int param_125 = vAoYBase;
                    float2 param_126 = sLotSz;
                    _10263 = voxelColumnOverlap(param_121, param_122, param_123, param_124, param_125, param_126);
                }
                else
                {
                    _10263 = _10237;
                }
                bool checkHull = _10263;
                if (checkHull)
                {
                    bool skipWindow = false;
                    int2 qCell = int2(floor(qMid.xy + ambient_frame.w.xx));
                    if (any(bool2(qCell.x != prevWinCell.x, qCell.y != prevWinCell.y)))
                    {
                        prevWinCell = qCell;
                        int2 param_127 = qCell;
                        int param_128 = 1;
                        int param_129 = 0;
                        int2 param_130 = mSize;
                        int param_131 = mBandH;
                        int param_132 = stories;
                        cachedBaseCode0 = maskCatFast(param_127, param_128, param_129, param_130, param_131, param_132);
                    }
                    int qBaseCode0 = cachedBaseCode0;
                    if (qBaseCode0 != 0)
                    {
                        float qBase0 = ambient_contact.w + (float(qBaseCode0 - 1) / 8.0f);
                        int qRow = clamp(int(floor(((qMid.z - qBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
                        float2 qFrac = frac(qMid.xy + ambient_frame.w.xx);
                        int2 param_133 = qCell;
                        float2 param_134 = qFrac;
                        int param_135 = qRow;
                        int2 param_136 = mSize;
                        int param_137 = mBandH;
                        int param_138 = stories;
                        if (nearWindow(param_133, param_134, param_135, param_136, param_137, param_138))
                        {
                            if (qRow == 0)
                            {
                                _10347 = qBaseCode0;
                            }
                            else
                            {
                                int2 param_139 = qCell;
                                int param_140 = 1;
                                int param_141 = qRow;
                                int2 param_142 = mSize;
                                int param_143 = mBandH;
                                int param_144 = stories;
                                _10347 = maskCatFast(param_139, param_140, param_141, param_142, param_143, param_144);
                            }
                            int rCode = _10347;
                            if (rCode != 0)
                            {
                                _10368 = (ambient_contact.w + (float(qRow) * 2.9500000476837158203125f)) + (float(rCode - 1) / 8.0f);
                            }
                            else
                            {
                                _10368 = qBase0 + (float(qRow) * 2.9500000476837158203125f);
                            }
                            float qFloorH = _10368;
                            float qRelH = qMid.z - qFloorH;
                            skipWindow = (qRelH > 0.670000016689300537109375f) && (qRelH < 2.4300000667572021484375f);
                        }
                    }
                    if (!skipWindow)
                    {
                        float pad = 0.2199999988079071044921875f + (1.0499999523162841796875f * rTiles);
                        float kTop = 0.100000001490116119384765625f + (0.550000011920928955078125f * rTiles);
                        float3 param_145 = qMid;
                        float3 param_146 = dQ;
                        float3 param_147 = rotU;
                        float3 param_148 = rotV;
                        float param_149 = rTiles;
                        float param_150 = pad;
                        float param_151 = kTop;
                        float param_152 = distFade;
                        int2 param_153 = vSize;
                        int param_154 = vHalfH;
                        float param_155 = vTopMarginHalf;
                        int2 param_156 = vSliceMax;
                        float2 param_157 = sLotSz;
                        float2 param_158 = invVSize;
                        float4 param_159 = laneLit;
                        stepHullCone4(param_145, param_146, param_147, param_148, param_149, param_150, param_151, param_152, param_153, param_154, param_155, param_156, param_157, param_158, param_159);
                        laneLit = param_159;
                    }
                }
            }
            if ((inScn && (tMid >= scenerySelfGuard)) && (relZPrev <= 7.0f))
            {
                float scnGate = smoothstep(scenerySelfGuard, scenerySelfGuard + 0.180000007152557373046875f, tMid) * distFade;
                float canopyLift = smoothstep(0.85000002384185791015625f, 2.349999904632568359375f, qMid.z - here.z);
                float shellDepth = lerp(0.579999983310699462890625f, 1.4500000476837158203125f, canopyLift);
                float frontSoft = 0.2199999988079071044921875f + (0.04500000178813934326171875f * tMid);
                float3 param_160 = qMid;
                float3 param_161 = dQ;
                float3 param_162 = rotU;
                float3 param_163 = rotV;
                float param_164 = rTiles;
                float param_165 = shellDepth;
                float param_166 = frontSoft;
                float param_167 = scnGate;
                float2 param_168 = scSize;
                float4 param_169 = laneLit;
                stepSceneryCone4(param_160, param_161, param_162, param_163, param_164, param_165, param_166, param_167, param_168, param_169);
                laneLit = param_169;
            }
            if ((inSim && (tMid >= selfSimGuard)) && (relZPrev <= maxSimH))
            {
                if (selfSimGuard <= 0.0f)
                {
                    _10517 = reachFade;
                }
                else
                {
                    _10517 = smoothstep(selfSimGuard, selfSimGuard + 0.2199999988079071044921875f, tMid) * distFade;
                }
                float simGate = _10517;
                float rSimPx = clamp(0.3499999940395355224609375f + (0.4799999892711639404296875f * tMid), 0.3499999940395355224609375f, 2.599999904632568359375f) * wScale;
                float3 param_170 = qMid - snowOffset;
                float3 param_171 = dQ;
                float param_172 = 0.180000007152557373046875f + (0.0199999995529651641845703125f * rSimPx);
                float param_173 = rSimPx;
                float2 param_174 = simOffUnit;
                float param_175 = simGate;
                float2 param_176 = wSize;
                float2 param_177 = simLaneLit;
                stepSimCone2(param_170, param_171, param_172, param_173, param_174, param_175, param_176, param_177);
                simLaneLit = param_177;
            }
        }
        float curVis = min(roofLit, min(dot(laneLit, 0.25f.xxxx), 0.5f * (simLaneLit.x + simLaneLit.y)));
        float dOcc = max(0.0f, prevVis - curVis);
        if (dOcc > 9.9999997473787516355514526367188e-05f)
        {
            blockerTSum += (dOcc * tMid);
            blockerW += dOcc;
        }
        if (roofLit <= 0.004999999888241291046142578125f)
        {
            break;
        }
        float maxLane = max(max(laneLit.x, laneLit.y), max(laneLit.z, laneLit.w));
        float maxSim = max(simLaneLit.x, simLaneLit.y);
        if (min(maxLane, maxSim) <= 0.004999999888241291046142578125f)
        {
            roofLit = 0.0f;
            break;
        }
    }
    float hullVis = dot(laneLit, 0.25f.xxxx);
    float simVis = 0.5f * (simLaneLit.x + simLaneLit.y);
    float combined = min(roofLit, min(hullVis, simVis));
    float _10640;
    if (blockerW > 9.9999997473787516355514526367188e-05f)
    {
        _10640 = blockerTSum / blockerW;
    }
    else
    {
        _10640 = 0.0f;
    }
    float avgBlockerT = _10640;
    return float3(combined, combined, avgBlockerT);
}

void frag_main()
{
    float _11029;
    if (ambient_extent.w > 0.5f)
    {
        _11029 = ambient_extent.w;
    }
    else
    {
        _11029 = 1.0f;
    }
    float ambScale = _11029;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _11052 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _11063;
    if (!_11052)
    {
        _11063 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _11063 = _11052;
    }
    bool _11070;
    if (!_11063)
    {
        _11070 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _11070 = _11063;
    }
    bool _11077;
    if (!_11070)
    {
        _11077 = ambient_params.z <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _11077 = _11070;
    }
    if (_11077)
    {
        color = float4(1.0f, 0.0f, 1.0f, 0.0f);
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 pixel = float2(fullPx) + 0.5f.xx;
    float2 param_2 = pixel;
    float4 centre = positionAt(param_2);
    bool _11110 = centre.w > 0.25f;
    bool _11116;
    if (_11110)
    {
        _11116 = centre.w < 0.75f;
    }
    else
    {
        _11116 = _11110;
    }
    bool _11130;
    if (_11116)
    {
        _11130 = int((builtSurfaceMap.Load(int3(int2(pixel), 0)).w * 4.0f) + 0.5f) == 2;
    }
    else
    {
        _11130 = _11116;
    }
    bool builtMeshFace = _11130;
    if (centre.w > 0.75f)
    {
        color = float4(1.0f, 0.0f, 1.0f, 0.0f);
        return;
    }
    float scale = ambient_view.z;
    uint _11144_dummy_parameter;
    float4 _11147;
    if (int2(spvTextureSize(liftMap, uint(0), _11144_dummy_parameter)).x > 1)
    {
        _11147 = liftMap.Load(int3(fullPx, 0));
    }
    else
    {
        _11147 = 0.0f.xxxx;
    }
    float4 lift = _11147;
    bool onSnow = lift.z > 0.5f;
    float4 param_3 = lift;
    float3 snowOffset = snowSurfaceOffset(param_3);
    float _11167;
    if (builtMeshFace)
    {
        _11167 = groundMap.Load(int3(fullPx, 0)).x - (0.0030000000260770320892333984375f * ambient_view.w);
    }
    else
    {
        float _11181;
        if (onSnow)
        {
            _11181 = depthMap.Load(int3(fullPx, 0)).x;
        }
        else
        {
            int2 param_4 = fullPx;
            float param_5 = depthMap.Load(int3(fullPx, 0)).x;
            float param_6 = scale;
            int2 param_7 = limitPx;
            _11181 = closeSpritePinholesDepth(param_4, param_5, param_6, param_7);
        }
        _11167 = _11181;
    }
    float closedCentreDepth = _11167;
    if (closedCentreDepth < 1.0f)
    {
        centre.z = ((0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f) * 27.7128124237060546875f;
        centre.w = 0.0f;
    }
    float3 p = centre.xyz;
    uint _11221_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _11221_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    int storiesCount = indoorStories();
    float2 horizN = 0.0f.xx;
    float3 nLot = float3(0.0f, 0.0f, 1.0f);
    float onFlatFloor = 1.0f;
    float isVertical = 0.0f;
    float roofCalm = 0.0f;
    float onDynamicSim = 0.0f;
    float surfFaceLit = 1.0f;
    float selfShadow = 1.0f;
    bool _11238 = centre.w > 0.25f;
    bool _11244;
    if (_11238)
    {
        _11244 = lift.w <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _11244 = _11238;
    }
    float3 hereSurf;
    if (_11244)
    {
        float gKey = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
        float2 param_8 = p.xy;
        float param_9 = gKey;
        bool param_10 = true;
        float2 param_11 = ambient_frame.xy;
        hereSurf = lotPoint(param_8, param_9, param_10, param_11);
        if (onSnow)
        {
            hereSurf += snowOffset;
        }
    }
    else
    {
        bool hasVertGrad = true;
        bool isSprite = centre.w < 0.25f;
        float _11284;
        if (isSprite)
        {
            _11284 = clamp(2.599999904632568359375f * scale, max(2.599999904632568359375f, ambScale * 1.35000002384185791015625f), max(5.5f, 2.599999904632568359375f * scale));
        }
        else
        {
            _11284 = clamp(1.75f * scale, max(1.75f, ambScale), max(4.0f, 1.75f * scale));
        }
        float _step = _11284;
        float maxCont = max(3.5f, (1.35000002384185791015625f * _step) / max(scale, 0.25f));
        float2 param_12 = pixel - float2(_step, 0.0f);
        float4 leftP = positionAt(param_12);
        float2 param_13 = pixel + float2(_step, 0.0f);
        float4 rightP = positionAt(param_13);
        float2 param_14 = pixel - float2(0.0f, _step);
        float4 upP = positionAt(param_14);
        float2 param_15 = pixel + float2(0.0f, _step);
        float4 downP = positionAt(param_15);
        float3 left = leftP.xyz;
        float3 right = rightP.xyz;
        float3 up = upP.xyz;
        float3 down = downP.xyz;
        bool _11360 = leftP.w < 0.75f;
        bool _11368;
        if (_11360)
        {
            _11368 = (leftP.w < 0.25f) == isSprite;
        }
        else
        {
            _11368 = _11360;
        }
        bool _11379;
        if (_11368)
        {
            _11379 = abs(p.z - left.z) < maxCont;
        }
        else
        {
            _11379 = _11368;
        }
        bool lOk = _11379;
        bool _11383 = rightP.w < 0.75f;
        bool _11391;
        if (_11383)
        {
            _11391 = (rightP.w < 0.25f) == isSprite;
        }
        else
        {
            _11391 = _11383;
        }
        bool _11402;
        if (_11391)
        {
            _11402 = abs(right.z - p.z) < maxCont;
        }
        else
        {
            _11402 = _11391;
        }
        bool rOk = _11402;
        bool _11406 = upP.w < 0.75f;
        bool _11414;
        if (_11406)
        {
            _11414 = (upP.w < 0.25f) == isSprite;
        }
        else
        {
            _11414 = _11406;
        }
        bool _11425;
        if (_11414)
        {
            _11425 = abs(p.z - up.z) < maxCont;
        }
        else
        {
            _11425 = _11414;
        }
        bool uOk = _11425;
        bool _11429 = downP.w < 0.75f;
        bool _11437;
        if (_11429)
        {
            _11437 = (downP.w < 0.25f) == isSprite;
        }
        else
        {
            _11437 = _11429;
        }
        bool _11448;
        if (_11437)
        {
            _11448 = abs(down.z - p.z) < maxCont;
        }
        else
        {
            _11448 = _11437;
        }
        bool dOk = _11448;
        float creaseTol = max(2.2000000476837158203125f, (0.550000011920928955078125f * _step) / max(scale, 0.25f));
        float dLx = p.z - left.z;
        float dRx = right.z - p.z;
        float dUy = p.z - up.z;
        float dDy = down.z - p.z;
        bool _11483 = lOk && rOk;
        bool _11492;
        if (_11483)
        {
            _11492 = abs(dRx - dLx) < creaseTol;
        }
        else
        {
            _11492 = _11483;
        }
        bool _11500;
        if (_11492)
        {
            _11500 = (dRx * dLx) >= (-0.0500000007450580596923828125f);
        }
        else
        {
            _11500 = _11492;
        }
        bool xSmooth = _11500;
        bool _11504 = uOk && dOk;
        bool _11513;
        if (_11504)
        {
            _11513 = abs(dDy - dUy) < creaseTol;
        }
        else
        {
            _11513 = _11504;
        }
        bool _11520;
        if (_11513)
        {
            _11520 = (dDy * dUy) >= (-0.0500000007450580596923828125f);
        }
        else
        {
            _11520 = _11513;
        }
        bool ySmooth = _11520;
        float3 _11523;
        if (xSmooth)
        {
            _11523 = (right - left) * 0.5f;
        }
        else
        {
            float3 _11532;
            if (lOk)
            {
                _11532 = p - left;
            }
            else
            {
                float3 _11540;
                if (rOk)
                {
                    _11540 = right - p;
                }
                else
                {
                    _11540 = float3(_step / max(scale, 0.25f), 0.0f, 0.0f);
                }
                _11532 = _11540;
            }
            _11523 = _11532;
        }
        float3 dx = _11523;
        float3 _11557;
        if (ySmooth)
        {
            _11557 = (down - up) * 0.5f;
        }
        else
        {
            float3 _11566;
            if (uOk)
            {
                _11566 = p - up;
            }
            else
            {
                float3 _11574;
                if (dOk)
                {
                    _11574 = down - p;
                }
                else
                {
                    _11574 = float3(0.0f, _step / max(scale, 0.25f), 0.0f);
                }
                _11566 = _11574;
            }
            _11557 = _11566;
        }
        float3 dy = _11557;
        float fineStep = max(1.0f, ambScale);
        bool _11596 = (!lOk) && (!rOk);
        bool _11603;
        if (_11596)
        {
            _11603 = _step > (fineStep + 0.5f);
        }
        else
        {
            _11603 = _11596;
        }
        if (_11603)
        {
            float fineMaxCont = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
            float2 param_16 = pixel - float2(fineStep, 0.0f);
            float4 lfP = positionAt(param_16);
            float2 param_17 = pixel + float2(fineStep, 0.0f);
            float4 rfP = positionAt(param_17);
            bool _11631 = lfP.w < 0.75f;
            bool _11639;
            if (_11631)
            {
                _11639 = (lfP.w < 0.25f) == isSprite;
            }
            else
            {
                _11639 = _11631;
            }
            bool _11650;
            if (_11639)
            {
                _11650 = abs(p.z - lfP.z) < fineMaxCont;
            }
            else
            {
                _11650 = _11639;
            }
            bool lfOk = _11650;
            bool _11654 = rfP.w < 0.75f;
            bool _11662;
            if (_11654)
            {
                _11662 = (rfP.w < 0.25f) == isSprite;
            }
            else
            {
                _11662 = _11654;
            }
            bool _11673;
            if (_11662)
            {
                _11673 = abs(rfP.z - p.z) < fineMaxCont;
            }
            else
            {
                _11673 = _11662;
            }
            bool rfOk = _11673;
            if (lfOk || rfOk)
            {
                float3 _11682;
                if (lfOk && rfOk)
                {
                    _11682 = (rfP.xyz - lfP.xyz) * 0.5f;
                }
                else
                {
                    float3 _11693;
                    if (lfOk)
                    {
                        _11693 = p - lfP.xyz;
                    }
                    else
                    {
                        _11693 = rfP.xyz - p;
                    }
                    _11682 = _11693;
                }
                dx = _11682;
            }
        }
        hasVertGrad = uOk || dOk;
        bool _11714 = (!uOk) && (!dOk);
        bool _11721;
        if (_11714)
        {
            _11721 = _step > (fineStep + 0.5f);
        }
        else
        {
            _11721 = _11714;
        }
        if (_11721)
        {
            float fineMaxCont_1 = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
            float2 param_18 = pixel - float2(0.0f, fineStep);
            float4 ufP = positionAt(param_18);
            float2 param_19 = pixel + float2(0.0f, fineStep);
            float4 dfP = positionAt(param_19);
            bool _11748 = ufP.w < 0.75f;
            bool _11762;
            if (_11748)
            {
                bool _11753 = ufP.w < 0.75f;
                bool _11759;
                if (_11753)
                {
                    _11759 = ufP.w < 0.25f;
                }
                else
                {
                    _11759 = _11753;
                }
                _11762 = _11759 == isSprite;
            }
            else
            {
                _11762 = _11748;
            }
            bool _11773;
            if (_11762)
            {
                _11773 = abs(p.z - ufP.z) < fineMaxCont_1;
            }
            else
            {
                _11773 = _11762;
            }
            bool ufOk = _11773;
            bool _11777 = dfP.w < 0.75f;
            bool _11791;
            if (_11777)
            {
                bool _11782 = dfP.w < 0.75f;
                bool _11788;
                if (_11782)
                {
                    _11788 = dfP.w < 0.25f;
                }
                else
                {
                    _11788 = _11782;
                }
                _11791 = _11788 == isSprite;
            }
            else
            {
                _11791 = _11777;
            }
            bool _11802;
            if (_11791)
            {
                _11802 = abs(dfP.z - p.z) < fineMaxCont_1;
            }
            else
            {
                _11802 = _11791;
            }
            bool dfOk = _11802;
            hasVertGrad = ufOk || dfOk;
            if (hasVertGrad)
            {
                float3 _11812;
                if (ufOk && dfOk)
                {
                    _11812 = (dfP.xyz - ufP.xyz) * 0.5f;
                }
                else
                {
                    float3 _11823;
                    if (ufOk)
                    {
                        _11823 = p - ufP.xyz;
                    }
                    else
                    {
                        _11823 = dfP.xyz - p;
                    }
                    _11812 = _11823;
                }
                dy = _11812;
            }
        }
        if (isSprite)
        {
            float step2 = _step * 2.0f;
            float maxCont2 = max(6.0f, (1.5499999523162841796875f * step2) / max(scale, 0.25f));
            float2 param_20 = pixel - float2(step2, 0.0f);
            float4 l2P = positionAt(param_20);
            float2 param_21 = pixel + float2(step2, 0.0f);
            float4 r2P = positionAt(param_21);
            float2 param_22 = pixel - float2(0.0f, step2);
            float4 u2P = positionAt(param_22);
            float2 param_23 = pixel + float2(0.0f, step2);
            float4 d2P = positionAt(param_23);
            float3 l2 = l2P.xyz;
            float3 r2 = r2P.xyz;
            float3 u2 = u2P.xyz;
            float3 d2 = d2P.xyz;
            bool _11898;
            if (lOk)
            {
                _11898 = l2P.w < 0.25f;
            }
            else
            {
                _11898 = lOk;
            }
            bool _11909;
            if (_11898)
            {
                _11909 = abs(left.z - l2.z) < maxCont;
            }
            else
            {
                _11909 = _11898;
            }
            bool _11920;
            if (_11909)
            {
                _11920 = abs(p.z - l2.z) < maxCont2;
            }
            else
            {
                _11920 = _11909;
            }
            bool _11937;
            if (_11920)
            {
                _11937 = abs((p.z - left.z) - (left.z - l2.z)) < creaseTol;
            }
            else
            {
                _11937 = _11920;
            }
            bool l2Ok = _11937;
            bool _11945;
            if (rOk)
            {
                _11945 = r2P.w < 0.25f;
            }
            else
            {
                _11945 = rOk;
            }
            bool _11956;
            if (_11945)
            {
                _11956 = abs(r2.z - right.z) < maxCont;
            }
            else
            {
                _11956 = _11945;
            }
            bool _11967;
            if (_11956)
            {
                _11967 = abs(r2.z - p.z) < maxCont2;
            }
            else
            {
                _11967 = _11956;
            }
            bool _11984;
            if (_11967)
            {
                _11984 = abs((r2.z - right.z) - (right.z - p.z)) < creaseTol;
            }
            else
            {
                _11984 = _11967;
            }
            bool r2Ok = _11984;
            bool _11992;
            if (uOk)
            {
                _11992 = u2P.w < 0.25f;
            }
            else
            {
                _11992 = uOk;
            }
            bool _12003;
            if (_11992)
            {
                _12003 = abs(up.z - u2.z) < maxCont;
            }
            else
            {
                _12003 = _11992;
            }
            bool _12014;
            if (_12003)
            {
                _12014 = abs(p.z - u2.z) < maxCont2;
            }
            else
            {
                _12014 = _12003;
            }
            bool _12031;
            if (_12014)
            {
                _12031 = abs((p.z - up.z) - (up.z - u2.z)) < creaseTol;
            }
            else
            {
                _12031 = _12014;
            }
            bool u2Ok = _12031;
            bool _12039;
            if (dOk)
            {
                _12039 = d2P.w < 0.25f;
            }
            else
            {
                _12039 = dOk;
            }
            bool _12050;
            if (_12039)
            {
                _12050 = abs(d2.z - down.z) < maxCont;
            }
            else
            {
                _12050 = _12039;
            }
            bool _12061;
            if (_12050)
            {
                _12061 = abs(d2.z - p.z) < maxCont2;
            }
            else
            {
                _12061 = _12050;
            }
            bool _12078;
            if (_12061)
            {
                _12078 = abs((d2.z - down.z) - (down.z - p.z)) < creaseTol;
            }
            else
            {
                _12078 = _12061;
            }
            bool d2Ok = _12078;
            if ((xSmooth && l2Ok) && r2Ok)
            {
                dx = (r2 - l2) * 0.25f;
            }
            else
            {
                if (((!xSmooth) && lOk) && rOk)
                {
                    float _12101;
                    if (l2Ok)
                    {
                        _12101 = abs((p.z - left.z) - (left.z - l2.z));
                    }
                    else
                    {
                        _12101 = 10000.0f;
                    }
                    float errL = _12101;
                    float _12121;
                    if (r2Ok)
                    {
                        _12121 = abs((r2.z - right.z) - (right.z - p.z));
                    }
                    else
                    {
                        _12121 = 10000.0f;
                    }
                    float errR = _12121;
                    float3 _12141;
                    if (errR < errL)
                    {
                        float3 _12145;
                        if (r2Ok)
                        {
                            _12145 = (r2 - p) * 0.5f;
                        }
                        else
                        {
                            _12145 = right - p;
                        }
                        _12141 = _12145;
                    }
                    else
                    {
                        float3 _12159;
                        if (l2Ok)
                        {
                            _12159 = (p - l2) * 0.5f;
                        }
                        else
                        {
                            _12159 = p - left;
                        }
                        _12141 = _12159;
                    }
                    dx = _12141;
                }
            }
            if ((ySmooth && u2Ok) && d2Ok)
            {
                dy = (d2 - u2) * 0.25f;
            }
            else
            {
                if (((!ySmooth) && uOk) && dOk)
                {
                    float _12194;
                    if (u2Ok)
                    {
                        _12194 = abs((p.z - up.z) - (up.z - u2.z));
                    }
                    else
                    {
                        _12194 = 10000.0f;
                    }
                    float errU = _12194;
                    float _12213;
                    if (d2Ok)
                    {
                        _12213 = abs((d2.z - down.z) - (down.z - p.z));
                    }
                    else
                    {
                        _12213 = 10000.0f;
                    }
                    float errD = _12213;
                    float3 _12233;
                    if (errD < errU)
                    {
                        float3 _12237;
                        if (d2Ok)
                        {
                            _12237 = (d2 - p) * 0.5f;
                        }
                        else
                        {
                            _12237 = down - p;
                        }
                        _12233 = _12237;
                    }
                    else
                    {
                        float3 _12251;
                        if (u2Ok)
                        {
                            _12251 = (p - u2) * 0.5f;
                        }
                        else
                        {
                            _12251 = p - up;
                        }
                        _12233 = _12251;
                    }
                    dy = _12233;
                }
            }
        }
        float3 rawCross = cross(dy, dx);
        float rawLen = length(rawCross);
        float3 _12274;
        if (rawLen > 9.9999997473787516355514526367188e-06f)
        {
            _12274 = rawCross / rawLen.xxx;
        }
        else
        {
            _12274 = float3(0.0f, 0.0f, 1.0f);
        }
        float3 n = _12274;
        if (n.z < 0.0f)
        {
            n = -n;
        }
        float3 nSurf = n;
        float3 _12296;
        if (centre.w > 0.25f)
        {
            _12296 = n;
        }
        else
        {
            _12296 = normalize(lerp(n, float3(0.0f, 0.0f, 1.0f), 0.25f.xxx));
        }
        float3 normal = _12296;
        float _12310;
        if (centre.w < 0.25f)
        {
            _12310 = (0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f;
        }
        else
        {
            _12310 = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
        }
        float key = _12310;
        float2 param_24 = p.xy;
        float param_25 = key;
        bool param_26 = centre.w > 0.25f;
        float2 param_27 = ambient_frame.xy;
        float3 here = lotPoint(param_24, param_25, param_26, param_27);
        float riseHere;
        if (centre.w > 0.25f)
        {
            riseHere = 0.0f;
        }
        else
        {
            uint _12352_dummy_parameter;
            if (int2(spvTextureSize(overheadMap, uint(0), _12352_dummy_parameter)).x > 1)
            {
                float2 param_28 = pixel;
                float gAtHere = groundAt(param_28);
                float _12364;
                if (gAtHere > (-10000.0f))
                {
                    float2 param_29 = p.xy;
                    float param_30 = gAtHere / 27.7128124237060546875f;
                    bool param_31 = true;
                    float2 param_32 = ambient_frame.xy;
                    _12364 = lotPoint(param_29, param_30, param_31, param_32).z;
                }
                else
                {
                    float2 param_33 = here.xy;
                    float param_34 = ambient_contact.w;
                    _12364 = terrainBaseClamped(param_33, param_34);
                }
                float fallbackBaseZ = _12364;
                float2 param_35 = here.xy;
                float param_36 = fallbackBaseZ;
                float groundBaseZ = terrainBaseAt(param_35, param_36);
                riseHere = max(0.0f, here.z - groundBaseZ) * 40.0f;
            }
            else
            {
                float2 param_37 = pixel;
                bool _12406 = groundAt(param_37) < (-10000.0f);
                bool _12415;
                if (!_12406)
                {
                    float2 param_38 = pixel + float2(0.0f, 4.0f);
                    _12415 = groundAt(param_38) < (-10000.0f);
                }
                else
                {
                    _12415 = _12406;
                }
                float _12416;
                if (_12415)
                {
                    _12416 = max(20.0f, (here.z - ambient_contact.w) * 40.0f);
                }
                else
                {
                    float2 param_39 = pixel;
                    float param_40 = p.z;
                    _12416 = riseAt(param_39, param_40);
                }
                riseHere = _12416;
            }
        }
        float _12444;
        if ((centre.w > 0.25f) || (riseHere >= 6.0f))
        {
            _12444 = 1.0f;
        }
        else
        {
            float2 param_41 = pixel;
            float param_42 = here.z;
            float param_43 = scale;
            _12444 = spriteFlatness(param_41, param_42, param_43);
        }
        float onGround = (1.0f - smoothstep(2.0f, 6.0f, riseHere)) * _12444;
        if (onSnow)
        {
            here += snowOffset;
            onGround = 1.0f;
        }
        int2 hereCell = int2(floor(here.xy + ambient_frame.w.xx));
        int2 param_44 = hereCell;
        int param_45 = 0;
        float param_46 = here.z;
        float hereBase0 = floorAt(param_44, param_45, param_46);
        int candUpperRow = clamp(int(floor(((here.z - hereBase0) / 2.9500000476837158203125f) + 0.5f)), 1, max(1, (storiesCount - 1)));
        float _12498;
        if (candUpperRow < storiesCount)
        {
            int2 param_47 = hereCell;
            int param_48 = candUpperRow;
            float param_49 = -100.0f;
            _12498 = floorAt(param_47, param_48, param_49);
        }
        else
        {
            _12498 = -100.0f;
        }
        float floor2Z = _12498;
        float _12514;
        if (floor2Z > (-50.0f))
        {
            _12514 = (1.0f - smoothstep(0.07999999821186065673828125f, 0.2199999988079071044921875f, abs(here.z - floor2Z))) * smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
        }
        else
        {
            _12514 = 0.0f;
        }
        float onLevel2Floor = _12514;
        float _12536;
        if (floor2Z > (-50.0f))
        {
            _12536 = floor2Z;
        }
        else
        {
            float _12544;
            if (candUpperRow < storiesCount)
            {
                _12544 = hereBase0 + (float(candUpperRow) * 2.9500000476837158203125f);
            }
            else
            {
                _12544 = -100.0f;
            }
            _12536 = _12544;
        }
        float seamZ = _12536;
        float rimKeyShift = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f))) * 0.100000001490116119384765625f;
        float4 built = builtSurfaceMap.Load(int3(int2(pixel), 0));
        int _12573;
        if ((centre.w < 0.25f) && (!onSnow))
        {
            _12573 = int((built.w * 4.0f) + 0.5f);
        }
        else
        {
            _12573 = 0;
        }
        int builtKind = _12573;
        float slabRim = 0.0f;
        float slabDz = 0.0f;
        bool _12592 = ((builtKind == 0) || (builtKind == 1)) && (!onSnow);
        bool _12598;
        if (_12592)
        {
            _12598 = centre.w < 0.25f;
        }
        else
        {
            _12598 = _12592;
        }
        bool _12601 = _12598 && (seamZ > (-50.0f));
        bool _12609;
        if (_12601)
        {
            _12609 = here.z >= (seamZ - 0.0599999986588954925537109375f);
        }
        else
        {
            _12609 = _12601;
        }
        bool _12618;
        if (_12609)
        {
            _12618 = here.z <= (seamZ + 0.23999999463558197021484375f);
        }
        else
        {
            _12618 = _12609;
        }
        if (_12618)
        {
            float rimStep = max(max(4.0f, ambScale * 1.75f), ((max(0.0f, here.z - seamZ) * 40.0f) + 6.5f) * scale);
            float2 param_50 = pixel + float2(0.0f, rimStep);
            float4 belowP = positionAt(param_50);
            bool dropsBelow = belowP.w >= 0.25f;
            if (!dropsBelow)
            {
                float2 param_51 = belowP.xy;
                float param_52 = belowP.z / 27.7128124237060546875f;
                bool param_53 = false;
                float2 param_54 = ambient_frame.xy;
                float3 belowLot = lotPoint(param_51, param_52, param_53, param_54);
                dropsBelow = belowLot.z < (seamZ - 0.070000000298023223876953125f);
            }
            if (dropsBelow)
            {
                float testDz = max(0.0f, (seamZ + 0.180000007152557373046875f) - here.z);
                float3 param_55 = here + float3(0.0f, 0.0f, testDz);
                float2 param_56 = p.xy - float2(0.0f, 40.0f * testDz);
                float param_57 = (key - rimKeyShift) + (0.800000011920928955078125f * testDz);
                float param_58 = 0.0f;
                float3 param_59;
                float2 param_60;
                float _12706 = matchArchWall(param_55, param_56, param_57, param_58, param_59, param_60);
                float3 tmpPos = param_59;
                float2 tmpN = param_60;
                float rimWall = _12706;
                if (rimWall > 0.5f)
                {
                    slabRim = 1.0f;
                    slabDz = testDz;
                }
            }
        }
        onLevel2Floor *= (1.0f - slabRim);
        onFlatFloor = max(onGround, onLevel2Floor);
        bool _12724 = centre.w < 0.25f;
        bool _12733;
        if (_12724)
        {
            uint _12730_dummy_parameter;
            _12733 = int2(spvTextureSize(simMaskMap, uint(0), _12730_dummy_parameter)).x > 1;
        }
        else
        {
            _12733 = _12724;
        }
        float _12734;
        if (_12733)
        {
            _12734 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x;
        }
        else
        {
            _12734 = 0.0f;
        }
        float simMaskVal = _12734;
        onDynamicSim = smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, simMaskVal);
        uint _12751_dummy_parameter;
        bool _12759 = ((int2(spvTextureSize(simMaskMap, uint(0), _12751_dummy_parameter)).x <= 1) && (onDynamicSim < 0.9900000095367431640625f)) && hasVoxels;
        bool _12765;
        if (_12759)
        {
            _12765 = ambient_shadowView.w > 0.5f;
        }
        else
        {
            _12765 = _12759;
        }
        bool _12771;
        if (_12765)
        {
            _12771 = centre.w < 0.25f;
        }
        else
        {
            _12771 = _12765;
        }
        if (_12771)
        {
            float2 wpSelf = ambient_shadowView.xy + (p.xy * ambient_shadowView.z);
            bool _12788 = wpSelf.x >= ambient_dynShadowBounds.x;
            bool _12796;
            if (_12788)
            {
                _12796 = wpSelf.y >= ambient_dynShadowBounds.y;
            }
            else
            {
                _12796 = _12788;
            }
            bool _12804;
            if (_12796)
            {
                _12804 = wpSelf.x <= ambient_dynShadowBounds.z;
            }
            else
            {
                _12804 = _12796;
            }
            bool _12812;
            if (_12804)
            {
                _12812 = wpSelf.y <= ambient_dynShadowBounds.w;
            }
            else
            {
                _12812 = _12804;
            }
            if (_12812)
            {
                uint _12818_dummy_parameter;
                float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _12818_dummy_parameter)));
                bool _12822 = all(bool2(wpSelf.x >= 0.0f.xx.x, wpSelf.y >= 0.0f.xx.y));
                bool _12829;
                if (_12822)
                {
                    _12829 = all(bool2(wpSelf.x < wSize.x, wpSelf.y < wSize.y));
                }
                else
                {
                    _12829 = _12822;
                }
                if (_12829)
                {
                    float wSelf = worldDepthMap.Load(int3(clamp(int2(floor(wpSelf)), int2(0, 0), int2(wSize) - int2(1, 1)), 0)).x;
                    bool _12846 = wSelf < 0.99989998340606689453125f;
                    bool _12856;
                    if (_12846)
                    {
                        _12856 = abs(((0.62000000476837158203125f - wSelf) / 0.0030000000260770320892333984375f) - key) < 0.07999999821186065673828125f;
                    }
                    else
                    {
                        _12856 = _12846;
                    }
                    if (_12856)
                    {
                        onDynamicSim = 1.0f;
                    }
                }
            }
        }
        float roofSnow = lift.w;
        float3 matchedWallPos = here;
        float2 matchedWallN = 0.0f.xx;
        float archWallMatch = 0.0f;
        if ((onDynamicSim < 0.5f) && (builtKind == 2))
        {
            onLevel2Floor = 0.0f;
            onFlatFloor = 0.0f;
            matchedWallN = normalize((built.xy * 2.0f) - 1.0f.xx);
            float2 param_61 = p.xy;
            float param_62 = key;
            float2 param_63 = matchedWallN;
            matchedWallPos = builtWallPoint(param_61, param_62, param_63);
            archWallMatch = 1.0f;
        }
        else
        {
            bool _12889 = builtKind == 0;
            bool _12898;
            if (!_12889)
            {
                _12898 = (builtKind == 1) && (slabRim > 0.5f);
            }
            else
            {
                _12898 = _12889;
            }
            bool _12901 = _12898 && (!onSnow);
            bool _12907;
            if (_12901)
            {
                _12907 = centre.w < 0.25f;
            }
            else
            {
                _12907 = _12901;
            }
            if (((_12907 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f))
            {
                float _12924;
                if (hasVertGrad && (slabRim < 0.5f))
                {
                    _12924 = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
                }
                else
                {
                    _12924 = 0.0f;
                }
                float upCheck = _12924;
                float wallStoryRel = max(0.0f, (here.z - hereBase0) - (floor(max(0.0f, (here.z - hereBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f) * 2.9500000476837158203125f));
                float midWallBand = smoothstep(0.4600000083446502685546875f, 0.60000002384185791015625f, wallStoryRel) * (1.0f - smoothstep(2.6700000762939453125f, 2.809999942779541015625f, wallStoryRel));
                float upLo = lerp(0.2800000011920928955078125f, 0.560000002384185791015625f, midWallBand);
                float upHi = lerp(0.439999997615814208984375f, 0.7200000286102294921875f, midWallBand);
                if (upCheck < upHi)
                {
                    float wallKey = key - (slabRim * rimKeyShift);
                    float _12993;
                    if (slabRim > 0.5f)
                    {
                        _12993 = 0.0f;
                    }
                    else
                    {
                        _12993 = nSurf.x;
                    }
                    float3 param_64 = here + float3(0.0f, 0.0f, slabDz);
                    float2 param_65 = p.xy - float2(0.0f, 40.0f * slabDz);
                    float param_66 = wallKey + (0.800000011920928955078125f * slabDz);
                    float param_67 = _12993;
                    float3 param_68;
                    float2 param_69;
                    float _13006 = matchArchWall(param_64, param_65, param_66, param_67, param_68, param_69);
                    matchedWallPos = param_68;
                    matchedWallN = param_69;
                    archWallMatch = _13006;
                    if (archWallMatch > 0.001000000047497451305389404296875f)
                    {
                        if (slabRim > 0.5f)
                        {
                            matchedWallPos.z = here.z;
                        }
                        archWallMatch *= (1.0f - smoothstep(upLo, upHi, upCheck));
                        float _13030;
                        if (slabRim > 0.5f)
                        {
                            _13030 = 0.0f;
                        }
                        else
                        {
                            _13030 = smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, dot(here.xy - matchedWallPos.xy, matchedWallN));
                        }
                        float frontOfWall = _13030;
                        if (hasVoxels && (frontOfWall > 0.001000000047497451305389404296875f))
                        {
                            int2 param_70 = vSize;
                            int vAoRows = voxelAoRows(param_70);
                            int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
                            float vTopMarginHalf = float(64 + (256 * vAoRows));
                            int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
                            float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
                            float3 param_71 = here;
                            int2 param_72 = vSize;
                            int param_73 = vHalfH;
                            float param_74 = vTopMarginHalf;
                            int2 param_75 = vSliceMax;
                            float2 param_76 = lotSz;
                            float param_77 = 0.07999999821186065673828125f;
                            float selfHull = frontOfWall * dualViewHullSolid(param_71, param_72, param_73, param_74, param_75, param_76, param_77);
                            archWallMatch *= (1.0f - smoothstep(0.180000007152557373046875f, 0.579999983310699462890625f, selfHull));
                        }
                    }
                }
            }
        }
        bool _13107 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.5f);
        bool _13113;
        if (_13107)
        {
            _13113 = centre.w < 0.25f;
        }
        else
        {
            _13113 = _13107;
        }
        bool _13120 = (_13113 && (onLevel2Floor < 0.25f)) && (riseHere > 108.0f);
        bool _13127;
        if (_13120)
        {
            float3 param_78 = here;
            _13127 = indoors(param_78) < 0.20000000298023223876953125f;
        }
        else
        {
            _13127 = _13120;
        }
        float _13128;
        if (_13127)
        {
            _13128 = (smoothstep(108.0f, 116.0f, riseHere) * smoothstep(0.319999992847442626953125f, 0.60000002384185791015625f, dot(normal, float3(0.0f, -0.866025388240814208984375f, 0.5f)))) * (1.0f - archWallMatch);
        }
        else
        {
            _13128 = 0.0f;
        }
        float highRoof = _13128;
        roofCalm = clamp(max(roofSnow, highRoof), 0.0f, 1.0f);
        float nUp = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
        float nToward = dot(nSurf, float3(0.0f, 0.5f, 0.866025388240814208984375f));
        float nRight = nSurf.x;
        nLot = float3((nToward + nRight) * 0.707106769084930419921875f, (nToward - nRight) * 0.707106769084930419921875f, nUp);
        float2 _13172;
        if (length(nLot.xy) > 0.1500000059604644775390625f)
        {
            _13172 = normalize(nLot.xy);
        }
        else
        {
            _13172 = 0.0f.xx;
        }
        horizN = _13172;
        float gableWall = 0.0f;
        bool _13187 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.9900000095367431640625f);
        bool _13193;
        if (_13187)
        {
            _13193 = centre.w < 0.25f;
        }
        else
        {
            _13193 = _13187;
        }
        bool _13206 = (((_13193 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f)) && (riseHere > 102.0f);
        bool _13213;
        if (_13206)
        {
            float2 param_79 = here.xy;
            _13213 = onActiveLot(param_79);
        }
        else
        {
            _13213 = _13206;
        }
        bool _13220;
        if (_13213)
        {
            float3 param_80 = here;
            _13220 = indoors(param_80) < 0.20000000298023223876953125f;
        }
        else
        {
            _13220 = _13213;
        }
        if (_13220)
        {
            float upAbs = abs(nUp);
            bool _13227 = upAbs < 0.319999992847442626953125f;
            bool _13234;
            if (_13227)
            {
                _13234 = length(nLot.xy) > 0.5f;
            }
            else
            {
                _13234 = _13227;
            }
            if (_13234)
            {
                gableWall = (smoothstep(102.0f, 112.0f, riseHere) * (1.0f - smoothstep(0.180000007152557373046875f, 0.319999992847442626953125f, upAbs))) * (1.0f - archWallMatch);
                if (hasVoxels && (gableWall > 0.001000000047497451305389404296875f))
                {
                    int2 param_81 = vSize;
                    int vAoRows_1 = voxelAoRows(param_81);
                    int vHalfH_1 = ((vSize.x / 2) + 128) + (256 * vAoRows_1);
                    float vTopMarginHalf_1 = float(64 + (256 * vAoRows_1));
                    int2 vSliceMax_1 = int2(vSize.x - 1, vHalfH_1 - 1);
                    float2 lotSz_1 = max(ambient_drift.zw, 1.0f.xx);
                    float3 param_82 = here;
                    int2 param_83 = vSize;
                    int param_84 = vHalfH_1;
                    float param_85 = vTopMarginHalf_1;
                    int2 param_86 = vSliceMax_1;
                    float2 param_87 = lotSz_1;
                    float param_88 = 0.1599999964237213134765625f;
                    float gHull = dualViewHullSolid(param_82, param_83, param_84, param_85, param_86, param_87, param_88);
                    gableWall *= (1.0f - smoothstep(0.180000007152557373046875f, 0.579999983310699462890625f, gHull));
                }
            }
        }
        hereSurf = here;
        if (archWallMatch > 0.001000000047497451305389404296875f)
        {
            isVertical = ((archWallMatch * (1.0f - onFlatFloor)) * (1.0f - roofCalm)) * (1.0f - onDynamicSim);
            hereSurf = lerp(here, matchedWallPos, archWallMatch.xxx);
            horizN = matchedWallN;
            float3 wallViewN = normalize((float3(0.0f, 0.5f, 0.866025388240814208984375f) * ((matchedWallN.x + matchedWallN.y) * 0.707106769084930419921875f)) + float3((matchedWallN.x - matchedWallN.y) * 0.707106769084930419921875f, 0.0f, 0.0f));
            nSurf = normalize(lerp(nSurf, wallViewN, archWallMatch.xxx));
            nLot = float3(matchedWallN, 0.0f);
        }
        if (gableWall > 0.001000000047497451305389404296875f)
        {
            isVertical = max(isVertical, gableWall * (1.0f - roofCalm));
            nLot = normalize(lerp(nLot, float3(horizN, 0.0f), gableWall.xxx));
        }
        float3 sunView = normalize(ambient_light.xyz + float3(0.0f, 0.0f, 9.9999997473787516355514526367188e-05f));
        float faceLit = smoothstep(-0.07999999821186065673828125f, 0.2199999988079071044921875f, dot(nSurf, sunView));
        float sunHorizLen = length(ambient_sunLot.xy);
        float2 _13390;
        if (sunHorizLen > 9.9999997473787516355514526367188e-05f)
        {
            _13390 = ambient_sunLot.xy / sunHorizLen.xx;
        }
        else
        {
            _13390 = float2(1.0f, 0.0f);
        }
        float2 sunDirXY = _13390;
        float _13405;
        if (length(horizN) > 0.5f)
        {
            _13405 = smoothstep(0.0f, 0.20000000298023223876953125f, dot(horizN, sunDirXY));
        }
        else
        {
            _13405 = faceLit;
        }
        float vertFaceLit = _13405;
        surfFaceLit = lerp(faceLit, vertFaceLit, isVertical);
        selfShadow = lerp(1.0f, surfFaceLit, max(isVertical, roofCalm));
        if (selfShadow <= 0.00999999977648258209228515625f)
        {
            color = float4(0.0f, 0.0f, 0.0f, 0.039999999105930328369140625f);
            return;
        }
    }
    float3 param_89 = hereSurf;
    float param_90 = onFlatFloor;
    float2 param_91 = lerp(horizN, 0.0f.xx, onDynamicSim.xx);
    float3 wall = wallRay(param_89, param_90, param_91);
    if (wall.x <= 0.00999999977648258209228515625f)
    {
        color = float4(0.0f, 0.0f, 0.0f, clamp(wall.z / 7.5f, 0.039999999105930328369140625f, 1.0f));
        return;
    }
    bool _13459 = (centre.w < 0.25f) && (onFlatFloor < 0.5f);
    bool _13467;
    if (_13459)
    {
        float2 param_92 = hereSurf.xy;
        _13467 = !onActiveLot(param_92);
    }
    else
    {
        _13467 = _13459;
    }
    bool onOffLotSprite = _13467;
    float scenerySelfGuard = onOffLotSprite ? 1.0499999523162841796875f : 0.0500000007450580596923828125f;
    float2 ignCoord = floor(gl_FragCoord.xy) - floor(floor(ambient_view.xy + 0.5f.xx) / ambScale.xx);
    float ignPhase = frac(52.98291778564453125f * frac(dot(ignCoord, float2(0.067110560834407806396484375f, 0.005837149918079376220703125f))));
    float ignAngle = frac(52.98291778564453125f * frac(dot(ignCoord + float2(17.0f, 31.0f), float2(0.067110560834407806396484375f, 0.005837149918079376220703125f))));
    float2 param_93 = hereSurf.xy;
    float param_94 = hereSurf.z;
    float hereRelZ = hereSurf.z - terrainBaseAt(param_93, param_94);
    float3 marchOrigin = (hereSurf + float3(horizN * (0.20000000298023223876953125f * isVertical), 0.0f)) + (nLot * (0.180000007152557373046875f * roofCalm));
    float marchStart = lerp(lerp(0.64999997615814208984375f, 0.180000007152557373046875f, roofCalm), 0.1599999964237213134765625f, isVertical);
    marchStart = lerp(marchStart, 0.0599999986588954925537109375f, onFlatFloor);
    float selfSimGuard = lerp(0.100000001490116119384765625f * (1.0f - onFlatFloor), 0.62000000476837158203125f, onDynamicSim);
    float canopyClearZ = hereRelZ + lerp(0.20000000298023223876953125f, -0.0500000007450580596923828125f, isVertical);
    float3 param_95 = marchOrigin;
    float3 param_96 = snowOffset;
    float param_97 = marchStart;
    float param_98 = canopyClearZ;
    float param_99 = selfSimGuard;
    float param_100 = scenerySelfGuard;
    float param_101 = ignPhase;
    float param_102 = ignAngle;
    int2 param_103 = vSize;
    int param_104 = storiesCount;
    float3 march = sunMarchFast(param_95, param_96, param_97, param_98, param_99, param_100, param_101, param_102, param_103, param_104);
    float lit = min(min(wall.x, march.x), selfShadow);
    float window = 0.0f;
    bool _13584 = wall.y > 0.001000000047497451305389404296875f;
    bool _13590;
    if (_13584)
    {
        _13590 = march.x > 0.001000000047497451305389404296875f;
    }
    else
    {
        _13590 = _13584;
    }
    if (_13590)
    {
        float2 insideOffset = horizN * (0.25f * isVertical);
        float3 param_105 = hereSurf + float3(insideOffset, 0.0f);
        float inside = indoors(param_105);
        window = ((inside * max(onFlatFloor, isVertical * surfFaceLit)) * wall.y) * march.x;
    }
    float wallOcc = 1.0f - wall.x;
    float marchOcc = 1.0f - march.x;
    float selfOcc = 1.0f - selfShadow;
    float bSum = (wallOcc * wall.z) + (marchOcc * march.z);
    float bW = (wallOcc + marchOcc) + selfOcc;
    float _13650;
    if (bW > 9.9999997473787516355514526367188e-05f)
    {
        _13650 = clamp((bSum / bW) / 7.5f, 0.039999999105930328369140625f, 1.0f);
    }
    else
    {
        _13650 = 0.0f;
    }
    float penumbra = _13650;
    color = float4(lit, window, min(min(wall.x, march.y), selfShadow), penumbra);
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
