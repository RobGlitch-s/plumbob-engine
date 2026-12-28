static const float2 _1393[5] = { float2(-0.89442718029022216796875f, -0.447213590145111083984375f), float2(0.89442718029022216796875f, -0.447213590145111083984375f), (-0.7071068286895751953125f).xx, float2(0.7071068286895751953125f, -0.7071068286895751953125f), float2(0.0f, -1.0f) };
static const float2 _1822[2] = { (-0.7071068286895751953125f).xx, float2(0.7071068286895751953125f, -0.7071068286895751953125f) };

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

Texture2D<float4> indoorMap : register(t6, space2);
SamplerState _indoorMap_sampler : register(s6, space2);
Texture2D<float4> overheadMap : register(t3, space2);
SamplerState _overheadMap_sampler : register(s3, space2);
Texture2D<float4> depthMap : register(t1, space2);
SamplerState _depthMap_sampler : register(s1, space2);
Texture2D<float4> groundMap : register(t2, space2);
SamplerState _groundMap_sampler : register(s2, space2);
Texture2D<float4> ambientMap : register(t0, space2);
SamplerState _ambientMap_sampler : register(s0, space2);
Texture2D<float4> surMask : register(t7, space2);
SamplerState _surMask_sampler : register(s7, space2);
Texture2D<float4> trailMap : register(t4, space2);
SamplerState _trailMap_sampler : register(s4, space2);
Texture2D<float4> outFloraMap : register(t5, space2);
SamplerState _outFloraMap_sampler : register(s5, space2);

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

float hash12(float2 q)
{
    float3 r = frac(q.xyx * 0.103100001811981201171875f);
    r += dot(r, r.yzx + 33.3300018310546875f.xxx).xxx;
    return frac((r.x + r.y) * r.z);
}

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _192;
    if (terrain)
    {
        _192 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _192 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _192;
    float _216;
    if (terrain)
    {
        _216 = key;
    }
    else
    {
        _216 = key - (0.800000011920928955078125f * h);
    }
    float s = _216;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float architecturalExposure(float3 _point)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _625;
    if (orientation == 1)
    {
        _625 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _639;
        if (orientation == 2)
        {
            _639 = size - _point.xy;
        }
        else
        {
            float2 _649;
            if (orientation == 3)
            {
                _649 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _649 = _point.xy;
            }
            _639 = _649;
        }
        _625 = _639;
    }
    float2 source = _625;
    bool _670 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _678;
    if (!_670)
    {
        _678 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _678 = _670;
    }
    if (_678)
    {
        return 1.0f;
    }
    uint _686_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _686_dummy_parameter));
    bool _693 = mapSize.y >= (mapSize.x * 2);
    bool _699;
    if (_693)
    {
        _699 = mapSize.x > 1;
    }
    else
    {
        _699 = _693;
    }
    bool hasBand1 = _699;
    int2 _702;
    if (hasBand1)
    {
        _702 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _702 = mapSize;
    }
    int2 baseSize = _702;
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
    float _1166;
    if (terrain)
    {
        _1166 = ambient_view.w;
    }
    else
    {
        _1166 = 0.0f;
    }
    float2 param = (pixel - ambient_view.xy) / ambient_view.z.xx;
    float param_1 = ((0.62000000476837158203125f - depth) / 0.0030000000260770320892333984375f) + _1166;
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
    float2 _843;
    if (orientation == 1)
    {
        _843 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _857;
        if (orientation == 2)
        {
            _857 = size - _point;
        }
        else
        {
            float2 _866;
            if (orientation == 3)
            {
                _866 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _866 = _point;
            }
            _857 = _866;
        }
        _843 = _857;
    }
    float2 source = _843;
    bool _884 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _892;
    if (!_884)
    {
        _892 = any(bool2(source.x >= size.x, source.y >= size.y));
    }
    else
    {
        _892 = _884;
    }
    if (_892)
    {
        return fallback;
    }
    uint _900_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _900_dummy_parameter));
    bool _907 = mapSize.y >= (mapSize.x * 2);
    bool _913;
    if (_907)
    {
        _913 = mapSize.x > 1;
    }
    else
    {
        _913 = _907;
    }
    int2 _914;
    if (_913)
    {
        _914 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _914 = mapSize;
    }
    int2 baseSize = _914;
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
        float2 dir = _1393[i];
        float2 perp = float2(-dir.y, dir.x);
        float2 pML = (px + (dir * (0.5f * rP))) + (perp * (0.5f * wP));
        float2 pMR = (px + (dir * (0.5f * rP))) - (perp * (0.5f * wP));
        float2 pT = px + (dir * rP);
        float2 pL = (px + (dir * rP)) + (perp * wP);
        float2 pR = (px + (dir * rP)) - (perp * wP);
        bool _1458 = any(bool2(pML.x < 0.5f.xx.x, pML.y < 0.5f.xx.y));
        bool _1466;
        if (!_1458)
        {
            _1466 = any(bool2(pML.x > maxPx.x, pML.y > maxPx.y));
        }
        else
        {
            _1466 = _1458;
        }
        bool _1473;
        if (!_1466)
        {
            _1473 = any(bool2(pMR.x < 0.5f.xx.x, pMR.y < 0.5f.xx.y));
        }
        else
        {
            _1473 = _1466;
        }
        bool _1481;
        if (!_1473)
        {
            _1481 = any(bool2(pMR.x > maxPx.x, pMR.y > maxPx.y));
        }
        else
        {
            _1481 = _1473;
        }
        bool _1488;
        if (!_1481)
        {
            _1488 = any(bool2(pT.x < 0.5f.xx.x, pT.y < 0.5f.xx.y));
        }
        else
        {
            _1488 = _1481;
        }
        bool _1496;
        if (!_1488)
        {
            _1496 = any(bool2(pT.x > maxPx.x, pT.y > maxPx.y));
        }
        else
        {
            _1496 = _1488;
        }
        bool _1503;
        if (!_1496)
        {
            _1503 = any(bool2(pL.x < 0.5f.xx.x, pL.y < 0.5f.xx.y));
        }
        else
        {
            _1503 = _1496;
        }
        bool _1511;
        if (!_1503)
        {
            _1511 = any(bool2(pL.x > maxPx.x, pL.y > maxPx.y));
        }
        else
        {
            _1511 = _1503;
        }
        bool _1518;
        if (!_1511)
        {
            _1518 = any(bool2(pR.x < 0.5f.xx.x, pR.y < 0.5f.xx.y));
        }
        else
        {
            _1518 = _1511;
        }
        bool _1526;
        if (!_1518)
        {
            _1526 = any(bool2(pR.x > maxPx.x, pR.y > maxPx.y));
        }
        else
        {
            _1526 = _1518;
        }
        if (_1526)
        {
            continue;
        }
        float2 param_8 = pL;
        float4 qL = atmosPosAt(param_8);
        float3 vL = float3(qL.xy, qL.z * 27.7128124237060546875f);
        bool _1545 = qL.w >= 0.25f;
        bool _1557;
        if (!_1545)
        {
            _1557 = abs(vL.z - v0.z) >= 22.0f;
        }
        else
        {
            _1557 = _1545;
        }
        if (_1557)
        {
            continue;
        }
        float2 param_9 = pR;
        float4 qR = atmosPosAt(param_9);
        float3 vR = float3(qR.xy, qR.z * 27.7128124237060546875f);
        bool _1576 = qR.w >= 0.25f;
        bool _1587;
        if (!_1576)
        {
            _1587 = abs(vR.z - v0.z) >= 22.0f;
        }
        else
        {
            _1587 = _1576;
        }
        bool _1599;
        if (!_1587)
        {
            _1599 = abs(vL.z - vR.z) >= 7.5f;
        }
        else
        {
            _1599 = _1587;
        }
        if (_1599)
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
        bool _1642 = (wFacing <= 0.319999992847442626953125f) || (wFacing >= 0.89999997615814208984375f);
        bool _1650;
        if (!_1642)
        {
            _1650 = nW.z <= 0.3499999940395355224609375f;
        }
        else
        {
            _1650 = _1642;
        }
        bool _1659;
        if (!_1650)
        {
            _1659 = abs(nW.x) <= 0.1500000059604644775390625f;
        }
        else
        {
            _1659 = _1650;
        }
        if (_1659)
        {
            continue;
        }
        float2 param_10 = pT;
        float4 qT = atmosPosAt(param_10);
        float3 vT = float3(qT.xy, qT.z * 27.7128124237060546875f);
        bool _1678 = qT.w >= 0.25f;
        bool _1689;
        if (!_1678)
        {
            _1689 = abs(vT.z - v0.z) >= 22.0f;
        }
        else
        {
            _1689 = _1678;
        }
        bool _1704;
        if (!_1689)
        {
            _1704 = (abs(dot(vT - v0, nW)) / nW.z) >= 0.550000011920928955078125f;
        }
        else
        {
            _1704 = _1689;
        }
        if (_1704)
        {
            continue;
        }
        float2 param_11 = pML;
        float4 qML = atmosPosAt(param_11);
        float3 vML = float3(qML.xy, qML.z * 27.7128124237060546875f);
        bool _1723 = qML.w >= 0.25f;
        bool _1735;
        if (!_1723)
        {
            _1735 = abs(vML.z - v0.z) >= 14.0f;
        }
        else
        {
            _1735 = _1723;
        }
        bool _1749;
        if (!_1735)
        {
            _1749 = (abs(dot(vML - v0, nW)) / nW.z) >= 0.550000011920928955078125f;
        }
        else
        {
            _1749 = _1735;
        }
        if (_1749)
        {
            continue;
        }
        float2 param_12 = pMR;
        float4 qMR = atmosPosAt(param_12);
        float3 vMR = float3(qMR.xy, qMR.z * 27.7128124237060546875f);
        bool _1768 = qMR.w >= 0.25f;
        bool _1779;
        if (!_1768)
        {
            _1779 = abs(vMR.z - v0.z) >= 14.0f;
        }
        else
        {
            _1779 = _1768;
        }
        bool _1793;
        if (!_1779)
        {
            _1793 = (abs(dot(vMR - v0, nW)) / nW.z) >= 0.550000011920928955078125f;
        }
        else
        {
            _1793 = _1779;
        }
        if (_1793)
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
        float2 dir_1 = _1822[i_1];
        float2 perp_1 = float2(-dir_1.y, dir_1.x);
        float2 pML_1 = (px + (dir_1 * (0.5f * rF))) + (perp_1 * (0.5f * wF));
        float2 pMR_1 = (px + (dir_1 * (0.5f * rF))) - (perp_1 * (0.5f * wF));
        float2 pT_1 = px + (dir_1 * rF);
        float2 pL_1 = (px + (dir_1 * rF)) + (perp_1 * wF);
        float2 pR_1 = (px + (dir_1 * rF)) - (perp_1 * wF);
        bool _1887 = any(bool2(pML_1.x < 0.5f.xx.x, pML_1.y < 0.5f.xx.y));
        bool _1895;
        if (!_1887)
        {
            _1895 = any(bool2(pML_1.x > maxPx.x, pML_1.y > maxPx.y));
        }
        else
        {
            _1895 = _1887;
        }
        bool _1902;
        if (!_1895)
        {
            _1902 = any(bool2(pMR_1.x < 0.5f.xx.x, pMR_1.y < 0.5f.xx.y));
        }
        else
        {
            _1902 = _1895;
        }
        bool _1910;
        if (!_1902)
        {
            _1910 = any(bool2(pMR_1.x > maxPx.x, pMR_1.y > maxPx.y));
        }
        else
        {
            _1910 = _1902;
        }
        bool _1917;
        if (!_1910)
        {
            _1917 = any(bool2(pT_1.x < 0.5f.xx.x, pT_1.y < 0.5f.xx.y));
        }
        else
        {
            _1917 = _1910;
        }
        bool _1925;
        if (!_1917)
        {
            _1925 = any(bool2(pT_1.x > maxPx.x, pT_1.y > maxPx.y));
        }
        else
        {
            _1925 = _1917;
        }
        bool _1932;
        if (!_1925)
        {
            _1932 = any(bool2(pL_1.x < 0.5f.xx.x, pL_1.y < 0.5f.xx.y));
        }
        else
        {
            _1932 = _1925;
        }
        bool _1940;
        if (!_1932)
        {
            _1940 = any(bool2(pL_1.x > maxPx.x, pL_1.y > maxPx.y));
        }
        else
        {
            _1940 = _1932;
        }
        bool _1947;
        if (!_1940)
        {
            _1947 = any(bool2(pR_1.x < 0.5f.xx.x, pR_1.y < 0.5f.xx.y));
        }
        else
        {
            _1947 = _1940;
        }
        bool _1955;
        if (!_1947)
        {
            _1955 = any(bool2(pR_1.x > maxPx.x, pR_1.y > maxPx.y));
        }
        else
        {
            _1955 = _1947;
        }
        if (_1955)
        {
            continue;
        }
        float2 param_13 = pL_1;
        float4 qL_1 = atmosPosAt(param_13);
        float3 vL_1 = float3(qL_1.xy, qL_1.z * 27.7128124237060546875f);
        bool _1974 = qL_1.w >= 0.25f;
        bool _1986;
        if (!_1974)
        {
            _1986 = abs(vL_1.z - v0.z) >= 48.0f;
        }
        else
        {
            _1986 = _1974;
        }
        if (_1986)
        {
            continue;
        }
        float2 param_14 = pR_1;
        float4 qR_1 = atmosPosAt(param_14);
        float3 vR_1 = float3(qR_1.xy, qR_1.z * 27.7128124237060546875f);
        bool _2005 = qR_1.w >= 0.25f;
        bool _2016;
        if (!_2005)
        {
            _2016 = abs(vR_1.z - v0.z) >= 48.0f;
        }
        else
        {
            _2016 = _2005;
        }
        bool _2027;
        if (!_2016)
        {
            _2027 = abs(vL_1.z - vR_1.z) >= 20.0f;
        }
        else
        {
            _2027 = _2016;
        }
        if (_2027)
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
        bool _2064 = wFacing_1 < 0.920000016689300537109375f;
        bool _2071;
        if (!_2064)
        {
            _2071 = nW_1.z <= 0.3499999940395355224609375f;
        }
        else
        {
            _2071 = _2064;
        }
        if (_2071)
        {
            continue;
        }
        float2 param_15 = pT_1;
        float4 qT_1 = atmosPosAt(param_15);
        float3 vT_1 = float3(qT_1.xy, qT_1.z * 27.7128124237060546875f);
        bool _2090 = qT_1.w >= 0.25f;
        bool _2101;
        if (!_2090)
        {
            _2101 = abs(vT_1.z - v0.z) >= 48.0f;
        }
        else
        {
            _2101 = _2090;
        }
        bool _2115;
        if (!_2101)
        {
            _2115 = (abs(dot(vT_1 - v0, nW_1)) / nW_1.z) >= 0.800000011920928955078125f;
        }
        else
        {
            _2115 = _2101;
        }
        if (_2115)
        {
            continue;
        }
        float2 param_16 = pML_1;
        float4 qML_1 = atmosPosAt(param_16);
        float3 vML_1 = float3(qML_1.xy, qML_1.z * 27.7128124237060546875f);
        bool _2134 = qML_1.w >= 0.25f;
        bool _2146;
        if (!_2134)
        {
            _2146 = abs(vML_1.z - v0.z) >= 28.0f;
        }
        else
        {
            _2146 = _2134;
        }
        bool _2160;
        if (!_2146)
        {
            _2160 = (abs(dot(vML_1 - v0, nW_1)) / nW_1.z) >= 0.800000011920928955078125f;
        }
        else
        {
            _2160 = _2146;
        }
        if (_2160)
        {
            continue;
        }
        float2 param_17 = pMR_1;
        float4 qMR_1 = atmosPosAt(param_17);
        float3 vMR_1 = float3(qMR_1.xy, qMR_1.z * 27.7128124237060546875f);
        bool _2179 = qMR_1.w >= 0.25f;
        bool _2190;
        if (!_2179)
        {
            _2190 = abs(vMR_1.z - v0.z) >= 28.0f;
        }
        else
        {
            _2190 = _2179;
        }
        bool _2204;
        if (!_2190)
        {
            _2204 = (abs(dot(vMR_1 - v0, nW_1)) / nW_1.z) >= 0.800000011920928955078125f;
        }
        else
        {
            _2204 = _2190;
        }
        if (_2204)
        {
            continue;
        }
        outKey = c.z;
        return true;
    }
    return false;
}

