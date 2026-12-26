static const float _12015[5] = { 0.0625f, 0.25f, 0.375f, 0.25f, 0.0625f };
static const float _12109[3] = { -8.5f, -3.5f, 2.0f };
static const float3 _12449[8] = { float3(0.2199999988079071044921875f, -0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.23000000417232513427734375f, 0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.25f, 0.0f, 0.14000000059604644775390625f), float3(0.319999992847442626953125f, 0.0f, 0.07999999821186065673828125f), float3(0.2800000011920928955078125f, 0.0f, 0.3400000035762786865234375f), float3(0.449999988079071044921875f, 0.0f, 0.5f), float3(0.300000011920928955078125f, -0.14000000059604644775390625f, -0.2199999988079071044921875f), float3(0.300000011920928955078125f, 0.14000000059604644775390625f, -0.2199999988079071044921875f) };
static const float _12546[8] = { 1.0f, 1.0f, 0.85000002384185791015625f, 0.60000002384185791015625f, 0.7200000286102294921875f, 0.5f, 0.62000000476837158203125f, 0.62000000476837158203125f };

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
        bool _13335 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _13344;
        if (_13335)
        {
            _13344 = abs(dL2 - dR2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _13344 = _13335;
        }
        bool _13352;
        if (_13344)
        {
            _13352 = abs(dU2 - dD2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _13352 = _13344;
        }
        if (_13352)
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
    bool _13434 = bridge < 1.0f;
    bool _13442;
    if (_13434)
    {
        _13442 = (rawDepth - bridge) > 0.000349999987520277500152587890625f;
    }
    else
    {
        _13442 = _13434;
    }
    return _13442 ? bridge : rawDepth;
}

int voxelAoRows(int2 oSize)
{
    int aoSize = max(1, (oSize.x / 4));
    return max(1, (((oSize.y - oSize.x) - 256) / (512 + aoSize)));
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _493;
    if (terrain)
    {
        _493 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _493 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _493;
    float _517;
    if (terrain)
    {
        _517 = key;
    }
    else
    {
        _517 = key - (0.800000011920928955078125f * h);
    }
    float s = _517;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _864;
    if (ground < 1.0f)
    {
        _864 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _864 = -100000.0f;
    }
    return _864;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1995 = size.x <= 0.0f;
    bool _2002;
    if (!_1995)
    {
        _2002 = size.y <= 0.0f;
    }
    else
    {
        _2002 = _1995;
    }
    if (_2002)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _2015;
    if (orientation == 1)
    {
        _2015 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _2029;
        if (orientation == 2)
        {
            _2029 = size - _point;
        }
        else
        {
            float2 _2038;
            if (orientation == 3)
            {
                _2038 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _2038 = _point;
            }
            _2029 = _2038;
        }
        _2015 = _2029;
    }
    float2 source = _2015;
    uint _2057_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _2057_dummy_parameter));
    bool _2064 = mapSize.y >= (mapSize.x * 2);
    bool _2070;
    if (_2064)
    {
        _2070 = mapSize.x > 1;
    }
    else
    {
        _2070 = _2064;
    }
    int2 _2071;
    if (_2070)
    {
        _2071 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _2071 = mapSize;
    }
    int2 baseSize = _2071;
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
    float2 _1860;
    if (orientation == 1)
    {
        _1860 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1874;
        if (orientation == 2)
        {
            _1874 = size - _point;
        }
        else
        {
            float2 _1883;
            if (orientation == 3)
            {
                _1883 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1883 = _point;
            }
            _1874 = _1883;
        }
        _1860 = _1874;
    }
    float2 source = _1860;
    bool _1901 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1909;
    if (!_1901)
    {
        _1909 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1909 = _1901;
    }
    if (_1909)
    {
        return fallback;
    }
    uint _1917_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1917_dummy_parameter));
    bool _1924 = mapSize.y >= (mapSize.x * 2);
    bool _1930;
    if (_1924)
    {
        _1930 = mapSize.x > 1;
    }
    else
    {
        _1930 = _1924;
    }
    int2 _1931;
    if (_1930)
    {
        _1931 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1931 = mapSize;
    }
    int2 baseSize = _1931;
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
    float _2168;
    if (slope > 0.100000001490116119384765625f)
    {
        _2168 = max(0.0f, (z - ground) / ((slope * 4.0f) / 3.0f));
    }
    else
    {
        _2168 = 0.0f;
    }
    return _2168;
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
    float3 _881;
    if (lift.z > 0.5f)
    {
        _881 = float3(1.25f, 1.25f, 1.0f) * lift.y;
    }
    else
    {
        _881 = 0.0f.xxx;
    }
    return _881;
}

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _1023;
    if ((orient & 1) == 0)
    {
        _1023 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _1023 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _1023;
    int margin = int(ambient_frame.w + 0.5f);
    int _1043;
    if (hTiles > 0)
    {
        _1043 = hTiles + (2 * margin);
    }
    else
    {
        _1043 = size.x;
    }
    return _1043;
}

int indoorStories()
{
    uint _1061_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _1061_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _1081 = (row < 0) || (row >= stories);
    bool _1088;
    if (!_1081)
    {
        _1088 = at.x < 0;
    }
    else
    {
        _1088 = _1081;
    }
    bool _1095;
    if (!_1088)
    {
        _1095 = at.y < 0;
    }
    else
    {
        _1095 = _1088;
    }
    bool _1104;
    if (!_1095)
    {
        _1104 = at.x >= size.x;
    }
    else
    {
        _1104 = _1095;
    }
    bool _1112;
    if (!_1104)
    {
        _1112 = at.y >= bandH;
    }
    else
    {
        _1112 = _1104;
    }
    if (_1112)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _1123 = band < 0;
    bool _1134;
    if (!_1123)
    {
        _1134 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _1134 = _1123;
    }
    if (_1134)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _1289_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _1289_dummy_parameter));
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
    float _1326;
    if (code == 0)
    {
        _1326 = fallback;
    }
    else
    {
        _1326 = (ambient_contact.w + (float(row) * 2.9500000476837158203125f)) + (float(code - 1) / 8.0f);
    }
    return _1326;
}

