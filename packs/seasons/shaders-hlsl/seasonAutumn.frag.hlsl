static const float2 _2966[8] = { float2(1.0f, 0.0f), 0.707106769084930419921875f.xx, float2(0.0f, 1.0f), float2(-0.707106769084930419921875f, 0.707106769084930419921875f), float2(-1.0f, 0.0f), (-0.707106769084930419921875f).xx, float2(0.0f, -1.0f), float2(0.707106769084930419921875f, -0.707106769084930419921875f) };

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
    float4 ambient_season : packoffset(c12);
    float4 ambient_lamps[64] : packoffset(c13);
    float4 ambient_prints[16] : packoffset(c77);
    float4 ambient_seasonExtra : packoffset(c93);
    float4 ambient_seasonExtra2 : packoffset(c94);
    float4 ambient_shadowView : packoffset(c95);
    float4 ambient_prevView : packoffset(c96);
    float4 ambient_outdoorTint : packoffset(c97);
};

Texture2D<float4> depthMap : register(t0, space2);
SamplerState _depthMap_sampler : register(s0, space2);
Texture2D<float4> groundMap : register(t1, space2);
SamplerState _groundMap_sampler : register(s1, space2);
Texture2D<float4> indoorMap : register(t3, space2);
SamplerState _indoorMap_sampler : register(s3, space2);
Texture2D<float4> overheadMap : register(t6, space2);
SamplerState _overheadMap_sampler : register(s6, space2);
Texture2D<float4> heightMap : register(t2, space2);
SamplerState _heightMap_sampler : register(s2, space2);
Texture2D<float4> trailMap : register(t5, space2);
SamplerState _trailMap_sampler : register(s5, space2);
Texture2D<float4> outFloraMap : register(t9, space2);
SamplerState _outFloraMap_sampler : register(s9, space2);
Texture2D<float4> surMask : register(t10, space2);
SamplerState _surMask_sampler : register(s10, space2);
Texture2D<float4> source : register(t4, space2);
SamplerState _source_sampler : register(s4, space2);
Texture2D<float4> simMap : register(t7, space2);
SamplerState _simMap_sampler : register(s7, space2);
Texture2D<float4> spriteMap : register(t8, space2);
SamplerState _spriteMap_sampler : register(s8, space2);
Texture2D<float4> builtSurfaceMap : register(t11, space2);
SamplerState _builtSurfaceMap_sampler : register(s11, space2);

static float4 gl_FragCoord;
static float4 lift;
static float4 color;

struct SPIRV_Cross_Input
{
    float4 gl_FragCoord : SV_Position;
};

struct SPIRV_Cross_Output
{
    float4 color : SV_Target0;
    float4 lift : SV_Target1;
};

uint2 spvTextureSize(Texture2D<float4> Tex, uint Level, out uint Param)
{
    uint2 ret;
    Tex.GetDimensions(Level, ret.x, ret.y, Param);
    return ret;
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

float3 unlitOutdoor(float3 c)
{
    return c / max(ambient_outdoorTint.xyz, 0.0199999995529651641845703125f.xxx);
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _208;
    if (terrain)
    {
        _208 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _208 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _208;
    float _232;
    if (terrain)
    {
        _232 = key;
    }
    else
    {
        _232 = key - (0.800000011920928955078125f * h);
    }
    float s = _232;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _439;
    if ((orient & 1) == 0)
    {
        _439 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _439 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _439;
    int margin = int(ambient_frame.w + 0.5f);
    int _461;
    if (hTiles > 0)
    {
        _461 = hTiles + (2 * margin);
    }
    else
    {
        _461 = size.x;
    }
    return _461;
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _480 = (row < 0) || (row >= stories);
    bool _487;
    if (!_480)
    {
        _487 = at.x < 0;
    }
    else
    {
        _487 = _480;
    }
    bool _494;
    if (!_487)
    {
        _494 = at.y < 0;
    }
    else
    {
        _494 = _487;
    }
    bool _503;
    if (!_494)
    {
        _503 = at.x >= size.x;
    }
    else
    {
        _503 = _494;
    }
    bool _511;
    if (!_503)
    {
        _511 = at.y >= bandH;
    }
    else
    {
        _511 = _503;
    }
    if (_511)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _522 = band < 0;
    bool _533;
    if (!_522)
    {
        _533 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _533 = _522;
    }
    if (_533)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

float indoors(float3 lot)
{
    uint _592_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _592_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _645;
    float _658;
    float2 _772;
    float2 _780;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _645 = f.x;
        }
        else
        {
            _645 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _658 = f.y;
        }
        else
        {
            _658 = 1.0f - f.y;
        }
        float weight = _645 * _658;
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
            _772 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _780 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _790 = (part == 3).xx;
                _780 = float2(_790.x ? (-1.0f).xx.x : 1.0f.xx.x, _790.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _772 = _780;
        }
        float2 toward = _772;
        sum += (weight * smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((lot.xy + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward)));
    }
    return sum;
}

float architecturalExposure(float3 _point)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _927;
    if (orientation == 1)
    {
        _927 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _941;
        if (orientation == 2)
        {
            _941 = size - _point.xy;
        }
        else
        {
            float2 _951;
            if (orientation == 3)
            {
                _951 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _951 = _point.xy;
            }
            _941 = _951;
        }
        _927 = _941;
    }
    float2 source_1 = _927;
    bool _971 = any(bool2(source_1.x < 0.0f.xx.x, source_1.y < 0.0f.xx.y));
    bool _979;
    if (!_971)
    {
        _979 = any(bool2(source_1.x >= size.x, source_1.y >= size.y));
    }
    else
    {
        _979 = _971;
    }
    if (_979)
    {
        return 1.0f;
    }
    uint _987_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _987_dummy_parameter));
    bool _994 = mapSize.y >= (mapSize.x * 2);
    bool _1000;
    if (_994)
    {
        _1000 = mapSize.x > 1;
    }
    else
    {
        _1000 = _994;
    }
    bool hasBand1 = _1000;
    int2 _1003;
    if (hasBand1)
    {
        _1003 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1003 = mapSize;
    }
    int2 baseSize = _1003;
    float2 texelsPerTile = float2(baseSize) / max(size, 1.0f.xx);
    int2 at = int2(floor(source_1 * texelsPerTile));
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

float surfaceSkyExposure(float3 _point)
{
    float3 param = _point;
    float exp0 = architecturalExposure(param);
    if (exp0 > 0.5f)
    {
        return 1.0f;
    }
    uint _1525_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1525_dummy_parameter));
    if (mSize.x <= 1)
    {
        return exp0;
    }
    int2 param_1 = mSize;
    int bandH = indoorBandH(param_1);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    int2 iAt = int2(floor(_point.xy + ambient_frame.w.xx));
    int2 param_2 = iAt;
    int param_3 = 1;
    int param_4 = 0;
    int2 param_5 = mSize;
    int param_6 = bandH;
    int param_7 = stories;
    int baseCode = maskCatFast(param_2, param_3, param_4, param_5, param_6, param_7);
    if (baseCode == 0)
    {
        return exp0;
    }
    float ground = ambient_contact.w + (float(baseCode - 1) / 8.0f);
    int row = clamp(int(floor(((_point.z - ground) + 0.099899999797344207763671875f) / 2.9500000476837158203125f)), 0, stories - 1);
    int2 param_8 = iAt;
    int param_9 = 0;
    int param_10 = row;
    int2 param_11 = mSize;
    int param_12 = bandH;
    int param_13 = stories;
    if (maskCatFast(param_8, param_9, param_10, param_11, param_12, param_13) < 2)
    {
        return exp0;
    }
    int2 param_14 = iAt;
    int param_15 = 2;
    int param_16 = row;
    int2 param_17 = mSize;
    int param_18 = bandH;
    int param_19 = stories;
    int part = maskCatFast(param_14, param_15, param_16, param_17, param_18, param_19) & 7;
    if (part == 0)
    {
        return exp0;
    }
    float2 _1632;
    if (part == 1)
    {
        _1632 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _1638;
        if (part == 2)
        {
            _1638 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _1644 = (part == 3).xx;
            _1638 = float2(_1644.x ? (-1.0f).xx.x : 1.0f.xx.x, _1644.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _1632 = _1638;
    }
    float2 toward = _1632;
    float d = dot(((_point.xy + ambient_frame.w.xx) - float2(iAt)) - 0.5f.xx, toward);
    if (d >= 0.0599999986588954925537109375f)
    {
        return 0.0f;
    }
    float2 outStep = (-normalize(toward)) * 0.7799999713897705078125f;
    float3 param_20 = float3(_point.xy + outStep, _point.z);
    float nbrExp = architecturalExposure(param_20);
    return nbrExp * (1.0f - smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, d));
}

float2 lotSource(float2 camera)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _874;
    if (orientation == 1)
    {
        _874 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _888;
        if (orientation == 2)
        {
            _888 = size - camera;
        }
        else
        {
            float2 _897;
            if (orientation == 3)
            {
                _897 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _897 = camera;
            }
            _888 = _897;
        }
        _874 = _888;
    }
    return _874;
}

float pondWaterOf(float3 c)
{
    return (smoothstep(1.17999994754791259765625f, 1.64999997615814208984375f, c.z / max(c.x, 0.0007999999797903001308441162109375f)) * smoothstep(0.920000016689300537109375f, 1.2200000286102294921875f, c.z / max(c.y, 0.0007999999797903001308441162109375f))) * smoothstep(0.0030000000260770320892333984375f, 0.00999999977648258209228515625f, c.z);
}

float sampleAutumnSurMask(float2 srcPt, int bitMask)
{
    uint _2182_dummy_parameter;
    int2 sSize = int2(spvTextureSize(surMask, uint(0), _2182_dummy_parameter));
    float surMargin = ambient_seasonExtra2.w;
    if ((sSize.x <= 4) || (surMargin <= 0.5f))
    {
        return 0.0f;
    }
    float2 cell = (srcPt + surMargin.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.4000000059604644775390625f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _2259;
    float _2272;
    for (int i = 0; i < 4; i++)
    {
        int2 at = clamp(base + int2(i & 1, i >> 1), int2(0, 0), sSize - int2(1, 1));
        int code = int((surMask.Load(int3(at, 0)).x * 255.0f) + 0.5f);
        if ((code & bitMask) != 0)
        {
            if ((i & 1) == 1)
            {
                _2259 = f.x;
            }
            else
            {
                _2259 = 1.0f - f.x;
            }
            if ((i >> 1) == 1)
            {
                _2272 = f.y;
            }
            else
            {
                _2272 = 1.0f - f.y;
            }
            sum += (_2259 * _2272);
        }
    }
    return sum;
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _560_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _560_dummy_parameter));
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

