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
        bool _10696 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _10705;
        if (_10696)
        {
            _10705 = abs(dL2 - dR2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _10705 = _10696;
        }
        bool _10713;
        if (_10705)
        {
            _10713 = abs(dU2 - dD2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _10713 = _10705;
        }
        if (_10713)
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
    bool _10795 = bridge < 1.0f;
    bool _10803;
    if (_10795)
    {
        _10803 = (rawDepth - bridge) > 0.000349999987520277500152587890625f;
    }
    else
    {
        _10803 = _10795;
    }
    return _10803 ? bridge : rawDepth;
}

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _675;
    if ((orient & 1) == 0)
    {
        _675 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _675 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _675;
    int margin = int(ambient_frame.w + 0.5f);
    int _696;
    if (hTiles > 0)
    {
        _696 = hTiles + (2 * margin);
    }
    else
    {
        _696 = size.x;
    }
    return _696;
}

int indoorStories()
{
    uint _714_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _714_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _336;
    if (terrain)
    {
        _336 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _336 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _336;
    float _360;
    if (terrain)
    {
        _360 = key;
    }
    else
    {
        _360 = key - (0.800000011920928955078125f * h);
    }
    float s = _360;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _640;
    if (ground < 1.0f)
    {
        _640 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _640 = -100000.0f;
    }
    return _640;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1415 = size.x <= 0.0f;
    bool _1422;
    if (!_1415)
    {
        _1422 = size.y <= 0.0f;
    }
    else
    {
        _1422 = _1415;
    }
    if (_1422)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1435;
    if (orientation == 1)
    {
        _1435 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1449;
        if (orientation == 2)
        {
            _1449 = size - _point;
        }
        else
        {
            float2 _1458;
            if (orientation == 3)
            {
                _1458 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1458 = _point;
            }
            _1449 = _1458;
        }
        _1435 = _1449;
    }
    float2 source = _1435;
    uint _1477_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1477_dummy_parameter));
    bool _1484 = mapSize.y >= (mapSize.x * 2);
    bool _1490;
    if (_1484)
    {
        _1490 = mapSize.x > 1;
    }
    else
    {
        _1490 = _1484;
    }
    int2 _1491;
    if (_1490)
    {
        _1491 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1491 = mapSize;
    }
    int2 baseSize = _1491;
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
    float2 _1275;
    if (orientation == 1)
    {
        _1275 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1289;
        if (orientation == 2)
        {
            _1289 = size - _point;
        }
        else
        {
            float2 _1298;
            if (orientation == 3)
            {
                _1298 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1298 = _point;
            }
            _1289 = _1298;
        }
        _1275 = _1289;
    }
    float2 source = _1275;
    bool _1317 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1325;
    if (!_1317)
    {
        _1325 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1325 = _1317;
    }
    if (_1325)
    {
        return fallback;
    }
    uint _1334_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1334_dummy_parameter));
    bool _1341 = mapSize.y >= (mapSize.x * 2);
    bool _1347;
    if (_1341)
    {
        _1347 = mapSize.x > 1;
    }
    else
    {
        _1347 = _1341;
    }
    int2 _1348;
    if (_1347)
    {
        _1348 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1348 = mapSize;
    }
    int2 baseSize = _1348;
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
    float _3151;
    if (slope > 0.100000001490116119384765625f)
    {
        _3151 = max(0.0f, (z - ground) / ((slope * 4.0f) / 3.0f));
    }
    else
    {
        _3151 = 0.0f;
    }
    return _3151;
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
    bool _734 = (row < 0) || (row >= stories);
    bool _741;
    if (!_734)
    {
        _741 = at.x < 0;
    }
    else
    {
        _741 = _734;
    }
    bool _748;
    if (!_741)
    {
        _748 = at.y < 0;
    }
    else
    {
        _748 = _741;
    }
    bool _757;
    if (!_748)
    {
        _757 = at.x >= size.x;
    }
    else
    {
        _757 = _748;
    }
    bool _765;
    if (!_757)
    {
        _765 = at.y >= bandH;
    }
    else
    {
        _765 = _757;
    }
    if (_765)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _776 = band < 0;
    bool _787;
    if (!_776)
    {
        _787 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _787 = _776;
    }
    if (_787)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _969_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _969_dummy_parameter));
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
    float _1006;
    if (code == 0)
    {
        _1006 = fallback;
    }
    else
    {
        _1006 = (ambient_contact.w + (float(row) * 2.9500000476837158203125f)) + (float(code - 1) / 8.0f);
    }
    return _1006;
}

