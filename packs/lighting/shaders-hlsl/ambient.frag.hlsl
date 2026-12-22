static const float _11244[5] = { 0.0625f, 0.25f, 0.375f, 0.25f, 0.0625f };
static const float _11338[3] = { -8.5f, -3.5f, 2.0f };
static const float3 _11687[8] = { float3(0.2199999988079071044921875f, -0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.23000000417232513427734375f, 0.100000001490116119384765625f, 0.039999999105930328369140625f), float3(0.25f, 0.0f, 0.14000000059604644775390625f), float3(0.319999992847442626953125f, 0.0f, 0.07999999821186065673828125f), float3(0.2800000011920928955078125f, 0.0f, 0.3400000035762786865234375f), float3(0.449999988079071044921875f, 0.0f, 0.5f), float3(0.300000011920928955078125f, -0.14000000059604644775390625f, -0.2199999988079071044921875f), float3(0.300000011920928955078125f, 0.14000000059604644775390625f, -0.2199999988079071044921875f) };
static const float _11784[8] = { 1.0f, 1.0f, 0.85000002384185791015625f, 0.60000002384185791015625f, 0.7200000286102294921875f, 0.5f, 0.62000000476837158203125f, 0.62000000476837158203125f };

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
Texture2D<float4> simMaskMap : register(t10, space2);
SamplerState _simMaskMap_sampler : register(s10, space2);
Texture2D<float4> liftMap : register(t5, space2);
SamplerState _liftMap_sampler : register(s5, space2);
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
        bool _12572 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _12581;
        if (_12572)
        {
            _12581 = abs(dL2 - dR2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _12581 = _12572;
        }
        bool _12589;
        if (_12581)
        {
            _12589 = abs(dU2 - dD2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _12589 = _12581;
        }
        if (_12589)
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
    bool _12671 = bridge < 1.0f;
    bool _12679;
    if (_12671)
    {
        _12679 = (rawDepth - bridge) > 0.000349999987520277500152587890625f;
    }
    else
    {
        _12679 = _12671;
    }
    return _12679 ? bridge : rawDepth;
}

int voxelAoRows(int2 oSize)
{
    int aoSize = max(1, (oSize.x / 4));
    return max(1, (((oSize.y - oSize.x) - 256) / (512 + aoSize)));
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _425;
    if (terrain)
    {
        _425 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _425 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _425;
    float _449;
    if (terrain)
    {
        _449 = key;
    }
    else
    {
        _449 = key - (0.800000011920928955078125f * h);
    }
    float s = _449;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _756;
    if (ground < 1.0f)
    {
        _756 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _756 = -100000.0f;
    }
    return _756;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1708 = size.x <= 0.0f;
    bool _1715;
    if (!_1708)
    {
        _1715 = size.y <= 0.0f;
    }
    else
    {
        _1715 = _1708;
    }
    if (_1715)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1728;
    if (orientation == 1)
    {
        _1728 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1742;
        if (orientation == 2)
        {
            _1742 = size - _point;
        }
        else
        {
            float2 _1751;
            if (orientation == 3)
            {
                _1751 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1751 = _point;
            }
            _1742 = _1751;
        }
        _1728 = _1742;
    }
    float2 source = _1728;
    uint _1770_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1770_dummy_parameter));
    bool _1777 = mapSize.y >= (mapSize.x * 2);
    bool _1783;
    if (_1777)
    {
        _1783 = mapSize.x > 1;
    }
    else
    {
        _1783 = _1777;
    }
    int2 _1784;
    if (_1783)
    {
        _1784 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1784 = mapSize;
    }
    int2 baseSize = _1784;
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
    float2 _1573;
    if (orientation == 1)
    {
        _1573 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1587;
        if (orientation == 2)
        {
            _1587 = size - _point;
        }
        else
        {
            float2 _1596;
            if (orientation == 3)
            {
                _1596 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1596 = _point;
            }
            _1587 = _1596;
        }
        _1573 = _1587;
    }
    float2 source = _1573;
    bool _1614 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1622;
    if (!_1614)
    {
        _1622 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1622 = _1614;
    }
    if (_1622)
    {
        return fallback;
    }
    uint _1630_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1630_dummy_parameter));
    bool _1637 = mapSize.y >= (mapSize.x * 2);
    bool _1643;
    if (_1637)
    {
        _1643 = mapSize.x > 1;
    }
    else
    {
        _1643 = _1637;
    }
    int2 _1644;
    if (_1643)
    {
        _1644 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1644 = mapSize;
    }
    int2 baseSize = _1644;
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
    float _1883;
    if (slope > 0.100000001490116119384765625f)
    {
        _1883 = max(0.0f, (z - ground) / ((slope * 4.0f) / 3.0f));
    }
    else
    {
        _1883 = 0.0f;
    }
    return _1883;
}

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _791;
    if ((orient & 1) == 0)
    {
        _791 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _791 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _791;
    int margin = int(ambient_frame.w + 0.5f);
    int _812;
    if (hTiles > 0)
    {
        _812 = hTiles + (2 * margin);
    }
    else
    {
        _812 = size.x;
    }
    return _812;
}

int indoorStories()
{
    uint _830_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _830_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _921 = (row < 0) || (row >= stories);
    bool _928;
    if (!_921)
    {
        _928 = at.x < 0;
    }
    else
    {
        _928 = _921;
    }
    bool _935;
    if (!_928)
    {
        _935 = at.y < 0;
    }
    else
    {
        _935 = _928;
    }
    bool _944;
    if (!_935)
    {
        _944 = at.x >= size.x;
    }
    else
    {
        _944 = _935;
    }
    bool _952;
    if (!_944)
    {
        _952 = at.y >= bandH;
    }
    else
    {
        _952 = _944;
    }
    if (_952)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _963 = band < 0;
    bool _974;
    if (!_963)
    {
        _974 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _974 = _963;
    }
    if (_974)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _999_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _999_dummy_parameter));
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
    float _1036;
    if (code == 0)
    {
        _1036 = fallback;
    }
    else
    {
        _1036 = (ambient_contact.w + (float(row) * 2.9500000476837158203125f)) + (float(code - 1) / 8.0f);
    }
    return _1036;
}