float pavedAt(inout float2 q)
{
    float2 param = q;
    float2 sourcePoint = lotSource(param);
    bool _2297 = any(bool2(sourcePoint.x < 1.0f.xx.x, sourcePoint.y < 1.0f.xx.y));
    bool _2309;
    if (!_2297)
    {
        float2 _2306 = ambient_drift.zw - 1.0f.xx;
        _2309 = any(bool2(sourcePoint.x > _2306.x, sourcePoint.y > _2306.y));
    }
    else
    {
        _2309 = _2297;
    }
    bool scenery = _2309;
    float2 param_1 = sourcePoint;
    int param_2 = 80;
    float surPaved = sampleAutumnSurMask(param_1, param_2);
    bool _2324;
    if (scenery)
    {
        uint _2321_dummy_parameter;
        _2324 = int2(spvTextureSize(surMask, uint(0), _2321_dummy_parameter)).x > 4;
    }
    else
    {
        _2324 = scenery;
    }
    bool _2330;
    if (_2324)
    {
        _2330 = ambient_seasonExtra2.w > 0.5f;
    }
    else
    {
        _2330 = _2324;
    }
    if (_2330)
    {
        return surPaved;
    }
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    if ((orientation == 1) || (orientation == 3))
    {
        size = size.yx;
    }
    float2 edge = clamp(q, 1.5f.xx, size - 1.5f.xx);
    int2 inward = int2(sign(edge - q));
    float2 beyond = abs(edge - q);
    int reach = min(12, int(ceil(max(beyond.x, beyond.y) - 0.5f)));
    q = edge;
    float2 cell = (q + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.4000000059604644775390625f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _2493;
    float _2506;
    float2 _2527;
    float2 _2533;
    for (int i = 0; i < 4; i++)
    {
        int2 at = base + int2(i & 1, i >> 1);
        int2 param_3 = at;
        int param_4 = 0;
        int param_5 = 0;
        if (maskCatAt(param_3, param_4, param_5) >= 2)
        {
            continue;
        }
        int2 param_6 = at;
        int param_7 = 2;
        int param_8 = 0;
        int f4 = maskCatAt(param_6, param_7, param_8);
        bool _2441 = (f4 & 16) == 0;
        bool _2449;
        if (!_2441)
        {
            _2449 = (f4 & 160) != 0;
        }
        else
        {
            _2449 = _2441;
        }
        if (_2449)
        {
            continue;
        }
        if (scenery)
        {
            bool street = true;
            for (int k = 0; (k < reach) && street; k++)
            {
                int2 param_9 = at + (inward * k.xx);
                int param_10 = 2;
                int param_11 = 0;
                street = (maskCatAt(param_9, param_10, param_11) & 64) != 0;
            }
            if (!street)
            {
                continue;
            }
        }
        if ((i & 1) == 1)
        {
            _2493 = f.x;
        }
        else
        {
            _2493 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _2506 = f.y;
        }
        else
        {
            _2506 = 1.0f - f.y;
        }
        float weight = _2493 * _2506;
        int part = f4 & 7;
        if (part != 0)
        {
            if (part == 1)
            {
                _2527 = float2(1.0f, -1.0f);
            }
            else
            {
                if (part == 2)
                {
                    _2533 = float2(-1.0f, 1.0f);
                }
                else
                {
                    bool2 _2539 = (part == 3).xx;
                    _2533 = float2(_2539.x ? (-1.0f).xx.x : 1.0f.xx.x, _2539.y ? (-1.0f).xx.y : 1.0f.xx.y);
                }
                _2527 = _2533;
            }
            float2 toward = _2527;
            weight *= smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((q + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward));
        }
        sum += weight;
    }
    return sum;
}

float cementAt(float2 q)
{
    float2 param = q;
    float2 sourcePoint = lotSource(param);
    bool _2572 = any(bool2(sourcePoint.x < 1.0f.xx.x, sourcePoint.y < 1.0f.xx.y));
    bool _2584;
    if (!_2572)
    {
        float2 _2581 = ambient_drift.zw - 1.0f.xx;
        _2584 = any(bool2(sourcePoint.x > _2581.x, sourcePoint.y > _2581.y));
    }
    else
    {
        _2584 = _2572;
    }
    if (_2584)
    {
        float2 param_1 = sourcePoint;
        int param_2 = 128;
        return sampleAutumnSurMask(param_1, param_2);
    }
    float2 cell = (q + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.4000000059604644775390625f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _2666;
    float _2679;
    for (int i = 0; i < 4; i++)
    {
        int2 at = base + int2(i & 1, i >> 1);
        int2 param_3 = at;
        int param_4 = 1;
        int param_5 = 0;
        bool _2639 = maskCatAt(param_3, param_4, param_5) == 0;
        bool _2649;
        if (!_2639)
        {
            int2 param_6 = at;
            int param_7 = 0;
            int param_8 = 0;
            _2649 = maskCatAt(param_6, param_7, param_8) >= 2;
        }
        else
        {
            _2649 = _2639;
        }
        if (_2649)
        {
            continue;
        }
        int2 param_9 = at;
        int param_10 = 2;
        int param_11 = 0;
        if ((maskCatAt(param_9, param_10, param_11) & 128) == 0)
        {
            continue;
        }
        if ((i & 1) == 1)
        {
            _2666 = f.x;
        }
        else
        {
            _2666 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _2679 = f.y;
        }
        else
        {
            _2679 = 1.0f - f.y;
        }
        sum += (_2666 * _2679);
    }
    return sum;
}

float waterAt(float2 q)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    if ((orientation == 1) || (orientation == 3))
    {
        size = size.yx;
    }
    float2 edge = clamp(q, 1.5f.xx, size - 1.5f.xx);
    float2 cell = (edge + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = frac(cell);
    float sum = 0.0f;
    float _2785;
    float _2798;
    for (int i = 0; i < 4; i++)
    {
        int2 at = base + int2(i & 1, i >> 1);
        int2 param = at;
        int param_1 = 1;
        int param_2 = 0;
        bool _2757 = maskCatAt(param, param_1, param_2) == 0;
        bool _2767;
        if (!_2757)
        {
            int2 param_3 = at;
            int param_4 = 0;
            int param_5 = 0;
            _2767 = maskCatAt(param_3, param_4, param_5) >= 2;
        }
        else
        {
            _2767 = _2757;
        }
        if (_2767)
        {
            continue;
        }
        int2 param_6 = at;
        int param_7 = 2;
        int param_8 = 0;
        if ((maskCatAt(param_6, param_7, param_8) & 32) == 0)
        {
            continue;
        }
        if ((i & 1) == 1)
        {
            _2785 = f.x;
        }
        else
        {
            _2785 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _2798 = f.y;
        }
        else
        {
            _2798 = 1.0f - f.y;
        }
        sum += (_2785 * _2798);
    }
    return sum;
}

float3 srgbToLinear(float3 c)
{
    return lerp(c / 12.9200000762939453125f.xxx, pow((c + 0.054999999701976776123046875f.xxx) / 1.05499994754791259765625f.xxx, 2.400000095367431640625f.xxx), step(0.040449999272823333740234375f.xxx, c));
}

float hash12(float2 q)
{
    float3 r = frac(q.xyx * 0.103100001811981201171875f);
    r += dot(r, r.yzx + 33.3300018310546875f.xxx).xxx;
    return frac((r.x + r.y) * r.z);
}

float valueNoise(float2 q)
{
    float2 i = floor(q);
    float2 f = frac(q);
    f = (f * f) * (3.0f.xx - (f * 2.0f));
    float2 param = i;
    float2 param_1 = i + float2(1.0f, 0.0f);
    float2 param_2 = i + float2(0.0f, 1.0f);
    float2 param_3 = i + 1.0f.xx;
    return lerp(lerp(hash12(param), hash12(param_1), f.x), lerp(hash12(param_2), hash12(param_3), f.x), f.y);
}

float dirtField(float2 l)
{
    float2 param = (l * 0.550000011920928955078125f) + 4.30000019073486328125f.xx;
    float2 param_1 = (l * 0.550000011920928955078125f) + 19.700000762939453125f.xx;
    float2 w = float2(valueNoise(param), valueNoise(param_1)) - 0.5f.xx;
    float2 param_2 = ((l + (w * 1.39999997615814208984375f)) * 0.300000011920928955078125f) + 2.099999904632568359375f.xx;
    float2 param_3 = (l * 0.949999988079071044921875f) + 13.69999980926513671875f.xx;
    float2 param_4 = (l * 2.7999999523162841796875f) + 27.299999237060546875f.xx;
    return ((valueNoise(param_2) * 0.550000011920928955078125f) + (valueNoise(param_3) * 0.300000011920928955078125f)) + (valueNoise(param_4) * 0.1500000059604644775390625f);
}

float3 recolor(float3 like, float3 hue)
{
    return hue * (dot(like, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / max(dot(hue, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)), 0.001000000047497451305389404296875f));
}

float4 sampleFloraTex(Texture2D<float4> tex, SamplerState _tex_sampler, float2 lotPt, float texels, float2 margin, inout float speciesLumRef)
{
    uint _1774_dummy_parameter;
    int2 size = int2(spvTextureSize(tex, uint(0), _1774_dummy_parameter));
    if (size.x < 4)
    {
        speciesLumRef = 0.0f;
        return 0.0f.xxxx;
    }
    float2 texel = ((lotPt + margin) * texels) - 0.5f.xx;
    bool _1793 = texel.x < (-0.5f);
    bool _1800;
    if (!_1793)
    {
        _1800 = texel.y < (-0.5f);
    }
    else
    {
        _1800 = _1793;
    }
    bool _1811;
    if (!_1800)
    {
        _1811 = texel.x > (float(size.x) - 0.5f);
    }
    else
    {
        _1811 = _1800;
    }
    bool _1822;
    if (!_1811)
    {
        _1822 = texel.y > (float(size.y) - 0.5f);
    }
    else
    {
        _1822 = _1811;
    }
    if (_1822)
    {
        speciesLumRef = 0.0f;
        return 0.0f.xxxx;
    }
    int2 base = int2(floor(texel));
    float2 f = texel - float2(base);
    float keepGreen = 0.0f;
    float drop = 0.0f;
    float hueSum = 0.0f;
    float lumSum = 0.0f;
    float hueW = 0.0f;
    float _1864;
    float _1877;
    for (int i = 0; i < 4; i++)
    {
        int2 c = clamp(base + int2(i & 1, i >> 1), int2(0, 0), size - int2(1, 1));
        if ((i & 1) == 1)
        {
            _1864 = f.x;
        }
        else
        {
            _1864 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1877 = f.y;
        }
        else
        {
            _1877 = 1.0f - f.y;
        }
        float w = _1864 * _1877;
        float4 tap = tex.Load(int3(c, 0));
        keepGreen += (tap.x * w);
        drop += (tap.y * w);
        if (tap.z > 0.039999999105930328369140625f)
        {
            hueSum += (tap.z * w);
            lumSum += (tap.w * w);
            hueW += w;
        }
    }
    float _1933;
    if (hueW > 9.9999997473787516355514526367188e-05f)
    {
        _1933 = hueSum / hueW;
    }
    else
    {
        _1933 = 0.0f;
    }
    float hue = _1933;
    float _1943;
    if (hueW > 9.9999997473787516355514526367188e-05f)
    {
        _1943 = lerp(0.0199999995529651641845703125f, 0.14000000059604644775390625f, clamp(((lumSum / hueW) - 0.37999999523162841796875f) / 0.23999999463558197021484375f, 0.0f, 1.0f));
    }
    else
    {
        _1943 = 0.0f;
    }
    speciesLumRef = _1943;
    return float4(keepGreen, drop, hue, hueW);
}

float4 floraAt(float2 at, out float speciesLumRef)
{
    float2 param = at;
    float2 lotPt = lotSource(param);
    float2 lotSize = ambient_drift.zw;
    float2 outsideDist = max(max(-lotPt, lotPt - lotSize), 0.0f.xx);
    float outDist = max(outsideDist.x, outsideDist.y);
    uint _1991_dummy_parameter;
    int2 inSize = int2(spvTextureSize(trailMap, uint(0), _1991_dummy_parameter));
    bool _1995 = inSize.x > 4;
    bool _2006;
    if (_1995)
    {
        _2006 = abs(trailMap.Load(int3(int2(0, 0), 0)).w - 0.5f) < 0.180000007152557373046875f;
    }
    else
    {
        _2006 = _1995;
    }
    bool hasIn = _2006;
    bool _2011 = ambient_prevView.w > 0.5f;
    bool _2017;
    if (_2011)
    {
        _2017 = ambient_prevView.x > 0.0f;
    }
    else
    {
        _2017 = _2011;
    }
    bool _2026;
    if (_2017)
    {
        uint _2023_dummy_parameter;
        _2026 = int2(spvTextureSize(outFloraMap, uint(0), _2023_dummy_parameter)).x > 4;
    }
    else
    {
        _2026 = _2017;
    }
    bool hasOut = _2026;
    bool _2035;
    if (hasIn)
    {
        _2035 = (!hasOut) || (outDist <= 0.550000011920928955078125f);
    }
    else
    {
        _2035 = hasIn;
    }
    if (_2035)
    {
        float2 param_1 = lotPt;
        float param_2 = 32.0f;
        float2 param_3 = 1.0f.xx;
        float param_4;
        float4 _2043 = sampleFloraTex(trailMap, _trailMap_sampler, param_1, param_2, param_3, param_4);
        speciesLumRef = param_4;
        return _2043;
    }
    bool _2054;
    if (hasOut)
    {
        _2054 = (!hasIn) || (outDist >= 0.920000016689300537109375f);
    }
    else
    {
        _2054 = hasOut;
    }
    if (_2054)
    {
        float2 param_5 = lotPt;
        float param_6 = ambient_prevView.x;
        float2 param_7 = ambient_prevView.yz;
        float param_8;
        float4 _2067 = sampleFloraTex(outFloraMap, _outFloraMap_sampler, param_5, param_6, param_7, param_8);
        speciesLumRef = param_8;
        return _2067;
    }
    if ((!hasIn) && (!hasOut))
    {
        speciesLumRef = 0.0f;
        return 0.0f.xxxx;
    }
    float t = smoothstep(0.550000011920928955078125f, 0.920000016689300537109375f, outDist);
    float lumIn = 0.0f;
    float lumOut = 0.0f;
    float2 param_9 = lotPt;
    float param_10 = 32.0f;
    float2 param_11 = 1.0f.xx;
    float param_12;
    float4 _2089 = sampleFloraTex(trailMap, _trailMap_sampler, param_9, param_10, param_11, param_12);
    lumIn = param_12;
    float4 fIn = _2089;
    float2 param_13 = lotPt;
    float param_14 = ambient_prevView.x;
    float2 param_15 = ambient_prevView.yz;
    float param_16;
    float4 _2102 = sampleFloraTex(outFloraMap, _outFloraMap_sampler, param_13, param_14, param_15, param_16);
    lumOut = param_16;
    float4 fOut = _2102;
    float _2109;
    if ((lumIn > 0.0f) && (lumOut > 0.0f))
    {
        _2109 = lerp(lumIn, lumOut, t);
    }
    else
    {
        _2109 = (lumOut > 0.0f) ? lumOut : lumIn;
    }
    speciesLumRef = _2109;
    bool _2126 = fIn.w > 9.9999997473787516355514526367188e-05f;
    bool _2132;
    if (_2126)
    {
        _2132 = fOut.w > 9.9999997473787516355514526367188e-05f;
    }
    else
    {
        _2132 = _2126;
    }
    float _2133;
    if (_2132)
    {
        _2133 = lerp(fIn.z, fOut.z, t);
    }
    else
    {
        float _2146;
        if (fOut.w > 9.9999997473787516355514526367188e-05f)
        {
            _2146 = fOut.z;
        }
        else
        {
            _2146 = fIn.z;
        }
        _2133 = _2146;
    }
    float hue = _2133;
    return float4(lerp(fIn.x, fOut.x, t), lerp(fIn.y, fOut.y, t), hue, lerp(fIn.w, fOut.w, t));
}

float peakRiseAt(float2 q, float base)
{
    uint _2819_dummy_parameter;
    int2 size = int2(spvTextureSize(heightMap, uint(0), _2819_dummy_parameter));
    float2 t = ((q + ambient_frame.w.xx) * ambient_frame.z) - 0.5f.xx;
    int2 b = int2(floor(t));
    float peak = 0.0f;
    for (int i = 0; i < 4; i++)
    {
        int2 c = clamp(b + int2(i & 1, i >> 1), int2(0, 0), size - int2(1, 1));
        peak = max(peak, ((0.5f - heightMap.Load(int3(c, 0)).x) * 128.0f) - base);
    }
    return peak;
}

float topAt(float2 at)
{
    uint _1751_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _1751_dummy_parameter)));
    return (0.5f - heightMap.Sample(_heightMap_sampler, ((at + ambient_frame.w.xx) * ambient_frame.z) / gridSize).x) * 128.0f;
}

