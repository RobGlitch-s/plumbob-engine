static const float2 _1045[5] = { float2(-0.89442718029022216796875f, -0.447213590145111083984375f), float2(0.89442718029022216796875f, -0.447213590145111083984375f), (-0.7071068286895751953125f).xx, float2(0.7071068286895751953125f, -0.7071068286895751953125f), float2(0.0f, -1.0f) };
static const float2 _1474[2] = { (-0.7071068286895751953125f).xx, float2(0.7071068286895751953125f, -0.7071068286895751953125f) };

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

Texture2D<float4> overheadMap : register(t3, space2);
SamplerState _overheadMap_sampler : register(s3, space2);
Texture2D<float4> depthMap : register(t1, space2);
SamplerState _depthMap_sampler : register(s1, space2);
Texture2D<float4> groundMap : register(t2, space2);
SamplerState _groundMap_sampler : register(s2, space2);
Texture2D<float4> trailMap : register(t4, space2);
SamplerState _trailMap_sampler : register(s4, space2);
Texture2D<float4> outFloraMap : register(t5, space2);
SamplerState _outFloraMap_sampler : register(s5, space2);
Texture2D<float4> ambientMap : register(t0, space2);
SamplerState _ambientMap_sampler : register(s0, space2);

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

uint2 spvTextureSize(Texture2D<float4> Tex, uint Level, out uint Param)
{
    uint2 ret;
    Tex.GetDimensions(Level, ret.x, ret.y, Param);
    return ret;
}

float hash12(float2 q)
{
    float3 r = frac(q.xyx * 0.103100001811981201171875f);
    r += dot(r, r.yzx + 33.3300018310546875f.xxx).xxx;
    return frac((r.x + r.y) * r.z);
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _128;
    if (terrain)
    {
        _128 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _128 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _128;
    float _152;
    if (terrain)
    {
        _152 = key;
    }
    else
    {
        _152 = key - (0.800000011920928955078125f * h);
    }
    float s = _152;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float architecturalExposure(float3 _point)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _260;
    if (orientation == 1)
    {
        _260 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _275;
        if (orientation == 2)
        {
            _275 = size - _point.xy;
        }
        else
        {
            float2 _286;
            if (orientation == 3)
            {
                _286 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _286 = _point.xy;
            }
            _275 = _286;
        }
        _260 = _275;
    }
    float2 source = _260;
    bool _308 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _316;
    if (!_308)
    {
        _316 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _316 = _308;
    }
    if (_316)
    {
        return 1.0f;
    }
    uint _331_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _331_dummy_parameter));
    bool _338 = mapSize.y >= (mapSize.x * 2);
    bool _344;
    if (_338)
    {
        _344 = mapSize.x > 1;
    }
    else
    {
        _344 = _338;
    }
    bool hasBand1 = _344;
    int2 _347;
    if (hasBand1)
    {
        _347 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _347 = mapSize;
    }
    int2 baseSize = _347;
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

float exposedAt(float2 pixel)
{
    float depth = depthMap.Load(int3(int2(pixel), 0)).x;
    bool terrain = depth >= 1.0f;
    if (terrain)
    {
        depth = groundMap.Load(int3(int2(pixel), 0)).x;
    }
    if (depth >= 1.0f)
    {
        return 1.0f;
    }
    float _815;
    if (terrain)
    {
        _815 = ambient_view.w;
    }
    else
    {
        _815 = 0.0f;
    }
    float2 param = (pixel - ambient_view.xy) / ambient_view.z.xx;
    float param_1 = ((0.62000000476837158203125f - depth) / 0.0030000000260770320892333984375f) + _815;
    bool param_2 = terrain;
    float2 param_3 = ambient_frame.xy;
    float3 _point = lotPoint(param, param_1, param_2, param_3);
    float3 param_4 = _point;
    return architecturalExposure(param_4);
}

float4 atmosPosAt(float2 px)
{
    float2 cpx = clamp(px, 0.5f.xx, ambient_extent.xy - 0.5f.xx);
    float2 sc = (cpx - ambient_view.xy) / max(ambient_view.z, 0.25f).xx;
    float d = depthMap.Load(int3(int2(cpx), 0)).x;
    if (d < 1.0f)
    {
        return float4(sc, (0.62000000476837158203125f - d) / 0.0030000000260770320892333984375f, 0.0f);
    }
    float g = groundMap.Load(int3(int2(cpx), 0)).x;
    if (g < 1.0f)
    {
        return float4(sc, ((0.62000000476837158203125f - g) / 0.0030000000260770320892333984375f) + ambient_view.w, 0.5f);
    }
    return float4(sc, -100000.0f, 1.0f);
}

float atmosMeshKey(float4 pos)
{
    if (pos.w < 0.25f)
    {
        return pos.z;
    }
    if (pos.w < 0.75f)
    {
        float2 param = pos.xy;
        float param_1 = pos.z;
        bool param_2 = true;
        float2 param_3 = ambient_frame.xy;
        float3 lp = lotPoint(param, param_1, param_2, param_3);
        return (lp.x + lp.y) + (0.800000011920928955078125f * lp.z);
    }
    return -100000.0f;
}

float terrainBaseAt(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _492;
    if (orientation == 1)
    {
        _492 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _506;
        if (orientation == 2)
        {
            _506 = size - _point;
        }
        else
        {
            float2 _515;
            if (orientation == 3)
            {
                _515 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _515 = _point;
            }
            _506 = _515;
        }
        _492 = _506;
    }
    float2 source = _492;
    bool _533 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _541;
    if (!_533)
    {
        _541 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _541 = _533;
    }
    if (_541)
    {
        return fallback;
    }
    uint _549_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _549_dummy_parameter));
    bool _556 = mapSize.y >= (mapSize.x * 2);
    bool _562;
    if (_556)
    {
        _562 = mapSize.x > 1;
    }
    else
    {
        _562 = _556;
    }
    int2 _563;
    if (_562)
    {
        _563 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _563 = mapSize;
    }
    int2 baseSize = _563;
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

