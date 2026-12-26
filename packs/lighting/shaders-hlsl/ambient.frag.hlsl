static const float _12530[5] = { 0.0625f, 0.25f, 0.375f, 0.25f, 0.0625f };
static const float _12623[3] = { -8.5f, -3.5f, 2.0f };
static const float3 _12960[8] = { float3(0.2199999988079071044921875f, -0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.23000000417232513427734375f, 0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.25f, 0.0f, 0.14000000059604644775390625f), float3(0.319999992847442626953125f, 0.0f, 0.07999999821186065673828125f), float3(0.2800000011920928955078125f, 0.0f, 0.3400000035762786865234375f), float3(0.449999988079071044921875f, 0.0f, 0.5f), float3(0.300000011920928955078125f, -0.14000000059604644775390625f, -0.2199999988079071044921875f), float3(0.300000011920928955078125f, 0.14000000059604644775390625f, -0.2199999988079071044921875f) };
static const float _13057[8] = { 1.0f, 1.0f, 0.85000002384185791015625f, 0.60000002384185791015625f, 0.7200000286102294921875f, 0.5f, 0.62000000476837158203125f, 0.62000000476837158203125f };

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
        bool _13846 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _13855;
        if (_13846)
        {
            _13855 = abs(dL2 - dR2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _13855 = _13846;
        }
        bool _13863;
        if (_13855)
        {
            _13863 = abs(dU2 - dD2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _13863 = _13855;
        }
        if (_13863)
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
    bool _13945 = bridge < 1.0f;
    bool _13953;
    if (_13945)
    {
        _13953 = (rawDepth - bridge) > 0.000349999987520277500152587890625f;
    }
    else
    {
        _13953 = _13945;
    }
    return _13953 ? bridge : rawDepth;
}

int voxelAoRows(int2 oSize)
{
    int aoSize = max(1, (oSize.x / 4));
    return max(1, (((oSize.y - oSize.x) - 256) / (512 + aoSize)));
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _506;
    if (terrain)
    {
        _506 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _506 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _506;
    float _530;
    if (terrain)
    {
        _530 = key;
    }
    else
    {
        _530 = key - (0.800000011920928955078125f * h);
    }
    float s = _530;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _877;
    if (ground < 1.0f)
    {
        _877 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _877 = -100000.0f;
    }
    return _877;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _2008 = size.x <= 0.0f;
    bool _2015;
    if (!_2008)
    {
        _2015 = size.y <= 0.0f;
    }
    else
    {
        _2015 = _2008;
    }
    if (_2015)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _2028;
    if (orientation == 1)
    {
        _2028 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _2042;
        if (orientation == 2)
        {
            _2042 = size - _point;
        }
        else
        {
            float2 _2051;
            if (orientation == 3)
            {
                _2051 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _2051 = _point;
            }
            _2042 = _2051;
        }
        _2028 = _2042;
    }
    float2 source = _2028;
    uint _2070_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _2070_dummy_parameter));
    bool _2077 = mapSize.y >= (mapSize.x * 2);
    bool _2083;
    if (_2077)
    {
        _2083 = mapSize.x > 1;
    }
    else
    {
        _2083 = _2077;
    }
    int2 _2084;
    if (_2083)
    {
        _2084 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _2084 = mapSize;
    }
    int2 baseSize = _2084;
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
    float2 _1873;
    if (orientation == 1)
    {
        _1873 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1887;
        if (orientation == 2)
        {
            _1887 = size - _point;
        }
        else
        {
            float2 _1896;
            if (orientation == 3)
            {
                _1896 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1896 = _point;
            }
            _1887 = _1896;
        }
        _1873 = _1887;
    }
    float2 source = _1873;
    bool _1914 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1922;
    if (!_1914)
    {
        _1922 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1922 = _1914;
    }
    if (_1922)
    {
        return fallback;
    }
    uint _1930_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1930_dummy_parameter));
    bool _1937 = mapSize.y >= (mapSize.x * 2);
    bool _1943;
    if (_1937)
    {
        _1943 = mapSize.x > 1;
    }
    else
    {
        _1943 = _1937;
    }
    int2 _1944;
    if (_1943)
    {
        _1944 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1944 = mapSize;
    }
    int2 baseSize = _1944;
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
    float _2181;
    if (slope > 0.100000001490116119384765625f)
    {
        _2181 = max(0.0f, (z - ground) / ((slope * 4.0f) / 3.0f));
    }
    else
    {
        _2181 = 0.0f;
    }
    return _2181;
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
    float3 _894;
    if (lift.z > 0.5f)
    {
        _894 = float3(1.25f, 1.25f, 1.0f) * lift.y;
    }
    else
    {
        _894 = 0.0f.xxx;
    }
    return _894;
}

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _1036;
    if ((orient & 1) == 0)
    {
        _1036 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _1036 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _1036;
    int margin = int(ambient_frame.w + 0.5f);
    int _1056;
    if (hTiles > 0)
    {
        _1056 = hTiles + (2 * margin);
    }
    else
    {
        _1056 = size.x;
    }
    return _1056;
}

int indoorStories()
{
    uint _1074_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _1074_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _1094 = (row < 0) || (row >= stories);
    bool _1101;
    if (!_1094)
    {
        _1101 = at.x < 0;
    }
    else
    {
        _1101 = _1094;
    }
    bool _1108;
    if (!_1101)
    {
        _1108 = at.y < 0;
    }
    else
    {
        _1108 = _1101;
    }
    bool _1117;
    if (!_1108)
    {
        _1117 = at.x >= size.x;
    }
    else
    {
        _1117 = _1108;
    }
    bool _1125;
    if (!_1117)
    {
        _1125 = at.y >= bandH;
    }
    else
    {
        _1125 = _1117;
    }
    if (_1125)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _1136 = band < 0;
    bool _1147;
    if (!_1136)
    {
        _1147 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _1147 = _1136;
    }
    if (_1147)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _1302_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _1302_dummy_parameter));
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
    float _1339;
    if (code == 0)
    {
        _1339 = fallback;
    }
    else
    {
        _1339 = (ambient_contact.w + (float(row) * 2.9500000476837158203125f)) + (float(code - 1) / 8.0f);
    }
    return _1339;
}