float treeCrownAt(float2 q, float baseZ)
{
    float2 param = q;
    float param_1 = baseZ;
    float peak = peakRiseAt(param, param_1);
    if (peak <= 2.0499999523162841796875f)
    {
        return 0.0f;
    }
    float2 param_2 = q + float2(0.3499999940395355224609375f, 0.0f);
    float param_3 = baseZ;
    float2 param_4 = q - float2(0.3499999940395355224609375f, 0.0f);
    float param_5 = baseZ;
    float2 param_6 = q + float2(0.0f, 0.3499999940395355224609375f);
    float param_7 = baseZ;
    float2 param_8 = q - float2(0.0f, 0.3499999940395355224609375f);
    float param_9 = baseZ;
    float crownSpan = ((step(1.64999997615814208984375f, peakRiseAt(param_2, param_3)) + step(1.64999997615814208984375f, peakRiseAt(param_4, param_5))) + step(1.64999997615814208984375f, peakRiseAt(param_6, param_7))) + step(1.64999997615814208984375f, peakRiseAt(param_8, param_9));
    if (crownSpan < 2.0f)
    {
        return 0.0f;
    }
    float3 p = float3(q, baseZ + 0.100000001490116119384765625f);
    float3 param_10 = p;
    bool _2935 = indoors(param_10) > 0.0500000007450580596923828125f;
    bool _2943;
    if (!_2935)
    {
        float3 param_11 = p;
        _2943 = architecturalExposure(param_11) < 0.949999988079071044921875f;
    }
    else
    {
        _2943 = _2935;
    }
    if (_2943)
    {
        return 0.0f;
    }
    for (int i = 0; i < 8; i++)
    {
        float2 dir = _2966[i];
        bool connectedHigh = true;
        for (int k = 1; k <= 3; k++)
        {
            float2 nxy = q + (dir * (0.85000002384185791015625f * float(k)));
            float3 np = float3(nxy, baseZ + 0.100000001490116119384765625f);
            bool _2998 = k == 1;
            bool _3013;
            if (_2998)
            {
                float3 param_12 = np;
                bool _3004 = indoors(param_12) > 0.0500000007450580596923828125f;
                bool _3012;
                if (!_3004)
                {
                    float3 param_13 = np;
                    _3012 = architecturalExposure(param_13) < 0.949999988079071044921875f;
                }
                else
                {
                    _3012 = _3004;
                }
                _3013 = _3012;
            }
            else
            {
                _3013 = _2998;
            }
            if (_3013)
            {
                return 0.0f;
            }
            float2 param_14 = nxy;
            if ((topAt(param_14) - baseZ) <= 1.35000002384185791015625f)
            {
                connectedHigh = false;
                break;
            }
            bool _3043;
            if (connectedHigh)
            {
                float3 param_15 = np;
                bool _3034 = indoors(param_15) > 0.0500000007450580596923828125f;
                bool _3042;
                if (!_3034)
                {
                    float3 param_16 = np;
                    _3042 = architecturalExposure(param_16) < 0.949999988079071044921875f;
                }
                else
                {
                    _3042 = _3034;
                }
                _3043 = _3042;
            }
            else
            {
                _3043 = connectedHigh;
            }
            if (_3043)
            {
                return 0.0f;
            }
        }
    }
    return smoothstep(2.0499999523162841796875f, 2.650000095367431640625f, peak);
}