bool isExposedRoofAt(float2 px, float scale, out float outKey)
{
    outKey = -100000.0f;
    float2 param = px;
    float4 c = atmosPosAt(param);
    if (c.w > 0.25f)
    {
        return false;
    }
    float2 param_1 = c.xy;
    float param_2 = c.z;
    bool param_3 = false;
    float2 param_4 = ambient_frame.xy;
    float3 lot = lotPoint(param_1, param_2, param_3, param_4);
    float2 param_5 = lot.xy;
    float param_6 = lot.z;
    if ((lot.z - terrainBaseAt(param_5, param_6)) <= 3.0f)
    {
        return false;
    }
    float3 param_7 = lot + float3(0.0f, 0.0f, 0.449999988079071044921875f);
    if (architecturalExposure(param_7) <= 0.5f)
    {
        return false;
    }
    float3 v0 = float3(c.xy, c.z * 27.7128124237060546875f);
    float2 maxPx = ambient_extent.xy - 0.5f.xx;
    float rP = max(2.0f, 6.0f * scale);
    float wP = max(0.800000011920928955078125f, 1.5f * scale);
    for (int i = 0; i < 5; i++)
    {
        float2 dir = _1045[i];
        float2 perp = float2(-dir.y, dir.x);
        float2 pML = (px + (dir * (0.5f * rP))) + (perp * (0.5f * wP));
        float2 pMR = (px + (dir * (0.5f * rP))) - (perp * (0.5f * wP));
        float2 pT = px + (dir * rP);
        float2 pL = (px + (dir * rP)) + (perp * wP);
        float2 pR = (px + (dir * rP)) - (perp * wP);
        bool _1110 = any(bool2(pML.x < 0.5f.xx.x, pML.y < 0.5f.xx.y));
        bool _1118;
        if (!_1110)
        {
            _1118 = any(bool2(pML.x > maxPx.x, pML.y > maxPx.y));
        }
        else
        {
            _1118 = _1110;
        }
        bool _1125;
        if (!_1118)
        {
            _1125 = any(bool2(pMR.x < 0.5f.xx.x, pMR.y < 0.5f.xx.y));
        }
        else
        {
            _1125 = _1118;
        }
        bool _1133;
        if (!_1125)
        {
            _1133 = any(bool2(pMR.x > maxPx.x, pMR.y > maxPx.y));
        }
        else
        {
            _1133 = _1125;
        }
        bool _1140;
        if (!_1133)
        {
            _1140 = any(bool2(pT.x < 0.5f.xx.x, pT.y < 0.5f.xx.y));
        }
        else
        {
            _1140 = _1133;
        }
        bool _1148;
        if (!_1140)
        {
            _1148 = any(bool2(pT.x > maxPx.x, pT.y > maxPx.y));
        }
        else
        {
            _1148 = _1140;
        }
        bool _1155;
        if (!_1148)
        {
            _1155 = any(bool2(pL.x < 0.5f.xx.x, pL.y < 0.5f.xx.y));
        }
        else
        {
            _1155 = _1148;
        }
        bool _1163;
        if (!_1155)
        {
            _1163 = any(bool2(pL.x > maxPx.x, pL.y > maxPx.y));
        }
        else
        {
            _1163 = _1155;
        }
        bool _1170;
        if (!_1163)
        {
            _1170 = any(bool2(pR.x < 0.5f.xx.x, pR.y < 0.5f.xx.y));
        }
        else
        {
            _1170 = _1163;
        }
        bool _1178;
        if (!_1170)
        {
            _1178 = any(bool2(pR.x > maxPx.x, pR.y > maxPx.y));
        }
        else
        {
            _1178 = _1170;
        }
        if (_1178)
        {
            continue;
        }
        float2 param_8 = pL;
        float4 qL = atmosPosAt(param_8);
        float3 vL = float3(qL.xy, qL.z * 27.7128124237060546875f);
        bool _1197 = qL.w >= 0.25f;
        bool _1209;
        if (!_1197)
        {
            _1209 = abs(vL.z - v0.z) >= 22.0f;
        }
        else
        {
            _1209 = _1197;
        }
        if (_1209)
        {
            continue;
        }
        float2 param_9 = pR;
        float4 qR = atmosPosAt(param_9);
        float3 vR = float3(qR.xy, qR.z * 27.7128124237060546875f);
        bool _1228 = qR.w >= 0.25f;
        bool _1239;
        if (!_1228)
        {
            _1239 = abs(vR.z - v0.z) >= 22.0f;
        }
        else
        {
            _1239 = _1228;
        }
        bool _1251;
        if (!_1239)
        {
            _1251 = abs(vL.z - vR.z) >= 7.5f;
        }
        else
        {
            _1251 = _1239;
        }
        if (_1251)
        {
            continue;
        }
        float3 cr = cross(vL - v0, vR - v0);
        float crLen = length(cr);
        if (crLen <= 1.0f)
        {
            continue;
        }
        float3 nW = cr / crLen.xxx;
        if (nW.z < 0.0f)
        {
            nW = -nW;
        }
        float wFacing = dot(nW, float3(0.0f, -0.866025388240814208984375f, 0.5f));
        bool _1294 = (wFacing <= 0.319999992847442626953125f) || (wFacing >= 0.89999997615814208984375f);
        bool _1302;
        if (!_1294)
        {
            _1302 = nW.z <= 0.3499999940395355224609375f;
        }
        else
        {
            _1302 = _1294;
        }
        bool _1311;
        if (!_1302)
        {
            _1311 = abs(nW.x) <= 0.1500000059604644775390625f;
        }
        else
        {
            _1311 = _1302;
        }
        if (_1311)
        {
            continue;
        }
        float2 param_10 = pT;
        float4 qT = atmosPosAt(param_10);
        float3 vT = float3(qT.xy, qT.z * 27.7128124237060546875f);
        bool _1330 = qT.w >= 0.25f;
        bool _1341;
        if (!_1330)
        {
            _1341 = abs(vT.z - v0.z) >= 22.0f;
        }
        else
        {
            _1341 = _1330;
        }
        bool _1356;
        if (!_1341)
        {
            _1356 = (abs(dot(vT - v0, nW)) / nW.z) >= 0.550000011920928955078125f;
        }
        else
        {
            _1356 = _1341;
        }
        if (_1356)
        {
            continue;
        }
        float2 param_11 = pML;
        float4 qML = atmosPosAt(param_11);
        float3 vML = float3(qML.xy, qML.z * 27.7128124237060546875f);
        bool _1375 = qML.w >= 0.25f;
        bool _1387;
        if (!_1375)
        {
            _1387 = abs(vML.z - v0.z) >= 14.0f;
        }
        else
        {
            _1387 = _1375;
        }
        bool _1401;
        if (!_1387)
        {
            _1401 = (abs(dot(vML - v0, nW)) / nW.z) >= 0.550000011920928955078125f;
        }
        else
        {
            _1401 = _1387;
        }
        if (_1401)
        {
            continue;
        }
        float2 param_12 = pMR;
        float4 qMR = atmosPosAt(param_12);
        float3 vMR = float3(qMR.xy, qMR.z * 27.7128124237060546875f);
        bool _1420 = qMR.w >= 0.25f;
        bool _1431;
        if (!_1420)
        {
            _1431 = abs(vMR.z - v0.z) >= 14.0f;
        }
        else
        {
            _1431 = _1420;
        }
        bool _1445;
        if (!_1431)
        {
            _1445 = (abs(dot(vMR - v0, nW)) / nW.z) >= 0.550000011920928955078125f;
        }
        else
        {
            _1445 = _1431;
        }
        if (_1445)
        {
            continue;
        }
        outKey = c.z;
        return true;
    }
    float rF = max(6.0f, 20.0f * scale);
    float wF = max(3.0f, 9.0f * scale);
    for (int i_1 = 0; i_1 < 2; i_1++)
    {
        float2 dir_1 = _1474[i_1];
        float2 perp_1 = float2(-dir_1.y, dir_1.x);
        float2 pML_1 = (px + (dir_1 * (0.5f * rF))) + (perp_1 * (0.5f * wF));
        float2 pMR_1 = (px + (dir_1 * (0.5f * rF))) - (perp_1 * (0.5f * wF));
        float2 pT_1 = px + (dir_1 * rF);
        float2 pL_1 = (px + (dir_1 * rF)) + (perp_1 * wF);
        float2 pR_1 = (px + (dir_1 * rF)) - (perp_1 * wF);
        bool _1539 = any(bool2(pML_1.x < 0.5f.xx.x, pML_1.y < 0.5f.xx.y));
        bool _1547;
        if (!_1539)
        {
            _1547 = any(bool2(pML_1.x > maxPx.x, pML_1.y > maxPx.y));
        }
        else
        {
            _1547 = _1539;
        }
        bool _1554;
        if (!_1547)
        {
            _1554 = any(bool2(pMR_1.x < 0.5f.xx.x, pMR_1.y < 0.5f.xx.y));
        }
        else
        {
            _1554 = _1547;
        }
        bool _1562;
        if (!_1554)
        {
            _1562 = any(bool2(pMR_1.x > maxPx.x, pMR_1.y > maxPx.y));
        }
        else
        {
            _1562 = _1554;
        }
        bool _1569;
        if (!_1562)
        {
            _1569 = any(bool2(pT_1.x < 0.5f.xx.x, pT_1.y < 0.5f.xx.y));
        }
        else
        {
            _1569 = _1562;
        }
        bool _1577;
        if (!_1569)
        {
            _1577 = any(bool2(pT_1.x > maxPx.x, pT_1.y > maxPx.y));
        }
        else
        {
            _1577 = _1569;
        }
        bool _1584;
        if (!_1577)
        {
            _1584 = any(bool2(pL_1.x < 0.5f.xx.x, pL_1.y < 0.5f.xx.y));
        }
        else
        {
            _1584 = _1577;
        }
        bool _1592;
        if (!_1584)
        {
            _1592 = any(bool2(pL_1.x > maxPx.x, pL_1.y > maxPx.y));
        }
        else
        {
            _1592 = _1584;
        }
        bool _1599;
        if (!_1592)
        {
            _1599 = any(bool2(pR_1.x < 0.5f.xx.x, pR_1.y < 0.5f.xx.y));
        }
        else
        {
            _1599 = _1592;
        }
        bool _1607;
        if (!_1599)
        {
            _1607 = any(bool2(pR_1.x > maxPx.x, pR_1.y > maxPx.y));
        }
        else
        {
            _1607 = _1599;
        }
        if (_1607)
        {
            continue;
        }
        float2 param_13 = pL_1;
        float4 qL_1 = atmosPosAt(param_13);
        float3 vL_1 = float3(qL_1.xy, qL_1.z * 27.7128124237060546875f);
        bool _1626 = qL_1.w >= 0.25f;
        bool _1638;
        if (!_1626)
        {
            _1638 = abs(vL_1.z - v0.z) >= 48.0f;
        }
        else
        {
            _1638 = _1626;
        }
        if (_1638)
        {
            continue;
        }
        float2 param_14 = pR_1;
        float4 qR_1 = atmosPosAt(param_14);
        float3 vR_1 = float3(qR_1.xy, qR_1.z * 27.7128124237060546875f);
        bool _1657 = qR_1.w >= 0.25f;
        bool _1668;
        if (!_1657)
        {
            _1668 = abs(vR_1.z - v0.z) >= 48.0f;
        }
        else
        {
            _1668 = _1657;
        }
        bool _1679;
        if (!_1668)
        {
            _1679 = abs(vL_1.z - vR_1.z) >= 20.0f;
        }
        else
        {
            _1679 = _1668;
        }
        if (_1679)
        {
            continue;
        }
        float3 cr_1 = cross(vL_1 - v0, vR_1 - v0);
        float crLen_1 = length(cr_1);
        if (crLen_1 <= 1.0f)
        {
            continue;
        }
        float3 nW_1 = cr_1 / crLen_1.xxx;
        if (nW_1.z < 0.0f)
        {
            nW_1 = -nW_1;
        }
        float wFacing_1 = dot(nW_1, float3(0.0f, -0.866025388240814208984375f, 0.5f));
        bool _1716 = wFacing_1 < 0.920000016689300537109375f;
        bool _1723;
        if (!_1716)
        {
            _1723 = nW_1.z <= 0.3499999940395355224609375f;
        }
        else
        {
            _1723 = _1716;
        }
        if (_1723)
        {
            continue;
        }
        float2 param_15 = pT_1;
        float4 qT_1 = atmosPosAt(param_15);
        float3 vT_1 = float3(qT_1.xy, qT_1.z * 27.7128124237060546875f);
        bool _1742 = qT_1.w >= 0.25f;
        bool _1753;
        if (!_1742)
        {
            _1753 = abs(vT_1.z - v0.z) >= 48.0f;
        }
        else
        {
            _1753 = _1742;
        }
        bool _1767;
        if (!_1753)
        {
            _1767 = (abs(dot(vT_1 - v0, nW_1)) / nW_1.z) >= 0.800000011920928955078125f;
        }
        else
        {
            _1767 = _1753;
        }
        if (_1767)
        {
            continue;
        }
        float2 param_16 = pML_1;
        float4 qML_1 = atmosPosAt(param_16);
        float3 vML_1 = float3(qML_1.xy, qML_1.z * 27.7128124237060546875f);
        bool _1786 = qML_1.w >= 0.25f;
        bool _1798;
        if (!_1786)
        {
            _1798 = abs(vML_1.z - v0.z) >= 28.0f;
        }
        else
        {
            _1798 = _1786;
        }
        bool _1812;
        if (!_1798)
        {
            _1812 = (abs(dot(vML_1 - v0, nW_1)) / nW_1.z) >= 0.800000011920928955078125f;
        }
        else
        {
            _1812 = _1798;
        }
        if (_1812)
        {
            continue;
        }
        float2 param_17 = pMR_1;
        float4 qMR_1 = atmosPosAt(param_17);
        float3 vMR_1 = float3(qMR_1.xy, qMR_1.z * 27.7128124237060546875f);
        bool _1831 = qMR_1.w >= 0.25f;
        bool _1842;
        if (!_1831)
        {
            _1842 = abs(vMR_1.z - v0.z) >= 28.0f;
        }
        else
        {
            _1842 = _1831;
        }
        bool _1856;
        if (!_1842)
        {
            _1856 = (abs(dot(vMR_1 - v0, nW_1)) / nW_1.z) >= 0.800000011920928955078125f;
        }
        else
        {
            _1856 = _1842;
        }
        if (_1856)
        {
            continue;
        }
        outKey = c.z;
        return true;
    }
    return false;
}

