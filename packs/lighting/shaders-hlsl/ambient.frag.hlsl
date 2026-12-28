static const float _12568[5] = { 0.0625f, 0.25f, 0.375f, 0.25f, 0.0625f };
static const float _12661[3] = { -8.5f, -3.5f, 2.0f };
static const float3 _12998[8] = { float3(0.2199999988079071044921875f, -0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.23000000417232513427734375f, 0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.25f, 0.0f, 0.14000000059604644775390625f), float3(0.319999992847442626953125f, 0.0f, 0.07999999821186065673828125f), float3(0.2800000011920928955078125f, 0.0f, 0.3400000035762786865234375f), float3(0.449999988079071044921875f, 0.0f, 0.5f), float3(0.300000011920928955078125f, -0.14000000059604644775390625f, -0.2199999988079071044921875f), float3(0.300000011920928955078125f, 0.14000000059604644775390625f, -0.2199999988079071044921875f) };
static const float _13095[8] = { 1.0f, 1.0f, 0.85000002384185791015625f, 0.60000002384185791015625f, 0.7200000286102294921875f, 0.5f, 0.62000000476837158203125f, 0.62000000476837158203125f };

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
Texture2D<float4> sunShadowMap : register(t13, space2);
SamplerState _sunShadowMap_sampler : register(s13, space2);
Texture2D<float4> voxelMap : register(t9, space2);
SamplerState _voxelMap_sampler : register(s9, space2);
Texture2D<float4> heightMap : register(t2, space2);
SamplerState _heightMap_sampler : register(s2, space2);
Texture2D<float4> seasonalSurface : register(t5, space2);
SamplerState _seasonalSurface_sampler : register(s5, space2);
Texture2D<float4> bounceMap : register(t12, space2);
SamplerState _bounceMap_sampler : register(s12, space2);
Texture2D<float4> builtSurfaceMap : register(t15, space2);
SamplerState _builtSurfaceMap_sampler : register(s15, space2);
Texture2D<float4> simMaskMap : register(t10, space2);
SamplerState _simMaskMap_sampler : register(s10, space2);
Texture2D<float4> footMap : register(t4, space2);
SamplerState _footMap_sampler : register(s4, space2);
Texture2D<float4> objectAoMap : register(t14, space2);
SamplerState _objectAoMap_sampler : register(s14, space2);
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
        bool _13884 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _13893;
        if (_13884)
        {
            _13893 = abs(dL2 - dR2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _13893 = _13884;
        }
        bool _13901;
        if (_13893)
        {
            _13901 = abs(dU2 - dD2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _13901 = _13893;
        }
        if (_13901)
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
    bool _13983 = bridge < 1.0f;
    bool _13991;
    if (_13983)
    {
        _13991 = (rawDepth - bridge) > 0.000349999987520277500152587890625f;
    }
    else
    {
        _13991 = _13983;
    }
    return _13991 ? bridge : rawDepth;
}

int voxelAoRows(int2 oSize)
{
    int aoSize = max(1, (oSize.x / 4));
    return max(1, (((oSize.y - oSize.x) - 256) / (512 + aoSize)));
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _503;
    if (terrain)
    {
        _503 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _503 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _503;
    float _527;
    if (terrain)
    {
        _527 = key;
    }
    else
    {
        _527 = key - (0.800000011920928955078125f * h);
    }
    float s = _527;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _834;
    if (ground < 1.0f)
    {
        _834 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _834 = -100000.0f;
    }
    return _834;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1969 = size.x <= 0.0f;
    bool _1976;
    if (!_1969)
    {
        _1976 = size.y <= 0.0f;
    }
    else
    {
        _1976 = _1969;
    }
    if (_1976)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1989;
    if (orientation == 1)
    {
        _1989 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _2003;
        if (orientation == 2)
        {
            _2003 = size - _point;
        }
        else
        {
            float2 _2012;
            if (orientation == 3)
            {
                _2012 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _2012 = _point;
            }
            _2003 = _2012;
        }
        _1989 = _2003;
    }
    float2 source = _1989;
    uint _2031_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _2031_dummy_parameter));
    bool _2038 = mapSize.y >= (mapSize.x * 2);
    bool _2044;
    if (_2038)
    {
        _2044 = mapSize.x > 1;
    }
    else
    {
        _2044 = _2038;
    }
    int2 _2045;
    if (_2044)
    {
        _2045 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _2045 = mapSize;
    }
    int2 baseSize = _2045;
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
    float2 _1834;
    if (orientation == 1)
    {
        _1834 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1848;
        if (orientation == 2)
        {
            _1848 = size - _point;
        }
        else
        {
            float2 _1857;
            if (orientation == 3)
            {
                _1857 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1857 = _point;
            }
            _1848 = _1857;
        }
        _1834 = _1848;
    }
    float2 source = _1834;
    bool _1875 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1883;
    if (!_1875)
    {
        _1883 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1883 = _1875;
    }
    if (_1883)
    {
        return fallback;
    }
    uint _1891_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1891_dummy_parameter));
    bool _1898 = mapSize.y >= (mapSize.x * 2);
    bool _1904;
    if (_1898)
    {
        _1904 = mapSize.x > 1;
    }
    else
    {
        _1904 = _1898;
    }
    int2 _1905;
    if (_1904)
    {
        _1905 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1905 = mapSize;
    }
    int2 baseSize = _1905;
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
    float _2142;
    if (slope > 0.100000001490116119384765625f)
    {
        _2142 = max(0.0f, (z - ground) / ((slope * 4.0f) / 3.0f));
    }
    else
    {
        _2142 = 0.0f;
    }
    return _2142;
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

float3 snowSurfaceOffset(float4 lift)
{
    float3 _851;
    if (lift.z > 0.5f)
    {
        _851 = float3(1.25f, 1.25f, 1.0f) * lift.y;
    }
    else
    {
        _851 = 0.0f.xxx;
    }
    return _851;
}

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _994;
    if ((orient & 1) == 0)
    {
        _994 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _994 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _994;
    int margin = int(ambient_frame.w + 0.5f);
    int _1015;
    if (hTiles > 0)
    {
        _1015 = hTiles + (2 * margin);
    }
    else
    {
        _1015 = size.x;
    }
    return _1015;
}

int indoorStories()
{
    uint _1033_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _1033_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _1053 = (row < 0) || (row >= stories);
    bool _1060;
    if (!_1053)
    {
        _1060 = at.x < 0;
    }
    else
    {
        _1060 = _1053;
    }
    bool _1067;
    if (!_1060)
    {
        _1067 = at.y < 0;
    }
    else
    {
        _1067 = _1060;
    }
    bool _1076;
    if (!_1067)
    {
        _1076 = at.x >= size.x;
    }
    else
    {
        _1076 = _1067;
    }
    bool _1084;
    if (!_1076)
    {
        _1084 = at.y >= bandH;
    }
    else
    {
        _1084 = _1076;
    }
    if (_1084)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _1095 = band < 0;
    bool _1106;
    if (!_1095)
    {
        _1106 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _1106 = _1095;
    }
    if (_1106)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _1261_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _1261_dummy_parameter));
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
    float _1298;
    if (code == 0)
    {
        _1298 = fallback;
    }
    else
    {
        _1298 = (ambient_contact.w + (float(row) * 2.9500000476837158203125f)) + (float(code - 1) / 8.0f);
    }
    return _1298;
}

float matchArchWall(float3 rawHere, float2 sceneXY, float rawKey, float nSurfX, out float3 outWallPos, out float2 outWallN)
{
    outWallPos = rawHere;
    outWallN = 0.0f.xx;
    uint _10575_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _10575_dummy_parameter));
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
    float _10711;
    int _10759;
    int _10766;
    int _10788;
    float _10809;
    float _10925;
    float _10946;
    float2 _10966;
    float2 _10973;
    float2 _10984;
    float2 _11000;
    float2 _11011;
    float2 _11018;
    bool _11172;
    float _11332;
    for (int cy = 0; cy <= 1; cy++)
    {
        for (int cx = 0; cx <= 1; cx++)
        {
            int2 cell = baseCell + int2(cx, cy);
            bool _10668 = cell.x < 0;
            bool _10675;
            if (!_10668)
            {
                _10675 = cell.y < 0;
            }
            else
            {
                _10675 = _10668;
            }
            bool _10684;
            if (!_10675)
            {
                _10684 = cell.x >= mSize.x;
            }
            else
            {
                _10684 = _10675;
            }
            bool _10692;
            if (!_10684)
            {
                _10692 = cell.y >= bandH;
            }
            else
            {
                _10692 = _10684;
            }
            if (_10692)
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
                _10711 = terrainBaseAt(param_11, param_12);
            }
            else
            {
                _10711 = ambient_contact.w + (float(baseCode - 1) / 8.0f);
            }
            float base0 = _10711;
            int rBase = clamp(int(floor((shifted.z - base0) / 2.9500000476837158203125f)), 0, stories - 1);
            int wBits = 0;
            for (int rOff = 0; rOff <= 2; rOff++)
            {
                if (rOff == 0)
                {
                    _10759 = rBase;
                }
                else
                {
                    if (rOff == 1)
                    {
                        _10766 = rBase - 1;
                    }
                    else
                    {
                        _10766 = rBase + 1;
                    }
                    _10759 = _10766;
                }
                int r = _10759;
                if ((r < 0) || (r >= stories))
                {
                    continue;
                }
                if (r == 0)
                {
                    _10788 = baseCode;
                }
                else
                {
                    int2 param_13 = cell;
                    int param_14 = 1;
                    int param_15 = r;
                    int2 param_16 = mSize;
                    int param_17 = bandH;
                    int param_18 = stories;
                    _10788 = maskCatFast(param_13, param_14, param_15, param_16, param_17, param_18);
                }
                int rowCode = _10788;
                if (rowCode == 0)
                {
                    _10809 = base0 + (float(r) * 2.9500000476837158203125f);
                }
                else
                {
                    _10809 = (ambient_contact.w + (float(r) * 2.9500000476837158203125f)) + (float(rowCode - 1) / 8.0f);
                }
                float floorZ = _10809;
                bool _10834 = shifted.z < (floorZ - 0.1599999964237213134765625f);
                bool _10844;
                if (!_10834)
                {
                    _10844 = shifted.z > ((floorZ + 2.9500000476837158203125f) + 0.07999999821186065673828125f);
                }
                else
                {
                    _10844 = _10834;
                }
                if (_10844)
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
                bool2 _10920 = (d <= 1).xx;
                float2 wn = float2(_10920.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _10920.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
                if (d <= 1)
                {
                    _10925 = clamp(atS.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _10925 = clamp(atS.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pS = _10925;
                if (d <= 1)
                {
                    _10946 = clamp(atR.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _10946 = clamp(atR.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pR = _10946;
                if (d == 0)
                {
                    _10966 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _10973 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10984 = cMin;
                        }
                        else
                        {
                            _10984 = float2(cMin.x, cMax.y);
                        }
                        _10973 = _10984;
                    }
                    _10966 = _10973;
                }
                float2 segA = _10966;
                if (d == 0)
                {
                    _11000 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _11011 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _11018 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _11018 = cMax;
                        }
                        _11011 = _11018;
                    }
                    _11000 = _11011;
                }
                float2 segB = _11000;
                float2 clS = lerp(segA, segB, pS.xx);
                float2 clR = lerp(segA, segB, pR.xx);
                float dS = length(atS - clS);
                float dR = length(atR - clR);
                bool useR = (dot(atR - clR, wn) >= (-0.0199999995529651641845703125f)) && (dR < dS);
                float dist = useR ? dR : dS;
                float w = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist);
                if (w > 0.0f)
                {
                    bool2 _11082 = useR.xx;
                    float2 closest = float2(_11082.x ? clR.x : clS.x, _11082.y ? clR.y : clS.y);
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
                            _11172 = (column > 0.0f) || (column < (-1.0f));
                        }
                        else
                        {
                            _11172 = (column < 0.0f) || (column > 1.0f);
                        }
                        bestOverhangs = _11172;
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
                    bool2 _11289 = useR_1.xx;
                    float2 closest_1 = float2(_11289.x ? clR_1.x : clS_1.x, _11289.y ? clR_1.y : clS_1.y);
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
                        _11332 = (camDelta_1 < (-0.20000000298023223876953125f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f;
                    }
                    else
                    {
                        _11332 = 0.0f;
                    }
                    float endPen_1 = _11332;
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
                    bool2 _11470 = useR_2.xx;
                    float2 closest_2 = float2(_11470.x ? clR_2.x : clS_2.x, _11470.y ? clR_2.y : clS_2.y);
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
    bool _3823 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3833;
    if (!_3823)
    {
        _3833 = op0.x >= float(oSize.x);
    }
    else
    {
        _3833 = _3823;
    }
    bool _3842;
    if (!_3833)
    {
        _3842 = op0.y >= float(halfH);
    }
    else
    {
        _3842 = _3833;
    }
    if (_3842)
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
    bool _3906 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3916;
    if (!_3906)
    {
        _3916 = op1.x >= float(oSize.x);
    }
    else
    {
        _3916 = _3906;
    }
    bool _3925;
    if (!_3916)
    {
        _3925 = op1.y >= float(halfH);
    }
    else
    {
        _3925 = _3916;
    }
    if (_3925)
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
    uint _1322_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1322_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1374;
    float _1387;
    float2 _1508;
    float2 _1516;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _1374 = f.x;
        }
        else
        {
            _1374 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1387 = f.y;
        }
        else
        {
            _1387 = 1.0f - f.y;
        }
        float weight = _1374 * _1387;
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
            _1508 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _1516 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _1526 = (part == 3).xx;
                _1516 = float2(_1526.x ? (-1.0f).xx.x : 1.0f.xx.x, _1526.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _1508 = _1516;
        }
        float2 toward = _1508;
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
    float2 _2681;
    if (part == 1)
    {
        _2681 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _2687;
        if (part == 2)
        {
            _2687 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _2693 = (part == 3).xx;
            _2687 = float2(_2693.x ? (-1.0f).xx.x : 1.0f.xx.x, _2693.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _2681 = _2687;
    }
    float2 toward = _2681;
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
    uint _9962_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _9962_dummy_parameter)));
    float occ = 0.0f;
    float _9976;
    float _9984;
    float _9993;
    int2 _10090;
    int2 _10097;
    float2 _10111;
    float2 _10120;
    float2 _10129;
    float2 _10170;
    float2 _10179;
    float2 _10188;
    for (int d = 0; d < 4; d++)
    {
        if (d == 0)
        {
            _9976 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _9984 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _9993 = u.y;
                }
                else
                {
                    _9993 = 1.0f - u.y;
                }
                _9984 = _9993;
            }
            _9976 = _9984;
        }
        float dist = _9976;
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
                _10090 = int2(-1, 0);
            }
            else
            {
                if (d == 1)
                {
                    _10097 = int2(1, 0);
                }
                else
                {
                    bool2 _10104 = (d == 2).xx;
                    _10097 = int2(_10104.x ? int2(0, -1).x : int2(0, 1).x, _10104.y ? int2(0, -1).y : int2(0, 1).y);
                }
                _10090 = _10097;
            }
            int2 _step = _10090;
            if (d == 0)
            {
                _10111 = float2(0.9900000095367431640625f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _10120 = float2(0.00999999977648258209228515625f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _10129 = float2(u.x, 0.9900000095367431640625f);
                    }
                    else
                    {
                        _10129 = float2(u.x, 0.00999999977648258209228515625f);
                    }
                    _10120 = _10129;
                }
                _10111 = _10120;
            }
            float2 nbrU = _10111;
            int2 param_13 = cell + _step;
            int param_14 = row;
            float2 param_15 = nbrU;
            int rNbr = effectiveRoomAt(param_13, param_14, param_15);
            bool _10154 = rHere == rNbr;
            bool _10163;
            if (!_10154)
            {
                _10163 = (rHere == 0) && (rNbr == 0);
            }
            else
            {
                _10163 = _10154;
            }
            if (_10163)
            {
                continue;
            }
            if (d == 0)
            {
                _10170 = float2(0.0f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _10179 = float2(1.0f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _10188 = float2(u.x, 0.0f);
                    }
                    else
                    {
                        _10188 = float2(u.x, 1.0f);
                    }
                    _10179 = _10188;
                }
                _10170 = _10179;
            }
            float2 edgeLocal = _10170;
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
                float _10466;
                if (part <= 2)
                {
                    _10466 = abs(u.x - u.y) * 0.707106769084930419921875f;
                }
                else
                {
                    _10466 = abs((u.x + u.y) - 1.0f) * 0.707106769084930419921875f;
                }
                float dist_5 = _10466;
                if (dist_5 < 0.560000002384185791015625f)
                {
                    float2 _10493;
                    if (part <= 2)
                    {
                        _10493 = (0.5f * (u.x + u.y)).xx;
                    }
                    else
                    {
                        _10493 = float2(0.5f * ((u.x - u.y) + 1.0f), 0.5f * ((u.y - u.x) + 1.0f));
                    }
                    float2 edgeLocal_1 = _10493;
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

float dynamicSimOccAt(float3 q, float pad)
{
    if (ambient_shadowView.w <= 0.5f)
    {
        return 0.0f;
    }
    float2 scene = float2(32.0f * (q.x - q.y), (16.0f * (q.x + q.y)) - (40.0f * q.z)) + ambient_frame.xy;
    uint _3574_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _3574_dummy_parameter)));
    float2 wp = ambient_shadowView.xy + (scene * ambient_shadowView.z);
    bool _3587 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3597;
    if (!_3587)
    {
        float2 _3594 = wSize - 0.5f.xx;
        _3597 = any(bool2(wp.x >= _3594.x, wp.y >= _3594.y));
    }
    else
    {
        _3597 = _3587;
    }
    if (_3597)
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
    bool _12444 = wpC.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _12454;
    if (!_12444)
    {
        _12454 = wpC.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _12454 = _12444;
    }
    bool _12464;
    if (!_12454)
    {
        _12464 = wpC.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _12464 = _12454;
    }
    bool _12474;
    if (!_12464)
    {
        _12474 = wpC.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _12474 = _12464;
    }
    if (_12474)
    {
        return 0.0f;
    }
    uint _12481_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _12481_dummy_parameter)));
    bool _12486 = any(bool2(wpC.x < 8.0f.xx.x, wpC.y < 8.0f.xx.y));
    bool _12496;
    if (!_12486)
    {
        float2 _12493 = wSize - 8.0f.xx;
        _12496 = any(bool2(wpC.x >= _12493.x, wpC.y >= _12493.y));
    }
    else
    {
        _12496 = _12486;
    }
    if (_12496)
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
        float wy = _12568[iy + 2];
        for (int ix = -2; ix <= 2; ix++)
        {
            float3 q = float3(here.xy + (float2(float(ix), float(iy)) * 0.0500000007450580596923828125f), here.z + 0.054999999701976776123046875f);
            float3 param = q;
            float param_1 = 0.100000001490116119384765625f;
            acc += (dynamicSimOccAt(param, param_1) * (_12568[ix + 2] * wy));
        }
    }
    return clamp(1.0f - exp((-acc) * 2.599999904632568359375f), 0.0f, 1.0f);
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
    bool _12250 = p.x < (-0.5f);
    bool _12257;
    if (!_12250)
    {
        _12257 = p.y < (-0.5f);
    }
    else
    {
        _12257 = _12250;
    }
    bool _12266;
    if (!_12257)
    {
        _12266 = p.x >= float(aoSize);
    }
    else
    {
        _12266 = _12257;
    }
    bool _12275;
    if (!_12266)
    {
        _12275 = p.y >= float(aoSize);
    }
    else
    {
        _12275 = _12266;
    }
    if (_12275)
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

