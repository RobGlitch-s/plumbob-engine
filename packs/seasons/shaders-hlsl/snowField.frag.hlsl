static const float2 _1669[8] = { float2(1.0f, 0.0f), 0.707106769084930419921875f.xx, float2(0.0f, 1.0f), float2(-0.707106769084930419921875f, 0.707106769084930419921875f), float2(-1.0f, 0.0f), (-0.707106769084930419921875f).xx, float2(0.0f, -1.0f), float2(0.707106769084930419921875f, -0.707106769084930419921875f) };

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

Texture2D<float4> overheadMap : register(t2, space2);
SamplerState _overheadMap_sampler : register(s2, space2);
Texture2D<float4> indoorMap : register(t1, space2);
SamplerState _indoorMap_sampler : register(s1, space2);
Texture2D<float4> heightMap : register(t0, space2);
SamplerState _heightMap_sampler : register(s0, space2);
Texture2D<float4> surMask : register(t3, space2);
SamplerState _surMask_sampler : register(s3, space2);

static float4 gl_FragCoord;
static float4 field0;
static float4 field1;

struct SPIRV_Cross_Input
{
    float4 gl_FragCoord : SV_Position;
};

struct SPIRV_Cross_Output
{
    float4 field0 : SV_Target0;
    float4 field1 : SV_Target1;
};

uint2 spvTextureSize(Texture2D<float4> Tex, uint Level, out uint Param)
{
    uint2 ret;
    Tex.GetDimensions(Level, ret.x, ret.y, Param);
    return ret;
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _137 = size.x <= 0.0f;
    bool _144;
    if (!_137)
    {
        _144 = size.y <= 0.0f;
    }
    else
    {
        _144 = _137;
    }
    if (_144)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _161;
    if (orientation == 1)
    {
        _161 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _176;
        if (orientation == 2)
        {
            _176 = size - _point;
        }
        else
        {
            float2 _186;
            if (orientation == 3)
            {
                _186 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _186 = _point;
            }
            _176 = _186;
        }
        _161 = _176;
    }
    float2 source = _161;
    uint _210_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _210_dummy_parameter));
    bool _217 = mapSize.y >= (mapSize.x * 2);
    bool _223;
    if (_217)
    {
        _223 = mapSize.x > 1;
    }
    else
    {
        _223 = _217;
    }
    int2 _224;
    if (_223)
    {
        _224 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _224 = mapSize;
    }
    int2 baseSize = _224;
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

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _324;
    if ((orient & 1) == 0)
    {
        _324 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _324 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _324;
    int margin = int(ambient_frame.w + 0.5f);
    int _345;
    if (hTiles > 0)
    {
        _345 = hTiles + (2 * margin);
    }
    else
    {
        _345 = size.x;
    }
    return _345;
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _363 = (row < 0) || (row >= stories);
    bool _370;
    if (!_363)
    {
        _370 = at.x < 0;
    }
    else
    {
        _370 = _363;
    }
    bool _377;
    if (!_370)
    {
        _377 = at.y < 0;
    }
    else
    {
        _377 = _370;
    }
    bool _386;
    if (!_377)
    {
        _386 = at.x >= size.x;
    }
    else
    {
        _386 = _377;
    }
    bool _394;
    if (!_386)
    {
        _394 = at.y >= bandH;
    }
    else
    {
        _394 = _386;
    }
    if (_394)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _405 = band < 0;
    bool _416;
    if (!_405)
    {
        _416 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _416 = _405;
    }
    if (_416)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

float indoors(float3 lot)
{
    uint _474_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _474_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _527;
    float _540;
    float2 _654;
    float2 _662;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _527 = f.x;
        }
        else
        {
            _527 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _540 = f.y;
        }
        else
        {
            _540 = 1.0f - f.y;
        }
        float weight = _527 * _540;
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
            _654 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _662 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _671 = (part == 3).xx;
                _662 = float2(_671.x ? (-1.0f).xx.x : 1.0f.xx.x, _671.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _654 = _662;
        }
        float2 toward = _654;
        sum += (weight * smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((lot.xy + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward)));
    }
    return sum;
}