float4 fallenLeafLayer(float2 lot, float freq, float angleRad, float seed, float density, float minSize, float maxSize, float lotPixelScale)
{
    if (density <= 0.004999999888241291046142578125f)
    {
        return 0.0f.xxxx;
    }
    float ca = cos(angleRad);
    float sa = sin(angleRad);
    float2 g = mul(lot * freq, float2x2(float2(ca, sa), float2(-sa, ca)));
    float2 base = floor(g - 0.5f.xx);
    float bestOrder = -1.0f;
    float bestMask = 0.0f;
    float bestShade = 1.0f;
    float bestHue = 0.5f;
    float shadowAcc = 0.0f;
    for (int m = 0; m < 4; m++)
    {
        float2 cell = base + float2(float(m & 1), float(m >> 1));
        float2 param = cell + seed.xx;
        float h1 = hash12(param);
        if (h1 > density)
        {
            continue;
        }
        float2 param_1 = (cell + seed.xx) + float2(17.299999237060546875f, 9.1000003814697265625f);
        float h2 = hash12(param_1);
        float2 param_2 = (cell + seed.xx) + float2(43.700000762939453125f, 29.3999996185302734375f);
        float h3 = hash12(param_2);
        float2 param_3 = (cell + seed.xx) + float2(71.90000152587890625f, 53.200000762939453125f);
        float h4 = hash12(param_3);
        float2 center = (cell + 0.2199999988079071044921875f.xx) + (float2(frac(h1 * 13.69999980926513671875f), frac(h2 * 19.299999237060546875f)) * 0.560000002384185791015625f);
        float2 d = g - center;
        float size = lerp(minSize, maxSize, h3);
        if (dot(d, d) > ((size * size) * 1.440000057220458984375f))
        {
            continue;
        }
        float la = h4 * 6.283185482025146484375f;
        float lc = cos(la);
        float ls = sin(la);
        float2 local = float2((d.x * lc) + (d.y * ls), ((-d.x) * ls) + (d.y * lc)) / size.xx;
        float bend = (frac(h3 * 23.1000003814697265625f) - 0.5f) * 0.36000001430511474609375f;
        float ly = local.y + ((bend * local.x) * local.x);
        float ruffle = 1.0f + (0.0599999986588954925537109375f * sin((local.x * 7.0f) + (h4 * 6.283185482025146484375f)));
        float pinch = max(0.319999992847442626953125f, 1.0f - (0.4199999868869781494140625f * clamp(local.x * local.x, 0.0f, 1.0f))) * ruffle;
        float shape = length(float2(local.x / 0.85000002384185791015625f, ly / (0.4600000083446502685546875f * pinch)));
        float aa = clamp(((lotPixelScale * freq) * 0.85000002384185791015625f) / max(size, 0.119999997317790985107421875f), 0.100000001490116119384765625f, 0.4799999892711639404296875f);
        float alpha = 1.0f - smoothstep(1.0f - aa, 1.0f + aa, shape);
        float2 sOff = mul(0.100000001490116119384765625f.xx * size, float2x2(float2(ca, sa), float2(-sa, ca)));
        float2 sd = d - sOff;
        float2 sLocal = float2((sd.x * lc) + (sd.y * ls), ((-sd.x) * ls) + (sd.y * lc)) / (size * 1.12000000476837158203125f).xx;
        float sly = sLocal.y + ((bend * sLocal.x) * sLocal.x);
        float sPinch = max(0.319999992847442626953125f, 1.0f - (0.4199999868869781494140625f * clamp(sLocal.x * sLocal.x, 0.0f, 1.0f)));
        float sShape = length(float2(sLocal.x / 0.85000002384185791015625f, sly / (0.4799999892711639404296875f * sPinch)));
        float sAlpha = (1.0f - smoothstep(0.64999997615814208984375f, 1.25f, sShape)) * 0.64999997615814208984375f;
        shadowAcc = max(shadowAcc, sAlpha);
        if (alpha > 0.00999999977648258209228515625f)
        {
            float order = h2 + (0.00999999977648258209228515625f * float(m));
            if (order > bestOrder)
            {
                bestOrder = order;
                bestMask = alpha;
                bestShade = 0.86000001430511474609375f + ((0.2800000011920928955078125f * frac((h1 * 31.700000762939453125f) + (h3 * 7.30000019073486328125f))) * smoothstep(-0.89999997615814208984375f, 0.699999988079071044921875f, -local.y));
                bestHue = frac((h4 * 17.299999237060546875f) + (h2 * 5.900000095367431640625f));
            }
        }
    }
    return float4(bestMask, shadowAcc, bestShade, bestHue);
}

float3 fallenLeafColorSrgb(float hueSeed, float speciesHue)
{
    float s = clamp(hueSeed, 0.0f, 1.0f);
    float h = clamp(speciesHue, 0.0f, 1.0f);
    float3 _3264;
    if (s < 0.3400000035762786865234375f)
    {
        _3264 = lerp(float3(0.944999992847442626953125f, 0.86699998378753662109375f, 0.25499999523162841796875f), float3(0.8980000019073486328125f, 0.709999978542327880859375f, 0.17299999296665191650390625f), (s / 0.3400000035762786865234375f).xxx);
    }
    else
    {
        float3 _3282;
        if (s < 0.7200000286102294921875f)
        {
            _3282 = lerp(float3(0.8980000019073486328125f, 0.709999978542327880859375f, 0.17299999296665191650390625f), float3(0.834999978542327880859375f, 0.564999997615814208984375f, 0.16500000655651092529296875f), ((s - 0.3400000035762786865234375f) / 0.37999999523162841796875f).xxx);
        }
        else
        {
            _3282 = lerp(float3(0.834999978542327880859375f, 0.564999997615814208984375f, 0.16500000655651092529296875f), float3(0.68599998950958251953125f, 0.4550000131130218505859375f, 0.1410000026226043701171875f), ((s - 0.7200000286102294921875f) / 0.2800000011920928955078125f).xxx);
        }
        _3264 = _3282;
    }
    float3 goldLeaf = _3264;
    float3 _3309;
    if (s < 0.2800000011920928955078125f)
    {
        _3309 = lerp(float3(0.953000009059906005859375f, 0.834999978542327880859375f, 0.23499999940395355224609375f), float3(0.944999992847442626953125f, 0.587999999523162841796875f, 0.14499999582767486572265625f), (s / 0.2800000011920928955078125f).xxx);
    }
    else
    {
        float3 _3325;
        if (s < 0.63999998569488525390625f)
        {
            _3325 = lerp(float3(0.944999992847442626953125f, 0.587999999523162841796875f, 0.14499999582767486572265625f), float3(0.893999993801116943359375f, 0.3449999988079071044921875f, 0.097999997437000274658203125f), ((s - 0.2800000011920928955078125f) / 0.36000001430511474609375f).xxx);
        }
        else
        {
            _3325 = lerp(float3(0.893999993801116943359375f, 0.3449999988079071044921875f, 0.097999997437000274658203125f), float3(0.681999981403350830078125f, 0.23499999940395355224609375f, 0.08200000226497650146484375f), ((s - 0.63999998569488525390625f) / 0.36000001430511474609375f).xxx);
        }
        _3309 = _3325;
    }
    float3 spellboundLeaf = _3309;
    float3 _3349;
    if (s < 0.319999992847442626953125f)
    {
        _3349 = lerp(float3(0.94900000095367431640625f, 0.6549999713897705078125f, 0.18400000035762786865234375f), float3(0.88999998569488525390625f, 0.3490000069141387939453125f, 0.105999998748302459716796875f), (s / 0.319999992847442626953125f).xxx);
    }
    else
    {
        float3 _3365;
        if (s < 0.699999988079071044921875f)
        {
            _3365 = lerp(float3(0.88999998569488525390625f, 0.3490000069141387939453125f, 0.105999998748302459716796875f), float3(0.757000029087066650390625f, 0.208000004291534423828125f, 0.078000001609325408935546875f), ((s - 0.319999992847442626953125f) / 0.37999999523162841796875f).xxx);
        }
        else
        {
            _3365 = lerp(float3(0.757000029087066650390625f, 0.208000004291534423828125f, 0.078000001609325408935546875f), float3(0.545000016689300537109375f, 0.14900000393390655517578125f, 0.0670000016689300537109375f), ((s - 0.699999988079071044921875f) / 0.300000011920928955078125f).xxx);
        }
        _3349 = _3365;
    }
    float3 scarletLeaf = _3349;
    float3 _3391;
    if (s < 0.3400000035762786865234375f)
    {
        _3391 = lerp(float3(0.819999992847442626953125f, 0.4510000050067901611328125f, 0.45899999141693115234375f), float3(0.681999981403350830078125f, 0.31400001049041748046875f, 0.324999988079071044921875f), (s / 0.3400000035762786865234375f).xxx);
    }
    else
    {
        float3 _3405;
        if (s < 0.699999988079071044921875f)
        {
            _3405 = lerp(float3(0.681999981403350830078125f, 0.31400001049041748046875f, 0.324999988079071044921875f), float3(0.5490000247955322265625f, 0.2199999988079071044921875f, 0.231000006198883056640625f), ((s - 0.3400000035762786865234375f) / 0.36000001430511474609375f).xxx);
        }
        else
        {
            _3405 = lerp(float3(0.5490000247955322265625f, 0.2199999988079071044921875f, 0.231000006198883056640625f), float3(0.3959999978542327880859375f, 0.14499999582767486572265625f, 0.157000005245208740234375f), ((s - 0.699999988079071044921875f) / 0.300000011920928955078125f).xxx);
        }
        _3391 = _3405;
    }
    float3 burgundyLeaf = _3391;
    if (h < 0.300000011920928955078125f)
    {
        return lerp(goldLeaf, spellboundLeaf, (h / 0.300000011920928955078125f).xxx);
    }
    if (h < 0.62000000476837158203125f)
    {
        return lerp(spellboundLeaf, scarletLeaf, ((h - 0.300000011920928955078125f) / 0.319999992847442626953125f).xxx);
    }
    if (h < 0.800000011920928955078125f)
    {
        return lerp(scarletLeaf, burgundyLeaf, ((h - 0.62000000476837158203125f) / 0.180000007152557373046875f).xxx);
    }
    return burgundyLeaf;
}