int indoorBandH(int2 size)
{
    if (size.x <= 1)
    {
        return max(1, (size.y / 10));
    }
    int orient = int(ambient_clouds.z + 0.5f);
    int _330;
    if ((orient & 1) == 0)
    {
        _330 = int(ambient_drift.w + 0.5f);
    }
    else
    {
        _330 = int(ambient_drift.z + 0.5f);
    }
    int hTiles = _330;
    int margin = int(ambient_frame.w + 0.5f);
    int _352;
    if (hTiles > 0)
    {
        _352 = hTiles + (2 * margin);
    }
    else
    {
        _352 = size.x;
    }
    return _352;
}

int maskCatFast(int2 at, int cat, int row, int2 size, int bandH, int stories)
{
    bool _371 = (row < 0) || (row >= stories);
    bool _378;
    if (!_371)
    {
        _378 = at.x < 0;
    }
    else
    {
        _378 = _371;
    }
    bool _385;
    if (!_378)
    {
        _385 = at.y < 0;
    }
    else
    {
        _385 = _378;
    }
    bool _394;
    if (!_385)
    {
        _394 = at.x >= size.x;
    }
    else
    {
        _394 = _385;
    }
    bool _402;
    if (!_394)
    {
        _402 = at.y >= bandH;
    }
    else
    {
        _402 = _394;
    }
    if (_402)
    {
        return 0;
    }
    int band = (cat * stories) + row;
    bool _413 = band < 0;
    bool _424;
    if (!_413)
    {
        _424 = ((band + 1) * bandH) > size.y;
    }
    else
    {
        _424 = _413;
    }
    if (_424)
    {
        return 0;
    }
    return int((indoorMap.Load(int3(int2(at.x, at.y + (band * bandH)), 0)).x * 255.0f) + 0.5f);
}

int maskCatAt(int2 at, int cat, int row)
{
    uint _454_dummy_parameter;
    int2 size = int2(spvTextureSize(indoorMap, uint(0), _454_dummy_parameter));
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
    float _492;
    if (code == 0)
    {
        _492 = fallback;
    }
    else
    {
        _492 = (ambient_contact.w + (float(row) * 2.9500000476837158203125f)) + (float(code - 1) / 8.0f);
    }
    return _492;
}

