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
        bool _10689 = (hMax < 1.0f) && (vMax < 1.0f);
        bool _10698;
        if (_10689)
        {
            _10698 = abs(dL2 - dR2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _10698 = _10689;
        }
        bool _10706;
        if (_10698)
        {
            _10706 = abs(dU2 - dD2) < 0.00179999996908009052276611328125f;
        }
        else
        {
            _10706 = _10698;
        }
        if (_10706)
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
    bool _10788 = bridge < 1.0f;
    bool _10796;
    if (_10788)
    {
        _10796 = (rawDepth - bridge) > 0.000349999987520277500152587890625f;
    }
    else
    {
        _10796 = _10788;
    }
    return _10796 ? bridge : rawDepth;
}

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _669;
    if ((orient & 1) == 0)
    {
        _669 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _669 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _669;
    int margin = int(ambient_frame.w + 0.5f);
    int _690;
    if (hTiles > 0)
    {
        _690 = hTiles + (2 * margin);
    }
    else
    {
        _690 = size.x;
    }
    return _690;
}

int indoorStories()
{
    uint _708_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _708_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _330;
    if (terrain)
    {
        _330 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _330 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _330;
    float _354;
    if (terrain)
    {
        _354 = key;
    }
    else
    {
        _354 = key - (0.800000011920928955078125f * h);
    }
    float s = _354;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _634;
    if (ground < 1.0f)
    {
        _634 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _634 = -100000.0f;
    }
    return _634;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1409 = size.x <= 0.0f;
    bool _1416;
    if (!_1409)
    {
        _1416 = size.y <= 0.0f;
    }
    else
    {
        _1416 = _1409;
    }
    if (_1416)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1429;
    if (orientation == 1)
    {
        _1429 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1443;
        if (orientation == 2)
        {
            _1443 = size - _point;
        }
        else
        {
            float2 _1452;
            if (orientation == 3)
            {
                _1452 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1452 = _point;
            }
            _1443 = _1452;
        }
        _1429 = _1443;
    }
    float2 source = _1429;
    uint _1471_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1471_dummy_parameter));
    bool _1478 = mapSize.y >= (mapSize.x * 2);
    bool _1484;
    if (_1478)
    {
        _1484 = mapSize.x > 1;
    }
    else
    {
        _1484 = _1478;
    }
    int2 _1485;
    if (_1484)
    {
        _1485 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1485 = mapSize;
    }
    int2 baseSize = _1485;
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
    float2 _1269;
    if (orientation == 1)
    {
        _1269 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1283;
        if (orientation == 2)
        {
            _1283 = size - _point;
        }
        else
        {
            float2 _1292;
            if (orientation == 3)
            {
                _1292 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1292 = _point;
            }
            _1283 = _1292;
        }
        _1269 = _1283;
    }
    float2 source = _1269;
    bool _1311 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _1319;
    if (!_1311)
    {
        _1319 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _1319 = _1311;
    }
    if (_1319)
    {
        return fallback;
    }
    uint _1328_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1328_dummy_parameter));
    bool _1335 = mapSize.y >= (mapSize.x * 2);
    bool _1341;
    if (_1335)
    {
        _1341 = mapSize.x > 1;
    }
    else
    {
        _1341 = _1335;
    }
    int2 _1342;
    if (_1341)
    {
        _1342 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1342 = mapSize;
    }
    int2 baseSize = _1342;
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
    float _3145;
    if (slope > 0.100000001490116119384765625f)
    {
        _3145 = max(0.0f, (z - ground) / ((slope * 4.0f) / 3.0f));
    }
    else
    {
        _3145 = 0.0f;
    }
    return _3145;
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _728 = (row < 0) || (row >= stories);
    bool _735;
    if (!_728)
    {
        _735 = at.x < 0;
    }
    else
    {
        _735 = _728;
    }
    bool _742;
    if (!_735)
    {
        _742 = at.y < 0;
    }
    else
    {
        _742 = _735;
    }
    bool _751;
    if (!_742)
    {
        _751 = at.x >= size.x;
    }
    else
    {
        _751 = _742;
    }
    bool _759;
    if (!_751)
    {
        _759 = at.y >= bandH;
    }
    else
    {
        _759 = _751;
    }
    if (_759)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _770 = band < 0;
    bool _781;
    if (!_770)
    {
        _781 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _781 = _770;
    }
    if (_781)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _963_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _963_dummy_parameter));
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
    float _1000;
    if (code == 0)
    {
        _1000 = fallback;
    }
    else
    {
        _1000 = (ambient_contact.w + (float(row) * 2.9500000476837158203125f)) + (float(code - 1) / 8.0f);
    }
    return _1000;
}