float3 applyAutumnGround(float3 col, float3 hereG, float2 gLot, float gPixelScale, float amount, float gOutdoor, float gSkyExposed, bool mapped, bool hasLiveFloraMap, bool leavesOnlyOnTurf)
{
    float gLum = dot(col, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f));
    float3 param = col;
    float pondWater = pondWaterOf(param);
    float gGreen = smoothstep(0.0599999986588954925537109375f, 0.2199999988079071044921875f, (col.y - max(col.x, col.z)) / max(col.y, 0.039999999105930328369140625f)) * (1.0f - pondWater);
    float3 outCol = col;
    float _4331;
    if (mapped)
    {
        float2 param_1 = hereG.xy;
        float _4337 = pavedAt(param_1);
        _4331 = _4337;
    }
    else
    {
        _4331 = 0.0f;
    }
    float autPaved = _4331;
    float _4342;
    if (mapped)
    {
        float2 param_2 = hereG.xy;
        _4342 = cementAt(param_2);
    }
    else
    {
        _4342 = 0.0f;
    }
    float autCement = _4342;
    float _4353;
    if (mapped)
    {
        float2 param_3 = hereG.xy;
        _4353 = waterAt(param_3);
    }
    else
    {
        _4353 = 0.0f;
    }
    float autWaterTile = _4353;
    float onTurf = (gGreen * (1.0f - (0.949999988079071044921875f * autPaved))) * (1.0f - autCement);
    if (onTurf > 0.00999999977648258209228515625f)
    {
        float bladeShade = smoothstep(0.02500000037252902984619140625f, 0.12999999523162841796875f, gLum);
        float3 param_4 = float3(0.40799999237060546875f, 0.23499999940395355224609375f, 0.125f);
        float3 param_5 = float3(0.564999997615814208984375f, 0.477999985218048095703125f, 0.2199999988079071044921875f);
        float3 mmGrass = lerp(srgbToLinear(param_4), srgbToLinear(param_5), bladeShade.xxx);
        float2 param_6 = gLot;
        float mulchPatch = smoothstep(0.519999980926513671875f, 0.839999973773956298828125f, dirtField(param_6)) * amount;
        float3 param_7 = float3(0.45899999141693115234375f, 0.2939999997615814208984375f, 0.157000005245208740234375f);
        float3 mmMulch = srgbToLinear(param_7) * clamp(gLum / 0.0949999988079071044921875f, 0.449999988079071044921875f, 1.25f);
        float3 param_8 = col;
        float3 param_9 = mmGrass;
        float3 autumnTurf = lerp(recolor(param_8, param_9), mmMulch, (mulchPatch * 0.4199999868869781494140625f).xxx);
        outCol = lerp(outCol, autumnTurf, (((onTurf * gOutdoor) * gSkyExposed) * clamp(0.7200000286102294921875f * amount, 0.0f, 0.7799999713897705078125f)).xxx);
    }
    if ((autWaterTile > 0.0199999995529651641845703125f) && (pondWater < 0.85000002384185791015625f))
    {
        float warmSand = ((smoothstep(0.00999999977648258209228515625f, 0.07999999821186065673828125f, col.x - col.y) * smoothstep(0.02999999932944774627685546875f, 0.119999997317790985107421875f, col.y - col.z)) * (1.0f - pondWater)) * smoothstep(0.0199999995529651641845703125f, 0.25f, autWaterTile);
        if (warmSand > 0.00999999977648258209228515625f)
        {
            float3 param_10 = float3(0.4799999892711639404296875f, 0.3499999940395355224609375f, 0.20000000298023223876953125f);
            float3 param_11 = col;
            float3 param_12 = srgbToLinear(param_10);
            float3 autBank = lerp(recolor(param_11, param_12), col * float3(0.87999999523162841796875f, 0.800000011920928955078125f, 0.680000007152557373046875f), 0.3499999940395355224609375f.xxx);
            outCol = lerp(outCol, autBank, (((warmSand * gOutdoor) * gSkyExposed) * clamp(0.75f * amount, 0.0f, 0.800000011920928955078125f)).xxx);
        }
    }
    if (pondWater > 0.0199999995529651641845703125f)
    {
        float3 autWater = lerp(col, col * float3(0.839999973773956298828125f, 0.87999999523162841796875f, 0.920000016689300537109375f), ((clamp(0.550000011920928955078125f * amount, 0.0f, 0.550000011920928955078125f) * gOutdoor) * gSkyExposed).xxx);
        outCol = lerp(outCol, autWater, pondWater.xxx);
    }
    float notWater = (1.0f - pondWater) * (1.0f - smoothstep(0.00999999977648258209228515625f, 0.0500000007450580596923828125f, col.z - max(col.x, col.y)));
    float leafGround = ((1.0f - (0.949999988079071044921875f * autPaved)) * (1.0f - (0.89999997615814208984375f * autCement))) * notWater;
    if (leavesOnlyOnTurf)
    {
        leafGround *= smoothstep(0.0199999995529651641845703125f, 0.14000000059604644775390625f, onTurf);
    }
    if (((mapped && (leafGround > 0.0500000007450580596923828125f)) && (gOutdoor > 0.00999999977648258209228515625f)) && (gSkyExposed > 0.00999999977648258209228515625f))
    {
        float innerCanopy = 0.0f;
        float outerCanopy = 0.0f;
        float treeHue = 0.3499999940395355224609375f;
        if (hasLiveFloraMap)
        {
            float unusedLumRef = 0.0f;
            float2 param_13 = hereG.xy;
            float param_14;
            float4 _4571 = floraAt(param_13, param_14);
            unusedLumRef = param_14;
            float4 flora = _4571;
            float2 param_15 = (gLot * 1.39999997615814208984375f) + 9.19999980926513671875f.xx;
            float2 param_16 = (gLot * 3.7999999523162841796875f) + 21.3999996185302734375f.xx;
            float edgeBreak = (((valueNoise(param_15) * 0.64999997615814208984375f) + (valueNoise(param_16) * 0.3499999940395355224609375f)) - 0.5f) * 0.37999999523162841796875f;
            float dropField = clamp(flora.y + (edgeBreak * smoothstep(0.0f, 0.449999988079071044921875f, flora.y)), 0.0f, 1.0f);
            innerCanopy = smoothstep(0.2599999904632568359375f, 0.800000011920928955078125f, dropField);
            outerCanopy = smoothstep(0.0199999995529651641845703125f, 0.540000021457672119140625f, dropField);
            float2 param_17 = (gLot * 0.23999999463558197021484375f) + 7.30000019073486328125f.xx;
            float defaultHue = 0.1599999964237213134765625f + (0.579999983310699462890625f * valueNoise(param_17));
            treeHue = lerp(defaultHue, flora.z, clamp(flora.w * 2.5f, 0.0f, 1.0f));
        }
        else
        {
            float2 param_18 = hereG.xy;
            float param_19 = hereG.z;
            float anyPeak = peakRiseAt(param_18, param_19);
            if (anyPeak <= 2.0499999523162841796875f)
            {
                for (int i = 0; i < 8; i++)
                {
                    float2 param_20 = hereG.xy + (_2966[i] * 1.2000000476837158203125f);
                    float param_21 = hereG.z;
                    anyPeak = max(anyPeak, peakRiseAt(param_20, param_21));
                    if (anyPeak > 2.0499999523162841796875f)
                    {
                        break;
                    }
                }
            }
            if (anyPeak > 2.0499999523162841796875f)
            {
                float2 param_22 = hereG.xy;
                float param_23 = hereG.z;
                innerCanopy = treeCrownAt(param_22, param_23);
                outerCanopy = innerCanopy * 0.7200000286102294921875f;
                for (int i_1 = 0; i_1 < 8; i_1++)
                {
                    float2 dir = _2966[i_1];
                    float2 param_24 = hereG.xy + (dir * 0.449999988079071044921875f);
                    float param_25 = hereG.z;
                    innerCanopy = max(innerCanopy, 0.939999997615814208984375f * treeCrownAt(param_24, param_25));
                    float2 param_26 = hereG.xy + (dir * 0.89999997615814208984375f);
                    float param_27 = hereG.z;
                    outerCanopy = max(outerCanopy, 0.560000002384185791015625f * treeCrownAt(param_26, param_27));
                }
                outerCanopy = max(outerCanopy, innerCanopy * 0.7200000286102294921875f);
                float2 param_28 = (gLot * 0.23999999463558197021484375f) + 7.30000019073486328125f.xx;
                treeHue = valueNoise(param_28);
            }
        }
        if (outerCanopy > 0.0199999995529651641845703125f)
        {
            float2 param_29 = (gLot * 2.2000000476837158203125f) + 3.7000000476837158203125f.xx;
            float2 param_30 = (gLot * 5.0f) + 11.30000019073486328125f.xx;
            float patchNoise = (valueNoise(param_29) * 0.64999997615814208984375f) + (valueNoise(param_30) * 0.3499999940395355224609375f);
            float baseLumScale = clamp(gLum / 0.100000001490116119384765625f, 0.550000011920928955078125f, 1.14999997615814208984375f) * 0.920000016689300537109375f;
            float leafWeight = (gOutdoor * gSkyExposed) * leafGround;
            float d0 = clamp(((innerCanopy * amount) * smoothstep(0.14000000059604644775390625f, 0.63999998569488525390625f, patchNoise + (0.4199999868869781494140625f * innerCanopy))) * 0.959999978542327880859375f, 0.0f, 0.959999978542327880859375f);
            float d1 = clamp(((max(innerCanopy * 0.87999999523162841796875f, outerCanopy * 0.62000000476837158203125f) * amount) * smoothstep(0.20000000298023223876953125f, 0.699999988079071044921875f, patchNoise + (0.319999992847442626953125f * outerCanopy))) * 0.86000001430511474609375f, 0.0f, 0.87999999523162841796875f);
            float d2 = clamp(((max(innerCanopy * 0.660000026226043701171875f, outerCanopy * 0.4199999868869781494140625f) * amount) * smoothstep(0.2599999904632568359375f, 0.7599999904632568359375f, patchNoise + (0.23999999463558197021484375f * outerCanopy))) * 0.680000007152557373046875f, 0.0f, 0.699999988079071044921875f);
            float2 param_31 = gLot;
            float param_32 = 7.400000095367431640625f;
            float param_33 = 0.0f;
            float param_34 = 3.099999904632568359375f;
            float param_35 = d0;
            float param_36 = 0.300000011920928955078125f;
            float param_37 = 0.4199999868869781494140625f;
            float param_38 = gPixelScale;
            float4 l0 = fallenLeafLayer(param_31, param_32, param_33, param_34, param_35, param_36, param_37, param_38);
            bool _4830 = l0.x > 0.004999999888241291046142578125f;
            bool _4837;
            if (!_4830)
            {
                _4837 = l0.y > 0.004999999888241291046142578125f;
            }
            else
            {
                _4837 = _4830;
            }
            if (_4837)
            {
                outCol *= (1.0f - (((0.319999992847442626953125f * l0.y) * leafWeight) * (1.0f - l0.x)));
                float param_39 = l0.w;
                float param_40 = treeHue;
                float3 param_41 = fallenLeafColorSrgb(param_39, param_40);
                float3 c0 = ((srgbToLinear(param_41) * 0.7799999713897705078125f) * l0.z) * baseLumScale;
                outCol = lerp(outCol, c0, ((l0.x * leafWeight) * 0.939999997615814208984375f).xxx);
            }
            float2 param_42 = gLot;
            float param_43 = 9.3999996185302734375f;
            float param_44 = 0.670000016689300537109375f;
            float param_45 = 19.700000762939453125f;
            float param_46 = d1;
            float param_47 = 0.2800000011920928955078125f;
            float param_48 = 0.4000000059604644775390625f;
            float param_49 = gPixelScale;
            float4 l1 = fallenLeafLayer(param_42, param_43, param_44, param_45, param_46, param_47, param_48, param_49);
            bool _4893 = l1.x > 0.004999999888241291046142578125f;
            bool _4900;
            if (!_4893)
            {
                _4900 = l1.y > 0.004999999888241291046142578125f;
            }
            else
            {
                _4900 = _4893;
            }
            if (_4900)
            {
                outCol *= (1.0f - (((0.300000011920928955078125f * l1.y) * leafWeight) * (1.0f - l1.x)));
                float param_50 = l1.w;
                float param_51 = treeHue;
                float3 param_52 = fallenLeafColorSrgb(param_50, param_51);
                float3 c1 = ((srgbToLinear(param_52) * 1.03999996185302734375f) * l1.z) * baseLumScale;
                outCol = lerp(outCol, c1, ((l1.x * leafWeight) * 0.939999997615814208984375f).xxx);
            }
            float2 param_53 = gLot;
            float param_54 = 11.6000003814697265625f;
            float param_55 = 1.309999942779541015625f;
            float param_56 = 41.299999237060546875f;
            float param_57 = d2;
            float param_58 = 0.2700000107288360595703125f;
            float param_59 = 0.37999999523162841796875f;
            float param_60 = gPixelScale;
            float4 l2 = fallenLeafLayer(param_53, param_54, param_55, param_56, param_57, param_58, param_59, param_60);
            bool _4958 = l2.x > 0.004999999888241291046142578125f;
            bool _4965;
            if (!_4958)
            {
                _4965 = l2.y > 0.004999999888241291046142578125f;
            }
            else
            {
                _4965 = _4958;
            }
            if (_4965)
            {
                outCol *= (1.0f - (((0.2800000011920928955078125f * l2.y) * leafWeight) * (1.0f - l2.x)));
                float param_61 = l2.w;
                float param_62 = treeHue;
                float3 param_63 = fallenLeafColorSrgb(param_61, param_62);
                float3 c2 = ((srgbToLinear(param_63) * 1.17999994754791259765625f) * l2.z) * baseLumScale;
                outCol = lerp(outCol, c2, ((l2.x * leafWeight) * 0.939999997615814208984375f).xxx);
            }
        }
    }
    return outCol;
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _404;
    if (ground < 1.0f)
    {
        _404 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _404 = -100000.0f;
    }
    return _404;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1277 = size.x <= 0.0f;
    bool _1284;
    if (!_1277)
    {
        _1284 = size.y <= 0.0f;
    }
    else
    {
        _1284 = _1277;
    }
    if (_1284)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1297;
    if (orientation == 1)
    {
        _1297 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1311;
        if (orientation == 2)
        {
            _1311 = size - _point;
        }
        else
        {
            float2 _1320;
            if (orientation == 3)
            {
                _1320 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1320 = _point;
            }
            _1311 = _1320;
        }
        _1297 = _1311;
    }
    float2 source_1 = _1297;
    uint _1339_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1339_dummy_parameter));
    bool _1346 = mapSize.y >= (mapSize.x * 2);
    bool _1352;
    if (_1346)
    {
        _1352 = mapSize.x > 1;
    }
    else
    {
        _1352 = _1346;
    }
    int2 _1353;
    if (_1352)
    {
        _1353 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1353 = mapSize;
    }
    int2 baseSize = _1353;
    if (baseSize.x <= 1)
    {
        return fallback;
    }
    float2 clamped = clamp(source_1, 0.0f.xx, max(size - 0.001000000047497451305389404296875f.xx, 0.0f.xx));
    float2 texelsPerTile = float2(baseSize) / max(size, 1.0f.xx);
    int2 at = clamp(int2(floor(clamped * texelsPerTile)), int2(0, 0), baseSize - int2(1, 1));
    int4 data = int4((overheadMap.Load(int3(at, 0)) * 255.0f) + 0.5f.xxxx);
    if (data.w == 0)
    {
        return fallback;
    }
    return float(((data.y * 256) + data.z) - 32768) / 256.0f;
}