float matchArchWall(float3 rawHere, float2 sceneXY, float rawKey, float nSurfX, out float3 outWallPos, out float2 outWallN)
{
    outWallPos = rawHere;
    outWallN = 0.0f.xx;
    uint _10022_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _10022_dummy_parameter));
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
    float _10158;
    int _10206;
    int _10213;
    int _10235;
    float _10256;
    float _10372;
    float _10393;
    float2 _10413;
    float2 _10420;
    float2 _10431;
    float2 _10447;
    float2 _10458;
    float2 _10465;
    bool _10619;
    float _10779;
    for (int cy = 0; cy <= 1; cy++)
    {
        for (int cx = 0; cx <= 1; cx++)
        {
            int2 cell = baseCell + int2(cx, cy);
            bool _10115 = cell.x < 0;
            bool _10122;
            if (!_10115)
            {
                _10122 = cell.y < 0;
            }
            else
            {
                _10122 = _10115;
            }
            bool _10131;
            if (!_10122)
            {
                _10131 = cell.x >= mSize.x;
            }
            else
            {
                _10131 = _10122;
            }
            bool _10139;
            if (!_10131)
            {
                _10139 = cell.y >= bandH;
            }
            else
            {
                _10139 = _10131;
            }
            if (_10139)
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
                _10158 = terrainBaseAt(param_11, param_12);
            }
            else
            {
                _10158 = ambient_contact.w + (float(baseCode - 1) / 8.0f);
            }
            float base0 = _10158;
            int rBase = clamp(int(floor((shifted.z - base0) / 2.9500000476837158203125f)), 0, stories - 1);
            int wBits = 0;
            for (int rOff = 0; rOff <= 2; rOff++)
            {
                if (rOff == 0)
                {
                    _10206 = rBase;
                }
                else
                {
                    if (rOff == 1)
                    {
                        _10213 = rBase - 1;
                    }
                    else
                    {
                        _10213 = rBase + 1;
                    }
                    _10206 = _10213;
                }
                int r = _10206;
                if ((r < 0) || (r >= stories))
                {
                    continue;
                }
                if (r == 0)
                {
                    _10235 = baseCode;
                }
                else
                {
                    int2 param_13 = cell;
                    int param_14 = 1;
                    int param_15 = r;
                    int2 param_16 = mSize;
                    int param_17 = bandH;
                    int param_18 = stories;
                    _10235 = maskCatFast(param_13, param_14, param_15, param_16, param_17, param_18);
                }
                int rowCode = _10235;
                if (rowCode == 0)
                {
                    _10256 = base0 + (float(r) * 2.9500000476837158203125f);
                }
                else
                {
                    _10256 = (ambient_contact.w + (float(r) * 2.9500000476837158203125f)) + (float(rowCode - 1) / 8.0f);
                }
                float floorZ = _10256;
                bool _10281 = shifted.z < (floorZ - 0.1599999964237213134765625f);
                bool _10291;
                if (!_10281)
                {
                    _10291 = shifted.z > ((floorZ + 2.9500000476837158203125f) + 0.07999999821186065673828125f);
                }
                else
                {
                    _10291 = _10281;
                }
                if (_10291)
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
                bool2 _10367 = (d <= 1).xx;
                float2 wn = float2(_10367.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _10367.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
                if (d <= 1)
                {
                    _10372 = clamp(atS.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _10372 = clamp(atS.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pS = _10372;
                if (d <= 1)
                {
                    _10393 = clamp(atR.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _10393 = clamp(atR.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pR = _10393;
                if (d == 0)
                {
                    _10413 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _10420 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10431 = cMin;
                        }
                        else
                        {
                            _10431 = float2(cMin.x, cMax.y);
                        }
                        _10420 = _10431;
                    }
                    _10413 = _10420;
                }
                float2 segA = _10413;
                if (d == 0)
                {
                    _10447 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _10458 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10465 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _10465 = cMax;
                        }
                        _10458 = _10465;
                    }
                    _10447 = _10458;
                }
                float2 segB = _10447;
                float2 clS = lerp(segA, segB, pS.xx);
                float2 clR = lerp(segA, segB, pR.xx);
                float dS = length(atS - clS);
                float dR = length(atR - clR);
                bool useR = (dot(atR - clR, wn) >= (-0.0199999995529651641845703125f)) && (dR < dS);
                float dist = useR ? dR : dS;
                float w = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist);
                if (w > 0.0f)
                {
                    bool2 _10529 = useR.xx;
                    float2 closest = float2(_10529.x ? clR.x : clS.x, _10529.y ? clR.y : clS.y);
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
                            _10619 = (column > 0.0f) || (column < (-1.0f));
                        }
                        else
                        {
                            _10619 = (column < 0.0f) || (column > 1.0f);
                        }
                        bestOverhangs = _10619;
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
                    bool2 _10736 = useR_1.xx;
                    float2 closest_1 = float2(_10736.x ? clR_1.x : clS_1.x, _10736.y ? clR_1.y : clS_1.y);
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
                        _10779 = (camDelta_1 < (-0.20000000298023223876953125f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f;
                    }
                    else
                    {
                        _10779 = 0.0f;
                    }
                    float endPen_1 = _10779;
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
                    bool2 _10917 = useR_2.xx;
                    float2 closest_2 = float2(_10917.x ? clR_2.x : clS_2.x, _10917.y ? clR_2.y : clS_2.y);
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
    bool _3542 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3552;
    if (!_3542)
    {
        _3552 = op0.x >= float(oSize.x);
    }
    else
    {
        _3552 = _3542;
    }
    bool _3561;
    if (!_3552)
    {
        _3561 = op0.y >= float(halfH);
    }
    else
    {
        _3561 = _3552;
    }
    if (_3561)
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
    bool _3625 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3635;
    if (!_3625)
    {
        _3635 = op1.x >= float(oSize.x);
    }
    else
    {
        _3635 = _3625;
    }
    bool _3644;
    if (!_3635)
    {
        _3644 = op1.y >= float(halfH);
    }
    else
    {
        _3644 = _3635;
    }
    if (_3644)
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
    uint _1350_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1350_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1402;
    float _1415;
    float2 _1536;
    float2 _1544;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _1402 = f.x;
        }
        else
        {
            _1402 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1415 = f.y;
        }
        else
        {
            _1415 = 1.0f - f.y;
        }
        float weight = _1402 * _1415;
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
            _1536 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _1544 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _1552 = (part == 3).xx;
                _1544 = float2(_1552.x ? (-1.0f).xx.x : 1.0f.xx.x, _1552.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _1536 = _1544;
        }
        float2 toward = _1536;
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
    float2 _2707;
    if (part == 1)
    {
        _2707 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _2713;
        if (part == 2)
        {
            _2713 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _2719 = (part == 3).xx;
            _2713 = float2(_2719.x ? (-1.0f).xx.x : 1.0f.xx.x, _2719.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _2707 = _2713;
    }
    float2 toward = _2707;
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
    uint _9409_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _9409_dummy_parameter)));
    float occ = 0.0f;
    float _9423;
    float _9431;
    float _9440;
    int2 _9537;
    int2 _9544;
    float2 _9558;
    float2 _9567;
    float2 _9576;
    float2 _9617;
    float2 _9626;
    float2 _9635;
    for (int d = 0; d < 4; d++)
    {
        if (d == 0)
        {
            _9423 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _9431 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _9440 = u.y;
                }
                else
                {
                    _9440 = 1.0f - u.y;
                }
                _9431 = _9440;
            }
            _9423 = _9431;
        }
        float dist = _9423;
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
                _9537 = int2(-1, 0);
            }
            else
            {
                if (d == 1)
                {
                    _9544 = int2(1, 0);
                }
                else
                {
                    bool2 _9551 = (d == 2).xx;
                    _9544 = int2(_9551.x ? int2(0, -1).x : int2(0, 1).x, _9551.y ? int2(0, -1).y : int2(0, 1).y);
                }
                _9537 = _9544;
            }
            int2 _step = _9537;
            if (d == 0)
            {
                _9558 = float2(0.9900000095367431640625f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _9567 = float2(0.00999999977648258209228515625f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _9576 = float2(u.x, 0.9900000095367431640625f);
                    }
                    else
                    {
                        _9576 = float2(u.x, 0.00999999977648258209228515625f);
                    }
                    _9567 = _9576;
                }
                _9558 = _9567;
            }
            float2 nbrU = _9558;
            int2 param_13 = cell + _step;
            int param_14 = row;
            float2 param_15 = nbrU;
            int rNbr = effectiveRoomAt(param_13, param_14, param_15);
            bool _9601 = rHere == rNbr;
            bool _9610;
            if (!_9601)
            {
                _9610 = (rHere == 0) && (rNbr == 0);
            }
            else
            {
                _9610 = _9601;
            }
            if (_9610)
            {
                continue;
            }
            if (d == 0)
            {
                _9617 = float2(0.0f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _9626 = float2(1.0f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _9635 = float2(u.x, 0.0f);
                    }
                    else
                    {
                        _9635 = float2(u.x, 1.0f);
                    }
                    _9626 = _9635;
                }
                _9617 = _9626;
            }
            float2 edgeLocal = _9617;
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
                float _9913;
                if (part <= 2)
                {
                    _9913 = abs(u.x - u.y) * 0.707106769084930419921875f;
                }
                else
                {
                    _9913 = abs((u.x + u.y) - 1.0f) * 0.707106769084930419921875f;
                }
                float dist_5 = _9913;
                if (dist_5 < 0.560000002384185791015625f)
                {
                    float2 _9940;
                    if (part <= 2)
                    {
                        _9940 = (0.5f * (u.x + u.y)).xx;
                    }
                    else
                    {
                        _9940 = float2(0.5f * ((u.x - u.y) + 1.0f), 0.5f * ((u.y - u.x) + 1.0f));
                    }
                    float2 edgeLocal_1 = _9940;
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
    uint _3292_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _3292_dummy_parameter)));
    float2 wp = ambient_shadowView.xy + (scene * ambient_shadowView.z);
    bool _3306 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3316;
    if (!_3306)
    {
        float2 _3313 = wSize - 0.5f.xx;
        _3316 = any(bool2(wp.x >= _3313.x, wp.y >= _3313.y));
    }
    else
    {
        _3316 = _3306;
    }
    if (_3316)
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
    bool _11891 = wpC.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _11901;
    if (!_11891)
    {
        _11901 = wpC.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _11901 = _11891;
    }
    bool _11911;
    if (!_11901)
    {
        _11911 = wpC.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _11911 = _11901;
    }
    bool _11921;
    if (!_11911)
    {
        _11921 = wpC.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _11921 = _11911;
    }
    if (_11921)
    {
        return 0.0f;
    }
    uint _11928_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _11928_dummy_parameter)));
    bool _11933 = any(bool2(wpC.x < 8.0f.xx.x, wpC.y < 8.0f.xx.y));
    bool _11943;
    if (!_11933)
    {
        float2 _11940 = wSize - 8.0f.xx;
        _11943 = any(bool2(wpC.x >= _11940.x, wpC.y >= _11940.y));
    }
    else
    {
        _11943 = _11933;
    }
    if (_11943)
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
        float wy = _12015[iy + 2];
        for (int ix = -2; ix <= 2; ix++)
        {
            float3 q = float3(here.xy + (float2(float(ix), float(iy)) * 0.0500000007450580596923828125f), here.z + 0.054999999701976776123046875f);
            float3 param = q;
            float param_1 = 0.100000001490116119384765625f;
            acc += (dynamicSimOccAt(param, param_1) * (_12015[ix + 2] * wy));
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
    bool _11697 = p.x < (-0.5f);
    bool _11704;
    if (!_11697)
    {
        _11704 = p.y < (-0.5f);
    }
    else
    {
        _11704 = _11697;
    }
    bool _11713;
    if (!_11704)
    {
        _11713 = p.x >= float(aoSize);
    }
    else
    {
        _11713 = _11704;
    }
    bool _11722;
    if (!_11713)
    {
        _11722 = p.y >= float(aoSize);
    }
    else
    {
        _11722 = _11713;
    }
    if (_11722)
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
        float sy = ambient_view.y + ((snapScene.y + _12109[r]) * scale);
        bool _12120 = sy < 0.0f;
        bool _12129;
        if (!_12120)
        {
            _12129 = sy > float(limit.y);
        }
        else
        {
            _12129 = _12120;
        }
        if (_12129)
        {
            continue;
        }
        int iy = int(floor(sy));
        for (int c = -6; c <= 6; c++)
        {
            float sx = ambient_view.x + ((snapScene.x + (float(c) * 2.5f)) * scale);
            bool _12159 = sx < 0.0f;
            bool _12168;
            if (!_12159)
            {
                _12168 = sx > float(limit.x);
            }
            else
            {
                _12168 = _12159;
            }
            if (_12168)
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
    float2 _611;
    if ((orient & 1) == 0)
    {
        _611 = ambient_drift.zw;
    }
    else
    {
        _611 = ambient_drift.wz;
    }
    float2 size = max(_611, 1.0f.xx);
    bool _631 = all(bool2(_point.x >= 0.25f.xx.x, _point.y >= 0.25f.xx.y));
    bool _640;
    if (_631)
    {
        float2 _637 = size - 0.25f.xx;
        _640 = all(bool2(_point.x <= _637.x, _point.y <= _637.y));
    }
    else
    {
        _640 = _631;
    }
    return _640;
}

float wallCornerAO(float3 here, float2 horizN)
{
    float2 planePos = here.xy + ambient_frame.w.xx;
    float2 at = planePos + (horizN * 0.100000001490116119384765625f);
    int2 baseCell = int2(floor(at - 0.5f.xx));
    float occ = 0.0f;
    int2 _11264;
    int2 _11270;
    float2 _11297;
    float2 _11304;
    float2 _11315;
    float2 _11331;
    float2 _11342;
    float2 _11349;
    float2 _11383;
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
                    _11264 = int2(-1, 0);
                }
                else
                {
                    if (d == 1)
                    {
                        _11270 = int2(1, 0);
                    }
                    else
                    {
                        bool2 _11276 = (d == 2).xx;
                        _11270 = int2(_11276.x ? int2(0, -1).x : int2(0, 1).x, _11276.y ? int2(0, -1).y : int2(0, 1).y);
                    }
                    _11264 = _11270;
                }
                int2 _step = _11264;
                float perpWeight = 1.0f - smoothstep(0.7599999904632568359375f, 0.949999988079071044921875f, -dot(float2(_step), horizN));
                if (perpWeight <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d == 0)
                {
                    _11297 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _11304 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _11315 = cMin;
                        }
                        else
                        {
                            _11315 = float2(cMin.x, cMax.y);
                        }
                        _11304 = _11315;
                    }
                    _11297 = _11304;
                }
                float2 segA = _11297;
                if (d == 0)
                {
                    _11331 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _11342 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _11349 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _11349 = cMax;
                        }
                        _11342 = _11349;
                    }
                    _11331 = _11342;
                }
                float2 segB = _11331;
                float frontHemi = smoothstep(0.14000000059604644775390625f, 0.449999988079071044921875f, max(dot(segA - planePos, horizN), dot(segB - planePos, horizN)));
                if (frontHemi <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d <= 1)
                {
                    _11383 = float2(segA.x, clamp(at.y, cMin.y, cMax.y));
                }
                else
                {
                    _11383 = float2(clamp(at.x, cMin.x, cMax.x), segA.y);
                }
                float2 closest = _11383;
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
    float _2894;
    if (f00 == 0)
    {
        _2894 = 0.0f;
    }
    else
    {
        _2894 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f00) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _2894;
    float _2927;
    if (f10 == 0)
    {
        _2927 = 0.0f;
    }
    else
    {
        _2927 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f10) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _2927;
    float _2959;
    if (f01 == 0)
    {
        _2959 = 0.0f;
    }
    else
    {
        _2959 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f01) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _2959;
    float _2991;
    if (f11 == 0)
    {
        _2991 = 0.0f;
    }
    else
    {
        _2991 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f11) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _2991;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float dualViewHullAtPrecomp(float3 q, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float spreadPx)
{
    float pad = 0.180000007152557373046875f + (0.0199999995529651641845703125f * spreadPx);
    float2 op0 = float2(((q.x - q.y) + lotSz.x) * 16.0f, (((q.x + q.y) * 8.0f) - (q.z * 20.0f)) + topMarginHalf);
    bool _3084 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3094;
    if (!_3084)
    {
        _3094 = op0.x >= float(oSize.x);
    }
    else
    {
        _3094 = _3084;
    }
    bool _3103;
    if (!_3094)
    {
        _3103 = op0.y >= float(halfH);
    }
    else
    {
        _3103 = _3094;
    }
    if (_3103)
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
    bool _3170 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3180;
    if (!_3170)
    {
        _3180 = op1.x >= float(oSize.x);
    }
    else
    {
        _3180 = _3170;
    }
    bool _3189;
    if (!_3180)
    {
        _3189 = op1.y >= float(halfH);
    }
    else
    {
        _3189 = _3180;
    }
    if (_3189)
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
    float _12525;
    for (int i = 0; i < 8; i++)
    {
        float3 o = _12449[i];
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
            _12525 = dualViewHullAtPrecomp(param_10, param_11, param_12, param_13, param_14, param_15, param_16);
        }
        else
        {
            _12525 = 0.0f;
        }
        float occ = _12525;
        sum += (occ * _12546[i]);
        wSum += _12546[i];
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
    bool _12610 = wp.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _12620;
    if (!_12610)
    {
        _12620 = wp.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _12620 = _12610;
    }
    bool _12630;
    if (!_12620)
    {
        _12630 = wp.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _12630 = _12620;
    }
    bool _12640;
    if (!_12630)
    {
        _12640 = wp.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _12640 = _12630;
    }
    if (_12640)
    {
        return 0.0f;
    }
    uint _12647_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _12647_dummy_parameter)));
    bool _12652 = any(bool2(wp.x < 6.0f.xx.x, wp.y < 6.0f.xx.y));
    bool _12662;
    if (!_12652)
    {
        float2 _12659 = wSize - 6.0f.xx;
        _12662 = any(bool2(wp.x >= _12659.x, wp.y >= _12659.y));
    }
    else
    {
        _12662 = _12652;
    }
    if (_12662)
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
    float _11069;
    float _11077;
    float _11086;
    for (int d = 0; d < 4; d++)
    {
        if ((wEdges & (1 << d)) == 0)
        {
            continue;
        }
        if (d == 0)
        {
            _11069 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _11077 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _11086 = u.y;
                }
                else
                {
                    _11086 = 1.0f - u.y;
                }
                _11077 = _11086;
            }
            _11069 = _11077;
        }
        float dist = _11069;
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
    float2 _5276;
    if (part == 1)
    {
        _5276 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _5282;
        if (part == 2)
        {
            _5282 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _5288 = (part == 3).xx;
            _5282 = float2(_5288.x ? (-1.0f).xx.x : 1.0f.xx.x, _5288.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _5276 = _5282;
    }
    float2 toward = _5276;
    return dot(localU - 0.5f.xx, toward) >= 0.0f;
}

float lampFoundationVis(float3 here, float3 lampLot)
{
    bool3 _6390 = (here.z < lampLot.z).xxx;
    float3 lo = float3(_6390.x ? here.x : lampLot.x, _6390.y ? here.y : lampLot.y, _6390.z ? here.z : lampLot.z);
    bool3 _6400 = (here.z < lampLot.z).xxx;
    float3 hi = float3(_6400.x ? lampLot.x : here.x, _6400.y ? lampLot.y : here.y, _6400.z ? lampLot.z : here.z);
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
    bool _6434 = depth < 0.0599999986588954925537109375f;
    bool _6443;
    if (!_6434)
    {
        _6443 = hi.z < (topZ + 0.0500000007450580596923828125f);
    }
    else
    {
        _6443 = _6434;
    }
    if (_6443)
    {
        return 1.0f;
    }
    float t = depth / (hi.z - lo.z);
    float2 dirXY = hi.xy - lo.xy;
    float lenXY = length(dirXY);
    float2 _6473;
    if (lenXY > 9.9999997473787516355514526367188e-05f)
    {
        _6473 = (dirXY / lenXY.xx) * 0.039999999105930328369140625f;
    }
    else
    {
        _6473 = 0.0f.xx;
    }
    float2 p = ((lo.xy + (dirXY * t)) + _6473) + ambient_frame.w.xx;
    int2 c = int2(floor(p));
    int2 param_6 = c;
    int param_7 = 2;
    int param_8 = 0;
    int bits = maskCatAt(param_6, param_7, param_8);
    bool _6500 = (bits & 8) == 0;
    bool _6515;
    if (!_6500)
    {
        int2 param_9 = c;
        int param_10 = 0;
        float param_11 = topZ - 1.0f;
        _6515 = abs(floorAt(param_9, param_10, param_11) - topZ) > 0.20000000298023223876953125f;
    }
    else
    {
        _6515 = _6500;
    }
    bool _6529;
    if (!_6515)
    {
        int param_12 = bits & 7;
        float2 param_13 = p - float2(c);
        _6529 = !inCellPart(param_12, param_13);
    }
    else
    {
        _6529 = _6515;
    }
    if (_6529)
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
    float _6692;
    for (int s = sMin; s <= sMax; s++)
    {
        float nomZ = base0 + (float(s) * 2.9500000476837158203125f);
        bool _6651 = nomZ > (zMin + 0.0500000007450580596923828125f);
        bool _6658;
        if (_6651)
        {
            _6658 = nomZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _6658 = _6651;
        }
        bool between = _6658;
        bool _6661 = onFlatFloor > 0.5f;
        bool _6670;
        if (_6661)
        {
            _6670 = lampLot.z < (here.z - 0.20000000298023223876953125f);
        }
        else
        {
            _6670 = _6661;
        }
        bool _6679;
        if (_6670)
        {
            _6679 = abs(here.z - nomZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _6679 = _6670;
        }
        bool underReceiverFloor = _6679;
        if ((!between) && (!underReceiverFloor))
        {
            continue;
        }
        if (abs(dz) > 9.9999997473787516355514526367188e-05f)
        {
            _6692 = clamp((nomZ - lampLot.z) / dz, 0.0f, 1.0f);
        }
        else
        {
            _6692 = 1.0f;
        }
        float t = _6692;
        float2 p = lerp(lampLot.xy, here.xy, t.xx) + ambient_frame.w.xx;
        int2 c = int2(floor(p));
        int2 param_8 = c;
        int param_9 = s;
        float param_10 = nomZ;
        float slabZ = floorAt(param_8, param_9, param_10);
        bool _6732 = slabZ > (zMin + 0.0500000007450580596923828125f);
        bool _6739;
        if (_6732)
        {
            _6739 = slabZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _6739 = _6732;
        }
        bool slabBetween = _6739;
        bool _6742 = onFlatFloor > 0.5f;
        bool _6750;
        if (_6742)
        {
            _6750 = lampLot.z < (slabZ - 0.20000000298023223876953125f);
        }
        else
        {
            _6750 = _6742;
        }
        bool _6759;
        if (_6750)
        {
            _6759 = abs(here.z - slabZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _6759 = _6750;
        }
        bool slabUnderFloor = _6759;
        bool _6762 = slabBetween || slabUnderFloor;
        bool _6775;
        if (_6762)
        {
            int2 param_11 = c;
            int param_12 = s;
            float2 param_13 = p - float2(c);
            _6775 = hasFloorSlabAt(param_11, param_12, param_13);
        }
        else
        {
            _6775 = _6762;
        }
        if (_6775)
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
    uint _6819_dummy_parameter;
    int2 maskTexSize = int2(spvTextureSize(indoorMap, uint(0), _6819_dummy_parameter));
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
    float _6957;
    float _7028;
    float _7051;
    float _7128;
    int2 _7204;
    float _7238;
    float2 _7276;
    int _7292;
    int _7313;
    float _7347;
    int2 _7413;
    for (int i = 0; i < 28; i++)
    {
        bool _6897 = cell.x < 0;
        bool _6903;
        if (_6897)
        {
            _6903 = stepDir.x <= 0;
        }
        else
        {
            _6903 = _6897;
        }
        bool _6918;
        if (!_6903)
        {
            bool _6911 = cell.x >= maskTexSize.x;
            bool _6917;
            if (_6911)
            {
                _6917 = stepDir.x >= 0;
            }
            else
            {
                _6917 = _6911;
            }
            _6918 = _6917;
        }
        else
        {
            _6918 = _6903;
        }
        bool _6931;
        if (!_6918)
        {
            bool _6924 = cell.y < 0;
            bool _6930;
            if (_6924)
            {
                _6930 = stepDir.y <= 0;
            }
            else
            {
                _6930 = _6924;
            }
            _6931 = _6930;
        }
        else
        {
            _6931 = _6918;
        }
        bool _6945;
        if (!_6931)
        {
            bool _6938 = cell.y >= maskBandH;
            bool _6944;
            if (_6938)
            {
                _6944 = stepDir.y >= 0;
            }
            else
            {
                _6944 = _6938;
            }
            _6945 = _6944;
        }
        else
        {
            _6945 = _6931;
        }
        if (_6945)
        {
            break;
        }
        bool alongX = next.x < next.y;
        if (alongX)
        {
            _6957 = next.x;
        }
        else
        {
            _6957 = next.y;
        }
        float t = _6957;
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
                    _7028 = direction.x - direction.y;
                }
                else
                {
                    _7028 = direction.x + direction.y;
                }
                float denom = _7028;
                if (abs(denom) > 9.9999997473787516355514526367188e-05f)
                {
                    if (part <= 2)
                    {
                        _7051 = ((start.y - float(cell.y)) - (start.x - float(cell.x))) / denom;
                    }
                    else
                    {
                        _7051 = ((1.0f - (start.x - float(cell.x))) - (start.y - float(cell.y))) / denom;
                    }
                    float tDiag = _7051;
                    bool _7091 = tDiag > max(tPrev, 0.02999999932944774627685546875f);
                    bool _7098;
                    if (_7091)
                    {
                        _7098 = tDiag <= (segEnd + 9.9999997473787516355514526367188e-05f);
                    }
                    else
                    {
                        _7098 = _7091;
                    }
                    if (_7098)
                    {
                        float2 uDiag = (start + (direction * tDiag)) - float2(cell);
                        bool _7114 = all(bool2(uDiag.x >= (-0.00999999977648258209228515625f).xx.x, uDiag.y >= (-0.00999999977648258209228515625f).xx.y));
                        bool _7122;
                        if (_7114)
                        {
                            _7122 = all(bool2(uDiag.x <= 1.0099999904632568359375f.xx.x, uDiag.y <= 1.0099999904632568359375f.xx.y));
                        }
                        else
                        {
                            _7122 = _7114;
                        }
                        if (_7122)
                        {
                            if (rowCell == 0)
                            {
                                _7128 = cellBase0;
                            }
                            else
                            {
                                int2 param_7 = cell;
                                int param_8 = rowCell;
                                float param_9 = cellBase0 + (float(rowCell) * 2.9500000476837158203125f);
                                _7128 = floorAt(param_7, param_8, param_9);
                            }
                            float floorH = _7128;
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
                _7204 = int2(stepDir.x, 0);
            }
            else
            {
                _7204 = int2(0, stepDir.y);
            }
            int2 to = cell + _7204;
            int2 param_10 = to;
            int param_11 = 1;
            int param_12 = 0;
            int toCode0 = maskCatAt(param_10, param_11, param_12);
            if ((cellCode0 | toCode0) != 0)
            {
                float zCross = here.z + (t * rise);
                if (cellCode0 != 0)
                {
                    _7238 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
                }
                else
                {
                    _7238 = ambient_contact.w + (float(toCode0 - 1) / 8.0f);
                }
                float base0 = _7238;
                int row = clamp(int(floor(((zCross - base0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
                float2 crossing = start + (direction * t);
                if (alongX)
                {
                    _7276 = float2(float(stepDir.x), 0.0f);
                }
                else
                {
                    _7276 = float2(0.0f, float(stepDir.y));
                }
                float2 edgeStep = _7276;
                if (cellCode0 != 0)
                {
                    int2 param_13 = cell;
                    int param_14 = row;
                    float2 param_15 = (crossing - float2(cell)) - (edgeStep * 0.00999999977648258209228515625f);
                    _7292 = effectiveRoomAt(param_13, param_14, param_15);
                }
                else
                {
                    _7292 = 0;
                }
                int roomA = _7292;
                if (toCode0 != 0)
                {
                    int2 param_16 = to;
                    int param_17 = row;
                    float2 param_18 = (crossing - float2(to)) + (edgeStep * 0.00999999977648258209228515625f);
                    _7313 = effectiveRoomAt(param_16, param_17, param_18);
                }
                else
                {
                    _7313 = 0;
                }
                int roomB = _7313;
                bool _7333 = roomA != roomB;
                bool _7341;
                if (_7333)
                {
                    _7341 = (roomA > 0) || (roomB > 0);
                }
                else
                {
                    _7341 = _7333;
                }
                if (_7341)
                {
                    if (row == 0)
                    {
                        _7347 = base0;
                    }
                    else
                    {
                        int2 param_19 = to;
                        int param_20 = row;
                        float param_21 = base0 + (float(row) * 2.9500000476837158203125f);
                        int2 param_22 = cell;
                        int param_23 = row;
                        float param_24 = floorAt(param_19, param_20, param_21);
                        _7347 = floorAt(param_22, param_23, param_24);
                    }
                    float floorH_1 = _7347;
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
                _7413 = int2(stepDir.x, 0);
            }
            else
            {
                _7413 = int2(0, stepDir.y);
            }
            cell += _7413;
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
    bool _4751 = xy.x < (-0.449999988079071044921875f);
    bool _4758;
    if (!_4751)
    {
        _4758 = xy.y < (-0.449999988079071044921875f);
    }
    else
    {
        _4758 = _4751;
    }
    bool _4768;
    if (!_4758)
    {
        _4768 = xy.x > (lotSz.x + 0.449999988079071044921875f);
    }
    else
    {
        _4768 = _4758;
    }
    bool _4778;
    if (!_4768)
    {
        _4778 = xy.y > (lotSz.y + 0.449999988079071044921875f);
    }
    else
    {
        _4778 = _4768;
    }
    if (_4778)
    {
        return false;
    }
    int2 cg = clamp(int2(floor(xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
    int y = vAoYBase + cg.y;
    int allMaxB = int((voxelMap.Load(int3(int2(cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _4809 = allMaxB == 0;
    bool _4822;
    if (!_4809)
    {
        _4822 = qMinZ > ((float(allMaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _4822 = _4809;
    }
    if (_4822)
    {
        return false;
    }
    int allMinB = int((voxelMap.Load(int3(int2(vAoSize + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _4841 = allMinB > 0;
    bool _4852;
    if (_4841)
    {
        _4852 = qMaxZ < ((float(allMinB - 1) * 0.125f) - 4.38000011444091796875f);
    }
    else
    {
        _4852 = _4841;
    }
    if (_4852)
    {
        return false;
    }
    int s1MaxB = int((voxelMap.Load(int3(int2((2 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _4872 = s1MaxB == 0;
    bool _4883;
    if (!_4872)
    {
        _4883 = qMinZ > ((float(s1MaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _4883 = _4872;
    }
    if (_4883)
    {
        int upMinB = int((voxelMap.Load(int3(int2((3 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
        bool _4902 = upMinB == 0;
        bool _4913;
        if (!_4902)
        {
            _4913 = qMaxZ < ((float(upMinB - 1) * 0.125f) - 4.38000011444091796875f);
        }
        else
        {
            _4913 = _4902;
        }
        if (_4913)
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
    bool _4049 = maxR < 0.5f;
    bool _4060;
    if (!_4049)
    {
        _4060 = (maxR - 14.8999996185302734375f) < (kMin - pad);
    }
    else
    {
        _4060 = _4049;
    }
    if (_4060)
    {
        return 0.0f;
    }
    float4 gB = voxelMap.GatherBlue(_voxelMap_sampler, gUv) * 255.0f;
    bool _4074 = gR.x > 0.5f;
    bool _4084;
    if (_4074)
    {
        _4084 = (gR.x - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4084 = _4074;
    }
    bool _4095;
    if (_4084)
    {
        _4095 = (gB.x - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4095 = _4084;
    }
    bool _4098 = gR.y > 0.5f;
    bool _4108;
    if (_4098)
    {
        _4108 = (gR.y - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4108 = _4098;
    }
    bool _4118;
    if (_4108)
    {
        _4118 = (gB.y - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4118 = _4108;
    }
    bool _4121 = gR.z > 0.5f;
    bool _4131;
    if (_4121)
    {
        _4131 = (gR.z - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4131 = _4121;
    }
    bool _4141;
    if (_4131)
    {
        _4141 = (gB.z - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4141 = _4131;
    }
    bool _4144 = gR.w > 0.5f;
    bool _4154;
    if (_4144)
    {
        _4154 = (gR.w - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4154 = _4144;
    }
    bool _4164;
    if (_4154)
    {
        _4164 = (gB.w - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4164 = _4154;
    }
    bool4 cand = bool4(_4095, _4118, _4141, _4164);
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
    float _4396;
    if (f00 == 0)
    {
        _4396 = 0.0f;
    }
    else
    {
        _4396 = smoothstep(-pad, kTop, ((float(f00) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _4396;
    float _4430;
    if (f10 == 0)
    {
        _4430 = 0.0f;
    }
    else
    {
        _4430 = smoothstep(-pad, kTop, ((float(f10) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _4430;
    float _4464;
    if (f01 == 0)
    {
        _4464 = 0.0f;
    }
    else
    {
        _4464 = smoothstep(-pad, kTop, ((float(f01) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _4464;
    float _4498;
    if (f11 == 0)
    {
        _4498 = 0.0f;
    }
    else
    {
        _4498 = smoothstep(-pad, kTop, ((float(f11) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _4498;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float evalHullInterval3D(float3 qSub, float3 halfStepQ, float pad, float kTop, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float2 invVSize)
{
    float2 op0 = float2(((qSub.x - qSub.y) + lotSz.x) * 16.0f, (((qSub.x + qSub.y) * 8.0f) - (qSub.z * 20.0f)) + topMarginHalf);
    bool _4569 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _4579;
    if (!_4569)
    {
        _4579 = op0.x >= float(oSize.x);
    }
    else
    {
        _4579 = _4569;
    }
    bool _4588;
    if (!_4579)
    {
        _4588 = op0.y >= float(halfH);
    }
    else
    {
        _4588 = _4579;
    }
    if (_4588)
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
    bool _4676 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _4686;
    if (!_4676)
    {
        _4686 = op1.x >= float(oSize.x);
    }
    else
    {
        _4686 = _4676;
    }
    bool _4695;
    if (!_4686)
    {
        _4695 = op1.y >= float(halfH);
    }
    else
    {
        _4695 = _4686;
    }
    if (_4695)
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
    float2 _4950 = (-marginPx).xx;
    bool _4952 = any(bool2(op0Mid.x < _4950.x, op0Mid.y < _4950.y));
    bool _4964;
    if (!_4952)
    {
        _4964 = op0Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _4964 = _4952;
    }
    bool _4975;
    if (!_4964)
    {
        _4975 = op0Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _4975 = _4964;
    }
    if (_4975)
    {
        return;
    }
    float3 qBMid = float3(lotSz.y - qMid.y, qMid.x, qMid.z);
    float2 op1Mid = float2(((qBMid.x - qBMid.y) + lotSz.x) * 16.0f, (((qBMid.x + qBMid.y) * 8.0f) - (qBMid.z * 20.0f)) + topMarginHalf);
    float2 _5016 = (-marginPx).xx;
    bool _5018 = any(bool2(op1Mid.x < _5016.x, op1Mid.y < _5016.y));
    bool _5030;
    if (!_5018)
    {
        _5030 = op1Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5030 = _5018;
    }
    bool _5041;
    if (!_5030)
    {
        _5041 = op1Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5041 = _5030;
    }
    if (_5041)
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
    bool _3675 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3685;
    if (!_3675)
    {
        float2 _3682 = wSize - 0.5f.xx;
        _3685 = any(bool2(wp.x >= _3682.x, wp.y >= _3682.y));
    }
    else
    {
        _3685 = _3675;
    }
    if (_3685)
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
    bool _3828 = wpMid.x < (ambient_dynShadowBounds.x - rBound);
    bool _3839;
    if (!_3828)
    {
        _3839 = wpMid.y < (ambient_dynShadowBounds.y - rBound);
    }
    else
    {
        _3839 = _3828;
    }
    bool _3850;
    if (!_3839)
    {
        _3850 = wpMid.x > (ambient_dynShadowBounds.z + rBound);
    }
    else
    {
        _3850 = _3839;
    }
    bool _3861;
    if (!_3850)
    {
        _3861 = wpMid.y > (ambient_dynShadowBounds.w + rBound);
    }
    else
    {
        _3861 = _3850;
    }
    if (_3861)
    {
        return;
    }
    bool _3869 = any(bool2(wpMid.x < (-3.0f).xx.x, wpMid.y < (-3.0f).xx.y));
    bool _3879;
    if (!_3869)
    {
        float2 _3876 = wSize + 3.0f.xx;
        _3879 = any(bool2(wpMid.x >= _3876.x, wpMid.y >= _3876.y));
    }
    else
    {
        _3879 = _3869;
    }
    if (_3879)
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
    bool _2237 = any(bool2(wp.x < 1.0f.xx.x, wp.y < 1.0f.xx.y));
    bool _2247;
    if (!_2237)
    {
        float2 _2244 = wSize - 1.0f.xx;
        _2247 = any(bool2(wp.x >= _2244.x, wp.y >= _2244.y));
    }
    else
    {
        _2247 = _2237;
    }
    if (_2247)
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
        uint _2493_dummy_parameter;
        float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _2493_dummy_parameter)));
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
    bool _2564 = any(bool2(pixel.x < 0.0f.xx.x, pixel.y < 0.0f.xx.y));
    bool _2573;
    if (!_2564)
    {
        _2573 = pixel.x >= ambient_extent.x;
    }
    else
    {
        _2573 = _2564;
    }
    bool _2582;
    if (!_2573)
    {
        _2582 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _2582 = _2573;
    }
    if (_2582)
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
    uint _7548_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _7548_dummy_parameter)));
    int2 hMax = int2(gridSize) - int2(1, 1);
    uint _7558_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _7558_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    float2 invVSize = 1.0f.xx / float2(max(vSize, int2(1, 1)));
    uint _7572_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _7572_dummy_parameter)));
    int _7576;
    if (hasVoxels)
    {
        int2 param = vSize;
        _7576 = voxelAoRows(param);
    }
    else
    {
        _7576 = 1;
    }
    int vAoRows = _7576;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _7603 = hasVoxels && (vAoSize > 0);
    bool _7612;
    if (_7603)
    {
        _7612 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _7612 = _7603;
    }
    bool hasColBounds = _7612;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    float2 rayProj = float2(32.0f * (outDir.x - outDir.y), (16.0f * (outDir.x + outDir.y)) - (40.0f * outDir.z));
    float projLen = length(rayProj);
    float2 _7654;
    if (projLen > 0.001000000047497451305389404296875f)
    {
        _7654 = rayProj / projLen.xx;
    }
    else
    {
        _7654 = float2(1.0f, 0.0f);
    }
    float2 rayDirPx = _7654;
    float2 rayPerp = float2(-rayDirPx.y, rayDirPx.x);
    float wScale = max(ambient_shadowView.z, 0.5f);
    float drBase = clamp(1.5f / max(projLen, 20.0f), 0.05200000107288360595703125f, 0.0719999969005584716796875f);
    float spanR = rEnd - rStart;
    float farAccel = max(0.0f, (spanR - (32.0f * drBase)) / 496.0f);
    float signedKeyRate = (outDir.x + outDir.y) + (0.800000011920928955078125f * outDir.z);
    float keyRate = abs(signedKeyRate);
    float keyPerPx = signedKeyRate / max(projLen * wScale, 1.0f);
    float horizLen = length(outDir.xy);
    float2 _7720;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _7720 = outDir.xy / horizLen.xx;
    }
    else
    {
        _7720 = float2(1.0f, 0.0f);
    }
    float2 lampAzimuth = _7720;
    float2 _7733;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _7733 = (float2(-outDir.y, outDir.x) / horizLen.xx) * 1.4500000476837158203125f;
    }
    else
    {
        _7733 = float2(1.4500000476837158203125f, 0.0f);
    }
    float2 perpTexel = _7733;
    float lightRadiusScenePx = isFire ? 11.0f : 7.0f;
    float2 diskJitter = 0.0f.xx;
    bool3 _7762 = (abs(outDir.z) < 0.920000016689300537109375f).xxx;
    float3 refAxis = float3(_7762.x ? float3(0.0f, 0.0f, 1.0f).x : float3(1.0f, 0.0f, 0.0f).x, _7762.y ? float3(0.0f, 0.0f, 1.0f).y : float3(1.0f, 0.0f, 0.0f).y, _7762.z ? float3(0.0f, 0.0f, 1.0f).z : float3(1.0f, 0.0f, 0.0f).z);
    float3 coneU = normalize(cross(outDir, refAxis));
    float3 coneV = cross(outDir, coneU);
    float4 laneLit = 1.0f.xxxx;
    float2 simLaneLit = 1.0f.xx;
    float r = rStart;
    float solidRun = 0.0f;
    float lit = 1.0f;
    float _7902;
    float _8178;
    float _8184;
    float _8385;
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
            bool _7852 = all(bool2(texel.x >= 1.0f.xx.x, texel.y >= 1.0f.xx.y));
            bool _7861;
            if (_7852)
            {
                float2 _7858 = gridSize - 1.0f.xx;
                _7861 = all(bool2(texel.x <= _7858.x, texel.y <= _7858.y));
            }
            else
            {
                _7861 = _7852;
            }
            if (_7861)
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
                        _7902 = smoothstep(0.4199999868869781494140625f, 0.7200000286102294921875f, radial);
                    }
                    else
                    {
                        _7902 = (1.0f - smoothstep(0.2599999904632568359375f, 0.4199999868869781494140625f, radial)) * smoothstep(0.5f, 0.680000007152557373046875f, lampLot.z - q.z);
                    }
                    sourceFade *= _7902;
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
                        bool _7971 = !hasColBounds;
                        bool _7995;
                        if (!_7971)
                        {
                            float2 param_4 = q.xy;
                            float param_5 = q.z - halfDz;
                            float param_6 = q.z + halfDz;
                            int param_7 = vAoSize;
                            int param_8 = vAoYBase;
                            float2 param_9 = lotSz;
                            _7995 = voxelColumnOverlap(param_4, param_5, param_6, param_7, param_8, param_9);
                        }
                        else
                        {
                            _7995 = _7971;
                        }
                        if (_7995)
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
                        bool _8054 = !hasColBounds;
                        bool _8101;
                        if (!_8054)
                        {
                            float2 param_25 = qA.xy;
                            float param_26 = q.z - halfDz;
                            float param_27 = q.z + halfDz;
                            int param_28 = vAoSize;
                            int param_29 = vAoYBase;
                            float2 param_30 = lotSz;
                            bool _8077 = voxelColumnOverlap(param_25, param_26, param_27, param_28, param_29, param_30);
                            bool _8100;
                            if (_8077)
                            {
                                float2 param_31 = qB.xy;
                                float param_32 = q.z - halfDz;
                                float param_33 = q.z + halfDz;
                                int param_34 = vAoSize;
                                int param_35 = vAoYBase;
                                float2 param_36 = lotSz;
                                _8100 = voxelColumnOverlap(param_31, param_32, param_33, param_34, param_35, param_36);
                            }
                            else
                            {
                                _8100 = _8077;
                            }
                            _8101 = _8100;
                        }
                        else
                        {
                            _8101 = _8054;
                        }
                        if (_8101)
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
                        _8178 = 0.0f;
                    }
                    else
                    {
                        if (onSim > 0.5f)
                        {
                            _8184 = smoothstep(0.4000000059604644775390625f, 0.64999997615814208984375f, dToReceiver);
                        }
                        else
                        {
                            _8184 = 1.0f;
                        }
                        _8178 = _8184;
                    }
                    float simLampGuard = _8178;
                    if (simLampGuard > 0.00999999977648258209228515625f)
                    {
                        float rSimPx = clamp(0.3499999940395355224609375f + ((isFire ? 2.400000095367431640625f : 1.75f) * coneFrac), 0.3499999940395355224609375f, 2.400000095367431640625f) * wScale;
                        float3 param_67 = lampLot + (simRay * rMid);
                        float3 param_68 = simRay * stepLen;
                        float param_69 = 0.180000007152557373046875f;
                        float param_70 = rSimPx;
                        float2 param_71 = rayPerp;
                        float param_72 = (((onFlatFloor > 0.5f) && (onSim < 0.5f)) ? sourceFade : fade) * simLampGuard;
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
                    bool _8266 = sampleMode == 1;
                    bool _8274;
                    if (_8266)
                    {
                        _8274 = (onSim < 0.5f) || (dToReceiver > 0.449999988079071044921875f);
                    }
                    else
                    {
                        _8274 = _8266;
                    }
                    if (_8274)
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
                                _8385 = solidRun + stepLen;
                            }
                            else
                            {
                                _8385 = max(0.0f, solidRun - (2.0f * stepLen));
                            }
                            solidRun = _8385;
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
    float3 _12864;
    if (tap.w > 0.0199999995529651641845703125f)
    {
        _12864 = tap.xyz / max(tap.w, 0.0500000007450580596923828125f).xxx;
    }
    else
    {
        _12864 = 0.0f.xxx;
    }
    return _12864;
}

float3 gatherRoomBounceGI(float3 here, float2 horizN, float2 nLotXY, float isVertical, float onFlatFloor, float onDynamicSim, int storiesCount)
{
    uint _12881_dummy_parameter;
    int2 bSize = int2(spvTextureSize(bounceMap, uint(0), _12881_dummy_parameter));
    bool _12884 = bSize.x <= 1;
    bool _12892;
    if (!_12884)
    {
        _12892 = ambient_skyExtra.w <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _12892 = _12884;
    }
    if (_12892)
    {
        return 0.0f.xxx;
    }
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _12905;
    if ((orient & 1) == 0)
    {
        _12905 = ambient_drift.zw;
    }
    else
    {
        _12905 = ambient_drift.wz;
    }
    float2 camLotSz = max(_12905, 1.0f.xx);
    bool2 _12922 = (length(horizN) > 0.1500000059604644775390625f).xx;
    float2 surfFwd = normalize(lerp(0.707106769084930419921875f.xx, float2(_12922.x ? horizN.x : 0.707106769084930419921875f.xx.x, _12922.y ? horizN.y : 0.707106769084930419921875f.xx.y), isVertical.xx));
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
    float2 _13072;
    float2 _13079;
    float2 _13086;
    float _13103;
    float _13110;
    float _13118;
    float _13126;
    for (int k = 0; k < 5; k++)
    {
        if (k == 0)
        {
            _13072 = off0;
        }
        else
        {
            if (k == 1)
            {
                _13079 = off1;
            }
            else
            {
                if (k == 2)
                {
                    _13086 = off2;
                }
                else
                {
                    bool2 _13095 = (k == 3).xx;
                    _13086 = float2(_13095.x ? off3.x : off4.x, _13095.y ? off3.y : off4.y);
                }
                _13079 = _13086;
            }
            _13072 = _13079;
        }
        float2 offK = _13072;
        if (k == 0)
        {
            _13103 = w0;
        }
        else
        {
            if (k == 1)
            {
                _13110 = w14.x;
            }
            else
            {
                if (k == 2)
                {
                    _13118 = w14.y;
                }
                else
                {
                    if (k == 3)
                    {
                        _13126 = w14.z;
                    }
                    else
                    {
                        _13126 = w14.w;
                    }
                    _13118 = _13126;
                }
                _13110 = _13118;
            }
            _13103 = _13110;
        }
        float wK = _13103;
        float2 qXY = probeXY + offK;
        bool _13144 = any(bool2(qXY.x < 0.0f.xx.x, qXY.y < 0.0f.xx.y));
        bool _13152;
        if (!_13144)
        {
            _13152 = any(bool2(qXY.x >= camLotSz.x, qXY.y >= camLotSz.y));
        }
        else
        {
            _13152 = _13144;
        }
        if (_13152)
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
    float3 _13207;
    if (wSum > 0.00999999977648258209228515625f)
    {
        _13207 = acc / wSum.xxx;
    }
    else
    {
        _13207 = 0.0f.xxx;
    }
    return _13207;
}

bool pavedGround(float2 here)
{
    float2 at = here + ambient_frame.w.xx;
    int2 param = int2(floor(at));
    int param_1 = 2;
    int param_2 = 0;
    int floorBits = maskCatAt(param, param_1, param_2);
    bool _5825 = (floorBits & 176) == 16;
    bool _5835;
    if (_5825)
    {
        int param_3 = floorBits & 7;
        float2 param_4 = frac(at);
        _5835 = inCellPart(param_3, param_4);
    }
    else
    {
        _5835 = _5825;
    }
    return _5835;
}

float2 windowSource(float3 glass, int room, int row)
{
    float2 power = 0.0f.xx;
    float2 _5407;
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
        bool _5355 = _distance >= 7.0f;
        bool _5369;
        if (!_5355)
        {
            int2 param_4 = cell;
            int param_5 = row;
            float2 param_6 = frac(at);
            _5369 = effectiveRoomAt(param_4, param_5, param_6) != room;
        }
        else
        {
            _5369 = _5355;
        }
        if (_5369)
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
            _5407 = float2(0.0f, hit);
        }
        else
        {
            _5407 = float2(hit, 0.0f);
        }
        power += _5407;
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
    uint _5693_dummy_parameter;
    float2 invSize = 1.0f.xx / float2(int2(spvTextureSize(heightMap, uint(0), _5693_dummy_parameter)));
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
    float2 _5954;
    float2 _5960;
    int room;
    float2 _6027;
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
            bool _5902 = edges == 0;
            bool _5908;
            if (_5902)
            {
                _5908 = (code & 1) == 0;
            }
            else
            {
                _5908 = _5902;
            }
            if (_5908)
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
                        _5954 = float2(-1.0f, 1.0f);
                    }
                    else
                    {
                        if (part == 2)
                        {
                            _5960 = float2(1.0f, -1.0f);
                        }
                        else
                        {
                            bool2 _5966 = (part == 3).xx;
                            _5960 = float2(_5966.x ? 1.0f.xx.x : (-1.0f).xx.x, _5966.y ? 1.0f.xx.y : (-1.0f).xx.y);
                        }
                        _5954 = _5960;
                    }
                    normal = _5954 * 0.707107007503509521484375f;
                    room = code >> 1;
                }
                else
                {
                    if ((edges & ((axis == 0) ? 64 : 128)) == 0)
                    {
                        continue;
                    }
                    bool2 _5987 = (axis == 0).xx;
                    float2 stepDir = float2(_5987.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _5987.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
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
                        _6027 = stepDir;
                    }
                    else
                    {
                        _6027 = -stepDir;
                    }
                    normal = _6027;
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
                bool _6179 = weight <= best.x;
                bool _6185;
                if (_6179)
                {
                    _6185 = mirror <= reflection;
                }
                else
                {
                    _6185 = _6179;
                }
                if (_6185)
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
    bool _1173 = u.x < 0.2199999988079071044921875f;
    bool _1180;
    if (_1173)
    {
        _1180 = (here & 64) != 0;
    }
    else
    {
        _1180 = _1173;
    }
    if (_1180)
    {
        return true;
    }
    bool _1187 = u.y < 0.2199999988079071044921875f;
    bool _1194;
    if (_1187)
    {
        _1194 = (here & 128) != 0;
    }
    else
    {
        _1194 = _1187;
    }
    if (_1194)
    {
        return true;
    }
    bool _1201 = u.x > 0.7799999713897705078125f;
    bool _1220;
    if (_1201)
    {
        int2 param_6 = at + int2(1, 0);
        int param_7 = 4;
        int param_8 = row;
        int2 param_9 = size;
        int param_10 = bandH;
        int param_11 = stories;
        _1220 = (maskCatFast(param_6, param_7, param_8, param_9, param_10, param_11) & 64) != 0;
    }
    else
    {
        _1220 = _1201;
    }
    if (_1220)
    {
        return true;
    }
    bool _1226 = u.y > 0.7799999713897705078125f;
    bool _1245;
    if (_1226)
    {
        int2 param_12 = at + int2(0, 1);
        int param_13 = 4;
        int param_14 = row;
        int2 param_15 = size;
        int param_16 = bandH;
        int param_17 = stories;
        _1245 = (maskCatFast(param_12, param_13, param_14, param_15, param_16, param_17) & 128) != 0;
    }
    else
    {
        _1245 = _1226;
    }
    if (_1245)
    {
        return true;
    }
    bool _1255 = abs(u.x - u.y) >= 0.2199999988079071044921875f;
    bool _1266;
    if (_1255)
    {
        _1266 = abs((u.x + u.y) - 1.0f) >= 0.2199999988079071044921875f;
    }
    else
    {
        _1266 = _1255;
    }
    if (_1266)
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
    uint _5534_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _5534_dummy_parameter));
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
    bool _5586 = room == 0;
    bool _5601;
    if (!_5586)
    {
        int2 param_14 = int2(floor(outer));
        int param_15 = row;
        float2 param_16 = frac(outer);
        _5601 = effectiveRoomAt(param_14, param_15, param_16) != 0;
    }
    else
    {
        _5601 = _5586;
    }
    if (_5601)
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
    float2 _1645;
    if (orientation == 1)
    {
        _1645 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1659;
        if (orientation == 2)
        {
            _1659 = size - _point.xy;
        }
        else
        {
            float2 _1669;
            if (orientation == 3)
            {
                _1669 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1669 = _point.xy;
            }
            _1659 = _1669;
        }
        _1645 = _1659;
    }
    float2 source = _1645;
    bool _1689 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1697;
    if (!_1689)
    {
        _1697 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1697 = _1689;
    }
    if (_1697)
    {
        return 1.0f;
    }
    uint _1705_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1705_dummy_parameter));
    bool _1712 = mapSize.y >= (mapSize.x * 2);
    bool _1718;
    if (_1712)
    {
        _1718 = mapSize.x > 1;
    }
    else
    {
        _1718 = _1712;
    }
    bool hasBand1 = _1718;
    int2 _1721;
    if (hasBand1)
    {
        _1721 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1721 = mapSize;
    }
    int2 baseSize = _1721;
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
        bool _8678 = length(pT - pixel) < (0.699999988079071044921875f * rP);
        bool _8689;
        if (!_8678)
        {
            _8689 = length(pL - pR) < (0.75f * wP);
        }
        else
        {
            _8689 = _8678;
        }
        if (_8689)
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
        bool _8715 = qML.w < 0.25f;
        bool _8726;
        if (_8715)
        {
            _8726 = abs(qML.z - p0.z) < 14.0f;
        }
        else
        {
            _8726 = _8715;
        }
        bool _8732;
        if (_8726)
        {
            _8732 = qMR.w < 0.25f;
        }
        else
        {
            _8732 = _8726;
        }
        bool _8742;
        if (_8732)
        {
            _8742 = abs(qMR.z - p0.z) < 14.0f;
        }
        else
        {
            _8742 = _8732;
        }
        bool _8748;
        if (_8742)
        {
            _8748 = qT.w < 0.25f;
        }
        else
        {
            _8748 = _8742;
        }
        bool _8759;
        if (_8748)
        {
            _8759 = abs(qT.z - p0.z) < 22.0f;
        }
        else
        {
            _8759 = _8748;
        }
        bool _8765;
        if (_8759)
        {
            _8765 = qL.w < 0.25f;
        }
        else
        {
            _8765 = _8759;
        }
        bool _8775;
        if (_8765)
        {
            _8775 = abs(qL.z - p0.z) < 22.0f;
        }
        else
        {
            _8775 = _8765;
        }
        bool _8781;
        if (_8775)
        {
            _8781 = qR.w < 0.25f;
        }
        else
        {
            _8781 = _8775;
        }
        bool _8791;
        if (_8781)
        {
            _8791 = abs(qR.z - p0.z) < 22.0f;
        }
        else
        {
            _8791 = _8781;
        }
        bool _8802;
        if (_8791)
        {
            _8802 = abs(qL.z - qR.z) < 7.5f;
        }
        else
        {
            _8802 = _8791;
        }
        if (_8802)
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
                bool _8841 = (wFacing > 0.319999992847442626953125f) && (wFacing < 0.89999997615814208984375f);
                bool _8847;
                if (_8841)
                {
                    _8847 = nW.z > 0.3499999940395355224609375f;
                }
                else
                {
                    _8847 = _8841;
                }
                bool _8855;
                if (_8847)
                {
                    _8855 = abs(nW.x) > 0.1500000059604644775390625f;
                }
                else
                {
                    _8855 = _8847;
                }
                if (_8855)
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
            bool _8996 = any(bool2(pML_1.x < 0.5f.xx.x, pML_1.y < 0.5f.xx.y));
            bool _9004;
            if (!_8996)
            {
                _9004 = any(bool2(pML_1.x > maxPx.x, pML_1.y > maxPx.y));
            }
            else
            {
                _9004 = _8996;
            }
            bool _9011;
            if (!_9004)
            {
                _9011 = any(bool2(pMR_1.x < 0.5f.xx.x, pMR_1.y < 0.5f.xx.y));
            }
            else
            {
                _9011 = _9004;
            }
            bool _9019;
            if (!_9011)
            {
                _9019 = any(bool2(pMR_1.x > maxPx.x, pMR_1.y > maxPx.y));
            }
            else
            {
                _9019 = _9011;
            }
            bool _9026;
            if (!_9019)
            {
                _9026 = any(bool2(pT_1.x < 0.5f.xx.x, pT_1.y < 0.5f.xx.y));
            }
            else
            {
                _9026 = _9019;
            }
            bool _9034;
            if (!_9026)
            {
                _9034 = any(bool2(pT_1.x > maxPx.x, pT_1.y > maxPx.y));
            }
            else
            {
                _9034 = _9026;
            }
            bool _9041;
            if (!_9034)
            {
                _9041 = any(bool2(pL_1.x < 0.5f.xx.x, pL_1.y < 0.5f.xx.y));
            }
            else
            {
                _9041 = _9034;
            }
            bool _9049;
            if (!_9041)
            {
                _9049 = any(bool2(pL_1.x > maxPx.x, pL_1.y > maxPx.y));
            }
            else
            {
                _9049 = _9041;
            }
            bool _9056;
            if (!_9049)
            {
                _9056 = any(bool2(pR_1.x < 0.5f.xx.x, pR_1.y < 0.5f.xx.y));
            }
            else
            {
                _9056 = _9049;
            }
            bool _9064;
            if (!_9056)
            {
                _9064 = any(bool2(pR_1.x > maxPx.x, pR_1.y > maxPx.y));
            }
            else
            {
                _9064 = _9056;
            }
            if (_9064)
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
            bool _9090 = qML_1.w < 0.25f;
            bool _9101;
            if (_9090)
            {
                _9101 = abs(qML_1.z - p0.z) < 28.0f;
            }
            else
            {
                _9101 = _9090;
            }
            bool _9107;
            if (_9101)
            {
                _9107 = qMR_1.w < 0.25f;
            }
            else
            {
                _9107 = _9101;
            }
            bool _9117;
            if (_9107)
            {
                _9117 = abs(qMR_1.z - p0.z) < 28.0f;
            }
            else
            {
                _9117 = _9107;
            }
            bool _9123;
            if (_9117)
            {
                _9123 = qT_1.w < 0.25f;
            }
            else
            {
                _9123 = _9117;
            }
            bool _9134;
            if (_9123)
            {
                _9134 = abs(qT_1.z - p0.z) < 48.0f;
            }
            else
            {
                _9134 = _9123;
            }
            bool _9140;
            if (_9134)
            {
                _9140 = qL_1.w < 0.25f;
            }
            else
            {
                _9140 = _9134;
            }
            bool _9150;
            if (_9140)
            {
                _9150 = abs(qL_1.z - p0.z) < 48.0f;
            }
            else
            {
                _9150 = _9140;
            }
            bool _9156;
            if (_9150)
            {
                _9156 = qR_1.w < 0.25f;
            }
            else
            {
                _9156 = _9150;
            }
            bool _9166;
            if (_9156)
            {
                _9166 = abs(qR_1.z - p0.z) < 48.0f;
            }
            else
            {
                _9166 = _9156;
            }
            bool _9176;
            if (_9166)
            {
                _9176 = abs(qL_1.z - qR_1.z) < 20.0f;
            }
            else
            {
                _9176 = _9166;
            }
            if (_9176)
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
                    bool _9212 = wFacing_1 >= 0.920000016689300537109375f;
                    bool _9218;
                    if (_9212)
                    {
                        _9218 = nW_1.z > 0.3499999940395355224609375f;
                    }
                    else
                    {
                        _9218 = _9212;
                    }
                    if (_9218)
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
    float2 _1592;
    if (orientation == 1)
    {
        _1592 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _1606;
        if (orientation == 2)
        {
            _1606 = size - camera;
        }
        else
        {
            float2 _1615;
            if (orientation == 3)
            {
                _1615 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _1615 = camera;
            }
            _1606 = _1615;
        }
        _1592 = _1606;
    }
    return _1592;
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

void frag_main()
{
    float _13593;
    if (ambient_extent.w > 0.5f)
    {
        _13593 = ambient_extent.w;
    }
    else
    {
        _13593 = 1.0f;
    }
    float ambScale = _13593;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _13616 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _13627;
    if (!_13616)
    {
        _13627 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _13627 = _13616;
    }
    if (_13627)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 pixel = float2(fullPx) + 0.5f.xx;
    float2 param_2 = pixel;
    float4 centre = positionAt(param_2);
    bool _13660 = centre.w > 0.25f;
    bool _13666;
    if (_13660)
    {
        _13666 = centre.w < 0.75f;
    }
    else
    {
        _13666 = _13660;
    }
    bool _13680;
    if (_13666)
    {
        _13680 = int((builtSurfaceMap.Load(int3(int2(pixel), 0)).w * 4.0f) + 0.5f) == 2;
    }
    else
    {
        _13680 = _13666;
    }
    bool builtMeshFace = _13680;
    if (centre.w > 0.75f)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    float scale = ambient_view.z;
    uint _13694_dummy_parameter;
    float4 _13697;
    if (int2(spvTextureSize(liftMap, uint(0), _13694_dummy_parameter)).x > 1)
    {
        _13697 = liftMap.Load(int3(fullPx, 0));
    }
    else
    {
        _13697 = 0.0f.xxxx;
    }
    float4 lift = _13697;
    bool onSnow = lift.z > 0.5f;
    float _13713;
    if (builtMeshFace)
    {
        _13713 = groundMap.Load(int3(fullPx, 0)).x - (0.0030000000260770320892333984375f * ambient_view.w);
    }
    else
    {
        float _13727;
        if (onSnow)
        {
            _13727 = depthMap.Load(int3(fullPx, 0)).x;
        }
        else
        {
            int2 param_3 = fullPx;
            float param_4 = depthMap.Load(int3(fullPx, 0)).x;
            float param_5 = scale;
            int2 param_6 = limitPx;
            _13727 = closeSpritePinholesDepth(param_3, param_4, param_5, param_6);
        }
        _13713 = _13727;
    }
    float closedCentreDepth = _13713;
    if (closedCentreDepth < 1.0f)
    {
        centre.z = ((0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f) * 27.7128124237060546875f;
        centre.w = 0.0f;
    }
    float3 p = centre.xyz;
    float3 pSmooth = p;
    bool hasVertGrad = true;
    bool isSprite = centre.w < 0.25f;
    float _13773;
    if (isSprite)
    {
        _13773 = clamp(2.599999904632568359375f * scale, max(2.599999904632568359375f, ambScale * 1.35000002384185791015625f), max(5.5f, 2.599999904632568359375f * scale));
    }
    else
    {
        _13773 = clamp(1.75f * scale, max(1.75f, ambScale), max(4.0f, 1.75f * scale));
    }
    float _step = _13773;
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
    bool _13847 = leftP.w < 0.75f;
    bool _13855;
    if (_13847)
    {
        _13855 = (leftP.w < 0.25f) == isSprite;
    }
    else
    {
        _13855 = _13847;
    }
    bool _13866;
    if (_13855)
    {
        _13866 = abs(p.z - left.z) < maxCont;
    }
    else
    {
        _13866 = _13855;
    }
    bool lOk = _13866;
    bool _13870 = rightP.w < 0.75f;
    bool _13878;
    if (_13870)
    {
        _13878 = (rightP.w < 0.25f) == isSprite;
    }
    else
    {
        _13878 = _13870;
    }
    bool _13889;
    if (_13878)
    {
        _13889 = abs(right.z - p.z) < maxCont;
    }
    else
    {
        _13889 = _13878;
    }
    bool rOk = _13889;
    bool _13893 = upP.w < 0.75f;
    bool _13901;
    if (_13893)
    {
        _13901 = (upP.w < 0.25f) == isSprite;
    }
    else
    {
        _13901 = _13893;
    }
    bool _13912;
    if (_13901)
    {
        _13912 = abs(p.z - up.z) < maxCont;
    }
    else
    {
        _13912 = _13901;
    }
    bool uOk = _13912;
    bool _13916 = downP.w < 0.75f;
    bool _13924;
    if (_13916)
    {
        _13924 = (downP.w < 0.25f) == isSprite;
    }
    else
    {
        _13924 = _13916;
    }
    bool _13935;
    if (_13924)
    {
        _13935 = abs(down.z - p.z) < maxCont;
    }
    else
    {
        _13935 = _13924;
    }
    bool dOk = _13935;
    float creaseTol = max(2.2000000476837158203125f, (0.550000011920928955078125f * _step) / max(scale, 0.25f));
    float dLx = p.z - left.z;
    float dRx = right.z - p.z;
    float dUy = p.z - up.z;
    float dDy = down.z - p.z;
    bool _13971 = lOk && rOk;
    bool _13980;
    if (_13971)
    {
        _13980 = abs(dRx - dLx) < creaseTol;
    }
    else
    {
        _13980 = _13971;
    }
    bool _13987;
    if (_13980)
    {
        _13987 = (dRx * dLx) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _13987 = _13980;
    }
    bool xSmooth = _13987;
    bool _13991 = uOk && dOk;
    bool _14000;
    if (_13991)
    {
        _14000 = abs(dDy - dUy) < creaseTol;
    }
    else
    {
        _14000 = _13991;
    }
    bool _14007;
    if (_14000)
    {
        _14007 = (dDy * dUy) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _14007 = _14000;
    }
    bool ySmooth = _14007;
    float dxSpan = _step;
    float dySpan = _step;
    float3 _14014;
    if (xSmooth)
    {
        _14014 = (right - left) * 0.5f;
    }
    else
    {
        float3 _14023;
        if (lOk)
        {
            _14023 = p - left;
        }
        else
        {
            float3 _14031;
            if (rOk)
            {
                _14031 = right - p;
            }
            else
            {
                _14031 = float3(_step / max(scale, 0.25f), 0.0f, 0.0f);
            }
            _14023 = _14031;
        }
        _14014 = _14023;
    }
    float3 dx = _14014;
    float3 _14048;
    if (ySmooth)
    {
        _14048 = (down - up) * 0.5f;
    }
    else
    {
        float3 _14057;
        if (uOk)
        {
            _14057 = p - up;
        }
        else
        {
            float3 _14065;
            if (dOk)
            {
                _14065 = down - p;
            }
            else
            {
                _14065 = float3(0.0f, _step / max(scale, 0.25f), 0.0f);
            }
            _14057 = _14065;
        }
        _14048 = _14057;
    }
    float3 dy = _14048;
    float fineStep = max(1.0f, ambScale);
    bool _14087 = (!lOk) && (!rOk);
    bool _14094;
    if (_14087)
    {
        _14094 = _step > (fineStep + 0.5f);
    }
    else
    {
        _14094 = _14087;
    }
    if (_14094)
    {
        float fineMaxCont = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_11 = pixel - float2(fineStep, 0.0f);
        float4 lfP = positionAt(param_11);
        float2 param_12 = pixel + float2(fineStep, 0.0f);
        float4 rfP = positionAt(param_12);
        bool _14122 = lfP.w < 0.75f;
        bool _14130;
        if (_14122)
        {
            _14130 = (lfP.w < 0.25f) == isSprite;
        }
        else
        {
            _14130 = _14122;
        }
        bool _14141;
        if (_14130)
        {
            _14141 = abs(p.z - lfP.z) < fineMaxCont;
        }
        else
        {
            _14141 = _14130;
        }
        bool lfOk = _14141;
        bool _14145 = rfP.w < 0.75f;
        bool _14153;
        if (_14145)
        {
            _14153 = (rfP.w < 0.25f) == isSprite;
        }
        else
        {
            _14153 = _14145;
        }
        bool _14164;
        if (_14153)
        {
            _14164 = abs(rfP.z - p.z) < fineMaxCont;
        }
        else
        {
            _14164 = _14153;
        }
        bool rfOk = _14164;
        if (lfOk || rfOk)
        {
            dxSpan = fineStep;
            float3 _14174;
            if (lfOk && rfOk)
            {
                _14174 = (rfP.xyz - lfP.xyz) * 0.5f;
            }
            else
            {
                float3 _14185;
                if (lfOk)
                {
                    _14185 = p - lfP.xyz;
                }
                else
                {
                    _14185 = rfP.xyz - p;
                }
                _14174 = _14185;
            }
            dx = _14174;
        }
    }
    hasVertGrad = uOk || dOk;
    bool _14206 = (!uOk) && (!dOk);
    bool _14213;
    if (_14206)
    {
        _14213 = _step > (fineStep + 0.5f);
    }
    else
    {
        _14213 = _14206;
    }
    if (_14213)
    {
        float fineMaxCont_1 = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_13 = pixel - float2(0.0f, fineStep);
        float4 ufP = positionAt(param_13);
        float2 param_14 = pixel + float2(0.0f, fineStep);
        float4 dfP = positionAt(param_14);
        bool _14240 = ufP.w < 0.75f;
        bool _14248;
        if (_14240)
        {
            _14248 = (ufP.w < 0.25f) == isSprite;
        }
        else
        {
            _14248 = _14240;
        }
        bool _14259;
        if (_14248)
        {
            _14259 = abs(p.z - ufP.z) < fineMaxCont_1;
        }
        else
        {
            _14259 = _14248;
        }
        bool ufOk = _14259;
        bool _14263 = dfP.w < 0.75f;
        bool _14271;
        if (_14263)
        {
            _14271 = (dfP.w < 0.25f) == isSprite;
        }
        else
        {
            _14271 = _14263;
        }
        bool _14282;
        if (_14271)
        {
            _14282 = abs(dfP.z - p.z) < fineMaxCont_1;
        }
        else
        {
            _14282 = _14271;
        }
        bool dfOk = _14282;
        hasVertGrad = ufOk || dfOk;
        if (hasVertGrad)
        {
            dySpan = fineStep;
            float3 _14293;
            if (ufOk && dfOk)
            {
                _14293 = (dfP.xyz - ufP.xyz) * 0.5f;
            }
            else
            {
                float3 _14304;
                if (ufOk)
                {
                    _14304 = p - ufP.xyz;
                }
                else
                {
                    _14304 = dfP.xyz - p;
                }
                _14293 = _14304;
            }
            dy = _14293;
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
        bool _14379;
        if (lOk)
        {
            _14379 = l2P.w < 0.25f;
        }
        else
        {
            _14379 = lOk;
        }
        bool _14390;
        if (_14379)
        {
            _14390 = abs(left.z - l2.z) < maxCont;
        }
        else
        {
            _14390 = _14379;
        }
        bool _14401;
        if (_14390)
        {
            _14401 = abs(p.z - l2.z) < maxCont2;
        }
        else
        {
            _14401 = _14390;
        }
        bool _14418;
        if (_14401)
        {
            _14418 = abs((p.z - left.z) - (left.z - l2.z)) < creaseTol;
        }
        else
        {
            _14418 = _14401;
        }
        bool l2Ok = _14418;
        bool _14426;
        if (rOk)
        {
            _14426 = r2P.w < 0.25f;
        }
        else
        {
            _14426 = rOk;
        }
        bool _14437;
        if (_14426)
        {
            _14437 = abs(r2.z - right.z) < maxCont;
        }
        else
        {
            _14437 = _14426;
        }
        bool _14448;
        if (_14437)
        {
            _14448 = abs(r2.z - p.z) < maxCont2;
        }
        else
        {
            _14448 = _14437;
        }
        bool _14465;
        if (_14448)
        {
            _14465 = abs((r2.z - right.z) - (right.z - p.z)) < creaseTol;
        }
        else
        {
            _14465 = _14448;
        }
        bool r2Ok = _14465;
        bool _14473;
        if (uOk)
        {
            _14473 = u2P.w < 0.25f;
        }
        else
        {
            _14473 = uOk;
        }
        bool _14484;
        if (_14473)
        {
            _14484 = abs(up.z - u2.z) < maxCont;
        }
        else
        {
            _14484 = _14473;
        }
        bool _14495;
        if (_14484)
        {
            _14495 = abs(p.z - u2.z) < maxCont2;
        }
        else
        {
            _14495 = _14484;
        }
        bool _14512;
        if (_14495)
        {
            _14512 = abs((p.z - up.z) - (up.z - u2.z)) < creaseTol;
        }
        else
        {
            _14512 = _14495;
        }
        bool u2Ok = _14512;
        bool _14520;
        if (dOk)
        {
            _14520 = d2P.w < 0.25f;
        }
        else
        {
            _14520 = dOk;
        }
        bool _14531;
        if (_14520)
        {
            _14531 = abs(d2.z - down.z) < maxCont;
        }
        else
        {
            _14531 = _14520;
        }
        bool _14542;
        if (_14531)
        {
            _14542 = abs(d2.z - p.z) < maxCont2;
        }
        else
        {
            _14542 = _14531;
        }
        bool _14559;
        if (_14542)
        {
            _14559 = abs((d2.z - down.z) - (down.z - p.z)) < creaseTol;
        }
        else
        {
            _14559 = _14542;
        }
        bool d2Ok = _14559;
        if ((xSmooth && l2Ok) && r2Ok)
        {
            dx = (r2 - l2) * 0.25f;
        }
        else
        {
            if (((!xSmooth) && lOk) && rOk)
            {
                float _14582;
                if (l2Ok)
                {
                    _14582 = abs((p.z - left.z) - (left.z - l2.z));
                }
                else
                {
                    _14582 = 10000.0f;
                }
                float errL = _14582;
                float _14602;
                if (r2Ok)
                {
                    _14602 = abs((r2.z - right.z) - (right.z - p.z));
                }
                else
                {
                    _14602 = 10000.0f;
                }
                float errR = _14602;
                float3 _14622;
                if (errR < errL)
                {
                    float3 _14626;
                    if (r2Ok)
                    {
                        _14626 = (r2 - p) * 0.5f;
                    }
                    else
                    {
                        _14626 = right - p;
                    }
                    _14622 = _14626;
                }
                else
                {
                    float3 _14640;
                    if (l2Ok)
                    {
                        _14640 = (p - l2) * 0.5f;
                    }
                    else
                    {
                        _14640 = p - left;
                    }
                    _14622 = _14640;
                }
                dx = _14622;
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
                float _14675;
                if (u2Ok)
                {
                    _14675 = abs((p.z - up.z) - (up.z - u2.z));
                }
                else
                {
                    _14675 = 10000.0f;
                }
                float errU = _14675;
                float _14694;
                if (d2Ok)
                {
                    _14694 = abs((d2.z - down.z) - (down.z - p.z));
                }
                else
                {
                    _14694 = 10000.0f;
                }
                float errD = _14694;
                float3 _14714;
                if (errD < errU)
                {
                    float3 _14718;
                    if (d2Ok)
                    {
                        _14718 = (d2 - p) * 0.5f;
                    }
                    else
                    {
                        _14718 = down - p;
                    }
                    _14714 = _14718;
                }
                else
                {
                    float3 _14732;
                    if (u2Ok)
                    {
                        _14732 = (p - u2) * 0.5f;
                    }
                    else
                    {
                        _14732 = p - up;
                    }
                    _14714 = _14732;
                }
                dy = _14714;
            }
        }
        float zSum = p.z * 2.0f;
        float zW = 2.0f;
        bool _14757;
        if (lOk)
        {
            _14757 = xSmooth || (!rOk);
        }
        else
        {
            _14757 = lOk;
        }
        bool _14767;
        if (_14757)
        {
            _14767 = abs(left.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _14767 = _14757;
        }
        if (_14767)
        {
            zSum += left.z;
            zW += 1.0f;
        }
        bool _14783;
        if (rOk)
        {
            _14783 = xSmooth || (!lOk);
        }
        else
        {
            _14783 = rOk;
        }
        bool _14793;
        if (_14783)
        {
            _14793 = abs(right.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _14793 = _14783;
        }
        if (_14793)
        {
            zSum += right.z;
            zW += 1.0f;
        }
        bool _14809;
        if (uOk)
        {
            _14809 = ySmooth || (!dOk);
        }
        else
        {
            _14809 = uOk;
        }
        bool _14819;
        if (_14809)
        {
            _14819 = abs(up.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _14819 = _14809;
        }
        if (_14819)
        {
            zSum += up.z;
            zW += 1.0f;
        }
        bool _14835;
        if (dOk)
        {
            _14835 = ySmooth || (!uOk);
        }
        else
        {
            _14835 = dOk;
        }
        bool _14845;
        if (_14835)
        {
            _14845 = abs(down.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _14845 = _14835;
        }
        if (_14845)
        {
            zSum += down.z;
            zW += 1.0f;
        }
        bool _14856 = xSmooth && l2Ok;
        bool _14867;
        if (_14856)
        {
            _14867 = abs(l2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _14867 = _14856;
        }
        if (_14867)
        {
            zSum += (l2.z * 0.5f);
            zW += 0.5f;
        }
        bool _14879 = xSmooth && r2Ok;
        bool _14889;
        if (_14879)
        {
            _14889 = abs(r2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _14889 = _14879;
        }
        if (_14889)
        {
            zSum += (r2.z * 0.5f);
            zW += 0.5f;
        }
        bool _14901 = ySmooth && u2Ok;
        bool _14911;
        if (_14901)
        {
            _14911 = abs(u2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _14911 = _14901;
        }
        if (_14911)
        {
            zSum += (u2.z * 0.5f);
            zW += 0.5f;
        }
        bool _14923 = ySmooth && d2Ok;
        bool _14933;
        if (_14923)
        {
            _14933 = abs(d2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _14933 = _14923;
        }
        if (_14933)
        {
            zSum += (d2.z * 0.5f);
            zW += 0.5f;
        }
        pSmooth.z = zSum / zW;
    }
    float3 rawCross = cross(dy, dx);
    float rawLen = length(rawCross);
    float3 _14957;
    if (rawLen > 9.9999997473787516355514526367188e-06f)
    {
        _14957 = rawCross / rawLen.xxx;
    }
    else
    {
        _14957 = float3(0.0f, 0.0f, 1.0f);
    }
    float3 n = _14957;
    if (n.z < 0.0f)
    {
        n = -n;
    }
    float3 nSurf = n;
    float gradJump = max(abs(dx.z) / max(dxSpan / scale, 0.5f), abs(dy.z) / max(dySpan / scale, 0.5f));
    float3 _14997;
    if (centre.w > 0.25f)
    {
        _14997 = n;
    }
    else
    {
        _14997 = normalize(lerp(n, float3(0.0f, 0.0f, 1.0f), 0.25f.xxx));
    }
    float3 normal = _14997;
    uint _15010_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _15010_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    int _15017;
    if (hasVoxels)
    {
        int2 param_19 = vSize;
        _15017 = voxelAoRows(param_19);
    }
    else
    {
        _15017 = 1;
    }
    int vAoRows = _15017;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _15044 = hasVoxels && (vAoSize > 0);
    bool _15053;
    if (_15044)
    {
        _15053 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _15053 = _15044;
    }
    bool hasColBounds = _15053;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    bool _15074 = centre.w < 0.25f;
    bool _15083;
    if (_15074)
    {
        uint _15080_dummy_parameter;
        _15083 = int2(spvTextureSize(simMaskMap, uint(0), _15080_dummy_parameter)).x > 1;
    }
    else
    {
        _15083 = _15074;
    }
    float _15084;
    if (_15083)
    {
        _15084 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x;
    }
    else
    {
        _15084 = 0.0f;
    }
    float simMaskVal = _15084;
    float onAvatarMask = smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, simMaskVal);
    float radius = ambient_params.x;
    float thickness = ambient_params.w;
    float visibility = 1.0f;
    float3 bentNormal = normal;
    bool hasObjectGTAO = false;
    bool worldSpaceAO = ambient_sunLot.w > 0.0f;
    bool _15116 = !worldSpaceAO;
    bool _15122;
    if (_15116)
    {
        _15122 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _15122 = _15116;
    }
    bool runScreenGTAO = _15122 && (onAvatarMask < 0.5f);
    if (runScreenGTAO)
    {
        visibility = 0.0f;
        float3 bentAccum = 0.0f.xxx;
        float3 _15134;
        if (centre.w < 0.25f)
        {
            _15134 = pSmooth + (normal * 0.949999988079071044921875f);
        }
        else
        {
            _15134 = p;
        }
        float3 pAO = _15134;
        float _15148;
        if (centre.w > 0.25f)
        {
            _15148 = radius * 1.85000002384185791015625f;
        }
        else
        {
            _15148 = radius;
        }
        float aoDistLimit = _15148;
        float2 _15228;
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
                    _15228 = direction;
                }
                else
                {
                    _15228 = -direction;
                }
                float2 sideDirection = _15228;
                float best = -1.0f;
                for (int i = 0; i < 4; i++)
                {
                    float t = (float(i) + sliceRadialShift) / 4.0f;
                    float2 offset = (sideDirection * (((radius * t) * t) + 1.5f)) * scale;
                    float2 samplePixel = pixel + offset;
                    bool _15268 = any(bool2(samplePixel.x < 0.0f.xx.x, samplePixel.y < 0.0f.xx.y));
                    bool _15277;
                    if (!_15268)
                    {
                        _15277 = samplePixel.x >= ambient_extent.x;
                    }
                    else
                    {
                        _15277 = _15268;
                    }
                    bool _15286;
                    if (!_15277)
                    {
                        _15286 = samplePixel.y >= ambient_extent.y;
                    }
                    else
                    {
                        _15286 = _15277;
                    }
                    if (_15286)
                    {
                        break;
                    }
                    float2 param_20 = samplePixel;
                    float4 samplePos = positionAt(param_20);
                    bool _15296 = samplePos.w > 0.75f;
                    bool _15309;
                    if (!_15296)
                    {
                        bool _15302 = centre.w < 0.25f;
                        bool _15308;
                        if (_15302)
                        {
                            _15308 = samplePos.w > 0.25f;
                        }
                        else
                        {
                            _15308 = _15302;
                        }
                        _15309 = _15308;
                    }
                    else
                    {
                        _15309 = _15296;
                    }
                    if (_15309)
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
    float _15498;
    if (centre.w < 0.25f)
    {
        _15498 = (0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f;
    }
    else
    {
        _15498 = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
    }
    float key = _15498;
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
        bool _15540 = ambient_sunLot.w > 0.0f;
        bool _15548;
        if (_15540)
        {
            uint _15545_dummy_parameter;
            _15548 = int2(spvTextureSize(overheadMap, uint(0), _15545_dummy_parameter)).x > 1;
        }
        else
        {
            _15548 = _15540;
        }
        if (_15548)
        {
            float2 param_25 = pixel;
            float gAtHere = groundAt(param_25);
            float _15558;
            if (gAtHere > (-10000.0f))
            {
                float2 param_26 = p.xy;
                float param_27 = gAtHere / 27.7128124237060546875f;
                bool param_28 = true;
                float2 param_29 = ambient_frame.xy;
                _15558 = lotPoint(param_26, param_27, param_28, param_29).z;
            }
            else
            {
                float2 param_30 = here.xy;
                float param_31 = ambient_contact.w;
                _15558 = terrainBaseClamped(param_30, param_31);
            }
            float fallbackBaseZ = _15558;
            float2 param_32 = here.xy;
            float param_33 = fallbackBaseZ;
            float groundBaseZ = terrainBaseAt(param_32, param_33);
            riseHere = max(0.0f, here.z - groundBaseZ) * 40.0f;
        }
        else
        {
            float2 param_34 = pixel;
            bool _15600 = groundAt(param_34) < (-10000.0f);
            bool _15609;
            if (!_15600)
            {
                float2 param_35 = pixel + float2(0.0f, 4.0f);
                _15609 = groundAt(param_35) < (-10000.0f);
            }
            else
            {
                _15609 = _15600;
            }
            float _15610;
            if (_15609)
            {
                _15610 = max(20.0f, (here.z - ambient_contact.w) * 40.0f);
            }
            else
            {
                float2 param_36 = pixel;
                float param_37 = p.z;
                _15610 = riseAt(param_36, param_37);
            }
            riseHere = _15610;
        }
    }
    float _15638;
    if ((centre.w > 0.25f) || (riseHere >= 6.0f))
    {
        _15638 = 1.0f;
    }
    else
    {
        float2 param_38 = pixel;
        float param_39 = here.z;
        float param_40 = scale;
        _15638 = spriteFlatness(param_38, param_39, param_40);
    }
    float onGround = (1.0f - smoothstep(2.0f, 6.0f, riseHere)) * _15638;
    float4 param_41 = lift;
    float3 snowOffset = snowSurfaceOffset(param_41);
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
    int2 param_42 = hereCell;
    int param_43 = 0;
    float param_44 = here.z;
    float hereBase0 = floorAt(param_42, param_43, param_44);
    int candUpperRow = clamp(int(floor(((here.z - hereBase0) / 2.9500000476837158203125f) + 0.5f)), 1, max(1, (storiesCount - 1)));
    float _15703;
    if (candUpperRow < storiesCount)
    {
        int2 param_45 = hereCell;
        int param_46 = candUpperRow;
        float param_47 = -100.0f;
        _15703 = floorAt(param_45, param_46, param_47);
    }
    else
    {
        _15703 = -100.0f;
    }
    float floor2Z = _15703;
    float _15719;
    if (floor2Z > (-50.0f))
    {
        _15719 = (1.0f - smoothstep(0.07999999821186065673828125f, 0.2199999988079071044921875f, abs(here.z - floor2Z))) * smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _15719 = 0.0f;
    }
    float onLevel2Floor = _15719;
    float _15738;
    if (floor2Z > (-50.0f))
    {
        _15738 = floor2Z;
    }
    else
    {
        float _15746;
        if (candUpperRow < storiesCount)
        {
            _15746 = hereBase0 + (float(candUpperRow) * 2.9500000476837158203125f);
        }
        else
        {
            _15746 = -100.0f;
        }
        _15738 = _15746;
    }
    float seamZ = _15738;
    float rimKeyShift = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f))) * 0.100000001490116119384765625f;
    float4 built = builtSurfaceMap.Load(int3(int2(pixel), 0));
    int _15775;
    if ((centre.w < 0.25f) && (!onSnow))
    {
        _15775 = int((built.w * 4.0f) + 0.5f);
    }
    else
    {
        _15775 = 0;
    }
    int builtKind = _15775;
    bool _15787 = builtKind == 1;
    bool _15796;
    if (_15787)
    {
        int2 param_48 = hereCell;
        int param_49 = 1;
        int param_50 = 0;
        _15796 = maskCatAt(param_48, param_49, param_50) != 0;
    }
    else
    {
        _15796 = _15787;
    }
    bool _15805;
    if (_15796)
    {
        _15805 = abs(here.z - hereBase0) < 0.1500000059604644775390625f;
    }
    else
    {
        _15805 = _15796;
    }
    float _15806;
    if (_15805)
    {
        _15806 = smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _15806 = 0.0f;
    }
    float onRaisedFloor = _15806;
    onGround = max(onGround, onRaisedFloor);
    float slabRim = 0.0f;
    float slabDz = 0.0f;
    bool _15826 = ((builtKind == 0) || (builtKind == 1)) && (!onSnow);
    bool _15832;
    if (_15826)
    {
        _15832 = centre.w < 0.25f;
    }
    else
    {
        _15832 = _15826;
    }
    bool _15835 = _15832 && (seamZ > (-50.0f));
    bool _15843;
    if (_15835)
    {
        _15843 = here.z >= (seamZ - 0.0599999986588954925537109375f);
    }
    else
    {
        _15843 = _15835;
    }
    bool _15851;
    if (_15843)
    {
        _15851 = here.z <= (seamZ + 0.23999999463558197021484375f);
    }
    else
    {
        _15851 = _15843;
    }
    if (_15851)
    {
        float rimStep = max(max(4.0f, ambScale * 1.75f), ((max(0.0f, here.z - seamZ) * 40.0f) + 6.5f) * scale);
        float2 param_51 = pixel + float2(0.0f, rimStep);
        float4 belowP = positionAt(param_51);
        bool dropsBelow = belowP.w >= 0.25f;
        if (!dropsBelow)
        {
            float2 param_52 = belowP.xy;
            float param_53 = belowP.z / 27.7128124237060546875f;
            bool param_54 = false;
            float2 param_55 = ambient_frame.xy;
            float3 belowLot = lotPoint(param_52, param_53, param_54, param_55);
            dropsBelow = belowLot.z < (seamZ - 0.070000000298023223876953125f);
        }
        if (dropsBelow)
        {
            float testDz = max(0.0f, (seamZ + 0.180000007152557373046875f) - here.z);
            float3 param_56 = here + float3(0.0f, 0.0f, testDz);
            float2 param_57 = p.xy - float2(0.0f, 40.0f * testDz);
            float param_58 = (key - rimKeyShift) + (0.800000011920928955078125f * testDz);
            float param_59 = 0.0f;
            float3 param_60;
            float2 param_61;
            float _15938 = matchArchWall(param_56, param_57, param_58, param_59, param_60, param_61);
            float3 tmpPos = param_60;
            float2 tmpN = param_61;
            float rimWall = _15938;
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
    uint _15958_dummy_parameter;
    bool _15965 = ((int2(spvTextureSize(simMaskMap, uint(0), _15958_dummy_parameter)).x <= 1) && (onDynamicSim < 0.9900000095367431640625f)) && hasVoxels;
    bool _15971;
    if (_15965)
    {
        _15971 = ambient_shadowView.w > 0.5f;
    }
    else
    {
        _15971 = _15965;
    }
    bool _15977;
    if (_15971)
    {
        _15977 = centre.w < 0.25f;
    }
    else
    {
        _15977 = _15971;
    }
    if (_15977)
    {
        float2 wpSelf = ambient_shadowView.xy + (p.xy * ambient_shadowView.z);
        bool _15994 = wpSelf.x >= ambient_dynShadowBounds.x;
        bool _16002;
        if (_15994)
        {
            _16002 = wpSelf.y >= ambient_dynShadowBounds.y;
        }
        else
        {
            _16002 = _15994;
        }
        bool _16010;
        if (_16002)
        {
            _16010 = wpSelf.x <= ambient_dynShadowBounds.z;
        }
        else
        {
            _16010 = _16002;
        }
        bool _16018;
        if (_16010)
        {
            _16018 = wpSelf.y <= ambient_dynShadowBounds.w;
        }
        else
        {
            _16018 = _16010;
        }
        if (_16018)
        {
            uint _16024_dummy_parameter;
            float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _16024_dummy_parameter)));
            bool _16028 = all(bool2(wpSelf.x >= 0.0f.xx.x, wpSelf.y >= 0.0f.xx.y));
            bool _16035;
            if (_16028)
            {
                _16035 = all(bool2(wpSelf.x < wSize.x, wpSelf.y < wSize.y));
            }
            else
            {
                _16035 = _16028;
            }
            if (_16035)
            {
                float wSelf = worldDepthMap.Load(int3(clamp(int2(floor(wpSelf)), int2(0, 0), int2(wSize) - int2(1, 1)), 0)).x;
                bool _16052 = wSelf < 0.99989998340606689453125f;
                bool _16062;
                if (_16052)
                {
                    _16062 = abs(((0.62000000476837158203125f - wSelf) / 0.0030000000260770320892333984375f) - key) < 0.07999999821186065673828125f;
                }
                else
                {
                    _16062 = _16052;
                }
                if (_16062)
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
        float2 param_62 = p.xy;
        float param_63 = key;
        float2 param_64 = matchedWallN;
        matchedWallPos = builtWallPoint(param_62, param_63, param_64);
        archWallMatch = 1.0f;
    }
    else
    {
        bool _16097 = builtKind == 0;
        bool _16106;
        if (!_16097)
        {
            _16106 = (builtKind == 1) && (slabRim > 0.5f);
        }
        else
        {
            _16106 = _16097;
        }
        bool _16111 = (_16106 && worldSpaceAO) && (!onSnow);
        bool _16117;
        if (_16111)
        {
            _16117 = centre.w < 0.25f;
        }
        else
        {
            _16117 = _16111;
        }
        if (((_16117 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f))
        {
            float _16134;
            if (hasVertGrad && (slabRim < 0.5f))
            {
                _16134 = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
            }
            else
            {
                _16134 = 0.0f;
            }
            float upCheck = _16134;
            float wallStoryRel = max(0.0f, (here.z - hereBase0) - (floor(max(0.0f, (here.z - hereBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f) * 2.9500000476837158203125f));
            float midWallBand = smoothstep(0.4600000083446502685546875f, 0.60000002384185791015625f, wallStoryRel) * (1.0f - smoothstep(2.6700000762939453125f, 2.809999942779541015625f, wallStoryRel));
            float upLo = lerp(0.2800000011920928955078125f, 0.560000002384185791015625f, midWallBand);
            float upHi = lerp(0.439999997615814208984375f, 0.7200000286102294921875f, midWallBand);
            if (upCheck < upHi)
            {
                float wallKey = key - (slabRim * rimKeyShift);
                float _16199;
                if (slabRim > 0.5f)
                {
                    _16199 = 0.0f;
                }
                else
                {
                    _16199 = nSurf.x;
                }
                float3 param_65 = here + float3(0.0f, 0.0f, slabDz);
                float2 param_66 = p.xy - float2(0.0f, 40.0f * slabDz);
                float param_67 = wallKey + (0.800000011920928955078125f * slabDz);
                float param_68 = _16199;
                float3 param_69;
                float2 param_70;
                float _16212 = matchArchWall(param_65, param_66, param_67, param_68, param_69, param_70);
                matchedWallPos = param_69;
                matchedWallN = param_70;
                archWallMatch = _16212;
                if (archWallMatch > 0.001000000047497451305389404296875f)
                {
                    if (slabRim > 0.5f)
                    {
                        matchedWallPos.z = here.z;
                    }
                    archWallMatch *= (1.0f - smoothstep(upLo, upHi, upCheck));
                    float _16236;
                    if (slabRim > 0.5f)
                    {
                        _16236 = 0.0f;
                    }
                    else
                    {
                        _16236 = smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, dot(here.xy - matchedWallPos.xy, matchedWallN));
                    }
                    float frontOfWall = _16236;
                    if (hasVoxels && (frontOfWall > 0.001000000047497451305389404296875f))
                    {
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
    bool _16284 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.5f);
    bool _16290;
    if (_16284)
    {
        _16290 = centre.w < 0.25f;
    }
    else
    {
        _16290 = _16284;
    }
    bool _16293 = _16290 && (onLevel2Floor < 0.25f);
    bool _16299;
    if (_16293)
    {
        _16299 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _16299 = _16293;
    }
    bool _16303 = _16299 && (riseHere > 108.0f);
    bool _16310;
    if (_16303)
    {
        float3 param_78 = here;
        _16310 = indoors(param_78) < 0.20000000298023223876953125f;
    }
    else
    {
        _16310 = _16303;
    }
    float _16311;
    if (_16310)
    {
        _16311 = (smoothstep(108.0f, 116.0f, riseHere) * smoothstep(0.319999992847442626953125f, 0.60000002384185791015625f, dot(normal, float3(0.0f, -0.866025388240814208984375f, 0.5f)))) * (1.0f - archWallMatch);
    }
    else
    {
        _16311 = 0.0f;
    }
    float highRoof = _16311;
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
    bool _16355 = (onFlatFloor > 0.5f) && worldSpaceAO;
    bool _16372;
    if (_16355)
    {
        bool _16360 = ambient_params.y > 0.001000000047497451305389404296875f;
        bool _16371;
        if (!_16360)
        {
            bool _16370;
            if (onSnow)
            {
                _16370 = ambient_contact.y > 0.0f;
            }
            else
            {
                _16370 = onSnow;
            }
            _16371 = _16370;
        }
        else
        {
            _16371 = _16360;
        }
        _16372 = _16371;
    }
    else
    {
        _16372 = _16355;
    }
    if (_16372)
    {
        float3 param_79 = here;
        wallFloor = floorWallAO(param_79);
        bool _16379 = !onSnow;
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
            occlusion *= (1.0f - ((0.4199999868869781494140625f * clamp(ambient_params.y, 0.0f, 1.0f)) * clamp(wallFloor, 0.0f, 1.35000002384185791015625f)));
        }
    }
    float simContact = 0.0f;
    float contact = 1.0f;
    if (worldSpaceAO)
    {
        bool _16413 = (((centre.w > 0.25f) || onSnow) || (onLevel2Floor > 0.5f)) || (onRaisedFloor > 0.5f);
        bool _16433;
        if (_16413)
        {
            bool _16418 = ambient_contact.y > 0.0f;
            bool _16432;
            if (!_16418)
            {
                bool _16425 = (!onSnow) && hasVoxels;
                bool _16431;
                if (_16425)
                {
                    _16431 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _16431 = _16425;
                }
                _16432 = _16431;
            }
            else
            {
                _16432 = _16418;
            }
            _16433 = _16432;
        }
        else
        {
            _16433 = _16413;
        }
        if (_16433)
        {
            float3 param_80 = here - snowOffset;
            simContact = simFootAO(param_80);
            if (hasVoxels)
            {
                int levelRow = (onLevel2Floor > 0.5f) ? candUpperRow : 0;
                float voxelContact = 0.0f;
                float3 param_81 = here;
                float param_82 = simContact;
                int param_83 = levelRow;
                int2 param_84 = vSize;
                float param_85;
                float _16460 = voxelGroundAO(param_81, param_82, param_83, param_84, param_85);
                voxelContact = param_85;
                float voxelHemi = _16460;
                float borderDist = min(min(here.x, lotSz.x - here.x), min(here.y, lotSz.y - here.y));
                if ((onLevel2Floor <= 0.5f) && (borderDist < 0.3499999940395355224609375f))
                {
                    float wOff = 1.0f - smoothstep(-0.0500000007450580596923828125f, 0.3499999940395355224609375f, borderDist);
                    float offContact = 0.0f;
                    float3 param_86 = here;
                    float param_87 = scale;
                    float param_88;
                    float _16498 = offLotGroundAO(param_86, param_87, param_88);
                    offContact = param_88;
                    float offHemi = _16498;
                    voxelContact = max(voxelContact, offContact * wOff);
                    voxelHemi = max(voxelHemi, offHemi * wOff);
                }
                bool _16511 = !onSnow;
                bool _16517;
                if (_16511)
                {
                    _16517 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _16517 = _16511;
                }
                if (_16517)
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
                    uint _16566_dummy_parameter;
                    int2 footSize = int2(spvTextureSize(footMap, uint(0), _16566_dummy_parameter));
                    float2 invFootSize = 1.0f.xx / float2(footSize);
                    float2 at = (here.xy + ambient_frame.w.xx) * detail;
                    float best_1 = 0.0f;
                    float sum = 0.0f;
                    int2 base = int2(floor(at - 1.5f.xx));
                    float _16679;
                    float _16687;
                    float _16695;
                    int2 _16714;
                    int2 _16720;
                    for (int qy = 0; qy < 4; qy += 2)
                    {
                        for (int qx = 0; qx < 4; qx += 2)
                        {
                            int2 qb = base + int2(qx, qy);
                            bool _16614 = (qb.x + 1) < 0;
                            bool _16622;
                            if (!_16614)
                            {
                                _16622 = (qb.y + 1) < 0;
                            }
                            else
                            {
                                _16622 = _16614;
                            }
                            bool _16631;
                            if (!_16622)
                            {
                                _16631 = qb.x >= footSize.x;
                            }
                            else
                            {
                                _16631 = _16622;
                            }
                            bool _16640;
                            if (!_16631)
                            {
                                _16640 = qb.y >= footSize.y;
                            }
                            else
                            {
                                _16640 = _16631;
                            }
                            if (_16640)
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
                                    _16679 = g.x;
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _16687 = g.y;
                                    }
                                    else
                                    {
                                        if (k == 2)
                                        {
                                            _16695 = g.z;
                                        }
                                        else
                                        {
                                            _16695 = g.w;
                                        }
                                        _16687 = _16695;
                                    }
                                    _16679 = _16687;
                                }
                                float stored = _16679;
                                if (stored >= 1.0f)
                                {
                                    continue;
                                }
                                if (k == 0)
                                {
                                    _16714 = int2(0, 1);
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _16720 = int2(1, 1);
                                    }
                                    else
                                    {
                                        bool2 _16726 = (k == 2).xx;
                                        _16720 = int2(_16726.x ? int2(1, 0).x : int2(0, 0).x, _16726.y ? int2(1, 0).y : int2(0, 0).y);
                                    }
                                    _16714 = _16720;
                                }
                                int2 qo = _16714;
                                int2 texel = qb + qo;
                                bool _16736 = any(bool2(texel.x < int2(0, 0).x, texel.y < int2(0, 0).y));
                                bool _16744;
                                if (!_16736)
                                {
                                    _16744 = any(bool2(texel.x >= footSize.x, texel.y >= footSize.y));
                                }
                                else
                                {
                                    _16744 = _16736;
                                }
                                if (_16744)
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
                    float feet = max(clamp((0.819999992847442626953125f * best_1) + (0.0350000001490116119384765625f * sum), 0.0f, 1.0f), simContact);
                    uint _16802_dummy_parameter;
                    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _16802_dummy_parameter)));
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
        bool _16844 = onGround > 0.0f;
        bool _16850;
        if (_16844)
        {
            _16850 = ambient_contact.y > 0.0f;
        }
        else
        {
            _16850 = _16844;
        }
        if (_16850)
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
                    bool _16917 = any(bool2(samplePixel_1.x < 0.0f.xx.x, samplePixel_1.y < 0.0f.xx.y));
                    bool _16926;
                    if (!_16917)
                    {
                        _16926 = samplePixel_1.x >= ambient_extent.x;
                    }
                    else
                    {
                        _16926 = _16917;
                    }
                    bool _16935;
                    if (!_16926)
                    {
                        _16935 = samplePixel_1.y >= ambient_extent.y;
                    }
                    else
                    {
                        _16935 = _16926;
                    }
                    if (_16935)
                    {
                        break;
                    }
                    float2 param_89 = samplePixel_1;
                    float4 q = positionAt(param_89);
                    if (q.w > 0.75f)
                    {
                        continue;
                    }
                    float2 param_90 = samplePixel_1;
                    float param_91 = q.z;
                    float rise = riseAt(param_90, param_91);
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
    float2 _17041;
    if (length(nLot.xy) > 0.1500000059604644775390625f)
    {
        _17041 = normalize(nLot.xy);
    }
    else
    {
        _17041 = 0.0f.xx;
    }
    float2 horizN = _17041;
    float gableWall = 0.0f;
    bool _17058 = ((worldSpaceAO && (!onSnow)) && hasVertGrad) && (archWallMatch < 0.9900000095367431640625f);
    bool _17064;
    if (_17058)
    {
        _17064 = centre.w < 0.25f;
    }
    else
    {
        _17064 = _17058;
    }
    bool _17073 = ((_17064 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f);
    bool _17079;
    if (_17073)
    {
        _17079 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _17079 = _17073;
    }
    bool _17083 = _17079 && (riseHere > 102.0f);
    bool _17090;
    if (_17083)
    {
        float2 param_92 = here.xy;
        _17090 = onActiveLot(param_92);
    }
    else
    {
        _17090 = _17083;
    }
    bool _17097;
    if (_17090)
    {
        float3 param_93 = here;
        _17097 = indoors(param_93) < 0.20000000298023223876953125f;
    }
    else
    {
        _17097 = _17090;
    }
    if (_17097)
    {
        float upAbs = abs(nUp);
        bool _17104 = upAbs < 0.319999992847442626953125f;
        bool _17111;
        if (_17104)
        {
            _17111 = length(nLot.xy) > 0.5f;
        }
        else
        {
            _17111 = _17104;
        }
        if (_17111)
        {
            gableWall = (smoothstep(102.0f, 112.0f, riseHere) * (1.0f - smoothstep(0.180000007152557373046875f, 0.319999992847442626953125f, upAbs))) * (1.0f - archWallMatch);
            if (hasVoxels && (gableWall > 0.001000000047497451305389404296875f))
            {
                float3 param_94 = here;
                int2 param_95 = vSize;
                int param_96 = vHalfH;
                float param_97 = vTopMarginHalf;
                int2 param_98 = vSliceMax;
                float2 param_99 = lotSz;
                float param_100 = 0.1599999964237213134765625f;
                float gHull = dualViewHullSolid(param_94, param_95, param_96, param_97, param_98, param_99, param_100);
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
        float3 param_101 = hereSurf + float3(insideOffset, 0.0f);
        inside = indoors(param_101);
    }
    float2 param_102 = hereSurf.xy;
    float param_103 = hereSurf.z;
    float hereRelZ = hereSurf.z - terrainBaseAt(param_102, param_103);
    float vertSkyLift = 1.0f;
    bool _17301 = ((isVertical > 0.00999999977648258209228515625f) && (!onSnow)) && (onDynamicSim < 0.5f);
    bool _17307;
    if (_17301)
    {
        _17307 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17307 = _17301;
    }
    if (_17307)
    {
        float3 _17317;
        if ((centre.w < 0.25f) && (!worldSpaceAO))
        {
            float2 param_104 = p.xy;
            float param_105 = pSmooth.z / 27.7128124237060546875f;
            bool param_106 = false;
            float2 param_107 = ambient_frame.xy;
            _17317 = lotPoint(param_104, param_105, param_106, param_107);
        }
        else
        {
            _17317 = hereSurf;
        }
        float3 hereWall = _17317;
        float2 param_108 = hereWall.xy;
        float param_109 = hereWall.z;
        float wallRelZ = hereWall.z - terrainBaseAt(param_108, param_109);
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
        float _17417;
        if (worldSpaceAO)
        {
            float3 param_110 = hereWall;
            float2 param_111 = horizN;
            _17417 = wallCornerAO(param_110, param_111);
        }
        else
        {
            _17417 = 0.0f;
        }
        float cornerOcc = _17417;
        float cornerAO = 1.0f - ((0.3400000035762786865234375f * aoStr) * cornerOcc);
        float wallFloorZ = (hereWall.z - wallRelZ) + (storyIdx * 2.9500000476837158203125f);
        float _17445;
        if (hasVoxels && worldSpaceAO)
        {
            float3 param_112 = hereWall;
            float2 param_113 = horizN;
            float param_114 = wallFloorZ;
            int2 param_115 = vSize;
            int param_116 = vHalfH;
            float param_117 = vTopMarginHalf;
            int2 param_118 = vSliceMax;
            float2 param_119 = lotSz;
            _17445 = voxelWallAO(param_112, param_113, param_114, param_115, param_116, param_117, param_118, param_119) * (1.0f - (0.7200000286102294921875f * cornerOcc));
        }
        else
        {
            _17445 = 0.0f;
        }
        float staticWallOcc = _17445;
        float _17473;
        if (worldSpaceAO)
        {
            float3 param_120 = hereWall;
            float2 param_121 = horizN;
            _17473 = simWallProximityAO(param_120, param_121) * (1.0f - (0.64999997615814208984375f * cornerOcc));
        }
        else
        {
            _17473 = 0.0f;
        }
        float simWallOcc = _17473;
        float combinedWallOcc = max(staticWallOcc, simWallOcc);
        float vWallOcc = staticWallOcc + ((combinedWallOcc - staticWallOcc) * 0.5f);
        float vWallAO = 1.0f - ((0.439999997615814208984375f * aoStr) * vWallOcc);
        occlusion = lerp(occlusion, 1.0f, (0.7200000286102294921875f * isVertical) * cornerOcc);
        occlusion = max(((occlusion * baseAO) * cornerAO) * vWallAO, 0.2199999988079071044921875f);
    }
    float isObjectSprite = (((float(centre.w < 0.25f) * (1.0f - onFlatFloor)) * (1.0f - isVertical)) * (1.0f - roofCalm)) * (1.0f - onDynamicSim);
    bool _17541 = ((!onSnow) && (isObjectSprite > 0.00999999977648258209228515625f)) && worldSpaceAO;
    bool _17547;
    if (_17541)
    {
        _17547 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17547 = _17541;
    }
    if (_17547)
    {
        float aoParam = clamp(ambient_params.y, 0.0f, 1.0f);
        uint _17558_dummy_parameter;
        float _17561;
        if (int2(spvTextureSize(objectAoMap, uint(0), _17558_dummy_parameter)).x > 1)
        {
            _17561 = (1.0f - objectAoMap.Load(int3(int2(gl_FragCoord.xy), 0)).x) * isObjectSprite;
        }
        else
        {
            _17561 = 0.0f;
        }
        float creviceOcc = _17561;
        float2 fineScene = (pixel - ambient_view.xy) / max(scale, 0.25f).xx;
        float2 param_122 = fineScene;
        float param_123 = pSmooth.z / 27.7128124237060546875f;
        bool param_124 = false;
        float2 param_125 = ambient_frame.xy;
        float3 hereObj = lotPoint(param_122, param_123, param_124, param_125);
        float2 param_126 = hereObj.xy;
        float param_127 = hereObj.z;
        float hereObjRelZ = hereObj.z - terrainBaseAt(param_126, param_127);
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
            bool _17661;
            if (hasVoxels)
            {
                _17661 = all(bool2(hereObj.xy.x >= 0.0f.xx.x, hereObj.xy.y >= 0.0f.xx.y));
            }
            else
            {
                _17661 = hasVoxels;
            }
            bool _17669;
            if (_17661)
            {
                _17669 = all(bool2(hereObj.xy.x < lotSz.x, hereObj.xy.y < lotSz.y));
            }
            else
            {
                _17669 = _17661;
            }
            if (_17669)
            {
                float2 param_128 = hereObj.xy;
                int param_129 = spriteRow;
                int2 param_130 = vSize;
                float3 selfGround = sampleBakedGroundAO(param_128, param_129, param_130);
                selfBase = clamp((0.23999999463558197021484375f + (selfGround.x * 0.579999983310699462890625f)) + (selfGround.y * 0.36000001430511474609375f), 0.0f, 1.0f);
            }
            float rootFade = 1.0f - smoothstep(0.0199999995529651641845703125f, 0.2599999904632568359375f, storySpriteZ);
            worldSpriteOcc += ((0.25f * selfBase) * rootFade);
        }
        float3 param_131 = hereObj;
        int param_132 = spriteRow;
        float param_133 = storySpriteZ;
        float wallCrevice = spriteWallProximityAO(param_131, param_132, param_133) * (1.0f - smoothstep(2.599999904632568359375f, 2.9500000476837158203125f, storySpriteZ));
        worldSpriteOcc += (0.25f * wallCrevice);
        worldSpriteOcc = clamp(worldSpriteOcc, 0.0f, 0.439999997615814208984375f) * isObjectSprite;
        float combinedObjOcc = 1.0f - ((1.0f - creviceOcc) * (1.0f - (worldSpriteOcc * (1.0f - (0.449999988079071044921875f * creviceOcc)))));
        occlusion = max(occlusion * (1.0f - (aoParam * combinedObjOcc)), 0.2199999988079071044921875f);
    }
    float lit = 1.0f;
    float litColumn = 1.0f;
    float litShell = 1.0f;
    float window = 0.0f;
    bool _17744 = ambient_sunLot.w > 0.0f;
    bool _17750;
    if (_17744)
    {
        _17750 = ambient_params.z > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17750 = _17744;
    }
    bool _17759;
    if (_17750)
    {
        uint _17756_dummy_parameter;
        _17759 = int2(spvTextureSize(sunShadowMap, uint(0), _17756_dummy_parameter)).x > 1;
    }
    else
    {
        _17759 = _17750;
    }
    if (_17759)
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
    float3 _17855;
    if (centre.w > 0.25f)
    {
        _17855 = nSurf;
    }
    else
    {
        _17855 = normalize(lerp(spriteLampNormal, nSurf, onLevel2Floor.xxx));
    }
    float3 lampNormal = _17855;
    bool _17868 = lampCount > 0;
    bool _17874;
    if (_17868)
    {
        _17874 = centre.w > 0.25f;
    }
    else
    {
        _17874 = _17868;
    }
    if ((_17874 && (!builtMeshFace)) && (onGround > 0.5f))
    {
        float2 param_134 = pixel;
        float3 param_135 = lampNormal;
        lampNormal = groundLampNormal(param_134, param_135);
    }
    float fireGainEst = ambient_lamp.z * lerp(2.349999904632568359375f, 1.14999997615814208984375f, smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, ambient_lamp.z));
    bool _17898 = lampCount > 0;
    bool _17911;
    if (_17898)
    {
        bool _17903 = ambient_lamp.z > 0.001000000047497451305389404296875f;
        bool _17910;
        if (!_17903)
        {
            _17910 = ambient_extent.z > 5.5f;
        }
        else
        {
            _17910 = _17903;
        }
        _17911 = _17910;
    }
    else
    {
        _17911 = _17898;
    }
    if (_17911)
    {
        float _18005;
        float _18061;
        float _18111;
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
                _18005 = reach * (1.41999995708465576171875f + (0.07999999821186065673828125f * flicker01));
            }
            else
            {
                _18005 = reach * 1.35000002384185791015625f;
            }
            float lampReach = _18005;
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
                _18061 = clamp((dot(lampNormal, direction_2) * 0.64999997615814208984375f) + 0.3499999940395355224609375f, 0.0f, 1.0f);
            }
            else
            {
                _18061 = clamp((dot(lampNormal, direction_2) * 0.7200000286102294921875f) + 0.2800000011920928955078125f, 0.0f, 1.0f);
            }
            float facing = _18061;
            float indoorFill = (onDynamicSim * inside) * (isFire ? 0.25f : 0.550000011920928955078125f);
            facing = lerp(facing, 1.0f, max(nearBulb, indoorFill));
            float rawContrib = ((strength * flicker) * falloff_1) * facing;
            if (rawContrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            bool _18106 = ambient_extent.z < 0.5f;
            bool _18122;
            if (_18106)
            {
                if (isFire)
                {
                    _18111 = fireGainEst;
                }
                else
                {
                    _18111 = ambient_lamp.z;
                }
                _18122 = (rawContrib * _18111) < 0.0005000000237487256526947021484375f;
            }
            else
            {
                _18122 = _18106;
            }
            if (_18122)
            {
                continue;
            }
            float3 lampLot = 0.0f.xxx;
            float sameSide = 1.0f;
            if (sides)
            {
                float2 param_136 = lamp.xy;
                float param_137 = lamp.z;
                bool param_138 = false;
                float2 param_139 = ambient_frame.xy;
                lampLot = lotPoint(param_136, param_137, param_138, param_139);
                float3 param_140 = lampLot;
                bool _18146 = indoors(param_140) > 0.25f;
                bool _18166;
                if (_18146)
                {
                    bool _18150 = roofCalm > 0.20000000298023223876953125f;
                    bool _18165;
                    if (!_18150)
                    {
                        bool _18155 = inside < 0.25f;
                        bool _18164;
                        if (_18155)
                        {
                            _18164 = hereSurf.z > (lampLot.z + 1.0f);
                        }
                        else
                        {
                            _18164 = _18155;
                        }
                        _18165 = _18164;
                    }
                    else
                    {
                        _18165 = _18150;
                    }
                    _18166 = _18165;
                }
                else
                {
                    _18166 = _18146;
                }
                if (_18166)
                {
                    continue;
                }
                float3 param_141 = hereSurf;
                float3 param_142 = lampLot;
                float param_143 = onFlatFloor;
                sameSide = lampFloorVis(param_141, param_142, param_143);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
                float3 param_144 = hereSurf;
                float3 param_145 = lampLot;
                float param_146 = onFlatFloor;
                float2 param_147 = horizN;
                sameSide *= lampWallVis(param_144, param_145, param_146, param_147);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
            }
            bool3 _18201 = isFire.xxx;
            roomGlow += (float3(_18201.x ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).x : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).x, _18201.y ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).y : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).y, _18201.z ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).z : float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f).z) * ((((strength * win) * win) * sameSide) * smoothstep(0.00120000005699694156646728515625f, 0.008000000379979610443115234375f, rawContrib * sameSide)));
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
                float3 param_148 = hereSurf;
                float3 param_149 = snowOffset;
                float3 param_150 = lampLot;
                float param_151 = onFlatFloor;
                float param_152 = isVertical;
                float param_153 = nUp;
                float2 param_154 = lerp(horizN, 0.0f.xx, onDynamicSim.xx);
                bool param_155 = isFire;
                float param_156 = onDynamicSim;
                open = lampMarch(param_148, param_149, param_150, param_151, param_152, param_153, param_154, param_155, param_156);
            }
            else
            {
                for (int i_2 = 1; i_2 < 16; i_2++)
                {
                    float t_2 = ((float(i_2) - 0.5f) / 16.0f) * _distance_1;
                    bool _18291;
                    if (isFire)
                    {
                        _18291 = (_distance_1 - t_2) < 22.0f;
                    }
                    else
                    {
                        _18291 = isFire;
                    }
                    if (_18291)
                    {
                        continue;
                    }
                    float3 q_1 = pLamp + (direction_2 * t_2);
                    float2 samplePixel_2 = ambient_view.xy + (q_1.xy * scale);
                    bool _18312 = any(bool2(samplePixel_2.x < 0.0f.xx.x, samplePixel_2.y < 0.0f.xx.y));
                    bool _18321;
                    if (!_18312)
                    {
                        _18321 = samplePixel_2.x >= ambient_extent.x;
                    }
                    else
                    {
                        _18321 = _18312;
                    }
                    bool _18330;
                    if (!_18321)
                    {
                        _18330 = samplePixel_2.y >= ambient_extent.y;
                    }
                    else
                    {
                        _18330 = _18321;
                    }
                    if (_18330)
                    {
                        break;
                    }
                    float2 param_157 = samplePixel_2;
                    float4 samplePos_1 = positionAt(param_157);
                    float sampleZ = samplePos_1.z;
                    bool _18343 = samplePos_1.w > 0.25f;
                    bool _18349;
                    if (_18343)
                    {
                        _18349 = samplePos_1.w < 0.75f;
                    }
                    else
                    {
                        _18349 = _18343;
                    }
                    if (_18349)
                    {
                        float2 param_158 = samplePos_1.xy;
                        float param_159 = samplePos_1.z / 27.7128124237060546875f;
                        bool param_160 = true;
                        float2 param_161 = ambient_frame.xy;
                        float3 sampleLot = lotPoint(param_158, param_159, param_160, param_161);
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
                float3 coreLampCol = lerp(float3(1.10000002384185791015625f, 0.959999978542327880859375f, 0.7799999713897705078125f), float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f), smoothstep(0.0500000007450580596923828125f, 0.4799999892711639404296875f, normD).xxx);
                lampLight += (coreLampCol * ((((strength * falloff_1) * facing) * open) * sameSide));
            }
        }
    }
    float nightFactor = clamp(ambient_weather.w, 0.0f, 1.0f);
    float lowSun = 1.0f - smoothstep(0.119999997317790985107421875f, 0.519999980926513671875f, ambient_sunLot.z);
    float _18465;
    if (ambient_tone.w >= 0.0f)
    {
        _18465 = clamp(ambient_tone.w, 0.0f, 1.0f);
    }
    else
    {
        _18465 = 0.5f + (0.449999988079071044921875f * lowSun);
    }
    float dayProgress = _18465;
    float param_162 = dayProgress;
    float3 param_163;
    float3 param_164;
    float3 param_165;
    dayPalette(param_162, param_163, param_164, param_165);
    float3 warmSun = param_163;
    float3 coolShade = param_164;
    float3 dayWindowColor = param_165;
    float3 moonWindowColor = float3(0.680000007152557373046875f, 0.819999992847442626953125f, 1.17999994754791259765625f);
    float3 windowColor = lerp(dayWindowColor, moonWindowColor, smoothstep(0.550000011920928955078125f, 0.89999997615814208984375f, nightFactor).xxx);
    float fireBoost = lerp(2.349999904632568359375f, 1.14999997615814208984375f, smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, ambient_lamp.z));
    float3 param_166 = lampLight * ambient_lamp.z;
    float param_167 = -lift.z;
    float3 lamps = snowLampLight(param_166, param_167);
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
    float _18601;
    if (runScreenGTAO || hasObjectGTAO)
    {
        _18601 = lerp(1.0f, smoothstep(-0.4199999868869781494140625f, 0.519999980926513671875f, dot(bentNormal, sunViewDir)), 0.4199999868869781494140625f * isObjectSprite);
    }
    else
    {
        _18601 = 1.0f;
    }
    float bentSunOcc = _18601;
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
    float3 surfaceColor = 0.3499999940395355224609375f.xxx;
    float3 bounceAlbedo = 0.2800000011920928955078125f.xxx;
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
        float param_168 = occlusion;
        float3 param_169 = bounceAlbedo;
        _18796 = lerp(occlusion.xxx, multiBounceAO(param_168, param_169), lerp(0.63999998569488525390625f, 0.2599999904632568359375f, isObjectSprite).xxx);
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
        float3 param_170 = hereSurf;
        float2 param_171 = horizN;
        float2 param_172 = nLot.xy;
        float param_173 = isVertical;
        float param_174 = onFlatFloor;
        float param_175 = onDynamicSim;
        int param_176 = storiesCount;
        _18829 = gatherRoomBounceGI(param_170, param_171, param_172, param_173, param_174, param_175, param_176);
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
    float _19116;
    if (ambient_skyExtra.x > 0.5f)
    {
        _19116 = 0.0f;
    }
    else
    {
        _19116 = ambient_weather.y * outdoor;
    }
    float rawWet = _19116;
    bool _19127 = rawWet > 0.0f;
    bool _19133;
    if (_19127)
    {
        _19133 = ambient_clouds.y > 0.5f;
    }
    else
    {
        _19133 = _19127;
    }
    bool _19139;
    if (_19133)
    {
        _19139 = centre.w > 0.25f;
    }
    else
    {
        _19139 = _19133;
    }
    bool _19142 = _19139 && (onGround > 0.5f);
    bool _19149;
    if (_19142)
    {
        float2 param_177 = here.xy;
        _19149 = pavedGround(param_177);
    }
    else
    {
        _19149 = _19142;
    }
    bool wetPaving = _19149;
    float reflectedWindow = 0.0f;
    float2 spill = 0.0f.xx;
    bool _19162 = (((builtKind < 2) && (onDynamicSim < 0.5f)) && (roofCalm < 0.5f)) && (nightFactor > 0.0500000007450580596923828125f);
    bool _19168;
    if (_19162)
    {
        _19168 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _19168 = _19162;
    }
    if (_19168 && (lampCount > 0))
    {
        if (onGround > 0.5f)
        {
            float3 param_178 = hereSurf;
            bool param_179 = wetPaving;
            float param_180;
            float2 _19183 = windowGroundLight(param_178, param_179, param_180);
            reflectedWindow = param_180;
            spill = _19183;
            float3 spillColor = lerp(float3(1.0f, 0.64999997615814208984375f, 0.300000011920928955078125f), float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f), spill.y.xxx);
            light += (spillColor * (((lerp(0.449999988079071044921875f, 1.0f, occlusion) * 0.86000001430511474609375f) * nightFactor) * spill.x));
        }
        else
        {
            if ((((ambient_clouds.y > 0.5f) && (builtKind == 0)) && (onFlatFloor < 0.5f)) && (riseHere > 8.0f))
            {
                float3 param_181 = hereSurf;
                int2 param_182 = fullPx;
                int2 param_183 = limitPx;
                float rim = windowRim(param_181, param_182, param_183);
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
    float3 param_184 = here;
    float wet = rawWet * architecturalExposure(param_184);
    float standing = 0.0f;
    if (rawWet > 0.0f)
    {
        bool _19293 = centre.w < 0.25f;
        bool _19299;
        if (_19293)
        {
            _19299 = ambient_sunLot.w > 0.0f;
        }
        else
        {
            _19299 = _19293;
        }
        bool _19311;
        if (_19299)
        {
            float2 param_185 = pixel;
            float3 param_186 = p;
            float3 param_187 = here;
            float3 param_188 = nSurf;
            _19311 = isRainRoofPixel(param_185, param_186, param_187, param_188);
        }
        else
        {
            _19311 = _19299;
        }
        bool onRoof = _19311;
        if (onRoof)
        {
            float3 param_189 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
            float roofWet = rawWet * architecturalExposure(param_189);
            float2 param_190 = here.xy;
            float2 source = lotSource(param_190);
            float2 a = mul(source, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
            float2 b = mul(source, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
            float2 param_191 = (a / 1.89999997615814208984375f.xx) + 5.30000019073486328125f.xx;
            float2 param_192 = (b / 0.85000002384185791015625f.xx) + 19.700000762939453125f.xx;
            float2 param_193 = float2((source.x * 2.599999904632568359375f) + (here.z * 0.4000000059604644775390625f), (source.y * 2.599999904632568359375f) - (here.z * 0.4000000059604644775390625f));
            float roofField = ((0.550000011920928955078125f * smoothNoise(param_191)) + (0.300000011920928955078125f * smoothNoise(param_192))) + (0.1500000059604644775390625f * smoothNoise(param_193));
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
                    float2 param_194 = here.xy;
                    float2 source_1 = lotSource(param_194);
                    float2 a_1 = mul(source_1, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
                    float2 b_1 = mul(source_1, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
                    float2 c = mul(source_1, float2x2(float2(-0.60000002384185791015625f, 0.800000011920928955078125f), float2(-0.800000011920928955078125f, -0.60000002384185791015625f)));
                    float2 param_195 = a_1 / 2.400000095367431640625f.xx;
                    float2 param_196 = (b_1 / 1.14999997615814208984375f.xx) + 13.0f.xx;
                    float2 param_197 = (c / 0.550000011920928955078125f.xx) + 29.0f.xx;
                    float field = ((0.519999980926513671875f * smoothNoise(param_195)) + (0.3300000131130218505859375f * smoothNoise(param_196))) + (0.1500000059604644775390625f * smoothNoise(param_197));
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
                        float2 param_198 = here.xy;
                        float3 param_199 = surfaceColor;
                        float param_200 = (reflectedWindow * nightFactor) * standing;
                        light += wetWindowLight(param_198, param_199, param_200);
                    }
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
        float4 _19654;
        if (built_1.w > 0.100000001490116119384765625f)
        {
            _19654 = float4(built_1.xyz, 1.0f);
        }
        else
        {
            _19654 = float4(0.119999997317790985107421875f, 0.119999997317790985107421875f, 0.119999997317790985107421875f, 1.0f);
        }
        color = _19654;
        return;
    }
    if (mode > 14.5f)
    {
        color = float4(clamp((roomBounceGI * 1.7999999523162841796875f) + ((mbOcc - occlusion.xxx) * 1.39999997615814208984375f), 0.0f.xxx, 1.0f.xxx), 1.0f);
        return;
    }
    if (mode > 13.5f)
    {
        uint _19697_dummy_parameter;
        int2 oSize = int2(spvTextureSize(voxelMap, uint(0), _19697_dummy_parameter));
        float2 lotSz_1 = max(ambient_drift.zw, 1.0f.xx);
        float gDepth = groundMap.Sample(_groundMap_sampler, pixel / ambient_extent.xy).x;
        float3 _19715;
        if (gDepth < 0.99989998340606689453125f)
        {
            float2 param_201 = p.xy;
            float param_202 = (0.62000000476837158203125f - gDepth) / 0.0030000000260770320892333984375f;
            bool param_203 = true;
            float2 param_204 = ambient_frame.xy;
            _19715 = lotPoint(param_201, param_202, param_203, param_204);
        }
        else
        {
            _19715 = here;
        }
        float3 rayBase = _19715;
        bool _19738 = frac(rayBase.x) < 0.039999999105930328369140625f;
        bool _19746;
        if (!_19738)
        {
            _19746 = frac(rayBase.y) < 0.039999999105930328369140625f;
        }
        else
        {
            _19746 = _19738;
        }
        float gridLine = _19746 ? 1.14999997615814208984375f : 1.0f;
        float3 litGround = float3(0.4600000083446502685546875f, 0.5f, 0.439999997615814208984375f) * gridLine;
        float3 shadowGround = float3(0.0599999986588954925537109375f, 0.07999999821186065673828125f, 0.14000000059604644775390625f) * gridLine;
        float3 baseCol_1 = lerp(shadowGround, litGround, clamp(lit, 0.0f, 1.0f).xxx);
        bool _19765 = oSize.x > 1;
        bool _19771;
        if (_19765)
        {
            _19771 = ambient_shadowView.w > 0.5f;
        }
        else
        {
            _19771 = _19765;
        }
        if (_19771)
        {
            uint _19777_dummy_parameter;
            float2 wSize_1 = float2(int2(spvTextureSize(worldDepthMap, uint(0), _19777_dummy_parameter)));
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
                    float3 param_205 = q_2;
                    int2 param_206 = oSize;
                    float2 param_207 = lotSz_1;
                    float2 param_208 = 0.0f.xx;
                    float param_209 = 0.0f;
                    float oOcc = dualViewHullAt(param_205, param_206, param_207, param_208, param_209);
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
                bool3 _19905 = hit.xxx;
                color = float4(float3(_19905.x ? hitCol.x : float3(0.85000002384185791015625f, 0.20000000298023223876953125f, 0.449999988079071044921875f).x, _19905.y ? hitCol.y : float3(0.85000002384185791015625f, 0.20000000298023223876953125f, 0.449999988079071044921875f).y, _19905.z ? hitCol.z : float3(0.85000002384185791015625f, 0.20000000298023223876953125f, 0.449999988079071044921875f).z), 1.0f);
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
        color = float4(0.0f, spill.x, spill.y, 1.0f);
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
        int2 param_210 = dbgCell;
        float param_211 = here.z;
        float param_212 = here.z;
        float param_213 = 0.1500000059604644775390625f;
        int dbgRow = storyRowAt(param_210, param_211, param_212, param_213);
        int2 param_214 = dbgCell;
        int param_215 = 0;
        int param_216 = dbgRow;
        int cellMask = maskCatAt(param_214, param_215, param_216);
        int2 param_217 = dbgCell;
        int param_218 = 4;
        int param_219 = dbgRow;
        color = float4(window, (((cellMask & 1) | (maskCatAt(param_217, param_218, param_219) & 192)) != 0) ? 0.60000002384185791015625f : 0.0f, inside * 0.5f, 1.0f);
        return;
    }
    if (mode > 9.5f)
    {
        color = float4(litColumn, lit, litShell, 1.0f);
        return;
    }
    if (mode > 8.5f)
    {
        uint _20008_dummy_parameter;
        float2 gridSize_1 = float2(int2(spvTextureSize(heightMap, uint(0), _20008_dummy_parameter)));
        float top = (0.5f - heightMap.Sample(_heightMap_sampler, ((here.xy + ambient_frame.w.xx) * ambient_frame.z) / gridSize_1).x) * 128.0f;
        color = float4(clamp(top / 6.0f, 0.0f, 1.0f), frac(top), float(top < (-16.0f)), 1.0f);
        return;
    }
    if (mode > 7.5f)
    {
        float depth = depthMap.Load(int3(int2(pixel), 0)).x;
        float ground = groundMap.Load(int3(int2(pixel), 0)).x;
        float _20059;
        if (depth < 1.0f)
        {
            _20059 = (0.62000000476837158203125f - depth) / 0.0030000000260770320892333984375f;
        }
        else
        {
            _20059 = ((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w;
        }
        float key_1 = _20059;
        float2 param_220 = p.xy;
        float param_221 = key_1;
        bool param_222 = depth >= 1.0f;
        float2 param_223 = ambient_frame.xy;
        float3 lot = lotPoint(param_220, param_221, param_222, param_223);
        float2 grid = step(0.89999997615814208984375f.xx, frac(lot.xy));
        color = float4(grid, step(0.5f, frac(lot.z)), 1.0f);
        float4 _20101 = color;
        float3 param_224 = lot;
        float3 _20109 = lerp(_20101.xyz, float3(1.0f, 0.800000011920928955078125f, 0.20000000298023223876953125f), (0.60000002384185791015625f * indoors(param_224)).xxx);
        color.x = _20109.x;
        color.y = _20109.y;
        color.z = _20109.z;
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
        float _20162;
        if ((centre.w < 0.25f) && (ground_1 < 1.0f))
        {
            _20162 = ((0.62000000476837158203125f - depthMap.Load(int3(int2(pixel), 0)).x) - (0.62000000476837158203125f - ground_1)) / 0.0030000000260770320892333984375f;
        }
        else
        {
            _20162 = 0.0f;
        }
        float difference = _20162;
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