float matchArchWall(float3 rawHere, float2 sceneXY, float rawKey, float nSurfX, out float3 outWallPos, out float2 outWallN)
{
    outWallPos = rawHere;
    outWallN = 0.0f.xx;
    uint _5349_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _5349_dummy_parameter));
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
    float _5487;
    int _5535;
    int _5542;
    int _5564;
    float _5585;
    float _5705;
    float _5726;
    float2 _5746;
    float2 _5753;
    float2 _5764;
    float2 _5780;
    float2 _5791;
    float2 _5798;
    bool _5955;
    float _6115;
    for (int cy = 0; cy <= 1; cy++)
    {
        for (int cx = 0; cx <= 1; cx++)
        {
            int2 cell = baseCell + int2(cx, cy);
            bool _5444 = cell.x < 0;
            bool _5451;
            if (!_5444)
            {
                _5451 = cell.y < 0;
            }
            else
            {
                _5451 = _5444;
            }
            bool _5460;
            if (!_5451)
            {
                _5460 = cell.x >= mSize.x;
            }
            else
            {
                _5460 = _5451;
            }
            bool _5468;
            if (!_5460)
            {
                _5468 = cell.y >= bandH;
            }
            else
            {
                _5468 = _5460;
            }
            if (_5468)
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
                _5487 = terrainBaseAt(param_11, param_12);
            }
            else
            {
                _5487 = ambient_contact.w + (float(baseCode - 1) / 8.0f);
            }
            float base0 = _5487;
            int rBase = clamp(int(floor((shifted.z - base0) / 2.9500000476837158203125f)), 0, stories - 1);
            int wBits = 0;
            for (int rOff = 0; rOff <= 2; rOff++)
            {
                if (rOff == 0)
                {
                    _5535 = rBase;
                }
                else
                {
                    if (rOff == 1)
                    {
                        _5542 = rBase - 1;
                    }
                    else
                    {
                        _5542 = rBase + 1;
                    }
                    _5535 = _5542;
                }
                int r = _5535;
                if ((r < 0) || (r >= stories))
                {
                    continue;
                }
                if (r == 0)
                {
                    _5564 = baseCode;
                }
                else
                {
                    int2 param_13 = cell;
                    int param_14 = 1;
                    int param_15 = r;
                    int2 param_16 = mSize;
                    int param_17 = bandH;
                    int param_18 = stories;
                    _5564 = maskCatFast(param_13, param_14, param_15, param_16, param_17, param_18);
                }
                int rowCode = _5564;
                if (rowCode == 0)
                {
                    _5585 = base0 + (float(r) * 2.9500000476837158203125f);
                }
                else
                {
                    _5585 = (ambient_contact.w + (float(r) * 2.9500000476837158203125f)) + (float(rowCode - 1) / 8.0f);
                }
                float floorZ = _5585;
                bool _5610 = shifted.z < (floorZ - 0.1599999964237213134765625f);
                bool _5621;
                if (!_5610)
                {
                    _5621 = shifted.z > ((floorZ + 2.9500000476837158203125f) + 0.07999999821186065673828125f);
                }
                else
                {
                    _5621 = _5610;
                }
                if (_5621)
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
                bool2 _5700 = (d <= 1).xx;
                float2 wn = float2(_5700.x ? float2(1.0f, 0.0f).x : float2(0.0f, 1.0f).x, _5700.y ? float2(1.0f, 0.0f).y : float2(0.0f, 1.0f).y);
                if (d <= 1)
                {
                    _5705 = clamp(atS.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _5705 = clamp(atS.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pS = _5705;
                if (d <= 1)
                {
                    _5726 = clamp(atR.y - cMin.y, -0.20000000298023223876953125f, 1.0f);
                }
                else
                {
                    _5726 = clamp(atR.x - cMin.x, -0.20000000298023223876953125f, 1.0f);
                }
                float pR = _5726;
                if (d == 0)
                {
                    _5746 = cMin;
                }
                else
                {
                    if (d == 1)
                    {
                        _5753 = float2(cMax.x, cMin.y);
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _5764 = cMin;
                        }
                        else
                        {
                            _5764 = float2(cMin.x, cMax.y);
                        }
                        _5753 = _5764;
                    }
                    _5746 = _5753;
                }
                float2 segA = _5746;
                if (d == 0)
                {
                    _5780 = float2(cMin.x, cMax.y);
                }
                else
                {
                    if (d == 1)
                    {
                        _5791 = cMax;
                    }
                    else
                    {
                        if (d == 2)
                        {
                            _5798 = float2(cMax.x, cMin.y);
                        }
                        else
                        {
                            _5798 = cMax;
                        }
                        _5791 = _5798;
                    }
                    _5780 = _5791;
                }
                float2 segB = _5780;
                float2 clS = lerp(segA, segB, pS.xx);
                float2 clR = lerp(segA, segB, pR.xx);
                float dS = length(atS - clS);
                float dR = length(atR - clR);
                bool useR = (dot(atR - clR, wn) >= (-0.0199999995529651641845703125f)) && (dR < dS);
                float dist = useR ? dR : dS;
                float w = 1.0f - smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, dist);
                if (w > 0.0f)
                {
                    bool2 _5862 = useR.xx;
                    float2 closest = float2(_5862.x ? clR.x : clS.x, _5862.y ? clR.y : clS.y);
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
                            _5955 = (column > 0.0f) || (column < (-1.0f));
                        }
                        else
                        {
                            _5955 = (column < 0.0f) || (column > 1.0f);
                        }
                        bestOverhangs = _5955;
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
                    bool2 _6072 = useR_1.xx;
                    float2 closest_1 = float2(_6072.x ? clR_1.x : clS_1.x, _6072.y ? clR_1.y : clS_1.y);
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
                        _6115 = (camDelta_1 < (-0.20000000298023223876953125f)) ? 0.449999988079071044921875f : 0.14000000059604644775390625f;
                    }
                    else
                    {
                        _6115 = 0.0f;
                    }
                    float endPen_1 = _6115;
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
                    bool2 _6253 = useR_2.xx;
                    float2 closest_2 = float2(_6253.x ? clR_2.x : clS_2.x, _6253.y ? clR_2.y : clS_2.y);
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
    bool _5214 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _5224;
    if (!_5214)
    {
        _5224 = op0.x >= float(oSize.x);
    }
    else
    {
        _5224 = _5214;
    }
    bool _5233;
    if (!_5224)
    {
        _5233 = op0.y >= float(halfH);
    }
    else
    {
        _5233 = _5224;
    }
    if (_5233)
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
    bool _5297 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _5307;
    if (!_5297)
    {
        _5307 = op1.x >= float(oSize.x);
    }
    else
    {
        _5307 = _5297;
    }
    bool _5316;
    if (!_5307)
    {
        _5316 = op1.y >= float(halfH);
    }
    else
    {
        _5316 = _5307;
    }
    if (_5316)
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
    uint _1024_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1024_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1076;
    float _1089;
    float2 _1210;
    float2 _1218;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _1076 = f.x;
        }
        else
        {
            _1076 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1089 = f.y;
        }
        else
        {
            _1089 = 1.0f - f.y;
        }
        float weight = _1076 * _1089;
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
            _1210 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _1218 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _1228 = (part == 3).xx;
                _1218 = float2(_1228.x ? (-1.0f).xx.x : 1.0f.xx.x, _1228.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _1210 = _1218;
        }
        float2 toward = _1210;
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
    float2 _3284;
    if (part == 1)
    {
        _3284 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _3290;
        if (part == 2)
        {
            _3290 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _3296 = (part == 3).xx;
            _3290 = float2(_3296.x ? (-1.0f).xx.x : 1.0f.xx.x, _3296.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _3284 = _3290;
    }
    float2 toward = _3284;
    float2 entry = (start + (direction * tEnter)) - float2(c);
    if (dot(entry - 0.5f.xx, toward) >= 0.0f)
    {
        return tEnter;
    }
    float _3322;
    if (part <= 2)
    {
        _3322 = direction.x - direction.y;
    }
    else
    {
        _3322 = direction.x + direction.y;
    }
    float denom = _3322;
    if (abs(denom) <= 9.9999997473787516355514526367188e-05f)
    {
        return -1.0f;
    }
    float _3346;
    if (part <= 2)
    {
        _3346 = ((start.y - float(c.y)) - (start.x - float(c.x))) / denom;
    }
    else
    {
        _3346 = ((1.0f - (start.x - float(c.x))) - (start.y - float(c.y))) / denom;
    }
    float tD = _3346;
    bool _3388 = (tD > tEnter) && (tD <= tExit);
    bool _3398;
    if (_3388)
    {
        _3398 = (startZ + (tD * rise)) < top;
    }
    else
    {
        _3398 = _3388;
    }
    return _3398 ? tD : (-1.0f);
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
    float2 _3192;
    if (part == 1)
    {
        _3192 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _3198;
        if (part == 2)
        {
            _3198 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _3204 = (part == 3).xx;
            _3198 = float2(_3204.x ? (-1.0f).xx.x : 1.0f.xx.x, _3204.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _3192 = _3198;
    }
    float2 toward = _3192;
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
    uint _3420_dummy_parameter;
    int2 maskTexSize = int2(spvTextureSize(indoorMap, uint(0), _3420_dummy_parameter));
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
    float _3592;
    float _3791;
    float _3815;
    int2 _4385;
    float _4415;
    float _4428;
    float _4489;
    float2 _4538;
    int _4579;
    int _4586;
    int _4608;
    int _4623;
    int _4668;
    int _4684;
    int _4728;
    int _4744;
    int _4881;
    int _4896;
    float _4947;
    for (int i = 0; i < 64; i++)
    {
        bool _3532 = cell.x < 0;
        bool _3538;
        if (_3532)
        {
            _3538 = stepDir.x <= 0;
        }
        else
        {
            _3538 = _3532;
        }
        bool _3553;
        if (!_3538)
        {
            bool _3546 = cell.x >= maskTexSize.x;
            bool _3552;
            if (_3546)
            {
                _3552 = stepDir.x >= 0;
            }
            else
            {
                _3552 = _3546;
            }
            _3553 = _3552;
        }
        else
        {
            _3553 = _3538;
        }
        bool _3566;
        if (!_3553)
        {
            bool _3559 = cell.y < 0;
            bool _3565;
            if (_3559)
            {
                _3565 = stepDir.y <= 0;
            }
            else
            {
                _3565 = _3559;
            }
            _3566 = _3565;
        }
        else
        {
            _3566 = _3553;
        }
        bool _3580;
        if (!_3566)
        {
            bool _3573 = cell.y >= maskBandH;
            bool _3579;
            if (_3573)
            {
                _3579 = stepDir.y >= 0;
            }
            else
            {
                _3579 = _3573;
            }
            _3580 = _3579;
        }
        else
        {
            _3580 = _3566;
        }
        if (_3580)
        {
            break;
        }
        bool alongX = next.x < next.y;
        if (alongX)
        {
            _3592 = next.x;
        }
        else
        {
            _3592 = next.y;
        }
        float t = _3592;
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
                    _3791 = direction.x - direction.y;
                }
                else
                {
                    _3791 = direction.x + direction.y;
                }
                float denom = _3791;
                if (abs(denom) <= 9.9999997473787516355514526367188e-05f)
                {
                    continue;
                }
                if (part <= 2)
                {
                    _3815 = ((start.y - float(cell.y)) - (start.x - float(cell.x))) / denom;
                }
                else
                {
                    _3815 = ((1.0f - (start.x - float(cell.x))) - (start.y - float(cell.y))) / denom;
                }
                float tDiag = _3815;
                bool _3854 = tDiag <= (tPrev + 9.9999997473787516355514526367188e-05f);
                bool _3862;
                if (!_3854)
                {
                    _3862 = tDiag > (t + 9.9999997473787516355514526367188e-05f);
                }
                else
                {
                    _3862 = _3854;
                }
                if (_3862 || (tDiag > maxDist))
                {
                    continue;
                }
                float2 uDiag = (start + (direction * tDiag)) - float2(cell);
                bool _3883 = any(bool2(uDiag.x < (-0.00999999977648258209228515625f).xx.x, uDiag.y < (-0.00999999977648258209228515625f).xx.y));
                bool _3892;
                if (!_3883)
                {
                    _3892 = any(bool2(uDiag.x > 1.0099999904632568359375f.xx.x, uDiag.y > 1.0099999904632568359375f.xx.y));
                }
                else
                {
                    _3892 = _3883;
                }
                if (_3892)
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
                bool _3926 = maskCatFast(param_29, param_30, param_31, param_32, param_33, param_34) >= 2;
                bool _3944;
                if (_3926)
                {
                    int2 param_35 = cell;
                    int param_36 = 2;
                    int param_37 = dRow;
                    int2 param_38 = maskTexSize;
                    int param_39 = maskBandH;
                    int param_40 = stories;
                    _3944 = (maskCatFast(param_35, param_36, param_37, param_38, param_39, param_40) & 7) == part;
                }
                else
                {
                    _3944 = _3926;
                }
                if (_3944)
                {
                    hitRow = dRow;
                }
                else
                {
                    bool _3950 = dRow > 0;
                    bool _3967;
                    if (_3950)
                    {
                        int2 param_41 = cell;
                        int param_42 = 0;
                        int param_43 = dRow - 1;
                        int2 param_44 = maskTexSize;
                        int param_45 = maskBandH;
                        int param_46 = stories;
                        _3967 = maskCatFast(param_41, param_42, param_43, param_44, param_45, param_46) >= 2;
                    }
                    else
                    {
                        _3967 = _3950;
                    }
                    bool _3986;
                    if (_3967)
                    {
                        int2 param_47 = cell;
                        int param_48 = 2;
                        int param_49 = dRow - 1;
                        int2 param_50 = maskTexSize;
                        int param_51 = maskBandH;
                        int param_52 = stories;
                        _3986 = (maskCatFast(param_47, param_48, param_49, param_50, param_51, param_52) & 7) == part;
                    }
                    else
                    {
                        _3986 = _3967;
                    }
                    if (_3986)
                    {
                        hitRow = dRow - 1;
                    }
                    else
                    {
                        bool _3995 = (dRow + 1) < stories;
                        bool _4012;
                        if (_3995)
                        {
                            int2 param_53 = cell;
                            int param_54 = 0;
                            int param_55 = dRow + 1;
                            int2 param_56 = maskTexSize;
                            int param_57 = maskBandH;
                            int param_58 = stories;
                            _4012 = maskCatFast(param_53, param_54, param_55, param_56, param_57, param_58) >= 2;
                        }
                        else
                        {
                            _4012 = _3995;
                        }
                        bool _4031;
                        if (_4012)
                        {
                            int2 param_59 = cell;
                            int param_60 = 2;
                            int param_61 = dRow + 1;
                            int2 param_62 = maskTexSize;
                            int param_63 = maskBandH;
                            int param_64 = stories;
                            _4031 = (maskCatFast(param_59, param_60, param_61, param_62, param_63, param_64) & 7) == part;
                        }
                        else
                        {
                            _4031 = _4012;
                        }
                        if (_4031)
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
                    bool _4049 = botRow > 0;
                    bool _4066;
                    if (_4049)
                    {
                        int2 param_65 = cell;
                        int param_66 = 0;
                        int param_67 = botRow - 1;
                        int2 param_68 = maskTexSize;
                        int param_69 = maskBandH;
                        int param_70 = stories;
                        _4066 = maskCatFast(param_65, param_66, param_67, param_68, param_69, param_70) >= 2;
                    }
                    else
                    {
                        _4066 = _4049;
                    }
                    bool _4085;
                    if (_4066)
                    {
                        int2 param_71 = cell;
                        int param_72 = 2;
                        int param_73 = botRow - 1;
                        int2 param_74 = maskTexSize;
                        int param_75 = maskBandH;
                        int param_76 = stories;
                        _4085 = (maskCatFast(param_71, param_72, param_73, param_74, param_75, param_76) & 7) == part;
                    }
                    else
                    {
                        _4085 = _4066;
                    }
                    if (_4085)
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
                    bool _4098 = (topRow + 1) < stories;
                    bool _4115;
                    if (_4098)
                    {
                        int2 param_77 = cell;
                        int param_78 = 0;
                        int param_79 = topRow + 1;
                        int2 param_80 = maskTexSize;
                        int param_81 = maskBandH;
                        int param_82 = stories;
                        _4115 = maskCatFast(param_77, param_78, param_79, param_80, param_81, param_82) >= 2;
                    }
                    else
                    {
                        _4115 = _4098;
                    }
                    bool _4134;
                    if (_4115)
                    {
                        int2 param_83 = cell;
                        int param_84 = 2;
                        int param_85 = topRow + 1;
                        int2 param_86 = maskTexSize;
                        int param_87 = maskBandH;
                        int param_88 = stories;
                        _4134 = (maskCatFast(param_83, param_84, param_85, param_86, param_87, param_88) & 7) == part;
                    }
                    else
                    {
                        _4134 = _4115;
                    }
                    if (_4134)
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
                    bool _4235 = winMask >= 2;
                    bool _4253;
                    if (_4235)
                    {
                        int2 param_101 = cell;
                        int param_102 = 2;
                        int param_103 = winRow;
                        int2 param_104 = maskTexSize;
                        int param_105 = maskBandH;
                        int param_106 = stories;
                        _4253 = (maskCatFast(param_101, param_102, param_103, param_104, param_105, param_106) & 7) == part;
                    }
                    else
                    {
                        _4253 = _4235;
                    }
                    bool _4259;
                    if (_4253)
                    {
                        _4259 = (winMask & 1) != 0;
                    }
                    else
                    {
                        _4259 = _4253;
                    }
                    if (_4259)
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
            _4385 = int2(stepDir.x, 0);
        }
        else
        {
            _4385 = int2(0, stepDir.y);
        }
        int2 to = cell + _4385;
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
                _4415 = next.x + delta.x;
            }
            else
            {
                _4415 = next.x;
            }
            if (alongX)
            {
                _4428 = next.y;
            }
            else
            {
                _4428 = next.y + delta.y;
            }
            float tExit = min(_4415, _4428);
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
                _4489 = ambient_contact.w + (float(cellCode0 - 1) / 8.0f);
            }
            else
            {
                _4489 = ambient_contact.w + (float(toCode0 - 1) / 8.0f);
            }
            float base0 = _4489;
            if (zCross > ((base0 + (float(stories) * 2.9500000476837158203125f)) + 0.25f))
            {
                break;
            }
            int wRow = clamp(int(floor(((zCross - base0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f)), 0, stories - 1);
            float2 crossing = start + (direction * t);
            if (alongX)
            {
                _4538 = float2(float(stepDir.x), 0.0f);
            }
            else
            {
                _4538 = float2(0.0f, float(stepDir.y));
            }
            float2 edgeStep = _4538;
            float2 localA = (crossing - float2(cell)) - (edgeStep * 0.00999999977648258209228515625f);
            float2 localB = (crossing - float2(to)) + (edgeStep * 0.00999999977648258209228515625f);
            int hitRow_1 = -1;
            for (int off = 0; off <= 2; off++)
            {
                if (off == 0)
                {
                    _4579 = wRow;
                }
                else
                {
                    if (off == 1)
                    {
                        _4586 = wRow - 1;
                    }
                    else
                    {
                        _4586 = wRow + 1;
                    }
                    _4579 = _4586;
                }
                int r_1 = _4579;
                if ((r_1 < 0) || (r_1 >= stories))
                {
                    continue;
                }
                if (cellCode0 != 0)
                {
                    int2 param_126 = cell;
                    int param_127 = r_1;
                    float2 param_128 = localA;
                    _4608 = effectiveRoomAt(param_126, param_127, param_128);
                }
                else
                {
                    _4608 = 0;
                }
                int rA = _4608;
                if (toCode0 != 0)
                {
                    int2 param_129 = to;
                    int param_130 = r_1;
                    float2 param_131 = localB;
                    _4623 = effectiveRoomAt(param_129, param_130, param_131);
                }
                else
                {
                    _4623 = 0;
                }
                int rB = _4623;
                bool _4637 = rA != rB;
                bool _4645;
                if (_4637)
                {
                    _4645 = (rA > 0) || (rB > 0);
                }
                else
                {
                    _4645 = _4637;
                }
                if (_4645)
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
                        _4668 = effectiveRoomAt(param_132, param_133, param_134);
                    }
                    else
                    {
                        _4668 = 0;
                    }
                    int rA_1 = _4668;
                    if (toCode0 != 0)
                    {
                        int2 param_135 = to;
                        int param_136 = botRow_1 - 1;
                        float2 param_137 = localB;
                        _4684 = effectiveRoomAt(param_135, param_136, param_137);
                    }
                    else
                    {
                        _4684 = 0;
                    }
                    int rB_1 = _4684;
                    bool _4699 = rA_1 == rB_1;
                    bool _4708;
                    if (!_4699)
                    {
                        _4708 = (rA_1 == 0) && (rB_1 == 0);
                    }
                    else
                    {
                        _4708 = _4699;
                    }
                    if (_4708)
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
                        _4728 = effectiveRoomAt(param_138, param_139, param_140);
                    }
                    else
                    {
                        _4728 = 0;
                    }
                    int rA_2 = _4728;
                    if (toCode0 != 0)
                    {
                        int2 param_141 = to;
                        int param_142 = topRow_1 + 1;
                        float2 param_143 = localB;
                        _4744 = effectiveRoomAt(param_141, param_142, param_143);
                    }
                    else
                    {
                        _4744 = 0;
                    }
                    int rB_2 = _4744;
                    bool _4759 = rA_2 == rB_2;
                    bool _4768;
                    if (!_4759)
                    {
                        _4768 = (rA_2 == 0) && (rB_2 == 0);
                    }
                    else
                    {
                        _4768 = _4759;
                    }
                    if (_4768)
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
                        _4881 = effectiveRoomAt(param_162, param_163, param_164);
                    }
                    else
                    {
                        _4881 = 0;
                    }
                    int wRA = _4881;
                    if (toCode0 != 0)
                    {
                        int2 param_165 = to;
                        int param_166 = winRow_1;
                        float2 param_167 = localB;
                        _4896 = effectiveRoomAt(param_165, param_166, param_167);
                    }
                    else
                    {
                        _4896 = 0;
                    }
                    int wRB = _4896;
                    bool _4910 = wRA != wRB;
                    bool _4918;
                    if (_4910)
                    {
                        _4918 = (wRA > 0) || (wRB > 0);
                    }
                    else
                    {
                        _4918 = _4910;
                    }
                    if (_4918 && winEdge)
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
                            _4947 = crossing.y;
                        }
                        else
                        {
                            _4947 = crossing.x;
                        }
                        float along_1 = frac(_4947);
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
    float _5063;
    if (wallOccW > 9.9999997473787516355514526367188e-05f)
    {
        _5063 = wallOccTSum / wallOccW;
    }
    else
    {
        _5063 = 0.0f;
    }
    return float3(vis, winHit * vis, _5063);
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
    float _8508;
    if (relT <= relTCap)
    {
        _8508 = log(1.0f + ((0.0199999995529651641845703125f * relT) / dtBase)) / 0.0199999995529651641845703125f;
    }
    else
    {
        _8508 = sCap + ((relT - relTCap) / 0.20000000298023223876953125f);
    }
    return _8508;
}

float rayRelT(float s, float dtBase, float sCap, float relTCap)
{
    float _8480;
    if (s <= sCap)
    {
        _8480 = (dtBase / 0.0199999995529651641845703125f) * (exp(0.0199999995529651641845703125f * s) - 1.0f);
    }
    else
    {
        _8480 = relTCap + (0.20000000298023223876953125f * (s - sCap));
    }
    return _8480;
}

float canopyBlockedTexel(int4 data, int slabMask16, bool hasBand1, float canopyClearZ, float qPrevZ, float qZ, float pen, float smoothRoofTop)
{
    bool _1556 = data.w == 0;
    bool _1564;
    if (!_1556)
    {
        _1564 = data.w == 255;
    }
    else
    {
        _1564 = _1556;
    }
    if (_1564)
    {
        return 0.0f;
    }
    bool hasCeil1 = (data.x & 32) != 0;
    bool hasAnyUpper = (data.x & 64) != 0;
    bool _1583 = (!hasCeil1) && (!hasAnyUpper);
    bool _1589;
    if (_1583)
    {
        _1589 = data.w <= 1;
    }
    else
    {
        _1589 = _1583;
    }
    if (_1589)
    {
        return 0.0f;
    }
    float qBase = float(((data.y * 256) + data.z) - 32768) / 256.0f;
    float prevRel = qPrevZ - qBase;
    float curRel = qZ - qBase;
    float topScale = hasBand1 ? 4.0f : 8.0f;
    float _1619;
    if (data.w >= 2)
    {
        float _1624;
        if (smoothRoofTop >= 0.0f)
        {
            _1624 = smoothRoofTop;
        }
        else
        {
            _1624 = float(data.w - 2) / topScale;
        }
        _1619 = _1624;
    }
    else
    {
        _1619 = -1.0f;
    }
    float canopyTop = _1619;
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
        int _1713;
        if ((upperBits & 65280) != 0)
        {
            _1713 = 16;
        }
        else
        {
            _1713 = ((upperBits & 240) != 0) ? 8 : 4;
        }
        int maxK = _1713;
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
                bool _1845 = k_2 > 2;
                bool _1855;
                if (_1845)
                {
                    _1855 = (data.x & (1 << (k_2 - 1))) == 0;
                }
                else
                {
                    _1855 = _1845;
                }
                if (_1855)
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
        float _1939;
        if (hasCeil1 || hasAnyUpper)
        {
            _1939 = min(roofStories, float(topUpperStory));
        }
        else
        {
            _1939 = roofStories;
        }
        float eaveStories = _1939;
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
    float2 _2010;
    if (orientation == 1)
    {
        _2010 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _2024;
        if (orientation == 2)
        {
            _2024 = size - _point;
        }
        else
        {
            float2 _2033;
            if (orientation == 3)
            {
                _2033 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _2033 = _point;
            }
            _2024 = _2033;
        }
        _2010 = _2024;
    }
    float2 source = _2010;
    bool _2051 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _2059;
    if (!_2051)
    {
        _2059 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _2059 = _2051;
    }
    if (_2059)
    {
        return 0.0f;
    }
    uint _2066_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _2066_dummy_parameter));
    bool _2073 = mapSize.y >= (mapSize.x * 2);
    bool _2079;
    if (_2073)
    {
        _2079 = mapSize.x > 1;
    }
    else
    {
        _2079 = _2073;
    }
    bool hasBand1 = _2079;
    int2 _2082;
    if (hasBand1)
    {
        _2082 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _2082 = mapSize;
    }
    int2 baseSize = _2082;
    float2 fPos = (source * (float2(baseSize) / max(size, 1.0f.xx))) - 0.5f.xx;
    int2 i0 = int2(floor(fPos));
    float2 f = frac(fPos);
    int2 maxIdx = baseSize - int2(1, 1);
    int2 gi = clamp(i0, int2(0, 0), max((maxIdx - int2(1, 1)), int2(0, 0)));
    float2 gUv = (float2(gi) + 1.0f.xx) / float2(max(mapSize, int2(1, 1)));
    float4 gR = overheadMap.GatherRed(_overheadMap_sampler, gUv);
    float4 gA = overheadMap.GatherAlpha(_overheadMap_sampler, gUv);
    bool _2151 = max(max(gR.x, gR.y), max(gR.z, gR.w)) < 0.123529411852359771728515625f;
    bool _2167;
    if (_2151)
    {
        _2167 = max(max(gA.x, gA.y), max(gA.z, gA.w)) < 0.0058823530562222003936767578125f;
    }
    else
    {
        _2167 = _2151;
    }
    if (_2167)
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
    bool _2263 = c00.w != 0;
    bool _2269;
    if (_2263)
    {
        _2269 = c00.w != 255;
    }
    else
    {
        _2269 = _2263;
    }
    bool v00 = _2269;
    bool _2273 = c10.w != 0;
    bool _2279;
    if (_2273)
    {
        _2279 = c10.w != 255;
    }
    else
    {
        _2279 = _2273;
    }
    bool v10 = _2279;
    bool _2283 = c01.w != 0;
    bool _2289;
    if (_2283)
    {
        _2289 = c01.w != 255;
    }
    else
    {
        _2289 = _2283;
    }
    bool v01 = _2289;
    bool _2293 = c11.w != 0;
    bool _2299;
    if (_2293)
    {
        _2299 = c11.w != 255;
    }
    else
    {
        _2299 = _2293;
    }
    bool v11 = _2299;
    if ((((!v00) && (!v10)) && (!v01)) && (!v11))
    {
        return 0.0f;
    }
    float _2316;
    if (v00)
    {
        _2316 = float(((c00.y * 256) + c00.z) - 32768) / 256.0f;
    }
    else
    {
        float _2330;
        if (v10)
        {
            _2330 = float(((c10.y * 256) + c10.z) - 32768) / 256.0f;
        }
        else
        {
            float _2344;
            if (v01)
            {
                _2344 = float(((c01.y * 256) + c01.z) - 32768) / 256.0f;
            }
            else
            {
                _2344 = float(((c11.y * 256) + c11.z) - 32768) / 256.0f;
            }
            _2330 = _2344;
        }
        _2316 = _2330;
    }
    float refBase = _2316;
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
                bool _2797 = c00.w >= 2;
                bool _2803;
                if (_2797)
                {
                    _2803 = c00.w != 255;
                }
                else
                {
                    _2803 = _2797;
                }
                int4 _2804;
                if (_2803)
                {
                    _2804 = c00;
                }
                else
                {
                    bool _2811 = c10.w >= 2;
                    bool _2817;
                    if (_2811)
                    {
                        _2817 = c10.w != 255;
                    }
                    else
                    {
                        _2817 = _2811;
                    }
                    int4 _2818;
                    if (_2817)
                    {
                        _2818 = c10;
                    }
                    else
                    {
                        bool _2825 = c01.w >= 2;
                        bool _2831;
                        if (_2825)
                        {
                            _2831 = c01.w != 255;
                        }
                        else
                        {
                            _2831 = _2825;
                        }
                        bool4 _2835 = _2831.xxxx;
                        _2818 = int4(_2835.x ? c01.x : c11.x, _2835.y ? c01.y : c11.y, _2835.z ? c01.z : c11.z, _2835.w ? c01.w : c11.w);
                    }
                    _2804 = _2818;
                }
                int4 cRef = _2804;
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
    bool _2875;
    if (hasBand1)
    {
        _2875 = (rUnion & 64) != 0;
    }
    else
    {
        _2875 = hasBand1;
    }
    if (_2875)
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
    float _2979;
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
        _2979 = canopyBlockedTexel(param_8, param_9, param_10, param_11, param_12, param_13, param_14, param_15);
    }
    else
    {
        _2979 = 0.0f;
    }
    float b00 = _2979;
    float _3011;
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
        _3011 = canopyBlockedTexel(param_16, param_17, param_18, param_19, param_20, param_21, param_22, param_23);
    }
    else
    {
        _3011 = 0.0f;
    }
    float b10 = _3011;
    float _3042;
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
        _3042 = canopyBlockedTexel(param_24, param_25, param_26, param_27, param_28, param_29, param_30, param_31);
    }
    else
    {
        _3042 = 0.0f;
    }
    float b01 = _3042;
    float _3073;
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
        _3073 = canopyBlockedTexel(param_32, param_33, param_34, param_35, param_36, param_37, param_38, param_39);
    }
    else
    {
        _3073 = 0.0f;
    }
    float b11 = _3073;
    return max(roofOcc, lerp(lerp(b00, b10, f.x), lerp(b01, b11, f.x), f.y));
}