float3 maxUnlitOutdoor()
{
    return 1.0f.xxx / max(ambient_outdoorTint.xyz, 0.20000000298023223876953125f.xxx);
}

float terrainBaseAt(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1142;
    if (orientation == 1)
    {
        _1142 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1156;
        if (orientation == 2)
        {
            _1156 = size - _point;
        }
        else
        {
            float2 _1165;
            if (orientation == 3)
            {
                _1165 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1165 = _point;
            }
            _1156 = _1165;
        }
        _1142 = _1156;
    }
    float2 source_1 = _1142;
    bool _1183 = any(bool2(source_1.x < 0.0f.xx.x, source_1.y < 0.0f.xx.y));
    bool _1191;
    if (!_1183)
    {
        _1191 = any(bool2(source_1.x >= size.x, source_1.y >= size.y));
    }
    else
    {
        _1191 = _1183;
    }
    if (_1191)
    {
        return fallback;
    }
    uint _1199_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1199_dummy_parameter));
    bool _1206 = mapSize.y >= (mapSize.x * 2);
    bool _1212;
    if (_1206)
    {
        _1212 = mapSize.x > 1;
    }
    else
    {
        _1212 = _1206;
    }
    int2 _1213;
    if (_1212)
    {
        _1213 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1213 = mapSize;
    }
    int2 baseSize = _1213;
    float2 texelsPerTile = float2(baseSize) / max(size, 1.0f.xx);
    int2 at = int2(floor(source_1 * texelsPerTile));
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

float3 autumnRamp5(float3 c0, float3 c1, float3 c2, float3 c3, float3 c4, float s)
{
    float3 _3059;
    if (s < 0.25f)
    {
        _3059 = lerp(c0, c1, (s / 0.25f).xxx);
    }
    else
    {
        float3 _3072;
        if (s < 0.519999980926513671875f)
        {
            _3072 = lerp(c1, c2, ((s - 0.25f) / 0.2700000107288360595703125f).xxx);
        }
        else
        {
            float3 _3086;
            if (s < 0.7799999713897705078125f)
            {
                _3086 = lerp(c2, c3, ((s - 0.519999980926513671875f) / 0.2599999904632568359375f).xxx);
            }
            else
            {
                _3086 = lerp(c3, c4, ((s - 0.7799999713897705078125f) / 0.2199999988079071044921875f).xxx);
            }
            _3072 = _3086;
        }
        _3059 = _3072;
    }
    return _3059;
}

float3 makinMagicTreeSrgb(float sunlitT, float familyHue)
{
    float s = clamp(sunlitT, 0.0f, 1.0f);
    float h = clamp(familyHue, 0.0f, 1.0f);
    float3 param = float3(0.324999988079071044921875f, 0.24699999392032623291015625f, 0.078000001609325408935546875f);
    float3 param_1 = float3(0.579999983310699462890625f, 0.4510000050067901611328125f, 0.1369999945163726806640625f);
    float3 param_2 = float3(0.808000028133392333984375f, 0.6349999904632568359375f, 0.180000007152557373046875f);
    float3 param_3 = float3(0.925000011920928955078125f, 0.783999979496002197265625f, 0.250999987125396728515625f);
    float3 param_4 = float3(0.984000027179718017578125f, 0.882000029087066650390625f, 0.3490000069141387939453125f);
    float param_5 = s;
    float3 goldColor = autumnRamp5(param, param_1, param_2, param_3, param_4, param_5);
    float3 param_6 = float3(0.3490000069141387939453125f, 0.1689999997615814208984375f, 0.046999998390674591064453125f);
    float3 param_7 = float3(0.62000000476837158203125f, 0.3059999942779541015625f, 0.07500000298023223876953125f);
    float3 param_8 = float3(0.8389999866485595703125f, 0.45899999141693115234375f, 0.125f);
    float3 param_9 = float3(0.94900000095367431640625f, 0.611999988555908203125f, 0.180000007152557373046875f);
    float3 param_10 = float3(0.984000027179718017578125f, 0.768999993801116943359375f, 0.250999987125396728515625f);
    float param_11 = s;
    float3 tangerineColor = autumnRamp5(param_6, param_7, param_8, param_9, param_10, param_11);
    float3 param_12 = float3(0.3059999942779541015625f, 0.086000002920627593994140625f, 0.02700000070035457611083984375f);
    float3 param_13 = float3(0.537000000476837158203125f, 0.14499999582767486572265625f, 0.046999998390674591064453125f);
    float3 param_14 = float3(0.74500000476837158203125f, 0.2240000069141387939453125f, 0.07500000298023223876953125f);
    float3 param_15 = float3(0.893999993801116943359375f, 0.352999985218048095703125f, 0.1180000007152557373046875f);
    float3 param_16 = float3(0.964999973773956298828125f, 0.52499997615814208984375f, 0.180000007152557373046875f);
    float param_17 = s;
    float3 scarletColor = autumnRamp5(param_12, param_13, param_14, param_15, param_16, param_17);
    float3 param_18 = float3(0.25499999523162841796875f, 0.08200000226497650146484375f, 0.0900000035762786865234375f);
    float3 param_19 = float3(0.412000000476837158203125f, 0.16099999845027923583984375f, 0.1689999997615814208984375f);
    float3 param_20 = float3(0.56099998950958251953125f, 0.2389999926090240478515625f, 0.24699999392032623291015625f);
    float3 param_21 = float3(0.70599997043609619140625f, 0.3449999988079071044921875f, 0.352999985218048095703125f);
    float3 param_22 = float3(0.834999978542327880859375f, 0.46700000762939453125f, 0.4749999940395355224609375f);
    float param_23 = s;
    float3 burgundyColor = autumnRamp5(param_18, param_19, param_20, param_21, param_22, param_23);
    if (h < 0.3400000035762786865234375f)
    {
        return lerp(goldColor, tangerineColor, (h / 0.3400000035762786865234375f).xxx);
    }
    if (h < 0.699999988079071044921875f)
    {
        return lerp(tangerineColor, scarletColor, ((h - 0.3400000035762786865234375f) / 0.36000001430511474609375f).xxx);
    }
    return lerp(scarletColor, burgundyColor, ((h - 0.699999988079071044921875f) / 0.300000011920928955078125f).xxx);
}