float paneTransmission(float3 _point, int room, int row)
{
    float2 at = _point.xy + ambient_frame.w.xx;
    int2 tile = int2(floor(at));
    int2 param = tile;
    int param_1 = 0;
    int param_2 = row;
    if (maskCatAt(param, param_1, param_2) >= 2)
    {
        return 0.0f;
    }
    float transmission = 0.0f;
    int2 _2256;
    for (int i = 0; i < 4; i++)
    {
        bool2 _2250 = (i < 2).xx;
        int2 axis = int2(_2250.x ? int2(1, 0).x : int2(0, 1).x, _2250.y ? int2(1, 0).y : int2(0, 1).y);
        if ((i & 1) == 0)
        {
            _2256 = axis;
        }
        else
        {
            _2256 = -axis;
        }
        int2 stepToRoom = _2256;
        int2 edge = tile + max(stepToRoom, int2(0, 0));
        int2 param_3 = edge;
        int param_4 = 4;
        int param_5 = row;
        if ((maskCatAt(param_3, param_4, param_5) & ((i < 2) ? 64 : 128)) == 0)
        {
            continue;
        }
        int2 param_6 = tile + stepToRoom;
        int param_7 = 0;
        int param_8 = row;
        if ((maskCatAt(param_6, param_7, param_8) >> 1) != room)
        {
            continue;
        }
        int2 param_9 = tile + stepToRoom;
        int param_10 = row;
        float param_11 = ambient_contact.w;
        float height = _point.z - floorAt(param_9, param_10, param_11);
        float pane = smoothstep(0.0f, 0.89999997615814208984375f, height) * (1.0f - smoothstep(2.099999904632568359375f, 2.7999999523162841796875f, height));
        float2 delta = ((at - float2(tile)) - 0.5f.xx) - (float2(stepToRoom) * 0.5f);
        transmission = max(transmission, pane * (1.0f - smoothstep(0.0500000007450580596923828125f, 0.949999988079071044921875f, dot(delta, delta))));
    }
    return transmission;
}

float3 classicRainLight(float3 _point)
{
    float3 light = ambient_outdoorTint.xyz * ((1.0f - (0.20000000298023223876953125f * ambient_clouds.x)) - (0.100000001490116119384765625f * ambient_weather.x));
    float _2448;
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
        float3 delta = pos - _point;
        float d2 = dot(delta, delta);
        if (d2 >= 12.25f)
        {
            continue;
        }
        int2 tile = int2(floor(pos.xy + ambient_frame.w.xx));
        int2 param_4 = tile;
        int param_5 = 0;
        float param_6 = pos.z;
        int row = max(0, int(floor(((pos.z - floorAt(param_4, param_5, param_6)) + 0.100000001490116119384765625f) / 2.9500000476837158203125f)));
        int2 param_7 = tile;
        int param_8 = 0;
        int param_9 = row;
        int room = maskCatAt(param_7, param_8, param_9) >> 1;
        if (room == 0)
        {
            _2448 = 1.0f;
        }
        else
        {
            float3 param_10 = _point;
            int param_11 = room;
            int param_12 = row;
            _2448 = paneTransmission(param_10, param_11, param_12);
        }
        float visible = _2448;
        float power = ((visible * abs(lamp.w)) * (1.0f - smoothstep(0.0f, 12.25f, d2))) / (1.0f + (0.37999999523162841796875f * d2));
        bool3 _2483 = (lamp.w < 0.0f).xxx;
        light += (float3(_2483.x ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).x : float3(1.0f, 0.63999998569488525390625f, 0.319999992847442626953125f).x, _2483.y ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).y : float3(1.0f, 0.63999998569488525390625f, 0.319999992847442626953125f).y, _2483.z ? float3(1.0f, 0.3400000035762786865234375f, 0.0500000007450580596923828125f).z : float3(1.0f, 0.63999998569488525390625f, 0.319999992847442626953125f).z) * power);
    }
    return light;
}

float lampWarmth(float3 light)
{
    float moon = ambient_params.y * ambient_weather.w;
    return smoothstep(0.01200000010430812835693359375f, 0.104999996721744537353515625f, light.x - (light.z * (1.0f - (0.560000002384185791015625f * moon))));
}

float2 sceneOf(float3 q)
{
    return float2(32.0f * (q.x - q.y), (16.0f * (q.x + q.y)) - (40.0f * q.z)) + ambient_frame.xy;
}

float3 fallingLight(float3 drop, float3 localLight)
{
    if (ambient_params.y < 0.00999999977648258209228515625f)
    {
        float3 param = drop;
        return classicRainLight(param);
    }
    float2 param_1 = drop.xy;
    float param_2 = ambient_contact.w;
    float base = terrainBaseAt(param_1, param_2);
    float height = max(0.0f, drop.z - base);
    float low = 1.0f - smoothstep(0.5f, 3.2000000476837158203125f, height);
    float3 sky = lerp(float3(0.7200000286102294921875f, 0.7599999904632568359375f, 0.819999992847442626953125f), float3(0.0900000035762786865234375f, 0.119999997317790985107421875f, 0.180000007152557373046875f), ambient_weather.w.xxx);
    float3 param_3 = localLight;
    float bounce = lampWarmth(param_3);
    float3 light = lerp(sky, localLight, (0.519999980926513671875f + (0.4799999892711639404296875f * max(low, bounce))).xxx);
    if (low <= 0.0f)
    {
        return light;
    }
    float3 param_4 = float3(drop.xy, base);
    float2 foot = (sceneOf(param_4) * ambient_view.z) + ambient_view.xy;
    bool _2667 = all(bool2(foot.x >= 0.0f.xx.x, foot.y >= 0.0f.xx.y));
    bool _2676;
    if (_2667)
    {
        _2676 = all(bool2(foot.x < ambient_extent.xy.x, foot.y < ambient_extent.xy.y));
    }
    else
    {
        _2676 = _2667;
    }
    bool _2686;
    if (_2676)
    {
        _2686 = depthMap.Load(int3(int2(foot), 0)).x >= 1.0f;
    }
    else
    {
        _2686 = _2676;
    }
    if (_2686)
    {
        float scale = ambient_extent.w;
        float2 shift = mod(floor(ambient_view.xy + 0.5f.xx), scale.xx);
        uint _2713_dummy_parameter;
        int2 uv = clamp(int2((foot - shift) / scale.xx), int2(0, 0), int2(spvTextureSize(ambientMap, uint(0), _2713_dummy_parameter)) - int2(1, 1));
        float3 below = ambientMap.Load(int3(uv, 0)).xyz * 2.0f;
        light = lerp(light, below, (low * lerp(0.63999998569488525390625f, 0.119999997317790985107421875f, bounce)).xxx);
    }
    return light;
}

float4 rainLight(float3 light, float flash)
{
    float3 param = light;
    float warm = lampWarmth(param);
    float energy = clamp((dot(light, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) + (0.2800000011920928955078125f * warm)) + flash, 0.0f, 1.0f);
    float3 cool = lerp(float3(0.769999980926513671875f, 0.87000000476837158203125f, 0.959999978542327880859375f), float3(0.430000007152557373046875f, 0.579999983310699462890625f, 0.819999992847442626953125f), ambient_weather.w.xxx);
    float3 tint = lerp(cool, float3(1.0f, 0.660000026226043701171875f, 0.310000002384185791015625f), warm.xxx);
    float3 glint = tint * ((0.0949999988079071044921875f + (0.4799999892711639404296875f * energy)).xxx + (light * 0.62999999523162841796875f));
    return float4(min(glint, 1.2000000476837158203125f.xxx) + (float3(0.7200000286102294921875f, 0.810000002384185791015625f, 1.0f) * flash), 0.550000011920928955078125f + (0.449999988079071044921875f * smoothstep(0.039999999105930328369140625f, 0.62000000476837158203125f, energy)));
}