float matchArchWall(float3 rawHere, float2 sceneXY, float rawKey, float nSurfX, out float3 outWallPos, out float2 outWallN)
{
    outWallPos = rawHere;
    outWallN = 0.0f.xx;
    uint _5355_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _5355_dummy_parameter));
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
    float _5493;
    int _5541;
    int _5548;
    int _5570;
    float _5591;
    float _5711;
    float _5732;
    float2 _5752;
    float2 _5759;
    float2 _5770;
    float2 _5786;
    float2 _5797;
    float2 _5804;
    bool _5961;
    float _6121;
    for (int cy = 0; cy <= 1; cy++)
    {
        for (int cx = 0; cx <= 1; cx++)
        {
            int2 cell = baseCell + int2(cx, cy);
            bool _5450 = cell.x < 0;
            bool _5457;
            if (!_5450)
            {
                _5457 = cell.y < 0;
            }
            else
            {
                _5457 = _5450;
            }
            bool _5466;
            if (!_5457)
            {
                _5466 = cell.x >= mSize.x;
            }
            else
            {
                _5466 = _5457;
            }
            bool _5474;
            if (!_5466)
            {
                _5474 = cell.y >= bandH;
            }
            else
            {
                _5474 = _5466;
            }
            if (_5474)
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
                _5493 = terrainBaseAt(param_11, param_12);
            }
            else
            {
                _5493 = ambient_contact.w + (float(baseCode - 1) / 8.0f);
            }
            float base0 = _5493;
            int rBase = clamp(int(floor((shifted.z - base0) / 2.9500000476837158203125f)), 0, stories - 1);
            int wBits = 0;
            for (int rOff = 0; rOff <= 2; rOff++)
            {
                if (rOff == 0)
                {
                    _5541 = rBase;
                }
                else
                {
                    if (rOff == 1)
                    {
                        _5548 = rBase - 1;
                    }
                    else
                    {
                        _5548 = rBase + 1;
                    }
                    _5541 = _5548;
                }
                int r = _5541;
                if ((r < 0) || (r >= stories))
                {
                    continue;
                }
                if (r == 0)
                {
                    _5570 = baseCode;
                }
                else
                {
                    int2 param_13 = cell;
                    int param_14 = 1;
                    int param_15 = r;
                    int2 param_16 = mSize;
                    int param_17 = bandH;
                    int param_18 = stories;
                    _5570 = maskCatFast(param_13, param_14, param_15, param_16, param_17, param_18);
                }
                int rowCode = _5570;
                if (rowCode == 0)
                {
                    _5591 = base0 + (float(r) * 2.9500000476837158203125f);
                }
                else
                {
                    _5591 = (ambient_contact.w + (float(r) * 2.9500000476837158203125f)) + (float(rowCode - 1) / 8.0f);
                }
                float floorZ = _5591;
                bool _5616 = shifted.z < (floorZ - 0.1599999964237213134765625f);
                bool _5627;
                if (!_5616)
                {
                    _5627 = shifted.z > ((floorZ + 2.9500000476837158203125f) + 0.07999999821186065673828125f);
                }
                else
                {
                    _5627 = _5616;
                }
                if (_5627)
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
                bool2 _5706 = (d <= 1).xx;
                float2 wn = float2(_5706.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _5706.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
                if (d <= 1)
                {
                    _5711 = clamp(atS.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _5711 = clamp(atS.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pS = _5711;
                if (d <= 1)
                {
                    _5732 = clamp(atR.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _5732 = clamp(atR.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pR = _5732;
                if (d == 0)
                {
                    _5752 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _5759 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _5770 = cMin;
                        }
                        else
                        {
                            _5770 = float2(cMin.x, cMax.y);
                        }
                        _5759 = _5770;
                    }
                    _5752 = _5759;
                }
                float2 segA = _5752;
                if (d == 0)
                {
                    _5786 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _5797 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _5804 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _5804 = cMax;
                        }
                        _5797 = _5804;
                    }
                    _5786 = _5797;
                }
                float2 segB = _5786;
                float2 clS = lerp(segA, segB, pS.xx);
                float2 clR = lerp(segA, segB, pR.xx);
                float dS = length(atS - clS);
                float dR = length(atR - clR);
                bool useR = (dot(atR - clR, wn) >= (-0.0199999995529651641845703125f)) && (dR < dS);
                float dist = useR ? dR : dS;
                float w = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist);
                if (w > 0.0f)
                {
                    bool2 _5868 = useR.xx;
                    float2 closest = float2(_5868.x ? clR.x : clS.x, _5868.y ? clR.y : clS.y);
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
                            _5961 = (column > 0.0f) || (column < (-1.0f));
                        }
                        else
                        {
                            _5961 = (column < 0.0f) || (column > 1.0f);
                        }
                        bestOverhangs = _5961;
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
                    bool2 _6078 = useR_1.xx;
                    float2 closest_1 = float2(_6078.x ? clR_1.x : clS_1.x, _6078.y ? clR_1.y : clS_1.y);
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
                        _6121 = (camDelta_1 < (-0.20000000298023223876953125f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f;
                    }
                    else
                    {
                        _6121 = 0.0f;
                    }
                    float endPen_1 = _6121;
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
                    bool2 _6259 = useR_2.xx;
                    float2 closest_2 = float2(_6259.x ? clR_2.x : clS_2.x, _6259.y ? clR_2.y : clS_2.y);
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
    bool _5220 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _5230;
    if (!_5220)
    {
        _5230 = op0.x >= float(oSize.x);
    }
    else
    {
        _5230 = _5220;
    }
    bool _5239;
    if (!_5230)
    {
        _5239 = op0.y >= float(halfH);
    }
    else
    {
        _5239 = _5230;
    }
    if (_5239)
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
    bool _5303 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _5313;
    if (!_5303)
    {
        _5313 = op1.x >= float(oSize.x);
    }
    else
    {
        _5313 = _5303;
    }
    bool _5322;
    if (!_5313)
    {
        _5322 = op1.y >= float(halfH);
    }
    else
    {
        _5322 = _5313;
    }
    if (_5322)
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
    uint _1030_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1030_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1082;
    float _1095;
    float2 _1216;
    float2 _1224;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _1082 = f.x;
        }
        else
        {
            _1082 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1095 = f.y;
        }
        else
        {
            _1095 = 1.0f - f.y;
        }
        float weight = _1082 * _1095;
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
            _1216 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _1224 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _1234 = (part == 3).xx;
                _1224 = float2(_1234.x ? (-1.0f).xx.x : 1.0f.xx.x, _1234.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _1216 = _1224;
        }
        float2 toward = _1216;
        sum += (weight * smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((lot.xy + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward)));
    }
    return sum;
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
    float2 _3290;
    if (part == 1)
    {
        _3290 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _3296;
        if (part == 2)
        {
            _3296 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _3302 = (part == 3).xx;
            _3296 = float2(_3302.x ? (-1.0f).xx.x : 1.0f.xx.x, _3302.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _3290 = _3296;
    }
    float2 toward = _3290;
    float2 entry = (start + (direction * tEnter)) - float2(c);
    if (dot(entry - 0.5f.xx, toward) >= 0.0f)
    {
        return tEnter;
    }
    float _3328;
    if (part <= 2)
    {
        _3328 = direction.x - direction.y;
    }
    else
    {
        _3328 = direction.x + direction.y;
    }
    float denom = _3328;
    if (abs(denom) <= 9.9999997473787516355514526367188e-05f)
    {
        return -1.0f;
    }
    float _3352;
    if (part <= 2)
    {
        _3352 = ((start.y - float(c.y)) - (start.x - float(c.x))) / denom;
    }
    else
    {
        _3352 = ((1.0f - (start.x - float(c.x))) - (start.y - float(c.y))) / denom;
    }
    float tD = _3352;
    bool _3394 = (tD > tEnter) && (tD <= tExit);
    bool _3404;
    if (_3394)
    {
        _3404 = (startZ + (tD * rise)) < top;
    }
    else
    {
        _3404 = _3394;
    }
    return _3404 ? tD : (-1.0f);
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
    float2 _3198;
    if (part == 1)
    {
        _3198 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _3204;
        if (part == 2)
        {
            _3204 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _3210 = (part == 3).xx;
            _3204 = float2(_3210.x ? (-1.0f).xx.x : 1.0f.xx.x, _3210.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _3198 = _3204;
    }
    float2 toward = _3198;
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
    uint _3426_dummy_parameter;
    int2 maskTexSize = int2(spvTextureSize(indoorMap, uint(0), _3426_dummy_parameter));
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
    float _3598;
    float _3797;
    float _3821;
    int2 _4391;
    float _4421;
    float _4434;
    float _4495;
    float2 _4544;
    int _4585;
    int _4592;
    int _4614;
    int _4629;
    int _4674;
    int _4690;
    int _4734;
    int _4750;
    int _4887;
    int _4902;
    float _4953;
    for (int i = 0; i < 64; i++)
    {
        bool _3538 = cell.x < 0;
        bool _3544;
        if (_3538)
        {
            _3544 = stepDir.x <= 0;
        }
        else
        {
            _3544 = _3538;
        }
        bool _3559;
        if (!_3544)
        {
            bool _3552 = cell.x >= maskTexSize.x;
            bool _3558;
            if (_3552)
            {
                _3558 = stepDir.x >= 0;
            }
            else
            {
                _3558 = _3552;
            }
            _3559 = _3558;
        }
        else
        {
            _3559 = _3544;
        }
        bool _3572;
        if (!_3559)
        {
            bool _3565 = cell.y < 0;
            bool _3571;
            if (_3565)
            {
                _3571 = stepDir.y <= 0;
            }
            else
            {
                _3571 = _3565;
            }
            _3572 = _3571;
        }
        else
        {
            _3572 = _3559;
        }
        bool _3586;
        if (!_3572)
        {
            bool _3579 = cell.y >= maskBandH;
            bool _3585;
            if (_3579)
            {
                _3585 = stepDir.y >= 0;
            }
            else
            {
                _3585 = _3579;
            }
            _3586 = _3585;
        }
        else
        {
            _3586 = _3572;
        }
        if (_3586)
        {
            break;
        }
        bool alongX = next.x < next.y;
        if (alongX)
        {
            _3598 = next.x;
        }
        else
        {
            _3598 = next.y;
        }
        float t = _3598;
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
                    _3797 = direction.x - direction.y;
                }
                else
                {
                    _3797 = direction.x + direction.y;
                }
                float denom = _3797;
                if (abs(denom) <= 9.9999997473787516355514526367188e-05f)
                {
                    continue;
                }
                if (part <= 2)
                {
                    _3821 = ((start.y - float(cell.y)) - (start.x - float(cell.x))) / denom;
                }
                else
                {
                    _3821 = ((1.0f - (start.x - float(cell.x))) - (start.y - float(cell.y))) / denom;
                }
                float tDiag = _3821;
                bool _3860 = tDiag <= (tPrev + 9.9999997473787516355514526367188e-05f);
                bool _3868;
                if (!_3860)
                {
                    _3868 = tDiag > (t + 9.9999997473787516355514526367188e-05f);
                }
                else
                {
                    _3868 = _3860;
                }
                if (_3868 || (tDiag > maxDist))
                {
                    continue;
                }
                float2 uDiag = (start + (direction * tDiag)) - float2(cell);
                bool _3889 = any(bool2(uDiag.x < (-0.00999999977648258209228515625f).xx.x, uDiag.y < (-0.00999999977648258209228515625f).xx.y));
                bool _3898;
                if (!_3889)
                {
                    _3898 = any(bool2(uDiag.x > 1.0099999904632568359375f.xx.x, uDiag.y > 1.0099999904632568359375f.xx.y));
                }
                else
                {
                    _3898 = _3889;
                }
                if (_3898)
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
                bool _3932 = maskCatFast(param_29, param_30, param_31, param_32, param_33, param_34) >= 2;
                bool _3950;
                if (_3932)
                {
                    int2 param_35 = cell;
                    int param_36 = 2;
                    int param_37 = dRow;
                    int2 param_38 = maskTexSize;
                    int param_39 = maskBandH;
                    int param_40 = stories;
                    _3950 = (maskCatFast(param_35, param_36, param_37, param_38, param_39, param_40) & 7) == part;
                }
                else
                {
                    _3950 = _3932;
                }
                if (_3950)
                {
                    hitRow = dRow;
                }
                else
                {
                    bool _3956 = dRow > 0;
                    bool _3973;
                    if (_3956)
                    {
                        int2 param_41 = cell;
                        int param_42 = 0;
                        int param_43 = dRow - 1;
                        int2 param_44 = maskTexSize;
                        int param_45 = maskBandH;
                        int param_46 = stories;
                        _3973 = maskCatFast(param_41, param_42, param_43, param_44, param_45, param_46) >= 2;
                    }
                    else
                    {
                        _3973 = _3956;
                    }
                    bool _3992;
                    if (_3973)
                    {
                        int2 param_47 = cell;
                        int param_48 = 2;
                        int param_49 = dRow - 1;
                        int2 param_50 = maskTexSize;
                        int param_51 = maskBandH;
                        int param_52 = stories;
                        _3992 = (maskCatFast(param_47, param_48, param_49, param_50, param_51, param_52) & 7) == part;
                    }
                    else
                    {
                        _3992 = _3973;
                    }
                    if (_3992)
                    {
                        hitRow = dRow - 1;
                    }
                    else
                    {
                        bool _4001 = (dRow + 1) < stories;
                        bool _4018;
                        if (_4001)
                        {
                            int2 param_53 = cell;
                            int param_54 = 0;
                            int param_55 = dRow + 1;
                            int2 param_56 = maskTexSize;
                            int param_57 = maskBandH;
                            int param_58 = stories;
                            _4018 = maskCatFast(param_53, param_54, param_55, param_56, param_57, param_58) >= 2;
                        }
                        else
                        {
                            _4018 = _4001;
                        }
                        bool _4037;
                        if (_4018)
                        {
                            int2 param_59 = cell;
                            int param_60 = 2;
                            int param_61 = dRow + 1;
                            int2 param_62 = maskTexSize;
                            int param_63 = maskBandH;
                            int param_64 = stories;
                            _4037 = (maskCatFast(param_59, param_60, param_61, param_62, param_63, param_64) & 7) == part;
                        }
                        else
                        {
                            _4037 = _4018;
                        }
                        if (_4037)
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
                    bool _4055 = botRow > 0;
                    bool _4072;
                    if (_4055)
                    {
                        int2 param_65 = cell;
                        int param_66 = 0;
                        int param_67 = botRow - 1;
                        int2 param_68 = maskTexSize;
                        int param_69 = maskBandH;
                        int param_70 = stories;
                        _4072 = maskCatFast(param_65, param_66, param_67, param_68, param_69, param_70) >= 2;
                    }
                    else
                    {
                        _4072 = _4055;
                    }
                    bool _4091;
                    if (_4072)
                    {
                        int2 param_71 = cell;
                        int param_72 = 2;
                        int param_73 = botRow - 1;
                        int2 param_74 = maskTexSize;
                        int param_75 = maskBandH;
                        int param_76 = stories;
                        _4091 = (maskCatFast(param_71, param_72, param_73, param_74, param_75, param_76) & 7) == part;
                    }
                    else
                    {
                        _4091 = _4072;
                    }
                    if (_4091)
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
                    bool _4104 = (topRow + 1) < stories;
                    bool _4121;
                    if (_4104)
                    {
                        int2 param_77 = cell;
                        int param_78 = 0;
                        int param_79 = topRow + 1;
                        int2 param_80 = maskTexSize;
                        int param_81 = maskBandH;
                        int param_82 = stories;
                        _4121 = maskCatFast(param_77, param_78, param_79, param_80, param_81, param_82) >= 2;
                    }
                    else
                    {
                        _4121 = _4104;
                    }
                    bool _4140;
                    if (_4121)
                    {
                        int2 param_83 = cell;
                        int param_84 = 2;
                        int param_85 = topRow + 1;
                        int2 param_86 = maskTexSize;
                        int param_87 = maskBandH;
                        int param_88 = stories;
                        _4140 = (maskCatFast(param_83, param_84, param_85, param_86, param_87, param_88) & 7) == part;
                    }
                    else
                    {
                        _4140 = _4121;
                    }
                    if (_4140)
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
                    bool _4241 = winMask >= 2;
                    bool _4259;
                    if (_4241)
                    {
                        int2 param_101 = cell;
                        int param_102 = 2;
                        int param_103 = winRow;
                        int2 param_104 = maskTexSize;
                        int param_105 = maskBandH;
                        int param_106 = stories;
                        _4259 = (maskCatFast(param_101, param_102, param_103, param_104, param_105, param_106) & 7) == part;
                    }
                    else
                    {
                        _4259 = _4241;
                    }
                    bool _4265;
                    if (_4259)
                    {
                        _4265 = (winMask & 1) != 0;
                    }
                    else
                    {
                        _4265 = _4259;
                    }
                    if (_4265)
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
            _4391 = int2(stepDir.x, 0);
        }
        else
        {
            _4391 = int2(0, stepDir.y);
        }
        int2 to = cell + _4391;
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
                _4421 = next.x + delta.x;
            }
            else
            {
                _4421 = next.x;
            }
            if (alongX)
            {
                _4434 = next.y;
            }
            else
            {
                _4434 = next.y + delta.y;
            }
            float tExit = min(_4421, _4434);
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
                _4495 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
            }
            else
            {
                _4495 = ambient_contact.w + (float(toCode0 - 1) / 8.0f);
            }
            float base0 = _4495;
            if (zCross > ((base0 + (float(stories) * 2.9500000476837158203125f)) + 0.25f))
            {
                break;
            }
            int wRow = clamp(int(floor(((zCross - base0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
            float2 crossing = start + (direction * t);
            if (alongX)
            {
                _4544 = float2(float(stepDir.x), 0.0f);
            }
            else
            {
                _4544 = float2(0.0f, float(stepDir.y));
            }
            float2 edgeStep = _4544;
            float2 localA = (crossing - float2(cell)) - (edgeStep * 0.00999999977648258209228515625f);
            float2 localB = (crossing - float2(to)) + (edgeStep * 0.00999999977648258209228515625f);
            int hitRow_1 = -1;
            for (int off = 0; off <= 2; off++)
            {
                if (off == 0)
                {
                    _4585 = wRow;
                }
                else
                {
                    if (off == 1)
                    {
                        _4592 = wRow - 1;
                    }
                    else
                    {
                        _4592 = wRow + 1;
                    }
                    _4585 = _4592;
                }
                int r_1 = _4585;
                if ((r_1 < 0) || (r_1 >= stories))
                {
                    continue;
                }
                if (cellCode0 != 0)
                {
                    int2 param_126 = cell;
                    int param_127 = r_1;
                    float2 param_128 = localA;
                    _4614 = effectiveRoomAt(param_126, param_127, param_128);
                }
                else
                {
                    _4614 = 0;
                }
                int rA = _4614;
                if (toCode0 != 0)
                {
                    int2 param_129 = to;
                    int param_130 = r_1;
                    float2 param_131 = localB;
                    _4629 = effectiveRoomAt(param_129, param_130, param_131);
                }
                else
                {
                    _4629 = 0;
                }
                int rB = _4629;
                bool _4643 = rA != rB;
                bool _4651;
                if (_4643)
                {
                    _4651 = (rA > 0) || (rB > 0);
                }
                else
                {
                    _4651 = _4643;
                }
                if (_4651)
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
                        _4674 = effectiveRoomAt(param_132, param_133, param_134);
                    }
                    else
                    {
                        _4674 = 0;
                    }
                    int rA_1 = _4674;
                    if (toCode0 != 0)
                    {
                        int2 param_135 = to;
                        int param_136 = botRow_1 - 1;
                        float2 param_137 = localB;
                        _4690 = effectiveRoomAt(param_135, param_136, param_137);
                    }
                    else
                    {
                        _4690 = 0;
                    }
                    int rB_1 = _4690;
                    bool _4705 = rA_1 == rB_1;
                    bool _4714;
                    if (!_4705)
                    {
                        _4714 = (rA_1 == 0) && (rB_1 == 0);
                    }
                    else
                    {
                        _4714 = _4705;
                    }
                    if (_4714)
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
                        _4734 = effectiveRoomAt(param_138, param_139, param_140);
                    }
                    else
                    {
                        _4734 = 0;
                    }
                    int rA_2 = _4734;
                    if (toCode0 != 0)
                    {
                        int2 param_141 = to;
                        int param_142 = topRow_1 + 1;
                        float2 param_143 = localB;
                        _4750 = effectiveRoomAt(param_141, param_142, param_143);
                    }
                    else
                    {
                        _4750 = 0;
                    }
                    int rB_2 = _4750;
                    bool _4765 = rA_2 == rB_2;
                    bool _4774;
                    if (!_4765)
                    {
                        _4774 = (rA_2 == 0) && (rB_2 == 0);
                    }
                    else
                    {
                        _4774 = _4765;
                    }
                    if (_4774)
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
                        _4887 = effectiveRoomAt(param_162, param_163, param_164);
                    }
                    else
                    {
                        _4887 = 0;
                    }
                    int wRA = _4887;
                    if (toCode0 != 0)
                    {
                        int2 param_165 = to;
                        int param_166 = winRow_1;
                        float2 param_167 = localB;
                        _4902 = effectiveRoomAt(param_165, param_166, param_167);
                    }
                    else
                    {
                        _4902 = 0;
                    }
                    int wRB = _4902;
                    bool _4916 = wRA != wRB;
                    bool _4924;
                    if (_4916)
                    {
                        _4924 = (wRA > 0) || (wRB > 0);
                    }
                    else
                    {
                        _4924 = _4916;
                    }
                    if (_4924 && winEdge)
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
                            _4953 = crossing.y;
                        }
                        else
                        {
                            _4953 = crossing.x;
                        }
                        float along_1 = frac(_4953);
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
    float _5069;
    if (wallOccW > 9.9999997473787516355514526367188e-05f)
    {
        _5069 = wallOccTSum / wallOccW;
    }
    else
    {
        _5069 = 0.0f;
    }
    return float3(vis, winHit * vis, _5069);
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
    float _8515;
    if (relT <= relTCap)
    {
        _8515 = log(1.0f + ((0.03599999845027923583984375f * relT) / dtBase)) / 0.03599999845027923583984375f;
    }
    else
    {
        _8515 = sCap + ((relT - relTCap) / 0.20000000298023223876953125f);
    }
    return _8515;
}

float rayRelT(float s, float dtBase, float sCap, float relTCap)
{
    float _8486;
    if (s <= sCap)
    {
        _8486 = (dtBase / 0.03599999845027923583984375f) * (exp(0.03599999845027923583984375f * s) - 1.0f);
    }
    else
    {
        _8486 = relTCap + (0.20000000298023223876953125f * (s - sCap));
    }
    return _8486;
}

float canopyBlockedTexel(int4 data, int slabMask16, bool hasBand1, float canopyClearZ, float qPrevZ, float qZ, float pen, float smoothRoofTop)
{
    bool _1562 = data.w == 0;
    bool _1570;
    if (!_1562)
    {
        _1570 = data.w == 255;
    }
    else
    {
        _1570 = _1562;
    }
    if (_1570)
    {
        return 0.0f;
    }
    bool hasCeil1 = (data.x & 32) != 0;
    bool hasAnyUpper = (data.x & 64) != 0;
    bool _1589 = (!hasCeil1) && (!hasAnyUpper);
    bool _1595;
    if (_1589)
    {
        _1595 = data.w <= 1;
    }
    else
    {
        _1595 = _1589;
    }
    if (_1595)
    {
        return 0.0f;
    }
    float qBase = float(((data.y * 256) + data.z) - 32768) / 256.0f;
    float prevRel = qPrevZ - qBase;
    float curRel = qZ - qBase;
    float topScale = hasBand1 ? 4.0f : 8.0f;
    float _1625;
    if (data.w >= 2)
    {
        float _1630;
        if (smoothRoofTop >= 0.0f)
        {
            _1630 = smoothRoofTop;
        }
        else
        {
            _1630 = float(data.w - 2) / topScale;
        }
        _1625 = _1630;
    }
    else
    {
        _1625 = -1.0f;
    }
    float canopyTop = _1625;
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
        int _1719;
        if ((upperBits & 65280) != 0)
        {
            _1719 = 16;
        }
        else
        {
            _1719 = ((upperBits & 240) != 0) ? 8 : 4;
        }
        int maxK = _1719;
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
                bool _1851 = k_2 > 2;
                bool _1861;
                if (_1851)
                {
                    _1861 = (data.x & (1 << (k_2 - 1))) == 0;
                }
                else
                {
                    _1861 = _1851;
                }
                if (_1861)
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
        float _1945;
        if (hasCeil1 || hasAnyUpper)
        {
            _1945 = min(roofStories, float(topUpperStory));
        }
        else
        {
            _1945 = roofStories;
        }
        float eaveStories = _1945;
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
    float2 _2016;
    if (orientation == 1)
    {
        _2016 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _2030;
        if (orientation == 2)
        {
            _2030 = size - _point;
        }
        else
        {
            float2 _2039;
            if (orientation == 3)
            {
                _2039 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _2039 = _point;
            }
            _2030 = _2039;
        }
        _2016 = _2030;
    }
    float2 source = _2016;
    bool _2057 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _2065;
    if (!_2057)
    {
        _2065 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _2065 = _2057;
    }
    if (_2065)
    {
        return 0.0f;
    }
    uint _2072_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _2072_dummy_parameter));
    bool _2079 = mapSize.y >= (mapSize.x * 2);
    bool _2085;
    if (_2079)
    {
        _2085 = mapSize.x > 1;
    }
    else
    {
        _2085 = _2079;
    }
    bool hasBand1 = _2085;
    int2 _2088;
    if (hasBand1)
    {
        _2088 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _2088 = mapSize;
    }
    int2 baseSize = _2088;
    float2 fPos = (source * (float2(baseSize) / max(size, 1.0f.xx))) - 0.5f.xx;
    int2 i0 = int2(floor(fPos));
    float2 f = frac(fPos);
    int2 maxIdx = baseSize - int2(1, 1);
    int2 gi = clamp(i0, int2(0, 0), max((maxIdx - int2(1, 1)), int2(0, 0)));
    float2 gUv = (float2(gi) + 1.0f.xx) / float2(max(mapSize, int2(1, 1)));
    float4 gR = overheadMap.GatherRed(_overheadMap_sampler, gUv);
    float4 gA = overheadMap.GatherAlpha(_overheadMap_sampler, gUv);
    bool _2157 = max(max(gR.x, gR.y), max(gR.z, gR.w)) < 0.123529411852359771728515625f;
    bool _2173;
    if (_2157)
    {
        _2173 = max(max(gA.x, gA.y), max(gA.z, gA.w)) < 0.0058823530562222003936767578125f;
    }
    else
    {
        _2173 = _2157;
    }
    if (_2173)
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
    bool _2269 = c00.w != 0;
    bool _2275;
    if (_2269)
    {
        _2275 = c00.w != 255;
    }
    else
    {
        _2275 = _2269;
    }
    bool v00 = _2275;
    bool _2279 = c10.w != 0;
    bool _2285;
    if (_2279)
    {
        _2285 = c10.w != 255;
    }
    else
    {
        _2285 = _2279;
    }
    bool v10 = _2285;
    bool _2289 = c01.w != 0;
    bool _2295;
    if (_2289)
    {
        _2295 = c01.w != 255;
    }
    else
    {
        _2295 = _2289;
    }
    bool v01 = _2295;
    bool _2299 = c11.w != 0;
    bool _2305;
    if (_2299)
    {
        _2305 = c11.w != 255;
    }
    else
    {
        _2305 = _2299;
    }
    bool v11 = _2305;
    if ((((!v00) && (!v10)) && (!v01)) && (!v11))
    {
        return 0.0f;
    }
    float _2322;
    if (v00)
    {
        _2322 = float(((c00.y * 256) + c00.z) - 32768) / 256.0f;
    }
    else
    {
        float _2336;
        if (v10)
        {
            _2336 = float(((c10.y * 256) + c10.z) - 32768) / 256.0f;
        }
        else
        {
            float _2350;
            if (v01)
            {
                _2350 = float(((c01.y * 256) + c01.z) - 32768) / 256.0f;
            }
            else
            {
                _2350 = float(((c11.y * 256) + c11.z) - 32768) / 256.0f;
            }
            _2336 = _2350;
        }
        _2322 = _2336;
    }
    float refBase = _2322;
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
                bool _2803 = c00.w >= 2;
                bool _2809;
                if (_2803)
                {
                    _2809 = c00.w != 255;
                }
                else
                {
                    _2809 = _2803;
                }
                int4 _2810;
                if (_2809)
                {
                    _2810 = c00;
                }
                else
                {
                    bool _2817 = c10.w >= 2;
                    bool _2823;
                    if (_2817)
                    {
                        _2823 = c10.w != 255;
                    }
                    else
                    {
                        _2823 = _2817;
                    }
                    int4 _2824;
                    if (_2823)
                    {
                        _2824 = c10;
                    }
                    else
                    {
                        bool _2831 = c01.w >= 2;
                        bool _2837;
                        if (_2831)
                        {
                            _2837 = c01.w != 255;
                        }
                        else
                        {
                            _2837 = _2831;
                        }
                        bool4 _2841 = _2837.xxxx;
                        _2824 = int4(_2841.x ? c01.x : c11.x, _2841.y ? c01.y : c11.y, _2841.z ? c01.z : c11.z, _2841.w ? c01.w : c11.w);
                    }
                    _2810 = _2824;
                }
                int4 cRef = _2810;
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
    bool _2881;
    if (hasBand1)
    {
        _2881 = (rUnion & 64) != 0;
    }
    else
    {
        _2881 = hasBand1;
    }
    if (_2881)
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
    float _2985;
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
        _2985 = canopyBlockedTexel(param_8, param_9, param_10, param_11, param_12, param_13, param_14, param_15);
    }
    else
    {
        _2985 = 0.0f;
    }
    float b00 = _2985;
    float _3017;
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
        _3017 = canopyBlockedTexel(param_16, param_17, param_18, param_19, param_20, param_21, param_22, param_23);
    }
    else
    {
        _3017 = 0.0f;
    }
    float b10 = _3017;
    float _3048;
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
        _3048 = canopyBlockedTexel(param_24, param_25, param_26, param_27, param_28, param_29, param_30, param_31);
    }
    else
    {
        _3048 = 0.0f;
    }
    float b01 = _3048;
    float _3079;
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
        _3079 = canopyBlockedTexel(param_32, param_33, param_34, param_35, param_36, param_37, param_38, param_39);
    }
    else
    {
        _3079 = 0.0f;
    }
    float b11 = _3079;
    return max(roofOcc, lerp(lerp(b00, b10, f.x), lerp(b01, b11, f.x), f.y));
}

bool voxelColumnOverlap(float2 xy, float qMinZ, float qMaxZ, int vAoSize, int vAoYBase, float2 lotSz)
{
    bool _7913 = xy.x < (-0.449999988079071044921875f);
    bool _7920;
    if (!_7913)
    {
        _7920 = xy.y < (-0.449999988079071044921875f);
    }
    else
    {
        _7920 = _7913;
    }
    bool _7930;
    if (!_7920)
    {
        _7930 = xy.x > (lotSz.x + 0.449999988079071044921875f);
    }
    else
    {
        _7930 = _7920;
    }
    bool _7940;
    if (!_7930)
    {
        _7940 = xy.y > (lotSz.y + 0.449999988079071044921875f);
    }
    else
    {
        _7940 = _7930;
    }
    if (_7940)
    {
        return false;
    }
    int2 cg = clamp(int2(floor(xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
    int y = vAoYBase + cg.y;
    int allMaxB = int((voxelMap.Load(int3(int2(cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _7971 = allMaxB == 0;
    bool _7984;
    if (!_7971)
    {
        _7984 = qMinZ > ((float(allMaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _7984 = _7971;
    }
    if (_7984)
    {
        return false;
    }
    int allMinB = int((voxelMap.Load(int3(int2(vAoSize + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _8003 = allMinB > 0;
    bool _8014;
    if (_8003)
    {
        _8014 = qMaxZ < ((float(allMinB - 1) * 0.125f) - 4.38000011444091796875f);
    }
    else
    {
        _8014 = _8003;
    }
    if (_8014)
    {
        return false;
    }
    int s1MaxB = int((voxelMap.Load(int3(int2((2 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _8034 = s1MaxB == 0;
    bool _8045;
    if (!_8034)
    {
        _8045 = qMinZ > ((float(s1MaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _8045 = _8034;
    }
    if (_8045)
    {
        int upMinB = int((voxelMap.Load(int3(int2((3 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
        bool _8064 = upMinB == 0;
        bool _8075;
        if (!_8064)
        {
            _8075 = qMaxZ < ((float(upMinB - 1) * 0.125f) - 4.38000011444091796875f);
        }
        else
        {
            _8075 = _8064;
        }
        if (_8075)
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
    bool _855 = u.x < 0.2199999988079071044921875f;
    bool _861;
    if (_855)
    {
        _861 = (here & 64) != 0;
    }
    else
    {
        _861 = _855;
    }
    if (_861)
    {
        return true;
    }
    bool _868 = u.y < 0.2199999988079071044921875f;
    bool _874;
    if (_868)
    {
        _874 = (here & 128) != 0;
    }
    else
    {
        _874 = _868;
    }
    if (_874)
    {
        return true;
    }
    bool _881 = u.x > 0.7799999713897705078125f;
    bool _900;
    if (_881)
    {
        int2 param_6 = at + int2(1, 0);
        int param_7 = 4;
        int param_8 = row;
        int2 param_9 = size;
        int param_10 = bandH;
        int param_11 = stories;
        _900 = (maskCatFast(param_6, param_7, param_8, param_9, param_10, param_11) & 64) != 0;
    }
    else
    {
        _900 = _881;
    }
    if (_900)
    {
        return true;
    }
    bool _906 = u.y > 0.7799999713897705078125f;
    bool _925;
    if (_906)
    {
        int2 param_12 = at + int2(0, 1);
        int param_13 = 4;
        int param_14 = row;
        int2 param_15 = size;
        int param_16 = bandH;
        int param_17 = stories;
        _925 = (maskCatFast(param_12, param_13, param_14, param_15, param_16, param_17) & 128) != 0;
    }
    else
    {
        _925 = _906;
    }
    if (_925)
    {
        return true;
    }
    bool _935 = abs(u.x - u.y) >= 0.2199999988079071044921875f;
    bool _946;
    if (_935)
    {
        _946 = abs((u.x + u.y) - 1.0f) >= 0.2199999988079071044921875f;
    }
    else
    {
        _946 = _935;
    }
    if (_946)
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
    bool _7212 = maxR < 0.5f;
    bool _7223;
    if (!_7212)
    {
        _7223 = (maxR - 14.8999996185302734375f) < (kMin - pad);
    }
    else
    {
        _7223 = _7212;
    }
    if (_7223)
    {
        return 0.0f;
    }
    float4 gB = voxelMap.GatherBlue(_voxelMap_sampler, gUv) * 255.0f;
    bool _7236 = gR.x > 0.5f;
    bool _7246;
    if (_7236)
    {
        _7246 = (gR.x - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7246 = _7236;
    }
    bool _7257;
    if (_7246)
    {
        _7257 = (gB.x - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7257 = _7246;
    }
    bool _7260 = gR.y > 0.5f;
    bool _7270;
    if (_7260)
    {
        _7270 = (gR.y - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7270 = _7260;
    }
    bool _7280;
    if (_7270)
    {
        _7280 = (gB.y - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7280 = _7270;
    }
    bool _7283 = gR.z > 0.5f;
    bool _7293;
    if (_7283)
    {
        _7293 = (gR.z - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7293 = _7283;
    }
    bool _7303;
    if (_7293)
    {
        _7303 = (gB.z - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7303 = _7293;
    }
    bool _7306 = gR.w > 0.5f;
    bool _7316;
    if (_7306)
    {
        _7316 = (gR.w - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7316 = _7306;
    }
    bool _7326;
    if (_7316)
    {
        _7326 = (gB.w - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7326 = _7316;
    }
    bool4 cand = bool4(_7257, _7280, _7303, _7326);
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
    float _7558;
    if (f00 == 0)
    {
        _7558 = 0.0f;
    }
    else
    {
        _7558 = smoothstep(-pad, kTop, ((float(f00) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _7558;
    float _7592;
    if (f10 == 0)
    {
        _7592 = 0.0f;
    }
    else
    {
        _7592 = smoothstep(-pad, kTop, ((float(f10) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _7592;
    float _7626;
    if (f01 == 0)
    {
        _7626 = 0.0f;
    }
    else
    {
        _7626 = smoothstep(-pad, kTop, ((float(f01) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _7626;
    float _7660;
    if (f11 == 0)
    {
        _7660 = 0.0f;
    }
    else
    {
        _7660 = smoothstep(-pad, kTop, ((float(f11) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _7660;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float evalHullInterval3D(float3 qSub, float3 halfStepQ, float pad, float kTop, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float2 invVSize)
{
    float2 op0 = float2(((qSub.x - qSub.y) + lotSz.x) * 16.0f, (((qSub.x + qSub.y) * 8.0f) - (qSub.z * 20.0f)) + topMarginHalf);
    bool _7731 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _7741;
    if (!_7731)
    {
        _7741 = op0.x >= float(oSize.x);
    }
    else
    {
        _7741 = _7731;
    }
    bool _7750;
    if (!_7741)
    {
        _7750 = op0.y >= float(halfH);
    }
    else
    {
        _7750 = _7741;
    }
    if (_7750)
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
    bool _7838 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _7848;
    if (!_7838)
    {
        _7848 = op1.x >= float(oSize.x);
    }
    else
    {
        _7848 = _7838;
    }
    bool _7857;
    if (!_7848)
    {
        _7857 = op1.y >= float(halfH);
    }
    else
    {
        _7857 = _7848;
    }
    if (_7857)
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
    float2 _8112 = (-marginPx).xx;
    bool _8114 = any(bool2(op0Mid.x < _8112.x, op0Mid.y < _8112.y));
    bool _8126;
    if (!_8114)
    {
        _8126 = op0Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _8126 = _8114;
    }
    bool _8137;
    if (!_8126)
    {
        _8137 = op0Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _8137 = _8126;
    }
    if (_8137)
    {
        return;
    }
    float3 qBMid = float3(lotSz.y - qMid.y, qMid.x, qMid.z);
    float2 op1Mid = float2(((qBMid.x - qBMid.y) + lotSz.x) * 16.0f, (((qBMid.x + qBMid.y) * 8.0f) - (qBMid.z * 20.0f)) + topMarginHalf);
    float2 _8178 = (-marginPx).xx;
    bool _8180 = any(bool2(op1Mid.x < _8178.x, op1Mid.y < _8178.y));
    bool _8192;
    if (!_8180)
    {
        _8192 = op1Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _8192 = _8180;
    }
    bool _8203;
    if (!_8192)
    {
        _8203 = op1Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _8203 = _8192;
    }
    if (_8203)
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
    bool _6689 = any(bool2(sp.x < 1.0f.xx.x, sp.y < 1.0f.xx.y));
    bool _6699;
    if (!_6689)
    {
        float2 _6696 = scSize - 1.0f.xx;
        _6699 = any(bool2(sp.x >= _6696.x, sp.y >= _6696.y));
    }
    else
    {
        _6699 = _6689;
    }
    if (_6699)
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
    float2 _6816 = (-marginPx).xx;
    bool _6818 = any(bool2(spMid.x < _6816.x, spMid.y < _6816.y));
    bool _6829;
    if (!_6818)
    {
        float2 _6826 = scSize + marginPx.xx;
        _6829 = any(bool2(spMid.x >= _6826.x, spMid.y >= _6826.y));
    }
    else
    {
        _6829 = _6818;
    }
    if (_6829)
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
    bool _6351 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _6361;
    if (!_6351)
    {
        float2 _6358 = wSize - 0.5f.xx;
        _6361 = any(bool2(wp.x >= _6358.x, wp.y >= _6358.y));
    }
    else
    {
        _6361 = _6351;
    }
    if (_6361)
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
    bool _6510 = wpMid.x < (ambient_dynShadowBounds.x - rBound);
    bool _6521;
    if (!_6510)
    {
        _6521 = wpMid.y < (ambient_dynShadowBounds.y - rBound);
    }
    else
    {
        _6521 = _6510;
    }
    bool _6532;
    if (!_6521)
    {
        _6532 = wpMid.x > (ambient_dynShadowBounds.z + rBound);
    }
    else
    {
        _6532 = _6521;
    }
    bool _6543;
    if (!_6532)
    {
        _6543 = wpMid.y > (ambient_dynShadowBounds.w + rBound);
    }
    else
    {
        _6543 = _6532;
    }
    if (_6543)
    {
        return;
    }
    bool _6550 = any(bool2(wpMid.x < (-3.0f).xx.x, wpMid.y < (-3.0f).xx.y));
    bool _6560;
    if (!_6550)
    {
        float2 _6557 = wSize + 3.0f.xx;
        _6560 = any(bool2(wpMid.x >= _6557.x, wpMid.y >= _6557.y));
    }
    else
    {
        _6560 = _6550;
    }
    if (_6560)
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

float3 sunMarchFast(float3 here, float start, float canopyClearZ, float selfSimGuard, float scenerySelfGuard, float ignPhase, float ignAngle, int2 vSize, int stories)
{
    bool hasVoxels = vSize.x > 1;
    float2 invVSize = 1.0f.xx / float2(max(vSize, int2(1, 1)));
    uint _8548_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _8548_dummy_parameter)));
    uint _8553_dummy_parameter;
    float2 scSize = float2(int2(spvTextureSize(sceneryDepthMap, uint(0), _8553_dummy_parameter)));
    bool _8558 = ambient_sceneryShadowView.w > 0.5f;
    bool _8564;
    if (_8558)
    {
        _8564 = scSize.x > 1.5f;
    }
    else
    {
        _8564 = _8558;
    }
    bool hasScenery = _8564;
    uint _8568_dummy_parameter;
    bool hasOverhead = int2(spvTextureSize(overheadMap, uint(0), _8568_dummy_parameter)).x > 1;
    int _8573;
    if (hasVoxels)
    {
        int2 param = vSize;
        _8573 = voxelAoRows(param);
    }
    else
    {
        _8573 = 1;
    }
    int vAoRows = _8573;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _8600 = hasVoxels && (vAoSize > 0);
    bool _8609;
    if (_8600)
    {
        _8609 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _8609 = _8600;
    }
    bool hasColBounds = _8609;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 sLotSz = max(ambient_drift.zw, 1.0f.xx);
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _8636;
    if ((orient & 1) == 0)
    {
        _8636 = ambient_drift.zw;
    }
    else
    {
        _8636 = ambient_drift.wz;
    }
    float2 camLotSz = max(_8636, 1.0f.xx);
    uint _8651_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _8651_dummy_parameter));
    int2 param_1 = mSize;
    int mBandH = indoorBandH(param_1);
    float3 sunDir = ambient_sunLot.xyz;
    float2 sunProj = float2(32.0f * (sunDir.x - sunDir.y), (16.0f * (sunDir.x + sunDir.y)) - (40.0f * sunDir.z));
    float projLen = length(sunProj);
    float2 _8684;
    if (projLen > 0.001000000047497451305389404296875f)
    {
        _8684 = sunProj / projLen.xx;
    }
    else
    {
        _8684 = float2(1.0f, 0.0f);
    }
    float2 sunDirPx = _8684;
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
    bool _8815 = hitsLotRegion && hasVoxels;
    bool _8823;
    if (_8815)
    {
        _8823 = ambient_voxShadowBounds.x <= ambient_voxShadowBounds.z;
    }
    else
    {
        _8823 = _8815;
    }
    bool _8832;
    if (_8823)
    {
        _8832 = ambient_casterZBounds.x <= ambient_casterZBounds.y;
    }
    else
    {
        _8832 = _8823;
    }
    if (_8832)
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
    bool _8914 = hitsLotRegion && hasOverhead;
    bool _8923;
    if (_8914)
    {
        _8923 = ambient_roofShadowBounds.x <= ambient_roofShadowBounds.z;
    }
    else
    {
        _8923 = _8914;
    }
    bool _8931;
    if (_8923)
    {
        _8931 = ambient_casterZBounds.z <= ambient_casterZBounds.w;
    }
    else
    {
        _8931 = _8923;
    }
    if (_8931)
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
    bool _9016;
    if (hitsLotRegion)
    {
        _9016 = ambient_shadowView.w > 0.5f;
    }
    else
    {
        _9016 = hitsLotRegion;
    }
    bool _9024;
    if (_9016)
    {
        _9024 = ambient_dynShadowBounds.x <= ambient_dynShadowBounds.z;
    }
    else
    {
        _9024 = _9016;
    }
    bool hasAnyDynSims = _9024;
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
        bool _9210 = camLotSz.x > 4.5f;
        bool _9216;
        if (_9210)
        {
            _9216 = camLotSz.y > 4.5f;
        }
        else
        {
            _9216 = _9210;
        }
        if (_9216)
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
    float _9274;
    if (tVox.x <= tVox.y)
    {
        _9274 = tVox.x;
    }
    else
    {
        _9274 = 1000000.0f;
    }
    float _9286;
    if (tRoof.x <= tRoof.y)
    {
        _9286 = tRoof.x;
    }
    else
    {
        _9286 = 1000000.0f;
    }
    float _9299;
    if (tSim.x <= tSim.y)
    {
        _9299 = tSim.x;
    }
    else
    {
        _9299 = 1000000.0f;
    }
    float _9311;
    if (tScn.x <= tScn.y)
    {
        _9311 = tScn.x;
    }
    else
    {
        _9311 = 1000000.0f;
    }
    float tEnter = min(min(_9274, _9286), min(_9299, _9311));
    float _9326;
    if (tVox.x <= tVox.y)
    {
        _9326 = tVox.y;
    }
    else
    {
        _9326 = -1000000.0f;
    }
    float _9338;
    if (tRoof.x <= tRoof.y)
    {
        _9338 = tRoof.y;
    }
    else
    {
        _9338 = -1000000.0f;
    }
    float _9351;
    if (tSim.x <= tSim.y)
    {
        _9351 = tSim.y;
    }
    else
    {
        _9351 = -1000000.0f;
    }
    float _9363;
    if (tScn.x <= tScn.y)
    {
        _9363 = tScn.y;
    }
    else
    {
        _9363 = -1000000.0f;
    }
    float tExit = max(max(_9326, _9338), max(_9351, _9363));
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
    bool3 _9453 = (abs(sunDir3.z) < 0.920000016689300537109375f).xxx;
    float3 refAxis = float3(_9453.x ? float3(0.0f, 0.0f, 1.0f).x : float3(1.0f, 0.0f, 0.0f).x, _9453.y ? float3(0.0f, 0.0f, 1.0f).y : float3(1.0f, 0.0f, 0.0f).y, _9453.z ? float3(0.0f, 0.0f, 1.0f).z : float3(1.0f, 0.0f, 0.0f).z);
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
    int _10284;
    float _10305;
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
        bool _9586 = tRoof.x <= tRoof.y;
        bool _9593;
        if (_9586)
        {
            _9593 = tNext >= tRoof.x;
        }
        else
        {
            _9593 = _9586;
        }
        bool _9600;
        if (_9593)
        {
            _9600 = t <= tRoof.y;
        }
        else
        {
            _9600 = _9593;
        }
        bool inRoof = _9600;
        bool _9606 = tVox.x <= tVox.y;
        bool _9613;
        if (_9606)
        {
            _9613 = tNext >= tVox.x;
        }
        else
        {
            _9613 = _9606;
        }
        bool _9620;
        if (_9613)
        {
            _9620 = t <= tVox.y;
        }
        else
        {
            _9620 = _9613;
        }
        bool inVox = _9620;
        bool _9626 = tSim.x <= tSim.y;
        bool _9633;
        if (_9626)
        {
            _9633 = tNext >= tSim.x;
        }
        else
        {
            _9633 = _9626;
        }
        bool _9640;
        if (_9633)
        {
            _9640 = t <= tSim.y;
        }
        else
        {
            _9640 = _9633;
        }
        bool inSim = _9640;
        bool _9646 = tCore.x <= tCore.y;
        bool _9653;
        if (_9646)
        {
            _9653 = t >= tCore.x;
        }
        else
        {
            _9653 = _9646;
        }
        bool _9660;
        if (_9653)
        {
            _9660 = tNext <= tCore.y;
        }
        else
        {
            _9660 = _9653;
        }
        bool insideCore = _9660;
        bool _9666 = tScn.x <= tScn.y;
        bool _9673;
        if (_9666)
        {
            _9673 = tNext >= tScn.x;
        }
        else
        {
            _9673 = _9666;
        }
        bool _9680;
        if (_9673)
        {
            _9680 = t <= tScn.y;
        }
        else
        {
            _9680 = _9673;
        }
        bool inScn = _9680 && (!insideCore);
        if ((((!inRoof) && (!inVox)) && (!inSim)) && (!inScn))
        {
            float nextEnter = 1000000.0f;
            bool _9702 = tVox.x <= tVox.y;
            bool _9709;
            if (_9702)
            {
                _9709 = tVox.x > tNext;
            }
            else
            {
                _9709 = _9702;
            }
            if (_9709)
            {
                nextEnter = min(nextEnter, tVox.x);
            }
            bool _9720 = tRoof.x <= tRoof.y;
            bool _9727;
            if (_9720)
            {
                _9727 = tRoof.x > tNext;
            }
            else
            {
                _9727 = _9720;
            }
            if (_9727)
            {
                nextEnter = min(nextEnter, tRoof.x);
            }
            bool _9738 = tSim.x <= tSim.y;
            bool _9745;
            if (_9738)
            {
                _9745 = tSim.x > tNext;
            }
            else
            {
                _9745 = _9738;
            }
            if (_9745)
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
                    bool _9778;
                    if (insideCore)
                    {
                        _9778 = tCore.y <= tScn.y;
                    }
                    else
                    {
                        _9778 = insideCore;
                    }
                    bool _9785;
                    if (_9778)
                    {
                        _9785 = tCore.y > tNext;
                    }
                    else
                    {
                        _9785 = _9778;
                    }
                    if (_9785)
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
        bool _9843;
        if (inRoof)
        {
            _9843 = max(qPrev.z, q.z) >= minCanopyZ;
        }
        else
        {
            _9843 = inRoof;
        }
        bool activeRoof = _9843;
        bool _9853 = (((!activeRoof) && (!inSim)) && (!inScn)) && hasColBounds;
        bool _9859;
        if (_9853)
        {
            _9859 = qPrev.x >= 0.0f;
        }
        else
        {
            _9859 = _9853;
        }
        bool _9865;
        if (_9859)
        {
            _9865 = qPrev.y >= 0.0f;
        }
        else
        {
            _9865 = _9859;
        }
        bool _9873;
        if (_9865)
        {
            _9873 = qPrev.x < sLotSz.x;
        }
        else
        {
            _9873 = _9865;
        }
        bool _9881;
        if (_9873)
        {
            _9881 = qPrev.y < sLotSz.y;
        }
        else
        {
            _9881 = _9873;
        }
        if (_9881)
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
                    bool _9948 = tRoof.x <= tRoof.y;
                    bool _9955;
                    if (_9948)
                    {
                        _9955 = tRoof.y > t;
                    }
                    else
                    {
                        _9955 = _9948;
                    }
                    if (_9955)
                    {
                        float tRoofActive = max(tRoof.x, (minCanopyZ - here.z) / max(sunDir.z, 9.9999997473787516355514526367188e-05f));
                        if (tRoofActive > t)
                        {
                            tTarget = min(tTarget, tRoofActive);
                        }
                    }
                    bool _9982 = tSim.x <= tSim.y;
                    bool _9989;
                    if (_9982)
                    {
                        _9989 = tSim.x > t;
                    }
                    else
                    {
                        _9989 = _9982;
                    }
                    if (_9989)
                    {
                        tTarget = min(tTarget, tSim.x);
                    }
                    if (tScn.x <= tScn.y)
                    {
                        if (tScn.x > t)
                        {
                            tTarget = min(tTarget, tScn.x);
                        }
                        bool _10020;
                        if (insideCore)
                        {
                            _10020 = tCore.y > t;
                        }
                        else
                        {
                            _10020 = insideCore;
                        }
                        if (_10020)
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
        float distFade = (1.0f - smoothstep(maxReach * 0.86000001430511474609375f, maxReach, tMid)) * startFade;
        float prevVis = min(roofLit, min(dot(laneLit, 0.25f.xxxx), 0.5f * (simLaneLit.x + simLaneLit.y)));
        bool _10112;
        if (inRoof)
        {
            _10112 = max(qPrev.z, q.z) >= minCanopyZ;
        }
        else
        {
            _10112 = inRoof;
        }
        if (_10112)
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
        bool _10143 = roofLit > 0.004999999888241291046142578125f;
        bool _10151;
        if (_10143)
        {
            _10151 = (inVox || inSim) || inScn;
        }
        else
        {
            _10151 = _10143;
        }
        if (_10151 && (relZPrev <= maxVoxelH))
        {
            float3 dQ = sunDir * stepLen;
            float rTiles = clamp(0.017999999225139617919921875f + (0.026000000536441802978515625f * tMid), 0.017999999225139617919921875f, 0.25f);
            if (inVox)
            {
                bool _10174 = !hasColBounds;
                bool _10200;
                if (!_10174)
                {
                    float2 param_121 = qMid.xy;
                    float param_122 = min(qPrev.z, q.z);
                    float param_123 = max(qPrev.z, q.z);
                    int param_124 = vAoSize;
                    int param_125 = vAoYBase;
                    float2 param_126 = sLotSz;
                    _10200 = voxelColumnOverlap(param_121, param_122, param_123, param_124, param_125, param_126);
                }
                else
                {
                    _10200 = _10174;
                }
                bool checkHull = _10200;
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
                                _10284 = qBaseCode0;
                            }
                            else
                            {
                                int2 param_139 = qCell;
                                int param_140 = 1;
                                int param_141 = qRow;
                                int2 param_142 = mSize;
                                int param_143 = mBandH;
                                int param_144 = stories;
                                _10284 = maskCatFast(param_139, param_140, param_141, param_142, param_143, param_144);
                            }
                            int rCode = _10284;
                            if (rCode != 0)
                            {
                                _10305 = (ambient_contact.w + (float(qRow) * 2.9500000476837158203125f)) + (float(rCode - 1) / 8.0f);
                            }
                            else
                            {
                                _10305 = qBase0 + (float(qRow) * 2.9500000476837158203125f);
                            }
                            float qFloorH = _10305;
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
                float simGate = smoothstep(selfSimGuard, selfSimGuard + 0.2199999988079071044921875f, tMid) * distFade;
                float rSimPx = clamp(0.3499999940395355224609375f + (0.4799999892711639404296875f * tMid), 0.3499999940395355224609375f, 2.599999904632568359375f) * wScale;
                float3 param_170 = qMid;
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
    float _10567;
    if (blockerW > 9.9999997473787516355514526367188e-05f)
    {
        _10567 = blockerTSum / blockerW;
    }
    else
    {
        _10567 = 0.0f;
    }
    float avgBlockerT = _10567;
    return float3(combined, combined, avgBlockerT);
}

void frag_main()
{
    float _10956;
    if (ambient_extent.w > 0.5f)
    {
        _10956 = ambient_extent.w;
    }
    else
    {
        _10956 = 1.0f;
    }
    float ambScale = _10956;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _10979 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _10990;
    if (!_10979)
    {
        _10990 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _10990 = _10979;
    }
    bool _10997;
    if (!_10990)
    {
        _10997 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _10997 = _10990;
    }
    bool _11004;
    if (!_10997)
    {
        _11004 = ambient_params.z <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _11004 = _10997;
    }
    if (_11004)
    {
        color = float4(1.0f, 0.0f, 1.0f, 0.0f);
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 pixel = float2(fullPx) + 0.5f.xx;
    float2 param_2 = pixel;
    float4 centre = positionAt(param_2);
    bool _11037 = centre.w > 0.25f;
    bool _11043;
    if (_11037)
    {
        _11043 = centre.w < 0.75f;
    }
    else
    {
        _11043 = _11037;
    }
    bool _11057;
    if (_11043)
    {
        _11057 = int((builtSurfaceMap.Load(int3(int2(pixel), 0)).w * 4.0f) + 0.5f) == 2;
    }
    else
    {
        _11057 = _11043;
    }
    bool builtMeshFace = _11057;
    if (centre.w > 0.75f)
    {
        color = float4(1.0f, 0.0f, 1.0f, 0.0f);
        return;
    }
    float scale = ambient_view.z;
    uint _11071_dummy_parameter;
    float4 _11074;
    if (int2(spvTextureSize(liftMap, uint(0), _11071_dummy_parameter)).x > 1)
    {
        _11074 = liftMap.Load(int3(fullPx, 0));
    }
    else
    {
        _11074 = 0.0f.xxxx;
    }
    float4 lift = _11074;
    bool onSnow = lift.z > 0.5f;
    float _11090;
    if (builtMeshFace)
    {
        _11090 = groundMap.Load(int3(fullPx, 0)).x - (0.0030000000260770320892333984375f * ambient_view.w);
    }
    else
    {
        float _11104;
        if (onSnow)
        {
            _11104 = depthMap.Load(int3(fullPx, 0)).x;
        }
        else
        {
            int2 param_3 = fullPx;
            float param_4 = depthMap.Load(int3(fullPx, 0)).x;
            float param_5 = scale;
            int2 param_6 = limitPx;
            _11104 = closeSpritePinholesDepth(param_3, param_4, param_5, param_6);
        }
        _11090 = _11104;
    }
    float closedCentreDepth = _11090;
    if (closedCentreDepth < 1.0f)
    {
        centre.z = ((0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f) * 27.7128124237060546875f;
        centre.w = 0.0f;
    }
    float3 p = centre.xyz;
    uint _11144_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _11144_dummy_parameter));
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
    bool _11161 = centre.w > 0.25f;
    bool _11167;
    if (_11161)
    {
        _11167 = lift.w <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _11167 = _11161;
    }
    float3 hereSurf;
    if (_11167)
    {
        float gKey = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
        float2 param_7 = p.xy;
        float param_8 = gKey;
        bool param_9 = true;
        float2 param_10 = ambient_frame.xy;
        hereSurf = lotPoint(param_7, param_8, param_9, param_10);
        if (onSnow)
        {
            hereSurf += (float3(1.25f, 1.25f, 1.0f) * lift.y);
        }
    }
    else
    {
        bool hasVertGrad = true;
        bool isSprite = centre.w < 0.25f;
        float _11211;
        if (isSprite)
        {
            _11211 = clamp(2.599999904632568359375f * scale, max(2.599999904632568359375f, ambScale * 1.35000002384185791015625f), max(5.5f, 2.599999904632568359375f * scale));
        }
        else
        {
            _11211 = clamp(1.75f * scale, max(1.75f, ambScale), max(4.0f, 1.75f * scale));
        }
        float _step = _11211;
        float maxCont = max(3.5f, (1.35000002384185791015625f * _step) / max(scale, 0.25f));
        float2 param_11 = pixel - float2(_step, 0.0f);
        float4 leftP = positionAt(param_11);
        float2 param_12 = pixel + float2(_step, 0.0f);
        float4 rightP = positionAt(param_12);
        float2 param_13 = pixel - float2(0.0f, _step);
        float4 upP = positionAt(param_13);
        float2 param_14 = pixel + float2(0.0f, _step);
        float4 downP = positionAt(param_14);
        float3 left = leftP.xyz;
        float3 right = rightP.xyz;
        float3 up = upP.xyz;
        float3 down = downP.xyz;
        bool _11287 = leftP.w < 0.75f;
        bool _11295;
        if (_11287)
        {
            _11295 = (leftP.w < 0.25f) == isSprite;
        }
        else
        {
            _11295 = _11287;
        }
        bool _11306;
        if (_11295)
        {
            _11306 = abs(p.z - left.z) < maxCont;
        }
        else
        {
            _11306 = _11295;
        }
        bool lOk = _11306;
        bool _11310 = rightP.w < 0.75f;
        bool _11318;
        if (_11310)
        {
            _11318 = (rightP.w < 0.25f) == isSprite;
        }
        else
        {
            _11318 = _11310;
        }
        bool _11329;
        if (_11318)
        {
            _11329 = abs(right.z - p.z) < maxCont;
        }
        else
        {
            _11329 = _11318;
        }
        bool rOk = _11329;
        bool _11333 = upP.w < 0.75f;
        bool _11341;
        if (_11333)
        {
            _11341 = (upP.w < 0.25f) == isSprite;
        }
        else
        {
            _11341 = _11333;
        }
        bool _11352;
        if (_11341)
        {
            _11352 = abs(p.z - up.z) < maxCont;
        }
        else
        {
            _11352 = _11341;
        }
        bool uOk = _11352;
        bool _11356 = downP.w < 0.75f;
        bool _11364;
        if (_11356)
        {
            _11364 = (downP.w < 0.25f) == isSprite;
        }
        else
        {
            _11364 = _11356;
        }
        bool _11375;
        if (_11364)
        {
            _11375 = abs(down.z - p.z) < maxCont;
        }
        else
        {
            _11375 = _11364;
        }
        bool dOk = _11375;
        float creaseTol = max(2.2000000476837158203125f, (0.550000011920928955078125f * _step) / max(scale, 0.25f));
        float dLx = p.z - left.z;
        float dRx = right.z - p.z;
        float dUy = p.z - up.z;
        float dDy = down.z - p.z;
        bool _11410 = lOk && rOk;
        bool _11419;
        if (_11410)
        {
            _11419 = abs(dRx - dLx) < creaseTol;
        }
        else
        {
            _11419 = _11410;
        }
        bool _11427;
        if (_11419)
        {
            _11427 = (dRx * dLx) >= (-0.0500000007450580596923828125f);
        }
        else
        {
            _11427 = _11419;
        }
        bool xSmooth = _11427;
        bool _11431 = uOk && dOk;
        bool _11440;
        if (_11431)
        {
            _11440 = abs(dDy - dUy) < creaseTol;
        }
        else
        {
            _11440 = _11431;
        }
        bool _11447;
        if (_11440)
        {
            _11447 = (dDy * dUy) >= (-0.0500000007450580596923828125f);
        }
        else
        {
            _11447 = _11440;
        }
        bool ySmooth = _11447;
        float3 _11450;
        if (xSmooth)
        {
            _11450 = (right - left) * 0.5f;
        }
        else
        {
            float3 _11459;
            if (lOk)
            {
                _11459 = p - left;
            }
            else
            {
                float3 _11467;
                if (rOk)
                {
                    _11467 = right - p;
                }
                else
                {
                    _11467 = float3(_step / max(scale, 0.25f), 0.0f, 0.0f);
                }
                _11459 = _11467;
            }
            _11450 = _11459;
        }
        float3 dx = _11450;
        float3 _11484;
        if (ySmooth)
        {
            _11484 = (down - up) * 0.5f;
        }
        else
        {
            float3 _11493;
            if (uOk)
            {
                _11493 = p - up;
            }
            else
            {
                float3 _11501;
                if (dOk)
                {
                    _11501 = down - p;
                }
                else
                {
                    _11501 = float3(0.0f, _step / max(scale, 0.25f), 0.0f);
                }
                _11493 = _11501;
            }
            _11484 = _11493;
        }
        float3 dy = _11484;
        float fineStep = max(1.0f, ambScale);
        bool _11523 = (!lOk) && (!rOk);
        bool _11530;
        if (_11523)
        {
            _11530 = _step > (fineStep + 0.5f);
        }
        else
        {
            _11530 = _11523;
        }
        if (_11530)
        {
            float fineMaxCont = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
            float2 param_15 = pixel - float2(fineStep, 0.0f);
            float4 lfP = positionAt(param_15);
            float2 param_16 = pixel + float2(fineStep, 0.0f);
            float4 rfP = positionAt(param_16);
            bool _11558 = lfP.w < 0.75f;
            bool _11566;
            if (_11558)
            {
                _11566 = (lfP.w < 0.25f) == isSprite;
            }
            else
            {
                _11566 = _11558;
            }
            bool _11577;
            if (_11566)
            {
                _11577 = abs(p.z - lfP.z) < fineMaxCont;
            }
            else
            {
                _11577 = _11566;
            }
            bool lfOk = _11577;
            bool _11581 = rfP.w < 0.75f;
            bool _11589;
            if (_11581)
            {
                _11589 = (rfP.w < 0.25f) == isSprite;
            }
            else
            {
                _11589 = _11581;
            }
            bool _11600;
            if (_11589)
            {
                _11600 = abs(rfP.z - p.z) < fineMaxCont;
            }
            else
            {
                _11600 = _11589;
            }
            bool rfOk = _11600;
            if (lfOk || rfOk)
            {
                float3 _11609;
                if (lfOk && rfOk)
                {
                    _11609 = (rfP.xyz - lfP.xyz) * 0.5f;
                }
                else
                {
                    float3 _11620;
                    if (lfOk)
                    {
                        _11620 = p - lfP.xyz;
                    }
                    else
                    {
                        _11620 = rfP.xyz - p;
                    }
                    _11609 = _11620;
                }
                dx = _11609;
            }
        }
        hasVertGrad = uOk || dOk;
        bool _11641 = (!uOk) && (!dOk);
        bool _11648;
        if (_11641)
        {
            _11648 = _step > (fineStep + 0.5f);
        }
        else
        {
            _11648 = _11641;
        }
        if (_11648)
        {
            float fineMaxCont_1 = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
            float2 param_17 = pixel - float2(0.0f, fineStep);
            float4 ufP = positionAt(param_17);
            float2 param_18 = pixel + float2(0.0f, fineStep);
            float4 dfP = positionAt(param_18);
            bool _11675 = ufP.w < 0.75f;
            bool _11689;
            if (_11675)
            {
                bool _11680 = ufP.w < 0.75f;
                bool _11686;
                if (_11680)
                {
                    _11686 = ufP.w < 0.25f;
                }
                else
                {
                    _11686 = _11680;
                }
                _11689 = _11686 == isSprite;
            }
            else
            {
                _11689 = _11675;
            }
            bool _11700;
            if (_11689)
            {
                _11700 = abs(p.z - ufP.z) < fineMaxCont_1;
            }
            else
            {
                _11700 = _11689;
            }
            bool ufOk = _11700;
            bool _11704 = dfP.w < 0.75f;
            bool _11718;
            if (_11704)
            {
                bool _11709 = dfP.w < 0.75f;
                bool _11715;
                if (_11709)
                {
                    _11715 = dfP.w < 0.25f;
                }
                else
                {
                    _11715 = _11709;
                }
                _11718 = _11715 == isSprite;
            }
            else
            {
                _11718 = _11704;
            }
            bool _11729;
            if (_11718)
            {
                _11729 = abs(dfP.z - p.z) < fineMaxCont_1;
            }
            else
            {
                _11729 = _11718;
            }
            bool dfOk = _11729;
            hasVertGrad = ufOk || dfOk;
            if (hasVertGrad)
            {
                float3 _11739;
                if (ufOk && dfOk)
                {
                    _11739 = (dfP.xyz - ufP.xyz) * 0.5f;
                }
                else
                {
                    float3 _11750;
                    if (ufOk)
                    {
                        _11750 = p - ufP.xyz;
                    }
                    else
                    {
                        _11750 = dfP.xyz - p;
                    }
                    _11739 = _11750;
                }
                dy = _11739;
            }
        }
        if (isSprite)
        {
            float step2 = _step * 2.0f;
            float maxCont2 = max(6.0f, (1.5499999523162841796875f * step2) / max(scale, 0.25f));
            float2 param_19 = pixel - float2(step2, 0.0f);
            float4 l2P = positionAt(param_19);
            float2 param_20 = pixel + float2(step2, 0.0f);
            float4 r2P = positionAt(param_20);
            float2 param_21 = pixel - float2(0.0f, step2);
            float4 u2P = positionAt(param_21);
            float2 param_22 = pixel + float2(0.0f, step2);
            float4 d2P = positionAt(param_22);
            float3 l2 = l2P.xyz;
            float3 r2 = r2P.xyz;
            float3 u2 = u2P.xyz;
            float3 d2 = d2P.xyz;
            bool _11825;
            if (lOk)
            {
                _11825 = l2P.w < 0.25f;
            }
            else
            {
                _11825 = lOk;
            }
            bool _11836;
            if (_11825)
            {
                _11836 = abs(left.z - l2.z) < maxCont;
            }
            else
            {
                _11836 = _11825;
            }
            bool _11847;
            if (_11836)
            {
                _11847 = abs(p.z - l2.z) < maxCont2;
            }
            else
            {
                _11847 = _11836;
            }
            bool _11864;
            if (_11847)
            {
                _11864 = abs((p.z - left.z) - (left.z - l2.z)) < creaseTol;
            }
            else
            {
                _11864 = _11847;
            }
            bool l2Ok = _11864;
            bool _11872;
            if (rOk)
            {
                _11872 = r2P.w < 0.25f;
            }
            else
            {
                _11872 = rOk;
            }
            bool _11883;
            if (_11872)
            {
                _11883 = abs(r2.z - right.z) < maxCont;
            }
            else
            {
                _11883 = _11872;
            }
            bool _11894;
            if (_11883)
            {
                _11894 = abs(r2.z - p.z) < maxCont2;
            }
            else
            {
                _11894 = _11883;
            }
            bool _11911;
            if (_11894)
            {
                _11911 = abs((r2.z - right.z) - (right.z - p.z)) < creaseTol;
            }
            else
            {
                _11911 = _11894;
            }
            bool r2Ok = _11911;
            bool _11919;
            if (uOk)
            {
                _11919 = u2P.w < 0.25f;
            }
            else
            {
                _11919 = uOk;
            }
            bool _11930;
            if (_11919)
            {
                _11930 = abs(up.z - u2.z) < maxCont;
            }
            else
            {
                _11930 = _11919;
            }
            bool _11941;
            if (_11930)
            {
                _11941 = abs(p.z - u2.z) < maxCont2;
            }
            else
            {
                _11941 = _11930;
            }
            bool _11958;
            if (_11941)
            {
                _11958 = abs((p.z - up.z) - (up.z - u2.z)) < creaseTol;
            }
            else
            {
                _11958 = _11941;
            }
            bool u2Ok = _11958;
            bool _11966;
            if (dOk)
            {
                _11966 = d2P.w < 0.25f;
            }
            else
            {
                _11966 = dOk;
            }
            bool _11977;
            if (_11966)
            {
                _11977 = abs(d2.z - down.z) < maxCont;
            }
            else
            {
                _11977 = _11966;
            }
            bool _11988;
            if (_11977)
            {
                _11988 = abs(d2.z - p.z) < maxCont2;
            }
            else
            {
                _11988 = _11977;
            }
            bool _12005;
            if (_11988)
            {
                _12005 = abs((d2.z - down.z) - (down.z - p.z)) < creaseTol;
            }
            else
            {
                _12005 = _11988;
            }
            bool d2Ok = _12005;
            if ((xSmooth && l2Ok) && r2Ok)
            {
                dx = (r2 - l2) * 0.25f;
            }
            else
            {
                if (((!xSmooth) && lOk) && rOk)
                {
                    float _12028;
                    if (l2Ok)
                    {
                        _12028 = abs((p.z - left.z) - (left.z - l2.z));
                    }
                    else
                    {
                        _12028 = 10000.0f;
                    }
                    float errL = _12028;
                    float _12048;
                    if (r2Ok)
                    {
                        _12048 = abs((r2.z - right.z) - (right.z - p.z));
                    }
                    else
                    {
                        _12048 = 10000.0f;
                    }
                    float errR = _12048;
                    float3 _12068;
                    if (errR < errL)
                    {
                        float3 _12072;
                        if (r2Ok)
                        {
                            _12072 = (r2 - p) * 0.5f;
                        }
                        else
                        {
                            _12072 = right - p;
                        }
                        _12068 = _12072;
                    }
                    else
                    {
                        float3 _12086;
                        if (l2Ok)
                        {
                            _12086 = (p - l2) * 0.5f;
                        }
                        else
                        {
                            _12086 = p - left;
                        }
                        _12068 = _12086;
                    }
                    dx = _12068;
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
                    float _12121;
                    if (u2Ok)
                    {
                        _12121 = abs((p.z - up.z) - (up.z - u2.z));
                    }
                    else
                    {
                        _12121 = 10000.0f;
                    }
                    float errU = _12121;
                    float _12140;
                    if (d2Ok)
                    {
                        _12140 = abs((d2.z - down.z) - (down.z - p.z));
                    }
                    else
                    {
                        _12140 = 10000.0f;
                    }
                    float errD = _12140;
                    float3 _12160;
                    if (errD < errU)
                    {
                        float3 _12164;
                        if (d2Ok)
                        {
                            _12164 = (d2 - p) * 0.5f;
                        }
                        else
                        {
                            _12164 = down - p;
                        }
                        _12160 = _12164;
                    }
                    else
                    {
                        float3 _12178;
                        if (u2Ok)
                        {
                            _12178 = (p - u2) * 0.5f;
                        }
                        else
                        {
                            _12178 = p - up;
                        }
                        _12160 = _12178;
                    }
                    dy = _12160;
                }
            }
        }
        float3 rawCross = cross(dy, dx);
        float rawLen = length(rawCross);
        float3 _12201;
        if (rawLen > 9.9999997473787516355514526367188e-06f)
        {
            _12201 = rawCross / rawLen.xxx;
        }
        else
        {
            _12201 = float3(0.0f, 0.0f, 1.0f);
        }
        float3 n = _12201;
        if (n.z < 0.0f)
        {
            n = -n;
        }
        float3 nSurf = n;
        float3 _12223;
        if (centre.w > 0.25f)
        {
            _12223 = n;
        }
        else
        {
            _12223 = normalize(lerp(n, float3(0.0f, 0.0f, 1.0f), 0.25f.xxx));
        }
        float3 normal = _12223;
        float _12237;
        if (centre.w < 0.25f)
        {
            _12237 = (0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f;
        }
        else
        {
            _12237 = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
        }
        float key = _12237;
        float2 param_23 = p.xy;
        float param_24 = key;
        bool param_25 = centre.w > 0.25f;
        float2 param_26 = ambient_frame.xy;
        float3 here = lotPoint(param_23, param_24, param_25, param_26);
        float riseHere;
        if (centre.w > 0.25f)
        {
            riseHere = 0.0f;
        }
        else
        {
            uint _12279_dummy_parameter;
            if (int2(spvTextureSize(overheadMap, uint(0), _12279_dummy_parameter)).x > 1)
            {
                float2 param_27 = pixel;
                float gAtHere = groundAt(param_27);
                float _12291;
                if (gAtHere > (-10000.0f))
                {
                    float2 param_28 = p.xy;
                    float param_29 = gAtHere / 27.7128124237060546875f;
                    bool param_30 = true;
                    float2 param_31 = ambient_frame.xy;
                    _12291 = lotPoint(param_28, param_29, param_30, param_31).z;
                }
                else
                {
                    float2 param_32 = here.xy;
                    float param_33 = ambient_contact.w;
                    _12291 = terrainBaseClamped(param_32, param_33);
                }
                float fallbackBaseZ = _12291;
                float2 param_34 = here.xy;
                float param_35 = fallbackBaseZ;
                float groundBaseZ = terrainBaseAt(param_34, param_35);
                riseHere = max(0.0f, here.z - groundBaseZ) * 40.0f;
            }
            else
            {
                float2 param_36 = pixel;
                bool _12333 = groundAt(param_36) < (-10000.0f);
                bool _12342;
                if (!_12333)
                {
                    float2 param_37 = pixel + float2(0.0f, 4.0f);
                    _12342 = groundAt(param_37) < (-10000.0f);
                }
                else
                {
                    _12342 = _12333;
                }
                float _12343;
                if (_12342)
                {
                    _12343 = max(20.0f, (here.z - ambient_contact.w) * 40.0f);
                }
                else
                {
                    float2 param_38 = pixel;
                    float param_39 = p.z;
                    _12343 = riseAt(param_38, param_39);
                }
                riseHere = _12343;
            }
        }
        float _12371;
        if ((centre.w > 0.25f) || (riseHere >= 6.0f))
        {
            _12371 = 1.0f;
        }
        else
        {
            float2 param_40 = pixel;
            float param_41 = here.z;
            float param_42 = scale;
            _12371 = spriteFlatness(param_40, param_41, param_42);
        }
        float onGround = (1.0f - smoothstep(2.0f, 6.0f, riseHere)) * _12371;
        if (onSnow)
        {
            here += (float3(1.25f, 1.25f, 1.0f) * lift.y);
            onGround = 1.0f;
        }
        int2 hereCell = int2(floor(here.xy + ambient_frame.w.xx));
        int2 param_43 = hereCell;
        int param_44 = 0;
        float param_45 = here.z;
        float hereBase0 = floorAt(param_43, param_44, param_45);
        int candUpperRow = clamp(int(floor(((here.z - hereBase0) / 2.9500000476837158203125f) + 0.5f)), 1, max(1, (storiesCount - 1)));
        float _12427;
        if (candUpperRow < storiesCount)
        {
            int2 param_46 = hereCell;
            int param_47 = candUpperRow;
            float param_48 = -100.0f;
            _12427 = floorAt(param_46, param_47, param_48);
        }
        else
        {
            _12427 = -100.0f;
        }
        float floor2Z = _12427;
        float _12443;
        if (floor2Z > (-50.0f))
        {
            _12443 = (1.0f - smoothstep(0.07999999821186065673828125f, 0.2199999988079071044921875f, abs(here.z - floor2Z))) * smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
        }
        else
        {
            _12443 = 0.0f;
        }
        float onLevel2Floor = _12443;
        float _12465;
        if (floor2Z > (-50.0f))
        {
            _12465 = floor2Z;
        }
        else
        {
            float _12473;
            if (candUpperRow < storiesCount)
            {
                _12473 = hereBase0 + (float(candUpperRow) * 2.9500000476837158203125f);
            }
            else
            {
                _12473 = -100.0f;
            }
            _12465 = _12473;
        }
        float seamZ = _12465;
        float rimKeyShift = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f))) * 0.100000001490116119384765625f;
        float4 built = builtSurfaceMap.Load(int3(int2(pixel), 0));
        int _12502;
        if ((centre.w < 0.25f) && (!onSnow))
        {
            _12502 = int((built.w * 4.0f) + 0.5f);
        }
        else
        {
            _12502 = 0;
        }
        int builtKind = _12502;
        float slabRim = 0.0f;
        float slabDz = 0.0f;
        bool _12521 = ((builtKind == 0) || (builtKind == 1)) && (!onSnow);
        bool _12527;
        if (_12521)
        {
            _12527 = centre.w < 0.25f;
        }
        else
        {
            _12527 = _12521;
        }
        bool _12530 = _12527 && (seamZ > (-50.0f));
        bool _12538;
        if (_12530)
        {
            _12538 = here.z >= (seamZ - 0.0599999986588954925537109375f);
        }
        else
        {
            _12538 = _12530;
        }
        bool _12547;
        if (_12538)
        {
            _12547 = here.z <= (seamZ + 0.23999999463558197021484375f);
        }
        else
        {
            _12547 = _12538;
        }
        if (_12547)
        {
            float rimStep = max(max(4.0f, ambScale * 1.75f), ((max(0.0f, here.z - seamZ) * 40.0f) + 6.5f) * scale);
            float2 param_49 = pixel + float2(0.0f, rimStep);
            float4 belowP = positionAt(param_49);
            bool dropsBelow = belowP.w >= 0.25f;
            if (!dropsBelow)
            {
                float2 param_50 = belowP.xy;
                float param_51 = belowP.z / 27.7128124237060546875f;
                bool param_52 = false;
                float2 param_53 = ambient_frame.xy;
                float3 belowLot = lotPoint(param_50, param_51, param_52, param_53);
                dropsBelow = belowLot.z < (seamZ - 0.070000000298023223876953125f);
            }
            if (dropsBelow)
            {
                float testDz = max(0.0f, (seamZ + 0.180000007152557373046875f) - here.z);
                float3 param_54 = here + float3(0.0f, 0.0f, testDz);
                float2 param_55 = p.xy - float2(0.0f, 40.0f * testDz);
                float param_56 = (key - rimKeyShift) + (0.800000011920928955078125f * testDz);
                float param_57 = 0.0f;
                float3 param_58;
                float2 param_59;
                float _12635 = matchArchWall(param_54, param_55, param_56, param_57, param_58, param_59);
                float3 tmpPos = param_58;
                float2 tmpN = param_59;
                float rimWall = _12635;
                if (rimWall > 0.5f)
                {
                    slabRim = 1.0f;
                    slabDz = testDz;
                }
            }
        }
        onLevel2Floor *= (1.0f - slabRim);
        onFlatFloor = max(onGround, onLevel2Floor);
        bool _12653 = centre.w < 0.25f;
        bool _12662;
        if (_12653)
        {
            uint _12659_dummy_parameter;
            _12662 = int2(spvTextureSize(simMaskMap, uint(0), _12659_dummy_parameter)).x > 1;
        }
        else
        {
            _12662 = _12653;
        }
        float _12663;
        if (_12662)
        {
            _12663 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x;
        }
        else
        {
            _12663 = 0.0f;
        }
        float simMaskVal = _12663;
        onDynamicSim = smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, simMaskVal);
        uint _12680_dummy_parameter;
        bool _12688 = ((int2(spvTextureSize(simMaskMap, uint(0), _12680_dummy_parameter)).x <= 1) && (onDynamicSim < 0.9900000095367431640625f)) && hasVoxels;
        bool _12694;
        if (_12688)
        {
            _12694 = ambient_shadowView.w > 0.5f;
        }
        else
        {
            _12694 = _12688;
        }
        bool _12700;
        if (_12694)
        {
            _12700 = centre.w < 0.25f;
        }
        else
        {
            _12700 = _12694;
        }
        if (_12700)
        {
            float2 wpSelf = ambient_shadowView.xy + (p.xy * ambient_shadowView.z);
            bool _12717 = wpSelf.x >= ambient_dynShadowBounds.x;
            bool _12725;
            if (_12717)
            {
                _12725 = wpSelf.y >= ambient_dynShadowBounds.y;
            }
            else
            {
                _12725 = _12717;
            }
            bool _12733;
            if (_12725)
            {
                _12733 = wpSelf.x <= ambient_dynShadowBounds.z;
            }
            else
            {
                _12733 = _12725;
            }
            bool _12741;
            if (_12733)
            {
                _12741 = wpSelf.y <= ambient_dynShadowBounds.w;
            }
            else
            {
                _12741 = _12733;
            }
            if (_12741)
            {
                uint _12747_dummy_parameter;
                float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _12747_dummy_parameter)));
                bool _12751 = all(bool2(wpSelf.x >= 0.0f.xx.x, wpSelf.y >= 0.0f.xx.y));
                bool _12758;
                if (_12751)
                {
                    _12758 = all(bool2(wpSelf.x < wSize.x, wpSelf.y < wSize.y));
                }
                else
                {
                    _12758 = _12751;
                }
                if (_12758)
                {
                    float wSelf = worldDepthMap.Load(int3(clamp(int2(floor(wpSelf)), int2(0, 0), int2(wSize) - int2(1, 1)), 0)).x;
                    bool _12775 = wSelf < 0.99989998340606689453125f;
                    bool _12785;
                    if (_12775)
                    {
                        _12785 = abs(((0.62000000476837158203125f - wSelf) / 0.0030000000260770320892333984375f) - key) < 0.07999999821186065673828125f;
                    }
                    else
                    {
                        _12785 = _12775;
                    }
                    if (_12785)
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
            float2 param_60 = p.xy;
            float param_61 = key;
            float2 param_62 = matchedWallN;
            matchedWallPos = builtWallPoint(param_60, param_61, param_62);
            archWallMatch = 1.0f;
        }
        else
        {
            bool _12818 = builtKind == 0;
            bool _12827;
            if (!_12818)
            {
                _12827 = (builtKind == 1) && (slabRim > 0.5f);
            }
            else
            {
                _12827 = _12818;
            }
            bool _12830 = _12827 && (!onSnow);
            bool _12836;
            if (_12830)
            {
                _12836 = centre.w < 0.25f;
            }
            else
            {
                _12836 = _12830;
            }
            if (((_12836 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f))
            {
                float _12853;
                if (hasVertGrad && (slabRim < 0.5f))
                {
                    _12853 = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
                }
                else
                {
                    _12853 = 0.0f;
                }
                float upCheck = _12853;
                float wallStoryRel = max(0.0f, (here.z - hereBase0) - (floor(max(0.0f, (here.z - hereBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f) * 2.9500000476837158203125f));
                float midWallBand = smoothstep(0.4600000083446502685546875f, 0.60000002384185791015625f, wallStoryRel) * (1.0f - smoothstep(2.6700000762939453125f, 2.809999942779541015625f, wallStoryRel));
                float upLo = lerp(0.2800000011920928955078125f, 0.560000002384185791015625f, midWallBand);
                float upHi = lerp(0.439999997615814208984375f, 0.7200000286102294921875f, midWallBand);
                if (upCheck < upHi)
                {
                    float wallKey = key - (slabRim * rimKeyShift);
                    float _12922;
                    if (slabRim > 0.5f)
                    {
                        _12922 = 0.0f;
                    }
                    else
                    {
                        _12922 = nSurf.x;
                    }
                    float3 param_63 = here + float3(0.0f, 0.0f, slabDz);
                    float2 param_64 = p.xy - float2(0.0f, 40.0f * slabDz);
                    float param_65 = wallKey + (0.800000011920928955078125f * slabDz);
                    float param_66 = _12922;
                    float3 param_67;
                    float2 param_68;
                    float _12935 = matchArchWall(param_63, param_64, param_65, param_66, param_67, param_68);
                    matchedWallPos = param_67;
                    matchedWallN = param_68;
                    archWallMatch = _12935;
                    if (archWallMatch > 0.001000000047497451305389404296875f)
                    {
                        if (slabRim > 0.5f)
                        {
                            matchedWallPos.z = here.z;
                        }
                        archWallMatch *= (1.0f - smoothstep(upLo, upHi, upCheck));
                        float _12959;
                        if (slabRim > 0.5f)
                        {
                            _12959 = 0.0f;
                        }
                        else
                        {
                            _12959 = smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, dot(here.xy - matchedWallPos.xy, matchedWallN));
                        }
                        float frontOfWall = _12959;
                        if (hasVoxels && (frontOfWall > 0.001000000047497451305389404296875f))
                        {
                            int2 param_69 = vSize;
                            int vAoRows = voxelAoRows(param_69);
                            int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
                            float vTopMarginHalf = float(64 + (256 * vAoRows));
                            int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
                            float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
                            float3 param_70 = here;
                            int2 param_71 = vSize;
                            int param_72 = vHalfH;
                            float param_73 = vTopMarginHalf;
                            int2 param_74 = vSliceMax;
                            float2 param_75 = lotSz;
                            float param_76 = 0.07999999821186065673828125f;
                            float selfHull = frontOfWall * dualViewHullSolid(param_70, param_71, param_72, param_73, param_74, param_75, param_76);
                            archWallMatch *= (1.0f - smoothstep(0.180000007152557373046875f, 0.579999983310699462890625f, selfHull));
                        }
                    }
                }
            }
        }
        bool _13036 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.5f);
        bool _13042;
        if (_13036)
        {
            _13042 = centre.w < 0.25f;
        }
        else
        {
            _13042 = _13036;
        }
        bool _13049 = (_13042 && (onLevel2Floor < 0.25f)) && (riseHere > 108.0f);
        bool _13056;
        if (_13049)
        {
            float3 param_77 = here;
            _13056 = indoors(param_77) < 0.20000000298023223876953125f;
        }
        else
        {
            _13056 = _13049;
        }
        float _13057;
        if (_13056)
        {
            _13057 = (smoothstep(108.0f, 116.0f, riseHere) * smoothstep(0.319999992847442626953125f, 0.60000002384185791015625f, dot(normal, float3(0.0f, -0.866025388240814208984375f, 0.5f)))) * (1.0f - archWallMatch);
        }
        else
        {
            _13057 = 0.0f;
        }
        float highRoof = _13057;
        roofCalm = clamp(max(roofSnow, highRoof), 0.0f, 1.0f);
        float nUp = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
        float nToward = dot(nSurf, float3(0.0f, 0.5f, 0.866025388240814208984375f));
        float nRight = nSurf.x;
        nLot = float3((nToward + nRight) * 0.707106769084930419921875f, (nToward - nRight) * 0.707106769084930419921875f, nUp);
        float2 _13101;
        if (length(nLot.xy) > 0.1500000059604644775390625f)
        {
            _13101 = normalize(nLot.xy);
        }
        else
        {
            _13101 = 0.0f.xx;
        }
        horizN = _13101;
        float gableWall = 0.0f;
        bool _13116 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.9900000095367431640625f);
        bool _13122;
        if (_13116)
        {
            _13122 = centre.w < 0.25f;
        }
        else
        {
            _13122 = _13116;
        }
        bool _13135 = (((_13122 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f)) && (riseHere > 102.0f);
        bool _13142;
        if (_13135)
        {
            float3 param_78 = here;
            _13142 = indoors(param_78) < 0.20000000298023223876953125f;
        }
        else
        {
            _13142 = _13135;
        }
        if (_13142)
        {
            float upAbs = abs(nUp);
            bool _13149 = upAbs < 0.319999992847442626953125f;
            bool _13156;
            if (_13149)
            {
                _13156 = length(nLot.xy) > 0.5f;
            }
            else
            {
                _13156 = _13149;
            }
            if (_13156)
            {
                gableWall = (smoothstep(102.0f, 112.0f, riseHere) * (1.0f - smoothstep(0.180000007152557373046875f, 0.319999992847442626953125f, upAbs))) * (1.0f - archWallMatch);
                if (hasVoxels && (gableWall > 0.001000000047497451305389404296875f))
                {
                    int2 param_79 = vSize;
                    int vAoRows_1 = voxelAoRows(param_79);
                    int vHalfH_1 = ((vSize.x / 2) + 128) + (256 * vAoRows_1);
                    float vTopMarginHalf_1 = float(64 + (256 * vAoRows_1));
                    int2 vSliceMax_1 = int2(vSize.x - 1, vHalfH_1 - 1);
                    float2 lotSz_1 = max(ambient_drift.zw, 1.0f.xx);
                    float3 param_80 = here;
                    int2 param_81 = vSize;
                    int param_82 = vHalfH_1;
                    float param_83 = vTopMarginHalf_1;
                    int2 param_84 = vSliceMax_1;
                    float2 param_85 = lotSz_1;
                    float param_86 = 0.1599999964237213134765625f;
                    float gHull = dualViewHullSolid(param_80, param_81, param_82, param_83, param_84, param_85, param_86);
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
        float2 _13312;
        if (sunHorizLen > 9.9999997473787516355514526367188e-05f)
        {
            _13312 = ambient_sunLot.xy / sunHorizLen.xx;
        }
        else
        {
            _13312 = float2(1.0f, 0.0f);
        }
        float2 sunDirXY = _13312;
        float _13327;
        if (length(horizN) > 0.5f)
        {
            _13327 = smoothstep(0.0f, 0.20000000298023223876953125f, dot(horizN, sunDirXY));
        }
        else
        {
            _13327 = faceLit;
        }
        float vertFaceLit = _13327;
        surfFaceLit = lerp(faceLit, vertFaceLit, isVertical);
        selfShadow = lerp(1.0f, surfFaceLit, max(isVertical, roofCalm));
        if (selfShadow <= 0.00999999977648258209228515625f)
        {
            color = float4(0.0f, 0.0f, 0.0f, 0.039999999105930328369140625f);
            return;
        }
    }
    float3 param_87 = hereSurf;
    float param_88 = onFlatFloor;
    float2 param_89 = lerp(horizN, 0.0f.xx, onDynamicSim.xx);
    float3 wall = wallRay(param_87, param_88, param_89);
    if (wall.x <= 0.00999999977648258209228515625f)
    {
        color = float4(0.0f, 0.0f, 0.0f, clamp(wall.z / 7.5f, 0.039999999105930328369140625f, 1.0f));
        return;
    }
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _13384;
    if ((orient & 1) == 0)
    {
        _13384 = ambient_drift.zw;
    }
    else
    {
        _13384 = ambient_drift.wz;
    }
    float2 camLotSz = max(_13384, 1.0f.xx);
    bool _13402 = (centre.w < 0.25f) && (onFlatFloor < 0.5f);
    bool _13435;
    if (_13402)
    {
        bool _13407 = hereSurf.x < 0.25f;
        bool _13414;
        if (!_13407)
        {
            _13414 = hereSurf.y < 0.25f;
        }
        else
        {
            _13414 = _13407;
        }
        bool _13424;
        if (!_13414)
        {
            _13424 = hereSurf.x > (camLotSz.x - 0.25f);
        }
        else
        {
            _13424 = _13414;
        }
        bool _13434;
        if (!_13424)
        {
            _13434 = hereSurf.y > (camLotSz.y - 0.25f);
        }
        else
        {
            _13434 = _13424;
        }
        _13435 = _13434;
    }
    else
    {
        _13435 = _13402;
    }
    bool onOffLotSprite = _13435;
    float scenerySelfGuard = onOffLotSprite ? 1.0499999523162841796875f : 0.0500000007450580596923828125f;
    float2 ignCoord = floor(gl_FragCoord.xy) - floor(floor(ambient_view.xy + 0.5f.xx) / ambScale.xx);
    float ignPhase = frac(52.98291778564453125f * frac(dot(ignCoord, float2(0.067110560834407806396484375f, 0.005837149918079376220703125f))));
    float ignAngle = frac(52.98291778564453125f * frac(dot(ignCoord + float2(17.0f, 31.0f), float2(0.067110560834407806396484375f, 0.005837149918079376220703125f))));
    float2 param_90 = hereSurf.xy;
    float param_91 = hereSurf.z;
    float hereRelZ = hereSurf.z - terrainBaseAt(param_90, param_91);
    float3 marchOrigin = (hereSurf + float3(horizN * (0.20000000298023223876953125f * isVertical), 0.0f)) + (nLot * (0.180000007152557373046875f * roofCalm));
    float marchStart = lerp(lerp(0.64999997615814208984375f, 0.180000007152557373046875f, roofCalm), 0.1599999964237213134765625f, isVertical);
    marchStart = lerp(marchStart, 0.0599999986588954925537109375f, onFlatFloor);
    float selfSimGuard = lerp(0.100000001490116119384765625f, 0.62000000476837158203125f, onDynamicSim);
    float canopyClearZ = hereRelZ + lerp(0.20000000298023223876953125f, -0.0500000007450580596923828125f, isVertical);
    float3 param_92 = marchOrigin;
    float param_93 = marchStart;
    float param_94 = canopyClearZ;
    float param_95 = selfSimGuard;
    float param_96 = scenerySelfGuard;
    float param_97 = ignPhase;
    float param_98 = ignAngle;
    int2 param_99 = vSize;
    int param_100 = storiesCount;
    float3 march = sunMarchFast(param_92, param_93, param_94, param_95, param_96, param_97, param_98, param_99, param_100);
    float lit = min(min(wall.x, march.x), selfShadow);
    float window = 0.0f;
    bool _13547 = wall.y > 0.001000000047497451305389404296875f;
    bool _13553;
    if (_13547)
    {
        _13553 = march.x > 0.001000000047497451305389404296875f;
    }
    else
    {
        _13553 = _13547;
    }
    if (_13553)
    {
        float2 insideOffset = horizN * (0.25f * isVertical);
        float3 param_101 = hereSurf + float3(insideOffset, 0.0f);
        float inside = indoors(param_101);
        window = ((inside * max(onFlatFloor, isVertical * surfFaceLit)) * wall.y) * march.x;
    }
    float wallOcc = 1.0f - wall.x;
    float marchOcc = 1.0f - march.x;
    float selfOcc = 1.0f - selfShadow;
    float bSum = (wallOcc * wall.z) + (marchOcc * march.z);
    float bW = (wallOcc + marchOcc) + selfOcc;
    float _13613;
    if (bW > 9.9999997473787516355514526367188e-05f)
    {
        _13613 = clamp((bSum / bW) / 7.5f, 0.039999999105930328369140625f, 1.0f);
    }
    else
    {
        _13613 = 0.0f;
    }
    float penumbra = _13613;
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