float3 applyAutumnFoliage(float3 col, float3 here, float fallbackBaseZ, float2 lot, float amount, float outdoor, bool sim, bool mapped, bool hasLiveFloraMap, out float outFolAct)
{
    outFolAct = 0.0f;
    float lum = dot(col, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f));
    float denom = max(col.y, 0.00200000009499490261077880859375f);
    float blueDrop = (col.y - col.z) / denom;
    float greenVsRed = (col.y - col.x) / denom;
    float keepGreen = 0.0f;
    float explicitDeciduous = 0.0f;
    float stampedLumRef = 0.0f;
    float2 param = (lot * 0.23999999463558197021484375f) + 7.30000019073486328125f.xx;
    float speciesHue = 0.14000000059604644775390625f + (0.7599999904632568359375f * valueNoise(param));
    float _3880;
    if (mapped)
    {
        float2 param_1 = here.xy;
        float param_2 = fallbackBaseZ;
        _3880 = here.z - terrainBaseAt(param_1, param_2);
    }
    else
    {
        _3880 = here.z;
    }
    float relZ = _3880;
    if (hasLiveFloraMap)
    {
        float2 param_3 = here.xy;
        float param_4;
        float4 _3904 = floraAt(param_3, param_4);
        stampedLumRef = param_4;
        float4 flora = _3904;
        float lowBlock = smoothstep(0.2199999988079071044921875f, 0.4600000083446502685546875f, flora.x);
        float tallBlock = smoothstep(0.699999988079071044921875f, 0.87999999523162841796875f, flora.x);
        keepGreen = lerp(lowBlock, tallBlock, smoothstep(1.25f, 1.64999997615814208984375f, relZ));
        explicitDeciduous = clamp(flora.w * 2.5f, 0.0f, 1.0f);
        speciesHue = lerp(speciesHue, flora.z, explicitDeciduous);
    }
    float strictFoliage = smoothstep(0.20000000298023223876953125f, 0.5f, blueDrop) * smoothstep(-0.2199999988079071044921875f, 0.0599999986588954925537109375f, greenVsRed);
    float coolLeafFoliage = smoothstep(0.119999997317790985107421875f, 0.3400000035762786865234375f, blueDrop) * smoothstep(0.07999999821186065673828125f, 0.2599999904632568359375f, greenVsRed);
    float foliageGreen = lerp(strictFoliage, max(strictFoliage, coolLeafFoliage), explicitDeciduous);
    float _3955;
    if (hasLiveFloraMap)
    {
        _3955 = explicitDeciduous;
    }
    else
    {
        _3955 = smoothstep(0.14000000059604644775390625f, 0.319999992847442626953125f, relZ);
    }
    float isDeciduous = (1.0f - keepGreen) * _3955;
    float isCanopy = smoothstep(0.85000002384185791015625f, 1.4500000476837158203125f, relZ);
    float defaultLumRef = lerp(0.075999997556209564208984375f, 0.03599999845027923583984375f, isCanopy);
    float _3978;
    if (hasLiveFloraMap && (stampedLumRef > 0.004999999888241291046142578125f))
    {
        _3978 = lerp(defaultLumRef, stampedLumRef, explicitDeciduous);
    }
    else
    {
        _3978 = defaultLumRef;
    }
    float lumRef = _3978;
    float u = lum / max(lumRef, 0.017999999225139617919921875f);
    float sunlit = (0.86000001430511474609375f * smoothstep(0.1599999964237213134765625f, 1.9500000476837158203125f, u)) + (0.14000000059604644775390625f * clamp(u / 2.349999904632568359375f, 0.0f, 1.0f));
    float2 param_5 = ((lot * 5.5f) + float2(here.z * 3.099999904632568359375f, (-here.z) * 2.400000095367431640625f)) + 19.1000003814697265625f.xx;
    float leafDetail = valueNoise(param_5);
    float2 param_6 = ((lot * 2.2999999523162841796875f) + float2(relZ * 1.89999997615814208984375f, (-relZ) * 1.5f)) + 5.69999980926513671875f.xx;
    float2 param_7 = ((lot * 5.19999980926513671875f) - float2(relZ * 2.7000000476837158203125f, relZ * 2.099999904632568359375f)) + 31.3999996185302734375f.xx;
    float boughCluster = (valueNoise(param_6) * 0.64999997615814208984375f) + (valueNoise(param_7) * 0.3499999940395355224609375f);
    float sunlitT = clamp(((0.0500000007450580596923828125f + (0.87999999523162841796875f * sunlit)) + (0.0900000035762786865234375f * (leafDetail - 0.5f))) + (0.039999999105930328369140625f * (amount - 0.5f)), 0.0f, 1.0f);
    float evergreenWarm = ((((sim ? 0.0f : strictFoliage) * keepGreen) * outdoor) * smoothstep(0.07999999821186065673828125f, 0.699999988079071044921875f, amount)) * (0.14000000059604644775390625f + (0.1599999964237213134765625f * leafDetail));
    float turned = (((sim ? 0.0f : foliageGreen) * isDeciduous) * outdoor) * smoothstep(0.039999999105930328369140625f + (0.0599999986588954925537109375f * (1.0f - sunlit)), 0.2199999988079071044921875f + (0.07999999821186065673828125f * (1.0f - sunlit)), amount);
    float _4112;
    if ((!sim) && hasLiveFloraMap)
    {
        _4112 = (isDeciduous * outdoor) * smoothstep(0.3499999940395355224609375f, 0.85000002384185791015625f, relZ);
    }
    else
    {
        _4112 = 0.0f;
    }
    float decBranch = _4112;
    outFolAct = max(max(turned, evergreenWarm), decBranch);
    if ((turned <= 0.004999999888241291046142578125f) && (evergreenWarm <= 0.004999999888241291046142578125f))
    {
        return col;
    }
    float3 _4140;
    if (evergreenWarm > 0.004999999888241291046142578125f)
    {
        float3 param_8 = col;
        float3 param_9 = float3(0.4799999892711639404296875f, 0.439999997615814208984375f, 0.14000000059604644775390625f);
        _4140 = lerp(col, recolor(param_8, param_9), evergreenWarm.xxx);
    }
    else
    {
        _4140 = col;
    }
    float3 baseCol = _4140;
    if (turned <= 0.004999999888241291046142578125f)
    {
        return baseCol;
    }
    float localHue = speciesHue;
    if (speciesHue >= 0.769999980926513671875f)
    {
        float burgShift = ((boughCluster - 0.5f) * 0.119999997317790985107421875f) + ((leafDetail - 0.5f) * 0.0599999986588954925537109375f);
        localHue = clamp((0.7599999904632568359375f + ((speciesHue - 0.769999980926513671875f) * 1.14999997615814208984375f)) + burgShift, 0.75f, 1.0f);
    }
    else
    {
        if (isCanopy > 0.3499999940395355224609375f)
        {
            float spellWeight = smoothstep(0.180000007152557373046875f, 0.36000001430511474609375f, speciesHue);
            float crownGold = (((smoothstep(1.85000002384185791015625f, 3.150000095367431640625f, relZ) * 0.519999980926513671875f) + (sunlit * 0.4799999892711639404296875f)) * 0.23999999463558197021484375f) * spellWeight;
            float boughBlaze = (0.540000021457672119140625f - boughCluster) * lerp(0.180000007152557373046875f, 0.4600000083446502685546875f, spellWeight);
            localHue = clamp(((speciesHue - crownGold) + boughBlaze) + ((leafDetail - 0.5f) * 0.0599999986588954925537109375f), 0.0199999995529651641845703125f, 0.689999997615814208984375f);
        }
        else
        {
            float tipFlare = smoothstep(0.4799999892711639404296875f, 0.86000001430511474609375f, (leafDetail * 0.62000000476837158203125f) + (sunlit * 0.37999999523162841796875f)) * (1.0f - smoothstep(0.439999997615814208984375f, 0.680000007152557373046875f, speciesHue));
            float shrubVar = (boughCluster - 0.5f) * 0.1599999964237213134765625f;
            localHue = clamp((speciesHue + (0.300000011920928955078125f * tipFlare)) + shrubVar, 0.039999999105930328369140625f, 0.689999997615814208984375f);
        }
    }
    float param_10 = sunlitT;
    float param_11 = localHue;
    float3 param_12 = makinMagicTreeSrgb(param_10, param_11);
    float3 turnedColor = srgbToLinear(param_12);
    float darkCrevice = lerp(0.4000000059604644775390625f, 1.0f, smoothstep(0.02999999932944774627685546875f, 0.3400000035762786865234375f, u));
    float brightSpark = 1.0f + (0.119999997317790985107421875f * clamp(u - 1.64999997615814208984375f, 0.0f, 1.14999997615814208984375f));
    turnedColor *= (darkCrevice * brightSpark);
    float peak = max(turnedColor.x, max(turnedColor.y, turnedColor.z));
    if (peak > 1.0f)
    {
        turnedColor /= peak.xxx;
    }
    float blend = lerp(0.939999997615814208984375f, 0.99500000476837158203125f, sunlit);
    return lerp(baseCol, turnedColor, (turned * blend).xxx);
}

float3 litOutdoor(float3 c)
{
    return c * clamp(ambient_outdoorTint.xyz, 0.0f.xxx, 1.0f.xxx);
}

