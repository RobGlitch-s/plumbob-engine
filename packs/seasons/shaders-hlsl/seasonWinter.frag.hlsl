static const float2 _2491[4] = { float2(1.0f, 0.0f), float2(-1.0f, 0.0f), float2(0.0f, 1.0f), float2(0.0f, -1.0f) };
static const float2 _6070[12] = { float2(1.0f, 0.0f), 0.707106769084930419921875f.xx, float2(0.0f, 1.0f), float2(-0.707106769084930419921875f, 0.707106769084930419921875f), float2(-1.0f, 0.0f), (-0.707106769084930419921875f).xx, float2(0.0f, -1.0f), float2(0.707106769084930419921875f, -0.707106769084930419921875f), float2(0.89442718029022216796875f, 0.447213590145111083984375f), float2(0.89442718029022216796875f, -0.447213590145111083984375f), float2(-0.89442718029022216796875f, 0.447213590145111083984375f), float2(-0.89442718029022216796875f, -0.447213590145111083984375f) };
static const float3 _7484[14] = { float3(-3.5f, -2.5f, 1.0f), float3(3.5f, -2.5f, 1.0f), float3(-3.5f, 2.5f, 1.0f), float3(3.5f, 2.5f, 1.0f), float3(0.0f, -6.5f, 1.2999999523162841796875f), float3(0.0f, 6.5f, 1.2999999523162841796875f), float3(-6.5f, 0.0f, 1.0f), float3(6.5f, 0.0f, 1.0f), float3(-9.5f, -6.5f, 0.800000011920928955078125f), float3(9.5f, -6.5f, 0.800000011920928955078125f), float3(-9.5f, 6.5f, 0.800000011920928955078125f), float3(9.5f, 6.5f, 0.800000011920928955078125f), float3(0.0f, -12.5f, 0.75f), float3(0.0f, 12.5f, 0.75f) };
static const float3 _8149[9] = { float3(0.0f, -4.5f, 0.1599999964237213134765625f), float3(-3.5f, -5.5f, 0.119999997317790985107421875f), float3(3.5f, -5.5f, 0.119999997317790985107421875f), float3(0.0f, -9.5f, 0.180000007152557373046875f), float3(-5.5f, -10.5f, 0.10999999940395355224609375f), float3(5.5f, -10.5f, 0.10999999940395355224609375f), float3(0.0f, -15.5f, 0.100000001490116119384765625f), float3(-4.5f, -15.5f, 0.0500000007450580596923828125f), float3(4.5f, -15.5f, 0.0500000007450580596923828125f) };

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
    float4 ambient_lamps[16] : packoffset(c13);
    float4 ambient_prints[16] : packoffset(c29);
    float4 ambient_seasonExtra : packoffset(c45);
    float4 ambient_seasonExtra2 : packoffset(c46);
    float4 ambient_shadowView : packoffset(c47);
    float4 ambient_prevView : packoffset(c48);
    float4 ambient_outdoorTint : packoffset(c49);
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
Texture2D<float4> surMask : register(t11, space2);
SamplerState _surMask_sampler : register(s11, space2);
Texture2D<float4> snowField0 : register(t9, space2);
SamplerState _snowField0_sampler : register(s9, space2);
Texture2D<float4> snowField1 : register(t10, space2);
SamplerState _snowField1_sampler : register(s10, space2);
Texture2D<float4> trailMap : register(t5, space2);
SamplerState _trailMap_sampler : register(s5, space2);
Texture2D<float4> source : register(t4, space2);
SamplerState _source_sampler : register(s4, space2);
Texture2D<float4> spriteMap : register(t8, space2);
SamplerState _spriteMap_sampler : register(s8, space2);
Texture2D<float4> simMap : register(t7, space2);
SamplerState _simMap_sampler : register(s7, space2);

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
    float _239;
    if (terrain)
    {
        _239 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _239 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _239;
    float _263;
    if (terrain)
    {
        _263 = key;
    }
    else
    {
        _263 = key - (0.800000011920928955078125f * h);
    }
    float s = _263;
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
    int _472;
    if ((orient & 1) == 0)
    {
        _472 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _472 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _472;
    int margin = int(ambient_frame.w + 0.5f);
    int _494;
    if (hTiles > 0)
    {
        _494 = hTiles + (2 * margin);
    }
    else
    {
        _494 = size.x;
    }
    return _494;
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _532 = (row < 0) || (row >= stories);
    bool _539;
    if (!_532)
    {
        _539 = at.x < 0;
    }
    else
    {
        _539 = _532;
    }
    bool _546;
    if (!_539)
    {
        _546 = at.y < 0;
    }
    else
    {
        _546 = _539;
    }
    bool _555;
    if (!_546)
    {
        _555 = at.x >= size.x;
    }
    else
    {
        _555 = _546;
    }
    bool _563;
    if (!_555)
    {
        _563 = at.y >= bandH;
    }
    else
    {
        _563 = _555;
    }
    if (_563)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _574 = band < 0;
    bool _585;
    if (!_574)
    {
        _585 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _585 = _574;
    }
    if (_585)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

float indoors(float3 lot)
{
    uint _611_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _611_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _664;
    float _677;
    float2 _791;
    float2 _799;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _664 = f.x;
        }
        else
        {
            _664 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _677 = f.y;
        }
        else
        {
            _677 = 1.0f - f.y;
        }
        float weight = _664 * _677;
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
            _791 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _799 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _809 = (part == 3).xx;
                _799 = float2(_809.x ? (-1.0f).xx.x : 1.0f.xx.x, _809.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _791 = _799;
        }
        float2 toward = _791;
        sum += (weight * smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((lot.xy + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward)));
    }
    return sum;
}

float architecturalExposure(float3 _point)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _946;
    if (orientation == 1)
    {
        _946 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _960;
        if (orientation == 2)
        {
            _960 = size - _point.xy;
        }
        else
        {
            float2 _970;
            if (orientation == 3)
            {
                _970 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _970 = _point.xy;
            }
            _960 = _970;
        }
        _946 = _960;
    }
    float2 source_1 = _946;
    bool _990 = any(bool2(source_1.x < 0.0f.xx.x, source_1.y < 0.0f.xx.y));
    bool _998;
    if (!_990)
    {
        _998 = any(bool2(source_1.x >= size.x, source_1.y >= size.y));
    }
    else
    {
        _998 = _990;
    }
    if (_998)
    {
        return 1.0f;
    }
    uint _1006_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1006_dummy_parameter));
    bool _1013 = mapSize.y >= (mapSize.x * 2);
    bool _1019;
    if (_1013)
    {
        _1019 = mapSize.x > 1;
    }
    else
    {
        _1019 = _1013;
    }
    bool hasBand1 = _1019;
    int2 _1022;
    if (hasBand1)
    {
        _1022 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1022 = mapSize;
    }
    int2 baseSize = _1022;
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
    uint _1615_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1615_dummy_parameter));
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
    float2 _1722;
    if (part == 1)
    {
        _1722 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _1728;
        if (part == 2)
        {
            _1728 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _1734 = (part == 3).xx;
            _1728 = float2(_1734.x ? (-1.0f).xx.x : 1.0f.xx.x, _1734.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _1722 = _1728;
    }
    float2 toward = _1722;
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
    float2 _893;
    if (orientation == 1)
    {
        _893 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _907;
        if (orientation == 2)
        {
            _907 = size - camera;
        }
        else
        {
            float2 _916;
            if (orientation == 3)
            {
                _916 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _916 = camera;
            }
            _907 = _916;
        }
        _893 = _907;
    }
    return _893;
}

float2 snowFieldUv(float2 q, int2 sfSize)
{
    return ((q + 14.0f.xx) * 24.0f) / float2(sfSize);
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

void evalExtendedSnowFields(float2 q, bool needDirt, inout float4 outSf0, inout float4 outSf1)
{
    float2 param = q;
    float2 l = lotSource(param);
    float paved = 0.0f;
    float water = 0.0f;
    float cement = 0.0f;
    uint _1851_dummy_parameter;
    int2 sSize = int2(spvTextureSize(surMask, uint(0), _1851_dummy_parameter));
    float surMargin = ambient_seasonExtra2.w;
    if ((sSize.x > 4) && (surMargin > 0.5f))
    {
        float2 cell = (l + surMargin.xx) - 0.5f.xx;
        int2 base = int2(floor(cell));
        float2 fracCell = frac(cell);
        float2 fp = fracCell;
        float2 fc = clamp(((fracCell - 0.5f.xx) / 0.4000000059604644775390625f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
        float pSum = 0.0f;
        float cSum = 0.0f;
        float wSum = 0.0f;
        float _1928;
        float _1941;
        float _1956;
        float _1969;
        float _1984;
        float _1997;
        for (int i = 0; i < 4; i++)
        {
            int2 at = clamp(base + int2(i & 1, i >> 1), int2(0, 0), sSize - int2(1, 1));
            int code = int((surMask.Load(int3(at, 0)).x * 255.0f) + 0.5f);
            if ((i & 1) == 1)
            {
                _1928 = fp.x;
            }
            else
            {
                _1928 = 1.0f - fp.x;
            }
            if ((i >> 1) == 1)
            {
                _1941 = fp.y;
            }
            else
            {
                _1941 = 1.0f - fp.y;
            }
            float wp = _1928 * _1941;
            if ((i & 1) == 1)
            {
                _1956 = fc.x;
            }
            else
            {
                _1956 = 1.0f - fc.x;
            }
            if ((i >> 1) == 1)
            {
                _1969 = fc.y;
            }
            else
            {
                _1969 = 1.0f - fc.y;
            }
            float wc = _1956 * _1969;
            if ((i & 1) == 1)
            {
                _1984 = fracCell.x;
            }
            else
            {
                _1984 = 1.0f - fracCell.x;
            }
            if ((i >> 1) == 1)
            {
                _1997 = fracCell.y;
            }
            else
            {
                _1997 = 1.0f - fracCell.y;
            }
            float ww = _1984 * _1997;
            if ((code & 80) != 0)
            {
                pSum += wp;
            }
            if ((code & 128) != 0)
            {
                cSum += wc;
            }
            if ((code & 32) != 0)
            {
                wSum += ww;
            }
        }
        paved = smoothstep(0.5f, 0.949999988079071044921875f, pSum);
        cement = cSum;
        water = wSum;
    }
    float2 wCoord = float2(dot(l, float2(0.92847669124603271484375f, 0.37139070034027099609375f)) * 0.085000000894069671630859375f, dot(l, float2(-0.37139070034027099609375f, 0.92847669124603271484375f)) * 0.2199999988079071044921875f);
    float2 param_1 = wCoord + float2(3.7000000476837158203125f, 7.099999904632568359375f);
    float2 param_2 = (l * 0.14000000059604644775390625f) + 11.30000019073486328125f.xx;
    float windSwell = (valueNoise(param_1) * 0.7599999904632568359375f) + (valueNoise(param_2) * 0.23999999463558197021484375f);
    float dirt = 0.0f;
    if (needDirt)
    {
        float2 param_3 = (l * 0.550000011920928955078125f) + 4.30000019073486328125f.xx;
        float2 param_4 = (l * 0.550000011920928955078125f) + 19.700000762939453125f.xx;
        float2 w = float2(valueNoise(param_3), valueNoise(param_4)) - 0.5f.xx;
        float2 param_5 = ((l + (w * 1.39999997615814208984375f)) * 0.300000011920928955078125f) + 2.099999904632568359375f.xx;
        float2 param_6 = (l * 0.949999988079071044921875f) + 13.69999980926513671875f.xx;
        float2 param_7 = (l * 2.7999999523162841796875f) + 27.299999237060546875f.xx;
        dirt = ((valueNoise(param_5) * 0.550000011920928955078125f) + (valueNoise(param_6) * 0.300000011920928955078125f)) + (valueNoise(param_7) * 0.1500000059604644775390625f);
    }
    outSf0 = float4(1.0f, 0.0f, 0.0f, paved);
    outSf1 = float4(water, cement, windSwell, dirt);
}

void sampleSnowFields(float2 q, int2 sfSize, bool needDirt, out float4 outSf0, out float4 outSf1)
{
    float2 sfMaxQ = (float2(sfSize) / 24.0f.xx) - 14.0f.xx;
    float inBox = min(min((q.x + 14.0f) - 0.75f, (q.y + 14.0f) - 0.75f), min((sfMaxQ.x - 0.75f) - q.x, (sfMaxQ.y - 0.75f) - q.y));
    if (inBox >= 0.75f)
    {
        float2 param = q;
        int2 param_1 = sfSize;
        float2 uv = snowFieldUv(param, param_1);
        outSf0 = snowField0.Sample(_snowField0_sampler, uv);
        outSf1 = snowField1.Sample(_snowField1_sampler, uv);
        return;
    }
    float2 param_2 = q;
    bool param_3 = needDirt;
    float4 param_4;
    float4 param_5;
    evalExtendedSnowFields(param_2, param_3, param_4, param_5);
    float4 ext0 = param_4;
    float4 ext1 = param_5;
    if (inBox <= (-0.75f))
    {
        outSf0 = ext0;
        outSf1 = ext1;
        return;
    }
    float t = smoothstep(-0.75f, 0.75f, inBox);
    float2 param_6 = q;
    int2 param_7 = sfSize;
    float2 uv_1 = snowFieldUv(param_6, param_7);
    outSf0 = lerp(ext0, snowField0.Sample(_snowField0_sampler, uv_1), t.xxxx);
    outSf1 = lerp(ext1, snowField1.Sample(_snowField1_sampler, uv_1), t.xxxx);
}

float topAt(float2 at)
{
    uint _1809_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _1809_dummy_parameter)));
    return (0.5f - heightMap.Sample(_heightMap_sampler, ((at + ambient_frame.w.xx) * ambient_frame.z) / gridSize).x) * 128.0f;
}

float3 maxUnlitOutdoor()
{
    return 1.0f.xxx / max(ambient_outdoorTint.xyz, 0.20000000298023223876953125f.xxx);
}

float pondWaterOf(float3 c)
{
    return (smoothstep(1.17999994754791259765625f, 1.64999997615814208984375f, c.z / max(c.x, 0.0007999999797903001308441162109375f)) * smoothstep(0.920000016689300537109375f, 1.2200000286102294921875f, c.z / max(c.y, 0.0007999999797903001308441162109375f))) * smoothstep(0.0030000000260770320892333984375f, 0.00999999977648258209228515625f, c.z);
}

float greenOf(float3 c)
{
    return smoothstep(0.0599999986588954925537109375f, 0.2199999988079071044921875f, (c.y - max(c.x, c.z)) / max(c.y, 0.039999999105930328369140625f));
}

void evalGroundTerms(float3 c, float2 xy, float isGroundF, float vacLot, int2 sfSize, inout float isVacSnowLot, out float earthMask, out float terrainWear, inout float greenOut, out float lumOut, out float wTileOut)
{
    lumOut = dot(c, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f));
    float3 param = c;
    float pondBlue = pondWaterOf(param);
    float3 param_1 = c;
    greenOut = greenOf(param_1) * (1.0f - pondBlue);
    float pavedHere = 0.0f;
    float cementHere = 0.0f;
    float waterHere = 0.0f;
    bool _3112 = isGroundF > 0.5f;
    bool _3118;
    if (_3112)
    {
        _3118 = sfSize.x > 4;
    }
    else
    {
        _3118 = _3112;
    }
    if (_3118)
    {
        float2 param_2 = xy;
        int2 param_3 = sfSize;
        bool param_4 = false;
        float4 param_5;
        float4 param_6;
        sampleSnowFields(param_2, param_3, param_4, param_5, param_6);
        float4 sf0 = param_5;
        float4 sf1 = param_6;
        pavedHere = sf0.w;
        waterHere = sf1.x;
        cementHere = sf1.y;
    }
    wTileOut = waterHere;
    float _3152;
    if ((((isGroundF > 0.5f) && (pavedHere < 0.3499999940395355224609375f)) && (cementHere < 0.3499999940395355224609375f)) && (waterHere < 0.100000001490116119384765625f))
    {
        _3152 = smoothstep(0.319999992847442626953125f, 0.519999980926513671875f, c.z) * smoothstep(0.00999999977648258209228515625f, 0.0500000007450580596923828125f, c.z - c.x);
    }
    else
    {
        _3152 = 0.0f;
    }
    float vacSnowBlue = _3152;
    isVacSnowLot = clamp(max(vacLot, vacSnowBlue), 0.0f, 1.0f);
    float warmOverGreen = smoothstep(-0.00999999977648258209228515625f, 0.039999999105930328369140625f, (c.x - c.y) / max(c.x, 0.0500000007450580596923828125f));
    float vacWarmth = (c.x - c.z) / max(c.x + c.z, 0.0500000007450580596923828125f);
    float naturalEarth = max(greenOut, smoothstep(0.3400000035762786865234375f, 0.519999980926513671875f, vacWarmth)) * (1.0f - pondBlue);
    earthMask = (isGroundF * clamp(max(naturalEarth, isVacSnowLot * (1.0f - pondBlue)), 0.0f, 1.0f)) * (1.0f - cementHere);
    float _3227;
    if (((isGroundF > 0.5f) && (pavedHere < 0.3499999940395355224609375f)) && (pondBlue < 0.25f))
    {
        _3227 = (((warmOverGreen * smoothstep(0.014999999664723873138427734375f, 0.23999999463558197021484375f, vacWarmth)) * smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, c.x)) * isVacSnowLot) * (1.0f - cementHere);
    }
    else
    {
        _3227 = 0.0f;
    }
    float vacDirt = _3227;
    float _3258;
    if ((((isGroundF > 0.5f) && (pavedHere < 0.3499999940395355224609375f)) && (waterHere < 0.100000001490116119384765625f)) && (pondBlue < 0.25f))
    {
        _3258 = (((smoothstep(0.7599999904632568359375f, 1.12000000476837158203125f, c.x / max(c.y, 0.014999999664723873138427734375f)) * smoothstep(0.4199999868869781494140625f, 0.579999983310699462890625f, vacWarmth)) * smoothstep(0.014999999664723873138427734375f, 0.04500000178813934326171875f, max(c.x, c.y))) * (1.0f - isVacSnowLot)) * (1.0f - cementHere);
    }
    else
    {
        _3258 = 0.0f;
    }
    float homeWear = _3258;
    terrainWear = max(vacDirt, homeWear);
}