float matchArchWall(float3 rawHere, float2 sceneXY, float rawKey, float nSurfX, out float3 outWallPos, out float2 outWallN)
{
    outWallPos = rawHere;
    outWallN = 0.0f.xx;
    uint _9250_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _9250_dummy_parameter));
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
    float _9386;
    int _9434;
    int _9441;
    int _9463;
    float _9484;
    float _9600;
    float _9621;
    float2 _9641;
    float2 _9648;
    float2 _9659;
    float2 _9675;
    float2 _9686;
    float2 _9693;
    bool _9847;
    float _10007;
    for (int cy = 0; cy <= 1; cy++)
    {
        for (int cx = 0; cx <= 1; cx++)
        {
            int2 cell = baseCell + int2(cx, cy);
            bool _9343 = cell.x < 0;
            bool _9350;
            if (!_9343)
            {
                _9350 = cell.y < 0;
            }
            else
            {
                _9350 = _9343;
            }
            bool _9359;
            if (!_9350)
            {
                _9359 = cell.x >= mSize.x;
            }
            else
            {
                _9359 = _9350;
            }
            bool _9367;
            if (!_9359)
            {
                _9367 = cell.y >= bandH;
            }
            else
            {
                _9367 = _9359;
            }
            if (_9367)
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
                _9386 = terrainBaseAt(param_11, param_12);
            }
            else
            {
                _9386 = ambient_contact.w + (float(baseCode - 1) / 8.0f);
            }
            float base0 = _9386;
            int rBase = clamp(int(floor((shifted.z - base0) / 2.9500000476837158203125f)), 0, stories - 1);
            int wBits = 0;
            for (int rOff = 0; rOff <= 2; rOff++)
            {
                if (rOff == 0)
                {
                    _9434 = rBase;
                }
                else
                {
                    if (rOff == 1)
                    {
                        _9441 = rBase - 1;
                    }
                    else
                    {
                        _9441 = rBase + 1;
                    }
                    _9434 = _9441;
                }
                int r = _9434;
                if ((r < 0) || (r >= stories))
                {
                    continue;
                }
                if (r == 0)
                {
                    _9463 = baseCode;
                }
                else
                {
                    int2 param_13 = cell;
                    int param_14 = 1;
                    int param_15 = r;
                    int2 param_16 = mSize;
                    int param_17 = bandH;
                    int param_18 = stories;
                    _9463 = maskCatFast(param_13, param_14, param_15, param_16, param_17, param_18);
                }
                int rowCode = _9463;
                if (rowCode == 0)
                {
                    _9484 = base0 + (float(r) * 2.9500000476837158203125f);
                }
                else
                {
                    _9484 = (ambient_contact.w + (float(r) * 2.9500000476837158203125f)) + (float(rowCode - 1) / 8.0f);
                }
                float floorZ = _9484;
                bool _9509 = shifted.z < (floorZ - 0.1599999964237213134765625f);
                bool _9519;
                if (!_9509)
                {
                    _9519 = shifted.z > ((floorZ + 2.9500000476837158203125f) + 0.07999999821186065673828125f);
                }
                else
                {
                    _9519 = _9509;
                }
                if (_9519)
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
                bool2 _9595 = (d <= 1).xx;
                float2 wn = float2(_9595.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _9595.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
                if (d <= 1)
                {
                    _9600 = clamp(atS.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _9600 = clamp(atS.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pS = _9600;
                if (d <= 1)
                {
                    _9621 = clamp(atR.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _9621 = clamp(atR.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pR = _9621;
                if (d == 0)
                {
                    _9641 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _9648 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _9659 = cMin;
                        }
                        else
                        {
                            _9659 = float2(cMin.x, cMax.y);
                        }
                        _9648 = _9659;
                    }
                    _9641 = _9648;
                }
                float2 segA = _9641;
                if (d == 0)
                {
                    _9675 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _9686 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _9693 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _9693 = cMax;
                        }
                        _9686 = _9693;
                    }
                    _9675 = _9686;
                }
                float2 segB = _9675;
                float2 clS = lerp(segA, segB, pS.xx);
                float2 clR = lerp(segA, segB, pR.xx);
                float dS = length(atS - clS);
                float dR = length(atR - clR);
                bool useR = (dot(atR - clR, wn) >= (-0.0199999995529651641845703125f)) && (dR < dS);
                float dist = useR ? dR : dS;
                float w = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist);
                if (w > 0.0f)
                {
                    bool2 _9757 = useR.xx;
                    float2 closest = float2(_9757.x ? clR.x : clS.x, _9757.y ? clR.y : clS.y);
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
                            _9847 = (column > 0.0f) || (column < (-1.0f));
                        }
                        else
                        {
                            _9847 = (column < 0.0f) || (column > 1.0f);
                        }
                        bestOverhangs = _9847;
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
                    bool2 _9964 = useR_1.xx;
                    float2 closest_1 = float2(_9964.x ? clR_1.x : clS_1.x, _9964.y ? clR_1.y : clS_1.y);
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
                        _10007 = (camDelta_1 < (-0.20000000298023223876953125f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f;
                    }
                    else
                    {
                        _10007 = 0.0f;
                    }
                    float endPen_1 = _10007;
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
                    bool2 _10145 = useR_2.xx;
                    float2 closest_2 = float2(_10145.x ? clR_2.x : clS_2.x, _10145.y ? clR_2.y : clS_2.y);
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
    bool _3656 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3666;
    if (!_3656)
    {
        _3666 = op0.x >= float(oSize.x);
    }
    else
    {
        _3666 = _3656;
    }
    bool _3675;
    if (!_3666)
    {
        _3675 = op0.y >= float(halfH);
    }
    else
    {
        _3675 = _3666;
    }
    if (_3675)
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
    bool _3739 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3749;
    if (!_3739)
    {
        _3749 = op1.x >= float(oSize.x);
    }
    else
    {
        _3749 = _3739;
    }
    bool _3758;
    if (!_3749)
    {
        _3758 = op1.y >= float(halfH);
    }
    else
    {
        _3758 = _3749;
    }
    if (_3758)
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
    uint _1060_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1060_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1113;
    float _1126;
    float2 _1247;
    float2 _1255;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _1113 = f.x;
        }
        else
        {
            _1113 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1126 = f.y;
        }
        else
        {
            _1126 = 1.0f - f.y;
        }
        float weight = _1113 * _1126;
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
            _1247 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _1255 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _1265 = (part == 3).xx;
                _1255 = float2(_1265.x ? (-1.0f).xx.x : 1.0f.xx.x, _1265.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _1247 = _1255;
        }
        float2 toward = _1247;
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
    float2 _2424;
    if (part == 1)
    {
        _2424 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _2430;
        if (part == 2)
        {
            _2430 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _2436 = (part == 3).xx;
            _2430 = float2(_2436.x ? (-1.0f).xx.x : 1.0f.xx.x, _2436.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _2424 = _2430;
    }
    float2 toward = _2424;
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
    uint _8637_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _8637_dummy_parameter)));
    float occ = 0.0f;
    float _8651;
    float _8659;
    float _8668;
    int2 _8766;
    int2 _8772;
    float2 _8785;
    float2 _8794;
    float2 _8803;
    float2 _8844;
    float2 _8853;
    float2 _8862;
    for (int d = 0; d < 4; d++)
    {
        if (d == 0)
        {
            _8651 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _8659 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _8668 = u.y;
                }
                else
                {
                    _8668 = 1.0f - u.y;
                }
                _8659 = _8668;
            }
            _8651 = _8659;
        }
        float dist = _8651;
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
                _8766 = int2(-1, 0);
            }
            else
            {
                if (d == 1)
                {
                    _8772 = int2(1, 0);
                }
                else
                {
                    bool2 _8778 = (d == 2).xx;
                    _8772 = int2(_8778.x ? int2(0, -1).x : int2(0, 1).x, _8778.y ? int2(0, -1).y : int2(0, 1).y);
                }
                _8766 = _8772;
            }
            int2 _step = _8766;
            if (d == 0)
            {
                _8785 = float2(0.9900000095367431640625f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _8794 = float2(0.00999999977648258209228515625f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _8803 = float2(u.x, 0.9900000095367431640625f);
                    }
                    else
                    {
                        _8803 = float2(u.x, 0.00999999977648258209228515625f);
                    }
                    _8794 = _8803;
                }
                _8785 = _8794;
            }
            float2 nbrU = _8785;
            int2 param_13 = cell + _step;
            int param_14 = row;
            float2 param_15 = nbrU;
            int rNbr = effectiveRoomAt(param_13, param_14, param_15);
            bool _8828 = rHere == rNbr;
            bool _8837;
            if (!_8828)
            {
                _8837 = (rHere == 0) && (rNbr == 0);
            }
            else
            {
                _8837 = _8828;
            }
            if (_8837)
            {
                continue;
            }
            if (d == 0)
            {
                _8844 = float2(0.0f, u.y);
            }
            else
            {
                if (d == 1)
                {
                    _8853 = float2(1.0f, u.y);
                }
                else
                {
                    if (d == 2)
                    {
                        _8862 = float2(u.x, 0.0f);
                    }
                    else
                    {
                        _8862 = float2(u.x, 1.0f);
                    }
                    _8853 = _8862;
                }
                _8844 = _8853;
            }
            float2 edgeLocal = _8844;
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
                float _9141;
                if (part <= 2)
                {
                    _9141 = abs(u.x - u.y) * 0.707106769084930419921875f;
                }
                else
                {
                    _9141 = abs((u.x + u.y) - 1.0f) * 0.707106769084930419921875f;
                }
                float dist_5 = _9141;
                if (dist_5 < 0.560000002384185791015625f)
                {
                    float2 _9168;
                    if (part <= 2)
                    {
                        _9168 = (0.5f * (u.x + u.y)).xx;
                    }
                    else
                    {
                        _9168 = float2(0.5f * ((u.x - u.y) + 1.0f), 0.5f * ((u.y - u.x) + 1.0f));
                    }
                    float2 edgeLocal_1 = _9168;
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
    bool _10926 = p.x < (-0.5f);
    bool _10933;
    if (!_10926)
    {
        _10933 = p.y < (-0.5f);
    }
    else
    {
        _10933 = _10926;
    }
    bool _10942;
    if (!_10933)
    {
        _10942 = p.x >= float(aoSize);
    }
    else
    {
        _10942 = _10933;
    }
    bool _10951;
    if (!_10942)
    {
        _10951 = p.y >= float(aoSize);
    }
    else
    {
        _10951 = _10942;
    }
    if (_10951)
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
    uint _3407_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _3407_dummy_parameter)));
    float2 wp = ambient_shadowView.xy + (scene * ambient_shadowView.z);
    bool _3421 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3431;
    if (!_3421)
    {
        float2 _3428 = wSize - 0.5f.xx;
        _3431 = any(bool2(wp.x >= _3428.x, wp.y >= _3428.y));
    }
    else
    {
        _3431 = _3421;
    }
    if (_3431)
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
    bool _11120 = wpC.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _11130;
    if (!_11120)
    {
        _11130 = wpC.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _11130 = _11120;
    }
    bool _11140;
    if (!_11130)
    {
        _11140 = wpC.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _11140 = _11130;
    }
    bool _11150;
    if (!_11140)
    {
        _11150 = wpC.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _11150 = _11140;
    }
    if (_11150)
    {
        return 0.0f;
    }
    uint _11157_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _11157_dummy_parameter)));
    bool _11162 = any(bool2(wpC.x < 8.0f.xx.x, wpC.y < 8.0f.xx.y));
    bool _11172;
    if (!_11162)
    {
        float2 _11169 = wSize - 8.0f.xx;
        _11172 = any(bool2(wpC.x >= _11169.x, wpC.y >= _11169.y));
    }
    else
    {
        _11172 = _11162;
    }
    if (_11172)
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
        float wy = _11244[iy + 2];
        for (int ix = -2; ix <= 2; ix++)
        {
            float3 q = float3(here.xy + (float2(float(ix), float(iy)) * 0.034000001847743988037109375f), here.z + 0.054999999701976776123046875f);
            float3 param = q;
            float param_1 = 0.100000001490116119384765625f;
            acc += (dynamicSimOccAt(param, param_1) * (_11244[ix + 2] * wy));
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
    float staticHemi = clamp((baked.y * 0.439999997615814208984375f) + (baked.z * 0.3400000035762786865234375f), 0.0f, 1.0f);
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
        float sy = ambient_view.y + ((snapScene.y + _11338[r]) * scale);
        bool _11349 = sy < 0.0f;
        bool _11358;
        if (!_11349)
        {
            _11358 = sy > float(limit.y);
        }
        else
        {
            _11358 = _11349;
        }
        if (_11358)
        {
            continue;
        }
        int iy = int(floor(sy));
        for (int c = -6; c <= 6; c++)
        {
            float sx = ambient_view.x + ((snapScene.x + (float(c) * 2.5f)) * scale);
            bool _11388 = sx < 0.0f;
            bool _11397;
            if (!_11388)
            {
                _11397 = sx > float(limit.x);
            }
            else
            {
                _11397 = _11388;
            }
            if (_11397)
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
    int2 _10493;
    int2 _10499;
    float2 _10526;
    float2 _10533;
    float2 _10544;
    float2 _10560;
    float2 _10571;
    float2 _10578;
    float2 _10612;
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
                    _10493 = int2(-1, 0);
                }
                else
                {
                    if (d == 1)
                    {
                        _10499 = int2(1, 0);
                    }
                    else
                    {
                        bool2 _10505 = (d == 2).xx;
                        _10499 = int2(_10505.x ? int2(0, -1).x : int2(0, 1).x, _10505.y ? int2(0, -1).y : int2(0, 1).y);
                    }
                    _10493 = _10499;
                }
                int2 _step = _10493;
                float perpWeight = 1.0f - smoothstep(0.7599999904632568359375f, 0.949999988079071044921875f, -dot(float2(_step), horizN));
                if (perpWeight <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d == 0)
                {
                    _10526 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _10533 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10544 = cMin;
                        }
                        else
                        {
                            _10544 = float2(cMin.x, cMax.y);
                        }
                        _10533 = _10544;
                    }
                    _10526 = _10533;
                }
                float2 segA = _10526;
                if (d == 0)
                {
                    _10560 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _10571 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _10578 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _10578 = cMax;
                        }
                        _10571 = _10578;
                    }
                    _10560 = _10571;
                }
                float2 segB = _10560;
                float frontHemi = smoothstep(0.14000000059604644775390625f, 0.449999988079071044921875f, max(dot(segA - planePos, horizN), dot(segB - planePos, horizN)));
                if (frontHemi <= 0.001000000047497451305389404296875f)
                {
                    continue;
                }
                if (d <= 1)
                {
                    _10612 = float2(segA.x, clamp(at.y, cMin.y, cMax.y));
                }
                else
                {
                    _10612 = float2(clamp(at.x, cMin.x, cMax.x), segA.y);
                }
                float2 closest = _10612;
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
    float _3050;
    if (f00 == 0)
    {
        _3050 = 0.0f;
    }
    else
    {
        _3050 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f00) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _3050;
    float _3083;
    if (f10 == 0)
    {
        _3083 = 0.0f;
    }
    else
    {
        _3083 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f10) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _3083;
    float _3115;
    if (f01 == 0)
    {
        _3115 = 0.0f;
    }
    else
    {
        _3115 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f01) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _3115;
    float _3147;
    if (f11 == 0)
    {
        _3147 = 0.0f;
    }
    else
    {
        _3147 = smoothstep(-pad, 0.039999999105930328369140625f, ((float(f11) / 256.0f) - 16.0f) - key) * smoothstep(-pad, 0.039999999105930328369140625f, key - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _3147;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float dualViewHullAtPrecomp(float3 q, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float spreadPx)
{
    float pad = 0.180000007152557373046875f + (0.0199999995529651641845703125f * spreadPx);
    float2 op0 = float2(((q.x - q.y) + lotSz.x) * 16.0f, (((q.x + q.y) * 8.0f) - (q.z * 20.0f)) + topMarginHalf);
    bool _3240 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _3250;
    if (!_3240)
    {
        _3250 = op0.x >= float(oSize.x);
    }
    else
    {
        _3250 = _3240;
    }
    bool _3259;
    if (!_3250)
    {
        _3259 = op0.y >= float(halfH);
    }
    else
    {
        _3259 = _3250;
    }
    if (_3259)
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
    bool _3326 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _3336;
    if (!_3326)
    {
        _3336 = op1.x >= float(oSize.x);
    }
    else
    {
        _3336 = _3326;
    }
    bool _3345;
    if (!_3336)
    {
        _3345 = op1.y >= float(halfH);
    }
    else
    {
        _3345 = _3336;
    }
    if (_3345)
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
    float _11763;
    for (int i = 0; i < 8; i++)
    {
        float3 o = _11687[i];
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
            _11763 = dualViewHullAtPrecomp(param_10, param_11, param_12, param_13, param_14, param_15, param_16);
        }
        else
        {
            _11763 = 0.0f;
        }
        float occ = _11763;
        sum += (occ * _11784[i]);
        wSum += _11784[i];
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
    bool _11848 = wp.x < (ambient_dynShadowBounds.x - 8.0f);
    bool _11858;
    if (!_11848)
    {
        _11858 = wp.y < (ambient_dynShadowBounds.y - 8.0f);
    }
    else
    {
        _11858 = _11848;
    }
    bool _11868;
    if (!_11858)
    {
        _11868 = wp.x > (ambient_dynShadowBounds.z + 8.0f);
    }
    else
    {
        _11868 = _11858;
    }
    bool _11878;
    if (!_11868)
    {
        _11878 = wp.y > (ambient_dynShadowBounds.w + 8.0f);
    }
    else
    {
        _11878 = _11868;
    }
    if (_11878)
    {
        return 0.0f;
    }
    uint _11885_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _11885_dummy_parameter)));
    bool _11890 = any(bool2(wp.x < 6.0f.xx.x, wp.y < 6.0f.xx.y));
    bool _11900;
    if (!_11890)
    {
        float2 _11897 = wSize - 6.0f.xx;
        _11900 = any(bool2(wp.x >= _11897.x, wp.y >= _11897.y));
    }
    else
    {
        _11900 = _11890;
    }
    if (_11900)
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
    float _10297;
    float _10305;
    float _10314;
    for (int d = 0; d < 4; d++)
    {
        if ((wEdges & (1 << d)) == 0)
        {
            continue;
        }
        if (d == 0)
        {
            _10297 = u.x;
        }
        else
        {
            if (d == 1)
            {
                _10305 = 1.0f - u.x;
            }
            else
            {
                if (d == 2)
                {
                    _10314 = u.y;
                }
                else
                {
                    _10314 = 1.0f - u.y;
                }
                _10305 = _10314;
            }
            _10297 = _10305;
        }
        float dist = _10297;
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
    float2 _5391;
    if (part == 1)
    {
        _5391 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _5397;
        if (part == 2)
        {
            _5397 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _5403 = (part == 3).xx;
            _5397 = float2(_5403.x ? (-1.0f).xx.x : 1.0f.xx.x, _5403.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _5391 = _5397;
    }
    float2 toward = _5391;
    return dot(localU - 0.5f.xx, toward) >= 0.0f;
}

float lampFoundationVis(float3 here, float3 lampLot)
{
    bool3 _5447 = (here.z < lampLot.z).xxx;
    float3 lo = float3(_5447.x ? here.x : lampLot.x, _5447.y ? here.y : lampLot.y, _5447.z ? here.z : lampLot.z);
    bool3 _5457 = (here.z < lampLot.z).xxx;
    float3 hi = float3(_5457.x ? lampLot.x : here.x, _5457.y ? lampLot.y : here.y, _5457.z ? lampLot.z : here.z);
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
    bool _5491 = depth < 0.0599999986588954925537109375f;
    bool _5500;
    if (!_5491)
    {
        _5500 = hi.z < (topZ + 0.0500000007450580596923828125f);
    }
    else
    {
        _5500 = _5491;
    }
    if (_5500)
    {
        return 1.0f;
    }
    float t = depth / (hi.z - lo.z);
    float2 dirXY = hi.xy - lo.xy;
    float lenXY = length(dirXY);
    float2 _5530;
    if (lenXY > 9.9999997473787516355514526367188e-05f)
    {
        _5530 = (dirXY / lenXY.xx) * 0.039999999105930328369140625f;
    }
    else
    {
        _5530 = 0.0f.xx;
    }
    float2 p = ((lo.xy + (dirXY * t)) + _5530) + ambient_frame.w.xx;
    int2 c = int2(floor(p));
    int2 param_6 = c;
    int param_7 = 2;
    int param_8 = 0;
    int bits = maskCatAt(param_6, param_7, param_8);
    bool _5557 = (bits & 8) == 0;
    bool _5572;
    if (!_5557)
    {
        int2 param_9 = c;
        int param_10 = 0;
        float param_11 = topZ - 1.0f;
        _5572 = abs(floorAt(param_9, param_10, param_11) - topZ) > 0.20000000298023223876953125f;
    }
    else
    {
        _5572 = _5557;
    }
    bool _5586;
    if (!_5572)
    {
        int param_12 = bits & 7;
        float2 param_13 = p - float2(c);
        _5586 = !inCellPart(param_12, param_13);
    }
    else
    {
        _5586 = _5572;
    }
    if (_5586)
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
    float _5749;
    for (int s = sMin; s <= sMax; s++)
    {
        float nomZ = base0 + (float(s) * 2.9500000476837158203125f);
        bool _5708 = nomZ > (zMin + 0.0500000007450580596923828125f);
        bool _5715;
        if (_5708)
        {
            _5715 = nomZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _5715 = _5708;
        }
        bool between = _5715;
        bool _5718 = onFlatFloor > 0.5f;
        bool _5727;
        if (_5718)
        {
            _5727 = lampLot.z < (here.z - 0.20000000298023223876953125f);
        }
        else
        {
            _5727 = _5718;
        }
        bool _5736;
        if (_5727)
        {
            _5736 = abs(here.z - nomZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _5736 = _5727;
        }
        bool underReceiverFloor = _5736;
        if ((!between) && (!underReceiverFloor))
        {
            continue;
        }
        if (abs(dz) > 9.9999997473787516355514526367188e-05f)
        {
            _5749 = clamp((nomZ - lampLot.z) / dz, 0.0f, 1.0f);
        }
        else
        {
            _5749 = 1.0f;
        }
        float t = _5749;
        float2 p = lerp(lampLot.xy, here.xy, t.xx) + ambient_frame.w.xx;
        int2 c = int2(floor(p));
        int2 param_8 = c;
        int param_9 = s;
        float param_10 = nomZ;
        float slabZ = floorAt(param_8, param_9, param_10);
        bool _5789 = slabZ > (zMin + 0.0500000007450580596923828125f);
        bool _5796;
        if (_5789)
        {
            _5796 = slabZ < (zMax - 0.0500000007450580596923828125f);
        }
        else
        {
            _5796 = _5789;
        }
        bool slabBetween = _5796;
        bool _5799 = onFlatFloor > 0.5f;
        bool _5807;
        if (_5799)
        {
            _5807 = lampLot.z < (slabZ - 0.20000000298023223876953125f);
        }
        else
        {
            _5807 = _5799;
        }
        bool _5816;
        if (_5807)
        {
            _5816 = abs(here.z - slabZ) < 0.23999999463558197021484375f;
        }
        else
        {
            _5816 = _5807;
        }
        bool slabUnderFloor = _5816;
        bool _5819 = slabBetween || slabUnderFloor;
        bool _5832;
        if (_5819)
        {
            int2 param_11 = c;
            int param_12 = s;
            float2 param_13 = p - float2(c);
            _5832 = hasFloorSlabAt(param_11, param_12, param_13);
        }
        else
        {
            _5832 = _5819;
        }
        if (_5832)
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
    uint _5877_dummy_parameter;
    int2 maskTexSize = int2(spvTextureSize(indoorMap, uint(0), _5877_dummy_parameter));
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
    float _6015;
    float _6086;
    float _6109;
    float _6186;
    int2 _6262;
    float _6296;
    float2 _6334;
    int _6350;
    int _6371;
    float _6405;
    int2 _6471;
    for (int i = 0; i < 28; i++)
    {
        bool _5955 = cell.x < 0;
        bool _5961;
        if (_5955)
        {
            _5961 = stepDir.x <= 0;
        }
        else
        {
            _5961 = _5955;
        }
        bool _5976;
        if (!_5961)
        {
            bool _5969 = cell.x >= maskTexSize.x;
            bool _5975;
            if (_5969)
            {
                _5975 = stepDir.x >= 0;
            }
            else
            {
                _5975 = _5969;
            }
            _5976 = _5975;
        }
        else
        {
            _5976 = _5961;
        }
        bool _5989;
        if (!_5976)
        {
            bool _5982 = cell.y < 0;
            bool _5988;
            if (_5982)
            {
                _5988 = stepDir.y <= 0;
            }
            else
            {
                _5988 = _5982;
            }
            _5989 = _5988;
        }
        else
        {
            _5989 = _5976;
        }
        bool _6003;
        if (!_5989)
        {
            bool _5996 = cell.y >= maskBandH;
            bool _6002;
            if (_5996)
            {
                _6002 = stepDir.y >= 0;
            }
            else
            {
                _6002 = _5996;
            }
            _6003 = _6002;
        }
        else
        {
            _6003 = _5989;
        }
        if (_6003)
        {
            break;
        }
        bool alongX = next.x < next.y;
        if (alongX)
        {
            _6015 = next.x;
        }
        else
        {
            _6015 = next.y;
        }
        float t = _6015;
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
                    _6086 = direction.x - direction.y;
                }
                else
                {
                    _6086 = direction.x + direction.y;
                }
                float denom = _6086;
                if (abs(denom) > 9.9999997473787516355514526367188e-05f)
                {
                    if (part <= 2)
                    {
                        _6109 = ((start.y - float(cell.y)) - (start.x - float(cell.x))) / denom;
                    }
                    else
                    {
                        _6109 = ((1.0f - (start.x - float(cell.x))) - (start.y - float(cell.y))) / denom;
                    }
                    float tDiag = _6109;
                    bool _6149 = tDiag > max(tPrev, 0.02999999932944774627685546875f);
                    bool _6156;
                    if (_6149)
                    {
                        _6156 = tDiag <= (segEnd + 9.9999997473787516355514526367188e-05f);
                    }
                    else
                    {
                        _6156 = _6149;
                    }
                    if (_6156)
                    {
                        float2 uDiag = (start + (direction * tDiag)) - float2(cell);
                        bool _6172 = all(bool2(uDiag.x >= (-0.00999999977648258209228515625f).xx.x, uDiag.y >= (-0.00999999977648258209228515625f).xx.y));
                        bool _6180;
                        if (_6172)
                        {
                            _6180 = all(bool2(uDiag.x <= 1.0099999904632568359375f.xx.x, uDiag.y <= 1.0099999904632568359375f.xx.y));
                        }
                        else
                        {
                            _6180 = _6172;
                        }
                        if (_6180)
                        {
                            if (rowCell == 0)
                            {
                                _6186 = cellBase0;
                            }
                            else
                            {
                                int2 param_7 = cell;
                                int param_8 = rowCell;
                                float param_9 = cellBase0 + (float(rowCell) * 2.9500000476837158203125f);
                                _6186 = floorAt(param_7, param_8, param_9);
                            }
                            float floorH = _6186;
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
                _6262 = int2(stepDir.x, 0);
            }
            else
            {
                _6262 = int2(0, stepDir.y);
            }
            int2 to = cell + _6262;
            int2 param_10 = to;
            int param_11 = 1;
            int param_12 = 0;
            int toCode0 = maskCatAt(param_10, param_11, param_12);
            if ((cellCode0 | toCode0) != 0)
            {
                float zCross = here.z + (t * rise);
                if (cellCode0 != 0)
                {
                    _6296 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
                }
                else
                {
                    _6296 = ambient_contact.w + (float(toCode0 - 1) / 8.0f);
                }
                float base0 = _6296;
                int row = clamp(int(floor(((zCross - base0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
                float2 crossing = start + (direction * t);
                if (alongX)
                {
                    _6334 = float2(float(stepDir.x), 0.0f);
                }
                else
                {
                    _6334 = float2(0.0f, float(stepDir.y));
                }
                float2 edgeStep = _6334;
                if (cellCode0 != 0)
                {
                    int2 param_13 = cell;
                    int param_14 = row;
                    float2 param_15 = (crossing - float2(cell)) - (edgeStep * 0.00999999977648258209228515625f);
                    _6350 = effectiveRoomAt(param_13, param_14, param_15);
                }
                else
                {
                    _6350 = 0;
                }
                int roomA = _6350;
                if (toCode0 != 0)
                {
                    int2 param_16 = to;
                    int param_17 = row;
                    float2 param_18 = (crossing - float2(to)) + (edgeStep * 0.00999999977648258209228515625f);
                    _6371 = effectiveRoomAt(param_16, param_17, param_18);
                }
                else
                {
                    _6371 = 0;
                }
                int roomB = _6371;
                bool _6391 = roomA != roomB;
                bool _6399;
                if (_6391)
                {
                    _6399 = (roomA > 0) || (roomB > 0);
                }
                else
                {
                    _6399 = _6391;
                }
                if (_6399)
                {
                    if (row == 0)
                    {
                        _6405 = base0;
                    }
                    else
                    {
                        int2 param_19 = to;
                        int param_20 = row;
                        float param_21 = base0 + (float(row) * 2.9500000476837158203125f);
                        int2 param_22 = cell;
                        int param_23 = row;
                        float param_24 = floorAt(param_19, param_20, param_21);
                        _6405 = floorAt(param_22, param_23, param_24);
                    }
                    float floorH_1 = _6405;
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
                _6471 = int2(stepDir.x, 0);
            }
            else
            {
                _6471 = int2(0, stepDir.y);
            }
            cell += _6471;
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
    bool _4866 = xy.x < (-0.449999988079071044921875f);
    bool _4873;
    if (!_4866)
    {
        _4873 = xy.y < (-0.449999988079071044921875f);
    }
    else
    {
        _4873 = _4866;
    }
    bool _4883;
    if (!_4873)
    {
        _4883 = xy.x > (lotSz.x + 0.449999988079071044921875f);
    }
    else
    {
        _4883 = _4873;
    }
    bool _4893;
    if (!_4883)
    {
        _4893 = xy.y > (lotSz.y + 0.449999988079071044921875f);
    }
    else
    {
        _4893 = _4883;
    }
    if (_4893)
    {
        return false;
    }
    int2 cg = clamp(int2(floor(xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
    int y = vAoYBase + cg.y;
    int allMaxB = int((voxelMap.Load(int3(int2(cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _4924 = allMaxB == 0;
    bool _4937;
    if (!_4924)
    {
        _4937 = qMinZ > ((float(allMaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _4937 = _4924;
    }
    if (_4937)
    {
        return false;
    }
    int allMinB = int((voxelMap.Load(int3(int2(vAoSize + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _4956 = allMinB > 0;
    bool _4967;
    if (_4956)
    {
        _4967 = qMaxZ < ((float(allMinB - 1) * 0.125f) - 4.38000011444091796875f);
    }
    else
    {
        _4967 = _4956;
    }
    if (_4967)
    {
        return false;
    }
    int s1MaxB = int((voxelMap.Load(int3(int2((2 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _4987 = s1MaxB == 0;
    bool _4998;
    if (!_4987)
    {
        _4998 = qMinZ > ((float(s1MaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _4998 = _4987;
    }
    if (_4998)
    {
        int upMinB = int((voxelMap.Load(int3(int2((3 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
        bool _5017 = upMinB == 0;
        bool _5028;
        if (!_5017)
        {
            _5028 = qMaxZ < ((float(upMinB - 1) * 0.125f) - 4.38000011444091796875f);
        }
        else
        {
            _5028 = _5017;
        }
        if (_5028)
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
    bool _4164 = maxR < 0.5f;
    bool _4175;
    if (!_4164)
    {
        _4175 = (maxR - 14.8999996185302734375f) < (kMin - pad);
    }
    else
    {
        _4175 = _4164;
    }
    if (_4175)
    {
        return 0.0f;
    }
    float4 gB = voxelMap.GatherBlue(_voxelMap_sampler, gUv) * 255.0f;
    bool _4189 = gR.x > 0.5f;
    bool _4199;
    if (_4189)
    {
        _4199 = (gR.x - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4199 = _4189;
    }
    bool _4210;
    if (_4199)
    {
        _4210 = (gB.x - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4210 = _4199;
    }
    bool _4213 = gR.y > 0.5f;
    bool _4223;
    if (_4213)
    {
        _4223 = (gR.y - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4223 = _4213;
    }
    bool _4233;
    if (_4223)
    {
        _4233 = (gB.y - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4233 = _4223;
    }
    bool _4236 = gR.z > 0.5f;
    bool _4246;
    if (_4236)
    {
        _4246 = (gR.z - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4246 = _4236;
    }
    bool _4256;
    if (_4246)
    {
        _4256 = (gB.z - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4256 = _4246;
    }
    bool _4259 = gR.w > 0.5f;
    bool _4269;
    if (_4259)
    {
        _4269 = (gR.w - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _4269 = _4259;
    }
    bool _4279;
    if (_4269)
    {
        _4279 = (gB.w - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _4279 = _4269;
    }
    bool4 cand = bool4(_4210, _4233, _4256, _4279);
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
    float _4511;
    if (f00 == 0)
    {
        _4511 = 0.0f;
    }
    else
    {
        _4511 = smoothstep(-pad, kTop, ((float(f00) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _4511;
    float _4545;
    if (f10 == 0)
    {
        _4545 = 0.0f;
    }
    else
    {
        _4545 = smoothstep(-pad, kTop, ((float(f10) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _4545;
    float _4579;
    if (f01 == 0)
    {
        _4579 = 0.0f;
    }
    else
    {
        _4579 = smoothstep(-pad, kTop, ((float(f01) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _4579;
    float _4613;
    if (f11 == 0)
    {
        _4613 = 0.0f;
    }
    else
    {
        _4613 = smoothstep(-pad, kTop, ((float(f11) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _4613;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float evalHullInterval3D(float3 qSub, float3 halfStepQ, float pad, float kTop, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float2 invVSize)
{
    float2 op0 = float2(((qSub.x - qSub.y) + lotSz.x) * 16.0f, (((qSub.x + qSub.y) * 8.0f) - (qSub.z * 20.0f)) + topMarginHalf);
    bool _4684 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _4694;
    if (!_4684)
    {
        _4694 = op0.x >= float(oSize.x);
    }
    else
    {
        _4694 = _4684;
    }
    bool _4703;
    if (!_4694)
    {
        _4703 = op0.y >= float(halfH);
    }
    else
    {
        _4703 = _4694;
    }
    if (_4703)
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
    bool _4791 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _4801;
    if (!_4791)
    {
        _4801 = op1.x >= float(oSize.x);
    }
    else
    {
        _4801 = _4791;
    }
    bool _4810;
    if (!_4801)
    {
        _4810 = op1.y >= float(halfH);
    }
    else
    {
        _4810 = _4801;
    }
    if (_4810)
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
    float2 _5065 = (-marginPx).xx;
    bool _5067 = any(bool2(op0Mid.x < _5065.x, op0Mid.y < _5065.y));
    bool _5079;
    if (!_5067)
    {
        _5079 = op0Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5079 = _5067;
    }
    bool _5090;
    if (!_5079)
    {
        _5090 = op0Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5090 = _5079;
    }
    if (_5090)
    {
        return;
    }
    float3 qBMid = float3(lotSz.y - qMid.y, qMid.x, qMid.z);
    float2 op1Mid = float2(((qBMid.x - qBMid.y) + lotSz.x) * 16.0f, (((qBMid.x + qBMid.y) * 8.0f) - (qBMid.z * 20.0f)) + topMarginHalf);
    float2 _5131 = (-marginPx).xx;
    bool _5133 = any(bool2(op1Mid.x < _5131.x, op1Mid.y < _5131.y));
    bool _5145;
    if (!_5133)
    {
        _5145 = op1Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _5145 = _5133;
    }
    bool _5156;
    if (!_5145)
    {
        _5156 = op1Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _5156 = _5145;
    }
    if (_5156)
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
    bool _3789 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _3799;
    if (!_3789)
    {
        float2 _3796 = wSize - 0.5f.xx;
        _3799 = any(bool2(wp.x >= _3796.x, wp.y >= _3796.y));
    }
    else
    {
        _3799 = _3789;
    }
    if (_3799)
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
    bool _3942 = wpMid.x < (ambient_dynShadowBounds.x - rBound);
    bool _3953;
    if (!_3942)
    {
        _3953 = wpMid.y < (ambient_dynShadowBounds.y - rBound);
    }
    else
    {
        _3953 = _3942;
    }
    bool _3964;
    if (!_3953)
    {
        _3964 = wpMid.x > (ambient_dynShadowBounds.z + rBound);
    }
    else
    {
        _3964 = _3953;
    }
    bool _3975;
    if (!_3964)
    {
        _3975 = wpMid.y > (ambient_dynShadowBounds.w + rBound);
    }
    else
    {
        _3975 = _3964;
    }
    if (_3975)
    {
        return;
    }
    bool _3983 = any(bool2(wpMid.x < (-3.0f).xx.x, wpMid.y < (-3.0f).xx.y));
    bool _3993;
    if (!_3983)
    {
        float2 _3990 = wSize + 3.0f.xx;
        _3993 = any(bool2(wpMid.x >= _3990.x, wpMid.y >= _3990.y));
    }
    else
    {
        _3993 = _3983;
    }
    if (_3993)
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
    bool _1952 = any(bool2(wp.x < 1.0f.xx.x, wp.y < 1.0f.xx.y));
    bool _1962;
    if (!_1952)
    {
        float2 _1959 = wSize - 1.0f.xx;
        _1962 = any(bool2(wp.x >= _1959.x, wp.y >= _1959.y));
    }
    else
    {
        _1962 = _1952;
    }
    if (_1962)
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
        uint _2208_dummy_parameter;
        float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _2208_dummy_parameter)));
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
    bool _2280 = any(bool2(pixel.x < 0.0f.xx.x, pixel.y < 0.0f.xx.y));
    bool _2289;
    if (!_2280)
    {
        _2289 = pixel.x >= ambient_extent.x;
    }
    else
    {
        _2289 = _2280;
    }
    bool _2298;
    if (!_2289)
    {
        _2298 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _2298 = _2289;
    }
    if (_2298)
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
    uint _6600_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _6600_dummy_parameter)));
    int2 hMax = int2(gridSize) - int2(1, 1);
    uint _6610_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _6610_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    float2 invVSize = 1.0f.xx / float2(max(vSize, int2(1, 1)));
    uint _6624_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _6624_dummy_parameter)));
    int _6628;
    if (hasVoxels)
    {
        int2 param = vSize;
        _6628 = voxelAoRows(param);
    }
    else
    {
        _6628 = 1;
    }
    int vAoRows = _6628;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _6656 = hasVoxels && (vAoSize > 0);
    bool _6665;
    if (_6656)
    {
        _6665 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _6665 = _6656;
    }
    bool hasColBounds = _6665;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    float2 rayProj = float2(32.0f * (outDir.x - outDir.y), (16.0f * (outDir.x + outDir.y)) - (40.0f * outDir.z));
    float projLen = length(rayProj);
    float2 _6707;
    if (projLen > 0.001000000047497451305389404296875f)
    {
        _6707 = rayProj / projLen.xx;
    }
    else
    {
        _6707 = float2(1.0f, 0.0f);
    }
    float2 rayDirPx = _6707;
    float2 rayPerp = float2(-rayDirPx.y, rayDirPx.x);
    float wScale = max(ambient_shadowView.z, 0.5f);
    float drBase = clamp(1.5f / max(projLen, 20.0f), 0.05200000107288360595703125f, 0.0719999969005584716796875f);
    float spanR = rEnd - rStart;
    float farAccel = max(0.0f, (spanR - (32.0f * drBase)) / 496.0f);
    float signedKeyRate = (outDir.x + outDir.y) + (0.800000011920928955078125f * outDir.z);
    float keyRate = abs(signedKeyRate);
    float keyPerPx = signedKeyRate / max(projLen * wScale, 1.0f);
    float horizLen = length(outDir.xy);
    float2 _6773;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _6773 = outDir.xy / horizLen.xx;
    }
    else
    {
        _6773 = float2(1.0f, 0.0f);
    }
    float2 lampAzimuth = _6773;
    float2 _6786;
    if (horizLen > 9.9999997473787516355514526367188e-05f)
    {
        _6786 = (float2(-outDir.y, outDir.x) / horizLen.xx) * 1.4500000476837158203125f;
    }
    else
    {
        _6786 = float2(1.4500000476837158203125f, 0.0f);
    }
    float2 perpTexel = _6786;
    float lightRadiusScenePx = isFire ? 11.0f : 7.0f;
    float2 diskJitter = 0.0f.xx;
    bool3 _6816 = (abs(outDir.z) < 0.920000016689300537109375f).xxx;
    float3 refAxis = float3(_6816.x ? float3(0.0f, 0.0f, 1.0f).x : float3(1.0f, 0.0f, 0.0f).x, _6816.y ? float3(0.0f, 0.0f, 1.0f).y : float3(1.0f, 0.0f, 0.0f).y, _6816.z ? float3(0.0f, 0.0f, 1.0f).z : float3(1.0f, 0.0f, 0.0f).z);
    float3 coneU = normalize(cross(outDir, refAxis));
    float3 coneV = cross(outDir, coneU);
    float4 laneLit = 1.0f.xxxx;
    float2 simLaneLit = 1.0f.xx;
    bool hasSimInLampRay = false;
    bool _6833 = ambient_shadowView.w > 0.5f;
    bool _6841;
    if (_6833)
    {
        _6841 = ambient_dynShadowBounds.x <= ambient_dynShadowBounds.z;
    }
    else
    {
        _6841 = _6833;
    }
    if (_6841)
    {
        float3 param_1 = lampLot;
        float2 wpA = ambient_shadowView.xy + (sceneOf(param_1) * ambient_shadowView.z);
        float3 param_2 = origin;
        float2 wpB = ambient_shadowView.xy + (sceneOf(param_2) * ambient_shadowView.z);
        float padS = (2.599999904632568359375f * wScale) + 4.0f;
        float2 segMin = min(wpA, wpB) - padS.xx;
        float2 segMax = max(wpA, wpB) + padS.xx;
        bool _6888 = segMax.x >= ambient_dynShadowBounds.x;
        bool _6896;
        if (_6888)
        {
            _6896 = segMin.x <= ambient_dynShadowBounds.z;
        }
        else
        {
            _6896 = _6888;
        }
        bool _6904;
        if (_6896)
        {
            _6904 = segMax.y >= ambient_dynShadowBounds.y;
        }
        else
        {
            _6904 = _6896;
        }
        bool _6912;
        if (_6904)
        {
            _6912 = segMin.y <= ambient_dynShadowBounds.w;
        }
        else
        {
            _6912 = _6904;
        }
        hasSimInLampRay = _6912;
    }
    float lampChebRate = max(max(abs(outDir.x), abs(outDir.y)), 9.9999997473787516355514526367188e-05f);
    float r = rStart;
    float solidRun = 0.0f;
    float lit = 1.0f;
    float _7062;
    float _7415;
    float _7603;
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
            bool _6984 = lampSampleMode(param_3, param_4, param_5) == 1;
            bool _6990;
            if (_6984)
            {
                _6990 = qStart.x >= 0.0f;
            }
            else
            {
                _6990 = _6984;
            }
            bool _6996;
            if (_6990)
            {
                _6996 = qStart.y >= 0.0f;
            }
            else
            {
                _6996 = _6990;
            }
            bool _7004;
            if (_6996)
            {
                _7004 = qStart.x < lotSz.x;
            }
            else
            {
                _7004 = _6996;
            }
            bool _7012;
            if (_7004)
            {
                _7012 = qStart.y < lotSz.y;
            }
            else
            {
                _7012 = _7004;
            }
            if (_7012)
            {
                int2 cg0 = clamp(int2(floor(qStart.xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
                int y0 = vAoYBase + cg0.y;
                int m0 = int((voxelMap.Load(int3(int2(cg0.x, y0), 0)).w * 255.0f) + 0.5f);
                if (m0 == 0)
                {
                    int dCheb = int((voxelMap.Load(int3(int2(vAoSize + cg0.x, y0), 0)).w * 255.0f) + 0.5f);
                    if (dCheb >= 2)
                    {
                        _7062 = min(r + max(dr, (float(dCheb - 1) * 0.125f) / lampChebRate), rEnd);
                    }
                    else
                    {
                        _7062 = rNext;
                    }
                    r = _7062;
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
            bool _7116 = all(bool2(texel.x >= 1.0f.xx.x, texel.y >= 1.0f.xx.y));
            bool _7125;
            if (_7116)
            {
                float2 _7122 = gridSize - 1.0f.xx;
                _7125 = all(bool2(texel.x <= _7122.x, texel.y <= _7122.y));
            }
            else
            {
                _7125 = _7116;
            }
            if (_7125)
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
                        bool _7202 = !hasColBounds;
                        bool _7226;
                        if (!_7202)
                        {
                            float2 param_9 = q.xy;
                            float param_10 = q.z - halfDz;
                            float param_11 = q.z + halfDz;
                            int param_12 = vAoSize;
                            int param_13 = vAoYBase;
                            float2 param_14 = lotSz;
                            _7226 = voxelColumnOverlap(param_9, param_10, param_11, param_12, param_13, param_14);
                        }
                        else
                        {
                            _7226 = _7202;
                        }
                        if (_7226)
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
                        bool _7285 = !hasColBounds;
                        bool _7332;
                        if (!_7285)
                        {
                            float2 param_30 = qA.xy;
                            float param_31 = q.z - halfDz;
                            float param_32 = q.z + halfDz;
                            int param_33 = vAoSize;
                            int param_34 = vAoYBase;
                            float2 param_35 = lotSz;
                            bool _7308 = voxelColumnOverlap(param_30, param_31, param_32, param_33, param_34, param_35);
                            bool _7331;
                            if (_7308)
                            {
                                float2 param_36 = qB.xy;
                                float param_37 = q.z - halfDz;
                                float param_38 = q.z + halfDz;
                                int param_39 = vAoSize;
                                int param_40 = vAoYBase;
                                float2 param_41 = lotSz;
                                _7331 = voxelColumnOverlap(param_36, param_37, param_38, param_39, param_40, param_41);
                            }
                            else
                            {
                                _7331 = _7308;
                            }
                            _7332 = _7331;
                        }
                        else
                        {
                            _7332 = _7285;
                        }
                        if (_7332)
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
                            _7415 = smoothstep(0.4000000059604644775390625f, 0.64999997615814208984375f, dToReceiver);
                        }
                        else
                        {
                            _7415 = 1.0f;
                        }
                        float simLampGuard = _7415;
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
                    bool _7484 = sampleMode == 1;
                    bool _7492;
                    if (_7484)
                    {
                        _7492 = (onSim < 0.5f) || (dToReceiver > 0.449999988079071044921875f);
                    }
                    else
                    {
                        _7492 = _7484;
                    }
                    if (_7492)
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
                                _7603 = solidRun + stepLen;
                            }
                            else
                            {
                                _7603 = max(0.0f, solidRun - (2.0f * stepLen));
                            }
                            solidRun = _7603;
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
    float3 _12102;
    if (tap.w > 0.0199999995529651641845703125f)
    {
        _12102 = tap.xyz / max(tap.w, 0.0500000007450580596923828125f).xxx;
    }
    else
    {
        _12102 = 0.0f.xxx;
    }
    return _12102;
}

float3 gatherRoomBounceGI(float3 here, float2 horizN, float2 nLotXY, float isVertical, float onFlatFloor, float onDynamicSim, int storiesCount)
{
    uint _12119_dummy_parameter;
    int2 bSize = int2(spvTextureSize(bounceMap, uint(0), _12119_dummy_parameter));
    bool _12122 = bSize.x <= 1;
    bool _12130;
    if (!_12122)
    {
        _12130 = ambient_skyExtra.w <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _12130 = _12122;
    }
    if (_12130)
    {
        return 0.0f.xxx;
    }
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _12143;
    if ((orient & 1) == 0)
    {
        _12143 = ambient_drift.zw;
    }
    else
    {
        _12143 = ambient_drift.wz;
    }
    float2 camLotSz = max(_12143, 1.0f.xx);
    bool2 _12160 = (length(horizN) > 0.1500000059604644775390625f).xx;
    float2 surfFwd = normalize(lerp(0.707106769084930419921875f.xx, float2(_12160.x ? horizN.x : 0.707106769084930419921875f.xx.x, _12160.y ? horizN.y : 0.707106769084930419921875f.xx.y), isVertical.xx));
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
    float2 _12310;
    float2 _12317;
    float2 _12324;
    float _12341;
    float _12348;
    float _12356;
    float _12364;
    for (int k = 0; k < 5; k++)
    {
        if (k == 0)
        {
            _12310 = off0;
        }
        else
        {
            if (k == 1)
            {
                _12317 = off1;
            }
            else
            {
                if (k == 2)
                {
                    _12324 = off2;
                }
                else
                {
                    bool2 _12333 = (k == 3).xx;
                    _12324 = float2(_12333.x ? off3.x : off4.x, _12333.y ? off3.y : off4.y);
                }
                _12317 = _12324;
            }
            _12310 = _12317;
        }
        float2 offK = _12310;
        if (k == 0)
        {
            _12341 = w0;
        }
        else
        {
            if (k == 1)
            {
                _12348 = w14.x;
            }
            else
            {
                if (k == 2)
                {
                    _12356 = w14.y;
                }
                else
                {
                    if (k == 3)
                    {
                        _12364 = w14.z;
                    }
                    else
                    {
                        _12364 = w14.w;
                    }
                    _12356 = _12364;
                }
                _12348 = _12356;
            }
            _12341 = _12348;
        }
        float wK = _12341;
        float2 qXY = probeXY + offK;
        bool _12382 = any(bool2(qXY.x < 0.0f.xx.x, qXY.y < 0.0f.xx.y));
        bool _12390;
        if (!_12382)
        {
            _12390 = any(bool2(qXY.x >= camLotSz.x, qXY.y >= camLotSz.y));
        }
        else
        {
            _12390 = _12382;
        }
        if (_12390)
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
    float3 _12445;
    if (wSum > 0.00999999977648258209228515625f)
    {
        _12445 = acc / wSum.xxx;
    }
    else
    {
        _12445 = 0.0f.xxx;
    }
    return _12445;
}

int maskAt(int2 at, int band)
{
    uint _848_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _848_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    bool _855 = at.x < 0;
    bool _862;
    if (!_855)
    {
        _862 = at.y < 0;
    }
    else
    {
        _862 = _855;
    }
    bool _871;
    if (!_862)
    {
        _871 = at.x >= size.x;
    }
    else
    {
        _871 = _862;
    }
    bool _879;
    if (!_871)
    {
        _879 = at.y >= bandH;
    }
    else
    {
        _879 = _871;
    }
    bool _882 = _879 || (band < 0);
    bool _893;
    if (!_882)
    {
        _893 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _893 = _882;
    }
    if (_893)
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
    float _2545;
    if (best > 9.9999997473787516355514526367188e-05f)
    {
        _2545 = clamp(bestFire / best, 0.0f, 1.0f);
    }
    else
    {
        _2545 = 0.0f;
    }
    return float2(clamp(best * 2.0f, 0.0f, 1.0f), _2545);
}

float2 windowSpillInfo(float3 here, float onGround)
{
    float2 at = here.xy + ambient_frame.w.xx;
    int2 cell = int2(floor(at));
    int2 param = cell;
    int param_1 = 0;
    float param_2 = here.z;
    float ground = floorAt(param, param_1, param_2);
    bool _2577 = onGround <= 0.5f;
    bool _2587;
    if (!_2577)
    {
        _2587 = here.z > ((ground + 2.9500000476837158203125f) - 0.100000001490116119384765625f);
    }
    else
    {
        _2587 = _2577;
    }
    bool _2596;
    if (!_2587)
    {
        int2 param_3 = cell;
        int param_4 = 0;
        _2596 = maskAt(param_3, param_4) >= 2;
    }
    else
    {
        _2596 = _2587;
    }
    if (_2596)
    {
        return 0.0f.xx;
    }
    float best = 0.0f;
    float3 source = 0.0f.xxx;
    float3 glass = 0.0f.xxx;
    int2 _2655;
    int2 _2662;
    for (int y = -3; y <= 3; y++)
    {
        for (int x = -3; x <= 3; x++)
        {
            int2 room = cell + int2(x, y);
            int2 param_5 = room;
            int param_6 = 0;
            int code = maskAt(param_5, param_6);
            bool _2633 = code < 2;
            bool _2640;
            if (!_2633)
            {
                _2640 = (code & 1) == 0;
            }
            else
            {
                _2640 = _2633;
            }
            if (_2640)
            {
                continue;
            }
            for (int d = 0; d < 4; d++)
            {
                if (d == 0)
                {
                    _2655 = int2(1, 0);
                }
                else
                {
                    if (d == 1)
                    {
                        _2662 = int2(-1, 0);
                    }
                    else
                    {
                        bool2 _2672 = (d == 2).xx;
                        _2662 = int2(_2672.x ? int2(0, 1).x : int2(0, -1).x, _2672.y ? int2(0, 1).y : int2(0, -1).y);
                    }
                    _2655 = _2662;
                }
                int2 _step = _2655;
                int2 param_7 = room + _step;
                int param_8 = 0;
                int outside = maskAt(param_7, param_8);
                bool _2684 = outside >= 2;
                bool _2691;
                if (!_2684)
                {
                    _2691 = (outside & 1) == 0;
                }
                else
                {
                    _2691 = _2684;
                }
                if (_2691)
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
    uint _2807_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _2807_dummy_parameter)));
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

float hash12(float2 q)
{
    float3 r = frac(q.xyx * 0.103100001811981201171875f);
    r += dot(r, r.yzx + 33.3300018310546875f.xxx).xxx;
    return frac((r.x + r.y) * r.z);
}

float architecturalExposure(float3 _point)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1358;
    if (orientation == 1)
    {
        _1358 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1372;
        if (orientation == 2)
        {
            _1372 = size - _point.xy;
        }
        else
        {
            float2 _1382;
            if (orientation == 3)
            {
                _1382 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1382 = _point.xy;
            }
            _1372 = _1382;
        }
        _1358 = _1372;
    }
    float2 source = _1358;
    bool _1402 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1410;
    if (!_1402)
    {
        _1410 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1410 = _1402;
    }
    if (_1410)
    {
        return 1.0f;
    }
    uint _1418_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1418_dummy_parameter));
    bool _1425 = mapSize.y >= (mapSize.x * 2);
    bool _1431;
    if (_1425)
    {
        _1431 = mapSize.x > 1;
    }
    else
    {
        _1431 = _1425;
    }
    bool hasBand1 = _1431;
    int2 _1434;
    if (hasBand1)
    {
        _1434 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1434 = mapSize;
    }
    int2 baseSize = _1434;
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
        bool _7897 = length(pT - pixel) < (0.699999988079071044921875f * rP);
        bool _7908;
        if (!_7897)
        {
            _7908 = length(pL - pR) < (0.75f * wP);
        }
        else
        {
            _7908 = _7897;
        }
        if (_7908)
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
        bool _7934 = qML.w < 0.25f;
        bool _7945;
        if (_7934)
        {
            _7945 = abs(qML.z - p0.z) < 14.0f;
        }
        else
        {
            _7945 = _7934;
        }
        bool _7951;
        if (_7945)
        {
            _7951 = qMR.w < 0.25f;
        }
        else
        {
            _7951 = _7945;
        }
        bool _7961;
        if (_7951)
        {
            _7961 = abs(qMR.z - p0.z) < 14.0f;
        }
        else
        {
            _7961 = _7951;
        }
        bool _7967;
        if (_7961)
        {
            _7967 = qT.w < 0.25f;
        }
        else
        {
            _7967 = _7961;
        }
        bool _7978;
        if (_7967)
        {
            _7978 = abs(qT.z - p0.z) < 22.0f;
        }
        else
        {
            _7978 = _7967;
        }
        bool _7984;
        if (_7978)
        {
            _7984 = qL.w < 0.25f;
        }
        else
        {
            _7984 = _7978;
        }
        bool _7994;
        if (_7984)
        {
            _7994 = abs(qL.z - p0.z) < 22.0f;
        }
        else
        {
            _7994 = _7984;
        }
        bool _8000;
        if (_7994)
        {
            _8000 = qR.w < 0.25f;
        }
        else
        {
            _8000 = _7994;
        }
        bool _8010;
        if (_8000)
        {
            _8010 = abs(qR.z - p0.z) < 22.0f;
        }
        else
        {
            _8010 = _8000;
        }
        bool _8021;
        if (_8010)
        {
            _8021 = abs(qL.z - qR.z) < 7.5f;
        }
        else
        {
            _8021 = _8010;
        }
        if (_8021)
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
                bool _8060 = (wFacing > 0.319999992847442626953125f) && (wFacing < 0.89999997615814208984375f);
                bool _8066;
                if (_8060)
                {
                    _8066 = nW.z > 0.3499999940395355224609375f;
                }
                else
                {
                    _8066 = _8060;
                }
                bool _8074;
                if (_8066)
                {
                    _8074 = abs(nW.x) > 0.1500000059604644775390625f;
                }
                else
                {
                    _8074 = _8066;
                }
                if (_8074)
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
            bool _8215 = any(bool2(pML_1.x < 0.5f.xx.x, pML_1.y < 0.5f.xx.y));
            bool _8223;
            if (!_8215)
            {
                _8223 = any(bool2(pML_1.x > maxPx.x, pML_1.y > maxPx.y));
            }
            else
            {
                _8223 = _8215;
            }
            bool _8230;
            if (!_8223)
            {
                _8230 = any(bool2(pMR_1.x < 0.5f.xx.x, pMR_1.y < 0.5f.xx.y));
            }
            else
            {
                _8230 = _8223;
            }
            bool _8238;
            if (!_8230)
            {
                _8238 = any(bool2(pMR_1.x > maxPx.x, pMR_1.y > maxPx.y));
            }
            else
            {
                _8238 = _8230;
            }
            bool _8245;
            if (!_8238)
            {
                _8245 = any(bool2(pT_1.x < 0.5f.xx.x, pT_1.y < 0.5f.xx.y));
            }
            else
            {
                _8245 = _8238;
            }
            bool _8253;
            if (!_8245)
            {
                _8253 = any(bool2(pT_1.x > maxPx.x, pT_1.y > maxPx.y));
            }
            else
            {
                _8253 = _8245;
            }
            bool _8260;
            if (!_8253)
            {
                _8260 = any(bool2(pL_1.x < 0.5f.xx.x, pL_1.y < 0.5f.xx.y));
            }
            else
            {
                _8260 = _8253;
            }
            bool _8268;
            if (!_8260)
            {
                _8268 = any(bool2(pL_1.x > maxPx.x, pL_1.y > maxPx.y));
            }
            else
            {
                _8268 = _8260;
            }
            bool _8275;
            if (!_8268)
            {
                _8275 = any(bool2(pR_1.x < 0.5f.xx.x, pR_1.y < 0.5f.xx.y));
            }
            else
            {
                _8275 = _8268;
            }
            bool _8283;
            if (!_8275)
            {
                _8283 = any(bool2(pR_1.x > maxPx.x, pR_1.y > maxPx.y));
            }
            else
            {
                _8283 = _8275;
            }
            if (_8283)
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
            bool _8309 = qML_1.w < 0.25f;
            bool _8320;
            if (_8309)
            {
                _8320 = abs(qML_1.z - p0.z) < 28.0f;
            }
            else
            {
                _8320 = _8309;
            }
            bool _8326;
            if (_8320)
            {
                _8326 = qMR_1.w < 0.25f;
            }
            else
            {
                _8326 = _8320;
            }
            bool _8336;
            if (_8326)
            {
                _8336 = abs(qMR_1.z - p0.z) < 28.0f;
            }
            else
            {
                _8336 = _8326;
            }
            bool _8342;
            if (_8336)
            {
                _8342 = qT_1.w < 0.25f;
            }
            else
            {
                _8342 = _8336;
            }
            bool _8353;
            if (_8342)
            {
                _8353 = abs(qT_1.z - p0.z) < 48.0f;
            }
            else
            {
                _8353 = _8342;
            }
            bool _8359;
            if (_8353)
            {
                _8359 = qL_1.w < 0.25f;
            }
            else
            {
                _8359 = _8353;
            }
            bool _8369;
            if (_8359)
            {
                _8369 = abs(qL_1.z - p0.z) < 48.0f;
            }
            else
            {
                _8369 = _8359;
            }
            bool _8375;
            if (_8369)
            {
                _8375 = qR_1.w < 0.25f;
            }
            else
            {
                _8375 = _8369;
            }
            bool _8385;
            if (_8375)
            {
                _8385 = abs(qR_1.z - p0.z) < 48.0f;
            }
            else
            {
                _8385 = _8375;
            }
            bool _8395;
            if (_8385)
            {
                _8395 = abs(qL_1.z - qR_1.z) < 20.0f;
            }
            else
            {
                _8395 = _8385;
            }
            if (_8395)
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
                    bool _8431 = wFacing_1 >= 0.920000016689300537109375f;
                    bool _8437;
                    if (_8431)
                    {
                        _8437 = nW_1.z > 0.3499999940395355224609375f;
                    }
                    else
                    {
                        _8437 = _8431;
                    }
                    if (_8437)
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
    float2 _1305;
    if (orientation == 1)
    {
        _1305 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _1319;
        if (orientation == 2)
        {
            _1319 = size - camera;
        }
        else
        {
            float2 _1328;
            if (orientation == 3)
            {
                _1328 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _1328 = camera;
            }
            _1319 = _1328;
        }
        _1305 = _1319;
    }
    return _1305;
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
    float _12689;
    if (ambient_extent.w > 0.5f)
    {
        _12689 = ambient_extent.w;
    }
    else
    {
        _12689 = 1.0f;
    }
    float ambScale = _12689;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _12712 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _12723;
    if (!_12712)
    {
        _12723 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _12723 = _12712;
    }
    if (_12723)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 pixel = float2(fullPx) + 0.5f.xx;
    float2 param_2 = pixel;
    float4 centre = positionAt(param_2);
    bool _12756 = centre.w > 0.25f;
    bool _12762;
    if (_12756)
    {
        _12762 = centre.w < 0.75f;
    }
    else
    {
        _12762 = _12756;
    }
    bool _12776;
    if (_12762)
    {
        _12776 = int((builtSurfaceMap.Load(int3(int2(pixel), 0)).w * 4.0f) + 0.5f) == 2;
    }
    else
    {
        _12776 = _12762;
    }
    bool builtMeshFace = _12776;
    if (centre.w > 0.75f)
    {
        color = float4(0.5f, 0.5f, 0.5f, 1.0f);
        return;
    }
    float scale = ambient_view.z;
    float _12788;
    if (builtMeshFace)
    {
        _12788 = groundMap.Load(int3(fullPx, 0)).x - (0.0030000000260770320892333984375f * ambient_view.w);
    }
    else
    {
        int2 param_3 = fullPx;
        float param_4 = depthMap.Load(int3(fullPx, 0)).x;
        float param_5 = scale;
        int2 param_6 = limitPx;
        _12788 = closeSpritePinholesDepth(param_3, param_4, param_5, param_6);
    }
    float closedCentreDepth = _12788;
    if (closedCentreDepth < 1.0f)
    {
        centre.z = ((0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f) * 27.7128124237060546875f;
        centre.w = 0.0f;
    }
    float3 p = centre.xyz;
    float3 pSmooth = p;
    bool hasVertGrad = true;
    bool isSprite = centre.w < 0.25f;
    float _12837;
    if (isSprite)
    {
        _12837 = clamp(2.599999904632568359375f * scale, max(2.599999904632568359375f, ambScale * 1.35000002384185791015625f), max(5.5f, 2.599999904632568359375f * scale));
    }
    else
    {
        _12837 = clamp(1.75f * scale, max(1.75f, ambScale), max(4.0f, 1.75f * scale));
    }
    float _step = _12837;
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
    bool _12912 = leftP.w < 0.75f;
    bool _12920;
    if (_12912)
    {
        _12920 = (leftP.w < 0.25f) == isSprite;
    }
    else
    {
        _12920 = _12912;
    }
    bool _12931;
    if (_12920)
    {
        _12931 = abs(p.z - left.z) < maxCont;
    }
    else
    {
        _12931 = _12920;
    }
    bool lOk = _12931;
    bool _12935 = rightP.w < 0.75f;
    bool _12943;
    if (_12935)
    {
        _12943 = (rightP.w < 0.25f) == isSprite;
    }
    else
    {
        _12943 = _12935;
    }
    bool _12954;
    if (_12943)
    {
        _12954 = abs(right.z - p.z) < maxCont;
    }
    else
    {
        _12954 = _12943;
    }
    bool rOk = _12954;
    bool _12958 = upP.w < 0.75f;
    bool _12966;
    if (_12958)
    {
        _12966 = (upP.w < 0.25f) == isSprite;
    }
    else
    {
        _12966 = _12958;
    }
    bool _12977;
    if (_12966)
    {
        _12977 = abs(p.z - up.z) < maxCont;
    }
    else
    {
        _12977 = _12966;
    }
    bool uOk = _12977;
    bool _12981 = downP.w < 0.75f;
    bool _12989;
    if (_12981)
    {
        _12989 = (downP.w < 0.25f) == isSprite;
    }
    else
    {
        _12989 = _12981;
    }
    bool _13000;
    if (_12989)
    {
        _13000 = abs(down.z - p.z) < maxCont;
    }
    else
    {
        _13000 = _12989;
    }
    bool dOk = _13000;
    float creaseTol = max(2.2000000476837158203125f, (0.550000011920928955078125f * _step) / max(scale, 0.25f));
    float dLx = p.z - left.z;
    float dRx = right.z - p.z;
    float dUy = p.z - up.z;
    float dDy = down.z - p.z;
    bool _13036 = lOk && rOk;
    bool _13045;
    if (_13036)
    {
        _13045 = abs(dRx - dLx) < creaseTol;
    }
    else
    {
        _13045 = _13036;
    }
    bool _13053;
    if (_13045)
    {
        _13053 = (dRx * dLx) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _13053 = _13045;
    }
    bool xSmooth = _13053;
    bool _13057 = uOk && dOk;
    bool _13066;
    if (_13057)
    {
        _13066 = abs(dDy - dUy) < creaseTol;
    }
    else
    {
        _13066 = _13057;
    }
    bool _13073;
    if (_13066)
    {
        _13073 = (dDy * dUy) >= (-0.0500000007450580596923828125f);
    }
    else
    {
        _13073 = _13066;
    }
    bool ySmooth = _13073;
    float dxSpan = _step;
    float dySpan = _step;
    float3 _13080;
    if (xSmooth)
    {
        _13080 = (right - left) * 0.5f;
    }
    else
    {
        float3 _13089;
        if (lOk)
        {
            _13089 = p - left;
        }
        else
        {
            float3 _13097;
            if (rOk)
            {
                _13097 = right - p;
            }
            else
            {
                _13097 = float3(_step / max(scale, 0.25f), 0.0f, 0.0f);
            }
            _13089 = _13097;
        }
        _13080 = _13089;
    }
    float3 dx = _13080;
    float3 _13114;
    if (ySmooth)
    {
        _13114 = (down - up) * 0.5f;
    }
    else
    {
        float3 _13123;
        if (uOk)
        {
            _13123 = p - up;
        }
        else
        {
            float3 _13131;
            if (dOk)
            {
                _13131 = down - p;
            }
            else
            {
                _13131 = float3(0.0f, _step / max(scale, 0.25f), 0.0f);
            }
            _13123 = _13131;
        }
        _13114 = _13123;
    }
    float3 dy = _13114;
    float fineStep = max(1.0f, ambScale);
    bool _13153 = (!lOk) && (!rOk);
    bool _13160;
    if (_13153)
    {
        _13160 = _step > (fineStep + 0.5f);
    }
    else
    {
        _13160 = _13153;
    }
    if (_13160)
    {
        float fineMaxCont = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_11 = pixel - float2(fineStep, 0.0f);
        float4 lfP = positionAt(param_11);
        float2 param_12 = pixel + float2(fineStep, 0.0f);
        float4 rfP = positionAt(param_12);
        bool _13188 = lfP.w < 0.75f;
        bool _13196;
        if (_13188)
        {
            _13196 = (lfP.w < 0.25f) == isSprite;
        }
        else
        {
            _13196 = _13188;
        }
        bool _13207;
        if (_13196)
        {
            _13207 = abs(p.z - lfP.z) < fineMaxCont;
        }
        else
        {
            _13207 = _13196;
        }
        bool lfOk = _13207;
        bool _13211 = rfP.w < 0.75f;
        bool _13219;
        if (_13211)
        {
            _13219 = (rfP.w < 0.25f) == isSprite;
        }
        else
        {
            _13219 = _13211;
        }
        bool _13230;
        if (_13219)
        {
            _13230 = abs(rfP.z - p.z) < fineMaxCont;
        }
        else
        {
            _13230 = _13219;
        }
        bool rfOk = _13230;
        if (lfOk || rfOk)
        {
            dxSpan = fineStep;
            float3 _13240;
            if (lfOk && rfOk)
            {
                _13240 = (rfP.xyz - lfP.xyz) * 0.5f;
            }
            else
            {
                float3 _13251;
                if (lfOk)
                {
                    _13251 = p - lfP.xyz;
                }
                else
                {
                    _13251 = rfP.xyz - p;
                }
                _13240 = _13251;
            }
            dx = _13240;
        }
    }
    hasVertGrad = uOk || dOk;
    bool _13272 = (!uOk) && (!dOk);
    bool _13279;
    if (_13272)
    {
        _13279 = _step > (fineStep + 0.5f);
    }
    else
    {
        _13279 = _13272;
    }
    if (_13279)
    {
        float fineMaxCont_1 = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
        float2 param_13 = pixel - float2(0.0f, fineStep);
        float4 ufP = positionAt(param_13);
        float2 param_14 = pixel + float2(0.0f, fineStep);
        float4 dfP = positionAt(param_14);
        bool _13306 = ufP.w < 0.75f;
        bool _13314;
        if (_13306)
        {
            _13314 = (ufP.w < 0.25f) == isSprite;
        }
        else
        {
            _13314 = _13306;
        }
        bool _13325;
        if (_13314)
        {
            _13325 = abs(p.z - ufP.z) < fineMaxCont_1;
        }
        else
        {
            _13325 = _13314;
        }
        bool ufOk = _13325;
        bool _13329 = dfP.w < 0.75f;
        bool _13337;
        if (_13329)
        {
            _13337 = (dfP.w < 0.25f) == isSprite;
        }
        else
        {
            _13337 = _13329;
        }
        bool _13348;
        if (_13337)
        {
            _13348 = abs(dfP.z - p.z) < fineMaxCont_1;
        }
        else
        {
            _13348 = _13337;
        }
        bool dfOk = _13348;
        hasVertGrad = ufOk || dfOk;
        if (hasVertGrad)
        {
            dySpan = fineStep;
            float3 _13359;
            if (ufOk && dfOk)
            {
                _13359 = (dfP.xyz - ufP.xyz) * 0.5f;
            }
            else
            {
                float3 _13370;
                if (ufOk)
                {
                    _13370 = p - ufP.xyz;
                }
                else
                {
                    _13370 = dfP.xyz - p;
                }
                _13359 = _13370;
            }
            dy = _13359;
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
        bool _13445;
        if (lOk)
        {
            _13445 = l2P.w < 0.25f;
        }
        else
        {
            _13445 = lOk;
        }
        bool _13456;
        if (_13445)
        {
            _13456 = abs(left.z - l2.z) < maxCont;
        }
        else
        {
            _13456 = _13445;
        }
        bool _13467;
        if (_13456)
        {
            _13467 = abs(p.z - l2.z) < maxCont2;
        }
        else
        {
            _13467 = _13456;
        }
        bool _13484;
        if (_13467)
        {
            _13484 = abs((p.z - left.z) - (left.z - l2.z)) < creaseTol;
        }
        else
        {
            _13484 = _13467;
        }
        bool l2Ok = _13484;
        bool _13492;
        if (rOk)
        {
            _13492 = r2P.w < 0.25f;
        }
        else
        {
            _13492 = rOk;
        }
        bool _13503;
        if (_13492)
        {
            _13503 = abs(r2.z - right.z) < maxCont;
        }
        else
        {
            _13503 = _13492;
        }
        bool _13514;
        if (_13503)
        {
            _13514 = abs(r2.z - p.z) < maxCont2;
        }
        else
        {
            _13514 = _13503;
        }
        bool _13531;
        if (_13514)
        {
            _13531 = abs((r2.z - right.z) - (right.z - p.z)) < creaseTol;
        }
        else
        {
            _13531 = _13514;
        }
        bool r2Ok = _13531;
        bool _13539;
        if (uOk)
        {
            _13539 = u2P.w < 0.25f;
        }
        else
        {
            _13539 = uOk;
        }
        bool _13550;
        if (_13539)
        {
            _13550 = abs(up.z - u2.z) < maxCont;
        }
        else
        {
            _13550 = _13539;
        }
        bool _13561;
        if (_13550)
        {
            _13561 = abs(p.z - u2.z) < maxCont2;
        }
        else
        {
            _13561 = _13550;
        }
        bool _13578;
        if (_13561)
        {
            _13578 = abs((p.z - up.z) - (up.z - u2.z)) < creaseTol;
        }
        else
        {
            _13578 = _13561;
        }
        bool u2Ok = _13578;
        bool _13586;
        if (dOk)
        {
            _13586 = d2P.w < 0.25f;
        }
        else
        {
            _13586 = dOk;
        }
        bool _13597;
        if (_13586)
        {
            _13597 = abs(d2.z - down.z) < maxCont;
        }
        else
        {
            _13597 = _13586;
        }
        bool _13608;
        if (_13597)
        {
            _13608 = abs(d2.z - p.z) < maxCont2;
        }
        else
        {
            _13608 = _13597;
        }
        bool _13625;
        if (_13608)
        {
            _13625 = abs((d2.z - down.z) - (down.z - p.z)) < creaseTol;
        }
        else
        {
            _13625 = _13608;
        }
        bool d2Ok = _13625;
        if ((xSmooth && l2Ok) && r2Ok)
        {
            dx = (r2 - l2) * 0.25f;
        }
        else
        {
            if (((!xSmooth) && lOk) && rOk)
            {
                float _13648;
                if (l2Ok)
                {
                    _13648 = abs((p.z - left.z) - (left.z - l2.z));
                }
                else
                {
                    _13648 = 10000.0f;
                }
                float errL = _13648;
                float _13668;
                if (r2Ok)
                {
                    _13668 = abs((r2.z - right.z) - (right.z - p.z));
                }
                else
                {
                    _13668 = 10000.0f;
                }
                float errR = _13668;
                float3 _13688;
                if (errR < errL)
                {
                    float3 _13692;
                    if (r2Ok)
                    {
                        _13692 = (r2 - p) * 0.5f;
                    }
                    else
                    {
                        _13692 = right - p;
                    }
                    _13688 = _13692;
                }
                else
                {
                    float3 _13706;
                    if (l2Ok)
                    {
                        _13706 = (p - l2) * 0.5f;
                    }
                    else
                    {
                        _13706 = p - left;
                    }
                    _13688 = _13706;
                }
                dx = _13688;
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
                float _13741;
                if (u2Ok)
                {
                    _13741 = abs((p.z - up.z) - (up.z - u2.z));
                }
                else
                {
                    _13741 = 10000.0f;
                }
                float errU = _13741;
                float _13760;
                if (d2Ok)
                {
                    _13760 = abs((d2.z - down.z) - (down.z - p.z));
                }
                else
                {
                    _13760 = 10000.0f;
                }
                float errD = _13760;
                float3 _13780;
                if (errD < errU)
                {
                    float3 _13784;
                    if (d2Ok)
                    {
                        _13784 = (d2 - p) * 0.5f;
                    }
                    else
                    {
                        _13784 = down - p;
                    }
                    _13780 = _13784;
                }
                else
                {
                    float3 _13798;
                    if (u2Ok)
                    {
                        _13798 = (p - u2) * 0.5f;
                    }
                    else
                    {
                        _13798 = p - up;
                    }
                    _13780 = _13798;
                }
                dy = _13780;
            }
        }
        float zSum = p.z * 2.0f;
        float zW = 2.0f;
        bool _13823;
        if (lOk)
        {
            _13823 = xSmooth || (!rOk);
        }
        else
        {
            _13823 = lOk;
        }
        bool _13833;
        if (_13823)
        {
            _13833 = abs(left.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _13833 = _13823;
        }
        if (_13833)
        {
            zSum += left.z;
            zW += 1.0f;
        }
        bool _13849;
        if (rOk)
        {
            _13849 = xSmooth || (!lOk);
        }
        else
        {
            _13849 = rOk;
        }
        bool _13859;
        if (_13849)
        {
            _13859 = abs(right.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _13859 = _13849;
        }
        if (_13859)
        {
            zSum += right.z;
            zW += 1.0f;
        }
        bool _13875;
        if (uOk)
        {
            _13875 = ySmooth || (!dOk);
        }
        else
        {
            _13875 = uOk;
        }
        bool _13885;
        if (_13875)
        {
            _13885 = abs(up.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _13885 = _13875;
        }
        if (_13885)
        {
            zSum += up.z;
            zW += 1.0f;
        }
        bool _13901;
        if (dOk)
        {
            _13901 = ySmooth || (!uOk);
        }
        else
        {
            _13901 = dOk;
        }
        bool _13911;
        if (_13901)
        {
            _13911 = abs(down.z - p.z) < 2.2000000476837158203125f;
        }
        else
        {
            _13911 = _13901;
        }
        if (_13911)
        {
            zSum += down.z;
            zW += 1.0f;
        }
        bool _13922 = xSmooth && l2Ok;
        bool _13933;
        if (_13922)
        {
            _13933 = abs(l2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _13933 = _13922;
        }
        if (_13933)
        {
            zSum += (l2.z * 0.5f);
            zW += 0.5f;
        }
        bool _13945 = xSmooth && r2Ok;
        bool _13955;
        if (_13945)
        {
            _13955 = abs(r2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _13955 = _13945;
        }
        if (_13955)
        {
            zSum += (r2.z * 0.5f);
            zW += 0.5f;
        }
        bool _13967 = ySmooth && u2Ok;
        bool _13977;
        if (_13967)
        {
            _13977 = abs(u2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _13977 = _13967;
        }
        if (_13977)
        {
            zSum += (u2.z * 0.5f);
            zW += 0.5f;
        }
        bool _13989 = ySmooth && d2Ok;
        bool _13999;
        if (_13989)
        {
            _13999 = abs(d2.z - p.z) < 3.0799999237060546875f;
        }
        else
        {
            _13999 = _13989;
        }
        if (_13999)
        {
            zSum += (d2.z * 0.5f);
            zW += 0.5f;
        }
        pSmooth.z = zSum / zW;
    }
    float3 rawCross = cross(dy, dx);
    float rawLen = length(rawCross);
    float3 _14023;
    if (rawLen > 9.9999997473787516355514526367188e-06f)
    {
        _14023 = rawCross / rawLen.xxx;
    }
    else
    {
        _14023 = float3(0.0f, 0.0f, 1.0f);
    }
    float3 n = _14023;
    if (n.z < 0.0f)
    {
        n = -n;
    }
    float3 nSurf = n;
    float gradJump = max(abs(dx.z) / max(dxSpan / scale, 0.5f), abs(dy.z) / max(dySpan / scale, 0.5f));
    float3 _14063;
    if (centre.w > 0.25f)
    {
        _14063 = n;
    }
    else
    {
        _14063 = normalize(lerp(n, float3(0.0f, 0.0f, 1.0f), 0.25f.xxx));
    }
    float3 normal = _14063;
    uint _14076_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _14076_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    int _14083;
    if (hasVoxels)
    {
        int2 param_19 = vSize;
        _14083 = voxelAoRows(param_19);
    }
    else
    {
        _14083 = 1;
    }
    int vAoRows = _14083;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _14110 = hasVoxels && (vAoSize > 0);
    bool _14119;
    if (_14110)
    {
        _14119 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _14119 = _14110;
    }
    bool hasColBounds = _14119;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
    bool _14140 = centre.w < 0.25f;
    bool _14149;
    if (_14140)
    {
        uint _14146_dummy_parameter;
        _14149 = int2(spvTextureSize(simMaskMap, uint(0), _14146_dummy_parameter)).x > 1;
    }
    else
    {
        _14149 = _14140;
    }
    float _14150;
    if (_14149)
    {
        _14150 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x;
    }
    else
    {
        _14150 = 0.0f;
    }
    float simMaskVal = _14150;
    float onAvatarMask = smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, simMaskVal);
    float occlusion = 1.0f;
    float3 bentNormal = normal;
    bool hasObjectGTAO = false;
    bool worldSpaceAO = true;
    float _14175;
    if (centre.w < 0.25f)
    {
        _14175 = (0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f;
    }
    else
    {
        _14175 = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
    }
    float key = _14175;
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
        bool _14217 = ambient_sunLot.w > 0.0f;
        bool _14225;
        if (_14217)
        {
            uint _14222_dummy_parameter;
            _14225 = int2(spvTextureSize(overheadMap, uint(0), _14222_dummy_parameter)).x > 1;
        }
        else
        {
            _14225 = _14217;
        }
        if (_14225)
        {
            float2 param_24 = pixel;
            float gAtHere = groundAt(param_24);
            float _14235;
            if (gAtHere > (-10000.0f))
            {
                float2 param_25 = p.xy;
                float param_26 = gAtHere / 27.7128124237060546875f;
                bool param_27 = true;
                float2 param_28 = ambient_frame.xy;
                _14235 = lotPoint(param_25, param_26, param_27, param_28).z;
            }
            else
            {
                float2 param_29 = here.xy;
                float param_30 = ambient_contact.w;
                _14235 = terrainBaseClamped(param_29, param_30);
            }
            float fallbackBaseZ = _14235;
            float2 param_31 = here.xy;
            float param_32 = fallbackBaseZ;
            float groundBaseZ = terrainBaseAt(param_31, param_32);
            riseHere = max(0.0f, here.z - groundBaseZ) * 40.0f;
        }
        else
        {
            float2 param_33 = pixel;
            bool _14277 = groundAt(param_33) < (-10000.0f);
            bool _14286;
            if (!_14277)
            {
                float2 param_34 = pixel + float2(0.0f, 4.0f);
                _14286 = groundAt(param_34) < (-10000.0f);
            }
            else
            {
                _14286 = _14277;
            }
            float _14287;
            if (_14286)
            {
                _14287 = max(20.0f, (here.z - ambient_contact.w) * 40.0f);
            }
            else
            {
                float2 param_35 = pixel;
                float param_36 = p.z;
                _14287 = riseAt(param_35, param_36);
            }
            riseHere = _14287;
        }
    }
    float _14312;
    if (centre.w > 0.25f)
    {
        _14312 = 1.0f;
    }
    else
    {
        _14312 = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    float onGround = (1.0f - smoothstep(2.0f, 6.0f, riseHere)) * _14312;
    uint _14325_dummy_parameter;
    float4 _14328;
    if (int2(spvTextureSize(liftMap, uint(0), _14325_dummy_parameter)).x > 1)
    {
        _14328 = liftMap.Load(int3(fullPx, 0));
    }
    else
    {
        _14328 = 0.0f.xxxx;
    }
    float4 lift = _14328;
    bool onSnow = lift.z > 0.5f;
    if (onSnow)
    {
        here += float3(0.5f * lift.x, 0.5f * lift.x, lift.y);
        onGround = 1.0f;
        occlusion = 1.0f;
    }
    int2 hereCell = int2(floor(here.xy + ambient_frame.w.xx));
    int storiesCount = indoorStories();
    int2 param_37 = hereCell;
    int param_38 = 0;
    float param_39 = here.z;
    float hereBase0 = floorAt(param_37, param_38, param_39);
    int candUpperRow = clamp(int(floor(((here.z - hereBase0) / 2.9500000476837158203125f) + 0.5f)), 1, max(1, (storiesCount - 1)));
    float _14392;
    if (candUpperRow < storiesCount)
    {
        int2 param_40 = hereCell;
        int param_41 = candUpperRow;
        float param_42 = -100.0f;
        _14392 = floorAt(param_40, param_41, param_42);
    }
    else
    {
        _14392 = -100.0f;
    }
    float floor2Z = _14392;
    float _14408;
    if (floor2Z > (-50.0f))
    {
        _14408 = (1.0f - smoothstep(0.07999999821186065673828125f, 0.2199999988079071044921875f, abs(here.z - floor2Z))) * smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _14408 = 0.0f;
    }
    float onLevel2Floor = _14408;
    float _14427;
    if (floor2Z > (-50.0f))
    {
        _14427 = floor2Z;
    }
    else
    {
        float _14435;
        if (candUpperRow < storiesCount)
        {
            _14435 = hereBase0 + (float(candUpperRow) * 2.9500000476837158203125f);
        }
        else
        {
            _14435 = -100.0f;
        }
        _14427 = _14435;
    }
    float seamZ = _14427;
    float rimKeyShift = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f))) * 0.100000001490116119384765625f;
    float4 built = builtSurfaceMap.Load(int3(int2(pixel), 0));
    int _14464;
    if ((centre.w < 0.25f) && (!onSnow))
    {
        _14464 = int((built.w * 4.0f) + 0.5f);
    }
    else
    {
        _14464 = 0;
    }
    int builtKind = _14464;
    bool _14476 = builtKind == 1;
    bool _14485;
    if (_14476)
    {
        int2 param_43 = hereCell;
        int param_44 = 1;
        int param_45 = 0;
        _14485 = maskCatAt(param_43, param_44, param_45) != 0;
    }
    else
    {
        _14485 = _14476;
    }
    bool _14494;
    if (_14485)
    {
        _14494 = abs(here.z - hereBase0) < 0.1500000059604644775390625f;
    }
    else
    {
        _14494 = _14485;
    }
    float _14495;
    if (_14494)
    {
        _14495 = smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
    }
    else
    {
        _14495 = 0.0f;
    }
    float onRaisedFloor = _14495;
    onGround = max(onGround, onRaisedFloor);
    float slabRim = 0.0f;
    float slabDz = 0.0f;
    bool _14515 = ((builtKind == 0) || (builtKind == 1)) && (!onSnow);
    bool _14521;
    if (_14515)
    {
        _14521 = centre.w < 0.25f;
    }
    else
    {
        _14521 = _14515;
    }
    bool _14524 = _14521 && (seamZ > (-50.0f));
    bool _14532;
    if (_14524)
    {
        _14532 = here.z >= (seamZ - 0.0599999986588954925537109375f);
    }
    else
    {
        _14532 = _14524;
    }
    bool _14540;
    if (_14532)
    {
        _14540 = here.z <= (seamZ + 0.23999999463558197021484375f);
    }
    else
    {
        _14540 = _14532;
    }
    if (_14540)
    {
        float rimStep = max(max(4.0f, ambScale * 1.75f), ((max(0.0f, here.z - seamZ) * 40.0f) + 6.5f) * scale);
        float2 param_46 = pixel + float2(0.0f, rimStep);
        float4 belowP = positionAt(param_46);
        bool dropsBelow = belowP.w >= 0.25f;
        if (!dropsBelow)
        {
            float2 param_47 = belowP.xy;
            float param_48 = belowP.z / 27.7128124237060546875f;
            bool param_49 = false;
            float2 param_50 = ambient_frame.xy;
            float3 belowLot = lotPoint(param_47, param_48, param_49, param_50);
            dropsBelow = belowLot.z < (seamZ - 0.070000000298023223876953125f);
        }
        if (dropsBelow)
        {
            float testDz = max(0.0f, (seamZ + 0.180000007152557373046875f) - here.z);
            float3 param_51 = here + float3(0.0f, 0.0f, testDz);
            float2 param_52 = p.xy - float2(0.0f, 40.0f * testDz);
            float param_53 = (key - rimKeyShift) + (0.800000011920928955078125f * testDz);
            float param_54 = 0.0f;
            float3 param_55;
            float2 param_56;
            float _14627 = matchArchWall(param_51, param_52, param_53, param_54, param_55, param_56);
            float3 tmpPos = param_55;
            float2 tmpN = param_56;
            float rimWall = _14627;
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
    uint _14647_dummy_parameter;
    bool _14654 = ((int2(spvTextureSize(simMaskMap, uint(0), _14647_dummy_parameter)).x <= 1) && (onDynamicSim < 0.9900000095367431640625f)) && hasVoxels;
    bool _14660;
    if (_14654)
    {
        _14660 = ambient_shadowView.w > 0.5f;
    }
    else
    {
        _14660 = _14654;
    }
    bool _14666;
    if (_14660)
    {
        _14666 = centre.w < 0.25f;
    }
    else
    {
        _14666 = _14660;
    }
    if (_14666)
    {
        float2 wpSelf = ambient_shadowView.xy + (p.xy * ambient_shadowView.z);
        bool _14683 = wpSelf.x >= ambient_dynShadowBounds.x;
        bool _14691;
        if (_14683)
        {
            _14691 = wpSelf.y >= ambient_dynShadowBounds.y;
        }
        else
        {
            _14691 = _14683;
        }
        bool _14699;
        if (_14691)
        {
            _14699 = wpSelf.x <= ambient_dynShadowBounds.z;
        }
        else
        {
            _14699 = _14691;
        }
        bool _14707;
        if (_14699)
        {
            _14707 = wpSelf.y <= ambient_dynShadowBounds.w;
        }
        else
        {
            _14707 = _14699;
        }
        if (_14707)
        {
            uint _14713_dummy_parameter;
            float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _14713_dummy_parameter)));
            bool _14717 = all(bool2(wpSelf.x >= 0.0f.xx.x, wpSelf.y >= 0.0f.xx.y));
            bool _14724;
            if (_14717)
            {
                _14724 = all(bool2(wpSelf.x < wSize.x, wpSelf.y < wSize.y));
            }
            else
            {
                _14724 = _14717;
            }
            if (_14724)
            {
                float wSelf = worldDepthMap.Load(int3(clamp(int2(floor(wpSelf)), int2(0, 0), int2(wSize) - int2(1, 1)), 0)).x;
                bool _14741 = wSelf < 0.99989998340606689453125f;
                bool _14751;
                if (_14741)
                {
                    _14751 = abs(((0.62000000476837158203125f - wSelf) / 0.0030000000260770320892333984375f) - key) < 0.07999999821186065673828125f;
                }
                else
                {
                    _14751 = _14741;
                }
                if (_14751)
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
        float2 param_57 = p.xy;
        float param_58 = key;
        float2 param_59 = matchedWallN;
        matchedWallPos = builtWallPoint(param_57, param_58, param_59);
        archWallMatch = 1.0f;
    }
    else
    {
        bool _14786 = builtKind == 0;
        bool _14795;
        if (!_14786)
        {
            _14795 = (builtKind == 1) && (slabRim > 0.5f);
        }
        else
        {
            _14795 = _14786;
        }
        bool _14800 = (_14795 && worldSpaceAO) && (!onSnow);
        bool _14806;
        if (_14800)
        {
            _14806 = centre.w < 0.25f;
        }
        else
        {
            _14806 = _14800;
        }
        if (((_14806 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f))
        {
            float _14823;
            if (hasVertGrad && (slabRim < 0.5f))
            {
                _14823 = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
            }
            else
            {
                _14823 = 0.0f;
            }
            float upCheck = _14823;
            float wallStoryRel = max(0.0f, (here.z - hereBase0) - (floor(max(0.0f, (here.z - hereBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f) * 2.9500000476837158203125f));
            float midWallBand = smoothstep(0.4600000083446502685546875f, 0.60000002384185791015625f, wallStoryRel) * (1.0f - smoothstep(2.6700000762939453125f, 2.809999942779541015625f, wallStoryRel));
            float upLo = lerp(0.2800000011920928955078125f, 0.560000002384185791015625f, midWallBand);
            float upHi = lerp(0.439999997615814208984375f, 0.7200000286102294921875f, midWallBand);
            if (upCheck < upHi)
            {
                float wallKey = key - (slabRim * rimKeyShift);
                float _14888;
                if (slabRim > 0.5f)
                {
                    _14888 = 0.0f;
                }
                else
                {
                    _14888 = nSurf.x;
                }
                float3 param_60 = here + float3(0.0f, 0.0f, slabDz);
                float2 param_61 = p.xy - float2(0.0f, 40.0f * slabDz);
                float param_62 = wallKey + (0.800000011920928955078125f * slabDz);
                float param_63 = _14888;
                float3 param_64;
                float2 param_65;
                float _14901 = matchArchWall(param_60, param_61, param_62, param_63, param_64, param_65);
                matchedWallPos = param_64;
                matchedWallN = param_65;
                archWallMatch = _14901;
                if (archWallMatch > 0.001000000047497451305389404296875f)
                {
                    if (slabRim > 0.5f)
                    {
                        matchedWallPos.z = here.z;
                    }
                    archWallMatch *= (1.0f - smoothstep(upLo, upHi, upCheck));
                    float _14925;
                    if (slabRim > 0.5f)
                    {
                        _14925 = 0.0f;
                    }
                    else
                    {
                        _14925 = smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, dot(here.xy - matchedWallPos.xy, matchedWallN));
                    }
                    float frontOfWall = _14925;
                    if (hasVoxels && (frontOfWall > 0.001000000047497451305389404296875f))
                    {
                        float3 param_66 = here;
                        int2 param_67 = vSize;
                        int param_68 = vHalfH;
                        float param_69 = vTopMarginHalf;
                        int2 param_70 = vSliceMax;
                        float2 param_71 = lotSz;
                        float param_72 = 0.07999999821186065673828125f;
                        float selfHull = frontOfWall * dualViewHullSolid(param_66, param_67, param_68, param_69, param_70, param_71, param_72);
                        archWallMatch *= (1.0f - smoothstep(0.180000007152557373046875f, 0.579999983310699462890625f, selfHull));
                    }
                }
            }
        }
    }
    bool _14973 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.5f);
    bool _14979;
    if (_14973)
    {
        _14979 = centre.w < 0.25f;
    }
    else
    {
        _14979 = _14973;
    }
    bool _14982 = _14979 && (onLevel2Floor < 0.25f);
    bool _14988;
    if (_14982)
    {
        _14988 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _14988 = _14982;
    }
    bool _14992 = _14988 && (riseHere > 108.0f);
    bool _14999;
    if (_14992)
    {
        float3 param_73 = here;
        _14999 = indoors(param_73) < 0.20000000298023223876953125f;
    }
    else
    {
        _14999 = _14992;
    }
    float _15000;
    if (_14999)
    {
        _15000 = (smoothstep(108.0f, 116.0f, riseHere) * smoothstep(0.319999992847442626953125f, 0.60000002384185791015625f, dot(normal, float3(0.0f, -0.866025388240814208984375f, 0.5f)))) * (1.0f - archWallMatch);
    }
    else
    {
        _15000 = 0.0f;
    }
    float highRoof = _15000;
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
    bool _15044 = (onFlatFloor > 0.5f) && worldSpaceAO;
    bool _15061;
    if (_15044)
    {
        bool _15049 = ambient_params.y > 0.001000000047497451305389404296875f;
        bool _15060;
        if (!_15049)
        {
            bool _15059;
            if (onSnow)
            {
                _15059 = ambient_contact.y > 0.0f;
            }
            else
            {
                _15059 = onSnow;
            }
            _15060 = _15059;
        }
        else
        {
            _15060 = _15049;
        }
        _15061 = _15060;
    }
    else
    {
        _15061 = _15044;
    }
    if (_15061)
    {
        float3 param_74 = here;
        wallFloor = floorWallAO(param_74);
        bool _15068 = !onSnow;
        bool _15074;
        if (_15068)
        {
            _15074 = ambient_params.y > 0.001000000047497451305389404296875f;
        }
        else
        {
            _15074 = _15068;
        }
        if (_15074)
        {
            occlusion *= (1.0f - ((0.4199999868869781494140625f * clamp(ambient_params.y, 0.0f, 1.0f)) * clamp(wallFloor, 0.0f, 1.35000002384185791015625f)));
        }
    }
    float contact = 1.0f;
    if (worldSpaceAO)
    {
        bool _15101 = (((centre.w > 0.25f) || onSnow) || (onLevel2Floor > 0.5f)) || (onRaisedFloor > 0.5f);
        bool _15121;
        if (_15101)
        {
            bool _15106 = ambient_contact.y > 0.0f;
            bool _15120;
            if (!_15106)
            {
                bool _15113 = (!onSnow) && hasVoxels;
                bool _15119;
                if (_15113)
                {
                    _15119 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _15119 = _15113;
                }
                _15120 = _15119;
            }
            else
            {
                _15120 = _15106;
            }
            _15121 = _15120;
        }
        else
        {
            _15121 = _15101;
        }
        if (_15121)
        {
            if (hasVoxels)
            {
                int levelRow = (onLevel2Floor > 0.5f) ? candUpperRow : 0;
                float voxelContact = 0.0f;
                float3 param_75 = here;
                int param_76 = levelRow;
                int2 param_77 = vSize;
                float param_78;
                float _15141 = voxelGroundAO(param_75, param_76, param_77, param_78);
                voxelContact = param_78;
                float voxelHemi = _15141;
                float borderDist = min(min(here.x, lotSz.x - here.x), min(here.y, lotSz.y - here.y));
                if ((onLevel2Floor <= 0.5f) && (borderDist < 0.3499999940395355224609375f))
                {
                    float wOff = 1.0f - smoothstep(-0.0500000007450580596923828125f, 0.3499999940395355224609375f, borderDist);
                    float offContact = 0.0f;
                    float3 param_79 = here;
                    float param_80 = scale;
                    float param_81;
                    float _15179 = offLotGroundAO(param_79, param_80, param_81);
                    offContact = param_81;
                    float offHemi = _15179;
                    voxelContact = max(voxelContact, offContact * wOff);
                    voxelHemi = max(voxelHemi, offHemi * wOff);
                }
                bool _15192 = !onSnow;
                bool _15198;
                if (_15192)
                {
                    _15198 = ambient_params.y > 0.001000000047497451305389404296875f;
                }
                else
                {
                    _15198 = _15192;
                }
                if (_15198)
                {
                    float voxelVis = 1.0f - ((0.36000001430511474609375f * clamp(ambient_params.y, 0.0f, 1.0f)) * voxelHemi);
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
                    uint _15247_dummy_parameter;
                    int2 footSize = int2(spvTextureSize(footMap, uint(0), _15247_dummy_parameter));
                    float2 invFootSize = 1.0f.xx / float2(footSize);
                    float2 at = (here.xy + ambient_frame.w.xx) * detail;
                    float best = 0.0f;
                    float sum = 0.0f;
                    int2 base = int2(floor(at - 1.5f.xx));
                    float _15360;
                    float _15368;
                    float _15376;
                    int2 _15395;
                    int2 _15401;
                    for (int qy = 0; qy < 4; qy += 2)
                    {
                        for (int qx = 0; qx < 4; qx += 2)
                        {
                            int2 qb = base + int2(qx, qy);
                            bool _15295 = (qb.x + 1) < 0;
                            bool _15303;
                            if (!_15295)
                            {
                                _15303 = (qb.y + 1) < 0;
                            }
                            else
                            {
                                _15303 = _15295;
                            }
                            bool _15312;
                            if (!_15303)
                            {
                                _15312 = qb.x >= footSize.x;
                            }
                            else
                            {
                                _15312 = _15303;
                            }
                            bool _15321;
                            if (!_15312)
                            {
                                _15321 = qb.y >= footSize.y;
                            }
                            else
                            {
                                _15321 = _15312;
                            }
                            if (_15321)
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
                                    _15360 = g.x;
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _15368 = g.y;
                                    }
                                    else
                                    {
                                        if (k == 2)
                                        {
                                            _15376 = g.z;
                                        }
                                        else
                                        {
                                            _15376 = g.w;
                                        }
                                        _15368 = _15376;
                                    }
                                    _15360 = _15368;
                                }
                                float stored = _15360;
                                if (stored >= 1.0f)
                                {
                                    continue;
                                }
                                if (k == 0)
                                {
                                    _15395 = int2(0, 1);
                                }
                                else
                                {
                                    if (k == 1)
                                    {
                                        _15401 = int2(1, 1);
                                    }
                                    else
                                    {
                                        bool2 _15407 = (k == 2).xx;
                                        _15401 = int2(_15407.x ? int2(1, 0).x : int2(0, 0).x, _15407.y ? int2(1, 0).y : int2(0, 0).y);
                                    }
                                    _15395 = _15401;
                                }
                                int2 qo = _15395;
                                int2 texel = qb + qo;
                                bool _15417 = any(bool2(texel.x < int2(0, 0).x, texel.y < int2(0, 0).y));
                                bool _15425;
                                if (!_15417)
                                {
                                    _15425 = any(bool2(texel.x >= footSize.x, texel.y >= footSize.y));
                                }
                                else
                                {
                                    _15425 = _15417;
                                }
                                if (_15425)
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
                    float3 param_82 = here;
                    float feet = max(clamp((0.819999992847442626953125f * best) + (0.0350000001490116119384765625f * sum), 0.0f, 1.0f), simFootAO(param_82));
                    uint _15485_dummy_parameter;
                    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _15485_dummy_parameter)));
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
        bool _15527 = onGround > 0.0f;
        bool _15533;
        if (_15527)
        {
            _15533 = ambient_contact.y > 0.0f;
        }
        else
        {
            _15533 = _15527;
        }
        if (_15533)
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
                    bool _15601 = any(bool2(samplePixel.x < 0.0f.xx.x, samplePixel.y < 0.0f.xx.y));
                    bool _15610;
                    if (!_15601)
                    {
                        _15610 = samplePixel.x >= ambient_extent.x;
                    }
                    else
                    {
                        _15610 = _15601;
                    }
                    bool _15619;
                    if (!_15610)
                    {
                        _15619 = samplePixel.y >= ambient_extent.y;
                    }
                    else
                    {
                        _15619 = _15610;
                    }
                    if (_15619)
                    {
                        break;
                    }
                    float2 param_83 = samplePixel;
                    float4 q = positionAt(param_83);
                    if (q.w > 0.75f)
                    {
                        continue;
                    }
                    float2 param_84 = samplePixel;
                    float param_85 = q.z;
                    float rise = riseAt(param_84, param_85);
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
    float2 _15725;
    if (length(nLot.xy) > 0.1500000059604644775390625f)
    {
        _15725 = normalize(nLot.xy);
    }
    else
    {
        _15725 = 0.0f.xx;
    }
    float2 horizN = _15725;
    float gableWall = 0.0f;
    bool _15742 = ((worldSpaceAO && (!onSnow)) && hasVertGrad) && (archWallMatch < 0.9900000095367431640625f);
    bool _15748;
    if (_15742)
    {
        _15748 = centre.w < 0.25f;
    }
    else
    {
        _15748 = _15742;
    }
    bool _15757 = ((_15748 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f);
    bool _15763;
    if (_15757)
    {
        _15763 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _15763 = _15757;
    }
    bool _15767 = _15763 && (riseHere > 102.0f);
    bool _15774;
    if (_15767)
    {
        float3 param_86 = here;
        _15774 = indoors(param_86) < 0.20000000298023223876953125f;
    }
    else
    {
        _15774 = _15767;
    }
    if (_15774)
    {
        float upAbs = abs(nUp);
        bool _15781 = upAbs < 0.319999992847442626953125f;
        bool _15788;
        if (_15781)
        {
            _15788 = length(nLot.xy) > 0.5f;
        }
        else
        {
            _15788 = _15781;
        }
        if (_15788)
        {
            gableWall = (smoothstep(102.0f, 112.0f, riseHere) * (1.0f - smoothstep(0.180000007152557373046875f, 0.319999992847442626953125f, upAbs))) * (1.0f - archWallMatch);
            if (hasVoxels && (gableWall > 0.001000000047497451305389404296875f))
            {
                float3 param_87 = here;
                int2 param_88 = vSize;
                int param_89 = vHalfH;
                float param_90 = vTopMarginHalf;
                int2 param_91 = vSliceMax;
                float2 param_92 = lotSz;
                float param_93 = 0.1599999964237213134765625f;
                float gHull = dualViewHullSolid(param_87, param_88, param_89, param_90, param_91, param_92, param_93);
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
        float3 param_94 = hereSurf + float3(insideOffset, 0.0f);
        inside = indoors(param_94);
    }
    float2 param_95 = hereSurf.xy;
    float param_96 = hereSurf.z;
    float hereRelZ = hereSurf.z - terrainBaseAt(param_95, param_96);
    float vertSkyLift = 1.0f;
    bool _15978 = ((isVertical > 0.00999999977648258209228515625f) && (!onSnow)) && (onDynamicSim < 0.5f);
    bool _15984;
    if (_15978)
    {
        _15984 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _15984 = _15978;
    }
    if (_15984)
    {
        float3 _15994;
        if ((centre.w < 0.25f) && (!worldSpaceAO))
        {
            float2 param_97 = p.xy;
            float param_98 = pSmooth.z / 27.7128124237060546875f;
            bool param_99 = false;
            float2 param_100 = ambient_frame.xy;
            _15994 = lotPoint(param_97, param_98, param_99, param_100);
        }
        else
        {
            _15994 = hereSurf;
        }
        float3 hereWall = _15994;
        float2 param_101 = hereWall.xy;
        float param_102 = hereWall.z;
        float wallRelZ = hereWall.z - terrainBaseAt(param_101, param_102);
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
        float _16094;
        if (worldSpaceAO)
        {
            float3 param_103 = hereWall;
            float2 param_104 = horizN;
            _16094 = wallCornerAO(param_103, param_104);
        }
        else
        {
            _16094 = 0.0f;
        }
        float cornerOcc = _16094;
        float cornerAO = 1.0f - ((0.3400000035762786865234375f * aoStr) * cornerOcc);
        float wallFloorZ = (hereWall.z - wallRelZ) + (storyIdx * 2.9500000476837158203125f);
        float _16122;
        if (hasVoxels && worldSpaceAO)
        {
            float3 param_105 = hereWall;
            float2 param_106 = horizN;
            float param_107 = wallFloorZ;
            int2 param_108 = vSize;
            int param_109 = vHalfH;
            float param_110 = vTopMarginHalf;
            int2 param_111 = vSliceMax;
            float2 param_112 = lotSz;
            _16122 = voxelWallAO(param_105, param_106, param_107, param_108, param_109, param_110, param_111, param_112) * (1.0f - (0.7200000286102294921875f * cornerOcc));
        }
        else
        {
            _16122 = 0.0f;
        }
        float staticWallOcc = _16122;
        float _16150;
        if (worldSpaceAO)
        {
            float3 param_113 = hereWall;
            float2 param_114 = horizN;
            _16150 = simWallProximityAO(param_113, param_114) * (1.0f - (0.64999997615814208984375f * cornerOcc));
        }
        else
        {
            _16150 = 0.0f;
        }
        float simWallOcc = _16150;
        float combinedWallOcc = max(staticWallOcc, simWallOcc);
        float vWallOcc = staticWallOcc + ((combinedWallOcc - staticWallOcc) * 0.5f);
        float vWallAO = 1.0f - ((0.439999997615814208984375f * aoStr) * vWallOcc);
        occlusion = lerp(occlusion, 1.0f, (0.7200000286102294921875f * isVertical) * cornerOcc);
        occlusion = max(((occlusion * baseAO) * cornerAO) * vWallAO, 0.2199999988079071044921875f);
    }
    float isObjectSprite = (((float(centre.w < 0.25f) * (1.0f - onFlatFloor)) * (1.0f - isVertical)) * (1.0f - roofCalm)) * (1.0f - onDynamicSim);
    bool _16218 = ((!onSnow) && (isObjectSprite > 0.00999999977648258209228515625f)) && worldSpaceAO;
    bool _16224;
    if (_16218)
    {
        _16224 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _16224 = _16218;
    }
    if (_16224)
    {
        float aoParam = clamp(ambient_params.y, 0.0f, 1.0f);
        uint _16235_dummy_parameter;
        float _16238;
        if (int2(spvTextureSize(objectAoMap, uint(0), _16235_dummy_parameter)).x > 1)
        {
            _16238 = (1.0f - objectAoMap.Load(int3(int2(gl_FragCoord.xy), 0)).x) * isObjectSprite;
        }
        else
        {
            _16238 = 0.0f;
        }
        float creviceOcc = _16238;
        float2 fineScene = (pixel - ambient_view.xy) / max(scale, 0.25f).xx;
        float2 param_115 = fineScene;
        float param_116 = pSmooth.z / 27.7128124237060546875f;
        bool param_117 = false;
        float2 param_118 = ambient_frame.xy;
        float3 hereObj = lotPoint(param_115, param_116, param_117, param_118);
        float2 param_119 = hereObj.xy;
        float param_120 = hereObj.z;
        float hereObjRelZ = hereObj.z - terrainBaseAt(param_119, param_120);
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
            bool _16338;
            if (hasVoxels)
            {
                _16338 = all(bool2(hereObj.xy.x >= 0.0f.xx.x, hereObj.xy.y >= 0.0f.xx.y));
            }
            else
            {
                _16338 = hasVoxels;
            }
            bool _16346;
            if (_16338)
            {
                _16346 = all(bool2(hereObj.xy.x < lotSz.x, hereObj.xy.y < lotSz.y));
            }
            else
            {
                _16346 = _16338;
            }
            if (_16346)
            {
                float2 param_121 = hereObj.xy;
                int param_122 = spriteRow;
                int2 param_123 = vSize;
                float3 selfGround = sampleBakedGroundAO(param_121, param_122, param_123);
                selfBase = clamp((0.23999999463558197021484375f + (selfGround.x * 0.579999983310699462890625f)) + (selfGround.y * 0.36000001430511474609375f), 0.0f, 1.0f);
            }
            float rootFade = 1.0f - smoothstep(0.0199999995529651641845703125f, 0.2599999904632568359375f, storySpriteZ);
            worldSpriteOcc += ((0.25f * selfBase) * rootFade);
        }
        float3 param_124 = hereObj;
        int param_125 = spriteRow;
        float param_126 = storySpriteZ;
        float wallCrevice = spriteWallProximityAO(param_124, param_125, param_126) * (1.0f - smoothstep(2.599999904632568359375f, 2.9500000476837158203125f, storySpriteZ));
        worldSpriteOcc += (0.25f * wallCrevice);
        worldSpriteOcc = clamp(worldSpriteOcc, 0.0f, 0.439999997615814208984375f) * isObjectSprite;
        float combinedObjOcc = 1.0f - ((1.0f - creviceOcc) * (1.0f - (worldSpriteOcc * (1.0f - (0.449999988079071044921875f * creviceOcc)))));
        occlusion = max(occlusion * (1.0f - (aoParam * combinedObjOcc)), 0.2199999988079071044921875f);
    }
    float lit = 1.0f;
    float litColumn = 1.0f;
    float litShell = 1.0f;
    float window = 0.0f;
    bool _16421 = ambient_sunLot.w > 0.0f;
    bool _16427;
    if (_16421)
    {
        _16427 = ambient_params.z > 0.001000000047497451305389404296875f;
    }
    else
    {
        _16427 = _16421;
    }
    bool _16436;
    if (_16427)
    {
        uint _16433_dummy_parameter;
        _16436 = int2(spvTextureSize(sunShadowMap, uint(0), _16433_dummy_parameter)).x > 1;
    }
    else
    {
        _16436 = _16427;
    }
    if (_16436)
    {
        float4 sunTap = sunShadowMap.Load(int3(int2(gl_FragCoord.xy), 0));
        lit = sunTap.x;
        window = sunTap.y;
        litColumn = sunTap.z;
        litShell = sunTap.w;
    }
    float shadowStr = clamp(((ambient_params.z * lerp(1.0f, 0.680000007152557373046875f, inside)) * (1.0f + ((0.2800000011920928955078125f * isVertical) * (1.0f - (0.550000011920928955078125f * inside))))) * lerp(1.0f, 0.7200000286102294921875f, roofCalm), 0.0f, 0.85000002384185791015625f);
    float shadow = lerp(1.0f, lit, shadowStr);
    float3 lampLight = 0.0f.xxx;
    float3 fireLight = 0.0f.xxx;
    float maxNearBulb = 0.0f;
    int lampCount = int(ambient_lamp.x);
    float reach = ambient_lamp.y;
    bool sides = ambient_sunLot.w > 0.0f;
    float tFire = ambient_weather.z;
    float3 pLamp = float3(p.xy, ((here.x + here.y) + (0.800000011920928955078125f * here.z)) * 27.7128124237060546875f);
    float3 spriteLampNormal = normalize(lerp(nSurf, float3(0.0f, 0.0f, 1.0f), max(lerp(0.36000001430511474609375f, 0.85000002384185791015625f, onDynamicSim), 0.7799999713897705078125f * isObjectSprite).xxx));
    float3 _16523;
    if (centre.w > 0.25f)
    {
        _16523 = nSurf;
    }
    else
    {
        _16523 = normalize(lerp(spriteLampNormal, nSurf, onLevel2Floor.xxx));
    }
    float3 lampNormal = _16523;
    float fireGainEst = ambient_lamp.z * lerp(2.349999904632568359375f, 1.14999997615814208984375f, smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, ambient_lamp.z));
    bool _16545 = lampCount > 0;
    bool _16558;
    if (_16545)
    {
        bool _16550 = ambient_lamp.z > 0.001000000047497451305389404296875f;
        bool _16557;
        if (!_16550)
        {
            _16557 = ambient_extent.z > 5.5f;
        }
        else
        {
            _16557 = _16550;
        }
        _16558 = _16557;
    }
    else
    {
        _16558 = _16545;
    }
    if (_16558)
    {
        float _16652;
        float _16708;
        float _16749;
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
                _16652 = reach * (1.41999995708465576171875f + (0.07999999821186065673828125f * flicker01));
            }
            else
            {
                _16652 = reach * 1.35000002384185791015625f;
            }
            float lampReach = _16652;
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
                _16708 = clamp((dot(lampNormal, direction_1) * 0.64999997615814208984375f) + 0.3499999940395355224609375f, 0.0f, 1.0f);
            }
            else
            {
                _16708 = clamp((dot(lampNormal, direction_1) * 0.7200000286102294921875f) + 0.2800000011920928955078125f, 0.0f, 1.0f);
            }
            float facing = _16708;
            facing = lerp(facing, 1.0f, nearBulb);
            float rawContrib = ((strength * flicker) * falloff) * facing;
            if (rawContrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            bool _16744 = ambient_extent.z < 0.5f;
            bool _16760;
            if (_16744)
            {
                if (isFire)
                {
                    _16749 = fireGainEst;
                }
                else
                {
                    _16749 = ambient_lamp.z;
                }
                _16760 = (rawContrib * _16749) < 0.0005000000237487256526947021484375f;
            }
            else
            {
                _16760 = _16744;
            }
            if (_16760)
            {
                continue;
            }
            float3 lampLot = 0.0f.xxx;
            float sameSide = 1.0f;
            if (sides)
            {
                float2 param_127 = lamp.xy;
                float param_128 = lamp.z;
                bool param_129 = false;
                float2 param_130 = ambient_frame.xy;
                lampLot = lotPoint(param_127, param_128, param_129, param_130);
                float3 param_131 = lampLot;
                bool _16784 = indoors(param_131) > 0.25f;
                bool _16804;
                if (_16784)
                {
                    bool _16788 = roofCalm > 0.20000000298023223876953125f;
                    bool _16803;
                    if (!_16788)
                    {
                        bool _16793 = inside < 0.25f;
                        bool _16802;
                        if (_16793)
                        {
                            _16802 = hereSurf.z > (lampLot.z + 1.0f);
                        }
                        else
                        {
                            _16802 = _16793;
                        }
                        _16803 = _16802;
                    }
                    else
                    {
                        _16803 = _16788;
                    }
                    _16804 = _16803;
                }
                else
                {
                    _16804 = _16784;
                }
                if (_16804)
                {
                    continue;
                }
                float3 param_132 = hereSurf;
                float3 param_133 = lampLot;
                float param_134 = onFlatFloor;
                sameSide = lampFloorVis(param_132, param_133, param_134);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
                float3 param_135 = hereSurf;
                float3 param_136 = lampLot;
                float param_137 = onFlatFloor;
                float2 param_138 = horizN;
                sameSide *= lampWallVis(param_135, param_136, param_137, param_138);
                if (sameSide <= 0.00999999977648258209228515625f)
                {
                    continue;
                }
            }
            float contrib = rawContrib * sameSide;
            if (contrib < 0.00120000005699694156646728515625f)
            {
                continue;
            }
            falloff *= smoothstep(0.00120000005699694156646728515625f, 0.0035000001080334186553955078125f, contrib);
            maxNearBulb = max(maxNearBulb, nearBulb * clamp((strength * falloff) * sameSide, 0.0f, 1.0f));
            float3 param_139 = hereSurf;
            float3 param_140 = lampLot;
            float param_141 = onFlatFloor;
            float param_142 = isVertical;
            float param_143 = nUp;
            float2 param_144 = lerp(horizN, 0.0f.xx, onDynamicSim.xx);
            bool param_145 = isFire;
            float param_146 = onDynamicSim;
            float open = lampMarch(param_139, param_140, param_141, param_142, param_143, param_144, param_145, param_146);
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
    float _16944;
    if (ambient_tone.w >= 0.0f)
    {
        _16944 = clamp(ambient_tone.w, 0.0f, 1.0f);
    }
    else
    {
        _16944 = 0.5f + (0.449999988079071044921875f * lowSun);
    }
    float dayProgress = _16944;
    float param_147 = dayProgress;
    float3 param_148;
    float3 param_149;
    float3 param_150;
    dayPalette(param_147, param_148, param_149, param_150);
    float3 warmSun = param_148;
    float3 coolShade = param_149;
    float3 dayWindowColor = param_150;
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
    float3 totalLamps = lamps + fires;
    float outdoor = 1.0f - inside;
    float sunWeight = lerp(1.0f, 0.699999988079071044921875f, inside);
    float3 sunViewDir = normalize(ambient_light.xyz + float3(0.0f, 0.0f, 9.9999997473787516355514526367188e-05f));
    float keyWrap = dot(normal, sunViewDir);
    float _17043;
    if (hasObjectGTAO)
    {
        _17043 = lerp(1.0f, smoothstep(-0.4199999868869781494140625f, 0.519999980926513671875f, dot(bentNormal, sunViewDir)), 0.4199999868869781494140625f * isObjectSprite);
    }
    else
    {
        _17043 = 1.0f;
    }
    float bentSunOcc = _17043;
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
    bool _17184 = !onSnow;
    bool _17193;
    if (_17184)
    {
        uint _17190_dummy_parameter;
        _17193 = int2(spvTextureSize(sceneColorMap, uint(0), _17190_dummy_parameter)).x > 1;
    }
    else
    {
        _17193 = _17184;
    }
    if (_17193)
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
    float3 _17234;
    if (((!onSnow) && hasSceneAlbedo) && (occlusion < 0.999000012874603271484375f))
    {
        float param_151 = occlusion;
        float3 param_152 = bounceAlbedo;
        _17234 = lerp(occlusion.xxx, multiBounceAO(param_151, param_152), lerp(0.63999998569488525390625f, 0.2599999904632568359375f, isObjectSprite).xxx);
    }
    else
    {
        _17234 = occlusion.xxx;
    }
    float3 mbOcc = _17234;
    bool _17257 = (!onSnow) && worldSpaceAO;
    bool _17263;
    if (_17257)
    {
        _17263 = ambient_params.y > 0.001000000047497451305389404296875f;
    }
    else
    {
        _17263 = _17257;
    }
    float3 _17264;
    if (_17263)
    {
        float3 param_153 = hereSurf;
        float2 param_154 = horizN;
        float2 param_155 = nLot.xy;
        float param_156 = isVertical;
        float param_157 = onFlatFloor;
        float param_158 = onDynamicSim;
        int param_159 = storiesCount;
        _17264 = gatherRoomBounceGI(param_153, param_154, param_155, param_156, param_157, param_158, param_159);
    }
    else
    {
        _17264 = 0.0f.xxx;
    }
    float3 roomBounceGI = _17264;
    float bounceShadeMask = (1.0f - ((0.680000007152557373046875f * lit) * clamp(shadowStr * 1.60000002384185791015625f, 0.0f, 1.0f))) * lerp(0.2199999988079071044921875f, 1.0f, inside);
    float3 giTerm = (roomBounceGI * ((0.300000011920928955078125f * clamp(ambient_params.y, 0.0f, 1.2000000476837158203125f)) * bounceShadeMask)) * lerp(1.0f.xxx, mbOcc, 0.449999988079071044921875f.xxx);
    float effVertGrad = lerp(lerp(vertSkyLift, lerp(vertSkyLift, 1.0299999713897705078125f, 0.2199999988079071044921875f), lit * shadowActive), 1.0f, 0.64999997615814208984375f * maxNearBulb);
    float3 envBase = lerp(1.0f.xxx, hemiGI, giStrength.xxx) * (((dirShade * effVertGrad) * sunBloom) * ambient_lamp.w);
    float3 skyTerm = envBase * (1.0f - shadowStr);
    float3 sunTerm = (envBase * (shadowStr * lit)) + (windowColor * ((0.2199999988079071044921875f * ambient_contact.z) * window));
    float3 ambOcc = lerp(mbOcc * contact, 1.0f.xxx, maxNearBulb.xxx);
    float sunOccCouple = max(lerp(0.07999999821186065673828125f, 0.37999999523162841796875f, isVertical), 0.680000007152557373046875f * isObjectSprite);
    float3 sunMicroOcc = lerp(lerp(1.0f.xxx, mbOcc, sunOccCouple.xxx) * lerp(1.0f, contact, 0.2599999904632568359375f), 1.0f.xxx, maxNearBulb.xxx);
    float3 lampOcc = lerp(lerp(1.0f.xxx, mbOcc, 0.519999980926513671875f.xxx) * lerp(1.0f, contact, 0.579999983310699462890625f), 1.0f.xxx, maxNearBulb.xxx);
    float3 light = (((ambOcc * skyTerm) + (sunMicroOcc * sunTerm)) + (lampOcc * totalLamps)) + giTerm;
    float daylight = 1.0f - nightFactor;
    float3 sunTint = lerp(coolShade, warmSun, lit.xxx);
    sunTint /= dot(sunTint, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)).xxx;
    float fireShare = dot(fires, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / ((ambient_lamp.w + dot(fires, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f))) + 9.9999997473787516355514526367188e-05f);
    float3 tint = lerp(1.0f.xxx, sunTint, (((clamp(ambient_tone.x, 0.0f, 1.35000002384185791015625f) * daylight) * lerp(1.0f, 0.64999997615814208984375f, inside)) * (1.0f - (0.85000002384185791015625f * fireShare))).xxx);
    float _17445;
    if (dayProgress < 0.5f)
    {
        _17445 = smoothstep(0.550000011920928955078125f, 0.800000011920928955078125f, nightFactor) * (1.0f - smoothstep(0.85000002384185791015625f, 0.980000019073486328125f, nightFactor));
    }
    else
    {
        _17445 = smoothstep(0.2800000011920928955078125f, 0.579999983310699462890625f, nightFactor) * (1.0f - smoothstep(0.7200000286102294921875f, 0.959999978542327880859375f, nightFactor));
    }
    float twilight = _17445;
    float3 blueHour = float3(0.863165557384490966796875f, 0.99945485591888427734375f, 1.40832269191741943359375f);
    float lampShare = dot(totalLamps, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / ((ambient_lamp.w + dot(totalLamps, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f))) + 9.9999997473787516355514526367188e-05f);
    tint = lerp(tint, blueHour, ((((twilight * lerp(1.0f, 0.3499999940395355224609375f, inside)) * ambient_tone.x) * 0.699999988079071044921875f) * (1.0f - lampShare)).xxx);
    float3 moonLit = float3(0.63999998569488525390625f, 0.819999992847442626953125f, 1.37999999523162841796875f);
    float3 moonShade = float3(0.540000021457672119140625f, 0.7200000286102294921875f, 1.440000057220458984375f);
    float3 moon = lerp(moonShade, moonLit, lit.xxx);
    tint = lerp(tint, moon, (((nightFactor * lerp(1.0f, 0.4199999868869781494140625f, inside)) * 0.87999999523162841796875f) * (1.0f - lampShare)).xxx);
    light *= tint;
    bool _17520 = nightFactor > 0.0500000007450580596923828125f;
    bool _17526;
    if (_17520)
    {
        _17526 = ambient_sunLot.w > 0.0f;
    }
    else
    {
        _17526 = _17520;
    }
    bool _17532;
    if (_17526)
    {
        _17532 = centre.w > 0.25f;
    }
    else
    {
        _17532 = _17526;
    }
    if (_17532)
    {
        float3 param_160 = here;
        float param_161 = onGround;
        float2 spill = windowSpillInfo(param_160, param_161);
        float3 spillColor = lerp(float3(1.0f, 0.819999992847442626953125f, 0.579999983310699462890625f), float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f), spill.y.xxx);
        light += (spillColor * (((occlusion * 0.699999988079071044921875f) * nightFactor) * spill.x));
    }
    bool _17560 = ambient_weather.x > 0.60000002384185791015625f;
    bool _17567;
    if (!_17560)
    {
        _17567 = ambient_skyExtra.z > 0.5f;
    }
    else
    {
        _17567 = _17560;
    }
    bool _17573;
    if (_17567)
    {
        _17573 = ambient_skyExtra.y < 0.5f;
    }
    else
    {
        _17573 = _17567;
    }
    if (_17573)
    {
        float lSlot = floor(ambient_weather.z / 7.0f);
        float _17585;
        if (ambient_skyExtra.z > 0.5f)
        {
            _17585 = 0.550000011920928955078125f;
        }
        else
        {
            _17585 = (ambient_weather.x - 0.60000002384185791015625f) * 1.60000002384185791015625f;
        }
        float lChance = _17585;
        float2 param_162 = float2(lSlot, 3.0f);
        float lStrikes = step(hash12(param_162), lChance);
        float2 param_163 = float2(lSlot, 7.0f);
        float lDt = ((ambient_weather.z - (lSlot * 7.0f)) - 1.0f) - (4.0f * hash12(param_163));
        float _17617;
        if (lDt < 0.0f)
        {
            _17617 = 0.0f;
        }
        else
        {
            float _17627;
            if (lDt < 0.180000007152557373046875f)
            {
                _17627 = 0.0f;
            }
            else
            {
                _17627 = 0.699999988079071044921875f * exp((-(lDt - 0.180000007152557373046875f)) * 9.0f);
            }
            _17617 = exp((-lDt) * 10.0f) + _17627;
        }
        float lFlash = _17617;
        lFlash = clamp(lFlash * lStrikes, 0.0f, 1.0f);
        light += ((float3(0.85000002384185791015625f, 0.949999988079071044921875f, 1.25f) * occlusion) * ((lFlash * 0.75f) * lerp(0.550000011920928955078125f, 1.0f, outdoor)));
    }
    float _17660;
    if (ambient_skyExtra.x > 0.5f)
    {
        _17660 = 0.0f;
    }
    else
    {
        _17660 = ambient_weather.y * outdoor;
    }
    float rawWet = _17660;
    float3 param_164 = here;
    float wet = rawWet * architecturalExposure(param_164);
    float standing = 0.0f;
    if (rawWet > 0.0f)
    {
        bool _17683 = centre.w < 0.25f;
        bool _17689;
        if (_17683)
        {
            _17689 = ambient_sunLot.w > 0.0f;
        }
        else
        {
            _17689 = _17683;
        }
        bool _17701;
        if (_17689)
        {
            float2 param_165 = pixel;
            float3 param_166 = p;
            float3 param_167 = here;
            float3 param_168 = nSurf;
            _17701 = isRainRoofPixel(param_165, param_166, param_167, param_168);
        }
        else
        {
            _17701 = _17689;
        }
        bool onRoof = _17701;
        if (onRoof)
        {
            float3 param_169 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
            float roofWet = rawWet * architecturalExposure(param_169);
            float2 param_170 = here.xy;
            float2 source = lotSource(param_170);
            float2 a = mul(source, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
            float2 b = mul(source, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
            float2 param_171 = (a / 1.89999997615814208984375f.xx) + 5.30000019073486328125f.xx;
            float2 param_172 = (b / 0.85000002384185791015625f.xx) + 19.700000762939453125f.xx;
            float2 param_173 = float2((source.x * 2.599999904632568359375f) + (here.z * 0.4000000059604644775390625f), (source.y * 2.599999904632568359375f) - (here.z * 0.4000000059604644775390625f));
            float roofField = ((0.550000011920928955078125f * smoothNoise(param_171)) + (0.300000011920928955078125f * smoothNoise(param_172))) + (0.1500000059604644775390625f * smoothNoise(param_173));
            float spread = smoothstep(0.07999999821186065673828125f, 0.819999992847442626953125f, roofWet);
            float roofPatch = smoothstep(lerp(0.62000000476837158203125f, 0.07999999821186065673828125f, spread), lerp(0.800000011920928955078125f, 0.3400000035762786865234375f, spread), roofField) * smoothstep(0.0500000007450580596923828125f, 0.2599999904632568359375f, roofWet);
            float roofFull = smoothstep(0.449999988079071044921875f, 0.87999999523162841796875f, roofWet);
            float roofSoak = max(roofPatch, roofFull * (0.800000011920928955078125f + (0.20000000298023223876953125f * smoothstep(0.20000000298023223876953125f, 0.800000011920928955078125f, roofField))));
            float3 roofTint = lerp(float3(0.62000000476837158203125f, 0.64999997615814208984375f, 0.699999988079071044921875f), float3(0.5f, 0.540000021457672119140625f, 0.60000002384185791015625f), ((roofFull * 0.64999997615814208984375f) + (smoothstep(0.449999988079071044921875f, 0.85000002384185791015625f, roofField) * 0.3499999940395355224609375f)).xxx);
            light *= lerp(1.0f.xxx, roofTint, roofSoak.xxx);
            standing = clamp(roofSoak * lerp(0.3499999940395355224609375f, 0.7200000286102294921875f, smoothstep(0.3499999940395355224609375f, 0.800000011920928955078125f, roofField)), 0.0f, 0.7799999713897705078125f);
            if ((ambient_weather.x > 0.0f) && (roofSoak > 0.20000000298023223876953125f))
            {
                float2 rg = (source * 4.19999980926513671875f) + float2(here.z * 0.699999988079071044921875f, (-here.z) * 0.5f);
                float2 rid = floor(rg);
                float2 param_174 = rid + 11.30000019073486328125f.xx;
                float2 param_175 = rid + 23.700000762939453125f.xx;
                float2 rdrop = (rid + 0.25f.xx) + (float2(hash12(param_174), hash12(param_175)) * 0.5f);
                float2 param_176 = rid + 5.099999904632568359375f.xx;
                float rage = frac((ambient_weather.z * (1.10000002384185791015625f + (0.64999997615814208984375f * ambient_weather.x))) + hash12(param_176));
                float ring = (1.0f - smoothstep(0.0f, 0.07999999821186065673828125f, abs(length(rg - rdrop) - (rage * 0.319999992847442626953125f)))) * (1.0f - rage);
                light *= (1.0f + (((0.1599999964237213134765625f * ring) * roofSoak) * ambient_weather.x));
            }
            else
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
                    float2 param_177 = here.xy;
                    float2 source_1 = lotSource(param_177);
                    float2 a_1 = mul(source_1, float2x2(float2(0.800000011920928955078125f, 0.60000002384185791015625f), float2(-0.60000002384185791015625f, 0.800000011920928955078125f)));
                    float2 b_1 = mul(source_1, float2x2(float2(0.2800000011920928955078125f, -0.959999978542327880859375f), float2(0.959999978542327880859375f, 0.2800000011920928955078125f)));
                    float2 c = mul(source_1, float2x2(float2(-0.60000002384185791015625f, 0.800000011920928955078125f), float2(-0.800000011920928955078125f, -0.60000002384185791015625f)));
                    float2 param_178 = a_1 / 2.400000095367431640625f.xx;
                    float2 param_179 = (b_1 / 1.14999997615814208984375f.xx) + 13.0f.xx;
                    float2 param_180 = (c / 0.550000011920928955078125f.xx) + 29.0f.xx;
                    float field = ((0.519999980926513671875f * smoothNoise(param_178)) + (0.3300000131130218505859375f * smoothNoise(param_179))) + (0.1500000059604644775390625f * smoothNoise(param_180));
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