float voxelGroundAO(float3 here, float simContact, int levelRow, int2 vSize, out float outContact)
{
    float2 param = here.xy;
    int param_1 = levelRow;
    int2 param_2 = vSize;
    float3 baked = sampleBakedGroundAO(param, param_1, param_2);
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
        float sy = ambient_view.y + ((snapScene.y + _12661[r]) * scale);
        bool _12672 = sy < 0.0f;
        bool _12681;
        if (!_12672)
        {
            _12681 = sy > float(limit.y);
        }
        else
        {
            _12681 = _12672;
        }
        if (_12681)
        {
            continue;
        }
        int iy = int(floor(sy));
        for (int c = -6; c <= 6; c++)
        {
            float sx = ambient_view.x + ((snapScene.x + (float(c) * 2.5f)) * scale);
            bool _12710 = sx < 0.0f;
            bool _12719;
            if (!_12710)
            {
                _12719 = sx > float(limit.x);
            }
            else
            {
                _12719 = _12710;
            }
            if (_12719)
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
    int2 _11817;
    int2 _11823;
    float2 _11850;
    float2 _11857;
    float2 _11868;
    float2 _11884;
    float2 _11895;
    float2 _11902;
    float2 _11936;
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
                    _11817 = int2(-1, 0);
                }
                else
                {
                    if (d == 1)
                    {
                        _11823 = int2(1, 0);
                    }
                    else
                    {
                        bool2 _11829 = (d == 2).xx;
                        _11823 = int2(_11829.x ? int2(0, -1).x : int2(0, 1).x, _11829.y ? int2(0, -1).y : int2(0, 1).y);
                    }
                    _11817 = _11823;
                }
                int2 _step = _11817;
                float perpWeight = 1.0f - smoothstep(0.7599999904632568359375f, 0.949999988079071044921875f, -dot(float2(_step), horizN));
                if (perpWeight <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d == 0)
                {
                    _11850 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _11857 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _11868 = cMin;
                        }
                        else
                        {
                            _11868 = float2(cMin.x, cMax.y);
                        }
                        _11857 = _11868;
                    }
                    _11850 = _11857;
                }
                float2 segA = _11850;
                if (d == 0)
                {
                    _11884 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _11895 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _11902 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _11902 = cMax;
                        }
                        _11895 = _11902;
                    }
                    _11884 = _11895;
                }
                float2 segB = _11884;
                float frontHemi = smoothstep(0.14000000059604644775390625f, 0.449999988079071044921875f, max(dot(segA - planePos, horizN), dot(segB - planePos, horizN)));
                if (frontHemi <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d <= 1)
                {
                    _11936 = float2(segA.x, clamp(at.y, cMin.y, cMax.y));
                }
                else
                {
                    _11936 = float2(clamp(at.x, cMin.x, cMax.x), segA.y);
                }
                float2 closest = _11936;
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
    float _3218;
    if (f00 == 0)
    {
        _3218 = 0.0f;
    }
    else
    {
        _3218 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f00) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _3218;
    float _3250;
    if (f10 == 0)
    {
        _3250 = 0.0f;
    }
    else
    {
        _3250 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f10) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _3250;
    float _3282;
    if (f01 == 0)
    {
        _3282 = 0.0f;
    }
    else
    {
        _3282 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f01) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _3282;
    float _3314;
    if (f11 == 0)
    {
        _3314 = 0.0f;
    }
    else
    {
        _3314 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f11) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _3314;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float dualViewHullAtPrecomp(float3 q, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float spreadPx)
{
    float pad = 0.180000007152557373046875f + (0.0199999995529651641845703125f * spreadPx);
    float2 op0 = float2(((q.x - q.y) + lotSz.x) * 16.0f, (((q.x + q.y) * 8.0f) - (q.z * 20.0f)) + topMarginHalf);
    bool _3407 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3417;
    if (!_3407)
    {
        _3417 = op0.x >= float(oSize.x);
    }
    else
    {
        _3417 = _3407;
    }
    bool _3426;
    if (!_3417)
    {
        _3426 = op0.y >= float(halfH);
    }
    else
    {
        _3426 = _3417;
    }
    if (_3426)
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
    bool _3493 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3503;
    if (!_3493)
    {
        _3503 = op1.x >= float(oSize.x);
    }
    else
    {
        _3503 = _3493;
    }
    bool _3512;
    if (!_3503)
    {
        _3512 = op1.y >= float(halfH);
    }
    else
    {
        _3512 = _3503;
    }
    if (_3512)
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
    float _13074;
    for (int i = 0; i < 8; i++)
    {
        float3 o = _12998[i];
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
            _13074 = dualViewHullAtPrecomp(param_10, param_11, param_12, param_13, param_14, param_15, param_16);
        }
        else
        {
            _13074 = 0.0f;
        }
        float occ = _13074;
        sum += (occ * _13095[i]);
        wSum += _13095[i];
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
    bool _13159 = wp.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _13169;
    if (!_13159)
    {
        _13169 = wp.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _13169 = _13159;
    }
    bool _13179;
    if (!_13169)
    {
        _13179 = wp.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _13179 = _13169;
    }
    bool _13189;
    if (!_13179)
    {
        _13189 = wp.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _13189 = _13179;
    }
    if (_13189)
    {
        return 0.0f;
    }
    uint _13196_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _13196_dummy_parameter)));
    bool _13201 = any(bool2(wp.x < 6.0f.xx.x, wp.y < 6.0f.xx.y));
    bool _13211;
    if (!_13201)
    {
        float2 _13208 = wSize - 6.0f.xx;
        _13211 = any(bool2(wp.x >= _13208.x, wp.y >= _13208.y));
    }
    else
    {
        _13211 = _13201;
    }
    if (_13211)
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
    float _11622;
    float _11630;
    float _11639;
    for (int d = 0; d < 4; d++)
    {
        if ((wEdges & (1 << d)) == 0)
        {
            continue;
        }
        if (d == 0)
        {
            _11622 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _11630 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _11639 = u.y;
                }
                else
                {
                    _11639 = 1.0f - u.y;
                }
                _11630 = _11639;
            }
            _11622 = _11630;
        }
        float dist = _11622;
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

float3 groundLampNormal(float2 pixel, float3 fallback)
{
    float scale = max(ambient_view.z, 0.25f);
    float radius = max(2.0f, round(12.0f * scale));
    float2 h = float2(radius, 0.0f);
    float2 param = pixel - h;
    float l = groundAt(param);
    float2 param_1 = pixel + h;
    float r = groundAt(param_1);
    float2 param_2 = pixel - h.yx;
    float u = groundAt(param_2);
    float2 param_3 = pixel + h.yx;
    float d = groundAt(param_3);
    if (min(min(l, r), min(u, d)) < (-10000.0f))
    {
        return fallback;
    }
    return normalize(float3(l - r, u - d, (2.0f * radius) / scale));
}