float4 rooftopEaveDroplets(float2 pixel, float2 q, float scale, float time, float dripDrive, float3 localLight, float flash)
{
    float zoomFade = smoothstep(0.449999988079071044921875f, 0.89999997615814208984375f, scale);
    bool _2739 = zoomFade <= 0.00999999977648258209228515625f;
    bool _2747;
    if (!_2739)
    {
        _2747 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _2747 = _2739;
    }
    if (_2747)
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
    bool _2799 = spoutPxX < 2.0f;
    bool _2808;
    if (!_2799)
    {
        _2808 = spoutPxX >= (ambient_extent.x - 2.0f);
    }
    else
    {
        _2808 = _2799;
    }
    if (_2808)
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
        bool _2857 = cUp.w < 0.25f;
        bool _2869;
        if (_2857)
        {
            _2869 = cUp.z > ((keyPixel + (0.0199999995529651641845703125f * dy)) + 0.119999997317790985107421875f);
        }
        else
        {
            _2869 = _2857;
        }
        if (_2869)
        {
            float candKey = 0.0f;
            float2 param_4 = float2(spoutPxX, candY);
            float param_5 = scale;
            bool _2880 = isExposedRoofAt(param_4, param_5, param_6);
            candKey = param_6;
            if (_2880)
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
        bool _2926 = isExposedRoofAt(param_7, param_8, param_9);
        candKey_1 = param_9;
        if (_2926)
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
    bool _2966 = isExposedRoofAt(param_10, param_11, param_12);
    dummyKey = param_12;
    bool _2978;
    if (!_2966)
    {
        float2 param_13 = belowPx2;
        float param_14 = scale;
        float param_15;
        bool _2976 = isExposedRoofAt(param_13, param_14, param_15);
        dummyKey = param_15;
        _2978 = _2976;
    }
    else
    {
        _2978 = _2966;
    }
    if (_2978)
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
    float period = 1.85000002384185791015625f * (0.7200000286102294921875f + (0.64999997615814208984375f * hash12(param_19)));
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
    float _3157;
    if (rel.y < 0.0f)
    {
        _3157 = lerp(1.0f, 0.37999999523162841796875f, -vPos);
    }
    else
    {
        _3157 = lerp(1.0f, 0.819999992847442626953125f, vPos);
    }
    float taper = _3157;
    float d = length(float2(rel.x / max(effRx * taper, 0.14000000059604644775390625f), rel.y / max(ry, 0.20000000298023223876953125f)));
    float aa = 0.5f / scale;
    float body = ((1.0f - smoothstep(1.0f - aa, 1.0f + aa, d)) * fade) * zoomFade;
    if (body <= 0.004999999888241291046142578125f)
    {
        return 0.0f.xxxx;
    }
    float _3206;
    if (hanging)
    {
        _3206 = lerp(0.550000011920928955078125f, 1.0f, smoothstep(-0.85000002384185791015625f, 0.550000011920928955078125f, vPos));
    }
    else
    {
        _3206 = smoothstep(-1.0f, 0.449999988079071044921875f, vPos);
    }
    float tailGrad = _3206;
    float coreGrad = 1.0f - smoothstep(0.1500000059604644775390625f, 0.980000019073486328125f, d);
    float2 glintPos = float2(rel.x / max(effRx * 0.7200000286102294921875f, 0.14000000059604644775390625f), (rel.y - (ry * 0.319999992847442626953125f)) / max(ry * 0.4799999892711639404296875f, 0.180000007152557373046875f));
    float glint = exp((-dot(glintPos, glintPos)) * 2.400000095367431640625f) * body;
    float rim = smoothstep(0.550000011920928955078125f, 0.980000019073486328125f, d) * body;
    float2 param_21 = q;
    float param_22 = keyDrop;
    bool param_23 = false;
    float2 param_24 = ambient_frame.xy;
    float3 drop = lotPoint(param_21, param_22, param_23, param_24);
    float3 param_25 = drop;
    float3 param_26 = localLight;
    float3 param_27 = fallingLight(param_25, param_26);
    float param_28 = flash;
    float4 dripShade = rainLight(param_27, param_28);
    float streakCover = ((body * tailGrad) * (0.14000000059604644775390625f + (0.100000001490116119384765625f * dripDrive))) * (0.64999997615814208984375f + (0.3499999940395355224609375f * coreGrad));
    float glintCover = glint * (0.14000000059604644775390625f + (0.07999999821186065673828125f * dripDrive));
    float darkRim = rim * (0.07999999821186065673828125f + (0.039999999105930328369140625f * dripDrive));
    float3 waterCol = float3(0.660000026226043701171875f, 0.7400000095367431640625f, 0.839999973773956298828125f) * dripShade.xyz;
    float3 glintCol = float3(0.800000011920928955078125f, 0.86000001430511474609375f, 0.939999997615814208984375f) * dripShade.xyz;
    float3 premulRgb = (waterCol * streakCover) + (glintCol * glintCover);
    float outAlpha = clamp((streakCover + glintCover) + darkRim, 0.0f, 0.37999999523162841796875f);
    return float4(premulRgb, outAlpha) * dripShade.w;
}

float2 lotSource(float2 camera)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _571;
    if (orientation == 1)
    {
        _571 = float2(camera.y, size.y - camera.x);
    }
    else
    {
        float2 _585;
        if (orientation == 2)
        {
            _585 = size - camera;
        }
        else
        {
            float2 _595;
            if (orientation == 3)
            {
                _595 = float2(size.x - camera.y, camera.x);
            }
            else
            {
                _595 = camera;
            }
            _585 = _595;
        }
        _571 = _585;
    }
    return _571;
}

float rainSurface(float2 camera, float fallback, bool hideCovered)
{
    float2 param = camera;
    float2 source = lotSource(param);
    bool _3451 = any(bool2(source.x < 0.0f.xx.x, source.y < 0.0f.xx.y));
    bool _3461;
    if (!_3451)
    {
        _3461 = any(bool2(source.x >= ambient_drift.zw.x, source.y >= ambient_drift.zw.y));
    }
    else
    {
        _3461 = _3451;
    }
    if (_3461)
    {
        return fallback;
    }
    uint _3469_dummy_parameter;
    int2 size = int2(spvTextureSize(overheadMap, uint(0), _3469_dummy_parameter));
    bool _3476 = size.y >= (2 * size.x);
    bool _3482;
    if (_3476)
    {
        _3482 = size.x > 1;
    }
    else
    {
        _3482 = _3476;
    }
    bool extended = _3482;
    if (extended)
    {
        size.y /= 2;
    }
    int2 at = min(int2((source * float2(size)) / ambient_drift.zw), (size - int2(1, 1)));
    int4 data = int4((overheadMap.Load(int3(at, 0)) * 255.0f) + 0.5f.xxxx);
    if (data.w == 0)
    {
        return fallback;
    }
    float base = float(((data.y * 256) + data.z) - 32768) / 256.0f;
    bool _3537;
    if (hideCovered)
    {
        _3537 = (data.x & 1) != 0;
    }
    else
    {
        _3537 = hideCovered;
    }
    if (_3537)
    {
        return 100000.0f;
    }
    float top = float(max(0, (data.w - 2))) / (extended ? 4.0f : 8.0f);
    if ((data.x & 33) != 0)
    {
        top = max(top, 2.9500000476837158203125f);
    }
    return base + top;
}

