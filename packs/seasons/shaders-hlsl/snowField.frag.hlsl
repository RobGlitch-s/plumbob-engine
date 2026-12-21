static const float2 _1670[8] = { float2(1.0f, 0.0f), 0.707106769084930419921875f.xx, float2(0.0f, 1.0f), float2(-0.707106769084930419921875f, 0.707106769084930419921875f), float2(-1.0f, 0.0f), (-0.707106769084930419921875f).xx, float2(0.0f, -1.0f), float2(0.707106769084930419921875f, -0.707106769084930419921875f) };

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
    bool _138 = size.x <= 0.0f;
    bool _145;
    if (!_138)
    {
        _145 = size.y <= 0.0f;
    }
    else
    {
        _145 = _138;
    }
    if (_145)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _162;
    if (orientation == 1)
    {
        _162 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _177;
        if (orientation == 2)
        {
            _177 = size - _point;
        }
        else
        {
            float2 _187;
            if (orientation == 3)
            {
                _187 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _187 = _point;
            }
            _177 = _187;
        }
        _162 = _177;
    }
    float2 source = _162;
    uint _211_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _211_dummy_parameter));
    bool _218 = mapSize.y >= (mapSize.x * 2);
    bool _224;
    if (_218)
    {
        _224 = mapSize.x > 1;
    }
    else
    {
        _224 = _218;
    }
    int2 _225;
    if (_224)
    {
        _225 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _225 = mapSize;
    }
    int2 baseSize = _225;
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
    int _325;
    if ((orient & 1) == 0)
    {
        _325 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _325 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _325;
    int margin = int(ambient_frame.w + 0.5f);
    int _346;
    if (hTiles > 0)
    {
        _346 = hTiles + (2 * margin);
    }
    else
    {
        _346 = size.x;
    }
    return _346;
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _364 = (row < 0) || (row >= stories);
    bool _371;
    if (!_364)
    {
        _371 = at.x < 0;
    }
    else
    {
        _371 = _364;
    }
    bool _378;
    if (!_371)
    {
        _378 = at.y < 0;
    }
    else
    {
        _378 = _371;
    }
    bool _387;
    if (!_378)
    {
        _387 = at.x >= size.x;
    }
    else
    {
        _387 = _378;
    }
    bool _395;
    if (!_387)
    {
        _395 = at.y >= bandH;
    }
    else
    {
        _395 = _387;
    }
    if (_395)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _406 = band < 0;
    bool _417;
    if (!_406)
    {
        _417 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _417 = _406;
    }
    if (_417)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

float indoors(float3 lot)
{
    uint _475_dummy_parameter;
    int2 mSize = int2(spvTextureSize(indoorMap, uint(0), _475_dummy_parameter));
    int2 param = mSize;
    int bandH = indoorBandH(param);
    int stories = max(1, (mSize.y / max(1, (5 * bandH))));
    float2 cell = (lot.xy + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.20000000298023223876953125f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _528;
    float _541;
    float2 _655;
    float2 _663;
    for (int i = 0; i < 4; i++)
    {
        if ((i & 1) == 1)
        {
            _528 = f.x;
        }
        else
        {
            _528 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _541 = f.y;
        }
        else
        {
            _541 = 1.0f - f.y;
        }
        float weight = _528 * _541;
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
            _655 = float2(1.0f, -1.0f);
        }
        else
        {
            if (part == 2)
            {
                _663 = float2(-1.0f, 1.0f);
            }
            else
            {
                bool2 _672 = (part == 3).xx;
                _663 = float2(_672.x ? (-1.0f).xx.x : 1.0f.xx.x, _672.y ? (-1.0f).xx.y : 1.0f.xx.y);
            }
            _655 = _663;
        }
        float2 toward = _655;
        sum += (weight * smoothstep(-0.0599999986588954925537109375f, 0.0599999986588954925537109375f, dot(((lot.xy + ambient_frame.w.xx) - float2(at)) - 0.5f.xx, toward)));
    }
    return sum;
}

float topAt(float2 at)
{
    uint _856_dummy_parameter;
    float2 gridSize = float2(int2(spvTextureSize(heightMap, uint(0), _856_dummy_parameter)));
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
        float2 d = _1670[i];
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
    float2 _756;
    if (orientation == 1)
    {
        _756 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _770;
        if (orientation == 2)
        {
            _770 = size - camera;
        }
        else
        {
            float2 _779;
            if (orientation == 3)
            {
                _779 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _779 = camera;
            }
            _770 = _779;
        }
        _756 = _770;
    }
    return _756;
}

void sampleSurroundingsMask(float2 srcPt, out float outPaved, out float outWater, out float outCement)
{
    outPaved = 0.0f;
    outWater = 0.0f;
    outCement = 0.0f;
    uint _880_dummy_parameter;
    int2 sSize = int2(spvTextureSize(surMask, uint(0), _880_dummy_parameter));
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
    float _958;
    float _971;
    float _986;
    float _999;
    float _1014;
    float _1027;
    for (int i = 0; i < 4; i++)
    {
        int2 at = clamp(base + int2(i & 1, i >> 1), int2(0, 0), sSize - int2(1, 1));
        int code = int((surMask.Load(int3(at, 0)).x * 255.0f) + 0.5f);
        if ((i & 1) == 1)
        {
            _958 = fp.x;
        }
        else
        {
            _958 = 1.0f - fp.x;
        }
        if ((i >> 1) == 1)
        {
            _971 = fp.y;
        }
        else
        {
            _971 = 1.0f - fp.y;
        }
        float wp = _958 * _971;
        if ((i & 1) == 1)
        {
            _986 = fc.x;
        }
        else
        {
            _986 = 1.0f - fc.x;
        }
        if ((i >> 1) == 1)
        {
            _999 = fc.y;
        }
        else
        {
            _999 = 1.0f - fc.y;
        }
        float wc = _986 * _999;
        if ((i & 1) == 1)
        {
            _1014 = fracCell.x;
        }
        else
        {
            _1014 = 1.0f - fracCell.x;
        }
        if ((i >> 1) == 1)
        {
            _1027 = fracCell.y;
        }
        else
        {
            _1027 = 1.0f - fracCell.y;
        }
        float ww = _1014 * _1027;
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
    uint _443_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _443_dummy_parameter));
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
    bool _1078 = any(bool2(sourcePoint.x < 1.0f.xx.x, sourcePoint.y < 1.0f.xx.y));
    bool _1090;
    if (!_1078)
    {
        float2 _1087 = ambient_drift.zw - 1.0f.xx;
        _1090 = any(bool2(sourcePoint.x > _1087.x, sourcePoint.y > _1087.y));
    }
    else
    {
        _1090 = _1078;
    }
    bool scenery = _1090;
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
    float _1247;
    float _1260;
    float2 _1281;
    float2 _1287;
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
        bool _1195 = (f4 & 16) == 0;
        bool _1203;
        if (!_1195)
        {
            _1203 = (f4 & 160) != 0;
        }
        else
        {
            _1203 = _1195;
        }
        if (_1203)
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
            _1247 = f.x;
        }
        else
        {
            _1247 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1260 = f.y;
        }
        else
        {
            _1260 = 1.0f - f.y;
        }
        float weight = _1247 * _1260;
        int part = f4 & 7;
        if (part != 0)
        {
            if (part == 1)
            {
                _1281 = float2(1.0f, -1.0f);
            }
            else
            {
                if (part == 2)
                {
                    _1287 = float2(-1.0f, 1.0f);
                }
                else
                {
                    bool2 _1293 = (part == 3).xx;
                    _1287 = float2(_1293.x ? (-1.0f).xx.x : 1.0f.xx.x, _1293.y ? (-1.0f).xx.y : 1.0f.xx.y);
                }
                _1281 = _1287;
            }
            float2 toward = _1281;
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
    bool _1456 = any(bool2(sourcePoint.x < 1.0f.xx.x, sourcePoint.y < 1.0f.xx.y));
    bool _1468;
    if (!_1456)
    {
        float2 _1465 = ambient_drift.zw - 1.0f.xx;
        _1468 = any(bool2(sourcePoint.x > _1465.x, sourcePoint.y > _1465.y));
    }
    else
    {
        _1468 = _1456;
    }
    if (_1468 && hasSur)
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
    float _1562;
    float _1575;
    for (int i = 0; i < 4; i++)
    {
        int2 at = base + int2(i & 1, i >> 1);
        int2 param_1 = at;
        int param_2 = 1;
        int param_3 = 0;
        bool _1535 = maskCatAt(param_1, param_2, param_3) == 0;
        bool _1545;
        if (!_1535)
        {
            int2 param_4 = at;
            int param_5 = 0;
            int param_6 = 0;
            _1545 = maskCatAt(param_4, param_5, param_6) >= 2;
        }
        else
        {
            _1545 = _1535;
        }
        if (_1545)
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
            _1562 = f.x;
        }
        else
        {
            _1562 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1575 = f.y;
        }
        else
        {
            _1575 = 1.0f - f.y;
        }
        sum += (_1562 * _1575);
    }
    return sum;
}

