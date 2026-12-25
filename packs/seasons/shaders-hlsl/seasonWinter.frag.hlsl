static const float2 _2492[4] = { float2(1.0f, 0.0f), float2(-1.0f, 0.0f), float2(0.0f, 1.0f), float2(0.0f, -1.0f) };
static const float2 _6160[12] = { float2(1.0f, 0.0f), 0.707106769084930419921875f.xx, float2(0.0f, 1.0f), float2(-0.707106769084930419921875f, 0.707106769084930419921875f), float2(-1.0f, 0.0f), (-0.707106769084930419921875f).xx, float2(0.0f, -1.0f), float2(0.707106769084930419921875f, -0.707106769084930419921875f), float2(0.89442718029022216796875f, 0.447213590145111083984375f), float2(0.89442718029022216796875f, -0.447213590145111083984375f), float2(-0.89442718029022216796875f, 0.447213590145111083984375f), float2(-0.89442718029022216796875f, -0.447213590145111083984375f) };
static const float3 _7580[14] = { float3(-3.5f, -2.5f, 1.0f), float3(3.5f, -2.5f, 1.0f), float3(-3.5f, 2.5f, 1.0f), float3(3.5f, 2.5f, 1.0f), float3(0.0f, -6.5f, 1.2999999523162841796875f), float3(0.0f, 6.5f, 1.2999999523162841796875f), float3(-6.5f, 0.0f, 1.0f), float3(6.5f, 0.0f, 1.0f), float3(-9.5f, -6.5f, 0.800000011920928955078125f), float3(9.5f, -6.5f, 0.800000011920928955078125f), float3(-9.5f, 6.5f, 0.800000011920928955078125f), float3(9.5f, 6.5f, 0.800000011920928955078125f), float3(0.0f, -12.5f, 0.75f), float3(0.0f, 12.5f, 0.75f) };
static const float3 _8252[9] = { float3(0.0f, -4.5f, 0.1599999964237213134765625f), float3(-3.5f, -5.5f, 0.119999997317790985107421875f), float3(3.5f, -5.5f, 0.119999997317790985107421875f), float3(0.0f, -9.5f, 0.180000007152557373046875f), float3(-5.5f, -10.5f, 0.10999999940395355224609375f), float3(5.5f, -10.5f, 0.10999999940395355224609375f), float3(0.0f, -15.5f, 0.100000001490116119384765625f), float3(-4.5f, -15.5f, 0.0500000007450580596923828125f), float3(4.5f, -15.5f, 0.0500000007450580596923828125f) };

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
    int _473;
    if ((orient & 1) == 0)
    {
        _473 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _473 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _473;
    int margin = int(ambient_frame.w + 0.5f);
    int _495;
    if (hTiles > 0)
    {
        _495 = hTiles + (2 * margin);
    }
    else
    {
        _495 = size.x;
    }
    return _495;
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _533 = (row < 0) || (row >= stories);
    bool _540;
    if (!_533)
    {
        _540 = at.x < 0;
    }
    else
    {
        _540 = _533;
    }
    bool _547;
    if (!_540)
    {
        _547 = at.y < 0;
    }
    else
    {
        _547 = _540;
    }
    bool _556;
    if (!_547)
    {
        _556 = at.x >= size.x;
    }
    else
    {
        _556 = _547;
    }
    bool _564;
    if (!_556)
    {
        _564 = at.y >= bandH;
    }
    else
    {
        _564 = _556;
    }
    if (_564)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _575 = band < 0;
    bool _586;
    if (!_575)
    {
        _586 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _586 = _575;
    }
    if (_586)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

float indoors(float3 lot)
{
    uint _612_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _612_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _665;
    float _678;
    float2 _792;
    float2 _800;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _665 = f.x;
        }
        else
        {
            _665 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _678 = f.y;
        }
        else
        {
            _678 = 1.0f - f.y;
        }
        float weight = _665 * _678;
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
            _792 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _800 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _810 = (part == 3).xx;
                _800 = float2(_810.x ? (-1.0f).xx.x : 1.0f.xx.x, _810.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _792 = _800;
        }
        float2 toward = _792;
        sum += (weight * smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((lot.xy + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward)));
    }
    return sum;
}

float architecturalExposure(float3 _point)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _947;
    if (orientation == 1)
    {
        _947 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _961;
        if (orientation == 2)
        {
            _961 = size - _point.xy;
        }
        else
        {
            float2 _971;
            if (orientation == 3)
            {
                _971 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _971 = _point.xy;
            }
            _961 = _971;
        }
        _947 = _961;
    }
    float2 source_1 = _947;
    bool _991 = any(bool2(source_1.x < 0.0f.xx.x, source_1.y < 0.0f.xx.y));
    bool _999;
    if (!_991)
    {
        _999 = any(bool2(source_1.x >= size.x, source_1.y >= size.y));
    }
    else
    {
        _999 = _991;
    }
    if (_999)
    {
        return 1.0f;
    }
    uint _1007_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1007_dummy_parameter));
    bool _1014 = mapSize.y >= (mapSize.x * 2);
    bool _1020;
    if (_1014)
    {
        _1020 = mapSize.x > 1;
    }
    else
    {
        _1020 = _1014;
    }
    bool hasBand1 = _1020;
    int2 _1023;
    if (hasBand1)
    {
        _1023 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1023 = mapSize;
    }
    int2 baseSize = _1023;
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
    uint _1616_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1616_dummy_parameter));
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
    float2 _1723;
    if (part == 1)
    {
        _1723 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _1729;
        if (part == 2)
        {
            _1729 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _1735 = (part == 3).xx;
            _1729 = float2(_1735.x ? (-1.0f).xx.x : 1.0f.xx.x, _1735.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _1723 = _1729;
    }
    float2 toward = _1723;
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
    float2 _894;
    if (orientation == 1)
    {
        _894 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _908;
        if (orientation == 2)
        {
            _908 = size - camera;
        }
        else
        {
            float2 _917;
            if (orientation == 3)
            {
                _917 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _917 = camera;
            }
            _908 = _917;
        }
        _894 = _908;
    }
    return _894;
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
    uint _1852_dummy_parameter;
    int2 sSize = int2(spvTextureSize(surMask, uint(0), _1852_dummy_parameter));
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
        float _1929;
        float _1942;
        float _1957;
        float _1970;
        float _1985;
        float _1998;
        for (int i = 0; i < 4; i++)
        {
            int2 at = clamp(base + int2(i & 1, i >> 1), int2(0, 0), sSize - int2(1, 1));
            int code = int((surMask.Load(int3(at, 0)).x * 255.0f) + 0.5f);
            if ((i & 1) == 1)
            {
                _1929 = fp.x;
            }
            else
            {
                _1929 = 1.0f - fp.x;
            }
            if ((i >> 1) == 1)
            {
                _1942 = fp.y;
            }
            else
            {
                _1942 = 1.0f - fp.y;
            }
            float wp = _1929 * _1942;
            if ((i & 1) == 1)
            {
                _1957 = fc.x;
            }
            else
            {
                _1957 = 1.0f - fc.x;
            }
            if ((i >> 1) == 1)
            {
                _1970 = fc.y;
            }
            else
            {
                _1970 = 1.0f - fc.y;
            }
            float wc = _1957 * _1970;
            if ((i & 1) == 1)
            {
                _1985 = fracCell.x;
            }
            else
            {
                _1985 = 1.0f - fracCell.x;
            }
            if ((i >> 1) == 1)
            {
                _1998 = fracCell.y;
            }
            else
            {
                _1998 = 1.0f - fracCell.y;
            }
            float ww = _1985 * _1998;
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
    uint _1810_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _1810_dummy_parameter)));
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
    bool _3113 = isGroundF > 0.5f;
    bool _3119;
    if (_3113)
    {
        _3119 = sfSize.x > 4;
    }
    else
    {
        _3119 = _3113;
    }
    if (_3119)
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
    float _3153;
    if ((((isGroundF > 0.5f) && (pavedHere < 0.3499999940395355224609375f)) && (cementHere < 0.3499999940395355224609375f)) && (waterHere < 0.100000001490116119384765625f))
    {
        _3153 = smoothstep(0.319999992847442626953125f, 0.519999980926513671875f, c.z) * smoothstep(0.00999999977648258209228515625f, 0.0500000007450580596923828125f, c.z - c.x);
    }
    else
    {
        _3153 = 0.0f;
    }
    float vacSnowBlue = _3153;
    isVacSnowLot = clamp(max(vacLot, vacSnowBlue), 0.0f, 1.0f);
    float warmOverGreen = smoothstep(-0.00999999977648258209228515625f, 0.039999999105930328369140625f, (c.x - c.y) / max(c.x, 0.0500000007450580596923828125f));
    float vacWarmth = (c.x - c.z) / max(c.x + c.z, 0.0500000007450580596923828125f);
    float naturalEarth = max(greenOut, smoothstep(0.3400000035762786865234375f, 0.519999980926513671875f, vacWarmth)) * (1.0f - pondBlue);
    earthMask = (isGroundF * clamp(max(naturalEarth, isVacSnowLot * (1.0f - pondBlue)), 0.0f, 1.0f)) * (1.0f - cementHere);
    float _3228;
    if (((isGroundF > 0.5f) && (pavedHere < 0.3499999940395355224609375f)) && (pondBlue < 0.25f))
    {
        _3228 = (((warmOverGreen * smoothstep(0.014999999664723873138427734375f, 0.23999999463558197021484375f, vacWarmth)) * smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, c.x)) * isVacSnowLot) * (1.0f - cementHere);
    }
    else
    {
        _3228 = 0.0f;
    }
    float vacDirt = _3228;
    float _3259;
    if ((((isGroundF > 0.5f) && (pavedHere < 0.3499999940395355224609375f)) && (waterHere < 0.100000001490116119384765625f)) && (pondBlue < 0.25f))
    {
        _3259 = (((smoothstep(0.7599999904632568359375f, 1.12000000476837158203125f, c.x / max(c.y, 0.014999999664723873138427734375f)) * smoothstep(0.4199999868869781494140625f, 0.579999983310699462890625f, vacWarmth)) * smoothstep(0.014999999664723873138427734375f, 0.04500000178813934326171875f, max(c.x, c.y))) * (1.0f - isVacSnowLot)) * (1.0f - cementHere);
    }
    else
    {
        _3259 = 0.0f;
    }
    float homeWear = _3259;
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
        bool _2348 = sp.w > 0.0040000001899898052215576171875f;
        bool _2355;
        if (_2348)
        {
            _2355 = sp.w < 0.9900000095367431640625f;
        }
        else
        {
            _2355 = _2348;
        }
        if (_2355)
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
    bool _2409 = px.x < 0.5f;
    bool _2416;
    if (!_2409)
    {
        _2416 = px.y < 0.5f;
    }
    else
    {
        _2416 = _2409;
    }
    bool _2426;
    if (!_2416)
    {
        _2426 = px.x >= (ambient_extent.x - 0.5f);
    }
    else
    {
        _2426 = _2416;
    }
    bool _2436;
    if (!_2426)
    {
        _2436 = px.y >= (ambient_extent.y - 0.5f);
    }
    else
    {
        _2436 = _2426;
    }
    if (_2436)
    {
        return smoothstep(0.550000011920928955078125f, 0.89999997615814208984375f, wTile);
    }
    int2 maxI = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 ip0 = clamp(int2(floor(px)), int2(0, 0), maxI);
    uint _2460_dummy_parameter;
    bool hasSprite = int2(spvTextureSize(spriteMap, uint(0), _2460_dummy_parameter)).x > 4;
    if (depthMap.Load(int3(ip0, 0)).x < 1.0f)
    {
        float stepPx = max(2.0f, 3.0f * ambient_view.z);
        float acc = 0.0f;
        float wSum = 0.0f;
        for (int k = 0; k < 4; k++)
        {
            int2 np = clamp(int2(floor(px + (_2492[k] * stepPx))), int2(0, 0), maxI);
            if (depthMap.Load(int3(np, 0)).x >= 1.0f)
            {
                int2 param = np;
                int2 param_1 = maxI;
                bool param_2 = hasSprite;
                float _2519 = samplePondWaterTap(param, param_1, param_2);
                acc += _2519;
                wSum += 1.0f;
            }
        }
        float _2528;
        if (wSum > 0.0f)
        {
            _2528 = acc / wSum;
        }
        else
        {
            _2528 = smoothstep(0.550000011920928955078125f, 0.89999997615814208984375f, wTile);
        }
        return _2528;
    }
    float2 t = px - 0.5f.xx;
    int2 b = int2(floor(t));
    float2 f = t - float2(b);
    float sum = 0.0f;
    float _2575;
    float _2588;
    float _2606;
    for (int i = 0; i < 4; i++)
    {
        int2 cIdx = clamp(b + int2(i & 1, i >> 1), int2(0, 0), maxI);
        if ((i & 1) == 1)
        {
            _2575 = f.x;
        }
        else
        {
            _2575 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _2588 = f.y;
        }
        else
        {
            _2588 = 1.0f - f.y;
        }
        float w = _2575 * _2588;
        if (depthMap.Load(int3(cIdx, 0)).x >= 1.0f)
        {
            int2 param_3 = cIdx;
            int2 param_4 = maxI;
            bool param_5 = hasSprite;
            float _2615 = samplePondWaterTap(param_3, param_4, param_5);
            _2606 = _2615;
        }
        else
        {
            int2 param_6 = ip0;
            int2 param_7 = maxI;
            bool param_8 = hasSprite;
            float _2623 = samplePondWaterTap(param_6, param_7, param_8);
            _2606 = _2623;
        }
        float tap = _2606;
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
    bool3 _3637 = (isGround && (isVacSnowLot < 0.5f)).xxx;
    float3 targetHue = float3(_3637.x ? float3(0.310000002384185791015625f, 0.37999999523162841796875f, 0.2800000011920928955078125f).x : float3(0.300000011920928955078125f, 0.4199999868869781494140625f, 0.36000001430511474609375f).x, _3637.y ? float3(0.310000002384185791015625f, 0.37999999523162841796875f, 0.2800000011920928955078125f).y : float3(0.300000011920928955078125f, 0.4199999868869781494140625f, 0.36000001430511474609375f).y, _3637.z ? float3(0.310000002384185791015625f, 0.37999999523162841796875f, 0.2800000011920928955078125f).z : float3(0.300000011920928955078125f, 0.4199999868869781494140625f, 0.36000001430511474609375f).z);
    float3 param_44 = c;
    float3 param_45 = targetHue;
    return lerp(c, recolor(param_44, param_45), ((0.37999999523162841796875f * greenVal) * snowPresence).xxx);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _438;
    if (ground < 1.0f)
    {
        _438 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _438 = -100000.0f;
    }
    return _438;
}

