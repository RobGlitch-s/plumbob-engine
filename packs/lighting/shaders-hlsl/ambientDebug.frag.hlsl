static const float _11111[5] = { 0.0625f, 0.25f, 0.375f, 0.25f, 0.0625f };
static const float _11205[3] = { -8.5f, -3.5f, 2.0f };
static const float3 _11549[8] = { float3(0.2199999988079071044921875f, -0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.23000000417232513427734375f, 0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.25f, 0.0f, 0.14000000059604644775390625f), float3(0.319999992847442626953125f, 0.0f, 0.07999999821186065673828125f), float3(0.2800000011920928955078125f, 0.0f, 0.3400000035762786865234375f), float3(0.449999988079071044921875f, 0.0f, 0.5f), float3(0.300000011920928955078125f, -0.14000000059604644775390625f, -0.2199999988079071044921875f), float3(0.300000011920928955078125f, 0.14000000059604644775390625f, -0.2199999988079071044921875f) };
static const float _11646[8] = { 1.0f, 1.0f, 0.85000002384185791015625f, 0.60000002384185791015625f, 0.7200000286102294921875f, 0.5f, 0.62000000476837158203125f, 0.62000000476837158203125f };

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
Texture2D<float4> indoorMap : register(t3, space2);
SamplerState _indoorMap_sampler : register(s3, space2);
Texture2D<float4> overheadMap : register(t6, space2);
SamplerState _overheadMap_sampler : register(s6, space2);
Texture2D<float4> worldDepthMap : register(t7, space2);
SamplerState _worldDepthMap_sampler : register(s7, space2);
Texture2D<float4> worldBackDepthMap : register(t8, space2);
SamplerState _worldBackDepthMap_sampler : register(s8, space2);
Texture2D<float4> heightMap : register(t2, space2);
SamplerState _heightMap_sampler : register(s2, space2);
Texture2D<float4> voxelMap : register(t9, space2);
SamplerState _voxelMap_sampler : register(s9, space2);
Texture2D<float4> bounceMap : register(t12, space2);
SamplerState _bounceMap_sampler : register(s12, space2);
Texture2D<float4> builtSurfaceMap : register(t15, space2);
SamplerState _builtSurfaceMap_sampler : register(s15, space2);
Texture2D<float4> liftMap : register(t5, space2);
SamplerState _liftMap_sampler : register(s5, space2);
Texture2D<float4> simMaskMap : register(t10, space2);
SamplerState _simMaskMap_sampler : register(s10, space2);
Texture2D<float4> footMap : register(t4, space2);
SamplerState _footMap_sampler : register(s4, space2);
Texture2D<float4> objectAoMap : register(t14, space2);
SamplerState _objectAoMap_sampler : register(s14, space2);
Texture2D<float4> sunShadowMap : register(t13, space2);
SamplerState _sunShadowMap_sampler : register(s13, space2);
Texture2D<float4> sceneColorMap : register(t11, space2);
SamplerState _sceneColorMap_sampler : register(s11, space2);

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
        bool _12434 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _12443;
        if (_12434)
        {
            _12443 = abs(dL2 - dR2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _12443 = _12434;
        }
        bool _12451;
        if (_12443)
        {
            _12451 = abs(dU2 - dD2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _12451 = _12443;
        }
        if (_12451)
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
    bool _12533 = bridge < 1.0f;
    bool _12541;
    if (_12533)
    {
        _12541 = (rawDepth - bridge) > 0.000349999987520277500152587890625f;
    }
    else
    {
        _12541 = _12533;
    }
    return _12541 ? bridge : rawDepth;
}

int voxelAoRows(int2 oSize)
{
    int aoSize = max(1, (oSize.x / 4));
    return max(1, (((oSize.y - oSize.x) - 256) / (512 + aoSize)));
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _446;
    if (terrain)
    {
        _446 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _446 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _446;
    float _470;
    if (terrain)
    {
        _470 = key;
    }
    else
    {
        _470 = key - (0.800000011920928955078125f * h);
    }
    float s = _470;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _777;
    if (ground < 1.0f)
    {
        _777 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _777 = -100000.0f;
    }
    return _777;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1729 = size.x <= 0.0f;
    bool _1736;
    if (!_1729)
    {
        _1736 = size.y <= 0.0f;
    }
    else
    {
        _1736 = _1729;
    }
    if (_1736)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1749;
    if (orientation == 1)
    {
        _1749 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1763;
        if (orientation == 2)
        {
            _1763 = size - _point;
        }
        else
        {
            float2 _1772;
            if (orientation == 3)
            {
                _1772 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1772 = _point;
            }
            _1763 = _1772;
        }
        _1749 = _1763;
    }
    float2 source = _1749;
    uint _1791_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1791_dummy_parameter));
    bool _1798 = mapSize.y >= (mapSize.x * 2);
    bool _1804;
    if (_1798)
    {
        _1804 = mapSize.x > 1;
    }
    else
    {
        _1804 = _1798;
    }
    int2 _1805;
    if (_1804)
    {
        _1805 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1805 = mapSize;
    }
    int2 baseSize = _1805;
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
    float2 _1594;
    if (orientation == 1)
    {
        _1594 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1608;
        if (orientation == 2)
        {
            _1608 = size - _point;
        }
        else
        {
            float2 _1617;
            if (orientation == 3)
            {
                _1617 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1617 = _point;
            }
            _1608 = _1617;
        }
        _1594 = _1608;
    }
    float2 source = _1594;
    bool _1635 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1643;
    if (!_1635)
    {
        _1643 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1643 = _1635;
    }
    if (_1643)
    {
        return fallback;
    }
    uint _1651_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1651_dummy_parameter));
    bool _1658 = mapSize.y >= (mapSize.x * 2);
    bool _1664;
    if (_1658)
    {
        _1664 = mapSize.x > 1;
    }
    else
    {
        _1664 = _1658;
    }
    int2 _1665;
    if (_1664)
    {
        _1665 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1665 = mapSize;
    }
    int2 baseSize = _1665;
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
    float _1904;
    if (slope > 0.100000001490116119384765625f)
    {
        _1904 = max(0.0f, (z - ground) / ((slope * 4.0f) / 3.0f));
    }
    else
    {
        _1904 = 0.0f;
    }
    return _1904;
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

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _812;
    if ((orient & 1) == 0)
    {
        _812 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _812 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _812;
    int margin = int(ambient_frame.w + 0.5f);
    int _833;
    if (hTiles > 0)
    {
        _833 = hTiles + (2 * margin);
    }
    else
    {
        _833 = size.x;
    }
    return _833;
}

int indoorStories()
{
    uint _851_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _851_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _942 = (row < 0) || (row >= stories);
    bool _949;
    if (!_942)
    {
        _949 = at.x < 0;
    }
    else
    {
        _949 = _942;
    }
    bool _956;
    if (!_949)
    {
        _956 = at.y < 0;
    }
    else
    {
        _956 = _949;
    }
    bool _965;
    if (!_956)
    {
        _965 = at.x >= size.x;
    }
    else
    {
        _965 = _956;
    }
    bool _973;
    if (!_965)
    {
        _973 = at.y >= bandH;
    }
    else
    {
        _973 = _965;
    }
    if (_973)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _984 = band < 0;
    bool _995;
    if (!_984)
    {
        _995 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _995 = _984;
    }
    if (_995)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _1020_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _1020_dummy_parameter));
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
    float _1057;
    if (code == 0)
    {
        _1057 = fallback;
    }
    else
    {
        _1057 = (ambient_contact.w + (float(row) * 2.9500000476837158203125f)) + (float(code - 1) / 8.0f);
    }
    return _1057;
}

float matchArchWall(float3 rawHere, float2 sceneXY, float rawKey, float nSurfX, out float3 outWallPos, out float2 outWallN)
{
    outWallPos = rawHere;
    outWallN = 0.0f.xx;
    uint _9117_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _9117_dummy_parameter));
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
    float _9253;
    int _9301;
    int _9308;
    int _9330;
    float _9351;
    float _9467;
    float _9488;
    float2 _9508;
    float2 _9515;
    float2 _9526;
    float2 _9542;
    float2 _9553;
    float2 _9560;
    bool _9714;
    float _9874;
    for (int cy = 0; cy <= 1; cy++)
    {
        for (int cx = 0; cx <= 1; cx++)
        {
            int2 cell = baseCell + int2(cx, cy);
            bool _9210 = cell.x < 0;
            bool _9217;
            if (!_9210)
            {
                _9217 = cell.y < 0;
            }
            else
            {
                _9217 = _9210;
            }
            bool _9226;
            if (!_9217)
            {
                _9226 = cell.x >= mSize.x;
            }
            else
            {
                _9226 = _9217;
            }
            bool _9234;
            if (!_9226)
            {
                _9234 = cell.y >= bandH;
            }
            else
            {
                _9234 = _9226;
            }
            if (_9234)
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
                _9253 = terrainBaseAt(param_11, param_12);
            }
            else
            {
                _9253 = ambient_contact.w + (float(baseCode - 1) / 8.0f);
            }
            float base0 = _9253;
            int rBase = clamp(int(floor((shifted.z - base0) / 2.9500000476837158203125f)), 0, stories - 1);
            int wBits = 0;
            for (int rOff = 0; rOff <= 2; rOff++)
            {
                if (rOff == 0)
                {
                    _9301 = rBase;
                }
                else
                {
                    if (rOff == 1)
                    {
                        _9308 = rBase - 1;
                    }
                    else
                    {
                        _9308 = rBase + 1;
                    }
                    _9301 = _9308;
                }
                int r = _9301;
                if ((r < 0) || (r >= stories))
                {
                    continue;
                }
                if (r == 0)
                {
                    _9330 = baseCode;
                }
                else
                {
                    int2 param_13 = cell;
                    int param_14 = 1;
                    int param_15 = r;
                    int2 param_16 = mSize;
                    int param_17 = bandH;
                    int param_18 = stories;
                    _9330 = maskCatFast(param_13, param_14, param_15, param_16, param_17, param_18);
                }
                int rowCode = _9330;
                if (rowCode == 0)
                {
                    _9351 = base0 + (float(r) * 2.9500000476837158203125f);
                }
                else
                {
                    _9351 = (ambient_contact.w + (float(r) * 2.9500000476837158203125f)) + (float(rowCode - 1) / 8.0f);
                }
                float floorZ = _9351;
                bool _9376 = shifted.z < (floorZ - 0.1599999964237213134765625f);
                bool _9386;
                if (!_9376)
                {
                    _9386 = shifted.z > ((floorZ + 2.9500000476837158203125f) + 0.07999999821186065673828125f);
                }
                else
                {
                    _9386 = _9376;
                }
                if (_9386)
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
                bool2 _9462 = (d <= 1).xx;
                float2 wn = float2(_9462.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _9462.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
                if (d <= 1)
                {
                    _9467 = clamp(atS.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _9467 = clamp(atS.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pS = _9467;
                if (d <= 1)
                {
                    _9488 = clamp(atR.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _9488 = clamp(atR.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pR = _9488;
                if (d == 0)
                {
                    _9508 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _9515 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _9526 = cMin;
                        }
                        else
                        {
                            _9526 = float2(cMin.x, cMax.y);
                        }
                        _9515 = _9526;
                    }
                    _9508 = _9515;
                }
                float2 segA = _9508;
                if (d == 0)
                {
                    _9542 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _9553 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _9560 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _9560 = cMax;
                        }
                        _9553 = _9560;
                    }
                    _9542 = _9553;
                }
                float2 segB = _9542;
                float2 clS = lerp(segA, segB, pS.xx);
                float2 clR = lerp(segA, segB, pR.xx);
                float dS = length(atS - clS);
                float dR = length(atR - clR);
                bool useR = (dot(atR - clR, wn) >= (-0.0199999995529651641845703125f)) && (dR < dS);
                float dist = useR ? dR : dS;
                float w = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist);
                if (w > 0.0f)
                {
                    bool2 _9624 = useR.xx;
                    float2 closest = float2(_9624.x ? clR.x : clS.x, _9624.y ? clR.y : clS.y);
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
                            _9714 = (column > 0.0f) || (column < (-1.0f));
                        }
                        else
                        {
                            _9714 = (column < 0.0f) || (column > 1.0f);
                        }
                        bestOverhangs = _9714;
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
                    bool2 _9831 = useR_1.xx;
                    float2 closest_1 = float2(_9831.x ? clR_1.x : clS_1.x, _9831.y ? clR_1.y : clS_1.y);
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
                        _9874 = (camDelta_1 < (-0.20000000298023223876953125f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f;
                    }
                    else
                    {
                        _9874 = 0.0f;
                    }
                    float endPen_1 = _9874;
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
                    bool2 _10012 = useR_2.xx;
                    float2 closest_2 = float2(_10012.x ? clR_2.x : clS_2.x, _10012.y ? clR_2.y : clS_2.y);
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
    bool _3733 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3743;
    if (!_3733)
    {
        _3743 = op0.x >= float(oSize.x);
    }
    else
    {
        _3743 = _3733;
    }
    bool _3752;
    if (!_3743)
    {
        _3752 = op0.y >= float(halfH);
    }
    else
    {
        _3752 = _3743;
    }
    if (_3752)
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
    bool _3816 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3826;
    if (!_3816)
    {
        _3826 = op1.x >= float(oSize.x);
    }
    else
    {
        _3826 = _3816;
    }
    bool _3835;
    if (!_3826)
    {
        _3835 = op1.y >= float(halfH);
    }
    else
    {
        _3835 = _3826;
    }
    if (_3835)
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
    uint _1081_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1081_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1134;
    float _1147;
    float2 _1268;
    float2 _1276;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _1134 = f.x;
        }
        else
        {
            _1134 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1147 = f.y;
        }
        else
        {
            _1147 = 1.0f - f.y;
        }
        float weight = _1134 * _1147;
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
            _1268 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _1276 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _1286 = (part == 3).xx;
                _1276 = float2(_1286.x ? (-1.0f).xx.x : 1.0f.xx.x, _1286.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _1268 = _1276;
        }
        float2 toward = _1268;
        sum += (weight * smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((lot.xy + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward)));
    }
    return sum;
}

int storyRowAt(int2 cell, float z, float fallbackBase, float margin)
{
    int stories = indoorStories();
    int2 param = cell;
    int param_1 = 0;
    float param_2 = fallbackBase;
    float base0 = floorAt(param, param_1, param_2);
    return clamp(int(floor(((z - base0) + margin) / 2.9500000476837158203125f)), 0, stories - 1);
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
    float2 _2445;
    if (part == 1)
    {
        _2445 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _2451;
        if (part == 2)
        {
            _2451 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _2457 = (part == 3).xx;
            _2451 = float2(_2457.x ? (-1.0f).xx.x : 1.0f.xx.x, _2457.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _2445 = _2451;
    }
    float2 toward = _2445;
    return (dot(localU - 0.5f.xx, toward) >= 0.0f) ? room : 0;
}

float floorWallAO(float3 here)
{
    float2 at = here.xy + ambient_frame.w.xx;
    int2 cell = int2(floor(at));
    float2 u = frac(at);
    int2 param = cell;
    float param_1 = here.z;
    float param_2 = here.z;
    float param_3 = 0.1500000059604644775390625f;
    int row = storyRowAt(param, param_1, param_2, param_3);
    int2 param_4 = cell;
    int param_5 = 3;
    int param_6 = row;
    int wallEdges = maskCatAt(param_4, param_5, param_6);
    int2 param_7 = cell;
    int param_8 = 4;
    int param_9 = row;
    int fenceEdges = maskCatAt(param_7, param_8, param_9);
    int2 param_10 = cell;
    int param_11 = row;
    float2 param_12 = u;
    int rHere = effectiveRoomAt(param_10, param_11, param_12);
    uint _8504_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _8504_dummy_parameter)));
    float occ = 0.0f;
    float _8518;
    float _8526;
    float _8535;
    int2 _8633;
    int2 _8639;
    float2 _8652;
    float2 _8661;
    float2 _8670;
    float2 _8711;
    float2 _8720;
    float2 _8729;
    for (int d = 0; d < 4; d++)
    {
        if (d == 0)
        {
            _8518 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _8526 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _8535 = u.y;
                }
                else
                {
                    _8535 = 1.0f - u.y;
                }
                _8526 = _8535;
            }
            _8518 = _8526;
        }
        float dist = _8518;
        if (dist >= 0.560000002384185791015625f)
        {
            continue;
        }
        int bit = 1 << d;
        if ((wallEdges & bit) != 0)
        {
            float crease = exp((-dist) / 0.0949999988079071044921875f) * (1.0f - smoothstep(0.2800000011920928955078125f, 0.560000002384185791015625f, dist));
            float soft = 1.0f - (dist / 0.560000002384185791015625f);
            soft *= soft;
            occ += ((0.579999983310699462890625f * crease) + (0.519999980926513671875f * soft));
            continue;
        }
        if ((fenceEdges & bit) != 0)
        {
            if (dist < 0.300000011920928955078125f)
            {
                float crease_1 = exp((-dist) / 0.07500000298023223876953125f) * (1.0f - smoothstep(0.1599999964237213134765625f, 0.300000011920928955078125f, dist));
                float soft_1 = 1.0f - (dist / 0.300000011920928955078125f);
                soft_1 *= soft_1;
                occ += (0.680000007152557373046875f * ((0.60000002384185791015625f * crease_1) + (0.4799999892711639404296875f * soft_1)));
            }
            continue;
        }
        if ((wallEdges == 0) && (fenceEdges == 0))
        {
            if (d == 0)
            {
                _8633 = int2(-1, 0);
            }
            else
            {
                if (d == 1)
                {
                    _8639 = int2(1, 0);
                }
                else
                {
                    bool2 _8645 = (d == 2).xx;
                    _8639 = int2(_8645.x ? int2(0, -1).x : int2(0, 1).x, _8645.y ? int2(0, -1).y : int2(0, 1).y);
                }
                _8633 = _8639;
            }
            int2 _step = _8633;
            if (d == 0)
            {
                _8652 = float2(0.9900000095367431640625f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _8661 = float2(0.00999999977648258209228515625f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _8670 = float2(u.x, 0.9900000095367431640625f);
                    }
                    else
                    {
                        _8670 = float2(u.x, 0.00999999977648258209228515625f);
                    }
                    _8661 = _8670;
                }
                _8652 = _8661;
            }
            float2 nbrU = _8652;
            int2 param_13 = cell + _step;
            int param_14 = row;
            float2 param_15 = nbrU;
            int rNbr = effectiveRoomAt(param_13, param_14, param_15);
            bool _8695 = rHere == rNbr;
            bool _8704;
            if (!_8695)
            {
                _8704 = (rHere == 0) && (rNbr == 0);
            }
            else
            {
                _8704 = _8695;
            }
            if (_8704)
            {
                continue;
            }
            if (d == 0)
            {
                _8711 = float2(0.0f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _8720 = float2(1.0f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _8729 = float2(u.x, 0.0f);
                    }
                    else
                    {
                        _8729 = float2(u.x, 1.0f);
                    }
                    _8720 = _8729;
                }
                _8711 = _8720;
            }
            float2 edgeLocal = _8711;
            float2 edgePos = float2(cell) + edgeLocal;
            float2 dirF = float2(_step);
            float hA = ((0.5f - heightMap.Sample(_heightMap_sampler, ((edgePos + (dirF * 0.0500000007450580596923828125f)) * ambient_frame.z) / gridSize).x) * 128.0f) - here.z;
            float hB = ((0.5f - heightMap.Sample(_heightMap_sampler, ((edgePos - (dirF * 0.0500000007450580596923828125f)) * ambient_frame.z) / gridSize).x) * 128.0f) - here.z;
            float wallPresent = smoothstep(0.07999999821186065673828125f, 0.2800000011920928955078125f, max(hA, hB));
            float crease_2 = exp((-dist) / 0.0949999988079071044921875f) * (1.0f - smoothstep(0.2800000011920928955078125f, 0.560000002384185791015625f, dist));
            float soft_2 = 1.0f - (dist / 0.560000002384185791015625f);
            soft_2 *= soft_2;
            occ += (((0.579999983310699462890625f * crease_2) + (0.519999980926513671875f * soft_2)) * wallPresent);
        }
    }
    if ((wallEdges & 48) != 0)
    {
        if ((wallEdges & 16) != 0)
        {
            float dist_1 = abs(u.x - u.y) * 0.707106769084930419921875f;
            if (dist_1 < 0.560000002384185791015625f)
            {
                float crease_3 = exp((-dist_1) / 0.0949999988079071044921875f) * (1.0f - smoothstep(0.2800000011920928955078125f, 0.560000002384185791015625f, dist_1));
                float soft_3 = 1.0f - (dist_1 / 0.560000002384185791015625f);
                occ += ((0.579999983310699462890625f * crease_3) + ((0.519999980926513671875f * soft_3) * soft_3));
            }
        }
        if ((wallEdges & 32) != 0)
        {
            float dist_2 = abs((u.x + u.y) - 1.0f) * 0.707106769084930419921875f;
            if (dist_2 < 0.560000002384185791015625f)
            {
                float crease_4 = exp((-dist_2) / 0.0949999988079071044921875f) * (1.0f - smoothstep(0.2800000011920928955078125f, 0.560000002384185791015625f, dist_2));
                float soft_4 = 1.0f - (dist_2 / 0.560000002384185791015625f);
                occ += ((0.579999983310699462890625f * crease_4) + ((0.519999980926513671875f * soft_4) * soft_4));
            }
        }
    }
    else
    {
        if ((fenceEdges & 48) != 0)
        {
            if ((fenceEdges & 16) != 0)
            {
                float dist_3 = abs(u.x - u.y) * 0.707106769084930419921875f;
                if (dist_3 < 0.300000011920928955078125f)
                {
                    float crease_5 = exp((-dist_3) / 0.07500000298023223876953125f) * (1.0f - smoothstep(0.1599999964237213134765625f, 0.300000011920928955078125f, dist_3));
                    float soft_5 = 1.0f - (dist_3 / 0.300000011920928955078125f);
                    occ += (0.680000007152557373046875f * ((0.60000002384185791015625f * crease_5) + ((0.4799999892711639404296875f * soft_5) * soft_5)));
                }
            }
            if ((fenceEdges & 32) != 0)
            {
                float dist_4 = abs((u.x + u.y) - 1.0f) * 0.707106769084930419921875f;
                if (dist_4 < 0.300000011920928955078125f)
                {
                    float crease_6 = exp((-dist_4) / 0.07500000298023223876953125f) * (1.0f - smoothstep(0.1599999964237213134765625f, 0.300000011920928955078125f, dist_4));
                    float soft_6 = 1.0f - (dist_4 / 0.300000011920928955078125f);
                    occ += (0.680000007152557373046875f * ((0.60000002384185791015625f * crease_6) + ((0.4799999892711639404296875f * soft_6) * soft_6)));
                }
            }
        }
        else
        {
            int2 param_16 = cell;
            int param_17 = 2;
            int param_18 = row;
            int part = maskCatAt(param_16, param_17, param_18) & 7;
            if (part != 0)
            {
                float _9008;
                if (part <= 2)
                {
                    _9008 = abs(u.x - u.y) * 0.707106769084930419921875f;
                }
                else
                {
                    _9008 = abs((u.x + u.y) - 1.0f) * 0.707106769084930419921875f;
                }
                float dist_5 = _9008;
                if (dist_5 < 0.560000002384185791015625f)
                {
                    float2 _9035;
                    if (part <= 2)
                    {
                        _9035 = (0.5f * (u.x + u.y)).xx;
                    }
                    else
                    {
                        _9035 = float2(0.5f * ((u.x - u.y) + 1.0f), 0.5f * ((u.y - u.x) + 1.0f));
                    }
                    float2 edgeLocal_1 = _9035;
                    float2 edgePos_1 = float2(cell) + edgeLocal_1;
                    float hD = ((0.5f - heightMap.Sample(_heightMap_sampler, (edgePos_1 * ambient_frame.z) / gridSize).x) * 128.0f) - here.z;
                    float wallPresent_1 = smoothstep(0.07999999821186065673828125f, 0.2800000011920928955078125f, hD);
                    float crease_7 = exp((-dist_5) / 0.0949999988079071044921875f) * (1.0f - smoothstep(0.2800000011920928955078125f, 0.560000002384185791015625f, dist_5));
                    float soft_7 = 1.0f - (dist_5 / 0.560000002384185791015625f);
                    occ += (((0.579999983310699462890625f * crease_7) + ((0.519999980926513671875f * soft_7) * soft_7)) * wallPresent_1);
                }
            }
        }
    }
    return clamp(occ, 0.0f, 1.4500000476837158203125f);
}

float3 sampleBakedGroundAO(float2 lotXY, int levelRow, int2 oSize)
{
    int aoSize = oSize.x / 4;
    if ((aoSize <= 0) || (levelRow < 0))
    {
        return 0.0f.xxx;
    }
    int2 param = oSize;
    int aoRows = voxelAoRows(param);
    if ((levelRow >> 2) >= aoRows)
    {
        return 0.0f.xxx;
    }
    int halfH = ((oSize.x / 2) + 128) + (256 * aoRows);
    int yBase = (halfH * 2) + ((levelRow >> 2) * aoSize);
    if (oSize.y < (yBase + aoSize))
    {
        return 0.0f.xxx;
    }
    float2 p = (lotXY * 8.0f) - 0.5f.xx;
    bool _10793 = p.x < (-0.5f);
    bool _10800;
    if (!_10793)
    {
        _10800 = p.y < (-0.5f);
    }
    else
    {
        _10800 = _10793;
    }
    bool _10809;
    if (!_10800)
    {
        _10809 = p.x >= float(aoSize);
    }
    else
    {
        _10809 = _10800;
    }
    bool _10818;
    if (!_10809)
    {
        _10818 = p.y >= float(aoSize);
    }
    else
    {
        _10818 = _10809;
    }
    if (_10818)
    {
        return 0.0f.xxx;
    }
    int2 i0 = int2(floor(p));
    float2 f = clamp(p - float2(i0), 0.0f.xx, 1.0f.xx);
    int2 maxC = (aoSize - 1).xx;
    int2 c00 = clamp(i0, int2(0, 0), maxC);
    int2 c10 = clamp(i0 + int2(1, 0), int2(0, 0), maxC);
    int2 c01 = clamp(i0 + int2(0, 1), int2(0, 0), maxC);
    int2 c11 = clamp(i0 + int2(1, 1), int2(0, 0), maxC);
    int xOff = (levelRow & 3) * aoSize;
    float3 v00 = voxelMap.Load(int3(int2(xOff + c00.x, yBase + c00.y), 0)).xyz;
    float3 v10 = voxelMap.Load(int3(int2(xOff + c10.x, yBase + c10.y), 0)).xyz;
    float3 v01 = voxelMap.Load(int3(int2(xOff + c01.x, yBase + c01.y), 0)).xyz;
    float3 v11 = voxelMap.Load(int3(int2(xOff + c11.x, yBase + c11.y), 0)).xyz;
    return lerp(lerp(v00, v10, f.x.xxx), lerp(v01, v11, f.x.xxx), f.y.xxx);
}

float dynamicSimOccAt(float3 q, float pad)
{
    if (ambient_shadowView.w <= 0.5f)
    {
        return 0.0f;
    }
    float2 scene = float2(32.0f * (q.x - q.y), (16.0f * (q.x + q.y)) - (40.0f * q.z)) + ambient_frame.xy;
    uint _3484_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _3484_dummy_parameter)));
    float2 wp = ambient_shadowView.xy + (scene * ambient_shadowView.z);
    bool _3498 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3508;
    if (!_3498)
    {
        float2 _3505 = wSize - 0.5f.xx;
        _3508 = any(bool2(wp.x >= _3505.x, wp.y >= _3505.y));
    }
    else
    {
        _3508 = _3498;
    }
    if (_3508)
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
    float key = (q.x + q.y) + (0.800000011920928955078125f * q.z);
    float4 valid = step(wFront, 0.99989998340606689453125f.xxxx) * step(9.9999997473787516355514526367188e-05f.xxxx, wBack);
    float4 fKey = (0.62000000476837158203125f.xxxx - wFront) / 0.0030000000260770320892333984375f.xxxx;
    float4 bKey = (0.62000000476837158203125f.xxxx - wBack) / 0.0030000000260770320892333984375f.xxxx;
    float4 inSim = (valid * smoothstep((-pad).xxxx, 0.039999999105930328369140625f.xxxx, fKey - key.xxxx)) * smoothstep((-pad).xxxx, 0.039999999105930328369140625f.xxxx, key.xxxx - bKey);
    float2 f = frac(wp - 0.5f.xx);
    return lerp(lerp(inSim.w, inSim.z, f.x), lerp(inSim.x, inSim.y, f.x), f.y);
}

float simFootAO(float3 here)
{
    if (ambient_shadowView.w <= 0.5f)
    {
        return 0.0f;
    }
    float3 qC = float3(here.xy, here.z + 0.054999999701976776123046875f);
    float2 sceneC = float2(32.0f * (qC.x - qC.y), (16.0f * (qC.x + qC.y)) - (40.0f * qC.z)) + ambient_frame.xy;
    float2 wpC = ambient_shadowView.xy + (sceneC * ambient_shadowView.z);
    bool _10987 = wpC.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _10997;
    if (!_10987)
    {
        _10997 = wpC.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _10997 = _10987;
    }
    bool _11007;
    if (!_10997)
    {
        _11007 = wpC.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _11007 = _10997;
    }
    bool _11017;
    if (!_11007)
    {
        _11017 = wpC.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _11017 = _11007;
    }
    if (_11017)
    {
        return 0.0f;
    }
    uint _11024_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _11024_dummy_parameter)));
    bool _11029 = any(bool2(wpC.x < 8.0f.xx.x, wpC.y < 8.0f.xx.y));
    bool _11039;
    if (!_11029)
    {
        float2 _11036 = wSize - 8.0f.xx;
        _11039 = any(bool2(wpC.x >= _11036.x, wpC.y >= _11036.y));
    }
    else
    {
        _11039 = _11029;
    }
    if (_11039)
    {
        return 0.0f;
    }
    int2 ic = int2(floor(wpC));
    float dMin = worldDepthMap.Load(int3(ic, 0)).x;
    dMin = min(dMin, worldDepthMap.Load(int3(ic + int2(-6, -4), 0)).x);
    dMin = min(dMin, worldDepthMap.Load(int3(ic + int2(6, -4), 0)).x);
    dMin = min(dMin, worldDepthMap.Load(int3(ic + int2(-6, 4), 0)).x);
    dMin = min(dMin, worldDepthMap.Load(int3(ic + int2(6, 4), 0)).x);
    if (dMin >= 0.99989998340606689453125f)
    {
        return 0.0f;
    }
    float acc = 0.0f;
    for (int iy = -2; iy <= 2; iy++)
    {
        float wy = _11111[iy + 2];
        for (int ix = -2; ix <= 2; ix++)
        {
            float3 q = float3(here.xy + (float2(float(ix), float(iy)) * 0.034000001847743988037109375f), here.z + 0.054999999701976776123046875f);
            float3 param = q;
            float param_1 = 0.100000001490116119384765625f;
            acc += (dynamicSimOccAt(param, param_1) * (_11111[ix + 2] * wy));
        }
    }
    return clamp(1.0f - exp((-acc) * 2.599999904632568359375f), 0.0f, 1.0f);
}