void frag_main()
{
    int2 ip = int2(floor(gl_FragCoord.xy));
    float4 orig = source.Load(int3(ip, 0));
    lift = 0.0f.xxxx;
    float2 pixel = float2(ip) + 0.5f.xx;
    bool _5031 = pixel.x >= ambient_extent.x;
    bool _5040;
    if (!_5031)
    {
        _5040 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _5040 = _5031;
    }
    if (_5040)
    {
        color = orig;
        return;
    }
    float2 param = pixel;
    float4 centre = positionAt(param);
    if (centre.w > 0.75f)
    {
        color = orig;
        return;
    }
    float3 param_1 = orig.xyz;
    float3 src = unlitOutdoor(param_1);
    bool ground = centre.w > 0.25f;
    bool mapped = ambient_sunLot.w > 0.0f;
    float _5072;
    if (ground)
    {
        _5072 = ((0.62000000476837158203125f - groundMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
    }
    else
    {
        _5072 = (0.62000000476837158203125f - depthMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f;
    }
    float key = _5072;
    float2 param_2 = centre.xy;
    float param_3 = key;
    bool param_4 = ground;
    float2 param_5 = ambient_frame.xy;
    float3 here = lotPoint(param_2, param_3, param_4, param_5);
    float _5109;
    if (mapped)
    {
        float3 param_6 = here;
        _5109 = 1.0f - indoors(param_6);
    }
    else
    {
        _5109 = 1.0f;
    }
    float outdoor = _5109;
    if (mapped && (!ground))
    {
        float3 param_7 = here - float3(0.0f, 0.0f, 0.25f);
        outdoor = min(outdoor, 1.0f - indoors(param_7));
    }
    if (outdoor <= 0.0f)
    {
        color = orig;
        return;
    }
    float _5140;
    if (mapped)
    {
        float3 _5144;
        if (ground)
        {
            _5144 = here;
        }
        else
        {
            _5144 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
        }
        float3 param_8 = _5144;
        _5140 = surfaceSkyExposure(param_8);
    }
    else
    {
        _5140 = 1.0f;
    }
    float skyExposed = _5140;
    float2 param_9 = here.xy;
    float2 lot = lotSource(param_9);
    float lotPixelScale = max(length(fwidth(lot)), 0.00200000009499490261077880859375f);
    float amount = ambient_season.y;
    float frost = clamp(ambient_seasonExtra2.y, 0.0f, 1.0f);
    float lum = dot(src, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f));
    float _5179;
    if (ground)
    {
        float3 param_10 = src;
        _5179 = pondWaterOf(param_10);
    }
    else
    {
        _5179 = 0.0f;
    }
    float srcPondBlue = _5179;
    float green = smoothstep(0.0599999986588954925537109375f, 0.2199999988079071044921875f, (src.y - max(src.x, src.z)) / max(src.y, 0.039999999105930328369140625f)) * (1.0f - srcPondBlue);
    float3 result = src;
    uint _5210_dummy_parameter;
    bool _5212 = int2(spvTextureSize(simMap, uint(0), _5210_dummy_parameter)).x > 1;
    bool _5221;
    if (_5212)
    {
        _5221 = simMap.Load(int3(ip, 0)).x > 0.5f;
    }
    else
    {
        _5221 = _5212;
    }
    bool sim = _5221;
    bool _5231;
    if (mapped)
    {
        uint _5228_dummy_parameter;
        _5231 = int2(spvTextureSize(trailMap, uint(0), _5228_dummy_parameter)).x > 4;
    }
    else
    {
        _5231 = mapped;
    }
    bool _5241;
    if (_5231)
    {
        _5241 = abs(trailMap.Load(int3(int2(0, 0), 0)).w - 0.5f) < 0.180000007152557373046875f;
    }
    else
    {
        _5241 = _5231;
    }
    bool hasInFloraMap = _5241;
    bool _5249;
    if (mapped)
    {
        _5249 = ambient_prevView.w > 0.5f;
    }
    else
    {
        _5249 = mapped;
    }
    bool _5255;
    if (_5249)
    {
        _5255 = ambient_prevView.x > 0.0f;
    }
    else
    {
        _5255 = _5249;
    }
    bool _5263;
    if (_5255)
    {
        uint _5260_dummy_parameter;
        _5263 = int2(spvTextureSize(outFloraMap, uint(0), _5260_dummy_parameter)).x > 4;
    }
    else
    {
        _5263 = _5255;
    }
    bool hasOutFloraMap = _5263;
    bool hasLiveFloraMap = hasInFloraMap || hasOutFloraMap;
    uint _5272_dummy_parameter;
    bool hasSpriteLayer = int2(spvTextureSize(spriteMap, uint(0), _5272_dummy_parameter)).x > 4;
    float4 _5277;
    if (hasSpriteLayer)
    {
        _5277 = spriteMap.Load(int3(ip, 0));
    }
    else
    {
        _5277 = 0.0f.xxxx;
    }
    float4 sp = _5277;
    float folAct = 0.0f;
    bool wall = int((builtSurfaceMap.Load(int3(ip, 0)).w * 4.0f) + 0.5f) == 2;
    if (ground && (!wall))
    {
        float3 param_11 = src;
        float3 param_12 = here;
        float2 param_13 = lot;
        float param_14 = lotPixelScale;
        float param_15 = amount;
        float param_16 = outdoor;
        float param_17 = skyExposed;
        bool param_18 = mapped;
        bool param_19 = hasLiveFloraMap;
        bool param_20 = false;
        result = applyAutumnGround(param_11, param_12, param_13, param_14, param_15, param_16, param_17, param_18, param_19, param_20);
    }
    else
    {
        if (!wall)
        {
            float _5332;
            if (mapped)
            {
                float2 param_21 = pixel;
                _5332 = groundAt(param_21);
            }
            else
            {
                _5332 = -100000.0f;
            }
            float autGroundAlt = _5332;
            float _5344;
            if (autGroundAlt > (-10000.0f))
            {
                float2 param_22 = centre.xy;
                float param_23 = autGroundAlt / 27.7128124237060546875f;
                bool param_24 = true;
                float2 param_25 = ambient_frame.xy;
                _5344 = lotPoint(param_22, param_23, param_24, param_25).z;
            }
            else
            {
                float2 param_26 = here.xy;
                float param_27 = ambient_contact.w;
                _5344 = terrainBaseClamped(param_26, param_27);
            }
            float autFallbackBase = _5344;
            bool _5375;
            if (hasSpriteLayer)
            {
                _5375 = sp.w > 0.00200000009499490261077880859375f;
            }
            else
            {
                _5375 = hasSpriteLayer;
            }
            bool _5382;
            if (_5375)
            {
                _5382 = sp.w < 0.9900000095367431640625f;
            }
            else
            {
                _5382 = _5375;
            }
            if (_5382)
            {
                float3 param_28 = sp.xyz;
                float3 spUnlit = unlitOutdoor(param_28);
                float3 maxUnlit = maxUnlitOutdoor();
                float3 F = clamp(spUnlit / sp.w.xxx, 0.0f.xxx, maxUnlit);
                float3 B = clamp((src - spUnlit) / max(1.0f - sp.w, 0.0199999995529651641845703125f).xxx, 0.0f.xxx, maxUnlit);
                float3 param_29 = F;
                float3 param_30 = here;
                float param_31 = autFallbackBase;
                float2 param_32 = lot;
                float param_33 = amount;
                float param_34 = outdoor;
                bool param_35 = sim;
                bool param_36 = mapped;
                bool param_37 = hasLiveFloraMap;
                float param_38;
                float3 _5432 = applyAutumnFoliage(param_29, param_30, param_31, param_32, param_33, param_34, param_35, param_36, param_37, param_38);
                folAct = param_38;
                float3 F_aut = _5432;
                folAct *= smoothstep(0.0199999995529651641845703125f, 0.25f, sp.w);
                float3 B_aut = B;
                float gDepth = groundMap.Load(int3(ip, 0)).x;
                if ((!sim) && (gDepth < 1.0f))
                {
                    float gKey = ((0.62000000476837158203125f - gDepth) / 0.0030000000260770320892333984375f) + ambient_view.w;
                    float2 param_39 = centre.xy;
                    float param_40 = gKey;
                    bool param_41 = true;
                    float2 param_42 = ambient_frame.xy;
                    float3 hereG = lotPoint(param_39, param_40, param_41, param_42);
                    float _5475;
                    if (mapped)
                    {
                        float3 param_43 = hereG;
                        _5475 = 1.0f - indoors(param_43);
                    }
                    else
                    {
                        _5475 = 1.0f;
                    }
                    float gOutdoor = _5475;
                    if (gOutdoor > 0.0f)
                    {
                        float _5490;
                        if (mapped)
                        {
                            float3 param_44 = hereG;
                            _5490 = architecturalExposure(param_44);
                        }
                        else
                        {
                            _5490 = 1.0f;
                        }
                        float gSkyExposed = _5490;
                        float2 param_45 = hereG.xy;
                        float2 gLot = lotSource(param_45);
                        float gPixelScale = max(1.0f / (36.0f * max(ambient_view.z, 0.119999997317790985107421875f)), 0.00200000009499490261077880859375f);
                        float3 param_46 = B;
                        float3 param_47 = hereG;
                        float2 param_48 = gLot;
                        float param_49 = gPixelScale;
                        float param_50 = amount;
                        float param_51 = gOutdoor;
                        float param_52 = gSkyExposed;
                        bool param_53 = mapped;
                        bool param_54 = hasLiveFloraMap;
                        bool param_55 = true;
                        B_aut = applyAutumnGround(param_46, param_47, param_48, param_49, param_50, param_51, param_52, param_53, param_54, param_55);
                    }
                }
                result = (src + ((F_aut - F) * sp.w)) + ((B_aut - B) * (1.0f - sp.w));
            }
            else
            {
                float3 param_56 = src;
                float3 param_57 = here;
                float param_58 = autFallbackBase;
                float2 param_59 = lot;
                float param_60 = amount;
                float param_61 = outdoor;
                bool param_62 = sim;
                bool param_63 = mapped;
                bool param_64 = hasLiveFloraMap;
                float param_65;
                float3 _5567 = applyAutumnFoliage(param_56, param_57, param_58, param_59, param_60, param_61, param_62, param_63, param_64, param_65);
                folAct = param_65;
                result = _5567;
            }
            if ((!sim) && (folAct > 0.00999999977648258209228515625f))
            {
                lift = float4(clamp(folAct, 0.0f, 1.0f), 0.0f, 0.0f, 0.0f);
            }
        }
    }
    bool _5589 = (((frost > 0.0199999995529651641845703125f) && (skyExposed > 0.001000000047497451305389404296875f)) && (!sim)) && (!wall);
    bool _5596;
    if (_5589)
    {
        _5596 = ground || (green > 0.0500000007450580596923828125f);
    }
    else
    {
        _5596 = _5589;
    }
    if (_5596)
    {
        float2 param_66 = lot * 6.0f;
        float2 param_67 = (lot * 19.0f) + 7.099999904632568359375f.xx;
        float rime = smoothstep(0.37999999523162841796875f, 0.839999973773956298828125f, (valueNoise(param_66) * 0.550000011920928955078125f) + (valueNoise(param_67) * 0.449999988079071044921875f));
        float _5619;
        if (ground)
        {
            float2 param_68 = here.xy;
            float _5625 = pavedAt(param_68);
            _5619 = 1.0f - (0.85000002384185791015625f * _5625);
        }
        else
        {
            _5619 = green;
        }
        float mask = _5619;
        float3 param_69 = float3(0.7799999713897705078125f, 0.86000001430511474609375f, 0.949999988079071044921875f);
        float3 frostTint = srgbToLinear(param_69) * clamp(lum / 0.119999997317790985107421875f, 0.3499999940395355224609375f, 1.25f);
        result = lerp(result, frostTint, ((((frost * rime) * mask) * skyExposed) * (ground ? 0.300000011920928955078125f : 0.20000000298023223876953125f)).xxx);
    }
    if ((ambient_params.y < 0.00999999977648258209228515625f) && (skyExposed > 0.001000000047497451305389404296875f))
    {
        float overcastDim = (1.0f - (0.2199999988079071044921875f * clamp(ambient_clouds.x, 0.0f, 1.0f))) - (0.100000001490116119384765625f * clamp(ambient_weather.x, 0.0f, 1.0f));
        float wetDark = 1.0f - ((0.2199999988079071044921875f * clamp(ambient_weather.y, 0.0f, 1.0f)) * (ground ? 1.0f : 0.550000011920928955078125f));
        result *= lerp(1.0f, overcastDim * wetDark, skyExposed);
    }
    float3 _5691 = abs(result - src);
    if (all(bool3(_5691.x < 9.9999997473787516355514526367188e-05f.xxx.x, _5691.y < 9.9999997473787516355514526367188e-05f.xxx.y, _5691.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
    {
        color = orig;
        return;
    }
    float3 param_70 = result;
    color = float4(litOutdoor(param_70), 1.0f);
}

SPIRV_Cross_Output main(SPIRV_Cross_Input stage_input)
{
    gl_FragCoord = stage_input.gl_FragCoord;
    gl_FragCoord.w = 1.0 / gl_FragCoord.w;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.lift = lift;
    stage_output.color = color;
    return stage_output;
}