float4 rooftopEaveDroplets(float2 pixel, float2 q, float scale, float time, float dripDrive, float3 localLight, float flash)
{
    float zoomFade = smoothstep(0.449999988079071044921875f, 0.89999997615814208984375f, scale);
    bool _1872 = zoomFade <= 0.00999999977648258209228515625f;
    bool _1880;
    if (!_1872)
    {
        _1880 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _1880 = _1872;
    }
    if (_1880)
    {
        return 0.0f.xxxx;
    }
    float colX = q.x - ambient_frame.x;
    float colId = floor(colX / 18.0f);
    float2 param = float2(colId, 47.299999237060546875f);
    float colHash = hash12(param);
    float spoutSceneX = (((colId + 0.180000007152557373046875f) + (0.63999998569488525390625f * colHash)) * 18.0f) + ambient_frame.x;
    float dxScene = q.x - spoutSceneX;
    if (abs(dxScene) > 1.7999999523162841796875f)
    {
        return 0.0f.xxxx;
    }
    float spoutPxX = ambient_view.x + (spoutSceneX * scale);
    bool _1934 = spoutPxX < 2.0f;
    bool _1943;
    if (!_1934)
    {
        _1943 = spoutPxX >= (ambient_extent.x - 2.0f);
    }
    else
    {
        _1943 = _1934;
    }
    if (_1943)
    {
        return 0.0f.xxxx;
    }
    float2 param_1 = pixel;
    float4 cHere = atmosPosAt(param_1);
    float4 param_2 = cHere;
    float keyPixel = atmosMeshKey(param_2);
    bool found = false;
    float foundDy = 0.0f;
    float eaveKey = 0.0f;
    float param_6;
    for (int i = 0; i <= 13; i++)
    {
        float dy = 1.0f + (4.0f * float(i));
        float candY = pixel.y - (dy * scale);
        if (candY < 2.0f)
        {
            break;
        }
        float2 param_3 = float2(spoutPxX, candY);
        float4 cUp = atmosPosAt(param_3);
        bool _1993 = cUp.w < 0.25f;
        bool _2006;
        if (_1993)
        {
            _2006 = cUp.z > ((keyPixel + (0.0199999995529651641845703125f * dy)) + 0.119999997317790985107421875f);
        }
        else
        {
            _2006 = _1993;
        }
        if (_2006)
        {
            float candKey = 0.0f;
            float2 param_4 = float2(spoutPxX, candY);
            float param_5 = scale;
            bool _2017 = isExposedRoofAt(param_4, param_5, param_6);
            candKey = param_6;
            if (_2017)
            {
                found = true;
                foundDy = dy;
                eaveKey = candKey;
                break;
            }
        }
    }
    if (!found)
    {
        return 0.0f.xxxx;
    }
    float lo = max(0.0f, foundDy - 4.0f);
    float hi = foundDy;
    float param_9;
    for (int k = 0; k < 3; k++)
    {
        float mid = 0.5f * (lo + hi);
        float candKey_1 = 0.0f;
        float2 param_7 = float2(spoutPxX, pixel.y - (mid * scale));
        float param_8 = scale;
        bool _2063 = isExposedRoofAt(param_7, param_8, param_9);
        candKey_1 = param_9;
        if (_2063)
        {
            hi = mid;
            eaveKey = candKey_1;
        }
        else
        {
            lo = mid;
        }
    }
    float eaveDy = hi;
    float2 belowPx1 = float2(spoutPxX, pixel.y - ((eaveDy - 3.5f) * scale));
    float2 belowPx2 = float2(spoutPxX, pixel.y - ((eaveDy - 7.0f) * scale));
    float dummyKey = 0.0f;
    float2 param_10 = belowPx1;
    float param_11 = scale;
    float param_12;
    bool _2103 = isExposedRoofAt(param_10, param_11, param_12);
    dummyKey = param_12;
    bool _2115;
    if (!_2103)
    {
        float2 param_13 = belowPx2;
        float param_14 = scale;
        float param_15;
        bool _2113 = isExposedRoofAt(param_13, param_14, param_15);
        dummyKey = param_15;
        _2115 = _2113;
    }
    else
    {
        _2115 = _2103;
    }
    if (_2115)
    {
        return 0.0f.xxxx;
    }
    float2 param_16 = belowPx1;
    float4 param_17 = atmosPosAt(param_16);
    float belowKey = atmosMeshKey(param_17);
    if ((eaveKey - belowKey) <= 0.1599999964237213134765625f)
    {
        return 0.0f.xxxx;
    }
    float fallDist = eaveDy;
    float keyDrop = eaveKey - (0.0199999995529651641845703125f * fallDist);
    if (keyDrop <= (keyPixel + 0.119999997317790985107421875f))
    {
        return 0.0f.xxxx;
    }
    float eaveSceneY = q.y - fallDist;
    float eaveBucket = floor((eaveSceneY - ambient_frame.y) / 16.0f);
    float2 param_18 = float2(colId, eaveBucket + 19.299999237060546875f);
    float spoutSeed = hash12(param_18);
    if (spoutSeed > (0.319999992847442626953125f + (0.37999999523162841796875f * dripDrive)))
    {
        return 0.0f.xxxx;
    }
    float2 param_19 = float2(colId + 11.69999980926513671875f, eaveBucket + 71.09999847412109375f);
    float period = lerp(3.2000000476837158203125f, 1.4500000476837158203125f, dripDrive) * (0.7200000286102294921875f + (0.64999997615814208984375f * hash12(param_19)));
    float2 param_20 = float2(colId + 37.09999847412109375f, eaveBucket + 5.900000095367431640625f);
    float phaseOff = hash12(param_20);
    float phase = frac((time / period) + phaseOff);
    bool hanging = phase < 0.20000000298023223876953125f;
    float dropY = 0.0f;
    float rx = 0.0f;
    float ry = 0.0f;
    float fade = 0.0f;
    if (hanging)
    {
        float swell = smoothstep(0.0f, 0.180000007152557373046875f, phase);
        dropY = 0.550000011920928955078125f + ((0.75f * swell) * swell);
        rx = lerp(0.2800000011920928955078125f, 0.439999997615814208984375f, swell);
        ry = lerp(0.449999988079071044921875f, 0.949999988079071044921875f, swell);
        fade = swell;
    }
    else
    {
        if (phase < 0.839999973773956298828125f)
        {
            float t = (phase - 0.20000000298023223876953125f) / 0.63999998569488525390625f;
            dropY = 1.2999999523162841796875f + ((46.0f * t) * t);
            rx = lerp(0.4000000059604644775390625f, 0.2800000011920928955078125f, t);
            ry = lerp(1.39999997615814208984375f, 4.400000095367431640625f, t);
            fade = 1.0f - smoothstep(0.7200000286102294921875f, 1.0f, t);
        }
        else
        {
            return 0.0f.xxxx;
        }
    }
    float effRx = max(rx, 0.36000001430511474609375f / scale);
    float dropX = clamp((ambient_tone.y * dropY) * 0.0500000007450580596923828125f, -0.5f, 0.5f);
    float2 rel = float2(dxScene - dropX, fallDist - dropY);
    float vPos = clamp(rel.y / max(ry, 0.20000000298023223876953125f), -1.0f, 1.0f);
    float _2303;
    if (rel.y < 0.0f)
    {
        _2303 = lerp(1.0f, 0.37999999523162841796875f, -vPos);
    }
    else
    {
        _2303 = lerp(1.0f, 0.819999992847442626953125f, vPos);
    }
    float taper = _2303;
    float d = length(float2(rel.x / max(effRx * taper, 0.14000000059604644775390625f), rel.y / max(ry, 0.20000000298023223876953125f)));
    float aa = 0.5f / scale;
    float body = ((1.0f - smoothstep(1.0f - aa, 1.0f + aa, d)) * fade) * zoomFade;
    if (body <= 0.004999999888241291046142578125f)
    {
        return 0.0f.xxxx;
    }
    float _2353;
    if (hanging)
    {
        _2353 = lerp(0.550000011920928955078125f, 1.0f, smoothstep(-0.85000002384185791015625f, 0.550000011920928955078125f, vPos));
    }
    else
    {
        _2353 = smoothstep(-1.0f, 0.449999988079071044921875f, vPos);
    }
    float tailGrad = _2353;
    float coreGrad = 1.0f - smoothstep(0.1500000059604644775390625f, 0.980000019073486328125f, d);
    float2 glintPos = float2(rel.x / max(effRx * 0.7200000286102294921875f, 0.14000000059604644775390625f), (rel.y - (ry * 0.319999992847442626953125f)) / max(ry * 0.4799999892711639404296875f, 0.180000007152557373046875f));
    float glint = exp((-dot(glintPos, glintPos)) * 2.400000095367431640625f) * body;
    float rim = smoothstep(0.550000011920928955078125f, 0.980000019073486328125f, d) * body;
    float nightDim = lerp(1.0f, 0.5f, ambient_weather.w);
    float3 _2411;
    if (ambient_params.y < 0.00999999977648258209228515625f)
    {
        _2411 = nightDim.xxx;
    }
    else
    {
        _2411 = lerp((0.579999983310699462890625f * nightDim).xxx, clamp(localLight, 0.3499999940395355224609375f.xxx, 1.75f.xxx), 0.7200000286102294921875f.xxx) + (float3(0.5f, 0.560000002384185791015625f, 0.680000007152557373046875f) * flash);
    }
    float3 dripShade = _2411;
    float streakCover = ((body * tailGrad) * (0.14000000059604644775390625f + (0.100000001490116119384765625f * dripDrive))) * (0.64999997615814208984375f + (0.3499999940395355224609375f * coreGrad));
    float glintCover = glint * (0.14000000059604644775390625f + (0.07999999821186065673828125f * dripDrive));
    float darkRim = rim * (0.07999999821186065673828125f + (0.039999999105930328369140625f * dripDrive));
    float3 waterCol = float3(0.660000026226043701171875f, 0.7400000095367431640625f, 0.839999973773956298828125f) * dripShade;
    float3 glintCol = float3(0.800000011920928955078125f, 0.86000001430511474609375f, 0.939999997615814208984375f) * dripShade;
    float3 premulRgb = (waterCol * streakCover) + (glintCol * glintCover);
    float outAlpha = clamp((streakCover + glintCover) + darkRim, 0.0f, 0.37999999523162841796875f);
    return float4(premulRgb, outAlpha);
}