float snowCrust(float2 lq)
{
    float2 param = (lq * 3.599999904632568359375f) + 3.2000000476837158203125f.xx;
    float2 param_1 = (lq * 8.80000019073486328125f) + 17.3999996185302734375f.xx;
    return (valueNoise(param) * 0.64999997615814208984375f) + (valueNoise(param_1) * 0.3499999940395355224609375f);
}

float samplePondWaterTap(inout int2 ip, int2 maxI, bool hasSprite)
{
    ip = clamp(ip, int2(0, 0), maxI);
    float3 param = source.Load(int3(ip, 0)).xyz;
    float3 c = unlitOutdoor(param);
    if (hasSprite)
    {
        float4 sp = spriteMap.Load(int3(ip, 0));
        bool _2347 = sp.w > 0.0040000001899898052215576171875f;
        bool _2354;
        if (_2347)
        {
            _2354 = sp.w < 0.9900000095367431640625f;
        }
        else
        {
            _2354 = _2347;
        }
        if (_2354)
        {
            float3 param_1 = sp.xyz;
            c = clamp((c - unlitOutdoor(param_1)) / max(1.0f - sp.w, 0.0199999995529651641845703125f).xxx, 0.0f.xxx, maxUnlitOutdoor());
        }
    }
    float3 param_2 = c;
    return pondWaterOf(param_2);
}

float samplePondGroundWater(float2 q, float base, float wTile)
{
    float2 scene = float2(32.0f * (q.x - q.y), (16.0f * (q.x + q.y)) - (40.0f * base)) + ambient_frame.xy;
    float2 px = (scene * ambient_view.z) + ambient_view.xy;
    bool _2408 = px.x < 0.5f;
    bool _2415;
    if (!_2408)
    {
        _2415 = px.y < 0.5f;
    }
    else
    {
        _2415 = _2408;
    }
    bool _2425;
    if (!_2415)
    {
        _2425 = px.x >= (ambient_extent.x - 0.5f);
    }
    else
    {
        _2425 = _2415;
    }
    bool _2435;
    if (!_2425)
    {
        _2435 = px.y >= (ambient_extent.y - 0.5f);
    }
    else
    {
        _2435 = _2425;
    }
    if (_2435)
    {
        return smoothstep(0.550000011920928955078125f, 0.89999997615814208984375f, wTile);
    }
    int2 maxI = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 ip0 = clamp(int2(floor(px)), int2(0, 0), maxI);
    uint _2459_dummy_parameter;
    bool hasSprite = int2(spvTextureSize(spriteMap, uint(0), _2459_dummy_parameter)).x > 4;
    if (depthMap.Load(int3(ip0, 0)).x < 1.0f)
    {
        float stepPx = max(2.0f, 3.0f * ambient_view.z);
        float acc = 0.0f;
        float wSum = 0.0f;
        for (int k = 0; k < 4; k++)
        {
            int2 np = clamp(int2(floor(px + (_2491[k] * stepPx))), int2(0, 0), maxI);
            if (depthMap.Load(int3(np, 0)).x >= 1.0f)
            {
                int2 param = np;
                int2 param_1 = maxI;
                bool param_2 = hasSprite;
                float _2518 = samplePondWaterTap(param, param_1, param_2);
                acc += _2518;
                wSum += 1.0f;
            }
        }
        float _2527;
        if (wSum > 0.0f)
        {
            _2527 = acc / wSum;
        }
        else
        {
            _2527 = smoothstep(0.550000011920928955078125f, 0.89999997615814208984375f, wTile);
        }
        return _2527;
    }
    float2 t = px - 0.5f.xx;
    int2 b = int2(floor(t));
    float2 f = t - float2(b);
    float sum = 0.0f;
    float _2574;
    float _2587;
    float _2605;
    for (int i = 0; i < 4; i++)
    {
        int2 cIdx = clamp(b + int2(i & 1, i >> 1), int2(0, 0), maxI);
        if ((i & 1) == 1)
        {
            _2574 = f.x;
        }
        else
        {
            _2574 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _2587 = f.y;
        }
        else
        {
            _2587 = 1.0f - f.y;
        }
        float w = _2574 * _2587;
        if (depthMap.Load(int3(cIdx, 0)).x >= 1.0f)
        {
            int2 param_3 = cIdx;
            int2 param_4 = maxI;
            bool param_5 = hasSprite;
            float _2614 = samplePondWaterTap(param_3, param_4, param_5);
            _2605 = _2614;
        }
        else
        {
            int2 param_6 = ip0;
            int2 param_7 = maxI;
            bool param_8 = hasSprite;
            float _2622 = samplePondWaterTap(param_6, param_7, param_8);
            _2605 = _2622;
        }
        float tap = _2605;
        sum += (tap * w);
    }
    return sum;
}

float3 srgbToLinear(float3 c)
{
    return lerp(c / 12.9200000762939453125f.xxx, pow((c + 0.054999999701976776123046875f.xxx) / 1.05499994754791259765625f.xxx, 2.400000095367431640625f.xxx), step(0.040449999272823333740234375f.xxx, c));
}

float3 recolor(float3 like, float3 hue)
{
    return hue * (dot(like, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / max(dot(hue, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)), 0.001000000047497451305389404296875f));
}

float3 winterDullColor(float3 c, float3 herePt, float2 lotPt, float lumVal, float greenVal, float hereCrust, float isVacSnowLot, float coveredVal, bool isGround, float amount, float wTile)
{
    float snowPresence = smoothstep(0.0f, 0.3499999940395355224609375f, amount);
    if (isGround && (wTile > 0.008000000379979610443115234375f))
    {
        float2 xy = herePt.xy;
        float3 param = c;
        float pondWater = pondWaterOf(param);
        float baseZ = herePt.z;
        float2 param_1 = xy + float2(0.054999999701976776123046875f, 0.0f);
        float param_2 = baseZ;
        float param_3 = wTile;
        float2 param_4 = xy - float2(0.054999999701976776123046875f, 0.0f);
        float param_5 = baseZ;
        float param_6 = wTile;
        float2 param_7 = xy + float2(0.0f, 0.054999999701976776123046875f);
        float param_8 = baseZ;
        float param_9 = wTile;
        float2 param_10 = xy - float2(0.0f, 0.054999999701976776123046875f);
        float param_11 = baseZ;
        float param_12 = wTile;
        float wInner = 0.25f * (((samplePondGroundWater(param_1, param_2, param_3) + samplePondGroundWater(param_4, param_5, param_6)) + samplePondGroundWater(param_7, param_8, param_9)) + samplePondGroundWater(param_10, param_11, param_12));
        float2 param_13 = xy + float2(0.115000002086162567138671875f, 0.0f);
        float param_14 = baseZ;
        float param_15 = wTile;
        float2 param_16 = xy - float2(0.115000002086162567138671875f, 0.0f);
        float param_17 = baseZ;
        float param_18 = wTile;
        float2 param_19 = xy + float2(0.0f, 0.115000002086162567138671875f);
        float param_20 = baseZ;
        float param_21 = wTile;
        float2 param_22 = xy - float2(0.0f, 0.115000002086162567138671875f);
        float param_23 = baseZ;
        float param_24 = wTile;
        float2 param_25 = xy + 0.0813049972057342529296875f.xx;
        float param_26 = baseZ;
        float param_27 = wTile;
        float2 param_28 = xy + float2(-0.0813049972057342529296875f, 0.0813049972057342529296875f);
        float param_29 = baseZ;
        float param_30 = wTile;
        float2 param_31 = xy + float2(0.0813049972057342529296875f, -0.0813049972057342529296875f);
        float param_32 = baseZ;
        float param_33 = wTile;
        float2 param_34 = xy + (-0.0813049972057342529296875f).xx;
        float param_35 = baseZ;
        float param_36 = wTile;
        float wOuter = 0.125f * (((((((samplePondGroundWater(param_13, param_14, param_15) + samplePondGroundWater(param_16, param_17, param_18)) + samplePondGroundWater(param_19, param_20, param_21)) + samplePondGroundWater(param_22, param_23, param_24)) + samplePondGroundWater(param_25, param_26, param_27)) + samplePondGroundWater(param_28, param_29, param_30)) + samplePondGroundWater(param_31, param_32, param_33)) + samplePondGroundWater(param_34, param_35, param_36));
        float2 param_37 = (lotPt * 2.400000095367431640625f) + 5.69999980926513671875f.xx;
        float2 param_38 = (lotPt * 6.80000019073486328125f) + 19.299999237060546875f.xx;
        float freezeNoise = (valueNoise(param_37) * 0.60000002384185791015625f) + (valueNoise(param_38) * 0.4000000059604644775390625f);
        float wField = (0.449999988079071044921875f * wInner) + (0.550000011920928955078125f * wOuter);
        float shoreRim = smoothstep(0.039999999105930328369140625f, 0.7799999713897705078125f, (1.0f - wField) + ((freezeNoise - 0.5f) * 0.23999999463558197021484375f));
        float ripple = clamp((lumVal - 0.039999999105930328369140625f) * 3.0f, -0.070000000298023223876953125f, 0.0900000035762786865234375f);
        float3 param_39 = float3(0.1599999964237213134765625f, 0.2800000011920928955078125f, 0.4199999868869781494140625f);
        float3 coldWater = lerp(c, srgbToLinear(param_39) * clamp(lumVal / 0.0419999994337558746337890625f, 0.64999997615814208984375f, 1.35000002384185791015625f), (0.579999983310699462890625f * snowPresence).xxx);
        float effFreeze = ((amount * (1.0f - (0.180000007152557373046875f * coveredVal))) + (0.2800000011920928955078125f * shoreRim)) + ((freezeNoise - 0.5f) * 0.1599999964237213134765625f);
        float iceSheet = smoothstep(0.1500000059604644775390625f, 0.660000026226043701171875f, effFreeze);
        float rimeCover = smoothstep(0.4199999868869781494140625f, 1.12000000476837158203125f, (effFreeze + (0.23999999463558197021484375f * shoreRim)) + ((hereCrust - 0.5f) * 0.180000007152557373046875f));
        float3 param_40 = float3(0.4600000083446502685546875f, 0.589999973773956298828125f, 0.730000019073486328125f);
        float3 blueIce = srgbToLinear(param_40) * ((0.939999997615814208984375f + ripple) + (0.10999999940395355224609375f * hereCrust));
        float3 frostRim = lerp(float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), (0.540000021457672119140625f + (0.2800000011920928955078125f * hereCrust)).xxx);
        float3 frozen = lerp(blueIce, frostRim, clamp((0.23999999463558197021484375f * rimeCover) + ((0.63999998569488525390625f * shoreRim) * smoothstep(0.180000007152557373046875f, 0.699999988079071044921875f, amount)), 0.0f, 0.89999997615814208984375f).xxx);
        float3 icedPond = lerp(coldWater, frozen, iceSheet.xxx);
        float bankMask = clamp(max(max(wInner, wOuter) * 2.2000000476837158203125f, smoothstep(0.07999999821186065673828125f, 0.36000001430511474609375f, (c.x - c.z) / max(c.x + c.z, 0.039999999105930328369140625f)) * (1.0f - greenVal)), 0.0f, 1.0f);
        float3 param_41 = float3(0.4199999868869781494140625f, 0.449999988079071044921875f, 0.4900000095367431640625f);
        float3 param_42 = c;
        float3 param_43 = srgbToLinear(param_41);
        float3 coldBank = recolor(param_42, param_43);
        float3 snowBank = lerp(float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), (0.62000000476837158203125f + (0.23999999463558197021484375f * hereCrust)).xxx);
        float3 frostedBank = lerp(coldBank, snowBank, smoothstep(0.07999999821186065673828125f, 0.4199999868869781494140625f, amount).xxx);
        float3 nonWaterCol = lerp(c, frostedBank, (bankMask * snowPresence).xxx);
        if ((pondWater > 0.00999999977648258209228515625f) || (bankMask > 0.00999999977648258209228515625f))
        {
            return lerp(nonWaterCol, icedPond, pondWater.xxx);
        }
    }
    bool3 _3636 = (isGround && (isVacSnowLot < 0.5f)).xxx;
    float3 targetHue = float3(_3636.x ? float3(0.310000002384185791015625f, 0.37999999523162841796875f, 0.2800000011920928955078125f).x : float3(0.300000011920928955078125f, 0.4199999868869781494140625f, 0.36000001430511474609375f).x, _3636.y ? float3(0.310000002384185791015625f, 0.37999999523162841796875f, 0.2800000011920928955078125f).y : float3(0.300000011920928955078125f, 0.4199999868869781494140625f, 0.36000001430511474609375f).y, _3636.z ? float3(0.310000002384185791015625f, 0.37999999523162841796875f, 0.2800000011920928955078125f).z : float3(0.300000011920928955078125f, 0.4199999868869781494140625f, 0.36000001430511474609375f).z);
    float3 param_44 = c;
    float3 param_45 = targetHue;
    return lerp(c, recolor(param_44, param_45), ((0.37999999523162841796875f * greenVal) * snowPresence).xxx);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _437;
    if (ground < 1.0f)
    {
        _437 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _437 = -100000.0f;
    }
    return _437;
}

float terrainBaseAt(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1161;
    if (orientation == 1)
    {
        _1161 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1175;
        if (orientation == 2)
        {
            _1175 = size - _point;
        }
        else
        {
            float2 _1184;
            if (orientation == 3)
            {
                _1184 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1184 = _point;
            }
            _1175 = _1184;
        }
        _1161 = _1175;
    }
    float2 source_1 = _1161;
    bool _1202 = any(bool2(source_1.x < 0.0f.xx.x, source_1.y < 0.0f.xx.y));
    bool _1210;
    if (!_1202)
    {
        _1210 = any(bool2(source_1.x >= size.x, source_1.y >= size.y));
    }
    else
    {
        _1210 = _1202;
    }
    if (_1210)
    {
        return fallback;
    }
    uint _1218_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1218_dummy_parameter));
    bool _1225 = mapSize.y >= (mapSize.x * 2);
    bool _1231;
    if (_1225)
    {
        _1231 = mapSize.x > 1;
    }
    else
    {
        _1231 = _1225;
    }
    int2 _1232;
    if (_1231)
    {
        _1232 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1232 = mapSize;
    }
    int2 baseSize = _1232;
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

float foliageOf(float3 c)
{
    float3 param = c;
    float g = greenOf(param);
    float olive = (smoothstep(1.2999999523162841796875f, 1.7999999523162841796875f, c.y / max(c.z, 0.008000000379979610443115234375f)) * smoothstep(1.10000002384185791015625f, 0.959999978542327880859375f, c.x / max(c.y, 0.008000000379979610443115234375f))) * smoothstep(0.014999999664723873138427734375f, 0.04500000178813934326171875f, c.y);
    return max(g, 0.85000002384185791015625f * olive);
}

