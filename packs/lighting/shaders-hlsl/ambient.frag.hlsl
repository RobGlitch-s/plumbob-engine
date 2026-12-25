static const float _11250[5] = { 0.0625f, 0.25f, 0.375f, 0.25f, 0.0625f };
static const float _11344[3] = { -8.5f, -3.5f, 2.0f };
static const float3 _11688[8] = { float3(0.2199999988079071044921875f, -0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.23000000417232513427734375f, 0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.25f, 0.0f, 0.14000000059604644775390625f), float3(0.319999992847442626953125f, 0.0f, 0.07999999821186065673828125f), float3(0.2800000011920928955078125f, 0.0f, 0.3400000035762786865234375f), float3(0.449999988079071044921875f, 0.0f, 0.5f), float3(0.300000011920928955078125f, -0.14000000059604644775390625f, -0.2199999988079071044921875f), float3(0.300000011920928955078125f, 0.14000000059604644775390625f, -0.2199999988079071044921875f) };
static const float _11785[8] = { 1.0f, 1.0f, 0.85000002384185791015625f, 0.60000002384185791015625f, 0.7200000286102294921875f, 0.5f, 0.62000000476837158203125f, 0.62000000476837158203125f };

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
        bool _12573 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _12582;
        if (_12573)
        {
            _12582 = abs(dL2 - dR2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _12582 = _12573;
        }
        bool _12590;
        if (_12582)
        {
            _12590 = abs(dU2 - dD2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _12590 = _12582;
        }
        if (_12590)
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
    bool _12672 = bridge < 1.0f;
    bool _12680;
    if (_12672)
    {
        _12680 = (rawDepth - bridge) > 0.000349999987520277500152587890625f;
    }
    else
    {
        _12680 = _12672;
    }
    return _12680 ? bridge : rawDepth;
}

int voxelAoRows(int2 oSize)
{
    int aoSize = max(1, (oSize.x / 4));
    return max(1, (((oSize.y - oSize.x) - 256) / (512 + aoSize)));
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _431;
    if (terrain)
    {
        _431 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _431 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _431;
    float _455;
    if (terrain)
    {
        _455 = key;
    }
    else
    {
        _455 = key - (0.800000011920928955078125f * h);
    }
    float s = _455;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _762;
    if (ground < 1.0f)
    {
        _762 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _762 = -100000.0f;
    }
    return _762;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1714 = size.x <= 0.0f;
    bool _1721;
    if (!_1714)
    {
        _1721 = size.y <= 0.0f;
    }
    else
    {
        _1721 = _1714;
    }
    if (_1721)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1734;
    if (orientation == 1)
    {
        _1734 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1748;
        if (orientation == 2)
        {
            _1748 = size - _point;
        }
        else
        {
            float2 _1757;
            if (orientation == 3)
            {
                _1757 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1757 = _point;
            }
            _1748 = _1757;
        }
        _1734 = _1748;
    }
    float2 source = _1734;
    uint _1776_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1776_dummy_parameter));
    bool _1783 = mapSize.y >= (mapSize.x * 2);
    bool _1789;
    if (_1783)
    {
        _1789 = mapSize.x > 1;
    }
    else
    {
        _1789 = _1783;
    }
    int2 _1790;
    if (_1789)
    {
        _1790 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1790 = mapSize;
    }
    int2 baseSize = _1790;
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
    float2 _1579;
    if (orientation == 1)
    {
        _1579 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1593;
        if (orientation == 2)
        {
            _1593 = size - _point;
        }
        else
        {
            float2 _1602;
            if (orientation == 3)
            {
                _1602 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1602 = _point;
            }
            _1593 = _1602;
        }
        _1579 = _1593;
    }
    float2 source = _1579;
    bool _1620 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1628;
    if (!_1620)
    {
        _1628 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1628 = _1620;
    }
    if (_1628)
    {
        return fallback;
    }
    uint _1636_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1636_dummy_parameter));
    bool _1643 = mapSize.y >= (mapSize.x * 2);
    bool _1649;
    if (_1643)
    {
        _1649 = mapSize.x > 1;
    }
    else
    {
        _1649 = _1643;
    }
    int2 _1650;
    if (_1649)
    {
        _1650 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1650 = mapSize;
    }
    int2 baseSize = _1650;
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
    float _1889;
    if (slope > 0.100000001490116119384765625f)
    {
        _1889 = max(0.0f, (z - ground) / ((slope * 4.0f) / 3.0f));
    }
    else
    {
        _1889 = 0.0f;
    }
    return _1889;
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
    int _797;
    if ((orient & 1) == 0)
    {
        _797 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _797 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _797;
    int margin = int(ambient_frame.w + 0.5f);
    int _818;
    if (hTiles > 0)
    {
        _818 = hTiles + (2 * margin);
    }
    else
    {
        _818 = size.x;
    }
    return _818;
}

int indoorStories()
{
    uint _836_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _836_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _927 = (row < 0) || (row >= stories);
    bool _934;
    if (!_927)
    {
        _934 = at.x < 0;
    }
    else
    {
        _934 = _927;
    }
    bool _941;
    if (!_934)
    {
        _941 = at.y < 0;
    }
    else
    {
        _941 = _934;
    }
    bool _950;
    if (!_941)
    {
        _950 = at.x >= size.x;
    }
    else
    {
        _950 = _941;
    }
    bool _958;
    if (!_950)
    {
        _958 = at.y >= bandH;
    }
    else
    {
        _958 = _950;
    }
    if (_958)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _969 = band < 0;
    bool _980;
    if (!_969)
    {
        _980 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _980 = _969;
    }
    if (_980)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _1005_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _1005_dummy_parameter));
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
    float _1042;
    if (code == 0)
    {
        _1042 = fallback;
    }
    else
    {
        _1042 = (ambient_contact.w + (float(row) * 2.9500000476837158203125f)) + (float(code - 1) / 8.0f);
    }
    return _1042;
}