float matchArchWall(float3 rawHere, float2 sceneXY, float rawKey, float nSurfX, out float3 outWallPos, out float2 outWallN)
{
    outWallPos = rawHere;
    outWallN = 0.0f.xx;
    uint _10537_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _10537_dummy_parameter));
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
    float _10673;
    int _10721;
    int _10728;
    int _10750;
    float _10771;
    float _10887;
    float _10908;
    float2 _10928;
    float2 _10935;
    float2 _10946;
    float2 _10962;
    float2 _10973;
    float2 _10980;
    bool _11134;
    float _11294;
    for (int cy = 0; cy <= 1; cy++)
    {
        for (int cx = 0; cx <= 1; cx++)
        {
            int2 cell = baseCell + int2(cx, cy);
            bool _10630 = cell.x < 0;
            bool _10637;
            if (!_10630)
            {
                _10637 = cell.y < 0;
            }
            else
            {
                _10637 = _10630;
            }
            bool _10646;
            if (!_10637)
            {
                _10646 = cell.x >= mSize.x;
            }
            else
            {
                _10646 = _10637;
            }
            bool _10654;
            if (!_10646)
            {
                _10654 = cell.y >= bandH;
            }
            else
            {
                _10654 = _10646;
            }
            if (_10654)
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
                _10673 = terrainBaseAt(param_11, param_12);
            }
            else
            {
                _10673 = ambient_contact.w + (float(baseCode - 1) / 8.0f);
            }
            float base0 = _10673;
            int rBase = clamp(int(floor((shifted.z - base0) / 2.9500000476837158203125f)), 0, stories - 1);
            int wBits = 0;
            for (int rOff = 0; rOff <= 2; rOff++)
            {
                if (rOff == 0)
                {
                    _10721 = rBase;
                }
                else
                {
                    if (rOff == 1)
                    {
                        _10728 = rBase - 1;
                    }
                    else
                    {
                        _10728 = rBase + 1;
                    }
                    _10721 = _10728;
                }
                int r = _10721;
                if ((r < 0) || (r >= stories))
                {
                    continue;
                }
                if (r == 0)
                {
                    _10750 = baseCode;
                }
                else
                {
                    int2 param_13 = cell;
                    int param_14 = 1;
                    int param_15 = r;
                    int2 param_16 = mSize;
                    int param_17 = bandH;
                    int param_18 = stories;
                    _10750 = maskCatFast(param_13, param_14, param_15, param_16, param_17, param_18);
                }
                int rowCode = _10750;
                if (rowCode == 0)
                {
                    _10771 = base0 + (float(r) * 2.9500000476837158203125f);
                }
                else
                {
                    _10771 = (ambient_contact.w + (float(r) * 2.9500000476837158203125f)) + (float(rowCode - 1) / 8.0f);
                }
                float floorZ = _10771;
                bool _10796 = shifted.z < (floorZ - 0.1599999964237213134765625f);
                bool _10806;
                if (!_10796)
                {
                    _10806 = shifted.z > ((floorZ + 2.9500000476837158203125f) + 0.07999999821186065673828125f);
                }
                else
                {
                    _10806 = _10796;
                }
                if (_10806)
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
                bool2 _10882 = (d <= 1).xx;
                float2 wn = float2(_10882.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _10882.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
                if (d <= 1)
                {
                    _10887 = clamp(atS.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _10887 = clamp(atS.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pS = _10887;
                if (d <= 1)
                {
                    _10908 = clamp(atR.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _10908 = clamp(atR.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pR = _10908;
                if (d == 0)
                {
                    _10928 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _10935 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10946 = cMin;
                        }
                        else
                        {
                            _10946 = float2(cMin.x, cMax.y);
                        }
                        _10935 = _10946;
                    }
                    _10928 = _10935;
                }
                float2 segA = _10928;
                if (d == 0)
                {
                    _10962 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _10973 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10980 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _10980 = cMax;
                        }
                        _10973 = _10980;
                    }
                    _10962 = _10973;
                }
                float2 segB = _10962;
                float2 clS = lerp(segA, segB, pS.xx);
                float2 clR = lerp(segA, segB, pR.xx);
                float dS = length(atS - clS);
                float dR = length(atR - clR);
                bool useR = (dot(atR - clR, wn) >= (-0.0199999995529651641845703125f)) && (dR < dS);
                float dist = useR ? dR : dS;
                float w = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist);
                if (w > 0.0f)
                {
                    bool2 _11044 = useR.xx;
                    float2 closest = float2(_11044.x ? clR.x : clS.x, _11044.y ? clR.y : clS.y);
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
                            _11134 = (column > 0.0f) || (column < (-1.0f));
                        }
                        else
                        {
                            _11134 = (column < 0.0f) || (column > 1.0f);
                        }
                        bestOverhangs = _11134;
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
                    bool2 _11251 = useR_1.xx;
                    float2 closest_1 = float2(_11251.x ? clR_1.x : clS_1.x, _11251.y ? clR_1.y : clS_1.y);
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
                        _11294 = (camDelta_1 < (-0.20000000298023223876953125f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f;
                    }
                    else
                    {
                        _11294 = 0.0f;
                    }
                    float endPen_1 = _11294;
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
                    bool2 _11432 = useR_2.xx;
                    float2 closest_2 = float2(_11432.x ? clR_2.x : clS_2.x, _11432.y ? clR_2.y : clS_2.y);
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
    bool _3862 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3872;
    if (!_3862)
    {
        _3872 = op0.x >= float(oSize.x);
    }
    else
    {
        _3872 = _3862;
    }
    bool _3881;
    if (!_3872)
    {
        _3881 = op0.y >= float(halfH);
    }
    else
    {
        _3881 = _3872;
    }
    if (_3881)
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
    bool _3945 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3955;
    if (!_3945)
    {
        _3955 = op1.x >= float(oSize.x);
    }
    else
    {
        _3955 = _3945;
    }
    bool _3964;
    if (!_3955)
    {
        _3964 = op1.y >= float(halfH);
    }
    else
    {
        _3964 = _3955;
    }
    if (_3964)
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
    uint _1363_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1363_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1415;
    float _1428;
    float2 _1549;
    float2 _1557;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _1415 = f.x;
        }
        else
        {
            _1415 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1428 = f.y;
        }
        else
        {
            _1428 = 1.0f - f.y;
        }
        float weight = _1415 * _1428;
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
            _1549 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _1557 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _1565 = (part == 3).xx;
                _1557 = float2(_1565.x ? (-1.0f).xx.x : 1.0f.xx.x, _1565.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _1549 = _1557;
        }
        float2 toward = _1549;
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
    float2 _2720;
    if (part == 1)
    {
        _2720 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _2726;
        if (part == 2)
        {
            _2726 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _2732 = (part == 3).xx;
            _2726 = float2(_2732.x ? (-1.0f).xx.x : 1.0f.xx.x, _2732.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _2720 = _2726;
    }
    float2 toward = _2720;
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
    uint _9924_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _9924_dummy_parameter)));
    float occ = 0.0f;
    float _9938;
    float _9946;
    float _9955;
    int2 _10052;
    int2 _10059;
    float2 _10073;
    float2 _10082;
    float2 _10091;
    float2 _10132;
    float2 _10141;
    float2 _10150;
    for (int d = 0; d < 4; d++)
    {
        if (d == 0)
        {
            _9938 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _9946 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _9955 = u.y;
                }
                else
                {
                    _9955 = 1.0f - u.y;
                }
                _9946 = _9955;
            }
            _9938 = _9946;
        }
        float dist = _9938;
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
                _10052 = int2(-1, 0);
            }
            else
            {
                if (d == 1)
                {
                    _10059 = int2(1, 0);
                }
                else
                {
                    bool2 _10066 = (d == 2).xx;
                    _10059 = int2(_10066.x ? int2(0, -1).x : int2(0, 1).x, _10066.y ? int2(0, -1).y : int2(0, 1).y);
                }
                _10052 = _10059;
            }
            int2 _step = _10052;
            if (d == 0)
            {
                _10073 = float2(0.9900000095367431640625f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _10082 = float2(0.00999999977648258209228515625f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _10091 = float2(u.x, 0.9900000095367431640625f);
                    }
                    else
                    {
                        _10091 = float2(u.x, 0.00999999977648258209228515625f);
                    }
                    _10082 = _10091;
                }
                _10073 = _10082;
            }
            float2 nbrU = _10073;
            int2 param_13 = cell + _step;
            int param_14 = row;
            float2 param_15 = nbrU;
            int rNbr = effectiveRoomAt(param_13, param_14, param_15);
            bool _10116 = rHere == rNbr;
            bool _10125;
            if (!_10116)
            {
                _10125 = (rHere == 0) && (rNbr == 0);
            }
            else
            {
                _10125 = _10116;
            }
            if (_10125)
            {
                continue;
            }
            if (d == 0)
            {
                _10132 = float2(0.0f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _10141 = float2(1.0f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _10150 = float2(u.x, 0.0f);
                    }
                    else
                    {
                        _10150 = float2(u.x, 1.0f);
                    }
                    _10141 = _10150;
                }
                _10132 = _10141;
            }
            float2 edgeLocal = _10132;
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
                float _10428;
                if (part <= 2)
                {
                    _10428 = abs(u.x - u.y) * 0.707106769084930419921875f;
                }
                else
                {
                    _10428 = abs((u.x + u.y) - 1.0f) * 0.707106769084930419921875f;
                }
                float dist_5 = _10428;
                if (dist_5 < 0.560000002384185791015625f)
                {
                    float2 _10455;
                    if (part <= 2)
                    {
                        _10455 = (0.5f * (u.x + u.y)).xx;
                    }
                    else
                    {
                        _10455 = float2(0.5f * ((u.x - u.y) + 1.0f), 0.5f * ((u.y - u.x) + 1.0f));
                    }
                    float2 edgeLocal_1 = _10455;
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
    uint _3613_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _3613_dummy_parameter)));
    float2 wp = ambient_shadowView.xy + (scene * ambient_shadowView.z);
    bool _3626 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3636;
    if (!_3626)
    {
        float2 _3633 = wSize - 0.5f.xx;
        _3636 = any(bool2(wp.x >= _3633.x, wp.y >= _3633.y));
    }
    else
    {
        _3636 = _3626;
    }
    if (_3636)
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
    bool _12406 = wpC.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _12416;
    if (!_12406)
    {
        _12416 = wpC.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _12416 = _12406;
    }
    bool _12426;
    if (!_12416)
    {
        _12426 = wpC.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _12426 = _12416;
    }
    bool _12436;
    if (!_12426)
    {
        _12436 = wpC.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _12436 = _12426;
    }
    if (_12436)
    {
        return 0.0f;
    }
    uint _12443_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _12443_dummy_parameter)));
    bool _12448 = any(bool2(wpC.x < 8.0f.xx.x, wpC.y < 8.0f.xx.y));
    bool _12458;
    if (!_12448)
    {
        float2 _12455 = wSize - 8.0f.xx;
        _12458 = any(bool2(wpC.x >= _12455.x, wpC.y >= _12455.y));
    }
    else
    {
        _12458 = _12448;
    }
    if (_12458)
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
        float wy = _12530[iy + 2];
        for (int ix = -2; ix <= 2; ix++)
        {
            float3 q = float3(here.xy + (float2(float(ix), float(iy)) * 0.0500000007450580596923828125f), here.z + 0.054999999701976776123046875f);
            float3 param = q;
            float param_1 = 0.100000001490116119384765625f;
            acc += (dynamicSimOccAt(param, param_1) * (_12530[ix + 2] * wy));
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
    bool _12212 = p.x < (-0.5f);
    bool _12219;
    if (!_12212)
    {
        _12219 = p.y < (-0.5f);
    }
    else
    {
        _12219 = _12212;
    }
    bool _12228;
    if (!_12219)
    {
        _12228 = p.x >= float(aoSize);
    }
    else
    {
        _12228 = _12219;
    }
    bool _12237;
    if (!_12228)
    {
        _12237 = p.y >= float(aoSize);
    }
    else
    {
        _12237 = _12228;
    }
    if (_12237)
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
        float sy = ambient_view.y + ((snapScene.y + _12623[r]) * scale);
        bool _12634 = sy < 0.0f;
        bool _12643;
        if (!_12634)
        {
            _12643 = sy > float(limit.y);
        }
        else
        {
            _12643 = _12634;
        }
        if (_12643)
        {
            continue;
        }
        int iy = int(floor(sy));
        for (int c = -6; c <= 6; c++)
        {
            float sx = ambient_view.x + ((snapScene.x + (float(c) * 2.5f)) * scale);
            bool _12672 = sx < 0.0f;
            bool _12681;
            if (!_12672)
            {
                _12681 = sx > float(limit.x);
            }
            else
            {
                _12681 = _12672;
            }
            if (_12681)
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

bool onActiveLot(float2 _point)
{
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _624;
    if ((orient & 1) == 0)
    {
        _624 = ambient_drift.zw;
    }
    else
    {
        _624 = ambient_drift.wz;
    }
    float2 size = max(_624, 1.0f.xx);
    bool _644 = all(bool2(_point.x >= 0.25f.xx.x, _point.y >= 0.25f.xx.y));
    bool _653;
    if (_644)
    {
        float2 _650 = size - 0.25f.xx;
        _653 = all(bool2(_point.x <= _650.x, _point.y <= _650.y));
    }
    else
    {
        _653 = _644;
    }
    return _653;
}

float wallCornerAO(float3 here, float2 horizN)
{
    float2 planePos = here.xy + ambient_frame.w.xx;
    float2 at = planePos + (horizN * 0.100000001490116119384765625f);
    int2 baseCell = int2(floor(at - 0.5f.xx));
    float occ = 0.0f;
    int2 _11779;
    int2 _11785;
    float2 _11812;
    float2 _11819;
    float2 _11830;
    float2 _11846;
    float2 _11857;
    float2 _11864;
    float2 _11898;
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
                    _11779 = int2(-1, 0);
                }
                else
                {
                    if (d == 1)
                    {
                        _11785 = int2(1, 0);
                    }
                    else
                    {
                        bool2 _11791 = (d == 2).xx;
                        _11785 = int2(_11791.x ? int2(0, -1).x : int2(0, 1).x, _11791.y ? int2(0, -1).y : int2(0, 1).y);
                    }
                    _11779 = _11785;
                }
                int2 _step = _11779;
                float perpWeight = 1.0f - smoothstep(0.7599999904632568359375f, 0.949999988079071044921875f, -dot(float2(_step), horizN));
                if (perpWeight <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d == 0)
                {
                    _11812 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _11819 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _11830 = cMin;
                        }
                        else
                        {
                            _11830 = float2(cMin.x, cMax.y);
                        }
                        _11819 = _11830;
                    }
                    _11812 = _11819;
                }
                float2 segA = _11812;
                if (d == 0)
                {
                    _11846 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _11857 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _11864 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _11864 = cMax;
                        }
                        _11857 = _11864;
                    }
                    _11846 = _11857;
                }
                float2 segB = _11846;
                float frontHemi = smoothstep(0.14000000059604644775390625f, 0.449999988079071044921875f, max(dot(segA - planePos, horizN), dot(segB - planePos, horizN)));
                if (frontHemi <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d <= 1)
                {
                    _11898 = float2(segA.x, clamp(at.y, cMin.y, cMax.y));
                }
                else
                {
                    _11898 = float2(clamp(at.x, cMin.x, cMax.x), segA.y);
                }
                float2 closest = _11898;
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
    float _3257;
    if (f00 == 0)
    {
        _3257 = 0.0f;
    }
    else
    {
        _3257 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f00) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _3257;
    float _3289;
    if (f10 == 0)
    {
        _3289 = 0.0f;
    }
    else
    {
        _3289 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f10) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _3289;
    float _3321;
    if (f01 == 0)
    {
        _3321 = 0.0f;
    }
    else
    {
        _3321 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f01) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _3321;
    float _3353;
    if (f11 == 0)
    {
        _3353 = 0.0f;
    }
    else
    {
        _3353 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f11) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _3353;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float dualViewHullAtPrecomp(float3 q, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float spreadPx)
{
    float pad = 0.180000007152557373046875f + (0.0199999995529651641845703125f * spreadPx);
    float2 op0 = float2(((q.x - q.y) + lotSz.x) * 16.0f, (((q.x + q.y) * 8.0f) - (q.z * 20.0f)) + topMarginHalf);
    bool _3446 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3456;
    if (!_3446)
    {
        _3456 = op0.x >= float(oSize.x);
    }
    else
    {
        _3456 = _3446;
    }
    bool _3465;
    if (!_3456)
    {
        _3465 = op0.y >= float(halfH);
    }
    else
    {
        _3465 = _3456;
    }
    if (_3465)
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
    bool _3532 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3542;
    if (!_3532)
    {
        _3542 = op1.x >= float(oSize.x);
    }
    else
    {
        _3542 = _3532;
    }
    bool _3551;
    if (!_3542)
    {
        _3551 = op1.y >= float(halfH);
    }
    else
    {
        _3551 = _3542;
    }
    if (_3551)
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
    float _13036;
    for (int i = 0; i < 8; i++)
    {
        float3 o = _12960[i];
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
            _13036 = dualViewHullAtPrecomp(param_10, param_11, param_12, param_13, param_14, param_15, param_16);
        }
        else
        {
            _13036 = 0.0f;
        }
        float occ = _13036;
        sum += (occ * _13057[i]);
        wSum += _13057[i];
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
    bool _13121 = wp.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _13131;
    if (!_13121)
    {
        _13131 = wp.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _13131 = _13121;
    }
    bool _13141;
    if (!_13131)
    {
        _13141 = wp.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _13141 = _13131;
    }
    bool _13151;
    if (!_13141)
    {
        _13151 = wp.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _13151 = _13141;
    }
    if (_13151)
    {
        return 0.0f;
    }
    uint _13158_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _13158_dummy_parameter)));
    bool _13163 = any(bool2(wp.x < 6.0f.xx.x, wp.y < 6.0f.xx.y));
    bool _13173;
    if (!_13163)
    {
        float2 _13170 = wSize - 6.0f.xx;
        _13173 = any(bool2(wp.x >= _13170.x, wp.y >= _13170.y));
    }
    else
    {
        _13173 = _13163;
    }
    if (_13173)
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
    float _11584;
    float _11592;
    float _11601;
    for (int d = 0; d < 4; d++)
    {
        if ((wEdges & (1 << d)) == 0)
        {
            continue;
        }
        if (d == 0)
        {
            _11584 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _11592 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _11601 = u.y;
                }
                else
                {
                    _11601 = 1.0f - u.y;
                }
                _11592 = _11601;
            }
            _11584 = _11592;
        }
        float dist = _11584;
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
    float2 _5594;
    if (part == 1)
    {
        _5594 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _5600;
        if (part == 2)
        {
            _5600 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _5606 = (part == 3).xx;
            _5600 = float2(_5606.x ? (-1.0f).xx.x : 1.0f.xx.x, _5606.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _5594 = _5600;
    }
    float2 toward = _5594;
    return dot(localU - 0.5f.xx, toward) >= 0.0f;
}

float lampFoundationVis(float3 here, float3 lampLot)
{
    bool3 _6702 = (here.z < lampLot.z).xxx;
    float3 lo = float3(_6702.x ? here.x : lampLot.x, _6702.y ? here.y : lampLot.y, _6702.z ? here.z : lampLot.z);
    bool3 _6712 = (here.z < lampLot.z).xxx;
    float3 hi = float3(_6712.x ? lampLot.x : here.x, _6712.y ? lampLot.y : here.y, _6712.z ? lampLot.z : here.z);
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
    bool _6746 = depth < 0.0599999986588954925537109375f;
    bool _6755;
    if (!_6746)
    {
        _6755 = hi.z < (topZ + 0.0500000007450580596923828125f);
    }
    else
    {
        _6755 = _6746;
    }
    if (_6755)
    {
        return 1.0f;
    }
    float t = depth / (hi.z - lo.z);
    float2 dirXY = hi.xy - lo.xy;
    float lenXY = length(dirXY);
    float2 _6785;
    if (lenXY > 9.9999997473787516355514526367188e-05f)
    {
        _6785 = (dirXY / lenXY.xx) * 0.039999999105930328369140625f;
    }
    else
    {
        _6785 = 0.0f.xx;
    }
    float2 p = ((lo.xy + (dirXY * t)) + _6785) + ambient_frame.w.xx;
    int2 c = int2(floor(p));
    int2 param_6 = c;
    int param_7 = 2;
    int param_8 = 0;
    int bits = maskCatAt(param_6, param_7, param_8);
    bool _6812 = (bits & 8) == 0;
    bool _6827;
    if (!_6812)
    {
        int2 param_9 = c;
        int param_10 = 0;
        float param_11 = topZ - 1.0f;
        _6827 = abs(floorAt(param_9, param_10, param_11) - topZ) > 0.20000000298023223876953125f;
    }
    else
    {
        _6827 = _6812;
    }
    bool _6841;
    if (!_6827)
    {
        int param_12 = bits & 7;
        float2 param_13 = p - float2(c);
        _6841 = !inCellPart(param_12, param_13);
    }
    else
    {
        _6841 = _6827;
    }
    if (_6841)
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
    float _7004;
    for (int s = sMin; s <= sMax; s++)
    {
        float nomZ = base0 + (float(s) * 2.9500000476837158203125f);
        bool _6963 = nomZ > (zMin + 0.0500000007450580596923828125f);
        bool _6970;
        if (_6963)
        {
            _6970 = nomZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _6970 = _6963;
        }
        bool between = _6970;
        bool _6973 = onFlatFloor > 0.5f;
        bool _6982;
        if (_6973)
        {
            _6982 = lampLot.z < (here.z - 0.20000000298023223876953125f);
        }
        else
        {
            _6982 = _6973;
        }
        bool _6991;
        if (_6982)
        {
            _6991 = abs(here.z - nomZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _6991 = _6982;
        }
        bool underReceiverFloor = _6991;
        if ((!between) && (!underReceiverFloor))
        {
            continue;
        }
        if (abs(dz) > 9.9999997473787516355514526367188e-05f)
        {
            _7004 = clamp((nomZ - lampLot.z) / dz, 0.0f, 1.0f);
        }
        else
        {
            _7004 = 1.0f;
        }
        float t = _7004;
        float2 p = lerp(lampLot.xy, here.xy, t.xx) + ambient_frame.w.xx;
        int2 c = int2(floor(p));
        int2 param_8 = c;
        int param_9 = s;
        float param_10 = nomZ;
        float slabZ = floorAt(param_8, param_9, param_10);
        bool _7044 = slabZ > (zMin + 0.0500000007450580596923828125f);
        bool _7051;
        if (_7044)
        {
            _7051 = slabZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _7051 = _7044;
        }
        bool slabBetween = _7051;
        bool _7054 = onFlatFloor > 0.5f;
        bool _7062;
        if (_7054)
        {
            _7062 = lampLot.z < (slabZ - 0.20000000298023223876953125f);
        }
        else
        {
            _7062 = _7054;
        }
        bool _7071;
        if (_7062)
        {
            _7071 = abs(here.z - slabZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _7071 = _7062;
        }
        bool slabUnderFloor = _7071;
        bool _7074 = slabBetween || slabUnderFloor;
        bool _7087;
        if (_7074)
        {
            int2 param_11 = c;
            int param_12 = s;
            float2 param_13 = p - float2(c);
            _7087 = hasFloorSlabAt(param_11, param_12, param_13);
        }
        else
        {
            _7087 = _7074;
        }
        if (_7087)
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
    uint _7131_dummy_parameter;
    int2 maskTexSize = int2(spvTextureSize(indoorMap, uint(0), _7131_dummy_parameter));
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
    float _7269;
    float _7340;
    float _7363;
    float _7439;
    int2 _7515;
    float _7549;
    float2 _7587;
    int _7603;
    int _7624;
    float _7658;
    int2 _7724;
    for (int i = 0; i < 28; i++)
    {
        bool _7209 = cell.x < 0;
        bool _7215;
        if (_7209)
        {
            _7215 = stepDir.x <= 0;
        }
        else
        {
            _7215 = _7209;
        }
        bool _7230;
        if (!_7215)
        {
            bool _7223 = cell.x >= maskTexSize.x;
            bool _7229;
            if (_7223)
            {
                _7229 = stepDir.x >= 0;
            }
            else
            {
                _7229 = _7223;
            }
            _7230 = _7229;
        }
        else
        {
            _7230 = _7215;
        }
        bool _7243;
        if (!_7230)
        {
            bool _7236 = cell.y < 0;
            bool _7242;
            if (_7236)
            {
                _7242 = stepDir.y <= 0;
            }
            else
            {
                _7242 = _7236;
            }
            _7243 = _7242;
        }
        else
        {
            _7243 = _7230;
        }
        bool _7257;
        if (!_7243)
        {
            bool _7250 = cell.y >= maskBandH;
            bool _7256;
            if (_7250)
            {
                _7256 = stepDir.y >= 0;
            }
            else
            {
                _7256 = _7250;
            }
            _7257 = _7256;
        }
        else
        {
            _7257 = _7243;
        }
        if (_7257)
        {
            break;
        }
        bool alongX = next.x < next.y;
        if (alongX)
        {
            _7269 = next.x;
        }
        else
        {
            _7269 = next.y;
        }
        float t = _7269;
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
                    _7340 = direction.x - direction.y;
                }
                else
                {
                    _7340 = direction.x + direction.y;
                }
                float denom = _7340;
                if (abs(denom) > 9.9999997473787516355514526367188e-05f)
                {
                    if (part <= 2)
                    {
                        _7363 = ((start.y - float(cell.y)) - (start.x - float(cell.x))) / denom;
                    }
                    else
                    {
                        _7363 = ((1.0f - (start.x - float(cell.x))) - (start.y - float(cell.y))) / denom;
                    }
                    float tDiag = _7363;
                    bool _7403 = tDiag > max(tPrev, 0.02999999932944774627685546875f);
                    bool _7410;
                    if (_7403)
                    {
                        _7410 = tDiag <= (segEnd + 9.9999997473787516355514526367188e-05f);
                    }
                    else
                    {
                        _7410 = _7403;
                    }
                    if (_7410)
                    {
                        float2 uDiag = (start + (direction * tDiag)) - float2(cell);
                        bool _7426 = all(bool2(uDiag.x >= (-0.00999999977648258209228515625f).xx.x, uDiag.y >= (-0.00999999977648258209228515625f).xx.y));
                        bool _7433;
                        if (_7426)
                        {
                            _7433 = all(bool2(uDiag.x <= 1.0099999904632568359375f.xx.x, uDiag.y <= 1.0099999904632568359375f.xx.y));
                        }
                        else
                        {
                            _7433 = _7426;
                        }
                        if (_7433)
                        {
                            if (rowCell == 0)
                            {
                                _7439 = cellBase0;
                            }
                            else
                            {
                                int2 param_7 = cell;
                                int param_8 = rowCell;
                                float param_9 = cellBase0 + (float(rowCell) * 2.9500000476837158203125f);
                                _7439 = floorAt(param_7, param_8, param_9);
                            }
                            float floorH = _7439;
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
                _7515 = int2(stepDir.x, 0);
            }
            else
            {
                _7515 = int2(0, stepDir.y);
            }
            int2 to = cell + _7515;
            int2 param_10 = to;
            int param_11 = 1;
            int param_12 = 0;
            int toCode0 = maskCatAt(param_10, param_11, param_12);
            if ((cellCode0 | toCode0) != 0)
            {
                float zCross = here.z + (t * rise);
                if (cellCode0 != 0)
                {
                    _7549 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
                }
                else
                {
                    _7549 = ambient_contact.w + (float(toCode0 - 1) / 8.0f);
                }
                float base0 = _7549;
                int row = clamp(int(floor(((zCross - base0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
                float2 crossing = start + (direction * t);
                if (alongX)
                {
                    _7587 = float2(float(stepDir.x), 0.0f);
                }
                else
                {
                    _7587 = float2(0.0f, float(stepDir.y));
                }
                float2 edgeStep = _7587;
                if (cellCode0 != 0)
                {
                    int2 param_13 = cell;
                    int param_14 = row;
                    float2 param_15 = (crossing - float2(cell)) - (edgeStep * 0.00999999977648258209228515625f);
                    _7603 = effectiveRoomAt(param_13, param_14, param_15);
                }
                else
                {
                    _7603 = 0;
                }
                int roomA = _7603;
                if (toCode0 != 0)
                {
                    int2 param_16 = to;
                    int param_17 = row;
                    float2 param_18 = (crossing - float2(to)) + (edgeStep * 0.00999999977648258209228515625f);
                    _7624 = effectiveRoomAt(param_16, param_17, param_18);
                }
                else
                {
                    _7624 = 0;
                }
                int roomB = _7624;
                bool _7644 = roomA != roomB;
                bool _7652;
                if (_7644)
                {
                    _7652 = (roomA > 0) || (roomB > 0);
                }
                else
                {
                    _7652 = _7644;
                }
                if (_7652)
                {
                    if (row == 0)
                    {
                        _7658 = base0;
                    }
                    else
                    {
                        int2 param_19 = to;
                        int param_20 = row;
                        float param_21 = base0 + (float(row) * 2.9500000476837158203125f);
                        int2 param_22 = cell;
                        int param_23 = row;
                        float param_24 = floorAt(param_19, param_20, param_21);
                        _7658 = floorAt(param_22, param_23, param_24);
                    }
                    float floorH_1 = _7658;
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
                _7724 = int2(stepDir.x, 0);
            }
            else
            {
                _7724 = int2(0, stepDir.y);
            }
            cell += _7724;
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
    bool _5069 = xy.x < (-0.449999988079071044921875f);
    bool _5076;
    if (!_5069)
    {
        _5076 = xy.y < (-0.449999988079071044921875f);
    }
    else
    {
        _5076 = _5069;
    }
    bool _5086;
    if (!_5076)
    {
        _5086 = xy.x > (lotSz.x + 0.449999988079071044921875f);
    }
    else
    {
        _5086 = _5076;
    }
    bool _5096;
    if (!_5086)
    {
        _5096 = xy.y > (lotSz.y + 0.449999988079071044921875f);
    }
    else
    {
        _5096 = _5086;
    }
    if (_5096)
    {
        return false;
    }
    int2 cg = clamp(int2(floor(xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
    int y = vAoYBase + cg.y;
    int allMaxB = int((voxelMap.Load(int3(int2(cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _5127 = allMaxB == 0;
    bool _5140;
    if (!_5127)
    {
        _5140 = qMinZ > ((float(allMaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _5140 = _5127;
    }
    if (_5140)
    {
        return false;
    }
    int allMinB = int((voxelMap.Load(int3(int2(vAoSize + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _5159 = allMinB > 0;
    bool _5170;
    if (_5159)
    {
        _5170 = qMaxZ < ((float(allMinB - 1) * 0.125f) - 4.38000011444091796875f);
    }
    else
    {
        _5170 = _5159;
    }
    if (_5170)
    {
        return false;
    }
    int s1MaxB = int((voxelMap.Load(int3(int2((2 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _5190 = s1MaxB == 0;
    bool _5201;
    if (!_5190)
    {
        _5201 = qMinZ > ((float(s1MaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _5201 = _5190;
    }
    if (_5201)
    {
        int upMinB = int((voxelMap.Load(int3(int2((3 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
        bool _5220 = upMinB == 0;
        bool _5231;
        if (!_5220)
        {
            _5231 = qMaxZ < ((float(upMinB - 1) * 0.125f) - 4.38000011444091796875f);
        }
        else
        {
            _5231 = _5220;
        }
        if (_5231)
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
    bool _4367 = maxR < 0.5f;
    bool _4378;
    if (!_4367)
    {
        _4378 = (maxR - 14.8999996185302734375f) < (kMin - pad);
    }
    else
    {
        _4378 = _4367;
    }
    if (_4378)
    {
        return 0.0f;
    }
    float4 gB = voxelMap.GatherBlue(_voxelMap_sampler, gUv) * 255.0f;
    bool _4392 = gR.x > 0.5f;
    bool _4402;
    if (_4392)
    {
        _4402 = (gR.x - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4402 = _4392;
    }
    bool _4413;
    if (_4402)
    {
        _4413 = (gB.x - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4413 = _4402;
    }
    bool _4416 = gR.y > 0.5f;
    bool _4426;
    if (_4416)
    {
        _4426 = (gR.y - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4426 = _4416;
    }
    bool _4436;
    if (_4426)
    {
        _4436 = (gB.y - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4436 = _4426;
    }
    bool _4439 = gR.z > 0.5f;
    bool _4449;
    if (_4439)
    {
        _4449 = (gR.z - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4449 = _4439;
    }
    bool _4459;
    if (_4449)
    {
        _4459 = (gB.z - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4459 = _4449;
    }
    bool _4462 = gR.w > 0.5f;
    bool _4472;
    if (_4462)
    {
        _4472 = (gR.w - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4472 = _4462;
    }
    bool _4482;
    if (_4472)
    {
        _4482 = (gB.w - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4482 = _4472;
    }
    bool4 cand = bool4(_4413, _4436, _4459, _4482);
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
    float _4714;
    if (f00 == 0)
    {
        _4714 = 0.0f;
    }
    else
    {
        _4714 = smoothstep(-pad, kTop, ((float(f00) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _4714;
    float _4748;
    if (f10 == 0)
    {
        _4748 = 0.0f;
    }
    else
    {
        _4748 = smoothstep(-pad, kTop, ((float(f10) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _4748;
    float _4782;
    if (f01 == 0)
    {
        _4782 = 0.0f;
    }
    else
    {
        _4782 = smoothstep(-pad, kTop, ((float(f01) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _4782;
    float _4816;
    if (f11 == 0)
    {
        _4816 = 0.0f;
    }
    else
    {
        _4816 = smoothstep(-pad, kTop, ((float(f11) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _4816;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float evalHullInterval3D(float3 qSub, float3 halfStepQ, float pad, float kTop, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float2 invVSize)
{
    float2 op0 = float2(((qSub.x - qSub.y) + lotSz.x) * 16.0f, (((qSub.x + qSub.y) * 8.0f) - (qSub.z * 20.0f)) + topMarginHalf);
    bool _4887 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _4897;
    if (!_4887)
    {
        _4897 = op0.x >= float(oSize.x);
    }
    else
    {
        _4897 = _4887;
    }
    bool _4906;
    if (!_4897)
    {
        _4906 = op0.y >= float(halfH);
    }
    else
    {
        _4906 = _4897;
    }
    if (_4906)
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
    bool _4994 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _5004;
    if (!_4994)
    {
        _5004 = op1.x >= float(oSize.x);
    }
    else
    {
        _5004 = _4994;
    }
    bool _5013;
    if (!_5004)
    {
        _5013 = op1.y >= float(halfH);
    }
    else
    {
        _5013 = _5004;
    }
    if (_5013)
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
    float2 _5268 = (-marginPx).xx;
    bool _5270 = any(bool2(op0Mid.x < _5268.x, op0Mid.y < _5268.y));
    bool _5282;
    if (!_5270)
    {
        _5282 = op0Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5282 = _5270;
    }
    bool _5293;
    if (!_5282)
    {
        _5293 = op0Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5293 = _5282;
    }
    if (_5293)
    {
        return;
    }
    float3 qBMid = float3(lotSz.y - qMid.y, qMid.x, qMid.z);
    float2 op1Mid = float2(((qBMid.x - qBMid.y) + lotSz.x) * 16.0f, (((qBMid.x + qBMid.y) * 8.0f) - (qBMid.z * 20.0f)) + topMarginHalf);
    float2 _5334 = (-marginPx).xx;
    bool _5336 = any(bool2(op1Mid.x < _5334.x, op1Mid.y < _5334.y));
    bool _5348;
    if (!_5336)
    {
        _5348 = op1Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5348 = _5336;
    }
    bool _5359;
    if (!_5348)
    {
        _5359 = op1Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5359 = _5348;
    }
    if (_5359)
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
    bool _3995 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _4005;
    if (!_3995)
    {
        float2 _4002 = wSize - 0.5f.xx;
        _4005 = any(bool2(wp.x >= _4002.x, wp.y >= _4002.y));
    }
    else
    {
        _4005 = _3995;
    }
    if (_4005)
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
    bool _4147 = wpMid.x < (ambient_dynShadowBounds.x - rBound);
    bool _4158;
    if (!_4147)
    {
        _4158 = wpMid.y < (ambient_dynShadowBounds.y - rBound);
    }
    else
    {
        _4158 = _4147;
    }
    bool _4169;
    if (!_4158)
    {
        _4169 = wpMid.x > (ambient_dynShadowBounds.z + rBound);
    }
    else
    {
        _4169 = _4158;
    }
    bool _4180;
    if (!_4169)
    {
        _4180 = wpMid.y > (ambient_dynShadowBounds.w + rBound);
    }
    else
    {
        _4180 = _4169;
    }
    if (_4180)
    {
        return;
    }
    bool _4188 = any(bool2(wpMid.x < (-3.0f).xx.x, wpMid.y < (-3.0f).xx.y));
    bool _4198;
    if (!_4188)
    {
        float2 _4195 = wSize + 3.0f.xx;
        _4198 = any(bool2(wpMid.x >= _4195.x, wpMid.y >= _4195.y));
    }
    else
    {
        _4198 = _4188;
    }
    if (_4198)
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
    bool _2250 = any(bool2(wp.x < 1.0f.xx.x, wp.y < 1.0f.xx.y));
    bool _2260;
    if (!_2250)
    {
        float2 _2257 = wSize - 1.0f.xx;
        _2260 = any(bool2(wp.x >= _2257.x, wp.y >= _2257.y));
    }
    else
    {
        _2260 = _2250;
    }
    if (_2260)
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
        uint _2506_dummy_parameter;
        float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _2506_dummy_parameter)));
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
    bool _2577 = any(bool2(pixel.x < 0.0f.xx.x, pixel.y < 0.0f.xx.y));
    bool _2586;
    if (!_2577)
    {
        _2586 = pixel.x >= ambient_extent.x;
    }
    else
    {
        _2586 = _2577;
    }
    bool _2595;
    if (!_2586)
    {
        _2595 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _2595 = _2586;
    }
    if (_2595)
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
    uint _7859_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _7859_dummy_parameter)));
    int2 hMax = int2(gridSize) - int2(1, 1);
    uint _7869_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _7869_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    float2 invVSize = 1.0f.xx / float2(max(vSize, int2(1, 1)));
    uint _7883_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _7883_dummy_parameter)));
    int _7887;
    if (hasVoxels)
    {
        int2 param = vSize;
        _7887 = voxelAoRows(param);
    }
    else
    {
        _7887 = 1;
    }
    int vAoRows = _7887;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _7914 = hasVoxels && (vAoSize > 0);
    bool _7923;
    if (_7914)
    {
        _7923 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _7923 = _7914;
    }
    bool hasColBounds = _7923;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    float2 rayProj = float2(32.0f * (outDir.x - outDir.y), (16.0f * (outDir.x + outDir.y)) - (40.0f * outDir.z));
    float projLen = length(rayProj);
    float2 _7965;
    if (projLen > 0.001000000047497451305389404296875f)
    {
        _7965 = rayProj / projLen.xx;
    }
    else
    {
        _7965 = float2(1.0f, 0.0f);
    }
    float2 rayDirPx = _7965;
    float2 rayPerp = float2(-rayDirPx.y, rayDirPx.x);
    float wScale = max(ambient_shadowView.z, 0.5f);
    float drBase = clamp(1.5f / max(projLen, 20.0f), 0.05200000107288360595703125f, 0.0719999969005584716796875f);
    float spanR = rEnd - rStart;
    float farAccel = max(0.0f, (spanR - (32.0f * drBase)) / 496.0f);
    float signedKeyRate = (outDir.x + outDir.y) + (0.800000011920928955078125f * outDir.z);
    float keyRate = abs(signedKeyRate);
    float keyPerPx = signedKeyRate / max(projLen * wScale, 1.0f);
    float horizLen = length(outDir.xy);
    float2 _8031;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _8031 = outDir.xy / horizLen.xx;
    }
    else
    {
        _8031 = float2(1.0f, 0.0f);
    }
    float2 lampAzimuth = _8031;
    float2 _8044;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _8044 = (float2(-outDir.y, outDir.x) / horizLen.xx) * 1.4500000476837158203125f;
    }
    else
    {
        _8044 = float2(1.4500000476837158203125f, 0.0f);
    }
    float2 perpTexel = _8044;
    float lightRadiusScenePx = isFire ? 11.0f : 7.0f;
    float2 diskJitter = 0.0f.xx;
    bool3 _8072 = (abs(outDir.z) < 0.920000016689300537109375f).xxx;
    float3 refAxis = float3(_8072.x ? float3(0.0f, 0.0f, 1.0f).x : float3(1.0f, 0.0f, 0.0f).x, _8072.y ? float3(0.0f, 0.0f, 1.0f).y : float3(1.0f, 0.0f, 0.0f).y, _8072.z ? float3(0.0f, 0.0f, 1.0f).z : float3(1.0f, 0.0f, 0.0f).z);
    float3 coneU = normalize(cross(outDir, refAxis));
    float3 coneV = cross(outDir, coneU);
    float4 laneLit = 1.0f.xxxx;
    float2 simLaneLit = 1.0f.xx;
    bool hasSimInLampRay = false;
    bool _8089 = ambient_shadowView.w > 0.5f;
    bool _8097;
    if (_8089)
    {
        _8097 = ambient_dynShadowBounds.x <= ambient_dynShadowBounds.z;
    }
    else
    {
        _8097 = _8089;
    }
    if (_8097)
    {
        float3 param_1 = lampLot;
        float2 wpA = ambient_shadowView.xy + (sceneOf(param_1) * ambient_shadowView.z);
        float3 param_2 = origin;
        float2 wpB = ambient_shadowView.xy + (sceneOf(param_2) * ambient_shadowView.z);
        float padS = (2.599999904632568359375f * wScale) + 4.0f;
        float2 segMin = min(wpA, wpB) - padS.xx;
        float2 segMax = max(wpA, wpB) + padS.xx;
        bool _8145 = segMax.x >= ambient_dynShadowBounds.x;
        bool _8153;
        if (_8145)
        {
            _8153 = segMin.x <= ambient_dynShadowBounds.z;
        }
        else
        {
            _8153 = _8145;
        }
        bool _8161;
        if (_8153)
        {
            _8161 = segMax.y >= ambient_dynShadowBounds.y;
        }
        else
        {
            _8161 = _8153;
        }
        bool _8169;
        if (_8161)
        {
            _8169 = segMin.y <= ambient_dynShadowBounds.w;
        }
        else
        {
            _8169 = _8161;
        }
        hasSimInLampRay = _8169;
    }
    float lampChebRate = max(max(abs(outDir.x), abs(outDir.y)), 9.9999997473787516355514526367188e-05f);
    float r = rStart;
    float solidRun = 0.0f;
    float lit = 1.0f;
    float _8319;
    float _8423;
    float _8704;
    float _8904;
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
            bool _8241 = lampSampleMode(param_3, param_4, param_5) == 1;
            bool _8247;
            if (_8241)
            {
                _8247 = qStart.x >= 0.0f;
            }
            else
            {
                _8247 = _8241;
            }
            bool _8253;
            if (_8247)
            {
                _8253 = qStart.y >= 0.0f;
            }
            else
            {
                _8253 = _8247;
            }
            bool _8261;
            if (_8253)
            {
                _8261 = qStart.x < lotSz.x;
            }
            else
            {
                _8261 = _8253;
            }
            bool _8269;
            if (_8261)
            {
                _8269 = qStart.y < lotSz.y;
            }
            else
            {
                _8269 = _8261;
            }
            if (_8269)
            {
                int2 cg0 = clamp(int2(floor(qStart.xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
                int y0 = vAoYBase + cg0.y;
                int m0 = int((voxelMap.Load(int3(int2(cg0.x, y0), 0)).w * 255.0f) + 0.5f);
                if (m0 == 0)
                {
                    int dCheb = int((voxelMap.Load(int3(int2(vAoSize + cg0.x, y0), 0)).w * 255.0f) + 0.5f);
                    if (dCheb >= 2)
                    {
                        _8319 = min(r + max(dr, (float(dCheb - 1) * 0.125f) / lampChebRate), rEnd);
                    }
                    else
                    {
                        _8319 = rNext;
                    }
                    r = _8319;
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
            bool _8373 = all(bool2(texel.x >= 1.0f.xx.x, texel.y >= 1.0f.xx.y));
            bool _8382;
            if (_8373)
            {
                float2 _8379 = gridSize - 1.0f.xx;
                _8382 = all(bool2(texel.x <= _8379.x, texel.y <= _8379.y));
            }
            else
            {
                _8382 = _8373;
            }
            if (_8382)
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
                        _8423 = smoothstep(0.4199999868869781494140625f, 0.7200000286102294921875f, radial);
                    }
                    else
                    {
                        _8423 = (1.0f - smoothstep(0.2599999904632568359375f, 0.4199999868869781494140625f, radial)) * smoothstep(0.5f, 0.680000007152557373046875f, lampLot.z - q.z);
                    }
                    sourceFade *= _8423;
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
                        bool _8491 = !hasColBounds;
                        bool _8515;
                        if (!_8491)
                        {
                            float2 param_9 = q.xy;
                            float param_10 = q.z - halfDz;
                            float param_11 = q.z + halfDz;
                            int param_12 = vAoSize;
                            int param_13 = vAoYBase;
                            float2 param_14 = lotSz;
                            _8515 = voxelColumnOverlap(param_9, param_10, param_11, param_12, param_13, param_14);
                        }
                        else
                        {
                            _8515 = _8491;
                        }
                        if (_8515)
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
                        bool _8574 = !hasColBounds;
                        bool _8621;
                        if (!_8574)
                        {
                            float2 param_30 = qA.xy;
                            float param_31 = q.z - halfDz;
                            float param_32 = q.z + halfDz;
                            int param_33 = vAoSize;
                            int param_34 = vAoYBase;
                            float2 param_35 = lotSz;
                            bool _8597 = voxelColumnOverlap(param_30, param_31, param_32, param_33, param_34, param_35);
                            bool _8620;
                            if (_8597)
                            {
                                float2 param_36 = qB.xy;
                                float param_37 = q.z - halfDz;
                                float param_38 = q.z + halfDz;
                                int param_39 = vAoSize;
                                int param_40 = vAoYBase;
                                float2 param_41 = lotSz;
                                _8620 = voxelColumnOverlap(param_36, param_37, param_38, param_39, param_40, param_41);
                            }
                            else
                            {
                                _8620 = _8597;
                            }
                            _8621 = _8620;
                        }
                        else
                        {
                            _8621 = _8574;
                        }
                        if (_8621)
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
                            _8704 = smoothstep(0.4000000059604644775390625f, 0.64999997615814208984375f, dToReceiver);
                        }
                        else
                        {
                            _8704 = 1.0f;
                        }
                        float simLampGuard = _8704;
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
                    bool _8785 = sampleMode == 1;
                    bool _8793;
                    if (_8785)
                    {
                        _8793 = (onSim < 0.5f) || (dToReceiver > 0.449999988079071044921875f);
                    }
                    else
                    {
                        _8793 = _8785;
                    }
                    if (_8793)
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
                                _8904 = solidRun + stepLen;
                            }
                            else
                            {
                                _8904 = max(0.0f, solidRun - (2.0f * stepLen));
                            }
                            solidRun = _8904;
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
    float3 _13375;
    if (tap.w > 0.0199999995529651641845703125f)
    {
        _13375 = tap.xyz / max(tap.w, 0.0500000007450580596923828125f).xxx;
    }
    else
    {
        _13375 = 0.0f.xxx;
    }
    return _13375;
}

float3 gatherRoomBounceGI(float3 here, float2 horizN, float2 nLotXY, float isVertical, float onFlatFloor, float onDynamicSim, int storiesCount)
{
    uint _13392_dummy_parameter;
    int2 bSize = int2(spvTextureSize(bounceMap, uint(0), _13392_dummy_parameter));
    bool _13395 = bSize.x <= 1;
    bool _13403;
    if (!_13395)
    {
        _13403 = ambient_skyExtra.w <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _13403 = _13395;
    }
    if (_13403)
    {
        return 0.0f.xxx;
    }
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _13416;
    if ((orient & 1) == 0)
    {
        _13416 = ambient_drift.zw;
    }
    else
    {
        _13416 = ambient_drift.wz;
    }
    float2 camLotSz = max(_13416, 1.0f.xx);
    bool2 _13433 = (length(horizN) > 0.1500000059604644775390625f).xx;
    float2 surfFwd = normalize(lerp(0.707106769084930419921875f.xx, float2(_13433.x ? horizN.x : 0.707106769084930419921875f.xx.x, _13433.y ? horizN.y : 0.707106769084930419921875f.xx.y), isVertical.xx));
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
    float2 _13583;
    float2 _13590;
    float2 _13597;
    float _13614;
    float _13621;
    float _13629;
    float _13637;
    for (int k = 0; k < 5; k++)
    {
        if (k == 0)
        {
            _13583 = off0;
        }
        else
        {
            if (k == 1)
            {
                _13590 = off1;
            }
            else
            {
                if (k == 2)
                {
                    _13597 = off2;
                }
                else
                {
                    bool2 _13606 = (k == 3).xx;
                    _13597 = float2(_13606.x ? off3.x : off4.x, _13606.y ? off3.y : off4.y);
                }
                _13590 = _13597;
            }
            _13583 = _13590;
        }
        float2 offK = _13583;
        if (k == 0)
        {
            _13614 = w0;
        }
        else
        {
            if (k == 1)
            {
                _13621 = w14.x;
            }
            else
            {
                if (k == 2)
                {
                    _13629 = w14.y;
                }
                else
                {
                    if (k == 3)
                    {
                        _13637 = w14.z;
                    }
                    else
                    {
                        _13637 = w14.w;
                    }
                    _13629 = _13637;
                }
                _13621 = _13629;
            }
            _13614 = _13621;
        }
        float wK = _13614;
        float2 qXY = probeXY + offK;
        bool _13655 = any(bool2(qXY.x < 0.0f.xx.x, qXY.y < 0.0f.xx.y));
        bool _13663;
        if (!_13655)
        {
            _13663 = any(bool2(qXY.x >= camLotSz.x, qXY.y >= camLotSz.y));
        }
        else
        {
            _13663 = _13655;
        }
        if (_13663)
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
    float3 _13718;
    if (wSum > 0.00999999977648258209228515625f)
    {
        _13718 = acc / wSum.xxx;
    }
    else
    {
        _13718 = 0.0f.xxx;
    }
    return _13718;
}

bool pavedGround(float2 here)
{
    float2 at = here + ambient_frame.w.xx;
    int2 param = int2(floor(at));
    int param_1 = 2;
    int param_2 = 0;
    int floorBits = maskCatAt(param, param_1, param_2);
    bool _6139 = (floorBits & 176) == 16;
    bool _6149;
    if (_6139)
    {
        int param_3 = floorBits & 7;
        float2 param_4 = frac(at);
        _6149 = inCellPart(param_3, param_4);
    }
    else
    {
        _6149 = _6139;
    }
    return _6149;
}

float2 windowSource(float3 glass, int room, int row)
{
    float2 power = 0.0f.xx;
    float2 _5723;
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
        bool _5672 = _distance >= 7.0f;
        bool _5686;
        if (!_5672)
        {
            int2 param_4 = cell;
            int param_5 = row;
            float2 param_6 = frac(at);
            _5686 = effectiveRoomAt(param_4, param_5, param_6) != room;
        }
        else
        {
            _5686 = _5672;
        }
        if (_5686)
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
            _5723 = float2(0.0f, hit);
        }
        else
        {
            _5723 = float2(hit, 0.0f);
        }
        power += _5723;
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
    uint _6008_dummy_parameter;
    float2 invSize = 1.0f.xx / float2(int2(spvTextureSize(heightMap, uint(0), _6008_dummy_parameter)));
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
    float2 _6268;
    float2 _6274;
    int room;
    float2 _6341;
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
            bool _6216 = edges == 0;
            bool _6222;
            if (_6216)
            {
                _6222 = (code & 1) == 0;
            }
            else
            {
                _6222 = _6216;
            }
            if (_6222)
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
                        _6268 = float2(-1.0f, 1.0f);
                    }
                    else
                    {
                        if (part == 2)
                        {
                            _6274 = float2(1.0f, -1.0f);
                        }
                        else
                        {
                            bool2 _6280 = (part == 3).xx;
                            _6274 = float2(_6280.x ? 1.0f.xx.x : (-1.0f).xx.x, _6280.y ? 1.0f.xx.y : (-1.0f).xx.y);
                        }
                        _6268 = _6274;
                    }
                    normal = _6268 * 0.707107007503509521484375f;
                    room = code >> 1;
                }
                else
                {
                    if ((edges & ((axis == 0) ? 64 : 128)) == 0)
                    {
                        continue;
                    }
                    bool2 _6301 = (axis == 0).xx;
                    float2 stepDir = float2(_6301.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _6301.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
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
                        _6341 = stepDir;
                    }
                    else
                    {
                        _6341 = -stepDir;
                    }
                    normal = _6341;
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
                bool _6492 = weight <= best.x;
                bool _6498;
                if (_6492)
                {
                    _6498 = mirror <= reflection;
                }
                else
                {
                    _6498 = _6492;
                }
                if (_6498)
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
    bool _1186 = u.x < 0.2199999988079071044921875f;
    bool _1193;
    if (_1186)
    {
        _1193 = (here & 64) != 0;
    }
    else
    {
        _1193 = _1186;
    }
    if (_1193)
    {
        return true;
    }
    bool _1200 = u.y < 0.2199999988079071044921875f;
    bool _1207;
    if (_1200)
    {
        _1207 = (here & 128) != 0;
    }
    else
    {
        _1207 = _1200;
    }
    if (_1207)
    {
        return true;
    }
    bool _1214 = u.x > 0.7799999713897705078125f;
    bool _1233;
    if (_1214)
    {
        int2 param_6 = at + int2(1, 0);
        int param_7 = 4;
        int param_8 = row;
        int2 param_9 = size;
        int param_10 = bandH;
        int param_11 = stories;
        _1233 = (maskCatFast(param_6, param_7, param_8, param_9, param_10, param_11) & 64) != 0;
    }
    else
    {
        _1233 = _1214;
    }
    if (_1233)
    {
        return true;
    }
    bool _1239 = u.y > 0.7799999713897705078125f;
    bool _1258;
    if (_1239)
    {
        int2 param_12 = at + int2(0, 1);
        int param_13 = 4;
        int param_14 = row;
        int2 param_15 = size;
        int param_16 = bandH;
        int param_17 = stories;
        _1258 = (maskCatFast(param_12, param_13, param_14, param_15, param_16, param_17) & 128) != 0;
    }
    else
    {
        _1258 = _1239;
    }
    if (_1258)
    {
        return true;
    }
    bool _1268 = abs(u.x - u.y) >= 0.2199999988079071044921875f;
    bool _1279;
    if (_1268)
    {
        _1279 = abs((u.x + u.y) - 1.0f) >= 0.2199999988079071044921875f;
    }
    else
    {
        _1279 = _1268;
    }
    if (_1279)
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
    uint _5849_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _5849_dummy_parameter));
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
    bool _5901 = room == 0;
    bool _5916;
    if (!_5901)
    {
        int2 param_14 = int2(floor(outer));
        int param_15 = row;
        float2 param_16 = frac(outer);
        _5916 = effectiveRoomAt(param_14, param_15, param_16) != 0;
    }
    else
    {
        _5916 = _5901;
    }
    if (_5916)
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
    float2 _1658;
    if (orientation == 1)
    {
        _1658 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1672;
        if (orientation == 2)
        {
            _1672 = size - _point.xy;
        }
        else
        {
            float2 _1682;
            if (orientation == 3)
            {
                _1682 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1682 = _point.xy;
            }
            _1672 = _1682;
        }
        _1658 = _1672;
    }
    float2 source = _1658;
    bool _1702 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1710;
    if (!_1702)
    {
        _1710 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1710 = _1702;
    }
    if (_1710)
    {
        return 1.0f;
    }
    uint _1718_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1718_dummy_parameter));
    bool _1725 = mapSize.y >= (mapSize.x * 2);
    bool _1731;
    if (_1725)
    {
        _1731 = mapSize.x > 1;
    }
    else
    {
        _1731 = _1725;
    }
    bool hasBand1 = _1731;
    int2 _1734;
    if (hasBand1)
    {
        _1734 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1734 = mapSize;
    }
    int2 baseSize = _1734;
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
        bool _9196 = length(pT - pixel) < (0.699999988079071044921875f * rP);
        bool _9207;
        if (!_9196)
        {
            _9207 = length(pL - pR) < (0.75f * wP);
        }
        else
        {
            _9207 = _9196;
        }
        if (_9207)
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
        bool _9233 = qML.w < 0.25f;
        bool _9244;
        if (_9233)
        {
            _9244 = abs(qML.z - p0.z) < 14.0f;
        }
        else
        {
            _9244 = _9233;
        }
        bool _9250;
        if (_9244)
        {
            _9250 = qMR.w < 0.25f;
        }
        else
        {
            _9250 = _9244;
        }
        bool _9260;
        if (_9250)
        {
            _9260 = abs(qMR.z - p0.z) < 14.0f;
        }
        else
        {
            _9260 = _9250;
        }
        bool _9266;
        if (_9260)
        {
            _9266 = qT.w < 0.25f;
        }
        else
        {
            _9266 = _9260;
        }
        bool _9277;
        if (_9266)
        {
            _9277 = abs(qT.z - p0.z) < 22.0f;
        }
        else
        {
            _9277 = _9266;
        }
        bool _9283;
        if (_9277)
        {
            _9283 = qL.w < 0.25f;
        }
        else
        {
            _9283 = _9277;
        }
        bool _9293;
        if (_9283)
        {
            _9293 = abs(qL.z - p0.z) < 22.0f;
        }
        else
        {
            _9293 = _9283;
        }
        bool _9299;
        if (_9293)
        {
            _9299 = qR.w < 0.25f;
        }
        else
        {
            _9299 = _9293;
        }
        bool _9309;
        if (_9299)
        {
            _9309 = abs(qR.z - p0.z) < 22.0f;
        }
        else
        {
            _9309 = _9299;
        }
        bool _9320;
        if (_9309)
        {
            _9320 = abs(qL.z - qR.z) < 7.5f;
        }
        else
        {
            _9320 = _9309;
        }
        if (_9320)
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
                bool _9359 = (wFacing > 0.319999992847442626953125f) && (wFacing < 0.89999997615814208984375f);
                bool _9365;
                if (_9359)
                {
                    _9365 = nW.z > 0.3499999940395355224609375f;
                }
                else
                {
                    _9365 = _9359;
                }
                bool _9373;
                if (_9365)
                {
                    _9373 = abs(nW.x) > 0.1500000059604644775390625f;
                }
                else
                {
                    _9373 = _9365;
                }
                if (_9373)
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
            bool _9514 = any(bool2(pML_1.x < 0.5f.xx.x, pML_1.y < 0.5f.xx.y));
            bool _9522;
            if (!_9514)
            {
                _9522 = any(bool2(pML_1.x > maxPx.x, pML_1.y > maxPx.y));
            }
            else
            {
                _9522 = _9514;
            }
            bool _9529;
            if (!_9522)
            {
                _9529 = any(bool2(pMR_1.x < 0.5f.xx.x, pMR_1.y < 0.5f.xx.y));
            }
            else
            {
                _9529 = _9522;
            }
            bool _9537;
            if (!_9529)
            {
                _9537 = any(bool2(pMR_1.x > maxPx.x, pMR_1.y > maxPx.y));
            }
            else
            {
                _9537 = _9529;
            }
            bool _9544;
            if (!_9537)
            {
                _9544 = any(bool2(pT_1.x < 0.5f.xx.x, pT_1.y < 0.5f.xx.y));
            }
            else
            {
                _9544 = _9537;
            }
            bool _9552;
            if (!_9544)
            {
                _9552 = any(bool2(pT_1.x > maxPx.x, pT_1.y > maxPx.y));
            }
            else
            {
                _9552 = _9544;
            }
            bool _9559;
            if (!_9552)
            {
                _9559 = any(bool2(pL_1.x < 0.5f.xx.x, pL_1.y < 0.5f.xx.y));
            }
            else
            {
                _9559 = _9552;
            }
            bool _9567;
            if (!_9559)
            {
                _9567 = any(bool2(pL_1.x > maxPx.x, pL_1.y > maxPx.y));
            }
            else
            {
                _9567 = _9559;
            }
            bool _9574;
            if (!_9567)
            {
                _9574 = any(bool2(pR_1.x < 0.5f.xx.x, pR_1.y < 0.5f.xx.y));
            }
            else
            {
                _9574 = _9567;
            }
            bool _9582;
            if (!_9574)
            {
                _9582 = any(bool2(pR_1.x > maxPx.x, pR_1.y > maxPx.y));
            }
            else
            {
                _9582 = _9574;
            }
            if (_9582)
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
            bool _9608 = qML_1.w < 0.25f;
            bool _9619;
            if (_9608)
            {
                _9619 = abs(qML_1.z - p0.z) < 28.0f;
            }
            else
            {
                _9619 = _9608;
            }
            bool _9625;
            if (_9619)
            {
                _9625 = qMR_1.w < 0.25f;
            }
            else
            {
                _9625 = _9619;
            }
            bool _9635;
            if (_9625)
            {
                _9635 = abs(qMR_1.z - p0.z) < 28.0f;
            }
            else
            {
                _9635 = _9625;
            }
            bool _9641;
            if (_9635)
            {
                _9641 = qT_1.w < 0.25f;
            }
            else
            {
                _9641 = _9635;
            }
            bool _9652;
            if (_9641)
            {
                _9652 = abs(qT_1.z - p0.z) < 48.0f;
            }
            else
            {
                _9652 = _9641;
            }
            bool _9658;
            if (_9652)
            {
                _9658 = qL_1.w < 0.25f;
            }
            else
            {
                _9658 = _9652;
            }
            bool _9668;
            if (_9658)
            {
                _9668 = abs(qL_1.z - p0.z) < 48.0f;
            }
            else
            {
                _9668 = _9658;
            }
            bool _9674;
            if (_9668)
            {
                _9674 = qR_1.w < 0.25f;
            }
            else
            {
                _9674 = _9668;
            }
            bool _9684;
            if (_9674)
            {
                _9684 = abs(qR_1.z - p0.z) < 48.0f;
            }
            else
            {
                _9684 = _9674;
            }
            bool _9694;
            if (_9684)
            {
                _9694 = abs(qL_1.z - qR_1.z) < 20.0f;
            }
            else
            {
                _9694 = _9684;
            }
            if (_9694)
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
                    bool _9730 = wFacing_1 >= 0.920000016689300537109375f;
                    bool _9736;
                    if (_9730)
                    {
                        _9736 = nW_1.z > 0.3499999940395355224609375f;
                    }
                    else
                    {
                        _9736 = _9730;
                    }
                    if (_9736)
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
    float2 _1605;
    if (orientation == 1)
    {
        _1605 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _1619;
        if (orientation == 2)
        {
            _1619 = size - camera;
        }
        else
        {
            float2 _1628;
            if (orientation == 3)
            {
                _1628 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _1628 = camera;
            }
            _1619 = _1628;
        }
        _1605 = _1619;
    }
    return _1605;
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
    uint _2862_dummy_parameter;
    float2 size = float2(int2(spvTextureSize(sunShadowMap, uint(0), _2862_dummy_parameter)));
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
        bool _2934 = any(bool2(tap.x < 0.5f.xx.x, tap.y < 0.5f.xx.y));
        bool _2944;
        if (!_2934)
        {
            float2 _2941 = size - 0.5f.xx;
            _2944 = any(bool2(tap.x > _2941.x, tap.y > _2941.y));
        }
        else
        {
            _2944 = _2934;
        }
        if (_2944)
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
    float _14104;
    if (ambient_extent.w > 0.5f)
    {
        _14104 = ambient_extent.w;
    }
    else
    {
        _14104 = 1.0f;
    }
    float ambScale = _14104;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _14125 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _14136;
    if (!_14125)
    {
        _14136 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _14136 = _14125;
    }
    if (_14136)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 pixel = float2(fullPx) + 0.5f.xx;
    float2 param_2 = pixel;
    float4 centre = positionAt(param_2);
    bool _14169 = centre.w > 0.25f;
    bool _14175;
    if (_14169)
    {
        _14175 = centre.w < 0.75f;
    }
    else
    {
        _14175 = _14169;
    }
    bool _14189;
    if (_14175)
    {
        _14189 = int((builtSurfaceMap.Load(int3(int2(pixel), 0)).w * 4.0f) + 0.5f) == 2;
    }
    else
    {
        _14189 = _14175;
    }
    bool builtMeshFace = _14189;
    if (centre.w > 0.75f)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    float scale = ambient_view.z;
    uint _14203_dummy_parameter;
    float4 _14206;
    if (int2(spvTextureSize(liftMap, uint(0), _14203_dummy_parameter)).x > 1)
    {
        _14206 = liftMap.Load(int3(fullPx, 0));
    }
    else
    {
        _14206 = 0.0f.xxxx;
    }
    float4 lift = _14206;
    bool onSnow = lift.z > 0.5f;
    float _14222;
    if (builtMeshFace)
    {
        _14222 = groundMap.Load(int3(fullPx, 0)).x - (0.0030000000260770320892333984375f * ambient_view.w);
    }
    else
    {
        float _14236;
        if (onSnow)
        {
            _14236 = depthMap.Load(int3(fullPx, 0)).x;
        }
        else
        {
            int2 param_3 = fullPx;
            float param_4 = depthMap.Load(int3(fullPx, 0)).x;
            float param_5 = scale;
            int2 param_6 = limitPx;
            _14236 = closeSpritePinholesDepth(param_3, param_4, param_5, param_6);
        }
        _14222 = _14236;
    }
    float closedCentreDepth = _14222;
    if (closedCentreDepth < 1.0f)
    {
        centre.z = ((0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f) * 27.7128124237060546875f;
        centre.w = 0.0f;
    }
    float3 p = centre.xyz;
    float3 pSmooth = p;
    bool hasVertGrad = true;
    bool isSprite = centre.w < 0.25f;
    float _14282;
    if (isSprite)
    {
        _14282 = clamp(2.599999904632568359375f * scale, max(2.599999904632568359375f, ambScale * 1.35000002384185791015625f), max(5.5f, 2.599999904632568359375f * scale));
    }
    else
    {
        _14282 = clamp(1.75f * scale, max(1.75f, ambScale), max(4.0f, 1.75f * scale));
    }
    float _step = _14282;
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
    bool _14356 = leftP.w < 0.75f;
    bool _14364;
    if (_14356)
    {
        _14364 = (leftP.w < 0.25f) == isSprite;
    }
    else
    {
        _14364 = _14356;
    }
    bool _14375;
    if (_14364)
    {
        _14375 = abs(p.z - left.z) < maxCont;
    }
    else
    {
        _14375 = _14364;
    }
    bool lOk = _14375;
    bool _14379 = rightP.w < 0.75f;
    bool _14387;
    if (_14379)
    {
        _14387 = (rightP.w < 0.25f) == isSprite;
    }
    else
    {
        _14387 = _14379;
    }
    bool _14398;
    if (_14387)
    {
        _14398 = abs(right.z - p.z) < maxCont;
    }
    else
    {
        _14398 = _14387;
    }
    bool rOk = _14398;
    bool _14402 = upP.w < 0.75f;
    bool _14410;
    if (_14402)
    {
        _14410 = (upP.w < 0.25f) == isSprite;
    }
    else
    {
        _14410 = _14402;
    }
    bool _14421;
    if (_14410)
    {
        _14421 = abs(p.z - up.z) < maxCont;
    }
    else
    {
        _14421 = _14410;
    }
    bool uOk = _14421;
    bool _14425 = downP.w < 0.75f;
    bool _14433;
    if (_14425)
    {
        _14433 = (downP.w < 0.25f) == isSprite;
    }
    else
    {
        _14433 = _14425;
    }
    bool _14444;
    if (_14433)
    {
        _14444 = abs(down.z - p.z) < maxCont;
    }
    else
    {
        _14444 = _14433;
    }
    bool dOk = _14444;
    float creaseTol = max(2.2000000476837158203125f, (0.550000011920928955078125f * _step) / max(scale, 0.25f));
    float dLx = p.z - left.z;
    float dRx = right.z - p.z;
    float dUy = p.z - up.z;
    float dDy = down.z - p.z;
    bool _14480 = lOk && rOk;
    bool _14489;
    if (_14480)
    {
        _14489 = abs(dRx - dLx) < creaseTol;
    }
    else
    {
        _14489 = _14480;
    }
    bool _14496;
    if (_14489)
    {
        _14496 = (dRx * dLx) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _14496 = _14489;
    }
    bool xSmooth = _14496;
    bool _14500 = uOk && dOk;
    bool _14509;
    if (_14500)
    {
        _14509 = abs(dDy - dUy) < creaseTol;
    }
    else
    {
        _14509 = _14500;
    }
    bool _14516;
    if (_14509)
    {
        _14516 = (dDy * dUy) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _14516 = _14509;
    }
    bool ySmooth = _14516;
    float dxSpan = _step;
    float dySpan = _step;
    float3 _14523;
    if (xSmooth)
    {
        _14523 = (right - left) * 0.5f;
    }
    else
    {
        float3 _14532;
        if (lOk)
        {
            _14532 = p - left;
        }
        else
        {
            float3 _14540;
            if (rOk)
            {
                _14540 = right - p;
            }
            else
            {
                _14540 = float3(_step / max(scale, 0.25f), 0.0f, 0.0f);
            }
            _14532 = _14540;
        }
        _14523 = _14532;
    }
    float3 dx = _14523;
    float3 _14557;
    if (ySmooth)
    {
        _14557 = (down - up) * 0.5f;
    }
    else
    {
        float3 _14566;
        if (uOk)
        {
            _14566 = p - up;
        }
        else
        {
            float3 _14574;
            if (dOk)
            {
                _14574 = down - p;
            }
            else
            {
                _14574 = float3(0.0f, _step / max(scale, 0.25f), 0.0f);
            }
            _14566 = _14574;
        }
        _14557 = _14566;
    }
    float3 dy = _14557;
    float fineStep = max(1.0f, ambScale);
    bool _14596 = (!lOk) && (!rOk);
    bool _14603;
    if (_14596)
    {
        _14603 = _step > (fineStep + 0.5f);
    }
    else
    {
        _14603 = _14596;
    }
    if (_14603)
    {
        float fineMaxCont = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_11 = pixel - float2(fineStep, 0.0f);
        float4 lfP = positionAt(param_11);
        float2 param_12 = pixel + float2(fineStep, 0.0f);
        float4 rfP = positionAt(param_12);
        bool _14631 = lfP.w < 0.75f;
        bool _14639;
        if (_14631)
        {
            _14639 = (lfP.w < 0.25f) == isSprite;
        }
        else
        {
            _14639 = _14631;
        }
        bool _14650;
        if (_14639)
        {
            _14650 = abs(p.z - lfP.z) < fineMaxCont;
        }
        else
        {
            _14650 = _14639;
        }
        bool lfOk = _14650;
        bool _14654 = rfP.w < 0.75f;
        bool _14662;
        if (_14654)
        {
            _14662 = (rfP.w < 0.25f) == isSprite;
        }
        else
        {
            _14662 = _14654;
        }
        bool _14673;
        if (_14662)
        {
            _14673 = abs(rfP.z - p.z) < fineMaxCont;
        }
        else
        {
            _14673 = _14662;
        }
        bool rfOk = _14673;
        if (lfOk || rfOk)
        {
            dxSpan = fineStep;
            float3 _14683;
            if (lfOk && rfOk)
            {
                _14683 = (rfP.xyz - lfP.xyz) * 0.5f;
            }
            else
            {
                float3 _14694;
                if (lfOk)
                {
                    _14694 = p - lfP.xyz;
                }
                else
                {
                    _14694 = rfP.xyz - p;
                }
                _14683 = _14694;
            }
            dx = _14683;
        }
    }
    hasVertGrad = uOk || dOk;
    bool _14715 = (!uOk) && (!dOk);
    bool _14722;
    if (_14715)
    {
        _14722 = _step > (fineStep + 0.5f);
    }
    else
    {
        _14722 = _14715;
    }
    if (_14722)
    {
        float fineMaxCont_1 = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_13 = pixel - float2(0.0f, fineStep);
        float4 ufP = positionAt(param_13);
        float2 param_14 = pixel + float2(0.0f, fineStep);
        float4 dfP = positionAt(param_14);
        bool _14749 = ufP.w < 0.75f;
        bool _14757;
        if (_14749)
        {
            _14757 = (ufP.w < 0.25f) == isSprite;
        }
        else
        {
            _14757 = _14749;
        }
        bool _14768;
        if (_14757)
        {
            _14768 = abs(p.z - ufP.z) < fineMaxCont_1;
        }
        else
        {
            _14768 = _14757;
        }
        bool ufOk = _14768;
        bool _14772 = dfP.w < 0.75f;
        bool _14780;
        if (_14772)
        {
            _14780 = (dfP.w < 0.25f) == isSprite;
        }
        else
        {
            _14780 = _14772;
        }
        bool _14791;
        if (_14780)
        {
            _14791 = abs(dfP.z - p.z) < fineMaxCont_1;
        }
        else
        {
            _14791 = _14780;
        }
        bool dfOk = _14791;
        hasVertGrad = ufOk || dfOk;
        if (hasVertGrad)
        {
            dySpan = fineStep;
            float3 _14802;
            if (ufOk && dfOk)
            {
                _14802 = (dfP.xyz - ufP.xyz) * 0.5f;
            }
            else
            {
                float3 _14813;
                if (ufOk)
                {
                    _14813 = p - ufP.xyz;
                }
                else
                {
                    _14813 = dfP.xyz - p;
                }
                _14802 = _14813;
            }
            dy = _14802;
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
        bool _14888;
        if (lOk)
        {
            _14888 = l2P.w < 0.25f;
        }
        else
        {
            _14888 = lOk;
        }
        bool _14899;
        if (_14888)
        {
            _14899 = abs(left.z - l2.z) < maxCont;
        }
        else
        {
            _14899 = _14888;
        }
        bool _14910;
        if (_14899)
        {
            _14910 = abs(p.z - l2.z) < maxCont2;
        }
        else
        {
            _14910 = _14899;
        }
        bool _14927;
        if (_14910)
        {
            _14927 = abs((p.z - left.z) - (left.z - l2.z)) < creaseTol;
        }
        else
        {
            _14927 = _14910;
        }
        bool l2Ok = _14927;
        bool _14935;
        if (rOk)
        {
            _14935 = r2P.w < 0.25f;
        }
        else
        {
            _14935 = rOk;
        }
        bool _14946;
        if (_14935)
        {
            _14946 = abs(r2.z - right.z) < maxCont;
        }
        else
        {
            _14946 = _14935;
        }
        bool _14957;
        if (_14946)
        {
            _14957 = abs(r2.z - p.z) < maxCont2;
        }
        else
        {
            _14957 = _14946;
        }
        bool _14974;
        if (_14957)
        {
            _14974 = abs((r2.z - right.z) - (right.z - p.z)) < creaseTol;
        }
        else
        {
            _14974 = _14957;
        }
        bool r2Ok = _14974;
        bool _14982;
        if (uOk)
        {
            _14982 = u2P.w < 0.25f;
        }
        else
        {
            _14982 = uOk;
        }
        bool _14993;
        if (_14982)
        {
            _14993 = abs(up.z - u2.z) < maxCont;
        }
        else
        {
            _14993 = _14982;
        }
        bool _15004;
        if (_14993)
        {
            _15004 = abs(p.z - u2.z) < maxCont2;
        }
        else
        {
            _15004 = _14993;
        }
        bool _15021;
        if (_15004)
        {
            _15021 = abs((p.z - up.z) - (up.z - u2.z)) < creaseTol;
        }
        else
        {
            _15021 = _15004;
        }
        bool u2Ok = _15021;
        bool _15029;
        if (dOk)
        {
            _15029 = d2P.w < 0.25f;
        }
        else
        {
            _15029 = dOk;
        }
        bool _15040;
        if (_15029)
        {
            _15040 = abs(d2.z - down.z) < maxCont;
        }
        else
        {
            _15040 = _15029;
        }
        bool _15051;
        if (_15040)
        {
            _15051 = abs(d2.z - p.z) < maxCont2;
        }
        else
        {
            _15051 = _15040;
        }
        bool _15068;
        if (_15051)
        {
            _15068 = abs((d2.z - down.z) - (down.z - p.z)) < creaseTol;
        }
        else
        {
            _15068 = _15051;
        }
        bool d2Ok = _15068;
        if ((xSmooth && l2Ok) && r2Ok)
        {
            dx = (r2 - l2) * 0.25f;
        }
        else
        {
            if (((!xSmooth) && lOk) && rOk)
            {
                float _15091;
                if (l2Ok)
                {
                    _15091 = abs((p.z - left.z) - (left.z - l2.z));
                }
                else
                {
                    _15091 = 10000.0f;
                }
                float errL = _15091;
                float _15111;
                if (r2Ok)
                {
                    _15111 = abs((r2.z - right.z) - (right.z - p.z));
                }
                else
                {
                    _15111 = 10000.0f;
                }
                float errR = _15111;
                float3 _15131;
                if (errR < errL)
                {
                    float3 _15135;
                    if (r2Ok)
                    {
                        _15135 = (r2 - p) * 0.5f;
                    }
                    else
                    {
                        _15135 = right - p;
                    }
                    _15131 = _15135;
                }
                else
                {
                    float3 _15149;
                    if (l2Ok)
                    {
                        _15149 = (p - l2) * 0.5f;
                    }
                    else
                    {
                        _15149 = p - left;
                    }
                    _15131 = _15149;
                }
                dx = _15131;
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
                float _15184;
                if (u2Ok)
                {
                    _15184 = abs((p.z - up.z) - (up.z - u2.z));
                }
                else
                {
                    _15184 = 10000.0f;
                }
                float errU = _15184;
                float _15203;
                if (d2Ok)
                {
                    _15203 = abs((d2.z - down.z) - (down.z - p.z));
                }
                else
                {
                    _15203 = 10000.0f;
                }
                float errD = _15203;
                float3 _15223;
                if (errD < errU)
                {
                    float3 _15227;
                    if (d2Ok)
                    {
                        _15227 = (d2 - p) * 0.5f;
                    }
                    else
                    {
                        _15227 = down - p;
                    }
                    _15223 = _15227;
                }
                else
                {
                    float3 _15241;
                    if (u2Ok)
                    {
                        _15241 = (p - u2) * 0.5f;
                    }
                    else
                    {
                        _15241 = p - up;
                    }
                    _15223 = _15241;
                }
                dy = _15223;
            }
        }
        float zSum = p.z * 2.0f;
        float zW = 2.0f;
        bool _15266;
        if (lOk)
        {
            _15266 = xSmooth || (!rOk);
        }
        else
        {
            _15266 = lOk;
        }
        bool _15276;
        if (_15266)
        {
            _15276 = abs(left.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _15276 = _15266;
        }
        if (_15276)
        {
            zSum += left.z;
            zW += 1.0f;
        }
        bool _15292;
        if (rOk)
        {
            _15292 = xSmooth || (!lOk);
        }
        else
        {
            _15292 = rOk;
        }
        bool _15302;
        if (_15292)
        {
            _15302 = abs(right.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _15302 = _15292;
        }
        if (_15302)
        {
            zSum += right.z;
            zW += 1.0f;
        }
        bool _15318;
        if (uOk)
        {
            _15318 = ySmooth || (!dOk);
        }
        else
        {
            _15318 = uOk;
        }
        bool _15328;
        if (_15318)
        {
            _15328 = abs(up.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _15328 = _15318;
        }
        if (_15328)
        {
            zSum += up.z;
            zW += 1.0f;
        }
        bool _15344;
        if (dOk)
        {
            _15344 = ySmooth || (!uOk);
        }
        else
        {
            _15344 = dOk;
        }
        bool _15354;
        if (_15344)
        {
            _15354 = abs(down.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _15354 = _15344;
        }
        if (_15354)
        {
            zSum += down.z;
            zW += 1.0f;
        }
        bool _15365 = xSmooth && l2Ok;
        bool _15376;
        if (_15365)
        {
            _15376 = abs(l2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _15376 = _15365;
        }
        if (_15376)
        {
            zSum += (l2.z * 0.5f);
            zW += 0.5f;
        }
        bool _15388 = xSmooth && r2Ok;
        bool _15398;
        if (_15388)
        {
            _15398 = abs(r2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _15398 = _15388;
        }
        if (_15398)
        {
            zSum += (r2.z * 0.5f);
            zW += 0.5f;
        }
        bool _15410 = ySmooth && u2Ok;
        bool _15420;
        if (_15410)
        {
            _15420 = abs(u2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _15420 = _15410;
        }
        if (_15420)
        {
            zSum += (u2.z * 0.5f);
            zW += 0.5f;
        }
        bool _15432 = ySmooth && d2Ok;
        bool _15442;
        if (_15432)
        {
            _15442 = abs(d2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _15442 = _15432;
        }
        if (_15442)
        {
            zSum += (d2.z * 0.5f);
            zW += 0.5f;
        }
        pSmooth.z = zSum / zW;
    }
    float3 rawCross = cross(dy, dx);
    float rawLen = length(rawCross);
    float3 _15466;
    if (rawLen > 9.9999997473787516355514526367188e-06f)
    {
        _15466 = rawCross / rawLen.xxx;
    }
    else
    {
        _15466 = float3(0.0f, 0.0f, 1.0f);
    }
    float3 n = _15466;
    if (n.z < 0.0f)
    {
        n = -n;
    }
    float3 nSurf = n;
    float gradJump = max(abs(dx.z) / max(dxSpan / scale, 0.5f), abs(dy.z) / max(dySpan / scale, 0.5f));
    float3 _15506;
    if (centre.w > 0.25f)
    {
        _15506 = n;
    }
    else
    {
        _15506 = normalize(lerp(n, float3(0.0f, 0.0f, 1.0f), 0.25f.xxx));
    }
    float3 normal = _15506;
    uint _15519_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _15519_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    int _15526;
    if (hasVoxels)
    {
        int2 param_19 = vSize;
        _15526 = voxelAoRows(param_19);
    }
    else
    {
        _15526 = 1;
    }
    int vAoRows = _15526;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _15553 = hasVoxels && (vAoSize > 0);
    bool _15562;
    if (_15553)
    {
        _15562 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _15562 = _15553;
    }
    bool hasColBounds = _15562;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    bool _15583 = centre.w < 0.25f;
    bool _15592;
    if (_15583)
    {
        uint _15589_dummy_parameter;
        _15592 = int2(spvTextureSize(simMaskMap, uint(0), _15589_dummy_parameter)).x > 1;
    }
    else
    {
        _15592 = _15583;
    }
    float _15593;
    if (_15592)
    {
        _15593 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x;
    }
    else
    {
        _15593 = 0.0f;
    }
    float simMaskVal = _15593;
    float onAvatarMask = smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, simMaskVal);
    float occlusion = 1.0f;
    float3 bentNormal = normal;
    bool hasObjectGTAO = false;
    bool worldSpaceAO = true;
    float _15618;
    if (centre.w < 0.25f)
    {
        _15618 = (0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f;
    }
    else
    {
        _15618 = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
    }
    float key = _15618;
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
        bool _15660 = ambient_sunLot.w > 0.0f;
        bool _15668;
        if (_15660)
        {
            uint _15665_dummy_parameter;
            _15668 = int2(spvTextureSize(overheadMap, uint(0), _15665_dummy_parameter)).x > 1;
        }
        else
        {
            _15668 = _15660;
        }
        if (_15668)
        {
            float2 param_24 = pixel;
            float gAtHere = groundAt(param_24);
            float _15678;
            if (gAtHere > (-10000.0f))
            {
                float2 param_25 = p.xy;
                float param_26 = gAtHere / 27.7128124237060546875f;
                bool param_27 = true;
                float2 param_28 = ambient_frame.xy;
                _15678 = lotPoint(param_25, param_26, param_27, param_28).z;
            }
            else
            {
                float2 param_29 = here.xy;
                float param_30 = ambient_contact.w;
                _15678 = terrainBaseClamped(param_29, param_30);
            }
            float fallbackBaseZ = _15678;
            float2 param_31 = here.xy;
            float param_32 = fallbackBaseZ;
            float groundBaseZ = terrainBaseAt(param_31, param_32);
            riseHere = max(0.0f, here.z - groundBaseZ) * 40.0f;
        }
        else
        {
            float2 param_33 = pixel;
            bool _15720 = groundAt(param_33) < (-10000.0f);
            bool _15729;
            if (!_15720)
            {
                float2 param_34 = pixel + float2(0.0f, 4.0f);
                _15729 = groundAt(param_34) < (-10000.0f);
            }
            else
            {
                _15729 = _15720;
            }
            float _15730;
            if (_15729)
            {
                _15730 = max(20.0f, (here.z - ambient_contact.w) * 40.0f);
            }
            else
            {
                float2 param_35 = pixel;
                float param_36 = p.z;
                _15730 = riseAt(param_35, param_36);
            }
            riseHere = _15730;
        }
    }
    float _15758;
    if ((centre.w > 0.25f) || (riseHere >= 6.0f))
    {
        _15758 = 1.0f;
    }
    else
    {
        float2 param_37 = pixel;
        float param_38 = here.z;
        float param_39 = scale;
        _15758 = spriteFlatness(param_37, param_38, param_39);
    }
    float onGround = (1.0f - smoothstep(2.0f, 6.0f, riseHere)) * _15758;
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
    float _15823;
    if (candUpperRow < storiesCount)
    {
        int2 param_44 = hereCell;
        int param_45 = candUpperRow;
        float param_46 = -100.0f;
        _15823 = floorAt(param_44, param_45, param_46);
    }
    else
    {
        _15823 = -100.0f;
    }
    float floor2Z = _15823;
    float _15839;
    if (floor2Z > (-50.0f))
    {
        _15839 = (1.0f - smoothstep(0.07999999821186065673828125f, 0.2199999988079071044921875f, abs(here.z - floor2Z))) * smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _15839 = 0.0f;
    }
    float onLevel2Floor = _15839;
    float _15858;
    if (floor2Z > (-50.0f))
    {
        _15858 = floor2Z;
    }
    else
    {
        float _15866;
        if (candUpperRow < storiesCount)
        {
            _15866 = hereBase0 + (float(candUpperRow) * 2.9500000476837158203125f);
        }
        else
        {
            _15866 = -100.0f;
        }
        _15858 = _15866;
    }
    float seamZ = _15858;
    float rimKeyShift = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f))) * 0.100000001490116119384765625f;
    float4 built = builtSurfaceMap.Load(int3(int2(pixel), 0));
    int _15895;
    if ((centre.w < 0.25f) && (!onSnow))
    {
        _15895 = int((built.w * 4.0f) + 0.5f);
    }
    else
    {
        _15895 = 0;
    }
    int builtKind = _15895;
    bool _15907 = builtKind == 1;
    bool _15916;
    if (_15907)
    {
        int2 param_47 = hereCell;
        int param_48 = 1;
        int param_49 = 0;
        _15916 = maskCatAt(param_47, param_48, param_49) != 0;
    }
    else
    {
        _15916 = _15907;
    }
    bool _15925;
    if (_15916)
    {
        _15925 = abs(here.z - hereBase0) < 0.1500000059604644775390625f;
    }
    else
    {
        _15925 = _15916;
    }
    float _15926;
    if (_15925)
    {
        _15926 = smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _15926 = 0.0f;
    }
    float onRaisedFloor = _15926;
    onGround = max(onGround, onRaisedFloor);
    float slabRim = 0.0f;
    float slabDz = 0.0f;
    bool _15946 = ((builtKind == 0) || (builtKind == 1)) && (!onSnow);
    bool _15952;
    if (_15946)
    {
        _15952 = centre.w < 0.25f;
    }
    else
    {
        _15952 = _15946;
    }
    bool _15955 = _15952 && (seamZ > (-50.0f));
    bool _15963;
    if (_15955)
    {
        _15963 = here.z >= (seamZ - 0.0599999986588954925537109375f);
    }
    else
    {
        _15963 = _15955;
    }
    bool _15971;
    if (_15963)
    {
        _15971 = here.z <= (seamZ + 0.23999999463558197021484375f);
    }
    else
    {
        _15971 = _15963;
    }
    if (_15971)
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
            float _16058 = matchArchWall(param_55, param_56, param_57, param_58, param_59, param_60);
            float3 tmpPos = param_59;
            float2 tmpN = param_60;
            float rimWall = _16058;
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
    uint _16078_dummy_parameter;
    bool _16085 = ((int2(spvTextureSize(simMaskMap, uint(0), _16078_dummy_parameter)).x <= 1) && (onDynamicSim < 0.9900000095367431640625f)) && hasVoxels;
    bool _16091;
    if (_16085)
    {
        _16091 = ambient_shadowView.w > 0.5f;
    }
    else
    {
        _16091 = _16085;
    }
    bool _16097;
    if (_16091)
    {
        _16097 = centre.w < 0.25f;
    }
    else
    {
        _16097 = _16091;
    }
    if (_16097)
    {
        float2 wpSelf = ambient_shadowView.xy + (p.xy * ambient_shadowView.z);
        bool _16114 = wpSelf.x >= ambient_dynShadowBounds.x;
        bool _16122;
        if (_16114)
        {
            _16122 = wpSelf.y >= ambient_dynShadowBounds.y;
        }
        else
        {
            _16122 = _16114;
        }
        bool _16130;
        if (_16122)
        {
            _16130 = wpSelf.x <= ambient_dynShadowBounds.z;
        }
        else
        {
            _16130 = _16122;
        }
        bool _16138;
        if (_16130)
        {
            _16138 = wpSelf.y <= ambient_dynShadowBounds.w;
        }
        else
        {
            _16138 = _16130;
        }
        if (_16138)
        {
            uint _16144_dummy_parameter;
            float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _16144_dummy_parameter)));
            bool _16148 = all(bool2(wpSelf.x >= 0.0f.xx.x, wpSelf.y >= 0.0f.xx.y));
            bool _16155;
            if (_16148)
            {
                _16155 = all(bool2(wpSelf.x < wSize.x, wpSelf.y < wSize.y));
            }
            else
            {
                _16155 = _16148;
            }
            if (_16155)
            {
                float wSelf = worldDepthMap.Load(int3(clamp(int2(floor(wpSelf)), int2(0, 0), int2(wSize) - int2(1, 1)), 0)).x;
                bool _16172 = wSelf < 0.99989998340606689453125f;
                bool _16182;
                if (_16172)
                {
                    _16182 = abs(((0.62000000476837158203125f - wSelf) / 0.0030000000260770320892333984375f) - key) < 0.07999999821186065673828125f;
                }
                else
                {
                    _16182 = _16172;
                }
                if (_16182)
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
        bool _16217 = builtKind == 0;
        bool _16226;
        if (!_16217)
        {
            _16226 = (builtKind == 1) && (slabRim > 0.5f);
        }
        else
        {
            _16226 = _16217;
        }
        bool _16231 = (_16226 && worldSpaceAO) && (!onSnow);
        bool _16237;
        if (_16231)
        {
            _16237 = centre.w < 0.25f;
        }
        else
        {
            _16237 = _16231;
        }
        if (((_16237 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f))
        {
            float _16254;
            if (hasVertGrad && (slabRim < 0.5f))
            {
                _16254 = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
            }
            else
            {
                _16254 = 0.0f;
            }
            float upCheck = _16254;
            float wallStoryRel = max(0.0f, (here.z - hereBase0) - (floor(max(0.0f, (here.z - hereBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f) * 2.9500000476837158203125f));
            float midWallBand = smoothstep(0.4600000083446502685546875f, 0.60000002384185791015625f, wallStoryRel) * (1.0f - smoothstep(2.6700000762939453125f, 2.809999942779541015625f, wallStoryRel));
            float upLo = lerp(0.2800000011920928955078125f, 0.560000002384185791015625f, midWallBand);
            float upHi = lerp(0.439999997615814208984375f, 0.7200000286102294921875f, midWallBand);
            if (upCheck < upHi)
            {
                float wallKey = key - (slabRim * rimKeyShift);
                float _16319;
                if (slabRim > 0.5f)
                {
                    _16319 = 0.0f;
                }
                else
                {
                    _16319 = nSurf.x;
                }
                float3 param_64 = here + float3(0.0f, 0.0f, slabDz);
                float2 param_65 = p.xy - float2(0.0f, 40.0f * slabDz);
                float param_66 = wallKey + (0.800000011920928955078125f * slabDz);
                float param_67 = _16319;
                float3 param_68;
                float2 param_69;
                float _16332 = matchArchWall(param_64, param_65, param_66, param_67, param_68, param_69);
                matchedWallPos = param_68;
                matchedWallN = param_69;
                archWallMatch = _16332;
                if (archWallMatch > 0.001000000047497451305389404296875f)
                {
                    if (slabRim > 0.5f)
                    {
                        matchedWallPos.z = here.z;
                    }
                    archWallMatch *= (1.0f - smoothstep(upLo, upHi, upCheck));
                    float _16356;
                    if (slabRim > 0.5f)
                    {
                        _16356 = 0.0f;
                    }
                    else
                    {
                        _16356 = smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, dot(here.xy - matchedWallPos.xy, matchedWallN));
                    }
                    float frontOfWall = _16356;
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
    bool _16404 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.5f);
    bool _16410;
    if (_16404)
    {
        _16410 = centre.w < 0.25f;
    }
    else
    {
        _16410 = _16404;
    }
    bool _16413 = _16410 && (onLevel2Floor < 0.25f);
    bool _16419;
    if (_16413)
    {
        _16419 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _16419 = _16413;
    }
    bool _16423 = _16419 && (riseHere > 108.0f);
    bool _16430;
    if (_16423)
    {
        float3 param_77 = here;
        _16430 = indoors(param_77) < 0.20000000298023223876953125f;
    }
    else
    {
        _16430 = _16423;
    }
    float _16431;
    if (_16430)
    {
        _16431 = (smoothstep(108.0f, 116.0f, riseHere) * smoothstep(0.319999992847442626953125f, 0.60000002384185791015625f, dot(normal, float3(0.0f, -0.866025388240814208984375f, 0.5f)))) * (1.0f - archWallMatch);
    }
    else
    {
        _16431 = 0.0f;
    }
    float highRoof = _16431;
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
    bool _16475 = (onFlatFloor > 0.5f) && worldSpaceAO;
    bool _16492;
    if (_16475)
    {
        bool _16480 = ambient_params.y > 0.001000000047497451305389404296875f;
        bool _16491;
        if (!_16480)
        {
            bool _16490;
            if (onSnow)
            {
                _16490 = ambient_contact.y > 0.0f;
            }
            else
            {
                _16490 = onSnow;
            }
            _16491 = _16490;
        }
        else
        {
            _16491 = _16480;
        }
        _16492 = _16491;
    }
    else
    {
        _16492 = _16475;
    }
    if (_16492)
    {
        float3 param_78 = here;
        wallFloor = floorWallAO(param_78);
        bool _16499 = !onSnow;
        bool _16505;
        if (_16499)
        {
            _16505 = ambient_params.y > 0.001000000047497451305389404296875f;
        }
        else
        {
            _16505 = _16499;
        }
        if (_16505)
        {
            occlusion *= (1.0f - ((0.4199999868869781494140625f * clamp(ambient_params.y, 0.0f, 1.0f)) * clamp(wallFloor, 0.0f, 1.35000002384185791015625f)));
        }
    }
    float simContact = 0.0f;
    float contact = 1.0f;
    if (worldSpaceAO)
    {
        bool _16533 = (((centre.w > 0.25f) || onSnow) || (onLevel2Floor > 0.5f)) || (onRaisedFloor > 0.5f);
        bool _16553;
        if (_16533)
        {
            bool _16538 = ambient_contact.y > 0.0f;
            bool _16552;
            if (!_16538)
            {
                bool _16545 = (!onSnow) && hasVoxels;
                bool _16551;
                if (_16545)
                {
                    _16551 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _16551 = _16545;
                }
                _16552 = _16551;
            }
            else
            {
                _16552 = _16538;
            }
            _16553 = _16552;
        }
        else
        {
            _16553 = _16533;
        }
        if (_16553)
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
                float _16580 = voxelGroundAO(param_80, param_81, param_82, param_83, param_84);
                voxelContact = param_84;
                float voxelHemi = _16580;
                float borderDist = min(min(here.x, lotSz.x - here.x), min(here.y, lotSz.y - here.y));
                if ((onLevel2Floor <= 0.5f) && (borderDist < 0.3499999940395355224609375f))
                {
                    float wOff = 1.0f - smoothstep(-0.0500000007450580596923828125f, 0.3499999940395355224609375f, borderDist);
                    float offContact = 0.0f;
                    float3 param_85 = here;
                    float param_86 = scale;
                    float param_87;
                    float _16618 = offLotGroundAO(param_85, param_86, param_87);
                    offContact = param_87;
                    float offHemi = _16618;
                    voxelContact = max(voxelContact, offContact * wOff);
                    voxelHemi = max(voxelHemi, offHemi * wOff);
                }
                bool _16631 = !onSnow;
                bool _16637;
                if (_16631)
                {
                    _16637 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _16637 = _16631;
                }
                if (_16637)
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
                    uint _16686_dummy_parameter;
                    int2 footSize = int2(spvTextureSize(footMap, uint(0), _16686_dummy_parameter));
                    float2 invFootSize = 1.0f.xx / float2(footSize);
                    float2 at = (here.xy + ambient_frame.w.xx) * detail;
                    float best = 0.0f;
                    float sum = 0.0f;
                    int2 base = int2(floor(at - 1.5f.xx));
                    float _16799;
                    float _16807;
                    float _16815;
                    int2 _16834;
                    int2 _16840;
                    for (int qy = 0; qy < 4; qy += 2)
                    {
                        for (int qx = 0; qx < 4; qx += 2)
                        {
                            int2 qb = base + int2(qx, qy);
                            bool _16734 = (qb.x + 1) < 0;
                            bool _16742;
                            if (!_16734)
                            {
                                _16742 = (qb.y + 1) < 0;
                            }
                            else
                            {
                                _16742 = _16734;
                            }
                            bool _16751;
                            if (!_16742)
                            {
                                _16751 = qb.x >= footSize.x;
                            }
                            else
                            {
                                _16751 = _16742;
                            }
                            bool _16760;
                            if (!_16751)
                            {
                                _16760 = qb.y >= footSize.y;
                            }
                            else
                            {
                                _16760 = _16751;
                            }
                            if (_16760)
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
                                    _16799 = g.x;
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _16807 = g.y;
                                    }
                                    else
                                    {
                                        if (k == 2)
                                        {
                                            _16815 = g.z;
                                        }
                                        else
                                        {
                                            _16815 = g.w;
                                        }
                                        _16807 = _16815;
                                    }
                                    _16799 = _16807;
                                }
                                float stored = _16799;
                                if (stored >= 1.0f)
                                {
                                    continue;
                                }
                                if (k == 0)
                                {
                                    _16834 = int2(0, 1);
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _16840 = int2(1, 1);
                                    }
                                    else
                                    {
                                        bool2 _16846 = (k == 2).xx;
                                        _16840 = int2(_16846.x ? int2(1, 0).x : int2(0, 0).x, _16846.y ? int2(1, 0).y : int2(0, 0).y);
                                    }
                                    _16834 = _16840;
                                }
                                int2 qo = _16834;
                                int2 texel = qb + qo;
                                bool _16856 = any(bool2(texel.x < int2(0, 0).x, texel.y < int2(0, 0).y));
                                bool _16864;
                                if (!_16856)
                                {
                                    _16864 = any(bool2(texel.x >= footSize.x, texel.y >= footSize.y));
                                }
                                else
                                {
                                    _16864 = _16856;
                                }
                                if (_16864)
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
                    uint _16922_dummy_parameter;
                    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _16922_dummy_parameter)));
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
        bool _16964 = onGround > 0.0f;
        bool _16970;
        if (_16964)
        {
            _16970 = ambient_contact.y > 0.0f;
        }
        else
        {
            _16970 = _16964;
        }
        if (_16970)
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
                    bool _17038 = any(bool2(samplePixel.x < 0.0f.xx.x, samplePixel.y < 0.0f.xx.y));
                    bool _17047;
                    if (!_17038)
                    {
                        _17047 = samplePixel.x >= ambient_extent.x;
                    }
                    else
                    {
                        _17047 = _17038;
                    }
                    bool _17056;
                    if (!_17047)
                    {
                        _17056 = samplePixel.y >= ambient_extent.y;
                    }
                    else
                    {
                        _17056 = _17047;
                    }
                    if (_17056)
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
    float2 _17162;
    if (length(nLot.xy) > 0.1500000059604644775390625f)
    {
        _17162 = normalize(nLot.xy);
    }
    else
    {
        _17162 = 0.0f.xx;
    }
    float2 horizN = _17162;
    float gableWall = 0.0f;
    bool _17179 = ((worldSpaceAO && (!onSnow)) && hasVertGrad) && (archWallMatch < 0.9900000095367431640625f);
    bool _17185;
    if (_17179)
    {
        _17185 = centre.w < 0.25f;
    }
    else
    {
        _17185 = _17179;
    }
    bool _17194 = ((_17185 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f);
    bool _17200;
    if (_17194)
    {
        _17200 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _17200 = _17194;
    }
    bool _17204 = _17200 && (riseHere > 102.0f);
    bool _17211;
    if (_17204)
    {
        float2 param_91 = here.xy;
        _17211 = onActiveLot(param_91);
    }
    else
    {
        _17211 = _17204;
    }
    bool _17218;
    if (_17211)
    {
        float3 param_92 = here;
        _17218 = indoors(param_92) < 0.20000000298023223876953125f;
    }
    else
    {
        _17218 = _17211;
    }
    if (_17218)
    {
        float upAbs = abs(nUp);
        bool _17225 = upAbs < 0.319999992847442626953125f;
        bool _17232;
        if (_17225)
        {
            _17232 = length(nLot.xy) > 0.5f;
        }
        else
        {
            _17232 = _17225;
        }
        if (_17232)
        {
            gableWall = (smoothstep(102.0f, 112.0f, riseHere) * (1.0f - smoothstep(0.180000007152557373046875f, 0.319999992847442626953125f, upAbs))) * (1.0f - archWallMatch);
            if (hasVoxels && (gableWall > 0.001000000047497451305389404296875f))
            {
                float3 param_93 = here;
                int2 param_94 = vSize;
                int param_95 = vHalfH;
                float param_96 = vTopMarginHalf;
                int2 param_97 = vSliceMax;
                float2 param_98 = lotSz;
                float param_99 = 0.1599999964237213134765625f;
                float gHull = dualViewHullSolid(param_93, param_94, param_95, param_96, param_97, param_98, param_99);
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
        float3 param_100 = hereSurf + float3(insideOffset, 0.0f);
        inside = indoors(param_100);
    }
    float2 param_101 = hereSurf.xy;
    float param_102 = hereSurf.z;
    float hereRelZ = hereSurf.z - terrainBaseAt(param_101, param_102);
    float vertSkyLift = 1.0f;
    bool _17422 = ((isVertical > 0.00999999977648258209228515625f) && (!onSnow)) && (onDynamicSim < 0.5f);
    bool _17428;
    if (_17422)
    {
        _17428 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17428 = _17422;
    }
    if (_17428)
    {
        float3 _17438;
        if ((centre.w < 0.25f) && (!worldSpaceAO))
        {
            float2 param_103 = p.xy;
            float param_104 = pSmooth.z / 27.7128124237060546875f;
            bool param_105 = false;
            float2 param_106 = ambient_frame.xy;
            _17438 = lotPoint(param_103, param_104, param_105, param_106);
        }
        else
        {
            _17438 = hereSurf;
        }
        float3 hereWall = _17438;
        float2 param_107 = hereWall.xy;
        float param_108 = hereWall.z;
        float wallRelZ = hereWall.z - terrainBaseAt(param_107, param_108);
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
        float _17538;
        if (worldSpaceAO)
        {
            float3 param_109 = hereWall;
            float2 param_110 = horizN;
            _17538 = wallCornerAO(param_109, param_110);
        }
        else
        {
            _17538 = 0.0f;
        }
        float cornerOcc = _17538;
        float cornerAO = 1.0f - ((0.3400000035762786865234375f * aoStr) * cornerOcc);
        float wallFloorZ = (hereWall.z - wallRelZ) + (storyIdx * 2.9500000476837158203125f);
        float _17566;
        if (hasVoxels && worldSpaceAO)
        {
            float3 param_111 = hereWall;
            float2 param_112 = horizN;
            float param_113 = wallFloorZ;
            int2 param_114 = vSize;
            int param_115 = vHalfH;
            float param_116 = vTopMarginHalf;
            int2 param_117 = vSliceMax;
            float2 param_118 = lotSz;
            _17566 = voxelWallAO(param_111, param_112, param_113, param_114, param_115, param_116, param_117, param_118) * (1.0f - (0.7200000286102294921875f * cornerOcc));
        }
        else
        {
            _17566 = 0.0f;
        }
        float staticWallOcc = _17566;
        float _17594;
        if (worldSpaceAO)
        {
            float3 param_119 = hereWall;
            float2 param_120 = horizN;
            _17594 = simWallProximityAO(param_119, param_120) * (1.0f - (0.64999997615814208984375f * cornerOcc));
        }
        else
        {
            _17594 = 0.0f;
        }
        float simWallOcc = _17594;
        float combinedWallOcc = max(staticWallOcc, simWallOcc);
        float vWallOcc = staticWallOcc + ((combinedWallOcc - staticWallOcc) * 0.5f);
        float vWallAO = 1.0f - ((0.439999997615814208984375f * aoStr) * vWallOcc);
        occlusion = lerp(occlusion, 1.0f, (0.7200000286102294921875f * isVertical) * cornerOcc);
        occlusion = max(((occlusion * baseAO) * cornerAO) * vWallAO, 0.2199999988079071044921875f);
    }
    float isObjectSprite = (((float(centre.w < 0.25f) * (1.0f - onFlatFloor)) * (1.0f - isVertical)) * (1.0f - roofCalm)) * (1.0f - onDynamicSim);
    bool _17662 = ((!onSnow) && (isObjectSprite > 0.00999999977648258209228515625f)) && worldSpaceAO;
    bool _17668;
    if (_17662)
    {
        _17668 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17668 = _17662;
    }
    if (_17668)
    {
        float aoParam = clamp(ambient_params.y, 0.0f, 1.0f);
        uint _17679_dummy_parameter;
        float _17682;
        if (int2(spvTextureSize(objectAoMap, uint(0), _17679_dummy_parameter)).x > 1)
        {
            _17682 = (1.0f - objectAoMap.Load(int3(int2(gl_FragCoord.xy), 0)).x) * isObjectSprite;
        }
        else
        {
            _17682 = 0.0f;
        }
        float creviceOcc = _17682;
        float2 fineScene = (pixel - ambient_view.xy) / max(scale, 0.25f).xx;
        float2 param_121 = fineScene;
        float param_122 = pSmooth.z / 27.7128124237060546875f;
        bool param_123 = false;
        float2 param_124 = ambient_frame.xy;
        float3 hereObj = lotPoint(param_121, param_122, param_123, param_124);
        float2 param_125 = hereObj.xy;
        float param_126 = hereObj.z;
        float hereObjRelZ = hereObj.z - terrainBaseAt(param_125, param_126);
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
            bool _17782;
            if (hasVoxels)
            {
                _17782 = all(bool2(hereObj.xy.x >= 0.0f.xx.x, hereObj.xy.y >= 0.0f.xx.y));
            }
            else
            {
                _17782 = hasVoxels;
            }
            bool _17790;
            if (_17782)
            {
                _17790 = all(bool2(hereObj.xy.x < lotSz.x, hereObj.xy.y < lotSz.y));
            }
            else
            {
                _17790 = _17782;
            }
            if (_17790)
            {
                float2 param_127 = hereObj.xy;
                int param_128 = spriteRow;
                int2 param_129 = vSize;
                float3 selfGround = sampleBakedGroundAO(param_127, param_128, param_129);
                selfBase = clamp((0.23999999463558197021484375f + (selfGround.x * 0.579999983310699462890625f)) + (selfGround.y * 0.36000001430511474609375f), 0.0f, 1.0f);
            }
            float rootFade = 1.0f - smoothstep(0.0199999995529651641845703125f, 0.2599999904632568359375f, storySpriteZ);
            worldSpriteOcc += ((0.25f * selfBase) * rootFade);
        }
        float3 param_130 = hereObj;
        int param_131 = spriteRow;
        float param_132 = storySpriteZ;
        float wallCrevice = spriteWallProximityAO(param_130, param_131, param_132) * (1.0f - smoothstep(2.599999904632568359375f, 2.9500000476837158203125f, storySpriteZ));
        worldSpriteOcc += (0.25f * wallCrevice);
        worldSpriteOcc = clamp(worldSpriteOcc, 0.0f, 0.439999997615814208984375f) * isObjectSprite;
        float combinedObjOcc = 1.0f - ((1.0f - creviceOcc) * (1.0f - (worldSpriteOcc * (1.0f - (0.449999988079071044921875f * creviceOcc)))));
        occlusion = max(occlusion * (1.0f - (aoParam * combinedObjOcc)), 0.2199999988079071044921875f);
    }
    float lit = 1.0f;
    float litColumn = 1.0f;
    float litShell = 1.0f;
    float window = 0.0f;
    bool _17865 = ambient_sunLot.w > 0.0f;
    bool _17871;
    if (_17865)
    {
        _17871 = ambient_params.z > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17871 = _17865;
    }
    bool _17879;
    if (_17871)
    {
        uint _17876_dummy_parameter;
        _17879 = int2(spvTextureSize(sunShadowMap, uint(0), _17876_dummy_parameter)).x > 1;
    }
    else
    {
        _17879 = _17871;
    }
    if (_17879)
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
    float3 _17974;
    if (centre.w > 0.25f)
    {
        _17974 = nSurf;
    }
    else
    {
        _17974 = normalize(lerp(spriteLampNormal, nSurf, onLevel2Floor.xxx));
    }
    float3 lampNormal = _17974;
    bool _17987 = lampCount > 0;
    bool _17993;
    if (_17987)
    {
        _17993 = centre.w > 0.25f;
    }
    else
    {
        _17993 = _17987;
    }
    if ((_17993 && (!builtMeshFace)) && (onGround > 0.5f))
    {
        float2 param_133 = pixel;
        float3 param_134 = lampNormal;
        lampNormal = groundLampNormal(param_133, param_134);
    }
    float fireGainEst = ambient_lamp.z * lerp(2.349999904632568359375f, 1.14999997615814208984375f, smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, ambient_lamp.z));
    bool _18017 = lampCount > 0;
    bool _18030;
    if (_18017)
    {
        bool _18022 = ambient_lamp.z > 0.001000000047497451305389404296875f;
        bool _18029;
        if (!_18022)
        {
            _18029 = ambient_extent.z > 5.5f;
        }
        else
        {
            _18029 = _18022;
        }
        _18030 = _18029;
    }
    else
    {
        _18030 = _18017;
    }
    if (_18030)
    {
        float _18124;
        float _18179;
        float _18229;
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
                _18124 = reach * (1.41999995708465576171875f + (0.07999999821186065673828125f * flicker01));
            }
            else
            {
                _18124 = reach * 1.35000002384185791015625f;
            }
            float lampReach = _18124;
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
                _18179 = clamp((dot(lampNormal, direction_1) * 0.64999997615814208984375f) + 0.3499999940395355224609375f, 0.0f, 1.0f);
            }
            else
            {
                _18179 = clamp((dot(lampNormal, direction_1) * 0.7200000286102294921875f) + 0.2800000011920928955078125f, 0.0f, 1.0f);
            }
            float facing = _18179;
            float indoorFill = (onDynamicSim * inside) * (isFire ? 0.25f : 0.550000011920928955078125f);
            facing = lerp(facing, 1.0f, max(nearBulb, indoorFill));
            float rawContrib = ((strength * flicker) * falloff) * facing;
            if (rawContrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            bool _18224 = ambient_extent.z < 0.5f;
            bool _18240;
            if (_18224)
            {
                if (isFire)
                {
                    _18229 = fireGainEst;
                }
                else
                {
                    _18229 = ambient_lamp.z;
                }
                _18240 = (rawContrib * _18229) < 0.0005000000237487256526947021484375f;
            }
            else
            {
                _18240 = _18224;
            }
            if (_18240)
            {
                continue;
            }
            float3 lampLot = 0.0f.xxx;
            float sameSide = 1.0f;
            if (sides)
            {
                float2 param_135 = lamp.xy;
                float param_136 = lamp.z;
                bool param_137 = false;
                float2 param_138 = ambient_frame.xy;
                lampLot = lotPoint(param_135, param_136, param_137, param_138);
                float3 param_139 = lampLot;
                bool _18264 = indoors(param_139) > 0.25f;
                bool _18284;
                if (_18264)
                {
                    bool _18268 = roofCalm > 0.20000000298023223876953125f;
                    bool _18283;
                    if (!_18268)
                    {
                        bool _18273 = inside < 0.25f;
                        bool _18282;
                        if (_18273)
                        {
                            _18282 = hereSurf.z > (lampLot.z + 1.0f);
                        }
                        else
                        {
                            _18282 = _18273;
                        }
                        _18283 = _18282;
                    }
                    else
                    {
                        _18283 = _18268;
                    }
                    _18284 = _18283;
                }
                else
                {
                    _18284 = _18264;
                }
                if (_18284)
                {
                    continue;
                }
                float3 param_140 = hereSurf;
                float3 param_141 = lampLot;
                float param_142 = onFlatFloor;
                sameSide = lampFloorVis(param_140, param_141, param_142);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
                float3 param_143 = hereSurf;
                float3 param_144 = lampLot;
                float param_145 = onFlatFloor;
                float2 param_146 = horizN;
                sameSide *= lampWallVis(param_143, param_144, param_145, param_146);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
            }
            bool3 _18319 = isFire.xxx;
            roomGlow += (float3(_18319.x ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).x : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).x, _18319.y ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).y : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).y, _18319.z ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).z : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).z) * ((((strength * win) * win) * sameSide) * smoothstep(0.00120000005699694156646728515625f, 0.008000000379979610443115234375f, rawContrib * sameSide)));
            float contrib = rawContrib * sameSide;
            if (contrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            falloff *= smoothstep(0.00120000005699694156646728515625f, 0.0035000001080334186553955078125f, contrib);
            maxNearBulb = max(maxNearBulb, nearBulb * clamp((strength * falloff) * sameSide, 0.0f, 1.0f));
            float3 param_147 = hereSurf;
            float3 param_148 = snowOffset;
            float3 param_149 = lampLot;
            float param_150 = onFlatFloor;
            float param_151 = isVertical;
            float param_152 = nUp;
            float2 param_153 = lerp(horizN, 0.0f.xx, onDynamicSim.xx);
            bool param_154 = isFire;
            float param_155 = onDynamicSim;
            float open = lampMarch(param_147, param_148, param_149, param_150, param_151, param_152, param_153, param_154, param_155);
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
    float _18442;
    if (ambient_tone.w >= 0.0f)
    {
        _18442 = clamp(ambient_tone.w, 0.0f, 1.0f);
    }
    else
    {
        _18442 = 0.5f + (0.449999988079071044921875f * lowSun);
    }
    float dayProgress = _18442;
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
    float3 param_160 = lampLight * ambient_lamp.z;
    float param_161 = -lift.z;
    float3 lamps = snowLampLight(param_160, param_161);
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
    float _18575;
    if (hasObjectGTAO)
    {
        _18575 = lerp(1.0f, smoothstep(-0.4199999868869781494140625f, 0.519999980926513671875f, dot(bentNormal, sunViewDir)), 0.4199999868869781494140625f * isObjectSprite);
    }
    else
    {
        _18575 = 1.0f;
    }
    float bentSunOcc = _18575;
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
    bool _18717 = !onSnow;
    bool _18726;
    if (_18717)
    {
        uint _18723_dummy_parameter;
        _18726 = int2(spvTextureSize(sceneColorMap, uint(0), _18723_dummy_parameter)).x > 1;
    }
    else
    {
        _18726 = _18717;
    }
    if (_18726)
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
    float3 _18769;
    if (((!onSnow) && hasSceneAlbedo) && (occlusion < 0.999000012874603271484375f))
    {
        float param_162 = occlusion;
        float3 param_163 = bounceAlbedo;
        _18769 = lerp(occlusion.xxx, multiBounceAO(param_162, param_163), lerp(0.63999998569488525390625f, 0.2599999904632568359375f, isObjectSprite).xxx);
    }
    else
    {
        _18769 = occlusion.xxx;
    }
    float3 mbOcc = _18769;
    bool _18795 = ((builtKind != 3) && (!onSnow)) && worldSpaceAO;
    bool _18801;
    if (_18795)
    {
        _18801 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _18801 = _18795;
    }
    float3 _18802;
    if (_18801)
    {
        float3 param_164 = hereSurf;
        float2 param_165 = horizN;
        float2 param_166 = nLot.xy;
        float param_167 = isVertical;
        float param_168 = onFlatFloor;
        float param_169 = onDynamicSim;
        int param_170 = storiesCount;
        _18802 = gatherRoomBounceGI(param_164, param_165, param_166, param_167, param_168, param_169, param_170);
    }
    else
    {
        _18802 = 0.0f.xxx;
    }
    float3 roomBounceGI = _18802;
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
    float _19008;
    if (dayProgress < 0.5f)
    {
        _19008 = smoothstep(0.550000011920928955078125f, 0.800000011920928955078125f, nightFactor) * (1.0f - smoothstep(0.85000002384185791015625f, 0.980000019073486328125f, nightFactor));
    }
    else
    {
        _19008 = smoothstep(0.2800000011920928955078125f, 0.579999983310699462890625f, nightFactor) * (1.0f - smoothstep(0.7200000286102294921875f, 0.959999978542327880859375f, nightFactor));
    }
    float twilight = _19008;
    float3 blueHour = float3(0.863165557384490966796875f, 0.99945485591888427734375f, 1.40832269191741943359375f);
    float lampShare = dot(totalLamps, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / ((ambient_lamp.w + dot(totalLamps, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f))) + 9.9999997473787516355514526367188e-05f);
    tint = lerp(tint, blueHour, ((((twilight * lerp(1.0f, 0.3499999940395355224609375f, inside)) * ambient_tone.x) * 0.699999988079071044921875f) * (1.0f - lampShare)).xxx);
    float3 moonLit = float3(0.62999999523162841796875f, 0.910000026226043701171875f, 1.7200000286102294921875f);
    float3 moonShade = float3(0.5099999904632568359375f, 0.810000002384185791015625f, 1.7799999713897705078125f);
    float3 moon = lerp(moonShade, moonLit, lit.xxx);
    tint = lerp(tint, moon, (((nightFactor * lerp(1.0f, 0.4199999868869781494140625f, inside)) * 0.87999999523162841796875f) * (1.0f - lampShare)).xxx);
    light *= tint;
    float _19088;
    if (ambient_skyExtra.x > 0.5f)
    {
        _19088 = 0.0f;
    }
    else
    {
        _19088 = ambient_weather.y * outdoor;
    }
    float rawWet = _19088;
    bool _19099 = rawWet > 0.0f;
    bool _19105;
    if (_19099)
    {
        _19105 = ambient_clouds.y > 0.5f;
    }
    else
    {
        _19105 = _19099;
    }
    bool _19111;
    if (_19105)
    {
        _19111 = centre.w > 0.25f;
    }
    else
    {
        _19111 = _19105;
    }
    bool _19114 = _19111 && (onGround > 0.5f);
    bool _19121;
    if (_19114)
    {
        float2 param_171 = here.xy;
        _19121 = pavedGround(param_171);
    }
    else
    {
        _19121 = _19114;
    }
    bool wetPaving = _19121;
    float reflectedWindow = 0.0f;
    float2 spill = 0.0f.xx;
    bool _19134 = (((builtKind < 2) && (onDynamicSim < 0.5f)) && (roofCalm < 0.5f)) && (nightFactor > 0.0500000007450580596923828125f);
    bool _19140;
    if (_19134)
    {
        _19140 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _19140 = _19134;
    }
    if (_19140 && (lampCount > 0))
    {
        if (onGround > 0.5f)
        {
            float3 param_172 = hereSurf;
            bool param_173 = wetPaving;
            float param_174;
            float2 _19155 = windowGroundLight(param_172, param_173, param_174);
            reflectedWindow = param_174;
            spill = _19155;
            float3 spillColor = lerp(float3(1.0f, 0.64999997615814208984375f, 0.300000011920928955078125f), float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f), spill.y.xxx);
            light += (spillColor * (((lerp(0.449999988079071044921875f, 1.0f, occlusion) * 0.86000001430511474609375f) * nightFactor) * spill.x));
        }
        else
        {
            if ((((ambient_clouds.y > 0.5f) && (builtKind == 0)) && (onFlatFloor < 0.5f)) && (riseHere > 8.0f))
            {
                float3 param_175 = hereSurf;
                int2 param_176 = fullPx;
                int2 param_177 = limitPx;
                float rim = windowRim(param_175, param_176, param_177);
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
    float3 param_178 = here;
    float wet = rawWet * architecturalExposure(param_178);
    float standing = 0.0f;
    if (rawWet > 0.0f)
    {
        bool _19265 = centre.w < 0.25f;
        bool _19271;
        if (_19265)
        {
            _19271 = ambient_sunLot.w > 0.0f;
        }
        else
        {
            _19271 = _19265;
        }
        bool _19283;
        if (_19271)
        {
            float2 param_179 = pixel;
            float3 param_180 = p;
            float3 param_181 = here;
            float3 param_182 = nSurf;
            _19283 = isRainRoofPixel(param_179, param_180, param_181, param_182);
        }
        else
        {
            _19283 = _19271;
        }
        bool onRoof = _19283;
        if (onRoof)
        {
            float3 param_183 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
            float roofWet = rawWet * architecturalExposure(param_183);
            float2 param_184 = here.xy;
            float2 source = lotSource(param_184);
            float2 a = mul(source, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
            float2 b = mul(source, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
            float2 param_185 = (a / 1.89999997615814208984375f.xx) + 5.30000019073486328125f.xx;
            float2 param_186 = (b / 0.85000002384185791015625f.xx) + 19.700000762939453125f.xx;
            float2 param_187 = float2((source.x * 2.599999904632568359375f) + (here.z * 0.4000000059604644775390625f), (source.y * 2.599999904632568359375f) - (here.z * 0.4000000059604644775390625f));
            float roofField = ((0.550000011920928955078125f * smoothNoise(param_185)) + (0.300000011920928955078125f * smoothNoise(param_186))) + (0.1500000059604644775390625f * smoothNoise(param_187));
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
                    float2 param_188 = here.xy;
                    float2 source_1 = lotSource(param_188);
                    float2 a_1 = mul(source_1, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
                    float2 b_1 = mul(source_1, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
                    float2 c = mul(source_1, float2x2(float2(-0.60000002384185791015625f, 0.800000011920928955078125f), float2(-0.800000011920928955078125f, -0.60000002384185791015625f)));
                    float2 param_189 = a_1 / 2.400000095367431640625f.xx;
                    float2 param_190 = (b_1 / 1.14999997615814208984375f.xx) + 13.0f.xx;
                    float2 param_191 = (c / 0.550000011920928955078125f.xx) + 29.0f.xx;
                    float field = ((0.519999980926513671875f * smoothNoise(param_189)) + (0.3300000131130218505859375f * smoothNoise(param_190))) + (0.1500000059604644775390625f * smoothNoise(param_191));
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
                        float2 param_192 = here.xy;
                        float3 param_193 = surfaceColor;
                        float param_194 = (reflectedWindow * nightFactor) * standing;
                        light += wetWindowLight(param_192, param_193, param_194);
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
            float3 param_195 = light;
            float3 param_196 = surfaceColor;
            float3 param_197 = here;
            float param_198 = max(0.0f, riseHere / 40.0f);
            float param_199 = lit;
            float param_200 = outdoor * (1.0f - lampShare);
            light = outdoorAir(param_195, param_196, param_197, param_198, param_199, param_200);
        }
        float strength_1 = shaftStrength();
        if (((((strength_1 > 0.00999999977648258209228515625f) && (inside > 0.800000011920928955078125f)) && (roofCalm < 0.100000001490116119384765625f)) && (onDynamicSim < 0.100000001490116119384765625f)) && (isVertical < 0.5f))
        {
            int2 param_201 = hereCell;
            float param_202 = here.z;
            float param_203 = ambient_contact.w;
            float param_204 = 0.100000001490116119384765625f;
            int row = storyRowAt(param_201, param_202, param_203, param_204);
            int2 param_205 = hereCell;
            int param_206 = row;
            float param_207 = hereBase0 + (float(row) * 2.9500000476837158203125f);
            float base_1 = floorAt(param_205, param_206, param_207);
            float3 param_208 = here;
            float param_209 = base_1;
            int param_210 = row;
            float beam = windowShaft(param_208, param_209, param_210) * strength_1;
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