float voxelGroundAO(float3 here, int levelRow, int2 vSize, out float outContact)
{
    float2 param = here.xy;
    int param_1 = levelRow;
    int2 param_2 = vSize;
    float3 baked = sampleBakedGroundAO(param, param_1, param_2);
    float3 param_3 = here;
    float simContact = simFootAO(param_3);
    float staticContact = clamp(baked.x * 0.7799999713897705078125f, 0.0f, 1.0f);
    float combinedContact = max(staticContact, simContact);
    outContact = staticContact + ((combinedContact - staticContact) * lerp(1.0f, 0.519999980926513671875f, staticContact));
    float staticHemi = clamp(baked.z, 0.0f, 1.0f);
    float combinedHemi = max(staticHemi, clamp(staticHemi + (simContact * 0.2800000011920928955078125f), 0.0f, 1.0f));
    return staticHemi + ((combinedHemi - staticHemi) * 0.519999980926513671875f);
}

float2 sceneOf(float3 q)
{
    return float2(32.0f * (q.x - q.y), (16.0f * (q.x + q.y)) - (40.0f * q.z)) + ambient_frame.xy;
}

float offLotGroundAO(float3 here, float scale, inout float outContact)
{
    int2 limit = int2(ambient_extent.xy) - int2(1, 1);
    float3 param = here;
    float2 snapScene = (floor(sceneOf(param) * 0.5f) * 2.0f) + 1.0f.xx;
    float bestC = 0.0f;
    float sumC = 0.0f;
    float bestH = 0.0f;
    float sumH = 0.0f;
    for (int r = 0; r < 3; r++)
    {
        float sy = ambient_view.y + ((snapScene.y + _11205[r]) * scale);
        bool _11216 = sy < 0.0f;
        bool _11225;
        if (!_11216)
        {
            _11225 = sy > float(limit.y);
        }
        else
        {
            _11225 = _11216;
        }
        if (_11225)
        {
            continue;
        }
        int iy = int(floor(sy));
        for (int c = -6; c <= 6; c++)
        {
            float sx = ambient_view.x + ((snapScene.x + (float(c) * 2.5f)) * scale);
            bool _11255 = sx < 0.0f;
            bool _11264;
            if (!_11255)
            {
                _11264 = sx > float(limit.x);
            }
            else
            {
                _11264 = _11255;
            }
            if (_11264)
            {
                continue;
            }
            int2 sp = int2(int(floor(sx)), iy);
            float qDepth = depthMap.Load(int3(sp, 0)).x;
            if (qDepth >= 1.0f)
            {
                continue;
            }
            float2 qScene = ((float2(sp) + 0.5f.xx) - ambient_view.xy) / scale.xx;
            float2 param_1 = qScene;
            float param_2 = (0.62000000476837158203125f - qDepth) / 0.0030000000260770320892333984375f;
            bool param_3 = false;
            float2 param_4 = ambient_frame.xy;
            float3 qLot = lotPoint(param_1, param_2, param_3, param_4);
            float dz = qLot.z - here.z;
            if ((dz < (-0.100000001490116119384765625f)) || (dz > 0.7200000286102294921875f))
            {
                continue;
            }
            float dxy = length(qLot.xy - here.xy);
            if (dxy > 0.4799999892711639404296875f)
            {
                continue;
            }
            float zW = smoothstep(-0.100000001490116119384765625f, 0.00999999977648258209228515625f, dz) * (1.0f - smoothstep(0.4199999868869781494140625f, 0.7200000286102294921875f, dz));
            float cHit = (1.0f - smoothstep(0.039999999105930328369140625f, 0.3400000035762786865234375f, dxy)) * zW;
            float hHit = (1.0f - smoothstep(0.0599999986588954925537109375f, 0.4799999892711639404296875f, dxy)) * zW;
            bestC = max(bestC, cHit);
            sumC += cHit;
            bestH = max(bestH, hHit);
            sumH += hHit;
        }
    }
    outContact = clamp((bestC * 0.62000000476837158203125f) + min(sumC * 0.02500000037252902984619140625f, 0.1599999964237213134765625f), 0.0f, 0.7599999904632568359375f);
    return clamp((bestH * 0.37999999523162841796875f) + min(sumH * 0.02199999988079071044921875f, 0.180000007152557373046875f), 0.0f, 0.560000002384185791015625f);
}

float wallCornerAO(float3 here, float2 horizN)
{
    float2 planePos = here.xy + ambient_frame.w.xx;
    float2 at = planePos + (horizN * 0.100000001490116119384765625f);
    int2 baseCell = int2(floor(at - 0.5f.xx));
    float occ = 0.0f;
    int2 _10360;
    int2 _10366;
    float2 _10393;
    float2 _10400;
    float2 _10411;
    float2 _10427;
    float2 _10438;
    float2 _10445;
    float2 _10479;
    for (int cy = 0; cy <= 1; cy++)
    {
        for (int cx = 0; cx <= 1; cx++)
        {
            int2 cell = baseCell + int2(cx, cy);
            int2 param = cell;
            float param_1 = here.z;
            float param_2 = here.z;
            float param_3 = 0.1500000059604644775390625f;
            int row = storyRowAt(param, param_1, param_2, param_3);
            int2 param_4 = cell;
            int param_5 = 3;
            int param_6 = row;
            int wallEdges = maskCatAt(param_4, param_5, param_6);
            if (wallEdges == 0)
            {
                continue;
            }
            float2 cMin = float2(cell);
            float2 cMax = cMin + 1.0f.xx;
            for (int d = 0; d < 4; d++)
            {
                if ((wallEdges & (1 << d)) == 0)
                {
                    continue;
                }
                if (d == 0)
                {
                    _10360 = int2(-1, 0);
                }
                else
                {
                    if (d == 1)
                    {
                        _10366 = int2(1, 0);
                    }
                    else
                    {
                        bool2 _10372 = (d == 2).xx;
                        _10366 = int2(_10372.x ? int2(0, -1).x : int2(0, 1).x, _10372.y ? int2(0, -1).y : int2(0, 1).y);
                    }
                    _10360 = _10366;
                }
                int2 _step = _10360;
                float perpWeight = 1.0f - smoothstep(0.7599999904632568359375f, 0.949999988079071044921875f, -dot(float2(_step), horizN));
                if (perpWeight <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d == 0)
                {
                    _10393 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _10400 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10411 = cMin;
                        }
                        else
                        {
                            _10411 = float2(cMin.x, cMax.y);
                        }
                        _10400 = _10411;
                    }
                    _10393 = _10400;
                }
                float2 segA = _10393;
                if (d == 0)
                {
                    _10427 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _10438 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10445 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _10445 = cMax;
                        }
                        _10438 = _10445;
                    }
                    _10427 = _10438;
                }
                float2 segB = _10427;
                float frontHemi = smoothstep(0.14000000059604644775390625f, 0.449999988079071044921875f, max(dot(segA - planePos, horizN), dot(segB - planePos, horizN)));
                if (frontHemi <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d <= 1)
                {
                    _10479 = float2(segA.x, clamp(at.y, cMin.y, cMax.y));
                }
                else
                {
                    _10479 = float2(clamp(at.x, cMin.x, cMax.x), segA.y);
                }
                float2 closest = _10479;
                float dist = length(at - closest);
                if (dist >= 0.4600000083446502685546875f)
                {
                    continue;
                }
                float t = 1.0f - (dist / 0.4600000083446502685546875f);
                float term = ((0.550000011920928955078125f * exp((-dist) / 0.0900000035762786865234375f)) * (1.0f - smoothstep(0.23999999463558197021484375f, 0.4600000083446502685546875f, dist))) + ((0.449999988079071044921875f * t) * t);
                occ = max(occ, (perpWeight * frontHemi) * term);
            }
            if ((wallEdges & 16) != 0)
            {
                float2 diagN = float2(-0.707106769084930419921875f, 0.707106769084930419921875f);
                float perpWeight_1 = 1.0f - smoothstep(0.800000011920928955078125f, 0.9700000286102294921875f, abs(dot(diagN, horizN)));
                float frontHemi_1 = smoothstep(0.14000000059604644775390625f, 0.449999988079071044921875f, max(dot(cMin - planePos, horizN), dot(cMax - planePos, horizN)));
                if ((perpWeight_1 * frontHemi_1) > 0.001000000047497451305389404296875f)
                {
                    float proj = clamp(0.5f * ((at.x - cMin.x) + (at.y - cMin.y)), 0.0f, 1.0f);
                    float dist_1 = length(at - (cMin + proj.xx));
                    if (dist_1 < 0.4600000083446502685546875f)
                    {
                        float t_1 = 1.0f - (dist_1 / 0.4600000083446502685546875f);
                        float term_1 = ((0.5f * exp((-dist_1) / 0.0900000035762786865234375f)) * (1.0f - smoothstep(0.23999999463558197021484375f, 0.4600000083446502685546875f, dist_1))) + ((0.4000000059604644775390625f * t_1) * t_1);
                        occ = max(occ, (perpWeight_1 * frontHemi_1) * term_1);
                    }
                }
            }
            if ((wallEdges & 32) != 0)
            {
                float2 diagN_1 = 0.707106769084930419921875f.xx;
                float perpWeight_2 = 1.0f - smoothstep(0.800000011920928955078125f, 0.9700000286102294921875f, abs(dot(diagN_1, horizN)));
                float2 segA_1 = float2(cMin.x, cMax.y);
                float2 segB_1 = float2(cMax.x, cMin.y);
                float frontHemi_2 = smoothstep(0.14000000059604644775390625f, 0.449999988079071044921875f, max(dot(segA_1 - planePos, horizN), dot(segB_1 - planePos, horizN)));
                if ((perpWeight_2 * frontHemi_2) > 0.001000000047497451305389404296875f)
                {
                    float proj_1 = clamp(0.5f * ((at.x - cMin.x) - (at.y - cMax.y)), 0.0f, 1.0f);
                    float dist_2 = length(at - float2(cMin.x + proj_1, cMax.y - proj_1));
                    if (dist_2 < 0.4600000083446502685546875f)
                    {
                        float t_2 = 1.0f - (dist_2 / 0.4600000083446502685546875f);
                        float term_2 = ((0.5f * exp((-dist_2) / 0.0900000035762786865234375f)) * (1.0f - smoothstep(0.23999999463558197021484375f, 0.4600000083446502685546875f, dist_2))) + ((0.4000000059604644775390625f * t_2) * t_2);
                        occ = max(occ, (perpWeight_2 * frontHemi_2) * term_2);
                    }
                }
            }
        }
    }
    return clamp(occ, 0.0f, 1.0f);
}

float sampleHullSlice(float2 op, float key, int yOffset, int2 sliceMax, float pad)
{
    float2 p = op - 0.5f.xx;
    int2 i0 = int2(floor(p));
    float2 f = clamp(p - float2(i0), 0.0f.xx, 1.0f.xx);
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
    float _3085;
    if (f00 == 0)
    {
        _3085 = 0.0f;
    }
    else
    {
        _3085 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f00) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _3085;
    float _3118;
    if (f10 == 0)
    {
        _3118 = 0.0f;
    }
    else
    {
        _3118 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f10) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _3118;
    float _3150;
    if (f01 == 0)
    {
        _3150 = 0.0f;
    }
    else
    {
        _3150 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f01) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _3150;
    float _3182;
    if (f11 == 0)
    {
        _3182 = 0.0f;
    }
    else
    {
        _3182 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f11) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _3182;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float dualViewHullAtPrecomp(float3 q, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float spreadPx)
{
    float pad = 0.180000007152557373046875f + (0.0199999995529651641845703125f * spreadPx);
    float2 op0 = float2(((q.x - q.y) + lotSz.x) * 16.0f, (((q.x + q.y) * 8.0f) - (q.z * 20.0f)) + topMarginHalf);
    bool _3275 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3285;
    if (!_3275)
    {
        _3285 = op0.x >= float(oSize.x);
    }
    else
    {
        _3285 = _3275;
    }
    bool _3294;
    if (!_3285)
    {
        _3294 = op0.y >= float(halfH);
    }
    else
    {
        _3294 = _3285;
    }
    if (_3294)
    {
        return 0.0f;
    }
    float key0 = (q.x + q.y) + (0.800000011920928955078125f * q.z);
    float2 param = op0;
    float param_1 = key0;
    int param_2 = 0;
    int2 param_3 = sliceMax;
    float param_4 = pad;
    float in0 = sampleHullSlice(param, param_1, param_2, param_3, param_4);
    if (in0 <= 0.00999999977648258209228515625f)
    {
        return 0.0f;
    }
    float3 qB = float3(lotSz.y - q.y, q.x, q.z);
    float2 op1 = float2(((qB.x - qB.y) + lotSz.x) * 16.0f, (((qB.x + qB.y) * 8.0f) - (qB.z * 20.0f)) + topMarginHalf);
    bool _3361 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3371;
    if (!_3361)
    {
        _3371 = op1.x >= float(oSize.x);
    }
    else
    {
        _3371 = _3361;
    }
    bool _3380;
    if (!_3371)
    {
        _3380 = op1.y >= float(halfH);
    }
    else
    {
        _3380 = _3371;
    }
    if (_3380)
    {
        return 0.0f;
    }
    float key1 = (qB.x + qB.y) + (0.800000011920928955078125f * qB.z);
    float2 param_5 = op1;
    float param_6 = key1;
    int param_7 = halfH;
    int2 param_8 = sliceMax;
    float param_9 = pad;
    float in1 = sampleHullSlice(param_5, param_6, param_7, param_8, param_9);
    return min(in0, in1);
}

float voxelWallAO(float3 here, float2 horizN, float floorZ, int2 vSize, int vHalfH, float vTopMarginHalf, int2 vSliceMax, float2 lotSz)
{
    float2 tang = float2(-horizN.y, horizN.x);
    float2 faceAt = (here.xy + ambient_frame.w.xx) + (horizN * 0.2199999988079071044921875f);
    int2 faceCell = int2(floor(faceAt));
    int2 param = faceCell;
    float param_1 = here.z;
    float param_2 = here.z;
    float param_3 = 0.1500000059604644775390625f;
    int wallRow = storyRowAt(param, param_1, param_2, param_3);
    int2 param_4 = faceCell;
    int param_5 = wallRow;
    float2 param_6 = frac(faceAt);
    int faceRoom = effectiveRoomAt(param_4, param_5, param_6);
    float ceilLim = (floorZ + 2.9500000476837158203125f) - 0.14000000059604644775390625f;
    float floorLim = floorZ + 0.119999997317790985107421875f;
    float sum = 0.0f;
    float wSum = 0.0f;
    float _11625;
    for (int i = 0; i < 8; i++)
    {
        float3 o = _11549[i];
        float qz = here.z + o.z;
        if (((i >= 4) && (i <= 5)) && (qz > ceilLim))
        {
            continue;
        }
        if ((i >= 6) && (qz < floorLim))
        {
            continue;
        }
        float3 q = float3((here.xy + (horizN * o.x)) + (tang * o.y), qz);
        float2 qAt = q.xy + ambient_frame.w.xx;
        int2 qCell = int2(floor(qAt));
        int2 param_7 = qCell;
        int param_8 = wallRow;
        float2 param_9 = frac(qAt);
        float sameRoom = float(effectiveRoomAt(param_7, param_8, param_9) == faceRoom);
        if (sameRoom > 0.5f)
        {
            float3 param_10 = q;
            int2 param_11 = vSize;
            int param_12 = vHalfH;
            float param_13 = vTopMarginHalf;
            int2 param_14 = vSliceMax;
            float2 param_15 = lotSz;
            float param_16 = 0.75f;
            _11625 = dualViewHullAtPrecomp(param_10, param_11, param_12, param_13, param_14, param_15, param_16);
        }
        else
        {
            _11625 = 0.0f;
        }
        float occ = _11625;
        sum += (occ * _11646[i]);
        wSum += _11646[i];
    }
    float raw = sum / max(wSum, 9.9999997473787516355514526367188e-05f);
    return clamp((raw - 0.0350000001490116119384765625f) * 1.32000005245208740234375f, 0.0f, 1.0f);
}

float simWallProximityAO(float3 here, float2 horizN)
{
    if (ambient_shadowView.w <= 0.5f)
    {
        return 0.0f;
    }
    float3 probe = float3(here.xy + (horizN * 0.2199999988079071044921875f), here.z);
    float3 param = probe;
    float2 sc = sceneOf(param);
    float2 wp = ambient_shadowView.xy + (sc * ambient_shadowView.z);
    bool _11710 = wp.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _11720;
    if (!_11710)
    {
        _11720 = wp.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _11720 = _11710;
    }
    bool _11730;
    if (!_11720)
    {
        _11730 = wp.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _11730 = _11720;
    }
    bool _11740;
    if (!_11730)
    {
        _11740 = wp.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _11740 = _11730;
    }
    if (_11740)
    {
        return 0.0f;
    }
    uint _11747_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _11747_dummy_parameter)));
    bool _11752 = any(bool2(wp.x < 6.0f.xx.x, wp.y < 6.0f.xx.y));
    bool _11762;
    if (!_11752)
    {
        float2 _11759 = wSize - 6.0f.xx;
        _11762 = any(bool2(wp.x >= _11759.x, wp.y >= _11759.y));
    }
    else
    {
        _11762 = _11752;
    }
    if (_11762)
    {
        return 0.0f;
    }
    int2 ic = int2(floor(wp));
    float dMin = worldDepthMap.Load(int3(ic, 0)).x;
    dMin = min(dMin, worldDepthMap.Load(int3(ic + int2(-5, 0), 0)).x);
    dMin = min(dMin, worldDepthMap.Load(int3(ic + int2(5, 0), 0)).x);
    if (dMin >= 0.99989998340606689453125f)
    {
        return 0.0f;
    }
    float2 tang = float2(-horizN.y, horizN.x);
    float3 param_1 = float3(here.xy + (horizN * 0.14000000059604644775390625f), here.z);
    float param_2 = 0.14000000059604644775390625f;
    float o0 = dynamicSimOccAt(param_1, param_2);
    float3 param_3 = float3((here.xy + (horizN * 0.25f)) + (tang * 0.100000001490116119384765625f), here.z + 0.039999999105930328369140625f);
    float param_4 = 0.1500000059604644775390625f;
    float o1 = dynamicSimOccAt(param_3, param_4);
    float3 param_5 = float3((here.xy + (horizN * 0.25f)) - (tang * 0.100000001490116119384765625f), here.z + 0.039999999105930328369140625f);
    float param_6 = 0.1500000059604644775390625f;
    float o2 = dynamicSimOccAt(param_5, param_6);
    float3 param_7 = float3(here.xy + (horizN * 0.37999999523162841796875f), here.z - 0.0599999986588954925537109375f);
    float param_8 = 0.1599999964237213134765625f;
    float o3 = dynamicSimOccAt(param_7, param_8);
    return clamp((((0.37999999523162841796875f * o0) + (0.23999999463558197021484375f * o1)) + (0.23999999463558197021484375f * o2)) + (0.14000000059604644775390625f * o3), 0.0f, 1.0f);
}

float spriteWallProximityAO(float3 here, int row, float storySpriteZ)
{
    float2 at = here.xy + ambient_frame.w.xx;
    int2 cell = int2(floor(at));
    float2 u = frac(at);
    int2 param = cell;
    int param_1 = 3;
    int param_2 = row;
    int wEdges = maskCatAt(param, param_1, param_2);
    if (storySpriteZ > 0.319999992847442626953125f)
    {
        int upMask = (((wEdges & 64) != 0) ? 3 : 0) | (((wEdges & 128) != 0) ? 60 : 0);
        wEdges &= upMask;
    }
    wEdges &= 63;
    if (wEdges == 0)
    {
        return 0.0f;
    }
    float occ = 0.0f;
    float _10164;
    float _10172;
    float _10181;
    for (int d = 0; d < 4; d++)
    {
        if ((wEdges & (1 << d)) == 0)
        {
            continue;
        }
        if (d == 0)
        {
            _10164 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _10172 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _10181 = u.y;
                }
                else
                {
                    _10181 = 1.0f - u.y;
                }
                _10172 = _10181;
            }
            _10164 = _10172;
        }
        float dist = _10164;
        if (dist >= 0.439999997615814208984375f)
        {
            continue;
        }
        float t = 1.0f - (dist / 0.439999997615814208984375f);
        occ += ((0.519999980926513671875f * t) * t);
    }
    if ((wEdges & 16) != 0)
    {
        float dist_1 = abs(u.x - u.y) * 0.707106769084930419921875f;
        if (dist_1 < 0.439999997615814208984375f)
        {
            float t_1 = 1.0f - (dist_1 / 0.439999997615814208984375f);
            occ += ((0.4600000083446502685546875f * t_1) * t_1);
        }
    }
    if ((wEdges & 32) != 0)
    {
        float dist_2 = abs((u.x + u.y) - 1.0f) * 0.707106769084930419921875f;
        if (dist_2 < 0.439999997615814208984375f)
        {
            float t_2 = 1.0f - (dist_2 / 0.439999997615814208984375f);
            occ += ((0.4600000083446502685546875f * t_2) * t_2);
        }
    }
    return clamp(occ, 0.0f, 1.0499999523162841796875f);
}