int indoorStories()
{
    uint _512_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _512_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

float nearIndoorWall(float2 xy, float z, float radius)
{
    float w = 0.0f;
    float _2768;
    float _2778;
    for (int i = 0; i < 4; i++)
    {
        if (i == 0)
        {
            _2768 = 1.0f;
        }
        else
        {
            _2768 = (i == 1) ? (-1.0f) : 0.0f;
        }
        if (i == 2)
        {
            _2778 = 1.0f;
        }
        else
        {
            _2778 = (i == 3) ? (-1.0f) : 0.0f;
        }
        float2 card = float2(_2768, _2778) * radius;
        float2 diag = float2((i < 2) ? 1.0f : (-1.0f), ((i & 1) == 1) ? 1.0f : (-1.0f)) * radius;
        float3 param = float3(xy + card, z);
        w = max(w, indoors(param));
        float3 param_1 = float3(xy + diag, z);
        w = max(w, indoors(param_1));
    }
    return w;
}

float3 mixPerceptual(float3 a, float3 b, float t)
{
    float3 m = lerp(sqrt(max(a, 0.0f.xxx)), sqrt(max(b, 0.0f.xxx)), clamp(t, 0.0f, 1.0f).xxx);
    return m * m;
}

float pressedAt(float2 at)
{
    uint _2254_dummy_parameter;
    int2 size = int2(spvTextureSize(trailMap, uint(0), _2254_dummy_parameter));
    if (size.x < 4)
    {
        return 0.0f;
    }
    float2 param = at;
    float2 lotPt = lotSource(param);
    float2 texel = ((lotPt + 1.0f.xx) * 32.0f) - 0.5f.xx;
    bool _2275 = texel.x < (-0.5f);
    bool _2282;
    if (!_2275)
    {
        _2282 = texel.y < (-0.5f);
    }
    else
    {
        _2282 = _2275;
    }
    bool _2293;
    if (!_2282)
    {
        _2293 = texel.x > (float(size.x) - 0.5f);
    }
    else
    {
        _2293 = _2282;
    }
    bool _2304;
    if (!_2293)
    {
        _2304 = texel.y > (float(size.y) - 0.5f);
    }
    else
    {
        _2304 = _2293;
    }
    if (_2304)
    {
        return 0.0f;
    }
    float sum = trailMap.Sample(_trailMap_sampler, ((lotPt + 1.0f.xx) * 32.0f) / float2(size)).x;
    return smoothstep(0.3499999940395355224609375f, 0.64999997615814208984375f, sum);
}

float openSnowHeight(float windSwell, float full, float amount)
{
    float windLead = (((windSwell - 0.5f) * 0.180000007152557373046875f) * smoothstep(0.0f, 0.100000001490116119384765625f, amount)) * (1.0f - (0.64999997615814208984375f * smoothstep(0.550000011920928955078125f, 1.0499999523162841796875f, amount)));
    float onset = clamp((amount + windLead) / max(amount, 9.9999997473787516355514526367188e-05f), 0.0f, 1.35000002384185791015625f);
    float _2852;
    if (onset <= 0.001000000047497451305389404296875f)
    {
        _2852 = 0.0f;
    }
    else
    {
        _2852 = (full * onset) * (0.839999973773956298828125f + (0.319999992847442626953125f * windSwell));
    }
    return _2852;
}

float sampleWindSwellAt(float2 q, int2 sfSize)
{
    float2 param = q;
    int2 param_1 = sfSize;
    bool param_2 = false;
    float4 param_3;
    float4 param_4;
    sampleSnowFields(param, param_1, param_2, param_3, param_4);
    float4 sf0 = param_3;
    float4 sf1 = param_4;
    return sf1.z;
}

float pondBasinKeep(float2 q, float base, float wTile)
{
    if (wTile <= 0.008000000379979610443115234375f)
    {
        return 1.0f;
    }
    float2 param = q;
    float param_1 = base;
    float param_2 = wTile;
    float w0 = samplePondGroundWater(param, param_1, param_2);
    float2 param_3 = q + float2(0.048000000417232513427734375f, 0.0f);
    float param_4 = base;
    float param_5 = wTile;
    float2 param_6 = q - float2(0.048000000417232513427734375f, 0.0f);
    float param_7 = base;
    float param_8 = wTile;
    float2 param_9 = q + float2(0.0f, 0.048000000417232513427734375f);
    float param_10 = base;
    float param_11 = wTile;
    float2 param_12 = q - float2(0.0f, 0.048000000417232513427734375f);
    float param_13 = base;
    float param_14 = wTile;
    float wCard = 0.25f * (((samplePondGroundWater(param_3, param_4, param_5) + samplePondGroundWater(param_6, param_7, param_8)) + samplePondGroundWater(param_9, param_10, param_11)) + samplePondGroundWater(param_12, param_13, param_14));
    if ((w0 > 0.85000002384185791015625f) && (wCard > 0.800000011920928955078125f))
    {
        return 0.0f;
    }
    float2 param_15 = q + 0.0719999969005584716796875f.xx;
    float param_16 = base;
    float param_17 = wTile;
    float2 param_18 = q - 0.0719999969005584716796875f.xx;
    float param_19 = base;
    float param_20 = wTile;
    float2 param_21 = q + float2(0.0719999969005584716796875f, -0.0719999969005584716796875f);
    float param_22 = base;
    float param_23 = wTile;
    float2 param_24 = q - float2(0.0719999969005584716796875f, -0.0719999969005584716796875f);
    float param_25 = base;
    float param_26 = wTile;
    float wDiag = 0.25f * (((samplePondGroundWater(param_15, param_16, param_17) + samplePondGroundWater(param_18, param_19, param_20)) + samplePondGroundWater(param_21, param_22, param_23)) + samplePondGroundWater(param_24, param_25, param_26));
    float wSmooth = ((0.2599999904632568359375f * w0) + (0.439999997615814208984375f * wCard)) + (0.300000011920928955078125f * wDiag);
    return 1.0f - smoothstep(0.07999999821186065673828125f, 0.560000002384185791015625f, wSmooth);
}

float snowHeight(float2 q, float base, float full, float amount, float groundWear, float isVac, int2 sfSize, bool hasTrail)
{
    if (amount <= 0.001000000047497451305389404296875f)
    {
        return 0.0f;
    }
    float3 param = float3(q, base + 0.100000001490116119384765625f);
    float expOut = surfaceSkyExposure(param);
    if (expOut <= 0.001000000047497451305389404296875f)
    {
        return 0.0f;
    }
    float2 param_1 = q;
    int2 param_2 = sfSize;
    bool param_3 = false;
    float4 param_4;
    float4 param_5;
    sampleSnowFields(param_1, param_2, param_3, param_4, param_5);
    float4 sf0 = param_4;
    float4 sf1 = param_5;
    float outside = min(sf0.x, expOut);
    if (outside <= 0.001000000047497451305389404296875f)
    {
        return 0.0f;
    }
    float bank = sf0.y;
    float overhead = sf0.z;
    float paved = sf0.w;
    float windSwell = sf1.z;
    float vacWear = (isVac * groundWear) * 0.7200000286102294921875f;
    float shelterDelay = ((0.1599999964237213134765625f * overhead) + (0.14000000059604644775390625f * vacWear)) * (1.0f - (0.62000000476837158203125f * smoothstep(0.4199999868869781494140625f, 1.0499999523162841796875f, amount)));
    float windLead = ((((windSwell - 0.5f) * 0.180000007152557373046875f) + (0.0500000007450580596923828125f * bank)) * smoothstep(0.0f, 0.100000001490116119384765625f, amount)) * (1.0f - (0.64999997615814208984375f * smoothstep(0.550000011920928955078125f, 1.0499999523162841796875f, amount)));
    float effAmt = max(0.0f, ((amount * (1.0f + (0.14000000059604644775390625f * bank))) - shelterDelay) + windLead);
    float onset = clamp(effAmt / max(amount, 9.9999997473787516355514526367188e-05f), 0.0f, 1.35000002384185791015625f);
    if (onset <= 0.001000000047497451305389404296875f)
    {
        return 0.0f;
    }
    float depthScale = (0.839999973773956298828125f + (0.319999992847442626953125f * windSwell)) * ((1.0f - (0.23999999463558197021484375f * overhead)) - (0.449999988079071044921875f * vacWear));
    float paveKeep = 1.0f;
    if (paved > 0.001000000047497451305389404296875f)
    {
        float2 param_6 = q;
        float2 lqP = lotSource(param_6);
        float2 param_7 = (lqP * 1.35000002384185791015625f) + 5.099999904632568359375f.xx;
        float2 param_8 = (lqP * 4.19999980926513671875f) + 19.299999237060546875f.xx;
        float driftN = (valueNoise(param_7) * 0.62000000476837158203125f) + (valueNoise(param_8) * 0.37999999523162841796875f);
        float effPaved = smoothstep(0.0599999986588954925537109375f + (0.4600000083446502685546875f * driftN), 0.7799999713897705078125f + (0.20000000298023223876953125f * driftN), paved);
        paveKeep = 1.0f - (effPaved * lerp(0.9700000286102294921875f, 0.995999991893768310546875f, clamp(amount - 0.60000002384185791015625f, 0.0f, 1.0f)));
    }
    float _3043;
    if (sf1.x > 0.008000000379979610443115234375f)
    {
        float2 param_9 = q;
        float param_10 = base;
        float param_11 = sf1.x;
        _3043 = pondBasinKeep(param_9, param_10, param_11);
    }
    else
    {
        _3043 = 1.0f;
    }
    float waterKeep = _3043;
    float snow = (((((full * onset) * outside) * depthScale) * (1.0f + (0.1599999964237213134765625f * bank))) * paveKeep) * waterKeep;
    if (snow <= 0.001000000047497451305389404296875f)
    {
        return 0.0f;
    }
    float _3078;
    if (hasTrail)
    {
        float2 param_12 = q;
        _3078 = snow - (min(0.02500000037252902984619140625f, snow * 0.5f) * pressedAt(param_12));
    }
    else
    {
        _3078 = snow;
    }
    return _3078;
}

float3 marchSnowDrift(float3 srcCol, float3 baseCol, float lumVal, float3 pt, float baseZ, float h0, float amount, float deep, float earthMask, float terrainWear, float isVacSnowLot, bool isGround, int2 sfSize, out float outEdge, out float outHitT, out float outHitS)
{
    outEdge = 0.0f;
    outHitT = -1.0f;
    outHitS = 0.0f;
    if (sfSize.x <= 4)
    {
        return baseCol;
    }
    float full = (0.054999999701976776123046875f * min(amount, 1.0f)) + (0.2849999964237213134765625f * deep);
    float top = full * 1.9500000476837158203125f;
    if (h0 >= top)
    {
        return baseCol;
    }
    if (!isGround)
    {
        bool _3686 = pt.z < (baseZ - 0.0199999995529651641845703125f);
        bool _3699;
        if (_3686)
        {
            float2 param = pt.xy;
            float param_1 = baseZ + 0.100000001490116119384765625f;
            float param_2 = 0.119999997317790985107421875f;
            _3699 = nearIndoorWall(param, param_1, param_2) >= 0.0500000007450580596923828125f;
        }
        else
        {
            _3699 = _3686;
        }
        if (_3699)
        {
            return baseCol;
        }
        float _3715;
        for (int i = 0; i < 3; i++)
        {
            if (i == 0)
            {
                _3715 = 0.07999999821186065673828125f;
            }
            else
            {
                _3715 = (i == 1) ? 0.20000000298023223876953125f : 0.319999992847442626953125f;
            }
            float toCamera = _3715;
            float3 param_3 = float3(pt.xy + toCamera.xx, baseZ + 0.100000001490116119384765625f);
            if (indoors(param_3) > 0.300000011920928955078125f)
            {
                return baseCol;
            }
        }
        float mWallR = 0.4199999868869781494140625f * smoothstep(0.07999999821186065673828125f, 0.2199999988079071044921875f, h0);
        if (mWallR > 0.004999999888241291046142578125f)
        {
            float2 param_4 = pt.xy;
            float param_5 = baseZ + 0.100000001490116119384765625f;
            float param_6 = mWallR;
            float2 param_7 = pt.xy;
            float param_8 = (baseZ + 2.9500000476837158203125f) + 0.100000001490116119384765625f;
            float param_9 = mWallR;
            float2 param_10 = pt.xy;
            float param_11 = pt.z;
            float param_12 = mWallR;
            float wall = max(nearIndoorWall(param_4, param_5, param_6), max(nearIndoorWall(param_7, param_8, param_9), nearIndoorWall(param_10, param_11, param_12)));
            if (wall >= 0.0500000007450580596923828125f)
            {
                return baseCol;
            }
        }
    }
    float groundWear = (isGround && (earthMask > 0.00999999977648258209228515625f)) ? terrainWear : 0.0f;
    uint _3798_dummy_parameter;
    bool hasTrail = int2(spvTextureSize(trailMap, uint(0), _3798_dummy_parameter)).x > 1;
    float e = 0.119999997317790985107421875f;
    float hitT = -1.0f;
    float hitS = 0.0f;
    float faceBlend = 0.0f;
    float2 q = pt.xy;
    float gx = 0.0f;
    float gy = 0.0f;
    bool analyticDone = false;
    if (((isGround && (h0 == 0.0f)) && (groundWear <= 9.9999997473787516355514526367188e-05f)) && (amount > 0.001000000047497451305389404296875f))
    {
        float maxOff = (0.5f * (top / 0.4000000059604644775390625f)) + 0.14000000059604644775390625f;
        float2 farPt = pt.xy + maxOff.xx;
        float2 param_13 = pt.xy;
        int2 param_14 = sfSize;
        bool param_15 = false;
        float4 param_16;
        float4 param_17;
        sampleSnowFields(param_13, param_14, param_15, param_16, param_17);
        float4 sf0A = param_16;
        float4 sf1A = param_17;
        float2 param_18 = farPt;
        int2 param_19 = sfSize;
        bool param_20 = false;
        float4 param_21;
        float4 param_22;
        sampleSnowFields(param_18, param_19, param_20, param_21, param_22);
        float4 sf0B = param_21;
        float4 sf1B = param_22;
        bool _3865 = min(sf0A.x, sf0B.x) > 0.999000012874603271484375f;
        bool _3880;
        if (_3865)
        {
            _3880 = max(max(sf0A.y, sf0B.y), max(sf0A.z, sf0B.z)) <= 9.9999997473787516355514526367188e-05f;
        }
        else
        {
            _3880 = _3865;
        }
        bool _3889;
        if (_3880)
        {
            _3889 = max(sf0A.w, sf0B.w) <= 9.9999997473787516355514526367188e-05f;
        }
        else
        {
            _3889 = _3880;
        }
        if (_3889)
        {
            bool _3897 = max(sf1A.x, sf1B.x) <= 9.9999997473787516355514526367188e-05f;
            bool _3910;
            if (_3897)
            {
                float3 param_23 = float3(pt.xy, baseZ + 0.100000001490116119384765625f);
                _3910 = surfaceSkyExposure(param_23) > 0.999000012874603271484375f;
            }
            else
            {
                _3910 = _3897;
            }
            bool _3922;
            if (_3910)
            {
                float3 param_24 = float3(farPt, baseZ + 0.100000001490116119384765625f);
                _3922 = surfaceSkyExposure(param_24) > 0.999000012874603271484375f;
            }
            else
            {
                _3922 = _3910;
            }
            bool _3948;
            if (_3922)
            {
                bool _3926 = !hasTrail;
                bool _3947;
                if (!_3926)
                {
                    float2 param_25 = pt.xy;
                    float _3933 = pressedAt(param_25);
                    bool _3934 = _3933 <= 0.0f;
                    bool _3946;
                    if (_3934)
                    {
                        float2 param_26 = pt.xy + (0.5f * maxOff).xx;
                        _3946 = pressedAt(param_26) <= 0.0f;
                    }
                    else
                    {
                        _3946 = _3934;
                    }
                    _3947 = _3946;
                }
                else
                {
                    _3947 = _3926;
                }
                _3948 = _3947;
            }
            else
            {
                _3948 = _3922;
            }
            if (_3948)
            {
                float param_27 = sf1A.z;
                float param_28 = full;
                float param_29 = amount;
                float shA = openSnowHeight(param_27, param_28, param_29);
                if (shA > 0.001000000047497451305389404296875f)
                {
                    float param_30 = sf1B.z;
                    float param_31 = full;
                    float param_32 = amount;
                    float shB = openSnowHeight(param_30, param_31, param_32);
                    float slope = (shB - shA) / max(0.800000011920928955078125f * maxOff, 9.9999997473787516355514526367188e-05f);
                    float candT = max(0.0f, (shA / 0.4000000059604644775390625f) / max(1.0f - slope, 0.20000000298023223876953125f));
                    float2 candQ = pt.xy + (0.5f * candT).xx;
                    bool _3997 = !hasTrail;
                    bool _4005;
                    if (!_3997)
                    {
                        float2 param_33 = candQ;
                        _4005 = pressedAt(param_33) <= 0.0f;
                    }
                    else
                    {
                        _4005 = _3997;
                    }
                    if (_4005)
                    {
                        hitT = candT;
                        q = candQ;
                        float2 param_34 = q;
                        int2 param_35 = sfSize;
                        float param_36 = sampleWindSwellAt(param_34, param_35);
                        float param_37 = full;
                        float param_38 = amount;
                        hitS = openSnowHeight(param_36, param_37, param_38);
                        float2 param_39 = q + float2(e, 0.0f);
                        int2 param_40 = sfSize;
                        float param_41 = sampleWindSwellAt(param_39, param_40);
                        float param_42 = full;
                        float param_43 = amount;
                        gx = (openSnowHeight(param_41, param_42, param_43) - hitS) / e;
                        float2 param_44 = q + float2(0.0f, e);
                        int2 param_45 = sfSize;
                        float param_46 = sampleWindSwellAt(param_44, param_45);
                        float param_47 = full;
                        float param_48 = amount;
                        gy = (openSnowHeight(param_46, param_47, param_48) - hitS) / e;
                        analyticDone = true;
                    }
                }
            }
        }
    }
    if (!analyticDone)
    {
        int steps = (amount > 1.0f) ? 8 : 6;
        float dt = ((top - h0) / 0.4000000059604644775390625f) / float(steps);
        float nextS = -1.0f;
        float prevDiff = 0.0f;
        float prevS = 0.0f;
        bool hasPrev = false;
        int _4080 = steps - 1;
        for (int i_1 = _4080; i_1 >= 0; i_1--)
        {
            float t = float(i_1) * dt;
            float2 param_49 = pt.xy + (0.5f * t).xx;
            float param_50 = baseZ;
            float param_51 = full;
            float param_52 = amount;
            float param_53 = groundWear;
            float param_54 = isVacSnowLot;
            int2 param_55 = sfSize;
            bool param_56 = hasTrail;
            float sh = snowHeight(param_49, param_50, param_51, param_52, param_53, param_54, param_55, param_56);
            float diff = sh - (h0 + (0.4000000059604644775390625f * t));
            if (diff > 0.0f)
            {
                hitT = t;
                hitS = sh;
                if (hasPrev)
                {
                    hitT += ((dt * diff) / max(diff - prevDiff, 9.9999997473787516355514526367188e-05f));
                    nextS = prevS;
                }
                break;
            }
            prevDiff = diff;
            prevS = sh;
            hasPrev = true;
        }
        if (hitT < 0.0f)
        {
            return baseCol;
        }
        q = pt.xy + (0.5f * hitT).xx;
        float _4162;
        if (nextS >= 0.0f)
        {
            _4162 = smoothstep((0.7200000286102294921875f * dt) + 0.017999999225139617919921875f, (0.7200000286102294921875f * dt) + 0.05200000107288360595703125f, hitS - nextS);
        }
        else
        {
            _4162 = 0.0f;
        }
        faceBlend = _4162;
        float s0 = h0 + (0.4000000059604644775390625f * hitT);
        float2 param_57 = q + float2(e, 0.0f);
        float param_58 = baseZ;
        float param_59 = full;
        float param_60 = amount;
        float param_61 = groundWear;
        float param_62 = isVacSnowLot;
        int2 param_63 = sfSize;
        bool param_64 = hasTrail;
        gx = (snowHeight(param_57, param_58, param_59, param_60, param_61, param_62, param_63, param_64) - s0) / e;
        float2 param_65 = q + float2(0.0f, e);
        float param_66 = baseZ;
        float param_67 = full;
        float param_68 = amount;
        float param_69 = groundWear;
        float param_70 = isVacSnowLot;
        int2 param_71 = sfSize;
        bool param_72 = hasTrail;
        gy = (snowHeight(param_65, param_66, param_67, param_68, param_69, param_70, param_71, param_72) - s0) / e;
    }
    float2 param_73 = q;
    int2 param_74 = sfSize;
    bool param_75 = isGround && (isVacSnowLot > 0.3499999940395355224609375f);
    float4 param_76;
    float4 param_77;
    sampleSnowFields(param_73, param_74, param_75, param_76, param_77);
    float4 qSf0 = param_76;
    float4 qSf1 = param_77;
    float _4250;
    if (isGround)
    {
        _4250 = qSf0.w;
    }
    else
    {
        _4250 = 0.0f;
    }
    float qPaved = _4250;
    float _4259;
    if (isGround)
    {
        _4259 = qSf1.y;
    }
    else
    {
        _4259 = 0.0f;
    }
    float qCement = _4259;
    float _4268;
    if (isGround)
    {
        _4268 = 1.0f - smoothstep(0.014999999664723873138427734375f, 0.085000000894069671630859375f, hitS);
    }
    else
    {
        _4268 = 0.0f;
    }
    float thinTaper = _4268;
    float paveEdgeSoft = max(smoothstep(0.0199999995529651641845703125f, 0.36000001430511474609375f, qPaved), thinTaper);
    faceBlend *= (1.0f - paveEdgeSoft);
    float3 n2 = normalize(float3(-gx, -gy, 1.0f));
    float3 sunDir = normalize(ambient_sunLot.xyz);
    float lit = clamp(1.0f + (1.0499999523162841796875f * (dot(n2, sunDir) - sunDir.z)), 0.7200000286102294921875f, 1.17999994754791259765625f);
    lit = lerp(lit, max(lit, 0.980000019073486328125f), paveEdgeSoft);
    float2 param_78 = q;
    float2 lq = lotSource(param_78);
    float2 param_79 = lq;
    float qCrust = snowCrust(param_79);
    float2 param_80 = (lq * 0.2599999904632568359375f) + 9.0f.xx;
    float qSwell = valueNoise(param_80);
    float grainShade = ((1.0f - qCrust) * lerp(0.0900000035762786865234375f, 0.039999999105930328369140625f, deep)) + ((1.0f - smoothstep(0.20000000298023223876953125f, 0.800000011920928955078125f, qSwell)) * 0.0900000035762786865234375f);
    float3 qSnow = lerp(float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), clamp(grainShade, 0.0f, 0.300000011920928955078125f).xxx);
    float _4347;
    if (isGround)
    {
        float3 param_81 = srcCol;
        _4347 = clamp(max(qCement, smoothstep(0.1599999964237213134765625f, 0.319999992847442626953125f, lumVal) * (1.0f - smoothstep(0.02999999932944774627685546875f, 0.119999997317790985107421875f, greenOf(param_81)))), 0.0f, 1.0f);
    }
    else
    {
        _4347 = 0.0f;
    }
    float greySlab = _4347;
    float _4365;
    if (isGround)
    {
        _4365 = lerp(min(lumVal, 0.2199999988079071044921875f), 0.0900000035762786865234375f, greySlab);
    }
    else
    {
        _4365 = 0.20999999344348907470703125f;
    }
    float under = _4365;
    qSnow *= (1.0f + ((0.2599999904632568359375f * (1.0f - smoothstep(0.017999999225139617919921875f, 0.064999997615814208984375f, hitS))) * (under - 0.1599999964237213134765625f)));
    if ((isGround && (qPaved < 0.3499999940395355224609375f)) && (isVacSnowLot > 0.3499999940395355224609375f))
    {
        float qEarth = earthMask * (1.0f - qCement);
        if (qEarth > 0.00999999977648258209228515625f)
        {
            float thinness = 1.0f - smoothstep(0.01200000010430812835693359375f, 0.100000001490116119384765625f, hitS);
            float qBank = qSf0.y;
            float patchDirt = smoothstep(0.560000002384185791015625f, 0.87999999523162841796875f, qSf1.w) * (1.0f - (0.800000011920928955078125f * qBank));
            float rawDirt = max(terrainWear * 0.86000001430511474609375f, patchDirt * 0.100000001490116119384765625f);
            float thinScale = lerp(0.699999988079071044921875f + (0.300000011920928955078125f * thinness), 0.4000000059604644775390625f + (0.60000002384185791015625f * thinness), 1.0f - terrainWear);
            float dirtMix = clamp(((rawDirt * thinScale) * (1.0f - qPaved)) * qEarth, 0.0f, 0.86000001430511474609375f);
            float dirtBlend = smoothstep(0.119999997317790985107421875f, 0.819999992847442626953125f, dirtMix + ((0.5f - qCrust) * 0.100000001490116119384765625f)) * isVacSnowLot;
            float3 qDirt = lerp(float3(0.08200000226497650146484375f, 0.04500000178813934326171875f, 0.006000000052154064178466796875f), float3(0.33700001239776611328125f, 0.1780000030994415283203125f, 0.0529999993741512298583984375f), (0.3499999940395355224609375f + (0.550000011920928955078125f * qCrust)).xxx) * lerp(0.819999992847442626953125f, 1.14999997615814208984375f, smoothstep(0.0599999986588954925537109375f, 0.2199999988079071044921875f, lumVal));
            qDirt = lerp(qDirt, srcCol, ((0.64999997615814208984375f * isVacSnowLot) * smoothstep(0.100000001490116119384765625f, 0.300000011920928955078125f, terrainWear)).xxx);
            float3 param_82 = qSnow;
            float3 param_83 = qDirt;
            float param_84 = dirtBlend;
            qSnow = mixPerceptual(param_82, param_83, param_84);
        }
    }
    float _4497;
    if ((!analyticDone) && hasTrail)
    {
        float2 param_85 = q;
        _4497 = pressedAt(param_85);
    }
    else
    {
        _4497 = 0.0f;
    }
    float pressed = _4497;
    if (pressed > 0.0f)
    {
        float2 toSun = normalize(ambient_sunLot.xy + 9.9999997473787516355514526367188e-05f.xx) * 0.02999999932944774627685546875f;
        float2 param_86 = q + toSun;
        float shaded = clamp(pressed - pressedAt(param_86), 0.0f, 1.0f);
        float2 param_87 = q - toSun;
        float facing2 = clamp(pressed - pressedAt(param_87), 0.0f, 1.0f);
        qSnow = lerp(qSnow, float3(0.4140000045299530029296875f, 0.49500000476837158203125f, 0.6480000019073486328125f), (0.2800000011920928955078125f * pressed).xxx) * ((1.0f - (0.119999997317790985107421875f * shaded)) + (0.070000000298023223876953125f * facing2));
    }
    float daySun2 = max(0.0f, 1.0f - ambient_weather.w);
    float2 param_88 = lq * 24.0f;
    float2 param_89 = (lq * 41.0f) + 31.700000762939453125f.xx;
    float qGlint = smoothstep(0.680000007152557373046875f, 0.939999997615814208984375f, valueNoise(param_88) * valueNoise(param_89)) * daySun2;
    qSnow += (float3(0.0199999995529651641845703125f, 0.0240000002086162567138671875f, 0.034000001847743988037109375f) * qGlint);
    float3 seen = lerp(qSnow * lit, float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f) * (0.89999997615814208984375f + (0.07999999821186065673828125f * qCrust)), faceBlend.xxx);
    float edge;
    if (isGround)
    {
        float3 param_90 = srcCol;
        float pondWater = pondWaterOf(param_90);
        float normSnow = hitS / 0.054999999701976776123046875f;
        float2 param_91 = (lq * 22.0f) + 4.099999904632568359375f.xx;
        float2 param_92 = (lq * 39.0f) + 13.69999980926513671875f.xx;
        float tuft = (valueNoise(param_91) * 0.64999997615814208984375f) + (valueNoise(param_92) * 0.3499999940395355224609375f);
        float3 param_93 = srcCol;
        float grassBlade = (greenOf(param_93) * (1.0f - pondWater)) * clamp((0.449999988079071044921875f * smoothstep(0.039999999105930328369140625f, 0.1599999964237213134765625f, lumVal)) + (0.550000011920928955078125f * tuft), 0.0f, 1.0f);
        float _4640;
        if (qPaved > 0.00999999977648258209228515625f)
        {
            _4640 = 0.550000011920928955078125f + (0.449999988079071044921875f * tuft);
        }
        else
        {
            _4640 = 1.0f;
        }
        float stoneGrain = _4640;
        float dust = smoothstep(0.02999999932944774627685546875f, 0.319999992847442626953125f, normSnow * stoneGrain) * (1.0f - ((0.4799999892711639404296875f * grassBlade) * (1.0f - smoothstep(0.2199999988079071044921875f, 0.62000000476837158203125f, normSnow))));
        float blanket = smoothstep(0.2199999988079071044921875f, 0.660000026226043701171875f, normSnow - (0.119999997317790985107421875f * grassBlade));
        edge = clamp(lerp(0.449999988079071044921875f * dust, 1.0f, blanket), 0.0f, 1.0f);
    }
    else
    {
        edge = smoothstep(0.006000000052154064178466796875f, 0.0240000002086162567138671875f, hitS);
    }
    outEdge = edge;
    outHitT = hitT;
    outHitS = hitS;
    float3 param_94 = baseCol;
    float3 param_95 = seen;
    float param_96 = edge;
    return mixPerceptual(param_94, param_95, param_96);
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1296 = size.x <= 0.0f;
    bool _1303;
    if (!_1296)
    {
        _1303 = size.y <= 0.0f;
    }
    else
    {
        _1303 = _1296;
    }
    if (_1303)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1316;
    if (orientation == 1)
    {
        _1316 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1330;
        if (orientation == 2)
        {
            _1330 = size - _point;
        }
        else
        {
            float2 _1339;
            if (orientation == 3)
            {
                _1339 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1339 = _point;
            }
            _1330 = _1339;
        }
        _1316 = _1330;
    }
    float2 source_1 = _1316;
    uint _1358_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1358_dummy_parameter));
    bool _1365 = mapSize.y >= (mapSize.x * 2);
    bool _1371;
    if (_1365)
    {
        _1371 = mapSize.x > 1;
    }
    else
    {
        _1371 = _1365;
    }
    int2 _1372;
    if (_1371)
    {
        _1372 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1372 = mapSize;
    }
    int2 baseSize = _1372;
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
    bool _4713 = pixel.x >= ambient_extent.x;
    bool _4722;
    if (!_4713)
    {
        _4722 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _4722 = _4713;
    }
    if (_4722)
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
    float _4754;
    if (ground)
    {
        _4754 = ((0.62000000476837158203125f - groundMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
    }
    else
    {
        _4754 = (0.62000000476837158203125f - depthMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f;
    }
    float key = _4754;
    float2 param_2 = centre.xy;
    float param_3 = key;
    bool param_4 = ground;
    float2 param_5 = ambient_frame.xy;
    float3 here = lotPoint(param_2, param_3, param_4, param_5);
    float _4791;
    if (mapped)
    {
        float3 param_6 = here;
        _4791 = indoors(param_6);
    }
    else
    {
        _4791 = 0.0f;
    }
    float inHere = _4791;
    float _4801;
    if (mapped)
    {
        _4801 = 1.0f - inHere;
    }
    else
    {
        _4801 = 1.0f;
    }
    float outdoor = _4801;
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
    float _4830;
    if (mapped)
    {
        float3 _4834;
        if (ground)
        {
            _4834 = here;
        }
        else
        {
            _4834 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
        }
        float3 param_8 = _4834;
        _4830 = surfaceSkyExposure(param_8);
    }
    else
    {
        _4830 = 1.0f;
    }
    float skyExposed = _4830;
    float winterOutdoor = min(outdoor, skyExposed);
    if (mapped)
    {
        winterOutdoor *= (1.0f - smoothstep(0.319999992847442626953125f, 0.4799999892711639404296875f, inHere));
    }
    float3 result = src;
    if (winterOutdoor > 9.9999997473787516355514526367188e-05f)
    {
        float2 param_9 = here.xy;
        float2 lot = lotSource(param_9);
        float amount = ambient_season.y;
        uint _4877_dummy_parameter;
        int2 sfSize = int2(spvTextureSize(snowField0, uint(0), _4877_dummy_parameter));
        float4 sf0Here = float4(1.0f, 0.0f, 0.0f, 0.0f);
        float4 sf1Dummy = 0.0f.xxxx;
        bool _4887;
        if (ground)
        {
            _4887 = sfSize.x > 4;
        }
        else
        {
            _4887 = ground;
        }
        if (_4887)
        {
            float2 param_10 = here.xy;
            int2 param_11 = sfSize;
            bool param_12 = false;
            float4 param_13;
            float4 param_14;
            sampleSnowFields(param_10, param_11, param_12, param_13, param_14);
            sf0Here = param_13;
            sf1Dummy = param_14;
        }
        float covered = 0.0f;
        bool _4925;
        if (mapped)
        {
            bool _4911;
            if (ground)
            {
                _4911 = sfSize.x > 4;
            }
            else
            {
                _4911 = ground;
            }
            bool _4917;
            if (_4911)
            {
                _4917 = sf0Here.y <= 9.9999997473787516355514526367188e-05f;
            }
            else
            {
                _4917 = _4911;
            }
            bool _4923;
            if (_4917)
            {
                _4923 = sf0Here.z <= 9.9999997473787516355514526367188e-05f;
            }
            else
            {
                _4923 = _4917;
            }
            _4925 = !_4923;
        }
        else
        {
            _4925 = mapped;
        }
        if (_4925)
        {
            float2 param_15 = here.xy;
            covered = smoothstep(0.300000011920928955078125f, 0.89999997615814208984375f, topAt(param_15) - here.z);
            float2 param_16 = here.xy + float2(0.3499999940395355224609375f, 0.0f);
            covered += smoothstep(0.300000011920928955078125f, 0.89999997615814208984375f, topAt(param_16) - here.z);
            float2 param_17 = here.xy - float2(0.3499999940395355224609375f, 0.0f);
            covered += smoothstep(0.300000011920928955078125f, 0.89999997615814208984375f, topAt(param_17) - here.z);
            float2 param_18 = here.xy + float2(0.0f, 0.3499999940395355224609375f);
            covered += smoothstep(0.300000011920928955078125f, 0.89999997615814208984375f, topAt(param_18) - here.z);
            float2 param_19 = here.xy - float2(0.0f, 0.3499999940395355224609375f);
            covered += smoothstep(0.300000011920928955078125f, 0.89999997615814208984375f, topAt(param_19) - here.z);
            covered *= 0.20000000298023223876953125f;
        }
        uint _4988_dummy_parameter;
        bool _4990 = int2(spvTextureSize(simMap, uint(0), _4988_dummy_parameter)).x > 1;
        bool _4999;
        if (_4990)
        {
            _4999 = simMap.Load(int3(ip, 0)).x > 0.5f;
        }
        else
        {
            _4999 = _4990;
        }
        bool sim = _4999;
        uint _5003_dummy_parameter;
        bool hasSpriteLayer = int2(spvTextureSize(spriteMap, uint(0), _5003_dummy_parameter)).x > 4;
        float4 _5008;
        if (hasSpriteLayer)
        {
            _5008 = spriteMap.Load(int3(ip, 0));
        }
        else
        {
            _5008 = 0.0f.xxxx;
        }
        float4 sp = _5008;
        bool _5024;
        if (hasSpriteLayer)
        {
            _5024 = sp.w > 0.0040000001899898052215576171875f;
        }
        else
        {
            _5024 = hasSpriteLayer;
        }
        bool _5030;
        if (_5024)
        {
            _5030 = sp.w < 0.9900000095367431640625f;
        }
        else
        {
            _5030 = _5024;
        }
        bool hasPartialSprite = _5030;
        float3 param_20 = sp.xyz;
        float3 spUnlit = unlitOutdoor(param_20);
        float3 maxUnlit = maxUnlitOutdoor();
        float3 _5040;
        if (hasPartialSprite)
        {
            _5040 = clamp((src - spUnlit) / max(1.0f - sp.w, 0.0199999995529651641845703125f).xxx, 0.0f.xxx, maxUnlit);
        }
        else
        {
            _5040 = src;
        }
        float3 spriteB = _5040;
        float3 _5059;
        if (hasPartialSprite)
        {
            _5059 = clamp(spUnlit / sp.w.xxx, 0.0f.xxx, maxUnlit);
        }
        else
        {
            _5059 = src;
        }
        float3 spriteF = _5059;
        float3 _5076;
        if (ground && hasPartialSprite)
        {
            _5076 = spriteB;
        }
        else
        {
            bool3 _5087 = ((!ground) && hasPartialSprite).xxx;
            _5076 = float3(_5087.x ? spriteF.x : src.x, _5087.y ? spriteF.y : src.y, _5087.z ? spriteF.z : src.z);
        }
        float3 workSrc = _5076;
        float vacLot = 1.0f - smoothstep(0.25f, 0.75f, ambient_seasonExtra.x);
        float3 param_21 = workSrc;
        float2 param_22 = here.xy;
        float param_23 = float(ground);
        float param_24 = vacLot;
        int2 param_25 = sfSize;
        float param_26;
        float param_27;
        float param_28;
        float param_29;
        float param_30;
        float param_31;
        evalGroundTerms(param_21, param_22, param_23, param_24, param_25, param_26, param_27, param_28, param_29, param_30, param_31);
        float isVacSnowLot = param_26;
        float earthMask = param_27;
        float terrainWear = param_28;
        float workGreen = param_29;
        float workLum = param_30;
        float wTileHere = param_31;
        float2 param_32 = lot;
        float hereCrust = snowCrust(param_32);
        float3 _5132;
        if (sim)
        {
            _5132 = workSrc;
        }
        else
        {
            float3 param_33 = workSrc;
            float3 param_34 = here;
            float2 param_35 = lot;
            float param_36 = workLum;
            float param_37 = workGreen;
            float param_38 = hereCrust;
            float param_39 = isVacSnowLot;
            float param_40 = covered;
            bool param_41 = ground;
            float param_42 = amount;
            float param_43 = wTileHere;
            _5132 = winterDullColor(param_33, param_34, param_35, param_36, param_37, param_38, param_39, param_40, param_41, param_42, param_43);
        }
        float3 dull = _5132;
        float deep = clamp(amount - 1.0f, 0.0f, 1.0f);
        float poolWater = 0.0f;
        bool hasClampedBaseG = ground || (!mapped);
        float clampedBaseG = here.z;
        bool _5175 = !sim;
        bool _5183;
        if (_5175)
        {
            _5183 = (!ground) || (!mapped);
        }
        else
        {
            _5183 = _5175;
        }
        if (_5183)
        {
            float2 maxIdx = ambient_extent.xy - 1.0f.xx;
            float facing = 1.0f;
            bool smoothVertWall = false;
            if (!ground)
            {
                float3 p = centre.xyz;
                float s1 = max(2.0f, 2.0f * ambient_view.z);
                float s2 = s1 * 2.0f;
                float wxSum = 0.0f;
                float wySum = 0.0f;
                float3 dxAcc = 0.0f.xxx;
                float3 dyAcc = 0.0f.xxx;
                bool lOk1 = false;
                bool rOk1 = false;
                bool uOk1 = false;
                bool dOk1 = false;
                for (int r = 0; r < 2; r++)
                {
                    float st = (r == 0) ? s1 : s2;
                    float w = (r == 0) ? 0.60000002384185791015625f : 0.4000000059604644775390625f;
                    float2 lPx = floor(clamp(pixel - float2(st, 0.0f), 0.0f.xx, maxIdx)) + 0.5f.xx;
                    float2 rPx = floor(clamp(pixel + float2(st, 0.0f), 0.0f.xx, maxIdx)) + 0.5f.xx;
                    float2 param_44 = lPx;
                    float4 ql = positionAt(param_44);
                    float2 param_45 = rPx;
                    float4 qr = positionAt(param_45);
                    float dxl = abs(p.x - ql.x);
                    float dxr = abs(qr.x - p.x);
                    bool _5283 = (ql.w < 0.25f) && (dxl > 0.25f);
                    bool _5298;
                    if (_5283)
                    {
                        _5298 = abs(ql.z - p.z) < ((1.60000002384185791015625f * dxl) + 4.5f);
                    }
                    else
                    {
                        _5298 = _5283;
                    }
                    bool lOk = _5298;
                    bool _5305 = (qr.w < 0.25f) && (dxr > 0.25f);
                    bool _5318;
                    if (_5305)
                    {
                        _5318 = abs(qr.z - p.z) < ((1.60000002384185791015625f * dxr) + 4.5f);
                    }
                    else
                    {
                        _5318 = _5305;
                    }
                    bool rOk = _5318;
                    if (workGreen < 0.1500000059604644775390625f)
                    {
                        bool _5337;
                        if (lOk)
                        {
                            float3 param_46 = source.Load(int3(int2(lPx), 0)).xyz;
                            float3 param_47 = unlitOutdoor(param_46);
                            _5337 = greenOf(param_47) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5337 = lOk;
                        }
                        if (_5337)
                        {
                            lOk = false;
                        }
                        bool _5354;
                        if (rOk)
                        {
                            float3 param_48 = source.Load(int3(int2(rPx), 0)).xyz;
                            float3 param_49 = unlitOutdoor(param_48);
                            _5354 = greenOf(param_49) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5354 = rOk;
                        }
                        if (_5354)
                        {
                            rOk = false;
                        }
                        if (r == 0)
                        {
                            if (lOk)
                            {
                                float2 mPx = floor(clamp(pixel - float2(0.5f * st, 0.0f), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                float2 param_50 = mPx;
                                float4 qm = positionAt(param_50);
                                bool _5381 = qm.w >= 0.25f;
                                bool _5400;
                                if (!_5381)
                                {
                                    _5400 = abs(qm.z - p.z) >= ((1.60000002384185791015625f * abs(p.x - qm.x)) + 4.5f);
                                }
                                else
                                {
                                    _5400 = _5381;
                                }
                                bool _5415;
                                if (!_5400)
                                {
                                    float3 param_51 = source.Load(int3(int2(mPx), 0)).xyz;
                                    float3 param_52 = unlitOutdoor(param_51);
                                    _5415 = greenOf(param_52) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5415 = _5400;
                                }
                                if (_5415)
                                {
                                    lOk = false;
                                }
                            }
                            if (rOk)
                            {
                                float2 mPx_1 = floor(clamp(pixel + float2(0.5f * st, 0.0f), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                float2 param_53 = mPx_1;
                                float4 qm_1 = positionAt(param_53);
                                bool _5438 = qm_1.w >= 0.25f;
                                bool _5457;
                                if (!_5438)
                                {
                                    _5457 = abs(qm_1.z - p.z) >= ((1.60000002384185791015625f * abs(qm_1.x - p.x)) + 4.5f);
                                }
                                else
                                {
                                    _5457 = _5438;
                                }
                                bool _5472;
                                if (!_5457)
                                {
                                    float3 param_54 = source.Load(int3(int2(mPx_1), 0)).xyz;
                                    float3 param_55 = unlitOutdoor(param_54);
                                    _5472 = greenOf(param_55) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5472 = _5457;
                                }
                                if (_5472)
                                {
                                    rOk = false;
                                }
                            }
                        }
                        else
                        {
                            lOk = lOk && lOk1;
                            rOk = rOk && rOk1;
                        }
                    }
                    if (r == 0)
                    {
                        lOk1 = lOk;
                        rOk1 = rOk;
                    }
                    if (lOk && rOk)
                    {
                        dxAcc += ((qr.xyz - ql.xyz) * (0.5f * w));
                        wxSum += w;
                    }
                    else
                    {
                        if (rOk)
                        {
                            dxAcc += ((qr.xyz - p) * w);
                            wxSum += w;
                        }
                        else
                        {
                            if (lOk)
                            {
                                dxAcc += ((p - ql.xyz) * w);
                                wxSum += w;
                            }
                        }
                    }
                    float2 uPx = floor(clamp(pixel - float2(0.0f, st), 0.0f.xx, maxIdx)) + 0.5f.xx;
                    float2 dPx = floor(clamp(pixel + float2(0.0f, st), 0.0f.xx, maxIdx)) + 0.5f.xx;
                    float2 param_56 = uPx;
                    float4 qu = positionAt(param_56);
                    float2 param_57 = dPx;
                    float4 qd = positionAt(param_57);
                    float dyu = abs(p.y - qu.y);
                    float dyd = abs(qd.y - p.y);
                    bool _5584 = (qu.w < 0.25f) && (dyu > 0.25f);
                    bool _5597;
                    if (_5584)
                    {
                        _5597 = abs(qu.z - p.z) < ((2.2000000476837158203125f * dyu) + 4.5f);
                    }
                    else
                    {
                        _5597 = _5584;
                    }
                    bool uOk = _5597;
                    bool _5604 = (qd.w < 0.25f) && (dyd > 0.25f);
                    bool _5617;
                    if (_5604)
                    {
                        _5617 = abs(qd.z - p.z) < ((2.2000000476837158203125f * dyd) + 4.5f);
                    }
                    else
                    {
                        _5617 = _5604;
                    }
                    bool dOk = _5617;
                    if (workGreen < 0.1500000059604644775390625f)
                    {
                        bool _5636;
                        if (uOk)
                        {
                            float3 param_58 = source.Load(int3(int2(uPx), 0)).xyz;
                            float3 param_59 = unlitOutdoor(param_58);
                            _5636 = greenOf(param_59) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5636 = uOk;
                        }
                        if (_5636)
                        {
                            uOk = false;
                        }
                        bool _5653;
                        if (dOk)
                        {
                            float3 param_60 = source.Load(int3(int2(dPx), 0)).xyz;
                            float3 param_61 = unlitOutdoor(param_60);
                            _5653 = greenOf(param_61) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5653 = dOk;
                        }
                        if (_5653)
                        {
                            dOk = false;
                        }
                        if (r == 0)
                        {
                            if (uOk)
                            {
                                float2 mPx_2 = floor(clamp(pixel - float2(0.0f, 0.5f * st), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                float2 param_62 = mPx_2;
                                float4 qm_2 = positionAt(param_62);
                                bool _5680 = qm_2.w >= 0.25f;
                                bool _5699;
                                if (!_5680)
                                {
                                    _5699 = abs(qm_2.z - p.z) >= ((2.2000000476837158203125f * abs(p.y - qm_2.y)) + 4.5f);
                                }
                                else
                                {
                                    _5699 = _5680;
                                }
                                bool _5714;
                                if (!_5699)
                                {
                                    float3 param_63 = source.Load(int3(int2(mPx_2), 0)).xyz;
                                    float3 param_64 = unlitOutdoor(param_63);
                                    _5714 = greenOf(param_64) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5714 = _5699;
                                }
                                if (_5714)
                                {
                                    uOk = false;
                                }
                            }
                            if (dOk)
                            {
                                float2 mPx_3 = floor(clamp(pixel + float2(0.0f, 0.5f * st), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                float2 param_65 = mPx_3;
                                float4 qm_3 = positionAt(param_65);
                                bool _5737 = qm_3.w >= 0.25f;
                                bool _5756;
                                if (!_5737)
                                {
                                    _5756 = abs(qm_3.z - p.z) >= ((2.2000000476837158203125f * abs(qm_3.y - p.y)) + 4.5f);
                                }
                                else
                                {
                                    _5756 = _5737;
                                }
                                bool _5771;
                                if (!_5756)
                                {
                                    float3 param_66 = source.Load(int3(int2(mPx_3), 0)).xyz;
                                    float3 param_67 = unlitOutdoor(param_66);
                                    _5771 = greenOf(param_67) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5771 = _5756;
                                }
                                if (_5771)
                                {
                                    dOk = false;
                                }
                            }
                        }
                        else
                        {
                            uOk = uOk && uOk1;
                            dOk = dOk && dOk1;
                        }
                    }
                    if (r == 0)
                    {
                        uOk1 = uOk;
                        dOk1 = dOk;
                    }
                    if (uOk && dOk)
                    {
                        dyAcc += ((qd.xyz - qu.xyz) * (0.5f * w));
                        wySum += w;
                    }
                    else
                    {
                        if (dOk)
                        {
                            dyAcc += ((qd.xyz - p) * w);
                            wySum += w;
                        }
                        else
                        {
                            if (uOk)
                            {
                                dyAcc += ((p - qu.xyz) * w);
                                wySum += w;
                            }
                        }
                    }
                }
                facing = 0.0f;
                if ((wxSum > 0.0f) && (wySum > 0.0f))
                {
                    float3 dx = dxAcc / wxSum.xxx;
                    float3 dy = dyAcc / wySum.xxx;
                    float3 cr = cross(dy, dx);
                    float crLen = length(cr);
                    if (crLen > 9.9999997473787516355514526367188e-06f)
                    {
                        float3 n = cr / crLen.xxx;
                        if (n.z < 0.0f)
                        {
                            n = -n;
                        }
                        facing = clamp(dot(n, float3(0.0f, -0.866025388240814208984375f, 0.5f)), 0.0f, 1.0f);
                    }
                }
                smoothVertWall = (((lOk1 && rOk1) && uOk1) && dOk1) && (facing < 0.2199999988079071044921875f);
            }
            float2 param_68 = (lot * 0.180000007152557373046875f) + 4.30000019073486328125f.xx;
            float2 param_69 = (lot * 0.4199999868869781494140625f) + 13.1000003814697265625f.xx;
            float macroWind = (valueNoise(param_68) * 0.7400000095367431640625f) + (valueNoise(param_69) * 0.2599999904632568359375f);
            float effDepth = max(0.0f, (amount * (1.0f - (0.319999992847442626953125f * covered))) + (((macroWind - 0.5f) * 0.0500000007450580596923828125f) * smoothstep(0.0f, 0.1599999964237213134765625f, amount)));
            float lying = clamp(lerp(0.449999988079071044921875f * smoothstep(0.01200000010430812835693359375f, 0.2800000011920928955078125f, effDepth), 1.0f, smoothstep(0.20000000298023223876953125f, 0.680000007152557373046875f, effDepth)), 0.0f, 1.0f);
            float _5935;
            if (mapped)
            {
                float2 param_70 = pixel;
                _5935 = groundAt(param_70);
            }
            else
            {
                _5935 = -100000.0f;
            }
            float baseAlt = _5935;
            float _5947;
            if (baseAlt > (-10000.0f))
            {
                float2 param_71 = centre.xy;
                float param_72 = baseAlt / 27.7128124237060546875f;
                bool param_73 = true;
                float2 param_74 = ambient_frame.xy;
                _5947 = lotPoint(param_71, param_72, param_73, param_74).z;
            }
            else
            {
                _5947 = ambient_contact.w;
            }
            float groundFallback = _5947;
            float _5969;
            if (mapped)
            {
                float2 param_75 = here.xy;
                float param_76 = groundFallback;
                _5969 = terrainBaseAt(param_75, param_76);
            }
            else
            {
                _5969 = groundFallback;
            }
            float roofBase = _5969;
            if (mapped && (baseAlt > (-10000.0f)))
            {
                clampedBaseG = roofBase;
                hasClampedBaseG = true;
            }
            float _5990;
            if (mapped)
            {
                _5990 = here.z - roofBase;
            }
            else
            {
                _5990 = 0.0f;
            }
            float relZ = _5990;
            int roofWedges = 0;
            float bestRoofFacing = 0.0f;
            if (((((!ground) && mapped) && (!smoothVertWall)) && (relZ > 3.0299999713897705078125f)) && (workGreen < 0.3499999940395355224609375f))
            {
                float3 p0 = centre.xyz;
                float2 maxPx = ambient_extent.xy - 0.5f.xx;
                float rP = max(3.0f, 6.5f * ambient_view.z);
                float wP = max(1.2000000476837158203125f, 1.5f * ambient_view.z);
                float planeTol = clamp(0.319999992847442626953125f / max(ambient_view.z, 0.25f), 0.319999992847442626953125f, 1.14999997615814208984375f);
                for (int i = 0; i < 12; i++)
                {
                    float2 dir = _6070[i];
                    float2 perp = float2(-dir.y, dir.x);
                    float2 pT = clamp(floor(pixel + (dir * rP)) + 0.5f.xx, 0.5f.xx, maxPx);
                    float2 pL = clamp(floor((pixel + (dir * rP)) + (perp * wP)) + 0.5f.xx, 0.5f.xx, maxPx);
                    float2 pR = clamp(floor((pixel + (dir * rP)) - (perp * wP)) + 0.5f.xx, 0.5f.xx, maxPx);
                    bool _6131 = length(pT - pixel) < (0.64999997615814208984375f * rP);
                    bool _6142;
                    if (!_6131)
                    {
                        _6142 = length(pL - pR) < (0.75f * wP);
                    }
                    else
                    {
                        _6142 = _6131;
                    }
                    if (_6142)
                    {
                        continue;
                    }
                    float2 param_77 = pL;
                    float4 qL = positionAt(param_77);
                    bool _6152 = qL.w >= 0.25f;
                    bool _6164;
                    if (!_6152)
                    {
                        _6164 = abs(qL.z - p0.z) >= 130.0f;
                    }
                    else
                    {
                        _6164 = _6152;
                    }
                    if (_6164)
                    {
                        continue;
                    }
                    float2 param_78 = pR;
                    float4 qR = positionAt(param_78);
                    bool _6174 = qR.w >= 0.25f;
                    bool _6185;
                    if (!_6174)
                    {
                        _6185 = abs(qR.z - p0.z) >= 130.0f;
                    }
                    else
                    {
                        _6185 = _6174;
                    }
                    bool _6197;
                    if (!_6185)
                    {
                        _6197 = abs(qL.z - qR.z) >= 45.0f;
                    }
                    else
                    {
                        _6197 = _6185;
                    }
                    if (_6197)
                    {
                        continue;
                    }
                    float3 cr_1 = cross(qL.xyz - p0, qR.xyz - p0);
                    float crLen_1 = length(cr_1);
                    if (crLen_1 <= 1.0f)
                    {
                        continue;
                    }
                    float3 nW = cr_1 / crLen_1.xxx;
                    if (nW.z < 0.0f)
                    {
                        nW = -nW;
                    }
                    float wFacing = dot(nW, float3(0.0f, -0.866025388240814208984375f, 0.5f));
                    bool _6238 = (wFacing <= 0.319999992847442626953125f) || (wFacing >= 0.939999997615814208984375f);
                    bool _6245;
                    if (!_6238)
                    {
                        _6245 = nW.z <= 0.02500000037252902984619140625f;
                    }
                    else
                    {
                        _6245 = _6238;
                    }
                    bool _6265;
                    if (!_6245)
                    {
                        bool _6250 = !hasSpriteLayer;
                        bool _6257;
                        if (!_6250)
                        {
                            _6257 = sp.w > 0.0040000001899898052215576171875f;
                        }
                        else
                        {
                            _6257 = _6250;
                        }
                        bool _6264;
                        if (_6257)
                        {
                            _6264 = abs(nW.x) <= 0.119999997317790985107421875f;
                        }
                        else
                        {
                            _6264 = _6257;
                        }
                        _6265 = _6264;
                    }
                    else
                    {
                        _6265 = _6245;
                    }
                    if (_6265)
                    {
                        continue;
                    }
                    float2 param_79 = pT;
                    float4 qT = positionAt(param_79);
                    bool _6275 = qT.w >= 0.25f;
                    bool _6286;
                    if (!_6275)
                    {
                        _6286 = abs(qT.z - p0.z) >= 130.0f;
                    }
                    else
                    {
                        _6286 = _6275;
                    }
                    bool _6299;
                    if (!_6286)
                    {
                        _6299 = abs(dot(qT.xyz - p0, nW)) >= planeTol;
                    }
                    else
                    {
                        _6299 = _6286;
                    }
                    if (_6299)
                    {
                        continue;
                    }
                    float2 pML = clamp(floor((pixel + (dir * (0.5f * rP))) + (perp * (0.5f * wP))) + 0.5f.xx, 0.5f.xx, maxPx);
                    float2 param_80 = pML;
                    float4 qML = positionAt(param_80);
                    bool _6326 = qML.w >= 0.25f;
                    bool _6338;
                    if (!_6326)
                    {
                        _6338 = abs(qML.z - p0.z) >= 75.0f;
                    }
                    else
                    {
                        _6338 = _6326;
                    }
                    bool _6351;
                    if (!_6338)
                    {
                        _6351 = abs(dot(qML.xyz - p0, nW)) >= planeTol;
                    }
                    else
                    {
                        _6351 = _6338;
                    }
                    if (_6351)
                    {
                        continue;
                    }
                    float2 pMR = clamp(floor((pixel + (dir * (0.5f * rP))) - (perp * (0.5f * wP))) + 0.5f.xx, 0.5f.xx, maxPx);
                    float2 param_81 = pMR;
                    float4 qMR = positionAt(param_81);
                    bool _6378 = qMR.w >= 0.25f;
                    bool _6389;
                    if (!_6378)
                    {
                        _6389 = abs(qMR.z - p0.z) >= 75.0f;
                    }
                    else
                    {
                        _6389 = _6378;
                    }
                    bool _6402;
                    if (!_6389)
                    {
                        _6402 = abs(dot(qMR.xyz - p0, nW)) >= planeTol;
                    }
                    else
                    {
                        _6402 = _6389;
                    }
                    if (_6402)
                    {
                        continue;
                    }
                    roofWedges = 1;
                    bestRoofFacing = wFacing;
                    break;
                }
                if (roofWedges == 0)
                {
                    float shift = max(2.0f, 5.0f * ambient_view.z);
                    for (int i_1 = 0; i_1 < 12; i_1++)
                    {
                        float2 dir_1 = _6070[i_1];
                        float2 perp_1 = float2(-dir_1.y, dir_1.x);
                        float2 pB = clamp(floor(pixel + (dir_1 * shift)) + 0.5f.xx, 0.5f.xx, maxPx);
                        if (length(pB - pixel) < 1.0f)
                        {
                            continue;
                        }
                        float2 param_82 = pB;
                        float4 qB = positionAt(param_82);
                        bool _6465 = qB.w >= 0.25f;
                        bool _6477;
                        if (!_6465)
                        {
                            _6477 = abs(qB.z - p0.z) >= 60.0f;
                        }
                        else
                        {
                            _6477 = _6465;
                        }
                        if (_6477)
                        {
                            continue;
                        }
                        float2 pT_1 = clamp(floor(pB + (dir_1 * rP)) + 0.5f.xx, 0.5f.xx, maxPx);
                        float2 pL_1 = clamp(floor((pB + (dir_1 * rP)) + (perp_1 * wP)) + 0.5f.xx, 0.5f.xx, maxPx);
                        float2 pR_1 = clamp(floor((pB + (dir_1 * rP)) - (perp_1 * wP)) + 0.5f.xx, 0.5f.xx, maxPx);
                        bool _6528 = length(pT_1 - pB) < (0.64999997615814208984375f * rP);
                        bool _6539;
                        if (!_6528)
                        {
                            _6539 = length(pL_1 - pR_1) < (0.75f * wP);
                        }
                        else
                        {
                            _6539 = _6528;
                        }
                        if (_6539)
                        {
                            continue;
                        }
                        float2 param_83 = pL_1;
                        float4 qL_1 = positionAt(param_83);
                        bool _6549 = qL_1.w >= 0.25f;
                        bool _6560;
                        if (!_6549)
                        {
                            _6560 = abs(qL_1.z - qB.z) >= 130.0f;
                        }
                        else
                        {
                            _6560 = _6549;
                        }
                        if (_6560)
                        {
                            continue;
                        }
                        float2 param_84 = pR_1;
                        float4 qR_1 = positionAt(param_84);
                        bool _6570 = qR_1.w >= 0.25f;
                        bool _6581;
                        if (!_6570)
                        {
                            _6581 = abs(qR_1.z - qB.z) >= 130.0f;
                        }
                        else
                        {
                            _6581 = _6570;
                        }
                        bool _6592;
                        if (!_6581)
                        {
                            _6592 = abs(qL_1.z - qR_1.z) >= 45.0f;
                        }
                        else
                        {
                            _6592 = _6581;
                        }
                        if (_6592)
                        {
                            continue;
                        }
                        float3 cr_2 = cross(qL_1.xyz - qB.xyz, qR_1.xyz - qB.xyz);
                        float crLen_2 = length(cr_2);
                        if (crLen_2 <= 1.0f)
                        {
                            continue;
                        }
                        float3 nW_1 = cr_2 / crLen_2.xxx;
                        if (nW_1.z < 0.0f)
                        {
                            nW_1 = -nW_1;
                        }
                        float wFacing_1 = dot(nW_1, float3(0.0f, -0.866025388240814208984375f, 0.5f));
                        bool _6635 = (wFacing_1 <= 0.319999992847442626953125f) || (wFacing_1 >= 0.939999997615814208984375f);
                        bool _6642;
                        if (!_6635)
                        {
                            _6642 = nW_1.z <= 0.02500000037252902984619140625f;
                        }
                        else
                        {
                            _6642 = _6635;
                        }
                        bool _6662;
                        if (!_6642)
                        {
                            bool _6647 = !hasSpriteLayer;
                            bool _6654;
                            if (!_6647)
                            {
                                _6654 = sp.w > 0.0040000001899898052215576171875f;
                            }
                            else
                            {
                                _6654 = _6647;
                            }
                            bool _6661;
                            if (_6654)
                            {
                                _6661 = abs(nW_1.x) <= 0.119999997317790985107421875f;
                            }
                            else
                            {
                                _6661 = _6654;
                            }
                            _6662 = _6661;
                        }
                        else
                        {
                            _6662 = _6642;
                        }
                        if (_6662)
                        {
                            continue;
                        }
                        if (abs(dot(p0 - qB.xyz, nW_1)) >= (planeTol * 2.2000000476837158203125f))
                        {
                            continue;
                        }
                        float2 param_85 = pT_1;
                        float4 qT_1 = positionAt(param_85);
                        bool _6685 = qT_1.w >= 0.25f;
                        bool _6696;
                        if (!_6685)
                        {
                            _6696 = abs(qT_1.z - qB.z) >= 130.0f;
                        }
                        else
                        {
                            _6696 = _6685;
                        }
                        bool _6710;
                        if (!_6696)
                        {
                            _6710 = abs(dot(qT_1.xyz - qB.xyz, nW_1)) >= planeTol;
                        }
                        else
                        {
                            _6710 = _6696;
                        }
                        if (_6710)
                        {
                            continue;
                        }
                        float2 pML_1 = clamp(floor((pB + (dir_1 * (0.5f * rP))) + (perp_1 * (0.5f * wP))) + 0.5f.xx, 0.5f.xx, maxPx);
                        float2 param_86 = pML_1;
                        float4 qML_1 = positionAt(param_86);
                        bool _6737 = qML_1.w >= 0.25f;
                        bool _6748;
                        if (!_6737)
                        {
                            _6748 = abs(qML_1.z - qB.z) >= 75.0f;
                        }
                        else
                        {
                            _6748 = _6737;
                        }
                        bool _6762;
                        if (!_6748)
                        {
                            _6762 = abs(dot(qML_1.xyz - qB.xyz, nW_1)) >= planeTol;
                        }
                        else
                        {
                            _6762 = _6748;
                        }
                        if (_6762)
                        {
                            continue;
                        }
                        float2 pMR_1 = clamp(floor((pB + (dir_1 * (0.5f * rP))) - (perp_1 * (0.5f * wP))) + 0.5f.xx, 0.5f.xx, maxPx);
                        float2 param_87 = pMR_1;
                        float4 qMR_1 = positionAt(param_87);
                        bool _6789 = qMR_1.w >= 0.25f;
                        bool _6800;
                        if (!_6789)
                        {
                            _6800 = abs(qMR_1.z - qB.z) >= 75.0f;
                        }
                        else
                        {
                            _6800 = _6789;
                        }
                        bool _6814;
                        if (!_6800)
                        {
                            _6814 = abs(dot(qMR_1.xyz - qB.xyz, nW_1)) >= planeTol;
                        }
                        else
                        {
                            _6814 = _6800;
                        }
                        if (_6814)
                        {
                            continue;
                        }
                        roofWedges = 1;
                        bestRoofFacing = wFacing_1;
                        break;
                    }
                }
                if ((roofWedges == 0) && (facing >= 0.910000026226043701171875f))
                {
                    float rF = max(6.0f, 22.0f * ambient_view.z);
                    float wF = max(3.0f, 10.0f * ambient_view.z);
                    for (int i_2 = 0; i_2 < 8; i_2++)
                    {
                        float2 dir_2 = _6070[i_2];
                        float2 perp_2 = float2(-dir_2.y, dir_2.x);
                        float2 pML_2 = (pixel + (dir_2 * (0.5f * rF))) + (perp_2 * (0.5f * wF));
                        float2 pMR_2 = (pixel + (dir_2 * (0.5f * rF))) - (perp_2 * (0.5f * wF));
                        float2 pT_2 = pixel + (dir_2 * rF);
                        float2 pL_2 = (pixel + (dir_2 * rF)) + (perp_2 * wF);
                        float2 pR_2 = (pixel + (dir_2 * rF)) - (perp_2 * wF);
                        bool _6914 = any(bool2(pML_2.x < 0.5f.xx.x, pML_2.y < 0.5f.xx.y));
                        bool _6922;
                        if (!_6914)
                        {
                            _6922 = any(bool2(pML_2.x > maxPx.x, pML_2.y > maxPx.y));
                        }
                        else
                        {
                            _6922 = _6914;
                        }
                        bool _6929;
                        if (!_6922)
                        {
                            _6929 = any(bool2(pMR_2.x < 0.5f.xx.x, pMR_2.y < 0.5f.xx.y));
                        }
                        else
                        {
                            _6929 = _6922;
                        }
                        bool _6937;
                        if (!_6929)
                        {
                            _6937 = any(bool2(pMR_2.x > maxPx.x, pMR_2.y > maxPx.y));
                        }
                        else
                        {
                            _6937 = _6929;
                        }
                        bool _6944;
                        if (!_6937)
                        {
                            _6944 = any(bool2(pT_2.x < 0.5f.xx.x, pT_2.y < 0.5f.xx.y));
                        }
                        else
                        {
                            _6944 = _6937;
                        }
                        bool _6952;
                        if (!_6944)
                        {
                            _6952 = any(bool2(pT_2.x > maxPx.x, pT_2.y > maxPx.y));
                        }
                        else
                        {
                            _6952 = _6944;
                        }
                        bool _6959;
                        if (!_6952)
                        {
                            _6959 = any(bool2(pL_2.x < 0.5f.xx.x, pL_2.y < 0.5f.xx.y));
                        }
                        else
                        {
                            _6959 = _6952;
                        }
                        bool _6967;
                        if (!_6959)
                        {
                            _6967 = any(bool2(pL_2.x > maxPx.x, pL_2.y > maxPx.y));
                        }
                        else
                        {
                            _6967 = _6959;
                        }
                        bool _6974;
                        if (!_6967)
                        {
                            _6974 = any(bool2(pR_2.x < 0.5f.xx.x, pR_2.y < 0.5f.xx.y));
                        }
                        else
                        {
                            _6974 = _6967;
                        }
                        bool _6982;
                        if (!_6974)
                        {
                            _6982 = any(bool2(pR_2.x > maxPx.x, pR_2.y > maxPx.y));
                        }
                        else
                        {
                            _6982 = _6974;
                        }
                        if (_6982)
                        {
                            continue;
                        }
                        float2 param_88 = pL_2;
                        float4 qL_2 = positionAt(param_88);
                        bool _6992 = qL_2.w >= 0.25f;
                        bool _7004;
                        if (!_6992)
                        {
                            _7004 = abs(qL_2.z - p0.z) >= 48.0f;
                        }
                        else
                        {
                            _7004 = _6992;
                        }
                        if (_7004)
                        {
                            continue;
                        }
                        float2 param_89 = pR_2;
                        float4 qR_2 = positionAt(param_89);
                        bool _7014 = qR_2.w >= 0.25f;
                        bool _7025;
                        if (!_7014)
                        {
                            _7025 = abs(qR_2.z - p0.z) >= 48.0f;
                        }
                        else
                        {
                            _7025 = _7014;
                        }
                        bool _7037;
                        if (!_7025)
                        {
                            _7037 = abs(qL_2.z - qR_2.z) >= 20.0f;
                        }
                        else
                        {
                            _7037 = _7025;
                        }
                        if (_7037)
                        {
                            continue;
                        }
                        float3 cr_3 = cross(qL_2.xyz - p0, qR_2.xyz - p0);
                        float crLen_3 = length(cr_3);
                        if (crLen_3 <= 1.0f)
                        {
                            continue;
                        }
                        float3 nW_2 = cr_3 / crLen_3.xxx;
                        if (nW_2.z < 0.0f)
                        {
                            nW_2 = -nW_2;
                        }
                        float wFacing_2 = dot(nW_2, float3(0.0f, -0.866025388240814208984375f, 0.5f));
                        bool _7075 = wFacing_2 < 0.920000016689300537109375f;
                        bool _7082;
                        if (!_7075)
                        {
                            _7082 = nW_2.z <= 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _7082 = _7075;
                        }
                        if (_7082)
                        {
                            continue;
                        }
                        float2 param_90 = pT_2;
                        float4 qT_2 = positionAt(param_90);
                        bool _7092 = qT_2.w >= 0.25f;
                        bool _7103;
                        if (!_7092)
                        {
                            _7103 = abs(qT_2.z - p0.z) >= 48.0f;
                        }
                        else
                        {
                            _7103 = _7092;
                        }
                        bool _7118;
                        if (!_7103)
                        {
                            _7118 = (abs(dot(qT_2.xyz - p0, nW_2)) / nW_2.z) >= 0.800000011920928955078125f;
                        }
                        else
                        {
                            _7118 = _7103;
                        }
                        if (_7118)
                        {
                            continue;
                        }
                        float2 param_91 = pML_2;
                        float4 qML_2 = positionAt(param_91);
                        bool _7128 = qML_2.w >= 0.25f;
                        bool _7140;
                        if (!_7128)
                        {
                            _7140 = abs(qML_2.z - p0.z) >= 28.0f;
                        }
                        else
                        {
                            _7140 = _7128;
                        }
                        bool _7155;
                        if (!_7140)
                        {
                            _7155 = (abs(dot(qML_2.xyz - p0, nW_2)) / nW_2.z) >= 0.800000011920928955078125f;
                        }
                        else
                        {
                            _7155 = _7140;
                        }
                        if (_7155)
                        {
                            continue;
                        }
                        float2 param_92 = pMR_2;
                        float4 qMR_2 = positionAt(param_92);
                        bool _7165 = qMR_2.w >= 0.25f;
                        bool _7176;
                        if (!_7165)
                        {
                            _7176 = abs(qMR_2.z - p0.z) >= 28.0f;
                        }
                        else
                        {
                            _7176 = _7165;
                        }
                        bool _7191;
                        if (!_7176)
                        {
                            _7191 = (abs(dot(qMR_2.xyz - p0, nW_2)) / nW_2.z) >= 0.800000011920928955078125f;
                        }
                        else
                        {
                            _7191 = _7176;
                        }
                        if (_7191)
                        {
                            continue;
                        }
                        roofWedges = 1;
                        bestRoofFacing = wFacing_2;
                        break;
                    }
                }
            }
            bool onRoof = (((!ground) && mapped) && (relZ > 3.0299999713897705078125f)) && (roofWedges >= 1);
            bool _7216 = ((!ground) && mapped) && (!onRoof);
            bool _7222;
            if (_7216)
            {
                _7222 = abs(relZ) < 0.2199999988079071044921875f;
            }
            else
            {
                _7222 = _7216;
            }
            float _7226;
            if (_7222 && (facing > 0.819999992847442626953125f))
            {
                _7226 = (smoothstep(0.14000000059604644775390625f, 0.2599999904632568359375f, workSrc.z) * smoothstep(1.5499999523162841796875f, 2.150000095367431640625f, workSrc.z / max(workSrc.x, 0.014999999664723873138427734375f))) * smoothstep(1.25f, 1.75f, workSrc.y / max(workSrc.x, 0.014999999664723873138427734375f));
            }
            else
            {
                _7226 = 0.0f;
            }
            poolWater = _7226;
            float settle = 1.0f;
            float organic = 0.0f;
            float pillowField = 0.0f;
            float3 param_93 = workSrc;
            float selfFol = foliageOf(param_93);
            float isFoliage = selfFol;
            float2 capLot = lot;
            float capCrust = hereCrust;
            float capLying = lying;
            if (!ground)
            {
                if (onRoof)
                {
                    float roofSlope = max(facing, bestRoofFacing);
                    settle = smoothstep(0.20000000298023223876953125f, 0.4799999892711639404296875f, roofSlope);
                    float pitchHold = smoothstep(0.23999999463558197021484375f, 0.7799999713897705078125f, roofSlope);
                    float eaveBase = max(1.0f, floor((relZ + 0.44249999523162841796875f) / 2.9500000476837158203125f)) * 2.9500000476837158203125f;
                    float upSlope = clamp((relZ - eaveBase) / 2.5074999332427978515625f, 0.0f, 1.0f);
                    float2 param_94 = float2(dot(lot, float2(0.92847669124603271484375f, 0.37139070034027099609375f)) * 0.0900000035762786865234375f, dot(lot, float2(-0.37139070034027099609375f, 0.92847669124603271484375f)) * 0.23999999463558197021484375f) + float2(6.30000019073486328125f, 2.900000095367431640625f);
                    float roofRibbon = valueNoise(param_94);
                    float tileRidge = smoothstep(0.0500000007450580596923828125f, 0.2199999988079071044921875f, workLum);
                    float eaveLead = (((0.1500000059604644775390625f * (1.0f - upSlope)) + ((roofRibbon - 0.5f) * 0.14000000059604644775390625f)) * smoothstep(0.0f, 0.100000001490116119384765625f, amount)) * (1.0f - (0.64999997615814208984375f * smoothstep(0.5f, 0.949999988079071044921875f, amount)));
                    float roofAmt = max(0.0f, (amount * (0.86000001430511474609375f + (0.2199999988079071044921875f * pitchHold))) + eaveLead);
                    float roofDust = smoothstep(0.0199999995529651641845703125f, 0.300000011920928955078125f, roofAmt) * (1.0f - ((0.4199999868869781494140625f * tileRidge) * (1.0f - smoothstep(0.2199999988079071044921875f, 0.60000002384185791015625f, roofAmt))));
                    float roofBlanket = smoothstep(0.2199999988079071044921875f, 0.680000007152557373046875f, roofAmt - (0.100000001490116119384765625f * tileRidge));
                    capLying = clamp(lerp(0.4199999868869781494140625f * roofDust, 1.0f, roofBlanket), 0.0f, 1.0f);
                }
                else
                {
                    if (amount <= 0.001000000047497451305389404296875f)
                    {
                        isFoliage = 0.0f;
                        settle = 0.0f;
                    }
                    else
                    {
                        bool _7375 = (selfFol < 0.1500000059604644775390625f) && (workLum > 0.07999999821186065673828125f);
                        bool _7381;
                        if (_7375)
                        {
                            _7381 = workSrc.z > 0.07999999821186065673828125f;
                        }
                        else
                        {
                            _7381 = _7375;
                        }
                        bool _7390;
                        if (_7381)
                        {
                            _7390 = workSrc.z > (0.680000007152557373046875f * workSrc.y);
                        }
                        else
                        {
                            _7390 = _7381;
                        }
                        bool blossomCand = _7390;
                        bool _7396 = (selfFol < 0.1500000059604644775390625f) && (workLum < 0.02500000037252902984619140625f);
                        bool _7408;
                        if (_7396)
                        {
                            _7408 = workSrc.y > (1.2000000476837158203125f * max(workSrc.x, workSrc.z));
                        }
                        else
                        {
                            _7408 = _7396;
                        }
                        bool darkCreviceCand = _7408;
                        if (((smoothVertWall && (selfFol <= 0.07999999821186065673828125f)) && (!blossomCand)) && (!darkCreviceCand))
                        {
                            isFoliage = 0.0f;
                            settle = 0.0f;
                        }
                        else
                        {
                            float3 p_1 = centre.xyz;
                            float sc = max(ambient_view.z, 0.25f);
                            float wSum = 0.3499999940395355224609375f;
                            float folW = 0.3499999940395355224609375f * smoothstep(0.0500000007450580596923828125f, 0.25f, selfFol);
                            float mxSum = 0.0f;
                            float mySum = 0.0f;
                            float mzSum = 0.3499999940395355224609375f * p_1.z;
                            float greenNbr = selfFol;
                            float greenW = 1.0f;
                            float rawFolNbr = selfFol;
                            float rawFolW = 1.0f;
                            float tightGreen = 0.0f;
                            float tightW = 0.0f;
                            float dw;
                            float _7634;
                            float4 tapData[14];
                            for (int i_3 = 0; i_3 < 14; i_3++)
                            {
                                float2 qPx = floor(clamp(pixel + (_7484[i_3].xy * sc), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                float2 param_95 = qPx;
                                float4 q = positionAt(param_95);
                                if (q.w < 0.25f)
                                {
                                    float2 dxy = q.xy - p_1.xy;
                                    float dist = length(dxy);
                                    float3 param_96 = source.Load(int3(int2(qPx), 0)).xyz;
                                    float3 qCol = unlitOutdoor(param_96);
                                    float3 param_97 = qCol;
                                    float qFol = foliageOf(param_97);
                                    float qBlos = smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, qCol.z) * smoothstep(0.680000007152557373046875f, 0.920000016689300537109375f, qCol.z / max(qCol.y, 0.0199999995529651641845703125f));
                                    float qPlant = max(qFol, 0.60000002384185791015625f * qBlos);
                                    float fw = _7484[i_3].z * (1.0f - smoothstep(12.0f, 22.0f, abs(q.z - p_1.z)));
                                    rawFolNbr += (qFol * fw);
                                    rawFolW += fw;
                                    if (i_3 < 4)
                                    {
                                        float tw = _7484[i_3].z * (1.0f - smoothstep(10.0f, 18.0f, abs(q.z - p_1.z)));
                                        tightGreen += (qFol * tw);
                                        tightW += tw;
                                    }
                                    if (selfFol >= 0.1500000059604644775390625f)
                                    {
                                        dw = (1.0f - smoothstep(20.0f, 42.0f, abs(q.z - p_1.z))) * smoothstep(0.0599999986588954925537109375f, 0.300000011920928955078125f, qPlant);
                                    }
                                    else
                                    {
                                        if (blossomCand || darkCreviceCand)
                                        {
                                            dw = (1.0f - smoothstep(14.0f, 28.0f, abs(q.z - p_1.z))) * smoothstep(0.0599999986588954925537109375f, 0.300000011920928955078125f, qPlant);
                                        }
                                        else
                                        {
                                            if (qFol > 0.3499999940395355224609375f)
                                            {
                                                _7634 = 0.0f;
                                            }
                                            else
                                            {
                                                _7634 = 1.0f - smoothstep((1.7999999523162841796875f * dist) + 3.0f, (2.2000000476837158203125f * dist) + 6.0f, abs(q.z - p_1.z));
                                            }
                                            dw = _7634;
                                            if (dw > 9.9999997473787516355514526367188e-05f)
                                            {
                                                float2 mPx_4 = floor(clamp((pixel + qPx) * 0.5f, 0.0f.xx, maxIdx)) + 0.5f.xx;
                                                float2 param_98 = mPx_4;
                                                float4 qm_4 = positionAt(param_98);
                                                bool _7673 = qm_4.w >= 0.25f;
                                                bool _7692;
                                                if (!_7673)
                                                {
                                                    _7692 = abs(qm_4.z - (0.5f * (p_1.z + q.z))) >= ((1.7999999523162841796875f * (0.5f * dist)) + 5.0f);
                                                }
                                                else
                                                {
                                                    _7692 = _7673;
                                                }
                                                bool _7707;
                                                if (!_7692)
                                                {
                                                    float3 param_99 = source.Load(int3(int2(mPx_4), 0)).xyz;
                                                    float3 param_100 = unlitOutdoor(param_99);
                                                    _7707 = foliageOf(param_100) > 0.3499999940395355224609375f;
                                                }
                                                else
                                                {
                                                    _7707 = _7692;
                                                }
                                                if (_7707)
                                                {
                                                    dw = 0.0f;
                                                }
                                            }
                                        }
                                    }
                                    float wt = _7484[i_3].z * dw;
                                    if (wt > 9.9999997473787516355514526367188e-05f)
                                    {
                                        wSum += wt;
                                        folW += (wt * smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, qPlant));
                                        mxSum += (wt * dxy.x);
                                        mySum += (wt * dxy.y);
                                        mzSum += (wt * q.z);
                                        greenNbr += (qFol * wt);
                                        greenW += wt;
                                        tapData[i_3] = float4(dxy.x, dxy.y, q.z, wt);
                                    }
                                    else
                                    {
                                        tapData[i_3] = 0.0f.xxxx;
                                    }
                                }
                                else
                                {
                                    tapData[i_3] = 0.0f.xxxx;
                                }
                            }
                            float mx = mxSum / wSum;
                            float my = mySum / wSum;
                            float zSmooth = mzSum / wSum;
                            float sxx = (0.3499999940395355224609375f * mx) * mx;
                            float syy = (0.3499999940395355224609375f * my) * my;
                            float sxy = (0.3499999940395355224609375f * mx) * my;
                            float sxz = ((-0.3499999940395355224609375f) * mx) * (p_1.z - zSmooth);
                            float syz = ((-0.3499999940395355224609375f) * my) * (p_1.z - zSmooth);
                            for (int i_4 = 0; i_4 < 14; i_4++)
                            {
                                float wt_1 = tapData[i_4].w;
                                if (wt_1 > 0.0f)
                                {
                                    float dx_1 = tapData[i_4].x - mx;
                                    float dy_1 = tapData[i_4].y - my;
                                    float dz = tapData[i_4].z - zSmooth;
                                    sxx += ((wt_1 * dx_1) * dx_1);
                                    syy += ((wt_1 * dy_1) * dy_1);
                                    sxy += ((wt_1 * dx_1) * dy_1);
                                    sxz += ((wt_1 * dx_1) * dz);
                                    syz += ((wt_1 * dy_1) * dz);
                                }
                            }
                            float det = (sxx * syy) - (sxy * sxy);
                            float gx_m = 0.0f;
                            float gy_m = 0.0f;
                            float facMacro = 0.0f;
                            float planeErr = 0.0f;
                            if (det > 32.0f)
                            {
                                gx_m = ((syy * sxz) - (sxy * syz)) / det;
                                gy_m = ((sxx * syz) - (sxy * sxz)) / det;
                                float3 nm = normalize(float3(-gx_m, -gy_m, 1.0f));
                                facMacro = clamp(dot(nm, float3(0.0f, -0.866025388240814208984375f, 0.5f)), 0.0f, 1.0f);
                                float errSum = 0.0f;
                                float errW = 0.0f;
                                for (int i_5 = 0; i_5 < 14; i_5++)
                                {
                                    float wt_2 = tapData[i_5].w;
                                    if (wt_2 > 0.0f)
                                    {
                                        float pred = (zSmooth + (gx_m * (tapData[i_5].x - mx))) + (gy_m * (tapData[i_5].y - my));
                                        errSum += (wt_2 * abs(tapData[i_5].z - pred));
                                        errW += wt_2;
                                    }
                                }
                                float _7989;
                                if (errW > 9.9999997473787516355514526367188e-05f)
                                {
                                    _7989 = errSum / errW;
                                }
                                else
                                {
                                    _7989 = 0.0f;
                                }
                                planeErr = _7989;
                            }
                            float greenLocal = greenNbr / max(greenW, 9.9999997473787516355514526367188e-05f);
                            float _8005;
                            if (tightW > 9.9999997473787516355514526367188e-05f)
                            {
                                _8005 = tightGreen / tightW;
                            }
                            else
                            {
                                _8005 = 0.0f;
                            }
                            float tg = _8005;
                            float selfFoliage = smoothstep(0.07999999821186065673828125f, 0.2800000011920928955078125f, selfFol);
                            float blossom = ((smoothstep(0.07999999821186065673828125f, 0.180000007152557373046875f, workLum) * smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, workSrc.z)) * smoothstep(0.680000007152557373046875f, 0.920000016689300537109375f, workSrc.z / max(workSrc.y, 0.0199999995529651641845703125f))) * smoothstep(0.5f, 0.800000011920928955078125f, tg);
                            float _8036;
                            if (darkCreviceCand)
                            {
                                _8036 = smoothstep(0.579999983310699462890625f, 0.819999992847442626953125f, tg) * smoothstep(2.599999904632568359375f, 3.599999904632568359375f, tightW);
                            }
                            else
                            {
                                _8036 = 0.0f;
                            }
                            float darkCrevice = _8036;
                            isFoliage = max(selfFoliage, max(blossom, darkCrevice));
                            organic = (isFoliage * smoothstep(0.23999999463558197021484375f, 0.4799999892711639404296875f, greenLocal)) * smoothstep(0.949999988079071044921875f, 1.85000002384185791015625f, planeErr);
                            float _8063;
                            if (det > 32.0f)
                            {
                                _8063 = smoothstep(1.2999999523162841796875f, 0.449999988079071044921875f, planeErr);
                            }
                            else
                            {
                                _8063 = 0.0f;
                            }
                            float planarFactor = _8063;
                            float solidSupport = smoothstep(2.2000000476837158203125f, 4.599999904632568359375f, wSum) * smoothstep(28.0f, 96.0f, det);
                            float nearFolFrac = rawFolNbr / max(rawFolW, 9.9999997473787516355514526367188e-05f);
                            float notBushRim = lerp(1.0f, 1.0f - (smoothstep(0.14000000059604644775390625f, 0.36000001430511474609375f, nearFolFrac) * (1.0f - isFoliage)), smoothstep(0.0500000007450580596923828125f, 0.180000007152557373046875f, relZ));
                            float solidFacing = max(lerp(facing, facMacro, 0.64999997615814208984375f * planarFactor), facMacro * planarFactor);
                            bool _8105 = organic > 9.9999997473787516355514526367188e-05f;
                            bool _8117;
                            if (!_8105)
                            {
                                _8117 = ((solidFacing > 0.540000021457672119140625f) && (solidSupport > 9.9999997473787516355514526367188e-05f)) && (notBushRim > 9.9999997473787516355514526367188e-05f);
                            }
                            else
                            {
                                _8117 = _8105;
                            }
                            bool needUpTaps = _8117;
                            float topClear = 0.0f;
                            float overhang = 0.0f;
                            if (needUpTaps)
                            {
                                for (int i_6 = 0; i_6 < 9; i_6++)
                                {
                                    float2 qPx_1 = floor(clamp(pixel + (_8149[i_6].xy * sc), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                    float2 param_101 = qPx_1;
                                    float4 q_1 = positionAt(param_101);
                                    float distY = max(p_1.y - q_1.y, 1.0f);
                                    float openW = max(step(0.25f, q_1.w), smoothstep(18.0f, 36.0f, zSmooth - q_1.z));
                                    float slopeOpen = smoothstep(-0.2199999988079071044921875f, 0.519999980926513671875f, (zSmooth - q_1.z) / distY);
                                    float overT = (1.0f - openW) * smoothstep(0.1599999964237213134765625f, 0.85000002384185791015625f, (q_1.z - zSmooth) / distY);
                                    float wt_3 = _8149[i_6].z;
                                    topClear += ((openW + ((1.0f - openW) * slopeOpen)) * wt_3);
                                    overhang += (overT * wt_3);
                                }
                            }
                            float settleSolid = ((smoothstep(0.540000021457672119140625f, 0.839999973773956298828125f, solidFacing) * solidSupport) * notBushRim) * (1.0f - smoothstep(0.2800000011920928955078125f, 0.550000011920928955078125f, overhang));
                            float settleFoliage = 0.0f;
                            if (organic > 9.9999997473787516355514526367188e-05f)
                            {
                                float2 param_102 = centre.xy;
                                float param_103 = zSmooth / 27.7128124237060546875f;
                                bool param_104 = false;
                                float2 param_105 = ambient_frame.xy;
                                float3 hereSm = lotPoint(param_102, param_103, param_104, param_105);
                                float2 param_106 = hereSm.xy;
                                float2 lotSm = lotSource(param_106);
                                float edgeSupport = smoothstep(1.60000002384185791015625f, 5.19999980926513671875f, folW);
                                float leafSoft = smoothstep(0.014999999664723873138427734375f, 0.12999999523162841796875f, workLum);
                                float2 param_107 = (lotSm * 1.39999997615814208984375f) + float2(hereSm.z * 1.10000002384185791015625f, (-hereSm.z) * 0.89999997615814208984375f);
                                float pillowNoise = valueNoise(param_107);
                                float dome = (facMacro * 0.4600000083446502685546875f) + (topClear * 0.540000021457672119140625f);
                                pillowField = ((dome * (1.0f - smoothstep(0.20000000298023223876953125f, 0.579999983310699462890625f, overhang))) + ((pillowNoise - 0.5f) * 0.07999999821186065673828125f)) + ((leafSoft - 0.449999988079071044921875f) * 0.0500000007450580596923828125f);
                                float folAmt = max(0.0f, amount * (1.0f - (0.300000011920928955078125f * covered)));
                                float snowGrow = clamp(folAmt / 1.14999997615814208984375f, 0.0f, 1.0f);
                                settleFoliage = smoothstep(0.540000021457672119140625f - (0.180000007152557373046875f * snowGrow), 0.86000001430511474609375f - (0.100000001490116119384765625f * snowGrow), pillowField) * edgeSupport;
                                if (organic > 0.00999999977648258209228515625f)
                                {
                                    capLot = lerp(lot, lotSm, organic.xx);
                                    float2 param_108 = capLot;
                                    capCrust = snowCrust(param_108);
                                    float folDust = smoothstep(0.014999999664723873138427734375f, 0.2800000011920928955078125f, folAmt);
                                    float folBlanket = smoothstep(0.20000000298023223876953125f, 0.680000007152557373046875f, folAmt);
                                    float folLying = clamp(lerp(0.4600000083446502685546875f * folDust, 1.0f, folBlanket), 0.0f, 1.0f);
                                    capLying = lerp(lying, folLying, organic);
                                }
                            }
                            settle = lerp(settleSolid, settleFoliage, organic) * (1.0f - poolWater);
                        }
                    }
                }
            }
            float wallBlock = 0.0f;
            if ((((!ground) && mapped) && (!onRoof)) && (settle > 9.9999997473787516355514526367188e-05f))
            {
                int storiesN = indoorStories();
                float solidWallR = lerp(0.119999997317790985107421875f, 0.4799999892711639404296875f, smoothstep(0.0599999986588954925537109375f, 0.2199999988079071044921875f, relZ));
                float wallR = (isFoliage > 0.25f) ? 0.10999999940395355224609375f : solidWallR;
                float2 param_109 = here.xy;
                float param_110 = here.z;
                float param_111 = wallR;
                wallBlock = nearIndoorWall(param_109, param_110, param_111);
                int maxCheckRow = min((storiesN - 1), max(1, int(floor(max(0.0f, relZ + 0.1500000059604644775390625f) / 2.9500000476837158203125f))));
                for (int r_1 = 0; (r_1 <= maxCheckRow) && (wallBlock < 0.25f); r_1++)
                {
                    float zr = (roofBase + (float(r_1) * 2.9500000476837158203125f)) + 0.100000001490116119384765625f;
                    float2 param_112 = here.xy;
                    float param_113 = zr;
                    float param_114 = wallR;
                    wallBlock = max(wallBlock, nearIndoorWall(param_112, param_113, param_114));
                    bool _8433 = isFoliage < 0.25f;
                    bool _8443;
                    if (_8433)
                    {
                        _8443 = relZ > ((float(r_1 + 1) * 2.9500000476837158203125f) - 0.1500000059604644775390625f);
                    }
                    else
                    {
                        _8443 = _8433;
                    }
                    if (_8443)
                    {
                        float2 wallXY = here.xy - (1.25f * max(0.0f, relZ - (float(r_1 + 1) * 2.9500000476837158203125f))).xx;
                        float3 param_115 = float3(wallXY, zr);
                        float2 param_116 = wallXY;
                        float param_117 = zr;
                        float param_118 = 0.519999980926513671875f;
                        wallBlock = max(wallBlock, max(indoors(param_115), nearIndoorWall(param_116, param_117, param_118)));
                    }
                }
            }
            settle *= (1.0f - smoothstep(0.0199999995529651641845703125f, 0.25f, wallBlock));
            float _8484;
            if (onRoof)
            {
                _8484 = lerp(0.87999999523162841796875f, 0.939999997615814208984375f, smoothstep(0.5f, 1.0499999523162841796875f, amount));
            }
            else
            {
                _8484 = lerp(0.87999999523162841796875f, 0.939999997615814208984375f, organic);
            }
            float capAlpha = _8484;
            float _8496;
            if (ground)
            {
                _8496 = capLying * winterOutdoor;
            }
            else
            {
                _8496 = clamp(((capLying * settle) * winterOutdoor) * capAlpha, 0.0f, 1.0f);
            }
            float cover = _8496;
            if (cover > 9.9999997473787516355514526367188e-05f)
            {
                float2 param_119 = (capLot * 0.2599999904632568359375f) + 9.0f.xx;
                float swell = valueNoise(param_119);
                float capShade = ((1.0f - capCrust) * lerp(0.0900000035762786865234375f, 0.039999999105930328369140625f, deep)) + ((1.0f - smoothstep(0.20000000298023223876953125f, 0.800000011920928955078125f, swell)) * 0.0900000035762786865234375f);
                float3 snow = lerp(float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), clamp(capShade, 0.0f, 0.300000011920928955078125f).xxx);
                float _8541;
                if (ground)
                {
                    _8541 = workLum;
                }
                else
                {
                    _8541 = max(workLum, 0.1599999964237213134765625f);
                }
                float objUnder = _8541;
                snow *= (1.0f + ((0.2800000011920928955078125f * (1.0f - (0.699999988079071044921875f * deep))) * (objUnder - 0.2199999988079071044921875f)));
                if (((!ground) && (!onRoof)) && (organic > 0.00999999977648258209228515625f))
                {
                    float pillowTop = smoothstep(0.4199999868869781494140625f, 0.819999992847442626953125f, pillowField);
                    float orgShade = clamp(((1.0f - pillowTop) * 0.4799999892711639404296875f) + ((1.0f - capCrust) * 0.0599999986588954925537109375f), 0.0f, 0.519999980926513671875f);
                    float3 snowOrg = lerp(float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), orgShade.xxx) * (0.959999978542327880859375f + (0.07999999821186065673828125f * smoothstep(0.014999999664723873138427734375f, 0.12999999523162841796875f, workLum)));
                    snow = lerp(snow, snowOrg, organic.xxx);
                }
                float daySun = max(0.0f, 1.0f - ambient_weather.w);
                float2 param_120 = capLot * 24.0f;
                float2 param_121 = (capLot * 41.0f) + 31.700000762939453125f.xx;
                float glint = smoothstep(0.680000007152557373046875f, 0.939999997615814208984375f, valueNoise(param_120) * valueNoise(param_121)) * daySun;
                snow += ((float3(0.0199999995529651641845703125f, 0.0240000002086162567138671875f, 0.034000001847743988037109375f) * glint) * winterOutdoor);
                float3 param_122 = dull;
                float3 param_123 = snow;
                float param_124 = cover;
                result = mixPerceptual(param_122, param_123, param_124);
            }
            else
            {
                result = dull;
            }
            if (poolWater > 0.00999999977648258209228515625f)
            {
                float coolT = smoothstep(0.0f, 0.4000000059604644775390625f, amount) * winterOutdoor;
                float3 param_125 = workSrc;
                float3 param_126 = float3(0.20000000298023223876953125f, 0.37999999523162841796875f, 0.540000021457672119140625f);
                float3 coldPool = lerp(workSrc, recolor(param_125, param_126), (0.3400000035762786865234375f * coolT).xxx);
                float2 param_127 = here.xy;
                int2 param_128 = sfSize;
                bool param_129 = false;
                float4 param_130;
                float4 param_131;
                sampleSnowFields(param_127, param_128, param_129, param_130, param_131);
                float4 sf0Pool = param_130;
                float4 sf1Pool = param_131;
                float rimBank = sf0Pool.y;
                float iceFreeze = smoothstep(0.319999992847442626953125f - (0.100000001490116119384765625f * rimBank), 1.0499999523162841796875f - (0.1500000059604644775390625f * rimBank), amount * (1.0f - (0.25f * covered))) * winterOutdoor;
                float3 iceCol = lerp(float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), (0.550000011920928955078125f + (0.25f * capCrust)).xxx) * clamp(0.7200000286102294921875f + (0.550000011920928955078125f * workLum), 0.680000007152557373046875f, 1.0499999523162841796875f);
                float3 icedPool = lerp(coldPool, iceCol, (iceFreeze * (0.4199999868869781494140625f + (0.2599999904632568359375f * rimBank))).xxx);
                result = lerp(result, icedPool, poolWater.xxx);
            }
            if ((!ground) && hasPartialSprite)
            {
                float3 B_win = spriteB;
                bool _8724;
                if (mapped)
                {
                    _8724 = groundMap.Load(int3(ip, 0)).x < 1.0f;
                }
                else
                {
                    _8724 = mapped;
                }
                bool _8745;
                if (_8724)
                {
                    float3 param_132 = spriteB;
                    bool _8730 = greenOf(param_132) > 0.0500000007450580596923828125f;
                    bool _8744;
                    if (!_8730)
                    {
                        bool _8735 = vacLot > 0.5f;
                        bool _8743;
                        if (_8735)
                        {
                            _8743 = spriteB.z > spriteB.x;
                        }
                        else
                        {
                            _8743 = _8735;
                        }
                        _8744 = _8743;
                    }
                    else
                    {
                        _8744 = _8730;
                    }
                    _8745 = _8744;
                }
                else
                {
                    _8745 = _8724;
                }
                if (_8745)
                {
                    float gKey = ((0.62000000476837158203125f - groundMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
                    float2 param_133 = centre.xy;
                    float param_134 = gKey;
                    bool param_135 = true;
                    float2 param_136 = ambient_frame.xy;
                    float3 hereG = lotPoint(param_133, param_134, param_135, param_136);
                    float3 param_137 = hereG;
                    float3 param_138 = hereG;
                    float gWinOut = min(1.0f - indoors(param_137), surfaceSkyExposure(param_138));
                    if (gWinOut > 0.0f)
                    {
                        float2 param_139 = hereG.xy;
                        float2 gLot = lotSource(param_139);
                        float2 param_140 = hereG.xy;
                        float gOver = smoothstep(0.300000011920928955078125f, 0.89999997615814208984375f, topAt(param_140) - hereG.z);
                        float3 param_141 = spriteB;
                        float2 param_142 = hereG.xy;
                        float param_143 = 1.0f;
                        float param_144 = vacLot;
                        int2 param_145 = sfSize;
                        float param_146;
                        float param_147;
                        float param_148;
                        float param_149;
                        float param_150;
                        float param_151;
                        evalGroundTerms(param_141, param_142, param_143, param_144, param_145, param_146, param_147, param_148, param_149, param_150, param_151);
                        float gVacSnow = param_146;
                        float gEarth = param_147;
                        float gWear = param_148;
                        float gGrn = param_149;
                        float gLum = param_150;
                        float gWTile = param_151;
                        float2 param_152 = gLot;
                        float3 param_153 = spriteB;
                        float3 param_154 = hereG;
                        float2 param_155 = gLot;
                        float param_156 = gLum;
                        float param_157 = gGrn;
                        float param_158 = snowCrust(param_152);
                        float param_159 = gVacSnow;
                        float param_160 = gOver;
                        bool param_161 = true;
                        float param_162 = amount;
                        float param_163 = gWTile;
                        float3 gDull = winterDullColor(param_153, param_154, param_155, param_156, param_157, param_158, param_159, param_160, param_161, param_162, param_163);
                        float3 param_164 = spriteB;
                        float3 param_165 = gDull;
                        float param_166 = gLum;
                        float3 param_167 = hereG;
                        float param_168 = hereG.z;
                        float param_169 = 0.0f;
                        float param_170 = amount;
                        float param_171 = deep;
                        float param_172 = gEarth;
                        float param_173 = gWear;
                        float param_174 = gVacSnow;
                        bool param_175 = true;
                        int2 param_176 = sfSize;
                        float param_177;
                        float param_178;
                        float param_179;
                        float3 _8884 = marchSnowDrift(param_164, param_165, param_166, param_167, param_168, param_169, param_170, param_171, param_172, param_173, param_174, param_175, param_176, param_177, param_178, param_179);
                        float gEdge = param_177;
                        float gHitT = param_178;
                        float gHitS = param_179;
                        float3 gMarch = _8884;
                        B_win = lerp(spriteB, gMarch, gWinOut.xxx);
                    }
                }
                result = (result * sp.w) + (B_win * (1.0f - sp.w));
            }
            if (!ground)
            {
                if (!hasClampedBaseG)
                {
                    float2 param_180 = here.xy;
                    float param_181 = ambient_contact.w;
                    float2 param_182 = here.xy;
                    float param_183 = terrainBaseClamped(param_180, param_181);
                    clampedBaseG = terrainBaseAt(param_182, param_183);
                    hasClampedBaseG = true;
                }
                float _8925;
                if (mapped)
                {
                    _8925 = max(0.0f, here.z - clampedBaseG);
                }
                else
                {
                    _8925 = 1.0f;
                }
                float h0Cap = _8925;
                float roofW = ((onRoof && (workGreen < 0.3499999940395355224609375f)) && (cover > 0.0500000007450580596923828125f)) ? cover : 0.0f;
                lift = float4(isFoliage, h0Cap, -max(cover, 0.001000000047497451305389404296875f), roofW);
            }
        }
        else
        {
            result = dull;
        }
        if ((mapped && (!sim)) && (poolWater < 0.5f))
        {
            float base = here.z;
            if (!ground)
            {
                if (!hasClampedBaseG)
                {
                    float2 param_184 = pixel;
                    float terrain = groundAt(param_184);
                    float _8981;
                    if (terrain > (-10000.0f))
                    {
                        float2 param_185 = centre.xy;
                        float param_186 = terrain / 27.7128124237060546875f;
                        bool param_187 = true;
                        float2 param_188 = ambient_frame.xy;
                        _8981 = lotPoint(param_185, param_186, param_187, param_188).z;
                    }
                    else
                    {
                        float2 param_189 = here.xy;
                        float param_190 = ambient_contact.w;
                        _8981 = terrainBaseClamped(param_189, param_190);
                    }
                    float fallbackBase = _8981;
                    float2 param_191 = here.xy;
                    float param_192 = fallbackBase;
                    clampedBaseG = terrainBaseAt(param_191, param_192);
                    hasClampedBaseG = true;
                }
                base = clampedBaseG;
            }
            float _9015;
            if (ground)
            {
                _9015 = 0.0f;
            }
            else
            {
                _9015 = max(0.0f, here.z - base);
            }
            float h0 = _9015;
            float3 param_193 = workSrc;
            float3 param_194 = result;
            float param_195 = workLum;
            float3 param_196 = here;
            float param_197 = base;
            float param_198 = h0;
            float param_199 = amount;
            float param_200 = deep;
            float param_201 = earthMask;
            float param_202 = terrainWear;
            float param_203 = isVacSnowLot;
            bool param_204 = ground;
            int2 param_205 = sfSize;
            float param_206;
            float param_207;
            float param_208;
            float3 _9057 = marchSnowDrift(param_193, param_194, param_195, param_196, param_197, param_198, param_199, param_200, param_201, param_202, param_203, param_204, param_205, param_206, param_207, param_208);
            float mEdge = param_206;
            float mHitT = param_207;
            float mHitS = param_208;
            result = _9057;
            if ((mEdge > 0.85000002384185791015625f) && (mHitS > 0.0320000015199184417724609375f))
            {
                lift = float4(mHitT, (base + mHitS) - here.z, 1.0f, 0.0f);
            }
            else
            {
                if (ground && hasPartialSprite)
                {
                    lift = float4(1.0f, 0.0f, 0.0f, 0.0f);
                }
            }
        }
        else
        {
            if ((((!mapped) && ground) && hasPartialSprite) && (!sim))
            {
                lift = float4(1.0f, 0.0f, 0.0f, 0.0f);
            }
        }
    }
    else
    {
        float3 _9099 = abs(result - src);
        if (all(bool3(_9099.x < 9.9999997473787516355514526367188e-05f.xxx.x, _9099.y < 9.9999997473787516355514526367188e-05f.xxx.y, _9099.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
        {
            color = orig;
            return;
        }
    }
    if ((ambient_params.y < 0.00999999977648258209228515625f) && (skyExposed > 0.001000000047497451305389404296875f))
    {
        float overcastDim = (1.0f - (0.2199999988079071044921875f * clamp(ambient_clouds.x, 0.0f, 1.0f))) - (0.100000001490116119384765625f * clamp(ambient_weather.x, 0.0f, 1.0f));
        result *= lerp(1.0f, overcastDim, skyExposed);
    }
    float3 _9134 = abs(result - src);
    if (all(bool3(_9134.x < 9.9999997473787516355514526367188e-05f.xxx.x, _9134.y < 9.9999997473787516355514526367188e-05f.xxx.y, _9134.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
    {
        color = orig;
        return;
    }
    float3 param_209 = result;
    color = float4(litOutdoor(param_209), 1.0f);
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