bool inCellPart(int part, float2 localU)
{
    if (part == 0)
    {
        return true;
    }
    float2 _5555;
    if (part == 1)
    {
        _5555 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _5561;
        if (part == 2)
        {
            _5561 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _5567 = (part == 3).xx;
            _5561 = float2(_5567.x ? (-1.0f).xx.x : 1.0f.xx.x, _5567.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _5555 = _5561;
    }
    float2 toward = _5555;
    return dot(localU - 0.5f.xx, toward) >= 0.0f;
}

float lampFoundationVis(float3 here, float3 lampLot)
{
    bool3 _6740 = (here.z < lampLot.z).xxx;
    float3 lo = float3(_6740.x ? here.x : lampLot.x, _6740.y ? here.y : lampLot.y, _6740.z ? here.z : lampLot.z);
    bool3 _6750 = (here.z < lampLot.z).xxx;
    float3 hi = float3(_6750.x ? lampLot.x : here.x, _6750.y ? lampLot.y : here.y, _6750.z ? lampLot.z : here.z);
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
    bool _6784 = depth < 0.0599999986588954925537109375f;
    bool _6793;
    if (!_6784)
    {
        _6793 = hi.z < (topZ + 0.0500000007450580596923828125f);
    }
    else
    {
        _6793 = _6784;
    }
    if (_6793)
    {
        return 1.0f;
    }
    float t = depth / (hi.z - lo.z);
    float2 dirXY = hi.xy - lo.xy;
    float lenXY = length(dirXY);
    float2 _6823;
    if (lenXY > 9.9999997473787516355514526367188e-05f)
    {
        _6823 = (dirXY / lenXY.xx) * 0.039999999105930328369140625f;
    }
    else
    {
        _6823 = 0.0f.xx;
    }
    float2 p = ((lo.xy + (dirXY * t)) + _6823) + ambient_frame.w.xx;
    int2 c = int2(floor(p));
    int2 param_6 = c;
    int param_7 = 2;
    int param_8 = 0;
    int bits = maskCatAt(param_6, param_7, param_8);
    bool _6850 = (bits & 8) == 0;
    bool _6865;
    if (!_6850)
    {
        int2 param_9 = c;
        int param_10 = 0;
        float param_11 = topZ - 1.0f;
        _6865 = abs(floorAt(param_9, param_10, param_11) - topZ) > 0.20000000298023223876953125f;
    }
    else
    {
        _6865 = _6850;
    }
    bool _6879;
    if (!_6865)
    {
        int param_12 = bits & 7;
        float2 param_13 = p - float2(c);
        _6879 = !inCellPart(param_12, param_13);
    }
    else
    {
        _6879 = _6865;
    }
    if (_6879)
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
    float _7042;
    for (int s = sMin; s <= sMax; s++)
    {
        float nomZ = base0 + (float(s) * 2.9500000476837158203125f);
        bool _7001 = nomZ > (zMin + 0.0500000007450580596923828125f);
        bool _7008;
        if (_7001)
        {
            _7008 = nomZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _7008 = _7001;
        }
        bool between = _7008;
        bool _7011 = onFlatFloor > 0.5f;
        bool _7020;
        if (_7011)
        {
            _7020 = lampLot.z < (here.z - 0.20000000298023223876953125f);
        }
        else
        {
            _7020 = _7011;
        }
        bool _7029;
        if (_7020)
        {
            _7029 = abs(here.z - nomZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _7029 = _7020;
        }
        bool underReceiverFloor = _7029;
        if ((!between) && (!underReceiverFloor))
        {
            continue;
        }
        if (abs(dz) > 9.9999997473787516355514526367188e-05f)
        {
            _7042 = clamp((nomZ - lampLot.z) / dz, 0.0f, 1.0f);
        }
        else
        {
            _7042 = 1.0f;
        }
        float t = _7042;
        float2 p = lerp(lampLot.xy, here.xy, t.xx) + ambient_frame.w.xx;
        int2 c = int2(floor(p));
        int2 param_8 = c;
        int param_9 = s;
        float param_10 = nomZ;
        float slabZ = floorAt(param_8, param_9, param_10);
        bool _7082 = slabZ > (zMin + 0.0500000007450580596923828125f);
        bool _7089;
        if (_7082)
        {
            _7089 = slabZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _7089 = _7082;
        }
        bool slabBetween = _7089;
        bool _7092 = onFlatFloor > 0.5f;
        bool _7100;
        if (_7092)
        {
            _7100 = lampLot.z < (slabZ - 0.20000000298023223876953125f);
        }
        else
        {
            _7100 = _7092;
        }
        bool _7109;
        if (_7100)
        {
            _7109 = abs(here.z - slabZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _7109 = _7100;
        }
        bool slabUnderFloor = _7109;
        bool _7112 = slabBetween || slabUnderFloor;
        bool _7125;
        if (_7112)
        {
            int2 param_11 = c;
            int param_12 = s;
            float2 param_13 = p - float2(c);
            _7125 = hasFloorSlabAt(param_11, param_12, param_13);
        }
        else
        {
            _7125 = _7112;
        }
        if (_7125)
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
    uint _7169_dummy_parameter;
    int2 maskTexSize = int2(spvTextureSize(indoorMap, uint(0), _7169_dummy_parameter));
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
    float _7307;
    float _7378;
    float _7401;
    float _7477;
    int2 _7553;
    float _7587;
    float2 _7625;
    int _7641;
    int _7662;
    float _7696;
    int2 _7762;
    for (int i = 0; i < 28; i++)
    {
        bool _7247 = cell.x < 0;
        bool _7253;
        if (_7247)
        {
            _7253 = stepDir.x <= 0;
        }
        else
        {
            _7253 = _7247;
        }
        bool _7268;
        if (!_7253)
        {
            bool _7261 = cell.x >= maskTexSize.x;
            bool _7267;
            if (_7261)
            {
                _7267 = stepDir.x >= 0;
            }
            else
            {
                _7267 = _7261;
            }
            _7268 = _7267;
        }
        else
        {
            _7268 = _7253;
        }
        bool _7281;
        if (!_7268)
        {
            bool _7274 = cell.y < 0;
            bool _7280;
            if (_7274)
            {
                _7280 = stepDir.y <= 0;
            }
            else
            {
                _7280 = _7274;
            }
            _7281 = _7280;
        }
        else
        {
            _7281 = _7268;
        }
        bool _7295;
        if (!_7281)
        {
            bool _7288 = cell.y >= maskBandH;
            bool _7294;
            if (_7288)
            {
                _7294 = stepDir.y >= 0;
            }
            else
            {
                _7294 = _7288;
            }
            _7295 = _7294;
        }
        else
        {
            _7295 = _7281;
        }
        if (_7295)
        {
            break;
        }
        bool alongX = next.x < next.y;
        if (alongX)
        {
            _7307 = next.x;
        }
        else
        {
            _7307 = next.y;
        }
        float t = _7307;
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
                    _7378 = direction.x - direction.y;
                }
                else
                {
                    _7378 = direction.x + direction.y;
                }
                float denom = _7378;
                if (abs(denom) > 9.9999997473787516355514526367188e-05f)
                {
                    if (part <= 2)
                    {
                        _7401 = ((start.y - float(cell.y)) - (start.x - float(cell.x))) / denom;
                    }
                    else
                    {
                        _7401 = ((1.0f - (start.x - float(cell.x))) - (start.y - float(cell.y))) / denom;
                    }
                    float tDiag = _7401;
                    bool _7441 = tDiag > max(tPrev, 0.02999999932944774627685546875f);
                    bool _7448;
                    if (_7441)
                    {
                        _7448 = tDiag <= (segEnd + 9.9999997473787516355514526367188e-05f);
                    }
                    else
                    {
                        _7448 = _7441;
                    }
                    if (_7448)
                    {
                        float2 uDiag = (start + (direction * tDiag)) - float2(cell);
                        bool _7464 = all(bool2(uDiag.x >= (-0.00999999977648258209228515625f).xx.x, uDiag.y >= (-0.00999999977648258209228515625f).xx.y));
                        bool _7471;
                        if (_7464)
                        {
                            _7471 = all(bool2(uDiag.x <= 1.0099999904632568359375f.xx.x, uDiag.y <= 1.0099999904632568359375f.xx.y));
                        }
                        else
                        {
                            _7471 = _7464;
                        }
                        if (_7471)
                        {
                            if (rowCell == 0)
                            {
                                _7477 = cellBase0;
                            }
                            else
                            {
                                int2 param_7 = cell;
                                int param_8 = rowCell;
                                float param_9 = cellBase0 + (float(rowCell) * 2.9500000476837158203125f);
                                _7477 = floorAt(param_7, param_8, param_9);
                            }
                            float floorH = _7477;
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
                _7553 = int2(stepDir.x, 0);
            }
            else
            {
                _7553 = int2(0, stepDir.y);
            }
            int2 to = cell + _7553;
            int2 param_10 = to;
            int param_11 = 1;
            int param_12 = 0;
            int toCode0 = maskCatAt(param_10, param_11, param_12);
            if ((cellCode0 | toCode0) != 0)
            {
                float zCross = here.z + (t * rise);
                if (cellCode0 != 0)
                {
                    _7587 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
                }
                else
                {
                    _7587 = ambient_contact.w + (float(toCode0 - 1) / 8.0f);
                }
                float base0 = _7587;
                int row = clamp(int(floor(((zCross - base0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
                float2 crossing = start + (direction * t);
                if (alongX)
                {
                    _7625 = float2(float(stepDir.x), 0.0f);
                }
                else
                {
                    _7625 = float2(0.0f, float(stepDir.y));
                }
                float2 edgeStep = _7625;
                if (cellCode0 != 0)
                {
                    int2 param_13 = cell;
                    int param_14 = row;
                    float2 param_15 = (crossing - float2(cell)) - (edgeStep * 0.00999999977648258209228515625f);
                    _7641 = effectiveRoomAt(param_13, param_14, param_15);
                }
                else
                {
                    _7641 = 0;
                }
                int roomA = _7641;
                if (toCode0 != 0)
                {
                    int2 param_16 = to;
                    int param_17 = row;
                    float2 param_18 = (crossing - float2(to)) + (edgeStep * 0.00999999977648258209228515625f);
                    _7662 = effectiveRoomAt(param_16, param_17, param_18);
                }
                else
                {
                    _7662 = 0;
                }
                int roomB = _7662;
                bool _7682 = roomA != roomB;
                bool _7690;
                if (_7682)
                {
                    _7690 = (roomA > 0) || (roomB > 0);
                }
                else
                {
                    _7690 = _7682;
                }
                if (_7690)
                {
                    if (row == 0)
                    {
                        _7696 = base0;
                    }
                    else
                    {
                        int2 param_19 = to;
                        int param_20 = row;
                        float param_21 = base0 + (float(row) * 2.9500000476837158203125f);
                        int2 param_22 = cell;
                        int param_23 = row;
                        float param_24 = floorAt(param_19, param_20, param_21);
                        _7696 = floorAt(param_22, param_23, param_24);
                    }
                    float floorH_1 = _7696;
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
                _7762 = int2(stepDir.x, 0);
            }
            else
            {
                _7762 = int2(0, stepDir.y);
            }
            cell += _7762;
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
    bool _5030 = xy.x < (-0.449999988079071044921875f);
    bool _5037;
    if (!_5030)
    {
        _5037 = xy.y < (-0.449999988079071044921875f);
    }
    else
    {
        _5037 = _5030;
    }
    bool _5047;
    if (!_5037)
    {
        _5047 = xy.x > (lotSz.x + 0.449999988079071044921875f);
    }
    else
    {
        _5047 = _5037;
    }
    bool _5057;
    if (!_5047)
    {
        _5057 = xy.y > (lotSz.y + 0.449999988079071044921875f);
    }
    else
    {
        _5057 = _5047;
    }
    if (_5057)
    {
        return false;
    }
    int2 cg = clamp(int2(floor(xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
    int y = vAoYBase + cg.y;
    int allMaxB = int((voxelMap.Load(int3(int2(cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _5088 = allMaxB == 0;
    bool _5101;
    if (!_5088)
    {
        _5101 = qMinZ > ((float(allMaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _5101 = _5088;
    }
    if (_5101)
    {
        return false;
    }
    int allMinB = int((voxelMap.Load(int3(int2(vAoSize + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _5120 = allMinB > 0;
    bool _5131;
    if (_5120)
    {
        _5131 = qMaxZ < ((float(allMinB - 1) * 0.125f) - 4.38000011444091796875f);
    }
    else
    {
        _5131 = _5120;
    }
    if (_5131)
    {
        return false;
    }
    int s1MaxB = int((voxelMap.Load(int3(int2((2 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _5151 = s1MaxB == 0;
    bool _5162;
    if (!_5151)
    {
        _5162 = qMinZ > ((float(s1MaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _5162 = _5151;
    }
    if (_5162)
    {
        int upMinB = int((voxelMap.Load(int3(int2((3 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
        bool _5181 = upMinB == 0;
        bool _5192;
        if (!_5181)
        {
            _5192 = qMaxZ < ((float(upMinB - 1) * 0.125f) - 4.38000011444091796875f);
        }
        else
        {
            _5192 = _5181;
        }
        if (_5192)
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
    bool _4328 = maxR < 0.5f;
    bool _4339;
    if (!_4328)
    {
        _4339 = (maxR - 14.8999996185302734375f) < (kMin - pad);
    }
    else
    {
        _4339 = _4328;
    }
    if (_4339)
    {
        return 0.0f;
    }
    float4 gB = voxelMap.GatherBlue(_voxelMap_sampler, gUv) * 255.0f;
    bool _4353 = gR.x > 0.5f;
    bool _4363;
    if (_4353)
    {
        _4363 = (gR.x - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4363 = _4353;
    }
    bool _4374;
    if (_4363)
    {
        _4374 = (gB.x - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4374 = _4363;
    }
    bool _4377 = gR.y > 0.5f;
    bool _4387;
    if (_4377)
    {
        _4387 = (gR.y - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4387 = _4377;
    }
    bool _4397;
    if (_4387)
    {
        _4397 = (gB.y - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4397 = _4387;
    }
    bool _4400 = gR.z > 0.5f;
    bool _4410;
    if (_4400)
    {
        _4410 = (gR.z - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4410 = _4400;
    }
    bool _4420;
    if (_4410)
    {
        _4420 = (gB.z - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4420 = _4410;
    }
    bool _4423 = gR.w > 0.5f;
    bool _4433;
    if (_4423)
    {
        _4433 = (gR.w - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4433 = _4423;
    }
    bool _4443;
    if (_4433)
    {
        _4443 = (gB.w - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4443 = _4433;
    }
    bool4 cand = bool4(_4374, _4397, _4420, _4443);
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
    float _4675;
    if (f00 == 0)
    {
        _4675 = 0.0f;
    }
    else
    {
        _4675 = smoothstep(-pad, kTop, ((float(f00) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _4675;
    float _4709;
    if (f10 == 0)
    {
        _4709 = 0.0f;
    }
    else
    {
        _4709 = smoothstep(-pad, kTop, ((float(f10) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _4709;
    float _4743;
    if (f01 == 0)
    {
        _4743 = 0.0f;
    }
    else
    {
        _4743 = smoothstep(-pad, kTop, ((float(f01) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _4743;
    float _4777;
    if (f11 == 0)
    {
        _4777 = 0.0f;
    }
    else
    {
        _4777 = smoothstep(-pad, kTop, ((float(f11) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _4777;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float evalHullInterval3D(float3 qSub, float3 halfStepQ, float pad, float kTop, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float2 invVSize)
{
    float2 op0 = float2(((qSub.x - qSub.y) + lotSz.x) * 16.0f, (((qSub.x + qSub.y) * 8.0f) - (qSub.z * 20.0f)) + topMarginHalf);
    bool _4848 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _4858;
    if (!_4848)
    {
        _4858 = op0.x >= float(oSize.x);
    }
    else
    {
        _4858 = _4848;
    }
    bool _4867;
    if (!_4858)
    {
        _4867 = op0.y >= float(halfH);
    }
    else
    {
        _4867 = _4858;
    }
    if (_4867)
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
    bool _4955 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _4965;
    if (!_4955)
    {
        _4965 = op1.x >= float(oSize.x);
    }
    else
    {
        _4965 = _4955;
    }
    bool _4974;
    if (!_4965)
    {
        _4974 = op1.y >= float(halfH);
    }
    else
    {
        _4974 = _4965;
    }
    if (_4974)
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
    float2 _5229 = (-marginPx).xx;
    bool _5231 = any(bool2(op0Mid.x < _5229.x, op0Mid.y < _5229.y));
    bool _5243;
    if (!_5231)
    {
        _5243 = op0Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5243 = _5231;
    }
    bool _5254;
    if (!_5243)
    {
        _5254 = op0Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5254 = _5243;
    }
    if (_5254)
    {
        return;
    }
    float3 qBMid = float3(lotSz.y - qMid.y, qMid.x, qMid.z);
    float2 op1Mid = float2(((qBMid.x - qBMid.y) + lotSz.x) * 16.0f, (((qBMid.x + qBMid.y) * 8.0f) - (qBMid.z * 20.0f)) + topMarginHalf);
    float2 _5295 = (-marginPx).xx;
    bool _5297 = any(bool2(op1Mid.x < _5295.x, op1Mid.y < _5295.y));
    bool _5309;
    if (!_5297)
    {
        _5309 = op1Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5309 = _5297;
    }
    bool _5320;
    if (!_5309)
    {
        _5320 = op1Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5320 = _5309;
    }
    if (_5320)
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
    bool _3956 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3966;
    if (!_3956)
    {
        float2 _3963 = wSize - 0.5f.xx;
        _3966 = any(bool2(wp.x >= _3963.x, wp.y >= _3963.y));
    }
    else
    {
        _3966 = _3956;
    }
    if (_3966)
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
    bool _4108 = wpMid.x < (ambient_dynShadowBounds.x - rBound);
    bool _4119;
    if (!_4108)
    {
        _4119 = wpMid.y < (ambient_dynShadowBounds.y - rBound);
    }
    else
    {
        _4119 = _4108;
    }
    bool _4130;
    if (!_4119)
    {
        _4130 = wpMid.x > (ambient_dynShadowBounds.z + rBound);
    }
    else
    {
        _4130 = _4119;
    }
    bool _4141;
    if (!_4130)
    {
        _4141 = wpMid.y > (ambient_dynShadowBounds.w + rBound);
    }
    else
    {
        _4141 = _4130;
    }
    if (_4141)
    {
        return;
    }
    bool _4149 = any(bool2(wpMid.x < (-3.0f).xx.x, wpMid.y < (-3.0f).xx.y));
    bool _4159;
    if (!_4149)
    {
        float2 _4156 = wSize + 3.0f.xx;
        _4159 = any(bool2(wpMid.x >= _4156.x, wpMid.y >= _4156.y));
    }
    else
    {
        _4159 = _4149;
    }
    if (_4159)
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
    bool _2211 = any(bool2(wp.x < 1.0f.xx.x, wp.y < 1.0f.xx.y));
    bool _2221;
    if (!_2211)
    {
        float2 _2218 = wSize - 1.0f.xx;
        _2221 = any(bool2(wp.x >= _2218.x, wp.y >= _2218.y));
    }
    else
    {
        _2221 = _2211;
    }
    if (_2221)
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
        uint _2467_dummy_parameter;
        float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _2467_dummy_parameter)));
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
    bool _2538 = any(bool2(pixel.x < 0.0f.xx.x, pixel.y < 0.0f.xx.y));
    bool _2547;
    if (!_2538)
    {
        _2547 = pixel.x >= ambient_extent.x;
    }
    else
    {
        _2547 = _2538;
    }
    bool _2556;
    if (!_2547)
    {
        _2556 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _2556 = _2547;
    }
    if (_2556)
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

float lampMarch(float3 here, float3 snowOffset, float3 lampLot, float onFlatFloor, float isVertical, float nUp, float2 horizN, bool isFire, float onSim)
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
    float3 simRay = (toReceiver - snowOffset) / dist3D.xxx;
    uint _7897_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _7897_dummy_parameter)));
    int2 hMax = int2(gridSize) - int2(1, 1);
    uint _7907_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _7907_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    float2 invVSize = 1.0f.xx / float2(max(vSize, int2(1, 1)));
    uint _7921_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _7921_dummy_parameter)));
    int _7925;
    if (hasVoxels)
    {
        int2 param = vSize;
        _7925 = voxelAoRows(param);
    }
    else
    {
        _7925 = 1;
    }
    int vAoRows = _7925;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _7952 = hasVoxels && (vAoSize > 0);
    bool _7961;
    if (_7952)
    {
        _7961 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _7961 = _7952;
    }
    bool hasColBounds = _7961;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    float2 rayProj = float2(32.0f * (outDir.x - outDir.y), (16.0f * (outDir.x + outDir.y)) - (40.0f * outDir.z));
    float projLen = length(rayProj);
    float2 _8003;
    if (projLen > 0.001000000047497451305389404296875f)
    {
        _8003 = rayProj / projLen.xx;
    }
    else
    {
        _8003 = float2(1.0f, 0.0f);
    }
    float2 rayDirPx = _8003;
    float2 rayPerp = float2(-rayDirPx.y, rayDirPx.x);
    float wScale = max(ambient_shadowView.z, 0.5f);
    float drBase = clamp(1.5f / max(projLen, 20.0f), 0.05200000107288360595703125f, 0.0719999969005584716796875f);
    float spanR = rEnd - rStart;
    float farAccel = max(0.0f, (spanR - (32.0f * drBase)) / 496.0f);
    float signedKeyRate = (outDir.x + outDir.y) + (0.800000011920928955078125f * outDir.z);
    float keyRate = abs(signedKeyRate);
    float keyPerPx = signedKeyRate / max(projLen * wScale, 1.0f);
    float horizLen = length(outDir.xy);
    float2 _8069;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _8069 = outDir.xy / horizLen.xx;
    }
    else
    {
        _8069 = float2(1.0f, 0.0f);
    }
    float2 lampAzimuth = _8069;
    float2 _8082;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _8082 = (float2(-outDir.y, outDir.x) / horizLen.xx) * 1.4500000476837158203125f;
    }
    else
    {
        _8082 = float2(1.4500000476837158203125f, 0.0f);
    }
    float2 perpTexel = _8082;
    float lightRadiusScenePx = isFire ? 11.0f : 7.0f;
    float2 diskJitter = 0.0f.xx;
    bool3 _8110 = (abs(outDir.z) < 0.920000016689300537109375f).xxx;
    float3 refAxis = float3(_8110.x ? float3(0.0f, 0.0f, 1.0f).x : float3(1.0f, 0.0f, 0.0f).x, _8110.y ? float3(0.0f, 0.0f, 1.0f).y : float3(1.0f, 0.0f, 0.0f).y, _8110.z ? float3(0.0f, 0.0f, 1.0f).z : float3(1.0f, 0.0f, 0.0f).z);
    float3 coneU = normalize(cross(outDir, refAxis));
    float3 coneV = cross(outDir, coneU);
    float4 laneLit = 1.0f.xxxx;
    float2 simLaneLit = 1.0f.xx;
    bool hasSimInLampRay = false;
    bool _8127 = ambient_shadowView.w > 0.5f;
    bool _8135;
    if (_8127)
    {
        _8135 = ambient_dynShadowBounds.x <= ambient_dynShadowBounds.z;
    }
    else
    {
        _8135 = _8127;
    }
    if (_8135)
    {
        float3 param_1 = lampLot;
        float2 wpA = ambient_shadowView.xy + (sceneOf(param_1) * ambient_shadowView.z);
        float3 param_2 = origin;
        float2 wpB = ambient_shadowView.xy + (sceneOf(param_2) * ambient_shadowView.z);
        float padS = (2.599999904632568359375f * wScale) + 4.0f;
        float2 segMin = min(wpA, wpB) - padS.xx;
        float2 segMax = max(wpA, wpB) + padS.xx;
        bool _8183 = segMax.x >= ambient_dynShadowBounds.x;
        bool _8191;
        if (_8183)
        {
            _8191 = segMin.x <= ambient_dynShadowBounds.z;
        }
        else
        {
            _8191 = _8183;
        }
        bool _8199;
        if (_8191)
        {
            _8199 = segMax.y >= ambient_dynShadowBounds.y;
        }
        else
        {
            _8199 = _8191;
        }
        bool _8207;
        if (_8199)
        {
            _8207 = segMin.y <= ambient_dynShadowBounds.w;
        }
        else
        {
            _8207 = _8199;
        }
        hasSimInLampRay = _8207;
    }
    float lampChebRate = max(max(abs(outDir.x), abs(outDir.y)), 9.9999997473787516355514526367188e-05f);
    float r = rStart;
    float solidRun = 0.0f;
    float lit = 1.0f;
    float _8357;
    float _8461;
    float _8742;
    float _8942;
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
            bool _8279 = lampSampleMode(param_3, param_4, param_5) == 1;
            bool _8285;
            if (_8279)
            {
                _8285 = qStart.x >= 0.0f;
            }
            else
            {
                _8285 = _8279;
            }
            bool _8291;
            if (_8285)
            {
                _8291 = qStart.y >= 0.0f;
            }
            else
            {
                _8291 = _8285;
            }
            bool _8299;
            if (_8291)
            {
                _8299 = qStart.x < lotSz.x;
            }
            else
            {
                _8299 = _8291;
            }
            bool _8307;
            if (_8299)
            {
                _8307 = qStart.y < lotSz.y;
            }
            else
            {
                _8307 = _8299;
            }
            if (_8307)
            {
                int2 cg0 = clamp(int2(floor(qStart.xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
                int y0 = vAoYBase + cg0.y;
                int m0 = int((voxelMap.Load(int3(int2(cg0.x, y0), 0)).w * 255.0f) + 0.5f);
                if (m0 == 0)
                {
                    int dCheb = int((voxelMap.Load(int3(int2(vAoSize + cg0.x, y0), 0)).w * 255.0f) + 0.5f);
                    if (dCheb >= 2)
                    {
                        _8357 = min(r + max(dr, (float(dCheb - 1) * 0.125f) / lampChebRate), rEnd);
                    }
                    else
                    {
                        _8357 = rNext;
                    }
                    r = _8357;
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
            bool _8411 = all(bool2(texel.x >= 1.0f.xx.x, texel.y >= 1.0f.xx.y));
            bool _8420;
            if (_8411)
            {
                float2 _8417 = gridSize - 1.0f.xx;
                _8420 = all(bool2(texel.x <= _8417.x, texel.y <= _8417.y));
            }
            else
            {
                _8420 = _8411;
            }
            if (_8420)
            {
                float dToReceiver = max(rEnd - rMid, 0.0f);
                float coneFrac = clamp(dToReceiver / max(dist3D, 0.3499999940395355224609375f), 0.0f, 1.0f);
                float spreadPx = clamp(0.319999992847442626953125f + (lightRadiusScenePx * coneFrac), 0.319999992847442626953125f, 4.400000095367431640625f) * wScale;
                float sourceFade = smoothstep(0.0f, 0.180000007152557373046875f, rMid - rStart);
                if (!isFire)
                {
                    float radial = length(q.xy - lampLot.xy);
                    if (sampleMode == 1)
                    {
                        _8461 = smoothstep(0.4199999868869781494140625f, 0.7200000286102294921875f, radial);
                    }
                    else
                    {
                        _8461 = (1.0f - smoothstep(0.2599999904632568359375f, 0.4199999868869781494140625f, radial)) * smoothstep(0.5f, 0.680000007152557373046875f, lampLot.z - q.z);
                    }
                    sourceFade *= _8461;
                }
                float receiverFade = smoothstep(0.0f, max(0.1599999964237213134765625f, stepLen * 1.5f), rEnd - rMid);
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
                        bool _8529 = !hasColBounds;
                        bool _8553;
                        if (!_8529)
                        {
                            float2 param_9 = q.xy;
                            float param_10 = q.z - halfDz;
                            float param_11 = q.z + halfDz;
                            int param_12 = vAoSize;
                            int param_13 = vAoYBase;
                            float2 param_14 = lotSz;
                            _8553 = voxelColumnOverlap(param_9, param_10, param_11, param_12, param_13, param_14);
                        }
                        else
                        {
                            _8553 = _8529;
                        }
                        if (_8553)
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
                        bool _8612 = !hasColBounds;
                        bool _8659;
                        if (!_8612)
                        {
                            float2 param_30 = qA.xy;
                            float param_31 = q.z - halfDz;
                            float param_32 = q.z + halfDz;
                            int param_33 = vAoSize;
                            int param_34 = vAoYBase;
                            float2 param_35 = lotSz;
                            bool _8635 = voxelColumnOverlap(param_30, param_31, param_32, param_33, param_34, param_35);
                            bool _8658;
                            if (_8635)
                            {
                                float2 param_36 = qB.xy;
                                float param_37 = q.z - halfDz;
                                float param_38 = q.z + halfDz;
                                int param_39 = vAoSize;
                                int param_40 = vAoYBase;
                                float2 param_41 = lotSz;
                                _8658 = voxelColumnOverlap(param_36, param_37, param_38, param_39, param_40, param_41);
                            }
                            else
                            {
                                _8658 = _8635;
                            }
                            _8659 = _8658;
                        }
                        else
                        {
                            _8659 = _8612;
                        }
                        if (_8659)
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
                            _8742 = smoothstep(0.4000000059604644775390625f, 0.64999997615814208984375f, dToReceiver);
                        }
                        else
                        {
                            _8742 = 1.0f;
                        }
                        float simLampGuard = _8742;
                        if (simLampGuard > 0.00999999977648258209228515625f)
                        {
                            float rSimPx = clamp(0.3499999940395355224609375f + ((isFire ? 2.400000095367431640625f : 1.75f) * coneFrac), 0.3499999940395355224609375f, 2.400000095367431640625f) * wScale;
                            float3 param_72 = lampLot + (simRay * rMid);
                            float3 param_73 = simRay * stepLen;
                            float param_74 = 0.180000007152557373046875f;
                            float param_75 = rSimPx;
                            float2 param_76 = rayPerp;
                            float param_77 = (((onFlatFloor > 0.5f) && (onSim < 0.5f)) ? sourceFade : fade) * simLampGuard;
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
                    bool _8823 = sampleMode == 1;
                    bool _8831;
                    if (_8823)
                    {
                        _8831 = (onSim < 0.5f) || (dToReceiver > 0.449999988079071044921875f);
                    }
                    else
                    {
                        _8831 = _8823;
                    }
                    if (_8831)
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
                                _8942 = solidRun + stepLen;
                            }
                            else
                            {
                                _8942 = max(0.0f, solidRun - (2.0f * stepLen));
                            }
                            solidRun = _8942;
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

float3 snowLampLight(float3 light, float coverage)
{
    float peak = max(light.x, max(light.y, light.z));
    if ((peak <= 0.2199999988079071044921875f) || (coverage <= 0.001000000047497451305389404296875f))
    {
        return light;
    }
    float excess = peak - 0.2199999988079071044921875f;
    float compressed = 0.2199999988079071044921875f + (excess / (1.0f + (2.7999999523162841796875f * excess)));
    return light * lerp(1.0f, compressed / peak, smoothstep(0.001000000047497451305389404296875f, 0.3499999940395355224609375f, coverage));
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
    float3 _13413;
    if (tap.w > 0.0199999995529651641845703125f)
    {
        _13413 = tap.xyz / max(tap.w, 0.0500000007450580596923828125f).xxx;
    }
    else
    {
        _13413 = 0.0f.xxx;
    }
    return _13413;
}

float3 gatherRoomBounceGI(float3 here, float2 horizN, float2 nLotXY, float isVertical, float onFlatFloor, float onDynamicSim, int storiesCount)
{
    uint _13430_dummy_parameter;
    int2 bSize = int2(spvTextureSize(bounceMap, uint(0), _13430_dummy_parameter));
    bool _13433 = bSize.x <= 1;
    bool _13441;
    if (!_13433)
    {
        _13441 = ambient_skyExtra.w <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _13441 = _13433;
    }
    if (_13441)
    {
        return 0.0f.xxx;
    }
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _13454;
    if ((orient & 1) == 0)
    {
        _13454 = ambient_drift.zw;
    }
    else
    {
        _13454 = ambient_drift.wz;
    }
    float2 camLotSz = max(_13454, 1.0f.xx);
    bool2 _13471 = (length(horizN) > 0.1500000059604644775390625f).xx;
    float2 surfFwd = normalize(lerp(0.707106769084930419921875f.xx, float2(_13471.x ? horizN.x : 0.707106769084930419921875f.xx.x, _13471.y ? horizN.y : 0.707106769084930419921875f.xx.y), isVertical.xx));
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
    float2 _13621;
    float2 _13628;
    float2 _13635;
    float _13652;
    float _13659;
    float _13667;
    float _13675;
    for (int k = 0; k < 5; k++)
    {
        if (k == 0)
        {
            _13621 = off0;
        }
        else
        {
            if (k == 1)
            {
                _13628 = off1;
            }
            else
            {
                if (k == 2)
                {
                    _13635 = off2;
                }
                else
                {
                    bool2 _13644 = (k == 3).xx;
                    _13635 = float2(_13644.x ? off3.x : off4.x, _13644.y ? off3.y : off4.y);
                }
                _13628 = _13635;
            }
            _13621 = _13628;
        }
        float2 offK = _13621;
        if (k == 0)
        {
            _13652 = w0;
        }
        else
        {
            if (k == 1)
            {
                _13659 = w14.x;
            }
            else
            {
                if (k == 2)
                {
                    _13667 = w14.y;
                }
                else
                {
                    if (k == 3)
                    {
                        _13675 = w14.z;
                    }
                    else
                    {
                        _13675 = w14.w;
                    }
                    _13667 = _13675;
                }
                _13659 = _13667;
            }
            _13652 = _13659;
        }
        float wK = _13652;
        float2 qXY = probeXY + offK;
        bool _13693 = any(bool2(qXY.x < 0.0f.xx.x, qXY.y < 0.0f.xx.y));
        bool _13701;
        if (!_13693)
        {
            _13701 = any(bool2(qXY.x >= camLotSz.x, qXY.y >= camLotSz.y));
        }
        else
        {
            _13701 = _13693;
        }
        if (_13701)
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
    float3 _13756;
    if (wSum > 0.00999999977648258209228515625f)
    {
        _13756 = acc / wSum.xxx;
    }
    else
    {
        _13756 = 0.0f.xxx;
    }
    return _13756;
}

float2 lotSource(float2 camera)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1566;
    if (orientation == 1)
    {
        _1566 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _1580;
        if (orientation == 2)
        {
            _1580 = size - camera;
        }
        else
        {
            float2 _1589;
            if (orientation == 3)
            {
                _1589 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _1589 = camera;
            }
            _1580 = _1589;
        }
        _1566 = _1580;
    }
    return _1566;
}

bool pavedGround(float2 here)
{
    float2 param = here;
    float2 lot = lotSource(param);
    bool _6088 = any(bool2(lot.x < 1.0f.xx.x, lot.y < 1.0f.xx.y));
    bool _6100;
    if (!_6088)
    {
        float2 _6097 = ambient_drift.zw - 1.0f.xx;
        _6100 = any(bool2(lot.x >= _6097.x, lot.y >= _6097.y));
    }
    else
    {
        _6100 = _6088;
    }
    if (_6100)
    {
        float margin = ambient_drift.y;
        if (margin <= 0.0f)
        {
            return false;
        }
        int2 at = int2(floor(lot + margin.xx));
        bool _6120 = any(bool2(at.x < int2(0, 0).x, at.y < int2(0, 0).y));
        bool _6131;
        if (!_6120)
        {
            uint _6128_dummy_parameter;
            int2 _6128 = int2(spvTextureSize(seasonalSurface, uint(0), _6128_dummy_parameter));
            _6131 = any(bool2(at.x >= _6128.x, at.y >= _6128.y));
        }
        else
        {
            _6131 = _6120;
        }
        if (_6131)
        {
            return false;
        }
        int bits = int((seasonalSurface.Load(int3(at, 0)).x * 255.0f) + 0.5f);
        bool paved = (bits & 80) != 0;
        bool waterOrSidewalk = (bits & 160) != 0;
        return paved && (!waterOrSidewalk);
    }
    float2 at_1 = here + ambient_frame.w.xx;
    int2 param_1 = int2(floor(at_1));
    int param_2 = 2;
    int param_3 = 0;
    int floorBits = maskCatAt(param_1, param_2, param_3);
    bool _6177 = (floorBits & 176) == 16;
    bool _6187;
    if (_6177)
    {
        int param_4 = floorBits & 7;
        float2 param_5 = frac(at_1);
        _6187 = inCellPart(param_4, param_5);
    }
    else
    {
        _6187 = _6177;
    }
    return _6187;
}

float2 windowSource(float3 glass, int room, int row)
{
    float2 power = 0.0f.xx;
    float2 _5684;
    for (int i = 0; i < 64; i++)
    {
        if (i >= int(ambient_lamp.x))
        {
            break;
        }
        float4 lamp = ambient_lamps[i];
        float2 param = lamp.xy;
        float param_1 = lamp.z;
        bool param_2 = false;
        float2 param_3 = ambient_frame.xy;
        float3 pos = lotPoint(param, param_1, param_2, param_3);
        float2 at = pos.xy + ambient_frame.w.xx;
        int2 cell = int2(floor(at));
        float _distance = length(pos.xy - glass.xy);
        bool _5633 = _distance >= 7.0f;
        bool _5647;
        if (!_5633)
        {
            int2 param_4 = cell;
            int param_5 = row;
            float2 param_6 = frac(at);
            _5647 = effectiveRoomAt(param_4, param_5, param_6) != room;
        }
        else
        {
            _5647 = _5633;
        }
        if (_5647)
        {
            continue;
        }
        int2 param_7 = cell;
        int param_8 = row;
        float param_9 = glass.z - 1.5f;
        float z = pos.z - floorAt(param_7, param_8, param_9);
        if ((z < (-0.0500000007450580596923828125f)) || (z >= 2.9500000476837158203125f))
        {
            continue;
        }
        float hit = abs(lamp.w) * (1.0f - smoothstep(0.5f, 7.0f, _distance));
        if (lamp.w < 0.0f)
        {
            _5684 = float2(0.0f, hit);
        }
        else
        {
            _5684 = float2(hit, 0.0f);
        }
        power += _5684;
    }
    float total = power.x + power.y;
    return float2(1.0f - exp((-2.599999904632568359375f) * total), power.y / max(total, 9.9999997473787516355514526367188e-05f));
}

float windowVisibility(float3 here, float3 glass)
{
    float3 ray = glass - here;
    float span = length(ray.xy);
    if (span <= 0.3499999940395355224609375f)
    {
        return 1.0f;
    }
    float limit = 1.0f - (0.3499999940395355224609375f / span);
    float2 start = (here.xy + ambient_frame.w.xx) * ambient_frame.z;
    float2 delta = ray.xy * ambient_frame.z;
    uint _5969_dummy_parameter;
    float2 invSize = 1.0f.xx / float2(int2(spvTextureSize(heightMap, uint(0), _5969_dummy_parameter)));
    int steps = int(ceil(limit * max(abs(delta.x), abs(delta.y))));
    float blocked = 0.0f;
    for (int i = 0; i < steps; i++)
    {
        float t = (limit * (float(i) + 0.5f)) / float(steps);
        float2 texel = start + (delta * t);
        float4 tops = (0.5f.xxxx - heightMap.GatherRed(_heightMap_sampler, texel * invSize)) * 128.0f;
        float z = (here.z + (ray.z * t)) + 0.07999999821186065673828125f;
        float penumbra = 0.0599999986588954925537109375f + (0.7200000286102294921875f * t);
        float4 cover = smoothstep((z - penumbra).xxxx, (z + penumbra).xxxx, tops);
        float2 f = frac(texel - 0.5f.xx);
        float sampleCover = lerp(lerp(cover.w, cover.z, f.x), lerp(cover.x, cover.y, f.x), f.y);
        blocked = max(blocked, sampleCover);
        if (blocked > 0.99500000476837158203125f)
        {
            break;
        }
    }
    return 1.0f - blocked;
}

float2 windowGroundLight(float3 here, bool reflectGround, inout float reflection)
{
    reflection = 0.0f;
    float3 reflectedGlass = 0.0f.xxx;
    float2 at = here.xy + ambient_frame.w.xx;
    int2 cell = int2(floor(at));
    int2 param = cell;
    int param_1 = 0;
    float2 param_2 = frac(at);
    if (effectiveRoomAt(param, param_1, param_2) != 0)
    {
        return 0.0f.xx;
    }
    float2 best = 0.0f.xx;
    float3 glass = 0.0f.xxx;
    float2 halfPane = 0.0f.xx;
    float2 normal;
    float2 _6306;
    float2 _6312;
    int room;
    float2 _6379;
    for (int y = -3; y <= 3; y++)
    {
        for (int x = -3; x <= 3; x++)
        {
            int2 tile = cell + int2(x, y);
            int2 param_3 = tile;
            int param_4 = 4;
            int param_5 = 0;
            int edges = maskCatAt(param_3, param_4, param_5) & 192;
            int2 param_6 = tile;
            int param_7 = 0;
            int param_8 = 0;
            int code = maskCatAt(param_6, param_7, param_8);
            bool _6254 = edges == 0;
            bool _6260;
            if (_6254)
            {
                _6260 = (code & 1) == 0;
            }
            else
            {
                _6260 = _6254;
            }
            if (_6260)
            {
                continue;
            }
            for (int axis = 0; axis < 3; axis++)
            {
                float2 center = float2(tile) + 0.5f.xx;
                if (axis == 2)
                {
                    if (((code & 1) == 0) || (code < 2))
                    {
                        continue;
                    }
                    int2 param_9 = tile;
                    int param_10 = 2;
                    int param_11 = 0;
                    int part = maskCatAt(param_9, param_10, param_11) & 7;
                    if (part == 0)
                    {
                        continue;
                    }
                    if (part == 1)
                    {
                        _6306 = float2(-1.0f, 1.0f);
                    }
                    else
                    {
                        if (part == 2)
                        {
                            _6312 = float2(1.0f, -1.0f);
                        }
                        else
                        {
                            bool2 _6318 = (part == 3).xx;
                            _6312 = float2(_6318.x ? 1.0f.xx.x : (-1.0f).xx.x, _6318.y ? 1.0f.xx.y : (-1.0f).xx.y);
                        }
                        _6306 = _6312;
                    }
                    normal = _6306 * 0.707107007503509521484375f;
                    room = code >> 1;
                }
                else
                {
                    if ((edges & ((axis == 0) ? 64 : 128)) == 0)
                    {
                        continue;
                    }
                    bool2 _6339 = (axis == 0).xx;
                    float2 stepDir = float2(_6339.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _6339.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
                    center -= (stepDir * 0.5f);
                    int2 param_12 = tile;
                    int param_13 = 0;
                    float2 param_14 = 0.5f.xx - (stepDir * 0.4900000095367431640625f);
                    int a = effectiveRoomAt(param_12, param_13, param_14);
                    int2 param_15 = tile - int2(stepDir);
                    int param_16 = 0;
                    float2 param_17 = 0.5f.xx + (stepDir * 0.4900000095367431640625f);
                    int b = effectiveRoomAt(param_15, param_16, param_17);
                    if ((a == 0) == (b == 0))
                    {
                        continue;
                    }
                    if (a == 0)
                    {
                        _6379 = stepDir;
                    }
                    else
                    {
                        _6379 = -stepDir;
                    }
                    normal = _6379;
                    room = max(a, b);
                }
                float depth = dot(at - center, normal);
                float side = abs(dot(at - center, float2(-normal.y, normal.x)));
                float width = (axis == 2) ? 0.540000021457672119140625f : 0.4000000059604644775390625f;
                int2 inner = int2(floor(center - (normal * 0.25f)));
                int2 param_18 = inner;
                int param_19 = 0;
                float param_20 = ambient_contact.w + 0.0f;
                float base = floorAt(param_18, param_19, param_20);
                float mirror = 0.0f;
                float travel = 0.0f;
                if ((depth <= 0.0f) || (depth >= 3.0f))
                {
                    continue;
                }
                float weight = smoothstep(0.07999999821186065673828125f, 0.85000002384185791015625f, depth) * (1.0f - smoothstep(0.60000002384185791015625f, 3.0f, depth));
                weight *= (1.0f - smoothstep(width - 0.1599999964237213134765625f, (width + 0.119999997317790985107421875f) + (depth * 0.37999999523162841796875f), side));
                float facing = normal.x + normal.y;
                if (reflectGround && (facing > 0.5f))
                {
                    travel = depth / facing;
                    float h = (here.z + (0.800000011920928955078125f * travel)) - base;
                    float u = abs(dot((at - travel.xx) - center, float2(-normal.y, normal.x)));
                    float blur = 0.180000007152557373046875f + (0.100000001490116119384765625f * travel);
                    mirror = (((1.0f - smoothstep(width - blur, width + blur, u)) * smoothstep(0.430000007152557373046875f, 0.9700000286102294921875f, h)) * (1.0f - smoothstep(1.87000000476837158203125f, 2.4300000667572021484375f, h))) * (1.0f - smoothstep(2.400000095367431640625f, 3.0f, depth));
                }
                bool _6530 = weight <= best.x;
                bool _6536;
                if (_6530)
                {
                    _6536 = mirror <= reflection;
                }
                else
                {
                    _6536 = _6530;
                }
                if (_6536)
                {
                    continue;
                }
                float3 candidate = float3(center - ambient_frame.w.xx, base + 1.5f);
                float3 param_21 = candidate;
                int param_22 = room;
                int param_23 = 0;
                float2 source = windowSource(param_21, param_22, param_23);
                if ((mirror * source.x) > reflection)
                {
                    reflection = mirror * source.x;
                    reflectedGlass = here + float3(-travel, -travel, 0.800000011920928955078125f * travel);
                }
                if ((weight * source.x) > best.x)
                {
                    best = float2(weight * source.x, source.y);
                    glass = candidate;
                    halfPane = float2(-normal.y, normal.x) * (0.699999988079071044921875f * width);
                }
            }
        }
    }
    if (reflection > 0.0f)
    {
        float3 param_24 = here;
        float3 param_25 = reflectedGlass;
        reflection *= windowVisibility(param_24, param_25);
    }
    if (best.x <= 0.0f)
    {
        return best;
    }
    float3 offset = float3(halfPane, 0.0f);
    float3 param_26 = here;
    float3 param_27 = glass;
    float3 param_28 = here;
    float3 param_29 = glass - offset;
    float3 param_30 = here;
    float3 param_31 = glass + offset;
    best.x *= ((0.5f * windowVisibility(param_26, param_27)) + (0.25f * (windowVisibility(param_28, param_29) + windowVisibility(param_30, param_31))));
    return best;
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
    bool _1145 = u.x < 0.2199999988079071044921875f;
    bool _1152;
    if (_1145)
    {
        _1152 = (here & 64) != 0;
    }
    else
    {
        _1152 = _1145;
    }
    if (_1152)
    {
        return true;
    }
    bool _1159 = u.y < 0.2199999988079071044921875f;
    bool _1166;
    if (_1159)
    {
        _1166 = (here & 128) != 0;
    }
    else
    {
        _1166 = _1159;
    }
    if (_1166)
    {
        return true;
    }
    bool _1173 = u.x > 0.7799999713897705078125f;
    bool _1192;
    if (_1173)
    {
        int2 param_6 = at + int2(1, 0);
        int param_7 = 4;
        int param_8 = row;
        int2 param_9 = size;
        int param_10 = bandH;
        int param_11 = stories;
        _1192 = (maskCatFast(param_6, param_7, param_8, param_9, param_10, param_11) & 64) != 0;
    }
    else
    {
        _1192 = _1173;
    }
    if (_1192)
    {
        return true;
    }
    bool _1198 = u.y > 0.7799999713897705078125f;
    bool _1217;
    if (_1198)
    {
        int2 param_12 = at + int2(0, 1);
        int param_13 = 4;
        int param_14 = row;
        int2 param_15 = size;
        int param_16 = bandH;
        int param_17 = stories;
        _1217 = (maskCatFast(param_12, param_13, param_14, param_15, param_16, param_17) & 128) != 0;
    }
    else
    {
        _1217 = _1198;
    }
    if (_1217)
    {
        return true;
    }
    bool _1227 = abs(u.x - u.y) >= 0.2199999988079071044921875f;
    bool _1238;
    if (_1227)
    {
        _1238 = abs((u.x + u.y) - 1.0f) >= 0.2199999988079071044921875f;
    }
    else
    {
        _1238 = _1227;
    }
    if (_1238)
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

float paneEdge(int2 pixel, int2 limit, float depth, float reach)
{
    int2 dx = int2(max(1, int(round(reach))), 0);
    int2 dy = int2(0, max(1, int(round(1.35000002384185791015625f * reach))));
    float left = depthMap.Load(int3(max((pixel - dx), int2(0, 0)), 0)).x;
    float right = depthMap.Load(int3(min((pixel + dx), limit), 0)).x;
    float above = depthMap.Load(int3(max((pixel - dy), int2(0, 0)), 0)).x;
    float below = depthMap.Load(int3(min((pixel + dy), limit), 0)).x;
    float3 gap = smoothstep(0.000600000028498470783233642578125f.xxx, 0.00150000001303851604461669921875f.xxx, float3(max(left, right), above, below) - depth.xxx);
    return max(0.7200000286102294921875f * gap.x, max(gap.y, 0.439999997615814208984375f * gap.z));
}

float windowRim(float3 here, int2 pixel, int2 limit)
{
    float2 at = here.xy + ambient_frame.w.xx;
    int2 cell = int2(floor(at));
    uint _5810_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _5810_dummy_parameter));
    int2 param = cell;
    float param_1 = here.z;
    float param_2 = ambient_contact.w;
    float param_3 = 0.0f;
    int row = storyRowAt(param, param_1, param_2, param_3);
    int2 param_4 = size;
    int2 param_5 = cell;
    float2 param_6 = frac(at);
    int param_7 = row;
    int2 param_8 = size;
    int param_9 = indoorBandH(param_4);
    int param_10 = indoorStories();
    if (!nearWindow(param_5, param_6, param_7, param_8, param_9, param_10))
    {
        return 0.0f;
    }
    float2 inner = at - 0.20000000298023223876953125f.xx;
    float2 outer = at + 0.20000000298023223876953125f.xx;
    int2 param_11 = int2(floor(inner));
    int param_12 = row;
    float2 param_13 = frac(inner);
    int room = effectiveRoomAt(param_11, param_12, param_13);
    bool _5862 = room == 0;
    bool _5877;
    if (!_5862)
    {
        int2 param_14 = int2(floor(outer));
        int param_15 = row;
        float2 param_16 = frac(outer);
        _5877 = effectiveRoomAt(param_14, param_15, param_16) != 0;
    }
    else
    {
        _5877 = _5862;
    }
    if (_5877)
    {
        return 0.0f;
    }
    float depth = depthMap.Load(int3(pixel, 0)).x;
    int2 param_17 = pixel;
    int2 param_18 = limit;
    float param_19 = depth;
    float param_20 = 0.699999988079071044921875f * ambient_view.z;
    int2 param_21 = pixel;
    int2 param_22 = limit;
    float param_23 = depth;
    float param_24 = 1.5f * ambient_view.z;
    float edge = (0.64999997615814208984375f * paneEdge(param_17, param_18, param_19, param_20)) + (0.3499999940395355224609375f * paneEdge(param_21, param_22, param_23, param_24));
    if (edge <= 0.0f)
    {
        return 0.0f;
    }
    float3 param_25 = here;
    int param_26 = room;
    int param_27 = row;
    return edge * windowSource(param_25, param_26, param_27).x;
}

float architecturalExposure(float3 _point)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1619;
    if (orientation == 1)
    {
        _1619 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1633;
        if (orientation == 2)
        {
            _1633 = size - _point.xy;
        }
        else
        {
            float2 _1643;
            if (orientation == 3)
            {
                _1643 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1643 = _point.xy;
            }
            _1633 = _1643;
        }
        _1619 = _1633;
    }
    float2 source = _1619;
    bool _1663 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1671;
    if (!_1663)
    {
        _1671 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1671 = _1663;
    }
    if (_1671)
    {
        return 1.0f;
    }
    uint _1679_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1679_dummy_parameter));
    bool _1686 = mapSize.y >= (mapSize.x * 2);
    bool _1692;
    if (_1686)
    {
        _1692 = mapSize.x > 1;
    }
    else
    {
        _1692 = _1686;
    }
    bool hasBand1 = _1692;
    int2 _1695;
    if (hasBand1)
    {
        _1695 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1695 = mapSize;
    }
    int2 baseSize = _1695;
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
        bool _9234 = length(pT - pixel) < (0.699999988079071044921875f * rP);
        bool _9245;
        if (!_9234)
        {
            _9245 = length(pL - pR) < (0.75f * wP);
        }
        else
        {
            _9245 = _9234;
        }
        if (_9245)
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
        bool _9271 = qML.w < 0.25f;
        bool _9282;
        if (_9271)
        {
            _9282 = abs(qML.z - p0.z) < 14.0f;
        }
        else
        {
            _9282 = _9271;
        }
        bool _9288;
        if (_9282)
        {
            _9288 = qMR.w < 0.25f;
        }
        else
        {
            _9288 = _9282;
        }
        bool _9298;
        if (_9288)
        {
            _9298 = abs(qMR.z - p0.z) < 14.0f;
        }
        else
        {
            _9298 = _9288;
        }
        bool _9304;
        if (_9298)
        {
            _9304 = qT.w < 0.25f;
        }
        else
        {
            _9304 = _9298;
        }
        bool _9315;
        if (_9304)
        {
            _9315 = abs(qT.z - p0.z) < 22.0f;
        }
        else
        {
            _9315 = _9304;
        }
        bool _9321;
        if (_9315)
        {
            _9321 = qL.w < 0.25f;
        }
        else
        {
            _9321 = _9315;
        }
        bool _9331;
        if (_9321)
        {
            _9331 = abs(qL.z - p0.z) < 22.0f;
        }
        else
        {
            _9331 = _9321;
        }
        bool _9337;
        if (_9331)
        {
            _9337 = qR.w < 0.25f;
        }
        else
        {
            _9337 = _9331;
        }
        bool _9347;
        if (_9337)
        {
            _9347 = abs(qR.z - p0.z) < 22.0f;
        }
        else
        {
            _9347 = _9337;
        }
        bool _9358;
        if (_9347)
        {
            _9358 = abs(qL.z - qR.z) < 7.5f;
        }
        else
        {
            _9358 = _9347;
        }
        if (_9358)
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
                bool _9397 = (wFacing > 0.319999992847442626953125f) && (wFacing < 0.89999997615814208984375f);
                bool _9403;
                if (_9397)
                {
                    _9403 = nW.z > 0.3499999940395355224609375f;
                }
                else
                {
                    _9403 = _9397;
                }
                bool _9411;
                if (_9403)
                {
                    _9411 = abs(nW.x) > 0.1500000059604644775390625f;
                }
                else
                {
                    _9411 = _9403;
                }
                if (_9411)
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
            bool _9552 = any(bool2(pML_1.x < 0.5f.xx.x, pML_1.y < 0.5f.xx.y));
            bool _9560;
            if (!_9552)
            {
                _9560 = any(bool2(pML_1.x > maxPx.x, pML_1.y > maxPx.y));
            }
            else
            {
                _9560 = _9552;
            }
            bool _9567;
            if (!_9560)
            {
                _9567 = any(bool2(pMR_1.x < 0.5f.xx.x, pMR_1.y < 0.5f.xx.y));
            }
            else
            {
                _9567 = _9560;
            }
            bool _9575;
            if (!_9567)
            {
                _9575 = any(bool2(pMR_1.x > maxPx.x, pMR_1.y > maxPx.y));
            }
            else
            {
                _9575 = _9567;
            }
            bool _9582;
            if (!_9575)
            {
                _9582 = any(bool2(pT_1.x < 0.5f.xx.x, pT_1.y < 0.5f.xx.y));
            }
            else
            {
                _9582 = _9575;
            }
            bool _9590;
            if (!_9582)
            {
                _9590 = any(bool2(pT_1.x > maxPx.x, pT_1.y > maxPx.y));
            }
            else
            {
                _9590 = _9582;
            }
            bool _9597;
            if (!_9590)
            {
                _9597 = any(bool2(pL_1.x < 0.5f.xx.x, pL_1.y < 0.5f.xx.y));
            }
            else
            {
                _9597 = _9590;
            }
            bool _9605;
            if (!_9597)
            {
                _9605 = any(bool2(pL_1.x > maxPx.x, pL_1.y > maxPx.y));
            }
            else
            {
                _9605 = _9597;
            }
            bool _9612;
            if (!_9605)
            {
                _9612 = any(bool2(pR_1.x < 0.5f.xx.x, pR_1.y < 0.5f.xx.y));
            }
            else
            {
                _9612 = _9605;
            }
            bool _9620;
            if (!_9612)
            {
                _9620 = any(bool2(pR_1.x > maxPx.x, pR_1.y > maxPx.y));
            }
            else
            {
                _9620 = _9612;
            }
            if (_9620)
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
            bool _9646 = qML_1.w < 0.25f;
            bool _9657;
            if (_9646)
            {
                _9657 = abs(qML_1.z - p0.z) < 28.0f;
            }
            else
            {
                _9657 = _9646;
            }
            bool _9663;
            if (_9657)
            {
                _9663 = qMR_1.w < 0.25f;
            }
            else
            {
                _9663 = _9657;
            }
            bool _9673;
            if (_9663)
            {
                _9673 = abs(qMR_1.z - p0.z) < 28.0f;
            }
            else
            {
                _9673 = _9663;
            }
            bool _9679;
            if (_9673)
            {
                _9679 = qT_1.w < 0.25f;
            }
            else
            {
                _9679 = _9673;
            }
            bool _9690;
            if (_9679)
            {
                _9690 = abs(qT_1.z - p0.z) < 48.0f;
            }
            else
            {
                _9690 = _9679;
            }
            bool _9696;
            if (_9690)
            {
                _9696 = qL_1.w < 0.25f;
            }
            else
            {
                _9696 = _9690;
            }
            bool _9706;
            if (_9696)
            {
                _9706 = abs(qL_1.z - p0.z) < 48.0f;
            }
            else
            {
                _9706 = _9696;
            }
            bool _9712;
            if (_9706)
            {
                _9712 = qR_1.w < 0.25f;
            }
            else
            {
                _9712 = _9706;
            }
            bool _9722;
            if (_9712)
            {
                _9722 = abs(qR_1.z - p0.z) < 48.0f;
            }
            else
            {
                _9722 = _9712;
            }
            bool _9732;
            if (_9722)
            {
                _9732 = abs(qL_1.z - qR_1.z) < 20.0f;
            }
            else
            {
                _9732 = _9722;
            }
            if (_9732)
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
                    bool _9768 = wFacing_1 >= 0.920000016689300537109375f;
                    bool _9774;
                    if (_9768)
                    {
                        _9774 = nW_1.z > 0.3499999940395355224609375f;
                    }
                    else
                    {
                        _9774 = _9768;
                    }
                    if (_9774)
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

float3 wetWindowLight(float2 here, float3 albedo, float reflection)
{
    float2 wave = float2(here.x - here.y, here.x + here.y);
    float2 param = wave * float2(2.400000095367431640625f, 6.0f);
    float2 param_1 = wave * float2(1.10000002384185791015625f, 2.7000000476837158203125f);
    float sheen = (0.36000001430511474609375f + (0.839999973773956298828125f * smoothNoise(param))) + (0.319999992847442626953125f * smoothNoise(param_1));
    return (float3(0.185000002384185791015625f, 0.100000001490116119384765625f, 0.04500000178813934326171875f) * (reflection * sheen)) / max(albedo, 0.07999999821186065673828125f.xxx);
}

float3 outdoorAir(float3 light, float3 albedo, float3 here, float height, float sun, float amount)
{
    float season = ambient_drift.x;
    float day = 1.0f - ambient_weather.w;
    float3 grade = 1.0f.xxx;
    float3 mist = float3(0.589999973773956298828125f, 0.680000007152557373046875f, 0.7799999713897705078125f);
    if (season >= 0.0f)
    {
        if (season < 0.5f)
        {
            grade = float3(1.0099999904632568359375f, 1.059999942779541015625f, 1.0299999713897705078125f);
            mist = float3(0.660000026226043701171875f, 0.769999980926513671875f, 0.7200000286102294921875f);
        }
        else
        {
            if (season < 1.5f)
            {
                grade = lerp(float3(0.980000019073486328125f, 1.0f, 1.059999942779541015625f), float3(1.07000005245208740234375f, 1.019999980926513671875f, 0.959999978542327880859375f), sun.xxx);
            }
            else
            {
                if (season < 2.5f)
                {
                    grade = float3(1.12000000476837158203125f, 1.0099999904632568359375f, 0.89999997615814208984375f);
                    mist = float3(0.85000002384185791015625f, 0.689999997615814208984375f, 0.5299999713897705078125f);
                }
                else
                {
                    grade = float3(0.939999997615814208984375f, 1.0f, 1.09000003337860107421875f);
                    mist = float3(0.62000000476837158203125f, 0.7400000095367431640625f, 0.89999997615814208984375f);
                }
            }
        }
    }
    float dawn = 1.0f - smoothstep(0.039999999105930328369140625f, 0.300000011920928955078125f, ambient_tone.w);
    float damp = max(ambient_weather.x, ambient_weather.y);
    float density = (((0.02500000037252902984619140625f * dawn) * day) + (0.01899999938905239105224609375f * damp)) + (0.0040000001899898052215576171875f * ambient_clouds.x);
    float3 graded = light * lerp(1.0f.xxx, grade, day.xxx);
    if (density > 9.9999997473787516355514526367188e-05f)
    {
        float2 param = here.xy;
        float2 source = lotSource(param);
        float2 param_1 = source * 0.14000000059604644775390625f;
        float veil = (density * (0.319999992847442626953125f + (0.680000007152557373046875f * smoothNoise(param_1)))) * (1.0f - smoothstep(0.0f, 3.2000000476837158203125f, height));
        mist = lerp(float3(0.064999997615814208984375f, 0.085000000894069671630859375f, 0.12999999523162841796875f), mist, day.xxx);
        graded = lerp(graded, mist / max(albedo, 0.02199999988079071044921875f.xxx), veil.xxx);
    }
    return lerp(light, graded, amount.xxx);
}

float shaftStrength()
{
    return (((((1.12000000476837158203125f * ambient_clouds.y) * smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, ambient_contact.z)) * (1.0f - smoothstep(0.25f, 0.85000002384185791015625f, ambient_clouds.x))) * (1.0f - smoothstep(0.0500000007450580596923828125f, 0.5f, ambient_weather.x))) * (1.0f - smoothstep(0.25f, 0.819999992847442626953125f, ambient_weather.w))) * smoothstep(0.3499999940395355224609375f, 0.85000002384185791015625f, ambient_view.z);
}

float2 shadowProjection()
{
    float2 slope = ambient_sunLot.xy / max(ambient_sunLot.z, 0.180000007152557373046875f).xx;
    return float2(32.0f * (slope.x - slope.y), (16.0f * (slope.x + slope.y)) - 40.0f) * (ambient_view.z / ambient_extent.w);
}

float windowShaft(float3 here, float floorZ, int row)
{
    float z = max(here.z - floorZ, 0.0f);
    float span = 2.25f - z;
    if (span < 0.07999999821186065673828125f)
    {
        return 0.0f;
    }
    float2 projection = shadowProjection();
    float2 start = gl_FragCoord.xy - (projection * z);
    uint _2823_dummy_parameter;
    float2 size = float2(int2(spvTextureSize(sunShadowMap, uint(0), _2823_dummy_parameter)));
    float2 at = here.xy + ambient_frame.w.xx;
    int2 param = int2(floor(at));
    int param_1 = row;
    float2 param_2 = frac(at);
    int room = effectiveRoomAt(param, param_1, param_2);
    if (room == 0)
    {
        return 0.0f;
    }
    float sum = 0.0f;
    for (int i = 0; i < 12; i++)
    {
        float rise = (float(i) + 0.5f) * (span / 12.0f);
        float2 _point = at + (1.25f * rise).xx;
        int2 param_3 = int2(floor(_point));
        int param_4 = row;
        float2 param_5 = frac(_point);
        if (effectiveRoomAt(param_3, param_4, param_5) != room)
        {
            break;
        }
        float2 tap = start - (projection * rise);
        bool _2895 = any(bool2(tap.x < 0.5f.xx.x, tap.y < 0.5f.xx.y));
        bool _2905;
        if (!_2895)
        {
            float2 _2902 = size - 0.5f.xx;
            _2905 = any(bool2(tap.x > _2902.x, tap.y > _2902.y));
        }
        else
        {
            _2905 = _2895;
        }
        if (_2905)
        {
            break;
        }
        float window = sunShadowMap.SampleLevel(_sunShadowMap_sampler, tap / size, 0.0f).y;
        sum += (window * (1.0f - smoothstep(1.4500000476837158203125f, 2.25f, rise + z)));
    }
    return min(1.0f, sum * (span / 9.0f));
}

void frag_main()
{
    float _14142;
    if (ambient_extent.w > 0.5f)
    {
        _14142 = ambient_extent.w;
    }
    else
    {
        _14142 = 1.0f;
    }
    float ambScale = _14142;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _14163 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _14174;
    if (!_14163)
    {
        _14174 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _14174 = _14163;
    }
    if (_14174)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 pixel = float2(fullPx) + 0.5f.xx;
    float2 param_2 = pixel;
    float4 centre = positionAt(param_2);
    bool _14207 = centre.w > 0.25f;
    bool _14213;
    if (_14207)
    {
        _14213 = centre.w < 0.75f;
    }
    else
    {
        _14213 = _14207;
    }
    bool _14227;
    if (_14213)
    {
        _14227 = int((builtSurfaceMap.Load(int3(int2(pixel), 0)).w * 4.0f) + 0.5f) == 2;
    }
    else
    {
        _14227 = _14213;
    }
    bool builtMeshFace = _14227;
    if (centre.w > 0.75f)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    float scale = ambient_view.z;
    bool _14240 = ambient_drift.y <= 0.0f;
    bool _14248;
    if (_14240)
    {
        uint _14245_dummy_parameter;
        _14248 = int2(spvTextureSize(seasonalSurface, uint(0), _14245_dummy_parameter)).x > 1;
    }
    else
    {
        _14248 = _14240;
    }
    float4 _14249;
    if (_14248)
    {
        _14249 = seasonalSurface.Load(int3(fullPx, 0));
    }
    else
    {
        _14249 = 0.0f.xxxx;
    }
    float4 lift = _14249;
    bool onSnow = lift.z > 0.5f;
    float _14265;
    if (builtMeshFace)
    {
        _14265 = groundMap.Load(int3(fullPx, 0)).x - (0.0030000000260770320892333984375f * ambient_view.w);
    }
    else
    {
        float _14279;
        if (onSnow)
        {
            _14279 = depthMap.Load(int3(fullPx, 0)).x;
        }
        else
        {
            int2 param_3 = fullPx;
            float param_4 = depthMap.Load(int3(fullPx, 0)).x;
            float param_5 = scale;
            int2 param_6 = limitPx;
            _14279 = closeSpritePinholesDepth(param_3, param_4, param_5, param_6);
        }
        _14265 = _14279;
    }
    float closedCentreDepth = _14265;
    if (closedCentreDepth < 1.0f)
    {
        centre.z = ((0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f) * 27.7128124237060546875f;
        centre.w = 0.0f;
    }
    float3 p = centre.xyz;
    float3 pSmooth = p;
    bool hasVertGrad = true;
    bool isSprite = centre.w < 0.25f;
    float _14325;
    if (isSprite)
    {
        _14325 = clamp(2.599999904632568359375f * scale, max(2.599999904632568359375f, ambScale * 1.35000002384185791015625f), max(5.5f, 2.599999904632568359375f * scale));
    }
    else
    {
        _14325 = clamp(1.75f * scale, max(1.75f, ambScale), max(4.0f, 1.75f * scale));
    }
    float _step = _14325;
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
    bool _14399 = leftP.w < 0.75f;
    bool _14407;
    if (_14399)
    {
        _14407 = (leftP.w < 0.25f) == isSprite;
    }
    else
    {
        _14407 = _14399;
    }
    bool _14418;
    if (_14407)
    {
        _14418 = abs(p.z - left.z) < maxCont;
    }
    else
    {
        _14418 = _14407;
    }
    bool lOk = _14418;
    bool _14422 = rightP.w < 0.75f;
    bool _14430;
    if (_14422)
    {
        _14430 = (rightP.w < 0.25f) == isSprite;
    }
    else
    {
        _14430 = _14422;
    }
    bool _14441;
    if (_14430)
    {
        _14441 = abs(right.z - p.z) < maxCont;
    }
    else
    {
        _14441 = _14430;
    }
    bool rOk = _14441;
    bool _14445 = upP.w < 0.75f;
    bool _14453;
    if (_14445)
    {
        _14453 = (upP.w < 0.25f) == isSprite;
    }
    else
    {
        _14453 = _14445;
    }
    bool _14464;
    if (_14453)
    {
        _14464 = abs(p.z - up.z) < maxCont;
    }
    else
    {
        _14464 = _14453;
    }
    bool uOk = _14464;
    bool _14468 = downP.w < 0.75f;
    bool _14476;
    if (_14468)
    {
        _14476 = (downP.w < 0.25f) == isSprite;
    }
    else
    {
        _14476 = _14468;
    }
    bool _14487;
    if (_14476)
    {
        _14487 = abs(down.z - p.z) < maxCont;
    }
    else
    {
        _14487 = _14476;
    }
    bool dOk = _14487;
    float creaseTol = max(2.2000000476837158203125f, (0.550000011920928955078125f * _step) / max(scale, 0.25f));
    float dLx = p.z - left.z;
    float dRx = right.z - p.z;
    float dUy = p.z - up.z;
    float dDy = down.z - p.z;
    bool _14523 = lOk && rOk;
    bool _14532;
    if (_14523)
    {
        _14532 = abs(dRx - dLx) < creaseTol;
    }
    else
    {
        _14532 = _14523;
    }
    bool _14539;
    if (_14532)
    {
        _14539 = (dRx * dLx) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _14539 = _14532;
    }
    bool xSmooth = _14539;
    bool _14543 = uOk && dOk;
    bool _14552;
    if (_14543)
    {
        _14552 = abs(dDy - dUy) < creaseTol;
    }
    else
    {
        _14552 = _14543;
    }
    bool _14559;
    if (_14552)
    {
        _14559 = (dDy * dUy) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _14559 = _14552;
    }
    bool ySmooth = _14559;
    float dxSpan = _step;
    float dySpan = _step;
    float3 _14566;
    if (xSmooth)
    {
        _14566 = (right - left) * 0.5f;
    }
    else
    {
        float3 _14575;
        if (lOk)
        {
            _14575 = p - left;
        }
        else
        {
            float3 _14583;
            if (rOk)
            {
                _14583 = right - p;
            }
            else
            {
                _14583 = float3(_step / max(scale, 0.25f), 0.0f, 0.0f);
            }
            _14575 = _14583;
        }
        _14566 = _14575;
    }
    float3 dx = _14566;
    float3 _14600;
    if (ySmooth)
    {
        _14600 = (down - up) * 0.5f;
    }
    else
    {
        float3 _14609;
        if (uOk)
        {
            _14609 = p - up;
        }
        else
        {
            float3 _14617;
            if (dOk)
            {
                _14617 = down - p;
            }
            else
            {
                _14617 = float3(0.0f, _step / max(scale, 0.25f), 0.0f);
            }
            _14609 = _14617;
        }
        _14600 = _14609;
    }
    float3 dy = _14600;
    float fineStep = max(1.0f, ambScale);
    bool _14639 = (!lOk) && (!rOk);
    bool _14646;
    if (_14639)
    {
        _14646 = _step > (fineStep + 0.5f);
    }
    else
    {
        _14646 = _14639;
    }
    if (_14646)
    {
        float fineMaxCont = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_11 = pixel - float2(fineStep, 0.0f);
        float4 lfP = positionAt(param_11);
        float2 param_12 = pixel + float2(fineStep, 0.0f);
        float4 rfP = positionAt(param_12);
        bool _14674 = lfP.w < 0.75f;
        bool _14682;
        if (_14674)
        {
            _14682 = (lfP.w < 0.25f) == isSprite;
        }
        else
        {
            _14682 = _14674;
        }
        bool _14693;
        if (_14682)
        {
            _14693 = abs(p.z - lfP.z) < fineMaxCont;
        }
        else
        {
            _14693 = _14682;
        }
        bool lfOk = _14693;
        bool _14697 = rfP.w < 0.75f;
        bool _14705;
        if (_14697)
        {
            _14705 = (rfP.w < 0.25f) == isSprite;
        }
        else
        {
            _14705 = _14697;
        }
        bool _14716;
        if (_14705)
        {
            _14716 = abs(rfP.z - p.z) < fineMaxCont;
        }
        else
        {
            _14716 = _14705;
        }
        bool rfOk = _14716;
        if (lfOk || rfOk)
        {
            dxSpan = fineStep;
            float3 _14726;
            if (lfOk && rfOk)
            {
                _14726 = (rfP.xyz - lfP.xyz) * 0.5f;
            }
            else
            {
                float3 _14737;
                if (lfOk)
                {
                    _14737 = p - lfP.xyz;
                }
                else
                {
                    _14737 = rfP.xyz - p;
                }
                _14726 = _14737;
            }
            dx = _14726;
        }
    }
    hasVertGrad = uOk || dOk;
    bool _14758 = (!uOk) && (!dOk);
    bool _14765;
    if (_14758)
    {
        _14765 = _step > (fineStep + 0.5f);
    }
    else
    {
        _14765 = _14758;
    }
    if (_14765)
    {
        float fineMaxCont_1 = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_13 = pixel - float2(0.0f, fineStep);
        float4 ufP = positionAt(param_13);
        float2 param_14 = pixel + float2(0.0f, fineStep);
        float4 dfP = positionAt(param_14);
        bool _14792 = ufP.w < 0.75f;
        bool _14800;
        if (_14792)
        {
            _14800 = (ufP.w < 0.25f) == isSprite;
        }
        else
        {
            _14800 = _14792;
        }
        bool _14811;
        if (_14800)
        {
            _14811 = abs(p.z - ufP.z) < fineMaxCont_1;
        }
        else
        {
            _14811 = _14800;
        }
        bool ufOk = _14811;
        bool _14815 = dfP.w < 0.75f;
        bool _14823;
        if (_14815)
        {
            _14823 = (dfP.w < 0.25f) == isSprite;
        }
        else
        {
            _14823 = _14815;
        }
        bool _14834;
        if (_14823)
        {
            _14834 = abs(dfP.z - p.z) < fineMaxCont_1;
        }
        else
        {
            _14834 = _14823;
        }
        bool dfOk = _14834;
        hasVertGrad = ufOk || dfOk;
        if (hasVertGrad)
        {
            dySpan = fineStep;
            float3 _14845;
            if (ufOk && dfOk)
            {
                _14845 = (dfP.xyz - ufP.xyz) * 0.5f;
            }
            else
            {
                float3 _14856;
                if (ufOk)
                {
                    _14856 = p - ufP.xyz;
                }
                else
                {
                    _14856 = dfP.xyz - p;
                }
                _14845 = _14856;
            }
            dy = _14845;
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
        bool _14931;
        if (lOk)
        {
            _14931 = l2P.w < 0.25f;
        }
        else
        {
            _14931 = lOk;
        }
        bool _14942;
        if (_14931)
        {
            _14942 = abs(left.z - l2.z) < maxCont;
        }
        else
        {
            _14942 = _14931;
        }
        bool _14953;
        if (_14942)
        {
            _14953 = abs(p.z - l2.z) < maxCont2;
        }
        else
        {
            _14953 = _14942;
        }
        bool _14970;
        if (_14953)
        {
            _14970 = abs((p.z - left.z) - (left.z - l2.z)) < creaseTol;
        }
        else
        {
            _14970 = _14953;
        }
        bool l2Ok = _14970;
        bool _14978;
        if (rOk)
        {
            _14978 = r2P.w < 0.25f;
        }
        else
        {
            _14978 = rOk;
        }
        bool _14989;
        if (_14978)
        {
            _14989 = abs(r2.z - right.z) < maxCont;
        }
        else
        {
            _14989 = _14978;
        }
        bool _15000;
        if (_14989)
        {
            _15000 = abs(r2.z - p.z) < maxCont2;
        }
        else
        {
            _15000 = _14989;
        }
        bool _15017;
        if (_15000)
        {
            _15017 = abs((r2.z - right.z) - (right.z - p.z)) < creaseTol;
        }
        else
        {
            _15017 = _15000;
        }
        bool r2Ok = _15017;
        bool _15025;
        if (uOk)
        {
            _15025 = u2P.w < 0.25f;
        }
        else
        {
            _15025 = uOk;
        }
        bool _15036;
        if (_15025)
        {
            _15036 = abs(up.z - u2.z) < maxCont;
        }
        else
        {
            _15036 = _15025;
        }
        bool _15047;
        if (_15036)
        {
            _15047 = abs(p.z - u2.z) < maxCont2;
        }
        else
        {
            _15047 = _15036;
        }
        bool _15064;
        if (_15047)
        {
            _15064 = abs((p.z - up.z) - (up.z - u2.z)) < creaseTol;
        }
        else
        {
            _15064 = _15047;
        }
        bool u2Ok = _15064;
        bool _15072;
        if (dOk)
        {
            _15072 = d2P.w < 0.25f;
        }
        else
        {
            _15072 = dOk;
        }
        bool _15083;
        if (_15072)
        {
            _15083 = abs(d2.z - down.z) < maxCont;
        }
        else
        {
            _15083 = _15072;
        }
        bool _15094;
        if (_15083)
        {
            _15094 = abs(d2.z - p.z) < maxCont2;
        }
        else
        {
            _15094 = _15083;
        }
        bool _15111;
        if (_15094)
        {
            _15111 = abs((d2.z - down.z) - (down.z - p.z)) < creaseTol;
        }
        else
        {
            _15111 = _15094;
        }
        bool d2Ok = _15111;
        if ((xSmooth && l2Ok) && r2Ok)
        {
            dx = (r2 - l2) * 0.25f;
        }
        else
        {
            if (((!xSmooth) && lOk) && rOk)
            {
                float _15134;
                if (l2Ok)
                {
                    _15134 = abs((p.z - left.z) - (left.z - l2.z));
                }
                else
                {
                    _15134 = 10000.0f;
                }
                float errL = _15134;
                float _15154;
                if (r2Ok)
                {
                    _15154 = abs((r2.z - right.z) - (right.z - p.z));
                }
                else
                {
                    _15154 = 10000.0f;
                }
                float errR = _15154;
                float3 _15174;
                if (errR < errL)
                {
                    float3 _15178;
                    if (r2Ok)
                    {
                        _15178 = (r2 - p) * 0.5f;
                    }
                    else
                    {
                        _15178 = right - p;
                    }
                    _15174 = _15178;
                }
                else
                {
                    float3 _15192;
                    if (l2Ok)
                    {
                        _15192 = (p - l2) * 0.5f;
                    }
                    else
                    {
                        _15192 = p - left;
                    }
                    _15174 = _15192;
                }
                dx = _15174;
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
                float _15227;
                if (u2Ok)
                {
                    _15227 = abs((p.z - up.z) - (up.z - u2.z));
                }
                else
                {
                    _15227 = 10000.0f;
                }
                float errU = _15227;
                float _15246;
                if (d2Ok)
                {
                    _15246 = abs((d2.z - down.z) - (down.z - p.z));
                }
                else
                {
                    _15246 = 10000.0f;
                }
                float errD = _15246;
                float3 _15266;
                if (errD < errU)
                {
                    float3 _15270;
                    if (d2Ok)
                    {
                        _15270 = (d2 - p) * 0.5f;
                    }
                    else
                    {
                        _15270 = down - p;
                    }
                    _15266 = _15270;
                }
                else
                {
                    float3 _15284;
                    if (u2Ok)
                    {
                        _15284 = (p - u2) * 0.5f;
                    }
                    else
                    {
                        _15284 = p - up;
                    }
                    _15266 = _15284;
                }
                dy = _15266;
            }
        }
        float zSum = p.z * 2.0f;
        float zW = 2.0f;
        bool _15309;
        if (lOk)
        {
            _15309 = xSmooth || (!rOk);
        }
        else
        {
            _15309 = lOk;
        }
        bool _15319;
        if (_15309)
        {
            _15319 = abs(left.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _15319 = _15309;
        }
        if (_15319)
        {
            zSum += left.z;
            zW += 1.0f;
        }
        bool _15335;
        if (rOk)
        {
            _15335 = xSmooth || (!lOk);
        }
        else
        {
            _15335 = rOk;
        }
        bool _15345;
        if (_15335)
        {
            _15345 = abs(right.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _15345 = _15335;
        }
        if (_15345)
        {
            zSum += right.z;
            zW += 1.0f;
        }
        bool _15361;
        if (uOk)
        {
            _15361 = ySmooth || (!dOk);
        }
        else
        {
            _15361 = uOk;
        }
        bool _15371;
        if (_15361)
        {
            _15371 = abs(up.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _15371 = _15361;
        }
        if (_15371)
        {
            zSum += up.z;
            zW += 1.0f;
        }
        bool _15387;
        if (dOk)
        {
            _15387 = ySmooth || (!uOk);
        }
        else
        {
            _15387 = dOk;
        }
        bool _15397;
        if (_15387)
        {
            _15397 = abs(down.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _15397 = _15387;
        }
        if (_15397)
        {
            zSum += down.z;
            zW += 1.0f;
        }
        bool _15408 = xSmooth && l2Ok;
        bool _15419;
        if (_15408)
        {
            _15419 = abs(l2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _15419 = _15408;
        }
        if (_15419)
        {
            zSum += (l2.z * 0.5f);
            zW += 0.5f;
        }
        bool _15431 = xSmooth && r2Ok;
        bool _15441;
        if (_15431)
        {
            _15441 = abs(r2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _15441 = _15431;
        }
        if (_15441)
        {
            zSum += (r2.z * 0.5f);
            zW += 0.5f;
        }
        bool _15453 = ySmooth && u2Ok;
        bool _15463;
        if (_15453)
        {
            _15463 = abs(u2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _15463 = _15453;
        }
        if (_15463)
        {
            zSum += (u2.z * 0.5f);
            zW += 0.5f;
        }
        bool _15475 = ySmooth && d2Ok;
        bool _15485;
        if (_15475)
        {
            _15485 = abs(d2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _15485 = _15475;
        }
        if (_15485)
        {
            zSum += (d2.z * 0.5f);
            zW += 0.5f;
        }
        pSmooth.z = zSum / zW;
    }
    float3 rawCross = cross(dy, dx);
    float rawLen = length(rawCross);
    float3 _15509;
    if (rawLen > 9.9999997473787516355514526367188e-06f)
    {
        _15509 = rawCross / rawLen.xxx;
    }
    else
    {
        _15509 = float3(0.0f, 0.0f, 1.0f);
    }
    float3 n = _15509;
    if (n.z < 0.0f)
    {
        n = -n;
    }
    float3 nSurf = n;
    float gradJump = max(abs(dx.z) / max(dxSpan / scale, 0.5f), abs(dy.z) / max(dySpan / scale, 0.5f));
    float3 _15549;
    if (centre.w > 0.25f)
    {
        _15549 = n;
    }
    else
    {
        _15549 = normalize(lerp(n, float3(0.0f, 0.0f, 1.0f), 0.25f.xxx));
    }
    float3 normal = _15549;
    uint _15562_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _15562_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    int _15569;
    if (hasVoxels)
    {
        int2 param_19 = vSize;
        _15569 = voxelAoRows(param_19);
    }
    else
    {
        _15569 = 1;
    }
    int vAoRows = _15569;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _15596 = hasVoxels && (vAoSize > 0);
    bool _15605;
    if (_15596)
    {
        _15605 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _15605 = _15596;
    }
    bool hasColBounds = _15605;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    bool _15626 = centre.w < 0.25f;
    bool _15635;
    if (_15626)
    {
        uint _15632_dummy_parameter;
        _15635 = int2(spvTextureSize(simMaskMap, uint(0), _15632_dummy_parameter)).x > 1;
    }
    else
    {
        _15635 = _15626;
    }
    float _15636;
    if (_15635)
    {
        _15636 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x;
    }
    else
    {
        _15636 = 0.0f;
    }
    float simMaskVal = _15636;
    float onAvatarMask = smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, simMaskVal);
    float occlusion = 1.0f;
    float3 bentNormal = normal;
    bool hasObjectGTAO = false;
    bool worldSpaceAO = true;
    float _15661;
    if (centre.w < 0.25f)
    {
        _15661 = (0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f;
    }
    else
    {
        _15661 = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
    }
    float key = _15661;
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
        bool _15703 = ambient_sunLot.w > 0.0f;
        bool _15711;
        if (_15703)
        {
            uint _15708_dummy_parameter;
            _15711 = int2(spvTextureSize(overheadMap, uint(0), _15708_dummy_parameter)).x > 1;
        }
        else
        {
            _15711 = _15703;
        }
        if (_15711)
        {
            float2 param_24 = pixel;
            float gAtHere = groundAt(param_24);
            float _15721;
            if (gAtHere > (-10000.0f))
            {
                float2 param_25 = p.xy;
                float param_26 = gAtHere / 27.7128124237060546875f;
                bool param_27 = true;
                float2 param_28 = ambient_frame.xy;
                _15721 = lotPoint(param_25, param_26, param_27, param_28).z;
            }
            else
            {
                float2 param_29 = here.xy;
                float param_30 = ambient_contact.w;
                _15721 = terrainBaseClamped(param_29, param_30);
            }
            float fallbackBaseZ = _15721;
            float2 param_31 = here.xy;
            float param_32 = fallbackBaseZ;
            float groundBaseZ = terrainBaseAt(param_31, param_32);
            riseHere = max(0.0f, here.z - groundBaseZ) * 40.0f;
        }
        else
        {
            float2 param_33 = pixel;
            bool _15763 = groundAt(param_33) < (-10000.0f);
            bool _15772;
            if (!_15763)
            {
                float2 param_34 = pixel + float2(0.0f, 4.0f);
                _15772 = groundAt(param_34) < (-10000.0f);
            }
            else
            {
                _15772 = _15763;
            }
            float _15773;
            if (_15772)
            {
                _15773 = max(20.0f, (here.z - ambient_contact.w) * 40.0f);
            }
            else
            {
                float2 param_35 = pixel;
                float param_36 = p.z;
                _15773 = riseAt(param_35, param_36);
            }
            riseHere = _15773;
        }
    }
    float _15801;
    if ((centre.w > 0.25f) || (riseHere >= 6.0f))
    {
        _15801 = 1.0f;
    }
    else
    {
        float2 param_37 = pixel;
        float param_38 = here.z;
        float param_39 = scale;
        _15801 = spriteFlatness(param_37, param_38, param_39);
    }
    float onGround = (1.0f - smoothstep(2.0f, 6.0f, riseHere)) * _15801;
    float4 param_40 = lift;
    float3 snowOffset = snowSurfaceOffset(param_40);
    if (onSnow)
    {
        here += snowOffset;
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
    float _15866;
    if (candUpperRow < storiesCount)
    {
        int2 param_44 = hereCell;
        int param_45 = candUpperRow;
        float param_46 = -100.0f;
        _15866 = floorAt(param_44, param_45, param_46);
    }
    else
    {
        _15866 = -100.0f;
    }
    float floor2Z = _15866;
    float _15882;
    if (floor2Z > (-50.0f))
    {
        _15882 = (1.0f - smoothstep(0.07999999821186065673828125f, 0.2199999988079071044921875f, abs(here.z - floor2Z))) * smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _15882 = 0.0f;
    }
    float onLevel2Floor = _15882;
    float _15901;
    if (floor2Z > (-50.0f))
    {
        _15901 = floor2Z;
    }
    else
    {
        float _15909;
        if (candUpperRow < storiesCount)
        {
            _15909 = hereBase0 + (float(candUpperRow) * 2.9500000476837158203125f);
        }
        else
        {
            _15909 = -100.0f;
        }
        _15901 = _15909;
    }
    float seamZ = _15901;
    float rimKeyShift = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f))) * 0.100000001490116119384765625f;
    float4 built = builtSurfaceMap.Load(int3(int2(pixel), 0));
    int _15938;
    if ((centre.w < 0.25f) && (!onSnow))
    {
        _15938 = int((built.w * 4.0f) + 0.5f);
    }
    else
    {
        _15938 = 0;
    }
    int builtKind = _15938;
    bool _15950 = builtKind == 1;
    bool _15959;
    if (_15950)
    {
        int2 param_47 = hereCell;
        int param_48 = 1;
        int param_49 = 0;
        _15959 = maskCatAt(param_47, param_48, param_49) != 0;
    }
    else
    {
        _15959 = _15950;
    }
    bool _15968;
    if (_15959)
    {
        _15968 = abs(here.z - hereBase0) < 0.1500000059604644775390625f;
    }
    else
    {
        _15968 = _15959;
    }
    float _15969;
    if (_15968)
    {
        _15969 = smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _15969 = 0.0f;
    }
    float onRaisedFloor = _15969;
    onGround = max(onGround, onRaisedFloor);
    float slabRim = 0.0f;
    float slabDz = 0.0f;
    bool _15989 = ((builtKind == 0) || (builtKind == 1)) && (!onSnow);
    bool _15995;
    if (_15989)
    {
        _15995 = centre.w < 0.25f;
    }
    else
    {
        _15995 = _15989;
    }
    bool _15998 = _15995 && (seamZ > (-50.0f));
    bool _16006;
    if (_15998)
    {
        _16006 = here.z >= (seamZ - 0.0599999986588954925537109375f);
    }
    else
    {
        _16006 = _15998;
    }
    bool _16014;
    if (_16006)
    {
        _16014 = here.z <= (seamZ + 0.23999999463558197021484375f);
    }
    else
    {
        _16014 = _16006;
    }
    if (_16014)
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
            float _16101 = matchArchWall(param_55, param_56, param_57, param_58, param_59, param_60);
            float3 tmpPos = param_59;
            float2 tmpN = param_60;
            float rimWall = _16101;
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
    uint _16121_dummy_parameter;
    bool _16128 = ((int2(spvTextureSize(simMaskMap, uint(0), _16121_dummy_parameter)).x <= 1) && (onDynamicSim < 0.9900000095367431640625f)) && hasVoxels;
    bool _16134;
    if (_16128)
    {
        _16134 = ambient_shadowView.w > 0.5f;
    }
    else
    {
        _16134 = _16128;
    }
    bool _16140;
    if (_16134)
    {
        _16140 = centre.w < 0.25f;
    }
    else
    {
        _16140 = _16134;
    }
    if (_16140)
    {
        float2 wpSelf = ambient_shadowView.xy + (p.xy * ambient_shadowView.z);
        bool _16157 = wpSelf.x >= ambient_dynShadowBounds.x;
        bool _16165;
        if (_16157)
        {
            _16165 = wpSelf.y >= ambient_dynShadowBounds.y;
        }
        else
        {
            _16165 = _16157;
        }
        bool _16173;
        if (_16165)
        {
            _16173 = wpSelf.x <= ambient_dynShadowBounds.z;
        }
        else
        {
            _16173 = _16165;
        }
        bool _16181;
        if (_16173)
        {
            _16181 = wpSelf.y <= ambient_dynShadowBounds.w;
        }
        else
        {
            _16181 = _16173;
        }
        if (_16181)
        {
            uint _16187_dummy_parameter;
            float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _16187_dummy_parameter)));
            bool _16191 = all(bool2(wpSelf.x >= 0.0f.xx.x, wpSelf.y >= 0.0f.xx.y));
            bool _16198;
            if (_16191)
            {
                _16198 = all(bool2(wpSelf.x < wSize.x, wpSelf.y < wSize.y));
            }
            else
            {
                _16198 = _16191;
            }
            if (_16198)
            {
                float wSelf = worldDepthMap.Load(int3(clamp(int2(floor(wpSelf)), int2(0, 0), int2(wSize) - int2(1, 1)), 0)).x;
                bool _16215 = wSelf < 0.99989998340606689453125f;
                bool _16225;
                if (_16215)
                {
                    _16225 = abs(((0.62000000476837158203125f - wSelf) / 0.0030000000260770320892333984375f) - key) < 0.07999999821186065673828125f;
                }
                else
                {
                    _16225 = _16215;
                }
                if (_16225)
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
        bool _16260 = builtKind == 0;
        bool _16269;
        if (!_16260)
        {
            _16269 = (builtKind == 1) && (slabRim > 0.5f);
        }
        else
        {
            _16269 = _16260;
        }
        bool _16274 = (_16269 && worldSpaceAO) && (!onSnow);
        bool _16280;
        if (_16274)
        {
            _16280 = centre.w < 0.25f;
        }
        else
        {
            _16280 = _16274;
        }
        if (((_16280 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f))
        {
            float _16297;
            if (hasVertGrad && (slabRim < 0.5f))
            {
                _16297 = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
            }
            else
            {
                _16297 = 0.0f;
            }
            float upCheck = _16297;
            float wallStoryRel = max(0.0f, (here.z - hereBase0) - (floor(max(0.0f, (here.z - hereBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f) * 2.9500000476837158203125f));
            float midWallBand = smoothstep(0.4600000083446502685546875f, 0.60000002384185791015625f, wallStoryRel) * (1.0f - smoothstep(2.6700000762939453125f, 2.809999942779541015625f, wallStoryRel));
            float upLo = lerp(0.2800000011920928955078125f, 0.560000002384185791015625f, midWallBand);
            float upHi = lerp(0.439999997615814208984375f, 0.7200000286102294921875f, midWallBand);
            if (upCheck < upHi)
            {
                float wallKey = key - (slabRim * rimKeyShift);
                float _16362;
                if (slabRim > 0.5f)
                {
                    _16362 = 0.0f;
                }
                else
                {
                    _16362 = nSurf.x;
                }
                float3 param_64 = here + float3(0.0f, 0.0f, slabDz);
                float2 param_65 = p.xy - float2(0.0f, 40.0f * slabDz);
                float param_66 = wallKey + (0.800000011920928955078125f * slabDz);
                float param_67 = _16362;
                float3 param_68;
                float2 param_69;
                float _16375 = matchArchWall(param_64, param_65, param_66, param_67, param_68, param_69);
                matchedWallPos = param_68;
                matchedWallN = param_69;
                archWallMatch = _16375;
                if (archWallMatch > 0.001000000047497451305389404296875f)
                {
                    if (slabRim > 0.5f)
                    {
                        matchedWallPos.z = here.z;
                    }
                    archWallMatch *= (1.0f - smoothstep(upLo, upHi, upCheck));
                    float _16399;
                    if (slabRim > 0.5f)
                    {
                        _16399 = 0.0f;
                    }
                    else
                    {
                        _16399 = smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, dot(here.xy - matchedWallPos.xy, matchedWallN));
                    }
                    float frontOfWall = _16399;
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
    bool _16447 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.5f);
    bool _16453;
    if (_16447)
    {
        _16453 = centre.w < 0.25f;
    }
    else
    {
        _16453 = _16447;
    }
    bool _16456 = _16453 && (onLevel2Floor < 0.25f);
    bool _16462;
    if (_16456)
    {
        _16462 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _16462 = _16456;
    }
    bool _16466 = _16462 && (riseHere > 108.0f);
    bool _16473;
    if (_16466)
    {
        float3 param_77 = here;
        _16473 = indoors(param_77) < 0.20000000298023223876953125f;
    }
    else
    {
        _16473 = _16466;
    }
    float _16474;
    if (_16473)
    {
        _16474 = (smoothstep(108.0f, 116.0f, riseHere) * smoothstep(0.319999992847442626953125f, 0.60000002384185791015625f, dot(normal, float3(0.0f, -0.866025388240814208984375f, 0.5f)))) * (1.0f - archWallMatch);
    }
    else
    {
        _16474 = 0.0f;
    }
    float highRoof = _16474;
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
    bool _16518 = (onFlatFloor > 0.5f) && worldSpaceAO;
    bool _16535;
    if (_16518)
    {
        bool _16523 = ambient_params.y > 0.001000000047497451305389404296875f;
        bool _16534;
        if (!_16523)
        {
            bool _16533;
            if (onSnow)
            {
                _16533 = ambient_contact.y > 0.0f;
            }
            else
            {
                _16533 = onSnow;
            }
            _16534 = _16533;
        }
        else
        {
            _16534 = _16523;
        }
        _16535 = _16534;
    }
    else
    {
        _16535 = _16518;
    }
    if (_16535)
    {
        float3 param_78 = here;
        wallFloor = floorWallAO(param_78);
        bool _16542 = !onSnow;
        bool _16548;
        if (_16542)
        {
            _16548 = ambient_params.y > 0.001000000047497451305389404296875f;
        }
        else
        {
            _16548 = _16542;
        }
        if (_16548)
        {
            occlusion *= (1.0f - ((0.4199999868869781494140625f * clamp(ambient_params.y, 0.0f, 1.0f)) * clamp(wallFloor, 0.0f, 1.35000002384185791015625f)));
        }
    }
    float simContact = 0.0f;
    float contact = 1.0f;
    if (worldSpaceAO)
    {
        bool _16576 = (((centre.w > 0.25f) || onSnow) || (onLevel2Floor > 0.5f)) || (onRaisedFloor > 0.5f);
        bool _16596;
        if (_16576)
        {
            bool _16581 = ambient_contact.y > 0.0f;
            bool _16595;
            if (!_16581)
            {
                bool _16588 = (!onSnow) && hasVoxels;
                bool _16594;
                if (_16588)
                {
                    _16594 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _16594 = _16588;
                }
                _16595 = _16594;
            }
            else
            {
                _16595 = _16581;
            }
            _16596 = _16595;
        }
        else
        {
            _16596 = _16576;
        }
        if (_16596)
        {
            float3 param_79 = here - snowOffset;
            simContact = simFootAO(param_79);
            if (hasVoxels)
            {
                int levelRow = (onLevel2Floor > 0.5f) ? candUpperRow : 0;
                float voxelContact = 0.0f;
                float3 param_80 = here;
                float param_81 = simContact;
                int param_82 = levelRow;
                int2 param_83 = vSize;
                float param_84;
                float _16623 = voxelGroundAO(param_80, param_81, param_82, param_83, param_84);
                voxelContact = param_84;
                float voxelHemi = _16623;
                float borderDist = min(min(here.x, lotSz.x - here.x), min(here.y, lotSz.y - here.y));
                if ((onLevel2Floor <= 0.5f) && (borderDist < 0.3499999940395355224609375f))
                {
                    float wOff = 1.0f - smoothstep(-0.0500000007450580596923828125f, 0.3499999940395355224609375f, borderDist);
                    float offContact = 0.0f;
                    float3 param_85 = here;
                    float param_86 = scale;
                    float param_87;
                    float _16661 = offLotGroundAO(param_85, param_86, param_87);
                    offContact = param_87;
                    float offHemi = _16661;
                    voxelContact = max(voxelContact, offContact * wOff);
                    voxelHemi = max(voxelHemi, offHemi * wOff);
                }
                bool _16674 = !onSnow;
                bool _16680;
                if (_16674)
                {
                    _16680 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _16680 = _16674;
                }
                if (_16680)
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
                    uint _16729_dummy_parameter;
                    int2 footSize = int2(spvTextureSize(footMap, uint(0), _16729_dummy_parameter));
                    float2 invFootSize = 1.0f.xx / float2(footSize);
                    float2 at = (here.xy + ambient_frame.w.xx) * detail;
                    float best = 0.0f;
                    float sum = 0.0f;
                    int2 base = int2(floor(at - 1.5f.xx));
                    float _16842;
                    float _16850;
                    float _16858;
                    int2 _16877;
                    int2 _16883;
                    for (int qy = 0; qy < 4; qy += 2)
                    {
                        for (int qx = 0; qx < 4; qx += 2)
                        {
                            int2 qb = base + int2(qx, qy);
                            bool _16777 = (qb.x + 1) < 0;
                            bool _16785;
                            if (!_16777)
                            {
                                _16785 = (qb.y + 1) < 0;
                            }
                            else
                            {
                                _16785 = _16777;
                            }
                            bool _16794;
                            if (!_16785)
                            {
                                _16794 = qb.x >= footSize.x;
                            }
                            else
                            {
                                _16794 = _16785;
                            }
                            bool _16803;
                            if (!_16794)
                            {
                                _16803 = qb.y >= footSize.y;
                            }
                            else
                            {
                                _16803 = _16794;
                            }
                            if (_16803)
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
                                    _16842 = g.x;
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _16850 = g.y;
                                    }
                                    else
                                    {
                                        if (k == 2)
                                        {
                                            _16858 = g.z;
                                        }
                                        else
                                        {
                                            _16858 = g.w;
                                        }
                                        _16850 = _16858;
                                    }
                                    _16842 = _16850;
                                }
                                float stored = _16842;
                                if (stored >= 1.0f)
                                {
                                    continue;
                                }
                                if (k == 0)
                                {
                                    _16877 = int2(0, 1);
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _16883 = int2(1, 1);
                                    }
                                    else
                                    {
                                        bool2 _16889 = (k == 2).xx;
                                        _16883 = int2(_16889.x ? int2(1, 0).x : int2(0, 0).x, _16889.y ? int2(1, 0).y : int2(0, 0).y);
                                    }
                                    _16877 = _16883;
                                }
                                int2 qo = _16877;
                                int2 texel = qb + qo;
                                bool _16899 = any(bool2(texel.x < int2(0, 0).x, texel.y < int2(0, 0).y));
                                bool _16907;
                                if (!_16899)
                                {
                                    _16907 = any(bool2(texel.x >= footSize.x, texel.y >= footSize.y));
                                }
                                else
                                {
                                    _16907 = _16899;
                                }
                                if (_16907)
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
                    float feet = max(clamp((0.819999992847442626953125f * best) + (0.0350000001490116119384765625f * sum), 0.0f, 1.0f), simContact);
                    uint _16965_dummy_parameter;
                    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _16965_dummy_parameter)));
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
        bool _17007 = onGround > 0.0f;
        bool _17013;
        if (_17007)
        {
            _17013 = ambient_contact.y > 0.0f;
        }
        else
        {
            _17013 = _17007;
        }
        if (_17013)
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
                    bool _17081 = any(bool2(samplePixel.x < 0.0f.xx.x, samplePixel.y < 0.0f.xx.y));
                    bool _17090;
                    if (!_17081)
                    {
                        _17090 = samplePixel.x >= ambient_extent.x;
                    }
                    else
                    {
                        _17090 = _17081;
                    }
                    bool _17099;
                    if (!_17090)
                    {
                        _17099 = samplePixel.y >= ambient_extent.y;
                    }
                    else
                    {
                        _17099 = _17090;
                    }
                    if (_17099)
                    {
                        break;
                    }
                    float2 param_88 = samplePixel;
                    float4 q = positionAt(param_88);
                    if (q.w > 0.75f)
                    {
                        continue;
                    }
                    float2 param_89 = samplePixel;
                    float param_90 = q.z;
                    float rise = riseAt(param_89, param_90);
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
    float2 _17205;
    if (length(nLot.xy) > 0.1500000059604644775390625f)
    {
        _17205 = normalize(nLot.xy);
    }
    else
    {
        _17205 = 0.0f.xx;
    }
    float2 horizN = _17205;
    float gableWall = 0.0f;
    bool _17222 = ((worldSpaceAO && (!onSnow)) && hasVertGrad) && (archWallMatch < 0.9900000095367431640625f);
    bool _17228;
    if (_17222)
    {
        _17228 = centre.w < 0.25f;
    }
    else
    {
        _17228 = _17222;
    }
    bool _17237 = ((_17228 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f);
    bool _17243;
    if (_17237)
    {
        _17243 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _17243 = _17237;
    }
    bool _17247 = _17243 && (riseHere > 102.0f);
    bool _17254;
    if (_17247)
    {
        float3 param_91 = here;
        _17254 = indoors(param_91) < 0.20000000298023223876953125f;
    }
    else
    {
        _17254 = _17247;
    }
    if (_17254)
    {
        float upAbs = abs(nUp);
        bool _17261 = upAbs < 0.319999992847442626953125f;
        bool _17268;
        if (_17261)
        {
            _17268 = length(nLot.xy) > 0.5f;
        }
        else
        {
            _17268 = _17261;
        }
        if (_17268)
        {
            gableWall = (smoothstep(102.0f, 112.0f, riseHere) * (1.0f - smoothstep(0.180000007152557373046875f, 0.319999992847442626953125f, upAbs))) * (1.0f - archWallMatch);
            if (hasVoxels && (gableWall > 0.001000000047497451305389404296875f))
            {
                float3 param_92 = here;
                int2 param_93 = vSize;
                int param_94 = vHalfH;
                float param_95 = vTopMarginHalf;
                int2 param_96 = vSliceMax;
                float2 param_97 = lotSz;
                float param_98 = 0.1599999964237213134765625f;
                float gHull = dualViewHullSolid(param_92, param_93, param_94, param_95, param_96, param_97, param_98);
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
        float3 param_99 = hereSurf + float3(insideOffset, 0.0f);
        inside = indoors(param_99);
    }
    float2 param_100 = hereSurf.xy;
    float param_101 = hereSurf.z;
    float hereRelZ = hereSurf.z - terrainBaseAt(param_100, param_101);
    float vertSkyLift = 1.0f;
    bool _17458 = ((isVertical > 0.00999999977648258209228515625f) && (!onSnow)) && (onDynamicSim < 0.5f);
    bool _17464;
    if (_17458)
    {
        _17464 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17464 = _17458;
    }
    if (_17464)
    {
        float3 _17474;
        if ((centre.w < 0.25f) && (!worldSpaceAO))
        {
            float2 param_102 = p.xy;
            float param_103 = pSmooth.z / 27.7128124237060546875f;
            bool param_104 = false;
            float2 param_105 = ambient_frame.xy;
            _17474 = lotPoint(param_102, param_103, param_104, param_105);
        }
        else
        {
            _17474 = hereSurf;
        }
        float3 hereWall = _17474;
        float2 param_106 = hereWall.xy;
        float param_107 = hereWall.z;
        float wallRelZ = hereWall.z - terrainBaseAt(param_106, param_107);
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
        float _17574;
        if (worldSpaceAO)
        {
            float3 param_108 = hereWall;
            float2 param_109 = horizN;
            _17574 = wallCornerAO(param_108, param_109);
        }
        else
        {
            _17574 = 0.0f;
        }
        float cornerOcc = _17574;
        float cornerAO = 1.0f - ((0.3400000035762786865234375f * aoStr) * cornerOcc);
        float wallFloorZ = (hereWall.z - wallRelZ) + (storyIdx * 2.9500000476837158203125f);
        float _17602;
        if (hasVoxels && worldSpaceAO)
        {
            float3 param_110 = hereWall;
            float2 param_111 = horizN;
            float param_112 = wallFloorZ;
            int2 param_113 = vSize;
            int param_114 = vHalfH;
            float param_115 = vTopMarginHalf;
            int2 param_116 = vSliceMax;
            float2 param_117 = lotSz;
            _17602 = voxelWallAO(param_110, param_111, param_112, param_113, param_114, param_115, param_116, param_117) * (1.0f - (0.7200000286102294921875f * cornerOcc));
        }
        else
        {
            _17602 = 0.0f;
        }
        float staticWallOcc = _17602;
        float _17630;
        if (worldSpaceAO)
        {
            float3 param_118 = hereWall;
            float2 param_119 = horizN;
            _17630 = simWallProximityAO(param_118, param_119) * (1.0f - (0.64999997615814208984375f * cornerOcc));
        }
        else
        {
            _17630 = 0.0f;
        }
        float simWallOcc = _17630;
        float combinedWallOcc = max(staticWallOcc, simWallOcc);
        float vWallOcc = staticWallOcc + ((combinedWallOcc - staticWallOcc) * 0.5f);
        float vWallAO = 1.0f - ((0.439999997615814208984375f * aoStr) * vWallOcc);
        occlusion = lerp(occlusion, 1.0f, (0.7200000286102294921875f * isVertical) * cornerOcc);
        occlusion = max(((occlusion * baseAO) * cornerAO) * vWallAO, 0.2199999988079071044921875f);
    }
    float isObjectSprite = (((float(centre.w < 0.25f) * (1.0f - onFlatFloor)) * (1.0f - isVertical)) * (1.0f - roofCalm)) * (1.0f - onDynamicSim);
    bool _17698 = ((!onSnow) && (isObjectSprite > 0.00999999977648258209228515625f)) && worldSpaceAO;
    bool _17704;
    if (_17698)
    {
        _17704 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17704 = _17698;
    }
    if (_17704)
    {
        float aoParam = clamp(ambient_params.y, 0.0f, 1.0f);
        uint _17715_dummy_parameter;
        float _17718;
        if (int2(spvTextureSize(objectAoMap, uint(0), _17715_dummy_parameter)).x > 1)
        {
            _17718 = (1.0f - objectAoMap.Load(int3(int2(gl_FragCoord.xy), 0)).x) * isObjectSprite;
        }
        else
        {
            _17718 = 0.0f;
        }
        float creviceOcc = _17718;
        float2 fineScene = (pixel - ambient_view.xy) / max(scale, 0.25f).xx;
        float2 param_120 = fineScene;
        float param_121 = pSmooth.z / 27.7128124237060546875f;
        bool param_122 = false;
        float2 param_123 = ambient_frame.xy;
        float3 hereObj = lotPoint(param_120, param_121, param_122, param_123);
        float2 param_124 = hereObj.xy;
        float param_125 = hereObj.z;
        float hereObjRelZ = hereObj.z - terrainBaseAt(param_124, param_125);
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
            bool _17818;
            if (hasVoxels)
            {
                _17818 = all(bool2(hereObj.xy.x >= 0.0f.xx.x, hereObj.xy.y >= 0.0f.xx.y));
            }
            else
            {
                _17818 = hasVoxels;
            }
            bool _17826;
            if (_17818)
            {
                _17826 = all(bool2(hereObj.xy.x < lotSz.x, hereObj.xy.y < lotSz.y));
            }
            else
            {
                _17826 = _17818;
            }
            if (_17826)
            {
                float2 param_126 = hereObj.xy;
                int param_127 = spriteRow;
                int2 param_128 = vSize;
                float3 selfGround = sampleBakedGroundAO(param_126, param_127, param_128);
                selfBase = clamp((0.23999999463558197021484375f + (selfGround.x * 0.579999983310699462890625f)) + (selfGround.y * 0.36000001430511474609375f), 0.0f, 1.0f);
            }
            float rootFade = 1.0f - smoothstep(0.0199999995529651641845703125f, 0.2599999904632568359375f, storySpriteZ);
            worldSpriteOcc += ((0.25f * selfBase) * rootFade);
        }
        float3 param_129 = hereObj;
        int param_130 = spriteRow;
        float param_131 = storySpriteZ;
        float wallCrevice = spriteWallProximityAO(param_129, param_130, param_131) * (1.0f - smoothstep(2.599999904632568359375f, 2.9500000476837158203125f, storySpriteZ));
        worldSpriteOcc += (0.25f * wallCrevice);
        worldSpriteOcc = clamp(worldSpriteOcc, 0.0f, 0.439999997615814208984375f) * isObjectSprite;
        float combinedObjOcc = 1.0f - ((1.0f - creviceOcc) * (1.0f - (worldSpriteOcc * (1.0f - (0.449999988079071044921875f * creviceOcc)))));
        occlusion = max(occlusion * (1.0f - (aoParam * combinedObjOcc)), 0.2199999988079071044921875f);
    }
    float lit = 1.0f;
    float litColumn = 1.0f;
    float litShell = 1.0f;
    float window = 0.0f;
    bool _17901 = ambient_sunLot.w > 0.0f;
    bool _17907;
    if (_17901)
    {
        _17907 = ambient_params.z > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17907 = _17901;
    }
    bool _17915;
    if (_17907)
    {
        uint _17912_dummy_parameter;
        _17915 = int2(spvTextureSize(sunShadowMap, uint(0), _17912_dummy_parameter)).x > 1;
    }
    else
    {
        _17915 = _17907;
    }
    if (_17915)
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
    float3 _18010;
    if (centre.w > 0.25f)
    {
        _18010 = nSurf;
    }
    else
    {
        _18010 = normalize(lerp(spriteLampNormal, nSurf, onLevel2Floor.xxx));
    }
    float3 lampNormal = _18010;
    bool _18023 = lampCount > 0;
    bool _18029;
    if (_18023)
    {
        _18029 = centre.w > 0.25f;
    }
    else
    {
        _18029 = _18023;
    }
    if ((_18029 && (!builtMeshFace)) && (onGround > 0.5f))
    {
        float2 param_132 = pixel;
        float3 param_133 = lampNormal;
        lampNormal = groundLampNormal(param_132, param_133);
    }
    float fireGainEst = ambient_lamp.z * lerp(2.349999904632568359375f, 1.14999997615814208984375f, smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, ambient_lamp.z));
    bool _18053 = lampCount > 0;
    bool _18066;
    if (_18053)
    {
        bool _18058 = ambient_lamp.z > 0.001000000047497451305389404296875f;
        bool _18065;
        if (!_18058)
        {
            _18065 = ambient_extent.z > 5.5f;
        }
        else
        {
            _18065 = _18058;
        }
        _18066 = _18065;
    }
    else
    {
        _18066 = _18053;
    }
    if (_18066)
    {
        float _18160;
        float _18215;
        float _18256;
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
                _18160 = reach * (1.41999995708465576171875f + (0.07999999821186065673828125f * flicker01));
            }
            else
            {
                _18160 = reach * 1.35000002384185791015625f;
            }
            float lampReach = _18160;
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
                _18215 = clamp((dot(lampNormal, direction_1) * 0.64999997615814208984375f) + 0.3499999940395355224609375f, 0.0f, 1.0f);
            }
            else
            {
                _18215 = clamp((dot(lampNormal, direction_1) * 0.7200000286102294921875f) + 0.2800000011920928955078125f, 0.0f, 1.0f);
            }
            float facing = _18215;
            facing = lerp(facing, 1.0f, nearBulb);
            float rawContrib = ((strength * flicker) * falloff) * facing;
            if (rawContrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            bool _18251 = ambient_extent.z < 0.5f;
            bool _18267;
            if (_18251)
            {
                if (isFire)
                {
                    _18256 = fireGainEst;
                }
                else
                {
                    _18256 = ambient_lamp.z;
                }
                _18267 = (rawContrib * _18256) < 0.0005000000237487256526947021484375f;
            }
            else
            {
                _18267 = _18251;
            }
            if (_18267)
            {
                continue;
            }
            float3 lampLot = 0.0f.xxx;
            float sameSide = 1.0f;
            if (sides)
            {
                float2 param_134 = lamp.xy;
                float param_135 = lamp.z;
                bool param_136 = false;
                float2 param_137 = ambient_frame.xy;
                lampLot = lotPoint(param_134, param_135, param_136, param_137);
                float3 param_138 = lampLot;
                bool _18291 = indoors(param_138) > 0.25f;
                bool _18311;
                if (_18291)
                {
                    bool _18295 = roofCalm > 0.20000000298023223876953125f;
                    bool _18310;
                    if (!_18295)
                    {
                        bool _18300 = inside < 0.25f;
                        bool _18309;
                        if (_18300)
                        {
                            _18309 = hereSurf.z > (lampLot.z + 1.0f);
                        }
                        else
                        {
                            _18309 = _18300;
                        }
                        _18310 = _18309;
                    }
                    else
                    {
                        _18310 = _18295;
                    }
                    _18311 = _18310;
                }
                else
                {
                    _18311 = _18291;
                }
                if (_18311)
                {
                    continue;
                }
                float3 param_139 = hereSurf;
                float3 param_140 = lampLot;
                float param_141 = onFlatFloor;
                sameSide = lampFloorVis(param_139, param_140, param_141);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
                float3 param_142 = hereSurf;
                float3 param_143 = lampLot;
                float param_144 = onFlatFloor;
                float2 param_145 = horizN;
                sameSide *= lampWallVis(param_142, param_143, param_144, param_145);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
            }
            bool3 _18346 = isFire.xxx;
            roomGlow += (float3(_18346.x ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).x : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).x, _18346.y ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).y : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).y, _18346.z ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).z : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).z) * ((((strength * win) * win) * sameSide) * smoothstep(0.00120000005699694156646728515625f, 0.008000000379979610443115234375f, rawContrib * sameSide)));
            float contrib = rawContrib * sameSide;
            if (contrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            falloff *= smoothstep(0.00120000005699694156646728515625f, 0.0035000001080334186553955078125f, contrib);
            maxNearBulb = max(maxNearBulb, nearBulb * clamp((strength * falloff) * sameSide, 0.0f, 1.0f));
            float3 param_146 = hereSurf;
            float3 param_147 = snowOffset;
            float3 param_148 = lampLot;
            float param_149 = onFlatFloor;
            float param_150 = isVertical;
            float param_151 = nUp;
            float2 param_152 = lerp(horizN, 0.0f.xx, onDynamicSim.xx);
            bool param_153 = isFire;
            float param_154 = onDynamicSim;
            float open = lampMarch(param_146, param_147, param_148, param_149, param_150, param_151, param_152, param_153, param_154);
            if (isFire)
            {
                float3 fireTint = lerp(float3(1.0f, 0.23999999463558197021484375f, 0.02999999932944774627685546875f), float3(1.0f, 0.4199999868869781494140625f, 0.07999999821186065673828125f), flicker01.xxx);
                fireLight += (fireTint * (((((strength * flicker) * falloff) * facing) * open) * sameSide));
            }
            else
            {
                float3 coreLampCol = lerp(float3(1.10000002384185791015625f, 0.959999978542327880859375f, 0.7799999713897705078125f), float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f), smoothstep(0.0500000007450580596923828125f, 0.4799999892711639404296875f, normD).xxx);
                lampLight += (coreLampCol * ((((strength * falloff) * facing) * open) * sameSide));
            }
        }
    }
    float nightFactor = clamp(ambient_weather.w, 0.0f, 1.0f);
    float lowSun = 1.0f - smoothstep(0.119999997317790985107421875f, 0.519999980926513671875f, ambient_sunLot.z);
    float _18469;
    if (ambient_tone.w >= 0.0f)
    {
        _18469 = clamp(ambient_tone.w, 0.0f, 1.0f);
    }
    else
    {
        _18469 = 0.5f + (0.449999988079071044921875f * lowSun);
    }
    float dayProgress = _18469;
    float param_155 = dayProgress;
    float3 param_156;
    float3 param_157;
    float3 param_158;
    dayPalette(param_155, param_156, param_157, param_158);
    float3 warmSun = param_156;
    float3 coolShade = param_157;
    float3 dayWindowColor = param_158;
    float3 moonWindowColor = float3(0.680000007152557373046875f, 0.819999992847442626953125f, 1.17999994754791259765625f);
    float3 windowColor = lerp(dayWindowColor, moonWindowColor, smoothstep(0.550000011920928955078125f, 0.89999997615814208984375f, nightFactor).xxx);
    float fireBoost = lerp(2.349999904632568359375f, 1.14999997615814208984375f, smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, ambient_lamp.z));
    float3 param_159 = lampLight * ambient_lamp.z;
    float param_160 = -lift.z;
    float3 lamps = snowLampLight(param_159, param_160);
    float3 fires = fireLight * (ambient_lamp.z * fireBoost);
    float firePeak = max(fires.x, max(fires.y, fires.z));
    if (firePeak > 1.35000002384185791015625f)
    {
        float compressed = 1.35000002384185791015625f + ((firePeak - 1.35000002384185791015625f) / (1.0f + ((firePeak - 1.35000002384185791015625f) * 1.60000002384185791015625f)));
        fires *= (compressed / firePeak);
    }
    roomGlow *= (((ambient_lamp.z * 0.20000000298023223876953125f) * inside) / (1.0f + (0.60000002384185791015625f * max(0.0f, roomGlow.x - 1.0f))));
    float3 lamplight = lamps + roomGlow;
    lamplight *= lerp(1.0f.xxx, float3(1.190000057220458984375f, 1.03999996185302734375f, 0.86000001430511474609375f), (inside * nightFactor).xxx);
    float3 totalLamps = lamplight + fires;
    float outdoor = 1.0f - inside;
    float sunWeight = lerp(1.0f, 0.699999988079071044921875f, inside);
    float3 sunViewDir = normalize(ambient_light.xyz + float3(0.0f, 0.0f, 9.9999997473787516355514526367188e-05f));
    float keyWrap = dot(normal, sunViewDir);
    float _18602;
    if (hasObjectGTAO)
    {
        _18602 = lerp(1.0f, smoothstep(-0.4199999868869781494140625f, 0.519999980926513671875f, dot(bentNormal, sunViewDir)), 0.4199999868869781494140625f * isObjectSprite);
    }
    else
    {
        _18602 = 1.0f;
    }
    float bentSunOcc = _18602;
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
    float3 surfaceColor = 0.3499999940395355224609375f.xxx;
    bool hasSceneAlbedo = false;
    bool _18744 = !onSnow;
    bool _18753;
    if (_18744)
    {
        uint _18750_dummy_parameter;
        _18753 = int2(spvTextureSize(sceneColorMap, uint(0), _18750_dummy_parameter)).x > 1;
    }
    else
    {
        _18753 = _18744;
    }
    if (_18753)
    {
        float4 baseCol = sceneColorMap.Load(int3(fullPx, 0));
        if (baseCol.w > 0.0199999995529651641845703125f)
        {
            surfaceColor = baseCol.xyz;
            float3 rawAlb = clamp(baseCol.xyz, 0.02999999932944774627685546875f.xxx, 0.87999999523162841796875f.xxx);
            float rawLum = max(dot(rawAlb, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)), 9.9999997473787516355514526367188e-05f);
            bounceAlbedo = clamp(rawAlb * (lerp(0.3400000035762786865234375f, rawLum, 0.4600000083446502685546875f) / rawLum), 0.0500000007450580596923828125f.xxx, 0.7599999904632568359375f.xxx);
            hasSceneAlbedo = true;
        }
    }
    float3 _18796;
    if (((!onSnow) && hasSceneAlbedo) && (occlusion < 0.999000012874603271484375f))
    {
        float param_161 = occlusion;
        float3 param_162 = bounceAlbedo;
        _18796 = lerp(occlusion.xxx, multiBounceAO(param_161, param_162), lerp(0.63999998569488525390625f, 0.2599999904632568359375f, isObjectSprite).xxx);
    }
    else
    {
        _18796 = occlusion.xxx;
    }
    float3 mbOcc = _18796;
    bool _18822 = ((builtKind != 3) && (!onSnow)) && worldSpaceAO;
    bool _18828;
    if (_18822)
    {
        _18828 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _18828 = _18822;
    }
    float3 _18829;
    if (_18828)
    {
        float3 param_163 = hereSurf;
        float2 param_164 = horizN;
        float2 param_165 = nLot.xy;
        float param_166 = isVertical;
        float param_167 = onFlatFloor;
        float param_168 = onDynamicSim;
        int param_169 = storiesCount;
        _18829 = gatherRoomBounceGI(param_163, param_164, param_165, param_166, param_167, param_168, param_169);
    }
    else
    {
        _18829 = 0.0f.xxx;
    }
    float3 roomBounceGI = _18829;
    float bounceShadeMask = (1.0f - ((0.680000007152557373046875f * lit) * clamp(shadowStr * 1.60000002384185791015625f, 0.0f, 1.0f))) * lerp(0.2199999988079071044921875f, 1.0f, inside);
    float3 giTerm = (roomBounceGI * ((0.300000011920928955078125f * clamp(ambient_params.y, 0.0f, 1.2000000476837158203125f)) * bounceShadeMask)) * lerp(1.0f.xxx, mbOcc, 0.449999988079071044921875f.xxx);
    float effVertGrad = lerp(lerp(vertSkyLift, lerp(vertSkyLift, 1.0299999713897705078125f, 0.2199999988079071044921875f), lit * shadowActive), 1.0f, 0.64999997615814208984375f * maxNearBulb);
    float3 envBase = lerp(1.0f.xxx, hemiGI, giStrength.xxx) * (((dirShade * effVertGrad) * sunBloom) * ambient_lamp.w);
    float3 skyTerm = envBase * (1.0f - shadowStr);
    float3 sunTerm = envBase * (shadowStr * lit);
    float3 sunPatch = lerp(float3(1.41999995708465576171875f, 1.230000019073486328125f, 0.949999988079071044921875f), 1.0f.xxx, nightFactor.xxx);
    float3 windowTerm = (windowColor * ((0.2199999988079071044921875f * ambient_contact.z) * window)) * sunPatch;
    float3 ambOcc = lerp(mbOcc * contact, 1.0f.xxx, maxNearBulb.xxx);
    float roomFill = 0.85000002384185791015625f * inside;
    float sunOccCouple = max(max(lerp(0.07999999821186065673828125f, 0.37999999523162841796875f, isVertical), 0.680000007152557373046875f * isObjectSprite), roomFill);
    float3 sunMicroOcc = lerp(lerp(1.0f.xxx, mbOcc, sunOccCouple.xxx) * lerp(1.0f, contact, max(0.2599999904632568359375f, roomFill)), 1.0f.xxx, maxNearBulb.xxx);
    float3 lampOcc = lerp(lerp(1.0f.xxx, mbOcc, 0.519999980926513671875f.xxx) * lerp(1.0f, contact, 0.579999983310699462890625f), 1.0f.xxx, maxNearBulb.xxx);
    float3 light = ((((ambOcc * skyTerm) + (sunMicroOcc * sunTerm)) + windowTerm) + (lampOcc * totalLamps)) + giTerm;
    light *= (1.0f - (min(1.4500000476837158203125f * ambient_contact.y, 0.5f) * simContact));
    float daylight = 1.0f - nightFactor;
    float3 sunTint = lerp(coolShade, warmSun, lit.xxx);
    sunTint /= dot(sunTint, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)).xxx;
    float fireShare = dot(fires, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / ((ambient_lamp.w + dot(fires, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f))) + 9.9999997473787516355514526367188e-05f);
    float3 tint = lerp(1.0f.xxx, sunTint, (((clamp(ambient_tone.x, 0.0f, 1.35000002384185791015625f) * daylight) * lerp(1.0f, 0.64999997615814208984375f, inside)) * (1.0f - (0.85000002384185791015625f * fireShare))).xxx);
    float _19035;
    if (dayProgress < 0.5f)
    {
        _19035 = smoothstep(0.550000011920928955078125f, 0.800000011920928955078125f, nightFactor) * (1.0f - smoothstep(0.85000002384185791015625f, 0.980000019073486328125f, nightFactor));
    }
    else
    {
        _19035 = smoothstep(0.2800000011920928955078125f, 0.579999983310699462890625f, nightFactor) * (1.0f - smoothstep(0.7200000286102294921875f, 0.959999978542327880859375f, nightFactor));
    }
    float twilight = _19035;
    float3 blueHour = float3(0.863165557384490966796875f, 0.99945485591888427734375f, 1.40832269191741943359375f);
    float lampShare = dot(totalLamps, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / ((ambient_lamp.w + dot(totalLamps, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f))) + 9.9999997473787516355514526367188e-05f);
    tint = lerp(tint, blueHour, ((((twilight * lerp(1.0f, 0.3499999940395355224609375f, inside)) * ambient_tone.x) * 0.699999988079071044921875f) * (1.0f - lampShare)).xxx);
    float3 moonLit = float3(0.62999999523162841796875f, 0.910000026226043701171875f, 1.7200000286102294921875f);
    float3 moonShade = float3(0.5099999904632568359375f, 0.810000002384185791015625f, 1.7799999713897705078125f);
    float3 moon = lerp(moonShade, moonLit, lit.xxx);
    tint = lerp(tint, moon, (((nightFactor * lerp(1.0f, 0.4199999868869781494140625f, inside)) * 0.87999999523162841796875f) * (1.0f - lampShare)).xxx);
    light *= tint;
    float _19115;
    if (ambient_skyExtra.x > 0.5f)
    {
        _19115 = 0.0f;
    }
    else
    {
        _19115 = ambient_weather.y * outdoor;
    }
    float rawWet = _19115;
    bool _19126 = rawWet > 0.0f;
    bool _19132;
    if (_19126)
    {
        _19132 = ambient_clouds.y > 0.5f;
    }
    else
    {
        _19132 = _19126;
    }
    bool _19138;
    if (_19132)
    {
        _19138 = centre.w > 0.25f;
    }
    else
    {
        _19138 = _19132;
    }
    bool _19141 = _19138 && (onGround > 0.5f);
    bool _19148;
    if (_19141)
    {
        float2 param_170 = here.xy;
        _19148 = pavedGround(param_170);
    }
    else
    {
        _19148 = _19141;
    }
    bool wetPaving = _19148;
    float reflectedWindow = 0.0f;
    float2 spill = 0.0f.xx;
    bool _19161 = (((builtKind < 2) && (onDynamicSim < 0.5f)) && (roofCalm < 0.5f)) && (nightFactor > 0.0500000007450580596923828125f);
    bool _19167;
    if (_19161)
    {
        _19167 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _19167 = _19161;
    }
    if (_19167 && (lampCount > 0))
    {
        if (onGround > 0.5f)
        {
            float3 param_171 = hereSurf;
            bool param_172 = wetPaving;
            float param_173;
            float2 _19182 = windowGroundLight(param_171, param_172, param_173);
            reflectedWindow = param_173;
            spill = _19182;
            float3 spillColor = lerp(float3(1.0f, 0.64999997615814208984375f, 0.300000011920928955078125f), float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f), spill.y.xxx);
            light += (spillColor * (((lerp(0.449999988079071044921875f, 1.0f, occlusion) * 0.86000001430511474609375f) * nightFactor) * spill.x));
        }
        else
        {
            if ((((ambient_clouds.y > 0.5f) && (builtKind == 0)) && (onFlatFloor < 0.5f)) && (riseHere > 8.0f))
            {
                float3 param_174 = hereSurf;
                int2 param_175 = fullPx;
                int2 param_176 = limitPx;
                float rim = windowRim(param_174, param_175, param_176);
                light += (float3(0.13500000536441802978515625f, 0.064000003039836883544921875f, 0.0199999995529651641845703125f) * (nightFactor * rim));
            }
        }
    }
    float flashLight = 0.75f * lerp(0.550000011920928955078125f, 1.0f, outdoor);
    if (ambient_tone.z > 0.5f)
    {
        float boltFacing = 0.449999988079071044921875f + (0.75f * clamp(dot(lerp(nLot, float3(0.0f, 0.0f, 1.0f), onFlatFloor.xxx), ambient_sunLot.xyz), 0.0f, 1.0f));
        flashLight = (0.2599999904632568359375f * lerp(0.449999988079071044921875f, 1.0f, outdoor)) + ((1.2000000476837158203125f * boltLit) * lerp(boltFacing, 0.85000002384185791015625f, max(0.60000002384185791015625f * isObjectSprite, onDynamicSim)));
    }
    light += ((float3(0.85000002384185791015625f, 0.949999988079071044921875f, 1.25f) * occlusion) * (ambient_tone.y * flashLight));
    float3 param_177 = here;
    float wet = rawWet * architecturalExposure(param_177);
    float standing = 0.0f;
    if (rawWet > 0.0f)
    {
        bool _19292 = centre.w < 0.25f;
        bool _19298;
        if (_19292)
        {
            _19298 = ambient_sunLot.w > 0.0f;
        }
        else
        {
            _19298 = _19292;
        }
        bool _19310;
        if (_19298)
        {
            float2 param_178 = pixel;
            float3 param_179 = p;
            float3 param_180 = here;
            float3 param_181 = nSurf;
            _19310 = isRainRoofPixel(param_178, param_179, param_180, param_181);
        }
        else
        {
            _19310 = _19298;
        }
        bool onRoof = _19310;
        if (onRoof)
        {
            float3 param_182 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
            float roofWet = rawWet * architecturalExposure(param_182);
            float2 param_183 = here.xy;
            float2 source = lotSource(param_183);
            float2 a = mul(source, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
            float2 b = mul(source, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
            float2 param_184 = (a / 1.89999997615814208984375f.xx) + 5.30000019073486328125f.xx;
            float2 param_185 = (b / 0.85000002384185791015625f.xx) + 19.700000762939453125f.xx;
            float2 param_186 = float2((source.x * 2.599999904632568359375f) + (here.z * 0.4000000059604644775390625f), (source.y * 2.599999904632568359375f) - (here.z * 0.4000000059604644775390625f));
            float roofField = ((0.550000011920928955078125f * smoothNoise(param_184)) + (0.300000011920928955078125f * smoothNoise(param_185))) + (0.1500000059604644775390625f * smoothNoise(param_186));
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
                    float2 param_187 = here.xy;
                    float2 source_1 = lotSource(param_187);
                    float2 a_1 = mul(source_1, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
                    float2 b_1 = mul(source_1, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
                    float2 c = mul(source_1, float2x2(float2(-0.60000002384185791015625f, 0.800000011920928955078125f), float2(-0.800000011920928955078125f, -0.60000002384185791015625f)));
                    float2 param_188 = a_1 / 2.400000095367431640625f.xx;
                    float2 param_189 = (b_1 / 1.14999997615814208984375f.xx) + 13.0f.xx;
                    float2 param_190 = (c / 0.550000011920928955078125f.xx) + 29.0f.xx;
                    float field = ((0.519999980926513671875f * smoothNoise(param_188)) + (0.3300000131130218505859375f * smoothNoise(param_189))) + (0.1500000059604644775390625f * smoothNoise(param_190));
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
                    if ((ambient_clouds.y > 0.5f) && (!wetPaving))
                    {
                        standing *= (0.100000001490116119384765625f + (0.310000002384185791015625f * pool));
                    }
                    if (reflectedWindow > 0.0f)
                    {
                        float2 param_191 = here.xy;
                        float3 param_192 = surfaceColor;
                        float param_193 = (reflectedWindow * nightFactor) * standing;
                        light += wetWindowLight(param_191, param_192, param_193);
                    }
                    if (ambient_weather.x <= 0.0f)
                    {
                        light *= (1.0f + (((0.039999999105930328369140625f * soaked) * (1.0f - smoothstep(0.20000000298023223876953125f, 0.60000002384185791015625f, ambient_weather.w))) * (1.0f - clamp(ambient_clouds.x, 0.0f, 1.0f))));
                    }
                }
            }
        }
    }
    if (ambient_clouds.y > 0.5f)
    {
        if (outdoor > 0.00999999977648258209228515625f)
        {
            float3 param_194 = light;
            float3 param_195 = surfaceColor;
            float3 param_196 = here;
            float param_197 = max(0.0f, riseHere / 40.0f);
            float param_198 = lit;
            float param_199 = outdoor * (1.0f - lampShare);
            light = outdoorAir(param_194, param_195, param_196, param_197, param_198, param_199);
        }
        float strength_1 = shaftStrength();
        if (((((strength_1 > 0.00999999977648258209228515625f) && (inside > 0.800000011920928955078125f)) && (roofCalm < 0.100000001490116119384765625f)) && (onDynamicSim < 0.100000001490116119384765625f)) && (isVertical < 0.5f))
        {
            int2 param_200 = hereCell;
            float param_201 = here.z;
            float param_202 = ambient_contact.w;
            float param_203 = 0.100000001490116119384765625f;
            int row = storyRowAt(param_200, param_201, param_202, param_203);
            int2 param_204 = hereCell;
            int param_205 = row;
            float param_206 = hereBase0 + (float(row) * 2.9500000476837158203125f);
            float base_1 = floorAt(param_204, param_205, param_206);
            float3 param_207 = here;
            float param_208 = base_1;
            int param_209 = row;
            float beam = windowShaft(param_207, param_208, param_209) * strength_1;
            light += ((float3(0.0900000035762786865234375f, 0.06800000369548797607421875f, 0.0419999994337558746337890625f) * beam) / max(surfaceColor, 0.054999999701976776123046875f.xxx));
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
