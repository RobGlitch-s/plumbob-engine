static const float2 _2493[4] = { float2(1.0f, 0.0f), float2(-1.0f, 0.0f), float2(0.0f, 1.0f), float2(0.0f, -1.0f) };
static const float3 _6464[14] = { float3(-3.5f, -2.5f, 1.0f), float3(3.5f, -2.5f, 1.0f), float3(-3.5f, 2.5f, 1.0f), float3(3.5f, 2.5f, 1.0f), float3(0.0f, -6.5f, 1.2999999523162841796875f), float3(0.0f, 6.5f, 1.2999999523162841796875f), float3(-6.5f, 0.0f, 1.0f), float3(6.5f, 0.0f, 1.0f), float3(-9.5f, -6.5f, 0.800000011920928955078125f), float3(9.5f, -6.5f, 0.800000011920928955078125f), float3(-9.5f, 6.5f, 0.800000011920928955078125f), float3(9.5f, 6.5f, 0.800000011920928955078125f), float3(0.0f, -12.5f, 0.75f), float3(0.0f, 12.5f, 0.75f) };
static const float3 _7141[9] = { float3(0.0f, -4.5f, 0.1599999964237213134765625f), float3(-3.5f, -5.5f, 0.119999997317790985107421875f), float3(3.5f, -5.5f, 0.119999997317790985107421875f), float3(0.0f, -9.5f, 0.180000007152557373046875f), float3(-5.5f, -10.5f, 0.10999999940395355224609375f), float3(5.5f, -10.5f, 0.10999999940395355224609375f), float3(0.0f, -15.5f, 0.100000001490116119384765625f), float3(-4.5f, -15.5f, 0.0500000007450580596923828125f), float3(4.5f, -15.5f, 0.0500000007450580596923828125f) };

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
Texture2D<float4> builtSurfaceMap : register(t12, space2);
SamplerState _builtSurfaceMap_sampler : register(s12, space2);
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
    float _240;
    if (terrain)
    {
        _240 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _240 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _240;
    float _264;
    if (terrain)
    {
        _264 = key;
    }
    else
    {
        _264 = key - (0.800000011920928955078125f * h);
    }
    float s = _264;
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
    int _474;
    if ((orient & 1) == 0)
    {
        _474 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _474 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _474;
    int margin = int(ambient_frame.w + 0.5f);
    int _496;
    if (hTiles > 0)
    {
        _496 = hTiles + (2 * margin);
    }
    else
    {
        _496 = size.x;
    }
    return _496;
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _534 = (row < 0) || (row >= stories);
    bool _541;
    if (!_534)
    {
        _541 = at.x < 0;
    }
    else
    {
        _541 = _534;
    }
    bool _548;
    if (!_541)
    {
        _548 = at.y < 0;
    }
    else
    {
        _548 = _541;
    }
    bool _557;
    if (!_548)
    {
        _557 = at.x >= size.x;
    }
    else
    {
        _557 = _548;
    }
    bool _565;
    if (!_557)
    {
        _565 = at.y >= bandH;
    }
    else
    {
        _565 = _557;
    }
    if (_565)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _576 = band < 0;
    bool _587;
    if (!_576)
    {
        _587 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _587 = _576;
    }
    if (_587)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

float indoors(float3 lot)
{
    uint _613_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _613_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _666;
    float _679;
    float2 _793;
    float2 _801;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _666 = f.x;
        }
        else
        {
            _666 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _679 = f.y;
        }
        else
        {
            _679 = 1.0f - f.y;
        }
        float weight = _666 * _679;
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
            _793 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _801 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _811 = (part == 3).xx;
                _801 = float2(_811.x ? (-1.0f).xx.x : 1.0f.xx.x, _811.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _793 = _801;
        }
        float2 toward = _793;
        sum += (weight * smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((lot.xy + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward)));
    }
    return sum;
}

float architecturalExposure(float3 _point)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _948;
    if (orientation == 1)
    {
        _948 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _962;
        if (orientation == 2)
        {
            _962 = size - _point.xy;
        }
        else
        {
            float2 _972;
            if (orientation == 3)
            {
                _972 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _972 = _point.xy;
            }
            _962 = _972;
        }
        _948 = _962;
    }
    float2 source_1 = _948;
    bool _992 = any(bool2(source_1.x < 0.0f.xx.x, source_1.y < 0.0f.xx.y));
    bool _1000;
    if (!_992)
    {
        _1000 = any(bool2(source_1.x >= size.x, source_1.y >= size.y));
    }
    else
    {
        _1000 = _992;
    }
    if (_1000)
    {
        return 1.0f;
    }
    uint _1008_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1008_dummy_parameter));
    bool _1015 = mapSize.y >= (mapSize.x * 2);
    bool _1021;
    if (_1015)
    {
        _1021 = mapSize.x > 1;
    }
    else
    {
        _1021 = _1015;
    }
    bool hasBand1 = _1021;
    int2 _1024;
    if (hasBand1)
    {
        _1024 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1024 = mapSize;
    }
    int2 baseSize = _1024;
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
    uint _1617_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _1617_dummy_parameter));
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
    float2 _1724;
    if (part == 1)
    {
        _1724 = float2(1.0f, -1.0f);
    }
    else
    {
        float2 _1730;
        if (part == 2)
        {
            _1730 = float2(-1.0f, 1.0f);
        }
        else
        {
            bool2 _1736 = (part == 3).xx;
            _1730 = float2(_1736.x ? (-1.0f).xx.x : 1.0f.xx.x, _1736.y ? (-1.0f).xx.y : 1.0f.xx.y);
        }
        _1724 = _1730;
    }
    float2 toward = _1724;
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
    float2 _895;
    if (orientation == 1)
    {
        _895 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _909;
        if (orientation == 2)
        {
            _909 = size - camera;
        }
        else
        {
            float2 _918;
            if (orientation == 3)
            {
                _918 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _918 = camera;
            }
            _909 = _918;
        }
        _895 = _909;
    }
    return _895;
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
    uint _1853_dummy_parameter;
    int2 sSize = int2(spvTextureSize(surMask, uint(0), _1853_dummy_parameter));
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
        float _1930;
        float _1943;
        float _1958;
        float _1971;
        float _1986;
        float _1999;
        for (int i = 0; i < 4; i++)
        {
            int2 at = clamp(base + int2(i & 1, i >> 1), int2(0, 0), sSize - int2(1, 1));
            int code = int((surMask.Load(int3(at, 0)).x * 255.0f) + 0.5f);
            if ((i & 1) == 1)
            {
                _1930 = fp.x;
            }
            else
            {
                _1930 = 1.0f - fp.x;
            }
            if ((i >> 1) == 1)
            {
                _1943 = fp.y;
            }
            else
            {
                _1943 = 1.0f - fp.y;
            }
            float wp = _1930 * _1943;
            if ((i & 1) == 1)
            {
                _1958 = fc.x;
            }
            else
            {
                _1958 = 1.0f - fc.x;
            }
            if ((i >> 1) == 1)
            {
                _1971 = fc.y;
            }
            else
            {
                _1971 = 1.0f - fc.y;
            }
            float wc = _1958 * _1971;
            if ((i & 1) == 1)
            {
                _1986 = fracCell.x;
            }
            else
            {
                _1986 = 1.0f - fracCell.x;
            }
            if ((i >> 1) == 1)
            {
                _1999 = fracCell.y;
            }
            else
            {
                _1999 = 1.0f - fracCell.y;
            }
            float ww = _1986 * _1999;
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
    uint _1811_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _1811_dummy_parameter)));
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
    bool _3114 = isGroundF > 0.5f;
    bool _3120;
    if (_3114)
    {
        _3120 = sfSize.x > 4;
    }
    else
    {
        _3120 = _3114;
    }
    if (_3120)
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
    float _3154;
    if ((((isGroundF > 0.5f) && (pavedHere < 0.3499999940395355224609375f)) && (cementHere < 0.3499999940395355224609375f)) && (waterHere < 0.100000001490116119384765625f))
    {
        _3154 = smoothstep(0.319999992847442626953125f, 0.519999980926513671875f, c.z) * smoothstep(0.00999999977648258209228515625f, 0.0500000007450580596923828125f, c.z - c.x);
    }
    else
    {
        _3154 = 0.0f;
    }
    float vacSnowBlue = _3154;
    isVacSnowLot = clamp(max(vacLot, vacSnowBlue), 0.0f, 1.0f);
    float warmOverGreen = smoothstep(-0.00999999977648258209228515625f, 0.039999999105930328369140625f, (c.x - c.y) / max(c.x, 0.0500000007450580596923828125f));
    float vacWarmth = (c.x - c.z) / max(c.x + c.z, 0.0500000007450580596923828125f);
    float naturalEarth = max(greenOut, smoothstep(0.3400000035762786865234375f, 0.519999980926513671875f, vacWarmth)) * (1.0f - pondBlue);
    earthMask = (isGroundF * clamp(max(naturalEarth, isVacSnowLot * (1.0f - pondBlue)), 0.0f, 1.0f)) * (1.0f - cementHere);
    float _3229;
    if (((isGroundF > 0.5f) && (pavedHere < 0.3499999940395355224609375f)) && (pondBlue < 0.25f))
    {
        _3229 = (((warmOverGreen * smoothstep(0.014999999664723873138427734375f, 0.23999999463558197021484375f, vacWarmth)) * smoothstep(0.02999999932944774627685546875f, 0.100000001490116119384765625f, c.x)) * isVacSnowLot) * (1.0f - cementHere);
    }
    else
    {
        _3229 = 0.0f;
    }
    float vacDirt = _3229;
    float _3260;
    if ((((isGroundF > 0.5f) && (pavedHere < 0.3499999940395355224609375f)) && (waterHere < 0.100000001490116119384765625f)) && (pondBlue < 0.25f))
    {
        _3260 = (((smoothstep(0.7599999904632568359375f, 1.12000000476837158203125f, c.x / max(c.y, 0.014999999664723873138427734375f)) * smoothstep(0.4199999868869781494140625f, 0.579999983310699462890625f, vacWarmth)) * smoothstep(0.014999999664723873138427734375f, 0.04500000178813934326171875f, max(c.x, c.y))) * (1.0f - isVacSnowLot)) * (1.0f - cementHere);
    }
    else
    {
        _3260 = 0.0f;
    }
    float homeWear = _3260;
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
        bool _2349 = sp.w > 0.0040000001899898052215576171875f;
        bool _2356;
        if (_2349)
        {
            _2356 = sp.w < 0.9900000095367431640625f;
        }
        else
        {
            _2356 = _2349;
        }
        if (_2356)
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
    bool _2410 = px.x < 0.5f;
    bool _2417;
    if (!_2410)
    {
        _2417 = px.y < 0.5f;
    }
    else
    {
        _2417 = _2410;
    }
    bool _2427;
    if (!_2417)
    {
        _2427 = px.x >= (ambient_extent.x - 0.5f);
    }
    else
    {
        _2427 = _2417;
    }
    bool _2437;
    if (!_2427)
    {
        _2437 = px.y >= (ambient_extent.y - 0.5f);
    }
    else
    {
        _2437 = _2427;
    }
    if (_2437)
    {
        return smoothstep(0.550000011920928955078125f, 0.89999997615814208984375f, wTile);
    }
    int2 maxI = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 ip0 = clamp(int2(floor(px)), int2(0, 0), maxI);
    uint _2461_dummy_parameter;
    bool hasSprite = int2(spvTextureSize(spriteMap, uint(0), _2461_dummy_parameter)).x > 4;
    if (depthMap.Load(int3(ip0, 0)).x < 1.0f)
    {
        float stepPx = max(2.0f, 3.0f * ambient_view.z);
        float acc = 0.0f;
        float wSum = 0.0f;
        for (int k = 0; k < 4; k++)
        {
            int2 np = clamp(int2(floor(px + (_2493[k] * stepPx))), int2(0, 0), maxI);
            if (depthMap.Load(int3(np, 0)).x >= 1.0f)
            {
                int2 param = np;
                int2 param_1 = maxI;
                bool param_2 = hasSprite;
                float _2520 = samplePondWaterTap(param, param_1, param_2);
                acc += _2520;
                wSum += 1.0f;
            }
        }
        float _2529;
        if (wSum > 0.0f)
        {
            _2529 = acc / wSum;
        }
        else
        {
            _2529 = smoothstep(0.550000011920928955078125f, 0.89999997615814208984375f, wTile);
        }
        return _2529;
    }
    float2 t = px - 0.5f.xx;
    int2 b = int2(floor(t));
    float2 f = t - float2(b);
    float sum = 0.0f;
    float _2576;
    float _2589;
    float _2607;
    for (int i = 0; i < 4; i++)
    {
        int2 cIdx = clamp(b + int2(i & 1, i >> 1), int2(0, 0), maxI);
        if ((i & 1) == 1)
        {
            _2576 = f.x;
        }
        else
        {
            _2576 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _2589 = f.y;
        }
        else
        {
            _2589 = 1.0f - f.y;
        }
        float w = _2576 * _2589;
        if (depthMap.Load(int3(cIdx, 0)).x >= 1.0f)
        {
            int2 param_3 = cIdx;
            int2 param_4 = maxI;
            bool param_5 = hasSprite;
            float _2616 = samplePondWaterTap(param_3, param_4, param_5);
            _2607 = _2616;
        }
        else
        {
            int2 param_6 = ip0;
            int2 param_7 = maxI;
            bool param_8 = hasSprite;
            float _2624 = samplePondWaterTap(param_6, param_7, param_8);
            _2607 = _2624;
        }
        float tap = _2607;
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
    bool3 _3638 = (isGround && (isVacSnowLot < 0.5f)).xxx;
    float3 targetHue = float3(_3638.x ? float3(0.310000002384185791015625f, 0.37999999523162841796875f, 0.2800000011920928955078125f).x : float3(0.300000011920928955078125f, 0.4199999868869781494140625f, 0.36000001430511474609375f).x, _3638.y ? float3(0.310000002384185791015625f, 0.37999999523162841796875f, 0.2800000011920928955078125f).y : float3(0.300000011920928955078125f, 0.4199999868869781494140625f, 0.36000001430511474609375f).y, _3638.z ? float3(0.310000002384185791015625f, 0.37999999523162841796875f, 0.2800000011920928955078125f).z : float3(0.300000011920928955078125f, 0.4199999868869781494140625f, 0.36000001430511474609375f).z);
    float3 param_44 = c;
    float3 param_45 = targetHue;
    return lerp(c, recolor(param_44, param_45), ((0.37999999523162841796875f * greenVal) * snowPresence).xxx);
}