float4 fallingRain(float2 pixel, float scale, float time, float rain, float4 surfPos, float3 localLight, float flash)
{
    bool _3566 = rain <= 0.004999999888241291046142578125f;
    bool _3573;
    if (!_3566)
    {
        _3573 = surfPos.w >= 0.75f;
    }
    else
    {
        _3573 = _3566;
    }
    bool _3580;
    if (!_3573)
    {
        _3580 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _3580 = _3573;
    }
    if (_3580)
    {
        return 0.0f.xxxx;
    }
    float2 scene = surfPos.xy - ambient_frame.xy;
    bool terrain = surfPos.w > 0.25f;
    float groundD = surfPos.z;
    if (!terrain)
    {
        float ground = groundMap.Load(int3(int2(pixel), 0)).x;
        float _3611;
        if (ground < 1.0f)
        {
            _3611 = ((0.62000000476837158203125f - ground) / 0.0030000000260770320892333984375f) + ambient_view.w;
        }
        else
        {
            _3611 = (scene.y + (40.0f * ambient_contact.w)) / 16.0f;
        }
        groundD = _3611;
    }
    float groundZ = ((16.0f * groundD) - scene.y) / 40.0f;
    float wind = clamp(0.1599999964237213134765625f + ambient_tone.y, -0.4199999868869781494140625f, 0.4199999868869781494140625f);
    float first = floor(groundD / 3.83500003814697265625f) + 1.0f;
    float coverage = 0.0f;
    float strongest = 0.0f;
    float3 head = 0.0f.xxx;
    for (int i = 0; i < 5; i++)
    {
        float plane = first + float(i);
        float depth = plane * 3.83500003814697265625f;
        float height = ((16.0f * depth) - scene.y) / 40.0f;
        bool _3677 = !terrain;
        bool _3687;
        if (_3677)
        {
            _3687 = (depth + (0.800000011920928955078125f * height)) <= surfPos.z;
        }
        else
        {
            _3687 = _3677;
        }
        if (_3687)
        {
            continue;
        }
        float2 param = float2(plane, 3.400000095367431640625f);
        float layer = hash12(param);
        float slope = wind * (0.7799999713897705078125f + (0.439999997615814208984375f * layer));
        float lane = ((scene.x + ((slope * height) * 40.0f)) / 13.3299999237060546875f) + (layer * 9.69999980926513671875f);
        float2 column = float2(floor(lane), plane);
        float2 param_1 = column + 7.30000019073486328125f.xx;
        float rate = 6.599999904632568359375f + (3.400000095367431640625f * hash12(param_1));
        float2 param_2 = column + 32.700000762939453125f.xx;
        float cycle = ((height + (time * rate)) * 0.25f) + hash12(param_2);
        float trail = frac(cycle) * 4.0f;
        if (trail > 0.980000019073486328125f)
        {
            continue;
        }
        float2 event = column + float2(floor(cycle), (-floor(cycle)) * 0.730000019073486328125f);
        float2 param_3 = event + 1.2999999523162841796875f.xx;
        trail -= (0.519999980926513671875f * hash12(param_3));
        float2 param_4 = event + 19.700000762939453125f.xx;
        float size = hash12(param_4);
        float span = 0.20000000298023223876953125f + (0.25f * size);
        if ((trail < 0.0f) || (trail >= span))
        {
            continue;
        }
        float2 param_5 = event + 34.799999237060546875f.xx;
        float density = smoothstep(0.0f, 0.14000000059604644775390625f, (0.1500000059604644775390625f + (0.87999999523162841796875f * rain)) - hash12(param_5));
        if (density <= 0.0f)
        {
            continue;
        }
        float t = trail / span;
        float2 param_6 = event + 9.1000003814697265625f.xx;
        float dx = ((frac(lane) - 0.119999997317790985107421875f) - (0.7599999904632568359375f * hash12(param_6))) * 13.3299999237060546875f;
        float radius = ((0.36000001430511474609375f + (0.23000000417232513427734375f * size)) * (1.0f - (0.560000002384185791015625f * t))) * sqrt(scale);
        float _line = 1.0f - smoothstep(max(0.0f, radius - 0.60000002384185791015625f), radius + 0.60000002384185791015625f, abs(dx) * scale);
        if (_line <= 0.004999999888241291046142578125f)
        {
            continue;
        }
        float u = ((scene.x - dx) + ((slope * trail) * 40.0f)) / 32.0f;
        float3 drop = float3(0.5f * (depth + u), 0.5f * (depth - u), height - trail);
        float2 param_7 = drop.xy;
        float param_8 = groundZ;
        bool param_9 = ambient_params.z < 0.5f;
        float clearance = drop.z - rainSurface(param_7, param_8, param_9);
        if (clearance <= 0.0f)
        {
            continue;
        }
        for (int story = 1; story <= 2; story++)
        {
            float eave = groundZ + (float(story) * 2.9500000476837158203125f);
            if (drop.z >= eave)
            {
                continue;
            }
            float2 upstream = drop.xy - (float2(1.0f, -1.0f) * ((slope * 0.625f) * (eave - drop.z)));
            float2 param_10 = upstream;
            float param_11 = groundZ;
            bool param_12 = false;
            if (rainSurface(param_10, param_11, param_12) >= (eave - 0.0599999986588954925537109375f))
            {
                clearance = 0.0f;
            }
        }
        float visibility = smoothstep(0.0f, 0.100000001490116119384765625f, clearance) * (1.0f - smoothstep(2.9500000476837158203125f, 7.6700000762939453125f, height - groundZ));
        float taper = smoothstep(0.0f, 0.119999997317790985107421875f, t) * (1.0f - smoothstep(0.07999999821186065673828125f, 1.0f, t));
        float glint = 1.0f - smoothstep(0.0f, 0.189999997615814208984375f, abs(t - 0.189999997615814208984375f));
        float weight = (((_line * (taper + (0.3400000035762786865234375f * glint))) * visibility) * density) * (0.5f + (0.5f * size));
        if (weight > strongest)
        {
            head = drop;
            strongest = weight;
        }
        coverage += weight;
    }
    if (coverage <= 0.00200000009499490261077880859375f)
    {
        return 0.0f.xxxx;
    }
    float3 param_13 = head;
    float3 param_14 = localLight;
    float3 param_15 = fallingLight(param_13, param_14);
    float param_16 = flash;
    float4 lit = rainLight(param_15, param_16);
    float _4023;
    if (ambient_season.x > 1.5f)
    {
        _4023 = smoothstep(0.0199999995529651641845703125f, 0.3499999940395355224609375f, ambient_season.y) * (1.0f - ambient_weather.w);
    }
    else
    {
        _4023 = 0.0f;
    }
    float snow = _4023;
    float3 tint = lerp(lit.xyz, float3(0.1599999964237213134765625f, 0.23999999463558197021484375f, 0.37999999523162841796875f), snow.xxx);
    float alpha = min(((coverage * lerp(0.23000000417232513427734375f, 0.319999992847442626953125f, rain)) * lit.w) * smoothstep(0.0f, 0.100000001490116119384765625f, rain), 0.4199999868869781494140625f);
    return float4(tint, lerp(0.7799999713897705078125f, 1.0f, snow)) * alpha;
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

float4 rainMist(float2 pixel, float3 _point, float rain, float time, float3 light)
{
    bool _3341 = ambient_sunLot.w <= 0.0f;
    bool _3354;
    if (!_3341)
    {
        bool _3347 = ambient_params.y > 0.5f;
        bool _3353;
        if (_3347)
        {
            _3353 = ambient_clouds.y < 0.5f;
        }
        else
        {
            _3353 = _3347;
        }
        _3354 = _3353;
    }
    else
    {
        _3354 = _3341;
    }
    if (_3354)
    {
        return 0.0f.xxxx;
    }
    float rise = max(0.0f, _point.z - ambient_contact.w);
    float _distance = (((0.64999997615814208984375f * ambient_extent.y) - pixel.y) / ambient_view.z) - (40.0f * rise);
    float farSide = smoothstep(0.0f, 620.0f, _distance);
    float density = smoothstep(0.100000001490116119384765625f, 0.949999988079071044921875f, rain) * (0.0040000001899898052215576171875f + (0.046999998390674591064453125f * farSide));
    if (density < 0.0005000000237487256526947021484375f)
    {
        return 0.0f.xxxx;
    }
    float2 param = _point.xy;
    float2 field = (lotSource(param) * float2(0.104999996721744537353515625f, 0.1500000059604644775390625f)) - (float2(0.0240000002086162567138671875f, 0.010999999940395355224609375f) * time);
    float2 param_1 = field;
    float3 param_2 = light;
    float veil = (density * (0.4000000059604644775390625f + (0.60000002384185791015625f * valueNoise(param_1)))) * (1.0f - (0.64999997615814208984375f * lampWarmth(param_2)));
    float3 mist = lerp(float3(0.4000000059604644775390625f, 0.5099999904632568359375f, 0.60000002384185791015625f), float3(0.04500000178813934326171875f, 0.06599999964237213134765625f, 0.1019999980926513671875f), ambient_weather.w.xxx);
    return float4(mist, 1.0f) * veil;
}

bool pavedGround(float2 camera, float2 lot)
{
    bool _4120 = any(bool2(lot.x < 1.0f.xx.x, lot.y < 1.0f.xx.y));
    bool _4132;
    if (!_4120)
    {
        float2 _4129 = ambient_drift.zw - 1.0f.xx;
        _4132 = any(bool2(lot.x >= _4129.x, lot.y >= _4129.y));
    }
    else
    {
        _4132 = _4120;
    }
    if (_4132)
    {
        float margin = ambient_seasonExtra2.w;
        if (margin <= 0.0f)
        {
            return false;
        }
        int2 at = int2(floor(lot + margin.xx));
        bool _4153 = any(bool2(at.x < int2(0, 0).x, at.y < int2(0, 0).y));
        bool _4164;
        if (!_4153)
        {
            uint _4161_dummy_parameter;
            int2 _4161 = int2(spvTextureSize(surMask, uint(0), _4161_dummy_parameter));
            _4164 = any(bool2(at.x >= _4161.x, at.y >= _4161.y));
        }
        else
        {
            _4164 = _4153;
        }
        if (_4164)
        {
            return false;
        }
        int bits = int((surMask.Load(int3(at, 0)).x * 255.0f) + 0.5f);
        bool paved = (bits & 80) != 0;
        bool waterOrSidewalk = (bits & 160) != 0;
        return paved && (!waterOrSidewalk);
    }
    int2 tile = int2(floor(camera + ambient_frame.w.xx));
    int2 param = tile;
    int param_1 = 2;
    int param_2 = 0;
    return (maskCatAt(param, param_1, param_2) & 176) == 16;
}

float2 cameraFromLot(float2 lot)
{
    float2 size = ambient_drift.zw;
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _4077;
    if (orientation == 1)
    {
        _4077 = float2(size.y - lot.y, lot.x);
    }
    else
    {
        float2 _4091;
        if (orientation == 2)
        {
            _4091 = size - lot;
        }
        else
        {
            float2 _4100;
            if (orientation == 3)
            {
                _4100 = float2(lot.y, size.x - lot.x);
            }
            else
            {
                _4100 = lot;
            }
            _4091 = _4100;
        }
        _4077 = _4091;
    }
    return _4077;
}

float4 rainImpacts(float2 pixel, float scale, float time, float rain, float water, float4 surfPos, float3 localLight, float flash)
{
    float zoomFade = smoothstep(0.2800000011920928955078125f, 1.4500000476837158203125f, scale);
    bool _4218 = (zoomFade <= 0.00999999977648258209228515625f) || (rain <= 0.0199999995529651641845703125f);
    bool _4225;
    if (!_4218)
    {
        _4225 = surfPos.w >= 0.75f;
    }
    else
    {
        _4225 = _4218;
    }
    bool _4232;
    if (!_4225)
    {
        _4232 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _4232 = _4225;
    }
    if (_4232)
    {
        return 0.0f.xxxx;
    }
    bool ground = surfPos.w > 0.25f;
    float2 param = surfPos.xy;
    float param_1 = surfPos.z;
    bool param_2 = ground;
    float2 param_3 = ambient_frame.xy;
    float3 surf = lotPoint(param, param_1, param_2, param_3);
    bool _4255 = !ground;
    bool _4269;
    if (_4255)
    {
        float2 param_4 = surf.xy;
        float param_5 = surf.z;
        _4269 = (surf.z - terrainBaseAt(param_4, param_5)) <= 3.0f;
    }
    else
    {
        _4269 = _4255;
    }
    if (_4269)
    {
        return 0.0f.xxxx;
    }
    float2 param_6 = surf.xy;
    float2 lot = lotSource(param_6);
    float pool = 0.0f;
    bool _4288;
    if (ground)
    {
        float2 param_7 = surf.xy;
        float2 param_8 = lot;
        _4288 = pavedGround(param_7, param_8);
    }
    else
    {
        _4288 = ground;
    }
    if (_4288)
    {
        float _4294;
        if (ambient_params.y > 0.5f)
        {
            _4294 = water;
        }
        else
        {
            _4294 = smoothstep(0.119999997317790985107421875f, 0.85000002384185791015625f, ambient_weather.y);
        }
        pool = _4294;
    }
    float splash = 0.0f;
    float ripple = 0.0f;
    float trough = 0.0f;
    for (int layer = 0; layer < 2; layer++)
    {
        float frequency = (layer == 0) ? 1.32000005245208740234375f : 2.150000095367431640625f;
        float2 g = (lot * frequency) + (float2(17.299999237060546875f, 9.1000003814697265625f) * float(layer));
        float2 cell = floor(g);
        float2 param_9 = cell + (37.5f * float(layer)).xx;
        float seed = hash12(param_9);
        float phase = (time * (1.12000000476837158203125f + (0.670000016689300537109375f * seed))) + (seed * 23.700000762939453125f);
        float2 event = cell + float2(floor(phase), 41.90000152587890625f * float(layer));
        float2 param_10 = event + 3.099999904632568359375f.xx;
        if (hash12(param_10) > (rain * (0.2800000011920928955078125f + (0.3400000035762786865234375f * pool))))
        {
            continue;
        }
        float t = frac(phase);
        if ((t > 0.2599999904632568359375f) && (pool < 0.07999999821186065673828125f))
        {
            continue;
        }
        float2 param_11 = event + 7.900000095367431640625f.xx;
        float2 param_12 = event + 31.3999996185302734375f.xx;
        float2 d = (frac(g) - 0.3300000131130218505859375f.xx) - (float2(hash12(param_11), hash12(param_12)) * 0.3400000035762786865234375f);
        float r = length(d);
        if (r > 0.3300000131130218505859375f)
        {
            continue;
        }
        float2 param_13 = d;
        float2 param_14 = 0.0f.xx;
        float2 view = cameraFromLot(param_13) - cameraFromLot(param_14);
        float2 iso = float2(view.x - view.y, view.x + view.y) * 0.707107007503509521484375f;
        float aa = frequency / (32.0f * scale);
        float2 param_15 = event + 56.40000152587890625f.xx;
        float lean = (2.0f * hash12(param_15)) - 1.0f;
        if (t < 0.2599999904632568359375f)
        {
            float hop = t / 0.2599999904632568359375f;
            float lift = ((0.25f + (0.1500000059604644775390625f * seed)) * hop) * (1.0f - hop);
            float2 spray = float2(iso.x - ((lean * 0.10999999940395355224609375f) * hop), (0.5f * iso.y) + lift);
            spray.x += ((lean * spray.y) * 0.5f);
            spray.y *= (0.560000002384185791015625f + (0.439999997615814208984375f * hop));
            float width = (0.01200000010430812835693359375f * frequency) + (0.4600000083446502685546875f * aa);
            splash += ((1.0f - smoothstep(0.0f, width, length(spray))) * (1.0f - hop));
        }
        if (pool < 0.07999999821186065673828125f)
        {
            continue;
        }
        float radius = (0.2199999988079071044921875f + (0.07999999821186065673828125f * seed)) * (1.0f - ((1.0f - t) * (1.0f - t)));
        float2 dir = iso / max(r, 0.001000000047497451305389404296875f).xx;
        float width_1 = max(0.01400000043213367462158203125f * frequency, aa * (0.7599999904632568359375f + (0.63999998569488525390625f * abs(dir.y))));
        float rim = 1.0f - smoothstep(0.0f, width_1, abs(r - radius));
        float facing = dot(dir, normalize(float2(lean * 0.949999988079071044921875f, 1.0f)));
        float arc = smoothstep(0.38999998569488525390625f, 0.9700000286102294921875f, abs(facing));
        float fade = smoothstep(0.0199999995529651641845703125f, 0.180000007152557373046875f, t) * (1.0f - smoothstep(0.180000007152557373046875f, 0.920000016689300537109375f, t));
        float glint = (arc * fade) * lerp(0.2700000107288360595703125f, 1.0f, smoothstep(-0.20000000298023223876953125f, 0.20000000298023223876953125f, facing));
        ripple += (rim * glint);
        trough += ((1.0f - smoothstep(0.0f, width_1, abs((r - radius) + width_1))) * glint);
    }
    float strength = ((0.25f * splash) + ((0.300000011920928955078125f * ripple) * pool)) * zoomFade;
    float shade = ((0.119999997317790985107421875f * trough) * pool) * zoomFade;
    if ((strength + shade) < 0.00200000009499490261077880859375f)
    {
        return 0.0f.xxxx;
    }
    if (!ground)
    {
        float2 param_16 = pixel;
        float param_17 = scale;
        float param_18;
        bool _4649 = isExposedRoofAt(param_16, param_17, param_18);
        float roofKey = param_18;
        if (!_4649)
        {
            return 0.0f.xxxx;
        }
    }
    float3 _4659;
    if (ambient_params.y < 0.00999999977648258209228515625f)
    {
        float3 param_19 = surf;
        _4659 = classicRainLight(param_19);
    }
    else
    {
        _4659 = localLight;
    }
    float3 light = _4659;
    float3 param_20 = light;
    float param_21 = flash;
    float4 lit = rainLight(param_20, param_21);
    float _4678;
    if (ambient_season.x > 1.5f)
    {
        _4678 = smoothstep(0.0199999995529651641845703125f, 0.3499999940395355224609375f, ambient_season.y) * (1.0f - ambient_weather.w);
    }
    else
    {
        _4678 = 0.0f;
    }
    float snow = _4678;
    float3 tint = lerp(lit.xyz, float3(0.180000007152557373046875f, 0.2599999904632568359375f, 0.4000000059604644775390625f), snow.xxx);
    float alpha = min((strength * lit.w) * (1.0f + snow), 0.4799999892711639404296875f);
    return float4(tint * alpha, alpha + (shade * (1.0f - alpha)));
}

float terrainBaseClamped(float2 _point, float fallback)
{
    float2 size = ambient_drift.zw;
    bool _978 = size.x <= 0.0f;
    bool _985;
    if (!_978)
    {
        _985 = size.y <= 0.0f;
    }
    else
    {
        _985 = _978;
    }
    if (_985)
    {
        return fallback;
    }
    int orientation = int(ambient_clouds.z + 0.5f);
    float2 _998;
    if (orientation == 1)
    {
        _998 = float2(_point.y, size.y - _point.x);
    }
    else
    {
        float2 _1012;
        if (orientation == 2)
        {
            _1012 = size - _point;
        }
        else
        {
            float2 _1021;
            if (orientation == 3)
            {
                _1021 = float2(size.x - _point.y, _point.x);
            }
            else
            {
                _1021 = _point;
            }
            _1012 = _1021;
        }
        _998 = _1012;
    }
    float2 source = _998;
    uint _1040_dummy_parameter;
    int2 mapSize = int2(spvTextureSize(overheadMap, uint(0), _1040_dummy_parameter));
    bool _1047 = mapSize.y >= (mapSize.x * 2);
    bool _1053;
    if (_1047)
    {
        _1053 = mapSize.x > 1;
    }
    else
    {
        _1053 = _1047;
    }
    int2 _1054;
    if (_1053)
    {
        _1054 = int2(mapSize.x, mapSize.x);
    }
    else
    {
        _1054 = mapSize;
    }
    int2 baseSize = _1054;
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

float3 fallenLeafColorSrgb(float hueSeed, float speciesHue)
{
    float s = clamp(hueSeed, 0.0f, 1.0f);
    float h = clamp(speciesHue, 0.0f, 1.0f);
    float3 _4730;
    if (s < 0.3400000035762786865234375f)
    {
        _4730 = lerp(float3(0.944999992847442626953125f, 0.86699998378753662109375f, 0.25499999523162841796875f), float3(0.8980000019073486328125f, 0.709999978542327880859375f, 0.17299999296665191650390625f), (s / 0.3400000035762786865234375f).xxx);
    }
    else
    {
        float3 _4748;
        if (s < 0.7200000286102294921875f)
        {
            _4748 = lerp(float3(0.8980000019073486328125f, 0.709999978542327880859375f, 0.17299999296665191650390625f), float3(0.834999978542327880859375f, 0.564999997615814208984375f, 0.16500000655651092529296875f), ((s - 0.3400000035762786865234375f) / 0.37999999523162841796875f).xxx);
        }
        else
        {
            _4748 = lerp(float3(0.834999978542327880859375f, 0.564999997615814208984375f, 0.16500000655651092529296875f), float3(0.68599998950958251953125f, 0.4550000131130218505859375f, 0.1410000026226043701171875f), ((s - 0.7200000286102294921875f) / 0.2800000011920928955078125f).xxx);
        }
        _4730 = _4748;
    }
    float3 goldLeaf = _4730;
    float3 _4775;
    if (s < 0.2800000011920928955078125f)
    {
        _4775 = lerp(float3(0.953000009059906005859375f, 0.834999978542327880859375f, 0.23499999940395355224609375f), float3(0.944999992847442626953125f, 0.587999999523162841796875f, 0.14499999582767486572265625f), (s / 0.2800000011920928955078125f).xxx);
    }
    else
    {
        float3 _4791;
        if (s < 0.63999998569488525390625f)
        {
            _4791 = lerp(float3(0.944999992847442626953125f, 0.587999999523162841796875f, 0.14499999582767486572265625f), float3(0.893999993801116943359375f, 0.3449999988079071044921875f, 0.097999997437000274658203125f), ((s - 0.2800000011920928955078125f) / 0.36000001430511474609375f).xxx);
        }
        else
        {
            _4791 = lerp(float3(0.893999993801116943359375f, 0.3449999988079071044921875f, 0.097999997437000274658203125f), float3(0.681999981403350830078125f, 0.23499999940395355224609375f, 0.08200000226497650146484375f), ((s - 0.63999998569488525390625f) / 0.36000001430511474609375f).xxx);
        }
        _4775 = _4791;
    }
    float3 spellboundLeaf = _4775;
    float3 _4817;
    if (s < 0.319999992847442626953125f)
    {
        _4817 = lerp(float3(0.94900000095367431640625f, 0.6549999713897705078125f, 0.18400000035762786865234375f), float3(0.88999998569488525390625f, 0.3490000069141387939453125f, 0.105999998748302459716796875f), (s / 0.319999992847442626953125f).xxx);
    }
    else
    {
        float3 _4836;
        if (s < 0.699999988079071044921875f)
        {
            _4836 = lerp(float3(0.88999998569488525390625f, 0.3490000069141387939453125f, 0.105999998748302459716796875f), float3(0.757000029087066650390625f, 0.208000004291534423828125f, 0.078000001609325408935546875f), ((s - 0.319999992847442626953125f) / 0.37999999523162841796875f).xxx);
        }
        else
        {
            _4836 = lerp(float3(0.757000029087066650390625f, 0.208000004291534423828125f, 0.078000001609325408935546875f), float3(0.545000016689300537109375f, 0.14900000393390655517578125f, 0.0670000016689300537109375f), ((s - 0.699999988079071044921875f) / 0.300000011920928955078125f).xxx);
        }
        _4817 = _4836;
    }
    float3 scarletLeaf = _4817;
    float3 _4863;
    if (s < 0.3400000035762786865234375f)
    {
        _4863 = lerp(float3(0.819999992847442626953125f, 0.4510000050067901611328125f, 0.45899999141693115234375f), float3(0.681999981403350830078125f, 0.31400001049041748046875f, 0.324999988079071044921875f), (s / 0.3400000035762786865234375f).xxx);
    }
    else
    {
        float3 _4879;
        if (s < 0.699999988079071044921875f)
        {
            _4879 = lerp(float3(0.681999981403350830078125f, 0.31400001049041748046875f, 0.324999988079071044921875f), float3(0.5490000247955322265625f, 0.2199999988079071044921875f, 0.231000006198883056640625f), ((s - 0.3400000035762786865234375f) / 0.36000001430511474609375f).xxx);
        }
        else
        {
            _4879 = lerp(float3(0.5490000247955322265625f, 0.2199999988079071044921875f, 0.231000006198883056640625f), float3(0.3959999978542327880859375f, 0.14499999582767486572265625f, 0.157000005245208740234375f), ((s - 0.699999988079071044921875f) / 0.300000011920928955078125f).xxx);
        }
        _4863 = _4879;
    }
    float3 burgundyLeaf = _4863;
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
    bool _4941 = ambient_season.x <= 0.5f;
    bool _4948;
    if (!_4941)
    {
        _4948 = ambient_season.x >= 1.5f;
    }
    else
    {
        _4948 = _4941;
    }
    bool _4955;
    if (!_4948)
    {
        _4955 = ambient_season.y <= 0.25f;
    }
    else
    {
        _4955 = _4948;
    }
    if (_4955)
    {
        return 0.0f.xxxx;
    }
    uint _4963_dummy_parameter;
    int2 trailSize = int2(spvTextureSize(trailMap, uint(0), _4963_dummy_parameter));
    uint _4968_dummy_parameter;
    int2 outSize = int2(spvTextureSize(outFloraMap, uint(0), _4968_dummy_parameter));
    bool _4972 = trailSize.x > 4;
    bool _4982;
    if (_4972)
    {
        _4982 = abs(trailMap.Load(int3(int2(0, 0), 0)).w - 0.5f) < 0.180000007152557373046875f;
    }
    else
    {
        _4982 = _4972;
    }
    bool hasInTrail = _4982;
    bool _4987 = ambient_prevView.w > 0.5f;
    bool _4993;
    if (_4987)
    {
        _4993 = ambient_prevView.x > 0.0f;
    }
    else
    {
        _4993 = _4987;
    }
    bool _4999;
    if (_4993)
    {
        _4999 = outSize.x > 4;
    }
    else
    {
        _4999 = _4993;
    }
    bool hasOutFlora = _4999;
    if ((!hasInTrail) && (!hasOutFlora))
    {
        return 0.0f.xxxx;
    }
    float3 _5012;
    if (surfPos.w < 0.75f)
    {
        float2 param = surfPos.xy;
        float param_1 = surfPos.z;
        bool param_2 = surfPos.w > 0.25f;
        float2 param_3 = ambient_frame.xy;
        _5012 = lotPoint(param, param_1, param_2, param_3);
    }
    else
    {
        _5012 = 0.0f.xxx;
    }
    float3 surf = _5012;
    float4 param_4 = surfPos;
    float surfKey = atmosMeshKey(param_4);
    float _5040;
    if (surfPos.w > 0.25f)
    {
        _5040 = surf.z;
    }
    else
    {
        float2 param_5 = surf.xy;
        float param_6 = ambient_contact.w;
        _5040 = terrainBaseClamped(param_5, param_6);
    }
    float surfGroundFallback = _5040;
    float _5058;
    if (surfPos.w < 0.75f)
    {
        float2 param_7 = surf.xy;
        float param_8 = surfGroundFallback;
        _5058 = terrainBaseAt(param_7, param_8);
    }
    else
    {
        _5058 = ambient_contact.w;
    }
    float refBaseZ = _5058;
    float u = (q.x - ambient_frame.x) / 32.0f;
    float localY = q.y - ambient_frame.y;
    float midH = refBaseZ + 1.5f;
    float midD = (localY + (40.0f * midH)) / 16.0f;
    float2 midCam = float2(0.5f * (midD + u), 0.5f * (midD - u));
    float2 param_9 = midCam;
    float2 midLot = lotSource(param_9);
    float2 lotSize = ambient_drift.zw;
    float2 baseCell = floor(midLot / 3.0f.xx);
    float spawnProb = clamp((ambient_season.y - 0.25f) * 0.800000011920928955078125f, 0.0f, 0.550000011920928955078125f);
    float dayDim = lerp(1.0f, 0.2800000011920928955078125f, ambient_weather.w);
    float4 acc = 0.0f.xxxx;
    float _5611;
    float _5645;
    float3 _5680;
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
            bool _5250 = spawnLot.x >= (-0.5f);
            bool _5256;
            if (_5250)
            {
                _5256 = spawnLot.y >= (-0.5f);
            }
            else
            {
                _5256 = _5250;
            }
            bool _5265;
            if (_5256)
            {
                _5265 = spawnLot.x <= (lotSize.x + 0.5f);
            }
            else
            {
                _5265 = _5256;
            }
            bool _5274;
            if (_5265)
            {
                _5274 = spawnLot.y <= (lotSize.y + 0.5f);
            }
            else
            {
                _5274 = _5265;
            }
            bool inLot = _5274;
            float4 flora = 0.0f.xxxx;
            if (inLot && hasInTrail)
            {
                float2 texel = ((spawnLot + 1.0f.xx) * 32.0f) - 0.5f.xx;
                int2 tc = int2(floor(texel + 0.5f.xx));
                bool _5296 = any(bool2(tc.x < int2(0, 0).x, tc.y < int2(0, 0).y));
                bool _5304;
                if (!_5296)
                {
                    _5304 = any(bool2(tc.x >= trailSize.x, tc.y >= trailSize.y));
                }
                else
                {
                    _5304 = _5296;
                }
                if (_5304)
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
                    bool _5335 = any(bool2(tc_1.x < int2(0, 0).x, tc_1.y < int2(0, 0).y));
                    bool _5343;
                    if (!_5335)
                    {
                        _5343 = any(bool2(tc_1.x >= outSize.x, tc_1.y >= outSize.y));
                    }
                    else
                    {
                        _5343 = _5335;
                    }
                    if (_5343)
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
            bool _5355 = flora.y < 0.3499999940395355224609375f;
            bool _5362;
            if (!_5355)
            {
                _5362 = flora.x > 0.3499999940395355224609375f;
            }
            else
            {
                _5362 = _5355;
            }
            if (_5362)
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
                _5611 = 1.0f - smoothstep(-edgeSoft, edgeSoft, abs(lv) - profile);
            }
            else
            {
                _5611 = 0.0f;
            }
            float mask = _5611;
            float lifeFade = smoothstep(0.0f, 0.119999997317790985107421875f, p) * (1.0f - smoothstep(0.86000001430511474609375f, 1.0f, p));
            float alpha = (mask * 0.7799999713897705078125f) * lifeFade;
            if (alpha > 0.00999999977648258209228515625f)
            {
                if (flora.z > 0.039999999105930328369140625f)
                {
                    _5645 = flora.z;
                }
                else
                {
                    _5645 = 0.4199999868869781494140625f;
                }
                float speciesHue = _5645;
                float hueSeed = frac((rSpawn * 19.3700008392333984375f) + (rH * 7.13000011444091796875f));
                float param_23 = hueSeed;
                float param_24 = speciesHue;
                float3 leafCol = fallenLeafColorSrgb(param_23, param_24);
                float leafShade = lerp(0.7799999713897705078125f, 1.12000000476837158203125f, clamp((0.5f - (0.3499999940395355224609375f * lv)) + (0.25f * lu), 0.0f, 1.0f));
                if (ambient_params.y < 0.00999999977648258209228515625f)
                {
                    _5680 = dayDim.xxx;
                }
                else
                {
                    _5680 = lerp((0.3499999940395355224609375f * dayDim).xxx, clamp(localLight, 0.2199999988079071044921875f.xxx, 1.60000002384185791015625f.xxx), 0.85000002384185791015625f.xxx);
                }
                float3 leafLight = _5680;
                acc += float4(((leafCol * leafShade) * leafLight) * alpha, alpha);
            }
        }
    }
    return acc;
}