float terrainBaseAt(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1162;
    if (orientation == 1)
    {
        _1162 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1176;
        if (orientation == 2)
        {
            _1176 = size - _point;
        }
        else
        {
            float2 _1185;
            if (orientation == 3)
            {
                _1185 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1185 = _point;
            }
            _1176 = _1185;
        }
        _1162 = _1176;
    }
    float2 source_1 = _1162;
    bool _1203 = any(bool2(source_1.x < 0.0f.xx.x, source_1.y < 0.0f.xx.y));
    bool _1211;
    if (!_1203)
    {
        _1211 = any(bool2(source_1.x >= size.x, source_1.y >= size.y));
    }
    else
    {
        _1211 = _1203;
    }
    if (_1211)
    {
        return fallback;
    }
    uint _1219_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1219_dummy_parameter));
    bool _1226 = mapSize.y >= (mapSize.x * 2);
    bool _1232;
    if (_1226)
    {
        _1232 = mapSize.x > 1;
    }
    else
    {
        _1232 = _1226;
    }
    int2 _1233;
    if (_1232)
    {
        _1233 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1233 = mapSize;
    }
    int2 baseSize = _1233;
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
    uint _513_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _513_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

float nearIndoorWall(float2 xy, float z, float radius)
{
    float w = 0.0f;
    float _2769;
    float _2779;
    for (int i = 0; i < 4; i++)
    {
        if (i == 0)
        {
            _2769 = 1.0f;
        }
        else
        {
            _2769 = (i == 1) ? (-1.0f) : 0.0f;
        }
        if (i == 2)
        {
            _2779 = 1.0f;
        }
        else
        {
            _2779 = (i == 3) ? (-1.0f) : 0.0f;
        }
        float2 card = float2(_2769, _2779) * radius;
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
    uint _2255_dummy_parameter;
    int2 size = int2(spvTextureSize(trailMap, uint(0), _2255_dummy_parameter));
    if (size.x < 4)
    {
        return 0.0f;
    }
    float2 param = at;
    float2 lotPt = lotSource(param);
    float2 texel = ((lotPt + 1.0f.xx) * 32.0f) - 0.5f.xx;
    bool _2276 = texel.x < (-0.5f);
    bool _2283;
    if (!_2276)
    {
        _2283 = texel.y < (-0.5f);
    }
    else
    {
        _2283 = _2276;
    }
    bool _2294;
    if (!_2283)
    {
        _2294 = texel.x > (float(size.x) - 0.5f);
    }
    else
    {
        _2294 = _2283;
    }
    bool _2305;
    if (!_2294)
    {
        _2305 = texel.y > (float(size.y) - 0.5f);
    }
    else
    {
        _2305 = _2294;
    }
    if (_2305)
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
    float _2853;
    if (onset <= 0.001000000047497451305389404296875f)
    {
        _2853 = 0.0f;
    }
    else
    {
        _2853 = (full * onset) * (0.839999973773956298828125f + (0.319999992847442626953125f * windSwell));
    }
    return _2853;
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
    float _3044;
    if (sf1.x > 0.008000000379979610443115234375f)
    {
        float2 param_9 = q;
        float param_10 = base;
        float param_11 = sf1.x;
        _3044 = pondBasinKeep(param_9, param_10, param_11);
    }
    else
    {
        _3044 = 1.0f;
    }
    float waterKeep = _3044;
    float snow = (((((full * onset) * outside) * depthScale) * (1.0f + (0.1599999964237213134765625f * bank))) * paveKeep) * waterKeep;
    if (snow <= 0.001000000047497451305389404296875f)
    {
        return 0.0f;
    }
    float _3079;
    if (hasTrail)
    {
        float2 param_12 = q;
        _3079 = snow - (min(0.02500000037252902984619140625f, snow * 0.5f) * pressedAt(param_12));
    }
    else
    {
        _3079 = snow;
    }
    return _3079;
}

float3 marchSnowDrift(float3 srcCol, inout float3 baseCol, float lumVal, float3 pt, float baseZ, float h0, float amount, float deep, float earthMask, float terrainWear, float isVacSnowLot, bool isGround, int2 sfSize, out float outEdge, out float outHitT, out float outHitS)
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
        bool _3687 = pt.z < (baseZ - 0.0199999995529651641845703125f);
        bool _3700;
        if (_3687)
        {
            float2 param = pt.xy;
            float param_1 = baseZ + 0.100000001490116119384765625f;
            float param_2 = 0.119999997317790985107421875f;
            _3700 = nearIndoorWall(param, param_1, param_2) >= 0.0500000007450580596923828125f;
        }
        else
        {
            _3700 = _3687;
        }
        if (_3700)
        {
            return baseCol;
        }
        float _3716;
        for (int i = 0; i < 3; i++)
        {
            if (i == 0)
            {
                _3716 = 0.07999999821186065673828125f;
            }
            else
            {
                _3716 = (i == 1) ? 0.20000000298023223876953125f : 0.319999992847442626953125f;
            }
            float toCamera = _3716;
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
    uint _3799_dummy_parameter;
    bool hasTrail = int2(spvTextureSize(trailMap, uint(0), _3799_dummy_parameter)).x > 1;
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
        bool _3866 = min(sf0A.x, sf0B.x) > 0.999000012874603271484375f;
        bool _3881;
        if (_3866)
        {
            _3881 = max(max(sf0A.y, sf0B.y), max(sf0A.z, sf0B.z)) <= 9.9999997473787516355514526367188e-05f;
        }
        else
        {
            _3881 = _3866;
        }
        bool _3890;
        if (_3881)
        {
            _3890 = max(sf0A.w, sf0B.w) <= 9.9999997473787516355514526367188e-05f;
        }
        else
        {
            _3890 = _3881;
        }
        if (_3890)
        {
            bool _3898 = max(sf1A.x, sf1B.x) <= 9.9999997473787516355514526367188e-05f;
            bool _3911;
            if (_3898)
            {
                float3 param_23 = float3(pt.xy, baseZ + 0.100000001490116119384765625f);
                _3911 = surfaceSkyExposure(param_23) > 0.999000012874603271484375f;
            }
            else
            {
                _3911 = _3898;
            }
            bool _3923;
            if (_3911)
            {
                float3 param_24 = float3(farPt, baseZ + 0.100000001490116119384765625f);
                _3923 = surfaceSkyExposure(param_24) > 0.999000012874603271484375f;
            }
            else
            {
                _3923 = _3911;
            }
            bool _3949;
            if (_3923)
            {
                bool _3927 = !hasTrail;
                bool _3948;
                if (!_3927)
                {
                    float2 param_25 = pt.xy;
                    float _3934 = pressedAt(param_25);
                    bool _3935 = _3934 <= 0.0f;
                    bool _3947;
                    if (_3935)
                    {
                        float2 param_26 = pt.xy + (0.5f * maxOff).xx;
                        _3947 = pressedAt(param_26) <= 0.0f;
                    }
                    else
                    {
                        _3947 = _3935;
                    }
                    _3948 = _3947;
                }
                else
                {
                    _3948 = _3927;
                }
                _3949 = _3948;
            }
            else
            {
                _3949 = _3923;
            }
            if (_3949)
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
                    bool _3998 = !hasTrail;
                    bool _4006;
                    if (!_3998)
                    {
                        float2 param_33 = candQ;
                        _4006 = pressedAt(param_33) <= 0.0f;
                    }
                    else
                    {
                        _4006 = _3998;
                    }
                    if (_4006)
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
        int _4081 = steps - 1;
        for (int i_1 = _4081; i_1 >= 0; i_1--)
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
        float _4163;
        if (nextS >= 0.0f)
        {
            _4163 = smoothstep((0.7200000286102294921875f * dt) + 0.017999999225139617919921875f, (0.7200000286102294921875f * dt) + 0.05200000107288360595703125f, hitS - nextS);
        }
        else
        {
            _4163 = 0.0f;
        }
        faceBlend = _4163;
        float _4182;
        if (isGround)
        {
            float2 param_57 = q;
            float param_58 = baseZ;
            float param_59 = full;
            float param_60 = amount;
            float param_61 = groundWear;
            float param_62 = isVacSnowLot;
            int2 param_63 = sfSize;
            bool param_64 = hasTrail;
            _4182 = snowHeight(param_57, param_58, param_59, param_60, param_61, param_62, param_63, param_64);
        }
        else
        {
            _4182 = h0 + (0.4000000059604644775390625f * hitT);
        }
        float s0 = _4182;
        float2 param_65 = q + float2(e, 0.0f);
        float param_66 = baseZ;
        float param_67 = full;
        float param_68 = amount;
        float param_69 = groundWear;
        float param_70 = isVacSnowLot;
        int2 param_71 = sfSize;
        bool param_72 = hasTrail;
        gx = (snowHeight(param_65, param_66, param_67, param_68, param_69, param_70, param_71, param_72) - s0) / e;
        float2 param_73 = q + float2(0.0f, e);
        float param_74 = baseZ;
        float param_75 = full;
        float param_76 = amount;
        float param_77 = groundWear;
        float param_78 = isVacSnowLot;
        int2 param_79 = sfSize;
        bool param_80 = hasTrail;
        gy = (snowHeight(param_73, param_74, param_75, param_76, param_77, param_78, param_79, param_80) - s0) / e;
    }
    float2 param_81 = q;
    int2 param_82 = sfSize;
    bool param_83 = isGround && (isVacSnowLot > 0.3499999940395355224609375f);
    float4 param_84;
    float4 param_85;
    sampleSnowFields(param_81, param_82, param_83, param_84, param_85);
    float4 qSf0 = param_84;
    float4 qSf1 = param_85;
    float _4274;
    if (isGround)
    {
        _4274 = qSf0.w;
    }
    else
    {
        _4274 = 0.0f;
    }
    float qPaved = _4274;
    float _4283;
    if (isGround)
    {
        _4283 = qSf1.y;
    }
    else
    {
        _4283 = 0.0f;
    }
    float qCement = _4283;
    float _4292;
    if (isGround)
    {
        _4292 = 1.0f - smoothstep(0.014999999664723873138427734375f, 0.085000000894069671630859375f, hitS);
    }
    else
    {
        _4292 = 0.0f;
    }
    float thinTaper = _4292;
    float paveEdgeSoft = max(smoothstep(0.0199999995529651641845703125f, 0.36000001430511474609375f, qPaved), thinTaper);
    faceBlend *= (1.0f - paveEdgeSoft);
    float3 n2 = normalize(float3(-gx, -gy, 1.0f));
    float3 sunDir = normalize(ambient_sunLot.xyz);
    float lit = clamp(1.0f + (1.0499999523162841796875f * (dot(n2, sunDir) - sunDir.z)), 0.7200000286102294921875f, 1.17999994754791259765625f);
    lit = lerp(lit, max(lit, 0.980000019073486328125f), paveEdgeSoft);
    if (isGround && (!analyticDone))
    {
        float2 param_86 = q + float2(e, 0.0f);
        int2 param_87 = sfSize;
        bool param_88 = false;
        float4 param_89;
        float4 param_90;
        sampleSnowFields(param_86, param_87, param_88, param_89, param_90);
        float4 nearX = param_89;
        float4 unusedField = param_90;
        float2 param_91 = q + float2(0.0f, e);
        int2 param_92 = sfSize;
        bool param_93 = false;
        float4 param_94;
        float4 param_95;
        sampleSnowFields(param_91, param_92, param_93, param_94, param_95);
        float4 nearY = param_94;
        unusedField = param_95;
        float roadside = smoothstep(0.0f, 0.0500000007450580596923828125f, max(qPaved, max(nearX.w, nearY.w)));
        lit = lerp(lit, clamp(lit, 0.980000019073486328125f, 1.03999996185302734375f), roadside);
    }
    float2 param_96 = q;
    float2 lq = lotSource(param_96);
    float2 param_97 = lq;
    float qCrust = snowCrust(param_97);
    float2 param_98 = (lq * 0.2599999904632568359375f) + 9.0f.xx;
    float qSwell = valueNoise(param_98);
    float grainShade = ((1.0f - qCrust) * lerp(0.0900000035762786865234375f, 0.039999999105930328369140625f, deep)) + ((1.0f - smoothstep(0.20000000298023223876953125f, 0.800000011920928955078125f, qSwell)) * 0.0900000035762786865234375f);
    float3 qSnow = lerp(float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), clamp(grainShade, 0.0f, 0.300000011920928955078125f).xxx);
    float _4421;
    if (isGround)
    {
        float3 param_99 = srcCol;
        _4421 = clamp(max(qCement, smoothstep(0.1599999964237213134765625f, 0.319999992847442626953125f, lumVal) * (1.0f - smoothstep(0.02999999932944774627685546875f, 0.119999997317790985107421875f, greenOf(param_99)))), 0.0f, 1.0f);
    }
    else
    {
        _4421 = 0.0f;
    }
    float greySlab = _4421;
    float _4439;
    if (isGround)
    {
        _4439 = lerp(min(lumVal, 0.2199999988079071044921875f), 0.0900000035762786865234375f, greySlab);
    }
    else
    {
        _4439 = 0.20999999344348907470703125f;
    }
    float under = _4439;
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
            float3 param_100 = qSnow;
            float3 param_101 = qDirt;
            float param_102 = dirtBlend;
            qSnow = mixPerceptual(param_100, param_101, param_102);
        }
    }
    float _4571;
    if ((!analyticDone) && hasTrail)
    {
        float2 param_103 = q;
        _4571 = pressedAt(param_103);
    }
    else
    {
        _4571 = 0.0f;
    }
    float pressed = _4571;
    if (pressed > 0.0f)
    {
        float2 toSun = normalize(ambient_sunLot.xy + 9.9999997473787516355514526367188e-05f.xx) * 0.02999999932944774627685546875f;
        float2 param_104 = q + toSun;
        float shaded = clamp(pressed - pressedAt(param_104), 0.0f, 1.0f);
        float2 param_105 = q - toSun;
        float facing2 = clamp(pressed - pressedAt(param_105), 0.0f, 1.0f);
        qSnow = lerp(qSnow, float3(0.4140000045299530029296875f, 0.49500000476837158203125f, 0.6480000019073486328125f), (0.2800000011920928955078125f * pressed).xxx) * ((1.0f - (0.119999997317790985107421875f * shaded)) + (0.070000000298023223876953125f * facing2));
    }
    float daySun2 = max(0.0f, 1.0f - ambient_weather.w);
    float2 param_106 = lq * 24.0f;
    float2 param_107 = (lq * 41.0f) + 31.700000762939453125f.xx;
    float qGlint = smoothstep(0.680000007152557373046875f, 0.939999997615814208984375f, valueNoise(param_106) * valueNoise(param_107)) * daySun2;
    qSnow += (float3(0.0199999995529651641845703125f, 0.0240000002086162567138671875f, 0.034000001847743988037109375f) * qGlint);
    float3 seen = lerp(qSnow * lit, float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f) * (0.89999997615814208984375f + (0.07999999821186065673828125f * qCrust)), faceBlend.xxx);
    float edge;
    if (isGround)
    {
        float3 param_108 = srcCol;
        float pondWater = pondWaterOf(param_108);
        float normSnow = hitS / 0.054999999701976776123046875f;
        float2 param_109 = (lq * 22.0f) + 4.099999904632568359375f.xx;
        float2 param_110 = (lq * 39.0f) + 13.69999980926513671875f.xx;
        float tuft = (valueNoise(param_109) * 0.64999997615814208984375f) + (valueNoise(param_110) * 0.3499999940395355224609375f);
        float3 param_111 = srcCol;
        float grassBlade = (greenOf(param_111) * (1.0f - pondWater)) * clamp((0.449999988079071044921875f * smoothstep(0.039999999105930328369140625f, 0.1599999964237213134765625f, lumVal)) + (0.550000011920928955078125f * tuft), 0.0f, 1.0f);
        float roughness = lerp(grassBlade, max(grassBlade, 0.300000011920928955078125f + (0.4000000059604644775390625f * tuft)), greySlab);
        float _4723;
        if (qPaved > 0.00999999977648258209228515625f)
        {
            _4723 = 0.550000011920928955078125f + (0.449999988079071044921875f * tuft);
        }
        else
        {
            _4723 = 1.0f;
        }
        float stoneGrain = _4723;
        float dust = smoothstep(0.02999999932944774627685546875f, 0.319999992847442626953125f, normSnow * stoneGrain) * (1.0f - ((0.4799999892711639404296875f * roughness) * (1.0f - smoothstep(0.2199999988079071044921875f, 0.62000000476837158203125f, normSnow))));
        float blanket = smoothstep(0.2199999988079071044921875f + (0.100000001490116119384765625f * roughness), 0.62000000476837158203125f, normSnow);
        baseCol *= lerp(1.0f, 0.300000011920928955078125f, greySlab * smoothstep(0.119999997317790985107421875f, 0.449999988079071044921875f, normSnow));
        edge = clamp(lerp(0.449999988079071044921875f * dust, 1.0f, blanket), 0.0f, 1.0f);
    }
    else
    {
        edge = smoothstep(0.006000000052154064178466796875f, 0.0240000002086162567138671875f, hitS);
    }
    outEdge = edge;
    outHitT = hitT;
    outHitS = hitS;
    float3 param_112 = baseCol;
    float3 param_113 = seen;
    float param_114 = edge;
    return mixPerceptual(param_112, param_113, param_114);
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1297 = size.x <= 0.0f;
    bool _1304;
    if (!_1297)
    {
        _1304 = size.y <= 0.0f;
    }
    else
    {
        _1304 = _1297;
    }
    if (_1304)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1317;
    if (orientation == 1)
    {
        _1317 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1331;
        if (orientation == 2)
        {
            _1331 = size - _point;
        }
        else
        {
            float2 _1340;
            if (orientation == 3)
            {
                _1340 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1340 = _point;
            }
            _1331 = _1340;
        }
        _1317 = _1331;
    }
    float2 source_1 = _1317;
    uint _1359_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1359_dummy_parameter));
    bool _1366 = mapSize.y >= (mapSize.x * 2);
    bool _1372;
    if (_1366)
    {
        _1372 = mapSize.x > 1;
    }
    else
    {
        _1372 = _1366;
    }
    int2 _1373;
    if (_1372)
    {
        _1373 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1373 = mapSize;
    }
    int2 baseSize = _1373;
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
    bool _4803 = pixel.x >= ambient_extent.x;
    bool _4812;
    if (!_4803)
    {
        _4812 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _4812 = _4803;
    }
    if (_4812)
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
    float _4844;
    if (ground)
    {
        _4844 = ((0.62000000476837158203125f - groundMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
    }
    else
    {
        _4844 = (0.62000000476837158203125f - depthMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f;
    }
    float key = _4844;
    float2 param_2 = centre.xy;
    float param_3 = key;
    bool param_4 = ground;
    float2 param_5 = ambient_frame.xy;
    float3 here = lotPoint(param_2, param_3, param_4, param_5);
    float _4881;
    if (mapped)
    {
        float3 param_6 = here;
        _4881 = indoors(param_6);
    }
    else
    {
        _4881 = 0.0f;
    }
    float inHere = _4881;
    float _4891;
    if (mapped)
    {
        _4891 = 1.0f - inHere;
    }
    else
    {
        _4891 = 1.0f;
    }
    float outdoor = _4891;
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
    float _4920;
    if (mapped)
    {
        float3 _4924;
        if (ground)
        {
            _4924 = here;
        }
        else
        {
            _4924 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
        }
        float3 param_8 = _4924;
        _4920 = surfaceSkyExposure(param_8);
    }
    else
    {
        _4920 = 1.0f;
    }
    float skyExposed = _4920;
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
        uint _4967_dummy_parameter;
        int2 sfSize = int2(spvTextureSize(snowField0, uint(0), _4967_dummy_parameter));
        float4 sf0Here = float4(1.0f, 0.0f, 0.0f, 0.0f);
        float4 sf1Dummy = 0.0f.xxxx;
        bool _4977;
        if (ground)
        {
            _4977 = sfSize.x > 4;
        }
        else
        {
            _4977 = ground;
        }
        if (_4977)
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
        bool _5015;
        if (mapped)
        {
            bool _5001;
            if (ground)
            {
                _5001 = sfSize.x > 4;
            }
            else
            {
                _5001 = ground;
            }
            bool _5007;
            if (_5001)
            {
                _5007 = sf0Here.y <= 9.9999997473787516355514526367188e-05f;
            }
            else
            {
                _5007 = _5001;
            }
            bool _5013;
            if (_5007)
            {
                _5013 = sf0Here.z <= 9.9999997473787516355514526367188e-05f;
            }
            else
            {
                _5013 = _5007;
            }
            _5015 = !_5013;
        }
        else
        {
            _5015 = mapped;
        }
        if (_5015)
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
        uint _5078_dummy_parameter;
        bool _5080 = int2(spvTextureSize(simMap, uint(0), _5078_dummy_parameter)).x > 1;
        bool _5089;
        if (_5080)
        {
            _5089 = simMap.Load(int3(ip, 0)).x > 0.5f;
        }
        else
        {
            _5089 = _5080;
        }
        bool sim = _5089;
        uint _5093_dummy_parameter;
        bool hasSpriteLayer = int2(spvTextureSize(spriteMap, uint(0), _5093_dummy_parameter)).x > 4;
        float4 _5098;
        if (hasSpriteLayer)
        {
            _5098 = spriteMap.Load(int3(ip, 0));
        }
        else
        {
            _5098 = 0.0f.xxxx;
        }
        float4 sp = _5098;
        bool _5114;
        if (hasSpriteLayer)
        {
            _5114 = sp.w > 0.0040000001899898052215576171875f;
        }
        else
        {
            _5114 = hasSpriteLayer;
        }
        bool _5120;
        if (_5114)
        {
            _5120 = sp.w < 0.9900000095367431640625f;
        }
        else
        {
            _5120 = _5114;
        }
        bool hasPartialSprite = _5120;
        float3 param_20 = sp.xyz;
        float3 spUnlit = unlitOutdoor(param_20);
        float3 maxUnlit = maxUnlitOutdoor();
        float3 _5130;
        if (hasPartialSprite)
        {
            _5130 = clamp((src - spUnlit) / max(1.0f - sp.w, 0.0199999995529651641845703125f).xxx, 0.0f.xxx, maxUnlit);
        }
        else
        {
            _5130 = src;
        }
        float3 spriteB = _5130;
        float3 _5149;
        if (hasPartialSprite)
        {
            _5149 = clamp(spUnlit / sp.w.xxx, 0.0f.xxx, maxUnlit);
        }
        else
        {
            _5149 = src;
        }
        float3 spriteF = _5149;
        float3 _5166;
        if (ground && hasPartialSprite)
        {
            _5166 = spriteB;
        }
        else
        {
            bool3 _5177 = ((!ground) && hasPartialSprite).xxx;
            _5166 = float3(_5177.x ? spriteF.x : src.x, _5177.y ? spriteF.y : src.y, _5177.z ? spriteF.z : src.z);
        }
        float3 workSrc = _5166;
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
        float3 _5222;
        if (sim)
        {
            _5222 = workSrc;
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
            _5222 = winterDullColor(param_33, param_34, param_35, param_36, param_37, param_38, param_39, param_40, param_41, param_42, param_43);
        }
        float3 dull = _5222;
        float deep = clamp(amount - 1.0f, 0.0f, 1.0f);
        float poolWater = 0.0f;
        bool hasClampedBaseG = ground || (!mapped);
        float clampedBaseG = here.z;
        bool _5265 = !sim;
        bool _5273;
        if (_5265)
        {
            _5273 = (!ground) || (!mapped);
        }
        else
        {
            _5273 = _5265;
        }
        if (_5273)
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
                    bool _5373 = (ql.w < 0.25f) && (dxl > 0.25f);
                    bool _5388;
                    if (_5373)
                    {
                        _5388 = abs(ql.z - p.z) < ((1.60000002384185791015625f * dxl) + 4.5f);
                    }
                    else
                    {
                        _5388 = _5373;
                    }
                    bool lOk = _5388;
                    bool _5395 = (qr.w < 0.25f) && (dxr > 0.25f);
                    bool _5408;
                    if (_5395)
                    {
                        _5408 = abs(qr.z - p.z) < ((1.60000002384185791015625f * dxr) + 4.5f);
                    }
                    else
                    {
                        _5408 = _5395;
                    }
                    bool rOk = _5408;
                    if (workGreen < 0.1500000059604644775390625f)
                    {
                        bool _5427;
                        if (lOk)
                        {
                            float3 param_46 = source.Load(int3(int2(lPx), 0)).xyz;
                            float3 param_47 = unlitOutdoor(param_46);
                            _5427 = greenOf(param_47) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5427 = lOk;
                        }
                        if (_5427)
                        {
                            lOk = false;
                        }
                        bool _5444;
                        if (rOk)
                        {
                            float3 param_48 = source.Load(int3(int2(rPx), 0)).xyz;
                            float3 param_49 = unlitOutdoor(param_48);
                            _5444 = greenOf(param_49) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5444 = rOk;
                        }
                        if (_5444)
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
                                bool _5471 = qm.w >= 0.25f;
                                bool _5490;
                                if (!_5471)
                                {
                                    _5490 = abs(qm.z - p.z) >= ((1.60000002384185791015625f * abs(p.x - qm.x)) + 4.5f);
                                }
                                else
                                {
                                    _5490 = _5471;
                                }
                                bool _5505;
                                if (!_5490)
                                {
                                    float3 param_51 = source.Load(int3(int2(mPx), 0)).xyz;
                                    float3 param_52 = unlitOutdoor(param_51);
                                    _5505 = greenOf(param_52) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5505 = _5490;
                                }
                                if (_5505)
                                {
                                    lOk = false;
                                }
                            }
                            if (rOk)
                            {
                                float2 mPx_1 = floor(clamp(pixel + float2(0.5f * st, 0.0f), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                float2 param_53 = mPx_1;
                                float4 qm_1 = positionAt(param_53);
                                bool _5528 = qm_1.w >= 0.25f;
                                bool _5547;
                                if (!_5528)
                                {
                                    _5547 = abs(qm_1.z - p.z) >= ((1.60000002384185791015625f * abs(qm_1.x - p.x)) + 4.5f);
                                }
                                else
                                {
                                    _5547 = _5528;
                                }
                                bool _5562;
                                if (!_5547)
                                {
                                    float3 param_54 = source.Load(int3(int2(mPx_1), 0)).xyz;
                                    float3 param_55 = unlitOutdoor(param_54);
                                    _5562 = greenOf(param_55) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5562 = _5547;
                                }
                                if (_5562)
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
                    bool _5674 = (qu.w < 0.25f) && (dyu > 0.25f);
                    bool _5687;
                    if (_5674)
                    {
                        _5687 = abs(qu.z - p.z) < ((2.2000000476837158203125f * dyu) + 4.5f);
                    }
                    else
                    {
                        _5687 = _5674;
                    }
                    bool uOk = _5687;
                    bool _5694 = (qd.w < 0.25f) && (dyd > 0.25f);
                    bool _5707;
                    if (_5694)
                    {
                        _5707 = abs(qd.z - p.z) < ((2.2000000476837158203125f * dyd) + 4.5f);
                    }
                    else
                    {
                        _5707 = _5694;
                    }
                    bool dOk = _5707;
                    if (workGreen < 0.1500000059604644775390625f)
                    {
                        bool _5726;
                        if (uOk)
                        {
                            float3 param_58 = source.Load(int3(int2(uPx), 0)).xyz;
                            float3 param_59 = unlitOutdoor(param_58);
                            _5726 = greenOf(param_59) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5726 = uOk;
                        }
                        if (_5726)
                        {
                            uOk = false;
                        }
                        bool _5743;
                        if (dOk)
                        {
                            float3 param_60 = source.Load(int3(int2(dPx), 0)).xyz;
                            float3 param_61 = unlitOutdoor(param_60);
                            _5743 = greenOf(param_61) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5743 = dOk;
                        }
                        if (_5743)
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
                                bool _5770 = qm_2.w >= 0.25f;
                                bool _5789;
                                if (!_5770)
                                {
                                    _5789 = abs(qm_2.z - p.z) >= ((2.2000000476837158203125f * abs(p.y - qm_2.y)) + 4.5f);
                                }
                                else
                                {
                                    _5789 = _5770;
                                }
                                bool _5804;
                                if (!_5789)
                                {
                                    float3 param_63 = source.Load(int3(int2(mPx_2), 0)).xyz;
                                    float3 param_64 = unlitOutdoor(param_63);
                                    _5804 = greenOf(param_64) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5804 = _5789;
                                }
                                if (_5804)
                                {
                                    uOk = false;
                                }
                            }
                            if (dOk)
                            {
                                float2 mPx_3 = floor(clamp(pixel + float2(0.0f, 0.5f * st), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                float2 param_65 = mPx_3;
                                float4 qm_3 = positionAt(param_65);
                                bool _5827 = qm_3.w >= 0.25f;
                                bool _5846;
                                if (!_5827)
                                {
                                    _5846 = abs(qm_3.z - p.z) >= ((2.2000000476837158203125f * abs(qm_3.y - p.y)) + 4.5f);
                                }
                                else
                                {
                                    _5846 = _5827;
                                }
                                bool _5861;
                                if (!_5846)
                                {
                                    float3 param_66 = source.Load(int3(int2(mPx_3), 0)).xyz;
                                    float3 param_67 = unlitOutdoor(param_66);
                                    _5861 = greenOf(param_67) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5861 = _5846;
                                }
                                if (_5861)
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
            float _6025;
            if (mapped)
            {
                float2 param_70 = pixel;
                _6025 = groundAt(param_70);
            }
            else
            {
                _6025 = -100000.0f;
            }
            float baseAlt = _6025;
            float _6037;
            if (baseAlt > (-10000.0f))
            {
                float2 param_71 = centre.xy;
                float param_72 = baseAlt / 27.7128124237060546875f;
                bool param_73 = true;
                float2 param_74 = ambient_frame.xy;
                _6037 = lotPoint(param_71, param_72, param_73, param_74).z;
            }
            else
            {
                _6037 = ambient_contact.w;
            }
            float groundFallback = _6037;
            float _6059;
            if (mapped)
            {
                float2 param_75 = here.xy;
                float param_76 = groundFallback;
                _6059 = terrainBaseAt(param_75, param_76);
            }
            else
            {
                _6059 = groundFallback;
            }
            float roofBase = _6059;
            if (mapped && (baseAlt > (-10000.0f)))
            {
                clampedBaseG = roofBase;
                hasClampedBaseG = true;
            }
            float _6080;
            if (mapped)
            {
                _6080 = here.z - roofBase;
            }
            else
            {
                _6080 = 0.0f;
            }
            float relZ = _6080;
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
                    float2 dir = _6160[i];
                    float2 perp = float2(-dir.y, dir.x);
                    float2 pT = clamp(floor(pixel + (dir * rP)) + 0.5f.xx, 0.5f.xx, maxPx);
                    float2 pL = clamp(floor((pixel + (dir * rP)) + (perp * wP)) + 0.5f.xx, 0.5f.xx, maxPx);
                    float2 pR = clamp(floor((pixel + (dir * rP)) - (perp * wP)) + 0.5f.xx, 0.5f.xx, maxPx);
                    bool _6221 = length(pT - pixel) < (0.64999997615814208984375f * rP);
                    bool _6232;
                    if (!_6221)
                    {
                        _6232 = length(pL - pR) < (0.75f * wP);
                    }
                    else
                    {
                        _6232 = _6221;
                    }
                    if (_6232)
                    {
                        continue;
                    }
                    float2 param_77 = pL;
                    float4 qL = positionAt(param_77);
                    bool _6242 = qL.w >= 0.25f;
                    bool _6254;
                    if (!_6242)
                    {
                        _6254 = abs(qL.z - p0.z) >= 130.0f;
                    }
                    else
                    {
                        _6254 = _6242;
                    }
                    if (_6254)
                    {
                        continue;
                    }
                    float2 param_78 = pR;
                    float4 qR = positionAt(param_78);
                    bool _6264 = qR.w >= 0.25f;
                    bool _6275;
                    if (!_6264)
                    {
                        _6275 = abs(qR.z - p0.z) >= 130.0f;
                    }
                    else
                    {
                        _6275 = _6264;
                    }
                    bool _6287;
                    if (!_6275)
                    {
                        _6287 = abs(qL.z - qR.z) >= 45.0f;
                    }
                    else
                    {
                        _6287 = _6275;
                    }
                    if (_6287)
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
                    bool _6328 = (wFacing <= 0.319999992847442626953125f) || (wFacing >= 0.939999997615814208984375f);
                    bool _6335;
                    if (!_6328)
                    {
                        _6335 = nW.z <= 0.02500000037252902984619140625f;
                    }
                    else
                    {
                        _6335 = _6328;
                    }
                    bool _6355;
                    if (!_6335)
                    {
                        bool _6340 = !hasSpriteLayer;
                        bool _6347;
                        if (!_6340)
                        {
                            _6347 = sp.w > 0.0040000001899898052215576171875f;
                        }
                        else
                        {
                            _6347 = _6340;
                        }
                        bool _6354;
                        if (_6347)
                        {
                            _6354 = abs(nW.x) <= 0.119999997317790985107421875f;
                        }
                        else
                        {
                            _6354 = _6347;
                        }
                        _6355 = _6354;
                    }
                    else
                    {
                        _6355 = _6335;
                    }
                    if (_6355)
                    {
                        continue;
                    }
                    float2 param_79 = pT;
                    float4 qT = positionAt(param_79);
                    bool _6365 = qT.w >= 0.25f;
                    bool _6376;
                    if (!_6365)
                    {
                        _6376 = abs(qT.z - p0.z) >= 130.0f;
                    }
                    else
                    {
                        _6376 = _6365;
                    }
                    bool _6389;
                    if (!_6376)
                    {
                        _6389 = abs(dot(qT.xyz - p0, nW)) >= planeTol;
                    }
                    else
                    {
                        _6389 = _6376;
                    }
                    if (_6389)
                    {
                        continue;
                    }
                    float2 pML = clamp(floor((pixel + (dir * (0.5f * rP))) + (perp * (0.5f * wP))) + 0.5f.xx, 0.5f.xx, maxPx);
                    float2 param_80 = pML;
                    float4 qML = positionAt(param_80);
                    bool _6416 = qML.w >= 0.25f;
                    bool _6428;
                    if (!_6416)
                    {
                        _6428 = abs(qML.z - p0.z) >= 75.0f;
                    }
                    else
                    {
                        _6428 = _6416;
                    }
                    bool _6441;
                    if (!_6428)
                    {
                        _6441 = abs(dot(qML.xyz - p0, nW)) >= planeTol;
                    }
                    else
                    {
                        _6441 = _6428;
                    }
                    if (_6441)
                    {
                        continue;
                    }
                    float2 pMR = clamp(floor((pixel + (dir * (0.5f * rP))) - (perp * (0.5f * wP))) + 0.5f.xx, 0.5f.xx, maxPx);
                    float2 param_81 = pMR;
                    float4 qMR = positionAt(param_81);
                    bool _6468 = qMR.w >= 0.25f;
                    bool _6479;
                    if (!_6468)
                    {
                        _6479 = abs(qMR.z - p0.z) >= 75.0f;
                    }
                    else
                    {
                        _6479 = _6468;
                    }
                    bool _6492;
                    if (!_6479)
                    {
                        _6492 = abs(dot(qMR.xyz - p0, nW)) >= planeTol;
                    }
                    else
                    {
                        _6492 = _6479;
                    }
                    if (_6492)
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
                        float2 dir_1 = _6160[i_1];
                        float2 perp_1 = float2(-dir_1.y, dir_1.x);
                        float2 pB = clamp(floor(pixel + (dir_1 * shift)) + 0.5f.xx, 0.5f.xx, maxPx);
                        if (length(pB - pixel) < 1.0f)
                        {
                            continue;
                        }
                        float2 param_82 = pB;
                        float4 qB = positionAt(param_82);
                        bool _6555 = qB.w >= 0.25f;
                        bool _6567;
                        if (!_6555)
                        {
                            _6567 = abs(qB.z - p0.z) >= 60.0f;
                        }
                        else
                        {
                            _6567 = _6555;
                        }
                        if (_6567)
                        {
                            continue;
                        }
                        float2 pT_1 = clamp(floor(pB + (dir_1 * rP)) + 0.5f.xx, 0.5f.xx, maxPx);
                        float2 pL_1 = clamp(floor((pB + (dir_1 * rP)) + (perp_1 * wP)) + 0.5f.xx, 0.5f.xx, maxPx);
                        float2 pR_1 = clamp(floor((pB + (dir_1 * rP)) - (perp_1 * wP)) + 0.5f.xx, 0.5f.xx, maxPx);
                        bool _6618 = length(pT_1 - pB) < (0.64999997615814208984375f * rP);
                        bool _6629;
                        if (!_6618)
                        {
                            _6629 = length(pL_1 - pR_1) < (0.75f * wP);
                        }
                        else
                        {
                            _6629 = _6618;
                        }
                        if (_6629)
                        {
                            continue;
                        }
                        float2 param_83 = pL_1;
                        float4 qL_1 = positionAt(param_83);
                        bool _6639 = qL_1.w >= 0.25f;
                        bool _6650;
                        if (!_6639)
                        {
                            _6650 = abs(qL_1.z - qB.z) >= 130.0f;
                        }
                        else
                        {
                            _6650 = _6639;
                        }
                        if (_6650)
                        {
                            continue;
                        }
                        float2 param_84 = pR_1;
                        float4 qR_1 = positionAt(param_84);
                        bool _6660 = qR_1.w >= 0.25f;
                        bool _6671;
                        if (!_6660)
                        {
                            _6671 = abs(qR_1.z - qB.z) >= 130.0f;
                        }
                        else
                        {
                            _6671 = _6660;
                        }
                        bool _6682;
                        if (!_6671)
                        {
                            _6682 = abs(qL_1.z - qR_1.z) >= 45.0f;
                        }
                        else
                        {
                            _6682 = _6671;
                        }
                        if (_6682)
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
                        bool _6725 = (wFacing_1 <= 0.319999992847442626953125f) || (wFacing_1 >= 0.939999997615814208984375f);
                        bool _6732;
                        if (!_6725)
                        {
                            _6732 = nW_1.z <= 0.02500000037252902984619140625f;
                        }
                        else
                        {
                            _6732 = _6725;
                        }
                        bool _6752;
                        if (!_6732)
                        {
                            bool _6737 = !hasSpriteLayer;
                            bool _6744;
                            if (!_6737)
                            {
                                _6744 = sp.w > 0.0040000001899898052215576171875f;
                            }
                            else
                            {
                                _6744 = _6737;
                            }
                            bool _6751;
                            if (_6744)
                            {
                                _6751 = abs(nW_1.x) <= 0.119999997317790985107421875f;
                            }
                            else
                            {
                                _6751 = _6744;
                            }
                            _6752 = _6751;
                        }
                        else
                        {
                            _6752 = _6732;
                        }
                        if (_6752)
                        {
                            continue;
                        }
                        if (abs(dot(p0 - qB.xyz, nW_1)) >= (planeTol * 2.2000000476837158203125f))
                        {
                            continue;
                        }
                        float2 param_85 = pT_1;
                        float4 qT_1 = positionAt(param_85);
                        bool _6775 = qT_1.w >= 0.25f;
                        bool _6786;
                        if (!_6775)
                        {
                            _6786 = abs(qT_1.z - qB.z) >= 130.0f;
                        }
                        else
                        {
                            _6786 = _6775;
                        }
                        bool _6800;
                        if (!_6786)
                        {
                            _6800 = abs(dot(qT_1.xyz - qB.xyz, nW_1)) >= planeTol;
                        }
                        else
                        {
                            _6800 = _6786;
                        }
                        if (_6800)
                        {
                            continue;
                        }
                        float2 pML_1 = clamp(floor((pB + (dir_1 * (0.5f * rP))) + (perp_1 * (0.5f * wP))) + 0.5f.xx, 0.5f.xx, maxPx);
                        float2 param_86 = pML_1;
                        float4 qML_1 = positionAt(param_86);
                        bool _6827 = qML_1.w >= 0.25f;
                        bool _6838;
                        if (!_6827)
                        {
                            _6838 = abs(qML_1.z - qB.z) >= 75.0f;
                        }
                        else
                        {
                            _6838 = _6827;
                        }
                        bool _6852;
                        if (!_6838)
                        {
                            _6852 = abs(dot(qML_1.xyz - qB.xyz, nW_1)) >= planeTol;
                        }
                        else
                        {
                            _6852 = _6838;
                        }
                        if (_6852)
                        {
                            continue;
                        }
                        float2 pMR_1 = clamp(floor((pB + (dir_1 * (0.5f * rP))) - (perp_1 * (0.5f * wP))) + 0.5f.xx, 0.5f.xx, maxPx);
                        float2 param_87 = pMR_1;
                        float4 qMR_1 = positionAt(param_87);
                        bool _6879 = qMR_1.w >= 0.25f;
                        bool _6890;
                        if (!_6879)
                        {
                            _6890 = abs(qMR_1.z - qB.z) >= 75.0f;
                        }
                        else
                        {
                            _6890 = _6879;
                        }
                        bool _6904;
                        if (!_6890)
                        {
                            _6904 = abs(dot(qMR_1.xyz - qB.xyz, nW_1)) >= planeTol;
                        }
                        else
                        {
                            _6904 = _6890;
                        }
                        if (_6904)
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
                        float2 dir_2 = _6160[i_2];
                        float2 perp_2 = float2(-dir_2.y, dir_2.x);
                        float2 pML_2 = (pixel + (dir_2 * (0.5f * rF))) + (perp_2 * (0.5f * wF));
                        float2 pMR_2 = (pixel + (dir_2 * (0.5f * rF))) - (perp_2 * (0.5f * wF));
                        float2 pT_2 = pixel + (dir_2 * rF);
                        float2 pL_2 = (pixel + (dir_2 * rF)) + (perp_2 * wF);
                        float2 pR_2 = (pixel + (dir_2 * rF)) - (perp_2 * wF);
                        bool _7004 = any(bool2(pML_2.x < 0.5f.xx.x, pML_2.y < 0.5f.xx.y));
                        bool _7012;
                        if (!_7004)
                        {
                            _7012 = any(bool2(pML_2.x > maxPx.x, pML_2.y > maxPx.y));
                        }
                        else
                        {
                            _7012 = _7004;
                        }
                        bool _7019;
                        if (!_7012)
                        {
                            _7019 = any(bool2(pMR_2.x < 0.5f.xx.x, pMR_2.y < 0.5f.xx.y));
                        }
                        else
                        {
                            _7019 = _7012;
                        }
                        bool _7027;
                        if (!_7019)
                        {
                            _7027 = any(bool2(pMR_2.x > maxPx.x, pMR_2.y > maxPx.y));
                        }
                        else
                        {
                            _7027 = _7019;
                        }
                        bool _7034;
                        if (!_7027)
                        {
                            _7034 = any(bool2(pT_2.x < 0.5f.xx.x, pT_2.y < 0.5f.xx.y));
                        }
                        else
                        {
                            _7034 = _7027;
                        }
                        bool _7042;
                        if (!_7034)
                        {
                            _7042 = any(bool2(pT_2.x > maxPx.x, pT_2.y > maxPx.y));
                        }
                        else
                        {
                            _7042 = _7034;
                        }
                        bool _7049;
                        if (!_7042)
                        {
                            _7049 = any(bool2(pL_2.x < 0.5f.xx.x, pL_2.y < 0.5f.xx.y));
                        }
                        else
                        {
                            _7049 = _7042;
                        }
                        bool _7057;
                        if (!_7049)
                        {
                            _7057 = any(bool2(pL_2.x > maxPx.x, pL_2.y > maxPx.y));
                        }
                        else
                        {
                            _7057 = _7049;
                        }
                        bool _7064;
                        if (!_7057)
                        {
                            _7064 = any(bool2(pR_2.x < 0.5f.xx.x, pR_2.y < 0.5f.xx.y));
                        }
                        else
                        {
                            _7064 = _7057;
                        }
                        bool _7072;
                        if (!_7064)
                        {
                            _7072 = any(bool2(pR_2.x > maxPx.x, pR_2.y > maxPx.y));
                        }
                        else
                        {
                            _7072 = _7064;
                        }
                        if (_7072)
                        {
                            continue;
                        }
                        float2 param_88 = pL_2;
                        float4 qL_2 = positionAt(param_88);
                        bool _7082 = qL_2.w >= 0.25f;
                        bool _7094;
                        if (!_7082)
                        {
                            _7094 = abs(qL_2.z - p0.z) >= 48.0f;
                        }
                        else
                        {
                            _7094 = _7082;
                        }
                        if (_7094)
                        {
                            continue;
                        }
                        float2 param_89 = pR_2;
                        float4 qR_2 = positionAt(param_89);
                        bool _7104 = qR_2.w >= 0.25f;
                        bool _7115;
                        if (!_7104)
                        {
                            _7115 = abs(qR_2.z - p0.z) >= 48.0f;
                        }
                        else
                        {
                            _7115 = _7104;
                        }
                        bool _7127;
                        if (!_7115)
                        {
                            _7127 = abs(qL_2.z - qR_2.z) >= 20.0f;
                        }
                        else
                        {
                            _7127 = _7115;
                        }
                        if (_7127)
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
                        bool _7165 = wFacing_2 < 0.920000016689300537109375f;
                        bool _7172;
                        if (!_7165)
                        {
                            _7172 = nW_2.z <= 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _7172 = _7165;
                        }
                        if (_7172)
                        {
                            continue;
                        }
                        float2 param_90 = pT_2;
                        float4 qT_2 = positionAt(param_90);
                        bool _7182 = qT_2.w >= 0.25f;
                        bool _7193;
                        if (!_7182)
                        {
                            _7193 = abs(qT_2.z - p0.z) >= 48.0f;
                        }
                        else
                        {
                            _7193 = _7182;
                        }
                        bool _7208;
                        if (!_7193)
                        {
                            _7208 = (abs(dot(qT_2.xyz - p0, nW_2)) / nW_2.z) >= 0.800000011920928955078125f;
                        }
                        else
                        {
                            _7208 = _7193;
                        }
                        if (_7208)
                        {
                            continue;
                        }
                        float2 param_91 = pML_2;
                        float4 qML_2 = positionAt(param_91);
                        bool _7218 = qML_2.w >= 0.25f;
                        bool _7230;
                        if (!_7218)
                        {
                            _7230 = abs(qML_2.z - p0.z) >= 28.0f;
                        }
                        else
                        {
                            _7230 = _7218;
                        }
                        bool _7245;
                        if (!_7230)
                        {
                            _7245 = (abs(dot(qML_2.xyz - p0, nW_2)) / nW_2.z) >= 0.800000011920928955078125f;
                        }
                        else
                        {
                            _7245 = _7230;
                        }
                        if (_7245)
                        {
                            continue;
                        }
                        float2 param_92 = pMR_2;
                        float4 qMR_2 = positionAt(param_92);
                        bool _7255 = qMR_2.w >= 0.25f;
                        bool _7266;
                        if (!_7255)
                        {
                            _7266 = abs(qMR_2.z - p0.z) >= 28.0f;
                        }
                        else
                        {
                            _7266 = _7255;
                        }
                        bool _7281;
                        if (!_7266)
                        {
                            _7281 = (abs(dot(qMR_2.xyz - p0, nW_2)) / nW_2.z) >= 0.800000011920928955078125f;
                        }
                        else
                        {
                            _7281 = _7266;
                        }
                        if (_7281)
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
            bool _7306 = ((!ground) && mapped) && (!onRoof);
            bool _7312;
            if (_7306)
            {
                _7312 = abs(relZ) < 0.2199999988079071044921875f;
            }
            else
            {
                _7312 = _7306;
            }
            float _7316;
            if (_7312 && (facing > 0.819999992847442626953125f))
            {
                _7316 = (smoothstep(0.14000000059604644775390625f, 0.2599999904632568359375f, workSrc.z) * smoothstep(1.5499999523162841796875f, 2.150000095367431640625f, workSrc.z / max(workSrc.x, 0.014999999664723873138427734375f))) * smoothstep(1.25f, 1.75f, workSrc.y / max(workSrc.x, 0.014999999664723873138427734375f));
            }
            else
            {
                _7316 = 0.0f;
            }
            poolWater = _7316;
            float settle = 1.0f;
            float organic = 0.0f;
            float pillowField = 0.0f;
            float3 param_93 = workSrc;
            float selfFol = foliageOf(param_93);
            float isFoliage = selfFol;
            float2 capLot = lot;
            float capCrust = hereCrust;
            float capLying = lying;
            float rimGuard = 1.0f;
            float ledgeShade = 0.0f;
            float snowGrow = clamp(amount / 1.14999997615814208984375f, 0.0f, 1.0f);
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
                        bool _7471 = (selfFol < 0.1500000059604644775390625f) && (workLum > 0.07999999821186065673828125f);
                        bool _7477;
                        if (_7471)
                        {
                            _7477 = workSrc.z > 0.07999999821186065673828125f;
                        }
                        else
                        {
                            _7477 = _7471;
                        }
                        bool _7486;
                        if (_7477)
                        {
                            _7486 = workSrc.z > (0.680000007152557373046875f * workSrc.y);
                        }
                        else
                        {
                            _7486 = _7477;
                        }
                        bool blossomCand = _7486;
                        bool _7492 = (selfFol < 0.1500000059604644775390625f) && (workLum < 0.02500000037252902984619140625f);
                        bool _7504;
                        if (_7492)
                        {
                            _7504 = workSrc.y > (1.2000000476837158203125f * max(workSrc.x, workSrc.z));
                        }
                        else
                        {
                            _7504 = _7492;
                        }
                        bool darkCreviceCand = _7504;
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
                            float _7730;
                            float4 tapData[14];
                            for (int i_3 = 0; i_3 < 14; i_3++)
                            {
                                float2 qPx = floor(clamp(pixel + (_7580[i_3].xy * sc), 0.0f.xx, maxIdx)) + 0.5f.xx;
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
                                    float fw = _7580[i_3].z * (1.0f - smoothstep(12.0f, 22.0f, abs(q.z - p_1.z)));
                                    rawFolNbr += (qFol * fw);
                                    rawFolW += fw;
                                    if (i_3 < 4)
                                    {
                                        float tw = _7580[i_3].z * (1.0f - smoothstep(10.0f, 18.0f, abs(q.z - p_1.z)));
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
                                                _7730 = 0.0f;
                                            }
                                            else
                                            {
                                                _7730 = 1.0f - smoothstep((1.7999999523162841796875f * dist) + 3.0f, (2.2000000476837158203125f * dist) + 6.0f, abs(q.z - p_1.z));
                                            }
                                            dw = _7730;
                                            if (dw > 9.9999997473787516355514526367188e-05f)
                                            {
                                                float2 mPx_4 = floor(clamp((pixel + qPx) * 0.5f, 0.0f.xx, maxIdx)) + 0.5f.xx;
                                                float2 param_98 = mPx_4;
                                                float4 qm_4 = positionAt(param_98);
                                                bool _7769 = qm_4.w >= 0.25f;
                                                bool _7788;
                                                if (!_7769)
                                                {
                                                    _7788 = abs(qm_4.z - (0.5f * (p_1.z + q.z))) >= ((1.7999999523162841796875f * (0.5f * dist)) + 5.0f);
                                                }
                                                else
                                                {
                                                    _7788 = _7769;
                                                }
                                                bool _7803;
                                                if (!_7788)
                                                {
                                                    float3 param_99 = source.Load(int3(int2(mPx_4), 0)).xyz;
                                                    float3 param_100 = unlitOutdoor(param_99);
                                                    _7803 = foliageOf(param_100) > 0.3499999940395355224609375f;
                                                }
                                                else
                                                {
                                                    _7803 = _7788;
                                                }
                                                if (_7803)
                                                {
                                                    dw = 0.0f;
                                                }
                                            }
                                        }
                                    }
                                    float wt = _7580[i_3].z * dw;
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
                                float _8085;
                                if (errW > 9.9999997473787516355514526367188e-05f)
                                {
                                    _8085 = errSum / errW;
                                }
                                else
                                {
                                    _8085 = 0.0f;
                                }
                                planeErr = _8085;
                            }
                            float greenLocal = greenNbr / max(greenW, 9.9999997473787516355514526367188e-05f);
                            float _8101;
                            if (tightW > 9.9999997473787516355514526367188e-05f)
                            {
                                _8101 = tightGreen / tightW;
                            }
                            else
                            {
                                _8101 = 0.0f;
                            }
                            float tg = _8101;
                            float selfFoliage = smoothstep(0.07999999821186065673828125f, 0.2800000011920928955078125f, selfFol);
                            float blossom = ((smoothstep(0.07999999821186065673828125f, 0.180000007152557373046875f, workLum) * smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, workSrc.z)) * smoothstep(0.680000007152557373046875f, 0.920000016689300537109375f, workSrc.z / max(workSrc.y, 0.0199999995529651641845703125f))) * smoothstep(0.5f, 0.800000011920928955078125f, tg);
                            float _8132;
                            if (darkCreviceCand)
                            {
                                _8132 = smoothstep(0.579999983310699462890625f, 0.819999992847442626953125f, tg) * smoothstep(2.599999904632568359375f, 3.599999904632568359375f, tightW);
                            }
                            else
                            {
                                _8132 = 0.0f;
                            }
                            float darkCrevice = _8132;
                            isFoliage = max(selfFoliage, max(blossom, darkCrevice));
                            organic = (isFoliage * smoothstep(0.23999999463558197021484375f, 0.4799999892711639404296875f, greenLocal)) * smoothstep(0.949999988079071044921875f, 1.85000002384185791015625f, planeErr);
                            float _8159;
                            if (det > 32.0f)
                            {
                                _8159 = smoothstep(1.2999999523162841796875f, 0.449999988079071044921875f, planeErr);
                            }
                            else
                            {
                                _8159 = 0.0f;
                            }
                            float planarFactor = _8159;
                            float solidSupport = smoothstep(2.2000000476837158203125f, 4.599999904632568359375f, wSum) * smoothstep(28.0f, 96.0f, det);
                            float nearFolFrac = rawFolNbr / max(rawFolW, 9.9999997473787516355514526367188e-05f);
                            float notBushRim = lerp(1.0f, 1.0f - (smoothstep(0.14000000059604644775390625f, 0.36000001430511474609375f, nearFolFrac) * (1.0f - isFoliage)), smoothstep(0.0500000007450580596923828125f, 0.180000007152557373046875f, relZ));
                            rimGuard = lerp(1.0f, notBushRim, smoothstep(0.949999988079071044921875f, 1.85000002384185791015625f, planeErr));
                            float solidFacing = max(lerp(facing, facMacro, 0.64999997615814208984375f * planarFactor), facMacro * planarFactor);
                            bool _8205 = organic > 9.9999997473787516355514526367188e-05f;
                            bool _8220;
                            if (!_8205)
                            {
                                _8220 = ((solidFacing > (0.540000021457672119140625f - (0.119999997317790985107421875f * snowGrow))) && (solidSupport > 9.9999997473787516355514526367188e-05f)) && (notBushRim > 9.9999997473787516355514526367188e-05f);
                            }
                            else
                            {
                                _8220 = _8205;
                            }
                            bool needUpTaps = _8220;
                            float topClear = 0.0f;
                            float overhang = 0.0f;
                            if (needUpTaps)
                            {
                                for (int i_6 = 0; i_6 < 9; i_6++)
                                {
                                    float2 qPx_1 = floor(clamp(pixel + (_8252[i_6].xy * sc), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                    float2 param_101 = qPx_1;
                                    float4 q_1 = positionAt(param_101);
                                    float distY = max(p_1.y - q_1.y, 1.0f);
                                    float openW = max(step(0.25f, q_1.w), smoothstep(18.0f, 36.0f, zSmooth - q_1.z));
                                    float slopeOpen = smoothstep(-0.2199999988079071044921875f, 0.519999980926513671875f, (zSmooth - q_1.z) / distY);
                                    float overT = (1.0f - openW) * smoothstep(0.1599999964237213134765625f, 0.85000002384185791015625f, (q_1.z - zSmooth) / distY);
                                    float wt_3 = _8252[i_6].z;
                                    topClear += ((openW + ((1.0f - openW) * slopeOpen)) * wt_3);
                                    overhang += (overT * wt_3);
                                }
                            }
                            float settleSolid = ((smoothstep(0.540000021457672119140625f - (0.119999997317790985107421875f * snowGrow), 0.839999973773956298828125f - (0.14000000059604644775390625f * snowGrow), solidFacing) * solidSupport) * notBushRim) * (1.0f - smoothstep(0.2800000011920928955078125f, 0.550000011920928955078125f, overhang));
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
                                float folGrow = clamp(folAmt / 1.14999997615814208984375f, 0.0f, 1.0f);
                                settleFoliage = smoothstep(0.540000021457672119140625f - (0.23999999463558197021484375f * folGrow), 0.86000001430511474609375f - (0.2199999988079071044921875f * folGrow), pillowField) * edgeSupport;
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
            if ((((((!ground) && mapped) && (!onRoof)) && (amount > 0.001000000047497451305389404296875f)) && (relZ > 0.07999999821186065673828125f)) && (organic < 0.5f))
            {
                float2 param_109 = lot * 5.0f;
                float ledge = ((2.0f * min(amount, 1.0f)) + (2.599999904632568359375f * deep)) * (0.75f + (0.5f * valueNoise(param_109)));
                for (int i_7 = 1; i_7 <= 4; i_7++)
                {
                    float rise = ((0.25f * float(i_7)) * ledge) * max(ambient_view.z, 0.25f);
                    float2 param_110 = floor(clamp(pixel - float2(0.0f, rise), 0.0f.xx, ambient_extent.xy - 1.0f.xx)) + 0.5f.xx;
                    float4 q_2 = positionAt(param_110);
                    bool _8536 = q_2.w >= 0.25f;
                    bool _8546;
                    if (!_8536)
                    {
                        _8546 = (centre.z - q_2.z) > 14.0f;
                    }
                    else
                    {
                        _8546 = _8536;
                    }
                    if (_8546)
                    {
                        float ledgeSnow = (((1.0f - (0.100000001490116119384765625f * float(i_7 - 1))) * rimGuard) * (1.0f - (2.0f * organic))) * (1.0f - poolWater);
                        ledgeShade = (0.1599999964237213134765625f + (0.1599999964237213134765625f * float(i_7))) * smoothstep(0.0f, 0.5f, ledgeSnow - settle);
                        settle = max(settle, ledgeSnow);
                        break;
                    }
                }
            }
            float wallBlock = 0.0f;
            if ((((!ground) && mapped) && (!onRoof)) && (settle > 9.9999997473787516355514526367188e-05f))
            {
                int storiesN = indoorStories();
                float solidWallR = lerp(0.119999997317790985107421875f, 0.4799999892711639404296875f, smoothstep(0.0599999986588954925537109375f, 0.2199999988079071044921875f, relZ));
                float wallR = (isFoliage > 0.25f) ? 0.10999999940395355224609375f : solidWallR;
                float2 param_111 = here.xy;
                float param_112 = here.z;
                float param_113 = wallR;
                wallBlock = nearIndoorWall(param_111, param_112, param_113);
                int maxCheckRow = min((storiesN - 1), max(1, int(floor(max(0.0f, relZ + 0.1500000059604644775390625f) / 2.9500000476837158203125f))));
                for (int r_1 = 0; (r_1 <= maxCheckRow) && (wallBlock < 0.25f); r_1++)
                {
                    float zr = (roofBase + (float(r_1) * 2.9500000476837158203125f)) + 0.100000001490116119384765625f;
                    float2 param_114 = here.xy;
                    float param_115 = zr;
                    float param_116 = wallR;
                    wallBlock = max(wallBlock, nearIndoorWall(param_114, param_115, param_116));
                    bool _8653 = isFoliage < 0.25f;
                    bool _8663;
                    if (_8653)
                    {
                        _8663 = relZ > ((float(r_1 + 1) * 2.9500000476837158203125f) - 0.1500000059604644775390625f);
                    }
                    else
                    {
                        _8663 = _8653;
                    }
                    if (_8663)
                    {
                        float2 wallXY = here.xy - (1.25f * max(0.0f, relZ - (float(r_1 + 1) * 2.9500000476837158203125f))).xx;
                        float3 param_117 = float3(wallXY, zr);
                        float2 param_118 = wallXY;
                        float param_119 = zr;
                        float param_120 = 0.519999980926513671875f;
                        wallBlock = max(wallBlock, max(indoors(param_117), nearIndoorWall(param_118, param_119, param_120)));
                    }
                }
            }
            settle *= (1.0f - smoothstep(0.0199999995529651641845703125f, 0.25f, wallBlock));
            float _8704;
            if (onRoof)
            {
                _8704 = lerp(0.87999999523162841796875f, 0.939999997615814208984375f, smoothstep(0.5f, 1.0499999523162841796875f, amount));
            }
            else
            {
                _8704 = lerp(0.87999999523162841796875f, 0.939999997615814208984375f, organic);
            }
            float capAlpha = _8704;
            float _8716;
            if (ground)
            {
                _8716 = capLying * winterOutdoor;
            }
            else
            {
                _8716 = clamp(((capLying * settle) * winterOutdoor) * capAlpha, 0.0f, 1.0f);
            }
            float cover = _8716;
            if (cover > 9.9999997473787516355514526367188e-05f)
            {
                float2 param_121 = (capLot * 0.2599999904632568359375f) + 9.0f.xx;
                float swell = valueNoise(param_121);
                float capShade = ((1.0f - capCrust) * lerp(0.0900000035762786865234375f, 0.039999999105930328369140625f, deep)) + ((1.0f - smoothstep(0.20000000298023223876953125f, 0.800000011920928955078125f, swell)) * 0.0900000035762786865234375f);
                float3 snow = lerp(float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), min(clamp(capShade, 0.0f, 0.300000011920928955078125f) + ledgeShade, 1.0f).xxx);
                float _8764;
                if (ground)
                {
                    _8764 = workLum;
                }
                else
                {
                    _8764 = max(workLum, 0.1599999964237213134765625f);
                }
                float objUnder = _8764;
                snow *= (1.0f + ((0.2800000011920928955078125f * (1.0f - (0.699999988079071044921875f * deep))) * (objUnder - 0.2199999988079071044921875f)));
                if (((!ground) && (!onRoof)) && (organic > 0.00999999977648258209228515625f))
                {
                    float pillowTop = smoothstep(0.4199999868869781494140625f, 0.819999992847442626953125f, pillowField);
                    float orgShade = clamp(((1.0f - pillowTop) * 0.4799999892711639404296875f) + ((1.0f - capCrust) * 0.0599999986588954925537109375f), 0.0f, 0.519999980926513671875f);
                    float3 snowOrg = lerp(float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), orgShade.xxx) * (0.959999978542327880859375f + (0.07999999821186065673828125f * smoothstep(0.014999999664723873138427734375f, 0.12999999523162841796875f, workLum)));
                    snow = lerp(snow, snowOrg, organic.xxx);
                }
                float daySun = max(0.0f, 1.0f - ambient_weather.w);
                float2 param_122 = capLot * 24.0f;
                float2 param_123 = (capLot * 41.0f) + 31.700000762939453125f.xx;
                float glint = smoothstep(0.680000007152557373046875f, 0.939999997615814208984375f, valueNoise(param_122) * valueNoise(param_123)) * daySun;
                snow += ((float3(0.0199999995529651641845703125f, 0.0240000002086162567138671875f, 0.034000001847743988037109375f) * glint) * winterOutdoor);
                float3 param_124 = dull;
                float3 param_125 = snow;
                float param_126 = cover;
                result = mixPerceptual(param_124, param_125, param_126);
            }
            else
            {
                result = dull;
            }
            if (poolWater > 0.00999999977648258209228515625f)
            {
                float coolT = smoothstep(0.0f, 0.4000000059604644775390625f, amount) * winterOutdoor;
                float3 param_127 = workSrc;
                float3 param_128 = float3(0.20000000298023223876953125f, 0.37999999523162841796875f, 0.540000021457672119140625f);
                float3 coldPool = lerp(workSrc, recolor(param_127, param_128), (0.3400000035762786865234375f * coolT).xxx);
                float2 param_129 = here.xy;
                int2 param_130 = sfSize;
                bool param_131 = false;
                float4 param_132;
                float4 param_133;
                sampleSnowFields(param_129, param_130, param_131, param_132, param_133);
                float4 sf0Pool = param_132;
                float4 sf1Pool = param_133;
                float rimBank = sf0Pool.y;
                float iceFreeze = smoothstep(0.319999992847442626953125f - (0.100000001490116119384765625f * rimBank), 1.0499999523162841796875f - (0.1500000059604644775390625f * rimBank), amount * (1.0f - (0.25f * covered))) * winterOutdoor;
                float3 iceCol = lerp(float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), (0.550000011920928955078125f + (0.25f * capCrust)).xxx) * clamp(0.7200000286102294921875f + (0.550000011920928955078125f * workLum), 0.680000007152557373046875f, 1.0499999523162841796875f);
                float3 icedPool = lerp(coldPool, iceCol, (iceFreeze * (0.4199999868869781494140625f + (0.2599999904632568359375f * rimBank))).xxx);
                result = lerp(result, icedPool, poolWater.xxx);
            }
            if ((!ground) && hasPartialSprite)
            {
                float3 B_win = spriteB;
                bool _8947;
                if (mapped)
                {
                    _8947 = groundMap.Load(int3(ip, 0)).x < 1.0f;
                }
                else
                {
                    _8947 = mapped;
                }
                bool _8968;
                if (_8947)
                {
                    float3 param_134 = spriteB;
                    bool _8953 = greenOf(param_134) > 0.0500000007450580596923828125f;
                    bool _8967;
                    if (!_8953)
                    {
                        bool _8958 = vacLot > 0.5f;
                        bool _8966;
                        if (_8958)
                        {
                            _8966 = spriteB.z > spriteB.x;
                        }
                        else
                        {
                            _8966 = _8958;
                        }
                        _8967 = _8966;
                    }
                    else
                    {
                        _8967 = _8953;
                    }
                    _8968 = _8967;
                }
                else
                {
                    _8968 = _8947;
                }
                if (_8968)
                {
                    float gKey = ((0.62000000476837158203125f - groundMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
                    float2 param_135 = centre.xy;
                    float param_136 = gKey;
                    bool param_137 = true;
                    float2 param_138 = ambient_frame.xy;
                    float3 hereG = lotPoint(param_135, param_136, param_137, param_138);
                    float3 param_139 = hereG;
                    float3 param_140 = hereG;
                    float gWinOut = min(1.0f - indoors(param_139), surfaceSkyExposure(param_140));
                    if (gWinOut > 0.0f)
                    {
                        float2 param_141 = hereG.xy;
                        float2 gLot = lotSource(param_141);
                        float2 param_142 = hereG.xy;
                        float gOver = smoothstep(0.300000011920928955078125f, 0.89999997615814208984375f, topAt(param_142) - hereG.z);
                        float3 param_143 = spriteB;
                        float2 param_144 = hereG.xy;
                        float param_145 = 1.0f;
                        float param_146 = vacLot;
                        int2 param_147 = sfSize;
                        float param_148;
                        float param_149;
                        float param_150;
                        float param_151;
                        float param_152;
                        float param_153;
                        evalGroundTerms(param_143, param_144, param_145, param_146, param_147, param_148, param_149, param_150, param_151, param_152, param_153);
                        float gVacSnow = param_148;
                        float gEarth = param_149;
                        float gWear = param_150;
                        float gGrn = param_151;
                        float gLum = param_152;
                        float gWTile = param_153;
                        float2 param_154 = gLot;
                        float3 param_155 = spriteB;
                        float3 param_156 = hereG;
                        float2 param_157 = gLot;
                        float param_158 = gLum;
                        float param_159 = gGrn;
                        float param_160 = snowCrust(param_154);
                        float param_161 = gVacSnow;
                        float param_162 = gOver;
                        bool param_163 = true;
                        float param_164 = amount;
                        float param_165 = gWTile;
                        float3 gDull = winterDullColor(param_155, param_156, param_157, param_158, param_159, param_160, param_161, param_162, param_163, param_164, param_165);
                        float3 param_166 = spriteB;
                        float3 param_167 = gDull;
                        float param_168 = gLum;
                        float3 param_169 = hereG;
                        float param_170 = hereG.z;
                        float param_171 = 0.0f;
                        float param_172 = amount;
                        float param_173 = deep;
                        float param_174 = gEarth;
                        float param_175 = gWear;
                        float param_176 = gVacSnow;
                        bool param_177 = true;
                        int2 param_178 = sfSize;
                        float param_179;
                        float param_180;
                        float param_181;
                        float3 _9107 = marchSnowDrift(param_166, param_167, param_168, param_169, param_170, param_171, param_172, param_173, param_174, param_175, param_176, param_177, param_178, param_179, param_180, param_181);
                        float gEdge = param_179;
                        float gHitT = param_180;
                        float gHitS = param_181;
                        float3 gMarch = _9107;
                        B_win = lerp(spriteB, gMarch, gWinOut.xxx);
                    }
                }
                result = (result * sp.w) + (B_win * (1.0f - sp.w));
            }
            if (!ground)
            {
                if (!hasClampedBaseG)
                {
                    float2 param_182 = here.xy;
                    float param_183 = ambient_contact.w;
                    float2 param_184 = here.xy;
                    float param_185 = terrainBaseClamped(param_182, param_183);
                    clampedBaseG = terrainBaseAt(param_184, param_185);
                    hasClampedBaseG = true;
                }
                float _9148;
                if (mapped)
                {
                    _9148 = max(0.0f, here.z - clampedBaseG);
                }
                else
                {
                    _9148 = 1.0f;
                }
                float h0Cap = _9148;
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
                    float2 param_186 = pixel;
                    float terrain = groundAt(param_186);
                    float _9204;
                    if (terrain > (-10000.0f))
                    {
                        float2 param_187 = centre.xy;
                        float param_188 = terrain / 27.7128124237060546875f;
                        bool param_189 = true;
                        float2 param_190 = ambient_frame.xy;
                        _9204 = lotPoint(param_187, param_188, param_189, param_190).z;
                    }
                    else
                    {
                        float2 param_191 = here.xy;
                        float param_192 = ambient_contact.w;
                        _9204 = terrainBaseClamped(param_191, param_192);
                    }
                    float fallbackBase = _9204;
                    float2 param_193 = here.xy;
                    float param_194 = fallbackBase;
                    clampedBaseG = terrainBaseAt(param_193, param_194);
                    hasClampedBaseG = true;
                }
                base = clampedBaseG;
            }
            float _9238;
            if (ground)
            {
                _9238 = 0.0f;
            }
            else
            {
                _9238 = max(0.0f, here.z - base);
            }
            float h0 = _9238;
            float3 param_195 = workSrc;
            float3 param_196 = result;
            float param_197 = workLum;
            float3 param_198 = here;
            float param_199 = base;
            float param_200 = h0;
            float param_201 = amount;
            float param_202 = deep;
            float param_203 = earthMask;
            float param_204 = terrainWear;
            float param_205 = isVacSnowLot;
            bool param_206 = ground;
            int2 param_207 = sfSize;
            float param_208;
            float param_209;
            float param_210;
            float3 _9280 = marchSnowDrift(param_195, param_196, param_197, param_198, param_199, param_200, param_201, param_202, param_203, param_204, param_205, param_206, param_207, param_208, param_209, param_210);
            float mEdge = param_208;
            float mHitT = param_209;
            float mHitS = param_210;
            result = _9280;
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
        float3 _9322 = abs(result - src);
        if (all(bool3(_9322.x < 9.9999997473787516355514526367188e-05f.xxx.x, _9322.y < 9.9999997473787516355514526367188e-05f.xxx.y, _9322.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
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
    float3 _9357 = abs(result - src);
    if (all(bool3(_9357.x < 9.9999997473787516355514526367188e-05f.xxx.x, _9357.y < 9.9999997473787516355514526367188e-05f.xxx.y, _9357.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
    {
        color = orig;
        return;
    }
    float3 param_211 = result;
    color = float4(litOutdoor(param_211), 1.0f);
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