float topAt(float2 at)
{
    uint _855_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _855_dummy_parameter)));
    return (0.5f - heightMap.Sample(_heightMap_sampler, ((at + ambient_frame.w.xx) * ambient_frame.z) / gridSize).x) * 128.0f;
}

float wallBank(float2 q, float base)
{
    float2 param = q + float2(0.680000007152557373046875f, 0.0f);
    float2 param_1 = q - float2(0.680000007152557373046875f, 0.0f);
    float2 param_2 = q + float2(0.0f, 0.680000007152557373046875f);
    float2 param_3 = q - float2(0.0f, 0.680000007152557373046875f);
    float2 param_4 = q + 0.4799999892711639404296875f.xx;
    float2 param_5 = q - 0.4799999892711639404296875f.xx;
    float2 param_6 = q + float2(0.4799999892711639404296875f, -0.4799999892711639404296875f);
    float2 param_7 = q - float2(0.4799999892711639404296875f, -0.4799999892711639404296875f);
    float nearCheck = max(max(max(topAt(param), topAt(param_1)), max(topAt(param_2), topAt(param_3))), max(max(topAt(param_4), topAt(param_5)), max(topAt(param_6), topAt(param_7))));
    if (nearCheck <= (base + 0.25f))
    {
        return 0.0f;
    }
    float r1 = 0.0f;
    float r2 = 0.0f;
    float r3 = 0.0f;
    for (int i = 0; i < 8; i++)
    {
        float2 d = _1669[i];
        float2 param_8 = q + (d * 0.180000007152557373046875f);
        r1 += smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, topAt(param_8) - base);
        float2 param_9 = q + (d * 0.36000001430511474609375f);
        r2 += smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, topAt(param_9) - base);
        float2 param_10 = q + (d * 0.540000021457672119140625f);
        r3 += smoothstep(0.3499999940395355224609375f, 1.35000002384185791015625f, topAt(param_10) - base);
    }
    return clamp((((r1 * 0.5f) + (r2 * 0.3499999940395355224609375f)) + (r3 * 0.1500000059604644775390625f)) / 8.0f, 0.0f, 1.0f);
}

float2 lotSource(float2 camera)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _755;
    if (orientation == 1)
    {
        _755 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _769;
        if (orientation == 2)
        {
            _769 = size - camera;
        }
        else
        {
            float2 _778;
            if (orientation == 3)
            {
                _778 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _778 = camera;
            }
            _769 = _778;
        }
        _755 = _769;
    }
    return _755;
}