void frag_main()
{
    float2 pixel = floor(gl_FragCoord.xy) + 0.5f.xx;
    bool _5729 = pixel.x >= ambient_extent.x;
    bool _5738;
    if (!_5729)
    {
        _5738 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _5738 = _5729;
    }
    if (_5738)
    {
        color = 0.0f.xxxx;
        return;
    }
    float scale = max(ambient_view.z, 0.25f);
    float cover = 0.0f;
    float rain = ambient_weather.x;
    float time = ambient_weather.z;
    bool _5758 = ambient_seasonExtra.z > 0.5f;
    bool _5772;
    if (!_5758)
    {
        bool _5765 = abs(ambient_seasonExtra.z) < 0.25f;
        bool _5771;
        if (_5765)
        {
            _5771 = ambient_season.x > 1.5f;
        }
        else
        {
            _5771 = _5765;
        }
        _5772 = _5771;
    }
    else
    {
        _5772 = _5758;
    }
    bool snowing = _5772;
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
        bool _5955;
        if (empty)
        {
            _5955 = ambient_weather.y <= 0.001000000047497451305389404296875f;
        }
        else
        {
            _5955 = empty;
        }
        if (_5955)
        {
            color = 0.0f.xxxx;
            return;
        }
        float _5963;
        if (ambient_extent.w > 0.5f)
        {
            _5963 = ambient_extent.w;
        }
        else
        {
            _5963 = 1.0f;
        }
        float ambScaleSnow = _5963;
        uint _5973_dummy_parameter;
        int2 ambLimSnow = int2(spvTextureSize(ambientMap, uint(0), _5973_dummy_parameter)) - int2(1, 1);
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
        float3 _6049;
        if (ambient_params.y < 0.00999999977648258209228515625f)
        {
            _6049 = clamp(ambient_outdoorTint.xyz, 0.0f.xxx, 1.0f.xxx);
        }
        else
        {
            _6049 = lerp(0.449999988079071044921875f.xxx, clamp(snowLight, 0.2800000011920928955078125f.xxx, 1.64999997615814208984375f.xxx), 0.7799999713897705078125f.xxx);
        }
        float3 snowShade = _6049;
        float3 snowTint = float3(0.949999988079071044921875f, 0.959999978542327880859375f, 1.0f) * snowShade;
        color = float4(snowTint * cover, cover);
        return;
    }
    float _6084;
    if (ambient_extent.w > 0.5f)
    {
        _6084 = ambient_extent.w;
    }
    else
    {
        _6084 = 1.0f;
    }
    float ambScale = _6084;
    uint _6094_dummy_parameter;
    int2 ambLimit = int2(spvTextureSize(ambientMap, uint(0), _6094_dummy_parameter)) - int2(1, 1);
    float2 shift = mod(floor(ambient_view.xy + 0.5f.xx), ambScale.xx);
    float4 ambientSample = ambientMap.Load(int3(clamp(int2(floor((pixel - shift) / ambScale.xx)), int2(0, 0), ambLimit), 0));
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
    bool _6167 = rain > 0.0f;
    bool _6175;
    if (_6167)
    {
        _6175 = (rain > 0.60000002384185791015625f) || (thunderPulse > 0.5f);
    }
    else
    {
        _6175 = _6167;
    }
    bool hasThunder = _6175;
    if (hasThunder)
    {
        float slot = floor(time / 7.0f);
        float _6186;
        if (thunderPulse > 0.5f)
        {
            _6186 = 0.550000011920928955078125f;
        }
        else
        {
            _6186 = (rain - 0.60000002384185791015625f) * 1.60000002384185791015625f;
        }
        float stormChance = _6186;
        float2 param_5 = float2(slot, 3.0f);
        float strikes = step(hash12(param_5), stormChance);
        float2 param_6 = float2(slot, 7.0f);
        float dt = ((time - (slot * 7.0f)) - 1.0f) - (4.0f * hash12(param_6));
        float _6216;
        if (dt < 0.0f)
        {
            _6216 = 0.0f;
        }
        else
        {
            float _6226;
            if (dt < 0.180000007152557373046875f)
            {
                _6226 = 0.0f;
            }
            else
            {
                _6226 = 0.699999988079071044921875f * exp((-(dt - 0.180000007152557373046875f)) * 9.0f);
            }
            _6216 = exp((-dt) * 10.0f) + _6226;
        }
        float flash = _6216;
        thunderFlash = clamp(flash * strikes, 0.0f, 1.0f) * 0.2800000011920928955078125f;
    }
    float3 flashVeil = (float3(0.920000016689300537109375f, 0.939999997615814208984375f, 1.0f) * thunderFlash) * ((ambient_params.y < 0.00999999977648258209228515625f) ? 1.0f : 0.02999999932944774627685546875f);
    float rainTime = ambient_tone.x;
    float dripDrive = ((!snowing) && (rain > 0.0199999995529651641845703125f)) ? rain : 0.0f;
    float4 _6268;
    if (dripDrive > 0.00999999977648258209228515625f)
    {
        float2 param_7 = pixel;
        float2 param_8 = q;
        float param_9 = scale;
        float param_10 = rainTime;
        float param_11 = dripDrive;
        float3 param_12 = localLight;
        float param_13 = thunderFlash;
        _6268 = rooftopEaveDroplets(param_7, param_8, param_9, param_10, param_11, param_12, param_13);
    }
    else
    {
        _6268 = 0.0f.xxxx;
    }
    float4 eaveDrip = _6268;
    float2 param_14 = surfPos.xy;
    float param_15 = surfPos.z;
    bool param_16 = surfPos.w > 0.25f;
    float2 param_17 = ambient_frame.xy;
    float3 surface = lotPoint(param_14, param_15, param_16, param_17);
    float _6308;
    if (surfPos.w < 0.75f)
    {
        float3 param_18 = surface;
        _6308 = architecturalExposure(param_18);
    }
    else
    {
        _6308 = 1.0f;
    }
    float exposed = _6308;
    float2 param_19 = pixel;
    float param_20 = scale;
    float param_21 = rainTime;
    float param_22 = rain;
    float4 param_23 = surfPos;
    float3 param_24 = localLight;
    float param_25 = thunderFlash;
    float4 rain3d = fallingRain(param_19, param_20, param_21, param_22, param_23, param_24, param_25);
    if (exposed <= 0.00999999977648258209228515625f)
    {
        float4 behind = (rain3d + (reflection * (1.0f - rain3d.w))) + float4(flashVeil, 0.0f);
        color = eaveDrip + (behind * (1.0f - eaveDrip.w));
        return;
    }
    float4 rainCol = 0.0f.xxxx;
    if (rain > 0.0f)
    {
        float4 _6367;
        if (surfPos.w < 0.75f)
        {
            float2 param_26 = pixel;
            float3 param_27 = surface;
            float param_28 = rain;
            float param_29 = rainTime;
            float3 param_30 = localLight;
            _6367 = rainMist(param_26, param_27, param_28, param_29, param_30);
        }
        else
        {
            _6367 = 0.0f.xxxx;
        }
        float4 mist = _6367;
        reflection = mist + (reflection * (1.0f - mist.w));
        float2 param_31 = pixel;
        float param_32 = scale;
        float param_33 = rainTime;
        float param_34 = rain;
        float param_35 = water;
        float4 param_36 = surfPos;
        float3 param_37 = localLight;
        float param_38 = thunderFlash;
        float4 groundFx = rainImpacts(param_31, param_32, param_33, param_34, param_35, param_36, param_37, param_38);
        rainCol = rain3d + (groundFx * (1.0f - rain3d.w));
        cover = rainCol.w;
        float hailCover = 0.0f;
        if (hail > 0.0500000007450580596923828125f)
        {
            for (int layer_1 = 0; layer_1 < 2; layer_1++)
            {
                float cell_1 = 24.0f + (12.0f * float(layer_1));
                float speed_1 = 640.0f + (220.0f * float(layer_1));
                float2 moved_1 = (q - float2(((ambient_tone.y * speed_1) * 0.60000002384185791015625f) * rainTime, speed_1 * rainTime)) + (float(layer_1) * 79.0f).xx;
                float2 at_1 = floor(moved_1 / cell_1.xx);
                float2 param_39 = at_1 + (float(layer_1) * 53.0f).xx;
                if (hash12(param_39) > (hail * 0.449999988079071044921875f))
                {
                    continue;
                }
                float2 param_40 = at_1 + 11.0f.xx;
                float2 param_41 = at_1 + 19.0f.xx;
                float2 centre_1 = ((at_1 + 0.25f.xx) + (float2(hash12(param_40), hash12(param_41)) * 0.5f)) * cell_1;
                float r_1 = 1.2999999523162841796875f + (0.60000002384185791015625f * float(layer_1));
                hailCover += ((1.0f - smoothstep(r_1 * 0.4000000059604644775390625f, r_1 + (0.4000000059604644775390625f / scale), length(moved_1 - centre_1))) * 0.550000011920928955078125f);
            }
            hailCover = clamp(hailCover, 0.0f, 0.60000002384185791015625f) * exposed;
        }
        if (hasThunder || (hailCover > 0.001000000047497451305389404296875f))
        {
            float3 _6541;
            if (ambient_params.y < 0.00999999977648258209228515625f)
            {
                _6541 = clamp(ambient_outdoorTint.xyz, 0.0f.xxx, 1.0f.xxx);
            }
            else
            {
                _6541 = lerp(0.4799999892711639404296875f.xxx, clamp(localLight, 0.319999992847442626953125f.xxx, 1.7000000476837158203125f.xxx), 0.7599999904632568359375f.xxx) + (float3(0.5f, 0.560000002384185791015625f, 0.660000026226043701171875f) * thunderFlash);
            }
            float3 hailShade = _6541;
            float3 hailTint = float3(0.949999988079071044921875f, 0.980000019073486328125f, 1.0f) * hailShade;
            float4 baseCol = float4((rainCol.xyz + (hailTint * hailCover)) + flashVeil, clamp(rainCol.w + hailCover, 0.0f, 0.75f)) + (reflection * (1.0f - rainCol.w));
            color = eaveDrip + (baseCol * (1.0f - eaveDrip.w));
            return;
        }
    }
    float4 airborne = 0.0f.xxxx;
    if (rain <= 0.0199999995529651641845703125f)
    {
        float2 param_42 = q;
        float param_43 = scale;
        float param_44 = time;
        float4 param_45 = surfPos;
        float3 param_46 = localLight;
        airborne += treeFallingLeaves(param_42, param_43, param_44, param_45, param_46);
        if ((exposed > 0.5f) && (fireflies > 0.0500000007450580596923828125f))
        {
            float cell_2 = 320.0f;
            float2 moved_2 = q + float2(149.0f, 83.0f);
            float2 at_2 = floor(moved_2 / cell_2.xx);
            float2 param_47 = at_2 + 29.0f.xx;
            float r_2 = hash12(param_47);
            if (r_2 <= (fireflies * 0.054999999701976776123046875f))
            {
                float2 param_48 = at_2 + 5.0f.xx;
                float2 param_49 = at_2 + 17.0f.xx;
                float2 clump = ((at_2 + 0.25f.xx) + (float2(hash12(param_48), hash12(param_49)) * 0.5f)) * cell_2;
                if (length(moved_2 - clump) < 30.0f)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float fk = float(k);
                        float2 param_50 = at_2 + float2(fk * 11.30000019073486328125f, 3.7000000476837158203125f);
                        float h1 = hash12(param_50);
                        float2 param_51 = at_2 + float2(7.099999904632568359375f, fk * 17.8999996185302734375f);
                        float h2 = hash12(param_51);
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