float4 worldRainCurtains(float2 pixel, float2 q, float scale, float time, float rain, float4 surfPos, float3 localLight, float flash)
{
    bool _2497 = rain <= 0.004999999888241291046142578125f;
    bool _2504;
    if (!_2497)
    {
        _2504 = surfPos.w >= 0.75f;
    }
    else
    {
        _2504 = _2497;
    }
    bool _2511;
    if (!_2504)
    {
        _2511 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _2511 = _2504;
    }
    if (_2511)
    {
        return 0.0f.xxxx;
    }
    float2 param = surfPos.xy;
    float param_1 = surfPos.z;
    bool param_2 = surfPos.w > 0.25f;
    float2 param_3 = ambient_frame.xy;
    float3 surf = lotPoint(param, param_1, param_2, param_3);
    float surfD = surf.x + surf.y;
    float u = (q.x - ambient_frame.x) / 32.0f;
    float localY = q.y - ambient_frame.y;
    float windSlope = clamp((ambient_tone.y * 0.4199999868869781494140625f) + 0.07999999821186065673828125f, -0.3499999940395355224609375f, 0.3499999940395355224609375f);
    float baseSlice = floor(surfD / 1.64999997615814208984375f) + 1.0f;
    float streakAcc = 0.0f;
    float glintAcc = 0.0f;
    for (int slice = 0; slice < 8; slice++)
    {
        float sliceId = baseSlice + float(slice);
        float Dk = sliceId * 1.64999997615814208984375f;
        float dDepth = Dk - surfD;
        float sliceFade = smoothstep(0.0f, 0.180000007152557373046875f, dDepth) * (1.0f - smoothstep(9.8999996185302734375f, 13.034999847412109375f, dDepth));
        if (sliceFade <= 0.004999999888241291046142578125f)
        {
            continue;
        }
        float h = ((16.0f * Dk) - localY) / 40.0f;
        float2 param_4 = float2(sliceId, 13.69999980926513671875f);
        float colCoord = ((u + (windSlope * h)) * 2.599999904632568359375f) + (hash12(param_4) * 7.309999942779541015625f);
        float colId = floor(colCoord);
        float2 param_5 = float2(colId, (sliceId * 19.299999237060546875f) + 3.099999904632568359375f);
        float r = hash12(param_5);
        float2 param_6 = float2(colId, (sliceId * 41.700000762939453125f) + 9.19999980926513671875f);
        float center = 0.180000007152557373046875f + (0.63999998569488525390625f * hash12(param_6));
        float dxPx = abs(frac(colCoord) - center) * 12.30769252777099609375f;
        if (dxPx > ((1.7999999523162841796875f / max(scale, 0.449999988079071044921875f)) + 0.550000011920928955078125f))
        {
            continue;
        }
        float speed = (13.5f + (5.5f * r)) + (3.5f * rain);
        float period = lerp(4.400000095367431640625f, 2.7000000476837158203125f, rain) * (0.819999992847442626953125f + (0.36000001430511474609375f * r));
        float v = ((h + (time * speed)) / period) + (r * 11.729999542236328125f);
        float dropId = floor(v);
        float along = frac(v);
        float activeProb = lerp(0.319999992847442626953125f, 0.64999997615814208984375f, rain);
        float2 param_7 = float2(colId + (sliceId * 37.0f), (dropId * 1.7000000476837158203125f) + 5.30000019073486328125f);
        if (hash12(param_7) > activeProb)
        {
            continue;
        }
        float streakFrac = (0.36000001430511474609375f + (0.2599999904632568359375f * r)) / period;
        if (along > streakFrac)
        {
            continue;
        }
        float tAlong = along / streakFrac;
        float halfW = lerp(0.4600000083446502685546875f, 0.1599999964237213134765625f, tAlong) / max(scale, 0.5f);
        float aa = 0.439999997615814208984375f / max(scale, 0.5f);
        float acrossMask = 1.0f - smoothstep(max(0.0f, halfW - aa), halfW + aa, dxPx);
        if (acrossMask <= 0.004999999888241291046142578125f)
        {
            continue;
        }
        float3 dropPos = float3(0.5f * (Dk + u), 0.5f * (Dk - u), h);
        float3 param_8 = dropPos;
        float dropExp = architecturalExposure(param_8);
        if (dropExp <= 0.0500000007450580596923828125f)
        {
            continue;
        }
        float tailProfile = smoothstep(0.0f, 0.0900000035762786865234375f, tAlong) * pow(1.0f - smoothstep(0.0900000035762786865234375f, 1.0f, tAlong), 1.64999997615814208984375f);
        float headGlint = exp(-pow((tAlong - 0.12999999523162841796875f) / 0.14000000059604644775390625f, 2.0f)) * 0.519999980926513671875f;
        float depthWeight = lerp(1.0f, 0.62000000476837158203125f, clamp(dDepth / 12.375f, 0.0f, 1.0f));
        float w = ((((acrossMask * (tailProfile + headGlint)) * sliceFade) * dropExp) * depthWeight) * (0.75f + (0.3499999940395355224609375f * r));
        streakAcc += w;
        glintAcc += (w * headGlint);
    }
    if (streakAcc <= 0.00200000009499490261077880859375f)
    {
        return 0.0f.xxxx;
    }
    float _2845;
    if (ambient_season.x > 1.5f)
    {
        _2845 = smoothstep(0.0199999995529651641845703125f, 0.3499999940395355224609375f, ambient_season.y);
    }
    else
    {
        _2845 = 0.0f;
    }
    float snowBg = _2845;
    float daySnow = snowBg * (1.0f - ambient_weather.w);
    float3 baseTint = lerp(float3(0.7200000286102294921875f, 0.7799999713897705078125f, 0.86000001430511474609375f), float3(0.37999999523162841796875f, 0.439999997615814208984375f, 0.560000002384185791015625f), ambient_weather.w.xxx);
    baseTint = lerp(baseTint, float3(0.1599999964237213134765625f, 0.23999999463558197021484375f, 0.37999999523162841796875f), daySnow.xxx);
    float3 litTint = (baseTint * lerp(0.680000007152557373046875f.xxx, clamp(localLight, 0.4600000083446502685546875f.xxx, 1.7999999523162841796875f.xxx), 0.699999988079071044921875f.xxx)) + (float3(0.60000002384185791015625f, 0.660000026226043701171875f, 0.7599999904632568359375f) * flash);
    float cover = clamp((streakAcc * lerp(0.180000007152557373046875f, 0.2800000011920928955078125f, rain)) * lerp(1.0f, 2.400000095367431640625f, daySnow), 0.0f, lerp(0.3400000035762786865234375f, 0.579999983310699462890625f, daySnow));
    float glintScale = lerp(0.1599999964237213134765625f, 0.0f, daySnow);
    float3 rgb = (litTint * cover) + ((litTint * 1.2999999523162841796875f) * clamp(glintAcc * glintScale, 0.0f, 0.14000000059604644775390625f));
    return float4(rgb, cover);
}

float4 surfaceRainSplashes(float2 pixel, float scale, float time, float rain, float4 surfPos, float3 localLight, float flash)
{
    float zoomFade = smoothstep(0.2199999988079071044921875f, 0.4799999892711639404296875f, scale);
    bool _2933 = (zoomFade <= 0.00999999977648258209228515625f) || (rain <= 0.039999999105930328369140625f);
    bool _2940;
    if (!_2933)
    {
        _2940 = surfPos.w >= 0.75f;
    }
    else
    {
        _2940 = _2933;
    }
    bool _2947;
    if (!_2940)
    {
        _2947 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _2947 = _2940;
    }
    if (_2947)
    {
        return 0.0f.xxxx;
    }
    bool isGround = surfPos.w > 0.25f;
    float2 param = surfPos.xy;
    float param_1 = surfPos.z;
    bool param_2 = isGround;
    float2 param_3 = ambient_frame.xy;
    float3 surf = lotPoint(param, param_1, param_2, param_3);
    if (!isGround)
    {
        float2 param_4 = surf.xy;
        float param_5 = surf.z;
        if ((surf.z - terrainBaseAt(param_4, param_5)) <= 3.0f)
        {
            return 0.0f.xxxx;
        }
        float3 param_6 = surf + float3(0.0f, 0.0f, 0.449999988079071044921875f);
        if (architecturalExposure(param_6) <= 0.5f)
        {
            return 0.0f.xxxx;
        }
    }
    float splashAcc = 0.0f;
    bool verifiedRoof = false;
    float param_13;
    for (int layer = 0; layer < 2; layer++)
    {
        float gridScale = (layer == 0) ? 2.400000095367431640625f : 3.7999999523162841796875f;
        float seedOffset = float(layer) * 53.700000762939453125f;
        float2 g = (surf.xy * gridScale) + (float2(0.37000000476837158203125f, 0.709999978542327880859375f) * float(layer));
        float2 cid = floor(g);
        float2 param_7 = (cid + seedOffset.xx) + 3.099999904632568359375f.xx;
        float hProb = hash12(param_7);
        if (hProb > (rain * ((layer == 0) ? 0.64999997615814208984375f : 0.449999988079071044921875f)))
        {
            continue;
        }
        float2 param_8 = (cid + seedOffset.xx) + 19.299999237060546875f.xx;
        float hTime = hash12(param_8);
        float age = frac((time * ((2.2999999523162841796875f + (1.39999997615814208984375f * rain)) + (0.5f * float(layer)))) + hTime);
        if (age >= 0.2599999904632568359375f)
        {
            continue;
        }
        float t = age / 0.2599999904632568359375f;
        float2 param_9 = (cid + seedOffset.xx) + 7.900000095367431640625f.xx;
        float2 param_10 = (cid + seedOffset.xx) + 31.3999996185302734375f.xx;
        float2 dropCenter = (cid + 0.2199999988079071044921875f.xx) + (float2(hash12(param_9), hash12(param_10)) * 0.560000002384185791015625f);
        float2 delta = g - dropCenter;
        float rDist = length(delta);
        float ringR = lerp(0.02999999932944774627685546875f, 0.1599999964237213134765625f, t);
        float ringW = ((0.0439999997615814208984375f * gridScale) / 2.400000095367431640625f) / max(scale, 0.5f);
        float ring = ((1.0f - smoothstep(0.0f, ringW, abs(rDist - ringR))) * pow(1.0f - t, 1.5f)) * 0.7200000286102294921875f;
        float sx = (delta.x - delta.y) * 0.7071068286895751953125f;
        float sy = (-(delta.x + delta.y)) * 0.7071068286895751953125f;
        float hop = sin(t * 3.1415927410125732421875f) * 0.1599999964237213134765625f;
        float spread = 0.07999999821186065673828125f * t;
        float dotR = ((0.048000000417232513427734375f * gridScale) / 2.400000095367431640625f) / max(scale, 0.5f);
        float d1 = length(float2((sx - spread) * 2.0f, sy - hop));
        float d2 = length(float2((sx + spread) * 2.0f, sy - hop));
        float d0 = length(float2(sx * 2.0f, sy - (hop * 0.449999988079071044921875f)));
        float crown = (1.0f - smoothstep(dotR * 0.3499999940395355224609375f, dotR, min(d0, min(d1, d2)))) * (1.0f - t);
        float s = ring + crown;
        if (s > 0.004999999888241291046142578125f)
        {
            if ((!isGround) && (!verifiedRoof))
            {
                float roofKey = 0.0f;
                float2 param_11 = pixel;
                float param_12 = scale;
                bool _3233 = isExposedRoofAt(param_11, param_12, param_13);
                roofKey = param_13;
                if (!_3233)
                {
                    return 0.0f.xxxx;
                }
                verifiedRoof = true;
            }
            splashAcc += (s * ((layer == 0) ? 1.0f : 0.75f));
        }
    }
    if (splashAcc <= 0.00200000009499490261077880859375f)
    {
        return 0.0f.xxxx;
    }
    float _3257;
    if (ambient_season.x > 1.5f)
    {
        _3257 = smoothstep(0.0199999995529651641845703125f, 0.3499999940395355224609375f, ambient_season.y);
    }
    else
    {
        _3257 = 0.0f;
    }
    float snowBg = _3257;
    float daySnow = snowBg * (1.0f - ambient_weather.w);
    float3 splashBase = lerp(float3(0.7799999713897705078125f, 0.839999973773956298828125f, 0.920000016689300537109375f), float3(0.439999997615814208984375f, 0.5f, 0.62000000476837158203125f), ambient_weather.w.xxx);
    splashBase = lerp(splashBase, float3(0.180000007152557373046875f, 0.2599999904632568359375f, 0.4000000059604644775390625f), daySnow.xxx);
    float3 splashTint = (splashBase * lerp(0.64999997615814208984375f.xxx, clamp(localLight, 0.439999997615814208984375f.xxx, 1.7000000476837158203125f.xxx), 0.680000007152557373046875f.xxx)) + (float3(0.60000002384185791015625f, 0.660000026226043701171875f, 0.7599999904632568359375f) * flash);
    float alpha = clamp(((splashAcc * 0.2800000011920928955078125f) * zoomFade) * lerp(1.0f, 2.099999904632568359375f, daySnow), 0.0f, lerp(0.300000011920928955078125f, 0.519999980926513671875f, daySnow));
    return float4(splashTint * alpha, alpha);
}