void sampleSurroundingsMask(float2 srcPt, out float outPaved, out float outWater, out float outCement)
{
    outPaved = 0.0f;
    outWater = 0.0f;
    outCement = 0.0f;
    uint _879_dummy_parameter;
    int2 sSize = int2(spvTextureSize(surMask, uint(0), _879_dummy_parameter));
    float surMargin = ambient_seasonExtra2.w;
    if ((sSize.x <= 4) || (surMargin <= 0.5f))
    {
        return;
    }
    float2 cell = (srcPt + surMargin.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 fracCell = frac(cell);
    float2 fp = fracCell;
    float2 fc = clamp(((fracCell - 0.5f.xx) / 0.4000000059604644775390625f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float pSum = 0.0f;
    float cSum = 0.0f;
    float wSum = 0.0f;
    float _957;
    float _970;
    float _985;
    float _998;
    float _1013;
    float _1026;
    for (int i = 0; i < 4; i++)
    {
        int2 at = clamp(base + int2(i & 1, i >> 1), int2(0, 0), sSize - int2(1, 1));
        int code = int((surMask.Load(int3(at, 0)).x * 255.0f) + 0.5f);
        if ((i & 1) == 1)
        {
            _957 = fp.x;
        }
        else
        {
            _957 = 1.0f - fp.x;
        }
        if ((i >> 1) == 1)
        {
            _970 = fp.y;
        }
        else
        {
            _970 = 1.0f - fp.y;
        }
        float wp = _957 * _970;
        if ((i & 1) == 1)
        {
            _985 = fc.x;
        }
        else
        {
            _985 = 1.0f - fc.x;
        }
        if ((i >> 1) == 1)
        {
            _998 = fc.y;
        }
        else
        {
            _998 = 1.0f - fc.y;
        }
        float wc = _985 * _998;
        if ((i & 1) == 1)
        {
            _1013 = fracCell.x;
        }
        else
        {
            _1013 = 1.0f - fracCell.x;
        }
        if ((i >> 1) == 1)
        {
            _1026 = fracCell.y;
        }
        else
        {
            _1026 = 1.0f - fracCell.y;
        }
        float ww = _1013 * _1026;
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
    outPaved = smoothstep(0.5f, 0.949999988079071044921875f, pSum);
    outCement = cSum;
    outWater = wSum;
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _442_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _442_dummy_parameter));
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

float pavedAt(inout float2 q, bool hasSur, float surPaved)
{
    float2 param = q;
    float2 sourcePoint = lotSource(param);
    bool _1077 = any(bool2(sourcePoint.x < 1.0f.xx.x, sourcePoint.y < 1.0f.xx.y));
    bool _1089;
    if (!_1077)
    {
        float2 _1086 = ambient_drift.zw - 1.0f.xx;
        _1089 = any(bool2(sourcePoint.x > _1086.x, sourcePoint.y > _1086.y));
    }
    else
    {
        _1089 = _1077;
    }
    bool scenery = _1089;
    if (scenery && hasSur)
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
    float2 f = frac(cell);
    float sum = 0.0f;
    float _1246;
    float _1259;
    float2 _1280;
    float2 _1286;
    for (int i = 0; i < 4; i++)
    {
        int2 at = base + int2(i & 1, i >> 1);
        int2 param_1 = at;
        int param_2 = 0;
        int param_3 = 0;
        if (maskCatAt(param_1, param_2, param_3) >= 2)
        {
            continue;
        }
        int2 param_4 = at;
        int param_5 = 2;
        int param_6 = 0;
        int f4 = maskCatAt(param_4, param_5, param_6);
        bool _1194 = (f4 & 16) == 0;
        bool _1202;
        if (!_1194)
        {
            _1202 = (f4 & 160) != 0;
        }
        else
        {
            _1202 = _1194;
        }
        if (_1202)
        {
            continue;
        }
        if (scenery)
        {
            bool street = true;
            for (int k = 0; (k < reach) && street; k++)
            {
                int2 param_7 = at + (inward * k.xx);
                int param_8 = 2;
                int param_9 = 0;
                street = (maskCatAt(param_7, param_8, param_9) & 64) != 0;
            }
            if (!street)
            {
                continue;
            }
        }
        if ((i & 1) == 1)
        {
            _1246 = f.x;
        }
        else
        {
            _1246 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1259 = f.y;
        }
        else
        {
            _1259 = 1.0f - f.y;
        }
        float weight = _1246 * _1259;
        int part = f4 & 7;
        if (part != 0)
        {
            if (part == 1)
            {
                _1280 = float2(1.0f, -1.0f);
            }
            else
            {
                if (part == 2)
                {
                    _1286 = float2(-1.0f, 1.0f);
                }
                else
                {
                    bool2 _1292 = (part == 3).xx;
                    _1286 = float2(_1292.x ? (-1.0f).xx.x : 1.0f.xx.x, _1292.y ? (-1.0f).xx.y : 1.0f.xx.y);
                }
                _1280 = _1286;
            }
            float2 toward = _1280;
            weight *= smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((q + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward));
        }
        sum += weight;
    }
    return smoothstep(0.5f, 0.949999988079071044921875f, sum);
}

float waterAt(float2 q, bool hasSur, float surWater)
{
    float2 param = q;
    float2 sourcePoint = lotSource(param);
    bool _1455 = any(bool2(sourcePoint.x < 1.0f.xx.x, sourcePoint.y < 1.0f.xx.y));
    bool _1467;
    if (!_1455)
    {
        float2 _1464 = ambient_drift.zw - 1.0f.xx;
        _1467 = any(bool2(sourcePoint.x > _1464.x, sourcePoint.y > _1464.y));
    }
    else
    {
        _1467 = _1455;
    }
    if (_1467 && hasSur)
    {
        return surWater;
    }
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
    float _1561;
    float _1574;
    for (int i = 0; i < 4; i++)
    {
        int2 at = base + int2(i & 1, i >> 1);
        int2 param_1 = at;
        int param_2 = 1;
        int param_3 = 0;
        bool _1534 = maskCatAt(param_1, param_2, param_3) == 0;
        bool _1544;
        if (!_1534)
        {
            int2 param_4 = at;
            int param_5 = 0;
            int param_6 = 0;
            _1544 = maskCatAt(param_4, param_5, param_6) >= 2;
        }
        else
        {
            _1544 = _1534;
        }
        if (_1544)
        {
            continue;
        }
        int2 param_7 = at;
        int param_8 = 2;
        int param_9 = 0;
        if ((maskCatAt(param_7, param_8, param_9) & 32) == 0)
        {
            continue;
        }
        if ((i & 1) == 1)
        {
            _1561 = f.x;
        }
        else
        {
            _1561 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1574 = f.y;
        }
        else
        {
            _1574 = 1.0f - f.y;
        }
        sum += (_1561 * _1574);
    }
    return sum;
}

float cementAt(float2 q, bool hasSur, float surCement)
{
    float2 param = q;
    float2 sourcePoint = lotSource(param);
    bool _1326 = any(bool2(sourcePoint.x < 1.0f.xx.x, sourcePoint.y < 1.0f.xx.y));
    bool _1338;
    if (!_1326)
    {
        float2 _1335 = ambient_drift.zw - 1.0f.xx;
        _1338 = any(bool2(sourcePoint.x > _1335.x, sourcePoint.y > _1335.y));
    }
    else
    {
        _1338 = _1326;
    }
    if (_1338)
    {
        return hasSur ? surCement : 0.0f;
    }
    float2 cell = (q + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.4000000059604644775390625f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1418;
    float _1431;
    for (int i = 0; i < 4; i++)
    {
        int2 at = base + int2(i & 1, i >> 1);
        int2 param_1 = at;
        int param_2 = 1;
        int param_3 = 0;
        bool _1391 = maskCatAt(param_1, param_2, param_3) == 0;
        bool _1401;
        if (!_1391)
        {
            int2 param_4 = at;
            int param_5 = 0;
            int param_6 = 0;
            _1401 = maskCatAt(param_4, param_5, param_6) >= 2;
        }
        else
        {
            _1401 = _1391;
        }
        if (_1401)
        {
            continue;
        }
        int2 param_7 = at;
        int param_8 = 2;
        int param_9 = 0;
        if ((maskCatAt(param_7, param_8, param_9) & 128) == 0)
        {
            continue;
        }
        if ((i & 1) == 1)
        {
            _1418 = f.x;
        }
        else
        {
            _1418 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1431 = f.y;
        }
        else
        {
            _1431 = 1.0f - f.y;
        }
        sum += (_1418 * _1431);
    }
    return sum;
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

void frag_main()
{
    float2 q = (gl_FragCoord.xy / 24.0f.xx) - 14.0f.xx;
    float2 param = q;
    float param_1 = ambient_contact.w;
    float base = terrainBaseClamped(param, param_1);
    float3 p3 = float3(q, base + 0.100000001490116119384765625f);
    float3 param_2 = p3;
    float inRoom = indoors(param_2);
    float roomOut = 1.0f - smoothstep(0.319999992847442626953125f, 0.4799999892711639404296875f, inRoom);
    float2 param_3 = q;
    float param_4 = base;
    float bank = wallBank(param_3, param_4);
    float2 param_5 = q;
    float overhead = smoothstep(1.10000002384185791015625f, 2.5f, max(0.0f, topAt(param_5) - base));
    float2 param_6 = q + float2(0.2800000011920928955078125f, 0.0f);
    overhead += smoothstep(1.10000002384185791015625f, 2.5f, max(0.0f, topAt(param_6) - base));
    float2 param_7 = q - float2(0.2800000011920928955078125f, 0.0f);
    overhead += smoothstep(1.10000002384185791015625f, 2.5f, max(0.0f, topAt(param_7) - base));
    float2 param_8 = q + float2(0.0f, 0.2800000011920928955078125f);
    overhead += smoothstep(1.10000002384185791015625f, 2.5f, max(0.0f, topAt(param_8) - base));
    float2 param_9 = q - float2(0.0f, 0.2800000011920928955078125f);
    overhead += smoothstep(1.10000002384185791015625f, 2.5f, max(0.0f, topAt(param_9) - base));
    overhead *= 0.20000000298023223876953125f;
    float2 param_10 = q;
    float2 l = lotSource(param_10);
    uint _1829_dummy_parameter;
    bool _1831 = int2(spvTextureSize(surMask, uint(0), _1829_dummy_parameter)).x > 4;
    bool _1837;
    if (_1831)
    {
        _1837 = ambient_seasonExtra2.w > 0.5f;
    }
    else
    {
        _1837 = _1831;
    }
    bool hasSur = _1837;
    float surPaved = 0.0f;
    float surWater = 0.0f;
    float surCement = 0.0f;
    float2 param_11 = l;
    float param_12;
    float param_13;
    float param_14;
    sampleSurroundingsMask(param_11, param_12, param_13, param_14);
    surPaved = param_12;
    surWater = param_13;
    surCement = param_14;
    float2 param_15 = q;
    bool param_16 = hasSur;
    float param_17 = surPaved;
    float _1857 = pavedAt(param_15, param_16, param_17);
    float paved = _1857;
    float2 param_18 = q;
    bool param_19 = hasSur;
    float param_20 = surWater;
    float water = waterAt(param_18, param_19, param_20);
    float2 param_21 = q;
    bool param_22 = hasSur;
    float param_23 = surCement;
    float cement = cementAt(param_21, param_22, param_23);
    float2 wCoord = float2(dot(l, float2(0.92847669124603271484375f, 0.37139070034027099609375f)) * 0.085000000894069671630859375f, dot(l, float2(-0.37139070034027099609375f, 0.92847669124603271484375f)) * 0.2199999988079071044921875f);
    float2 param_24 = wCoord + float2(3.7000000476837158203125f, 7.099999904632568359375f);
    float2 param_25 = (l * 0.14000000059604644775390625f) + 11.30000019073486328125f.xx;
    float windSwell = (valueNoise(param_24) * 0.7599999904632568359375f) + (valueNoise(param_25) * 0.23999999463558197021484375f);
    float2 param_26 = l;
    float dirt = dirtField(param_26);
    field0 = float4(roomOut, bank, overhead, paved);
    field1 = float4(water, cement, windSwell, dirt);
}

SPIRV_Cross_Output main(SPIRV_Cross_Input stage_input)
{
    gl_FragCoord = stage_input.gl_FragCoord;
    gl_FragCoord.w = 1.0 / gl_FragCoord.w;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.field0 = field0;
    stage_output.field1 = field1;
    return stage_output;
}