float groundAt(float2 pixel)
{
    int2 ip = clamp(int2(floor(pixel)), int2(0, 0), max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0)));
    float ground = groundMap.Load(int3(ip, 0)).x;
    float _439;
    if (ground < 1.0f)
    {
        _439 = (((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w) * 27.7128124237060546875f;
    }
    else
    {
        _439 = -100000.0f;
    }
    return _439;
}

float terrainBaseAt(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1163;
    if (orientation == 1)
    {
        _1163 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1177;
        if (orientation == 2)
        {
            _1177 = size - _point;
        }
        else
        {
            float2 _1186;
            if (orientation == 3)
            {
                _1186 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1186 = _point;
            }
            _1177 = _1186;
        }
        _1163 = _1177;
    }
    float2 source_1 = _1163;
    bool _1204 = any(bool2(source_1.x < 0.0f.xx.x, source_1.y < 0.0f.xx.y));
    bool _1212;
    if (!_1204)
    {
        _1212 = any(bool2(source_1.x >= size.x, source_1.y >= size.y));
    }
    else
    {
        _1212 = _1204;
    }
    if (_1212)
    {
        return fallback;
    }
    uint _1220_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1220_dummy_parameter));
    bool _1227 = mapSize.y >= (mapSize.x * 2);
    bool _1233;
    if (_1227)
    {
        _1233 = mapSize.x > 1;
    }
    else
    {
        _1233 = _1227;
    }
    int2 _1234;
    if (_1233)
    {
        _1234 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1234 = mapSize;
    }
    int2 baseSize = _1234;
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
    uint _514_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _514_dummy_parameter));
    int2 param = size;
    int bandH = indoorBandH(param);
    return max(1, (size.y / max(1, (5 * bandH))));
}