float4 wetGroundRipples(float scale, float time, float rain, float water, float4 surfPos, float3 localLight, float flash)
{
    float zoomFade = smoothstep(0.20000000298023223876953125f, 0.449999988079071044921875f, scale);
    bool _3326 = (zoomFade <= 0.00999999977648258209228515625f) || (rain <= 0.0199999995529651641845703125f);
    bool _3333;
    if (!_3326)
    {
        _3333 = surfPos.w <= 0.25f;
    }
    else
    {
        _3333 = _3326;
    }
    bool _3340;
    if (!_3333)
    {
        _3340 = surfPos.w >= 0.75f;
    }
    else
    {
        _3340 = _3333;
    }
    bool _3347;
    if (!_3340)
    {
        _3347 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _3347 = _3340;
    }
    bool _3354;
    if (!_3347)
    {
        _3354 = ambient_season.x > 1.5f;
    }
    else
    {
        _3354 = _3347;
    }
    if (_3354)
    {
        return 0.0f.xxxx;
    }
    float _3362;
    if (ambient_params.y < 0.00999999977648258209228515625f)
    {
        _3362 = clamp(ambient_weather.y, 0.0f, 1.0f);
    }
    else
    {
        _3362 = water;
    }
    float wetMask = _3362;
    if (wetMask <= 0.0199999995529651641845703125f)
    {
        return 0.0f.xxxx;
    }
    float2 param = surfPos.xy;
    float param_1 = surfPos.z;
    bool param_2 = true;
    float2 param_3 = ambient_frame.xy;
    float3 surf = lotPoint(param, param_1, param_2, param_3);
    float wetStrength = smoothstep(0.0199999995529651641845703125f, 0.449999988079071044921875f, wetMask);
    float rippleAcc = 0.0f;
    float2x2 _3406;
    float _3565;
    for (int layer = 0; layer < 2; layer++)
    {
        if (layer == 0)
        {
            _3406 = float2x2(float2(0.866025388240814208984375f, 0.5f), float2(-0.5f, 0.866025388240814208984375f));
        }
        else
        {
            _3406 = float2x2(float2(0.5f, -0.866025388240814208984375f), float2(0.866025388240814208984375f, 0.5f));
        }
        float2x2 rot = _3406;
        float gridScale = (layer == 0) ? 2.099999904632568359375f : 3.400000095367431640625f;
        float seed = float(layer) * 41.90000152587890625f;
        float2 g = (mul(surf.xy, rot) * gridScale) + (float2(17.299999237060546875f, 9.1000003814697265625f) * float(layer));
        float2 cid = floor(g);
        float prob = clamp((0.2800000011920928955078125f + (0.550000011920928955078125f * rain)) * smoothstep(0.0199999995529651641845703125f, 0.3499999940395355224609375f, wetMask), 0.0f, 0.85000002384185791015625f);
        float2 param_4 = (cid + seed.xx) + 3.099999904632568359375f.xx;
        if (hash12(param_4) > prob)
        {
            continue;
        }
        float rate = (0.85000002384185791015625f + (0.550000011920928955078125f * rain)) + (0.25f * float(layer));
        float2 param_5 = (cid + seed.xx) + 19.299999237060546875f.xx;
        float age = frac((time * rate) + hash12(param_5));
        if (age >= 0.7799999713897705078125f)
        {
            continue;
        }
        float t = age / 0.7799999713897705078125f;
        float2 param_6 = (cid + seed.xx) + 7.900000095367431640625f.xx;
        float2 param_7 = (cid + seed.xx) + 31.3999996185302734375f.xx;
        float2 drop = (cid + 0.23999999463558197021484375f.xx) + (float2(hash12(param_6), hash12(param_7)) * 0.519999980926513671875f);
        float dist = length(g - drop);
        float ringW = ((0.0320000015199184417724609375f * gridScale) / 2.099999904632568359375f) / max(scale, 0.550000011920928955078125f);
        float r1 = lerp(0.0199999995529651641845703125f, 0.3400000035762786865234375f, pow(t, 0.7799999713897705078125f));
        float w1 = ((1.0f - smoothstep(0.0f, ringW, abs(dist - r1))) * smoothstep(0.0f, 0.07999999821186065673828125f, t)) * pow(1.0f - t, 1.35000002384185791015625f);
        float t2 = clamp((t - 0.1599999964237213134765625f) / 0.839999973773956298828125f, 0.0f, 1.0f);
        float r2 = lerp(0.0199999995529651641845703125f, 0.23000000417232513427734375f, pow(t2, 0.800000011920928955078125f));
        if (t > 0.1599999964237213134765625f)
        {
            _3565 = (((1.0f - smoothstep(0.0f, ringW * 0.85000002384185791015625f, abs(dist - r2))) * smoothstep(0.0f, 0.100000001490116119384765625f, t2)) * pow(1.0f - t2, 1.4500000476837158203125f)) * 0.550000011920928955078125f;
        }
        else
        {
            _3565 = 0.0f;
        }
        float w2 = _3565;
        rippleAcc += ((w1 + w2) * ((layer == 0) ? 1.0f : 0.7799999713897705078125f));
    }
    if (rippleAcc <= 0.00200000009499490261077880859375f)
    {
        return 0.0f.xxxx;
    }
    float3 rippleTint = (lerp(float3(0.7599999904632568359375f, 0.839999973773956298828125f, 0.939999997615814208984375f), float3(0.4600000083446502685546875f, 0.540000021457672119140625f, 0.680000007152557373046875f), ambient_weather.w.xxx) * lerp(0.7200000286102294921875f.xxx, clamp(localLight, 0.4799999892711639404296875f.xxx, 1.75f.xxx), 0.64999997615814208984375f.xxx)) + (float3(0.550000011920928955078125f, 0.62000000476837158203125f, 0.75f) * flash);
    float alpha = clamp(((rippleAcc * (0.2800000011920928955078125f + (0.180000007152557373046875f * wetStrength))) * wetStrength) * zoomFade, 0.0f, 0.4199999868869781494140625f);
    return float4(rippleTint * alpha, alpha);
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _627 = size.x <= 0.0f;
    bool _634;
    if (!_627)
    {
        _634 = size.y <= 0.0f;
    }
    else
    {
        _634 = _627;
    }
    if (_634)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _647;
    if (orientation == 1)
    {
        _647 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _661;
        if (orientation == 2)
        {
            _661 = size - _point;
        }
        else
        {
            float2 _670;
            if (orientation == 3)
            {
                _670 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _670 = _point;
            }
            _661 = _670;
        }
        _647 = _661;
    }
    float2 source = _647;
    uint _689_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _689_dummy_parameter));
    bool _696 = mapSize.y >= (mapSize.x * 2);
    bool _702;
    if (_696)
    {
        _702 = mapSize.x > 1;
    }
    else
    {
        _702 = _696;
    }
    int2 _703;
    if (_702)
    {
        _703 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _703 = mapSize;
    }
    int2 baseSize = _703;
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

float2 lotFromCamera(float2 camera)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _3653;
    if (orientation == 1)
    {
        _3653 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _3667;
        if (orientation == 2)
        {
            _3667 = size - camera;
        }
        else
        {
            float2 _3676;
            if (orientation == 3)
            {
                _3676 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _3676 = camera;
            }
            _3667 = _3676;
        }
        _3653 = _3667;
    }
    return _3653;
}

float2 cameraFromLot(float2 lot)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _3705;
    if (orientation == 1)
    {
        _3705 = float2(size.y - lot.y, lot.x);
    }
    else
    {
        float2 _3719;
        if (orientation == 2)
        {
            _3719 = size - lot;
        }
        else
        {
            float2 _3728;
            if (orientation == 3)
            {
                _3728 = float2(lot.y, size.x - lot.x);
            }
            else
            {
                _3728 = lot;
            }
            _3719 = _3728;
        }
        _3705 = _3719;
    }
    return _3705;
}

float2 sceneOf(float3 q)
{
    return float2(32.0f * (q.x - q.y), (16.0f * (q.x + q.y)) - (40.0f * q.z)) + ambient_frame.xy;
}