bool voxelColumnOverlap(float2 xy, float qMinZ, float qMaxZ, int vAoSize, int vAoYBase, float2 lotSz)
{
    bool _7907 = xy.x < (-0.449999988079071044921875f);
    bool _7914;
    if (!_7907)
    {
        _7914 = xy.y < (-0.449999988079071044921875f);
    }
    else
    {
        _7914 = _7907;
    }
    bool _7924;
    if (!_7914)
    {
        _7924 = xy.x > (lotSz.x + 0.449999988079071044921875f);
    }
    else
    {
        _7924 = _7914;
    }
    bool _7934;
    if (!_7924)
    {
        _7934 = xy.y > (lotSz.y + 0.449999988079071044921875f);
    }
    else
    {
        _7934 = _7924;
    }
    if (_7934)
    {
        return false;
    }
    int2 cg = clamp(int2(floor(xy * 8.0f)), int2(0, 0), (vAoSize - 1).xx);
    int y = vAoYBase + cg.y;
    int allMaxB = int((voxelMap.Load(int3(int2(cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _7965 = allMaxB == 0;
    bool _7978;
    if (!_7965)
    {
        _7978 = qMinZ > ((float(allMaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _7978 = _7965;
    }
    if (_7978)
    {
        return false;
    }
    int allMinB = int((voxelMap.Load(int3(int2(vAoSize + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _7997 = allMinB > 0;
    bool _8008;
    if (_7997)
    {
        _8008 = qMaxZ < ((float(allMinB - 1) * 0.125f) - 4.38000011444091796875f);
    }
    else
    {
        _8008 = _7997;
    }
    if (_8008)
    {
        return false;
    }
    int s1MaxB = int((voxelMap.Load(int3(int2((2 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
    bool _8028 = s1MaxB == 0;
    bool _8039;
    if (!_8028)
    {
        _8039 = qMinZ > ((float(s1MaxB - 1) * 0.125f) - 3.61999988555908203125f);
    }
    else
    {
        _8039 = _8028;
    }
    if (_8039)
    {
        int upMinB = int((voxelMap.Load(int3(int2((3 * vAoSize) + cg.x, y), 0)).w * 255.0f) + 0.5f);
        bool _8058 = upMinB == 0;
        bool _8069;
        if (!_8058)
        {
            _8069 = qMaxZ < ((float(upMinB - 1) * 0.125f) - 4.38000011444091796875f);
        }
        else
        {
            _8069 = _8058;
        }
        if (_8069)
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
    bool _849 = u.x < 0.2199999988079071044921875f;
    bool _855;
    if (_849)
    {
        _855 = (here & 64) != 0;
    }
    else
    {
        _855 = _849;
    }
    if (_855)
    {
        return true;
    }
    bool _862 = u.y < 0.2199999988079071044921875f;
    bool _868;
    if (_862)
    {
        _868 = (here & 128) != 0;
    }
    else
    {
        _868 = _862;
    }
    if (_868)
    {
        return true;
    }
    bool _875 = u.x > 0.7799999713897705078125f;
    bool _894;
    if (_875)
    {
        int2 param_6 = at + int2(1, 0);
        int param_7 = 4;
        int param_8 = row;
        int2 param_9 = size;
        int param_10 = bandH;
        int param_11 = stories;
        _894 = (maskCatFast(param_6, param_7, param_8, param_9, param_10, param_11) & 64) != 0;
    }
    else
    {
        _894 = _875;
    }
    if (_894)
    {
        return true;
    }
    bool _900 = u.y > 0.7799999713897705078125f;
    bool _919;
    if (_900)
    {
        int2 param_12 = at + int2(0, 1);
        int param_13 = 4;
        int param_14 = row;
        int2 param_15 = size;
        int param_16 = bandH;
        int param_17 = stories;
        _919 = (maskCatFast(param_12, param_13, param_14, param_15, param_16, param_17) & 128) != 0;
    }
    else
    {
        _919 = _900;
    }
    if (_919)
    {
        return true;
    }
    bool _929 = abs(u.x - u.y) >= 0.2199999988079071044921875f;
    bool _940;
    if (_929)
    {
        _940 = abs((u.x + u.y) - 1.0f) >= 0.2199999988079071044921875f;
    }
    else
    {
        _940 = _929;
    }
    if (_940)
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
    bool _7206 = maxR < 0.5f;
    bool _7217;
    if (!_7206)
    {
        _7217 = (maxR - 14.8999996185302734375f) < (kMin - pad);
    }
    else
    {
        _7217 = _7206;
    }
    if (_7217)
    {
        return 0.0f;
    }
    float4 gB = voxelMap.GatherBlue(_voxelMap_sampler, gUv) * 255.0f;
    bool _7230 = gR.x > 0.5f;
    bool _7240;
    if (_7230)
    {
        _7240 = (gR.x - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7240 = _7230;
    }
    bool _7251;
    if (_7240)
    {
        _7251 = (gB.x - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7251 = _7240;
    }
    bool _7254 = gR.y > 0.5f;
    bool _7264;
    if (_7254)
    {
        _7264 = (gR.y - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7264 = _7254;
    }
    bool _7274;
    if (_7264)
    {
        _7274 = (gB.y - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7274 = _7264;
    }
    bool _7277 = gR.z > 0.5f;
    bool _7287;
    if (_7277)
    {
        _7287 = (gR.z - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7287 = _7277;
    }
    bool _7297;
    if (_7287)
    {
        _7297 = (gB.z - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7297 = _7287;
    }
    bool _7300 = gR.w > 0.5f;
    bool _7310;
    if (_7300)
    {
        _7310 = (gR.w - 14.8999996185302734375f) >= (kMin - pad);
    }
    else
    {
        _7310 = _7300;
    }
    bool _7320;
    if (_7310)
    {
        _7320 = (gB.w - 16.1000003814697265625f) <= (kMax + pad);
    }
    else
    {
        _7320 = _7310;
    }
    bool4 cand = bool4(_7251, _7274, _7297, _7320);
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
    float _7552;
    if (f00 == 0)
    {
        _7552 = 0.0f;
    }
    else
    {
        _7552 = smoothstep(-pad, kTop, ((float(f00) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r00.z * 256) + r00.w) / 256.0f) - 16.0f));
    }
    float v00 = _7552;
    float _7586;
    if (f10 == 0)
    {
        _7586 = 0.0f;
    }
    else
    {
        _7586 = smoothstep(-pad, kTop, ((float(f10) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r10.z * 256) + r10.w) / 256.0f) - 16.0f));
    }
    float v10 = _7586;
    float _7620;
    if (f01 == 0)
    {
        _7620 = 0.0f;
    }
    else
    {
        _7620 = smoothstep(-pad, kTop, ((float(f01) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r01.z * 256) + r01.w) / 256.0f) - 16.0f));
    }
    float v01 = _7620;
    float _7654;
    if (f11 == 0)
    {
        _7654 = 0.0f;
    }
    else
    {
        _7654 = smoothstep(-pad, kTop, ((float(f11) / 256.0f) - 16.0f) - kMin) * smoothstep(-pad, kTop, kMax - ((float((r11.z * 256) + r11.w) / 256.0f) - 16.0f));
    }
    float v11 = _7654;
    return lerp(lerp(v00, v10, f.x), lerp(v01, v11, f.x), f.y);
}

float evalHullInterval3D(float3 qSub, float3 halfStepQ, float pad, float kTop, int2 oSize, int halfH, float topMarginHalf, int2 sliceMax, float2 lotSz, float2 invVSize)
{
    float2 op0 = float2(((qSub.x - qSub.y) + lotSz.x) * 16.0f, (((qSub.x + qSub.y) * 8.0f) - (qSub.z * 20.0f)) + topMarginHalf);
    bool _7725 = any(bool2(op0.x < 0.0f.xx.x, op0.y < 0.0f.xx.y));
    bool _7735;
    if (!_7725)
    {
        _7735 = op0.x >= float(oSize.x);
    }
    else
    {
        _7735 = _7725;
    }
    bool _7744;
    if (!_7735)
    {
        _7744 = op0.y >= float(halfH);
    }
    else
    {
        _7744 = _7735;
    }
    if (_7744)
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
    bool _7832 = any(bool2(op1.x < 0.0f.xx.x, op1.y < 0.0f.xx.y));
    bool _7842;
    if (!_7832)
    {
        _7842 = op1.x >= float(oSize.x);
    }
    else
    {
        _7842 = _7832;
    }
    bool _7851;
    if (!_7842)
    {
        _7851 = op1.y >= float(halfH);
    }
    else
    {
        _7851 = _7842;
    }
    if (_7851)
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
    float2 _8106 = (-marginPx).xx;
    bool _8108 = any(bool2(op0Mid.x < _8106.x, op0Mid.y < _8106.y));
    bool _8120;
    if (!_8108)
    {
        _8120 = op0Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _8120 = _8108;
    }
    bool _8131;
    if (!_8120)
    {
        _8131 = op0Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _8131 = _8120;
    }
    if (_8131)
    {
        return;
    }
    float3 qBMid = float3(lotSz.y - qMid.y, qMid.x, qMid.z);
    float2 op1Mid = float2(((qBMid.x - qBMid.y) + lotSz.x) * 16.0f, (((qBMid.x + qBMid.y) * 8.0f) - (qBMid.z * 20.0f)) + topMarginHalf);
    float2 _8172 = (-marginPx).xx;
    bool _8174 = any(bool2(op1Mid.x < _8172.x, op1Mid.y < _8172.y));
    bool _8186;
    if (!_8174)
    {
        _8186 = op1Mid.x >= (float(oSize.x) + marginPx);
    }
    else
    {
        _8186 = _8174;
    }
    bool _8197;
    if (!_8186)
    {
        _8197 = op1Mid.y >= (float(halfH) + marginPx);
    }
    else
    {
        _8197 = _8186;
    }
    if (_8197)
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
    bool _6683 = any(bool2(sp.x < 1.0f.xx.x, sp.y < 1.0f.xx.y));
    bool _6693;
    if (!_6683)
    {
        float2 _6690 = scSize - 1.0f.xx;
        _6693 = any(bool2(sp.x >= _6690.x, sp.y >= _6690.y));
    }
    else
    {
        _6693 = _6683;
    }
    if (_6693)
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
    float2 _6810 = (-marginPx).xx;
    bool _6812 = any(bool2(spMid.x < _6810.x, spMid.y < _6810.y));
    bool _6823;
    if (!_6812)
    {
        float2 _6820 = scSize + marginPx.xx;
        _6823 = any(bool2(spMid.x >= _6820.x, spMid.y >= _6820.y));
    }
    else
    {
        _6823 = _6812;
    }
    if (_6823)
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
    bool _6345 = any(bool2(wp.x < 0.5f.xx.x, wp.y < 0.5f.xx.y));
    bool _6355;
    if (!_6345)
    {
        float2 _6352 = wSize - 0.5f.xx;
        _6355 = any(bool2(wp.x >= _6352.x, wp.y >= _6352.y));
    }
    else
    {
        _6355 = _6345;
    }
    if (_6355)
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
    bool _6504 = wpMid.x < (ambient_dynShadowBounds.x - rBound);
    bool _6515;
    if (!_6504)
    {
        _6515 = wpMid.y < (ambient_dynShadowBounds.y - rBound);
    }
    else
    {
        _6515 = _6504;
    }
    bool _6526;
    if (!_6515)
    {
        _6526 = wpMid.x > (ambient_dynShadowBounds.z + rBound);
    }
    else
    {
        _6526 = _6515;
    }
    bool _6537;
    if (!_6526)
    {
        _6537 = wpMid.y > (ambient_dynShadowBounds.w + rBound);
    }
    else
    {
        _6537 = _6526;
    }
    if (_6537)
    {
        return;
    }
    bool _6544 = any(bool2(wpMid.x < (-3.0f).xx.x, wpMid.y < (-3.0f).xx.y));
    bool _6554;
    if (!_6544)
    {
        float2 _6551 = wSize + 3.0f.xx;
        _6554 = any(bool2(wpMid.x >= _6551.x, wpMid.y >= _6551.y));
    }
    else
    {
        _6554 = _6544;
    }
    if (_6554)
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
    uint _8541_dummy_parameter;
    float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _8541_dummy_parameter)));
    uint _8546_dummy_parameter;
    float2 scSize = float2(int2(spvTextureSize(sceneryDepthMap, uint(0), _8546_dummy_parameter)));
    bool _8551 = ambient_sceneryShadowView.w > 0.5f;
    bool _8557;
    if (_8551)
    {
        _8557 = scSize.x > 1.5f;
    }
    else
    {
        _8557 = _8551;
    }
    bool hasScenery = _8557;
    uint _8561_dummy_parameter;
    bool hasOverhead = int2(spvTextureSize(overheadMap, uint(0), _8561_dummy_parameter)).x > 1;
    int _8566;
    if (hasVoxels)
    {
        int2 param = vSize;
        _8566 = voxelAoRows(param);
    }
    else
    {
        _8566 = 1;
    }
    int vAoRows = _8566;
    int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
    int vAoSize = vSize.x / 4;
    int vAoYBase = vHalfH * 2;
    bool _8593 = hasVoxels && (vAoSize > 0);
    bool _8602;
    if (_8593)
    {
        _8602 = vSize.y >= (vAoYBase + vAoSize);
    }
    else
    {
        _8602 = _8593;
    }
    bool hasColBounds = _8602;
    float vTopMarginHalf = float(64 + (256 * vAoRows));
    int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
    float2 sLotSz = max(ambient_drift.zw, 1.0f.xx);
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _8629;
    if ((orient & 1) == 0)
    {
        _8629 = ambient_drift.zw;
    }
    else
    {
        _8629 = ambient_drift.wz;
    }
    float2 camLotSz = max(_8629, 1.0f.xx);
    uint _8644_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _8644_dummy_parameter));
    int2 param_1 = mSize;
    int mBandH = indoorBandH(param_1);
    float3 sunDir = ambient_sunLot.xyz;
    float2 sunProj = float2(32.0f * (sunDir.x - sunDir.y), (16.0f * (sunDir.x + sunDir.y)) - (40.0f * sunDir.z));
    float projLen = length(sunProj);
    float2 _8677;
    if (projLen > 0.001000000047497451305389404296875f)
    {
        _8677 = sunProj / projLen.xx;
    }
    else
    {
        _8677 = float2(1.0f, 0.0f);
    }
    float2 sunDirPx = _8677;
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
    bool _8808 = hitsLotRegion && hasVoxels;
    bool _8816;
    if (_8808)
    {
        _8816 = ambient_voxShadowBounds.x <= ambient_voxShadowBounds.z;
    }
    else
    {
        _8816 = _8808;
    }
    bool _8825;
    if (_8816)
    {
        _8825 = ambient_casterZBounds.x <= ambient_casterZBounds.y;
    }
    else
    {
        _8825 = _8816;
    }
    if (_8825)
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
    bool _8907 = hitsLotRegion && hasOverhead;
    bool _8916;
    if (_8907)
    {
        _8916 = ambient_roofShadowBounds.x <= ambient_roofShadowBounds.z;
    }
    else
    {
        _8916 = _8907;
    }
    bool _8924;
    if (_8916)
    {
        _8924 = ambient_casterZBounds.z <= ambient_casterZBounds.w;
    }
    else
    {
        _8924 = _8916;
    }
    if (_8924)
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
    bool _9009;
    if (hitsLotRegion)
    {
        _9009 = ambient_shadowView.w > 0.5f;
    }
    else
    {
        _9009 = hitsLotRegion;
    }
    bool _9017;
    if (_9009)
    {
        _9017 = ambient_dynShadowBounds.x <= ambient_dynShadowBounds.z;
    }
    else
    {
        _9017 = _9009;
    }
    bool hasAnyDynSims = _9017;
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
        bool _9203 = camLotSz.x > 4.5f;
        bool _9209;
        if (_9203)
        {
            _9209 = camLotSz.y > 4.5f;
        }
        else
        {
            _9209 = _9203;
        }
        if (_9209)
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
    float _9267;
    if (tVox.x <= tVox.y)
    {
        _9267 = tVox.x;
    }
    else
    {
        _9267 = 1000000.0f;
    }
    float _9279;
    if (tRoof.x <= tRoof.y)
    {
        _9279 = tRoof.x;
    }
    else
    {
        _9279 = 1000000.0f;
    }
    float _9292;
    if (tSim.x <= tSim.y)
    {
        _9292 = tSim.x;
    }
    else
    {
        _9292 = 1000000.0f;
    }
    float _9304;
    if (tScn.x <= tScn.y)
    {
        _9304 = tScn.x;
    }
    else
    {
        _9304 = 1000000.0f;
    }
    float tEnter = min(min(_9267, _9279), min(_9292, _9304));
    float _9319;
    if (tVox.x <= tVox.y)
    {
        _9319 = tVox.y;
    }
    else
    {
        _9319 = -1000000.0f;
    }
    float _9331;
    if (tRoof.x <= tRoof.y)
    {
        _9331 = tRoof.y;
    }
    else
    {
        _9331 = -1000000.0f;
    }
    float _9344;
    if (tSim.x <= tSim.y)
    {
        _9344 = tSim.y;
    }
    else
    {
        _9344 = -1000000.0f;
    }
    float _9356;
    if (tScn.x <= tScn.y)
    {
        _9356 = tScn.y;
    }
    else
    {
        _9356 = -1000000.0f;
    }
    float tExit = max(max(_9319, _9331), max(_9344, _9356));
    if (tEnter > tExit)
    {
        return float3(1.0f, 1.0f, 0.0f);
    }
    float dtBase = clamp(1.32000005245208740234375f / max(projLen, 20.0f), 0.048000000417232513427734375f, 0.0579999983310699462890625f);
    float sCap = log(0.20000000298023223876953125f / dtBase) / 0.0199999995529651641845703125f;
    float relTCap = (0.20000000298023223876953125f - dtBase) / 0.0199999995529651641845703125f;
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
    bool3 _9446 = (abs(sunDir3.z) < 0.920000016689300537109375f).xxx;
    float3 refAxis = float3(_9446.x ? float3(0.0f, 0.0f, 1.0f).x : float3(1.0f, 0.0f, 0.0f).x, _9446.y ? float3(0.0f, 0.0f, 1.0f).y : float3(1.0f, 0.0f, 0.0f).y, _9446.z ? float3(0.0f, 0.0f, 1.0f).z : float3(1.0f, 0.0f, 0.0f).z);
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
    int _10277;
    float _10298;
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
        bool _9579 = tRoof.x <= tRoof.y;
        bool _9586;
        if (_9579)
        {
            _9586 = tNext >= tRoof.x;
        }
        else
        {
            _9586 = _9579;
        }
        bool _9593;
        if (_9586)
        {
            _9593 = t <= tRoof.y;
        }
        else
        {
            _9593 = _9586;
        }
        bool inRoof = _9593;
        bool _9599 = tVox.x <= tVox.y;
        bool _9606;
        if (_9599)
        {
            _9606 = tNext >= tVox.x;
        }
        else
        {
            _9606 = _9599;
        }
        bool _9613;
        if (_9606)
        {
            _9613 = t <= tVox.y;
        }
        else
        {
            _9613 = _9606;
        }
        bool inVox = _9613;
        bool _9619 = tSim.x <= tSim.y;
        bool _9626;
        if (_9619)
        {
            _9626 = tNext >= tSim.x;
        }
        else
        {
            _9626 = _9619;
        }
        bool _9633;
        if (_9626)
        {
            _9633 = t <= tSim.y;
        }
        else
        {
            _9633 = _9626;
        }
        bool inSim = _9633;
        bool _9639 = tCore.x <= tCore.y;
        bool _9646;
        if (_9639)
        {
            _9646 = t >= tCore.x;
        }
        else
        {
            _9646 = _9639;
        }
        bool _9653;
        if (_9646)
        {
            _9653 = tNext <= tCore.y;
        }
        else
        {
            _9653 = _9646;
        }
        bool insideCore = _9653;
        bool _9659 = tScn.x <= tScn.y;
        bool _9666;
        if (_9659)
        {
            _9666 = tNext >= tScn.x;
        }
        else
        {
            _9666 = _9659;
        }
        bool _9673;
        if (_9666)
        {
            _9673 = t <= tScn.y;
        }
        else
        {
            _9673 = _9666;
        }
        bool inScn = _9673 && (!insideCore);
        if ((((!inRoof) && (!inVox)) && (!inSim)) && (!inScn))
        {
            float nextEnter = 1000000.0f;
            bool _9695 = tVox.x <= tVox.y;
            bool _9702;
            if (_9695)
            {
                _9702 = tVox.x > tNext;
            }
            else
            {
                _9702 = _9695;
            }
            if (_9702)
            {
                nextEnter = min(nextEnter, tVox.x);
            }
            bool _9713 = tRoof.x <= tRoof.y;
            bool _9720;
            if (_9713)
            {
                _9720 = tRoof.x > tNext;
            }
            else
            {
                _9720 = _9713;
            }
            if (_9720)
            {
                nextEnter = min(nextEnter, tRoof.x);
            }
            bool _9731 = tSim.x <= tSim.y;
            bool _9738;
            if (_9731)
            {
                _9738 = tSim.x > tNext;
            }
            else
            {
                _9738 = _9731;
            }
            if (_9738)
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
                    bool _9771;
                    if (insideCore)
                    {
                        _9771 = tCore.y <= tScn.y;
                    }
                    else
                    {
                        _9771 = insideCore;
                    }
                    bool _9778;
                    if (_9771)
                    {
                        _9778 = tCore.y > tNext;
                    }
                    else
                    {
                        _9778 = _9771;
                    }
                    if (_9778)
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
        bool _9836;
        if (inRoof)
        {
            _9836 = max(qPrev.z, q.z) >= minCanopyZ;
        }
        else
        {
            _9836 = inRoof;
        }
        bool activeRoof = _9836;
        bool _9846 = (((!activeRoof) && (!inSim)) && (!inScn)) && hasColBounds;
        bool _9852;
        if (_9846)
        {
            _9852 = qPrev.x >= 0.0f;
        }
        else
        {
            _9852 = _9846;
        }
        bool _9858;
        if (_9852)
        {
            _9858 = qPrev.y >= 0.0f;
        }
        else
        {
            _9858 = _9852;
        }
        bool _9866;
        if (_9858)
        {
            _9866 = qPrev.x < sLotSz.x;
        }
        else
        {
            _9866 = _9858;
        }
        bool _9874;
        if (_9866)
        {
            _9874 = qPrev.y < sLotSz.y;
        }
        else
        {
            _9874 = _9866;
        }
        if (_9874)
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
                    bool _9941 = tRoof.x <= tRoof.y;
                    bool _9948;
                    if (_9941)
                    {
                        _9948 = tRoof.y > t;
                    }
                    else
                    {
                        _9948 = _9941;
                    }
                    if (_9948)
                    {
                        float tRoofActive = max(tRoof.x, (minCanopyZ - here.z) / max(sunDir.z, 9.9999997473787516355514526367188e-05f));
                        if (tRoofActive > t)
                        {
                            tTarget = min(tTarget, tRoofActive);
                        }
                    }
                    bool _9975 = tSim.x <= tSim.y;
                    bool _9982;
                    if (_9975)
                    {
                        _9982 = tSim.x > t;
                    }
                    else
                    {
                        _9982 = _9975;
                    }
                    if (_9982)
                    {
                        tTarget = min(tTarget, tSim.x);
                    }
                    if (tScn.x <= tScn.y)
                    {
                        if (tScn.x > t)
                        {
                            tTarget = min(tTarget, tScn.x);
                        }
                        bool _10013;
                        if (insideCore)
                        {
                            _10013 = tCore.y > t;
                        }
                        else
                        {
                            _10013 = insideCore;
                        }
                        if (_10013)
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
        bool _10105;
        if (inRoof)
        {
            _10105 = max(qPrev.z, q.z) >= minCanopyZ;
        }
        else
        {
            _10105 = inRoof;
        }
        if (_10105)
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
        bool _10136 = roofLit > 0.004999999888241291046142578125f;
        bool _10144;
        if (_10136)
        {
            _10144 = (inVox || inSim) || inScn;
        }
        else
        {
            _10144 = _10136;
        }
        if (_10144 && (relZPrev <= maxVoxelH))
        {
            float3 dQ = sunDir * stepLen;
            float rTiles = clamp(0.017999999225139617919921875f + (0.026000000536441802978515625f * tMid), 0.017999999225139617919921875f, 0.25f);
            if (inVox)
            {
                bool _10167 = !hasColBounds;
                bool _10193;
                if (!_10167)
                {
                    float2 param_121 = qMid.xy;
                    float param_122 = min(qPrev.z, q.z);
                    float param_123 = max(qPrev.z, q.z);
                    int param_124 = vAoSize;
                    int param_125 = vAoYBase;
                    float2 param_126 = sLotSz;
                    _10193 = voxelColumnOverlap(param_121, param_122, param_123, param_124, param_125, param_126);
                }
                else
                {
                    _10193 = _10167;
                }
                bool checkHull = _10193;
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
                                _10277 = qBaseCode0;
                            }
                            else
                            {
                                int2 param_139 = qCell;
                                int param_140 = 1;
                                int param_141 = qRow;
                                int2 param_142 = mSize;
                                int param_143 = mBandH;
                                int param_144 = stories;
                                _10277 = maskCatFast(param_139, param_140, param_141, param_142, param_143, param_144);
                            }
                            int rCode = _10277;
                            if (rCode != 0)
                            {
                                _10298 = (ambient_contact.w + (float(qRow) * 2.9500000476837158203125f)) + (float(rCode - 1) / 8.0f);
                            }
                            else
                            {
                                _10298 = qBase0 + (float(qRow) * 2.9500000476837158203125f);
                            }
                            float qFloorH = _10298;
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
    float _10560;
    if (blockerW > 9.9999997473787516355514526367188e-05f)
    {
        _10560 = blockerTSum / blockerW;
    }
    else
    {
        _10560 = 0.0f;
    }
    float avgBlockerT = _10560;
    return float3(combined, combined, avgBlockerT);
}

void frag_main()
{
    float _10806;
    if (ambient_extent.w > 0.5f)
    {
        _10806 = ambient_extent.w;
    }
    else
    {
        _10806 = 1.0f;
    }
    float ambScale = _10806;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _10829 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _10840;
    if (!_10829)
    {
        _10840 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _10840 = _10829;
    }
    bool _10847;
    if (!_10840)
    {
        _10847 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _10847 = _10840;
    }
    bool _10854;
    if (!_10847)
    {
        _10854 = ambient_params.z <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _10854 = _10847;
    }
    if (_10854)
    {
        color = float4(1.0f, 0.0f, 1.0f, 0.0f);
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 pixel = float2(fullPx) + 0.5f.xx;
    float2 param_2 = pixel;
    float4 centre = positionAt(param_2);
    bool _10887 = centre.w > 0.25f;
    bool _10893;
    if (_10887)
    {
        _10893 = centre.w < 0.75f;
    }
    else
    {
        _10893 = _10887;
    }
    bool _10907;
    if (_10893)
    {
        _10907 = int((builtSurfaceMap.Load(int3(int2(pixel), 0)).w * 4.0f) + 0.5f) == 2;
    }
    else
    {
        _10907 = _10893;
    }
    bool builtMeshFace = _10907;
    if (centre.w > 0.75f)
    {
        color = float4(1.0f, 0.0f, 1.0f, 0.0f);
        return;
    }
    float scale = ambient_view.z;
    float _10919;
    if (builtMeshFace)
    {
        _10919 = groundMap.Load(int3(fullPx, 0)).x - (0.0030000000260770320892333984375f * ambient_view.w);
    }
    else
    {
        int2 param_3 = fullPx;
        float param_4 = depthMap.Load(int3(fullPx, 0)).x;
        float param_5 = scale;
        int2 param_6 = limitPx;
        _10919 = closeSpritePinholesDepth(param_3, param_4, param_5, param_6);
    }
    float closedCentreDepth = _10919;
    if (closedCentreDepth < 1.0f)
    {
        centre.z = ((0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f) * 27.7128124237060546875f;
        centre.w = 0.0f;
    }
    float3 p = centre.xyz;
    uint _10962_dummy_parameter;
    int2 vSize = int2(spvTextureSize(voxelMap, uint(0), _10962_dummy_parameter));
    bool hasVoxels = vSize.x > 1;
    int storiesCount = indoorStories();
    uint _10973_dummy_parameter;
    float4 _10976;
    if (int2(spvTextureSize(liftMap, uint(0), _10973_dummy_parameter)).x > 1)
    {
        _10976 = liftMap.Load(int3(fullPx, 0));
    }
    else
    {
        _10976 = 0.0f.xxxx;
    }
    float4 lift = _10976;
    bool onSnow = lift.z > 0.5f;
    float2 horizN = 0.0f.xx;
    float3 nLot = float3(0.0f, 0.0f, 1.0f);
    float onFlatFloor = 1.0f;
    float isVertical = 0.0f;
    float roofCalm = 0.0f;
    float onDynamicSim = 0.0f;
    float surfFaceLit = 1.0f;
    float selfShadow = 1.0f;
    bool _11000 = centre.w > 0.25f;
    bool _11006;
    if (_11000)
    {
        _11006 = lift.w <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _11006 = _11000;
    }
    float3 hereSurf;
    if (_11006)
    {
        float gKey = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
        float2 param_7 = p.xy;
        float param_8 = gKey;
        bool param_9 = true;
        float2 param_10 = ambient_frame.xy;
        hereSurf = lotPoint(param_7, param_8, param_9, param_10);
        if (onSnow)
        {
            hereSurf += float3(0.5f * lift.x, 0.5f * lift.x, lift.y);
        }
    }
    else
    {
        bool hasVertGrad = true;
        bool isSprite = centre.w < 0.25f;
        float _11054;
        if (isSprite)
        {
            _11054 = clamp(2.599999904632568359375f * scale, max(2.599999904632568359375f, ambScale * 1.35000002384185791015625f), max(5.5f, 2.599999904632568359375f * scale));
        }
        else
        {
            _11054 = clamp(1.75f * scale, max(1.75f, ambScale), max(4.0f, 1.75f * scale));
        }
        float _step = _11054;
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
        bool _11130 = leftP.w < 0.75f;
        bool _11138;
        if (_11130)
        {
            _11138 = (leftP.w < 0.25f) == isSprite;
        }
        else
        {
            _11138 = _11130;
        }
        bool _11149;
        if (_11138)
        {
            _11149 = abs(p.z - left.z) < maxCont;
        }
        else
        {
            _11149 = _11138;
        }
        bool lOk = _11149;
        bool _11153 = rightP.w < 0.75f;
        bool _11161;
        if (_11153)
        {
            _11161 = (rightP.w < 0.25f) == isSprite;
        }
        else
        {
            _11161 = _11153;
        }
        bool _11172;
        if (_11161)
        {
            _11172 = abs(right.z - p.z) < maxCont;
        }
        else
        {
            _11172 = _11161;
        }
        bool rOk = _11172;
        bool _11176 = upP.w < 0.75f;
        bool _11184;
        if (_11176)
        {
            _11184 = (upP.w < 0.25f) == isSprite;
        }
        else
        {
            _11184 = _11176;
        }
        bool _11195;
        if (_11184)
        {
            _11195 = abs(p.z - up.z) < maxCont;
        }
        else
        {
            _11195 = _11184;
        }
        bool uOk = _11195;
        bool _11199 = downP.w < 0.75f;
        bool _11207;
        if (_11199)
        {
            _11207 = (downP.w < 0.25f) == isSprite;
        }
        else
        {
            _11207 = _11199;
        }
        bool _11218;
        if (_11207)
        {
            _11218 = abs(down.z - p.z) < maxCont;
        }
        else
        {
            _11218 = _11207;
        }
        bool dOk = _11218;
        float creaseTol = max(2.2000000476837158203125f, (0.550000011920928955078125f * _step) / max(scale, 0.25f));
        float dLx = p.z - left.z;
        float dRx = right.z - p.z;
        float dUy = p.z - up.z;
        float dDy = down.z - p.z;
        bool _11253 = lOk && rOk;
        bool _11262;
        if (_11253)
        {
            _11262 = abs(dRx - dLx) < creaseTol;
        }
        else
        {
            _11262 = _11253;
        }
        bool _11270;
        if (_11262)
        {
            _11270 = (dRx * dLx) >= (-0.0500000007450580596923828125f);
        }
        else
        {
            _11270 = _11262;
        }
        bool xSmooth = _11270;
        bool _11274 = uOk && dOk;
        bool _11283;
        if (_11274)
        {
            _11283 = abs(dDy - dUy) < creaseTol;
        }
        else
        {
            _11283 = _11274;
        }
        bool _11290;
        if (_11283)
        {
            _11290 = (dDy * dUy) >= (-0.0500000007450580596923828125f);
        }
        else
        {
            _11290 = _11283;
        }
        bool ySmooth = _11290;
        float3 _11293;
        if (xSmooth)
        {
            _11293 = (right - left) * 0.5f;
        }
        else
        {
            float3 _11302;
            if (lOk)
            {
                _11302 = p - left;
            }
            else
            {
                float3 _11310;
                if (rOk)
                {
                    _11310 = right - p;
                }
                else
                {
                    _11310 = float3(_step / max(scale, 0.25f), 0.0f, 0.0f);
                }
                _11302 = _11310;
            }
            _11293 = _11302;
        }
        float3 dx = _11293;
        float3 _11327;
        if (ySmooth)
        {
            _11327 = (down - up) * 0.5f;
        }
        else
        {
            float3 _11336;
            if (uOk)
            {
                _11336 = p - up;
            }
            else
            {
                float3 _11344;
                if (dOk)
                {
                    _11344 = down - p;
                }
                else
                {
                    _11344 = float3(0.0f, _step / max(scale, 0.25f), 0.0f);
                }
                _11336 = _11344;
            }
            _11327 = _11336;
        }
        float3 dy = _11327;
        float fineStep = max(1.0f, ambScale);
        bool _11366 = (!lOk) && (!rOk);
        bool _11373;
        if (_11366)
        {
            _11373 = _step > (fineStep + 0.5f);
        }
        else
        {
            _11373 = _11366;
        }
        if (_11373)
        {
            float fineMaxCont = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
            float2 param_15 = pixel - float2(fineStep, 0.0f);
            float4 lfP = positionAt(param_15);
            float2 param_16 = pixel + float2(fineStep, 0.0f);
            float4 rfP = positionAt(param_16);
            bool _11401 = lfP.w < 0.75f;
            bool _11409;
            if (_11401)
            {
                _11409 = (lfP.w < 0.25f) == isSprite;
            }
            else
            {
                _11409 = _11401;
            }
            bool _11420;
            if (_11409)
            {
                _11420 = abs(p.z - lfP.z) < fineMaxCont;
            }
            else
            {
                _11420 = _11409;
            }
            bool lfOk = _11420;
            bool _11424 = rfP.w < 0.75f;
            bool _11432;
            if (_11424)
            {
                _11432 = (rfP.w < 0.25f) == isSprite;
            }
            else
            {
                _11432 = _11424;
            }
            bool _11443;
            if (_11432)
            {
                _11443 = abs(rfP.z - p.z) < fineMaxCont;
            }
            else
            {
                _11443 = _11432;
            }
            bool rfOk = _11443;
            if (lfOk || rfOk)
            {
                float3 _11452;
                if (lfOk && rfOk)
                {
                    _11452 = (rfP.xyz - lfP.xyz) * 0.5f;
                }
                else
                {
                    float3 _11463;
                    if (lfOk)
                    {
                        _11463 = p - lfP.xyz;
                    }
                    else
                    {
                        _11463 = rfP.xyz - p;
                    }
                    _11452 = _11463;
                }
                dx = _11452;
            }
        }
        hasVertGrad = uOk || dOk;
        bool _11484 = (!uOk) && (!dOk);
        bool _11491;
        if (_11484)
        {
            _11491 = _step > (fineStep + 0.5f);
        }
        else
        {
            _11491 = _11484;
        }
        if (_11491)
        {
            float fineMaxCont_1 = max(1.7999999523162841796875f, (1.35000002384185791015625f * fineStep) / max(scale, 0.25f));
            float2 param_17 = pixel - float2(0.0f, fineStep);
            float4 ufP = positionAt(param_17);
            float2 param_18 = pixel + float2(0.0f, fineStep);
            float4 dfP = positionAt(param_18);
            bool _11518 = ufP.w < 0.75f;
            bool _11532;
            if (_11518)
            {
                bool _11523 = ufP.w < 0.75f;
                bool _11529;
                if (_11523)
                {
                    _11529 = ufP.w < 0.25f;
                }
                else
                {
                    _11529 = _11523;
                }
                _11532 = _11529 == isSprite;
            }
            else
            {
                _11532 = _11518;
            }
            bool _11543;
            if (_11532)
            {
                _11543 = abs(p.z - ufP.z) < fineMaxCont_1;
            }
            else
            {
                _11543 = _11532;
            }
            bool ufOk = _11543;
            bool _11547 = dfP.w < 0.75f;
            bool _11561;
            if (_11547)
            {
                bool _11552 = dfP.w < 0.75f;
                bool _11558;
                if (_11552)
                {
                    _11558 = dfP.w < 0.25f;
                }
                else
                {
                    _11558 = _11552;
                }
                _11561 = _11558 == isSprite;
            }
            else
            {
                _11561 = _11547;
            }
            bool _11572;
            if (_11561)
            {
                _11572 = abs(dfP.z - p.z) < fineMaxCont_1;
            }
            else
            {
                _11572 = _11561;
            }
            bool dfOk = _11572;
            hasVertGrad = ufOk || dfOk;
            if (hasVertGrad)
            {
                float3 _11582;
                if (ufOk && dfOk)
                {
                    _11582 = (dfP.xyz - ufP.xyz) * 0.5f;
                }
                else
                {
                    float3 _11593;
                    if (ufOk)
                    {
                        _11593 = p - ufP.xyz;
                    }
                    else
                    {
                        _11593 = dfP.xyz - p;
                    }
                    _11582 = _11593;
                }
                dy = _11582;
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
            bool _11668;
            if (lOk)
            {
                _11668 = l2P.w < 0.25f;
            }
            else
            {
                _11668 = lOk;
            }
            bool _11679;
            if (_11668)
            {
                _11679 = abs(left.z - l2.z) < maxCont;
            }
            else
            {
                _11679 = _11668;
            }
            bool _11690;
            if (_11679)
            {
                _11690 = abs(p.z - l2.z) < maxCont2;
            }
            else
            {
                _11690 = _11679;
            }
            bool _11707;
            if (_11690)
            {
                _11707 = abs((p.z - left.z) - (left.z - l2.z)) < creaseTol;
            }
            else
            {
                _11707 = _11690;
            }
            bool l2Ok = _11707;
            bool _11715;
            if (rOk)
            {
                _11715 = r2P.w < 0.25f;
            }
            else
            {
                _11715 = rOk;
            }
            bool _11726;
            if (_11715)
            {
                _11726 = abs(r2.z - right.z) < maxCont;
            }
            else
            {
                _11726 = _11715;
            }
            bool _11737;
            if (_11726)
            {
                _11737 = abs(r2.z - p.z) < maxCont2;
            }
            else
            {
                _11737 = _11726;
            }
            bool _11754;
            if (_11737)
            {
                _11754 = abs((r2.z - right.z) - (right.z - p.z)) < creaseTol;
            }
            else
            {
                _11754 = _11737;
            }
            bool r2Ok = _11754;
            bool _11762;
            if (uOk)
            {
                _11762 = u2P.w < 0.25f;
            }
            else
            {
                _11762 = uOk;
            }
            bool _11773;
            if (_11762)
            {
                _11773 = abs(up.z - u2.z) < maxCont;
            }
            else
            {
                _11773 = _11762;
            }
            bool _11784;
            if (_11773)
            {
                _11784 = abs(p.z - u2.z) < maxCont2;
            }
            else
            {
                _11784 = _11773;
            }
            bool _11801;
            if (_11784)
            {
                _11801 = abs((p.z - up.z) - (up.z - u2.z)) < creaseTol;
            }
            else
            {
                _11801 = _11784;
            }
            bool u2Ok = _11801;
            bool _11809;
            if (dOk)
            {
                _11809 = d2P.w < 0.25f;
            }
            else
            {
                _11809 = dOk;
            }
            bool _11820;
            if (_11809)
            {
                _11820 = abs(d2.z - down.z) < maxCont;
            }
            else
            {
                _11820 = _11809;
            }
            bool _11831;
            if (_11820)
            {
                _11831 = abs(d2.z - p.z) < maxCont2;
            }
            else
            {
                _11831 = _11820;
            }
            bool _11848;
            if (_11831)
            {
                _11848 = abs((d2.z - down.z) - (down.z - p.z)) < creaseTol;
            }
            else
            {
                _11848 = _11831;
            }
            bool d2Ok = _11848;
            if ((xSmooth && l2Ok) && r2Ok)
            {
                dx = (r2 - l2) * 0.25f;
            }
            else
            {
                if (((!xSmooth) && lOk) && rOk)
                {
                    float _11871;
                    if (l2Ok)
                    {
                        _11871 = abs((p.z - left.z) - (left.z - l2.z));
                    }
                    else
                    {
                        _11871 = 10000.0f;
                    }
                    float errL = _11871;
                    float _11891;
                    if (r2Ok)
                    {
                        _11891 = abs((r2.z - right.z) - (right.z - p.z));
                    }
                    else
                    {
                        _11891 = 10000.0f;
                    }
                    float errR = _11891;
                    float3 _11911;
                    if (errR < errL)
                    {
                        float3 _11915;
                        if (r2Ok)
                        {
                            _11915 = (r2 - p) * 0.5f;
                        }
                        else
                        {
                            _11915 = right - p;
                        }
                        _11911 = _11915;
                    }
                    else
                    {
                        float3 _11929;
                        if (l2Ok)
                        {
                            _11929 = (p - l2) * 0.5f;
                        }
                        else
                        {
                            _11929 = p - left;
                        }
                        _11911 = _11929;
                    }
                    dx = _11911;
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
                    float _11964;
                    if (u2Ok)
                    {
                        _11964 = abs((p.z - up.z) - (up.z - u2.z));
                    }
                    else
                    {
                        _11964 = 10000.0f;
                    }
                    float errU = _11964;
                    float _11983;
                    if (d2Ok)
                    {
                        _11983 = abs((d2.z - down.z) - (down.z - p.z));
                    }
                    else
                    {
                        _11983 = 10000.0f;
                    }
                    float errD = _11983;
                    float3 _12003;
                    if (errD < errU)
                    {
                        float3 _12007;
                        if (d2Ok)
                        {
                            _12007 = (d2 - p) * 0.5f;
                        }
                        else
                        {
                            _12007 = down - p;
                        }
                        _12003 = _12007;
                    }
                    else
                    {
                        float3 _12021;
                        if (u2Ok)
                        {
                            _12021 = (p - u2) * 0.5f;
                        }
                        else
                        {
                            _12021 = p - up;
                        }
                        _12003 = _12021;
                    }
                    dy = _12003;
                }
            }
        }
        float3 rawCross = cross(dy, dx);
        float rawLen = length(rawCross);
        float3 _12044;
        if (rawLen > 9.9999997473787516355514526367188e-06f)
        {
            _12044 = rawCross / rawLen.xxx;
        }
        else
        {
            _12044 = float3(0.0f, 0.0f, 1.0f);
        }
        float3 n = _12044;
        if (n.z < 0.0f)
        {
            n = -n;
        }
        float3 nSurf = n;
        float3 _12066;
        if (centre.w > 0.25f)
        {
            _12066 = n;
        }
        else
        {
            _12066 = normalize(lerp(n, float3(0.0f, 0.0f, 1.0f), 0.25f.xxx));
        }
        float3 normal = _12066;
        float _12080;
        if (centre.w < 0.25f)
        {
            _12080 = (0.62000000476837158203125f - closedCentreDepth) / 0.0030000000260770320892333984375f;
        }
        else
        {
            _12080 = ((0.62000000476837158203125f - groundMap.Load(int3(fullPx, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
        }
        float key = _12080;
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
            uint _12122_dummy_parameter;
            if (int2(spvTextureSize(overheadMap, uint(0), _12122_dummy_parameter)).x > 1)
            {
                float2 param_27 = pixel;
                float gAtHere = groundAt(param_27);
                float _12134;
                if (gAtHere > (-10000.0f))
                {
                    float2 param_28 = p.xy;
                    float param_29 = gAtHere / 27.7128124237060546875f;
                    bool param_30 = true;
                    float2 param_31 = ambient_frame.xy;
                    _12134 = lotPoint(param_28, param_29, param_30, param_31).z;
                }
                else
                {
                    float2 param_32 = here.xy;
                    float param_33 = ambient_contact.w;
                    _12134 = terrainBaseClamped(param_32, param_33);
                }
                float fallbackBaseZ = _12134;
                float2 param_34 = here.xy;
                float param_35 = fallbackBaseZ;
                float groundBaseZ = terrainBaseAt(param_34, param_35);
                riseHere = max(0.0f, here.z - groundBaseZ) * 40.0f;
            }
            else
            {
                float2 param_36 = pixel;
                bool _12176 = groundAt(param_36) < (-10000.0f);
                bool _12185;
                if (!_12176)
                {
                    float2 param_37 = pixel + float2(0.0f, 4.0f);
                    _12185 = groundAt(param_37) < (-10000.0f);
                }
                else
                {
                    _12185 = _12176;
                }
                float _12186;
                if (_12185)
                {
                    _12186 = max(20.0f, (here.z - ambient_contact.w) * 40.0f);
                }
                else
                {
                    float2 param_38 = pixel;
                    float param_39 = p.z;
                    _12186 = riseAt(param_38, param_39);
                }
                riseHere = _12186;
            }
        }
        float _12211;
        if (centre.w > 0.25f)
        {
            _12211 = 1.0f;
        }
        else
        {
            _12211 = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
        }
        float onGround = (1.0f - smoothstep(2.0f, 6.0f, riseHere)) * _12211;
        if (onSnow)
        {
            here += float3(0.5f * lift.x, 0.5f * lift.x, lift.y);
            onGround = 1.0f;
        }
        int2 hereCell = int2(floor(here.xy + ambient_frame.w.xx));
        int2 param_40 = hereCell;
        int param_41 = 0;
        float param_42 = here.z;
        float hereBase0 = floorAt(param_40, param_41, param_42);
        int candUpperRow = clamp(int(floor(((here.z - hereBase0) / 2.9500000476837158203125f) + 0.5f)), 1, max(1, (storiesCount - 1)));
        float _12270;
        if (candUpperRow < storiesCount)
        {
            int2 param_43 = hereCell;
            int param_44 = candUpperRow;
            float param_45 = -100.0f;
            _12270 = floorAt(param_43, param_44, param_45);
        }
        else
        {
            _12270 = -100.0f;
        }
        float floor2Z = _12270;
        float _12286;
        if (floor2Z > (-50.0f))
        {
            _12286 = (1.0f - smoothstep(0.07999999821186065673828125f, 0.2199999988079071044921875f, abs(here.z - floor2Z))) * smoothstep(0.550000011920928955078125f, 0.819999992847442626953125f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f)));
        }
        else
        {
            _12286 = 0.0f;
        }
        float onLevel2Floor = _12286;
        float _12306;
        if (floor2Z > (-50.0f))
        {
            _12306 = floor2Z;
        }
        else
        {
            float _12314;
            if (candUpperRow < storiesCount)
            {
                _12314 = hereBase0 + (float(candUpperRow) * 2.9500000476837158203125f);
            }
            else
            {
                _12314 = -100.0f;
            }
            _12306 = _12314;
        }
        float seamZ = _12306;
        float rimKeyShift = smoothstep(0.449999988079071044921875f, 0.75f, dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f))) * 0.100000001490116119384765625f;
        float4 built = builtSurfaceMap.Load(int3(int2(pixel), 0));
        int _12343;
        if ((centre.w < 0.25f) && (!onSnow))
        {
            _12343 = int((built.w * 4.0f) + 0.5f);
        }
        else
        {
            _12343 = 0;
        }
        int builtKind = _12343;
        float slabRim = 0.0f;
        float slabDz = 0.0f;
        bool _12362 = ((builtKind == 0) || (builtKind == 1)) && (!onSnow);
        bool _12368;
        if (_12362)
        {
            _12368 = centre.w < 0.25f;
        }
        else
        {
            _12368 = _12362;
        }
        bool _12371 = _12368 && (seamZ > (-50.0f));
        bool _12379;
        if (_12371)
        {
            _12379 = here.z >= (seamZ - 0.0599999986588954925537109375f);
        }
        else
        {
            _12379 = _12371;
        }
        bool _12388;
        if (_12379)
        {
            _12388 = here.z <= (seamZ + 0.23999999463558197021484375f);
        }
        else
        {
            _12388 = _12379;
        }
        if (_12388)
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
                float _12476 = matchArchWall(param_51, param_52, param_53, param_54, param_55, param_56);
                float3 tmpPos = param_55;
                float2 tmpN = param_56;
                float rimWall = _12476;
                if (rimWall > 0.5f)
                {
                    slabRim = 1.0f;
                    slabDz = testDz;
                }
            }
        }
        onLevel2Floor *= (1.0f - slabRim);
        onFlatFloor = max(onGround, onLevel2Floor);
        bool _12494 = centre.w < 0.25f;
        bool _12503;
        if (_12494)
        {
            uint _12500_dummy_parameter;
            _12503 = int2(spvTextureSize(simMaskMap, uint(0), _12500_dummy_parameter)).x > 1;
        }
        else
        {
            _12503 = _12494;
        }
        float _12504;
        if (_12503)
        {
            _12504 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x;
        }
        else
        {
            _12504 = 0.0f;
        }
        float simMaskVal = _12504;
        onDynamicSim = smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, simMaskVal);
        uint _12521_dummy_parameter;
        bool _12529 = ((int2(spvTextureSize(simMaskMap, uint(0), _12521_dummy_parameter)).x <= 1) && (onDynamicSim < 0.9900000095367431640625f)) && hasVoxels;
        bool _12535;
        if (_12529)
        {
            _12535 = ambient_shadowView.w > 0.5f;
        }
        else
        {
            _12535 = _12529;
        }
        bool _12541;
        if (_12535)
        {
            _12541 = centre.w < 0.25f;
        }
        else
        {
            _12541 = _12535;
        }
        if (_12541)
        {
            float2 wpSelf = ambient_shadowView.xy + (p.xy * ambient_shadowView.z);
            bool _12558 = wpSelf.x >= ambient_dynShadowBounds.x;
            bool _12566;
            if (_12558)
            {
                _12566 = wpSelf.y >= ambient_dynShadowBounds.y;
            }
            else
            {
                _12566 = _12558;
            }
            bool _12574;
            if (_12566)
            {
                _12574 = wpSelf.x <= ambient_dynShadowBounds.z;
            }
            else
            {
                _12574 = _12566;
            }
            bool _12582;
            if (_12574)
            {
                _12582 = wpSelf.y <= ambient_dynShadowBounds.w;
            }
            else
            {
                _12582 = _12574;
            }
            if (_12582)
            {
                uint _12588_dummy_parameter;
                float2 wSize = float2(int2(spvTextureSize(worldDepthMap, uint(0), _12588_dummy_parameter)));
                bool _12592 = all(bool2(wpSelf.x >= 0.0f.xx.x, wpSelf.y >= 0.0f.xx.y));
                bool _12599;
                if (_12592)
                {
                    _12599 = all(bool2(wpSelf.x < wSize.x, wpSelf.y < wSize.y));
                }
                else
                {
                    _12599 = _12592;
                }
                if (_12599)
                {
                    float wSelf = worldDepthMap.Load(int3(clamp(int2(floor(wpSelf)), int2(0, 0), int2(wSize) - int2(1, 1)), 0)).x;
                    bool _12616 = wSelf < 0.99989998340606689453125f;
                    bool _12626;
                    if (_12616)
                    {
                        _12626 = abs(((0.62000000476837158203125f - wSelf) / 0.0030000000260770320892333984375f) - key) < 0.07999999821186065673828125f;
                    }
                    else
                    {
                        _12626 = _12616;
                    }
                    if (_12626)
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
            float2 param_57 = p.xy;
            float param_58 = key;
            float2 param_59 = matchedWallN;
            matchedWallPos = builtWallPoint(param_57, param_58, param_59);
            archWallMatch = 1.0f;
        }
        else
        {
            bool _12659 = builtKind == 0;
            bool _12668;
            if (!_12659)
            {
                _12668 = (builtKind == 1) && (slabRim > 0.5f);
            }
            else
            {
                _12668 = _12659;
            }
            bool _12671 = _12668 && (!onSnow);
            bool _12677;
            if (_12671)
            {
                _12677 = centre.w < 0.25f;
            }
            else
            {
                _12677 = _12671;
            }
            if (((_12677 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f))
            {
                float _12694;
                if (hasVertGrad && (slabRim < 0.5f))
                {
                    _12694 = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
                }
                else
                {
                    _12694 = 0.0f;
                }
                float upCheck = _12694;
                float wallStoryRel = max(0.0f, (here.z - hereBase0) - (floor(max(0.0f, (here.z - hereBase0) + 0.0500000007450580596923828125f) / 2.9500000476837158203125f) * 2.9500000476837158203125f));
                float midWallBand = smoothstep(0.4600000083446502685546875f, 0.60000002384185791015625f, wallStoryRel) * (1.0f - smoothstep(2.6700000762939453125f, 2.809999942779541015625f, wallStoryRel));
                float upLo = lerp(0.2800000011920928955078125f, 0.560000002384185791015625f, midWallBand);
                float upHi = lerp(0.439999997615814208984375f, 0.7200000286102294921875f, midWallBand);
                if (upCheck < upHi)
                {
                    float wallKey = key - (slabRim * rimKeyShift);
                    float _12763;
                    if (slabRim > 0.5f)
                    {
                        _12763 = 0.0f;
                    }
                    else
                    {
                        _12763 = nSurf.x;
                    }
                    float3 param_60 = here + float3(0.0f, 0.0f, slabDz);
                    float2 param_61 = p.xy - float2(0.0f, 40.0f * slabDz);
                    float param_62 = wallKey + (0.800000011920928955078125f * slabDz);
                    float param_63 = _12763;
                    float3 param_64;
                    float2 param_65;
                    float _12776 = matchArchWall(param_60, param_61, param_62, param_63, param_64, param_65);
                    matchedWallPos = param_64;
                    matchedWallN = param_65;
                    archWallMatch = _12776;
                    if (archWallMatch > 0.001000000047497451305389404296875f)
                    {
                        if (slabRim > 0.5f)
                        {
                            matchedWallPos.z = here.z;
                        }
                        archWallMatch *= (1.0f - smoothstep(upLo, upHi, upCheck));
                        float _12800;
                        if (slabRim > 0.5f)
                        {
                            _12800 = 0.0f;
                        }
                        else
                        {
                            _12800 = smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, dot(here.xy - matchedWallPos.xy, matchedWallN));
                        }
                        float frontOfWall = _12800;
                        if (hasVoxels && (frontOfWall > 0.001000000047497451305389404296875f))
                        {
                            int2 param_66 = vSize;
                            int vAoRows = voxelAoRows(param_66);
                            int vHalfH = ((vSize.x / 2) + 128) + (256 * vAoRows);
                            float vTopMarginHalf = float(64 + (256 * vAoRows));
                            int2 vSliceMax = int2(vSize.x - 1, vHalfH - 1);
                            float2 lotSz = max(ambient_drift.zw, 1.0f.xx);
                            float3 param_67 = here;
                            int2 param_68 = vSize;
                            int param_69 = vHalfH;
                            float param_70 = vTopMarginHalf;
                            int2 param_71 = vSliceMax;
                            float2 param_72 = lotSz;
                            float param_73 = 0.07999999821186065673828125f;
                            float selfHull = frontOfWall * dualViewHullSolid(param_67, param_68, param_69, param_70, param_71, param_72, param_73);
                            archWallMatch *= (1.0f - smoothstep(0.180000007152557373046875f, 0.579999983310699462890625f, selfHull));
                        }
                    }
                }
            }
        }
        bool _12877 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.5f);
        bool _12883;
        if (_12877)
        {
            _12883 = centre.w < 0.25f;
        }
        else
        {
            _12883 = _12877;
        }
        bool _12890 = (_12883 && (onLevel2Floor < 0.25f)) && (riseHere > 108.0f);
        bool _12897;
        if (_12890)
        {
            float3 param_74 = here;
            _12897 = indoors(param_74) < 0.20000000298023223876953125f;
        }
        else
        {
            _12897 = _12890;
        }
        float _12898;
        if (_12897)
        {
            _12898 = (smoothstep(108.0f, 116.0f, riseHere) * smoothstep(0.319999992847442626953125f, 0.60000002384185791015625f, dot(normal, float3(0.0f, -0.866025388240814208984375f, 0.5f)))) * (1.0f - archWallMatch);
        }
        else
        {
            _12898 = 0.0f;
        }
        float highRoof = _12898;
        roofCalm = clamp(max(roofSnow, highRoof), 0.0f, 1.0f);
        float nUp = dot(nSurf, float3(0.0f, -0.866025388240814208984375f, 0.5f));
        float nToward = dot(nSurf, float3(0.0f, 0.5f, 0.866025388240814208984375f));
        float nRight = nSurf.x;
        nLot = float3((nToward + nRight) * 0.707106769084930419921875f, (nToward - nRight) * 0.707106769084930419921875f, nUp);
        float2 _12942;
        if (length(nLot.xy) > 0.1500000059604644775390625f)
        {
            _12942 = normalize(nLot.xy);
        }
        else
        {
            _12942 = 0.0f.xx;
        }
        horizN = _12942;
        float gableWall = 0.0f;
        bool _12957 = ((!onSnow) && hasVertGrad) && (archWallMatch < 0.9900000095367431640625f);
        bool _12963;
        if (_12957)
        {
            _12963 = centre.w < 0.25f;
        }
        else
        {
            _12963 = _12957;
        }
        bool _12976 = (((_12963 && (onFlatFloor < 0.5f)) && (onDynamicSim < 0.5f)) && (roofSnow < 0.5f)) && (riseHere > 102.0f);
        bool _12983;
        if (_12976)
        {
            float3 param_75 = here;
            _12983 = indoors(param_75) < 0.20000000298023223876953125f;
        }
        else
        {
            _12983 = _12976;
        }
        if (_12983)
        {
            float upAbs = abs(nUp);
            bool _12990 = upAbs < 0.319999992847442626953125f;
            bool _12997;
            if (_12990)
            {
                _12997 = length(nLot.xy) > 0.5f;
            }
            else
            {
                _12997 = _12990;
            }
            if (_12997)
            {
                gableWall = (smoothstep(102.0f, 112.0f, riseHere) * (1.0f - smoothstep(0.180000007152557373046875f, 0.319999992847442626953125f, upAbs))) * (1.0f - archWallMatch);
                if (hasVoxels && (gableWall > 0.001000000047497451305389404296875f))
                {
                    int2 param_76 = vSize;
                    int vAoRows_1 = voxelAoRows(param_76);
                    int vHalfH_1 = ((vSize.x / 2) + 128) + (256 * vAoRows_1);
                    float vTopMarginHalf_1 = float(64 + (256 * vAoRows_1));
                    int2 vSliceMax_1 = int2(vSize.x - 1, vHalfH_1 - 1);
                    float2 lotSz_1 = max(ambient_drift.zw, 1.0f.xx);
                    float3 param_77 = here;
                    int2 param_78 = vSize;
                    int param_79 = vHalfH_1;
                    float param_80 = vTopMarginHalf_1;
                    int2 param_81 = vSliceMax_1;
                    float2 param_82 = lotSz_1;
                    float param_83 = 0.1599999964237213134765625f;
                    float gHull = dualViewHullSolid(param_77, param_78, param_79, param_80, param_81, param_82, param_83);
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
        float2 _13153;
        if (sunHorizLen > 9.9999997473787516355514526367188e-05f)
        {
            _13153 = ambient_sunLot.xy / sunHorizLen.xx;
        }
        else
        {
            _13153 = float2(1.0f, 0.0f);
        }
        float2 sunDirXY = _13153;
        float _13168;
        if (length(horizN) > 0.5f)
        {
            _13168 = smoothstep(0.0f, 0.20000000298023223876953125f, dot(horizN, sunDirXY));
        }
        else
        {
            _13168 = faceLit;
        }
        float vertFaceLit = _13168;
        surfFaceLit = lerp(faceLit, vertFaceLit, isVertical);
        selfShadow = lerp(1.0f, surfFaceLit, max(isVertical, roofCalm));
        if (selfShadow <= 0.00999999977648258209228515625f)
        {
            color = float4(0.0f, 0.0f, 0.0f, 0.039999999105930328369140625f);
            return;
        }
    }
    float3 param_84 = hereSurf;
    float param_85 = onFlatFloor;
    float2 param_86 = lerp(horizN, 0.0f.xx, onDynamicSim.xx);
    float3 wall = wallRay(param_84, param_85, param_86);
    if (wall.x <= 0.00999999977648258209228515625f)
    {
        color = float4(0.0f, 0.0f, 0.0f, clamp(wall.z / 7.5f, 0.039999999105930328369140625f, 1.0f));
        return;
    }
    int orient = int(ambient_clouds.z + 0.5f);
    float2 _13225;
    if ((orient & 1) == 0)
    {
        _13225 = ambient_drift.zw;
    }
    else
    {
        _13225 = ambient_drift.wz;
    }
    float2 camLotSz = max(_13225, 1.0f.xx);
    bool _13243 = (centre.w < 0.25f) && (onFlatFloor < 0.5f);
    bool _13276;
    if (_13243)
    {
        bool _13248 = hereSurf.x < 0.25f;
        bool _13255;
        if (!_13248)
        {
            _13255 = hereSurf.y < 0.25f;
        }
        else
        {
            _13255 = _13248;
        }
        bool _13265;
        if (!_13255)
        {
            _13265 = hereSurf.x > (camLotSz.x - 0.25f);
        }
        else
        {
            _13265 = _13255;
        }
        bool _13275;
        if (!_13265)
        {
            _13275 = hereSurf.y > (camLotSz.y - 0.25f);
        }
        else
        {
            _13275 = _13265;
        }
        _13276 = _13275;
    }
    else
    {
        _13276 = _13243;
    }
    bool onOffLotSprite = _13276;
    float scenerySelfGuard = onOffLotSprite ? 1.0499999523162841796875f : 0.0500000007450580596923828125f;
    float2 ignCoord = floor(gl_FragCoord.xy) - floor(floor(ambient_view.xy + 0.5f.xx) / ambScale.xx);
    float ignPhase = frac(52.98291778564453125f * frac(dot(ignCoord, float2(0.067110560834407806396484375f, 0.005837149918079376220703125f))));
    float ignAngle = frac(52.98291778564453125f * frac(dot(ignCoord + float2(17.0f, 31.0f), float2(0.067110560834407806396484375f, 0.005837149918079376220703125f))));
    float2 param_87 = hereSurf.xy;
    float param_88 = hereSurf.z;
    float hereRelZ = hereSurf.z - terrainBaseAt(param_87, param_88);
    float3 marchOrigin = (hereSurf + float3(horizN * (0.20000000298023223876953125f * isVertical), 0.0f)) + (nLot * (0.180000007152557373046875f * roofCalm));
    float marchStart = lerp(lerp(0.64999997615814208984375f, 0.180000007152557373046875f, roofCalm), 0.1599999964237213134765625f, isVertical);
    marchStart = lerp(marchStart, 0.0599999986588954925537109375f, onFlatFloor);
    float selfSimGuard = lerp(0.100000001490116119384765625f, 0.62000000476837158203125f, onDynamicSim);
    float canopyClearZ = hereRelZ + lerp(0.20000000298023223876953125f, -0.0500000007450580596923828125f, isVertical);
    float3 param_89 = marchOrigin;
    float param_90 = marchStart;
    float param_91 = canopyClearZ;
    float param_92 = selfSimGuard;
    float param_93 = scenerySelfGuard;
    float param_94 = ignPhase;
    float param_95 = ignAngle;
    int2 param_96 = vSize;
    int param_97 = storiesCount;
    float3 march = sunMarchFast(param_89, param_90, param_91, param_92, param_93, param_94, param_95, param_96, param_97);
    float lit = min(min(wall.x, march.x), selfShadow);
    float window = 0.0f;
    bool _13388 = wall.y > 0.001000000047497451305389404296875f;
    bool _13394;
    if (_13388)
    {
        _13394 = march.x > 0.001000000047497451305389404296875f;
    }
    else
    {
        _13394 = _13388;
    }
    if (_13394)
    {
        float2 insideOffset = horizN * (0.25f * isVertical);
        float3 param_98 = hereSurf + float3(insideOffset, 0.0f);
        float inside = indoors(param_98);
        window = ((inside * max(onFlatFloor, isVertical * surfFaceLit)) * wall.y) * march.x;
    }
    float wallOcc = 1.0f - wall.x;
    float marchOcc = 1.0f - march.x;
    float selfOcc = 1.0f - selfShadow;
    float bSum = (wallOcc * wall.z) + (marchOcc * march.z);
    float bW = (wallOcc + marchOcc) + selfOcc;
    float _13454;
    if (bW > 9.9999997473787516355514526367188e-05f)
    {
        _13454 = clamp((bSum / bW) / 7.5f, 0.039999999105930328369140625f, 1.0f);
    }
    else
    {
        _13454 = 0.0f;
    }
    float penumbra = _13454;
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