bool inCellPart(int part, float2 localU)
{
    if (part == 0)
    {
        return true;
    }
    float2 _5468;
    if (part == 1)
    {
        _5468 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _5474;
        if (part == 2)
        {
            _5474 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _5480 = (part == 3).xx;
            _5474 = float2(_5480.x ? (-1.0f).xx.x : 1.0f.xx.x, _5480.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _5468 = _5474;
    }
    float2 toward = _5468;
    return dot(localU - 0.5f.xx, toward) >= 0.0f;
}

float lampFoundationVis(float3 here, float3 lampLot)
{
    bool3 _5524 = (here.z < lampLot.z).xxx;
    float3 lo = float3(_5524.x ? here.x : lampLot.x, _5524.y ? here.y : lampLot.y, _5524.z ? here.z : lampLot.z);
    bool3 _5534 = (here.z < lampLot.z).xxx;
    float3 hi = float3(_5534.x ? lampLot.x : here.x, _5534.y ? lampLot.y : here.y, _5534.z ? lampLot.z : here.z);
    int2 hiCell = int2(floor(hi.xy + ambient_frame.w.xx));
    int2 param = hiCell;
    int param_1 = 1;
    int param_2 = 0;
    if (maskCatAt(param, param_1, param_2) == 0)
    {
        return 1.0f;
    }
    int2 param_3 = hiCell;
    int param_4 = 0;
    float param_5 = lo.z;
    float topZ = floorAt(param_3, param_4, param_5);
    float depth = topZ - lo.z;
    bool _5568 = depth < 0.0599999986588954925537109375f;
    bool _5577;
    if (!_5568)
    {
        _5577 = hi.z < (topZ + 0.0500000007450580596923828125f);
    }
    else
    {
        _5577 = _5568;
    }
    if (_5577)
    {
        return 1.0f;
    }
    float t = depth / (hi.z - lo.z);
    float2 dirXY = hi.xy - lo.xy;
    float lenXY = length(dirXY);
    float2 _5607;
    if (lenXY > 9.9999997473787516355514526367188e-05f)
    {
        _5607 = (dirXY / lenXY.xx) * 0.039999999105930328369140625f;
    }
    else
    {
        _5607 = 0.0f.xx;
    }
    float2 p = ((lo.xy + (dirXY * t)) + _5607) + ambient_frame.w.xx;
    int2 c = int2(floor(p));
    int2 param_6 = c;
    int param_7 = 2;
    int param_8 = 0;
    int bits = maskCatAt(param_6, param_7, param_8);
    bool _5634 = (bits & 8) == 0;
    bool _5649;
    if (!_5634)
    {
        int2 param_9 = c;
        int param_10 = 0;
        float param_11 = topZ - 1.0f;
        _5649 = abs(floorAt(param_9, param_10, param_11) - topZ) > 0.20000000298023223876953125f;
    }
    else
    {
        _5649 = _5634;
    }
    bool _5663;
    if (!_5649)
    {
        int param_12 = bits & 7;
        float2 param_13 = p - float2(c);
        _5663 = !inCellPart(param_12, param_13);
    }
    else
    {
        _5663 = _5649;
    }
    if (_5663)
    {
        return 1.0f;
    }
    return 1.0f - smoothstep(0.0599999986588954925537109375f, 0.14000000059604644775390625f, depth);
}

bool hasFloorSlabAt(int2 cell, int row, float2 localU)
{
    int2 param = cell;
    int param_1 = 1;
    int param_2 = row;
    if (maskCatAt(param, param_1, param_2) == 0)
    {
        return false;
    }
    int2 param_3 = cell;
    int param_4 = 2;
    int param_5 = row;
    int param_6 = maskCatAt(param_3, param_4, param_5) & 7;
    float2 param_7 = localU;
    return inCellPart(param_6, param_7);
}

float lampFloorVis(float3 here, float3 lampLot, float onFlatFloor)
{
    float3 param = here;
    float3 param_1 = lampLot;
    float foundationVis = lampFoundationVis(param, param_1);
    if (foundationVis <= 0.00999999977648258209228515625f)
    {
        return 0.0f;
    }
    int stories = indoorStories();
    if (stories <= 1)
    {
        return foundationVis;
    }
    int2 hCell = int2(floor(here.xy + ambient_frame.w.xx));
    int2 lCell = int2(floor(lampLot.xy + ambient_frame.w.xx));
    float zMin = min(here.z, lampLot.z);
    int2 param_2 = hCell;
    int param_3 = 0;
    float param_4 = -10000.0f;
    int2 param_5 = lCell;
    int param_6 = 0;
    float param_7 = -10000.0f;
    float base0 = max(floorAt(param_2, param_3, param_4), floorAt(param_5, param_6, param_7));
    if (base0 < (-1000.0f))
    {
        base0 = zMin;
    }
    float zMax = max(here.z, lampLot.z);
    float dz = here.z - lampLot.z;
    int sMin = max(1, int(floor(((zMin - base0) - 0.300000011920928955078125f) / 2.9500000476837158203125f)));
    int sMax = min((stories - 1), int(ceil(((zMax - base0) + 0.300000011920928955078125f) / 2.9500000476837158203125f)));
    float _5826;
    for (int s = sMin; s <= sMax; s++)
    {
        float nomZ = base0 + (float(s) * 2.9500000476837158203125f);
        bool _5785 = nomZ > (zMin + 0.0500000007450580596923828125f);
        bool _5792;
        if (_5785)
        {
            _5792 = nomZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _5792 = _5785;
        }
        bool between = _5792;
        bool _5795 = onFlatFloor > 0.5f;
        bool _5804;
        if (_5795)
        {
            _5804 = lampLot.z < (here.z - 0.20000000298023223876953125f);
        }
        else
        {
            _5804 = _5795;
        }
        bool _5813;
        if (_5804)
        {
            _5813 = abs(here.z - nomZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _5813 = _5804;
        }
        bool underReceiverFloor = _5813;
        if ((!between) && (!underReceiverFloor))
        {
            continue;
        }
        if (abs(dz) > 9.9999997473787516355514526367188e-05f)
        {
            _5826 = clamp((nomZ - lampLot.z) / dz, 0.0f, 1.0f);
        }
        else
        {
            _5826 = 1.0f;
        }
        float t = _5826;
        float2 p = lerp(lampLot.xy, here.xy, t.xx) + ambient_frame.w.xx;
        int2 c = int2(floor(p));
        int2 param_8 = c;
        int param_9 = s;
        float param_10 = nomZ;
        float slabZ = floorAt(param_8, param_9, param_10);
        bool _5866 = slabZ > (zMin + 0.0500000007450580596923828125f);
        bool _5873;
        if (_5866)
        {
            _5873 = slabZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _5873 = _5866;
        }
        bool slabBetween = _5873;
        bool _5876 = onFlatFloor > 0.5f;
        bool _5884;
        if (_5876)
        {
            _5884 = lampLot.z < (slabZ - 0.20000000298023223876953125f);
        }
        else
        {
            _5884 = _5876;
        }
        bool _5893;
        if (_5884)
        {
            _5893 = abs(here.z - slabZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _5893 = _5884;
        }
        bool slabUnderFloor = _5893;
        bool _5896 = slabBetween || slabUnderFloor;
        bool _5909;
        if (_5896)
        {
            int2 param_11 = c;
            int param_12 = s;
            float2 param_13 = p - float2(c);
            _5909 = hasFloorSlabAt(param_11, param_12, param_13);
        }
        else
        {
            _5909 = _5896;
        }
        if (_5909)
        {
            return 0.0f;
        }
    }
    return foundationVis;
}

float lampWallVis(float3 here, float3 lampLot, float onFlatFloor, float2 horizN)
{
    float2 start = (here.xy + ambient_frame.w.xx) + (horizN * (0.14000000059604644775390625f * (1.0f - onFlatFloor)));
    float2 end = lampLot.xy + ambient_frame.w.xx;
    float2 deltaXY = end - start;
    float distXY = length(deltaXY);
    if (distXY < 0.07999999821186065673828125f)
    {
        return 1.0f;
    }
    uint _5954_dummy_parameter;
    int2 maskTexSize = int2(spvTextureSize(indoorMap, uint(0), _5954_dummy_parameter));
    int2 param = maskTexSize;
    int maskBandH = indoorBandH(param);
    int stories = max(1, (maskTexSize.y / max(1, (5 * maskBandH))));
    float2 direction = deltaXY / distXY.xx;
    float rise = (lampLot.z - here.z) / distXY;
    float topGuard = lerp(0.0f, 0.119999997317790985107421875f, onFlatFloor);
    int2 cell = int2(floor(start));
    int2 stepDir = int2(sign(direction));
    float2 safeDir = direction + (float2(bool2(direction.x == 0.0f.xx.x, direction.y == 0.0f.xx.y)) * 9.9999997473787516355514526367188e-06f);
    float2 stepDelta = abs(1.0f.xx / safeDir);
    float2 next = ((float2(cell) + max(float2(stepDir), 0.0f.xx)) - start) / safeDir;
    float maxT = distXY - 0.0500000007450580596923828125f;
    float vis = 1.0f;
    float tPrev = 0.0f;
    float _6092;
    float _6163;
    float _6186;
    float _6263;
    int2 _6339;
    float _6373;
    float2 _6411;
    int _6427;
    int _6448;
    float _6482;
    int2 _6548;
    for (int i = 0; i < 28; i++)
    {
        bool _6032 = cell.x < 0;
        bool _6038;
        if (_6032)
        {
            _6038 = stepDir.x <= 0;
        }
        else
        {
            _6038 = _6032;
        }
        bool _6053;
        if (!_6038)
        {
            bool _6046 = cell.x >= maskTexSize.x;
            bool _6052;
            if (_6046)
            {
                _6052 = stepDir.x >= 0;
            }
            else
            {
                _6052 = _6046;
            }
            _6053 = _6052;
        }
        else
        {
            _6053 = _6038;
        }
        bool _6066;
        if (!_6053)
        {
            bool _6059 = cell.y < 0;
            bool _6065;
            if (_6059)
            {
                _6065 = stepDir.y <= 0;
            }
            else
            {
                _6065 = _6059;
            }
            _6066 = _6065;
        }
        else
        {
            _6066 = _6053;
        }
        bool _6080;
        if (!_6066)
        {
            bool _6073 = cell.y >= maskBandH;
            bool _6079;
            if (_6073)
            {
                _6079 = stepDir.y >= 0;
            }
            else
            {
                _6079 = _6073;
            }
            _6080 = _6079;
        }
        else
        {
            _6080 = _6066;
        }
        if (_6080)
        {
            break;
        }
        bool alongX = next.x < next.y;
        if (alongX)
        {
            _6092 = next.x;
        }
        else
        {
            _6092 = next.y;
        }
        float t = _6092;
        float segEnd = min(t, maxT);
        int2 param_1 = cell;
        int param_2 = 1;
        int param_3 = 0;
        int cellCode0 = maskCatAt(param_1, param_2, param_3);
        if ((segEnd > tPrev) && (cellCode0 != 0))
        {
            float zMid = here.z + ((0.5f * (tPrev + segEnd)) * rise);
            float cellBase0 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
            int rowCell = clamp(int(floor(((zMid - cellBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
            int2 param_4 = cell;
            int param_5 = 2;
            int param_6 = rowCell;
            int part = maskCatAt(param_4, param_5, param_6) & 7;
            if (part != 0)
            {
                if (part <= 2)
                {
                    _6163 = direction.x - direction.y;
                }
                else
                {
                    _6163 = direction.x + direction.y;
                }
                float denom = _6163;
                if (abs(denom) > 9.9999997473787516355514526367188e-05f)
                {
                    if (part <= 2)
                    {
                        _6186 = ((start.y - float(cell.y)) - (start.x - float(cell.x))) / denom;
                    }
                    else
                    {
                        _6186 = ((1.0f - (start.x - float(cell.x))) - (start.y - float(cell.y))) / denom;
                    }
                    float tDiag = _6186;
                    bool _6226 = tDiag > max(tPrev, 0.02999999932944774627685546875f);
                    bool _6233;
                    if (_6226)
                    {
                        _6233 = tDiag <= (segEnd + 9.9999997473787516355514526367188e-05f);
                    }
                    else
                    {
                        _6233 = _6226;
                    }
                    if (_6233)
                    {
                        float2 uDiag = (start + (direction * tDiag)) - float2(cell);
                        bool _6249 = all(bool2(uDiag.x >= (-0.00999999977648258209228515625f).xx.x, uDiag.y >= (-0.00999999977648258209228515625f).xx.y));
                        bool _6257;
                        if (_6249)
                        {
                            _6257 = all(bool2(uDiag.x <= 1.0099999904632568359375f.xx.x, uDiag.y <= 1.0099999904632568359375f.xx.y));
                        }
                        else
                        {
                            _6257 = _6249;
                        }
                        if (_6257)
                        {
                            if (rowCell == 0)
                            {
                                _6263 = cellBase0;
                            }
                            else
                            {
                                int2 param_7 = cell;
                                int param_8 = rowCell;
                                float param_9 = cellBase0 + (float(rowCell) * 2.9500000476837158203125f);
                                _6263 = floorAt(param_7, param_8, param_9);
                            }
                            float floorH = _6263;
                            if (min(here.z, lampLot.z) < ((floorH + 2.9500000476837158203125f) - topGuard))
                            {
                                float relH = (here.z + (tDiag * rise)) - floorH;
                                float pen = 0.0500000007450580596923828125f + (0.02999999932944774627685546875f * tDiag);
                                float wallV = smoothstep(-0.039999999105930328369140625f, 0.039999999105930328369140625f, relH) * (1.0f - smoothstep(2.9500000476837158203125f - pen, 2.9500000476837158203125f + pen, relH));
                                vis = min(vis, 1.0f - wallV);
                                if (vis <= 0.00999999977648258209228515625f)
                                {
                                    return 0.0f;
                                }
                            }
                        }
                    }
                }
            }
        }
        if (t > maxT)
        {
            break;
        }
        if (t > 0.02999999932944774627685546875f)
        {
            if (alongX)
            {
                _6339 = int2(stepDir.x, 0);
            }
            else
            {
                _6339 = int2(0, stepDir.y);
            }
            int2 to = cell + _6339;
            int2 param_10 = to;
            int param_11 = 1;
            int param_12 = 0;
            int toCode0 = maskCatAt(param_10, param_11, param_12);
            if ((cellCode0 | toCode0) != 0)
            {
                float zCross = here.z + (t * rise);
                if (cellCode0 != 0)
                {
                    _6373 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
                }
                else
                {
                    _6373 = ambient_contact.w + (float(toCode0 - 1) / 8.0f);
                }
                float base0 = _6373;
                int row = clamp(int(floor(((zCross - base0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
                float2 crossing = start + (direction * t);
                if (alongX)
                {
                    _6411 = float2(float(stepDir.x), 0.0f);
                }
                else
                {
                    _6411 = float2(0.0f, float(stepDir.y));
                }
                float2 edgeStep = _6411;
                if (cellCode0 != 0)
                {
                    int2 param_13 = cell;
                    int param_14 = row;
                    float2 param_15 = (crossing - float2(cell)) - (edgeStep * 0.00999999977648258209228515625f);
                    _6427 = effectiveRoomAt(param_13, param_14, param_15);
                }
                else
                {
                    _6427 = 0;
                }
                int roomA = _6427;
                if (toCode0 != 0)
                {
                    int2 param_16 = to;
                    int param_17 = row;
                    float2 param_18 = (crossing - float2(to)) + (edgeStep * 0.00999999977648258209228515625f);
                    _6448 = effectiveRoomAt(param_16, param_17, param_18);
                }
                else
                {
                    _6448 = 0;
                }
                int roomB = _6448;
                bool _6468 = roomA != roomB;
                bool _6476;
                if (_6468)
                {
                    _6476 = (roomA > 0) || (roomB > 0);
                }
                else
                {
                    _6476 = _6468;
                }
                if (_6476)
                {
                    if (row == 0)
                    {
                        _6482 = base0;
                    }
                    else
                    {
                        int2 param_19 = to;
                        int param_20 = row;
                        float param_21 = base0 + (float(row) * 2.9500000476837158203125f);
                        int2 param_22 = cell;
                        int param_23 = row;
                        float param_24 = floorAt(param_19, param_20, param_21);
                        _6482 = floorAt(param_22, param_23, param_24);
                    }
                    float floorH_1 = _6482;
                    if (min(here.z, lampLot.z) < ((floorH_1 + 2.9500000476837158203125f) - topGuard))
                    {
                        float relH_1 = zCross - floorH_1;
                        float pen_1 = 0.0500000007450580596923828125f + (0.02999999932944774627685546875f * t);
                        float wallV_1 = smoothstep(-0.039999999105930328369140625f, 0.039999999105930328369140625f, relH_1) * (1.0f - smoothstep(2.9500000476837158203125f - pen_1, 2.9500000476837158203125f + pen_1, relH_1));
                        vis = min(vis, 1.0f - wallV_1);
                        if (vis <= 0.00999999977648258209228515625f)
                        {
                            return 0.0f;
                        }
                    }
                }
            }
            cell = to;
        }
        else
        {
            if (alongX)
            {
                _6548 = int2(stepDir.x, 0);
            }
            else
            {
                _6548 = int2(0, stepDir.y);
            }
            cell += _6548;
        }
        tPrev = t;
        if (alongX)
        {
            next.x += stepDelta.x;
        }
        else
        {
            next.y += stepDelta.y;
        }
    }
    return vis;
}

int lampSampleMode(float3 q, float3 lampLot, bool isFire)
{
    float xy = length(q.xy - lampLot.xy);
    if (isFire)
    {
        return int(xy >= 0.449999988079071044921875f);
    }
    if (xy >= 0.4199999868869781494140625f)
    {
        return 1;
    }
    return (q.z > (lampLot.z - 0.5f)) ? 0 : 2;
}

bool voxelColumnOverlap(float2 xy, float qMinZ, float qMaxZ, int vAoSize, int vAoYBase, float2 lotSz)
{
    bool _4943 = xy.x < (-0.449999988079071044921875f);
    bool _4950;
    if (!_4943)
    {
        _4950 = xy.y < (-0.449999988079071044921875f);
    }
    else
    {
        _4950 = _4943;
    }
    bool _4960;
    if (!_4950)
    {
        _4960 = xy.x > (lotSz.x + 0.449999988079071044921875f);
    }
    else
    {
        _4960 = _4950;
    }
    bool _4970;
    if (!_4960)
    {
        _4970 = xy.y > (lotSz.y + 0.449999988079071044921875f);
    }
    else
    {
        _4970 = _4960;
    }
    if (_4970)
    {
        return false;
    }
    int2 cg = clamp(int2(floor(xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
    int y = vAoYBase + cg.y;
    int allMaxB = int((voxelMap.Load(int3(int2(cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _5001 = allMaxB == 0;
    bool _5014;
    if (!_5001)
    {
        _5014 = qMinZ > ((float(allMaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _5014 = _5001;
    }
    if (_5014)
    {
        return false;
    }
    int allMinB = int((voxelMap.Load(int3(int2(vAoSize + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _5033 = allMinB > 0;
    bool _5044;
    if (_5033)
    {
        _5044 = qMaxZ < ((float(allMinB - 1) * 0.125f) - 4.38000011444091796875f);
    }
    else
    {
        _5044 = _5033;
    }
    if (_5044)
    {
        return false;
    }
    int s1MaxB = int((voxelMap.Load(int3(int2((2 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _5064 = s1MaxB == 0;
    bool _5075;
    if (!_5064)
    {
        _5075 = qMinZ > ((float(s1MaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _5075 = _5064;
    }
    if (_5075)
    {
        int upMinB = int((voxelMap.Load(int3(int2((3 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
        bool _5094 = upMinB == 0;
        bool _5105;
        if (!_5094)
        {
            _5105 = qMaxZ < ((float(upMinB - 1) * 0.125f) - 4.38000011444091796875f);
        }
        else
        {
            _5105 = _5094;
        }
        if (_5105)
        {
            return false;
        }
    }
    return true;
}

float sampleHullIntervalSlice(float2 op, float kMin, float kMax, float pad, float kTop, int yOffset, int2 sliceMax, float2 invVSize)
{
    float2 p = op - 0.5f.xx;
    int2 i0 = int2(floor(p));
    int2 gi = clamp(i0, int2(0, 0), max((sliceMax - int2(1, 1)), int2(0, 0)));
    float2 gUv = (float2(gi) + float2(1.0f, float(yOffset) + 1.0f)) * invVSize;
    float4 gR = voxelMap.GatherRed(_voxelMap_sampler, gUv) * 255.0f;
    float maxR = max(max(gR.x, gR.y), max(gR.z, gR.w));
    bool _4241 = maxR < 0.5f;
    bool _4252;
    if (!_4241)
    {
        _4252 = (maxR - 14.8999996185302734375f) < (kMin - pad);
    }
    else
    {
        _4252 = _4241;
    }
    if (_4252)
    {
        return 0.0f;
    }
    float4 gB = voxelMap.GatherBlue(_voxelMap_sampler, gUv) * 255.0f;
    bool _4266 = gR.x > 0.5f;
    bool _4276;
    if (_4266)
    {
        _4276 = (gR.x - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4276 = _4266;
    }
    bool _4287;
    if (_4276)
    {
        _4287 = (gB.x - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4287 = _4276;
    }
    bool _4290 = gR.y > 0.5f;
    bool _4300;
    if (_4290)
    {
        _4300 = (gR.y - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4300 = _4290;
    }
    bool _4310;
    if (_4300)
    {
        _4310 = (gB.y - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4310 = _4300;
    }
    bool _4313 = gR.z > 0.5f;
    bool _4323;
    if (_4313)
    {
        _4323 = (gR.z - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4323 = _4313;
    }
    bool _4333;
    if (_4323)
    {
        _4333 = (gB.z - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4333 = _4323;
    }
    bool _4336 = gR.w > 0.5f;
    bool _4346;
    if (_4336)
    {
        _4346 = (gR.w - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4346 = _4336;
    }
    bool _4356;
    if (_4346)
    {
        _4356 = (gB.w - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4356 = _4346;
    }
    bool4 cand = bool4(_4287, _4310, _4333, _4356);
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
    float _4588;
    if (f00 == 0)
    {
        _4588 = 0.0f;
    }
    else
    {
        _4588 = smoothstep(-pad, kTop, ((float(f00) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _4588;
    float _4622;
    if (f10 == 0)
    {
        _4622 = 0.0f;
    }
    else
    {
        _4622 = smoothstep(-pad, kTop, ((float(f10) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _4622;
    float _4656;
    if (f01 == 0)
    {
        _4656 = 0.0f;
    }
    else
    {
        _4656 = smoothstep(-pad, kTop, ((float(f01) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _4656;
    float _4690;
    if (f11 == 0)
    {
        _4690 = 0.0f;
    }
    else
    {
        _4690 = smoothstep(-pad, kTop, ((float(f11) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _4690;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float evalHullInterval3D(float3 qSub, float3 halfStepQ, float pad, float kTop, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float2 invVSize)
{
    float2 op0 = float2(((qSub.x - qSub.y) + lotSz.x) * 16.0f, (((qSub.x + qSub.y) * 8.0f) - (qSub.z * 20.0f)) + topMarginHalf);
    bool _4761 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _4771;
    if (!_4761)
    {
        _4771 = op0.x >= float(oSize.x);
    }
    else
    {
        _4771 = _4761;
    }
    bool _4780;
    if (!_4771)
    {
        _4780 = op0.y >= float(halfH);
    }
    else
    {
        _4780 = _4771;
    }
    if (_4780)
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
    bool _4868 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _4878;
    if (!_4868)
    {
        _4878 = op1.x >= float(oSize.x);
    }
    else
    {
        _4878 = _4868;
    }
    bool _4887;
    if (!_4878)
    {
        _4887 = op1.y >= float(halfH);
    }
    else
    {
        _4887 = _4878;
    }
    if (_4887)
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
    float2 _5142 = (-marginPx).xx;
    bool _5144 = any(bool2(op0Mid.x < _5142.x, op0Mid.y < _5142.y));
    bool _5156;
    if (!_5144)
    {
        _5156 = op0Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5156 = _5144;
    }
    bool _5167;
    if (!_5156)
    {
        _5167 = op0Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5167 = _5156;
    }
    if (_5167)
    {
        return;
    }
    float3 qBMid = float3(lotSz.y - qMid.y, qMid.x, qMid.z);
    float2 op1Mid = float2(((qBMid.x - qBMid.y) + lotSz.x) * 16.0f, (((qBMid.x + qBMid.y) * 8.0f) - (qBMid.z * 20.0f)) + topMarginHalf);
    float2 _5208 = (-marginPx).xx;
    bool _5210 = any(bool2(op1Mid.x < _5208.x, op1Mid.y < _5208.y));
    bool _5222;
    if (!_5210)
    {
        _5222 = op1Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5222 = _5210;
    }
    bool _5233;
    if (!_5222)
    {
        _5233 = op1Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5233 = _5222;
    }
    if (_5233)
    {
        return;
    }
    float3 halfStepQ = dQ * 0.5f;
    if (rTiles <= 0.048000000417232513427734375f)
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
    float3 offA = (uScaled * 0.560000002384185791015625f) + (vScaled * 0.23999999463558197021484375f);
    float3 offB = ((-uScaled) * 0.23999999463558197021484375f) + (vScaled * 0.560000002384185791015625f);
    if (laneLit.x > 0.006000000052154064178466796875f)
    {
        float3 param_10 = qMid - offA;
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
        float3 param_20 = qMid - offB;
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
        float3 param_30 = qMid + offB;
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
        float3 param_40 = qMid + offA;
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

float dynamicSimOccInterval(float2 wp, float2 wSize, float kMin, float kMax, float pad)
{
    bool _3866 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3876;
    if (!_3866)
    {
        float2 _3873 = wSize - 0.5f.xx;
        _3876 = any(bool2(wp.x >= _3873.x, wp.y >= _3873.y));
    }
    else
    {
        _3876 = _3866;
    }
    if (_3876)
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

void stepSimCone2(float3 qMid, float3 dQ, float pad, float rPx, float2 sunPerp, float distFade, float2 wSize, inout float2 simLaneLit)
{
    if (ambient_shadowView.w <= 0.5f)
    {
        return;
    }
    float2 sceneMid = float2(32.0f * (qMid.x - qMid.y), (16.0f * (qMid.x + qMid.y)) - (40.0f * qMid.z)) + ambient_frame.xy;
    float2 wpMid = ambient_shadowView.xy + (sceneMid * ambient_shadowView.z);
    float rBound = (0.5f * rPx) + 2.0f;
    bool _4019 = wpMid.x < (ambient_dynShadowBounds.x - rBound);
    bool _4030;
    if (!_4019)
    {
        _4030 = wpMid.y < (ambient_dynShadowBounds.y - rBound);
    }
    else
    {
        _4030 = _4019;
    }
    bool _4041;
    if (!_4030)
    {
        _4041 = wpMid.x > (ambient_dynShadowBounds.z + rBound);
    }
    else
    {
        _4041 = _4030;
    }
    bool _4052;
    if (!_4041)
    {
        _4052 = wpMid.y > (ambient_dynShadowBounds.w + rBound);
    }
    else
    {
        _4052 = _4041;
    }
    if (_4052)
    {
        return;
    }
    bool _4060 = any(bool2(wpMid.x < (-3.0f).xx.x, wpMid.y < (-3.0f).xx.y));
    bool _4070;
    if (!_4060)
    {
        float2 _4067 = wSize + 3.0f.xx;
        _4070 = any(bool2(wpMid.x >= _4067.x, wpMid.y >= _4067.y));
    }
    else
    {
        _4070 = _4060;
    }
    if (_4070)
    {
        return;
    }
    float kMid = (qMid.x + qMid.y) + (0.800000011920928955078125f * qMid.z);
    float dkHalf = 0.5f * abs((dQ.x + dQ.y) + (0.800000011920928955078125f * dQ.z));
    float kMin = kMid - dkHalf;
    float kMax = kMid + dkHalf;
    if (rPx <= 1.25f)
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
    float2 off = sunPerp * (0.449999988079071044921875f * rPx);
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

float2 hiddenAtWorld(float2 wp, float key, float2 wSize, float shellDepth, float frontSoft)
{
    bool _1973 = any(bool2(wp.x < 1.0f.xx.x, wp.y < 1.0f.xx.y));
    bool _1983;
    if (!_1973)
    {
        float2 _1980 = wSize - 1.0f.xx;
        _1983 = any(bool2(wp.x >= _1980.x, wp.y >= _1980.y));
    }
    else
    {
        _1983 = _1973;
    }
    if (_1983)
    {
        return 0.0f.xx;
    }
    float2 uv = wp / wSize;
    float4 wFront = worldDepthMap.GatherRed(_worldDepthMap_sampler, uv);
    if (min(min(wFront.x, wFront.y), min(wFront.z, wFront.w)) >= 0.99989998340606689453125f)
    {
        return 0.0f.xx;
    }
    float2 f = frac(wp - 0.5f.xx);
    float backSoft = max(0.12999999523162841796875f, 0.4799999892711639404296875f * shellDepth);
    float4 vFront = step(wFront, 0.99989998340606689453125f.xxxx);
    float4 bFront = ((0.62000000476837158203125f.xxxx - wFront) / 0.0030000000260770320892333984375f.xxxx) - key.xxxx;
    float4 vis = (vFront * smoothstep((0.37999999523162841796875f * shellDepth).xxxx, (0.819999992847442626953125f * shellDepth).xxxx, bFront)) * (1.0f.xxxx - smoothstep(1.85000002384185791015625f.xxxx, 2.75f.xxxx, bFront));
    float4 shlF = (vFront * clamp((bFront + (0.550000011920928955078125f * frontSoft).xxxx) / frontSoft.xxxx, 0.0f.xxxx, 1.0f.xxxx)) * clamp((shellDepth.xxxx - bFront) / backSoft.xxxx, 0.0f.xxxx, 1.0f.xxxx);
    float4 shl = shlF;
    if (min(min(shlF.x, shlF.y), min(shlF.z, shlF.w)) < 0.9900000095367431640625f)
    {
        float4 wBack = worldBackDepthMap.GatherRed(_worldBackDepthMap_sampler, uv);
        float4 vBack = step(9.9999997473787516355514526367188e-05f.xxxx, wBack) * step(wBack, 0.99989998340606689453125f.xxxx);
        float4 bBack = ((0.62000000476837158203125f.xxxx - wBack) / 0.0030000000260770320892333984375f.xxxx) - key.xxxx;
        float4 shlB = (vBack * clamp((bBack + (0.550000011920928955078125f * frontSoft).xxxx) / frontSoft.xxxx, 0.0f.xxxx, 1.0f.xxxx)) * clamp((shellDepth.xxxx - bBack) / backSoft.xxxx, 0.0f.xxxx, 1.0f.xxxx);
        shl = max(shlF, shlB);
    }
    return float2(lerp(lerp(vis.w, vis.z, f.x), lerp(vis.x, vis.y, f.x), f.y), lerp(lerp(shl.w, shl.z, f.x), lerp(shl.x, shl.y, f.x), f.y));
}

float2 hiddenAtSoft(float3 q, float spreadPx, float2 rayPerp, float2 rayDirPx, float keyPerPx, float shellDepth, float frontSoft, float2 diskJitter)
{
    float2 scene = float2(32.0f * (q.x - q.y), (16.0f * (q.x + q.y)) - (40.0f * q.z)) + ambient_frame.xy;
    float key = (q.x + q.y) + (0.800000011920928955078125f * q.z);
    if (ambient_shadowView.w > 0.5f)
    {
        uint _2229_dummy_parameter;
        float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _2229_dummy_parameter)));
        float2 wp = ambient_shadowView.xy + (scene * ambient_shadowView.z);
        float w1 = smoothstep(0.25f, 1.0f, spreadPx);
        float r = spreadPx * w1;
        float2 off = (rayPerp * (diskJitter.x * r)) + (rayDirPx * ((diskJitter.y * 0.7799999713897705078125f) * r));
        float kOff = keyPerPx * ((diskJitter.y * 0.7799999713897705078125f) * r);
        float2 param = wp + off;
        float param_1 = key + kOff;
        float2 param_2 = wSize;
        float param_3 = shellDepth;
        float param_4 = frontSoft;
        return hiddenAtWorld(param, param_1, param_2, param_3, param_4);
    }
    float2 pixel = floor(ambient_view.xy + (scene * ambient_view.z)) + 0.5f.xx;
    bool _2301 = any(bool2(pixel.x < 0.0f.xx.x, pixel.y < 0.0f.xx.y));
    bool _2310;
    if (!_2301)
    {
        _2310 = pixel.x >= ambient_extent.x;
    }
    else
    {
        _2310 = _2301;
    }
    bool _2319;
    if (!_2310)
    {
        _2319 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _2319 = _2310;
    }
    if (_2319)
    {
        return float2(1.0f, 0.0f);
    }
    float depth = depthMap.Load(int3(int2(pixel), 0)).x;
    if (depth < 1.0f)
    {
        float behind = ((0.62000000476837158203125f - depth) / 0.0030000000260770320892333984375f) - key;
        float backSoft = max(0.14000000059604644775390625f, 0.4799999892711639404296875f * shellDepth);
        return float2(clamp((behind + 0.0599999986588954925537109375f) / 0.180000007152557373046875f, 0.0f, 1.0f), clamp((behind + (0.550000011920928955078125f * frontSoft)) / frontSoft, 0.0f, 1.0f) * clamp((shellDepth - behind) / backSoft, 0.0f, 1.0f));
    }
    float ground = groundMap.Load(int3(int2(pixel), 0)).x;
    if (ground >= 1.0f)
    {
        return 0.0f.xx;
    }
    float2 param_5 = scene;
    float param_6 = ((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w;
    bool param_7 = true;
    float2 param_8 = ambient_frame.xy;
    float3 lot = lotPoint(param_5, param_6, param_7, param_8);
    return float2(clamp(((((lot.x + lot.y) + (0.800000011920928955078125f * lot.z)) - key) + 0.4000000059604644775390625f) / 0.300000011920928955078125f, 0.0f, 1.0f), 0.0f);
}

float lampMarch(float3 here, float3 lampLot, float onFlatFloor, float isVertical, float nUp, float2 horizN, bool isFire, float onSim)
{
    float3 origin = here + float3(horizN * (0.1599999964237213134765625f * isVertical), 0.0f);
    float3 toReceiver = origin - lampLot;
    float dist3D = length(toReceiver);
    float horizTop = smoothstep(0.75f, 0.920000016689300537109375f, nUp) * step(origin.z + 0.20000000298023223876953125f, lampLot.z);
    float receiverClear = lerp(lerp(0.4799999892711639404296875f, 0.14000000059604644775390625f, max(isVertical, horizTop)), 0.07999999821186065673828125f, onFlatFloor);
    receiverClear = lerp(receiverClear, 0.579999983310699462890625f, onSim);
    float rStart = isFire ? 0.519999980926513671875f : 0.4600000083446502685546875f;
    float rEnd = dist3D - receiverClear;
    if (rEnd <= (rStart + 0.02999999932944774627685546875f))
    {
        return 1.0f;
    }
    float3 outDir = toReceiver / dist3D.xxx;
    uint _6677_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _6677_dummy_parameter)));
    int2 hMax = int2(gridSize) - int2(1, 1);
    uint _6687_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _6687_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    float2 invVSize = 1.0f.xx / float2(max(vSize, int2(1, 1)));
    uint _6701_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _6701_dummy_parameter)));
    int _6705;
    if (hasVoxels)
    {
        int2 param = vSize;
        _6705 = voxelAoRows(param);
    }
    else
    {
        _6705 = 1;
    }
    int vAoRows = _6705;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _6732 = hasVoxels && (vAoSize > 0);
    bool _6741;
    if (_6732)
    {
        _6741 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _6741 = _6732;
    }
    bool hasColBounds = _6741;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    float2 rayProj = float2(32.0f * (outDir.x - outDir.y), (16.0f * (outDir.x + outDir.y)) - (40.0f * outDir.z));
    float projLen = length(rayProj);
    float2 _6783;
    if (projLen > 0.001000000047497451305389404296875f)
    {
        _6783 = rayProj / projLen.xx;
    }
    else
    {
        _6783 = float2(1.0f, 0.0f);
    }
    float2 rayDirPx = _6783;
    float2 rayPerp = float2(-rayDirPx.y, rayDirPx.x);
    float wScale = max(ambient_shadowView.z, 0.5f);
    float drBase = clamp(1.5f / max(projLen, 20.0f), 0.05200000107288360595703125f, 0.0719999969005584716796875f);
    float spanR = rEnd - rStart;
    float farAccel = max(0.0f, (spanR - (32.0f * drBase)) / 496.0f);
    float signedKeyRate = (outDir.x + outDir.y) + (0.800000011920928955078125f * outDir.z);
    float keyRate = abs(signedKeyRate);
    float keyPerPx = signedKeyRate / max(projLen * wScale, 1.0f);
    float horizLen = length(outDir.xy);
    float2 _6849;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _6849 = outDir.xy / horizLen.xx;
    }
    else
    {
        _6849 = float2(1.0f, 0.0f);
    }
    float2 lampAzimuth = _6849;
    float2 _6862;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _6862 = (float2(-outDir.y, outDir.x) / horizLen.xx) * 1.4500000476837158203125f;
    }
    else
    {
        _6862 = float2(1.4500000476837158203125f, 0.0f);
    }
    float2 perpTexel = _6862;
    float lightRadiusScenePx = isFire ? 11.0f : 7.0f;
    float2 diskJitter = 0.0f.xx;
    bool3 _6892 = (abs(outDir.z) < 0.920000016689300537109375f).xxx;
    float3 refAxis = float3(_6892.x ? float3(0.0f, 0.0f, 1.0f).x : float3(1.0f, 0.0f, 0.0f).x, _6892.y ? float3(0.0f, 0.0f, 1.0f).y : float3(1.0f, 0.0f, 0.0f).y, _6892.z ? float3(0.0f, 0.0f, 1.0f).z : float3(1.0f, 0.0f, 0.0f).z);
    float3 coneU = normalize(cross(outDir, refAxis));
    float3 coneV = cross(outDir, coneU);
    float4 laneLit = 1.0f.xxxx;
    float2 simLaneLit = 1.0f.xx;
    float r = rStart;
    float solidRun = 0.0f;
    float lit = 1.0f;
    float _7275;
    float _7281;
    float _7470;
    for (int i = 0; i < 32; i++)
    {
        if (r >= rEnd)
        {
            break;
        }
        float dr = drBase + (farAccel * float(i));
        float rNext = min(r + dr, rEnd);
        float stepLen = rNext - r;
        if (stepLen <= 9.9999997473787516355514526367188e-05f)
        {
            break;
        }
        float rMid = r + (0.5f * stepLen);
        float3 q = lampLot + (outDir * rMid);
        float3 param_1 = q;
        float3 param_2 = lampLot;
        bool param_3 = isFire;
        int sampleMode = lampSampleMode(param_1, param_2, param_3);
        if (sampleMode != 0)
        {
            float2 texel = (q.xy + ambient_frame.w.xx) * ambient_frame.z;
            bool _6982 = all(bool2(texel.x >= 1.0f.xx.x, texel.y >= 1.0f.xx.y));
            bool _6991;
            if (_6982)
            {
                float2 _6988 = gridSize - 1.0f.xx;
                _6991 = all(bool2(texel.x <= _6988.x, texel.y <= _6988.y));
            }
            else
            {
                _6991 = _6982;
            }
            if (_6991)
            {
                float dToReceiver = max(rEnd - rMid, 0.0f);
                float coneFrac = clamp(dToReceiver / max(dist3D, 0.3499999940395355224609375f), 0.0f, 1.0f);
                float spreadPx = clamp(0.319999992847442626953125f + (lightRadiusScenePx * coneFrac), 0.319999992847442626953125f, 4.400000095367431640625f) * wScale;
                float sourceFade = smoothstep(0.0f, 0.180000007152557373046875f, rMid - rStart);
                float receiverFade = smoothstep(0.0f, stepLen * 1.5f, rEnd - rMid);
                float fade = sourceFade * receiverFade;
                if (hasVoxels)
                {
                    float3 dQ = outDir * stepLen;
                    float halfDz = 0.5f * abs(dQ.z);
                    float rTiles = clamp(0.0170000009238719940185546875f + ((isFire ? 0.17499999701976776123046875f : 0.125f) * coneFrac), 0.0170000009238719940185546875f, 0.194999992847442626953125f);
                    float pad = 0.2199999988079071044921875f + (1.0499999523162841796875f * rTiles);
                    float kTop = 0.0599999986588954925537109375f + (0.37999999523162841796875f * rTiles);
                    if (sampleMode == 1)
                    {
                        bool _7068 = !hasColBounds;
                        bool _7092;
                        if (!_7068)
                        {
                            float2 param_4 = q.xy;
                            float param_5 = q.z - halfDz;
                            float param_6 = q.z + halfDz;
                            int param_7 = vAoSize;
                            int param_8 = vAoYBase;
                            float2 param_9 = lotSz;
                            _7092 = voxelColumnOverlap(param_4, param_5, param_6, param_7, param_8, param_9);
                        }
                        else
                        {
                            _7092 = _7068;
                        }
                        if (_7092)
                        {
                            float3 param_10 = q;
                            float3 param_11 = dQ;
                            float3 param_12 = coneU;
                            float3 param_13 = coneV;
                            float param_14 = rTiles;
                            float param_15 = pad;
                            float param_16 = kTop;
                            float param_17 = fade;
                            int2 param_18 = vSize;
                            int param_19 = vHalfH;
                            float param_20 = vTopMarginHalf;
                            int2 param_21 = vSliceMax;
                            float2 param_22 = lotSz;
                            float2 param_23 = invVSize;
                            float4 param_24 = laneLit;
                            stepHullCone4(param_10, param_11, param_12, param_13, param_14, param_15, param_16, param_17, param_18, param_19, param_20, param_21, param_22, param_23, param_24);
                            laneLit = param_24;
                        }
                    }
                    else
                    {
                        float3 qA = float3(lampLot.xy + (lampAzimuth * 0.4199999868869781494140625f), q.z);
                        float3 qB = float3(lampLot.xy - (lampAzimuth * 0.4199999868869781494140625f), q.z);
                        bool _7151 = !hasColBounds;
                        bool _7198;
                        if (!_7151)
                        {
                            float2 param_25 = qA.xy;
                            float param_26 = q.z - halfDz;
                            float param_27 = q.z + halfDz;
                            int param_28 = vAoSize;
                            int param_29 = vAoYBase;
                            float2 param_30 = lotSz;
                            bool _7174 = voxelColumnOverlap(param_25, param_26, param_27, param_28, param_29, param_30);
                            bool _7197;
                            if (_7174)
                            {
                                float2 param_31 = qB.xy;
                                float param_32 = q.z - halfDz;
                                float param_33 = q.z + halfDz;
                                int param_34 = vAoSize;
                                int param_35 = vAoYBase;
                                float2 param_36 = lotSz;
                                _7197 = voxelColumnOverlap(param_31, param_32, param_33, param_34, param_35, param_36);
                            }
                            else
                            {
                                _7197 = _7174;
                            }
                            _7198 = _7197;
                        }
                        else
                        {
                            _7198 = _7151;
                        }
                        if (_7198)
                        {
                            float4 litA = laneLit;
                            float4 litB = laneLit;
                            float3 param_37 = qA;
                            float3 param_38 = dQ;
                            float3 param_39 = coneU;
                            float3 param_40 = coneV;
                            float param_41 = rTiles;
                            float param_42 = pad;
                            float param_43 = kTop;
                            float param_44 = fade;
                            int2 param_45 = vSize;
                            int param_46 = vHalfH;
                            float param_47 = vTopMarginHalf;
                            int2 param_48 = vSliceMax;
                            float2 param_49 = lotSz;
                            float2 param_50 = invVSize;
                            float4 param_51 = litA;
                            stepHullCone4(param_37, param_38, param_39, param_40, param_41, param_42, param_43, param_44, param_45, param_46, param_47, param_48, param_49, param_50, param_51);
                            litA = param_51;
                            float3 param_52 = qB;
                            float3 param_53 = dQ;
                            float3 param_54 = coneU;
                            float3 param_55 = coneV;
                            float param_56 = rTiles;
                            float param_57 = pad;
                            float param_58 = kTop;
                            float param_59 = fade;
                            int2 param_60 = vSize;
                            int param_61 = vHalfH;
                            float param_62 = vTopMarginHalf;
                            int2 param_63 = vSliceMax;
                            float2 param_64 = lotSz;
                            float2 param_65 = invVSize;
                            float4 param_66 = litB;
                            stepHullCone4(param_52, param_53, param_54, param_55, param_56, param_57, param_58, param_59, param_60, param_61, param_62, param_63, param_64, param_65, param_66);
                            litB = param_66;
                            laneLit = max(litA, litB);
                        }
                    }
                    if (sampleMode != 1)
                    {
                        _7275 = 0.0f;
                    }
                    else
                    {
                        if (onSim > 0.5f)
                        {
                            _7281 = smoothstep(0.4000000059604644775390625f, 0.64999997615814208984375f, dToReceiver);
                        }
                        else
                        {
                            _7281 = 1.0f;
                        }
                        _7275 = _7281;
                    }
                    float simLampGuard = _7275;
                    if (simLampGuard > 0.00999999977648258209228515625f)
                    {
                        float rSimPx = clamp(0.3499999940395355224609375f + ((isFire ? 2.400000095367431640625f : 1.75f) * coneFrac), 0.3499999940395355224609375f, 2.400000095367431640625f) * wScale;
                        float3 param_67 = q;
                        float3 param_68 = dQ;
                        float param_69 = 0.180000007152557373046875f;
                        float param_70 = rSimPx;
                        float2 param_71 = rayPerp;
                        float param_72 = fade * simLampGuard;
                        float2 param_73 = wSize;
                        float2 param_74 = simLaneLit;
                        stepSimCone2(param_67, param_68, param_69, param_70, param_71, param_72, param_73, param_74);
                        simLaneLit = param_74;
                    }
                    float maxLane = max(max(laneLit.x, laneLit.y), max(laneLit.z, laneLit.w));
                    float maxSim = max(simLaneLit.x, simLaneLit.y);
                    if (min(maxLane, maxSim) <= 0.008000000379979610443115234375f)
                    {
                        return 0.0f;
                    }
                }
                else
                {
                    bool _7351 = sampleMode == 1;
                    bool _7359;
                    if (_7351)
                    {
                        _7359 = (onSim < 0.5f) || (dToReceiver > 0.449999988079071044921875f);
                    }
                    else
                    {
                        _7359 = _7351;
                    }
                    if (_7359)
                    {
                        float penZ = 0.07999999821186065673828125f + (0.10999999940395355224609375f * dToReceiver);
                        float4 tops = (0.5f.xxxx - heightMap.GatherRed(_heightMap_sampler, texel / gridSize)) * 128.0f;
                        float4 blocked = clamp(((tops - q.z.xxxx) - 0.0500000007450580596923828125f.xxxx) / penZ.xxxx, 0.0f.xxxx, 1.0f.xxxx);
                        float2 f = frac(texel - 0.5f.xx);
                        float rawColumn = lerp(lerp(blocked.w, blocked.z, f.x), lerp(blocked.x, blocked.y, f.x), f.y);
                        float coreColumn = 0.0f;
                        if (rawColumn > 0.550000011920928955078125f)
                        {
                            float topL = (0.5f - heightMap.Load(int3(clamp(int2(floor(texel + perpTexel)), int2(0, 0), hMax), 0)).x) * 128.0f;
                            float topR = (0.5f - heightMap.Load(int3(clamp(int2(floor(texel - perpTexel)), int2(0, 0), hMax), 0)).x) * 128.0f;
                            float sideBlocked = min(clamp(((topL - q.z) - 0.0500000007450580596923828125f) / penZ, 0.0f, 1.0f), clamp(((topR - q.z) - 0.0500000007450580596923828125f) / penZ, 0.0f, 1.0f));
                            float eroded = min(rawColumn, sideBlocked);
                            if (eroded > 0.64999997615814208984375f)
                            {
                                _7470 = solidRun + stepLen;
                            }
                            else
                            {
                                _7470 = max(0.0f, solidRun - (2.0f * stepLen));
                            }
                            solidRun = _7470;
                            coreColumn = smoothstep(0.579999983310699462890625f, 0.920000016689300537109375f, eroded) * smoothstep(0.14000000059604644775390625f, 0.2800000011920928955078125f, solidRun);
                        }
                        else
                        {
                            solidRun = max(0.0f, solidRun - (2.0f * stepLen));
                        }
                        float stepKey = keyRate * stepLen;
                        float canopyLift = smoothstep(1.5f, 3.0f, max(0.0f, q.z - origin.z));
                        float frontSoft = 0.14000000059604644775390625f + (0.054999999701976776123046875f * dToReceiver);
                        float shellDepth = (max(0.180000007152557373046875f, (stepKey * 1.60000002384185791015625f) + 0.119999997317790985107421875f) + (0.1599999964237213134765625f * coreColumn)) + (0.20000000298023223876953125f * canopyLift);
                        float3 param_75 = q;
                        float param_76 = spreadPx;
                        float2 param_77 = rayPerp;
                        float2 param_78 = rayDirPx;
                        float param_79 = keyPerPx;
                        float param_80 = shellDepth;
                        float param_81 = frontSoft;
                        float2 param_82 = diskJitter;
                        float2 seen = hiddenAtSoft(param_75, param_76, param_77, param_78, param_79, param_80, param_81, param_82);
                        float shell = seen.y * (0.939999997615814208984375f / (1.0f + (0.039999999105930328369140625f * dToReceiver)));
                        float occ = max(coreColumn * seen.x, shell);
                        lit = min(lit, 1.0f - (occ * fade));
                        if (lit <= 0.00999999977648258209228515625f)
                        {
                            return 0.0f;
                        }
                    }
                }
            }
        }
        r = rNext;
    }
    if (hasVoxels)
    {
        float hullVis = dot(laneLit, 0.25f.xxxx);
        float simVis = 0.5f * (simLaneLit.x + simLaneLit.y);
        return min(hullVis, simVis);
    }
    return lit;
}

void dayPalette(float p, inout float3 sunCol, inout float3 shadeCol, inout float3 winCol)
{
    float t1 = smoothstep(0.07999999821186065673828125f, 0.2599999904632568359375f, p);
    float t2 = smoothstep(0.2800000011920928955078125f, 0.4799999892711639404296875f, p);
    float t3 = smoothstep(0.540000021457672119140625f, 0.7599999904632568359375f, p);
    float t4 = smoothstep(0.7599999904632568359375f, 0.930000007152557373046875f, p);
    sunCol = lerp(float3(1.2599999904632568359375f, 0.930000007152557373046875f, 0.7400000095367431640625f), float3(0.939999997615814208984375f, 1.0099999904632568359375f, 1.08000004291534423828125f), t1.xxx);
    sunCol = lerp(sunCol, float3(1.019999980926513671875f, 1.0099999904632568359375f, 0.959999978542327880859375f), t2.xxx);
    sunCol = lerp(sunCol, float3(1.13999998569488525390625f, 1.0f, 0.810000002384185791015625f), t3.xxx);
    sunCol = lerp(sunCol, float3(1.2999999523162841796875f, 0.88999998569488525390625f, 0.560000002384185791015625f), t4.xxx);
    shadeCol = lerp(float3(0.75f, 0.85000002384185791015625f, 1.25f), float3(0.800000011920928955078125f, 0.939999997615814208984375f, 1.2200000286102294921875f), t1.xxx);
    shadeCol = lerp(shadeCol, float3(0.839999973773956298828125f, 0.939999997615814208984375f, 1.17999994754791259765625f), t2.xxx);
    shadeCol = lerp(shadeCol, float3(0.790000021457672119140625f, 0.88999998569488525390625f, 1.21000003814697265625f), t3.xxx);
    shadeCol = lerp(shadeCol, float3(0.7200000286102294921875f, 0.800000011920928955078125f, 1.2599999904632568359375f), t4.xxx);
    winCol = lerp(float3(1.17999994754791259765625f, 0.819999992847442626953125f, 0.579999983310699462890625f), float3(0.959999978542327880859375f, 0.9900000095367431640625f, 1.03999996185302734375f), t1.xxx);
    winCol = lerp(winCol, float3(1.019999980926513671875f, 0.9700000286102294921875f, 0.87999999523162841796875f), t2.xxx);
    winCol = lerp(winCol, float3(1.10000002384185791015625f, 0.87999999523162841796875f, 0.60000002384185791015625f), t3.xxx);
    winCol = lerp(winCol, float3(1.2000000476837158203125f, 0.699999988079071044921875f, 0.36000001430511474609375f), t4.xxx);
}

float3 multiBounceAO(float ao, float3 alb)
{
    float3 a = (alb * 2.040400028228759765625f) - 0.3323999941349029541015625f.xxx;
    float3 b = (alb * (-4.79510021209716796875f)) + 0.6417000293731689453125f.xxx;
    float3 c = (alb * 2.755199909210205078125f) + 0.69029998779296875f.xxx;
    return max(ao.xxx, ((((a * ao) + b) * ao) + c) * ao);
}

float3 sampleStoryBounce(float2 lotXY, int levelRow, int stories, float2 camLotSz, int2 bSize)
{
    if (((bSize.x <= 1) || (levelRow < 0)) || (levelRow >= stories))
    {
        return 0.0f.xxx;
    }
    int cols = min(stories, 4);
    int rows = max(1, ((stories + 3) / 4));
    float sliceW = float(bSize.x) / float(cols);
    float sliceH = float(bSize.y) / float(rows);
    int colIdx = levelRow & 3;
    int rowIdx = levelRow >> 2;
    float2 localPx = clamp((lotXY / camLotSz) * float2(sliceW, sliceH), 0.5f.xx, float2(sliceW - 0.5f, sliceH - 0.5f));
    float2 uv = (float2(float(colIdx) * sliceW, float(rowIdx) * sliceH) + localPx) / float2(bSize);
    float4 tap = bounceMap.Sample(_bounceMap_sampler, uv);
    float3 _11964;
    if (tap.w > 0.0199999995529651641845703125f)
    {
        _11964 = tap.xyz / max(tap.w, 0.0500000007450580596923828125f).xxx;
    }
    else
    {
        _11964 = 0.0f.xxx;
    }
    return _11964;
}

float3 gatherRoomBounceGI(float3 here, float2 horizN, float2 nLotXY, float isVertical, float onFlatFloor, float onDynamicSim, int storiesCount)
{
    uint _11981_dummy_parameter;
    int2 bSize = int2(spvTextureSize(bounceMap, uint(0), _11981_dummy_parameter));
    bool _11984 = bSize.x <= 1;
    bool _11992;
    if (!_11984)
    {
        _11992 = ambient_skyExtra.w <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _11992 = _11984;
    }
    if (_11992)
    {
        return 0.0f.xxx;
    }
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _12005;
    if ((orient & 1) == 0)
    {
        _12005 = ambient_drift.zw;
    }
    else
    {
        _12005 = ambient_drift.wz;
    }
    float2 camLotSz = max(_12005, 1.0f.xx);
    bool2 _12022 = (length(horizN) > 0.1500000059604644775390625f).xx;
    float2 surfFwd = normalize(lerp(0.707106769084930419921875f.xx, float2(_12022.x ? horizN.x : 0.707106769084930419921875f.xx.x, _12022.y ? horizN.y : 0.707106769084930419921875f.xx.y), isVertical.xx));
    float frontPush = lerp(0.300000011920928955078125f, 0.0f, max(onFlatFloor, onDynamicSim));
    float2 probeXY = here.xy + (surfFwd * frontPush);
    float2 atHere = probeXY + ambient_frame.w.xx;
    int2 cellHere = int2(floor(atHere));
    int2 param = cellHere;
    float param_1 = here.z;
    float param_2 = here.z;
    float param_3 = 0.180000007152557373046875f;
    int levelRow = storyRowAt(param, param_1, param_2, param_3);
    int2 param_4 = cellHere;
    int param_5 = levelRow;
    float2 param_6 = atHere - float2(cellHere);
    int roomHere = effectiveRoomAt(param_4, param_5, param_6);
    float2 tang = float2(-surfFwd.y, surfFwd.x);
    float2 off0;
    float2 off1;
    float2 off2;
    float2 off3;
    float2 off4;
    float w0;
    float4 w14;
    if (((onFlatFloor < 0.5f) && (onDynamicSim < 0.5f)) && (isVertical > 0.3499999940395355224609375f))
    {
        off0 = surfFwd * 0.3499999940395355224609375f;
        off1 = (surfFwd * 0.920000016689300537109375f) + (tang * 0.519999980926513671875f);
        off2 = (surfFwd * 0.920000016689300537109375f) - (tang * 0.519999980926513671875f);
        off3 = (surfFwd * 1.62000000476837158203125f) + (tang * 0.819999992847442626953125f);
        off4 = (surfFwd * 1.62000000476837158203125f) - (tang * 0.819999992847442626953125f);
        w0 = 0.2800000011920928955078125f;
        w14 = float4(0.2199999988079071044921875f, 0.2199999988079071044921875f, 0.14000000059604644775390625f, 0.14000000059604644775390625f);
    }
    else
    {
        if (onFlatFloor > 0.5f)
        {
            off0 = 0.0f.xx;
            off1 = float2(0.85000002384185791015625f, 0.3499999940395355224609375f);
            off2 = float2(-0.85000002384185791015625f, -0.3499999940395355224609375f);
            off3 = float2(-0.3499999940395355224609375f, 0.85000002384185791015625f);
            off4 = float2(0.3499999940395355224609375f, -0.85000002384185791015625f);
            w0 = 0.23999999463558197021484375f;
            w14 = 0.189999997615814208984375f.xxxx;
        }
        else
        {
            off0 = surfFwd * 0.2800000011920928955078125f;
            off1 = (surfFwd * 0.87999999523162841796875f) + (tang * 0.4799999892711639404296875f);
            off2 = (surfFwd * 0.87999999523162841796875f) - (tang * 0.4799999892711639404296875f);
            off3 = ((-surfFwd) * 0.550000011920928955078125f) + (tang * 0.550000011920928955078125f);
            off4 = ((-surfFwd) * 0.550000011920928955078125f) - (tang * 0.550000011920928955078125f);
            w0 = 0.300000011920928955078125f;
            w14 = float4(0.2199999988079071044921875f, 0.2199999988079071044921875f, 0.12999999523162841796875f, 0.12999999523162841796875f);
        }
    }
    float3 acc = 0.0f.xxx;
    float wSum = 0.0f;
    float2 _12172;
    float2 _12179;
    float2 _12186;
    float _12203;
    float _12210;
    float _12218;
    float _12226;
    for (int k = 0; k < 5; k++)
    {
        if (k == 0)
        {
            _12172 = off0;
        }
        else
        {
            if (k == 1)
            {
                _12179 = off1;
            }
            else
            {
                if (k == 2)
                {
                    _12186 = off2;
                }
                else
                {
                    bool2 _12195 = (k == 3).xx;
                    _12186 = float2(_12195.x ? off3.x : off4.x, _12195.y ? off3.y : off4.y);
                }
                _12179 = _12186;
            }
            _12172 = _12179;
        }
        float2 offK = _12172;
        if (k == 0)
        {
            _12203 = w0;
        }
        else
        {
            if (k == 1)
            {
                _12210 = w14.x;
            }
            else
            {
                if (k == 2)
                {
                    _12218 = w14.y;
                }
                else
                {
                    if (k == 3)
                    {
                        _12226 = w14.z;
                    }
                    else
                    {
                        _12226 = w14.w;
                    }
                    _12218 = _12226;
                }
                _12210 = _12218;
            }
            _12203 = _12210;
        }
        float wK = _12203;
        float2 qXY = probeXY + offK;
        bool _12244 = any(bool2(qXY.x < 0.0f.xx.x, qXY.y < 0.0f.xx.y));
        bool _12252;
        if (!_12244)
        {
            _12252 = any(bool2(qXY.x >= camLotSz.x, qXY.y >= camLotSz.y));
        }
        else
        {
            _12252 = _12244;
        }
        if (_12252)
        {
            continue;
        }
        float2 qAt = qXY + ambient_frame.w.xx;
        int2 qCell = int2(floor(qAt));
        int2 param_7 = qCell;
        int param_8 = levelRow;
        float2 param_9 = qAt - float2(qCell);
        int qRoom = effectiveRoomAt(param_7, param_8, param_9);
        if (qRoom != roomHere)
        {
            continue;
        }
        float2 param_10 = qXY;
        int param_11 = levelRow;
        int param_12 = storiesCount;
        float2 param_13 = camLotSz;
        int2 param_14 = bSize;
        float3 b = sampleStoryBounce(param_10, param_11, param_12, param_13, param_14);
        acc += (b * wK);
        wSum += wK;
    }
    float3 _12307;
    if (wSum > 0.00999999977648258209228515625f)
    {
        _12307 = acc / wSum.xxx;
    }
    else
    {
        _12307 = 0.0f.xxx;
    }
    return _12307;
}

int maskAt(int2 at, int band)
{
    uint _869_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _869_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    bool _876 = at.x < 0;
    bool _883;
    if (!_876)
    {
        _883 = at.y < 0;
    }
    else
    {
        _883 = _876;
    }
    bool _892;
    if (!_883)
    {
        _892 = at.x >= size.x;
    }
    else
    {
        _892 = _883;
    }
    bool _900;
    if (!_892)
    {
        _900 = at.y >= bandH;
    }
    else
    {
        _900 = _892;
    }
    bool _903 = _900 || (band < 0);
    bool _914;
    if (!_903)
    {
        _914 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _914 = _903;
    }
    if (_914)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

float2 lampNearInfo(float3 q)
{
    float3 param = q;
    float2 at = sceneOf(param);
    float best = 0.0f;
    float bestFire = 0.0f;
    int lampCount = int(ambient_lamp.x);
    for (int index = 0; index < 64; index++)
    {
        if (index >= lampCount)
        {
            break;
        }
        float4 lamp = ambient_lamps[index];
        bool isFire = lamp.w < 0.0f;
        float strength = abs(lamp.w);
        float hit = strength * clamp(1.0f - (length(lamp.xy - at) / ((0.800000011920928955078125f * ambient_lamp.y) * (isFire ? 1.14999997615814208984375f : 1.0f))), 0.0f, 1.0f);
        best = max(best, hit);
        if (isFire)
        {
            bestFire = max(bestFire, hit);
        }
    }
    float _2566;
    if (best > 9.9999997473787516355514526367188e-05f)
    {
        _2566 = clamp(bestFire / best, 0.0f, 1.0f);
    }
    else
    {
        _2566 = 0.0f;
    }
    return float2(clamp(best * 2.0f, 0.0f, 1.0f), _2566);
}

float2 windowSpillInfo(float3 here, float onGround)
{
    float2 at = here.xy + ambient_frame.w.xx;
    int2 cell = int2(floor(at));
    int2 param = cell;
    int param_1 = 0;
    float param_2 = here.z;
    float ground = floorAt(param, param_1, param_2);
    bool _2604 = onGround <= 0.5f;
    bool _2614;
    if (!_2604)
    {
        _2614 = here.z > ((ground + 2.9500000476837158203125f) - 0.100000001490116119384765625f);
    }
    else
    {
        _2614 = _2604;
    }
    bool _2623;
    if (!_2614)
    {
        int2 param_3 = cell;
        int param_4 = 0;
        _2623 = maskAt(param_3, param_4) >= 2;
    }
    else
    {
        _2623 = _2614;
    }
    if (_2623)
    {
        return 0.0f.xx;
    }
    float best = 0.0f;
    float3 source = 0.0f.xxx;
    float3 glass = 0.0f.xxx;
    int2 _2682;
    int2 _2689;
    for (int y = -3; y <= 3; y++)
    {
        for (int x = -3; x <= 3; x++)
        {
            int2 room = cell + int2(x, y);
            int2 param_5 = room;
            int param_6 = 0;
            int code = maskAt(param_5, param_6);
            bool _2660 = code < 2;
            bool _2667;
            if (!_2660)
            {
                _2667 = (code & 1) == 0;
            }
            else
            {
                _2667 = _2660;
            }
            if (_2667)
            {
                continue;
            }
            for (int d = 0; d < 4; d++)
            {
                if (d == 0)
                {
                    _2682 = int2(1, 0);
                }
                else
                {
                    if (d == 1)
                    {
                        _2689 = int2(-1, 0);
                    }
                    else
                    {
                        bool2 _2699 = (d == 2).xx;
                        _2689 = int2(_2699.x ? int2(0, 1).x : int2(0, -1).x, _2699.y ? int2(0, 1).y : int2(0, -1).y);
                    }
                    _2682 = _2689;
                }
                int2 _step = _2682;
                int2 param_7 = room + _step;
                int param_8 = 0;
                int outside = maskAt(param_7, param_8);
                bool _2711 = outside >= 2;
                bool _2718;
                if (!_2711)
                {
                    _2718 = (outside & 1) == 0;
                }
                else
                {
                    _2718 = _2711;
                }
                if (_2718)
                {
                    continue;
                }
                float2 offset = at - ((float2(room) + 0.5f.xx) + (float2(_step) * 0.5f));
                float out_ = dot(offset, float2(_step));
                if (out_ < 0.0f)
                {
                    continue;
                }
                float side = max(0.0f, abs(dot(offset, float2(float(_step.y), float(_step.x)))) - 0.300000011920928955078125f);
                float fall = max(0.0f, 1.0f - (length(float2(out_, side)) / 2.599999904632568359375f));
                float clear = smoothstep(0.64999997615814208984375f, 0.89999997615814208984375f, (1.5f * out_) / (out_ + 1.0f));
                if (((fall * fall) * clear) > best)
                {
                    best = (fall * fall) * clear;
                    source = float3((float2(room) + 0.5f.xx) - ambient_frame.w.xx, ground + 1.5f);
                    glass = float3(((float2(room) + 0.5f.xx) + (float2(_step) * 0.5f)) - ambient_frame.w.xx, ground + 1.39999997615814208984375f);
                }
            }
        }
    }
    if (best <= 0.0f)
    {
        return 0.0f.xx;
    }
    uint _2834_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _2834_dummy_parameter)));
    float2 toGlass = glass.xy - here.xy;
    float span = length(toGlass);
    if (span < 0.4000000059604644775390625f)
    {
        float3 param_9 = source;
        float2 info = lampNearInfo(param_9);
        return float2(best * info.x, info.y);
    }
    float3 end = float3(glass.xy - ((toGlass / span.xx) * 0.3499999940395355224609375f), glass.z);
    float open = 1.0f;
    for (int i = 1; i <= 6; i++)
    {
        float3 q = lerp(here, end, (float(i) / 6.0f).xxx);
        float top = (0.5f - heightMap.Sample(_heightMap_sampler, ((q.xy + ambient_frame.w.xx) * ambient_frame.z) / gridSize).x) * 128.0f;
        open = min(open, 1.0f - clamp(((top - q.z) - 0.100000001490116119384765625f) / 0.300000011920928955078125f, 0.0f, 1.0f));
    }
    float3 param_10 = source;
    float2 info_1 = lampNearInfo(param_10);
    return float2((best * open) * info_1.x, info_1.y);
}

float architecturalExposure(float3 _point)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1379;
    if (orientation == 1)
    {
        _1379 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1393;
        if (orientation == 2)
        {
            _1393 = size - _point.xy;
        }
        else
        {
            float2 _1403;
            if (orientation == 3)
            {
                _1403 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1403 = _point.xy;
            }
            _1393 = _1403;
        }
        _1379 = _1393;
    }
    float2 source = _1379;
    bool _1423 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1431;
    if (!_1423)
    {
        _1431 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1431 = _1423;
    }
    if (_1431)
    {
        return 1.0f;
    }
    uint _1439_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1439_dummy_parameter));
    bool _1446 = mapSize.y >= (mapSize.x * 2);
    bool _1452;
    if (_1446)
    {
        _1452 = mapSize.x > 1;
    }
    else
    {
        _1452 = _1446;
    }
    bool hasBand1 = _1452;
    int2 _1455;
    if (hasBand1)
    {
        _1455 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1455 = mapSize;
    }
    int2 baseSize = _1455;
    float2 texelsPerTile = float2(baseSize) / max(size, 1.0f.xx);
    int2 at = int2(floor(source * texelsPerTile));
    if (any(bool2(at.x >= baseSize.x, at.y >= baseSize.y)))
    {
        return 1.0f;
    }
    int4 data = int4((overheadMap.Load(int3(at, 0)) * 255.0f) + 0.5f.xxxx);
    if (data.w == 0)
    {
        return 1.0f;
    }
    float base = float(((data.y * 256) + data.z) - 32768) / 256.0f;
    int story = int(floor(((_point.z - base) + 0.100000001490116119384765625f) / 2.9500000476837158203125f));
    if (story < 0)
    {
        return 1.0f;
    }
    if (hasBand1)
    {
        if (story > 15)
        {
            return 1.0f;
        }
        int4 b1 = int4((overheadMap.Load(int3(int2(at.x, at.y + baseSize.y), 0)) * 255.0f) + 0.5f.xxxx);
        int covered16 = b1.x | (b1.y << 8);
        return ((covered16 & (1 << story)) != 0) ? 0.0f : 1.0f;
    }
    if (story > 4)
    {
        return 1.0f;
    }
    return ((data.x & (1 << story)) != 0) ? 0.0f : 1.0f;
}

bool isRainRoofPixel(float2 pixel, float3 p0, float3 here, float3 nSurf)
{
    float2 param = here.xy;
    float param_1 = here.z;
    float roofBase = terrainBaseAt(param, param_1);
    if ((here.z - roofBase) <= 3.0f)
    {
        return false;
    }
    float surfFacing = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
    if (surfFacing <= 0.23999999463558197021484375f)
    {
        return false;
    }
    float3 param_2 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
    if (architecturalExposure(param_2) <= 0.5f)
    {
        return false;
    }
    float2 maxPx = ambient_extent.xy - 0.5f.xx;
    float rP = max(2.0f, 6.5f * ambient_view.z);
    float wP = max(0.800000011920928955078125f, 1.5f * ambient_view.z);
    float2 dir;
    for (int i = 0; i < 12; i++)
    {
        if (i < 8)
        {
            float a = float(i) * 0.785398185253143310546875f;
            dir = float2(cos(a), sin(a));
        }
        else
        {
            float sx = ((i == 8) || (i == 9)) ? 0.89442718029022216796875f : (-0.89442718029022216796875f);
            float sy = ((i == 8) || (i == 10)) ? 0.447213590145111083984375f : (-0.447213590145111083984375f);
            dir = float2(sx, sy);
        }
        float2 perp = float2(-dir.y, dir.x);
        float2 pML = clamp((pixel + (dir * (0.5f * rP))) + (perp * (0.5f * wP)), 0.5f.xx, maxPx);
        float2 pMR = clamp((pixel + (dir * (0.5f * rP))) - (perp * (0.5f * wP)), 0.5f.xx, maxPx);
        float2 pT = clamp(pixel + (dir * rP), 0.5f.xx, maxPx);
        float2 pL = clamp((pixel + (dir * rP)) + (perp * wP), 0.5f.xx, maxPx);
        float2 pR = clamp((pixel + (dir * rP)) - (perp * wP), 0.5f.xx, maxPx);
        bool _7764 = length(pT - pixel) < (0.699999988079071044921875f * rP);
        bool _7775;
        if (!_7764)
        {
            _7775 = length(pL - pR) < (0.75f * wP);
        }
        else
        {
            _7775 = _7764;
        }
        if (_7775)
        {
            continue;
        }
        float2 param_3 = pML;
        float4 qML = positionAt(param_3);
        float2 param_4 = pMR;
        float4 qMR = positionAt(param_4);
        float2 param_5 = pT;
        float4 qT = positionAt(param_5);
        float2 param_6 = pL;
        float4 qL = positionAt(param_6);
        float2 param_7 = pR;
        float4 qR = positionAt(param_7);
        bool _7801 = qML.w < 0.25f;
        bool _7812;
        if (_7801)
        {
            _7812 = abs(qML.z - p0.z) < 14.0f;
        }
        else
        {
            _7812 = _7801;
        }
        bool _7818;
        if (_7812)
        {
            _7818 = qMR.w < 0.25f;
        }
        else
        {
            _7818 = _7812;
        }
        bool _7828;
        if (_7818)
        {
            _7828 = abs(qMR.z - p0.z) < 14.0f;
        }
        else
        {
            _7828 = _7818;
        }
        bool _7834;
        if (_7828)
        {
            _7834 = qT.w < 0.25f;
        }
        else
        {
            _7834 = _7828;
        }
        bool _7845;
        if (_7834)
        {
            _7845 = abs(qT.z - p0.z) < 22.0f;
        }
        else
        {
            _7845 = _7834;
        }
        bool _7851;
        if (_7845)
        {
            _7851 = qL.w < 0.25f;
        }
        else
        {
            _7851 = _7845;
        }
        bool _7861;
        if (_7851)
        {
            _7861 = abs(qL.z - p0.z) < 22.0f;
        }
        else
        {
            _7861 = _7851;
        }
        bool _7867;
        if (_7861)
        {
            _7867 = qR.w < 0.25f;
        }
        else
        {
            _7867 = _7861;
        }
        bool _7877;
        if (_7867)
        {
            _7877 = abs(qR.z - p0.z) < 22.0f;
        }
        else
        {
            _7877 = _7867;
        }
        bool _7888;
        if (_7877)
        {
            _7888 = abs(qL.z - qR.z) < 7.5f;
        }
        else
        {
            _7888 = _7877;
        }
        if (_7888)
        {
            float3 cr = cross(qL.xyz - p0, qR.xyz - p0);
            float crLen = length(cr);
            if (crLen > 1.0f)
            {
                float3 nW = cr / crLen.xxx;
                if (nW.z < 0.0f)
                {
                    nW = -nW;
                }
                float wFacing = dot(nW, float3(0.0f, -0.866025388240814208984375f, 0.5f));
                bool _7927 = (wFacing > 0.319999992847442626953125f) && (wFacing < 0.89999997615814208984375f);
                bool _7933;
                if (_7927)
                {
                    _7933 = nW.z > 0.3499999940395355224609375f;
                }
                else
                {
                    _7933 = _7927;
                }
                bool _7941;
                if (_7933)
                {
                    _7941 = abs(nW.x) > 0.1500000059604644775390625f;
                }
                else
                {
                    _7941 = _7933;
                }
                if (_7941)
                {
                    float errML = abs(dot(qML.xyz - p0, nW)) / nW.z;
                    float errMR = abs(dot(qMR.xyz - p0, nW)) / nW.z;
                    float errT = abs(dot(qT.xyz - p0, nW)) / nW.z;
                    if (((errML < 0.550000011920928955078125f) && (errMR < 0.550000011920928955078125f)) && (errT < 0.550000011920928955078125f))
                    {
                        return true;
                    }
                }
            }
        }
    }
    if (surfFacing >= 0.910000026226043701171875f)
    {
        float rF = max(6.0f, 22.0f * ambient_view.z);
        float wF = max(3.0f, 10.0f * ambient_view.z);
        for (int i_1 = 0; i_1 < 8; i_1++)
        {
            float a_1 = float(i_1) * 0.785398185253143310546875f;
            float2 dir_1 = float2(cos(a_1), sin(a_1));
            float2 perp_1 = float2(-dir_1.y, dir_1.x);
            float2 pML_1 = (pixel + (dir_1 * (0.5f * rF))) + (perp_1 * (0.5f * wF));
            float2 pMR_1 = (pixel + (dir_1 * (0.5f * rF))) - (perp_1 * (0.5f * wF));
            float2 pT_1 = pixel + (dir_1 * rF);
            float2 pL_1 = (pixel + (dir_1 * rF)) + (perp_1 * wF);
            float2 pR_1 = (pixel + (dir_1 * rF)) - (perp_1 * wF);
            bool _8082 = any(bool2(pML_1.x < 0.5f.xx.x, pML_1.y < 0.5f.xx.y));
            bool _8090;
            if (!_8082)
            {
                _8090 = any(bool2(pML_1.x > maxPx.x, pML_1.y > maxPx.y));
            }
            else
            {
                _8090 = _8082;
            }
            bool _8097;
            if (!_8090)
            {
                _8097 = any(bool2(pMR_1.x < 0.5f.xx.x, pMR_1.y < 0.5f.xx.y));
            }
            else
            {
                _8097 = _8090;
            }
            bool _8105;
            if (!_8097)
            {
                _8105 = any(bool2(pMR_1.x > maxPx.x, pMR_1.y > maxPx.y));
            }
            else
            {
                _8105 = _8097;
            }
            bool _8112;
            if (!_8105)
            {
                _8112 = any(bool2(pT_1.x < 0.5f.xx.x, pT_1.y < 0.5f.xx.y));
            }
            else
            {
                _8112 = _8105;
            }
            bool _8120;
            if (!_8112)
            {
                _8120 = any(bool2(pT_1.x > maxPx.x, pT_1.y > maxPx.y));
            }
            else
            {
                _8120 = _8112;
            }
            bool _8127;
            if (!_8120)
            {
                _8127 = any(bool2(pL_1.x < 0.5f.xx.x, pL_1.y < 0.5f.xx.y));
            }
            else
            {
                _8127 = _8120;
            }
            bool _8135;
            if (!_8127)
            {
                _8135 = any(bool2(pL_1.x > maxPx.x, pL_1.y > maxPx.y));
            }
            else
            {
                _8135 = _8127;
            }
            bool _8142;
            if (!_8135)
            {
                _8142 = any(bool2(pR_1.x < 0.5f.xx.x, pR_1.y < 0.5f.xx.y));
            }
            else
            {
                _8142 = _8135;
            }
            bool _8150;
            if (!_8142)
            {
                _8150 = any(bool2(pR_1.x > maxPx.x, pR_1.y > maxPx.y));
            }
            else
            {
                _8150 = _8142;
            }
            if (_8150)
            {
                continue;
            }
            float2 param_8 = pML_1;
            float4 qML_1 = positionAt(param_8);
            float2 param_9 = pMR_1;
            float4 qMR_1 = positionAt(param_9);
            float2 param_10 = pT_1;
            float4 qT_1 = positionAt(param_10);
            float2 param_11 = pL_1;
            float4 qL_1 = positionAt(param_11);
            float2 param_12 = pR_1;
            float4 qR_1 = positionAt(param_12);
            bool _8176 = qML_1.w < 0.25f;
            bool _8187;
            if (_8176)
            {
                _8187 = abs(qML_1.z - p0.z) < 28.0f;
            }
            else
            {
                _8187 = _8176;
            }
            bool _8193;
            if (_8187)
            {
                _8193 = qMR_1.w < 0.25f;
            }
            else
            {
                _8193 = _8187;
            }
            bool _8203;
            if (_8193)
            {
                _8203 = abs(qMR_1.z - p0.z) < 28.0f;
            }
            else
            {
                _8203 = _8193;
            }
            bool _8209;
            if (_8203)
            {
                _8209 = qT_1.w < 0.25f;
            }
            else
            {
                _8209 = _8203;
            }
            bool _8220;
            if (_8209)
            {
                _8220 = abs(qT_1.z - p0.z) < 48.0f;
            }
            else
            {
                _8220 = _8209;
            }
            bool _8226;
            if (_8220)
            {
                _8226 = qL_1.w < 0.25f;
            }
            else
            {
                _8226 = _8220;
            }
            bool _8236;
            if (_8226)
            {
                _8236 = abs(qL_1.z - p0.z) < 48.0f;
            }
            else
            {
                _8236 = _8226;
            }
            bool _8242;
            if (_8236)
            {
                _8242 = qR_1.w < 0.25f;
            }
            else
            {
                _8242 = _8236;
            }
            bool _8252;
            if (_8242)
            {
                _8252 = abs(qR_1.z - p0.z) < 48.0f;
            }
            else
            {
                _8252 = _8242;
            }
            bool _8262;
            if (_8252)
            {
                _8262 = abs(qL_1.z - qR_1.z) < 20.0f;
            }
            else
            {
                _8262 = _8252;
            }
            if (_8262)
            {
                float3 cr_1 = cross(qL_1.xyz - p0, qR_1.xyz - p0);
                float crLen_1 = length(cr_1);
                if (crLen_1 > 1.0f)
                {
                    float3 nW_1 = cr_1 / crLen_1.xxx;
                    if (nW_1.z < 0.0f)
                    {
                        nW_1 = -nW_1;
                    }
                    float wFacing_1 = dot(nW_1, float3(0.0f, -0.866025388240814208984375f, 0.5f));
                    bool _8298 = wFacing_1 >= 0.920000016689300537109375f;
                    bool _8304;
                    if (_8298)
                    {
                        _8304 = nW_1.z > 0.3499999940395355224609375f;
                    }
                    else
                    {
                        _8304 = _8298;
                    }
                    if (_8304)
                    {
                        float errML_1 = abs(dot(qML_1.xyz - p0, nW_1)) / nW_1.z;
                        float errMR_1 = abs(dot(qMR_1.xyz - p0, nW_1)) / nW_1.z;
                        float errT_1 = abs(dot(qT_1.xyz - p0, nW_1)) / nW_1.z;
                        if (((errML_1 < 0.800000011920928955078125f) && (errMR_1 < 0.800000011920928955078125f)) && (errT_1 < 0.800000011920928955078125f))
                        {
                            return true;
                        }
                    }
                }
            }
        }
    }
    return false;
}

float2 lotSource(float2 camera)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1326;
    if (orientation == 1)
    {
        _1326 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _1340;
        if (orientation == 2)
        {
            _1340 = size - camera;
        }
        else
        {
            float2 _1349;
            if (orientation == 3)
            {
                _1349 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _1349 = camera;
            }
            _1340 = _1349;
        }
        _1326 = _1340;
    }
    return _1326;
}

float hash12(float2 q)
{
    float3 r = frac(q.xyx * 0.103100001811981201171875f);
    r += dot(r, r.yzx + 33.3300018310546875f.xxx).xxx;
    return frac((r.x + r.y) * r.z);
}

float smoothNoise(float2 q)
{
    float2 i = floor(q);
    float2 f = frac(q);
    f = ((f * f) * f) * ((f * ((f * 6.0f) - 15.0f.xx)) + 10.0f.xx);
    float2 param = i;
    float2 param_1 = i + float2(1.0f, 0.0f);
    float2 param_2 = i + float2(0.0f, 1.0f);
    float2 param_3 = i + 1.0f.xx;
    return lerp(lerp(hash12(param), hash12(param_1), f.x), lerp(hash12(param_2), hash12(param_3), f.x), f.y);
}

float dualViewHullAt(float3 q, int2 oSize, float2 lotSz, float2 jitter, float spreadPx)
{
    int2 param = oSize;
    int aoRows = voxelAoRows(param);
    int halfH = ((oSize.x / 2) + 128) + (256 * aoRows);
    float topMarginHalf = float(64 + (256 * aoRows));
    int2 sliceMax = int2(oSize.x - 1, halfH - 1);
    float3 param_1 = q;
    int2 param_2 = oSize;
    int param_3 = halfH;
    float param_4 = topMarginHalf;
    int2 param_5 = sliceMax;
    float2 param_6 = lotSz;
    float param_7 = spreadPx;
    return dualViewHullAtPrecomp(param_1, param_2, param_3, param_4, param_5, param_6, param_7);
}

float windowSpill(float3 here, float onGround)
{
    float3 param = here;
    float param_1 = onGround;
    return windowSpillInfo(param, param_1).x;
}

float lampNear(float3 q)
{
    float3 param = q;
    return lampNearInfo(param).x;
}

void frag_main()
{
    float _12692;
    if (ambient_extent.w > 0.5f)
    {
        _12692 = ambient_extent.w;
    }
    else
    {
        _12692 = 1.0f;
    }
    float ambScale = _12692;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _12715 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _12726;
    if (!_12715)
    {
        _12726 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _12726 = _12715;
    }
    if (_12726)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 pixel = float2(fullPx) + 0.5f.xx;
    float2 param_2 = pixel;
    float4 centre = positionAt(param_2);
    bool _12759 = centre.w > 0.25f;
    bool _12765;
    if (_12759)
    {
        _12765 = centre.w < 0.75f;
    }
    else
    {
        _12765 = _12759;
    }
    bool _12779;
    if (_12765)
    {
        _12779 = int((builtSurfaceMap.Load(int3(int2(pixel), 0)).w * 4.0f) + 0.5f) == 2;
    }
    else
    {
        _12779 = _12765;
    }
    bool builtMeshFace = _12779;
    if (centre.w > 0.75f)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    float scale = ambient_view.z;
    uint _12793_dummy_parameter;
    float4 _12796;
    if (int2(spvTextureSize(liftMap, uint(0), _12793_dummy_parameter)).x > 1)
    {
        _12796 = liftMap.Load(int3(fullPx, 0));
    }
    else
    {
        _12796 = 0.0f.xxxx;
    }
    float4 lift = _12796;
    bool onSnow = lift.z > 0.5f;
    float _12812;
    if (builtMeshFace)
    {
        _12812 = groundMap.Load(int3(fullPx, 0)).x - (0.0030000000260770320892333984375f * ambient_view.w);
    }
    else
    {
        float _12826;
        if (onSnow)
        {
            _12826 = depthMap.Load(int3(fullPx, 0)).x;
        }
        else
        {
            int2 param_3 = fullPx;
            float param_4 = depthMap.Load(int3(fullPx, 0)).x;
            float param_5 = scale;
            int2 param_6 = limitPx;
            _12826 = closeSpritePinholesDepth(param_3, param_4, param_5, param_6);
        }
        _12812 = _12826;
    }
    float closedCentreDepth = _12812;
    if (closedCentreDepth < 1.0f)
    {
        centre.z = ((0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f) * 27.7128124237060546875f;
        centre.w = 0.0f;
    }
    float3 p = centre.xyz;
    float3 pSmooth = p;
    bool hasVertGrad = true;
    bool isSprite = centre.w < 0.25f;
    float _12872;
    if (isSprite)
    {
        _12872 = clamp(2.599999904632568359375f * scale, max(2.599999904632568359375f, ambScale * 1.35000002384185791015625f), max(5.5f, 2.599999904632568359375f * scale));
    }
    else
    {
        _12872 = clamp(1.75f * scale, max(1.75f, ambScale), max(4.0f, 1.75f * scale));
    }
    float _step = _12872;
    float maxCont = max(3.5f, (1.35000002384185791015625f * _step) / max(scale, 0.25f));
    float2 param_7 = pixel - float2(_step, 0.0f);
    float4 leftP = positionAt(param_7);
    float2 param_8 = pixel + float2(_step, 0.0f);
    float4 rightP = positionAt(param_8);
    float2 param_9 = pixel - float2(0.0f, _step);
    float4 upP = positionAt(param_9);
    float2 param_10 = pixel + float2(0.0f, _step);
    float4 downP = positionAt(param_10);
    float3 left = leftP.xyz;
    float3 right = rightP.xyz;
    float3 up = upP.xyz;
    float3 down = downP.xyz;
    bool _12947 = leftP.w < 0.75f;
    bool _12955;
    if (_12947)
    {
        _12955 = (leftP.w < 0.25f) == isSprite;
    }
    else
    {
        _12955 = _12947;
    }
    bool _12966;
    if (_12955)
    {
        _12966 = abs(p.z - left.z) < maxCont;
    }
    else
    {
        _12966 = _12955;
    }
    bool lOk = _12966;
    bool _12970 = rightP.w < 0.75f;
    bool _12978;
    if (_12970)
    {
        _12978 = (rightP.w < 0.25f) == isSprite;
    }
    else
    {
        _12978 = _12970;
    }
    bool _12989;
    if (_12978)
    {
        _12989 = abs(right.z - p.z) < maxCont;
    }
    else
    {
        _12989 = _12978;
    }
    bool rOk = _12989;
    bool _12993 = upP.w < 0.75f;
    bool _13001;
    if (_12993)
    {
        _13001 = (upP.w < 0.25f) == isSprite;
    }
    else
    {
        _13001 = _12993;
    }
    bool _13012;
    if (_13001)
    {
        _13012 = abs(p.z - up.z) < maxCont;
    }
    else
    {
        _13012 = _13001;
    }
    bool uOk = _13012;
    bool _13016 = downP.w < 0.75f;
    bool _13024;
    if (_13016)
    {
        _13024 = (downP.w < 0.25f) == isSprite;
    }
    else
    {
        _13024 = _13016;
    }
    bool _13035;
    if (_13024)
    {
        _13035 = abs(down.z - p.z) < maxCont;
    }
    else
    {
        _13035 = _13024;
    }
    bool dOk = _13035;
    float creaseTol = max(2.2000000476837158203125f, (0.550000011920928955078125f * _step) / max(scale, 0.25f));
    float dLx = p.z - left.z;
    float dRx = right.z - p.z;
    float dUy = p.z - up.z;
    float dDy = down.z - p.z;
    bool _13071 = lOk && rOk;
    bool _13080;
    if (_13071)
    {
        _13080 = abs(dRx - dLx) < creaseTol;
    }
    else
    {
        _13080 = _13071;
    }
    bool _13088;
    if (_13080)
    {
        _13088 = (dRx * dLx) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _13088 = _13080;
    }
    bool xSmooth = _13088;
    bool _13092 = uOk && dOk;
    bool _13101;
    if (_13092)
    {
        _13101 = abs(dDy - dUy) < creaseTol;
    }
    else
    {
        _13101 = _13092;
    }
    bool _13108;
    if (_13101)
    {
        _13108 = (dDy * dUy) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _13108 = _13101;
    }
    bool ySmooth = _13108;
    float dxSpan = _step;
    float dySpan = _step;
    float3 _13115;
    if (xSmooth)
    {
        _13115 = (right - left) * 0.5f;
    }
    else
    {
        float3 _13124;
        if (lOk)
        {
            _13124 = p - left;
        }
        else
        {
            float3 _13132;
            if (rOk)
            {
                _13132 = right - p;
            }
            else
            {
                _13132 = float3(_step / max(scale, 0.25f), 0.0f, 0.0f);
            }
            _13124 = _13132;
        }
        _13115 = _13124;
    }
    float3 dx = _13115;
    float3 _13149;
    if (ySmooth)
    {
        _13149 = (down - up) * 0.5f;
    }
    else
    {
        float3 _13158;
        if (uOk)
        {
            _13158 = p - up;
        }
        else
        {
            float3 _13166;
            if (dOk)
            {
                _13166 = down - p;
            }
            else
            {
                _13166 = float3(0.0f, _step / max(scale, 0.25f), 0.0f);
            }
            _13158 = _13166;
        }
        _13149 = _13158;
    }
    float3 dy = _13149;
    float fineStep = max(1.0f, ambScale);
    bool _13188 = (!lOk) && (!rOk);
    bool _13195;
    if (_13188)
    {
        _13195 = _step > (fineStep + 0.5f);
    }
    else
    {
        _13195 = _13188;
    }
    if (_13195)
    {
        float fineMaxCont = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_11 = pixel - float2(fineStep, 0.0f);
        float4 lfP = positionAt(param_11);
        float2 param_12 = pixel + float2(fineStep, 0.0f);
        float4 rfP = positionAt(param_12);
        bool _13223 = lfP.w < 0.75f;
        bool _13231;
        if (_13223)
        {
            _13231 = (lfP.w < 0.25f) == isSprite;
        }
        else
        {
            _13231 = _13223;
        }
        bool _13242;
        if (_13231)
        {
            _13242 = abs(p.z - lfP.z) < fineMaxCont;
        }
        else
        {
            _13242 = _13231;
        }
        bool lfOk = _13242;
        bool _13246 = rfP.w < 0.75f;
        bool _13254;
        if (_13246)
        {
            _13254 = (rfP.w < 0.25f) == isSprite;
        }
        else
        {
            _13254 = _13246;
        }
        bool _13265;
        if (_13254)
        {
            _13265 = abs(rfP.z - p.z) < fineMaxCont;
        }
        else
        {
            _13265 = _13254;
        }
        bool rfOk = _13265;
        if (lfOk || rfOk)
        {
            dxSpan = fineStep;
            float3 _13275;
            if (lfOk && rfOk)
            {
                _13275 = (rfP.xyz - lfP.xyz) * 0.5f;
            }
            else
            {
                float3 _13286;
                if (lfOk)
                {
                    _13286 = p - lfP.xyz;
                }
                else
                {
                    _13286 = rfP.xyz - p;
                }
                _13275 = _13286;
            }
            dx = _13275;
        }
    }
    hasVertGrad = uOk || dOk;
    bool _13307 = (!uOk) && (!dOk);
    bool _13314;
    if (_13307)
    {
        _13314 = _step > (fineStep + 0.5f);
    }
    else
    {
        _13314 = _13307;
    }
    if (_13314)
    {
        float fineMaxCont_1 = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_13 = pixel - float2(0.0f, fineStep);
        float4 ufP = positionAt(param_13);
        float2 param_14 = pixel + float2(0.0f, fineStep);
        float4 dfP = positionAt(param_14);
        bool _13341 = ufP.w < 0.75f;
        bool _13349;
        if (_13341)
        {
            _13349 = (ufP.w < 0.25f) == isSprite;
        }
        else
        {
            _13349 = _13341;
        }
        bool _13360;
        if (_13349)
        {
            _13360 = abs(p.z - ufP.z) < fineMaxCont_1;
        }
        else
        {
            _13360 = _13349;
        }
        bool ufOk = _13360;
        bool _13364 = dfP.w < 0.75f;
        bool _13372;
        if (_13364)
        {
            _13372 = (dfP.w < 0.25f) == isSprite;
        }
        else
        {
            _13372 = _13364;
        }
        bool _13383;
        if (_13372)
        {
            _13383 = abs(dfP.z - p.z) < fineMaxCont_1;
        }
        else
        {
            _13383 = _13372;
        }
        bool dfOk = _13383;
        hasVertGrad = ufOk || dfOk;
        if (hasVertGrad)
        {
            dySpan = fineStep;
            float3 _13394;
            if (ufOk && dfOk)
            {
                _13394 = (dfP.xyz - ufP.xyz) * 0.5f;
            }
            else
            {
                float3 _13405;
                if (ufOk)
                {
                    _13405 = p - ufP.xyz;
                }
                else
                {
                    _13405 = dfP.xyz - p;
                }
                _13394 = _13405;
            }
            dy = _13394;
        }
    }
    if (isSprite)
    {
        float step2 = _step * 2.0f;
        float maxCont2 = max(6.0f, (1.5499999523162841796875f * step2) / max(scale, 0.25f));
        float2 param_15 = pixel - float2(step2, 0.0f);
        float4 l2P = positionAt(param_15);
        float2 param_16 = pixel + float2(step2, 0.0f);
        float4 r2P = positionAt(param_16);
        float2 param_17 = pixel - float2(0.0f, step2);
        float4 u2P = positionAt(param_17);
        float2 param_18 = pixel + float2(0.0f, step2);
        float4 d2P = positionAt(param_18);
        float3 l2 = l2P.xyz;
        float3 r2 = r2P.xyz;
        float3 u2 = u2P.xyz;
        float3 d2 = d2P.xyz;
        bool _13480;
        if (lOk)
        {
            _13480 = l2P.w < 0.25f;
        }
        else
        {
            _13480 = lOk;
        }
        bool _13491;
        if (_13480)
        {
            _13491 = abs(left.z - l2.z) < maxCont;
        }
        else
        {
            _13491 = _13480;
        }
        bool _13502;
        if (_13491)
        {
            _13502 = abs(p.z - l2.z) < maxCont2;
        }
        else
        {
            _13502 = _13491;
        }
        bool _13519;
        if (_13502)
        {
            _13519 = abs((p.z - left.z) - (left.z - l2.z)) < creaseTol;
        }
        else
        {
            _13519 = _13502;
        }
        bool l2Ok = _13519;
        bool _13527;
        if (rOk)
        {
            _13527 = r2P.w < 0.25f;
        }
        else
        {
            _13527 = rOk;
        }
        bool _13538;
        if (_13527)
        {
            _13538 = abs(r2.z - right.z) < maxCont;
        }
        else
        {
            _13538 = _13527;
        }
        bool _13549;
        if (_13538)
        {
            _13549 = abs(r2.z - p.z) < maxCont2;
        }
        else
        {
            _13549 = _13538;
        }
        bool _13566;
        if (_13549)
        {
            _13566 = abs((r2.z - right.z) - (right.z - p.z)) < creaseTol;
        }
        else
        {
            _13566 = _13549;
        }
        bool r2Ok = _13566;
        bool _13574;
        if (uOk)
        {
            _13574 = u2P.w < 0.25f;
        }
        else
        {
            _13574 = uOk;
        }
        bool _13585;
        if (_13574)
        {
            _13585 = abs(up.z - u2.z) < maxCont;
        }
        else
        {
            _13585 = _13574;
        }
        bool _13596;
        if (_13585)
        {
            _13596 = abs(p.z - u2.z) < maxCont2;
        }
        else
        {
            _13596 = _13585;
        }
        bool _13613;
        if (_13596)
        {
            _13613 = abs((p.z - up.z) - (up.z - u2.z)) < creaseTol;
        }
        else
        {
            _13613 = _13596;
        }
        bool u2Ok = _13613;
        bool _13621;
        if (dOk)
        {
            _13621 = d2P.w < 0.25f;
        }
        else
        {
            _13621 = dOk;
        }
        bool _13632;
        if (_13621)
        {
            _13632 = abs(d2.z - down.z) < maxCont;
        }
        else
        {
            _13632 = _13621;
        }
        bool _13643;
        if (_13632)
        {
            _13643 = abs(d2.z - p.z) < maxCont2;
        }
        else
        {
            _13643 = _13632;
        }
        bool _13660;
        if (_13643)
        {
            _13660 = abs((d2.z - down.z) - (down.z - p.z)) < creaseTol;
        }
        else
        {
            _13660 = _13643;
        }
        bool d2Ok = _13660;
        if ((xSmooth && l2Ok) && r2Ok)
        {
            dx = (r2 - l2) * 0.25f;
        }
        else
        {
            if (((!xSmooth) && lOk) && rOk)
            {
                float _13683;
                if (l2Ok)
                {
                    _13683 = abs((p.z - left.z) - (left.z - l2.z));
                }
                else
                {
                    _13683 = 10000.0f;
                }
                float errL = _13683;
                float _13703;
                if (r2Ok)
                {
                    _13703 = abs((r2.z - right.z) - (right.z - p.z));
                }
                else
                {
                    _13703 = 10000.0f;
                }
                float errR = _13703;
                float3 _13723;
                if (errR < errL)
                {
                    float3 _13727;
                    if (r2Ok)
                    {
                        _13727 = (r2 - p) * 0.5f;
                    }
                    else
                    {
                        _13727 = right - p;
                    }
                    _13723 = _13727;
                }
                else
                {
                    float3 _13741;
                    if (l2Ok)
                    {
                        _13741 = (p - l2) * 0.5f;
                    }
                    else
                    {
                        _13741 = p - left;
                    }
                    _13723 = _13741;
                }
                dx = _13723;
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
                float _13776;
                if (u2Ok)
                {
                    _13776 = abs((p.z - up.z) - (up.z - u2.z));
                }
                else
                {
                    _13776 = 10000.0f;
                }
                float errU = _13776;
                float _13795;
                if (d2Ok)
                {
                    _13795 = abs((d2.z - down.z) - (down.z - p.z));
                }
                else
                {
                    _13795 = 10000.0f;
                }
                float errD = _13795;
                float3 _13815;
                if (errD < errU)
                {
                    float3 _13819;
                    if (d2Ok)
                    {
                        _13819 = (d2 - p) * 0.5f;
                    }
                    else
                    {
                        _13819 = down - p;
                    }
                    _13815 = _13819;
                }
                else
                {
                    float3 _13833;
                    if (u2Ok)
                    {
                        _13833 = (p - u2) * 0.5f;
                    }
                    else
                    {
                        _13833 = p - up;
                    }
                    _13815 = _13833;
                }
                dy = _13815;
            }
        }
        float zSum = p.z * 2.0f;
        float zW = 2.0f;
        bool _13858;
        if (lOk)
        {
            _13858 = xSmooth || (!rOk);
        }
        else
        {
            _13858 = lOk;
        }
        bool _13868;
        if (_13858)
        {
            _13868 = abs(left.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _13868 = _13858;
        }
        if (_13868)
        {
            zSum += left.z;
            zW += 1.0f;
        }
        bool _13884;
        if (rOk)
        {
            _13884 = xSmooth || (!lOk);
        }
        else
        {
            _13884 = rOk;
        }
        bool _13894;
        if (_13884)
        {
            _13894 = abs(right.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _13894 = _13884;
        }
        if (_13894)
        {
            zSum += right.z;
            zW += 1.0f;
        }
        bool _13910;
        if (uOk)
        {
            _13910 = ySmooth || (!dOk);
        }
        else
        {
            _13910 = uOk;
        }
        bool _13920;
        if (_13910)
        {
            _13920 = abs(up.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _13920 = _13910;
        }
        if (_13920)
        {
            zSum += up.z;
            zW += 1.0f;
        }
        bool _13936;
        if (dOk)
        {
            _13936 = ySmooth || (!uOk);
        }
        else
        {
            _13936 = dOk;
        }
        bool _13946;
        if (_13936)
        {
            _13946 = abs(down.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _13946 = _13936;
        }
        if (_13946)
        {
            zSum += down.z;
            zW += 1.0f;
        }
        bool _13957 = xSmooth && l2Ok;
        bool _13968;
        if (_13957)
        {
            _13968 = abs(l2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _13968 = _13957;
        }
        if (_13968)
        {
            zSum += (l2.z * 0.5f);
            zW += 0.5f;
        }
        bool _13980 = xSmooth && r2Ok;
        bool _13990;
        if (_13980)
        {
            _13990 = abs(r2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _13990 = _13980;
        }
        if (_13990)
        {
            zSum += (r2.z * 0.5f);
            zW += 0.5f;
        }
        bool _14002 = ySmooth && u2Ok;
        bool _14012;
        if (_14002)
        {
            _14012 = abs(u2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _14012 = _14002;
        }
        if (_14012)
        {
            zSum += (u2.z * 0.5f);
            zW += 0.5f;
        }
        bool _14024 = ySmooth && d2Ok;
        bool _14034;
        if (_14024)
        {
            _14034 = abs(d2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _14034 = _14024;
        }
        if (_14034)
        {
            zSum += (d2.z * 0.5f);
            zW += 0.5f;
        }
        pSmooth.z = zSum / zW;
    }
    float3 rawCross = cross(dy, dx);
    float rawLen = length(rawCross);
    float3 _14058;
    if (rawLen > 9.9999997473787516355514526367188e-06f)
    {
        _14058 = rawCross / rawLen.xxx;
    }
    else
    {
        _14058 = float3(0.0f, 0.0f, 1.0f);
    }
    float3 n = _14058;
    if (n.z < 0.0f)
    {
        n = -n;
    }
    float3 nSurf = n;
    float gradJump = max(abs(dx.z) / max(dxSpan / scale, 0.5f), abs(dy.z) / max(dySpan / scale, 0.5f));
    float3 _14098;
    if (centre.w > 0.25f)
    {
        _14098 = n;
    }
    else
    {
        _14098 = normalize(lerp(n, float3(0.0f, 0.0f, 1.0f), 0.25f.xxx));
    }
    float3 normal = _14098;
    uint _14111_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _14111_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    int _14118;
    if (hasVoxels)
    {
        int2 param_19 = vSize;
        _14118 = voxelAoRows(param_19);
    }
    else
    {
        _14118 = 1;
    }
    int vAoRows = _14118;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _14145 = hasVoxels && (vAoSize > 0);
    bool _14154;
    if (_14145)
    {
        _14154 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _14154 = _14145;
    }
    bool hasColBounds = _14154;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    bool _14175 = centre.w < 0.25f;
    bool _14184;
    if (_14175)
    {
        uint _14181_dummy_parameter;
        _14184 = int2(spvTextureSize(simMaskMap, uint(0), _14181_dummy_parameter)).x > 1;
    }
    else
    {
        _14184 = _14175;
    }
    float _14185;
    if (_14184)
    {
        _14185 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x;
    }
    else
    {
        _14185 = 0.0f;
    }
    float simMaskVal = _14185;
    float onAvatarMask = smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, simMaskVal);
    float radius = ambient_params.x;
    float thickness = ambient_params.w;
    float visibility = 1.0f;
    float3 bentNormal = normal;
    bool hasObjectGTAO = false;
    bool worldSpaceAO = ambient_sunLot.w > 0.0f;
    bool _14217 = !worldSpaceAO;
    bool _14223;
    if (_14217)
    {
        _14223 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _14223 = _14217;
    }
    bool runScreenGTAO = _14223 && (onAvatarMask < 0.5f);
    if (runScreenGTAO)
    {
        visibility = 0.0f;
        float3 bentAccum = 0.0f.xxx;
        float3 _14235;
        if (centre.w < 0.25f)
        {
            _14235 = pSmooth + (normal * 0.949999988079071044921875f);
        }
        else
        {
            _14235 = p;
        }
        float3 pAO = _14235;
        float _14249;
        if (centre.w > 0.25f)
        {
            _14249 = radius * 1.85000002384185791015625f;
        }
        else
        {
            _14249 = radius;
        }
        float aoDistLimit = _14249;
        float2 _14329;
        for (int slice = 0; slice < 4; slice++)
        {
            float phi = ((float(slice) + 0.5f) * 3.1415927410125732421875f) / 4.0f;
            float2 direction = float2(cos(phi), sin(phi));
            float3 axis = float3(direction.y, -direction.x, 0.0f);
            float3 projected = normal - (axis * dot(normal, axis));
            float projectedLength = max(length(projected), 9.9999997473787516355514526367188e-05f);
            float cosN = clamp(projected.z / projectedLength, -1.0f, 1.0f);
            float n_1 = sign(dot(projected.xy, direction)) * acos(cosN);
            float sliceRadialShift = (float(slice) + 0.5f) / 4.0f;
            float2 horizons = 0.0f.xx;
            for (int side = 0; side < 2; side++)
            {
                if (side == 0)
                {
                    _14329 = direction;
                }
                else
                {
                    _14329 = -direction;
                }
                float2 sideDirection = _14329;
                float best = -1.0f;
                for (int i = 0; i < 4; i++)
                {
                    float t = (float(i) + sliceRadialShift) / 4.0f;
                    float2 offset = (sideDirection * (((radius * t) * t) + 1.5f)) * scale;
                    float2 samplePixel = pixel + offset;
                    bool _14369 = any(bool2(samplePixel.x < 0.0f.xx.x, samplePixel.y < 0.0f.xx.y));
                    bool _14378;
                    if (!_14369)
                    {
                        _14378 = samplePixel.x >= ambient_extent.x;
                    }
                    else
                    {
                        _14378 = _14369;
                    }
                    bool _14387;
                    if (!_14378)
                    {
                        _14387 = samplePixel.y >= ambient_extent.y;
                    }
                    else
                    {
                        _14387 = _14378;
                    }
                    if (_14387)
                    {
                        break;
                    }
                    float2 param_20 = samplePixel;
                    float4 samplePos = positionAt(param_20);
                    bool _14397 = samplePos.w > 0.75f;
                    bool _14410;
                    if (!_14397)
                    {
                        bool _14403 = centre.w < 0.25f;
                        bool _14409;
                        if (_14403)
                        {
                            _14409 = samplePos.w > 0.25f;
                        }
                        else
                        {
                            _14409 = _14403;
                        }
                        _14410 = _14409;
                    }
                    else
                    {
                        _14410 = _14397;
                    }
                    if (_14410)
                    {
                        continue;
                    }
                    float3 delta = samplePos.xyz - pAO;
                    float _distance = length(delta);
                    float distW = smoothstep(1.0f, 0.0f, _distance / max(aoDistLimit, 1.0f));
                    float falloff = (distW * distW) * clamp((thickness - delta.z) / (0.5f * thickness), 0.0f, 1.0f);
                    float cosine = lerp(-1.0f, delta.z / max(_distance, 9.9999997473787516355514526367188e-05f), falloff);
                    best = max(best, cosine);
                }
                if (side == 0)
                {
                    horizons.x = acos(clamp(best, -1.0f, 1.0f));
                }
                else
                {
                    horizons.y = -acos(clamp(best, -1.0f, 1.0f));
                }
            }
            float h1 = n_1 + min(horizons.x - n_1, 1.57079637050628662109375f);
            float h0 = n_1 + max(horizons.y - n_1, -1.57079637050628662109375f);
            float sinN = sin(n_1);
            float sliceVis = (projectedLength * 0.25f) * ((((-cos((2.0f * h0) - n_1)) + cosN) + ((2.0f * h0) * sinN)) + (((-cos((2.0f * h1) - n_1)) + cosN) + ((2.0f * h1) * sinN)));
            visibility += sliceVis;
            float bentAng = 0.5f * (h0 + h1);
            float3 sliceBent = float3(direction * sin(bentAng), cos(bentAng));
            bentAccum += (sliceBent * max(sliceVis, 0.0199999995529651641845703125f));
        }
        visibility = clamp(visibility / 4.0f, 0.0f, 1.0f);
        float bentLen = length(bentAccum);
        if (bentLen > 9.9999997473787516355514526367188e-05f)
        {
            bentNormal = normalize(lerp(normal, bentAccum / bentLen.xxx, clamp(ambient_params.y, 0.0f, 1.0f).xxx));
        }
    }
    float mbA = 0.116488002240657806396484375f;
    float mbB = -0.4132219851016998291015625f;
    float mbC = 1.29644405841827392578125f;
    float multiBounceVis = pow(clamp(visibility * ((visibility * ((mbA * visibility) + mbB)) + mbC), 0.0f, 1.0f), 1.2999999523162841796875f);
    float occlusion = clamp(lerp(1.0f, multiBounceVis, ambient_params.y), 0.20000000298023223876953125f, 1.0f);
    float _14599;
    if (centre.w < 0.25f)
    {
        _14599 = (0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f;
    }
    else
    {
        _14599 = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
    }
    float key = _14599;
    float2 param_21 = p.xy;
    float param_22 = key;
    bool param_23 = centre.w > 0.25f;
    float2 param_24 = ambient_frame.xy;
    float3 here = lotPoint(param_21, param_22, param_23, param_24);
    float riseHere;
    if (centre.w > 0.25f)
    {
        riseHere = 0.0f;
    }
    else
    {
        bool _14641 = ambient_sunLot.w > 0.0f;
        bool _14649;
        if (_14641)
        {
            uint _14646_dummy_parameter;
            _14649 = int2(spvTextureSize(overheadMap, uint(0), _14646_dummy_parameter)).x > 1;
        }
        else
        {
            _14649 = _14641;
        }
        if (_14649)
        {
            float2 param_25 = pixel;
            float gAtHere = groundAt(param_25);
            float _14659;
            if (gAtHere > (-10000.0f))
            {
                float2 param_26 = p.xy;
                float param_27 = gAtHere / 27.7128124237060546875f;
                bool param_28 = true;
                float2 param_29 = ambient_frame.xy;
                _14659 = lotPoint(param_26, param_27, param_28, param_29).z;
            }
            else
            {
                float2 param_30 = here.xy;
                float param_31 = ambient_contact.w;
                _14659 = terrainBaseClamped(param_30, param_31);
            }
            float fallbackBaseZ = _14659;
            float2 param_32 = here.xy;
            float param_33 = fallbackBaseZ;
            float groundBaseZ = terrainBaseAt(param_32, param_33);
            riseHere = max(0.0f, here.z - groundBaseZ) * 40.0f;
        }
        else
        {
            float2 param_34 = pixel;
            bool _14701 = groundAt(param_34) < (-10000.0f);
            bool _14710;
            if (!_14701)
            {
                float2 param_35 = pixel + float2(0.0f, 4.0f);
                _14710 = groundAt(param_35) < (-10000.0f);
            }
            else
            {
                _14710 = _14701;
            }
            float _14711;
            if (_14710)
            {
                _14711 = max(20.0f, (here.z - ambient_contact.w) * 40.0f);
            }
            else
            {
                float2 param_36 = pixel;
                float param_37 = p.z;
                _14711 = riseAt(param_36, param_37);
            }
            riseHere = _14711;
        }
    }
    float _14739;
    if ((centre.w > 0.25f) || (riseHere >= 6.0f))
    {
        _14739 = 1.0f;
    }
    else
    {
        float2 param_38 = pixel;
        float param_39 = here.z;
        float param_40 = scale;
        _14739 = spriteFlatness(param_38, param_39, param_40);
    }
    float onGround = (1.0f - smoothstep(2.0f, 6.0f, riseHere)) * _14739;
    if (onSnow)
    {
        here += (float3(1.25f, 1.25f, 1.0f) * lift.y);
        onGround = 1.0f;
        occlusion = 1.0f;
        if (centre.w < 0.25f)
        {
            bentNormal = float3(0.0f, -0.866025388240814208984375f, 0.5f);
            normal = float3(0.0f, -0.866025388240814208984375f, 0.5f);
            nSurf = float3(0.0f, -0.866025388240814208984375f, 0.5f);
        }
    }
    int2 hereCell = int2(floor(here.xy + ambient_frame.w.xx));
    int storiesCount = indoorStories();
    int2 param_41 = hereCell;
    int param_42 = 0;
    float param_43 = here.z;
    float hereBase0 = floorAt(param_41, param_42, param_43);
    int candUpperRow = clamp(int(floor(((here.z - hereBase0) / 2.9500000476837158203125f) + 0.5f)), 1, max(1, (storiesCount - 1)));
    float _14803;
    if (candUpperRow < storiesCount)
    {
        int2 param_44 = hereCell;
        int param_45 = candUpperRow;
        float param_46 = -100.0f;
        _14803 = floorAt(param_44, param_45, param_46);
    }
    else
    {
        _14803 = -100.0f;
    }
    float floor2Z = _14803;
    float _14819;
    if (floor2Z > (-50.0f))
    {
        _14819 = (1.0f - smoothstep(0.07999999821186065673828125f, 0.2199999988079071044921875f, abs(here.z - floor2Z))) * smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _14819 = 0.0f;
    }
    float onLevel2Floor = _14819;
    float _14838;
    if (floor2Z > (-50.0f))
    {
        _14838 = floor2Z;
    }
    else
    {
        float _14846;
        if (candUpperRow < storiesCount)
        {
            _14846 = hereBase0 + (float(candUpperRow) * 2.9500000476837158203125f);
        }
        else
        {
            _14846 = -100.0f;
        }
        _14838 = _14846;
    }
    float seamZ = _14838;
    float rimKeyShift = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f))) * 0.100000001490116119384765625f;
    float4 built = builtSurfaceMap.Load(int3(int2(pixel), 0));
    int _14875;
    if ((centre.w < 0.25f) && (!onSnow))
    {
        _14875 = int((built.w * 4.0f) + 0.5f);
    }
    else
    {
        _14875 = 0;
    }
    int builtKind = _14875;
    bool _14887 = builtKind == 1;
    bool _14896;
    if (_14887)
    {
        int2 param_47 = hereCell;
        int param_48 = 1;
        int param_49 = 0;
        _14896 = maskCatAt(param_47, param_48, param_49) != 0;
    }
    else
    {
        _14896 = _14887;
    }
    bool _14905;
    if (_14896)
    {
        _14905 = abs(here.z - hereBase0) < 0.1500000059604644775390625f;
    }
    else
    {
        _14905 = _14896;
    }
    float _14906;
    if (_14905)
    {
        _14906 = smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _14906 = 0.0f;
    }
    float onRaisedFloor = _14906;
    onGround = max(onGround, onRaisedFloor);
    float slabRim = 0.0f;
    float slabDz = 0.0f;
    bool _14926 = ((builtKind == 0) || (builtKind == 1)) && (!onSnow);
    bool _14932;
    if (_14926)
    {
        _14932 = centre.w < 0.25f;
    }
    else
    {
        _14932 = _14926;
    }
    bool _14935 = _14932 && (seamZ > (-50.0f));
    bool _14943;
    if (_14935)
    {
        _14943 = here.z >= (seamZ - 0.0599999986588954925537109375f);
    }
    else
    {
        _14943 = _14935;
    }
    bool _14951;
    if (_14943)
    {
        _14951 = here.z <= (seamZ + 0.23999999463558197021484375f);
    }
    else
    {
        _14951 = _14943;
    }
    if (_14951)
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
            float _15038 = matchArchWall(param_55, param_56, param_57, param_58, param_59, param_60);
            float3 tmpPos = param_59;
            float2 tmpN = param_60;
            float rimWall = _15038;
            if (rimWall > 0.5f)
            {
                slabRim = 1.0f;
                slabDz = testDz;
            }
        }
    }
    onLevel2Floor *= (1.0f - slabRim);
    float onFlatFloor = max(onGround, onLevel2Floor);
    float onDynamicSim = onAvatarMask;
    uint _15058_dummy_parameter;
    bool _15065 = ((int2(spvTextureSize(simMaskMap, uint(0), _15058_dummy_parameter)).x <= 1) && (onDynamicSim < 0.9900000095367431640625f)) && hasVoxels;
    bool _15071;
    if (_15065)
    {
        _15071 = ambient_shadowView.w > 0.5f;
    }
    else
    {
        _15071 = _15065;
    }
    bool _15077;
    if (_15071)
    {
        _15077 = centre.w < 0.25f;
    }
    else
    {
        _15077 = _15071;
    }
    if (_15077)
    {
        float2 wpSelf = ambient_shadowView.xy + (p.xy * ambient_shadowView.z);
        bool _15094 = wpSelf.x >= ambient_dynShadowBounds.x;
        bool _15102;
        if (_15094)
        {
            _15102 = wpSelf.y >= ambient_dynShadowBounds.y;
        }
        else
        {
            _15102 = _15094;
        }
        bool _15110;
        if (_15102)
        {
            _15110 = wpSelf.x <= ambient_dynShadowBounds.z;
        }
        else
        {
            _15110 = _15102;
        }
        bool _15118;
        if (_15110)
        {
            _15118 = wpSelf.y <= ambient_dynShadowBounds.w;
        }
        else
        {
            _15118 = _15110;
        }
        if (_15118)
        {
            uint _15124_dummy_parameter;
            float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _15124_dummy_parameter)));
            bool _15128 = all(bool2(wpSelf.x >= 0.0f.xx.x, wpSelf.y >= 0.0f.xx.y));
            bool _15135;
            if (_15128)
            {
                _15135 = all(bool2(wpSelf.x < wSize.x, wpSelf.y < wSize.y));
            }
            else
            {
                _15135 = _15128;
            }
            if (_15135)
            {
                float wSelf = worldDepthMap.Load(int3(clamp(int2(floor(wpSelf)), int2(0, 0), int2(wSize) - int2(1, 1)), 0)).x;
                bool _15152 = wSelf < 0.99989998340606689453125f;
                bool _15162;
                if (_15152)
                {
                    _15162 = abs(((0.62000000476837158203125f - wSelf) / 0.0030000000260770320892333984375f) - key) < 0.07999999821186065673828125f;
                }
                else
                {
                    _15162 = _15152;
                }
                if (_15162)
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
    if (((onDynamicSim < 0.5f) && worldSpaceAO) && (builtKind == 2))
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
        bool _15197 = builtKind == 0;
        bool _15206;
        if (!_15197)
        {
            _15206 = (builtKind == 1) && (slabRim > 0.5f);
        }
        else
        {
            _15206 = _15197;
        }
        bool _15211 = (_15206 && worldSpaceAO) && (!onSnow);
        bool _15217;
        if (_15211)
        {
            _15217 = centre.w < 0.25f;
        }
        else
        {
            _15217 = _15211;
        }
        if (((_15217 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f))
        {
            float _15234;
            if (hasVertGrad && (slabRim < 0.5f))
            {
                _15234 = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
            }
            else
            {
                _15234 = 0.0f;
            }
            float upCheck = _15234;
            float wallStoryRel = max(0.0f, (here.z - hereBase0) - (floor(max(0.0f, (here.z - hereBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f) * 2.9500000476837158203125f));
            float midWallBand = smoothstep(0.4600000083446502685546875f, 0.60000002384185791015625f, wallStoryRel) * (1.0f - smoothstep(2.6700000762939453125f, 2.809999942779541015625f, wallStoryRel));
            float upLo = lerp(0.2800000011920928955078125f, 0.560000002384185791015625f, midWallBand);
            float upHi = lerp(0.439999997615814208984375f, 0.7200000286102294921875f, midWallBand);
            if (upCheck < upHi)
            {
                float wallKey = key - (slabRim * rimKeyShift);
                float _15299;
                if (slabRim > 0.5f)
                {
                    _15299 = 0.0f;
                }
                else
                {
                    _15299 = nSurf.x;
                }
                float3 param_64 = here + float3(0.0f, 0.0f, slabDz);
                float2 param_65 = p.xy - float2(0.0f, 40.0f * slabDz);
                float param_66 = wallKey + (0.800000011920928955078125f * slabDz);
                float param_67 = _15299;
                float3 param_68;
                float2 param_69;
                float _15312 = matchArchWall(param_64, param_65, param_66, param_67, param_68, param_69);
                matchedWallPos = param_68;
                matchedWallN = param_69;
                archWallMatch = _15312;
                if (archWallMatch > 0.001000000047497451305389404296875f)
                {
                    if (slabRim > 0.5f)
                    {
                        matchedWallPos.z = here.z;
                    }
                    archWallMatch *= (1.0f - smoothstep(upLo, upHi, upCheck));
                    float _15336;
                    if (slabRim > 0.5f)
                    {
                        _15336 = 0.0f;
                    }
                    else
                    {
                        _15336 = smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, dot(here.xy - matchedWallPos.xy, matchedWallN));
                    }
                    float frontOfWall = _15336;
                    if (hasVoxels && (frontOfWall > 0.001000000047497451305389404296875f))
                    {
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
    bool _15384 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.5f);
    bool _15390;
    if (_15384)
    {
        _15390 = centre.w < 0.25f;
    }
    else
    {
        _15390 = _15384;
    }
    bool _15393 = _15390 && (onLevel2Floor < 0.25f);
    bool _15399;
    if (_15393)
    {
        _15399 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _15399 = _15393;
    }
    bool _15403 = _15399 && (riseHere > 108.0f);
    bool _15410;
    if (_15403)
    {
        float3 param_77 = here;
        _15410 = indoors(param_77) < 0.20000000298023223876953125f;
    }
    else
    {
        _15410 = _15403;
    }
    float _15411;
    if (_15410)
    {
        _15411 = (smoothstep(108.0f, 116.0f, riseHere) * smoothstep(0.319999992847442626953125f, 0.60000002384185791015625f, dot(normal, float3(0.0f, -0.866025388240814208984375f, 0.5f)))) * (1.0f - archWallMatch);
    }
    else
    {
        _15411 = 0.0f;
    }
    float highRoof = _15411;
    float roofCalm = clamp(max(roofSnow, highRoof), 0.0f, 1.0f);
    if (roofCalm > 0.00999999977648258209228515625f)
    {
        occlusion = lerp(occlusion, 1.0f - ((1.0f - occlusion) * 0.14000000059604644775390625f), roofCalm);
    }
    if (worldSpaceAO && (onLevel2Floor > 0.00999999977648258209228515625f))
    {
        occlusion = lerp(occlusion, 1.0f, onLevel2Floor);
    }
    float wallFloor = 0.0f;
    bool _15455 = (onFlatFloor > 0.5f) && worldSpaceAO;
    bool _15472;
    if (_15455)
    {
        bool _15460 = ambient_params.y > 0.001000000047497451305389404296875f;
        bool _15471;
        if (!_15460)
        {
            bool _15470;
            if (onSnow)
            {
                _15470 = ambient_contact.y > 0.0f;
            }
            else
            {
                _15470 = onSnow;
            }
            _15471 = _15470;
        }
        else
        {
            _15471 = _15460;
        }
        _15472 = _15471;
    }
    else
    {
        _15472 = _15455;
    }
    if (_15472)
    {
        float3 param_78 = here;
        wallFloor = floorWallAO(param_78);
        bool _15479 = !onSnow;
        bool _15485;
        if (_15479)
        {
            _15485 = ambient_params.y > 0.001000000047497451305389404296875f;
        }
        else
        {
            _15485 = _15479;
        }
        if (_15485)
        {
            occlusion *= (1.0f - ((0.4199999868869781494140625f * clamp(ambient_params.y, 0.0f, 1.0f)) * clamp(wallFloor, 0.0f, 1.35000002384185791015625f)));
        }
    }
    float contact = 1.0f;
    if (worldSpaceAO)
    {
        bool _15512 = (((centre.w > 0.25f) || onSnow) || (onLevel2Floor > 0.5f)) || (onRaisedFloor > 0.5f);
        bool _15532;
        if (_15512)
        {
            bool _15517 = ambient_contact.y > 0.0f;
            bool _15531;
            if (!_15517)
            {
                bool _15524 = (!onSnow) && hasVoxels;
                bool _15530;
                if (_15524)
                {
                    _15530 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _15530 = _15524;
                }
                _15531 = _15530;
            }
            else
            {
                _15531 = _15517;
            }
            _15532 = _15531;
        }
        else
        {
            _15532 = _15512;
        }
        if (_15532)
        {
            if (hasVoxels)
            {
                int levelRow = (onLevel2Floor > 0.5f) ? candUpperRow : 0;
                float voxelContact = 0.0f;
                float3 param_79 = here;
                int param_80 = levelRow;
                int2 param_81 = vSize;
                float param_82;
                float _15552 = voxelGroundAO(param_79, param_80, param_81, param_82);
                voxelContact = param_82;
                float voxelHemi = _15552;
                float borderDist = min(min(here.x, lotSz.x - here.x), min(here.y, lotSz.y - here.y));
                if ((onLevel2Floor <= 0.5f) && (borderDist < 0.3499999940395355224609375f))
                {
                    float wOff = 1.0f - smoothstep(-0.0500000007450580596923828125f, 0.3499999940395355224609375f, borderDist);
                    float offContact = 0.0f;
                    float3 param_83 = here;
                    float param_84 = scale;
                    float param_85;
                    float _15590 = offLotGroundAO(param_83, param_84, param_85);
                    offContact = param_85;
                    float offHemi = _15590;
                    voxelContact = max(voxelContact, offContact * wOff);
                    voxelHemi = max(voxelHemi, offHemi * wOff);
                }
                bool _15603 = !onSnow;
                bool _15609;
                if (_15603)
                {
                    _15609 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _15609 = _15603;
                }
                if (_15609)
                {
                    float voxelVis = 1.0f - ((0.89999997615814208984375f * clamp(ambient_params.y, 0.0f, 1.0f)) * voxelHemi);
                    occlusion = max(occlusion * voxelVis, 0.300000011920928955078125f);
                }
                if (ambient_contact.y > 0.0f)
                {
                    float combinedContact = voxelContact;
                    if (onSnow)
                    {
                        combinedContact = max(combinedContact, 0.550000011920928955078125f * clamp(wallFloor, 0.0f, 1.0f));
                    }
                    contact = 1.0f - (ambient_contact.y * clamp(combinedContact, 0.0f, 1.0f));
                }
            }
            else
            {
                if (ambient_contact.y > 0.0f)
                {
                    float detail = ambient_frame.z;
                    uint _15658_dummy_parameter;
                    int2 footSize = int2(spvTextureSize(footMap, uint(0), _15658_dummy_parameter));
                    float2 invFootSize = 1.0f.xx / float2(footSize);
                    float2 at = (here.xy + ambient_frame.w.xx) * detail;
                    float best_1 = 0.0f;
                    float sum = 0.0f;
                    int2 base = int2(floor(at - 1.5f.xx));
                    float _15771;
                    float _15779;
                    float _15787;
                    int2 _15806;
                    int2 _15812;
                    for (int qy = 0; qy < 4; qy += 2)
                    {
                        for (int qx = 0; qx < 4; qx += 2)
                        {
                            int2 qb = base + int2(qx, qy);
                            bool _15706 = (qb.x + 1) < 0;
                            bool _15714;
                            if (!_15706)
                            {
                                _15714 = (qb.y + 1) < 0;
                            }
                            else
                            {
                                _15714 = _15706;
                            }
                            bool _15723;
                            if (!_15714)
                            {
                                _15723 = qb.x >= footSize.x;
                            }
                            else
                            {
                                _15723 = _15714;
                            }
                            bool _15732;
                            if (!_15723)
                            {
                                _15732 = qb.y >= footSize.y;
                            }
                            else
                            {
                                _15732 = _15723;
                            }
                            if (_15732)
                            {
                                continue;
                            }
                            float4 g = footMap.GatherRed(_footMap_sampler, (float2(qb) + 1.0f.xx) * invFootSize);
                            if (min(min(g.x, g.y), min(g.z, g.w)) >= 1.0f)
                            {
                                continue;
                            }
                            for (int k = 0; k < 4; k++)
                            {
                                if (k == 0)
                                {
                                    _15771 = g.x;
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _15779 = g.y;
                                    }
                                    else
                                    {
                                        if (k == 2)
                                        {
                                            _15787 = g.z;
                                        }
                                        else
                                        {
                                            _15787 = g.w;
                                        }
                                        _15779 = _15787;
                                    }
                                    _15771 = _15779;
                                }
                                float stored = _15771;
                                if (stored >= 1.0f)
                                {
                                    continue;
                                }
                                if (k == 0)
                                {
                                    _15806 = int2(0, 1);
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _15812 = int2(1, 1);
                                    }
                                    else
                                    {
                                        bool2 _15818 = (k == 2).xx;
                                        _15812 = int2(_15818.x ? int2(1, 0).x : int2(0, 0).x, _15818.y ? int2(1, 0).y : int2(0, 0).y);
                                    }
                                    _15806 = _15812;
                                }
                                int2 qo = _15806;
                                int2 texel = qb + qo;
                                bool _15828 = any(bool2(texel.x < int2(0, 0).x, texel.y < int2(0, 0).y));
                                bool _15836;
                                if (!_15828)
                                {
                                    _15836 = any(bool2(texel.x >= footSize.x, texel.y >= footSize.y));
                                }
                                else
                                {
                                    _15836 = _15828;
                                }
                                if (_15836)
                                {
                                    continue;
                                }
                                float footZ = (0.5f - stored) * 128.0f;
                                if (abs(footZ - here.z) > 0.25f)
                                {
                                    continue;
                                }
                                float near = max(0.0f, 1.0f - (length(((float2(texel) + 0.5f.xx) - at) / detail.xx) / 0.2199999988079071044921875f));
                                float w = pow(near, 1.35000002384185791015625f);
                                best_1 = max(best_1, w);
                                sum += w;
                            }
                        }
                    }
                    float3 param_86 = here;
                    float feet = max(clamp((0.819999992847442626953125f * best_1) + (0.0350000001490116119384765625f * sum), 0.0f, 1.0f), simFootAO(param_86));
                    uint _15896_dummy_parameter;
                    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _15896_dummy_parameter)));
                    float2 hCenter = (here.xy + ambient_frame.w.xx) * ambient_frame.z;
                    float over = ((0.5f - heightMap.Sample(_heightMap_sampler, hCenter / gridSize).x) * 128.0f) - here.z;
                    float under = smoothstep(0.20000000298023223876953125f, 0.4000000059604644775390625f, over) * (1.0f - smoothstep(2.0f, 2.599999904632568359375f, over));
                    contact = 1.0f - (ambient_contact.y * clamp(feet + (0.3499999940395355224609375f * under), 0.0f, 1.0f));
                }
            }
        }
    }
    else
    {
        bool _15938 = onGround > 0.0f;
        bool _15944;
        if (_15938)
        {
            _15944 = ambient_contact.y > 0.0f;
        }
        else
        {
            _15944 = _15938;
        }
        if (_15944)
        {
            float contactRadius = ambient_contact.x;
            float2 footHere = p.xy + float2(0.0f, riseHere);
            float covered = 0.0f;
            for (int d = 0; d < 8; d++)
            {
                float phi_1 = (((float(d) + 0.5f) * 2.0f) * 3.1415927410125732421875f) / 8.0f;
                float2 direction_1 = float2(cos(phi_1), sin(phi_1));
                float dirShift = 0.20000000298023223876953125f + (0.25f * float(d & 1));
                float best_2 = 0.0f;
                for (int i_1 = 1; i_1 <= 3; i_1++)
                {
                    float t_1 = (float(i_1) - dirShift) / 3.0f;
                    float2 samplePixel_1 = pixel + (((direction_1 * contactRadius) * t_1) * scale);
                    bool _16011 = any(bool2(samplePixel_1.x < 0.0f.xx.x, samplePixel_1.y < 0.0f.xx.y));
                    bool _16020;
                    if (!_16011)
                    {
                        _16020 = samplePixel_1.x >= ambient_extent.x;
                    }
                    else
                    {
                        _16020 = _16011;
                    }
                    bool _16029;
                    if (!_16020)
                    {
                        _16029 = samplePixel_1.y >= ambient_extent.y;
                    }
                    else
                    {
                        _16029 = _16020;
                    }
                    if (_16029)
                    {
                        break;
                    }
                    float2 param_87 = samplePixel_1;
                    float4 q = positionAt(param_87);
                    if (q.w > 0.75f)
                    {
                        continue;
                    }
                    float2 param_88 = samplePixel_1;
                    float param_89 = q.z;
                    float rise = riseAt(param_88, param_89);
                    float height = (rise - riseHere) / 0.866025388240814208984375f;
                    float along = length(((q.xy + float2(0.0f, rise)) - footHere) * float2(1.0f, 2.0f));
                    if ((height < 1.0f) || (along > contactRadius))
                    {
                        continue;
                    }
                    float near_1 = 1.0f - (along / contactRadius);
                    best_2 = max(best_2, (height / ((height + (0.5f * along)) + 2.0f)) * near_1);
                }
                covered += best_2;
            }
            contact = 1.0f - ((ambient_contact.y * onGround) * clamp((covered / 8.0f) * 4.0f, 0.0f, 1.0f));
        }
    }
    float nUp = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
    float nToward = dot(nSurf, float3(0.0f, 0.5f, 0.866025388240814208984375f));
    float nRight = nSurf.x;
    float3 nLot = float3((nToward + nRight) * 0.707106769084930419921875f, (nToward - nRight) * 0.707106769084930419921875f, nUp);
    float2 _16135;
    if (length(nLot.xy) > 0.1500000059604644775390625f)
    {
        _16135 = normalize(nLot.xy);
    }
    else
    {
        _16135 = 0.0f.xx;
    }
    float2 horizN = _16135;
    float gableWall = 0.0f;
    bool _16152 = ((worldSpaceAO && (!onSnow)) && hasVertGrad) && (archWallMatch < 0.9900000095367431640625f);
    bool _16158;
    if (_16152)
    {
        _16158 = centre.w < 0.25f;
    }
    else
    {
        _16158 = _16152;
    }
    bool _16167 = ((_16158 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f);
    bool _16173;
    if (_16167)
    {
        _16173 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _16173 = _16167;
    }
    bool _16177 = _16173 && (riseHere > 102.0f);
    bool _16184;
    if (_16177)
    {
        float3 param_90 = here;
        _16184 = indoors(param_90) < 0.20000000298023223876953125f;
    }
    else
    {
        _16184 = _16177;
    }
    if (_16184)
    {
        float upAbs = abs(nUp);
        bool _16191 = upAbs < 0.319999992847442626953125f;
        bool _16198;
        if (_16191)
        {
            _16198 = length(nLot.xy) > 0.5f;
        }
        else
        {
            _16198 = _16191;
        }
        if (_16198)
        {
            gableWall = (smoothstep(102.0f, 112.0f, riseHere) * (1.0f - smoothstep(0.180000007152557373046875f, 0.319999992847442626953125f, upAbs))) * (1.0f - archWallMatch);
            if (hasVoxels && (gableWall > 0.001000000047497451305389404296875f))
            {
                float3 param_91 = here;
                int2 param_92 = vSize;
                int param_93 = vHalfH;
                float param_94 = vTopMarginHalf;
                int2 param_95 = vSliceMax;
                float2 param_96 = lotSz;
                float param_97 = 0.1599999964237213134765625f;
                float gHull = dualViewHullSolid(param_91, param_92, param_93, param_94, param_95, param_96, param_97);
                gableWall *= (1.0f - smoothstep(0.180000007152557373046875f, 0.579999983310699462890625f, gHull));
            }
        }
    }
    float isVertical = 0.0f;
    float3 hereSurf = here;
    if (worldSpaceAO)
    {
        if (archWallMatch > 0.001000000047497451305389404296875f)
        {
            isVertical = ((archWallMatch * (1.0f - onFlatFloor)) * (1.0f - roofCalm)) * (1.0f - onDynamicSim);
            hereSurf = lerp(here, matchedWallPos, archWallMatch.xxx);
            horizN = matchedWallN;
            float3 wallViewN = normalize((float3(0.0f, 0.5f, 0.866025388240814208984375f) * ((matchedWallN.x + matchedWallN.y) * 0.707106769084930419921875f)) + float3((matchedWallN.x - matchedWallN.y) * 0.707106769084930419921875f, 0.0f, 0.0f));
            nSurf = normalize(lerp(nSurf, wallViewN, archWallMatch.xxx));
            normal = normalize(lerp(normal, normalize(lerp(wallViewN, float3(0.0f, 0.0f, 1.0f), 0.25f.xxx)), archWallMatch.xxx));
            nUp = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
            nLot = float3(matchedWallN, 0.0f);
        }
        if (gableWall > 0.001000000047497451305389404296875f)
        {
            isVertical = max(isVertical, gableWall * (1.0f - roofCalm));
            nLot = normalize(lerp(nLot, float3(horizN, 0.0f), gableWall.xxx));
        }
    }
    else
    {
        isVertical = ((((1.0f - onFlatFloor) * (1.0f - smoothstep(0.2199999988079071044921875f, 0.4199999868869781494140625f, abs(nUp)))) * (1.0f - roofCalm)) * (1.0f - smoothstep(2.5f, 4.5f, gradJump))) * (1.0f - onDynamicSim);
    }
    if (onDynamicSim > 0.00999999977648258209228515625f)
    {
        occlusion = lerp(occlusion, 1.0f - ((1.0f - occlusion) * 0.20000000298023223876953125f), onDynamicSim);
    }
    float inside = 0.0f;
    if (ambient_sunLot.w > 0.0f)
    {
        float2 insideOffset = horizN * (0.25f * isVertical);
        float3 param_98 = hereSurf + float3(insideOffset, 0.0f);
        inside = indoors(param_98);
    }
    float2 param_99 = hereSurf.xy;
    float param_100 = hereSurf.z;
    float hereRelZ = hereSurf.z - terrainBaseAt(param_99, param_100);
    float vertSkyLift = 1.0f;
    bool _16388 = ((isVertical > 0.00999999977648258209228515625f) && (!onSnow)) && (onDynamicSim < 0.5f);
    bool _16394;
    if (_16388)
    {
        _16394 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _16394 = _16388;
    }
    if (_16394)
    {
        float3 _16404;
        if ((centre.w < 0.25f) && (!worldSpaceAO))
        {
            float2 param_101 = p.xy;
            float param_102 = pSmooth.z / 27.7128124237060546875f;
            bool param_103 = false;
            float2 param_104 = ambient_frame.xy;
            _16404 = lotPoint(param_101, param_102, param_103, param_104);
        }
        else
        {
            _16404 = hereSurf;
        }
        float3 hereWall = _16404;
        float2 param_105 = hereWall.xy;
        float param_106 = hereWall.z;
        float wallRelZ = hereWall.z - terrainBaseAt(param_105, param_106);
        float aoStr = clamp(ambient_params.y, 0.0f, 1.0f) * isVertical;
        float zWall = max(0.0f, wallRelZ);
        float storyIdx = floor(max(0.0f, wallRelZ + 0.0500000007450580596923828125f) / 2.9500000476837158203125f);
        float storyRelZ = max(0.0f, wallRelZ - (storyIdx * 2.9500000476837158203125f));
        float zNorm = zWall / 2.9500000476837158203125f;
        float ramp = zNorm / (0.699999988079071044921875f + zNorm);
        float rawVertGrad = lerp(0.540000021457672119140625f, 1.2000000476837158203125f, ramp);
        vertSkyLift = lerp(1.0f, rawVertGrad, aoStr);
        float groundCrease = exp((-zWall) / 0.10999999940395355224609375f) * (1.0f - smoothstep(0.2599999904632568359375f, 0.519999980926513671875f, zWall));
        float upperFloorCrease = ((step(0.5f, storyIdx) * inside) * exp((-storyRelZ) / 0.0900000035762786865234375f)) * (1.0f - smoothstep(0.20000000298023223876953125f, 0.4199999868869781494140625f, storyRelZ));
        float baseAO = 1.0f - (aoStr * clamp((0.2199999988079071044921875f * groundCrease) + (0.14000000059604644775390625f * upperFloorCrease), 0.0f, 0.319999992847442626953125f));
        float _16504;
        if (worldSpaceAO)
        {
            float3 param_107 = hereWall;
            float2 param_108 = horizN;
            _16504 = wallCornerAO(param_107, param_108);
        }
        else
        {
            _16504 = 0.0f;
        }
        float cornerOcc = _16504;
        float cornerAO = 1.0f - ((0.3400000035762786865234375f * aoStr) * cornerOcc);
        float wallFloorZ = (hereWall.z - wallRelZ) + (storyIdx * 2.9500000476837158203125f);
        float _16532;
        if (hasVoxels && worldSpaceAO)
        {
            float3 param_109 = hereWall;
            float2 param_110 = horizN;
            float param_111 = wallFloorZ;
            int2 param_112 = vSize;
            int param_113 = vHalfH;
            float param_114 = vTopMarginHalf;
            int2 param_115 = vSliceMax;
            float2 param_116 = lotSz;
            _16532 = voxelWallAO(param_109, param_110, param_111, param_112, param_113, param_114, param_115, param_116) * (1.0f - (0.7200000286102294921875f * cornerOcc));
        }
        else
        {
            _16532 = 0.0f;
        }
        float staticWallOcc = _16532;
        float _16560;
        if (worldSpaceAO)
        {
            float3 param_117 = hereWall;
            float2 param_118 = horizN;
            _16560 = simWallProximityAO(param_117, param_118) * (1.0f - (0.64999997615814208984375f * cornerOcc));
        }
        else
        {
            _16560 = 0.0f;
        }
        float simWallOcc = _16560;
        float combinedWallOcc = max(staticWallOcc, simWallOcc);
        float vWallOcc = staticWallOcc + ((combinedWallOcc - staticWallOcc) * 0.5f);
        float vWallAO = 1.0f - ((0.439999997615814208984375f * aoStr) * vWallOcc);
        occlusion = lerp(occlusion, 1.0f, (0.7200000286102294921875f * isVertical) * cornerOcc);
        occlusion = max(((occlusion * baseAO) * cornerAO) * vWallAO, 0.2199999988079071044921875f);
    }
    float isObjectSprite = (((float(centre.w < 0.25f) * (1.0f - onFlatFloor)) * (1.0f - isVertical)) * (1.0f - roofCalm)) * (1.0f - onDynamicSim);
    bool _16628 = ((!onSnow) && (isObjectSprite > 0.00999999977648258209228515625f)) && worldSpaceAO;
    bool _16634;
    if (_16628)
    {
        _16634 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _16634 = _16628;
    }
    if (_16634)
    {
        float aoParam = clamp(ambient_params.y, 0.0f, 1.0f);
        uint _16645_dummy_parameter;
        float _16648;
        if (int2(spvTextureSize(objectAoMap, uint(0), _16645_dummy_parameter)).x > 1)
        {
            _16648 = (1.0f - objectAoMap.Load(int3(int2(gl_FragCoord.xy), 0)).x) * isObjectSprite;
        }
        else
        {
            _16648 = 0.0f;
        }
        float creviceOcc = _16648;
        float2 fineScene = (pixel - ambient_view.xy) / max(scale, 0.25f).xx;
        float2 param_119 = fineScene;
        float param_120 = pSmooth.z / 27.7128124237060546875f;
        bool param_121 = false;
        float2 param_122 = ambient_frame.xy;
        float3 hereObj = lotPoint(param_119, param_120, param_121, param_122);
        float2 param_123 = hereObj.xy;
        float param_124 = hereObj.z;
        float hereObjRelZ = hereObj.z - terrainBaseAt(param_123, param_124);
        float zProp = max(0.0f, hereObjRelZ);
        float propNorm = zProp / 2.9500000476837158203125f;
        float propGrad = lerp(0.939999997615814208984375f, 1.019999980926513671875f, propNorm / (0.550000011920928955078125f + propNorm));
        vertSkyLift *= lerp(1.0f, propGrad, aoParam * isObjectSprite);
        float storySpriteZ = max(0.0f, hereObjRelZ - (floor(max(0.0f, hereObjRelZ + 0.0500000007450580596923828125f) / 2.9500000476837158203125f) * 2.9500000476837158203125f));
        int spriteRow = clamp(int(floor((hereObjRelZ + 0.1500000059604644775390625f) / 2.9500000476837158203125f)), 0, storiesCount - 1);
        float worldSpriteOcc = 0.0f;
        if (storySpriteZ < 0.2800000011920928955078125f)
        {
            float selfBase = 0.60000002384185791015625f;
            bool _16748;
            if (hasVoxels)
            {
                _16748 = all(bool2(hereObj.xy.x >= 0.0f.xx.x, hereObj.xy.y >= 0.0f.xx.y));
            }
            else
            {
                _16748 = hasVoxels;
            }
            bool _16756;
            if (_16748)
            {
                _16756 = all(bool2(hereObj.xy.x < lotSz.x, hereObj.xy.y < lotSz.y));
            }
            else
            {
                _16756 = _16748;
            }
            if (_16756)
            {
                float2 param_125 = hereObj.xy;
                int param_126 = spriteRow;
                int2 param_127 = vSize;
                float3 selfGround = sampleBakedGroundAO(param_125, param_126, param_127);
                selfBase = clamp((0.23999999463558197021484375f + (selfGround.x * 0.579999983310699462890625f)) + (selfGround.y * 0.36000001430511474609375f), 0.0f, 1.0f);
            }
            float rootFade = 1.0f - smoothstep(0.0199999995529651641845703125f, 0.2599999904632568359375f, storySpriteZ);
            worldSpriteOcc += ((0.25f * selfBase) * rootFade);
        }
        float3 param_128 = hereObj;
        int param_129 = spriteRow;
        float param_130 = storySpriteZ;
        float wallCrevice = spriteWallProximityAO(param_128, param_129, param_130) * (1.0f - smoothstep(2.599999904632568359375f, 2.9500000476837158203125f, storySpriteZ));
        worldSpriteOcc += (0.25f * wallCrevice);
        worldSpriteOcc = clamp(worldSpriteOcc, 0.0f, 0.439999997615814208984375f) * isObjectSprite;
        float combinedObjOcc = 1.0f - ((1.0f - creviceOcc) * (1.0f - (worldSpriteOcc * (1.0f - (0.449999988079071044921875f * creviceOcc)))));
        occlusion = max(occlusion * (1.0f - (aoParam * combinedObjOcc)), 0.2199999988079071044921875f);
    }
    float lit = 1.0f;
    float litColumn = 1.0f;
    float litShell = 1.0f;
    float window = 0.0f;
    bool _16831 = ambient_sunLot.w > 0.0f;
    bool _16837;
    if (_16831)
    {
        _16837 = ambient_params.z > 0.001000000047497451305389404296875f;
    }
    else
    {
        _16837 = _16831;
    }
    bool _16846;
    if (_16837)
    {
        uint _16843_dummy_parameter;
        _16846 = int2(spvTextureSize(sunShadowMap, uint(0), _16843_dummy_parameter)).x > 1;
    }
    else
    {
        _16846 = _16837;
    }
    if (_16846)
    {
        float4 sunTap = sunShadowMap.Load(int3(int2(gl_FragCoord.xy), 0));
        lit = sunTap.x;
        window = sunTap.y;
        litColumn = sunTap.z;
        litShell = sunTap.w;
    }
    float boltLit = lit;
    if (ambient_tone.z > 0.5f)
    {
        litColumn = 1.0f;
        lit = 1.0f;
    }
    float shadowStr = clamp(((ambient_params.z * lerp(1.0f, 0.680000007152557373046875f, inside)) * (1.0f + ((0.2800000011920928955078125f * isVertical) * (1.0f - (0.550000011920928955078125f * inside))))) * lerp(1.0f, 0.7200000286102294921875f, roofCalm), 0.0f, 0.85000002384185791015625f);
    float shadow = lerp(1.0f, lit, shadowStr);
    float3 lampLight = 0.0f.xxx;
    float3 fireLight = 0.0f.xxx;
    float3 roomGlow = 0.0f.xxx;
    float maxNearBulb = 0.0f;
    int lampCount = int(ambient_lamp.x);
    float reach = ambient_lamp.y;
    bool sides = ambient_sunLot.w > 0.0f;
    float tFire = ambient_weather.z;
    float3 pLamp = float3(p.xy, ((here.x + here.y) + (0.800000011920928955078125f * here.z)) * 27.7128124237060546875f);
    float3 spriteLampNormal = normalize(lerp(nSurf, float3(0.0f, 0.0f, 1.0f), max(lerp(0.36000001430511474609375f, 0.85000002384185791015625f, onDynamicSim), 0.7799999713897705078125f * isObjectSprite).xxx));
    float3 _16942;
    if (centre.w > 0.25f)
    {
        _16942 = nSurf;
    }
    else
    {
        _16942 = normalize(lerp(spriteLampNormal, nSurf, onLevel2Floor.xxx));
    }
    float3 lampNormal = _16942;
    float fireGainEst = ambient_lamp.z * lerp(2.349999904632568359375f, 1.14999997615814208984375f, smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, ambient_lamp.z));
    bool _16964 = lampCount > 0;
    bool _16977;
    if (_16964)
    {
        bool _16969 = ambient_lamp.z > 0.001000000047497451305389404296875f;
        bool _16976;
        if (!_16969)
        {
            _16976 = ambient_extent.z > 5.5f;
        }
        else
        {
            _16976 = _16969;
        }
        _16977 = _16976;
    }
    else
    {
        _16977 = _16964;
    }
    if (_16977)
    {
        float _17071;
        float _17127;
        float _17168;
        for (int index = 0; index < 64; index++)
        {
            if (index >= lampCount)
            {
                break;
            }
            float4 lamp = ambient_lamps[index];
            bool isFire = lamp.w < 0.0f;
            float strength = abs(lamp.w);
            float3 toLamp = float3(lamp.xy, lamp.z * 27.7128124237060546875f) - pLamp;
            float _distance_1 = length(toLamp);
            float flicker01 = 0.5f;
            float flicker = 1.0f;
            if (isFire)
            {
                float phase = dot(lamp.xy, float2(0.037000000476837158203125f, 0.0529999993741512298583984375f));
                float wave = ((0.5f * sin((tFire * 5.69999980926513671875f) + phase)) + (0.319999992847442626953125f * sin(((tFire * 11.30000019073486328125f) + (phase * 1.7000000476837158203125f)) + 1.10000002384185791015625f))) + (0.180000007152557373046875f * sin(((tFire * 19.1000003814697265625f) + (phase * 2.2999999523162841796875f)) + 2.400000095367431640625f));
                flicker01 = clamp(0.5f + (0.5f * wave), 0.0f, 1.0f);
                flicker = 0.839999973773956298828125f + (0.300000011920928955078125f * flicker01);
            }
            if (isFire)
            {
                _17071 = reach * (1.41999995708465576171875f + (0.07999999821186065673828125f * flicker01));
            }
            else
            {
                _17071 = reach * 1.35000002384185791015625f;
            }
            float lampReach = _17071;
            if (_distance_1 >= lampReach)
            {
                continue;
            }
            float3 direction_2 = toLamp / max(_distance_1, 9.9999997473787516355514526367188e-05f).xxx;
            float normD = clamp(_distance_1 / max(lampReach, 9.9999997473787516355514526367188e-05f), 0.0f, 1.0f);
            float win = clamp(1.0f - (normD * normD), 0.0f, 1.0f);
            float falloff_1 = (1.12000000476837158203125f * (win * win)) / (1.0f + ((11.0f * normD) * normD));
            float nearBulb = 1.0f - smoothstep(14.0f, 34.0f, _distance_1);
            if (isFire)
            {
                _17127 = clamp((dot(lampNormal, direction_2) * 0.64999997615814208984375f) + 0.3499999940395355224609375f, 0.0f, 1.0f);
            }
            else
            {
                _17127 = clamp((dot(lampNormal, direction_2) * 0.7200000286102294921875f) + 0.2800000011920928955078125f, 0.0f, 1.0f);
            }
            float facing = _17127;
            facing = lerp(facing, 1.0f, nearBulb);
            float rawContrib = ((strength * flicker) * falloff_1) * facing;
            if (rawContrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            bool _17163 = ambient_extent.z < 0.5f;
            bool _17179;
            if (_17163)
            {
                if (isFire)
                {
                    _17168 = fireGainEst;
                }
                else
                {
                    _17168 = ambient_lamp.z;
                }
                _17179 = (rawContrib * _17168) < 0.0005000000237487256526947021484375f;
            }
            else
            {
                _17179 = _17163;
            }
            if (_17179)
            {
                continue;
            }
            float3 lampLot = 0.0f.xxx;
            float sameSide = 1.0f;
            if (sides)
            {
                float2 param_131 = lamp.xy;
                float param_132 = lamp.z;
                bool param_133 = false;
                float2 param_134 = ambient_frame.xy;
                lampLot = lotPoint(param_131, param_132, param_133, param_134);
                float3 param_135 = lampLot;
                bool _17203 = indoors(param_135) > 0.25f;
                bool _17223;
                if (_17203)
                {
                    bool _17207 = roofCalm > 0.20000000298023223876953125f;
                    bool _17222;
                    if (!_17207)
                    {
                        bool _17212 = inside < 0.25f;
                        bool _17221;
                        if (_17212)
                        {
                            _17221 = hereSurf.z > (lampLot.z + 1.0f);
                        }
                        else
                        {
                            _17221 = _17212;
                        }
                        _17222 = _17221;
                    }
                    else
                    {
                        _17222 = _17207;
                    }
                    _17223 = _17222;
                }
                else
                {
                    _17223 = _17203;
                }
                if (_17223)
                {
                    continue;
                }
                float3 param_136 = hereSurf;
                float3 param_137 = lampLot;
                float param_138 = onFlatFloor;
                sameSide = lampFloorVis(param_136, param_137, param_138);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
                float3 param_139 = hereSurf;
                float3 param_140 = lampLot;
                float param_141 = onFlatFloor;
                float2 param_142 = horizN;
                sameSide *= lampWallVis(param_139, param_140, param_141, param_142);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
            }
            bool3 _17258 = isFire.xxx;
            roomGlow += (float3(_17258.x ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).x : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).x, _17258.y ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).y : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).y, _17258.z ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).z : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).z) * ((((strength * win) * win) * sameSide) * smoothstep(0.00120000005699694156646728515625f, 0.008000000379979610443115234375f, rawContrib * sameSide)));
            float contrib = rawContrib * sameSide;
            if (contrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            falloff_1 *= smoothstep(0.00120000005699694156646728515625f, 0.0035000001080334186553955078125f, contrib);
            maxNearBulb = max(maxNearBulb, nearBulb * clamp((strength * falloff_1) * sameSide, 0.0f, 1.0f));
            float open = 1.0f;
            if (sides)
            {
                float3 param_143 = hereSurf;
                float3 param_144 = lampLot;
                float param_145 = onFlatFloor;
                float param_146 = isVertical;
                float param_147 = nUp;
                float2 param_148 = lerp(horizN, 0.0f.xx, onDynamicSim.xx);
                bool param_149 = isFire;
                float param_150 = onDynamicSim;
                open = lampMarch(param_143, param_144, param_145, param_146, param_147, param_148, param_149, param_150);
            }
            else
            {
                for (int i_2 = 1; i_2 < 16; i_2++)
                {
                    float t_2 = ((float(i_2) - 0.5f) / 16.0f) * _distance_1;
                    bool _17346;
                    if (isFire)
                    {
                        _17346 = (_distance_1 - t_2) < 22.0f;
                    }
                    else
                    {
                        _17346 = isFire;
                    }
                    if (_17346)
                    {
                        continue;
                    }
                    float3 q_1 = pLamp + (direction_2 * t_2);
                    float2 samplePixel_2 = ambient_view.xy + (q_1.xy * scale);
                    bool _17367 = any(bool2(samplePixel_2.x < 0.0f.xx.x, samplePixel_2.y < 0.0f.xx.y));
                    bool _17376;
                    if (!_17367)
                    {
                        _17376 = samplePixel_2.x >= ambient_extent.x;
                    }
                    else
                    {
                        _17376 = _17367;
                    }
                    bool _17385;
                    if (!_17376)
                    {
                        _17385 = samplePixel_2.y >= ambient_extent.y;
                    }
                    else
                    {
                        _17385 = _17376;
                    }
                    if (_17385)
                    {
                        break;
                    }
                    float2 param_151 = samplePixel_2;
                    float4 samplePos_1 = positionAt(param_151);
                    float sampleZ = samplePos_1.z;
                    bool _17398 = samplePos_1.w > 0.25f;
                    bool _17404;
                    if (_17398)
                    {
                        _17404 = samplePos_1.w < 0.75f;
                    }
                    else
                    {
                        _17404 = _17398;
                    }
                    if (_17404)
                    {
                        float2 param_152 = samplePos_1.xy;
                        float param_153 = samplePos_1.z / 27.7128124237060546875f;
                        bool param_154 = true;
                        float2 param_155 = ambient_frame.xy;
                        float3 sampleLot = lotPoint(param_152, param_153, param_154, param_155);
                        sampleZ = ((sampleLot.x + sampleLot.y) + (0.800000011920928955078125f * sampleLot.z)) * 27.7128124237060546875f;
                    }
                    float h = sampleZ - q_1.z;
                    if (h > 2.0f)
                    {
                        float thickFade = 1.0f - smoothstep(0.64999997615814208984375f * thickness, thickness, h);
                        open = min(open, 1.0f - (thickFade * clamp((h - 2.0f) / ((0.100000001490116119384765625f * t_2) + 3.0f), 0.0f, 1.0f)));
                    }
                }
            }
            if (isFire)
            {
                float3 fireTint = lerp(float3(1.0f, 0.23999999463558197021484375f, 0.02999999932944774627685546875f), float3(1.0f, 0.4199999868869781494140625f, 0.07999999821186065673828125f), flicker01.xxx);
                fireLight += (fireTint * (((((strength * flicker) * falloff_1) * facing) * open) * sameSide));
            }
            else
            {
                float3 coreLampCol = lerp(float3(1.08000004291534423828125f, 0.980000019073486328125f, 0.86000001430511474609375f), float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f), smoothstep(0.07999999821186065673828125f, 0.64999997615814208984375f, normD).xxx);
                lampLight += (coreLampCol * ((((strength * falloff_1) * facing) * open) * sameSide));
            }
        }
    }
    float nightFactor = clamp(ambient_weather.w, 0.0f, 1.0f);
    float lowSun = 1.0f - smoothstep(0.119999997317790985107421875f, 0.519999980926513671875f, ambient_sunLot.z);
    float _17522;
    if (ambient_tone.w >= 0.0f)
    {
        _17522 = clamp(ambient_tone.w, 0.0f, 1.0f);
    }
    else
    {
        _17522 = 0.5f + (0.449999988079071044921875f * lowSun);
    }
    float dayProgress = _17522;
    float param_156 = dayProgress;
    float3 param_157;
    float3 param_158;
    float3 param_159;
    dayPalette(param_156, param_157, param_158, param_159);
    float3 warmSun = param_157;
    float3 coolShade = param_158;
    float3 dayWindowColor = param_159;
    float3 moonWindowColor = float3(0.680000007152557373046875f, 0.819999992847442626953125f, 1.17999994754791259765625f);
    float3 windowColor = lerp(dayWindowColor, moonWindowColor, smoothstep(0.550000011920928955078125f, 0.89999997615814208984375f, nightFactor).xxx);
    float fireBoost = lerp(2.349999904632568359375f, 1.14999997615814208984375f, smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, ambient_lamp.z));
    float3 lamps = lampLight * ambient_lamp.z;
    float3 fires = fireLight * (ambient_lamp.z * fireBoost);
    float firePeak = max(fires.x, max(fires.y, fires.z));
    if (firePeak > 1.35000002384185791015625f)
    {
        float compressed = 1.35000002384185791015625f + ((firePeak - 1.35000002384185791015625f) / (1.0f + ((firePeak - 1.35000002384185791015625f) * 1.60000002384185791015625f)));
        fires *= (compressed / firePeak);
    }
    roomGlow *= (((ambient_lamp.z * 0.20000000298023223876953125f) * inside) / (1.0f + (0.60000002384185791015625f * max(0.0f, roomGlow.x - 1.0f))));
    float3 totalLamps = (lamps + fires) + roomGlow;
    float outdoor = 1.0f - inside;
    float sunWeight = lerp(1.0f, 0.699999988079071044921875f, inside);
    float3 sunViewDir = normalize(ambient_light.xyz + float3(0.0f, 0.0f, 9.9999997473787516355514526367188e-05f));
    float keyWrap = dot(normal, sunViewDir);
    float _17639;
    if (runScreenGTAO || hasObjectGTAO)
    {
        _17639 = lerp(1.0f, smoothstep(-0.4199999868869781494140625f, 0.519999980926513671875f, dot(bentNormal, sunViewDir)), 0.4199999868869781494140625f * isObjectSprite);
    }
    else
    {
        _17639 = 1.0f;
    }
    float bentSunOcc = _17639;
    float shadowActive = clamp(ambient_params.z * 1.7999999523162841796875f, 0.0f, 1.0f) * (1.0f - (0.800000011920928955078125f * nightFactor));
    float dirShade = 1.0f + ((((((((keyWrap * 0.20000000298023223876953125f) - 0.039999999105930328369140625f) * lerp(1.0f, 0.550000011920928955078125f, inside)) * lit) * shadowActive) * (1.0f - (0.449999988079071044921875f * onFlatFloor))) * (1.0f - onDynamicSim)) * (1.0f - (0.87999999523162841796875f * isObjectSprite)));
    dirShade *= lerp(1.0f, bentSunOcc, shadowActive * lit);
    float deBakeWeight = smoothstep(0.0199999995529651641845703125f, 0.100000001490116119384765625f, ambient_params.z) * (1.0f - (0.85000002384185791015625f * nightFactor));
    float wallDeBake = exp((((-0.4199999868869781494140625f) * clamp(nSurf.x, -0.699999988079071044921875f, 0.699999988079071044921875f)) * isVertical) * deBakeWeight);
    dirShade *= wallDeBake;
    float sunBloom = 1.0f + ((((0.119999997317790985107421875f * (1.0f - nightFactor)) * lit) * sunWeight) * shadowActive);
    float bentUp = clamp((dot(lerp(bentNormal, float3(0.0f, -0.866025388240814208984375f, 0.5f), (0.5f * isObjectSprite).xxx), float3(0.0f, -0.866025388240814208984375f, 0.5f)) * 0.5f) + 0.5f, 0.0f, 1.0f);
    float3 skyFill = float3(0.839999973773956298828125f, 0.930000007152557373046875f, 1.13999998569488525390625f);
    float3 groundBounce = float3(1.12000000476837158203125f, 1.0299999713897705078125f, 0.86000001430511474609375f);
    float3 hemiGI = lerp(groundBounce, skyFill, bentUp.xxx);
    hemiGI /= dot(hemiGI, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)).xxx;
    float giStrength = (((((1.0f - nightFactor) * (1.0f - (lit * 0.550000011920928955078125f))) * lerp(0.319999992847442626953125f, 0.1599999964237213134765625f, inside)) * (1.0f - (0.64999997615814208984375f * onFlatFloor))) * (1.0f - (0.75f * isVertical))) * (1.0f - (0.699999988079071044921875f * isObjectSprite));
    float3 bounceAlbedo = 0.2800000011920928955078125f.xxx;
    bool hasSceneAlbedo = false;
    bool _17780 = !onSnow;
    bool _17789;
    if (_17780)
    {
        uint _17786_dummy_parameter;
        _17789 = int2(spvTextureSize(sceneColorMap, uint(0), _17786_dummy_parameter)).x > 1;
    }
    else
    {
        _17789 = _17780;
    }
    if (_17789)
    {
        float4 baseCol = sceneColorMap.Load(int3(fullPx, 0));
        if (baseCol.w > 0.0199999995529651641845703125f)
        {
            float3 rawAlb = clamp(baseCol.xyz, 0.02999999932944774627685546875f.xxx, 0.87999999523162841796875f.xxx);
            float rawLum = max(dot(rawAlb, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)), 9.9999997473787516355514526367188e-05f);
            bounceAlbedo = clamp(rawAlb * (lerp(0.3400000035762786865234375f, rawLum, 0.4600000083446502685546875f) / rawLum), 0.0500000007450580596923828125f.xxx, 0.7599999904632568359375f.xxx);
            hasSceneAlbedo = true;
        }
    }
    float3 _17830;
    if (((!onSnow) && hasSceneAlbedo) && (occlusion < 0.999000012874603271484375f))
    {
        float param_160 = occlusion;
        float3 param_161 = bounceAlbedo;
        _17830 = lerp(occlusion.xxx, multiBounceAO(param_160, param_161), lerp(0.63999998569488525390625f, 0.2599999904632568359375f, isObjectSprite).xxx);
    }
    else
    {
        _17830 = occlusion.xxx;
    }
    float3 mbOcc = _17830;
    bool _17853 = (!onSnow) && worldSpaceAO;
    bool _17859;
    if (_17853)
    {
        _17859 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17859 = _17853;
    }
    float3 _17860;
    if (_17859)
    {
        float3 param_162 = hereSurf;
        float2 param_163 = horizN;
        float2 param_164 = nLot.xy;
        float param_165 = isVertical;
        float param_166 = onFlatFloor;
        float param_167 = onDynamicSim;
        int param_168 = storiesCount;
        _17860 = gatherRoomBounceGI(param_162, param_163, param_164, param_165, param_166, param_167, param_168);
    }
    else
    {
        _17860 = 0.0f.xxx;
    }
    float3 roomBounceGI = _17860;
    float bounceShadeMask = (1.0f - ((0.680000007152557373046875f * lit) * clamp(shadowStr * 1.60000002384185791015625f, 0.0f, 1.0f))) * lerp(0.2199999988079071044921875f, 1.0f, inside);
    float3 giTerm = (roomBounceGI * ((0.300000011920928955078125f * clamp(ambient_params.y, 0.0f, 1.2000000476837158203125f)) * bounceShadeMask)) * lerp(1.0f.xxx, mbOcc, 0.449999988079071044921875f.xxx);
    float effVertGrad = lerp(lerp(vertSkyLift, lerp(vertSkyLift, 1.0299999713897705078125f, 0.2199999988079071044921875f), lit * shadowActive), 1.0f, 0.64999997615814208984375f * maxNearBulb);
    float3 envBase = lerp(1.0f.xxx, hemiGI, giStrength.xxx) * (((dirShade * effVertGrad) * sunBloom) * ambient_lamp.w);
    float3 skyTerm = envBase * (1.0f - shadowStr);
    float3 sunTerm = envBase * (shadowStr * lit);
    float3 windowTerm = windowColor * ((0.2199999988079071044921875f * ambient_contact.z) * window);
    float3 ambOcc = lerp(mbOcc * contact, 1.0f.xxx, maxNearBulb.xxx);
    float roomFill = 0.85000002384185791015625f * inside;
    float sunOccCouple = max(max(lerp(0.07999999821186065673828125f, 0.37999999523162841796875f, isVertical), 0.680000007152557373046875f * isObjectSprite), roomFill);
    float3 sunMicroOcc = lerp(lerp(1.0f.xxx, mbOcc, sunOccCouple.xxx) * lerp(1.0f, contact, max(0.2599999904632568359375f, roomFill)), 1.0f.xxx, maxNearBulb.xxx);
    float3 lampOcc = lerp(lerp(1.0f.xxx, mbOcc, 0.519999980926513671875f.xxx) * lerp(1.0f, contact, 0.579999983310699462890625f), 1.0f.xxx, maxNearBulb.xxx);
    float3 light = ((((ambOcc * skyTerm) + (sunMicroOcc * sunTerm)) + windowTerm) + (lampOcc * totalLamps)) + giTerm;
    float daylight = 1.0f - nightFactor;
    float3 sunTint = lerp(coolShade, warmSun, lit.xxx);
    sunTint /= dot(sunTint, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)).xxx;
    float fireShare = dot(fires, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / ((ambient_lamp.w + dot(fires, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f))) + 9.9999997473787516355514526367188e-05f);
    float3 tint = lerp(1.0f.xxx, sunTint, (((clamp(ambient_tone.x, 0.0f, 1.35000002384185791015625f) * daylight) * lerp(1.0f, 0.64999997615814208984375f, inside)) * (1.0f - (0.85000002384185791015625f * fireShare))).xxx);
    float _18050;
    if (dayProgress < 0.5f)
    {
        _18050 = smoothstep(0.550000011920928955078125f, 0.800000011920928955078125f, nightFactor) * (1.0f - smoothstep(0.85000002384185791015625f, 0.980000019073486328125f, nightFactor));
    }
    else
    {
        _18050 = smoothstep(0.2800000011920928955078125f, 0.579999983310699462890625f, nightFactor) * (1.0f - smoothstep(0.7200000286102294921875f, 0.959999978542327880859375f, nightFactor));
    }
    float twilight = _18050;
    float3 blueHour = float3(0.863165557384490966796875f, 0.99945485591888427734375f, 1.40832269191741943359375f);
    float lampShare = dot(totalLamps, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / ((ambient_lamp.w + dot(totalLamps, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f))) + 9.9999997473787516355514526367188e-05f);
    tint = lerp(tint, blueHour, ((((twilight * lerp(1.0f, 0.3499999940395355224609375f, inside)) * ambient_tone.x) * 0.699999988079071044921875f) * (1.0f - lampShare)).xxx);
    float3 moonLit = float3(0.63999998569488525390625f, 0.819999992847442626953125f, 1.37999999523162841796875f);
    float3 moonShade = float3(0.540000021457672119140625f, 0.7200000286102294921875f, 1.440000057220458984375f);
    float3 moon = lerp(moonShade, moonLit, lit.xxx);
    tint = lerp(tint, moon, (((nightFactor * lerp(1.0f, 0.4199999868869781494140625f, inside)) * 0.87999999523162841796875f) * (1.0f - lampShare)).xxx);
    light *= tint;
    bool _18125 = nightFactor > 0.0500000007450580596923828125f;
    bool _18131;
    if (_18125)
    {
        _18131 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _18131 = _18125;
    }
    bool _18137;
    if (_18131)
    {
        _18137 = centre.w > 0.25f;
    }
    else
    {
        _18137 = _18131;
    }
    if (_18137)
    {
        float3 param_169 = here;
        float param_170 = onGround;
        float2 spill = windowSpillInfo(param_169, param_170);
        float3 spillColor = lerp(float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f), float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f), spill.y.xxx);
        light += (spillColor * (((occlusion * 0.699999988079071044921875f) * nightFactor) * spill.x));
    }
    float flashLight = 0.75f * lerp(0.550000011920928955078125f, 1.0f, outdoor);
    if (ambient_tone.z > 0.5f)
    {
        float boltFacing = 0.449999988079071044921875f + (0.75f * clamp(dot(lerp(nLot, float3(0.0f, 0.0f, 1.0f), onFlatFloor.xxx), ambient_sunLot.xyz), 0.0f, 1.0f));
        flashLight = (0.2599999904632568359375f * lerp(0.449999988079071044921875f, 1.0f, outdoor)) + ((1.2000000476837158203125f * boltLit) * lerp(boltFacing, 0.85000002384185791015625f, max(0.60000002384185791015625f * isObjectSprite, onDynamicSim)));
    }
    light += ((float3(0.85000002384185791015625f, 0.949999988079071044921875f, 1.25f) * occlusion) * (ambient_tone.y * flashLight));
    float _18210;
    if (ambient_skyExtra.x > 0.5f)
    {
        _18210 = 0.0f;
    }
    else
    {
        _18210 = ambient_weather.y * outdoor;
    }
    float rawWet = _18210;
    float3 param_171 = here;
    float wet = rawWet * architecturalExposure(param_171);
    float standing = 0.0f;
    if (rawWet > 0.0f)
    {
        bool _18233 = centre.w < 0.25f;
        bool _18239;
        if (_18233)
        {
            _18239 = ambient_sunLot.w > 0.0f;
        }
        else
        {
            _18239 = _18233;
        }
        bool _18251;
        if (_18239)
        {
            float2 param_172 = pixel;
            float3 param_173 = p;
            float3 param_174 = here;
            float3 param_175 = nSurf;
            _18251 = isRainRoofPixel(param_172, param_173, param_174, param_175);
        }
        else
        {
            _18251 = _18239;
        }
        bool onRoof = _18251;
        if (onRoof)
        {
            float3 param_176 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
            float roofWet = rawWet * architecturalExposure(param_176);
            float2 param_177 = here.xy;
            float2 source = lotSource(param_177);
            float2 a = mul(source, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
            float2 b = mul(source, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
            float2 param_178 = (a / 1.89999997615814208984375f.xx) + 5.30000019073486328125f.xx;
            float2 param_179 = (b / 0.85000002384185791015625f.xx) + 19.700000762939453125f.xx;
            float2 param_180 = float2((source.x * 2.599999904632568359375f) + (here.z * 0.4000000059604644775390625f), (source.y * 2.599999904632568359375f) - (here.z * 0.4000000059604644775390625f));
            float roofField = ((0.550000011920928955078125f * smoothNoise(param_178)) + (0.300000011920928955078125f * smoothNoise(param_179))) + (0.1500000059604644775390625f * smoothNoise(param_180));
            float spread = smoothstep(0.07999999821186065673828125f, 0.819999992847442626953125f, roofWet);
            float roofPatch = smoothstep(lerp(0.62000000476837158203125f, 0.07999999821186065673828125f, spread), lerp(0.800000011920928955078125f, 0.3400000035762786865234375f, spread), roofField) * smoothstep(0.0500000007450580596923828125f, 0.2599999904632568359375f, roofWet);
            float roofFull = smoothstep(0.449999988079071044921875f, 0.87999999523162841796875f, roofWet);
            float roofSoak = max(roofPatch, roofFull * (0.800000011920928955078125f + (0.20000000298023223876953125f * smoothstep(0.20000000298023223876953125f, 0.800000011920928955078125f, roofField))));
            float3 roofTint = lerp(float3(0.62000000476837158203125f, 0.64999997615814208984375f, 0.699999988079071044921875f), float3(0.5f, 0.540000021457672119140625f, 0.60000002384185791015625f), ((roofFull * 0.64999997615814208984375f) + (smoothstep(0.449999988079071044921875f, 0.85000002384185791015625f, roofField) * 0.3499999940395355224609375f)).xxx);
            light *= lerp(1.0f.xxx, roofTint, roofSoak.xxx);
            standing = clamp(roofSoak * lerp(0.3499999940395355224609375f, 0.7200000286102294921875f, smoothstep(0.3499999940395355224609375f, 0.800000011920928955078125f, roofField)), 0.0f, 0.7799999713897705078125f);
            if ((ambient_weather.x <= 0.0f) || (roofSoak <= 0.20000000298023223876953125f))
            {
                light *= (1.0f + (((0.0599999986588954925537109375f * roofSoak) * (1.0f - smoothstep(0.20000000298023223876953125f, 0.60000002384185791015625f, ambient_weather.w))) * (1.0f - clamp(ambient_clouds.x, 0.0f, 1.0f))));
            }
        }
        else
        {
            if (wet > 0.0f)
            {
                light *= lerp(1.0f.xxx, float3(0.819999992847442626953125f, 0.839999973773956298828125f, 0.87000000476837158203125f), (wet * lerp(0.449999988079071044921875f, 0.64999997615814208984375f, onGround)).xxx);
                if ((centre.w > 0.25f) && (onGround > 0.5f))
                {
                    float2 param_181 = here.xy;
                    float2 source_1 = lotSource(param_181);
                    float2 a_1 = mul(source_1, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
                    float2 b_1 = mul(source_1, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
                    float2 c = mul(source_1, float2x2(float2(-0.60000002384185791015625f, 0.800000011920928955078125f), float2(-0.800000011920928955078125f, -0.60000002384185791015625f)));
                    float2 param_182 = a_1 / 2.400000095367431640625f.xx;
                    float2 param_183 = (b_1 / 1.14999997615814208984375f.xx) + 13.0f.xx;
                    float2 param_184 = (c / 0.550000011920928955078125f.xx) + 29.0f.xx;
                    float field = ((0.519999980926513671875f * smoothNoise(param_182)) + (0.3300000131130218505859375f * smoothNoise(param_183))) + (0.1500000059604644775390625f * smoothNoise(param_184));
                    float spread_1 = smoothstep(0.119999997317790985107421875f, 0.920000016689300537109375f, wet);
                    float level = lerp(0.680000007152557373046875f, 0.100000001490116119384765625f, spread_1);
                    float edge = lerp(0.1599999964237213134765625f, 0.23999999463558197021484375f, spread_1);
                    float patchWet = smoothstep(level, level + edge, field) * smoothstep(0.07999999821186065673828125f, 0.300000011920928955078125f, wet);
                    float fullSheet = smoothstep(0.680000007152557373046875f, 0.949999988079071044921875f, wet);
                    float soaked = max(patchWet, fullSheet * (0.7200000286102294921875f + (0.2800000011920928955078125f * smoothstep(0.25f, 0.7799999713897705078125f, field))));
                    float poolLevel = lerp(0.7200000286102294921875f, 0.4199999868869781494140625f, spread_1);
                    float pool = smoothstep(poolLevel, poolLevel + 0.1599999964237213134765625f, field) * smoothstep(0.2199999988079071044921875f, 0.550000011920928955078125f, wet);
                    float3 soakTint = lerp(float3(0.7200000286102294921875f, 0.7400000095367431640625f, 0.7799999713897705078125f), float3(0.62000000476837158203125f, 0.660000026226043701171875f, 0.730000019073486328125f), (pool * 0.75f).xxx);
                    light *= lerp(1.0f.xxx, soakTint, soaked.xxx);
                    standing = clamp((pool * 0.7200000286102294921875f) + (soaked * 0.4799999892711639404296875f), 0.0f, 0.920000016689300537109375f);
                    if (ambient_weather.x <= 0.0f)
                    {
                        light *= (1.0f + (((0.039999999105930328369140625f * soaked) * (1.0f - smoothstep(0.20000000298023223876953125f, 0.60000002384185791015625f, ambient_weather.w))) * (1.0f - clamp(ambient_clouds.x, 0.0f, 1.0f))));
                    }
                }
            }
        }
    }
    float mode = ambient_extent.z;
    if (mode > 16.5f)
    {
        float4 built_1 = builtSurfaceMap.Load(int3(int2(pixel), 0));
        float4 _18562;
        if (built_1.w > 0.100000001490116119384765625f)
        {
            _18562 = float4(built_1.xyz, 1.0f);
        }
        else
        {
            _18562 = float4(0.119999997317790985107421875f, 0.119999997317790985107421875f, 0.119999997317790985107421875f, 1.0f);
        }
        color = _18562;
        return;
    }
    if (mode > 14.5f)
    {
        float3 param_185 = hereSurf;
        float2 param_186 = horizN;
        float2 param_187 = nLot.xy;
        float param_188 = isVertical;
        float param_189 = onFlatFloor;
        float param_190 = onDynamicSim;
        int param_191 = storiesCount;
        float3 dbgGI = gatherRoomBounceGI(param_185, param_186, param_187, param_188, param_189, param_190, param_191);
        color = float4(clamp((dbgGI * 1.7999999523162841796875f) + ((mbOcc - occlusion.xxx) * 1.39999997615814208984375f), 0.0f.xxx, 1.0f.xxx), 1.0f);
        return;
    }
    if (mode > 13.5f)
    {
        uint _18621_dummy_parameter;
        int2 oSize = int2(spvTextureSize(voxelMap, uint(0), _18621_dummy_parameter));
        float2 lotSz_1 = max(ambient_drift.zw, 1.0f.xx);
        float gDepth = groundMap.Sample(_groundMap_sampler, pixel / ambient_extent.xy).x;
        float3 _18639;
        if (gDepth < 0.99989998340606689453125f)
        {
            float2 param_192 = p.xy;
            float param_193 = (0.62000000476837158203125f - gDepth) / 0.0030000000260770320892333984375f;
            bool param_194 = true;
            float2 param_195 = ambient_frame.xy;
            _18639 = lotPoint(param_192, param_193, param_194, param_195);
        }
        else
        {
            _18639 = here;
        }
        float3 rayBase = _18639;
        bool _18662 = frac(rayBase.x) < 0.039999999105930328369140625f;
        bool _18670;
        if (!_18662)
        {
            _18670 = frac(rayBase.y) < 0.039999999105930328369140625f;
        }
        else
        {
            _18670 = _18662;
        }
        float gridLine = _18670 ? 1.14999997615814208984375f : 1.0f;
        float3 litGround = float3(0.4600000083446502685546875f, 0.5f, 0.439999997615814208984375f) * gridLine;
        float3 shadowGround = float3(0.0599999986588954925537109375f, 0.07999999821186065673828125f, 0.14000000059604644775390625f) * gridLine;
        float3 baseCol_1 = lerp(shadowGround, litGround, clamp(lit, 0.0f, 1.0f).xxx);
        bool _18689 = oSize.x > 1;
        bool _18695;
        if (_18689)
        {
            _18695 = ambient_shadowView.w > 0.5f;
        }
        else
        {
            _18695 = _18689;
        }
        if (_18695)
        {
            uint _18701_dummy_parameter;
            float2 wSize_1 = float2(int2(spvTextureSize(worldDepthMap, uint(0), _18701_dummy_parameter)));
            float2 wp = ambient_shadowView.xy + (p.xy * ambient_shadowView.z);
            float wFront = worldDepthMap.Load(int3(clamp(int2(floor(wp)), int2(0, 0), int2(wSize_1) - int2(1, 1)), 0)).x;
            if (wFront < 0.99989998340606689453125f)
            {
                float frontKeyA = (0.62000000476837158203125f - wFront) / 0.0030000000260770320892333984375f;
                float baseKeyA = (rayBase.x + rayBase.y) + (0.800000011920928955078125f * rayBase.z);
                float sFront = (frontKeyA - baseKeyA) / 2.6400001049041748046875f;
                float sEnd = max(-0.20000000298023223876953125f, sFront - 2.400000095367431640625f);
                float3 hitCol = baseCol_1;
                bool hit = false;
                for (int i_3 = 0; i_3 <= 48; i_3++)
                {
                    float s = lerp(sFront, sEnd, float(i_3) / 48.0f);
                    float3 q_2 = rayBase + (float3(1.0f, 1.0f, 0.800000011920928955078125f) * s);
                    float3 param_196 = q_2;
                    int2 param_197 = oSize;
                    float2 param_198 = lotSz_1;
                    float2 param_199 = 0.0f.xx;
                    float param_200 = 0.0f;
                    float oOcc = dualViewHullAt(param_196, param_197, param_198, param_199, param_200);
                    if (oOcc > 0.3499999940395355224609375f)
                    {
                        float relZ = max(0.0f, q_2.z - rayBase.z);
                        float hNorm = clamp(relZ / 4.5f, 0.0f, 1.0f);
                        float3 ramp_1 = lerp(float3(0.20000000298023223876953125f, 0.7799999713897705078125f, 0.980000019073486328125f), lerp(float3(0.3499999940395355224609375f, 0.949999988079071044921875f, 0.4000000059604644775390625f), float3(1.0f, 0.550000011920928955078125f, 0.180000007152557373046875f), clamp((hNorm * 2.0f) - 1.0f, 0.0f, 1.0f).xxx), clamp(hNorm * 2.0f, 0.0f, 1.0f).xxx);
                        hitCol = ramp_1 * (0.64999997615814208984375f + (0.3499999940395355224609375f * oOcc));
                        hit = true;
                        break;
                    }
                }
                bool3 _18829 = hit.xxx;
                color = float4(float3(_18829.x ? hitCol.x : float3(0.85000002384185791015625f, 0.20000000298023223876953125f, 0.449999988079071044921875f).x, _18829.y ? hitCol.y : float3(0.85000002384185791015625f, 0.20000000298023223876953125f, 0.449999988079071044921875f).y, _18829.z ? hitCol.z : float3(0.85000002384185791015625f, 0.20000000298023223876953125f, 0.449999988079071044921875f).z), 1.0f);
            }
            else
            {
                color = float4(baseCol_1, 1.0f);
            }
        }
        else
        {
            color = float4(baseCol_1, 1.0f);
        }
        return;
    }
    if (mode > 12.5f)
    {
        float3 param_201 = here;
        float param_202 = onGround;
        float3 param_203 = here;
        color = float4(0.0f, windowSpill(param_201, param_202), lampNear(param_203), 1.0f);
        return;
    }
    if (mode > 11.5f)
    {
        color = 1.0f.xxxx;
        return;
    }
    if (mode > 10.5f)
    {
        int2 dbgCell = int2(floor(here.xy + ambient_frame.w.xx));
        int2 param_204 = dbgCell;
        float param_205 = here.z;
        float param_206 = here.z;
        float param_207 = 0.1500000059604644775390625f;
        int dbgRow = storyRowAt(param_204, param_205, param_206, param_207);
        int2 param_208 = dbgCell;
        int param_209 = 0;
        int param_210 = dbgRow;
        int cellMask = maskCatAt(param_208, param_209, param_210);
        int2 param_211 = dbgCell;
        int param_212 = 4;
        int param_213 = dbgRow;
        color = float4(window, (((cellMask & 1) | (maskCatAt(param_211, param_212, param_213) & 192)) != 0) ? 0.60000002384185791015625f : 0.0f, inside * 0.5f, 1.0f);
        return;
    }
    if (mode > 9.5f)
    {
        color = float4(litColumn, lit, litShell, 1.0f);
        return;
    }
    if (mode > 8.5f)
    {
        uint _18937_dummy_parameter;
        float2 gridSize_1 = float2(int2(spvTextureSize(heightMap, uint(0), _18937_dummy_parameter)));
        float top = (0.5f - heightMap.Sample(_heightMap_sampler, ((here.xy + ambient_frame.w.xx) * ambient_frame.z) / gridSize_1).x) * 128.0f;
        color = float4(clamp(top / 6.0f, 0.0f, 1.0f), frac(top), float(top < (-16.0f)), 1.0f);
        return;
    }
    if (mode > 7.5f)
    {
        float depth = depthMap.Load(int3(int2(pixel), 0)).x;
        float ground = groundMap.Load(int3(int2(pixel), 0)).x;
        float _18988;
        if (depth < 1.0f)
        {
            _18988 = (0.62000000476837158203125f - depth) / 0.0030000000260770320892333984375f;
        }
        else
        {
            _18988 = ((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w;
        }
        float key_1 = _18988;
        float2 param_214 = p.xy;
        float param_215 = key_1;
        bool param_216 = depth >= 1.0f;
        float2 param_217 = ambient_frame.xy;
        float3 lot = lotPoint(param_214, param_215, param_216, param_217);
        float2 grid = step(0.89999997615814208984375f.xx, frac(lot.xy));
        color = float4(grid, step(0.5f, frac(lot.z)), 1.0f);
        float4 _19030 = color;
        float3 param_218 = lot;
        float3 _19038 = lerp(_19030.xyz, float3(1.0f, 0.800000011920928955078125f, 0.20000000298023223876953125f), (0.60000002384185791015625f * indoors(param_218)).xxx);
        color.x = _19038.x;
        color.y = _19038.y;
        color.z = _19038.z;
        return;
    }
    if (mode > 6.5f)
    {
        color = float4(contact.xxx, 1.0f);
        return;
    }
    if (mode > 5.5f)
    {
        color = float4(clamp(lampLight + fireLight, 0.0f.xxx, 1.0f.xxx), 1.0f);
        return;
    }
    if (mode > 4.5f)
    {
        float ground_1 = groundMap.Load(int3(int2(pixel), 0)).x;
        float _19091;
        if ((centre.w < 0.25f) && (ground_1 < 1.0f))
        {
            _19091 = ((0.62000000476837158203125f - depthMap.Load(int3(int2(pixel), 0)).x) - (0.62000000476837158203125f - ground_1)) / 0.0030000000260770320892333984375f;
        }
        else
        {
            _19091 = 0.0f;
        }
        float difference = _19091;
        color = float4(clamp(0.5f + (difference / 64.0f), 0.0f, 1.0f), centre.w, float(ground_1 < 1.0f), 1.0f);
        return;
    }
    if (mode > 3.5f)
    {
        color = float4(frac(p.z / 32.0f), frac(p.z / 256.0f), centre.w, 1.0f);
        return;
    }
    if (mode > 2.5f)
    {
        color = float4((normal * 0.5f) + 0.5f.xxx, 1.0f);
        return;
    }
    if (mode > 1.5f)
    {
        color = float4(shadow.xxx, 1.0f);
        return;
    }
    if (mode > 0.5f)
    {
        color = float4((occlusion * contact).xxx, 1.0f);
        return;
    }
    float3 outHalf = clamp(light * 0.5f, 0.0f.xxx, 1.0f.xxx);
    color = float4(outHalf, 1.0f - standing);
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