float nearIndoorWall(float2 xy, float z, float radius)
{
    float w = 0.0f;
    float _2770;
    float _2780;
    for (int i = 0; i < 4; i++)
    {
        if (i == 0)
        {
            _2770 = 1.0f;
        }
        else
        {
            _2770 = (i == 1) ? (-1.0f) : 0.0f;
        }
        if (i == 2)
        {
            _2780 = 1.0f;
        }
        else
        {
            _2780 = (i == 3) ? (-1.0f) : 0.0f;
        }
        float2 card = float2(_2770, _2780) * radius;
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
    uint _2256_dummy_parameter;
    int2 size = int2(spvTextureSize(trailMap, uint(0), _2256_dummy_parameter));
    if (size.x < 4)
    {
        return 0.0f;
    }
    float2 param = at;
    float2 lotPt = lotSource(param);
    float2 texel = ((lotPt + 1.0f.xx) * 32.0f) - 0.5f.xx;
    bool _2277 = texel.x < (-0.5f);
    bool _2284;
    if (!_2277)
    {
        _2284 = texel.y < (-0.5f);
    }
    else
    {
        _2284 = _2277;
    }
    bool _2295;
    if (!_2284)
    {
        _2295 = texel.x > (float(size.x) - 0.5f);
    }
    else
    {
        _2295 = _2284;
    }
    bool _2306;
    if (!_2295)
    {
        _2306 = texel.y > (float(size.y) - 0.5f);
    }
    else
    {
        _2306 = _2295;
    }
    if (_2306)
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
    float _2854;
    if (onset <= 0.001000000047497451305389404296875f)
    {
        _2854 = 0.0f;
    }
    else
    {
        _2854 = (full * onset) * (0.839999973773956298828125f + (0.319999992847442626953125f * windSwell));
    }
    return _2854;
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
    float _3045;
    if (sf1.x > 0.008000000379979610443115234375f)
    {
        float2 param_9 = q;
        float param_10 = base;
        float param_11 = sf1.x;
        _3045 = pondBasinKeep(param_9, param_10, param_11);
    }
    else
    {
        _3045 = 1.0f;
    }
    float waterKeep = _3045;
    float snow = (((((full * onset) * outside) * depthScale) * (1.0f + (0.1599999964237213134765625f * bank))) * paveKeep) * waterKeep;
    if (snow <= 0.001000000047497451305389404296875f)
    {
        return 0.0f;
    }
    float _3080;
    if (hasTrail)
    {
        float2 param_12 = q;
        _3080 = snow - (min(0.02500000037252902984619140625f, snow * 0.5f) * pressedAt(param_12));
    }
    else
    {
        _3080 = snow;
    }
    return _3080;
}

float3 marchSnowDrift(float3 srcCol, inout float3 baseCol, float lumVal, float3 pt, float baseZ, float h0, float amount, float deep, float earthMask, float terrainWear, float isVacSnowLot, bool isGround, int2 sfSize, float capCoverage, out float outEdge, out float outHitT, out float outHitS)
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
        bool _3688 = pt.z < (baseZ - 0.0199999995529651641845703125f);
        bool _3701;
        if (_3688)
        {
            float2 param = pt.xy;
            float param_1 = baseZ + 0.100000001490116119384765625f;
            float param_2 = 0.119999997317790985107421875f;
            _3701 = nearIndoorWall(param, param_1, param_2) >= 0.0500000007450580596923828125f;
        }
        else
        {
            _3701 = _3688;
        }
        if (_3701)
        {
            return baseCol;
        }
        float _3717;
        for (int i = 0; i < 3; i++)
        {
            if (i == 0)
            {
                _3717 = 0.07999999821186065673828125f;
            }
            else
            {
                _3717 = (i == 1) ? 0.20000000298023223876953125f : 0.319999992847442626953125f;
            }
            float toCamera = _3717;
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
    uint _3800_dummy_parameter;
    bool hasTrail = int2(spvTextureSize(trailMap, uint(0), _3800_dummy_parameter)).x > 1;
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
        bool _3867 = min(sf0A.x, sf0B.x) > 0.999000012874603271484375f;
        bool _3882;
        if (_3867)
        {
            _3882 = max(max(sf0A.y, sf0B.y), max(sf0A.z, sf0B.z)) <= 9.9999997473787516355514526367188e-05f;
        }
        else
        {
            _3882 = _3867;
        }
        bool _3891;
        if (_3882)
        {
            _3891 = max(sf0A.w, sf0B.w) <= 9.9999997473787516355514526367188e-05f;
        }
        else
        {
            _3891 = _3882;
        }
        if (_3891)
        {
            bool _3899 = max(sf1A.x, sf1B.x) <= 9.9999997473787516355514526367188e-05f;
            bool _3912;
            if (_3899)
            {
                float3 param_23 = float3(pt.xy, baseZ + 0.100000001490116119384765625f);
                _3912 = surfaceSkyExposure(param_23) > 0.999000012874603271484375f;
            }
            else
            {
                _3912 = _3899;
            }
            bool _3924;
            if (_3912)
            {
                float3 param_24 = float3(farPt, baseZ + 0.100000001490116119384765625f);
                _3924 = surfaceSkyExposure(param_24) > 0.999000012874603271484375f;
            }
            else
            {
                _3924 = _3912;
            }
            bool _3950;
            if (_3924)
            {
                bool _3928 = !hasTrail;
                bool _3949;
                if (!_3928)
                {
                    float2 param_25 = pt.xy;
                    float _3935 = pressedAt(param_25);
                    bool _3936 = _3935 <= 0.0f;
                    bool _3948;
                    if (_3936)
                    {
                        float2 param_26 = pt.xy + (0.5f * maxOff).xx;
                        _3948 = pressedAt(param_26) <= 0.0f;
                    }
                    else
                    {
                        _3948 = _3936;
                    }
                    _3949 = _3948;
                }
                else
                {
                    _3949 = _3928;
                }
                _3950 = _3949;
            }
            else
            {
                _3950 = _3924;
            }
            if (_3950)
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
                    bool _3999 = !hasTrail;
                    bool _4007;
                    if (!_3999)
                    {
                        float2 param_33 = candQ;
                        _4007 = pressedAt(param_33) <= 0.0f;
                    }
                    else
                    {
                        _4007 = _3999;
                    }
                    if (_4007)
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
        int _4082 = steps - 1;
        for (int i_1 = _4082; i_1 >= 0; i_1--)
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
        float _4164;
        if (nextS >= 0.0f)
        {
            _4164 = smoothstep((0.7200000286102294921875f * dt) + 0.017999999225139617919921875f, (0.7200000286102294921875f * dt) + 0.05200000107288360595703125f, hitS - nextS);
        }
        else
        {
            _4164 = 0.0f;
        }
        faceBlend = _4164;
        float _4183;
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
            _4183 = snowHeight(param_57, param_58, param_59, param_60, param_61, param_62, param_63, param_64);
        }
        else
        {
            _4183 = h0 + (0.4000000059604644775390625f * hitT);
        }
        float s0 = _4183;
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
    float _4275;
    if (isGround)
    {
        _4275 = qSf0.w;
    }
    else
    {
        _4275 = 0.0f;
    }
    float qPaved = _4275;
    float _4284;
    if (isGround)
    {
        _4284 = qSf1.y;
    }
    else
    {
        _4284 = 0.0f;
    }
    float qCement = _4284;
    float _4293;
    if (isGround)
    {
        _4293 = 1.0f - smoothstep(0.014999999664723873138427734375f, 0.085000000894069671630859375f, hitS);
    }
    else
    {
        _4293 = 0.0f;
    }
    float thinTaper = _4293;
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
    float _4422;
    if (isGround)
    {
        float3 param_99 = srcCol;
        _4422 = clamp(max(qCement, smoothstep(0.1599999964237213134765625f, 0.319999992847442626953125f, lumVal) * (1.0f - smoothstep(0.02999999932944774627685546875f, 0.119999997317790985107421875f, greenOf(param_99)))), 0.0f, 1.0f);
    }
    else
    {
        _4422 = 0.0f;
    }
    float greySlab = _4422;
    float _4440;
    if (isGround)
    {
        _4440 = lerp(min(lumVal, 0.2199999988079071044921875f), 0.0900000035762786865234375f, greySlab);
    }
    else
    {
        _4440 = 0.20999999344348907470703125f;
    }
    float under = _4440;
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
    float _4572;
    if ((!analyticDone) && hasTrail)
    {
        float2 param_103 = q;
        _4572 = pressedAt(param_103);
    }
    else
    {
        _4572 = 0.0f;
    }
    float pressed = _4572;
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
    float3 param_108 = srcCol;
    float pondWater = pondWaterOf(param_108);
    float normSnow = hitS / 0.054999999701976776123046875f;
    float2 param_109 = (lq * 22.0f) + 4.099999904632568359375f.xx;
    float2 param_110 = (lq * 39.0f) + 13.69999980926513671875f.xx;
    float tuft = (valueNoise(param_109) * 0.64999997615814208984375f) + (valueNoise(param_110) * 0.3499999940395355224609375f);
    float3 param_111 = srcCol;
    float grassBlade = (greenOf(param_111) * (1.0f - pondWater)) * clamp((0.449999988079071044921875f * smoothstep(0.039999999105930328369140625f, 0.1599999964237213134765625f, lumVal)) + (0.550000011920928955078125f * tuft), 0.0f, 1.0f);
    float roughness = lerp(grassBlade, max(grassBlade, 0.300000011920928955078125f + (0.4000000059604644775390625f * tuft)), greySlab);
    float _4721;
    if (qPaved > 0.00999999977648258209228515625f)
    {
        _4721 = 0.550000011920928955078125f + (0.449999988079071044921875f * tuft);
    }
    else
    {
        _4721 = 1.0f;
    }
    float stoneGrain = _4721;
    float dust = smoothstep(0.02999999932944774627685546875f, 0.319999992847442626953125f, normSnow * stoneGrain) * (1.0f - ((0.4799999892711639404296875f * roughness) * (1.0f - smoothstep(0.2199999988079071044921875f, 0.62000000476837158203125f, normSnow))));
    float blanket = smoothstep(0.2199999988079071044921875f + (0.100000001490116119384765625f * roughness), 0.62000000476837158203125f, normSnow);
    baseCol *= lerp(1.0f, 0.300000011920928955078125f, greySlab * smoothstep(0.119999997317790985107421875f, 0.449999988079071044921875f, normSnow));
    float edge = clamp(lerp(0.449999988079071044921875f * dust, 1.0f, blanket), 0.0f, 1.0f);
    outEdge = edge;
    outHitT = hitT;
    outHitS = hitS;
    float extra = max(0.0f, edge - capCoverage) / max(1.0f - capCoverage, 9.9999997473787516355514526367188e-05f);
    float3 param_112 = baseCol;
    float3 param_113 = seen;
    float param_114 = extra;
    return mixPerceptual(param_112, param_113, param_114);
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _1298 = size.x <= 0.0f;
    bool _1305;
    if (!_1298)
    {
        _1305 = size.y <= 0.0f;
    }
    else
    {
        _1305 = _1298;
    }
    if (_1305)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _1318;
    if (orientation == 1)
    {
        _1318 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1332;
        if (orientation == 2)
        {
            _1332 = size - _point;
        }
        else
        {
            float2 _1341;
            if (orientation == 3)
            {
                _1341 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1341 = _point;
            }
            _1332 = _1341;
        }
        _1318 = _1332;
    }
    float2 source_1 = _1318;
    uint _1360_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1360_dummy_parameter));
    bool _1367 = mapSize.y >= (mapSize.x * 2);
    bool _1373;
    if (_1367)
    {
        _1373 = mapSize.x > 1;
    }
    else
    {
        _1373 = _1367;
    }
    int2 _1374;
    if (_1373)
    {
        _1374 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1374 = mapSize;
    }
    int2 baseSize = _1374;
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
    bool _4807 = pixel.x >= ambient_extent.x;
    bool _4816;
    if (!_4807)
    {
        _4816 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _4816 = _4807;
    }
    if (_4816)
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
    float4 built = builtSurfaceMap.Load(int3(ip, 0));
    int kind = int((built.w * 4.0f) + 0.5f);
    bool onRoof = kind == 3;
    bool _4856 = !onRoof;
    bool _4862;
    if (_4856)
    {
        _4862 = centre.w > 0.25f;
    }
    else
    {
        _4862 = _4856;
    }
    bool ground = _4862;
    bool mapped = ambient_sunLot.w > 0.0f;
    float _4869;
    if (ground)
    {
        _4869 = ((0.62000000476837158203125f - groundMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
    }
    else
    {
        _4869 = (0.62000000476837158203125f - depthMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f;
    }
    float key = _4869;
    float2 param_2 = centre.xy;
    float param_3 = key;
    bool param_4 = ground;
    float2 param_5 = ambient_frame.xy;
    float3 here = lotPoint(param_2, param_3, param_4, param_5);
    float _4909;
    if (mapped && (!onRoof))
    {
        float3 param_6 = here;
        _4909 = indoors(param_6);
    }
    else
    {
        _4909 = 0.0f;
    }
    float inHere = _4909;
    float _4919;
    if (mapped)
    {
        _4919 = 1.0f - inHere;
    }
    else
    {
        _4919 = 1.0f;
    }
    float outdoor = _4919;
    if ((mapped && (!ground)) && (!onRoof))
    {
        float3 param_7 = here - float3(0.0f, 0.0f, 0.25f);
        outdoor = min(outdoor, 1.0f - indoors(param_7));
    }
    if (outdoor <= 0.0f)
    {
        color = orig;
        return;
    }
    float _4954;
    if (mapped && (!onRoof))
    {
        float3 _4958;
        if (ground)
        {
            _4958 = here;
        }
        else
        {
            _4958 = here + float3(0.0f, 0.0f, 0.449999988079071044921875f);
        }
        float3 param_8 = _4958;
        _4954 = surfaceSkyExposure(param_8);
    }
    else
    {
        _4954 = 1.0f;
    }
    float skyExposed = _4954;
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
        uint _5001_dummy_parameter;
        int2 sfSize = int2(spvTextureSize(snowField0, uint(0), _5001_dummy_parameter));
        float4 sf0Here = float4(1.0f, 0.0f, 0.0f, 0.0f);
        float4 sf1Dummy = 0.0f.xxxx;
        bool _5011;
        if (ground)
        {
            _5011 = sfSize.x > 4;
        }
        else
        {
            _5011 = ground;
        }
        if (_5011)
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
        bool _5049;
        if (mapped)
        {
            bool _5035;
            if (ground)
            {
                _5035 = sfSize.x > 4;
            }
            else
            {
                _5035 = ground;
            }
            bool _5041;
            if (_5035)
            {
                _5041 = sf0Here.y <= 9.9999997473787516355514526367188e-05f;
            }
            else
            {
                _5041 = _5035;
            }
            bool _5047;
            if (_5041)
            {
                _5047 = sf0Here.z <= 9.9999997473787516355514526367188e-05f;
            }
            else
            {
                _5047 = _5041;
            }
            _5049 = !_5047;
        }
        else
        {
            _5049 = mapped;
        }
        if (_5049)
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
        uint _5112_dummy_parameter;
        bool _5114 = int2(spvTextureSize(simMap, uint(0), _5112_dummy_parameter)).x > 1;
        bool _5123;
        if (_5114)
        {
            _5123 = simMap.Load(int3(ip, 0)).x > 0.5f;
        }
        else
        {
            _5123 = _5114;
        }
        bool sim = _5123;
        uint _5127_dummy_parameter;
        bool hasSpriteLayer = int2(spvTextureSize(spriteMap, uint(0), _5127_dummy_parameter)).x > 4;
        float4 _5132;
        if (hasSpriteLayer)
        {
            _5132 = spriteMap.Load(int3(ip, 0));
        }
        else
        {
            _5132 = 0.0f.xxxx;
        }
        float4 sp = _5132;
        bool _5145 = (!onRoof) && hasSpriteLayer;
        bool _5151;
        if (_5145)
        {
            _5151 = sp.w > 0.0040000001899898052215576171875f;
        }
        else
        {
            _5151 = _5145;
        }
        bool _5157;
        if (_5151)
        {
            _5157 = sp.w < 0.9900000095367431640625f;
        }
        else
        {
            _5157 = _5151;
        }
        bool hasPartialSprite = _5157;
        float3 param_20 = sp.xyz;
        float3 spUnlit = unlitOutdoor(param_20);
        float3 maxUnlit = maxUnlitOutdoor();
        float3 _5167;
        if (hasPartialSprite)
        {
            _5167 = clamp((src - spUnlit) / max(1.0f - sp.w, 0.0199999995529651641845703125f).xxx, 0.0f.xxx, maxUnlit);
        }
        else
        {
            _5167 = src;
        }
        float3 spriteB = _5167;
        float3 _5186;
        if (hasPartialSprite)
        {
            _5186 = clamp(spUnlit / sp.w.xxx, 0.0f.xxx, maxUnlit);
        }
        else
        {
            _5186 = src;
        }
        float3 spriteF = _5186;
        float3 _5203;
        if (ground && hasPartialSprite)
        {
            _5203 = spriteB;
        }
        else
        {
            bool3 _5214 = ((!ground) && hasPartialSprite).xxx;
            _5203 = float3(_5214.x ? spriteF.x : src.x, _5214.y ? spriteF.y : src.y, _5214.z ? spriteF.z : src.z);
        }
        float3 workSrc = _5203;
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
        float3 _5259;
        if (sim)
        {
            _5259 = workSrc;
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
            _5259 = winterDullColor(param_33, param_34, param_35, param_36, param_37, param_38, param_39, param_40, param_41, param_42, param_43);
        }
        float3 dull = _5259;
        float deep = clamp(amount - 1.0f, 0.0f, 1.0f);
        float poolWater = 0.0f;
        bool hasClampedBaseG = ground || (!mapped);
        float clampedBaseG = here.z;
        bool _5302 = !sim;
        bool _5310;
        if (_5302)
        {
            _5310 = (!ground) || (!mapped);
        }
        else
        {
            _5310 = _5302;
        }
        if (_5310)
        {
            float2 maxIdx = ambient_extent.xy - 1.0f.xx;
            float facing = 1.0f;
            bool smoothVertWall = false;
            if (((!ground) && (!onRoof)) && (kind != 2))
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
                    bool _5416 = (ql.w < 0.25f) && (dxl > 0.25f);
                    bool _5431;
                    if (_5416)
                    {
                        _5431 = abs(ql.z - p.z) < ((1.60000002384185791015625f * dxl) + 4.5f);
                    }
                    else
                    {
                        _5431 = _5416;
                    }
                    bool lOk = _5431;
                    bool _5438 = (qr.w < 0.25f) && (dxr > 0.25f);
                    bool _5451;
                    if (_5438)
                    {
                        _5451 = abs(qr.z - p.z) < ((1.60000002384185791015625f * dxr) + 4.5f);
                    }
                    else
                    {
                        _5451 = _5438;
                    }
                    bool rOk = _5451;
                    if (workGreen < 0.1500000059604644775390625f)
                    {
                        bool _5470;
                        if (lOk)
                        {
                            float3 param_46 = source.Load(int3(int2(lPx), 0)).xyz;
                            float3 param_47 = unlitOutdoor(param_46);
                            _5470 = greenOf(param_47) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5470 = lOk;
                        }
                        if (_5470)
                        {
                            lOk = false;
                        }
                        bool _5487;
                        if (rOk)
                        {
                            float3 param_48 = source.Load(int3(int2(rPx), 0)).xyz;
                            float3 param_49 = unlitOutdoor(param_48);
                            _5487 = greenOf(param_49) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5487 = rOk;
                        }
                        if (_5487)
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
                                bool _5514 = qm.w >= 0.25f;
                                bool _5533;
                                if (!_5514)
                                {
                                    _5533 = abs(qm.z - p.z) >= ((1.60000002384185791015625f * abs(p.x - qm.x)) + 4.5f);
                                }
                                else
                                {
                                    _5533 = _5514;
                                }
                                bool _5548;
                                if (!_5533)
                                {
                                    float3 param_51 = source.Load(int3(int2(mPx), 0)).xyz;
                                    float3 param_52 = unlitOutdoor(param_51);
                                    _5548 = greenOf(param_52) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5548 = _5533;
                                }
                                if (_5548)
                                {
                                    lOk = false;
                                }
                            }
                            if (rOk)
                            {
                                float2 mPx_1 = floor(clamp(pixel + float2(0.5f * st, 0.0f), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                float2 param_53 = mPx_1;
                                float4 qm_1 = positionAt(param_53);
                                bool _5571 = qm_1.w >= 0.25f;
                                bool _5590;
                                if (!_5571)
                                {
                                    _5590 = abs(qm_1.z - p.z) >= ((1.60000002384185791015625f * abs(qm_1.x - p.x)) + 4.5f);
                                }
                                else
                                {
                                    _5590 = _5571;
                                }
                                bool _5605;
                                if (!_5590)
                                {
                                    float3 param_54 = source.Load(int3(int2(mPx_1), 0)).xyz;
                                    float3 param_55 = unlitOutdoor(param_54);
                                    _5605 = greenOf(param_55) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5605 = _5590;
                                }
                                if (_5605)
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
                    bool _5717 = (qu.w < 0.25f) && (dyu > 0.25f);
                    bool _5730;
                    if (_5717)
                    {
                        _5730 = abs(qu.z - p.z) < ((2.2000000476837158203125f * dyu) + 4.5f);
                    }
                    else
                    {
                        _5730 = _5717;
                    }
                    bool uOk = _5730;
                    bool _5737 = (qd.w < 0.25f) && (dyd > 0.25f);
                    bool _5750;
                    if (_5737)
                    {
                        _5750 = abs(qd.z - p.z) < ((2.2000000476837158203125f * dyd) + 4.5f);
                    }
                    else
                    {
                        _5750 = _5737;
                    }
                    bool dOk = _5750;
                    if (workGreen < 0.1500000059604644775390625f)
                    {
                        bool _5769;
                        if (uOk)
                        {
                            float3 param_58 = source.Load(int3(int2(uPx), 0)).xyz;
                            float3 param_59 = unlitOutdoor(param_58);
                            _5769 = greenOf(param_59) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5769 = uOk;
                        }
                        if (_5769)
                        {
                            uOk = false;
                        }
                        bool _5786;
                        if (dOk)
                        {
                            float3 param_60 = source.Load(int3(int2(dPx), 0)).xyz;
                            float3 param_61 = unlitOutdoor(param_60);
                            _5786 = greenOf(param_61) > 0.3499999940395355224609375f;
                        }
                        else
                        {
                            _5786 = dOk;
                        }
                        if (_5786)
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
                                bool _5813 = qm_2.w >= 0.25f;
                                bool _5832;
                                if (!_5813)
                                {
                                    _5832 = abs(qm_2.z - p.z) >= ((2.2000000476837158203125f * abs(p.y - qm_2.y)) + 4.5f);
                                }
                                else
                                {
                                    _5832 = _5813;
                                }
                                bool _5847;
                                if (!_5832)
                                {
                                    float3 param_63 = source.Load(int3(int2(mPx_2), 0)).xyz;
                                    float3 param_64 = unlitOutdoor(param_63);
                                    _5847 = greenOf(param_64) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5847 = _5832;
                                }
                                if (_5847)
                                {
                                    uOk = false;
                                }
                            }
                            if (dOk)
                            {
                                float2 mPx_3 = floor(clamp(pixel + float2(0.0f, 0.5f * st), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                float2 param_65 = mPx_3;
                                float4 qm_3 = positionAt(param_65);
                                bool _5870 = qm_3.w >= 0.25f;
                                bool _5889;
                                if (!_5870)
                                {
                                    _5889 = abs(qm_3.z - p.z) >= ((2.2000000476837158203125f * abs(qm_3.y - p.y)) + 4.5f);
                                }
                                else
                                {
                                    _5889 = _5870;
                                }
                                bool _5904;
                                if (!_5889)
                                {
                                    float3 param_66 = source.Load(int3(int2(mPx_3), 0)).xyz;
                                    float3 param_67 = unlitOutdoor(param_66);
                                    _5904 = greenOf(param_67) > 0.3499999940395355224609375f;
                                }
                                else
                                {
                                    _5904 = _5889;
                                }
                                if (_5904)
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
            float _6068;
            if (mapped)
            {
                float2 param_70 = pixel;
                _6068 = groundAt(param_70);
            }
            else
            {
                _6068 = -100000.0f;
            }
            float baseAlt = _6068;
            float _6080;
            if (baseAlt > (-10000.0f))
            {
                float2 param_71 = centre.xy;
                float param_72 = baseAlt / 27.7128124237060546875f;
                bool param_73 = true;
                float2 param_74 = ambient_frame.xy;
                _6080 = lotPoint(param_71, param_72, param_73, param_74).z;
            }
            else
            {
                _6080 = ambient_contact.w;
            }
            float groundFallback = _6080;
            float _6102;
            if (mapped)
            {
                float2 param_75 = here.xy;
                float param_76 = groundFallback;
                _6102 = terrainBaseAt(param_75, param_76);
            }
            else
            {
                _6102 = groundFallback;
            }
            float roofBase = _6102;
            if (mapped && (baseAlt > (-10000.0f)))
            {
                clampedBaseG = roofBase;
                hasClampedBaseG = true;
            }
            float _6123;
            if (mapped)
            {
                _6123 = here.z - roofBase;
            }
            else
            {
                _6123 = 0.0f;
            }
            float relZ = _6123;
            bool _6138 = ((!ground) && mapped) && (!onRoof);
            bool _6144;
            if (_6138)
            {
                _6144 = abs(relZ) < 0.2199999988079071044921875f;
            }
            else
            {
                _6144 = _6138;
            }
            float _6148;
            if (_6144 && (facing > 0.819999992847442626953125f))
            {
                _6148 = (smoothstep(0.14000000059604644775390625f, 0.2599999904632568359375f, workSrc.z) * smoothstep(1.5499999523162841796875f, 2.150000095367431640625f, workSrc.z / max(workSrc.x, 0.014999999664723873138427734375f))) * smoothstep(1.25f, 1.75f, workSrc.y / max(workSrc.x, 0.014999999664723873138427734375f));
            }
            else
            {
                _6148 = 0.0f;
            }
            poolWater = _6148;
            float settle = 1.0f;
            float organic = 0.0f;
            float clippedTop = 0.0f;
            float pillowField = 0.0f;
            float _6182;
            if (onRoof)
            {
                _6182 = 0.0f;
            }
            else
            {
                float3 param_77 = workSrc;
                _6182 = foliageOf(param_77);
            }
            float selfFol = _6182;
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
                    float roofSlope = clamp((built.z * 2.0f) - 1.0f, 0.0f, 1.0f);
                    bool shingleEdge = roofSlope < 0.0500000007450580596923828125f;
                    float _6221;
                    if (shingleEdge)
                    {
                        _6221 = 0.87999999523162841796875f * smoothstep(0.119999997317790985107421875f, 0.699999988079071044921875f, amount);
                    }
                    else
                    {
                        _6221 = 1.0f;
                    }
                    settle = _6221;
                    float3 roofNormal = normalize((built.xyz * 2.0f) - 1.0f.xxx);
                    float roofSun = max(0.0f, dot(roofNormal, normalize(ambient_sunLot.xyz)));
                    float _6245;
                    if (shingleEdge)
                    {
                        _6245 = 0.4600000083446502685546875f;
                    }
                    else
                    {
                        _6245 = (0.4000000059604644775390625f * (1.0f - roofSun)) * (1.0f - (0.5f * roofSlope));
                    }
                    ledgeShade = _6245;
                    float pitchHold = smoothstep(0.23999999463558197021484375f, 0.7799999713897705078125f, roofSlope);
                    float eaveBase = max(1.0f, floor((relZ + 0.44249999523162841796875f) / 2.9500000476837158203125f)) * 2.9500000476837158203125f;
                    float upSlope = clamp((relZ - eaveBase) / 2.5074999332427978515625f, 0.0f, 1.0f);
                    float2 param_78 = float2(dot(lot, float2(0.92847669124603271484375f, 0.37139070034027099609375f)) * 0.0900000035762786865234375f, dot(lot, float2(-0.37139070034027099609375f, 0.92847669124603271484375f)) * 0.23999999463558197021484375f) + float2(6.30000019073486328125f, 2.900000095367431640625f);
                    float roofRibbon = valueNoise(param_78);
                    float tileRidge = smoothstep(0.0500000007450580596923828125f, 0.2199999988079071044921875f, workLum);
                    float eaveLead = (((0.1500000059604644775390625f * (1.0f - upSlope)) + ((roofRibbon - 0.5f) * 0.14000000059604644775390625f)) * smoothstep(0.0f, 0.100000001490116119384765625f, amount)) * (1.0f - (0.64999997615814208984375f * smoothstep(0.5f, 0.949999988079071044921875f, amount)));
                    float roofAmt = max(0.0f, (amount * (0.86000001430511474609375f + (0.2199999988079071044921875f * pitchHold))) + eaveLead);
                    float roofDust = smoothstep(0.0199999995529651641845703125f, 0.300000011920928955078125f, roofAmt) * (1.0f - ((0.4199999868869781494140625f * tileRidge) * (1.0f - smoothstep(0.2199999988079071044921875f, 0.60000002384185791015625f, roofAmt))));
                    float roofBlanket = smoothstep(0.2199999988079071044921875f, 0.680000007152557373046875f, roofAmt - (0.100000001490116119384765625f * tileRidge));
                    capLying = clamp(lerp(0.4199999868869781494140625f * roofDust, 1.0f, roofBlanket), 0.0f, 1.0f);
                }
                else
                {
                    if ((kind == 2) || (amount <= 0.001000000047497451305389404296875f))
                    {
                        isFoliage = 0.0f;
                        settle = 0.0f;
                    }
                    else
                    {
                        bool _6353 = (selfFol < 0.1500000059604644775390625f) && (workLum > 0.07999999821186065673828125f);
                        bool _6359;
                        if (_6353)
                        {
                            _6359 = workSrc.z > 0.07999999821186065673828125f;
                        }
                        else
                        {
                            _6359 = _6353;
                        }
                        bool _6368;
                        if (_6359)
                        {
                            _6368 = workSrc.z > (0.680000007152557373046875f * workSrc.y);
                        }
                        else
                        {
                            _6368 = _6359;
                        }
                        bool blossomCand = _6368;
                        bool _6374 = (selfFol < 0.1500000059604644775390625f) && (workLum < 0.02500000037252902984619140625f);
                        bool _6387;
                        if (_6374)
                        {
                            _6387 = workSrc.y > (1.2000000476837158203125f * max(workSrc.x, workSrc.z));
                        }
                        else
                        {
                            _6387 = _6374;
                        }
                        bool darkCreviceCand = _6387;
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
                            float _6617;
                            float4 tapData[14];
                            for (int i = 0; i < 14; i++)
                            {
                                float2 qPx = floor(clamp(pixel + (_6464[i].xy * sc), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                float2 param_79 = qPx;
                                float4 q = positionAt(param_79);
                                if (q.w < 0.25f)
                                {
                                    float2 dxy = q.xy - p_1.xy;
                                    float dist = length(dxy);
                                    float3 param_80 = source.Load(int3(int2(qPx), 0)).xyz;
                                    float3 qCol = unlitOutdoor(param_80);
                                    float3 param_81 = qCol;
                                    float qFol = foliageOf(param_81);
                                    float qBlos = smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, qCol.z) * smoothstep(0.680000007152557373046875f, 0.920000016689300537109375f, qCol.z / max(qCol.y, 0.0199999995529651641845703125f));
                                    float qPlant = max(qFol, 0.60000002384185791015625f * qBlos);
                                    float fw = _6464[i].z * (1.0f - smoothstep(12.0f, 22.0f, abs(q.z - p_1.z)));
                                    rawFolNbr += (qFol * fw);
                                    rawFolW += fw;
                                    if (i < 4)
                                    {
                                        float tw = _6464[i].z * (1.0f - smoothstep(10.0f, 18.0f, abs(q.z - p_1.z)));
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
                                                _6617 = 0.0f;
                                            }
                                            else
                                            {
                                                _6617 = 1.0f - smoothstep((1.7999999523162841796875f * dist) + 3.0f, (2.2000000476837158203125f * dist) + 6.0f, abs(q.z - p_1.z));
                                            }
                                            dw = _6617;
                                            if (dw > 9.9999997473787516355514526367188e-05f)
                                            {
                                                float2 mPx_4 = floor(clamp((pixel + qPx) * 0.5f, 0.0f.xx, maxIdx)) + 0.5f.xx;
                                                float2 param_82 = mPx_4;
                                                float4 qm_4 = positionAt(param_82);
                                                bool _6657 = qm_4.w >= 0.25f;
                                                bool _6677;
                                                if (!_6657)
                                                {
                                                    _6677 = abs(qm_4.z - (0.5f * (p_1.z + q.z))) >= ((1.7999999523162841796875f * (0.5f * dist)) + 5.0f);
                                                }
                                                else
                                                {
                                                    _6677 = _6657;
                                                }
                                                bool _6692;
                                                if (!_6677)
                                                {
                                                    float3 param_83 = source.Load(int3(int2(mPx_4), 0)).xyz;
                                                    float3 param_84 = unlitOutdoor(param_83);
                                                    _6692 = foliageOf(param_84) > 0.3499999940395355224609375f;
                                                }
                                                else
                                                {
                                                    _6692 = _6677;
                                                }
                                                if (_6692)
                                                {
                                                    dw = 0.0f;
                                                }
                                            }
                                        }
                                    }
                                    float wt = _6464[i].z * dw;
                                    if (wt > 9.9999997473787516355514526367188e-05f)
                                    {
                                        wSum += wt;
                                        folW += (wt * smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, qPlant));
                                        mxSum += (wt * dxy.x);
                                        mySum += (wt * dxy.y);
                                        mzSum += (wt * q.z);
                                        greenNbr += (qFol * wt);
                                        greenW += wt;
                                        tapData[i] = float4(dxy.x, dxy.y, q.z, wt);
                                    }
                                    else
                                    {
                                        tapData[i] = 0.0f.xxxx;
                                    }
                                }
                                else
                                {
                                    tapData[i] = 0.0f.xxxx;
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
                            for (int i_1 = 0; i_1 < 14; i_1++)
                            {
                                float wt_1 = tapData[i_1].w;
                                if (wt_1 > 0.0f)
                                {
                                    float dx_1 = tapData[i_1].x - mx;
                                    float dy_1 = tapData[i_1].y - my;
                                    float dz = tapData[i_1].z - zSmooth;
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
                                for (int i_2 = 0; i_2 < 14; i_2++)
                                {
                                    float wt_2 = tapData[i_2].w;
                                    if (wt_2 > 0.0f)
                                    {
                                        float pred = (zSmooth + (gx_m * (tapData[i_2].x - mx))) + (gy_m * (tapData[i_2].y - my));
                                        errSum += (wt_2 * abs(tapData[i_2].z - pred));
                                        errW += wt_2;
                                    }
                                }
                                float _6974;
                                if (errW > 9.9999997473787516355514526367188e-05f)
                                {
                                    _6974 = errSum / errW;
                                }
                                else
                                {
                                    _6974 = 0.0f;
                                }
                                planeErr = _6974;
                            }
                            float greenLocal = greenNbr / max(greenW, 9.9999997473787516355514526367188e-05f);
                            float _6990;
                            if (tightW > 9.9999997473787516355514526367188e-05f)
                            {
                                _6990 = tightGreen / tightW;
                            }
                            else
                            {
                                _6990 = 0.0f;
                            }
                            float tg = _6990;
                            float selfFoliage = smoothstep(0.07999999821186065673828125f, 0.2800000011920928955078125f, selfFol);
                            float blossom = ((smoothstep(0.07999999821186065673828125f, 0.180000007152557373046875f, workLum) * smoothstep(0.07999999821186065673828125f, 0.1599999964237213134765625f, workSrc.z)) * smoothstep(0.680000007152557373046875f, 0.920000016689300537109375f, workSrc.z / max(workSrc.y, 0.0199999995529651641845703125f))) * smoothstep(0.5f, 0.800000011920928955078125f, tg);
                            float _7021;
                            if (darkCreviceCand)
                            {
                                _7021 = smoothstep(0.579999983310699462890625f, 0.819999992847442626953125f, tg) * smoothstep(2.599999904632568359375f, 3.599999904632568359375f, tightW);
                            }
                            else
                            {
                                _7021 = 0.0f;
                            }
                            float darkCrevice = _7021;
                            isFoliage = max(selfFoliage, max(blossom, darkCrevice));
                            organic = (isFoliage * smoothstep(0.23999999463558197021484375f, 0.4799999892711639404296875f, greenLocal)) * smoothstep(0.949999988079071044921875f, 1.85000002384185791015625f, planeErr);
                            float _7048;
                            if (det > 32.0f)
                            {
                                _7048 = smoothstep(1.2999999523162841796875f, 0.449999988079071044921875f, planeErr);
                            }
                            else
                            {
                                _7048 = 0.0f;
                            }
                            float planarFactor = _7048;
                            float solidSupport = smoothstep(2.2000000476837158203125f, 4.599999904632568359375f, wSum) * smoothstep(28.0f, 96.0f, det);
                            float nearFolFrac = rawFolNbr / max(rawFolW, 9.9999997473787516355514526367188e-05f);
                            float notBushRim = lerp(1.0f, 1.0f - (smoothstep(0.14000000059604644775390625f, 0.36000001430511474609375f, nearFolFrac) * (1.0f - isFoliage)), smoothstep(0.0500000007450580596923828125f, 0.180000007152557373046875f, relZ));
                            rimGuard = lerp(1.0f, notBushRim, smoothstep(0.949999988079071044921875f, 1.85000002384185791015625f, planeErr));
                            float solidFacing = max(lerp(facing, facMacro, 0.64999997615814208984375f * planarFactor), facMacro * planarFactor);
                            bool _7094 = organic > 9.9999997473787516355514526367188e-05f;
                            bool _7109;
                            if (!_7094)
                            {
                                _7109 = ((solidFacing > (0.540000021457672119140625f - (0.119999997317790985107421875f * snowGrow))) && (solidSupport > 9.9999997473787516355514526367188e-05f)) && (notBushRim > 9.9999997473787516355514526367188e-05f);
                            }
                            else
                            {
                                _7109 = _7094;
                            }
                            bool needUpTaps = _7109;
                            float topClear = 0.0f;
                            float overhang = 0.0f;
                            if (needUpTaps)
                            {
                                for (int i_3 = 0; i_3 < 9; i_3++)
                                {
                                    float2 qPx_1 = floor(clamp(pixel + (_7141[i_3].xy * sc), 0.0f.xx, maxIdx)) + 0.5f.xx;
                                    float2 param_85 = qPx_1;
                                    float4 q_1 = positionAt(param_85);
                                    float distY = max(p_1.y - q_1.y, 1.0f);
                                    float openW = max(step(0.25f, q_1.w), smoothstep(18.0f, 36.0f, zSmooth - q_1.z));
                                    float slopeOpen = smoothstep(-0.2199999988079071044921875f, 0.519999980926513671875f, (zSmooth - q_1.z) / distY);
                                    float overT = (1.0f - openW) * smoothstep(0.1599999964237213134765625f, 0.85000002384185791015625f, (q_1.z - zSmooth) / distY);
                                    float wt_3 = _7141[i_3].z;
                                    topClear += ((openW + ((1.0f - openW) * slopeOpen)) * wt_3);
                                    overhang += (overT * wt_3);
                                }
                            }
                            float settleSolid = ((smoothstep(0.540000021457672119140625f - (0.119999997317790985107421875f * snowGrow), 0.839999973773956298828125f - (0.14000000059604644775390625f * snowGrow), solidFacing) * solidSupport) * notBushRim) * (1.0f - smoothstep(0.2800000011920928955078125f, 0.550000011920928955078125f, overhang));
                            float settleFoliage = 0.0f;
                            if (organic > 9.9999997473787516355514526367188e-05f)
                            {
                                float2 param_86 = centre.xy;
                                float param_87 = zSmooth / 27.7128124237060546875f;
                                bool param_88 = false;
                                float2 param_89 = ambient_frame.xy;
                                float3 hereSm = lotPoint(param_86, param_87, param_88, param_89);
                                float2 param_90 = hereSm.xy;
                                float2 lotSm = lotSource(param_90);
                                float edgeSupport = smoothstep(1.60000002384185791015625f, 5.19999980926513671875f, folW);
                                float leafSoft = smoothstep(0.014999999664723873138427734375f, 0.12999999523162841796875f, workLum);
                                float2 param_91 = (lotSm * 1.39999997615814208984375f) + float2(hereSm.z * 1.10000002384185791015625f, (-hereSm.z) * 0.89999997615814208984375f);
                                float pillowNoise = valueNoise(param_91);
                                float dome = (facMacro * 0.4600000083446502685546875f) + (topClear * 0.540000021457672119140625f);
                                pillowField = ((dome * (1.0f - smoothstep(0.20000000298023223876953125f, 0.579999983310699462890625f, overhang))) + ((pillowNoise - 0.5f) * 0.07999999821186065673828125f)) + ((leafSoft - 0.449999988079071044921875f) * 0.0500000007450580596923828125f);
                                float folAmt = max(0.0f, amount * (1.0f - (0.300000011920928955078125f * covered)));
                                float folGrow = clamp(folAmt / 1.14999997615814208984375f, 0.0f, 1.0f);
                                settleFoliage = smoothstep(0.540000021457672119140625f - (0.23999999463558197021484375f * folGrow), 0.86000001430511474609375f - (0.2199999988079071044921875f * folGrow), pillowField) * edgeSupport;
                                if (organic > 0.00999999977648258209228515625f)
                                {
                                    capLot = lerp(lot, lotSm, organic.xx);
                                    float2 param_92 = capLot;
                                    capCrust = snowCrust(param_92);
                                    float folDust = smoothstep(0.014999999664723873138427734375f, 0.2800000011920928955078125f, folAmt);
                                    float folBlanket = smoothstep(0.20000000298023223876953125f, 0.680000007152557373046875f, folAmt);
                                    float folLying = clamp(lerp(0.4600000083446502685546875f * folDust, 1.0f, folBlanket), 0.0f, 1.0f);
                                    capLying = lerp(lying, folLying, organic);
                                }
                            }
                            clippedTop = ((smoothstep(0.5f, 0.7799999713897705078125f, nearFolFrac) * smoothstep(0.64999997615814208984375f, 0.910000026226043701171875f, facMacro)) * (1.0f - smoothstep(2.0f, 4.0f, planeErr))) * smoothstep(0.800000011920928955078125f, 2.2000000476837158203125f, wSum);
                            rimGuard *= (1.0f - (nearFolFrac * (1.0f - clippedTop)));
                            settle = max(lerp(settleSolid, settleFoliage, organic), clippedTop) * (1.0f - poolWater);
                            organic = lerp(organic, 0.0f, clippedTop);
                        }
                    }
                }
            }
            if ((((((!ground) && mapped) && (kind == 0)) && (amount > 0.001000000047497451305389404296875f)) && (relZ > 0.07999999821186065673828125f)) && (organic < 0.5f))
            {
                float2 param_93 = lot * 5.0f;
                float ledge = ((2.0f * min(amount, 1.0f)) + (2.599999904632568359375f * deep)) * (0.75f + (0.5f * valueNoise(param_93)));
                for (int i_4 = 1; i_4 <= 4; i_4++)
                {
                    float rise = ((0.25f * float(i_4)) * ledge) * max(ambient_view.z, 0.25f);
                    float2 param_94 = floor(clamp(pixel - float2(0.0f, rise), 0.0f.xx, ambient_extent.xy - 1.0f.xx)) + 0.5f.xx;
                    float4 q_2 = positionAt(param_94);
                    bool _7450 = q_2.w >= 0.25f;
                    bool _7460;
                    if (!_7450)
                    {
                        _7460 = (centre.z - q_2.z) > 14.0f;
                    }
                    else
                    {
                        _7460 = _7450;
                    }
                    if (_7460)
                    {
                        float ledgeSnow = (((1.0f - (0.100000001490116119384765625f * float(i_4 - 1))) * rimGuard) * (1.0f - (2.0f * organic))) * (1.0f - poolWater);
                        ledgeShade = (0.1599999964237213134765625f + (0.1599999964237213134765625f * float(i_4))) * smoothstep(0.0f, 0.5f, ledgeSnow - settle);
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
                float2 param_95 = here.xy;
                float param_96 = here.z;
                float param_97 = wallR;
                wallBlock = nearIndoorWall(param_95, param_96, param_97);
                int maxCheckRow = min((storiesN - 1), max(1, int(floor(max(0.0f, relZ + 0.1500000059604644775390625f) / 2.9500000476837158203125f))));
                for (int r_1 = 0; (r_1 <= maxCheckRow) && (wallBlock < 0.25f); r_1++)
                {
                    float zr = (roofBase + (float(r_1) * 2.9500000476837158203125f)) + 0.100000001490116119384765625f;
                    float2 param_98 = here.xy;
                    float param_99 = zr;
                    float param_100 = wallR;
                    wallBlock = max(wallBlock, nearIndoorWall(param_98, param_99, param_100));
                    bool _7567 = isFoliage < 0.25f;
                    bool _7577;
                    if (_7567)
                    {
                        _7577 = relZ > ((float(r_1 + 1) * 2.9500000476837158203125f) - 0.1500000059604644775390625f);
                    }
                    else
                    {
                        _7577 = _7567;
                    }
                    if (_7577)
                    {
                        float2 wallXY = here.xy - (1.25f * max(0.0f, relZ - (float(r_1 + 1) * 2.9500000476837158203125f))).xx;
                        float3 param_101 = float3(wallXY, zr);
                        float2 param_102 = wallXY;
                        float param_103 = zr;
                        float param_104 = 0.519999980926513671875f;
                        wallBlock = max(wallBlock, max(indoors(param_101), nearIndoorWall(param_102, param_103, param_104)));
                    }
                }
            }
            settle *= (1.0f - smoothstep(0.0199999995529651641845703125f, 0.25f, wallBlock));
            float _7618;
            if (onRoof)
            {
                _7618 = lerp(0.87999999523162841796875f, 0.939999997615814208984375f, smoothstep(0.5f, 1.0499999523162841796875f, amount));
            }
            else
            {
                _7618 = lerp(0.87999999523162841796875f, 0.939999997615814208984375f, organic) + (0.0900000035762786865234375f * clippedTop);
            }
            float capAlpha = _7618;
            float _7633;
            if (ground)
            {
                _7633 = capLying * winterOutdoor;
            }
            else
            {
                _7633 = clamp(((capLying * settle) * winterOutdoor) * capAlpha, 0.0f, 1.0f);
            }
            float cover = _7633;
            if (cover > 9.9999997473787516355514526367188e-05f)
            {
                float2 param_105 = (capLot * 0.2599999904632568359375f) + 9.0f.xx;
                float swell = valueNoise(param_105);
                float capShade = ((1.0f - capCrust) * lerp(0.0900000035762786865234375f, 0.039999999105930328369140625f, deep)) + ((1.0f - smoothstep(0.20000000298023223876953125f, 0.800000011920928955078125f, swell)) * 0.0900000035762786865234375f);
                float3 snow = lerp(float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), min(clamp(capShade, 0.0f, 0.300000011920928955078125f) + ledgeShade, 1.0f).xxx);
                float _7681;
                if (ground)
                {
                    _7681 = workLum;
                }
                else
                {
                    _7681 = lerp(max(workLum, 0.1599999964237213134765625f), 0.2199999988079071044921875f, clippedTop);
                }
                float objUnder = _7681;
                snow *= (1.0f + ((0.2800000011920928955078125f * (1.0f - (0.699999988079071044921875f * deep))) * (objUnder - 0.2199999988079071044921875f)));
                if (((!ground) && (!onRoof)) && (organic > 0.00999999977648258209228515625f))
                {
                    float pillowTop = smoothstep(0.4199999868869781494140625f, 0.819999992847442626953125f, pillowField);
                    float orgShade = clamp(((1.0f - pillowTop) * 0.4799999892711639404296875f) + ((1.0f - capCrust) * 0.0599999986588954925537109375f), 0.0f, 0.519999980926513671875f);
                    float3 snowOrg = lerp(float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), orgShade.xxx) * (0.959999978542327880859375f + (0.07999999821186065673828125f * smoothstep(0.014999999664723873138427734375f, 0.12999999523162841796875f, workLum)));
                    snow = lerp(snow, snowOrg, organic.xxx);
                }
                float daySun = max(0.0f, 1.0f - ambient_weather.w);
                float2 param_106 = capLot * 24.0f;
                float2 param_107 = (capLot * 41.0f) + 31.700000762939453125f.xx;
                float glint = smoothstep(0.680000007152557373046875f, 0.939999997615814208984375f, valueNoise(param_106) * valueNoise(param_107)) * daySun;
                snow += ((float3(0.0199999995529651641845703125f, 0.0240000002086162567138671875f, 0.034000001847743988037109375f) * glint) * winterOutdoor);
                float3 param_108 = dull;
                float3 param_109 = snow;
                float param_110 = cover;
                result = mixPerceptual(param_108, param_109, param_110);
            }
            else
            {
                result = dull;
            }
            if (poolWater > 0.00999999977648258209228515625f)
            {
                float coolT = smoothstep(0.0f, 0.4000000059604644775390625f, amount) * winterOutdoor;
                float3 param_111 = workSrc;
                float3 param_112 = float3(0.20000000298023223876953125f, 0.37999999523162841796875f, 0.540000021457672119140625f);
                float3 coldPool = lerp(workSrc, recolor(param_111, param_112), (0.3400000035762786865234375f * coolT).xxx);
                float2 param_113 = here.xy;
                int2 param_114 = sfSize;
                bool param_115 = false;
                float4 param_116;
                float4 param_117;
                sampleSnowFields(param_113, param_114, param_115, param_116, param_117);
                float4 sf0Pool = param_116;
                float4 sf1Pool = param_117;
                float rimBank = sf0Pool.y;
                float iceFreeze = smoothstep(0.319999992847442626953125f - (0.100000001490116119384765625f * rimBank), 1.0499999523162841796875f - (0.1500000059604644775390625f * rimBank), amount * (1.0f - (0.25f * covered))) * winterOutdoor;
                float3 iceCol = lerp(float3(0.4600000083446502685546875f, 0.550000011920928955078125f, 0.7200000286102294921875f), float3(0.7599999904632568359375f, 0.829999983310699462890625f, 0.939999997615814208984375f), (0.550000011920928955078125f + (0.25f * capCrust)).xxx) * clamp(0.7200000286102294921875f + (0.550000011920928955078125f * workLum), 0.680000007152557373046875f, 1.0499999523162841796875f);
                float3 icedPool = lerp(coldPool, iceCol, (iceFreeze * (0.4199999868869781494140625f + (0.2599999904632568359375f * rimBank))).xxx);
                result = lerp(result, icedPool, poolWater.xxx);
            }
            if ((!ground) && hasPartialSprite)
            {
                float3 B_win = spriteB;
                bool _7866;
                if (mapped)
                {
                    _7866 = groundMap.Load(int3(ip, 0)).x < 1.0f;
                }
                else
                {
                    _7866 = mapped;
                }
                bool _7887;
                if (_7866)
                {
                    float3 param_118 = spriteB;
                    bool _7872 = greenOf(param_118) > 0.0500000007450580596923828125f;
                    bool _7886;
                    if (!_7872)
                    {
                        bool _7877 = vacLot > 0.5f;
                        bool _7885;
                        if (_7877)
                        {
                            _7885 = spriteB.z > spriteB.x;
                        }
                        else
                        {
                            _7885 = _7877;
                        }
                        _7886 = _7885;
                    }
                    else
                    {
                        _7886 = _7872;
                    }
                    _7887 = _7886;
                }
                else
                {
                    _7887 = _7866;
                }
                if (_7887)
                {
                    float gKey = ((0.62000000476837158203125f - groundMap.Load(int3(ip, 0)).x) / 0.0030000000260770320892333984375f) + ambient_view.w;
                    float2 param_119 = centre.xy;
                    float param_120 = gKey;
                    bool param_121 = true;
                    float2 param_122 = ambient_frame.xy;
                    float3 hereG = lotPoint(param_119, param_120, param_121, param_122);
                    float3 param_123 = hereG;
                    float3 param_124 = hereG;
                    float gWinOut = min(1.0f - indoors(param_123), surfaceSkyExposure(param_124));
                    if (gWinOut > 0.0f)
                    {
                        float2 param_125 = hereG.xy;
                        float2 gLot = lotSource(param_125);
                        float2 param_126 = hereG.xy;
                        float gOver = smoothstep(0.300000011920928955078125f, 0.89999997615814208984375f, topAt(param_126) - hereG.z);
                        float3 param_127 = spriteB;
                        float2 param_128 = hereG.xy;
                        float param_129 = 1.0f;
                        float param_130 = vacLot;
                        int2 param_131 = sfSize;
                        float param_132;
                        float param_133;
                        float param_134;
                        float param_135;
                        float param_136;
                        float param_137;
                        evalGroundTerms(param_127, param_128, param_129, param_130, param_131, param_132, param_133, param_134, param_135, param_136, param_137);
                        float gVacSnow = param_132;
                        float gEarth = param_133;
                        float gWear = param_134;
                        float gGrn = param_135;
                        float gLum = param_136;
                        float gWTile = param_137;
                        float2 param_138 = gLot;
                        float3 param_139 = spriteB;
                        float3 param_140 = hereG;
                        float2 param_141 = gLot;
                        float param_142 = gLum;
                        float param_143 = gGrn;
                        float param_144 = snowCrust(param_138);
                        float param_145 = gVacSnow;
                        float param_146 = gOver;
                        bool param_147 = true;
                        float param_148 = amount;
                        float param_149 = gWTile;
                        float3 gDull = winterDullColor(param_139, param_140, param_141, param_142, param_143, param_144, param_145, param_146, param_147, param_148, param_149);
                        float3 param_150 = spriteB;
                        float3 param_151 = gDull;
                        float param_152 = gLum;
                        float3 param_153 = hereG;
                        float param_154 = hereG.z;
                        float param_155 = 0.0f;
                        float param_156 = amount;
                        float param_157 = deep;
                        float param_158 = gEarth;
                        float param_159 = gWear;
                        float param_160 = gVacSnow;
                        bool param_161 = true;
                        int2 param_162 = sfSize;
                        float param_163 = 0.0f;
                        float param_164;
                        float param_165;
                        float param_166;
                        float3 _8027 = marchSnowDrift(param_150, param_151, param_152, param_153, param_154, param_155, param_156, param_157, param_158, param_159, param_160, param_161, param_162, param_163, param_164, param_165, param_166);
                        float gEdge = param_164;
                        float gHitT = param_165;
                        float gHitS = param_166;
                        float3 gMarch = _8027;
                        B_win = lerp(spriteB, gMarch, gWinOut.xxx);
                    }
                }
                result = (result * sp.w) + (B_win * (1.0f - sp.w));
            }
            if (!ground)
            {
                if (!hasClampedBaseG)
                {
                    float2 param_167 = here.xy;
                    float param_168 = ambient_contact.w;
                    float2 param_169 = here.xy;
                    float param_170 = terrainBaseClamped(param_167, param_168);
                    clampedBaseG = terrainBaseAt(param_169, param_170);
                    hasClampedBaseG = true;
                }
                float _8068;
                if (mapped)
                {
                    _8068 = max(0.0f, here.z - clampedBaseG);
                }
                else
                {
                    _8068 = 1.0f;
                }
                float h0Cap = _8068;
                float roofW = onRoof ? cover : 0.0f;
                lift = float4(isFoliage, h0Cap, -max(cover, 0.001000000047497451305389404296875f), roofW);
            }
        }
        else
        {
            result = dull;
        }
        if (((mapped && (!sim)) && (!onRoof)) && (poolWater < 0.5f))
        {
            float base = here.z;
            if (!ground)
            {
                if (!hasClampedBaseG)
                {
                    float2 param_171 = pixel;
                    float terrain = groundAt(param_171);
                    float _8121;
                    if (terrain > (-10000.0f))
                    {
                        float2 param_172 = centre.xy;
                        float param_173 = terrain / 27.7128124237060546875f;
                        bool param_174 = true;
                        float2 param_175 = ambient_frame.xy;
                        _8121 = lotPoint(param_172, param_173, param_174, param_175).z;
                    }
                    else
                    {
                        float2 param_176 = here.xy;
                        float param_177 = ambient_contact.w;
                        _8121 = terrainBaseClamped(param_176, param_177);
                    }
                    float fallbackBase = _8121;
                    float2 param_178 = here.xy;
                    float param_179 = fallbackBase;
                    clampedBaseG = terrainBaseAt(param_178, param_179);
                    hasClampedBaseG = true;
                }
                base = clampedBaseG;
            }
            float _8155;
            if (ground)
            {
                _8155 = 0.0f;
            }
            else
            {
                _8155 = max(0.0f, here.z - base);
            }
            float h0 = _8155;
            float _8171;
            if ((!ground) && (!hasPartialSprite))
            {
                _8171 = max(0.0f, -lift.z);
            }
            else
            {
                _8171 = 0.0f;
            }
            float cap = _8171;
            float3 param_180 = workSrc;
            float3 param_181 = result;
            float param_182 = workLum;
            float3 param_183 = here;
            float param_184 = base;
            float param_185 = h0;
            float param_186 = amount;
            float param_187 = deep;
            float param_188 = earthMask;
            float param_189 = terrainWear;
            float param_190 = isVacSnowLot;
            bool param_191 = ground;
            int2 param_192 = sfSize;
            float param_193 = cap;
            float param_194;
            float param_195;
            float param_196;
            float3 _8215 = marchSnowDrift(param_180, param_181, param_182, param_183, param_184, param_185, param_186, param_187, param_188, param_189, param_190, param_191, param_192, param_193, param_194, param_195, param_196);
            float mEdge = param_194;
            float mHitT = param_195;
            float mHitS = param_196;
            result = _8215;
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
        float3 _8257 = abs(result - src);
        if (all(bool3(_8257.x < 9.9999997473787516355514526367188e-05f.xxx.x, _8257.y < 9.9999997473787516355514526367188e-05f.xxx.y, _8257.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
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
    float3 _8292 = abs(result - src);
    if (all(bool3(_8292.x < 9.9999997473787516355514526367188e-05f.xxx.x, _8292.y < 9.9999997473787516355514526367188e-05f.xxx.y, _8292.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
    {
        color = orig;
        return;
    }
    float3 param_197 = result;
    color = float4(litOutdoor(param_197), 1.0f);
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