float3 fallenLeafColorSrgb(float hueSeed, float speciesHue)
{
    float s = clamp(hueSeed, 0.0f, 1.0f);
    float h = clamp(speciesHue, 0.0f, 1.0f);
    float3 _3755;
    if (s < 0.3400000035762786865234375f)
    {
        _3755 = lerp(float3(0.944999992847442626953125f, 0.86699998378753662109375f, 0.25499999523162841796875f), float3(0.8980000019073486328125f, 0.709999978542327880859375f, 0.17299999296665191650390625f), (s / 0.3400000035762786865234375f).xxx);
    }
    else
    {
        float3 _3772;
        if (s < 0.7200000286102294921875f)
        {
            _3772 = lerp(float3(0.8980000019073486328125f, 0.709999978542327880859375f, 0.17299999296665191650390625f), float3(0.834999978542327880859375f, 0.564999997615814208984375f, 0.16500000655651092529296875f), ((s - 0.3400000035762786865234375f) / 0.37999999523162841796875f).xxx);
        }
        else
        {
            _3772 = lerp(float3(0.834999978542327880859375f, 0.564999997615814208984375f, 0.16500000655651092529296875f), float3(0.68599998950958251953125f, 0.4550000131130218505859375f, 0.1410000026226043701171875f), ((s - 0.7200000286102294921875f) / 0.2800000011920928955078125f).xxx);
        }
        _3755 = _3772;
    }
    float3 goldLeaf = _3755;
    float3 _3799;
    if (s < 0.2800000011920928955078125f)
    {
        _3799 = lerp(float3(0.953000009059906005859375f, 0.834999978542327880859375f, 0.23499999940395355224609375f), float3(0.944999992847442626953125f, 0.587999999523162841796875f, 0.14499999582767486572265625f), (s / 0.2800000011920928955078125f).xxx);
    }
    else
    {
        float3 _3815;
        if (s < 0.63999998569488525390625f)
        {
            _3815 = lerp(float3(0.944999992847442626953125f, 0.587999999523162841796875f, 0.14499999582767486572265625f), float3(0.893999993801116943359375f, 0.3449999988079071044921875f, 0.097999997437000274658203125f), ((s - 0.2800000011920928955078125f) / 0.36000001430511474609375f).xxx);
        }
        else
        {
            _3815 = lerp(float3(0.893999993801116943359375f, 0.3449999988079071044921875f, 0.097999997437000274658203125f), float3(0.681999981403350830078125f, 0.23499999940395355224609375f, 0.08200000226497650146484375f), ((s - 0.63999998569488525390625f) / 0.36000001430511474609375f).xxx);
        }
        _3799 = _3815;
    }
    float3 spellboundLeaf = _3799;
    float3 _3841;
    if (s < 0.319999992847442626953125f)
    {
        _3841 = lerp(float3(0.94900000095367431640625f, 0.6549999713897705078125f, 0.18400000035762786865234375f), float3(0.88999998569488525390625f, 0.3490000069141387939453125f, 0.105999998748302459716796875f), (s / 0.319999992847442626953125f).xxx);
    }
    else
    {
        float3 _3859;
        if (s < 0.699999988079071044921875f)
        {
            _3859 = lerp(float3(0.88999998569488525390625f, 0.3490000069141387939453125f, 0.105999998748302459716796875f), float3(0.757000029087066650390625f, 0.208000004291534423828125f, 0.078000001609325408935546875f), ((s - 0.319999992847442626953125f) / 0.37999999523162841796875f).xxx);
        }
        else
        {
            _3859 = lerp(float3(0.757000029087066650390625f, 0.208000004291534423828125f, 0.078000001609325408935546875f), float3(0.545000016689300537109375f, 0.14900000393390655517578125f, 0.0670000016689300537109375f), ((s - 0.699999988079071044921875f) / 0.300000011920928955078125f).xxx);
        }
        _3841 = _3859;
    }
    float3 scarletLeaf = _3841;
    float3 _3886;
    if (s < 0.3400000035762786865234375f)
    {
        _3886 = lerp(float3(0.819999992847442626953125f, 0.4510000050067901611328125f, 0.45899999141693115234375f), float3(0.681999981403350830078125f, 0.31400001049041748046875f, 0.324999988079071044921875f), (s / 0.3400000035762786865234375f).xxx);
    }
    else
    {
        float3 _3902;
        if (s < 0.699999988079071044921875f)
        {
            _3902 = lerp(float3(0.681999981403350830078125f, 0.31400001049041748046875f, 0.324999988079071044921875f), float3(0.5490000247955322265625f, 0.2199999988079071044921875f, 0.231000006198883056640625f), ((s - 0.3400000035762786865234375f) / 0.36000001430511474609375f).xxx);
        }
        else
        {
            _3902 = lerp(float3(0.5490000247955322265625f, 0.2199999988079071044921875f, 0.231000006198883056640625f), float3(0.3959999978542327880859375f, 0.14499999582767486572265625f, 0.157000005245208740234375f), ((s - 0.699999988079071044921875f) / 0.300000011920928955078125f).xxx);
        }
        _3886 = _3902;
    }
    float3 burgundyLeaf = _3886;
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

float4 treeFallingLeaves(float2 q, float scale, float time, float4 surfPos, float3 localLight)
{
    bool _3964 = ambient_season.x <= 0.5f;
    bool _3971;
    if (!_3964)
    {
        _3971 = ambient_season.x >= 1.5f;
    }
    else
    {
        _3971 = _3964;
    }
    bool _3978;
    if (!_3971)
    {
        _3978 = ambient_season.y <= 0.25f;
    }
    else
    {
        _3978 = _3971;
    }
    if (_3978)
    {
        return 0.0f.xxxx;
    }
    uint _3986_dummy_parameter;
    int2 trailSize = int2(spvTextureSize(trailMap, uint(0), _3986_dummy_parameter));
    uint _3991_dummy_parameter;
    int2 outSize = int2(spvTextureSize(outFloraMap, uint(0), _3991_dummy_parameter));
    bool _3995 = trailSize.x > 4;
    bool _4005;
    if (_3995)
    {
        _4005 = abs(trailMap.Load(int3(int2(0, 0), 0)).w - 0.5f) < 0.180000007152557373046875f;
    }
    else
    {
        _4005 = _3995;
    }
    bool hasInTrail = _4005;
    bool _4010 = ambient_prevView.w > 0.5f;
    bool _4016;
    if (_4010)
    {
        _4016 = ambient_prevView.x > 0.0f;
    }
    else
    {
        _4016 = _4010;
    }
    bool _4022;
    if (_4016)
    {
        _4022 = outSize.x > 4;
    }
    else
    {
        _4022 = _4016;
    }
    bool hasOutFlora = _4022;
    if ((!hasInTrail) && (!hasOutFlora))
    {
        return 0.0f.xxxx;
    }
    float3 _4035;
    if (surfPos.w < 0.75f)
    {
        float2 param = surfPos.xy;
        float param_1 = surfPos.z;
        bool param_2 = surfPos.w > 0.25f;
        float2 param_3 = ambient_frame.xy;
        _4035 = lotPoint(param, param_1, param_2, param_3);
    }
    else
    {
        _4035 = 0.0f.xxx;
    }
    float3 surf = _4035;
    float4 param_4 = surfPos;
    float surfKey = atmosMeshKey(param_4);
    float _4064;
    if (surfPos.w > 0.25f)
    {
        _4064 = surf.z;
    }
    else
    {
        float2 param_5 = surf.xy;
        float param_6 = ambient_contact.w;
        _4064 = terrainBaseClamped(param_5, param_6);
    }
    float surfGroundFallback = _4064;
    float _4082;
    if (surfPos.w < 0.75f)
    {
        float2 param_7 = surf.xy;
        float param_8 = surfGroundFallback;
        _4082 = terrainBaseAt(param_7, param_8);
    }
    else
    {
        _4082 = ambient_contact.w;
    }
    float refBaseZ = _4082;
    float u = (q.x - ambient_frame.x) / 32.0f;
    float localY = q.y - ambient_frame.y;
    float midH = refBaseZ + 1.5f;
    float midD = (localY + (40.0f * midH)) / 16.0f;
    float2 midCam = float2(0.5f * (midD + u), 0.5f * (midD - u));
    float2 param_9 = midCam;
    float2 midLot = lotFromCamera(param_9);
    float2 lotSize = ambient_drift.zw;
    float2 baseCell = floor(midLot / 3.0f.xx);
    float spawnProb = clamp((ambient_season.y - 0.25f) * 0.800000011920928955078125f, 0.0f, 0.550000011920928955078125f);
    float dayDim = lerp(1.0f, 0.2800000011920928955078125f, ambient_weather.w);
    float4 acc = 0.0f.xxxx;
    float _4636;
    float _4670;
    float3 _4706;
    for (int oy = -1; oy <= 1; oy++)
    {
        for (int ox = -1; ox <= 1; ox++)
        {
            float2 cell = baseCell + float2(float(ox), float(oy));
            float2 param_10 = cell + float2(17.299999237060546875f, 41.90000152587890625f);
            float period = 16.0f + (10.0f * hash12(param_10));
            float2 param_11 = cell + float2(53.09999847412109375f, 7.69999980926513671875f);
            float phase = hash12(param_11);
            float cycleT = (time / period) + phase;
            float cycleId = floor(cycleT);
            float cycleFrac = frac(cycleT);
            float2 param_12 = (cell * 1.37000000476837158203125f) + float2(cycleId * 13.1000003814697265625f, 29.700000762939453125f);
            float rSpawn = hash12(param_12);
            if (rSpawn > spawnProb)
            {
                continue;
            }
            float2 param_13 = cell + float2(cycleId * 7.30000019073486328125f, 61.09999847412109375f);
            float fallDur = 3.7999999523162841796875f + (1.60000002384185791015625f * hash12(param_13));
            float activeFrac = fallDur / period;
            if (cycleFrac >= activeFrac)
            {
                continue;
            }
            float p = cycleFrac / activeFrac;
            float2 param_14 = cell + float2(cycleId * 19.700000762939453125f, 3.099999904632568359375f);
            float2 param_15 = cell + float2(11.30000019073486328125f, cycleId * 23.8999996185302734375f);
            float2 spawnLot = (cell + float2(hash12(param_14), hash12(param_15))) * 3.0f;
            bool _4275 = spawnLot.x >= (-0.5f);
            bool _4281;
            if (_4275)
            {
                _4281 = spawnLot.y >= (-0.5f);
            }
            else
            {
                _4281 = _4275;
            }
            bool _4290;
            if (_4281)
            {
                _4290 = spawnLot.x <= (lotSize.x + 0.5f);
            }
            else
            {
                _4290 = _4281;
            }
            bool _4299;
            if (_4290)
            {
                _4299 = spawnLot.y <= (lotSize.y + 0.5f);
            }
            else
            {
                _4299 = _4290;
            }
            bool inLot = _4299;
            float4 flora = 0.0f.xxxx;
            if (inLot && hasInTrail)
            {
                float2 texel = ((spawnLot + 1.0f.xx) * 32.0f) - 0.5f.xx;
                int2 tc = int2(floor(texel + 0.5f.xx));
                bool _4321 = any(bool2(tc.x < int2(0, 0).x, tc.y < int2(0, 0).y));
                bool _4329;
                if (!_4321)
                {
                    _4329 = any(bool2(tc.x >= trailSize.x, tc.y >= trailSize.y));
                }
                else
                {
                    _4329 = _4321;
                }
                if (_4329)
                {
                    continue;
                }
                flora = trailMap.Load(int3(tc, 0));
            }
            else
            {
                if (hasOutFlora)
                {
                    float2 texel_1 = ((spawnLot + ambient_prevView.yz) * ambient_prevView.x) - 0.5f.xx;
                    int2 tc_1 = int2(floor(texel_1 + 0.5f.xx));
                    bool _4360 = any(bool2(tc_1.x < int2(0, 0).x, tc_1.y < int2(0, 0).y));
                    bool _4368;
                    if (!_4360)
                    {
                        _4368 = any(bool2(tc_1.x >= outSize.x, tc_1.y >= outSize.y));
                    }
                    else
                    {
                        _4368 = _4360;
                    }
                    if (_4368)
                    {
                        continue;
                    }
                    flora = outFloraMap.Load(int3(tc_1, 0));
                }
                else
                {
                    continue;
                }
            }
            bool _4380 = flora.y < 0.3499999940395355224609375f;
            bool _4387;
            if (!_4380)
            {
                _4387 = flora.x > 0.3499999940395355224609375f;
            }
            else
            {
                _4387 = _4380;
            }
            if (_4387)
            {
                continue;
            }
            float2 param_16 = spawnLot;
            float2 spawnCam = cameraFromLot(param_16);
            float2 param_17 = spawnCam;
            float param_18 = refBaseZ;
            float leafBaseZ = terrainBaseAt(param_17, param_18);
            float2 param_19 = cell + float2(cycleId * 31.299999237060546875f, 47.09999847412109375f);
            float rH = hash12(param_19);
            float hStart = (leafBaseZ + 1.85000002384185791015625f) + (0.949999988079071044921875f * rH);
            float hEnd = leafBaseZ + 0.039999999105930328369140625f;
            float flutterFreq = 1.35000002384185791015625f + (0.75f * rH);
            float flutterPhase = (rSpawn * 6.28318023681640625f) * 7.0f;
            float swayArg = ((p * 6.28318023681640625f) * flutterFreq) + flutterPhase;
            float pVert = clamp(p + (0.02199999988079071044921875f * sin(swayArg * 2.0f)), 0.0f, 1.0f);
            float lh = lerp(hStart, hEnd, pVert);
            float windMag = 0.2800000011920928955078125f + (0.2599999904632568359375f * abs(ambient_tone.y));
            float2 driftDir = normalize(float2(0.75f, -0.449999988079071044921875f) + (float2(rH - 0.5f, frac(rSpawn * 17.299999237060546875f) - 0.5f) * 0.3499999940395355224609375f));
            float2 perpDir = float2(-driftDir.y, driftDir.x);
            float sway = (sin(swayArg) * 0.1599999964237213134765625f) * sin(p * 3.141590118408203125f);
            float2 leafLot = (spawnLot + (driftDir * (windMag * p))) + (perpDir * sway);
            float2 param_20 = leafLot;
            float2 leafCam = cameraFromLot(param_20);
            float3 param_21 = float3(leafCam, lh);
            float2 leafScene = sceneOf(param_21);
            float2 d = q - leafScene;
            if (dot(d, d) > 12.0f)
            {
                continue;
            }
            float3 param_22 = float3(leafCam, lh);
            if (architecturalExposure(param_22) <= 0.5f)
            {
                continue;
            }
            float leafKey = (leafCam.x + leafCam.y) + (0.800000011920928955078125f * lh);
            if (leafKey < (surfKey - 0.4000000059604644775390625f))
            {
                continue;
            }
            float ang = (0.64999997615814208984375f * cos(swayArg)) + ((rH - 0.5f) * 1.39999997615814208984375f);
            float ca = cos(ang);
            float sa = sin(ang);
            float2 rd = float2((d.x * ca) - (d.y * sa), (d.x * sa) + (d.y * ca));
            float tumble = 0.4199999868869781494140625f + (0.579999983310699462890625f * abs(sin((swayArg * 0.85000002384185791015625f) + 1.10000002384185791015625f)));
            float halfLen = 1.85000002384185791015625f;
            float halfWid = 0.920000016689300537109375f * tumble;
            float lu = rd.x / halfLen;
            float bend = (((lu * lu) - 0.3499999940395355224609375f) * 0.2800000011920928955078125f) * halfWid;
            float lv = (rd.y - bend) / max(halfWid, 0.2800000011920928955078125f);
            float profile = sqrt(max(0.0f, 1.0f - (lu * lu))) * (1.0f - (0.25f * lu));
            float edgeSoft = 0.3400000035762786865234375f / max(scale, 0.5f);
            if (abs(lu) < 1.0f)
            {
                _4636 = 1.0f - smoothstep(-edgeSoft, edgeSoft, abs(lv) - profile);
            }
            else
            {
                _4636 = 0.0f;
            }
            float mask = _4636;
            float lifeFade = smoothstep(0.0f, 0.119999997317790985107421875f, p) * (1.0f - smoothstep(0.86000001430511474609375f, 1.0f, p));
            float alpha = (mask * 0.7799999713897705078125f) * lifeFade;
            if (alpha > 0.00999999977648258209228515625f)
            {
                if (flora.z > 0.039999999105930328369140625f)
                {
                    _4670 = flora.z;
                }
                else
                {
                    _4670 = 0.4199999868869781494140625f;
                }
                float speciesHue = _4670;
                float hueSeed = frac((rSpawn * 19.3700008392333984375f) + (rH * 7.13000011444091796875f));
                float param_23 = hueSeed;
                float param_24 = speciesHue;
                float3 leafCol = fallenLeafColorSrgb(param_23, param_24);
                float leafShade = lerp(0.7799999713897705078125f, 1.12000000476837158203125f, clamp((0.5f - (0.3499999940395355224609375f * lv)) + (0.25f * lu), 0.0f, 1.0f));
                if (ambient_params.y < 0.00999999977648258209228515625f)
                {
                    _4706 = dayDim.xxx;
                }
                else
                {
                    _4706 = lerp((0.3499999940395355224609375f * dayDim).xxx, clamp(localLight, 0.2199999988079071044921875f.xxx, 1.60000002384185791015625f.xxx), 0.85000002384185791015625f.xxx);
                }
                float3 leafLight = _4706;
                acc += float4(((leafCol * leafShade) * leafLight) * alpha, alpha);
            }
        }
    }
    return acc;
}

void frag_main()
{
    float2 pixel = floor(gl_FragCoord.xy) + 0.5f.xx;
    bool _4755 = pixel.x >= ambient_extent.x;
    bool _4764;
    if (!_4755)
    {
        _4764 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _4764 = _4755;
    }
    if (_4764)
    {
        color = 0.0f.xxxx;
        return;
    }
    float scale = max(ambient_view.z, 0.25f);
    float cover = 0.0f;
    float rain = ambient_weather.x;
    float time = ambient_weather.z;
    bool _4784 = ambient_seasonExtra.z > 0.5f;
    bool _4798;
    if (!_4784)
    {
        bool _4791 = abs(ambient_seasonExtra.z) < 0.25f;
        bool _4797;
        if (_4791)
        {
            _4797 = ambient_season.x > 1.5f;
        }
        else
        {
            _4797 = _4791;
        }
        _4798 = _4797;
    }
    else
    {
        _4798 = _4784;
    }
    bool snowing = _4798;
    float2 q = (pixel - ambient_view.xy) / scale.xx;
    if ((rain > 0.0f) && snowing)
    {
        float aaPad = 0.5f / scale;
        for (int layer = 0; layer < 3; layer++)
        {
            float cell = 26.0f + (14.0f * float(layer));
            float speed = 40.0f + (25.0f * float(layer));
            float radius = 1.2000000476837158203125f + (0.800000011920928955078125f * float(layer));
            float2 moved = (q - float2(((ambient_tone.y * speed) * 1.5f) * time, speed * time)) + (float(layer) * 113.0f).xx;
            float2 at = floor(moved / cell.xx);
            float2 param = at + (float(layer) * 31.0f).xx;
            float r = hash12(param);
            if (r > (rain * 0.89999997615814208984375f))
            {
                continue;
            }
            float maxR = radius + aaPad;
            float2 param_1 = at + 9.0f.xx;
            float centreY = ((at.y + 0.20000000298023223876953125f) + (0.60000002384185791015625f * hash12(param_1))) * cell;
            if (abs(moved.y - centreY) >= maxR)
            {
                continue;
            }
            float2 param_2 = at + 5.0f.xx;
            float2 centre = float2(((at.x + 0.20000000298023223876953125f) + (0.60000002384185791015625f * hash12(param_2))) * cell, centreY);
            centre.x += (4.0f * sin((time * (1.2000000476837158203125f + r)) + (r * 40.0f)));
            if (abs(moved.x - centre.x) >= maxR)
            {
                continue;
            }
            float d = length(moved - centre);
            cover += ((1.0f - smoothstep(radius * 0.4000000059604644775390625f, maxR, d)) * (0.5f + (0.20000000298023223876953125f * float(layer))));
        }
        bool empty = cover <= 0.0005000000237487256526947021484375f;
        bool _4983;
        if (empty)
        {
            _4983 = ambient_weather.y <= 0.001000000047497451305389404296875f;
        }
        else
        {
            _4983 = empty;
        }
        if (_4983)
        {
            color = 0.0f.xxxx;
            return;
        }
        float _4991;
        if (ambient_extent.w > 0.5f)
        {
            _4991 = ambient_extent.w;
        }
        else
        {
            _4991 = 1.0f;
        }
        float ambScaleSnow = _4991;
        uint _5002_dummy_parameter;
        int2 ambLimSnow = int2(spvTextureSize(ambientMap, uint(0), _5002_dummy_parameter)) - int2(1, 1);
        float4 sampleSnow = ambientMap.Load(int3(clamp(int2(floor(pixel / ambScaleSnow.xx)), int2(0, 0), ambLimSnow), 0));
        float waterSnow = 1.0f - sampleSnow.w;
        if (empty && (waterSnow <= 0.0f))
        {
            color = 0.0f.xxxx;
            return;
        }
        float2 param_3 = pixel;
        float exposedSnow = exposedAt(param_3);
        if (exposedSnow <= 0.00999999977648258209228515625f)
        {
            if (ambient_weather.y <= 0.001000000047497451305389404296875f)
            {
                color = 0.0f.xxxx;
                return;
            }
            float3 skySnow = lerp(float3(0.319999992847442626953125f, 0.4000000059604644775390625f, 0.540000021457672119140625f), float3(0.23999999463558197021484375f, 0.2700000107288360595703125f, 0.319999992847442626953125f), clamp(ambient_clouds.x, 0.0f, 1.0f).xxx) * lerp(1.0f, 0.2199999988079071044921875f, ambient_weather.w);
            color = (float4(skySnow, 1.0f) * 0.0280000008642673492431640625f) * waterSnow;
            return;
        }
        cover = clamp(cover * 0.800000011920928955078125f, 0.0f, 0.75f) * exposedSnow;
        float3 snowLight = sampleSnow.xyz * 2.0f;
        float3 _5078;
        if (ambient_params.y < 0.00999999977648258209228515625f)
        {
            _5078 = clamp(ambient_outdoorTint.xyz, 0.0f.xxx, 1.0f.xxx);
        }
        else
        {
            _5078 = lerp(0.449999988079071044921875f.xxx, clamp(snowLight, 0.2800000011920928955078125f.xxx, 1.64999997615814208984375f.xxx), 0.7799999713897705078125f.xxx);
        }
        float3 snowShade = _5078;
        float3 snowTint = float3(0.949999988079071044921875f, 0.959999978542327880859375f, 1.0f) * snowShade;
        color = float4(snowTint * cover, cover);
        return;
    }
    float _5114;
    if (ambient_extent.w > 0.5f)
    {
        _5114 = ambient_extent.w;
    }
    else
    {
        _5114 = 1.0f;
    }
    float ambScale = _5114;
    uint _5124_dummy_parameter;
    int2 ambLimit = int2(spvTextureSize(ambientMap, uint(0), _5124_dummy_parameter)) - int2(1, 1);
    float4 ambientSample = ambientMap.Load(int3(clamp(int2(floor(pixel / ambScale.xx)), int2(0, 0), ambLimit), 0));
    float water = 1.0f - ambientSample.w;
    float3 localLight = ambientSample.xyz * 2.0f;
    float2 param_4 = pixel;
    float4 surfPos = atmosPosAt(param_4);
    float3 sky = lerp(float3(0.319999992847442626953125f, 0.4000000059604644775390625f, 0.540000021457672119140625f), float3(0.23999999463558197021484375f, 0.2700000107288360595703125f, 0.319999992847442626953125f), clamp(ambient_clouds.x, 0.0f, 1.0f).xxx) * lerp(1.0f, 0.2199999988079071044921875f, ambient_weather.w);
    float4 reflection = (float4(sky, 1.0f) * 0.0280000008642673492431640625f) * water;
    float hail = clamp(ambient_seasonExtra2.x, 0.0f, 1.0f);
    float thunderPulse = clamp(ambient_seasonExtra2.z, 0.0f, 1.0f);
    float fireflies = clamp(ambient_seasonExtra.w, 0.0f, 1.0f);
    float thunderFlash = 0.0f;
    bool _5186 = rain > 0.0f;
    bool _5194;
    if (_5186)
    {
        _5194 = (rain > 0.60000002384185791015625f) || (thunderPulse > 0.5f);
    }
    else
    {
        _5194 = _5186;
    }
    bool hasThunder = _5194;
    if (hasThunder)
    {
        float slot = floor(time / 7.0f);
        float _5205;
        if (thunderPulse > 0.5f)
        {
            _5205 = 0.550000011920928955078125f;
        }
        else
        {
            _5205 = (rain - 0.60000002384185791015625f) * 1.60000002384185791015625f;
        }
        float stormChance = _5205;
        float2 param_5 = float2(slot, 3.0f);
        float strikes = step(hash12(param_5), stormChance);
        float2 param_6 = float2(slot, 7.0f);
        float dt = ((time - (slot * 7.0f)) - 1.0f) - (4.0f * hash12(param_6));
        float _5235;
        if (dt < 0.0f)
        {
            _5235 = 0.0f;
        }
        else
        {
            float _5245;
            if (dt < 0.180000007152557373046875f)
            {
                _5245 = 0.0f;
            }
            else
            {
                _5245 = 0.699999988079071044921875f * exp((-(dt - 0.180000007152557373046875f)) * 9.0f);
            }
            _5235 = exp((-dt) * 10.0f) + _5245;
        }
        float flash = _5235;
        thunderFlash = clamp(flash * strikes, 0.0f, 1.0f) * 0.2800000011920928955078125f;
    }
    float3 flashVeil = (float3(0.920000016689300537109375f, 0.939999997615814208984375f, 1.0f) * thunderFlash) * ((ambient_params.y < 0.00999999977648258209228515625f) ? 1.0f : 0.02999999932944774627685546875f);
    float dripDrive = ((!snowing) && (rain > 0.0199999995529651641845703125f)) ? rain : 0.0f;
    float4 _5283;
    if (dripDrive > 0.00999999977648258209228515625f)
    {
        float2 param_7 = pixel;
        float2 param_8 = q;
        float param_9 = scale;
        float param_10 = time;
        float param_11 = dripDrive;
        float3 param_12 = localLight;
        float param_13 = thunderFlash;
        _5283 = rooftopEaveDroplets(param_7, param_8, param_9, param_10, param_11, param_12, param_13);
    }
    else
    {
        _5283 = 0.0f.xxxx;
    }
    float4 eaveDrip = _5283;
    float2 param_14 = pixel;
    float exposed = exposedAt(param_14);
    if (exposed <= 0.00999999977648258209228515625f)
    {
        color = (eaveDrip + (reflection * (1.0f - eaveDrip.w))) + float4(flashVeil, 0.0f);
        return;
    }
    float4 rainCol = 0.0f.xxxx;
    if (rain > 0.0f)
    {
        float2 param_15 = pixel;
        float2 param_16 = q;
        float param_17 = scale;
        float param_18 = time;
        float param_19 = rain;
        float4 param_20 = surfPos;
        float3 param_21 = localLight;
        float param_22 = thunderFlash;
        float4 rain3d = worldRainCurtains(param_15, param_16, param_17, param_18, param_19, param_20, param_21, param_22);
        float2 param_23 = pixel;
        float param_24 = scale;
        float param_25 = time;
        float param_26 = rain;
        float4 param_27 = surfPos;
        float3 param_28 = localLight;
        float param_29 = thunderFlash;
        float4 splashes = surfaceRainSplashes(param_23, param_24, param_25, param_26, param_27, param_28, param_29);
        float param_30 = scale;
        float param_31 = time;
        float param_32 = rain;
        float param_33 = water;
        float4 param_34 = surfPos;
        float3 param_35 = localLight;
        float param_36 = thunderFlash;
        float4 ripples = wetGroundRipples(param_30, param_31, param_32, param_33, param_34, param_35, param_36);
        float4 groundFx = splashes + (ripples * (1.0f - splashes.w));
        rainCol = rain3d + (groundFx * (1.0f - rain3d.w));
        cover = rainCol.w;
        float hailCover = 0.0f;
        if (hail > 0.0500000007450580596923828125f)
        {
            for (int layer_1 = 0; layer_1 < 2; layer_1++)
            {
                float cell_1 = 24.0f + (12.0f * float(layer_1));
                float speed_1 = 640.0f + (220.0f * float(layer_1));
                float2 moved_1 = (q - float2(((ambient_tone.y * speed_1) * 0.60000002384185791015625f) * time, speed_1 * time)) + (float(layer_1) * 79.0f).xx;
                float2 at_1 = floor(moved_1 / cell_1.xx);
                float2 param_37 = at_1 + (float(layer_1) * 53.0f).xx;
                if (hash12(param_37) > (hail * 0.449999988079071044921875f))
                {
                    continue;
                }
                float2 param_38 = at_1 + 11.0f.xx;
                float2 param_39 = at_1 + 19.0f.xx;
                float2 centre_1 = ((at_1 + 0.25f.xx) + (float2(hash12(param_38), hash12(param_39)) * 0.5f)) * cell_1;
                float r_1 = 1.2999999523162841796875f + (0.60000002384185791015625f * float(layer_1));
                hailCover += ((1.0f - smoothstep(r_1 * 0.4000000059604644775390625f, r_1 + (0.4000000059604644775390625f / scale), length(moved_1 - centre_1))) * 0.550000011920928955078125f);
            }
            hailCover = clamp(hailCover, 0.0f, 0.60000002384185791015625f) * exposed;
        }
        if (hasThunder || (hailCover > 0.001000000047497451305389404296875f))
        {
            float3 _5521;
            if (ambient_params.y < 0.00999999977648258209228515625f)
            {
                _5521 = clamp(ambient_outdoorTint.xyz, 0.0f.xxx, 1.0f.xxx);
            }
            else
            {
                _5521 = lerp(0.4799999892711639404296875f.xxx, clamp(localLight, 0.319999992847442626953125f.xxx, 1.7000000476837158203125f.xxx), 0.7599999904632568359375f.xxx) + (float3(0.5f, 0.560000002384185791015625f, 0.660000026226043701171875f) * thunderFlash);
            }
            float3 hailShade = _5521;
            float3 hailTint = float3(0.949999988079071044921875f, 0.980000019073486328125f, 1.0f) * hailShade;
            float4 baseCol = float4((rainCol.xyz + (hailTint * hailCover)) + flashVeil, clamp(rainCol.w + hailCover, 0.0f, 0.75f)) + (reflection * (1.0f - rainCol.w));
            color = eaveDrip + (baseCol * (1.0f - eaveDrip.w));
            return;
        }
    }
    float4 airborne = 0.0f.xxxx;
    if (rain <= 0.0199999995529651641845703125f)
    {
        float2 param_40 = q;
        float param_41 = scale;
        float param_42 = time;
        float4 param_43 = surfPos;
        float3 param_44 = localLight;
        airborne += treeFallingLeaves(param_40, param_41, param_42, param_43, param_44);
        if ((exposed > 0.5f) && (fireflies > 0.0500000007450580596923828125f))
        {
            float cell_2 = 320.0f;
            float2 moved_2 = q + float2(149.0f, 83.0f);
            float2 at_2 = floor(moved_2 / cell_2.xx);
            float2 param_45 = at_2 + 29.0f.xx;
            float r_2 = hash12(param_45);
            if (r_2 <= (fireflies * 0.054999999701976776123046875f))
            {
                float2 param_46 = at_2 + 5.0f.xx;
                float2 param_47 = at_2 + 17.0f.xx;
                float2 clump = ((at_2 + 0.25f.xx) + (float2(hash12(param_46), hash12(param_47)) * 0.5f)) * cell_2;
                if (length(moved_2 - clump) < 30.0f)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float fk = float(k);
                        float2 param_48 = at_2 + float2(fk * 11.30000019073486328125f, 3.7000000476837158203125f);
                        float h1 = hash12(param_48);
                        float2 param_49 = at_2 + float2(7.099999904632568359375f, fk * 17.8999996185302734375f);
                        float h2 = hash12(param_49);
                        float2 pos = clump + float2(((h1 - 0.5f) * 18.0f) + (4.5f * sin(((time * (0.64999997615814208984375f + (0.449999988079071044921875f * h2))) + (fk * 2.099999904632568359375f)) + (h1 * 19.0f))), ((h2 - 0.5f) * 12.0f) + (3.2000000476837158203125f * cos(((time * (0.800000011920928955078125f + (0.3499999940395355224609375f * h1))) + (fk * 3.400000095367431640625f)) + (h2 * 13.0f))));
                        float pulse = pow(0.5f + (0.5f * sin(((time * (0.949999988079071044921875f + (0.699999988079071044921875f * h1))) + (fk * 1.89999997615814208984375f)) + (h2 * 29.0f))), 4.19999980926513671875f);
                        float dist = length(moved_2 - pos);
                        float core = ((((1.0f - smoothstep(0.1500000059604644775390625f, 0.85000002384185791015625f, dist)) * pulse) * fireflies) * 0.949999988079071044921875f) * exposed;
                        float halo = (((exp(((-dist) * dist) / 24.0f) * pulse) * fireflies) * 0.2199999988079071044921875f) * exposed;
                        airborne += float4((float3(1.0f, 0.939999997615814208984375f, 0.579999983310699462890625f) * core) + (float3(1.0f, 0.86000001430511474609375f, 0.3400000035762786865234375f) * halo), clamp((core * 0.75f) + (halo * 0.319999992847442626953125f), 0.0f, 0.85000002384185791015625f));
                    }
                }
            }
        }
    }
    airborne = clamp(airborne, 0.0f.xxxx, 1.0f.xxxx);
    float4 baseCol_1 = (rainCol + (reflection * (1.0f - cover))) + (airborne * (1.0f - cover));
    color = eaveDrip + (baseCol_1 * (1.0f - eaveDrip.w));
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