float matchArchWall(float3 rawHere, float2 sceneXY, float rawKey, float nSurfX, out float3 outWallPos, out float2 outWallN)
{
    outWallPos = rawHere;
    outWallN = 0.0f.xx;
    uint _9256_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _9256_dummy_parameter));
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
    float _9392;
    int _9440;
    int _9447;
    int _9469;
    float _9490;
    float _9606;
    float _9627;
    float2 _9647;
    float2 _9654;
    float2 _9665;
    float2 _9681;
    float2 _9692;
    float2 _9699;
    bool _9853;
    float _10013;
    for (int cy = 0; cy <= 1; cy++)
    {
        for (int cx = 0; cx <= 1; cx++)
        {
            int2 cell = baseCell + int2(cx, cy);
            bool _9349 = cell.x < 0;
            bool _9356;
            if (!_9349)
            {
                _9356 = cell.y < 0;
            }
            else
            {
                _9356 = _9349;
            }
            bool _9365;
            if (!_9356)
            {
                _9365 = cell.x >= mSize.x;
            }
            else
            {
                _9365 = _9356;
            }
            bool _9373;
            if (!_9365)
            {
                _9373 = cell.y >= bandH;
            }
            else
            {
                _9373 = _9365;
            }
            if (_9373)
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
                _9392 = terrainBaseAt(param_11, param_12);
            }
            else
            {
                _9392 = ambient_contact.w + (float(baseCode - 1) / 8.0f);
            }
            float base0 = _9392;
            int rBase = clamp(int(floor((shifted.z - base0) / 2.9500000476837158203125f)), 0, stories - 1);
            int wBits = 0;
            for (int rOff = 0; rOff <= 2; rOff++)
            {
                if (rOff == 0)
                {
                    _9440 = rBase;
                }
                else
                {
                    if (rOff == 1)
                    {
                        _9447 = rBase - 1;
                    }
                    else
                    {
                        _9447 = rBase + 1;
                    }
                    _9440 = _9447;
                }
                int r = _9440;
                if ((r < 0) || (r >= stories))
                {
                    continue;
                }
                if (r == 0)
                {
                    _9469 = baseCode;
                }
                else
                {
                    int2 param_13 = cell;
                    int param_14 = 1;
                    int param_15 = r;
                    int2 param_16 = mSize;
                    int param_17 = bandH;
                    int param_18 = stories;
                    _9469 = maskCatFast(param_13, param_14, param_15, param_16, param_17, param_18);
                }
                int rowCode = _9469;
                if (rowCode == 0)
                {
                    _9490 = base0 + (float(r) * 2.9500000476837158203125f);
                }
                else
                {
                    _9490 = (ambient_contact.w + (float(r) * 2.9500000476837158203125f)) + (float(rowCode - 1) / 8.0f);
                }
                float floorZ = _9490;
                bool _9515 = shifted.z < (floorZ - 0.1599999964237213134765625f);
                bool _9525;
                if (!_9515)
                {
                    _9525 = shifted.z > ((floorZ + 2.9500000476837158203125f) + 0.07999999821186065673828125f);
                }
                else
                {
                    _9525 = _9515;
                }
                if (_9525)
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
                bool2 _9601 = (d <= 1).xx;
                float2 wn = float2(_9601.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _9601.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
                if (d <= 1)
                {
                    _9606 = clamp(atS.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _9606 = clamp(atS.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pS = _9606;
                if (d <= 1)
                {
                    _9627 = clamp(atR.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _9627 = clamp(atR.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pR = _9627;
                if (d == 0)
                {
                    _9647 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _9654 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _9665 = cMin;
                        }
                        else
                        {
                            _9665 = float2(cMin.x, cMax.y);
                        }
                        _9654 = _9665;
                    }
                    _9647 = _9654;
                }
                float2 segA = _9647;
                if (d == 0)
                {
                    _9681 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _9692 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _9699 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _9699 = cMax;
                        }
                        _9692 = _9699;
                    }
                    _9681 = _9692;
                }
                float2 segB = _9681;
                float2 clS = lerp(segA, segB, pS.xx);
                float2 clR = lerp(segA, segB, pR.xx);
                float dS = length(atS - clS);
                float dR = length(atR - clR);
                bool useR = (dot(atR - clR, wn) >= (-0.0199999995529651641845703125f)) && (dR < dS);
                float dist = useR ? dR : dS;
                float w = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist);
                if (w > 0.0f)
                {
                    bool2 _9763 = useR.xx;
                    float2 closest = float2(_9763.x ? clR.x : clS.x, _9763.y ? clR.y : clS.y);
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
                            _9853 = (column > 0.0f) || (column < (-1.0f));
                        }
                        else
                        {
                            _9853 = (column < 0.0f) || (column > 1.0f);
                        }
                        bestOverhangs = _9853;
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
                    bool2 _9970 = useR_1.xx;
                    float2 closest_1 = float2(_9970.x ? clR_1.x : clS_1.x, _9970.y ? clR_1.y : clS_1.y);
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
                        _10013 = (camDelta_1 < (-0.20000000298023223876953125f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f;
                    }
                    else
                    {
                        _10013 = 0.0f;
                    }
                    float endPen_1 = _10013;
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
                    bool2 _10151 = useR_2.xx;
                    float2 closest_2 = float2(_10151.x ? clR_2.x : clS_2.x, _10151.y ? clR_2.y : clS_2.y);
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
    bool _3662 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3672;
    if (!_3662)
    {
        _3672 = op0.x >= float(oSize.x);
    }
    else
    {
        _3672 = _3662;
    }
    bool _3681;
    if (!_3672)
    {
        _3681 = op0.y >= float(halfH);
    }
    else
    {
        _3681 = _3672;
    }
    if (_3681)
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
    bool _3745 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3755;
    if (!_3745)
    {
        _3755 = op1.x >= float(oSize.x);
    }
    else
    {
        _3755 = _3745;
    }
    bool _3764;
    if (!_3755)
    {
        _3764 = op1.y >= float(halfH);
    }
    else
    {
        _3764 = _3755;
    }
    if (_3764)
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
    uint _1066_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1066_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1119;
    float _1132;
    float2 _1253;
    float2 _1261;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _1119 = f.x;
        }
        else
        {
            _1119 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1132 = f.y;
        }
        else
        {
            _1132 = 1.0f - f.y;
        }
        float weight = _1119 * _1132;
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
            _1253 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _1261 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _1271 = (part == 3).xx;
                _1261 = float2(_1271.x ? (-1.0f).xx.x : 1.0f.xx.x, _1271.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _1253 = _1261;
        }
        float2 toward = _1253;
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
    float2 _2430;
    if (part == 1)
    {
        _2430 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _2436;
        if (part == 2)
        {
            _2436 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _2442 = (part == 3).xx;
            _2436 = float2(_2442.x ? (-1.0f).xx.x : 1.0f.xx.x, _2442.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _2430 = _2436;
    }
    float2 toward = _2430;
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
    uint _8643_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _8643_dummy_parameter)));
    float occ = 0.0f;
    float _8657;
    float _8665;
    float _8674;
    int2 _8772;
    int2 _8778;
    float2 _8791;
    float2 _8800;
    float2 _8809;
    float2 _8850;
    float2 _8859;
    float2 _8868;
    for (int d = 0; d < 4; d++)
    {
        if (d == 0)
        {
            _8657 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _8665 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _8674 = u.y;
                }
                else
                {
                    _8674 = 1.0f - u.y;
                }
                _8665 = _8674;
            }
            _8657 = _8665;
        }
        float dist = _8657;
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
                _8772 = int2(-1, 0);
            }
            else
            {
                if (d == 1)
                {
                    _8778 = int2(1, 0);
                }
                else
                {
                    bool2 _8784 = (d == 2).xx;
                    _8778 = int2(_8784.x ? int2(0, -1).x : int2(0, 1).x, _8784.y ? int2(0, -1).y : int2(0, 1).y);
                }
                _8772 = _8778;
            }
            int2 _step = _8772;
            if (d == 0)
            {
                _8791 = float2(0.9900000095367431640625f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _8800 = float2(0.00999999977648258209228515625f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _8809 = float2(u.x, 0.9900000095367431640625f);
                    }
                    else
                    {
                        _8809 = float2(u.x, 0.00999999977648258209228515625f);
                    }
                    _8800 = _8809;
                }
                _8791 = _8800;
            }
            float2 nbrU = _8791;
            int2 param_13 = cell + _step;
            int param_14 = row;
            float2 param_15 = nbrU;
            int rNbr = effectiveRoomAt(param_13, param_14, param_15);
            bool _8834 = rHere == rNbr;
            bool _8843;
            if (!_8834)
            {
                _8843 = (rHere == 0) && (rNbr == 0);
            }
            else
            {
                _8843 = _8834;
            }
            if (_8843)
            {
                continue;
            }
            if (d == 0)
            {
                _8850 = float2(0.0f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _8859 = float2(1.0f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _8868 = float2(u.x, 0.0f);
                    }
                    else
                    {
                        _8868 = float2(u.x, 1.0f);
                    }
                    _8859 = _8868;
                }
                _8850 = _8859;
            }
            float2 edgeLocal = _8850;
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
                float _9147;
                if (part <= 2)
                {
                    _9147 = abs(u.x - u.y) * 0.707106769084930419921875f;
                }
                else
                {
                    _9147 = abs((u.x + u.y) - 1.0f) * 0.707106769084930419921875f;
                }
                float dist_5 = _9147;
                if (dist_5 < 0.560000002384185791015625f)
                {
                    float2 _9174;
                    if (part <= 2)
                    {
                        _9174 = (0.5f * (u.x + u.y)).xx;
                    }
                    else
                    {
                        _9174 = float2(0.5f * ((u.x - u.y) + 1.0f), 0.5f * ((u.y - u.x) + 1.0f));
                    }
                    float2 edgeLocal_1 = _9174;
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
    bool _10932 = p.x < (-0.5f);
    bool _10939;
    if (!_10932)
    {
        _10939 = p.y < (-0.5f);
    }
    else
    {
        _10939 = _10932;
    }
    bool _10948;
    if (!_10939)
    {
        _10948 = p.x >= float(aoSize);
    }
    else
    {
        _10948 = _10939;
    }
    bool _10957;
    if (!_10948)
    {
        _10957 = p.y >= float(aoSize);
    }
    else
    {
        _10957 = _10948;
    }
    if (_10957)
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
    uint _3413_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _3413_dummy_parameter)));
    float2 wp = ambient_shadowView.xy + (scene * ambient_shadowView.z);
    bool _3427 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3437;
    if (!_3427)
    {
        float2 _3434 = wSize - 0.5f.xx;
        _3437 = any(bool2(wp.x >= _3434.x, wp.y >= _3434.y));
    }
    else
    {
        _3437 = _3427;
    }
    if (_3437)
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
    bool _11126 = wpC.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _11136;
    if (!_11126)
    {
        _11136 = wpC.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _11136 = _11126;
    }
    bool _11146;
    if (!_11136)
    {
        _11146 = wpC.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _11146 = _11136;
    }
    bool _11156;
    if (!_11146)
    {
        _11156 = wpC.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _11156 = _11146;
    }
    if (_11156)
    {
        return 0.0f;
    }
    uint _11163_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _11163_dummy_parameter)));
    bool _11168 = any(bool2(wpC.x < 8.0f.xx.x, wpC.y < 8.0f.xx.y));
    bool _11178;
    if (!_11168)
    {
        float2 _11175 = wSize - 8.0f.xx;
        _11178 = any(bool2(wpC.x >= _11175.x, wpC.y >= _11175.y));
    }
    else
    {
        _11178 = _11168;
    }
    if (_11178)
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
        float wy = _11250[iy + 2];
        for (int ix = -2; ix <= 2; ix++)
        {
            float3 q = float3(here.xy + (float2(float(ix), float(iy)) * 0.034000001847743988037109375f), here.z + 0.054999999701976776123046875f);
            float3 param = q;
            float param_1 = 0.100000001490116119384765625f;
            acc += (dynamicSimOccAt(param, param_1) * (_11250[ix + 2] * wy));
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
        float sy = ambient_view.y + ((snapScene.y + _11344[r]) * scale);
        bool _11355 = sy < 0.0f;
        bool _11364;
        if (!_11355)
        {
            _11364 = sy > float(limit.y);
        }
        else
        {
            _11364 = _11355;
        }
        if (_11364)
        {
            continue;
        }
        int iy = int(floor(sy));
        for (int c = -6; c <= 6; c++)
        {
            float sx = ambient_view.x + ((snapScene.x + (float(c) * 2.5f)) * scale);
            bool _11394 = sx < 0.0f;
            bool _11403;
            if (!_11394)
            {
                _11403 = sx > float(limit.x);
            }
            else
            {
                _11403 = _11394;
            }
            if (_11403)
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
    int2 _10499;
    int2 _10505;
    float2 _10532;
    float2 _10539;
    float2 _10550;
    float2 _10566;
    float2 _10577;
    float2 _10584;
    float2 _10618;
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
                    _10499 = int2(-1, 0);
                }
                else
                {
                    if (d == 1)
                    {
                        _10505 = int2(1, 0);
                    }
                    else
                    {
                        bool2 _10511 = (d == 2).xx;
                        _10505 = int2(_10511.x ? int2(0, -1).x : int2(0, 1).x, _10511.y ? int2(0, -1).y : int2(0, 1).y);
                    }
                    _10499 = _10505;
                }
                int2 _step = _10499;
                float perpWeight = 1.0f - smoothstep(0.7599999904632568359375f, 0.949999988079071044921875f, -dot(float2(_step), horizN));
                if (perpWeight <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d == 0)
                {
                    _10532 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _10539 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10550 = cMin;
                        }
                        else
                        {
                            _10550 = float2(cMin.x, cMax.y);
                        }
                        _10539 = _10550;
                    }
                    _10532 = _10539;
                }
                float2 segA = _10532;
                if (d == 0)
                {
                    _10566 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _10577 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10584 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _10584 = cMax;
                        }
                        _10577 = _10584;
                    }
                    _10566 = _10577;
                }
                float2 segB = _10566;
                float frontHemi = smoothstep(0.14000000059604644775390625f, 0.449999988079071044921875f, max(dot(segA - planePos, horizN), dot(segB - planePos, horizN)));
                if (frontHemi <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d <= 1)
                {
                    _10618 = float2(segA.x, clamp(at.y, cMin.y, cMax.y));
                }
                else
                {
                    _10618 = float2(clamp(at.x, cMin.x, cMax.x), segA.y);
                }
                float2 closest = _10618;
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
    float _3056;
    if (f00 == 0)
    {
        _3056 = 0.0f;
    }
    else
    {
        _3056 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f00) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _3056;
    float _3089;
    if (f10 == 0)
    {
        _3089 = 0.0f;
    }
    else
    {
        _3089 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f10) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _3089;
    float _3121;
    if (f01 == 0)
    {
        _3121 = 0.0f;
    }
    else
    {
        _3121 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f01) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _3121;
    float _3153;
    if (f11 == 0)
    {
        _3153 = 0.0f;
    }
    else
    {
        _3153 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f11) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _3153;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float dualViewHullAtPrecomp(float3 q, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float spreadPx)
{
    float pad = 0.180000007152557373046875f + (0.0199999995529651641845703125f * spreadPx);
    float2 op0 = float2(((q.x - q.y) + lotSz.x) * 16.0f, (((q.x + q.y) * 8.0f) - (q.z * 20.0f)) + topMarginHalf);
    bool _3246 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3256;
    if (!_3246)
    {
        _3256 = op0.x >= float(oSize.x);
    }
    else
    {
        _3256 = _3246;
    }
    bool _3265;
    if (!_3256)
    {
        _3265 = op0.y >= float(halfH);
    }
    else
    {
        _3265 = _3256;
    }
    if (_3265)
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
    bool _3332 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3342;
    if (!_3332)
    {
        _3342 = op1.x >= float(oSize.x);
    }
    else
    {
        _3342 = _3332;
    }
    bool _3351;
    if (!_3342)
    {
        _3351 = op1.y >= float(halfH);
    }
    else
    {
        _3351 = _3342;
    }
    if (_3351)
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
    float _11764;
    for (int i = 0; i < 8; i++)
    {
        float3 o = _11688[i];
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
            _11764 = dualViewHullAtPrecomp(param_10, param_11, param_12, param_13, param_14, param_15, param_16);
        }
        else
        {
            _11764 = 0.0f;
        }
        float occ = _11764;
        sum += (occ * _11785[i]);
        wSum += _11785[i];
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
    bool _11849 = wp.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _11859;
    if (!_11849)
    {
        _11859 = wp.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _11859 = _11849;
    }
    bool _11869;
    if (!_11859)
    {
        _11869 = wp.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _11869 = _11859;
    }
    bool _11879;
    if (!_11869)
    {
        _11879 = wp.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _11879 = _11869;
    }
    if (_11879)
    {
        return 0.0f;
    }
    uint _11886_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _11886_dummy_parameter)));
    bool _11891 = any(bool2(wp.x < 6.0f.xx.x, wp.y < 6.0f.xx.y));
    bool _11901;
    if (!_11891)
    {
        float2 _11898 = wSize - 6.0f.xx;
        _11901 = any(bool2(wp.x >= _11898.x, wp.y >= _11898.y));
    }
    else
    {
        _11901 = _11891;
    }
    if (_11901)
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
    float _10303;
    float _10311;
    float _10320;
    for (int d = 0; d < 4; d++)
    {
        if ((wEdges & (1 << d)) == 0)
        {
            continue;
        }
        if (d == 0)
        {
            _10303 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _10311 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _10320 = u.y;
                }
                else
                {
                    _10320 = 1.0f - u.y;
                }
                _10311 = _10320;
            }
            _10303 = _10311;
        }
        float dist = _10303;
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
    float2 _5397;
    if (part == 1)
    {
        _5397 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _5403;
        if (part == 2)
        {
            _5403 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _5409 = (part == 3).xx;
            _5403 = float2(_5409.x ? (-1.0f).xx.x : 1.0f.xx.x, _5409.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _5397 = _5403;
    }
    float2 toward = _5397;
    return dot(localU - 0.5f.xx, toward) >= 0.0f;
}

float lampFoundationVis(float3 here, float3 lampLot)
{
    bool3 _5453 = (here.z < lampLot.z).xxx;
    float3 lo = float3(_5453.x ? here.x : lampLot.x, _5453.y ? here.y : lampLot.y, _5453.z ? here.z : lampLot.z);
    bool3 _5463 = (here.z < lampLot.z).xxx;
    float3 hi = float3(_5463.x ? lampLot.x : here.x, _5463.y ? lampLot.y : here.y, _5463.z ? lampLot.z : here.z);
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
    bool _5497 = depth < 0.0599999986588954925537109375f;
    bool _5506;
    if (!_5497)
    {
        _5506 = hi.z < (topZ + 0.0500000007450580596923828125f);
    }
    else
    {
        _5506 = _5497;
    }
    if (_5506)
    {
        return 1.0f;
    }
    float t = depth / (hi.z - lo.z);
    float2 dirXY = hi.xy - lo.xy;
    float lenXY = length(dirXY);
    float2 _5536;
    if (lenXY > 9.9999997473787516355514526367188e-05f)
    {
        _5536 = (dirXY / lenXY.xx) * 0.039999999105930328369140625f;
    }
    else
    {
        _5536 = 0.0f.xx;
    }
    float2 p = ((lo.xy + (dirXY * t)) + _5536) + ambient_frame.w.xx;
    int2 c = int2(floor(p));
    int2 param_6 = c;
    int param_7 = 2;
    int param_8 = 0;
    int bits = maskCatAt(param_6, param_7, param_8);
    bool _5563 = (bits & 8) == 0;
    bool _5578;
    if (!_5563)
    {
        int2 param_9 = c;
        int param_10 = 0;
        float param_11 = topZ - 1.0f;
        _5578 = abs(floorAt(param_9, param_10, param_11) - topZ) > 0.20000000298023223876953125f;
    }
    else
    {
        _5578 = _5563;
    }
    bool _5592;
    if (!_5578)
    {
        int param_12 = bits & 7;
        float2 param_13 = p - float2(c);
        _5592 = !inCellPart(param_12, param_13);
    }
    else
    {
        _5592 = _5578;
    }
    if (_5592)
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
    float _5755;
    for (int s = sMin; s <= sMax; s++)
    {
        float nomZ = base0 + (float(s) * 2.9500000476837158203125f);
        bool _5714 = nomZ > (zMin + 0.0500000007450580596923828125f);
        bool _5721;
        if (_5714)
        {
            _5721 = nomZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _5721 = _5714;
        }
        bool between = _5721;
        bool _5724 = onFlatFloor > 0.5f;
        bool _5733;
        if (_5724)
        {
            _5733 = lampLot.z < (here.z - 0.20000000298023223876953125f);
        }
        else
        {
            _5733 = _5724;
        }
        bool _5742;
        if (_5733)
        {
            _5742 = abs(here.z - nomZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _5742 = _5733;
        }
        bool underReceiverFloor = _5742;
        if ((!between) && (!underReceiverFloor))
        {
            continue;
        }
        if (abs(dz) > 9.9999997473787516355514526367188e-05f)
        {
            _5755 = clamp((nomZ - lampLot.z) / dz, 0.0f, 1.0f);
        }
        else
        {
            _5755 = 1.0f;
        }
        float t = _5755;
        float2 p = lerp(lampLot.xy, here.xy, t.xx) + ambient_frame.w.xx;
        int2 c = int2(floor(p));
        int2 param_8 = c;
        int param_9 = s;
        float param_10 = nomZ;
        float slabZ = floorAt(param_8, param_9, param_10);
        bool _5795 = slabZ > (zMin + 0.0500000007450580596923828125f);
        bool _5802;
        if (_5795)
        {
            _5802 = slabZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _5802 = _5795;
        }
        bool slabBetween = _5802;
        bool _5805 = onFlatFloor > 0.5f;
        bool _5813;
        if (_5805)
        {
            _5813 = lampLot.z < (slabZ - 0.20000000298023223876953125f);
        }
        else
        {
            _5813 = _5805;
        }
        bool _5822;
        if (_5813)
        {
            _5822 = abs(here.z - slabZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _5822 = _5813;
        }
        bool slabUnderFloor = _5822;
        bool _5825 = slabBetween || slabUnderFloor;
        bool _5838;
        if (_5825)
        {
            int2 param_11 = c;
            int param_12 = s;
            float2 param_13 = p - float2(c);
            _5838 = hasFloorSlabAt(param_11, param_12, param_13);
        }
        else
        {
            _5838 = _5825;
        }
        if (_5838)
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
    uint _5883_dummy_parameter;
    int2 maskTexSize = int2(spvTextureSize(indoorMap, uint(0), _5883_dummy_parameter));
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
    float _6021;
    float _6092;
    float _6115;
    float _6192;
    int2 _6268;
    float _6302;
    float2 _6340;
    int _6356;
    int _6377;
    float _6411;
    int2 _6477;
    for (int i = 0; i < 28; i++)
    {
        bool _5961 = cell.x < 0;
        bool _5967;
        if (_5961)
        {
            _5967 = stepDir.x <= 0;
        }
        else
        {
            _5967 = _5961;
        }
        bool _5982;
        if (!_5967)
        {
            bool _5975 = cell.x >= maskTexSize.x;
            bool _5981;
            if (_5975)
            {
                _5981 = stepDir.x >= 0;
            }
            else
            {
                _5981 = _5975;
            }
            _5982 = _5981;
        }
        else
        {
            _5982 = _5967;
        }
        bool _5995;
        if (!_5982)
        {
            bool _5988 = cell.y < 0;
            bool _5994;
            if (_5988)
            {
                _5994 = stepDir.y <= 0;
            }
            else
            {
                _5994 = _5988;
            }
            _5995 = _5994;
        }
        else
        {
            _5995 = _5982;
        }
        bool _6009;
        if (!_5995)
        {
            bool _6002 = cell.y >= maskBandH;
            bool _6008;
            if (_6002)
            {
                _6008 = stepDir.y >= 0;
            }
            else
            {
                _6008 = _6002;
            }
            _6009 = _6008;
        }
        else
        {
            _6009 = _5995;
        }
        if (_6009)
        {
            break;
        }
        bool alongX = next.x < next.y;
        if (alongX)
        {
            _6021 = next.x;
        }
        else
        {
            _6021 = next.y;
        }
        float t = _6021;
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
                    _6092 = direction.x - direction.y;
                }
                else
                {
                    _6092 = direction.x + direction.y;
                }
                float denom = _6092;
                if (abs(denom) > 9.9999997473787516355514526367188e-05f)
                {
                    if (part <= 2)
                    {
                        _6115 = ((start.y - float(cell.y)) - (start.x - float(cell.x))) / denom;
                    }
                    else
                    {
                        _6115 = ((1.0f - (start.x - float(cell.x))) - (start.y - float(cell.y))) / denom;
                    }
                    float tDiag = _6115;
                    bool _6155 = tDiag > max(tPrev, 0.02999999932944774627685546875f);
                    bool _6162;
                    if (_6155)
                    {
                        _6162 = tDiag <= (segEnd + 9.9999997473787516355514526367188e-05f);
                    }
                    else
                    {
                        _6162 = _6155;
                    }
                    if (_6162)
                    {
                        float2 uDiag = (start + (direction * tDiag)) - float2(cell);
                        bool _6178 = all(bool2(uDiag.x >= (-0.00999999977648258209228515625f).xx.x, uDiag.y >= (-0.00999999977648258209228515625f).xx.y));
                        bool _6186;
                        if (_6178)
                        {
                            _6186 = all(bool2(uDiag.x <= 1.0099999904632568359375f.xx.x, uDiag.y <= 1.0099999904632568359375f.xx.y));
                        }
                        else
                        {
                            _6186 = _6178;
                        }
                        if (_6186)
                        {
                            if (rowCell == 0)
                            {
                                _6192 = cellBase0;
                            }
                            else
                            {
                                int2 param_7 = cell;
                                int param_8 = rowCell;
                                float param_9 = cellBase0 + (float(rowCell) * 2.9500000476837158203125f);
                                _6192 = floorAt(param_7, param_8, param_9);
                            }
                            float floorH = _6192;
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
                _6268 = int2(stepDir.x, 0);
            }
            else
            {
                _6268 = int2(0, stepDir.y);
            }
            int2 to = cell + _6268;
            int2 param_10 = to;
            int param_11 = 1;
            int param_12 = 0;
            int toCode0 = maskCatAt(param_10, param_11, param_12);
            if ((cellCode0 | toCode0) != 0)
            {
                float zCross = here.z + (t * rise);
                if (cellCode0 != 0)
                {
                    _6302 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
                }
                else
                {
                    _6302 = ambient_contact.w + (float(toCode0 - 1) / 8.0f);
                }
                float base0 = _6302;
                int row = clamp(int(floor(((zCross - base0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
                float2 crossing = start + (direction * t);
                if (alongX)
                {
                    _6340 = float2(float(stepDir.x), 0.0f);
                }
                else
                {
                    _6340 = float2(0.0f, float(stepDir.y));
                }
                float2 edgeStep = _6340;
                if (cellCode0 != 0)
                {
                    int2 param_13 = cell;
                    int param_14 = row;
                    float2 param_15 = (crossing - float2(cell)) - (edgeStep * 0.00999999977648258209228515625f);
                    _6356 = effectiveRoomAt(param_13, param_14, param_15);
                }
                else
                {
                    _6356 = 0;
                }
                int roomA = _6356;
                if (toCode0 != 0)
                {
                    int2 param_16 = to;
                    int param_17 = row;
                    float2 param_18 = (crossing - float2(to)) + (edgeStep * 0.00999999977648258209228515625f);
                    _6377 = effectiveRoomAt(param_16, param_17, param_18);
                }
                else
                {
                    _6377 = 0;
                }
                int roomB = _6377;
                bool _6397 = roomA != roomB;
                bool _6405;
                if (_6397)
                {
                    _6405 = (roomA > 0) || (roomB > 0);
                }
                else
                {
                    _6405 = _6397;
                }
                if (_6405)
                {
                    if (row == 0)
                    {
                        _6411 = base0;
                    }
                    else
                    {
                        int2 param_19 = to;
                        int param_20 = row;
                        float param_21 = base0 + (float(row) * 2.9500000476837158203125f);
                        int2 param_22 = cell;
                        int param_23 = row;
                        float param_24 = floorAt(param_19, param_20, param_21);
                        _6411 = floorAt(param_22, param_23, param_24);
                    }
                    float floorH_1 = _6411;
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
                _6477 = int2(stepDir.x, 0);
            }
            else
            {
                _6477 = int2(0, stepDir.y);
            }
            cell += _6477;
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
    bool _4872 = xy.x < (-0.449999988079071044921875f);
    bool _4879;
    if (!_4872)
    {
        _4879 = xy.y < (-0.449999988079071044921875f);
    }
    else
    {
        _4879 = _4872;
    }
    bool _4889;
    if (!_4879)
    {
        _4889 = xy.x > (lotSz.x + 0.449999988079071044921875f);
    }
    else
    {
        _4889 = _4879;
    }
    bool _4899;
    if (!_4889)
    {
        _4899 = xy.y > (lotSz.y + 0.449999988079071044921875f);
    }
    else
    {
        _4899 = _4889;
    }
    if (_4899)
    {
        return false;
    }
    int2 cg = clamp(int2(floor(xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
    int y = vAoYBase + cg.y;
    int allMaxB = int((voxelMap.Load(int3(int2(cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _4930 = allMaxB == 0;
    bool _4943;
    if (!_4930)
    {
        _4943 = qMinZ > ((float(allMaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _4943 = _4930;
    }
    if (_4943)
    {
        return false;
    }
    int allMinB = int((voxelMap.Load(int3(int2(vAoSize + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _4962 = allMinB > 0;
    bool _4973;
    if (_4962)
    {
        _4973 = qMaxZ < ((float(allMinB - 1) * 0.125f) - 4.38000011444091796875f);
    }
    else
    {
        _4973 = _4962;
    }
    if (_4973)
    {
        return false;
    }
    int s1MaxB = int((voxelMap.Load(int3(int2((2 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _4993 = s1MaxB == 0;
    bool _5004;
    if (!_4993)
    {
        _5004 = qMinZ > ((float(s1MaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _5004 = _4993;
    }
    if (_5004)
    {
        int upMinB = int((voxelMap.Load(int3(int2((3 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
        bool _5023 = upMinB == 0;
        bool _5034;
        if (!_5023)
        {
            _5034 = qMaxZ < ((float(upMinB - 1) * 0.125f) - 4.38000011444091796875f);
        }
        else
        {
            _5034 = _5023;
        }
        if (_5034)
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
    bool _4170 = maxR < 0.5f;
    bool _4181;
    if (!_4170)
    {
        _4181 = (maxR - 14.8999996185302734375f) < (kMin - pad);
    }
    else
    {
        _4181 = _4170;
    }
    if (_4181)
    {
        return 0.0f;
    }
    float4 gB = voxelMap.GatherBlue(_voxelMap_sampler, gUv) * 255.0f;
    bool _4195 = gR.x > 0.5f;
    bool _4205;
    if (_4195)
    {
        _4205 = (gR.x - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4205 = _4195;
    }
    bool _4216;
    if (_4205)
    {
        _4216 = (gB.x - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4216 = _4205;
    }
    bool _4219 = gR.y > 0.5f;
    bool _4229;
    if (_4219)
    {
        _4229 = (gR.y - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4229 = _4219;
    }
    bool _4239;
    if (_4229)
    {
        _4239 = (gB.y - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4239 = _4229;
    }
    bool _4242 = gR.z > 0.5f;
    bool _4252;
    if (_4242)
    {
        _4252 = (gR.z - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4252 = _4242;
    }
    bool _4262;
    if (_4252)
    {
        _4262 = (gB.z - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4262 = _4252;
    }
    bool _4265 = gR.w > 0.5f;
    bool _4275;
    if (_4265)
    {
        _4275 = (gR.w - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4275 = _4265;
    }
    bool _4285;
    if (_4275)
    {
        _4285 = (gB.w - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4285 = _4275;
    }
    bool4 cand = bool4(_4216, _4239, _4262, _4285);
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
    float _4517;
    if (f00 == 0)
    {
        _4517 = 0.0f;
    }
    else
    {
        _4517 = smoothstep(-pad, kTop, ((float(f00) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _4517;
    float _4551;
    if (f10 == 0)
    {
        _4551 = 0.0f;
    }
    else
    {
        _4551 = smoothstep(-pad, kTop, ((float(f10) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _4551;
    float _4585;
    if (f01 == 0)
    {
        _4585 = 0.0f;
    }
    else
    {
        _4585 = smoothstep(-pad, kTop, ((float(f01) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _4585;
    float _4619;
    if (f11 == 0)
    {
        _4619 = 0.0f;
    }
    else
    {
        _4619 = smoothstep(-pad, kTop, ((float(f11) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _4619;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float evalHullInterval3D(float3 qSub, float3 halfStepQ, float pad, float kTop, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float2 invVSize)
{
    float2 op0 = float2(((qSub.x - qSub.y) + lotSz.x) * 16.0f, (((qSub.x + qSub.y) * 8.0f) - (qSub.z * 20.0f)) + topMarginHalf);
    bool _4690 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _4700;
    if (!_4690)
    {
        _4700 = op0.x >= float(oSize.x);
    }
    else
    {
        _4700 = _4690;
    }
    bool _4709;
    if (!_4700)
    {
        _4709 = op0.y >= float(halfH);
    }
    else
    {
        _4709 = _4700;
    }
    if (_4709)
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
    bool _4797 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _4807;
    if (!_4797)
    {
        _4807 = op1.x >= float(oSize.x);
    }
    else
    {
        _4807 = _4797;
    }
    bool _4816;
    if (!_4807)
    {
        _4816 = op1.y >= float(halfH);
    }
    else
    {
        _4816 = _4807;
    }
    if (_4816)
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
    float2 _5071 = (-marginPx).xx;
    bool _5073 = any(bool2(op0Mid.x < _5071.x, op0Mid.y < _5071.y));
    bool _5085;
    if (!_5073)
    {
        _5085 = op0Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5085 = _5073;
    }
    bool _5096;
    if (!_5085)
    {
        _5096 = op0Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5096 = _5085;
    }
    if (_5096)
    {
        return;
    }
    float3 qBMid = float3(lotSz.y - qMid.y, qMid.x, qMid.z);
    float2 op1Mid = float2(((qBMid.x - qBMid.y) + lotSz.x) * 16.0f, (((qBMid.x + qBMid.y) * 8.0f) - (qBMid.z * 20.0f)) + topMarginHalf);
    float2 _5137 = (-marginPx).xx;
    bool _5139 = any(bool2(op1Mid.x < _5137.x, op1Mid.y < _5137.y));
    bool _5151;
    if (!_5139)
    {
        _5151 = op1Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5151 = _5139;
    }
    bool _5162;
    if (!_5151)
    {
        _5162 = op1Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5162 = _5151;
    }
    if (_5162)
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
    bool _3795 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3805;
    if (!_3795)
    {
        float2 _3802 = wSize - 0.5f.xx;
        _3805 = any(bool2(wp.x >= _3802.x, wp.y >= _3802.y));
    }
    else
    {
        _3805 = _3795;
    }
    if (_3805)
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
    bool _3948 = wpMid.x < (ambient_dynShadowBounds.x - rBound);
    bool _3959;
    if (!_3948)
    {
        _3959 = wpMid.y < (ambient_dynShadowBounds.y - rBound);
    }
    else
    {
        _3959 = _3948;
    }
    bool _3970;
    if (!_3959)
    {
        _3970 = wpMid.x > (ambient_dynShadowBounds.z + rBound);
    }
    else
    {
        _3970 = _3959;
    }
    bool _3981;
    if (!_3970)
    {
        _3981 = wpMid.y > (ambient_dynShadowBounds.w + rBound);
    }
    else
    {
        _3981 = _3970;
    }
    if (_3981)
    {
        return;
    }
    bool _3989 = any(bool2(wpMid.x < (-3.0f).xx.x, wpMid.y < (-3.0f).xx.y));
    bool _3999;
    if (!_3989)
    {
        float2 _3996 = wSize + 3.0f.xx;
        _3999 = any(bool2(wpMid.x >= _3996.x, wpMid.y >= _3996.y));
    }
    else
    {
        _3999 = _3989;
    }
    if (_3999)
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
    bool _1958 = any(bool2(wp.x < 1.0f.xx.x, wp.y < 1.0f.xx.y));
    bool _1968;
    if (!_1958)
    {
        float2 _1965 = wSize - 1.0f.xx;
        _1968 = any(bool2(wp.x >= _1965.x, wp.y >= _1965.y));
    }
    else
    {
        _1968 = _1958;
    }
    if (_1968)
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
        uint _2214_dummy_parameter;
        float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _2214_dummy_parameter)));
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
    bool _2286 = any(bool2(pixel.x < 0.0f.xx.x, pixel.y < 0.0f.xx.y));
    bool _2295;
    if (!_2286)
    {
        _2295 = pixel.x >= ambient_extent.x;
    }
    else
    {
        _2295 = _2286;
    }
    bool _2304;
    if (!_2295)
    {
        _2304 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _2304 = _2295;
    }
    if (_2304)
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
    uint _6606_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _6606_dummy_parameter)));
    int2 hMax = int2(gridSize) - int2(1, 1);
    uint _6616_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _6616_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    float2 invVSize = 1.0f.xx / float2(max(vSize, int2(1, 1)));
    uint _6630_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _6630_dummy_parameter)));
    int _6634;
    if (hasVoxels)
    {
        int2 param = vSize;
        _6634 = voxelAoRows(param);
    }
    else
    {
        _6634 = 1;
    }
    int vAoRows = _6634;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _6662 = hasVoxels && (vAoSize > 0);
    bool _6671;
    if (_6662)
    {
        _6671 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _6671 = _6662;
    }
    bool hasColBounds = _6671;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    float2 rayProj = float2(32.0f * (outDir.x - outDir.y), (16.0f * (outDir.x + outDir.y)) - (40.0f * outDir.z));
    float projLen = length(rayProj);
    float2 _6713;
    if (projLen > 0.001000000047497451305389404296875f)
    {
        _6713 = rayProj / projLen.xx;
    }
    else
    {
        _6713 = float2(1.0f, 0.0f);
    }
    float2 rayDirPx = _6713;
    float2 rayPerp = float2(-rayDirPx.y, rayDirPx.x);
    float wScale = max(ambient_shadowView.z, 0.5f);
    float drBase = clamp(1.5f / max(projLen, 20.0f), 0.05200000107288360595703125f, 0.0719999969005584716796875f);
    float spanR = rEnd - rStart;
    float farAccel = max(0.0f, (spanR - (32.0f * drBase)) / 496.0f);
    float signedKeyRate = (outDir.x + outDir.y) + (0.800000011920928955078125f * outDir.z);
    float keyRate = abs(signedKeyRate);
    float keyPerPx = signedKeyRate / max(projLen * wScale, 1.0f);
    float horizLen = length(outDir.xy);
    float2 _6779;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _6779 = outDir.xy / horizLen.xx;
    }
    else
    {
        _6779 = float2(1.0f, 0.0f);
    }
    float2 lampAzimuth = _6779;
    float2 _6792;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _6792 = (float2(-outDir.y, outDir.x) / horizLen.xx) * 1.4500000476837158203125f;
    }
    else
    {
        _6792 = float2(1.4500000476837158203125f, 0.0f);
    }
    float2 perpTexel = _6792;
    float lightRadiusScenePx = isFire ? 11.0f : 7.0f;
    float2 diskJitter = 0.0f.xx;
    bool3 _6822 = (abs(outDir.z) < 0.920000016689300537109375f).xxx;
    float3 refAxis = float3(_6822.x ? float3(0.0f, 0.0f, 1.0f).x : float3(1.0f, 0.0f, 0.0f).x, _6822.y ? float3(0.0f, 0.0f, 1.0f).y : float3(1.0f, 0.0f, 0.0f).y, _6822.z ? float3(0.0f, 0.0f, 1.0f).z : float3(1.0f, 0.0f, 0.0f).z);
    float3 coneU = normalize(cross(outDir, refAxis));
    float3 coneV = cross(outDir, coneU);
    float4 laneLit = 1.0f.xxxx;
    float2 simLaneLit = 1.0f.xx;
    bool hasSimInLampRay = false;
    bool _6839 = ambient_shadowView.w > 0.5f;
    bool _6847;
    if (_6839)
    {
        _6847 = ambient_dynShadowBounds.x <= ambient_dynShadowBounds.z;
    }
    else
    {
        _6847 = _6839;
    }
    if (_6847)
    {
        float3 param_1 = lampLot;
        float2 wpA = ambient_shadowView.xy + (sceneOf(param_1) * ambient_shadowView.z);
        float3 param_2 = origin;
        float2 wpB = ambient_shadowView.xy + (sceneOf(param_2) * ambient_shadowView.z);
        float padS = (2.599999904632568359375f * wScale) + 4.0f;
        float2 segMin = min(wpA, wpB) - padS.xx;
        float2 segMax = max(wpA, wpB) + padS.xx;
        bool _6894 = segMax.x >= ambient_dynShadowBounds.x;
        bool _6902;
        if (_6894)
        {
            _6902 = segMin.x <= ambient_dynShadowBounds.z;
        }
        else
        {
            _6902 = _6894;
        }
        bool _6910;
        if (_6902)
        {
            _6910 = segMax.y >= ambient_dynShadowBounds.y;
        }
        else
        {
            _6910 = _6902;
        }
        bool _6918;
        if (_6910)
        {
            _6918 = segMin.y <= ambient_dynShadowBounds.w;
        }
        else
        {
            _6918 = _6910;
        }
        hasSimInLampRay = _6918;
    }
    float lampChebRate = max(max(abs(outDir.x), abs(outDir.y)), 9.9999997473787516355514526367188e-05f);
    float r = rStart;
    float solidRun = 0.0f;
    float lit = 1.0f;
    float _7068;
    float _7421;
    float _7609;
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
        if ((hasVoxels && hasColBounds) && (!hasSimInLampRay))
        {
            float3 qStart = lampLot + (outDir * r);
            float3 param_3 = qStart;
            float3 param_4 = lampLot;
            bool param_5 = isFire;
            bool _6990 = lampSampleMode(param_3, param_4, param_5) == 1;
            bool _6996;
            if (_6990)
            {
                _6996 = qStart.x >= 0.0f;
            }
            else
            {
                _6996 = _6990;
            }
            bool _7002;
            if (_6996)
            {
                _7002 = qStart.y >= 0.0f;
            }
            else
            {
                _7002 = _6996;
            }
            bool _7010;
            if (_7002)
            {
                _7010 = qStart.x < lotSz.x;
            }
            else
            {
                _7010 = _7002;
            }
            bool _7018;
            if (_7010)
            {
                _7018 = qStart.y < lotSz.y;
            }
            else
            {
                _7018 = _7010;
            }
            if (_7018)
            {
                int2 cg0 = clamp(int2(floor(qStart.xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
                int y0 = vAoYBase + cg0.y;
                int m0 = int((voxelMap.Load(int3(int2(cg0.x, y0), 0)).w * 255.0f) + 0.5f);
                if (m0 == 0)
                {
                    int dCheb = int((voxelMap.Load(int3(int2(vAoSize + cg0.x, y0), 0)).w * 255.0f) + 0.5f);
                    if (dCheb >= 2)
                    {
                        _7068 = min(r + max(dr, (float(dCheb - 1) * 0.125f) / lampChebRate), rEnd);
                    }
                    else
                    {
                        _7068 = rNext;
                    }
                    r = _7068;
                    continue;
                }
            }
        }
        float rMid = r + (0.5f * stepLen);
        float3 q = lampLot + (outDir * rMid);
        float3 param_6 = q;
        float3 param_7 = lampLot;
        bool param_8 = isFire;
        int sampleMode = lampSampleMode(param_6, param_7, param_8);
        if (sampleMode != 0)
        {
            float2 texel = (q.xy + ambient_frame.w.xx) * ambient_frame.z;
            bool _7122 = all(bool2(texel.x >= 1.0f.xx.x, texel.y >= 1.0f.xx.y));
            bool _7131;
            if (_7122)
            {
                float2 _7128 = gridSize - 1.0f.xx;
                _7131 = all(bool2(texel.x <= _7128.x, texel.y <= _7128.y));
            }
            else
            {
                _7131 = _7122;
            }
            if (_7131)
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
                        bool _7208 = !hasColBounds;
                        bool _7232;
                        if (!_7208)
                        {
                            float2 param_9 = q.xy;
                            float param_10 = q.z - halfDz;
                            float param_11 = q.z + halfDz;
                            int param_12 = vAoSize;
                            int param_13 = vAoYBase;
                            float2 param_14 = lotSz;
                            _7232 = voxelColumnOverlap(param_9, param_10, param_11, param_12, param_13, param_14);
                        }
                        else
                        {
                            _7232 = _7208;
                        }
                        if (_7232)
                        {
                            float3 param_15 = q;
                            float3 param_16 = dQ;
                            float3 param_17 = coneU;
                            float3 param_18 = coneV;
                            float param_19 = rTiles;
                            float param_20 = pad;
                            float param_21 = kTop;
                            float param_22 = fade;
                            int2 param_23 = vSize;
                            int param_24 = vHalfH;
                            float param_25 = vTopMarginHalf;
                            int2 param_26 = vSliceMax;
                            float2 param_27 = lotSz;
                            float2 param_28 = invVSize;
                            float4 param_29 = laneLit;
                            stepHullCone4(param_15, param_16, param_17, param_18, param_19, param_20, param_21, param_22, param_23, param_24, param_25, param_26, param_27, param_28, param_29);
                            laneLit = param_29;
                        }
                    }
                    else
                    {
                        float3 qA = float3(lampLot.xy + (lampAzimuth * 0.4199999868869781494140625f), q.z);
                        float3 qB = float3(lampLot.xy - (lampAzimuth * 0.4199999868869781494140625f), q.z);
                        bool _7291 = !hasColBounds;
                        bool _7338;
                        if (!_7291)
                        {
                            float2 param_30 = qA.xy;
                            float param_31 = q.z - halfDz;
                            float param_32 = q.z + halfDz;
                            int param_33 = vAoSize;
                            int param_34 = vAoYBase;
                            float2 param_35 = lotSz;
                            bool _7314 = voxelColumnOverlap(param_30, param_31, param_32, param_33, param_34, param_35);
                            bool _7337;
                            if (_7314)
                            {
                                float2 param_36 = qB.xy;
                                float param_37 = q.z - halfDz;
                                float param_38 = q.z + halfDz;
                                int param_39 = vAoSize;
                                int param_40 = vAoYBase;
                                float2 param_41 = lotSz;
                                _7337 = voxelColumnOverlap(param_36, param_37, param_38, param_39, param_40, param_41);
                            }
                            else
                            {
                                _7337 = _7314;
                            }
                            _7338 = _7337;
                        }
                        else
                        {
                            _7338 = _7291;
                        }
                        if (_7338)
                        {
                            float4 litA = laneLit;
                            float4 litB = laneLit;
                            float3 param_42 = qA;
                            float3 param_43 = dQ;
                            float3 param_44 = coneU;
                            float3 param_45 = coneV;
                            float param_46 = rTiles;
                            float param_47 = pad;
                            float param_48 = kTop;
                            float param_49 = fade;
                            int2 param_50 = vSize;
                            int param_51 = vHalfH;
                            float param_52 = vTopMarginHalf;
                            int2 param_53 = vSliceMax;
                            float2 param_54 = lotSz;
                            float2 param_55 = invVSize;
                            float4 param_56 = litA;
                            stepHullCone4(param_42, param_43, param_44, param_45, param_46, param_47, param_48, param_49, param_50, param_51, param_52, param_53, param_54, param_55, param_56);
                            litA = param_56;
                            float3 param_57 = qB;
                            float3 param_58 = dQ;
                            float3 param_59 = coneU;
                            float3 param_60 = coneV;
                            float param_61 = rTiles;
                            float param_62 = pad;
                            float param_63 = kTop;
                            float param_64 = fade;
                            int2 param_65 = vSize;
                            int param_66 = vHalfH;
                            float param_67 = vTopMarginHalf;
                            int2 param_68 = vSliceMax;
                            float2 param_69 = lotSz;
                            float2 param_70 = invVSize;
                            float4 param_71 = litB;
                            stepHullCone4(param_57, param_58, param_59, param_60, param_61, param_62, param_63, param_64, param_65, param_66, param_67, param_68, param_69, param_70, param_71);
                            litB = param_71;
                            laneLit = max(litA, litB);
                        }
                    }
                    if (hasSimInLampRay && (sampleMode == 1))
                    {
                        if (onSim > 0.5f)
                        {
                            _7421 = smoothstep(0.4000000059604644775390625f, 0.64999997615814208984375f, dToReceiver);
                        }
                        else
                        {
                            _7421 = 1.0f;
                        }
                        float simLampGuard = _7421;
                        if (simLampGuard > 0.00999999977648258209228515625f)
                        {
                            float rSimPx = clamp(0.3499999940395355224609375f + ((isFire ? 2.400000095367431640625f : 1.75f) * coneFrac), 0.3499999940395355224609375f, 2.400000095367431640625f) * wScale;
                            float3 param_72 = q;
                            float3 param_73 = dQ;
                            float param_74 = 0.180000007152557373046875f;
                            float param_75 = rSimPx;
                            float2 param_76 = rayPerp;
                            float param_77 = fade * simLampGuard;
                            float2 param_78 = wSize;
                            float2 param_79 = simLaneLit;
                            stepSimCone2(param_72, param_73, param_74, param_75, param_76, param_77, param_78, param_79);
                            simLaneLit = param_79;
                        }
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
                    bool _7490 = sampleMode == 1;
                    bool _7498;
                    if (_7490)
                    {
                        _7498 = (onSim < 0.5f) || (dToReceiver > 0.449999988079071044921875f);
                    }
                    else
                    {
                        _7498 = _7490;
                    }
                    if (_7498)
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
                                _7609 = solidRun + stepLen;
                            }
                            else
                            {
                                _7609 = max(0.0f, solidRun - (2.0f * stepLen));
                            }
                            solidRun = _7609;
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
                        float3 param_80 = q;
                        float param_81 = spreadPx;
                        float2 param_82 = rayPerp;
                        float2 param_83 = rayDirPx;
                        float param_84 = keyPerPx;
                        float param_85 = shellDepth;
                        float param_86 = frontSoft;
                        float2 param_87 = diskJitter;
                        float2 seen = hiddenAtSoft(param_80, param_81, param_82, param_83, param_84, param_85, param_86, param_87);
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
    float3 _12103;
    if (tap.w > 0.0199999995529651641845703125f)
    {
        _12103 = tap.xyz / max(tap.w, 0.0500000007450580596923828125f).xxx;
    }
    else
    {
        _12103 = 0.0f.xxx;
    }
    return _12103;
}

float3 gatherRoomBounceGI(float3 here, float2 horizN, float2 nLotXY, float isVertical, float onFlatFloor, float onDynamicSim, int storiesCount)
{
    uint _12120_dummy_parameter;
    int2 bSize = int2(spvTextureSize(bounceMap, uint(0), _12120_dummy_parameter));
    bool _12123 = bSize.x <= 1;
    bool _12131;
    if (!_12123)
    {
        _12131 = ambient_skyExtra.w <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _12131 = _12123;
    }
    if (_12131)
    {
        return 0.0f.xxx;
    }
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _12144;
    if ((orient & 1) == 0)
    {
        _12144 = ambient_drift.zw;
    }
    else
    {
        _12144 = ambient_drift.wz;
    }
    float2 camLotSz = max(_12144, 1.0f.xx);
    bool2 _12161 = (length(horizN) > 0.1500000059604644775390625f).xx;
    float2 surfFwd = normalize(lerp(0.707106769084930419921875f.xx, float2(_12161.x ? horizN.x : 0.707106769084930419921875f.xx.x, _12161.y ? horizN.y : 0.707106769084930419921875f.xx.y), isVertical.xx));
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
    float2 _12311;
    float2 _12318;
    float2 _12325;
    float _12342;
    float _12349;
    float _12357;
    float _12365;
    for (int k = 0; k < 5; k++)
    {
        if (k == 0)
        {
            _12311 = off0;
        }
        else
        {
            if (k == 1)
            {
                _12318 = off1;
            }
            else
            {
                if (k == 2)
                {
                    _12325 = off2;
                }
                else
                {
                    bool2 _12334 = (k == 3).xx;
                    _12325 = float2(_12334.x ? off3.x : off4.x, _12334.y ? off3.y : off4.y);
                }
                _12318 = _12325;
            }
            _12311 = _12318;
        }
        float2 offK = _12311;
        if (k == 0)
        {
            _12342 = w0;
        }
        else
        {
            if (k == 1)
            {
                _12349 = w14.x;
            }
            else
            {
                if (k == 2)
                {
                    _12357 = w14.y;
                }
                else
                {
                    if (k == 3)
                    {
                        _12365 = w14.z;
                    }
                    else
                    {
                        _12365 = w14.w;
                    }
                    _12357 = _12365;
                }
                _12349 = _12357;
            }
            _12342 = _12349;
        }
        float wK = _12342;
        float2 qXY = probeXY + offK;
        bool _12383 = any(bool2(qXY.x < 0.0f.xx.x, qXY.y < 0.0f.xx.y));
        bool _12391;
        if (!_12383)
        {
            _12391 = any(bool2(qXY.x >= camLotSz.x, qXY.y >= camLotSz.y));
        }
        else
        {
            _12391 = _12383;
        }
        if (_12391)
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
    float3 _12446;
    if (wSum > 0.00999999977648258209228515625f)
    {
        _12446 = acc / wSum.xxx;
    }
    else
    {
        _12446 = 0.0f.xxx;
    }
    return _12446;
}

int maskAt(int2 at, int band)
{
    uint _854_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _854_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    bool _861 = at.x < 0;
    bool _868;
    if (!_861)
    {
        _868 = at.y < 0;
    }
    else
    {
        _868 = _861;
    }
    bool _877;
    if (!_868)
    {
        _877 = at.x >= size.x;
    }
    else
    {
        _877 = _868;
    }
    bool _885;
    if (!_877)
    {
        _885 = at.y >= bandH;
    }
    else
    {
        _885 = _877;
    }
    bool _888 = _885 || (band < 0);
    bool _899;
    if (!_888)
    {
        _899 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _899 = _888;
    }
    if (_899)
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
    float _2551;
    if (best > 9.9999997473787516355514526367188e-05f)
    {
        _2551 = clamp(bestFire / best, 0.0f, 1.0f);
    }
    else
    {
        _2551 = 0.0f;
    }
    return float2(clamp(best * 2.0f, 0.0f, 1.0f), _2551);
}

float2 windowSpillInfo(float3 here, float onGround)
{
    float2 at = here.xy + ambient_frame.w.xx;
    int2 cell = int2(floor(at));
    int2 param = cell;
    int param_1 = 0;
    float param_2 = here.z;
    float ground = floorAt(param, param_1, param_2);
    bool _2583 = onGround <= 0.5f;
    bool _2593;
    if (!_2583)
    {
        _2593 = here.z > ((ground + 2.9500000476837158203125f) - 0.100000001490116119384765625f);
    }
    else
    {
        _2593 = _2583;
    }
    bool _2602;
    if (!_2593)
    {
        int2 param_3 = cell;
        int param_4 = 0;
        _2602 = maskAt(param_3, param_4) >= 2;
    }
    else
    {
        _2602 = _2593;
    }
    if (_2602)
    {
        return 0.0f.xx;
    }
    float best = 0.0f;
    float3 source = 0.0f.xxx;
    float3 glass = 0.0f.xxx;
    int2 _2661;
    int2 _2668;
    for (int y = -3; y <= 3; y++)
    {
        for (int x = -3; x <= 3; x++)
        {
            int2 room = cell + int2(x, y);
            int2 param_5 = room;
            int param_6 = 0;
            int code = maskAt(param_5, param_6);
            bool _2639 = code < 2;
            bool _2646;
            if (!_2639)
            {
                _2646 = (code & 1) == 0;
            }
            else
            {
                _2646 = _2639;
            }
            if (_2646)
            {
                continue;
            }
            for (int d = 0; d < 4; d++)
            {
                if (d == 0)
                {
                    _2661 = int2(1, 0);
                }
                else
                {
                    if (d == 1)
                    {
                        _2668 = int2(-1, 0);
                    }
                    else
                    {
                        bool2 _2678 = (d == 2).xx;
                        _2668 = int2(_2678.x ? int2(0, 1).x : int2(0, -1).x, _2678.y ? int2(0, 1).y : int2(0, -1).y);
                    }
                    _2661 = _2668;
                }
                int2 _step = _2661;
                int2 param_7 = room + _step;
                int param_8 = 0;
                int outside = maskAt(param_7, param_8);
                bool _2690 = outside >= 2;
                bool _2697;
                if (!_2690)
                {
                    _2697 = (outside & 1) == 0;
                }
                else
                {
                    _2697 = _2690;
                }
                if (_2697)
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
    uint _2813_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _2813_dummy_parameter)));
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
    float2 _1364;
    if (orientation == 1)
    {
        _1364 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1378;
        if (orientation == 2)
        {
            _1378 = size - _point.xy;
        }
        else
        {
            float2 _1388;
            if (orientation == 3)
            {
                _1388 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1388 = _point.xy;
            }
            _1378 = _1388;
        }
        _1364 = _1378;
    }
    float2 source = _1364;
    bool _1408 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1416;
    if (!_1408)
    {
        _1416 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1416 = _1408;
    }
    if (_1416)
    {
        return 1.0f;
    }
    uint _1424_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1424_dummy_parameter));
    bool _1431 = mapSize.y >= (mapSize.x * 2);
    bool _1437;
    if (_1431)
    {
        _1437 = mapSize.x > 1;
    }
    else
    {
        _1437 = _1431;
    }
    bool hasBand1 = _1437;
    int2 _1440;
    if (hasBand1)
    {
        _1440 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1440 = mapSize;
    }
    int2 baseSize = _1440;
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
        bool _7903 = length(pT - pixel) < (0.699999988079071044921875f * rP);
        bool _7914;
        if (!_7903)
        {
            _7914 = length(pL - pR) < (0.75f * wP);
        }
        else
        {
            _7914 = _7903;
        }
        if (_7914)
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
        bool _7940 = qML.w < 0.25f;
        bool _7951;
        if (_7940)
        {
            _7951 = abs(qML.z - p0.z) < 14.0f;
        }
        else
        {
            _7951 = _7940;
        }
        bool _7957;
        if (_7951)
        {
            _7957 = qMR.w < 0.25f;
        }
        else
        {
            _7957 = _7951;
        }
        bool _7967;
        if (_7957)
        {
            _7967 = abs(qMR.z - p0.z) < 14.0f;
        }
        else
        {
            _7967 = _7957;
        }
        bool _7973;
        if (_7967)
        {
            _7973 = qT.w < 0.25f;
        }
        else
        {
            _7973 = _7967;
        }
        bool _7984;
        if (_7973)
        {
            _7984 = abs(qT.z - p0.z) < 22.0f;
        }
        else
        {
            _7984 = _7973;
        }
        bool _7990;
        if (_7984)
        {
            _7990 = qL.w < 0.25f;
        }
        else
        {
            _7990 = _7984;
        }
        bool _8000;
        if (_7990)
        {
            _8000 = abs(qL.z - p0.z) < 22.0f;
        }
        else
        {
            _8000 = _7990;
        }
        bool _8006;
        if (_8000)
        {
            _8006 = qR.w < 0.25f;
        }
        else
        {
            _8006 = _8000;
        }
        bool _8016;
        if (_8006)
        {
            _8016 = abs(qR.z - p0.z) < 22.0f;
        }
        else
        {
            _8016 = _8006;
        }
        bool _8027;
        if (_8016)
        {
            _8027 = abs(qL.z - qR.z) < 7.5f;
        }
        else
        {
            _8027 = _8016;
        }
        if (_8027)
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
                bool _8066 = (wFacing > 0.319999992847442626953125f) && (wFacing < 0.89999997615814208984375f);
                bool _8072;
                if (_8066)
                {
                    _8072 = nW.z > 0.3499999940395355224609375f;
                }
                else
                {
                    _8072 = _8066;
                }
                bool _8080;
                if (_8072)
                {
                    _8080 = abs(nW.x) > 0.1500000059604644775390625f;
                }
                else
                {
                    _8080 = _8072;
                }
                if (_8080)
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
            bool _8221 = any(bool2(pML_1.x < 0.5f.xx.x, pML_1.y < 0.5f.xx.y));
            bool _8229;
            if (!_8221)
            {
                _8229 = any(bool2(pML_1.x > maxPx.x, pML_1.y > maxPx.y));
            }
            else
            {
                _8229 = _8221;
            }
            bool _8236;
            if (!_8229)
            {
                _8236 = any(bool2(pMR_1.x < 0.5f.xx.x, pMR_1.y < 0.5f.xx.y));
            }
            else
            {
                _8236 = _8229;
            }
            bool _8244;
            if (!_8236)
            {
                _8244 = any(bool2(pMR_1.x > maxPx.x, pMR_1.y > maxPx.y));
            }
            else
            {
                _8244 = _8236;
            }
            bool _8251;
            if (!_8244)
            {
                _8251 = any(bool2(pT_1.x < 0.5f.xx.x, pT_1.y < 0.5f.xx.y));
            }
            else
            {
                _8251 = _8244;
            }
            bool _8259;
            if (!_8251)
            {
                _8259 = any(bool2(pT_1.x > maxPx.x, pT_1.y > maxPx.y));
            }
            else
            {
                _8259 = _8251;
            }
            bool _8266;
            if (!_8259)
            {
                _8266 = any(bool2(pL_1.x < 0.5f.xx.x, pL_1.y < 0.5f.xx.y));
            }
            else
            {
                _8266 = _8259;
            }
            bool _8274;
            if (!_8266)
            {
                _8274 = any(bool2(pL_1.x > maxPx.x, pL_1.y > maxPx.y));
            }
            else
            {
                _8274 = _8266;
            }
            bool _8281;
            if (!_8274)
            {
                _8281 = any(bool2(pR_1.x < 0.5f.xx.x, pR_1.y < 0.5f.xx.y));
            }
            else
            {
                _8281 = _8274;
            }
            bool _8289;
            if (!_8281)
            {
                _8289 = any(bool2(pR_1.x > maxPx.x, pR_1.y > maxPx.y));
            }
            else
            {
                _8289 = _8281;
            }
            if (_8289)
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
            bool _8315 = qML_1.w < 0.25f;
            bool _8326;
            if (_8315)
            {
                _8326 = abs(qML_1.z - p0.z) < 28.0f;
            }
            else
            {
                _8326 = _8315;
            }
            bool _8332;
            if (_8326)
            {
                _8332 = qMR_1.w < 0.25f;
            }
            else
            {
                _8332 = _8326;
            }
            bool _8342;
            if (_8332)
            {
                _8342 = abs(qMR_1.z - p0.z) < 28.0f;
            }
            else
            {
                _8342 = _8332;
            }
            bool _8348;
            if (_8342)
            {
                _8348 = qT_1.w < 0.25f;
            }
            else
            {
                _8348 = _8342;
            }
            bool _8359;
            if (_8348)
            {
                _8359 = abs(qT_1.z - p0.z) < 48.0f;
            }
            else
            {
                _8359 = _8348;
            }
            bool _8365;
            if (_8359)
            {
                _8365 = qL_1.w < 0.25f;
            }
            else
            {
                _8365 = _8359;
            }
            bool _8375;
            if (_8365)
            {
                _8375 = abs(qL_1.z - p0.z) < 48.0f;
            }
            else
            {
                _8375 = _8365;
            }
            bool _8381;
            if (_8375)
            {
                _8381 = qR_1.w < 0.25f;
            }
            else
            {
                _8381 = _8375;
            }
            bool _8391;
            if (_8381)
            {
                _8391 = abs(qR_1.z - p0.z) < 48.0f;
            }
            else
            {
                _8391 = _8381;
            }
            bool _8401;
            if (_8391)
            {
                _8401 = abs(qL_1.z - qR_1.z) < 20.0f;
            }
            else
            {
                _8401 = _8391;
            }
            if (_8401)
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
                    bool _8437 = wFacing_1 >= 0.920000016689300537109375f;
                    bool _8443;
                    if (_8437)
                    {
                        _8443 = nW_1.z > 0.3499999940395355224609375f;
                    }
                    else
                    {
                        _8443 = _8437;
                    }
                    if (_8443)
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
    float2 _1311;
    if (orientation == 1)
    {
        _1311 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _1325;
        if (orientation == 2)
        {
            _1325 = size - camera;
        }
        else
        {
            float2 _1334;
            if (orientation == 3)
            {
                _1334 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _1334 = camera;
            }
            _1325 = _1334;
        }
        _1311 = _1325;
    }
    return _1311;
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

void frag_main()
{
    float _12831;
    if (ambient_extent.w > 0.5f)
    {
        _12831 = ambient_extent.w;
    }
    else
    {
        _12831 = 1.0f;
    }
    float ambScale = _12831;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _12854 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _12865;
    if (!_12854)
    {
        _12865 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _12865 = _12854;
    }
    if (_12865)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 pixel = float2(fullPx) + 0.5f.xx;
    float2 param_2 = pixel;
    float4 centre = positionAt(param_2);
    bool _12898 = centre.w > 0.25f;
    bool _12904;
    if (_12898)
    {
        _12904 = centre.w < 0.75f;
    }
    else
    {
        _12904 = _12898;
    }
    bool _12918;
    if (_12904)
    {
        _12918 = int((builtSurfaceMap.Load(int3(int2(pixel), 0)).w * 4.0f) + 0.5f) == 2;
    }
    else
    {
        _12918 = _12904;
    }
    bool builtMeshFace = _12918;
    if (centre.w > 0.75f)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    float scale = ambient_view.z;
    uint _12932_dummy_parameter;
    float4 _12935;
    if (int2(spvTextureSize(liftMap, uint(0), _12932_dummy_parameter)).x > 1)
    {
        _12935 = liftMap.Load(int3(fullPx, 0));
    }
    else
    {
        _12935 = 0.0f.xxxx;
    }
    float4 lift = _12935;
    bool onSnow = lift.z > 0.5f;
    float _12951;
    if (builtMeshFace)
    {
        _12951 = groundMap.Load(int3(fullPx, 0)).x - (0.0030000000260770320892333984375f * ambient_view.w);
    }
    else
    {
        float _12965;
        if (onSnow)
        {
            _12965 = depthMap.Load(int3(fullPx, 0)).x;
        }
        else
        {
            int2 param_3 = fullPx;
            float param_4 = depthMap.Load(int3(fullPx, 0)).x;
            float param_5 = scale;
            int2 param_6 = limitPx;
            _12965 = closeSpritePinholesDepth(param_3, param_4, param_5, param_6);
        }
        _12951 = _12965;
    }
    float closedCentreDepth = _12951;
    if (closedCentreDepth < 1.0f)
    {
        centre.z = ((0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f) * 27.7128124237060546875f;
        centre.w = 0.0f;
    }
    float3 p = centre.xyz;
    float3 pSmooth = p;
    bool hasVertGrad = true;
    bool isSprite = centre.w < 0.25f;
    float _13011;
    if (isSprite)
    {
        _13011 = clamp(2.599999904632568359375f * scale, max(2.599999904632568359375f, ambScale * 1.35000002384185791015625f), max(5.5f, 2.599999904632568359375f * scale));
    }
    else
    {
        _13011 = clamp(1.75f * scale, max(1.75f, ambScale), max(4.0f, 1.75f * scale));
    }
    float _step = _13011;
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
    bool _13086 = leftP.w < 0.75f;
    bool _13094;
    if (_13086)
    {
        _13094 = (leftP.w < 0.25f) == isSprite;
    }
    else
    {
        _13094 = _13086;
    }
    bool _13105;
    if (_13094)
    {
        _13105 = abs(p.z - left.z) < maxCont;
    }
    else
    {
        _13105 = _13094;
    }
    bool lOk = _13105;
    bool _13109 = rightP.w < 0.75f;
    bool _13117;
    if (_13109)
    {
        _13117 = (rightP.w < 0.25f) == isSprite;
    }
    else
    {
        _13117 = _13109;
    }
    bool _13128;
    if (_13117)
    {
        _13128 = abs(right.z - p.z) < maxCont;
    }
    else
    {
        _13128 = _13117;
    }
    bool rOk = _13128;
    bool _13132 = upP.w < 0.75f;
    bool _13140;
    if (_13132)
    {
        _13140 = (upP.w < 0.25f) == isSprite;
    }
    else
    {
        _13140 = _13132;
    }
    bool _13151;
    if (_13140)
    {
        _13151 = abs(p.z - up.z) < maxCont;
    }
    else
    {
        _13151 = _13140;
    }
    bool uOk = _13151;
    bool _13155 = downP.w < 0.75f;
    bool _13163;
    if (_13155)
    {
        _13163 = (downP.w < 0.25f) == isSprite;
    }
    else
    {
        _13163 = _13155;
    }
    bool _13174;
    if (_13163)
    {
        _13174 = abs(down.z - p.z) < maxCont;
    }
    else
    {
        _13174 = _13163;
    }
    bool dOk = _13174;
    float creaseTol = max(2.2000000476837158203125f, (0.550000011920928955078125f * _step) / max(scale, 0.25f));
    float dLx = p.z - left.z;
    float dRx = right.z - p.z;
    float dUy = p.z - up.z;
    float dDy = down.z - p.z;
    bool _13210 = lOk && rOk;
    bool _13219;
    if (_13210)
    {
        _13219 = abs(dRx - dLx) < creaseTol;
    }
    else
    {
        _13219 = _13210;
    }
    bool _13227;
    if (_13219)
    {
        _13227 = (dRx * dLx) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _13227 = _13219;
    }
    bool xSmooth = _13227;
    bool _13231 = uOk && dOk;
    bool _13240;
    if (_13231)
    {
        _13240 = abs(dDy - dUy) < creaseTol;
    }
    else
    {
        _13240 = _13231;
    }
    bool _13247;
    if (_13240)
    {
        _13247 = (dDy * dUy) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _13247 = _13240;
    }
    bool ySmooth = _13247;
    float dxSpan = _step;
    float dySpan = _step;
    float3 _13254;
    if (xSmooth)
    {
        _13254 = (right - left) * 0.5f;
    }
    else
    {
        float3 _13263;
        if (lOk)
        {
            _13263 = p - left;
        }
        else
        {
            float3 _13271;
            if (rOk)
            {
                _13271 = right - p;
            }
            else
            {
                _13271 = float3(_step / max(scale, 0.25f), 0.0f, 0.0f);
            }
            _13263 = _13271;
        }
        _13254 = _13263;
    }
    float3 dx = _13254;
    float3 _13288;
    if (ySmooth)
    {
        _13288 = (down - up) * 0.5f;
    }
    else
    {
        float3 _13297;
        if (uOk)
        {
            _13297 = p - up;
        }
        else
        {
            float3 _13305;
            if (dOk)
            {
                _13305 = down - p;
            }
            else
            {
                _13305 = float3(0.0f, _step / max(scale, 0.25f), 0.0f);
            }
            _13297 = _13305;
        }
        _13288 = _13297;
    }
    float3 dy = _13288;
    float fineStep = max(1.0f, ambScale);
    bool _13327 = (!lOk) && (!rOk);
    bool _13334;
    if (_13327)
    {
        _13334 = _step > (fineStep + 0.5f);
    }
    else
    {
        _13334 = _13327;
    }
    if (_13334)
    {
        float fineMaxCont = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_11 = pixel - float2(fineStep, 0.0f);
        float4 lfP = positionAt(param_11);
        float2 param_12 = pixel + float2(fineStep, 0.0f);
        float4 rfP = positionAt(param_12);
        bool _13362 = lfP.w < 0.75f;
        bool _13370;
        if (_13362)
        {
            _13370 = (lfP.w < 0.25f) == isSprite;
        }
        else
        {
            _13370 = _13362;
        }
        bool _13381;
        if (_13370)
        {
            _13381 = abs(p.z - lfP.z) < fineMaxCont;
        }
        else
        {
            _13381 = _13370;
        }
        bool lfOk = _13381;
        bool _13385 = rfP.w < 0.75f;
        bool _13393;
        if (_13385)
        {
            _13393 = (rfP.w < 0.25f) == isSprite;
        }
        else
        {
            _13393 = _13385;
        }
        bool _13404;
        if (_13393)
        {
            _13404 = abs(rfP.z - p.z) < fineMaxCont;
        }
        else
        {
            _13404 = _13393;
        }
        bool rfOk = _13404;
        if (lfOk || rfOk)
        {
            dxSpan = fineStep;
            float3 _13414;
            if (lfOk && rfOk)
            {
                _13414 = (rfP.xyz - lfP.xyz) * 0.5f;
            }
            else
            {
                float3 _13425;
                if (lfOk)
                {
                    _13425 = p - lfP.xyz;
                }
                else
                {
                    _13425 = rfP.xyz - p;
                }
                _13414 = _13425;
            }
            dx = _13414;
        }
    }
    hasVertGrad = uOk || dOk;
    bool _13446 = (!uOk) && (!dOk);
    bool _13453;
    if (_13446)
    {
        _13453 = _step > (fineStep + 0.5f);
    }
    else
    {
        _13453 = _13446;
    }
    if (_13453)
    {
        float fineMaxCont_1 = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_13 = pixel - float2(0.0f, fineStep);
        float4 ufP = positionAt(param_13);
        float2 param_14 = pixel + float2(0.0f, fineStep);
        float4 dfP = positionAt(param_14);
        bool _13480 = ufP.w < 0.75f;
        bool _13488;
        if (_13480)
        {
            _13488 = (ufP.w < 0.25f) == isSprite;
        }
        else
        {
            _13488 = _13480;
        }
        bool _13499;
        if (_13488)
        {
            _13499 = abs(p.z - ufP.z) < fineMaxCont_1;
        }
        else
        {
            _13499 = _13488;
        }
        bool ufOk = _13499;
        bool _13503 = dfP.w < 0.75f;
        bool _13511;
        if (_13503)
        {
            _13511 = (dfP.w < 0.25f) == isSprite;
        }
        else
        {
            _13511 = _13503;
        }
        bool _13522;
        if (_13511)
        {
            _13522 = abs(dfP.z - p.z) < fineMaxCont_1;
        }
        else
        {
            _13522 = _13511;
        }
        bool dfOk = _13522;
        hasVertGrad = ufOk || dfOk;
        if (hasVertGrad)
        {
            dySpan = fineStep;
            float3 _13533;
            if (ufOk && dfOk)
            {
                _13533 = (dfP.xyz - ufP.xyz) * 0.5f;
            }
            else
            {
                float3 _13544;
                if (ufOk)
                {
                    _13544 = p - ufP.xyz;
                }
                else
                {
                    _13544 = dfP.xyz - p;
                }
                _13533 = _13544;
            }
            dy = _13533;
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
        bool _13619;
        if (lOk)
        {
            _13619 = l2P.w < 0.25f;
        }
        else
        {
            _13619 = lOk;
        }
        bool _13630;
        if (_13619)
        {
            _13630 = abs(left.z - l2.z) < maxCont;
        }
        else
        {
            _13630 = _13619;
        }
        bool _13641;
        if (_13630)
        {
            _13641 = abs(p.z - l2.z) < maxCont2;
        }
        else
        {
            _13641 = _13630;
        }
        bool _13658;
        if (_13641)
        {
            _13658 = abs((p.z - left.z) - (left.z - l2.z)) < creaseTol;
        }
        else
        {
            _13658 = _13641;
        }
        bool l2Ok = _13658;
        bool _13666;
        if (rOk)
        {
            _13666 = r2P.w < 0.25f;
        }
        else
        {
            _13666 = rOk;
        }
        bool _13677;
        if (_13666)
        {
            _13677 = abs(r2.z - right.z) < maxCont;
        }
        else
        {
            _13677 = _13666;
        }
        bool _13688;
        if (_13677)
        {
            _13688 = abs(r2.z - p.z) < maxCont2;
        }
        else
        {
            _13688 = _13677;
        }
        bool _13705;
        if (_13688)
        {
            _13705 = abs((r2.z - right.z) - (right.z - p.z)) < creaseTol;
        }
        else
        {
            _13705 = _13688;
        }
        bool r2Ok = _13705;
        bool _13713;
        if (uOk)
        {
            _13713 = u2P.w < 0.25f;
        }
        else
        {
            _13713 = uOk;
        }
        bool _13724;
        if (_13713)
        {
            _13724 = abs(up.z - u2.z) < maxCont;
        }
        else
        {
            _13724 = _13713;
        }
        bool _13735;
        if (_13724)
        {
            _13735 = abs(p.z - u2.z) < maxCont2;
        }
        else
        {
            _13735 = _13724;
        }
        bool _13752;
        if (_13735)
        {
            _13752 = abs((p.z - up.z) - (up.z - u2.z)) < creaseTol;
        }
        else
        {
            _13752 = _13735;
        }
        bool u2Ok = _13752;
        bool _13760;
        if (dOk)
        {
            _13760 = d2P.w < 0.25f;
        }
        else
        {
            _13760 = dOk;
        }
        bool _13771;
        if (_13760)
        {
            _13771 = abs(d2.z - down.z) < maxCont;
        }
        else
        {
            _13771 = _13760;
        }
        bool _13782;
        if (_13771)
        {
            _13782 = abs(d2.z - p.z) < maxCont2;
        }
        else
        {
            _13782 = _13771;
        }
        bool _13799;
        if (_13782)
        {
            _13799 = abs((d2.z - down.z) - (down.z - p.z)) < creaseTol;
        }
        else
        {
            _13799 = _13782;
        }
        bool d2Ok = _13799;
        if ((xSmooth && l2Ok) && r2Ok)
        {
            dx = (r2 - l2) * 0.25f;
        }
        else
        {
            if (((!xSmooth) && lOk) && rOk)
            {
                float _13822;
                if (l2Ok)
                {
                    _13822 = abs((p.z - left.z) - (left.z - l2.z));
                }
                else
                {
                    _13822 = 10000.0f;
                }
                float errL = _13822;
                float _13842;
                if (r2Ok)
                {
                    _13842 = abs((r2.z - right.z) - (right.z - p.z));
                }
                else
                {
                    _13842 = 10000.0f;
                }
                float errR = _13842;
                float3 _13862;
                if (errR < errL)
                {
                    float3 _13866;
                    if (r2Ok)
                    {
                        _13866 = (r2 - p) * 0.5f;
                    }
                    else
                    {
                        _13866 = right - p;
                    }
                    _13862 = _13866;
                }
                else
                {
                    float3 _13880;
                    if (l2Ok)
                    {
                        _13880 = (p - l2) * 0.5f;
                    }
                    else
                    {
                        _13880 = p - left;
                    }
                    _13862 = _13880;
                }
                dx = _13862;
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
                float _13915;
                if (u2Ok)
                {
                    _13915 = abs((p.z - up.z) - (up.z - u2.z));
                }
                else
                {
                    _13915 = 10000.0f;
                }
                float errU = _13915;
                float _13934;
                if (d2Ok)
                {
                    _13934 = abs((d2.z - down.z) - (down.z - p.z));
                }
                else
                {
                    _13934 = 10000.0f;
                }
                float errD = _13934;
                float3 _13954;
                if (errD < errU)
                {
                    float3 _13958;
                    if (d2Ok)
                    {
                        _13958 = (d2 - p) * 0.5f;
                    }
                    else
                    {
                        _13958 = down - p;
                    }
                    _13954 = _13958;
                }
                else
                {
                    float3 _13972;
                    if (u2Ok)
                    {
                        _13972 = (p - u2) * 0.5f;
                    }
                    else
                    {
                        _13972 = p - up;
                    }
                    _13954 = _13972;
                }
                dy = _13954;
            }
        }
        float zSum = p.z * 2.0f;
        float zW = 2.0f;
        bool _13997;
        if (lOk)
        {
            _13997 = xSmooth || (!rOk);
        }
        else
        {
            _13997 = lOk;
        }
        bool _14007;
        if (_13997)
        {
            _14007 = abs(left.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _14007 = _13997;
        }
        if (_14007)
        {
            zSum += left.z;
            zW += 1.0f;
        }
        bool _14023;
        if (rOk)
        {
            _14023 = xSmooth || (!lOk);
        }
        else
        {
            _14023 = rOk;
        }
        bool _14033;
        if (_14023)
        {
            _14033 = abs(right.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _14033 = _14023;
        }
        if (_14033)
        {
            zSum += right.z;
            zW += 1.0f;
        }
        bool _14049;
        if (uOk)
        {
            _14049 = ySmooth || (!dOk);
        }
        else
        {
            _14049 = uOk;
        }
        bool _14059;
        if (_14049)
        {
            _14059 = abs(up.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _14059 = _14049;
        }
        if (_14059)
        {
            zSum += up.z;
            zW += 1.0f;
        }
        bool _14075;
        if (dOk)
        {
            _14075 = ySmooth || (!uOk);
        }
        else
        {
            _14075 = dOk;
        }
        bool _14085;
        if (_14075)
        {
            _14085 = abs(down.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _14085 = _14075;
        }
        if (_14085)
        {
            zSum += down.z;
            zW += 1.0f;
        }
        bool _14096 = xSmooth && l2Ok;
        bool _14107;
        if (_14096)
        {
            _14107 = abs(l2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _14107 = _14096;
        }
        if (_14107)
        {
            zSum += (l2.z * 0.5f);
            zW += 0.5f;
        }
        bool _14119 = xSmooth && r2Ok;
        bool _14129;
        if (_14119)
        {
            _14129 = abs(r2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _14129 = _14119;
        }
        if (_14129)
        {
            zSum += (r2.z * 0.5f);
            zW += 0.5f;
        }
        bool _14141 = ySmooth && u2Ok;
        bool _14151;
        if (_14141)
        {
            _14151 = abs(u2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _14151 = _14141;
        }
        if (_14151)
        {
            zSum += (u2.z * 0.5f);
            zW += 0.5f;
        }
        bool _14163 = ySmooth && d2Ok;
        bool _14173;
        if (_14163)
        {
            _14173 = abs(d2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _14173 = _14163;
        }
        if (_14173)
        {
            zSum += (d2.z * 0.5f);
            zW += 0.5f;
        }
        pSmooth.z = zSum / zW;
    }
    float3 rawCross = cross(dy, dx);
    float rawLen = length(rawCross);
    float3 _14197;
    if (rawLen > 9.9999997473787516355514526367188e-06f)
    {
        _14197 = rawCross / rawLen.xxx;
    }
    else
    {
        _14197 = float3(0.0f, 0.0f, 1.0f);
    }
    float3 n = _14197;
    if (n.z < 0.0f)
    {
        n = -n;
    }
    float3 nSurf = n;
    float gradJump = max(abs(dx.z) / max(dxSpan / scale, 0.5f), abs(dy.z) / max(dySpan / scale, 0.5f));
    float3 _14237;
    if (centre.w > 0.25f)
    {
        _14237 = n;
    }
    else
    {
        _14237 = normalize(lerp(n, float3(0.0f, 0.0f, 1.0f), 0.25f.xxx));
    }
    float3 normal = _14237;
    uint _14250_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _14250_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    int _14257;
    if (hasVoxels)
    {
        int2 param_19 = vSize;
        _14257 = voxelAoRows(param_19);
    }
    else
    {
        _14257 = 1;
    }
    int vAoRows = _14257;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _14284 = hasVoxels && (vAoSize > 0);
    bool _14293;
    if (_14284)
    {
        _14293 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _14293 = _14284;
    }
    bool hasColBounds = _14293;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    bool _14314 = centre.w < 0.25f;
    bool _14323;
    if (_14314)
    {
        uint _14320_dummy_parameter;
        _14323 = int2(spvTextureSize(simMaskMap, uint(0), _14320_dummy_parameter)).x > 1;
    }
    else
    {
        _14323 = _14314;
    }
    float _14324;
    if (_14323)
    {
        _14324 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x;
    }
    else
    {
        _14324 = 0.0f;
    }
    float simMaskVal = _14324;
    float onAvatarMask = smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, simMaskVal);
    float occlusion = 1.0f;
    float3 bentNormal = normal;
    bool hasObjectGTAO = false;
    bool worldSpaceAO = true;
    float _14349;
    if (centre.w < 0.25f)
    {
        _14349 = (0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f;
    }
    else
    {
        _14349 = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
    }
    float key = _14349;
    float2 param_20 = p.xy;
    float param_21 = key;
    bool param_22 = centre.w > 0.25f;
    float2 param_23 = ambient_frame.xy;
    float3 here = lotPoint(param_20, param_21, param_22, param_23);
    float riseHere;
    if (centre.w > 0.25f)
    {
        riseHere = 0.0f;
    }
    else
    {
        bool _14391 = ambient_sunLot.w > 0.0f;
        bool _14399;
        if (_14391)
        {
            uint _14396_dummy_parameter;
            _14399 = int2(spvTextureSize(overheadMap, uint(0), _14396_dummy_parameter)).x > 1;
        }
        else
        {
            _14399 = _14391;
        }
        if (_14399)
        {
            float2 param_24 = pixel;
            float gAtHere = groundAt(param_24);
            float _14409;
            if (gAtHere > (-10000.0f))
            {
                float2 param_25 = p.xy;
                float param_26 = gAtHere / 27.7128124237060546875f;
                bool param_27 = true;
                float2 param_28 = ambient_frame.xy;
                _14409 = lotPoint(param_25, param_26, param_27, param_28).z;
            }
            else
            {
                float2 param_29 = here.xy;
                float param_30 = ambient_contact.w;
                _14409 = terrainBaseClamped(param_29, param_30);
            }
            float fallbackBaseZ = _14409;
            float2 param_31 = here.xy;
            float param_32 = fallbackBaseZ;
            float groundBaseZ = terrainBaseAt(param_31, param_32);
            riseHere = max(0.0f, here.z - groundBaseZ) * 40.0f;
        }
        else
        {
            float2 param_33 = pixel;
            bool _14451 = groundAt(param_33) < (-10000.0f);
            bool _14460;
            if (!_14451)
            {
                float2 param_34 = pixel + float2(0.0f, 4.0f);
                _14460 = groundAt(param_34) < (-10000.0f);
            }
            else
            {
                _14460 = _14451;
            }
            float _14461;
            if (_14460)
            {
                _14461 = max(20.0f, (here.z - ambient_contact.w) * 40.0f);
            }
            else
            {
                float2 param_35 = pixel;
                float param_36 = p.z;
                _14461 = riseAt(param_35, param_36);
            }
            riseHere = _14461;
        }
    }
    float _14489;
    if ((centre.w > 0.25f) || (riseHere >= 6.0f))
    {
        _14489 = 1.0f;
    }
    else
    {
        float2 param_37 = pixel;
        float param_38 = here.z;
        float param_39 = scale;
        _14489 = spriteFlatness(param_37, param_38, param_39);
    }
    float onGround = (1.0f - smoothstep(2.0f, 6.0f, riseHere)) * _14489;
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
    int2 param_40 = hereCell;
    int param_41 = 0;
    float param_42 = here.z;
    float hereBase0 = floorAt(param_40, param_41, param_42);
    int candUpperRow = clamp(int(floor(((here.z - hereBase0) / 2.9500000476837158203125f) + 0.5f)), 1, max(1, (storiesCount - 1)));
    float _14553;
    if (candUpperRow < storiesCount)
    {
        int2 param_43 = hereCell;
        int param_44 = candUpperRow;
        float param_45 = -100.0f;
        _14553 = floorAt(param_43, param_44, param_45);
    }
    else
    {
        _14553 = -100.0f;
    }
    float floor2Z = _14553;
    float _14569;
    if (floor2Z > (-50.0f))
    {
        _14569 = (1.0f - smoothstep(0.07999999821186065673828125f, 0.2199999988079071044921875f, abs(here.z - floor2Z))) * smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _14569 = 0.0f;
    }
    float onLevel2Floor = _14569;
    float _14588;
    if (floor2Z > (-50.0f))
    {
        _14588 = floor2Z;
    }
    else
    {
        float _14596;
        if (candUpperRow < storiesCount)
        {
            _14596 = hereBase0 + (float(candUpperRow) * 2.9500000476837158203125f);
        }
        else
        {
            _14596 = -100.0f;
        }
        _14588 = _14596;
    }
    float seamZ = _14588;
    float rimKeyShift = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f))) * 0.100000001490116119384765625f;
    float4 built = builtSurfaceMap.Load(int3(int2(pixel), 0));
    int _14625;
    if ((centre.w < 0.25f) && (!onSnow))
    {
        _14625 = int((built.w * 4.0f) + 0.5f);
    }
    else
    {
        _14625 = 0;
    }
    int builtKind = _14625;
    bool _14637 = builtKind == 1;
    bool _14646;
    if (_14637)
    {
        int2 param_46 = hereCell;
        int param_47 = 1;
        int param_48 = 0;
        _14646 = maskCatAt(param_46, param_47, param_48) != 0;
    }
    else
    {
        _14646 = _14637;
    }
    bool _14655;
    if (_14646)
    {
        _14655 = abs(here.z - hereBase0) < 0.1500000059604644775390625f;
    }
    else
    {
        _14655 = _14646;
    }
    float _14656;
    if (_14655)
    {
        _14656 = smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _14656 = 0.0f;
    }
    float onRaisedFloor = _14656;
    onGround = max(onGround, onRaisedFloor);
    float slabRim = 0.0f;
    float slabDz = 0.0f;
    bool _14676 = ((builtKind == 0) || (builtKind == 1)) && (!onSnow);
    bool _14682;
    if (_14676)
    {
        _14682 = centre.w < 0.25f;
    }
    else
    {
        _14682 = _14676;
    }
    bool _14685 = _14682 && (seamZ > (-50.0f));
    bool _14693;
    if (_14685)
    {
        _14693 = here.z >= (seamZ - 0.0599999986588954925537109375f);
    }
    else
    {
        _14693 = _14685;
    }
    bool _14701;
    if (_14693)
    {
        _14701 = here.z <= (seamZ + 0.23999999463558197021484375f);
    }
    else
    {
        _14701 = _14693;
    }
    if (_14701)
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
            float _14788 = matchArchWall(param_54, param_55, param_56, param_57, param_58, param_59);
            float3 tmpPos = param_58;
            float2 tmpN = param_59;
            float rimWall = _14788;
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
    uint _14808_dummy_parameter;
    bool _14815 = ((int2(spvTextureSize(simMaskMap, uint(0), _14808_dummy_parameter)).x <= 1) && (onDynamicSim < 0.9900000095367431640625f)) && hasVoxels;
    bool _14821;
    if (_14815)
    {
        _14821 = ambient_shadowView.w > 0.5f;
    }
    else
    {
        _14821 = _14815;
    }
    bool _14827;
    if (_14821)
    {
        _14827 = centre.w < 0.25f;
    }
    else
    {
        _14827 = _14821;
    }
    if (_14827)
    {
        float2 wpSelf = ambient_shadowView.xy + (p.xy * ambient_shadowView.z);
        bool _14844 = wpSelf.x >= ambient_dynShadowBounds.x;
        bool _14852;
        if (_14844)
        {
            _14852 = wpSelf.y >= ambient_dynShadowBounds.y;
        }
        else
        {
            _14852 = _14844;
        }
        bool _14860;
        if (_14852)
        {
            _14860 = wpSelf.x <= ambient_dynShadowBounds.z;
        }
        else
        {
            _14860 = _14852;
        }
        bool _14868;
        if (_14860)
        {
            _14868 = wpSelf.y <= ambient_dynShadowBounds.w;
        }
        else
        {
            _14868 = _14860;
        }
        if (_14868)
        {
            uint _14874_dummy_parameter;
            float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _14874_dummy_parameter)));
            bool _14878 = all(bool2(wpSelf.x >= 0.0f.xx.x, wpSelf.y >= 0.0f.xx.y));
            bool _14885;
            if (_14878)
            {
                _14885 = all(bool2(wpSelf.x < wSize.x, wpSelf.y < wSize.y));
            }
            else
            {
                _14885 = _14878;
            }
            if (_14885)
            {
                float wSelf = worldDepthMap.Load(int3(clamp(int2(floor(wpSelf)), int2(0, 0), int2(wSize) - int2(1, 1)), 0)).x;
                bool _14902 = wSelf < 0.99989998340606689453125f;
                bool _14912;
                if (_14902)
                {
                    _14912 = abs(((0.62000000476837158203125f - wSelf) / 0.0030000000260770320892333984375f) - key) < 0.07999999821186065673828125f;
                }
                else
                {
                    _14912 = _14902;
                }
                if (_14912)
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
        float2 param_60 = p.xy;
        float param_61 = key;
        float2 param_62 = matchedWallN;
        matchedWallPos = builtWallPoint(param_60, param_61, param_62);
        archWallMatch = 1.0f;
    }
    else
    {
        bool _14947 = builtKind == 0;
        bool _14956;
        if (!_14947)
        {
            _14956 = (builtKind == 1) && (slabRim > 0.5f);
        }
        else
        {
            _14956 = _14947;
        }
        bool _14961 = (_14956 && worldSpaceAO) && (!onSnow);
        bool _14967;
        if (_14961)
        {
            _14967 = centre.w < 0.25f;
        }
        else
        {
            _14967 = _14961;
        }
        if (((_14967 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f))
        {
            float _14984;
            if (hasVertGrad && (slabRim < 0.5f))
            {
                _14984 = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
            }
            else
            {
                _14984 = 0.0f;
            }
            float upCheck = _14984;
            float wallStoryRel = max(0.0f, (here.z - hereBase0) - (floor(max(0.0f, (here.z - hereBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f) * 2.9500000476837158203125f));
            float midWallBand = smoothstep(0.4600000083446502685546875f, 0.60000002384185791015625f, wallStoryRel) * (1.0f - smoothstep(2.6700000762939453125f, 2.809999942779541015625f, wallStoryRel));
            float upLo = lerp(0.2800000011920928955078125f, 0.560000002384185791015625f, midWallBand);
            float upHi = lerp(0.439999997615814208984375f, 0.7200000286102294921875f, midWallBand);
            if (upCheck < upHi)
            {
                float wallKey = key - (slabRim * rimKeyShift);
                float _15049;
                if (slabRim > 0.5f)
                {
                    _15049 = 0.0f;
                }
                else
                {
                    _15049 = nSurf.x;
                }
                float3 param_63 = here + float3(0.0f, 0.0f, slabDz);
                float2 param_64 = p.xy - float2(0.0f, 40.0f * slabDz);
                float param_65 = wallKey + (0.800000011920928955078125f * slabDz);
                float param_66 = _15049;
                float3 param_67;
                float2 param_68;
                float _15062 = matchArchWall(param_63, param_64, param_65, param_66, param_67, param_68);
                matchedWallPos = param_67;
                matchedWallN = param_68;
                archWallMatch = _15062;
                if (archWallMatch > 0.001000000047497451305389404296875f)
                {
                    if (slabRim > 0.5f)
                    {
                        matchedWallPos.z = here.z;
                    }
                    archWallMatch *= (1.0f - smoothstep(upLo, upHi, upCheck));
                    float _15086;
                    if (slabRim > 0.5f)
                    {
                        _15086 = 0.0f;
                    }
                    else
                    {
                        _15086 = smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, dot(here.xy - matchedWallPos.xy, matchedWallN));
                    }
                    float frontOfWall = _15086;
                    if (hasVoxels && (frontOfWall > 0.001000000047497451305389404296875f))
                    {
                        float3 param_69 = here;
                        int2 param_70 = vSize;
                        int param_71 = vHalfH;
                        float param_72 = vTopMarginHalf;
                        int2 param_73 = vSliceMax;
                        float2 param_74 = lotSz;
                        float param_75 = 0.07999999821186065673828125f;
                        float selfHull = frontOfWall * dualViewHullSolid(param_69, param_70, param_71, param_72, param_73, param_74, param_75);
                        archWallMatch *= (1.0f - smoothstep(0.180000007152557373046875f, 0.579999983310699462890625f, selfHull));
                    }
                }
            }
        }
    }
    bool _15134 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.5f);
    bool _15140;
    if (_15134)
    {
        _15140 = centre.w < 0.25f;
    }
    else
    {
        _15140 = _15134;
    }
    bool _15143 = _15140 && (onLevel2Floor < 0.25f);
    bool _15149;
    if (_15143)
    {
        _15149 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _15149 = _15143;
    }
    bool _15153 = _15149 && (riseHere > 108.0f);
    bool _15160;
    if (_15153)
    {
        float3 param_76 = here;
        _15160 = indoors(param_76) < 0.20000000298023223876953125f;
    }
    else
    {
        _15160 = _15153;
    }
    float _15161;
    if (_15160)
    {
        _15161 = (smoothstep(108.0f, 116.0f, riseHere) * smoothstep(0.319999992847442626953125f, 0.60000002384185791015625f, dot(normal, float3(0.0f, -0.866025388240814208984375f, 0.5f)))) * (1.0f - archWallMatch);
    }
    else
    {
        _15161 = 0.0f;
    }
    float highRoof = _15161;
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
    bool _15205 = (onFlatFloor > 0.5f) && worldSpaceAO;
    bool _15222;
    if (_15205)
    {
        bool _15210 = ambient_params.y > 0.001000000047497451305389404296875f;
        bool _15221;
        if (!_15210)
        {
            bool _15220;
            if (onSnow)
            {
                _15220 = ambient_contact.y > 0.0f;
            }
            else
            {
                _15220 = onSnow;
            }
            _15221 = _15220;
        }
        else
        {
            _15221 = _15210;
        }
        _15222 = _15221;
    }
    else
    {
        _15222 = _15205;
    }
    if (_15222)
    {
        float3 param_77 = here;
        wallFloor = floorWallAO(param_77);
        bool _15229 = !onSnow;
        bool _15235;
        if (_15229)
        {
            _15235 = ambient_params.y > 0.001000000047497451305389404296875f;
        }
        else
        {
            _15235 = _15229;
        }
        if (_15235)
        {
            occlusion *= (1.0f - ((0.4199999868869781494140625f * clamp(ambient_params.y, 0.0f, 1.0f)) * clamp(wallFloor, 0.0f, 1.35000002384185791015625f)));
        }
    }
    float contact = 1.0f;
    if (worldSpaceAO)
    {
        bool _15262 = (((centre.w > 0.25f) || onSnow) || (onLevel2Floor > 0.5f)) || (onRaisedFloor > 0.5f);
        bool _15282;
        if (_15262)
        {
            bool _15267 = ambient_contact.y > 0.0f;
            bool _15281;
            if (!_15267)
            {
                bool _15274 = (!onSnow) && hasVoxels;
                bool _15280;
                if (_15274)
                {
                    _15280 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _15280 = _15274;
                }
                _15281 = _15280;
            }
            else
            {
                _15281 = _15267;
            }
            _15282 = _15281;
        }
        else
        {
            _15282 = _15262;
        }
        if (_15282)
        {
            if (hasVoxels)
            {
                int levelRow = (onLevel2Floor > 0.5f) ? candUpperRow : 0;
                float voxelContact = 0.0f;
                float3 param_78 = here;
                int param_79 = levelRow;
                int2 param_80 = vSize;
                float param_81;
                float _15302 = voxelGroundAO(param_78, param_79, param_80, param_81);
                voxelContact = param_81;
                float voxelHemi = _15302;
                float borderDist = min(min(here.x, lotSz.x - here.x), min(here.y, lotSz.y - here.y));
                if ((onLevel2Floor <= 0.5f) && (borderDist < 0.3499999940395355224609375f))
                {
                    float wOff = 1.0f - smoothstep(-0.0500000007450580596923828125f, 0.3499999940395355224609375f, borderDist);
                    float offContact = 0.0f;
                    float3 param_82 = here;
                    float param_83 = scale;
                    float param_84;
                    float _15340 = offLotGroundAO(param_82, param_83, param_84);
                    offContact = param_84;
                    float offHemi = _15340;
                    voxelContact = max(voxelContact, offContact * wOff);
                    voxelHemi = max(voxelHemi, offHemi * wOff);
                }
                bool _15353 = !onSnow;
                bool _15359;
                if (_15353)
                {
                    _15359 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _15359 = _15353;
                }
                if (_15359)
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
                    uint _15408_dummy_parameter;
                    int2 footSize = int2(spvTextureSize(footMap, uint(0), _15408_dummy_parameter));
                    float2 invFootSize = 1.0f.xx / float2(footSize);
                    float2 at = (here.xy + ambient_frame.w.xx) * detail;
                    float best = 0.0f;
                    float sum = 0.0f;
                    int2 base = int2(floor(at - 1.5f.xx));
                    float _15521;
                    float _15529;
                    float _15537;
                    int2 _15556;
                    int2 _15562;
                    for (int qy = 0; qy < 4; qy += 2)
                    {
                        for (int qx = 0; qx < 4; qx += 2)
                        {
                            int2 qb = base + int2(qx, qy);
                            bool _15456 = (qb.x + 1) < 0;
                            bool _15464;
                            if (!_15456)
                            {
                                _15464 = (qb.y + 1) < 0;
                            }
                            else
                            {
                                _15464 = _15456;
                            }
                            bool _15473;
                            if (!_15464)
                            {
                                _15473 = qb.x >= footSize.x;
                            }
                            else
                            {
                                _15473 = _15464;
                            }
                            bool _15482;
                            if (!_15473)
                            {
                                _15482 = qb.y >= footSize.y;
                            }
                            else
                            {
                                _15482 = _15473;
                            }
                            if (_15482)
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
                                    _15521 = g.x;
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _15529 = g.y;
                                    }
                                    else
                                    {
                                        if (k == 2)
                                        {
                                            _15537 = g.z;
                                        }
                                        else
                                        {
                                            _15537 = g.w;
                                        }
                                        _15529 = _15537;
                                    }
                                    _15521 = _15529;
                                }
                                float stored = _15521;
                                if (stored >= 1.0f)
                                {
                                    continue;
                                }
                                if (k == 0)
                                {
                                    _15556 = int2(0, 1);
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _15562 = int2(1, 1);
                                    }
                                    else
                                    {
                                        bool2 _15568 = (k == 2).xx;
                                        _15562 = int2(_15568.x ? int2(1, 0).x : int2(0, 0).x, _15568.y ? int2(1, 0).y : int2(0, 0).y);
                                    }
                                    _15556 = _15562;
                                }
                                int2 qo = _15556;
                                int2 texel = qb + qo;
                                bool _15578 = any(bool2(texel.x < int2(0, 0).x, texel.y < int2(0, 0).y));
                                bool _15586;
                                if (!_15578)
                                {
                                    _15586 = any(bool2(texel.x >= footSize.x, texel.y >= footSize.y));
                                }
                                else
                                {
                                    _15586 = _15578;
                                }
                                if (_15586)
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
                                best = max(best, w);
                                sum += w;
                            }
                        }
                    }
                    float3 param_85 = here;
                    float feet = max(clamp((0.819999992847442626953125f * best) + (0.0350000001490116119384765625f * sum), 0.0f, 1.0f), simFootAO(param_85));
                    uint _15646_dummy_parameter;
                    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _15646_dummy_parameter)));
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
        bool _15688 = onGround > 0.0f;
        bool _15694;
        if (_15688)
        {
            _15694 = ambient_contact.y > 0.0f;
        }
        else
        {
            _15694 = _15688;
        }
        if (_15694)
        {
            float contactRadius = ambient_contact.x;
            float2 footHere = p.xy + float2(0.0f, riseHere);
            float covered = 0.0f;
            for (int d = 0; d < 8; d++)
            {
                float phi = (((float(d) + 0.5f) * 2.0f) * 3.1415927410125732421875f) / 8.0f;
                float2 direction = float2(cos(phi), sin(phi));
                float dirShift = 0.20000000298023223876953125f + (0.25f * float(d & 1));
                float best_1 = 0.0f;
                for (int i = 1; i <= 3; i++)
                {
                    float t = (float(i) - dirShift) / 3.0f;
                    float2 samplePixel = pixel + (((direction * contactRadius) * t) * scale);
                    bool _15762 = any(bool2(samplePixel.x < 0.0f.xx.x, samplePixel.y < 0.0f.xx.y));
                    bool _15771;
                    if (!_15762)
                    {
                        _15771 = samplePixel.x >= ambient_extent.x;
                    }
                    else
                    {
                        _15771 = _15762;
                    }
                    bool _15780;
                    if (!_15771)
                    {
                        _15780 = samplePixel.y >= ambient_extent.y;
                    }
                    else
                    {
                        _15780 = _15771;
                    }
                    if (_15780)
                    {
                        break;
                    }
                    float2 param_86 = samplePixel;
                    float4 q = positionAt(param_86);
                    if (q.w > 0.75f)
                    {
                        continue;
                    }
                    float2 param_87 = samplePixel;
                    float param_88 = q.z;
                    float rise = riseAt(param_87, param_88);
                    float height = (rise - riseHere) / 0.866025388240814208984375f;
                    float along = length(((q.xy + float2(0.0f, rise)) - footHere) * float2(1.0f, 2.0f));
                    if ((height < 1.0f) || (along > contactRadius))
                    {
                        continue;
                    }
                    float near_1 = 1.0f - (along / contactRadius);
                    best_1 = max(best_1, (height / ((height + (0.5f * along)) + 2.0f)) * near_1);
                }
                covered += best_1;
            }
            contact = 1.0f - ((ambient_contact.y * onGround) * clamp((covered / 8.0f) * 4.0f, 0.0f, 1.0f));
        }
    }
    float nUp = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
    float nToward = dot(nSurf, float3(0.0f, 0.5f, 0.866025388240814208984375f));
    float nRight = nSurf.x;
    float3 nLot = float3((nToward + nRight) * 0.707106769084930419921875f, (nToward - nRight) * 0.707106769084930419921875f, nUp);
    float2 _15886;
    if (length(nLot.xy) > 0.1500000059604644775390625f)
    {
        _15886 = normalize(nLot.xy);
    }
    else
    {
        _15886 = 0.0f.xx;
    }
    float2 horizN = _15886;
    float gableWall = 0.0f;
    bool _15903 = ((worldSpaceAO && (!onSnow)) && hasVertGrad) && (archWallMatch < 0.9900000095367431640625f);
    bool _15909;
    if (_15903)
    {
        _15909 = centre.w < 0.25f;
    }
    else
    {
        _15909 = _15903;
    }
    bool _15918 = ((_15909 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f);
    bool _15924;
    if (_15918)
    {
        _15924 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _15924 = _15918;
    }
    bool _15928 = _15924 && (riseHere > 102.0f);
    bool _15935;
    if (_15928)
    {
        float3 param_89 = here;
        _15935 = indoors(param_89) < 0.20000000298023223876953125f;
    }
    else
    {
        _15935 = _15928;
    }
    if (_15935)
    {
        float upAbs = abs(nUp);
        bool _15942 = upAbs < 0.319999992847442626953125f;
        bool _15949;
        if (_15942)
        {
            _15949 = length(nLot.xy) > 0.5f;
        }
        else
        {
            _15949 = _15942;
        }
        if (_15949)
        {
            gableWall = (smoothstep(102.0f, 112.0f, riseHere) * (1.0f - smoothstep(0.180000007152557373046875f, 0.319999992847442626953125f, upAbs))) * (1.0f - archWallMatch);
            if (hasVoxels && (gableWall > 0.001000000047497451305389404296875f))
            {
                float3 param_90 = here;
                int2 param_91 = vSize;
                int param_92 = vHalfH;
                float param_93 = vTopMarginHalf;
                int2 param_94 = vSliceMax;
                float2 param_95 = lotSz;
                float param_96 = 0.1599999964237213134765625f;
                float gHull = dualViewHullSolid(param_90, param_91, param_92, param_93, param_94, param_95, param_96);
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
        float3 param_97 = hereSurf + float3(insideOffset, 0.0f);
        inside = indoors(param_97);
    }
    float2 param_98 = hereSurf.xy;
    float param_99 = hereSurf.z;
    float hereRelZ = hereSurf.z - terrainBaseAt(param_98, param_99);
    float vertSkyLift = 1.0f;
    bool _16139 = ((isVertical > 0.00999999977648258209228515625f) && (!onSnow)) && (onDynamicSim < 0.5f);
    bool _16145;
    if (_16139)
    {
        _16145 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _16145 = _16139;
    }
    if (_16145)
    {
        float3 _16155;
        if ((centre.w < 0.25f) && (!worldSpaceAO))
        {
            float2 param_100 = p.xy;
            float param_101 = pSmooth.z / 27.7128124237060546875f;
            bool param_102 = false;
            float2 param_103 = ambient_frame.xy;
            _16155 = lotPoint(param_100, param_101, param_102, param_103);
        }
        else
        {
            _16155 = hereSurf;
        }
        float3 hereWall = _16155;
        float2 param_104 = hereWall.xy;
        float param_105 = hereWall.z;
        float wallRelZ = hereWall.z - terrainBaseAt(param_104, param_105);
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
        float _16255;
        if (worldSpaceAO)
        {
            float3 param_106 = hereWall;
            float2 param_107 = horizN;
            _16255 = wallCornerAO(param_106, param_107);
        }
        else
        {
            _16255 = 0.0f;
        }
        float cornerOcc = _16255;
        float cornerAO = 1.0f - ((0.3400000035762786865234375f * aoStr) * cornerOcc);
        float wallFloorZ = (hereWall.z - wallRelZ) + (storyIdx * 2.9500000476837158203125f);
        float _16283;
        if (hasVoxels && worldSpaceAO)
        {
            float3 param_108 = hereWall;
            float2 param_109 = horizN;
            float param_110 = wallFloorZ;
            int2 param_111 = vSize;
            int param_112 = vHalfH;
            float param_113 = vTopMarginHalf;
            int2 param_114 = vSliceMax;
            float2 param_115 = lotSz;
            _16283 = voxelWallAO(param_108, param_109, param_110, param_111, param_112, param_113, param_114, param_115) * (1.0f - (0.7200000286102294921875f * cornerOcc));
        }
        else
        {
            _16283 = 0.0f;
        }
        float staticWallOcc = _16283;
        float _16311;
        if (worldSpaceAO)
        {
            float3 param_116 = hereWall;
            float2 param_117 = horizN;
            _16311 = simWallProximityAO(param_116, param_117) * (1.0f - (0.64999997615814208984375f * cornerOcc));
        }
        else
        {
            _16311 = 0.0f;
        }
        float simWallOcc = _16311;
        float combinedWallOcc = max(staticWallOcc, simWallOcc);
        float vWallOcc = staticWallOcc + ((combinedWallOcc - staticWallOcc) * 0.5f);
        float vWallAO = 1.0f - ((0.439999997615814208984375f * aoStr) * vWallOcc);
        occlusion = lerp(occlusion, 1.0f, (0.7200000286102294921875f * isVertical) * cornerOcc);
        occlusion = max(((occlusion * baseAO) * cornerAO) * vWallAO, 0.2199999988079071044921875f);
    }
    float isObjectSprite = (((float(centre.w < 0.25f) * (1.0f - onFlatFloor)) * (1.0f - isVertical)) * (1.0f - roofCalm)) * (1.0f - onDynamicSim);
    bool _16379 = ((!onSnow) && (isObjectSprite > 0.00999999977648258209228515625f)) && worldSpaceAO;
    bool _16385;
    if (_16379)
    {
        _16385 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _16385 = _16379;
    }
    if (_16385)
    {
        float aoParam = clamp(ambient_params.y, 0.0f, 1.0f);
        uint _16396_dummy_parameter;
        float _16399;
        if (int2(spvTextureSize(objectAoMap, uint(0), _16396_dummy_parameter)).x > 1)
        {
            _16399 = (1.0f - objectAoMap.Load(int3(int2(gl_FragCoord.xy), 0)).x) * isObjectSprite;
        }
        else
        {
            _16399 = 0.0f;
        }
        float creviceOcc = _16399;
        float2 fineScene = (pixel - ambient_view.xy) / max(scale, 0.25f).xx;
        float2 param_118 = fineScene;
        float param_119 = pSmooth.z / 27.7128124237060546875f;
        bool param_120 = false;
        float2 param_121 = ambient_frame.xy;
        float3 hereObj = lotPoint(param_118, param_119, param_120, param_121);
        float2 param_122 = hereObj.xy;
        float param_123 = hereObj.z;
        float hereObjRelZ = hereObj.z - terrainBaseAt(param_122, param_123);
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
            bool _16499;
            if (hasVoxels)
            {
                _16499 = all(bool2(hereObj.xy.x >= 0.0f.xx.x, hereObj.xy.y >= 0.0f.xx.y));
            }
            else
            {
                _16499 = hasVoxels;
            }
            bool _16507;
            if (_16499)
            {
                _16507 = all(bool2(hereObj.xy.x < lotSz.x, hereObj.xy.y < lotSz.y));
            }
            else
            {
                _16507 = _16499;
            }
            if (_16507)
            {
                float2 param_124 = hereObj.xy;
                int param_125 = spriteRow;
                int2 param_126 = vSize;
                float3 selfGround = sampleBakedGroundAO(param_124, param_125, param_126);
                selfBase = clamp((0.23999999463558197021484375f + (selfGround.x * 0.579999983310699462890625f)) + (selfGround.y * 0.36000001430511474609375f), 0.0f, 1.0f);
            }
            float rootFade = 1.0f - smoothstep(0.0199999995529651641845703125f, 0.2599999904632568359375f, storySpriteZ);
            worldSpriteOcc += ((0.25f * selfBase) * rootFade);
        }
        float3 param_127 = hereObj;
        int param_128 = spriteRow;
        float param_129 = storySpriteZ;
        float wallCrevice = spriteWallProximityAO(param_127, param_128, param_129) * (1.0f - smoothstep(2.599999904632568359375f, 2.9500000476837158203125f, storySpriteZ));
        worldSpriteOcc += (0.25f * wallCrevice);
        worldSpriteOcc = clamp(worldSpriteOcc, 0.0f, 0.439999997615814208984375f) * isObjectSprite;
        float combinedObjOcc = 1.0f - ((1.0f - creviceOcc) * (1.0f - (worldSpriteOcc * (1.0f - (0.449999988079071044921875f * creviceOcc)))));
        occlusion = max(occlusion * (1.0f - (aoParam * combinedObjOcc)), 0.2199999988079071044921875f);
    }
    float lit = 1.0f;
    float litColumn = 1.0f;
    float litShell = 1.0f;
    float window = 0.0f;
    bool _16582 = ambient_sunLot.w > 0.0f;
    bool _16588;
    if (_16582)
    {
        _16588 = ambient_params.z > 0.001000000047497451305389404296875f;
    }
    else
    {
        _16588 = _16582;
    }
    bool _16597;
    if (_16588)
    {
        uint _16594_dummy_parameter;
        _16597 = int2(spvTextureSize(sunShadowMap, uint(0), _16594_dummy_parameter)).x > 1;
    }
    else
    {
        _16597 = _16588;
    }
    if (_16597)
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
    float3 _16693;
    if (centre.w > 0.25f)
    {
        _16693 = nSurf;
    }
    else
    {
        _16693 = normalize(lerp(spriteLampNormal, nSurf, onLevel2Floor.xxx));
    }
    float3 lampNormal = _16693;
    float fireGainEst = ambient_lamp.z * lerp(2.349999904632568359375f, 1.14999997615814208984375f, smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, ambient_lamp.z));
    bool _16715 = lampCount > 0;
    bool _16728;
    if (_16715)
    {
        bool _16720 = ambient_lamp.z > 0.001000000047497451305389404296875f;
        bool _16727;
        if (!_16720)
        {
            _16727 = ambient_extent.z > 5.5f;
        }
        else
        {
            _16727 = _16720;
        }
        _16728 = _16727;
    }
    else
    {
        _16728 = _16715;
    }
    if (_16728)
    {
        float _16822;
        float _16878;
        float _16919;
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
            float _distance = length(toLamp);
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
                _16822 = reach * (1.41999995708465576171875f + (0.07999999821186065673828125f * flicker01));
            }
            else
            {
                _16822 = reach * 1.35000002384185791015625f;
            }
            float lampReach = _16822;
            if (_distance >= lampReach)
            {
                continue;
            }
            float3 direction_1 = toLamp / max(_distance, 9.9999997473787516355514526367188e-05f).xxx;
            float normD = clamp(_distance / max(lampReach, 9.9999997473787516355514526367188e-05f), 0.0f, 1.0f);
            float win = clamp(1.0f - (normD * normD), 0.0f, 1.0f);
            float falloff = (1.12000000476837158203125f * (win * win)) / (1.0f + ((11.0f * normD) * normD));
            float nearBulb = 1.0f - smoothstep(14.0f, 34.0f, _distance);
            if (isFire)
            {
                _16878 = clamp((dot(lampNormal, direction_1) * 0.64999997615814208984375f) + 0.3499999940395355224609375f, 0.0f, 1.0f);
            }
            else
            {
                _16878 = clamp((dot(lampNormal, direction_1) * 0.7200000286102294921875f) + 0.2800000011920928955078125f, 0.0f, 1.0f);
            }
            float facing = _16878;
            facing = lerp(facing, 1.0f, nearBulb);
            float rawContrib = ((strength * flicker) * falloff) * facing;
            if (rawContrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            bool _16914 = ambient_extent.z < 0.5f;
            bool _16930;
            if (_16914)
            {
                if (isFire)
                {
                    _16919 = fireGainEst;
                }
                else
                {
                    _16919 = ambient_lamp.z;
                }
                _16930 = (rawContrib * _16919) < 0.0005000000237487256526947021484375f;
            }
            else
            {
                _16930 = _16914;
            }
            if (_16930)
            {
                continue;
            }
            float3 lampLot = 0.0f.xxx;
            float sameSide = 1.0f;
            if (sides)
            {
                float2 param_130 = lamp.xy;
                float param_131 = lamp.z;
                bool param_132 = false;
                float2 param_133 = ambient_frame.xy;
                lampLot = lotPoint(param_130, param_131, param_132, param_133);
                float3 param_134 = lampLot;
                bool _16954 = indoors(param_134) > 0.25f;
                bool _16974;
                if (_16954)
                {
                    bool _16958 = roofCalm > 0.20000000298023223876953125f;
                    bool _16973;
                    if (!_16958)
                    {
                        bool _16963 = inside < 0.25f;
                        bool _16972;
                        if (_16963)
                        {
                            _16972 = hereSurf.z > (lampLot.z + 1.0f);
                        }
                        else
                        {
                            _16972 = _16963;
                        }
                        _16973 = _16972;
                    }
                    else
                    {
                        _16973 = _16958;
                    }
                    _16974 = _16973;
                }
                else
                {
                    _16974 = _16954;
                }
                if (_16974)
                {
                    continue;
                }
                float3 param_135 = hereSurf;
                float3 param_136 = lampLot;
                float param_137 = onFlatFloor;
                sameSide = lampFloorVis(param_135, param_136, param_137);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
                float3 param_138 = hereSurf;
                float3 param_139 = lampLot;
                float param_140 = onFlatFloor;
                float2 param_141 = horizN;
                sameSide *= lampWallVis(param_138, param_139, param_140, param_141);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
            }
            bool3 _17009 = isFire.xxx;
            roomGlow += (float3(_17009.x ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).x : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).x, _17009.y ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).y : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).y, _17009.z ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).z : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).z) * ((((strength * win) * win) * sameSide) * smoothstep(0.00120000005699694156646728515625f, 0.008000000379979610443115234375f, rawContrib * sameSide)));
            float contrib = rawContrib * sameSide;
            if (contrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            falloff *= smoothstep(0.00120000005699694156646728515625f, 0.0035000001080334186553955078125f, contrib);
            maxNearBulb = max(maxNearBulb, nearBulb * clamp((strength * falloff) * sameSide, 0.0f, 1.0f));
            float3 param_142 = hereSurf;
            float3 param_143 = lampLot;
            float param_144 = onFlatFloor;
            float param_145 = isVertical;
            float param_146 = nUp;
            float2 param_147 = lerp(horizN, 0.0f.xx, onDynamicSim.xx);
            bool param_148 = isFire;
            float param_149 = onDynamicSim;
            float open = lampMarch(param_142, param_143, param_144, param_145, param_146, param_147, param_148, param_149);
            if (isFire)
            {
                float3 fireTint = lerp(float3(1.0f, 0.23999999463558197021484375f, 0.02999999932944774627685546875f), float3(1.0f, 0.4199999868869781494140625f, 0.07999999821186065673828125f), flicker01.xxx);
                fireLight += (fireTint * (((((strength * flicker) * falloff) * facing) * open) * sameSide));
            }
            else
            {
                float3 coreLampCol = lerp(float3(1.08000004291534423828125f, 0.980000019073486328125f, 0.86000001430511474609375f), float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f), smoothstep(0.07999999821186065673828125f, 0.64999997615814208984375f, normD).xxx);
                lampLight += (coreLampCol * ((((strength * falloff) * facing) * open) * sameSide));
            }
        }
    }
    float nightFactor = clamp(ambient_weather.w, 0.0f, 1.0f);
    float lowSun = 1.0f - smoothstep(0.119999997317790985107421875f, 0.519999980926513671875f, ambient_sunLot.z);
    float _17132;
    if (ambient_tone.w >= 0.0f)
    {
        _17132 = clamp(ambient_tone.w, 0.0f, 1.0f);
    }
    else
    {
        _17132 = 0.5f + (0.449999988079071044921875f * lowSun);
    }
    float dayProgress = _17132;
    float param_150 = dayProgress;
    float3 param_151;
    float3 param_152;
    float3 param_153;
    dayPalette(param_150, param_151, param_152, param_153);
    float3 warmSun = param_151;
    float3 coolShade = param_152;
    float3 dayWindowColor = param_153;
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
    float _17247;
    if (hasObjectGTAO)
    {
        _17247 = lerp(1.0f, smoothstep(-0.4199999868869781494140625f, 0.519999980926513671875f, dot(bentNormal, sunViewDir)), 0.4199999868869781494140625f * isObjectSprite);
    }
    else
    {
        _17247 = 1.0f;
    }
    float bentSunOcc = _17247;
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
    bool _17388 = !onSnow;
    bool _17397;
    if (_17388)
    {
        uint _17394_dummy_parameter;
        _17397 = int2(spvTextureSize(sceneColorMap, uint(0), _17394_dummy_parameter)).x > 1;
    }
    else
    {
        _17397 = _17388;
    }
    if (_17397)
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
    float3 _17438;
    if (((!onSnow) && hasSceneAlbedo) && (occlusion < 0.999000012874603271484375f))
    {
        float param_154 = occlusion;
        float3 param_155 = bounceAlbedo;
        _17438 = lerp(occlusion.xxx, multiBounceAO(param_154, param_155), lerp(0.63999998569488525390625f, 0.2599999904632568359375f, isObjectSprite).xxx);
    }
    else
    {
        _17438 = occlusion.xxx;
    }
    float3 mbOcc = _17438;
    bool _17461 = (!onSnow) && worldSpaceAO;
    bool _17467;
    if (_17461)
    {
        _17467 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17467 = _17461;
    }
    float3 _17468;
    if (_17467)
    {
        float3 param_156 = hereSurf;
        float2 param_157 = horizN;
        float2 param_158 = nLot.xy;
        float param_159 = isVertical;
        float param_160 = onFlatFloor;
        float param_161 = onDynamicSim;
        int param_162 = storiesCount;
        _17468 = gatherRoomBounceGI(param_156, param_157, param_158, param_159, param_160, param_161, param_162);
    }
    else
    {
        _17468 = 0.0f.xxx;
    }
    float3 roomBounceGI = _17468;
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
    float _17658;
    if (dayProgress < 0.5f)
    {
        _17658 = smoothstep(0.550000011920928955078125f, 0.800000011920928955078125f, nightFactor) * (1.0f - smoothstep(0.85000002384185791015625f, 0.980000019073486328125f, nightFactor));
    }
    else
    {
        _17658 = smoothstep(0.2800000011920928955078125f, 0.579999983310699462890625f, nightFactor) * (1.0f - smoothstep(0.7200000286102294921875f, 0.959999978542327880859375f, nightFactor));
    }
    float twilight = _17658;
    float3 blueHour = float3(0.863165557384490966796875f, 0.99945485591888427734375f, 1.40832269191741943359375f);
    float lampShare = dot(totalLamps, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / ((ambient_lamp.w + dot(totalLamps, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f))) + 9.9999997473787516355514526367188e-05f);
    tint = lerp(tint, blueHour, ((((twilight * lerp(1.0f, 0.3499999940395355224609375f, inside)) * ambient_tone.x) * 0.699999988079071044921875f) * (1.0f - lampShare)).xxx);
    float3 moonLit = float3(0.63999998569488525390625f, 0.819999992847442626953125f, 1.37999999523162841796875f);
    float3 moonShade = float3(0.540000021457672119140625f, 0.7200000286102294921875f, 1.440000057220458984375f);
    float3 moon = lerp(moonShade, moonLit, lit.xxx);
    tint = lerp(tint, moon, (((nightFactor * lerp(1.0f, 0.4199999868869781494140625f, inside)) * 0.87999999523162841796875f) * (1.0f - lampShare)).xxx);
    light *= tint;
    bool _17733 = nightFactor > 0.0500000007450580596923828125f;
    bool _17739;
    if (_17733)
    {
        _17739 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _17739 = _17733;
    }
    bool _17745;
    if (_17739)
    {
        _17745 = centre.w > 0.25f;
    }
    else
    {
        _17745 = _17739;
    }
    if (_17745)
    {
        float3 param_163 = here;
        float param_164 = onGround;
        float2 spill = windowSpillInfo(param_163, param_164);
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
    float _17818;
    if (ambient_skyExtra.x > 0.5f)
    {
        _17818 = 0.0f;
    }
    else
    {
        _17818 = ambient_weather.y * outdoor;
    }
    float rawWet = _17818;
    float3 param_165 = here;
    float wet = rawWet * architecturalExposure(param_165);
    float standing = 0.0f;
    if (rawWet > 0.0f)
    {
        bool _17841 = centre.w < 0.25f;
        bool _17847;
        if (_17841)
        {
            _17847 = ambient_sunLot.w > 0.0f;
        }
        else
        {
            _17847 = _17841;
        }
        bool _17859;
        if (_17847)
        {
            float2 param_166 = pixel;
            float3 param_167 = p;
            float3 param_168 = here;
            float3 param_169 = nSurf;
            _17859 = isRainRoofPixel(param_166, param_167, param_168, param_169);
        }
        else
        {
            _17859 = _17847;
        }
        bool onRoof = _17859;
        if (onRoof)
        {
            float3 param_170 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
            float roofWet = rawWet * architecturalExposure(param_170);
            float2 param_171 = here.xy;
            float2 source = lotSource(param_171);
            float2 a = mul(source, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
            float2 b = mul(source, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
            float2 param_172 = (a / 1.89999997615814208984375f.xx) + 5.30000019073486328125f.xx;
            float2 param_173 = (b / 0.85000002384185791015625f.xx) + 19.700000762939453125f.xx;
            float2 param_174 = float2((source.x * 2.599999904632568359375f) + (here.z * 0.4000000059604644775390625f), (source.y * 2.599999904632568359375f) - (here.z * 0.4000000059604644775390625f));
            float roofField = ((0.550000011920928955078125f * smoothNoise(param_172)) + (0.300000011920928955078125f * smoothNoise(param_173))) + (0.1500000059604644775390625f * smoothNoise(param_174));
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
                    float2 param_175 = here.xy;
                    float2 source_1 = lotSource(param_175);
                    float2 a_1 = mul(source_1, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
                    float2 b_1 = mul(source_1, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
                    float2 c = mul(source_1, float2x2(float2(-0.60000002384185791015625f, 0.800000011920928955078125f), float2(-0.800000011920928955078125f, -0.60000002384185791015625f)));
                    float2 param_176 = a_1 / 2.400000095367431640625f.xx;
                    float2 param_177 = (b_1 / 1.14999997615814208984375f.xx) + 13.0f.xx;
                    float2 param_178 = (c / 0.550000011920928955078125f.xx) + 29.0f.xx;
                    float field = ((0.519999980926513671875f * smoothNoise(param_176)) + (0.3300000131130218505859375f * smoothNoise(param_177))) + (0.1500000059604644775390625f * smoothNoise(param_178));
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