float cementAt(float2 q, bool hasSur, float surCement)
{
    float2 param = q;
    float2 sourcePoint = lotSource(param);
    bool _1327 = any(bool2(sourcePoint.x < 1.0f.xx.x, sourcePoint.y < 1.0f.xx.y));
    bool _1339;
    if (!_1327)
    {
        float2 _1336 = ambient_drift.zw - 1.0f.xx;
        _1339 = any(bool2(sourcePoint.x > _1336.x, sourcePoint.y > _1336.y));
    }
    else
    {
        _1339 = _1327;
    }
    if (_1339)
    {
        return hasSur ? surCement : 0.0f;
    }
    float2 cell = (q + ambient_frame.w.xx) - 0.5f.xx;
    int2 base = int2(floor(cell));
    float2 f = clamp(((frac(cell) - 0.5f.xx) / 0.4000000059604644775390625f.xx) + 0.5f.xx, 0.0f.xx, 1.0f.xx);
    float sum = 0.0f;
    float _1419;
    float _1432;
    for (int i = 0; i < 4; i++)
    {
        int2 at = base + int2(i & 1, i >> 1);
        int2 param_1 = at;
        int param_2 = 1;
        int param_3 = 0;
        bool _1392 = maskCatAt(param_1, param_2, param_3) == 0;
        bool _1402;
        if (!_1392)
        {
            int2 param_4 = at;
            int param_5 = 0;
            int param_6 = 0;
            _1402 = maskCatAt(param_4, param_5, param_6) >= 2;
        }
        else
        {
            _1402 = _1392;
        }
        if (_1402)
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
            _1419 = f.x;
        }
        else
        {
            _1419 = 1.0f - f.x;
        }
        if ((i >> 1) == 1)
        {
            _1432 = f.y;
        }
        else
        {
            _1432 = 1.0f - f.y;
        }
        sum += (_1419 * _1432);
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
    uint _1830_dummy_parameter;
    bool _1832 = int2(spvTextureSize(surMask, uint(0), _1830_dummy_parameter)).x > 4;
    bool _1838;
    if (_1832)
    {
        _1838 = ambient_seasonExtra2.w > 0.5f;
    }
    else
    {
        _1838 = _1832;
    }
    bool hasSur = _1838;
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
    float _1858 = pavedAt(param_15, param_16, param_17);
    float paved = _1858;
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
